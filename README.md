# Sophos rack: RackBuilder

A model of a 10-inch, 9U homelab rack built on the [KWS Rack v2](https://makerworld.com/en/collections/17479078-kws-rack-system) frame, holding a Sophos XGS 88w, a CS101-8 switch, two PlutoSky R1 SDRs, an RTL-SDR Blog V3 and a row of hot-swap Raspberry Pis. RackBuilder generates the custom parts in SOLIDWORKS from C#, and puts them in one assembly with the KWS frame, the KWS accessories and blocks of every device, so you can check that everything fits before printing. It works the same way as [pine-tree](https://github.com/tnbozman/pine-tree): C# owns the geometry and the checks, and SOLIDWORKS draws the parts.

![Custom parts and device blocks in the stand-in KWS frame](docs/assembly.png)

## The KWS frame and accessories

KWS is under the MakerWorld Exclusive License, so its files are never committed here. Download the ones you use from MakerWorld into `kws/files/` (ignored by git), as STL; Bambu Studio can export STL from a 3MF. [`kws/layout.csv`](kws/layout.csv) says where each file goes in the assembly: position and rotation, one line per placement. RackBuilder reads it on every run:

- SOLIDWORKS imports each STL as a graphics body into `out/library/` and places it in `SophosRack.SLDASM`.
- `--scad` writes an `import()` for each one into `Assembly.scad`.
- A file that is missing is skipped with a note, so the build still runs without them.
- With no KWS files placed at all, RackBuilder draws a stand-in KWS frame from a few sizes instead (`--KwsLegW`, `--KwsLegD`, `--KwsD`, `--KwsRing`, `--RailBottom`). As in KWS, the four vertical legs are the rails: the M5 inserts go into their front faces, so the rear pair is a second 10-inch rail inside the rack, facing forward. Its defaults are guesses until measured.

RackBuilder's axes: x to the right, y up, z toward the front. x = 0 is the rack centre, z = 0 the rail front face, and y = `--RailBottom` is the bottom of the lowest U.

RackBuilder's own printed frame is still in the code, but it is off by default. `--OwnFrame 1` builds it instead of KWS.

## Layout, top to bottom

| U | What |
| --- | --- |
| Top | Slow 120 mm exhaust fan (Noctua NF-A12x25 or similar), 2 RP-SMA bulkheads for the XGS antennas |
| U1-U2 | XGS 88w, mounted back to front, antennas on RP-SMA pigtails to the top cap (ears still to come) |
| U3 | LabStack keystone patch panel (printed from its own project) |
| U4 | SDR sled: 2 x PlutoSky R1 and 1 x RTL-SDR V3 |
| U5-U6 | Pi blade frame, 4 sleds |
| U7 | Blank |
| U8 | PDU |
| U9 | Passive intake vent |
| Below the rails | CS101-8 switch drawer (to be fitted to KWS) |

## Parts

| Part | Qty | What it is | Print |
| --- | --- | --- | --- |
| `SDR_SLED_1U` | 1 | Tray with a pocket for each SDR, RF end through a faceplate window, held by a hook-and-loop strap; power and data off the back | PETG, tray floor down |
| `PI_BLADE_FRAME_2U` | 1 | Faceplate with card guides; Pis slide in on sleds | PETG, face down |
| `PI_SLED` | 4 | One per Pi, on the 58 x 49 mm hole pattern | PETG, plate flat |
| `BLANK_1U`, `INTAKE_VENT_1U` | 1 each | Blank and vented panels (`--Fan40Count 1-4` makes the intake a 40 mm fan panel, louder) | PETG, face down |
| `REF_*` | - | Plain blocks of the devices, for clearance checks only | Not printed |
| KWS parts | - | From `kws/layout.csv` | Print from their MakerWorld project |

Still to come: the KWS placements in `kws/layout.csv`; the switch drawer and top cap fitted to the KWS frame; and the XGS 88w ears, once its side screw positions are measured.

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
| `--RailBottom` | 63 | Height of the lowest U's bottom above the floor in the KWS frame |
| `--KwsLegW`, `--KwsLegD`, `--KwsD`, `--KwsRing` | 20, 20, 250, 20 | Stand-in KWS frame: leg section, depth, and how far the legs run past the rack units (guesses: measure) |
| `--OwnFrame` | 0 | 1 builds RackBuilder's own printed frame instead of KWS |
| `--SwClr` | 1 | Clearance round the switch in the drawer |
| `--Fan40Count`, `--Fan40Pitch` | 0, 48 | 40 mm fans in the bottom panel; 0 keeps it passive and quiet |
| `--SdrW`, `--SdrH`, `--SdrL` | 60, 30, 97 | PlutoSky case size, estimated from the vendor's CAD: measure yours |
| `--RtlCount`, `--RtlW`, `--RtlH`, `--RtlL` | 1, 25.5, 13, 70 | RTL-SDR V3 body size, estimated: measure yours. 0 leaves it out |
| `--PiCount`, `--PiPitch` | 4, 30 | Number of Pi sleds and their spacing (up to 6 at 30 mm) |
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
