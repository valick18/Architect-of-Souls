using System.Collections.Generic;
using UnityEngine;
using VillageLife.Afterlife;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.Technologies;

namespace VillageLife.God
{
    /// <summary>
    /// Milestones of the world with faith rewards.
    /// Stage 69: 114 progressive goals (original 14 preserved at indices 0..13 for save compatibility + 100 new goals)
    /// revealed gradually (5 active at a time in GoalsPanel), with native Ukrainian and English text.
    /// </summary>
    public static class GoalCatalog
    {
        public struct GoalDef
        {
            public string NameUk, HintUk, NameEn, HintEn;
            public float Reward;
        }

        public static readonly GoalDef[] Defs =
        {
            // ---- Original 14 goals (0..13, indices preserved for existing saves!) ----
            G("Перша пара", "Створіть чоловіка й жінку поруч", "First Couple", "Create a man and a woman nearby", 10f),
            G("Перша дитина", "Подружжя народить дитину", "First Child", "A married couple has a child", 15f),
            G("10 людей", "Населення світу: 10", "10 People", "World population: 10", 15f),
            G("Перша хатина", "Люди збудують першу хатину", "First Hut", "Villagers build the first hut", 15f),
            G("Перша технологія", "Будь-яке поселення відкриє технологію", "First Technology", "Any settlement discovers a technology", 15f),
            G("3 технології", "Одне поселення знає 3 технології", "3 Technologies", "One settlement knows 3 technologies", 20f),
            G("Дерев'яний будинок", "Перебудуйте хатину на будинок", "Wooden House", "Upgrade a hut to a wooden house", 25f),
            G("Друге поселення", "Заснуйте ще одне поселення або дочекайтеся переселенців", "Second Settlement", "Found another settlement or wait for colonists", 30f),
            G("Торгівля між поселеннями", "Каравани між знайомими поселеннями", "Inter-Settlement Trade", "Caravans trade between settlements", 25f),
            G("25 людей", "Населення світу: 25", "25 People", "World population: 25", 30f),
            G("3 покоління", "Онуки перших людей", "3 Generations", "Grandchildren of the first humans", 35f),
            G("Дослідити 5 місць", "Дослідники ходять по околицях", "Explore 5 Places", "Explorers discover 5 landmarks", 25f),
            G("50 людей", "Населення світу: 50", "50 People", "World population: 50", 50f),
            G("Усі технології", "Одне поселення знає всі технології", "All Technologies", "One settlement unlocks every technology", 80f),

            // ---- Stage 69: 100 new progressive goals (14..113) ----
            // Population (10)
            G("15 людей", "Населення світу: 15", "15 People", "World population: 15", 15f),
            G("35 людей", "Населення світу: 35", "35 People", "World population: 35", 25f),
            G("75 людей", "Населення світу: 75", "75 People", "World population: 75", 35f),
            G("100 людей", "Населення світу: 100", "100 People", "World population: 100", 45f),
            G("150 людей", "Населення світу: 150", "150 People", "World population: 150", 55f),
            G("200 людей", "Населення світу: 200", "200 People", "World population: 200", 65f),
            G("300 людей", "Населення світу: 300", "300 People", "World population: 300", 75f),
            G("400 людей", "Населення світу: 400", "400 People", "World population: 400", 85f),
            G("500 людей", "Населення світу: 500", "500 People", "World population: 500", 100f),
            G("750 людей", "Населення світу: 750", "750 People", "World population: 750", 120f),

            // Settlements (8)
            G("3 поселення", "На планеті існує 3 поселення", "3 Settlements", "Have 3 settlements on the planet", 30f),
            G("4 поселення", "На планеті існує 4 поселення", "4 Settlements", "Have 4 settlements on the planet", 35f),
            G("5 поселень", "На планеті існує 5 поселень", "5 Settlements", "Have 5 settlements on the planet", 40f),
            G("6 поселень", "На планеті існує 6 поселень", "6 Settlements", "Have 6 settlements on the planet", 45f),
            G("8 поселень", "На планеті існує 8 поселень", "8 Settlements", "Have 8 settlements on the planet", 55f),
            G("10 поселень", "На планеті існує 10 поселень", "10 Settlements", "Have 10 settlements on the planet", 65f),
            G("12 поселень", "На планеті існує 12 поселень", "12 Settlements", "Have 12 settlements on the planet", 75f),
            G("15 поселень", "На планеті існує 15 поселень", "15 Settlements", "Have 15 settlements on the planet", 90f),

            // Families, Births & Generations (12)
            G("5 сімей", "Укладено 5 шлюбів", "5 Families", "5 marriages celebrated", 15f),
            G("10 сімей", "Укладено 10 шлюбів", "10 Families", "10 marriages celebrated", 20f),
            G("25 сімей", "Укладено 25 шлюбів", "25 Families", "25 marriages celebrated", 30f),
            G("50 сімей", "Укладено 50 шлюбів", "50 Families", "50 marriages celebrated", 40f),
            G("100 сімей", "Укладено 100 шлюбів", "100 Families", "100 marriages celebrated", 60f),
            G("200 сімей", "Укладено 200 шлюбів", "200 Families", "200 marriages celebrated", 80f),
            G("5 народжень", "У світі народилося 5 дітей", "5 Births", "5 children born in the world", 15f),
            G("20 народжень", "У світі народилося 20 дітей", "20 Births", "20 children born in the world", 25f),
            G("50 народжень", "У світі народилося 50 дітей", "50 Births", "50 children born in the world", 40f),
            G("100 народжень", "У світі народилося 100 дітей", "100 Births", "100 children born in the world", 60f),
            G("5 поколінь", "П'яте покоління нащадків", "5 Generations", "Reach the 5th generation", 50f),
            G("8 поколінь", "Восьме покоління нащадків", "8 Generations", "Reach the 8th generation", 75f),

            // Housing & Architecture (12)
            G("5 осель", "Збудуйте 5 житлових будинків", "5 Homes", "Build 5 residential homes", 15f),
            G("15 осель", "Збудуйте 15 житлових будинків", "15 Homes", "Build 15 residential homes", 25f),
            G("5 дерев'яних будинків", "5 будинків рівня 2 або вище", "5 Wooden Houses", "5 homes of level 2 or higher", 25f),
            G("Кам'яний будинок", "Зведіть перший кам'яний будинок (рівень 3)", "Stone House", "Build your first stone house (level 3)", 30f),
            G("5 кам'яних будинків", "5 будинків рівня 3 або вище", "5 Stone Houses", "5 homes of level 3 or higher", 35f),
            G("Фахверкова садиба", "Зведіть будинок рівня 4+", "Timber-Frame Manor", "Build a level 4+ home", 35f),
            G("Міська кам'яниця", "Зведіть будинок рівня 6+", "City Townhouse", "Build a level 6+ home", 40f),
            G("Купецький особняк", "Зведіть будинок рівня 7+", "Merchant Mansion", "Build a level 7+ home", 45f),
            G("Барокова садиба", "Зведіть будинок рівня 10+", "Baroque Estate", "Build a level 10+ home", 55f),
            G("Прибутковий дім", "Зведіть будинок рівня 12+", "Tenement House", "Build a level 12+ home", 60f),
            G("Індустріальний дім", "Зведіть будинок рівня 14+", "Industrial Block", "Build a level 14+ home", 70f),
            G("Епоха хмарочосів", "Зведіть висотку рівня 19+", "Skyscraper Era", "Build a level 19+ skyscraper", 95f),

            // Food, Farming & Crafts (14)
            G("Перший склад", "Збудуйте Склад", "First Storehouse", "Build a Storehouse", 15f),
            G("Перше поле", "Закладіть перше Поле", "First Farm", "Build your first Farm", 15f),
            G("Житниця краю", "Майте 5 полів у світі", "Breadbasket", "Have 5 working Farms", 25f),
            G("Свіжа вода", "Викопайте Колодязь", "Fresh Water", "Build a Well", 15f),
            G("Перший загін", "Збудуйте Загін для худоби", "First Pen", "Build a Livestock Pen", 20f),
            G("Повна комора", "Збудуйте Комору", "Full Granary", "Build a Granary", 20f),
            G("Майстерня ремісників", "Збудуйте Майстерню", "Craft Workshop", "Build a Workshop", 20f),
            G("Крила вітряка", "Збудуйте Вітряк", "Windmill Blades", "Build a Windmill", 25f),
            G("Запах хліба", "Збудуйте Пекарню", "Fresh Bread", "Build a Bakery", 25f),
            G("Сироваріння", "Збудуйте Сироварню", "Cheesemaking", "Build a Dairy", 25f),
            G("Запаси на зиму", "Збудуйте Коптильню", "Winter Supplies", "Build a Smokehouse", 25f),
            G("Солодкий мед", "Збудуйте Пасіку", "Sweet Honey", "Build an Apiary", 25f),
            G("Фруктовий сад", "Посадіть Сад", "Fruit Orchard", "Build a Garden Orchard", 25f),
            G("Зимова теплиця", "Збудуйте Теплицю", "Winter Greenhouse", "Build a Greenhouse", 40f),

            // Village Life & Culture (8)
            G("Храм віри", "Збудуйте Церкву", "House of Faith", "Build a Church", 25f),
            G("Вечір у корчмі", "Збудуйте Корчму", "Evening at the Tavern", "Build a Tavern", 25f),
            G("На варті", "Збудуйте Вартову вежу", "On Watch", "Build a Watchtower", 25f),
            G("Світло знань", "Збудуйте Школу", "Light of Knowledge", "Build a School", 30f),
            G("Великий хлів", "Збудуйте Хлів", "Big Barn", "Build a Barn", 25f),
            G("Пташник", "Збудуйте Курник", "Poultry Coop", "Build a Coop", 20f),
            G("Королівський замок", "Зведіть Замок правителя", "Royal Castle", "Build a Royal Castle", 55f),
            G("Вихід у море", "Збудуйте прибережну Верф", "Into the Sea", "Build a coastal Shipyard", 45f),

            // Mining, Metallurgy & Industry (10)
            G("Молот коваля", "Збудуйте Кузню", "Blacksmith's Hammer", "Build a Smithy", 25f),
            G("Мідні копальні", "Збудуйте Мідну шахту", "Copper Mines", "Build a Copper Mine", 30f),
            G("Залізна руда", "Збудуйте Залізну шахту", "Iron Ore", "Build an Iron Mine", 35f),
            G("Золота жила", "Збудуйте Золото-срібну шахту", "Gold Vein", "Build a Gold & Silver Mine", 40f),
            G("Глиняний кар'єр", "Збудуйте Глиняний кар'єр", "Clay Pit", "Build a Clay Pit", 25f),
            G("Цегляне виробництво", "Збудуйте Цегельню", "Brickworks", "Build a Brickworks", 30f),
            G("Кварцовий пісок", "Збудуйте Піщаний кар'єр", "Quartz Sand", "Build a Sand Quarry", 30f),
            G("Майстри скла", "Збудуйте Склозавод", "Glassmakers", "Build a Glassworks", 35f),
            G("Вогняна сталь", "Збудуйте Сталеварню", "Molten Steel", "Build a Steel Mill", 45f),
            G("Монолітний бетон", "Збудуйте Бетонний завод", "Monolithic Concrete", "Build a Concrete Plant", 50f),

            // Technology Milestones (10)
            G("5 технологій", "Одне поселення знає 5 технологій", "5 Technologies", "One settlement knows 5 technologies", 20f),
            G("10 технологій", "Одне поселення знає 10 технологій", "10 Technologies", "One settlement knows 10 technologies", 25f),
            G("15 технологій", "Одне поселення знає 15 технологій", "15 Technologies", "One settlement knows 15 technologies", 30f),
            G("20 технологій", "Одне поселення знає 20 технологій", "20 Technologies", "One settlement knows 20 technologies", 35f),
            G("30 технологій", "Одне поселення знає 30 технологій", "30 Technologies", "One settlement knows 30 technologies", 45f),
            G("40 технологій", "Одне поселення знає 40 технологій", "40 Technologies", "One settlement knows 40 technologies", 55f),
            G("50 технологій", "Одне поселення знає 50 технологій", "50 Technologies", "One settlement knows 50 technologies", 65f),
            G("60 технологій", "Одне поселення знає 60 технологій", "60 Technologies", "One settlement knows 60 technologies", 75f),
            G("Залізні цвяхи", "Дослідіть «Залізні інструменти та цвяхи»", "Iron Nails", "Research \"Iron Tools & Nails\"", 35f),
            G("Підкорювачі хмар", "Дослідіть технологію «Хмарочоси»", "Cloud Conquerors", "Research \"Skyscrapers\"", 80f),

            // Economy, Stockpiles & Resources (10)
            G("Ситий край", "Накопичте 500 їжі в запасах", "Well-Fed Land", "Store 500 total food", 20f),
            G("Достаток", "Накопичте 2000 їжі в запасах", "Abundance", "Store 2000 total food", 35f),
            G("Лісозаготівля", "Накопичте 100 деревини", "Timber Stock", "Store 100 wood", 20f),
            G("Каменярі", "Накопичте 100 каменю", "Stonecutters", "Store 100 stone", 25f),
            G("Запас цегли", "Накопичте 50 цегли", "Brick Reserve", "Store 50 brick", 30f),
            G("Кришталеве скло", "Накопичте 50 скла", "Crystal Glass", "Store 50 glass", 35f),
            G("Сталевий резерв", "Накопичте 50 сталі", "Steel Reserve", "Store 50 steel", 40f),
            G("Бетонні склади", "Накопичте 50 бетону", "Concrete Stock", "Store 50 concrete", 45f),
            G("Повна скриня цвяхів", "Накопичте 50 цвяхів", "Chest of Nails", "Store 50 iron nails", 30f),
            G("Багата скарбниця", "Накопичте 1000 монет", "Rich Treasury", "Accumulate 1000 coins", 40f),

            // Trade, Exploration & Afterlife (6)
            G("5 торгових угод", "Каравани здійснили 5 обмінів", "5 Trade Deals", "Caravans complete 5 trades", 30f),
            G("20 торгових угод", "Каравани здійснили 20 обмінів", "20 Trade Deals", "Caravans complete 20 trades", 45f),
            G("50 торгових угод", "Каравани здійснили 50 обмінів", "50 Trade Deals", "Caravans complete 50 trades", 65f),
            G("15 відкритих місць", "Дослідники відкрили 15 локацій", "15 Landmarks", "Explorers discover 15 places", 35f),
            G("50 відкритих місць", "Дослідники відкрили 50 локацій", "50 Landmarks", "Explorers discover 50 places", 55f),
            G("Суддя душ", "10 душ потрапили до Раю або Пекла", "Judge of Souls", "10 souls judged in Heaven or Hell", 40f),

            // ---- Stage 90: 18 Active Interactive God Missions (114..131 — shown FIRST in GoalsPanel!) ----
            G("Архітектор землі", "Змініть рельєф силою з вкладки «Планета» (3 рази)", "World Shaper", "Reshape terrain with Planet powers (3 times)", 40f),
            G("Садівник світу", "Посадіть новий ліс силою «Ліс» (2 рази)", "Forest Planter", "Plant forests with the Forest power (2 times)", 35f),
            G("Небесна злива", "Пошліть дощ силою «Дощ» (2 рази)", "Bringer of Rain", "Call down rain with the Rain power (2 times)", 35f),
            G("Покровитель кохання", "Зведіть пару або благословіть шлюб (2 рази)", "Patron of Love", "Use Matchmake or Bless Marriage (2 times)", 40f),
            G("Великий бенкет", "Влаштуйте свято силою «Свято» (2 рази)", "Grand Feast", "Celebrate with the Festival power (2 times)", 40f),
            G("Щедра рука", "Пошліть «Дари» або «Врожай» поселенню (3 рази)", "Generous Hand", "Send Gifts or Harvest to a settlement (3 times)", 40f),
            G("Цілитель душ", "Зціліть людей силою «Зцілення» (2 рази)", "Divine Healer", "Heal villagers with the Heal power (2 times)", 40f),
            G("Іскра генія", "Надихніть або просвітіть народ (3 рази)", "Spark of Genius", "Use Inspire or Enlighten on people (3 times)", 45f),
            G("Відповідь на молитви", "Виконайте 3 молитви поселень", "Answer Prayers", "Answer 3 settlement prayers", 55f),
            G("Слухач благань", "Виконайте 10 молитов поселень", "Keeper of Prayers", "Answer 10 settlement prayers", 90f),
            G("Законодавець", "Встановіть заповіді для раси (клавіша O)", "Lawgiver", "Set Divine Commandments for a race (key O)", 50f),
            G("Милосердя Творця", "Воскресіть померлого силою «Воскресіння»", "Gift of Life", "Resurrect a soul with Resurrection", 60f),
            G("Гнів небес", "Випробуйте світ силою з вкладки «Гнів»", "Wrath of Heaven", "Test the world with any Wrath power", 45f),
            G("Володар клімату", "Змініть клімат (Потепління / Похолодання / Зволожити, 2 рази)", "Climate Master", "Use Warm, Cool or Fertile (2 times)", 40f),
            G("Божественний захисник", "Пошліть Ангела-охоронця або проженіть хижаків", "Divine Protector", "Send a Guardian Angel or Cull wild beasts", 50f),
            G("Будівничий імперії", "Закладіть 3 споруди божою волею", "Imperial Architect", "Order 3 buildings with God powers", 50f),
            G("Вершитель доль", "Винесіть вирок 5 душам у Раю та Пеклі", "Arbiter of Fate", "Judge 5 souls in Heaven & Hell", 60f),
            G("Першопроходець зірок", "Відвідайте супутник або колонізуйте іншу планету", "Star Pioneer", "Visit a moon or colonize another planet", 100f)
        };

