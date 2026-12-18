# Sophos rack: RackBuilder

A model of a 10-inch, 9U homelab rack built on the [KWS Rack v2](https://makerworld.com/en/collections/17479078-kws-rack-system) frame, holding a Sophos XGS 88w, a CS101-8 switch, two PlutoSky R1 SDRs, an RTL-SDR Blog V3 and a row of hot-swap Raspberry Pis. RackBuilder generates the custom parts in SOLIDWORKS from C#, and puts them in one assembly with the KWS frame, the KWS accessories and blocks of every device, so you can check that everything fits before printing. It works the same way as [pine-tree](https://github.com/tnbozman/pine-tree): C# owns the geometry and the checks, and SOLIDWORKS draws the parts.

![Our parts and device blocks in the KWS Rack v2 9U assembly](docs/assembly.png)

## The KWS frame and accessories

KWS is under the MakerWorld Exclusive License, so its files are never committed here. Download the KWS Rack v2 zip from MakerWorld and unzip it into `kws/files/`, which git ignores. [`kws/layout.csv`](kws/layout.csv) says where each file goes, by position and rotation, one line per placement. By default it places KWS's own 9U assembly (`STEP files - for remixes/full-rack-assembled-9u.step`).

- SOLIDWORKS imports the STEP into `out/library/` and adds it to `SophosRack.SLDASM`. Run Evaluate > Interference Detection there.
- The OpenSCAD preview needs an STL beside the STEP. `python tools/make_stl.py <file.step>` writes one, plus one STL per solid for the clash check.
- `tools/clash.py` reports every overlap between our parts and the KWS solids, from meshes, without SOLIDWORKS. Its docstring has the steps.
- A file that is missing is skipped with a note. With no KWS files at all, RackBuilder draws a stand-in KWS frame instead: four legs that are the rails, and the base shelf. It uses sizes measured from the KWS STEP (`--KwsLegW 32.9`, `--KwsLegD 34`, `--KwsD 260`, `--RailBottom 34.6`).

In KWS the four legs are the rails, with the M5 inserts in their front faces, so the rear pair is a second 10-inch rail inside the rack. The rack is 288 W × 260 D × about 497 H mm with the handles. RackBuilder's axes: x to the right, y up, z toward the front. x = 0 is the rack centre, z = 0 the front face of the front legs, and y = `--RailBottom` the bottom of the lowest U.

**The switch.** The CS101-8 is wider than the rail opening, so it sits on the KWS heavy-duty base plate, behind the front legs, with its ports facing forward. `SWITCH_BAY_2U` covers U8–U9 in front of it. It has a window at the ports for the patch leads, and vents that are the rack's air intake. The KWS **bottom-shelf stoppers** run into the switch, so leave them out.

**The honeycomb base.** `python tools/kws_remix.py kws/files` takes KWS's heavy-duty base from your download and swaps its diagonal slots for a hex grid. It keeps the edges, corner posts, slits and the stopper holes, so it fits the bottom connectors like the original. It writes the print STL, a copy in rack position, and a frame mesh without the original base and stoppers for the preview, all into `kws/files/remix/`, which git ignores. In SOLIDWORKS, suppress the original base and stoppers in the imported KWS subassembly. The base plate is 9 mm thick (`--KwsBaseTop 9`), and the switch sits on it.

**The Pis.** The 8-bay snap-in Raspberry Pi cluster (a MakerWorld remix for KWS) goes in U5–U6. Unzip it into `kws/files/pi-cluster/` and run `python tools/make_stl.py` on each 3MF for the preview. Its files keep KWS assembly coordinates, so every row in `layout.csv` moves them down by the same 133.35 mm, and a mount moves to another bay by a multiple of 26.48 mm in x. The default mix is four Pi 5 mounts and four grill blanks, with no 40 mm fan. The mesh check finds no overlaps between the cluster, the KWS frame and our parts, including the back panel against the rear legs.

RackBuilder's own printed frame is still in the code, but it is off by default. `--OwnFrame 1` builds it instead of KWS.

## Layout, top to bottom

| U | What |
| --- | --- |
| Top | 120 mm top fan plate (a KWS remix, placed from `accessories/top-fan-plate-120mm.stl`) with a slow fan on its shroud; RP-SMA bulkheads for the XGS antennas still to place |
| U1-U2 | XGS 88w on `XGS_SHELF_2U` (front panel with an LED window, floor to the rear rail, rear tabs). Ports and antennas face the back; the antennas (`REF_XGS_ANTENNA`, estimated sizes) point straight out the back, because hinged up they hit the top fan plate |
| U3 | 12-port keystone patch panel (parametric OpenSCAD panel, placed from `accessories/keystone/`) |
| U4 | SDR sled: 2 x PlutoSky R1 and 1 x RTL-SDR V3 |
| U5-U6 | 8-bay snap-in Pi cluster (a KWS remix, files in `pi-cluster/`): four Pi 5 mounts with handles, four grill blanks, back panel and PSU shelf |
| U7 | KWS magnetic cable comb, 1U (placed from `accessories/cable-comb/`): patch leads from the Pis drop through it to the switch |
| U8-U9 | Switch bay: CS101-8 on the KWS base shelf, behind a vented 2U panel with a port window |

## Parts

| Part | Qty | What it is | Print |
| --- | --- | --- | --- |
| `SDR_SLED_1U` | 1 | Tray with a pocket for each SDR, RF end through a faceplate window, held by a hook-and-loop strap; power and data off the back | PETG, tray floor down |
| `PI_BLADE_FRAME_2U`, `PI_SLED` | off on KWS | Our own Pi blades; `--PiCluster 0` uses them instead of the KWS snap-in cluster | PETG |
| `XGS_SHELF_2U` | 1 | The XGS's own shelf: front panel, hex-vented floor with side lips, rear tabs on the rear legs | PETG, standing on its face |
| `SIDE_HONEY_3U` | 6 | Honeycomb side plates, drop-in for KWS's 3U side plates (199 x 131 x 3) | PETG, flat |
| `CABLE_CLIP` | 3 | J-hook on a rear-leg insert (U3, U4, U7, `--ClipUs`): carries the XGS leads down the left rear leg | PETG, on its side |
| `SWITCH_CABLE_BRIDGE` | 1 | Lies on the switch's left end with three open hooks: takes the XGS leads forward to its ports (LAN1 to port 1); zip-tie its foot to the base shelf | PETG, plate down |
| `DOCK_SIDE` | 2 | Laptop dock under the rack (default, `--Laptops 2`): side walls with two ledges each, so two closed laptops lie flat, long side front to back (XPS 15 9500 below, Surface Book above), ends sticking out about 42 mm front and back | PETG, outer face down, diagonal on the bed |
| `DOCK_BEAM` | 2 | Across the walls' tops under each KWS foot; counterbored M5 into inserts in the walls | PETG, top down, diagonal |
| `LAPTOP_POD` | 2 (with `--Laptops 1`) | Alternative: upright laptop slots beside the rack instead of the dock | PETG, diagonal |
| `FOOT_CLAMP` | 4 | Strap over a KWS foot bar with a heel on the dock beam (or pod); one M5 into an insert under it | PETG, strap down |
| `SWITCH_BAY_2U` | 1 | Front of the switch bay: port window and intake vents; its flanges clear the KWS base shelf | PETG, face down |
| `BLANK_1U`, `INTAKE_VENT_1U` | optional | Blank and vented panels (`--Fan40Count 1-4` makes the intake a 40 mm fan panel, louder) | PETG, face down |
| `REF_*` | - | Plain blocks of the devices, and the XGS antennas (`--XgsAntennaUp 0` points them straight out), for clearance checks only | Not printed |
| KWS parts | - | From `kws/layout.csv` | Print from their MakerWorld project |

Still to come: the XGS 88w ears, once its side screw positions are measured, and the antenna bulkheads in a KWS top plate.

## Hardware

The build prints the hardware for RackBuilder's own parts. KWS lists the hardware for its frame. For the default 9U rack:

| Item | How many | Where |
| --- | --- | --- |
| M5 panel screws, length to suit the KWS rails | 36 | Panels into the KWS rail inserts (full rack) |
| M2.5 x 6 screws | 16 | Pis on their sleds |
| Hook-and-loop strap, 20 mm | 3 short lengths | SDR sled |
| 120 mm fan, slow | 1 | Top |

## Run it

**Windows with SOLIDWORKS and the .NET 10 SDK** (same run steps as pine-tree):

```powershell
dotnet build RackBuilder.csproj -c Release
# Start SOLIDWORKS yourself and wait for it to finish loading, then:
.\bin\Release\net10.0-windows\RackBuilder.exe D:\Projects\sophos-rack\out
```

Each run writes a `.SLDPRT` per part, an `.STL` for each printed part, `SophosRack.SLDASM` with every part at its rack position, and `PrintList.csv`.

**Anywhere with the .NET 10 SDK, no SOLIDWORKS:**

```bash
dotnet run --project preview/RackBuilder.Preview.csproj -c Release -- out --preview --scad
```

`--preview` prints the parameters, the part sizes and the checks, then stops. `--scad` also writes each part and the assembly as OpenSCAD files to `out/scad`, so you can look at them or export STLs without SOLIDWORKS.

## Parameters

Every number is a field in [`src/Cfg.cs`](src/Cfg.cs) and can be overridden with `--Name value`. The ones you are most likely to change:

| Option | Default | Why change it |
| --- | --- | --- |
| `--KwsDir`, `--KwsLayout` | kws/files, kws/layout.csv | Where your KWS files are, and where they go |
| `--RailBottom` | 34.6 | Height of the lowest U's bottom above the floor in the KWS frame |
| `--KwsLegW`, `--KwsLegD`, `--KwsD`, `--KwsBaseTop` | 32.9, 34, 260, 30 | KWS sizes, from its STEP: leg section, depth, base shelf height |
| `--SwitchBayU`, `--BlankU`, `--FanU` | 8, 0, 0 | Where the switch bay, a blank and a 1U intake go; 0 = none |
| `--OwnFrame` | 0 | 1 builds RackBuilder's own printed frame instead of KWS |
| `--SwClr` | 1 | Clearance round the switch in the drawer |
| `--Fan40Count`, `--Fan40Pitch` | 0, 48 | 40 mm fans in the bottom panel; 0 keeps it passive and quiet |
| `--SdrW`, `--SdrH`, `--SdrL` | 60, 30, 97 | PlutoSky case size, estimated from the vendor's CAD: measure yours |
| `--RtlCount`, `--RtlW`, `--RtlH`, `--RtlL` | 1, 25.5, 13, 70 | RTL-SDR V3 body size, estimated: measure yours. 0 leaves it out |
| `--PiCluster` | 1 | 1 = KWS snap-in Pi cluster from `layout.csv`; 0 = our own blades |
| `--PiCount`, `--PiPitch` | 4, 30 | Number of Pis (screw count), and blade spacing with `--PiCluster 0` |
| `--RackU` | 9 | Rack height in U |

The checks refuse anything that won't fit the P1S bed (256 mm), fans that run into the panel flanges, a switch that won't fit the drawer, a fan or antennas that hit a post or a nut, inserts without enough wall or shoulder, splices, rails or braces that run into other fasteners, or two things in the same U. Long bars like the braces may print diagonally on the bed.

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

**Differences from TreeBuilder.** Sketches go on three planes instead of only the Front plane. Each point goes through the sketch's `ModelToSketchTransform`, so the code never has to know how SOLIDWORKS orients a Top or Right plane sketch. Each extrude or cut is checked: its faces must sit between the two offsets it asked for. If they don't, it is undone and redone with the direction or offset flag flipped. That handles the direction flags varying by plane, which would otherwise be guesswork.

**Not run in SOLIDWORKS yet.** The Preview build compiles and runs here, and the OpenSCAD output renders as one solid per part. `SwBuilder.cs` compiles for .NET 10 against the SOLIDWORKS 2024 interop DLLs (NuGet 32.1.0) but hasn't been run in SOLIDWORKS. On .NET 10 it attaches to SOLIDWORKS through `GetActiveObject` in oleaut32, because `Marshal.GetActiveObject` no longer exists. Expect a first-run fix or two, the way pine-tree's FAQ describes.
