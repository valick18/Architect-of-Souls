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
        Garden,
        // Stage 41: chicken/duck coop and ruling family castle
        Coop, Castle,
        // Stage 46: era construction material extraction & manufacturing buildings
        ClayPit, Brickworks, SandQuarry, Glassworks, SteelMill, ConcretePlant,
        // Stage 48: wood storage yard, visual material yard, and coastal shipyard
        WoodYard, MaterialYard, Shipyard,
        // Stage 68: year-round glass greenhouse (grows food even in Winter!)
        Greenhouse,
        // Stage 69: metal mines (copper, iron, gold/silver) and coin mint
        CopperMine, IronMine, GoldSilverMine, Mint,
        // Stage 70: Hospital (4 upgrade tiers + Doctor) and Library (2 tiers: classic & modern)
        Hospital, Library,
        // Stage 74 (report 223323, 004544, 142301, 145848): Spaceport, OilRig, Refinery, BatteryFactory, Helipad (LandingPad) & Flying Car Pad (CarPad)
        Spaceport, OilRig, Refinery, BatteryFactory, LandingPad, CarPad,
        // Stage 90: Real clickable colonial terraforming & exotic mining buildings built by colonists!
        AtmosphereGenerator, OxygenGenerator, WaterGenerator, SolarStation, ExoticMine }

    /// <summary>Static building rules (cost, work, beds, upgrades). Hut -> wooden house -> stone house (masonry).</summary>
    public static class BuildingCatalog
    {
        public static string Name(BuildingType t, int level) => VillageLife.Core.Loc.Tr(RawName68(t, level));

        static string RawName68(BuildingType t, int level)
        {
            switch (t)
            {
                case BuildingType.Storehouse: return "Склад";
                case BuildingType.Farm: return "Поле";
                case BuildingType.Well: return "Колодязь";
                case BuildingType.Pen: return "Загін для худоби";
                case BuildingType.Watchtower: return level >= 2 ? "Кам'яна вежа" : "Вартова вежа";
                case BuildingType.Workshop:
                    return level >= 4 ? "Сучасний виробничий центр"
                         : level == 3 ? "Механічна мануфактура"
                         : level == 2 ? "Кам'яна майстерня"
                         : "Дерев'яна майстерня";
                case BuildingType.Granary: return "Комора";
                case BuildingType.Shrine: return "Церква";   // Stage 31: the sanctuary is a church (was «Святилище»)
                case BuildingType.Smithy: return "Кузня";
                case BuildingType.Tavern: return "Корчма";
                case BuildingType.Watermill: return "Водяний млин";
                case BuildingType.Winery: return "Виноробня";
                case BuildingType.School:
                    return level >= 3 ? "Університет" : level == 2 ? "Академія" : "Школа";   // Fix pack 6B + Stage 70
                case BuildingType.Hospital:
                    return level >= 4 ? "Сучасний медцентр"
                         : level == 3 ? "Міська лікарня"
                         : level == 2 ? "Лазарет"
                         : "Хатина лікаря";
                case BuildingType.Library:
                    return level >= 2 ? "Сучасна бібліотека" : "Бібліотека";
                case BuildingType.Spaceport: return "Космодром";
                case BuildingType.AtmosphereGenerator: return "Генератор атмосфери";
                case BuildingType.OxygenGenerator: return "Генератор кисню";
                case BuildingType.WaterGenerator: return "Генератор води";
                case BuildingType.SolarStation: return "Сонячна станція";
                case BuildingType.ExoticMine: return "Шахта екзо-ресурсів";
                case BuildingType.OilRig: return "Нафтова вишка";
                case BuildingType.Refinery: return "Нафтопереробний завод";
                case BuildingType.BatteryFactory: return "Завод акумуляторів";
                case BuildingType.LandingPad: return "Вертолітний майданчик";
                case BuildingType.CarPad: return "Парковка літаючих авто";
                case BuildingType.Garden: return "Сад";   // Stage 27
                case BuildingType.Windmill: return "Вітряк";
                case BuildingType.Bakery: return "Пекарня";
                case BuildingType.Dairy: return "Сироварня";
                case BuildingType.Smokehouse: return "Коптильня";
                case BuildingType.Apiary: return "Пасіка";
                case BuildingType.Pantry: return "Сушарня й варильня";
                case BuildingType.Barn: return "Хлів";
                case BuildingType.Coop: return "Курник";
                case BuildingType.Castle: return "Замок";
                case BuildingType.ClayPit: return "Глиняний кар'єр";
                case BuildingType.Brickworks: return "Цегельня";
                case BuildingType.SandQuarry: return "Піщаний кар'єр";
                case BuildingType.Glassworks: return "Склозавод";
                case BuildingType.SteelMill: return "Сталеварня";
                case BuildingType.ConcretePlant: return "Бетонний завод";
                case BuildingType.WoodYard: return "Склад дров";
                case BuildingType.MaterialYard: return "Склад матеріалів";
                case BuildingType.Shipyard: return "Верф";
                case BuildingType.Greenhouse: return "Теплиця";
                case BuildingType.CopperMine: return "Мідна шахта";
                case BuildingType.IronMine: return "Залізна шахта";
                case BuildingType.GoldSilverMine: return "Золото-срібна шахта";
                case BuildingType.Mint: return "Монетний двір";
            }
            switch (level)
            {
                case 1: return "Хатина";
                case 2: return "Дерев'яний будинок";
                case 3: return "Кам'яний будинок";
                case 4: return "Фахверкова садиба";
                case 5: return "Хата з верандою";
                case 6: return "Міська кам'яниця";
                case 7: return "Купецький особняк";
                case 8: return "Шляхетська вілла";
                case 9: return "Велика резиденція";
                case 10: return "Барокова садиба";
                case 11: return "Класицистичний маєток";
                case 12: return "Прибутковий дім";
                case 13: return "Вікторіанський особняк";
                case 14: return "Цегляний квартальний дім";
                case 15: return "Будинок Модерн";
                case 16: return "Арт-Деко висотка";
                case 17: return "Модерністський дім";
                case 18: return "Сучасний житловий комплекс";
                case 19: return "Еко-вежа з садом";
                case 20: return "Панорамна резиденція";
                default: return level >= 21 ? "Скляний хмарочос" : "Хатина";
            }
        }

        public static float WoodCost(BuildingType t, int level)
        {
            switch (t)
            {
                case BuildingType.Storehouse: return 16f;
                case BuildingType.Farm: return 12f;
                case BuildingType.Well: return 8f;
                case BuildingType.Pen: return 10f;
                case BuildingType.Watchtower: return level >= 2 ? 26f : 18f;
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
                case BuildingType.Coop: return 12f;
                case BuildingType.Castle: return 65f;
                case BuildingType.ClayPit: return 12f;
                case BuildingType.Brickworks: return 22f;
                case BuildingType.SandQuarry: return 12f;
                case BuildingType.Glassworks: return 24f;
                case BuildingType.SteelMill: return 32f;
                case BuildingType.ConcretePlant: return 34f;
                case BuildingType.WoodYard: return 10f;
                case BuildingType.MaterialYard: return 18f;
                case BuildingType.Shipyard: return 36f;
                case BuildingType.Greenhouse: return 18f;
                case BuildingType.CopperMine: return 16f;
                case BuildingType.IronMine: return 22f;
                case BuildingType.GoldSilverMine: return 26f;
                case BuildingType.Mint: return 28f;
                case BuildingType.OilRig: return 24f;
                case BuildingType.Refinery: return 30f;
                case BuildingType.BatteryFactory: return 26f;
                case BuildingType.LandingPad: return 16f;
                case BuildingType.CarPad: return 16f;
                case BuildingType.Spaceport: return 45f;
                case BuildingType.AtmosphereGenerator: return 22f;
                case BuildingType.OxygenGenerator: return 18f;
                case BuildingType.WaterGenerator: return 20f;
                case BuildingType.SolarStation: return 14f;
                case BuildingType.ExoticMine: return 24f;
            }
            if (level >= 5) return 36f + (level - 4) * 5f;
            return level >= 4 ? 36f : level >= 3 ? 28f : level >= 2 ? 22f : 10f;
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
                case BuildingType.Coop: return 160f;
                case BuildingType.Castle: return 720f;
                case BuildingType.ClayPit: return 180f;
                case BuildingType.Brickworks: return 280f;
                case BuildingType.SandQuarry: return 180f;
                case BuildingType.Glassworks: return 300f;
                case BuildingType.SteelMill: return 380f;
                case BuildingType.ConcretePlant: return 400f;
                case BuildingType.WoodYard: return 140f;
                case BuildingType.MaterialYard: return 220f;
                case BuildingType.Shipyard: return 420f;
                case BuildingType.Greenhouse: return 240f;
                case BuildingType.CopperMine: return 220f;
                case BuildingType.IronMine: return 280f;
                case BuildingType.GoldSilverMine: return 320f;
                case BuildingType.Mint: return 340f;
                case BuildingType.Hospital: return 280f + (level - 1) * 80f;
                case BuildingType.Library: return 260f + (level - 1) * 90f;
                case BuildingType.OilRig: return 260f;
                case BuildingType.Refinery: return 320f;
                case BuildingType.BatteryFactory: return 280f;
                case BuildingType.LandingPad: return 180f;
                case BuildingType.CarPad: return 180f;
                case BuildingType.Spaceport: return 420f;
                case BuildingType.AtmosphereGenerator: return 220f;
                case BuildingType.OxygenGenerator: return 180f;
                case BuildingType.WaterGenerator: return 200f;
                case BuildingType.SolarStation: return 150f;
                case BuildingType.ExoticMine: return 240f;
            }
            if (level >= 5) return 480f + (level - 4) * 45f;
            return level >= 4 ? 480f : level >= 3 ? 380f : level >= 2 ? 300f : 160f;
        }

        /// <summary>Stage 23: a home is for one family: husband, wife and their children, at most five people.</summary>
        public const int HouseCapacity = 5;

        public static int Beds(BuildingType t, int level)
        {
            if (t == BuildingType.Castle) return 10;
            if (t != BuildingType.Hut) return 0;
            if (level <= 3) return HouseCapacity;
            if (level == 4) return 6;
            if (level <= 11) return 6 + (level - 4);
            if (level <= 17) return 13 + (level - 11) * 2;
            return 25 + (level - 17) * 3;   // up to 37 beds for level 21 skyscraper
        }

        /// <summary>Highest level reachable without knowing the settlement (hut: wooden house). Kept for old callers.</summary>
        public static int MaxLevel(BuildingType t) => t == BuildingType.Hut ? 2 : 1;

        /// <summary>Stage 45: Highest residential level this settlement can build (1..21) based on researched technologies.</summary>
        public static int MaxLevel(BuildingType t, Settlements.SettlementData s)
        {
            if (t == BuildingType.Workshop)
            {
                if (Technologies.TechTree.Has(s, Technologies.TechId.ConcreteTech)) return 4;
                if (Technologies.TechTree.Has(s, Technologies.TechId.Steelmaking)) return 3;
                if (Technologies.TechTree.Has(s, Technologies.TechId.Brickmaking) || Technologies.TechTree.Has(s, Technologies.TechId.Masonry)) return 2;
                return 1;
            }
            if (t == BuildingType.Hospital)
            {
                if (Technologies.TechTree.Has(s, Technologies.TechId.Modernism)) return 4;
                if (Technologies.TechTree.Has(s, Technologies.TechId.Chemistry)) return 3;
                if (Technologies.TechTree.Has(s, Technologies.TechId.Masonry) || Technologies.TechTree.Has(s, Technologies.TechId.Brickmaking)) return 2;
                return 1;
            }
            if (t == BuildingType.Library)
                return Technologies.TechTree.Has(s, Technologies.TechId.Modernism) ? 2 : 1;
            if (t == BuildingType.Watchtower)
                return Technologies.TechTree.Has(s, Technologies.TechId.Masonry) ? 2 : 1;
            if (t == BuildingType.School)
            {
                if (Technologies.TechTree.Has(s, Technologies.TechId.Philosophy)) return 3;
                if (Technologies.TechTree.Has(s, Technologies.TechId.Mathematics)) return 2;
                return 1;
            }
            if (t != BuildingType.Hut) return 1;
            if (Technologies.TechTree.Has(s, Technologies.TechId.Skyscrapers)) return 21;
            if (Technologies.TechTree.Has(s, Technologies.TechId.Modernism)) return 18;
            if (Technologies.TechTree.Has(s, Technologies.TechId.Industrialization)) return 16;
            if (Technologies.TechTree.Has(s, Technologies.TechId.Classicism)) return 13;
            if (Technologies.TechTree.Has(s, Technologies.TechId.RenaissanceArt)) return 10;
            if (Technologies.TechTree.Has(s, Technologies.TechId.UrbanPlanning)) return 7;
            if (Technologies.TechTree.Has(s, Technologies.TechId.GrandArchitecture)) return 4;
            return Technologies.TechTree.Has(s, Technologies.TechId.Masonry) ? 3 : 2;
        }

        /// <summary>Absolute model limit (used by StartUpgrade; callers gate by technology).</summary>
        public static int HardMaxLevel(BuildingType t) =>
            t == BuildingType.Hut ? 21
          : (t == BuildingType.Workshop || t == BuildingType.Hospital) ? 4
          : t == BuildingType.School ? 3
          : (t == BuildingType.Library || t == BuildingType.Watchtower) ? 2 : 1;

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
                case BuildingType.Coop: return Technologies.TechTree.Has(s, Technologies.TechId.Poultry) || Technologies.TechTree.Has(s, Technologies.TechId.Taming);
                case BuildingType.Castle: return Technologies.TechTree.Has(s, Technologies.TechId.Castlecraft) || Technologies.TechTree.EraOf(s) >= 3;
                case BuildingType.ClayPit:
                case BuildingType.Brickworks: return Technologies.TechTree.Has(s, Technologies.TechId.Brickmaking);
                case BuildingType.SandQuarry:
                case BuildingType.Glassworks: return Technologies.TechTree.Has(s, Technologies.TechId.Glassmaking);
                case BuildingType.SteelMill: return Technologies.TechTree.Has(s, Technologies.TechId.Steelmaking);
                case BuildingType.ConcretePlant: return Technologies.TechTree.Has(s, Technologies.TechId.ConcreteTech);
                case BuildingType.WoodYard: return true;   // Stage 48: available right from the early stages
                case BuildingType.MaterialYard: return Technologies.TechTree.Has(s, Technologies.TechId.Brickmaking) || Technologies.TechTree.Has(s, Technologies.TechId.Masonry);
                case BuildingType.Shipyard: return Technologies.TechTree.Has(s, Technologies.TechId.Shipbuilding);
                case BuildingType.Greenhouse: return Technologies.TechTree.Has(s, Technologies.TechId.Greenhouses);
                case BuildingType.CopperMine: return Technologies.TechTree.Has(s, Technologies.TechId.CopperMining);
                case BuildingType.IronMine: return Technologies.TechTree.Has(s, Technologies.TechId.IronMining);
                case BuildingType.GoldSilverMine: return Technologies.TechTree.Has(s, Technologies.TechId.PreciousMining);
                case BuildingType.Mint: return Technologies.TechTree.Has(s, Technologies.TechId.Currency);
                case BuildingType.Hospital: return Technologies.TechTree.Has(s, Technologies.TechId.Medicine);
                case BuildingType.Library: return Technologies.TechTree.Has(s, Technologies.TechId.Writing) && (Technologies.TechTree.Has(s, Technologies.TechId.Philosophy) || Technologies.TechTree.Has(s, Technologies.TechId.Mathematics));
                case BuildingType.Spaceport: return Technologies.TechTree.Has(s, Technologies.TechId.Rocketry);
                case BuildingType.AtmosphereGenerator: return Technologies.TechTree.Has(s, Technologies.TechId.AtmosphericEngineering) || Technologies.TechTree.Has(s, Technologies.TechId.Rocketry);
                case BuildingType.OxygenGenerator: return Technologies.TechTree.Has(s, Technologies.TechId.OxygenGenerator) || Technologies.TechTree.Has(s, Technologies.TechId.Rocketry);
                case BuildingType.WaterGenerator: return Technologies.TechTree.Has(s, Technologies.TechId.WaterGenerator) || Technologies.TechTree.Has(s, Technologies.TechId.Rocketry);
                case BuildingType.SolarStation: return Technologies.TechTree.Has(s, Technologies.TechId.Electricity) || Technologies.TechTree.Has(s, Technologies.TechId.Rocketry);
                case BuildingType.ExoticMine: return Technologies.TechTree.Has(s, Technologies.TechId.Rocketry);
                case BuildingType.OilRig: return Technologies.TechTree.Has(s, Technologies.TechId.Industrialization);
                case BuildingType.Refinery: return Technologies.TechTree.Has(s, Technologies.TechId.Chemistry) && Technologies.TechTree.Has(s, Technologies.TechId.Industrialization);
                case BuildingType.BatteryFactory: return Technologies.TechTree.Has(s, Technologies.TechId.Batteries);
                case BuildingType.LandingPad: return Technologies.TechTree.Has(s, Technologies.TechId.Helicopters);
                case BuildingType.CarPad: return Technologies.TechTree.Has(s, Technologies.TechId.FlyingCars);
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
                case BuildingType.Coop: return "«Птахівництво» або «Приручення тварин»";
                case BuildingType.Castle: return "«Замкове будівництво» (Епоха Середньовіччя)";
                case BuildingType.ClayPit:
                case BuildingType.Brickworks: return "«Цегельне виробництво»";
                case BuildingType.SandQuarry:
                case BuildingType.Glassworks: return "«Скловаріння»";
                case BuildingType.SteelMill: return "«Сталеваріння»";
                case BuildingType.ConcretePlant: return "«Виробництво бетону»";
                case BuildingType.MaterialYard: return "«Кам'яна кладка» або «Цегельне виробництво»";
                case BuildingType.Shipyard: return "«Кораблебудівництво»";
                case BuildingType.Greenhouse: return "«Теплиці»";
                case BuildingType.CopperMine: return "«Видобуток міді»";
                case BuildingType.IronMine: return "«Видобуток заліза»";
                case BuildingType.GoldSilverMine: return "«Видобуток золота і срібла»";
                case BuildingType.Mint: return "«Валюта»";
                case BuildingType.Hospital: return "«Цілительство»";
                case BuildingType.Library: return "«Писемність» і «Математика» або «Філософія»";
                case BuildingType.Spaceport: return "«Ракетобудівництво» (Космічна епоха)";
                case BuildingType.AtmosphereGenerator: return "«Атмосферна інженерія»";
                case BuildingType.OxygenGenerator: return "«Генератор кисню»";
                case BuildingType.WaterGenerator: return "«Генератор води»";
                case BuildingType.SolarStation: return "«Електрика» або «Ракетобудівництво»";
                case BuildingType.ExoticMine: return "«Ракетобудівництво»";
                case BuildingType.OilRig: return "«Індустріалізація»";
                case BuildingType.Refinery: return "«Хімія» та «Індустріалізація»";
                case BuildingType.BatteryFactory: return "«Акумулятори»";
                case BuildingType.LandingPad: return "«Вертольоти»";
                case BuildingType.CarPad: return "«Літаючі машини»";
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
                case BuildingType.Coop: return 2.4f;
                case BuildingType.Castle: return 5.8f;
                case BuildingType.ClayPit: return 3.0f;
                case BuildingType.Brickworks: return 3.2f;
                case BuildingType.SandQuarry: return 3.0f;
                case BuildingType.Glassworks: return 3.2f;
                case BuildingType.SteelMill: return 3.5f;
                case BuildingType.ConcretePlant: return 3.6f;
                case BuildingType.Spaceport: return 5.2f;
                case BuildingType.AtmosphereGenerator: return 3.2f;
                case BuildingType.OxygenGenerator: return 3.0f;
                case BuildingType.WaterGenerator: return 3.0f;
                case BuildingType.SolarStation: return 3.0f;
                case BuildingType.ExoticMine: return 3.4f;
                case BuildingType.OilRig: return 3.2f;
                case BuildingType.Refinery: return 3.8f;
                case BuildingType.BatteryFactory: return 3.5f;
                case BuildingType.LandingPad: return 3.6f;
                case BuildingType.CarPad: return 3.6f;
                case BuildingType.WoodYard: return 2.8f;
                case BuildingType.MaterialYard: return 3.6f;
                case BuildingType.Shipyard: return 3.8f;
                case BuildingType.Greenhouse: return 3.6f;
                case BuildingType.CopperMine: return 3.2f;
                case BuildingType.IronMine: return 3.3f;
                case BuildingType.GoldSilverMine: return 3.4f;
                case BuildingType.Mint: return 3.2f;
            }
            return 2.8f;
        }

        /// <summary>Stage 46 + 48 + 69 + 77: full era construction materials required for houses AND infrastructure upgrades.</summary>
        public static string EraMaterialSummary46(BuildingType t, int level)
        {
            if (t == BuildingType.Castle) return "камінь 24, залізо 8, золото 3";
            if (t == BuildingType.Greenhouse) return "скло 10, залізо 4";
            if (t == BuildingType.Shipyard) return "залізо 6, цвяхи 8, мідь 2";
            if (t == BuildingType.LandingPad || t == BuildingType.CarPad) return "бетон 12, сталь 8, акум. 2";
            if (t == BuildingType.Spaceport) return "бетон 24, сталь 20, скло 12, мідь 8, акум. 6";
            if (t == BuildingType.Workshop)
            {
                if (level == 2) return "камінь 10, цвяхи 4";
                if (level == 3) return "цегла 12, залізо 6, мідь 3";
                if (level >= 4) return "бетон 14, сталь 12, скло 8, акум. 2";
                return "";
            }
            if (t == BuildingType.Hospital)
            {
                if (level == 2) return "камінь 10, глина 4";
                if (level == 3) return "цегла 14, скло 8, цвяхи 6";
                if (level >= 4) return "бетон 16, сталь 12, скло 14, акум. 4";
                return "";
            }
            if (t == BuildingType.School)
            {
                if (level == 2) return "цегла 12, скло 6, мідь 2";
                if (level >= 3) return "бетон 14, сталь 10, скло 14, золото 2";
                return "";
            }
            if (t == BuildingType.Library && level >= 2)
                return "бетон 12, сталь 8, скло 12, акум. 2";

            if (t != BuildingType.Hut || level <= 1) return "";
            if (level == 2) return "камінь 4, глина 2";
            if (level == 3) return "камінь 12, глина 4, цвяхи 3";
            if (level == 4) return "камінь 18, цвяхи 5, мідь 2";
            if (level <= 6) return "цегла " + (10 + (level - 5) * 2) + ", камінь 6, глина 4, цвяхи " + (5 + (level - 4));
            if (level <= 10) return "цегла " + (12 + (level - 7) * 2) + ", скло " + (4 + (level - 7) * 2) + ", цвяхи 8, мідь 3" + (level >= 9 ? ", срібло 1" : "");
            if (level <= 15) return "цегла " + (16 + (level - 11) * 2) + ", скло " + (8 + (level - 11) * 2) + ", цвяхи 10, залізо 5, мідь 4" + (level >= 14 ? ", золото 2" : "");
            if (level <= 18) return "бетон " + (12 + (level - 16) * 4) + ", сталь " + (10 + (level - 16) * 3) + ", скло 14, залізо 6, мідь 5, акум. 2";
            return "бетон " + (20 + (level - 19) * 5) + ", сталь " + (16 + (level - 19) * 4) + ", скло " + (18 + (level - 19) * 4) + ", мідь 6, срібло 3, золото 4, акум. " + (4 + (level - 19));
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
        public float CustomYawDeg81;    // Stage 81: player-rotated yaw offset when moved by GodPower.MoveBuilding
        public Vector3 DoorPosition;    // unit direction in front of the door
        public float WoodDelivered;
        public float WorkDone;
        public float CostFactor = 1f;   // wood cost multiplier fixed when the project starts (wheel: 0.8)
        public bool OrderedByGod;
        public int NodeId = -1;         // resource created by a finished farm or well
        public List<int> Residents = new List<int>();
        /// <summary>Stage 23: head of the family this home belongs to (built for it or given to it); -1 = nobody yet.</summary>
        public int OwnerFamilyId = -1;
        /// <summary>Stage 89: cosmic upgrade tier (0..3) using planetary resources (Titanium, Helium-3, Cryo-Crystals, Iridium).</summary>
        public int CosmicLevel89;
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
        /// <summary>Stage 92: Living workplace state — God pause toggle, live active worker count, production progress &amp; status text.</summary>
        public bool WorkPaused92;
        [NonSerialized] public int ActiveWorkers92;
        [NonSerialized] public int AssignedWorkersCount92;
        [NonSerialized] public float WorkProgress92;
        [NonSerialized] public float LastWorkedTime92;
        [NonSerialized] public string WorkStatus92;
        public bool IsActivelyWorked92 => !WorkPaused92 && (ActiveWorkers92 > 0 || Producing || (LastWorkedTime92 > 0f && Time.time - LastWorkedTime92 < 10f));

        public bool UnderConstruction => TargetLevel > Level;
        public bool Usable => Level >= 1;
        public string Name => Burned ? "Згарище (" + BuildingCatalog.Name(Type, 1).ToLower() + ")" : BuildingCatalog.Name(Type, Mathf.Max(1, UnderConstruction ? TargetLevel : Level));
        public float WoodRequired => Mathf.Max(1f, BuildingCatalog.WoodCost(Type, TargetLevel) * (CostFactor > 0f ? CostFactor : 1f));
        public float WoodNeeded => UnderConstruction ? Mathf.Max(0f, WoodRequired - WoodDelivered) : 0f;
        public float WorkRequired => BuildingCatalog.WorkMinutes(Type, TargetLevel);
        public int Beds => Usable ? BuildingCatalog.Beds(Type, Level) + (Type == BuildingType.Hut || Type == BuildingType.Castle ? CosmicLevel89 * 2 : 0) : 0;

        /// <summary>Stage 89: production/efficiency multiplier from CosmicLevel89 (1.0 / 1.35 / 1.75 / 2.25).</summary>
        public float CosmicEfficiency89 => CosmicLevel89 >= 3 ? 2.25f : CosmicLevel89 == 2 ? 1.75f : CosmicLevel89 == 1 ? 1.35f : 1f;

        /// <summary>Stage 89: resource costs for upgrading CosmicLevel89 to targetLevel (1..3).</summary>
        public static void CosmicUpgradeCost89(int targetLevel, out float titanium, out float cryo, out float helium3, out float iridium)
        {
            if (targetLevel <= 1) { titanium = 8f; cryo = 4f; helium3 = 0f; iridium = 0f; }
            else if (targetLevel == 2) { titanium = 14f; cryo = 8f; helium3 = 6f; iridium = 0f; }
            else { titanium = 20f; cryo = 12f; helium3 = 10f; iridium = 6f; }
        }

        public static bool CanAffordCosmic89(VillageLife.Economy.Stockpile st, int targetLevel)
        {
            if (st == null || targetLevel < 1 || targetLevel > 3) return false;
            CosmicUpgradeCost89(targetLevel, out float ti, out float cr, out float he, out float ir);
            return st.Titanium >= ti && st.CryoCrystals >= cr && st.Helium3 >= he && st.Iridium >= ir;
        }

        public static bool TrySpendCosmic89(VillageLife.Economy.Stockpile st, int targetLevel)
        {
            if (!CanAffordCosmic89(st, targetLevel)) return false;
            CosmicUpgradeCost89(targetLevel, out float ti, out float cr, out float he, out float ir);
            st.Titanium -= ti;
            st.CryoCrystals -= cr;
            st.Helium3 -= he;
            st.Iridium -= ir;
            return true;
        }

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
