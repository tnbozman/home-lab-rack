// Cfg.cs - every number the rack is built from, in mm. Any double field can be overridden on the
// command line as --Name value (or --Name=value), case-insensitive. Flags: --preview, --scad.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace RackBuilder
{
    public class Cfg
    {
        // ---- 10-inch rack (EIA-310 geometry scaled to 10", see the rack-standards notes in kellerlabs/homeracker)
        public double PanelWidth = 254;        // 10 in
        public double HoleSpacing = 236.525;   // rail hole centre to centre
        public double RailOpening = 222.25;    // clear width between the rails
        public double UnitHeight = 44.45;      // 1U
        public double PanelGap = 0.8;          // a panel is n x 1U minus this (1/32 in), so neighbours don't bind
        public double PanelT = 4;              // faceplate thickness
        public double RackHoleD = 5.5;         // M5 clearance: the rails take M5 screws in heat-set inserts
        public double RackHoleSlot = 2;        // holes are slotted sideways by this much for print/rail tolerance
        public double FlangeT = 3;             // stiffening flanges behind a panel, just inside the rail opening
        public double FlangeDepth = 14;        // how far the flanges reach back from the panel
        public double RackU = 6;               // rails height in U, in whole modules

        // ---- Design language: one chamfer size on every outside corner, one vent slot everywhere, on one grid.
        public double Chamfer = 1.5;
        public double VentSlotL = 14, VentSlotD = 5;      // straight length between the round ends, and width
        public double VentPitchX = 22, VentPitchY = 11;
        public double GrillePitch = 9;                     // fan grilles: parallel slots across the fan circle

        // ---- Frame: a skeleton that carries the load, and separate rails inside it that carry the gear.
        // Skeleton: stackable 3U side frames (a ladder: front post, rear post, two full-width stringers and a
        // diagonal) standing just outside the panels, tied by rear cross braces, plus a short end frame at the
        // bottom (holding the switch drawer) and at the top (holding the cap and fan). Splice plates on the
        // outside of the posts join each piece to the next.
        // Rails: one per side per module, inside the skeleton's front posts. Panels screw into the rails; the
        // rails screw into the skeleton from the inside. The two fastener systems never share a hole.
        public double ModuleU = 3;
        public double FrameDepth = 230;        // rail front face (z = 0) to the back of the frame
        public double SkelT = 14;              // side frame thickness in x (posts and stringers)
        public double SkelClr = 1;             // gap between a panel edge and the side frame
        public double FrontPostDepth = 40;     // front post, from the skeleton front (flush with the panel faces) back
        public double RearPostDepth = 24;
        public double StringerH = 12, LadderT = 6, DiagonalW = 10;   // LadderT = diagonal thickness in x, on the outer side
        public double RailBarDepth = 16;       // the rail bar that panels screw to, front to back
        public double RailWebT = 5;            // the rail's web along the inside of the front post
        public double RailClr = 0.2;           // rail to skeleton
        // Fastener rule: every screw pulls its insert or nut into a shoulder, never out of the hole it was set in.
        public double InsertHoleD = 6.4;       // M5 heat-set insert, 7 mm OD x 8 mm: pilot hole
        public double InsertPocket = 9;        // pocket depth (insert length + 1)
        public double M5Clear = 5.5;
        public double NutAF = 8, NutT = 4, NutClr = 0.4;   // M5 hex nut and its slot clearance
        public double BraceH = 15, BraceDepth = 15;  // rear cross braces, two per module
        public double BraceY = 32;             // brace centre above the module bottom (and below its top)
        public double BraceNutX = 12;          // nut slot in each brace end, from the end
        public double SpliceT = 4, SpliceH = 44, SpliceW = 16;   // splice plates across each joint
        public double SpliceY = 14.2875;       // splice screws, from each joint
        public double SpliceZ = 10;            // front splice centre, behind the skeleton front

        // ---- Printer: Bambu P1S
        public double BedX = 256, BedY = 256, BedZ = 256;

        // ---- Devices (Sophos operating instructions)
        public double XgsW = 200, XgsD = 180, XgsH = 44;      // XGS 88w
        // XGS 88w: front to the rack front, ports and antennas to the back, on its own 2U shelf (XGS_SHELF_2U) that
        // screws to the front and rear rails. Antennas: two RP-SMA dipoles on its back panel. Estimated sizes: check
        // yours. Pose 0 = straight out the back (default: hinged up they hit the top fan plate), 1 = hinged up.
        public double XgsAntennaX = 80;        // connector centre from the XGS centre line, each side
        public double XgsAntennaY = 22;        // connector centre above the XGS bottom
        public double XgsAntennaL = 190, XgsAntennaD = 10, XgsAntennaUp = 0;
        public double ShelfFloorY = 2, ShelfFloorT = 3, ShelfLipH = 8, ShelfLipT = 3, ShelfRearTabW = 22, ShelfRearT = 4;
        public double SwW = 240, SwD = 105, SwH = 27;         // CS101-8

        // ---- Switch drawer (in the bottom end frame) and top cap (in the top one): both hang between the side
        // frames on M5 screws through the end frame's top stringer into nuts in slots under a 12 mm deck.
        public double BaseFloor = 3;
        public double DeckT = 12;              // drawer deck and top cap thickness, same as the stringer
        public double DeckScrewDrop = 7.5;      // screw axis below the deck top
        public double DeckNutX = 8;            // nut slot in from the deck's side face
        public double DeckScrewZa = -70, DeckScrewZb = -150;
        public double SwClr = 1;               // clearance round the switch, each side and above
        public double StopH = 6;               // ribs on the floor behind the switch

        // ---- Top cap: fan under it in the top end frame
        public double Fan120Hole = 116, Fan120Screw = 105, Fan120ScrewD = 4.5;
        public double AntennaHoleD = 6.6;      // RP-SMA bulkhead, 1/4-36 thread
        public double AntennaInset = 22;       // bulkhead centre in from the cap's side and back edges

        // ---- 1U intake at the bottom: 0 = passive vents (quiet, the default); 1-4 = that many 40 mm fans
        public double Fan40Count = 0, Fan40Pitch = 48, Fan40Hole = 38, Fan40Screw = 32, Fan40ScrewD = 3.4;

        // ---- SDR sled: PlutoSky R1 (aluminium case; SMA end to the front, Ethernet and USB-C to the back).
        // Case sizes are estimates from the vendor's CAD: measure yours and pass --SdrW, --SdrH, --SdrL.
        public double SdrCount = 2;
        public double SdrW = 60, SdrH = 30, SdrL = 97;
        public double SdrGap = 20;             // between the two cases, for air
        public double SdrClr = 0.6;            // round each case in its pocket
        public double SdrWindowH = 14;         // window in the faceplate round the SMA row
        public double TrayT = 2.5;             // tray floor
        public double PocketWallH = 6, PocketWallT = 2;
        public double StrapSlotW = 3, StrapSlotL = 22;   // hook-and-loop strap slots beside each case
        // RTL-SDR Blog V3 dongle beside the PlutoSkys (aluminium case, SMA to the front, USB-A plug to the back on a
        // short extension). Body size is an estimate: measure yours and pass --RtlW, --RtlH, --RtlL. 0 = none.
        public double RtlCount = 1;
        public double RtlW = 25.5, RtlH = 13, RtlL = 70;
        public double RtlGap = 6;              // between the last PlutoSky's strap slot and the dongle's pocket
        public double RtlWindow = 11;          // square window in the faceplate round the SMA

        // ---- Pi blades: 2U frame with card guides, Pis on vertical sleds that slide in from the front,
        // Ethernet and USB to the front (the hot-swap idea from the MyElectronics rack and mthorley's 2U rack).
        // PiCluster = 1 (KWS mode): use the KWS snap-in 8-bay Pi cluster from kws/layout.csv instead of these blades.
        // Its layout rows put it at U4-U5; move them (y) too if you change PiU.
        public double PiCluster = 1;
        public double PiCount = 4;
        public double PiPitch = 30;            // sled spacing; Pi 5 + active cooler + USB stack needs about 28
        public double SledT = 2.5;             // sled plate
        public double SledL = 92;              // sled length front to back
        public double GuideDepth = 95;         // card guides behind the faceplate
        public double GuideT = 3, GuideSlotDepth = 1.5, GuideClr = 0.4;
        public double PiStandoffH = 5, PiStandoffD = 6, PiScrewD = 2.2;   // M2.5 self-tapping
        public double PiFrontInset = 3;        // board's port edge behind the sled front
        public double GripW = 8;               // grip flange on the sled front

        // ---- Rack layout: U positions, counted from the top (U1)
        public double XgsU = 1;                // 2U: U1-U2
        public double SdrU = 3;
        public double PiU = 4;                 // 2U: U4-U5
        public double BlankU = 0;              // spare U for a solid blank; 0 = none (U7 is the PDU on KWS)
        public double FanU = 0;                // 1U intake panel; 0 = none (on KWS the switch bay takes in air)
        public double SwitchBayU = 6;          // KWS: the CS101-8 on SWITCH_SHELF_1U, the bottom U

        public bool Preview, Scad;

        // ---- Frame. 0 (default): the KWS Rack v2 frame and accessories, placed from your own files by
        // kws/layout.csv (--KwsDir, --KwsLayout). 1: RackBuilder's own printed frame (see Parts.cs).
        public double OwnFrame = 0;
        public double RailBottom = 34.6;        // KWS: bottom of the lowest U above the floor (the base legs)
        // KWS Rack v2, measured from its 9U assembly STEP. The stand-in frame (drawn when no KWS files are placed)
        // uses the same sizes: four legs that are the rails, M5 inserts in their front faces.
        // Honeycomb side plates: drop-in replacements for KWS's 3U side plates (199 x 131 x 3, slid down the slot in the
        // legs' side faces, held by KWS side clips). SideHoneyX is the plate's inner face from the rack centre.
        public double SideHoney = 1, SidePlateD = 199, SidePlateH = 131, SidePlateT = 3, SideHoneyX = 136.45;
        public double HexAF = 14, HexWeb = 2.5, HexBorder = 10, HexBorderV = 7;   // hex across flats, web, solid edges
        // XGS leads: from its back down beside the gear, then forward over the switch to its front ports. ClipUs: the U of each
        // CABLE_CLIP on the left rear rail (middle hole), comma-separated.
        public string ClipUs = "3";
        // Laptops: 2 = LAPTOP DOCK under the rack (default): two side walls with ledges make two flat slots, laptops
        // closed, long side front to back (ends stick out ~42 mm front and back), and two beams on top carry the KWS feet.
        // 1 = upright pods beside the rack instead. FOOT_CLAMPs bolt the feet down either way.
        public double DockSlotH = 27, DockLedge = 4, DockLedgeW = 8, DockWallT = 14, DockBeamT = 12, DockBeamW = 50, DockClr = 2;
        public double Laptops = 2, PodT = 24, PodInnerX = 98, LaptopGap = 8, LaptopSlotW = 26, LaptopSlotD = 18;
        public double LipH = 16, LipT = 4, KwsFootDrop = 34, FootBarH = 12, ClampX = 110;
        public double XpsL = 344.7, XpsH = 230.1, XpsT = 18, SbL = 312, SbH = 232, SbT = 23;   // Dell XPS 15 9500, Surface Book 13.5" (check)
        public double KwsW = 288;              // KWS frame outside width
        public double KwsLegW = 32.9, KwsLegD = 34;  // leg section: x from the 10-inch opening outward, z
        public double KwsRailT = 8, KwsRailW = 16;   // the legs are L-shaped: the rail with the screw holes is this thick, and this wide from the opening
        public double KwsD = 260;               // front of the front legs to the back of the rear legs
        public double KwsRing = 34;             // how far the legs' end connectors run past the rack units
        public double KwsTopGap = 4.5;          // top plate's underside above the highest U
        public double KwsHandleUp = 62.4;       // top of the handles above the highest U
        public double FanShroudH = 25, Fan120T = 25;   // stand-in only: shroud above the plate's underside (estimate), fan thickness
        // SWITCH_SHELF_1U replaces the KWS base plate: floor top above the lowest U's bottom, ribs under it, a stop behind the switch.
        public double SwShelfTop = 9, SwShelfT = 3, SwGap = 2;   // SwGap: switch front behind the front rails' inner face
        public double SwStopGap = 1, SwStopBackH = 8, SwStopW = 160;
        public string KwsDrop = "Bottom - Heavy Duty Shelf";   // bodies to delete from imported KWS files, by start of name: base plate and stoppers
        public string KwsDir = "kws/files";     // your downloaded KWS STLs; never committed
        public string KwsLayout = "kws/layout.csv";
        public string Only = "";                // SOLIDWORKS: build just these parts (comma-separated names), no assembly

        static readonly Dictionary<string, string> Alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            { { "u", "RackU" }, { "depth", "FrameDepth" } };

        static IEnumerable<FieldInfo> Doubles() { return typeof(Cfg).GetFields().Where(f => f.FieldType == typeof(double)); }

        // Returns the output folder (first argument that is not an option) or null.
        public string Parse(string[] args)
        {
            string dir = null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (!a.StartsWith("--")) { dir = a; continue; }
                if (a.Equals("--preview", StringComparison.OrdinalIgnoreCase)) { Preview = true; continue; }
                if (a.Equals("--scad", StringComparison.OrdinalIgnoreCase)) { Scad = true; continue; }
                string name = a.Substring(2), val;
                int eq = name.IndexOf('=');
                if (eq >= 0) { val = name.Substring(eq + 1); name = name.Substring(0, eq); }
                else if (i + 1 < args.Length) val = args[++i];
                else throw new ArgumentException("No value given for " + a);
                string mapped;
                if (Alias.TryGetValue(name, out mapped)) name = mapped;
                var f = typeof(Cfg).GetField(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (f != null && f.FieldType == typeof(string)) { f.SetValue(this, val); continue; }
                if (f == null || f.FieldType != typeof(double))
                    throw new ArgumentException("Unknown option " + a + ". Options: --preview, --scad, " +
                        string.Join(", ", Doubles().Select(x => "--" + x.Name)));
                f.SetValue(this, double.Parse(val, CultureInfo.InvariantCulture));
            }
            return dir;
        }

        public void Print()
        {
            Console.WriteLine("Parameters (mm): " + string.Join("  ", Doubles()
                .Select(f => f.Name + "=" + ((double)f.GetValue(this)).ToString("0.###", CultureInfo.InvariantCulture))));
        }

        // ---- Derived
        public double PanelHeight(int u) { return u * UnitHeight - PanelGap; }
        public double EndH { get { return BaseFloor + SwH + SwClr + DeckT; } }   // end frames, drawer and fan space
        public double BaseH { get { return EndH; } }
        public double ModuleH { get { return ModuleU * UnitHeight; } }
        public double SkelX0 { get { return PanelWidth / 2 + SkelClr; } }   // inner face of a side frame
        public double SkelX1 { get { return SkelX0 + SkelT; } }             // outer face
        public double SkelFront { get { return PanelT; } }                  // flush with the panel faces
        public double FrontPostBack { get { return SkelFront - FrontPostDepth; } }
        public double RearPostFront { get { return -FrameDepth + RearPostDepth; } }
        public double RearZc { get { return -FrameDepth + RearPostDepth / 2; } }
        public double RailX1 { get { return SkelX0 - RailClr; } }           // outer face of a rail
        public double RailScrewZ { get { return (-RailBarDepth + FrontPostBack) / 2; } }
        public double SpliceZf { get { return SkelFront - SpliceZ; } }
        public double BaseW { get { return PanelWidth; } }
        public double BaseD { get { return FrameDepth + PanelT; } }
        // Bottom of the rails above the floor in the assembly: the modules stand on the bottom end frame.
        public double RackBottom { get { return OwnFrame > 0 ? EndH : RailBottom; } }
        public double UBottom(int uFromTop) { return RackBottom + (RackU - uFromTop) * UnitHeight; }
        public double RackTop { get { return RackBottom + RackU * UnitHeight; } }
    }
}
