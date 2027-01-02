using System;
using System.Collections.Generic;

namespace Sightline;

// PROGRAM HORIZON — Wave 6: CODEX / FIELD MANUAL (onboarding + legibility).
//
// A browsable in-game reference that surfaces the game's hidden depth (19 enemy archetypes, 5 classes,
// the perk / boon / contract / spec / trait / scar / weapon-mod / status vocabularies, and the objective
// rotation) so a new player can actually LEARN the systems. This is PRESENTATION/DATA ONLY: every entry
// is assembled from the EXISTING Name/Desc/Code static methods + enum iteration + a small hardcoded
// bestiary/class table whose blurbs are derived from the Ai.Plan behaviour comments in Mission.cs. It
// introduces NO balance content — nothing here is read by combat/AI/mission code.

/// One codex entry: a title, an optional short code chip, a wrapped-in-the-Hud description, and an
/// optional silhouette glyph key (a class/archetype string) drawn left of the text for ENEMIES/CLASSES.
public struct CodexEntry
{
    public string Title;
    public string Code;    // short chip (may be null/empty)
    public string Desc;
    public string Glyph;   // archetype/class string for Renderer.DrawCodexGlyph, or null for text-only
}

/// One category tab: a heading + its ordered entries.
public class CodexCategory
{
    public string Name;
    public List<CodexEntry> Entries = new();
    public bool HasGlyph;   // ENEMIES/CLASSES draw a silhouette preview per entry
}

/// Assembles the CODEX categories from existing game data. Pure data; safe to call any time.
public static class Codex
{
    /// The full ordered category list, rebuilt each call (cheap — cached by Game.BeginCodex on entry).
    public static List<CodexCategory> Build()
    {
        return new List<CodexCategory>
        {
            Category("FIELD CRAFT", FieldCraftEntries()),   // W11: the RULES tab, first — read this, win fights
            Category("VERBS & KEYS", VerbEntries()),        // W5: every action-bar verb + its hotkey
            Enemies(),
            Category("FACTIONS",    FactionEntries()),      // C1 (VOICE): who you are actually fighting
            Classes(),
            Category("PERKS",       PerkEntries()),
            Category("RANK VERBS",  RankVerbEntries()),
            Category("BOONS",       BoonEntries()),
            Category("CONTRACTS",   ContractEntries()),
            Category("SPECS",       SpecEntries()),
            Category("TRAITS",      TraitEntries()),
            Category("SCARS",       ScarEntries()),
            Category("GEAR", WeaponModEntries()),
            Category("STATUS",      StatusEntries()),
            Category("OBJECTIVES",  ObjectiveEntries()),
        };
    }

    static CodexCategory Category(string name, List<CodexEntry> entries, bool glyph = false)
        => new CodexCategory { Name = name, Entries = entries, HasGlyph = glyph };

    // ---------------- ENEMIES (bestiary) ----------------
    // One row per archetype. name = the enemy's in-mission callsign (from Mission.SelectArchetype);
    // Code = the archetype label; blurbs derive from the Ai.Plan behaviour comments in Mission.cs.
    // Glyph = the archetype string so Renderer.DrawCodexGlyph draws the exact board silhouette.
    static readonly (string Name, string Cls, string Blurb)[] Bestiary =
    {
        ("RAIDER",  "GRUNT",     "Rank-and-file rifleman. Advances behind cover; the baseline threat."),
        ("STALKER", "SCOUT",     "Fast SMG screen. Probes the line and closes to short range."),
        ("VIPER",   "SNIPER",    "Kites to range and seeks height; deadly at distance, weak up close."),
        ("SENTRY",  "TURRET",    "Immobile nest — never moves, holds overwatch for free. Flank or bypass it."),
        ("REAVER",  "BERSERKER", "Tanky shotgun rusher; charges the nearest soldier. Kill it before it lands."),
        ("WASP",    "DRONE",     "Hovers and ignores the target's cover; beelines in a straight line."),
        ("AEGIS",   "SHIELD",    "Frontal barrier gives full cover from the front — flank it or hit from above."),
        ("BREACH",  "SAPPER",    "Demolition trooper — closes on your cover and blows it apart. Deny its approach."),
        ("ORDERLY", "MEDIC",     "Support hostile that heals wounded allies. Focus it to stop the sustain."),
        ("OGRE",    "BRUISER",   "Heavy LMG bruiser — high HP, suppresses at medium range."),
        ("JACKAL",  "HUNTER",    "Flanker — seeks tiles that expose your soldiers' unprotected side."),
        ("HOPLITE", "LANCER",    "Formation trooper — bunches into a wall and presses forward. A grenade lure."),
        ("FERAL",   "HOUND",     "Fast swarmer; hunts your most-isolated soldier. Stay massed."),
        ("MORTAR",  "MORTAR",    "Back-line grenadier with a deep frag pouch. Lobs at clusters from cover."),
        ("BEACON",  "SPOTTER",   "Designator — paints your priority target, amplifying enemy focus-fire. Kill it first."),
        ("SIEGE",   "BOMBARD",   "Artillery — telegraphs a cover-ignoring 3x3 strike a turn ahead. Relocate or kill it."),
        ("WRAITH",  "STRIKER",   "Fast flanker that slips past overwatch and strikes your soldiers' exposed side. Body-block it or focus it."),
        ("HAZE",    "SCREENER",  "Back-line zoner — drops smoke on your firing lane to blind your shots. Reposition through the cloud, or kill it before it screens."),
        // SIGNAL W8 — morale contested: the banner anchor + the objective keeper.
        ("SIGNIFER", "WARBRINGER", "Standard-bearer — groups near its banner do not flee, or rally faster. Kill the banner first."),
        ("SEXTON",  "CUSTODIAN",  "Objective keeper — walks to the terminal or a blown charge and undoes one step of your progress each turn. Screen it out or shoot it first."),
        // FUL-8 — movement contested: the Wardens lane-holder (the enemy-side mirror of BRACE [B]).
        ("SARISSA", "PIKEMAN",   "Lane-holder — plants a braced cone over a movement lane and STAGGERS the first soldier through: reduced damage, but your action is denied. It is your own BRACE talent. Break its watch, go around the cone, or feed it a cheap step first."),
        // towers only (src/Mission.TowerBodies.cs)
        ("PORTER",  "DOORMAN",   "Traps one stair or ladder with a live wire: the first soldier to use it takes 3 damage, then the wire is spent. Towers only. His gun covers the other way up. He moves the trap to where he last saw or heard you, never back to a way he gave up. Pin, daze or kill him and the wire is dead."),
        // SIGNAL W5: every named boss (BREAKER/BULWARK/WARDEN mid-bosses; WARLORD/SIEGELORD/
        // SPYMASTER finales) shares Cls "ELITE" — one bestiary row covers the family, and the
        // blurb now names the faction signatures so the manual matches the new climax kits.
        ("NAMED BOSS", "ELITE",  "Boss with a name of its own — tough, carries grenades, and rages at low HP. On the way: MARSHAL and BREAKER rage, BULWARK has a shield in front, WARDEN shells marked tiles. At the end: WARLORD rages, SPYMASTER has the shield, SIEGELORD the shells. Go round a shield, step off marked tiles, and burst down one in a rage."),
    };

