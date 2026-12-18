using System;
using System.Globalization;
using System.IO;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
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
        public const int QuickSaveSlot = 6;
        public const int SlotCount = 7;          // 0 = autosave, 1..5 = player slots, 6 = quick save (F5)

        static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        static bool _migrated62;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void VL_WebGLSyncFS75();
        [DllImport("__Internal")] static extern void VL_WebGLMirrorSet75(string key, string val);
        [DllImport("__Internal")] static extern int VL_WebGLMirrorHas75(string key);
        [DllImport("__Internal")] static extern string VL_WebGLMirrorGet75(string key);
        [DllImport("__Internal")] static extern void VL_WebGLMirrorDelete75(string key);
#endif

        /// <summary>
        /// Stage 75 + 82: On WebGL, flushes Emscripten MEMFS -> browser IndexedDB (IDBFS) AND stores synchronous
        /// localStorage + PlayerPrefs mirrors so saves survive itch.io updates AND CrazyGames Automatic Progress Save.
        /// </summary>
        public static void FlushWebGLPersistence75(string mirrorKey = null, string mirrorJson = null)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                if (!string.IsNullOrEmpty(mirrorKey))
                {
                    string ppKey = "AOS_PP_" + mirrorKey;
                    if (mirrorJson != null)
                    {
                        VL_WebGLMirrorSet75(mirrorKey, mirrorJson);
                        PlayerPrefs.SetString(ppKey, mirrorJson);
                    }
                    else
                    {
                        VL_WebGLMirrorDelete75(mirrorKey);
                        PlayerPrefs.DeleteKey(ppKey);
                    }
                }
                VL_WebGLSyncFS75();
                PlayerPrefs.Save();
            }
            catch (Exception e) { Debug.LogWarning("[VillageLife] WebGL persistence flush failed: " + e.Message); }
#endif
        }

        public static bool HasMirror75(string mirrorKey)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                if (string.IsNullOrEmpty(mirrorKey)) return false;
                if (VL_WebGLMirrorHas75(mirrorKey) != 0) return true;
                return PlayerPrefs.HasKey("AOS_PP_" + mirrorKey);
            }
            catch { return false; }
#else
            return false;
#endif
        }

        public static string TryReadMirror75(string mirrorKey)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                if (string.IsNullOrEmpty(mirrorKey)) return null;
                string s = VL_WebGLMirrorGet75(mirrorKey);
                if (!string.IsNullOrEmpty(s)) return s;
                string pp = PlayerPrefs.GetString("AOS_PP_" + mirrorKey, null);
                return string.IsNullOrEmpty(pp) ? null : pp;
            }
            catch { return null; }
#else
            return null;
#endif
        }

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
            try { return File.Exists(PathFor(slot)) || File.Exists(PathFor(slot) + ".bak") || HasMirror75("slot" + slot); }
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
                FlushWebGLPersistence75("slot" + slot, json);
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
            if (game == null)
            {
                string mirrored = TryReadMirror75("slot" + slot);
                if (!string.IsNullOrEmpty(mirrored))
                {
                    game = ParseSaveJson75(mirrored, "localStorage:slot" + slot);
                    if (game != null)
                    {
                        try
                        {
                            Directory.CreateDirectory(SaveFolder);
                            File.WriteAllText(path, mirrored, Utf8NoBom);
                            FlushWebGLPersistence75();
                        }
                        catch { }
                    }
                }
            }
            return game;
        }

        static SaveGame ParseSaveJson75(string json, string label)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(json)) return null;
                var game = JsonUtility.FromJson<SaveGame>(json);
                if (game == null || game.Settlements == null || game.Villagers == null || game.Nodes == null)
                {
                    Debug.LogError("[VillageLife] Save file is damaged: " + label);
                    return null;
                }
                if (game.Version > SaveGame.CurrentVersion)
                    Debug.LogWarning("[VillageLife] Save " + label + " was made by a newer version (" + game.Version + ")");
                return game;
            }
            catch (Exception e)
            {
                Debug.LogError("[VillageLife] Loading " + label + " failed: " + e);
                return null;
            }
        }

        static SaveGame ReadFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                return ParseSaveJson75(File.ReadAllText(path, Utf8NoBom), path);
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
                FlushWebGLPersistence75("slot" + slot, null);
                FlushWebGLPersistence75("afterlife_slot" + slot, null);
                FlushWebGLPersistence75("space74_slot" + slot, null);
                FlushWebGLPersistence75("lunar82_slot" + slot, null);
                FlushWebGLPersistence75("bridges80_slot" + slot, null);
                string[] sidecars = { "afterlife_slot", "space74_slot", "lunar82_slot", "bridges80_slot" };
                for (int si = 0; si < sidecars.Length; si++)
                {
                    string sp = Path.Combine(Application.persistentDataPath, sidecars[si] + slot + ".json");
                    if (File.Exists(sp)) File.Delete(sp);
                }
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
                string json = null;
                if (File.Exists(path))
                {
                    info.SavedAtUtc = File.GetLastWriteTimeUtc(path);
                    json = File.ReadAllText(path, Utf8NoBom);
                }
                else if (File.Exists(path + ".bak"))
                {
                    info.SavedAtUtc = File.GetLastWriteTimeUtc(path + ".bak");
                    json = File.ReadAllText(path + ".bak", Utf8NoBom);
                }
                else
                {
                    json = TryReadMirror75("slot" + slot);
                    if (string.IsNullOrEmpty(json)) return info;
                    info.SavedAtUtc = DateTime.UtcNow;
                }
                info.Exists = true;
                var header = JsonUtility.FromJson<SaveHeader>(json);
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
