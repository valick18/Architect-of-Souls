using System.Collections.Generic;
using VillageLife.Buildings;
using VillageLife.Jobs;
using VillageLife.Settlements;

namespace VillageLife.Technologies
{
    public enum TechId
    {
        Gathering, Fishing, StoneTools, Construction, Storage, Farming, Medicine, Cooking, Wells, Architecture,
        Hunting, Taming, Herding, Pottery, Weaving, Herbalism, Masonry, Bronze, Iron, Writing, Mathematics, Astronomy,
        Wheel, Irrigation, Defense,
        // Stage 8 (appended: saves store technologies as ints)
        Diplomacy, Law, Warfare, Fortification, Currency, Philosophy, Cartography,
        // Stage 18 (appended)
        Gardening, RiceFarming, Milling, Baking, Cheesemaking, Smoking, Preserving, Beekeeping, Floriculture,
        // Stage 21
        Viticulture, Winemaking, Waterwheel,
        // Stage 27
        Orchards,
        // Stage 41: new eras, poultry coops, warrior armor, castles and grand manors
        Poultry, Armorsmithing, Castlecraft, GrandArchitecture,
        // Stage 45: 21-tier residential architecture progression up to modern glass skyscrapers
        UrbanPlanning, RenaissanceArt, Classicism, Industrialization, Modernism, Skyscrapers,
        // Stage 46: era construction materials & industrial production chains
        Brickmaking, Glassmaking, Steelmaking, ConcreteTech,
        // Stage 48: shipbuilding & overseas colonization
        Shipbuilding
    }

    public sealed class TechDef
    {
        public TechId Id;
        public string Name;
        public string Description;
        /// <summary>Short list of gameplay effects shown in the tech panel.</summary>
        public string Effect;
        public float Cost;
        public TechId[] Requires;
        /// <summary>Depth in the tree (0 = no prerequisites). Filled lazily.</summary>
        public int Tier;
    }

    /// <summary>
    /// Technology tree (design doc section 11). Each settlement researches on its own: every adult adds a little
    /// knowledge per hour (more with intelligence), scholars studying by the fire add much more. Technologies
    /// speed up work, unlock buildings and animal work, reduce spoilage and danger.
    /// </summary>
    public static class TechTree
    {
        static readonly List<TechDef> All = new List<TechDef>();
        public static IReadOnlyList<TechDef> Defs { get { Ensure(); return All; } }

