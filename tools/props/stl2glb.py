"""SIGHTLINE — CAD solid -> prop .glb. The second route into the kit, beside props.py.

    python3 tools/props/stl2glb.py                       # every tools/props/cad/*.stl -> assets/props/
    python3 tools/props/stl2glb.py in.stl out.glb        # one file

Standard library only: no Blender, no numpy, any Python 3.8+. The input is a binary STL from a CAD
export (mm, Z-up, 1000 mm = one tile, standing on z=0). The output follows props.py's conventions:
Y-up, tile units, flat normals, and the key light + ambient occlusion baked into COLOR_0 as greyscale,
with the same constants. Unlike the Cycles bake it is DETERMINISTIC: same STL in, same bytes out.

It refuses a mesh that Wire.cs could not outline cleanly. Wire welds by position and keeps an edge
that has one face or a crease, so a T-junction would be drawn as a seam across a flat panel.
"""
import json, math, os, struct, sys

SCALE = 0.001                      # mm -> tiles
AMB, RAYS, REACH = 0.42, 64, 1.0   # AMB as props.py; REACH in tiles
FOOT = {"ahu_high": 0.88, "ahu_low": 0.88}   # stretch the plan to this many tiles square, so a row of
                                              # cover has no gaps the rules do not have
MAX_TRIS = 324                     # the heaviest prop in the kit (slag)

def norm(v):
    l = math.sqrt(sum(c * c for c in v)); return tuple(c / l for c in v)
def sub(a, b): return (a[0]-b[0], a[1]-b[1], a[2]-b[2])
def dot(a, b): return a[0]*b[0] + a[1]*b[1] + a[2]*b[2]
def cross(a, b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])

KEY = norm((-0.40, 0.86, 0.32))    # props.py's KEY_G, already Y-up

def read_stl(path):
    b = open(path, "rb").read()
    n = struct.unpack_from("<I", b, 80)[0]
    if len(b) != 84 + 50 * n: sys.exit(f"{path}: not a binary STL")
    tris = []
    for i in range(n):
        f = struct.unpack_from("<9f", b, 84 + 50 * i + 12)
        # Z-up (x,y,z) -> Y-up (x,z,-y): a rotation, so the winding survives
        tris.append(tuple((f[k]*SCALE, f[k+2]*SCALE, -f[k+1]*SCALE) for k in (0, 3, 6)))
    return tris

def quant(p): return tuple(round(c * 10000) for c in p)     # Wire.Quant's grid

def audit(tris, name):
    """Closed after Wire's weld, no sliver. Returns the fault list."""
    bad, edges = [], {}
    for t in tris:
        q = [quant(p) for p in t]
        n = cross(sub(t[1], t[0]), sub(t[2], t[0]))
        longest = max(math.dist(t[i], t[(i+1) % 3]) for i in range(3))
        if len(set(q)) < 3 or math.sqrt(dot(n, n)) / longest < 5e-4: bad.append(f"sliver {t}")
        for i in range(3):
            e = (q[i], q[(i+1) % 3]); edges[e] = edges.get(e, 0) + 1
    for (a, b), c in edges.items():
        if c != 1 or edges.get((b, a), 0) != 1: bad.append(f"open or doubled edge {a}-{b}")
    if len(tris) > MAX_TRIS: bad.append(f"{len(tris)} tris, over the kit's {MAX_TRIS}")
    return bad

def hemisphere(n):
    """RAYS cosine-weighted directions about n, on a Fibonacci spiral. No random numbers."""
    a = (1, 0, 0) if abs(n[0]) < 0.9 else (0, 1, 0)
    u = norm(cross(a, n)); v = cross(n, u); out = []
    for i in range(RAYS):
        r = math.sqrt((i + 0.5) / RAYS); p = i * 2.399963229728653; h = math.sqrt(1 - r * r)
        x, y = r * math.cos(p), r * math.sin(p)
        out.append(tuple(x*u[k] + y*v[k] + h*n[k] for k in range(3)))
    return out

def occluded(o, d, solid):
    if d[1] < 0 and -o[1] / d[1] < REACH: return True       # the floor, for the contact shadow
    for p0, e1, e2 in solid:
        h = cross(d, e2); a = dot(e1, h)
        if -1e-9 < a < 1e-9: continue
        s = sub(o, p0); u = dot(s, h) / a
        if u < 0 or u > 1: continue
        q = cross(s, e1); v = dot(d, q) / a
        if v < 0 or u + v > 1: continue
        if 1e-5 < dot(e2, q) / a < REACH: return True
    return False

