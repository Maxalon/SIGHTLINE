using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_TOLDTEST: what the game says before and after the fact is what happens. A clump that can be fragged, a frag beside barrels, a boss's HP,
    /// the next wave, the last shot, the debrief, and a few cards that said something untrue.
    public static string ToldSelfTest()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled; string tally = "";
        Game g = null;
        Unit Man(Team team, int x, int y, int hp = 30, string cls = "GRUNT")
        {
            var u = new Unit { Name = (team == Team.Enemy ? "F" + g.Enemies.Count : "P" + g.Players.Count), Cls = cls, Team = team, X = x, Y = y, Hp = hp, MaxHp = hp, Aim = 65, Mobility = 4, Weapon = Weapon.Make(WeaponKind.Rifle), PodId = team == Team.Enemy ? 1 : -1, Alert = AlertLevel.Alert };
            u.Ammo = u.Weapon.Clip; u.SyncPos(); u.BeginTurn(); u.Grenades = 0; (team == Team.Enemy ? g.Enemies : g.Players).Add(u); return u;
        }
        void Scene()
        {
            Vision.Enabled = false; g = new Game { NoPersist = true }; g.StartMission(3); g.ResetEnemyKnowledge();
            g._anims.Clear(); g.Players.Clear(); g.Enemies.Clear(); g.EvacZone.Clear(); g.Objective = Objective.Eliminate; g.Vip = null; g.Hvt = null; g.TutStep = -1; g._tutPending = false; g.SquadConcealed = false; g.CachePresent = false;
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.CoverHp[x, y] = 0; g.Grid.Height[x, y] = 0; g.Grid.Barrel[x, y] = false; g.Grid.Fire[x, y] = 0; g.Grid.Smoke[x, y] = 0; }
            g.Grid.ClearGround(); g.Grid.ClearLevels(); g.Grid.ClearEdges(); Combat.MissionFaction = Faction.None; g._run.Doctrines.Clear(); Combat.RefreshRunBoons(g._run.ActiveBoons);
            g.Phase = Phase.PlayerTurn; Combat.AllUnits = new Both(g);
        }
        void Play() { for (int i = 0; i < 6000 && g._anims.Count > 0; i++) { var a = g._anims[0]; if (!a.Started) { a.Started = true; a.OnStart(g); } if (a.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == a) g._anims.RemoveAt(0); } g._anims.Clear(); }
        try
        {
            BoardCurve = false; Cfg.SetBoard(18, 11, Cfg.HomeTile); Util.Reseed(3901);
            // (A) a clump
            {
                Scene(); var u = Man(Team.Player, 3, 5); var by = Man(Team.Player, 5, 5); var e = Man(Team.Enemy, 13, 5); e.Name = "BULWARK"; g.Selected = u;
                string At(int x, int y) { g._threatSig++; return g.ClumpWord(u, x, y); }
                Must(At(4, 5) == null, $"A: no frag, and still '{At(4, 5)}'"); e.Grenades = 1;
                Must(At(4, 5)?.Contains("2 TOGETHER") == true && At(4, 5).Contains("BULWARK"), $"A: beside a mate: '{At(4, 5)}'");
                Must(At(2, 5) == null, $"A: two tiles off: '{At(2, 5)}'");
                e.X = 17; Must(At(4, 5) == null, "A: out of reach of a move and a throw"); e.X = 13;
                e.Alert = AlertLevel.Unaware; Must(At(4, 5) == null, "A: a sleeper throws"); e.Alert = AlertLevel.Alert;
                by.Downed = true; Must(At(4, 5) == null, "A: thrown at a body"); by.Downed = false;
                var own = Man(Team.Enemy, 5, 4); Must(At(4, 5)?.Contains("BULWARK") != true, "A: it throws at its own"); own.Alive = false;
                var third = Man(Team.Player, 4, 6); Must(At(4, 5)?.Contains("3 TOGETHER") == true, $"A: three: '{At(4, 5)}'"); third.Alive = false;
                Vision.Enabled = true; Vision.Tile = new byte[Cfg.GridW, Cfg.GridH]; Must(At(4, 5) == null, "A: it tells of somebody nobody sees"); Vision.Enabled = false;
                e.Grenades = 0; e.HasSiege = true; Must(At(4, 5)?.Contains("strike") == true, $"A: a strike: '{At(4, 5)}'");
                Must(FragLine(e) == null, "A: a card for no frag"); e.Grenades = 1; Must(FragLine(e)?.Contains("a frag") == true, "A: the carrier's card");
            }
            // and nobody who stood alone, by the card, is hit together with a mate by the hostiles' own plan
            {
                int threw = 0, warned = 0, idle = 0;
                for (int n = 0; n < 400; n++)
                {
                    Scene(); for (int i = 0; i < 26; i++) g.Grid.Tiles[Util.RandInt(0, 17), Util.RandInt(0, 10)] = Util.RandInt(0, 1) == 0 ? TileType.HighCover : TileType.LowCover;
                    (int x, int y) Free(int x0, int x1) { int x, y; do (x, y) = (Util.RandInt(x0, x1), Util.RandInt(1, 9)); while (!g.Grid.IsFloor(x, y) || g.UnitAt(x, y) != null); return (x, y); }
                    for (int i = 0; i < 3; i++) { var t = Free(3, 7); Man(Team.Player, t.x, t.y, 9); }
                    var f = Free(9, 16); var e = Man(Team.Enemy, f.x, f.y); e.Grenades = 1; g.RefreshCombatRoster(); Combat.AllUnits = new Both(g);
                    var said = g.Players.Where(p => { g._threatSig = n * 10 + g.Players.IndexOf(p) + 1; return g.ClumpWord(p, p.X, p.Y) != null; }).ToList(); if (said.Count > 0) warned++;
                    // a plan that walks with both actions has none left to throw with (Game.cs asks for one)
                    var plan = Ai.Plan(g, e, null); if (!plan.Grenade || plan.MoveActions >= e.ActionsLeft) { if (said.Count > 0) idle++; continue; }
                    var hit = g.Players.Where(p => g.Grid.Near(plan.GrenX, plan.GrenY, p.X, p.Y, GrenadeAnim.Radius)).ToList(); if (hit.Count < 2) continue;
                    threw++; Must(hit.All(said.Contains), $"A: board {n}: a frag at {hit.Count} together and no word of it");
                }
                Must(threw > 20, $"A: only {threw} throws to judge by"); tally = $"400 boards: {warned} warned, {threw} thrown at two or more, all of them warned; {idle} warned and not thrown";
            }
            // (B) a frag beside barrels: the word is what happens
            {
                int chains = 0;
                for (int n = 0; n < 60; n++)
                {
                    Scene(); var u = Man(Team.Player, 5, 5, 9); u.Grenades = 1; g.Selected = u; u.Ups.Clear();
                    var near = Man(Team.Enemy, 10, 5, 60); var far = Man(Team.Enemy, 12, 5, 60); var mate = Man(Team.Player, 12, 4, 60); mate.MaxHp = 90;
                    g.Grid.Barrel[11, 5] = true; if (n % 2 == 1) g.Grid.Barrel[12, 6] = true;
                    var row = VerbRow("grenade"); var say = row.Marks(g, u, 10, 5).ToDictionary(m => m.who, m => m.say); var hp = say.Keys.ToDictionary(p => p, p => p.Hp);
                    Must(say.ContainsKey(far) && say.ContainsKey(mate), "B: whom only the barrel reaches is not marked"); if (!say.ContainsKey(far)) break;
                    g.ArmVerb("grenade"); g.AimVerbAt(10, 5, true); Must(row.Hint(g, u) is { Length: > 20 and <= 92 } h && h.Contains("barrel"), $"B: the hint says '{row.Hint(g, u)}'"); g.ClearModes();
                    g.IssueGrenade(10, 5); Play();
                    foreach (var (p, s) in say)
                    {
                        int took = hp[p] - p.Hp; var num = s.Split(' ')[0].Split('-').Select(int.Parse).ToArray(); if (s.Contains("2 BARRELS")) chains++;
                        Must(took >= num[0] && took <= num[^1], $"B: throw {n}: '{s}' and it took {took}");
                    }
                }
                Must(chains > 0, "B: no chain of barrels in the test");
                Scene(); var b = Man(Team.Player, 5, 5); b.Grenades = 1; g.Selected = b; Man(Team.Enemy, 9, 5); g.ArmVerb("grenade"); g.AimVerbAt(9, 5, true);
                Must(!g.Arming.Hint(g, b).Contains("LOUD"), "B: loud where nobody listens"); g.SquadConcealed = true; Must(g.Arming.Hint(g, b) is { Length: <= 92 } q && q.Contains("LOUD"), $"B: a hidden squad is not told that a frag is loud: '{g.Arming.Hint(g, b)}'"); g.SquadConcealed = false;
            }
            // (C) a boss's HP is a number
            Scene(); { var boss = Man(Team.Enemy, 9, 5, 36, "ELITE"); boss.Hp = 24; Must(Hud.BossHp(boss) == "24/36 HP" && Hud.BossHp(Man(Team.Enemy, 9, 6)) == null, $"C: '{Hud.BossHp(boss)}'"); }
            {
                Scene(); var foe = Man(Team.Enemy, 9, 5, 14); var own = Man(Team.Player, 5, 5, 5);
                foreach (var (lo, hi, who, row, want) in new[] { (5, 7, foe, true, "5-7 OF 14 HP"), (5, 7, foe, false, "5-7 OF 14 HP"), (12, 16, foe, false, "12-16 OF 14 HP"), (14, 18, foe, true, "14-18: DIES"), (18, 18, foe, false, "18 DAMAGE: DIES"), (5, 7, own, false, "5-7 DAMAGE: GOES DOWN") })
                    Must(Against(lo, hi, who, row) == want, $"C: '{Against(lo, hi, who, row)}', want '{want}'");
            }
            // (C2) whom they shoot at together. The word in the squad's turn is the pick of the hostiles' own sum, made of what the squad sees
            {
                int said = 0;
                for (int n = 0; n < 200; n++)
                {
                    Scene(); for (int i = 0; i < 20; i++) g.Grid.Tiles[Util.RandInt(0, 17), Util.RandInt(0, 10)] = Util.RandInt(0, 1) == 0 ? TileType.HighCover : TileType.LowCover;
                    (int x, int y) Free(int x0, int x1) { int x, y; do (x, y) = (Util.RandInt(x0, x1), Util.RandInt(1, 9)); while (!g.Grid.IsFloor(x, y) || g.UnitAt(x, y) != null); return (x, y); }
                    for (int i = 0; i < 4; i++) { var t = Free(2, 7); Man(Team.Player, t.x, t.y, 9).Hp = Util.RandInt(2, 9); }
                    for (int i = 0; i < 3; i++) { var t = Free(9, 15); Man(Team.Enemy, t.x, t.y); }
                    g.RefreshCombatRoster(); Combat.AllUnits = new Both(g); g._aiUnits = g.Enemies.ToList(); g._aiIdx = -1;
                    var first = g.FirstPick(out int guns); var word = g.Players.Where(p => g.FocusWord(p) != null).ToList(); g.PlanEnemySquad();
                    if (first != null) Must(first == g.EnemyFocus, $"C2: board {n}: {first.Name} on the board, {g.EnemyFocus?.Name} in their plan");
                    Must(word.Count == (guns >= LikelyGuns ? 1 : 0) && (word.Count == 0 || word[0] == first), $"C2: board {n}: {word.Count} words at {guns} guns"); said += word.Count;
                }
                Must(said > 50, $"C2: only {said} words to judge by");
                Scene(); var a = Man(Team.Player, 5, 5); Man(Team.Player, 5, 9); var e1 = Man(Team.Enemy, 9, 5); var e2 = Man(Team.Enemy, 9, 6); a.Hp = 9; Must(g.FocusWord(a) == "LIKELY TARGET", $"C2: two guns on a hurt soldier: '{g.FocusWord(a)}'");
                g.SquadConcealed = true; Must(g.FocusWord(a) == null, "C2: a hidden squad is a target"); g.SquadConcealed = false; e2.Alive = false; Must(g.FocusWord(a) == null, "C2: one gun is no focus"); e2.Alive = true;
                Vision.Enabled = true; Vision.Tile = new byte[Cfg.GridW, Cfg.GridH]; Vision.Stamp++; Must(g.FocusWord(a) == null, "C2: it tells of guns nobody sees"); Vision.Enabled = false;
                g.Phase = Phase.EnemyTurn; g.FiredAt(e1, a); g.FiredAt(e1, a); Must(g.FocusWord(a) == null, "C2: two shots of one hostile are called focus fire"); g.FiredAt(e2, a); Must(g.FocusWord(a) == "FOCUS FIRE" && g.FocusWord(g.Players[1]) == null, $"C2: two shot at one: '{g.FocusWord(a)}'");
                g._firedAt.Clear(); g.FiredAt(e1, a); g.IntentUnit = e2; g.IntentPlan = new EnemyPlan { ShootTarget = a }; Must(g.FocusWord(a) == "FOCUS FIRE", "C2: a second one aims, and no word"); g.IntentUnit = null; g.IntentPlan = null;
            }
            // (C3) the HEAT card: every rung a row of its own
            {
                Scene(); g._run.HeatLevel = 8; var pin = Hud.MousePin; var ink = new List<(string, float)>();
                try
                {
                    for (int i = 0; i < 2; i++) { ink.Clear(); Hud.Cards.Clear(); Cfg.CaptureText = i == 1 ? ink : null; Raylib_cs.Raylib.BeginDrawing(); g.DrawHudLayer(); Raylib_cs.Raylib.EndDrawing(); Cfg.CaptureText = null; Hud.MousePin = Hud.HeatPill.Position + Hud.HeatPill.Size / 2; }
                    var rungs = Sightline.Heat.Active(8).ToList(); Must(rungs.Count >= 8 && rungs.All(h => ink.Exists(t => t.Item1 == h.Name)), $"C3: rungs without a row: {string.Join(", ", rungs.Where(h => !ink.Exists(t => t.Item1 == h.Name)).Select(h => h.Name))}");
                }
                finally { Cfg.CaptureText = null; Hud.MousePin = pin; }
            }
            // (D) DEFEND: the turn a wave is due, and the turn after the last
            {
                Scene(); g.Objective = Objective.Defend; g.HoldZone.Clear();
                for (int t = 1; t <= DefendTurns; t++)
                {
                    g._turnCount = t; var w = g.WaveHud; int due = Enumerable.Range(t, 12).FirstOrDefault(g.DefendWaveTurn);
                    Must(w != null && (t == DefendTurns ? w.Value.say.Contains("LAST ROUND") : due == t ? w.Value is { now: true, say: var a } && a.StartsWith("WAVE LANDS") : due > 0 ? w.Value.say.Contains($"TURN {due} ENDS") && !w.Value.now : false), $"D: turn {t} says '{w?.say}', a wave is due as turn {due} ends");
                }
                Must(g.ZoneRule.Contains($"turn {DefendTurns} counts too") && g.ZoneRule.Contains("turns 3, 5, 7 end"), $"D: the objective's card: '{g.ZoneRule}'");
                g._turnCount = 3; g.MaybeWaveTelegraph(); Must(g.BannerSub.Contains(FirstWave > 0 ? "takes positions" : "acts at once"), $"D: the first wave's banner: '{g.BannerSub}'"); g._turnCount = 5; g.MaybeWaveTelegraph(); Must(g.BannerSub.Contains("acts at once"), $"D: the banner: '{g.BannerSub}'"); g.Objective = Objective.Eliminate; Must(g.WaveHud == null, "D: waves on ELIMINATE");
            }
            // (E) the last shot while somebody could still be patched up
            {
                Scene(); var med = Man(Team.Player, 5, 5, 9, "CORPSMAN"); med.Rank = 3; var low = Man(Team.Player, 6, 5, 9); low.Hp = 4; var last = Man(Team.Enemy, 9, 5, 3);
                Must(g.LastShotCost(last, 5) == $"{low.Name} GOES HOME WOUNDED", $"E: '{g.LastShotCost(last, 5)}'"); Must(g.LastShotCost(last, 2) == null, "E: a shot that cannot kill");
                low.Hp = 5; Must(g.LastShotCost(last, 5) == null, "E: over half is no wound"); low.Hp = 4; med.Cls = "RANGER"; Must(g.LastShotCost(last, 5) == null, "E: nobody can help"); med.Cls = "CORPSMAN";
                Man(Team.Enemy, 12, 5); Must(g.LastShotCost(last, 5) == null, "E: it is not the last one");
            }
            // (F) cards
            {
                {   // whoever was treated is not still wounded; FIELD STORES does not promise a second frag
                    var run = new Run(); run.Start(); var w = run.Squad[0]; run.Report.Clear(); run.Report.Add($"{w.Name} benched -- recovering ({Wounds.InWords(2)})"); w.Benched = true; w.Wound = 2; bool said = Hud.ReportRows(run).Any(r => r.Contains("still WOUNDED (needs")); w.Wound = 0;
                    Must(said && !Hud.ReportRows(run).Any(r => r.Contains("WOUNDED")), $"F: treated, and the debrief says '{string.Join(" / ", Hud.ReportRows(run))}'");
                    Must(Upgrades.ItemUses(w, 0) == 0 && Upgrades.Of(UpId.FieldStores).Text.Contains("FRAGS not"), $"F: FIELD STORES says '{Upgrades.Of(UpId.FieldStores).Text}'");
                }
                Scene(); var v = Man(Team.Player, 5, 5); v.Scars.Add(Scar.Vendetta); Must(ScarDef.Sold(v) == null, "F: REHAB sells the loss of a VENDETTA"); v.Scars.Add(Scar.BurnScarred); Must(ScarDef.Sold(v) == Scar.BurnScarred, "F: REHAB does not see the scar behind it");
                g.Grid.Tiles[7, 5] = TileType.HighCover; g.Grid.Smoke[8, 5] = 2; Must(g.Grid.WhyNoSight(5, 5, 10, 5) is { } no && no.Contains("smoke") && no.Contains("high cover"), $"F: '{g.Grid.WhyNoSight(5, 5, 10, 5)}'");
                g.Secondary = SecondaryKind.Ghost; g.SecondaryFailed = false; g._turnCount = GhostTurns; Must(g.SecondaryLine.Contains("STAY HIDDEN THIS TURN"), $"F: GHOST in its last turn: '{g.SecondaryLine}'"); g._turnCount++; Must(g.SecondaryLine == "BONUS EARNED: GHOST", $"F: GHOST after it: '{g.SecondaryLine}'"); g.Secondary = SecondaryKind.None;
                foreach (var f in new[] { Faction.Legion, Faction.Syndicate, Faction.Wardens }) Must(string.Join("\n", Hud.NodeHoverLines(null, new MissionNode { Kind = NodeKind.Boss, Faction = f, Card = Run.StandardCard(Run.MaxMissions) })).Contains(Run.FinaleKitClause(f)), $"F: the last node does not say what the {f} boss does");
                Must(!EventCatalog.All.Any(e => e.Flavor.Contains("mined") || e.Choices.Any(c => c.Label.Contains("mined"))), "F: a crate that cannot blow up is said to be mined");
                foreach (var cls in new[] { "RANGER", "SHARPSHOOTER", "ASSAULT", "GUNNER", "CORPSMAN" }) foreach (var id in Upgrades.ForClass(UpKind.Capstone, cls)) Must(Run.CapstoneWord(id).Contains(Upgrades.Of(id).Text), $"F: {id} is only named");
                foreach (var plan in Mission.GroundNames) Must(GroundAdvice(plan) != null, $"F: nothing said about the {plan}");
            }
            // (G) the debrief: the hurt first, then the pay, everybody's news, and one row for all the bonds
            {
                Scene(); var r = g._run; r.Squad.Clear(); foreach (var n in new[] { "VEGA", "HAWK", "NOX", "BISHOP", "KRESS", "IBIS" }) { var p = Man(Team.Player, 5, 5, 9); p.Name = n; p.Benched = n == "HAWK"; p.Wound = n == "HAWK" ? 3 : n == "KRESS" ? 1 : 0; r.Squad.Add(p); }
                r.Report.Clear(); r.Report.AddRange(new[] { "VEGA & HAWK forged a BOND  (+10 aim when adjacent)", "VEGA & KRESS forged a BOND  (+10 aim when adjacent)", "HAWK & NOX forged a BOND  (+10 aim when adjacent)", "HAWK rests next mission (wounded) -- swap in the barracks", "IBIS takes a place in the squad",
                    "BISHOP patched up  (+5 HP)", "VEGA patched up  (+1 HP)", "IBIS benched -- recovering (full heal)", "IBIS fully recovered from wounds", "VEGA earned VENGEFUL  (a kill after a squadmate fell)", "BONUS: SWIFT cleared  (+12 intel)", "KRESS is WOUNDED (needs 1 mission of rest)" });
                var rows = Hud.ReportRows(r); string all = string.Join("\n", rows);
                Must(rows.Count(s => s.Contains("BOND")) == 1 && all.Contains("VEGA with HAWK and KRESS") && all.Contains("HAWK with NOX"), "G: bonds: " + all);
                Must(rows.FindIndex(s => s.Contains("WOUNDED")) < rows.FindIndex(s => s.StartsWith("BONUS")) && rows.FindIndex(s => s.StartsWith("BONUS")) < rows.FindIndex(s => s.StartsWith("VEGA:")) && rows.FindIndex(s => s.StartsWith("VEGA:")) < rows.FindIndex(s => s.Contains("BOND")), "G: order: " + all);
                Must(all.Contains("HAWK (wounded) rests, IBIS comes along") && all.Contains("BISHOP +5") && rows.Count == 8, $"G: {rows.Count} rows: " + all);
            }
        }
        catch (Exception e) { fails.Add(e.GetType().Name + " " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault()); }
        finally { BoardCurve = curve0; Vision.Enabled = vis0; Vision.Tile = null; Cfg.SetBoard(w0, h0, t0); Util.Reseed(0); }
        return fails.Count == 0 ? $"TOLDTEST: PASS ({tally})" : "TOLDTEST: FAIL " + string.Join(" | ", fails.Distinct().Take(8));
    }
}
