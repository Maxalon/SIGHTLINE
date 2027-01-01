using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Raylib_cs;

namespace Sightline;

/// SIGHTLINE_MONKEY=<seed>, headless only (scripts/monkey.sh): random clicks, keys, wheel, drags and hovering through `Inp`, the way
/// a hand's go, on the player's own settings (scan layer, saves, post-FX). The bots call methods and never touch any of that.
/// The same seed on the same profile plays the same session. After every frame it looks for states that cannot be:
///   two units on a tile, a negative number, a turn nobody can end, a save that loads as something else.
/// It refuses to run on a profile whose path does not say "monkey", so it never plays with a person's saves.
/// Its dice are its own; `Util.Rng` is only pinned at the start, as SIGHTLINE_SEED does.
///   SIGHTLINE_MONKEY_FRAMES=<n>  how long (30 frames are a second of play)     SIGHTLINE_MONKEY_FROM=<m>  a campaign begun at mission m, with its saves
///   SIGHTLINE_MONKEY_TOUGH=1     the squad is healed every turn, hostiles tire, and late in a mission somebody is set down by the task    SIGHTLINE_MONKEY_LOG=<file>  every input
///   SIGHTLINE_MONKEY_DRAW=1      fill the pixels too (slow; to look at it)
public sealed class Monkey
{
    readonly Random _r; readonly int _frames; readonly bool _tough; readonly StreamWriter _log;
    readonly Queue<string> _tail = new(); readonly HashSet<string> _said = new();
    readonly SortedDictionary<string, int> _seen = new(StringComparer.Ordinal);
    readonly SortedDictionary<string, int> _inputs = new(StringComparer.Ordinal);
    int _frame, _drag, _gap, _hold, _stay, _insist, _turn = -1, _stall; KeyboardKey _held; double _time = 1; Vector2 _at = new(640, 400);
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew(); double _slowest; string _progress = ""; int _finds;
    readonly Dictionary<Unit, int> _acts = new();
    public bool Drew { get; private set; }

    static string Env(string n) => Environment.GetEnvironmentVariable(n);
    static string StatePath => Path.Combine(SaveGame.ConfigDir, "monkey.state");

    /// Null: no monkey asked for. A profile that may be somebody's: the process ends.
    public static Monkey Ask()
    {
        if (!int.TryParse(Env("SIGHTLINE_MONKEY"), out int seed) || seed <= 0) return null;
        if (!(Env("XDG_CONFIG_HOME") ?? "").Contains("monkey"))
        { Console.Error.WriteLine("MONKEY: needs its own profile, an XDG_CONFIG_HOME with \"monkey\" in its path. Nothing was done."); Environment.Exit(3); }
        return new Monkey(seed);
    }

    Monkey(int seed)
    {
        _r = new Random(seed); Util.Reseed(seed); Util.ClockPin = 1 + seed * 1000;
        _frames = int.TryParse(Env("SIGHTLINE_MONKEY_FRAMES"), out int f) && f > 0 ? f : 20000;
        _tough = Env("SIGHTLINE_MONKEY_TOUGH") == "1";
        if (Env("SIGHTLINE_MONKEY_LOG") is { Length: > 0 } p) _log = new StreamWriter(p) { AutoFlush = true };
    }

    [System.Runtime.InteropServices.DllImport("libGL.so.1")] static extern void glEnable(int cap);
    public void Begin(Game g)
    {
        // Every line of the drawing code runs, but no pixel is filled: with software GL the filling is nearly all of a frame.
        if (Env("SIGHTLINE_MONKEY_DRAW") != "1") try { glEnable(0x8C89); } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { }
        if (int.TryParse(Env("SIGHTLINE_MONKEY_FROM"), out int m) && m > 0 && !SaveGame.Exists) g.StartMission(m);
        if (File.Exists(StatePath) && SaveGame.Exists && g.Phase == Phase.Intro) _resume = true;
    }
    bool _resume;

