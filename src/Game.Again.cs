using System;
using System.Collections.Generic;
using System.Linq;
using Raylib_cs;

namespace Sightline;

// AFTER AN EARLY LOSS. A beginner's run is mostly lost in the first missions (docs/measurements/early97/bar.md). Such a loss paid nothing, the cheapest thing in the WAR ROOM
// was three lost runs away, and the way back in led past the whole draft. Now the last sheet says what the run was paid for and what that buys, and a run lost in
// mission 1 or 2 can be begun again with one key: the same classes, doctrine and contract, four new people. There is still no second try there above RECRUIT:
// nothing has been built up that one could lose with it, so it would be a try for free, and the one on RECRUIT is what sets that rung apart.
public partial class Game
{
    /// SIGHTLINE_AGAIN=0: the last sheet of an early loss leads to the draft only.
    public static bool AgainOffered = true;
    public static int SlateMore;      // SIGHTLINE_SLATE, headless: QUARTERMASTER's item for a bot
    const int AgainTo = 2;       // a run lost later than this has had decisions in it: that draft is worth a new thought

    /// What the run that has just been lost set out with. Null: nothing to begin again.
    public sealed record Outset(List<(string Cls, WeaponKind Gun)> Seats, Boon Doctrine, Contract Contract, int Heat, int Act);
    public Outset Again;

    void NoteAgain()
    {
        Again = null;
        if (!AgainOffered || Mode != GameMode.Campaign || _run == null || _run.Mission > AgainTo || _run.ActiveBoons.Count == 0) return;
        var seats = Players.Where(p => p.Team == Team.Player && !p.IsVip).Take(DraftCap).Select(p => (p.Cls, p.Weapon.Kind)).ToList();
        if (seats.Count == DraftCap) Again = new(seats, _run.ActiveBoons[0], _run.Contract, _run.StartHeat, _run.Act);
    }

    /// Recruits as a draft makes them, in these classes; nobody answers to the name of somebody who has just died.
    static List<Unit> NewPeople(Outset o, IEnumerable<string> gone)
    {
        var taken = new HashSet<string>(gone); var l = new List<Unit>();
        foreach (var (cls, gun) in o.Seats)
        {
            Unit u; do u = Sightline.Mission.MakeRecruit(taken); while (u.Cls != cls);
            if (u.Weapon.Kind != gun) { u.Weapon = Weapon.Make(gun); u.Ammo = u.Weapon.Clip; }
            taken.Add(u.Name); l.Add(u);
        }
        return l;
    }

    /// The first button of that sheet: straight to the briefing. Public so that AGAINTEST can press it.
    public void ActAgain()
    {
        if (Again is not { } o) return;
        var gone = _run.Memorial.Select(f => f.Name.Split(" \"")[0]).Concat(_run.Squad.Select(u => u.Name)).ToList();
        ClearEndedRunMode(); SelectAct(o.Act); PendingHeat = o.Heat;
        DraftedSquad = NewPeople(o, gone); DraftBoon = o.Doctrine; DraftContract = o.Contract;
        Audio.Cue(Audio.GameEvent.Turn); StartMission();
    }

    /// What may help whoever lost that early, and is on the title screen: one line, or null.
    public string EarlyHint => Mode != GameMode.Campaign || _run == null || _run.Mission > AgainTo ? null
        : !Display.TrainingSeen ? "TRAINING OP, in the main menu: cover, flank and fire in five minutes, with nothing at stake"
        : !Sightline.Heat.IsRecruit(_run.StartHeat) ? "RECRUIT, left of HEAT 0 in the main menu: one hostile fewer a mission, and a second squad if the first one falls"
        : null;
}