        public const int FirstActiveDivineMission90 = 114;

        public static int Count => Defs.Length;

        static GoalDef G(string uk, string huk, string en, string hen, float reward) =>
            new GoalDef { NameUk = uk, HintUk = huk, NameEn = en, HintEn = hen, Reward = reward };

        public static string Name(int id) => id >= 0 && id < Defs.Length ? (Loc.IsEn ? Defs[id].NameEn : Defs[id].NameUk) : "";
        public static string Hint(int id) => id >= 0 && id < Defs.Length ? (Loc.IsEn ? Defs[id].HintEn : Defs[id].HintUk) : "";
        public static float Reward(int id) => id >= 0 && id < Defs.Length ? Defs[id].Reward : 0f;
    }

    /// <summary>
    /// Checks the milestones once a second; a completed goal posts "Досягнення: ..." and gives faith once.
    /// Completed ids are stored in the oldest settlement's SettlementData.GoalsDone (saved with it).
    /// </summary>
    public sealed class GoalSystem : MonoBehaviour
    {
        public static GoalSystem Instance { get; private set; }

        SettlementManager _settlements;
        GodPowers _god;
        float _timer;
        readonly float[] _current = new float[GoalCatalog.Defs.Length];
        readonly float[] _target = new float[GoalCatalog.Defs.Length];
        int _terrainEdits90, _forests90, _rains90, _marriages90, _festivals90, _gifts90, _heals90, _inspires90;
        int _resurrects90, _wraths90, _climates90, _defends90, _godBuilds90;

