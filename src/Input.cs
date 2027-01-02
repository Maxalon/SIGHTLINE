using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Sightline;

/// THE ONE PLACE that asks raylib about the mouse, the keyboard and the clock. In play every member is raylib's own answer.
/// `Feed` is set by SIGHTLINE_MONKEY (src/Monkey.cs) and by nothing else: then a whole session's input comes from there and can be
/// played again. New code asks here, not raylib: what goes past it, the monkey never presses (scripts/monkey.sh refuses to start).
public static class Inp
{
    /// One frame of input. Positions are in the authored 1280x800, as GetMousePosition gives them.
    public sealed class Frame
    {
        public readonly HashSet<KeyboardKey> Pressed = new(), Down = new();
        public readonly HashSet<MouseButton> Clicked = new(), Held = new();
        public readonly Queue<int> Keys = new(), Chars = new();
        public Vector2 Mouse, Delta; public float Wheel, Dt; public double Time;
    }
    public static Frame Feed;
    /// One press that came while something was playing, for the one call that carries it out (src/Game.OrderAhead.cs).
    public static (KeyboardKey? Key, Vector2? Click)? Late;

    public static bool IsKeyPressed(KeyboardKey k) => Late is { Key: { } late } && late == k || (Feed != null ? Feed.Pressed.Contains(k) : (bool)Raylib.IsKeyPressed(k));
    public static bool IsKeyPressedRepeat(KeyboardKey k) => Feed == null && Raylib.IsKeyPressedRepeat(k);
    public static bool IsKeyDown(KeyboardKey k) => Feed != null ? Feed.Down.Contains(k) : Raylib.IsKeyDown(k);
    public static int GetKeyPressed() => Feed == null ? Raylib.GetKeyPressed() : Feed.Keys.Count > 0 ? Feed.Keys.Dequeue() : 0;
    public static int GetCharPressed() => Feed == null ? Raylib.GetCharPressed() : Feed.Chars.Count > 0 ? Feed.Chars.Dequeue() : 0;
    public static bool IsMouseButtonPressed(MouseButton b) => Late is { Click: not null } && b == MouseButton.Left || (Feed != null ? Feed.Clicked.Contains(b) : (bool)Raylib.IsMouseButtonPressed(b));
    public static bool IsMouseButtonDown(MouseButton b) => Feed != null ? Feed.Held.Contains(b) : Raylib.IsMouseButtonDown(b);
    public static Vector2 GetMousePosition() => Late?.Click ?? Feed?.Mouse ?? Raylib.GetMousePosition();
    public static Vector2 GetMouseDelta() => Feed?.Delta ?? Raylib.GetMouseDelta();
    public static float GetMouseWheelMove() => Feed?.Wheel ?? Raylib.GetMouseWheelMove();
    public static double GetTime() => Feed?.Time ?? Raylib.GetTime();
    public static float GetFrameTime() => Feed?.Dt ?? Raylib.GetFrameTime();
}
