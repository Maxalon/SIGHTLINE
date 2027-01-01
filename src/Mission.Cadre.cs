namespace Sightline;

// ELITE CADRE, missions 5 to 8: the last of the force is one hostile more, and a specialist. It is what the rung costs since its HP from
// mission 7 went (Heat.Answer): a body that asks something instead of more of every body. It comes after every trim, so neither the early cut nor the
// floor of three can eat it, and it never depends on the size of the board. ELITE cards have two more and a named elite already, they get none.
public static partial class Mission
{
    public const int CadreFrom = 5, CadreTo = 8;
    /// How many more this mission gets; Game.SetupMission sets it with CurveMission.
    public static int CurveCadre;
    public static int CadreAt(int level, int mission, bool eliteCard) => mission is >= CadreFrom and <= CadreTo && !eliteCard && Run.MaxMissions >= 10 ? Heat.Cadre(level) : 0;

    /// SYNDICATE marks whom the others shoot at, LEGION hunts whoever stands alone, WARDENS shoot from afar. Hired guns bring them in turn.
    public static string CadreClass(int mission) => Combat.MissionFaction switch
    {
        Faction.Syndicate => "SPOTTER", Faction.Legion => "HUNTER", Faction.Wardens => "SNIPER",
        _ => (mission % 3) switch { 1 => "HUNTER", 2 => "SNIPER", _ => "SPOTTER" },
    };
    static Unit CadreUnit(int mission, int bump, int x, int y) => CadreClass(mission) switch
    {
        "HUNTER" => MakeHostile("JACKAL", "HUNTER", WeaponKind.Smg, 5 + bump, 60 + bump, 9, x, y),
        "SNIPER" => MakeHostile("VIPER", "SNIPER", WeaponKind.Sniper, 4 + bump, 62 + bump, 5, x, y),
        _ => MakeHostile("BEACON", "SPOTTER", WeaponKind.Smg, 5 + bump, 48 + bump, 6, x, y),
    };

    /// For the briefing, null when there is none.
    public static string CadreLine => CurveCadre == 0 ? null : "ELITE CADRE — one specialist more than below that heat: " + CadreClass(CurveMission) switch
    {
        "HUNTER" => "a JACKAL goes for whoever stands alone", "SNIPER" => "a VIPER shoots from far off, stay out of its sight", _ => "a BEACON marks whom the others shoot at",
    };
}
