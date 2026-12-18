using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Economy;

namespace VillageLife.Jobs
{
    public enum Profession { None, Gatherer, Fisher, Woodcutter, Builder, Scholar, Explorer, Healer, Hunter, Herder,
        // Stage 14 (appended)
        Miner,
        // Stage 46 (appended): era construction material extraction & manufacturing jobs
        ClayDigger, Brickmaker, Glassmaker, Steelworker, ConcreteWorker,
        // Stage 68 (appended): dedicated Horse Tamer profession («Коневод»)
        HorseTamer,
        // Stage 70 (appended): dedicated Hospital Doctor profession («Лікар»)
        Doctor,
        // Stage 92 (appended): full living workplace & physical production chain professions
        Farmer, Baker, Blacksmith, Innkeeper, Guard, Priest, Engineer, Hauler }
    public enum WorkCategory { Food, Wood, Build }
    public enum TaskPriority { Low, Normal, High, Critical }
    public enum SkillType { Gathering, Fishing, Woodcutting, Building }

    public static class PriorityInfo
    {
        static readonly string[] Names = { "Низький", "Звичайний", "Високий", "Критичний" };
        static readonly float[] Multipliers = { 0.6f, 1f, 1.45f, 2.2f };
        public static readonly string[] AllNames = Names;
        public static string GetName(TaskPriority p) => Names[(int)p];
        public static float Multiplier(TaskPriority p) => Multipliers[(int)p];
    }

    /// <summary>Skill levels grow with practice (design doc 6.1): beginner, apprentice, experienced, master, expert.</summary>
    public static class SkillInfo
    {
        public const int Count = 4;
        static readonly string[] Names = { "Збирання", "Рибальство", "Рубання дерев", "Будівництво" };
        static readonly string[] LevelNames = { "Початківець", "Учень", "Досвідчений", "Майстер", "Експерт" };
        static readonly float[] Thresholds = { 0f, 20f, 60f, 150f, 350f };

        public static string GetName(SkillType s) => Names[(int)s];
        public static string LevelName(int level) => LevelNames[Mathf.Clamp(level, 0, LevelNames.Length - 1)];

        public static int LevelOf(float xp)
        {
            int l = 0;
            for (int i = 0; i < Thresholds.Length; i++) if (xp >= Thresholds[i]) l = i;
            return l;
        }

        /// <summary>0..1 progress inside the current level.</summary>
        public static float Progress(float xp)
        {
            int l = LevelOf(xp);
            if (l >= Thresholds.Length - 1) return 1f;
            return Mathf.InverseLerp(Thresholds[l], Thresholds[l + 1], xp);
        }

        /// <summary>Work speed multiplier: beginner 0.85x ... expert 1.6x.</summary>
        public static float SpeedFactor(int level) => 0.85f + 0.19f * level;

        public static SkillType ForResource(ResourceType r) =>
            r == ResourceType.Fish ? SkillType.Fishing : r == ResourceType.Wood || r == ResourceType.Stone ? SkillType.Woodcutting : SkillType.Gathering;
    }

    /// <summary>A job the player gave to one villager (drag onto a tree/bush/fishing spot/building site).</summary>
    [Serializable]
    public sealed class PlayerTask
    {
        public bool Active;
        public int NodeId = -1;
        public int BuildingId = -1;
        public ResourceType Resource;
        public TaskPriority Priority = TaskPriority.High;
    }

    [CreateAssetMenu(menuName = "Village Life/Profession", fileName = "Profession")]
    public sealed class ProfessionDefinition : ScriptableObject
    {
        public Profession Id;
        public string DisplayName;
        public string Verb;
        public bool Harvests = true;
        public ResourceType Resource;
        public WorkCategory Category;
        [Tooltip("Game minutes to harvest one unit at average skill.")]
        public float MinutesPerUnit = 20f;
        public int CarryCapacity = 3;
    }

    /// <summary>Runtime catalogue of professions.</summary>
    public static class ProfessionCatalog
    {
        static Dictionary<Profession, ProfessionDefinition> _all;
        public static readonly Profession[] Order = { Profession.None, Profession.Gatherer, Profession.Farmer, Profession.Baker, Profession.Fisher, Profession.Woodcutter, Profession.Builder, Profession.Blacksmith, Profession.Scholar, Profession.Explorer, Profession.Healer, Profession.Doctor, Profession.Hunter, Profession.Herder, Profession.HorseTamer, Profession.Miner, Profession.ClayDigger, Profession.Brickmaker, Profession.Glassmaker, Profession.Steelworker, Profession.ConcreteWorker, Profession.Innkeeper, Profession.Guard, Profession.Priest, Profession.Engineer, Profession.Hauler };

        public static ProfessionDefinition Get(Profession p)
        {
            Ensure();
            return _all.TryGetValue(p, out var d) ? d : null;
        }

