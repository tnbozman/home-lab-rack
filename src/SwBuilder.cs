// SwBuilder.cs - draws the parts from Parts.cs in SOLIDWORKS, saves each part, exports an STL for every
// printed part, and builds an assembly with the parts at their rack positions.
//
// It follows the recipe from pine-tree's docs/CAD-as-Code.md: attach to a running SOLIDWORKS (never start
// one), sketch straight to the database with graphics updates off, select sketches by name, set each
// component's Transform2, and throw on every save error.
//
// New compared with TreeBuilder: sketches go on the Front, Top or Right plane, points are mapped from model
// coordinates through the sketch's ModelToSketchTransform, and every extrude or cut runs between two
// offsets along the plane normal. SOLIDWORKS's direction and offset-flip flags depend on the plane, so each
// feature is checked against the range it should occupy and redone the other way if it landed wrong.
#if !NO_SW
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace RackBuilder
{
    static class SwBuilder
    {
        const double MM = 0.001;

        public static int Build(Cfg cfg, List<PartDef> parts, string dir)
        {
            SldWorks app = Connect();
            if (app == null) { Console.WriteLine("Could not connect to SOLIDWORKS."); return 1; }

            var toggles = new[] {
                swUserPreferenceToggle_e.swInputDimValOnCreate, swUserPreferenceToggle_e.swSketchInference,
                swUserPreferenceToggle_e.swSketchAutomaticRelations, swUserPreferenceToggle_e.swAutoNormalToSketchMode };
            var was = toggles.ToDictionary(t => t, t => app.GetUserPreferenceToggle((int)t));
            foreach (var t in toggles) app.SetUserPreferenceToggle((int)t, false);
            app.CommandInProgress = true;
            CloseDocsIn(app, dir);
            var openBefore = new HashSet<string>(((object[])app.GetDocuments() ?? new object[0]).Cast<ModelDoc2>().Select(d => d.GetTitle()));
            bool built = false;
            try
            {
                var paths = new Dictionary<string, string>();
                foreach (var p in parts) paths[p.Name] = p.ImportFile != null ? ImportPart(app, p, dir, cfg.KwsDrop) : MakePart(app, p, dir);
                if (cfg.Only.Length > 0) { built = true; Console.WriteLine("Done: --Only builds parts, not the assembly or the print list."); return 0; }
                MakeAssembly(app, parts, paths, Path.Combine(dir, "SophosRack.SLDASM"));
                WritePrintList(parts, Path.Combine(dir, "PrintList.csv"));
                built = true;
                try { BambuProject.Write(cfg, parts, dir); }
                catch (Exception ex) { Console.WriteLine("WARNING: the Bambu Studio project was not written: " + ex.Message); }
            }
            finally
            {
                try
                {
                    if (!built)
                        foreach (var t in ((object[])app.GetDocuments() ?? new object[0]).Cast<ModelDoc2>()
                                 .Where(d => !openBefore.Contains(d.GetTitle())).Select(d => d.GetTitle()).ToList())
                        { Console.WriteLine("Closing " + t + " (left over from this failed run)"); app.CloseDoc(t); }
                    app.CommandInProgress = false;
                    foreach (var t in toggles) app.SetUserPreferenceToggle((int)t, was[t]);
                }
                catch (Exception) { /* SOLIDWORKS already gone */ }
            }
            Console.WriteLine("Done. Evaluate > Interference Detection on SophosRack.SLDASM: expect none.");
            return 0;
        }

        static SldWorks Connect()
        {
            if (Type.GetTypeFromProgID("SldWorks.Application") == null) { Console.WriteLine("SOLIDWORKS is not registered on this PC."); return null; }
            SldWorks app = null;
            bool told = false;
            for (int i = 0; i < 600 && app == null; i++)
            {
                try { app = (SldWorks)GetActiveObject("SldWorks.Application"); }
                catch (Exception)
                {
                    if (!told)
                    {
                        Console.WriteLine("No running SOLIDWORKS found. Start it from 3DEXPERIENCE and leave it open.");
                        Console.WriteLine("Run this from a terminal at the same elevation as SOLIDWORKS. Waiting...");
                        told = true;
                    }
                    System.Threading.Thread.Sleep(1000);
                }
            }
            if (app == null) return null;
            Console.Write("Attached to SOLIDWORKS, waiting for it to finish loading");
            for (int i = 0; i < 300; i++)
            {
                try { if (app.StartupProcessCompleted) break; } catch (Exception) { }
                System.Threading.Thread.Sleep(1000);
                Console.Write(".");
            }
            Console.WriteLine();
            app.Visible = true;
            return app;
        }

        // Marshal.GetActiveObject is gone from .NET 5 and later, so ask COM for the running object directly.
        [System.Runtime.InteropServices.DllImport("ole32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, PreserveSig = false)]
        static extern void CLSIDFromProgID(string progId, out Guid clsid);
        [System.Runtime.InteropServices.DllImport("oleaut32.dll", PreserveSig = false)]
        static extern void GetActiveObject(ref Guid clsid, IntPtr reserved,
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.IUnknown)] out object obj);

        static object GetActiveObject(string progId)
        {
            Guid clsid;
            CLSIDFromProgID(progId, out clsid);
            object obj;
            GetActiveObject(ref clsid, IntPtr.Zero, out obj);   // throws if it isn't running
            return obj;
        }

        // ------------------------------------------------------------ library parts (KWS)
        // Opens a STEP, or an STL as a graphics body in mm, and saves it next to the generated parts.
        static string ImportPart(SldWorks app, PartDef d, string dir, string drop)
        {
            Console.WriteLine(d.Name + ": importing " + d.ImportFile);
            app.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swImportStlVrmlModelType,
                (int)swImportStlVrmlModelType_e.swImportStlVrmlModelType_Graphics);
            app.SetUserPreferenceIntegerValue((int)swUserPreferenceIntegerValue_e.swImportStlVrmlUnits, (int)swLengthUnit_e.swMM);
            int err = 0;
            var m = (ModelDoc2)app.LoadFile4(d.ImportFile, "r", null, ref err);
            if (m == null) throw new Exception("Could not import " + d.ImportFile + " (error " + err + ")");
            string sub = Path.Combine(dir, "library");
            Directory.CreateDirectory(sub);
            // A STEP assembly (such as KWS's full-rack file) comes in as an assembly: keep it as a subassembly.
            bool asm = m.GetType() == (int)swDocumentTypes_e.swDocASSEMBLY;
            if (!asm && drop.Length > 0) DropBodies(m, b => b.Name.StartsWith(drop, StringComparison.OrdinalIgnoreCase));
            if (!asm && d.KeepZ != null)
                DropBodies(m, b => { var q = (double[])b.GetBodyBox(); return q[2] / MM < d.KeepZ[0] - 0.1 || q[5] / MM > d.KeepZ[1] + 0.1; });
            if (d.Ops.Count > 0)
            {
                if (asm) throw new Exception(d.Name + ": can't cut an imported assembly.");
                double was = VolumeOf(m), tol;
                MakeOps(m, d);
                CheckOneBody(m, d);
                // The change in volume must be what the operations do to the plain block they are made in.
                var block = new PartDef { Name = d.Name }; block.Ops.Add(d.Stock); block.Ops.AddRange(d.Ops);
                double want = block.Volume(out tol) - new PartDef { Ops = { d.Stock } }.Volume(out _), got = VolumeOf(m) - was;
                if (Math.Abs(got - want) > tol)
                    throw new Exception(string.Format("{0} changed by {1:F2} cm3 in SOLIDWORKS, but its operations make {2:F2} cm3 (+/- {3:F2}).", d.Name, got / 1000, want / 1000, tol / 1000));
                Console.WriteLine(string.Format("  volume changed by {0:F2} cm3, expected {1:F2} +/- {2:F2}", got / 1000, want / 1000, tol / 1000));
            }
            string path = Path.Combine(sub, d.Name + (asm ? ".SLDASM" : ".SLDPRT"));
            SaveDoc(m, path);
            if (d.Printed) ExportStl(app, m, Path.Combine(dir, d.Name + ".STL"));
            app.CloseDoc(m.GetTitle());
            return path;
        }

        // Delete imported bodies we don't want: the KWS base plate that our shelf replaces (--KwsDrop), or those outside KeepZ.
        static void DropBodies(ModelDoc2 m, Func<Body2, bool> unwanted)
        {
            Func<List<Body2>> named = () => ((object[])((PartDoc)m).GetBodies2((int)swBodyType_e.swSolidBody, false) ?? new object[0]).Cast<Body2>()
                .Where(unwanted).ToList();
            var hit = named();
            if (hit.Count == 0) return;
            m.ClearSelection2(true);
            Console.WriteLine("  leaving out " + string.Join(", ", hit.Select(b => b.Name)));
            foreach (var b in hit) b.Select2(true, null);
            if (m.FeatureManager.InsertDeleteBody2(false) == null || named().Count > 0) throw new Exception("Could not delete the unwanted bodies.");
        }

        // ------------------------------------------------------------ parts
        static string MakePart(SldWorks app, PartDef d, string dir)
        {
            string tpl = app.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplatePart);
            app.NewDocument(tpl, 0, 0, 0);
            var m = (ModelDoc2)app.ActiveDoc;
            if (m == null) throw new Exception("Could not create a part. Set Tools > Options > Default Templates > Part.");
            Console.WriteLine(d.Name + ":");
            MakeOps(m, d);
            CheckOneBody(m, d);

            // A feature that went wrong without an error shows up as the wrong volume.
            double got = VolumeOf(m), tol;
            double want = d.Volume(out tol);
            if (Math.Abs(got - want) > tol)
                throw new Exception(string.Format("{0} is {1:F1} cm3 in SOLIDWORKS, but its operations make {2:F1} cm3 (+/- {3:F1}).", d.Name, got / 1000, want / 1000, tol / 1000));
            Console.WriteLine(string.Format("  volume {0:F1} cm3, expected {1:F1} +/- {2:F1}", got / 1000, want / 1000, tol / 1000));

            var cpm = m.Extension.CustomPropertyManager[""];
            foreach (var kv in new Dictionary<string, string> {
                { "Description", d.Description }, { "Material", d.Material }, { "Print", d.Printed ? d.PrintNote : "reference only" } })
                cpm.Add3(kv.Key, (int)swCustomInfoType_e.swCustomInfoText, kv.Value, (int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);

            string path = Path.Combine(dir, d.Name + ".SLDPRT");
            SaveDoc(m, path);
            if (d.Printed) ExportStl(app, m, Path.Combine(dir, d.Name + ".STL"));
            app.CloseDoc(m.GetTitle());
            return path;
        }

        static void MakeOps(ModelDoc2 m, PartDef d)
        {
            m.SketchManager.AddToDB = true;
            m.SketchManager.DisplayWhenAdded = false;
            var view = m.ActiveView as ModelView;
            if (view != null) view.EnableGraphicsUpdate = false;
            for (int i = 0; i < d.Ops.Count; i++)
            {
                Op op = d.Ops[i];
                Console.WriteLine(string.Format("  op {0}/{1}: {2} on {3}, {4:0.##} to {5:0.##}", i + 1, d.Ops.Count,
                    op.Cut ? "cut" : "extrude", op.Plane, op.From, op.To));
                var sw = System.Diagnostics.Stopwatch.StartNew();
                string sk = OpenSketch(m, op.Plane);
                // Read the transform once and apply it here: a COM call per point is slow.
                var toSketch = (double[])((MathTransform)((Sketch)m.SketchManager.ActiveSketch).ModelToSketchTransform).ArrayData;
                foreach (Loop l in op.Loops) DrawLoop(m, toSketch, op.Plane, l);
                foreach (Label l in op.Labels) DrawLabel(m, toSketch, op.Plane, l);
                double drawn = sw.Elapsed.TotalSeconds;
                m.SketchManager.InsertSketch(true);   // close
                double closed = sw.Elapsed.TotalSeconds;
                MakeFeature(m, d.Name, op, sk);
                if (sw.Elapsed.TotalSeconds > 2)
                    Console.WriteLine(string.Format("    {0:F1} s: sketch {1:F1}, close {2:F1}, feature {3:F1}", sw.Elapsed.TotalSeconds,
                        drawn, closed - drawn, sw.Elapsed.TotalSeconds - closed));
            }
            if (view != null) view.EnableGraphicsUpdate = true;
        }

        static void CheckOneBody(ModelDoc2 m, PartDef d)
        {
            var bodies = (object[])((PartDoc)m).GetBodies2((int)swBodyType_e.swSolidBody, true);
            if (bodies == null || bodies.Length != 1)
                Console.WriteLine("  WARNING: " + d.Name + " has " + (bodies == null ? 0 : bodies.Length) + " bodies, expected 1");
        }

        static double VolumeOf(ModelDoc2 m) { return ((MassProperty)m.Extension.CreateMassProperty()).Volume * 1e9; }   // mm3

        static readonly Dictionary<SketchPlane, string[]> PlaneNames = new Dictionary<SketchPlane, string[]> {
            { SketchPlane.Front, new[] { "Front Plane", "Front", "Plane1" } },
            { SketchPlane.Top, new[] { "Top Plane", "Top", "Plane2" } },
            { SketchPlane.Right, new[] { "Right Plane", "Right", "Plane3" } } };

        static string OpenSketch(ModelDoc2 m, SketchPlane p)
        {
            m.ClearSelection2(true);
            bool ok = PlaneNames[p].Any(n => m.Extension.SelectByID2(n, "PLANE", 0, 0, 0, false, 0, null, 0));
            if (!ok)
            {   // Fall back to the 1st, 2nd or 3rd reference plane in the tree (Front, Top, Right in every template).
                int want = (int)p, seen = 0;
                for (var f = (Feature)m.FirstFeature(); f != null; f = (Feature)f.GetNextFeature())
                    if (f.GetTypeName2() == "RefPlane" && seen++ == want) { f.Select2(false, 0); ok = true; break; }
            }
            if (!ok) throw new Exception("Could not select the " + p + " plane.");
            m.SketchManager.InsertSketch(true);
            var feat = m.SketchManager.ActiveSketch as Feature;
            if (feat == null) throw new Exception("Could not open a sketch on the " + p + " plane.");
            return feat.Name;
        }

        // Model point (u, v on plane p) to sketch coordinates, in metres.
        // xf is a MathTransform's ArrayData: 9 rotation terms (rows, for row vectors), 3 translation, scale.
        static double[] ToSketch(double[] xf, SketchPlane p, double u, double v)
        {
            double[] w = Op.ToModel(p, u, v, 0);
            return Enumerable.Range(0, 3).Select(j =>
                (w[0] * xf[j] + w[1] * xf[3 + j] + w[2] * xf[6 + j]) * MM * xf[12] + xf[9 + j]).ToArray();
        }

        static void DrawLabel(ModelDoc2 m, double[] xf, SketchPlane p, Label l)
        {
            double[] a = ToSketch(xf, p, l.U, l.V);
            var t = m.InsertSketchText(a[0], a[1], 0, l.S, 0, 0, 0, 100, 100) as SketchText;
            if (t == null) throw new Exception("Could not write the label " + l.S);
            var f = (TextFormat)t.GetTextFormat();
            f.TypeFaceName = "Arial"; f.Bold = true; f.CharHeight = l.Em / 1.335 * MM;   // SOLIDWORKS's character height is less than the em: measured
            if (!t.SetTextFormat(false, f)) throw new Exception("Could not set the size of the label " + l.S);
        }

        static void DrawLoop(ModelDoc2 m, double[] xf, SketchPlane p, Loop l)
        {
            var sm = m.SketchManager;
            if (l.IsCircle)
            {
                double[] c = ToSketch(xf, p, l.C[0], l.C[1]);
                if (sm.CreateCircleByRadius(c[0], c[1], 0, l.R * MM) == null) throw new Exception("Circle failed");
                return;
            }
            var s = l.Pts.Select(q => ToSketch(xf, p, q[0], q[1])).ToList();
            for (int i = 0; i < s.Count; i++)
            {
                double[] a = s[i], b = s[(i + 1) % s.Count];
                sm.CreateLine(a[0], a[1], 0, b[0], b[1], 0);
            }
        }

        // Extrude or cut the closed sketch from op.From to op.To along the plane normal. The flags that say which
        // way are tried in turn, and the result is kept only if its faces lie inside that range.
        static void MakeFeature(ModelDoc2 m, string part, Op op, string sketch)
        {
            int axis = op.Plane == SketchPlane.Front ? 2 : op.Plane == SketchPlane.Top ? 1 : 0;
            bool fromPlane = Math.Abs(op.From) < 1e-9;
            int t0 = fromPlane ? (int)swStartConditions_e.swStartSketchPlane : (int)swStartConditions_e.swStartOffset;
            double offset = Math.Abs(op.From) * MM, depth = (op.To - op.From) * MM;
            var flips = fromPlane ? new[] { false } : new[] { op.From < 0, op.From >= 0 };
            foreach (bool flip in flips)
                foreach (bool rev in new[] { false, true })
                {
                    m.ClearSelection2(true);
                    if (!m.Extension.SelectByID2(sketch, "SKETCH", 0, 0, 0, false, 0, null, 0))
                        throw new Exception("Could not select " + sketch + " in " + part + " (flip " + flip + ", rev " + rev + "). Tree: " + TreeTail(m));
                    int before = m.GetFeatureCount();
                    Feature f = op.Cut
                        ? m.FeatureManager.FeatureCut4(true, false, rev, (int)swEndConditions_e.swEndCondBlind, 0, depth, 0,
                            false, false, false, false, 0, 0, false, false, false, false, false, true, true, true, true, false,
                            t0, offset, flip, false)
                        : m.FeatureManager.FeatureExtrusion3(true, false, rev, (int)swEndConditions_e.swEndCondBlind, 0, depth, 0,
                            false, false, false, false, 0, 0, false, false, false, false, true, true, true,
                            t0, offset, flip);
                    if (f == null) continue;
                    if (InRange(f, axis, op.From, op.To)) return;
                    Console.WriteLine("    landed outside " + op.From + ".." + op.To + ", trying the other way");
                    m.EditUndo2(1);
                    if (m.GetFeatureCount() != before) throw new Exception("Undo left a stray feature in " + part + ". Tree: " + TreeTail(m));
                }
            throw new Exception(string.Format("{0} failed in {1} ({2} plane, {3} to {4} mm).",
                op.Cut ? "Cut" : "Extrude", part, op.Plane, op.From, op.To));
        }

        // The last few features, for error messages.
        static string TreeTail(ModelDoc2 m)
        {
            var names = new List<string>();
            for (var f = (Feature)m.FirstFeature(); f != null; f = (Feature)f.GetNextFeature()) names.Add(f.Name + " [" + f.GetTypeName2() + "]");
            return string.Join(", ", names.Skip(Math.Max(0, names.Count - 6)));
        }

        // SOLIDWORKS merges a new side face with any coplanar neighbour, so a side face's box can be longer than the
        // feature. The end caps (planar, normal along the axis) keep their position when merged, so they must lie in
        // the range. Every side face must also overlap it: a cut that went the wrong way can end exactly on the boundary.
        static bool InRange(Feature f, int axis, double from, double to)
        {
            var faces = (object[])f.GetFaces();
            if (faces == null || faces.Length == 0) return false;
            bool overlap = true;
            foreach (Face2 face in faces)
            {
                var b = (double[])face.GetBox();
                double lo = b[axis] / MM, hi = b[axis + 3] / MM;
                var n = ((Surface)face.GetSurface()).IsPlane() ? (double[])face.Normal : null;
                if (n != null && Math.Abs(n[axis]) > 0.999)
                {
                    if (lo < from - 0.05 || hi > to + 0.05) return false;
                }
                else if (Math.Min(hi, to) - Math.Max(lo, from) < 0.005) overlap = false;
            }
            return overlap;
        }

        static void ExportStl(SldWorks app, ModelDoc2 m, string path)
        {
            int units = (int)swUserPreferenceIntegerValue_e.swExportStlUnits, quality = (int)swUserPreferenceIntegerValue_e.swSTLQuality;
            var toggles = new[] { swUserPreferenceToggle_e.swSTLBinaryFormat, swUserPreferenceToggle_e.swSTLShowInfoOnSave,
                                  swUserPreferenceToggle_e.swSTLPreview, swUserPreferenceToggle_e.swSTLDontTranslateToPositive };
            int unitsWas = app.GetUserPreferenceIntegerValue(units), qualityWas = app.GetUserPreferenceIntegerValue(quality);
            var was = toggles.ToDictionary(t => t, t => app.GetUserPreferenceToggle((int)t));
            try
            {
                app.SetUserPreferenceIntegerValue(units, (int)swLengthUnit_e.swMM);
                app.SetUserPreferenceIntegerValue(quality, (int)swSTLQuality_e.swSTLQuality_Fine);
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLBinaryFormat, true);
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLShowInfoOnSave, false);
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLPreview, false);
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swSTLDontTranslateToPositive, false);
                m.ClearSelection2(true);
                int err = 0, warn = 0;
                bool ok = m.Extension.SaveAs3(path, (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                    (int)swSaveAsOptions_e.swSaveAsOptions_Silent | (int)swSaveAsOptions_e.swSaveAsOptions_Copy, null, null, ref err, ref warn);
                if (!ok || err != 0) throw new Exception("STL export failed for " + path + " (error " + err + ")");
                Console.WriteLine("Saved " + path);
            }
            finally
            {
                app.SetUserPreferenceIntegerValue(units, unitsWas);
                app.SetUserPreferenceIntegerValue(quality, qualityWas);
                foreach (var t in toggles) app.SetUserPreferenceToggle((int)t, was[t]);
            }
        }

        // ------------------------------------------------------------ assembly
        static void MakeAssembly(SldWorks app, List<PartDef> parts, Dictionary<string, string> paths, string path)
        {
            // Load the parts without windows: each open window costs SOLIDWORKS over 1 GB, whatever is in it.
            var partTypes = new[] { (int)swDocumentTypes_e.swDocPART, (int)swDocumentTypes_e.swDocASSEMBLY };
            foreach (int t in partTypes) app.DocumentVisible(false, t);
            try {
            foreach (var d in parts)
            {
                int err = 0, warn = 0;
                var type = paths[d.Name].EndsWith(".SLDASM", StringComparison.OrdinalIgnoreCase) ? swDocumentTypes_e.swDocASSEMBLY : swDocumentTypes_e.swDocPART;
                if (app.OpenDoc6(paths[d.Name], (int)type, (int)swOpenDocOptions_e.swOpenDocOptions_Silent, "", ref err, ref warn) == null)
                    throw new Exception("Could not open " + paths[d.Name] + " (error " + err + ")");
            }
            } finally { foreach (int t in partTypes) app.DocumentVisible(true, t); }
            Console.WriteLine("Building assembly");
            string tpl = app.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swDefaultTemplateAssembly);
            var am = (ModelDoc2)app.NewDocument(tpl, 0, 0, 0);
            if (am == null) throw new Exception("Could not create an assembly. Set Tools > Options > Default Templates > Assembly.");
            var asm = (AssemblyDoc)am;
            var mu = (MathUtility)app.GetMathUtility();
            foreach (var d in parts)
            foreach (var q in d.Placements())
            {
                // AddComponent5 places the bounding-box centre, so insert anywhere and then set the transform.
                Component2 comp = asm.AddComponent5(paths[d.Name],
                    (int)swAddComponentConfigOptions_e.swAddComponentConfigOptions_CurrentSelectedConfig, "", false, "", 0, 0, 0);
                if (comp == null) throw new Exception("Could not insert " + d.Name);
                // SOLIDWORKS takes the rotation as rows acting on row vectors, so pass R transposed.
                var r = Library.Rotation(q);
                comp.Transform2 = (MathTransform)mu.CreateTransform(new double[] {
                    r[0, 0], r[1, 0], r[2, 0], r[0, 1], r[1, 1], r[2, 1], r[0, 2], r[1, 2], r[2, 2],
                    q[0] * MM, q[1] * MM, q[2] * MM, 1, 0, 0, 0 });
                comp.Select4(false, null, false);
                asm.FixComponent();
                am.ClearSelection2(true);
            }
            am.EditRebuild3();
            am.ShowNamedView2("*Isometric", (int)swStandardViews_e.swIsometricView);
            am.ViewZoomtofit2();
            SaveDoc(am, path);
        }

        static void WritePrintList(List<PartDef> parts, string path)
        {
            Func<string, string> q = s => "\"" + s.Replace("\"", "\"\"") + "\"";
            var lines = new List<string> { "Part,Description,Material,Size W x H x D mm,How to print" };
            foreach (var p in parts.Where(p => p.Printed))
            {
                var s = p.Size();
                lines.Add(string.Join(",", q(p.Name + (p.Placements().Count > 1 ? " x" + p.Placements().Count : "")), q(p.Description), q(p.Material),
                    q(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:F1} x {1:F1} x {2:F1}", s[0], s[1], s[2])), q(p.PrintNote)));
            }
            File.WriteAllLines(path, lines, System.Text.Encoding.UTF8);
            Console.WriteLine("Saved " + path);
        }

        // ------------------------------------------------------------ files
        static void CloseDocsIn(SldWorks app, string dir)
        {
            string full = Path.GetFullPath(dir).TrimEnd('\\') + "\\";
            Func<List<ModelDoc2>> inDir = () => ((object[])app.GetDocuments() ?? new object[0]).Cast<ModelDoc2>()
                .Where(d => (d.GetPathName() ?? "").StartsWith(full, StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => d.GetType() == (int)swDocumentTypes_e.swDocDRAWING ? 0 : d.GetType() == (int)swDocumentTypes_e.swDocASSEMBLY ? 1 : 2).ToList();
            for (int pass = 0; pass < 3; pass++)
            {
                var docs = inDir();
                if (docs.Count == 0) break;
                foreach (var d in docs.Select(x => new { Title = x.GetTitle(), Path = x.GetPathName() }).ToList())
                { Console.WriteLine("Closing open " + Path.GetFileName(d.Path)); app.CloseDoc(d.Title); }
            }
            var locked = Directory.GetFiles(full, "*.SLD*").Where(f =>
            {
                try { using (File.Open(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } return false; }
                catch (IOException) { return true; }
            }).ToList();
            if (locked.Count > 0)
                throw new Exception("These files are still locked, so they can't be rebuilt: " + string.Join(", ", locked.Select(Path.GetFileName)) +
                    ". Close them in SOLIDWORKS (or restart it), or use a different output folder.");
        }

        static void SaveDoc(ModelDoc2 m, string path)
        {
            int err = 0, warn = 0;
            if (!m.Extension.SaveAs3(path, (int)swSaveAsVersion_e.swSaveAsCurrentVersion, (int)swSaveAsOptions_e.swSaveAsOptions_Silent, null, null, ref err, ref warn) || err != 0)
                throw new Exception(string.Format("Could not save {0} (error {1}, warnings {2}).", path, err, warn));
            Console.WriteLine("Saved " + path);
        }
    }
}
#endif
