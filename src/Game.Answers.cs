using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// ENEMY ANSWERS, in play: the five rules of src/Mission.Answers.cs, what the player is told about them, and what
// the bots make of them. Every rule is one the player can switch off with something they already carry.
public partial class Game
{
    public const int WallReach = 2, AidReach = 4, AloneReach = 2;

    public static bool Able(Unit e) => e.Alive && e.Pinned == 0 && e.Suppress == 0 && e.Routed == 0 && !e.HasStatus(StatusKind.Disoriented) && !e.HasStatus(StatusKind.Stun);

    // ── SHIELD WALL ──
    /// The shield that covers `d` against a shot from (ax,ay). Not from above, and not while its bearer is held down.
    public static Unit WallFor(Grid g, Unit d, int ax, int ay)
    {
        if (d.Answer != AnswerKind.Wall || g.LevelAt(ax, ay) > g.LevelAt(d.X, d.Y)) return null;
        foreach (var s in Combat.AllUnits)
            if (s != d && s.Answer == AnswerKind.Wall && s.HasShieldArc && s.PodId == d.PodId && Able(s) && g.Near(s.X, s.Y, d.X, d.Y, WallReach)
                && Combat.ShieldedFrom(s, ax, ay)) return s;
        return null;
    }

    // ── AID STATION ──
    /// The medic that will not let `e` die: same pod, near, in its sight, on its feet and not pinned. Once for each.
    public Unit KeeperOf(Unit e)
    {
        if (e == null || e.Answer != AnswerKind.Aid || e.Kept || e.Cls == "MEDIC") return null;
        foreach (var m in Combat.AllUnits)
            if (m != e && m.Answer == AnswerKind.Aid && m.Cls == "MEDIC" && m.PodId == e.PodId && Able(m)
                && Util.TileDist(m.X, m.Y, e.X, e.Y) <= AidReach && Grid.CanSee(m.X, m.Y, e.X, e.Y)) return m;
        return null;
    }
    /// For the words on a card: that medic, if the squad sees it.
    public bool KeptInSight(Unit e) => KeeperOf(e) is { } m && Vision.Shows(m);
    /// KillUnit asks this first. True: it stays up on 1 HP.
    bool KeepUp(Unit d)
    {
        var m = KeeperOf(d);
        if (AiTele.On && m == null && d.Answer == AnswerKind.Aid && d.Cls != "MEDIC")
        {
            var q = Combat.AllUnits.FirstOrDefault(u => u.Cls == "MEDIC" && u.PodId == d.PodId && u.Answer == AnswerKind.Aid);
            AnswerTele("aid.died." + (d.Kept ? "twice" : q is not { Alive: true } ? "medicdead" : !Able(q) ? "medicheld" : Util.TileDist(q.X, q.Y, d.X, d.Y) > AidReach ? "far" : "nosight"));
        }
        if (m == null) return false;
        d.Hp = 1; d.Kept = true; AnswerUsed(AnswerKind.Aid);
        if (Vision.Shows(d)) Stats.Log(_turnCount, (int)Team.Enemy, $"{(Vision.Shows(m) ? m.Name : "Its medic")} kept {d.Name} up on 1 HP, this once");
        if (Vision.Shows(d)) Fx.PopText(d.Pos + new Vector2(0, -46), "KEPT UP", Pal.Suspect, 20f, outcome: true);
        if (Vision.Shows(m)) Fx.Shockwave(m.Pos, Pal.Suspect, 8f, 60f, 3f, 0.8f, 0.35f);
        return true;
    }

    // ── HOUND PACK ──
    /// Nobody of the squad standing within two tiles, and there is a squad to stand with.
    public bool Alone(Unit u, int x, int y)
    {
        bool any = false;
        foreach (var p in Players)
        {
            if (p == u || !p.Alive || p.Downed || p.IsVip || p.CarriedBy != null) continue;
            any = true; if (Grid.Near(x, y, p.X, p.Y, AloneReach)) return false;
        }
        return any;
    }
    /// A hit of the pack on a soldier who is alone: one action less next turn, however many hit.
    public void PackBite(Unit a, Unit d)
    {
        if (a.Answer != AnswerKind.Pack || d.Team != Team.Player || !d.Alive || d.Downed || d.IsVip || d.HasStatus(StatusKind.Stun) || !Alone(d, d.X, d.Y)) return;
        d.AddStatus(StatusKind.Stun, 1);
        if (!d.HasStatus(StatusKind.Stun)) return;
        AnswerUsed(AnswerKind.Pack);
        Fx.PopText(d.Pos + new Vector2(0, -46), "HIT ALONE: -1 ACTION", Pal.Foe, 18f, outcome: true);
    }

