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
    bool _actionDue;        // something has played out in the player's turn since the last write
    int _savedDeed;         // the squad as it was written: catches the orders that play no animation
    bool _resuming;         // SetupMission is only the canvas for a snapshot: write nothing

    MissionSave.Info CheckpointInfo => new(_run.Mission, _turnCount, Phase == Phase.EnemyTurn);

    /// What an order costs or changes, in one number of this process.
    int Deed()
    {
        var h = new HashCode();
        foreach (var u in Players)
        { h.Add(u.X); h.Add(u.Y); h.Add(u.Hp); h.Add(u.ActionsLeft); h.Add(u.Ammo); h.Add(u.Grenades); h.Add(u.ChargeIn(0)); h.Add(u.ChargeIn(1)); h.Add(u.Carrying != null); h.Add(u.AbilityCd); h.Add(u.Hunkered); h.Add(u.OnOverwatch); h.Add(u.VerbCd); h.Add(u.CapUsed); h.Add(u.Fury); h.Add(u.Shadowed); h.Add(u.ExtraReacts); h.Add(u.DugIn); }
        h.Add(Aboard.Count); h.Add(HackProgress); h.Add(SabotageBlown.Count);
        return h.ToHashCode();
    }
    /// An order of the player's has been carried out and is not on disk yet: it cannot be taken back by quitting.
    bool DeedDue => Phase == Phase.PlayerTurn && (_actionDue || Deed() != _savedDeed);

    /// From Update, with the animation queue empty and before anybody acts.
    void CheckpointIfDue()
    {
        if (NoPersist && !_checkpointDue) return;
        if (Phase != Phase.PlayerTurn && Phase != Phase.EnemyTurn || !_checkpointDue && !DeedDue) return;
        MarkWritten();
        if (NoPersist || Mode != GameMode.Campaign || !MissionSave.Enabled) return;
        try { MissionSave.Write(CaptureMission(), CheckpointInfo); }
        catch (Exception e) { Console.Error.WriteLine("MISSION SAVE: " + e.Message); }   // CONTINUE starts the mission over
    }

    void MarkWritten() { _checkpointDue = _actionDue = false; _savedDeed = Deed(); }

    /// The window is closing: let what is in flight land, so the shot that was just fired counts.
    public void SettleForQuit()
    {
        if (NoPersist || Mode != GameMode.Campaign || !MissionSave.Enabled) return;
        try
        {
            if (Ending != null) CloseEnding();        // what was decided counts
            if (Relieving) ReliefGoes();
            if (Phase == Phase.Codex) ExitCodex(); else if (Phase == Phase.AudioCheck) ExitAudition();
            for (int i = 0; i < 3600 && _anims.Count > 0 && Phase is Phase.PlayerTurn or Phase.EnemyTurn; i++) { _paused = false; Update(1f / 60f); View3D.Observe(this); }     // no frame is drawn any more, but who walks still sees
            if (_anims.Count == 0) { if (Phase == Phase.PlayerTurn) _checkpointDue = true; CheckpointIfDue(); }     // the last frame's look came after the last write
        }
        catch (Exception e) { Console.Error.WriteLine("MISSION SAVE: " + e.Message); }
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
        if (Hvt?.Name.StartsWith("HVT-") == true) Hvt.Name = TargetMark + Bare(Hvt.Name);       // written before the word was TARGET everywhere
        _anims.Clear();
        Arming = null; MoveCost = null; _cameFrom = null; Threat = null; _threatSig = 0; _lastSig = -1;
        PathPreview?.Clear();
        Biome = Biome.For(_run.Mission, _run.MapSeed);
        if (Vision.Enabled && Vision.Tile == null) Vision.Reset(Grid);
        View3D.FrameOnSquad(Grid, Players, View3D.Toward(this));
        MarkWritten();              // the file on disk is this moment
    }

    /// What the menu prints on CONTINUE.
    public static string ResumeLabel(MissionSave.Info? at, int mission, bool barracks) =>
        barracks ? $"AFTER MISSION {mission}" : at is { } a ? $"MISSION {a.Mission}, TURN {a.Turn}" : $"MISSION {mission}, START";
}
