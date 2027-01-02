using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// Base class for queued, sequential animations that can mutate game state.
public abstract class Anim
{
    public bool Started;
    public virtual void OnStart(Game g) { }
    public abstract bool Update(Game g, float dt); // return true when finished
    public virtual void Draw(Game g) { }
    /// It has been carried out without taking any time: what comes next comes in the same frame (Game.FoePace.cs).
    public virtual bool Timeless => false;
}

/// THE STRIDE: where a MoveStepAnim sits in its walk. Presentation only — the sim never reads it.
public enum StepSeg { Single, First, Mid, Last }

/// Move a single unit one tile along its path; checks overwatch on arrival.
public class MoveStepAnim : Anim
{
    public Unit Unit;
    public int Tx, Ty;
    Vector2 _from, _to;
    float _t, _dur;

    public MoveStepAnim(Unit u, int tx, int ty) { Unit = u; Tx = tx; Ty = ty; }

    // ── THE STRIDE — the DRAWN stride, decoupled from the COMMIT clock ────────────────────────
    // Everything in this block is presentation. None of it is read by the sim, none of it draws
    // from Util.Rng, and none of it touches the commit clock (_t / _dur -> k >= 1 -> tile entry ->
    // OnUnitEnteredTile / overwatch), which is why the autoplay frame counts and PAIRTEST identity
    // are unchanged by the tween below. Before this, every tile of a walk eased in AND out and
    // re-kicked the lean, so a six-tile move was six separate lunges — the caterpillar.
    public StepSeg Seg = StepSeg.Single;
    /// Shared by every step of one walk (Game.EnqueuePath builds it): [0] = where the figure stood,
    /// [i+1] = the centre of step i's tile. The First step overwrites [0] with the live Unit.Pos at
    /// activation, so a walk starts from wherever the figure is DRAWN — a stale origin cannot snap it.
    public List<Vector2> Path;
    public int Index;
    /// VAULT: px of peak lift, and how long the leap is DRAWN over. The commit stays on _dur, so the
    /// tile entry — and any overwatch it draws — fires at exactly the frame it did before.
    public float Hop, VisDur;
    float _period = -1f;     // the wall-clock length this step's commit will actually take at the frame rate seen (predicted on the first frame)
    float _tau0;             // stride clock at activation (carried in from the previous step of the walk)
    bool _committed, _unseen;
    public override bool Timeless => _unseen;

    public const float StrideRamp  = 0.5f;    // push-off / brake, in step-times (a ONE-tile walk of this profile IS Util.EaseInOutQuad)
    public const float VaultHop    = 26f;     // px of lift at the top of a vault
    public const float VaultVisDur = 0.24f;   // s a vault is DRAWN over (its commit stays at _dur)

    /// The commit clock needs ceil(_dur / dt) frames: a 0.12 s step at 60 Hz commits on its 8th
    /// frame (0.1333 s), so 7.2 frames of motion were squeezed into 8 and the 0.8 of a frame lost
    /// at every tile boundary was a hitch on top of the easing (the "0.1 px" frame in FEELTEST's
    /// pre-fix profile). The drawn stride runs on the PREDICTED commit period instead, so it reaches
    /// each centre on the commit frame at one constant speed. A frame-time jitter makes the
    /// prediction miss by a frame; the stride clock is carried across steps (Unit.StrideTau), so a
    /// miss is a one-frame lead or lag the next step absorbs — never a snap back, never a stall.
    static float PredictPeriod(float dur, float dt) => MathF.Max(dur, MathF.Ceiling(dur / dt - 0.001f) * dt);

    /// Arc length (in STEPS) along the walk at stride clock `tau` (in step-times): a linear speed
    /// ramp over the first StrideRamp step-times, one constant stride, and the mirror-image brake.
    /// One push-off and one stop per WALK instead of one per tile. The stride speed is n/(n-ramp),
    /// so the figure trails the commit clock by at most ramp/2 of a step (16 px) during the push-off
    /// and leads it by the same on the brake — and by nothing at all in between.
    static float StrideS(float tau, int n)
    {
        float a = MathF.Min(StrideRamp, n * 0.5f);
        float v = n / (n - a);
        if (tau <= 0f) return 0f;
        if (tau >= n) return n;
        if (tau < a) return v * tau * tau / (2f * a);
        if (tau <= n - a) return v * (tau - a * 0.5f);
        float r = n - tau;
        return n - v * r * r / (2f * a);
    }

    Vector2 PathPoint(float s)
    {
        int n = Path.Count - 1;
        if (s <= 0f) return Path[0];
        if (s >= n) return Path[n];
        int i = (int)s;
        return Vector2.Lerp(Path[i], Path[i + 1], s - i);
    }

    // THE STRIDE — SIGHTLINE_FEELTEST thresholds (Game.Harness.FeelSelfTest reads them; they live
    // beside the tween they gate). Per-frame speed is measured on Unit.Pos at the harness's 1/60 dt.
    public const float FeelMidBand       = 0.5f;    // tiles excluded at each END of a walk (departure ramp / arrival brake)
    public const float FeelMinSpeedRatio = 0.60f;   // mid-path: slowest frame must be >= this x the fastest frame
    public const float FeelStallRatio    = 0.40f;   // mid-path: a frame under this x the mean speed is a STALL (zero allowed)
    public const float FeelVaultLiftMin  = 20f;     // px of peak Y lift a VAULT must show mid-flight

    /// Q1 STACKTEST probe (harness-only; ALWAYS null in normal play, so this costs one null
    /// check per step). Fires the instant a step becomes the ACTIVE anim — i.e. the moment the
    /// destination is committed to — which is exactly where a stale-plan collision is provable:
    /// Unit.X/Y is still the ORIGIN here, so `g.UnitAt(Tx,Ty)` non-null-and-not-self means this
    /// step is about to bury a living unit. Only one anim is ever active, so the occupant is
    /// stationary and the read is exact (no mid-move false positives).
    public static Action<Game, MoveStepAnim> StackProbe;

    public override void OnStart(Game g)
    {
        StackProbe?.Invoke(g, this);
        _from = Unit.Pos; _unseen = g.WalksUnseen(Unit, Tx, Ty);
        _to = Util.TileCenter(Tx, Ty);
        bool diag = Atlas.Dx(Unit.X, Tx) != 0 && Ty != Unit.Y;
        int f0 = Atlas.Floor(Unit.X), f1 = Atlas.Floor(Tx);       // the figure trails its tile: the last step counts too
        Unit.DrawFloor = Math.Max(Math.Max(f0, f1), Path != null && Seg is StepSeg.Mid or StepSeg.Last ? Unit.LastFloor : 0); Unit.LastFloor = f0;
        _dur = (diag ? 0.155f : 0.12f) * g.StrideOf(Unit);
        bool walk = Path != null && Seg != StepSeg.Single;
        if (walk)
        {
            if (Seg == StepSeg.First) { Path[0] = Unit.Pos; _tau0 = 0f; }
            else _tau0 = Unit.StrideTau;
        }
        // face along the SEGMENT, not from the drawn position: mid-walk the figure trails or leads
        // its tile by a few px, and a corner turned from there would come out a few degrees short.
        var d = walk ? Path[Index + 1] - Path[Index] : _to - _from;
        if (d.LengthSquared() > 0.01f) Unit.Facing = MathF.Atan2(d.Y, d.X);
        // THE STRIDE: the lean is the PUSH-OFF (Renderer reads it as a forward body tilt; it decays
        // in Game.DecayUnitFx), so it is kicked once per walk — First/Single — not once per tile: the
        // re-kick every 0.12 s was the pumping half of the caterpillar. A vault crouches harder
        // (1.5: the same decay holds it through the 0.24 s leap).
        if (Seg == StepSeg.Single || Seg == StepSeg.First) Unit.WalkLean = Hop > 0f ? 1.5f : 1f;
        g.Fx.Dust(_from + new Vector2(0, 8f), 3);   // a small puff kicks up as the foot leaves
        // RESONANCE A2 — a footfall PER TILE, panned to where the step actually happens.
        // Audio.Play("move") used to fire once per move COMMAND, so a six-tile sprint got a
        // single 80 ms thud at the start and then silence: movement, the most frequent action
        // in the game, was effectively unvoiced. Diagonals are a touch heavier (longer stride).
        //
        // This belongs in OnStart and NOWHERE else: OnStart runs when an anim becomes ACTIVE
        // (Game.cs's single `a.Started` site), never at Enqueue — enqueue-time OnStart is the
        // old movement-jitter bug, and it would also fire a whole path's footfalls at once.
        // (A hostile off the operator's picture makes neither puff nor sound: panned, it is a position.)
        // Left and right are not alike: every other step is a little softer. Up a slope or a stair it is the heavier foot.
        float rise = g.Grid.InBounds(Tx, Ty) && g.Grid.InBounds(Unit.X, Unit.Y) ? g.Grid.Elev(Tx, Ty) - g.Grid.Elev(Unit.X, Unit.Y) : 0f;
        if (Vision.Shows(Unit))
            Audio.Play(rise > 0f ? "climb" : "move", pitchVar: diag ? 0.085f : 0.07f,
                   panX: Util.Clamp(_from.X / Cfg.ScreenW, 0f, 1f), gainDb: rise <= 0f && ((Unit.X + Unit.Y) & 1) != 0 ? -2.5f : 0f);
    }

