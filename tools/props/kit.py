"""SIGHTLINE — the biome cover kit, built from convex solids.

    python3 tools/props/kit.py            # writes assets/props/*.glb listed in KIT

Standard library only, and deterministic (it uses stl2glb.py's bake and export). THE ASSET IS THIS
SCRIPT: change a number, re-run, every instance in the game changes.

The board is a hologram, so what a prop IS on screen is its outline plus a few creases. Rules:
  * high cover stands 1.05-1.15 tiles, low cover 0.38-0.52, in every biome;
  * the plan fills about 0.86 of the tile whichever way it is turned, so a row of cover does not look
    like it has gaps the rules do not have, and nothing is a thin plane;
  * nothing here is a weapon, part of one or a military vehicle: scenery and civilian plant only;
  * chunky parts, few of them. Detail smaller than 0.08 of a tile is noise at board zoom.
Units: tiles, Y up, standing on y = 0.
"""
import math, os
from stl2glb import cross, dot, sub, write

def solid(rings):
    """A convex solid from horizontal rings (same vertex count), bottom to top. Capped, wound outward."""
    t, n = [], len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            t += [(a[i], b[i], b[j]), (a[i], b[j], a[j])]
    lo, hi = rings[0], rings[-1]
    for i in range(1, n - 1):
        t += [(lo[0], lo[i], lo[i + 1]), (hi[0], hi[i + 1], hi[i])]
    # outward whichever way the plan was listed
    c = tuple(sum(p[k] for r in rings for p in r) / (n * len(rings)) for k in range(3))
    q = t[0]; out = dot(cross(sub(q[1], q[0]), sub(q[2], q[0])), sub(q[0], c)) > 0
    return t if out else [(a, d, b) for a, b, d in t]

def ngon(n, r, y, cx=0, cz=0, turn=0):
    return [(cx + r * math.cos(math.radians(turn) + i * 2 * math.pi / n), y,
             cz + r * math.sin(math.radians(turn) + i * 2 * math.pi / n)) for i in range(n)]

def rect(w, d, y, cx=0, cz=0, cut=0):
    """A rectangle, its corners cut off by `cut`."""
    x, z = w / 2, d / 2
    if cut <= 0: p = [(x, z), (-x, z), (-x, -z), (x, -z)]
    else: p = [(x, z - cut), (x - cut, z), (cut - x, z), (-x, z - cut), (-x, cut - z), (cut - x, -z), (x - cut, -z), (x, cut - z)]
    return [(cx + a, y, cz + b) for a, b in p]

def box(w, d, y0, y1, cx=0, cz=0, cut=0, top=1.0):
    return solid([rect(w, d, y0, cx, cz, cut), rect(w * top, d * top, y1, cx, cz, cut * top)])

def drum(n, r, y0, y1, cx=0, cz=0, top=None, turn=22.5):
    return solid([ngon(n, r, y0, cx, cz, turn), ngon(n, r if top is None else top, y1, cx, cz, turn)])

def turn(tris, rx=0, ry=0, rz=0, at=(0, 0, 0), move=(0, 0, 0)):
    out = []
    for t in tris:
        q = []
        for p in t:
            x, y, z = sub(p, at)
            for ang, ax in ((rx, 0), (ry, 1), (rz, 2)):
                c, s = math.cos(math.radians(ang)), math.sin(math.radians(ang))
                if ax == 0: y, z = c * y - s * z, s * y + c * z
                elif ax == 1: x, z = c * x + s * z, c * z - s * x
                else: x, y = c * x - s * y, s * x + c * y
            q.append((x + at[0] + move[0], y + at[1] + move[1], z + at[2] + move[2]))
        out.append(tuple(q))
    return out

def log(r, length, y, z):
    return turn(solid([ngon(6, r, -length / 2, turn=30), ngon(6, r, length / 2, turn=30)]), rz=90, move=(0, y, z))

def bag(w, d, y, cx, cz):
    h = 0.20
    return solid([rect(w * .86, d * .86, y, cx, cz, .08), rect(w, d, y + h * .45, cx, cz, .10), rect(w * .80, d * .80, y + h, cx, cz, .08)])

def rock(rings, n=7, turn=0, seed=0):
    """A lump of layered stone: rings of (radius, y, cx, cz), the plan the same uneven n-gon all the way up."""
    k = [1 - .16 * ((i * 5 + seed * 3) % 4) / 3 for i in range(n)]
    return solid([[(cx + r * k[i] * math.cos(math.radians(turn) + i * 2 * math.pi / n), y,
                    cz + r * k[i] * math.sin(math.radians(turn) + i * 2 * math.pi / n)) for i in range(n)] for r, y, cx, cz in rings])

def column(r, h, cx, cz):
    """One basalt column: six-sided, its head broken off at a slant."""
    a, b = ngon(6, r, 0, cx, cz), ngon(6, r * .97, h, cx, cz)
    return solid([a, [(x, y - .5 * (x - cx), z) for x, y, z in b]])

