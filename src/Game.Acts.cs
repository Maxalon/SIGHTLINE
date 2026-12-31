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

    /// The ground of a mission that has not begun: a house of so many floors, or open ground and how big. All of it comes from the seed of the run
    /// by hash (Mission.TowerFloors, Run.BoardFor, Biome.IndexFor), so it is known before the board is built, and no draw is made for it.
    static string Ground(Run run, int mission, Objective o)
    {
        int floors = Mission.TowerFloors(mission, o, run.MapSeed, run.Act);
        if (floors > 0) return floors == Mission.OpeningFloors ? $"BUILDING OF {floors} FLOORS" : $"TOWER OF {floors} FLOORS";
        var (w, h) = BoardCurve ? Run.BoardFor(mission, o, run.MapSeed) : (Cfg.GridW, Cfg.GridH);
        return $"{(w <= Mission.RefW && h <= Mission.RefH ? "SMALL" : "OPEN")} GROUND {w}x{h}";
    }
    static string BiomeWord(Run run, int mission) { int b = Biome.IndexFor(mission, run.MapSeed); return Biome.All[b].Name + (Terrain.Tag(b) is { } tag ? $", {tag}" : ""); }

    /// For a mission on the map. Null: an event of an older campaign, which has none.
    public static string GroundNote(Run run, MissionNode n) => run == null || n.NoFight || n.Card == null ? null : $"{Ground(run, n.Mission, n.Card.Objective)}  -  {BiomeWord(run, n.Mission)}";

    /// For the shop, which comes before the map: the ground of every way on.
    public string NextGround()
    {
        var on = _run?.NextNodes().Where(n => !n.NoFight && n.Card != null).ToList(); if (on == null || on.Count == 0) return null;
        var kinds = on.GroupBy(n => Ground(_run, n.Mission, n.Card.Objective)).OrderByDescending(k => k.Count()).Select(k => k.Key).ToList();
        string say = string.Join(" OR ", kinds.Select((k, i) => i > 0 && k.StartsWith("OPEN") && kinds[i - 1].StartsWith("OPEN") ? k["OPEN GROUND ".Length..] : k)), land = BiomeWord(_run, on[0].Mission);
        return $"{(on[0].Mission >= Run.MaxMissions ? "THE FINALE" : "NEXT")}: {say}  -  {(kinds.Count > 1 ? land.Split(',')[0] : land)}";
    }
}
