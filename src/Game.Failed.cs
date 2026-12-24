using System.Linq;

namespace Sightline;

// A MISSION CAN BE LOST WITHOUT THE RUN. SIGHTLINE_FAILFORWARD=0 restores "the captive dies, the run is over".
//
// The captive dies, everyone left has boarded without the captive or the drive, or the ground of a DEFEND is lost, and
// somebody is still on their feet: the squad pulls out and the campaign goes on. The price: no intel, no experience, no doctrine, no card reward, and whoever lies bleeding on
// the field is left there. With nobody on their feet it is a wipe, by the wipe's rules: the one emergency
// squad if it is unspent, else the end of the run. The last mission is never one of these.
public partial class Game
{
    public static bool FailForward = true;

    bool CanPullOut => FailForward && Mode == GameMode.Campaign && _run != null && _run.Mission < Run.MaxMissions
        && (Aboard.Any(a => a.Alive && !a.IsVip) || Players.Any(p => p.Alive && !p.Downed && !p.IsVip));

    void AssetDied(string title, string who)
    {
        if (CanPullOut) { PullOut(title); return; }
        if (FailForward && TryReinforcements()) return;
        LoseRun(title, $"The {who} died on mission {_run.Mission}.");
    }

    void PullOut(string why)
    {
        foreach (var a in Aboard) if (!Players.Contains(a)) Players.Add(a);
        Aboard.Clear();
        EnterBarracks(why);
    }

    void LeaveBehind(Unit p) { p.LastDotSource = "LEFT BEHIND"; KillUnit(p); }

    void PayNothing()
    {
        foreach (var u in _run.Squad) u.XpLast = null;
        ClearXpLedger();
    }
}
