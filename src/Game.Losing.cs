using System.Collections.Generic;
using System.Linq;
using Raylib_cs;

namespace Sightline;

// WHAT A LOSS SAYS. A beginner's run was lost by hand (docs/FEATURES.md, "What a loss says"): the soldiers bled out with a medic beside them, under a field tip about
// frags, and neither the log nor the last sheet knew why. So: why a shot landed stands with the shot, who died stands in the log and under PLAYER TURN, no tip but
// TEND speaks while somebody bleeds, and the last sheet says what the fallen had in common and what the next run has of it.
public partial class Game
{
    /// Somebody lies there and nobody has stopped the bleeding.
    public bool SomebodyBleeds => Players.Any(p => p.Alive && p.Downed && !p.Stabilized && p.CarriedBy == null);
    bool _untended;                             // who bleeds out now has lain there without a hand
    /// The cards of the strip wait for that; those of the drill, where nothing is at stake, until TEND has been explained once.
    bool TendFirst => SomebodyBleeds && (_teaching || !NoPersist && !Display.TipSeen(10));
    string _diedSays; int _diedTurn = -1;       // who died since the squad last had its turn; the turn that opened with it

    /// Why a hostile's shot found one of the squad, in a word for the log; null where cover did what it could.
    public static string OpenTo(Unit d, ShotOdds o) => d.Team != Team.Player ? null : o.Flanked ? "flanked" : o.CoverLevel == 0 ? "no cover" : null;

    /// As somebody goes down: was it a shot they had no cover against?
    void NoteHowDown(Unit d) => d.DownedOpen = ActiveAnim is ShotAnim { A.Team: Team.Enemy } s && s.D == d ? OpenTo(d, s.Res.Odds) : null;
    static string DownSays(Unit d) => (d.DownedOpen switch { "flanked" => "Shot from the side, past their cover. ", "no cover" => "Shot with no cover. ", _ => "" })
        + "TEND them [E]: the bleeding stops, and they live if you win or carry them out";

    /// One of the squad is dead: the log, and the word under the next PLAYER TURN.
    void SayDead(Unit d)
    {
        string why = _expiringDown ? _untended ? "bled out, nobody had tended them" : "bled out, nobody was left standing" : null;
        Stats.Log(_turnCount, (int)Team.Enemy, $"{d.Name} IS DEAD" + (why == null ? "" : ": " + why), "KILL");
        if (!_expiringDown && Phase != Phase.EnemyTurn) return;       // it happened in the squad's own turn, in front of the player
        string says = d.Name + (why == null ? " is dead" : " " + why);
        _diedSays = _diedSays == null ? says : _diedSays + ". " + says;
    }
    void SayDiedUnderTurn()
    {
        if (_diedSays == null) return;
        _diedTurn = _turnCount; BannerSub = BannerSub == null ? _diedSays : _diedSays + ". " + BannerSub; BannerMax = BannerTimer = 3.4f; _diedSays = null;
    }

    /// The pointer on somebody who is down, on the board or on their card.
    public static string DownCard(Unit u) => u.CarriedBy != null ? $"{u.CarriedBy.Name} carries them: nothing can hurt them now. They live if you win or get them out."
        : u.Stabilized ? "The bleeding has stopped. They live if you win or carry them out; a CORPSMAN's PATCH gets them back up."
        : $"BLEEDING OUT: the count falls as each of your turns begins, and at 0 they are dead. Put somebody beside them and TEND [E], or PATCH them with a CORPSMAN.";

    // ── the last sheet ──
    /// What the fallen of a lost run had in common, where it is something the player can do otherwise.
    public static string LostBy(Run run)
    {
        int all = run.Memorial.Count, bled = run.Memorial.Count(f => f.Bled), open = run.Memorial.Count(f => f.Open); if (all == 0) return null;
        string Of(int n) => n == all ? all == 1 ? "The one who fell" : all == 2 ? "Both" : $"All {all}" : $"{n} of {all}";
        var l = new List<string>();
        if (open > 0) l.Add($"{Of(open)} went down with no cover against the shot");
        if (bled > 0) l.Add($"{(l.Count > 0 ? char.ToLowerInvariant(Of(bled)[0]) + Of(bled)[1..] : Of(bled))} bled out untended");
        return l.Count == 0 ? null : string.Join(", ", l);
    }
    /// The help a lost run leaves behind, in numbers. `tier` as Run.AssistLevel counts it.
    public static string SupportSays(int tier) => tier <= 0 ? null : $"every hostile has {tier} HP and {tier} aim less, until you win a run";
    public static string SupportAfter(Run run) => run.StartHeat > 0 ? null : SupportSays(System.Math.Min(Run.AssistMax, run.LossStreak));
    /// What this run was paid, part by part; what the bank buys now.
    public readonly List<(int Salvage, string What)> EndPay = new();
    public (bool Now, string Says)? EndReach;
    void NoteReach() { if (MetaProg.Deeds && !NoPersist) EndReach = MetaProg.Reach(SaveGame.LoadSalvage(), SaveGame.LoadUnlocks(), SaveGame.LoadBestHeatWon(), SaveGame.LoadAchievements()); }
    /// Salvage of this run, and what for.
    public string SalvageSays
    {
        get
        {
            int each = MetaProg.AchievementSalvage, all = EndSalvage + EndAchievements.Count * each; if (all == 0) return null;
            var parts = EndPay.Select(p => $"{p.Salvage} for {p.What}").ToList(); if (parts.Count == 0 && EndSalvage > 0) parts.Add($"{EndSalvage} for the run");
            if (EndAchievements.Count > 0) parts.Add($"{each * EndAchievements.Count} for the achievement{(EndAchievements.Count > 1 ? "s" : "")} {string.Join(" and ", EndAchievements)}");
            return $"{all} SALVAGE: " + string.Join(", ", parts);
        }
    }
    /// SIGHTLINE_PHANTOMWALKS=0: PHANTOM's ambush is there as soon as SLIPSTREAM is armed, without a step.
    public static bool PhantomWalks = true;
}
