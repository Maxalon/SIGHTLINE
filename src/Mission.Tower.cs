using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE TOWER: act 2's place, a building of four to six floors on a small board (three in the first two missions). SIGHTLINE_ACT=2 or
// SIGHTLINE_TOWER=<floors> turns it on; without them nothing in this file runs. The why: docs/TOWER.md. The
// grid of floors: src/Storeys.cs.
//
// The ground floor is the board's main site, and every floor over it is the `Upper` of the one below, the last
// one being the roof. A floor is an authored DECK: rooms, furniture, openings, and holes. The same 16x11 frame
// holds all of them, and every other floor is mirrored, so what leads up always starts on the far side from
// where it arrives: a floor is crossed, not passed.
//   THE STAIR   inside, along the north wall, behind doors. Nobody sees who is on it.
//   THE LADDER  outside, from balcony to balcony on the south front. The street sees it, and so does the floor.
//               On every second floor the next ladder hangs beside the last (RunsOn): a few steps in and out again.
//   THE GAP     where a deck has a hole, a ladder under its edge: the short way, through the middle of the fight.
//
// Util.Hash3 only, never a draw from Util.Rng.
public static partial class Mission
{
    public const int TowerW = 16, TowerD = 11;                          // a floor, without its balcony
    public const int TowerBoardW = 28, TowerBoardH = 20, TowerX = 6, TowerY = 4;
    const int TowerCorner = 6;                                          // the squad's landing, this much further south than on other boards
    public const int TowerLow = 4, TowerHigh = 6, TowerFrom = 3;        // floors with the roof; the first mission that may have a tall one
    public const int OpeningFloors = 3;                                 // the building of the missions before that: a lobby, a floor, the roof
    public static int TowersCleared, TowersShut;                        // telemetry: SettleTower took furniture out / could not help

    /// How many floors this mission's building has, roof included. 0: no tower.
    public static int TowerFloors(int mission, Objective obj, int seed) => TowerFloors(mission, obj, seed, Storeys.Act2 ? 2 : 1);
    public static int TowerFloors(int mission, Objective obj, int seed, int act)
    {
        if (!Acts.Of(act).Towers && Storeys.Tower == 0) return 0;
        if (!Storeys.Enabled || !Heights.Enabled || !Rooms || !RoomObjectives || !Edges.Enabled) return 0;
        if (mission >= Run.MaxMissions) return !Storeys.RoofFinale || !Game.FinaleStages || obj != Objective.Decapitate ? 0 : Storeys.Tower > 0 ? Math.Clamp(Storeys.Tower, TowerLow, TowerHigh) : RoofFloors;
        if (mission < TowerFrom) return Storeys.Opening && Acts.Of(act).Towers && obj != Objective.Defend ? OpeningFloors : 0;
        if (obj == Objective.Defend) return 0;
        if (Storeys.Tower > 0) return Math.Clamp(Storeys.Tower, 3, TowerHigh);
        // taller later in the run, when there are the pods to be on the floors; it does not make a mission harder (docs/TOWER.md)
        return TowerLow + (mission > 5 ? 1 : 0) + (int)(Util.Hash3(seed, 0x70E, mission) & 1);
    }

    public sealed partial class Site
    {
        /// More than one floor over the ground.
        public bool Tower => Upper?.Upper != null;
        /// This place, then every floor over it.
        public IEnumerable<Site> Floors { get { for (var s = this; s != null; s = s.Upper) yield return s; } }
        /// Where the exit is on a roof: a pad of two by four.
        public IEnumerable<(int x, int y)> Pad()
        {
            foreach (var t in Tiles.Where(t => Plan[t.x - X, t.y - Y] == 'p').OrderBy(t => t.x * 100 + t.y)) yield return t;
        }
    }

    // ── the decks ───────────────────────────────────────────────────────────────────────────────────────
    // Rooms: capitals are rooms behind HIGH walls, 'r' and 'p' open roof, '~' a hole with a rail round it, ':' a
    // hole without one. Stuff: o low, # high, B barrel. Openings as in a Shell. Glass: windows out of every four
    // stretches of outside wall. What every deck has (stairwell, balcony, where the ways arrive) is added by Lay.
    sealed record Deck(string Name, int Glass, (int x, int y) Seat, string[] Rooms, string[] Stuff, string Openings)
    {
        /// How far it reaches past the house on the west and on the east, and on the north; and its raised ground (src/Mission.Roof.cs).
        public (int x, int y) Out;
        public string[] Raise;
        /// A ground floor: the names of the first floors it goes with, '_' for a space.
        public string Under = "";
    }