    /// Set by Game.BeginCodex: this player has act 2 open, or is in it. The tower's page and its body wait for that.
    public static bool Towers;
    static bool KnowsTowers => Towers || Storeys.Act2 || Storeys.Tower > 0;

    static CodexCategory Enemies()
    {
        var e = new List<CodexEntry>();
        foreach (var b in Bestiary)
            if (b.Cls != "DOORMAN" || !Acts.Door || KnowsTowers) e.Add(new CodexEntry { Title = b.Name, Code = b.Cls == "ELITE" ? "SEVEN OF THEM" : b.Cls, Desc = b.Blurb, Glyph = b.Cls });
        return Category("ENEMIES", e, glyph: true);
    }

    // ---------------- bestiary accessors (W11: teach it where it's played) ----------------
    // The HUD reads these to ID a hovered enemy (tooltip), banner a first contact, and name the
    // run-killer on the lose card — one source of truth, so the in-fight text can't drift from
    // the manual. All keyed by the archetype string (Unit.Cls).

    /// The archetype's in-mission callsign ("SNIPER" -> "VIPER"). Falls back to the class string.
    public static string NameFor(string cls)
    {
        foreach (var b in Bestiary) if (b.Cls == cls) return b.Name;
        return cls ?? "";
    }

    /// The one name of this body, on its tag, in the banner and on its card. A named boss goes by its own and not by the family's.
    public static string Called(Unit e) => e.Cls == "ELITE" && !string.IsNullOrEmpty(e.Name) ? e.Name : NameFor(e.Cls);
    /// The head of its card: the name and what it is. "ELITE" said nothing the first words under it do not say.
    public static string CardTitle(Unit e) => e.Cls == "ELITE" ? Called(e) : $"{(string.IsNullOrEmpty(e.Name) ? NameFor(e.Cls) : e.Name)} — {e.Cls}";
    /// The same where only the class is known.
    public static string CalledClass(string cls) => cls == "ELITE" ? "A NAMED BOSS" : $"{NameFor(cls)} ({cls})";

    /// The full bestiary blurb for an archetype ("" for an unknown class).
    public static string BlurbFor(string cls)
    {
        foreach (var b in Bestiary) if (b.Cls == cls) return b.Blurb;
        return "";
    }

    /// Harness read: what a NEW CONTACT banner says under its name, of every kind.
    public static System.Collections.Generic.IEnumerable<string> Blurbs() { foreach (var b in Bestiary) if (BlurbClause(b.Cls) is { Length: > 0 } c) yield return b.Cls == "ELITE" ? c : $"{b.Cls} — {c}"; }

    /// The blurb's FIRST clause (up to the first '.' or ';') — the terse in-fight ID line.
    public static string BlurbClause(string cls)
    {
        string b = BlurbFor(cls);
        if (string.IsNullOrEmpty(b)) return "";
        int cut = b.IndexOfAny(new[] { '.', ';' });
        return cut > 0 ? b.Substring(0, cut) : b;
    }

    /// The blurb's counterplay clause — the LAST sentence (most blurbs end on the "what to do
    /// about it" beat). A single-sentence blurb returns whole, minus the trailing period.
    public static string TipFor(string cls)
    {
        string b = BlurbFor(cls);
        if (string.IsNullOrEmpty(b)) return "";
        var parts = b.TrimEnd('.').Split('.');
        string tip = parts[parts.Length - 1].Trim();
        return tip.Length > 0 ? tip : b;
    }

