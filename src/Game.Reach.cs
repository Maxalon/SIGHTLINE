using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

// HOW FAR A ROUND GOES THROUGH. PIERCE and CERTAIN SHOT go through one wall, the second stops them; and a hostile the squad does not see lands no critical hit.
public partial class Game
{
    /// The wall that stops a PIERCE or a CERTAIN SHOT: the second. SIGHTLINE_WALLSTOP=0: none does.
    public static int WallStop = 2;
    /// SIGHTLINE_DARKCRIT=0: a shot from out of sight can be a critical hit.
    public static bool DarkCrit = true;

    /// On the squad's picture at this moment, scan layer or not: the rule behind Vision.Shows, without waiting for the picture to be drawn.
    bool SeesNow(Unit e) => e.Scanned > 0 || _bumped.Contains(e) || SquadSeesTile(e.X, e.Y);

    /// A hostile's shot. Ordered by one the squad does not see, it is no critical hit.
    ShotResult FoeShot(Unit e, Unit at, int aimMod = 0)
    {
        bool dark = e.Team == Team.Enemy && !SeesNow(e); e.Dark = dark && DarkCrit;
        try { var r = Combat.Resolve(Grid, e, at, aimMod); r.Dark = dark; return r; } finally { e.Dark = false; }
    }

    /// The surface tile a round from `u` to (tx,ty) passes over after `r` tiles.
    (int x, int y) UnderRound(Unit u, int tx, int ty, Vector2 d, float r) =>
        Grid.Under((int)MathF.Round(u.WX + d.X * r), (int)MathF.Round(u.Y + d.Y * r), Grid.Levels ? (int)(LineLevel(u, tx, ty, r) / Storeys.LevelsPerFloor) : Grid.FloorAt(u.X));

    /// How far along the line each wall stands that a straight round from `u` towards (tx,ty) goes through within `upTo` tiles. A wall is one of a house or a run of high blocks the round does not pass over; smoke is none.
    List<float> WallsAt(Unit u, int tx, int ty, float upTo)
    {
        var l = new List<float>(); var d = new Vector2(Atlas.Dx(u.X, tx), ty - u.Y); if (d.LengthSquared() < 0.01f) return l;
        d = Vector2.Normalize(d); var at = (x: u.X, y: u.Y); bool block = false;
        bool Shut((int x, int y) a, (int x, int y) b) => Grid.InBounds(a.x, a.y) && Grid.InBounds(b.x, b.y) && Grid.EdgeStopsSight(a.x, a.y, b.x, b.y);
        for (float r = 0.25f; r <= upTo; r += 0.25f)
        {
            var to = UnderRound(u, tx, ty, d, r);
            if (to == at) continue;
            if (!Grid.InBounds(to.x, to.y)) break;
            bool wall = false;
            if (Grid.FloorAt(to.x) == Grid.FloorAt(at.x))
                wall = to.x != at.x && to.y != at.y ? (Shut(at, (to.x, at.y)) || Shut((to.x, at.y), to)) && (Shut(at, (at.x, to.y)) || Shut((at.x, to.y), to)) : Shut(at, to);
            else if (Edges.Enabled && Grid.AnyEdges && Math.Abs(Atlas.Dx(at.x, to.x)) + Math.Abs(to.y - at.y) == 1) wall = Edges.BlocksSight(Grid.RimEdge(at.x, at.y, to.x, to.y));
            bool now = Grid.Tiles[to.x, to.y] == TileType.HighCover && (!Grid.Levels || LineLevel(u, tx, ty, r) < Grid.LevelAt(to.x, to.y) + 2);
            if (wall || now && !block) l.Add(r);
            block = now; at = to;
        }
        return l;
    }
    int WallsTo(Unit u, Unit e) => Grid.CanSee(u.X, u.Y, e.X, e.Y) ? 0 : WallsAt(u, e.X, e.Y, Util.TileDist(u.X, u.Y, e.X, e.Y) + 0.5f).Count;
    /// Where the wall that stops it stands on the line, in tiles; null when none does. Never short of a target in plain sight.
    float? WallEnd(Unit u, int tx, int ty)
    {
        if (WallStop <= 0) return null;
        float to = Util.TileDist(u.X, u.Y, tx, ty); var l = WallsAt(u, tx, ty, u.Weapon.MaxRange); if (Grid.CanSee(u.X, u.Y, tx, ty)) l.RemoveAll(r => r <= to);
        return l.Count >= WallStop ? l[WallStop - 1] : null;
    }
    bool GoesThroughTo(Unit u, Unit e) => WallStop <= 0 || WallsTo(u, e) < WallStop;
    /// Hostiles in sight who stand on a PIERCE's line and behind the wall that stops it.
    IEnumerable<Unit> PastTheWall(Unit u, int tx, int ty) => InLine(u, tx, ty).Where(e => Vision.Shows(e) && !GoesThroughTo(u, e));

    /// While a PIERCE is in hand and its line runs over ground nobody sees: whoever stands there is hit as well. It says so whether anybody is there or not.
    public string LineNote()
    {
        if (!Armed("pierce") || !TgtOk || !Vision.Enabled || Selected is not { } u) return null;
        var d = Vector2.Normalize(new Vector2(Atlas.Dx(u.X, TgtX), TgtY - u.Y) + new Vector2(0.0001f, 0)); float end = LineEnd(u, TgtX, TgtY);
        for (float r = 0.5f; r <= end; r += 0.5f)
            if (UnderRound(u, TgtX, TgtY, d, r) is var (x, y) && Grid.InBounds(x, y) && Vision.At(x, y) != Vision.Visible) return "PART OF THE LINE IS OUT OF SIGHT: WHOEVER STANDS THERE IS HIT TOO";
        return null;
    }
}
