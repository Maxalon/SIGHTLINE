using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.Json;

namespace Sightline;

/// Run persistence: serialise the campaign Run (squad incl. perks/weapon/rank +
/// mission number + the active deployment card) to the OS user-data dir, NOT the
/// repo. A run is checkpointed at the start of each mission; CONTINUE on the intro
/// reloads it and resumes that mission from its start. The save is deleted when a
/// run ends (win or wipe). Compact DTOs keep only persistent fields; transient
/// per-mission state (ammo/grenades/ability/position) is rebuilt by Mission.Build.
public static partial class SaveGame
{
    // SpecialFolder.ApplicationData resolves to $XDG_CONFIG_HOME (when set AND the directory
    // already exists) else $HOME/.config on Linux -- so the real save dir is
    // ~/.config/Sightline (Linux) / %AppData%\\Sightline (Windows) / ~/Library/Application Support/Sightline (mac).
    // NOT ~/.local/share -- that is LocalApplicationData, which this game does not use.
    // Edge case worth knowing: GetFolderPath uses SpecialFolderOption.None, which returns "" when
    // the resolved directory does not exist yet. Path.Combine("", "Sightline") would then be a
    // RELATIVE dir next to the process CWD, scattering saves per-launch-directory -- so fall back
    // to $HOME/.config/Sightline (which Save/WriteMetaDto create on demand) when that happens.
    static string Dir
    {
        get
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(root))
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (string.IsNullOrEmpty(home)) home = Environment.GetEnvironmentVariable("HOME") ?? ".";
                root = Path.Combine(home, ".config");
            }
            return Path.Combine(root, "Sightline");
        }
    }
    /// The one config directory this game writes to, with the empty-ApplicationData fallback
    /// above already applied. Public so `Display` can share the guard instead of re-deriving the
    /// path (R1 review: it re-derived it WITHOUT the fallback and could write a relative path).
    public static string ConfigDir => Dir;
    static string FilePath => Path.Combine(Dir, "save.json");
    static string MetaPath => Path.Combine(Dir, "meta.json");

    /// Save-format schema version stamped into every file this build writes (RunDto/MetaDto
    /// .SchemaVersion). Files written before the field existed read back as 0. Bump this in the
    /// same commit as any change that DEFAULTS CANNOT RESCUE -- a field whose type or meaning
    /// changed -- and branch on the stored value in FromDto / LoadMetaDto. Purely additive fields
    /// still need no bump: they default inert on their own.
    public const int CurrentSchema = 3;
    /// What a run or a profile that knows only act 1 is stamped with, so an older build still takes it. An act 2 run (and a
    /// profile that holds acts) is stamped 3: an older build refuses that run instead of playing it as act 1.
    const int Act1Schema = 2;

    // Serialization goes through a SOURCE-GENERATED context, not reflection. Reflection-based
    // System.Text.Json needs type metadata that `dotnet publish -p:PublishTrimmed=true` strips:
    // the game booted, played and finished a whole campaign on a trimmed build while silently
    // losing every save and the entire cross-run meta profile (measured -- SAVETEST and METATEST
    // both failed against the trimmed binary). The generator emits the (de)serializers at compile
    // time, so the trimmer can see them and a trimmed build persists correctly. Keep every new DTO
    // reachable from one of the [JsonSerializable] roots below.
    [System.Text.Json.Serialization.JsonSourceGenerationOptions(IncludeFields = true, WriteIndented = true)]
    [System.Text.Json.Serialization.JsonSerializable(typeof(RunDto))]
    [System.Text.Json.Serialization.JsonSerializable(typeof(MetaDto))]
    internal partial class SaveJson : System.Text.Json.Serialization.JsonSerializerContext { }

    // D2: the intro polls Exists EVERY FRAME (Hud draws CONTINUE off it), so it cannot re-parse
    // save.json each time -- memoise the verdict against the file's (write-time, length) so an
    // external edit still forces a re-validation. Cleared implicitly when the file goes away.
    static long _existsTicks = -1, _existsLen = -1;
    static bool _existsVerdict;
    static int _atMission; static bool _atBarracks; static int _atAct;
    /// Where CONTINUE resumes, for the menu; null with no save. Reads what `Exists` last found.
    public static string ResumeLine =>
        ExistsPin == true ? Game.ResumeLabel(new MissionSave.Info(10, 12, true), 10, false)     // the widest one
        : Exists ? Game.ResumeLabel(MissionSave.Peek(), _atMission, _atBarracks) : null;

    /// The act CONTINUE goes back to; 0 with no save.
    public static int ResumeAct => ExistsPin == true ? 1 : Exists ? _atAct : 0;

    /// Drop the memoised Exists verdict. Called after every write/delete of save.json so a rewrite
    /// that happens to land the same (write-time, length) as the previous file can never be judged
    /// by the stale answer.
    static void InvalidateExistsCache() { _existsTicks = _existsLen = -1; }

    /// HARNESS ONLY. A self-test that hand-writes a save.json behind Save()'s back has to drop the
    /// memoised verdict itself, or `Exists` answers about the file it replaced. (P13's legacy-save
    /// fixtures are the only callers.)
    public static void InvalidateExistsCachePublic() => InvalidateExistsCache();

    /// True only when a save exists AND is structurally usable. A structurally-VALID-but-empty
    /// save ({}, null, or one whose Squad key was renamed) used to leave CONTINUE drawn forever
    /// over a run that could never load; validating here routes it through Load's stash-and-remove
    /// so the offer disappears on its own and the bytes survive as save.json.bak.
    public static bool Exists
    {
        get
        {
            if (ExistsPin.HasValue) return ExistsPin.Value;
            try
            {
                var fi = new FileInfo(FilePath);
                if (!fi.Exists) { _existsTicks = _existsLen = -1; return _existsVerdict = false; }
                long ticks = fi.LastWriteTimeUtc.Ticks, len = fi.Length;
                if (ticks == _existsTicks && len == _existsLen) return _existsVerdict;
                _existsTicks = ticks; _existsLen = len;
                var run = Load();
                (_atMission, _atBarracks, _atAct) = run == null ? (0, false, 0) : (run.Mission, run.AtBarracks, run.Act);
                return _existsVerdict = run != null;
            }
            catch { return false; }
        }
    }

    /// THE FRONT DOOR — harness-only PIN for `Exists`. The intro draws CONTINUE RUN off this
    /// predicate, so a self-test that wants to audit the menu WITH and WITHOUT a save had two
    /// choices: write a real save.json into the player-data directory (what the SIGHTLINE_INTRO
    /// screenshot does, behind a stash) or lie to the one reader. This is the lie, and it reaches
    /// nothing on disk: Load/Save/Delete ignore it, `ActIntro("continue")` still has to Load. Null
    /// in every normal run; SETTINGSTEST and FITTEST set it and restore null in their finally.
    public static bool? ExistsPin;

    /// Test-only path exposure (MODETEST abandon leg preserves/restores any real save.json,
    /// mirroring MetaPathPublic). Not used by gameplay code.
    public static string SavePathPublic => FilePath;

    /// C6 SHIPS LIKE A PRODUCT — THE ONE WRITER for every file in the player-data directory.
    ///
    /// Serialise to a sibling `.tmp`, then rename over the target. `File.Move(overwrite: true)` is
    /// rename(2) on the same volume, which is ATOMIC: a reader (or a crash, or a kill -9, or a
    /// disk that fills mid-write) sees either the complete old file or the complete new one, never
    /// a torn one. A bare `File.WriteAllText(target, ...)` truncates the target's own inode FIRST
    /// and then streams into it, so the window between those two acts is a window in which the
    /// player's file is destroyed and not yet replaced.
    ///
    /// save.json and meta.json have written this way since W5. **display.json did not** — it was a
    /// single bare WriteAllText, and it is the most frequently written of the three (every volume
    /// drag, every toggle, every tip dismissed). C6 routed all three through here so the property
    /// docs/DISTRIBUTION.md §5 asserts for the whole directory is true of the whole directory.
    /// SIGHTLINE_SHIPTEST proves it by mechanism, not by inspection: it holds an open handle on the
    /// target across a save and asserts the handle still sees the OLD bytes (a rename swapped the
    /// inode). A truncate-in-place writer fails that leg.
    ///
    /// Also sweeps a stale `.tmp` on failure: DISTRIBUTION.md says `*.json.tmp` "should never
    /// persist", and before this an exception between the write and the rename left one forever.
    /// C6 REVIEW FIX (T4) — THE SELF-TEST STASH, made survivable.
    ///
    /// SAVETEST's meta block held the player's profile in a LOCAL STRING while it deleted the real
    /// file, so a kill -9 between the delete and the finally lost the profile outright. C6's own
    /// hermeticity fix made that window WORSE, not better: before it, the file was left in place
    /// and merely mutated; after it, the file was absent. Trading "polluted" for "gone" is not an
    /// improvement, and doing it in the wave whose whole thesis is "the player's data survives a
    /// crash" is worse than doing it anywhere else.
    ///
    /// So the stash is a REAL FILE, moved aside by rename rather than deleted, and moved back the
    /// same way. A process killed mid-test leaves the profile at `<name>.selftest-stash`, whole and
    /// recoverable by hand, instead of leaving nothing at all. Both directions are rename(2), so
    /// neither the stash nor the restore can tear a file.
    internal static string StashAside(string path)
    {
        string stash = path + ".selftest-stash";
        try
        {
            if (!File.Exists(path)) { try { if (File.Exists(stash)) File.Delete(stash); } catch { } return null; }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.Move(path, stash, overwrite: true);       // rename: the bytes are never in flight
            return stash;
        }
        catch { return null; }
    }

    /// Undo StashAside. `text` is the belt-and-braces in-memory copy the caller already had: if the
    /// stash file is gone (someone deleted it, or StashAside failed) we still put the bytes back —
    /// through WriteAtomic, because a restore that truncates the target in place is the exact
    /// pattern this wave exists to condemn.
    internal static void UnstashAside(string path, string stash, string text)
    {
        try
        {
            if (stash != null && File.Exists(stash)) { File.Move(stash, path, overwrite: true); return; }
            if (text != null) WriteAtomic(path, text);
            else if (File.Exists(path)) File.Delete(path);
        }
        catch { }
    }

    // ---- P13: THE ONE STASH EVERY SELF-TEST USES ------------------------------------------
    // C6 built StashAside/UnstashAside/WriteAtomic and routed SAVETEST's meta block through them.
    // SEVEN OTHER self-tests never got the memo and kept the pattern C6 removed:
    //
    //     try { had = File.Exists(p); if (had) stash = File.ReadAllText(p); } catch { }
    //     ...
    //     if (had) File.WriteAllText(p, stash);          // <- the bug
    //
    // Two things are wrong with that last line, and the second one destroys data.
    //   (1) WriteAllText TRUNCATES IN PLACE. A crash between the truncate and the write leaves the
    //       player a half-written display.json / save.json / meta.json — the exact tear
    //       docs/DISTRIBUTION.md §5 promises cannot happen, reintroduced by the tests that police it.
    //   (2) THE `catch { }` AND THE `if (had)` DISAGREE. If Exists() succeeds and ReadAllText then
    //       throws (a permission flip, an IO error, another agent renaming the file mid-sweep — this
    //       repo runs several agents against one container by design), `had` is TRUE and `stash` is
    //       NULL. File.WriteAllText(path, null) does not throw and does not no-op: StreamWriter
    //       opens the file with truncation and writes nothing. THE PLAYER'S FILE BECOMES ZERO BYTES.
    //       A self-test that can zero the settings file is worse than any bug it was written to catch.
    //
    // So every self-test now moves the file aside by rename and moves it back by rename, with the
    // in-memory copy as belt-and-braces only. A rename cannot tear, cannot truncate, and cannot be
    // fed a null. A process killed mid-test leaves <name>.selftest-stash, whole (CLAUDE.md says how
    // to put it back). It is also HERMETIC in a way the old pattern was not: the test starts with
    // the file ABSENT, so it cannot silently read the maintainer's own profile — the class of defect
    // C6 found when SAVETEST failed on any machine whose profile owned MetaUnlock ordinal 1.
    internal struct FileStash
    {
        internal string Path;    // the player-data file that was moved aside
        internal string Stash;   // <path>.selftest-stash, or null if there was nothing to move
        internal string Text;    // belt-and-braces in-memory copy; may be null if the read failed
        internal bool Had;       // did the file exist when we started?
    }

    /// Move a player-data file aside for the duration of a self-test. Always paired with
    /// RestoreForSelfTest in a `finally`.
    internal static FileStash StashForSelfTest(string path)
    {
        var s = new FileStash { Path = path };
        try { s.Had = File.Exists(path); } catch { }
        if (s.Had && !SelfTestReadFailPin)
            try { s.Text = File.ReadAllText(path); } catch { }
        s.Stash = StashAside(path);
        return s;
    }

    /// Put it back exactly as it was — by rename where the stash survives, by an ATOMIC write from
    /// the in-memory copy where it does not, and by deleting whatever the test left behind when
    /// there was no file to begin with.
    internal static void RestoreForSelfTest(FileStash s)
    {
        if (s.Path == null) return;
        if (!s.Had)
        {
            try { if (s.Stash != null && File.Exists(s.Stash)) File.Delete(s.Stash); } catch { }
            try { if (File.Exists(s.Path)) File.Delete(s.Path); } catch { }
            return;
        }
        UnstashAside(s.Path, s.Stash, s.Text);
    }

    /// HARNESS ONLY. Forces StashForSelfTest's in-memory read to come back null, reproducing the
    /// "Exists() said yes, ReadAllText() then threw" state that used to reach
    /// File.WriteAllText(path, null) and zero the player's file. SIGHTLINE_SETTINGSTEST sets it for
    /// one leg and clears it in a finally; nothing else in the project may set it.
    internal static bool SelfTestReadFailPin = false;

    /// HARNESS ONLY: `WriteAtomic` for the self-tests that live outside this file and restore a
    /// player-data file by hand. Same contract — .tmp then rename, never a truncate in place.
    public static void WriteAtomicPublic(string path, string text) => WriteAtomic(path, text);

    internal static void WriteAtomic(string path, string text) => WriteAtomic(path, new System.Text.UTF8Encoding(false).GetBytes(text));

    internal static void WriteAtomic(string path, byte[] bytes)
    {
        string tmp = path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(tmp, bytes);
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // Never let a failed save take the game down — and never leave the corpse behind.
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            throw;
        }
    }

    public static void Delete()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { /* best effort */ }
        MissionSave.Drop();
        InvalidateExistsCache();
    }

    public static void Save(Run run)
    {
        if (run == null) return;
        try
        {
            // Atomic write (WriteAtomic: .tmp then rename), so a crash or torn write mid-save
            // can never leave a half-written save.json behind.
            WriteAtomic(FilePath, JsonSerializer.Serialize(ToDto(run), SaveJson.Default.RunDto));
            MissionSave.Drop();
            InvalidateExistsCache();
        }
        catch { /* a failed save must never crash the game */ }
    }

    /// Set when Load retired a healthy save written under another run length or by a newer version; the menu's caption line
    /// shows it until the player starts something. Null otherwise. Never persisted: the save is moved
    /// aside in the same step, so the next launch has nothing to report.
    public static string RetiredSaveNotice;

    /// Load the saved run, or null if there is none / it is unreadable (an unreadable
    /// file is moved aside to save.json.bak — evidence preserved, and the intro stops
    /// offering a broken CONTINUE because save.json itself is gone).
    public static Run Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            var dto = JsonSerializer.Deserialize(File.ReadAllText(FilePath), SaveJson.Default.RunDto);
            // D2: "parses fine but is unusable" is corruption too. `null`, `{}`, or a save whose
            // Squad key was renamed/emptied deserializes WITHOUT throwing, so this used to return
            // null and leave the file in place -- Game.ContinueRun refused it (empty squad) while
            // Hud kept drawing CONTINUE off SaveGame.Exists, giving a button that did nothing,
            // forever, with no banner and no stash. Route it through the same recovery path as an
            // unparseable file: the squad is the one field a resumable run cannot do without.
            // C5 REVIEW FIX (B2): PRUNE NULLS BEFORE THE USABILITY VERDICT, not after.
            // D2's guard counts DTO ELEMENTS, not soldiers. C5's first pass fixed the crash by
            // dropping nulls inside FromDto — which moved the drop to the WRONG SIDE of this
            // check: `"Squad":[null]` passed it (Count == 1), FromDto returned a Run with an EMPTY
            // squad, Load returned non-null so nothing was stashed, `SaveGame.Exists` stayed true,
            // and the intro kept drawing a CONTINUE RUN button that ContinueRun then refused —
            // verbatim the D2 defect this guard exists to prevent ("a button that did nothing,
            // forever, with no banner and no stash"). Pruning here means the count below is a
            // count of SOLDIERS, which is what the check always meant.
            if (dto != null && dto.Squad != null) dto.Squad.RemoveAll(u => u == null);
            if (dto == null || dto.Squad == null || dto.Squad.Count == 0) { StashCorruptSave(); return null; }
            // R2 (LOW-2): SchemaVersion was WRITTEN and self-tested but never READ, so a file
            // stamped 999 loaded silently — the one thing the field exists to prevent. We cannot
            // know what a FUTURE build meant by its fields, so refuse it rather than misread it;
            // the stash keeps the file so a newer build can still load it. Older files (0 = written
            // before the field, or any version up to ours) still load: every change so far has been
            // additive, which is exactly what CurrentSchema's contract says a bump is NOT for.
            if (dto.SchemaVersion > CurrentSchema || dto.Act != 0 && !Acts.Known(dto.Act))
            {
                RetiredSaveNotice = "YOUR SAVED CAMPAIGN COMES FROM A NEWER VERSION OF THE GAME (KEPT AS save.json.bak)";
                StashCorruptSave(); return null;
            }
            int savedLength = dto.RunLength > 0 ? dto.RunLength : 6;
            if (savedLength != Run.MaxMissions)   // C1
            {
                // the file is moved aside below, so this is the only moment that knows a run was lost
                RetiredSaveNotice = $"YOUR SAVED {savedLength}-MISSION CAMPAIGN CANNOT CONTINUE - A RUN IS NOW {Run.MaxMissions} MISSIONS (KEPT AS save.json.bak)";
                StashCorruptSave();
                return null;
            }
            return FromDto(dto);
        }
        catch
        {
            StashCorruptSave();
            return null;
        }
    }

    /// Move an unusable save.json aside to save.json.bak: evidence preserved, and the intro stops
    /// offering a CONTINUE that cannot work (Exists goes false once the file is gone). Recovery I/O
    /// must never crash -- we are already inside a failure path.
    static void StashCorruptSave()
    {
        try { if (File.Exists(FilePath)) File.Move(FilePath, FilePath + ".bak", overwrite: true); }
        catch { }
        InvalidateExistsCache();
    }

    // ---- meta persistence (Heat/Ascension unlock) ----
    // The max-unlocked Heat is META: it survives run end (unlike save.json, which is deleted
    // when a run ends). Stored in its own tiny meta.json. Gated by Game.NoPersist at the call
    // sites exactly like the run save, so the harness never touches disk.
    // meta.json carries several independent fields (MaxHeat, LossStreak). Always read-modify-write
    // the whole DTO so saving one field never clobbers another. Missing fields default to 0, so an
    // old meta.json (heat-only) still loads — append-only and forward-compatible.
    // Set once a corrupt meta.json has been stashed to meta.json.bak this session, so a
    // later corrupt read can never overwrite that evidence with a fresher corpse.
    static bool _metaEvidenceStashed;

    static MetaDto LoadMetaDto()
    {
        try
        {
            if (File.Exists(MetaPath))
            {
                var dto = JsonSerializer.Deserialize(File.ReadAllText(MetaPath), SaveJson.Default.MetaDto) ?? new MetaDto();
                // W9 THE REPAIR — the meta SchemaVersion POLICY, made EXPLICIT (it was an accident:
                // WriteMetaDto stamped the field, SAVETEST asserted the stamp, and nothing ever read
                // it back). meta.json is deliberately FORWARD-TOLERANT, the OPPOSITE of Load's
                // refuse-and-stash for save.json, and that asymmetry is the decision:
                //   * a run save is ONE campaign; meta.json is EVERY campaign — salvage, unlocks,
                //     achievements, the veteran reserve, the hall of fame, the heat ceiling. Refusing
                //     it would hand a player who merely downgrades a build a BLANK CAREER, which is a
                //     far worse outcome than misreading one field.
                //   * every MetaDto field is APPEND-ONLY and defaults inert, so an older build reads
                //     its own fields correctly and simply cannot see newer ones. MaxHeat is clamped on
                //     read (LoadMetaHeat), unlock ordinals are membership-tested, and the sanitiser
                //     below drops anything structurally unusable.
                // The one REAL cost of reading it is the WRITE-BACK: this build's DTO cannot round-trip
                // fields it does not know about, so the first read-modify-write silently drops them.
                // So stash an untouched copy to meta.json.bak (once per session, sharing the corrupt
                // path's guard) BEFORE that can happen — the newer build can still recover its profile.
                if (dto.SchemaVersion > CurrentSchema) StashFutureMeta();
                return SanitiseMeta(dto);
            }
        }
        catch
        {
            // Never destroy evidence: an unreadable meta.json used to yield a fresh
            // MetaDto whose next read-modify-write silently overwrote the whole profile
            // (veterans, salvage, achievements, hall of fame). Stash the corrupt bytes as
            // meta.json.bak first (overwriting a stale .bak from an older session, but
            // never one stashed earlier THIS session). Recovery I/O must never crash —
            // swallow its own failures too.
            try
            {
                if (!_metaEvidenceStashed && File.Exists(MetaPath))
                {
                    File.Copy(MetaPath, MetaPath + ".bak", true);
                    _metaEvidenceStashed = true;
                }
            }
            catch { }
        }
        return new MetaDto();
    }

    /// W9 THE REPAIR — "parses fine but is unusable is corruption too", for the PROFILE.
    /// SaveGame.Load has applied exactly that rule to save.json since D2 (see the guard above the
    /// SchemaVersion check); meta.json — the ONE file holding all permanent progress — had no
    /// analogue, so three hand-edit / disk-damage shapes each killed the game with an UNHANDLED
    /// exception on its own primary entry button, with no stash and no in-game recovery:
    ///   {"Veterans":[null]}                 -> NRE in FromUnitDto, on NEW CAMPAIGN
    ///   {"Veterans":[{"Cls":null,...}]}     -> ArgumentNullException on a Dictionary key in
    ///                                          Run.GenerateDraftPool, on NEW CAMPAIGN
    ///   {"Legends":[null]}                  -> NRE in Hud.AchProgress, in the WAR ROOM DRAW path
    /// The game itself can never author these (EnshrineVeterans/AddLegend filter, and the write is
    /// atomic), which is precisely why nothing caught them — same as the unparseable case.
    /// Sanitising HERE means every consumer (LoadVeterans / LoadLegends / LoadSalvage / the WAR ROOM
    /// profile / the draft pool) is covered by one guard; the call sites keep their own cheap null
    /// checks as defence in depth. Dropping a structurally broken entry is deliberate: a veteran with
    /// no name or class cannot be drafted or drawn, and a half-blank draft card is worse than one
    /// fewer recall option.
    static MetaDto SanitiseMeta(MetaDto d)
    {
        d.Veterans?.RemoveAll(v => v == null || string.IsNullOrEmpty(v.Name) || string.IsNullOrEmpty(v.Cls));
        d.Legends?.RemoveAll(l => l == null);
        if (d.Legends != null)
            foreach (var l in d.Legends)   // a legend is display-only: coalesce rather than drop it
            { l.Name = l.Name ?? "?"; l.Cls = l.Cls ?? "?"; l.Rank = l.Rank ?? "?"; }
        d.Achievements?.RemoveAll(string.IsNullOrEmpty);
        d.Acts?.RemoveAll(a => a == null || a.Act < 2);
        return d;
    }

    /// Preserve a meta.json stamped by a NEWER build before this build's first read-modify-write
    /// drops the fields it cannot see. Same one-shot guard and same never-crash contract as
    /// StashCorruptSave / the corrupt-meta path — and deliberately a COPY, not a move: the profile
    /// stays loadable (see the forward-tolerance policy at LoadMetaDto).
    static void StashFutureMeta()
    {
        try
        {
            if (!_metaEvidenceStashed && File.Exists(MetaPath))
            {
                File.Copy(MetaPath, MetaPath + ".bak", true);
                _metaEvidenceStashed = true;
            }
        }
        catch { }
    }

    static void WriteMetaDto(MetaDto dto)
    {
        try
        {
            // Atomic write (same one writer as Save): .tmp then rename, so the game's only
            // permanent state can't be torn by a crash mid-write.
            dto.SchemaVersion = dto.Acts?.Count > 0 || dto.LastAct > 0 ? CurrentSchema : Act1Schema;
            WriteAtomic(MetaPath, JsonSerializer.Serialize(dto, SaveJson.Default.MetaDto));
        }
        catch { /* a failed meta save must never crash the game */ }
    }

    /// The highest heat rung the profile has UNLOCKED. R2 FIX 4: floored at 0, not at Heat.Min.
    /// W5 moved Heat.Clamp's floor to -1 (RECRUIT) — correct for a DIALLED level, wrong for an
    /// unlock CEILING, which starts at 0 and only ever rises. A corrupt/edited meta carrying
    /// {"MaxHeat":-9} clamped to -1, so Game.RefreshMeta set UnlockedHeat = -1, PendingHeat was
    /// pinned to -1, and BOTH intro steppers went dead (minus needs level > Heat.Min, plus needs
    /// level < unlocked) — the difficulty picker locked on RECRUIT with no way out but deleting
    /// meta.json. Game.cs:1727 already applies Math.Max(0, ...) on the SIGHTLINE_HEAT env path,
    /// so the invariant was known; this is the disk path that was missed. SaveMetaHeat floors
    /// the same way so a bad ceiling can never be written back either.
    public static int LoadMetaHeat() => Math.Clamp(LoadMetaDto().MaxHeat, 0, Heat.Max);

    public static void SaveMetaHeat(int maxHeat)
    {
        var d = LoadMetaDto(); d.MaxHeat = Math.Clamp(maxHeat, 0, Heat.Max); WriteMetaDto(d);   // R2 FIX 4: a CEILING floors at 0
    }

    // ── the acts (docs/ACTS.md section 4). Act 1 lives in the fields it always had; every later act has a row of its own. ──
    static ActDto RowOf(MetaDto d, int act) => d.Acts?.Find(a => a.Act == act);
    static ActDto RowFor(MetaDto d, int act)
    {
        if (RowOf(d, act) is { } r) return r;
        (d.Acts ??= new()).Add(r = new ActDto { Act = act });
        return r;
    }

    /// Has this act been won? Act 1 also counts by its heat ceiling, which only a win raises, for profiles older than TotalWins.
    /// NOT by LoadBestHeatWon: that says 0 for a profile that never won.
    static bool ActWon(MetaDto d, int act) => act == 1 ? d.TotalWins > 0 || d.MaxHeat > 0 : RowOf(d, act)?.Wins > 0;
    /// The highest open act: each one opens with a win in the one before it.
    public static int ActsOpen()
    {
        var d = LoadMetaDto(); int n = 1;
        while (Acts.Known(n + 1) && ActWon(d, n)) n++;
        return n;
    }
    /// The act last played (1 when none is noted).
    public static int LoadLastAct() => Math.Max(1, LoadMetaDto().LastAct);
    public static void SaveLastAct(int act)
    {
        var d = LoadMetaDto(); int enc = act > 1 ? act : 0;
        if (d.LastAct != enc) { d.LastAct = enc; WriteMetaDto(d); }
    }
    public static int LoadMetaHeat(int act) => act <= 1 ? LoadMetaHeat() : Math.Clamp(RowOf(LoadMetaDto(), act)?.MaxHeat ?? 0, 0, Heat.Max);
    public static void SaveMetaHeat(int maxHeat, int act)
    {
        if (act <= 1) { SaveMetaHeat(maxHeat); return; }
        var d = LoadMetaDto(); RowFor(d, act).MaxHeat = Math.Clamp(maxHeat, 0, Heat.Max); WriteMetaDto(d);
    }
    /// One act's record: runs finished, wins, the furthest mission, the highest heat won (meaningless without a win).
    public static (int Runs, int Wins, int Best, int HeatWon) LoadActRecord(int act)
    {
        var d = LoadMetaDto();
        if (act > 1) return RowOf(d, act) is { } r ? (Math.Max(0, r.Runs), Math.Max(0, r.Wins), Math.Max(0, r.Best), Heat.Clamp(r.HeatWonEnc - 2)) : (0, 0, 0, 0);
        int runs = Math.Max(0, d.TotalRuns), wins = Math.Max(0, d.TotalWins);
        foreach (var a in d.Acts ?? new()) { runs -= Math.Max(0, a.Runs); wins -= Math.Max(0, a.Wins); }
        return (Math.Max(0, runs), Math.Max(0, wins), Math.Max(0, d.BestMissions), Heat.Clamp(Math.Max(d.BestHeatWon, d.MaxHeat - 1)));
    }

    /// Adaptive-assist meta: how many runs the player has lost in a row (0 on a fresh profile).
    public static int LoadMetaLossStreak() => Math.Max(0, LoadMetaDto().LossStreak);

    /// P18: the highest heat rung ever CLEARED, migrated for profiles written before the field
    /// existed. UnlockedHeat rises by exactly one per win AT the cap (Game.WinRun) and never
    /// otherwise, so `MaxHeat - 1` is the exact best-cleared rung for every profile below the
    /// ceiling; at the ceiling it under-reports by one until the next win records the field.
    /// -1 == nothing cleared yet.
    public static int LoadBestHeatWon()
    {
        var d = LoadMetaDto();
        int migrated = Math.Clamp(d.MaxHeat, 0, Heat.Max) - 1;
        foreach (var a in d.Acts ?? new()) if (a.HeatWonEnc > 0) migrated = Math.Max(migrated, a.HeatWonEnc - 2);   // a rung won in any act counts
        return Math.Clamp(Math.Max(Math.Clamp(d.BestHeatWon, Heat.Min, Heat.Max), migrated), -1, Heat.Max);
    }

    /// Record a cleared rung (read-modify-write like every other meta field; only ever raises).
    public static void RecordBestHeatWon(int heat, int act = 1)
    {
        int h = Math.Clamp(heat, Heat.Min, Heat.Max);
        var d = LoadMetaDto();
        if (act > 1)
        {
            var row = RowFor(d, act);
            if (h + 2 > row.HeatWonEnc) { row.HeatWonEnc = h + 2; WriteMetaDto(d); }
            return;
        }
        if (h <= d.BestHeatWon) return;
        d.BestHeatWon = h; WriteMetaDto(d);
    }

    /// P18 DEEP RESERVE: the reserve cap this profile actually runs at. MaxVeterans is the ungated
    /// floor; the unlock raises it. Never consulted under NoPersist (EnshrineVeterans is a real-play
    /// path only), so the harness cap is the constant, exactly as before.
    public static int VeteranCapNow()
        => MetaProg.SecondAxis && HasUnlock((int)MetaUnlock.DeepReserve) ? MetaProg.DeepReserveCap : MaxVeterans;

    public static void SaveMetaLossStreak(int streak)
    {
        var d = LoadMetaDto(); d.LossStreak = Math.Max(0, streak); WriteMetaDto(d);
    }

    /// PROGRAM HORIZON W2 (LAST STAND): the best endless wave ever reached, persisted across
    /// sessions in the shared meta.json (append-only, whole-DTO read-modify-write so it never
    /// clobbers MaxHeat/LossStreak). 0 on a fresh profile.
    public static int LoadMetaBestWave() => Math.Max(0, LoadMetaDto().BestWave);

    public static void SaveMetaBestWave(int wave)
    {
        var d = LoadMetaDto(); d.BestWave = Math.Max(0, wave); WriteMetaDto(d);
    }

    /// PROGRAM HORIZON W4 (SEEDED DAILY): the persisted best for a given day's challenge. Stored as a
    /// (stamp, best) pair — a NEW day (different stamp) reads 0 (unplayed today). "Best" is the fewest
    /// turns to a WIN (lower is better; 0 = not yet cleared). Append-only, whole-DTO read-modify-write
    /// so it never clobbers MaxHeat/LossStreak/BestWave/salvage/etc. Gated by NoPersist at the call sites.
    public static int LoadDailyBest(int stamp)
    {
        var d = LoadMetaDto();
        return d.DailyStamp == stamp ? Math.Max(0, d.DailyBest) : 0;   // a different/older day = unplayed
    }

    public static void SaveDailyResult(int stamp, int best)
    {
        var d = LoadMetaDto();
        d.DailyStamp = stamp; d.DailyBest = Math.Max(0, best); WriteMetaDto(d);
    }

    // ---- W9 (SIGNAL): daily WIN payout + streak ----
    // A daily win pays a salvage bounty ONCE per stamp (keyed on DailyWinStamp, so replaying the
    // same day's challenge can never farm it), and drives a consecutive-day WIN streak counter.
    // Whole-DTO read-modify-write like every other meta field; NoPersist-gated at the call site.

    /// The current consecutive-day daily-win streak (0 on a fresh profile).
    public static int LoadDailyStreak() => Math.Max(0, LoadMetaDto().DailyStreak);

    /// Record a daily WIN for `stamp` and bank its `bounty` in the SAME atomic meta write. Pays out
    /// at most once per stamp: returns (paid=false, nothing written) if this stamp already paid. The
    /// streak increments when `stamp` is the calendar day AFTER the last paid win; any gap (or a
    /// fresh profile) resets it to 1. The pay and the paid-mark land in ONE WriteMetaDto, so a crash
    /// can never mark the stamp paid without the salvage — nor pay without marking (a double-pay).
    public static (bool paid, int streak) RecordDailyWin(int stamp, int bounty)
    {
        var d = LoadMetaDto();
        if (d.DailyWinStamp == stamp) return (false, Math.Max(0, d.DailyStreak));   // already paid today
        d.DailyStreak = IsNextDay(d.DailyWinStamp, stamp) ? Math.Max(0, d.DailyStreak) + 1 : 1;
        d.DailyWinStamp = stamp;
        d.Salvage = Math.Max(0, d.Salvage) + Math.Max(0, bounty);   // pay + mark, one write
        WriteMetaDto(d);
        return (true, d.DailyStreak);
    }

    /// True when yyyymmdd stamp `cur` is exactly the calendar day after `prev` (false on any parse
    /// failure or a fresh profile's 0 — recovery must never crash the payout path).
    static bool IsNextDay(int prev, int cur)
    {
        if (prev <= 0) return false;
        try
        {
            var p = new DateTime(prev / 10000, prev / 100 % 100, prev % 100);
            var c = new DateTime(cur / 10000, cur / 100 % 100, cur % 100);
            return (c - p).Days == 1;
        }
        catch { return false; }
    }

    // ---- PROGRAM HORIZON W3 (WAR ROOM): cross-run meta-progression ----
    // A persistent SALVAGE currency + ACHIEVEMENTS + additive UNLOCKS + a HALL OF FAME (Legends) +
    // lifetime run totals, all in the shared meta.json (append-only, whole-DTO read-modify-write so a
    // write never clobbers MaxHeat/LossStreak/BestWave). Gated by Game.NoPersist at the CALL sites, so
    // the flywheel/harness never touch these => balance stays byte-stable. Fresh profile = all defaults.

    /// Persistent SALVAGE currency (0 on a fresh profile).
    public static int LoadSalvage() => Math.Max(0, LoadMetaDto().Salvage);

    /// Add to the SALVAGE bank (clamped >= 0). No-op for non-positive amounts.
    public static void AddSalvage(int amount)
    {
        if (amount <= 0) return;
        var d = LoadMetaDto(); d.Salvage = Math.Max(0, d.Salvage) + amount; WriteMetaDto(d);
    }

    /// Spend SALVAGE; returns false (and spends nothing) if the bank is insufficient.
    public static bool SpendSalvage(int cost)
    {
        if (cost <= 0) return true;
        var d = LoadMetaDto();
        if (d.Salvage < cost) return false;
        d.Salvage -= cost; WriteMetaDto(d);
        return true;
    }

    public static (int Deal, int Dealt) LoadDraftDeal() { var d = LoadMetaDto(); return (d.DraftDeal, d.DraftDealt); }
    public static void SaveDraftDeal(int deal, int dealt) { var d = LoadMetaDto(); if ((d.DraftDeal, d.DraftDealt) == (deal, dealt)) return; (d.DraftDeal, d.DraftDealt) = (deal, dealt); WriteMetaDto(d); }

    /// The unlocked achievement ids (empty on a fresh profile).
    public static List<string> LoadAchievements() => LoadMetaDto().Achievements ?? new List<string>();

    /// Unlock an achievement by id; returns true if it was NEWLY unlocked (false if already had).
    public static bool UnlockAchievement(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        var d = LoadMetaDto();
        d.Achievements ??= new List<string>();
        if (d.Achievements.Contains(id)) return false;
        d.Achievements.Add(id); WriteMetaDto(d);
        return true;
    }

    /// The purchased meta-unlock ordinals (empty on a fresh profile).
    public static List<int> LoadUnlocks() => LoadMetaDto().Unlocks ?? new List<int>();

    /// Grant a meta-unlock (idempotent).
    public static void AddUnlock(int unlock)
    {
        var d = LoadMetaDto();
        d.Unlocks ??= new List<int>();
        if (d.Unlocks.Contains(unlock)) return;
        d.Unlocks.Add(unlock); WriteMetaDto(d);
    }

    /// Whether a meta-unlock has been purchased.
    public static bool HasUnlock(int unlock)
    {
        var u = LoadMetaDto().Unlocks;
        return u != null && u.Contains(unlock);
    }

    /// The HALL OF FAME legends, most-recent first (empty on a fresh profile).
    public static List<LegendDto> LoadLegends() => LoadMetaDto().Legends ?? new List<LegendDto>();

    /// Prepend legends (most-recent first) and cap the stored history at 40.
    public static void AddLegends(IEnumerable<LegendDto> legends)
    {
        if (legends == null) return;
        var add = new List<LegendDto>(legends);
        if (add.Count == 0) return;
        var d = LoadMetaDto();
        d.Legends ??= new List<LegendDto>();
        // newest first: the just-ended run's entries lead the list
        d.Legends.InsertRange(0, add);
        if (d.Legends.Count > 40) d.Legends.RemoveRange(40, d.Legends.Count - 40);
        WriteMetaDto(d);
    }

    /// Lifetime run totals: (runs started+finished, wins, best missions reached).
    public static (int runs, int wins, int best) LoadRunTotals()
    {
        var d = LoadMetaDto();
        return (Math.Max(0, d.TotalRuns), Math.Max(0, d.TotalWins), Math.Max(0, d.BestMissions));
    }

    /// Record a finished run: increments the lifetime totals, wins on a victory, and tracks the deepest mission of its act.
    public static void RecordRunTotals(bool win, int missions, int act = 1)
    {
        var d = LoadMetaDto();
        d.TotalRuns = Math.Max(0, d.TotalRuns) + 1;
        if (win) d.TotalWins = Math.Max(0, d.TotalWins) + 1;
        if (act > 1)
        {
            var row = RowFor(d, act); row.Runs++; if (win) row.Wins++;
            row.Best = Math.Max(row.Best, missions);
        }
        else d.BestMissions = Math.Max(Math.Max(0, d.BestMissions), missions);
        WriteMetaDto(d);
    }

    // append-only: new fields default to 0 / null, so an old meta.json (heat/streak/bestwave only)
    // still loads. Lists default null -> the accessors coalesce to empty (never NRE).
    internal class MetaDto
    {
        /// Migration hook -- see RunDto.SchemaVersion. 0 on every profile written before it existed.
        public int SchemaVersion;
        public int MaxHeat; public int LossStreak; public int BestWave;
        // W3 WAR ROOM (all append-only):
        public int Salvage;
        public List<string> Achievements;
        public List<int> Unlocks;
        public List<LegendDto> Legends;
        public int TotalRuns, TotalWins, BestMissions;
        // W4 SEEDED DAILY (append-only): the last-played day (yyyymmdd) + its best (fewest win-turns; 0 = uncleared).
        public int DailyStamp, DailyBest;
        // COUNTERPLAY (append-only): the cross-run VETERAN reserve — promoted survivors of finished runs,
        // recallable in a future run's draft. Old profiles have no list -> null -> empty (inert).
        public List<UnitDto> Veterans;
        // W9 SIGNAL (append-only): the last daily stamp that PAID its win bounty (unfarmable key) +
        // the consecutive-day daily-win streak. Old profiles default 0/0 (no streak, nothing paid).
        public int DailyWinStamp, DailyStreak;
        // P18 "THE SECOND AXIS" (append-only): the HIGHEST heat rung a campaign was ever WON at —
        // the currency of the heat-gated WAR ROOM column. It is NOT derivable from MaxHeat at the
        // top of the ladder: MaxHeat is a CEILING and Game.WinRun stops raising it at Heat.Max, so
        // a heat-8 clear moves nothing there. Old profiles carry 0 and LoadBestHeatWon migrates
        // them through MaxHeat - 1, which is exact for every rung below the ceiling.
        public int BestHeatWon;
        // THE ACTS (append-only): the act last played (0 = act 1) and one row per later act that was played. TotalRuns and
        // TotalWins stay the lifetime numbers of all acts; BestMissions, MaxHeat and BestHeatWon are act 1's. Not written while
        // nobody has left act 1.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int LastAct;
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public List<ActDto> Acts;
        /// The deal that lies on the draft's table, and how often its soldiers were dealt again for salvage. 0: none yet, or a run has begun with it.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int DraftDeal, DraftDealt;
    }

    /// A later act's record. HeatWonEnc is the highest heat won, plus 2, so that 0 means never won.
    internal class ActDto { public int Act, Runs, Wins, Best, MaxHeat, HeatWonEnc; }

    /// A HALL OF FAME entry (WAR ROOM): a soldier snapshot at run end — a fallen KIA (Won=false) or a
    /// survivor of a WON run (Won=true). Public so Game/Hud can build + read them. Persisted in meta.json.
    public class LegendDto
    {
        public string Name, Cls, Rank;
        public int Kills, Heat;
        public bool Won;
    }

    /// Test-only accessor to the meta.json path (used by Game.HordeSelfTest to preserve/restore any
    /// real meta while it round-trips BestWave). Not for gameplay use.
    public static string MetaPathPublic => MetaPath;

    // ---- mapping ----
    // A single Unit <-> UnitDto mapping, reused by the run save (ToDto/FromDto) AND the cross-run
    // VETERAN reserve (EnshrineVeterans/LoadVeterans), so both persist the identical persistent
    // field set. Transient per-mission state (ammo/pos/grenades/statuses) is intentionally excluded —
    // it is rebuilt by Mission.Build on deploy.
    static UnitDto ToUnitDto(Unit u) => new UnitDto
    {
        Name = u.Name, Cls = u.Cls,
        Hp = u.Hp, MaxHp = u.MaxHp, Aim = u.Aim, Mobility = u.Mobility,
        Weapon = (int)u.Weapon.Kind, Kills = u.Kills, Rank = u.Rank,
        BonusGrenades = u.BonusGrenades, Gear = u.UtilGear.Any(i => i != UpId.None) ? u.UtilGear.Select(i => (int)i).ToList() : null,
        CustomTag = u.CustomTag,
        Wound = u.Wound,
        Armor = u.Armor,
        Benched = u.Benched,
        Ups = u.Ups.ConvertAll(id => (int)id),
        Nickname = u.Nickname,
        Traits = u.Traits.ConvertAll(t => (int)t),
        Bonds = new List<string>(u.Bonds),
        Scars = u.Scars.ConvertAll(s => (int)s),
        VendettaFaction = (int)u.VendettaFaction,
        NearDeathCount = u.NearDeathCount,
        Xp = u.Xp, XpLast = u.XpLast?.ToList(),
    };

    /// Rebuild a Unit from a persisted UnitDto (Team.Player, Alive, weapon mods re-baked, ammo seeded).
    /// Shared by the run load and the veteran reserve. `fromReserve` tags a returning veteran for the
    /// draft-screen display (transient, never persisted).
    // R2 (LOW-1) — SCALAR SANITY BOUNDS for a loaded soldier. F1 hardened the persisted ENUM
    // ordinals (EnumOr / AddDefined) but left every scalar to load verbatim: {"Mobility":1000000}
    // gave a MoveBudget of 2,000,000 half-steps (a soldier that reaches any tile on the board,
    // and a Dijkstra flood that walks the whole grid every hover), {"Mobility":-9} a MoveBudget of
    // 2 (a soldier that cannot cross a tile), {"Aim":100000}, {"Armor":-50} (armor that ADDS
    // damage through HardenedReduce), {"Rank":99} (Unit.RankName only survives because it clamps).
    // These are generous envelopes around what the game can legitimately produce, not gameplay
    // caps — the shop's own limits (Unit.ArmorMax etc.) still govern real play. A save inside the
    // envelope is byte-identical after a round trip, so SAVETEST's fingerprints are untouched.
    const int MaxHpCap = 99, AimCap = 100, MobilityCap = 20, ArmorCap = 10, WoundCap = 20, GrenadeCap = 9;

    static Unit FromUnitDto(UnitDto d, bool fromReserve = false)
    {
        if (d == null) return null;   // W9: a null element in a persisted array is not a soldier (callers skip nulls)
        int maxHp = Math.Clamp(d.MaxHp, 1, MaxHpCap);
        var u = new Unit
        {
            Name = d.Name, Cls = d.Cls, Team = Team.Player,
            Hp = Math.Clamp(d.Hp, 1, maxHp), MaxHp = maxHp,
            Aim = Math.Clamp(d.Aim, 1, AimCap), Mobility = Math.Clamp(d.Mobility, 1, MobilityCap),
            Weapon = Weapon.Make(EnumOr(d.Weapon, WeaponKind.Rifle)),
            Kills = Math.Max(0, d.Kills), Rank = Math.Clamp(d.Rank, 0, Run.Ranks.Length - 1), Alive = true,
            BonusGrenades = Math.Clamp(d.BonusGrenades, 0, GrenadeCap), CustomTag = d.CustomTag,
            Wound = Math.Clamp(d.Wound, 0, WoundCap),
            Armor = Math.Clamp(d.Armor, 0, ArmorCap),
            Nickname = d.Nickname, Benched = d.Benched,
            FromReserve = fromReserve,
        };
        if (d.Ups != null) AddUps(u.Ups, d.Ups, UpKind.Talent, UpKind.Spec, UpKind.Mod, UpKind.Rig, UpKind.Verb, UpKind.Capstone);
        else
        {
            // a soldier from before the upgrade table (schema 0 and 1): three lists, mapped by arithmetic
            AddUps(u.Ups, d.Perks?.ConvertAll(p => UpIds.PerkBase + p), UpKind.Talent);
            AddUps(u.Ups, d.WeaponMods?.ConvertAll(m => UpIds.ModBase + m), UpKind.Mod);
            u.Spec = EnumOr(d.Spec, Spec.None);
        }
        for (int i = 0; i < u.UtilGear.Length && i < (d.Gear?.Count ?? 0); i++)
            if (Gear.ItemOf((UpId)Math.Clamp(d.Gear[i], 0, ushort.MaxValue)) != ItemKind.None) u.UtilGear[i] = (UpId)d.Gear[i];
        u.RefreshWeaponMods();
        u.Ammo = u.Weapon.Clip;
        AddDefined(u.Traits, d.Traits);
        if (d.Bonds != null) u.Bonds = new List<string>(d.Bonds);
        AddDefined(u.Scars, d.Scars);
        u.VendettaFaction = EnumOr(d.VendettaFaction, Faction.None);
        u.NearDeathCount = Math.Max(0, d.NearDeathCount);
        // a rank from before XP is worth what that rank costs
        u.Xp = Math.Max(Math.Clamp(d.Xp, 0, 9999), Sightline.Xp.Need[u.Rank]);
        if (d.XpLast?.Count == Sightline.Xp.Source.Length) u.XpLast = d.XpLast.ConvertAll(v => Math.Clamp(v, 0, 999)).ToArray();
        return u;
    }

    // ---- cross-run VETERAN reserve (persisted in meta.json, append-only) ----
    // Soldiers who distinguished themselves (promoted survivors of a finished run) retire into a
    // persistent reserve the next run's DRAFT can recall — carrying their rank/perks/traits/spec/scars.
    // Whole-DTO read-modify-write like every other meta field; NoPersist-gated at the call sites so the
    // flywheel/harness never read or write it (byte-stable).
    public const int MaxVeterans = 12;   // reserve cap; least-storied are dropped when it overflows

    /// The recruitable veteran reserve, most-storied first (empty on a fresh profile). A recalled veteran
    /// arrives FRESH for the new campaign — full HP and no carried wound (between-run downtime); their
    /// earned rank/perks/traits/spec/scars carry over. (Mission.Build also re-heals on deploy, so this is
    /// belt-and-suspenders, but it makes the draft card's HP read truthful.)
    public static List<Unit> LoadVeterans()
    {
        var dtos = LoadMetaDto().Veterans;
        var list = new List<Unit>();
        if (dtos != null)
            foreach (var d in dtos)
            {
                var u = FromUnitDto(d, fromReserve: true);
                if (u == null) continue;   // W9: LoadMetaDto already drops nulls; this survives a future caller
                u.Hp = u.MaxHp; u.Wound = 0;
                list.Add(u);
            }
        return list;
    }

    public static int VeteranCount() => LoadMetaDto().Veterans?.Count ?? 0;

    /// Retire the given survivors into the reserve: snapshot each, dedupe by name (keep the newer,
    /// more-storied record), then cap to MaxVeterans keeping the most-storied. Idempotent per name.
    public static void EnshrineVeterans(IEnumerable<Unit> vets)
    {
        if (vets == null) return;
        var add = new List<Unit>(vets);
        if (add.Count == 0) return;
        var d = LoadMetaDto();
        d.Veterans ??= new List<UnitDto>();
        foreach (var v in add)
        {
            if (v == null || string.IsNullOrEmpty(v.Name)) continue;
            d.Veterans.RemoveAll(e => e.Name == v.Name);   // newest record wins for a returning name
            d.Veterans.Add(ToUnitDto(v));
        }
        // keep the most-storied (kills, then rank) when over the cap
        d.Veterans.Sort((x, y) => (y.Kills * 4 + y.Rank).CompareTo(x.Kills * 4 + x.Rank));
        int vcap = VeteranCapNow();   // P18 DEEP RESERVE raises it; MaxVeterans stays the ungated floor
        if (d.Veterans.Count > vcap) d.Veterans.RemoveRange(vcap, d.Veterans.Count - vcap);
        WriteMetaDto(d);
    }

    /// FUL-10 (LIVING LEGENDS): permanently ERASE reserve records by name — the same key
    /// EnshrineVeterans dedupes on, so "the fallen ∩ the reserve" is exactly what dies.
    /// Returns how many records were erased; unmatched names are a no-op (no write).
    public static int RemoveVeterans(IEnumerable<string> names)
    {
        if (names == null) return 0;
        var doomed = new HashSet<string>(names);
        if (doomed.Count == 0) return 0;
        var d = LoadMetaDto();
        if (d.Veterans == null || d.Veterans.Count == 0) return 0;
        int n = d.Veterans.RemoveAll(v => doomed.Contains(v.Name));
        if (n > 0) WriteMetaDto(d);
        return n;
    }

    static RunDto ToDto(Run r)
    {
        var dto = new RunDto
        {
            SchemaVersion = r.Act > 1 ? CurrentSchema : Act1Schema, Act = r.Act > 1 ? r.Act : 0,
            RunLength = Run.MaxMissions,   // C1: the map is a function of (MapSeed, run length)
            Mission = r.Mission, Intel = r.Intel, Fallen = new List<string>(r.Fallen),
            BondTally = new Dictionary<string, int>(r.BondTally),
            MapSeed = r.MapSeed, MapPos = r.MapPos, MapRule = r.MapRule,
            HeatLevel = r.HeatLevel,
            Doctrines = r.Doctrines.ConvertAll(id => (int)id),
            Stores = r.Stores.Count > 0 ? r.Stores.ConvertAll(id => (int)id) : null,
            PrepFaction = (int)r.PrepFaction,
            CheckpointUsed = r.CheckpointUsed, FinaleGuard = r.FinaleGuard,
            MissionsLost = r.MissionsLost, LostAt = r.LostAt.Count > 0 ? new List<int>(r.LostAt) : null, Memorial = r.Memorial.Count > 0 ? new List<FallenRec>(r.Memorial) : null, KilledBy = r.KilledBy is { Count: > 0 } ? new Dictionary<string, int>(r.KilledBy) : null, EventPay = r.EventPay, Support = r.Support,
            Contract = (int)r.Contract,
            PendingSalvageReward = r.PendingSalvageReward,
            StartHeatEnc = Heat.Clamp(r.StartHeat) + 2,   // P18: +2 so 0 == "absent" (Recruit is -1)
        };
        foreach (var u in r.Squad)
            dto.Squad.Add(ToUnitDto(u));
        var c = r.CurrentCard;
        if (c != null)
            dto.Card = new CardDto
            {
                Objective = (int)c.Objective, ModName = c.ModName,
                EnemyDelta = c.EnemyDelta, StatDelta = c.StatDelta,
                Reward = (int)c.Reward, RewardText = c.RewardText,
            };
        if (r.AtBarracks)
        {
            var b = dto.Barracks = new BarracksDto { Failed = r.LastFailed, FreeReroll = r.FreeReroll, Report = new List<string>(r.Report), Boons = r.BoonOffer.ConvertAll(x => (int)x) };
            foreach (var o in r.PendingPerks)
                b.Perks.Add(new PerkOfferDto { Unit = r.Squad.IndexOf(o.Unit), A = (int)o.A, B = (int)o.B, C = (int)o.C, HasC = o.HasC, Bonus = o.Bonus, Seed = o.Seed });
            foreach (var o in r.PendingSpecs)
                b.Specs.Add(new SpecOfferDto { Unit = r.Squad.IndexOf(o.Unit), A = (int)o.A, B = (int)o.B, VA = (int)o.VA, VB = (int)o.VB });
        }
        return dto;
    }

    static void ReadBarracks(Run r, BarracksDto b)
    {
        if (b == null) return;
        r.AtBarracks = true; r.LastFailed = b.Failed; r.FreeReroll = b.FreeReroll;
        if (b.Report != null) r.Report = b.Report.FindAll(x => x != null);
        foreach (int v in b.Boons ?? new()) if (Array.IndexOf(BoonDef.All, (Boon)v) >= 0) r.BoonOffer.Add((Boon)v);      // the enum is frozen: newer doctrines are rows only
        Unit At(int i) => i >= 0 && i < r.Squad.Count ? r.Squad[i] : null;
        bool Known<T>(int v) where T : struct, Enum => Enum.IsDefined(typeof(T), v);
        // an offer naming a soldier or a perk this build does not have is dropped, like every other list
        foreach (var o in b.Perks ?? new())
        {
            if (o == null || At(o.Unit) == null || !UpIds.IsPerk(o.A) || !UpIds.IsPerk(o.B)) continue;
            bool hasC = o.HasC && UpIds.IsPerk(o.C);
            Perk c = hasC ? (Perk)o.C : default;
            // saved on arrival, before any retarget: what is on offer IS what was dealt
            r.PendingPerks.Add(new PerkOffer
            {
                Unit = At(o.Unit), A = (Perk)o.A, B = (Perk)o.B, C = c, HasC = hasC, Bonus = o.Bonus, Seed = o.Seed,
                RolledUnit = At(o.Unit), RolledA = (Perk)o.A, RolledB = (Perk)o.B, RolledC = c, RolledHasC = hasC,
            });
        }
        bool Verb(int v) => v is > 0 and <= ushort.MaxValue && Upgrades.Of((UpId)v)?.Kind == UpKind.Verb;
        foreach (var o in b.Specs ?? new())
            if (o != null && At(o.Unit) != null && Verb(o.VA) && Verb(o.VB)) r.PendingSpecs.Add(new SpecOffer { Unit = At(o.Unit), VA = (UpId)o.VA, VB = (UpId)o.VB });
            else if (o != null && o.VA == 0 && At(o.Unit) != null && Known<Spec>(o.A) && Known<Spec>(o.B))
                r.PendingSpecs.Add(new SpecOffer { Unit = At(o.Unit), A = (Spec)o.A, B = (Spec)o.B });
    }

    // ---- D5: defensive enum reads --------------------------------------------------------
    // Persisted ordinals are cast straight out of the DTOs. A hand-edited save, or one written by
    // a NEWER build that appended members, carries values this build has no member for -- the cast
    // is legal C# so nothing throws and the bogus value reaches gameplay. (Measured: `Objective:99`
    // loaded and ran, and Game.CheckEnd's final `else` treated the unknown objective as Evac, so
    // the mission had an unreachable win condition until the squad wiped.) Unknown -> a safe
    // fallback; unknown members of a LIST are dropped rather than defaulted, since a bogus perk
    // silently becoming Perk[0] would be a stealth buff.
    static T EnumOr<T>(int raw, T fallback) where T : struct, Enum
        => Enum.IsDefined(typeof(T), raw) ? (T)(object)raw : fallback;

    static void AddDefined<T>(List<T> into, List<int> raw) where T : struct, Enum
    {
        if (raw == null) return;
        foreach (int v in raw) if (Enum.IsDefined(typeof(T), v)) into.Add((T)(object)v);
    }

    /// Upgrade keys from a file: only rows this build has, of the kinds that belong there, once each,
    /// and at most one class fork, second verb and capstone.
    static void AddUps(List<UpId> into, List<int> raw, params UpKind[] kinds)
    {
        if (raw == null) return;
        foreach (int v in raw)
        {
            if (v <= 0 || v > ushort.MaxValue || Upgrades.Of((UpId)v) is not { } row || Array.IndexOf(kinds, row.Kind) < 0) continue;
            if (into.Contains(row.Id) || (row.Kind is UpKind.Spec or UpKind.Verb or UpKind.Capstone && into.Exists(i => Upgrades.Of(i).Kind == row.Kind))) continue;
            into.Add(row.Id);
        }
    }

    /// The run as a save would bring it back.
    internal static Run Copy(Run r) => FromDto(ToDto(r));
    internal static string Text(Run r) => JsonSerializer.Serialize(ToDto(r), SaveJson.Default.RunDto);
    internal static Run FromText(string s) => FromDto(JsonSerializer.Deserialize(s, SaveJson.Default.RunDto));

    static Run FromDto(RunDto dto)
    {
        var r = new Run { Mission = dto.Mission, Intel = dto.Intel, Squad = new List<Unit>(), HeatLevel = Heat.Clamp(dto.HeatLevel), Act = Acts.Known(dto.Act) ? dto.Act : 1 };
        if (dto.Fallen != null) r.Fallen = new List<string>(dto.Fallen);
        if (dto.BondTally != null) r.BondTally = new Dictionary<string, int>(dto.BondTally);
        AddUps(r.Doctrines, dto.Doctrines ?? dto.ActiveBoons?.ConvertAll(b => UpIds.BoonBase + b), UpKind.Doctrine);
        foreach (int v in dto.Stores ?? new()) if (v > 0 && v <= ushort.MaxValue && Gear.Is((UpId)v)) r.Stores.Add((UpId)v);
        r.Support = dto.Support is >= Game.NoSupport and <= Game.SpareLoads ? dto.Support : Game.NoSupport;
        r.EventPay = Math.Clamp(dto.EventPay, -999, 999);
        r.PrepFaction = EnumOr(dto.PrepFaction, Faction.None);   // append-only: old saves default 0 == Faction.None
        r.MissionsLost = Math.Max(0, dto.MissionsLost);      // append-only: old saves default 0
        r.LostAt.Clear(); if (dto.LostAt != null) r.LostAt.AddRange(dto.LostAt.Where(m => m >= 1 && m <= Run.MaxMissions).Distinct());      // append-only: old saves know of none
        r.Memorial.Clear(); if (dto.Memorial != null) r.Memorial.AddRange(dto.Memorial.Where(f => !string.IsNullOrEmpty(f.Name) && f.Cls != null && f.Rank != null));      // append-only, the same
        r.KilledBy = dto.KilledBy == null ? new() : dto.KilledBy.Where(k => !string.IsNullOrEmpty(k.Key) && k.Value > 0).ToDictionary(k => k.Key, k => k.Value);      // append-only, the same
        r.CheckpointUsed = dto.CheckpointUsed;      // append-only: old saves default false
        r.FinaleGuard = Math.Clamp(dto.FinaleGuard, 0, Sightline.Mission.SecondGuard + 1);      // append-only: old saves default 0, the whole force
        r.Contract = EnumOr(dto.Contract, Contract.None);        // append-only: old saves default 0 == Contract.None
        r.PendingSalvageReward = dto.PendingSalvageReward;   // append-only: FUL-10 event salvage claim (old saves default 0)
        // P18: 0 == a pre-P18 save with no latched start rung -> fall back to the live heat, which is
        // what the pre-P18 assist test read anyway. A hand-edited value is clamped like every other.
        r.StartHeat = dto.StartHeatEnc == 0 ? r.HeatLevel : Heat.Clamp(dto.StartHeatEnc - 2);
        // regenerate the branching campaign map from its seed and restore the position
        if (dto.MapSeed != 0)
        {
            r.MapSeed = dto.MapSeed;
            r.MapRule = Math.Clamp(dto.MapRule, 0, 6);      // append-only: every older save is 0, the maps of before
            r.GenerateMap(dto.MapSeed);
            r.MapPos = (dto.MapPos >= 0 && dto.MapPos < r.Map.Count) ? dto.MapPos : 0;
            // P13 — THE TWO HALVES OF "WHERE AM I" MUST AGREE.
            // The bound above is the only thing that was ever checked, and it is the wrong
            // question: `MapPos` was validated against the map's SIZE and never against
            // `Mission`. The game maintains `Map[MapPos].Mission == Run.Mission` by construction
            // (Run.Start sets MapPos 0 / Mission 1 on a Col-0 node; Game.ChooseNode advances
            // MapPos one column and NextMission does `_run.Mission + 1`; the Event branch assigns
            // `_run.Mission = node.Mission` explicitly to keep the counter in lockstep with the
            // column). Nothing re-established that on LOAD, so a save whose two halves disagree —
            // a hand edit, a truncated writer, a build in which the generator moved and re-pointed
            // MapPos (the hazard MapFingerprint exists for) — resumed happily and INCOHERENTLY:
            // `SetupMission` builds the fight from `Mission` (force size, heat ramp, objective
            // rotation, the MaxMissions win gate) while `CurrentNode` drives routing, the node
            // kind's modifiers, the faction and the intel payout. Mission 1's rookie force on
            // mission 1's difficulty, deployed from a mission-5 node, and cleared straight into
            // the finale's successors.
            //
            // Neither half is more trustworthy than the other, so we re-derive position from the
            // counter, which is what every downstream system actually reads: JumpTo walks the map
            // to the matching column (marking the route Visited, as having reached it implies) and
            // is a no-op when the two already agree. `Mission` is clamped the same way
            // Game.ContinueRun clamps it, so an out-of-range Mission cannot smuggle the desync
            // back in through the target column.
            int missionForPos = Util.Clamp(r.Mission < 1 ? 1 : r.Mission, 1, Run.MaxMissions);
            if (r.CurrentNode == null || r.CurrentNode.Mission != missionForPos)
            {
                var cardBeforeJump = r.CurrentCard;   // JumpTo adopts the node's card; dto.Card wins
                r.JumpTo(missionForPos);
                r.CurrentCard = cardBeforeJump;
            }
            if (r.CurrentNode != null) r.CurrentNode.Visited = true;
        }
        // installed weapon mods are re-baked BEFORE ammo seeding inside FromUnitDto so an EXTENDED MAG
        // is reflected in the starting clip; all append-only fields default inert for old saves.
        // C5 THE HARD EDGES — DEFECT: `FromUnitDto` returns null for a null element and its own
        // comment says "callers skip nulls" — and this caller, the one that builds the RUN's
        // roster, did not. A save.json whose Squad array holds a `null` (a truncated writer, a
        // hand edit, a merge of two files) therefore resumed with a null IN the roster and threw a
        // NullReferenceException as soon as anything walked it. The veteran-reserve caller does
        // skip; this one now does too.
        foreach (var d in dto.Squad)
        {
            var u = FromUnitDto(d);
            if (u != null) r.Squad.Add(u);
        }
        var cd = dto.Card;
        r.CurrentCard = cd == null
            ? Run.StandardCard(Math.Max(1, dto.Mission))
            : new MissionCard
            {
                // an unknown objective falls back to Eliminate: the one goal that is always
                // reachable, so a mangled card degrades to a winnable fight, not a soft-lock.
                Objective = EnumOr(cd.Objective, Objective.Eliminate), ModName = cd.ModName,
                EnemyDelta = cd.EnemyDelta, StatDelta = cd.StatDelta,
                Reward = EnumOr(cd.Reward, RewardKind.None), RewardText = cd.RewardText,
            };
        ReadBarracks(r, dto.Barracks);
        return r;
    }

    // ---- DTOs (public fields, IncludeFields = true) ----
    internal class RunDto
    {
        /// Migration hook. Additive fields default safely on their own, so this is 0 on every save
        /// written before it existed and stays 0 until a change actually needs a migration (a field
        /// whose TYPE or MEANING changed, which defaults cannot rescue). Bump it in the same commit
        /// as such a change and branch on it in FromDto. Persisted; do not repurpose.
        public int SchemaVersion;
        /// C1: the run length this save was written under — the map generator's column count. 0 in a
        /// file written before the field = the six-mission run. A mismatch is refused (stashed, not
        /// misread): the same MapSeed regenerates a DIFFERENT map at another length.
        public int RunLength;
        public int Mission;
        public int Intel;
        public List<UnitDto> Squad = new();
        public List<string> Fallen = new();
        public Dictionary<string, int> BondTally = new();
        public CardDto Card;
        public int MapSeed;
        public int MapPos;
        /// Append-only: Run.MapRule, the rule the map (and act 2's buildings) are made by from MapSeed. Not there = 0, the maps of before.
        /// No schema bump: a build that does not know it opens the run on its own map, which has the same nodes in the same places.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int MapRule;
        public int HeatLevel;   // append-only: chosen Heat/Ascension level (old saves default 0)
        public List<int> ActiveBoons = new();   // schema 0/1 only: Boon ordinals. Written empty since; never reuse.
        public List<int> Doctrines;             // append-only: UpId keys. Null = an older save: read ActiveBoons.
        public List<int> Stores;                // append-only: UpId keys of gear nobody wears, duplicates allowed (old saves null)
        public int PrepFaction;   // append-only: faction COUNTER-PREP bought (old saves default 0 == None)
        /// Append-only, written only where it is not 0: Run.EventPay, what an event on the way adds to this mission's pay or takes.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int EventPay;
        /// Append-only, written only where it is not 0: Run.Support, bought for this mission.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int Support;
        public int MissionsLost;      // append-only: missions lost with the run going on (old saves default 0)
        /// Append-only, written only where there is one: Run.LostAt, the numbers of those missions (old saves null: none known).
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public List<int> LostAt;
        /// Append-only, written only where somebody fell: Run.Memorial, for the last screen and the hall of fame. Without it a run that was continued forgot its dead.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public List<FallenRec> Memorial;
        /// Append-only, written only where somebody fell: Run.KilledBy, for CAUSE OF DEATH on the last screen.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public Dictionary<string, int> KilledBy;
        public bool CheckpointUsed;   // append-only: the one-time REINFORCEMENTS redeploy spent (old saves default false)
        /// Append-only, written only where it is not 0: 1 + the guards left on the second try of the roof finale. A build that
        /// does not know it plays the second try against the whole force, as it always did.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int FinaleGuard;
        public int Contract;   // append-only: W6 run contract (old saves default 0 == Contract.None)
        public int PendingSalvageReward;   // append-only: FUL-10 event salvage awaiting the run-end commit (old saves default 0)
        // P18 "THE SECOND AXIS": the heat the run STARTED at (Run.StartHeat), ENCODED as value+2 so
        // that 0 means ABSENT. A plain int could not: Heat.Recruit is -1 and heat 0 is a real rung,
        // so no in-range value is free to mean "a save written before P18". FromDto falls back to
        // HeatLevel when it reads 0, which is the right answer for every pre-P18 save except one
        // mid-run heat leak — and that one only costs the assist it would already have lost.
        // Append-only like every field above; no schema bump (a default RESCUES this one).
        public int StartHeatEnc;
        /// Append-only: the act of this run. 0, or not there, is act 1; act 1 does not write it.
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public int Act;
        /// Append-only: the squad is in the barracks AFTER `Mission` (Run.AtBarracks), with what the
        /// debrief put on the table. Null = saved at a mission start, which every older save was.
        public BarracksDto Barracks;
    }

    /// The offers of one barracks visit, as they stood on arrival. Units are squad indices.
    internal class BarracksDto
    {
        public List<string> Report = new();
        public bool Failed;                 // append-only: the mission was lost, the run was not
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        public bool FreeReroll;             // append-only, written only when true: Run.FreeReroll
        public List<PerkOfferDto> Perks = new();
        public List<SpecOfferDto> Specs = new();
        public List<int> Boons = new();
    }
    internal class PerkOfferDto
    {
        public int Unit, A, B, C, Seed;
        public bool HasC, Bonus;
    }
    internal class SpecOfferDto { public int Unit, A, B, VA, VB; }   // VA, VB append-only: a second verb

    internal class UnitDto
    {
        public string Name, Cls, CustomTag, Nickname;
        public int Hp, MaxHp, Aim, Mobility, Weapon, Kills, Rank, BonusGrenades, Wound, Armor;
        public bool Benched;
        // Schema 0/1 only: Perk and WeaponMod ordinals, and Spec below. Written empty since; never reuse.
        public List<int> Perks = new();
        public List<int> WeaponMods = new();
        /// Append-only: every upgrade the soldier has (UpId), in the order taken. Null = an older save.
        public List<int> Ups;
        /// Append-only: the two utility slots (UpId, 0 = the free issue). Mods and the rig are in Ups.
        public List<int> Gear;
        public List<int> Traits = new();
        public List<string> Bonds = new();
        public int Spec;   // append-only: class specialization fork (old saves default 0 == Spec.None)
        public List<int> Scars = new();   // append-only: W5 trauma scars (old saves default empty)
        public int VendettaFaction;       // append-only: faction that scarred this soldier (old saves default 0 == None)
        public int NearDeathCount;        // append-only: survived near-deaths (old saves default 0)
        public int Xp;                    // append-only: rank currency; a save without it is lifted to its rank's cost
        public List<int> XpLast;          // append-only: the last mission's XP by source
    }

    internal class CardDto
    {
        public int Objective;
        public string ModName;
        public int EnemyDelta, StatDelta, Reward;
        public string RewardText;
    }

    /// Headless self-test (SIGHTLINE_SAVETEST): round-trip a populated run through
    /// disk and confirm the persistent fields survive. Returns a one-line report.
    public static string SelfTest()
    {
        string saved = Exists ? File.ReadAllText(FilePath) : null;  // preserve any real save
        try
        {
            // P18: StartHeat is DELIBERATELY unequal to HeatLevel here — a run dialled at 2 whose
            // heat has since leaked to 5 is exactly the state a naive `StartHeat = HeatLevel` load
            // would silently repair, and the assist's whole correctness rests on the difference.
            var src = new Run { Mission = 4, Intel = 23, Squad = new List<Unit>(), HeatLevel = 5, StartHeat = 2 };
            src.Fallen.Add("DOWNED-GUY"); src.Memorial.Add(new FallenRec { Name = "DOWNED \"GUY\"", Cls = "RANGER", Rank = "SERGEANT", Kills = 7, Mission = 3 });
            src.KilledBy["BRUTE"] = 2; src.KilledBy["?"] = 1;
            src.PrepFaction = Faction.Legion;   // a staged faction counter-prep must round-trip
            src.CheckpointUsed = true; src.FinaleGuard = 2;        // the one-time REINFORCEMENTS flag must round-trip
            src.Contract = Contract.HighStakes; // a chosen run contract (W6) must round-trip
            src.PendingSalvageReward = 25;      // FUL-10: an event's pending salvage claim must round-trip
            var a = new Unit
            {
                Name = "VEGA", Cls = "ASSAULT", Team = Team.Player,
                Hp = 4, MaxHp = 11, Aim = 78, Mobility = 8,
                Weapon = Weapon.Make(WeaponKind.Rifle), Kills = 7, Rank = 3, Xp = 61, XpLast = new[] { 15, 3, 2, 4 }, BonusGrenades = 2,
                CustomTag = "BREACHER", Wound = 2,
            };
            a.Benched = true;
            // ARMORY: a player-chosen weapon (ASSAULT re-armed Rifle -> Shotgun). Must round-trip,
            // and the installed mods must re-bake onto the SWAPPED weapon.
            a.Weapon = Weapon.Make(WeaponKind.Shotgun);
            a.Perks.Add(Perk.Deadeye); a.Perks.Add(Perk.Tank); a.Perks.Add(Perk.Vantage);   // incl. a HORIZON-w6 perk -> round-trips by ordinal
            a.InstallMod(WeaponMod.Scope); a.InstallMod(WeaponMod.ExtendedMag);   // persistent weapon upgrades
            a.InstallMod(WeaponMod.Suppressor);   // W10: a NEW-TAIL mod must round-trip by ordinal (stat-silent)
            a.Nickname = "REAPER";
            a.Traits.Add(Trait.Killer); a.Traits.Add(Trait.IronWill);
            a.Bonds.Add("NOX");
            a.Spec = Spec.Breacher;   // a chosen class specialization fork must round-trip
            // W5 SCARS: earned trauma identity must round-trip (scars by ordinal + vendetta + count)
            a.Scars.Add(Scar.ShellShocked); a.Scars.Add(Scar.Vendetta);
            a.VendettaFaction = Faction.Wardens;
            a.NearDeathCount = 2;
            // FUL-7 belt-and-suspenders: gameplay guarantees Downed can never exist at the
            // mission-START checkpoint (EnterBarracks resolves every Downed first) — but even a
            // hand-built downed-and-recovered soldier must persist ONLY Hp/Wound/scars: the DOWN
            // transients are save-inert by the ToUnitDto whitelist, by construction.
            a.Downed = true; a.Stabilized = true; a.DownedTurns = 2;
            a.WasDownedThisMission = true; a.DownedByCls = "GRUNT";
            src.Squad.Add(a);
            var n = new Unit { Name = "NOX", Cls = "SHARPSHOOTER", Team = Team.Player, Hp = 6, MaxHp = 6, Aim = 76, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Sniper), Kills = 2, Rank = 1 };
            n.Bonds.Add("VEGA");
            src.Squad.Add(n);
            src.BondTally[Run.BondKey("VEGA", "NOX")] = 3;
            src.GenerateMap(424242);
            src.MapSeed = 424242;
            // P13: JUMP TO THE RUN'S OWN MISSION. This read `JumpTo(3)` against a fixture built
            // with `Mission = 4` — the round-trip's own source run was DESYNCED by one column, and
            // had been since it was written. That is the exact incoherence FromDto now repairs on
            // load (Map[MapPos].Mission must equal Run.Mission; see the note there), so a fixture
            // that violates it is asserting the old broken behaviour. Derived from src.Mission so
            // it cannot drift apart again.
            src.JumpTo(src.Mission);
            int srcPos = src.MapPos;
            src.CurrentCard = new MissionCard { Objective = Objective.Hack, ModName = "ONSLAUGHT", EnemyDelta = 2, StatDelta = 1, Reward = RewardKind.BonusPerk, RewardText = "Bonus perk" };

            Save(src);
            // the migration hook must actually be stamped on disk, not just declared
            int diskSchema = JsonSerializer.Deserialize(File.ReadAllText(FilePath), SaveJson.Default.RunDto).SchemaVersion;
            var got = Load();
            if (got == null) return "SAVETEST: FAIL (load returned null)";

            var fails = new List<string>();
            if (diskSchema != Act1Schema) fails.Add("runSchemaVersion");
            if (got.Mission != src.Mission) fails.Add("mission");
            // P18 "THE SECOND AXIS": the LATCHED starting rung round-trips independently of the live
            // heat, and a save written WITHOUT it (every pre-P18 save) falls back to the live heat
            // rather than to 0 — a 0 fallback would hand a heat-5 resumed run the assist.
            if (got.StartHeat != 2) fails.Add($"startHeat={got.StartHeat}");
            {
                var legacy = JsonSerializer.Deserialize(File.ReadAllText(FilePath), SaveJson.Default.RunDto);
                legacy.StartHeatEnc = 0;   // simulate a pre-P18 save
                var back = FromDto(legacy);
                if (back.StartHeat != back.HeatLevel) fails.Add($"startHeatLegacy={back.StartHeat}/{back.HeatLevel}");
            }
            if (got.Intel != src.Intel) fails.Add("intel");
            if (got.Squad.Count != src.Squad.Count) fails.Add("squadCount");
            if (got.Fallen.Count != 1 || got.Fallen[0] != "DOWNED-GUY") fails.Add("fallen");
            if (!got.Memorial.SequenceEqual(src.Memorial)) fails.Add("memorial");
            if (got.KilledBy.Count != 2 || got.KilledBy.GetValueOrDefault("BRUTE") != 2 || got.KilledBy.GetValueOrDefault("?") != 1) fails.Add("killedBy");
            if (JsonSerializer.Serialize(ToDto(new Run { Squad = new List<Unit>() }), SaveJson.Default.RunDto).Contains("KilledBy")) fails.Add("killedBy is written where nobody fell");
            var g0 = got.Squad[0];
            if (g0.Name != a.Name || g0.Cls != a.Cls || g0.Hp != a.Hp || g0.MaxHp != a.MaxHp ||
                g0.Aim != a.Aim || g0.Mobility != a.Mobility || g0.Kills != a.Kills || g0.Rank != a.Rank || g0.Xp != a.Xp || g0.XpLast?.Sum() != 24)
                fails.Add("unit0Stats");
            if (g0.Weapon.Kind != WeaponKind.Shotgun) fails.Add("weapon");   // ARMORY re-arm persists
            if (g0.BonusGrenades != 2) fails.Add("bonusGrenades");
            if (g0.CustomTag != "BREACHER") fails.Add("customTag");
            if (g0.Wound != 2) fails.Add("wound");
            if (!g0.Benched) fails.Add("benched");
            if (!g0.HasPerk(Perk.Deadeye) || !g0.HasPerk(Perk.Tank) || !g0.HasPerk(Perk.Vantage) || g0.Perks.Count != 3) fails.Add("perks");
            // weapon mods round-trip AND re-bake onto the rebuilt weapon's effective stats
            if (!g0.HasMod(WeaponMod.Scope) || !g0.HasMod(WeaponMod.ExtendedMag)
                || !g0.HasMod(WeaponMod.Suppressor) || g0.WeaponMods.Count != 3) fails.Add("weaponMods");
            if (g0.Weapon.AimBonus != WeaponModDef.ScopeAim) fails.Add("weaponModScopeApplied");      // Shotgun base aimBonus 0 + scope
            if (g0.Weapon.Clip != 2 + WeaponModDef.MagClip) fails.Add("weaponModMagApplied");         // Shotgun base clip 2 + extended mag
            if (g0.Nickname != "REAPER") fails.Add("nickname");
            if (!g0.HasTrait(Trait.Killer) || !g0.HasTrait(Trait.IronWill) || g0.Traits.Count != 2) fails.Add("traits");
            if (g0.Bonds.Count != 1 || g0.Bonds[0] != "NOX") fails.Add("bonds");
            if (g0.Spec != Spec.Breacher) fails.Add("spec");
            // W5 SCARS round-trip
            if (!g0.HasScar(Scar.ShellShocked) || !g0.HasScar(Scar.Vendetta) || g0.Scars.Count != 2) fails.Add("scars");
            if (g0.VendettaFaction != Faction.Wardens) fails.Add("vendettaFaction");
            if (g0.NearDeathCount != 2) fails.Add("nearDeathCount");
            // FUL-7: the DOWN state machine is transient — none of it round-trips (whitelist)
            if (g0.Downed || g0.Stabilized || g0.DownedTurns != 0
                || g0.WasDownedThisMission || g0.DownedByCls != null) fails.Add("downStatePersisted");
            if (!got.BondTally.TryGetValue(Run.BondKey("VEGA", "NOX"), out var bt) || bt != 3) fails.Add("bondTally");
            if (got.CurrentCard == null || got.CurrentCard.Objective != Objective.Hack ||
                got.CurrentCard.EnemyDelta != 2 || got.CurrentCard.Reward != RewardKind.BonusPerk)
                fails.Add("card");
            if (got.MapSeed != 424242) fails.Add("mapSeed");
            if (got.Map.Count == 0) fails.Add("mapRegen");
            if (got.MapPos != srcPos) fails.Add("mapPos");
            if (got.CurrentNode == null || got.CurrentNode.Mission != src.Mission) fails.Add("mapNode");
            if (got.HeatLevel != 5) fails.Add("heatLevel");
            if (got.PrepFaction != Faction.Legion) fails.Add("prepFaction");
            if (!got.CheckpointUsed) fails.Add("checkpointUsed");
            if (got.FinaleGuard != 2) fails.Add("finaleGuard");
            if (got.Contract != Contract.HighStakes) fails.Add("contract");
            if (got.PendingSalvageReward != 25) fails.Add("pendingSalvageReward");   // FUL-10

            // APPEND-ONLY GUARD (golden fingerprints). Every enum in PersistedEnums below is
            // stored BY ORDINAL -- a raw int in a DTO, or in meta.json's Unlocks list. Reordering,
            // removing, renaming or INSERTING a member silently re-points every save an older build
            // wrote. This used to be pinned positionally (first + last member, occasionally one in
            // the middle), which a mid-enum insertion walked straight past: inserting a perk at
            // index 5 of Perk shifted 18 ordinals, corrupted every save, and still PASSED. Hashing
            // the whole ordered member list catches any shape change at all.
            EnumShapeFails(fails);

            // meta (unlocked-max heat) round-trips through its own meta.json
            string metaSaved = File.Exists(MetaPath) ? File.ReadAllText(MetaPath) : null;
            string metaStash = null;
            try
            {
                // C6 FIX — START FROM A CLEAN META, exactly as MetaSelfTest already did.
                // This block STASHED the player's meta.json but never CLEARED it, and then asserted
                // `if (HasUnlock(1)) fails.Add("metaUnlockPhantom")` — a claim about the ABSENCE of
                // an unlock, read off whatever profile happened to be on the machine. Ordinal 1 is
                // StartBoon (STANDING ORDERS, 70 salvage, the second-cheapest unlock in the game),
                // so ANY maintainer who has bought it fails SAVETEST — and SAVETEST is on the
                // shipping gate: `scripts/publish.sh` runs it against the binary it just built and
                // REFUSES THE PUBLISH on a FAIL. A correct build, unshippable, because of the
                // publisher's own save file. Found by C6 the way a player would find it: with a
                // pre-existing profile sitting in the config directory.
                // C6 REVIEW FIX (T4): move it ASIDE rather than DELETE it. A kill -9 here used to
                // leave the player with no meta.json at all, because the only copy was a local
                // string; now it leaves meta.json.selftest-stash, whole. See StashAside.
                metaStash = StashAside(MetaPath);

                SaveMetaHeat(4);
                if (LoadMetaHeat() != 4) fails.Add("metaHeat");
                SaveMetaHeat(99);                       // clamped to the ladder ceiling on read/write
                if (LoadMetaHeat() != Heat.Max) fails.Add("metaHeatClamp");

                // W3 WAR ROOM meta round-trips (all append-only, whole-DTO r-m-w — must not clobber heat).
                // salvage add/spend
                int s0 = LoadSalvage();
                AddSalvage(50);
                if (LoadSalvage() != s0 + 50) fails.Add("metaSalvageAdd");
                if (!SpendSalvage(30) || LoadSalvage() != s0 + 20) fails.Add("metaSalvageSpend");
                if (SpendSalvage(9999)) fails.Add("metaSalvageOverspend");   // must refuse + spend nothing
                if (LoadSalvage() != s0 + 20) fails.Add("metaSalvageOverspendMutated");
                // achievements: unlock is idempotent
                if (!UnlockAchievement("TEST_ACH")) fails.Add("metaAchNew");
                if (UnlockAchievement("TEST_ACH")) fails.Add("metaAchDup");
                if (!LoadAchievements().Contains("TEST_ACH")) fails.Add("metaAchLoad");
                // unlocks: add/has
                AddUnlock(2);
                if (!HasUnlock(2)) fails.Add("metaUnlockHas");
                if (HasUnlock(1)) fails.Add("metaUnlockPhantom");
                // legends: prepend (newest first) + cap at 40
                AddLegends(new[] { new LegendDto { Name = "ALPHA", Cls = "ASSAULT", Rank = "SGT", Kills = 9, Heat = 3, Won = true } });
                AddLegends(new[] { new LegendDto { Name = "BRAVO", Cls = "RANGER", Rank = "PVT", Kills = 1, Heat = 0, Won = false } });
                var legs = LoadLegends();
                if (legs.Count < 2 || legs[0].Name != "BRAVO" || legs[1].Name != "ALPHA") fails.Add("metaLegendsPrepend");
                for (int i = 0; i < 60; i++) AddLegends(new[] { new LegendDto { Name = "F" + i } });
                if (LoadLegends().Count != 40) fails.Add("metaLegendsCap");
                // run totals
                var (r0, w0, b0) = LoadRunTotals();
                RecordRunTotals(true, 6);
                RecordRunTotals(false, 3);
                var (r1, w1, b1) = LoadRunTotals();
                if (r1 != r0 + 2 || w1 != w0 + 1 || b1 != Math.Max(b0, 6)) fails.Add("metaRunTotals");
                // whole-DTO r-m-w must NOT have clobbered heat set above (99 -> clamped Heat.Max)
                if (LoadMetaHeat() != Heat.Max) fails.Add("metaW3ClobberedHeat");
                if (LoadMetaDto().SchemaVersion != Act1Schema) fails.Add("metaSchemaVersion");
            }
            finally
            {
                UnstashAside(MetaPath, metaStash, metaSaved);
            }

            // corrupt-file armor: garbage meta.json must never be silently wiped
            string corrupt = CorruptionSelfTest();
            if (corrupt != null) fails.Add(corrupt);

            // W9: the PROFILE's "parses fine but is unusable" leg — the meta.json analogue of
            // StructureSelfTest, which covered save.json only.
            string metaStruct = MetaStructureSelfTest();
            if (metaStruct != null) fails.Add(metaStruct);

            string actFile = ActFileSelfTest();
            if (actFile != null) fails.Add(actFile);

            string old = OldSaveSelfTest();
            if (old != null) fails.Add(old);

            // D2/D5: structurally-valid-but-unusable saves, and out-of-range enum ordinals on read
            string structure = StructureSelfTest();
            if (structure != null) fails.Add(structure);

            return fails.Count == 0
                ? "SAVETEST: PASS (run round-trips squad/perks/weapon-mods/card/heat + P18's latched StartHeat (absent == pre-P18 -> falls back to the live heat); schema stamped; 13 persisted-enum fingerprints match; 6 map-generator fingerprints match; meta heat round-trips; corrupt meta stashed to .bak, rewrite clean; unusable saves stashed + un-offered; an act 2 run is stamped 3 and comes back as act 2, act 1's file is unchanged, a newer or unknown act is refused with a word; junk ordinals clamped)"
                : "SAVETEST: FAIL (" + string.Join(",", fails) + ")"
                  + (fails.Exists(f => f.StartsWith("enumShape:")) ? EnumShapeAdvice : "");
        }
        catch (Exception e) { return "SAVETEST: FAIL (exception " + e.Message + ")"; }
        finally
        {
            // C6 REVIEW FIX (T4): the restore goes through WriteAtomic like every other write in
            // this file. A bare WriteAllText here truncates the player's save.json in place — the
            // pattern this wave removed everywhere else.
            if (saved != null) { try { WriteAtomic(FilePath, saved); } catch { } }
            else Delete();
        }
    }

    // ---- APPEND-ONLY ENUM GUARD (golden fingerprints) -------------------------------------
    // FNV-1a over "<value>:<NAME>;" for every member in underlying-value order. Enum.GetValues is
    // sorted by value, so the digest covers the exact ordinal->name mapping that saves depend on.
    static uint EnumFingerprint(Type t)
    {
        uint h = 2166136261u;
        var vals = Enum.GetValues(t);
        foreach (var v in vals)
        {
            string s = Convert.ToInt64(v).ToString(System.Globalization.CultureInfo.InvariantCulture)
                       + ":" + Enum.GetName(t, v) + ";";
            foreach (char c in s) { h ^= c; h *= 16777619u; }
        }
        return h;
    }

    /// Every enum persisted by raw ordinal, with the fingerprint of its committed shape.
    /// TO ADD A MEMBER: append it at the END of the enum, run SIGHTLINE_SAVETEST=1, and paste the
    /// "actual" hash it prints in here. Anything other than an append is a save-format break.
    static readonly (Type Type, uint Golden)[] PersistedEnums =
    {
        (typeof(Objective),     0x630156D6u),   // B4 appended Steal
        (typeof(WeaponKind),    0x00BF6448u),
        (typeof(Perk),          0xEADD48BAu),
        (typeof(WeaponMod),     0xB2635D54u),
        (typeof(Trait),         0xB4F9F2EAu),
        (typeof(Boon),          0xD35220A4u),
        (typeof(SecondaryKind), 0x605C1DA5u),
        (typeof(Faction),       0x4C8FFBCFu),
        (typeof(Spec),          0xD1E12AEDu),
        (typeof(Scar),          0xB165F9D9u),
        (typeof(Contract),      0xDE2C70A4u),   // + SupplyLine StandingOrders IssuedPlating (appended at the END)
        (typeof(UpId),          0xB91027BEu),   // the one upgrade key; Perk, Boon, WeaponMod and Spec above are frozen
        (typeof(MetaUnlock),    0xE19D7A3Au),   // P18: +CombatTrials,DeepReserve,DeepStores (appended at the END)
        (typeof(RewardKind),    0x388AFEA8u),   // persisted as CardDto.Reward (raw int)
    };

    /// Guidance appended to a FAILing SAVETEST report when an enum's shape moved. Kept next to the
    /// table so the dev who trips it is told, in the failure itself, what is and is not safe.
    const string EnumShapeAdvice =
        "\n  >> A persisted enum changed shape. Ordinals ARE the save format: appending a member at "
      + "the END is safe (old saves keep their meaning); inserting, reordering, removing or renaming "
      + "one silently re-points every existing save and every meta.json profile. If you appended, "
      + "paste the actual hash above into SaveGame.PersistedEnums. If you did anything else, undo it."
      + "\n  >> A mapShape: line means Run.GenerateMap's DRAW ORDER moved. A save stores only "
      + "MapSeed and rebuilds the DAG from it, so every existing save now reloads a different "
      + "campaign — different node kinds, factions, edges, intel payouts or card deltas, and a "
      + "MapPos pointing at another mission. If the map change was deliberate, paste the actual "
      + "hashes into "
      + "SaveGame.PersistedGenerators. If it was an accidental extra rng draw, undo it.";

    static void EnumShapeFails(List<string> fails)
    {
        foreach (var (t, golden) in PersistedEnums)
        {
            uint got = EnumFingerprint(t);
            if (got != golden)
                fails.Add("enumShape:" + t.Name + " (golden 0x" + golden.ToString("X8")
                          + ", actual 0x" + got.ToString("X8") + ")");
        }
        MapShapeFails(fails);
    }

    // ---- W1: APPEND-ONLY GENERATOR GUARD (the second half of the save format) --------------
    // A save stores the campaign map as a single int — MapSeed — and REGENERATES the whole DAG
    // from it on load (`Run.GenerateMap`, which draws from a local `new Random(seed)`). So the
    // GENERATOR's draw order is as much a part of the save format as any enum ordinal, and it is
    // far easier to disturb: one extra `rng.Next()` inserted anywhere before the mid-column
    // shuffle re-deals every node kind, faction and edge in every existing save, and silently
    // re-points MapPos at a different mission. The enum guard cannot see that — it only knows
    // about types. This does for the generator what EnumFingerprint does for the enums.
    //
    // It is a hash of the REGENERATED CAMPAIGN, not of the draw sequence, so it is also the
    // natural place a legitimate map-generator change announces itself: if you meant to change the
    // map, run SAVETEST and paste the printed "actual" hashes in. If you did not, you just broke
    // saves. P13 widened "the campaign" from the DAG's shape to everything a load rebuilds from
    // MapSeed — the routing economy (node.Intel) and the card's difficulty/reward payload — after
    // THE FORK PAYS re-priced every node in the game with all three goldens green.
    static uint MapFingerprint(int seed, int rule, int act) => MapFingerprint(new Run { MapRule = rule, Act = act }, seed);
    static uint MapFingerprint(Run r, int seed)
    {
        r.GenerateMap(seed);
        uint h = 2166136261u;
        void Feed(string s) { foreach (char c in s) { h ^= c; h *= 16777619u; } }
        foreach (var n in r.Map)
        {
            Feed(n.Col + "," + n.Row + "," + n.RowCount + "," + (int)n.Kind + "," + (int)n.Faction
                 + "," + (n.Card != null ? (int)n.Card.Objective : -1) + ":");
            // P13: the node's REGENERATED PAYLOAD, not just its shape. See the note above — a save
            // stores MapSeed and rebuilds Intel and the whole MissionCard from it, so a change to
            // either re-prices or re-difficulties every campaign already on disk. Both were invisible
            // here until P13: THE FORK PAYS moved Run.DepthBase 10 -> 12, gave SUPPLY a -6 discount,
            // ELITE a +14 premium and a PITCHED fight a +8 class price — every node's payout — and
            // all three goldens below passed unchanged, because this hash fed only Objective.
            // RewardText is deliberately NOT fed: it is a display string, and a copy edit is not a
            // save-format change.
            Feed((n.Card != null
                    ? n.Card.ModName + "," + n.Card.EnemyDelta + "," + n.Card.StatDelta
                      + "," + (int)n.Card.Reward
                    : "-") + "," + n.Intel + ":");
            foreach (int e in n.Next) Feed(e + "|");
            Feed(";");
        }
        return h;
    }

    /// Three fixed seeds' committed map shapes. Three, not one, because a single seed can miss a
    /// change that only shows up at a particular column count (GenerateMap deals 2 OR 3 nodes per
    /// mid column) or when the event/anchor/escort placement collides.
    static readonly (int Rule, int Seed, uint Golden, int Act)[] PersistedGenerators =
    {
        // P13 re-goldened: the hash was widened to feed each node's Intel and its MissionCard's
        // ModName/EnemyDelta/StatDelta/Reward (see MapFingerprint). The MAP ITSELF did not move —
        // the pre-P13 hashes were 0xC169C99E / 0xEC48647A / 0x5CE96D55 over the same three DAGs.
        // C1: re-pinned for the TEN-mission run (SIGHTLINE_RUNLENGTH=6 reproduces the old three)
        (0, 1,       0xABFFB0B6u, 1),
        (0, 424242,  0x73FC6109u, 1),
        (0, 31337,   0x21651BF5u, 1),
        // Run.MapRule 1. A rule that has shipped never changes: a new one gets a new number and three rows more.
        (1, 1,       0xB5042027u, 1),
        (1, 424242,  0xCC02FA36u, 1),
        (1, 31337,   0xE54C0723u, 1),
        // Run.MapRule 2: the map of rule 1, other ground floors in act 2 (TowerFingerprint)
        (2, 1,       0xB5042027u, 1),
        (2, 424242,  0xCC02FA36u, 1),
        (2, 31337,   0xE54C0723u, 1),
        // the same in act 2, and Run.MapRule 3: act 1 as it was, act 2 without SABOTAGE
        (2, 1,       0xB5042027u, 2),
        (2, 424242,  0xCC02FA36u, 2),
        (2, 31337,   0xE54C0723u, 2),
        (3, 1,       0xB5042027u, 1),
        (3, 424242,  0xCC02FA36u, 1),
        (3, 31337,   0xE54C0723u, 1),
        (3, 1,       0xB5346D09u, 2),
        (3, 424242,  0x9CC153DBu, 2),
        (3, 31337,   0x33DE9D54u, 2),
        // Run.MapRule 4: the map of rule 3, other rooms under the roof in act 2 (TowerFingerprint)
        (4, 1,       0xB5042027u, 1),
        (4, 424242,  0xCC02FA36u, 1),
        (4, 31337,   0xE54C0723u, 1),
        (4, 1,       0xB5346D09u, 2),
        (4, 424242,  0x9CC153DBu, 2),
        (4, 31337,   0x33DE9D54u, 2),
        // Run.MapRule 5: the buildings of rule 4; other tasks here and there and another pay
        (5, 1,       0xF49E9006u, 1),
        (5, 424242,  0x5A6ED314u, 1),
        (5, 31337,   0xFA04C28Cu, 1),
        (5, 1,       0x8EC6A277u, 2),
        (5, 424242,  0x6421181Cu, 2),
        (5, 31337,   0xF966AF9Au, 2),
        // Run.MapRule 6: the map of rule 5, and events have a mission behind them
        (6, 1,       0x62D7EB0Du, 1),
        (6, 424242,  0x71C822BBu, 1),
        (6, 31337,   0xC4AEFE6Fu, 1),
        (6, 1,       0xEE911D3Bu, 2),
        (6, 424242,  0xB0A2D784u, 2),
        (6, 31337,   0xFD30AF58u, 2),
    };

    /// The buildings of act 2 under a rule: a mission saved in one is built again from the seed.
    static uint TowerFingerprint(int rule)
    {
        uint h = 2166136261u;
        foreach (int seed in new[] { 1, 424242, 31337 }) for (int m = 1; m < 10; m++) foreach (var o in new[] { Objective.Eliminate, Objective.Hack }) foreach (bool again in new[] { false, true })
            foreach (char c in string.Join(">", Sightline.Mission.TowerFloorNames(seed, m, o, 2, rule, again) ?? Array.Empty<string>()) + ";") { h ^= c; h *= 16777619u; }
        return h;
    }

    /// For MAPCHOICETEST: a file of before Run.MapRule brings back the map it had, a new one the map it started with.
    internal static List<string> MapRuleFails()
    {
        var fails = new List<string>(); void Must(bool ok, string what) { if (!ok) fails.Add(what); }
        void Same(Run back, int seed, int rule, string what)
        {
            var made = new Run { MapRule = rule, Act = back.Act }; uint want = MapFingerprint(made, seed);
            string Read(Run r) => string.Join(";", r.Map.Select(n => $"{n.Id} {n.Kind} {n.Faction} {n.Card.Objective} {n.Intel} {string.Join(",", n.Next)} {string.Join(",", n.Answers)}"));
            Must(back.MapSeed == seed && back.MapRule == rule && Read(back) == Read(made) && MapFingerprint(new Run { MapRule = back.MapRule, Act = back.Act }, seed) == want, what);
        }
        Must(!OldSave.Contains("MapRule"), "the old file is not old");
        var old = FromText(OldSave); Same(old, old.MapSeed, 0, "an old file does not bring back its map");
        Same(FromText(Text(old)), old.MapSeed, 0, "an old campaign saved again does not keep its map");
        Must(!Text(old).Contains("MapRule"), "an old campaign saved again is not the file it was");
        foreach (int act in new[] { 1, 2 }) { var now = new Run { Act = act }; now.Start(); Same(FromText(Text(now)), now.MapSeed, Run.NewMapRule, $"act {act}: a new campaign does not bring back its map"); }
        // a campaign of act 2 begun when towers still had a SABOTAGE keeps every one of them
        for (int rule = 0; rule < 3; rule++)
        {
            int charges = 0;
            for (int seed = 4711; seed < 4721; seed++)
            {
                var had = new Run { Act = 2, MapRule = rule, MapSeed = seed }; had.GenerateMap(seed);
                var again = FromText(Text(had)); Same(again, seed, rule, $"act 2 by rule {rule}, seed {seed}: a saved campaign does not bring back its map");
                charges += again.Act == 2 ? again.Map.Count(n => n.Card.Objective == Objective.Sabotage) : 0;
            }
            Must(charges > 5, $"act 2 by rule {rule}: {charges} SABOTAGEs on ten saved maps");
        }
        // a campaign begun when PITCHED paid 8 more keeps its tasks and its pay
        foreach (int act in new[] { 1, 2 }) for (int seed = 4711; seed < 4721; seed++)
        {
            var had = new Run { Act = act, MapRule = 4, MapSeed = seed }; had.GenerateMap(seed); var again = FromText(Text(had));
            Same(again, seed, 4, $"act {act} by rule 4, seed {seed}: a saved campaign does not bring back its map");
            Must(again.Map.All(n => n.TaskPay == null), $"act {act} by rule 4, seed {seed}: paid by the task");
        }
        return fails;
    }

    static void MapShapeFails(List<string> fails)
    {
        foreach (var (rule, golden) in new[] { (0, 0x22C442A6u), (1, 0x95307DFFu), (2, 0xD760FC4Fu), (3, 0xD760FC4Fu), (4, 0x58E50496u), (5, 0x58E50496u), (6, 0x58E50496u) })
            if (TowerFingerprint(rule) is var towers && towers != golden) fails.Add($"towerShape:rule{rule} (golden 0x{golden:X8}, actual 0x{towers:X8})");
        foreach (var (rule, seed, golden, act) in PersistedGenerators)
        {
            uint got = MapFingerprint(seed, rule, act);
            if (got != golden)
                fails.Add("mapShape:rule" + rule + ":act" + act + ":seed" + seed + " (golden 0x" + golden.ToString("X8")
                          + ", actual 0x" + got.ToString("X8") + ")");
        }
    }

    /// D2 + D5 armor (dispatched from inside SelfTest, so SAVETEST covers both).
    /// D2: a save that PARSES but cannot produce a resumable run (`null`, `{}`, a renamed/emptied
    /// Squad key) must be treated exactly like an unparseable one -- stashed to save.json.bak and
    /// removed -- so SaveGame.Exists goes false and the intro stops drawing a CONTINUE button that
    /// silently does nothing. D5: out-of-range enum ordinals from a hand-edited or newer-build save
    /// must not reach gameplay (an unknown Objective used to run the mission as Evac, i.e. with an
    /// unreachable win condition). Snapshots and restores save.json + save.json.bak.
    /// Returns null on success, else a short failure tag.
    static string StructureSelfTest()
    {
        string bakPath = FilePath + ".bak";
        string saved = File.Exists(FilePath) ? File.ReadAllText(FilePath) : null;
        string bakSaved = File.Exists(bakPath) ? File.ReadAllText(bakPath) : null;
        try
        {
            Directory.CreateDirectory(Dir);

            // --- D2: each of these parses cleanly and yields no usable run.
            var dead = new (string Tag, string Json)[]
            {
                ("null",     "null"),
                ("empty",    "{}"),
                ("noSquad",  "{ \"Mission\": 3, \"Intel\": 5, \"Roster\": [] }"),
                ("emptySquad", "{ \"Mission\": 3, \"Squad\": [] }"),
            };
            foreach (var (tag, json) in dead)
            {
                try { if (File.Exists(bakPath)) File.Delete(bakPath); } catch { }
                File.WriteAllText(FilePath, json);
                InvalidateExistsCache();
                if (Exists) return "deadSaveStillOffered:" + tag;          // CONTINUE must not be drawn
                if (File.Exists(FilePath)) return "deadSaveNotRemoved:" + tag;
                if (!File.Exists(bakPath) || File.ReadAllText(bakPath) != json)
                    return "deadSaveEvidenceLost:" + tag;                  // bytes preserved verbatim
            }

            // --- D5: a well-formed save carrying impossible ordinals loads, clamps, and drops junk.
            var probe = new Run { Mission = 2, Intel = 1 };
            probe.Squad.Add(new Unit
            {
                Name = "PROBE", Cls = "ASSAULT", Team = Team.Player, Hp = 5, MaxHp = 5,
                Aim = 65, Mobility = 6, Weapon = Weapon.Make(WeaponKind.Rifle),
            });
            probe.CurrentCard = new MissionCard { Objective = Objective.Hack, Reward = RewardKind.None };
            Save(probe);
            string text = File.ReadAllText(FilePath);
            var doc = JsonSerializer.Deserialize(text, SaveJson.Default.RunDto);
            doc.Card.Objective = 99;                 // no such objective in ANY build
            doc.Card.Reward = -5;
            doc.Squad[0].Weapon = 999;
            // the lists of an older save, then (below) the same junk in today's one list
            doc.Squad[0].Ups = null; doc.Doctrines = null;
            doc.Squad[0].Spec = -1;
            doc.Squad[0].Perks = new List<int> { 0, 999, -5 };
            doc.Squad[0].Traits = new List<int> { 12345 };
            doc.Squad[0].Scars = new List<int> { -2 };
            doc.PrepFaction = 77; doc.Contract = 77;
            doc.ActiveBoons = new List<int> { 0, 4242 };
            File.WriteAllText(FilePath, JsonSerializer.Serialize(doc, SaveJson.Default.RunDto));
            InvalidateExistsCache();
            var back = Load();
            if (back == null) return "junkOrdinalsRejectedWholeSave";      // must degrade, not discard
            if (back.CurrentCard.Objective != Objective.Eliminate) return "junkObjectiveNotClamped";
            if (back.CurrentCard.Reward != RewardKind.None) return "junkRewardNotClamped";
            var pu = back.Squad[0];
            if (pu.Weapon.Kind != WeaponKind.Rifle) return "junkWeaponNotClamped";
            if (pu.Spec != Spec.None) return "junkSpecNotClamped";
            if (pu.Perks.Count != 1 || pu.Perks[0] != Perk.LockOn) return "junkPerksNotFiltered";
            if (pu.Traits.Count != 0) return "junkTraitsNotFiltered";
            if (pu.Scars.Count != 0) return "junkScarsNotFiltered";
            if (back.PrepFaction != Faction.None || back.Contract != Contract.None)
                return "junkRunEnumsNotClamped";
            if (back.ActiveBoons.Count != 1 || back.ActiveBoons[0] != Boon.Marksmen)
                return "junkBoonsNotFiltered";
            // unknown, negative, doubled, a doctrine on a soldier, a second fork, a soldier's perk as a doctrine
            doc.Squad[0].Ups = new List<int> { 1, 9999, -5, 1, 100, 301, 302, 70000 };
            doc.Doctrines = new List<int> { 1, 100, 4242 };
            File.WriteAllText(FilePath, JsonSerializer.Serialize(doc, SaveJson.Default.RunDto));
            InvalidateExistsCache();
            back = Load();
            if (back == null) return "junkUpsRejectedWholeSave";
            if (!back.Squad[0].Ups.SequenceEqual(new[] { UpId.LockOn, UpId.Breacher })) return "junkUps:" + string.Join("/", back.Squad[0].Ups);
            if (!back.Doctrines.SequenceEqual(new[] { UpId.Marksmen })) return "junkDoctrines";
            return null;
        }
        catch (Exception e) { return "structureException:" + e.GetType().Name; }
        finally
        {
            if (saved != null) { try { WriteAtomic(FilePath, saved); } catch { } }   // P13: atomic, like every other write here
            else { try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { } }
            if (bakSaved != null) { try { WriteAtomic(bakPath, bakSaved); } catch { } }   // P13: atomic
            else { try { if (File.Exists(bakPath)) File.Delete(bakPath); } catch { } }
            InvalidateExistsCache();
        }
    }

    /// W9 THE REPAIR — the HOSTILE-meta.json leg (dispatched from SelfTest, so SAVETEST covers it).
    ///
    /// THE GAP THIS CLOSES: no self-test in the project has ever read a meta.json it did not itself
    /// WRITE. VETTEST/METATEST/SAVETEST all delete-or-stash the real file first and then write their
    /// own fixture through EnshrineVeterans/AddLegends, which structurally cannot emit a null element;
    /// CorruptionSelfTest was the only hostile-meta input and it feeds exactly one shape, an
    /// UNPARSEABLE string. The parses-fine-but-is-unusable class — StructureSelfTest's whole subject —
    /// was tested for save.json and not for the file holding ALL permanent progress. Three shapes in
    /// that class each ended the process with an unhandled exception on a primary entry button.
    ///
    /// Each leg writes RAW BYTES to meta.json (never the writer), then drives the REAL consumer:
    /// LoadVeterans -> Run.GenerateDraftPool (the NEW CAMPAIGN path) and LoadLegends (the WAR ROOM
    /// path). Snapshots and restores meta.json + meta.json.bak like its siblings.
    static string MetaStructureSelfTest()
    {
        string bakPath = MetaPath + ".bak";
        string metaSaved = File.Exists(MetaPath) ? File.ReadAllText(MetaPath) : null;
        string bakSaved = File.Exists(bakPath) ? File.ReadAllText(bakPath) : null;
        bool stashSaved = _metaEvidenceStashed;
        try
        {
            Directory.CreateDirectory(Dir);

            // (1) a NULL element in Veterans — used to NRE inside FromUnitDto, on NEW CAMPAIGN.
            File.WriteAllText(MetaPath, "{\"Salvage\":250,\"MaxHeat\":4,\"Veterans\":[null]}");
            var v1 = LoadVeterans();
            if (v1 == null || v1.Count != 0) return "metaNullVeteranNotDropped";
            if (Run.GenerateDraftPool(v1, 2, false).Count == 0) return "metaNullVeteranNoPool";
            if (LoadSalvage() != 250) return "metaNullVeteranLostSalvage";   // the survivable rest still loads

            // (2) a veteran with a NULL Cls — used to throw ArgumentNullException on a Dictionary
            //     key inside Run.GenerateDraftPool, on NEW CAMPAIGN.
            File.WriteAllText(MetaPath,
                "{\"Veterans\":[{\"Name\":\"VEGA\",\"Cls\":null,\"Hp\":9,\"MaxHp\":9,\"Aim\":70,\"Mobility\":7," +
                "\"Weapon\":0,\"Kills\":5,\"Rank\":2}]}");
            var v2 = LoadVeterans();
            if (v2.Count != 0) return "metaNullClsNotDropped";
            if (Run.GenerateDraftPool(v2, 2, false).Count == 0) return "metaNullClsNoPool";
            // and the same shape must survive even if it reaches the pool builder by another route
            Run.GenerateDraftPool(new List<Unit> { null, new Unit { Name = "X", Cls = null } }, 2, false);

            // (3) a NULL element in Legends — used to NRE in Hud.AchProgress, in the WAR ROOM DRAW
            //     path (unavoidable the frame the screen opens).
            File.WriteAllText(MetaPath,
                "{\"Salvage\":250,\"Legends\":[null,{\"Name\":\"NOX\",\"Cls\":\"RANGER\",\"Rank\":\"SGT\"," +
                "\"Kills\":4,\"Heat\":2,\"Won\":true}]}");
            var lg = LoadLegends();
            if (lg.Count != 1 || lg[0] == null || lg[0].Name != "NOX") return "metaNullLegendNotDropped";

            // (4) null STRINGS on an otherwise-fine legend: kept (display-only) but coalesced, so no
            //     draw site can fault on them.
            File.WriteAllText(MetaPath, "{\"Legends\":[{\"Name\":null,\"Cls\":null,\"Rank\":null,\"Won\":true}]}");
            var lg2 = LoadLegends();
            if (lg2.Count != 1 || lg2[0].Name == null || lg2[0].Cls == null || lg2[0].Rank == null)
                return "metaNullLegendStringsNotCoalesced";

            // (5) an empty-string achievement id must not survive into the profile.
            File.WriteAllText(MetaPath, "{\"Achievements\":[\"\",null,\"FIRST_WIN\"]}");
            var ach = LoadAchievements();
            if (ach.Count != 1 || ach[0] != "FIRST_WIN") return "metaBlankAchievementNotDropped";

            // (6) THE SCHEMA POLICY, PINNED. meta is deliberately FORWARD-TOLERANT (see LoadMetaDto):
            //     a future-stamped profile still LOADS — refusing it would blank a career — but it is
            //     copied to meta.json.bak before this build's first write-back can drop fields it
            //     cannot see. Both halves are asserted so the asymmetry with Load() stays a decision.
            _metaEvidenceStashed = false;
            try { if (File.Exists(bakPath)) File.Delete(bakPath); } catch { }
            string future = "{\"SchemaVersion\":999,\"MaxHeat\":4,\"Salvage\":500}";
            File.WriteAllText(MetaPath, future);
            if (LoadSalvage() != 500) return "metaFutureSchemaRefused";        // forward-tolerant: still read
            if (LoadMetaHeat() != 4) return "metaFutureSchemaHeatLost";
            if (!File.Exists(bakPath) || File.ReadAllText(bakPath) != future)
                return "metaFutureSchemaNotPreserved";                          // ...but preserved first
            if (!File.Exists(MetaPath) || File.ReadAllText(MetaPath) != future)
                return "metaFutureSchemaStashedAway";                           // COPY, not move

            return null;
        }
        catch (Exception e) { return "metaStructureException:" + e.GetType().Name; }
        finally
        {
            _metaEvidenceStashed = stashSaved;
            if (metaSaved != null) { try { WriteAtomic(MetaPath, metaSaved); } catch { } }   // P13: atomic
            else { try { if (File.Exists(MetaPath)) File.Delete(MetaPath); } catch { } }
            if (bakSaved != null) { try { WriteAtomic(bakPath, bakSaved); } catch { } }   // P13: atomic
            else { try { if (File.Exists(bakPath)) File.Delete(bakPath); } catch { } }
        }
    }

    /// Corrupt-meta recovery check (dispatched from inside SelfTest, so SAVETEST covers it).
    /// A garbage meta.json must (a) read as a fresh profile (heat 0), (b) be stashed to
    /// meta.json.bak instead of destroyed, and (c) the next read-modify-write must land a
    /// clean reparsable meta.json (the atomic path) while the .bak still holds the garbage.
    /// Returns null on success, else a short failure tag for the SAVETEST fails list.
    /// Snapshots BOTH meta.json and any pre-existing meta.json.bak (a user's real crash
    /// evidence) and restores/deletes everything test-created in the finally.
    static string CorruptionSelfTest()
    {
        const string garbage = "{ this is *not* json ]]] ";
        string bakPath = MetaPath + ".bak";
        string metaSaved = File.Exists(MetaPath) ? File.ReadAllText(MetaPath) : null;
        string bakSaved = File.Exists(bakPath) ? File.ReadAllText(bakPath) : null;
        bool stashSaved = _metaEvidenceStashed;
        try
        {
            Directory.CreateDirectory(Dir);
            _metaEvidenceStashed = false;   // exercise the stash path regardless of session history
            File.WriteAllText(MetaPath, garbage);
            if (LoadMetaHeat() != 0) return "corruptMetaNotFresh";              // garbage reads as a fresh profile
            SaveMetaHeat(2);                                                    // the read-modify-write that used to wipe silently
            if (LoadMetaHeat() != 2) return "corruptMetaRewriteUnreadable";     // rewrite reparses clean
            if (!File.Exists(bakPath) || File.ReadAllText(bakPath) != garbage)
                return "corruptMetaEvidenceLost";                               // .bak holds the exact corrupt bytes
            return null;
        }
        catch (Exception e) { return "corruptMetaException:" + e.GetType().Name; }
        finally
        {
            _metaEvidenceStashed = stashSaved;
            if (metaSaved != null) { try { WriteAtomic(MetaPath, metaSaved); } catch { } }   // P13: atomic
            else { try { if (File.Exists(MetaPath)) File.Delete(MetaPath); } catch { } }
            if (bakSaved != null) { try { WriteAtomic(bakPath, bakSaved); } catch { } }   // P13: atomic
            else { try { if (File.Exists(bakPath)) File.Delete(bakPath); } catch { } }
            try { if (File.Exists(MetaPath + ".tmp")) File.Delete(MetaPath + ".tmp"); } catch { }
        }
    }
}
