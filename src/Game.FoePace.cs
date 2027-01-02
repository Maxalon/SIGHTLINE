using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

/// HOW LONG THE HOSTILES' TURN TAKES. Every hostile in sight used to hold up its plan for half a second, stand still, walk, stand still again and shoot; with
/// twelve of them that is 14 s. Now the plan stays up while it walks, so its beat can be short, and a hostile that shoots from where it stands shoots out of
/// its plan. The first three blows of a turn have their full time, those after them about two thirds of it; one that only walks or digs in hurts nobody and
/// gets a glance. Who shoots whom from where is marked for a third of a second at least before any round flies (FOEPACETEST).
/// Nothing overlaps: plans, walks, reactions and dice come one after the other exactly as before; only the pauses between them are shorter. What nobody sees
/// takes no time, or the pause would tell of it. No bot has any of this.
public partial class Game
{
    /// SIGHTLINE_FEEL99=0: the pauses of before, whole.
    public static bool Brisk = true;
    const int SlowBlows = 3;
    int _plansShown, _foeShots;         // of this turn: blows announced, and rounds fired at us
    public bool IntentWalked;           // it stands where it wanted to: no way to draw any more

    static bool MeansHarm(EnemyPlan p) => p.ShootTarget != null || p.Grenade || p.UseItem || p.ShoveTarget != null || p.SapTile != null || p.SiegeCharge != null || p.RelockTile != null || p.Rig != null || p.Brace;

    /// A step of a hostile that hurts nobody, or comes after the first few, is a quarter quicker.
    public float StrideOf(Unit u) => !Brisk || AutoPlay || Phase != Phase.EnemyTurn || u.Team != Team.Enemy || u != IntentUnit || IntentPlan == null || _plansShown <= SlowBlows && MeansHarm(IntentPlan) ? 1f : 0.75f;

    float _planSeen;                    // how long this plan has been on the picture
    void TickPlan(float dt) { if (IntentUnit != null && IntentUp && Vision.Shows(IntentUnit)) _planSeen += dt; }

    /// How long the plan stands before its owner moves.
    float PlanBeat(Unit e, EnemyPlan p)
    {
        if (Swift && !Vision.Shows(e)) return 0f;       // nothing is drawn of one nobody sees: nothing to wait for
        if (!Brisk) return TelegraphBeat;
        if (!MeansHarm(p)) return p.Path.Count > 0 ? 0.15f : 0.2f;
        return _plansShown++ < SlowBlows ? TelegraphBeat : p.Path.Count > 0 ? 0.24f : 0.34f;
    }

    /// From where it has come to a stand to the round. A hostile nobody sees has always the same pause.
    float ShotBeat(Unit e, EnemyPlan p)
    {
        if (!AutoPlay && AutoCamFocus() == null && View3D.ShotSlides(this, e, p.ShootTarget)) return 0.5f;       // the picture gets there first
        if (AutoPlay || !Brisk || !Vision.Shows(e)) return 0.2f;
        return MathF.Max(p.Path.Count == 0 ? 0f : _plansShown <= SlowBlows ? 0.2f : 0.1f, 0.34f - _planSeen);       // it may have walked into sight this moment
    }

    /// The word before any other thing a hostile does.
    float FoeBeat(Unit e, float was) => AutoPlay || !Brisk ? was : !Vision.Shows(e) ? 0f : _plansShown <= SlowBlows ? was : was * 0.6f;

    /// A round fired at us is over sooner once there have been three. Not one that drops somebody.
    public float FoeSettle(Unit a, Unit d, float was, float drawn)
    {
        if (!Brisk || AutoPlay || a.Team != Team.Enemy || d.Team != Team.Player || _foeShots < SlowBlows) return was;
        return MathF.Min(was, MathF.Max(drawn, 0.26f));
    }
    public void FoeShotSeen(Unit a) { if (a.Team == Team.Enemy) _foeShots++; if (a == IntentUnit) ClearIntent(); }

    /// The plan is on the picture while its owner waits or walks, and not under somebody else's shot.
    public bool IntentUp => ActiveAnim is null or WaitAnim || ActiveAnim is MoveStepAnim m && m.Unit == IntentUnit;

    /// One step of the state machine; true if it got anywhere.
    bool EnemyStep()
    {
        var was = (_aiIdx, _aiStage, _anims.Count, _patrolled); UpdateEnemy();
        return Phase == Phase.EnemyTurn && was != (_aiIdx, _aiStage, _anims.Count, _patrolled);
    }

    /// A step nobody sees, a beat of no length and the seams between two hostiles used to take a frame each: with twelve of them a second and a half, and the
    /// longer the more of them walked out of sight. Now the next one follows in the same frame (a hundredth of a second of thinking at most, or the picture would stick), in the order it always did, with the same look round in between.
    void NoTimeHasPassed()
    {
        if (!Brisk || !Swift || AutoPlay || _linking) return;
        _linking = true;
        try
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = 0; i < 200 && System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds < 10 && Phase == Phase.EnemyTurn && Ending == null && HitStop <= 0f && _killCam <= 0f && !Frozen; i++)
            {
                View3D.Observe(this); EnemyStallGuard(); MarchWatch();
                if (_anims.Count == 0) { CheckpointIfDue(); if (!EnemyStep()) return; continue; }
                var a = _anims[0]; if (!a.Started) { a.Started = true; a.OnStart(this); }
                if (!a.Timeless) return;                 // it has begun, and its time runs from the next frame
                if (a.Update(this, 0.0001f) && _anims.Count > 0 && _anims[0] == a) _anims.RemoveAt(0);
            }
        }
        finally { _linking = false; }
    }
    bool _linking;

    // the ground it will threaten, reckoned once for a plan and not every frame
    EnemyPlan _washOf; (int, int) _washAt; readonly List<(int x, int y)> _wash = new();
    public List<(int x, int y)> IntentWash(Unit e, int dx, int dy)
    {
        if (_washOf == IntentPlan && _washAt == (dx, dy)) return _wash;
        _washOf = IntentPlan; _washAt = (dx, dy); _wash.Clear(); int reach = e.Weapon.MaxRange;
        for (int x = 0; x < Grid.AW; x++) for (int y = 0; y < Grid.H; y++) if (Grid.IsFloor(x, y) && Util.TileDist(dx, dy, x, y) <= reach && Grid.CanSee(dx, dy, x, y)) _wash.Add((x, y));
        return _wash;
    }
}