    // ---------------- FIELD CRAFT (W11: the rules tab) ----------------
    // Every doctrine of the fight in one place, in the order a new player needs them. HARD RULE:
    // each number below is the REAL constant the combat code applies — interpolated from the
    // public consts where one exists (Combat.*, Game.*), literal only where the source is inline
    // (cover Defense 20/40 in Grid.CoverInfo; the exposed +18 crit in Combat.ComputeOdds). A wrong
    // number in a rules manual is worse than none; keep these honest when tuning.
    static List<CodexEntry> FieldCraftEntries()
    {
        var e = new List<CodexEntry>();
        void Add(string title, string code, string desc)
            => e.Add(new CodexEntry { Title = title, Code = code, Desc = desc });

        Add("THE BOARD", "WHAT IS DRAWN",
            "ROUND markers are yours, DIAMONDS hostile, the GOLD hexagon is who you protect. Hollow \"?\" has not noticed " +
            "you, \"!\" is looking, filled is fighting; an ORANGE double edge is a boss. A dashed hollow mark is where a " +
            "hostile was LAST SEEN, not where it is. A DASHED CIRCLE at the landing is a group heard on the way in: they stood somewhere inside it, and may have walked on. "+
            "Shot at from OUT OF SIGHT: red marks beside the soldier point down the line it " +
            "came along, with the kind of gun and roughly how far. Put a wall or smoke between, or move until you see who it is.");
        Add("THE LINES", "POINT FIRST",
            "SOLID line: one action. DASHED: both. Point at a tile to weigh it: SHIELDS on its edges are its cover - half " +
            "for LOW, full for HIGH, RED if a hostile in view flanks it - and thin lines run to the hostiles you could " +
            "shoot from there. RED ground is under fire.");
        Add("SPECIAL GROUPS", "FROM MISSION 3",
            "One group, two from mission 7, fights by a rule of its own. The war map and the briefing name it, so pick the " +
            "route and the gear for it. " + string.Join(" ", System.Linq.Enumerable.Select(Answers.Kinds, k => $"{Answers.Name(k)}: {Answers.Advice(k)}.")));
        Add("COVER", "-20/-40",
            "End every move beside a block. LOW cover costs the attacker 20 aim; HIGH costs 40. " +
            "In the open you read EXPOSED: +18 crit against you.");
        Add("HUNKER", "DIG IN",
            "Spend the rest of a turn digging in: a further -25 aim against you, and you cannot be crit. " +
            "Strongest layered onto cover, but even in the open it blunts aim and voids the crit.");
        Add("FLANKING", "NO COVER",
            "Cover only faces the shot. Fire from a side the block does not face and the target is FLANKED: " +
            "its cover is void and the EXPOSED +18 crit applies. Your own sides obey the same rule.");
        // C4 "EIGHT BIOMES ARE PAINT" — three biomes now change the fight, on three different axes.
        // They live in FIELD CRAFT rather than a tab of their own because they are cover / movement /
        // sight rules, and that is the tab the player already reads to learn cover, movement and sight.
        // GATED on Terrain.Enabled (C4 review): with SIGHTLINE_BIOMEMECH=0 the field manual used to
        // document three mechanics that did not exist, which is the worst thing a manual can do.
        if (Terrain.Enabled)
        {
            Add("UNDERGROWTH", "VERDANT",
                "The fern mats on a VERDANT board are LOW COVER FROM EVERY ANGLE - but only against fire from more than " +
                Terrain.FoliageMinDist + " tiles away. It cannot be flanked, and high ground still sees over it. " +
                "The counter is to CLOSE: inside " + Terrain.FoliageMinDist + " tiles the ferns are worth nothing. Works for both sides.");
            Add("SLICK ICE", "TUNDRA",
                "The frost drifts on a TUNDRA board are slick: stepping onto ice costs HALF a step, so a drift is a fast lane " +
                "that reaches roughly twice as far. Watch the move line bulge along it - and remember the hostiles ride it too.");
            // C4 review: "costs extra movement" does not predict "you cannot cross on one walk".
            // Say the real number — 2 + VentStepExtra half-tiles against a Mobility-4 soldier's
            // budget of 8 — because that IS the decision the player is being asked to make.
            Add("THERMAL VENTS", "MAGMA",
                "The fissure on a MAGMA board vents steam: NOTHING SEES ACROSS A VENT (it blocks line of sight like smoke, and " +
                "gives no cover at all), and touching one sets you alight. Stepping ONTO a vent costs " +
                (2 + Terrain.VentStepExtra) + " half-tiles - a full-mobility soldier's ENTIRE walk, so crossing takes both " +
                "actions and a wounded one cannot cross at all. The gaps in the crack are the fords.");
            // P16 GROUND TRUTH — the two the docket named as the cheapest to make real, on two axes
            // the layer did not use: one that changes what the board IS, one that changes what a
            // step COSTS.
            if (Terrain.NewGround)
            {
            Add("RIFT", "VOID",
                "The chasms on a VOID board are HOLES: NOTHING CROSSES A RIFT. But it is not a wall - sight and fire " +
                "cross it as if it were open floor, and it gives NO COVER to anyone, on it or beside it. A rift turns " +
                "a room into lanes without hiding a thing. The gaps in a chasm are the BRIDGES, and there is always " +
                "at least one: the board is checked, and a rift that would cut the map in two is never laid.");
            Add("SOFT SAND", "ARID",
                "The basins on an ARID board drag. Stepping ONTO sand costs " + Terrain.SandStepOrth + " half-tiles " +
                "instead of 2 (a diagonal " + Terrain.SandStepDiag + " instead of 3), so a full-mobility soldier " +
                "crosses two sand tiles in one action instead of four of open floor. It is the exact inverse of " +
                "TUNDRA's ice, and like ice it is movement only: no cover, no sight change. Going around is often " +
                "faster - and the hostiles work that out too, off the same map you do.");
            }
            // C4 review: a player cannot tell "this room has no rule" from "this room's rule is
            // undocumented". The manual has to say the silence is deliberate.
            Add("PLAIN GROUND", Terrain.NewGround ? "3 ROOMS" : "5 ROOMS",
                (Terrain.NewGround ? "STEEL, ASH and NEON have" : "STEEL, ARID, ASH, VOID and NEON have") +
                " NO ground rule - their floor is ordinary in every way. " +
                "If the mission banner names no ground, there is none. " +
                (Terrain.NewGround
                   ? "The other five - VERDANT, TUNDRA, MAGMA, VOID and ARID - all change the fight."
                   : "Only VERDANT, TUNDRA and MAGMA change the fight."));
        }
        Add("DIAGONALS", "CORNERS",
            "A diagonal shot at range past ONE facing block is HALF cover (-10 low / -20 high). A TRUE corner " +
            "(blocks on BOTH facing sides) holds full cover. Adjacent, a diagonal slips a single corner entirely: a flank.");
        Add("HIGH GROUND", $"+{Combat.HighGroundAim}/+{Combat.HighGroundCrit}",
            $"Fire from raised terrain for +{Combat.HighGroundAim} aim and +{Combat.HighGroundCrit} crit — and you see OVER " +
            "the target's LOW cover." + " One level up or three, the bonus is the same.");
        Add("LEVELS", "0 TO 3",
            "Big boards have hills, terraces and roofs. UP is by a RAMP (one level, +1 tile) or a LADDER (any, +2 tiles) and nowhere else. " +
            "DOWN is over any edge for +1 tile, unhurt. The pointer names the level and the way.");
        Add("THE EDGE", "ROOFS",
            "The edge you stand at is LOW cover against anyone below. Two levels up, only the edge sees down and only the edge is seen: step back and " +
            "you are out of sight. A one-level step beside you is LOW cover, a two-level wall HIGH.");
        Add("FALLS", "1 A LEVEL",
            "Shove or grapple a body over an edge: 1 damage a level, never the last hit point, and it loses its overwatch. " +
            "Hands and blasts reach one level up or down, no further.");
        if (Storeys.Enabled) Add("UPSTAIRS", "A FLOOR",
            "Some buildings have a second floor. It counts as level 2, with everything that height gives. UP by the stair inside or a ladder outside; DOWN the same way, or over " +
            "the open side of the balcony. The floor stops sight, blasts and hands: windows and the balcony look out on the street, the stairwell looks down the stairs, nothing else sees through" + (Storeys.ThrowsNeedLine ? ", and a frag or a canister flies to another floor only where you can see there. " : ". ") +
            "[PageUp] / [PageDown] choose the floor you look at.");
        if (Storeys.Enabled && KnowsTowers) Add("THE TOWER", Storeys.Opening ? "3-6 FLOORS" : "4-6 FLOORS",
            "Every floor is two levels over the last. UP by the stair along the north wall (hidden), by the balcony ladder on the south front (exposed), or by a ladder under a hole in the floor above. " +
            (Storeys.LongLadder ? "In a building of 4 floors or more, on floor 1 (and on floor 3 of six), the next balcony ladder hangs beside the one you came up: a few steps, and whoever is on that floor is then below you. " : "") +
            (Storeys.Held ? "One group holds the floor under the roof, one walks the lowest floors. " : "") +
            (Storeys.Doorman ? "A way with a LIVE WIRE on it costs the first soldier who passes 3 hit points. " : "") +
            "DOWN the same way, or over an open edge, one floor at a time. A floor stops sight and shots; only through a hole do floors see each other" + (Storeys.ThrowsNeedLine ? ", and only there, or past the outside, does a frag or a canister fly to another floor. A BOMBARD's shells come down anywhere, after their warning" : "") + ". A shot is heard much further along a floor than through one. " +
            "Reinforcements come up from the floor below you" + (Storeys.PadPursuit ? "; those who come after a freed captive land on the pad's floor too, in turn" : "") + ". The SECTION on the right shows all floors and who is on them: click a row to look there. " +
            (Game.LastLook ? $"THE LAST ONES come looking where the task is to kill: with half of them dead and nobody in sight for {Game.QuietTurns} turns, those left walk the building floor by floor, and the section marks the floors where somebody is HEARD." : "") +
            (Game.LastLook && Game.EarlyLook ? " FROM 4 FLOORS UP they do not wait to be the last: once the squad is known and a turn begins with nobody in sight, everybody who is not fighting comes, about a floor a turn. They stay off the ground floor until half of them are dead and it stays quiet. Whoever guards the target stays. Wait for them at a stair, or go up another way." : "") +
            (Storeys.FallKills ? " A shove over a STRIPED EDGE is a fall of more than one floor, and it kills anybody." : "") +
            (Storeys.RoofFinale ? " The LAST FIGHT is on a roof with striped gaps in its parapet" + (Storeys.FallKills ? "." : ": a shove through one is the whole fall, and it kills anybody.") + Game.ShockCodex : ""));
        Add("THE MARCH", "ORDER",
            "Click a tile too far for this turn: that is an order, and nobody moves yet. END TURN, now MARCH ON, walks this turn's part and ends the turn, and so on each turn. WHOLE SQUAD under the roster, or [I], sends everybody with one click; " +
            "they keep together; at a stair the foremost go up first and make room. In a tower, click the arrow of a stair or ladder to climb it. A march costs what walking costs. It stops and says why as soon as there is something to decide, " +
            "goes round every danger you know of, and never starts with an awake hostile in sight. Whoever has no safe way stays, by name, and comes after once there is one. It cannot know what you have not scanned. Esc, a right click or HALT calls it off.");
        Add("CONCEALMENT", "AMBUSH",
            $"The squad starts hidden; groups hold and cannot escalate by sight. Spotted at range a group turns SUSPICIOUS (!), then ALERT. " +
            $"Stepping within {Game.BaseRevealRange} tiles of an alert foe ({Heat.SightNote}) — or any loud act — breaks stealth. " +
            $"The first shot from hiding is an AMBUSH: +{Combat.AmbushAim} aim, +{Combat.AmbushCrit} crit.");
        Add("REACTIONS", "OVERWATCH",
            $"OVERWATCH fires on the first mover in sight, at -10 aim. Press it twice to watch all round, or click a tile to " +
            $"watch only that way: a 90-degree lane at +{Combat.FocusOwAim} aim, blind outside it. A soldier with the BRACE talent " +
            "interrupts: a hit STAGGERS the mover - its actions this turn are denied - for half damage and no crit.");
        Add("GROUP MORALE", "FLEES",
            $"Cut a group to half its first strength and the survivors flee for {Game.RoutDuration} turns, " +
            "drop overwatch and shoot wild, then rally. Finishing one group beats winging two. In a tower where killing is the task the last one left does not flee: it comes for you. A named boss never breaks.");
        Add("PRESSURE", "CLOCK",
            $"On camp-friendly objectives (Eliminate / Hack / Decapitate) turtling is taxed: {Game.PressureGrace} grace turns (in a tower one more for every floor above the ground), " +
            $"then enemy aim climbs +{Game.PressureAimPerRung} per rung{(Heat.On ? "" : $" (+{Game.PressureAimPerRung + 1} at heat 4+)")} every {Game.PressureStep} turns " +
            $"(max {Game.PressureMax} rungs), with reinforcements from rung 2. Advance.");
        Add("GRAZE", "SAFETY NET",
            $"A shot that misses by {Combat.GrazeBand} or less GRAZES: minimum damage, no crit — never nothing. " +
            $"A {Combat.GrazeMinMiss}% true-miss window always remains. Each clean miss also banks " +
            $"+{Combat.StreakBonusPerMiss} aim (STEADYING, max +{Combat.MaxStreakBonus}) until you connect — " +
            "it is already counted in the HIT% you see.");
        Add("TEMPO", "FIRE & MOVE",
            "Firing costs 1 action and does NOT end the turn — shoot, then reposition, in either order. " +
            $"One full-aim shot per soldier per turn: a second is RUSHED at {Game.SnapAim} aim.");
        Add("SUPPRESSION", $"-{Combat.SuppressAim} AIM",
            $"Weight of fire pins a target: -{Combat.SuppressAim} aim, and a PINNED foe cannot dash. " +
            $"A sharpshooter's MARK is the mirror: the whole squad gains +{Combat.MarkAim} aim against the painted foe.");
                Add("GRAPPLE", $"{Game.GrappleReach} TILES",
            "The ASSAULT's signature moves a hostile one tile: beside you it is shoved away, two tiles off it is hauled toward you. " +
            "It BREAKS the target's overwatch and can strip its cover, and the lane opens for the rest of the squad. " +
            $"Blocked (a wall, another body) it deals {Combat.ShoveCollisionDamage} damage instead, plus {Combat.ShoveRammedDamage} " +
            "to whoever it was rammed into. 1 action, does NOT end your turn.");
        Add("FRAG", "1 / MISSION",
            "Every soldier carries one. It cannot miss, hits everyone in a 3x3 and breaks low cover. It costs 1 action and it is the " +
            "turn's attack: a soldier shoots OR throws, then may still move. It flies over cover and walls, but not through a floor.");
        Add("UTILITY ITEMS", "1 / MISSION",
            "From rank 2 a soldier has a second utility slot, issued with the class's own. A SINGLE charge per mission — the decision is when, not " +
            "whether. SMOKE (ranger) blocks line of sight and overwatch through the cloud for a few turns. " +
            "FLASH (assault) disorients everyone in the blast: -aim, and no overwatch next turn. " +
            "INCENDIARY (sharpshooter) sets a 3x3 fire field that denies ground, ignites foes and cooks barrels. " +
            "BARRICADE (gunner) drops low cover on an empty tile — cover where the map gave you none.");
                Add("TEND", "CARRY THE DOWNED",
            "Step beside a DOWNED soldier and TEND: the bleeding stops and they are lifted. Nothing can hurt them on a shoulder, but the " +
            "carrier moves at half speed and cannot attack. BOARD takes both out; a corpsman's PATCH gets them up; TEND again sets them down.");
        Add("TRAVERSE", "RANGER",
            "A RANGER's path hops low cover: point past the block and walk. It costs one tile more than open ground. Nobody else can, " +
            "unless the squad has FIELD DRILLS.");

        return e;
    }