    static readonly Deck Lobby = new("LOBBY", 2, (8, 5), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "BBBBAAAAAAAACCCC",
        "BBBBAAAAAAAACCCC",
        "BBBBAAAAAAAACCCC",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA" }, new[] {
        "................",
        "......o.........",
        ".o...#....#...o.",
        ".o.....oo.....o.",
        "................",
        "................",
        "..o..#....#..o..",
        "................",
        "....oo....oo....",
        ".#............#.",
        "................" },
        "3,3E+ 1,4S+ 12,3W+ 14,4S+ 0,6W+ 0,7W+ 15,6E+ 15,7E+ 7,10S+ 8,10S+ 6,0N+ 0,3Wo 15,3Eo 4,10So 11,10So") { Under = "OFFICES VAULT" };

    // The other ground floors (Run.MapRule 2, docs/TOWER.md section 20). Each asks for another way in. '=' is ground under the house and
    // open to the street: no wall between the two. `Under`: the floors over it that it belongs to (GroundOf).
    static readonly Deck[] Grounds =
    {
        // open on four sides, two rows of pillars and nothing else: seen from everywhere, crossed from pillar to pillar
        new("PILLAR HALL", 3, (8, 5), Rep(11, "AAAAAAAAAAAAAAAA"), new[] {
        "................",
        "................",
        "..#..#..#..#..#.",
        "................",
        ".o............o.",
        "....o.#...#.o...",
        "................",
        "..#..#..#..#..#.",
        "................",
        "...oo......oo...",
        "................" },
        "0,4W. 0,5W. 15,4E. 15,5E. 7,10S. 8,10S. 4,0N+") { Under = "ATRIUM VAULT" },

        // blind walls and one gate four tiles wide with crates behind it, or a small door and the long way round
        new("LOADING DOCK", 0, (8, 5), Cat(Rep(2, "AAAAAAAAAAAAAAAA"), Rep(4, "BBBBBAAAAAAAAAAA"), Rep(5, "AAAAAAAAAAAAAAAA")), new[] {
        "................",
        "......##........",
        ".o....##....##..",
        ".o..........##..",
        "...o....B.......",
        ".......##..oo...",
        "................",
        "..##........##..",
        "..##..oo....##..",
        "......oo........",
        "................" },
        "8,10S. 9,10S. 10,10S. 11,10S. 0,8W+ 0,3W+ 4,4E+ 7,0N+ 15,2E+ 4,2Eo") { Under = "PLANT" },

        // four shops with a door and a window each on the street, and an arcade behind them
        new("SHOPFRONTS", 1, (8, 3), Cat(Rep(5, "AAAAAAAAAAAAAAAA"), Rep(6, "BBBBCCCCDDDDEEEE")), new[] {
        "................",
        "................",
        "..o...##...o....",
        "..o........o..o.",
        "......oo........",
        "................",
        "................",
        ".oo..oo..oo..oo.",
        "................",
        "...o...#...#...o",
        "................" },
        "1,10S+ 6,10S+ 9,10S+ 14,10S+ 0,10So 2,10So 5,10So 7,10So 8,10So 10,10So 13,10So 15,10So 2,5N+ 5,5N+ 10,5N+ 13,5N+ 7,8E. 0,2W+ 15,2E+") { Under = "OPEN_PLAN ATRIUM" },

        // a corridor through the middle, shut rooms on both sides: doors and corners, nobody sees far
        new("BACK ROOMS", 1, (7, 5), Cat(Rep(4, "BBBBBCCCCCAAAAAA"), Rep(2, "AAAAAAAAAAAAAAAA"), Rep(5, "DDDDDEEEEEEFFFFF")), new[] {
        "................",
        ".oo...o.....o...",
        "......o.......o.",
        "...o............",
        "....o......o....",
        ".........o......",
        "................",
        ".oo....#....oo..",
        ".......o....o...",
        "..#..o....o...#.",
        "................" },
        "0,4W+ 0,5W+ 15,5E+ 7,10S+ 2,0N+ 2,3S+ 7,3S+ 9,1E+ 2,6N+ 6,6N+ 13,6N+ 10,8E+ 4,8E.") { Under = "PLANT BROKEN_FLOOR VAULT" },

        // two halves with one door between them and glass beside it: the stair is in the one, the ladder hangs outside the other
        new("SPLIT LOBBY", 2, (11, 5), Rep(11, "AAAAAAAABBBBBBBB"), new[] {
        "................",
        "..o..........o..",
        ".....o....#.....",
        ".oo......o...#..",
        ".....#..........",
        "..............o.",
        ".oo.....o....o..",
        "....o.....#.....",
        "................",
        "..#...o.....oo..",
        "................" },
        "7,8E+ 7,2Eo 7,3Eo 7,5Eo 7,6Eo 0,5W+ 5,10S+ 2,0N+ 15,5E+ 10,10S+") { Under = "OFFICES OPEN_PLAN" },

        // the house stands on columns: the front is street, and the rooms begin seven tiles in
        new("COLONNADE", 2, (8, 3), Cat(Rep(7, "AAAAAAAAAAAAAAAA"), Rep(4, "================")), new[] {
        "................",
        "................",
        "..o...##...o....",
        "..o............o",
        "....o.....oo....",
        ".o....o.......o.",
        "................",
        "................",
        ".....o.....o....",
        ".#..#..#..#..#..",
        "................" },
        "3,6S+ 8,6S+ 12,6S+ 5,6So 6,6So 10,6So 0,3W+ 15,3E+ 5,0N+") { Under = "OFFICES BROKEN_FLOOR" },
    };

    static readonly Deck Roof = new("ROOF", 0, (9, 5), new[] {
        "rrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrppr",
        "rrrrrrrrrrrrrppr",
        "rrrrrrrrrrrrrppr",
        "rrrrrrrrrrrrrppr",
        "rrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrr",
        "rrrrrrrrrrrrrrrr" }, new[] {
        "................",
        "......##....o...",
        "......##........",
        "..o........o....",
        "..o..o..........",
        "........##......",
        "........##.o....",
        "..##............",
        "..##...o........",
        "......o....##...",
        "................" },
        "");

    /// The same roof with the pad nearer the middle. With the long ladder the old pad was 5 tiles further from the task than
    /// before; here it is as far as it was.
    static readonly Deck RoofPad = Roof with { Seat = (9, 5), Rooms = Roof.Rooms.Select((r, y) => y is >= 3 and <= 6 ? "rrrrrpprrrrrrrrr" : new string('r', TowerW)).ToArray() };

    /// The room a tower is climbed for: a strongroom in the middle, two doors, a corridor round it.
    static readonly Deck Vault = new("VAULT", 1, (8, 5), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAVVVVVVVVAAAA",
        "AAAAVVVVVVVVAAAA",
        "AAAAVVVVVVVVAAAA",
        "AAAAVVVVVVVVAAAA",
        "AAAAVVVVVVVVAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA" }, new[] {
        "................",
        "................",
        "..o....o....o...",
        "......#.........",
        "..........o.....",
        ".o............o.",
        ".....o..........",
        ".........#......",
        "..o.........o...",
        ".......oo.......",
        "................" },
        "4,5W+ 11,4E+ 6,7S+ 9,3No");

    // The other rooms under the roof (Run.MapRule 4, docs/TOWER.md section 22): every tall tower had the same one there, four missions running.
    static readonly Deck[] Vaults =
    {
        Vault,
        // the room on one side, stacks in front of it, a guard room at its back
        new("ARCHIVE", 1, (12, 5), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAVVVVVVV",
        "AAAAAAAAAVVVVVVV",
        "AAAAAAAAAVVVVVVV",
        "AAAAAAAAAVVVVVVV",
        "AAAAAAAAAVVVVVVV",
        "AAAAAAAAAVVVVVVV",
        "AAAAAAAAAGGGGGGG",
        "AAAAAAAAAGGGGGGG",
        "AAAAAAAAAGGGGGGG" }, new[] {
        "................",
        ".............o..",
        "..##..o.........",
        "..........o...o.",
        ".....##.........",
        ".o..............",
        "..##............",
        "......o...o...o.",
        "................",
        "..o..o.......o..",
        "................" },
        "9,4W+ 12,2N+ 11,7S+ 9,9W+ 9,6Wo"),
        // glass all round it: seen from every side of the floor, and seeing it
        new("CONTROL ROOM", 1, (8, 5), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "BBBAAAAAAAAAACCC",
        "BBBAAVVVVVVAACCC",
        "BBBAAVVVVVVAACCC",
        "BBBAAVVVVVVAACCC",
        "BBBAAVVVVVVAACCC",
        "BBBAAAAAAAAAACCC",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA" }, new[] {
        "................",
        ".....oo.........",
        "..............o.",
        "......o.........",
        ".o..............",
        "................",
        ".............o..",
        ".o....#..o......",
        "................",
        "..o..#....#..o..",
        "................" },
        "5,6W+ 10,3E+ 5,4Wo 10,5Eo 6,3No 7,3No 8,6So 9,6So 2,4E+ 1,7S+ 13,5W+ 14,2N+"),
        // three rooms in a row across the house: into the middle one only through the others
        new("CELL BLOCK", 1, (8, 5), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "BBBBBVVVVVVCCCCC",
        "BBBBBVVVVVVCCCCC",
        "BBBBBVVVVVVCCCCC",
        "BBBBBVVVVVVCCCCC",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA" }, new[] {
        "................",
        "......o.........",
        "...o.......#..o.",
        "................",
        "o.........o...o.",
        "...o............",
        "............o...",
        "...o.o....o.....",
        "................",
        ".#...oo...#...o.",
        "................" },
        "2,4N+ 1,7S+ 13,4N+ 14,7S+ 4,6E+ 10,5E+ 7,4No"),
    };
    /// The room under the roof under Run.MapRule 4: the campaign shuffles the four once and goes through them, a second try gets the next one.
    static Deck VaultOf(int seed, int mission, bool redeploy) => Vaults.Select((d, i) => (d, h: Util.Hash3(seed, 0x7A17, i))).OrderBy(p => p.h).ElementAt((mission + (redeploy ? 1 : 0)) % Vaults.Length).d;
    public static bool IsVault(string floor) => Vaults.Any(d => d.Name == floor);
    public static int VaultPlans => Vaults.Length;

    static readonly Deck[] Middles =
    {
        new("OFFICES", 2, (8, 4), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "BBBBBCCCCCCDDDDD",
        "BBBBBCCCCCCDDDDD",
        "BBBBBCCCCCCDDDDD",
        "BBBBBCCCCCCDDDDD",
        "AAAAAAAAAAAAAAAA",
        "EEEEEEEEFFFFFFFF",
        "EEEEEEEEFFFFFFFF",
        "EEEEEEEEFFFFFFFF",
        "EEEEEEEEFFFFFFFF" }, new[] {
        "................",
        "......o.........",
        "................",
        ".oo....o....oo..",
        "......o.......o.",
        "................",
        "...o.......o....",
        "................",
        "..oo..#..#..oo..",
        ".....o....o.....",
        "................" },
        "2,2N+ 3,5S+ 8,2N+ 6,5S+ 13,2N+ 12,5S+ 0,6Wo 15,6Eo 1,7N+ 6,7N+ 9,7N+ 14,7N+ 7,9E+ 4,4Eo 10,3Eo"),

        new("OPEN PLAN", 4, (8, 5), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAGGGGA",
        "AAAAAAAAAAAGGGGA",
        "AAAAAAAAAAAGGGGA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA" }, new[] {
        "................",
        "................",
        "..oo...oo.......",
        "..oo...oo....o..",
        "............oo..",
        ".....#..........",
        "..oo......#.....",
        "..oo...oo....oo.",
        ".......oo....oo.",
        "................",
        "................" },
        "11,4W+ 14,5S+ 11,3Wo 11,5Wo 11,3No 12,3No 13,3No 14,3No 11,5So 12,5So 13,5So 14,3Eo 14,4Eo 14,5Eo"),

        new("ATRIUM", 3, (3, 5), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAA~~~~~~AAAAA",
        "AAAAA~~~~~~AAAAA",
        "AAAAA~~~~~~AAAAA",
        "AAAAA~~~~~~AAAAA",
        "AAAAA~~~~~~AAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA" }, new[] {
        "................",
        "....#......#....",
        ".......oo.......",
        ".o............o.",
        "................",
        "................",
        "................",
        ".o............o.",
        "................",
        "....#..oo..#....",
        "................" },
        ""),

        new("BROKEN FLOOR", 2, (4, 5), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "BBBBBBAAAAAAAAAA",
        "BBBBBBAA:::AAAAA",
        "BBBBBBA:::::::::",
        "BBBBBBAA::::::::",
        "BBBBBBAAA:::::::",
        "AAAAAAAAAA::::AA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA" }, new[] {
        "................",
        "......o..#......",
        "...........o....",
        ".o...........#..",
        ".o..............",
        "................",
        "................",
        "....#..o......o.",
        ".........o......",
        "..o...o....#....",
        "................" },
        "5,3E. 5,4E+ 2,6S+ 3,2N+ 15,8E. 15,7E."),

        new("PLANT", 1, (8, 8), new[] {
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA",
        "AAAAAAAAAAAAAAAA" }, new[] {
        "................",
        "................",
        "..###..##..###..",
        "..###..##..###..",
        "........B.......",
        "................",
        ".##..###...##.o.",
        ".##..###...##...",
        "..B..........B..",
        ".....o...o......",
        "................" },
        ""),
    };

    /// Which decks a tower is made of, from the ground up.
    static List<Deck> Decks(int key, int n, bool finale = false, bool task = true, List<Deck> dealt = null)
    {
        // three floors: the strongroom if there is something to fetch, else one with a hole, where the lobby and the floor over it fight each other
        if (n < 4) return new() { Lobby, task ? Vault : dealt?[0] ?? Middles.Where(Holed).OrderBy(d => Util.Hash3(key, 0x3DEC, d.Name.Length)).First(), Storeys.NearPad ? RoofPad : Roof };
        var mid = dealt ?? Enumerable.Range(0, Middles.Length).OrderBy(i => Util.Hash3(key, 0x3DEC, i)).Take(Math.Max(1, n - 3)).Select(i => Middles[i]).ToList();
        // a hole is worth something with a floor to look down on, so one with a hole goes over one without
        for (int i = 1; i < mid.Count; i++) if (Holed(mid[i - 1]) && !Holed(mid[i])) (mid[i - 1], mid[i]) = (mid[i], mid[i - 1]);
        var all = new List<Deck> { Lobby }; all.AddRange(mid); all.Add(Vault); all.Add(finale ? Helideck : Storeys.NearPad ? RoofPad : Roof);
        return all;
    }
    /// What is wrong with the decks as they are written. For TOWERTEST.
    public static IEnumerable<string> DeckTrouble()
    {
        foreach (var d in Middles.Concat(Grounds).Concat(Vaults).Append(Lobby).Append(Roof).Append(RoofPad).Append(Helideck))
        {
            int w = TowerW + 2 * d.Out.x, h = TowerD + d.Out.y;
            if (d.Rooms.Length != h || d.Stuff.Length != h || d.Raise is { } up && up.Length != h || d.Rooms.Concat(d.Stuff).Concat(d.Raise ?? d.Stuff).Any(r => r.Length != w)) yield return $"{d.Name} is not {w}x{h}";
            else if (d.Rooms[d.Seat.y][d.Seat.x] is '~' or ':') yield return $"{d.Name}: the seat is over a hole";
        }
    }
    static bool Holed(Deck d) => d.Rooms.Any(r => r.Contains('~') || r.Contains(':'));

    static int TowerKey(int seed, int mission, bool redeploy) => (int)(Util.Hash3(seed, mission, redeploy ? 0x70B : 0x70A) & 0x7fffffff);
    static List<Deck> TowerDecks(int seed, int mission, Objective obj, int n, bool redeploy, int rule)
    {
        var all = Decks(TowerKey(seed, mission, redeploy), n, mission >= Run.MaxMissions, obj is not (Objective.Eliminate or Objective.Decapitate), rule > 0 ? DealtDecks(seed, mission, n, redeploy) : null);
        if (mission >= Run.MaxMissions) return all;
        if (Storeys.Ground >= 0 && Storeys.Ground <= Grounds.Length) all[0] = Grounds.Append(Lobby).ElementAt(Storeys.Ground);
        else if (rule > 1) all[0] = GroundOf(seed, mission, redeploy ? TowerDecks(seed, mission, obj, n, false, Math.Min(rule, 3))[1] : all[1], redeploy);
        if (rule > 3 && all.IndexOf(Vault) is >= 0 and var under) all[under] = VaultOf(seed, mission, redeploy);
        return all;
    }
    public static string[] GroundNames => Grounds.Append(Lobby).Select(d => d.Name).ToArray();
    /// The ground floor under Run.MapRule 2. The campaign shuffles the seven once and every mission has two of them to choose from, the
    /// next two: three missions in a row share none. It takes the one that belongs under its first floor; a second try gets the other one,
    /// whatever stands over it. The finale keeps the LOBBY.
    static Deck GroundOf(int seed, int mission, Deck first, bool redeploy)
    {
        var seven = Grounds.Append(Lobby).Select((d, i) => (d, h: Util.Hash3(seed, 0x6D0, i))).OrderBy(p => p.h).Select(p => p.d).ToList();
        Deck a = seven[2 * mission % seven.Count], b = seven[(2 * mission + 1) % seven.Count];
        bool Fits(Deck d) => d.Under.Split(' ').Contains(first.Name.Replace(' ', '_'));
        return (Fits(b) && !Fits(a)) != redeploy ? b : a;
    }
    /// The ordinary floors of a building under Run.MapRule 1. The campaign shuffles the five once, and every mission starts two further
    /// on, so the next building has other ones and mostly shares none; a second try starts one further on. Of the two with a
    /// hole that a building of three floors may have, mission 2 gets the one that neither mission 1 had nor mission 3 will have.
    static List<Deck> DealtDecks(int seed, int mission, int n, bool redeploy)
    {
        var five = Enumerable.Range(0, Middles.Length).OrderBy(i => Util.Hash3(seed, 0x3DEF, i)).Select(i => Middles[i]).ToList();
        Deck At(int i) => five[(i + (redeploy ? 1 : 0)) % five.Count];
        if (n >= 4) return Enumerable.Range(0, Math.Max(1, n - 3)).Select(i => At(2 * mission + i)).ToList();
        var holed = five.Where(Holed).OrderBy(d => d == five[2 * TowerFrom % five.Count] ? 0 : 1).ToList();
        return new() { holed[mission == 1 != redeploy ? 0 : ^1] };
    }
    /// The floors of a mission's building by name, from the ground up; null where it has none.
    public static string[] TowerFloorNames(int seed, int mission, Objective obj, int act, int rule, bool redeploy = false) =>
        TowerFloors(mission, obj, seed, act) is > 0 and var n ? TowerDecks(seed, mission, obj, n, redeploy, rule).Select(d => d.Name).ToArray() : null;

    /// The whole building: the ground floor, with every other floor hanging on it. Pure, so CONTINUE builds it again.
    public static List<Site> PlanTower(int seed, int mission, Objective obj, int n, bool redeploy = false, int? rule = null)
    {
        int key = TowerKey(seed, mission, redeploy);
        int turn = (int)(Util.Hash3(key, 0xF11B, 0) & 1);
        var decks = TowerDecks(seed, mission, obj, n, redeploy, rule ?? Run.NewMapRule); n = decks.Count;
        _raised.Clear(); var floors = new List<Site>(); var rungs = Rungs(n, turn);
        for (int f = 0; f < n; f++)
        {
            var s = Lay(decks[f], f, n, ((f + turn) & 1) != 0, key, f > 0 ? rungs[f - 1] : -1, rungs[f]);
            if (f > 0) floors[f - 1].Upper = s;
            floors.Add(s);
        }
        if (mission >= Run.MaxMissions && Storeys.RelayAtLadder) floors[RelayFloors(n)[0]].Seat = ByTheLadder(floors[RelayFloors(n)[0]], floors[RelayFloors(n)[0]].X + rungs[RelayFloors(n)[0]]);
        for (int f = 0; f + 1 < n; f++)
        {
            var (s, u) = (floors[f], floors[f + 1]); bool flip = ((f + turn) & 1) != 0;
            (int x, int y) At(int lx, int ly) => (s.X + (flip ? TowerW - 1 - lx : lx), s.Y + ly);
            int dir = flip ? -1 : 1;
            (s.Foot, s.Low, s.High, s.Dir) = (At(11, 0), At(12, 0), At(13, 0), (dir, 0));
            s.Ladders.Add((s.X + rungs[f], s.Y + TowerD, 0, -1));
            Gap(s, u, key + f);
            var land = s.Over(s.High.x + s.Dir.x, s.High.y);
            u.Doors.Add((land.x, land.y, s.High.x, s.High.y));
            foreach (var l in s.Ladders) { var o = s.Over(l.x + l.dx, l.y + l.dy); u.Doors.Add((o.x, o.y, l.x, l.y)); }
        }
        for (int f = 0; f < n - 2; f++) floors[f].GoalUp = true;        // what the squad came for is under the roof
        return new() { floors[0] };
    }

    /// The fire ladder of this floor does not start across the front but beside where the last one arrives: in by
    /// one door and out by the next, 4 tiles instead of 12. Whoever is on that floor is left behind, and may follow.
    public static bool RunsOn(int f, int n) => Storeys.LongLadder && (f & 1) != 0 && f < n - 2;

    /// The column of the front, 0 to 15 from the west, on which the ladder up from each floor stands.
    static int[] Rungs(int n, int turn)
    {
        var at = new int[n];
        for (int f = 0; f < n; f++)
            at[f] = !Storeys.LongLadder || f == 0 ? ((f + turn) & 1) != 0 ? 12 : 3
                : RunsOn(f, n) ? at[f - 1] + (at[f - 1] < 8 ? 1 : -1) : at[f - 1] < 8 ? 9 : 6;
        return at;
    }

    /// One deck in its place: the authored rooms, and the parts every floor has. The ladder from below arrives at
    /// column `from` of the front, the one up stands at column `rung`, on a balcony of three tiles.
    static Site Lay(Deck d, int f, int n, bool flip, int key, int from, int rung)
    {
        // `ox`, `oy`: where the house's own corner is on this deck. Only the finale's roof reaches past it
        var (ox, oy) = d.Out; int w = TowerW + 2 * ox, deep = TowerD + oy, h = deep + 1;
        int x0 = f == 0 ? TowerX : TowerBoardW + 1 + (f - 1) * (TowerW + 1), y0 = TowerY - oy;
        var s = new Site { Main = true, Name = d.Name, X = x0, Y = y0, W = w, H = h, Out = ox, Plan = new char[w, h] };
        bool roof = f == n - 1, ground = f == 0; var raw = new char[w, h]; var stuff = new char[w, h];
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) { raw[x, y] = y < deep ? d.Rooms[y][x] : ' '; stuff[x, y] = y < deep ? d.Stuff[y][x] : '.'; }
        if (!ground) { raw[ox, oy] = raw[ox + 1, oy] = 'S'; raw[ox + 2, oy] = raw[ox + 3, oy] = '!'; }
        if (!roof) { raw[11, 0] = raw[12, 0] = raw[13, 0] = 'U'; }
        int Fx(int x) => flip ? w - 1 - x : x;
        int step = (rung < 8) == RunsOn(f, n) ? 1 : -1, foot = Fx(rung + ox), door = Fx(rung + step + ox), last = Fx(rung + step * 2 + ox), land = Fx(Math.Max(0, from) + ox);
        if (!roof && !ground) raw[foot, TowerD] = raw[door, TowerD] = raw[last, TowerD] = 'b';

        char R(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? ' ' : raw[x, y];
        static bool Hole(char c) => c is '~' or ':' or '!'; static bool Solid(char c) => c != ' ' && !Hole(c);
        var kinds = new Dictionary<(bool v, int x, int y), EdgeKind>();       // unflipped, between (x-1,y)|(x,y) or (x,y-1)|(x,y)
        void Wall(bool v, int x, int y, char a, char b)
        {
            if (a == b || !Solid(a) && !Solid(b) || a is 'r' or 'p' && b is 'r' or 'p' || a is '=' or ' ' && b is '=' or ' ') return;
            EdgeKind k = a == '!' || b == '!' ? EdgeKind.High
                : a == '~' || b == '~' ? EdgeKind.Low
                : a == ':' || b == ':' ? EdgeKind.None
                : char.IsUpper(a) || char.IsUpper(b) ? EdgeKind.High : EdgeKind.Low;
            bool front = a is ' ' or '=' || b is ' ' or '=';
            if (k == EdgeKind.High && front && a != 'S' && b != 'S' && a != 'U' && b != 'U'
                && ((v ? y : x) + (int)(Util.Hash3(key, f, v ? 1 : 2) & 3)) % 4 < d.Glass) k = EdgeKind.Low;
            kinds[(v, x, y)] = k;
        }
        for (int y = 0; y < h; y++) for (int x = 0; x <= w; x++) Wall(true, x, y, R(x - 1, y), R(x, y));
        for (int x = 0; x < w; x++) for (int y = 0; y <= h; y++) Wall(false, x, y, R(x, y - 1), R(x, y));

        string ways = (ground ? "" : $" {ox + 1},{oy}E. {ox + 1},{oy}S+ {land},{deep - 1}S.") + (roof ? "" : " 11,0W+") + (ground || roof ? "" : $" {door},10S+");
        foreach (var o in (d.Openings + ways).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int comma = o.IndexOf(','); char side = o[^2], kind = o[^1];
            int lx = int.Parse(o[..comma]), ly = int.Parse(o[(comma + 1)..^2]);
            var at = side switch { 'E' => (true, lx + 1, ly), 'W' => (true, lx, ly), 'S' => (false, lx, ly + 1), _ => (false, lx, ly) };
            kinds[at] = kind switch { '+' => EdgeKind.Door, 'o' => EdgeKind.Low, _ => EdgeKind.None };
        }
        foreach (var ((v, x, y), k) in kinds) s.Edges.Add((v, x0 + (v ? (flip ? w - x : x) : Fx(x)), y0 + y, k));

        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++)
        {
            char c = raw[x, y]; s.Plan[Fx(x), y] = Solid(c) ? c : ' ';
            if (Solid(c)) s.Tiles.Add((x0 + Fx(x), y0 + y));
        }
        s.Seat = (x0 + Fx(d.Seat.x), y0 + d.Seat.y);
        if (ground)
            foreach (var ((v, x, y), k) in kinds)
            {
                if (k is not (EdgeKind.Door or EdgeKind.None)) continue;
                var a = v ? (x: x - 1, y) : (x, y: y - 1); var b = (x, y);
                static bool House(char c) => Solid(c) && c != '=';                    // open ground under the house is street: its ways in are the doors behind it
                bool ia = House(R(a.x, a.y)), ib = House(R(b.x, b.y)); if (ia == ib) continue;
                var (i, u) = ia ? (a, b) : (b, a);
                s.Doors.Add((x0 + Fx(i.x), y0 + i.y, x0 + (flip ? w - 1 - u.x : u.x), y0 + u.y));
            }
        // furniture stands clear of the seat, of every door and of the ways up and down
        var keep = new HashSet<(int, int)> { d.Seat, (11, 0), (12, 0), (13, 0), (ox + 1, oy), (ox + 1, oy + 1), (10, 0), (land, deep - 1), (land, deep - 2), (door, deep - 1), (foot, deep - 1) };
        foreach (var (dx, dy) in Four) keep.Add((d.Seat.x + dx, d.Seat.y + dy));
        foreach (var ((v, x, y), k) in kinds) if (k is EdgeKind.Door or EdgeKind.None) { keep.Add((x, y)); keep.Add(v ? (x - 1, y) : (x, y - 1)); }
        for (int x = 0; x < w; x++) for (int y = 0; y < h; y++)
            if (stuff[x, y] != '.' && Solid(raw[x, y]) && raw[x, y] != 'p' && !keep.Contains((x, y)) && Util.Hash3(key + f, x * 16 + y, 0x0DD) % 100 >= 10)
                _stuff[(x0 + Fx(x), y0 + y)] = stuff[x, y];
        if (d.Raise != null)
            for (int x = 0; x < w; x++) for (int y = 0; y < deep; y++)
                if (d.Raise[y][x] is var c && c != '.') { _raised[(x0 + Fx(x), y0 + y)] = !flip ? c : c == '>' ? '<' : c == '<' ? '>' : c; if (c != '1') _stuff.Remove((x0 + Fx(x), y0 + y)); }
        return s;
    }
    /// The furniture of the tower being planned, by atlas tile. Read by StampTower in the same build.
    static readonly Dictionary<(int x, int y), char> _stuff = new();

    /// The short way up: a ladder under the edge of a hole, and a gap in the rail over it.
    static void Gap(Site s, Site u, int key)
    {
        var spots = new List<(int x, int y, int dx, int dy, uint h)>();
        foreach (var t in s.Tiles)
        {
            var o = s.Over(t.x, t.y);
            if (u.Contains(o.x, o.y) || t == s.Low || t == s.High || t.y >= s.Y + TowerD) continue;
            foreach (var (dx, dy) in Four)
            {
                if (!u.Contains(o.x + dx, o.y + dy) || !s.Contains(t.x - dx, t.y - dy) || u.RegionAt(o.x + dx, o.y + dy) == 'b' || u.RegionAt(o.x + dx, o.y + dy) == 'S') continue;
                if (s.RegionAt(t.x, t.y) is 'U' or 'S' || s.RegionAt(t.x - dx, t.y - dy) != s.RegionAt(t.x, t.y)) continue;
                spots.Add((t.x, t.y, dx, dy, Util.Hash3(key, t.x * 64 + t.y, dx * 3 + dy)));
            }
        }
        if (spots.Count == 0) return;
        var p = spots.OrderBy(q => q.h).ThenBy(q => q.x * 100 + q.y).First();
        s.Ladders.Add((p.x, p.y, p.dx, p.dy));
        _stuff.Remove((p.x, p.y)); _stuff.Remove((p.x - p.dx, p.y - p.dy));
        var up = s.Over(p.x + p.dx, p.y + p.dy); _stuff.Remove(up);
        var e = p.dx != 0 ? (true, p.dx > 0 ? up.x : up.x + 1, up.y) : (false, up.x, p.dy > 0 ? up.y : up.y + 1);
        u.Edges.RemoveAll(q => (q.vert, q.x, q.y) == e); u.Edges.Add((e.Item1, e.Item2, e.Item3, EdgeKind.None));
    }

    // ── laying it down ──────────────────────────────────────────────────────────────────────────────────

    /// Every floor, its walls and its furniture, and the ladders' feet.
    static void StampTower(Grid g, Site ground, HashSet<(int, int)> occupied)
    {
        foreach (var s in ground.Floors)
        {
            if (s != ground)
            {
                int rx = g.AddStorey(TowerX - s.Out, s.W, (wx, y) => s.Contains(wx - TowerX + s.Out + s.X, y));
                if (rx != s.X) throw new InvalidOperationException($"the floor lies at {rx}, planned at {s.X}");
            }
            foreach (var (v, x, y, k) in s.Edges) if (v) g.SetEdgeV(x, y, k); else g.SetEdgeH(x, y, k);
            foreach (var t in s.Tiles)
            {
                if (!_stuff.TryGetValue(t, out char c) || occupied.Contains(t)) continue;
                if (c == 'B') g.Barrel[t.x, t.y] = true; else g.Tiles[t.x, t.y] = c == 'o' ? TileType.LowCover : TileType.HighCover;
            }
            foreach (var l in s.Ladders) { occupied.Add((l.x, l.y)); occupied.Add((l.x - l.dx, l.y - l.dy)); }
            foreach (var t in s.Tiles) occupied.Add(t);
        }
        _stuff.Clear();
    }

    /// The steps of every stair, and which way each ladder climbs.
    static void RaiseTower(Grid g, Site ground, HashSet<(int x, int y)> taken)
    {
        foreach (var s in ground.Floors) RaiseStair(g, s, taken);
        RaisePad(g);
    }

    /// The last word on the finished building: every tile of it can be walked to and away from, and so it can with
    /// the stairs shut and with the ladders shut. What stands beside a tile that is shut in goes; if that does not
    /// help, what stands on its floor and the one below.
    static void SettleTower(Grid g, Site ground, List<Unit> players)
    {
        if (players.Count == 0) return;
        for (int pass = 0; pass < 8; pass++)
        {
            var bad = TowerTrouble(g, ground, players[0].X, players[0].Y, out var shut);
            if (bad == null) { ClearFalls(g, ground); return; }
            if (pass == 7) { TowersShut++; return; }
            foreach (var s in ground.Floors)
                foreach (var t in s.Tiles)
                {
                    if (pass < 4 ? !shut.Any(q => Math.Abs(q.x - t.x) + Math.Abs(q.y - t.y) == 1) : pass < 6 && s != bad && s.Upper != bad) continue;
                    if (g.Tiles[t.x, t.y] is TileType.LowCover or TileType.HighCover || g.Barrel[t.x, t.y]) { g.Tiles[t.x, t.y] = TileType.Floor; g.Barrel[t.x, t.y] = false; g.SetCoverHp(t.x, t.y); }
                }
            TowersCleared++;
        }
    }

    /// Nothing stands where somebody lands who goes over an open edge with more than one floor under it: an edge that looks deadly is.
    static void ClearFalls(Grid g, Site ground)
    {
        if (!Storeys.FallKills) return;
        foreach (var s in ground.Floors.Skip(2))
            foreach (var (x, y) in s.Tiles)
                foreach (var (dx, dy) in Four)
                {
                    if (g.InBounds(x + dx, y + dy) || !g.IsFloor(x, y)) continue;
                    var t = g.Across(x, y, dx, dy); if (t.x < 0 || g.IsFloor(t.x, t.y) || g.LevelAt(x, y) - g.LevelAt(t.x, t.y) <= Heights.Max || Edges.BlocksMove(g.RimEdge(x, y, t.x, t.y))) continue;
                    if (g.Tiles[t.x, t.y] is not (TileType.LowCover or TileType.HighCover) && !g.Barrel[t.x, t.y]) continue;
                    g.Tiles[t.x, t.y] = TileType.Floor; g.Barrel[t.x, t.y] = false; g.SetCoverHp(t.x, t.y);
                }
    }

    /// The first floor with a tile that cannot be reached or left, by all ways or without one kind. Null: none.
    public static Site TowerTrouble(Grid g, Site ground, int fx, int fy, out List<(int x, int y)> tiles)
    {
        var steps = ground.Floors.Where(s => s.Upper != null).Select(s => s.High).ToHashSet();
        var rungs = ground.Floors.SelectMany(s => s.Ladders).Select(l => (l.x, l.y, way: g.Ways[l.x, l.y])).ToList();
        for (int leg = 0; leg < 3; leg++)                               // everything open, no stairs, no ladders
        {
            Func<int, int, bool> no = leg == 1 ? (x, y) => steps.Contains((x, y)) : null;
            if (leg == 2) foreach (var r in rungs) g.Ways[r.x, r.y] = WayUp.None;      // the climb goes, the tile stays
            var to = g.CostMap(fx, fy, no, out _, 99999); var back = g.CostMap(fx, fy, no, out _, 99999, toward: true);
            if (leg == 2) foreach (var r in rungs) g.Ways[r.x, r.y] = r.way;
            foreach (var s in ground.Floors)
            {
                tiles = s.Tiles.Where(t => g.IsFloor(t.x, t.y) && !(leg == 1 && steps.Contains(t)) && (to[t.x, t.y] < 0 || back[t.x, t.y] < 0)).ToList();
                if (tiles.Count > 0) return s;
            }
        }
        tiles = new(); return null;
    }

    // ── who stands where ────────────────────────────────────────────────────────────────────────────────

    /// The jobs in a tower. `Site` is a floor here. The guard of what the squad came for first, then somebody on the
    /// stairs, then the floors between, and whoever waits on the roof.
    static List<PodJob> TowerJobs(Objective o, int n)
    {
        PodJob G(int f) => new(PodRole.Guard, f);
        int top = n - 2, mid = Math.Max(1, (n - 1) / 2), low = 1;
        // the ground floor is not empty any more: a patrol walks it and the floor over it. The third pod waits on the
        // roof and comes down on a noise, or holds the middle of a building with six floors. The same for every task:
        // the charges of SABOTAGE lie on floors these jobs cover.
        if (Storeys.Held) return new List<PodJob> { G(top), new(PodRole.Patrol, 0), n > 5 ? G(mid) : new(PodRole.Reaction, n - 1), n > 5 ? new(PodRole.Reaction, n - 1) : G(1), G(0) }.Distinct().ToList();
        var l = o == Objective.Sabotage
            ? ChargeFloors(n).Select(G).Append(new(PodRole.Patrol, mid)).Append(new(PodRole.Reaction, n - 1)).ToList()
            : new List<PodJob> { G(top), new(PodRole.Patrol, low), G(mid), new(PodRole.Reaction, n - 1), G(low), G(0) };
        return l.Distinct().ToList();
    }

    /// The floors SABOTAGE puts its three charges on, the highest first.
    public static int[] ChargeFloors(int n) => n < 4 ? new[] { 2, 1, 0 } : new[] { n - 2, (n - 1) / 2, n <= 4 ? 0 : 1 };
}
