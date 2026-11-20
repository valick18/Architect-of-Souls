using System;
using UnityEngine;
using VillageLife.World;

namespace VillageLife.Animals
{
    /// <summary>Contract order: never reorder, append only.</summary>
    public enum AnimalKind { Rabbit, Deer, Boar, Wolf, Bear, Fox, Goat, Sheep, Cow, Horse, Chicken, Duck, Dog }

    public enum AnimalDiet { Herbivore, Omnivore, Predator }

    /// <summary>What a tame animal gives every day (collected by a herder into the settlement stock).</summary>
    public enum AnimalProduct { None, Milk, Eggs, Wool }

    /// <summary>Behaviour states of an animal (pure simulation, read by AnimalView for animation).</summary>
    public enum AnimalState { Idle, Wander, Graze, Sleep, Flee, Chase, Attack, Eat, Follow, Raid, Dead }

    /// <summary>Static rules of one kind of animal.</summary>
    public sealed class AnimalKindInfo
    {
        public AnimalKind Kind;
        public string Name;          // nominative: "вовк"
        public string Accusative;    // "вовка" (приручив вовка)
        public string Plural;        // genitive plural: "вовків"
        public float Size;           // body length in world units (villager ~1.7 tall)
        public float WalkSpeed;      // units per game minute (villager walks 0.8)
        public float RunSpeed;
        public AnimalDiet Diet;
        public int HerdMin, HerdMax;
        public bool Tameable;
        public float TameEase;       // added to the taming chance (negative = hard)
        public float MaxHealth;
        public float Meat;           // meat units for the stock when hunted
        public AnimalProduct Product;
        public float ProductPerDay;
        public AnimalProduct Product2;
        public float Product2PerDay;
        public float Damage;         // per bite to villagers / animals
        public bool AttacksVillagers;   // wolves, bears; boars only when provoked
        public bool Dangerous;          // counter-attacks hunters (wolf, bear, boar)
        public bool StealsPoultry;      // fox
        public bool Bird;
        public bool Nocturnal;          // active at night instead of sleeping
        public float Shyness;           // flee distance from villagers (units)
        public Color[] Coats;           // coat colour variants
    }

    public static class AnimalInfo
    {
        public const int KindCount = 13;
        public const int Variants = 3;
        static AnimalKindInfo[] _all;

        public static AnimalKindInfo Get(AnimalKind k)
        {
            Ensure();
            int i = (int)k;
            return i >= 0 && i < _all.Length ? _all[i] : _all[0];
        }

        public static string Name(AnimalKind k) => Get(k).Name;
        public static bool IsPredator(AnimalKind k) => Get(k).Diet == AnimalDiet.Predator;
        /// <summary>Huntable prey (not a predator): rabbits, deer, boars, goats, sheep, cows, horses, birds.</summary>
        public static bool IsPrey(AnimalKind k) => Get(k).Diet != AnimalDiet.Predator;

        static Color C(float r, float g, float b) => new Color(r, g, b);

