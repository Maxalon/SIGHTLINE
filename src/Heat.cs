using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE LADDER. One row a rung, cumulative; what a row's card says is written from its numbers, so it cannot lie.
// SIGHTLINE_LADDER=0 restores the ladder before it (Heat.BuildMods), its late HP and its unnamed extras from heat 4.
public static partial class Heat
{
    public static bool On = true;

    /// SIGHTLINE_HEATROW: one row that stands for the whole heat, whatever the level (to price a lever).
    public static HeatModifier Row;

    static readonly HeatModifier[] Ladder =
    {
        Rung("REINFORCED",       new() { EnemyDelta = 1 }),
        Rung("HARDENED",         new() { StatDelta = 1, Late = 2 }),
        Rung("SHORT FUSE",       new() { StatDelta = 1, Sight = 2 }),
        Rung("ELITE CADRE",      new() { AiTier = 1, Pursuit = 1, Late = 3 }),
        Rung("LINGERING WOUNDS", new() { HarshAttrition = true, FewRecruits = true, Late = 1 }),
        Rung("EXPOSED",          new() { Exposed = true, EnemyDelta = 1 }),
        Rung("RELENTLESS",       new() { LastSquad = true, EnemyDelta = 1 }),
        Rung("NO QUARTER",       new() { DmgDelta = 1 }),
    };

    /// RECRUIT's lighter opposition is for learning the game, so it ends here. To the end of the run it won most first runs.
    public const int EasedTo = 6;
    public static bool Eased(int level, int mission) => level < 0 && (!On || mission <= EasedTo);

    static HeatModifier Rung(string name, HeatModifier m) { m.Name = name; m.Desc = Words(m); return m; }

    /// SIGHTLINE_HEATCARDS=0: SKIRMISH, DAILY and LAST STAND quote the campaign's cards again.
    public static bool OwnCards = true;

    /// The part of a rung that is real in this mode, null when nothing is. A single fight has no barracks, no way out that is
    /// chased and no mission 7; LAST STAND builds its own waves, opens loud and takes from heat only toughness, focus fire and sight.
    public static HeatModifier In(HeatModifier m, GameMode mode) => !OwnCards || mode is not (GameMode.Skirmish or GameMode.Endless) ? m : new HeatModifier
    {
        Name = m.Name, AiTier = m.AiTier, Sight = m.Sight, StatDelta = mode == GameMode.Skirmish ? m.StatDelta : 0,
        EnemyDelta = mode == GameMode.Skirmish ? m.EnemyDelta : 0, DmgDelta = mode == GameMode.Skirmish ? m.DmgDelta : 0, Exposed = mode == GameMode.Skirmish && m.Exposed,
    };

    /// One card a rung, as this mode plays it. A rung that does nothing here says so.
    public static string Card(HeatModifier m, GameMode mode)
    {
        if (!OwnCards || !On || Row != null || mode is not (GameMode.Skirmish or GameMode.Endless) ) return m.Desc;
        if (m.EnemyDelta < 0) return mode == GameMode.Endless ? "A downed soldier holds 5 turns, not 3" : m.Desc;
        string s = Words(In(m, mode));
        int at = System.Array.IndexOf(Mods, m);      // LAST STAND: two points of toughness are one step of the waves, the first one counts
        if (mode == GameMode.Endless && at >= 0 && Game.WaveSteps(at + 1) > Game.WaveSteps(at)) s = "Tougher waves" + (s == "" ? "" : "; " + char.ToLowerInvariant(s[0]) + s[1..]);
        return s == "" ? "Campaign only, nothing here" : s;
    }

    /// Everything a level does to one fight of this mode, in one line; "" at STANDARD.
    public static string Together(int level, GameMode mode)
    {
        if (level < 0) return "One fewer hostile, each -1 HP and aim; a downed soldier holds 5 turns";
        var all = new HeatModifier();
        foreach (var m in Active(level).Select(m => In(m, mode)))
        { all.EnemyDelta += m.EnemyDelta; all.StatDelta += m.StatDelta; all.DmgDelta += m.DmgDelta; all.Sight += m.Sight; all.AiTier = System.Math.Max(all.AiTier, m.AiTier); all.Exposed |= m.Exposed; }
        return Words(all);
    }

    static string Words(HeatModifier m)
    {
        var w = new List<string>();
        if (m.EnemyDelta > 0) w.Add(m.EnemyDelta == 1 ? "+1 enemy" : $"+{m.EnemyDelta} enemies");
        if (m.StatDelta > 0) w.Add($"enemies +{m.StatDelta} HP and aim");
        if (m.DmgDelta > 0) w.Add($"enemies hit for +{m.DmgDelta}");
        if (m.Late > 0) w.Add($"enemies +{m.Late} HP from mission 7");
        if (m.Sight > 0) w.Add($"they spot you {m.Sight} tiles sooner");
        if (m.AiTier > 0) w.Add(m.AiTier == 1 ? "they focus fire" : "perfect focus fire");
        if (m.Pursuit > 0) w.Add("captives are chased in pairs");
        if (m.Frags > 0) w.Add("more grenades");
        if (m.HarshAttrition) w.Add("wounds linger");
        if (m.Exposed) w.Add("no ambush opener");
        if (m.NoReinforcements) w.Add("no replacement recruits");
        if (m.FewRecruits) w.Add("half the recruits");
        if (m.LastSquad) w.Add("no emergency squad");
        if (w.Count == 0) return "";
        string s = string.Join("; ", w);
        return char.ToUpperInvariant(s[0]) + s[1..];
    }

    public static int Sight(int level) => Active(level).Sum(m => m.Sight);
    public static string SightNote => !On ? "one less under heat's SHORT FUSE" : Ladder.FirstOrDefault(m => m.Sight > 0) is { } r ? $"{r.Sight} more under heat's {r.Name}" : "at any heat";
    public static int Late(int level) => Active(level).Sum(m => m.Late);
    public static bool FewRecruits(int level) => Active(level).Any(m => m.FewRecruits);
    public static bool LastSquad(int level) => Active(level).Any(m => m.LastSquad);
    public static int Pursuit(int level) => Active(level).Sum(m => m.Pursuit);
    public static int Frags(int level) => Active(level).Sum(m => m.Frags);

    /// "E,S,D,T,X,H,R,sight,late,pursuit,frags,few,last"; null when it does not read.
    public static HeatModifier ReadRow(string s)
    {
        var f = s.Split(','); var v = new int[13];
        if (f.Length != v.Length) return null;
        for (int i = 0; i < v.Length; i++) if (!int.TryParse(f[i], out v[i])) return null;
        return new HeatModifier { Name = "ROW", Desc = s, EnemyDelta = v[0], StatDelta = v[1], DmgDelta = v[2], AiTier = v[3], Exposed = v[4] != 0,
            HarshAttrition = v[5] != 0, NoReinforcements = v[6] != 0, Sight = v[7], Late = v[8], Pursuit = v[9], Frags = v[10],
            FewRecruits = v[11] != 0, LastSquad = v[12] != 0 };
    }
}
