// BambuProject.cs - writes RackParts.3mf, a Bambu Studio project of every printed part: each one turned onto the face
// its PartDef names, grouped onto plates by build stage, with the settings for strong PETG and a PLA support interface.
//
// It reads the STLs SOLIDWORKS exported, so it runs at the end of a full build (or with --bambu on STLs already in the
// output folder). The file follows what Bambu Studio 2.x writes itself. Its project settings name Bambu's own system
// presets (printer, process, filaments) and list only the settings we change: Bambu Studio takes every other value
// from its installed presets, so the file stays right as Bambu updates them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.Json;

namespace RackBuilder
{
    public static class BambuProject
    {
        // An older 2.x version than any current Bambu Studio, so it opens without a "newer version" question. Files
        // before 2.0 get their prime tower settings rewritten on loading.
        const string AppVersion = "02.00.00.00";
        // Bambu Studio lays out plates in columns, each the bed plus a fifth (PartPlate.cpp, LOGICAL_PART_PLATE_GAP).
        const double PlateStride = 1.2;

        static string N(double v) { return v.ToString("0.######", CultureInfo.InvariantCulture); }

        // The settings we change from Bambu's presets. Everything else comes from them.
        static Dictionary<string, object> ProcessChanges(Cfg c)
        {
            return new Dictionary<string, object>
            {
                // Strength comes from walls more than infill: 6 walls (2.7 mm) carry the screw and insert loads.
                { "wall_loops", N(c.PrintWalls) },
                { "top_shell_layers", "5" }, { "bottom_shell_layers", "5" },
                // Gyroid is as strong every way and never crosses itself in a layer, so the nozzle doesn't drag through PETG.
                { "sparse_infill_pattern", "gyroid" }, { "sparse_infill_density", N(c.PrintInfill) + "%" },
                // Supports, where a part turns them on: PETG trees, with PLA where they touch the part. PETG and PLA don't
                // bond, so the interface needs no gap and peels off clean.
                { "support_type", "tree(auto)" }, { "support_filament", "1" }, { "support_interface_filament", "2" },
                { "support_top_z_distance", "0" }, { "support_bottom_z_distance", "0" },
                { "support_interface_top_layers", "3" }, { "support_interface_bottom_layers", "2" },
                { "support_interface_spacing", "0" },
                { "bridge_no_support", "1" },   // vent slots and screw holes bridge: no supports in them
            };
        }

        // Per filament: PETG first, then the support interface. Values for the interface come from its preset.
        static Dictionary<string, object> FilamentChanges(Cfg c, out string[] keys)
        {
            keys = new[] { "nozzle_temperature", "nozzle_temperature_initial_layer", "fan_min_speed", "fan_max_speed", "filament_max_volumetric_speed" };
            return new Dictionary<string, object>
            {
                // Hotter and less cooling: the layers fuse into each other, which is where PETG parts break.
                { "nozzle_temperature", new[] { N(c.PetgTemp), "220" } },
                { "nozzle_temperature_initial_layer", new[] { N(c.PetgTempFirst), "220" } },
                { "fan_min_speed", new[] { N(c.PetgFanMin), "100" } },
                { "fan_max_speed", new[] { N(c.PetgFanMax), "100" } },
                // A lower flow limit slows the walls and infill so the plastic is fully melted at that temperature.
                { "filament_max_volumetric_speed", new[] { N(c.PetgFlow), "21" } },
            };
        }

        class Item
        {
            public PartDef Part;
            public Mesh Mesh;             // turned to print, centred on x = y = 0, standing on z = 0
            public int Object, Copy;
            public double W, D, H;        // footprint along x and y, height
            public int Plate = -1;
            public double X, Y, Angle;    // centre on its plate, turn about z in degrees
        }

