using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// Part of MARCHTEST: what the march says of somebody who burns or bleeds (SIGHTLINE_MARCHAILS=0 fails), of a wire that turns it round, of a turn in which it hardly gets on, and of a
    /// contact that is over (SIGHTLINE_MARCHTELLS=0 fails).
    static List<string> MarchWordsTest(Func<int, int, Objective, Game> Stage, Action<Game> Alone, Func<Game, (int x, int y), bool> Send, Func<int, Game> Bare, Action<Game> Settle, Action<Game> Look)
    {
        var bad = new List<string>(); void Press(Game g) { g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); Settle(g); Settle(g); }
        static List<(int, int)> At(Game g) => g.MarchSquad.Select(p => (p.X, p.Y)).ToList();
        // ── (v) burning when the order is given: said once, before a step, with what helps; then it goes on without stopping for the same fire, and says once that the next of it brings them down
        foreach (var (hp, medic, hot) in new[] { (9, true, false), (9, false, true), (5, false, false) })
        {
            string at = $"(v) burning, {hp} HP, medic {medic}, in the fire {hot}"; var g = Bare(3); g.SquadConcealed = false; var sq = g.MarchSquad; var u = sq[1]; foreach (var p in sq) { p.Cls = "GUNNER"; p.MaxHp = 12; p.Hp = 12; } u.Hp = hp; u.AddStatus(StatusKind.Burning, 3);
            if (medic) { sq[2].Cls = "CORPSMAN"; sq[2].AbilityCd = 0; sq[2].Rank = 5; } if (hot) g.Grid.Fire[u.X, u.Y] = 3; Look(g); if (!Send(g, (g.Grid.W - 4, 8))) { bad.Add($"{at}: no order, '{g._marchNote}'"); continue; }
            var was = At(g); Press(g); string s = g.MarchNote;
            if (s?.Contains($"{u.Name} BURNS: -{Unit.BurnDamage} HP A TURN, 3 TURNS MORE") != true || g._orders.Count != sq.Count || !g.MarchWaits || !was.SequenceEqual(At(g)) || g.Selected != u) bad.Add($"{at}: at the first press '{s}', {g._orders.Count} orders, {g.Selected?.Name} in hand");
            if (s?.Contains($"{sq[2].Name} CAN PATCH THEM UP") != medic || s?.Contains("HOT GROUND") != hot) bad.Add($"{at}: what to do about it: '{s}'");
            int stops = 0, falls = 0; for (int i = 0; i < 4 && g.Phase == Phase.PlayerTurn && !u.Downed; i++) { int t = g._turnCount; Press(g); if (i == 0 && was.SequenceEqual(At(g))) bad.Add($"{at}: the second press walks nobody, '{g.MarchNote}'"); if (g._orders.Count == 0 && g.MarchNote?.Contains("IS THERE") == true) break; if (g.MarchNote?.Contains("GOES DOWN AS THE NEXT TURN BEGINS") == true) falls++; else if (g._orders.Count == 0 || g.MarchNote?.Contains("HIT") == true) stops++; if (g._orders.Count == 0 && !Send(g, (g.Grid.W - 4, 8))) break; }
            if (stops > 0 || falls != (hp == 5 ? 1 : 0)) bad.Add($"{at}: {stops} more stops, {falls} times that they go down, {u.Hp} HP, '{g.MarchNote}'");
        }
        {   // a medic who cannot get to them this turn is no help
            var g = Bare(3); g.SquadConcealed = false; var sq = g.MarchSquad; foreach (var p in sq) { p.Cls = "GUNNER"; p.MaxHp = p.Hp = 12; } var (u, m) = (sq[1], sq[2]); u.Hp = 8; u.AddStatus(StatusKind.Burning, 3); (m.Cls, m.Rank, m.AbilityCd) = ("CORPSMAN", 5, 0);
            if (g.MedicFor(u) != m) bad.Add("(v) a medic close by is not named"); m.ActionsLeft = 0; if (g.MedicFor(u) != null) bad.Add("(v) a medic without an action is named"); m.ActionsLeft = 2; (m.X, m.Y) = (g.Grid.W - 2, 8); m.SyncPos(); if (g.MedicFor(u) != null) bad.Add("(v) a medic far off is named");
        }
        foreach (var kind in new[] { StatusKind.Burning, StatusKind.Bleed })
        {   // on the way: it stops, as for a contact
            var g = Bare(3); g.SquadConcealed = false; var u = g.MarchSquad[1]; u.Hp = u.MaxHp = 12; Send(g, (g.Grid.W - 4, 8)); Press(g); u.AddStatus(kind, 2); Press(g); string s = g.MarchNote, want = kind == StatusKind.Bleed ? $"{u.Name} BLEEDS: -{Unit.BleedDamage} HP A TILE, 2 TURNS MORE. LET THEM STAND STILL" : $"{u.Name} BURNS: -{Unit.BurnDamage} HP A TURN, 2 TURNS MORE";
            if (g._orders.Count > 0 || s != "MARCH STOPPED: " + want || g.Selected != u) bad.Add($"(v) {kind} on the way: {g._orders.Count} orders, '{s}'");
            if (kind == StatusKind.Burning) { Send(g, (g.Grid.W - 4, 8)); u.Hp--; g.MarchWatch(); if (g._orders.Count > 0 || g.MarchNote?.Contains("IS HIT") != true) bad.Add($"(v) hit while they burn: '{g.MarchNote}'"); }
        }
        {   // two of them, one about to go down: one pause for both, the worse one first and in hand, and the next press walks
            var g = Bare(3); g.SquadConcealed = false; var sq = g.MarchSquad; foreach (var p in sq) { p.Cls = "GUNNER"; p.MaxHp = p.Hp = 12; } sq[2].Hp = 2; sq[1].AddStatus(StatusKind.Burning, 3); sq[2].AddStatus(StatusKind.Burning, 3); Look(g); Send(g, (g.Grid.W - 4, 8)); var was = At(g); Press(g); string s = g.MarchNote;
            if (s?.StartsWith($"{sq[2].Name} BURNS AND GOES DOWN") != true || !s.Contains($"{sq[1].Name} BURNS TOO") || g.Selected != sq[2] || !was.SequenceEqual(At(g))) bad.Add($"(v) two burn: '{s}', {g.Selected?.Name} in hand"); Press(g); if (was.SequenceEqual(At(g))) bad.Add($"(v) two burn: the second press walks nobody, '{g.MarchNote}'");
            // the same on the way: the one it is about is in hand
            g = Bare(3); g.SquadConcealed = false; sq = g.MarchSquad; var u = sq[1]; u.MaxHp = 12; u.Hp = 4; u.AddStatus(StatusKind.Burning, 3); Look(g); Send(g, (g.Grid.W - 4, 8)); Press(g); Press(g); if (u.Hp != 2 || g._orders.Count > 0 || g.MarchNote?.StartsWith($"MARCH STOPPED: {u.Name} BURNS AND GOES DOWN") != true || g.Selected != u) bad.Add($"(v) about to go down: {u.Hp} HP, {g._orders.Count} orders, '{g.MarchNote}', {g.Selected?.Name} in hand");
        }
        // ── (v) the stair they were sent up turns out to be wired: round by another, and said, once, also when the next turn begins
        int wired = 0; for (int seed = 0; seed < 8; seed++)
        {
            string at = $"(v) a wired way, seed{seed}"; var g = Stage(seed, 5, Objective.Steal); Settle(g); Alone(g); var k = g.Known(); var goal = Enumerable.Range(0, k.AW * k.H).Select(n => (x: n % k.AW, y: n / k.AW)).Where(t => k.InBounds(t.x, t.y) && k.FloorAt(t.x) == 2 && k.IsFloor(t.x, t.y) && !g.Neck(k, t.x, t.y)).Skip(10 + seed * 3).First();
            if (!Send(g, goal)) { bad.Add($"{at}: no order, '{g._marchNote}'"); continue; }
            var u = g.MarchSquad[0]; var l = g.Leg(u, g._orders[u].Slot, null, g.Known(), g.Dangers(g.Known()), new HashSet<Unit>(g.Players)); var p = (x: u.X, y: u.Y); (int x, int y, int ox, int oy)? on = null;
            foreach (var t in l.Path) { foreach (var w in g.TowerWays) if (on == null && OnWay(w, p.x, p.y, t.x, t.y)) on = w; p = t; } if (on is not { } wire) continue;
            var by = g.Enemies[0]; var post = Enumerable.Range(0, k.AW * k.H).Select(n => (x: n % k.AW, y: n / k.AW)).Where(t => k.InBounds(t.x, t.y) && k.FloorAt(t.x) == k.FloorAt(wire.x) && g.Grid.IsFloor(t.x, t.y) && Util.TileDist(t.x, t.y, wire.x, wire.y) is > 3 and <= WireReach).DefaultIfEmpty((-1, -1)).Last(); if (post.Item1 < 0) continue;
            (by.Alive, by.Hp, by.MaxHp, by.Cls, by.Wire, by.PodId, by.Alert, by.X, by.Y) = (true, 9, 9, "DOORMAN", (wire.x, wire.y, wire.ox, wire.oy), 77, AlertLevel.Unaware, post.Item1, post.Item2); by.SyncPos(); g._metWire = true;
            g._wiresKnown.Add(wire); if (g.Leg(u, g._orders[u].Slot, null, g.Known(), g.Dangers(g.Known()), new HashSet<Unit>(g.Players)) is not { } round || round.Cost <= l.Cost + 4) continue;       // another way is as near
            string heard = null, next = null; int said = 0; bool stopped = false; int t0 = g._turnCount; g._walkEnd = g._armedAt = -9; g.RequestEndTurn(); string had = null;
            for (int i = 0; i < 6000 && (i < 2 || g._walking || g._anims.Count > 0 || g.Phase == Phase.EnemyTurn); i++) { g.Update(0.05f); Look(g); if (g._walking && g.MarchNote != had) { had = g.MarchNote; if (had?.Contains("LIVE WIRE") == true) { said++; heard = had; } } }
            stopped = g._orders.Count == 0 || g._turnCount == t0; g.Update(0.05f); next = g.MarchNote; if (next?.Contains("LONGER THAN IT LOOKED") == true || g.MarchNoteBad && next != null && heard == null) continue;
            if (!g._orders.Keys.Concat(new[] { u }).Any() || g.MarchSquad.All(q => k.FloorAt(q.X) > 0 && heard == null)) continue;
            wired++; string where = View3D.FloorName(k.FloorAt(wire.x)); if (said != 1 || heard?.StartsWith("LIVE WIRE ON THE ") != true || !heard.Contains($" TO {where}: THE MARCH GOES ROUND BY ")) bad.Add($"{at}: said {said} times, '{heard}'");
            if (!stopped && next != heard) bad.Add($"{at}: when the next turn begins it says '{next}'");
        }
        if (wired < 3) bad.Add($"(v) a wired way: {wired} tried");
        // ── (v) a contact that is out of sight is over, also with another one awake in sight; one that was seen to die is as well
        {
            var g = Bare(1); var e = g.Enemies[0]; var other = g.Enemies[1]; foreach (var q in new[] { e, other }) { q.Alive = true; q.Hp = q.MaxHp = 9; q.PodId = 77; q.Alert = AlertLevel.Unaware; (q.X, q.Y) = (g.Grid.W - 1, q == e ? 2 : 4); q.Scanned = 0; q.SyncPos(); } Look(g);
            if (!Send(g, (16, 8))) bad.Add($"(v) a contact: no order, '{g._marchNote}'"); (e.X, e.Y, e.Scanned) = (12, 2, 9); e.SyncPos(); Look(g); g.MarchWatch(); string first = g.MarchNote; if (first?.Contains("NEW CONTACT") != true) bad.Add($"(v) a contact: '{first}'");
            (e.X, e.Y, e.Scanned) = (g.Grid.W - 1, 2, 0); e.SyncPos(); (other.X, other.Y, other.Alert, other.Scanned) = (12, 4, AlertLevel.Alert, 9); other.SyncPos(); Look(g); string s = g.MarchNote;
            if (g.Spotted(e) || !g.AwakeInSight) bad.Add("(v) a contact: nothing to test"); if (s?.Contains("NEW CONTACT") == true || s?.Contains($"{e.Name} WAS SEEN") != true) bad.Add($"(v) a contact that is gone, beside another one: '{s}'");
            (e.X, e.Y, e.Scanned) = (12, 2, 9); e.SyncPos(); Look(g); e.Hp = 0; g.KillUnit(e); if (g.MarchNote != null) bad.Add($"(v) a contact that was seen to die: '{g.MarchNote}'");
        }
        {   // the one the finale is about has a banner of its own, and the note goes with them all the same
            string was = Environment.GetEnvironmentVariable("SIGHTLINE_NEWCONTACT"); Environment.SetEnvironmentVariable("SIGHTLINE_NEWCONTACT", "1");
            try
            {
                var g = Bare(1); var e = g.Enemies[0]; if (!Send(g, (16, 8))) bad.Add($"(v) the target: no order, '{g._marchNote}'"); (e.Alive, e.Hp, e.MaxHp, e.PodId, e.Alert, e.IsBoss, e.X, e.Y, e.Scanned) = (true, 9, 9, 77, AlertLevel.Alert, true, 12, 2, 9); e.SyncPos(); g._bossSighted = false; Look(g); g.CheckNewContact();
                if (g.BannerText?.StartsWith("TARGET SIGHTED") != true || g._orders.Count > 0) bad.Add($"(v) the target: banner '{g.BannerText}', {g._orders.Count} orders"); e.Hp = 0; g.KillUnit(e); if (g.MarchNote != null) bad.Add($"(v) the target is dead: '{g.MarchNote}'");
            }
            finally { Environment.SetEnvironmentVariable("SIGHTLINE_NEWCONTACT", was); }
        }
        // ── (v) an action left over when the march ends the turn is a reload for an empty gun: nobody stands anywhere else for it, and a gun that is not half empty is left alone
        {
            bool reload0 = MarchReload; int did = 0, asked = 0; var went = new List<string>[2];
            try
            {
                foreach (bool on in new[] { false, true })
                {
                    MarchReload = on; var tale = went[on ? 1 : 0] = new(); did = 0;
                    for (int seed = 0; seed < 6; seed++)
                    {
                        Storeys.Tower = seed % 2 == 0 ? 6 : 0; var g = Stage(seed, 5, Objective.Steal); Settle(g); Alone(g); var sq = g.MarchSquad; var c = g.Known().CostMap(sq[0].X, sq[0].Y, null, out _, 99999); var d = g.Dangers(g.Known());
                        var far = Enumerable.Range(0, g.Grid.AW * g.Grid.H).Select(n => (x: n % g.Grid.AW, y: n / g.Grid.AW)).Where(t => g.Grid.InBounds(t.x, t.y) && g.Grid.FloorAt(t.x) == 2 * ((seed + 1) % 2) && g.Grid.IsFloor(t.x, t.y) && c[t.x, t.y] > 50 && d[t.x, t.y] == 0 && !g.Neck(g.Grid, t.x, t.y)).ToList(); if (far.Count == 0 || !Send(g, far[far.Count / 2])) continue;
                        foreach (var u in sq) u.Ammo = u == sq[^1] ? u.Weapon.Clip / 2 + 1 : u.Weapon.Clip / 2; int left = sq[^1].Ammo;
                        for (int i = 0; i < 3 && g._orders.Count > 0 && g.Phase == Phase.PlayerTurn; i++)
                        {
                            int t = g._turnCount; var ammo = sq.Select(u => u.Ammo).ToList(); Press(g); tale.Add($"{seed} t{g._turnCount}: {string.Join(" ", At(g))}"); var got = sq.Where((u, n) => u.Ammo > ammo[n]).ToList(); did += got.Count; if (on) asked++;
                            if (got.Exists(u => u.Ammo != u.Weapon.Clip) || sq[^1].Ammo != left) bad.Add($"(v) reload, seed{seed}: {string.Join(" ", sq.Select(u => $"{u.Ammo}/{u.Weapon.Clip}"))}");
                            if (got.Count > 0 && !Stats.CombatLog.Any(l => l.Text.Contains($"{got[0].Name}", StringComparison.OrdinalIgnoreCase) && l.Text.Contains("reloaded with the action left over", StringComparison.OrdinalIgnoreCase))) bad.Add($"(v) reload, seed{seed}: {got[0].Name} without a word, '{g.MarchNote}'");
                        }
                    }
                    if (on ? did < 3 : did > 0) bad.Add($"(v) reload {on}: {did} reloads in {asked} turns");
                }
                if (!reload0) bad.Add("(v) reload: switched off"); if (!went[0].SequenceEqual(went[1])) bad.Add($"(v) reload: it costs a tile: {went[0].Zip(went[1]).Where(z => z.First != z.Second).Select(z => $"{z.First} | {z.Second}").FirstOrDefault()}");
            }
            finally { MarchReload = reload0; }
        }
        return bad;
    }
}
