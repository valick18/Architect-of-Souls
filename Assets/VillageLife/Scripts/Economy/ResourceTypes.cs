using System;
using UnityEngine;
using VillageLife.Core;

namespace VillageLife.Economy
{
    public enum ResourceType { Berries, Fish, Wood, Water,
        // Stage 14 (appended: saves store the type as an int)
        Stone }

    public static class ResourceInfo
    {
        static readonly string[] Names = { "Ягоди", "Риба", "Деревина", "Вода", "Камінь" };
        public static string GetName(ResourceType t) => Names[(int)t];
        public static bool IsFood(ResourceType t) => t == ResourceType.Berries || t == ResourceType.Fish;

        /// <summary>Food need points restored by eating one unit.</summary>
        public static float FoodValue(ResourceType t) => t == ResourceType.Berries ? 30f : t == ResourceType.Fish ? 50f : 0f;

        /// <summary>Season multiplier for natural regrowth (winter: no berries).</summary>
        public static float SeasonalRegen(ResourceType t, Season s)
        {
            switch (t)
            {
                case ResourceType.Berries: return s == Season.Winter ? 0f : s == Season.Autumn ? 1.5f : s == Season.Summer ? 1.2f : 1f;
                case ResourceType.Fish: return s == Season.Winter ? 0.5f : 1f;
                case ResourceType.Wood: return s == Season.Winter ? 0.3f : 1f;
                default: return 1f;
            }
        }
    }

    /// <summary>A harvestable thing in the world (bush, tree, fishing spot, water access point).</summary>
    [Serializable]
    public sealed class ResourceNode
    {
        public int Id;
        public int SettlementId;
        public ResourceType Type;
        public Vector3 Position;   // unit direction on the planet
        public float Amount;
        public float MaxAmount;
        public float RegenPerDay;
        /// <summary>Stage 14: a tree that was cut down (stump and logs, then a sapling that grows back).</summary>
        public bool Felled;
        /// <summary>Stage 14: 0..1 growth of the new tree on a felled spot.</summary>
        public float Growth;
        /// <summary>Stage 18: a field: the FoodKind its harvest becomes (-1 = an ordinary bush, tree or spot).</summary>
        public int Crop = -1;
        /// <summary>Stage 27: the kind of plant (FloraKind; 0 = classic tree / bush). Garden trees: Growth -1 = an empty
        /// plot, 0..1 a growing sapling, 1 = a grown tree that bears fruit.</summary>
        public int Flora;
        [NonSerialized] public int Workers;

        public bool Infinite => Type == ResourceType.Water;
        public bool Available => Infinite || Amount >= 1f;
        public int MaxWorkers => Type == ResourceType.Fish ? 2 : 1;

        public bool TakeUnit()
        {
            if (Infinite) return true;
            if (Amount < 1f) return false;
            Amount -= 1f;
            if (Type == ResourceType.Wood) Felled = true;   // Stage 14: the first cut fells the tree
            return true;
        }

        public void Regenerate(float days, float seasonMultiplier)
        {
            if (Infinite) return;
            if (Type == ResourceType.Wood && Felled)
            {
                // Stage 14: the logs lie until they are carried away, then a young tree grows (about 8 days)
                if (Amount >= 1f) return;
                if (Growth < 0f) return;   // Stage 40: an empty spot of a grove waits for a villager to plant it
                Growth += days * seasonMultiplier * 0.12f;
                if (Growth >= 1f) { Growth = 0f; Felled = false; Amount = MaxAmount; }
                return;
            }
            Amount = Mathf.Min(MaxAmount, Amount + RegenPerDay * seasonMultiplier * days);
        }
    }

