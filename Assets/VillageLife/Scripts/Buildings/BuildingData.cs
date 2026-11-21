using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Buildings
{
    public enum BuildingType { Hut, Storehouse, Farm, Well, Pen, Watchtower, Workshop, Granary,
        // Stage 13 (appended: saves store the type as an int)
        Shrine, Smithy, Tavern, Barn,
        // Stage 18 (appended): food crafts and bees
        Windmill, Bakery, Dairy, Smokehouse, Apiary, Pantry,
        // Stage 21
        Watermill, Winery,
        // Fix pack 6B (appended at the end: saves store the type as an int)
        School,
        // Stage 27: a fenced garden where the villagers plant fruit trees
        Garden }

    /// <summary>Static building rules (cost, work, beds, upgrades). Hut -> wooden house -> stone house (masonry).</summary>
    public static class BuildingCatalog
    {
        public static string Name(BuildingType t, int level)
        {
            switch (t)
            {
                case BuildingType.Storehouse: return "Склад";
                case BuildingType.Farm: return "Поле";
                case BuildingType.Well: return "Колодязь";
                case BuildingType.Pen: return "Загін для худоби";
                case BuildingType.Watchtower: return "Вартова вежа";
                case BuildingType.Workshop: return "Майстерня";
                case BuildingType.Granary: return "Комора";
                case BuildingType.Shrine: return "Церква";   // Stage 31: the sanctuary is a church (was «Святилище»)
                case BuildingType.Smithy: return "Кузня";
                case BuildingType.Tavern: return "Корчма";
                case BuildingType.Watermill: return "Водяний млин";
                case BuildingType.Winery: return "Виноробня";
                case BuildingType.School: return "Школа";   // Fix pack 6B
                case BuildingType.Garden: return "Сад";   // Stage 27
                case BuildingType.Windmill: return "Вітряк";
                case BuildingType.Bakery: return "Пекарня";
                case BuildingType.Dairy: return "Сироварня";
                case BuildingType.Smokehouse: return "Коптильня";
                case BuildingType.Apiary: return "Пасіка";
                case BuildingType.Pantry: return "Сушарня й варильня";
                case BuildingType.Barn: return "Хлів";
            }
            return level >= 3 ? "Кам'яний будинок" : level >= 2 ? "Дерев'яний будинок" : "Хатина";
        }

        public static float WoodCost(BuildingType t, int level)
        {
            switch (t)
            {
                case BuildingType.Storehouse: return 16f;
                case BuildingType.Farm: return 12f;
                case BuildingType.Well: return 8f;
                case BuildingType.Pen: return 10f;
                case BuildingType.Watchtower: return 18f;
                case BuildingType.Workshop: return 20f;
                case BuildingType.Granary: return 18f;
                case BuildingType.Shrine: return 14f;
                case BuildingType.Smithy: return 20f;
                case BuildingType.Tavern: return 26f;
                case BuildingType.Watermill: return 30f;
                case BuildingType.Winery: return 22f;
                case BuildingType.School: return 20f;   // Fix pack 6B
                case BuildingType.Garden: return 8f;    // Stage 27: a wattle fence
                case BuildingType.Windmill: return 28f;
                case BuildingType.Bakery: return 22f;
                case BuildingType.Dairy: return 20f;
                case BuildingType.Smokehouse: return 16f;
                case BuildingType.Apiary: return 12f;
                case BuildingType.Pantry: return 16f;
                case BuildingType.Barn: return 22f;
            }
            return level >= 3 ? 28f : level >= 2 ? 22f : 10f;
        }

        public static float WorkMinutes(BuildingType t, int level)
        {
            switch (t)
            {
                case BuildingType.Storehouse: return 240f;
                case BuildingType.Farm: return 200f;
                case BuildingType.Well: return 180f;
                case BuildingType.Pen: return 150f;
                case BuildingType.Watchtower: return 260f;
                case BuildingType.Workshop: return 280f;
                case BuildingType.Granary: return 260f;
                case BuildingType.Shrine: return 220f;
                case BuildingType.Smithy: return 300f;
                case BuildingType.Tavern: return 340f;
                case BuildingType.Watermill: return 360f;
                case BuildingType.Winery: return 280f;
                case BuildingType.School: return 260f;   // Fix pack 6B
                case BuildingType.Garden: return 140f;   // Stage 27
                case BuildingType.Windmill: return 340f;
                case BuildingType.Bakery: return 280f;
                case BuildingType.Dairy: return 260f;
                case BuildingType.Smokehouse: return 200f;
                case BuildingType.Apiary: return 150f;
                case BuildingType.Pantry: return 220f;
                case BuildingType.Barn: return 280f;
            }
            return level >= 3 ? 380f : level >= 2 ? 300f : 160f;
        }

        /// <summary>Stage 23: a home is for one family: husband, wife and their children, at most five people.</summary>
        public const int HouseCapacity = 5;

        public static int Beds(BuildingType t, int level) => t != BuildingType.Hut ? 0 : HouseCapacity;

        /// <summary>Highest level reachable without knowing the settlement (hut: wooden house). Kept for old callers.</summary>
        public static int MaxLevel(BuildingType t) => t == BuildingType.Hut ? 2 : 1;

        /// <summary>Highest level this settlement can build (hut: stone house with masonry).</summary>
        public static int MaxLevel(BuildingType t, Settlements.SettlementData s)
        {
            if (t != BuildingType.Hut) return 1;
            return Technologies.TechTree.Has(s, Technologies.TechId.Masonry) ? 3 : 2;
        }

        /// <summary>Absolute model limit (used by StartUpgrade; callers gate by technology).</summary>
        public static int HardMaxLevel(BuildingType t) => t == BuildingType.Hut ? 3 : 1;

        /// <summary>True when the settlement knows a technology that unlocks this building type.</summary>
        public static bool Unlocked(BuildingType t, Settlements.SettlementData s)
        {
            switch (t)
            {
                case BuildingType.Pen: return Technologies.TechTree.Has(s, Technologies.TechId.Herding) || Technologies.TechTree.Has(s, Technologies.TechId.Taming);
                case BuildingType.Watchtower: return Technologies.TechTree.Has(s, Technologies.TechId.Defense) || Technologies.TechTree.Has(s, Technologies.TechId.Masonry);
                case BuildingType.Workshop: return Technologies.TechTree.Has(s, Technologies.TechId.Pottery) || Technologies.TechTree.Has(s, Technologies.TechId.Weaving);
                case BuildingType.Granary: return Technologies.TechTree.Has(s, Technologies.TechId.Pottery);
                case BuildingType.Smithy: return Technologies.TechTree.Has(s, Technologies.TechId.Bronze) || Technologies.TechTree.Has(s, Technologies.TechId.Iron);
                case BuildingType.Tavern: return Technologies.TechTree.Has(s, Technologies.TechId.Cooking);
                case BuildingType.Watermill: return Technologies.TechTree.Has(s, Technologies.TechId.Waterwheel);
                case BuildingType.Winery: return Technologies.TechTree.Has(s, Technologies.TechId.Winemaking);
                case BuildingType.School: return Technologies.TechTree.Has(s, Technologies.TechId.Writing);   // Fix pack 6B
                case BuildingType.Garden: return Technologies.TechTree.Has(s, Technologies.TechId.Orchards);   // Stage 27
                case BuildingType.Windmill: return Technologies.TechTree.Has(s, Technologies.TechId.Milling);
                case BuildingType.Bakery: return Technologies.TechTree.Has(s, Technologies.TechId.Baking);
                case BuildingType.Dairy: return Technologies.TechTree.Has(s, Technologies.TechId.Cheesemaking);
                case BuildingType.Smokehouse: return Technologies.TechTree.Has(s, Technologies.TechId.Smoking);
                case BuildingType.Apiary: return Technologies.TechTree.Has(s, Technologies.TechId.Beekeeping);
                case BuildingType.Pantry: return Technologies.TechTree.Has(s, Technologies.TechId.Preserving);
                case BuildingType.Barn: return Technologies.TechTree.Has(s, Technologies.TechId.Herding) || Technologies.TechTree.Has(s, Technologies.TechId.Taming);
            }
            return true; // hut, storehouse, farm, well: the god may always order them (old behaviour)
        }

        /// <summary>Ukrainian name of the technology needed for a locked building (for messages).</summary>
        public static string UnlockHint(BuildingType t)
        {
            switch (t)
            {
                case BuildingType.Pen: return "«Приручення тварин» або «Скотарство»";
                case BuildingType.Watchtower: return "«Оборона» або «Кам'яна кладка»";
                case BuildingType.Workshop: return "«Гончарство» або «Ткацтво»";
                case BuildingType.Granary: return "«Гончарство»";
                case BuildingType.Smithy: return "«Бронза» або «Залізо»";
                case BuildingType.Tavern: return "«Кулінарія»";
                case BuildingType.Watermill: return "«Водяне колесо»";
                case BuildingType.Winery: return "«Виноробство»";
                case BuildingType.School: return "«Писемність»";   // Fix pack 6B
                case BuildingType.Garden: return "«Садівництво»";   // Stage 27
                case BuildingType.Windmill: return "«Млинарство»";
                case BuildingType.Bakery: return "«Хлібопечення»";
                case BuildingType.Dairy: return "«Сироваріння»";
                case BuildingType.Smokehouse: return "«Копчення»";
                case BuildingType.Apiary: return "«Бджільництво»";
                case BuildingType.Pantry: return "«Заготівля»";
                case BuildingType.Barn: return "«Приручення тварин» або «Скотарство»";
            }
            return "";
        }

        /// <summary>Footprint radius in world units (keeps buildings apart and builders around the walls).</summary>
        public static float Footprint(BuildingType t)
        {
            switch (t)
            {
                case BuildingType.Storehouse: return 3.4f;
                case BuildingType.Farm: return 4.2f;
                case BuildingType.Well: return 1.6f;
                case BuildingType.Pen: return 3.8f;
                case BuildingType.Watchtower: return 1.9f;
                case BuildingType.Workshop: return 3.0f;
                case BuildingType.Granary: return 2.6f;
                case BuildingType.Shrine: return 2.3f;
                case BuildingType.Smithy: return 3.0f;
                case BuildingType.Tavern: return 3.4f;
                case BuildingType.Watermill: return 3.0f;
                case BuildingType.Winery: return 2.9f;
                case BuildingType.School: return 3.0f;   // Fix pack 6B
                case BuildingType.Garden: return 3.6f;   // Stage 27
                case BuildingType.Windmill: return 2.6f;
                case BuildingType.Bakery: return 3.0f;
                case BuildingType.Dairy: return 2.8f;
                case BuildingType.Smokehouse: return 2.2f;
                case BuildingType.Apiary: return 3.2f;
                case BuildingType.Pantry: return 2.8f;
                case BuildingType.Barn: return 3.6f;
            }
            return 2.8f;
        }

        public static int MaxBuilders => 3;
    }

    [Serializable]
    public sealed class BuildingData
    {
        public int Id;
        public int SettlementId;
        public BuildingType Type;
        public int Level;               // 0 while the first construction is unfinished
        public int TargetLevel = 1;     // level being built
        public Vector3 Position;        // unit direction on the planet
        public float HeadingDeg;        // door faces the campfire
        public Vector3 DoorPosition;    // unit direction in front of the door
        public float WoodDelivered;
        public float WorkDone;
        public float CostFactor = 1f;   // wood cost multiplier fixed when the project starts (wheel: 0.8)
        public bool OrderedByGod;
        public int NodeId = -1;         // resource created by a finished farm or well
        public List<int> Residents = new List<int>();
        /// <summary>Stage 23: head of the family this home belongs to (built for it or given to it); -1 = nobody yet.</summary>
        public int OwnerFamilyId = -1;
        public bool Burned;             // Stage 12: a charred frame left by a fire, cleared and rebuilt by the villagers
        [NonSerialized] public int Builders;
        /// <summary>Stage 24: trees or bushes still standing on the site (the work waits until they are cleared).</summary>
        [NonSerialized] public int Blockers;
        /// <summary>Stage 18: field crop (CropKind, -1 = not chosen yet), its stage (0 soil .. 6 harvested) and days grown.</summary>
        public int Crop = -1;
        public int CropStage;
        public float CropDays;
        /// <summary>Stage 18: a worker of a mill, bakery or other workshop, and whether it worked this hour.</summary>
        [NonSerialized] public int WorkerId = -1;
        [NonSerialized] public bool Producing;

        public bool UnderConstruction => TargetLevel > Level;
        public bool Usable => Level >= 1;
        public string Name => Burned ? "Згарище (" + BuildingCatalog.Name(Type, 1).ToLower() + ")" : BuildingCatalog.Name(Type, Mathf.Max(1, UnderConstruction ? TargetLevel : Level));
        public float WoodRequired => Mathf.Max(1f, BuildingCatalog.WoodCost(Type, TargetLevel) * (CostFactor > 0f ? CostFactor : 1f));
        public float WoodNeeded => UnderConstruction ? Mathf.Max(0f, WoodRequired - WoodDelivered) : 0f;
        public float WorkRequired => BuildingCatalog.WorkMinutes(Type, TargetLevel);
        public int Beds => Usable ? BuildingCatalog.Beds(Type, Level) : 0;

        /// <summary>Construction progress 0..1 (materials count for 30%, labour for 70%).</summary>
        public float Progress01 => !UnderConstruction ? 1f :
            0.3f * Mathf.Clamp01(WoodDelivered / WoodRequired) + 0.7f * Mathf.Clamp01(WorkDone / WorkRequired);

        public void StartUpgrade()
        {
            if (UnderConstruction || Level >= BuildingCatalog.HardMaxLevel(Type)) return;
            TargetLevel = Level + 1;
            WoodDelivered = 0f;
            WorkDone = 0f;
        }
    }
}
