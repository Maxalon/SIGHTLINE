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

KIT = {
    # ARID: a water tank on a plinth, and a sandbag run.
    "tank_high": lambda: box(.80, .80, 0, .14, cut=.12) + drum(8, .43, .15, .92) + drum(8, .43, .925, 1.12, top=.14),
    "bags_low": lambda: bag(.44, .84, 0, -.215, 0) + bag(.44, .84, 0, .225, .01) + bag(.52, .72, .205, 0, 0),
    # TUNDRA: a hut under a snow load, and a fuel bladder.
    "hut_high": lambda: box(.78, .70, 0, .86) + solid([rect(.90, .84, .865, cut=.06), rect(.92, .86, .97, cut=.10), rect(.66, .60, 1.12, cut=.10)])
                        + box(.30, .05, .02, .58, .12, .37),
    "bladder_low": lambda: solid([rect(.76, .68, 0, cut=.14), rect(.90, .82, .20, cut=.20), rect(.58, .50, .42, cut=.12)]) + drum(6, .09, .425, .50),
    # VERDANT keeps its trees; low cover is a log pile.
    "logs_low": lambda: log(.15, .86, .13, -.28) + log(.15, .80, .13, 0) + log(.15, .88, .13, .28) + log(.14, .78, .36, -.13) + log(.14, .84, .36, .15),
    # ASH: a burnt-out wall corner, broken down in steps, and a fallen slab.
    "ruin_high": lambda: box(.30, .24, 0, 1.14, -.28, -.31) + box(.29, .22, 0, .88, .02, -.31) + box(.26, .24, 0, .54, .30, -.31)
                         + box(.23, .30, 0, .72, -.31, -.02) + box(.22, .28, 0, .40, -.31, .28) + turn(box(.34, .30, 0, .22, .12, .14), ry=28),
    "slab_low": lambda: turn(box(.88, .62, 0, .13, cut=.05), rz=16, move=(0, .17, -.06)) + box(.30, .46, 0, .30, .27, -.02)
                        + turn(box(.40, .24, 0, .17, -.12, .30), ry=-14),
    # VOID: a leaning monolith with its splinter, and the stump of another.
    "monolith_high": lambda: solid([ngon(5, .44, 0, turn=18), ngon(5, .40, .55, .01, 0, 18), ngon(5, .17, 1.14, .07, -.03, 18)])
                             + solid([ngon(4, .15, 0, .30, .30, 10), ngon(4, .04, .56, .34, .33, 10)]),
    "stump_low": lambda: solid([ngon(5, .45, 0, turn=18), ngon(5, .40, .24, turn=18)])
                         + turn(solid([ngon(5, .25, 0, turn=50), ngon(5, .20, .20, turn=50)]), rx=9, rz=-8, move=(-.04, .235, 0)),
    # NEON: a vending kiosk with a lit front, and a planter with bollards.
    "kiosk_high": lambda: box(.74, .66, 0, .94) + box(.90, .86, .945, 1.12, cut=.08) + box(.56, .06, .46, .86, 0, .345)
                          + box(.66, .14, .22, .34, 0, .37) + box(.06, .44, .30, .82, .385, 0),
    "planter_low": lambda: solid([rect(.76, .66, 0, cut=.10), rect(.88, .80, .30, cut=.14)]) + drum(6, .17, .305, .48, -.20, 0, top=.10)
                           + drum(6, .19, .305, .50, .18, .04, top=.11),
    # MAGMA: a cooling tower with a downpipe, and a crucible.
    "cooler_high": lambda: drum(8, .42, 0, .16) + drum(8, .33, .165, .90) + drum(8, .33, .905, 1.12, top=.43) + box(.16, .20, 0, .66, .38, 0)
                           + box(.10, .16, .665, .80, .31, 0),
    "crucible_low": lambda: drum(8, .28, 0, .30, top=.41) + drum(8, .44, .305, .42) + box(.88, .16, .16, .28),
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
