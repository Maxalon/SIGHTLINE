using System.Linq;

namespace Sightline;

// THE WAY OUT IS HELD. In a STEAL or a HACK the first shots brought the patrol to the squad, everybody died at the first wall, and the
// mission ended with the task untouched. So one of the groups waits at the EVAC from the start (src/Mission.Garrison.cs) and no call fetches it, and the
// squad lands nearer to the task (Mission.LandingShift), because the patrol it used to meet on the way in is the group that waits. Nobody is added.
// It is a guard like any other: it fights whoever it sees, and goes back to its posts when it has lost them. SIGHTLINE_WAYHELD=0 is the old rule.
// In a tower the EVAC is on the roof, over the task: there half of the group at the task waits at the pad, and neither the terminal nor a fight on the floor below
// wakes it, because LinkRange and HackNoiseRange know nothing of floors (Mission.HoldTheRoof, SIGHTLINE_WAYTOWER=0).
public partial class Game
{
    internal bool HoldsTheExit(Unit e) => _jobs.TryGetValue(e.PodId, out var j) && j.Site == Mission.AtTheExit;
    /// Somebody still waits there; once awake they are in the fight like the rest, and no banner makes an exception of them.
    bool WayOutHeld => Enemies.Any(e => e.Alive && !e.Active && HoldsTheExit(e));
}
