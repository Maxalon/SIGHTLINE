using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE MAP OFFERS A CHOICE. As it was made, six steps in ten had one way on, and one road in five met a task three times
// in its first six fights (SIGHTLINE_MAPCHOICE counts it). Rule 1 leaves the map as Run.GenerateMap draws it (nodes,
// kinds, factions, pay by kind and depth) and changes what costs no draw:
//   WAYS    a node with one way on gets a second, to the row beside it. None of the new ones leads to an EVENT: with those, a bot
//           that takes every event had half a fight and 8% XP less, and act 2's finale showed it. So 3 steps in 100 stay as they were.
//   TASKS   dealt node by node, so that no two on offer are the same, none follows itself, and none comes back soon.
//   A FIGHT with ways to choose from, nobody walks round every hard mission: in one column each node is PITCHED or ELITE.
// The buildings of act 2 go by the same number: src/Mission.Tower.cs, DealtDecks. Rule 2 is rule 1 with seven ground floors for them
// instead of the one LOBBY (GroundOf). The map is the same. Rule 3 is rule 2 without a SABOTAGE in act 2: its climb is empty, and nothing
// that was tried filled or shortened it for the better (docs/TOWER.md section 16). Act 1 has it as before. Rule 4 is rule 3 with four
// rooms under the roof instead of the one VAULT (Mission.VaultOf).
public partial class Run
{
    /// The rule a new map is made by. SIGHTLINE_MAPRULE=0: the maps and towers of before. SIGHTLINE_GROUNDS=0: rule 1. SIGHTLINE_SABOTAGEOUT=0: rule 2. SIGHTLINE_VAULTS=0: rule 3.
    public static int NewMapRule = 4;
    /// The rule THIS map is made by. Saved (RunDto.MapRule): a campaign keeps the map it started with, and 0 is what every
    /// older save was made by. Never change what a number means; a new rule is a new number.
    public int MapRule = NewMapRule;

    /// To the player an ESCORT is a RESCUE (Game.EscortIsRescue).
    static Objective Task(Objective o) => o == Objective.Escort ? Objective.Rescue : o;

    void AddWays(int seed, List<List<MissionNode>> byCol)
    {
        for (int c = 0; c < byCol.Count - 2; c++)
            foreach (var a in byCol[c].Where(a => a.Next.Count == 1))
            {
                var had = Map[a.Next[0]];
                var to = byCol[c + 1].Where(b => b != had && b.Kind != NodeKind.Event)
                    .OrderBy(b => Math.Abs(b.Row - had.Row)).ThenBy(b => b.Kind == had.Kind ? 1 : 0).ThenBy(b => Util.Hash3(seed, 0x3A1, b.Id)).FirstOrDefault();
                if (to != null) AddEdge(a, to);
            }
    }

    /// Nudges for a free node, against a jitter of 100, that keep every task as frequent as it was: the two fixed columns alone would
    /// make the four they hold rare. Without them there were a third fewer DEFENDs and RESCUEs, which a squad loses most often in act 1.
    static int Nudge(Objective o) => o switch { Objective.Defend => -120, Objective.Rescue => -110, Objective.Eliminate or Objective.Decapitate => -65, _ => 0 };

    /// Rule 3, act 2: there is no SABOTAGE in a tower. HACK gets most of its places, STEAL and the tasks to kill the rest; RESCUE and DEFEND stay as frequent as they were,
    /// for they cost a squad most: with more RESCUEs it came to the finale weaker and won act 2 five points less often. Mission 2 gets no extra HACK, which is hard on a new squad.
    static int InTowers(MissionNode n, Objective o) => n.Mission < Sightline.Mission.TowerFrom ? 0
        : o switch { Objective.Hack => -60, Objective.Evac => -10, Objective.Rescue or Objective.Defend => 20, Objective.Eliminate or Objective.Decapitate => 15, _ => 0 };

