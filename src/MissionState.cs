using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Sightline;

/// WHAT A MISSION IS MADE OF. The snapshot (MissionCodec.cs) walks the live objects by reflection, so an
/// INSTANCE field on Game or on any class in `StateClasses` is saved without anybody doing anything.
/// Only the exceptions are written down here, each with its reason:
///   Skip      instance fields that are not part of the mission
///   Statics   static fields that ARE (a static is never saved by itself)
///   NotSaved  static fields of the rule classes that are not, and `Outside`: whole classes that are not
///   Cosmetic  saved, but left out of the rules hash the twin runs compare
/// MISSIONSAVETEST fails on a static nobody listed, a class or type the walker does not know, and a
/// line here that names nothing. Changing any of this only costs a player mid-mission the turn they
/// were in: a snapshot of another shape is refused and the mission starts over.
public static class MissionState
{
    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    const BindingFlags Stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// Classes the walker may copy: plain state, no delegates, nothing compared by reference to a table.
    static readonly Type[] StateClasses =
    {
        typeof(Unit), typeof(Weapon), typeof(Status), typeof(Run), typeof(MissionNode), typeof(MissionCard), typeof(PerkOffer),
        typeof(SpecOffer), typeof(FallenRec), typeof(Grid), typeof(Mission.Site), typeof(EnemyPlan), typeof(Dice), Game.PodMindType, Game.BeatType,
    };

