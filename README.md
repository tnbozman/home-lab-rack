# Sophos rack: RackBuilder

A 3D-printed, 10-inch, 9U homelab rack that holds a Sophos XGS 88w, a CS101-8 switch, two PlutoSky R1 SDRs, an RTL-SDR Blog V3 and a row of hot-swap Raspberry Pis. Every part, the frame included, is generated in SOLIDWORKS from C#. It works the same way as [pine-tree](https://github.com/tnbozman/pine-tree): C# owns the geometry and the checks, and SOLIDWORKS draws the parts.

![Assembly: skeleton with separate rails inside, top cap, XGS 88w block, SDR sled, Pi blade frame, intake panel and switch drawer](docs/assembly.png)

## The frame

The frame is two separate systems, so the structure and the rack mounting never share a fastener:

- **Skeleton (structure).** Stackable 3U side frames, each a ladder of a front post, a rear post, two full-width stringers and a diagonal, standing 1 mm outside the panels. Two rear braces per module tie the sides together. A short end frame at the bottom holds the switch drawer, and one at the top holds the cap with the fan under it. Splice plates on the outside of the posts join every piece to the next. The skeleton's front is flush with the panel faces.
- **Rails (rack system).** One 3U rail per side per module, inside the skeleton's front posts: a bar with the EIA-310 holes for the panels, and a web that screws out into the skeleton from the inside.

Rails follow EIA-310 scaled to 10 inches: 236.525 mm between hole centres, 222.25 mm clear between the rails, holes at 6.35, 22.225 and 38.1 mm in every 44.45 mm U. Overall the rack is about 284 W x 486 H x 234 D mm.

**Fastener rule.** Every screw pulls its insert or nut into a printed shoulder, so tightening never pulls a part out of the plastic:

- Rail inserts go in from the back of the rail bar, behind a 5.5 mm clearance hole. A panel screw pulls the insert forward into the bar.
- Rail-to-skeleton screws come from inside the rack, so those inserts go in from the skeleton's outer face and pull inward.
- Splice inserts go in from the inside of the posts, behind the splice's clearance hole, and pull outward.
- The braces, the drawer and the cap take hex nuts in slots, where an insert couldn't be set from the side the load pulls toward.

**Design language.** Clean, industrial and functional: 1.5 mm chamfers on every outside corner, one vent slot shape (14 x 5 mm on a 22 x 11 mm grid) used everywhere, and parallel grille slots on a 9 mm pitch over the fan.

## Layout, top to bottom

| U | What |
| --- | --- |
| Top end | Cap with a slow 120 mm exhaust fan under it (Noctua NF-A12x25 or similar), 2 RP-SMA bulkheads for the XGS antennas |
| U1-U2 | XGS 88w, mounted back to front, antennas on RP-SMA pigtails to the top cap (ears still to come) |
| U3 | LabStack keystone patch panel (printed from its own project) |
| U4 | SDR sled: 2 x PlutoSky R1 and 1 x RTL-SDR V3 |
| U5-U6 | Pi blade frame, 4 sleds |
| U7 | Blank |
| U8 | PDU |
| U9 | Passive intake vent |
| Bottom end | CS101-8 switch drawer |

## Parts

| Part | Qty | What it is | Print |
| --- | --- | --- | --- |
| `SIDE_3U_L`, `SIDE_3U_R` | 3 each | Skeleton side of one 3U module | PETG, outer face down, no supports; then set the inserts |
| `SIDE_END_L`, `SIDE_END_R` | 2 each | Short end frame, the same part at the bottom and the top | PETG, outer face down |
| `RAIL_3U_L`, `RAIL_3U_R` | 3 each | Rack rail, 3U | PETG, on its outer face; then set the inserts |
| `BRACE` | 6 | Rear cross brace, captive nuts at each end | PETG, diagonally on the bed, nut slots up |
| `SPLICE` | 16 | Joins two frame pieces at a post | PETG, flat |
| `SWITCH_BASE` | 1 | Drawer for the CS101-8, hangs in the bottom end frame | PETG, standing on its back end, no supports |
| `TOP_CAP` | 1 | 12 mm cap with the fan grille and antenna holes, in the top end frame | PETG or ASA, top face down |
| `SDR_SLED_1U` | 1 | Tray with a pocket for each SDR, RF end through a faceplate window, held by a hook-and-loop strap; power and data off the back | PETG, tray floor down |
| `PI_BLADE_FRAME_2U` | 1 | Faceplate with card guides; Pis slide in on sleds | PETG, face down |
| `PI_SLED` | 4 | One per Pi, on the 58 x 49 mm hole pattern | PETG, plate flat |
| `BLANK_1U`, `INTAKE_VENT_1U` | 1 each | Blank and vented panels (`--Fan40Count 1-4` makes the intake a 40 mm fan panel, louder) | PETG, face down |
| `REF_*` | - | Plain blocks of the devices, for clearance checks only | Not printed |

