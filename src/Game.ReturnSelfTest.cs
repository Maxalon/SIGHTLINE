using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_RETURNTEST: a pod that has not fired answers its first loss, once, and the shot card says so (src/Game.ReturnFire.cs). 
    /// And the last few hostiles come together (src/Game.Rally.cs). A watch wakes whom it shoots at, and a SENTRY stands.
    /// Red with any of SIGHTLINE_RETURNFIRE, RALLY, RALLYWARN, WATCHWAKES and NEST at 0.
    public static string ReturnFireSelfTest()
    {
        var fails = new List<string>(); string tally = ""; int from0 = ReturnFrom;
        void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled, hunt0 = HuntLast;
        Game g = null; Unit man = null, a = null, b = null, c = null;
        Unit Man(string cls, int x, int y, Team team, int hp, int pod = 1)
        {
            var u = new Unit { Name = cls[..3] + (g.Players.Count + g.Enemies.Count), Cls = cls, Team = team, X = x, Y = y, Hp = hp, MaxHp = hp, Aim = 200, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Rifle), PodId = team == Team.Enemy ? pod : -1, Alert = AlertLevel.Alert };
            u.Ammo = u.Weapon.Clip; u.SyncPos(); u.BeginTurn(); (team == Team.Enemy ? g.Enemies : g.Players).Add(u); return u;
        }
        void Scene(int mission = 5)
        {
            Vision.Enabled = false; Util.Reseed(3939);
            g = new Game { NoPersist = true }; g.StartMission(3); g._run.Mission = mission;
            g._anims.Clear(); g.Players.Clear(); g.Enemies.Clear(); g.EvacZone.Clear(); g.Objective = Objective.Eliminate; g.Vip = null; g.TutStep = -1; g._tutPending = false; g.SquadConcealed = false; g.CachePresent = false;
            for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) { g.Grid.Tiles[x, y] = TileType.Floor; g.Grid.CoverHp[x, y] = 0; g.Grid.Height[x, y] = 0; g.Grid.Barrel[x, y] = false; g.Grid.Fire[x, y] = 0; g.Grid.Smoke[x, y] = 0; }
            g.Grid.ClearGround(); g.Grid.ClearLevels(); g.Grid.ClearEdges(); g.Phase = Phase.PlayerTurn; Combat.AllUnits = new Both(g);
            man = Man("RANGER", 5, 5, Team.Player, 90); a = Man("GRUNT", 9, 5, Team.Enemy, 6); b = Man("GRUNT", 9, 7, Team.Enemy, 6); c = Man("GRUNT", 9, 3, Team.Enemy, 6);
            Man("GRUNT", 16, 10, Team.Enemy, 6, 2); g.DebugPodOrig(1, 3); g.DebugPodOrig(2, 1);
        }
        void Play(Action<MoveStepAnim> step = null) { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var q = g._anims[0]; if (!q.Started) { q.Started = true; if (q is MoveStepAnim m) step?.Invoke(m); q.OnStart(g); } if (q.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == q) g._anims.RemoveAt(0); } g._anims.Clear(); }
        int Shots() => new[] { a, b, c }.Sum(e => e.Weapon.Clip - e.Ammo);
        void Hit(Unit d, int dmg = 50) { g.Enqueue(new ShotAnim(man, d, new ShotResult { Hit = true, Damage = dmg }), Team.Player); Play(); }
        void Case(string name, int want, Action set = null, int mission = 5, bool? card = null)
        {
            Scene(mission); set?.Invoke(); bool said = g.MateAnswers(man, a); Hit(a);
            Is(!a.Alive && Shots() == want, $"{name}: {Shots()} shots back, not {want}");
            Is(said == (card ?? want > 0), $"{name}: the card says {said}");
        }
        try
        {
            BoardCurve = false; Cfg.SetBoard(18, 11, Cfg.HomeTile);
            Case("plain", 1); Is(man.Hp < 90, "the shot back does nothing"); Hit(b); Is(!b.Alive && Shots() == 1, $"the second loss: {Shots()} shots");
            Case("a pod of two breaks after it", 1, () => { c.Alive = false; c.Hp = 0; g.DebugPodOrig(1, 2); }); Is(b.Routed > 0, "a pod of two does not break");
            Case("it has fired", 0, () => c.HasFired = true); Case("pinned", 0, () => { b.Pinned = c.Pinned = 1; }); Case("only a mid-boss left", 0, () => { b.Pinned = 1; c.Cls = "ELITE"; }); Case("one of them free", 1, () => b.Pinned = 1);
            Case("mission 2", 0, null, ReturnFrom - 1); Case("the ambush", 1, () => { g.SquadConcealed = true; b.Alert = c.Alert = AlertLevel.Alert; }); Case("their own turn", 0, () => g.Phase = Phase.EnemyTurn);
            Case("asleep", 0, () => { b.Alert = c.Alert = AlertLevel.Unaware; }, 5, true);       // here nobody wakes them: the card promises what a real shot does
            Case("hidden mates", 1, () => { Vision.Enabled = true; Vision.Reset(g.Grid); Vision.Contacts.Clear(); }, 5, false); Vision.Enabled = false;
            Scene(); Hit(a, 3); Is(a.Alive && Shots() == 0, "a wound is answered");
            Scene(); b.Hp = a.Hp = 1; (b.X, b.Y) = (9, 6); b.SyncPos(); g.Enqueue(new GrenadeAnim(man, 9, 5), Team.Player); Play(); Is(!a.Alive && !b.Alive && Shots() == 1, $"a frag that kills two: {Shots()} shots");
            Scene(); man.Alive = false; var far = Man("RANGER", 5, 5, Team.Player, 90); man = far; Hit(a); Is(Shots() == 1 && far.Hp < 90, "nobody shoots at the one who stands");
            // the gun of anybody counts as fired, not a boss's alone
            Scene(); g.Enqueue(new ShotAnim(b, man, new ShotResult()), Team.Enemy); Play(); Is(b.HasFired, "its own shot does not count"); int had = Shots(); Hit(a); Is(Shots() == had, "it fired in its turn and answers all the same");
            // ── the card asks first whether the shot can kill, a crit included ──
            {
                int silent = 0, spoke = 0, byCrit = 0;
                foreach (int armor in new[] { 0, 2 }) for (int hp = 1; hp <= 14; hp++)
                {
                    Scene(); a.Hp = a.MaxHp = hp; a.Armor = armor; var o = Combat.ComputeOdds(g.Grid, man, a); bool told = g.MateAnswers(man, a, o);
                    int most = 0, plain = 0; Util.Reseed(9800 + hp); for (int n = 0; n < 1500; n++) { var r = Combat.Resolve(g.Grid, man, a); if (r.Hit) { most = Math.Max(most, r.Damage); if (!r.Crit) plain = Math.Max(plain, r.Damage); } }
                    Is(told == (most >= hp), $"card, {hp} HP, armor {armor}: says {told}, the best of 1500 shots does {most}"); if (told) spoke++; else silent++; if (told && plain < hp) byCrit++;
                }
                Is(silent > 0 && spoke > 0 && byCrit > 0, $"card, vacuous: {spoke} said, {silent} silent, {byCrit} by a crit alone");
                Scene(); a.Hp = a.MaxHp = 60; g.Selected = man; (g.HoverX, g.HoverY) = (a.X, a.Y); g.HoverOdds = Combat.ComputeOdds(g.Grid, man, a); g.ShowOdds = true;
                bool Drawn() { var ink = new List<(string, System.Numerics.Vector2, float, float, Raylib_cs.Color, bool)>(); var was = Cfg.TextSink; Cfg.TextSink = ink; Hud.TooltipFull = true; try { Hud.DebugDrawTooltip(g); } finally { Cfg.TextSink = was; Hud.TooltipFull = false; } return ink.Any(t => t.Item1.Contains(AnswerSays)); }
                Is(!Drawn(), "the card of a shot that cannot kill speaks of an answer"); a.Hp = 1; Is(Drawn(), "the card of a shot that kills says nothing");
            }
            // ── a frag in hand (ArmedAnswer): it says so when it can kill and somebody would answer, and what it says is what happens ──
            string Frag(int hp, Action set = null)
            {
                Scene(); a.Hp = hp; man.Grenades = 1; g.Selected = man; set?.Invoke(); g.ArmVerb("grenade"); g.AimVerbAt(9, 5, true); Is(g.Armed("grenade") && g.TgtOk, "no frag to throw"); var say = g.ArmedAnswer(); g.ClearModes(); return say;
            }
            (bool shot, bool hurt) Throw() { int ammo = g.Enemies.Sum(e => e.Ammo), hp = g.Players.Sum(p => p.Hp); g.IssueGrenade(9, 5); Play(); return (g.Enemies.Sum(e => e.Ammo) < ammo, g.Players.Sum(p => p.Hp) < hp); }
            Is(Frag(9) == null, "a frag that cannot kill is said to be answered"); Is(Frag(5)?.Contains(AnswerSays.ToUpperInvariant()) == true, $"a frag that can kill: '{Frag(5)}'"); Is(Frag(3) != null && Throw() is (true, true), "a frag's kill is not answered");
            Is(Frag(3, () => c.HasFired = true) == null && !Throw().shot, "a frag at a pod that has fired"); Is(Frag(3, () => { c.Alive = false; c.Hp = 0; b.Hp = 1; b.Y = 6; b.SyncPos(); }) == null && !Throw().hurt, "a frag that kills all of them is said to be answered, or is");
            Is(Frag(3, () => { foreach (var e in g.Enemies) e.Alert = AlertLevel.Unaware; }) == null && !Throw().shot, "a pod asleep answers a frag, or is said to"); Is(Frag(3, () => { g.SquadConcealed = true; foreach (var e in g.Enemies) e.Alert = AlertLevel.Unaware; }) != null, "a hidden squad's frag: nothing said");
            Is(Frag(9, () => g.Grid.Barrel[10, 6] = true) != null, "the barrel the frag sets off is not counted");
            Is(Frag(3, () => ReturnFrom = 0) == null, "with the rule off a frag is said to be answered"); ReturnFrom = from0; HuntLast = hunt0;
            int answers = 0, says = 0;
            for (int n = 0; n < 300; n++)
            {
                (int x, int y) Any(int x0, int x1) => (Util.RandInt(x0, x1), Util.RandInt(2, 8));
                var say = Frag(3, () => { Util.Reseed(9100 + n); a.Hp = Util.RandInt(2, 7); foreach (var e in new[] { b, c }) { e.Hp = Util.RandInt(1, 7); do (e.X, e.Y) = Any(7, 12); while (g.Enemies.Any(o => o != e && (o.X, o.Y) == (e.X, e.Y))); e.SyncPos(); } for (int i = 0; i < 8; i++) { var t = Any(4, 12); if (g.UnitAt(t.x, t.y) == null) g.Grid.Tiles[t.x, t.y] = TileType.HighCover; } if (n % 3 == 0 && g.UnitAt(10, 6) == null) { g.Grid.Tiles[10, 6] = TileType.Floor; g.Grid.Barrel[10, 6] = true; } });
                bool shot = Throw().hurt; if (say != null) says++; if (shot) answers++; Is(!shot || say != null, $"board {n}: a frag is answered and nothing said so");
            }
            Is(answers > 40 && says < 280, $"vacuous: {answers} answers, {says} said, of 300");
            Scene(); g.Selected = man; (g.Arming, g.TgtX, g.TgtY, g.TgtOk) = (VerbRow("certain"), 9, 5, true); Is(g.ArmedAnswer() != null, "CERTAIN SHOT kills and does not say what it costs"); a.Hp = a.MaxHp = 90; Is(g.ArmedAnswer() == null, "CERTAIN SHOT cannot kill, and warns"); g.ClearModes();
            // a barrel that is shot at is nobody to answer: the codex says so
            Scene(); a.Hp = 1; g.Grid.Barrel[10, 5] = true; g.Selected = man; g.IssueShootBarrel(10, 5); Play(); Is(!a.Alive && Shots() == 0, $"a barrel's kill: {Shots()} shots, dead {!a.Alive}");
            Is(new[] { "else at whoever can", "a barrel you shoot" }.All(Codex.StatusEntries().First(e => e.Title == "RETURN FIRE").Desc.Contains), "the codex does not say whom, or for what");

            // ── what heat adds from mission 5 on (Heat.Answer): a group that has fired answers too, at heat 2 once a turn, at heat 4 two at a time and each once a turn ──
            (int first, int second, int next, string card, bool line) Keen(int heat, int mission)
            {
                Scene(mission); g._run.HeatLevel = heat; var d = Man("GRUNT", 9, 9, Team.Enemy, 6); var e = Man("GRUNT", 9, 1, Team.Enemy, 6); g.DebugPodOrig(1, 1);       // their nerve holds
                int All() => new[] { a, b, c, d, e }.Sum(u => u.Weapon.Clip - u.Ammo); a.HasFired = b.HasFired = true; man.Hp = man.MaxHp = 900;
                string said = g.AnswerWord(man, a); Hit(a); int one = All(); Hit(b); int two = All(); g._turnCount++; Hit(c); return (one, two - one, All() - two, said, g.KeenLine != null);
            }
            foreach (var (heat, mission, want) in new[] { (0, 8, (0, 0, 0, (string)null, false)), (1, 8, (0, 0, 0, null, false)), (2, 4, (0, 0, 0, null, false)), (4, 4, (0, 0, 0, null, false)), (2, 5, (1, 0, 1, AnswerSays, true)), (3, 9, (1, 0, 1, AnswerSays, true)), (4, 5, (2, 1, 2, TwoSay, true)), (8, 10, (2, 1, 2, TwoSay, true)) })
                Is(Keen(heat, mission) == want, $"heat {heat}, mission {mission}: answers, the card, the briefing {Keen(heat, mission)}, not {want}");
            Scene(8); g._run.HeatLevel = 4; foreach (var u in new[] { b, c }) { u.HasFired = true; u.Pinned = 1; } Is(!g.MateAnswers(man, a), "heat 4: a pinned mate is said to answer"); Hit(a); Is(Shots() == 0, "heat 4: a pinned mate answers");
            Scene(8); g._run.HeatLevel = 4; g.Phase = Phase.EnemyTurn; Hit(a); Is(Shots() == 0, "heat 4: a kill in their own turn is answered");
            Is(Heat.Mods.Where(m => m.Answer > 0).All(m => Codex.StatusEntries().First(x => x.Title == "RETURN FIRE").Desc.Contains(m.Name)) && Heat.Answer(Heat.Max) == 2, "the codex does not name the rungs that raise it");

            // ── THE SLEEPERS ARE COMING (src/Game.Rally.cs): called as one turn begins, there in the next; told what the others know, never where the squad really is ──
            HuntLast = false;      // what the call itself says; that they are told anew every turn is below and in SIGHTLINE_CALLCOMESTEST
            void Call(string name, bool comes, Action set, int mission = 5, Action between = null)
            {
                Scene(mission); var idle = g.Enemies.Where(e => e.PodId == 2).ToList(); foreach (var e in idle) e.Alert = AlertLevel.Unaware;
                g.Learn(1, man, 5, 5); man.X = 2; man.Y = 9; man.SyncPos(); set?.Invoke(); g.BannerText = null;
                g.Rally(); Is(!idle[0].Active && g.BannerText == null, $"rally, {name}: they come before anybody was told"); g._turnCount++; g.SayRally();
                Is((g.BannerText == "THE SLEEPERS ARE COMING") == comes, $"rally, {name}: the banner says '{g.BannerText}'"); Is(!idle[0].Active && g.PodExpects(2) == null, $"rally, {name}: told already as the squad's turn begins");
                g.Phase = Phase.PlayerTurn; g.BannerText = null; Is((g.RallyHud != null) == comes, $"rally, {name}: with the banner gone the top bar says '{g.RallyHud?.say}'");
                if (comes) Is(CallAll || g.BannerSub.Contains("Some may stay behind"), $"rally, {name}: the banner promises everybody: '{g.BannerSub}'"); between?.Invoke(); g.Rally(); Is(g.RallyHud == null, $"rally, {name}: the top bar still says it once they come"); Is(idle[0].Active == comes, $"rally, {name}: comes {idle[0].Active}");
                if (comes) Is(g.PodExpects(2) == (5, 5), $"rally, {name}: goes to {g.PodExpects(2)}, not to where they were seen");
                g.BannerText = null; g.SayRally(); Is(g.BannerText == null, $"rally, {name}: said twice");
            }
            void Add(int n) { for (int i = 0; i < n; i++) Man("GRUNT", 14, i, Team.Enemy, 6, 1); }
            void Fall() { foreach (var e in new[] { a, b, c }) { e.Alive = false; e.Hp = 0; } }
            Call("four left", true, null); Call("as many as may be", true, () => Add(RallyAt - 4)); Call("one more", false, () => Add(RallyAt - 3));
            Call("the squad is hidden", false, () => g.SquadConcealed = true); Call("nobody knows anything", false, () => g.Mind(1).Seen.Clear()); Call("early", false, null, RallyFrom - 1); Call("the finale", false, null, Run.MaxMissions);
            Call("the shot was heard", true, () => { Fall(); g.EnemyHear(man, 5, 5); }); Call("whoever called has fallen", true, null, 5, Fall);
            Call("a DEFEND, waves come besides", true, () => g.Objective = Objective.Defend); Call("only a nest sleeps", false, () => g.Enemies.First(e => e.PodId == 2).Mobility = 0);
            Scene(); { var far2 = g.Enemies.First(e => e.PodId == 2); far2.Alert = AlertLevel.Unaware; g.Learn(1, man, 5, 5); g.EndPlayerTurn(); Is(!g._aiUnits.Contains(far2), "a real turn: the sleeper acts in the turn it is called"); g._anims.Clear(); g.StartPlayerTurn(); Is(g.BannerText == "THE SLEEPERS ARE COMING", $"a real turn: the banner is '{g.BannerText}'"); g.EndPlayerTurn(); Is(g._aiUnits.Contains(far2), "a real turn: nobody comes after the call"); }

            // ── the last ones hunt: from the call on they know the soldier's own tile, each turn anew; a soldier in SHADOW they do not ──
            foreach (bool dark in new[] { false, true })
            {
                HuntLast = hunt0; Scene(); var far3 = g.Enemies.First(e => e.PodId == 2); far3.Alert = AlertLevel.Unaware; g.Learn(1, man, 5, 5); man.X = 2; man.Y = 9; man.SyncPos(); if (dark) man.Shadowed = 9;
                g.Rally(); g._turnCount++; g.SayRally(); Is(g.BannerSub.Contains("knows where you are"), $"the last ones hunt: the banner says '{g.BannerSub}'"); g.Rally(); g.Phase = Phase.PlayerTurn; Is(g.RallyHud is { now: false }, $"the last ones hunt: the top bar says '{g.RallyHud?.say}'");
                var want = dark ? (5, 5) : (2, 9); Is(g.PodExpects(2) == want, $"the last ones hunt{(dark ? ", SHADOW" : "")}: they go to {g.PodExpects(2)}, not {want}"); man.X = 3; man.SyncPos(); g.Rally(); want = dark ? (5, 5) : (3, 9); Is(g.PodExpects(1) == want, $"the last ones hunt{(dark ? ", SHADOW" : "")}: a turn on to {g.PodExpects(1)}, not {want}");
                Is(g.Hunted(2) && !g.EnemyIsSearching(far3), "the last ones hunt: the card says they search");
            }
            HuntLast = false;

            // ── a watch wakes whom it shoots at, as a shot in the squad's own turn does (Game.OnUnitEnteredTile) ──
            int hits = 0, misses = 0;
            foreach (bool hidden in new[] { false, true }) for (int n = 0; n < 30; n++)
            {
                Scene(); Fall(); var e = g.Enemies.First(q => q.PodId == 2); var mate = Man("GRUNT", 17, 9, Team.Enemy, 60, 2); (e.X, e.Y, e.Hp, e.MaxHp) = (16, 5, 60, 60); e.SyncPos(); e.Alert = mate.Alert = AlertLevel.Unaware;
                Util.Reseed(9500 + n); man.Aim = n % 2 == 0 ? 200 : 40; man.OnOverwatch = true; g.SquadConcealed = hidden; g.Phase = Phase.EnemyTurn; for (int x = 0; x < g.Grid.W; x++) g.Grid.Tiles[x, 1] = TileType.HighCover;
                int hp = e.Hp, ammo = man.Ammo; g.EnqueuePath(e, new() { (15, 5), (14, 5), (13, 5), (12, 5) }, Team.Enemy); string at = $"watch {n}{(hidden ? ", hidden" : "")}"; Play((m) => Is(Util.ChebyDist(m.Unit.X, m.Unit.Y, m.Tx, m.Ty) <= 1, $"{at}: {m.Unit.Name} jumps from {m.Unit.X},{m.Unit.Y} to {m.Tx},{m.Ty}"));
                if (man.Ammo == ammo) continue; if (e.Hp < hp) hits++; else misses++;
                Is(e.Active && mate.Active, $"{at}: shot at and still {e.Alert}, its mate {mate.Alert}"); Is(g.Mind(2).LastKnown == (5, 5), $"{at}: it does not know where the shot came from: {g.Mind(2).LastKnown}");
            }
            Is(hits > 5 && misses > 5, $"vacuous: {hits} watches hit and {misses} missed");

            // ── a SENTRY never moves, and none is built where it can shoot at nothing ──
            int nests = 0, least = 999; BoardCurve = curve0;
            foreach (var o in new[] { Objective.Eliminate, Objective.Hack, Objective.Defend, Objective.Rescue }) for (int m = 3; m <= 8; m++) for (int seed = 0; seed < 6; seed++)
            {
                g = StageBoard(9700 + seed * 10 + m, m, o); if (Atlas.Tall) continue;
                foreach (var e in g.Enemies.Where(q => q.Cls == "TURRET").ToList())
                {
                    e.Alert = AlertLevel.Alert; e.BeginTurn(); var plan = g.PlanKnown(e); Is(e.MoveBudget == 0 && plan.Path.Count == 0, $"{o} m{m} seed {seed}: a SENTRY goes {plan.Path.Count} tiles"); nests++;
                    int sees = 0; for (int x = 0; x < g.Grid.W; x++) for (int y = 0; y < g.Grid.H; y++) if (g.Grid.IsFloor(x, y) && Util.TileDist(e.X, e.Y, x, y) <= e.Weapon.MaxRange && g.Grid.CanSee(e.X, e.Y, x, y)) sees++; least = Math.Min(least, sees);
                }
            }
            Is(nests > 5 && least > 12, $"{nests} nests, the blindest covers {least} tiles"); tally = $"{answers} of 300 frags answered, {says} warned; {hits + misses} watches woke a pod; {nests} nests, the blindest covers {least} tiles";
        }
        finally { ReturnFrom = from0; Cfg.SetBoard(w0, h0, t0); BoardCurve = curve0; Vision.Enabled = vis0; }
        return fails.Count == 0 ? "RETURNTEST: PASS (a pod that has not fired answers its first loss once; in an ambush too, not pinned, not before its mission; the card says so and gives nobody away; a frag in hand says it too; the last few are called a turn before they come, to where the squad was seen or heard; " + tally + ")"
            : "RETURNTEST: FAIL " + string.Join(" | ", fails);
    }
}
