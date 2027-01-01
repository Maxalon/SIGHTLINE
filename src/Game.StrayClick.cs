using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// A CLICK MEANT FOR A HOSTILE IS NOT AN ORDER TO WALK. The hostile has just died, moved, or slipped behind a wall, and the same click would
/// send a soldier to where it stood. The first such click only says so; the next one is an ordinary click, once there was time to read why.
/// It is meant for a hostile if the pointer has not moved since it was on one, however long ago that is; or if it hits the place one stood on, on the
/// board or on the picture, within `GoneSeconds` of the change or of picking the next soldier. The second click on the place of a throw or a shot at
/// a barrel is the same slip. Everywhere else, and always for the second click, the board answers at once.
public partial class Game
{
    /// SIGHTLINE_CLICKGUARD=0: such a click walks.
    public static bool ClickGuard = true;
    /// SIGHTLINE_CLICKSLIPS=0: the guard before 2026-12-31. A double click on it walks, and so does one with the next soldier, one after a throw, and one where
    /// the marker was drawn when that is not where it stood.
    public static bool ClickSlips = true;
    const double GoneSeconds = 4, ReadSeconds = 0.8;
    const float Still = 8f;                                 // pixels a hand at rest may drift

    readonly Dictionary<Unit, Unit> _stood = new();         // the hostiles on the picture when the board last took orders, and a copy of each as it stood
    readonly Dictionary<Unit, Unit> _gone = new();          // those that are not there any more, since this turn's last change
    readonly Dictionary<Unit, Rectangle> _drawnAt = new();  // where on the picture their markers were: the picture may have gone elsewhere since
    readonly Dictionary<Unit, Rectangle> _goneFrom = new(); // the same for those that are gone, as it was before they went: one that only ran off has a new place on the picture
    readonly HashSet<Unit> _fellSeen = new();               // whose death was on the picture: of the others we only say that they are out of sight
    double _goneUntil; int _stoodTurn = -1, _gonePicks;
    (Unit who, Unit was, Vector2 at, (int x, int y)? cursor)? _aimedAt;
    (Vector2 at, (int x, int y)? cursor)? _didAt;           // where something was thrown or fired that has no hostile's marker
    (string said, Vector2 at, (int x, int y)? cursor, double until)? _heldBack;

    static bool Left(Unit e, Unit was) => !e.Alive || (e.X, e.Y) != (was.X, was.Y) || !Vision.Shows(e);
    (int x, int y)? CursorTile => KbCursor ? (CurX, CurY) : null;
    bool SamePoint(Vector2 at, (int x, int y)? cursor) => cursor == CursorTile && (cursor != null || Vector2.Distance(at, Hud.Mouse()) <= Still);

    /// Once per frame in which the board takes orders, before the input is read.
    void TrackTargets()
    {
        if (_stoodTurn != _turnCount) { _stoodTurn = _turnCount; _stood.Clear(); _gone.Clear(); _goneFrom.Clear(); }      // in their turn they all move: only a pointer at rest is about one of them then
        bool news = false;
        foreach (var (e, was) in _stood) if (Enemies.Contains(e) && Left(e, was)) { _gone[e] = was; if (_drawnAt.TryGetValue(e, out var then)) _goneFrom[e] = then; news = true; }
        if (news || ClickSlips && _gonePicks != _picks) _goneUntil = Inp.GetTime() + GoneSeconds;      // the next soldier is asked for: the same click again, with somebody else
        _gonePicks = _picks; var cam = Cam3D;
        foreach (var e in Enemies)
            if (!e.Alive || !Vision.Shows(e)) _stood.Remove(e);
            else { if (!_stood.TryGetValue(e, out var was) || Left(e, was)) _stood[e] = e.Ghost(); _drawnAt[e] = View3D.MarkerAt(Grid, e, cam).Bounds; }
        if (HoverValid && SeenUnitAt(HoverX, HoverY) is { Team: Team.Enemy } on && _stood.TryGetValue(on, out var now)) _aimedAt = (on, now, Hud.Mouse(), CursorTile);
        else if (_aimedAt is { } a && (!Enemies.Contains(a.who) || a.cursor != CursorTile || a.cursor == null && Vector2.Distance(a.at, Hud.Mouse()) > Still)) _aimedAt = null;
        if (_didAt is { } d && !SamePoint(d.at, d.cursor)) _didAt = null;
    }

    /// A click or SPACE on the board. What it throws or fires is remembered: the same press again is not an order to walk there.
    void PressBoard(int x, int y)
    {
        bool armed = Targeting; int acts = Players.Sum(p => p.ActionsLeft);
        BoardAct(x, y);
        if (armed && !Targeting && (_anims.Count > 0 || Players.Sum(p => p.ActionsLeft) < acts)) _didAt = (Hud.Mouse(), CursorTile);
    }

    /// Said now, and for as long as it takes to read it the same press is the same slip.
    string HoldBack(string why)
    {
        if (ClickSlips) _heldBack = (why, Hud.Mouse(), CursorTile, Inp.GetTime() + ReadSeconds);
        return why;
    }

    /// What to say to a click on this tile that was meant for a hostile. Null: it was not.
    string MeantFor(int x, int y)
    {
        if (!ClickGuard || AutoPlay) return null;
        if (_heldBack is { } h && Inp.GetTime() < h.until && SamePoint(h.at, h.cursor)) return h.said;
        string again = _plan is { No: null } || MoveRefusal(x, y) == null ? KbCursor ? ". PRESS AGAIN TO GO THERE" : ". CLICK AGAIN TO GO THERE" : "";
        Unit who = _aimedAt?.who; bool view = false;
        if (_aimedAt is { } a && !Left(a.who, a.was)) { view = KbCursor || Vector2.Distance(a.at, Hud.Mouse()) < 1f; if (!view) who = null; }      // auto-cam took the picture away from under the pointer; or the hand has just gone past the edge of the marker, and means the ground there
        if (who == null && Inp.GetTime() < _goneUntil)
            foreach (var (e, was) in _gone) if ((was.X, was.Y) == (x, y) || !KbCursor && (View3D.OnMarker(Grid, was, Hud.Mouse(), Cam3D) || ClickSlips && _goneFrom.TryGetValue(e, out var box) && Raylib.CheckCollisionPointRec(Hud.Mouse(), box))) { who = e; break; }
        // one that is alive and ran off, and the walk onto its tile takes the whole turn: nobody sends a soldier there by a slip, however late in the turn
        if (who == null && ClickSlips && Selected is { } walks && MoveCost != null && MoveCost[x, y] > walks.MoveBudget)
            foreach (var (e, was) in _gone) if (e.Alive && (was.X, was.Y) == (x, y)) { who = e; break; }
        bool quick = !KbCursor && Hud.StrayClick(Hud.Mouse());                                  // on the heels of the shot: every one of them
        if (who == null && quick) foreach (var e in _gone.Keys) if (!e.Alive) who = e;
        if (who == null && ClickSlips)
        {
            if (Inp.GetTime() < _noShotUntil) { _noShotUntil = 0; return HoldBack("NO TARGET FROM HERE" + again); }
            if (_didAt != null) { _didAt = null; return HoldBack("ALREADY DONE" + again); }
        }
        if (who == null) return null;
        string say = $"{(view ? "THE VIEW" : who.Name)} {(_fellSeen.Contains(who) ? "IS DEAD" : view || who.Alive && Vision.Shows(who) ? "HAS MOVED" : "IS OUT OF SIGHT")}{again}";
        if (quick) return say;
        _aimedAt = null; _didAt = null; _gone.Clear(); return HoldBack(say);
    }
}