Still to come: the XGS 88w ears, once its side screw positions are measured.

## Hardware

The build prints these counts. For the default 9U rack:

| Item | How many | Where |
| --- | --- | --- |
| M5 heat-set inserts, 7 mm OD x 8 mm | 104 | 54 rail holes, 18 rail-to-skeleton screws, 32 splices |
| M5 x 16 button head screws | 86 | 36 panels (full rack), 18 rails, 32 splices |
| M5 x 30 socket head screws | 20 | 12 braces, 8 drawer and cap |
| M5 hex nuts | 20 | Brace, drawer and cap slots |
| M2.5 x 6 screws | 16 | Pis on their sleds |
| Hook-and-loop strap, 20 mm | 3 short lengths | SDR sled |
| 120 mm fan, slow | 1 | Under the top cap |

Buy a few spares of each.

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
| `--FrameDepth` | 230 | Frame depth, front of rail to back of rear post |
| `--SkelT`, `--SkelClr` | 14, 1 | Side frame thickness, and its gap to the panels |
| `--ModuleU` | 3 | Height of one frame module; it has to fit the bed standing on its side |
| `--SwClr` | 1 | Clearance round the switch in the drawer |
| `--Fan40Count`, `--Fan40Pitch` | 0, 48 | 40 mm fans in the bottom panel; 0 keeps it passive and quiet |
| `--SdrW`, `--SdrH`, `--SdrL` | 60, 30, 97 | PlutoSky case size, estimated from the vendor's CAD: measure yours |
| `--RtlCount`, `--RtlW`, `--RtlH`, `--RtlL` | 1, 25.5, 13, 70 | RTL-SDR V3 body size, estimated: measure yours. 0 leaves it out |
| `--PiCount`, `--PiPitch` | 4, 30 | Number of Pi sleds and their spacing (up to 6 at 30 mm) |
| `--RackU` | 9 | Rack height in U, in whole modules |

The checks refuse anything that won't fit the P1S bed (256 mm), fans that run into the panel flanges, a switch that won't fit the drawer, a fan or antennas that hit a post or a nut, inserts without enough wall or shoulder, splices, rails or braces that run into other fasteners, or two things in the same U. Long bars like the braces may print diagonally on the bed.

## How the code is laid out

| File | What it does |
| --- | --- |
| `src/Cfg.cs` | Every parameter, the command-line parser, derived sizes |
| `src/Geometry.cs` | A part is a list of extrude and cut operations on the Front, Top or Right plane, each between two offsets along the plane normal |
| `src/Parts.cs` | The parts themselves |
| `src/Checks.cs` | The design checks |
| `src/ScadWriter.cs` | OpenSCAD output from the same operations |
| `src/SwBuilder.cs` | SOLIDWORKS: sketches, features, STL export, assembly |

**Differences from TreeBuilder.** Sketches go on three planes instead of only the Front plane. Each point goes through the sketch's `ModelToSketchTransform`, so the code never has to know how SOLIDWORKS orients a Top or Right plane sketch. Each extrude or cut is checked: its faces must sit between the two offsets it asked for. If they don't, it is undone and redone with the direction or offset flag flipped. That handles the direction flags varying by plane, which would otherwise be guesswork.

**Not run in SOLIDWORKS yet.** The Preview build compiles and runs here, and the OpenSCAD output renders as one solid per part. `SwBuilder.cs` compiles for .NET 10 against the SOLIDWORKS 2024 interop DLLs (NuGet 32.1.0) but hasn't been run in SOLIDWORKS. On .NET 10 it attaches to SOLIDWORKS through `GetActiveObject` in oleaut32, because `Marshal.GetActiveObject` no longer exists. Expect a first-run fix or two, the way pine-tree's FAQ describes.
