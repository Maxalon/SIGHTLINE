using System;
using System.Linq;

namespace Sightline;

/// SIGHTLINE_STAKESTELE=1: one line per visit to the barracks, printed as the squad leaves it: what the last mission
/// cost in bodies, what was earned and spent, and who goes. It reads the run and changes nothing.
///   lost: the mission was lost and the run went on. kia, fresh: dead and newly wounded. hurt, left_hurt: wounded on
///   the way in and out. went_hurt, sat_hurt: of those, who is sent and who sits it out. sat_fit: a healthy soldier who sits.
public static class StakesTele
{
    public static bool On;
    static int _downs, _hurt, _intel, _slot = -1; static bool _open, _lost; static int _mission, _fresh, _kia; static string _went = "";
    public static void Fresh() { if (On) _fresh++; }
    public static void MissionBegins(Run run)
    {
        if (!On) return;
        if (_open && _slot == Stats.Slot)
        {
            var men = run.Squad.Where(u => u.Alive && !u.IsVip).ToList();
            Console.WriteLine($"STAKES slot {_slot} heat {run.StartHeat} m {_mission} lost {(_lost ? 1 : 0)} downs {Stats.Downs - _downs} kia {_kia} fresh {_fresh} hurt {_hurt} in {_intel} left {run.Intel} roster {men.Count} cap {run.DeployCapAt(run.Mission)} "
                + $"go {men.Count(u => !u.Benched)} left_hurt {men.Count(u => u.Wound > 0)} went_hurt {men.Count(u => u.Wound > 0 && !u.Benched)} sat_hurt {men.Count(u => u.Wound > 0 && u.Benched)} sat_fit {men.Count(u => u.Wound == 0 && u.Benched)}{_went}");
        }
        _open = false; _downs = Stats.Downs; _slot = Stats.Slot; _fresh = 0; _went = "";
    }
    public static void Note(string s) { if (On) _went += " " + s; }
    public static void BarracksOpens(Run run, bool lost, int kia)
    {
        if (!On) return;
        _open = true; _lost = lost; _mission = run.Mission; _kia = kia; _intel = run.Intel;
        _hurt = run.Squad.Count(u => u.Alive && u.Wound > 0);
    }
}