    public override bool Update(Game g, float dt)
    {
        if (_unseen) { _period = _dur; _t = MathF.Max(_dur, VisDur); }       // exactly one step of the stride, so whoever walks into view is drawn where they are
        else { if (_period < 0f && dt > 0f) _period = PredictPeriod(_dur, dt); _t += dt; }
        float k = Util.Clamp(_t / _dur, 0f, 1f);                     // the COMMIT clock — untouched
        bool walk = Path != null && Seg != StepSeg.Single;
        bool visDone;
        if (walk)
        {
            // the drawn stride: one profile over the whole walk, on the predicted commit period
            float tau = _tau0 + _t / (_period > 0f ? _period : _dur);
            Unit.StrideTau = tau;
            Unit.Pos = PathPoint(StrideS(tau, Path.Count - 1));
            visDone = k >= 1f;
        }
        else if (Hop > 0f && VisDur > _dur)
        {
            // VAULT: a crouch-spring-land arc over the cover. Unit.Pos is what the renderer draws, so
            // the lift goes into it; Unit.HopLift lets the shadow stay on the ground underneath.
            float kv = Util.Clamp(_t / VisDur, 0f, 1f);
            float lift = MathF.Sin(kv * MathF.PI) * Hop;
            Unit.Pos = Vector2.Lerp(_from, _to, Util.EaseInOutQuad(kv)) - new Vector2(0f, lift);
            Unit.HopLift = lift;
            visDone = kv >= 1f;
        }
        else
        {
            Unit.Pos = Vector2.Lerp(_from, _to, Util.EaseInOutQuad(k));   // Single: today's tween, exactly
            visDone = k >= 1f;
        }
        if (k >= 1f && !_committed)
        {
            _committed = true;
            int ox = Unit.X, oy = Unit.Y; Unit.X = Tx; Unit.Y = Ty;
            // the figure lands on the exact centre at the END of a walk (or of a one-tile step);
            // mid-walk it keeps its stride — a trail/lead of <= 16 px the next step absorbs.
            if (visDone && (!walk || Seg == StepSeg.Last)) Unit.Pos = _to;
            g.CrossWire(Unit, ox, oy);
            g.OnUnitEnteredTile(Unit);
            // a walk cut short right here (the tile entry drew a reaction that killed or downed the
            // mover, and its later steps were purged) must not leave the figure a stride off its tile
            if (walk && Seg != StepSeg.Last && !g.HasQueuedStep(Unit, this)) Unit.Pos = _to;
        }
        if (!(_committed && visDone)) return false;
        if (Hop > 0f)
        {
            // touchdown: exactly on the centre, shadow back under the feet, a puff and a heavier footfall
            Unit.Pos = _to; Unit.HopLift = 0f;
            g.Fx.Dust(_to + new Vector2(0, 8f), 5);
            if (Vision.Shows(Unit)) Audio.Play("land", pitchVar: 0.10f, panX: Util.Clamp(_to.X / Cfg.ScreenW, 0f, 1f));
        }
        return true;
    }
}

/// A patrol's walk that nobody sees: no time and no sound, but in its turn. Done at once it stood on a tile that a mate, planned before it, had still to cross.
public class UnseenWalkAnim : MoveStepAnim
{
    public UnseenWalkAnim(Unit u, int tx, int ty) : base(u, tx, ty) { }
    public override void OnStart(Game g) => StackProbe?.Invoke(g, this);
    public override bool Timeless => true;
    public override bool Update(Game g, float dt) { Unit.X = Tx; Unit.Y = Ty; Unit.SyncPos(); return true; }
}

/// SHOVE (forced-movement verb): a soldier slams an adjacent enemy one tile directly away.
/// If the destination is clear the enemy SLIDES there (its overwatch breaks + hunker clears,
/// and it's naturally exposed for follow-up fire). If the destination is BLOCKED it doesn't
/// move and takes collision damage (and rams any unit in the way). All resolution is applied
/// in OnStart (when this becomes the ACTIVE anim) via Game so kills/death are handled correctly.
public class ShoveAnim : Anim
{
    public Unit Shover, Target;
    public int Dx, Dy;          // shove direction (one of the 8 dirs, normalized to -1/0/1)
    bool _moves;                // destination is clear -> the target slides
    int _tx, _ty;               // destination tile (only used when _moves)
    int _fall;                  // levels it drops on the way (src/Levels.cs)
    bool _deadly;               // all the way down, on the finale's roof (src/Game.Roof.cs)
    Vector2 _from, _to;
    float _t;
    const float Dur = 0.16f;    // a quick, punchy slam

    public ShoveAnim(Unit shover, Unit target, int dx, int dy) { Shover = shover; Target = target; Dx = dx; Dy = dy; }

    public override void OnStart(Game g)
    {
        // face the shover toward the target (the lunge reads in the direction of the push)
        var face = Target.Pos - Shover.Pos;
        if (face.LengthSquared() > 0.01f) Shover.Facing = MathF.Atan2(face.Y, face.X);
        Shover.WalkLean = 1f;
        Shover.Recoil = new Vector2(Dx, Dy) * 5f;          // a small lunge forward

        if (!Target.Alive) { _moves = false; _from = _to = Target.Pos; return; }

        _moves = g.Grid.Push(Target.X, Target.Y, Dx, Dy, out _fall, out _tx, out _ty) && !g.IsOccupiedByOther(_tx, _ty, Target);
        _deadly = _fall > 0 && Shover.Team != Target.Team && g.Deadly(_fall);
        bool caught = _deadly && g.WardCatches(Target, _fall);
        if (_deadly) _moves = !caught;                      // whoever stands at the bottom does not hold anybody up

        // being shoved always breaks the target's set stance (it's caught off balance).
        Target.OnOverwatch = false;
        Target.Hunkered = false;
        Target.FlinchAnim = MathF.Max(Target.FlinchAnim, 0.7f);

        _from = Target.Pos;
        _to = _moves ? Util.TileCenter(_tx, _ty) : Target.Pos;
        Target.DrawFloor = Math.Max(Atlas.Floor(Target.X), _moves ? Atlas.Floor(_tx) : 0);

        Audio.Play("hunker");
        g.Fx.AddShake(3f);
        g.AddHitStop(0.03f);

        if (caught) { g.FallToDeath(Target); return; }        // down to its next mark, and the ward is back: it is still on the edge
        if (_moves)
        {
            // dust kicked along the slide path
            g.Fx.Dust(_from + new Vector2(0, 8f), 4);
            g.Fx.PopText(_from + new Vector2(0, -28), "SHOVED", Pal.Friend, 18f);
        }
        else
        {
            // blocked: a collision burst at the wall/obstacle + knockback kick back at the shover
            var hitPt = Target.Pos + new Vector2(Dx, Dy) * (Cfg.Tile * 0.45f);
            g.Fx.Burst(hitPt, Pal.RGBA(220, 200, 140), 12, 180f, 0.45f, 3.5f, true);
            g.Fx.Impact(hitPt, Pal.RGBA(255, 240, 220), 14f, 0.7f, 0.12f);
            Target.Recoil = new Vector2(-Dx, -Dy) * 5f;     // bounces off the obstacle

            // collision damage to the shoved enemy; if it was rammed INTO another unit, that unit
            // takes a lighter hit too. EnvDamage handles FX + kill/near-death + KillUnit.
            // W9 THE REPAIR: the INITIATOR is never "rammed" by its own forced-movement verb.
            // GRAPPLE pulls TOWARD the grappler, so a Chebyshev-1 foe's destination tile IS the
            // grappler's own tile — the slide is blocked, `rammed` resolved to the GRAPPLER, and the
            // soldier who spent the action and the cooldown took ShoveRammedDamage from its own
            // GRAPPLE. Reproduced live on autoplay seed 3406: the grappler killed ITSELF (VEGA, hp
            // 1 -> 0) with the target never moving. QA's verifier measured the wider rate at 3 of 3
            // Chebyshev-1 grapples across 11 campaigns.
            // That is also 100% of a JUGGERNAUT's grapples — GrappleReachFor pins that fork at reach 1.
            // Excluding the shover makes the adjacent case a clean SLAM: the foe still takes the
            // collision damage and still loses overwatch/hunker, which is a real (if lesser) use of the
            // verb, so JUGGERNAUT keeps a working signature ability. Inert for the shove half (its
            // vector points AWAY, so the shover is never in the destination tile).
            var rammed = g.UnitAt(_tx, _ty);   // null if blocked by terrain/edge rather than a unit
            g.EnvDamage(Target, Math.Max(1, Combat.ShoveCollisionDamage), "SLAM", Pal.RGBA(255, 210, 150));
            if (rammed != null && rammed.Alive && rammed != Target && rammed != Shover)
                g.EnvDamage(rammed, Math.Max(1, Combat.ShoveRammedDamage), "SLAM", Pal.RGBA(255, 210, 150));
        }
    }

    public override bool Update(Game g, float dt)
    {
        _t += dt;
        if (!_moves) return _t >= Dur;       // blocked shove: just a brief beat (damage done in OnStart)
        if (!Target.Alive) return true;      // a collision/ram kill could have removed it
        float k = Util.Clamp(_t / Dur, 0f, 1f);
        Target.Pos = Vector2.Lerp(_from, _to, Util.EaseOutQuad(k));
        if (k >= 1f)
        {
            Target.X = _tx; Target.Y = _ty;
            Target.Pos = _to;
            // a squadmate is let down by hand; anybody else lands, and a fall alone never kills
            if (_deadly) { g.FallToDeath(Target); return true; }
            if (_fall > 0 && Shover.Team != Target.Team && Target.Hp > 1)
                g.EnvDamage(Target, Math.Min(_fall, Target.Hp - 1), "FALL", Pal.RGBA(255, 210, 150));
            if (_fall > 0 && Vision.Shows(Target)) Audio.Play("land", pitchVar: 0.05f, panX: Util.Clamp(_to.X / Cfg.ScreenW, 0f, 1f));
            g.OnUnitEnteredTile(Target);     // bleed/overwatch checks fire on the new tile, like any move
            return true;
        }
        return false;
    }
}

/// A fired shot: recoil, muzzle flash, tracer beam, then resolve damage.
public class ShotAnim : Anim
{
    public Unit A, D;
    public ShotResult Res;
    public bool Reaction;
    // UNDERTOW W2: a BRACE reaction. On a hit this shot STAGGERS the target (zeroes its remaining
    // actions this turn) instead of trying to kill it — set when the reacting soldier was braced.
    public bool Stagger;
    /// VOLLEY: the round a squadmate adds to somebody else's reaction.
    public bool Volley;
    /// A mid-boss that holds at half shoots back (Game.BossHold.cs).
    public bool Retort;
    /// One round of several from the same order: no wind-up, and the next follows at once.
    public bool Quick;

