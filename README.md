# Sophos rack: RackBuilder

The custom printed parts for a 10-inch, 9U [KWS Rack v2](https://makerworld.com/en/collections/17479078-kws-rack-system) homelab rack that holds a Sophos XGS 88w and a CS101-8 switch, generated in SOLIDWORKS from C#. It works the same way as [pine-tree](https://github.com/tnbozman/pine-tree): C# owns the geometry and the checks, and SOLIDWORKS draws the parts.

![Indicative assembly: top cap, XGS 88w block, SDR sled, Pi blade frame with four sleds, intake panel and switch base](docs/assembly.png)

The KWS frame (a 6U base plus a 3U extension) and the LabStack keystone panel aren't generated here. Print those from their own projects. KWS is under a MakerWorld Exclusive License, so its files stay on MakerWorld and are not copied into this repo.

**The frame sizes are placeholders until they're measured from the KWS files:** `--FrameWidth`, `--FrameDepth`, `--FrameMember` and `--FootSize` set the switch base's foot seats and the top cap's outline and lip. Panels use M5 screws into the KWS rails' heat-set inserts.

## Parts

| Part | What it is | Print |
| --- | --- | --- |
| `SWITCH_BASE` | Drawer for the CS101-8 under the frame; the frame's feet sit in four seats on its deck | PETG, standing on its back wall, front opening up, no supports |
| `TOP_CAP` | Plate on the frame's top supports, notched round the corner connectors, with a locating lip; 120 mm fan and 2 RP-SMA bulkheads | PETG or ASA, face down, no supports |
| `BLANK_1U` | Solid 1U blank for the spare U7 | PETG, face down |
| `INTAKE_VENT_1U` | Passive vented 1U intake at the bottom; the slow 120 mm fan in the top cap pulls air through it. `--Fan40Count 1-4` turns it into `FAN_PANEL_1U` with 40 mm fans, which are louder | PETG, face down |
| `SDR_SLED_1U` | 1U tray for 2 x PlutoSky R1: each case in a pocket, SMA row through a front window, held by a hook-and-loop strap; Ethernet and USB-C power off the back | PETG, tray floor down, faceplate up |
| `PI_BLADE_FRAME_2U` | 2U faceplate with one window and two card guides; Pis slide in on sleds from the front, hot-swap style | PETG, face down |
| `PI_SLED` | One per Pi: vertical plate on the 58 x 49 mm hole pattern, ports to the front, grip flange to pull it out | PETG, plate flat, x4 by default |
| `REF_XGS88W`, `REF_CS101_8`, `REF_PLUTOSKY_L/R` | Plain blocks of the devices, for clearance checks only | Not printed |

Still to come: the XGS 88w ears and 2U faceplate, once the side screw positions are measured.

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
| `--FrameWidth`, `--FrameDepth` | 255, 225 | KWS frame outer size (placeholders). Change `--BaseD` with the depth |
| `--FrameMember` | 15 | Width of the KWS legs and top rails (placeholder) |
| `--FootSize` | 20 | Footprint of a KWS leg where it stands on the base, plus 0.5 mm |
| `--CornerNotch` | 32 | How far the KWS top corner joints reach in from the frame corner |
| `--SwClr` | 1 | Clearance round the switch in the drawer |
| `--Fan40Count`, `--Fan40Pitch` | 0, 48 | 40 mm fans in the bottom panel; 0 keeps it passive and quiet |
| `--SdrW`, `--SdrH`, `--SdrL` | 60, 30, 97 | PlutoSky case size, estimated from the vendor's CAD: measure yours |
| `--PiCount`, `--PiPitch` | 4, 30 | Number of Pi sleds and their spacing (up to 6 at 30 mm) |
| `--RackU` | 9 | Rack height in U; KWS comes in 3U steps |

The checks refuse anything that won't fit the P1S bed (256 mm), fans that run into the panel flanges, a switch that won't fit the drawer, a cap whose fan or antennas hit its lip, or two things in the same U.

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