    static readonly (Type T, string Why, string Names)[] Skip =
    {
        (typeof(Game), "which player, bot or test drives this process",
            "NoPersist AutoPlay SmartPlay SmartSloppy BotSearch BotFog PolicyTag ForcedContract ForcedPerk ForcedObjective DebugMousePark BiomeDensityNote _biomeShotCursor"),
        (typeof(Game), "the profile and the menus: read from meta.json or chosen on another screen",
            "PendingAct ActsOpen _actDials UnlockedHeat PendingHeat _metaLoaded _metaLossStreak FirstTimeProfile BarracksSalvage WarRoom _endlessBest _dailyBest SkirmishObjective SkirmishHeat SkirmishFaction "
            + "DraftPool DraftBoonOffer DraftPicked DraftSelectedBoon DraftSelectedContract DraftedSquad DraftBoon DraftContract DraftSalvage DraftRecommended DraftRecommendedBoon "
            + "CodexCats CodexTab CodexScroll _codexPrior _codexFromPause AudClock _audQ AudFlash AudLast _audPrior _audFromPause _audVolDrag _audMusicDrag _audPriorIntensity _audWarm _audHoldFlash _audVolTouched AudScroll"),
        (typeof(Run), "a copy of Game.DeathsByClass for the run's own save; the snapshot has the original", "KilledBy"),
        (typeof(Game), "barracks only; OpenBarracks builds it",
            "_shopDone _reportOpen _reportShut ArmoryMode ArmorySoldier _shopOfferCache _shopSlots _shopReroll _activeEvent _eventNode"),
        (typeof(Game), "a card or an input in flight", "_ahead _firstTook _orderBegan _wasFree _hurried QuitRequested QuitArmed AbandonArmed _callArmed _briefAgain _briefGone _paused _volDrag EditingTag TagBuffer TagTarget LastRefusal _heldFire _stance _cardPress KbCursor _showAllLocal ThreatPref Arming Hand _noShotUntil _stood _gone _fellSeen _goneUntil _stoodTurn _gonePicks _drawnAt _goneFrom _didAt _heldBack _aimedAt _awayFromStance _told _cardsUp _cardsSince _promo _promoSince _promoGoOn _reliefGo"),
        (typeof(Game), "empty by contract: a snapshot is only taken with the queue drained", "_anims AnimOwner _fires _spreading _blows _startled"),
        (typeof(Game), "orders to march: loading a mission starts without any",
            "_ailTold _ailLost _ailWho _ailShown _says _slow _wiresTold _wiresOff _paceTurn _paceLeft _paceMen _legsKnown _legGrid _legDanger _stands _standsNow _orders _aside _asideOrder _asideActs _asideFor _armedAt _walking _ending _walkSince _walkEnd _walkedTurn _tickTurn SquadPicked _marchNote _noteTurn _noteActs _noteBad _noteFoe _noteGun _noteBy _noteOf _noteLook _glimpse _contact _cameAt _kept _behind _atTask _asideWhat _wayTold _darkLandings _squadWay _madeWay _calm _stay _oldNews _sides _whenceUntil _whenceRim _whenceFloors _plan _standing _planKey _standKey _mkFoes _mkHp _mkHeard _mkNear _mkHidden _mkHurt _waitTold"),
        (typeof(Game), "the count of who kills, off in play (src/Game.WatchTelemetry.cs, Game.KillTelemetry.cs), and what the waiting bot has met", "_kt _ktFoes _ktOrders _ktBack _ktTurns _idTurns _idCan _idHead _ktHid _ktOpen _ktBacks _ktOwn _ktFoe _ktAimed _ktReact _ktN _ktHit _ktCrit _ktLine _ktAfter _ktAmb _ktTurn _ktAnswers _ktMen _ktBoss _wt _wtMove _wtFoe _wtKnew _wtSlept _wtSaw _wtPlan _campLast _campKnown"),
        (typeof(Game), "the bots' sums, made afresh every step", "_afterHit _afterKill _boxWorth _goAgain _approach _lanes _logged _logNext"),
        (typeof(Game), "presentation, rebuilt every frame or by SetupMission",
            "_drip _dripLine _firedAt _pick _pickKey Fx AnimSpeedOverride HitStop TimeScale _plansShown _foeShots IntentWalked _planSeen _washOf _washAt _wash _linking _killCam _camPulse _autoCamManual _slid _picks _allDownFor DeathFlash _postFxBloom _bloomAge _bloomDue _deathAge Ending _endPassing _endShut _blow LastBlowBy LastBlowOn EndHome EndPay EndReach Again _backToSheet _pullWhy"),
        (typeof(Game), "derived from the selection and the board; the signatures start over",
            "_reckonedOn _reckonedAW _moveCost _cameFrom _wireCost _wireFrom _roundCost _coolCost _coolFrom _coolTest _path _threat ThreatMs ThreatRebuilds _threatSig _threatClock _clumpKey _clumpWord _lastSig _falling HoverX HoverY _hoverValid HoverOdds HoverLines ShowOdds _barrelAimValid BarrelAimX BarrelAimY _wayKey _wayWho BlocksLadder"),
        (typeof(Game), "derived from the mission number and the map seed", "Biome"),
        (typeof(Game), "true only while a hostile's plan is made", "WalksUp Presses"),
        (typeof(Game), "telemetry of the fight (SIGHTLINE_AITELE)", "_ft _ftSaw _ftHvt _rt _rtLast _md _wk _rxUses _rxFoe _rxEver"),
        (typeof(Game), "a screenshot's stage (SIGHTLINE_STAGE)", "_stageLate _stageFrame"),
        (typeof(Game), "the snapshot's own switch", "_checkpointDue _resuming _actionDue _savedDeed"),
    };

    static readonly (Type T, string Names)[] Statics =
    {
        (typeof(Util), "Rng"),
        (typeof(Upgrades), "Spare"),
        (typeof(Combat), "RunBoons AllUnits MissionFaction PrepFaction PressureAim HvtGuardReducePending"),
        (typeof(Ai), "Tier"),
        (typeof(Mission), "ModeDepth CurveMission CurveLate CurveFrags CurveCadre DeckSeed AppliedLayout AppliedDeploy FinaleTough"),
        (typeof(Cfg), "Tile GridW GridH"),
        (typeof(Atlas), "From Shift FloorOf"),
        (typeof(Run), "ReserveNames"),
        (typeof(Vision), "Tile FaceV FaceH _w _h SeenAt SeenDist FaceVAtT FaceHAtT FaceVDist FaceHDist Stamp Contacts"),
        (typeof(View3D), "_seen _seenFor _belief _beliefFor _searchOff"),      // the last-seen marks of hostiles that walked out of sight, and where they expect the squad
        (typeof(Voice), "_fired _lastSpeaker _lastBarkTurn"),
        (typeof(Stats), "CombatLog"),
    };