    // ── the hand ─────────────────────────────────────────────────────────────────────────────
    bool P(double chance) => _r.NextDouble() < chance;
    T Any<T>(IList<T> l) => l[_r.Next(l.Count)];
    static readonly KeyboardKey[] Verbs = Enumerable.Range((int)KeyboardKey.One, 9).Select(k => (KeyboardKey)k)
        .Concat(new[] { KeyboardKey.F, KeyboardKey.B, KeyboardKey.H, KeyboardKey.E, KeyboardKey.G, KeyboardKey.X, KeyboardKey.J, KeyboardKey.Z, KeyboardKey.R, KeyboardKey.I }).ToArray();
    static readonly KeyboardKey[] Cursor = { KeyboardKey.Up, KeyboardKey.Down, KeyboardKey.Left, KeyboardKey.Right, KeyboardKey.W, KeyboardKey.A, KeyboardKey.S, KeyboardKey.D, KeyboardKey.Space, KeyboardKey.Space };
    static readonly KeyboardKey[] View = { KeyboardKey.LeftBracket, KeyboardKey.RightBracket, KeyboardKey.Comma, KeyboardKey.Period, KeyboardKey.PageUp, KeyboardKey.PageDown, KeyboardKey.C, KeyboardKey.F2, KeyboardKey.M, KeyboardKey.V };
    static readonly KeyboardKey[] All = Enum.GetValues<KeyboardKey>().Where(k => k > 0 && (int)k < 400 && k != KeyboardKey.F11).Distinct().ToArray();

    /// The next frame's input.
    public Inp.Frame Next(Game g)
    {
        var f = new Inp.Frame { Dt = P(0.004) ? 0.4f : 1f / 30f }; _frame++; _time += f.Dt; f.Time = _time;
        var was = _at; bool acted = false;
        if (_hold > 0) { _hold--; if (_held != 0) f.Down.Add(_held); }
        if (_drag > 0)
        {   // a button held and the mouse on its way: middle = the view, left = a fader
            _drag--; _at += new Vector2(_r.Next(-60, 61), _r.Next(-40, 41)); f.Held.Add(_dragBtn); acted = true;
        }
        else if (--_gap <= 0)
        {
            bool mine = g.Phase != Phase.EnemyTurn && g.MonkeyAnims == 0;
            _gap = mine ? 1 + _r.Next(3) : 1 + _r.Next(24);
            if (_resume) { _resume = false; _resumed = true; Key(f, KeyboardKey.C); }
            else if (_insist > 0) Insist(g, f);
            else { Act(g, f); if (P(0.06)) Act(g, f); }      // now and then two things in one frame
            acted = true;
        }
        _at = Vector2.Clamp(_at, new(-20, -20), new(1300, 820));
        f.Mouse = _at; f.Delta = _at - was;
        Drew = acted || _frame % 6 == 0;
        return f;
    }
    MouseButton _dragBtn; bool _resumed;

    void Note(string kind, string what)
    {
        string s = $"{_frame} {kind} {what} @{(int)_at.X},{(int)_at.Y}"; _log?.WriteLine(s);
        _tail.Enqueue(s); if (_tail.Count > 60) _tail.Dequeue();
        _inputs[kind] = _inputs.GetValueOrDefault(kind) + 1;
    }

    void Key(Inp.Frame f, KeyboardKey k, int hold = 0)
    {
        f.Pressed.Add(k); f.Down.Add(k); f.Keys.Enqueue((int)k); if ((int)k is >= 32 and < 127) f.Chars.Enqueue((int)k);
        _held = k; _hold = hold; Note("key", k.ToString()); Count("key " + k);
    }

    void Click(Inp.Frame f, MouseButton b, string what) { f.Clicked.Add(b); f.Held.Add(b); Note(b.ToString().ToLowerInvariant(), what); }

