using UnityEngine;
using VillageLife.Core;

namespace VillageLife.Economy
{
    /// <summary>
    /// Stage 27: the kinds of plants on the planet. Saved as ResourceNode.Flora (an int; 0 = the classic tree or berry
    /// bush of earlier stages, so old saves look as before). Trees (1..19) are wood; wild plants (20..39) are gathered
    /// like berries but give their own food (mushrooms, nuts, herbs, wild apples, raspberries...); garden trees (40..)
    /// are planted by the villagers in a garden, grow for days and then bear fruit every season.
    /// </summary>
    public enum FloraKind
    {
        Classic = 0,
        // trees (wood)
        Birch = 1, Oak = 2, Spruce = 3, Willow = 4, Maple = 5, Palm = 6, Linden = 7,
        // wild plants people gather
        Porcini = 20, Chanterelle = 21, Hazel = 22, Herbs = 23, WildApple = 24, Raspberry = 25, Blueberry = 26, WildGarlic = 27,
        Honeyagaric = 28, Strawberry = 29,
        // garden trees planted by the villagers
        GardenApple = 40, GardenPear = 41, GardenCherry = 42, GardenPlum = 43, GardenWalnut = 44
    }

    public static class FloraInfo
    {
        public static bool IsTree(int f) => f >= 1 && f < 20;
        public static bool IsWild(int f) => f >= 20 && f < 40;
        public static bool IsGarden(int f) => f >= 40 && f < 60;
        public static bool IsMushroom(int f) => f == (int)FloraKind.Porcini || f == (int)FloraKind.Chanterelle || f == (int)FloraKind.Honeyagaric;

        public static readonly FloraKind[] GardenKinds = { FloraKind.GardenApple, FloraKind.GardenPear, FloraKind.GardenCherry, FloraKind.GardenPlum, FloraKind.GardenWalnut };

        public static string Name(int f)
        {
            switch ((FloraKind)f)
            {
                case FloraKind.Birch: return "Береза";
                case FloraKind.Oak: return "Дуб";
                case FloraKind.Spruce: return "Ялина";
                case FloraKind.Willow: return "Верба";
                case FloraKind.Maple: return "Клен";
                case FloraKind.Palm: return "Пальма";
                case FloraKind.Linden: return "Липа";
                case FloraKind.Porcini: return "Білі гриби";
                case FloraKind.Chanterelle: return "Лисички";
                case FloraKind.Honeyagaric: return "Опеньки";
                case FloraKind.Hazel: return "Ліщина (горіхи)";
                case FloraKind.Herbs: return "Лікарські трави";
                case FloraKind.WildApple: return "Дика яблуня";
                case FloraKind.Raspberry: return "Малина";
                case FloraKind.Blueberry: return "Чорниці";
                case FloraKind.Strawberry: return "Суниці";
                case FloraKind.WildGarlic: return "Черемша";
                case FloraKind.GardenApple: return "Яблуня в саду";
                case FloraKind.GardenPear: return "Груша в саду";
                case FloraKind.GardenCherry: return "Вишня в саду";
                case FloraKind.GardenPlum: return "Слива в саду";
                case FloraKind.GardenWalnut: return "Горіх у саду";
            }
            return "";
        }

        /// <summary>What gathering it gives (wild plants and garden trees); -1 = berries / wood as before.</summary>
        public static int Product(int f)
        {
            switch ((FloraKind)f)
            {
                case FloraKind.Porcini:
                case FloraKind.Chanterelle:
                case FloraKind.Honeyagaric: return (int)FoodKind.Mushrooms;
                case FloraKind.Hazel:
                case FloraKind.GardenWalnut: return (int)FoodKind.Nuts;
                case FloraKind.Herbs: return (int)FoodKind.Herbs;
                case FloraKind.WildApple:
                case FloraKind.GardenApple: return (int)FoodKind.Fruit;
                case FloraKind.GardenPear: return (int)FoodKind.Pears;
                case FloraKind.GardenCherry: return (int)FoodKind.Cherries;
                case FloraKind.GardenPlum: return (int)FoodKind.Plums;
                case FloraKind.WildGarlic: return (int)FoodKind.Onion;
                case FloraKind.Raspberry:
                case FloraKind.Blueberry:
                case FloraKind.Strawberry: return (int)FoodKind.Berries;
            }
            return -1;
        }