        static void Ensure()
        {
            if (All.Count > 0) return;
            Add(TechId.Gathering, "Збиральництво", "Плетені кошики.", "Збирання ягід +30%.", 20f);
            Add(TechId.Fishing, "Рибальство", "Сіті й гачки.", "Риболовля +35%.", 25f);
            Add(TechId.StoneTools, "Кам'яні знаряддя", "Сокири й скребла.", "Рубання дерев +35%, будівництво +15%.", 30f);
            Add(TechId.Construction, "Будівництво", "Каркаси й колоди.", "Будівництво +30%. Хатини можна перебудувати на дерев'яні будинки.", 45f, TechId.StoneTools);
            Add(TechId.Storage, "Комори", "Порядок у запасах.", "Відкриває склад: ближче носити.", 35f, TechId.Gathering);
            Add(TechId.Farming, "Землеробство", "Насіння й мотики.", "Відкриває поле: постійне джерело їжі біля села.", 60f, TechId.Gathering, TechId.Construction);
            Add(TechId.Medicine, "Цілительство", "Перші ліки.", "Хвороби рідші й легші, життя +10 років.", 50f, TechId.Gathering);
            Add(TechId.Cooking, "Кулінарія", "Вогнище й приправи.", "Їжа ситніша на 30%.", 40f, TechId.Fishing);
            Add(TechId.Wells, "Колодязі", "Копання вглиб.", "Відкриває колодязь: вода просто в селі.", 55f, TechId.Construction);
            Add(TechId.Architecture, "Архітектура", "Креслення на піску.", "Будівництво ще +25%.", 80f, TechId.Construction, TechId.Storage);

            Add(TechId.Hunting, "Полювання", "Списи, луки й пастки.", "Мисливці полюють на дичину, м'ясо йде в запаси.", 30f, TechId.StoneTools);
            Add(TechId.Taming, "Приручення тварин", "Терпіння й годування з руки.", "Можна приручати диких тварин. Відкриває загін для худоби.", 45f, TechId.Hunting);
            Add(TechId.Herding, "Скотарство", "Стада біля села.", "Пастухи пасуть худобу: молоко, яйця, вовна. Відкриває загін.", 70f, TechId.Taming, TechId.Farming);
            Add(TechId.Pottery, "Гончарство", "Глиняні горщики й глеки.", "Їжа псується вдвічі повільніше. Відкриває майстерню та комору.", 50f, TechId.Cooking);
            Add(TechId.Weaving, "Ткацтво", "Прядки й ткацькі верстати.", "Одяг з вовни: щастя щодня (більше, якщо є вовна). Відкриває майстерню.", 55f, TechId.Gathering, TechId.Taming);
            Add(TechId.Herbalism, "Травництво", "Знання цілющих трав.", "Хвороби ще рідші й легші, життя +5 років.", 60f, TechId.Medicine);
            Add(TechId.Masonry, "Кам'яна кладка", "Тесаний камінь і вапно.", "Кам'яні будинки (8 місць), вартова вежа, будівництво +10%.", 90f, TechId.Architecture);
            Add(TechId.Bronze, "Бронза", "Мідь і олово в горні.", "Уся робота +10%.", 110f, TechId.Masonry, TechId.Pottery);
            Add(TechId.Iron, "Залізо", "Залізні сокири й плуги.", "Уся робота ще +15%.", 160f, TechId.Bronze);
            Add(TechId.Writing, "Писемність", "Знаки на глиняних табличках.", "Дослідження +25%. Відкриває школу для дітей.", 85f, TechId.Pottery);
            Add(TechId.Mathematics, "Математика", "Рахунок і міри.", "Дослідження +15%.", 110f, TechId.Writing);
            Add(TechId.Astronomy, "Астрономія", "Календар за зорями.", "Дослідження ще +15%.", 140f, TechId.Mathematics);
            Add(TechId.Wheel, "Колесо", "Гончарний круг і візки.", "Будівлі потребують на 20% менше деревини, будівництво +10%.", 80f, TechId.Pottery, TechId.Construction);
            Add(TechId.Irrigation, "Зрошення", "Канави від колодязів до полів.", "Поля родять у півтора раза більше.", 90f, TechId.Farming, TechId.Wells);
            Add(TechId.Defense, "Оборона", "Частокіл і варта.", "Вовки нападають рідше. Відкриває вартову вежу.", 75f, TechId.Hunting, TechId.Construction);

            Add(TechId.Diplomacy, "Дипломатія", "Посли, дари й клятви.", "Можна укладати союзи, стосунки з сусідами покращуються щодня, війни рідше.", 95f, TechId.Writing);
            Add(TechId.Law, "Закони", "Звичаї, записані на табличках.", "Пакостей і крадіжок удвічі менше, зради викриваються швидше, рада карає винних.", 100f, TechId.Writing);
            Add(TechId.Warfare, "Військова справа", "Стрій, щити й бронзові списи.", "Військова сила ×1.3, менше втрат у битвах.", 120f, TechId.Bronze, TechId.Hunting);
            Add(TechId.Fortification, "Фортифікація", "Кам'яні мури й ворота.", "Захист у битвах ×1.4, набіги ворогів частіше відбиті.", 130f, TechId.Masonry, TechId.Defense);
            Add(TechId.Currency, "Гроші", "Мідні кружальця замість обміну.", "Каравани везуть у півтора раза більше, торгівля зближує народи.", 120f, TechId.Mathematics, TechId.Wheel);
            Add(TechId.Philosophy, "Філософія", "Суперечки мудреців про добро.", "Люди щасливіші й рідше зраджують, дослідження +10%.", 170f, TechId.Astronomy, TechId.Law);
            Add(TechId.Cartography, "Картографія", "Мапи земель і морів.", "Поселення помічають сусідів у 1.6 раза далі, переселенці йдуть далі.", 110f, TechId.Astronomy, TechId.Wheel);

            // Stage 18: crops, food crafts, bees
            Add(TechId.Gardening, "Городництво", "Грядки й підживлення.", "Відкриває поля картоплі, моркви, капусти, буряка й цибулі.", 45f, TechId.Farming);
            Add(TechId.RiceFarming, "Рисівництво", "Затоплені чеки.", "Відкриває рисові поля (тепло й волога, найкраще біля води).", 80f, TechId.Irrigation);
            Add(TechId.Milling, "Млинарство", "Жорна, вітер і вода.", "Відкриває млин: пшениця стає борошном.", 70f, TechId.Farming, TechId.Wheel);
            Add(TechId.Baking, "Хлібопечення", "Закваска й піч.", "Відкриває пекарню: з борошна печуть ситний хліб.", 60f, TechId.Milling, TechId.Cooking);
            Add(TechId.Cheesemaking, "Сироваріння", "Сичуг і пресування.", "Відкриває сироварню: молоко стає сиром і маслом, що довго зберігаються.", 65f, TechId.Herding);
            Add(TechId.Smoking, "Копчення", "Дим вільхи й солоний розсіл.", "Відкриває коптильню: м'ясо й риба зберігаються всю зиму.", 55f, TechId.Cooking, TechId.Hunting);
            Add(TechId.Preserving, "Заготівля", "Сушіння й варіння з медом.", "Відкриває комору-сушарню: сухофрукти й варення на зиму.", 60f, TechId.Pottery);
            Add(TechId.Floriculture, "Квітникарство", "Насіння лугових квітів.", "Квіткові поля: краса, щастя й корм для бджіл.", 35f, TechId.Gathering);
            Add(TechId.Beekeeping, "Бджільництво", "Вулики з колод і дим.", "Відкриває пасіку: мед, віск і запилення полів (+врожай).", 70f, TechId.Floriculture, TechId.Construction);

            Add(TechId.Viticulture, "Виноградарство", "Лоза на сонячних схилах.", "Відкриває виноградники (тепло й сухо — найкраще).", 70f, TechId.Gardening);
            Add(TechId.Winemaking, "Виноробство", "Чани, бочки й терпіння.", "Відкриває виноробню: з винограду роблять вино — найдорожчий товар.", 80f, TechId.Viticulture, TechId.Pottery);
            Add(TechId.Waterwheel, "Водяне колесо", "Сила річки на жорнах.", "Відкриває водяний млин біля води: меле швидше за вітряк.", 75f, TechId.Milling);

            Add(TechId.Orchards, "Садівництво", "Щеплення й догляд за деревами.", "Відкриває сади: люди висаджують яблуні, груші, вишні, сливи й горіхи, а ті щороку родять.", 55f, TechId.Gardening);   // Stage 27
            Add(TechId.Poultry, "Птахівництво", "Курники й гнізда для птиці.", "Відкриває курник: кури й качки живуть у курнику й дають більше яєць.", 45f, TechId.Taming);
            Add(TechId.Armorsmithing, "Ковальство обладунків", "Шоломи, лати й щити для війська.", "У кузнях і майстернях кують обладунки, які воїни носять у походах і битвах.", 140f, TechId.Iron, TechId.Warfare);
            Add(TechId.Castlecraft, "Замкове будівництво", "Кам'яні башти й цитадель князя.", "Відкриває замок для головної сім'ї (від 30 мешканців).", 190f, TechId.Fortification, TechId.Law);
            Add(TechId.GrandArchitecture, "Велична архітектура", "Двоповерхові садиби й висока культура.", "Кам'яні будинки можна покращити до садиб, жителі носять вишукане вбрання.", 230f, TechId.Castlecraft, TechId.Philosophy);
            // Stage 45: residential architecture progression (levels 5..21)
            Add(TechId.UrbanPlanning, "Містобудування", "Квартали, кам'яниці та купецькі особняки.", "Відкриває житло 5–7 рівнів: хата з верандою, кам'яниця, купецький особняк.", 260f, TechId.GrandArchitecture, TechId.Currency);
            Add(TechId.RenaissanceArt, "Ренесанс і Палаццо", "Шляхетні вілли, бароко й малі палаци.", "Відкриває житло 8–10 рівнів: шляхетська вілла, велика резиденція, барокова садиба.", 310f, TechId.UrbanPlanning, TechId.Astronomy);
            Add(TechId.Classicism, "Класицизм і цегла", "Портики, прибуткові доми й вікторіанський стиль.", "Відкриває житло 11–13 рівнів: класицистичний маєток, прибутковий дім, вікторіанський особняк.", 360f, TechId.RenaissanceArt, TechId.Mathematics);
            Add(TechId.Industrialization, "Індустріалізація", "Багатоповерхові цегляні будинки, модерн і арт-деко.", "Відкриває житло 14–16 рівнів: квартальний дім, модерн, арт-деко висотка.", 420f, TechId.Classicism, TechId.Iron);
            Add(TechId.Modernism, "Модернізм", "Бетон, скло, панорамні балкони й сучасні комплекси.", "Відкриває житло 17–18 рівнів: модерністський дім і сучасний житловий комплекс.", 490f, TechId.Industrialization);
            Add(TechId.Skyscrapers, "Еко-архітектура і хмарочоси", "Вертикальні сади та скляні хмарочоси-резиденції.", "Відкриває житло 19–21 рівнів: еко-вежа, панорамна резиденція, скляний хмарочос.", 580f, TechId.Modernism);
            // Stage 46: era construction material chains (Clay->Brick, Sand->Glass, Steel, Concrete)
            Add(TechId.Brickmaking, "Цегельне виробництво", "Видобуток глини та випалювання цегли в печах.", "Відкриває глиняний кар'єр і цегельню. Цегла потрібна для будинків 5+ рівнів.", 105f, TechId.Masonry, TechId.Pottery);
            Add(TechId.Glassmaking, "Скловаріння", "Добування кварцового піску й плавлення прозорого скла.", "Відкриває піщаний кар'єр і склозавод. Скло потрібне для сучасніших будинків і вітражів.", 150f, TechId.Brickmaking, TechId.Bronze);
            Add(TechId.Steelmaking, "Сталеваріння", "Доменні печі та виплавка міцних сталевих балок.", "Відкриває сталеварню. Сталь потрібна для висоток і хмарочосів.", 340f, TechId.Iron, TechId.Classicism);
            Add(TechId.ConcreteTech, "Виробництво бетону", "Змішування каменю, піску й глини у монолітний бетон.", "Відкриває бетонний завод. Бетон потрібен для модерністських будинків і хмарочосів.", 440f, TechId.Industrialization, TechId.Brickmaking);
            Add(TechId.Shipbuilding, "Кораблебудівництво", "Верфі, вітрильні судна й морські експедиції.", "Відкриває верф на березі: люди будують кораблі, пливуть морями й засновують нові заморські поселення.", 175f, TechId.Cartography, TechId.Construction);

            foreach (var d in All) d.Tier = TierOf(d, 0);
        }