        public void Init(SettlementManager settlements, GodPowers god)
        {
            Instance = this;
            _settlements = settlements;
            _god = god;
            if (_god != null)
            {
                _god.PowerApplied += OnGodPowerApplied90;
                _god.VillagerPowerApplied += OnVillagerPowerApplied90;
            }
            for (int i = 0; i < GoalCatalog.Count; i++) _target[i] = 1f;
        }

        void OnDestroy()
        {
            if (_god != null)
            {
                _god.PowerApplied -= OnGodPowerApplied90;
                _god.VillagerPowerApplied -= OnVillagerPowerApplied90;
            }
            if (Instance == this) Instance = null;
        }

        void OnVillagerPowerApplied90(VillagerPower p, VillageLife.Villagers.VillagerData v)
        {
            if (p == VillagerPower.Heal) _heals90++;
            else if (p == VillagerPower.Inspire) _inspires90++;
            else if (p == VillagerPower.Matchmake) _marriages90++;
        }

        void OnGodPowerApplied90(GodPower p, Vector3 dir, bool ok)
        {
            if (!ok) return;
            switch (p)
            {
                case GodPower.RaiseLand: case GodPower.LowerLand: case GodPower.Flatten: case GodPower.Plateau:
                case GodPower.CreateLake: case GodPower.River: case GodPower.Mountain: case GodPower.ShrinkLand:
                    _terrainEdits90++; break;
                case GodPower.Forest: _forests90++; break;
                case GodPower.Rain: _rains90++; break;
                case GodPower.Matchmaker: case GodPower.BlessMarriage: _marriages90++; break;
                case GodPower.Festival: _festivals90++; break;
                case GodPower.FoodGift: case GodPower.WoodGift: case GodPower.StoneGift: case GodPower.Gift30: case GodPower.Harvest:
                    _gifts90++; break;
                case GodPower.Heal: _heals90++; break;
                case GodPower.Inspire: case GodPower.Enlighten: _inspires90++; break;
                case GodPower.Resurrect: _resurrects90++; break;
                case GodPower.Lightning: case GodPower.StrikePerson: case GodPower.MeteorStrike: case GodPower.Fire:
                case GodPower.Plague: case GodPower.Drought: case GodPower.Earthquake: case GodPower.Hurricane:
                case GodPower.SendWolves: case GodPower.SendBear: case GodPower.Curse: case GodPower.Trial:
                    _wraths90++; break;
                case GodPower.Warm: case GodPower.Cool: case GodPower.Fertile: _climates90++; break;
                case GodPower.GuardianAngel: case GodPower.Cull34: _defends90++; break;
                default:
                    if (p.ToString().StartsWith("Build")) _godBuilds90++;
                    break;
            }
        }

