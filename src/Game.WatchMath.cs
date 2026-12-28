using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_WATCHMATH=1: what one watch shot gets against the same soldier's aimed shot at the same hostile, on the same tile. The aimed
    /// one goes through Combat.Resolve, the watch through a real step into view (OnUnitEnteredTile). A table to read, no test.
    public static string WatchMath()
    {
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool vis0 = Vision.Enabled; var boons0 = Combat.RunBoons.ToList(); const int N = 4000;
        var sb = new System.Text.StringBuilder("WATCHMATH: PASS, a shot at a hostile without armor, " + N + " rolls each\n");
        try
        {
            Vision.Enabled = false;
            var g = FixStage(42, 26, Objective.Eliminate, 77, 4); g.Grid = new Grid(); g.SquadConcealed = false; g.Players.RemoveRange(1, g.Players.Count - 1); g.Enemies.RemoveRange(1, g.Enemies.Count - 1);
            var u = g.Players[0]; var e = g.Enemies[0]; Combat.AllUnits = Array.Empty<Unit>(); e.Cls = "GRUNT"; e.Mobility = 6; e.Answer = AnswerKind.None; e.Ups.Clear(); e.Armor = 0;
            void Row(string who, string cls, WeaponKind k, int aim, int dist, int cover, bool moved, bool lane, bool focus, UpId[] ups, params UpId[] squad)
            {
                u.Cls = cls; u.Ups.Clear(); u.Ups.AddRange(ups); u.Aim = aim; u.Weapon = Weapon.Make(k); u.RefreshWeaponMods();
                u.Statuses.Clear(); u.Traits.Clear(); u.Wound = 0; (u.X, u.Y) = (10, 12); (e.X, e.Y) = (10 + dist, 12); u.SyncPos(); e.SyncPos(); g.Grid.Tiles[9 + dist, 12] = cover == 0 ? TileType.Floor : TileType.LowCover;
                Combat.RefreshRunBoons(squad.Select(id => (Boon)(id - UpIds.BoonBase)));
                foreach (bool watch in new[] { false, true })
                {
                    int hit = 0, crit = 0, dmg = 0, k10 = 0, k15 = 0, big = 0, pc = 0, ph = 0, lo = 99, hi = 0;
                    for (int i = 0; i < N; i++)
                    {
                        e.Hp = e.MaxHp = 60; e.Alert = AlertLevel.Alert; e.Statuses.Clear(); e.Pinned = 0; e.Hunkered = false; u.Hp = u.MaxHp; u.Ammo = 3; u.ConsecutiveMisses = 0; u.MovedThisTurn = moved; u.ReactedThisTurn = false; u.OnOverwatch = false; ShotResult r;
                        if (!watch) r = Combat.Resolve(g.Grid, u, e);
                        else
                        {
                            SetWatch(u); u.LaneAim = lane; u.OwFocused = focus || lane; (u.OwDirX, u.OwDirY) = (1, 0); g._anims.Clear(); g.OnUnitEnteredTile(e);
                            if (g._anims.OfType<ShotAnim>().FirstOrDefault() is not { } s) continue; r = s.Res;
                        }
                        ph = r.Rolled; pc = r.Odds.CritChance; if (r.Hit) hit++; if (r.Crit) { crit++; lo = Math.Min(lo, r.Damage); hi = Math.Max(hi, r.Damage); } if (!r.Hit) continue;
                        dmg += r.Damage; if (r.Damage >= 10) k10++; if (r.Damage >= 15) k15++; if (r.Damage >= 12) big++;
                    }
                    g._anims.Clear(); u.OnOverwatch = false; u.ReactedThisTurn = false;
                    sb.AppendLine($"  {who,-34} at {dist,2} cover {cover}  {(watch ? lane ? "KILL LANE" : focus ? "lane " : "wide " : "aimed"),-9} hit {ph,3}% crit {pc,3}%  damage {(float)dmg / N,5:0.0} a shot, a crit {(hi == 0 ? "-" : $"{lo}-{hi}"),-6} 12+ {100f * big / N,3:0}%  kills 10 HP {100f * k10 / N,3:0}%, 15 HP {100f * k15 / N,3:0}%");
                }
                g.Grid.Tiles[9 + dist, 12] = TileType.Floor;
            }
            var none = Array.Empty<UpId>(); var nox4 = new[] { UpId.Bipod, UpId.Sentinel }; var nox6 = new[] { UpId.Bipod, UpId.Sentinel, UpId.KillLane, UpId.Hardened, UpId.Scope, UpId.Marksman };
            foreach (int c in new[] { 0, 1 }) Row("ASSAULT, rifle, nothing", "ASSAULT", WeaponKind.Rifle, 70, 7, c, true, false, false, none);
            Row("ASSAULT, rifle, nothing", "ASSAULT", WeaponKind.Rifle, 70, 7, 0, true, false, true, none);
            Row("SHARPSHOOTER, nothing", "SHARPSHOOTER", WeaponKind.Sniper, 72, 9, 0, true, false, false, none);
            Row("+ FERVOR", "SHARPSHOOTER", WeaponKind.Sniper, 72, 9, 0, true, false, false, none, UpId.Fervor);
            Row("+ SENTINEL", "SHARPSHOOTER", WeaponKind.Sniper, 72, 9, 0, true, false, false, new[] { UpId.Sentinel });
            Row("+ SENTINEL + FERVOR", "SHARPSHOOTER", WeaponKind.Sniper, 72, 9, 0, true, false, false, new[] { UpId.Sentinel }, UpId.Fervor);
            Row("NOX M4", "SHARPSHOOTER", WeaponKind.Sniper, 72, 9, 0, true, false, false, nox4, UpId.Scavenger, UpId.Fervor, UpId.Reclaimer);
            foreach (int c in new[] { 0, 1 }) Row("NOX M6, a WATCH specialist", "SHARPSHOOTER", WeaponKind.Sniper, 72, 9, c, true, false, false, nox6, UpId.Scavenger, UpId.Fervor, UpId.Reclaimer);
            Row("NOX M6, a WATCH specialist", "SHARPSHOOTER", WeaponKind.Sniper, 72, 6, 0, true, false, false, nox6, UpId.Scavenger, UpId.Fervor, UpId.Reclaimer);
            Row("NOX M6, a WATCH specialist", "SHARPSHOOTER", WeaponKind.Sniper, 72, 9, 1, true, true, false, nox6, UpId.Scavenger, UpId.Fervor, UpId.Reclaimer);
            Row("KILL specialist (EXE, HP, mods)", "SHARPSHOOTER", WeaponKind.Sniper, 72, 9, 0, true, false, false, new[] { UpId.HollowPoint, UpId.Headhunter, UpId.Pierce, UpId.Executioner });
        }
        finally { Combat.RefreshRunBoons(boons0); Combat.AllUnits = Array.Empty<Unit>(); Vision.Enabled = vis0; Cfg.SetBoard(w0, h0, t0); }
        return sb.ToString().TrimEnd();
    }
}
