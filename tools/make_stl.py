"""Write the STLs RackBuilder's OpenSCAD preview and clash check need, beside library files (SOLIDWORKS reads
the STEP or 3MF itself):

  - a STEP: <name>.stl, plus <name>.solids/ with one STL per solid for tools/clash.py
  - a 3MF:  <name>.stl, in the 3MF's own coordinates

    pip install cadquery-ocp trimesh lxml networkx
    python tools/make_stl.py "kws/files/STEP files - for remixes/full-rack-assembled-9u.step" kws/files/pi-cluster/*.3mf
"""
import os
import sys


def step(path):
    from OCP.STEPControl import STEPControl_Reader
    from OCP.BRepMesh import BRepMesh_IncrementalMesh
    from OCP.StlAPI import StlAPI_Writer
    from OCP.TopExp import TopExp_Explorer
    from OCP.TopAbs import TopAbs_SOLID
    r = STEPControl_Reader()
    if r.ReadFile(path) != 1:
        sys.exit("Could not read " + path)
    r.TransferRoots()
    shape = r.OneShape()
    BRepMesh_IncrementalMesh(shape, 0.3, False, 0.5, True)
    base = path.rsplit(".", 1)[0]
    w = StlAPI_Writer()
    w.Write(shape, base + ".stl")
    os.makedirs(base + ".solids", exist_ok=True)
    e, i = TopExp_Explorer(shape, TopAbs_SOLID), 0
    while e.More():
        w.Write(e.Current(), os.path.join(base + ".solids", "s%03d.stl" % i))
        i, _ = i + 1, e.Next()
    print("Wrote %s.stl and %d solids in %s.solids/" % (base, i, base))


def threemf(path):
    import trimesh
    base = path.rsplit(".", 1)[0]
    trimesh.load(path, force="mesh").export(base + ".stl")
    print("Wrote %s.stl" % base)


for p in sys.argv[1:]:
    step(p) if p.lower().endswith((".step", ".stp")) else threemf(p)