        SettlementData Anchor => _settlements != null && _settlements.Settlements.Count > 0 ? _settlements.Settlements[0] : null;

        public bool IsDone(int id)
        {
            var a = Anchor;
            return a != null && a.GoalsDone != null && a.GoalsDone.Contains(id);
        }

        public int DoneCount
        {
            get
            {
                var a = Anchor;
                return a != null && a.GoalsDone != null ? a.GoalsDone.Count : 0;
            }
        }

        public float Progress(int id, out string text)
        {
            if (id < 0 || id >= GoalCatalog.Count) { text = ""; return 0f; }
            float cur = Mathf.Min(_current[id], _target[id]);
            text = cur.ToString("0") + " / " + _target[id].ToString("0");
            return _target[id] > 0f ? Mathf.Clamp01(cur / _target[id]) : 0f;
        }

        void Update()
        {
            if (_settlements == null) return;
            _timer += Time.unscaledDeltaTime;
            if (_timer < 1f) return;
            _timer = 0f;
            Measure();
            var a = Anchor;
            if (a == null) return;
            if (a.GoalsDone == null) a.GoalsDone = new List<int>();
            for (int id = 0; id < GoalCatalog.Count; id++)
            {
                if (a.GoalsDone.Contains(id) || _current[id] < _target[id]) continue;
                a.GoalsDone.Add(id);
                float reward = GoalCatalog.Reward(id);
                if (_god != null)
                {
                    _god.AddFaith(reward);
                    if (id >= GoalCatalog.FirstActiveDivineMission90)
                        _god.SetFaithCap(_god.FaithCapacity + 15f);
                }
                if (id >= GoalCatalog.FirstActiveDivineMission90)
                {
                    foreach (var v in _settlements.Villagers)
                        if (v != null && v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 8f);
                    Notifications.Post(Loc.T(
                        $"Божественне діяння: {GoalCatalog.Name(id)}! +{reward:0} віри, +15 макс. віри, +8 щастя!",
                        $"Divine Deed: {GoalCatalog.Name(id)}! +{reward:0} faith, +15 max faith, +8 happiness!"));
                }
                else
                {
                    Notifications.Post("Досягнення: " + GoalCatalog.Name(id) + "! +" + reward.ToString("0") + " віри");
                }
            }
        }

