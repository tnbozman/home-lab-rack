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
                XgsBlock(c), XgsAntenna(c),
                SdrBlock(c, -1), SdrBlock(c, 1), RtlBlock(c),
                SwitchBlock(c),
            };
            list.Add(PiSled(c));
            if (c.OwnFrame < 1)
            {
                // KWS frame: the drawer and cap are designed to hang in RackBuilder's own end frames, so they wait
                // until they are fitted to KWS. The switch block shows where the drawer goes.
                list.RemoveAll(q => q.Name == "SWITCH_BASE" || q.Name == "TOP_CAP" || (q.Name == "BLANK_1U" && c.BlankU < 1)
                                    || ((q.Name == "INTAKE_VENT_1U" || q.Name == "FAN_PANEL_1U") && c.FanU < 1));
                if (c.PiCluster >= 1) list.RemoveAll(q => q.Name == "PI_BLADE_FRAME_2U" || q.Name == "PI_SLED");
                if (c.SwitchBayU >= 1) list.Add(SwitchShelf(c));
                if (c.SideHoney >= 1) list.Add(SideHoneyPlate(c));
                list.Add(XgsShelf(c));
                if (c.SwitchBayU >= 1 || !HasPsu(c)) list.Add(RearSpacer(c));
                if (c.ClipUs.Trim().Length > 0) list.Add(CableClip(c));
                if ((c.LeadClips + c.WanClips).Trim().Length > 0) list.Add(LeadClip(c));
                if (HasPsu(c)) { list.Add(PsuTray(c)); list.Add(PsuBlock(c)); }
                if (c.Laptops >= 2) { list.Add(DockSide(c)); list.Add(DockBeam(c)); list.Add(DockPlate(c)); list.Add(FootClamp(c)); list.Add(DockLaptop(c, 0)); list.Add(DockLaptop(c, 1)); }
                else if (c.Laptops >= 1) { list.Add(LaptopPod(c)); list.Add(FootClamp(c)); list.Add(LaptopBlock(c, 1)); list.Add(LaptopBlock(c, -1)); }
                var lib = Library.Load(c);
                list.AddRange(lib.Count > 0 ? lib : new List<PartDef> { KwsStandIn(c), KwsTopStandIn(c), Fan120Block(c) });
                return list;
            }
            int modules = (int)Math.Round(c.RackU / c.ModuleU);
            var mods = Enumerable.Range(0, modules).Select(m => c.RackBottom + m * c.ModuleH).ToArray();
            // Skeleton: one left and one right side frame per module, and an end frame each side at the bottom and top.
            foreach (int side in new[] { -1, 1 })
            {
                var sf = SideFrame(c, side, false);
                sf.Instances = mods.Select(y => new[] { 0, y, 0.0, 0 }).ToList();
                list.Add(sf);
                var ef = SideFrame(c, side, true);
                ef.Instances = new List<double[]> { new[] { 0, 0, 0.0, 0 }, new[] { 0, c.RackTop, 0.0, 0 } };
                list.Add(ef);
            }
            var br = Brace(c);
            br.Instances = mods.SelectMany(y => new[] { y, y + c.ModuleH - 2 * c.BraceY })
                               .Select(y => new[] { 0, y, 0.0, 0 }).ToList();
            list.Add(br);
            // Splices at every joint: end-module, module-module, module-end.
            var sp = Splice(c);
            for (int m = 0; m <= modules; m++)
                foreach (double sx in new[] { -1.0, 1.0 })
                    foreach (double z in new[] { c.SpliceZf, c.RearZc })
                        sp.Instances.Add(new[] { sx * c.SkelX1, c.RackBottom + m * c.ModuleH, z, sx < 0 ? 1 : 0 });
            list.Add(sp);
            // Rails: one per side per module, inside the skeleton.
            foreach (int side in new[] { -1, 1 })
            {
                var r = Rail(c, side);
                r.Instances = mods.Select(y => new[] { 0, y, 0.0, 0 }).ToList();
                list.Add(r);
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
        static PartDef Panel(Cfg c, string name, int u, string description, double flangeFrom = 0)
        {
            double h = u * c.UnitHeight, g = c.PanelGap / 2, w = c.PanelWidth / 2;
            var p = new PartDef { Name = name, Description = description, Material = "PETG",
                                  PrintNote = "Face down, flanges up, no supports", PrintFace = "+z" };
            p.Boss(F, -c.PanelT, 0, Loop.ChamferRect(-w, g, w, h - g, c.Chamfer));
            double fo = c.RailOpening / 2 - 0.6, fi = fo - c.FlangeT;
            double f0 = Math.Max(g + 2, flangeFrom);
            if (flangeFrom >= 0)   // negative: no flanges
            {
                p.Boss(F, -c.PanelT - c.FlangeDepth, -c.PanelT + 0.01, Loop.Rect(-fo, f0, -fi, h - g - 2));
                p.Boss(F, -c.PanelT - c.FlangeDepth, -c.PanelT + 0.01, Loop.Rect(fi, f0, fo, h - g - 2));
            }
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
        // A 1U faceplate with a tray behind it. Each PlutoSky lies flat in a pocket, one end plate behind the faceplate:
        // its Ethernet, USB-C and SD card show through a window. A hook-and-loop strap through the floor slots holds each case
        // down. Coax brings the SMAs at the back to labelled bulkheads left of each case, where whip antennas, outside
        // coax and TX-RX attenuators screw on. --SdrPortsFront 0 turns everything round.
        public static double RtlBack(Cfg c)
        {
            return c.SdrPortsFront >= 1 ? Math.Max(0, c.RtlPlugL - c.PanelT) : c.SmaPerRtl >= 1 ? c.RtlSetback : 0;
        }
        static double RtlWindowTop(Cfg c) { return TrayTop(c) + c.RtlH / 2 + c.RtlUsbH / 2; }
        // Half the width a pocket takes, strap slots included.
        public static double PocketHalf(Cfg c, double w) { return w / 2 + PocketSide(c); }
        static double PocketSide(Cfg c) { return c.SdrClr + c.PocketWallT + 1 + c.StrapSlotW; }
        // Width of a zigzag of n bulkheads.
        static double SmaGroupW(Cfg c, double n) { return n < 1 ? 0 : (n > 1 ? c.SmaStagger : 0) + c.SmaRecessD; }
        // Bulkheads beside each PlutoSky: its own, then the EXT ones. Over four make two straight columns.
        public static int SmaN(Cfg c) { return (int)c.SmaPerSdr + (int)c.ExtPerSdr; }
        public static bool SmaGrid(Cfg c) { return SmaN(c) > 4; }
        // Case centres, left to right, the dongle last: the whole group is centred on the tray.
        static List<double> SdrLayout(Cfg c)
        {
            var xs = new List<double>();
            double side = PocketSide(c), x = 0;
            for (int i = 0; i < (int)c.SdrCount; i++)
            {
                double gap = i == 0 ? side : c.SdrGap + 2 * (c.SdrClr + c.PocketWallT);
                x += Math.Max(gap, SmaGrid(c) ? c.SmaPitch + c.SmaBodyR + (i == 0 ? c.SmaRecessD / 2 : c.SmaBodyR) : SmaGroupW(c, SmaN(c)));
                xs.Add(x + c.SdrW / 2);
                x += c.SdrW;
            }
            if (c.RtlCount >= 1)
            {
                // Set back, the dongle's strap is behind the PlutoSky's, so the pockets can sit closer.
                x += xs.Count == 0 ? side : side + (RtlBack(c) > 0 ? c.SdrClr + c.PocketWallT + 1 : side + c.RtlGap);
                xs.Add(x + c.RtlW / 2);
                x += c.RtlW;
            }
            x += side;
            return xs.Select(q => q - x / 2).ToList();
        }
        public static IEnumerable<double> SdrXs(Cfg c) { return SdrLayout(c).Take((int)c.SdrCount); }
        public static double RtlX(Cfg c) { return SdrLayout(c).Last(); }
        // Top face of the tray floor, above the bottom of the U.
        static double TrayTop(Cfg c) { return c.PanelGap / 2 + 1.5 + c.TrayT; }
        // Centres of the SMA bulkheads on the faceplate.
        public static List<double[]> SmaCentres(Cfg c)
        {
            var pts = new List<double[]>();
            double y0 = TrayTop(c) + c.SmaRecessD / 2 + 0.2, y1 = c.UnitHeight - c.PanelGap / 2 - 2 - c.SmaRecessD / 2;
            double left = double.NaN;                  // right edge of the case before this one
            int n = SmaN(c), rows = (n + 1) / 2;
            foreach (double x in SdrXs(c))
            {
                if (SmaGrid(c))
                {
                    double right = x - c.SdrW / 2 - c.SmaBodyR, top = y1 + 1;   // the bodies just clear the case
                    if (!double.IsNaN(left)) right = (left + x - c.SdrW / 2 + c.SmaPitch) / 2;
                    for (int i = 0; i < n; i++) pts.Add(new[] { right - (1 - i % 2) * c.SmaPitch, top - i / 2 * (top - y0) / (rows - 1) });
                    left = x + c.SdrW / 2;
                    continue;
                }
                double gw = SmaGroupW(c, n), edge = x - c.SdrW / 2;
                double mid = double.IsNaN(left) ? edge - gw / 2 : (left + edge) / 2;
                for (int i = 0; i < n; i++)
                    pts.Add(new[] { mid - gw / 2 + c.SmaRecessD / 2 + i % 2 * c.SmaStagger, n == 1 ? (y0 + y1) / 2 : y1 - i * (y1 - y0) / (n - 1) });
                left = x + c.SdrW / 2;
            }
            if (c.RtlCount >= 1)
                for (int i = 0; i < (int)c.SmaPerRtl; i++)
                    pts.Add(new[] { RtlX(c) + (i - ((int)c.SmaPerRtl - 1) / 2.0) * c.SmaRtlPitch,
                                    c.SdrPortsFront >= 1 ? RtlWindowTop(c) + 2 * 1.5 + c.LabelH * 0.9 + c.SmaRecessD / 2 : (y0 + y1) / 2 });
            return pts;
        }

        static PartDef SdrSled(Cfg c)
        {
            var p = Panel(c, "SDR_SLED_1U", 1, (int)c.SdrCount + " x PlutoSky R1" + (c.RtlCount >= 1 ? " + RTL-SDR V3" : "") + " SDR sled, 1U");
            // Not on the tray floor: the faceplate reaches 1.5 mm below it, so the whole floor would be an overhang.
            p.PrintNote = "Face down, tray standing up; no supports";
            p.PrintStage = 5;
            double g = c.PanelGap / 2, fo = c.RailOpening / 2 - 0.6, z0 = -c.PanelT;
            double endS = c.SdrCount >= 1 ? c.SdrL + 2 * c.SdrHeadT : 0, endR = c.RtlCount >= 1 ? RtlBack(c) + c.RtlL : 0;
            double z1 = z0 - Math.Max(endS, endR) - c.SdrClr - c.PocketWallT - 3;
            double floorY = g + 1.5;                                   // tray floor sits just above the panel's bottom edge
            // Tray floor between the flanges, from the faceplate back.
            p.Boss(F, z1, z0 + 0.01, Loop.Rect(-fo, floorY, fo, floorY + c.TrayT));
            // Side walls continue the flanges back along the tray, so the tray isn't a cantilevered plate.
            foreach (double s in new[] { -1.0, 1.0 })
                p.Boss(F, z1, z0 + 0.01, Loop.Rect(s * fo, floorY, s * (fo - c.FlangeT), floorY + c.TrayT + c.SdrSideH));
            double top = floorY + c.TrayT;
            var windows = new List<Loop>();
            var straps = new List<Loop>();
            // Pocket from zf back to zb: two side walls from zw back, a stop at each back corner, clear of the jacks,
            // and a strap slot each side. With frontStops, a stop at each front corner too.
            Action<double, double, double, double, double, double, double, bool> pocket = (x, cw, zf, zb, zw, strapZ, stopW, frontStops) =>
            {
                double w = cw / 2 + c.SdrClr, zs = zb - c.SdrClr;
                foreach (double s in new[] { -1.0, 1.0 })
                {
                    p.Boss(F, zs - c.PocketWallT, zw, Loop.Rect(x + s * w, top - 0.01, x + s * (w + c.PocketWallT), top + c.PocketWallH));
                    p.Boss(F, zs - c.PocketWallT, zs, Loop.Rect(x + s * (w + c.PocketWallT), top - 0.01, x + s * (cw / 2 - stopW), top + c.PocketWallH));
                    if (frontStops)
                        p.Boss(F, zf + c.SdrClr, zw, Loop.Rect(x + s * (w + c.PocketWallT), top - 0.01, x + s * (cw / 2 - stopW), top + c.PocketWallH));
                    straps.Add(Loop.Rect(x + s * (w + c.PocketWallT + 1), strapZ - c.StrapSlotL / 2,
                                         x + s * (w + c.PocketWallT + 1 + c.StrapSlotW), strapZ + c.StrapSlotL / 2));
                }
            };
            foreach (double x in SdrXs(c))
            {
                double yc = top + c.SdrH / 2, hw = c.SdrW / 2 - c.SdrWindowSide, zf = z0 - c.SdrHeadT;
                pocket(x, c.SdrW, zf, zf - c.SdrL - c.SdrHeadT, SmaN(c) >= 1 ? z0 - c.SmaBodyL : z0 + 0.01, zf - c.SdrStrapZ, c.SdrWindowSide - 0.5, false);
                windows.Add(Loop.Rect(x - hw, yc - c.SdrWindowH / 2, x + hw, yc + c.SdrWindowH / 2));
            }
            if (c.RtlCount >= 1)
            {
                bool back = RtlBack(c) > 0;
                double x = RtlX(c), yc = top + c.RtlH / 2, h = c.RtlWindow / 2, zf = z0 - RtlBack(c);
                pocket(x, c.RtlW, zf, zf - c.RtlL, back ? zf + c.SdrClr + c.PocketWallT : z0 + 0.01, c.SdrPortsFront >= 1 ? zf - c.StrapSlotL / 2 - 8 : zf - c.RtlL + c.StrapSlotL / 2 + 8, 4, back);
                if (c.SdrPortsFront >= 1) windows.Add(Loop.Rect(x - c.RtlUsbW / 2, RtlWindowTop(c) - c.RtlUsbH, x + c.RtlUsbW / 2, RtlWindowTop(c)));
                else
                    if (!back) windows.Add(Loop.Rect(x - h, yc - h, x + h, yc + h));
            }
            p.CutOut(F, -c.PanelT - 1, 1, windows.ToArray());
            p.CutOut(T, floorY - 1, top + 1, straps.ToArray());
            var sma = SmaCentres(c);
            if (sma.Count > 0)
            {
                p.CutOut(F, -c.PanelT - 1, 1, sma.Select(q => Loop.Circle(q[0], q[1], c.SmaD / 2)).ToArray());
                p.CutOut(F, -c.PanelT - 1, -c.SmaSkin, sma.Select(q => Loop.Circle(q[0], q[1], c.SmaRecessD / 2)).ToArray());
            }
            var labels = SdrLabelList(c);
            if (labels.Count > 0) p.Ops.Add(new Op { Cut = true, Plane = F, From = -c.LabelDepth, To = 1, Labels = labels });
            p.At[1] = c.UBottom((int)c.SdrU);
            return p;
        }

        static string[] Names(string list) { return list.Split(',').Select(s => s.Trim()).ToArray(); }
        // Engraved on the faceplate: a title over each device, and each bulkhead's name beside it, with an arrow to its hole.
        static List<Label> SdrLabelList(Cfg c)
        {
            var list = new List<Label>();
            string[] sn = Names(c.SdrLabels).Concat(Enumerable.Repeat("", 9)).Take((int)c.SmaPerSdr).Concat(Names(c.ExtLabels)).ToArray(), rn = Names(c.RtlLabels), tn = Names(c.SdrTitles);
            var sma = SmaCentres(c);
            int n = SmaN(c), k = 0;
            double r = c.SmaRecessD / 2 + 0.5, topY = c.UnitHeight - c.PanelGap / 2 - 2.6 - c.TitleH;
            for (int d = 0; d < (int)c.SdrCount; d++)
            {
                if (d < tn.Length && tn[d].Length > 0) list.Add(Label.At(tn[d], SdrXs(c).ElementAt(d), topY, c.TitleH, 0));
                for (int i = 0; i < n; i++, k++)
                    if (i < sn.Length && sn[i].Length > 0)
                        list.Add(SmaGrid(c) ? Label.At(sn[i], sma[k][0], sma[k][1] - c.SmaBodyR - 0.6 - c.GridLabelH, c.GridLabelH, 0)
                               : i % 2 == 0 ? Label.At("<" + sn[i], sma[k][0] + r, sma[k][1] - c.LabelH / 2, c.LabelH, -1)
                                            : Label.At(sn[i] + ">", sma[k][0] - r, sma[k][1] - c.LabelH / 2, c.LabelH, 1));
            }
            if (c.RtlCount >= 1)
            {
                int d = (int)c.SdrCount;
                if (d < tn.Length && tn[d].Length > 0) list.Add(Label.At(tn[d], RtlX(c), topY, c.TitleH, 0));
                for (int i = 0; i < (int)c.SmaPerRtl; i++, k++)
                    if (i < rn.Length && rn[i].Length > 0)
                        list.Add(Label.At(rn[i], sma[k][0], sma[k][1] - r - 0.4 - c.LabelH * 0.9, c.LabelH * 0.9, 0));
            }
            return list;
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
            p.PrintStage = 6;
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
                                  PrintNote = "Standing on its grip, plate upright; no supports", PrintFace = "+z", PrintStage = 6 };
            // Not flat on the plate: the grip reaches past the plate's back, so the plate would hang over it.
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

        // ---------------------------------------------------------------- keystone snap-in
        // Two keystone ports in KWS's empty snap-in. File axes: x across the bay, y from the front face (-3) into the
        // rack, z up. Its face is a plain 7 mm plate between the clips (z 284.62 to 342.08).
        public const double KeyFace = -3, KeyPlateBack = 4, KeyPlateLo = 284.62, KeyPlateHi = 342.08, KeyMidX = -13.24;
        public static double KeyPitch(Cfg c) { return c.KeyH + c.KeyClr + c.KeyHookRoom + c.KeyLatchRoom + c.KeyWeb; }
        public static double KeyTunnelH(Cfg c) { return 2 * KeyPitch(c) - c.KeyWeb + 2 * c.KeyWall; }
        // Section of one port through its middle, as (height, depth behind the face); mid: the middle of its opening.
        static IEnumerable<double[]> KeyProfile(Cfg c, double mid)
        {
            double hh = (c.KeyH + c.KeyClr) / 2, d = mid - hh, u = mid + hh, back = c.KeyDepth, lip = c.KeyLip, bar = back - c.KeyBarT, lead = back - c.KeyBarLead;
            double ut = u + c.KeyLatchRoom, ub = ut - c.KeyLatchBar, dt = d - c.KeyHookRoom, db = dt + c.KeyHookBar, ch = c.KeyBarLead;
            return new[] {
                new[] { d, -1 }, new[] { u, -1 }, new[] { u, lip }, new[] { ut, lip + c.KeyLatchRoom }, new[] { ut, bar }, new[] { ub, bar },
                new[] { ub, lead }, new[] { ub + ch, back }, new[] { ub + ch, back + 1 }, new[] { db - ch, back + 1 }, new[] { db - ch, back },
                new[] { db, lead }, new[] { db, bar }, new[] { dt, bar }, new[] { dt, lip + c.KeyHookRoom }, new[] { d, lip } };
        }
        public static void KeystonePorts(Cfg c, PartDef p)
        {
            p.Description = "Keystone snap-in, 2 ports (on KWS's snap-in template)";
            p.Printed = true; p.Material = "PETG"; p.PrintNote = "Face down, like the other snap-ins; no supports";
            p.PrintFace = "-y"; p.PrintStage = 6;   // file axes: the face is at y = -3
            p.FileBox = new[] { -26.28, -3, 272.31, -0.2, 26.6, 354.39 };
            double hw = (c.KeyW + c.KeyClr) / 2, hh = (c.KeyH + c.KeyClr) / 2, lo = (KeyPlateLo + KeyPlateHi - KeyTunnelH(c)) / 2;
            double back = KeyFace + c.KeyDepth;
            p.Stock = new Op { Plane = T, From = KeyFace, To = KeyPlateBack, Loops = { Loop.Rect(KeyMidX - 9, KeyPlateLo, KeyMidX + 9, KeyPlateHi) } };
            p.Boss(T, KeyPlateBack - 0.01, back, Loop.Rect(KeyMidX - hw - c.KeyWall, lo, KeyMidX + hw + c.KeyWall, lo + KeyTunnelH(c)));
            for (int i = 0; i < 2; i++)
            {
                double z = lo + c.KeyWall + c.KeyHookRoom + hh + i * KeyPitch(c);
                p.CutOut(R, KeyMidX - hw, KeyMidX + hw, Loop.Poly(KeyProfile(c, z).Select(q => new[] { q[0], KeyFace + q[1] })));
            }
        }

        // PlutoSky reference blocks, in the sled's pockets.
        static PartDef SdrBlock(Cfg c, int side)
        {
            var xs = SdrXs(c).ToList();
            double x = side < 0 ? xs.First() : xs.Last();
            var p = new PartDef { Name = side < 0 ? "REF_PLUTOSKY_L" : "REF_PLUTOSKY_R", Description = "PlutoSky R1 (reference only)",
                                  Printed = false, Material = "-", Color = "#3a6ea5" };
            p.Boss(F, -c.SdrL, 0, Loop.Rect(-c.SdrW / 2, 0, c.SdrW / 2, c.SdrH));
            // Ports and SMAs as the case's plates are drawn: Ethernet, two USB-C and the SD slot; four SMAs 11 mm apart at the back.
            double l = -c.SdrW / 2;
            p.CutOut(F, -2, 1, Loop.Rect(l + 10.2, 7.8, l + 26.5, 21.6), Loop.Rect(l + 30.5, 7.8, l + 40.1, 11.4),
                     Loop.Rect(l + 46, 7.8, l + 55.5, 11.4), Loop.Rect(l + 28.2, 4.2, l + 43.6, 6.7));
            p.Boss(F, -c.SdrL - 10, -c.SdrL + 0.01, Enumerable.Range(0, 4).Select(i => Loop.Circle((i - 1.5) * 11, 8, 3.2)).ToArray());
            p.At = new[] { x, c.UBottom((int)c.SdrU) + TrayTop(c), -c.SdrHeadT };
            if (c.SdrPortsFront < 1) p.Instances.Add(new[] { p.At[0], p.At[1], -c.SdrHeadT - c.SdrL, 1 });   // turned round
            return p;
        }

        static PartDef RtlBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_RTLSDR_V3", Description = "RTL-SDR Blog V3 (reference only)",
                                  Printed = false, Material = "-", Color = "#9aa0a6" };
            p.Boss(F, -c.RtlL, 0, Loop.Rect(-c.RtlW / 2, 0, c.RtlW / 2, c.RtlH));
            // USB-A plug at one end, SMA at the other.
            Loop usb = Loop.Rect(-6, c.RtlH / 2 - 2.25, 6, c.RtlH / 2 + 2.25), smaJack = Loop.Circle(0, c.RtlH / 2, 3.2);
            bool usbFront = c.SdrPortsFront >= 1;
            p.Boss(F, -0.01, usbFront ? c.RtlPlugL : 10, usbFront ? usb : smaJack);
            p.Boss(F, -c.RtlL - (usbFront ? 10 : c.RtlPlugL), -c.RtlL + 0.01, usbFront ? smaJack : usb);
            p.At = new[] { RtlX(c), c.UBottom((int)c.SdrU) + TrayTop(c), -0.2 - RtlBack(c) };
            return p;
        }

        // ---------------------------------------------------------------- KWS stand-in
        // A plain model of the KWS Rack v2 frame, drawn when no KWS files are placed: the four vertical legs,
        // which are the rails. Each takes the M5 inserts, 3 per U, in an 8 mm rail at its outer face: the rear rails face the back.
        // Sizes measured from the KWS STEP. Reference only.
        public static double RearLegZ(Cfg c) { return -c.KwsD; }   // back face of the rear legs
        public static double KwsHalfW(Cfg c) { return c.RailOpening / 2 + c.KwsLegW; }
        static PartDef KwsStandIn(Cfg c)
        {
            var p = new PartDef { Name = "REF_KWS_FRAME", Description = "KWS Rack v2 frame, stand-in (reference only)",
                                  Printed = false, Material = "-", Color = "#8a9099" };
            double x0 = c.RailOpening / 2, x1 = KwsHalfW(c), d = c.KwsLegD, zb = RearLegZ(c);
            double y0 = c.RackBottom - c.KwsRing, y1 = c.RackTop + c.KwsTopGap;
            foreach (double sx in new[] { -1.0, 1.0 })
                foreach (double z in new[] { 0.0, zb + d })
                    p.Boss(T, y0, y1, Loop.ChamferRect(Lo(sx * x0, sx * x1), z - d, Hi(sx * x0, sx * x1), z, c.Chamfer));
            // The bottom ring: foot bars front and rear, side bars between them. No base plate: SWITCH_SHELF_1U replaces it.
            foreach (double z in new[] { 0.0, zb + d })
                p.Boss(T, y0, y0 + c.FootBarH, Loop.Rect(-x0 - 1, z - d, x0 + 1, z));
            foreach (double sx in new[] { -1.0, 1.0 })
                p.Boss(T, c.RackBottom - 12, c.RackBottom, Loop.Rect(sx * (x1 - 15), zb + d - 1, sx * x1, -d + 1));
            // The legs are L-shaped: behind each rail there is room, so the rear rail's inner face is KwsRailT from the back.
            p.CutOut(T, c.RackBottom, c.RackTop, new[] { -1.0, 1.0 }.SelectMany(sx => new[] {
                Loop.Rect(sx * (x0 - 1), -d - 1, sx * (x0 + c.KwsRailW), -c.KwsRailT),
                Loop.Rect(sx * (x0 - 1), zb + c.KwsRailT, sx * (x0 + c.KwsRailW), zb + d + 1) }).ToArray());
            var holes = new List<Loop>();
            for (int k = 0; k < (int)c.RackU; k++)
                foreach (double y in new[] { 6.35, 22.225, 38.1 })
                    foreach (double sx in new[] { -1.0, 1.0 })
                        holes.Add(Loop.Circle(sx * c.HoleSpacing / 2, c.RackBottom + k * c.UnitHeight + y, 3.2));
            p.CutOut(F, -9, 1, holes.ToArray());
            p.CutOut(F, zb - 1, zb + 9, holes.ToArray());
            return p;
        }

        // The stand-in's top: plate with the 120 mm fan shroud, and the two handles. The real ones are KWS's top frame and
        // the top-fan-plate remix in kws/layout.csv. Simplified shapes, reference only: don't print it.
        static PartDef KwsTopStandIn(Cfg c)
        {
            var p = new PartDef { Name = "REF_KWS_TOP", Description = "KWS top with 120 mm fan shroud and handles, stand-in (reference only)",
                                  Printed = false, Material = "-", Color = "#5f6b75" };
            double x1 = KwsHalfW(c), zc = -c.KwsD / 2, y0 = c.RackTop + c.KwsTopGap, y1 = y0 + 8, yt = c.RackTop + c.KwsHandleUp, s = c.Fan120Screw / 2;
            p.Boss(T, y0, y1, Loop.ChamferRect(-x1, -c.KwsD, x1, 0, c.Chamfer));
            p.Boss(T, y1 - 0.01, y0 + c.FanShroudH, Loop.ChamferRect(-64, zc - 64, 64, zc + 64, 4));
            var holes = new List<Loop> { Loop.Circle(0, zc, c.Fan120Hole / 2) };
            foreach (double dx in new[] { -s, s }) foreach (double dz in new[] { -s, s }) holes.Add(Loop.Circle(dx, zc + dz, c.Fan120ScrewD / 2));
            p.CutOut(T, y0 - 1, y0 + c.FanShroudH + 1, holes.ToArray());
            foreach (double x in new[] { -x1, x1 - 20 })
                p.Boss(R, x, x + 20,
                    Loop.Poly(new[] { new[] { zc - 122, y1 - 0.01 }, new[] { zc + 122, y1 - 0.01 }, new[] { zc + 65, yt }, new[] { zc - 65, yt } }),
                    Loop.Poly(new[] { new[] { zc - 90, y1 + 2 }, new[] { zc + 90, y1 + 2 }, new[] { zc + 57, yt - 12 }, new[] { zc - 57, yt - 12 } }));
            return p;
        }

        // 120 mm fan on the shroud: frame, hub and the struts that hold it.
        static PartDef Fan120Block(Cfg c)
        {
            var p = new PartDef { Name = "REF_FAN_120", Description = "120 mm fan (reference only)", Printed = false, Material = "-", Color = "#2b2f33" };
            double s = c.Fan120Screw / 2;
            var loops = new List<Loop> { Loop.ChamferRect(-60, -60, 60, 60, 4), Loop.Circle(0, 0, c.Fan120Hole / 2) };
            foreach (double dx in new[] { -s, s }) foreach (double dz in new[] { -s, s }) loops.Add(Loop.Circle(dx, dz, c.Fan120ScrewD / 2));
            p.Boss(T, 0, c.Fan120T, loops.ToArray());
            p.Boss(T, 0, 4, Loop.Rect(-59, -2, 59, 2));
            p.Boss(T, 0, 4, Loop.Rect(-2, -59, 2, 59));
            p.Boss(T, 0, c.Fan120T - 2, Loop.Circle(0, 0, 20));
            p.At = new[] { 0, c.RackTop + c.KwsTopGap + c.FanShroudH, -c.KwsD / 2 };
            return p;
        }

        // ---------------------------------------------------------------- hardware
        // Fasteners for the printed parts, counted from the same layout the parts use.
        public static List<Tuple<int, string, string>> Hardware(Cfg c)
        {
            int m = (int)Math.Round(c.RackU / c.ModuleU), u = (int)c.ModuleU, joints = m + 1;
            int eia = 2 * m * 3 * u, railScrews = 2 * m * u, splice = joints * 4 * 2, braces = 2 * m, deck = 2 * 2 * 2;
            int panels = 4 * (int)c.RackU;
            int straps = c.SdrCount >= 1 ? (int)c.SdrCount + (c.RtlCount >= 1 ? 1 : 0) : 0;
            var ps = PanelScrews(c);
            int ext = (int)(c.SdrCount * c.ExtPerSdr) + (c.RtlCount >= 1 ? Math.Max(0, (int)c.SmaPerRtl - 1) : 0);
            if (c.OwnFrame < 1)
                return new List<Tuple<int, string, string>>
                {
                    Tuple.Create(ps.Item1, "M5 x 10 socket head screw", "Our panels into the front rail inserts. Not longer: the switch shelf's would reach the switch"),
                    Tuple.Create(ps.Item2, "M5 x 16 socket head screw", "Panel screws with a LEAD_CLIP under them" + (ps.Item3 > 0 ? ", and CABLE_CLIPs on the rear legs" : "")),
                    Tuple.Create(c.Laptops >= 2 ? 4 : 0, string.Format("M5 x {0:F0} socket head screw", c.DockBeamScrew), "DOCK_BEAMs to the DOCK_SIDEs, under the KWS feet: fit these first"),
                    Tuple.Create(c.Laptops >= 1 ? 4 : 0, string.Format("M5 x {0:F0} socket head screw", c.Laptops >= 2 ? c.ClampScrew : 25), "FOOT_CLAMPs: fit them before the switch shelf"),
                    Tuple.Create(c.Laptops >= 2 ? 8 : c.Laptops >= 1 ? 4 : 0, "M5 heat-set insert, 7 mm OD x 8 mm", c.Laptops >= 2 ? "4 in the DOCK_SIDEs' tops, 4 in the DOCK_BEAMs from below" : "LAPTOP_PODs, for the FOOT_CLAMPs"),
                    Tuple.Create(c.SwitchBayU >= 1 ? 8 : 4, "M5 x 40 socket head screw", "Shelves' rear tabs, through REAR_SPACER or XGS_PSU_TRAY, into the rear rail inserts"),
                    Tuple.Create(c.SdrPortsFront >= 1 ? (int)(c.SdrCount * c.SmaPerSdr) : 0, "SMA bulkhead jumper, about 250 mm", "PlutoSkys: bulkhead jack with nut and washer, to an SMA plug"),
                    Tuple.Create(c.SdrPortsFront >= 1 ? 0 : (int)(c.SdrCount * c.SmaPerSdr), "SMA bulkhead adapter, female both ends", "SDR sled patch holes, with nut and washer"),
                    Tuple.Create(c.SdrPortsFront >= 1 ? 0 : (int)(c.SdrCount * c.SmaPerSdr), "SMA patch lead, male both ends, 150 mm", "PlutoSky SMA to a patch hole, at the front"),
                    Tuple.Create(c.RtlCount >= 1 && c.SmaPerRtl >= 1 ? 1 : 0, c.SdrPortsFront >= 1 ? "SMA bulkhead jumper, about 200 mm" : "SMA bulkhead jumper, about 150 mm", "RTL-SDR: bulkhead jack with nut and washer, to an SMA plug"),
                    Tuple.Create(c.RtlCount >= 1 && c.SdrPortsFront >= 1 ? 1 : 0, "USB-A extension lead", "RTL-SDR"),
                    Tuple.Create(ext, "SMA bulkhead adapter, female both ends", "The EXT holes, with nut and washer: an outside antenna's coax joins one at the back"),
                    Tuple.Create(ext, "SMA lead, male both ends, 100 to 150 mm", "EXT to TX or RX, at the front"),
                    Tuple.Create(c.LeadClips.Trim().Length > 0 ? 1 : 0, "Network lead, 0.5 m", "XGS port 1 (LAN) to switch port 1, through the left LEAD_CLIPs"),
                    Tuple.Create(straps + (HasPsu(c) ? 2 : 0), "Hook-and-loop strap, 20 mm",
                        "Under 2.5 mm thick: " + string.Join(", ", new[] { straps > 0 ? straps + " for the SDR sled" : "", HasPsu(c) ? "2 for the XGS power supply" : "" }.Where(t => t.Length > 0))),
                    Tuple.Create(c.PiCluster >= 1 && c.SdrPortsFront < 1 ? (int)c.SdrCount : 0, "RJ45 keystone coupler", "PI_KEYSTONE_2, with a short Ethernet lead to each PlutoSky"),
                    Tuple.Create(4 * (int)c.PiCount, "M2.5 x 6 screw", c.PiCluster >= 1 ? "Pis on their snap-in mounts" : "Pis on their sleds"),
                }.Where(h => h.Item1 > 0).ToList();
            return new List<Tuple<int, string, string>>
            {
                Tuple.Create(eia + railScrews + splice, "M5 heat-set insert, 7 mm OD x 8 mm", string.Format("{0} rail holes, {1} rail screws, {2} splices", eia, railScrews, splice)),
                Tuple.Create(panels + railScrews + splice, "M5 x 16 button head screw", string.Format("{0} panels (full rack), {1} rails, {2} splices", panels, railScrews, splice)),
                Tuple.Create(2 * braces + deck, "M5 x 30 socket head screw", string.Format("{0} braces, {1} drawer and cap", 2 * braces, deck)),
                Tuple.Create(2 * braces + deck, "M5 hex nut", "In the brace and deck slots"),
                Tuple.Create(c.SdrPortsFront >= 1 ? (int)(c.SdrCount * c.SmaPerSdr) : 0, "SMA bulkhead jumper, about 250 mm", "PlutoSkys: bulkhead jack with nut and washer, to an SMA plug"),
                    Tuple.Create(c.SdrPortsFront >= 1 ? 0 : (int)(c.SdrCount * c.SmaPerSdr), "SMA bulkhead adapter, female both ends", "SDR sled patch holes, with nut and washer"),
                    Tuple.Create(c.SdrPortsFront >= 1 ? 0 : (int)(c.SdrCount * c.SmaPerSdr), "SMA patch lead, male both ends, 150 mm", "PlutoSky SMA to a patch hole, at the front"),
                    Tuple.Create(c.RtlCount >= 1 && c.SmaPerRtl >= 1 ? 1 : 0, c.SdrPortsFront >= 1 ? "SMA bulkhead jumper, about 200 mm" : "SMA bulkhead jumper, about 150 mm", "RTL-SDR: bulkhead jack with nut and washer, to an SMA plug"),
                    Tuple.Create(c.RtlCount >= 1 ? Math.Max(0, (int)c.SmaPerRtl - 1) : 0, "SMA bulkhead adapter, female both ends", "RTL-SDR's EXT hole: an outside antenna's coax joins it at the back"),
                    Tuple.Create(c.RtlCount >= 1 && c.SdrPortsFront >= 1 ? 1 : 0, "USB-A extension lead", "RTL-SDR"),
                Tuple.Create(4 * (int)c.PiCount, "M2.5 x 6 screw", "Pis on their sleds"),
            }.Where(h => h.Item1 > 0).ToList();
        }

        // KWS frame: (M5 x 10 in our panels, M5 x 16 under a clip, of those the CABLE_CLIPs). A LEAD_CLIP on a KWS panel, such as the
        // Pi cluster's, takes an M5 x 16 in place of KWS's own screw; KWS's other panel screws are in its own list.
        static Tuple<int, int, int> PanelScrews(Cfg c)
        {
            var ours = new List<Tuple<int, int>> { Tuple.Create((int)c.XgsU, 2) };
            if (c.SdrCount >= 1) ours.Add(Tuple.Create((int)c.SdrU, 1));
            if (c.PiCluster < 1) ours.Add(Tuple.Create((int)c.PiU, 2));
            if (c.SwitchBayU >= 1) ours.Add(Tuple.Create((int)c.SwitchBayU, 1));
            if (c.BlankU >= 1) ours.Add(Tuple.Create((int)c.BlankU, 1));
            if (c.FanU >= 1) ours.Add(Tuple.Create((int)c.FanU, 1));
            var holes = new HashSet<string>();
            foreach (var o in ours)
                for (int k = 0; k < o.Item2; k++)
                    foreach (string side in new[] { "L", "R" })
                        foreach (string tb in new[] { "T", "B" }) holes.Add(side + (o.Item1 + k) + tb);
            var clips = new HashSet<string>();
            foreach (var side in new[] { Tuple.Create("L", c.LeadClips), Tuple.Create("R", c.WanClips) })
                foreach (string t in Names(side.Item2.ToUpperInvariant()).Where(q => q.Length > 0)) clips.Add(side.Item1 + t);
            int rear = c.ClipUs.Trim().Length > 0 ? Names(c.ClipUs).Count(q => q.Length > 0) : 0;
            return Tuple.Create(holes.Count(h => !clips.Contains(h)), clips.Count + rear, rear);
        }

        // ---------------------------------------------------------------- frame
        // Two systems: the skeleton carries the load, the rails carry the gear.

        // Rail holes in one module's rail, as (y) above the module bottom: three per U (EIA-310).
        public static IEnumerable<double> RailHoleYs(Cfg c)
        {
            for (int k = 0; k < (int)c.ModuleU; k++)
                foreach (double y in new[] { 6.35, 22.225, 38.1 }) yield return k * c.UnitHeight + y;
        }
        // Rail-to-skeleton screws: one per U, at the middle of the U.
        public static IEnumerable<double> RailScrewYs(Cfg c)
        {
            for (int k = 0; k < (int)c.ModuleU; k++) yield return k * c.UnitHeight + c.UnitHeight / 2;
        }
        // Splice screw heights on a side frame of height H: SpliceY in from each end.
        public static double[] SpliceYs(Cfg c, double H) { return new[] { c.SpliceY, H - c.SpliceY }; }
        public static double[] DeckScrewZs(Cfg c) { return new[] { c.DeckScrewZa, c.DeckScrewZb }; }

        static Func<double, double, double> Lo = (a, b) => Math.Min(a, b);
        static Func<double, double, double> Hi = (a, b) => Math.Max(a, b);

        // One skeleton side: a ladder in the side plane, just outside the panels. end = false: a 3U module with a
        // diagonal, inserts for the rail screws and holes for the rear braces. end = true: the short end frame at
        // the bottom (drawer) or top (cap), with holes for the deck screws in its top stringer.
        // side = -1 left, +1 right. Bottom at y = 0, rail front at z = 0.
        public static PartDef SideFrame(Cfg c, int side, bool end)
        {
            double H = end ? c.EndH : c.ModuleH, s = side;
            double x0 = s * c.SkelX0, x1 = s * c.SkelX1, xl = s * (c.SkelX1 - c.LadderT);
            double zF = c.SkelFront, zFb = c.FrontPostBack, zRf = c.RearPostFront, zB = -c.FrameDepth;
            string lr = side < 0 ? "L" : "R";
            var p = new PartDef { Name = (end ? "SIDE_END_" : "SIDE_3U_") + lr,
                                  Description = (end ? "End frame side (bottom and top), " : "Skeleton side, one 3U module, ") + (side < 0 ? "left" : "right"),
                                  PrintNote = "Outer face down; no supports. Then heat-set the M5 inserts", PrintFace = side < 0 ? "-x" : "+x", PrintStage = 2 };
            // Posts and the top and bottom stringers, the full thickness of the side.
            p.Boss(R, Lo(x0, x1), Hi(x0, x1), Loop.ChamferRect(zFb, 0, zF, H, c.Chamfer));
            p.Boss(R, Lo(x0, x1), Hi(x0, x1), Loop.ChamferRect(zB, 0, zRf, H, c.Chamfer));
            double zf = zFb + 0.01, zr = zRf - 0.01, sh = c.StringerH, dw = c.DiagonalW / 2;
            p.Boss(R, Lo(x0, x1), Hi(x0, x1), Loop.Rect(zr, 0, zf, sh));
            p.Boss(R, Lo(x0, x1), Hi(x0, x1), Loop.Rect(zr, H - sh, zf, H));
            if (!end)
                p.Boss(R, Lo(xl, x1), Hi(xl, x1), Loop.Poly(new[] {
                    new[] { zf, sh - 0.01 }, new[] { zf, sh + 2 * dw * 1.4 }, new[] { zr, H - sh + 0.01 }, new[] { zr, H - sh - 2 * dw * 1.4 } }));
            // Splice inserts, both ends of both posts: set from the inner face, clearance to the outer face, so the
            // splice screw pulls the insert outward into the shoulder.
            var splice = new List<Loop>();
            foreach (double z in new[] { c.SpliceZf, c.RearZc })
                foreach (double y in SpliceYs(c, H))
                    splice.Add(Loop.Circle(z, y, c.InsertHoleD / 2));
            double xsI = s * (c.SkelX0 + c.InsertPocket);
            p.CutOut(R, Lo(x0 - s, xsI), Hi(x0 - s, xsI), splice.ToArray());
            p.CutOut(R, Lo(xsI - s * 0.5, x1 + s), Hi(xsI - s * 0.5, x1 + s),
                     splice.Select(l => Loop.Circle(l.C[0], l.C[1], c.M5Clear / 2)).ToArray());
            if (!end)
            {
                // Rail screws come from the inside, so these inserts go in from the outer face and pull inward.
                var rail = RailScrewYs(c).Select(y => Loop.Circle(c.RailScrewZ, y, c.InsertHoleD / 2)).ToArray();
                double xrI = s * (c.SkelX1 - c.InsertPocket);
                p.CutOut(R, Lo(xrI, x1 + s), Hi(xrI, x1 + s), rail);
                p.CutOut(R, Lo(x0 - s, xrI + s * 0.5), Hi(x0 - s, xrI + s * 0.5),
                         rail.Select(l => Loop.Circle(l.C[0], l.C[1], c.M5Clear / 2)).ToArray());
                // Brace bolts: clearance right through the rear post.
                p.CutOut(R, Lo(x0 - s, x1 + s), Hi(x0 - s, x1 + s),
                         Loop.Circle(c.RearZc, c.BraceY, c.M5Clear / 2), Loop.Circle(c.RearZc, H - c.BraceY, c.M5Clear / 2));
            }
            else
            {
                // Deck screws: clearance through the top stringer, into nuts in the drawer deck or the cap.
                p.CutOut(R, Lo(x0 - s, x1 + s), Hi(x0 - s, x1 + s),
                         DeckScrewZs(c).Select(z => Loop.Circle(z, H - c.DeckScrewDrop, c.M5Clear / 2)).ToArray());
            }
            p.At = new[] { 0, 0, 0.0 };
            return p;
        }

        // A rail: the bar the panels screw to, and a web along the inside of the skeleton's front post.
        // EIA holes: clearance from the front, insert pocket from the back, so a panel screw pulls the insert
        // forward into the bar. Web holes: clearance for the screws out into the skeleton's inserts.
        public static PartDef Rail(Cfg c, int side)
        {
            double H = c.ModuleH, s = side, xi = s * c.RailOpening / 2, xo = s * c.RailX1, xw = s * (c.RailX1 - c.RailWebT);
            var p = new PartDef { Name = side < 0 ? "RAIL_3U_L" : "RAIL_3U_R",
                                  Description = "Rack rail, 3U, " + (side < 0 ? "left" : "right"),
                                  PrintNote = "On its outer face; no supports. Then heat-set the M5 inserts", PrintFace = side < 0 ? "-x" : "+x", PrintStage = 2 };
            p.Boss(T, 0, H, Loop.ChamferRect(Lo(xi, xo), -c.RailBarDepth, Hi(xi, xo), 0, c.Chamfer));
            p.Boss(T, 0, H, Loop.ChamferRect(Lo(xw, xo), c.FrontPostBack + 0.5, Hi(xw, xo), -c.RailBarDepth + 0.01, c.Chamfer / 2));
            double hx = s * c.HoleSpacing / 2, shoulder = -c.RailBarDepth + c.InsertPocket;
            p.CutOut(F, shoulder - 0.5, 1, RailHoleYs(c).Select(y => Loop.Circle(hx, y, c.M5Clear / 2)).ToArray());
            p.CutOut(F, -c.RailBarDepth - 1, shoulder, RailHoleYs(c).Select(y => Loop.Circle(hx, y, c.InsertHoleD / 2)).ToArray());
            p.CutOut(R, Lo(xw - s, xo + s), Hi(xw - s, xo + s),
                     RailScrewYs(c).Select(y => Loop.Circle(c.RailScrewZ, y, c.M5Clear / 2)).ToArray());
            p.Color = "#c8ccd0";
            return p;
        }

        // Rear cross brace between the rear posts. The bolt through each post runs into the brace end and through a
        // captive nut in a slot from the top face, so tightening pulls the nut against the slot.
        public static PartDef Brace(Cfg c)
        {
            double x = c.SkelX0 - 0.2, zc = c.RearZc, y = c.BraceY;
            var p = new PartDef { Name = "BRACE", Description = "Rear cross brace (two per module)",
                                  PrintNote = "Diagonally on the bed, flat on its back face, nut slots up; no supports", PrintFace = "-z", PrintDiagonal = true, PrintStage = 2 };
            p.Boss(F, zc - c.BraceDepth / 2, zc + c.BraceDepth / 2, Loop.ChamferRect(-x, y - c.BraceH / 2, x, y + c.BraceH / 2, c.Chamfer));
            double nutW = c.NutAF + c.NutClr, nutH = c.NutT + c.NutClr, nutR = c.NutAF / Math.Sqrt(3) + 0.5;
            double reach = c.BraceNutX + nutH / 2 + 4;
            p.CutOut(R, -x - 1, -x + reach, Loop.Circle(zc, y, c.M5Clear / 2));
            p.CutOut(R, x - reach, x + 1, Loop.Circle(zc, y, c.M5Clear / 2));
            p.CutOut(T, y - nutR, y + c.BraceH / 2 + 1,
                     Loop.Rect(-x + c.BraceNutX - nutH / 2, zc - nutW / 2, -x + c.BraceNutX + nutH / 2, zc + nutW / 2),
                     Loop.Rect(x - c.BraceNutX - nutH / 2, zc - nutW / 2, x - c.BraceNutX + nutH / 2, zc + nutW / 2));
            return p;
        }

        // Splice plate across a joint, on the outer face of a post: two M5 screws each side of the joint.
        // Local: centred on the joint (y = 0) and on its post line in z, inner face on x = 0, plate towards +x.
        public static PartDef Splice(Cfg c)
        {
            var p = new PartDef { Name = "SPLICE", Description = "Joint splice plate (four per joint)",
                                  PrintNote = "Flat; no supports", PrintFace = "-x", PrintStage = 2 };
            double w = c.SpliceW / 2, h = c.SpliceY + c.SpliceH / 2;
            p.Boss(R, 0, c.SpliceT, Loop.ChamferRect(-w, -h, w, h, c.Chamfer));
            p.CutOut(R, -1, c.SpliceT + 1, Loop.Circle(0, -c.SpliceY, c.M5Clear / 2), Loop.Circle(0, c.SpliceY, c.M5Clear / 2));
            return p;
        }

        // Deck screws into a 12 mm deck of half-width hw, deck top at yTop: a clearance hole in from each side face
        // and a nut slot from the deck's underside, so the screw pulls the nut outward against the slot.
        static void DeckNuts(Cfg c, PartDef p, double hw, double yTop)
        {
            double nutW = c.NutAF + c.NutClr, nutH = c.NutT + c.NutClr, nutR = c.NutAF / Math.Sqrt(3) + 0.5;
            double y = yTop - c.DeckScrewDrop, reach = c.DeckNutX + nutH / 2 + 4;
            var holes = DeckScrewZs(c).Select(z => Loop.Circle(z, y, c.M5Clear / 2)).ToArray();
            p.CutOut(R, -hw - 1, -hw + reach, holes);
            p.CutOut(R, hw - reach, hw + 1, holes);
            var slots = new List<Loop>();
            foreach (double z in DeckScrewZs(c))
                foreach (double sx in new[] { -1.0, 1.0 })
                {
                    double xc = sx * (hw - c.DeckNutX);
                    slots.Add(Loop.Rect(xc - nutH / 2, z - nutW / 2, xc + nutH / 2, z + nutW / 2));
                }
            p.CutOut(T, yTop - c.DeckT - 1, y + nutR, slots.ToArray());
        }

        // Switch drawer: a tube the CS101-8 slides into from the front, ports forward, open at the back for its
        // leads. It hangs between the bottom end frames on four deck screws.
        public static PartDef SwitchBase(Cfg c)
        {
            double H = c.EndH, hw = c.BaseW / 2, w = c.SwW / 2 + c.SwClr, y0 = c.BaseFloor, y1 = H - c.DeckT;
            var p = new PartDef { Name = "SWITCH_BASE", Description = "Switch drawer for the CS101-8, in the bottom end frame",
                                  PrintNote = "Stand it on its back end, front opening up; no supports", PrintFace = "-z", PrintStage = 2 };
            p.Boss(F, -c.FrameDepth, c.SkelFront, Loop.ChamferRect(-hw, 0, hw, H, c.Chamfer), Loop.Rect(-w, y0, w, y1));
            double zs = c.SkelFront - (c.SwD + c.SwClr);
            p.Boss(F, zs - 4, zs, Loop.Rect(-w - 0.5, y0 - 0.5, -w + 30, y0 + c.StopH));
            p.Boss(F, zs - 4, zs, Loop.Rect(w - 30, y0 - 0.5, w + 0.5, y0 + c.StopH));
            DeckNuts(c, p, hw, H);
            // Side vents: the standard slot, two rows, beside the switch.
            var vents = new List<Loop>();
            double half = c.VentSlotL / 2 + c.VentSlotD / 2;
            for (double z = c.SkelFront - 6 - half; z - half > zs + 4; z -= c.VentPitchX)
                foreach (double dy in new[] { -c.VentPitchY / 2, c.VentPitchY / 2 })
                    vents.Add(Loop.Slot(z, (y0 + y1) / 2 + dy, c.VentSlotL, c.VentSlotD));
            p.CutOut(R, -hw - 1, hw + 1, vents.ToArray());
            return p;
        }

        public static double[][] AntennaCentres(Cfg c)
        {
            double x = c.BaseW / 2 - c.AntennaInset, z = -c.FrameDepth + c.AntennaInset;
            return new[] { new[] { -x, z }, new[] { x, z } };
        }
        public static double[] FanCentre(Cfg c) { return new[] { 0, (c.FrontPostBack + c.RearPostFront) / 2 }; }

        // Top cap: a 12 mm plate in the top end frame, on four deck screws. 120 mm exhaust fan under it, RP-SMA
        // bulkheads for the XGS antennas at the back corners.
        public static PartDef TopCap(Cfg c)
        {
            double hw = c.BaseW / 2;
            var p = new PartDef { Name = "TOP_CAP", Description = "Top cap: 120 mm exhaust fan and 2 RP-SMA bulkheads",
                                  PrintNote = "Top face down; no supports", PrintFace = "+y", PrintStage = 2 };
            p.Boss(T, 0, c.DeckT, Loop.ChamferRect(-hw, -c.FrameDepth, hw, c.SkelFront, c.Chamfer));
            var fc = FanCentre(c);
            double s = c.Fan120Screw / 2;
            var holes = Grille(c, fc[0], fc[1], c.Fan120Hole / 2).ToList();
            foreach (double dx in new[] { -s, s }) foreach (double dz in new[] { -s, s })
                holes.Add(Loop.Circle(fc[0] + dx, fc[1] + dz, c.Fan120ScrewD / 2));
            foreach (var a in AntennaCentres(c)) holes.Add(Loop.Circle(a[0], a[1], c.AntennaHoleD / 2));
            p.CutOut(T, -1, c.DeckT + 1, holes.ToArray());
            DeckNuts(c, p, hw, c.DeckT);
            p.At = new[] { 0, c.RackTop + c.EndH - c.DeckT, 0.0 };
            return p;
        }

        // Reference blocks for clearance checks in the assembly. Not printed.
        static PartDef XgsBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_XGS88W", Description = "Sophos XGS 88w (reference only)", Printed = false, Material = "-", Color = "#3a6ea5" };
            p.Boss(F, -c.XgsD, 0, Loop.Rect(-c.XgsW / 2, 0, c.XgsW / 2, c.XgsH));
            // Ports, scaled from the drawing in Sophos's manual: 12 V, COM over USB, then 1/LAN and 3 over 2/WAN and 4.
            if (c.XgsPortsFront >= 1)
                p.CutOut(F, -2, 1, Loop.Circle(c.XgsDcX, 16, 5), Loop.Rect(-22, 25, -9, 36), Loop.Rect(-22, 13, -9, 19),
                         Loop.Rect(16, 25, 28, 36), Loop.Rect(31, 25, 43, 36), Loop.Rect(16, 11, 28, 22), Loop.Rect(31, 11, 43, 22));
            double u0 = c.UBottom((int)c.XgsU + 1);
            p.At = new[] { 0, u0 + c.ShelfFloorY + c.ShelfFloorT, -1.5 };
            return p;
        }

        // XGS 88w shelf, 2U: a front panel with a window for the XGS's front LEDs, a floor with side lips that runs back
        // to the rear rail, and two rear tabs that screw into the rear legs' inserts. Open at the back for the ports.
        // The rear rail's inner face, the one gear inside the rack can screw to.
        static double RearRailZ(Cfg c) { return -(c.KwsD - c.KwsRailT); }
        // Front face of a shelf's rear tabs, in the shelf's own z. Their back faces are level with the front of the rear legs;
        // a shelf reaching the rail itself would be too tall to print, so REAR_SPACER fills the gap.
        static double ShelfBack(Cfg c) { return -(c.KwsD - c.KwsLegD) - c.PanelT + c.ShelfRearT; }
        // Block between a shelf's rear tab and the rear rail; two long M5 go through the tab and the block into the rail.
        static PartDef RearSpacer(Cfg c)
        {
            var p = new PartDef { Name = "REAR_SPACER", Description = "Spacer between a shelf's rear tab and the rear rail", Material = "PETG",
                                  Color = "#f7b600", PrintNote = "Standing on end, holes vertical; no supports",
                                  PrintFace = "-z", PrintStage = 3 };
            double len = c.KwsLegD - c.KwsRailT, y0 = c.PanelGap / 2 + 0.6, y1 = c.UnitHeight - c.PanelGap / 2 - 0.6;
            p.Boss(F, 0, len, Loop.ChamferRect(-6.5, y0, 6.5, y1, 1));
            p.CutOut(F, -1, len + 1, PanelHoleYs(c, 1).Select(y => Loop.Slot(0, y, c.RackHoleSlot, c.RackHoleD)).ToArray());
            var us = new List<int>();
            if (!HasPsu(c)) us.Add((int)c.XgsU + 1);
            if (c.SwitchBayU >= 1) us.Add((int)c.SwitchBayU);
            foreach (int u in us) foreach (int sx in new[] { -1, 1 })
                p.Instances.Add(new[] { sx * c.HoleSpacing / 2, c.UBottom(u), RearRailZ(c), 0 });
            return p;
        }
        // ---- The XGS's power supply, behind it. Rack z of the space it has: from the strap slots behind the XGS's stop to those at the tray's lip.
        public static bool HasPsu(Cfg c) { return c.OwnFrame < 1 && c.XgsPsu >= 1 && c.XgsPortsFront >= 1; }
        static double XgsStopZ(Cfg c) { return XgsBlock(c).At[2] - c.XgsD - 1; }   // front face of the stop
        const double PsuStopT = 3;
        public static double PsuZ1(Cfg c) { return XgsStopZ(c) - PsuStopT - 1.5 - c.PsuStrapW; }
        public static double PsuZ0(Cfg c) { return -c.KwsD + PsuStopT + 1.5 + c.PsuStrapW; }
        public static double PsuRoomW(Cfg c) { return c.XgsW + 1; }                // between the shelf's side lips
        // Carries the shelf's floor on to the back of the frame. Its end blocks stand in for the shelf's two rear spacers. Origin: the
        // back of the shelf, at the bottom of its lower U.
        static PartDef PsuTray(Cfg c)
        {
            var p = new PartDef { Name = "XGS_PSU_TRAY", Description = "Extends XGS_SHELF_2U to the back of the frame, for the XGS's power supply", Material = "PETG",
                                  Color = "#f7b600", PrintNote = "Floor down; no supports", PrintFace = "-y", PrintStage = 4 };
            double fy = c.ShelfFloorY, xy = fy + c.ShelfFloorT, len = c.KwsLegD - c.KwsRailT, fo = c.RailOpening / 2 - 0.6, zo = RearRailZ(c) + len;
            double zb = -c.KwsD - zo, y1 = c.UnitHeight - c.PanelGap / 2 - 0.6;
            p.Boss(T, fy, xy, Loop.Rect(-fo, zb, fo, 0));
            foreach (int sx in new[] { -1, 1 })
            {
                p.Boss(F, -len, 0, Loop.ChamferRect(sx * (fo - 3), fy, sx * (c.HoleSpacing / 2 + 6.5), y1, 1));
                p.Boss(F, zb, -len + 0.01, Loop.Rect(sx * (fo - 3), fy, sx * fo, y1 - 1));   // on between the rails, to the back
                p.CutOut(F, -len - 1, 1, PanelHoleYs(c, 1).Select(y => Loop.Slot(sx * c.HoleSpacing / 2, y, c.RackHoleSlot, c.RackHoleD)).ToArray());
            }
            p.Boss(F, zb, zb + PsuStopT, Loop.Rect(-fo, fy, fo, xy + c.PsuLipH));
            p.CutOut(T, fy - 1, xy + 1, HexGrid(c, -fo + 10, PsuZ0(c) - zo + 2, fo - 10, -2).ToArray());
            p.CutOut(T, fy - 1, xy + 1, PsuStraps(c, PsuZ0(c) - zo - c.PsuStrapW));
            p.At = new[] { 0, c.UBottom((int)c.XgsU + 1), zo };
            return p;
        }
        static Loop[] PsuStraps(Cfg c, double z0)
        {
            return new[] { -1, 1 }.Select(s => Loop.Rect(s * c.PsuStrapX - c.StrapSlotL / 2, z0, s * c.PsuStrapX + c.StrapSlotL / 2, z0 + c.PsuStrapW)).ToArray();
        }
        static PartDef PsuBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_XGS_PSU", Description = "XGS 88w power supply (reference only, estimated)", Printed = false, Material = "-", Color = "#2b2f33" };
            p.Boss(F, -c.PsuD, 0, Loop.ChamferRect(-c.PsuW / 2, 0, c.PsuW / 2, c.PsuH, 2));
            p.At = new[] { 0, c.UBottom((int)c.XgsU + 1) + c.ShelfFloorY + c.ShelfFloorT, (PsuZ0(c) + PsuZ1(c) + c.PsuD) / 2 };
            return p;
        }

        static PartDef XgsShelf(Cfg c)
        {
            var p = Panel(c, "XGS_SHELF_2U", 2, "XGS 88w shelf, 2U: front panel, floor to the rear rail, rear tabs");
            // On its face, 230 mm tall: the rear tabs and the stop behind the XGS hang over nothing, so they need supports.
            p.PrintNote = "Standing on its front face, floor vertical, brim; supports under the rear tabs and the stop";
            p.PrintBrim = p.PrintSupport = p.PrintDiagonal = true; p.PrintStage = 4;
            double fy = c.ShelfFloorY, ft = c.ShelfFloorT, xy = fy + ft;
            double fi = c.RailOpening / 2 - 0.6 - c.FlangeT, back = ShelfBack(c);
            double hw = c.XgsW / 2 + 0.5;
            // window in the face: the XGS's end (its ports and antennas, or its LEDs), less a 4 mm frame that stops it sliding out
            p.CutOut(F, -c.PanelT - 1, 1, Loop.ChamferRect(-c.XgsW / 2 + 4, xy + 4, c.XgsW / 2 - 4, xy + c.XgsH - 4, c.Chamfer));
            if (c.XgsPortsFront >= 1)
            {
                // openings up from the window for the antenna hinges; the 12 V lead, coming forward over the XGS, goes through the left one
                double wt = xy + c.XgsH - 4 - 0.01;
                p.CutOut(F, -c.PanelT - 1, 1,
                    Loop.Rect(-c.XgsAntennaX - c.XgsAntennaD / 2 - 3, wt, -c.XgsAntennaX + c.XgsAntennaD / 2 + 3, c.XgsNotchTop),
                    Loop.Rect(c.XgsAntennaX - c.XgsAntennaD / 2 - 3, wt, c.XgsAntennaX + c.XgsAntennaD / 2 + 3, c.XgsNotchTop));
            }
            // floor, side lips, rear cross bar
            p.Boss(T, fy, xy, Loop.Rect(-fi, -c.PanelT + 0.01, fi, back - c.ShelfRearT));
            bool psu = HasPsu(c);
            double zs = XgsStopZ(c) - c.PanelT, zp = PsuZ1(c) - c.PanelT;   // front face of the stop, and of the power supply's space
            p.CutOut(T, fy - 1, xy + 1, HexGrid(c, -hw + 8, -c.PanelT - c.FlangeDepth - 6, hw - 8, psu ? zs + 2 : back + 20).ToArray());
            if (psu)
            {
                p.CutOut(T, fy - 1, xy + 1, HexGrid(c, -hw + 8, zp - 2, hw - 8, back + 2).ToArray());
                p.CutOut(T, fy - 1, xy + 1, PsuStraps(c, zp));
            }
            foreach (int sx in new[] { -1, 1 })
                p.Boss(T, xy - 0.01, xy + c.ShelfLipH, Loop.Rect(sx * hw, -c.PanelT - c.FlangeDepth, sx * (hw + c.ShelfLipT), back - c.ShelfRearT));
            // a cross bar ties the tabs to the floor; with a power supply only its ends, outside the lips
            foreach (var r in psu ? new[] { Loop.Rect(-fi, fy, -hw - 0.01, xy + c.ShelfLipH), Loop.Rect(hw + 0.01, fy, fi, xy + c.ShelfLipH) } : new[] { Loop.Rect(-fi, fy, fi, xy + c.ShelfLipH) })
                p.Boss(F, back - c.ShelfRearT, back - c.ShelfRearT + 8, r);
            // stop behind the XGS: plugging leads in at the front pushes it back
            double sw = psu ? hw + 1 : 80;   // lip to lip, to stiffen the floor in place of the cross bar
            p.Boss(T, xy - 0.01, xy + c.ShelfLipH, Loop.Rect(-sw, zs - PsuStopT, sw, zs));
            // rear tabs on the rear legs' front faces, with the bottom U's rail holes
            double tw = c.PanelWidth / 2;
            foreach (int sx in new[] { -1, 1 })
            {
                p.Boss(F, back - c.ShelfRearT, back, Loop.ChamferRect(sx * (tw - c.ShelfRearTabW - 4), fy, sx * tw, c.UnitHeight - c.PanelGap / 2, c.Chamfer));
                p.CutOut(F, back - c.ShelfRearT - 1, back + 1, PanelHoleYs(c, 1).Select(y => Loop.Slot(sx * c.HoleSpacing / 2, y, c.RackHoleSlot, c.RackHoleD)).ToArray());
            }
            // its name, in the middle of the plain top half
            PanelName(c, p, c.XgsLabel, (c.XgsNotchTop + 2 * c.UnitHeight) / 2, c.XgsLabelH);
            p.At[1] = c.UBottom((int)c.XgsU + 1);
            return p;
        }
        static void PanelName(Cfg c, PartDef p, string name, double y, double h)
        {
            if (name.Trim().Length > 0)
                p.Ops.Add(new Op { Cut = true, Plane = F, From = -c.LabelDepth, To = 1, Labels = { Label.At(name.Trim(), 0, y - h / 2, h, 0) } });
        }

        // The two XGS antennas, origin at the connector on the XGS's port side: the RP-SMA
        // connector and nut, the hinge knuckle, then the whip, up or straight out.
        static PartDef XgsAntenna(Cfg c)
        {
            var p = new PartDef { Name = "REF_XGS_ANTENNA", Description = "XGS 88w antenna (reference only, estimated)", Printed = false, Material = "-", Color = "#2b2f33" };
            double r = c.XgsAntennaD / 2, hz = 12, hl = 14;
            p.Boss(F, 0, hz, Loop.Circle(0, 0, 4.5));
            p.Boss(F, hz, hz + hl, Loop.Rect(-r, -r, r, r + 2));
            if (c.XgsAntennaUp >= 1) p.Boss(T, r + 2, c.XgsAntennaL, Loop.Circle(0, hz + hl / 2, r));
            else p.Boss(F, hz + hl, hz + c.XgsAntennaL, Loop.Circle(0, 0, r));
            // on the XGS's port side: facing the rack front, or the back after a half turn about the vertical
            var x = XgsBlock(c).At;
            bool front = c.XgsPortsFront >= 1;
            double y = x[1] + c.XgsAntennaY, z = front ? x[2] : x[2] - c.XgsD;
            p.Instances = new List<double[]> { new[] { -c.XgsAntennaX, y, z, front ? 0 : 1 }, new[] { c.XgsAntennaX, y, z, front ? 0 : 1 } };
            return p;
        }

        static double SwitchFrontZ(Cfg c) { return -c.KwsRailT - c.SwGap; }   // wider than the rail opening, so it tucks in behind the rails
        static PartDef SwitchBlock(Cfg c)
        {
            var p = new PartDef { Name = "REF_CS101_8", Description = "Sophos CS101-8 (reference only)", Printed = false, Material = "-", Color = "#3a6ea5" };
            p.Boss(F, -c.SwD, 0, Loop.Rect(-c.SwW / 2, 0, c.SwW / 2, c.SwH));
            // Ports 1-8 from the left, then two SFP, scaled from the drawing in Sophos's manual.
            p.CutOut(F, -2, 1, Enumerable.Range(0, 8).Select(i => -66.7 + 16 * i + (i > 3 ? 4.6 : 0)).Select(x => Loop.Rect(x - 6, 6.5, x + 6, 17.5))
                .Concat(new[] { Loop.Rect(69, 6.5, 84, 16), Loop.Rect(93, 6.5, 108, 16) }).ToArray());
            p.At = c.OwnFrame >= 1 ? new[] { 0, c.BaseFloor, c.SkelFront - c.SwClr / 2 }
                                   : new[] { 0, c.RackBottom + c.SwShelfTop, SwitchFrontZ(c) };
            return p;
        }

        // Width of the port window in SWITCH_SHELF_1U: nearly the whole rail opening.
        public static double BayWindowW(Cfg c) { return c.RailOpening - 1.2 - 2 * c.FlangeT - 2; }
        // Honeycomb side plate, 3U: KWS's plain side plate with a hex grid. Drawn standing in the right-hand slot (YZ plane);
        // a half turn puts the same part in the left one. RackU / 3 per side: two for 6U.
        static PartDef SideHoneyPlate(Cfg c)
        {
            var p = new PartDef { Name = "SIDE_HONEY_3U", Description = "Honeycomb side plate, 3U (slides into the KWS leg slots)",
                                  Material = "PETG", Color = "#3d4752", PrintNote = "Flat on the bed; no supports",
                                  PrintFace = "-x", PrintStage = 7 };
            double hd = c.SidePlateD / 2, h = c.SidePlateH;
            p.Boss(R, c.SideHoneyX, c.SideHoneyX + c.SidePlateT, Loop.ChamferRect(-hd, 0, hd, h, 1));
            p.CutOut(R, c.SideHoneyX - 1, c.SideHoneyX + c.SidePlateT + 1,
                     HexGrid(c, -hd + c.HexBorder, c.HexBorderV, hd - c.HexBorder, h - c.HexBorderV).ToArray());
            int n = (int)Math.Round(c.RackU / 3);
            double gap = (3 * c.UnitHeight - h) / 2, zc = -c.KwsD / 2;
            for (int k = 0; k < n; k++)
                foreach (int t in new[] { 0, 1 })
                    p.Instances.Add(new[] { 0, c.RackBottom + k * 3 * c.UnitHeight + gap, zc, t });
            return p;
        }

        // Flat-topped hexagons, HexAF across the flats and HexWeb apart, centred in the box (u0, v0)-(u1, v1); only whole ones.
        public static IEnumerable<Loop> HexGrid(Cfg c, double u0, double v0, double u1, double v1)
        {
            if (u0 > u1) { double t = u0; u0 = u1; u1 = t; }
            if (v0 > v1) { double t = v0; v0 = v1; v1 = t; }
            double pitch = c.HexAF + c.HexWeb, r = c.HexAF / Math.Sqrt(3), du = pitch * Math.Sqrt(3) / 2;
            int nu = (int)Math.Floor((u1 - u0 - 2 * r) / du) + 1, nv = (int)Math.Floor((v1 - v0 - c.HexAF) / pitch) + 1;
            double uc = (u0 + u1) / 2 - (nu - 1) * du / 2, vc = (v0 + v1) / 2 - (nv - 1) * pitch / 2;
            for (int i = 0; i < nu; i++)
                for (int j = -1; j <= nv; j++)
                {
                    double u = uc + i * du, v = vc + j * pitch + (i % 2 == 1 ? pitch / 2 : 0);
                    if (v - c.HexAF / 2 < v0 - 1e-6 || v + c.HexAF / 2 > v1 + 1e-6) continue;
                    yield return Loop.Poly(Enumerable.Range(0, 6).Select(k => new[] { u + r * Math.Cos(k * Math.PI / 3), v + r * Math.Sin(k * Math.PI / 3) }));
                }
        }

        // Cable clip for the rear legs: a plate on the rail insert (one M5) and a J hook that holds a bundle of up to
        // four Cat6 leads (16 x 21 mm inside), open on the rack-centre side so leads push in. Origin: the insert hole
        // on the rear rail face, +z forward.
        // Holds the network leads against the front legs: LAN down the left one from the XGS to the switch, WAN up the right one to the XGS. A tab goes under a panel screw;
        // beside the panel, an open channel takes two network leads, pushed in from the front. Origin: the screw, at the
        // panel's front face. Turned upside down it fits the right leg.
        static PartDef LeadClip(Cfg c)
        {
            var p = new PartDef { Name = "LEAD_CLIP", Description = "Lead clip for the front legs, under a panel screw", Material = "PETG",
                                  Color = "#f7b600", PrintNote = "On its side (channel profile flat); no supports",
                                  PrintFace = "-y", PrintStage = 1 };
            p.Boss(T, -5, 5, Loop.Poly(LeadClipProfile()));
            p.CutOut(F, -1, 4, Loop.Slot(0, 0, c.RackHoleSlot, c.RackHoleD));
            foreach (int side in new[] { -1, 1 })
                foreach (string s in Names((side < 0 ? c.LeadClips : c.WanClips).ToUpperInvariant()).Where(q => q.Length > 0))
                {
                    int u;
                    if (s.Length < 2 || !int.TryParse(s.Substring(0, s.Length - 1), out u) || !(s.EndsWith("T") || s.EndsWith("B")))
                        throw new ArgumentException((side < 0 ? "--LeadClips" : "--WanClips") + ": expected a U and T or B, such as 3T, not " + s);
                    p.Instances.Add(new[] { side * c.HoleSpacing / 2, c.UBottom(u) + (s.EndsWith("T") ? 38.1 : 6.35), c.PanelT, 0, 0, 0, side < 0 ? 0 : 180 });
                }
            return p;
        }
        // (x, z): tab, inner wall and lip, then the channel floor, outer wall and lip, all 2.5 to 3 thick; a 6 mm mouth.
        static IEnumerable<double[]> LeadClipProfile()
        {
            return new[] {
                new[] { 6.5, 0.0 }, new[] { 6.5, 3.0 }, new[] { -6.5, 3.0 }, new[] { -6.5, 13.0 }, new[] { -12.5, 13.0 }, new[] { -12.5, 10.5 },
                new[] { -9.0, 10.5 }, new[] { -9.0, 3.0 }, new[] { -22.0, 3.0 }, new[] { -22.0, 10.5 }, new[] { -18.5, 10.5 }, new[] { -18.5, 13.0 },
                new[] { -24.5, 13.0 }, new[] { -24.5, 0.0 } };
        }

        static PartDef CableClip(Cfg c)
        {
            var p = new PartDef { Name = "CABLE_CLIP", Description = "Cable clip for the rear legs (XGS leads)", Material = "PETG",
                                  Color = "#f7b600", PrintNote = "On its side (hook profile flat); no supports",
                                  PrintFace = "-x", PrintStage = 7 };
            p.Boss(F, 0, 4, Loop.ChamferRect(-8, -10, 8, 10, 1));
            p.CutOut(F, -1, 5, Loop.Circle(0, 0, c.M5Clear / 2));
            p.Boss(T, -6, 6, Loop.Poly(new[] { new[] { -8.0, 3.99 }, new[] { -5.0, 3.99 }, new[] { -5.0, 25 }, new[] { 11.0, 25 },
                new[] { 11.0, 16 }, new[] { 14.0, 16 }, new[] { 14.0, 28 }, new[] { -8.0, 28 } }));
            double z = RearRailZ(c);
            foreach (var u in c.ClipUs.Split(',').Select(t => int.Parse(t.Trim())))
                p.Instances.Add(new[] { -c.HoleSpacing / 2, c.UBottom(u) + c.UnitHeight / 2, z, 0 });
            return p;
        }

        // Laptop pod: drawn as the right-hand one, a half turn makes the left. It sits under the end of both KWS feet, so
        // the rack stands on the two pods, and carries an upright laptop slot with lips beside the rack.
        static double PodTop(Cfg c) { return c.RailBottom - c.KwsFootDrop; }
        static double SlotX(Cfg c) { return c.KwsW / 2 + c.LaptopGap + c.LipT; }   // slot's inner edge
        static PartDef LaptopPod(Cfg c)
        {
            var p = new PartDef { Name = "LAPTOP_POD", Description = "Laptop pod: rack foot support with an upright laptop slot",
                                  Material = "PETG", Color = "#3d4752", PrintNote = "Base down, diagonal on the bed; no supports",
                                  PrintFace = "-y", PrintDiagonal = true, PrintStage = 1 };
            double top = PodTop(c), bot = top - c.PodT, d = c.KwsD, sx = SlotX(c), ox = sx + c.LaptopSlotW + c.LipT;
            p.Boss(T, bot, top, Loop.ChamferRect(c.PodInnerX, 0, ox, -d, 3));
            foreach (double x in new[] { sx - c.LipT, sx + c.LaptopSlotW })
                p.Boss(T, top - 0.01, top + c.LipH, Loop.ChamferRect(x, 0, x + c.LipT, -d, 1));
            p.CutOut(T, top - c.LaptopSlotD, top + c.LipH + 1, Loop.Rect(sx, 1, sx + c.LaptopSlotW, -d - 1));
            // M5 heat-set inserts for the foot clamps, just inside each foot
            foreach (double z in new[] { -(c.KwsLegD + 5), -(c.KwsD - c.KwsLegD - 5) })
                p.CutOut(T, top - 10, top + 1, Loop.Circle(c.ClampX, z, c.InsertHoleD / 2));
            // honeycomb between the feet, under the rack
            p.CutOut(T, bot - 1, top + 1, HexGrid(c, c.PodInnerX + 6, -(c.KwsD - c.KwsLegD - 14), sx - c.LipT - 6, -(c.KwsLegD + 14)).ToArray());
            p.Instances = new List<double[]> { new[] { 0, 0, 0.0, 0 }, new[] { 0, 0, -c.KwsD, 1.0 } };
            return p;
        }

        // Laptop dock under the rack. Heights from the floor: air gap, ledge, slot, ledge, slot, wall top, beams; the rack's feet
        // stand on the beams. DockIn: inside half-width (the wider laptop plus clearance).
        static double DockIn(Cfg c) { return Math.Max(c.XpsH, c.SbH) / 2 + c.DockClr; }
        static double DockWallH(Cfg c) { return c.DockFoot + 2 * (c.DockLedge + c.DockSlotH) + c.DockLedge; }
        static double DockFloor(Cfg c) { return PodTop(c) - c.DockBeamT - DockWallH(c); }
        static readonly double[] DockBeamZ = { -27, -233 };

        // Side wall, drawn on the right (a half turn makes the left): two ledges inside for the floor plates, hex vents, two inserts on top.
        static PartDef DockSide(Cfg c)
        {
            var p = new PartDef { Name = "DOCK_SIDE", Description = "Laptop dock side wall: two ledges, hex vents",
                                  Material = "PETG", Color = "#3d4752", PrintNote = "Outer face down, diagonal on the bed; no supports",
                                  PrintFace = "+x", PrintDiagonal = true, PrintStage = 1 };
            double y0 = DockFloor(c), xi = DockIn(c), xo = xi + c.DockWallT, d = c.KwsD, h = DockWallH(c);
            p.Boss(T, y0, y0 + h, Loop.ChamferRect(xi, 0, xo, -d, 2));
            foreach (double ly in new[] { c.DockFoot, c.DockFoot + c.DockLedge + c.DockSlotH })
            {
                // half the ledge carries the floor plates' lips; a full-height stop at each end keeps the plates in
                p.Boss(T, y0 + ly, y0 + ly + c.DockLedge / 2, Loop.Rect(xi - c.DockLedgeW, 0, xi + 0.01, -d));
                p.Boss(T, y0 + ly + c.DockLedge / 2 - 0.01, y0 + ly + c.DockLedge, Loop.Rect(xi - c.DockLedgeW, 0, xi + 0.01, -c.DockStop));
                p.Boss(T, y0 + ly + c.DockLedge / 2 - 0.01, y0 + ly + c.DockLedge, Loop.Rect(xi - c.DockLedgeW, -d + c.DockStop, xi + 0.01, -d));
            }
            p.CutOut(R, xi - 0.01, xo + 0.01, HexGrid(c, -d + 40, y0 + 8, -40, y0 + h - 8).ToArray());
            foreach (double z in DockBeamZ)
                p.CutOut(T, y0 + h - c.DockInsertDepth, y0 + h + 1, Loop.Circle(xi + c.DockWallT / 2, z, c.InsertHoleD / 2));
            p.Instances = new List<double[]> { new[] { 0, 0, 0.0, 0 }, new[] { 0, 0, -c.KwsD, 1.0 } };
            return p;
        }

        // Vented floor of a laptop slot, in two halves so it fits the bed. Its lips rest on the walls' ledges, its top level with
        // their end stops; the thicker middle hangs below them. The bottom pair stands DockFoot - (DockPlateT - DockLedge) off the desk.
        static PartDef DockPlate(Cfg c)
        {
            var p = new PartDef { Name = "DOCK_FLOOR", Description = "Laptop dock vented floor, half a slot", Material = "PETG", Color = "#3d4752",
                                  PrintNote = "Top face down; no supports", PrintFace = "+y", PrintStage = 1 };
            double g = c.DockPlateClr, xi = DockIn(c), len = (c.KwsD - 2 * c.DockStop - 3 * g) / 2, t = c.DockLedge;
            double xc = xi - c.DockLedgeW - g, vb = c.DockVentBorder;
            p.Boss(T, t - c.DockPlateT, t, Loop.Rect(-xc, -len / 2, xc, len / 2));
            p.CutOut(T, t - c.DockPlateT - 1, t + 1, HexGrid(c, -xc + vb, -len / 2 + vb, xc - vb, len / 2 - vb).ToArray());
            foreach (int s in new[] { -1, 1 })
                p.Boss(T, t / 2, t, Loop.Rect(s * (xi - c.DockLedgeW - g - 0.01), -len / 2, s * (xi - g), len / 2));
            for (int slot = 0; slot < 2; slot++)
                foreach (int s in new[] { 1, -1 })
                    p.Instances.Add(new[] { 0, DockFloor(c) + c.DockFoot + slot * (c.DockLedge + c.DockSlotH), -c.KwsD / 2 + s * (len + g) / 2, 0 });
            return p;
        }

        // Beam across the walls' tops under a KWS foot: counterbored M5 into each wall, and an insert for each foot clamp, set
        // from below so that the clamp's screw pulls it into a shoulder.
        static PartDef DockBeam(Cfg c)
        {
            var p = new PartDef { Name = "DOCK_BEAM", Description = "Laptop dock beam under a KWS foot",
                                  Material = "PETG", Color = "#3d4752", PrintNote = "Top down, diagonal on the bed; no supports",
                                  PrintFace = "+y", PrintDiagonal = true, PrintStage = 1 };
            double top = PodTop(c), b = top - c.DockBeamT, xo = DockIn(c) + c.DockWallT, w = c.DockBeamW / 2, xb = DockIn(c) + c.DockWallT / 2;
            p.Boss(T, b, top, Loop.ChamferRect(-xo, w, xo, -w, 2));
            foreach (int sx in new[] { -1, 1 })
            {
                p.CutOut(T, b - 1, top + 1, Loop.Circle(sx * xb, 0, c.M5Clear / 2));
                p.CutOut(T, top - c.DockBoreH, top + 1, Loop.Circle(sx * xb, 0, c.DockBoreD / 2));
                p.CutOut(T, b - 1, top + 1, Loop.Circle(sx * c.ClampX, -12, c.M5Clear / 2));
                p.CutOut(T, b - 1, b + c.InsertPocket, Loop.Circle(sx * c.ClampX, -12, c.InsertHoleD / 2));
            }
            p.Instances = new List<double[]> { new[] { 0, 0, DockBeamZ[0], 0 }, new[] { 0, 0, DockBeamZ[1], 1.0 } };
            return p;
        }

        // Laptop lying closed in a dock slot: 0 = XPS 15 9500 in the bottom slot, 1 = Surface Book in the top one.
        static PartDef DockLaptop(Cfg c, int slot)
        {
            bool xps = slot == 0;
            double l = xps ? c.XpsL : c.SbL, w = xps ? c.XpsH : c.SbH, t = xps ? c.XpsT : c.SbT;
            var p = new PartDef { Name = xps ? "REF_XPS15_9500" : "REF_SURFACE_BOOK", Description = (xps ? "Dell XPS 15 9500" : "Surface Book") + " closed (reference only)",
                                  Printed = false, Material = "-", Color = "#9aa3ab" };
            double y = DockFloor(c) + c.DockFoot + c.DockLedge + slot * (c.DockLedge + c.DockSlotH);
            p.Boss(T, y, y + t, Loop.ChamferRect(-w / 2, l / 2, w / 2, -l / 2, 4));
            p.At = new[] { 0, 0, -c.KwsD / 2 };
            return p;
        }

        // Foot clamp: a strap over the KWS foot bar with a heel on the pod, one M5 into the pod's insert between them.
        // Origin: the clamp's bolt; +z toward the foot. Turned for the rear feet.
        static PartDef FootClamp(Cfg c)
        {
            var p = new PartDef { Name = "FOOT_CLAMP", Description = "Clamps a KWS foot bar to a laptop pod (one M5)",
                                  Material = "PETG", Color = "#f7b600", PrintNote = "Strap down; no supports", PrintFace = "+y", PrintStage = 1 };
            double h = c.FootBarH, w = 8;
            p.Boss(R, -w, w, Loop.Poly(new[] { new[] { -12.0, 0 }, new[] { -6.0, 0 }, new[] { -6.0, h - 0.5 }, new[] { 18.0, h - 0.5 },
                                                 new[] { 18.0, h + c.ClampStrapT }, new[] { -12.0, h + c.ClampStrapT } }));
            p.CutOut(T, -1, h + c.ClampStrapT + 1, Loop.Circle(0, 0, c.M5Clear / 2));
            double top = PodTop(c), zf = -(c.KwsLegD + 5), zr = -(c.KwsD - c.KwsLegD - 5);
            foreach (int sx in new[] { -1, 1 })
            {
                p.Instances.Add(new[] { sx * c.ClampX, top, zf, 0 });
                p.Instances.Add(new[] { sx * c.ClampX, top, zr, 1 });
            }
            return p;
        }

        // Laptop reference block, closed, standing on its long edge in the slot: 1 = XPS 15 on the right, -1 = Surface Book on the left.
        static PartDef LaptopBlock(Cfg c, int side)
        {
            bool xps = side > 0;
            double l = xps ? c.XpsL : c.SbL, h = xps ? c.XpsH : c.SbH, t = xps ? c.XpsT : c.SbT;
            var p = new PartDef { Name = xps ? "REF_XPS15_9500" : "REF_SURFACE_BOOK", Description = (xps ? "Dell XPS 15 9500" : "Surface Book") + " closed (reference only)",
                                  Printed = false, Material = "-", Color = "#9aa3ab" };
            double x0 = SlotX(c) + (c.LaptopSlotW - t) / 2;
            p.Boss(T, 0, h, Loop.ChamferRect(x0, l / 2, x0 + t, -l / 2, 2));
            p.Instances = new List<double[]> { new[] { 0, PodTop(c) - c.LaptopSlotD, -c.KwsD / 2, side > 0 ? 0.0 : 1.0 } };
            return p;
        }

        // Bottom shelf, 1U, in place of the KWS base plate: a window for the switch's ports, a vented floor to the rear rail
        // with ribs under it, and rear tabs. The switch is wider than the rail opening: its front tucks in just behind the front
        // rails, which stop it sliding out, and it overhangs the floor each side. It goes in from above, before the frame's top.
        static PartDef SwitchShelf(Cfg c)
        {
            double xy = c.SwShelfTop, fy = xy - c.SwShelfT, y0 = c.PanelGap / 2 + 0.6, fi = c.RailOpening / 2 - 0.6 - c.FlangeT, back = ShelfBack(c);
            double w = BayWindowW(c) / 2, top = c.UnitHeight - c.PanelGap / 2;
            // No flanges: the switch's front is where they would be. The window's edges cover 1 mm of the switch, top and bottom.
            var p = Panel(c, "SWITCH_SHELF_1U", 1, "Bottom shelf for the CS101-8, 1U: window for the ports, floor to the rear rail", -1);
            // On its face, 230 mm tall: the rear tabs and the stop behind the switch hang over nothing, so they need supports.
            p.PrintNote = "Standing on its front face, floor vertical, brim; supports under the rear tabs and the stop";
            p.PrintBrim = p.PrintSupport = p.PrintDiagonal = true; p.PrintStage = 3;
            p.CutOut(F, -c.PanelT - 1, 1, Loop.ChamferRect(-w, xy + 1, w, xy + c.SwH - 1, c.Chamfer));
            // floor, vents, ribs, rear cross bar
            p.Boss(T, fy, xy, Loop.Rect(-fi, -c.PanelT + 0.01, fi, back - c.ShelfRearT));
            p.CutOut(T, fy - 1, xy + 1, HexGrid(c, -fi + 8, -c.PanelT - 8, fi - 8, back + 12).ToArray());
            foreach (double x in new[] { -fi + 1.5, -45, 45, fi - 1.5 })
                p.Boss(T, y0, fy + 0.01, Loop.Rect(x - 1.5, -c.PanelT + 0.01, x + 1.5, back - c.ShelfRearT));
            p.Boss(F, back - c.ShelfRearT, back - c.ShelfRearT + 8, Loop.Rect(-fi, y0, fi, xy + c.ShelfLipH));
            // stop behind the switch, SwStopGap clear of it (rack z to the shelf's own z: minus PanelT)
            double zb = SwitchFrontZ(c) - c.PanelT - c.SwD - c.SwStopGap;
            p.Boss(T, xy - 0.01, xy + c.SwStopBackH, Loop.Rect(-c.SwStopW / 2, zb - 3, c.SwStopW / 2, zb));
            // rear tabs, with the U's rail holes
            double tw = c.PanelWidth / 2;
            foreach (int sx in new[] { -1, 1 })
            {
                p.Boss(F, back - c.ShelfRearT, back, Loop.ChamferRect(sx * (tw - c.ShelfRearTabW - 4), y0, sx * tw, top, c.Chamfer));
                p.CutOut(F, back - c.ShelfRearT - 1, back + 1, PanelHoleYs(c, 1).Select(y => Loop.Slot(sx * c.HoleSpacing / 2, y, c.RackHoleSlot, c.RackHoleD)).ToArray());
            }
            PanelName(c, p, c.SwLabel, (xy + c.SwH - 1 + top) / 2, c.SwLabelH);   // in the bar over the window
            p.At[1] = c.UBottom((int)c.SwitchBayU);
            return p;
        }
    }
}
