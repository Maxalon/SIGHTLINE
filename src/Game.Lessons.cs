using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE LESSONS FOLLOW THE FIGHT. The first campaign's strip and the TRAINING OP teach by one rule: a lesson comes when it is of use, it is over when it has stood long
// enough to be read and was done (or the turns for it are up), and doing a thing before its card has been read teaches nothing: the card still comes, shorter, with
// what the doing did not show. They used to stand in a fixed row and what was done was ticked off unread, so somebody who moved and fired under the first card was
// told of overwatch with a hurt hostile beside them, on a bar without FIRE.
// A lesson orders nobody about, holds no input back and never shares the slot with the briefing or a field tip.
public partial class Game
{
    public sealed class Lesson
    {
        public string Code;                     // stable id, and the drill's word in the top bar
        public Func<Game, string> Text;         // read as the card opens, and again only when the squad is seen: nobody's sentence changes under their eyes
        public Func<Game, bool> When;           // of use now?
        public Func<Game, bool> Done;           // did they do it?
        public string Verb;                     // the button it speaks of, which stays bright
        public bool First;                      // comes before a card that is up: the moment will not wait
        public int Patience;                    // player turns after which it is over undone (0: at once)
    }

    // ── the first campaign ──
    public int TutStep = -1;                    // which card is up; -1: none
    bool _tutMoved, _tutOver, _tutShot, _tutGrenade, _tutAbility;
    public const int TutStepMove = 0, TutStepConceal = 1, TutStepOverwatch = 2, TutStepFire = 3, TutStepDone = 4;
    /// What the FIRE cards say of a second shot, in the lessons and on the button.
    public static string SecondShot => $"a second shot the same turn is RUSHED: {SnapAim} aim";
    const string HidingRule = "You start CONCEALED: they do not know you are here until you fire or come close. The first attack from hiding is an AMBUSH, with more aim and crit.";

    public static readonly Lesson[] TutLessons =
    {
        new() { Code = "MOVE", Patience = 1,
            Text = g => (g._tutMoved ? "" : "Click a tile inside the SOLID BLUE line: the soldier with the yellow ring MOVES there for 1 of 2 actions. ")
                + "Out to the DASHED line costs both. Point at a tile first: SHIELDS on its edges are the cover it gives, and only from that side. End your moves behind one.",
            When = g => true, Done = g => g._tutMoved },
        new() { Code = "HIDING", Patience = 1,
            Text = g => HidingRule + " So take your places first: you choose where the fight starts.",
            When = g => g.SquadConcealed, Done = g => true },
        new() { Code = "OVERWATCH", Patience = 1, Verb = "overwatch",
            Text = g => (g._tutOver ? "OVERWATCH: that soldier fires at the first hostile that moves into view." : "No shot from here? Set OVERWATCH: press [2] twice, and that soldier fires at the first hostile that moves into view. It ends their turn.")
                + " [2] and then a click on a tile watches only that way, with better aim. When everybody has acted, END TURN.",
            When = g => g.WatchReady && !g.AnyShot(1) && (!g.SquadConcealed || g._turnCount >= 2), Done = g => g._tutOver },
        new() { Code = "FIRE", Patience = 2, Verb = "shoot", First = true,
            Text = g => (g._tutShot ? "" : (g.SquadConcealed ? "They have not seen you, so this shot is an AMBUSH: more aim and crit. " : "") + "Click a hostile to FIRE, for 1 action. ")
                + $"After a shot, move behind cover with the other action; {SecondShot}. From a side where a hostile has no cover it is FLANKED: easier to hit, and hurt worse.",
            When = g => g.ShotNow && (g._tutMoved || !g.SquadConcealed || g.Knows(TutStepMove)), Done = g => g._tutShot },
        new() { Code = "DONE",
            Text = g => (g.Knows(TutStepConceal) ? "" : HidingRule + " ") + "Those are the basics. [K] opens the FIELD MANUAL at any time: every enemy, verb and rule is in it.",
            When = g => g.Knows(TutStepMove) && g.Knows(TutStepOverwatch) && g.Knows(TutStepFire) && (g.Knows(TutStepConceal) || !g.SquadConcealed), Done = g => true },
    };
    /// Lessons not read in mission 1 come in mission 2. After that the strip is over.
    const int TutMissions = 2;
    /// Lessons that were read are kept in the profile, in the field tips' mask: quitting between two missions unlearns nothing.
    public const int TutBit = 24;

