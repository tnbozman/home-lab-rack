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
                SdrSled(c),
                BlankPanel(c),
                PiBladeFrame(c),
                XgsBlock(c),
                SdrBlock(c, -1), SdrBlock(c, 1),
                SwitchBlock(c),
            };
            list.Add(PiSled(c));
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
            p.At = new[] { 0, 0, c.FrameMember + 0.0 };   // assembly only: panels drawn a little in front of the frame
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

        // Solid 1U blank for a spare U, so intake air goes through the gear and not round it.
        static PartDef BlankPanel(Cfg c)
        {
            var p = Panel(c, "BLANK_1U", 1, "Blank, 1U");
            p.At[1] = c.UBottom((int)c.BlankU);
            return p;
        }

        // ---------------------------------------------------------------- SDR sled, 1U
        // A 1U faceplate with a tray behind it. Each PlutoSky lies flat in a pocket, SMA end against the faceplate,
        // the SMA row showing through a window so feed lines plug in at the front. A hook-and-loop strap through
        // the floor slots holds each case down. Ethernet and USB-C power come off the back.
        public static IEnumerable<double> SdrXs(Cfg c)
        {
            int n = (int)c.SdrCount;
            double pitch = c.SdrW + 2 * (c.SdrClr + c.PocketWallT) + c.SdrGap;
            for (int i = 0; i < n; i++) yield return (i - (n - 1) / 2.0) * pitch;
        }

        static PartDef SdrSled(Cfg c)
        {
            var p = Panel(c, "SDR_SLED_1U", 1, (int)c.SdrCount + " x PlutoSky R1 SDR sled, 1U");
            p.PrintNote = "Tray floor down, faceplate standing up; no supports";
            double g = c.PanelGap / 2, fo = c.RailOpening / 2 - 0.6, z0 = -c.PanelT, z1 = -c.PanelT - c.SdrL - 6;
            double floorY = g + 1.5;                                   // tray floor sits just above the panel's bottom edge
            // Tray floor between the flanges, from the faceplate back.
            p.Boss(F, z1, z0 + 0.01, Loop.Rect(-fo, floorY, fo, floorY + c.TrayT));
            // Side walls continue the flanges back along the tray, so the tray isn't a cantilevered plate.
            foreach (double s in new[] { -1.0, 1.0 })
                p.Boss(F, z1, z0 + 0.01, Loop.Rect(s * fo, floorY, s * (fo - c.FlangeT), floorY + c.PocketWallH + c.TrayT));
            double top = floorY + c.TrayT, w = c.SdrW / 2 + c.SdrClr;
            var windows = new List<Loop>();
            var straps = new List<Loop>();
            foreach (double x in SdrXs(c))
            {
                // Pocket: two side walls and a back stop.
                foreach (double s in new[] { -1.0, 1.0 })
                    p.Boss(F, z0 - c.SdrL - c.SdrClr - c.PocketWallT, z0 + 0.01,
                        Loop.Rect(x + s * w, top - 0.01, x + s * (w + c.PocketWallT), top + c.PocketWallH));
                p.Boss(F, z0 - c.SdrL - c.SdrClr - c.PocketWallT, z0 - c.SdrL - c.SdrClr,
                    Loop.Rect(x - w - c.PocketWallT, top - 0.01, x + w + c.PocketWallT, top + c.PocketWallH));
                double yc = top + c.SdrH / 2;
                windows.Add(Loop.Rect(x - c.SdrW / 2 + 4, yc - c.SdrWindowH / 2, x + c.SdrW / 2 - 4, yc + c.SdrWindowH / 2));
                foreach (double s in new[] { -1.0, 1.0 })
                    straps.Add(Loop.Rect(x + s * (w + c.PocketWallT + 1), z0 - c.SdrL / 2 - c.StrapSlotL / 2,
                                         x + s * (w + c.PocketWallT + 1 + c.StrapSlotW), z0 - c.SdrL / 2 + c.StrapSlotL / 2));
            }
            p.CutOut(F, -c.PanelT - 1, 1, windows.ToArray());
            p.CutOut(T, floorY - 1, top + 1, straps.ToArray());
            p.At[1] = c.UBottom((int)c.SdrU);
            return p;
        }

        // ---------------------------------------------------------------- Pi blades, 2U
        public static IEnumerable<double> PiXs(Cfg c)
        {
            int n = (int)c.PiCount;
            for (int i = 0; i < n; i++) yield return (i - (n - 1) / 2.0) * c.PiPitch;
        }
        public static double GuideLowY(Cfg c) { return c.PanelGap / 2 + 3; }               // bottom guide's top face
        public static double GuideHighY(Cfg c) { return 2 * c.UnitHeight - c.PanelGap / 2 - 3; }  // top guide's bottom face
        public static double SledH(Cfg c) { return GuideHighY(c) - GuideLowY(c) + 2 * c.GuideSlotDepth - 2 * c.GuideClr; }

        // 2U faceplate with one window and two card guides behind it. Sleds slide in through the window and run
        // in the guide slots, so any Pi can come out from the front without touching the others.
        static PartDef PiBladeFrame(Cfg c)
        {
            var p = Panel(c, "PI_BLADE_FRAME_2U", 2, (int)c.PiCount + "-slot Pi blade frame, 2U");
            p.PrintNote = "Face down, guides up; no supports";
            double fo = c.RailOpening / 2 - 0.6, z0 = -c.PanelT, z1 = -c.PanelT - c.GuideDepth;
            double lo = GuideLowY(c), hi = GuideHighY(c);
            p.Boss(F, z1, z0 + 0.01, Loop.Rect(-fo, lo - c.GuideT, fo, lo));
            p.Boss(F, z1, z0 + 0.01, Loop.Rect(-fo, hi, fo, hi + c.GuideT));
            double wx = c.RailOpening / 2 - c.FlangeT - 2;
            p.CutOut(F, -c.PanelT - 1, 1, Loop.Rect(-wx, lo - c.GuideSlotDepth, wx, hi + c.GuideSlotDepth));
            double sw = c.SledT + c.GuideClr;
            var lowSlots = PiXs(c).Select(x => Loop.Rect(x - sw / 2, z1 - 1, x + sw / 2, z0 + 1)).ToArray();
            p.CutOut(T, lo - c.GuideSlotDepth, lo + 1, lowSlots);
            var highSlots = PiXs(c).Select(x => Loop.Rect(x - sw / 2, z1 - 1, x + sw / 2, z0 + 1)).ToArray();
            p.CutOut(T, hi - 1, hi + c.GuideSlotDepth, highSlots);
            p.At[1] = c.UBottom((int)c.PiU + 1);
            return p;
        }

        // One sled (print PiCount of them): a vertical plate that runs in the guides, four standoffs on the Pi's
        // 58 x 49 mm hole pattern with the port edge at the front, and a grip flange to pull it out.
        // Local axes: plate centred on x = 0, bottom edge at y = 0, front at z = 0.
        public static PartDef PiSled(Cfg c)
        {
            var p = new PartDef { Name = "PI_SLED", Description = "Pi sled (print one per Pi)",
                                  PrintNote = "Plate flat on the bed, standoffs up; no supports" };
            double h = SledH(c), t = c.SledT / 2;
            p.Boss(R, -t, t, Loop.Rect(-c.SledL, 0, 0, h));
            p.Boss(F, -3, 0, Loop.Rect(-t - c.GripW, c.GuideSlotDepth + 1, t, h - c.GuideSlotDepth - 1));
            // Pi: 85 x 56 board, holes 3.5 from the far end and from each long edge, 58 x 49 apart.
            double zPort = -c.PiFrontInset, y0 = (h - 56) / 2;
            var holes = new List<Loop>();
            foreach (double zh in new[] { zPort - 85 + 3.5, zPort - 85 + 3.5 + 58 })
                foreach (double yh in new[] { y0 + 3.5, y0 + 3.5 + 49 })
                {
                    p.Boss(R, t - 0.01, t + c.PiStandoffH, Loop.Circle(zh, yh, c.PiStandoffD / 2));
                    holes.Add(Loop.Circle(zh, yh, c.PiScrewD / 2));
                }
            p.CutOut(R, -t - 1, t + c.PiStandoffH + 1, holes.ToArray());
            // Lightening and airflow window behind the board.
            p.CutOut(R, -t - 1, t + 1, Loop.Rect(zPort - 85 + 12, y0 + 12, zPort - 12, y0 + 56 - 12));
            p.CopiesDx = PiXs(c).ToArray();
            p.At = new[] { 0.0, c.UBottom((int)c.PiU + 1) + GuideLowY(c) - c.GuideSlotDepth + c.GuideClr, c.FrameMember - c.PanelT };
            return p;
        }

        // PlutoSky reference blocks, in the sled's pockets.
        static PartDef SdrBlock(Cfg c, int side)
        {
            var xs = SdrXs(c).ToList();
            double x = side < 0 ? xs.First() : xs.Last();
            var p = new PartDef { Name = side < 0 ? "REF_PLUTOSKY_L" : "REF_PLUTOSKY_R", Description = "PlutoSky R1 (reference only)",
                                  Printed = false, Material = "-", Color = "#3a6ea5" };
            p.Boss(F, -c.SdrL, 0, Loop.Rect(-c.SdrW / 2, 0, c.SdrW / 2, c.SdrH));
            p.At = new[] { x, c.UBottom((int)c.SdrU) + c.PanelGap / 2 + 1.5 + c.TrayT, c.FrameMember - c.PanelT - 0.2 };
            return p;
        }

        // Switch base: a rectangular tube the CS101-8 slides into from the front, ports forward. The KWS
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

        // Foot centres in the Top plane: (x, z), half a leg in from the frame's corners.
        public static IEnumerable<double[]> FootCentres(Cfg c)
        {
            double x = c.FrameWidth / 2 - c.FrameMember / 2;
            foreach (double z in new[] { -c.FrameMember / 2, -(c.FrameDepth - c.FrameMember / 2) })
                foreach (double s in new[] { -1.0, 1.0 })
                    yield return new[] { s * x, z };
        }

        // Inner opening of the frame top, less the lip clearance: x half-width and z range.
        public static double LipOuterX(Cfg c) { return c.FrameWidth / 2 - c.FrameMember - c.LipClr; }
        public static double LipFrontZ(Cfg c) { return -(c.FrameMember + c.LipClr); }
        public static double LipBackZ(Cfg c) { return -(c.FrameDepth - c.FrameMember - c.LipClr); }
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
            p.At = new[] { 0, c.RackTop + c.FrameMember, 0.0 };
            return p;
        }

        // Reference blocks for clearance checks in the assembly. Not printed.
        static PartDef XgsBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_XGS88W", Description = "Sophos XGS 88w (reference only)", Printed = false, Material = "-", Color = "#3a6ea5" };
            p.Boss(F, -c.XgsD, 0, Loop.Rect(-c.XgsW / 2, 0, c.XgsW / 2, c.XgsH));
            double u0 = c.UBottom((int)c.XgsU + 1);
            p.At = new[] { 0, u0 + (2 * c.UnitHeight - c.XgsH) / 2, c.FrameMember - c.PanelT - 1 };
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