    // ── SNIPER NEST ──
    /// Does the lock on `u` hold right now? Moving out of its line, smoke, any wound to it, a pin or a daze ends it.
    public bool LockHolds(Unit e, Unit u) => u != null && e.LockOn == u && u.Alive && !u.Downed && Able(e) && e.Hp >= e.LockHp
        && Util.TileDist(e.X, e.Y, u.X, u.Y) <= e.Weapon.MaxRange && Grid.CanSee(e.X, e.Y, u.X, u.Y);

    /// Somebody holds a lock on `u` now: the ring under the soldier shows it, and the tag says what the ring is.
    public bool LockedOn(Unit u) => Enemies.Any(e => e.LockOn == u && LockHolds(e, u));

    /// The shot at a locked target: the plan, or null when there is no lock to use.
    EnemyPlan LockPlan(Unit e)
    {
        if (e.Answer != AnswerKind.Nest || e.LockOn == null) return null;
        if (AiTele.On) AnswerTele("nest." + (LockHolds(e, e.LockOn) ? e.Ammo > 0 ? "held" : "dry" : e.LockOn.Downed || !e.LockOn.Alive ? "targetdown" : !Able(e) ? "pinned" : e.Hp < e.LockHp ? "hurt" : "lineofsight"));
        return e.Ammo > 0 && LockHolds(e, e.LockOn) ? new EnemyPlan { ShootTarget = e.LockOn } : null;
    }

    /// Its turn is over: lock on to somebody it sees from here. What it hit last stays its mark while it can.
    void TakeLock(Unit e)
    {
        if (e.Answer != AnswerKind.Nest || e.Cls != "SNIPER") return;
        var was = e.LockOn; e.LockOn = null;
        if (!Able(e)) return;
        var seen = AiFog ? Mind(e.PodId).InSight : Players.ToHashSet();
        var t = seen.Where(p => p.Alive && !p.Downed && !p.IsVip && !HiddenFrom(p, e) && Util.TileDist(e.X, e.Y, p.X, p.Y) <= e.Weapon.MaxRange && Grid.CanSee(e.X, e.Y, p.X, p.Y)).OrderBy(p => p == was ? 0 : 1).ThenBy(p => p.Hp).ThenBy(p => Util.TileDist(e.X, e.Y, p.X, p.Y)).ThenBy(p => Players.IndexOf(p)).FirstOrDefault();
        if (t == null) return;
        e.LockOn = t; e.LockHp = e.Hp; AnswerTele("nest.lock");
        Fx.PopText(t.Pos + new Vector2(0, -46), "LOCKED ON", Pal.Foe, 20f);
    }
    /// On top of its aim: a locked shot is a hit, whatever the cover.
    public const int LockAim = 100;

    // ── GUN BATTERY ──
    /// Whom the gun can shell: with its spotter up, everyone the pod sees; without, only those it sees itself.
    public bool GunSees(Unit gun, Unit p) => gun.Answer != AnswerKind.Battery || Grid.CanSee(gun.X, gun.Y, p.X, p.Y)
        || !(Atlas.Tall && Grid.FloorAt(gun.X) != Grid.FloorAt(p.X))          // no shell goes through a floor of a tower
        && Enemies.Any(s => s.Answer == AnswerKind.Battery && s.Cls == "SPOTTER" && s.PodId == gun.PodId && Able(s));
    /// Shells look for those who stayed where they were.
    public static float ShellPull(Unit gun, Unit p) => gun.Answer == AnswerKind.Battery && !p.MovedThisTurn ? 1.5f : 0f;