    // ---------------- VERBS & KEYS (W5: the controls reference the game never had) ----------
    // Generated from Hud.VerbTable + Hud.VerbHelp — i.e. from the SAME switch the action bar's
    // hover tooltip reads — so a verb's help and its manual entry cannot drift apart. Before W5
    // there was no controls or keybinding reference anywhere in the product: `grep -rE
    // "CONTROLS|KEYBIND"` over src/ returned nothing, and the only route to a verb's explanation
    // was discovering that action-bar buttons have mouse-hover help.
    static List<CodexEntry> VerbEntries()
    {
        var e = new List<CodexEntry>();
        foreach (var v in Hud.VerbTable)
        {
            string help = Hud.VerbHelp(v.Id);
            if (string.IsNullOrWhiteSpace(help)) continue;
            e.Add(new CodexEntry { Title = v.Label, Code = "[" + v.Key + "]", Desc = help });
        }
        // The non-verb bindings. THE FRONT DOOR: generated from Hud.KeyTable (and the main-menu doors
        // from Hud.IntroDoors), the same rows SIGHTLINE_KEYTABLE prints for the README — so the manual,
        // the menu's plates and the README name one key set. Before this they were three prose
        // paragraphs here and a hand-typed table there, and the two disagreed on seven keys.
        string group = null; var desc = new System.Text.StringBuilder();
        void Flush()
        {
            if (group == null) return;
            e.Add(new CodexEntry { Title = group, Code = group == "MAIN MENU" ? "DOORS" : group == "CAMERA" ? "WHEEL" : group == "SELECTING & MOVING" ? "CLICK" : "KEYS", Desc = desc.ToString().Trim() });
            desc.Clear();
        }
        foreach (var k in Hud.KeyTable)
        {
            if (k.Group != group)
            {
                Flush(); group = k.Group;
                if (group == "MAIN MENU")
                    foreach (var d in Hud.IntroDoors)
                        desc.Append('[').Append(Hud.IntroDoorKey(d.Id)).Append("] ").Append(d.Label).Append(". ");
            }
            desc.Append('[').Append(k.Input).Append("] ").Append(k.Action).Append(". ");
        }
        Flush();
        return e;
    }