        /// <summary>Civilization era of a settlement (0 Stone Age .. 7 Modern Skyscraper Era).</summary>
        public static int EraOf(SettlementData s)
        {
            if (s == null || s.Techs == null) return 0;
            int n = s.Techs.Count;
            if (Has(s, TechId.Skyscrapers) || Has(s, TechId.Modernism)) return 7;
            if (Has(s, TechId.Industrialization)) return 6;
            if (Has(s, TechId.Classicism) || Has(s, TechId.RenaissanceArt)) return 5;
            if (Has(s, TechId.GrandArchitecture) || n >= 38) return 4;
            if (Has(s, TechId.Castlecraft) || Has(s, TechId.Iron) || n >= 26) return 3;
            if (Has(s, TechId.Bronze) || Has(s, TechId.Masonry) || n >= 15) return 2;
            if (Has(s, TechId.Construction) || Has(s, TechId.Farming) || n >= 5) return 1;
            return 0;
        }

        public static string EraName(int era)
        {
            switch (era)
            {
                case 0: return "Кам'яна доба";
                case 1: return "Раннє поселення";
                case 2: return "Бронзова доба";
                case 3: return "Середньовіччя";
                case 4: return "Епоха Князівства";
                case 5: return "Ренесанс і Просвітництво";
                case 6: return "Індустріальна доба";
                default: return "Сучасна епоха";
            }
        }