    // ── telling the player ──
    readonly HashSet<AnswerKind> _answersMet = new();
    /// The kinds this mission holds, dead or alive.
    public IEnumerable<AnswerKind> AnswersHere => Enemies.Where(e => e.Answer != AnswerKind.None).Select(e => e.Answer).Distinct().OrderBy(k => k);

    /// The first look at an answer pod: its name and what to do about it. True when the banner was taken.
    bool MeetAnswer()
    {
        foreach (var e in Enemies)
        {
            if (!e.Alive || !e.Active || e.Answer == AnswerKind.None || _answersMet.Contains(e.Answer) || !Vision.Shows(e)) continue;
            _answersMet.Add(e.Answer);
            if (_orders.Count > 0) { _noteFoe = e; MarchNews($"{e.Name} IN SIGHT ({Answers.Name(e.Answer)})"); }
            ShowBanner(Answers.Name(e.Answer), true, Audio.CueFor(Audio.GameEvent.Contact));
            BannerSub = Answers.Advice(e.Answer);
            return true;
        }
        return false;
    }

    /// Dead, and the squad knows it: it watched them fall, or there is no scan layer to hide it.
    bool KnownDead(Unit e) => !e.Alive && (!Vision.Enabled || _fellSeen.Contains(e));

    /// One line for the hover card: what the pod does for this one, now.
    public string AnswerLine(Unit e)
    {
        if (e == null || e.Team != Team.Enemy || !e.Alive || e.Answer == AnswerKind.None) return null;
        // whoever the pod lives by, once the squad knows them dead; a death nobody saw is not told
        bool Fell(Func<Unit, bool> who) => Enemies.Any(m => m != e && m.PodId == e.PodId && m.Answer == e.Answer && who(m) && KnownDead(m)) && !Enemies.Any(m => m != e && m.PodId == e.PodId && m.Answer == e.Answer && who(m) && !KnownDead(m));
        string now = e.Answer switch
        {
            AnswerKind.Wall when e.HasShieldArc => Able(e) ? $"covers its group within {WallReach} tiles against shots from its front" : "held down: covers nobody",
            AnswerKind.Wall when Selected is { Team: Team.Player } s && WallFor(Grid, e, s.X, s.Y) != null => "behind the shield from here: go round, go above, or blast it",
            AnswerKind.Wall when Fell(m => m.HasShieldArc) => "its shield is down: nothing covers it",
            AnswerKind.Wall => "not behind the shield from here",
            AnswerKind.Aid when e.Cls == "MEDIC" => Able(e) ? $"keeps its group alive within {AidReach} tiles, once each" : "held down: saves nobody",
            AnswerKind.Aid when e.Kept => "already saved once: it can die",
            AnswerKind.Aid when Enemies.Find(m => m.Cls == "MEDIC" && m.Answer == AnswerKind.Aid && m.PodId == e.PodId) is { } m => KnownDead(m) ? "its medic is down: it can die"
                : !Vision.Shows(m) ? "its medic, wherever that is, may keep it on 1 HP" : KeeperOf(e) != null ? "a killing hit leaves it on 1 HP while its medic sees it" : "its medic cannot help it now: it can die",
            AnswerKind.Battery when e.Cls == "SPOTTER" && Fell(m => m.HasSiege) => "its gun is down: it sees for nobody",
            AnswerKind.Battery when e.Cls != "SPOTTER" && !e.HasSiege && Fell(m => m.HasSiege) => "its gun is down",
            AnswerKind.Battery when e.Cls != "SPOTTER" && Fell(m => m.Cls == "SPOTTER") => "its spotter is down: the gun shells only what it sees itself",
            AnswerKind.Battery when e.Cls == "SPOTTER" => "sees for the gun: without it the gun shells only what it sees itself",
            AnswerKind.Battery when e.HasSiege => "shells those who stood still first",
            AnswerKind.Pack => "hits a soldier with no mate within 2 tiles: that soldier loses an action",
            AnswerKind.Nest when e.Cls == "SNIPER" => Players.FirstOrDefault(p => LockHolds(e, p)) is { } t ? $"locked on {t.Name}: break the line or hit it" : "locks on to what it sees; the next shot does not miss",
            AnswerKind.Nest when Fell(m => m.Cls == "SNIPER") => "its sniper is down: no more locks",
            AnswerKind.Nest => "its sniper is the danger: keep out of that one's sight",
            _ => null,
        };
        return now == null ? $"{Answers.Name(e.Answer)}: {Answers.Advice(e.Answer)}" : $"{Answers.Name(e.Answer)}: {now}";
    }

