using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// A watch that did not fire although the squad saw somebody walk: the log says why, once their turn is over. Tells, decides nothing.
public partial class Game
{
    readonly Dictionary<Unit, (string Who, int Near, string Why)> _heldFire = new();      // the nearest thing to a shot this turn

    void NoteHeldFire(Unit w, Unit mover)
    {
        if (AutoPlay || w.Team != Team.Player || Phase != Phase.EnemyTurn || !SquadSeesTile(mover.X, mover.Y)) return;
        var (near, why) = Util.TileDist(w.X, w.Y, mover.X, mover.Y) > w.Weapon.MaxRange ? (1, "out of range")
            : !Grid.CanSee(w.X, w.Y, mover.X, mover.Y) ? (0, "no line")
            : w.OwFocused && !InOwCone(w, mover.X, mover.Y) ? (2, "outside the lane")
            : !CanTarget(w, mover) ? (2, "cannot be hit now")
            : HoldsFire(w, mover) ? (3, $"under {Combat.ReactFloor}%") : (9, null);
        if (!_heldFire.TryGetValue(w, out var had) || near > had.Near) _heldFire[w] = (mover.Name, near, why);
    }

    void SayHeldFire()
    {
        foreach (var (w, h) in _heldFire.Where(p => p.Key.Alive && !p.Key.Downed && p.Value.Why != null).Take(3))
            Stats.Log(_turnCount, (int)Team.Player, $"{w.Name} held fire on {h.Who}: {h.Why}");
        _heldFire.Clear();
    }
}
