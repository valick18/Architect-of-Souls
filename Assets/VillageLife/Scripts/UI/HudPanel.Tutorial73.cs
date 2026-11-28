using UnityEngine;
using VillageLife.Core;

namespace VillageLife.UI
{
    public sealed partial class HudPanel
    {
        bool _tutorialOpen73;
        int _tutorialTab73;
        Vector2 _tutorialScroll73;
        Rect _tutorialRect73;

        static readonly string[] TutTabsUk = { "1. Старт", "2. Поселення", "3. Сили Бога", "4. Люди й Душі", "5. Клавіші" };
        static readonly string[] TutTabsEn = { "1. Basics", "2. Settlements", "3. God Powers", "4. Villagers & Souls", "5. Hotkeys" };

        void ToggleTutorial73()
        {
            _tutorialOpen73 = !_tutorialOpen73;
            if (_tutorialOpen73) GameplayAnalytics74.TrackEvent("TutorialOpen");
        }

        void DrawTutorialWindow73(float w, float h)
        {
            if (!_tutorialOpen73) return;
            float pw = Mathf.Min(760f, w - 40f);
            float ph = Mathf.Min(560f, h - 90f);
            _tutorialRect73 = new Rect((w - pw) * 0.5f, (h - ph) * 0.5f, pw, ph);

            GUI.Box(_tutorialRect73, GUIContent.none, UiStyles.Panel);

            // Title & Close button
            float y = _tutorialRect73.y + 14f;
            float x0 = _tutorialRect73.x + 18f;
            float innerW = pw - 36f;
            GUI.Label(new Rect(x0, y, innerW - 90f, 28f),
                Loc.T("Навчання — Посібник Творця", "Tutorial — Creator's Guide"),
                UiStyles.Title);
            if (GUI.Button(new Rect(_tutorialRect73.xMax - 96f, y, 78f, 28f), Loc.T("Закрити", "Close"), UiStyles.Button))
            {
                _tutorialOpen73 = false;
                return;
            }
            y += 38f;

            // Tabs
            string[] tabs = Loc.IsEn ? TutTabsEn : TutTabsUk;
            float tabW = (innerW - (tabs.Length - 1) * 6f) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                var st = _tutorialTab73 == i ? UiStyles.ButtonActive : UiStyles.Button;
                if (GUI.Button(new Rect(x0 + i * (tabW + 6f), y, tabW, 30f), tabs[i], st))
                {
                    _tutorialTab73 = i;
                    _tutorialScroll73 = Vector2.zero;
                }
            }
            y += 40f;

            // Scrollable content area
            float contentH = _tutorialRect73.yMax - y - 52f;
            Rect viewRect = new Rect(x0, y, innerW, contentH);
            string body = GetTutorialText73(_tutorialTab73);
            float textH = Mathf.Max(contentH, UiStyles.Label.CalcHeight(new GUIContent(body), innerW - 24f) + 20f);
            _tutorialScroll73 = GUI.BeginScrollView(viewRect, _tutorialScroll73, new Rect(0f, 0f, innerW - 20f, textH));
            GUI.Label(new Rect(4f, 4f, innerW - 26f, textH), body, UiStyles.Label);
            GUI.EndScrollView();

            // Bottom navigation buttons
            float by = _tutorialRect73.yMax - 42f;
            GUI.enabled = _tutorialTab73 > 0;
            if (GUI.Button(new Rect(x0, by, 130f, 30f), Loc.T("← Назад", "← Previous"), UiStyles.Button))
            {
                _tutorialTab73--;
                _tutorialScroll73 = Vector2.zero;
            }
            GUI.enabled = true;

            string stepLbl = (_tutorialTab73 + 1) + " / " + tabs.Length;
            GUI.Label(new Rect(x0 + 140f, by + 4f, innerW - 280f, 24f), stepLbl, UiStyles.Small);

            if (_tutorialTab73 < tabs.Length - 1)
            {
                if (GUI.Button(new Rect(_tutorialRect73.xMax - 148f, by, 130f, 30f), Loc.T("Далі →", "Next →"), UiStyles.ButtonActive))
                {
                    _tutorialTab73++;
                    _tutorialScroll73 = Vector2.zero;
                }
            }
            else
            {
                if (GUI.Button(new Rect(_tutorialRect73.xMax - 148f, by, 130f, 30f), Loc.T("Зрозуміло!", "Got it!"), UiStyles.ButtonActive))
                    _tutorialOpen73 = false;
            }
        }