    // ---------------- FACTIONS (3 + the unaligned force) ----------------
    // RESONANCE C1 (VOICE): the three factions had mechanics (a combat warp, a gated roster, a
    // named capstone boss and a counter-prep item) and no identity anywhere in the game. The
    // dossier text lives in src/Voice.cs so the briefing card and this tab read ONE source, and
    // each dossier's FIELD RULE line interpolates the real Combat constant — the fiction cannot
    // drift from the rule. Faction.None is documented too: "no colours" is a real encounter type.
    static List<CodexEntry> FactionEntries()
    {
        var e = new List<CodexEntry>();
        // READING ORDER, not enum order: the three real opponents lead, and the unaligned
        // "no colours" force closes the tab. Faction.None is ordinal 0, so iterating the enum
        // would open the dossier tab on the faction that is defined by not being one.
        foreach (Faction f in new[] { Faction.Syndicate, Faction.Legion, Faction.Wardens, Faction.None })
            e.Add(new CodexEntry
            {
                Title = Voice.FactionEpithet(f),
                Code = f == Faction.None ? "UNALIGNED" : Run.FinaleBossName(f).ToUpperInvariant(),
                Desc = Voice.FactionDossier(f),
            });
        return e;
    }

    // ---------------- CLASSES (5) ----------------
    // Role line + the class's signature verb (name + Unit.AbilityDesc) pulled from AbilityKindFor.
    static readonly (string Cls, string Role)[] Classes_ =
    {
        ("ASSAULT",      "Front-line rifleman — pushes up and cracks open cover."),
        ("RANGER",       "Fast flanker — owns close range with a punchy shotgun."),
        ("SHARPSHOOTER", "Marksman — devastating at long range, weak point-blank."),
        ("GUNNER",       "Heavy weapons — top HP, suppresses and denies zones."),
        ("CORPSMAN",     "Field medic — the squad's only in-combat sustain."),
    };

    static CodexCategory Classes()
    {
        var e = new List<CodexEntry>();
        foreach (var c in Classes_)
        {
            var kind = Unit.AbilityKindFor(c.Cls);
            // reuse a stub Unit's AbilityName/AbilityDesc (derived from Cls) so the codex can't drift.
            var stub = new Unit { Cls = c.Cls };
            string verb = stub.AbilityName;
            string vdesc = stub.AbilityDesc;
            string desc = c.Role + (Run.RankTrack ? "\nSIGNATURE, FROM SQUADDIE: " : "\nSIGNATURE: ") + verb + " — " + vdesc;
            e.Add(new CodexEntry { Title = c.Cls, Code = verb, Desc = desc, Glyph = c.Cls });
        }
        return Category("CLASSES", e, glyph: true);
    }

    // ---------------- data-driven categories (iterate the enum) ----------------
    static List<CodexEntry> PerkEntries()
    {
        var e = new List<CodexEntry>();
        // iterate the FULL enum (incl. the retired-from-offers perks) so any already-earned perk is
        // documented; CODEXTEST asserts each has Name + Desc.
        // P26: ...but a retired perk is now MARKED. Four of these (Deadeye / Opportunist /
        // PointBlank / Vanguard) are undraftable AND unimplemented, and the manual was printing
        // their old mechanical text as live copy — a promise the game cannot keep. The Hud dossier
        // already had this right (src/Hud.cs:6369, "Only OFFERED perks get an arm"); this is the
        // surface that did not. CODEXTEST leg (perkRetired) is the gate.
        if (Specialist.On) e.Add(new CodexEntry { Title = "SPECIALIST", Code = "FOUR OF ONE LINE", Desc = Specialist.Rule });
        foreach (var row in Upgrades.All.Where(u => u.Kind == UpKind.Talent))
        {
            var p = (Perk)(row.Id - UpIds.PerkBase);
            bool offered = PerkDef.IsOffered(p);
            e.Add(new CodexEntry
            {
                Title = PerkDef.Name(p),
                Code  = PerkDef.Code(p),
                Desc  = offered ? PerkDef.Desc(p) : $"{PerkDef.RetiredTag} {PerkDef.Desc(p)}",
            });
        }
        return e;
    }

    /// Second verbs and capstones, class by class.
    static List<CodexEntry> RankVerbEntries() => Upgrades.All.Where(u => u.Kind is UpKind.Verb or UpKind.Capstone && !u.Retired).OrderBy(u => Array.IndexOf(ClassOrder, u.Classes)).ThenBy(u => u.Kind)
        .Select(u => new CodexEntry { Title = u.Name, Code = $"{u.Classes} - {(u.Kind == UpKind.Verb ? $"SERGEANT [7], EVERY {u.Cd} TURNS" : "CAPTAIN [8], ONCE A MISSION")}", Desc = u.Text + "." }).ToList();
    static readonly string[] ClassOrder = { "ASSAULT", "RANGER", "SHARPSHOOTER", "GUNNER", "CORPSMAN" };

    static List<CodexEntry> BoonEntries()
    {
        var e = new List<CodexEntry>();
        foreach (var b in BoonDef.All)
            e.Add(new CodexEntry { Title = BoonDef.Name(b), Code = BoonDef.Code(b), Desc = Upgrades.Out.Contains(UpIds.Of(b)) ? $"{PerkDef.RetiredTag} {BoonDef.Desc(b)}" : BoonDef.Desc(b) });
        return e;
    }

    static List<CodexEntry> ContractEntries()
    {
        var e = new List<CodexEntry>();
        foreach (Contract c in Enum.GetValues(typeof(Contract)))
            e.Add(new CodexEntry { Title = ContractDef.Name(c), Code = ContractDef.Code(c), Desc = ContractDef.Desc(c) });
        return e;
    }

    static List<CodexEntry> SpecEntries()
    {
        var e = new List<CodexEntry>();
        // skip Spec.None (the inert default — not a fork the player ever "has").
        foreach (Spec s in Enum.GetValues(typeof(Spec)))
        {
            if (s == Spec.None) continue;
            e.Add(new CodexEntry { Title = SpecDef.Name(s), Code = SpecDef.Code(s), Desc = SpecDef.Desc(s) });
        }
        return e;
    }

    static List<CodexEntry> TraitEntries()
    {
        var e = new List<CodexEntry>();
        foreach (Trait t in Enum.GetValues(typeof(Trait)))
            e.Add(new CodexEntry { Title = TraitDef.Name(t), Code = TraitDef.Code(t),
                                   Desc = TraitDef.Desc(t) + "  (earned by " + TraitDef.Feat(t) + ")" });
        return e;
    }

    static List<CodexEntry> ScarEntries()
    {
        var e = new List<CodexEntry>();
        foreach (Scar s in Enum.GetValues(typeof(Scar)))
            e.Add(new CodexEntry { Title = ScarDef.Name(s), Code = ScarDef.Code(s),
                                   Desc = ScarDef.Desc(s) + "  (left by " + ScarDef.Trauma(s) + ")" });
        return e;
    }