    /// <summary>Communal camp stock of a settlement (Stage 3 turns it into real warehouses).</summary>
    [Serializable]
    public sealed class Stockpile
    {
        public float Berries, Fish, Wood;
        /// <summary>Stage 14: stone from the quarry (stone houses).</summary>
        public float Stone;
        /// <summary>Stage 46: era construction materials (clay -> brick, sand -> glass, steel, concrete).</summary>
        public float Clay, Brick, Sand, Glass, Steel, Concrete;
        /// <summary>Stage 69: mined metals (copper, iron, silver, gold) and forged iron nails for construction.</summary>
        public float Copper, Iron, Silver, Gold, Nails;
        /// <summary>Stage 74: crude oil pumped by Oil Derricks, refined Rocket Fuel, Batteries, Tobacco/Cigarettes &amp; Alcohol.</summary>
        public float Oil, Fuel, Batteries, Tobacco, Cigarettes, Alcohol;
        /// <summary>Stage 89: exotic planetary resources mined on colonized planets and delivered to the home planet for cosmic building upgrades.</summary>
        public float Titanium, Helium3, CryoCrystals, Iridium;
        /// <summary>Animal goods (Stage 7): meat from hunting, milk / eggs / wool from tame animals.</summary>
        public float Meat, Milk, Eggs, Wool;

        /// <summary>Stage 18: all other food kinds (index = FoodKind; the five old kinds keep their own fields) and coins.</summary>
        public float[] Goods;
        public float Money;

        void EnsureGoods()
        {
            if (Goods == null || Goods.Length < FoodInfo.Count)
            {
                var g = new float[FoodInfo.Count];
                if (Goods != null) System.Array.Copy(Goods, g, Goods.Length);
                Goods = g;
            }
        }

        public float GetFood(FoodKind k)
        {
            switch (k)
            {
                case FoodKind.Berries: return Berries;
                case FoodKind.Fish: return Fish;
                case FoodKind.Meat: return Meat;
                case FoodKind.Milk: return Milk;
                case FoodKind.Eggs: return Eggs;
            }
            return Goods != null && (int)k < Goods.Length ? Goods[(int)k] : 0f;
        }

        public void AddFood(FoodKind k, float amount)
        {
            switch (k)
            {
                case FoodKind.Berries: Berries = Mathf.Max(0f, Berries + amount); return;
                case FoodKind.Fish: Fish = Mathf.Max(0f, Fish + amount); return;
                case FoodKind.Meat: Meat = Mathf.Max(0f, Meat + amount); return;
                case FoodKind.Milk: Milk = Mathf.Max(0f, Milk + amount); return;
                case FoodKind.Eggs: Eggs = Mathf.Max(0f, Eggs + amount); return;
            }
            EnsureGoods();
            Goods[(int)k] = Mathf.Max(0f, Goods[(int)k] + amount);
        }

        /// <summary>Takes up to max units of a kind; returns how much was taken.</summary>
        public float TakeFood(FoodKind k, float max)
        {
            float take = Mathf.Min(GetFood(k), Mathf.Max(0f, max));
            if (take > 0f) AddFood(k, -take);
            return take;
        }

        /// <summary>Stage 18: a villager drops what he carries: a harvested crop goes to its own kind.</summary>
        public void AddCarry(ResourceType t, float amount, int foodKind)
        {
            if (foodKind >= 0 && foodKind < FoodInfo.Count) AddFood((FoodKind)foodKind, amount);
            else Add(t, amount);
        }

        /// <summary>Everything edible: berries, fish, meat, milk, eggs and (Stage 18) bread, vegetables, cheese, honey...</summary>
        public float Food
        {
            get
            {
                float f = Berries + Fish + Meat + Milk + Eggs;
                if (Goods != null)
                    for (int i = 0; i < Goods.Length && i < FoodInfo.Count; i++)
                    {
                        var k = (FoodKind)i;
                        if (k == FoodKind.Berries || k == FoodKind.Fish || k == FoodKind.Meat || k == FoodKind.Milk || k == FoodKind.Eggs) continue;
                        if (FoodInfo.Edible(k)) f += Goods[i];
                    }
                return f;
            }
        }

        /// <summary>Food that keeps through the winter (grain and flour count too: they become bread).</summary>
        public float LastingFood
        {
            get
            {
                float f = 0f;
                for (int i = 0; i < FoodInfo.Count; i++) if (FoodInfo.Keeps((FoodKind)i)) f += GetFood((FoodKind)i);
                return f;
            }
        }

