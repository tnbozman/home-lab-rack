// Parts.cs - the rack's custom parts, built from Cfg. Each part is modelled in its own coordinates
// (see Geometry.cs for the axes) and placed in the assembly by PartDef.At.
using System;
using System.Collections.Generic;
using System.Linq;

namespace RackBuilder
{
    public static class Parts
    {
        const SketchPlane F = SketchPlane.Front, T = SketchPlane.Top, R = SketchPlane.Right;

        public static List<PartDef> Build(Cfg c)
        {
            var list = new List<PartDef>
            {
                SwitchBase(c),
                TopCap(c),
                FanPanel(c),
                BlankPanel(c),
                XgsBlock(c),
                SwitchBlock(c),
            };
            return list;
        }

        // x of the rail holes, and the y of the two holes per U that a panel uses (EIA-310: 6.35 and 38.1 above the unit edge).
        static IEnumerable<double> PanelHoleYs(Cfg c, int u)
        {
            for (int k = 0; k < u; k++) { yield return k * c.UnitHeight + 6.35; yield return k * c.UnitHeight + 38.1; }
        }

        // A plain n-U faceplate: front face at z = 0, back at -PanelT, bottom of its rack unit at y = 0.
        // Slotted rail holes, and two flanges behind it just inside the rail opening to stiffen it.
        static PartDef Panel(Cfg c, string name, int u, string description)
        {
            double h = u * c.UnitHeight, g = c.PanelGap / 2, w = c.PanelWidth / 2;
            var p = new PartDef { Name = name, Description = description, Material = "PETG",
                                  PrintNote = "Face down, flanges up, no supports" };
            p.Boss(F, -c.PanelT, 0, Loop.Rect(-w, g, w, h - g));
            double fo = c.RailOpening / 2 - 0.6, fi = fo - c.FlangeT;
            p.Boss(F, -c.PanelT - c.FlangeDepth, -c.PanelT + 0.01, Loop.Rect(-fo, g + 2, -fi, h - g - 2));
            p.Boss(F, -c.PanelT - c.FlangeDepth, -c.PanelT + 0.01, Loop.Rect(fi, g + 2, fo, h - g - 2));
            var holes = new List<Loop>();
            foreach (double y in PanelHoleYs(c, u))
                foreach (double s in new[] { -1.0, 1.0 })
                    holes.Add(Loop.Slot(s * c.HoleSpacing / 2, y, c.RackHoleSlot, c.RackHoleD));
            p.CutOut(F, -c.PanelT - 1, 1, holes.ToArray());
            p.At = new[] { 0, 0, c.HrUnit + 0.0 };   // rails stand one HomeRacker unit in front of the frame
            return p;
        }

        // 1U intake at the bottom. Default (Fan40Count = 0): a passive vented intake, because 40 mm fans can't be
        // made quiet; the slow 120 mm fan in the top cap pulls air in through it. With --Fan40Count n it takes
        // n x 40 mm fans screwed to the back of the panel instead.
        static PartDef FanPanel(Cfg c)
        {
            if (c.Fan40Count < 1) return IntakePanel(c);
            var p = Panel(c, "FAN_PANEL_1U", 1, (int)c.Fan40Count + " x 40 mm intake fans, 1U");
            double y = c.UnitHeight / 2, s = c.Fan40Screw / 2;
            var holes = new List<Loop>();
            foreach (double x in FanXs(c))
            {
                holes.Add(Loop.Circle(x, y, c.Fan40Hole / 2));
                foreach (double dx in new[] { -s, s }) foreach (double dy in new[] { -s, s })
                    holes.Add(Loop.Circle(x + dx, y + dy, c.Fan40ScrewD / 2));
            }
            p.CutOut(F, -c.PanelT - 1, 1, holes.ToArray());
            p.At[1] = c.UBottom((int)c.FanU);
            return p;
        }

        // Passive intake: three rows of slots across the opening, as much open area as a 1U panel allows.
        static PartDef IntakePanel(Cfg c)
        {
            var p = Panel(c, "INTAKE_VENT_1U", 1, "Passive vented intake, 1U");
            var slots = new List<Loop>();
            double half = c.RailOpening / 2 - c.FlangeT - 10;
            int n = (int)Math.Floor(2 * half / 24);
            for (int i = 0; i < n; i++)
            {
                double x = (i - (n - 1) / 2.0) * 24;
                foreach (double dy in new[] { -11.0, 0, 11 })
                    slots.Add(Loop.Slot(x, c.UnitHeight / 2 + dy, 13, 6));
            }
            p.CutOut(F, -c.PanelT - 1, 1, slots.ToArray());
            p.At[1] = c.UBottom((int)c.FanU);
            return p;
        }

