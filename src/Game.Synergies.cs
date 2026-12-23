using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

// WHAT THE PIECES OF Synergy.All DO. A maker leaves a state on whoever it hits; a payoff reads it. The two
// payoffs that are numbers (PYRE, PACK HUNT) and KILL BOX are in Combat.ComputeOdds, so the aim card shows them.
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

    public static void UpLeadStorm(UpCtx c) => c.G.PinBy(c.Target);
    void PinBy(Unit e)
    {
        if (e.Hp <= 0 || e.Pinned > 0) return;
        e.Pinned = 1;
        Fx.PopText(e.Pos + new Vector2(0, -44), "PINNED", Pal.Good, 16f);
    }

    /// KILL BOX makes a pin of its own: the second soldier's round into the same foe.
    public void BoxIn(Unit a, Unit d)
    {
        if (a.Team == Team.Player && d.Team == Team.Enemy && HasBoon(UpIds.KillBox) && _hands.TryGetValue(d, out var who) && who.Count >= 2) PinBy(d);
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
        if (s.Res.Odds.Pack > 0) Payoff("PKH", s.D.Pos, $"PACK HUNT +{s.Res.Odds.Pack}");
        if (s.Res.Odds.Pyre) Payoff("PYE", s.D.Pos + new Vector2(0, -18), "PYRE +2");
        if (s.Res.Odds.Boxed) Payoff("KBX", s.D.Pos + new Vector2(0, -18), "KILL BOX");
    }

    /// VANISH: a kill with an ambush shot on your own turn puts the shooter back where SHADOW would.
    public static void UpVanish(UpCtx c)
    {
        if (c.G.Phase != Phase.PlayerTurn || c.G.ActiveAnim is not ShotAnim s || s.A != c.Actor || !s.Res.Odds.Ambush) return;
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
                Payoff("WLD", d.Pos, "WILDFIRE");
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
    bool _volleyed;      // once a round, cleared when the squad's turn starts

    /// A watcher fired: the squadmate with the best shot at the same foe adds a round. It costs that round, spends
    /// nobody's watch, and calls no further volley.
    public void Volley(ShotAnim s)
    {
        if (_volleyed || !s.Reaction || s.Volley || s.A.Team != Team.Player || s.D.Team != Team.Enemy || !s.D.Alive || !HasBoon(UpIds.Volley)) return;
        Unit first = s.A, d = s.D;
        Unit best = null; float bv = 0;
        foreach (var p in Players)
        {
            if (p == first || !p.Alive || p.Downed || p.IsVip || p.Shadowed > 0 || p.HasStatus(StatusKind.Disoriented) || p.ReactedThisTurn || !CanTarget(p, d)) continue;
            float v = Combat.ExpectedDamage(d, Combat.ComputeOdds(Grid, p, d));
            if (v > bv) { bv = v; best = p; }
        }
        if (best == null) return;
        _volleyed = true;
        best.Ammo--;
        best.ReactedThisTurn = true;       // what adds to a reaction adds to this one
        var res = Combat.Resolve(Grid, best, d);
        best.ReactedThisTurn = false;
        _anims.Insert(Math.Min(1, _anims.Count), new ShotAnim(best, d, res, reaction: true) { Volley = true });
        Stats.RecordProc("VLY");
    }
}