    static readonly (Type T, string Why, string Names)[] NotSaved =
    {
        (typeof(Unit), "a lever, read once at the start", "NestStays"),
        (typeof(Game), "lever, set from the environment or by a test",
            "AgainOffered SlateMore TargetStays TargetAlone RerollForIntel ReturnFrom RallyAt RallyFrom RallyWarns CallComes CallAll MidComes HuntLast PhantomWalks RumourOn SmallLift StanceBack SabNeed SabShock BotShock ClimbNow BotClear WatchWakes PatrolApart BlowFirst BotAmbushFrag ShotTells BotTreat BotDoor BotHeard BotRoof RoofLift RoofGrace RoofShock RoofPosts RoofNext RoofWardFires WardGuard MidGuard MidWard MidWardLong GuardClose WardAnswer WardTight RoofSalt SynWeight TagWeight LineWeight StartKit Traverse MultChoiceBand EscortDownedFix SmartHvtFocus BuildOverride BotVerbs ClockWavesOnEliminate EnemyStallGuardOn AiIdleFix AiDecline AiLane AiFog BoardCurve BoardCurveAllowed BigMapPinned "
            + "SupportOn CoolWay ExtractionModel ExtractionForceForTest WithdrawalWaves FinaleStages HarnessDiscovery BotFogHonest SmallAsset SmallEvac FieldClear FogKillSays OpenLandings LandingOpened ShopWaits MarchHalts MarchOffSays FirstWave StealOnEvac StealPursuit FailForward Relief ReliefAsks WardBack LeashRoom LeashSafe LeashHold MarchPasses SwiftFits HoldSearch BotUnstick BotCross BotFlee BotLift MarchAtOnce MarchPoint MarchRank MarchTogether MarchFoot MarchWire MarchRouted MarchWaitSays MarchPacked MarchLone MarchHigh MarchMeet MarchClear MarchClose MarchCalm MarchHead MarchFile MarchAils MarchTells MarchReload BodyClick MarchPart MarchLanding MarchLeaves BotTrail BotCork BotStay LoneMedic KeepLooking LastLook LastComes EarlyLook LookAround BotWatch WatchLog _watchSet _watchFired _watchHit _watchBins StallDump Relight LiftRounds LiftBurn LiftRecruit CallFrom BotKeeper Swift Brisk AheadChain DraftKeep KeptKeys ClickGuard ClickSlips GhostsYield PatchAsks DemoSteps CardConfirm EndMoments _asked _askedAt KillLog"),
        (typeof(Game), "the bot that lets them come (src/Game.BotCamp.cs)", "BotRush BotCamp CampPatience CampHidden CampBlind CampAmbush"),
        (typeof(Game), "probe or test bookkeeping",
            "OneDrip KeyPin LastBannerCue LastBannerBus EnemyStallFires LastEnemyStall DebugEnemyWedge DebugEnemyAnimWedge ActProbe LastActBranch BranchProbe _draftWorstMargin _draftWorstSqueeze _draftWorstTag "
            + "_fitClips _fitFloors _fitMinSize _fitMinRendered _fitMinTag _fitMinAuthTag _fitFrameFp _fitPlateMargin _fitEdgeMargin _fitPlateTag _fitEdgeTag _fitPhase"),
        (typeof(Game), "table",
            "Around TargetVerbs ForcedVerbs BotFeed Plan PlanLine ByDice ShopUtils ShopMods FireInk BuildPolicies ShopCost ShopName ShopDesc TutLessons TrainLessons Taught FieldTips LaterInTheFinale PauseKeys ActBranches IntroKeys AiCovBackstops AiCovKnownRare ScreenCases ObjNamesForTest NamedFactions "
            + "SkirmishFactionDial SkirmishObjectives BotPolicies RoomTestObjectives EndHeads"),
        (typeof(Mission), "lever",
            "SoftDrill ForcedDeploy TargetFar TargetOff DeployMix EnvelopRimWaves EnvelopCentre DepthSpread HazardSpread ForcedLayout Buildings ClearGroundOnBuild ClearHazardsOnBuild ArenaAnchors DensityScaling PodMass LonePod "
            + "EnemyBaseCount ForceCeiling ClampLast FinaleHeatStat FinaleHp OpenerTrim EliteBoss PodUniform VipHeat HostileToughness HostileDamageTrim HostileAimTrim EarlyCut LateHp Act2Less RosterIdentity Garrisons WayHeld WayWalker WayNear WayTower "),
        (typeof(Mission), "only live while SetupMission builds the board", "LastPlan PodJobs PendingObjective PendingRooms PendingReserve RoofGuard _stuff _raised"),
        (typeof(Mission), "build telemetry",
            "LastRelocations LastShiftedRelocations BuildDbgDirty BuildDbgSealed BuildDbgOob BuildDbgOverlap _saidArenasUnusable LayoutDimMismatches LastForceCount LastStatBump LastForceRequest LastForceFloored RoomsOpened LevelsFlattened StoreysCleared StoreysDropped TowersCleared TowersShut"),
        (typeof(Mission), "table", "PlayerSpawns EnemyPodColOffset PlayerSpawnsCentre DepthFrac GarrisonRing BiomeLayoutHint Callsigns ElbowDirs MainShells LesserShells Wear Hills Four Lobby Roof RoofPad Helideck Vault Vaults Middles Grounds"),
        (typeof(Combat), "lever", "ReactFloor ArmorCap HvtHpBonusBase HvtHpBonusPerMission HvtAimBonus"),
        (typeof(Ai), "lever", "DeclineWatchRatio AllGuns March FloorMarch "),
        (typeof(Ai), "probe or table", "DashProbe LaneAxes"),
        (typeof(Ai), "one turn's path cache, keyed on the Grid object", "_marchMaps _marchKey"),
        (typeof(Run), "lever or profile width; ContinueRun publishes the widths",
            "CrossGuns BenchBonds BoonEvery MaxMissions NewMapRule SupplyDiscount ElitePremium PitchedPremium DepthBase ForkPricesOn PerkOfferWidth BonusPerkPick AssistLatch SupplyHealFirst SupplyGift RankTrack NoDeadPerk"),
        (typeof(ContractDef), "table or lever", "All IronRecruits SpearMen"),
        (typeof(Run), "table", "Ranks RankShort KillReq FreePool TaskPays"),
        (typeof(Vision), "the scan layer's switch, set at launch, and what goes out at the end of a finale", "Enabled Gone"),
        (typeof(Terrain), "lever", "Enabled NewGround Fords VentStepExtra VentBurnTurns RiftFloor RiftTries SandStepOrth SandStepDiag"),
        (typeof(Edges), "lever", "Enabled Destructible"),
        (typeof(Heights), "lever", "OneFloor"),
        (typeof(Storeys), "lever", "Enabled Act2 Tower Ground Opening LongLadder Held NearPad AtTheCorner Doorman RoofFinale PorterShoots PadPursuit FallKills RelayAtLadder BothGuarded GuardFellBack ThrowsNeedLine"),
        (typeof(Heat), "lever or table", "RecruitMod <MidTooth>k__BackingField _before Ladder On Row "),
        (typeof(Wounds), "lever", "Stay Share HeatShare HpCap DownStays"),
        (typeof(Bosses), "lever", "Floor Whole Hold Opens"),
        (typeof(Xp), "lever or table", "Need Source"),
        (typeof(PowerProbe), "measurement", "On Tougher _snaps _playing"), (typeof(Replay), "measurement", "SnapDir SnapSecond _slot"),
        (typeof(Answers), "lever or table, and what SetupMission hands Build", "On StatBump Forced Pending Kinds"),
        (typeof(Upgrades), "table or lever", "All _byId _shipped _docWas _holdWas _off _idle Off Out DocLines HoldLines ReactLasts"),
        (typeof(Gear), "table or lever", "All"),
        (typeof(Synergy), "table or lever", "All Lead"),
        (typeof(Specialist), "lever or table", "On Half Need Damage Armor MasterDamage Title _spread"),
        (typeof(Grid), "table", "Dirs8"),
        (typeof(Dice), "probe", "Log"),
        (typeof(Biome), "table", "All"),
        (typeof(Util), "presentation dice, and where board pixels go while the decal sheet is drawn", "FxRng OnSheet"),
        (typeof(Util), "a self-test's clock", "ClockPin"),
        (typeof(Game), "a self-test's stage, and its words", "WordsSaid ReportAnyway Eyes"),
        (typeof(Cfg), "window, fonts and text probes", "HomeW HomeH HomeTile Font FontUi FontUiFine FontTitle UiScale CaptureText InkProbe TextProject TextUnmap TextScale TextSink"),
        (typeof(Voice), "bark wording and tables; draws no rule", "_rng Regions Arenas Lines _epiKey _epiLines"),
        (typeof(MissionSave), "the snapshot file's own switches", "Enabled _peekKey _peek"),
        (typeof(MoveStepAnim), "probe", "StackProbe"),
    };

