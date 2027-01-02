using System;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// THE END OF A FIGHT GETS ITS TIME. The rules decide as they always did, in CheckEnd; what they decided waits in `EndMoment.Then` while the
// board plays the end out: the body falls, a beat, the word, and only then the sheet. Any key or click goes straight to the sheet. ANIM SPEED
// shortens it, a bot never gets one, and quitting in the middle settles the mission first (SettleForQuit).
// The picture is in View3D.End.cs, the words in Hud.End.cs. SIGHTLINE_ENDMOMENT=0: the sheet at once; =1: in the harness too.
public partial class Game
{
    public static bool EndMoments;      // the player's launch sets it

    public enum EndKind { Won, Boss, Finale, Setback, Over }

    public sealed class EndMoment
    {
        public EndKind Kind; public string Word, Sub; public int X, Y; public bool Dark;     // Dark: nobody is left who scans
        public Unit[] Fell = Array.Empty<Unit>();      // nobody is left who stands: who went in and does not come back
        public float T, WordAt, Length; public bool Sounded; public Action Then;
        public bool Won => Kind <= EndKind.Finale;
        /// How far the wave has come, in tiles; it starts with the beat after the blow.
        public float Wave => MathF.Max(0f, T - WaveAt) * (Kind == EndKind.Finale ? 15f : 22f);
        public float WaveAt => Kind switch { EndKind.Finale => 1.1f, EndKind.Boss => 0.6f, EndKind.Over => 0.7f, _ => 0.25f };
    }
    public EndMoment Ending;            // null while the mission runs
    bool _endPassing;
    double _endShut = -1;               // when a click cut the moment short: its double must not press a button of the sheet

    /// The last death that counted, for the words and the last sheet.
    struct FellRec { public Unit On, By; public int X, Y; }
    FellRec _blow;
    public string LastBlowBy, LastBlowOn;       // of the run, for the VICTORY sheet
    public System.Collections.Generic.List<Unit> EndHome;       // who stood there when the finale was won: the roster is filled up again before the sheet is drawn

    void NoteBlow(Unit fell, Unit by)
    {
        if (Objective == Objective.Decapitate && Hvt != null && _blow.On == Hvt) return;      // whoever goes down in the same blast is not whom they came for
        _blow = new FellRec { On = fell, By = by is { Team: Team.Player } ? by : null, X = fell.X, Y = fell.Y };
        NameBlow();
    }
    void NameBlow()
    {
        if (_blow.On is not { Team: Team.Enemy } foe) return;
        LastBlowOn = Bare(foe.Name); LastBlowBy = _blow.By?.Name;
    }

    /// At the head of whatever closes a mission. True: the moment has begun, and `then` is called again when it is over.
    bool Holds(bool won, Action then, string why = null)
    {
        if (!EndMoments || AutoPlay || _endPassing) return false;
        if (Ending != null) return true;
        bool last = _run != null && Mode == GameMode.Campaign && _run.Mission >= Run.MaxMissions, stand = SomebodyStands;
        bool goesOn = !won && Mode == GameMode.Campaign && (why == "PULL OUT" || why == "AGAIN");
        var e = Ending = new EndMoment { Then = then, Kind = won ? last ? EndKind.Finale : BossLast ? EndKind.Boss : EndKind.Won : goesOn ? EndKind.Setback : EndKind.Over };
        e.Dark = !won && !AlivePlayers().Any(p => !p.IsVip);
        (e.WordAt, e.Length) = e.Kind switch
        {
            EndKind.Finale => (2.6f, 7.2f), EndKind.Boss => (1.0f, 3.6f), EndKind.Won => (0.55f, 2.5f), EndKind.Setback => (1.1f, 3.6f), _ => (1.9f, 5.2f),
        };
        (e.Word, e.Sub) = won ? WonWords(last) : LostWords(why, stand, goesOn);
        (e.X, e.Y) = EndPlace(won);
        if (!won && !stand && Mode == GameMode.Campaign && Players.Where(p => !p.IsVip && (!p.Alive || p.Downed)).ToArray() is { Length: > 0 } fell) { e.Fell = fell; e.Length += goesOn ? 3.6f : 1.8f; }
        Selected = null; HoverValid = false; PathPreview.Clear(); AimMode = false; Arming = null; BannerTimer = 0f; CalloutText = null; BriefLines = null;
        if (e.Kind != EndKind.Won) { Fx.Texts.Clear(); }
        return true;
    }

    bool BossLast => Objective == Objective.Decapitate || Bosses.Is(_blow.On) && AliveEnemies().Count == 0;

