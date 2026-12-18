"""Write STLs beside a STEP file: <name>.stl for the OpenSCAD preview (SOLIDWORKS reads the STEP itself),
and <name>.solids/ with one STL per solid, for tools/clash.py.

    pip install cadquery-ocp
    python tools/step2stl.py "kws/files/STEP files - for remixes/full-rack-assembled-9u.step"
"""
import os
import sys
from OCP.STEPControl import STEPControl_Reader
from OCP.BRepMesh import BRepMesh_IncrementalMesh
from OCP.StlAPI import StlAPI_Writer
from OCP.TopExp import TopExp_Explorer
from OCP.TopAbs import TopAbs_SOLID

for path in sys.argv[1:]:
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