        void Measure()
        {
            int marriages = 0, births = 0, huts = 0, houses2 = 0, houses3 = 0, maxHouseLv = 0;
            int maxTechs = 0, trades = 0, explored = 0;
            bool hasIronTools = false, hasSkyscrapers = false;
            float totalFood = 0f, totalWood = 0f, totalStone = 0f, totalBrick = 0f, totalGlass = 0f;
            float totalSteel = 0f, totalConcrete = 0f, totalNails = 0f, totalMoney = 0f;
            var bCounts = new int[48];

            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased) continue;
                marriages += s.Marriages;
                births += s.Births;
                trades += s.TradesDone;
                explored += s.ExploredCount;
                if (s.Techs != null) maxTechs = Mathf.Max(maxTechs, s.Techs.Count);
                if (TechTree.Has(s, TechId.IronTools)) hasIronTools = true;
                if (TechTree.Has(s, TechId.Skyscrapers)) hasSkyscrapers = true;
                if (s.Stock != null)
                {
                    totalFood += s.Stock.Food;
                    totalWood += s.Stock.Wood;
                    totalStone += s.Stock.Stone;
                    totalBrick += s.Stock.Brick;
                    totalGlass += s.Stock.Glass;
                    totalSteel += s.Stock.Steel;
                    totalConcrete += s.Stock.Concrete;
                    totalNails += s.Stock.Nails;
                    totalMoney += s.Stock.Money;
                }
                if (s.Buildings != null)
                {
                    for (int bi = 0; bi < s.Buildings.Count; bi++)
                    {
                        var b = s.Buildings[bi];
                        if (b == null || b.Burned || !b.Usable) continue;
                        int ti = (int)b.Type;
                        if (ti >= 0 && ti < bCounts.Length) bCounts[ti]++;
                        if (b.Type == BuildingType.Hut)
                        {
                            huts++;
                            if (b.Level >= 2) houses2++;
                            if (b.Level >= 3) houses3++;
                            if (b.Level > maxHouseLv) maxHouseLv = b.Level;
                        }
                    }
                }
            }
            int maxGeneration = 0;
            var people = _settlements.Villagers;
            for (int i = 0; i < people.Count; i++) if (people[i].Generation > maxGeneration) maxGeneration = people[i].Generation;
            int pop = _settlements.TotalPopulation;
            int judged = AfterlifeManager55.Instance != null
                ? AfterlifeManager55.Instance.CountIn(AfterlifeRealm55.Heaven) + AfterlifeManager55.Instance.CountIn(AfterlifeRealm55.Hell)
                  + AfterlifeManager55.Instance.UnitedWithSpiritCount + AfterlifeManager55.Instance.AbsorbedByDarkLordCount
                : 0;