        static string GetTutorialText73(int tab)
        {
            if (Loc.IsEn)
            {
                switch (tab)
                {
                    case 0:
                        return
                            "WELCOME TO ARCHITECT OF SOULS!\n\n" +
                            "You are the god of a living spherical planet. Your goal is to create life, guide tribes from the Stone Age to modern civilizations, answer prayers, and judge souls.\n\n" +
                            "• STEP 1 — Create Your First Humans:\n" +
                            "  Click «Create Tribe (C)» in the top-right, or choose «Person» in the bottom Life tab (or press M for a man, N for a woman) and click on lush land near forest and water.\n\n" +
                            "• STEP 2 — Watch Them Settle:\n" +
                            "  Once a man and woman meet near good land, they light a campfire, found a settlement, gather berries & wood, build huts, and start families.\n\n" +
                            "• STEP 3 — Control Time & Camera:\n" +
                            "  Use 1x–8x (or «» for fast-forward) to watch generations unfold. Switch between Planet, Region, and Settlement zoom levels anytime.\n\n" +
                            "• STEP 4 — Possess Any Villager:\n" +
                            "  Click any villager and press «Possess» in their card (or right-click menu) to step directly into their body, walk around the world, gather, fight, and cast miracles in person!";
                    case 1:
                        return
                            "SETTLEMENTS, ECONOMY & ERAS\n\n" +
                            "• Autonomous Growth:\n" +
                            "  Villagers automatically build houses, farms, wells, pens, barns, workshops, schools, hospitals, and libraries as their population and technology grow.\n\n" +
                            "• Livestock & Seasons:\n" +
                            "  In warm seasons, tame cows, sheep, and goats graze outdoors in Pens. In Winter, they shelter inside Barns. Excess animals are traded or slaughtered for meat.\n\n" +
                            "• Research & Eras:\n" +
                            "  Wise villagers discover new technologies (Fire, Farming, Herding, Writing, Medicine, Metallurgy, and more), unlocking stronger buildings and advancing through historical Eras.\n\n" +
                            "• Tip:\n" +
                            "  Click any settlement on the left panel to view resources, work priorities, warriors, and realm diplomacy.";
                    case 2:
                        return
                            "GOD POWERS & FAITH\n\n" +
                            "• Earning Faith:\n" +
                            "  Villagers generate Faith when they pray at the campfire, shrines, or temples, and when you fulfill their prayers or complete Goals.\n\n" +
                            "• Bottom Power Bar:\n" +
                            "  — Life: Create people, bless fertility, matchmake couples, heal the sick, hold feasts, or resurrect the dead.\n" +
                            "  — Aid: Gift food/wood, summon rain (snow in winter), inspire wisdom, or calm storms.\n" +
                            "  — Construction & Buildings: Place landmarks, statues, shrines, or specific buildings directly.\n" +
                            "  — Planet & Wrath: Sculpt terrain, raise/sink land, strike lightning, summon meteors, wildfires, or disasters.\n\n" +
                            "• Right-click (RMB) anytime to cancel an active God Power.";
                    case 3:
                        return
                            "VILLAGERS, POSSESSION & AFTERLIFE\n\n" +
                            "• Direct Interaction:\n" +
                            "  Left-click any villager to inspect their needs, traits, family tree, and life story. Drag a villager onto a tree, berry bush, or construction site to assign them immediately, or right-click ground to send them there.\n\n" +
                            "• First-Person Possession:\n" +
                            "  Open a villager's card and enter Possession mode to walk around your planet through their eyes, interact with neighbors, and cast miracles in person!\n\n" +
                            "• Karma, Heaven & Hell:\n" +
                            "  Good deeds earn positive Karma; crimes and arson earn negative Karma. When villagers die, their souls ascend to Heaven or descend to Hell — click «Heaven» or «Hell» at the top to visit and decorate the afterlife realms!";
                    default:
                        return
                            "ESSENTIAL CONTROLS & HOTKEYS\n\n" +
                            "• Camera:\n" +
                            "  WASD / Arrow keys — Move around the planet\n" +
                            "  Mouse Wheel — Zoom in / out\n" +
                            "  Middle Mouse Drag or Q / E — Rotate camera\n" +
                            "  F — Focus camera on selected villager\n\n" +
                            "• Interaction:\n" +
                            "  Left Click (LMB) — Select villager, building, animal, or statue\n" +
                            "  Drag Villager (LMB) — Assign to tree, bush, or build site\n" +
                            "  Right Click (RMB) — Send villager / Cancel active power\n\n" +
                            "• Shortcuts:\n" +
                            "  Space — Pause / Resume\n" +
                            "  1, 2, 3, 4 — Speed 1x, 2x, 4x, 8x  |  5–8 — Fast play\n" +
                            "  M / N — Quick-create Man / Woman  |  C — Create Tribe\n" +
                            "  F1 — Toggle this Tutorial  |  F10 — Main Menu & Save";
                }
            }
            else
            {
                switch (tab)
                {
                    case 0:
                        return
                            "ЛАСКАВО ПРОСИМО В ARCHITECT OF SOULS!\n\n" +
                            "Ви — бог живої сферичної планети. Ваша мета — створити життя, провести племена від кам’яного віку до великих цивілізацій, відповідати на молитви та вершити долю душ.\n\n" +
                            "• КРОК 1 — Створіть перших людей:\n" +
                            "  Натисніть «Створити плем'я (C)» угорі праворуч, або оберіть «Людина» на нижній панелі «Життя» (чи клавіші M — чоловік, N — жінка) і клікніть по родючій землі біля лісу та води.\n\n" +
                            "• КРОК 2 — Спостерігайте за заснуванням села:\n" +
                            "  Щойно чоловік і жінка зустрінуться, вони розпалять вогнище, заснують поселення, почнуть збирати ягоди, рубати дерево, будувати хати й створювати сім’ї.\n\n" +
                            "• КРОК 3 — Керуйте часом і масштабом:\n" +
                            "  Використовуйте 1x–8x (або «» для перемотки) щоб бачити зміну поколінь. Перемикайтесь між виглядом «Планета», «Регіон» і «Поселення».\n\n" +
                            "• КРОК 4 — Вселяйтесь у людей:\n" +
                            "  Ви можете вселитися в будь-якого жителя! Клікніть по людині та натисніть «Вселитися» в її картці — гуляйте планетою від 3-ї/1-ї особи, працюйте, бийтеся, спілкуйтесь і творіть дива власноруч (Esc — вийти).";
                    case 1:
                        return
                            "ПОСЕЛЕННЯ, ГОСПОДАРСТВО ТА ЕПОХИ\n\n" +
                            "• Самостійний розвиток:\n" +
                            "  Поселенці самі будують хати, ферми, колодязі, загони, хліви, майстерні, школи, лікарні й бібліотеки у міру зростання населення та знань.\n\n" +
                            "• Худоба і пори року:\n" +
                            "  У теплі пори корови, вівці й кози пасуться в загонах на вулиці. Взимку худоба ховається у хлівах. Надлишок тварин продається караванами або йде на м’ясо.\n\n" +
                            "• Технології та епохи:\n" +
                            "  Мудреці відкривають нові технології (Вогонь, Землеробство, Скотарство, Писемність, Медицина, Металургія тощо), відкриваючи нові будівлі та епохи.\n\n" +
                            "• Порада:\n" +
                            "  Натисніть на поселення на лівій панелі, щоб побачити ресурси, пріоритети робіт, воїнів і дипломатію.";
                    case 2:
                        return
                            "СИЛИ БОГА ТА ВІРА\n\n" +
                            "• Як отримувати Віру:\n" +
                            "  Люди дають Віру, коли моляться біля вогнища чи у храмах, а також за виконання їхніх молитов і досягнення Цілей.\n\n" +
                            "• Нижня панель сил:\n" +
                            "  — Життя: створювати людей, благословляти плодючість, єднати пари, зцілювати хворих, влаштовувати свята або воскрешати померлих.\n" +
                            "  — Допомога: дарувати їжу/дерево, викликати дощ (взимку — сніг), надихати на знання.\n" +
                            "  — Будівництво й Будівлі: ставити пам’ятники, храми або потрібні споруди напряму.\n" +
                            "  — Планета й Гнів: змінювати рельєф, бити блискавкою, насилати метеорити, пожежі чи катастрофи.\n\n" +
                            "• Права кнопка миші (ПКМ) у будь-який момент скасовує обрану силу.";
                    case 3:
                        return
                            "ЛЮДИ, ВСЕЛЕННЯ ТА ПОТОЙБІЧЧЯ\n\n" +
                            "• Пряме керування:\n" +
                            "  Клікніть ЛКМ по будь-якому поселенцю, щоб відкрити його картку (потреби, риси, родовід, історія). Можна перетягнути людину ЛКМ на дерево, кущ чи будову, або відправити ПКМ у потрібне місце.\n\n" +
                            "• Режим від першої особи (Вселення):\n" +
                            "  У картці поселенця можна вселитися в нього, гуляти селом його очима, спілкуватися з мешканцями й творити дива особисто!\n\n" +
                            "• Карма, Рай і Пекло:\n" +
                            "  Добрі справи підвищують карму, злочини й підпали — знижують. Після смерті душі потрапляють у Рай або Пекло — натисніть «Рай» чи «Пекло» угорі, щоб відвідати й облаштувати потойбіччя!";
                    default:
                        return
                            "ОСНОВНЕ КЕРУВАННЯ ТА ГАРЯЧІ КЛАВІШІ\n\n" +
                            "• Камера:\n" +
                            "  WASD / Стрілки — рух по планеті\n" +
                            "  Колесо миші — наближення / віддалення\n" +
                            "  СКМ (затиснути) або Q / E — обертання камери\n" +
                            "  F — сфокусувати камеру на обраній людині\n\n" +
                            "• Взаємодія:\n" +
                            "  ЛКМ — вибір людини, будівлі, тварини чи статуї\n" +
                            "  Перетягнути людину ЛКМ — призначити на дерево, кущ чи будову\n" +
                            "  ПКМ — відправити людину / скасувати активну силу\n\n" +
                            "• Швидкі клавіші:\n" +
                            "  Space — Пауза / Продовжити\n" +
                            "  1, 2, 3, 4 — Швидкість 1x, 2x, 4x, 8x  |  5–8 — Прискорення\n" +
                            "  M / N — Швидко створити Чоловіка / Жінку  |  C — Створити плем'я\n" +
                            "  F1 — Відкрити/закрити це Навчання  |  F10 — Меню та збереження";
                }
            }
        }
    }
}
