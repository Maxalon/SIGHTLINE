namespace Sightline;

// A MID-BOSS ARRIVES. At first sight a WARDEN was a mark like any other: the one banner for a named boss comes once a run, and the BREAKER of the mission before had
// taken it. Now the first look at each mission's mid-boss, awake or not, gets one: its name, what it does and what answers it, with the picture and the brackets on it.
// Presentation only. Like every contact it asks Vision.Shows, so nothing is said of one the squad has not seen. The finale's boss has HVT SIGHTED.
public partial class Game
{
    const string ArrivalHead = "MID-BOSS: ";
    const float ArrivalStands = 3.6f, ArrivalRead = 1.6f;      // seconds: on show, and how long until it has been read
    bool _midMet;                       // once a mission; saved with it

    /// The mid-boss the banner on show is about.
    public Unit Arriving => BannerTimer > 0f && BannerText?.StartsWith(ArrivalHead) == true && _announced is { Alive: true } e && Vision.Shows(e) ? e : null;

    /// True when the banner was taken.
    bool MeetMidBoss()
    {
        if (_midMet) return false;
        foreach (var e in Enemies)
        {
            if (!e.Alive || e.IsBoss || !Bosses.Is(e) || !Vision.Shows(e)) continue;
            _midMet = true; _seenArchetypes.Add(e.Cls);
            if (_orders.Count > 0 && News() is { } why) StopMarch(why, "new contact: " + e.Name);     // the banner says who, the note how things stand, the log its name
            bool old = _oldNews; _oldNews |= _mkFoes.ContainsKey(e);      // the march has stopped for it already
            ShowBanner(ArrivalHead + e.Name, true, Audio.CueFor(Audio.GameEvent.Contact)); _oldNews = old;
            BannerSub = Bosses.Meets(e); BannerMax = BannerTimer = ArrivalStands; (_announced, _announcedPicks) = (e, _picks);
            return true;
        }
        return false;
    }

    /// Another banner takes the place of an arrival nobody can have read yet: it comes again when the place is free. Not after the boss' own rage, which says more.
    void ArrivalCut(string by) { if (Arriving is { Enraged: false } && BannerTimer > ArrivalStands - ArrivalRead) _midMet = by.StartsWith(_announced.Name); }
}
