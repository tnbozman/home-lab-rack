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
                SdrBlock(c, -1), SdrBlock(c, 1), RtlBlock(c),
                SwitchBlock(c),
            };
            list.Add(PiSled(c));
            int modules = (int)Math.Round(c.RackU / c.ModuleU);
            var mods = Enumerable.Range(0, modules).Select(m => (double)m).ToArray();
            // One left and one right side per module: one instance per module.
            foreach (int side in new[] { -1, 1 })
            {
                var sf = SideFrame(c, side, 0);
                sf.Instances = mods.Select(m => new[] { 0, c.RackBottom + m * c.ModuleH, 0.0, 0 }).ToList();
                list.Add(sf);
            }
            var br = Brace(c);
            br.Instances = mods.SelectMany(m => new[] { c.RackBottom + m * c.ModuleH, c.RackBottom + m * c.ModuleH + c.ModuleH - 2 * c.BraceY })
                               .Select(y => new[] { 0, y, 0.0, 0 }).ToList();
            list.Add(br);
            if (modules > 1)
            {
                var sp = Splice(c);
                for (int m = 1; m < modules; m++)
                    foreach (var q in PostCentres(c))
                        sp.Instances.Add(new[] { q[0] < 0 ? -c.PostX1 : c.PostX1, c.RackBottom + m * c.ModuleH, q[1], q[0] < 0 ? 1 : 0 });
                list.Add(sp);
            }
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
            p.Boss(F, -c.PanelT, 0, Loop.ChamferRect(-w, g, w, h - g, c.Chamfer));
            double fo = c.RailOpening / 2 - 0.6, fi = fo - c.FlangeT;
            p.Boss(F, -c.PanelT - c.FlangeDepth, -c.PanelT + 0.01, Loop.Rect(-fo, g + 2, -fi, h - g - 2));
            p.Boss(F, -c.PanelT - c.FlangeDepth, -c.PanelT + 0.01, Loop.Rect(fi, g + 2, fo, h - g - 2));
            var holes = new List<Loop>();
            foreach (double y in PanelHoleYs(c, u))
                foreach (double s in new[] { -1.0, 1.0 })
                    holes.Add(Loop.Slot(s * c.HoleSpacing / 2, y, c.RackHoleSlot, c.RackHoleD));
            p.CutOut(F, -c.PanelT - 1, 1, holes.ToArray());
            p.At = new[] { 0, 0, c.PanelT };   // back face on the front of the posts (z = 0)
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

        // Passive intake: three rows of the standard vent slot across the opening.
        static PartDef IntakePanel(Cfg c)
        {
            var p = Panel(c, "INTAKE_VENT_1U", 1, "Passive vented intake, 1U");
            p.CutOut(F, -c.PanelT - 1, 1, VentGrid(c, c.RailOpening / 2 - c.FlangeT - 6, c.UnitHeight / 2, 3).ToArray());
            p.At[1] = c.UBottom((int)c.FanU);
            return p;
        }

        // The one vent pattern: rows of VentSlotL x VentSlotD slots on the VentPitch grid, centred on x = 0,
        // as many columns as fit inside +-halfW, `rows` rows centred on yc.
        public static IEnumerable<Loop> VentGrid(Cfg c, double halfW, double yc, int rows)
        {
            int n = (int)Math.Floor((2 * halfW - c.VentSlotL - c.VentSlotD) / c.VentPitchX) + 1;
            for (int i = 0; i < n; i++)
                for (int r = 0; r < rows; r++)
                    yield return Loop.Slot((i - (n - 1) / 2.0) * c.VentPitchX, yc + (r - (rows - 1) / 2.0) * c.VentPitchY, c.VentSlotL, c.VentSlotD);
        }

        // A fan grille: parallel slots of the vent width, clipped to the fan circle.
        public static IEnumerable<Loop> Grille(Cfg c, double u, double v, double r)
        {
            for (double dv = -r + c.VentSlotD; dv <= r - c.VentSlotD + 1e-6; dv += c.GrillePitch)
            {
                double len = 2 * Math.Sqrt(r * r - dv * dv) - c.VentSlotD - 2;
                if (len > 4) yield return Loop.Slot(u, v + dv, len, c.VentSlotD);
            }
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
            for (int i = 0; i < n; i++) yield return (i - (n - 1) / 2.0) * pitch + SdrShift(c);
        }
        // Half the width a pocket takes, strap slots included.
        public static double PocketHalf(Cfg c, double w) { return w / 2 + c.SdrClr + c.PocketWallT + 1 + c.StrapSlotW; }
        // The PlutoSkys move left so the group, dongle included, stays centred on the tray.
        static double SdrShift(Cfg c)
        {
            return c.RtlCount >= 1 ? -(c.RtlGap + 2 * PocketHalf(c, c.RtlW)) / 2 : 0;
        }
        public static double RtlX(Cfg c)
        {
            int n = (int)c.SdrCount;
            double pitch = c.SdrW + 2 * (c.SdrClr + c.PocketWallT) + c.SdrGap;
            double last = n >= 1 ? (n - 1) / 2.0 * pitch + SdrShift(c) + PocketHalf(c, c.SdrW) : SdrShift(c);
            return last + c.RtlGap + PocketHalf(c, c.RtlW);
        }

        static PartDef SdrSled(Cfg c)
        {
            var p = Panel(c, "SDR_SLED_1U", 1, (int)c.SdrCount + " x PlutoSky R1" + (c.RtlCount >= 1 ? " + RTL-SDR V3" : "") + " SDR sled, 1U");
            p.PrintNote = "Tray floor down, faceplate standing up; no supports";
            double g = c.PanelGap / 2, fo = c.RailOpening / 2 - 0.6, z0 = -c.PanelT, z1 = -c.PanelT - c.SdrL - 6;
            double floorY = g + 1.5;                                   // tray floor sits just above the panel's bottom edge
            // Tray floor between the flanges, from the faceplate back.
            p.Boss(F, z1, z0 + 0.01, Loop.Rect(-fo, floorY, fo, floorY + c.TrayT));
            // Side walls continue the flanges back along the tray, so the tray isn't a cantilevered plate.
            foreach (double s in new[] { -1.0, 1.0 })
                p.Boss(F, z1, z0 + 0.01, Loop.Rect(s * fo, floorY, s * (fo - c.FlangeT), floorY + c.PocketWallH + c.TrayT));
            double top = floorY + c.TrayT;
            var windows = new List<Loop>();
            var straps = new List<Loop>();
            // Pocket: two side walls and a back stop, a strap slot each side, a faceplate window round the RF end.
            Action<double, double, double, Loop> pocket = (x, cw, cl, window) =>
            {
                double w = cw / 2 + c.SdrClr;
                foreach (double s in new[] { -1.0, 1.0 })
                    p.Boss(F, z0 - cl - c.SdrClr - c.PocketWallT, z0 + 0.01,
                        Loop.Rect(x + s * w, top - 0.01, x + s * (w + c.PocketWallT), top + c.PocketWallH));
                p.Boss(F, z0 - cl - c.SdrClr - c.PocketWallT, z0 - cl - c.SdrClr,
                    Loop.Rect(x - w - c.PocketWallT, top - 0.01, x + w + c.PocketWallT, top + c.PocketWallH));
                windows.Add(window);
                foreach (double s in new[] { -1.0, 1.0 })
                    straps.Add(Loop.Rect(x + s * (w + c.PocketWallT + 1), z0 - cl / 2 - c.StrapSlotL / 2,
                                         x + s * (w + c.PocketWallT + 1 + c.StrapSlotW), z0 - cl / 2 + c.StrapSlotL / 2));
            };
            foreach (double x in SdrXs(c))
            {
                double yc = top + c.SdrH / 2;
                pocket(x, c.SdrW, c.SdrL, Loop.Rect(x - c.SdrW / 2 + 4, yc - c.SdrWindowH / 2, x + c.SdrW / 2 - 4, yc + c.SdrWindowH / 2));
            }
            if (c.RtlCount >= 1)
            {
                double x = RtlX(c), yc = top + c.RtlH / 2, h = c.RtlWindow / 2;
                pocket(x, c.RtlW, c.RtlL, Loop.Rect(x - h, yc - h, x + h, yc + h));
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
            double ys = c.UBottom((int)c.PiU + 1) + GuideLowY(c) - c.GuideSlotDepth + c.GuideClr;
            p.Instances = PiXs(c).Select(x => new[] { x, ys, 0.0, 0 }).ToList();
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
            p.At = new[] { x, c.UBottom((int)c.SdrU) + c.PanelGap / 2 + 1.5 + c.TrayT, -0.2 };
            return p;
        }

        static PartDef RtlBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_RTLSDR_V3", Description = "RTL-SDR Blog V3 (reference only)",
                                  Printed = false, Material = "-", Color = "#9aa0a6" };
            p.Boss(F, -c.RtlL, 0, Loop.Rect(-c.RtlW / 2, 0, c.RtlW / 2, c.RtlH));
            p.At = new[] { RtlX(c), c.UBottom((int)c.SdrU) + c.PanelGap / 2 + 1.5 + c.TrayT, -0.2 };
            return p;
        }

        // ---------------------------------------------------------------- frame
        // Post centres in the Top plane (x, z): front and rear, left and right.
        public static IEnumerable<double[]> PostCentres(Cfg c)
        {
            foreach (double z in new[] { -c.PostDepth / 2, -c.FrameDepth + c.PostDepth / 2 })
                foreach (double s in new[] { -1.0, 1.0 })
                    yield return new[] { s * c.PostXc, z };
        }

        // Rear post: the splice insert and the brace bolt sit on z = -D + PostDepth/2, the end bolt just in front of them.
        public static double RearBoltZ(Cfg c) { return -c.FrameDepth + c.RearPostDepth - (c.NutAF + c.NutClr) / 2 - 2; }
        public static IEnumerable<double[]> RearBolts(Cfg c)
        {
            foreach (double sx in new[] { -1.0, 1.0 }) yield return new[] { sx * c.PostXc, RearBoltZ(c) };
        }
        public static IEnumerable<double[]> FrontPegs(Cfg c)
        {
            foreach (double sx in new[] { -1.0, 1.0 }) yield return new[] { sx * c.PostXc, -c.PostDepth / 2 };
        }

        // Rail holes in one module's front post, as (y) above the module bottom: three per U (EIA-310).
        public static IEnumerable<double> RailHoleYs(Cfg c)
        {
            for (int k = 0; k < (int)c.ModuleU; k++)
                foreach (double y in new[] { 6.35, 22.225, 38.1 }) yield return k * c.UnitHeight + y;
        }

        // One side of a 3U module: a ladder in the side plane. Front post with heat-set insert holes for the rack
        // screws, rear post with the brace bolt holes, two stringers and a diagonal on the outer side. Inserts in
        // both post ends (base, top cap) and on the outer face near each end (splice plates).
        // side = -1 left, +1 right. Module bottom at y = 0, rail front at z = 0.
        public static PartDef SideFrame(Cfg c, int side, int module)
        {
            double H = c.ModuleH, D = c.FrameDepth, pd = c.PostDepth, s = side;
            double x0 = s * c.PostX0, x1 = s * c.PostX1, xl = s * (c.PostX1 - c.LadderT);
            Func<double, double, double> lo = (a, b) => Math.Min(a, b);
            Func<double, double, double> hi = (a, b) => Math.Max(a, b);
            var p = new PartDef { Name = side < 0 ? "SIDE_3U_L" : "SIDE_3U_R",
                                  Description = "Frame side, " + (side < 0 ? "left" : "right") + ", one 3U module",
                                  PrintNote = "Outer face down; no supports. Then heat-set the M5 inserts" };
            // Posts, full width of the side frame.
            p.Boss(R, lo(x0, x1), hi(x0, x1), Loop.ChamferRect(-pd, 0, 0, H, c.Chamfer));
            p.Boss(R, lo(x0, x1), hi(x0, x1), Loop.ChamferRect(-D, 0, -D + c.RearPostDepth, H, c.Chamfer));
            // Stringers and diagonal, thinner, on the outer side.
            double zf = -pd + 0.01, zr = -D + c.RearPostDepth - 0.01, sh = c.StringerH, dw = c.DiagonalW / 2;
            p.Boss(R, lo(xl, x1), hi(xl, x1), Loop.Rect(zr, 0, zf, sh));
            p.Boss(R, lo(xl, x1), hi(xl, x1), Loop.Rect(zr, H - sh, zf, H));
            p.Boss(R, lo(xl, x1), hi(xl, x1), Loop.Poly(new[] {
                new[] { zf, sh - 0.01 }, new[] { zf, sh + 2 * dw * 1.4 }, new[] { zr, H - sh + 0.01 }, new[] { zr, H - sh - 2 * dw * 1.4 } }));
            double zfc = -pd / 2, zrc = -D + pd / 2;
            // Rack screws: clearance from the front face, insert pocket from the back face of the front post, so a
            // tightened screw pulls the insert into the shoulder between them.
            double hx = s * c.HoleSpacing / 2, shoulder = -pd + c.InsertPocket;
            p.CutOut(F, shoulder - 0.5, 1, RailHoleYs(c).Select(y => Loop.Circle(hx, y, c.M5Clear / 2)).ToArray());
            p.CutOut(F, -pd - 1, shoulder, RailHoleYs(c).Select(y => Loop.Circle(hx, y, c.InsertHoleD / 2)).ToArray());
            // Splice screws: the same idea across the post, clearance from the outer face, insert from the inner face.
            var splice = new List<Loop>();
            foreach (double z in new[] { zfc, zrc })
                foreach (double y in new[] { c.SpliceY, H - c.SpliceY })
                    splice.Add(Loop.Circle(z, y, c.InsertHoleD / 2));
            double xs = s * (c.PostX0 + c.InsertPocket);
            p.CutOut(R, lo(x0 - s, xs), hi(x0 - s, xs), splice.ToArray());
            p.CutOut(R, lo(xs - s * 0.5, x1 + s), hi(xs - s * 0.5, x1 + s),
                     splice.Select(l => Loop.Circle(l.C[0], l.C[1], c.M5Clear / 2)).ToArray());
            // Rear post ends: a clearance hole up from each end to a captive nut in a slot from the inner face.
            // The base and the top cap bolt through these, and the nut pulls against the slot.
            double nutW = c.NutAF + c.NutClr, nutH = c.NutT + c.NutClr, nutR = c.NutAF / Math.Sqrt(3) + 0.5;
            double zre = RearBoltZ(c);
            var endHole = new[] { Loop.Circle(s * c.PostXc, zre, c.M5Clear / 2) };
            p.CutOut(T, -1, c.EndNutY + nutH / 2, endHole);
            p.CutOut(T, H - c.EndNutY - nutH / 2, H + 1, endHole);
            double xn = s * (c.PostXc + nutR);
            p.CutOut(R, lo(x0 - s, xn), hi(x0 - s, xn),
                     Loop.Rect(zre - nutW / 2, c.EndNutY - nutH / 2, zre + nutW / 2, c.EndNutY + nutH / 2),
                     Loop.Rect(zre - nutW / 2, H - c.EndNutY - nutH / 2, zre + nutW / 2, H - c.EndNutY + nutH / 2));
            // Front post ends: shallow holes for the locating pegs on the base and the cap.
            var peg = new[] { Loop.Circle(s * c.PostXc, zfc, c.PegD / 2 + 0.2) };
            p.CutOut(T, -1, c.PegH + 0.4, peg);
            p.CutOut(T, H - c.PegH - 0.4, H + 1, peg);
            // Brace bolts: clearance holes right through the rear post.
            p.CutOut(R, lo(x0 - s, x1 + s), hi(x0 - s, x1 + s),
                     Loop.Circle(zrc, c.BraceY, c.M5Clear / 2), Loop.Circle(zrc, H - c.BraceY, c.M5Clear / 2));
            p.At = new[] { 0, c.RackBottom + module * H, 0.0 };
            return p;
        }

        // Rear cross brace: a bar between the side frames. The bolt through each rear post runs into the brace end
        // and through a captive nut in a slot from the top face, so tightening pulls the nut against the slot.
        public static PartDef Brace(Cfg c)
        {
            double x = c.PostX0 - 0.2, D = c.FrameDepth, zc = -D + c.PostDepth / 2, y = c.BraceY;
            var p = new PartDef { Name = "BRACE", Description = "Rear cross brace (two per module)",
                                  PrintNote = "Flat on its back face, nut slots up; no supports" };
            p.Boss(F, zc - c.BraceDepth / 2, zc + c.BraceDepth / 2, Loop.Rect(-x, y - c.BraceH / 2, x, y + c.BraceH / 2));
            double nutW = c.NutAF + c.NutClr, nutH = c.NutT + c.NutClr, nutR = c.NutAF / Math.Sqrt(3) + 0.5;
            double reach = c.BraceNutX + nutH / 2 + 2;
            p.CutOut(R, -x - 1, -x + reach, Loop.Circle(zc, y, c.M5Clear / 2));
            p.CutOut(R, x - reach, x + 1, Loop.Circle(zc, y, c.M5Clear / 2));
            p.CutOut(T, y - nutR, y + c.BraceH / 2 + 1,
                     Loop.Rect(-x + c.BraceNutX - nutH / 2, zc - nutW / 2, -x + c.BraceNutX + nutH / 2, zc + nutW / 2),
                     Loop.Rect(x - c.BraceNutX - nutH / 2, zc - nutW / 2, x - c.BraceNutX + nutH / 2, zc + nutW / 2));
            return p;
        }

        // Splice plate across a module joint, on the outer face of a post: two M5 screws each side of the joint.
        // Local: centred on the joint (y = 0), on the post's centre line in z, inner face on x = 0, plate towards +x.
        public static PartDef Splice(Cfg c)
        {
            var p = new PartDef { Name = "SPLICE", Description = "Joint splice plate (four per module joint)",
                                  PrintNote = "Flat; no supports" };
            double w = c.PostDepth / 2, h = c.SpliceY + c.SpliceH / 2;
            p.Boss(R, 0, c.SpliceT, Loop.Rect(-w, -h, w, h));
            p.CutOut(R, -1, c.SpliceT + 1, Loop.Circle(0, -c.SpliceY, c.M5Clear / 2), Loop.Circle(0, c.SpliceY, c.M5Clear / 2));
            return p;
        }

        // Switch base: a tube the CS101-8 slides into from the front, ports forward, open at the back for its
        // leads. The bottom module stands on its thick deck: two pegs locate the front posts, and two counterbored
        // M5 bolts run up from inside the cavity into the captive nuts in the rear posts.
        public static PartDef SwitchBase(Cfg c)
        {
            double H = c.BaseH, w = c.SwW / 2 + c.SwClr, y0 = c.BaseFloor, y1 = c.BaseFloor + c.SwH + c.SwClr;
            var p = new PartDef { Name = "SWITCH_BASE", Description = "Base drawer for the CS101-8; the frame bolts on top",
                                  PrintNote = "Stand it on its back end, front opening up; no supports" };
            p.Boss(F, -c.BaseD, 0, Loop.ChamferRect(-c.BaseW / 2, 0, c.BaseW / 2, H, c.Chamfer), Loop.Rect(-w, y0, w, y1));
            double zs = -(c.SwD + c.SwClr);
            p.Boss(F, zs - 4, zs, Loop.Rect(-w - 0.5, y0 - 0.5, -w + 30, y0 + c.StopH));
            p.Boss(F, zs - 4, zs, Loop.Rect(w - 30, y0 - 0.5, w + 0.5, y0 + c.StopH));
            // Rear posts: counterbored bolts up from inside the cavity. Front posts: locating pegs.
            var rear = RearBolts(c).ToList();
            var front = FrontPegs(c).ToList();
            p.CutOut(T, y1 - 1, H + 1, rear.Select(q => Loop.Circle(q[0], q[1], c.M5Clear / 2)).ToArray());
            p.CutOut(T, y1 - 1, y1 + c.CounterboreDepth, rear.Select(q => Loop.Circle(q[0], q[1], c.CounterboreD / 2)).ToArray());
            p.Boss(T, H - 0.01, H + c.PegH, front.Select(q => Loop.Circle(q[0], q[1], c.PegD / 2)).First());
            p.Boss(T, H - 0.01, H + c.PegH, front.Select(q => Loop.Circle(q[0], q[1], c.PegD / 2)).Last());
            // Side vents: the standard slot, two rows, beside the switch.
            var vents = new List<Loop>();
            double half = c.VentSlotL / 2 + c.VentSlotD / 2;
            for (double z = -6 - half; z - half > zs + 4; z -= c.VentPitchX)
                foreach (double dy in new[] { -c.VentPitchY / 2, c.VentPitchY / 2 })
                    vents.Add(Loop.Slot(z, (y0 + y1) / 2 + dy, c.VentSlotL, c.VentSlotD));
            p.CutOut(R, -c.BaseW / 2 - 1, c.BaseW / 2 + 1, vents.ToArray());
            return p;
        }

        public static double[][] AntennaCentres(Cfg c)
        {
            double x = c.PostX0 - c.AntennaInset, z = -c.FrameDepth + c.RearPostDepth + c.AntennaInset;
            return new[] { new[] { -x, z }, new[] { x, z } };
        }
        public static double[] FanCentre(Cfg c) { return new[] { 0, -c.FrameDepth / 2 }; }

        // Top cap: a plate bolted through to the captive nuts in the rear posts, pegs into the front posts. 120 mm exhaust fan in the middle, RP-SMA bulkheads
        // for the XGS antennas at the back corners.
        public static PartDef TopCap(Cfg c)
        {
            var p = new PartDef { Name = "TOP_CAP", Description = "Top cap: 120 mm exhaust fan and 2 RP-SMA bulkheads",
                                  PrintNote = "Flat; no supports" };
            p.Boss(T, 0, c.CapT, Loop.ChamferRect(-c.PanelWidth / 2, -c.FrameDepth, c.PanelWidth / 2, 0, c.Chamfer));
            var fc = FanCentre(c);
            double s = c.Fan120Screw / 2;
            var holes = Grille(c, fc[0], fc[1], c.Fan120Hole / 2).ToList();
            foreach (double dx in new[] { -s, s }) foreach (double dz in new[] { -s, s })
                holes.Add(Loop.Circle(fc[0] + dx, fc[1] + dz, c.Fan120ScrewD / 2));
            foreach (var a in AntennaCentres(c)) holes.Add(Loop.Circle(a[0], a[1], c.AntennaHoleD / 2));
            foreach (var q in RearBolts(c)) holes.Add(Loop.Circle(q[0], q[1], c.M5Clear / 2));
            p.CutOut(T, -1, c.CapT + 1, holes.ToArray());
            foreach (var q in FrontPegs(c))
                p.Boss(T, -c.PegH, 0.01, Loop.Circle(q[0], q[1], c.PegD / 2));
            p.At = new[] { 0, c.RackTop, 0.0 };
            return p;
        }

        // Reference blocks for clearance checks in the assembly. Not printed.
        static PartDef XgsBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_XGS88W", Description = "Sophos XGS 88w (reference only)", Printed = false, Material = "-", Color = "#3a6ea5" };
            p.Boss(F, -c.XgsD, 0, Loop.Rect(-c.XgsW / 2, 0, c.XgsW / 2, c.XgsH));
            double u0 = c.UBottom((int)c.XgsU + 1);
            p.At = new[] { 0, u0 + (2 * c.UnitHeight - c.XgsH) / 2, -1.0 };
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
