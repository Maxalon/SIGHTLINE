using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// WHAT THE PIECES OF Synergy.All DO. A maker leaves a state on whoever it hits; a payoff reads it. The two
// payoffs that are numbers (PYRE, WILDFIRE's -20 aim) and KILL BOX are in Combat.ComputeOdds, so the aim card shows them.
public partial class Game
{
    static readonly Color FireInk = Pal.RGBA(255, 140, 40);

    /// How long a round's fire lasts: one tick, and what PYROMANIACS adds.
    public static int RoundBurn(Run run) => 1 + Upgrades.SumSquad(run, Stat.FireTurns);

    // ---- makers ----
    /// The killing round counts too: the body burns, and WILDFIRE asks the body.
    public static void UpIncRounds(UpCtx c) => c.Target.AddStatus(StatusKind.Burning, RoundBurn(c.G.RunState));

    public static void UpTracer(UpCtx c)
    {
        if (c.Target.Marked) return;
        c.Target.Marked = true;
        if (c.Target.Hp > 0) c.G.Fx.PopText(c.Target.Pos + new Vector2(0, -44), "MARKED", Pal.Foe, 16f);
    }

    public const int StormReach = 2;
    public static void UpLeadStorm(UpCtx c) { c.G.PinBy(c.Target); foreach (var e in c.G.PinTakes(c.Target, StormReach).ToList()) c.G.PinBy(e); }
    void PinBy(Unit e)
    {
        if (e.Hp <= 0 || e.Pinned > 0) return;
        e.Pinned = 1;
        Fx.PopText(e.Pos + new Vector2(0, -44), "PINNED", Pal.Good, 16f);
    }

    /// Everyone a pin at `d` reaches: near, awake, seen, and not behind a wall.
    public const int BoxReach = 3;
    IEnumerable<Unit> PinTakes(Unit d, int reach) => Enemies.Where(e => e != d && e.Alive && e.Active && e.Pinned == 0 && Vision.Shows(e)
        && Grid.Near(d.X, d.Y, e.X, e.Y, reach) && Grid.HasLineOfSight(d.X, d.Y, e.X, e.Y));
    void BoxIn(Unit d)
    {
        if (d.Team == Team.Enemy && HasBoon(UpIds.KillBox)) foreach (var e in PinTakes(d, BoxReach).ToList()) PinBy(e);
    }

    // ---- payoffs ----
    void Payoff(string code, Vector2 at, string text)
    {
        Stats.RecordProc(code);
        Fx.PopText(at + new Vector2(0, -48), text, Pal.VipGold, 20f);
    }

    /// Said once per round that lands, where it lands.
    public void ShowPayoffs(ShotAnim s)
    {
        if (s.A.Team != Team.Player || s.D.Team != Team.Enemy) return;
        if (PackMarks(s.D) && s.D.Hp > 0) { _packMarked = true; UpTracer(new UpCtx(this, s.A, s.D)); }
        if (s.Res.Odds.Pyre) Payoff("PYE", s.D.Pos + new Vector2(0, -18), "PYRE +2");
        if (s.Res.Odds.Boxed) Payoff("KBX", s.D.Pos + new Vector2(0, -18), "KILL BOX");
    }

    /// VANISH: a kill with an ambush or flanking shot on your own turn puts the shooter back where SHADOW would.
    public static void UpVanish(UpCtx c)
    {
        if (c.G.Phase != Phase.PlayerTurn || c.G.ActiveAnim is not ShotAnim s || s.A != c.Actor || !(s.Res.Odds.Ambush || s.Res.Odds.Flanked)) return;
        c.Actor.Shadowed = 2;
        c.G.Payoff("VNS", c.Actor.Pos, "VANISH");
        c.G.Fx.Shockwave(c.Actor.Pos, Pal.Friend, 30f, 6f, 3f);
    }

    /// RELAY: the mark of a foe that died goes to the nearest one a soldier with RELAY sees.
    void RelayMark(Unit d)
    {
        if (!d.Marked || d.Team != Team.Enemy) return;
        Unit to = null; float best = float.MaxValue;
        foreach (var p in Players)
        {
            if (!p.Alive || p.Downed || !p.HasUp(UpId.Relay)) continue;
            foreach (var e in Enemies)
            {
                if (!e.Alive || !e.Active || e.Marked || Warded(e) || !Vision.Shows(e) || !Grid.CanSee(p.X, p.Y, e.X, e.Y)) continue;
                float dist = Util.TileDist(d.X, d.Y, e.X, e.Y);
                if (dist < best) { best = dist; to = e; }
            }
        }
        if (to == null) return;
        to.Marked = true; to.MarkedByHeadhunter = d.MarkedByHeadhunter;
        Payoff("RLY", to.Pos, "MARK JUMPS");
        var way = to.Pos - d.Pos;
        if (way.LengthSquared() > 1f) Fx.ImpactStreak(to.Pos, -Vector2.Normalize(way), Pal.VipGold, way.Length(), 3.5f, 0.9f, 0.5f);
    }

