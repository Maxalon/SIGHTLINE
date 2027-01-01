using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// A POD THAT HAS NOT FIRED YET SHOOTS BACK. In missions 3 to 6 one mission in four passed at STANDARD without two hostile shots: pods of two or three, each met alone
// and shot in the squad's own turn. Now the first of them to fall in the squad's turn is answered: one mate who sees a soldier fires at once, at whoever did it if
// they can be hit, once a pod. A squad slow enough to be shot at has paid already and never meets the rule. Pinned, dazed and broken hostiles do not answer,
// nor does a boss: a mid-boss that has fired no longer holds at half (Bosses.Holds).
// Killed by a shot or by a frag, with the barrels that frag sets off. A barrel shot at, fire, a shove and a fall are not answered: nobody is there to be shot at for it.
// SIGHTLINE_RETURNFIRE=0; or the first mission it holds in.
public partial class Grid
{
    /// This board once blasts at `at` have chewed the cover the squad knows of (GrenadeAnim.Explode, Game.DetonateBarrel).
    public Grid Blown(IEnumerable<(int x, int y)> at)
    {
        var g = (Grid)MemberwiseClone(); g.Tiles = (TileType[,])Tiles.Clone(); g.CoverHp = (int[,])CoverHp.Clone(); g.CoverSeed = (int[,])CoverSeed.Clone();
        foreach (var (bx, by) in at)
            for (int x = bx - GrenadeAnim.Radius; x <= bx + GrenadeAnim.Radius; x++) for (int y = by - GrenadeAnim.Radius; y <= by + GrenadeAnim.Radius; y++)
                if (InBounds(x, y) && Near(bx, by, x, y, GrenadeAnim.Radius) && Vision.At(x, y) != Vision.Unseen) g.DamageCover(x, y, HighCoverHp);
        return g;
    }
}

public partial class Game
{
    public static int ReturnFrom = 3;
    /// What heat adds from mission 5 on (Heat.Answer): having fired is no reason to hold any more. 1: a group answers once a turn. 2: two mates answer every kill, each once a turn.
    int Answering => Mode == GameMode.Campaign && ReturnFrom > 0 && Run.MaxMissions >= 10 && _run.Mission >= Sightline.Heat.AnswerFrom ? Sightline.Heat.Answer(_run.HeatLevel) : 0;
    /// For the briefing; null where a group answers as it does at STANDARD.
    string KeenLine => Answering switch { 0 => null, 1 => "THEY SHOOT BACK — each group answers a kill once a turn, even after it has fired", _ => "THEY SHOOT BACK — two mates answer every kill, each once a turn" };
    static bool ReturnsFire(int mission) => ReturnFrom > 0 && mission >= ReturnFrom;

