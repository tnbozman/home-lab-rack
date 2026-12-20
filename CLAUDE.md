# CLAUDE.md

RackBuilder: C# (.NET 10) that generates the custom parts of a 10-inch 6U homelab rack around the KWS Rack v2 frame. C# owns the geometry and the checks; SOLIDWORKS draws the parts, exports STLs and builds the assembly. [README.md](README.md) covers the design, parts, hardware and parameters; don't repeat it here.

## Commands

Run from the repo root: `--KwsDir` and `--KwsLayout` are relative to the working folder.

```powershell
# No SOLIDWORKS: parameters, sizes, checks, OpenSCAD files in out/scad. Seconds. Run after every geometry change.
dotnet run --project preview/RackBuilder.Preview.csproj -c Release -- out --preview --scad

# SOLIDWORKS build
dotnet build RackBuilder.csproj -c Release
.\bin\Release\net10.0-windows\RackBuilder.exe out --Only XGS_SHELF_2U,SWITCH_SHELF_1U   # just these parts, no assembly
.\bin\Release\net10.0-windows\RackBuilder.exe out                                  # everything, about 1.5 min
```

- Exit codes: 0 done, 1 can't connect to SOLIDWORKS, 2 failed, 3 bad parameters or a failed design check (nothing built).
- There is no test suite. The checks in `src/Checks.cs` are the tests. After a geometry change, also run `--preview` with the other layouts: `--OwnFrame 1`, `--Laptops 1`, `--PiCluster 0`, `--SwitchBayU 0 --FanU 6 --Fan40Count 4`, `--KwsDir none` (the stand-in frame), `--XgsPortsFront 0 --XgsAntennaUp 0 --ClipUs 3`, `--SdrPortsFront 0`, `--SmaPerSdr 0`, `--ExtPerSdr 0`, `--XgsPsu 0`.

## SOLIDWORKS

- It is SOLIDWORKS 3DEXPERIENCE. The interop path (`SWAPI` in `RackBuilder.csproj`) contains the release name (now R2027x), so a SOLIDWORKS upgrade breaks the build until it is changed. Override with `/p:SWAPI="..."`.
- RackBuilder attaches to a running SOLIDWORKS and never starts one. Start it from the "SOLIDWORKS Design" desktop shortcut, at the same elevation as the terminal. RackBuilder waits up to 10 minutes for it.
- A run closes any open document under the output folder and overwrites the files there. Ask before closing anything else the user has open.
- One SOLIDWORKS session does one thing at a time: never run two builds at once. Use `--Only` while iterating, then one full run.
- Every open document window costs about 1.3 GB on this PC, whatever is in it. `MakeAssembly` loads parts without windows; keep it that way, and don't open many documents from scripts. The full assembly takes 4 to 5 GB.
- Afterwards, look for `WARNING` (a part that isn't one solid body) and `FAILED` in the output. `landed outside ..., trying the other way` is normal.

## Code

| File | Role |
| --- | --- |
| `src/Cfg.cs` | Every parameter as a public field, set with `--Name value`; derived sizes |
| `src/Geometry.cs` | `PartDef` = list of `Op` (extrude or cut of `Loop`s on a plane, between two offsets) |
| `src/Parts.cs` | The parts; `Build` decides which are in the rack |
| `src/Checks.cs` | Design checks; any problem stops the build |
| `src/Library.cs` | KWS files placed by `kws/layout.csv` |
| `src/ScadWriter.cs`, `src/SwBuilder.cs` | The two outputs, both from the same `Op`s |
| `src/BambuProject.cs`, `src/Mesh.cs` | `RackParts.3mf` for Bambu Studio from the exported STLs (end of a SOLIDWORKS run, or `--bambu`) |

Both projects compile the same `src/*.cs`. The Preview build defines `NO_SW`, so SOLIDWORKS code stays inside `#if !NO_SW`.

Conventions:

- Millimetres everywhere; `SwBuilder` converts to metres at the API (`* MM`).
- Axes: x right, y up, z toward the front. x = 0 rack centre, z = 0 front face of the front legs. U1 is the top.
- Sketch (u, v): Front = (x, y), Top = (x, z), Right = (z, y). `From < To` along the plane normal.
- Put dimensions in `Cfg`, not in `Parts`. A new part goes in `Parts.Build`, with a check for whatever could make it not fit.
- Bosses overlap what they join by 0.01 mm, and cuts run 1 mm past the surface, so each part stays one solid.
- `REF_*` parts are device blocks for clearance: `Printed = false`, no STL.
- Each printed part sets `PrintFace` (and `PrintStage`, `PrintBrim`, `PrintSupport`, `PrintDiagonal` as needed); `Checks` fits it on the bed that way. The Bambu project keeps only the settings that differ from Bambu's system presets and names those presets in `inherits_group`, so Bambu Studio fills in the rest. Never add KWS-derived meshes (`PI_KEYSTONE_2`) to anything committed; the 3MF is under `out/`.

## SwBuilder pitfalls

- `InRange` decides whether a feature went the right way: end caps inside the range, side faces overlapping it. SOLIDWORKS merges coplanar side faces, so a side face can be longer than the feature, and a wrong-way cut can end exactly on the boundary. Don't loosen it.
- Each part's SOLIDWORKS volume is compared with `PartDef.Volume`, worked out from its ops; a mismatch fails the run. It catches a missing vent grid, not a missing screw hole.
- Engraved text is an `Op` with `Labels` instead of `Loops`. `Checks` works out its size from Arial Bold widths; the volume check leaves it out. SOLIDWORKS's character height is the em / 1.335.
- SOLIDWORKS discards an empty sketch, which shows up as "Could not select SketchN". OpenSCAD hides the same mistake, so `Checks` rejects any op with no loops.
- COM calls are cross-process and slow. Do maths in C#, not through `MathUtility`, inside loops.

## KWS files

- KWS is under the MakerWorld Exclusive License. Never commit its files or anything made from them. `kws/files/` and `out/` are git-ignored.
- The 6U frame is cut out of KWS's 9U assembly by height: the `zfrom, zto` columns in `kws/layout.csv`. Positions there are absolute, so changing `--RackU` or a U position also means changing y in the matching rows.
- `PI_KEYSTONE_2` is KWS's remix template with our `Op`s cut into it (`Parts.KeystonePorts`, in the file's axes), so its STL is KWS-derived: never commit it.
- Missing files are skipped with a note. With none present, stand-ins are drawn (`REF_KWS_FRAME`, `REF_KWS_TOP`, `REF_FAN_120`). The frame's solid legs have no side-plate slots or foot shape, so Interference Detection reports `SIDE_HONEY_3U` and `FOOT_CLAMP` against it. Any other pair is a real clash.
- With the real files there are 4: each `FOOT_CLAMP` squeezing its foot bar by a deliberate 0.5 mm. STL and 3MF parts import as graphics bodies and are never checked.
- The stand-in is simplified. Check anything that mounts to the frame against the real STEP: look for contact as well as overlap (Treat coincidence as interference).
- `tools/*.py` (STL conversion, clash check, and the honeycomb base, which the 6U rack no longer uses) need Python, managed with uv: `uv sync` once (installs Python and the packages in `pyproject.toml`), then `uv run tools/<script>.py`. Python and uv were not installed on this PC as of December 2026 (`winget install astral-sh.uv`).
