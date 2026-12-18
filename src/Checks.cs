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
                double edge = Parts.SdrXs(c).Max() + c.SdrW / 2 + c.SdrClr + c.PocketWallT + 1 + c.StrapSlotW;
                double room = c.RailOpening / 2 - 0.6 - c.FlangeT;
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

            // Switch base.
            double wall = (c.BaseW - c.SwW - 2 * c.SwClr) / 2;
            need(wall >= 2.4, string.Format("Base side walls are {0:F1} mm; need 2.4 mm. Widen --BaseW (max {1:F0} for the bed) or cut --SwClr.", wall, c.BedX - 1));
            need(c.BaseD >= c.SwD + c.SwClr + 4 + c.BackWall + 10, "Base is too shallow for the switch, its stops and a cable gap.");
            need(c.BaseDeck - c.FootRecess >= 2, "Deck under the foot seats is under 2 mm.");
            need(c.CableSlotW <= c.SwW && c.CableSlotH <= c.SwH, "Cable slot is bigger than the cavity.");
            foreach (var f in Parts.FootCentres(c))
                need(Math.Abs(f[0]) <= c.BaseW / 2, string.Format("Foot at x = {0:F1} is off the {1:F0} mm base.", f[0], c.BaseW));
            need(c.BaseW <= c.FrameWidth + 10, "Base is much wider than the frame.");

            // Top cap.
            need(c.CapW <= c.FrameWidth, "Top cap is wider than the frame.");
            need(c.CornerNotch >= c.FootSize && c.CornerNotch < c.FrameDepth / 3, "CornerNotch must clear a corner connector and leave the plate whole.");
            var fc = Parts.FanCentre(c);
            double lx = Parts.LipOuterX(c) - c.LipT, lf = Parts.LipFrontZ(c) - c.LipT, lb = Parts.LipBackZ(c) + c.LipT;
            double fr = Math.Max(c.Fan120Hole / 2, c.Fan120Screw / 2 * Math.Sqrt(2) + c.Fan120ScrewD / 2);
            need(fr + 3 <= lx && fc[1] + fr + 3 <= lf && fc[1] - fr - 3 >= lb, "The 120 mm fan doesn't fit inside the cap's lip.");
            need(60 + 1 <= lx && fc[1] + 60 + 1 <= lf && fc[1] - 60 - 1 >= lb,
                 "A 120 mm fan body under the cap would hit the lip.");
            var ants = Parts.AntennaCentres(c);
            foreach (var a in ants)
            {
                need(Dist(a, fc) >= fr + c.AntennaHoleD / 2 + 8, "An antenna bulkhead is too close to the fan.");
                need(Math.Abs(a[0]) + 10 <= lx && a[1] - 10 >= lb, "An antenna bulkhead is too close to the lip for its nut.");
            }
            return bad;
        }
    }
}
