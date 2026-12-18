using System;

namespace VillageLife.Core
{
    public static partial class Loc
    {
        /// <summary>
        /// Stage 82 full localization audit pass:
        /// Complete natural English translations for all Goals (Goals.cs), Stage 74–82 systems
        /// (Modern Weapons, Space & Lunar Program, Guardian/Demon, Natural Events, Government Evolution,
        /// Power Grid, Bridges, Stone Watchtower, Move/Demolish, Afterlife, Family Tree, HUD, and notifications).
        /// </summary>
        static void RegisterStage82(Action<string, string> A, Action<string, string> R)
        {
            // ── Goals.cs (all population, settlement, family, housing, building, tech, economy & afterlife goals) ──
            A("15 людей", "15 People");
            A("Населення світу: 15", "World population: 15");
            A("35 людей", "35 People");
            A("Населення світу: 35", "World population: 35");
            A("75 людей", "75 People");
            A("Населення світу: 75", "World population: 75");
            A("100 людей", "100 People");
            A("Населення світу: 100", "World population: 100");
            A("150 людей", "150 People");
            A("Населення світу: 150", "World population: 150");
            A("200 людей", "200 People");
            A("Населення світу: 200", "World population: 200");
            A("300 людей", "300 People");
            A("Населення світу: 300", "World population: 300");
            A("400 людей", "400 People");
            A("Населення світу: 400", "World population: 400");
            A("500 людей", "500 People");
            A("Населення світу: 500", "World population: 500");
            A("750 людей", "750 People");
            A("Населення світу: 750", "World population: 750");

            A("3 поселення", "3 Settlements");
            A("На планеті існує 3 поселення", "3 settlements exist on the planet");
            A("4 поселення", "4 Settlements");
            A("На планеті існує 4 поселення", "4 settlements exist on the planet");
            A("5 поселень", "5 Settlements");
            A("На планеті існує 5 поселень", "5 settlements exist on the planet");
            A("6 поселень", "6 Settlements");
            A("На планеті існує 6 поселень", "6 settlements exist on the planet");
            A("8 поселень", "8 Settlements");
            A("На планеті існує 8 поселень", "8 settlements exist on the planet");
            A("10 поселень", "10 Settlements");
            A("На планеті існує 10 поселень", "10 settlements exist on the planet");
            A("12 поселень", "12 Settlements");
            A("На планеті існує 12 поселень", "12 settlements exist on the planet");
            A("15 поселень", "15 Settlements");
            A("На планеті існує 15 поселень", "15 settlements exist on the planet");

            A("5 сімей", "5 Families");
            A("Укладено 5 шлюбів", "5 marriages celebrated");
            A("10 сімей", "10 Families");
            A("Укладено 10 шлюбів", "10 marriages celebrated");
            A("25 сімей", "25 Families");
            A("Укладено 25 шлюбів", "25 marriages celebrated");
            A("50 сімей", "50 Families");
            A("Укладено 50 шлюбів", "50 marriages celebrated");
            A("100 сімей", "100 Families");
            A("Укладено 100 шлюбів", "100 marriages celebrated");
            A("200 сімей", "200 Families");
            A("Укладено 200 шлюбів", "200 marriages celebrated");
            A("5 народжень", "5 Births");
            A("У світі народилося 5 дітей", "5 children born in the world");
            A("20 народжень", "20 Births");
            A("У світі народилося 20 дітей", "20 children born in the world");
            A("50 народжень", "50 Births");
            A("У світі народилося 50 дітей", "50 children born in the world");
            A("100 народжень", "100 Births");
            A("У світі народилося 100 дітей", "100 children born in the world");
            A("5 поколінь", "5 Generations");
            A("П'яте покоління нащадків", "Fifth generation of descendants");
            A("8 поколінь", "8 Generations");
            A("Восьме покоління нащадків", "Eighth generation of descendants");

            A("5 осель", "5 Homes");
            A("Збудуйте 5 житлових будинків", "Build 5 residential houses");
            A("15 осель", "15 Homes");
            A("Збудуйте 15 житлових будинків", "Build 15 residential houses");
            A("5 дерев'яних будинків", "5 Wooden Houses");
            A("5 будинків рівня 2 або вище", "5 houses of level 2 or higher");
            A("Зведіть перший кам'яний будинок (рівень 3)", "Build the first stone house (level 3)");
            A("5 кам'яних будинків", "5 Stone Houses");
            A("5 будинків рівня 3 або вище", "5 houses of level 3 or higher");
            A("Зведіть будинок рівня 4+", "Build a level 4+ house");
            A("Зведіть будинок рівня 6+", "Build a level 6+ house");
            A("Зведіть будинок рівня 7+", "Build a level 7+ house");
            A("Зведіть будинок рівня 10+", "Build a level 10+ house");
            A("Зведіть будинок рівня 12+", "Build a level 12+ house");
            A("Індустріальний дім", "Industrial Home");
            A("Зведіть будинок рівня 14+", "Build a level 14+ house");
            A("Епоха хмарочосів", "Age of Skyscrapers");
            A("Зведіть висотку рівня 19+", "Build a level 19+ high-rise");

            A("Перший склад", "First Warehouse");
            A("Збудуйте Склад", "Build a Warehouse");
            A("Перше поле", "First Farm");
            A("Закладіть перше Поле", "Establish the first Farm");
            A("Житниця краю", "Breadbasket");
            A("Майте 5 полів у світі", "Have 5 farms in the world");
            A("Свіжа вода", "Fresh Water");
            A("Викопайте Колодязь", "Dig a Well");
            A("Перший загін", "First Pen");
            A("Збудуйте Загін для худоби", "Build a Livestock Pen");
            A("Повна комора", "Full Granary");
            A("Збудуйте Комору", "Build a Granary");
            A("Майстерня ремісників", "Craftsmen's Workshop");
            A("Збудуйте Майстерню", "Build a Workshop");
            A("Крила вітряка", "Windmill Sails");
            A("Збудуйте Вітряк", "Build a Windmill");
            A("Запах хліба", "Smell of Fresh Bread");
            A("Збудуйте Пекарню", "Build a Bakery");
            A("Збудуйте Сироварню", "Build a Cheese Dairy");
            A("Запаси на зиму", "Winter Provisions");
            A("Збудуйте Коптильню", "Build a Smokehouse");
            A("Солодкий мед", "Sweet Honey");
            A("Збудуйте Пасіку", "Build an Apiary");
            A("Фруктовий сад", "Fruit Orchard");
            A("Посадіть Сад", "Plant an Orchard");
            A("Зимова теплиця", "Winter Greenhouse");
            A("Збудуйте Теплицю", "Build a Greenhouse");

            A("Храм віри", "Temple of Faith");
            A("Збудуйте Церкву", "Build a Church");
            A("Вечір у корчмі", "Evening at the Tavern");
            A("Збудуйте Корчму", "Build a Tavern");
            A("На варті", "On Watch");
            A("Збудуйте Вартову вежу", "Build a Watchtower");
            A("Світло знань", "Light of Knowledge");
            A("Збудуйте Школу", "Build a School");
            A("Великий хлів", "Great Barn");
            A("Збудуйте Хлів", "Build a Barn");
            A("Пташник", "Poultry House");
            A("Збудуйте Курник", "Build a Chicken Coop");
            A("Королівський замок", "Royal Castle");
            A("Зведіть Замок правителя", "Build a Ruler's Castle");
            A("Вихід у море", "Out to Sea");
            A("Збудуйте прибережну Верф", "Build a coastal Shipyard");

            A("Молот коваля", "Blacksmith's Hammer");
            A("Збудуйте Кузню", "Build a Smithy");
            A("Мідні копальні", "Copper Mines");
            A("Збудуйте Мідну шахту", "Build a Copper Mine");
            A("Залізна руда", "Iron Ore");
            A("Збудуйте Залізну шахту", "Build an Iron Mine");
            A("Золота жила", "Gold Vein");
            A("Збудуйте Золото-срібну шахту", "Build a Gold & Silver Mine");
            A("Збудуйте Глиняний кар'єр", "Build a Clay Pit");
            A("Цегляне виробництво", "Brickmaking");
            A("Збудуйте Цегельню", "Build a Brickworks");
            A("Кварцовий пісок", "Quartz Sand");
            A("Збудуйте Піщаний кар'єр", "Build a Sand Quarry");
            A("Майстри скла", "Glassmasters");
            A("Збудуйте Склозавод", "Build a Glassworks");
            A("Вогняна сталь", "Molten Steel");
            A("Збудуйте Сталеварню", "Build a Steel Mill");
            A("Монолітний бетон", "Monolithic Concrete");
            A("Збудуйте Бетонний завод", "Build a Concrete Plant");

            A("5 технологій", "5 Technologies");
            A("Одне поселення знає 5 технологій", "One settlement knows 5 technologies");
            A("10 технологій", "10 Technologies");
            A("Одне поселення знає 10 технологій", "One settlement knows 10 technologies");
            A("15 технологій", "15 Technologies");
            A("Одне поселення знає 15 технологій", "One settlement knows 15 technologies");
            A("20 технологій", "20 Technologies");
            A("Одне поселення знає 20 технологій", "One settlement knows 20 technologies");
            A("30 технологій", "30 Technologies");
            A("Одне поселення знає 30 технологій", "One settlement knows 30 technologies");
            A("40 технологій", "40 Technologies");
            A("Одне поселення знає 40 технологій", "One settlement knows 40 technologies");
            A("50 технологій", "50 Technologies");
            A("Одне поселення знає 50 технологій", "One settlement knows 50 technologies");
            A("60 технологій", "60 Technologies");
            A("Одне поселення знає 60 технологій", "One settlement knows 60 technologies");
            A("Залізні цвяхи", "Iron Nails");
            A("Дослідіть «Залізні інструменти та цвяхи»", "Research \"Iron Tools & Nails\"");
            A("Підкорювачі хмар", "Cloud Conquerors");
            A("Дослідіть технологію «Хмарочоси»", "Research \"Skyscrapers\"");

            A("Ситий край", "Well-Fed Land");
            A("Накопичте 500 їжі в запасах", "Stockpile 500 food");
            A("Достаток", "Abundance");
            A("Накопичте 2000 їжі в запасах", "Stockpile 2000 food");
            A("Лісозаготівля", "Timber Harvest");
            A("Накопичте 100 деревини", "Stockpile 100 wood");
            A("Каменярі", "Stonemasons");
            A("Накопичте 100 каменю", "Stockpile 100 stone");
            A("Запас цегли", "Brick Reserve");
            A("Накопичте 50 цегли", "Stockpile 50 bricks");
            A("Кришталеве скло", "Crystal Glass");
            A("Накопичте 50 скла", "Stockpile 50 glass");
            A("Сталевий резерв", "Steel Reserve");
            A("Накопичте 50 сталі", "Stockpile 50 steel");
            A("Бетонні склади", "Concrete Reserves");
            A("Накопичте 50 бетону", "Stockpile 50 concrete");
            A("Повна скриня цвяхів", "Chest Full of Nails");
            A("Накопичте 50 цвяхів", "Stockpile 50 nails");
            A("Багата скарбниця", "Rich Treasury");
            A("Накопичте 1000 монет", "Stockpile 1000 coins");

            A("5 торгових угод", "5 Trade Deals");
            A("Каравани здійснили 5 обмінів", "Caravans completed 5 trades");
            A("20 торгових угод", "20 Trade Deals");
            A("Каравани здійснили 20 обмінів", "Caravans completed 20 trades");
            A("50 торгових угод", "50 Trade Deals");
            A("Каравани здійснили 50 обмінів", "Caravans completed 50 trades");
            A("15 відкритих місць", "15 Discovered Sites");
            A("Дослідники відкрили 15 локацій", "Explorers discovered 15 locations");
            A("50 відкритих місць", "50 Discovered Sites");
            A("Дослідники відкрили 50 локацій", "Explorers discovered 50 locations");
            A("Суддя душ", "Judge of Souls");
            A("10 душ потрапили до Раю або Пекла", "10 souls entered Heaven or Hell");

            // ── BuildingData.cs (modern unlocks & upgrade cost lists) ──
            A("«Цілительство»", "\"Healing\"");
            A("«Ракетобудівництво» (Космічна епоха)", "\"Rocketry\" (Space Age)");
            A("«Індустріалізація»", "\"Industrialization\"");
            A("«Хімія» та «Індустріалізація»", "\"Chemistry\" & \"Industrialization\"");
            A("«Акумулятори»", "\"Batteries\"");
            A("«Вертольоти»", "\"Helicopters\"");
            A("«Літаючі машини»", "\"Flying Cars\"");
            R("акум.", "batt.");
            A("камінь 24, залізо 8, золото 3", "stone 24, iron 8, gold 3");
            A("скло 10, залізо 4", "glass 10, iron 4");
            A("залізо 6, цвяхи 8, мідь 2", "iron 6, nails 8, copper 2");
            A("бетон 12, сталь 8, акум. 2", "concrete 12, steel 8, batt. 2");
            A("бетон 24, сталь 20, скло 12, мідь 8, акум. 6", "concrete 24, steel 20, glass 12, copper 8, batt. 6");
            A("камінь 10, цвяхи 4", "stone 10, nails 4");
            A("цегла 12, залізо 6, мідь 3", "bricks 12, iron 6, copper 3");
            A("бетон 14, сталь 12, скло 8, акум. 2", "concrete 14, steel 12, glass 8, batt. 2");
            A("камінь 10, глина 4", "stone 10, clay 4");
            A("цегла 14, скло 8, цвяхи 6", "bricks 14, glass 8, nails 6");
            A("бетон 16, сталь 12, скло 14, акум. 4", "concrete 16, steel 12, glass 14, batt. 4");
            A("цегла 12, скло 6, мідь 2", "bricks 12, glass 6, copper 2");
            A("бетон 14, сталь 10, скло 14, золото 2", "concrete 14, steel 10, glass 14, gold 2");
            A("бетон 12, сталь 8, скло 12, акум. 2", "concrete 12, steel 8, glass 12, batt. 2");
            A("камінь 4, глина 2", "stone 4, clay 2");
            A("камінь 12, глина 4, цвяхи 3", "stone 12, clay 4, nails 3");
            A("камінь 18, цвяхи 5, мідь 2", "stone 18, nails 5, copper 2");
            R(", камінь 6, глина 4, цвяхи ", ", stone 6, clay 4, nails ");
            R(", цвяхи 8, мідь 3", ", nails 8, copper 3");
            R(", срібло 1", ", silver 1");
            R(", цвяхи 10, залізо 5, мідь 4", ", nails 10, iron 5, copper 4");
            R(", золото 2", ", gold 2");
            R(", скло 14, залізо 6, мідь 5, акум. 2", ", glass 14, iron 6, copper 5, batt. 2");
            R(", мідь 6, срібло 3, золото 4, акум. ", ", copper 6, silver 3, gold 4, batt. ");

            // ── TechTree.cs (modern, industrial & space descriptions) ──
            A("Волокниста технічна культура для канатів, тканин і паперу.", "Fibrous industrial crop for ropes, fabrics, and paper.");
            A("Поселення вирощує коноплю для міцних канатів і полотна.", "Settlement grows hemp for sturdy ropes and canvas.");
            A("Солод, хміль і хмільне пиво в корчмах.", "Malt, hops, and brewed beer in taverns.");
            A("Сушіння тютюнового листя та виготовлення сигарет.", "Curing tobacco leaves and rolling cigarettes.");
            A("Гроші та карбування", "Currency & Minting");
            A("Відкриває Монетний двір: карбує монети з металів. Каравани везуть у 1.5 раза більше.", "Unlocks the Mint: strikes coins from metals. Caravans carry 1.5x more.");
            A("Здоров'я мешканців і врожайність +15%, відкриває шлях до пороху, сталі й бетону.", "Villager health & crop yield +15%; paves the way to gunpowder, steel, and concrete.");
            A("Перегінні куби та міцні спиртні напої.", "Distillation stills and strong spirits.");
            A("Хімічні елементи живлення та промислові акумулятори.", "Electrochemical cells and industrial batteries.");
            A("Відкриває Завод акумуляторів. Акумулятори живлять електричні ліхтарики, транспорт та космічні ракети!", "Unlocks the Battery Factory. Batteries power flashlights, aircraft, and space rockets!");
            A("Двигуни внутрішнього згоряння й реактивні турбіни.", "Internal combustion engines and jet turbines.");
            A("Відкриває шлях до авіації, вертольотів та літаючих машин.", "Paves the way to aviation, helicopters, and flying cars.");
            A("Електричні ручні ліхтарі на акумуляторах сучасної епохи.", "Modern battery-powered electric flashlights.");
            A("Уночі мешканці освітлюють дорогу яскравим променем ліхтарика (використовує акумулятори).", "At night, villagers light their path with a bright flashlight beam (uses batteries).");
            A("Відкриває бетонний завод. Бетон потрібен для модерністських будинків, доріг і хмарочосів.", "Unlocks the Concrete Plant. Concrete is needed for modernist buildings, roads, and skyscrapers.");
            A("Відкриває житло 17–18 рівнів, перебудову замків на Парламент і посаду Президента.", "Unlocks level 17–18 housing, converting Castles into Parliaments, and the office of President.");
            A("Гвинтокрили для швидких перельотів між поселеннями.", "Rotorcraft for rapid flights between settlements.");
            A("Відкриває Майданчик для транспорту: мешканці сідають у вертольоти, перелітають між містами, приземляються і виходять!", "Unlocks the Airpad: villagers board helicopters, fly between cities, land, and disembark!");
            A("Антигравітаційні літаючі авто з вертикальним зльотом.", "Anti-gravity flying cars with vertical takeoff.");
            A("Мешканці перелітають між майданчиками поселень на сучасних літаючих машинах!", "Villagers fly between settlement airpads in modern flying cars!");
            A("Космічні ракети, космодроми та колонізація супутників.", "Space rockets, spaceports, and moon colonization.");
            A("Відкриває Космодром: люди завантажують паливо, акумулятори й ресурси у ракету та засновують колонію на супутнику!", "Unlocks the Spaceport: villagers load fuel, batteries, and supplies into a rocket to found a lunar colony!");

            // ── SpaceProgram74.cs & LunarProgram82.cs ──
            A("Нова Селена", "New Selene");
            A("Червоний Зеніт", "Red Zenith");
            A("Лазурова Орбіта", "Azure Orbit");
            R("ПОВЕРНЕННЯ З МІСЯЦЯ! Екіпаж із ", "RETURN FROM THE MOON! Crew of ");
            R(" колоністів успішно повернувся на ракеті додому після 4-денної експедиції!", " colonists safely returned home by rocket after a 4-day expedition!");
            R(" загинув(ла) у нещасному випадку через надмірне сп'яніння.", " died in an accident due to heavy intoxication.");
            R("Єресь і жертвоприношення лжебогу (", "Heresy and sacrifice to a false god (");
            R("Таємний обряд: ", "Secret ritual: ");
            R("»: єретики («", "\": heretics (\"");
            R(" ос.) провели таємний нічний ритуал іншому богу! (Тяжкий гріх)", " ppl) performed a secret night ritual to a false god! (Grave sin)");
            R(" астронавтів! Натисніть «Місяць» угорі.", " astronauts! Click \"Moon\" at the top.");
            R("ТЕРАФОРМУВАННЯ МІСЯЦЯ! Атмосфера «", "MOON TERRAFORMING! Atmosphere of \"");
            R("» досягла ", "\" reached ");
            A("МІСЯЦЬ: збудовано перший Генератор Атмосфери з Місячного титану!", "MOON: built the first Atmosphere Generator from Lunar Titanium!");
            R("ПОВЕРНЕННЯ З МІСЯЦЯ! Екіпаж (", "RETURN FROM THE MOON! Crew (");
            R(" астронавтів) заходить на посадку в «", " astronauts) coming in to land at \"");
            R("» із вантажем Гелію-3 та Титану!", "\" carrying Helium-3 and Titanium!");
            R("ПАРАД ГЕРОЇВ КОСМОСУ в «", "SPACE HEROES PARADE in \"");
            R("»! Доставлено +", "\"! Delivered +");
            R(" Гелію-3 та +", " Helium-3 and +");
            R(" Місячного титану (+20 моралі, +18 Віри)!", " Lunar Titanium (+20 morale, +18 Faith)!");

            // ── GuardianAndDemon80.cs ──
            R("Поруч немає людини, до якої можна відправити ", "No villager nearby to send ");
            A("Ангела-охоронця.", "the Guardian Angel.");
            A("Демона-спокусника.", "the Tempter Demon.");
            R("Бог відкликав Ангела-охоронця від ", "God recalled the Guardian Angel from ");
            R("Бог вигнав Демона-спокусника від ", "God banished the Tempter Demon from ");
            R("Бог відкликав Демона-спокусника від ", "God recalled the Tempter Demon from ");
            R("Ангел-охоронець прилетів оберігати ", "A Guardian Angel arrived to protect ");
            R("Демон-спокусник почав підбурювати ", "A Tempter Demon began corrupting ");
            R("Ангел-охоронець надихнув правителя «", "The Guardian Angel inspired the ruler of \"");
            R("» укласти мир із «", "\" to make peace with \"");
            R("У церкві «", "At the church of \"");
            R("» вигнали Демона-спокусника від ", "\", the Tempter Demon was exorcised from ");
            R("Демон-спокусник підбурив правителя «", "The Tempter Demon incited the ruler of \"");
            R("» оголосити війну «", "\" to declare war on \"");

            // ── ModernWeapons76.cs & PowerLocks.cs ──
            R("ЯДЕРНА ТРИВОГА! «", "NUCLEAR ALERT! \"");
            R("» запустило ядерну ракету по «", "\" launched a nuclear missile at \"");
            A("Світ не готовий", "World is not ready");
            A("Спочатку хоча б одне поселення має дослідити «Ядерну зброю»!", "At least one settlement must research \"Nuclear Weapons\" first!");
            A("обрану ціль", "the selected target");
            R("Воля Бога (", "Will of God (");
            R("Ядерну ракету запущено по «", "Nuclear missile launched at \"");
            R("»: збудовано Ядерну шахту!", "\": Nuclear Silo constructed!");
            A("ядерного вибуху", "nuclear blast");
            R("ЯДЕРНИЙ ВИБУХ! Загинуло ", "NUCLEAR DETONATION! Casualties: ");
            R(" мешканців, утворилася зона радіації!", " villagers; a radiation zone has formed!");
            A("Заблоковано: жодне поселення ще не дослідило технологію «Ядерна зброя».", "Locked: no settlement has researched \"Nuclear Weapons\" yet.");

            // ── SettlementManager.Demolish.cs & GodPowers.cs & ContextMenuPanel.cs ──
            R("Статуя (", "Statue (");
            A("Герой", "Hero");
            R("Ринок «", "Market \"");
            R("Пасовище «", "Pasture \"");
            R("Фонтан «", "Fountain \"");
            A("Об'єкт не знайдено.", "Object not found.");
            A("Верф має стояти біля берега води!", "A Shipyard must be placed along the shoreline!");
            A("Поставте водяний млин на березі, а не у воді.", "Place the Watermill on the bank, not in the water.");
            A("Не можна перенести на воду!", "Cannot move onto water!");
            R("Тут занадто тісно — поруч «", "Too crowded here — near \"");
            A("Поселення не знайдено.", "Settlement not found.");

            A("Хижаки", "Predators");
            A("Перенести будь-яку будівлю, кладовище, пасовище, статую чи ринок (5 віри): 1-й клік обирає об'єкт, 2-й ставить на нове місце.", "Move any building, cemetery, pasture, statue, or market (5 faith): 1st click picks the object, 2nd places it.");
            A("Наслати хижаків на поселення: оберіть зграю вовків (25 віри) або ведмедів (30 віри).", "Send predators against a settlement: choose a wolf pack (25 faith) or bears (30 faith).");
            A("Клацніть по будівлі, мосту, будові або дереву, яке треба прибрати", "Click a building, bridge, construction site, or tree to remove");
            A("Клацніть по будівлі, кладовищу, загону, статуї чи ринку, щоб взяти для перенесення.", "Click a building, cemetery, pen, statue, or market to pick up for moving.");
            R("Взято «", "Picked up \"");
            R("» — оберіть нове місце (5 віри, ПКМ/Esc — скасувати).", "\" — choose a new spot (5 faith, RMB/Esc to cancel).");
            A("Бог підпалив ліс — спалахнула лісова пожежа!", "God ignited the forest — a wildfire has broken out!");

            A("Покращити до Кам'яної вежі (потрібна «Кам'яна кладка»)", "Upgrade to Stone Watchtower (requires \"Masonry\")");
            A("Покращити до Кам'яної вежі (12 каменю)", "Upgrade to Stone Watchtower (12 stone)");
            A("Покращити до Кам'яної вежі (8 віри)", "Upgrade to Stone Watchtower (8 faith)");
            R("»: Вартову вежу покращено до Кам'яної вежі!", "\": Watchtower upgraded to Stone Watchtower!");
            R("» — клацніть на нове місце для перенесення (5 віри, ПКМ/Esc — скасувати).", "\" — click a new spot to move (5 faith, RMB/Esc to cancel).");

            // ── NaturalEvents78.cs ──
            R("ПРИРОДНИЙ ЗЕМЛЕТРУС у «", "NATURAL EARTHQUAKE in \"");
            R("»! Пошкоджено ", "\"! Damaged ");
            R(" старих хатин (кам'яні й бетонні вистояли).", " old huts (stone and concrete buildings held firm).");
            R("» відчулися підземні поштовхи, але міцні будівлі вистояли!", "\" felt tremors, but sturdy buildings stood strong!");
            R("ПРИРОДНА ПОЖЕЖА від блискавки біля «", "WILDFIRE sparked by lightning near \"");
            R("»! Викличте Дощ, щоб захистити місто.", "\"! Summon Rain to protect the town.");
            R("ПОСУХА накрила землі навколо «", "DROUGHT struck the lands around \"");
            R("»! Дощ або Теплиці допоможуть зберегти врожай.", "\"! Rain or Greenhouses will help save the harvest.");
            R("ЕПІДЕМІЯ у «", "EPIDEMIC in \"");
            R(" хворих)! Лікарня та Сила Зцілення врятують людей.", " sick)! A Hospital and Healing power will save them.");

            // ── GovernmentEvolution79.cs ──
            A("Геть владу!", "Down with the regime!");
            A("Вимагаємо реформ!", "We demand reforms!");
            A("Свободу народу!", "Freedom for the people!");
            A("Чесні вибори!", "Fair elections!");
            A("Досить тиранії!", "No more tyranny!");
            R("»: політична реформа! Нова форма правління — ", "\": political reform! New government — ");
            R("БУНТ ПРОТИ ВЛАДИ у «", "UPRISING in \"");
            R("»! Мешканці вийшли на площу з протестами!", "\"! Citizens took to the square in protest!");
            R("»: бунт завершився зміною влади! Встановлено: ", "\": uprising succeeded! New regime established: ");

            // ── SettlementManager.Monarchy42.cs ──
            A("інше поселення", "another settlement");
            R("склав(ла) повноваження правителя «", "stepped down as ruler of \"");
            R("» через переселення до «", "\" due to relocating to \"");
            R("переселився(лась) до «", "relocated to \"");
            R("»: після переселення ", "\": after relocation of ");
            R(" престол успадкував(ла) ", ", the throne passed to ");
            A("переселення правителя", "ruler's relocation");
            R(" новим правителем став(ла) ", ", the new ruler is ");
            A("переселення керівника", "leader's relocation");
            R(" новим лідером став(ла) ", ", the new leader is ");

            // ── HUD, Afterlife, FamilyTree, PerfOverlay, GoalsPanel ──
            R(" · Сніг", " · Snow");
            A("? Гід", "? Guide");
            A("? Навчання", "? Tutorial");
            R("На Місяць (", "To Moon (");
            R("Ракета ", "Rocket ");
            R("   Ліжок: ", "   Beds: ");
            A("Показати панель v", "Show Panel v");
            A("Список душ ^", "Souls List ^");
            A("Картка ^", "Card ^");
            A("Увага! Усі зміни рельєфу, видалені об'єкти та ваші споруди на цьому острові буде втрачено.", "Warning! All terrain edits, removed objects, and your structures on this island will be lost.");
            R("Родина дуже велика: показано ", "Family is very large: showing ");
            R(" карток. Зменшіть глибину або згорніть гілки.", " cards. Reduce depth or collapse branches.");
            R("Невідом", "Unknown");
            A("Кожен союз має свій колір: лінія пари й лінії до її дітей. Товста лінія — шлюб, сіра — союз завершився. Тягніть схему мишкою, колесо — масштаб, подвійний клік — профіль.", "Each union has its own color: couple line and lines to their children. Thick line = marriage, gray = ended union. Drag to pan, scroll to zoom, double-click for profile.");
            R("   Підозр: ", "   Warnings: ");
            R("   Помилок: ", "   Errors: ");
            A("Цілі v", "Goals v");
            A("Цілі >", "Goals >");

            // ── SettlementManager.* & Bridges & PowerGrid & Possession ──
            A("Не можна посадити дерево у воді.", "Cannot plant a tree in water.");
            A("Занадто близько до будівлі.", "Too close to a building.");
            A("Тут забудова або площа.", "Occupied by a building or plaza.");
            A("Територію очищено від дикої рослинності та каменів (дерева, посаджені людьми, збережено).", "Area cleared of wild growth and rocks (player/villager-planted trees preserved).");
            R("УРАГАН: ", "HURRICANE: ");
            R(" розбився насмерть при падінні після урагану!", " fell to his death during the hurricane!");
            R(" розбилася насмерть при падінні після урагану!", " fell to her death during the hurricane!");
            R(" не пережив падіння після урагану!", " did not survive the hurricane fall!");
            R(" не пережила падіння після урагану!", " did not survive the hurricane fall!");
            R(" розбив", " fell");
            R(" насмерть при падінні після урагану!", " to their death in the hurricane!");
            R(" не пережив", " did not survive");
            R(" падіння після урагану!", " the hurricane fall!");
            A("пожежі при спаленні поселення у війні", "fire during wartime razing");
            R("ЗНИЩЕННЯ У ВІЙНІ: «", "RAZED IN WAR: \"");
            R("» вщент спалило переможене поселення «", "\" burned the defeated settlement to the ground: \"");
            R("»: запущено ", "\": launched ");
            A("Сонячно-атомну електростанцію!", "Solar-Nuclear Power Plant!");
            A("Електростанцію! Вночі місто сяє вогнями.", "Power Plant! The city glows with lights at night.");
            R("жителя «", "resident of \"");
            R("» у набігу", "\" in a raid");
            R("нападника з «", "raider from \"");
            A("запалення легень", "pneumonia");
            A("серцевої недостатності", "heart failure");
            A("нещасного випадку", "accident");
            A("Міст через воду збудовано!", "Bridge across the water built!");
            R("»: мешканці збудували міст, щоб перебиратися на інший берег!", "\": villagers built a bridge to cross to the other bank!");
            R("»: мешканці покращують «", "\": villagers are upgrading \"");
            R("Розмічено: ", "Marked site: ");
            R("»: з верфі вийшов вітрильник у морське плавання!", "\": a sailing ship departed the shipyard on a sea voyage!");
            R("»: взимку закінчилися дрова для опалення! Мешканці мерзнуть.", "\": ran out of firewood in winter! Villagers are freezing.");
            R("»: через перенаселення ", "\": due to overcrowding, ");
            R(" переселенців переїхали до «", " migrants moved to \"");
            R("» приєднало спорожніле сусіднє поселення «", "\" absorbed the abandoned neighboring settlement \"");
            R("» — його будівлі та землі тепер належать їм!", "\" — its buildings and lands now belong to them!");
            R("»: кам'яна вежа завершена — огляд і захист поселення значно посилено (+50%)!", "\": Stone Watchtower completed — settlement vision and defense boosted (+50%)!");
            R(" · плавання", " · swimming");
            A("Недоступно", "Unavailable");
            R("пострілу ", "gunshot by ");
            R("»: після зведення загону люди обгородили пасовище для худоби", "\": after building the pen, villagers fenced a livestock pasture");
            R("» повністю стерте з лиця землі!", "\" was completely wiped off the face of the planet!");
            R("»: осінній урожай дозрів — ", "\": autumn harvest is ready — ");
            R("»: школу покращено до рівня ", "\": school upgraded to level ");

            // ── Stage 83–85 Full Audit Additions ──
            A("Нова гра! Натисніть «Людина → Авто (пари)» внизу й клікніть двічі по зеленій землі, щоб створити першу пару.",
              "New World! Click \"Person -> Auto (pairs)\" below and click twice on lush green land to create your first couple.");
            R("Переміщення: «", "Moving: \"");
            R("»  ·  Q/E/R: крутити (", "\"  ·  Q/E/R: rotate (");
            R(")  ·  ЛКМ: поставити (5 віри)  ·  ПКМ/Esc: скасувати", ")  ·  LMB: place (5 faith)  ·  RMB/Esc: cancel");
            R("Астронавтів: ", "Astronauts: ");
            R("  ·  Їжа: ", "  ·  Food: ");
            R("  ·  Кисень: ", "  ·  Oxygen: ");
            R("%  ·  Супутників: ", "%  ·  Satellites: ");
            R(")  ·  Титан: ", ")  ·  Titanium: ");
            R(")  ·  Тераформування: ", ")  ·  Terraforming: ");
            R("%  ·  Зміна: ", "%  ·  Shift: ");
            R("%  ·  Героїв: ", "%  ·  Heroes: ");
            A("Житель", "Villager");
            A("Дерево", "Tree");
            A("Поки ніхто не наближається ні до союзу, ні до війни: сусіди живуть спокійно.", "No one is approaching an alliance or war right now: neighbors are living peacefully.");
            A("Цілі та Молитви ▼", "Goals & Prayers ▼");
            A("Цілі та Молитви ▶", "Goals & Prayers ▶");
            A("Цілі", "Goals");
            R("Молиться ", "Praying ");
            R("Повстання: ", "Uprising: ");
            R("Населення: ", "Population: ");
        }
    }
}
