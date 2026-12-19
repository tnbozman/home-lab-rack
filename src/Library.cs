// Library.cs - parts we don't generate, placed in the assembly from files on your own computer: the KWS
// Rack v2 frame and its accessories, or any other STL. The repo holds only where each file goes
// (kws/layout.csv), never the files, because KWS is under the MakerWorld Exclusive License.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace RackBuilder
{
    public static class Library
    {
        // layout.csv: one placement per line; a line starting with '#' is a comment.
        //   name, file, x, y, z, rx, ry, rz, color[, mesh[, zfrom, zto]]
        // name: a part name (letters, digits, _); the same name on several lines places the same file again.
        // file: relative to the library folder (--KwsDir): STEP, 3MF or STL. Rotations in degrees, applied x then y then z, about the
        // file's own origin, before the move. RackBuilder axes: x right, y up, z toward the front; the rail front
        // face is z = 0, x = 0 is the rack centre and y = RailBottom is the bottom of the lowest U.
        public static List<PartDef> Load(Cfg c)
        {
            var parts = new Dictionary<string, PartDef>(StringComparer.OrdinalIgnoreCase);
            var order = new List<PartDef>();
            if (!File.Exists(c.KwsLayout)) { Console.WriteLine("No library layout at " + c.KwsLayout + ": no KWS parts placed."); return order; }
            var inv = CultureInfo.InvariantCulture;
            int n = 0;
            foreach (string raw in File.ReadAllLines(c.KwsLayout))
            {
                n++;
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;   // a colour like #8a9099 is not a comment
                var f = line.Split(',').Select(s => s.Trim()).ToArray();
                if (f.Length < 8) throw new ArgumentException(c.KwsLayout + " line " + n + ": need name, file, x, y, z, rx, ry, rz[, color]");
                string path = Path.GetFullPath(Path.Combine(c.KwsDir, f[1]));
                var v = f.Skip(2).Take(6).Select(s => double.Parse(s, inv)).ToArray();
                PartDef p;
                if (!parts.TryGetValue(f[0], out p))
                {
                    if (!File.Exists(path)) { Console.WriteLine("Library file missing, skipped: " + path); continue; }
                    p = new PartDef { Name = f[0], Description = "KWS: " + Path.GetFileName(path), Printed = false,
                                      Material = "from KWS", ImportFile = path, MeshFile = MeshFor(path, f.Length > 9 && f[9].Length > 0 ? Path.GetFullPath(Path.Combine(c.KwsDir, f[9])) : null),
                                      Color = f.Length > 8 && f[8].Length > 0 ? f[8] : "#8a9099" };
                    if (f.Length > 11 && f[10].Length > 0) p.KeepZ = new[] { double.Parse(f[10], inv), double.Parse(f[11], inv) };
                    if (p.MeshFile == null && p.Name != "PI_KEYSTONE_2") Console.WriteLine("No STL beside " + Path.GetFileName(path) + ": the OpenSCAD preview leaves it out (tools/make_stl.py makes one).");
                    if (p.Name == "PI_KEYSTONE_2") Parts.KeystonePorts(c, p);
                    parts[f[0]] = p;
                    order.Add(p);
                }
                p.Instances.Add(new[] { v[0], v[1], v[2], 0, v[3], v[4], v[5] });
            }
            return order;
        }

        // The mesh for sizes and the OpenSCAD preview: the file itself if it is an STL, else an STL beside it with
        // the same name (tools/make_stl.py writes one from a STEP or 3MF). SOLIDWORKS imports the file itself.
        static string MeshFor(string path, string mesh = null)
        {
            if (mesh != null && File.Exists(mesh)) return mesh;   // the layout's own mesh column, e.g. the frame without its base
            if (path.EndsWith(".stl", StringComparison.OrdinalIgnoreCase)) return path;
            string stl = Path.ChangeExtension(path, ".stl");
            return File.Exists(stl) ? stl : null;
        }

        // Bounding box of an STL (binary or ASCII), in its own coordinates: minx, miny, minz, maxx, maxy, maxz.
        public static double[] StlBox(string path)
        {
            var b = new[] { double.MaxValue, double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, double.MinValue };
            Action<double, double, double> add = (x, y, z) =>
            {
                b[0] = Math.Min(b[0], x); b[1] = Math.Min(b[1], y); b[2] = Math.Min(b[2], z);
                b[3] = Math.Max(b[3], x); b[4] = Math.Max(b[4], y); b[5] = Math.Max(b[5], z);
            };
            if (!path.EndsWith(".stl", StringComparison.OrdinalIgnoreCase)) return new double[6];
            byte[] data = File.ReadAllBytes(path);
            bool binary = data.Length >= 84 && 84 + 50L * BitConverter.ToUInt32(data, 80) == data.Length;
            if (binary)
            {
                uint tris = BitConverter.ToUInt32(data, 80);
                for (long t = 0; t < tris; t++)
                    for (int k = 0; k < 3; k++)
                    {
                        long o = 84 + t * 50 + 12 + k * 12;
                        add(BitConverter.ToSingle(data, (int)o), BitConverter.ToSingle(data, (int)o + 4), BitConverter.ToSingle(data, (int)o + 8));
                    }
            }
            else
                foreach (string l in File.ReadLines(path))
                {
                    var s = l.Trim();
                    if (!s.StartsWith("vertex")) continue;
                    var v = s.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    add(double.Parse(v[1], CultureInfo.InvariantCulture), double.Parse(v[2], CultureInfo.InvariantCulture), double.Parse(v[3], CultureInfo.InvariantCulture));
                }
            return b[0] == double.MaxValue ? new double[6] : b;
        }

        // Rotation of a placement as a 3x3 matrix (p' = R p): the half turn first, then rx, ry, rz in degrees.
        public static double[,] Rotation(double[] q)
        {
            double rx = q.Length > 4 ? q[4] : 0, ry = q.Length > 5 ? q[5] : 0, rz = q.Length > 6 ? q[6] : 0;
            var r = Mul(Rz(rz), Mul(Ry(ry), Rx(rx)));
            return q[3] > 0 ? Mul(Ry(180), r) : r;
        }
        static double[,] Rx(double d) { double a = d * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a); return new[,] { { 1, 0, 0 }, { 0, c, -s }, { 0, s, c } }; }
        static double[,] Ry(double d) { double a = d * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a); return new[,] { { c, 0, s }, { 0, 1, 0 }, { -s, 0, c } }; }
        static double[,] Rz(double d) { double a = d * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a); return new[,] { { c, -s, 0 }, { s, c, 0 }, { 0, 0, 1 } }; }
        static double[,] Mul(double[,] a, double[,] b)
        {
            var m = new double[3, 3];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) for (int k = 0; k < 3; k++) m[i, j] += a[i, k] * b[k, j];
            return m;
        }
    }
}