    void DealTasks(int seed, int anchorCol)
    {
        int cols = MaxMissions; var deal = new Objective?[Map.Count];
        int Pick(int salt, int n) => (int)(Util.Hash3(seed, 0x3A2, salt) % (uint)n);
        bool Fight(MissionNode n) => n.Kind != NodeKind.Event;
        deal[0] = Objective.Eliminate; deal[^1] = Objective.Decapitate;
        // the column every road holds or rescues in, as before, but the two take turns down the rows
        int turn = Pick(1, 2);
        foreach (var n in Map.Where(n => n.Col == anchorCol && Fight(n))) deal[n.Id] = ((n.Row + turn) & 1) == 0 ? Objective.Defend : Objective.Rescue;
        // the column nobody walks round: beside neither START (an ELIMINATE) nor BOSS (a DECAPITATE)
        var gates = Enumerable.Range(2, Math.Max(0, cols - 4)).Where(c => c != anchorCol && Map.All(n => n.Col != c || Fight(n))).ToList();
        int gate = gates.Count > 0 ? gates[Pick(2, gates.Count)] : -1; turn = Pick(3, 2);
        foreach (var n in Map.Where(n => n.Col == gate && n.Kind != NodeKind.Elite)) deal[n.Id] = ((n.Row + turn) & 1) == 0 ? Objective.Eliminate : Objective.Decapitate;
        // the one ESCORT of the map, away from the column with the RESCUEs
        var free = Map.Where(n => n.Col > 0 && n.Col < cols - 1 && Fight(n) && deal[n.Id] == null).ToList();
        var far = free.Where(n => Math.Abs(n.Col - anchorCol) > 1 && n.Col != gate).ToList();
        if (far.Count == 0) far = free;
        if (far.Count > 0) deal[far[Pick(4, far.Count)].Id] = Objective.Escort;

        // of every node: the tasks a road may bring just before and just after it (an event is looked through), and how often each may have been met
        int kinds = Enum.GetValues<Objective>().Length;
        var next = new HashSet<Objective>[Map.Count]; var last = new HashSet<Objective>[Map.Count];
        var ahead = new int[Map.Count, kinds]; var behind = new int[Map.Count, kinds];
        bool tower = MapRule > 2 && Acts.Of(Act).Towers; var pool = tower ? FreePool.Where(o => o != Objective.Sabotage).ToArray() : FreePool;
        // the same on offer beside it, just before or after it, or on a road through it already
        int Cost(Objective o, int i) => (Map.Any(s => s.Col == Map[i].Col && deal[s.Id] is { } t && Task(t) == o) ? 1000 : 0)
            + (last[i].Contains(o) || next[i].Contains(o) ? 400 : 0) + 60 * (behind[i, (int)o] + ahead[i, (int)o])
            + Nudge(o) + (tower ? InTowers(Map[i], o) : 0) + (int)(Util.Hash3(seed, 0x3A3 + (int)o, i) % 100);
        void Join(HashSet<Objective>[] near, int[,] met, int to, int from)
        {
            if (deal[from] is { } t) near[to].Add(Task(t)); else if (!Fight(Map[from])) near[to].UnionWith(near[from]);
            for (int o = 0; o < kinds; o++) met[to, o] = Math.Max(met[to, o], met[from, o] + (deal[from] is { } d && (int)Task(d) == o ? 1 : 0));
        }
        for (int i = Map.Count - 1; i >= 0; i--) { next[i] = new(); foreach (int id in Map[i].Next) Join(next, ahead, i, id); }
        for (int i = 0; i < Map.Count; i++)
        {
            var n = Map[i]; last[i] = new();
            foreach (var p in Map.Where(p => p.Next.Contains(i))) Join(last, behind, i, p.Id);
            if (!Fight(n) || deal[i] != null) continue;
            deal[i] = pool.OrderBy(o => Cost(o, i)).First();
        }
        foreach (var n in Map) if (Fight(n) && n.Col > 0 && n.Col < cols - 1) { n.Card.Objective = deal[n.Id].Value; n.Intel = NodeIntel(n); }
    }
}
