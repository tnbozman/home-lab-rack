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

        public double MinU { get { return IsCircle ? C[0] - R : Pts.Min(p => p[0]); } }
        public double MaxU { get { return IsCircle ? C[0] + R : Pts.Max(p => p[0]); } }
        public double MinV { get { return IsCircle ? C[1] - R : Pts.Min(p => p[1]); } }
        public double MaxV { get { return IsCircle ? C[1] + R : Pts.Max(p => p[1]); } }
    }

    public class Op
    {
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

        // Model bounding box of this operation: { xmin, ymin, zmin, xmax, ymax, zmax }.
        public double[] Box()
        {
            double u0 = Loops.Min(l => l.MinU), u1 = Loops.Max(l => l.MaxU);
            double v0 = Loops.Min(l => l.MinV), v1 = Loops.Max(l => l.MaxV);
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
        public string ImportFile;              // a library part (KWS): drawn from this file (STEP or STL), no Ops
        public string MeshFile;                // its STL, for sizes and OpenSCAD; null if there is none

        // A placement is { x, y, z, turn } or { x, y, z, turn, rx, ry, rz } (degrees, library parts).

        public PartDef Boss(SketchPlane p, double from, double to, params Loop[] loops)
        { Ops.Add(new Op { Plane = p, From = from, To = to, Loops = loops.ToList() }); return this; }
        public PartDef CutOut(SketchPlane p, double from, double to, params Loop[] loops)
        { Ops.Add(new Op { Cut = true, Plane = p, From = from, To = to, Loops = loops.ToList() }); return this; }

        // Bounding box of the bosses (cuts never make a part bigger).
        public double[] Box()
        {
            if (ImportFile != null) return MeshFile != null ? Library.StlBox(MeshFile) : new double[6];
            var bs = Ops.Where(o => !o.Cut).Select(o => o.Box()).ToList();
            return new[] { bs.Min(b => b[0]), bs.Min(b => b[1]), bs.Min(b => b[2]), bs.Max(b => b[3]), bs.Max(b => b[4]), bs.Max(b => b[5]) };
        }
        public double[] Size() { var b = Box(); return new[] { b[3] - b[0], b[4] - b[1], b[5] - b[2] }; }
    }
}
