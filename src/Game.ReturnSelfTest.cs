using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

public partial class Game
{
    /// SIGHTLINE_RETURNTEST: a pod that has not fired answers its first loss, once, and the shot card says so (src/Game.ReturnFire.cs). 
    /// And the last few hostiles come together (src/Game.Rally.cs). Red with SIGHTLINE_RETURNFIRE=0 and with SIGHTLINE_RALLY=0.
    public static string ReturnFireSelfTest()
    {
        var fails = new List<string>();
        void Is(bool ok, string what) { if (!ok) fails.Add(what); }
        int w0 = Cfg.GridW, h0 = Cfg.GridH, t0 = Cfg.Tile; bool curve0 = BoardCurve, vis0 = Vision.Enabled;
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
        void Play() { for (int i = 0; i < 4000 && g._anims.Count > 0; i++) { var q = g._anims[0]; if (!q.Started) { q.Started = true; q.OnStart(g); } if (q.Update(g, 1f / 60f) && g._anims.Count > 0 && g._anims[0] == q) g._anims.RemoveAt(0); } g._anims.Clear(); }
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
            // THE REST ARE COMING (src/Game.Rally.cs): told what the others know, never where the squad really is
            void Call(string name, bool comes, Action set, int mission = 5)
            {
                Scene(mission); var idle = g.Enemies.Where(e => e.PodId == 2).ToList(); foreach (var e in idle) e.Alert = AlertLevel.Unaware;
                g.Learn(1, man, 5, 5); man.X = 2; man.Y = 9; man.SyncPos(); set?.Invoke(); g._rallied = false; g.Rally();
                Is(idle[0].Active == comes && g._rallied == comes, $"rally, {name}: comes {idle[0].Active}, said {g._rallied}");
                if (comes) Is(g.PodExpects(2) == (5, 5), $"rally, {name}: goes to {g.PodExpects(2)}, not to where they were seen");
            }
            void Add(int n) { for (int i = 0; i < n; i++) Man("GRUNT", 14, i, Team.Enemy, 6, 1); }
            Call("four left", true, null); Call("as many as may be", true, () => Add(RallyAt - 4)); Call("one more", false, () => Add(RallyAt - 3));
            Call("the squad is hidden", false, () => g.SquadConcealed = true); Call("nobody knows anything", false, () => g.Mind(1).Seen.Clear()); Call("early", false, null, RallyFrom - 1); Call("the finale", false, null, Run.MaxMissions);
            Call("the shot was heard", true, () => { foreach (var e in new[] { a, b, c }) { e.Alive = false; e.Hp = 0; } g.EnemyHear(man, 5, 5); });
        }
        finally { Cfg.SetBoard(w0, h0, t0); BoardCurve = curve0; Vision.Enabled = vis0; }
        return fails.Count == 0 ? "RETURNTEST: PASS (a pod that has not fired answers its first loss once; in an ambush too, not pinned, not before its mission; the card says so and gives nobody away; the last few come, to where the squad was seen or heard)"
            : "RETURNTEST: FAIL " + string.Join(" | ", fails);
    }
}
