using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_BOSSTEST: what a boss is made of (src/Bosses.cs).
    /// Red with SIGHTLINE_BOSSNERVE=0.
    public static string BossSelfTest()
    {
        var fails = new List<string>();
        void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled; int down0 = Combat.ArmorCap;
        Game g = null;
        Unit Man(string cls, int x, int y, Team team, int hp, WeaponKind w = WeaponKind.Rifle)
        {
            var u = new Unit { Name = cls[..3] + (g.Players.Count + g.Enemies.Count), Cls = cls, Team = team, X = x, Y = y, Hp = hp, MaxHp = hp, Aim = 75, Mobility = 6, Weapon = Weapon.Make(w), PodId = team == Team.Enemy ? 1 : -1, Alert = AlertLevel.Alert };
            u.Ammo = u.Weapon.Clip; u.SyncPos(); u.BeginTurn(); (team == Team.Enemy ? g.Enemies : g.Players).Add(u); return u;
        }
        void Scene()
        {
            Vision.Enabled = false; Util.Reseed(3434);
            g = new Game { NoPersist = true }; g.StartMission(3);
            g._anims.Clear(); g.Players.Clear(); g.Enemies.Clear(); g.EvacZone.Clear(); g.Objective = Objective.Eliminate; g.Vip = null; g.TutStep = -1; g._tutPending = false; g.SquadConcealed = false; g.CachePresent = false;
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.CoverHp[x, y] = 0; g.Grid.Height[x, y] = 0; g.Grid.Barrel[x, y] = false; g.Grid.Fire[x, y] = 0; g.Grid.Smoke[x, y] = 0; }
            g.Grid.ClearGround(); g.Grid.ClearLevels(); g.Grid.ClearEdges(); g.Phase = Phase.PlayerTurn; Combat.AllUnits = new Both(g);
        }
        try
        {
            BoardCurve = false; Cfg.SetBoard(18, 11, Cfg.HomeTile);
            // (A) the pod breaks, its boss does not, and nobody is told that the next kill would do it
            foreach (string lead in new[] { "ELITE", "GRUNT" })
            {
                Scene(); Man("ASSAULT", 3, 5, Team.Player, 9); var boss = Man(lead, 10, 5, Team.Enemy, 30, WeaponKind.Lmg); var a = Man("GRUNT", 11, 5, Team.Enemy, 6); var b = Man("GRUNT", 11, 6, Team.Enemy, 6);
                g.DebugPodOrig(1, 3); bool elite = lead == "ELITE";
                g.KillUnit(a); a.Hp = 0;
                Is(g.PodWavering(boss) == !elite && g.PodWavering(b), $"A:{lead} wavers {g.PodWavering(boss)}, its mate {g.PodWavering(b)}");
                g.KillUnit(b); b.Hp = 0;
                Is(boss.Routed > 0 == !elite, $"A:{lead} alone, broken for {boss.Routed}");
                Scene(); Man("ASSAULT", 3, 5, Team.Player, 9); boss = Man(lead, 10, 5, Team.Enemy, 30, WeaponKind.Lmg); a = Man("GRUNT", 11, 5, Team.Enemy, 6); b = Man("GRUNT", 11, 6, Team.Enemy, 6);
                g.DebugPodOrig(1, 4); g.KillUnit(a); Is(b.Routed > 0 && boss.Routed > 0 == !elite, $"A:{lead} with a mate left, {boss.Routed} and {b.Routed}");
            }
            // (E) the card says it
            {
                Scene(); var boss = Man("ELITE", 8, 5, Team.Enemy, 30, WeaponKind.Lmg); string says = g.BodyLine(boss) ?? "";
                Is(says.Contains("never breaks"), "E:the card says '" + says + "'"); Is(g.BodyLine(Man("GRUNT", 9, 5, Team.Enemy, 6)) == null, "E:a grunt's card");
            }
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); }
        finally { BoardCurve = curve0; Vision.Enabled = vis0; Combat.ArmorCap = down0; Combat.PrepFaction = Combat.MissionFaction = Faction.None; Cfg.SetBoard(w0, h0, t0); }
        return fails.Count == 0 ? "BOSSTEST: PASS (a boss stays when its pod breaks)"
            : "BOSSTEST: FAIL " + string.Join(" | ", fails.Take(8));
    }
}