        public static IEnumerable<double> FanXs(Cfg c)
        {
            int n = (int)c.Fan40Count;
            for (int i = 0; i < n; i++) yield return (i - (n - 1) / 2.0) * c.Fan40Pitch;
        }

        // 1U blank with vent slots, for the spare U so air doesn't short-circuit.
        static PartDef BlankPanel(Cfg c)
        {
            var p = Panel(c, "BLANK_VENT_1U", 1, "Vented blank, 1U");
            var slots = new List<Loop>();
            double half = c.RailOpening / 2 - c.FlangeT - 12;
            int n = (int)Math.Floor(2 * half / 26);
            for (int i = 0; i < n; i++)
            {
                double x = (i - (n - 1) / 2.0) * 26;
                foreach (double y in new[] { c.UnitHeight / 2 - 8, c.UnitHeight / 2 + 8 })
                    slots.Add(Loop.Slot(x, y, 14, 5));
            }
            p.CutOut(F, -c.PanelT - 1, 1, slots.ToArray());
            p.At[1] = c.UBottom((int)c.BlankU);
            return p;
        }

        // Switch base: a rectangular tube the CS101-8 slides into from the front, ports forward. The HomeRacker
        // frame stands on its top deck, its four feet in shallow seats. Floor at y = 0, front at z = 0.
        public static PartDef SwitchBase(Cfg c)
        {
            double H = c.BaseH, w = c.SwW / 2 + c.SwClr, y0 = c.BaseFloor, y1 = c.BaseFloor + c.SwH + c.SwClr;
            var p = new PartDef { Name = "SWITCH_BASE", Description = "Base drawer for the CS101-8; the rack stands on it",
                                  PrintNote = "Stand it on its back wall, front opening up; no supports" };
            p.Boss(F, -c.BaseD, 0, Loop.Rect(-c.BaseW / 2, 0, c.BaseW / 2, H), Loop.Rect(-w, y0, w, y1));
            // Back wall with a slot for the power lead and cables.
            p.Boss(F, -c.BaseD, -c.BaseD + c.BackWall, Loop.Rect(-w - 0.5, y0 - 0.5, w + 0.5, y1 + 0.5));
            p.CutOut(F, -c.BaseD - 1, -c.BaseD + c.BackWall + 1, Loop.Rect(-c.CableSlotW / 2, y0, c.CableSlotW / 2, y0 + c.CableSlotH));
            // Stops behind the switch, at the two sides, so the middle stays open for cables.
            double zs = -(c.SwD + c.SwClr);
            p.Boss(F, zs - 4, zs, Loop.Rect(-w - 0.5, y0 - 0.5, -w + 30, y0 + c.StopH));
            p.Boss(F, zs - 4, zs, Loop.Rect(w - 30, y0 - 0.5, w + 0.5, y0 + c.StopH));
            // Seats for the frame's feet, cut into the deck.
            var seats = FootCentres(c).Select(f => Loop.Rect(f[0] - c.FootSize / 2, f[1] - c.FootSize / 2,
                                                             f[0] + c.FootSize / 2, f[1] + c.FootSize / 2)).ToArray();
            p.CutOut(T, H - c.FootRecess, H + 1, seats);
            // Vent slots through both side walls, beside the switch.
            var vents = new List<Loop>();
            for (double z = -c.VentPitch; z - c.VentW / 2 > zs + 4; z -= c.VentPitch)
                vents.Add(Loop.Rect(z - c.VentW / 2, y0 + 5, z + c.VentW / 2, y1 - 5));
            p.CutOut(R, -c.BaseW / 2 - 1, c.BaseW / 2 + 1, vents.ToArray());
            return p;
        }