        static void Add(TechId id, string name, string desc, string effect, float cost, params TechId[] requires) =>
            All.Add(new TechDef { Id = id, Name = name, Description = desc, Effect = effect, Cost = cost, Requires = requires });

        static int TierOf(TechDef d, int guard)
        {
            if (d.Requires == null || d.Requires.Length == 0 || guard > 30) return 0;
            int t = 0;
            foreach (var r in d.Requires)
            {
                TechDef rd = null;
                foreach (var x in All) if (x.Id == r) { rd = x; break; }
                if (rd != null) t = System.Math.Max(t, TierOf(rd, guard + 1) + 1);
            }
            return t;
        }

        public static int MaxTier
        {
            get
            {
                Ensure();
                int m = 0;
                foreach (var d in All) if (d.Tier > m) m = d.Tier;
                return m;
            }
        }

        public static TechDef Get(TechId id)
        {
            Ensure();
            foreach (var d in All) if (d.Id == id) return d;
            return null;
        }

        public static bool Has(SettlementData s, TechId id) => s != null && s.Techs.Contains((int)id);

        public static bool Available(SettlementData s, TechId id)
        {
            if (Has(s, id)) return false;
            var d = Get(id);
            if (d == null) return false;
            foreach (var r in d.Requires) if (!Has(s, r)) return false;
            return true;
        }

