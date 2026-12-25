using System;

namespace Sightline;

/// One act: a fresh run of Run.MaxMissions missions. `Card` is the line under the act's tab on the title, `Line` the one on the win card.
/// A hidden act is never named before it is open.
public sealed record ActRow(int Number, string Card, string Line, bool Towers = false, bool Hidden = false)
{
    public string Name => $"ACT {Number}";
    /// How it is opened: a win in the act before it.
    public string Locked => $"{Name}: win {(Number == 2 ? "a run" : $"act {Number - 1}")} to open it";
}

/// THE ACTS (docs/ACTS.md section 4). A new act is a new row. No screen may say how many there are.
/// Which act is being played belongs to the run (Run.Act), what is open to the profile (SaveGame.ActsOpen).
public static class Acts
{
    /// SIGHTLINE_ACTDOOR=0: no row on the title, nothing opens, a new run is act 1. A saved act 2 run still continues as one.
    public static bool Door = true;
    /// SIGHTLINE_BOTACT=<n>, headless only: a profile with act n open, and n chosen on the title.
    public static int BotAct;

    public static readonly ActRow[] All =
    {
        new(1, "Streets, yards and houses", "Streets, yards and houses."),
        new(2, "Up through buildings, floor by floor", "A fresh run. Most fights are inside a building: 3 floors at first, then towers of 4 to 6.", Towers: true),
    };

    public static bool Known(int n) => n >= 1 && n <= All.Length;
    public static ActRow Of(int n) => All[Math.Clamp(n, 1, All.Length) - 1];
    /// The act's name for a screen, or null where the game without the door named none.
    public static string Tag(int n) => Door || n > 1 ? Of(n).Name : null;
    /// The act the title may name as the next to open, or null.
    public static ActRow NextAfter(int open) => Known(open + 1) && !Of(open + 1).Hidden ? Of(open + 1) : null;
}
