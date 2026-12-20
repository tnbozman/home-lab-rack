// Program.cs - RackBuilder: every printed part of a 10-inch homelab rack for a Sophos XGS 88w
// and CS101-8, drawn in SOLIDWORKS from C# (the same pipeline as pine-tree's TreeBuilder).
//
// Usage: start SOLIDWORKS first, then
//   RackBuilder.exe [outputFolder] [--<any Cfg field> value] [--preview] [--scad] [--bambu]
//   --preview  print the parameters, part sizes and checks, then stop (no SOLIDWORKS needed)
//   --scad     also write OpenSCAD files of every part and the assembly to <outputFolder>\scad
//   --bambu    write the Bambu Studio project RackParts.3mf from the STLs already in <outputFolder> (a full build always does)
// The Preview build (RackBuilder.Preview.csproj) runs anywhere with .NET 10 and has no SOLIDWORKS code.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace RackBuilder
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                var cfg = new Cfg();
                string dir = cfg.Parse(args)
                    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SophosRack");
                cfg.Print();

                List<PartDef> parts = Parts.Build(cfg);
                PrintParts(cfg, parts);
                var bad = Checks.Run(cfg, parts);
                foreach (var b in bad) Console.WriteLine("PROBLEM: " + b);
                if (bad.Count > 0) { Console.WriteLine("Nothing was built. Change the parameters and run again."); return 3; }
                Console.WriteLine("Checks passed.");

                if (cfg.Scad) ScadWriter.Write(parts, Path.Combine(dir, "scad"));
                if (cfg.Bambu) BambuProject.Write(cfg, parts, dir);
                if (cfg.Preview) { Console.WriteLine("Preview only: SOLIDWORKS not used."); return 0; }
#if NO_SW
                Console.WriteLine("This is the Preview build, without SOLIDWORKS. Use --preview or --scad, or build RackBuilder.csproj on Windows.");
                return 0;
#else
                if (cfg.Only.Length > 0)
                {
                    var names = cfg.Only.Split(',').Select(s => s.Trim()).ToList();
                    var unknown = names.Where(n => !parts.Any(p => p.Name.Equals(n, StringComparison.OrdinalIgnoreCase))).ToList();
                    if (unknown.Count > 0) throw new ArgumentException("--Only: no part named " + string.Join(", ", unknown));
                    parts = parts.Where(p => names.Contains(p.Name, StringComparer.OrdinalIgnoreCase)).ToList();
                }
                dir = Path.GetFullPath(dir);   // SOLIDWORKS has its own working folder
                Directory.CreateDirectory(dir);
                return SwBuilder.Build(cfg, parts, dir);
#endif
            }
            catch (ArgumentException ex) { Console.WriteLine("Bad parameters: " + ex.Message); return 3; }
            catch (Exception ex) { Console.WriteLine("FAILED: " + ex); return 2; }
        }

        static void PrintParts(Cfg c, List<PartDef> parts)
        {
            var inv = CultureInfo.InvariantCulture;
            Console.WriteLine();
            Console.WriteLine("Part             Size W x H x D (mm)     Print");
            foreach (var p in parts)
            {
                var s = p.Size();
                Console.WriteLine(string.Format(inv, "{0,-16} {1,6:F1} x {2,5:F1} x {3,5:F1}   {4}", p.Name, s[0], s[1], s[2],
                    p.Printed ? p.Material + ": " + p.PrintNote : p.ImportFile != null ? "KWS part: print it from its MakerWorld project" : "reference block, not printed"));
            }
            if (c.OwnFrame >= 1)
                Console.WriteLine(string.Format(inv, "Rack: {0:F0}U rails from {1:F1} to {2:F1} mm above the floor; {3:F0} x {4:F0} x {5:F0} mm overall.",
                    c.RackU, c.RackBottom, c.RackTop, 2 * c.SkelX1, c.RackTop + c.EndH, c.FrameDepth + c.PanelT));
            else
                Console.WriteLine(string.Format(inv, "Rack: KWS Rack v2 frame, {0:F0}U rails from {1:F1} to {2:F1} mm above the floor (--RailBottom).",
                    c.RackU, c.RackBottom, c.RackTop));
            Console.WriteLine();
            Console.WriteLine("Hardware for RackBuilder's parts (KWS lists its own; buy a few spares):");
            foreach (var h in Parts.Hardware(c)) Console.WriteLine(string.Format(inv, "  {0,4} x {1,-46} {2}", h.Item1, h.Item2, h.Item3));
            Console.WriteLine();
        }
    }
}
