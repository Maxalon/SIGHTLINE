using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE MID-BOSS MAKES A STAND. A good squad shot the mid-boss of missions 8 and 9 from half its HP to nothing before it had a second turn. Act 1, not on RECRUIT:
//
//   Guard   two bodies of its own group are not on the board. When it is down to half its HP they step out of cover beside it, one for every three soldiers on their
//           feet, in plain sight, and do nothing before the squad has had them in view. Nobody is added to the force. SIGHTLINE_MIDGUARD=0.
//   Ward    whoever takes it to half, and whether or not it has fired: the blow stops there, and until the squad's next turn nothing hurts it. The finale's ward does the
//           same (Game.Finale.cs), so its marks, its refusals and its words are the same. SIGHTLINE_MIDWARD=0; 1: only a boss that has not fired yet.
//   Longer  a stand made in its own side's turn, under a watch: the ward was gone before anybody could aim at the boss. With guard out it holds through the squad's
//           next turn, so that the boss gets one whole turn after its stand either way. SIGHTLINE_MIDWARDLONG=0.
public partial class Game
{
    public static int MidGuard = 2, MidWard = 2;      // how many wait; who gets the ward
    public static bool MidWardLong = true;
    Unit _midWard; int _midWardTurn;         // it stands behind its ward, until this turn of the squad's begins
    string WardUntil => _midWard != null && _midWardTurn > _turnCount + 1 ? "through your next turn" : "until your next turn";
    readonly List<Unit> _unmet = new();     // stepped out where nobody could see them: they sit out one turn of theirs
    public bool MidWarded(Unit u) => u != null && u == _midWard;
    readonly List<Unit> _stepped = new(); int _steppedTurn;     // who stepped out for it, marked until this turn of the squad's is over
    bool _standTold;         // the squad has seen the stand, so it is told when the ward is gone, in sight or not
    public bool ItsGuard(Unit u) => _turnCount <= _steppedTurn && _stepped.Contains(u);
    /// For the map: does the mid-boss of this mission make a stand? The same terms as Mission.WaitForTheStand.
    public static bool StandsAt(Run run, int mission) => (MidGuard > 0 || MidWard > 0) && BoardCurve && Edges.Enabled && run is { Act: 1 } && !Sightline.Heat.IsRecruit(run.HeatLevel) && mission >= Run.MaxMissions - 2 && mission < Run.MaxMissions;

    // ── words ──
    static string Leaves(int guards) => string.Join(" and ", new[] { MidWard > 0 ? "a ward covers it until your next turn" : null, guards > 0 ? Guards(guards) + " beside it" : null }.Where(s => s != null));
    /// Brought down in their turn it has the ward through the squad's next one too, or the guard would come for nothing.
    static string WardLong(int guards) => MidWard > 0 && MidWardLong && guards > 0 ? "If that happens in their turn, the ward lasts through yours as well. " : "";
    const string StandHead = "AT HALF HP — ";
    /// What is to come, for the briefing; null: nothing. It is on the card from the first turn on, not only behind the objective line.
    string StandBrief => Enemies.FirstOrDefault(e => e.Alive && e.Stands) is { } b && Leaves(GuardNow) is { Length: > 0 } s ? $"{StandHead}{b.Name} makes a stand: {s}. {WardLong(GuardNow)}{(GuardNow > 0 ? "Save shots for the guard" : "Shots at the ward are wasted")}" : null;
    /// For its card.
    string StandLine(Unit u) => MidWarded(u) ? $"Nothing hurts it {WardUntil}. " : u.Stands && Leaves(GuardNow) is { Length: > 0 } s ? $"At {Bosses.Mark(u)} HP it rages, {s}. {WardLong(GuardNow)}" : "";

    /// It is down to half. What comes of it, for the banner; null: nothing.
    string MakesAStand(Unit boss, bool held)
    {
        if (!boss.Stands) return null;
        boss.Stands = false; int n = GuardNow;
        if (_reserve.Count > 0) Enqueue(new VerbAnim(g => g.GuardSteps(boss), 0f), AnimOwner);     // when the blow is over: it may be a blast that is still going through the hostiles
        bool ward = MidWard > 0 && held; if (ward) { _midWard = boss; _midWardTurn = _turnCount + (MidWardLong && n > 0 && Phase == Phase.EnemyTurn ? 2 : 1); Fx.Burst(boss.Pos, Pal.Suspect, 24, 220f, 0.6f, 4f, true); }
        return string.Join(", ", new[] { ward ? $"a ward covers it {WardUntil}" : null, n > 0 ? Guards(n) : null }.Where(s => s != null)) is { Length: > 0 } said ? said : null;
    }

    /// Up to four things to read, and the first contact of its own guard took the banner after a second. In their turn the boss waits as long, like at its arrival.
    void StandBanner(string sub) { BannerSub = sub; BannerMax = BannerTimer = ArrivalStands; _standTold = true; }

    /// The squad's turn begins and the mid-boss can be hurt again: its mark went out without a word. Another banner of this moment keeps its place.
    void MidWardFalls()
    {
        if (MidWardLong && _midWard is { Alive: true } on && _midWardTurn > _turnCount)
        {
            if (_standTold && BannerText == "PLAYER TURN" && BannerSub == null) { BannerSub = $"{on.Name}'s ward holds through this turn"; BannerMax = BannerTimer = 2.4f; }
            return;
        }
        if (_midWard is not { Alive: true } b || !_standTold) { _midWard = null; return; }
        _midWard = null; string says = $"{b.Name}'s ward is down";
        Stats.Log(_turnCount, (int)Team.Player, says);
        if (BannerText == "PLAYER TURN" && BannerSub == null) { BannerSub = says + ": it can be hurt again"; BannerMax = BannerTimer = 2.4f; }
        if (Vision.Shows(b)) Fx.PopText(b.Pos + new System.Numerics.Vector2(0, -34), "WARD DOWN", Pal.Good, 20f);
    }
}