        public static TechDef Cheapest(SettlementData s)
        {
            TechDef best = null;
            foreach (var d in Defs)
                if (Available(s, d.Id) && (best == null || d.Cost < best.Cost)) best = d;
            return best;
        }

        /// <summary>True when the settlement has a finished building of this type.</summary>
        public static bool HasBuilding(SettlementData s, BuildingType type)
        {
            if (s == null) return false;
            foreach (var b in s.Buildings) if (b.Type == type && b.Usable) return true;
            return false;
        }

        public static float WorkBonus(SettlementData s, SkillType skill)
        {
            float k = 1f;
            switch (skill)
            {
                case SkillType.Gathering:
                    if (Has(s, TechId.Gathering)) k *= 1.3f;
                    if (s != null && s.Path == (int)CivPath.Agrarian) k *= 1.15f;
                    break;
                case SkillType.Fishing: if (Has(s, TechId.Fishing)) k *= 1.35f; break;
                case SkillType.Woodcutting: if (Has(s, TechId.StoneTools)) k *= 1.35f; break;
                case SkillType.Building:
                    if (Has(s, TechId.StoneTools)) k *= 1.15f;
                    if (Has(s, TechId.Construction)) k *= 1.3f;
                    if (Has(s, TechId.Architecture)) k *= 1.25f;
                    if (Has(s, TechId.Masonry)) k *= 1.1f;
                    if (Has(s, TechId.Wheel)) k *= 1.1f;
                    break;
            }
            k *= GeneralWorkBonus(s);
            return k;
        }

