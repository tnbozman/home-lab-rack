"""Personal remixes of KWS parts, made from your own KWS download. The results stay in kws/files/remix/ (git-ignored),
like the KWS files themselves: KWS is under the MakerWorld Exclusive License, so never commit or share them.

    pip install trimesh manifold3d shapely networkx scipy
    python tools/make_stl.py "kws/files/STEP files - for remixes/full-rack-assembled-9u.step"   # writes the .solids folder
    python tools/kws_remix.py kws/files

Writes:
  remix/bottom-honeycomb-base.stl          the heavy-duty base with a hex grid in place of its diagonal slots, print
                                           orientation (same as KWS's bottom-heavy-duty-base.3mf: plate down)
  remix/bottom-honeycomb-base-in-rack.stl  the same, in the coordinates of KWS's 9U assembly STEP (for kws/layout.csv)
  remix/full-rack-no-base.stl              the 9U assembly without its base and bottom-shelf stoppers, the mesh the
                                           OpenSCAD preview shows in place of the STEP (layout.csv's mesh column)

The base's edges, corner posts, slits and any hole that isn't a diagonal slot are kept, so it fits the KWS bottom
connectors exactly like the original.
"""
import glob
import os
import sys

import numpy as np
import trimesh
from shapely.geometry import Polygon, box
from shapely.ops import unary_union

HEX_AF, HEX_WEB, EDGE, KEEP = 14.0, 2.5, 5.0, 4.0   # hex across flats, web, solid edge, ring round kept features
BASE_SOLID, STOPPERS = "s007.stl", ("s008.stl", "s009.stl")


def section(m, z):
    s = m.section(plane_origin=[0, 0, z], plane_normal=[0, 0, 1])
    if s is None:
        return []
    p, T = s.to_2D()
    out = []
    for g in p.polygons_full:
        f = lambda cs: (T @ np.c_[np.asarray(cs), np.zeros(len(cs)), np.ones(len(cs))].T).T[:, :2]
        out.append(Polygon(f(g.exterior.coords), [f(h.coords) for h in g.interiors]))
    return out


def plate_top(m):
    full = section(m, 0.5)[0].area
    z = 0.5
    while z < m.bounds[1][2] and sum(p.area for p in section(m, z + 0.1)) > 0.9 * full:
        z += 0.1
    return round(z + 0.05, 2)


def is_slot(h):
    r = h.minimum_rotated_rectangle
    x, y = r.exterior.coords.xy
    a = np.hypot(x[1] - x[0], y[1] - y[0])
    b = np.hypot(x[2] - x[1], y[2] - y[1])
    return max(a, b) / max(min(a, b), 1e-6) >= 2.5 and max(a, b) >= 20


def hexes(region):
    pitch, r = HEX_AF + HEX_WEB, HEX_AF / np.sqrt(3)
    du = pitch * np.sqrt(3) / 2
    x0, y0, x1, y1 = region.bounds
    cells = []
    i = 0
    for u in np.arange(x0, x1 + du, du):
        off = pitch / 2 if i % 2 else 0
        for v in np.arange(y0 - pitch, y1 + pitch, pitch):
            h = Polygon([(u + r * np.cos(k * np.pi / 3), v + off + r * np.sin(k * np.pi / 3)) for k in range(6)])
            if region.contains(h):
                cells.append(h)
        i += 1
    return cells


def extrude(poly, z0, z1):
    m = trimesh.creation.extrude_polygon(poly, z1 - z0)
    m.apply_translation([0, 0, z0])
    return m


def main(kws):
    base = trimesh.load(os.path.join(kws, "KWS Rack - 6U", "bottom-heavy-duty-base.3mf"), force="mesh")
    tp = plate_top(base)
    plate = max(section(base, tp / 2), key=lambda p: p.area)
    keep = [h for h in plate.interiors if not is_slot(Polygon(h))]
    filled = Polygon(plate.exterior.coords, [h.coords for h in keep])
    above = unary_union(section(base, tp + 0.5))
    region = filled.buffer(-EDGE)
    for h in keep:
        region = region.difference(Polygon(h).buffer(KEEP))
    if not above.is_empty:
        region = region.difference(above.buffer(KEEP))
    cells = hexes(region)
    new_plate = filled.difference(unary_union(cells))
    bb = base.bounds
    upper = trimesh.boolean.difference([base, extrude(box(bb[0][0] - 1, bb[0][1] - 1, bb[1][0] + 1, bb[1][1] + 1), -1, tp)], engine="manifold")
    plates = [extrude(g, 0, tp + 0.01) for g in (new_plate.geoms if hasattr(new_plate, "geoms") else [new_plate])]
    out = trimesh.boolean.union(plates + [upper], engine="manifold")
    os.makedirs(os.path.join(kws, "remix"), exist_ok=True)
    out.export(os.path.join(kws, "remix", "bottom-honeycomb-base.stl"))
    print("Base: plate %.1f mm, %d diagonal slots filled, %d holes kept, %d hex cells; %.0f -> %.0f cm3"
          % (tp, len(plate.interiors) - len(keep), len(keep), len(cells), base.volume / 1000, out.volume / 1000))

    # Into the 9U assembly's coordinates: KWS's base sits there turned 90 degrees about z, centred on the rack.
    solids = os.path.join(kws, "STEP files - for remixes", "full-rack-assembled-9u.solids")
    ref = trimesh.load(os.path.join(solids, BASE_SOLID))
    c, kc = base.bounds.mean(axis=0), ref.bounds.mean(axis=0)
    T = trimesh.transformations.rotation_matrix(np.pi / 2, [0, 0, 1])
    T[:3, 3] = kc - T[:3, :3] @ c
    check = base.copy()
    check.apply_transform(T)
    d = trimesh.proximity.closest_point(ref, check.vertices[:: max(1, len(check.vertices) // 2000)])[1]
    if np.percentile(d, 99) > 0.5:
        sys.exit("The base doesn't line up with the assembly's base (99th percentile %.2f mm): check the KWS files." % np.percentile(d, 99))
    inrack = out.copy()
    inrack.apply_transform(T)
    inrack.export(os.path.join(kws, "remix", "bottom-honeycomb-base-in-rack.stl"))

    skip = {BASE_SOLID} | set(STOPPERS)
    frame = trimesh.util.concatenate([trimesh.load(f) for f in sorted(glob.glob(os.path.join(solids, "*.stl"))) if os.path.basename(f) not in skip])
    frame.export(os.path.join(kws, "remix", "full-rack-no-base.stl"))
    print("Wrote remix/bottom-honeycomb-base.stl, remix/bottom-honeycomb-base-in-rack.stl and remix/full-rack-no-base.stl")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "kws/files")
