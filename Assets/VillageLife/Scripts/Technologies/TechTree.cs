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
        Shipbuilding,
        // Stage 67: horse taming/riding and horse-drawn caravan carts
        HorseRiding, Carts,
        // Stage 68: Physics, Chemistry & Winter Greenhouses
        Physics, Chemistry, Greenhouses,
        // Stage 68 (report 230204): Era night lighting (Torches -> Oil Lamps -> Electric Flashlights)
        Torches, OilLamps, Flashlights,
        // Stage 69: Historical metal mining (Copper, Iron, Gold & Silver) and Iron Tools & Nails
        CopperMining, IronMining, PreciousMining, IronTools,
        // Stage 70: Ceramics (early clay era) & Glassware (glass era) with gameplay buffs
        Ceramics, Glassware,
        // Stage 71 (report 161824): Fertilizer, Fountains (cultural), Gunpowder & Fireworks
        Fertilizer, Fountains, Gunpowder, Fireworks,
        // Stage 74 (report 223323): Rocketry, Spaceport & Lunar Dome Colonization (final tier!)
        Rocketry,
        // Stage 74 (report 004544): Era-placed Hemp, Brewing, Tobacco, Distillation & Modern Batteries!
        HempCultivation, Brewing, TobaccoCultivation, Distillation, Batteries,
        // Stage 74 (report 142301): Engines, Helicopters & Flying Cars with Landing Pads!
        Engines, Helicopters, FlyingCars,
        // Stage 74 (report 165420): Dedicated Tech Tree nodes raising settlement population cap (30 -> 60 -> 100 -> 200)
        SettlementExpansion60, UrbanDistricts100, Metropolis200,
        // Stage 76: Regular Automobiles & 2-lane highways + Modern Firearms & Nuclear Weapons
        Automobiles, Revolvers, Grenades, Pistols, AssaultRifles, NuclearWeapons,
        // Stage 78: City Electricity (Wind/Thermal -> Solar/Nuclear) & Night Street/Window Lighting
        Electricity, SolarNuclearPower,
        // Stage 88: Music & Era Musical Instruments (Flute/Drum -> Lute -> Violin)
        Music,
        // Stage 88: Interplanetary Colonization & 4-Stage Terraforming of Solar System Planets
        InterplanetaryFlight, AtmosphericEngineering, HydrosphereTerraforming, BiosphereGenesis,
        // Stage 89: Planetary Life-Support & Terraforming Generators (Oxygen, Water, Magnetosphere, Climate, Soil, Deep Drilling)
        OxygenGenerator, WaterGenerator, MagnetosphereShield, ClimateRegulator, SoilBioengineering, DeepCoreExtractor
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
            // === 1. Кам'яна доба (Палеоліт / Мезоліт) ===
            Add(TechId.Gathering, "Збиральництво", "Плетені кошики та знання їстівних рослин.", "Збирання ягід +30%.", 20f);
            Add(TechId.Fishing, "Рибальство", "Сіті, гарпуни й кістяні гачки.", "Риболовля +35%.", 25f);
            Add(TechId.StoneTools, "Кам'яні знаряддя", "Крем'яні сокири, ножі й скребла.", "Рубання дерев +35%, будівництво +15%.", 30f);
            Add(TechId.Torches, "Смолоскипи", "Обмотані смолою гілки для нічних доріг.", "Уночі мешканці ходять зі смолоскипами, освітлюючи шлях навколо себе.", 25f, TechId.StoneTools);
            Add(TechId.Hunting, "Полювання", "Списи, луки й пастки.", "Мисливці полюють на дичину, м'ясо йде в запаси.", 30f, TechId.StoneTools);
            Add(TechId.Cooking, "Кулінарія", "Приготування їжі на вогнищі й перші приправи.", "Їжа ситніша на 30%.", 35f, TechId.Gathering);
            Add(TechId.Storage, "Комори", "Порядок і зберігання запасів.", "Відкриває склад: ближче носити.", 35f, TechId.Gathering);
            Add(TechId.Herbalism, "Травництво", "Народні знання цілющих трав і коріння.", "Хвороби рідші й легші, життя +5 років.", 40f, TechId.Gathering);
            Add(TechId.Construction, "Будівництво", "Дерев'яні каркаси й колоди.", "Будівництво +30%. Хатини можна перебудувати на дерев'яні будинки.", 45f, TechId.StoneTools);

            // === 2. Неоліт (Раннє землеробство й ремесла) ===
            Add(TechId.Farming, "Землеробство", "Насіння, мотики й перші поля.", "Відкриває поле: постійне джерело їжі біля села.", 55f, TechId.Gathering, TechId.StoneTools);
            Add(TechId.Taming, "Приручення тварин", "Терпіння й годування з руки.", "Можна приручати диких тварин. Відкриває загін для худоби.", 45f, TechId.Hunting);
            Add(TechId.Pottery, "Гончарство", "Глиняні горщики, глеки й печі для випалу.", "Їжа псується вдвічі повільніше. Відкриває майстерню та комору.", 50f, TechId.Cooking);
            Add(TechId.Ceramics, "Кераміка", "Випалений глиняний посуд, черепиця та міцні амфори.", "Їжа псується ще на 20% повільніше, швидкість будівництва +8%.", 58f, TechId.Pottery);
            Add(TechId.Music, "Музика та інструменти", "Сопілки, бубни, кобзи-лютні та скрипки — живі мелодії біля вогнища й корчми.", "Мешканці грають на музичних інструментах своєї епохи й влаштовують концерти. Щастя +6 щодня.", 55f, TechId.Pottery);
            Add(TechId.Wells, "Колодязі", "Копання криниць до ґрунтових вод.", "Відкриває колодязь: вода просто в селі.", 55f, TechId.Construction);
            Add(TechId.Medicine, "Цілительство", "Системні ліки, перев'язки й догляд за хворими.", "Хвороби ще рідші й легші, життя +10 років.", 60f, TechId.Herbalism);
            Add(TechId.Smoking, "Копчення", "Дим вільхи й солоний розсіл.", "Відкриває коптильню: м'ясо й риба зберігаються всю зиму.", 55f, TechId.Cooking, TechId.Hunting);
            Add(TechId.Gardening, "Городництво", "Грядки й підживлення ґрунту.", "Відкриває поля картоплі, моркви, капусти, буряка й цибулі.", 50f, TechId.Farming);
            Add(TechId.Defense, "Оборона", "Частокіл і варта.", "Вовки нападають рідше. Відкриває вартову вежу.", 70f, TechId.Hunting, TechId.Construction);
            Add(TechId.Architecture, "Архітектура", "Креслення, опори й просторові плани.", "Будівництво ще +25%.", 75f, TechId.Construction, TechId.Storage);

            Add(TechId.Herding, "Скотарство", "Стада біля села.", "Пастухи пасуть худобу: молоко, яйця, вовна. Відкриває загін.", 65f, TechId.Taming, TechId.Farming);
            Add(TechId.Poultry, "Птахівництво", "Курники й гнізда для птиці.", "Відкриває курник: кури й качки живуть у курнику й дають більше яєць.", 45f, TechId.Taming);
            Add(TechId.Weaving, "Ткацтво", "Прядки й ткацькі верстати.", "Одяг з вовни: щастя щодня (більше, якщо є вовна). Відкриває майстерню.", 55f, TechId.Gathering, TechId.Taming);
            Add(TechId.HorseRiding, "Приручення коней і верхова їзда", "Сідла, вуздечки й навчання їзді верхи.", "Мешканці та воїни їздять верхи на конях: +65% швидкості пересування в дорозі та походах.", 70f, TechId.Taming);
            Add(TechId.Floriculture, "Квітникарство", "Культивування лугових квітів.", "Квіткові поля: краса, щастя й корм для бджіл.", 45f, TechId.Gardening);
            Add(TechId.Orchards, "Садівництво", "Щеплення й догляд за плодовими деревами.", "Відкриває сади: люди висаджують яблуні, груші, вишні, сливи й горіхи.", 55f, TechId.Gardening);
            Add(TechId.Viticulture, "Виноградарство", "Лоза на сонячних схилах.", "Відкриває виноградники (тепло й сухо — найкраще).", 65f, TechId.Gardening);
            Add(TechId.Preserving, "Заготівля", "Сушіння й варіння з медом у горщиках.", "Відкриває комору-сушарню: сухофрукти й варення на зиму.", 60f, TechId.Pottery);
            Add(TechId.Cheesemaking, "Сироваріння", "Сичуг і пресування молока.", "Відкриває сироварню: молоко стає сиром і маслом, що довго зберігаються.", 65f, TechId.Herding);
            Add(TechId.Beekeeping, "Бджільництво", "Вулики з колод і дим.", "Відкриває пасіку: мед, віск і запилення полів (+врожай).", 70f, TechId.Floriculture, TechId.Construction);

            // === 3. Мідна та Бронзова доба (Металургія, писемність, колесо) ===
            Add(TechId.CopperMining, "Видобуток міді", "Перші рудні штольні й виплавка мідної руди.", "Відкриває Мідну шахту: мешканці видобувають мідь для сплавів, дахів і монет.", 65f, TechId.StoneTools, TechId.Pottery);
            Add(TechId.Wheel, "Колесо", "Гончарний круг і дерев'яні колеса.", "Будівлі потребують на 20% менше деревини, будівництво +10%.", 75f, TechId.Pottery, TechId.Construction);
            Add(TechId.Writing, "Писемність", "Знаки на глиняних табличках для обліку запасів.", "Дослідження +25%. Відкриває школу для дітей.", 80f, TechId.Pottery, TechId.Storage);
            Add(TechId.Brickmaking, "Цегельне виробництво", "Видобуток глини та випалювання цегли в печах.", "Відкриває глиняний кар'єр і цегельню. Цегла потрібна для будинків 5+ рівнів.", 85f, TechId.Pottery, TechId.Construction);
            Add(TechId.Irrigation, "Зрошення", "Канави від колодязів до полів.", "Поля родять у півтора раза більше.", 85f, TechId.Farming, TechId.Wells);
            Add(TechId.Fertilizer, "Добрива для полів", "Компост, зола й гній для збагачення родючості ґрунту.", "Поля та городи родять ще на 30% рясніше.", 90f, TechId.Farming, TechId.Herding);
            Add(TechId.RiceFarming, "Рисівництво", "Затоплені чеки.", "Відкриває рисові поля (тепло й волога, найкраще біля води).", 80f, TechId.Irrigation);
            Add(TechId.Milling, "Млинарство", "Жорна й вітряки.", "Відкриває млин: пшениця стає борошном.", 75f, TechId.Farming, TechId.Wheel);
            Add(TechId.Baking, "Хлібопечення", "Закваска й піч.", "Відкриває пекарню: з борошна печуть ситний хліб.", 65f, TechId.Milling, TechId.Cooking);
            Add(TechId.Winemaking, "Виноробство", "Чани, бочки й бродіння.", "Відкриває виноробню: з винограду роблять вино — найдорожчий товар.", 80f, TechId.Viticulture, TechId.Pottery);
            Add(TechId.HempCultivation, "Вирощування коноплі", "Волокниста технічна культура для канатів, тканин і паперу.", "Поселення вирощує коноплю для міцних канатів і полотна.", 78f, TechId.Farming, TechId.Weaving);
            Add(TechId.Brewing, "Пивоваріння", "Солод, хміль і хмільне пиво в корчмах.", "Поселення варить пиво; у частини мешканців може з'явитися звичка до алкоголю (знижує здоров'я й тривалість життя).", 82f, TechId.Farming, TechId.Pottery);
            Add(TechId.TobaccoCultivation, "Вирощування тютюну", "Сушіння тютюнового листя та виготовлення сигарет.", "У поселенні з'являються тютюн і сигарети; окремі мешканці можуть починати або кидати курити (знижує здоров'я й тривалість життя).", 185f, TechId.Farming, TechId.Shipbuilding);
            Add(TechId.Carts, "Вози й тележки", "Упряж і дерев'яні вози, запряжені кіньми.", "Каравани прикріплюють вози до коней: +45% швидкості караванів і +50% вантажопідйомності.", 95f, TechId.HorseRiding, TechId.Wheel);

            Add(TechId.Bronze, "Бронза", "Сплав міді й олова в горні.", "Уся робота +10%. Відкриває кузню й бронзову зброю.", 95f, TechId.CopperMining, TechId.Pottery);
            Add(TechId.SettlementExpansion60, "Розширення селища", "Планування вулиць, додаткові ділянки й спільне управління для зростаючого поселення.", "Підвищує максимальне населення поселення з 30 до 60 мешканців.", 85f, TechId.Construction, TechId.Farming);
            Add(TechId.Masonry, "Кам'яна кладка", "Тесаний металевим зубилом камінь і вапно.", "Кам'яні будинки, вартова вежа, будівництво +10%.", 95f, TechId.Architecture, TechId.CopperMining);
            Add(TechId.Warfare, "Військова справа", "Стрій, щити й бронзові списи.", "Військова сила ×1.3, менше втрат у битвах.", 115f, TechId.Bronze, TechId.Hunting);
            Add(TechId.Fortification, "Фортифікація", "Кам'яні мури й ворота.", "Захист у битвах ×1.4, набіги ворогів частіше відбиті.", 125f, TechId.Masonry, TechId.Defense);
            Add(TechId.Diplomacy, "Дипломатія", "Посли, дари й клятви.", "Можна укладати союзи, стосунки з сусідами покращуються щодня, війни рідше.", 95f, TechId.Writing);
            Add(TechId.Law, "Закони", "Звичаї, записані на табличках.", "Пакостей і крадіжок удвічі менше, зради викриваються швидше, рада карає винних.", 100f, TechId.Writing);
            Add(TechId.Mathematics, "Математика", "Рахунок, геометрія й міри.", "Дослідження +15%.", 105f, TechId.Writing);
            Add(TechId.Glassmaking, "Скловаріння", "Добування кварцового піску й плавлення прозорого скла.", "Відкриває піщаний кар'єр і склозавод. Скло потрібне для сучасніших будинків і ламп.", 135f, TechId.Pottery, TechId.Bronze);
            Add(TechId.PreciousMining, "Видобуток золота і срібла", "Глибокі жили благородних металів.", "Відкриває Золото-срібну шахту: мешканці видобувають срібло й золото для монет і скарбниці.", 125f, TechId.CopperMining, TechId.Masonry);

            // === 4. Залізна доба та Античність ===
            Add(TechId.IronMining, "Видобуток заліза", "Пошук і видобуток залізної руди у шахтах.", "Відкриває Залізну шахту: видобуток заліза для інструментів, цвяхів, зброї та сталі.", 130f, TechId.Bronze, TechId.Masonry);
            Add(TechId.Iron, "Виплавка заліза", "Сиродутні горни й кування міцного заліза.", "Уся робота +15%, залізна зброя й міцніші конструкції.", 155f, TechId.IronMining);
            Add(TechId.IronTools, "Залізні інструменти та цвяхи", "Залізні сокири, молоти, пилки й ковані цвяхи.", "У кузні кують цвяхи із заліза для будівництва будинків. Уся праця +12%, будівництво +15%.", 170f, TechId.Iron);
            Add(TechId.Currency, "Гроші та карбування", "Карбування монет із міді, срібла й золота.", "Відкриває Монетний двір: карбує монети з металів. Каравани везуть у 1.5 раза більше.", 135f, TechId.PreciousMining, TechId.Mathematics);
            Add(TechId.Astronomy, "Астрономія", "Календар і навігація за зорями.", "Дослідження ще +15%.", 135f, TechId.Mathematics);
            Add(TechId.Philosophy, "Філософія", "Суперечки мудреців про добро й устрій світу.", "Люди щасливіші й рідше зраджують, дослідження +10%.", 145f, TechId.Writing, TechId.Law);
            Add(TechId.Fountains, "Фонтани", "Культурна архітектура водограїв і кам'яних басейнів на площах.", "Культура та щоденне щастя мешканців +4, прохолода влітку.", 140f, TechId.Masonry, TechId.Wells, TechId.Architecture);
            Add(TechId.Waterwheel, "Водяне колесо", "Сила річки на жорнах і механізмах.", "Відкриває водяний млин біля води: меле швидше за вітряк.", 125f, TechId.Milling, TechId.Iron);
            Add(TechId.Cartography, "Картографія", "Мапи земель і морів за зорями.", "Поселення помічають сусідів у 1.6 раза далі, переселенці йдуть далі.", 130f, TechId.Astronomy, TechId.Writing);
            Add(TechId.OilLamps, "Масляні лампи", "Скляні ліхтарі з ґнотом і олією.", "Уночі мешканці носять теплі лампи, що світять яскравіше й далі за смолоскипи.", 155f, TechId.Glassmaking, TechId.Torches);
            Add(TechId.Glassware, "Скляний посуд", "Глечики, келихи, пляшки й столовий посуд зі скла.", "Їжа ситніша ще на 15%, дослідження +10%.", 165f, TechId.Glassmaking, TechId.Ceramics);

            // === 5. Середньовіччя та Епоха Князівства ===
            Add(TechId.Armorsmithing, "Ковальство обладунків", "Шоломи, лати й щити для війська.", "У кузнях кують обладунки із заліза, які воїни носять у походах і битвах.", 175f, TechId.IronTools, TechId.Warfare);
            Add(TechId.Shipbuilding, "Кораблебудівництво", "Верфі, міцні корпуси на залізних цвяхах і вітрила.", "Відкриває верф на березі: люди будують кораблі й засновують заморські поселення.", 180f, TechId.Cartography, TechId.IronTools);
            Add(TechId.Castlecraft, "Замкове будівництво", "Кам'яні башти й цитадель правителя.", "Відкриває замок для головної сім'ї (від 30 мешканців).", 200f, TechId.Fortification, TechId.Law, TechId.IronTools);
            Add(TechId.UrbanDistricts100, "Міські квартали", "Упорядковані райони, водогін і міське самоврядування.", "Підвищує максимальне населення поселення з 60 до 100 мешканців.", 195f, TechId.SettlementExpansion60, TechId.Masonry);
            Add(TechId.Greenhouses, "Теплиці", "Скляні оранжереї для вирощування овочів у будь-яку пору.", "Відкриває Теплицю: вирощує свіжу їжу цілий рік, навіть лютої зими.", 205f, TechId.Glassmaking, TechId.Gardening, TechId.Architecture);
            Add(TechId.GrandArchitecture, "Велична архітектура", "Двоповерхові садиби й висока культура.", "Кам'яні будинки можна покращити до садиб, жителі носять вишукане вбрання.", 230f, TechId.Castlecraft, TechId.Philosophy, TechId.Brickmaking);

            // === 6. Ренесанс, Просвітництво і Наукова революція ===
            Add(TechId.UrbanPlanning, "Містобудування", "Квартали, кам'яниці та купецькі особняки.", "Відкриває житло 5–7 рівнів: хата з верандою, кам'яниця, купецький особняк.", 260f, TechId.GrandArchitecture, TechId.Currency);
            Add(TechId.Physics, "Фізика", "Закони руху, оптики, механіки й енергії.", "Дослідження +15%, виробництво й будівництво +15%.", 265f, TechId.Mathematics, TechId.Astronomy, TechId.Philosophy);
            Add(TechId.Chemistry, "Хімія", "Речовини, добрива, ліки й промислові сплави.", "Здоров'я мешканців і врожайність +15%, відкриває шлях до пороху, сталі й бетону.", 275f, TechId.Medicine, TechId.Glassmaking, TechId.Iron);
            Add(TechId.Gunpowder, "Порох", "Суміш селітри, сірки й деревного вугілля.", "Військова сила армії ×1.35, відкриває шлях до феєрверків.", 295f, TechId.Chemistry, TechId.Warfare);
            Add(TechId.Distillation, "Дистиляція і горілка", "Перегінні куби та міцні спиртні напої.", "Відкриває виробництво горілки та міцного алкоголю; надмірне вживання шкодить здоров'ю, скорочує тривалість життя і загрожує нещасними випадками.", 290f, TechId.Winemaking, TechId.Brewing, TechId.Chemistry);
            Add(TechId.RenaissanceArt, "Ренесанс і Палаццо", "Шляхетні вілли, бароко й малі палаци.", "Відкриває житло 8–10 рівнів: шляхетська вілла, велика резиденція, барокова садиба.", 305f, TechId.UrbanPlanning, TechId.Astronomy);
            Add(TechId.Fireworks, "Феєрверки", "Святкові вогняні салюти й піротехнічні вистави в нічному небі.", "Щастя мешканців під час свят і в будні +6, висока культура поселення.", 325f, TechId.Gunpowder, TechId.RenaissanceArt);
            Add(TechId.Classicism, "Класицизм і цегла", "Портики, прибуткові доми й вікторіанський стиль.", "Відкриває житло 11–13 рівнів: класицистичний маєток, прибутковий дім, вікторіанський особняк.", 355f, TechId.RenaissanceArt, TechId.Mathematics);

            // === 7. Індустріальна та Сучасна епоха ===
            Add(TechId.Steelmaking, "Сталеваріння", "Доменні печі та виплавка міцної сталі із заліза.", "Відкриває сталеварню. Сталь потрібна для індустріальних висоток і хмарочосів.", 340f, TechId.IronTools, TechId.Chemistry);
            Add(TechId.Industrialization, "Індустріалізація", "Парові машини, багатоповерхові цегляні будинки й арт-деко.", "Відкриває житло 14–16 рівнів: квартальний дім, модерн, арт-деко висотка.", 415f, TechId.Classicism, TechId.Steelmaking, TechId.Physics);
            Add(TechId.Metropolis200, "Мегаполіс", "Сучасна інфраструктура, багатоповерхові мікрорайони й логістика великого міста.", "Підвищує максимальне населення поселення зі 100 до 200 мешканців.", 360f, TechId.UrbanDistricts100, TechId.UrbanPlanning);
            Add(TechId.Batteries, "Акумулятори", "Хімічні елементи живлення та промислові акумулятори.", "Відкриває Завод акумуляторів. Акумулятори живлять електричні ліхтарики, транспорт та космічні ракети!", 425f, TechId.Industrialization, TechId.Physics, TechId.Chemistry);
            Add(TechId.Electricity, "Електроенергія", "Генератори, вітряки, ТЕС та міські електромережі.", "Міста будують Електростанцію: вночі загоряються вікна й вуличні ліхтарі, а виробництво прискорюється на +20%!", 445f, TechId.Industrialization, TechId.Physics, TechId.CopperMining);
            Add(TechId.SolarNuclearPower, "Сонячна та Атомна енергетика", "Сонячні електростанції та мирні атомні реактори.", "Модернізує Електростанцію в Сонячно-атомний комплекс: чиста енергія, яскраві нічні мегаполіси та +35% виробництва!", 610f, TechId.Electricity, TechId.Modernism, TechId.Batteries);
            Add(TechId.Engines, "Двигуни", "Двигуни внутрішнього згоряння й реактивні турбіни.", "Відкриває шлях до авіації, вертольотів та літаючих машин.", 435f, TechId.Industrialization, TechId.Steelmaking, TechId.Chemistry);
            // Stage 82: TechId.Automobiles (ground cars & highways) removed per user request (enum value kept reserved for 100% save compatibility).
            Add(TechId.Revolvers, "Револьвери", "Нарізний ствол і барабанний механізм для швидкої стрільби.", "Воїни отримують револьвери: дальній бій, військова сила ×1.5, доступні у Вселенні.", 370f, TechId.Gunpowder, TechId.Steelmaking);
            Add(TechId.Grenades, "Гранати", "Ручні осколкові гранати з хімічним запалом.", "Воїни кидають гранати по дузі (вибух по площі, пробиває укріплення), доступні у Вселенні.", 420f, TechId.Gunpowder, TechId.Chemistry, TechId.Steelmaking);
            Add(TechId.Pistols, "Пістолети", "Напівавтоматичні пістолети з магазинним живленням.", "Швидша стрільба й перезарядка, військова сила ×1.7, доступні у Вселенні.", 430f, TechId.Revolvers, TechId.Industrialization);
            Add(TechId.Flashlights, "Ліхтарики", "Електричні ручні ліхтарі на акумуляторах сучасної епохи.", "Уночі мешканці освітлюють дорогу яскравим променем ліхтарика (використовує акумулятори).", 450f, TechId.Batteries, TechId.OilLamps);
            Add(TechId.ConcreteTech, "Виробництво бетону", "Портландцемент: змішування каменю, піску й глини у монолітний бетон.", "Відкриває бетонний завод. Бетон потрібен для модерністських будинків, доріг і хмарочосів.", 440f, TechId.Industrialization, TechId.Chemistry, TechId.Brickmaking);
            Add(TechId.Modernism, "Модернізм", "Бетон, скло, панорамні балкони й сучасні комплекси.", "Відкриває житло 17–18 рівнів, перебудову замків на Парламент і посаду Президента.", 490f, TechId.Industrialization, TechId.ConcreteTech, TechId.Steelmaking);
            Add(TechId.AssaultRifles, "Автомати", "Автоматичні штурмові гвинтівки зі стрільбою чергами.", "Висока скорострільність і дальність бою, військова сила ×2.2, доступні у Вселенні.", 515f, TechId.Pistols, TechId.Modernism);
            Add(TechId.Helicopters, "Вертольоти", "Гвинтокрили для швидких перельотів між поселеннями.", "Відкриває Майданчик для транспорту: мешканці сідають у вертольоти, перелітають між містами, приземляються і виходять!", 525f, TechId.Engines, TechId.Modernism, TechId.Batteries);
            Add(TechId.Skyscrapers, "Еко-архітектура і хмарочоси", "Вертикальні сади та скляні хмарочоси-резиденції.", "Відкриває житло 19–21 рівнів: еко-вежа, панорамна резиденція, скляний хмарочос.", 580f, TechId.Modernism, TechId.ConcreteTech, TechId.Glassmaking);
            Add(TechId.FlyingCars, "Літаючі машини", "Антигравітаційні літаючі авто з вертикальним зльотом.", "Мешканці перелітають між майданчиками поселень на сучасних літаючих машинах!", 640f, TechId.Helicopters, TechId.Skyscrapers, TechId.Batteries);
            Add(TechId.NuclearWeapons, "Ядерна зброя", "Розщеплення атомного ядра й стратегічні балістичні ракети.", "Відкриває Ядерну шахту: стратегічне стримування, запуск ядерної ракети у крайній війні або за волею Бога!", 665f, TechId.Physics, TechId.Chemistry, TechId.Modernism);
            Add(TechId.Rocketry, "Ракетобудівництво", "Космічні ракети, космодроми та колонізація супутників.", "Відкриває Космодром: люди завантажують паливо, акумулятори й ресурси у ракету та засновують колонію на супутнику!", 680f, TechId.Skyscrapers, TechId.Batteries, TechId.Chemistry);
            Add(TechId.InterplanetaryFlight, "Міжпланетні перельоти", "Важкі міжпланетні кораблі та кріогенні модулі для далеких світів.", "Відкриває колонізацію інших планет твоєї Сонячної системи (кнопка «Планети» вгорі).", 740f, TechId.Rocketry);
            Add(TechId.OxygenGenerator, "Генератор кисню", "Фотосинтетичні реактори й електроліз для купольних баз на інших планетах.", "Збільшує ліміт колоністів (+20) та прискорює ріст колоній, відкриває Генератор атмосфери й Генератор води.", 780f, TechId.InterplanetaryFlight);
            Add(TechId.DeepCoreExtractor, "Глибинне буріння", "Плазмові бурові комплекси для видобутку рідкісних позаземних мінералів.", "Прискорює видобуток Титану, Гелію-3, Кріо-кристалів та Іридію на колоніях на +50%!", 800f, TechId.InterplanetaryFlight, TechId.Steelmaking);
            Add(TechId.AtmosphericEngineering, "Генератор атмосфери", "Планетарні процесори кисню, азоту та захисного озонового шару.", "Дозволяє тераформувати атмосферу й хмари на колонізованих планетах (до 50%).", 830f, TechId.OxygenGenerator);
            Add(TechId.WaterGenerator, "Генератор води", "Атмосферні конденсатори, переробка льоду та синтез питної води для колоній.", "Прискорює тераформинг на +30% і відкриває Гідросферний тераформинг (озера й річки).", 850f, TechId.OxygenGenerator);
            Add(TechId.MagnetosphereShield, "Магнітний щит планети", "Орбітальні електромагнітні кільця захищають колонії від космічної радіації.", "Захист колоній: +25% до видобутку ресурсів та +20 макс. колоністів.", 880f, TechId.AtmosphericEngineering, TechId.SolarNuclearPower);
            Add(TechId.ClimateRegulator, "Кліматичний стабілізатор", "Орбітальні дзеркала й теплові станції вирівнюють спеку та лютий мороз.", "Прискорює тераформинг на +40% та підвищує видобуток на вулканічних і льодових планетах (+25%).", 910f, TechId.AtmosphericEngineering, TechId.WaterGenerator);
            Add(TechId.HydrosphereTerraforming, "Гідросферний тераформинг", "Танення льодовиків, доставка кометної води та зародження морів.", "Дозволяє створювати озера, річки та траву на колонізованих планетах (до 80%).", 930f, TechId.WaterGenerator, TechId.AtmosphericEngineering);
            Add(TechId.SoilBioengineering, "Біоінженерія ґрунтів", "Мікробні культури й гумус перетворюють пустельний реголіт на родючий чорнозем.", "Прискорює фінальний тераформинг на +30% і відкриває Біосферне заселення.", 960f, TechId.HydrosphereTerraforming);
            Add(TechId.BiosphereGenesis, "Біосферне заселення", "Висадка лісів, екосистем і відкритих міст без захисних куполів.", "Повний тераформинг планет до 100%: квітучий світ, ліси й постійний приріст Віри.", 1020f, TechId.SoilBioengineering);

            foreach (var d in All) d.Tier = TierOf(d, 0);
        }

        /// <summary>Stage 68 (report 230204): 0 = none, 1 = Torches, 2 = Oil Lamps, 3 = Electric Flashlights.</summary>
        public static int NightLightTier68(SettlementData s) =>
            Has(s, TechId.Flashlights) ? 3 :
            Has(s, TechId.OilLamps) ? 2 :
            Has(s, TechId.Torches) ? 1 : 0;

        /// <summary>Civilization era of a settlement (0 Stone Age .. 8 Space Age).</summary>
        public static int EraOf(SettlementData s)
        {
            if (s == null || s.Techs == null) return 0;
            int n = s.Techs.Count;
            if (Has(s, TechId.Rocketry)) return 8;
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
                case 7: return "Сучасна епоха";
                default: return "Космічна епоха";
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
                    if (Has(s, TechId.IronTools)) k *= 1.15f;
                    if (Has(s, TechId.Ceramics)) k *= 1.08f;
                    break;
            }
            k *= GeneralWorkBonus(s);
            return k;
        }

        /// <summary>Bonus for every kind of work (bronze, iron, iron tools, a finished workshop). Use for hunting/herding too.</summary>
        public static float GeneralWorkBonus(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Bronze)) k *= 1.1f;
            if (Has(s, TechId.Iron)) k *= 1.15f;
            if (Has(s, TechId.IronTools)) k *= 1.12f;
            if (Has(s, TechId.Physics)) k *= 1.15f;
            if (HasBuilding(s, BuildingType.Workshop)) k *= 1.1f;
            if (HasBuilding(s, BuildingType.Smithy)) k *= 1.08f;   // Stage 13: better tools from the smithy
            return k;
        }

        public static float FoodBonus(SettlementData s) => (Has(s, TechId.Cooking) ? 1.3f : 1f) * (Has(s, TechId.Glassware) ? 1.15f : 1f);

        public static float MedicineFactor(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Medicine)) k *= 0.4f;
            if (Has(s, TechId.Herbalism)) k *= 0.6f;
            return k;
        }

        public static float LifespanBonus(SettlementData s) =>
            (Has(s, TechId.Medicine) ? 10f : 0f) + (Has(s, TechId.Herbalism) ? 5f : 0f);

        /// <summary>Stage 74 (report 165420): Dedicated Tech Tree population cap (30 -> 60 -> 100 -> 200) per settlement.</summary>
        public static int PopulationCap(SettlementData s)
        {
            if (s == null) return 30;
            if (Has(s, TechId.Metropolis200)) return 200;
            if (Has(s, TechId.UrbanDistricts100)) return 100;
            if (Has(s, TechId.SettlementExpansion60)) return 60;
            return 30;
        }

        /// <summary>Multiplier for food spoilage (1 = normal). Pottery 0.5, a finished granary another 0.6.</summary>
        public static float FoodDecayFactor(SettlementData s)
        {
            float k = 1f;
            if (Has(s, TechId.Pottery)) k *= 0.5f;
            if (Has(s, TechId.Ceramics)) k *= 0.8f;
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
            if (Has(s, TechId.Glassware)) k *= 1.1f;
            if (Has(s, TechId.Physics)) k *= 1.15f;   // Stage 90: advertised +15% research bonus
            if (s != null && s.Path == (int)CivPath.Science) k *= 1.2f;
            // Stage 80: Technology diffusion / catch-up (+40% research when another settlement is 6+ techs ahead!)
            var sm = VillageLife.Core.GameRoot.Instance != null ? VillageLife.Core.GameRoot.Instance.SettlementSystem : null;
            if (s != null && s.Techs != null && sm != null && sm.Settlements != null)
            {
                int myCount = s.Techs.Count;
                for (int i = 0; i < sm.Settlements.Count; i++)
                {
                    var o = sm.Settlements[i];
                    if (o != null && o != s && o.Techs != null && o.Techs.Count >= myCount + 6) { k *= 1.4f; break; }
                }
            }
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

        /// <summary>Stage 78: Power grid production speed multiplier (1.0 -> 1.20 Electricity -> 1.35 Solar/Nuclear).</summary>
        public static float PowerProductionBonus78(SettlementData s) =>
            Has(s, TechId.SolarNuclearPower) ? 1.35f : Has(s, TechId.Electricity) ? 1.20f : 1f;

        /// <summary>Multiplier for building wood cost (wheel: -20%).</summary>
        public static float BuildCostFactor(SettlementData s) => Has(s, TechId.Wheel) ? 0.8f : 1f;

        /// <summary>Multiplier for farm field yield / regrowth (irrigation: x1.5, fertilizer: x1.3, chemistry: x1.15).</summary>
        public static float FarmYieldFactor(SettlementData s) =>
            (Has(s, TechId.Irrigation) ? 1.5f : 1f) * (Has(s, TechId.Fertilizer) ? 1.3f : 1f) * (Has(s, TechId.Chemistry) ? 1.15f : 1f) * (s != null && s.Path == (int)CivPath.Agrarian ? 1.15f : 1f);

        // ---------- Stage 8: war, society and diplomacy factors ----------

        /// <summary>Stage 80 balanced military strength: uses highest weapon tier instead of cascading multiplication (no 11x stomp!).</summary>
        public static float MilitaryFactor(SettlementData s)
        {
            float weaponTier = 1.0f;
            if (Has(s, TechId.AssaultRifles)) weaponTier = 2.6f;
            else if (Has(s, TechId.Pistols)) weaponTier = 2.2f;
            else if (Has(s, TechId.Revolvers)) weaponTier = 2.0f;
            else if (Has(s, TechId.Gunpowder)) weaponTier = 1.8f;
            else if (Has(s, TechId.Iron)) weaponTier = 1.5f;
            else if (Has(s, TechId.Bronze)) weaponTier = 1.25f;
            else if (Has(s, TechId.Hunting)) weaponTier = 1.1f;

            float k = weaponTier;
            if (Has(s, TechId.Warfare)) k *= 1.18f;
            if (Has(s, TechId.Grenades)) k *= 1.10f;
            if (Has(s, TechId.NuclearWeapons)) k *= 1.15f;
            if (s != null && s.Path == (int)CivPath.Military) k *= 1.20f;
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
            (Has(s, TechId.Currency) ? 1.5f : 1f) * (Has(s, TechId.Carts) ? 1.5f : 1f) * (s != null && s.Path == (int)CivPath.Trade ? 1.3f : 1f);

        public static bool CanAlly(SettlementData s) => Has(s, TechId.Diplomacy);

        /// <summary>Daily happiness bonus from clothes (weaving), music, cultural fountains, and fireworks.</summary>
        public static float ClothingHappiness(SettlementData s, bool hasWool) =>
            (!Has(s, TechId.Weaving) ? 0f : hasWool ? 6f : 2f) +
            (Has(s, TechId.Music) ? 6f : 0f) +
            (Has(s, TechId.Fountains) ? 4f : 0f) +
            (Has(s, TechId.Fireworks) ? 6f : 0f);

        public static bool CanHunt(SettlementData s) => Has(s, TechId.Hunting);
        public static bool CanTame(SettlementData s) => Has(s, TechId.Taming);
        public static bool CanHerd(SettlementData s) => Has(s, TechId.Herding);
    }
}