    // A shot reads as a 3-beat: a brief WIND-UP (anticipation — reticle snaps in, muzzle
    // charges) -> FIRE (muzzle/tracer/impact land) -> SETTLE. The wind-up is kept short so
    // play doesn't drag; under AutoPlay it's skipped (Anim Total is unchanged either way).
    const float WindUp = 0.10f;
    // THE BEAT — a REACTION winds up longer. `Reaction` was set by Game.OnUnitEnteredTile and read
    // by no presentation code: a reaction fired on the same 0.10 s wind-up as any shot, with no
    // hit-stop and no cue of its own, so "caught in the open" looked like any other shot. Now the
    // mover gets a snap-freeze, a bigger team-tinted reticle, a flash and a flinch (OnStart), and the
    // round leaves at ~0.30 s instead of 0.14. Windless (AutoPlay) collapses all of it.
    public const float ReactWindUp  = 0.26f;
    public const float ReactHitStop = 0.06f;
    float _windUp = WindUp;
    float Fire => _windUp + 0.04f;       // muzzle/tracer/Apply fire just after the wind-up
    const float Total = 0.52f;           // the windless / plain-shot length (unchanged since 3.11)
    // the beam and the settle are laid out FROM the fire beat, so a longer wind-up shifts them
    // instead of eating them: plain 0.14 -> 0.34 -> 0.52 exactly as before; reaction 0.30 -> 0.50
    // -> 0.68. Windless keeps Total so the harness's frame counts do not move.
    float BeamEndAt => FireAt + (Quick ? 0.14f : 0.20f);
    float TotalAt => _windless ? Total : FireAt + (Quick ? 0.14f : _settle);
    float _settle = 0.38f;
    float _t;
    bool _applied;
    Vector2 _impact;
    bool _windless;        // AutoPlay: collapse the wind-up so the smoke/balance harness stays fast
    bool _dark;            // nobody sees who fires: no muzzle, and the round shows only as it comes in (View3D.Unseen.cs)
    /// Where the round starts to show.
    Vector2 From(Vector2 dir) => _dark ? D.Pos - dir * MathF.Min(5f * Cfg.Tile, Vector2.Distance(A.Pos, D.Pos) * 0.5f) : A.Pos + dir * 16f;

    public ShotAnim(Unit a, Unit d, ShotResult res, bool reaction = false)
    { A = a; D = d; Res = res; Reaction = reaction; }

    // effective fire time — under AutoPlay the wind-up anticipation is dropped so headless
    // runs don't slow (the visual beat is purely for a human watching).
    float FireAt => _windless || Quick ? 0.04f : Fire;
    /// THE BEAT — harness reads (FEELTEST leg e): when the round leaves and when the anim ends,
    /// as this instance will actually play them (OnStart decides windless / reaction).
    public float FireAtSecs => FireAt;
    public float TotalSecs => TotalAt;

    public override void OnStart(Game g)
    {
        var dir = D.Pos - A.Pos;
        if (dir.LengthSquared() > 0.01f) A.Facing = MathF.Atan2(dir.Y, dir.X);
        _impact = D.Pos;
        _windless = g.AutoPlay; _dark = !Vision.Shows(A);
        // P14 — THE REACTION ANNOUNCES ITSELF WHEN IT HAPPENS, NOT WHEN IT IS QUEUED.
        // Game.OnUnitEnteredTile used to pop the "OVERWATCH"/"BRACE" text and play the reaction cue
        // inside its watcher loop, i.e. for EVERY watcher on the tile-entry frame, while the beat
        // those announce plays here — one reaction at a time, 0.68 s apart for a reaction. Two
        // watchers therefore fired two cues on one frame and then two shots over 1.36 s, and a
        // watcher whose queued shot was later purged (the mover died to the first) had already
        // announced a reaction the player never saw. It lives here now: same frame as the freeze,
        // the reticle and the tracer, once per reaction that actually happens, panned to the
        // watcher. Outside the `_windless` block on purpose — AutoPlay collapses the VISUALS, and
        // an audio call is a no-op with no device, so the cue accounting stays the same in both.
        if (Reaction)
        {
            g.Fx.PopText(A.Pos + new Vector2(0, -30), Volley ? "VOLLEY" : Retort ? "SHOOTS BACK" : Stagger ? "BRACE" : "OVERWATCH",
                         Volley ? Pal.VipGold : Retort ? Pal.Foe : Stagger ? Pal.Good : Pal.Accent, 18f);
            Audio.Cue(Audio.GameEvent.OverwatchFires,
                      panX: Util.Clamp(A.Pos.X / (float)Cfg.ScreenW, 0f, 1f));
        }
        _settle = g.FoeSettle(A, D, 0.38f, DrawnFor); g.FoeShotSeen(A); if (Reaction) g.Fx.Show(A, Hands.Watch);       // who it was that watched
        if (!_windless)
        {
            Color ret = A.Team == Team.Player ? Pal.Friend : Pal.Foe;
            if (Reaction)
            {
                // THE BEAT — CAUGHT IN THE OPEN. The reaction is the one shot the player did not
                // order (or did not expect): a short snap-freeze the instant the watcher answers, a
                // bigger reticle closing on the MOVER, a flash of the watcher's colour on the mover
                // and a flinch as it realises — then the longer wind-up plays out.
                _windUp = ReactWindUp;
                g.AddHitStop(ReactHitStop);
                g.Fx.ReticleSnap(D.Pos, ret, 44f, 16f, 0.9f, _windUp + 0.02f);
                g.Fx.Flash(D.Pos, ret, 24f, 0.18f, 0.5f);
                D.FlinchAnim = MathF.Max(D.FlinchAnim, 0.6f);
            }
            else
            {
                // anticipation: a reticle snaps onto the target over the wind-up beat, tinted to
                // the firer's team, so the eye is drawn to the impact point before the round flies.
                g.Fx.ReticleSnap(D.Pos, ret, 26f, 13f, 0.7f, WindUp + 0.02f);
            }
        }
    }

    public override bool Update(Game g, float dt)
    {
        // W9 THE REPAIR: a body does not shoot. Game.PurgeAnimsFor now drops queued shots whose
        // ATTACKER was just felled, but this is the independent second guard — the one that also
        // covers a shooter that dies between this anim becoming active and its FireAt beat, and any
        // future path that queues a shot without going through the purge. Self-cancelling here
        // (rather than inside Apply) also skips the muzzle/tracer, so nothing at all fires.
        if (A == null || !A.Alive || A.Downed) return true;
        _t += dt;
        if (!_applied && _t >= FireAt)
        {
            _applied = true;
            Apply(g);
        }
        return _t >= TotalAt;
    }

