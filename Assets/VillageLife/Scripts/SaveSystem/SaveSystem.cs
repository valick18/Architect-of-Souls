using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace VillageLife.Saving
{
    /// <summary>
    /// Save files on disk: Application.persistentDataPath/Saves/slot{N}.json, N = 0..5 (0 = autosave).
    /// Writes go to a temp file first and then replace the old file (the previous version is kept as .bak),
    /// so a crash during saving never destroys an existing save. All IO errors are logged, never thrown.
    /// </summary>
    public static class SaveSystem
    {
        public const int AutoSaveSlot = 0;
        public const int QuickSaveSlot = 1;
        public const int SlotCount = 6;          // 0 = autosave, 1..5 = player slots

        static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        static bool _migrated62;

        public static string SaveFolder
        {
            get
            {
                string folder = Path.Combine(Application.persistentDataPath, "Saves");
                if (!_migrated62)
                {
                    _migrated62 = true;
                    TryMigrateLegacySaves62(folder);
                }
                return folder;
            }
        }

        /// <summary>Stage 62: carry over player saves seamlessly when renaming the game to Architect of Souls.</summary>
        static void TryMigrateLegacySaves62(string targetSaves)
        {
            try
            {
                if (Directory.Exists(targetSaves) && Directory.GetFiles(targetSaves, "slot*.json").Length > 0) return;
                string companyDir = Directory.GetParent(Application.persistentDataPath)?.FullName;
                if (string.IsNullOrEmpty(companyDir)) return;
                string[] legacyNames = { "com.unity.template.urp-blank", "VillageLife", "Village Life" };
                for (int i = 0; i < legacyNames.Length; i++)
                {
                    string legacySaves = Path.Combine(companyDir, legacyNames[i], "Saves");
                    if (!Directory.Exists(legacySaves)) continue;
                    string[] files = Directory.GetFiles(legacySaves, "slot*.*");
                    if (files.Length == 0) continue;
                    Directory.CreateDirectory(targetSaves);
                    for (int f = 0; f < files.Length; f++)
                    {
                        string dst = Path.Combine(targetSaves, Path.GetFileName(files[f]));
                        if (!File.Exists(dst)) File.Copy(files[f], dst, false);
                    }
                    // Also migrate afterlife.json if present
                    string oldAfter = Path.Combine(companyDir, legacyNames[i], "afterlife55.json");
                    string newAfter = Path.Combine(Application.persistentDataPath, "afterlife55.json");
                    if (File.Exists(oldAfter) && !File.Exists(newAfter)) File.Copy(oldAfter, newAfter, false);
                    break;
                }
            }
            catch (Exception) { }
        }

        public static bool IsValidSlot(int slot) => slot >= 0 && slot < SlotCount;

        public static string PathFor(int slot) => Path.Combine(SaveFolder, "slot" + slot + ".json");

        public static bool Exists(int slot)
        {
            if (!IsValidSlot(slot)) return false;
            try { return File.Exists(PathFor(slot)) || File.Exists(PathFor(slot) + ".bak"); }
            catch (Exception e) { Debug.LogWarning("[VillageLife] Save check failed: " + e.Message); return false; }
        }

        public static bool Save(int slot, SaveGame game)
        {
            if (!IsValidSlot(slot)) { Debug.LogError("[VillageLife] Invalid save slot " + slot); return false; }
            if (game == null) { Debug.LogError("[VillageLife] Nothing to save"); return false; }
            string path = PathFor(slot);
            string tmp = path + ".tmp";
            string bak = path + ".bak";
            try
            {
                Directory.CreateDirectory(SaveFolder);
                game.Version = SaveGame.CurrentVersion;
                game.SavedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                string json = JsonUtility.ToJson(game, false);
                File.WriteAllText(tmp, json, Utf8NoBom);
                if (File.Exists(path))
                {
                    try
                    {
                        File.Replace(tmp, path, bak, true);
                    }
                    catch (Exception replaceError)
                    {
                        // File.Replace is not supported everywhere: fall back to backup copy + overwrite.
                        Debug.LogWarning("[VillageLife] File.Replace failed (" + replaceError.Message + "), using copy fallback");
                        File.Copy(path, bak, true);
                        File.Copy(tmp, path, true);
                        File.Delete(tmp);
                    }
                }
                else
                {
                    File.Move(tmp, path);
                }
                Debug.Log("[VillageLife] Saved slot " + slot + " (" + (json.Length / 1024) + " KB) to " + path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[VillageLife] Saving slot " + slot + " failed: " + e);
                TryDelete(tmp);
                return false;
            }
        }

        /// <summary>Reads a slot. Falls back to the .bak copy if the main file is missing or damaged. Null on failure.</summary>
        public static SaveGame Load(int slot)
        {
            if (!IsValidSlot(slot)) return null;
            string path = PathFor(slot);
            var game = ReadFile(path);
            if (game == null && File.Exists(path + ".bak"))
            {
                Debug.LogWarning("[VillageLife] Slot " + slot + ": using backup file");
                game = ReadFile(path + ".bak");
            }
            return game;
        }

        static SaveGame ReadFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string json = File.ReadAllText(path, Utf8NoBom);
                if (string.IsNullOrWhiteSpace(json)) return null;
                var game = JsonUtility.FromJson<SaveGame>(json);
                if (game == null || game.Settlements == null || game.Villagers == null || game.Nodes == null)
                {
                    Debug.LogError("[VillageLife] Save file is damaged: " + path);
                    return null;
                }
                if (game.Version > SaveGame.CurrentVersion)
                    Debug.LogWarning("[VillageLife] Save " + path + " was made by a newer version (" + game.Version + ")");
                return game;
            }
            catch (Exception e)
            {
                Debug.LogError("[VillageLife] Loading " + path + " failed: " + e);
                return null;
            }
        }

        public static bool Delete(int slot)
        {
            if (!IsValidSlot(slot)) return false;
            string path = PathFor(slot);
            try
            {
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".bak")) File.Delete(path + ".bak");
                if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[VillageLife] Deleting slot " + slot + " failed: " + e);
                return false;
            }
        }

        public static SaveSlotInfo GetInfo(int slot)
        {
            var info = new SaveSlotInfo { Slot = slot };
            if (!IsValidSlot(slot)) return info;
            string path = PathFor(slot);
            try
            {
                if (!File.Exists(path)) path = path + ".bak";
                if (!File.Exists(path)) return info;
                info.Exists = true;
                info.SavedAtUtc = File.GetLastWriteTimeUtc(path);
                var header = JsonUtility.FromJson<SaveHeader>(File.ReadAllText(path, Utf8NoBom));
                if (header == null) { info.Corrupt = true; return info; }
                info.Day = header.Day;
                info.Year = header.Year;
                info.Population = header.Population;
                info.Settlements = header.SettlementCount;
                DateTime utc;
                if (!string.IsNullOrEmpty(header.SavedAtUtc) &&
                    DateTime.TryParse(header.SavedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out utc))
                    info.SavedAtUtc = utc.ToUniversalTime();
                info.SavedAt = info.SavedAtUtc.ToLocalTime().ToString("dd.MM HH:mm", CultureInfo.InvariantCulture);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[VillageLife] Reading slot " + slot + " info failed: " + e.Message);
                info.Corrupt = true;
            }
            return info;
        }

        /// <summary>Most recently written existing slot (autosave included), or -1 if there are no saves.</summary>
        public static int LatestSlot()
        {
            int best = -1;
            DateTime bestTime = DateTime.MinValue;
            for (int i = 0; i < SlotCount; i++)
            {
                var info = GetInfo(i);
                if (!info.Exists || info.Corrupt) continue;
                if (best < 0 || info.SavedAtUtc > bestTime) { best = i; bestTime = info.SavedAtUtc; }
            }
            return best;
        }

        public static bool AnySave() => LatestSlot() >= 0;

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (Exception e) { Debug.LogWarning("[VillageLife] Could not delete " + path + ": " + e.Message); }
        }
    }
}