    static List<CodexEntry> WeaponModEntries()
    {
        var e = new List<CodexEntry>();
        foreach (WeaponMod m in Enum.GetValues(typeof(WeaponMod)))
            e.Add(new CodexEntry { Title = WeaponModDef.Name(m), Code = "MOD", Desc = WeaponModDef.Desc(m) });
        foreach (var row in Upgrades.All.Where(u => u.Kind == UpKind.Mod && u.Id >= UpId.IncRounds)) e.Add(new CodexEntry { Title = row.Name, Code = "MOD", Desc = row.Text });
        e.Insert(0, new CodexEntry { Title = "SLOTS", Code = "WHO WEARS WHAT", Desc =
            $"A soldier has a MOD slot (a second from rank {Gear.ModRank}), two UTILITY slots (the second from rank {Gear.UtilRank}) and a RIG slot. You choose " +
            "who gets each piece, and in the barracks everything can be moved for free. Every slot of utility comes with a free issue. " +
            "A soldier who dies or is left behind takes their gear with them." });
        foreach (var row in Upgrades.All.Where(u => u.Kind is UpKind.Utility or UpKind.Rig))
            e.Add(new CodexEntry { Title = row.Name, Code = row.Kind == UpKind.Rig ? "RIG" : "UTILITY", Desc = row.Text + "." });
        return e;
    }

    // StatusDef has Code + Name but no Desc — provide short descriptions here (derived from the
    // StatusKind enum doc + Unit magnitude consts) so the STATUS category reads clearly.
    public static string StatusDesc(StatusKind k) => k switch
    {
        StatusKind.Burning     => $"Damage over time at the start of each turn ({Unit.BurnDamage}/turn).",
        StatusKind.Bleed       => $"Damage over time for each tile moved ({Unit.BleedDamage}/tile).",
        StatusKind.Stun        => "Lose one action on your next turn.",
        StatusKind.Disoriented => $"-{Unit.DisorientAim} aim and cannot hold overwatch.",
        _ => "",
    };

    internal static List<CodexEntry> StatusEntries()
    {
        var e = new List<CodexEntry>();
        foreach (StatusKind k in Enum.GetValues(typeof(StatusKind)))
            e.Add(new CodexEntry { Title = StatusDef.Name(k), Code = StatusDef.Code(k), Desc = StatusDesc(k) });

        // W11: the battlefield states that live OUTSIDE the StatusKind enum (unit flags, pod morale,
        // squad stealth) — plain CodexEntry rows, NOT enum members (StatusKind is persisted by
        // ordinal and stays append-only). Every banner/pop-text word a fight can stamp on a unit
        // is now findable here. Magnitudes are the real constants.
        e.Add(new CodexEntry { Title = "FLEES", Code = "MORALE",
            Desc = $"Its group broke at half strength — in a group of 3 the first kill sets the survivors WAVERING and the second makes them flee: runs toward its own edge, drops overwatch and shoots wild for {Game.RoutDuration} turns, then rallies." });
        // FUL-6: linked activation is a coded battlefield state the player must be able to look up.
        e.Add(new CodexEntry { Title = "LINKED ALERTS", Code = "HEARD THE GUNS",
            Desc = $"Gunfire carries: waking a group alerts the nearest sleeping group within earshot ({Game.LinkRange} tiles, missions 3+); it arrives one turn later, without the ambush scatter. You always get the warning. Counters: kill the woken group inside the warning turn and set a line (BRACE/overwatch/frag) for the second; pre-frag the second group (it lands clumped); or open the fight from a lane where no second group sits within earshot." });
        if (Game.RallyAt > 0) e.Add(new CodexEntry { Title = "THE SLEEPERS ARE COMING", Code = "CALLED",
            Desc = $"Outside towers, missions {Game.RallyFrom} to {Run.MaxMissions - 1}: once the squad is known and {Game.RallyAt} hostiles or fewer are left, those who still sleep are called, and all of them set out but a group that waits at the EVAC; in a DEFEND the waves come besides. You are told as your turn begins and they set out when it ends, so you have that turn. " + (Game.HuntLast ? "From then on everybody awake knows each turn where you are, but not who is in SHADOW: wait for them in cover. Not so in a DEFEND and on RECRUIT: there, whoever was awake may stay behind." : "They go where you were seen or heard: move, or set a watch on the way there. ") + (Game.HuntLast ? "" : Game.CallAll ? "Whoever is awake looks for you too." : $"If they find nobody they look round and stop. Whoever was awake already, or lost you, may stay behind a wall: do not wait long for those.{(Game.MidComes ? " A mid-boss always comes." : "")}") });
        if (Game.TargetStays > 0) e.Add(new CodexEntry { Title = "THE TARGET STAYS", Code = "TARGET",
            Desc = $"DECAPITATE on a big board, outside towers and before the last mission: the target keeps within {Game.TargetStays} tiles of its post{(Game.TargetAlone ? "; its guards may come out. Awake it shoots and takes cover there; no call fetches it" : " and its group stays with it. Awake they shoot and take cover there; no call fetches them")}. You have to go and get it, and you land at the board's edge, far from it." });
        if (Mission.WayHeld > 0) e.Add(new CodexEntry { Title = "THE WAY OUT IS HELD", Code = "EVAC",
            Desc = $"STEAL and HACK, missions {Mission.WayHeld} to {Run.MaxMissions - 1}: one of their groups waits round the EVAC. Outside towers you land nearer to the task for it; in a tower part of the group at the task waits by the pad on the roof, one or two of them, or a whole group. They do not walk a round, and no call, no far noise and no fight a floor below draws them off; they fight once they see you. The briefing says when. There are not more of them than elsewhere, so fewer stand at the task: do it first, then choose your way in to the EVAC." });
        if (Game.ReturnFrom > 0) e.Add(new CodexEntry { Title = "RETURN FIRE", Code = "SHOOTS BACK",
            Desc = $"From mission {Game.ReturnFrom} on, a group that has not fired a shot yet answers the first of its number to fall in your turn: one mate who sees a soldier shoots at once, at whoever did it if they can be hit, else at whoever can. A frag's kill is answered like a shot's; a barrel you shoot, fire or a fall is not. Once a group, in an ambush too." + Heat.AnswerNote + " A kill in their own turn, on your watch, is not answered. So shoot from cover, or where its mates cannot see you, and pin or daze them first." });
        // FUL-7: the bleed-out window is a coded battlefield state — the player must be able to
        // look up the whole rescue kit. Magnitudes are the real constants.
        e.Add(new CodexEntry { Title = "DOWN (BLEEDING OUT)", Code = "DOWN",
            Desc = $"Lethal damage drops a soldier for {Game.DownedTimerTurns} turns instead of killing them. TEND (any soldier beside them, 1 action) stops the clock and lifts them; a CORPSMAN's PATCH gets them back up; or carry them to extraction. Blasts and fire finish the job - and nobody survives going down twice in one mission." + (Wounds.DownStays ? " Whoever went down comes home wounded, whoever stood them up." : "") });
        e.Add(new CodexEntry { Title = "STAGGERED", Code = "BRACE",
            Desc = "Interrupted by a BRACE reaction: remaining actions this turn are denied and any held overwatch drops." });
        e.Add(new CodexEntry { Title = "LIKELY TARGET", Code = "FOCUS FIRE",
            Desc = "Hostiles like to shoot at one soldier together: one who is hurt, out of cover or in the sights of several. LIKELY TARGET stands at the soldier whom those you see would pick from where they stand now. Cover, a wall between, or a patch, and they pick another. FOCUS FIRE in their turn: a second one aims at the same soldier." });
        e.Add(new CodexEntry { Title = "PINNED", Code = "NO DASH",
            Desc = $"Held by a gunner's suppressing fire: -{Combat.SuppressAim} aim, and it cannot dash (single moves only) until it wears off." });
        e.Add(new CodexEntry { Title = "MARKED", Code = $"+{Combat.MarkAim} AIM",
            Desc = $"Painted by a sharpshooter: every squad member gains +{Combat.MarkAim} aim against this foe until the marker's next turn (a HEADHUNTER's mark adds +{Combat.HeadhunterMarkCrit} crit)." });
        e.Add(new CodexEntry { Title = "CONCEALED", Code = "HIDDEN",
            Desc = $"The squad is unseen; groups cannot escalate by sight. Broken by any loud act or stepping within {Game.BaseRevealRange} tiles ({Heat.SightNote}) of an alert foe — the breaking shot is an AMBUSH (+{Combat.AmbushAim} aim, +{Combat.AmbushCrit} crit)." });
        return e;
    }

