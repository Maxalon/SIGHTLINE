using System;
using System.Collections.Generic;

namespace Sightline;

// THE DOOR: which act a run is, which acts are open, and the title's ACT row (docs/ACTS.md section 4).
public partial class Game
{
    /// The act this fight belongs to: the run's. SIGHTLINE_ACT=2 overrides it for the headless harness only; in the
    /// player's game that switch is read when a run STARTS, so CONTINUE always brings back the act that was saved.
    public int Act => NoPersist && Storeys.Act2 ? 2 : _run?.Act ?? 1;

    /// The act chosen on the title for the next run. PendingHeat and UnlockedHeat are THIS act's.
    public int PendingAct = 1;
    /// The highest open act; every act below it is open too.
    public int ActsOpen = 1;
    /// The act this run's win has just opened (0: none). The win card's button goes there.
    public int EndActOpened;
    /// An open act nobody has played yet, for the title: 0 when there is none.
    public int NewAct;
    readonly Dictionary<int, (int Pending, int Unlocked)> _actDials = new();   // the dials of the acts not chosen

    public bool ActIsOpen(int act) => act <= 1 || Storeys.Act2 && act == 2 || Acts.Door && Acts.Known(act) && act <= ActsOpen;

    /// Turn the title to another act: its heat dial comes with it.
    public void SelectAct(int act)
    {
        if (act == PendingAct || !Acts.Known(act)) return;
        _actDials[PendingAct] = (PendingHeat, UnlockedHeat);
        PendingAct = act;
        (PendingHeat, UnlockedHeat) = _actDials.TryGetValue(act, out var d) ? d : (0, NoPersist ? 0 : SaveGame.LoadMetaHeat(act));
    }

    /// Act 1's dial, whatever the title shows: SKIRMISH and LAST STAND are act 1.
    (int Pending, int Unlocked) FirstActDial => PendingAct == 1 ? (PendingHeat, UnlockedHeat) : _actDials.TryGetValue(1, out var d) ? d : (0, 0);

    /// The title's ACT row: a click on a tab, or Up / Down. A locked act answers with a refusal.
    public void ActAct(int act)
    {
        if (act == PendingAct || !Acts.Known(act)) return;
        if (!ActIsOpen(act)) { Audio.Cue(Audio.GameEvent.ShopNo); return; }
        SelectAct(act); Audio.Play("select");
    }

    /// The profile's acts, and the act last played on top.
    void LoadActs()
    {
        ActsOpen = NoPersist ? Math.Max(ActsOpen, Acts.BotAct) : SaveGame.ActsOpen();
        int want = NoPersist ? Acts.BotAct : Storeys.Act2 ? 2 : SaveGame.LoadLastAct();
        if (want > 1 && ActIsOpen(want)) SelectAct(want);
        NewAct = !NoPersist && ActsOpen > 1 && want < ActsOpen && SaveGame.LoadActRecord(ActsOpen).Runs == 0 ? ActsOpen : 0;
    }

    /// In the building of three floors that a tower act opens with. It has act 1's force and nobody comes after a freed captive, as on the 18x11 board.
    bool InOpening => Mode == GameMode.Campaign && _run != null && _run.Mission < Mission.TowerFrom && MainSite is { Tower: true };

    /// The act a new run gets.
    int ActForNewRun() => Storeys.Act2 ? 2 : ActIsOpen(PendingAct) ? PendingAct : 1;

    /// "TOWER OF 5 FLOORS" for a mission on the map, or what it is instead; null in an act without towers.
    public static string TowerNote(Run run, MissionNode n)
    {
        if (run == null || n.Kind == NodeKind.Event || n.Card == null || !Acts.Of(run.Act).Towers) return null;
        int floors = Mission.TowerFloors(n.Mission, n.Card.Objective, run.MapSeed, run.Act);
        return floors == Mission.OpeningFloors ? $"BUILDING OF {floors} FLOORS" : floors > 0 ? $"TOWER OF {floors} FLOORS" : "NO TOWER HERE";
    }
}
