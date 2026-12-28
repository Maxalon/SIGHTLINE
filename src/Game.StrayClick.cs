using System.Collections.Generic;
using System.Numerics;

namespace Sightline;

/// A CLICK MEANT FOR A HOSTILE IS NOT AN ORDER TO WALK. The hostile has just died, moved, or slipped behind a wall, and the same click would
/// send a soldier to where it stood. The first such click only says so; the next one is an ordinary click.
/// It is meant for a hostile if the pointer has not moved since it was on one, however long ago that is; or if it hits the place one stood on
/// or its marker, within `GoneSeconds` of the change. Everywhere else, and always for the second click, the board answers at once.
public partial class Game
{
    /// SIGHTLINE_CLICKGUARD=0: such a click walks.
    public static bool ClickGuard = true;
    const double GoneSeconds = 4;
    const float Still = 8f;                                 // pixels a hand at rest may drift

    readonly Dictionary<Unit, Unit> _stood = new();         // the hostiles on the picture when the board last took orders, and a copy of each as it stood
    readonly Dictionary<Unit, Unit> _gone = new();          // those that are not there any more, since this turn's last change
    readonly HashSet<Unit> _fellSeen = new();               // whose death was on the picture: of the others we only say that they are out of sight
    double _goneUntil; int _stoodTurn = -1;
    (Unit who, Unit was, Vector2 at, (int x, int y)? cursor)? _aimedAt;

    static bool Left(Unit e, Unit was) => !e.Alive || (e.X, e.Y) != (was.X, was.Y) || !Vision.Shows(e);
    (int x, int y)? CursorTile => KbCursor ? (CurX, CurY) : null;

    /// Once per frame in which the board takes orders, before the input is read.
    void TrackTargets()
    {
        if (_stoodTurn != _turnCount) { _stoodTurn = _turnCount; _stood.Clear(); _gone.Clear(); }      // in their turn they all move: only a pointer at rest is about one of them then
        bool news = false;
        foreach (var (e, was) in _stood) if (Enemies.Contains(e) && Left(e, was)) { _gone[e] = was; news = true; }
        if (news) _goneUntil = Inp.GetTime() + GoneSeconds;
        foreach (var e in Enemies)
            if (!e.Alive || !Vision.Shows(e)) _stood.Remove(e);
            else if (!_stood.TryGetValue(e, out var was) || Left(e, was)) _stood[e] = e.Ghost();
        if (HoverValid && SeenUnitAt(HoverX, HoverY) is { Team: Team.Enemy } on && _stood.TryGetValue(on, out var now)) _aimedAt = (on, now, Hud.Mouse(), CursorTile);
        else if (_aimedAt is { } a && (!Enemies.Contains(a.who) || a.cursor != CursorTile || a.cursor == null && Vector2.Distance(a.at, Hud.Mouse()) > Still)) _aimedAt = null;
    }

    /// What to say to a click on this tile that was meant for a hostile. Null: it was not.
    string MeantFor(int x, int y)
    {
        if (!ClickGuard || AutoPlay) return null;
        Unit who = _aimedAt?.who; bool view = false;
        if (_aimedAt is { } a && !Left(a.who, a.was)) { view = KbCursor || Vector2.Distance(a.at, Hud.Mouse()) < 1f; if (!view) who = null; }      // auto-cam took the picture away from under the pointer; or the hand has just gone past the edge of the marker, and means the ground there
        if (who == null && Inp.GetTime() < _goneUntil)
            foreach (var (e, was) in _gone) if ((was.X, was.Y) == (x, y) || !KbCursor && View3D.OnMarker(Grid, was, Hud.Mouse(), Cam3D)) { who = e; break; }
        bool quick = !KbCursor && Hud.StrayClick(Hud.Mouse());                                  // on the heels of the shot: every one of them
        if (who == null && quick) foreach (var e in _gone.Keys) if (!e.Alive) who = e;
        if (who == null) return null;
        if (!quick) { _aimedAt = null; _gone.Clear(); }
        return $"{(view ? "THE VIEW" : who.Name)} {(_fellSeen.Contains(who) ? "IS DEAD" : view || who.Alive && Vision.Shows(who) ? "HAS MOVED" : "IS OUT OF SIGHT")}{(_plan is { No: null } || MoveRefusal(x, y) == null ? KbCursor ? ". PRESS AGAIN TO GO THERE" : ". CLICK AGAIN TO GO THERE" : "")}";
    }
}
