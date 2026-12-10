using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Ovion
{
    /// <summary>What a backup file is.</summary>
    public enum SaveBackupKind
    {
        /// <summary>Copy of the slot taken automatically before it was overwritten.</summary>
        Rotating,
        /// <summary>A save from another format (e.g. V1), kept forever before the first save in the new format.</summary>
        OriginalFormat,
        /// <summary>A file that could not be parsed, kept so nothing is ever thrown away silently.</summary>
        Unreadable
    }

    public struct SaveBackupInfo
    {
        public string path;
        public SaveBackupKind kind;
        /// <summary>Save format inside the file (-1 when unreadable).</summary>
        public int version;
        public DateTime writtenUtc;
    }

    /// <summary>
    /// Reads and writes versioned JSON saves.
    ///  • Writes are atomic (temp file + replace) with a .bak copy of the previous save.
    ///  • Every overwrite also keeps a rotating, timestamped backup (newest <see cref="MaxRotatingBackups"/>).
    ///  • A save written by a different format (V1, or a newer build) is copied to
    ///    Backups/&lt;slot&gt;/original-v&lt;N&gt;.json before it is first overwritten, and that copy is never replaced.
    ///  • Loading falls back main → .bak → rotating backups, newest first.
    /// Layout:  Saves/slot1.json, Saves/slot1.json.bak, Saves/Backups/slot1/*.json
    /// </summary>
    public static class SaveManager
    {
        public const string AutoSlot = "autosave";
        public static readonly string[] ManualSlots = { "slot1", "slot2", "slot3" };
        public const int MaxRotatingBackups = 5;
        private const string RotatingPrefix = "auto-";
        private const string OriginalPrefix = "original-v";
        private const string UnreadablePrefix = "unreadable-";

        private static string _directoryOverride;

        /// <summary>Directory containing save files. Tests can redirect it.</summary>
        public static string Directory
        {
            get => _directoryOverride ?? Path.Combine(Application.persistentDataPath, "Saves");
            set => _directoryOverride = value;
        }

        public static string PathFor(string slot) => Path.Combine(Directory, Sanitize(slot) + ".json");

        public static string BackupDirectoryFor(string slot) => Path.Combine(Directory, "Backups", Sanitize(slot));

        private static string Sanitize(string slot)
        {
            if (string.IsNullOrWhiteSpace(slot)) return "slot";
            foreach (char c in Path.GetInvalidFileNameChars()) slot = slot.Replace(c, '_');
            return slot.Trim();
        }

        public static bool Exists(string slot) => File.Exists(PathFor(slot));

        // ------------------------------------------------------------------ Header

        /// <summary>Just the fields needed to decide how to treat a file, without loading the whole save.</summary>
        [Serializable]
        private sealed class SaveHeader
        {
            public int version = -1;
            public string gameVersion = "";
        }

        /// <summary>Save format stored in a file: 1 for V1 (also for pre-release files without a version), -1 if unreadable.</summary>
        public static int ReadFileVersion(string path) => ReadHeader(path, out _);

        private static int ReadHeader(string path, out string gameVersion)
        {
            gameVersion = "";
            try
            {
                if (!File.Exists(path)) return -1;
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return -1;
                return ParseHeader(json, out gameVersion);
            }
            catch
            {
                return -1;
            }
        }

        private static int ParseHeader(string json, out string gameVersion)
        {
            var h = JsonUtility.FromJson<SaveHeader>(json);
            gameVersion = h?.gameVersion ?? "";
            if (h == null) return -1;
            // Pre-release V1 files had no version field (missing → -1 here, or written as 0).
            return h.version <= 0 ? 1 : h.version;
        }

        // ------------------------------------------------------------------ Save

        public static bool Save(string slot, SaveData data)
        {
            if (data == null) return false;
            try
            {
                System.IO.Directory.CreateDirectory(Directory);
                data.version = SaveData.CurrentVersion;
                data.gameVersion = OvionVersion.Game;
                data.slotName = slot;
                data.savedAtUtc = DateTime.UtcNow.ToString("o");
                string json = JsonUtility.ToJson(data, true);
                string path = PathFor(slot);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(path))
                {
                    ProtectExisting(slot, path);
                    File.Copy(path, path + ".bak", true);
                    File.Delete(path);
                }
                File.Move(tmp, path);
                GameEvents.RaiseGameSaved(slot);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[OVION] Save to '{slot}' failed: {e.Message}");
                return false;
            }
        }

        /// <summary>Copies the file that is about to be replaced into the slot's backup folder.</summary>
        private static void ProtectExisting(string slot, string path)
        {
            string dir = BackupDirectoryFor(slot);
            System.IO.Directory.CreateDirectory(dir);
            int fileVersion = ReadHeader(path, out string oldGameVersion);
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'");

            if (fileVersion < 0)
            {
                string target = UniquePath(dir, UnreadablePrefix + stamp);
                File.Copy(path, target, false);
                Debug.LogWarning($"[OVION] Save '{slot}' was unreadable; kept a copy at {target}");
            }
            else if (fileVersion != SaveData.CurrentVersion)
            {
                // First save in a new format: keep the original forever. If an original of this
                // format already exists and differs (e.g. the slot was played in V1 again), keep both.
                string target = Path.Combine(dir, OriginalPrefix + fileVersion + ".json");
                if (File.Exists(target) && !SameContent(target, path))
                    target = UniquePath(dir, OriginalPrefix + fileVersion + "-" + stamp);
                if (!File.Exists(target))
                {
                    File.Copy(path, target, false);
                    string from = string.IsNullOrEmpty(oldGameVersion) ? "v" + fileVersion : oldGameVersion;
                    Debug.Log($"[OVION] Preserved original {from} save of '{slot}' at {target}");
                }
            }

            File.Copy(path, UniquePath(dir, RotatingPrefix + stamp), false);
            PruneRotating(dir);
        }

        /// <summary>
        /// "&lt;stem&gt;-NN.json" that does not exist yet. The counter is always present so names written in
        /// the same millisecond still sort in creation order.
        /// </summary>
        private static string UniquePath(string dir, string stem)
        {
            for (int i = 0; i < 1000; i++)
            {
                string p = Path.Combine(dir, $"{stem}-{i:000}.json");
                if (!File.Exists(p)) return p;
            }
            throw new IOException("Too many backups written in the same millisecond: " + stem);
        }

        private static bool SameContent(string a, string b)
        {
            var fa = new FileInfo(a);
            var fb = new FileInfo(b);
            if (fa.Length != fb.Length) return false;
            return File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));
        }

        private static void PruneRotating(string dir)
        {
            var rotating = System.IO.Directory.GetFiles(dir, RotatingPrefix + "*.json")
                .OrderByDescending(Path.GetFileName, StringComparer.Ordinal) // timestamps sort lexically
                .ToList();
            for (int i = MaxRotatingBackups; i < rotating.Count; i++)
            {
                try { File.Delete(rotating[i]); }
                catch (Exception e) { Debug.LogWarning($"[OVION] Could not prune backup '{rotating[i]}': {e.Message}"); }
            }
        }

        // ------------------------------------------------------------------ Load

        /// <summary>
        /// Loads a slot, migrating older formats in memory. Falls back to the .bak file and then to the
        /// rotating backups if the main file is unreadable. Returns null if nothing usable exists or the
        /// save is from a newer build.
        /// </summary>
        public static SaveData Load(string slot)
        {
            string path = PathFor(slot);
            var data = TryRead(path);
            if (data != null) return data;
            if (ReadFileVersion(path) > SaveData.CurrentVersion) return null; // newer build: do not fall back to older copies

            if (File.Exists(path + ".bak"))
            {
                data = TryRead(path + ".bak");
                if (data != null)
                {
                    Debug.LogWarning($"[OVION] Save '{slot}' unreadable, using .bak copy.");
                    return data;
                }
            }
            foreach (var b in ListBackups(slot))
            {
                if (b.kind != SaveBackupKind.Rotating) continue;
                data = TryRead(b.path);
                if (data != null)
                {
                    Debug.LogWarning($"[OVION] Save '{slot}' unreadable, recovered from backup {Path.GetFileName(b.path)}.");
                    return data;
                }
            }
            return null;
        }

        private static SaveData TryRead(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json)) return null;
                var data = JsonUtility.FromJson<SaveData>(json);
                if (data == null) return null;
                // Fields missing from the file keep their C# initialisers (version = current format),
                // so take the format from the file itself or an unversioned file would skip migration.
                data.version = ParseHeader(json, out _);
                if (!Migrate(data)) return null;
                Validate(data);
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[OVION] Could not read save '{path}': {e.Message}");
                return null;
            }
        }

        /// <summary>Upgrades older save versions in place. Returns false for unsupported (newer) saves.</summary>
        public static bool Migrate(SaveData data)
        {
            if (data.version > SaveData.CurrentVersion)
            {
                Debug.LogWarning($"[OVION] Save version {data.version} is newer than this build ({SaveData.CurrentVersion}).");
                return false;
            }
            if (data.version <= 0) data.version = 1; // pre-release saves had no version field

            if (data.version == 1)
            {
                // V1 → V2. V1 fields are unchanged; V1 worlds keep the bounded V1 terrain so their
                // buildings, depleted nodes and positions still line up with the ground.
                data.originalVersion = 1;
                data.migratedFromGameVersion = string.IsNullOrEmpty(data.gameVersion) ? "1.0.0" : data.gameVersion;
                data.worldGenVersion = WorldGenVersions.V1Region;
                data.version = 2;
            }

            if (data.worldGenVersion <= 0) data.worldGenVersion = WorldGenVersions.V1Region;
            // The bounded 512 m V1 region becomes endless: V3 keeps the region's centre exactly as it was
            // (buildings and positions still line up) and continues the world beyond its old coast.
            if (data.worldGenVersion == WorldGenVersions.V1Region) data.worldGenVersion = WorldGenVersions.V3ExpandedRegion;
            if (!WorldGenVersions.IsSupported(data.worldGenVersion))
            {
                Debug.LogWarning($"[OVION] Save uses world generator {data.worldGenVersion}, which this build does not have.");
                return false;
            }
            return true;
        }

        /// <summary>Repairs invalid values so a hand-edited or partially corrupt save still loads.</summary>
        public static void Validate(SaveData d)
        {
            if (d.player == null) d.player = new PlayerSave();
            if (d.inventory == null) d.inventory = new List<ItemStack>();
            if (d.equipment == null) d.equipment = new List<EquipSaveEntry>();
            if (d.spells == null) d.spells = new List<SpellSave>();
            if (d.buildings == null) d.buildings = new List<BuildingSave>();
            if (d.depletedNodes == null) d.depletedNodes = new List<DepletedNodeSave>();
            if (d.progression == null) d.progression = new ProgressionSave();
            if (d.progression.discoveredBiomes == null) d.progression.discoveredBiomes = new List<string>();
            if (d.originalVersion <= 0) d.originalVersion = d.version;
            d.timeOfDay = Mathf.Repeat(d.timeOfDay, 24f);
            d.day = Mathf.Max(1, d.day);
            if (float.IsNaN(d.player.position.x) || float.IsNaN(d.player.position.y) || float.IsNaN(d.player.position.z))
                d.player.position = Vector3.zero;
            d.player.health = Mathf.Clamp(d.player.health, 1f, 10000f);
            d.selectedHotbar = Mathf.Clamp(d.selectedHotbar, 0, PlayerInventory.HotbarSize - 1);
        }

        // ------------------------------------------------------------------ Backups

        /// <summary>All backups of a slot, newest first.</summary>
        public static List<SaveBackupInfo> ListBackups(string slot)
        {
            var list = new List<SaveBackupInfo>();
            string dir = BackupDirectoryFor(slot);
            if (!System.IO.Directory.Exists(dir)) return list;
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.json"))
            {
                string name = Path.GetFileName(f);
                var kind = name.StartsWith(OriginalPrefix, StringComparison.Ordinal) ? SaveBackupKind.OriginalFormat
                    : name.StartsWith(UnreadablePrefix, StringComparison.Ordinal) ? SaveBackupKind.Unreadable
                    : SaveBackupKind.Rotating;
                DateTime t;
                try { t = File.GetLastWriteTimeUtc(f); } catch { t = DateTime.MinValue; }
                list.Add(new SaveBackupInfo { path = f, kind = kind, version = ReadFileVersion(f), writtenUtc = t });
            }
            // Rotating names embed a sortable timestamp; copies keep the source's write time, so sort by name.
            list.Sort((a, b) => string.CompareOrdinal(Path.GetFileName(b.path), Path.GetFileName(a.path)));
            return list;
        }

        /// <summary>
        /// Makes a backup the slot's current save. The save being replaced is itself backed up first.
        /// Fails (and changes nothing) if the backup cannot be loaded by this build.
        /// </summary>
        public static bool RestoreBackup(string slot, string backupPath)
        {
            try
            {
                if (TryRead(backupPath) == null)
                {
                    Debug.LogWarning($"[OVION] Backup '{backupPath}' cannot be loaded; not restored.");
                    return false;
                }
                System.IO.Directory.CreateDirectory(Directory);
                string path = PathFor(slot);
                string tmp = path + ".tmp";
                File.Copy(backupPath, tmp, true);
                if (File.Exists(path))
                {
                    ProtectExisting(slot, path);
                    File.Copy(path, path + ".bak", true);
                    File.Delete(path);
                }
                File.Move(tmp, path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[OVION] Could not restore backup to '{slot}': {e.Message}");
                return false;
            }
        }

        /// <summary>
        /// Deletes the slot's save (and its .bak). The Backups folder is kept on purpose so a mistaken
        /// delete can still be recovered with <see cref="RestoreBackup"/>.
        /// </summary>
        public static bool Delete(string slot)
        {
            try
            {
                string path = PathFor(slot);
                if (File.Exists(path))
                {
                    // Keep the deleted save as the newest rotating backup.
                    ProtectExisting(slot, path);
                    File.Delete(path);
                }
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
                if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[OVION] Could not delete save '{slot}': {e.Message}");
                return false;
            }
        }

        // ------------------------------------------------------------------ Slot info

        public static SaveSlotInfo GetInfo(string slot)
        {
            var info = new SaveSlotInfo { slot = slot, exists = Exists(slot) };
            if (!info.exists) return info;
            string path = PathFor(slot);
            info.fileVersion = ReadHeader(path, out info.gameVersion);
            info.tooNew = info.fileVersion > SaveData.CurrentVersion;
            info.needsMigration = info.fileVersion > 0 && info.fileVersion < SaveData.CurrentVersion;
            try { info.lastWrite = File.GetLastWriteTimeUtc(path); } catch { info.lastWrite = DateTime.MinValue; }
            var d = info.tooNew ? null : Load(slot);
            info.loadable = d != null;
            if (d == null) return info;
            info.savedAtUtc = d.savedAtUtc;
            info.day = d.day;
            info.timeOfDay = d.timeOfDay;
            info.seedText = string.IsNullOrEmpty(d.seedText) ? d.worldSeed.ToString() : d.seedText;
            info.playTimeSeconds = d.progression != null ? d.progression.playTimeSeconds : 0f;
            return info;
        }

        /// <summary>Most recently written loadable slot (for "Continue"), or null.</summary>
        public static string MostRecentSlot()
        {
            string best = null;
            DateTime bestTime = DateTime.MinValue;
            var all = new List<string>(ManualSlots) { AutoSlot };
            foreach (var s in all)
            {
                string p = PathFor(s);
                if (!File.Exists(p)) continue;
                if (ReadFileVersion(p) > SaveData.CurrentVersion) continue;
                var t = File.GetLastWriteTimeUtc(p);
                if (t > bestTime)
                {
                    bestTime = t;
                    best = s;
                }
            }
            return best;
        }
    }
}