    // Objective enum has no Def class — provide the readable name + a one-line goal here (mirrors the
    // HUD objective readout / Hud.DrawObjectiveIcon semantics). Data only.
    /// B3: on a big board an ESCORT node plays — and so reads — as RESCUE.
    public static Objective Shown(Objective o) =>
        o == Objective.Escort && Game.EscortIsRescue ? Objective.Rescue
      : o == Objective.Evac && Game.EvacIsSteal ? Objective.Steal : o;   // B3 + B4

    public static string ObjectiveName(Objective o) => Shown(o) switch
    {
        Objective.Eliminate  => "ELIMINATE",
        Objective.Evac       => "EVAC",
        Objective.Hack       => "HACK",
        Objective.Escort     => "ESCORT",
        Objective.Sabotage   => "SABOTAGE",
        Objective.Rescue     => "RESCUE",
        Objective.Defend     => "DEFEND",
        Objective.Decapitate => "DECAPITATE",
        Objective.Steal      => "STEAL",
        _ => o.ToString().ToUpperInvariant(),
    };

    public static string ObjectiveDesc(Objective o) => Shown(o) switch
    {
        Objective.Eliminate  => "Destroy every hostile on the field.",
        Objective.Evac       => "Get all living soldiers into the extraction zone.",
        Objective.Hack       => "Reach the terminal and hold it to hack it down (goes loud)." + TaskWayOut,
        Objective.Escort     => "Walk a fragile VIP to extraction alive — losing it fails the mission.",
        Objective.Sabotage   => "Plant demolition charges on all three sites (goes loud)" + (SabRuled && Game.SabNeed < 3 ? "; on a big board outside towers on any two of them." : ".") + (SabRuled ? $" There each charge also shocks and wakes every hostile within {Game.SabShock} tiles of it, walls or not: one action less, worse aim, no overwatch on its next turn. The line on the ground shows how far." : "") + TaskWayOut,
        Objective.Rescue     => (Game.FailForward ? $"Step beside the caged captive to free it{AssetNoise}, then escort it to extraction. If it dies the mission fails: no pay, no doctrine. A second lost mission ends the run." : $"Step beside the caged captive to free it{AssetNoise}, then escort it to extraction.") + (Game.SmallLift > 0 ? $" On the small board their lift lands {Game.SmallLift} turns after the cage opens, or at once with no hostile left: they can wait at the EVAC or behind you." : "") + (Game.FieldClear > 1 && Game.ExtractionModel ? " On a big board, with the captive free and no hostile left, the mission is won at once." : ""),
        Objective.Defend     => "Hold out for a set number of turns as reinforcement waves spawn.",
        Objective.Decapitate => "Find the target and kill it. It is marked once a soldier sees it; kill its bodyguards first.",
        Objective.Steal      => $"Stand on or beside the drive and GRAB it [H]{AssetNoise}: walking over it is not enough. Carry it out through the extraction - PASS it [H] if you must." + (Game.FieldClear > 0 && Game.ExtractionModel ? " With the drive in hand and no hostile left, the mission is won at once." : ""),
        _ => "",
    };

    static bool SabRuled => Game.SabShock > 0 && Game.ExtractionModel;
    static string AssetNoise => Game.SmallAsset ? " (goes loud)" : "";
    static string TaskWayOut => Game.ExtractionModel ? " On all but the smallest board that opens the way out: walk everybody to the EVAC and BOARD, or kill every hostile." : "";

    static List<CodexEntry> ObjectiveEntries()
    {
        var e = new List<CodexEntry>();
        foreach (Objective o in Enum.GetValues(typeof(Objective)))
            e.Add(new CodexEntry { Title = ObjectiveName(o), Desc = ObjectiveDesc(o) });
        return e;
    }