    void Apply(Game g)
    {
        var dir = Vector2.Normalize(D.Pos - A.Pos + new Vector2(0.001f, 0f));
        if (A.Team == Team.Enemy) { A.HasFired = true; if (D.Team == Team.Player) View3D.NoteShot(A, D, g.Turn); }
        Color muzzleCol = A.Team == Team.Player ? Pal.Friend : Pal.Foe;
        if (!_dark) g.Fx.Muzzle(A.Pos, dir, Pal.Accent);
        // a transient additive muzzle LIGHT at the barrel — flares the moment of fire so the
        // shot reads as a burst of light (the bloom bright-pass haloes it). Crit kicks brighter.
        Vector2 mouth = A.Pos + dir * 16f;
        if (!_dark) g.Fx.Flash(mouth, Pal.Accent, (Res.Hit && Res.Crit) ? 20f : 15f, 0.10f, 0.5f);
        // Graze shakes less than a solid hit — but MORE than a whiff. P25 "NOBODY HAS LOOKED"
        // measured the outcome ladder for the first time and found this line inverted at its
        // bottom step: a MISS shook the screen 2.5 and a GRAZE — a round that actually connected —
        // shook it 2.0, so the one channel that says "contact" said it loudest when nothing was
        // hit. DESIGN.md §C: juice is proportional to event importance and must REINFORCE
        // information, never contradict it. 3.0 keeps the graze the lightest CONTACT on the ladder
        // (hit 5, crit 9(+1.5), kill +3.5) while clearing the whiff. Gated by SIGHTLINE_JUICETEST
        // leg (a) `missOutPunchesGraze`. Presentation only: Fx.Shake drives a Camera2D offset and
        // is read by nothing in Ai/Combat/the autopilot.
        g.Fx.AddShake(Res.Hit ? (Res.Graze ? 3f : (Res.Crit ? 9f : 5f)) : 2.5f);
        // per-shot pitch variation + stereo pan so repeated fire doesn't sound identical: pan
        // by the firer's screen-x, pitch by a small deterministic jitter (handled in Audio).
        float panX = Util.Clamp(A.Pos.X / (float)Cfg.ScreenW, 0f, 1f);
        Audio.PlayWeapon(A.Weapon.Kind, 0.06f, panX);   // per-weapon firing voice (rifle/shotgun/sniper/lmg/smg)
        Audio.Play(Res.Hit ? (Res.Crit ? "crit" : "hit") : "miss", 0.05f, Util.Clamp(D.Pos.X / (float)Cfg.ScreenW, 0f, 1f));
        // balance telemetry (no-op unless Stats.Enabled): one record per resolved shot, here
        // where the ShotResult is final. dmg counts only when the round connects.
        g.WtShot(this); g.KtShot(this); g.CampNews(); g.TeleShot(A, D); g.FtShot(A, D, Res.Hit, Res.Damage); LineTele.Shot(A, D, Res.Hit, Res.Damage); BossTele.Shot(A, D, Res.Hit, Res.Damage);
        Stats.RecordShot(A.Cls, (int)A.Team, Res.Hit, Res.Crit, Res.Graze, Res.Hit ? Res.Damage : 0);
        A.Recoil = -dir * (A.Weapon.Kind == WeaponKind.Shotgun ? 9f : 6f); // kick back
        A.RecoilAnim = A.Weapon.Kind == WeaponKind.Shotgun ? 1f : 0.8f;    // fire-recoil POSE: body rocks back along -Facing (Renderer); decays in Game.Update

        if (!Res.Hit) g.RxTook(this);
        if (Res.Hit)
        {
            _impact = D.Pos;
            Res.Damage = g.WardHolds(D, Res.Damage); D.Hp -= Res.Damage; g.KtTook(A, D, Res.Damage, this); g.RxTook(this); bool shut = Res.Damage == 0 && g.Warded(D);      // it says WARDED itself
            g.XpTouch(A, D);

            // VENOM boon: a player's hit leaves the (surviving) enemy bleeding (DoT per step).
            if (A.Team == Team.Player && D.Team == Team.Enemy) Upgrades.Fire(Hook.Hit, new UpCtx(g, A, D));
            g.ShowPayoffs(this);

            if (Res.Graze)
            {
                // Graze: wing-clip — lighter flash, less knockback, no cover chip; a tiny
                // hit-stop so it still registers as contact (snappier than a solid hit).
                D.Flash = 0.5f;
                D.Recoil = dir * 2.5f;
                D.FlinchAnim = MathF.Max(D.FlinchAnim, 0.5f);   // a small shudder (Renderer); decays in Game.Update
                g.AddHitStop(0.03f);                            // graze: lightest freeze of the ladder
                g.AddBloom(0.02f);
                Color grazeTint = D.Team == Team.Player ? Pal.Friend : Pal.Foe;
                g.Fx.Burst(D.Pos, grazeTint, 5, 110f, 0.35f, 2.5f, true);
                // small impact frame + a thin directional spray + a short faint smear
                g.Fx.Impact(_impact, Pal.RGBA(220, 226, 236), 9f, 0.55f, 0.10f);
                g.Fx.Flash(_impact, Pal.RGBA(210, 220, 235), 9f, 0.09f, 0.32f);   // a faint impact spark light
                g.Fx.DirSparks(_impact, dir, grazeTint, 5, 150f, 0.55f, 2.2f);
                g.Fx.ImpactStreak(_impact, dir, Pal.RGBA(210, 218, 230), 16f, 2.2f, 0.5f, 0.08f);
                if (!shut) g.Fx.PopText(D.Pos + new Vector2(0, -26), "GRAZE", Pal.RGBA(190, 200, 215), 20f, outcome: true);
            }
            else
            {
                bool willKill = D.Hp <= 0;                        // this blow drops the target (HP already applied above)
                g.TryChipCover(A, D);                              // heavy weapons chew the target's cover (3.6)
                D.Flash = 1f;
                D.Recoil = dir * (Res.Crit ? 8f : 5f);           // knockback
                D.FlinchAnim = Res.Crit ? 1f : 0.85f;            // hit-flinch POSE: harder on a crit (Renderer); decays in Game.Update
                // Graded hit-stop ladder: a normal hit is SNAPPY (0.05s), a crit lands
                // heavier (0.10s). A kill's freeze is owned by KillUnit (>=0.10s, kill-cam
                // 0.40s) and AddHitStop is a Max, so it always dominates -> a kill reads as
                // the weightiest beat without us double-counting here.
                g.AddHitStop(Res.Crit ? 0.10f : 0.05f);
                // bloom: crit spikes hotter than a hit; a KILL spikes hardest of the per-shot
                // tier (still under the kill-cam) so the flash punches even off the kill-cam.
                g.AddBloom(willKill ? 0.13f : (Res.Crit ? 0.09f : 0.045f));
                Color blood = D.Team == Team.Player ? Pal.Friend : Pal.Foe;
                g.Fx.Burst(D.Pos, blood, Res.Crit ? 22 : 13, Res.Crit ? 320f : 200f, 0.5f, 3.5f, true);
                g.Fx.Burst(D.Pos, Pal.RGBA(230, 230, 235), 6, 120f, 0.4f, 2.5f);

                // Impact frame + directional sparks + smear, scaled by outcome: a crit throws
                // a big hot burst + a dense, faster, tighter spray + a long bright smear; a
                // normal hit a medium one. A KILL gets an extra escalation below.
                if (Res.Crit)
                {
                    g.Fx.Impact(_impact, Pal.Accent, 26f, 0.95f, 0.16f);
                    g.Fx.Flash(_impact, Pal.Accent, 30f, 0.14f, 0.6f);   // bright crit impact light
                    g.Fx.DirSparks(_impact, dir, Pal.Accent, 16, 360f, 0.5f, 3.4f);
                    g.Fx.DirSparks(_impact, dir, Pal.RGBA(255, 250, 240), 6, 280f, 0.35f, 2.6f);
                    g.Fx.ImpactStreak(_impact, dir, Pal.Accent, 40f, 4.2f, 0.9f, 0.12f);
                    g.Fx.AddShake(1.5f);                          // a sharper extra kick on a crit
                }
                else
                {
                    g.Fx.Impact(_impact, Pal.RGBA(255, 240, 235), 16f, 0.85f, 0.12f);
                    g.Fx.Flash(_impact, Pal.RGBA(255, 238, 226), 17f, 0.11f, 0.45f);   // hit impact light
                    g.Fx.DirSparks(_impact, dir, blood, 9, 230f, 0.65f, 3f);
                    g.Fx.ImpactStreak(_impact, dir, Pal.RGBA(255, 236, 230), 26f, 3f, 0.75f, 0.10f);
                }

                // KILL escalation: a kill should feel DECISIVELY bigger than a wound. Layer a
                // brighter/larger burst + a sharper shake + a stronger bloom spike on top of
                // whatever KillUnit does (which fires right after, when D.Hp<=0 below). Reserved
                // for the killing blow only, so ordinary hits stay subtle.
                if (willKill)
                {
                    Color killCol = D.Team == Team.Player ? Pal.Friend : Pal.Foe;
                    g.Fx.Impact(_impact, killCol, Res.Crit ? 34f : 28f, 1f, 0.18f);
                    g.Fx.Flash(_impact, killCol, Res.Crit ? 40f : 34f, 0.18f, 0.62f);   // decisive kill light burst
                    g.Fx.DirSparks(_impact, dir, Pal.RGBA(255, 250, 240), 10, 360f, 0.45f, 3f);
                    g.Fx.ImpactStreak(_impact, dir, killCol, 48f, 5f, 0.95f, 0.13f);
                    g.AddBloom(0.10f);                            // stacks with the hit bloom above
                    g.Fx.AddShake(3.5f);                          // a decisive thump distinct from a wound
                }

                string txt = Res.Crit ? $"CRIT {Res.Damage}" : Res.Damage.ToString();
                // crits + the killing blow get a bigger, brighter number on the impact frame.
                float numSize = willKill ? (Res.Crit ? 36f : 32f) : (Res.Crit ? 32f : 26f);
                Color numCol = Res.Crit ? D.Team == Team.Player ? Pal.Foe : Pal.Accent : (willKill ? Pal.RGBA(255, 252, 245) : Pal.RGBA(255, 235, 235));
                if (!shut) g.Fx.PopText(D.Pos + new Vector2(0, -26), txt, numCol, numSize, outcome: true);
            }

            if (D.Hp <= 0)
            {
                D.Hp = 0;
                bool wasLastFoe = D.Team == Team.Enemy && g.AliveEnemies().Count <= 1;   // this blow clears the field (D still counts as alive here)
                g.KillUnit(D);
                if (A.Team == Team.Player && D.Team == Team.Enemy && !D.Alive)
                {
                    g.CreditKill(A);
                    Audio.PlayStinger(wasLastFoe ? "lastkill" : "kill");   // takedown / field-clear flourish
                }
            }
            else g.MarkPlayerHurt(D);   // a survivor at death's door earns a feat if it lives

            g.PackBite(A, D);
            // UNDERTOW W2 — BRACE stagger: a disrupting reaction that connects INTERRUPTS a surviving
            // target — it loses its remaining actions this turn (its post-move shot/grenade is denied,
            // since ActAfterMove gates every action on ActionsLeft>0). The felt comeback lever: trade a
            // kill for tempo. A dead target needs no stagger.
            if (Stagger && D.Alive && !D.Downed)   // FUL-7: a body already down has nothing left to deny
            {
                D.ActionsLeft = 0;
                D.OnOverwatch = false;                       // a rattled unit drops any held reaction too
                // FUL-8 honesty: color the pop by VICTIM team — green was correct for the player's
                // comeback beat, but with the PIKEMAN an enemy brace staggers YOUR soldier; a green
                // pop on your own denied turn is a lie. Foe-red when the victim is yours.
                Color stagCol = D.Team == Team.Player ? Pal.Foe : Pal.Good;
                g.Fx.PopText(D.Pos + new Vector2(0, -30), "STAGGERED", stagCol, 20f);
                g.Fx.Flash(D.Pos, stagCol, 22f, 0.14f, 0.5f);
                g.Fx.AddShake(2.5f);
            }
        }
        else
        {
            // near miss: kick the beam endpoint aside
            // W1: the miss-scatter is PRESENTATION (where the tracer's endpoint lands), so it
            // draws from Util.FxRng, not the gameplay stream. It was event-driven rather than
            // frame-driven, so unlike the shake jitter it never made gameplay frame-dependent —
            // but it is the same class of defect one clutter toggle away from doing so.
            var perp = new Vector2(-dir.Y, dir.X) * Util.FxRandRange(-22f, 22f);
            if (MathF.Abs(perp.X) + MathF.Abs(perp.Y) < 12f) perp = new Vector2(-dir.Y, dir.X) * (perp.X * -dir.Y + perp.Y * dir.X < 0f ? -12f : 12f);
            // it goes PAST whoever it was meant for, who leans out of its way, and is spent a tile or two behind them, or strikes the wall there
            var (past, struck) = MissEnd(g, D, perp, dir); _impact = past;
            D.Recoil = Vector2.Normalize(perp) * -6f;
            g.Fx.AtPlace(() =>
            {
                if (struck) { g.Fx.Burst(_impact, Pal.RGBA(190, 200, 215), 7, 130f, 0.35f, 2f, true); g.Fx.Flash(_impact, Pal.RGBA(200, 210, 225), 10f, 0.10f, 0.4f); }
                g.Fx.DirSparks(_impact, struck ? -dir : dir, Pal.RGBA(170, 180, 195), 4, 150f, 0.9f, 2f);
            });
            g.Fx.PopText(D.Pos + new Vector2(0, -26), "MISS", Pal.Mix(Pal.TxtDim, Pal.Txt, 0.6f), 24f, outcome: true);
        }

        if (Res.Crit || D.Downed || !D.Alive) _settle = 0.38f;       // that is worth a look
        g.ShotAt(A, D);
        g.Volley(this);

        // tracer WAKE: drop a few dim, fading glow dots along the beam so the round leaves a brief
        // vapour trail rather than a clean instant beam (deterministic; skipped under AutoPlay).
        if (!_windless)
        {
            Vector2 start = From(dir);
            Color wakeCol = Res.Hit ? (Res.Graze ? Pal.RGBA(150, 160, 180) : Pal.Accent) : Pal.RGBA(160, 170, 188);
            g.Fx.TracerWake(start, _impact, Raylib.Fade(wakeCol, 0.6f), 3, 2.3f, 0.13f);
        }

        // combat-log ledger (always-on readability): one terse line per shot with the rolled odds
        // and outcome, so a player can audit a bad miss instead of feeling cheated.
        bool killed = Res.Hit && D.Hp <= 0;
        // FUL-7 ledger honesty: a lethal blow that DOWNED a soldier (Alive, bleeding out) logs
        // "DOWN", not "KILL" — the combat log must never claim a death that hasn't happened.
        string oc = killed ? (D.Alive && D.Downed ? "DOWN" : "KILL") : Res.Hit && Res.Damage == 0 && g.Warded(D) ? "WARDED" : Res.Crit ? "CRIT" : Res.Graze ? "GRAZE" : Res.Hit ? "HIT" : "MISS";
        string ln = $"{(Vision.Shows(A) ? A.Name : "UNSEEN " + View3D.GunHeard(A))} > {D.Name}  {oc}" + (Res.Hit && oc != "WARDED" ? $" {Res.Damage}" : "") + $"  ({(Res.Rolled > 0 ? Res.Rolled : Res.Odds.HitChance)}%{(Res.Hit && A.Team == Team.Enemy && Game.OpenTo(D, Res.Odds) is { } open ? ", " + open : "")})";
        Stats.Log(g.Turn, (int)A.Team, ln, oc);
    }