    /// Those of `d`'s pod who would answer for it now, the best shot first; empty when nobody would.
    List<Unit> Avengers(Unit d, Unit by, bool asleepToo = false, bool seenOnly = false, HashSet<Unit> gone = null)
    {
        var none = new List<Unit>();
        if (Mode != GameMode.Campaign || !ReturnsFire(_run.Mission) || Phase != Phase.PlayerTurn || d.Team != Team.Enemy || d.PodId < 0 || by is not { Team: Team.Player }) return none;
        var pod = Enemies.Where(e => e.PodId == d.PodId).ToList();
        int keen = Answering;
        if (keen == 0 ? pod.Any(e => e.HasFired) : keen == 1 && pod.Any(e => e.AnsweredOn == _turnCount)) return none;
        return pod.Where(e => e != d && (keen == 0 || e.AnsweredOn != _turnCount) && gone?.Contains(e) != true && e.Alive && (e.Active || asleepToo) && (!seenOnly || Vision.Shows(e)) && !e.IsBoss && !Bosses.Is(e) && Able(e)).Select(e => (e, v: Threatens(e, by))).Where(t => t.v > 0).OrderByDescending(t => t.v).Select(t => t.e).Take(Math.Max(1, keen)).ToList();
    }
    /// For the shot card: a shot with odds `o` can kill `d` (without `o`: taken as done), and somebody the squad SEES would answer. A dormant pod wakes at the shot and may lose its line as it scatters: may.
    public bool MateAnswers(Unit a, Unit d, ShotOdds? o = null) => AnswerWord(a, d, o) != null;
    public string AnswerWord(Unit a, Unit d, ShotOdds? o = null) => a != null && d != null && (o is not { } shot || CanKill(d, shot)) ? Says(Avengers(d, a, asleepToo: true, seenOnly: true).Count) : null;
    static string Says(int mates) => mates switch { 0 => null, 1 => AnswerSays, _ => TwoSay };
    bool CanKill(Unit d, in ShotOdds o) => Takes(d, Combat.MostDamage(d, o)) >= d.Hp;
    public const string AnswerSays = "a mate may shoot one of you", TwoSay = "two mates may shoot back";
    /// The same for a verb in hand: a frag, a PIERCE, a SWEEP, a SCYTHE or a CERTAIN SHOT on the tile it points at can kill somebody, and a mate who would live could answer.
    /// A frag wakes a sleeping pod only after it has gone off, unless it is what gives the squad away.
    public string ArmedAnswer()
    {
        if (Arming is not { } v || !TgtOk || Selected is not { } u) return null;
        var hits = new List<(Unit d, int lo, int hi)>();
        int Best(Unit e, ShotOdds o) => Takes(e, Combat.MostDamage(e, o));
        switch (v.Id)
        {
            case "grenade": BlastMarks(TgtX, TgtY, (p, caught, by) => { var (lo, hi) = BlastTakes(p, caught, by); hits.Add((p, lo, hi)); return ""; }).Count(); break;
            case "pierce": foreach (var e in OnLine(u, TgtX, TgtY).Where(Vision.Shows)) hits.Add((e, 0, Best(e, PierceOdds(u, e)))); break;
            case "sweep": foreach (var e in InSweep(u, Atlas.Dx(u.X, TgtX), TgtY - u.Y).Where(Vision.Shows).Take(SweepShots)) hits.Add((e, 0, Best(e, Combat.ComputeOdds(Grid, u, e)))); break;
            case "scythe": var way = ScythePath(u, TgtX, TgtY); foreach (var (e, at) in RunShots(u, way)) hits.Add((e, 0, Best(e, OddsFrom(u, way[at], e)))); break;
            case "certain": if (SeenUnitAt(TgtX, TgtY) is { } c) hits.Add((c, 0, Takes(c, CertainDamage(u, c)))); break;
        }
        var gone = hits.Where(h => h.lo >= h.d.Hp).Select(h => h.d).ToHashSet(); bool frag = v.Id == "grenade";
        var was = Grid; if (frag) Grid = Grid.Blown(BarrelsSetOff(TgtX, TgtY).Append((TgtX, TgtY)));       // it takes the cover first, and with it what hid somebody
        try { int most = hits.Where(h => h.hi >= h.d.Hp).Select(h => Avengers(h.d, u, asleepToo: !frag || SquadConcealed, seenOnly: true, gone).Count).DefaultIfEmpty(0).Max(); return Says(most) is { } say ? "IF ONE FALLS, " + say.ToUpperInvariant() : null; }
        finally { Grid = was; }
    }
    float Threatens(Unit e, Unit by)
    {
        bool Can(Unit p) => p.Alive && !p.Downed && !(p == Vip && CaptiveLocked) && CanTarget(e, p);
        float Worth(Unit p) => Combat.ExpectedDamage(p, Combat.ComputeOdds(Grid, e, p));
        return Can(by) ? 100 + Worth(by) : Players.Where(Can).Select(Worth).DefaultIfEmpty(0).Max();
    }
    /// Before the pod's nerve is tested: whoever is left answers first and breaks after.
    void ReturnFire(Unit d)
    {
        foreach (var mate in Avengers(d, ActiveAnim switch { ShotAnim s => s.A, GrenadeAnim g => g.Thrower, _ => null }))
            if (Retort(mate)) { mate.HasFired = true; mate.AnsweredOn = _turnCount; _ktAnswers++; AiTele.Add("returnfire"); }
    }
}