        public static void Write(Cfg c, List<PartDef> parts, string dir)
        {
            var inv = CultureInfo.InvariantCulture;
            var items = new List<Item>();
            int obj = 0;
            bool problem = false;
            foreach (var p in parts.Where(q => q.Printed))
            {
                string stl = new[] { p.Name + ".STL", p.Name + ".stl", Path.Combine("scad", p.Name + ".stl") }
                    .Select(f => Path.Combine(dir, f)).FirstOrDefault(File.Exists);
                if (stl == null) { Console.WriteLine("Bambu project: no STL for " + p.Name + ", left out."); continue; }
                var m = Mesh.ReadStl(stl).Turned(Mesh.PrintRotation(p.PrintFace));
                var b = m.Box();
                obj++;
                // Flat overhangs: a part that has them needs supports, and one that is meant to have them should.
                var over = m.Overhangs();
                if (over.Count > 0 && !p.PrintSupport)
                {
                    Console.WriteLine("WARNING: " + p.Name + " on its " + p.PrintFace + " face has flat overhangs and no supports:");
                    problem = true;
                }
                if (over.Count > 0)
                    foreach (var o in over)
                        Console.WriteLine(string.Format(inv, "    {0} support: {1:F0} mm2 at {2:F1} mm up, {3:F0} x {4:F0} mm", p.Name, o[1], o[0], o[4] - o[2], o[5] - o[3]));
                else if (p.PrintSupport) Console.WriteLine("Note: " + p.Name + " asks for supports but has no flat overhangs.");
                if (b[5] > c.PrintH) { Console.WriteLine(string.Format(inv, "WARNING: {0} is {1:F1} mm tall on the bed, over {2:F0} mm.", p.Name, b[5], c.PrintH)); problem = true; }
                int n = p.Placements().Count;
                for (int k = 0; k < n; k++)
                    items.Add(new Item { Part = p, Mesh = m, Object = obj, Copy = k, W = b[3] - b[0], D = b[4] - b[1], H = b[5] });
            }
            if (items.Count == 0) { Console.WriteLine("Bambu project: no STLs in " + dir + ", not written."); return; }

            var plates = Pack(c, items);
            string path = Path.Combine(dir, "RackParts.3mf");
            // Plates with supports also print a prime tower, for the change to PLA: put it in the back right corner, which a
            // part at 45 degrees leaves free. Bambu Studio's own spot, at the back left, is where that part ends.
            var tower = Enumerable.Range(0, plates.Count).Select(pl => items.Any(i => i.Plate == pl && i.Part.PrintSupport)).ToArray();
            foreach (var it in items.Where(i => tower[i.Plate] && !(i.Part.PrintSupport && Math.Abs(i.Angle) == 45)))
                Console.WriteLine("WARNING: " + it.Part.Name + " shares a plate with supports; check its prime tower in Bambu Studio.");
            WriteZip(c, items, plates, tower, path);
            Console.WriteLine("Saved " + path + " (" + plates.Count + " plates" + (problem ? ", see the warnings above" : "") + ")");
            foreach (var g in items.GroupBy(i => i.Plate).OrderBy(g => g.Key))
                Console.WriteLine("    Plate " + (g.Key + 1) + ": " + plates[g.Key]);
        }

        // ---------------------------------------------------------------- plates
        // Each stage's parts go on plates of their own, biggest first, each at the first free spot from the back left of
        // the first plate it fits on. A part goes at 45 degrees only when it fits no other way. Returns the plates' names.
        static List<string> Pack(Cfg c, List<Item> items)
        {
            var names = new List<string>();
            var used = new List<List<double[][]>>();   // per plate: the footprints there, grown by half the gap
            foreach (var stage in items.GroupBy(i => i.Part.PrintStage).OrderBy(s => s.Key))
            {
                int first = names.Count;
                foreach (var it in stage.OrderByDescending(i => Math.Max(i.W, i.D)).ThenByDescending(i => Math.Min(i.W, i.D)))
                {
                    double brim = it.Part.PrintBrim ? c.BrimW : 0;
                    double hw = it.W / 2 + brim + c.PlateGap / 2, hd = it.D / 2 + brim + c.PlateGap / 2;
                    var angles = new List<double> { 0, 90 };
                    if (it.Part.PrintDiagonal && !Fits(c, Footprint(0, 0, hw, hd, 0)) && !Fits(c, Footprint(0, 0, hw, hd, 90)))
                        angles = new List<double> { it.W >= it.D ? -45 : 45 };   // long side from the back left to the front right
                    bool placed = false;
                    for (int pl = first; pl <= names.Count && !placed; pl++)
                    {
                        if (pl == names.Count) { names.Add(""); used.Add(new List<double[][]>()); }
                        foreach (double ang in angles)
                        {
                            var at = FirstSpot(c, used[pl], hw, hd, ang);
                            if (at == null) continue;
                            it.Plate = pl; it.X = at[0]; it.Y = at[1]; it.Angle = ang;
                            used[pl].Add(Footprint(at[0], at[1], hw, hd, ang));
                            if (it.Part.PrintSupport)   // keep the prime tower's corner free (see Write)
                                used[pl].Add(Footprint(c.BedX - c.TowerFromCorner + 25, c.BedY - c.TowerFromCorner + 25, 30, 30, 0));
                            placed = true;
                            break;
                        }
                        if (!placed && used[pl].Count == 0) throw new InvalidOperationException(it.Part.Name + " doesn't fit the bed.");
                    }
                }
                for (int pl = first; pl < names.Count; pl++)
                {
                    var on = items.Where(i => i.Plate == pl).GroupBy(i => i.Part.Name).Select(q => q.Key + (q.Count() > 1 ? " x" + q.Count() : ""));
                    names[pl] = "Stage " + stage.Key + " - " + string.Join(", ", on);   // Bambu Studio refuses <>:/\\|?* in names
                }
            }
            return names;
        }