        // Foot centres in the Top plane: (x, z), one HomeRacker half-unit in from the frame's corners.
        public static IEnumerable<double[]> FootCentres(Cfg c)
        {
            double x = c.FrameWidth / 2 - c.HrUnit / 2;
            foreach (double z in new[] { -c.HrUnit / 2, -(c.FrameDepth - c.HrUnit / 2) })
                foreach (double s in new[] { -1.0, 1.0 })
                    yield return new[] { s * x, z };
        }

        // Inner opening of the frame top, less the lip clearance: x half-width and z range.
        public static double LipOuterX(Cfg c) { return c.FrameWidth / 2 - c.HrUnit - c.LipClr; }
        public static double LipFrontZ(Cfg c) { return -(c.HrUnit + c.LipClr); }
        public static double LipBackZ(Cfg c) { return -(c.FrameDepth - c.HrUnit - c.LipClr); }
        public static double[][] AntennaCentres(Cfg c)
        {
            double x = LipOuterX(c) - c.LipT - c.AntennaInset, z = LipBackZ(c) + c.LipT + c.AntennaInset;
            return new[] { new[] { -x, z }, new[] { x, z } };
        }
        public static double[] FanCentre(Cfg c) { return new[] { 0, -c.FrameDepth / 2 }; }

        // Top cap: a plate on the frame's top supports, notched round the corner connectors, with a lip that drops
        // into the frame opening. 120 mm exhaust fan in the middle, RP-SMA bulkheads at the back corners.
        public static PartDef TopCap(Cfg c)
        {
            double w = c.CapW / 2, d = c.FrameDepth, n = c.CornerNotch;
            var p = new PartDef { Name = "TOP_CAP", Description = "Top cap: 120 mm exhaust fan and 2 RP-SMA bulkheads",
                                  PrintNote = "Plate face down, lip up; no supports" };
            var outline = new List<double[]> {
                new[] { -w + n, 0.0 }, new[] { w - n, 0 }, new[] { w - n, -n }, new[] { w, -n }, new[] { w, -d + n }, new[] { w - n, -d + n },
                new[] { w - n, -d }, new[] { -w + n, -d }, new[] { -w + n, -d + n }, new[] { -w, -d + n }, new[] { -w, -n }, new[] { -w + n, -n } };
            p.Boss(T, 0, c.CapT, Loop.Poly(outline));
            double lx = LipOuterX(c), lf = LipFrontZ(c), lb = LipBackZ(c);
            p.Boss(T, -c.LipH, 0.01, Loop.Rect(-lx, lb, lx, lf), Loop.Rect(-lx + c.LipT, lb + c.LipT, lx - c.LipT, lf - c.LipT));
            var fc = FanCentre(c);
            double s = c.Fan120Screw / 2;
            var holes = new List<Loop> { Loop.Circle(fc[0], fc[1], c.Fan120Hole / 2) };
            foreach (double dx in new[] { -s, s }) foreach (double dz in new[] { -s, s })
                holes.Add(Loop.Circle(fc[0] + dx, fc[1] + dz, c.Fan120ScrewD / 2));
            foreach (var a in AntennaCentres(c)) holes.Add(Loop.Circle(a[0], a[1], c.AntennaHoleD / 2));
            p.CutOut(T, -c.LipH - 1, c.CapT + 1, holes.ToArray());
            p.At = new[] { 0, c.RackTop + c.HrUnit, 0.0 };
            return p;
        }

        // Reference blocks for clearance checks in the assembly. Not printed.
        static PartDef XgsBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_XGS88W", Description = "Sophos XGS 88w (reference only)", Printed = false, Material = "-", Color = "#3a6ea5" };
            p.Boss(F, -c.XgsD, 0, Loop.Rect(-c.XgsW / 2, 0, c.XgsW / 2, c.XgsH));
            double u0 = c.UBottom((int)c.XgsU + 1);
            p.At = new[] { 0, u0 + (2 * c.UnitHeight - c.XgsH) / 2, c.HrUnit - c.PanelT - 1 };
            return p;
        }

        static PartDef SwitchBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_CS101_8", Description = "Sophos CS101-8 (reference only)", Printed = false, Material = "-", Color = "#3a6ea5" };
            p.Boss(F, -c.SwD, 0, Loop.Rect(-c.SwW / 2, 0, c.SwW / 2, c.SwH));
            p.At = new[] { 0, c.BaseFloor, -c.SwClr / 2 };
            return p;
        }
    }
}