        static void Ensure()
        {
            if (_all != null) return;
            _all = new AnimalKindInfo[KindCount];
            Add(AnimalKind.Rabbit, "заєць", "зайця", "зайців", 0.45f, 0.6f, 3.0f, AnimalDiet.Herbivore, 1, 3, false, 0f, 15f, 1f,
                AnimalProduct.None, 0f, 0f, false, false, 9f, new[] { C(0.62f, 0.52f, 0.40f), C(0.72f, 0.66f, 0.56f), C(0.45f, 0.38f, 0.30f) });
            Add(AnimalKind.Deer, "олень", "оленя", "оленів", 1.5f, 0.8f, 3.2f, AnimalDiet.Herbivore, 2, 5, false, 0f, 60f, 6f,
                AnimalProduct.None, 0f, 0f, false, false, 14f, new[] { C(0.60f, 0.40f, 0.22f), C(0.68f, 0.48f, 0.28f), C(0.50f, 0.34f, 0.20f) });
            Add(AnimalKind.Boar, "кабан", "кабана", "кабанів", 1.2f, 0.65f, 2.4f, AnimalDiet.Omnivore, 2, 5, false, 0f, 85f, 7f,
                AnimalProduct.None, 0f, 14f, false, true, 7f, new[] { C(0.30f, 0.24f, 0.20f), C(0.38f, 0.30f, 0.24f), C(0.24f, 0.20f, 0.18f) });
            Add(AnimalKind.Wolf, "вовк", "вовка", "вовків", 1.25f, 0.9f, 2.8f, AnimalDiet.Predator, 3, 6, true, -0.2f, 70f, 3f,
                AnimalProduct.None, 0f, 12f, true, true, 18f, new[] { C(0.52f, 0.52f, 0.50f), C(0.40f, 0.38f, 0.36f), C(0.66f, 0.62f, 0.56f) });
            Add(AnimalKind.Bear, "ведмідь", "ведмедя", "ведмедів", 1.9f, 0.6f, 2.2f, AnimalDiet.Predator, 1, 1, false, 0f, 220f, 12f,
                AnimalProduct.None, 0f, 30f, true, true, 10f, new[] { C(0.36f, 0.24f, 0.15f), C(0.28f, 0.19f, 0.12f), C(0.45f, 0.32f, 0.20f) });
            Add(AnimalKind.Fox, "лисиця", "лисицю", "лисиць", 0.85f, 0.8f, 2.6f, AnimalDiet.Predator, 1, 2, false, 0f, 30f, 1.5f,
                AnimalProduct.None, 0f, 4f, false, false, 12f, new[] { C(0.85f, 0.42f, 0.14f), C(0.78f, 0.36f, 0.12f), C(0.90f, 0.52f, 0.22f) });
            Add(AnimalKind.Goat, "коза", "козу", "кіз", 0.95f, 0.6f, 2.1f, AnimalDiet.Herbivore, 2, 6, true, 0.15f, 40f, 3f,
                AnimalProduct.Milk, 1.5f, 0f, false, false, 8f, new[] { C(0.90f, 0.88f, 0.82f), C(0.55f, 0.42f, 0.30f), C(0.30f, 0.27f, 0.25f) });
            Add(AnimalKind.Sheep, "вівця", "вівцю", "овець", 1.0f, 0.5f, 1.7f, AnimalDiet.Herbivore, 3, 8, true, 0.2f, 40f, 3f,
                AnimalProduct.Wool, 1f, 0f, false, false, 7f, new[] { C(0.95f, 0.93f, 0.88f), C(0.86f, 0.82f, 0.74f), C(0.32f, 0.29f, 0.27f) });
            Add(AnimalKind.Cow, "корова", "корову", "корів", 1.8f, 0.45f, 1.4f, AnimalDiet.Herbivore, 2, 6, true, 0.05f, 110f, 10f,
                AnimalProduct.Milk, 3f, 0f, false, false, 6f, new[] { C(0.45f, 0.28f, 0.16f), C(0.92f, 0.90f, 0.86f), C(0.20f, 0.18f, 0.17f) });
            Add(AnimalKind.Horse, "кінь", "коня", "коней", 2.0f, 0.8f, 3.4f, AnimalDiet.Herbivore, 3, 7, true, -0.05f, 100f, 9f,
                AnimalProduct.None, 0f, 0f, false, false, 12f, new[] { C(0.48f, 0.30f, 0.16f), C(0.22f, 0.18f, 0.16f), C(0.82f, 0.78f, 0.70f) });
            Add(AnimalKind.Chicken, "курка", "курку", "курей", 0.42f, 0.4f, 1.4f, AnimalDiet.Herbivore, 3, 7, true, 0.25f, 10f, 1f,
                AnimalProduct.Eggs, 1f, 0f, false, false, 5f, new[] { C(0.95f, 0.92f, 0.84f), C(0.72f, 0.40f, 0.18f), C(0.30f, 0.24f, 0.20f) });
            Add(AnimalKind.Duck, "качка", "качку", "качок", 0.42f, 0.35f, 1.3f, AnimalDiet.Herbivore, 2, 6, true, 0.2f, 10f, 1f,
                AnimalProduct.Eggs, 0.7f, 0f, false, false, 7f, new[] { C(0.48f, 0.40f, 0.30f), C(0.92f, 0.92f, 0.90f), C(0.36f, 0.30f, 0.24f) });
            Add(AnimalKind.Dog, "собака", "собаку", "собак", 0.95f, 0.9f, 2.7f, AnimalDiet.Predator, 1, 2, false, 0f, 60f, 2f,
                AnimalProduct.None, 0f, 10f, false, true, 0f, new[] { C(0.55f, 0.40f, 0.26f), C(0.25f, 0.22f, 0.20f), C(0.85f, 0.78f, 0.64f) });
            var sheep = _all[(int)AnimalKind.Sheep]; sheep.Product2 = AnimalProduct.Milk; sheep.Product2PerDay = 0.5f;
            var cowInfo = _all[(int)AnimalKind.Cow]; cowInfo.Product2 = AnimalProduct.None;
            _all[(int)AnimalKind.Wolf].Nocturnal = true;
            _all[(int)AnimalKind.Fox].Nocturnal = true;
            _all[(int)AnimalKind.Fox].StealsPoultry = true;
            _all[(int)AnimalKind.Chicken].Bird = true;
            _all[(int)AnimalKind.Duck].Bird = true;
        }

