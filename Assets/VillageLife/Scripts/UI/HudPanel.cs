using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Interaction;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>Top bar (population, date, season, local time, weather, faith, speed, zoom levels), settlement list
    /// with the focused settlement's economy and priorities, on-planet markers, toasts, hover info, first-steps hint.</summary>
    public sealed partial class HudPanel : MonoBehaviour, IUiPanel
    {
        SimulationClock _clock;
        SettlementManager _settlements;
        PlanetCamera _camera;
        InteractionController _interaction;
        Rect _top, _list, _speedStrip;
        readonly List<Rect> _markerRects = new List<Rect>();
        float _fps = 60f;

        static readonly string[] LevelLabels = { "Планета", "Регіон", "Поселення" };
        static readonly string[] SeasonNames = { "Весна", "Літо", "Осінь", "Зима" };

        static HudPanel _inst90;
        public static bool IsTutorialOpen90 => _inst90 != null && (_inst90._tutorialOpen73 || _inst90._tutLesson84 >= 0);
        public static void CloseTutorial90()
        {
            if (_inst90 == null) return;
            _inst90._tutorialOpen73 = false;
            _inst90._tutLesson84 = -1;
        }

        public void Init(SimulationClock clock, SettlementManager settlements, PlanetCamera camera, InteractionController interaction)
        {
            _inst90 = this;
            _clock = clock;
            _settlements = settlements;
            _camera = camera;
            _interaction = interaction;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);

        bool _ignoringMarkersForToasts91;

        public bool ContainsPointer(Vector2 p)
        {
            if (_top.Contains(p) || _list.Contains(p) || _speedStrip.Contains(p)) return true;
            if (_tutorialOpen73 && _tutorialRect73.Contains(p)) return true;
            if (_tutLesson84 >= 0 && _tutCoachRect84.Contains(p)) return true;
            if (_windowsOpen && _windowsRect.Contains(p)) return true;
            for (int i = 0; i < _toastRects.Count; i++) if (_toastRects[i].Contains(p)) return true;
            if (!_ignoringMarkersForToasts91)
                for (int i = 0; i < _markerRects.Count; i++) if (_markerRects[i].Contains(p)) return true;
            return false;
        }

        void Update()
        {
            UiPanels.Commit();   // Stage 12: windows closed / opened last frame
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            _fps = Mathf.Lerp(_fps, 1f / dt, 0.05f);
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) ToggleTutorial73();
            if ((_tutorialOpen73 || _tutLesson84 >= 0) && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                _tutorialOpen73 = false;
                _tutLesson84 = -1;
            }
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (VillageLife.UI.SaveMenuPanel.Instance != null && VillageLife.UI.SaveMenuPanel.Instance.IsOpen) return; // Stage 90: never draw tutorial behind Pause Menu overlay
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife) return;   // Stage 56: full unobstructed 3D Heaven/Hell view
            if (VillageLife.Rocketry.SpaceProgram74.IsViewingMoon) return;        // Stage 74: full unobstructed 3D Lunar Colony view
            if (_clock == null) return;
            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = (_windowsOpen || _tutorialOpen73) ? -25 : 0;   // Stage 31/90: «Вікна» and Tutorial sit above other IMGUI panels
            float w = UiScale.VirtualWidth, h = UiScale.VirtualHeight;
            var focus = _settlements.NearestSettlement(_camera.FocusDirection, 150f);
            DrawTopBar(w, focus);
            bool body = VillageLife.Possession.PossessionController.Instance != null && VillageLife.Possession.PossessionController.Instance.HudActive;   // Stage 15: in a human body only the top bar and the news stay
            // Stage 49: while «Вікна» dropdown is open, disable clicks on panels underneath so clicks never leak through to settlement buttons
            bool prevEnabled = GUI.enabled;
            if (_windowsOpen) GUI.enabled = false;
            if (!UiPanels.IsHidden("settlements") && !body)
            {
                DrawSettlementList(focus);
                UiPanels.CloseButton(_list, "settlements");
            }
            else _list = Rect.zero;
            if (!body) DrawMarkers(); else _markerRects.Clear();
            _toastRects.Clear();
            // Stage 84: Never dim world notifications with GUI.enabled=false when «Вікна» or other windows are open!
            GUI.enabled = prevEnabled;
            if (!UiPanels.IsHidden("toasts")) DrawToasts(h);
            if (_windowsOpen) GUI.enabled = false;
            DrawHover();
            if (!body) DrawFirstSteps(w, h);
            GUI.enabled = prevEnabled;
            DrawWindowsMenu();
            DrawTutorialWindow73(w, h);
            if (!UiPanels.IsHidden("hints") && !body)   // Stage 16: place and size chosen in the settings
            {
                var hr = HintSettings.Draw(
                    Loc.Tr("ЛКМ: вибір людини чи будівлі / перетягнути людину на дерево, кущ чи будову · ПКМ: відправити / скасувати силу · Колесо: масштаб · СКМ, Q/E: обертання · WASD · Space: пауза · M/N: чоловік/жінка · клік по кладовищу: поховані · FPS ") + _fps.ToString("0"),
                    Loc.Tr("ЛКМ вибір · ПКМ відправити · Колесо масштаб · Q/E обертання · Space пауза · M/N люди"),
                    w, h, new Rect(w - 1060f, h - 26f, 1050f, 24f), true);
                if (hr.width > 0f) _toastRects.Add(hr);
            }
        }

        void DrawTopBar(float w, SettlementData focus)
        {
            _top = new Rect(0f, 0f, w, 46f);
            GUI.Box(_top, GUIContent.none, UiStyles.Panel);
            var t = _clock.State;
            float local = SphericalMath.LocalSolarHour(t.HourOfDay, _camera.FocusDirection);
            int hh = (int)local, mm = (int)((local - hh) * 60f);
            string weather = focus != null ? (focus.IsRaining ? Loc.T(t.Season == Season.Winter ? " · Сніг" : " · Дощ", t.Season == Season.Winter ? " · Snow" : " · Rain") : Loc.Tr(" · Ясно")) : "";
            string people = Loc.Tr("Населення:") + " " + _settlements.TotalPopulation + "   " + Loc.Tr("Поселень:") + " " + _settlements.Settlements.Count;
            string when = Loc.Tr("День ") + t.Day + " · " + Loc.Tr("Рік ") + t.Year + " · " + Loc.Tr(SeasonNames[(int)t.Season]) + "   " + hh.ToString("00") + ":" + mm.ToString("00") + weather;
            if (GUI.Button(WindowsButtonRect31, Loc.Tr(_windowsOpen ? "Вікна ▲" : "Вікна ▼"), _windowsOpen ? UiStyles.ButtonActive : UiStyles.Button)) _windowsOpen = !_windowsOpen;

            // Fix pack (UI): the right-hand group is laid out from the right edge with measured widths. Before, every
            // block had a fixed offset from the right edge (w-1236, w-990, ...): the faith value ran into the "Планета"
            // button, and below ~1700 virtual px the info line got a tiny slot, switched to a dim wrapping style and its
            // second line fell out of the bar. Now the info line gets all the room left of the buttons, in bright text,
            // on one line, or on two lines (population / date and time) when one does not fit; on narrow screens the
            // buttons use short captions first.
            var god = _interaction.God;
            string faithText = god.Faith.ToString("0") + "/" + god.MaxFaith.ToString("0");
            float faithValueW = Mathf.Ceil(UiStyles.Measure(UiStyles.TopInfoSmall, faithText).x) + 6f;
            float twoLines = Mathf.Max(UiStyles.Measure(UiStyles.TopInfoSmall, people).x, UiStyles.Measure(UiStyles.TopInfoSmall, when).x);
            bool compact = w - InfoLeft - 10f - RightGroupWidth(false, faithValueW) < twoLines;

            float x = w - 10f;
            float lifeW = compact ? 112f : 160f;
            x -= lifeW;
            _tutRectCreateTribe84 = new Rect(x, 8f, lifeW, 30f);
            var lifeStyle = _interaction.Mode == InteractionMode.CreateLife ? UiStyles.ButtonActive : UiStyles.Button;
            if (GUI.Button(_tutRectCreateTribe84, Loc.Tr(compact ? "Плем'я (C)" : "Створити плем'я (C)"), lifeStyle))
            {
                if (_interaction.Mode == InteractionMode.CreateLife) _interaction.CancelCreateLife(); else _interaction.BeginCreateLife();
            }
            x -= 12f + SpeedGroupWidth;
            _tutRectSpeed84 = new Rect(x, 8f, SpeedGroupWidth, 30f);
            DrawSpeedControls(x, w, t);
            float lvW = compact ? 70f : 80f;
            float zoomGroupW = 3f * (lvW + 2f) - 2f;
            x -= 10f + zoomGroupW;
            _tutRectZoom84 = new Rect(x, 8f, zoomGroupW, 30f);
            for (int i = 0; i < LevelLabels.Length; i++)
                if (GUI.Button(new Rect(x + i * (lvW + 2f), 8f, lvW, 30f), Loc.Tr(LevelLabels[i]), (int)_camera.Level == i ? UiStyles.ButtonActive : UiStyles.Button))
                    _camera.SetLevel((ZoomLevel)i);

            float barW = compact ? 58f : 86f;
            float faithGroupW = 50f + barW + 6f + faithValueW;
            x -= 10f + faithGroupW;
            _tutRectFaith84 = new Rect(x, 8f, faithGroupW, 30f);
            GUI.Label(new Rect(x, 11f, 48f, 24f), Loc.T("Віра", "Faith"), UiStyles.Header);
            UiStyles.Bar(new Rect(x + 50f, 17f, barW, 12f), god.Faith / Mathf.Max(1f, god.MaxFaith), new Color(1f, 0.85f, 0.35f));
            GUI.Label(new Rect(x + 50f + barW + 6f, 11f, faithValueW, 24f), faithText, UiStyles.TopInfoSmall);

            // Stage 49: unified Menu (F10) button + Stage 73 (report 173442): Tutorial / Guide button (F1)
            float menuW = compact ? 68f : 88f;
            x -= 8f + menuW;
            if (GUI.Button(new Rect(x, 8f, menuW, 30f), Loc.Tr(compact ? "Меню" : "Меню (Esc)"), UiStyles.Button) && SaveMenuPanel.Instance != null) SaveMenuPanel.Instance.Toggle();

            float tutW = compact ? 70f : 88f;
            x -= 5f + tutW;
            if (GUI.Button(new Rect(x, 8f, tutW, 30f), Loc.T(compact ? "? Гід" : "? Навчання", compact ? "? Help" : "? Tutorial"), _tutorialOpen73 ? UiStyles.ButtonActive : UiStyles.Button))
                ToggleTutorial73();

            // Stage 90: Planetary Map unlocks ONLY after first trip to a moon AND researching InterplanetaryFlight!
            var mp90 = VillageLife.Rocketry.MultiPlanetManager90.Instance;
            if (mp90 != null && mp90.IsPlanetaryMapUnlocked90())
            {
                float plW = compact ? 110f : 132f;
                x -= 5f + plW;
                string plLbl = Loc.T("Планетарна карта", "Planetary Map");
                if (GUI.Button(new Rect(x, 8f, plW, 30f), plLbl, !mp90.IsOnHomePlanet ? UiStyles.ButtonActive : UiStyles.Button))
                    UniversePanel.Instance?.OpenInGamePlanetaryMap90();
            }

            // Stage 90 (report 132853): when on a non-home planet, show planet & terraforming % right in the top info bar + compact Home button (zero floating center bar overlapping Heaven/Hell!)
            if (mp90 != null && !mp90.IsOnHomePlanet)
            {
                float homeW = compact ? 86f : 108f;
                x -= 5f + homeW;
                if (GUI.Button(new Rect(x, 8f, homeW, 30f), Loc.T("← Додому", "← Home"), UiStyles.ButtonActive))
                    mp90.SwitchToHomePlanet();
                var pRec = mp90.GetRecord(mp90.CurrentPlanetIndex);
                int pct = pRec != null ? Mathf.RoundToInt(pRec.Terraforming01 * 100f) : 0;
                people += $"  ·  {mp90.CurrentPlanetName()} ({pct}%)";
            }

            // Stage 74 (report 223323): Moon Colony switcher button (appears once Rocketry is unlocked or Lunar Colony exists!)
            var sp74 = VillageLife.Rocketry.SpaceProgram74.Instance;
            if (sp74 != null && sp74.HasAnySpaceportOrColony())
            {
                float moonW = compact ? 88f : 112f;
                x -= 5f + moonW;
                string moonLbl = sp74.ColonyFounded
                    ? Loc.T("На Місяць (" + sp74.ColonistCount + ")", "Visit Moon (" + sp74.ColonistCount + ")")
                    : Loc.T("Ракета " + Mathf.RoundToInt(sp74.LoadProgress01 * 100f) + "%", "Rocket " + Mathf.RoundToInt(sp74.LoadProgress01 * 100f) + "%");
                if (GUI.Button(new Rect(x, 8f, moonW, 30f), moonLbl, (sp74.ColonyFounded || VillageLife.Rocketry.SpaceProgram74.IsViewingMoon) ? UiStyles.ButtonActive : UiStyles.Button))
                    sp74.ToggleMoonView();
            }

            DrawTopInfo(new Rect(InfoLeft, 0f, x - 10f - InfoLeft, 46f), people, when);
        }

        // Fix pack (UI): top bar geometry (see DrawTopBar)
        const float InfoLeft = 110f;
        const float SpeedGroupWidth = 56f + (SimulationTime.NormalSpeedCount - 1) * 40f + 62f;   // DrawSpeedControls: pause, 1x..8x, "»"

        /// <summary>Fix pack (UI): width of the right-hand group of the top bar, from the tutorial button to the right edge.</summary>
        static float RightGroupWidth(bool compact, float faithValueW)
        {
            float life = compact ? 112f : 160f, lv = compact ? 82f : 92f, bar = compact ? 70f : 130f;
            float menu = compact ? 76f : 112f, tut = compact ? 82f : 108f;
            return 10f + life + 12f + SpeedGroupWidth + 12f + (3f * (lv + 2f) - 2f) + 14f + (42f + bar + 6f + faithValueW) + 12f + menu + 6f + tut;
        }

        /// <summary>Fix pack (UI): population, date, season, local time and weather: one line in the normal size, one line
        /// in the small size, or two small lines; always bright and clipped at the edge of its slot (never under a button).</summary>
        static void DrawTopInfo(Rect r, string people, string when)
        {
            if (r.width < 40f) return;
            string one = people + "   ·   " + when;
            if (UiStyles.Measure(UiStyles.TopInfo, one).x <= r.width) { GUI.Label(new Rect(r.x, 10f, r.width, 26f), one, UiStyles.TopInfo); return; }
            if (UiStyles.Measure(UiStyles.TopInfoSmall, one).x <= r.width) { GUI.Label(new Rect(r.x, 11f, r.width, 24f), one, UiStyles.TopInfoSmall); return; }
            GUI.Label(new Rect(r.x, 3f, r.width, 20f), people, UiStyles.TopInfoSmall);
            GUI.Label(new Rect(r.x, 22f, r.width, 20f), when, UiStyles.TopInfoSmall);
        }

        /// <summary>Pause, 1x..8x and "»" (opens TimeControlPanel; shows 16x..128x or the skip progress), plus a small
        /// status strip under the top bar while skipping or when the measured speed is well below the requested one.</summary>
        void DrawSpeedControls(float x, float w, SimulationTime t)
        {
            bool skipping = _clock.IsSkipping;
            if (GUI.Button(new Rect(x, 8f, 54f, 30f), Loc.Tr(SimulationTime.SpeedLabelOf(0)), t.IsPaused ? UiStyles.ButtonActive : UiStyles.Button))
                t.SetSpeedIndex(0);
            for (int i = 1; i < SimulationTime.NormalSpeedCount; i++)
                if (GUI.Button(new Rect(x + 56f + (i - 1) * 40f, 8f, 38f, 30f), Loc.Tr(SimulationTime.SpeedLabelOf(i)), t.SpeedIndex == i ? UiStyles.ButtonActive : UiStyles.Button))
                    t.SetSpeedIndex(i);

            var panel = TimeControlPanel.Instance;
            bool fast = t.SpeedIndex >= SimulationTime.FirstFastSpeedIndex;
            string more = skipping ? "» " + Mathf.RoundToInt(_clock.SkipProgress01 * 100f) + "%" : fast ? "» " + Loc.Tr(t.SpeedLabel) : "»";
            var moreStyle = skipping || fast || (panel != null && panel.Visible) ? UiStyles.ButtonActive : UiStyles.Button;
            if (GUI.Button(new Rect(x + 216f, 8f, 62f, 30f), more, moreStyle) && panel != null) panel.Toggle();

            // Status strip: right of the centred windows (Tech/Journal, life-creation hint) and left of the right column.
            _speedStrip = Rect.zero;
            bool lagging = !skipping && !t.IsPaused && _clock.EffectiveSpeedMeasured && _clock.EffectiveSpeed < t.Speed * 0.8f;
            if (!skipping && !lagging) return;
            if (panel != null && panel.Visible) return;   // the window shows the same information
            float x0 = Mathf.Max(w * 0.5f + 370f, w - 700f), x1 = w - 390f;
            if (x1 - x0 < 160f) return;
            _speedStrip = new Rect(x0, 50f, x1 - x0, 24f);
            if (skipping)
            {
                string text = Loc.Tr(_clock.IsSkipHeld
                    ? "Перемотка на паузі"
                    : "Перемотка " + Mathf.RoundToInt(_clock.SkipProgress01 * 100f) + "%");   // details in TimeControlPanel
                GUI.Label(new Rect(_speedStrip.x, _speedStrip.y, _speedStrip.width - 62f, 24f), text, UiStyles.Toast);
                if (GUI.Button(new Rect(_speedStrip.xMax - 58f, _speedStrip.y, 58f, 24f), Loc.Tr("Стоп"), UiStyles.Button)) _clock.CancelSkip();
            }
            else
            {
                GUI.Label(_speedStrip, Loc.Tr(t.SpeedLabel + " (фактично " + TimeControlPanel.FormatSpeed(_clock.EffectiveSpeed) + ")"), UiStyles.Toast);
            }
        }

        readonly List<SettlementData> _shownSettlements = new List<SettlementData>();
        Vector2 _settlementScroll51;   // Stage 51: scrollable settlement list so ALL settlements are visible
        Vector2 _resScroll81;          // Stage 81: scrollable resource list when many era resources exist
        bool _resExpanded49 = true;    // Stage 49: collapsible neatly-aligned column list of resources
        bool _prioExpanded54 = false;  // Stage 54: collapsible work priorities so left panel stays compact

        void DrawSettlementList(SettlementData focus)
        {
            _shownSettlements.Clear();
            foreach (var s0 in _settlements.Settlements) if (!s0.Erased) _shownSettlements.Add(s0);   // Stage 14
            var list = _shownSettlements;
            int visibleRows = Mathf.Clamp(list.Count, 1, 6);
            float listBoxH = visibleRows * 30f + 4f;
            int resRows = 0;
            if (focus != null && _resExpanded49)
            {
                var st0 = focus.Stock;
                resRows = 3; // Food, Wood, Stone
                if (VillageLife.Technologies.TechTree.Has(focus, VillageLife.Technologies.TechId.Currency)) resRows++;
                if (st0.Clay >= 0.5f) resRows++;
                if (st0.Brick >= 0.5f) resRows++;
                if (st0.Sand >= 0.5f) resRows++;
                if (st0.Glass >= 0.5f) resRows++;
                if (st0.Steel >= 0.5f) resRows++;
                if (st0.Concrete >= 0.5f) resRows++;
                if (st0.Copper >= 0.5f) resRows++;
                if (st0.Iron >= 0.5f) resRows++;
                if (st0.Silver >= 0.5f) resRows++;
                if (st0.Gold >= 0.5f) resRows++;
                if (st0.Nails >= 0.5f) resRows++;
                if (st0.Oil >= 0.5f) resRows++;
                if (st0.Fuel >= 0.5f) resRows++;
                if (st0.Batteries >= 0.5f) resRows++;
            }
            float resListH = Mathf.Min(resRows * 20f + 4f, 168f);
            float resHeight = _resExpanded49 ? (26f + resListH + 4f) : 26f;
            float prioHeight = _prioExpanded54 ? 128f : 26f;   // Stage 81: 4 clean strategic priority rows
            float detail = focus != null ? (216f + resHeight + prioHeight) : 0f;
            _list = new Rect(10f, 56f, 304f, 44f + listBoxH + detail);
            GUI.Box(_list, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(22f, 62f, 118f, 24f), Loc.Tr("Поселення") + " (" + list.Count + ")", UiStyles.Header);
            // Stage 50: unified Kingdom & Diplomacy quick button
            bool stateOpen = (MonarchyPanel.Instance != null && MonarchyPanel.Instance.Visible) || (DiplomacyPanel.Instance != null && DiplomacyPanel.Instance.Visible);
            if (GUI.Button(new Rect(142f, 60f, 138f, 24f), Loc.Tr("Держава (K/L)"), stateOpen ? UiStyles.ButtonActive : UiStyles.Button) &&
                MonarchyPanel.Instance != null) MonarchyPanel.Instance.Toggle();
            if (list.Count == 0)
                GUI.Label(new Rect(22f, 90f, 280f, 24f), Loc.T("Немає. Створіть першу людину", "None. Create the first person"), UiStyles.Small);
            else
            {
                GUILayout.BeginArea(new Rect(18f, 88f, 288f, listBoxH));
                _settlementScroll51 = GUILayout.BeginScrollView(_settlementScroll51, GUILayout.Width(288f), GUILayout.Height(listBoxH));
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    GUILayout.BeginHorizontal(GUILayout.Height(28f));
                    Rect sw = GUILayoutUtility.GetRect(8f, 26f, GUILayout.Width(8f), GUILayout.Height(26f));
                    UiStyles.Swatch(new Rect(sw.x, sw.y + 6f, 6f, 14f), s.Banner);
                    bool empty = s.Population == 0;
                    int sCap = Technologies.TechTree.PopulationCap(s);
                    if (GUILayout.Button(Loc.Tr(s.Name) + "  ·  " + (empty ? Loc.Tr(s.EraseQueued ? "метеорит!" : "покинуте") : s.Population + "/" + sCap + " " + Loc.Tr("мешк.")), s == focus ? UiStyles.ButtonActive : UiStyles.Button, GUILayout.Height(26f)))
                        _camera.FocusOn(s.Center, _camera.SettlementAltitude);
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndScrollView();
                GUILayout.EndArea();
            }
            if (focus == null) return;
            float y = 94f + listBoxH;
            GUILayout.BeginArea(new Rect(20f, y, 284f, detail - 10f));
            GUILayout.Label(Loc.Tr("«" + focus.Name + "»"), UiStyles.Header);
            var mon43 = _settlements.EnsureMonarchy42(focus);
            var ruler43 = mon43 != null ? _settlements.GetVillager(mon43.RulerId) : null;
            if (ruler43 == null || !ruler43.Alive) ruler43 = _settlements.GetVillager(focus.LeaderId);
            if (mon43 != null && ruler43 != null)
            {
                bool hasKing = mon43.Government == (int)GovernmentType42.Monarchy && SettlementManager.HasUsableCastle42(focus);
                string rTitle = mon43.Government == (int)GovernmentType42.Monarchy && !hasKing
                    ? (ruler43.Gender == Villagers.Gender.Female ? "Вождиня" : "Вождь")
                    : MonarchyNames42.RulerTitle(mon43.Government, ruler43.Gender == Villagers.Gender.Female, Technologies.TechTree.Has(focus, Technologies.TechId.Modernism));
                GUILayout.Label(Loc.Tr(rTitle + ": " + ruler43.FullName + " (" + MonarchyNames42.Style(mon43.RuleStyle) + ") · Невдов. " + Mathf.RoundToInt(mon43.Unrest) + "%"), UiStyles.Small);
            }
            // Stage 81: Era & active Research summary (previously missing from settlement overview!)
            string eraTxt = CivInfo.Era((CivEra)focus.Era);
            var rDef = focus.Researching >= 0 ? Technologies.TechTree.Get((Technologies.TechId)focus.Researching) : null;
            string resTxt = rDef != null
                ? Loc.Tr(rDef.Name) + " (" +
                  Mathf.Clamp(Mathf.RoundToInt(focus.ResearchPoints / Mathf.Max(1f, rDef.Cost) * 100f), 0, 99) + "%)"
                : Loc.T("усі відкрито / вільна", "idle / complete");
            GUILayout.Label(Loc.T("Епоха: ", "Era: ") + Loc.Tr(eraTxt) + "  ·  " + Loc.T("Наука: ", "Tech: ") + resTxt, UiStyles.Small);

            var st = focus.Stock;
            // Stage 49 + 81: collapsible scrollable resource list with proper Coins & modern resource icons
            if (GUILayout.Button((_resExpanded49 ? "▼ " : "► ") + Loc.Tr("Ресурси") + " (" + resRows + ")", UiStyles.Button, GUILayout.Height(22f)))
                _resExpanded49 = !_resExpanded49;
            if (_resExpanded49)
            {
                _resScroll81 = GUILayout.BeginScrollView(_resScroll81, GUILayout.Width(280f), GUILayout.Height(resListH));
                DrawResRow49("food", "Їжа", st.Food.ToString("0"));
                DrawResRow49("wood", "Деревина", st.Wood.ToString("0"));
                DrawResRow49("res_stone", "Камінь", st.Stone.ToString("0"));
                if (VillageLife.Technologies.TechTree.Has(focus, VillageLife.Technologies.TechId.Currency))
                    DrawResRow49("res_coins", "Монети", st.Money.ToString("0"));
                if (st.Clay >= 0.5f) DrawResRow49("clay", "Глина", st.Clay.ToString("0"));
                if (st.Brick >= 0.5f) DrawResRow49("brick", "Цегла", st.Brick.ToString("0"));
                if (st.Sand >= 0.5f) DrawResRow49("sand", "Пісок", st.Sand.ToString("0"));
                if (st.Glass >= 0.5f) DrawResRow49("glass", "Скло", st.Glass.ToString("0"));
                if (st.Copper >= 0.5f) DrawResRow49("copper", "Мідь", st.Copper.ToString("0"));
                if (st.Iron >= 0.5f) DrawResRow49("iron", "Залізо", st.Iron.ToString("0"));
                if (st.Silver >= 0.5f) DrawResRow49("silver", "Срібло", st.Silver.ToString("0"));
                if (st.Gold >= 0.5f) DrawResRow49("gold", "Золото", st.Gold.ToString("0"));
                if (st.Nails >= 0.5f) DrawResRow49("nails", "Цвяхи", st.Nails.ToString("0"));
                if (st.Steel >= 0.5f) DrawResRow49("steel", "Сталь", st.Steel.ToString("0"));
                if (st.Concrete >= 0.5f) DrawResRow49("concrete", "Бетон", st.Concrete.ToString("0"));
                if (st.Oil >= 0.5f) DrawResRow49("res_oil", "Нафта", st.Oil.ToString("0"));
                if (st.Fuel >= 0.5f) DrawResRow49("res_fuel", "Паливо", st.Fuel.ToString("0"));
                if (st.Batteries >= 0.5f) DrawResRow49("res_battery", "Акумулятори", st.Batteries.ToString("0"));
                GUILayout.EndScrollView();
                GUILayout.Space(4f);
            }
            int building = 0, done = 0;
            foreach (var b in focus.Buildings) { if (b.UnderConstruction) building++; if (b.Usable) done++; }
            int fCap = Technologies.TechTree.PopulationCap(focus);
            GUILayout.Label(Loc.Tr("Населення: " + focus.Population + "/" + fCap + "   Ліжок: " + focus.Beds + "   Будівель: " + done + (building > 0 ? " (+" + building + " будується)" : "")), UiStyles.Small);
            GUILayout.Label(Loc.Tr("Народилося: " + focus.Births + "   Сімей: " + focus.Marriages + "   Померло: " + focus.Deaths), UiStyles.Small);
            GUILayout.Space(4f);
            // Stage 81: 4 meaningful macro priorities (Food/Farming, Extraction = Wood+Stone+Mines, Construction, Industry/Crafts)
            if (GUILayout.Button((_prioExpanded54 ? "▼ " : "► ") + Loc.Tr("Пріоритети роботи"), UiStyles.Button, GUILayout.Height(22f)))
                _prioExpanded54 = !_prioExpanded54;
            if (_prioExpanded54)
            {
                focus.FoodPriority = PriorityButton(Loc.T("Їжа та ферми", "Food & Farming"), focus.FoodPriority);
                var extract = PriorityButton(Loc.T("Видобуток (ліс/руда)", "Extraction (Wood/Ore)"), focus.WoodPriority);
                focus.WoodPriority = extract;
                focus.StonePriority51 = extract;
                focus.BuildPriority = PriorityButton(Loc.T("Будівництво", "Construction"), focus.BuildPriority);
                focus.CraftPriority51 = PriorityButton(Loc.T("Ремесла й заводи", "Crafts & Industry"), focus.CraftPriority51);
            }
            // Stage 81: Quick access to Technologies & Diplomacy (removed duplicate Settlement Warriors row)
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Loc.T("Технології", "Technologies"), UiStyles.Button, GUILayout.Height(24f)) && TechPanel.Instance != null)
                TechPanel.Instance.Visible = !TechPanel.Instance.Visible;
            if (GUILayout.Button(Loc.T("Дипломатія", "Diplomacy"), UiStyles.Button, GUILayout.Height(24f)) && DiplomacyPanel.Instance != null)
                DiplomacyPanel.Instance.Toggle();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        static TaskPriority PriorityButton(string label, TaskPriority p)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, UiStyles.Small, GUILayout.Width(148f));
            var style = p >= TaskPriority.High ? UiStyles.ButtonActive : UiStyles.Button;
            if (GUILayout.Button(Loc.Tr(PriorityInfo.GetName(p)), style, GUILayout.Height(22f))) p = (TaskPriority)(((int)p + 1) % 4);
            GUILayout.EndHorizontal();
            return p;
        }

        static void DrawResRow49(string iconKey, string label, string val)
        {
            var tex = Icons.Get(iconKey);
            Rect r = GUILayoutUtility.GetRect(256f, 20f, GUILayout.Height(20f));
            if (tex != null) GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, 16f, 16f), tex, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(r.x + 24f, r.y, 146f, 20f), Loc.Tr(label), UiStyles.Small);
            GUI.Label(new Rect(r.x + 170f, r.y, r.width - 176f, 20f), val, UiStyles.SmallRight);
        }

        void DrawMarkers()
        {
            _markerRects.Clear();
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife) return;
            if (_camera.Level == ZoomLevel.Settlement) return;
            if (SaveMenuPanel.Instance != null && SaveMenuPanel.Instance.IsOpen) return;
            if (SettingsPanel.Instance != null && SettingsPanel.Instance.Visible) return;
            if (MonarchyPanel.Instance != null && MonarchyPanel.Instance.Visible) return;
            Vector3 camPos = _camera.transform.position;
            foreach (var s in _settlements.Settlements)
            {
                if (s.Erased || s.Population <= 0) continue;   // Stage 14 + 90 (report_111250): hide abandoned settlement labels!
                Vector3 anchor = s.SurfacePoint + s.Center * 3f;
                if (Vector3.Dot(camPos - s.SurfacePoint, s.Center) <= 0f) continue; // beyond the horizon
                Vector3 sp = _camera.Cam.WorldToScreenPoint(anchor);
                if (sp.z <= 0f) continue;
                Vector2 g = UiScale.ScreenToGui(new Vector2(sp.x, sp.y));
                // Stage 48: never draw planet settlement markers over open UI panels/tabs
                if (_list.width > 0f && _list.Contains(g)) continue;
                if (_top.Contains(g)) continue;
                if (UiBlocker.IsGuiPointOverUi(g)) continue;
                // Stage 13: markers of nearby villages are stacked instead of covering each other
                string label = Loc.Tr(s.Name) + " (" + s.Population + ")";
                float mw = Mathf.Clamp(UiStyles.Measure(UiStyles.Button, label).x + 18f, 90f, 280f);
                Rect r = new Rect(g.x - mw * 0.5f, g.y - 34f, mw, 26f);
                for (int k = 0; k < 6; k++)
                {
                    bool hit = false;
                    foreach (var o in _markerRects) if (o.Overlaps(r)) { hit = true; break; }
                    if (!hit) break;
                    r.y -= 28f;
                }
                _markerRects.Add(r);
                if (Event.current.type == EventType.Repaint) ScreenLabelLayout.Reserve(r);
                UiStyles.Swatch(new Rect(g.x - 4f, g.y - 4f, 8f, 8f), s.Banner);
                if (r.yMax < g.y - 12f) UiStyles.Swatch(new Rect(g.x - 1f, r.yMax, 2f, g.y - 4f - r.yMax), s.Banner);
                if (GUI.Button(r, label, UiStyles.Button))
                    _camera.FocusOn(s.Center, _camera.SettlementAltitude);
            }
        }

        void DrawToasts(float h)
        {
            var all = Notifications.All;
            float w = UiScale.VirtualWidth;
            var pc = VillageLife.Possession.PossessionController.Instance;
            bool body = pc != null && pc.HudActive;
            // Stage 13 + Stage 83: in a human body the news go to the top centre; in god mode they hug the bottom edge
            // whenever GodPanel is closed (and never collide with the bottom-left WorldMapOverlay at x <= 364), stepping
            // upward automatically only when an open bottom panel or window actually occupies that space.
            int maxRows = body ? 3 : 5;
            float tw = body ? Mathf.Clamp(w - 760f, 360f, 720f) : Mathf.Clamp(w - 820f, 440f, 680f);
            float x = body ? (w - tw) * 0.5f : Mathf.Max(376f, (w - tw) * 0.5f);
            float bottomPad = UiPanels.IsHidden("hints") ? 10f : 34f;
            float cursorY = body ? pc.TopHudBottom + 4f : h - bottomPad;
            float nudge = body ? 24f : -24f;
            int row = 0;
            for (int i = all.Count - 1; i >= 0 && row < maxRows; i--)
            {
                if (Time.unscaledTime - all[i].RealTime > (body ? 7f : 10f)) break;
                var e = all[i];
                string toastTxt = Loc.Tr((e.HasWhere ? "● " : "") + "День " + e.Day + ": " + e.Text);
                // Stage 89: dynamically measure wrapped height so 2–3 line toasts never clip or touch box borders!
                float th = Mathf.Max(28f, Mathf.Ceil(UiStyles.Toast.CalcHeight(new GUIContent(toastTxt), tw)) + 8f);
                float ry = body ? cursorY : (cursorY - th);
                var r = new Rect(x, ry, tw, th);
                int guard = 0;
                _ignoringMarkersForToasts91 = true;
                while (UiBlocker.OverlapsUi(r) && guard++ < 22) r.y += nudge;
                _ignoringMarkersForToasts91 = false;
                if (guard > 22 || r.y < 48f || r.yMax > h - 4f) break;   // no free line left
                _toastRects.Add(r);
                // Stage 12 + Stage 84: click flies camera to event; when «Вікна» dropdown is open draw as solid Label so it never turns translucent
                if (_windowsOpen) GUI.Label(r, toastTxt, UiStyles.Toast);
                else if (GUI.Button(r, toastTxt, UiStyles.Toast)) UiPanels.FocusOn(e);
                cursorY = body ? (r.yMax + 4f) : (r.y - 4f);
                row++;
            }
        }

        void DrawHover()
        {
            string text = _interaction.HoverText;
            if (string.IsNullOrEmpty(text)) return;
            text = Loc.Tr(text);
            Vector2 g = UiScale.ScreenToGui(InputService.PointerPosition);
            var size = UiStyles.Measure(UiStyles.Toast, text);
            float hw = Mathf.Min(size.x + 12f, 620f);
            float hh = Mathf.Max(28f, Mathf.Ceil(UiStyles.Toast.CalcHeight(new GUIContent(text), hw)) + 8f);
            GUI.Label(new Rect(g.x + 18f, g.y + 18f, hw, hh), text, UiStyles.Toast);
        }

        // ---------------------------------------------------------------- Stage 12: the "Вікна" menu

        bool _windowsOpen;
        Rect _windowsRect;
        readonly List<Rect> _toastRects = new List<Rect>();

        // Stage 31 (bug reports «не зручне меню вікон зліва» and «натискаючи на елементи зліва у вкладці вікна не всі
        // відкриваються»): the menu was one column of 20 buttons (about 600 px high) that ran under the card of the person
        // the god lives in (that card is drawn later and covered the lower half), it showed no sign which windows were
        // open, and a window opened from it could appear behind another window. Now:
        //  - two short columns: «На екрані» (parts of the screen, with [+] / [ ]) and «Вікна» (with their key and ● when open);
        //  - the menu is drawn above every other IMGUI panel while it is open (GUI.depth);
        //  - a window opened from the menu closes the menu and comes to the front (UiToolkitRoot.RaiseNewlyShown31);
        //  - Esc, × or a click outside closes the menu; «Закрити всі вікна» closes every open window at once.
        struct WinEntry31 { public string Label; public bool Open; public System.Action Toggle; }
        readonly List<WinEntry31> _winEntries31 = new List<WinEntry31>();
        static readonly Rect WindowsButtonRect31 = new Rect(10f, 8f, 92f, 30f);

        void AddWindow31(string label, bool open, System.Action toggle) =>
            _winEntries31.Add(new WinEntry31 { Label = label, Open = open, Toggle = toggle });

        void CollectWindows31()
        {
            _winEntries31.Clear();
            var tech = TechPanel.Instance;
            AddWindow31("Технології (T)", tech != null && tech.Visible, () => { if (tech != null) tech.Visible = !tech.Visible; });
            var journal = JournalPanel.Instance;
            AddWindow31("Літопис і пам'ять (J)", (journal != null && journal.Visible) || StatuePanel.IsOpen || MissingPanel.IsOpen, () =>
            {
                if (journal != null) journal.Visible = !journal.Visible;
            });
            var monarchy = MonarchyPanel.Instance;
            AddWindow31("Королівство і влада (K)", monarchy != null && monarchy.Visible, () => { if (monarchy != null) monarchy.Toggle(); });
            var diplomacy = DiplomacyPanel.Instance;
            AddWindow31("Дипломатія (L)", diplomacy != null && diplomacy.Visible, () => { if (diplomacy != null) diplomacy.Toggle(); });
            AddWindow31(Loc.T("Заповіді Божі (O)", "Divine Commandments (O)"), CommandmentsPanel90.IsOpen90, () => CommandmentsPanel90.Instance?.Toggle());
            AddWindow31("Добро, зло та молитви (P / " + InputService.KeyName(GameAction.Karma) + ")", KarmaPanel.Open, () => KarmaPanel.Open = !KarmaPanel.Open);
            var time = TimeControlPanel.Instance;
            AddWindow31("Час і перемотка", time != null && time.Visible, () => { if (time != null) time.Toggle(); });
            AddWindow31("Народи світу (творення рас)", RacePanel.IsOpen, RacePanel.Toggle);
        }

        static readonly string[] WinMenuIcons85 = { "enlighten", "history", "castle", "reconcile", "shrine", "explore", "man" };
        GUIStyle _winLeftBtn85, _winLeftBtnOff85, _winRightBtn85, _winRightBtnOn85;

        void EnsureWinMenuStyles85()
        {
            if (_winLeftBtn85 != null) return;
            _winLeftBtn85 = new GUIStyle(UiStyles.Button)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(22, 6, 2, 2)
            };
            _winLeftBtnOff85 = new GUIStyle(_winLeftBtn85);
            _winLeftBtnOff85.normal.textColor = new Color(0.68f, 0.74f, 0.84f, 0.85f);

            _winRightBtn85 = new GUIStyle(UiStyles.Button)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(28, 6, 2, 2)
            };
            _winRightBtnOn85 = new GUIStyle(UiStyles.ButtonActive)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(28, 6, 2, 2)
            };
        }

        void DrawWindowsMenu()
        {
            if (!_windowsOpen) { _windowsRect = Rect.zero; return; }
            EnsureWinMenuStyles85();
            var items = UiPanels.Managed;
            CollectWindows31();
            const float colW = 228f, rowH = 26f, gap = 12f;
            int rows = Mathf.Max(items.Length, _winEntries31.Count);
            float totalW = colW * 2f + gap + 24f;
            float totalH = 42f + rows * rowH + 40f;
            _windowsRect = new Rect(10f, 48f, totalW, totalH);
            var ev = Event.current;
            if (ev != null && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape) { _windowsOpen = false; ev.Use(); _windowsRect = Rect.zero; return; }
            if (ev != null && ev.type == EventType.MouseDown && !_windowsRect.Contains(ev.mousePosition) && !WindowsButtonRect31.Contains(ev.mousePosition))
            {
                _windowsOpen = false;
                _windowsRect = Rect.zero;
                return;
            }
            GUI.Box(_windowsRect, GUIContent.none, UiStyles.Panel);
            // Sleek header band + gold rule
            UiStyles.Swatch(new Rect(_windowsRect.x + 2f, _windowsRect.y + 2f, totalW - 4f, 30f), new Color(0.09f, 0.13f, 0.23f, 0.98f));
            UiStyles.Swatch(new Rect(_windowsRect.x + 2f, _windowsRect.y + 32f, totalW - 4f, 1.5f), new Color(0.88f, 0.70f, 0.28f, 0.75f));

            float x0 = _windowsRect.x + 12f, x1 = x0 + colW + gap, top = _windowsRect.y + 6f;
            GUI.Label(new Rect(x0, top, colW, 22f), Loc.Tr("На екрані"), UiStyles.Header);
            GUI.Label(new Rect(x1, top, colW - 26f, 22f), Loc.Tr("Вікна"), UiStyles.Header);
            if (GUI.Button(new Rect(_windowsRect.xMax - 30f, top, 22f, 20f), "×", UiStyles.Button)) { _windowsOpen = false; return; }

            // Subtle vertical column divider
            UiStyles.Swatch(new Rect(x0 + colW + gap * 0.5f, _windowsRect.y + 38f, 1f, rows * rowH + 34f), new Color(0.78f, 0.64f, 0.34f, 0.22f));

            float y = _windowsRect.y + 39f;
            foreach (var it in items)
            {
                bool on = !UiPanels.IsHidden(it.Key);
                Rect r = new Rect(x0, y, colW, 23f);
                if (GUI.Button(r, Loc.Tr(it.Label), on ? _winLeftBtn85 : _winLeftBtnOff85)) UiPanels.Toggle(it.Key);
                // Crisp glowing status dot (green-gold ON vs dim slate OFF)
                Color dotCol = on ? new Color(0.42f, 0.90f, 0.52f, 1f) : new Color(0.38f, 0.44f, 0.54f, 0.65f);
                UiStyles.Swatch(new Rect(r.x + 7f, r.y + 7f, 8f, 8f), dotCol);
                y += rowH;
            }

            y = _windowsRect.y + 39f;
            bool close = false;
            for (int i = 0; i < _winEntries31.Count; i++)
            {
                var e = _winEntries31[i];
                Rect r = new Rect(x1, y, colW, 23f);
                if (GUI.Button(r, Loc.Tr(e.Label), e.Open ? _winRightBtnOn85 : _winRightBtn85))
                {
                    e.Toggle();
                    if (!e.Open) close = true;
                }
                string ik = i < WinMenuIcons85.Length ? WinMenuIcons85[i] : "enlighten";
                Icons.Draw(new Rect(r.x + 6f, r.y + 3f, 17f, 17f), ik);
                y += rowH;
            }

            float by = _windowsRect.y + 42f + rows * rowH + 6f;
            if (GUI.Button(new Rect(x0, by, colW, 25f), Loc.Tr("Показати все на екрані"), UiStyles.ButtonActive)) foreach (var it in items) UiPanels.Show(it.Key);
            if (GUI.Button(new Rect(x1, by, colW, 25f), Loc.Tr("Закрити всі вікна"), UiStyles.Button))
                for (int i = 0; i < _winEntries31.Count; i++) if (_winEntries31[i].Open) _winEntries31[i].Toggle();
            if (close) _windowsOpen = false;
        }

        void DrawFirstSteps(float w, float h)
        {
            if (_settlements.TotalPopulation > 0 || _interaction.Mode == InteractionMode.CreateLife) return;
            if (PlayerPrefs.GetInt("VL_FirstStepsClosed30", 0) == 1) return;   // Stage 30: closed by the player
            var r = new Rect(w * 0.5f - 340f, 70f, 680f, 118f);
            GUI.Box(r, GUIContent.none, UiStyles.Panel);
            if (GUI.Button(new Rect(r.xMax - 30f, r.y + 6f, 24f, 22f), "×", UiStyles.Button)) { PlayerPrefs.SetInt("VL_FirstStepsClosed30", 1); PlayerPrefs.Save(); return; }
            GUI.Label(new Rect(r.x + 16f, r.y + 8f, r.width - 56f, 32f), Loc.Tr("Ви — Творець цієї планети"), UiStyles.Title);
            GUI.Label(new Rect(r.x + 16f, r.y + 42f, r.width - 32f, 70f),
                Loc.Tr("Оберіть «Чоловік» на панелі внизу й клацніть на зеленій землі біля води. Потім оберіть «Жінка» і клацніть поруч: вони стануть парою й почнуть власне життя."),
                UiStyles.Small);
        }
    }
}