def convert(src, dst): write(read_stl(src), dst)

def write(tris, dst):
    """Audit, bake and export one prop. `kit.py` hands its solids here too."""
    name = os.path.splitext(os.path.basename(dst))[0]
    if name in FOOT:
        k = [FOOT[name] / (max(p[a] for t in tris for p in t) - min(p[a] for t in tris for p in t)) for a in (0, 2)]
        tris = [tuple((p[0]*k[0], p[1], p[2]*k[1]) for p in t) for t in tris]
    bad = audit(tris, name)
    if bad: sys.exit(f"{name}: REFUSED\n  " + "\n  ".join(bad[:8]))
    solid = [(t[0], sub(t[1], t[0]), sub(t[2], t[0])) for t in tris]
    pos, nrm, col, cache = b"", b"", b"", {}
    lo, hi = [1e9]*3, [-1e9]*3
    for t in tris:
        n = norm(cross(sub(t[1], t[0]), sub(t[2], t[0])))
        mid = tuple(sum(p[k] for p in t) / 3 for k in range(3))
        base = AMB + (1 - AMB) * max(0.0, dot(n, KEY))
        for p in t:
            k = (quant(p), tuple(round(c, 3) for c in n), quant(mid))
            if k not in cache:
                # sample just inside the triangle and just off it, never on the shared edge
                o = tuple(p[i] + (mid[i]-p[i])*0.04 + n[i]*0.002 for i in range(3))
                dirs = hemisphere(n)
                cache[k] = 1 - sum(occluded(o, d, solid) for d in dirs) / len(dirs)
            v = round(min(1.0, base * (0.58 + 0.42 * cache[k])) * 65535)
            pos += struct.pack("<3f", *p); nrm += struct.pack("<3f", *n)
            col += struct.pack("<4H", v, v, v, 65535)
            for i in range(3): lo[i] = min(lo[i], p[i]); hi[i] = max(hi[i], p[i])
    count = len(tris) * 3
    f32 = lambda xs: [struct.unpack("<f", struct.pack("<f", x))[0] for x in xs]
    uv = bytes(8 * count); idx = struct.pack(f"<{count}H", *range(count)); idx += b"\0" * (-len(idx) % 4)
    views, acc, blob = [], [], b""
    for data, ct, ty, tgt, extra in ((pos, 5126, "VEC3", 34962, {"min": f32(lo), "max": f32(hi)}),
            (nrm, 5126, "VEC3", 34962, {}), (uv, 5126, "VEC2", 34962, {}),
            (col, 5123, "VEC4", 34962, {"normalized": True}), (idx, 5123, "SCALAR", 34963, {})):
        acc.append({"bufferView": len(views), "componentType": ct, "count": count, "type": ty, **extra})
        views.append({"buffer": 0, "byteOffset": len(blob), "byteLength": len(data), "target": tgt}); blob += data
    js = json.dumps({"asset": {"generator": "SIGHTLINE stl2glb", "version": "2.0"}, "scene": 0,
        "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0, "name": name}],
        "meshes": [{"name": name, "primitives": [{"attributes": {"POSITION": 0, "NORMAL": 1,
            "TEXCOORD_0": 2, "COLOR_0": 3}, "indices": 4}]}],
        "accessors": acc, "bufferViews": views, "buffers": [{"byteLength": len(blob)}]},
        separators=(",", ":")).encode()
    js += b" " * (-len(js) % 4)
    with open(dst, "wb") as f:
        f.write(struct.pack("<4sII", b"glTF", 2, 12 + 8 + len(js) + 8 + len(blob)))
        f.write(struct.pack("<I4s", len(js), b"JSON") + js + struct.pack("<I4s", len(blob), b"BIN\0") + blob)
    print(f"PROP {name}: tris={len(tris)} size {hi[0]-lo[0]:.2f}x{hi[1]-lo[1]:.2f}x{hi[2]-lo[2]:.2f} "
          f"shade {min(struct.unpack(f'<{count*4}H', col))/65535:.2f}..1")

if __name__ == "__main__":
    if len(sys.argv) == 3: convert(sys.argv[1], sys.argv[2])
    else:
        here = os.path.dirname(os.path.abspath(__file__)); cad = os.path.join(here, "cad")
        for f in sorted(os.listdir(cad)):
            if f.endswith(".stl"):
                convert(os.path.join(cad, f), os.path.join(here, "..", "..", "assets", "props", f[:-4] + ".glb"))