        // Corners of a rectangle of half sizes hw, hd about (x, y), turned by ang degrees.
        static double[][] Footprint(double x, double y, double hw, double hd, double ang)
        {
            double a = ang * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
            return new[] { new[] { -hw, -hd }, new[] { hw, -hd }, new[] { hw, hd }, new[] { -hw, hd } }
                .Select(q => new[] { x + q[0] * ca - q[1] * sa, y + q[0] * sa + q[1] * ca }).ToArray();
        }

        // Inside the bed's margin wherever it is put (only its size and turn matter).
        static bool Fits(Cfg c, double[][] f)
        {
            double w = f.Max(q => q[0]) - f.Min(q => q[0]), d = f.Max(q => q[1]) - f.Min(q => q[1]);
            return w <= c.BedX - 2 * c.PlateMargin + c.PlateGap && d <= c.BedY - 2 * c.PlateMargin + c.PlateGap;
        }

        // The first free centre, scanning from the back of the bed forwards and from the left, half a millimetre at a time.
        static double[] FirstSpot(Cfg c, List<double[][]> there, double hw, double hd, double ang)
        {
            var f0 = Footprint(0, 0, hw, hd, ang);
            double inset = c.PlateMargin - c.PlateGap / 2;   // the footprints carry half the gap
            double x0 = inset - f0.Min(q => q[0]), x1 = c.BedX - inset - f0.Max(q => q[0]);
            double y0 = inset - f0.Min(q => q[1]), y1 = c.BedY - inset - f0.Max(q => q[1]);
            var skip = new[] { new[] { -1.0, -1.0 }, new[] { c.BedSkipX, -1.0 }, new[] { c.BedSkipX, c.BedSkipY }, new[] { -1.0, c.BedSkipY } };   // half the gap clear of it
            Func<double, double, IEnumerable<double>> steps = (lo, hi) => Enumerable.Range(0, (int)Math.Floor((hi - lo) / 0.5) + 1).Select(k => lo + 0.5 * k).Concat(new[] { hi });
            foreach (double y in steps(y0, y1).Reverse())
                foreach (double x in steps(x0, x1))
                {
                    var f = f0.Select(q => new[] { q[0] + x, q[1] + y }).ToArray();
                    if (!Overlap(f, skip) && !there.Any(o => Overlap(f, o))) return new[] { x, y };
                }
            return null;
        }

        // Two convex polygons overlap unless an edge of one separates them.
        static bool Overlap(double[][] a, double[][] b)
        {
            foreach (var poly in new[] { a, b })
                for (int i = 0; i < poly.Length; i++)
                {
                    var p = poly[i]; var q = poly[(i + 1) % poly.Length];
                    double nx = q[1] - p[1], ny = p[0] - q[0];
                    double amin = a.Min(v => v[0] * nx + v[1] * ny), amax = a.Max(v => v[0] * nx + v[1] * ny);
                    double bmin = b.Min(v => v[0] * nx + v[1] * ny), bmax = b.Max(v => v[0] * nx + v[1] * ny);
                    if (amax <= bmin + 1e-9 || bmax <= amin + 1e-9) return false;
                }
            return true;
        }