        public static string GetName(Profession p) => VillageLife.Core.Loc.Tr(p == Profession.None ? "Без професії" : Get(p).DisplayName);

        public static ProfessionDefinition ForResource(ResourceType r)
        {
            Ensure();
            foreach (var d in _all.Values) if (d.Harvests && d.Resource == r) return d;
            return null;
        }

        static void Ensure()
        {
            if (_all != null) return;
            _all = new Dictionary<Profession, ProfessionDefinition>();
            Add(Profession.Gatherer, "Збирач", "збирає ягоди", true, ResourceType.Berries, WorkCategory.Food, 12f, 4);
            Add(Profession.Fisher, "Рибалка", "ловить рибу", true, ResourceType.Fish, WorkCategory.Food, 30f, 3);
            Add(Profession.Woodcutter, "Лісоруб", "рубає дерево", true, ResourceType.Wood, WorkCategory.Wood, 25f, 3);
            Add(Profession.Builder, "Будівельник", "будує", false, ResourceType.Wood, WorkCategory.Build, 0f, 4);
            Add(Profession.Scholar, "Мудрець", "вивчає світ", false, ResourceType.Wood, WorkCategory.Build, 0f, 0);
            Add(Profession.Explorer, "Дослідник", "досліджує землі", false, ResourceType.Wood, WorkCategory.Build, 0f, 0);
            Add(Profession.Healer, "Цілитель", "лікує хворих", false, ResourceType.Wood, WorkCategory.Build, 0f, 0);
            Add(Profession.Hunter, "Мисливець", "полює на звірів", false, ResourceType.Fish, WorkCategory.Food, 0f, 0);
            Add(Profession.Herder, "Пастух", "пасе худобу", false, ResourceType.Berries, WorkCategory.Food, 0f, 0);
            Add(Profession.Miner, "Каменяр", "добуває камінь", true, ResourceType.Stone, WorkCategory.Wood, 30f, 2);   // Stage 14
            Add(Profession.ClayDigger, "Глинокоп", "добуває глину й пісок", false, ResourceType.Stone, WorkCategory.Build, 0f, 2);
            Add(Profession.Brickmaker, "Цегельник", "випалює цеглу", false, ResourceType.Stone, WorkCategory.Build, 0f, 2);
            Add(Profession.Glassmaker, "Склодув", "варить скло", false, ResourceType.Stone, WorkCategory.Build, 0f, 2);
            Add(Profession.Steelworker, "Сталевар", "плавить сталь", false, ResourceType.Stone, WorkCategory.Build, 0f, 2);
            Add(Profession.ConcreteWorker, "Бетоняр", "готує бетон", false, ResourceType.Stone, WorkCategory.Build, 0f, 2);
            Add(Profession.HorseTamer, "Коневод", "приручає та об'їжджає коней", false, ResourceType.Berries, WorkCategory.Food, 0f, 0);
            Add(Profession.Doctor, "Лікар", "лікує пацієнтів у лікарні", false, ResourceType.Wood, WorkCategory.Build, 0f, 0);
            Add(Profession.Farmer, "Фермер", "працює в полі та саду", false, ResourceType.Berries, WorkCategory.Food, 0f, 4);
            Add(Profession.Baker, "Пекар", "пече хліб та готує їжу", false, ResourceType.Berries, WorkCategory.Food, 0f, 4);
            Add(Profession.Blacksmith, "Коваль", "кує інструменти та зброю", false, ResourceType.Stone, WorkCategory.Build, 0f, 3);
            Add(Profession.Innkeeper, "Трактирник", "готує напої та обслуговує гостей", false, ResourceType.Berries, WorkCategory.Food, 0f, 3);
            Add(Profession.Guard, "Стражник", "патрулює та охороняє місто", false, ResourceType.Wood, WorkCategory.Build, 0f, 0);
            Add(Profession.Priest, "Священник", "править службу у святині", false, ResourceType.Wood, WorkCategory.Build, 0f, 0);
            Add(Profession.Engineer, "Інженер", "працює на заводі й космодромі", false, ResourceType.Stone, WorkCategory.Build, 0f, 3);
            Add(Profession.Hauler, "Вантажник", "переносить вантажі між цехами", false, ResourceType.Wood, WorkCategory.Build, 0f, 5);
        }

        static void Add(Profession id, string name, string verb, bool harvests, ResourceType r, WorkCategory c, float minutes, int carry)
        {
            var d = ScriptableObject.CreateInstance<ProfessionDefinition>();
            d.name = id.ToString();
            d.hideFlags = HideFlags.DontSave;
            d.Id = id; d.DisplayName = name; d.Verb = verb; d.Harvests = harvests; d.Resource = r; d.Category = c;
            d.MinutesPerUnit = minutes; d.CarryCapacity = carry;
            _all[id] = d;
        }
    }
}