    void Act(Game g, Inp.Frame f)
    {
        if (g.EditingTag) { Key(f, P(0.15) ? KeyboardKey.Enter : P(0.1) ? KeyboardKey.Escape : P(0.2) ? KeyboardKey.Backspace : Any(All)); return; }
        bool fight = g.Phase is Phase.PlayerTurn or Phase.EnemyTurn && !g.Paused;
        if (P(0.0015)) { Raylib.SetWindowSize(_r.Next(500, 1400), _r.Next(400, 900)); Note("window", "size"); return; }
        if (P(0.004)) { Key(f, KeyboardKey.Escape); return; }
        if (!fight || g.Paused)
        {
            double r = _r.NextDouble();
            if (g.Phase == Phase.Intro && !g.Paused && SaveGame.Exists && P(0.12)) { Key(f, KeyboardKey.C); return; }      // a campaign goes on more often than chance would have it
            if (r < 0.70 && Buttons(g) is { Count: > 0 } bs)
            {
                string desk = g.Paused ? "" : g.MonkeyDesk().Split(' ')[0] switch
                { "report" => "Report", "shop" => "Shop", "loadout" => "Loadout", "promotions" => "Promo", "boon" => "Boon", "event" => "Event", "map" => "Node", "cards" => "MissionCards", _ => "" };
                if (desk != "" && P(0.5) && bs.FindAll(x => x.name.StartsWith(desk)) is { Count: > 0 } here) bs = here;       // the rest are where they were last drawn
                var b = Any(bs);
                if (b.name.Contains("Quit") && P(0.97) || b.name.Contains("Abandon") && P(0.9)) return;
                _at = In(b.r); if (P(0.8)) { Click(f, MouseButton.Left, b.name); Count("button " + b.name); if (P(0.1) && b.name.Contains("Vol")) { _drag = _r.Next(3, 12); _dragBtn = MouseButton.Left; } } else Note("hover", b.name);
            }
            else if (r < 0.76) Key(f, KeyboardKey.Enter);
            else if (r < 0.80) Key(f, KeyboardKey.Escape);
            else if (r < 0.88) { _at = new(_r.Next(1280), _r.Next(800)); Click(f, P(0.8) ? MouseButton.Left : MouseButton.Right, "anywhere"); }
            else if (r < 0.93) { f.Wheel = P(0.5) ? 1 : -1; Note("wheel", ""); }
            else { var k = Any(All); if (k != KeyboardKey.Q || P(0.05)) Key(f, k, _r.Next(4)); }
            return;
        }
        double q = _r.NextDouble();
        bool spent = g.Phase == Phase.PlayerTurn && !g.Players.Any(p => p.CanAct);
        if (g.Phase == Phase.PlayerTurn && (g.EndTurnArmed ? P(0.5) : P(spent ? 0.4 : _stay > 120 ? 0.2 : 0.015))) { if (P(0.7)) Key(f, KeyboardKey.Enter); else { _at = In(Hud.EndTurnRect); Click(f, MouseButton.Left, "EndTurnRect"); } return; }
        if (q < 0.42) { _at = Tile(g, out var what); Click(f, MouseButton.Left, what); }
        else if (q < 0.60) { if (P(0.7)) _at = Tile(g, out _); Key(f, Any(Verbs)); }        // a verb while the mouse lies on a tile
        else if (q < 0.70) { _at = Tile(g, out var what); Note("hover", what); }
        else if (q < 0.80 && Buttons(g) is { Count: > 0 } bs) { var b = Any(bs); _at = In(b.r); Count("button " + b.name); Click(f, P(0.95) ? MouseButton.Left : MouseButton.Right, b.name); }
        else if (q < 0.83) Click(f, MouseButton.Right, "");
        else if (q < 0.90) Key(f, Any(Cursor), P(0.2) ? 5 : 0);
        else if (q < 0.93) { if (P(0.3)) f.Down.Add(KeyboardKey.LeftShift); f.Wheel = P(0.6) ? 1 : -1; Note("wheel", ""); }
        else if (q < 0.94) { _dragBtn = MouseButton.Middle; _drag = _r.Next(2, 10); Note("drag", ""); }
        else if (q < 0.97) Key(f, Any(View), _r.Next(6));
        else if (q < 0.98) Key(f, KeyboardKey.Tab);
        else if (q < 0.985) { _at = new(_r.Next(-10, 1290), _r.Next(-10, 810)); Click(f, MouseButton.Left, "anywhere"); }
        else { var k = Any(All); Key(f, k, _r.Next(4)); if (P(0.2)) f.Down.Add(KeyboardKey.LeftShift); }
    }

    /// Nothing has moved on for a long time: do what a player who wants to go on would do. If that does not help either, it is a dead end.
    void Insist(Game g, Inp.Frame f)
    {
        if (g.EditingTag || g.Paused || g.Phase is Phase.Codex or Phase.AudioCheck or Phase.WarRoom or Phase.SkirmishSetup) { Key(f, KeyboardKey.Escape); return; }
        if (g.Phase == Phase.PlayerTurn) { Key(f, KeyboardKey.Enter); return; }
        if (g.Phase == Phase.EnemyTurn) return;
        if (P(0.3)) { Key(f, KeyboardKey.Enter); return; }
        var bs = Buttons(g); if (bs.Count == 0) return;
        var b = Any(bs); if (b.name.Contains("Quit")) return;
        _at = In(b.r); Click(f, MouseButton.Left, b.name);
    }