        static void Add(AnimalKind k, string name, string acc, string plural, float size, float walk, float run, AnimalDiet diet,
                        int herdMin, int herdMax, bool tameable, float tameEase, float hp, float meat, AnimalProduct product, float perDay,
                        float damage, bool attacksVillagers, bool dangerous, float shyness, Color[] coats)
        {
            _all[(int)k] = new AnimalKindInfo
            {
                Kind = k, Name = name, Accusative = acc, Plural = plural, Size = size, WalkSpeed = walk, RunSpeed = run, Diet = diet,
                HerdMin = herdMin, HerdMax = herdMax, Tameable = tameable, TameEase = tameEase, MaxHealth = hp, Meat = meat,
                Product = product, ProductPerDay = perDay, Damage = damage, AttacksVillagers = attacksVillagers, Dangerous = dangerous,
                Shyness = shyness, Coats = coats
            };
        }

        /// <summary>Ukrainian name of a product.</summary>
        public static string ProductName(AnimalProduct p) =>
            p == AnimalProduct.Milk ? "молоко" : p == AnimalProduct.Eggs ? "яйця" : p == AnimalProduct.Wool ? "вовна" : "нічого";

        /// <summary>Cause of death text for a villager killed by this kind (\"... помер від нападу вовків\").</summary>
        public static string DeathCause(AnimalKind k)
        {
            switch (k)
            {
                case AnimalKind.Wolf: return "нападу вовків";
                case AnimalKind.Bear: return "нападу ведмедя";
                case AnimalKind.Boar: return "нападу кабана";
                case AnimalKind.Dog: return "нападу собаки";
                default: return "нападу дикого звіра";
            }
        }

        /// <summary>Spawn weight of a kind at a place (biome, elevation, temperature, nearby water).</summary>
        public static float SpawnWeight(AnimalKind k, Biome b, float elevation01, float temperatureC, bool nearWater)
        {
            switch (b)
            {
                case Biome.Forest:
                    switch (k)
                    {
                        case AnimalKind.Deer: return 3f;
                        case AnimalKind.Boar: return 2f;
                        case AnimalKind.Rabbit: return 2f;
                        case AnimalKind.Fox: return 1.3f;
                        case AnimalKind.Wolf: return 1.1f;
                        case AnimalKind.Bear: return 0.35f;
                        case AnimalKind.Duck: return nearWater ? 0.8f : 0f;
                    }
                    return 0f;
                case Biome.Grassland:
                    switch (k)
                    {
                        case AnimalKind.Rabbit: return 3f;
                        case AnimalKind.Horse: return 1.4f;
                        case AnimalKind.Cow: return 1.1f;
                        case AnimalKind.Sheep: return 1.2f;
                        case AnimalKind.Goat: return elevation01 > 0.45f ? 2f : 0.3f;
                        case AnimalKind.Duck: return nearWater ? 1.6f : 0f;
                        case AnimalKind.Chicken: return temperatureC > 14f ? 1.1f : 0.1f;
                        case AnimalKind.Deer: return 0.6f;
                        case AnimalKind.Fox: return 0.6f;
                        case AnimalKind.Wolf: return 0.45f;
                    }
                    return 0f;
                case Biome.Tundra:
                case Biome.Snow:
                    switch (k)
                    {
                        case AnimalKind.Deer: return 1.6f;
                        case AnimalKind.Rabbit: return 1.4f;
                        case AnimalKind.Wolf: return 1f;
                        case AnimalKind.Fox: return 0.9f;
                        case AnimalKind.Bear: return 0.5f;
                    }
                    return 0f;
                case Biome.Mountain:
                    switch (k)
                    {
                        case AnimalKind.Goat: return 3f;
                        case AnimalKind.Sheep: return 1f;
                        case AnimalKind.Bear: return 0.35f;
                        case AnimalKind.Wolf: return 0.3f;
                    }
                    return 0f;
                case Biome.Desert:
                    switch (k)
                    {
                        case AnimalKind.Rabbit: return 1f;
                        case AnimalKind.Fox: return 0.9f;
                        case AnimalKind.Goat: return 0.8f;
                        case AnimalKind.Horse: return 0.4f;
                    }
                    return 0f;
                case Biome.Beach:
                    switch (k)
                    {
                        case AnimalKind.Duck: return 2f;
                        case AnimalKind.Rabbit: return 0.5f;
                        case AnimalKind.Chicken: return temperatureC > 18f ? 0.6f : 0f;
                    }
                    return 0f;
                default:
                    return 0f;
            }
        }
    }
}
