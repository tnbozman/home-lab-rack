// Geometry.cs - parts as a list of extrude and cut operations, in plain C#, so they can be checked,
// written to OpenSCAD and drawn in SOLIDWORKS from the same numbers.
//
// Model axes, mm: X left to right (0 = rack centre line), Y up, Z towards the front.
// A sketch plane is named by its normal: Front = XY plane (normal Z), Top = XZ (normal Y), Right = YZ (normal X).
// Sketch coordinates (U, V) on each plane:  Front U = X, V = Y.   Top U = X, V = Z.   Right U = Z, V = Y.
// An operation extrudes its loops from N = From to N = To along the plane's normal.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RackBuilder
{
    public enum SketchPlane { Front, Top, Right }

    // One closed profile: a polygon (Pts) or a circle (R > 0 at C).
    public class Loop
    {
        public List<double[]> Pts;
        public double[] C;
        public double R;
        public bool IsCircle { get { return R > 0; } }

        public static Loop Poly(IEnumerable<double[]> pts) { return new Loop { Pts = pts.ToList() }; }
        public static Loop Circle(double u, double v, double r) { return new Loop { C = new[] { u, v }, R = r }; }
        public static Loop Rect(double u0, double v0, double u1, double v1)
        {
            return Poly(new[] { new[] { Math.Min(u0, u1), Math.Min(v0, v1) }, new[] { Math.Max(u0, u1), Math.Min(v0, v1) },
                                new[] { Math.Max(u0, u1), Math.Max(v0, v1) }, new[] { Math.Min(u0, u1), Math.Max(v0, v1) } });
        }
        // Rectangle with its corners chamfered by ch.
        public static Loop ChamferRect(double u0, double v0, double u1, double v1, double ch)
        {
            double a = Math.Min(u0, u1), b = Math.Max(u0, u1), c = Math.Min(v0, v1), d = Math.Max(v0, v1);
            return Poly(new[] { new[] { a + ch, c }, new[] { b - ch, c }, new[] { b, c + ch }, new[] { b, d - ch },
                                new[] { b - ch, d }, new[] { a + ch, d }, new[] { a, d - ch }, new[] { a, c + ch } });
        }
        // Rounded slot along U: centre (u, v), straight length len between the arc centres, diameter d.
        public static Loop Slot(double u, double v, double len, double d, int seg = 12)
        {
            var pts = new List<double[]>();
            double r = d / 2;
            for (int i = 0; i <= seg; i++) { double a = -Math.PI / 2 + Math.PI * i / seg; pts.Add(new[] { u + len / 2 + r * Math.Cos(a), v + r * Math.Sin(a) }); }
            for (int i = 0; i <= seg; i++) { double a = Math.PI / 2 + Math.PI * i / seg; pts.Add(new[] { u - len / 2 + r * Math.Cos(a), v + r * Math.Sin(a) }); }
            return Poly(pts);
        }

        public bool Contains(double u, double v)
        {
            if (IsCircle) return (u - C[0]) * (u - C[0]) + (v - C[1]) * (v - C[1]) <= R * R;
            bool inside = false;
            for (int i = 0, j = Pts.Count - 1; i < Pts.Count; j = i++)
                if (Pts[i][1] > v != Pts[j][1] > v && u < (Pts[j][0] - Pts[i][0]) * (v - Pts[i][1]) / (Pts[j][1] - Pts[i][1]) + Pts[i][0]) inside = !inside;
            return inside;
        }

        public double MinU { get { return IsCircle ? C[0] - R : Pts.Min(p => p[0]); } }
        public double MaxU { get { return IsCircle ? C[0] + R : Pts.Max(p => p[0]); } }
        public double MinV { get { return IsCircle ? C[1] - R : Pts.Min(p => p[1]); } }
        public double MaxV { get { return IsCircle ? C[1] + R : Pts.Max(p => p[1]); } }
    }

    // Engraved text (Arial Bold) on the Front plane: (U, V) is the left end of its baseline, H the height of a capital.
    public class Label
    {
        public string S; public double U, V, H;
        const double CapPerEm = 0.716;
        public double Em { get { return H / CapPerEm; } }
        public double W { get { return S.Sum(ch => Advance(ch)) * Em; } }
        static double Advance(char c)
        {
            if (char.IsDigit(c)) return 0.556;
            if (char.IsLower(c)) return "ijl".IndexOf(c) >= 0 ? 0.278 : "ft".IndexOf(c) >= 0 ? 0.333 : c == 'r' ? 0.389 : c == 'm' ? 0.889 : c == 'w' ? 0.778
                                      : "aceksvxyz".IndexOf(c) >= 0 ? 0.556 : 0.611;
            switch (c)
            {
                case ' ': case 'I': return 0.278;
                case '-': case '(': case ')': return 0.333;
                case '<': case '>': return 0.584;
                case 'E': case 'P': case 'S': case 'V': case 'X': case 'Y': return 0.667;
                case 'F': case 'L': case 'T': case 'Z': return 0.611;
                case 'M': return 0.833; case 'W': return 0.944;
                case 'G': case 'O': case 'Q': return 0.778;
                default: return 0.722;
            }
        }
        // where: -1 = (u, v) is the left end, 0 = the middle, 1 = the right end
        public static Label At(string s, double u, double v, double h, int where)
        {
            var l = new Label { S = s, V = v, H = h };
            l.U = u - (where + 1) / 2.0 * l.W;
            return l;
        }
    }

    public class Op
    {
        public List<Label> Labels = new List<Label>();   // a cut of text instead of loops
        public bool Cut;
        public SketchPlane Plane;
        public List<Loop> Loops = new List<Loop>();   // a boss: one outer loop, any further loops are holes in it
        public double From, To;                        // along the plane normal, From < To
        public string Note = "";

        // Map sketch (u, v) at normal n to model (x, y, z).
        public static double[] ToModel(SketchPlane p, double u, double v, double n)
        {
            switch (p)
            {
                case SketchPlane.Front: return new[] { u, v, n };
                case SketchPlane.Top: return new[] { u, n, v };
                default: return new[] { n, v, u };
            }
        }

        public bool Contains(double x, double y, double z)
        {
            double u = Plane == SketchPlane.Right ? z : x, v = Plane == SketchPlane.Top ? z : y;
            double n = Plane == SketchPlane.Front ? z : Plane == SketchPlane.Top ? y : x;
            if (n < From || n > To) return false;
            if (Cut) return Loops.Any(l => l.Contains(u, v));
            return Loops[0].Contains(u, v) && !Loops.Skip(1).Any(l => l.Contains(u, v));
        }

        // Model bounding box of this operation: { xmin, ymin, zmin, xmax, ymax, zmax }.
        public double[] Box()
        {
            bool text = Loops.Count == 0;   // labels only; Contains leaves them out, as too small to matter for the volume
            double u0 = text ? Labels.Min(l => l.U) : Loops.Min(l => l.MinU), u1 = text ? Labels.Max(l => l.U + l.W) : Loops.Max(l => l.MaxU);
            double v0 = text ? Labels.Min(l => l.V) : Loops.Min(l => l.MinV), v1 = text ? Labels.Max(l => l.V + l.H) : Loops.Max(l => l.MaxV);
            double[] a = ToModel(Plane, u0, v0, From), b = ToModel(Plane, u1, v1, To);
            return new[] { Math.Min(a[0], b[0]), Math.Min(a[1], b[1]), Math.Min(a[2], b[2]),
                           Math.Max(a[0], b[0]), Math.Max(a[1], b[1]), Math.Max(a[2], b[2]) };
        }
    }

    public class PartDef
    {
        public string Name = "", Description = "", Material = "PETG";
        public bool Printed = true;            // false: a reference block (a device), not exported for printing
        public string PrintNote = "";          // orientation and supports
        // How it goes on the bed, for the Bambu Studio project (BambuProject.cs). PrintFace is the face that lies on the bed:
        // "-y" bottom, "+y" top, "+z" front, "-z" back, "-x" left, "+x" right (an imported part: in its file's axes).
        public string PrintFace;
        public bool PrintDiagonal;             // may lie at 45 degrees when it won't fit straight
        public bool PrintBrim;                 // tall on a small footprint: a brim
        public bool PrintSupport;              // has flat overhangs that need supports (PETG, with a PLA interface)
        public int PrintStage = 9;             // the docs/BUILD.md stage that first needs it: a stage's parts share plates
        public List<Op> Ops = new List<Op>();
        public double[] At = { 0, 0, 0 };      // where the part's origin sits in the assembly
        // Instances in the assembly: { x, y, z, turn } each, turn = 1 for a half turn about the vertical axis.
        // Empty means one instance at At.
        public List<double[]> Instances = new List<double[]>();
        public List<double[]> Placements()
        {
            return Instances.Count > 0 ? Instances : new List<double[]> { new[] { At[0], At[1], At[2], 0 } };
        }
        public string Color = "#f7b600";
        public string ImportFile;              // a library part (KWS): drawn from this file (STEP or STL); any Ops are then made on it, in the file's axes
        public Op Stock;                       // with Ops on an imported part: a plain solid block of the file that holds every cut, to check the volume
        public double[] FileBox;               // its size, for a part with no mesh
        public double[] KeepZ;                 // keep only the file's bodies that lie between these heights (file z, mm); null = all
        public string MeshFile;                // its STL, for sizes and OpenSCAD; null if there is none

        // A placement is { x, y, z, turn } or { x, y, z, turn, rx, ry, rz } (degrees, library parts).

        public PartDef Boss(SketchPlane p, double from, double to, params Loop[] loops)
        { Ops.Add(new Op { Plane = p, From = from, To = to, Loops = loops.ToList() }); return this; }
        public PartDef CutOut(SketchPlane p, double from, double to, params Loop[] loops)
        { Ops.Add(new Op { Cut = true, Plane = p, From = from, To = to, Loops = loops.ToList() }); return this; }

        // Bounding box of the bosses (cuts never make a part bigger).
        public double[] Box()
        {
            if (ImportFile != null) return MeshFile != null ? Library.StlBox(MeshFile) : FileBox ?? new double[6];
            var bs = Ops.Where(o => !o.Cut).Select(o => o.Box()).ToList();
            return new[] { bs.Min(b => b[0]), bs.Min(b => b[1]), bs.Min(b => b[2]), bs.Max(b => b[3]), bs.Max(b => b[4]), bs.Max(b => b[5]) };
        }
        // Volume in mm3 from the operations alone, by sampling a million points (always the same ones), to check the part
        // SOLIDWORKS made. tol: 4 standard errors plus 0.5 %. It sees a missing vent grid, not a missing screw hole.
        public double Volume(out double tol)
        {
            var b = Box();
            var boxes = Ops.Select(o => o.Box()).ToArray();
            var rnd = new Random(1);
            const int N = 1000000;
            int hit = 0;
            for (int i = 0; i < N; i++)
            {
                double x = b[0] + rnd.NextDouble() * (b[3] - b[0]), y = b[1] + rnd.NextDouble() * (b[4] - b[1]), z = b[2] + rnd.NextDouble() * (b[5] - b[2]);
                for (int k = Ops.Count - 1; k >= 0; k--)   // the last operation that covers the point decides
                {
                    var q = boxes[k];
                    if (x < q[0] || x > q[3] || y < q[1] || y > q[4] || z < q[2] || z > q[5] || !Ops[k].Contains(x, y, z)) continue;
                    if (!Ops[k].Cut) hit++;
                    break;
                }
            }
            double box = (b[3] - b[0]) * (b[4] - b[1]) * (b[5] - b[2]), f = hit / (double)N;
            tol = 4 * box * Math.Sqrt(f * (1 - f) / N) + 0.005 * box * f;
            return box * f;
        }
        public double[] Size() { var b = Box(); return new[] { b[3] - b[0], b[4] - b[1], b[5] - b[2] }; }
    }
}