    (string, string) WonWords(bool last)
    {
        string by = _blow.On is { Team: Team.Enemy } && _blow.By != null ? _blow.By.Name : null;
        if (Objective == Objective.Decapitate && Hvt is { Alive: false })
            return ($"THE {(LastBlowOn ?? Bare(Hvt.Name)).ToUpperInvariant()} IS DOWN", by == null ? null : last ? $"{by} struck the last blow" : $"{by} got it");
        if (BossLast && LastBlowOn != null) return ($"THE {LastBlowOn.ToUpperInvariant()} IS DOWN", by == null ? "nobody is left to fight" : $"{by} got it, and the field is clear");
        if (AliveEnemies().Count == 0 && Objective != Objective.Defend) return ("FIELD CLEARED", by == null ? "nobody is left to fight" : $"{by} got the last one");
        string left = LeftBehindLastMission > 0 && Aboard.Count > 0 ? LeftBehindLastMission == 1 ? "one was left behind" : $"{LeftBehindLastMission} were left behind" : null;
        return Objective switch
        {
            Objective.Hack => ("THE HACK IS THROUGH", left ?? "everybody is out"),
            Objective.Sabotage => ("THE CHARGES ARE SET", left ?? "everybody is out"),
            Objective.Rescue or Objective.Escort => ("THE CAPTIVE IS OUT", left ?? "and the squad with them"),
            Objective.Steal => ("THE DRIVE IS OUT", left ?? "and the squad with it"),
            Objective.Defend => ("THE GROUND IS HELD", null),
            _ => ("EVERYBODY IS OUT", left),
        };
    }

    (string, string) LostWords(string why, bool stand, bool goesOn)
    {
        string fell = _blow.On is { Team: Team.Player, IsVip: false } d ? $"{d.Name} was the last to fall" : null;
        if (why is null or "RUN OVER" || why == "AGAIN" && !stand)
            return (Mode == GameMode.Training ? "BOTH RECRUITS ARE DOWN" : "THE SQUAD IS GONE", why == "AGAIN" ? (fell == null ? "" : fell + ". ") + "An emergency squad gets one last try" : fell);
        if (why == "AGAIN") return ItLeft ? ("IT GOT AWAY", "there is one more try") : (HoldLost ? "GROUND LOST" : "THE MISSION IS LOST", "An emergency squad gets one last try");
        if (why == "PULL OUT") return (_pullWhy, "the squad pulls out");
        return (why, stand ? "the run ends here" : fell);
    }
    string _pullWhy;

    /// Where the operator looks: at the body that ended it, or at the place the mission was about.
    (int, int) EndPlace(bool won)
    {
        if (_blow.On != null && (won ? _blow.On.Team == Team.Enemy && (_blow.On == Hvt || AliveEnemies().Count == 0) : _blow.On.Team == Team.Player)) return (_blow.X, _blow.Y);
        if (!won && Hvt is { Alive: true } h && Vision.Shows(h)) return (h.X, h.Y);
        if (EvacZone.Count > 0 && (Aboard.Count > 0 || Objective is Objective.Evac or Objective.Escort or Objective.Rescue or Objective.Steal)) { var z = EvacZone.OrderBy(t => t.x).ThenBy(t => t.y).ToList(); return z[z.Count / 2]; }
        var p = Selected ?? Players.FirstOrDefault(q => q.Alive) ?? Players.FirstOrDefault();
        return p != null ? (p.X, p.Y) : (Grid.W / 2, Grid.H / 2);
    }

    /// One frame of it, from Update, in place of everything that plays or decides.
    void UpdateEnding(float dt)
    {
        var e = Ending;
        // the click of the shot itself may still be coming down; the first instant takes none
        if (e.T > 0.35f && (Inp.IsMouseButtonPressed(MouseButton.Left) || Inp.IsMouseButtonPressed(MouseButton.Right) || Inp.GetKeyPressed() is not 0 and not (int)KeyboardKey.M and not (int)KeyboardKey.F2 and not (int)KeyboardKey.F11)) { _endShut = Inp.GetTime(); CloseEnding(); return; }
        if (_killCam > 0f) return;                       // the blow plays out first
        e.T += dt * AnimSpeed;
        if (!e.Sounded && e.T >= e.WaveAt)
        {
            e.Sounded = true;
            Audio.Play(e.Won ? e.Kind == EndKind.Won ? "v_scan" : "st_release" : "st_signal");
        }
        View3D.EndFrame(this, e, dt * AnimSpeed);
        if (e.T >= e.Length) CloseEnding();
    }

    void CloseEnding()
    {
        var then = Ending.Then; Ending = null; _endPassing = true;
        try { then(); } finally { _endPassing = false; View3D.EndOver(); }
    }

    /// The sheet that comes up under a click is not pressed by its double.
    bool SheetTooFresh => !AutoPlay && _endShut >= 0 && Inp.GetTime() - _endShut is >= 0 and < 0.4;
}
