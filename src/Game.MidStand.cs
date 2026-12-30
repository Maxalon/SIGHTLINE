using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE MID-BOSS MAKES A STAND. A good squad shot the mid-boss of missions 8 and 9 from half its HP to nothing before it had a second turn. Act 1, not on RECRUIT:
//
//   Guard   two bodies of its own group are not on the board. When it is down to half its HP they step out of cover beside it, one for every three soldiers on their
//           feet, in plain sight, and do nothing before the squad has had them in view. Nobody is added to the force. SIGHTLINE_MIDGUARD=0.
//   Ward    whoever takes it to half, and whether or not it has fired: the blow stops there, and until the squad's next turn nothing hurts it. The finale's ward does the
//           same (Game.Finale.cs), so its marks, its refusals and its words are the same. SIGHTLINE_MIDWARD=0; 1: only a boss that has not fired yet.
public partial class Game
{
    public static int MidGuard = 2, MidWard = 2;      // how many wait; who gets the ward
    Unit _midWard;           // it stands behind its ward, until the player's next turn
    readonly List<Unit> _unmet = new();     // stepped out where nobody could see them: they sit out one turn of theirs
    public bool MidWarded(Unit u) => u != null && u == _midWard;

    // ── words ──
    static string Leaves(int guards) => string.Join(" and ", new[] { MidWard > 0 ? "a ward covers it until your next turn" : null, guards > 0 ? Guards(guards) : null }.Where(s => s != null));
    const string StandHead = "AT HALF HP — ";
    /// What is to come, for the briefing; null: nothing. It is on the card from the first turn on, not only behind the objective line.
    string StandBrief => Enemies.FirstOrDefault(e => e.Alive && e.Stands) is { } b && Leaves(GuardNow) is { Length: > 0 } s ? $"{StandHead}{b.Name} makes a stand: {s}. Save shots for then" : null;
    /// For its card.
    string StandLine(Unit u) => MidWarded(u) ? "Nothing hurts it until your next turn. " : u.Stands && Leaves(GuardNow) is { Length: > 0 } s ? $"At {Bosses.Mark(u)} HP it rages, {s}. " : "";

    /// It is down to half. What comes of it, for the banner; null: nothing.
    string MakesAStand(Unit boss, bool held)
    {
        if (!boss.Stands) return null;
        boss.Stands = false; int n = GuardNow;
        if (_reserve.Count > 0) Enqueue(new VerbAnim(g => g.GuardSteps(boss), 0f), AnimOwner);     // when the blow is over: it may be a blast that is still going through the hostiles
        bool ward = MidWard > 0 && held; if (ward) { _midWard = boss; Fx.Burst(boss.Pos, Pal.Suspect, 24, 220f, 0.6f, 4f, true); }
        return string.Join(", ", new[] { ward ? "a ward covers it until your next turn" : null, n > 0 ? Guards(n) : null }.Where(s => s != null)) is { Length: > 0 } said ? said : null;
    }
}
