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
        public double RackHoleD = 5.5;         // M5 clearance: KWS rails take M5 screws in heat-set inserts
        public double RackHoleSlot = 2;        // holes are slotted sideways by this much for print/rail tolerance
        public double FlangeT = 3;             // stiffening flanges behind a panel, just inside the rail opening
        public double FlangeDepth = 14;        // how far the flanges reach back from the panel
        public double RackU = 9;               // rails height in U: KWS comes in 3U steps (6U base + 3U extension)

        // ---- Design language: one chamfer size on every outside corner, one vent slot everywhere, on one grid.
        public double Chamfer = 1.5;
        public double VentSlotL = 14, VentSlotD = 5;      // straight length between the round ends, and width
        public double VentPitchX = 22, VentPitchY = 11;
        public double GrillePitch = 9;                     // fan grilles: parallel slots across the fan circle

        // ---- Frame: stackable 3U modules. Each module is a left and a right side frame (a ladder: front post
        // with the rail holes, rear post, two stringers and a diagonal), tied by two rear cross braces.
        // Modules join with splice plates on the outside of the posts. The switch base is the bottom of
        // the stack and the top cap the top; both bolt into inserts in the post ends.
        public double ModuleU = 3;
        public double FrameDepth = 230;        // front of the rails to the back of the frame
        public double PostDepth = 16;          // front posts, front to back
        public double RearPostDepth = 24;      // rear posts: room for the splice insert and the end bolt side by side
        public double StringerH = 12, LadderT = 6, DiagonalW = 10;   // ladder members; LadderT = their thickness in x
        // Fastener rule: every screw pulls its insert or nut into a shoulder, never out of the hole it was set in.
        // Rail and splice inserts are set from the inside face, behind a clearance hole; the braces and the rear
        // posts use captive hex nuts in slots instead.
        public double InsertHoleD = 6.4;       // M5 heat-set insert, 7 mm OD x 8 mm: pilot hole
        public double InsertPocket = 9;        // pocket depth from the inside face (insert length + 1)
        public double M5Clear = 5.5;
        public double NutAF = 8, NutT = 4, NutClr = 0.4;   // M5 hex nut and its slot clearance
        public double EndNutY = 22;            // rear-post nut slot, from each post end (base and cap bolts)
        public double PegD = 5, PegH = 2.2;    // locating pegs on the base and cap, into the front post ends (shallow: rail holes above)
        public double BraceH = 15, BraceDepth = 15;  // rear cross braces, two per module
        public double BraceY = 32;             // brace centre above the module bottom (and below its top)
        public double BraceNutX = 12;          // nut slot in each brace end, from the end
        public double SpliceT = 4, SpliceH = 44;     // splice plates across each module joint
        public double SpliceY = 14.2875;       // splice screws, from each post end: midway between the 6.35 and 22.225 rail holes

        // ---- Printer: Bambu P1S
        public double BedX = 256, BedY = 256, BedZ = 256;

        // ---- Devices (Sophos operating instructions)
        public double XgsW = 200, XgsD = 180, XgsH = 44;      // XGS 88w
        public double SwW = 240, SwD = 105, SwH = 27;         // CS101-8

        // ---- Switch base drawer: the bottom of the stack
        public double BaseFloor = 3;
        public double BaseDeck = 10;           // thick enough for counterbored M5 bolts up into the posts
        public double CounterboreD = 9, CounterboreDepth = 5.5;
        public double SwClr = 1;               // clearance round the switch, each side and above
        public double StopH = 6;               // ribs on the floor behind the switch

        // ---- Top cap: the top of the stack
        public double CapT = 5;
        public double Fan120Hole = 116, Fan120Screw = 105, Fan120ScrewD = 4.5;
        public double AntennaHoleD = 6.6;      // RP-SMA bulkhead, 1/4-36 thread
        public double AntennaInset = 22;       // bulkhead centre in from the inner faces of the side frames and the back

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
        public double SdrU = 4;
        public double PiU = 5;                 // 2U: U5-U6
        public double BlankU = 7;              // spare U, solid blank so air can't short-circuit
        public double FanU = 9;                // the intake panel (U8 is the PDU)

        public bool Preview, Scad;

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
        public double BaseH { get { return BaseFloor + SwH + SwClr + BaseDeck; } }
        public double ModuleH { get { return ModuleU * UnitHeight; } }
        public double PostX0 { get { return RailOpening / 2; } }          // inner face of a side frame
        public double PostX1 { get { return PanelWidth / 2; } }           // outer face: frame is as wide as a panel
        public double PostXc { get { return (PostX0 + PostX1) / 2; } }
        public double BaseW { get { return PanelWidth; } }
        public double BaseD { get { return FrameDepth; } }
        // Bottom of the rails above the floor in the assembly: the modules stand straight on the base.
        public double RackBottom { get { return BaseH; } }
        public double UBottom(int uFromTop) { return RackBottom + (RackU - uFromTop) * UnitHeight; }
        public double RackTop { get { return RackBottom + RackU * UnitHeight; } }
    }
}