    Vector2 In(Rectangle r) => new(r.X + 1 + (float)_r.NextDouble() * MathF.Max(0, r.Width - 2), r.Y + 1 + (float)_r.NextDouble() * MathF.Max(0, r.Height - 2));

    /// Somewhere on the board worth pointing at.
    Vector2 Tile(Game g, out string what)
    {
        var l = new List<(int x, int y)>(); double r = _r.NextDouble(); what = "tile";
        if (r < 0.28 || g.AimMode && r < 0.7) { what = "foe"; foreach (var e in g.Enemies) if (e.Alive && Vision.Shows(e)) l.Add((e.X, e.Y)); }
        else if (r < 0.36) { what = "mate"; foreach (var p in g.Players) if (p.Alive) l.Add((p.X, p.Y)); }
        else if (r < 0.56) { what = "goal"; l.AddRange(g.MonkeyGoals()); }
        else if (r < 0.60) { what = "way up"; for (int x = 0; x < g.Grid.AW; x++) for (int y = 0; y < g.Grid.H; y++) if (g.Grid.Ways[x, y] != WayUp.None) l.Add((x, y)); }
        else if (r < 0.63) { what = "barrel"; for (int x = 0; x < g.Grid.AW; x++) for (int y = 0; y < g.Grid.H; y++) if (g.Grid.Barrel[x, y]) l.Add((x, y)); }
        if (l.Count == 0 && g.MoveCost is { } mc && P(0.8)) { what = "reach"; for (int x = 0; x < mc.GetLength(0); x++) for (int y = 0; y < mc.GetLength(1); y++) if (mc[x, y] > 0) l.Add((x, y)); }
        if (l.Count == 0) { what = "tile"; l.Add((_r.Next(g.Grid.AW), _r.Next(g.Grid.H))); }
        var t = Any(l); return View3D.TilePoint(g, t.x, t.y);
    }

    static readonly FieldInfo[] Rects = typeof(Hud).GetFields(BindingFlags.Static | BindingFlags.Public).Where(f => !f.IsLiteral).ToArray();
    /// Every control the last frame drew, as the input handlers find them. A new button needs no line here if Hud publishes its rectangle.
    static List<(string name, Rectangle r)> Buttons(Game g)
    {
        var l = new List<(string, Rectangle)>();
        bool fight = g.Phase is Phase.PlayerTurn or Phase.EnemyTurn && !g.Paused;
        foreach (var f in Rects)
        {
            bool card = f.Name.StartsWith("Pause"), chrome = f.Name is "EndTurnRect" or "ActionButtons" or "RosterChips" or "TipCard" or "SquadChip";
            if (g.Paused ? !card || f.Name == "PauseCard" : card || chrome != fight) continue;
            if (!g.Paused && !fight && (f.Name.StartsWith("Aud") != (g.Phase == Phase.AudioCheck) || f.Name.StartsWith("Codex") != (g.Phase == Phase.Codex) || f.Name.StartsWith("Skirm") != (g.Phase == Phase.SkirmishSetup)
                || f.Name.StartsWith("Draft") != (g.Phase == Phase.Draft) || f.Name.StartsWith("WarRoom") != (g.Phase == Phase.WarRoom))) continue;
            void Add(object o)
            {
                if (o is Rectangle r) { if (r.Width > 2 && r.Height > 2) l.Add((f.Name, r)); }
                else if (o is UiButton b) { if (b.Enabled) l.Add(("act:" + b.Id, b.Rect)); }
                else if (o != null && o is not string && o.GetType().IsGenericType && o.GetType().Name.StartsWith("ValueTuple"))
                    foreach (var p in o.GetType().GetFields()) if (p.FieldType == typeof(Rectangle)) Add(p.GetValue(o));
            }
            var v = f.GetValue(null);
            if (v is IEnumerable many and not string) foreach (var o in many) Add(o); else Add(v);
        }
        if (fight && View3D.FloorChip.Width > 2) l.Add(("FloorChip", View3D.FloorChip));
        return l;
    }

    // ── what must not be ─────────────────────────────────────────────────────────────────────
    void Count(string s) => _seen[s] = _seen.GetValueOrDefault(s) + 1;

