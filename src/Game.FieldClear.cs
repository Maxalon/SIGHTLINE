namespace Sightline;

// THE WALK NOBODY DISTURBS ENDS SOONER. A good squad has shot everybody before it is home with the drive: in a STEAL at heat 0 the board was empty
// in nine wins out of ten with two or three turns still to walk. HACK and SABOTAGE always ended there, and now a STEAL does: the drive in a living
// soldier's hands, no hostile left, and whoever comes after the drive has come. A RESCUE too, with the captive free. SIGHTLINE_FIELDCLEAR=0; 1: the STEAL alone.
public partial class Game
{
    public static int FieldClear = 2;

    static bool ClearEnds(Objective o) => o == Objective.Steal && FieldClear > 0 || o == Objective.Rescue && FieldClear > 1;
    bool ClearedWithAsset => ExtractionLive && ClearEnds(Objective) && AliveEnemies().Count == 0 && (!WithdrawalLive || WithdrawalSpawned >= WithdrawalCap)
        && (Objective == Objective.Steal ? LootAboard || Carrier is { Alive: true, Downed: false } : AssetReached);

    void WinCleared()
    {
        if (Holds(true, WinCleared)) return;
        FinishExtraction();
        _run.Report.Insert(0, "FIELD CLEARED: no hostile is left and " + (Objective == Objective.Steal ? "the drive is in hand" : "the captive is free") + ", so the mission is won");
    }
}