    /// Whole classes with no rule state in their statics (View3D and Stats list what they do hold above).
    static readonly (string Why, string Names)[] Outside =
    {
        ("drawing and sound", "Hud Renderer View3D Wire Surface Audio Fx Pal Display"),
        ("telemetry, crash report, shipping", "Stats ChoiceProbe AiTele ForkTele StakesTele ShopTele LineTele BossTele ArmorTele Crash Ship"),
        ("files", "SaveGame MissionState MissionCodec"),
        ("where the mouse and the keys come from", "Inp Monkey"),
        ("tables", "Maps Codex EventCatalog MetaProg Acts WeaponModDef PerkDef Nicknames ContractDef BoonDef UpView`1"),
    };

    static readonly (Type T, string Names)[] Cosmetic =
    {
        (typeof(Unit), "Pos Recoil Facing Flash Bob RecoilAnim FlinchAnim WalkLean StrideTau HopLift DrawFloor LastFloor"),
        (typeof(Game), "_heardOut Scorches BannerText BannerTimer BannerMax BannerEnemy BannerSub _pressureSays BriefLines BriefHead BriefTimer _briefHold CalloutText CalloutHead CalloutTimer _tipCooldown _tipTurn _lessonLeft _lessonText _lessonHid _lessonsKnown _lessonTurn _barWhole TutStep TrainStep "
            + "_autoIdleSig _autoIdleFrames _enemyStallSig _enemyStallFrames"),
        (typeof(Voice), "_fired _lastSpeaker _lastBarkTurn"),
        (typeof(Stats), "CombatLog"),
        (typeof(View3D), "_seen _seenFor _belief _beliefFor"),
    };

