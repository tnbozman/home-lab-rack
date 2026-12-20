// Mesh.cs - triangle meshes from STL files, turned to their print orientation, and the overhangs that would need
// supports. Used by BambuProject.cs; no SOLIDWORKS code, so the Preview build has it too.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace RackBuilder
{
    public class Mesh
    {
        public List<double[]> V = new List<double[]>();   // vertices
        public List<int[]> T = new List<int[]>();          // triangles, by vertex index, counter-clockwise from outside

        // Binary or ASCII STL. Corners closer than 0.1 um are merged, so neighbouring triangles share vertices.
        public static Mesh ReadStl(string path)
        {
            var m = new Mesh();
            var index = new Dictionary<(long, long, long), int>();
            Func<double, double, double, int> vert = (x, y, z) =>
            {
                var key = ((long)Math.Round(x * 1e4), (long)Math.Round(y * 1e4), (long)Math.Round(z * 1e4));
                int i;
                if (!index.TryGetValue(key, out i)) { i = m.V.Count; index[key] = i; m.V.Add(new[] { x, y, z }); }
                return i;
            };
            byte[] b = File.ReadAllBytes(path);
            uint n = b.Length >= 84 ? BitConverter.ToUInt32(b, 80) : 0;
            if (b.Length >= 84 && b.Length == 84 + 50L * n)
            {
                for (int t = 0; t < n; t++)
                {
                    int o = 84 + 50 * t + 12;
                    var c = new int[3];
                    for (int k = 0; k < 3; k++, o += 12)
                        c[k] = vert(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4), BitConverter.ToSingle(b, o + 8));
                    m.Add(c);
                }
            }
            else
            {
                var c = new List<int>();
                foreach (var line in File.ReadLines(path))
                {
                    var f = line.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    if (f.Length != 4 || f[0] != "vertex") continue;
                    c.Add(vert(double.Parse(f[1], CultureInfo.InvariantCulture), double.Parse(f[2], CultureInfo.InvariantCulture),
                               double.Parse(f[3], CultureInfo.InvariantCulture)));
                    if (c.Count == 3) { m.Add(c.ToArray()); c.Clear(); }
                }
            }
            if (m.T.Count == 0) throw new InvalidDataException(path + " has no triangles.");
            return m;
        }

        void Add(int[] c) { if (c[0] != c[1] && c[1] != c[2] && c[0] != c[2]) T.Add(c); }

        // Rows of the rotation that puts the given face on the bed, in Bambu Studio's axes (X right, Y to the back, Z up).
        // A face on the bed points down; the rack's front faces the front of the bed, or its top the back of the bed.
        public static double[][] PrintRotation(string face)
        {
            if (face == null || face.Length != 2 || "+-".IndexOf(face[0]) < 0 || "xyz".IndexOf(face[1]) < 0)
                throw new ArgumentException("PrintFace must be one of -x +x -y +y -z +z, not " + (face ?? "nothing"));
            var d = new double[3];
            d["xyz".IndexOf(face[1])] = face[0] == '+' ? 1 : -1;
            double[] z = { -d[0], -d[1], -d[2] };
            double[] y = face[1] == 'y' ? new double[] { 0, 0, -1 } : new double[] { 0, 1, 0 };
            double[] x = { y[1] * z[2] - y[2] * z[1], y[2] * z[0] - y[0] * z[2], y[0] * z[1] - y[1] * z[0] };
            return new[] { x, y, z };
        }

        // A copy turned by these rows, centred on x = y = 0 and standing on z = 0.
        public Mesh Turned(double[][] r)
        {
            var m = new Mesh { T = T };
            foreach (var v in V) m.V.Add(new[] { Dot(r[0], v), Dot(r[1], v), Dot(r[2], v) });
            var b = m.Box();
            double cx = (b[0] + b[3]) / 2, cy = (b[1] + b[4]) / 2;
            foreach (var v in m.V) { v[0] -= cx; v[1] -= cy; v[2] -= b[2]; }
            return m;
        }

        static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }

        public double[] Box()
        {
            var b = new[] { double.MaxValue, double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, double.MinValue };
            foreach (var v in V)
                for (int k = 0; k < 3; k++) { b[k] = Math.Min(b[k], v[k]); b[k + 3] = Math.Max(b[k + 3], v[k]); }
            return b;
        }

        // Flat faces that point straight down, above the bed (z up): each patch of connected triangles big enough to
        // sag, at least minW across both ways and minArea in all. Small holes and vent slots bridge; these don't.
        // Returns { height, area, x0, y0, x1, y1 } per patch.
        public List<double[]> Overhangs(double minW = 5, double minArea = 100)
        {
            var down = new List<int>();
            var area = new Dictionary<int, double>();
            for (int i = 0; i < T.Count; i++)
            {
                double[] a = V[T[i][0]], b = V[T[i][1]], c = V[T[i][2]];
                double ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2], vx = c[0] - a[0], vy = c[1] - a[1], vz = c[2] - a[2];
                double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx, len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len < 1e-12 || nz / len > -0.999 || Math.Min(a[2], Math.Min(b[2], c[2])) < 0.05) continue;
                down.Add(i);
                area[i] = len / 2;
            }
            // join triangles that share an edge
            var byEdge = new Dictionary<(int, int), List<int>>();
            foreach (int i in down)
                for (int k = 0; k < 3; k++)
                {
                    int p = T[i][k], q = T[i][(k + 1) % 3];
                    var e = p < q ? (p, q) : (q, p);
                    List<int> l;
                    if (!byEdge.TryGetValue(e, out l)) byEdge[e] = l = new List<int>();
                    l.Add(i);
                }
            var seen = new HashSet<int>();
            var patches = new List<double[]>();
            foreach (int s in down)
            {
                if (!seen.Add(s)) continue;
                var todo = new Stack<int>(new[] { s });
                double sum = 0, x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z = V[T[s][0]][2];
                while (todo.Count > 0)
                {
                    int i = todo.Pop();
                    sum += area[i];
                    for (int k = 0; k < 3; k++)
                    {
                        var v = V[T[i][k]];
                        x0 = Math.Min(x0, v[0]); y0 = Math.Min(y0, v[1]); x1 = Math.Max(x1, v[0]); y1 = Math.Max(y1, v[1]);
                        int p = T[i][k], q = T[i][(k + 1) % 3];
                        foreach (int j in byEdge[p < q ? (p, q) : (q, p)])
                            if (seen.Add(j)) todo.Push(j);
                    }
                }
                if (sum >= minArea && x1 - x0 >= minW && y1 - y0 >= minW) patches.Add(new[] { z, sum, x0, y0, x1, y1 });
            }
            return patches.OrderBy(q => q[0]).ToList();
        }
    }
}
