using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// MISSION 2 OF ACT 1, on the small board. Freeing the captive there made no noise, so nine squads in ten walked a RESCUE or an ESCORT
// past sleeping pods and out. Now the small board keeps the big one's rules: taking the asset is loud, and in the campaign an ESCORT is a RESCUE.
// SIGHTLINE_SMALLASSET=0. An EVAC there was two turns past pods that never woke, not a shot in 98 of 100: it is a RESCUE as well, SIGHTLINE_SMALLEVAC=0.
// (As a STEAL it was lost one time in three, and with the pods told where the lift is, two in five.)
// And to give back what that costs: the first wave of a DEFEND of eight turns lands and only takes positions, so the squad sees where
// waves come from before one shoots. SIGHTLINE_FIRSTWAVE=<waves that do>, 0 for none.
public partial class Game
{
    public static bool SmallAsset = true;
    public static int FirstWave = 1;

    /// To free the captive or lift the drive gives the squad away.
    public bool AssetLoud => AssetAlarm && (Sites.Count > 0 || SmallAsset);
    public static bool SmallEvac = true;
    /// What the campaign plays on the small board for this card.
    static Objective OnSmall(Objective o) => ExtractionModel && (SmallAsset && o == Objective.Escort || SmallEvac && o == Objective.Evac) ? Objective.Rescue : o;

    void AssetNoise(int x, int y, string what)
    {
        if (!AssetLoud) return;
        bool hid = SquadConcealed; HackNoise(x, y);
        if (hid) { ShowBanner(what, false, Audio.SilentCue); BannerSub = "that was loud: they know you are here"; }
    }

    // the waves come as turns 3, 5, 7 end
    bool WaveTakesPosition(int turn) => !HoldLive && DefendWaveTurn(turn) && turn < 3 + 2 * FirstWave;
    /// A wave that has just landed and takes positions: the scatter of a pod that is surprised, and no turn. Everybody else acts.
    HashSet<Unit> TakePosition(int stood)
    {
        if (Enemies.Count == stood || !WaveTakesPosition(_turnCount)) return new();
        var wave = Enemies.Skip(stood).ToHashSet();
        foreach (var e in wave) e.Alert = AlertLevel.Unaware;
        foreach (int pod in wave.Select(e => e.PodId).Distinct()) ActivatePod(pod);
        return wave;
    }
}
