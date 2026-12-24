using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Sightline;

public partial class Game
{
    /// The worst moment for words on the board, staged: a melee of eight on eight adjacent tiles, a crit kill
    /// that breaks its pod, PACK HUNT paying three soldiers at once, a soldier vanishing, every kind of tag and
    /// status. WORDTEST measures it; SIGHTLINE_WORDSHOT=<frames before the picture>[:<zoom>] photographs it.
    public Unit[] DebugWords(int cx = -1, int cy = -1)
    {
        if (cx < 0) (cx, cy) = (Grid.W / 2 - 1, Grid.H / 2);
        for (int x = cx - 4; x <= cx + 6; x++) for (int y = cy - 3; y <= cy + 4; y++)
        {
            if (!Grid.InBounds(x, y)) continue;
            Grid.Tiles[x, y] = TileType.Floor; if (Grid.Ground != null) Grid.Ground[x, y] = GroundKind.None;
        }
        var s = Players.Where(p => p.Alive && !p.IsVip).Take(4).ToList(); var f = Enemies.Where(e => e.Alive).Take(4).ToList();
        while (f.Count < 4) { var e = f[0].Ghost(); e.Name = "EXTRA " + f.Count; f.Add(e); Enemies.Add(e); }
        foreach (var e in Enemies) if (!f.Contains(e)) { e.X = Grid.W - 1; e.Y = 0; e.SyncPos(); }
        void Put(Unit u, int x, int y) { u.X = cx + x; u.Y = cy + y; u.SyncPos(); u.Statuses.Clear(); }
        Put(s[0], 0, 0); Put(s[1], 0, 1); Put(s[2], -1, 0); if (s.Count > 3) Put(s[3], -1, 1);
        Put(f[0], 1, 0); Put(f[1], 2, 0); Put(f[2], 1, 1); Put(f[3], 2, 1);
        foreach (var e in f) { e.Alert = AlertLevel.Alert; e.MaxHp = Math.Max(e.MaxHp, 9); e.Hp = 5; }
        Selected = s[0]; s[0].Shadowed = 2; s[1].OnOverwatch = s[1].DugIn = s[1].Hunkered = true; s[2].Fury = 2;
        if (s.Count > 3) { s[3].Downed = true; s[3].DownedTurns = 2; s[3].Hp = 1; }
        f[0].Alive = false; f[0].Hp = 0;
        f[1].Routed = 2; f[1].AddStatus(StatusKind.Burning, 2); f[1].Pinned = 1; f[1].Suppress = 1;
        f[2].OnOverwatch = true; f[2].Suppress = 1; f[2].Scanned = 2; f[2].Marked = true;
        f[3].AddStatus(StatusKind.Bleed, 2); f[3].AddStatus(StatusKind.Stun, 2); f[3].Hunkered = true;
        Vision.Refresh(Grid, Players); RefreshContacts(); RecomputeMoveCost();
        DebugWordsPop(s, f);
        return s.Concat(f).ToArray();
    }

    /// What PopText was asked for, and whether it is the outcome of a shot (WORDTEST reads it).
    public static readonly List<(string text, bool outcome)> WordsSaid = new();

    void DebugWordsPop(List<Unit> s, List<Unit> f)
    {
        void Say(Unit u, float up, string text, Raylib_cs.Color c, float size, bool outcome = false)
        { WordsSaid.Add((text, outcome)); Fx.PopText(u.Pos + new Vector2(0, -up), text, c, size, outcome); }
        WordsSaid.Clear(); Fx.Texts.Clear();
        foreach (var m in new[] { s[0], s[1], s[2] }) Say(m, 48, "PACK HUNT +1 ACTION", Pal.VipGold, 20f);
        Say(f[0], 48, "WILDFIRE", Pal.VipGold, 20f);
        Say(f[0], 26, "CRIT 10", Pal.Accent, 36f, true);
        Say(f[0], 10, "DOWN", Pal.Foe, 22f, true);
        Say(f[1], 34, "BROKEN", Pal.Good, 20f);
        Say(f[1], 44, "PINNED", Pal.Good, 16f);
        Say(f[2], 26, "4", Pal.Txt, 26f, true);
        Say(f[2], 30, "STAGGERED", Pal.Good, 20f);
        Say(f[3], 26, "MISS", Pal.TxtDim, 24f, true);
        Say(s[0], 48, "VANISH", Pal.VipGold, 20f);
    }
    /// A second later in the same moment: more of the same on the same people.
    public void DebugWordsMore(Unit[] who)
    {
        void Say(Unit u, string text, Raylib_cs.Color c, float size) { WordsSaid.Add((text, true)); Fx.PopText(u.Pos + new Vector2(0, -26), text, c, size, true); }
        Say(who[^2], "4", Pal.Txt, 26f); Say(who[1], "CRIT 6", Pal.Accent, 32f);
    }
}
