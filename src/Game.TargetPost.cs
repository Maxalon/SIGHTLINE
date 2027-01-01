using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE TARGET STAYS. In a DECAPITATE the one the mission is about ran at the squad with its guards as soon as it was awake, and half of them were over by turn 2 with
// two thirds of the board unseen. Now it keeps to its post, and so does the group it stands with: awake they fight from there, take cover there, shoot at whoever they see,
// and come to no call. The squad has to go and get it. Nobody is added. Whoever flees still flees. Not in the finale (the boss has its own rules), not in a tower, not on the small board.
// SIGHTLINE_TARGETSTAYS=<tiles the target goes from its post>; its guards two more. 0: it comes, as before.
public partial class Game
{
    public static int TargetStays = 3;
    public static bool TargetAlone = true;      // its guards may come
    const int GuardsStray = 2;

    bool TargetPosted => TargetStays > 0 && HasHvt && Hvt.Alive && Mode == GameMode.Campaign && BigBoard && !Atlas.Tall && _run.Mission < Run.MaxMissions && _posts.ContainsKey(Hvt);
    /// The target and those who stand with it, for as long as it lives.
    internal bool KeepsPost(Unit e) => TargetPosted && (e == Hvt || !TargetAlone && e.PodId == Hvt.PodId) && _posts.ContainsKey(e);
    /// May it end a move there? Inside its ring, or nearer to its post than it is now (somebody has pushed it out, or it has fled and come to its senses).
    internal bool InPost(Unit e, int x, int y)
    {
        var (px, py) = _posts[e]; int d = Util.ChebyDist(x, y, px, py);
        return d <= TargetStays + (e == Hvt ? 0 : GuardsStray) || d < Util.ChebyDist(e.X, e.Y, px, py);
    }
    /// As the board is laid out: a target dealt a patrol stands guard instead, where it was put down.
    void PostTarget()
    {
        if (TargetStays <= 0 || Hvt == null || !_jobs.TryGetValue(Hvt.PodId, out var job)) return;
        _jobs[Hvt.PodId] = job with { Role = Mission.PodRole.Guard };
        foreach (var e in Enemies) if (e.PodId == Hvt.PodId) _posts[e] = (e.X, e.Y);
    }
    const string TargetStaysSays = "It does not leave its post: you have to go and get it.";
}