        // ---------------------------------------------------------------- the 3MF
        static void WriteZip(Cfg c, List<Item> items, List<string> plates, bool[] tower, string path)
        {
            var inv = CultureInfo.InvariantCulture;
            int nObj = items.Max(i => i.Object), cols = Cols(plates.Count);
            var objs = items.GroupBy(i => i.Object).OrderBy(g => g.Key).ToList();
            Func<int, int> root = k => nObj + k;   // the build's object ids, after the meshes' ones
            Func<string, string> esc = SecurityElement.Escape;
            if (File.Exists(path)) File.Delete(path);
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                Action<string, string> add = (name, text) =>
                {
                    using (var w = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) w.Write(text);
                };
                add("[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">\n" +
                    " <Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>\n" +
                    " <Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/>\n" +
                    " <Default Extension=\"png\" ContentType=\"image/png\"/>\n" +
                    " <Default Extension=\"gcode\" ContentType=\"text/x.gcode\"/>\n</Types>\n");
                add("_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">\n" +
                    " <Relationship Target=\"/3D/3dmodel.model\" Id=\"rel-1\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/>\n</Relationships>\n");

                // one mesh per part, in its own file, as Bambu Studio writes them
                var rels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">\n");
                foreach (var g in objs)
                {
                    var m = g.First().Mesh;
                    var sb = new StringBuilder();
                    sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<model unit=\"millimeter\" xml:lang=\"en-US\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\" xmlns:BambuStudio=\"http://schemas.bambulab.com/package/2021\" xmlns:p=\"http://schemas.microsoft.com/3dmanufacturing/production/2015/06\" requiredextensions=\"p\">\n");
                    sb.Append(" <metadata name=\"BambuStudio:3mfVersion\">1</metadata>\n <resources>\n");
                    sb.Append("  <object id=\"" + g.Key + "\" p:UUID=\"" + Uuid(1, g.Key) + "\" type=\"model\">\n   <mesh>\n    <vertices>\n");
                    foreach (var v in m.V) sb.Append("     <vertex x=\"" + N(v[0]) + "\" y=\"" + N(v[1]) + "\" z=\"" + N(v[2]) + "\"/>\n");
                    sb.Append("    </vertices>\n    <triangles>\n");
                    foreach (var t in m.T) sb.Append("     <triangle v1=\"" + t[0] + "\" v2=\"" + t[1] + "\" v3=\"" + t[2] + "\"/>\n");
                    sb.Append("    </triangles>\n   </mesh>\n  </object>\n </resources>\n <build/>\n</model>\n");
                    add("3D/Objects/object_" + g.Key + ".model", sb.ToString());
                    rels.Append(" <Relationship Target=\"/3D/Objects/object_" + g.Key + ".model\" Id=\"rel-" + g.Key + "\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/>\n");
                }
                add("3D/_rels/3dmodel.model.rels", rels + "</Relationships>\n");