    bool _teaching;      // the strip runs this mission
    bool _tutPending;    // and waits for the briefing to go
    /// True while the strip is armed but yields to the briefing, which comes first (docs/DESIGN.md §1.2).
    public bool TutPending => _tutPending;
    /// Off-switch for that order (SIGHTLINE_BRIEFFIRST=0), so that BRIEFTEST can fail.
    static readonly bool BriefFirst = Environment.GetEnvironmentVariable("SIGHTLINE_BRIEFFIRST") != "0";
    /// SIGHTLINE_FIRSTRUN=1, screenshot only: the strip under NoPersist, so that a picture shows what a first player sees. Nothing is written.
    static readonly bool FirstRunShot = Environment.GetEnvironmentVariable("SIGHTLINE_FIRSTRUN") == "1";

    public string TutorialText => TutStep >= 0 && TutStep < TutLessons.Length ? _lessonText ?? TutLessons[TutStep].Text(this) : null;
    /// How many cards of the strip there have been, this one included.
    public int TutCount => Enumerable.Range(0, TutLessons.Length).Count(i => i != TutStep && Knows(i)) + 1;
    public int TrainCount => Enumerable.Range(0, TrainLessons.Length).Count(i => i != TrainStep && Knows(i)) + 1;

    void StartTutorialMaybe()
    {
        if (_run.Mission > TutMissions || (NoPersist ? !FirstRunShot : Display.TutorialSeen)) return;
        OpenLessons(NoPersist ? 0 : Display.TipsSeen >> TutBit & (1 << TutStepDone) - 1);
        _teaching = true; _tutPending = BriefFirst; TutStep = -1;
    }

    void UpdateTutorial(float dt)
    {
        if (!_teaching) return;
        if (_tutPending) { if (BriefLines != null) return; _tutPending = false; }
        int was = _lessonsKnown;
        TutStep = Teach(TutLessons, TutStep, dt);
        if (_lessonsKnown == was) return;
        if (Knows(TutStepDone)) CompleteTutorial();
        else if (!NoPersist) for (int i = 0; i < TutStepDone; i++) if (Knows(i)) Display.MarkTipSeen(TutBit + i);
    }

    /// The mission is over, or left: what was not read comes again, in the next one or the next run.
    void CloseTutorial(bool last)
    {
        if (_teaching && last && _run.Mission >= TutMissions) { CompleteTutorial(); return; }
        TutStep = -1; _teaching = _tutPending = false;
    }

    /// The strip is over for good. The !NoPersist gate matters: MarkTutorialSeen writes the settings file, and the SIGHTLINE_TUTORIAL picture opens the strip by itself.
    void CompleteTutorial()
    {
        TutStep = -1; _teaching = _tutPending = false;
        if (NoPersist) return;
        Display.MarkTutorialSeen();
        if (Knows(TutStepOverwatch)) Display.MarkTipSeen(OneLaneBit);      // the lesson has said it
    }

    /// SIGHTLINE_TUTORIAL=<n>, and the tests: this card, now.
    public void ShowTutorialStep(int step)
    {
        OpenLessons(0); _teaching = true; _tutPending = false;
        Open(TutLessons, TutStep = Math.Clamp(step, 0, TutLessons.Length - 1));
    }

