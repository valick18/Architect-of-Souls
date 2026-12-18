using UnityEngine;
using VillageLife.Core;
using VillageLife.Interaction;

namespace VillageLife.UI
{
    public sealed partial class HudPanel
    {
        bool _tutorialOpen73;
        Rect _tutorialRect73;

        // Stage 84: Interactive Guided Tutorial (10 Lesson Groups + live pulsing button spotlights)
        int _tutLesson84 = -1;
        int _tutStep84;
        Rect _tutCoachRect84;
        Rect _tutRectCreateTribe84, _tutRectSpeed84, _tutRectZoom84, _tutRectFaith84;

        enum TutTarget84
        {
            None,
            CreateTribe,
            Zoom,
            Speed,
            Faith,
            GodBar,
            Windows,
            GoalsSidebar,
            Afterlife
        }

        struct TutStepDef84
        {
            public string TitleUk, TitleEn;
            public string BodyUk, BodyEn;
            public string ActionUk, ActionEn;
            public TutTarget84 Target;
            public string QuickActionId;
        }

        struct TutLessonDef84
        {
            public string Icon;
            public string TitleUk, TitleEn;
            public string SubUk, SubEn;
            public TutStepDef84[] Steps;
        }

        static TutLessonDef84[] _lessons84;

        static void EnsureLessons84()
        {
            if (_lessons84 != null) return;
            _lessons84 = new[]
            {
                new TutLessonDef84
                {
                    Icon = "man",
                    TitleUk = "1. Перші люди та плем'я",
                    TitleEn = "1. First Humans & Tribe",
                    SubUk = "Створення племені, пари «Авто», зум і час",
                    SubEn = "Create a tribe, Auto pairs, zoom & speed",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Створіть перше плем'я",
                            TitleEn = "Create Your First Tribe",
                            BodyUk = "Натисніть підсвічену кнопку «Створити плем'я (C)» угорі праворуч або оберіть «Людина → Авто (пари)» на нижній панелі «Життя» й клікніть по зеленій землі біля води.",
                            BodyEn = "Click the highlighted «Create Tribe (C)» button in the top-right, or pick «Person → Auto (pairs)» on the bottom Life bar and click lush green land near water.",
                            Target = TutTarget84.CreateTribe,
                            QuickActionId = "create_tribe",
                            ActionUk = "Запустити «Створити плем'я»",
                            ActionEn = "Start «Create Tribe»"
                        },
                        new TutStepDef84
                        {
                            TitleUk = "Наближайте й віддаляйте світ",
                            TitleEn = "Switch Camera Zoom",
                            BodyUk = "Використовуйте підсвічені кнопки «Планета / Регіон / Поселення» (або колесо миші та WASD), щоб бачити всю кулю або окремих жителів зблизька.",
                            BodyEn = "Use the highlighted «Planet / Region / Settlement» buttons (or mouse wheel + WASD) to switch smoothly from orbital view down to village life.",
                            Target = TutTarget84.Zoom
                        },
                        new TutStepDef84
                        {
                            TitleUk = "Керуйте швидкістю часу",
                            TitleEn = "Control Time & Speed",
                            BodyUk = "Натисніть «2x», «4x» або «8x» угорі (чи «» для швидкої перемотки поколінь), щоб побачити ріст села та відкриття технологій. Space — пауза.",
                            BodyEn = "Click «2x», «4x», or «8x» above (or «» for fast-forward) to watch generations build huts, raise families, and discover tech. Press Space to pause.",
                            Target = TutTarget84.Speed
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "rain",
                    TitleUk = "2. Сили Бога, дощ і віра",
                    TitleEn = "2. God Powers, Rain & Faith",
                    SubUk = "Як накопичувати віру і творити дива",
                    SubEn = "Earn Faith and cast miracles on the world",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Запас Віри",
                            TitleEn = "Your Faith Pool",
                            BodyUk = "Смужка «Віра» вгорі — ваша божественна енергія. Вона росте, коли люди моляться біля вогнищ і храмів, а також коли ви виконуєте цілі та молитви.",
                            BodyEn = "The «Faith» bar at the top is your divine energy. It refills as villagers pray at campfires and shrines, and whenever you complete goals or answer prayers.",
                            Target = TutTarget84.Faith
                        },
                        new TutStepDef84
                        {
                            TitleUk = "Нижня панель Сил Бога",
                            TitleEn = "Bottom Divine Powers Bar",
                            BodyUk = "Унизу розташовані вкладки: «Життя», «Допомога», «Будівництво», «Планета», «Гнів» і «Будівлі». Клацніть силу й застосуйте на землі (ПКМ — скасувати).",
                            BodyEn = "At the bottom are your power tabs: Life, Aid, Construction, Planet, Wrath, and Buildings. Pick a power and click the land (RMB cancels).",
                            Target = TutTarget84.GodBar,
                            QuickActionId = "show_god",
                            ActionUk = "Показати панель «Сили бога»",
                            ActionEn = "Show «Divine Powers» Bar"
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "build",
                    TitleUk = "3. Будівництво, ліси і знесення",
                    TitleEn = "3. Building, Forests & Demolish",
                    SubUk = "Посадка гаїв, перенесення і знесення будівель",
                    SubEn = "Plant groves, move & demolish buildings",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Посадка лісу (Plant Grove)",
                            TitleEn = "Plant Grove (Auto Trees)",
                            BodyUk = "У вкладці «Допомога» оберіть «Посадити гай» — дерева одразу ставляться в режимі «Авто» (або оберіть дуб, березу, ялину, пальму на підпанелі).",
                            BodyEn = "In the Aid tab click «Plant Grove» — trees are ready to plant immediately in Auto mode (or pick Oak, Birch, Spruce, Palm from the sub-bar).",
                            Target = TutTarget84.GodBar,
                            QuickActionId = "show_god",
                            ActionUk = "Відкрити нижню панель",
                            ActionEn = "Open Bottom Bar"
                        },
                        new TutStepDef84
                        {
                            TitleUk = "Перенесення та знесення будівель",
                            TitleEn = "Move & Demolish Buildings",
                            BodyUk = "У вкладці «Будівництво» в самому кінці списку є «Знести будівлю» (клік + повторний клік для підтвердження), а поруч — «Перенести будівлю».",
                            BodyEn = "In the Construction tab, «Demolish Building» is placed at the very end for quick access (click twice to confirm), alongside «Move Building».",
                            Target = TutTarget84.GodBar
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "mountain",
                    TitleUk = "4. Рельєф, річки та клімат",
                    TitleEn = "4. Terrain, Rivers & Climate",
                    SubUk = "Підняття суші, гори, озера, спека й холод",
                    SubEn = "Sculpt land, mountains, lakes, heat & snow",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Інструменти планети",
                            TitleEn = "Planet Sculpting Tools",
                            BodyUk = "Відкрийте вкладку «Планета» внизу: тут можна підіймати й опускати сушу, створювати гори, плато, озера, річки, родючі ґрунти та змінювати клімат.",
                            BodyEn = "Open the «Planet» tab at the bottom to raise/lower land, sculpt mountains, plateaus, lakes, rivers, fertile soil, and shift temperature.",
                            Target = TutTarget84.GodBar,
                            QuickActionId = "show_god",
                            ActionUk = "Показати панель «Сили бога»",
                            ActionEn = "Show «Divine Powers» Bar"
                        },
                        new TutStepDef84
                        {
                            TitleUk = "Стихійні лиха (Гнів)",
                            TitleEn = "Disasters & Wrath",
                            BodyUk = "У вкладці «Гнів» доступні блискавка, метеорит, ураган, пожежа, землетрус, чума й хижаки. Вони загартовують цивілізацію та приносять віру страху.",
                            BodyEn = "The «Wrath» tab holds lightning, meteors, hurricanes, wildfires, earthquakes, plagues, and predators — testing settlements and granting fear faith.",
                            Target = TutTarget84.GodBar
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "enlighten",
                    TitleUk = "5. Технології та епохи (T)",
                    TitleEn = "5. Tech Tree & Eras (T)",
                    SubUk = "Дерево технологій від вогню до космосу",
                    SubEn = "Technology Tree from Fire to Spaceflight",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Головне меню «Вікна»",
                            TitleEn = "The «Windows» Menu",
                            BodyUk = "Натисніть «Вікна ▼» у лівому верхньому кутку — звідси вмикаються Карта світу, Сповіщення, Цілі та всі великі вікна цивілізації.",
                            BodyEn = "Click «Windows ▼» at the top-left to toggle World Map Legend, Notifications, Goals, and open all civilization windows.",
                            Target = TutTarget84.Windows
                        },
                        new TutStepDef84
                        {
                            TitleUk = "Дерево технологій (T)",
                            TitleEn = "Technology Tree (T)",
                            BodyUk = "Відкрийте Дерево технологій клавішею T. Наводьте мишу на картки, щоб бачити вимоги та відкриті будівлі й зброю всіх епох!",
                            BodyEn = "Open the Technology Tree with key T. Hover any tech card to inspect prerequisites and unlocked buildings & gear across all eras!",
                            Target = TutTarget84.Windows,
                            QuickActionId = "open_tech",
                            ActionUk = "Відкрити Технології (T)",
                            ActionEn = "Open Technologies (T)"
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "fight",
                    TitleUk = "6. Вселення в жителя",
                    TitleEn = "6. Possess Any Villager",
                    SubUk = "Прогулянка від 3-ї особи, праця, бій і дива",
                    SubEn = "3rd-person control, combat & miracles",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Оберіть будь-яку людину",
                            TitleEn = "Select Any Villager",
                            BodyUk = "Наблизьтесь до поселення (кнопка «Поселення» вгорі) і клацніть ЛКМ по будь-якому жителю, щоб відкрити його картку.",
                            BodyEn = "Zoom into a village («Settlement» button above) and Left-Click any villager to open their character card.",
                            Target = TutTarget84.Zoom
                        },
                        new TutStepDef84
                        {
                            TitleUk = "Увійдіть у тіло («Вселитися»)",
                            TitleEn = "Enter Their Body («Possess»)",
                            BodyUk = "У картці жителя натисніть «Вселитися». Керуйте WASD, бийте/добувайте на ЛКМ, творіть дива від його імені. Esc або G — вихід у режим Бога.",
                            BodyEn = "Click «Possess» on the villager's card. Move with WASD, gather/attack with LMB, cast miracles in person. Press Esc or G to return to God view.",
                            Target = TutTarget84.None
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "shrine",
                    TitleUk = "7. Молитви та Цілі світу (P)",
                    TitleEn = "7. Prayers & World Goals (P)",
                    SubUk = "Вкладки праворуч, нагороди вірою та прохання",
                    SubEn = "Right sidebar tabs, faith rewards & requests",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Права панель «Цілі та Молитви»",
                            TitleEn = "Right Sidebar: Goals & Prayers",
                            BodyUk = "Праворуч розташована панель із двома вкладками: «Цілі» (прогрес світу і нагороди вірою) та «Молитви» (прохання поселень). Клік по молитві фокусує камеру!",
                            BodyEn = "On the right is your 2-tab sidebar: «Goals» (milestones & faith rewards) and «Prayers» (settlement requests). Click any prayer to focus camera!",
                            Target = TutTarget84.GoalsSidebar,
                            QuickActionId = "open_prayers",
                            ActionUk = "Відкрити Молитви (P)",
                            ActionEn = "Open Prayers (P)"
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "castle",
                    TitleUk = "8. Королівство і династії (K)",
                    TitleEn = "8. Kingdom & Dynasties (K)",
                    SubUk = "Правитель, портрети родини, спадкоємці й бунти",
                    SubEn = "Ruler, royal family portraits, heirs & unrest",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Вікно «Королівство і влада (K)»",
                            TitleEn = "Kingdom & Rule Window (K)",
                            BodyUk = "Натисніть K, щоб бачити правителя, стабільність, податки, невдоволення та портрети королівської родини. Клік по обличчю показує детальне досьє!",
                            BodyEn = "Press K to inspect each realm's ruler, stability, taxes, unrest, and royal family portraits. Click any face to view their detailed dossier!",
                            Target = TutTarget84.Windows,
                            QuickActionId = "open_kingdom",
                            ActionUk = "Відкрити Королівство (K)",
                            ActionEn = "Open Kingdom (K)"
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "reconcile",
                    TitleUk = "9. Дипломатія, торгівля і війни (L)",
                    TitleEn = "9. Diplomacy, Trade & Wars (L)",
                    SubUk = "Воля бога, союзи, каравани, війни й полонені",
                    SubEn = "Divine Will, alliances, caravans, wars & captives",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Вікно «Дипломатія й війни (L)»",
                            TitleEn = "Diplomacy & Wars Window (L)",
                            BodyUk = "Натисніть L, щоб керувати законами й призовом у «Волі бога», бачити скарбницю та силу війська, мирити або зіштовхувати сусідів і стежити за прогнозами.",
                            BodyEn = "Press L to set laws & war draft in «Divine Will», inspect treasury & military strength, broker peace or incite wars, and check diplomatic forecasts.",
                            Target = TutTarget84.Windows,
                            QuickActionId = "open_diplomacy",
                            ActionUk = "Відкрити Дипломатію (L)",
                            ActionEn = "Open Diplomacy (L)"
                        }
                    }
                },
                new TutLessonDef84
                {
                    Icon = "rocket",
                    TitleUk = "10. Рай, Пекло, Космос і клавіші",
                    TitleEn = "10. Afterlife, Space & Hotkeys",
                    SubUk = "Потойбіччя, колонія на Місяці та швидкі кнопки",
                    SubEn = "Heaven/Hell, Lunar Colony & essential shortcuts",
                    Steps = new[]
                    {
                        new TutStepDef84
                        {
                            TitleUk = "Рай та Пекло",
                            TitleEn = "Heaven & Hell Realms",
                            BodyUk = "Угорі по центру показується кількість душ у Раю та Пеклі. Клацніть по них, щоб особисто завітати в потойбічні світи!",
                            BodyEn = "At the top center you can see souls in Heaven and Hell. Click either pill anytime to visit the afterlife realms directly!",
                            Target = TutTarget84.Afterlife
                        },
                        new TutStepDef84
                        {
                            TitleUk = "Найкорисніші гарячі клавіші",
                            TitleEn = "Essential Hotkeys",
                            BodyUk = "Space — пауза · 1–4 — швидкість 1x–8x · C — плем'я · M/N — чоловік/жінка · T — технології · K — королівство · L — дипломатія · P — молитви · F1 — навчання · F10 — меню.",
                            BodyEn = "Space — pause · 1–4 — speed 1x–8x · C — tribe · M/N — man/woman · T — tech tree · K — kingdom · L — diplomacy · P — prayers · F1 — tutorial · F10 — menu.",
                            Target = TutTarget84.None
                        }
                    }
                }
            };
        }

        void ToggleTutorial73()
        {
            if (_tutLesson84 >= 0)
            {
                _tutLesson84 = -1;
                _tutorialOpen73 = true;
                return;
            }
            _tutorialOpen73 = !_tutorialOpen73;
            if (_tutorialOpen73) GameplayAnalytics74.TrackEvent("TutorialOpen");
        }

        void DrawTutorialWindow73(float w, float h)
        {
            EnsureLessons84();
            if (_tutLesson84 >= 0)
            {
                DrawGuidedCoach84(w, h);
                return;
            }
            if (!_tutorialOpen73) return;

            float pw = Mathf.Min(760f, w - 40f);
            float ph = Mathf.Min(600f, h - 76f);
            _tutorialRect73 = new Rect((w - pw) * 0.5f, Mathf.Max(52f, (h - ph) * 0.5f), pw, ph);

            GUI.Box(_tutorialRect73, GUIContent.none, UiStyles.Panel);
            UiStyles.Swatch(new Rect(_tutorialRect73.x + 2f, _tutorialRect73.y + 2f, pw - 4f, 44f), new Color(0.09f, 0.13f, 0.23f, 0.99f));
            UiStyles.Swatch(new Rect(_tutorialRect73.x + 2f, _tutorialRect73.y + 46f, pw - 4f, 2f), new Color(0.88f, 0.70f, 0.28f, 0.88f));

            float x0 = _tutorialRect73.x + 18f;
            float innerW = pw - 36f;
            GUI.Label(new Rect(x0, _tutorialRect73.y + 11f, innerW - 92f, 28f),
                Loc.T("Навчання — оберіть тему для інтерактивних підказок", "Tutorial — Choose a Guided Lesson"),
                UiStyles.Title);
            if (GUI.Button(new Rect(_tutorialRect73.xMax - 94f, _tutorialRect73.y + 10f, 78f, 26f), Loc.T("Закрити", "Close"), UiStyles.Button))
            {
                _tutorialOpen73 = false;
                return;
            }

            float y = _tutorialRect73.y + 56f;
            GUI.Label(new Rect(x0, y, innerW, 22f),
                Loc.T("Оберіть будь-який із 10 уроків — вікно згорнеться й підсвітить потрібні кнопки прямо на екрані:",
                      "Pick any of the 10 lessons — the guide will minimize and highlight the exact buttons to click on screen:"),
                UiStyles.Small);
            y += 28f;

            // 2 columns x 5 rows of compact Lesson Group Cards
            float gapX = 12f, gapY = 9f;
            float cardW = (innerW - gapX) * 0.5f;
            float availH = _tutorialRect73.yMax - y - 14f;
            float cardH = Mathf.Clamp((availH - gapY * 4f) / 5f, 82f, 94f);
            for (int i = 0; i < _lessons84.Length; i++)
            {
                var l = _lessons84[i];
                int col = i % 2;
                int row = i / 2;
                Rect cr = new Rect(x0 + col * (cardW + gapX), y + row * (cardH + gapY), cardW, cardH);

                UiStyles.Swatch(cr, new Color(0.84f, 0.68f, 0.34f, 0.44f));
                UiStyles.Swatch(new Rect(cr.x + 1f, cr.y + 1f, cr.width - 2f, cr.height - 2f), new Color(0.08f, 0.12f, 0.21f, 0.98f));

                Icons.Draw(new Rect(cr.x + 10f, cr.y + (cardH - 42f) * 0.5f, 42f, 42f), l.Icon);
                GUI.Label(new Rect(cr.x + 60f, cr.y + 7f, cr.width - 68f, 22f), Loc.T(l.TitleUk, l.TitleEn), UiStyles.Header);
                GUI.Label(new Rect(cr.x + 60f, cr.y + 28f, cr.width - 68f, 32f), Loc.T(l.SubUk, l.SubEn), UiStyles.Small);

                if (GUI.Button(new Rect(cr.xMax - 118f, cr.yMax - 28f, 108f, 22f),
                    Loc.T("Почати (" + l.Steps.Length + ") →", "Start (" + l.Steps.Length + ") →"), UiStyles.ButtonActive))
                {
                    _tutLesson84 = i;
                    _tutStep84 = 0;
                    _tutorialOpen73 = false;
                }
            }
        }

        void DrawGuidedCoach84(float w, float h)
        {
            if (_tutLesson84 < 0 || _tutLesson84 >= _lessons84.Length) { _tutLesson84 = -1; return; }
            var lesson = _lessons84[_tutLesson84];
            _tutStep84 = Mathf.Clamp(_tutStep84, 0, lesson.Steps.Length - 1);
            var step = lesson.Steps[_tutStep84];

            Rect targetRect = ResolveTutTargetRect84(step.Target, w, h);
            if (targetRect.width > 0f && targetRect.height > 0f)
                DrawPulsingSpotlight84(targetRect);

            float cw = Mathf.Min(490f, w - 40f);
            bool hasQuick = !string.IsNullOrEmpty(step.QuickActionId);
            float ch = hasQuick ? 184f : 154f;
            float cx = (w - cw) * 0.5f;
            float cy = 98f;
            _tutCoachRect84 = new Rect(cx, cy, cw, ch);

            GUI.Box(_tutCoachRect84, GUIContent.none, UiStyles.Panel);
            UiStyles.Swatch(new Rect(cx + 2f, cy + 2f, cw - 4f, 3f), new Color(0.98f, 0.78f, 0.30f, 0.95f));

            Icons.Draw(new Rect(cx + 12f, cy + 12f, 32f, 32f), lesson.Icon);
            GUI.Label(new Rect(cx + 50f, cy + 10f, cw - 92f, 22f),
                Loc.T(step.TitleUk, step.TitleEn), UiStyles.Header);
            GUI.Label(new Rect(cx + 50f, cy + 32f, cw - 92f, 20f),
                Loc.T(lesson.TitleUk, lesson.TitleEn) + " · " + Loc.T("Крок ", "Step ") + (_tutStep84 + 1) + "/" + lesson.Steps.Length,
                UiStyles.Small);

            if (GUI.Button(new Rect(cx + cw - 34f, cy + 10f, 24f, 24f), "×", UiStyles.Button))
            {
                _tutLesson84 = -1;
                return;
            }

            GUI.Label(new Rect(cx + 14f, cy + 56f, cw - 28f, 60f), Loc.T(step.BodyUk, step.BodyEn), UiStyles.Small);

            if (hasQuick)
            {
                if (GUI.Button(new Rect(cx + 14f, cy + ch - 66f, cw - 28f, 26f), Loc.T(step.ActionUk, step.ActionEn), UiStyles.ButtonActive))
                    RunTutQuickAction84(step.QuickActionId);
            }

            float by = cy + ch - 34f;
            if (GUI.Button(new Rect(cx + 14f, by, 122f, 24f), Loc.T("☰ Усі уроки", "☰ All Lessons"), UiStyles.Button))
            {
                _tutLesson84 = -1;
                _tutorialOpen73 = true;
                return;
            }

            GUI.enabled = _tutStep84 > 0;
            if (GUI.Button(new Rect(cx + cw - 216f, by, 92f, 24f), Loc.T("← Назад", "← Back"), UiStyles.Button))
                _tutStep84--;
            GUI.enabled = true;

            if (_tutStep84 < lesson.Steps.Length - 1)
            {
                if (GUI.Button(new Rect(cx + cw - 118f, by, 104f, 24f), Loc.T("Далі →", "Next →"), UiStyles.ButtonActive))
                    _tutStep84++;
            }
            else
            {
                if (GUI.Button(new Rect(cx + cw - 118f, by, 104f, 24f), Loc.T("Готово ✓", "Done ✓"), UiStyles.ButtonActive))
                    _tutLesson84 = -1;
            }
        }

        Rect ResolveTutTargetRect84(TutTarget84 target, float w, float h)
        {
            switch (target)
            {
                case TutTarget84.CreateTribe:  return _tutRectCreateTribe84;
                case TutTarget84.Zoom:         return _tutRectZoom84;
                case TutTarget84.Speed:        return _tutRectSpeed84;
                case TutTarget84.Faith:        return _tutRectFaith84;
                case TutTarget84.Windows:      return WindowsButtonRect31;
                case TutTarget84.GodBar:
                {
                    var gr = GodPanel.LastPanelRect84;
                    return gr.width > 1f ? gr : new Rect(w * 0.5f - 460f, h - 146f, 920f, 122f);
                }
                case TutTarget84.GoalsSidebar:
                {
                    var sr = GoalsPanel.LastPanelRect84;
                    return sr.width > 1f ? sr : new Rect(w - 350f, 56f, 340f, 240f);
                }
                case TutTarget84.Afterlife:
                {
                    var ar = AfterlifePanel55.LastBarRect84;
                    return ar.width > 1f ? ar : new Rect((w - 300f) * 0.5f, 50f, 300f, 44f);
                }
                default: return Rect.zero;
            }
        }

        static void DrawPulsingSpotlight84(Rect r)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f);
            float expand = Mathf.Lerp(2f, 6f, pulse);
            Rect outer = new Rect(r.x - expand, r.y - expand, r.width + expand * 2f, r.height + expand * 2f);
            Color c = new Color(1.00f, 0.82f, 0.24f, Mathf.Lerp(0.65f, 1.00f, pulse));
            float t = 3f;
            UiStyles.Swatch(new Rect(outer.x, outer.y, outer.width, t), c);
            UiStyles.Swatch(new Rect(outer.x, outer.yMax - t, outer.width, t), c);
            UiStyles.Swatch(new Rect(outer.x, outer.y, t, outer.height), c);
            UiStyles.Swatch(new Rect(outer.xMax - t, outer.y, t, outer.height), c);
        }

        void RunTutQuickAction84(string id)
        {
            switch (id)
            {
                case "create_tribe":
                    if (_interaction != null) _interaction.BeginCreateLife();
                    break;
                case "show_god":
                    UiPanels.Show("god");
                    break;
                case "open_tech":
                    if (TechPanel.Instance != null) TechPanel.Instance.Visible = true;
                    break;
                case "open_prayers":
                    if (PrayersPanel.Instance != null) PrayersPanel.Instance.Toggle();
                    break;
                case "open_kingdom":
                    if (MonarchyPanel.Instance != null && !MonarchyPanel.Instance.Visible) MonarchyPanel.Instance.Toggle();
                    break;
                case "open_diplomacy":
                    if (DiplomacyPanel.Instance != null) DiplomacyPanel.Instance.Visible = true;
                    break;
            }
        }
    }
}
