using System.Linq;

namespace Sightline;

// A POD THAT HAS NOT FIRED YET SHOOTS BACK. In missions 3 to 6 one mission in four passed at STANDARD without two hostile shots: pods of two or three, each met alone
// and shot in the squad's own turn. Now the first of them to fall in the squad's turn is answered: one mate who sees a soldier fires at once, at whoever did it if
// they can be hit, once a pod. A squad slow enough to be shot at has paid already and never meets the rule. Pinned, dazed and broken hostiles do not answer,
// nor does a boss: a mid-boss that has fired no longer holds at half (Bosses.Holds).
// SIGHTLINE_RETURNFIRE=0; or the first mission it holds in.
public partial class Game
{
    public static int ReturnFrom = 3;
    static bool ReturnsFire(int mission) => ReturnFrom > 0 && mission >= ReturnFrom;

    /// Somebody of `d`'s pod who would answer for it now; null when nobody would.
    Unit Avenger(Unit d, Unit by, bool asleepToo = false, bool seenOnly = false)
    {
        if (Mode != GameMode.Campaign || !ReturnsFire(_run.Mission) || Phase != Phase.PlayerTurn || d.Team != Team.Enemy || d.PodId < 0 || by is not { Team: Team.Player }) return null;
        var pod = Enemies.Where(e => e.PodId == d.PodId).ToList();
        if (pod.Any(e => e.HasFired)) return null;
        return pod.Where(e => e != d && e.Alive && (e.Active || asleepToo) && (!seenOnly || Vision.Shows(e)) && !e.IsBoss && !Bosses.Is(e) && Able(e)).Select(e => (e, v: Threatens(e, by))).Where(t => t.v > 0).OrderByDescending(t => t.v).Select(t => t.e).FirstOrDefault();
    }
    /// For the shot card: `a` kills `d`, and somebody the squad SEES would answer. A dormant pod wakes at the shot and may lose its line as it scatters: may.
    public bool MateAnswers(Unit a, Unit d) => a != null && d != null && Avenger(d, a, asleepToo: true, seenOnly: true) != null;
    float Threatens(Unit e, Unit by)
    {
        bool Can(Unit p) => p.Alive && !p.Downed && !(p == Vip && CaptiveLocked) && CanTarget(e, p);
        float Worth(Unit p) => Combat.ExpectedDamage(p, Combat.ComputeOdds(Grid, e, p));
        return Can(by) ? 100 + Worth(by) : Players.Where(Can).Select(Worth).DefaultIfEmpty(0).Max();
    }
    /// Before the pod's nerve is tested: whoever is left answers first and breaks after.
    void ReturnFire(Unit d)
    {
        if (Avenger(d, ActiveAnim switch { ShotAnim s => s.A, GrenadeAnim g => g.Thrower, _ => null }) is not { } mate || !Retort(mate)) return;
        mate.HasFired = true; AiTele.Add("returnfire");
    }
}
