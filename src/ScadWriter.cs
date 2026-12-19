// ScadWriter.cs - writes each part, and the assembly, as an OpenSCAD file from the same operations
// SOLIDWORKS draws. Lets you look at the parts (or export STL) on any computer: --scad.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace RackBuilder
{
    public static class ScadWriter
    {
        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        // Columns map the sketch's local u, v, normal to model x, y, z.
        static string Matrix(SketchPlane p)
        {
            switch (p)
            {
                case SketchPlane.Front: return "[[1,0,0,0],[0,1,0,0],[0,0,1,0],[0,0,0,1]]";
                case SketchPlane.Top: return "[[1,0,0,0],[0,0,1,0],[0,1,0,0],[0,0,0,1]]";
                default: return "[[0,0,1,0],[0,1,0,0],[1,0,0,0],[0,0,0,1]]";
            }
        }

        static string Shape2D(Loop l)
        {
            if (l.IsCircle) return "translate([" + N(l.C[0]) + "," + N(l.C[1]) + "]) circle(r=" + N(l.R) + ", $fn=96);";
            return "polygon([" + string.Join(",", l.Pts.Select(p => "[" + N(p[0]) + "," + N(p[1]) + "]")) + "]);";
        }

        static string Solid(Op o)
        {
            string two;
            if (o.Labels.Count > 0)
                two = "union() { " + string.Join(" ", o.Labels.Select(l => "translate([" + N(l.U) + "," + N(l.V) + "]) text(\"" + l.S + "\", size=" + N(l.H) + ", font=\"Arial:style=Bold\");")) + " }";
            else if (o.Cut || o.Loops.Count == 1) two = "union() { " + string.Join(" ", o.Loops.Select(Shape2D)) + " }";
            else two = "difference() { " + Shape2D(o.Loops[0]) + " " + string.Join(" ", o.Loops.Skip(1).Select(Shape2D)) + " }";
            return "multmatrix(" + Matrix(o.Plane) + ") translate([0,0," + N(o.From) + "]) linear_extrude(height=" + N(o.To - o.From) + ") " + two;
        }

        public static string Module(PartDef p)
        {
            var sb = new StringBuilder();
            sb.AppendLine("// " + p.Name + ": " + p.Description);
            sb.AppendLine("module " + p.Name + "() {");
            if (p.ImportFile != null)
            {
                if (p.MeshFile != null) sb.AppendLine("  import(\"" + p.MeshFile.Replace("\\", "/") + "\");");
                sb.AppendLine("}");
                return sb.ToString();
            }
            string body = Solid(p.Ops[0]);
            foreach (var o in p.Ops.Skip(1))
                body = (o.Cut ? "difference() {\n  " : "union() {\n  ") + body + "\n  " + Solid(o) + "\n}";
            sb.AppendLine(body);
            sb.AppendLine("}");
            return sb.ToString();
        }

        public static void Write(List<PartDef> parts, string dir)
        {
            Directory.CreateDirectory(dir);
            var all = new StringBuilder("// RackBuilder assembly\n");
            foreach (var p in parts)
            {
                string m = Module(p);
                File.WriteAllText(Path.Combine(dir, p.Name + ".scad"), m + p.Name + "();\n");
                all.AppendLine(m);
            }
            all.AppendLine("// RackBuilder works Y up; OpenSCAD shows Z up, so turn the rack upright.");
            all.AppendLine("rotate([90,0,0]) {");
            foreach (var p in parts)
                foreach (var q in p.Placements())
                    all.AppendLine("color(\"" + p.Color + "\") translate([" + N(q[0]) + "," + N(q[1]) + "," + N(q[2]) + "]) rotate([0," + (q[3] > 0 ? "180" : "0") + ",0]) "
                        + (q.Length > 4 ? "rotate([0,0," + N(q[6]) + "]) rotate([0," + N(q[5]) + ",0]) rotate([" + N(q[4]) + ",0,0]) " : "") + p.Name + "();");
            all.AppendLine("}");
            File.WriteAllText(Path.Combine(dir, "Assembly.scad"), all.ToString());
            System.Console.WriteLine("Wrote OpenSCAD files to " + dir);
        }
    }
}
