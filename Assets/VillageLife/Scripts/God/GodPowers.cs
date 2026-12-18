using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.God
{
    public enum GodPower
    {
        None, CreateMan, CreateWoman, FoodGift, WoodGift, Harvest, Rain, Heal, Fertility, Grow, Inspire, Forest, Lightning, BuildHut, BuildStore, Festival, Enlighten, BuildFarm, BuildWell,
        RaiseLand, LowerLand, CreateLake, Mountain, Warm, Cool, Fertile, Meteor,
        // Stage 7: the god's wrath (tab "Гнів")
        StrikePerson, MeteorStrike, Fire, Plague, Drought, Earthquake, SendWolves, SendBear, Curse, Trial,
        BuildPen, BuildTower, BuildWorkshop, BuildGranary,
        // Stage 12
        Resurrect,
        // Stage 13
        BuildShrine, BuildSmithy, BuildTavern, BuildBarn,
        // Stage 17 (appended: saves and prayers store powers as ints)
        Flatten,
        // Stage 18
        BuildMill, BuildBakery, BuildDairy, BuildSmokehouse, BuildApiary, BuildPantry,
        // Stage 21
        River, BuildWatermill, BuildWinery,
        // Fix pack 6 (appended at the end: saves and prayers store powers as ints)
        Matchmaker, Divorce, BlessMarriage, Demolish,
        // Fix pack 6B (appended at the end)
        BuildSchool,
        // Stage 27
        BuildGarden,
        // Stage 28: the brush that widens level ground
        Plateau,
        // Stage 30 (appended): a gift of stone, and the one «Дари» button that offers food, wood or stone
        StoneGift, Gift30,
        // Stage 34 (appended): the god clears the wild beasts round a point
        Cull34,
        // Stage 41 (appended): chicken coop and royal castle
        BuildCoop, BuildCastle,
        // Stage 46 (appended): era construction material production buildings
        BuildClayPit, BuildBrickworks, BuildSandQuarry, BuildGlassworks, BuildSteelMill, BuildConcretePlant,
        // Stage 48 (appended): era material gifts + storage yards + shipyard
        BrickGift, GlassGift, SteelGift, ConcreteGift, BuildWoodYard, BuildMaterialYard, BuildShipyard,
        // Stage 68 (appended): Winter Greenhouse building & Hurricane wrath disaster
        BuildGreenhouse, Hurricane,
        // Stage 69 (appended): metal mines & coin mint
        BuildCopperMine, BuildIronMine, BuildGoldSilverMine, BuildMint,
        // Stage 70 (appended): Hospital (4 tiers + Doctor) & Library (2 tiers)
        BuildHospital, BuildLibrary,
        // Stage 71 (appended): Shrink Land (cut islands), Toxic Atmosphere, Acid Rain & Melt Planet
        ShrinkLand, ToxicAtmosphere, AcidRain, MeltPlanet,
        // Stage 79 (report 225729): God Nuclear Strike power (unlocked when any settlement researches NuclearWeapons)
        NuclearStrike,
        // Stage 80: Build Bridge over water, Guardian Angel (Aid), Tempter Demon (Wrath)
        BuildBridge, GuardianAngel, TempterDemon,
        // Stage 81: (SeaMonster reserved/removed) + Move Building + Clear Nature Brush
        SeaMonster, MoveBuilding, ClearNature
    }

    /// <summary>Powers aimed at one selected villager (villager panel).</summary>
    public enum VillagerPower { Heal, Inspire, Matchmake, Grow }

    public static class GodPowerInfo
    {
        /// <summary>Every power shown in the god panel (all tabs, in tab order).</summary>
        public static readonly GodPower[] Bar =
        {
            GodPower.CreateMan, GodPower.CreateWoman, GodPower.Fertility, GodPower.Grow, GodPower.Heal, GodPower.Festival,
            GodPower.FoodGift, GodPower.WoodGift, GodPower.Harvest, GodPower.Rain, GodPower.Inspire, GodPower.Enlighten,
            GodPower.BuildHut, GodPower.BuildStore, GodPower.BuildFarm, GodPower.BuildWell, GodPower.Forest,
            GodPower.RaiseLand, GodPower.LowerLand, GodPower.CreateLake, GodPower.Mountain, GodPower.Meteor, GodPower.Lightning,
            GodPower.Warm, GodPower.Cool, GodPower.Fertile,
            GodPower.StrikePerson, GodPower.MeteorStrike, GodPower.Fire, GodPower.Plague, GodPower.Drought,
            GodPower.Earthquake, GodPower.SendWolves, GodPower.SendBear, GodPower.Cull34, GodPower.Curse, GodPower.Trial,
            GodPower.BuildPen, GodPower.BuildTower, GodPower.BuildWorkshop, GodPower.BuildGranary, GodPower.Resurrect,
            GodPower.BuildShrine, GodPower.BuildSmithy, GodPower.BuildTavern, GodPower.BuildBarn, GodPower.Flatten,
            GodPower.BuildMill, GodPower.BuildBakery, GodPower.BuildDairy, GodPower.BuildSmokehouse, GodPower.BuildApiary, GodPower.BuildPantry,
            GodPower.River, GodPower.BuildWatermill, GodPower.BuildWinery,
            GodPower.Matchmaker, GodPower.BlessMarriage, GodPower.Divorce, GodPower.Demolish, GodPower.BuildSchool,   // Fix pack 6 (Fix pack 6B: BuildSchool)
            GodPower.BuildGarden,   // Stage 27
            GodPower.Plateau,       // Stage 28
            GodPower.StoneGift, GodPower.Gift30,   // Stage 30
            GodPower.BuildCoop, GodPower.BuildCastle,   // Stage 41
            GodPower.BuildClayPit, GodPower.BuildBrickworks, GodPower.BuildSandQuarry, GodPower.BuildGlassworks, GodPower.BuildSteelMill, GodPower.BuildConcretePlant,   // Stage 46
            GodPower.BrickGift, GodPower.GlassGift, GodPower.SteelGift, GodPower.ConcreteGift, GodPower.BuildWoodYard, GodPower.BuildMaterialYard, GodPower.BuildShipyard,   // Stage 48
            GodPower.BuildGreenhouse, GodPower.Hurricane,   // Stage 68
            GodPower.BuildCopperMine, GodPower.BuildIronMine, GodPower.BuildGoldSilverMine, GodPower.BuildMint,   // Stage 69 + 90
            GodPower.BuildHospital, GodPower.BuildLibrary,   // Stage 70
            GodPower.ShrinkLand, GodPower.ToxicAtmosphere, GodPower.AcidRain, GodPower.NuclearStrike,   // Stage 71 + 79
            GodPower.BuildBridge, GodPower.GuardianAngel, GodPower.TempterDemon, GodPower.MoveBuilding, GodPower.ClearNature   // Stage 80 + 81
        };

        /// <summary>Stage 67: 6 clean tabs («Будівництво» + «Господарство» merged into one tab; «Чоловік» + «Жінка» merged into one button with gender picker).</summary>
        public static readonly string[] TabNames = { "Життя", "Допомога", "Будівництво", "Планета", "Гнів", "Споруди" };

        public static readonly GodPower[][] Tabs =
        {
            // Stage 67: unified CreateMan button opens gender sub-bar (Чоловік / Жінка)
            new[] { GodPower.CreateMan, GodPower.Fertility, GodPower.Matchmaker, GodPower.BlessMarriage, GodPower.Divorce, GodPower.Grow, GodPower.Heal, GodPower.Festival, GodPower.Resurrect },
            new[] { GodPower.Gift30, GodPower.Harvest, GodPower.Rain, GodPower.Forest, GodPower.Inspire, GodPower.Enlighten, GodPower.GuardianAngel },   // Stage 30 + 70 + 80
            // Stage 67: merged «Будівництво» + «Господарство» in one clean tab
            new[]
            {
                GodPower.BuildHut, GodPower.BuildStore, GodPower.BuildWoodYard, GodPower.BuildMaterialYard, GodPower.BuildFarm, GodPower.BuildWell,
                GodPower.BuildPen, GodPower.BuildTower, GodPower.BuildWorkshop, GodPower.BuildGranary, GodPower.BuildBridge, GodPower.MoveBuilding,
                GodPower.BuildMill, GodPower.BuildWatermill, GodPower.BuildBakery, GodPower.BuildDairy, GodPower.BuildSmokehouse, GodPower.BuildPantry,
                GodPower.BuildApiary, GodPower.BuildWinery, GodPower.BuildGarden, GodPower.BuildGreenhouse, GodPower.Demolish
            },
            new[]
            {
                GodPower.RaiseLand, GodPower.LowerLand, GodPower.Flatten, GodPower.Plateau, GodPower.ClearNature, GodPower.ShrinkLand, GodPower.CreateLake, GodPower.River, GodPower.Mountain, GodPower.Meteor,
                GodPower.Warm, GodPower.Cool, GodPower.Fertile
            },
            new[]
            {
                // Stage 48 + 68 + 71 + 79: Lightning, Meteor, Hurricane, Fire, Acid Rain, Toxic Atmosphere, Nuclear Strike, Plague...
                GodPower.Lightning, GodPower.MeteorStrike, GodPower.Hurricane, GodPower.Fire, GodPower.AcidRain, GodPower.ToxicAtmosphere, GodPower.NuclearStrike, GodPower.Plague, GodPower.Drought,
                GodPower.Earthquake, GodPower.SendWolves, GodPower.Cull34, GodPower.Curse, GodPower.TempterDemon, GodPower.Trial
            },
            // Stage 13 + 41 + 46 + 48 + 69 + 70: village buildings, civic buildings, metal mines, industrial plants & shipyard
            new[] { GodPower.BuildShrine, GodPower.BuildSmithy, GodPower.BuildTavern, GodPower.BuildBarn, GodPower.BuildCoop, GodPower.BuildSchool, GodPower.BuildHospital, GodPower.BuildLibrary, GodPower.BuildCastle, GodPower.BuildShipyard,
                    GodPower.BuildCopperMine, GodPower.BuildIronMine, GodPower.BuildGoldSilverMine, GodPower.BuildMint,
                    GodPower.BuildClayPit, GodPower.BuildBrickworks, GodPower.BuildSandQuarry, GodPower.BuildGlassworks, GodPower.BuildSteelMill, GodPower.BuildConcretePlant }
        };

        /// <summary>Powers of the "Гнів" tab: they harm people and give fear faith (harm x 0.5).</summary>
        public static bool IsWrath(GodPower p) => (p >= GodPower.StrikePerson && p <= GodPower.Curse) || p == GodPower.Hurricane || p == GodPower.ToxicAtmosphere || p == GodPower.AcidRain || p == GodPower.MeltPlanet || p == GodPower.NuclearStrike || p == GodPower.TempterDemon;

        /// <summary>Index into Tabs of the tab holding the power, or -1.</summary>
        public static int TabOf(GodPower p)
        {
            if (p == GodPower.CreateWoman) return 0;   // Stage 67: lives inside the merged CreatePerson sub-bar on tab 0
            if (p == GodPower.FoodGift || p == GodPower.WoodGift || p == GodPower.StoneGift ||
                p == GodPower.BrickGift || p == GodPower.GlassGift || p == GodPower.SteelGift || p == GodPower.ConcreteGift) return 1;
            for (int t = 0; t < Tabs.Length; t++)
                for (int i = 0; i < Tabs[t].Length; i++)
                    if (Tabs[t][i] == p) return t;
            return -1;
        }

        /// <summary>Powers that change the height of the ground (forbidden under settlements).</summary>
        public static bool IsHeightPower(GodPower p) =>
            p == GodPower.RaiseLand || p == GodPower.LowerLand || p == GodPower.CreateLake || p == GodPower.Mountain || p == GodPower.Flatten || p == GodPower.River;   // Stage 19: meteors leave no crater

        /// <summary>Powers that change the planet surface (height, temperature or moisture).</summary>
        public static bool IsTerrainPower(GodPower p) =>
            IsHeightPower(p) || p == GodPower.Warm || p == GodPower.Cool || p == GodPower.Fertile;

        /// <summary>TerrainEdit.Kind* of a terrain power (height for non-terrain powers).</summary>
        public static int TerrainKind(GodPower p) =>
            p == GodPower.Warm || p == GodPower.Cool ? TerrainEdit.KindTemperature : p == GodPower.Fertile ? TerrainEdit.KindMoisture :
            p == GodPower.CreateLake || p == GodPower.Flatten ? TerrainEdit.KindFlatten : TerrainEdit.KindHeight;

        /// <summary>Edit amount at the centre: units of height, °C or moisture.</summary>
        public static float TerrainAmount(GodPower p)
        {
            switch (p)
            {
                case GodPower.RaiseLand: return 5f;
                case GodPower.LowerLand: return -5f;
                case GodPower.CreateLake: return -2.4f;   // Stage 17: target height of the lake bed (flatten edit)
                case GodPower.Mountain: return 16f;
                case GodPower.Meteor: return -6f;
                case GodPower.Warm: return 6f;
                case GodPower.Cool: return -6f;
                case GodPower.Fertile: return 0.25f;
                default: return 0f;
            }
        }

        public static string Name(GodPower p) => Loc.Tr(RawName68(p));

        static string RawName68(GodPower p)
        {
            switch (p)
            {
                case GodPower.CreateMan: return "Чоловік";
                case GodPower.CreateWoman: return "Жінка";
                case GodPower.FoodGift: return "Дар їжі";
                case GodPower.WoodGift: return "Дар деревини";
                case GodPower.StoneGift: return "Дар каменю";
                case GodPower.Gift30: return "Дари";
                case GodPower.Harvest: return "Врожай";
                case GodPower.Rain: return "Дощ";
                case GodPower.Heal: return "Зцілення";
                case GodPower.Resurrect: return "Воскресіння";
                case GodPower.Fertility: return "Родючість";
                case GodPower.Grow: return "Ріст дітей";
                case GodPower.Inspire: return "Натхнення";
                case GodPower.Forest: return "Посадити гай";
                case GodPower.Lightning: return "Блискавка";
                case GodPower.BuildHut: return "Хатина";
                case GodPower.BuildStore: return "Склад";
                case GodPower.Festival: return "Свято";
                case GodPower.Enlighten: return "Осяяння";
                case GodPower.BuildFarm: return "Поле";
                case GodPower.BuildWell: return "Колодязь";
                case GodPower.BuildPen: return "Загін";
                case GodPower.BuildTower: return "Вежа";
                case GodPower.BuildWorkshop: return "Майстерня";
                case GodPower.BuildGranary: return "Комора";
                case GodPower.BuildShrine: return "Церква";   // Stage 31
                case GodPower.BuildSmithy: return "Кузня";
                case GodPower.BuildTavern: return "Корчма";
                case GodPower.BuildBarn: return "Хлів";
                case GodPower.RaiseLand: return "Підняти землю";
                case GodPower.LowerLand: return "Опустити землю";
                case GodPower.CreateLake: return "Створити озеро";
                case GodPower.Mountain: return "Звести гору";
                case GodPower.Warm: return "Потепління";
                case GodPower.Cool: return "Похолодання";
                case GodPower.Fertile: return "Зволожити землю";
                case GodPower.Meteor: return "Метеорит";
                case GodPower.Flatten: return "Вирівняти землю";
                case GodPower.Plateau: return "Розширити плато";   // Stage 28
                case GodPower.BuildMill: return "Вітряк";
                case GodPower.BuildBakery: return "Пекарня";
                case GodPower.BuildDairy: return "Сироварня";
                case GodPower.BuildSmokehouse: return "Коптильня";
                case GodPower.BuildApiary: return "Пасіка";
                case GodPower.BuildPantry: return "Сушарня";
                case GodPower.River: return "Прокласти річку";
                case GodPower.BuildWatermill: return "Водяний млин";
                case GodPower.BuildWinery: return "Виноробня";
                case GodPower.StrikePerson: return "Блискавка";   // Fix pack 4: was «Блискавка в людину» (the description still says it strikes a person)
                case GodPower.MeteorStrike: return "Метеоритний удар";
                case GodPower.Fire: return "Пожежа";
                case GodPower.Plague: return "Мор";
                case GodPower.Drought: return "Посуха";
                case GodPower.Earthquake: return "Землетрус";
                case GodPower.SendWolves: return "Хижаки";
                case GodPower.SendBear: return "Наслати ведмедя";
                case GodPower.Cull34: return "Знищити диких звірів";
                case GodPower.Curse: return "Прокляття";
                case GodPower.Trial: return "Випробування";
                // Fix pack 6
                case GodPower.Matchmaker: return "Звести пару";
                case GodPower.BlessMarriage: return "Благословити шлюб";
                case GodPower.Divorce: return "Розлучити";
                case GodPower.Demolish: return "Знести будівлю";
                case GodPower.BuildSchool: return "Школа";   // Fix pack 6B
                case GodPower.BuildGarden: return "Сад";   // Stage 27
                case GodPower.BuildCoop: return "Курник";   // Stage 41
                case GodPower.BuildCastle: return "Замок";  // Stage 41
                case GodPower.BuildClayPit: return "Глиняний кар'єр";
                case GodPower.BuildBrickworks: return "Цегельня";
                case GodPower.BuildSandQuarry: return "Піщаний кар'єр";
                case GodPower.BuildGlassworks: return "Склозавод";
                case GodPower.BuildSteelMill: return "Сталеварня";
                case GodPower.BuildConcretePlant: return "Бетонний завод";
                case GodPower.BrickGift: return "Дар цегли";
                case GodPower.GlassGift: return "Дар скла";
                case GodPower.SteelGift: return "Дар сталі";
                case GodPower.ConcreteGift: return "Дар бетону";
                case GodPower.BuildWoodYard: return "Склад дров";
                case GodPower.BuildMaterialYard: return "Склад матеріалів";
                case GodPower.BuildShipyard: return "Верф";
                case GodPower.BuildGreenhouse: return "Теплиця";
                case GodPower.BuildHospital: return "Лікарня";
                case GodPower.BuildLibrary: return "Бібліотека";
                case GodPower.Hurricane: return "Ураган";
                case GodPower.BuildCopperMine: return "Мідна шахта";
                case GodPower.BuildIronMine: return "Залізна шахта";
                case GodPower.BuildGoldSilverMine: return "Золото-срібна шахта";
                case GodPower.BuildMint: return "Монетний двір";
                case GodPower.ShrinkLand: return "Зменшити суходіл";
                case GodPower.ToxicAtmosphere:
                    return GameRoot.Instance != null && GameRoot.Instance.SettlementSystem != null && GameRoot.Instance.SettlementSystem.IsToxicAtmosphereActive71
                        ? "Очистити атмосферу" : "Отруйна атмосфера";
                case GodPower.AcidRain: return "Кислотний дощ";
                case GodPower.NuclearStrike: return "Ядерний удар";
                case GodPower.BuildBridge: return "Міст";
                case GodPower.GuardianAngel: return "Ангел-охоронець";
                case GodPower.TempterDemon: return "Демон-спокусник";
                case GodPower.SeaMonster: return "Кракен";
                case GodPower.MoveBuilding: return "Перемістити";
                case GodPower.ClearNature: return "Очистити землю";
                case GodPower.MeltPlanet:
                    return GameRoot.Instance != null && GameRoot.Instance.SettlementSystem != null && GameRoot.Instance.SettlementSystem.IsPlanetMelted71
                        ? "Відновити планету" : "Розплавити планету";
                default: return "";
            }
        }

        public static string Description(GodPower p)
        {
            switch (p)
            {
                case GodPower.CreateMan: return "Створити дорослого чоловіка в обраному місці. Перша людина засновує поселення; поруч із самотньою жінкою він стане її парою.";
                case GodPower.CreateWoman: return "Створити дорослу жінку. Поруч із самотнім чоловіком вона стане його парою, і вони почнуть сім'ю.";
                case GodPower.FoodGift: return "Наповнити запаси поселення їжею.";
                case GodPower.WoodGift: return "Подарувати поселенню 15 деревини для будівництва.";
                case GodPower.StoneGift: return "Подарувати поселенню 12 каменю для кам'яних будівель, фундаментів і знарядь.";
                case GodPower.Gift30: return "Оберіть, що подарувати поселенню: їжу, деревину чи камінь.";
                case GodPower.Harvest: return "Відновити ягоди й дерева навколо точки та виростити нові кущі.";
                case GodPower.Rain: return "Дощ втамовує спрагу і пришвидшує відновлення природи.";
                case GodPower.Heal: return "Зцілити всіх у колі: здоров'я, сили, ситість.";
                case GodPower.Resurrect: return "Повернути до життя померлого: клацніть біля тіла або біля його могили на кладовищі.";
                case GodPower.Fertility: return "Жінки в колі чекатимуть на дитину: заміжні — від чоловіка, самотні дорослі — з благословення бога (без батька). Вагітні скоро народять. Не діє на дітей, літніх, полонених і матерів із немовлям; самотня жінка має спершу відпочити після пологів.";   // Fix pack 6: no husband needed
                case GodPower.Grow: return "Діти в колі подорослішають на 3 роки.";
                case GodPower.Inspire: return "Мешканці в колі цілу добу працюють майже вдвічі швидше.";
                case GodPower.Forest: return "Виростити гай дерев (деревина для будівництва).";
                case GodPower.Lightning: return "Вдарити блискавкою куди завгодно: у людину, тварину, будинок (загориться), вовче лігво (вовки втечуть), дерево, скелю, воду чи землю. Влучає в найближче до точки.";
                case GodPower.BuildHut: return "Наказати збудувати хатину в цьому місці.";
                case GodPower.BuildStore: return "Наказати збудувати склад у цьому місці.";
                case GodPower.Festival: return "Влаштувати свято: усі збираються біля вогнища, танцюють, стають щасливішими й ближчими.";
                case GodPower.Enlighten: return "Подарувати поселенню 30 знань для нових технологій.";
                case GodPower.BuildFarm: return "Наказати закласти поле: постійне джерело їжі.";
                case GodPower.BuildWell: return "Наказати викопати колодязь: вода прямо в селі.";
                case GodPower.BuildPen: return "Загін для прирученої худоби (потрібне приручення або скотарство).";
                case GodPower.BuildTower: return "Вартова вежа: менше нападів хижаків (потрібна оборона або кам'яна кладка).";
                case GodPower.BuildWorkshop: return "Майстерня: усі працюють швидше (гончарство або ткацтво).";
                case GodPower.BuildGranary: return "Комора: їжа псується повільніше (гончарство).";
                case GodPower.BuildShrine: return "Церква: щодня дарує віру, молитви сильніші, люди приходять помолитися.";
                case GodPower.BuildSmithy: return "Кузня: кращі знаряддя, уся робота +8% (бронза або залізо).";
                case GodPower.BuildTavern: return "Корчма: люди щасливіші й більше спілкуються (кулінарія).";
                case GodPower.BuildBarn: return "Хлів: на пасовищі вміщується більше худоби (приручення або скотарство).";
                case GodPower.RaiseLand: return "Підняти землю в колі (можна багато разів): з мілини виросте острів. Будинки, дерева й люди піднімаються разом із землею.";
                case GodPower.LowerLand: return "Опустити землю в колі: низина може стати затокою. Усе на ній опускається разом із землею; лише не можна затопити будинки.";
                case GodPower.CreateLake: return "Викопати широке озеро з пологими берегами, яке одразу заповнить вода: нове джерело води й риби для найближчого села.";
                case GodPower.Mountain: return "Звести високу гору зі скелями й снігом на вершині. Можна й біля села: усе на схилах лишається на землі.";
                case GodPower.BuildMill: return "Вітряк: мельник меле пшеницю на борошно (крила крутяться, коли є зерно).";
                case GodPower.BuildBakery: return "Пекарня: пекар пече хліб із борошна — найситніша їжа.";
                case GodPower.BuildDairy: return "Сироварня: з молока роблять сир і масло, що довго зберігаються.";
                case GodPower.BuildSmokehouse: return "Коптильня: м'ясо й рибу коптять, і вони не псуються всю зиму.";
                case GodPower.BuildApiary: return "Пасіка: вулики з бджолами, мед і запилення полів поруч (+20% врожаю).";
                case GodPower.BuildPantry: return "Сушарня й варильня: фрукти сушать, ягоди варять у варення на зиму.";
                case GodPower.River: return "Клацніть на пагорбі чи горі: звідти потече річка вниз схилом до моря або озера (або розіллється ставком). Біля річки поля родять більше, люди п'ють і ловлять рибу.";
                case GodPower.BuildWatermill: return "Водяний млин біля річки чи озера: меле пшеницю швидше за вітряк (колесо крутиться, коли є зерно).";
                case GodPower.BuildWinery: return "Виноробня: з винограду роблять вино — дороге на торгах, люди радіють на святах.";
                case GodPower.BuildGarden: return "Сад: огорожена ділянка, де люди висаджують фруктові дерева — яблуні, груші, вишні, сливи й горіхи. Саджанці ростуть кілька днів, потім щороку дають урожай (потрібне садівництво).";   // Stage 27
                case GodPower.BuildSchool: return "Школа: удень діти вчаться грамоти й ремесел — село швидше пізнає нове, а діти виростають умілішими. Учитель-науковець робить уроки кращими (потрібна писемність).";   // Fix pack 6B
                case GodPower.BuildCoop: return "Курник: затишний пташник для свійських курей і качок (потрібне птахівництво).";   // Stage 41
                case GodPower.BuildCastle: return "Замок: велична кам'яна фортеця для правителя поселення та його родини (потрібне замкобудування).";   // Stage 41
                case GodPower.BuildClayPit: return "Глиняний кар'єр: глинокопи добувають глину для цегельні.";
                case GodPower.BuildBrickworks: return "Цегельня: цегельники випалюють глину в міцну цеглу для високого житла.";
                case GodPower.BuildSandQuarry: return "Піщаний кар'єр: видобуток кварцового піску для склозаводу й бетону.";
                case GodPower.BuildGlassworks: return "Склозавод: склодуви варять прозоре скло для сучасних будинків і хмарочосів.";
                case GodPower.BuildSteelMill: return "Сталеварня: сталевари плавлять сталеві балки для індустріального й висотного будівництва.";
                case GodPower.BuildConcretePlant: return "Бетонний завод: бетонярі готують монолітний бетон для модернізму й хмарочосів.";
                case GodPower.BrickGift: return "Подарувати поселенню 14 цегли для будівництва.";
                case GodPower.GlassGift: return "Подарувати поселенню 12 скла для сучасного житла.";
                case GodPower.SteelGift: return "Подарувати поселенню 12 сталі для висоток і хмарочосів.";
                case GodPower.ConcreteGift: return "Подарувати поселенню 14 бетону для монолітного будівництва.";
                case GodPower.BuildWoodYard: return "Склад дров: окремий навіс для деревини й колод, який заповнюється по мірі заготівлі дров.";
                case GodPower.BuildMaterialYard: return "Склад матеріалів: візуальний майданчик для зберігання глини, цегли, піску, скла, сталі та бетону.";
                case GodPower.BuildShipyard: return "Верф: будується на березі моря для спорудження кораблів і заморської колонізації.";
                case GodPower.BuildGreenhouse: return "Теплиця: скляна оранжерея, де люди вирощують свіжі овочі та їжу цілий рік, навіть узимку (потрібна технологія «Теплиці»).";
                case GodPower.BuildHospital: return "Лікарня (4 рівні розвитку): тут працює Лікар, а хворі мешканці приходять лікуватись і одужують у 3–6 разів швидше (потрібна технологія «Цілительство»).";
                case GodPower.BuildLibrary: return "Бібліотека (2 рівні — класична й сучасна): дорослі мешканці читають книги, прокачують свої навички й прискорюють науку (потрібні «Писемність» і «Математика» або «Філософія»).";
                case GodPower.Hurricane: return "Ураган: руйнівний смерч проноситься землею, пошкоджує будинки в зоні свого шляху (їх доводиться наново добудовувати), закручує у вихорі та відкидає людей, тварин і дерева; від падіння з висоти люди отримують травми, а іноді гинуть.";
                case GodPower.BuildCopperMine: return "Мідна шахта: шахтарі видобувають мідну руду для будівництва й ремесел (потрібен «Видобуток міді»).";
                case GodPower.BuildIronMine: return "Залізна шахта: шахтарі видобувають залізну руду для кузні, цвяхів і сталеварні (потрібен «Видобуток заліза»).";
                case GodPower.BuildGoldSilverMine: return "Золото-срібна шахта: видобуток золота та срібла для торгівлі й багатства поселення (потрібен «Видобуток золота і срібла»).";
                case GodPower.ShrinkLand: return "Опускає обрану ділянку суші під воду, дозволяючи відрізати частину землі або поселення від сусідів.";
                case GodPower.ToxicAtmosphere: return "Робить атмосферу планети зеленою та непридатною для дихання — люди задихаються (повторне натискання очищує повітря).";
                case GodPower.AcidRain: return "Зелена токсична злива над поселенням — ті, хто встигне сховатися в будинках, виживуть, а хто лишиться надворі — захворіють і загинуть.";
                case GodPower.NuclearStrike: return "Запустити ядерну ракету по будь-якій точці планети (відкривається, щойно хоча б одне поселення дослідить «Ядерну зброю»).";
                case GodPower.BuildBridge: return "Збудувати міст через річку або вузьку протоку (клацніть по воді між двома берегами).";
                case GodPower.GuardianAngel: return "Відправити Ангела-охоронця до людини: літає поруч, зцілює, захищає від біди та вберігає від злих вчинків.";
                case GodPower.TempterDemon: return "Відправити Демона-спокусника до людини: нашіптує спокуси, підбурює до злочинів, поганих звичок і бунтів.";
                case GodPower.SeaMonster: return "Викликати в океані гігантського Кракена (Левіафана): полює на торгові та бойові кораблі й топить їх щупальцями.";
                case GodPower.MoveBuilding: return "Перенести будь-яку будівлю, кладовище, пасовище, статую чи ринок (5 віри): 1-й клік обирає об'єкт, 2-й ставить на нове місце.";
                case GodPower.ClearNature: return "Пензель очищення: прибирає дерева, кущі, камені, квіти й траву, залишаючи чисту рівну поверхню. Будівлі та людей не чіпає.";
                case GodPower.MeltPlanet: return "Розплавити планету (тільки для бога): перетворює океани на розплавлену лаву, а всю планету — на вулканічний попіл (повторне натискання охолоджує й відновлює планету).";
                case GodPower.Plateau: return "Розширити плато: натисніть на рівну землю (площу села, верхівку пагорба) і ведіть затиснутою ЛКМ — земля під пензлем стає рівною на тій самій висоті з пологим схилом по краях. Так верхівка пагорба перетворюється на велике плато. Радіус, ширину схилу й висоту задає віконце інструмента. Під будинками земля не зрушить. ≈1–4 віри за мазок.";   // Stage 28
                case GodPower.Flatten: return "Вирівняти землю в колі до середньої висоти: рівне місце для будинків і полів. На мілині виросте рівний суходіл.";
                case GodPower.Warm: return "Зробити клімат великої округи теплішим: сніги тануть, тундра стає рівниною.";
                case GodPower.Cool: return "Зробити клімат великої округи холоднішим: пустелі прохолоднішають, з'являються сніги.";
                case GodPower.Fertile: return "Зволожити землю великої округи: рівнини зеленіють, пустелі відступають.";
                case GodPower.Meteor: return "Скинути з неба палаючий метеорит: усе, на що він упаде, зникне — люди, тварини, будинки, дерева, каміння, кладовища. Земля лишається рівною, лише обпаленою.";
                case GodPower.StrikePerson: return "Вдарити блискавкою в людину, найближчу до точки: загине або буде тяжко поранена. Ті, хто поруч, нажахані. Дає віру страху.";
                case GodPower.MeteorStrike: return "Великий метеорит: стирає з лиця землі все в широкому колі — людей, тварин, будинки, дерева, кладовища. Без кратера. Решта села в жаху.";
                case GodPower.Fire: return "Підпалити будівлю або людину (клацніть по людині). Люди збігаються гасити: якщо встигнуть, будинок вціліє, інакше згорить дотла.";
                case GodPower.Plague: return "Наслати мор: більшість мешканців поселення захворіє.";
                case GodPower.Drought: return "Посуха на 3 дні: ні краплі дощу, джерела й риба міліють, людей мучить спрага.";
                case GodPower.Earthquake: return "Струсонути землю: кілька будівель пошкоджено, дехто поранений, усі налякані.";
                case GodPower.SendWolves: return "Наслати хижаків на поселення: оберіть зграю вовків (25 віри) або ведмедів (30 віри).";
                case GodPower.SendBear: return "Наслати на поселення лютого ведмедя.";
                case GodPower.Cull34: return "Знищити всіх диких звірів у колі: вовків, ведмедів, кабанів, лисиць, оленів, зайців. Свійська худоба не постраждає.";
                case GodPower.Curse: return "Прокляти поселення на добу: люди сумні й працюють повільніше.";
                case GodPower.Trial: return "Послати поселенню випробування (зграя, зима, посуха, пошесть, буря, повінь, лісова пожежа). Виживуть — отримають нагороду.";
                // Fix pack 6
                case GodPower.Matchmaker: return "Клацніть біля самотньої дорослої людини, потім біля другої (протилежної статі, не родича): вони закохаються й одружаться, навіть якщо живуть у різних селах. Те саме — у меню людини (ПКМ).";
                case GodPower.BlessMarriage: return "Клацніть біля одруженої людини: любов подружжя міцніє (+30 приязні), таємні романи забуваються, і кілька днів шлюб не слабшає. Те саме — у меню людини (ПКМ).";
                case GodPower.Divorce: return "Клацніть біля одруженої людини: подружжя розлучається. Діти лишаються з матір'ю, згодом кожен може знайти нове кохання. Те саме — у меню людини (ПКМ).";
                case GodPower.Demolish: return "Клацніть по будівлі чи будові, а потім ще раз для підтвердження: вона зникне без сліду, лишиться тільки пил. Мешканці шукатимуть нову домівку, робітники звільняться, завезена на будову деревина повернеться на склад. Те саме — у меню будівлі (ПКМ).";
                default: return "";
            }
        }

        public static float Cost(GodPower p)
        {
            switch (p)
            {
                case GodPower.CreateMan:
                case GodPower.CreateWoman: return 10f;
                case GodPower.FoodGift: return 15f;
                case GodPower.WoodGift: return 12f;
                case GodPower.StoneGift: return 14f;
                case GodPower.Gift30: return 12f;   // the cheapest of the three (the chosen one is paid)
                case GodPower.BrickGift:
                case GodPower.GlassGift:
                case GodPower.SteelGift:
                case GodPower.ConcreteGift: return 16f;
                case GodPower.Harvest: return 20f;
                case GodPower.Rain: return 12f;
                case GodPower.Heal: return 12f;
                case GodPower.Resurrect: return 45f;
                case GodPower.Fertility: return 25f;
                case GodPower.Grow: return 20f;
                case GodPower.Inspire: return 15f;
                case GodPower.Forest: return 15f;
                case GodPower.Lightning: return 20f;
                case GodPower.BuildHut:
                case GodPower.BuildStore:
                case GodPower.BuildFarm:
                case GodPower.BuildPen:
                case GodPower.BuildTower:
                case GodPower.BuildWorkshop:
                case GodPower.BuildGranary:
                case GodPower.BuildShrine:
                case GodPower.BuildSmithy:
                case GodPower.BuildTavern:
                case GodPower.BuildBarn:
                case GodPower.BuildMill:
                case GodPower.BuildBakery:
                case GodPower.BuildDairy:
                case GodPower.BuildSmokehouse:
                case GodPower.BuildApiary:
                case GodPower.BuildPantry:
                case GodPower.BuildWatermill:
                case GodPower.BuildWinery:
                case GodPower.BuildSchool:   // Fix pack 6B
                case GodPower.BuildGarden:   // Stage 27
                case GodPower.BuildCoop:     // Stage 41
                case GodPower.BuildClayPit:
                case GodPower.BuildBrickworks:
                case GodPower.BuildSandQuarry:
                case GodPower.BuildGlassworks:
                case GodPower.BuildSteelMill:
                case GodPower.BuildConcretePlant:
                case GodPower.BuildWoodYard:
                case GodPower.BuildMaterialYard:
                case GodPower.BuildShipyard:
                case GodPower.BuildGreenhouse:
                case GodPower.BuildCopperMine:
                case GodPower.BuildIronMine:
                case GodPower.BuildGoldSilverMine:
                case GodPower.BuildMint:
                case GodPower.BuildHospital:
                case GodPower.BuildLibrary:
                case GodPower.BuildWell: return 5f;
                case GodPower.BuildCastle: return 25f;   // Stage 41
                case GodPower.River: return 40f;
                case GodPower.Festival: return 15f;
                case GodPower.Enlighten: return 25f;
                case GodPower.RaiseLand:
                case GodPower.LowerLand: return 15f;
                case GodPower.CreateLake: return 25f;
                case GodPower.Mountain: return 35f;
                case GodPower.Warm:
                case GodPower.Cool:
                case GodPower.Fertile: return 20f;
                case GodPower.Meteor: return 30f;
                case GodPower.Flatten: return 15f;
                case GodPower.Plateau: return 2f;   // Stage 28: per imprint of the brush (charged by StampPlateau)
                case GodPower.StrikePerson: return 15f;
                case GodPower.MeteorStrike: return 40f;
                case GodPower.Fire: return 15f;
                case GodPower.Plague: return 30f;
                case GodPower.Drought: return 25f;
                case GodPower.Earthquake: return 35f;
                case GodPower.Hurricane: return 32f;
                case GodPower.ShrinkLand: return 10f;
                case GodPower.ToxicAtmosphere: return 45f;
                case GodPower.AcidRain: return 28f;
                case GodPower.NuclearStrike: return 55f;
                case GodPower.BuildBridge: return 15f;
                case GodPower.GuardianAngel: return 25f;
                case GodPower.TempterDemon: return 22f;
                case GodPower.SeaMonster: return 32f;
                case GodPower.MoveBuilding: return 5f;
                case GodPower.ClearNature: return 3f;
                case GodPower.MeltPlanet: return 60f;
                case GodPower.SendWolves: return 25f;
                case GodPower.SendBear: return 20f;
                case GodPower.Cull34: return 18f;
                case GodPower.Curse: return 15f;
                case GodPower.Trial: return 10f;
                case GodPower.Matchmaker: return 12f;     // Fix pack 6
                case GodPower.BlessMarriage: return 10f;
                case GodPower.Divorce: return 12f;
                case GodPower.Demolish: return 3f;
                default: return 0f;
            }
        }

        /// <summary>Stage 54: player-adjustable blast radius for MeteorStrike (14 / 24 / 38 / 56).</summary>
        public static float MeteorStrikeRadius54 = 14f;

        public static float Radius(GodPower p)
        {
            switch (p)
            {
                case GodPower.Harvest: return 30f;
                case GodPower.Cull34: return 16f;
                case GodPower.Heal:
                case GodPower.Fertility:
                case GodPower.Grow:
                case GodPower.Inspire: return 18f;
                case GodPower.Forest: return 11f;
                case GodPower.RaiseLand:
                case GodPower.LowerLand: return 16f;
                case GodPower.CreateLake: return 22f;   // Stage 17: wide enough to be seen and fished
                case GodPower.River: return 4f;
                case GodPower.Mountain: return 20f;
                case GodPower.Flatten: return 15f;
                case GodPower.ClearNature: return 10f;
                case GodPower.Plateau: return PlateauTool.Radius + PlateauTool.Slope;   // Stage 28
                case GodPower.Meteor: return 9f;
                case GodPower.Warm:
                case GodPower.Cool: return 11f;       // Stage 67: crisp localized climate brush (strictly inside radius)
                case GodPower.Fertile: return 12f;    // Stage 67: crisp localized moisture brush
                case GodPower.MeteorStrike: return MeteorStrikeRadius54;
                case GodPower.StrikePerson: return 3f;
                case GodPower.Earthquake: return 30f;
                case GodPower.Hurricane: return 24f;
                case GodPower.ShrinkLand: return 11f;
                case GodPower.AcidRain: return 24f;
                case GodPower.ToxicAtmosphere: return 36f;
                case GodPower.NuclearStrike: return 16f;
                default: return 0f;
            }
        }

        public static Color Tint(GodPower p)
        {
            switch (p)
            {
                case GodPower.CreateMan: return new Color(0.55f, 0.75f, 1f, 0.8f);
                case GodPower.CreateWoman: return new Color(1f, 0.65f, 0.85f, 0.8f);
                case GodPower.Heal: return new Color(0.5f, 1f, 0.6f, 0.8f);
                case GodPower.Resurrect: return new Color(1f, 0.92f, 0.6f, 0.85f);
                case GodPower.Fertility: return new Color(1f, 0.55f, 0.7f, 0.8f);
                case GodPower.Rain: return new Color(0.5f, 0.7f, 1f, 0.7f);
                case GodPower.Lightning:
                case GodPower.Meteor: return new Color(0.8f, 0.85f, 1f, 0.9f);
                case GodPower.RaiseLand:
                case GodPower.Mountain: return new Color(0.85f, 0.7f, 0.45f, 0.8f);
                case GodPower.LowerLand:
                case GodPower.Flatten: return new Color(0.65f, 0.55f, 0.4f, 0.8f);
                case GodPower.CreateLake:
                case GodPower.River: return new Color(0.35f, 0.65f, 1f, 0.8f);
                case GodPower.Warm: return new Color(1f, 0.6f, 0.3f, 0.8f);
                case GodPower.Cool: return new Color(0.6f, 0.85f, 1f, 0.8f);
                case GodPower.Fertile: return new Color(0.45f, 0.9f, 0.45f, 0.8f);
                case GodPower.StrikePerson:
                case GodPower.MeteorStrike:
                case GodPower.Fire:
                case GodPower.Hurricane:
                case GodPower.Earthquake: return new Color(1f, 0.35f, 0.2f, 0.85f);
                case GodPower.Plague:
                case GodPower.Curse: return new Color(0.6f, 0.25f, 0.7f, 0.85f);
                case GodPower.Drought: return new Color(0.95f, 0.75f, 0.35f, 0.85f);
                case GodPower.SendWolves:
                case GodPower.SendBear:
                case GodPower.Trial: return new Color(0.85f, 0.3f, 0.3f, 0.85f);
                case GodPower.Matchmaker:
                case GodPower.BlessMarriage: return new Color(1f, 0.55f, 0.7f, 0.8f);   // Fix pack 6
                case GodPower.Divorce: return new Color(0.6f, 0.5f, 0.75f, 0.8f);
                case GodPower.Demolish: return new Color(0.75f, 0.62f, 0.45f, 0.85f);
                default: return new Color(1f, 0.85f, 0.45f, 0.8f);
            }
        }
    }

    /// <summary>
    /// The god's will. Faith is the god's power resource: it regenerates over time and grows with the number of
    /// believers. Each power has a cost; creating people is cheap so the player can always start life.
    /// </summary>
    public sealed partial class GodPowers : MonoBehaviour
    {
        SettlementManager _settlements;
        Planet _planet;
        SimulationClock _clock;

        public float Faith { get; private set; } = 80f;
        /// <summary>Faith gained from fear (wrath powers, harm x 0.5) this session.</summary>
        public float FearFaith { get; private set; }
        float _hourMinutes;
        /// <summary>
        /// Stage 30 (task part 7): the faith capacity grows with the civilization and never shrinks (it was min(400, 100 +
        /// 6 x population): fixed at 400 and falling with every death). See FaithCapFor30; kept in the save.
        /// </summary>
        public float MaxFaith { get { if (_faithCap < 100f) RefreshFaithCap30(false); return _faithCap; } }
        public float FaithCapacity => MaxFaith;
        public const float FaithCapCeiling = 2000f;
        float _faithCap;

        /// <summary>Stage 30: 100 + people (6 each up to 50, then 3 up to 150, then 1 up to 350) + 12 per technology known
        /// anywhere + 25 per working shrine (up to 10); at most FaithCapCeiling.</summary>
        public float FaithCapFor30()
        {
            float cap = 100f;
            int pop = _settlements != null ? _settlements.TotalPopulation : 0;
            cap += Mathf.Min(pop, 50) * 6f + Mathf.Clamp(pop - 50, 0, 100) * 3f + Mathf.Clamp(pop - 150, 0, 200);
            int shrines = 0;
            var techs = new HashSet<int>();
            if (_settlements != null)
                foreach (var s in _settlements.Settlements)
                {
                    if (s == null || s.Erased) continue;
                    if (s.Techs != null) foreach (int t in s.Techs) techs.Add(t);
                    foreach (var b in s.Buildings) if (b != null && b.Type == BuildingType.Shrine && b.Usable && !b.Burned) shrines++;
                }
            cap += techs.Count * 12f + Mathf.Min(shrines, 10) * 25f;
            return Mathf.Min(FaithCapCeiling, cap);
        }

        void RefreshFaithCap30(bool announce)
        {
            float old = _faithCap;
            _faithCap = Mathf.Max(100f, Mathf.Max(old, FaithCapFor30()));
            if (announce && old >= 100f && Mathf.FloorToInt(_faithCap / 100f) > Mathf.FloorToInt(old / 100f))
                Notifications.Post("Цивілізація зростає: віра тепер може накопичуватися до " + _faithCap.ToString("0"));
        }

        /// <summary>Stage 30: used by the save system (0 = an older save: recomputed).</summary>
        public void SetFaithCap(float cap) { _faithCap = Mathf.Clamp(cap, 0f, FaithCapCeiling); RefreshFaithCap30(false); }
        public void ResetFaithCap() { _faithCap = 0f; RefreshFaithCap30(false); }

        /// <summary>Raised after every Apply attempt: power, surface direction, took effect (faith spent).
        /// Prayers listen to it (answering a prayer = using the matching power in that settlement).</summary>
        public event Action<GodPower, Vector3, bool> PowerApplied;
        /// <summary>Raised after a successful ApplyToVillager.</summary>
        public event Action<VillagerPower, VillagerData> VillagerPowerApplied;

        public void Init(SettlementManager settlements, Planet planet, SimulationClock clock)
        {
            _settlements = settlements;
            _planet = planet;
            _clock = clock;
            _clock.Tick += OnTick;
            _settlements.FaithGained += f => Faith = Mathf.Min(Mathf.Max(MaxFaith, Faith), Faith + f);   // Stage 30: never cuts faith
            if (planet.GetComponent<LakeWater>() == null) planet.gameObject.AddComponent<LakeWater>().Init(planet);   // Stage 21: lakes in the hills, rivers
        }

        void OnDestroy()
        {
            if (_clock != null) _clock.Tick -= OnTick;
        }

        void OnTick(float minutes)
        {
            float perHour = 1.5f + _settlements.TotalPopulation * 0.28f;
            Faith = Mathf.Min(Mathf.Max(MaxFaith, Faith), Faith + perHour * minutes / 60f);   // Stage 30: never cuts faith
            _hourMinutes += minutes;
            if (_hourMinutes >= 60f)
            {
                _hourMinutes -= 60f;
                RefreshFaithCap30(true);   // Stage 30
                _settlements.WrathHourly();
            }
        }

        /// <summary>Used by the save system.</summary>
        public void SetFaith(float value) => Faith = Mathf.Clamp(value, 0f, FaithCapCeiling);   // Stage 30: was 400

        /// <summary>Reward faith (prayers answered, goals reached); never above MaxFaith.</summary>
        public void AddFaith(float amount)
        {
            if (amount <= 0f) return;
            Faith = Mathf.Min(Mathf.Max(MaxFaith, Faith), Faith + amount);
        }

        public bool TrySpend(float cost)
        {
            if (Faith < cost) return false;
            Faith -= cost;
            return true;
        }

        public bool CanAfford(GodPower p) => Faith >= GodPowerInfo.Cost(p);

        public static float VillagerCost(VillagerPower p) =>
            p == VillagerPower.Matchmake ? 10f : p == VillagerPower.Grow ? 6f : 5f;

        public static string VillagerPowerName(VillagerPower p)
        {
            switch (p)
            {
                case VillagerPower.Heal: return "Зцілити";
                case VillagerPower.Inspire: return "Натхнути";
                case VillagerPower.Matchmake: return "Знайти пару";
                default: return "Подорослішати";
            }
        }

        /// <summary>Divine help for one villager. Returns true if it took effect (faith is spent).</summary>
        public bool ApplyToVillager(VillagerPower p, VillagerData v, out string message)
        {
            message = null;
            if (VillageLife.Rocketry.MultiPlanetManager90.Instance != null && VillageLife.Rocketry.MultiPlanetManager90.Instance.AreGodPowersLocked90(out var lockMsg))
            {
                message = lockMsg;
                return false;
            }
            float cost = VillagerCost(p);
            if (Faith < cost) { message = "Недостатньо віри (потрібно " + cost.ToString("0") + ")"; return false; }
            bool ok = false;
            switch (p)
            {
                case VillagerPower.Heal:
                    ok = _settlements.HealOne(v);
                    message = ok ? v.FirstName + ": здоров'я відновлено" : null;
                    break;
                case VillagerPower.Inspire:
                    v.InspiredUntil = _clock.State.TotalMinutes + SimulationTime.MinutesPerDay;
                    v.Happiness = Mathf.Min(100f, v.Happiness + 15f);
                    ok = true;
                    message = v.FirstName + " сповнен" + (v.Gender == Gender.Female ? "а" : "ий") + " натхнення на цілу добу";
                    break;
                case VillagerPower.Matchmake:
                    ok = _settlements.Matchmake(v, out message);
                    break;
                case VillagerPower.Grow:
                    if (v.AgeYears >= 16f) { message = v.FirstName + " вже доросл" + (v.Gender == Gender.Female ? "а" : "ий"); break; }
                    v.AgeYears = Mathf.Min(16f, v.AgeYears + 3f);
                    if (v.CarrierId >= 0) v.CarrierId = -1;
                    ok = true;
                    message = v.FirstName + " подорослішав" + (v.Gender == Gender.Female ? "ла" : "") + " на 3 роки";
                    break;
            }
            if (!ok) return false;
            Faith -= cost;
            var view = _settlements.GetView(v.Id);
            if (view != null) DivineEffect.Beam(view.transform.position, _planet.DirectionOf(view.transform.position), GodPowerInfo.Tint(GodPower.Heal), 0.9f, 25f, 1.6f);
            VillagerPowerApplied?.Invoke(p, v);
            return true;
        }

        /// <summary>Stage 83: When true, CreateMan/CreateWoman alternates Male -> Female -> Male -> Female so villagers spawn in pairs.</summary>
        public static bool AutoSpawnPairs83;
        static bool _autoNextFemale83;
        public static void ResetAutoPairOrder83() => _autoNextFemale83 = false;

        /// <summary>Applies a power at a surface direction. Returns true if it took effect (faith is spent).</summary>
        public bool Apply(GodPower p, Vector3 dir, SpeciesDefinition species, out string message)
        {
            bool done = ApplyPower(p, dir, species, out message);
            if (done) { AnalyticsTracker71.RecordPower(p); GameplayAnalytics74.TrackPower(p.ToString()); }
            PowerApplied?.Invoke(p, dir.normalized, done);
            return done;
        }

        bool ApplyPower(GodPower p, Vector3 dir, SpeciesDefinition species, out string message)
        {
            dir.Normalize();
            message = null;
            if (VillageLife.Rocketry.MultiPlanetManager90.Instance != null && VillageLife.Rocketry.MultiPlanetManager90.Instance.AreGodPowersLocked90(out var lockMsg))
            {
                message = lockMsg;
                return false;
            }
            if (!CanAfford(p))
            {
                message = "Недостатньо віри (потрібно " + GodPowerInfo.Cost(p).ToString("0") + "). Віра зростає з часом і з кількістю людей.";
                return false;
            }
            bool ok;
            float r = GodPowerInfo.Radius(p);
            int n;
            float lightningHarm = 0f;
            switch (p)
            {
                case GodPower.CreateMan:
                case GodPower.CreateWoman:
                {
                    Gender spawnGender = AutoSpawnPairs83
                        ? (_autoNextFemale83 ? Gender.Female : Gender.Male)
                        : (p == GodPower.CreateMan ? Gender.Male : Gender.Female);
                    ok = _settlements.CreateHuman(dir, spawnGender, species, out message) != null;
                    if (ok && AutoSpawnPairs83) _autoNextFemale83 = !_autoNextFemale83;
                    break;
                }
                case GodPower.FoodGift: ok = _settlements.GiftFood(dir, out message); break;
                case GodPower.WoodGift: ok = _settlements.GiftWood(dir, out message); break;
                case GodPower.StoneGift: ok = _settlements.GiftStone30(dir, out message); break;   // Stage 30
                case GodPower.BrickGift: ok = _settlements.GiftMaterial48(dir, 0, out message); break;
                case GodPower.GlassGift: ok = _settlements.GiftMaterial48(dir, 1, out message); break;
                case GodPower.SteelGift: ok = _settlements.GiftMaterial48(dir, 2, out message); break;
                case GodPower.ConcreteGift: ok = _settlements.GiftMaterial48(dir, 3, out message); break;
                case GodPower.Harvest: ok = _settlements.BlessHarvest(dir, r, out message); break;
                case GodPower.Rain: ok = _settlements.SendRain(dir, out message); break;
                case GodPower.Resurrect: ok = _settlements.ResurrectNear(dir, 14f, out message); break;
                case GodPower.Forest: ok = _settlements.PlantForest(dir, out message); break;
                case GodPower.Lightning:   // Stage 17: strikes whatever is at the point
                    ok = _settlements.LightningStrike(dir, out message, out lightningHarm, out _);
                    break;
                case GodPower.Heal:
                    n = _settlements.Heal(dir, r); ok = n > 0;
                    message = ok ? "Зцілено мешканців: " + n : "У цьому колі нікого немає";
                    break;
                case GodPower.Fertility:
                    n = _settlements.BlessFertility(dir, r); ok = n > 0;
                    message = ok ? "Благословення родючості отримали жінок: " + n : "Поруч немає жінки, яка може зараз завагітніти (доросла, не вагітна, без немовляти, не в полоні)";   // Fix pack 6: singles too
                    break;
                case GodPower.Grow:
                    n = _settlements.Grow(dir, r); ok = n > 0;
                    message = ok ? "Подорослішали дітей: " + n : "Поруч немає дітей";
                    break;
                case GodPower.Inspire:
                    n = _settlements.Inspire(dir, r); ok = n > 0;
                    message = ok ? "Натхнення отримали: " + n : "У цьому колі нікого немає";
                    break;
                case GodPower.BuildHut:
                case GodPower.BuildStore:
                case GodPower.BuildFarm:
                case GodPower.BuildWell:
                case GodPower.BuildPen:
                case GodPower.BuildTower:
                case GodPower.BuildWorkshop:
                case GodPower.BuildGranary:
                case GodPower.BuildShrine:
                case GodPower.BuildSmithy:
                case GodPower.BuildTavern:
                case GodPower.BuildBarn:
                case GodPower.BuildMill:
                case GodPower.BuildBakery:
                case GodPower.BuildDairy:
                case GodPower.BuildSmokehouse:
                case GodPower.BuildApiary:
                case GodPower.BuildPantry:
                case GodPower.BuildWatermill:
                case GodPower.BuildWinery:
                case GodPower.BuildSchool:   // Fix pack 6B
                case GodPower.BuildGarden:   // Stage 27
                case GodPower.BuildCoop:     // Stage 41
                case GodPower.BuildCastle:   // Stage 41
                case GodPower.BuildClayPit:
                case GodPower.BuildBrickworks:
                case GodPower.BuildSandQuarry:
                case GodPower.BuildGlassworks:
                case GodPower.BuildSteelMill:
                case GodPower.BuildConcretePlant:
                case GodPower.BuildWoodYard:
                case GodPower.BuildMaterialYard:
                case GodPower.BuildShipyard:
                case GodPower.BuildGreenhouse:
                case GodPower.BuildCopperMine:
                case GodPower.BuildIronMine:
                case GodPower.BuildGoldSilverMine:
                case GodPower.BuildMint:
                case GodPower.BuildHospital:
                case GodPower.BuildLibrary:
                    var bt = p == GodPower.BuildHospital ? BuildingType.Hospital : p == GodPower.BuildLibrary ? BuildingType.Library :
                             p == GodPower.BuildGreenhouse ? BuildingType.Greenhouse :
                             p == GodPower.BuildCopperMine ? BuildingType.CopperMine : p == GodPower.BuildIronMine ? BuildingType.IronMine :
                             p == GodPower.BuildGoldSilverMine ? BuildingType.GoldSilverMine : p == GodPower.BuildMint ? BuildingType.Mint :
                             p == GodPower.BuildWoodYard ? BuildingType.WoodYard : p == GodPower.BuildMaterialYard ? BuildingType.MaterialYard :
                             p == GodPower.BuildShipyard ? BuildingType.Shipyard :
                             p == GodPower.BuildClayPit ? BuildingType.ClayPit : p == GodPower.BuildBrickworks ? BuildingType.Brickworks :
                             p == GodPower.BuildSandQuarry ? BuildingType.SandQuarry : p == GodPower.BuildGlassworks ? BuildingType.Glassworks :
                             p == GodPower.BuildSteelMill ? BuildingType.SteelMill : p == GodPower.BuildConcretePlant ? BuildingType.ConcretePlant :
                             p == GodPower.BuildCoop ? BuildingType.Coop : p == GodPower.BuildCastle ? BuildingType.Castle : p == GodPower.BuildGarden ? BuildingType.Garden : p == GodPower.BuildWatermill ? BuildingType.Watermill : p == GodPower.BuildWinery ? BuildingType.Winery : p == GodPower.BuildMill ? BuildingType.Windmill : p == GodPower.BuildBakery ? BuildingType.Bakery :
                             p == GodPower.BuildDairy ? BuildingType.Dairy : p == GodPower.BuildSmokehouse ? BuildingType.Smokehouse :
                             p == GodPower.BuildApiary ? BuildingType.Apiary : p == GodPower.BuildPantry ? BuildingType.Pantry : p == GodPower.BuildHut ? BuildingType.Hut : p == GodPower.BuildStore ? BuildingType.Storehouse :
                             p == GodPower.BuildFarm ? BuildingType.Farm : p == GodPower.BuildWell ? BuildingType.Well :
                             p == GodPower.BuildPen ? BuildingType.Pen : p == GodPower.BuildTower ? BuildingType.Watchtower :
                             p == GodPower.BuildWorkshop ? BuildingType.Workshop : p == GodPower.BuildShrine ? BuildingType.Shrine :
                             p == GodPower.BuildSmithy ? BuildingType.Smithy : p == GodPower.BuildTavern ? BuildingType.Tavern :
                             p == GodPower.BuildBarn ? BuildingType.Barn : p == GodPower.BuildSchool ? BuildingType.School : BuildingType.Granary;
                    ok = _settlements.OrderBuilding(dir, bt, out message) != null;
                    break;
                case GodPower.Festival: ok = _settlements.StartFestival(dir, out message); break;
                case GodPower.Enlighten: ok = _settlements.Enlighten(dir, out message); break;
                case GodPower.RaiseLand:
                case GodPower.LowerLand:
                case GodPower.CreateLake:
                case GodPower.Mountain:
                case GodPower.Warm:
                case GodPower.Cool:
                case GodPower.Fertile:
                case GodPower.Flatten:
                    ok = ReshapePlanet(p, dir, out message);
                    break;
                case GodPower.Plateau: return PlateauClick(dir, out message);   // Stage 28: charges every imprint itself
                case GodPower.ShrinkLand: ok = _settlements.WrathShrinkLand71(dir, out message); break;   // Stage 71: cut land into water!
                case GodPower.River: ok = CarveRiver(dir, out message); break;   // Stage 21
                case GodPower.Meteor:   // Stage 19: no crater: everything it falls on is gone
                {
                    Vector3 hit = dir;
                    float mr = r;
                    LaunchMeteor(hit, 1f, mr, () =>
                    {
                        _settlements.MeteorObliterate(hit, mr, out string m, out float hurt);
                        float fearNow = hurt * 0.5f;
                        if (fearNow > 0f) { AddFaith(fearNow); FearFaith += fearNow; }
                        Notifications.Post(m + (fearNow > 0f ? WrathText.Fear(fearNow) : ""), hit);
                    });
                    ok = true;
                    message = "Метеорит мчить до землі...";
                    break;
                }
                case GodPower.Matchmaker: ok = PairAt(dir, out message); break;   // Fix pack 6: two clicks, two people
                case GodPower.BlessMarriage:
                case GodPower.Divorce:
                {
                    // Fix pack 6: the married person nearest the click (a prisoner too: the bond is the god's business)
                    var wedded = _settlements.PersonNear(dir, PersonPickRadius, o => o.IsMarried);
                    if (wedded == null) { message = "Клацніть біля одруженої людини"; ok = false; break; }
                    ok = p == GodPower.Divorce ? _settlements.GodDivorce(wedded, out message) : _settlements.GodBlessMarriage(wedded, out message);
                    break;
                }
                case GodPower.BuildBridge: ok = VillageLife.World.Bridges80.Instance != null && VillageLife.World.Bridges80.Instance.GodBuildBridge80(dir, out message); break;
                case GodPower.GuardianAngel: ok = GuardianAndDemon80.Instance != null && GuardianAndDemon80.Instance.AssignSpirit(dir, true, out message, out _); break;
                case GodPower.Demolish: ok = DemolishAt(dir, out message); break;   // Fix pack 6: click, then click again
                case GodPower.MoveBuilding: ok = MoveAt81(dir, out message); break;  // Stage 81: click building, then click destination
                case GodPower.ClearNature: ok = _settlements.ClearNatureArea81(dir, r, out message); break; // Stage 81: clear trees/bushes/rocks/flowers brush
                case GodPower.Trial:
                    ok = Trials.Instance != null && Trials.Instance.StartAt(dir, out message);
                    if (Trials.Instance == null) message = "Випробування недоступні";
                    break;
                case GodPower.Cull34: return ApplyWrath(p, dir, out message);   // Stage 34
                default:
                    if (GodPowerInfo.IsWrath(p)) return ApplyWrath(p, dir, out message);
                    ok = false;
                    break;
            }
            if (!ok) return false;
            Faith -= GodPowerInfo.Cost(p);
            if (p == GodPower.Trial) return true;
            _planet.TryGetGround(dir, out var ground, out _);   // after a terrain edit: the rebuilt ground
            if (p == GodPower.Lightning)
            {
                // Stage 17: the bolt is drawn where it hit; hurting people gives fear faith like the wrath powers
                float fear = lightningHarm * 0.5f;
                if (fear > 0f) { AddFaith(fear); FearFaith += fear; message += WrathText.Fear(fear); }
            }
            else if (p == GodPower.Meteor) { }   // Stage 14: MeteorFx shows the fall and the impact
            else if (p == GodPower.Demolish) { }   // Fix pack 6: SettlementManager.GodDemolish raises the dust itself
            else if (GodPowerInfo.IsTerrainPower(p))
            {
                // Stage 67: subtle ground sound only (avoid giant glowing beam+pointlight that flashed the planet white on terrain edits!)
                if (GodPowerInfo.IsHeightPower(p)) AudioManager.PlayAt(AudioManager.Sfx.Thunder, ground, 0.35f);
                else AudioManager.PlayAt(AudioManager.Sfx.Chime, ground, 0.35f);
            }
            else
            {
                Color tint = GodPowerInfo.Tint(p);
                float beamR = r > 0f ? Mathf.Clamp(r * 0.32f, 2.0f, 5.2f) : 2.0f;
                DivineEffect.Beam(ground, dir, tint, beamR, 34f, 1.85f);
                // Stage 89: wide ground halo pulse so every gift & miracle has unmistakable visual feedback
                DivineEffect.Beam(ground, dir, Color.Lerp(tint, Color.white, 0.35f), Mathf.Clamp(r > 0f ? r * 0.65f : 3.8f, 3.2f, 9.5f), 2.2f, 1.25f);
                AudioManager.PlayAt(AudioManager.Sfx.Chime, ground);
            }
            return true;
        }

        /// <summary>Stage 81: selected FloraKind tree type for GodPower.Forest brush (-1 = Auto by biome).</summary>
        public static int ForestTreeKind81 = -1;

        /// <summary>Stage 67 + 68 + 81: true for landscape &amp; nature brushes that paint continuously while holding LMB.</summary>
        public static bool IsLandscapeBrush67(GodPower p) =>
            p == GodPower.RaiseLand || p == GodPower.LowerLand || p == GodPower.Flatten ||
            p == GodPower.CreateLake || p == GodPower.River || p == GodPower.Mountain ||
            p == GodPower.Warm || p == GodPower.Cool || p == GodPower.Fertile || p == GodPower.Forest ||
            p == GodPower.ClearNature;

        bool _brushActive67;
        Vector3 _brushLast67;
        float _brushTimer67;
        int _brushStrokes67;
        string _brushLastMsg67;
        GodPower _brushPower67;

        public bool BrushStroking67 => _brushActive67;

        public void LandscapeBrushBegin67(GodPower p, Vector3 dir)
        {
            dir.Normalize();
            _brushActive67 = true;
            _brushPower67 = p;
            _brushLast67 = dir;
            _brushTimer67 = 0f;
            _brushStrokes67 = 0;
            _brushLastMsg67 = null;
            ApplyBrushStroke67(p, dir, true);
        }

        public void LandscapeBrushDrag67(GodPower p, Vector3 dir)
        {
            if (!_brushActive67 || p != _brushPower67) return;
            dir.Normalize();
            _brushTimer67 -= Time.unscaledDeltaTime;
            float r = Mathf.Max(4f, GodPowerInfo.Radius(p));
            float step = Mathf.Max(2.2f, r * 0.36f);
            float moved = SphericalMath.ArcDistance(dir, _brushLast67, _planet.Data.Radius);
            bool staySculpt = (p == GodPower.RaiseLand || p == GodPower.LowerLand || p == GodPower.Warm || p == GodPower.Cool || p == GodPower.Fertile);
            if (_brushTimer67 > 0f) return;
            if (moved < step && !staySculpt) return;
            if (ApplyBrushStroke67(p, dir, false))
                _brushLast67 = dir;
            _brushTimer67 = staySculpt && moved < step ? 0.24f : 0.13f;
        }

        public void LandscapeBrushEnd67()
        {
            if (!_brushActive67) return;
            _brushActive67 = false;
            if (_planet != null && _planet.Data != null) _planet.Data.CommitEdits();   // Stage 68: move brush edits into fast spatial tile store!
            if (!string.IsNullOrEmpty(_brushLastMsg67))
                Notifications.Post(_brushLastMsg67, _brushLastLastOrSafe67());
        }

        Vector3 _brushLastLastOrSafe67() => _brushLast67;

        bool ApplyBrushStroke67(GodPower p, Vector3 dir, bool firstStroke)
        {
            if (p == GodPower.River)
            {
                // Stage 68: paint a continuous river channel along the cursor stroke!
                float cost = firstStroke ? 8f : 1.5f;
                if (Faith < cost) { _brushLastMsg67 = "Недостатньо віри для малювання річки"; return false; }
                dir.Normalize();
                var data = _planet.Data;
                if (data.Edits == null) data.Edits = new List<TerrainEdit>();
                float rRiver = 4.6f;
                data.Edits.Add(new TerrainEdit(TerrainEdit.KindHeight, dir, rRiver, -3.4f));
                data.Edits.Add(new TerrainEdit(TerrainEdit.KindMoisture, dir, rRiver * 2.2f, 0.35f));
                PlanetBuilder.RebuildRegions(_planet, dir, rRiver * 2.5f);
                Faith = Mathf.Max(0f, Faith - cost);
                _brushStrokes67++;
                _brushLastMsg67 = "Прокладено русло річки";
                PowerApplied?.Invoke(p, dir, true);
                return true;
            }
            if (p == GodPower.Forest)
            {
                float cost = firstStroke ? GodPowerInfo.Cost(p) : GodPowerInfo.Cost(p) * 0.45f;
                if (Faith < cost) { _brushLastMsg67 = "Недостатньо віри"; return false; }
                if (!_settlements.PlantForest(dir, out string m)) { _brushLastMsg67 = m; return false; }
                Faith = Mathf.Max(0f, Faith - cost);
                _brushStrokes67++;
                _brushLastMsg67 = m;
                PowerApplied?.Invoke(p, dir, true);
                return true;
            }
            if (p == GodPower.ClearNature)
            {
                float cost = firstStroke ? GodPowerInfo.Cost(p) : Mathf.Max(0.8f, GodPowerInfo.Cost(p) * 0.35f);
                if (Faith < cost) { _brushLastMsg67 = "Недостатньо віри"; return false; }
                float cr = GodPowerInfo.Radius(p);
                if (!_settlements.ClearNatureArea81(dir, cr, out string cm)) { _brushLastMsg67 = cm; return false; }
                Faith = Mathf.Max(0f, Faith - cost);
                _brushStrokes67++;
                _brushLastMsg67 = cm;
                PowerApplied?.Invoke(p, dir, true);
                return true;
            }
            // Smooth continuous stroke cost & scaled gentle strength for continuous brush painting
            float fullCost = GodPowerInfo.Cost(p);
            float strokeCost = firstStroke ? Mathf.Min(fullCost, 6f) : Mathf.Max(1.5f, fullCost * 0.22f);
            if (Faith < strokeCost) { _brushLastMsg67 = "Недостатньо віри для малювання ландшафту"; return false; }
            float scale = (p == GodPower.CreateLake || p == GodPower.Flatten) ? 1f : (firstStroke ? 0.55f : 0.42f);
            if (!ReshapePlanetBrush67(p, dir, scale, out string msg))
            {
                if (firstStroke) _brushLastMsg67 = msg;
                return false;
            }
            Faith = Mathf.Max(0f, Faith - strokeCost);
            _brushStrokes67++;
            _brushLastMsg67 = msg;
            PowerApplied?.Invoke(p, dir, true);
            return true;
        }

        bool ReshapePlanetBrush67(GodPower p, Vector3 dir, float strengthScale, out string message)
        {
            if (Mathf.Abs(strengthScale - 1f) < 0.01f) return ReshapePlanet(p, dir, out message);
            message = null;
            dir.Normalize();
            var data = _planet.Data;
            int kind = GodPowerInfo.TerrainKind(p);
            float radius = GodPowerInfo.Radius(p);
            float amount = GodPowerInfo.TerrainAmount(p) * strengthScale;
            bool height = kind == TerrainEdit.KindHeight || kind == TerrainEdit.KindFlatten;
            if (height && p != GodPower.Flatten && !CanReshapeGround(dir, radius, out message)) return false;
            if (data.Edits == null) data.Edits = new List<TerrainEdit>();
            float before = MeasureTerrain(kind == TerrainEdit.KindFlatten ? TerrainEdit.KindHeight : kind, dir);
            var edit = new TerrainEdit(kind, dir, radius, amount);
            data.Edits.Add(edit);
            float after = MeasureTerrain(kind == TerrainEdit.KindFlatten ? TerrainEdit.KindHeight : kind, dir);
            float minChange = kind == TerrainEdit.KindMoisture ? 0.005f : 0.05f;
            string refuse = null;
            if (Mathf.Abs(after - before) < minChange)
                refuse = kind == TerrainEdit.KindMoisture ? "Земля тут і так волога" :
                         kind == TerrainEdit.KindTemperature ? "Клімат тут уже не можна змінити сильніше" :
                         amount > 0f ? "Вище земля тут уже не підніметься" : "Глибше земля тут уже не опуститься";
            else if (height && amount < 0f)
            {
                string drowned = FloodedBy(dir, radius);
                if (drowned != null) refuse = "Вода затопила б " + drowned;
            }
            if (refuse != null) { data.Edits.Remove(edit); message = refuse; return false; }
            if (height) TerrainFollower.Capture(_planet, dir, radius);
            PlanetBuilder.RebuildRegions(_planet, dir, radius);
            if (height) TerrainFollower.Apply(_planet);
            var sample = data.Sample(dir);
            string biome = BiomeInfo.GetName(sample.Biome).ToLowerInvariant();
            if (p == GodPower.Warm) message = "Потепління в радіусі пензля: " + sample.TemperatureC.ToString("0") + " °C (" + biome + ")";
            else if (p == GodPower.Cool) message = "Похолодання в радіусі пензля: " + sample.TemperatureC.ToString("0") + " °C (" + biome + ")";
            else if (p == GodPower.Fertile) message = "Зволоження в радіусі пензля: " + (sample.Moisture * 100f).ToString("0") + "% (" + biome + ")";
            else if (p == GodPower.RaiseLand) message = "Піднято рельєф (" + biome + ")";
            else if (p == GodPower.LowerLand) message = "Опущено рельєф (" + biome + ")";
            else if (p == GodPower.Mountain) message = "Зведено гірський хребет (" + biome + ")";
            return true;
        }

        // ---------------------------------------------------------------- Fix pack 6: two-click powers, the person and building menus

        /// <summary>Fix pack 6: how near the click a person must stand for Matchmaker / BlessMarriage / Divorce.</summary>
        const float PersonPickRadius = 5f;
        /// <summary>Fix pack 6: seconds the first click of Demolish waits for the confirming second click.</summary>
        const float DemolishConfirmSeconds = 10f;
        int _pairFirstId = -1;
        int _demolishArmedId = -1;
        float _demolishArmedAt;

        /// <summary>Fix pack 6: the half-made choice of a two-click power (shown in the god panel), or null.</summary>
        public string PendingHint
        {
            get
            {
                if (_settlements == null) return null;
                if (_pairFirstId >= 0)
                {
                    var a = _settlements.GetVillager(_pairFirstId);
                    if (a != null && a.Alive) return "Обрано: " + a.FullName + " — тепер клацніть біля другої людини.";
                }
                if (_demolishArmedId >= 0 && Time.unscaledTime - _demolishArmedAt <= DemolishConfirmSeconds)
                    return "Клацніть по тій самій будівлі ще раз, щоб знести її.";
                return null;
            }
        }

        /// <summary>Fix pack 6: forgets the first click of Matchmaker / Demolish (InteractionController calls it on a mode change).</summary>
        public void CancelPending()
        {
            _pairFirstId = -1;
            _demolishArmedId = -1;
        }

        /// <summary>Fix pack 6: the person menu chose the first of the pair; the next click (Matchmaker power) picks the second.</summary>
        public void BeginPairing(VillagerData first)
        {
            _demolishArmedId = -1;
            _pairFirstId = first != null && SettlementManager.CanBePaired(first) ? first.Id : -1;
        }

        /// <summary>Fix pack 6: Matchmaker. First click: the single adult nearest the click; second click: the partner.
        /// Faith is spent only when the two are married (Apply returns false after the first click).</summary>
        bool PairAt(Vector3 dir, out string message)
        {
            message = null;
            var first = _pairFirstId >= 0 ? _settlements.GetVillager(_pairFirstId) : null;
            if (first != null && !SettlementManager.CanBePaired(first)) first = null;
            if (first == null)
            {
                _pairFirstId = -1;
                var a = _settlements.PersonNear(dir, PersonPickRadius, SettlementManager.CanBePaired);
                if (a == null) { message = "Клацніть біля самотньої дорослої людини (не в полоні)"; return false; }
                _pairFirstId = a.Id;
                message = "Обрано: " + a.FullName + ". Тепер клацніть біля того, з ким бог зведе " + (a.Gender == Gender.Female ? "її" : "його") + " (ПКМ або Esc — скасувати)";
                return false;
            }
            var b = _settlements.PersonNear(dir, PersonPickRadius, o => o != first && SettlementManager.CanBePaired(o) && SocialUtil.GodMayPair(first, o));   // Stage 28: relatives too
            if (b == null)
            {
                message = "Поруч немає пари для " + first.FirstName + ": потрібна самотня доросла людина протилежної статі (брат чи сестра теж можуть)";
                return false;
            }
            if (!_settlements.GodPair(first, b, out message)) return false;
            _pairFirstId = -1;
            return true;
        }

        /// <summary>Fix pack 6: Demolish. The first click on a building asks, a second click on it within
        /// DemolishConfirmSeconds removes it (the destructive confirmation of this two-click power).</summary>
        bool DemolishAt(Vector3 dir, out string message)
        {
            message = null;
            var b = _settlements.BuildingNear(dir);
            if (b == null)
            {
                _demolishArmedId = -1;
                if (Bridges80.Instance != null && Bridges80.Instance.RemoveBridgeNear81(dir, out message)) return true;
                if (_settlements.GodRemoveTreeNear70(dir, out message)) return true;
                message = "Клацніть по будівлі, мосту, будові або дереву, яке треба прибрати";
                return false;
            }
            if (_demolishArmedId != b.Id || Time.unscaledTime - _demolishArmedAt > DemolishConfirmSeconds)
            {
                _demolishArmedId = b.Id;
                _demolishArmedAt = Time.unscaledTime;
                message = "Знести «" + b.Name + "» назавжди? Клацніть по ній ще раз, щоб підтвердити (ПКМ або Esc — скасувати)";
                return false;
            }
            _demolishArmedId = -1;
            return _settlements.GodDemolish(b, out message);
        }

        /// <summary>Fix pack 6: BlessMarriage / Divorce from the person menu (the same cost and effect as the power).</summary>
        public bool ApplyToPerson(GodPower p, VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.Alive) return false;
            if (!CanAfford(p)) { message = "Недостатньо віри (потрібно " + GodPowerInfo.Cost(p).ToString("0") + ")"; return false; }
            bool ok;
            switch (p)
            {
                case GodPower.BlessMarriage: ok = _settlements.GodBlessMarriage(v, out message); break;
                case GodPower.Divorce: ok = _settlements.GodDivorce(v, out message); break;
                default: ok = false; break;
            }
            if (!ok) return false;
            Faith -= GodPowerInfo.Cost(p);
            var view = _settlements.GetView(v.Id);
            if (view != null) DivineEffect.Beam(view.transform.position, _planet.DirectionOf(view.transform.position), GodPowerInfo.Tint(p), 0.9f, 25f, 1.6f);
            PowerApplied?.Invoke(p, v.Position.normalized, true);
            return true;
        }

        /// <summary>Fix pack 6: Demolish from the building menu (the menu asks for the confirmation itself).</summary>
        public bool DemolishBuilding(BuildingData b, out string message)
        {
            message = null;
            if (b == null) return false;
            if (!CanAfford(GodPower.Demolish)) { message = "Недостатньо віри (потрібно " + GodPowerInfo.Cost(GodPower.Demolish).ToString("0") + ")"; return false; }
            Vector3 at = b.Position.normalized;
            if (!_settlements.GodDemolish(b, out message)) return false;
            Faith -= GodPowerInfo.Cost(GodPower.Demolish);
            PowerApplied?.Invoke(GodPower.Demolish, at, true);
            return true;
        }

        // ---------- Stage 81: Move Structure (Buildings, Cemeteries, Pastures, Statues, Markets — 5 faith) ----------
        SettlementManager.MovableTarget81 _moveTarget81;
        public SettlementManager.MovableTarget81 ActiveMoveTarget81 => _moveTarget81 != null && _moveTarget81.IsValid(_settlements) ? _moveTarget81 : null;

        public void BeginMoveBuilding81(BuildingData b)
        {
            _moveTarget81 = _settlements != null ? _settlements.WrapBuildingMovable81(b) : null;
        }

        public void CancelMove81()
        {
            _moveTarget81 = null;
        }

        bool MoveAt81(Vector3 dir, out string message)
        {
            message = null;
            if (_moveTarget81 == null || !_moveTarget81.IsValid(_settlements))
            {
                var found = _settlements.FindMovableNear81(dir);
                if (found == null)
                {
                    message = "Клацніть по будівлі, кладовищу, загону, статуї чи ринку, щоб взяти для перенесення.";
                    return false;
                }
                _moveTarget81 = found;
                message = "Взято «" + found.DisplayName + "» — оберіть нове місце (5 віри, ПКМ/Esc — скасувати).";
                return false; // Don't spend faith on pickup click!
            }

            if (_settlements.GodMoveTarget81(_moveTarget81, dir, out message))
            {
                _moveTarget81 = null;
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- the god's wrath (stage 7)

        /// <summary>Wrath powers: the effect, its visuals (done by SettlementManager.Wrath) and fear faith = harm x 0.5.</summary>
        bool ApplyWrath(GodPower p, Vector3 dir, out string message)
        {
            message = null;
            float harm = 0f;
            bool ok;
            switch (p)
            {
                case GodPower.StrikePerson: ok = _settlements.WrathStrikePerson(dir, out message, out harm); break;
                case GodPower.MeteorStrike:
                {
                    // Stage 14: the meteor falls; crater, deaths, fires and fear come at the impact
                    Vector3 hit = dir;
                    LaunchMeteor(hit, 1.4f, GodPowerInfo.Radius(GodPower.MeteorStrike), () =>
                    {
                        // Stage 19: no crater, everything inside the radius vanishes
                        _settlements.MeteorObliterate(hit, GodPowerInfo.Radius(GodPower.MeteorStrike), out string impact, out float hurt);
                        float fearNow = hurt * 0.5f;
                        if (fearNow > 0f) { AddFaith(fearNow); FearFaith += fearNow; }
                        Notifications.Post(impact + (fearNow > 0f ? WrathText.Fear(fearNow) : ""), hit);
                    });
                    ok = true;
                    message = "З неба падає вогняний метеорит!";
                    break;
                }
                case GodPower.Fire:
                    ok = _settlements.WrathFire(dir, out message, out harm);
                    // Stage 71 (report 145807): God can also ignite wild forest fires anywhere on dry land!
                    if (!ok && WildNature.Instance != null && WildNature.Instance.IgniteForest71(dir, 11f, false, null))
                    {
                        ok = true;
                        harm = 12f;
                        message = "Бог підпалив ліс — спалахнула лісова пожежа!";
                    }
                    break;
                case GodPower.ToxicAtmosphere: ok = _settlements.WrathToxicAtmosphere71(out message, out harm); break;
                case GodPower.AcidRain: ok = _settlements.WrathAcidRain71(dir, out message, out harm); break;
                case GodPower.NuclearStrike: ok = VillageLife.Combat.ModernWeapons76.Instance != null && VillageLife.Combat.ModernWeapons76.Instance.GodNuclearStrike79(dir, out message, out harm); break;
                case GodPower.BuildBridge: ok = VillageLife.World.Bridges80.Instance != null && VillageLife.World.Bridges80.Instance.GodBuildBridge80(dir, out message); break;
                case GodPower.GuardianAngel: ok = GuardianAndDemon80.Instance != null && GuardianAndDemon80.Instance.AssignSpirit(dir, true, out message, out harm); break;
                case GodPower.TempterDemon: ok = GuardianAndDemon80.Instance != null && GuardianAndDemon80.Instance.AssignSpirit(dir, false, out message, out harm); break;
                case GodPower.MeltPlanet: ok = _settlements.WrathMeltPlanet71(out message, out harm); break;
                case GodPower.Plague: ok = _settlements.WrathPlague(dir, out message, out harm); break;
                case GodPower.Drought: ok = _settlements.WrathDrought(dir, out message, out harm); break;
                case GodPower.Earthquake: ok = _settlements.WrathEarthquake(dir, out message, out harm); break;
                case GodPower.Hurricane: ok = _settlements.WrathHurricane68(dir, out message, out harm); break;
                case GodPower.SendWolves:
                    {
                        var near = _settlements.NearestSettlement(dir, 160f);
                        int n = near != null ? Mathf.Clamp(3 + near.Population / 6, 3, 6) : 3;
                        ok = _settlements.WrathSendBeasts(dir, VillageLife.Animals.AnimalKind.Wolf, n, out message, out harm);
                        break;
                    }
                case GodPower.SendBear: ok = _settlements.WrathSendBeasts(dir, VillageLife.Animals.AnimalKind.Bear, 1, out message, out harm); break;
                case GodPower.Cull34:   // Stage 34: only wild animals die, the herds stay
                {
                    var am34 = VillageLife.Animals.AnimalManager.Instance;
                    int n34 = am34 != null ? am34.KillWildInRadius34(dir, GodPowerInfo.Radius(GodPower.Cull34)) : 0;
                    harm = 0f;
                    ok = n34 > 0;
                    message = n34 > 0 ? "Божа кара впала на диких звірів: загинуло " + n34 : "Тут немає диких звірів";
                    break;
                }
                case GodPower.Curse: ok = _settlements.WrathCurse(dir, out message, out harm); break;
                default: ok = false; break;
            }
            if (!ok) return false;
            Faith = Mathf.Max(0f, Faith - GodPowerInfo.Cost(p));
            float fear = harm * 0.5f;
            if (fear > 0f)
            {
                AddFaith(fear);
                FearFaith += fear;
                message += WrathText.Fear(fear);
            }
            return true;
        }

        // ---------------------------------------------------------------- changing the planet (design doc 25.11)

        /// <summary>Height edits must stay this far (x settlement radius, plus part of the edit radius) from every settlement centre.</summary>
        public const float SettlementGuardScale = 1.3f;

        /// <summary>
        /// Stage 17: height edits work everywhere now (under villages too: buildings, trees, people, dens and the
        /// cemetery stay on the new ground). Only a full planet refuses. Water that would drown houses is checked
        /// separately after the edit is computed (FloodedBy).
        /// </summary>
        public bool CanReshapeGround(Vector3 dir, float radius, out string message)
        {
            message = null;
            var data = _planet.Data;
            // Stage 29: no cap on the number of changes any more (they are merged per area, TerrainTileStore)
            // Stage 19: as before, the ground under a settlement (its houses, fields and fire) may not be moved;
            // around it everything works and the trees, rocks and dens stay on the new ground.
            dir.Normalize();
            float rp = data.Radius;
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null) continue;
                if (SphericalMath.ArcDistance(dir, s.Center, rp) < s.Radius * SettlementGuardScale + radius * 0.6f)
                {
                    message = "Не можна змінювати рельєф у поселенні «" + s.Name + "»";
                    return false;
                }
                for (int k = 0; k < s.Buildings.Count; k++)
                {
                    var b = s.Buildings[k];
                    if (b != null && SphericalMath.ArcDistance(dir, b.Position, rp) < radius + BuildingCatalog.Footprint(b.Type) + 1f)
                    {
                        message = "Не можна змінювати рельєф під будівлями «" + s.Name + "»";
                        return false;
                    }
                }
            }
            return true;
        }

        /// <summary>Stage 17: with the edit already in PlanetData: the name of a house / campfire it would put under water, or null.</summary>
        string FloodedBy(Vector3 dir, float radius)
        {
            var data = _planet.Data;
            float rp = data.Radius;
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null) continue;
                if (SphericalMath.ArcDistance(dir, s.Center, rp) < radius + 2f && data.IsWater(s.Center))
                    return "вогнище «" + s.Name + "»";
                for (int k = 0; k < s.Buildings.Count; k++)
                {
                    var b = s.Buildings[k];
                    if (b == null || b.Burned) continue;
                    if (SphericalMath.ArcDistance(dir, b.Position, rp) > radius + BuildingCatalog.Footprint(b.Type)) continue;
                    if (data.IsWater(b.Position)) return "«" + b.Name + "» у «" + s.Name + "»";
                }
            }
            return null;
        }

        float MeasureTerrain(int kind, Vector3 dir)
        {
            var data = _planet.Data;
            if (kind == TerrainEdit.KindTemperature) return data.TemperatureAt(dir, data.ElevationAt(dir));
            if (kind == TerrainEdit.KindMoisture) return data.MoistureAt(dir);
            return data.ElevationAt(dir);
        }

        /// <summary>Adds the terrain edit of a planet power at dir and rebuilds the touched regions.</summary>
        /// <summary>Stage 14: a meteor falls on dir with the full animation; onImpact runs at the moment it hits.</summary>
        public void LaunchMeteor(Vector3 dir, float size, System.Action onImpact) => LaunchMeteor(dir, size, -1f, onImpact);

        /// <summary>Fix pack: blastRadius (world units) sizes the shock wave to the area the impact really destroys.</summary>
        public void LaunchMeteor(Vector3 dir, float size, float blastRadius, System.Action onImpact)
        {
            dir.Normalize();
            _planet.TryGetGround(dir, out var g, out _);
            MeteorFx.Launch(g, dir, size, 1.5f + size * 0.5f, onImpact, blastRadius);
        }

        /// <summary>
        /// Stage 21: a river from the clicked high ground down to the sea or a lake. The course follows the
        /// steepest way down (keeping its direction, cutting through small rises), a channel is dug along it and
        /// filled with water a little below its banks; where it cannot flow on it spreads into a pond. It never runs
        /// through a settlement (it stops before one).
        /// </summary>
        bool CarveRiver(Vector3 dir, out string message)
        {
            message = null;
            dir.Normalize();
            var data = _planet.Data;
            float R = data.Radius;
            if (data.IsWater(dir)) { message = "Тут уже вода: річка бере початок на височині"; return false; }
            float e0 = data.ElevationAt(dir);
            if (e0 < 2.5f) { message = "Річка бере початок на пагорбі чи в горах: клацніть вище"; return false; }
            if (!CanReshapeGround(dir, 4f, out message)) return false;
            var pts = new List<Vector3>();
            var beds = new List<float>();
            Vector3 p = dir, heading = Vector3.zero;
            float bed = e0 - 1.3f;
            bool reached = false;
            int uphill = 0;
            for (int step = 0; step < 170; step++)
            {
                pts.Add(p); beds.Add(bed);
                SphericalMath.TangentBasis(p, out var t1, out var t2);
                Vector3 bestDir = p, bestTan = Vector3.zero;
                float bestScore = float.MaxValue, bestE = 0f;
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    Vector3 tan = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                    Vector3 d = SphericalMath.Rotate(p, tan, 3f / R);
                    float e = data.ElevationAt(d);
                    float back = heading.sqrMagnitude > 0f ? Vector3.Dot(tan, SphericalMath.ProjectTangent(heading, p, tan)) : 1f;
                    float score = e + (back < -0.1f ? 4f : back < 0.5f ? 0.8f : 0f);
                    if (score < bestScore) { bestScore = score; bestDir = d; bestTan = tan; bestE = e; }
                }
                if (data.IsWater(bestDir)) { pts.Add(bestDir); beds.Add(Mathf.Min(bed - 0.1f, bestE - 1f)); reached = true; break; }
                if (!CanReshapeGround(bestDir, 4f, out _)) break;   // a settlement ahead: the river stops here
                if (bestE > data.ElevationAt(p)) uphill++; else uphill = 0;
                if (uphill > 6 || bestE - bed > 7f) break;            // a basin: it fills with a pond
                bed = Mathf.Max(-1.5f, Mathf.Min(bed - 0.12f, bestE - 1.3f));
                heading = bestTan;
                p = bestDir;
            }
            if (pts.Count < 4) { message = "Звідси воді нікуди текти"; return false; }
            if (data.Edits == null) data.Edits = new List<TerrainEdit>();
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                data.Edits.Add(new TerrainEdit(TerrainEdit.KindFlatten, pts[i], 4.2f, beds[i]));
                float level = beds[i] + 0.85f;
                if (level > 0.05f) data.Edits.Add(new TerrainEdit(TerrainEdit.KindLake, pts[i], 3.3f, level));
                sum += pts[i];
            }
            if (!reached)
            {
                Vector3 last = pts[pts.Count - 1];
                float lb = beds[beds.Count - 1];
                data.Edits.Add(new TerrainEdit(TerrainEdit.KindFlatten, last, 9f, lb - 0.6f));
                if (lb + 0.5f > 0.05f) data.Edits.Add(new TerrainEdit(TerrainEdit.KindLake, last, 8f, lb + 0.5f));
            }
            Vector3 center = sum.normalized;
            float reach = 0f;
            foreach (var q in pts) reach = Mathf.Max(reach, SphericalMath.ArcDistance(center, q, R));
            reach += 12f;
            TerrainFollower.Capture(_planet, center, reach);
            PlanetBuilder.RebuildRegions(_planet, center, reach);
            TerrainFollower.Apply(_planet);
            // Stage 82 (report 124556): clear wild trees/bushes/rocks along the entire carved river channel & re-snap nearby flora so nothing floats in mid-air!
            for (int pi = 0; pi < pts.Count; pi++)
            {
                Vector3 q = pts[pi];
                WildNature.Instance?.AddClearing(q, 5.2f);
                GroundDetails.HideAround(q, 5.5f, R);
                if (pi % 2 == 0 || pi == pts.Count - 1) _settlements.OnLakeCreated(q, 5.2f);
            }
            WildNature.Instance?.InvalidateAround(center, reach + 4f);
            message = "Потекла нова річка завдовжки ≈" + (pts.Count * 3) + " кроків" + (reached ? ", до моря чи озера" : " — внизу вона розлилася ставком") +
                      ". Поля біля води родять більше.";
            return true;
        }

        bool ReshapePlanet(GodPower p, Vector3 dir, out string message)
        {
            message = null;
            dir.Normalize();
            var data = _planet.Data;
            int kind = GodPowerInfo.TerrainKind(p);
            float radius = GodPowerInfo.Radius(p);
            float amount = GodPowerInfo.TerrainAmount(p);
            bool height = kind == TerrainEdit.KindHeight || kind == TerrainEdit.KindFlatten;
            // Stage 51: allow Flatten right near settlements (only block if directly on a building footprint)
            if (height && p != GodPower.Flatten && !CanReshapeGround(dir, radius, out message)) return false;
            if (data.Edits == null) data.Edits = new List<TerrainEdit>();

            float before = MeasureTerrain(kind == TerrainEdit.KindFlatten ? TerrainEdit.KindHeight : kind, dir);
            bool wasWater = data.IsWater(dir);
            float spread = 0f;
            float lakeLevel = 0f;
            if (p == GodPower.CreateLake)
            {
                if (wasWater) { message = "Тут уже є вода"; return false; }
                // Stage 21: on high ground the lake stays up there: its water surface sits just below the lowest point
                // of its banks; on low land it is dug down to the sea level as before
                float rim = float.MaxValue;
                SphericalMath.TangentBasis(dir, out var lt1, out var lt2);
                for (int k = 0; k < 16; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    rim = Mathf.Min(rim, data.ElevationAt(SphericalMath.Rotate(dir, lt1 * Mathf.Cos(a) + lt2 * Mathf.Sin(a), radius * 0.95f / data.Radius)));
                }
                lakeLevel = Mathf.Min(rim - 0.4f, before + 0.4f);
                if (lakeLevel > 1.0f) amount = lakeLevel - 2.3f;
                else { lakeLevel = 0f; radius += Mathf.Clamp(before, 0f, 24f) * 0.55f; }
            }
            else if (p == GodPower.Flatten)
            {
                // Target: the average height of the circle; never below the shore (no accidental flooding)
                float sum = 0f, lo = float.MaxValue, hi = float.MinValue;
                int count = 0;
                Vector3 t1 = Vector3.Cross(dir, Vector3.up);
                if (t1.sqrMagnitude < 1e-4f) t1 = Vector3.Cross(dir, Vector3.right);
                t1.Normalize();
                Vector3 t2 = Vector3.Cross(dir, t1);
                for (int ring = 0; ring <= 2; ring++)
                {
                    int steps = ring == 0 ? 1 : 8;
                    for (int k = 0; k < steps; k++)
                    {
                        float a = k * Mathf.PI * 2f / steps;
                        Vector3 tan = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                        Vector3 d = SphericalMath.Rotate(dir, tan, radius * 0.3f * ring / data.Radius);
                        float e = data.ElevationAt(d);
                        sum += e; count++;
                        lo = Mathf.Min(lo, e); hi = Mathf.Max(hi, e);
                    }
                }
                float avg = sum / Mathf.Max(1, count);
                spread = hi - lo;
                amount = Mathf.Max(avg, data.Settings.LandBase + 0.6f);
                if (spread < 0.35f && !wasWater) { message = "Земля тут і так рівна"; return false; }
            }

            var edit = new TerrainEdit(kind, dir, radius, amount);
            data.Edits.Add(edit);
            TerrainEdit water = null;
            if (lakeLevel > 0f) { water = new TerrainEdit(TerrainEdit.KindLake, dir, radius * 0.97f, lakeLevel); data.Edits.Add(water); }
            float after = MeasureTerrain(kind == TerrainEdit.KindFlatten ? TerrainEdit.KindHeight : kind, dir);
            bool isWater = data.IsWater(dir);
            float minChange = kind == TerrainEdit.KindMoisture ? 0.01f : 0.1f;
            string refuse = null;
            if (p != GodPower.Flatten && Mathf.Abs(after - before) < minChange)
                refuse = kind == TerrainEdit.KindMoisture ? "Земля тут і так волога" :
                         kind == TerrainEdit.KindTemperature ? "Клімат тут уже не можна змінити сильніше" :
                         amount > 0f ? "Вище земля тут уже не підніметься" : "Глибше земля тут уже не опуститься";
            else if (p == GodPower.CreateLake && !isWater)
                refuse = "Тут не вдалося викопати озеро";
            else if (height && (amount < 0f || kind == TerrainEdit.KindFlatten))
            {
                string drowned = FloodedBy(dir, radius);
                if (drowned != null) refuse = "Вода затопила б " + drowned + ": оберіть місце трохи далі від будинків";
            }
            if (refuse != null)
            {
                data.Edits.Remove(edit);
                if (water != null) data.Edits.Remove(water);
                message = refuse;
                return false;
            }

            // Stage 17: everything standing on the ground moves with it
            if (height) TerrainFollower.Capture(_planet, dir, radius);
            PlanetBuilder.RebuildRegions(_planet, dir, radius);
            if (height) TerrainFollower.Apply(_planet);
            if (p == GodPower.CreateLake) _settlements.OnLakeCreated(dir, radius);

            var sample = data.Sample(dir);
            string biome = BiomeInfo.GetName(sample.Biome);
            switch (p)
            {
                case GodPower.RaiseLand: message = wasWater && !isWater ? "З води піднявся новий острів" : "Земля піднялася"; break;
                case GodPower.LowerLand: message = !wasWater && isWater ? "Земля опустилася, і її залила вода" : "Земля опустилася"; break;
                case GodPower.CreateLake:
                {
                    var near = _settlements.NearestSettlement(dir, 140f);
                    message = (lakeLevel > 0f ? "У горах з'явилося нове озеро" : "З'явилося нове озеро") + (near != null ? ": у «" + near.Name + "» тепер є вода й риба поруч" : "");
                    break;
                }
                case GodPower.Flatten: message = wasWater && !isWater ? "З мілини піднявся рівний суходіл" : "Земля вирівнялася: рівне місце для будівель"; break;
                case GodPower.Mountain: message = "Здійнялася нова гора (" + biome.ToLowerInvariant() + ")"; break;
                case GodPower.Meteor: message = "Метеорит упав і залишив кратер"; break;
                case GodPower.Warm:
                    message = "Клімат потеплішав: тут тепер " + sample.TemperatureC.ToString("0") + " °C, " + biome.ToLowerInvariant(); break;
                case GodPower.Cool:
                    message = "Клімат похолоднішав: тут тепер " + sample.TemperatureC.ToString("0") + " °C, " + biome.ToLowerInvariant(); break;
                case GodPower.Fertile:
                    message = "Земля зволожилася: вологість " + (sample.Moisture * 100f).ToString("0") + "%, " + biome.ToLowerInvariant(); break;
            }
            return true;
        }
    }
}