        /// <summary>Season multiplier of the regrowth: mushrooms in autumn and after rain, fruit in summer and autumn.</summary>
        public static float SeasonFactor(int f, Season s)
        {
            if (f == 0 || IsTree(f)) return 1f;
            if (IsMushroom(f)) return s == Season.Winter ? 0f : s == Season.Autumn ? 2.2f : s == Season.Summer ? 1f : 0.5f;
            switch ((FloraKind)f)
            {
                case FloraKind.Hazel:
                case FloraKind.GardenWalnut: return s == Season.Autumn ? 1.8f : s == Season.Summer ? 0.6f : 0f;
                case FloraKind.Herbs:
                case FloraKind.WildGarlic: return s == Season.Winter ? 0f : s == Season.Spring ? 1.4f : 1f;
                case FloraKind.GardenCherry:
                case FloraKind.Strawberry: return s == Season.Summer ? 1.6f : s == Season.Spring ? 0.5f : s == Season.Autumn ? 0.3f : 0f;
                case FloraKind.WildApple:
                case FloraKind.GardenApple:
                case FloraKind.GardenPear:
                case FloraKind.GardenPlum: return s == Season.Autumn ? 1.7f : s == Season.Summer ? 1f : s == Season.Spring ? 0.15f : 0f;
            }
            return s == Season.Winter ? 0f : 1f;
        }

        /// <summary>Stage 27: a tree kind for a new settlement's forest (0 = the classic tree / pine).</summary>
        public static int WildTreeFor(VillageLife.World.Biome biome, float tempC, float moisture, int hash)
        {
            int h = hash % 100;
            if (h < 40) return 0;
            switch (biome)
            {
                case VillageLife.World.Biome.Forest:
                    if (tempC < 9f) return h < 75 ? (int)FloraKind.Spruce : (int)FloraKind.Birch;
                    return h < 55 ? (int)FloraKind.Oak : h < 70 ? (int)FloraKind.Birch : h < 82 ? (int)FloraKind.Maple : h < 92 ? (int)FloraKind.Linden : (int)FloraKind.Willow;
                case VillageLife.World.Biome.Grassland:
                    if (tempC > 22f && h > 85) return (int)FloraKind.Palm;
                    return moisture > 0.6f && h < 60 ? (int)FloraKind.Willow : h < 70 ? (int)FloraKind.Oak : h < 85 ? (int)FloraKind.Linden : (int)FloraKind.Birch;
                case VillageLife.World.Biome.Tundra:
                case VillageLife.World.Biome.Mountain:
                    return h < 70 ? (int)FloraKind.Spruce : (int)FloraKind.Birch;
            }
            return 0;
        }

        /// <summary>Stage 27: a gathering plant for the ground of a biome (0 = none).</summary>
        public static int WildPlantFor(VillageLife.World.Biome biome, float tempC, int hash)
        {
            int h = hash % 100;
            switch (biome)
            {
                case VillageLife.World.Biome.Forest:
                    return h < 24 ? (int)FloraKind.Porcini : h < 40 ? (int)FloraKind.Chanterelle : h < 50 ? (int)FloraKind.Honeyagaric :
                           h < 62 ? (int)FloraKind.Hazel : h < 72 ? (int)FloraKind.Blueberry : h < 80 ? (int)FloraKind.Raspberry :
                           h < 88 ? (int)FloraKind.WildGarlic : h < 94 ? (int)FloraKind.Herbs : (int)FloraKind.WildApple;
                case VillageLife.World.Biome.Grassland:
                    return h < 26 ? (int)FloraKind.Herbs : h < 44 ? (int)FloraKind.Strawberry : h < 58 ? (int)FloraKind.WildApple :
                           h < 70 ? (int)FloraKind.Raspberry : h < 80 ? (int)FloraKind.Hazel : h < 90 ? (int)FloraKind.Porcini : (int)FloraKind.WildGarlic;
                case VillageLife.World.Biome.Tundra:
                    return h < 45 ? (int)FloraKind.Blueberry : h < 70 ? (int)FloraKind.Porcini : h < 85 ? (int)FloraKind.Herbs : 0;
                case VillageLife.World.Biome.Mountain:
                    return h < 40 ? (int)FloraKind.Herbs : h < 60 ? (int)FloraKind.Blueberry : 0;
            }
            return 0;
        }

        /// <summary>Amount and daily regrowth of a gathering plant.</summary>
        public static void Yield(int f, out float amount, out float regen)
        {
            if (IsMushroom(f)) { amount = 6f; regen = 3f; return; }
            switch ((FloraKind)f)
            {
                case FloraKind.Hazel: amount = 8f; regen = 2.5f; return;
                case FloraKind.Herbs: amount = 5f; regen = 2.5f; return;
                case FloraKind.WildGarlic: amount = 5f; regen = 3f; return;
                case FloraKind.WildApple: amount = 12f; regen = 3f; return;
                case FloraKind.Strawberry: amount = 5f; regen = 4f; return;
            }
            if (IsGarden(f)) { amount = 14f; regen = 4f; return; }
            amount = 8f; regen = 5f;
        }

        /// <summary>Days a garden sapling needs to bear fruit.</summary>
        public static float GrowDays(int f) => f == (int)FloraKind.GardenWalnut ? 10f : f == (int)FloraKind.GardenCherry ? 6f : 7f;
    }
}