        /// <summary>Bonus for every kind of work (bronze, iron, a finished workshop). Use for hunting/herding too.</summary>
        public static float GeneralWorkBonus(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Bronze)) k *= 1.1f;
            if (Has(s, TechId.Iron)) k *= 1.15f;
            if (HasBuilding(s, BuildingType.Workshop)) k *= 1.1f;
            if (HasBuilding(s, BuildingType.Smithy)) k *= 1.08f;   // Stage 13: better tools from the smithy
            return k;
        }

        public static float FoodBonus(SettlementData s) => Has(s, TechId.Cooking) ? 1.3f : 1f;

        public static float MedicineFactor(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Medicine)) k *= 0.4f;
            if (Has(s, TechId.Herbalism)) k *= 0.6f;
            return k;
        }

        public static float LifespanBonus(SettlementData s) =>
            (Has(s, TechId.Medicine) ? 10f : 0f) + (Has(s, TechId.Herbalism) ? 5f : 0f);

        /// <summary>Multiplier for food spoilage (1 = normal). Pottery 0.5, a finished granary another 0.6.</summary>
        public static float FoodDecayFactor(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Pottery)) k *= 0.5f;
            if (HasBuilding(s, BuildingType.Granary)) k *= 0.6f;
            return k;
        }

        /// <summary>Multiplier for all knowledge gained (writing, mathematics, astronomy).</summary>
        public static float ResearchBonus(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Writing)) k *= 1.25f;
            if (Has(s, TechId.Mathematics)) k *= 1.15f;
            if (Has(s, TechId.Astronomy)) k *= 1.15f;
            if (Has(s, TechId.Philosophy)) k *= 1.1f;
            if (s != null && s.Path == (int)CivPath.Science) k *= 1.2f;
            return k;
        }

        /// <summary>Chance multiplier for wolf / predator raids (1 = normal). Defense 0.6, finished watchtower 0.6.</summary>
        public static float DefenseFactor(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Defense)) k *= 0.6f;
            if (HasBuilding(s, BuildingType.Watchtower)) k *= 0.6f;
            return k;
        }

        /// <summary>Multiplier for building wood cost (wheel: -20%).</summary>
        public static float BuildCostFactor(SettlementData s) => Has(s, TechId.Wheel) ? 0.8f : 1f;

        /// <summary>Multiplier for farm field yield / regrowth (irrigation: x1.5).</summary>
        public static float FarmYieldFactor(SettlementData s) =>
            (Has(s, TechId.Irrigation) ? 1.5f : 1f) * (s != null && s.Path == (int)CivPath.Agrarian ? 1.15f : 1f);

        // ---------- Stage 8: war, society and diplomacy factors ----------

        /// <summary>Attack strength multiplier: bronze, iron, warfare, the military path.</summary>
        public static float MilitaryFactor(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Hunting)) k *= 1.1f;
            if (Has(s, TechId.Bronze)) k *= 1.15f;
            if (Has(s, TechId.Iron)) k *= 1.25f;
            if (Has(s, TechId.Warfare)) k *= 1.3f;
            if (s != null && s.Path == (int)CivPath.Military) k *= 1.25f;
            return k;
        }

        /// <summary>Defence multiplier at home: defense, watchtower, fortification.</summary>
        public static float FortifyFactor(SettlementData s)
        {
            float k = 1.15f; // home advantage
            if (Has(s, TechId.Defense)) k *= 1.15f;
            if (HasBuilding(s, BuildingType.Watchtower)) k *= 1.2f;
            if (Has(s, TechId.Fortification)) k *= 1.4f;
            return k;
        }

        /// <summary>Multiplier for pranks, thefts and brawls (laws halve them, philosophy calms people).</summary>
        public static float CrimeFactor(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Law)) k *= 0.5f;
            if (Has(s, TechId.Philosophy)) k *= 0.8f;
            return k;
        }

        /// <summary>Multiplier for the chance to start an affair / betray (philosophy and the faith path lower it).</summary>
        public static float BetrayalFactor(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Philosophy)) k *= 0.7f;
            if (s != null && s.Path == (int)CivPath.Faith) k *= 0.7f;
            return k;
        }

        public static float ContactRangeFactor(SettlementData s) => Has(s, TechId.Cartography) ? 1.6f : 1f;

        public static float CaravanLoadFactor(SettlementData s) =>
            (Has(s, TechId.Currency) ? 1.5f : 1f) * (s != null && s.Path == (int)CivPath.Trade ? 1.3f : 1f);

        public static bool CanAlly(SettlementData s) => Has(s, TechId.Diplomacy);

        /// <summary>Daily happiness bonus from clothes (weaving); larger when wool is available.</summary>
        public static float ClothingHappiness(SettlementData s, bool hasWool) => !Has(s, TechId.Weaving) ? 0f : hasWool ? 6f : 2f;

        public static bool CanHunt(SettlementData s) => Has(s, TechId.Hunting);
        public static bool CanTame(SettlementData s) => Has(s, TechId.Taming);
        public static bool CanHerd(SettlementData s) => Has(s, TechId.Herding);
    }
}