    // ── the TRAINING OP: a scripted drill, never saved, started again with [P] ──
    /// The last lesson has no end of its own: the drill is over when the field is clear (CheckTraining).
    public static readonly Lesson[] TrainLessons =
    {
        new() { Code = "MOVE", Patience = 3,
            Text = g => "Two recruits, four targets, and nothing here touches your campaign. Click a tile inside the SOLID BLUE line: the soldier with the yellow ring MOVES there for 1 of 2 actions. Out to the DASHED line costs both. [Tab] or a click picks the other one.",
            When = g => true, Done = g => g._tutMoved },
        new() { Code = "COVER", Patience = 2,
            Text = g => "Low blocks take 20 off their aim, high ones 40, but only from the side they stand on. Point at a tile: SHIELDS on its edges show the cover it gives. End a move BESIDE a block.",
            When = g => true, Done = g => g.AnySoldierBesideCover() },
        new() { Code = "FLANK", Patience = 4,
            Text = g => g.SquadConcealed ? "Two targets hide behind the two high blocks in the middle, and the blocks shield them from your side. They have not seen you. Walk a soldier round the north or the south end until no block stands between you and one of them: that is a FLANK."
                : "A hostile behind a block is hard to hit from the front. Go round it: from a side where it has no cover it is FLANKED, easier to hit and hurt worse.",
            When = g => true, Done = g => g.AnySoldierHasFlankingShot() },
        new() { Code = "FIRE", Patience = 3, Verb = "shoot", First = true,
            Text = g => (g._tutShot ? "" : (g.SquadConcealed ? "They still sleep, so this shot is an AMBUSH: more aim and crit. " : "") + "Click a hostile to FIRE. ")
                + $"A shot costs 1 action and the turn goes on: move behind cover with the other one, for {SecondShot}.",
            When = g => g.ShotNow && (!g.SquadConcealed || g.Knows(2) || g.AnySoldierHasFlankingShot()), Done = g => g._tutShot },
        new() { Code = "GRENADE", Patience = 2, Verb = "grenade",
            Text = g => "FRAG [4], then a tile within the ring: it never misses, hits everybody in 3x3 tiles and breaks LOW cover. 1 action, and it is that soldier's attack for the turn: shoot OR throw. Each has one a mission.",
            When = g => g.Players.Any(p => p.Alive && p.CanAct && p.Grenades > 0 && !p.FiredThisTurn && g.Enemies.Any(e => e.Alive && Vision.Shows(e) && g.CanGrenade(p, e.X, e.Y))), Done = g => g._tutGrenade },
        new() { Code = "ABILITY", Patience = 2, Verb = "ability",
            Text = g => "Every class has an ability of its own on [5], and it needs a turn or two between uses. The ASSAULT pulls a hostile out of cover with GRAPPLE, the SHARPSHOOTER points one out for the squad with MARK.",
            When = g => g.Players.Any(p => p.Alive && g.CanAbility(p)), Done = g => g._tutAbility },
        new() { Code = "OVERWATCH", Patience = 2, Verb = "overwatch",
            Text = g => "No good shot, or fired already with an action left? Set OVERWATCH: press [2] twice, and that soldier fires at the first hostile that moves into view. [2] and then a click on a tile watches only that way, with better aim. It ends their turn. Then END TURN and let them come.",
            When = g => (g.FiredOn || g.WatchReady && !g.AnyShot(40)) && !g.SquadConcealed, Done = g => g._tutOver },
        new() { Code = "HURT", Patience = 1, First = true,      // only for whoever needs it: TrainOf does not count it before
            Text = g => (g.HurtRecruit is { } p ? $"{p.Name} has {p.Hp} of {p.MaxHp} HP left. " : "") + "Get them out of sight, or behind a block that stands between them and the shooters. At 0 a soldier is DOWN and bleeding, not dead yet: walk the other one beside them and TEND [E].",
            When = g => Mission.SoftDrill && !g.SomebodyBleeds && g.HurtRecruit != null, Done = g => g.HurtRecruit is not { } p || g.SoldierBesideCover(p) },
        new() { Code = "CLEAR",
            Text = g => "That is the loop: cover, flank, fire, watch. Clear the field to end the drill." + (Mission.SoftDrill ? " These drones fire training rounds; a real rifle bites harder." : "") + " [K] opens the FIELD MANUAL at any time.",
            When = g => Enumerable.Range(0, 7).All(g.Knows) || g.Knows(3) && g.AliveEnemies().Count == 1, Done = g => true },
    };
    public int TrainStep = -1;
    const int TrainHurt = 7;
    /// How many cards this drill has, as far as one can know: the one for somebody who is hurt counts once it has come.
    public int TrainOf => TrainLessons.Length - (Knows(TrainHurt) || TrainStep == TrainHurt ? 0 : 1);
    Unit HurtRecruit => Players.Where(p => p.Alive && !p.Downed && p.Hp * 2 <= p.MaxHp).MinBy(p => p.Hp);
    bool _drilling;
    public string TrainingText => TrainStep >= 0 && TrainStep < TrainLessons.Length ? _lessonText ?? TrainLessons[TrainStep].Text(this) : null;

