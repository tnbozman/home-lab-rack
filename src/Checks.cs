// Checks.cs - refuse designs that won't print or won't go together, before SOLIDWORKS is touched.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RackBuilder
{
    public static class Checks
    {
        static double Dist(double[] a, double[] b) { return Math.Sqrt(Math.Pow(a[0] - b[0], 2) + Math.Pow(a[1] - b[1], 2)); }

        // Returns the problems found; empty means the design is good.
        public static List<string> Run(Cfg c, List<PartDef> parts)
        {
            var bad = new List<string>();
            Action<bool, string> need = (ok, msg) => { if (!ok) bad.Add(msg); };

            // Every printed part fits the bed in some orientation (1 mm margin).
            var bed = new[] { c.BedX, c.BedY, c.BedZ }.OrderBy(v => v).ToArray();
            foreach (var p in parts.Where(p => p.Printed))
            {
                var s = p.Size().OrderBy(v => v).ToArray();
                need(s[0] <= bed[0] - 1 && s[1] <= bed[1] - 1 && s[2] <= bed[2] - 1, string.Format(
                    "{0} is {1:F0} x {2:F0} x {3:F0} mm and doesn't fit the {4:F0} x {5:F0} x {6:F0} mm bed.",
                    p.Name, s[2], s[1], s[0], bed[2], bed[1], bed[0]));
            }

            // Rack geometry.
            need(c.HoleSpacing < c.PanelWidth && c.RailOpening < c.HoleSpacing, "Rack sizes are inconsistent: need opening < hole spacing < panel width.");
            need(c.RackHoleSlot >= 0 && c.RackHoleSlot < 8, "RackHoleSlot should be 0-8 mm.");
            need(c.FlangeT >= 1.6, "FlangeT under 1.6 mm is too thin to print strong.");

            // Fan panel (only when it carries 40 mm fans).
            if (c.Fan40Count >= 1) {
            double fanEdge = Parts.FanXs(c).Max() + 20, fanRoom = c.RailOpening / 2 - 0.6 - c.FlangeT - 0.5;
            need(fanEdge <= fanRoom, string.Format(
                "{0:F0} fans at {1:F0} mm pitch reach {2:F1} mm from the centre, past the flanges at {3:F1} mm. Lower --Fan40Count or --Fan40Pitch.",
                c.Fan40Count, c.Fan40Pitch, fanEdge, fanRoom));
            need(c.Fan40Pitch >= 41, "Fan40Pitch under 41 mm makes the 40 mm fans collide.");
            need(c.Fan40Hole + 2 <= c.PanelHeight(1), "Fan40Hole is too big for a 1U panel.");
            }

            // Rack layout.
            var used = new Dictionary<int, string>();
            Action<double, int, string> take = (u, n, what) =>
            {
                for (int k = (int)u; k < (int)u + n; k++)
                {
                    need(k >= 1 && k <= (int)c.RackU, string.Format("{0} at U{1} is outside the {2:F0}U rack.", what, k, c.RackU));
                    string other;
                    if (used.TryGetValue(k, out other)) bad.Add(string.Format("U{0} holds both {1} and {2}.", k, other, what));
                    used[k] = what;
                }
            };
            take(c.XgsU, 2, "XGS 88w"); take(c.SdrU, 1, "SDR sled"); take(c.PiU, 2, "Pi blades"); take(c.BlankU, 1, "blank"); take(c.FanU, 1, "intake panel");
            need(c.XgsW <= c.RailOpening - 2 * c.FlangeT - 2, string.Format(
                "XGS 88w ({0:F0} mm) doesn't fit between the panel flanges ({1:F1} mm).", c.XgsW, c.RailOpening - 2 * c.FlangeT));
            need(c.XgsH <= 2 * c.UnitHeight - 2, "XGS 88w is taller than 2U.");

            // SDR sled.
            if (c.SdrCount >= 1)
            {
                double edge = c.RtlCount >= 1 ? Parts.RtlX(c) + Parts.PocketHalf(c, c.RtlW) : Parts.SdrXs(c).Max() + Parts.PocketHalf(c, c.SdrW);
                double room = c.RailOpening / 2 - 0.6 - c.FlangeT;
                need(Parts.SdrXs(c).Min() - Parts.PocketHalf(c, c.SdrW) >= -room, "The PlutoSky pockets run past the left tray wall. Cut --SdrGap or --RtlGap.");
                need(c.RtlCount < 1 || c.RtlWindow <= c.RtlH + 2, "RtlWindow is much taller than the RTL-SDR case.");
                need(edge <= room, string.Format("{0:F0} SDRs reach {1:F1} mm from the centre, past the tray walls at {2:F1} mm. Cut --SdrGap or --SdrCount.", c.SdrCount, edge, room));
                need(c.PanelGap / 2 + 1.5 + c.TrayT + c.SdrH <= c.PanelHeight(1) + c.PanelGap / 2 - 0.5,
                     string.Format("A {0:F0} mm tall SDR on the tray is taller than 1U.", c.SdrH));
                need(c.SdrWindowH <= c.SdrH - 2, "SdrWindowH is taller than the SDR case.");
            }

            // Pi blades.
            if (c.PiCount >= 1)
            {
                double wx = c.RailOpening / 2 - c.FlangeT - 2;
                double edge = Parts.PiXs(c).Max() + c.SledT / 2 + c.GripW;
                need(edge <= wx && -Parts.PiXs(c).Min() + c.SledT / 2 + c.GripW <= wx, string.Format(
                    "{0:F0} Pis at {1:F0} mm pitch need {2:F1} mm each side of the centre; the window gives {3:F1}. Cut --PiCount or --PiPitch.",
                    c.PiCount, c.PiPitch, edge, wx));
                need(c.PiPitch >= c.SledT + c.PiStandoffH + 1.6 + 17 + 1, string.Format(
                    "PiPitch {0:F0} is too tight for a Pi with its USB stack (needs about {1:F0} mm).", c.PiPitch, c.SledT + c.PiStandoffH + 1.6 + 18));
                need(Parts.SledH(c) >= 56 + 6, "The 2U sled is too short for a 56 mm Pi board.");
                need(c.SledL >= 85 + c.PiFrontInset && c.SledL <= c.GuideDepth, "SledL must hold the 85 mm board and fit the guides (GuideDepth).");
            }

            // Frame.
            need(Math.Abs(c.RackU / c.ModuleU - Math.Round(c.RackU / c.ModuleU)) < 1e-9, string.Format(
                "RackU {0:F0} isn't a whole number of {1:F0}U modules.", c.RackU, c.ModuleU));
            need(c.ModuleH <= c.BedX - 1, "A module side frame is taller than the bed.");
            double railW = c.PostX1 - c.PostX0, hx = c.HoleSpacing / 2;
            need(hx - c.InsertHoleD / 2 - c.PostX0 >= 2 && c.PostX1 - hx - c.InsertHoleD / 2 >= 2, string.Format(
                "The rail inserts leave under 2 mm of wall in the {0:F2} mm post.", railW));
            need(c.PostDepth - c.InsertPocket >= 4, "Under 4 mm of shoulder in front of the rail inserts.");
            need(railW - c.InsertPocket >= 4, "Under 4 mm of shoulder outside the splice inserts.");
            need(Parts.RearBoltZ(c) - (c.NutAF + c.NutClr) / 2 >= -c.FrameDepth + c.PostDepth / 2 + c.InsertHoleD / 2 + 1.5,
                 "RearPostDepth is too thin for the splice insert and the end-bolt nut side by side.");
            // Features along each post must not run into each other (y ranges from a post end).
            double rr = c.InsertHoleD / 2, nutH = c.NutT + c.NutClr;
            need(Parts.RailHoleYs(c).All(y => Math.Abs(y - c.SpliceY) >= 2 * rr + 1), "A splice insert runs into a rail insert.");
            need(c.PegH + 0.4 <= 6.35 - rr - 0.5, "Peg holes reach the first rail insert.");

            need(c.BraceY - c.BraceH / 2 >= c.SpliceY + rr + 1 && c.BraceY + c.BraceH / 2 <= c.ModuleH / 2,
                 "The brace must sit between the splice insert and the middle of the module.");
            need(c.BraceY - c.BraceH / 2 >= c.EndNutY + nutH / 2, "The brace covers the rear-post nut slot.");
            need(2 * c.SpliceY + 2 * rr < c.ModuleH, "Splice inserts at both ends of a post overlap.");
            need(c.LadderT >= 3 && c.LadderT <= railW, "LadderT must be 3 mm up to the post width.");
            need(c.FrameDepth >= c.XgsD + c.PanelT + 30, string.Format(
                "FrameDepth {0:F0} leaves under 30 mm behind the XGS for its power lead.", c.FrameDepth));
            need(c.BraceDepth <= c.PostDepth + 2, "BraceDepth is much deeper than the rear post.");

            // Switch base.
            double wall = (c.BaseW - c.SwW - 2 * c.SwClr) / 2;
            need(wall >= 2.4, string.Format("Base side walls are {0:F1} mm; need 2.4 mm. Cut --SwClr.", wall));
            need(c.BaseD >= c.SwD + c.SwClr + 4 + 20, "Base is too shallow for the switch, its stops and room for leads.");
            need(c.BaseDeck - c.CounterboreDepth >= 3, "Deck left above the counterbores is under 3 mm.");

            // Top cap.
            var fc = Parts.FanCentre(c);
            double fr = Math.Max(c.Fan120Hole / 2, c.Fan120Screw / 2 * Math.Sqrt(2) + c.Fan120ScrewD / 2);
            need(60 + 1 <= c.PostX0 && fc[1] + 60 + 1 <= -c.PostDepth && fc[1] - 60 - 1 >= -c.FrameDepth + c.RearPostDepth,
                 "The 120 mm fan doesn't fit between the posts under the cap.");
            foreach (var a2 in Parts.AntennaCentres(c))
            {
                need(Dist(a2, fc) >= fr + c.AntennaHoleD / 2 + 8, "An antenna bulkhead is too close to the fan.");
                need(Math.Abs(a2[0]) + 10 <= c.PostX0 && a2[1] - 10 >= -c.FrameDepth + c.RearPostDepth, "An antenna bulkhead is too close to a post for its nut.");
            }
            return bad;
        }
    }
}
