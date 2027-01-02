using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// THE BLOW COMES FIRST. Whatever gives a hidden squad away wakes the pods in sight, and a woken pod runs for cover at once. That run was put in the queue
// before the blow that caused it: a frag from hiding burst where they had stood, though its preview had promised the damage, a GRAPPLE pulled at somebody who had left,
// and a shot was seen to hit a runner. Now they wake at once and stand where they are until the blow has landed; whoever survives it runs then, and plans on the board it left.
// An order that strikes opens a `Blow()`; `ActivatePod` asks it. SIGHTLINE_BLOWFIRST=0: the old way.
public partial class Game
{
    public static bool BlowFirst = true;
    int _blows; readonly List<Unit> _startled = new();

    BlowScope Blow() { _blows++; return new BlowScope(this); }
    readonly struct BlowScope : IDisposable { readonly Game _g; public BlowScope(Game g) => _g = g; public void Dispose() => _g.BlowEnds(); }
    void BlowEnds()
    {
        if (--_blows > 0 || _startled.Count == 0) return;
        var who = _startled.ToList(); _startled.Clear();
        Enqueue(new VerbAnim(g => g.Scatter(who), 0f), Team.Player);
    }

    /// Who has been startled and is still up runs for cover, unless something has sent them running already (FLUSH).
    void Scatter(List<Unit> who)
    {
        using var _t = Truth();
        var claimed = ClaimedTiles();
        foreach (var e in who) if (e.Alive && !HasQueuedStep(e, null)) RunForCover(e, claimed);
    }

    const string StartledSays = "Startled: they run for cover at once. This is not their turn";
    /// Hostiles that move in the squad's own turn had no word at all. Once a turn in the log, of those that are shown.
    void SayStartled(Unit e)
    {
        if (!Vision.Shows(e) || Stats.CombatLog.Any(l => l.Turn == _turnCount && l.Text == StartledSays)) return;
        Stats.Log(_turnCount, (int)Team.Enemy, StartledSays);
    }

    /// Where everybody with a walk still in the queue will end up.
    HashSet<(int x, int y)> ClaimedTiles()
    {
        var last = new Dictionary<Unit, (int x, int y)>();
        foreach (var a in _anims) if (a is MoveStepAnim ms && ms.Unit != null && ms.Unit.Alive) last[ms.Unit] = (ms.Tx, ms.Ty);
        return last.Values.ToHashSet();
    }

    /// The shot a bot springs its ambush with. A player who has the shot takes it; the bots gave themselves away first and shot at whoever was left in sight.
    /// SIGHTLINE_BOTFRAG=1, a measuring tool: with two or more in one blast they open with a frag, which they otherwise never do from hiding.
    public static bool BotAmbushFrag;
    void SpringAmbush(Unit u, Unit at)
    {
        Selected = u; if (BotAmbushFrag && SmartGrenade(u, preShot: true)) return;
        if (BlowFirst && CanTarget(u, at)) IssueShoot(at); else BreakConcealment(u, at, u.HasMod(WeaponMod.Suppressor));
    }
}
