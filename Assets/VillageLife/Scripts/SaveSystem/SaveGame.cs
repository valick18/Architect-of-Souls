using System;
using System.Collections.Generic;
using VillageLife.Economy;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.Saving
{
    /// <summary>
    /// One complete save file. Settlements, villagers and resource nodes are stored as WHOLE objects through
    /// JsonUtility, so fields added later to SettlementData / VillagerData / ResourceNode are saved automatically.
    /// Fields missing in an older file keep the defaults of the class (forward compatible).
    /// </summary>
    [Serializable]
    public sealed class SaveGame
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public string SavedAtUtc;          // ISO 8601 ("o"), UTC

        // World
        public int Seed;

        // Game time
        public double TotalMinutes = 8 * 60;
        public long TickCount;
        public int SpeedIndex = 1;

        // God
        public float Faith = 80f;
        /// <summary>Stage 30: faith capacity reached (0 in older saves: recomputed from the world).</summary>
        public float FaithCap;
        /// <summary>Stage 30: places where meteors burnt the wild nature (null in older saves).</summary>
        public List<VillageLife.World.WildClearing30> WildClearings;
        /// <summary>Stage 30: trade caravans on the road (null in older saves).</summary>
        public List<Caravan> Caravans30;
        /// <summary>Stage 30: war campaigns under way (null in older saves).</summary>
        public List<WarbandRecord30> Warbands30;
        /// <summary>Stage 30: the star (Universe30.Stars) and the number of moons; -1 in older saves (yellow dwarf, one moon).</summary>
        public int Star30 = -1, Moons30 = -1;
        /// <summary>Stage 86: Solar System seed, chosen planet index, and optional custom planet settings.</summary>
        public int SystemSeed86;
        public int PlanetIndex86 = -1;
        public bool CustomPlanet86;
        public float SeaLevelBias86 = 0.08f, ContinentFreq86 = 1.5f, LandHeight86 = 22f, TempOffset86 = 0f, MoistureBias86 = 0f, SeasonalAmp86 = 12f;

        // Id counters
        public int NextSettlementId = 1;
        public int NextNodeId = 1;
        public int NextBuildingId = 1;
        public int NextDangerId = 1;
        public int NextVillagerId = 1;

        // Summary (shown in the slot list without touching the world)
        public int Day = 1;
        public int Year = 1;
        public int Population;
        public int SettlementCount;

        // World state
        public List<SettlementData> Settlements = new List<SettlementData>();
        public List<VillagerData> Villagers = new List<VillagerData>();
        public List<ResourceNode> Nodes = new List<ResourceNode>();

        // Divine terrain edits (design doc 25.11). Missing in older files: treated as none.
        public List<VillageLife.World.TerrainEdit> TerrainEdits = new List<VillageLife.World.TerrainEdit>();
        /// <summary>Stage 29: 0 (older files) = TerrainEdits is the full ordered list of edits; 2 = TerrainEdits holds the lakes
        /// and the edits the tiles below keep exactly, TerrainTiles the merged relief per area (TerrainTileStore).</summary>
        public int TerrainFormat;
        public List<VillageLife.World.TerrainTileRecord> TerrainTiles = new List<VillageLife.World.TerrainTileRecord>();

        // Wild and tame animals (Stage 7). Missing in older files: fauna is spawned anew around the settlements.
        public List<VillageLife.Animals.AnimalData> Animals = new List<VillageLife.Animals.AnimalData>();

        // Stage 27: the races the god created and their attitudes to each other. Missing in older files: humans only.
        public List<RaceRecord> Races = new List<RaceRecord>();
        public List<RaceRelation> RaceRelations = new List<RaceRelation>();

        // Stage 28: the genealogy of the planet (everybody who ever lived). Missing in older files: rebuilt from the living and the graves.
        public List<PersonRecord> Genealogy = new List<PersonRecord>();
    }

    /// <summary>Only the small header fields of a save file (JsonUtility ignores the big lists).</summary>
    [Serializable]
    public sealed class SaveHeader
    {
        public int Version;
        public string SavedAtUtc;
        public int Seed;
        public double TotalMinutes;
        public int Day = 1;
        public int Year = 1;
        public int Population;
        public int SettlementCount;
    }

    /// <summary>What the menu shows for one slot.</summary>
    public sealed class SaveSlotInfo
    {
        public int Slot;
        public bool Exists;
        public bool Corrupt;
        public int Day;
        public int Year;
        public int Population;
        public int Settlements;
        public string SavedAt;             // local time, "dd.MM HH:mm"
        public DateTime SavedAtUtc;        // for "latest slot"

        /// <summary>"день 14, рік 1, 23 мешк., 2 поселення, 17.11 13:40", "порожньо" or "пошкоджено".</summary>
        public string Summary
        {
            get
            {
                if (!Exists) return "порожньо";
                if (Corrupt) return "файл пошкоджено";
                return "день " + Day + ", рік " + Year + ", " + Population + " мешк., " + Settlements + " " + SettlementWord(Settlements) +
                       (string.IsNullOrEmpty(SavedAt) ? "" : ", " + SavedAt);
            }
        }

        static string SettlementWord(int n)
        {
            int m10 = n % 10, m100 = n % 100;
            return m10 >= 1 && m10 <= 4 && (m100 < 11 || m100 > 14) ? "поселення" : "поселень";
        }
    }
}