    /// What the drill has shown the first campaign does not say again, word for word: its strip goes on with what is new.
    static readonly (string drill, int tut)[] Taught = { ("MOVE", TutStepMove), ("OVERWATCH", TutStepOverwatch), ("FIRE", TutStepFire) };
    int TaughtMask => Taught.Where(t => Knows(Array.FindIndex(TrainLessons, l => l.Code == t.drill))).Sum(t => 1 << t.tut);
    void DrillTaught() { int known = TaughtMask; for (int i = 0; i < TutStepDone; i++) if ((known >> i & 1) != 0) Display.MarkTipSeen(TutBit + i); }

    void StartDrill()
    {
        OpenLessons(0); _drilling = true;
        Open(TrainLessons, TrainStep = 0);
    }
    void UpdateTraining(float dt)
    {
        if (Mode != GameMode.Training || !_drilling) return;
        int at = TrainStep;
        // four targets are soon shot: what somebody has found by themselves needs no card
        for (int i = 4; i <= 6; i++) if (i != at && TrainLessons[i].Done(this)) _lessonsKnown |= 1 << i;
        if ((TrainStep = Teach(TrainLessons, TrainStep, dt)) != at && TrainStep >= 0) Audio.Play("select");
        if (Knows(TrainLessons.Length - 1)) _drilling = false;
    }
    /// SIGHTLINE_TRAINLESSON=<n>, and the tests: this card, now.
    public void ShowTrainingLesson(int step)
    {
        OpenLessons((1 << Math.Clamp(step, 0, TrainLessons.Length - 1)) - 1); _drilling = true;
        Open(TrainLessons, TrainStep = Math.Clamp(step, 0, TrainLessons.Length - 1));
    }

    // ── what both share ──
    int _lessonsKnown;                          // a bit each: read, and done or let go
    readonly float[] _lessonLeft = new float[9];     // s each still has to stand; 0: not opened yet
    string _lessonText;
    bool _lessonHid;          // it was written for a squad that nobody has seen
    int _lessonTurn;                            // the turn the one that is up came in
    const float LessonAgain = 4f;               // a card that was put aside comes back for this long at least
    public bool Knows(int lesson) => (_lessonsKnown >> lesson & 1) != 0;
    /// As fast as a briefing is reckoned to be read.
    public static float LessonSeconds(string text) => MathF.Max(6f, text.Split(' ').Length / 4f);

    void OpenLessons(int known)
    {
        _lessonsKnown = known; Array.Clear(_lessonLeft); _lessonText = null; _lessonTurn = _turnCount; _barWhole = false;
        _tutMoved = _tutOver = _tutShot = _tutGrenade = _tutAbility = false;
    }
    void Open(Lesson[] all, int i)
    {
        _lessonText = all[i].Text(this); _lessonHid = SquadConcealed; _lessonTurn = _turnCount;
        _lessonLeft[i] = MathF.Max(_lessonLeft[i] > 0 ? LessonAgain : LessonSeconds(_lessonText), MathF.Min(_lessonLeft[i], LessonSeconds(_lessonText)));
    }

    /// One tick: which lesson is up after it, or -1.
    int Teach(Lesson[] all, int at, float dt)
    {
        if (Phase != Phase.PlayerTurn) return at;       // it stays up through their turn, and nobody reads it then
        int Wanted(bool first) { for (int n = 0; n < all.Length; n++) { int i = first ? all.Length - 1 - n : n; if (!Knows(i) && (!first || all[i].First) && all[i].When(this)) return i; } return -1; }      // of two that will not wait, the later in the list
        if (at >= 0)
        {
            var l = all[at];
            if (TendFirst && !(l.First && l.When(this))) return -1;       // it comes back; TEND is what counts now
            if (_lessonHid && !SquadConcealed) { _lessonText = l.Text(this); _lessonHid = false; }      // THEY STILL SLEEP was up while they shot
            _lessonLeft[at] = MathF.Max(0.001f, _lessonLeft[at] - dt);
            if (_lessonLeft[at] <= 0.001f && (l.Done(this) || _turnCount - _lessonTurn >= (_drilling && Knows(3) ? 1 : l.Patience))) _lessonsKnown |= 1 << at;
            else if (Wanted(true) is var w && (w < 0 || w == at || l.First && w < at)) return at;
        }
        if (CalloutText != null || BriefLines != null) return -1;
        int next = Wanted(true); if (next < 0 && !TendFirst) next = Wanted(false);
        if (next >= 0) Open(all, next);
        return next;
    }