    void Find(string what, Game g, string kind = null)
    {
        kind ??= what; if (!_said.Add(kind)) return;
        _finds++; Console.WriteLine($"MONKEY FIND: {what} | frame {_frame} {Where(g)}");
        foreach (var s in _tail.TakeLast(12)) Console.WriteLine("    " + s);
    }

    static string Where(Game g) => $"{g.Phase} {g.Mode} act {g.Act} mission {g.RunState?.Mission} {g.Objective} {g.Grid?.W}x{g.Grid?.H} turn {g.Turn} sel {g.Selected?.Name} acts {g.Selected?.ActionsLeft}";

    /// After Update and the picture. False: the session is over.
    public bool After(Game g)
    {
        double ms = _clock.Elapsed.TotalMilliseconds; _clock.Restart();
        if (ms > _slowest) _slowest = ms;
        if (ms > 2500 && _frame > 5) Find($"a frame of {ms:0} ms", g, "slow frame");
        bool fight = g.Phase is Phase.PlayerTurn or Phase.EnemyTurn;
        if (_frame % 30 == 0) Count($"text {Display.UiScaleLabel}");
        Count($"phase {g.Phase}{(g.Paused ? " paused" : "")}{(g.EditingTag ? " tag" : "")}");
        if (_resumed) Compare(g);
        if (g.Phase == Phase.Barracks && !_inBarracks) _arrived = g.MonkeyState();
        if (g.Phase is not (Phase.AudioCheck or Phase.Codex)) _inBarracks = g.Phase == Phase.Barracks;      // opened from the pause menu: back from there is the same visit
        if (g.Phase == Phase.Barracks) Count("barracks " + g.MonkeyDesk());
        if (g.RunState is { Intel: < 0 }) Find($"intel {g.RunState.Intel}", g, "intel below 0");
        if (fight)
        {
            if (g.Turn != _turn)
            {
                _acts.Clear(); _stay = 0;
                if (_turn != g.Turn && g.Turn == 1) Count($"mission {g.Mode} act {g.Act} {g.Objective} {g.Grid.W}x{g.Grid.H}{(Atlas.Tall ? " tower" : "")}{(g.RunState?.Mission >= Run.MaxMissions ? " FINALE" : "")}");
                _turn = g.Turn; Count("turns");
                if (_tough && _frame < _frames) Tough(g);       // not on the last frame: nobody would look at the board again before it is saved
            }
            _stay++;
            if (g.MonkeyAnims == 0) Impossible(g);
        }
        Stuck(g, fight);
        if (_frame < _frames && !g.QuitRequested) return true;
        return false;
    }

    void Tough(Game g)
    {
        foreach (var p in g.Players) if (p.Alive && !p.Downed) { p.Hp = p.MaxHp; if (p.Weapon != null) p.Ammo = p.Weapon.Clip; }
        if (g.Turn > 10 && g.MonkeyAnims == 0 && g.Players.Where(p => p.CanAct && p.Carrying == null).ToList() is { Count: > 0 } up && P(0.6))
        {   // somebody is set down by the task: clicks alone seldom climb a tower
            var u = Any(up); var free = g.MonkeyGoals().SelectMany(t => new[] { (t.x, t.y), (t.x + 1, t.y), (t.x - 1, t.y), (t.x, t.y + 1), (t.x, t.y - 1) }).Where(t => g.Grid.IsFloor(t.Item1, t.Item2) && !g.IsOccupiedByOther(t.Item1, t.Item2, null)).ToList();
            if (free.Count > 0) { (u.X, u.Y) = Any(free); u.SyncPos(); Count("set down"); Note("set", u.Name); }
        }
        if (g.Turn > 8) foreach (var e in g.Enemies) if (e.Alive) e.Hp = Math.Max(1, e.Hp - g.Turn / 4);
    }