    /// Where a round that missed ends. Ground nobody has scanned does not stop it: that would tell of a wall there.
    static (Vector2 at, bool struck) MissEnd(Game g, Unit d, Vector2 perp, Vector2 dir)
    {
        float far = Cfg.Tile * (1.5f + 0.9f * ((d.X * 7 + d.Y * 13 + g.Turn * 5) % 10) / 10f); var at = d.Pos + perp;
        for (float s = Cfg.Tile * 0.25f; s <= far; s += Cfg.Tile * 0.25f)
        {
            var p = d.Pos + perp + dir * s; int x = d.X + (int)MathF.Floor((p.X - Cfg.OriginX) / Cfg.Tile) - d.WX, y = (int)MathF.Floor((p.Y - Cfg.OriginY) / Cfg.Tile);
            if (!g.Grid.InBounds(x, y) || Atlas.Floor(x) != Atlas.Floor(d.X)) return (at, false);
            if (Vision.At(x, y) != Vision.Unseen && (x, y) != (d.X, d.Y) && !g.Grid.HasLineOfSight(d.X, d.Y, x, y)) return (at, true);
            at = p;
        }
        return (at, false);
    }

    /// A fixed number in 0..1 for the i-th round of this shot: the dice are not asked.
    float Spread(int i) { uint h = (uint)(A.X * 73856093 ^ A.Y * 19349663 ^ D.X * 83492791 ^ D.Y * 2654435 ^ (Res.Damage + 3) * 7919 ^ i * 40503); h ^= h >> 13; h *= 2654435761u; h ^= h >> 15; return (h % 1000u) / 1000f; }

    const float BurstGap = 0.042f, BurstFly = 0.05f;
    int Rounds => Quick ? 0 : A.Weapon?.Kind switch { WeaponKind.Lmg => 4, WeaponKind.Smg => 2, _ => 0 };
    /// How long after the blow there is something to draw: a burst and the hairline of a long shot outlast the flash. Always inside the settle.
    float DrawnFor => MathF.Max(BeamEndAt - FireAt, A.Weapon?.Kind == WeaponKind.Sniper && !Quick ? 0.34f : Rounds * BurstGap + 2f * BurstFly);

    /// Every gun has its own line: a rifle one bolt, a shotgun a fan that is gone at once, a long gun a needle that hangs in the air, and the quick ones
    /// a first round that hits and the rest of the burst after it. The blow is on the first frame with all of them.
    void DrawRounds(Vector2 start, Vector2 end, Color beam, float wide, float k)
    {
        float since = _t - FireAt; var along = end - start; var across = along.LengthSquared() > 1f ? Vector2.Normalize(new Vector2(-along.Y, along.X)) : Vector2.UnitY;
        var white = Pal.RGBA(255, 255, 255); var kind = Quick ? WeaponKind.Rifle : A.Weapon?.Kind ?? WeaponKind.Rifle;
        // what flies past thins out behind whoever it missed
        void Bolt(Vector2 a, Vector2 b, float w, Color c, float al)
        {
            if (al <= 0f) return;
            if (Res.Hit) { Raylib.DrawLineEx(a, b, w, Raylib.Fade(c, al)); return; }
            float body = Util.Clamp(1f - Vector2.Distance(_impact, D.Pos) / MathF.Max(1f, Vector2.Distance(a, b)), 0.1f, 1f); var at = Vector2.Lerp(a, b, body); Raylib.DrawLineEx(a, at, w, Raylib.Fade(c, al));
            for (int i = 0; i < 4; i++) Raylib.DrawLineEx(Vector2.Lerp(at, b, i / 4f), Vector2.Lerp(at, b, (i + 1) / 4f), w * (1f - 0.18f * i), Raylib.Fade(c, al * (0.8f - 0.19f * i)));
        }
        switch (kind)
        {
            case WeaponKind.Shotgun:
            {
                float q = Util.Clamp(1f - since / 0.15f, 0f, 1f);
                for (int i = 0; i < 7; i++)
                {
                    var to = end + across * ((i - 3f) / 3f + (Spread(i) - 0.5f) * 0.3f) * Cfg.Tile * 0.42f + Vector2.Normalize(along) * (Spread(i + 20) - 0.6f) * Cfg.Tile * 0.5f;
                    Bolt(start, to, (4f * q + 0.8f) * wide, beam, q * 0.35f); Bolt(start, to, (1.9f * q + 0.7f) * wide, Pal.Mix(beam, white, 0.45f), q);
                }
                break;
            }
            case WeaponKind.Sniper:
            {
                float hang = Util.Clamp(1f - since / 0.34f, 0f, 1f); wide = MathF.Max(wide, View3D.BoardPx * (1.1f + 1.1f * hang));      // on a big board one unit is less than a pixel
                Bolt(start, end, (10f * k * k + 1f) * wide, beam, k * k * 0.40f); Bolt(start, end, (2.6f * k + 2.6f * hang) * wide, beam, MathF.Max(k, hang * 0.8f)); Bolt(start, end, (1.2f * k + 1.3f) * wide, white, MathF.Max(k, MathF.Min(1f, hang * 1.3f)));
                break;
            }
            case WeaponKind.Lmg: case WeaponKind.Smg:
            {
                float w = kind == WeaponKind.Lmg ? 1f : 0.7f, q = Util.Clamp(1f - since / 0.11f, 0f, 1f);
                Bolt(start, end, (7f * q + 1f) * wide * w, beam, q * 0.34f); Bolt(start, end, (4f * q + 0.8f) * wide * w, beam, q); Bolt(start, end, (2.2f * q + 0.8f) * wide * w, white, q);
                for (int i = 1; i <= Rounds; i++)
                {
                    float s = since - i * BurstGap; if (s < 0f || s > 2f * BurstFly) continue;
                    var to = end + across * (Spread(i) - 0.5f) * Cfg.Tile * (kind == WeaponKind.Lmg ? 0.5f : 0.35f);
                    Vector2 head = Vector2.Lerp(start, to, MathF.Min(1f, s / BurstFly)), tail = Vector2.Lerp(start, to, MathF.Max(0f, s / BurstFly - 0.55f) / 1.45f);
                    Raylib.DrawLineEx(tail, head, 7f * w, Raylib.Fade(beam, 0.40f)); Raylib.DrawLineEx(tail, head, 3f * w, Raylib.Fade(Pal.Mix(beam, white, 0.6f), 0.95f));
                }
                break;
            }
            default:
                // HORIZON W5: a wide glow, a saturated core, and a white centre at full alpha, so the whole line lights the bloom
                Bolt(start, end, (7f * k + 1.2f) * wide, beam, k * 0.34f); Bolt(start, end, (4f * k + 0.8f) * wide, beam, k); Bolt(start, end, (2.2f * k + 0.9f) * wide, white, k <= 0f ? 0f : 0.55f + k * 0.45f);
                break;
        }
    }