            int B(BuildingType t) => bCounts[(int)t];

            // Original 0..13
            Set(0, marriages, 1);
            Set(1, births, 1);
            Set(2, pop, 10);
            Set(3, huts, 1);
            Set(4, maxTechs, 1);
            Set(5, maxTechs, 3);
            Set(6, houses2, 1);
            Set(7, list.Count, 2);
            Set(8, trades, 1);
            Set(9, pop, 25);
            Set(10, maxGeneration, 3);
            Set(11, explored, 5);
            Set(12, pop, 50);
            Set(13, maxTechs, Mathf.Max(1, TechTree.Defs.Count));

            // Population (14..23)
            Set(14, pop, 15);
            Set(15, pop, 35);
            Set(16, pop, 75);
            Set(17, pop, 100);
            Set(18, pop, 150);
            Set(19, pop, 200);
            Set(20, pop, 300);
            Set(21, pop, 400);
            Set(22, pop, 500);
            Set(23, pop, 750);

            // Settlements (24..31)
            Set(24, list.Count, 3);
            Set(25, list.Count, 4);
            Set(26, list.Count, 5);
            Set(27, list.Count, 6);
            Set(28, list.Count, 8);
            Set(29, list.Count, 10);
            Set(30, list.Count, 12);
            Set(31, list.Count, 15);