def slab(w, y0, y1, ry, cut=.10):
    return turn(box(w, w, y0, y1, cut=cut), ry=ry)

KIT = {
    # ARID: a wind-cut rock tower, wide cap on a narrow waist, and a low shelf of the same stone.
    "mesa_high": lambda: rock([(.46, 0, 0, 0), (.40, .26, 0, 0)], seed=1) + rock([(.33, .265, .02, 0), (.27, .52, .03, .01), (.32, .70, .02, .01)], turn=20, seed=2)
                         + rock([(.45, .705, 0, 0), (.47, .90, 0, 0), (.30, 1.12, -.03, .02)], turn=8, seed=1),
    "shelf_low": lambda: rock([(.47, 0, 0, 0), (.46, .20, 0, 0)], seed=1) + rock([(.40, .205, -.03, .02), (.36, .42, -.05, .03)], turn=25, seed=3),
    # TUNDRA: a hut under a snow load, and two plates of pack ice pushed up against each other.
    "hut_high": lambda: box(.78, .70, 0, .86) + solid([rect(.90, .84, .865, cut=.06), rect(.92, .86, .97, cut=.10), rect(.66, .60, 1.12, cut=.10)])
                        + box(.30, .05, .02, .58, .12, .37),
    "ice_low": lambda: turn(box(.62, .84, 0, .17, .12, 0, cut=.10), rz=24, move=(.02, .08, 0)) + turn(box(.50, .70, 0, .15, -.20, .03, cut=.08), rz=-20, ry=12, move=(-.02, .12, 0)),
    # VERDANT keeps its trees; low cover is a log pile.
    "logs_low": lambda: log(.15, .86, .13, -.28) + log(.15, .80, .13, 0) + log(.15, .88, .13, .28) + log(.14, .78, .36, -.13) + log(.14, .84, .36, .15),
    # ASH: a burnt-out wall corner with the hole of a window in it, and a fallen slab.
    "ruin_high": lambda: box(.88, .22, 0, .60, 0, -.31) + box(.46, .22, .605, 1.14, -.21, -.31) + box(.20, .22, .605, .82, .34, -.31)
                         + box(.22, .58, 0, .74, -.33, .11) + turn(box(.36, .30, 0, .20, .16, .16), ry=28),
    "slab_low": lambda: turn(box(.88, .62, 0, .13, cut=.05), rz=16, move=(0, .17, -.06)) + box(.30, .46, 0, .30, .27, -.02)
                        + turn(box(.40, .24, 0, .17, -.12, .30), ry=-14),
    # VOID: a leaning monolith with its splinter, and the stump of another.
    "monolith_high": lambda: solid([ngon(5, .44, 0, turn=18), ngon(5, .40, .55, .01, 0, 18), ngon(5, .17, 1.14, .07, -.03, 18)])
                             + solid([ngon(4, .15, 0, .30, .30, 10), ngon(4, .04, .56, .34, .33, 10)]),
    "stump_low": lambda: solid([ngon(5, .45, 0, turn=18), ngon(5, .40, .24, turn=18)])
                         + turn(solid([ngon(5, .25, 0, turn=50), ngon(5, .20, .20, turn=50)]), rx=9, rz=-8, move=(-.04, .235, 0)),
    # NEON: a stack of advertising screens, each turned against the one below, and a bench built the same way.
    "totem_high": lambda: box(.84, .84, 0, .14, cut=.16) + slab(.56, .145, .72, 14) + slab(.72, .725, 1.12, 40),
    "bench_low": lambda: box(.86, .86, 0, .10, cut=.16) + slab(.58, .105, .30, 0) + slab(.74, .305, .44, 18),
    # MAGMA: basalt columns, four round a fifth and broken off at different heights, and a worn-down group.
    "basalt_high": lambda: column(.21, 1.04, 0, 0) + sum((column(.20, h, .27 * math.cos(a * math.pi / 2 + .5), .27 * math.sin(a * math.pi / 2 + .5))
                                                          for a, h in enumerate((.60, .90, .72, .44))), []),
    "basalt_low": lambda: sum((column(.25, h, .24 * math.cos(a * math.pi * 2 / 3 + .4), .24 * math.sin(a * math.pi * 2 / 3 + .4)) for a, h in enumerate((.26, .39, .31))), []),
}

def tilt(w, d, y0, front, back, cx=0, cz=0):
    """A box whose top slopes: `front` high on the +z side, `back` high on the -z side."""
    x, z = w / 2, d / 2
    return solid([[(cx + x, y0, cz + z), (cx - x, y0, cz + z), (cx - x, y0, cz - z), (cx + x, y0, cz - z)],
                  [(cx + x, front, cz + z), (cx - x, front, cz + z), (cx - x, back, cz - z), (cx + x, back, cz - z)]])