    /// Somebody who has not fired yet (`again`: or who has) could fire at a hostile in the picture, with this chance at least.
    bool AnyShot(int hit, Unit by = null, bool again = false) => Players.Any(p => (by == null || p == by) && p.Alive && !p.IsVip && p.CanAct && (again || !p.FiredThisTurn) && Enemies.Any(e => e.Alive && Vision.Shows(e) && CanTarget(p, e) && AsFired(p, () => Combat.ComputeOdds(Grid, p, e)).HitChance >= hit));
    /// One action left after a shot: the watch is worth more than a RUSHED second one.
    bool FiredOn => Players.Any(p => p.Alive && !p.Downed && !p.IsVip && p.CanAct && p.FiredThisTurn && p.Ammo > 0);
    /// Somebody could press [2] now: with everybody spent, or the clip dry, the card spoke of a dark button.
    bool WatchReady => Players.Any(p => p.Alive && !p.Downed && !p.IsVip && p.CanAct && p.Ammo > 0);
    /// With a chance worth telling a beginner of.
    bool ShotNow => AnyShot(40);

    // ── the bar ──
    // While nobody has seen the squad and the lesson about FIRE would be of no use, it carries OVERWATCH alone. From then on every verb can be the right one, and all are there.
    bool _barWhole;
    bool _showAllLocal;   // the harness never writes the profile
    public bool ShowAllVerbs => NoPersist ? _showAllLocal : Display.ShowAllVerbs;
    public void ToggleShowAllVerbs()
    {
        if (NoPersist) _showAllLocal = !_showAllLocal; else Display.ToggleShowAllVerbs();
        Audio.Play("select");
    }
    /// The drill, or the first mission of a player who has not had the lessons.
    public bool OnboardingActive => Mode == GameMode.Training ? _drilling : Mode == GameMode.Campaign && _run != null && _run.Mission <= 1 && _teaching;
    public bool VerbStagingActive => OnboardingActive && !ShowAllVerbs && !(_barWhole |= !SquadConcealed || (Mode == GameMode.Training ? TrainLessons : TutLessons)[TutStepFire].When(this));
    public bool VerbRevealed(string id) => !VerbStagingActive || id is "overwatch" or "stabilize";
    /// The verb the card is about; "" for a lesson of the board; null: no lesson is up.
    public string LessonVerb => TutorialText != null ? TutLessons[TutStep].Verb ?? "" : TrainingText != null ? TrainLessons[TrainStep].Verb ?? "" : null;
    /// A soldier is standing beside (4-way) a cover block — the COVER lesson's solved state.
    public bool AnySoldierBesideCover()
    {
        foreach (var p in Players)
        {
            if (!p.Alive || p.IsVip || p.Downed) continue;
            for (int d = 0; d < 4; d++)
            {
                int nx = p.X + (d == 0 ? 1 : d == 1 ? -1 : 0);
                int ny = p.Y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                if (!Grid.InBounds(nx, ny)) continue;
                var t = Grid.Tiles[nx, ny];
                if (t == TileType.LowCover || t == TileType.HighCover) return true;
            }
        }
        return false;
    }

    /// Some soldier currently has a FLANKING line on some live hostile — the FLANK lesson's
    /// solved state. Reads the same Combat.ComputeOdds the HUD shows, so the lesson can never
    /// disagree with the reticle the player is looking at.
    public bool AnySoldierHasFlankingShot()
    {
        foreach (var p in Players)
        {
            if (!p.Alive || p.IsVip || p.Downed) continue;
            foreach (var e in Enemies)
            {
                if (!e.Alive || !Vision.Shows(e)) continue;
                if (!Grid.HasLineOfSight(p.X, p.Y, e.X, e.Y)) continue;
                if (Combat.ComputeOdds(Grid, p, e).Flanked) return true;
            }
        }
        return false;
    }
}