    void Impossible(Game g)
    {
        var at = new Dictionary<(int, int), Unit>();
        foreach (var u in g.Players.Concat(g.Enemies))
        {
            string who = $"{u.Team} {u.Name} {u.Cls}";
            if (!u.Alive) { if (u == g.Selected && g.Phase == Phase.PlayerTurn && g.Players.Any(p => p.CanAct)) Find("a dead soldier is selected", g); continue; }
            if (u.ActionsLeft < 0 || u.Hp < 0 || u.Ammo < 0 || u.Grenades < 0 || u.ChargeIn(0) < 0 || u.ChargeIn(1) < 0) Find($"{who} below 0: acts {u.ActionsLeft} hp {u.Hp} ammo {u.Ammo} nades {u.Grenades} items {u.ChargeIn(0)}/{u.ChargeIn(1)}", g, "below 0");
            if (u.Hp > u.MaxHp) Find($"{who} hp {u.Hp} of {u.MaxHp}", g, "hp above max");
            if (u.Hp <= 0 && !u.Downed) Find($"{who} stands with hp {u.Hp}", g, "stands dead");
            if (u.Downed && u.ActionsLeft > 0 && u.CanAct) Find($"{who} is down and can act", g, "down and acting");
            if (u.Weapon != null && u.Ammo > u.Weapon.Clip) Find($"{who} ammo {u.Ammo} of {u.Weapon.Clip}", g, "ammo above clip");
            if (u.CarriedBy != null) { if (u.CarriedBy.Carrying != u || !u.CarriedBy.Alive) Find($"{who} carried by somebody who does not carry", g, "carry"); continue; }
            if (u.Carrying != null && u.Carrying.CarriedBy != u) Find($"{who} carries somebody who is not carried", g, "carry");
            if (!g.Grid.InBounds(u.X, u.Y)) { Find($"{who} off the board at {u.X},{u.Y}", g, "off the board"); continue; }
            if (!g.Grid.IsFloor(u.X, u.Y)) Find($"{who} stands in {g.Grid.Tiles[u.X, u.Y]} at {u.X},{u.Y}", g, "in a wall " + u.Team);
            if (at.TryGetValue((u.X, u.Y), out var o)) Find($"{who} and {o.Team} {o.Name} {o.Cls} share {u.X},{u.Y}", g, "two on a tile"); else at[(u.X, u.Y)] = u;
            if (u.Team == Team.Player && g.Phase == Phase.PlayerTurn)
            {
                if (_acts.TryGetValue(u, out int had) && u.ActionsLeft > had) Count($"actions back: {had} to {u.ActionsLeft}, {u.Cls}");
                if (u.ActionsLeft > 4) Find($"{who} has {u.ActionsLeft} actions", g, "many actions");
                _acts[u] = u.ActionsLeft;
            }
        }
        if (Game.EnemyStallFires > 0) Find("the hostiles' turn hung: " + Game.LastEnemyStall, g, "enemy stall");
    }

    void Stuck(Game g, bool fight)
    {
        string now = $"{g.Phase}/{g.Turn}/{g.RunState?.Mission}/{(fight ? "" : g.MonkeyDesk())}/{g.RunState?.MapSeed}/{(g.Phase == Phase.EnemyTurn ? g.MonkeyAnims + ":" + g.MonkeyFoe : "")}";
        if (now != _progress) { _progress = now; _stall = 0; _insist = 0; return; }
        _stall++;
        if (g.Phase == Phase.Intro && !g.Paused && _stall > 600 && _insist == 0) _stall = 0;       // the title waits for as long as it takes
        if (_stall > 2500 && _insist == 0) { _insist = 1; Count("insisted"); }
        if (_insist > 0 && ++_insist > 1500) { Find("DEAD END: no input goes on from here", g, "dead end " + g.Phase); _insist = 0; _stall = 0; }
    }

    // ── a save has to load as what it was ────────────────────────────────────────────────────
    /// A barracks visit is saved once, as it begins (Game.EnterBarracks): what is picked in there counts from the next mission on, and a quit starts
    /// the visit again. So a session that ends in the barracks is held against how the visit began.
    /// Game.SettleForQuit can end a won mission after the last After, and then the visit begins just now: _arrived is still the one before it.
    bool _inBarracks; List<string> _arrived;
    public void End(Game g)
    {
        try { if (File.Exists(StatePath)) File.Delete(StatePath); if ((g.Phase == Phase.Barracks && _inBarracks ? _arrived : g.MonkeyState()) is { } s) File.WriteAllLines(StatePath, s); }
        catch (Exception e) { Find("the state at the end cannot be written: " + e.Message, g); }
        Report(g, "END");
    }