        public float Get(ResourceType t) =>
            t == ResourceType.Berries ? Berries : t == ResourceType.Fish ? Fish : t == ResourceType.Wood ? Wood : t == ResourceType.Stone ? Stone : 0f;

        public void Add(ResourceType t, float amount)
        {
            switch (t)
            {
                case ResourceType.Berries: Berries += amount; break;
                case ResourceType.Fish: Fish += amount; break;
                case ResourceType.Wood: Wood += amount; break;
                case ResourceType.Stone: Stone += amount; break;
            }
        }

        public float TakeWood(float max)
        {
            float take = Mathf.Min(Mathf.Floor(Wood), max);
            if (take < 1f) return 0f;
            Wood -= take;
            return take;
        }

        public bool TakeFood(out ResourceType type)
        {
            // Stage 18: what spoils first is eaten first; hearty food (bread, cheese, smoked) fills like fish
            if (Goods != null)
            {
                FoodKind best = FoodKind.Wheat;
                float bestSpoil = -1f;
                for (int i = 0; i < Goods.Length && i < FoodInfo.Count; i++)
                {
                    var k = (FoodKind)i;
                    if (Goods[i] < 1f || !FoodInfo.Edible(k)) continue;
                    float sp = FoodInfo.SpoilPerDay(k);
                    if (sp > bestSpoil) { bestSpoil = sp; best = k; }
                }
                if (bestSpoil >= 0f && (bestSpoil >= 0.05f || (Milk < 1f && Meat < 1f && Fish < 1f && Berries < 1f && Eggs < 1f)))
                {
                    Goods[(int)best] -= 1f;
                    type = FoodInfo.Nourishment(best) >= 1.5f ? ResourceType.Fish : ResourceType.Berries;
                    return true;
                }
            }
            // meat counts as fish (same food value), milk and eggs as berries; perishables first
            if (Milk >= 1f) { Milk -= 1f; type = ResourceType.Berries; return true; }
            if (Meat >= 1f) { Meat -= 1f; type = ResourceType.Fish; return true; }
            if (Fish >= 1f) { Fish -= 1f; type = ResourceType.Fish; return true; }
            if (Eggs >= 1f) { Eggs -= 1f; type = ResourceType.Berries; return true; }
            if (Berries >= 1f) { Berries -= 1f; type = ResourceType.Berries; return true; }
            // Fallback: combine fractional remainders (< 1.0 each) so villagers never deadlock at a "full" storehouse
            if (Food >= 0.5f)
            {
                float need = 1f;
                if (Goods != null)
                    for (int i = 0; i < Goods.Length && i < FoodInfo.Count && need > 1e-4f; i++)
                    {
                        var k = (FoodKind)i;
                        if (k == FoodKind.Berries || k == FoodKind.Fish || k == FoodKind.Meat || k == FoodKind.Milk || k == FoodKind.Eggs) continue;
                        if (Goods[i] <= 0f || !FoodInfo.Edible(k)) continue;
                        float take = Mathf.Min(Goods[i], need);
                        Goods[i] -= take;
                        need -= take;
                    }
                if (need > 1e-4f && Milk > 0f) { float take = Mathf.Min(Milk, need); Milk -= take; need -= take; }
                if (need > 1e-4f && Meat > 0f) { float take = Mathf.Min(Meat, need); Meat -= take; need -= take; }
                if (need > 1e-4f && Fish > 0f) { float take = Mathf.Min(Fish, need); Fish -= take; need -= take; }
                if (need > 1e-4f && Eggs > 0f) { float take = Mathf.Min(Eggs, need); Eggs -= take; need -= take; }
                if (need > 1e-4f && Berries > 0f) { float take = Mathf.Min(Berries, need); Berries -= take; need -= take; }
                type = ResourceType.Berries;
                return true;
            }
            type = ResourceType.Berries;
            return false;
        }
    }
}