            // Families, Births & Generations (32..43)
            Set(32, marriages, 5);
            Set(33, marriages, 10);
            Set(34, marriages, 25);
            Set(35, marriages, 50);
            Set(36, marriages, 100);
            Set(37, marriages, 200);
            Set(38, births, 5);
            Set(39, births, 20);
            Set(40, births, 50);
            Set(41, births, 100);
            Set(42, maxGeneration, 5);
            Set(43, maxGeneration, 8);

            // Housing & Architecture (44..55)
            Set(44, huts, 5);
            Set(45, huts, 15);
            Set(46, houses2, 5);
            Set(47, maxHouseLv >= 3 ? 1 : 0, 1);
            Set(48, houses3, 5);
            Set(49, maxHouseLv >= 4 ? 1 : 0, 1);
            Set(50, maxHouseLv >= 6 ? 1 : 0, 1);
            Set(51, maxHouseLv >= 7 ? 1 : 0, 1);
            Set(52, maxHouseLv >= 10 ? 1 : 0, 1);
            Set(53, maxHouseLv >= 12 ? 1 : 0, 1);
            Set(54, maxHouseLv >= 14 ? 1 : 0, 1);
            Set(55, maxHouseLv >= 19 ? 1 : 0, 1);

            // Food, Farming & Crafts (56..69)
            Set(56, B(BuildingType.Storehouse), 1);
            Set(57, B(BuildingType.Farm), 1);
            Set(58, B(BuildingType.Farm), 5);
            Set(59, B(BuildingType.Well), 1);
            Set(60, B(BuildingType.Pen), 1);
            Set(61, B(BuildingType.Granary), 1);
            Set(62, B(BuildingType.Workshop), 1);
            Set(63, B(BuildingType.Windmill), 1);
            Set(64, B(BuildingType.Bakery), 1);
            Set(65, B(BuildingType.Dairy), 1);
            Set(66, B(BuildingType.Smokehouse), 1);
            Set(67, B(BuildingType.Apiary), 1);
            Set(68, B(BuildingType.Garden), 1);
            Set(69, B(BuildingType.Greenhouse), 1);