    public override void Draw(Game g)
    {
        float fireAt = FireAt;
        // WIND-UP (anticipation): before the round flies, a small charge-glow swells at the
        // barrel so the muzzle "loads" — reads as tension before release. Skipped when windless.
        if (!_windless && !_dark && _t < fireAt && fireAt > 0.05f)
        {
            float w = Util.Clamp(_t / fireAt, 0f, 1f);           // 0 -> 1 across the wind-up
            var dir0 = Vector2.Normalize(D.Pos - A.Pos + new Vector2(0.001f, 0f));
            Vector2 mouth = A.Pos + dir0 * 16f + View3D.Lift(A.Pos);
            float gr = 1.5f + 4.5f * w * w;                      // accelerates as fire nears
            Raylib.DrawCircleV(mouth, gr, Raylib.Fade(Pal.Accent, 0.10f + 0.35f * w));
            Raylib.DrawCircleV(mouth, gr * 0.45f, Raylib.Fade(Pal.RGBA(255, 250, 235), 0.20f + 0.5f * w));
        }
        // recoil nudge handled via facing; draw tracer beam during/after fire
        float beamEnd = BeamEndAt;
        if (_t >= fireAt && _t <= (_dark ? beamEnd : fireAt + DrawnFor))
        {
            float k = MathF.Max(0f, 1f - (_t - fireAt) / (beamEnd - fireAt));
            var dir = Vector2.Normalize(D.Pos - A.Pos + new Vector2(0.001f, 0f));
            Vector2 start = _dark ? From(dir) + View3D.Lift(D.Pos) : A.Pos + dir * 16f + View3D.Lift(A.Pos), end = _impact + View3D.Lift(Res.Hit ? _impact : D.Pos);
            // graze fires a dimmer beam than a solid hit (reinforces the lighter "GRAZE" read);
            // a crit's tracer runs a touch hotter/thicker.
            Color beam = Res.Hit ? (Res.Graze ? Pal.RGBA(165, 175, 195) : Pal.Accent) : Pal.RGBA(170, 180, 195);
            float wide = (Res.Hit && Res.Crit) ? 1.35f : 1f;
            if (_dark)
            {
                for (int i = 0; i < 10; i++)
                {
                    Vector2 a = Vector2.Lerp(start, end, i / 10f), b = Vector2.Lerp(start, end, (i + 1) / 10f); float f = (i + 0.5f) / 10f; f *= f;
                    Raylib.DrawLineEx(a, b, (7f * k + 1.2f) * wide * f, Raylib.Fade(beam, k * 0.34f * f));
                    Raylib.DrawLineEx(a, b, (4f * k + 0.8f) * wide * f, Raylib.Fade(beam, k * f));
                    Raylib.DrawLineEx(a, b, (2.2f * k + 0.9f) * wide * f, Raylib.Fade(Pal.RGBA(255, 255, 255), (0.55f + k * 0.45f) * f));
                }
                return;
            }
            // HORIZON W5 — a FATTER, BRIGHTER core so the tracer reliably crosses the bloom
            // bright-pass knee (a volley visibly lights the screen on hardware). Three-layer:
            // a wide outer glow (fades along the beam) -> a bright saturated core -> a hot,
            // now-thicker white centre held at full alpha for the length of the beam so the
            // luma stays above the (lowered) knee end-to-end, not just at the muzzle.
            DrawRounds(start, end, beam, wide, k); if (k <= 0f) return;
            wide *= Quick ? 1f : A.Weapon?.Kind switch { WeaponKind.Shotgun => 1.45f, WeaponKind.Sniper => 1.2f, WeaponKind.Smg => 0.75f, _ => 1f };
            // muzzle snap: a quick bright flash-disc at the barrel, biggest at the instant of fire.
            // W5: a bigger, hotter crack (the bloom haloes it) so the shot lands with weight.
            float snap = k * k * Display.Calm(0.4f);       // front-loaded so it cracks then vanishes
            Raylib.DrawCircleV(start, (12f * snap + 2.5f) * wide, Raylib.Fade(Pal.Accent, snap * 0.9f));
            Raylib.DrawCircleV(start, (6f * snap + 1.2f) * wide, Raylib.Fade(Pal.RGBA(255, 250, 235), snap));
        }
    }
}

/// A soldier shoots an explosive barrel: a tracer flies to the barrel tile, then it detonates
/// (Game.DetonateBarrel does the blast/chain/fire). A lightweight cousin of ShotAnim that targets
/// a TILE, not a unit, so the barrel-shot reuses the same muzzle/tracer/audio beat.
public class BarrelShotAnim : Anim
{
    public Unit A;
    public int Tx, Ty;
    Vector2 _to;
    const float Fire = 0.05f, BeamEnd = 0.30f, Total = 0.42f;
    float _t; bool _fired; bool _windless;

    public BarrelShotAnim(Unit a, int tx, int ty) { A = a; Tx = tx; Ty = ty; _to = Util.TileCenter(tx, ty); }

    public override void OnStart(Game g)
    {
        var dir = _to - A.Pos;
        if (dir.LengthSquared() > 0.01f) A.Facing = MathF.Atan2(dir.Y, dir.X);
        _windless = g.AutoPlay;
    }

    public override bool Update(Game g, float dt)
    {
        _t += dt;
        if (!_fired && _t >= (_windless ? 0.01f : Fire))
        {
            _fired = true;
            var dir = Vector2.Normalize(_to - A.Pos + new Vector2(0.001f, 0f));
            g.Fx.Muzzle(A.Pos, dir, Pal.Accent);
            Audio.PlayWeapon(A.Weapon.Kind);
            g.SetBarrelCredit(A);          // attribute the chain's kills to the shooter
            g.DetonateBarrel(Tx, Ty);      // boom (+ chain + fire) happens on impact
        }
        return _t >= (_windless ? 0.02f : Total);
    }

    public override void Draw(Game g)
    {
        if (_windless) return;
        if (_t >= Fire && _t <= BeamEnd)
        {
            float k = 1f - (_t - Fire) / (BeamEnd - Fire);
            var dir = Vector2.Normalize(_to - A.Pos + new Vector2(0.001f, 0f));
            Vector2 start = A.Pos + dir * 16f + View3D.Lift(A.Pos), end = _to + View3D.Lift(_to);
            Raylib.DrawLineEx(start, end, 5.5f * k + 0.8f, Raylib.Fade(Pal.Accent, k * 0.30f));
            Raylib.DrawLineEx(start, end, 3.2f * k + 0.6f, Raylib.Fade(Pal.Accent, k));
            float snap = k * k * Display.Calm(0.4f);
            Raylib.DrawCircleV(start, 9f * snap + 2f, Raylib.Fade(Pal.Accent, snap * 0.85f));
        }
    }
}

/// A thrown grenade: arcs to a tile, then explodes — AoE damage that ignores
/// cover, hits both teams, and clears low cover. Blast = Chebyshev radius 1.
public class GrenadeAnim : Anim
{
    public Unit Thrower;
    public int Tx, Ty;
    public const int Radius = 1;
    public static readonly Color BlastInk = Pal.RGBA(255, 186, 96);
    const float Flight = 0.5f;
    const float Total = 0.78f;
    float _t;
    bool _boom;
    Vector2 _from, _to;

    public GrenadeAnim(Unit thrower, int tx, int ty) { Thrower = thrower; Tx = tx; Ty = ty; }

    public override void OnStart(Game g)
    {
        _from = Thrower.Pos;
        _to = Util.TileCenter(Tx, Ty);
        var d = _to - _from;
        if (d.LengthSquared() > 0.01f) Thrower.Facing = MathF.Atan2(d.Y, d.X);
        g.Fx.Show(Thrower, Hands.Throw); if (!Vision.Shows(Thrower)) _from = _to;
    }

    /// The arm goes back for a tenth of a second, and then it flies; how long it is until it bursts has not changed. Below 0: still in the hand.
    public static float Flown(Game g, float t, float flight) => g.AutoPlay ? t / flight : (t - Arm) / (flight - Arm);
    const float Arm = 0.1f;

    public override bool Update(Game g, float dt)
    {
        _t += dt;
        if (!_boom && _t >= Flight) { _boom = true; Explode(g); }
        return _t >= Total;
    }