    // ---------------- CODEXTEST (content-completeness guard) ----------------
    /// Assert every enum member of the documented vocabularies has a non-empty Name AND Desc, and that
    /// the bestiary covers every archetype string used by Mission.SelectArchetype. A genuinely useful
    /// guard: a future enum addition that forgets its strings fails here loudly.
    public static string SelfTest()
    {
        var fails = new List<string>();

        void Chk(string cat, string key, string name, string desc)
        {
            if (string.IsNullOrWhiteSpace(name)) fails.Add($"{cat}:{key} empty NAME");
            if (string.IsNullOrWhiteSpace(desc)) fails.Add($"{cat}:{key} empty DESC");
        }

        foreach (Perk p in Enum.GetValues(typeof(Perk)))       Chk("PERK", p.ToString(), PerkDef.Name(p), PerkDef.Desc(p));
        // P26 leg (perkRetired) — TRUTH, not presence. The guard above asserts every perk HAS copy;
        // it could not see that four perks' copy described mechanics no code implements and no draw
        // can offer. Every perk the FIELD MANUAL prints must either be offerable or be marked
        // retired. This is the assertion whose absence let the manual lie for eighteen milestones.
        var perkDesc = new Dictionary<string, string>();
        foreach (var pe in PerkEntries()) perkDesc[pe.Title] = pe.Desc ?? "";
        foreach (var row in Upgrades.All.Where(u => u.Kind == UpKind.Talent))
        {
            var p = (Perk)(row.Id - UpIds.PerkBase);
            if (!perkDesc.TryGetValue(PerkDef.Name(p), out var desc)) { fails.Add($"PERK:{p} missing from FIELD MANUAL"); continue; }
            bool marked = desc.StartsWith(PerkDef.RetiredTag, StringComparison.Ordinal);
            if (!PerkDef.IsOffered(p) && !marked) fails.Add($"PERK:{p} unofferable but not marked retired");
            if (PerkDef.IsOffered(p) && marked)   fails.Add($"PERK:{p} offered but marked retired");
        }
        foreach (var b in BoonDef.All)                         Chk("BOON", b.ToString(), BoonDef.Name(b), BoonDef.Desc(b));
        foreach (Contract c in Enum.GetValues(typeof(Contract))) Chk("CONTRACT", c.ToString(), ContractDef.Name(c), ContractDef.Desc(c));
        foreach (Spec s in Enum.GetValues(typeof(Spec)))
        {
            if (s == Spec.None) continue;   // inert default: not documented / not a real fork
            Chk("SPEC", s.ToString(), SpecDef.Name(s), SpecDef.Desc(s));
        }
        foreach (Scar s in Enum.GetValues(typeof(Scar)))       Chk("SCAR", s.ToString(), ScarDef.Name(s), ScarDef.Desc(s));
        foreach (Trait t in Enum.GetValues(typeof(Trait)))     Chk("TRAIT", t.ToString(), TraitDef.Name(t), TraitDef.Desc(t));
        foreach (WeaponMod m in Enum.GetValues(typeof(WeaponMod))) Chk("WEAPONMOD", m.ToString(), WeaponModDef.Name(m), WeaponModDef.Desc(m));
        foreach (var row in Upgrades.All.Where(u => u.Kind == UpKind.Mod)) Chk("MOD", row.Code, row.Name, row.Text);
        foreach (StatusKind k in Enum.GetValues(typeof(StatusKind))) Chk("STATUS", k.ToString(), StatusDef.Name(k), StatusDesc(k));
        foreach (Objective o in Enum.GetValues(typeof(Objective))) Chk("OBJECTIVE", o.ToString(), ObjectiveName(o), ObjectiveDesc(o));

        // classes: role + verb desc present
        foreach (var c in Classes_)
        {
            var stub = new Unit { Cls = c.Cls };
            Chk("CLASS", c.Cls, c.Cls, c.Role);
            if (string.IsNullOrWhiteSpace(stub.AbilityDesc)) fails.Add($"CLASS:{c.Cls} empty ABILITY DESC");
        }

        // bestiary: cover every archetype string SelectArchetype can spawn (plus the ELITE boss slot).
        string[] required =
        {
            "GRUNT","SCOUT","SNIPER","TURRET","BERSERKER","DRONE","SHIELD","SAPPER","MEDIC",
            "BRUISER","HUNTER","LANCER","HOUND","MORTAR","SPOTTER","BOMBARD","STRIKER","SCREENER","ELITE",
            "WARBRINGER","CUSTODIAN",   // W8: banner anchor + objective keeper
            "DOORMAN",          // towers
            "PIKEMAN",                  // FUL-8: the lane-holder (enemy-side BRACE mirror)
        };
        var covered = new HashSet<string>();
        foreach (var b in Bestiary) covered.Add(b.Cls);
        foreach (var r in required)
            if (!covered.Contains(r)) fails.Add($"BESTIARY missing archetype {r}");

        // every bestiary blurb non-empty
        foreach (var b in Bestiary)
            if (string.IsNullOrWhiteSpace(b.Blurb)) fails.Add($"BESTIARY:{b.Cls} empty blurb");

        // ── W5 (audit newplayer-7): EVERY ACTION-BAR VERB HAS A PERMANENT HOME ────────────────
        // Three verbs were taught only by a 9-second just-in-time card that Game.UpdateFieldTips
        // burns the instant it shows, and had no entry anywhere in this file — `shove` and `item`
        // failed this assertion before W5. The Field Manual is the backstop for every verb the
        // tips teach, so the manual, not the timing of a card, decides whether the player can
        // ever learn a verb.
        {
            var verbTab = Category("VERBS & KEYS", VerbEntries());
            var titles = new HashSet<string>();
            foreach (var en in verbTab.Entries) titles.Add(en.Title);
            foreach (var v in Hud.VerbTable)
            {
                if (string.IsNullOrWhiteSpace(Hud.VerbHelp(v.Id))) { fails.Add($"VERB:{v.Id} has no help text"); continue; }
                if (!titles.Contains(v.Label)) fails.Add($"VERB:{v.Id} missing from VERBS & KEYS");
                if (string.IsNullOrWhiteSpace(v.Key)) fails.Add($"VERB:{v.Id} has no hotkey");
            }
            // and the two rules rows the tips used to be the only home for
            var craft = FieldCraftEntries();
            bool hasShove = false, hasItems = false;
            foreach (var en in craft)
            {
                if (en.Title == "GRAPPLE") hasShove = true;
                if (en.Title == "UTILITY ITEMS") hasItems = true;
            }
            if (!hasShove) fails.Add("FIELD CRAFT missing GRAPPLE");
            if (!hasItems) fails.Add("FIELD CRAFT missing UTILITY ITEMS");
        }

        // a named boss has one name, on the banner as on the card, and nobody is called ELITE
        foreach (string who in new[] { "WARDEN", "BREAKER", "SIEGELORD" })
            if (new Unit { Cls = "ELITE", Name = who } is var boss && (Called(boss) != who || CardTitle(boss) != who)) fails.Add($"{who} is called {Called(boss)} and {CardTitle(boss)}");
        // W11: the HUD-facing accessors resolve for every archetype (enemy-ID tooltip, NEW CONTACT
        // banner, lose-card cause line all read these — an empty return would draw a blank ID).
        foreach (var r in required)
        {
            if (string.IsNullOrWhiteSpace(BlurbFor(r)))     fails.Add($"BLURBFOR:{r} empty");
            if (string.IsNullOrWhiteSpace(NameFor(r)))      fails.Add($"NAMEFOR:{r} empty");
            if (string.IsNullOrWhiteSpace(BlurbClause(r)))  fails.Add($"BLURBCLAUSE:{r} empty");
            if (string.IsNullOrWhiteSpace(TipFor(r)))       fails.Add($"TIPFOR:{r} empty");
        }

        // W11: FIELD CRAFT rules tab — present, first, and fully populated (title+desc per row).
        var fc = FieldCraftEntries();
        if (fc.Count < 12) fails.Add($"FIELDCRAFT only {fc.Count} entries (want >= 12)");
        foreach (var en in fc) Chk("FIELDCRAFT", en.Title ?? "?", en.Title, en.Desc);
        var cats0 = Build();
        if (cats0.Count == 0 || cats0[0].Name != "FIELD CRAFT") fails.Add("FIELD CRAFT is not the first codex category");

        // C1: the FACTIONS tab exists, is complete, and covers every Faction member (incl. None).
        var facCat = Build().Find(c => c.Name == "FACTIONS");
        if (facCat == null) fails.Add("FACTIONS category missing from the codex");
        else
        {
            if (facCat.Entries.Count != Enum.GetValues(typeof(Faction)).Length)
                fails.Add($"FACTIONS has {facCat.Entries.Count} entries, Faction has {Enum.GetValues(typeof(Faction)).Length} members");
            foreach (var en in facCat.Entries) Chk("FACTION", en.Title ?? "?", en.Title, en.Desc);
        }

        // W11: the STATUS tab documents the out-of-enum battlefield states too.
        var statusRows = StatusEntries();
        foreach (var want in new[] { "FLEES", "STAGGERED", "LIKELY TARGET", "PINNED", "MARKED", "CONCEALED",
                                     "LINKED ALERTS",     // FUL-6: the heard-the-guns telegraph row
                                     "DOWN (BLEEDING OUT)" })   // FUL-7: the bleed-out window + rescue kit
            if (!statusRows.Exists(r => r.Title == want && !string.IsNullOrWhiteSpace(r.Desc)))
                fails.Add($"STATUS missing W11 row {want}");

        if (fails.Count == 0) return "CODEXTEST: PASS";
        return "CODEXTEST: FAIL\n  " + string.Join("\n  ", fails);
    }
}