            // Village Life & Culture (70..77)
            Set(70, B(BuildingType.Shrine), 1);
            Set(71, B(BuildingType.Tavern), 1);
            Set(72, B(BuildingType.Watchtower), 1);
            Set(73, B(BuildingType.School), 1);
            Set(74, B(BuildingType.Barn), 1);
            Set(75, B(BuildingType.Coop), 1);
            Set(76, B(BuildingType.Castle), 1);
            Set(77, B(BuildingType.Shipyard), 1);

            // Mining, Metallurgy & Industry (78..87)
            Set(78, B(BuildingType.Smithy), 1);
            Set(79, B(BuildingType.CopperMine), 1);
            Set(80, B(BuildingType.IronMine), 1);
            Set(81, B(BuildingType.GoldSilverMine), 1);
            Set(82, B(BuildingType.ClayPit), 1);
            Set(83, B(BuildingType.Brickworks), 1);
            Set(84, B(BuildingType.SandQuarry), 1);
            Set(85, B(BuildingType.Glassworks), 1);
            Set(86, B(BuildingType.SteelMill), 1);
            Set(87, B(BuildingType.ConcretePlant), 1);

            // Technology Milestones (88..97)
            Set(88, maxTechs, 5);
            Set(89, maxTechs, 10);
            Set(90, maxTechs, 15);
            Set(91, maxTechs, 20);
            Set(92, maxTechs, 30);
            Set(93, maxTechs, 40);
            Set(94, maxTechs, 50);
            Set(95, maxTechs, 60);
            Set(96, hasIronTools ? 1 : 0, 1);
            Set(97, hasSkyscrapers ? 1 : 0, 1);

            // Economy, Stockpiles & Resources (98..107)
            Set(98, totalFood, 500);
            Set(99, totalFood, 2000);
            Set(100, totalWood, 100);
            Set(101, totalStone, 100);
            Set(102, totalBrick, 50);
            Set(103, totalGlass, 50);
            Set(104, totalSteel, 50);
            Set(105, totalConcrete, 50);
            Set(106, totalNails, 50);
            Set(107, totalMoney, 1000);

            // Trade, Exploration & Afterlife (108..113)
            Set(108, trades, 5);
            Set(109, trades, 20);
            Set(110, trades, 50);
            Set(111, explored, 15);
            Set(112, explored, 50);
            Set(113, judged, 10);

            // Stage 90: 18 Active Interactive God Missions (114..131)
            int prayersAnswered = 0;
            foreach (var s in _settlements.Settlements)
                if (s != null && !s.Erased) prayersAnswered += s.PrayersAnswered;
            int activeLaws = CommandmentsSystem90.Instance != null ? CommandmentsSystem90.Instance.ActiveRuleCount("human") : 0;
            var mp90 = VillageLife.Rocketry.MultiPlanetManager90.Instance;
            int spaceDone = (mp90 != null && (mp90.FirstMoonVisited90 || mp90.ColonizedSiblingCount > 0 || !mp90.IsOnHomePlanet)) ? 1 : 0;

            Set(114, _terrainEdits90, 3);
            Set(115, _forests90, 2);
            Set(116, _rains90, 2);
            Set(117, _marriages90, 2);
            Set(118, _festivals90, 2);
            Set(119, _gifts90, 3);
            Set(120, _heals90, 2);
            Set(121, _inspires90, 3);
            Set(122, prayersAnswered, 3);
            Set(123, prayersAnswered, 10);
            Set(124, activeLaws, 1);
            Set(125, _resurrects90, 1);
            Set(126, _wraths90, 1);
            Set(127, _climates90, 2);
            Set(128, _defends90, 1);
            Set(129, _godBuilds90, 3);
            Set(130, judged, 5);
            Set(131, spaceDone, 1);
        }

        void Set(int id, float current, float target)
        {
            _current[id] = current;
            _target[id] = target;
        }
    }
}