    void Explode(Game g)
    {
        float pan = Util.Clamp(_to.X / (float)Cfg.ScreenW, 0f, 1f);
        Audio.Play(Audio.CueFor(Audio.GameEvent.Explosion), 0f, pan);   // THE BEAT: a real explosion cue (was "crit"+"death" stacked)
        // a brief additive flash of LIGHT at the detonation core (the bloom haloes it)
        g.Fx.PlaceFx++;   // the blast is at a PLACE: it shows whoever is standing in it
        g.Fx.Blast(_to, BlastInk, Radius + 0.5f);
        g.Fx.AddShake(12f);
        g.AddHitStop(0.07f);
        g.AddZoomPunch(0.06f);
        // P25: the frag was the ONE blast in the game with no bloom spike. A cooked barrel adds
        // 0.5 and a BOMBARD strike 0.4 (Game.DetonateBarrel / DetonateSiege), and all three play
        // the SAME cue - Audio.GameEvent.Explosion - so they promise the player one event and then
        // answered on different channels: the grenade's flash had nothing to halo it. 0.35 keeps
        // the frag the smallest of the three, which is what its damage and radius already say.
        // Gated by SIGHTLINE_JUICETEST leg (c) `blastNoBloom`. Presentation only (post-FX).
        g.AddBloom(0.35f);
        g.Fx.Burst(_to, BlastInk, 26, 360f, 0.6f, 3f, true);
        g.Fx.Burst(_to, Pal.RGBA(120, 90, 60), 14, 200f, 0.8f, 5f);

        // dirt/debris flung outward (a chunkier, slower-fading complement to the spark burst)
        g.Fx.DirSparks(_to, new Vector2(1f, -0.3f), Pal.RGBA(150, 120, 84), 14, 240f, MathF.PI, 3.5f);
        g.Fx.PlaceFx--;

        var dark = Thrower.Team == Team.Player && Game.FogKillSays ? g.Enemies.FindAll(e => e.Alive && !Vision.Shows(e)) : null;
        // chew up cover in the blast: a frag cracks high->low and clears low cover (3.6)
        for (int x = Tx - Radius; x <= Tx + Radius; x++)
            for (int y = Ty - Radius; y <= Ty + Radius; y++)
            {
                if (!g.Grid.InBounds(x, y) || !g.Grid.Near(Tx, Ty, x, y, Radius)) continue;
                var ch = g.Grid.DamageCover(x, y, Grid.HighCoverHp);   // 2 dmg: high->low, low->gone
                if (ch != Grid.CoverHit.None)
                {
                    g.CoverHitFx(x, y, ch); if (Game.DemoSteps && Thrower.Team == Team.Player && Grid.Broken(ch)) g.DemoProgress++;
                    // shattered cover throws extra debris from its tile
                    g.Fx.Burst(Util.TileCenter(x, y), Pal.RGBA(140, 116, 86), 10, 180f, 0.7f, 4f);
                }
            }

        // damage every unit in radius (friendly fire included)
        var hit = new System.Collections.Generic.List<Unit>();
        hit.AddRange(g.Players);
        hit.AddRange(g.Enemies);
        string By() => Vision.Shows(Thrower) ? $"{Thrower.Name}'s FRAG" : "A FRAG";      // out of the dark: it does not say whose
        var wokePods = new System.Collections.Generic.HashSet<int>();
        foreach (var u in hit)
        {
            if (!u.Alive || u.CarriedBy != null) continue;
            if (u == g.Vip && g.CaptiveLocked) continue;   // the caged captive is invulnerable
            if (!g.Grid.Near(u.X, u.Y, Tx, Ty, Radius)) continue;
            if (u.Team == Team.Enemy && !u.Active) wokePods.Add(u.PodId);
            if (g.WardStops(u)) continue;
            int dmg = Util.RandInt(3, 5), raw = dmg;
            dmg = Math.Max(Bosses.Least(Thrower, dmg), Combat.HardenedReduce(u, dmg, crit: false));   // tank: -1 (a blast can't "crit")
            // fragile-unit floor (mirrors Combat.Resolve): a FULL-HP player/VIP can't be deleted
            // from full by a single blast -- it's left at 1 HP. Softens the worst grenade feel-bad
            // (losing a soldier/VIP from full to one frag); enemies are not protected.
            if (u.Team == Team.Player && u.MaxHp >= 2 && u.Hp >= u.MaxHp) dmg = Math.Min(dmg, u.MaxHp - 1);
            BossTele.Blast(Thrower, u, dmg); ArmorTele.Hit("blast", Thrower, u, raw, dmg);
            dmg = g.WardHolds(u, dmg); u.Hp -= dmg; g.KtTook(Thrower, u, dmg);
            g.XpTouch(Thrower, u);
            u.Flash = 1f;
            u.FlinchAnim = 1f;       // the blast rocks them (Renderer hit-flinch); decays in Game.Update
            var kick = u.Pos - _to;
            if (kick.LengthSquared() > 0.01f) u.Recoil = Vector2.Normalize(kick) * 7f;
            Color c = u.Team == Team.Player ? Pal.Friend : Pal.Foe;
            g.Fx.Burst(u.Pos, c, 12, 200f, 0.5f, 3.5f, true);
            g.Fx.PopText(u.Pos + new Vector2(0, -26), dmg.ToString(), Pal.RGBA(255, 220, 180), 26f, outcome: true);
            if (u.Hp <= 0)
            {
                u.Hp = 0;
                bool wasLastFoe = u.Team == Team.Enemy && g.AliveEnemies().Count <= 1;
                bool shown = Vision.Shows(u);
                g.KillUnit(u); g.LogHurt(u, shown, By(), dmg);
                if (Thrower.Team == Team.Player && u.Team == Team.Enemy && !u.Alive)
                {
                    g.CreditKill(Thrower);
                    Audio.PlayStinger(wasLastFoe ? "lastkill" : "kill");
                }
            }
            else { g.LogHurt(u, Vision.Shows(u), By(), dmg); g.MarkPlayerHurt(u); u.AddStatus(StatusKind.Burning, 2); }   // blast leaves them on fire
        }
        foreach (int pod in wokePods) g.ActivatePod(pod);   // the blast wakes survivors

        // chain-detonate any explosive barrel caught in the frag (a grenade near a barrel cooks it
        // off). Credit the chain's kills to the thrower; collect first so we don't mutate mid-scan.
        var barrels = new System.Collections.Generic.List<(int x, int y)>();
        for (int x = Tx - Radius; x <= Tx + Radius; x++)
            for (int y = Ty - Radius; y <= Ty + Radius; y++)
                if (g.Grid.IsBarrel(x, y)) barrels.Add((x, y));
        if (barrels.Count > 0)
        {
            g.SetBarrelCredit(Thrower);
            foreach (var (x, y) in barrels) g.DetonateBarrel(x, y);
        }
        if (dark != null) g.DiedInTheDark(Thrower, dark.FindAll(e => !e.Alive), Tx, Ty);
    }

    public override void Draw(Game g)
    {
        if (_t < Flight)
        {
            float k = Flown(g, _t, Flight); if (k < 0f) return;
            Vector2 p = ArcAt(k); float px = MathF.Max(1f, View3D.BoardPx * 1.7f);
            // fading arc TRAIL: sample a few earlier points along the parabola so the thrown
            // ordnance reads as motion (deterministic — pure function of _t). Drawn behind the head.
            var ink = Thrower.Team == Team.Enemy ? Pal.Foe : Pal.Accent;       // theirs is red: get out of it
            ComesDown(_to, k, Radius, ink);
            DrawArcTrail(k, ink);
            Raylib.DrawCircleV(p, 6.5f * px, Raylib.Fade(Pal.Bg, 0.7f));
            Raylib.DrawCircleV(p, 5f * px, ink);
            Raylib.DrawCircleV(p, 2.5f * px, Pal.RGBA(255, 240, 200));
        }
    }

    /// Where it will come down, while it flies: a ring of its true reach closes on the place. Half a second in which to see it coming.
    public static void ComesDown(Vector2 to, float k, int radius, Color ink)
    {
        float r = (radius + 0.5f) * Cfg.Tile, near = Util.EaseOutQuad(k); var at = to + View3D.Lift(to);
        Raylib.DrawRing(at, 0f, r, 0f, 360f, 48, Raylib.Fade(ink, 0.05f + 0.09f * near));
        Raylib.DrawRing(at, r - 1.5f, r + 1f, 0f, 360f, 48, Raylib.Fade(ink, 0.30f + 0.5f * near));
        float q = r * (1f - 0.92f * k); Raylib.DrawRing(at, MathF.Max(0f, q - 1.5f), q + 1f, 0f, 360f, 40, Raylib.Fade(ink, 0.25f + 0.65f * near));
    }

    // position on the parabolic arc at normalised flight progress k in [0,1].
    Vector2 ArcAt(float k)
    {
        Vector2 p = Vector2.Lerp(_from + View3D.Lift(_from), _to + View3D.Lift(_to), k);
        return p + View3D.Rise(_from == _to ? (1f - k * k) * 110f : MathF.Sin(k * MathF.PI) * 70f);      // up, and not north along the floor
    }

    // a short dimming poly-line of the last ~6 arc samples behind the grenade head.
    void DrawArcTrail(float k, Color col)
    {
        const int N = 6;
        Vector2 prev = ArcAt(k);
        for (int i = 1; i <= N; i++)
        {
            float kk = k - i * 0.03f;
            if (kk < 0f) break;
            Vector2 cur = ArcAt(kk);
            float a = 0.7f * (1f - i / (float)(N + 1));
            Raylib.DrawLineEx(prev, cur, MathF.Max(1f, View3D.BoardPx * 1.7f) * 6f * (1f - i / (float)(N + 2)),
                              Raylib.Fade(col, a));
            prev = cur;
        }
    }
}

/// Base for lobbed utility throwables (smoke / flash): parabolic arc, then a
/// one-shot Effect on landing. Mirrors the grenade arc, tinted per item.
public abstract class LobAnim : Anim
{
    protected readonly Unit Thrower;
    protected readonly int Tx, Ty;
    protected Color Tint = Pal.Accent;
    const float Flight = 0.5f;
    const float Total = 0.72f;
    float _t;
    bool _boom;
    Vector2 _from, _to;

    protected LobAnim(Unit thrower, int tx, int ty) { Thrower = thrower; Tx = tx; Ty = ty; }
    protected virtual int BlastRadius => 1;

    public override void OnStart(Game g)
    {
        _from = Thrower.Pos;
        _to = Util.TileCenter(Tx, Ty);
        var d = _to - _from;
        if (d.LengthSquared() > 0.01f) Thrower.Facing = MathF.Atan2(d.Y, d.X);
        g.Fx.Show(Thrower, Hands.Throw); if (!Vision.Shows(Thrower)) { _from = _to; _unseen = Game.Brisk && Game.Swift && !g.AutoPlay && Vision.At(Tx, Ty) != Vision.Visible; }
    }
    bool _unseen;       // out of the dark into the dark: not drawn, and its time would tell of it
    public override bool Timeless => _unseen;

    public override bool Update(Game g, float dt)
    {
        _t += _unseen ? Total : dt;
        if (!_boom && _t >= Flight) { _boom = true; Effect(g); }
        return _t >= Total;
    }

    protected abstract void Effect(Game g);

    public override void Draw(Game g)
    {
        if (_t < Flight)
        {
            float k = GrenadeAnim.Flown(g, _t, Flight); if (k < 0f || _unseen) return;
            Vector2 p = ArcAt(k); float px = MathF.Max(1f, View3D.BoardPx * 1.7f);
            GrenadeAnim.ComesDown(_to, k, BlastRadius, Tint);
            DrawArcTrail(k, Tint);   // fading motion trail behind the thrown item (deterministic)
            Raylib.DrawCircleV(p, 6.5f * px, Raylib.Fade(Pal.Bg, 0.7f));
            Raylib.DrawCircleV(p, 5f * px, Tint);
            Raylib.DrawCircleV(p, 2.5f * px, Pal.RGBA(245, 245, 245));
        }
        else
        {
            float k = (_t - Flight) / (Total - Flight);
            float rad = Util.Lerp(8f, (BlastRadius + 0.5f) * Cfg.Tile, Util.EaseOutQuad(k));
            Raylib.DrawCircleV(_to + View3D.Lift(_to), rad, Raylib.Fade(Tint, (1f - k) * 0.4f));
        }
    }

    Vector2 ArcAt(float k)
    {
        Vector2 p = Vector2.Lerp(_from + View3D.Lift(_from), _to + View3D.Lift(_to), k);
        return p + View3D.Rise(_from == _to ? (1f - k * k) * 110f : MathF.Sin(k * MathF.PI) * 64f);      // up, and not north along the floor
    }

