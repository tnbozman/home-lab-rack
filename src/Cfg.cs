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

        // ---- KWS Rack v2 frame: only used to size the base and the top cap, and to place parts in the assembly.
        // PLACEHOLDERS until measured from the KWS files: outer footprint, leg size, and the heights of the
        // frame below the first U and above the last one.
        public double FrameMember = 15;        // width of the frame legs and top/bottom rails (sets the cap lip and the foot seats)
        public double FrameWidth = 255;        // outer width of the frame
        public double FrameDepth = 225;        // outer depth of the frame
        public double FootSize = 20;           // footprint of one corner leg, plus clearance
        public double CornerNotch = 32;        // top cap corner cut-outs that clear the legs and their top joints

        // ---- Printer: Bambu P1S
        public double BedX = 256, BedY = 256, BedZ = 256;

        // ---- Devices (Sophos operating instructions)
        public double XgsW = 200, XgsD = 180, XgsH = 44;      // XGS 88w
        public double SwW = 240, SwD = 105, SwH = 27;         // CS101-8

        // ---- Switch base drawer
        public double BaseW = 250;             // the frame's feet overhang a little each side; 250 is the most the bed allows with margin
        public double BaseD = 225;             // matches FrameDepth
        public double BaseFloor = 3;
        public double BaseDeck = 5;            // top deck the frame stands on
        public double SwClr = 1;               // clearance round the switch, each side and above
        public double FootRecess = 2;          // depth of the foot seats in the deck
        public double BackWall = 3;
        public double CableSlotW = 140, CableSlotH = 18;   // in the back wall, for the switch's power and uplink leads
        public double StopH = 6;               // rib on the floor behind the switch
        public double VentW = 8, VentPitch = 16; // side wall vent slots

        // ---- Top cap
        public double CapW = 250;
        public double CapT = 4;
        public double LipH = 6, LipT = 2.4, LipClr = 0.5;      // locating lip that drops into the frame opening
        public double Fan120Hole = 116, Fan120Screw = 105, Fan120ScrewD = 4.5;
        public double AntennaHoleD = 6.6;      // RP-SMA bulkhead, 1/4-36 thread
        public double AntennaInset = 18;       // bulkhead centre from the lip, inside the frame opening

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
        // Bottom of the rails above the floor in the assembly: base, then FrameMember of bottom frame.
        public double RackBottom { get { return BaseH + FrameMember; } }
        public double UBottom(int uFromTop) { return RackBottom + (RackU - uFromTop) * UnitHeight; }
        public double RackTop { get { return RackBottom + RackU * UnitHeight; } }
    }
}