    /// Noise that carries: what the squad does that patrols come to. Said over the soldier, heard or not.
    void GoLoud(Unit u, int x, int y)
    {
        if (!Answers.On) return;
        EnemyHear(u, x, y);
        SayLoud(u);
    }
    int _loudSaid = -1;
    void SayLoud(Unit u)
    {
        if (!Answers.On || !PatrolsLive || _loudSaid == _turnCount || u == null) return;
        _loudSaid = _turnCount;
        Fx.PopText(u.Pos + new Vector2(0, -76), "LOUD: PATROLS WILL COME", Pal.Suspect, 16f);
        Stats.Log(_turnCount, (int)Team.Player, u.Name + " was loud: patrols will come");      // the word may find no room
    }

    // ── what the bots make of it ──
    /// Added to the price of standing on (x,y): a lock that holds there, and the pack while alone.
    float AnswerCost(Unit u, int x, int y)
    {
        if (!Answers.On) return 0;
        float c = 0; bool pack = false;
        foreach (var e in Enemies)
        {
            if (!e.Alive || !e.Active) continue;
            if (e.Answer == AnswerKind.Pack && !pack && Util.TileDist(x, y, e.X, e.Y) <= e.Weapon.MaxRange + e.Mobility) pack = true;
            if (e.LockOn == u && Able(e) && e.Hp >= e.LockHp && Util.TileDist(e.X, e.Y, x, y) <= e.Weapon.MaxRange && Grid.CanSee(e.X, e.Y, x, y))
                c += 0.5f * (e.Weapon.DmgMin + e.Weapon.DmgMax) * 0.6f;
        }
        if (pack && Alone(u, x, y)) c += 2f;
        return c;
    }
    /// What removing or wounding `e` is worth beyond its own gun, per point of threat.
    float AnswerThreat(Unit e) => !Answers.On ? 0
        : e.Answer == AnswerKind.Aid && e.Cls == "MEDIC" && Enemies.Any(o => o != e && o.Alive && o.Answer == AnswerKind.Aid && o.PodId == e.PodId && !o.Kept) ? 0.8f
        : e.Answer == AnswerKind.Battery && e.Cls == "SPOTTER" ? 0.5f
        : e.Answer == AnswerKind.Nest && e.LockOn != null ? 0.4f : 0f;

    // ── counting ──
    int _ansUses;
    void AnswerUsed(AnswerKind k) { _ansUses++; AnswerTele(k.ToString().ToLowerInvariant() + ".used"); }
    static void AnswerTele(string what) { if (AiTele.On) AiTele.Add("ans." + what); }

    /// ANSTELE: one line per finished mission (SIGHTLINE_AITELE=1).
    string AnswerLineOfMission(Stats.MissionRec m)
    {
        string kinds = string.Join(",", AnswersHere); if (kinds.Length == 0) kinds = "-";
        return $"ANSTELE slot {Stats.Slot} heat {m.Heat} m {m.Mission} obj {m.Objective} win {(m.Win ? 1 : 0)} turns {m.Turns} kinds {kinds} uses {_ansUses} "
             + $"met {(Enemies.Any(e => e.Answer != AnswerKind.None && (e.Active || !e.Alive)) ? 1 : 0)} killed {Enemies.Count(e => e.Answer != AnswerKind.None && !e.Alive)} "
             + $"of {Enemies.Count(e => e.Answer != AnswerKind.None)} start {m.SquadStart} alive {m.SquadSurvived} swift {SwiftTurns} bonus {Secondary}" + BodyLineOfMission();
    }
    void ResetAnswers() { _answersMet.Clear(); _loudSaid = -1; _ansUses = 0; }
}