def pipe(r, length, y, z, cx=0):
    return turn(solid([ngon(8, r, -length / 2, turn=22.5), ngon(8, r, length / 2, turn=22.5)]), rz=90, move=(cx, y, z))

# WHAT THE MISSIONS ARE ABOUT. Civilian machinery and fittings only. A soldier stands beside these or, on
# the evac pad, among them, so all but the cage and the relay stay under 0.75 of a tile.
OBJECTIVE = {
    # A control-room console. Parts: cabinet, sloped keyboard desk, screen housing leaning back, screen
    # glass, equipment tower at its side with a cap.
    "obj_terminal": lambda: box(.62, .40, 0, .34, -.08, -.02) + tilt(.66, .30, .345, .37, .45, -.08, .12)
                            + turn(box(.58, .08, .46, .84, -.08, -.10), rx=-14, at=(0, .46, -.10))
                            + turn(box(.46, .03, .52, .79, -.08, -.035), rx=-14, at=(0, .46, -.10))
                            + box(.18, .44, 0, .62, .36, -.02) + box(.14, .30, .625, .66, .36, -.02),
    # An electrical substation unit. Parts: concrete plinth, transformer tank with a cooling-fin bank on two
    # sides, tank lid, three ribbed ceramic insulators, control box at the front.
    "obj_relay": lambda: box(.84, .72, 0, .10, cut=.08) + box(.44, .40, .105, .60)
                         + sum((box(.07, .32, .15, .54, s * (.265 + .09 * i), 0) for s in (-1, 1) for i in (0, 1)), [])
                         + box(.50, .46, .605, .66)
                         + sum((drum(6, .065, .665, .80, x, -.06) + drum(6, .09, .805, .85, x, -.06) + drum(6, .04, .855, 1.0, x, -.06)
                                for x in (-.16, 0, .16)), [])
                         + box(.18, .06, .20, .46, 0, .235),
    # A diesel generator set, the plant a sabotage job switches off. Parts: skid, engine block, round
    # alternator, radiator, exhaust stack, fuel cap.
    "obj_genset": lambda: box(.86, .46, 0, .09) + box(.36, .32, .095, .46, -.04, 0) + pipe(.15, .24, .27, 0, .27)
                          + box(.10, .40, .095, .52, -.31, 0) + drum(6, .045, .465, .70, -.10, -.07) + drum(6, .05, .465, .51, .04, .07),
    # A holding cell. Parts: floor plate, roof frame of four beams, corner posts, two bars a side.
    "obj_cage": lambda: box(.90, .90, 0, .05) + sum((box(.06, .06, .055, .985, x, z) for x in (-.42, .42) for z in (-.42, .42)), [])
                        + sum((box(.03, .03, .055, .985, a, z) for a in (-.14, .14) for z in (-.42, .42)), [])
                        + sum((box(.03, .03, .055, .985, x, a) for a in (-.14, .14) for x in (-.42, .42)), [])
                        + box(.90, .07, .99, 1.05, 0, .415) + box(.90, .07, .99, 1.05, 0, -.415)
                        + box(.07, .75, .99, 1.05, .415, 0) + box(.07, .75, .99, 1.05, -.415, 0),
    # A data drive in its dock. Parts: dock foot, drive body, three cooling ribs, carry handle.
    "obj_drive": lambda: box(.56, .44, 0, .12, cut=.06) + box(.42, .28, .125, .40)
                         + sum((box(.05, .30, .405, .44, x, 0) for x in (-.13, 0, .13)), [])
                         + box(.04, .05, .445, .54, -.17, 0) + box(.04, .05, .445, .54, .17, 0) + box(.38, .05, .545, .58),
    # A document case. Parts: two shells with the seam between them, grip on two studs.
    "obj_case": lambda: box(.54, .16, 0, .17) + box(.54, .16, .18, .36) + box(.03, .05, .365, .42, -.09) + box(.03, .05, .365, .42, .09)
                        + box(.21, .05, .425, .455),
    # A helipad edge light. Parts: weighted foot, stem, lamp head, cap.
    "obj_padlight": lambda: drum(6, .13, 0, .05) + drum(6, .035, .055, .26) + drum(6, .085, .265, .38, top=.10) + drum(6, .06, .385, .42),
    # A steel fuel drum. Parts: three body sections with two rolling hoops between them, filler cap.
    "drum_fuel": lambda: drum(10, .25, 0, .20) + drum(10, .28, .205, .245) + drum(10, .25, .25, .42) + drum(10, .28, .425, .465)
                         + drum(10, .25, .47, .64) + drum(6, .06, .645, .68, .11, .05),
}
KIT.update(OBJECTIVE)

if __name__ == "__main__":
    out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "props")
    for name, make in KIT.items(): write(make(), os.path.join(out, name + ".glb"))