    void Compare(Game g)
    {
        _resumed = false; if (!File.Exists(StatePath)) return;
        var was = File.ReadAllLines(StatePath); File.Delete(StatePath);
        var now = g.MonkeyState(); Count("loaded " + was[0].Split(' ')[0]);
        if (now == null) { Find($"CONTINUE leads to no game; it was {was[0]}", g, "load"); return; }
        var off = was.Except(now).Select(s => "was " + s).Concat(now.Except(was).Select(s => "now " + s)).ToList();
        if (off.Count > 0) Find($"a save loads as something else, {off.Count} lines: {string.Join(" ; ", off.Take(24))}", g, "load");
    }

    /// Called as an exception passes through: what led to it. Always false, the crash report is Crash.Guard's.
    public bool Crashed(Exception e, Game g)
    {
        Console.WriteLine($"MONKEY CRASH: {e.GetType().Name}: {e.Message} | frame {_frame} {Where(g)}");
        Console.WriteLine(string.Join("\n", (e.StackTrace ?? "").Split('\n').Take(6)));
        foreach (var s in _tail.TakeLast(16)) Console.WriteLine("    " + s);
        Report(g, "CRASH"); return false;
    }

    void Report(Game g, string how)
    {
        Console.WriteLine($"MONKEY: {how} frames={_frame} game={_time / 60:0.0}min finds={_finds} slowest={_slowest:0}ms inputs {string.Join(" ", _inputs.Select(k => k.Key + "=" + k.Value))}");
        foreach (var (k, n) in _seen) Console.WriteLine($"  SEEN {n} {k}");
    }
}

public partial class Game
{
    // What the monkey may look at; it changes nothing here.
    internal int MonkeyAnims => _anims.Count;
    internal int MonkeyFoe => _aiIdx;

    /// Which of the barracks' desks is open, or how far a screen before a mission has got.
    internal string MonkeyDesk() => Phase != Phase.Barracks || _run == null ? "" : Relieving ? "promotions" :
        _reportOpen ? "report" : !_shopDone ? ArmoryMode ? "loadout" : "shop" : Promo is { } pr ? $"promotions {pr.Open} of {pr.All.Count}"
        : _run.BoonOffer.Count > 0 ? "boon" : EventPending ? "event" : _run.NextNodes().Count > 0 ? "map" : "cards";

    internal IEnumerable<(int x, int y)> MonkeyGoals()
    {
        if (Objective == Objective.Hack) yield return Terminal;
        foreach (var s in SabotageSites) yield return s;
        foreach (var s in EvacZone) yield return s;
        foreach (var s in HoldZone) yield return s;
        if (Vip is { Alive: true }) for (int d = 0; d < 9; d++) if (Grid.InBounds(Vip.X + d % 3 - 1, Vip.Y + d / 3 - 1)) yield return (Vip.X + d % 3 - 1, Vip.Y + d / 3 - 1);
        foreach (var p in Players) if (p.Downed) yield return (p.X, p.Y);
    }

    /// The campaign as text, one fact a line, or null when there is none to load.
    internal List<string> MonkeyState()
    {
        if (NoPersist || Mode != GameMode.Campaign || _run == null) return null;
        var l = new List<string>();
        if (Phase == Phase.EnemyTurn) return new() { $"mission {_run.Mission}", $"their turn {_turnCount}" };       // it is played again from its start
        if (Phase == Phase.PlayerTurn && _anims.Count == 0) { l.Add($"mission {_run.Mission}"); CaptureMission(true, l); l.RemoveAll(x => x.StartsWith("Selected=") || x.StartsWith("_lastPicked=")); return l; }     // who is picked is seen to again every frame
        if (Phase != Phase.Barracks) return null;
        l.Add($"barracks {_run.Mission}"); l.Add($"intel {_run.Intel}"); l.Add($"desk {MonkeyDesk().Split(' ')[0].Replace("loadout", "shop").Replace("report", "shop")}"); l.Add($"map {_run.MapSeed} at {_run.MapPos} heat {_run.HeatLevel} boons {string.Join(",", _run.ActiveBoons)}");
        foreach (var u in _run.Squad) l.Add($"{u.Name} {u.Cls} hp {u.Hp}/{u.MaxHp} xp {u.Xp} rank {u.Rank} {u.Weapon?.Kind} ups {string.Join(",", u.Ups)} gear {u.UtilGear[0]},{u.UtilGear[1]} scars {string.Join(",", u.Scars)} tag {u.CustomTag}");
        return l;
    }
}
