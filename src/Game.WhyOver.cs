using System.Linq;

namespace Sightline;

// WHY IT IS OVER. A mission that was won while the enemy moved was not understood ("won with 1 of 3 charges set"), and a soldier lost in the same turn
// was only found in a list. The debrief begins with how it ended and when, and each of the fallen has how and when beside the name.
// Both are lines of Run.Report, so they are saved with it; Hud.Report.cs reads them back by their heads.
public partial class Game
{
    /// Every line that says why it is over begins with one of these.
    public static readonly string[] EndHeads = { "FIELD CLEARED", "TARGET KILLED", "GROUND HELD", "SQUAD OUT", "TASK DONE" };

    /// The mark on the name of the one a DECAPITATE is about. A mission saved before it was called that has "HVT-".
    public const string TargetMark = "TARGET ";
    static string Bare(string name) => name.StartsWith(TargetMark) ? name[TargetMark.Length..] : name.StartsWith("HVT-") ? name[4..] : name;

    string WhenNow => (Phase == Phase.EnemyTurn ? "in the enemy's turn " : "in turn ") + _turnCount;

    /// Called at the end of a won mission, while the phase is still the one it ended in. Made of what a snapshot holds: a mission loaded after its last blow
    /// says the same, so nobody is named (the word on the board has just done that).
    string WhyOver()
    {
        if (Objective == Objective.Decapitate && Hvt is { Alive: false }) return $"TARGET KILLED: {Bare(Hvt.Name)} fell {WhenNow}";
        // on the opener a HACK is won at the terminal and a SABOTAGE with the last charge, also when nobody is left by then
        bool byTask = !TaskExtractRules && TaskDone && Objective is (Objective.Hack or Objective.Sabotage);
        if (AliveEnemies().Count == 0 && Objective != Objective.Defend && !byTask)
        {
            string s = $"FIELD CLEARED: no hostile was left {WhenNow}";
            return Objective switch
            {
                Objective.Steal when AssetMission => s + ", and the drive is yours",
                Objective.Rescue or Objective.Escort => s + ", and the captive is free",
                Objective.Hack when !TaskDone => s + $". With nobody left the hack is not needed ({HackProgress} of {HackRequired} done)",
                Objective.Sabotage when !TaskDone => s + $". With nobody left the charges are not needed ({SabotageBlown.Count} of {SabotageSites.Count} set)",
                Objective.Hack or Objective.Sabotage when TaskExtractRules => s + ". With nobody left the squad need not reach the EVAC",
                _ => s,
            };
        }
        return Objective switch
        {
            Objective.Defend => $"GROUND HELD: {(HoldLive ? $"{HeldRounds} rounds" : $"{DefendTurns} turns")}, as ordered",
            Objective.Hack when !TaskExtractRules => $"TASK DONE: the hack is through {WhenNow}",
            Objective.Sabotage when !TaskExtractRules => $"TASK DONE: the last charge was set {WhenNow}",
            Objective.Hack => $"SQUAD OUT: the hack is done, {WhenNow}",
            Objective.Sabotage => $"SQUAD OUT: the charges are set, {WhenNow}",
            Objective.Rescue or Objective.Escort => $"SQUAD OUT: the captive with them, {WhenNow}",
            Objective.Steal => $"SQUAD OUT: the drive with them, {WhenNow}",
            _ => $"SQUAD OUT, {WhenNow}",
        };
    }

    /// How a soldier was killed and when, for the line with the name.
    string HowKilled(Unit d, Unit killer) => (_expiringDown ? "bled out"
        : killer is { Team: Team.Enemy } ? (ActiveAnim is GrenadeAnim ? "blown up by " : "shot by ") + Bare(killer.Name)
        : killer != null ? $"hit by {killer.Name}"
        : d.LastDotSource switch { "BURN" or "VENT" => "burned", "BLEED" => "bled out", "STRIKE" => "hit by a strike", "BARREL" => "caught by a barrel", "FALL" => "fell", "LEFT BEHIND" => "left behind", _ => "killed" }) + $" {WhenNow}";

    /// The same turn as the end of the mission: nobody had a turn to notice.
    string LastOfAll(string kia) => kia.EndsWith(WhenNow + ")") ? kia[..^1] + ", as the mission ended)" : kia;
}