    void DrawArcTrail(float k, Color col)
    {
        const int N = 6;
        Vector2 prev = ArcAt(k);
        for (int i = 1; i <= N; i++)
        {
            float kk = k - i * 0.03f;
            if (kk < 0f) break;
            Vector2 cur = ArcAt(kk);
            float a = 0.65f * (1f - i / (float)(N + 1));
            Raylib.DrawLineEx(prev, cur, MathF.Max(1f, View3D.BoardPx * 1.7f) * 6f * (1f - i / (float)(N + 2)),
                              Raylib.Fade(col, a));
            prev = cur;
        }
    }
}

/// Smoke grenade: lays a sight-blocking cloud over a 3x3 area for a few turns.
public class SmokeAnim : LobAnim
{
    public const int Radius = 1;
    public const int Turns = 3;        // player turns the cloud lingers
    public SmokeAnim(Unit thrower, int tx, int ty) : base(thrower, tx, ty) { Tint = Pal.RGBA(150, 158, 168); }
    protected override int BlastRadius => Radius;

    protected override void Effect(Game g)
    {
        // THE BEAT: a soft hiss (was the "hunker" thunk). P14: PANNED to the canister — the
        // GrenadeAnim two classes up has always panned its blast and these three siblings did not,
        // so a smoke landing at the board edge hissed dead centre.
        Audio.Play("smoke", panX: Util.Clamp(Util.TileCenter(Tx, Ty).X / (float)Cfg.ScreenW, 0f, 1f));
        g.Grid.AddSmoke(Tx, Ty, Radius, Turns);
        for (int x = Tx - Radius; x <= Tx + Radius; x++)
            for (int y = Ty - Radius; y <= Ty + Radius; y++)
                if (g.Grid.InBounds(x, y))
                { var c = Util.TileCenter(x, y); g.Fx.AtPlace(() => g.Fx.Burst(c, Pal.RGBA(160, 168, 178), 9, 70f, 1.1f, 6f)); }
    }
}

/// Flashbang: AoE that disorients everyone caught in the blast (both teams) and
/// denies their held overwatch. Reuses the status system (3.5).
public class FlashAnim : LobAnim
{
    public const int Radius = 1;
    public const int DisorientTurns = 2;
    public FlashAnim(Unit thrower, int tx, int ty) : base(thrower, tx, ty) { Tint = Pal.RGBA(255, 250, 230); }
    protected override int BlastRadius => Radius;

    protected override void Effect(Game g)
    {
        // THE BEAT: a flashbang pings, it does not "crit". P14: panned to the burst.
        Audio.Play("flash", panX: Util.Clamp(Util.TileCenter(Tx, Ty).X / (float)Cfg.ScreenW, 0f, 1f));
        g.Fx.AddShake(7f);
        g.AddHitStop(0.04f);
        g.Fx.AtPlace(() => g.Fx.Burst(Util.TileCenter(Tx, Ty), Pal.RGBA(255, 250, 230), 34, 320f, 0.4f, 5f, true));

        var all = new System.Collections.Generic.List<Unit>();
        all.AddRange(g.Players); all.AddRange(g.Enemies);
        var wokePods = new System.Collections.Generic.HashSet<int>();
        foreach (var u in all)
        {
            if (!u.Alive || !g.Grid.Near(u.X, u.Y, Tx, Ty, Radius)) continue;
            if (u.Team == Team.Enemy && !u.Active) wokePods.Add(u.PodId);
            u.AddStatus(StatusKind.Disoriented, DisorientTurns);
            u.OnOverwatch = false;             // the flash breaks any held overwatch
            u.Flash = 1f;
            g.Fx.PopText(u.Pos + new Vector2(0, -26), "DAZED", Pal.RGBA(255, 240, 200), 20f);
        }
        foreach (int pod in wokePods) g.ActivatePod(pod);
    }
}

/// Incendiary: lobs a fire bomb that lays a 3x3 fire field (deny ground / ignite / cook
/// barrels). The player's agency over the Wave-2 hazard system — reuses Grid.AddFire +
/// the barrel-cook path so it composes with everything fire already does.
public class IncendiaryAnim : LobAnim
{
    public const int Radius = 1;
    public IncendiaryAnim(Unit thrower, int tx, int ty) : base(thrower, tx, ty) { Tint = Pal.RGBA(255, 150, 60); }
    protected override int BlastRadius => Radius;

    protected override void Effect(Game g)
    {
        // THE BEAT: a smaller explosion (was "crit"). P14: panned, and through Audio.Cue like
        // every other Explosion site — the gain trim rides along.
        Audio.Cue(Audio.GameEvent.Explosion,
                  panX: Util.Clamp(Util.TileCenter(Tx, Ty).X / (float)Cfg.ScreenW, 0f, 1f), gainDb: -6f);
        g.Fx.AddShake(6f);
        g.Fx.AtPlace(() => g.Fx.Burst(Util.TileCenter(Tx, Ty), Pal.RGBA(255, 160, 70), 30, 300f, 0.5f, 5f, true));
        // lay the fire field. W10 PYROMANIACS boon: a SQUAD-thrown incendiary burns +2 turns
        // (team-gated so a hostile fire-starter never inherits the player's boon).
        // FUL-1 PROC: once per squad-thrown incendiary whose field got the extension
        if (Thrower != null && Thrower.Team == Team.Player && g.HasBoon(Sightline.Boon.Pyromaniacs))
            Stats.RecordProc("PYR");
        g.Grid.AddFire(Tx, Ty, Radius, Grid.FireTurns
            + (Thrower != null && Thrower.Team == Team.Player ? Upgrades.SumSquad(g.RunState, Stat.FireTurns) : 0));

        // ignite + sear any unit caught in the initial burst (both teams); the lingering Fire
        // field then handles step-in / standing damage via the normal hazard tick.
        foreach (var u in g.Players.Concat(g.Enemies).ToList())
        {
            if (!u.Alive || u.CarriedBy != null || !g.Grid.Near(u.X, u.Y, Tx, Ty, Radius)) continue;
            if (u == g.Vip && g.CaptiveLocked) continue;
            u.AddStatus(StatusKind.Burning, 2);
        }
        // cook off any barrel caught in the blast (credit the thrower)
        var barrels = new System.Collections.Generic.List<(int x, int y)>();
        for (int x = Tx - Radius; x <= Tx + Radius; x++)
            for (int y = Ty - Radius; y <= Ty + Radius; y++)
                if (g.Grid.IsBarrel(x, y)) barrels.Add((x, y));
        if (barrels.Count > 0)
        {
            g.SetBarrelCredit(Thrower);
            foreach (var (x, y) in barrels) g.DetonateBarrel(x, y);
        }
    }
}

/// A medic mends an ally: a green link + particle burst, then restores HP.
public class HealAnim : Anim
{
    public Unit Medic, Patient;
    const float Apply = 0.18f;
    const float Total = 0.5f;
    float _t;
    bool _done, _unseen;
    public override bool Timeless => _unseen;

    public HealAnim(Unit medic, Unit patient) { Medic = medic; Patient = patient; }

    public override void OnStart(Game g)
    {
        _unseen = Game.Brisk && Game.Swift && !g.AutoPlay && !Vision.Shows(Medic) && !Vision.Shows(Patient);
        var d = Patient.Pos - Medic.Pos;
        if (d.LengthSquared() > 0.01f) Medic.Facing = MathF.Atan2(d.Y, d.X);
    }

    public override bool Update(Game g, float dt)
    {
        _t += _unseen ? Total : dt;
        if (!_done && _t >= Apply)
        {
            _done = true;
            if (Patient.Alive && Patient.Hp < Patient.MaxHp)
            {
                int before = Patient.Hp;
                Patient.Hp = Math.Min(Patient.MaxHp, Patient.Hp + Ai.HealAmount);
                int gained = Patient.Hp - before;
                g.Fx.Burst(Patient.Pos, Pal.Good, 14, 150f, 0.6f, 3.5f, true);
                g.Fx.PopText(Patient.Pos + new Vector2(0, -26), "+" + gained, Pal.Good, 24f, outcome: true);
                // THE BEAT: a mend sounds like a mend (was "reload"). P14: panned to the patient.
                g.Fx.Show(Patient, Hands.Mend);
                if (Vision.Shows(Patient)) Audio.Cue(Audio.GameEvent.Mend,
                          panX: Util.Clamp(Patient.Pos.X / (float)Cfg.ScreenW, 0f, 1f));
            }
        }
        return _t >= Total;
    }

    public override void Draw(Game g)
    {
        // both ends seen, or a line from the patient would point at whoever works in the dark
        if (_unseen || Medic == Patient || !Vision.Shows(Medic) || !Vision.Shows(Patient)) return;
        float k = Util.Clamp(_t / Apply, 0f, 1f), fade = Util.Clamp((Total - _t) / (Total - Apply), 0f, 1f), px = View3D.BoardPx;
        Vector2 a = Medic.Pos + View3D.Lift(Medic.Pos), b = Patient.Pos + View3D.Lift(Patient.Pos), head = Vector2.Lerp(a, b, Util.EaseOutQuad(k));
        Raylib.DrawLineEx(a, head, 7f * px, Raylib.Fade(Pal.Good, 0.18f * fade)); Raylib.DrawLineEx(a, head, 2.2f * px, Raylib.Fade(Pal.Good, 0.85f * fade));
        for (int i = 0; i < 3; i++) { float s = (_t * 2.2f + i / 3f) % 1f; if (s < k) Raylib.DrawCircleV(Vector2.Lerp(a, b, s), 3.4f * px, Raylib.Fade(Pal.Good, fade)); }      // it flows towards the patient
    }
}

/// A brief pause (used to space out AI actions so they read clearly).
public class WaitAnim : Anim
{
    float _t, _dur;
    public WaitAnim(float dur) { _dur = dur; }
    public override bool Timeless => _dur <= 0f;
    public override bool Update(Game g, float dt) { _t += dt; return _t >= _dur; }
}
