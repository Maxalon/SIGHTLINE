using System;
using System.Collections.Generic;
using System.Linq;

namespace Sightline;

// The mission snapshot's half of Game: when it is taken and how it is put back. CAMPAIGN only: LAST
// STAND, SKIRMISH, DAILY and TRAINING write no save at all, as before.
public partial class Game
{
    internal static Type PodMindType => typeof(PodMind);
    internal static Type BeatType => typeof(Beat);

    bool _checkpointDue;    // a turn has begun or ended; written as soon as the board has settled
    bool _resuming;         // SetupMission is only the canvas for a snapshot: write nothing

    MissionSave.Info CheckpointInfo => new(_run.Mission, _turnCount, Phase == Phase.EnemyTurn);

    /// From Update, with the animation queue empty and before anybody acts.
    void CheckpointIfDue()
    {
        if (!_checkpointDue || (Phase != Phase.PlayerTurn && Phase != Phase.EnemyTurn)) return;
        _checkpointDue = false;
        if (NoPersist || Mode != GameMode.Campaign || !MissionSave.Enabled) return;
        try { MissionSave.Write(CaptureMission(), CheckpointInfo); }
        catch (Exception e) { Console.Error.WriteLine("MISSION SAVE: " + e.Message); }   // CONTINUE starts the mission over
    }

    /// Everything MissionState lists, as bytes. `rules` leaves the cosmetic fields out.
    internal byte[] CaptureMission(bool rules = false, List<string> trace = null)
    {
        if (_anims.Count > 0) throw new InvalidOperationException("a snapshot needs a settled board");
        var e = new MissionCodec.Enc { RulesOnly = rules, Trace = trace };
        foreach (var f in MissionState.Fields(typeof(Game)))
        {
            if (rules && MissionState.IsCosmetic(f)) continue;
            e.Path = f.Name; MissionCodec.For(f.FieldType).Write(e, f.GetValue(this));
        }
        foreach (var f in MissionState.StaticFields())
        {
            if (rules && MissionState.IsCosmetic(f)) continue;
            e.Path = f.DeclaringType.Name + "." + f.Name; MissionCodec.For(f.FieldType).Write(e, f.GetValue(null));
        }
        e.W.Flush();
        return e.Mem.ToArray();
    }

    /// Read a whole snapshot without touching anything, or null if it does not read to its last byte.
    static List<(System.Reflection.FieldInfo F, object V)> DecodeMission(MissionCodec.Dec d)
    {
        if (d == null) return null;
        try
        {
            var all = new List<(System.Reflection.FieldInfo, object)>();
            foreach (var f in MissionState.Fields(typeof(Game)).Concat(MissionState.StaticFields()))
                all.Add((f, MissionCodec.For(f.FieldType).Read(d)));
            return d.R.BaseStream.Position == d.R.BaseStream.Length ? all : null;
        }
        catch { return null; }
    }

    void RestoreMission(List<(System.Reflection.FieldInfo F, object V)> snap, int mission)
    {
        _resuming = true;
        try { SetupMission(mission); } finally { _resuming = false; }
        ApplyMission(snap);
    }

    /// Lay a decoded snapshot over a game that SetupMission has just prepared.
    void ApplyMission(List<(System.Reflection.FieldInfo F, object V)> all)
    {
        foreach (var (f, v) in all)
            if (f.IsStatic && f.IsInitOnly) MissionCodec.For(f.FieldType).Fill(f.GetValue(null), v);
            else f.SetValue(f.IsStatic ? null : this, v);
        _anims.Clear();
        MoveCost = null; _cameFrom = null; Threat = null; _threatSig = 0; _lastSig = -1;
        PathPreview?.Clear();
        Biome = Biome.For(_run.Mission, _run.MapSeed);
        if (Vision.Enabled && Vision.Tile == null) Vision.Reset(Grid);
        View3D.FrameOnSquad(Grid, Players, View3D.Toward(this));
        _checkpointDue = false;     // the file on disk is this moment
    }

    /// What the menu prints on CONTINUE.
    public static string ResumeLabel(MissionSave.Info? at, int mission, bool barracks) =>
        barracks ? $"AFTER MISSION {mission}" : at is { } a ? $"MISSION {a.Mission}, TURN {a.Turn}" : $"MISSION {mission}, START";
}