                var model = new StringBuilder();
                model.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<model unit=\"millimeter\" xml:lang=\"en-US\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\" xmlns:BambuStudio=\"http://schemas.bambulab.com/package/2021\" xmlns:p=\"http://schemas.microsoft.com/3dmanufacturing/production/2015/06\" requiredextensions=\"p\">\n");
                model.Append(" <metadata name=\"Application\">BambuStudio-" + AppVersion + "</metadata>\n");
                model.Append(" <metadata name=\"BambuStudio:3mfVersion\">1</metadata>\n");
                model.Append(" <metadata name=\"Title\">Sophos rack: printed parts</metadata>\n");
                model.Append(" <metadata name=\"CreationDate\">" + DateTime.Now.ToString("yyyy-MM-dd", inv) + "</metadata>\n <resources>\n");
                foreach (var g in objs)
                    model.Append("  <object id=\"" + root(g.Key) + "\" p:UUID=\"" + Uuid(2, g.Key) + "\" type=\"model\">\n   <components>\n" +
                                 "    <component p:path=\"/3D/Objects/object_" + g.Key + ".model\" objectid=\"" + g.Key + "\" p:UUID=\"" + Uuid(3, g.Key) +
                                 "\" transform=\"1 0 0 0 1 0 0 0 1 0 0 0\"/>\n   </components>\n  </object>\n");
                model.Append(" </resources>\n <build p:UUID=\"" + Uuid(4, 0) + "\">\n");
                foreach (var g in objs)
                    foreach (var it in g.OrderBy(i => i.Copy))
                    {
                        double a = it.Angle * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
                        double px = (it.Plate % cols) * c.BedX * PlateStride, py = -(it.Plate / cols) * c.BedY * PlateStride;
                        model.Append("  <item objectid=\"" + root(g.Key) + "\" p:UUID=\"" + Uuid(5, g.Key * 100 + it.Copy) + "\" transform=\"" +
                                     string.Join(" ", new[] { ca, sa, 0, -sa, ca, 0, 0, 0, 1, px + it.X, py + it.Y, 0 }.Select(N)) + "\" printable=\"1\"/>\n");
                    }
                model.Append(" </build>\n</model>\n");
                add("3D/3dmodel.model", model.ToString());

                // objects with their own settings, and the plates
                var ms = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<config>\n");
                foreach (var g in objs)
                {
                    var p = g.First().Part;
                    ms.Append("  <object id=\"" + root(g.Key) + "\">\n    <metadata key=\"name\" value=\"" + esc(p.Name) + "\"/>\n    <metadata key=\"extruder\" value=\"1\"/>\n");
                    foreach (var kv in ObjectSettings(c, p))
                        ms.Append("    <metadata key=\"" + kv.Key + "\" value=\"" + esc(kv.Value) + "\"/>\n");
                    ms.Append("    <part id=\"1\" subtype=\"normal_part\">\n      <metadata key=\"name\" value=\"" + esc(p.Name) + "\"/>\n" +
                              "      <metadata key=\"matrix\" value=\"1 0 0 0 0 1 0 0 0 0 1 0 0 0 0 1\"/>\n" +
                              "      <mesh_stat face_count=\"" + g.First().Mesh.T.Count + "\" edges_fixed=\"0\" degenerate_facets=\"0\" facets_removed=\"0\" facets_reversed=\"0\" backwards_edges=\"0\"/>\n" +
                              "    </part>\n  </object>\n");
                }
                int ident = 1;
                for (int pl = 0; pl < plates.Count; pl++)
                {
                    ms.Append("  <plate>\n    <metadata key=\"plater_id\" value=\"" + (pl + 1) + "\"/>\n    <metadata key=\"plater_name\" value=\"" + esc(plates[pl]) +
                              "\"/>\n    <metadata key=\"locked\" value=\"false\"/>\n");
                    foreach (var it in items.Where(i => i.Plate == pl).OrderBy(i => i.Object).ThenBy(i => i.Copy))
                        ms.Append("    <model_instance>\n      <metadata key=\"object_id\" value=\"" + root(it.Object) + "\"/>\n      <metadata key=\"instance_id\" value=\"" +
                                  it.Copy + "\"/>\n      <metadata key=\"identify_id\" value=\"" + ident++ + "\"/>\n    </model_instance>\n");
                    ms.Append("  </plate>\n");
                }
                ms.Append("</config>\n");
                add("Metadata/model_settings.config", ms.ToString());
                add("Metadata/project_settings.config", ProjectSettings(c, tower));
            }
        }

        // Settings of one object, over the project's.
        static Dictionary<string, string> ObjectSettings(Cfg c, PartDef p)
        {
            var s = new Dictionary<string, string>();
            if (p.PrintBrim) { s["brim_type"] = "outer_only"; s["brim_width"] = N(c.BrimW); }
            if (p.PrintSupport) { s["enable_support"] = "1"; s["support_type"] = "tree(auto)"; }
            return s;
        }

        static string ProjectSettings(Cfg c, bool[] tower)
        {
            string[] filamentKeys;
            var print = ProcessChanges(c);
            var filament = FilamentChanges(c, out filamentKeys);
            var j = new Dictionary<string, object>
            {
                { "version", AppVersion }, { "from", "project" }, { "name", "project_settings" },
                { "printer_technology", "FFF" },
                { "printer_settings_id", c.BambuPrinter },
                { "print_settings_id", c.BambuProcess },
                { "filament_settings_id", new[] { c.BambuPetg, c.BambuInterface } },
                // print, each filament, printer: each loads over the system preset named here, and keeps only the
                // settings listed in different_settings_to_system
                { "inherits_group", new[] { c.BambuProcess, c.BambuPetg, c.BambuInterface, c.BambuPrinter } },
                { "different_settings_to_system", new[] { string.Join(";", print.Keys.OrderBy(k => k, StringComparer.Ordinal)),
                                                          string.Join(";", filamentKeys.OrderBy(k => k, StringComparer.Ordinal)), "", "" } },
                { "filament_colour", new[] { c.PetgColour, c.InterfaceColour } },
                { "filament_self_index", new[] { "1", "2" } },
                { "filament_extruder_variant", new[] { "Direct Drive Standard", "Direct Drive Standard" } },
                { "curr_bed_type", c.BambuPlate },
                // per plate: the prime tower's front-left corner
                { "wipe_tower_x", tower.Select(t => N(t ? c.BedX - c.TowerFromCorner : 15)).ToArray() },
                { "wipe_tower_y", tower.Select(t => N(t ? c.BedY - c.TowerFromCorner : 220)).ToArray() },
            };
            foreach (var kv in print) j[kv.Key] = kv.Value;
            foreach (var kv in filament) j[kv.Key] = kv.Value;
            return JsonSerializer.Serialize(j, new JsonSerializerOptions { WriteIndented = true }) + "\n";
        }

        // Bambu Studio's plate columns (PartPlate.hpp, compute_colum_count).
        static int Cols(int count)
        {
            double v = Math.Sqrt(count), r = Math.Round(v);
            return (int)(v > r ? r + 1 : r);
        }

        static string Uuid(int kind, int n) { return string.Format(CultureInfo.InvariantCulture, "{0:x8}-{1:x4}-4c03-9d28-80fed5dfa1dc", n, kind); }
    }
}
