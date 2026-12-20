# Sophos rack: RackBuilder

A model of a 10-inch, 6U homelab rack built on the [KWS Rack v2](https://makerworld.com/en/collections/17479078-kws-rack-system) frame, holding a Sophos XGS 88w, a CS101-8 switch, two PlutoSky R1 SDRs, an RTL-SDR Blog V3 and a row of hot-swap Raspberry Pis. RackBuilder generates the custom parts in SOLIDWORKS from C#, and puts them in one assembly with the KWS frame, the KWS accessories and blocks of every device, so you can check that everything fits before printing. It works the same way as [pine-tree](https://github.com/tnbozman/pine-tree): C# owns the geometry and the checks, and SOLIDWORKS draws the parts.

![Our parts and device blocks in the 6U KWS Rack v2 frame](docs/assembly.png)

**Building it?** [docs/BUILD.md](docs/BUILD.md) has the shopping list, the print order and the step-by-step build.

## The KWS frame and accessories

KWS is under the MakerWorld Exclusive License, so its files are never committed here. Download the KWS Rack v2 zip from MakerWorld and unzip it into `kws/files/`, which git ignores. [`kws/layout.csv`](kws/layout.csv) says where each file goes, by position and rotation, one line per placement. By default it makes the 6U frame from KWS's own 9U assembly (`STEP files - for remixes/full-rack-assembled-9u.step`), the only assembled frame in the zip: it keeps the 6U legs and base, leaves out the 3U extension, and sets the top connectors and handles on the 6U legs. Print the KWS 6U rack without extensions.

- SOLIDWORKS imports the STEP into `out/library/` and adds it to `SophosRack.SLDASM`. Run Evaluate > Interference Detection there.
- The OpenSCAD preview needs an STL beside the STEP. `uv run tools/make_stl.py <file.step>` writes one, plus one STL per solid for the clash check.
- `tools/clash.py` reports every overlap between our parts and the KWS solids, from meshes, without SOLIDWORKS. Its docstring has the steps.
- A file that is missing is skipped with a note. With no KWS files at all, RackBuilder draws a stand-in KWS frame instead: four legs that are the rails, the bottom ring of foot and side bars (no base plate: `SWITCH_SHELF_1U` replaces it), and a simplified top with the 120 mm fan and handles (`REF_KWS_TOP`, `REF_FAN_120`). Don't print the stand-ins. It uses sizes measured from the KWS STEP (`--KwsLegW 32.9`, `--KwsLegD 34`, `--KwsD 260`, `--RailBottom 34.6`).

In KWS the four legs are the rails. They are L-shaped: the M5 holes go through an 8 mm rail at the outer face, so the rear rail's inner face is at z = -252, 26 mm behind the front of the rear legs. The rack is 288 W × 260 D × about 364 H mm with the handles. RackBuilder's axes: x to the right, y up, z toward the front. x = 0 is the rack centre, z = 0 the front face of the front legs, and y = `--RailBottom` the bottom of the lowest U.

**The switch.** The CS101-8 is wider than the rail opening, but the legs are hollow behind their 8 mm rails, so its front tucks in there: it sits on `SWITCH_SHELF_1U` (U6) with its ports about 14 mm behind the panel's front face, in an opening nearly as wide as the rack. The window frames the switch's front, with a straight bar along the top. Lower the switch in from above, before the Pi cluster and the top of the frame go on. Use M5 x 10 screws for this panel: longer ones reach the switch. The shelf replaces the KWS **heavy-duty base plate and bottom-shelf stoppers**: don't print those. SOLIDWORKS deletes them from the imported frame (`--KwsDrop`).

**Cabling.** The WAN lead comes up the right front leg through three `LEAD_CLIP`s and into the XGS's port 2 (WAN). It reaches the front round the right-hand side of the rack. The LAN lead goes from the XGS's port 1 down the left leg, through three more clips, into the switch's port 1. The XGS's power supply sits behind it on `XGS_PSU_TRAY`, held by two straps; its 12 V lead runs forward over the XGS and out through the left antenna opening. Pass the lead's plug through the window before you put the XGS on the shelf: the gap over the XGS only takes the lead. Port positions are from Sophos's manuals. Coax from an outside antenna comes in at the back of the SDR sled to an `EXT` hole; a short lead at the front joins it to TX or RX.

**The honeycomb base** (`tools/kws_remix.py`, a hex-grid remix of the KWS base plate) is no longer used, for the same reason.

**The Pis.** The 8-bay snap-in Raspberry Pi cluster (a MakerWorld remix for KWS) goes in U4–U5. Unzip it into `kws/files/pi-cluster/` and run `uv run tools/make_stl.py` on each 3MF for the preview. Its files keep KWS assembly coordinates, so every row in `layout.csv` moves them down by the same 222.25 mm, and a mount moves to another bay by a multiple of 26.48 mm in x. The default mix is four Pi 5 mounts and four grill blanks, with no 40 mm fan. The mesh check finds no overlaps between the cluster, the KWS frame and our parts, including the back panel against the rear legs.

RackBuilder's own printed frame is still in the code, but it is off by default. `--OwnFrame 1` builds it instead of KWS.

## Layout, top to bottom

| U | What |
| --- | --- |
| Top | 120 mm top fan plate (a KWS remix, placed from `accessories/top-fan-plate-120mm.stl`) with a slow fan on its shroud |
| U1-U2 | XGS 88w on `XGS_SHELF_2U` (front panel with a window, floor to the rear rail, stop behind the unit, rear tabs). Its ports and antennas face the front (`--XgsPortsFront 1`), so its leads stay at the front; its LEDs face the back. The antennas fold up in front of the rack. The 12 V lead comes out through the left antenna opening, and `XGS_PSU_TRAY` carries the floor on to the back of the frame for the power supply |
| U3 | SDR sled: 2 x PlutoSky R1 with their Ethernet, USB-C and SD card at the front, and 1 x RTL-SDR V3 with its USB plug at the front. Coax brings the SMAs at the back to labelled SMA holes in the front panel (TX1, RX1, TX2, RX2 for each PlutoSky, RX for the RTL-SDR), where an antenna or a TX-RX attenuator screws on. Below them, EXT1 and EXT2 for each PlutoSky, and EXT for the RTL-SDR, bring in coax from outside antennas |
| U4-U5 | 8-bay snap-in Pi cluster (a KWS remix, files in `pi-cluster/`): four Pi 5 mounts with handles, four grill blanks, back panel and PSU shelf |
| U6 | CS101-8 on `SWITCH_SHELF_1U`, the bottom shelf: window for the ports, vented floor to the rear rail |

## Parts

| Part | Qty | What it is | Print |
| --- | --- | --- | --- |
| `SDR_SLED_1U` | 1 | Tray with a pocket for each SDR, held by a hook-and-loop strap; windows for the PlutoSkys' ports and the RTL-SDR's USB plug; fourteen SMA bulkhead holes with engraved labels | PETG, face down, tray standing up |
| `PI_KEYSTONE_2` | optional (a line in `kws/layout.csv`) | Keystone snap-in for a spare Pi cluster bay: KWS's empty snap-in template with two ports cut into it, so it needs the KWS files and SOLIDWORKS, and its STL must not be shared | PETG, face down |
| `PI_BLADE_FRAME_2U`, `PI_SLED` | off on KWS | Our own Pi blades; `--PiCluster 0` uses them instead of the KWS snap-in cluster | PETG, standing on the face or grip |
| `XGS_SHELF_2U` | 1 | The XGS's own shelf: front panel with a window for its ports and antennas; engraved name; hex-vented floor with side lips and a rear stop, rear tabs | PETG, standing on its face, brim, supports under the tabs and stop |
| `XGS_PSU_TRAY` | 1 | Behind `XGS_SHELF_2U`: carries its floor on to the back of the frame for the XGS's power supply, up to 61 mm deep and 170 mm long, with a lip and strap slots. Its end blocks take the place of two `REAR_SPACER`s, on the same M5 x 40 screws. One piece with the shelf would be too tall to print (`--XgsPsu 0` leaves it out) | PETG, floor down |
| `SIDE_HONEY_3U` | 4 | Honeycomb side plates, drop-in for KWS's 3U side plates (199 x 131 x 3) | PETG, flat |
| `CABLE_CLIP` | optional (`--ClipUs 3`) | J-hook on a rear-leg insert, for leads that run down the back | PETG, on its side |
| `LEAD_CLIP` | 6 (`--LeadClips` left, `--WanClips` right, both `3T,4T,5B`) | Open channel beside the panels for two network leads, its tab under a panel screw; turned over it fits the right leg. Those screws are M5 x 16 | PETG, on its side |
| `DOCK_SIDE` | 2 | Laptop dock under the rack (default, `--Laptops 2`): side walls with two ledges each for the floors, so two closed laptops lie flat, long side front to back (XPS 15 9500 below, Surface Book above), ends sticking out about 42 mm front and back | PETG, outer face down, diagonal on the bed |
| `DOCK_FLOOR` | 4 | Hex-vented floor of a laptop slot, two halves per slot, 8 mm thick. Its lips drop onto the walls' ledges, between the end stops. The bottom pair stands 8 mm off the desk | PETG, top face down |
| `DOCK_BEAM` | 2 | Across the walls' tops under each KWS foot; recessed M5 x 16 into inserts in the walls' tops, and an insert under each foot clamp, set from below against a shoulder | PETG, top down, diagonal |
| `LAPTOP_POD` | 2 (with `--Laptops 1`) | Alternative: upright laptop slots beside the rack instead of the dock | PETG, diagonal |
| `FOOT_CLAMP` | 4 | Strap over a KWS foot bar with a heel on the dock beam (or pod); one M5 x 30 into the insert under it (M5 x 25 on a pod) | PETG, strap down |
| `SWITCH_SHELF_1U` | 1 | Bottom shelf for the switch: front panel with a window for the ports, vented floor with ribs, rear stop, rear tabs | PETG, standing on its face, brim, supports under the tabs and stop |
| `REAR_SPACER` | 2 | 26 mm block between the switch shelf's rear tabs and the rear rail; two M5 x 40 go through it | PETG, on end |
| `BLANK_1U`, `INTAKE_VENT_1U` | optional | Blank and vented panels (`--Fan40Count 1-4` makes the intake a 40 mm fan panel, louder) | PETG, face down |
| `REF_*` | - | Plain blocks of the devices, and the XGS antennas (`--XgsAntennaUp 0` points them straight out), for clearance checks only | Not printed |
| KWS parts | - | From `kws/layout.csv` | Print from their MakerWorld project |

**Running the laptops closed.** Both laptops can run closed in the dock for long periods. The XPS draws air in underneath and blows it out at the hinge. Air reaches its underside through the floor's hex vents, from the gap under the bottom floor, which is fed by the walls' vents and the open ends. Its hinge exhaust goes out through the wall's vents, 3 mm away. The Surface Book's top slot is open above, under the vented switch shelf. Leave the walls' vents clear (`--DockFoot`, `--DockPlateT` and `--DockSlotH` set the gaps).

**Putting the dock on.** Screw the beams to the walls first: the KWS feet cover those screws. Stand the empty frame on the beams and fit the foot clamps, then the switch shelf, which leaves too little room above the clamps for their screws. Take the laptops out before lifting the rack: nothing stops them sliding out.

Still to come: the XGS 88w ears, once its side screw positions are measured.

## Hardware

The build prints the hardware for RackBuilder's own parts. KWS lists the hardware for its frame. For the default 6U rack:

| Item | How many | Where |
| --- | --- | --- |
| M5 x 10 panel screws, and M5 x 16 under the lead clips | 14 and 6 | Panels into the KWS rail inserts |
| M5 x 16 screws, socket head | 4 | Dock beams to the dock's walls. A hex head doesn't fit the recess |
| M5 x 30 screws, socket head | 4 | Foot clamps into the dock beams |
| M5 heat-set inserts, 7 mm OD x 8 mm | 8 | Four in the tops of the dock's walls, four in the beams from below |
| M5 x 40 screws, socket head | 8 | Shelves' rear tabs, through the spacers or the power supply tray, into the rear rail |
| M2.5 x 6 screws | 16 | Pis on their sleds |
| SMA bulkhead jumpers: threaded bulkhead jack with nut and washer, to an SMA plug | 8 of about 250 mm, 1 of about 200 mm | PlutoSkys, RTL-SDR |
| SMA bulkhead adapter, female both ends | 5 | EXT holes: four for the PlutoSkys, one for the RTL-SDR |
| SMA lead, male both ends, 100 to 150 mm | 5 | EXT to TX or RX, at the front: four for the PlutoSkys, one for the RTL-SDR |
| Network lead, 0.5 m | 1 | XGS port 1 to switch port 1 |
| USB-A extension lead | 1 | RTL-SDR |
| Hook-and-loop strap, 20 mm | 5 short lengths | SDR sled, and two for the XGS's power supply |
| 120 mm fan, slow | 1 | Top |

## Run it

**Windows with SOLIDWORKS and the .NET 10 SDK** (same run steps as pine-tree):

```powershell
dotnet build RackBuilder.csproj -c Release
# Start SOLIDWORKS yourself and wait for it to finish loading, then:
.\bin\Release\net10.0-windows\RackBuilder.exe D:\Projects\sophos-rack\out
```

Each run writes a `.SLDPRT` per part, an `.STL` for each printed part, `SophosRack.SLDASM` with every part at its rack position, `PrintList.csv`, and `RackParts.3mf`, a Bambu Studio project of our printed parts on their plates (see [docs/BUILD.md](docs/BUILD.md#printing-on-a-bambu-p1s)). To build only some parts, without the assembly, add `--Only XGS_SHELF_2U,SWITCH_SHELF_1U`.

**Anywhere with the .NET 10 SDK, no SOLIDWORKS:**

```bash
dotnet run --project preview/RackBuilder.Preview.csproj -c Release -- out --preview --scad
```

`--preview` prints the parameters, the part sizes and the checks, then stops. `--scad` also writes each part and the assembly as OpenSCAD files to `out/scad`, so you can look at them or export STLs without SOLIDWORKS. `--bambu` writes `out/RackParts.3mf` from STLs already in `out/` or `out/scad`.

## Parameters

Every number is a field in [`src/Cfg.cs`](src/Cfg.cs) and can be overridden with `--Name value`. The ones you are most likely to change:

| Option | Default | Why change it |
| --- | --- | --- |
| `--KwsDir`, `--KwsLayout` | kws/files, kws/layout.csv | Where your KWS files are, and where they go |
| `--RailBottom` | 34.6 | Height of the lowest U's bottom above the floor in the KWS frame |
| `--KwsLegW`, `--KwsLegD`, `--KwsD`, `--KwsRailT` | 32.9, 34, 260, 8 | KWS sizes, from its STEP: leg section, depth, rail thickness |
| `--SwitchBayU`, `--BlankU`, `--FanU` | 6, 0, 0 | Where the switch shelf, a blank and a 1U intake go; 0 = none |
| `--OwnFrame` | 0 | 1 builds RackBuilder's own printed frame instead of KWS |
| `--SwClr` | 1 | Clearance round the switch in the drawer |
| `--Fan40Count`, `--Fan40Pitch` | 0, 48 | 40 mm fans in the bottom panel; 0 keeps it passive and quiet |
| `--SdrW`, `--SdrH`, `--SdrL` | 64.8, 32, 86 | PlutoSky case size, from the printed case's STL files, plates included |
| `--RtlCount`, `--RtlW`, `--RtlH`, `--RtlL` | 1, 25.5, 13, 70 | RTL-SDR V3 body size, estimated: measure yours. 0 leaves it out |
| `--SdrPortsFront` | 1 | 1 = the PlutoSkys' Ethernet, USB-C and SD card and the RTL-SDR's USB at the front, 0 = their SMAs |
| `--XgsPsu`, `--PsuW`, `--PsuD`, `--PsuH` | 1, 120, 55, 35 | The tray behind the XGS, and its power supply's size, estimated: measure yours |
| `--XgsLabel`, `--SwLabel` | `Sophos XGS 88(w)`, `CS101-8` | Names engraved on the firewall and switch panels; empty = none. `--XgsLabelH`, `--SwLabelH` set their size |
| `--SdrLabels`, `--ExtLabels`, `--RtlLabels`, `--SdrTitles` | `TX1,RX1,TX2,RX2`, `EXT1,EXT2`, `RX,EXT`, `PLUTO 1,PLUTO 2,RTL-SDR` | Engraved labels, holes from top to bottom, then left to right; put quotes round a list with spaces. `--LabelH`, `--GridLabelH`, `--TitleH` and `--LabelDepth` set their size |
| `--SmaPerSdr`, `--ExtPerSdr`, `--SmaPerRtl` | 4, 2, 2 | SMA bulkheads left of each PlutoSky, its own and for outside antennas (six at most), and above the RTL-SDR's window |
| `--KeyW`, `--KeyH`, `--KeyClr` | 14.5, 16, 0.2 | Keystone opening, and the print clearance added to it: raise `--KeyClr` if the jacks are too tight |
| `--SmaD`, `--SmaRecessD`, `--SmaSkin` | 6.6, 11, 2 | Bulkhead hole, the recess behind it, and the panel thickness left there |
| `--PiCluster` | 1 | 1 = KWS snap-in Pi cluster from `layout.csv`; 0 = our own blades |
| `--PiCount`, `--PiPitch` | 4, 30 | Number of Pis (screw count), and blade spacing with `--PiCluster 0` |
| `--RackU` | 6 | Rack height in U |

The checks refuse any part that won't fit the P1S bed (256 mm, with its brim) or height (250 mm) on its print face, fans that run into the panel flanges, a switch that won't fit the drawer, a fan or antennas that hit a post or a nut, inserts without enough wall or shoulder, splices, rails or braces that run into other fasteners, or two things in the same U. Long bars like the braces may print diagonally on the bed.

## How the code is laid out

| File | What it does |
| --- | --- |
| `src/Cfg.cs` | Every parameter, the command-line parser, derived sizes |
| `src/Geometry.cs` | A part is a list of extrude and cut operations on the Front, Top or Right plane, each between two offsets along the plane normal |
| `src/Parts.cs` | The parts themselves |
| `src/Checks.cs` | The design checks |
| `src/Library.cs` | KWS and other library parts: reads `kws/layout.csv`, STL sizes, placement rotations |
| `src/ScadWriter.cs` | OpenSCAD output from the same operations |
| `src/SwBuilder.cs` | SOLIDWORKS: sketches, features, STL export, assembly |
| `src/BambuProject.cs`, `src/Mesh.cs` | The Bambu Studio project: reads the STLs, turns each to its print face, finds overhangs, packs the plates and writes `RackParts.3mf` |

**Differences from TreeBuilder.** Sketches go on three planes instead of only the Front plane. Each point goes through the sketch's `ModelToSketchTransform`, so the code never has to know how SOLIDWORKS orients a Top or Right plane sketch. Each extrude or cut is checked: its faces must sit between the two offsets it asked for. If they don't, it is undone and redone with the direction or offset flag flipped. That handles the direction flags varying by plane, which would otherwise be guesswork.

**Run in SOLIDWORKS.** The default rack builds in SOLIDWORKS 3DEXPERIENCE R2027x with the real KWS files and with the stand-ins. The KWS frame imports as multi-body parts; `kws/layout.csv` can keep only the bodies between two heights. STL and 3MF files (fan plate, Pi cluster) come in as graphics only, so Interference Detection ignores them. On .NET 10 it attaches to SOLIDWORKS through `GetActiveObject` in oleaut32, because `Marshal.GetActiveObject` no longer exists. If your SOLIDWORKS is another release, change `SWAPI` in `RackBuilder.csproj`.
