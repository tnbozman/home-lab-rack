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

            // Every printed part fits the bed on the face it prints on (PrintFace), with its brim: straight, or at 45 degrees
            // if it may lie diagonally. Its height is under the printer's limit.
            foreach (var p in parts.Where(p => p.Printed))
            {
                if (p.PrintFace == null || p.PrintFace.Length != 2 || "+-".IndexOf(p.PrintFace[0]) < 0 || "xyz".IndexOf(p.PrintFace[1]) < 0)
                { bad.Add(p.Name + " has no PrintFace: say which face goes on the bed (-x +x -y +y -z +z)."); continue; }
                var s = p.Size();
                int a = "xyz".IndexOf(p.PrintFace[1]);
                double brim = p.PrintBrim ? 2 * c.BrimW : 0, h = s[a];
                var f = Enumerable.Range(0, 3).Where(k => k != a).Select(k => s[k] + brim).OrderBy(v => v).ToArray();
                bool flat = f[0] <= Math.Min(c.BedX, c.BedY) - 1 && f[1] <= Math.Max(c.BedX, c.BedY) - 1;
                bool diag = p.PrintDiagonal && (f[0] + f[1]) / Math.Sqrt(2) <= Math.Min(c.BedX, c.BedY) - 1;
                need((flat || diag) && h <= c.PrintH, string.Format(
                    "{0} on its {1} face is {2:F0} x {3:F0} mm on the bed{4} and {5:F0} mm tall: the bed is {6:F0} x {7:F0} mm and {8:F0} mm tall.",
                    p.Name, p.PrintFace, f[1], f[0], brim > 0 ? " with its brim" : "", h, c.BedX, c.BedY, c.PrintH));
            }

            // An operation with no loops is a mistake in Parts.cs: OpenSCAD ignores it, SOLIDWORKS discards the empty sketch.
            foreach (var p in parts)
                for (int i = 0; i < p.Ops.Count; i++)
                    need(p.Ops[i].Loops.Count + p.Ops[i].Labels.Count > 0, p.Name + " op " + (i + 1) + " has nothing to " + (p.Ops[i].Cut ? "cut" : "extrude") + ".");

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
            take(c.XgsU, 2, "XGS 88w"); take(c.SdrU, 1, "SDR sled"); take(c.PiU, 2, c.OwnFrame < 1 && c.PiCluster >= 1 ? "Pi cluster" : "Pi blades"); if (c.BlankU >= 1) take(c.BlankU, 1, "blank");
            if (c.FanU >= 1) take(c.FanU, 1, "intake panel");
            if (c.OwnFrame < 1 && c.SwitchBayU >= 1) take(c.SwitchBayU, 1, "switch shelf");
            need(c.XgsW <= c.RailOpening - 2 * c.FlangeT - 2, string.Format(
                "XGS 88w ({0:F0} mm) doesn't fit between the panel flanges ({1:F1} mm).", c.XgsW, c.RailOpening - 2 * c.FlangeT));
            need(c.XgsH <= 2 * c.UnitHeight - 2, "XGS 88w is taller than 2U.");

            // Labels: clear of every hole, window and nut in their panel, and of each other.
            foreach (var p in parts.Where(q => q.Ops.Any(o => o.Labels.Count > 0)))
            {
                var text = p.Ops.SelectMany(q => q.Labels).ToList();
                var holes = p.Ops.Where(q => q.Cut && q.Plane == SketchPlane.Front && q.To > 0).SelectMany(q => q.Loops).ToList();   // not the recesses in the back
                var other = p.Ops.Where(q => q.Cut && q.Plane != SketchPlane.Front).Select(q => q.Box()).Where(b => b[5] > 0).ToList();   // through the face, such as a keystone
                var box = p.Box();
                foreach (var l in text)
                {
                    double u0 = l.U - 0.3, u1 = l.U + l.W + 0.3, v0 = l.V - 0.3, v1 = l.V + l.H + 0.3;
                    need(v0 >= box[1] + 1 && v1 <= box[4] - 1 && u0 >= box[0] + 1 && u1 <= box[3] - 1, "The label " + l.S + " runs off " + p.Name + ".");
                    need(!holes.Any(q => q.IsCircle
                            ? Math.Pow(q.C[0] - Math.Max(u0, Math.Min(u1, q.C[0])), 2) + Math.Pow(q.C[1] - Math.Max(v0, Math.Min(v1, q.C[1])), 2) < Math.Pow(q.R == c.SmaD / 2 ? c.SmaBodyR : q.R, 2)
                            : q.MinU < u1 && q.MaxU > u0 && q.MinV < v1 && q.MaxV > v0), "The label " + l.S + " runs into a hole in " + p.Name + ". Cut --LabelH or --TitleH, or shorten it.");
                    need(!text.Any(q => q != l && q.U < u1 && q.U + q.W > u0 && q.V < v1 && q.V + q.H > v0), "The label " + l.S + " runs into another one on " + p.Name + ".");
                }
            }

            // SDR sled.
            if (c.SdrCount >= 1)
            {
                double edge = c.RtlCount >= 1 ? Parts.RtlX(c) + Parts.PocketHalf(c, c.RtlW) : Parts.SdrXs(c).Max() + Parts.PocketHalf(c, c.SdrW);
                double room = c.RailOpening / 2 - 0.6 - c.FlangeT;
                need(Parts.SdrXs(c).Min() - Parts.PocketHalf(c, c.SdrW) >= -room, "The PlutoSky pockets run past the left tray wall. Cut --SdrGap or --RtlGap.");
                need(c.RtlCount < 1 || Parts.RtlBack(c) > 0 || c.RtlWindow <= c.RtlH + 2, "RtlWindow is much taller than the RTL-SDR case.");
                need(edge <= room, string.Format("{0:F0} SDRs reach {1:F1} mm from the centre, past the tray walls at {2:F1} mm. Cut --SdrGap or --SdrCount.", c.SdrCount, edge, room));
                need(c.PanelGap / 2 + 1.5 + c.TrayT + c.SdrH <= c.PanelHeight(1) + c.PanelGap / 2 - 0.5,
                     string.Format("A {0:F0} mm tall SDR on the tray is taller than 1U.", c.SdrH));
                need(c.SdrWindowH <= c.SdrH - 2, "SdrWindowH is taller than the SDR case.");
                // SMA bulkheads: clear of the tray walls and floor, each other, the windows and the panel edge.
                var sma = Parts.SmaCentres(c);
                double sr = c.SmaRecessD / 2, trayTop = c.PanelGap / 2 + 1.5 + c.TrayT;
                need(sma.All(q => Math.Abs(q[0]) + sr <= room + 0.01), "An SMA bulkhead runs into the tray's side wall. Cut --SmaStagger or --SdrGap.");
                need(sma.All(q => q[1] - sr >= trayTop && q[1] + sr <= c.UnitHeight - c.PanelGap / 2 - 0.99), "The SMA bulkheads are too close to the tray floor or the panel's top edge.");
                need(sma.Count == 0 || (c.SmaD + 2 <= c.SmaRecessD && c.SmaSkin >= 1.5 && c.SmaSkin < c.PanelT), "SMA recess: it must be 2 mm wider than the hole and leave 1.5 mm of panel.");
                for (int i = 0; i < sma.Count; i++)
                    for (int j = 0; j < i; j++)
                        need(Math.Sqrt(Math.Pow(sma[i][0] - sma[j][0], 2) + Math.Pow(sma[i][1] - sma[j][1], 2)) >= c.SmaRecessD + 0.99, "Two SMA bulkheads are less than 1 mm apart.");
                foreach (var q in sma)
                {
                    foreach (double x in Parts.SdrXs(c))
                        need(Math.Abs(q[0] - x) >= c.SdrW / 2 - c.SdrWindowSide + sr + 1.5, "An SMA bulkhead runs into a PlutoSky window.");
                    need(c.RtlCount < 1 || Parts.RtlBack(c) > 0 || Math.Abs(q[0] - Parts.RtlX(c)) >= c.RtlWindow / 2 + sr + 1.5, "An SMA bulkhead runs into the RTL-SDR window.");
                }
                need(Parts.SmaN(c) <= 6, "Only six SMA holes fit beside each PlutoSky. Cut --SmaPerSdr or --ExtPerSdr.");
                // Behind the panel each bulkhead's body and cable run beside the cases.
                foreach (var q in sma)
                    foreach (double x in Parts.SdrXs(c))
                        need(Math.Abs(q[0] - x) >= c.SdrW / 2 + c.SmaBodyR - 0.01, "An SMA bulkhead's body runs into a PlutoSky.");
                need(c.SdrWindowSide >= 7, "SdrWindowSide leaves the PlutoSky's corner screws in the window: nothing would stop the case sliding forward.");
                need(c.SdrPortsFront >= 1 || c.SdrWindowSide <= c.SdrW / 2 - 16.5 - 5.5, "SdrWindowSide leaves no room for the antenna nuts.");
                if (c.SdrPortsFront >= 1 && c.RtlCount >= 1)
                    foreach (var q in sma.Skip((int)c.SdrCount * Parts.SmaN(c)))
                        need(q[1] - 4.7 >= trayTop + c.RtlH + 2, "The RTL-SDR's bulkheads are too low: they run into the dongle.");
                need(c.SdrPortsFront >= 1 || c.SmaPerRtl < 1 || c.RtlSetback >= 45, "RtlSetback leaves no room for the RTL-SDR's jumpers.");
                need(c.OwnFrame >= 1 || Parts.RtlBack(c) + c.RtlL + 50 <= c.KwsD - c.KwsRailT, "The RTL-SDR sits too far back: no room for its USB lead. Cut --RtlSetback.");
                need(c.SdrStrapZ + c.StrapSlotL / 2 <= c.SdrL + 1 && c.SdrStrapZ - c.StrapSlotL / 2 >= c.SmaBodyL - c.SdrHeadT, "SdrStrapZ puts the strap slots past the end of the pocket walls.");
            }

            // Keystone snap-in: the ports fit the plain plate between KWS's clips.
            need(Parts.KeyTunnelH(c) <= Parts.KeyPlateHi - Parts.KeyPlateLo - 2, "The keystone ports run into the snap-in's clips. Cut --KeyWeb or --KeyClr.");
            need(c.KeyW + c.KeyClr + 2 * c.KeyWall <= 18, "The keystone ports are too wide for the snap-in.");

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

            if (c.OwnFrame < 1)
            {
                // Stand-in KWS frame: gear behind the front panel must fit in front of the rear legs.
                double span = c.KwsD - c.KwsLegD;
                need(span >= c.XgsD + c.PanelT, string.Format(
                    "The KWS rear legs are {0:F0} mm behind the rail front; the XGS 88w needs {1:F0}. Check --KwsD.", span, c.XgsD + c.PanelT));
                need(c.XgsAntennaX + c.XgsAntennaD / 2 + 3 <= c.XgsW / 2 - 4 && c.XgsAntennaY - c.XgsAntennaD / 2 >= 4, "The XGS antennas don't fit through the window in its shelf.");
                need(c.XgsPortsFront < 1 || c.XgsNotchTop - (c.ShelfFloorY + c.ShelfFloorT + c.XgsH) >= (Parts.HasPsu(c) ? 6 : 1), "Under 6 mm over the XGS for its 12 V lead. Raise --XgsNotchTop.");
                if (Parts.HasPsu(c))
                {
                    need(c.PsuD <= Parts.PsuZ1(c) - Parts.PsuZ0(c), string.Format("The XGS's power supply is {0:F0} mm deep; there is {1:F0} mm behind the XGS.", c.PsuD, Parts.PsuZ1(c) - Parts.PsuZ0(c)));
                    need(c.PsuW + 30 <= Parts.PsuRoomW(c), string.Format("The XGS's power supply and its mains plug need {0:F0} mm; there is {1:F0} mm between the shelf's lips.", c.PsuW + 30, Parts.PsuRoomW(c)));
                    need(c.ShelfFloorY + c.ShelfFloorT + c.PsuH + 5 <= 2 * c.UnitHeight, "The XGS's power supply is too tall for the XGS's 2U.");
                }
                need(c.KwsLegW + c.RailOpening / 2 - c.HoleSpacing / 2 >= 24.5, "LEAD_CLIP sticks out past the KWS leg.");
                if (c.Laptops >= 2)
                {
                    // Laptop dock: each screw grips its 8 mm insert without running into the bottom of the hole or out of the beam.
                    const double insert = 8;
                    double shoulder = c.DockBeamT - c.InsertPocket, strap = c.FootBarH + c.ClampStrapT;
                    need(shoulder >= 2.9, "Under 3 mm of shoulder over the clamps' inserts in DOCK_BEAM. Raise --DockBeamT.");
                    need(c.ClampScrew >= strap + shoulder + insert - 1 && c.ClampScrew <= strap + c.DockBeamT + 0.01, "The foot clamps' screws are too short for their inserts, or stick out under the beam. Check --ClampScrew.");
                    double into = c.DockBeamScrew - (c.DockBeamT - c.DockBoreH);
                    need(into >= insert - 1 && into <= c.DockInsertDepth - 0.3, "The beams' screws are too short for the inserts in the walls, or hit the bottom of the hole. Check --DockBeamScrew.");
                    need(c.DockBoreH >= 5.2 && c.DockBoreD >= 9.5 && c.DockWallT - c.DockBoreD >= 3.9, "The recess in DOCK_BEAM must take an M5 socket head (8.5 x 5) and leave 2 mm of beam outside it.");
                    need(c.DockBeamT - c.DockBoreH >= 5, "Under 5 mm of beam below the screw head. Raise --DockBeamT.");
                    need(c.DockWallT - c.InsertHoleD >= 6, "Under 3 mm of wall beside the inserts in DOCK_SIDE. Raise --DockWallT.");
                    // The laptops run closed: room above each, and air under the bottom floor for the XPS's intake.
                    double hang = c.DockPlateT - c.DockLedge;
                    need(hang >= 0 && c.DockFoot - hang >= 5, "Under 5 mm of air under the dock's bottom floor. Raise --DockFoot or lower --DockPlateT.");
                    need(c.DockSlotH - hang - c.XpsT >= 3, "Under 3 mm above the XPS in the bottom dock slot (the floor above hangs into it). Raise --DockSlotH.");
                    need(c.DockSlotH - c.SbT >= 3, "Under 3 mm above the Surface Book in the top dock slot. Raise --DockSlotH.");
                }
                // The CS101-8 on SWITCH_SHELF_1U, behind the front legs: it must fit between the side connectors,
                // leave panel above its window, and its ports must show through that window.
                need(c.SwW / 2 + 1 <= Parts.KwsHalfW(c) - 15.1, "The CS101-8 doesn't fit between the KWS side connectors.");
                need(c.SwShelfTop + c.SwH - 1 + 5 <= c.UnitHeight - c.PanelGap / 2, "Under 5 mm of panel above the switch's window. Lower --SwShelfTop.");
                need(c.SwGap >= 1 && c.SwStopGap >= 0.5, "The switch needs clearance: --SwGap at least 1, --SwStopGap at least 0.5.");
                need(c.SwW / 2 + 2 <= c.RailOpening / 2 + c.KwsRailW, "The CS101-8 doesn't fit between the front legs behind the rails.");
                need(c.SwShelfTop - c.SwShelfT >= 4, "Under 3 mm of rib below the switch shelf's floor. Raise --SwShelfTop.");
                need(c.SwitchBayU == c.RackU || c.SwitchBayU < 1, "The switch shelf has to be the bottom U: it replaces the KWS base.");
                need(Parts.BayWindowW(c) >= 160, "The switch bay window is too narrow for the ports.");
                need(c.HoleSpacing / 2 - 3.2 >= c.RailOpening / 2 + 2 && c.HoleSpacing / 2 + 3.2 <= Parts.KwsHalfW(c) - 2, "The insert holes don't fit in the KWS legs. Check --KwsLegW.");
            }
            if (c.OwnFrame >= 1)
            {
                // Frame: skeleton.
                need(Math.Abs(c.RackU / c.ModuleU - Math.Round(c.RackU / c.ModuleU)) < 1e-9, string.Format(
                    "RackU {0:F0} isn't a whole number of {1:F0}U modules.", c.RackU, c.ModuleU));
                double rr = c.InsertHoleD / 2, nutH = c.NutT + c.NutClr, nutR = c.NutAF / Math.Sqrt(3) + 0.5;
                need(c.SkelT - c.InsertPocket >= 4, "Under 4 mm of shoulder beside the skeleton inserts. Raise --SkelT.");
                need(c.SkelClr >= 0.5, "SkelClr under 0.5 mm: panels will bind on the side frames.");
                need(c.SpliceZ - c.SpliceW / 2 >= 1 && c.SpliceZf + c.SpliceW / 2 <= c.SkelFront,
                     "The front splice plate overhangs the front of the post.");
                need(Math.Abs(c.SpliceZf - c.RailScrewZ) >= 2 * rr + 2, "A front splice insert runs into a rail-screw insert.");
                need(c.RearPostDepth >= c.SpliceW && c.RearPostDepth >= c.BraceDepth, "RearPostDepth is narrower than the splice or the brace.");
                need(c.BraceY - c.BraceH / 2 >= c.SpliceY + rr + 1 && c.BraceY + c.BraceH / 2 <= c.ModuleH / 2,
                     "The brace must sit between the splice insert and the middle of the module.");
                need(2 * c.SpliceY + 2 * rr + 1 <= c.EndH, "The end frame is too short for splice inserts at both ends.");
                need(c.StringerH >= c.DeckT, "The end frame's top stringer is thinner than the deck it holds.");
                need(c.LadderT >= 3 && c.LadderT <= c.SkelT, "LadderT must be 3 mm up to SkelT.");
                need(c.FrameDepth >= c.XgsD + c.PanelT + 30, string.Format(
                    "FrameDepth {0:F0} leaves under 30 mm behind the XGS for its power lead.", c.FrameDepth));
                foreach (double z in Parts.DeckScrewZs(c))
                    need(z <= c.FrontPostBack - 10 && z >= c.RearPostFront + 10, "A deck screw misses the end frame's top stringer.");

                // Frame: rails.
                double hx = c.HoleSpacing / 2;
                need(hx - rr - c.RailOpening / 2 >= 2 && c.RailX1 - hx - rr >= 2, "The rail inserts leave under 2 mm of wall in the rail bar.");
                need(c.RailBarDepth - c.InsertPocket >= 4, "Under 4 mm of shoulder in front of the rail inserts.");
                need(c.RailX1 - c.RailWebT >= hx + rr + 1, "The rail web runs into the rail inserts.");
                need(c.FrontPostBack <= -c.RailBarDepth - 2 * rr - 4, "The front post is too shallow for the rail web screws.");
                need(c.RailBarDepth <= c.FrontPostDepth - c.PanelT, "The rail bar is deeper than the front post.");

                // Drawer and cap decks.
                need(c.DeckScrewDrop - nutR >= 2, "The deck nut slots leave under 2 mm of deck above them.");
                need(c.DeckScrewDrop + c.M5Clear / 2 <= c.DeckT - 1, "The deck screw runs out of the bottom of the deck.");
                double wall = (c.BaseW - c.SwW - 2 * c.SwClr) / 2;
                need(wall >= 2.4, string.Format("Drawer side walls are {0:F1} mm; need 2.4 mm. Cut --SwClr.", wall));
                need(c.DeckNutX - nutH / 2 >= 3, "Under 3 mm of deck outside the deck nut slots.");
                need(c.BaseD >= c.SwD + c.SwClr + 4 + 20, "Drawer is too shallow for the switch, its stops and room for leads.");

                // Top cap and fan.
                var fc = Parts.FanCentre(c);
                double fr = Math.Max(c.Fan120Hole / 2, c.Fan120Screw / 2 * Math.Sqrt(2) + c.Fan120ScrewD / 2);
                need(60 + 1 <= c.BaseW / 2 - c.DeckNutX - nutH && fc[1] + 60 + 1 <= c.FrontPostBack && fc[1] - 60 - 1 >= c.RearPostFront,
                     "The 120 mm fan doesn't fit between the posts under the cap.");
                need(25 + 2 <= c.EndH - c.DeckT, "The top end frame is too short for a 25 mm thick fan under the cap.");
                foreach (var a2 in Parts.AntennaCentres(c))
                {
                    need(Dist(a2, fc) >= fr + c.AntennaHoleD / 2 + 8, "An antenna bulkhead is too close to the fan.");
                    foreach (double z in Parts.DeckScrewZs(c))
                        need(Dist(a2, new[] { Math.Sign(a2[0]) * (c.BaseW / 2 - c.DeckNutX), z }) >= 12, "An antenna bulkhead is too close to a deck nut.");
                    need(a2[1] - 10 >= -c.FrameDepth, "An antenna bulkhead is too close to the back edge.");
                }
            }
            return bad;
        }
    }
}