    /// PACK HUNT marks the first foe a turn that lives through a hit, so a pack can start without any other piece.
    bool _packMarked;
    bool PackMarks(Unit d) => !_packMarked && !d.Marked && Phase == Phase.PlayerTurn && HasBoon(UpIds.PackHunt);

    /// PACK HUNT: everyone who had a hand in a marked foe goes again. The guard is the one every refund goes through.
    void PackKill(Unit d)
    {
        if (!d.Marked || d.Team != Team.Enemy || !HasBoon(UpIds.PackHunt) || !_hands.TryGetValue(d, out var who)) return;
        foreach (var p in Players)
        {
            if (!who.Contains(p) || !p.Alive || p.Downed || p.ActionsLeft > 1 || !RefundKill(this, p, "PKH")) continue;
            Payoff("PKH", p.Pos + new Vector2(0, -30), "PACK HUNT +1 ACTION");
        }
    }

    // ---- WILDFIRE ----
    public const int FireReach = 3, FireDamage = 3;
    /// Bodies that died burning and have not spread it yet, with who had a hand in them.
    readonly Queue<(Unit Body, List<Unit> Hands)> _fires = new();
    bool _spreading;

    void QueueFire(Unit d)
    {
        if (d.Team == Team.Enemy && d.HasStatus(StatusKind.Burning) && HasBoon(UpIds.Wildfire))
            _fires.Enqueue((d, _hands.TryGetValue(d, out var who) ? who.ToList() : new()));
    }

    /// Everyone the fire of `d` can jump to: near, and not behind a wall.
    IEnumerable<Unit> FireTakes(Unit d) => Enemies.Where(e => e != d && e.Alive && Grid.Near(d.X, d.Y, e.X, e.Y, FireReach)
        && Grid.HasLineOfSight(d.X, d.Y, e.X, e.Y) && !Warded(e) && !(e == Vip && CaptiveLocked));

    /// One body at a time: a foe it kills joins the queue instead of nesting, and nobody burns up twice.
    void SpreadFire()
    {
        if (_spreading) return;
        _spreading = true;
        try
        {
            while (_fires.Count > 0)
            {
                var (d, hands) = _fires.Dequeue();
                var to = FireTakes(d).ToList();
                if (to.Count == 0) continue;
                Stats.RecordProc("WLD");
                if (to.Any(Vision.Shows)) Fx.PopText(d.Pos + new Vector2(0, -48), "WILDFIRE", Pal.VipGold, 20f);      // the word would give a hidden one away
                Fx.Shockwave(d.Pos, FireInk, 10f, (FireReach + 0.5f) * Cfg.Tile, 5f, 0.9f, 0.45f);
                foreach (var e in to)
                {
                    if (!e.Alive) continue;
                    foreach (var p in hands) XpTouch(p, e);
                    var way = e.Pos - d.Pos;
                    if (way.LengthSquared() > 1f) Fx.ImpactStreak(e.Pos, -Vector2.Normalize(way), FireInk, way.Length(), 5f, 0.9f, 0.4f);
                    e.AddStatus(StatusKind.Burning, RoundBurn(_run));
                    if (!e.Active) ActivatePod(e.PodId);
                    EnvDamage(e, FireDamage, "BURN", FireInk);
                }
            }
        }
        finally { _spreading = false; }
    }

    // ---- VOLLEY ----
    int _volleys;      // this round's, cleared when the squad's turn starts
    public const int VolleyCap = 2;

    /// A watcher fired: the squadmate with the best shot at the same foe adds a round. It costs no ammo, spends
    /// nobody's watch, and calls no further volley.
    public void Volley(ShotAnim s)
    {
        if (_volleys >= VolleyCap || !s.Reaction || s.Volley || s.A.Team != Team.Player || s.D.Team != Team.Enemy || !s.D.Alive || !HasBoon(UpIds.Volley)) return;
        Unit first = s.A, d = s.D;
        Unit best = null; float bv = 0;
        foreach (var p in Players)
        {
            if (p == first || !p.Alive || p.Downed || p.IsVip || p.Shadowed > 0 || p.HasStatus(StatusKind.Disoriented) || p.ReactedThisTurn || !CanTarget(p, d)) continue;
            float v = Combat.ExpectedDamage(d, Combat.ComputeOdds(Grid, p, d));
            if (v > bv) { bv = v; best = p; }
        }
        if (best == null) return;
        _volleys++;
        best.ReactedThisTurn = true;       // what adds to a reaction adds to this one
        var res = Combat.Resolve(Grid, best, d);
        best.ReactedThisTurn = false;
        _anims.Insert(Math.Min(1, _anims.Count), new ShotAnim(best, d, res, reaction: true) { Volley = true });
        Stats.RecordProc("VLY");
    }
}
