using System;
using System.IO;

namespace Sightline;

/// THE MISSION SNAPSHOT — `mission.sav` beside save.json: the fight as it stood after the last
/// order. save.json stays what it was, the run at the start of the mission, and is still the save: the
/// snapshot names the save.json it belongs to by hash, so one that is damaged, truncated, from another
/// build or from another mission is simply not used and CONTINUE starts the mission over.
///
/// Written by the game alone: as a turn begins, after every order that has played out, and when the turn
/// has been ended. There is one file and no way to ask for one. The dice are in it, so the same orders give
/// the same results, and an ended turn stays ended (docs/DESIGN.md §5.1).
public static class MissionSave
{
    /// Set by the real launch only. Off in every harness path and self-test that does not ask for it.
    public static bool Enabled;

    public const int Version = 1;
    const uint Magic = 0x534D4C53;   // "SLMS"
    public const int Head = 4 + 4 + 8 + 8 + 4 + 4 + 1 + 4, Tail = 32;

    public static string PathPublic => Path.Combine(SaveGame.ConfigDir, "mission.sav");

    public readonly record struct Info(int Mission, int Turn, bool EnemyPhase);

    static ulong RunHash() => MissionCodec.Hash(File.ReadAllBytes(SaveGame.SavePathPublic));

    /// `payload` with its header and checksum.
    public static byte[] Pack(byte[] payload, Info at, ulong run, int version = Version)
    {
        var b = new byte[Head + payload.Length + Tail];
        using var w = new BinaryWriter(new MemoryStream(b));
        w.Write(Magic); w.Write(version); w.Write(MissionState.Shape); w.Write(run);
        w.Write(at.Mission); w.Write(at.Turn); w.Write(at.EnemyPhase); w.Write(payload.Length); w.Write(payload);
        w.Write(System.Security.Cryptography.SHA256.HashData(b.AsSpan(0, Head + payload.Length)));
        return b;
    }

    /// Null when `b` is a snapshot this build can use for the run hashed `run`, else what is wrong.
    public static string Check(byte[] b, ulong run, out Info at)
    {
        at = default;
        if (b.Length < Head + Tail) return "truncated";
        using var r = new BinaryReader(new MemoryStream(b));
        if (r.ReadUInt32() != Magic) return "not a snapshot";
        int v = r.ReadInt32(); if (v != Version) return "version " + v;
        if (r.ReadUInt64() != MissionState.Shape) return "another build's";
        if (r.ReadUInt64() != run) return "another run's";
        var info = new Info(r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());
        if (r.ReadInt32() != b.Length - Head - Tail) return "truncated";
        if (!System.Security.Cryptography.SHA256.HashData(b.AsSpan(0, b.Length - Tail)).AsSpan().SequenceEqual(b.AsSpan(b.Length - Tail))) return "damaged";
        at = info; return null;
    }

    /// Best effort, like every save: a full disk costs the snapshot, never the game.
    public static void Write(byte[] payload, Info at)
    {
        if (!Enabled) return;
        try { SaveGame.WriteAtomic(PathPublic, Pack(payload, at, RunHash())); }
        catch { }
        _peekKey = default;
    }

    /// Called by every write and delete of save.json: what was fought before it is over.
    public static void Drop()
    {
        if (!Enabled) return;
        try { if (File.Exists(PathPublic)) File.Delete(PathPublic); } catch { }
        _peekKey = default;
    }

    /// The payload of a usable snapshot, or null.
    public static MissionCodec.Dec Open()
    {
        if (!Enabled) return null;
        try
        {
            if (!File.Exists(PathPublic)) return null;
            var b = File.ReadAllBytes(PathPublic);
            return Check(b, RunHash(), out _) == null ? new MissionCodec.Dec(b, Head, b.Length - Head - Tail) : null;
        }
        catch { return null; }
    }

    static (long, long, long, long) _peekKey; static Info? _peek;
    /// Where CONTINUE would resume, or null for the start of the mission. The menu asks every frame.
    public static Info? Peek()
    {
        if (!Enabled) return null;
        try
        {
            var a = new FileInfo(PathPublic); var s = new FileInfo(SaveGame.SavePathPublic);
            if (!a.Exists || !s.Exists) return null;
            var key = (a.LastWriteTimeUtc.Ticks, a.Length, s.LastWriteTimeUtc.Ticks, s.Length);
            if (key == _peekKey) return _peek;
            _peek = Check(File.ReadAllBytes(PathPublic), RunHash(), out var at) == null ? at : null;
            _peekKey = key;
            return _peek;
        }
        catch { return null; }
    }
}
