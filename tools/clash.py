"""Find where RackBuilder's parts run into the KWS frame, from meshes.

    pip install cadquery-ocp trimesh manifold3d networkx scipy
    # 1. RackBuilder ... --scad, then in out/scad make the assembly without the KWS lines and export it:
    #      grep -v "KWS_" Assembly.scad > Ours.scad && openscad -o ours.stl Ours.scad
    # 2. python tools/clash.py out/scad/ours.stl "kws/files/STEP files - for remixes/full-rack-assembled-9u.solids" 34.6

The KWS solids (from tools/make_stl.py) are in their own Z-up coordinates; the last argument is RailBottom, which lifts it the same way
kws/layout.csv does. Prints every overlap over 1 mm3, with the KWS piece's bounds.
"""
import glob
import os
import sys
import numpy as np
import trimesh

ours = trimesh.load(sys.argv[1])
lift = float(sys.argv[3]) if len(sys.argv) > 3 else 34.6
found = 0
pieces = ours.split(only_watertight=False)
for f in sorted(glob.glob(os.path.join(sys.argv[2], "*.stl"))):
    k = trimesh.load(f)
    k.apply_translation([0, 0, lift])
    for p in pieces:
        if not (np.all(p.bounds[0] < k.bounds[1]) and np.all(k.bounds[0] < p.bounds[1])):
            continue
        try:
            x = trimesh.boolean.intersection([p, k], engine="manifold")
            v = 0 if x is None or x.is_empty else x.volume
        except ValueError:
            print("Couldn't test %s (open mesh): check it by eye." % os.path.basename(f))
            continue
        if v > 1:
            found += 1
            print("Overlap %.0f mm3: our part centred at %s, KWS %s %s" % (v, np.round(p.bounds.mean(axis=0), 1), os.path.basename(f), np.round(k.bounds, 1).tolist()))
print("No overlaps." if found == 0 else "%d overlaps." % found)