    static HashSet<string> _skip, _cosmetic;
    static string Key(Type t, string f) => t.FullName + "." + f;
    static IEnumerable<string> Keys(Type t, string names) => names.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => Key(t, n));

    public static bool IsStateClass(Type t) => Array.IndexOf(StateClasses, t) >= 0;
    public static bool IsCosmetic(FieldInfo f) =>
        (_cosmetic ??= Cosmetic.SelectMany(c => Keys(c.T, c.Names)).ToHashSet()).Contains(Key(f.DeclaringType, f.Name));

    /// The instance fields of `t` a snapshot holds, base classes of ours included, in a fixed order.
    public static FieldInfo[] Fields(Type t)
    {
        _skip ??= Skip.SelectMany(s => Keys(s.T, s.Names)).ToHashSet();
        var l = new List<FieldInfo>();
        for (var c = t; c != null && c != typeof(object) && c != typeof(ValueType) && c != typeof(Random); c = c.BaseType)
            l.AddRange(c.GetFields(Inst).Where(f => !_skip.Contains(Key(c, f.Name))).OrderBy(f => f.Name, StringComparer.Ordinal));
        return l.ToArray();
    }

    /// The static fields a snapshot holds.
    public static FieldInfo[] StaticFields() =>
        Statics.SelectMany(s => s.Names.Split(' ').Select(n => s.T.GetField(n, Stat) ?? throw new MissingFieldException(s.T.Name, n))).ToArray();

    /// Everything wrong with the lists above, one line each. Empty = every field is accounted for.
    public static List<string> Audit()
    {
        var bad = new List<string>();
        void Named(Type t, string names, BindingFlags where, string list)
        {
            foreach (var n in names.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                if (t.GetField(n, where) == null) bad.Add($"{list} names {t.Name}.{n}, which does not exist");
        }
        foreach (var s in Skip) Named(s.T, s.Names, Inst, "Skip");
        foreach (var s in Statics) Named(s.T, s.Names, Stat, "Statics");
        foreach (var s in NotSaved) Named(s.T, s.Names, Stat, "NotSaved");
        foreach (var s in Cosmetic) Named(s.T, s.Names, Inst | Stat, "Cosmetic");

        var known = Statics.SelectMany(s => Keys(s.T, s.Names)).Concat(NotSaved.SelectMany(s => Keys(s.T, s.Names))).ToList();
        foreach (var twice in known.GroupBy(k => k).Where(g => g.Count() > 1)) bad.Add($"{twice.Key} is listed twice");
        var set = known.ToHashSet();
        var outside = Outside.SelectMany(o => o.Names.Split(' ')).ToHashSet();
        foreach (var t in typeof(Game).Assembly.GetTypes())
        {
            if (t.Namespace != "Sightline" || t.IsEnum || Attribute.IsDefined(t, typeof(System.Runtime.CompilerServices.CompilerGeneratedAttribute))) continue;
            var top = t; while (top.DeclaringType != null) top = top.DeclaringType;
            if (outside.Contains(top.Name)) continue;
            foreach (var f in t.GetFields(Stat))
                if (!f.IsLiteral && !(f.IsInitOnly && (f.FieldType.IsValueType || f.FieldType == typeof(string))) && !f.Name.StartsWith("<>") && !set.Contains(Key(t, f.Name)))
                    bad.Add($"static {Key(t, f.Name)} ({f.FieldType.Name}) is in neither Statics nor NotSaved of src/MissionState.cs");
        }
        foreach (var f in Fields(typeof(Game))) Try(f);
        foreach (var c in StateClasses) foreach (var f in Fields(c)) Try(f);
        foreach (var f in StaticFields()) Try(f);
        void Try(FieldInfo f)
        {
            try { MissionCodec.Of(f); }
            catch (NotSupportedException e) { if (!bad.Contains(e.Message)) bad.Add(e.Message); }
        }
        return bad;
    }

    static ulong _shape;
    /// A hash of every saved field's name and type and every enum member behind them. A snapshot of
    /// another shape is another build's and is not read.
    public static ulong Shape
    {
        get
        {
            if (_shape != 0) return _shape;
            var sb = new System.Text.StringBuilder(); var seen = new HashSet<Type>();
            void Add(FieldInfo f) { sb.Append(f.DeclaringType.Name).Append('.').Append(f.Name).Append(':').Append(f.FieldType).Append('\n'); Walk(f.FieldType); }
            void Walk(Type t)
            {
                if (!seen.Add(t)) return;
                if (t.IsArray) { Walk(t.GetElementType()); return; }
                foreach (var a in t.GetGenericArguments()) Walk(a);
                if (t.IsEnum) { foreach (var n in Enum.GetNames(t)) sb.Append(n).Append('=').Append(Convert.ToInt64(Enum.Parse(t, n))).Append(','); return; }
                if (t.Assembly == typeof(Game).Assembly) foreach (var f in Fields(t)) Add(f);
            }
            foreach (var f in Fields(typeof(Game))) Add(f);
            foreach (var f in StaticFields()) Add(f);
            return _shape = MissionCodec.Hash(System.Text.Encoding.UTF8.GetBytes(sb.ToString()));
        }
    }
}
