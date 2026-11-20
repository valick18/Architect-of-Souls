using System.Collections.Generic;
using UnityEngine;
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
    public sealed class HudPanel : MonoBehaviour, IUiPanel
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

        public void Init(SimulationClock clock, SettlementManager settlements, PlanetCamera camera, InteractionController interaction)
        {
            _clock = clock;
            _settlements = settlements;
            _camera = camera;
            _interaction = interaction;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);

        public bool ContainsPointer(Vector2 p)
        {
            if (_top.Contains(p) || _list.Contains(p) || _speedStrip.Contains(p)) return true;
            if (_windowsOpen && _windowsRect.Contains(p)) return true;
            for (int i = 0; i < _toastRects.Count; i++) if (_toastRects[i].Contains(p)) return true;
            for (int i = 0; i < _markerRects.Count; i++) if (_markerRects[i].Contains(p)) return true;
            return false;
        }

        void Update()
        {
            UiPanels.Commit();   // Stage 12: windows closed / opened last frame
            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            _fps = Mathf.Lerp(_fps, 1f / dt, 0.05f);
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (_clock == null) return;
            UiStyles.Ensure();
            UiScale.Apply();
            float w = UiScale.VirtualWidth, h = UiScale.VirtualHeight;
            var focus = _settlements.NearestSettlement(_camera.FocusDirection, 150f);
            DrawTopBar(w, focus);
            bool body = VillageLife.Possession.PossessionController.Instance != null && VillageLife.Possession.PossessionController.Instance.HudActive;   // Stage 15: in a human body only the top bar and the news stay
            if (!UiPanels.IsHidden("settlements") && !body)
            {
                DrawSettlementList(focus);
                UiPanels.CloseButton(_list, "settlements");
            }
            else _list = Rect.zero;
            if (!body) DrawMarkers(); else _markerRects.Clear();
            _toastRects.Clear();
            if (!UiPanels.IsHidden("toasts")) DrawToasts(h);
            DrawHover();
            if (!body) DrawFirstSteps(w, h);
            DrawWindowsMenu();
            if (!UiPanels.IsHidden("hints") && !body)   // Stage 16: place and size chosen in the settings
            {
                var hr = HintSettings.Draw(
                    "ЛКМ: вибір людини чи будівлі / перетягнути людину на дерево, кущ чи будову · ПКМ: відправити / скасувати силу · Колесо: масштаб · СКМ, Q/E: обертання · WASD · Space: пауза · M/N: чоловік/жінка · клік по кладовищу: поховані · FPS " + _fps.ToString("0"),
                    "ЛКМ вибір · ПКМ відправити · Колесо масштаб · Q/E обертання · Space пауза · M/N люди",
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
            string weather = focus != null ? (focus.IsRaining ? " · Дощ" : " · Ясно") : "";
            string people = "Населення: " + _settlements.TotalPopulation + "   Поселень: " + _settlements.Settlements.Count;
            string when = "День " + t.Day + " · Рік " + t.Year + " · " + SeasonNames[(int)t.Season] + "   " + hh.ToString("00") + ":" + mm.ToString("00") + weather;
            if (GUI.Button(new Rect(10f, 8f, 92f, 30f), _windowsOpen ? "Вікна ▴" : "Вікна ▾", _windowsOpen ? UiStyles.ButtonActive : UiStyles.Button)) _windowsOpen = !_windowsOpen;

            // Fix pack (UI): the right-hand group is laid out from the right edge with measured widths. Before, every
            // block had a fixed offset from the right edge (w-1236, w-990, ...): the faith value ran into the "Планета"
            // button, and below ~1700 virtual px the info line got a tiny slot, switched to a dim wrapping style and its
            // second line fell out of the bar. Now the info line gets all the room left of the buttons, in bright text,
            // on one line, or on two lines (population / date and time) when one does not fit; on narrow screens the
            // buttons use short captions first.
            var god = _interaction.God;
            string faithText = god.Faith.ToString("0") + "/" + god.MaxFaith.ToString("0");
            float faithValueW = Mathf.Ceil(UiStyles.TopInfoSmall.CalcSize(new GUIContent(faithText)).x) + 6f;
            float twoLines = Mathf.Max(UiStyles.TopInfoSmall.CalcSize(new GUIContent(people)).x, UiStyles.TopInfoSmall.CalcSize(new GUIContent(when)).x);
            bool compact = w - InfoLeft - 10f - RightGroupWidth(false, faithValueW) < twoLines;

            float x = w - 10f;
            float lifeW = compact ? 112f : 160f;
            x -= lifeW;
            var lifeStyle = _interaction.Mode == InteractionMode.CreateLife ? UiStyles.ButtonActive : UiStyles.Button;
            if (GUI.Button(new Rect(x, 8f, lifeW, 30f), compact ? "Плем'я (C)" : "Створити плем'я (C)", lifeStyle))
            {
                if (_interaction.Mode == InteractionMode.CreateLife) _interaction.CancelCreateLife(); else _interaction.BeginCreateLife();
            }
            x -= 12f + SpeedGroupWidth;
            DrawSpeedControls(x, w, t);
            float lvW = compact ? 82f : 92f;
            x -= 12f + 3f * (lvW + 2f) - 2f;
            for (int i = 0; i < LevelLabels.Length; i++)
                if (GUI.Button(new Rect(x + i * (lvW + 2f), 8f, lvW, 30f), LevelLabels[i], (int)_camera.Level == i ? UiStyles.ButtonActive : UiStyles.Button))
                    _camera.SetLevel((ZoomLevel)i);

            float barW = compact ? 70f : 130f;
            x -= 14f + 42f + barW + 6f + faithValueW;
            GUI.Label(new Rect(x, 11f, 42f, 24f), "Віра", UiStyles.Header);
            UiStyles.Bar(new Rect(x + 42f, 17f, barW, 12f), god.Faith / Mathf.Max(1f, god.MaxFaith), new Color(1f, 0.85f, 0.35f));
            GUI.Label(new Rect(x + 42f + barW + 6f, 11f, faithValueW, 24f), faithText, UiStyles.TopInfoSmall);

            float menuW = compact ? 70f : 112f, setW = compact ? 96f : 116f;
            x -= 14f + menuW;
            if (GUI.Button(new Rect(x, 8f, menuW, 30f), compact ? "Меню" : "Меню (F10)", UiStyles.Button) && SaveMenuPanel.Instance != null) SaveMenuPanel.Instance.Toggle();
            x -= 4f + setW;
            if (GUI.Button(new Rect(x, 8f, setW, 30f), compact ? "Налашт." : "Налаштування", UiStyles.Button) && SettingsPanel.Instance != null) SettingsPanel.Instance.Toggle();

            DrawTopInfo(new Rect(InfoLeft, 0f, x - 10f - InfoLeft, 46f), people, when);
        }

        // Fix pack (UI): top bar geometry (see DrawTopBar)
        const float InfoLeft = 110f;
        const float SpeedGroupWidth = 56f + (SimulationTime.NormalSpeedCount - 1) * 40f + 62f;   // DrawSpeedControls: pause, 1x..8x, "»"

        /// <summary>Fix pack (UI): width of the right-hand group of the top bar, from the settings button to the right edge.</summary>
        static float RightGroupWidth(bool compact, float faithValueW)
        {
            float life = compact ? 112f : 160f, lv = compact ? 82f : 92f, bar = compact ? 70f : 130f;
            float menu = compact ? 70f : 112f, set = compact ? 96f : 116f;
            return 10f + life + 12f + SpeedGroupWidth + 12f + (3f * (lv + 2f) - 2f) + 14f + (42f + bar + 6f + faithValueW) + 14f + menu + 4f + set;
        }

        /// <summary>Fix pack (UI): population, date, season, local time and weather: one line in the normal size, one line
        /// in the small size, or two small lines; always bright and clipped at the edge of its slot (never under a button).</summary>
        static void DrawTopInfo(Rect r, string people, string when)
        {
            if (r.width < 40f) return;
            string one = people + "   ·   " + when;
            if (UiStyles.TopInfo.CalcSize(new GUIContent(one)).x <= r.width) { GUI.Label(new Rect(r.x, 10f, r.width, 26f), one, UiStyles.TopInfo); return; }
            if (UiStyles.TopInfoSmall.CalcSize(new GUIContent(one)).x <= r.width) { GUI.Label(new Rect(r.x, 11f, r.width, 24f), one, UiStyles.TopInfoSmall); return; }
            GUI.Label(new Rect(r.x, 3f, r.width, 20f), people, UiStyles.TopInfoSmall);
            GUI.Label(new Rect(r.x, 22f, r.width, 20f), when, UiStyles.TopInfoSmall);
        }

        /// <summary>Pause, 1x..8x and "»" (opens TimeControlPanel; shows 16x..128x or the skip progress), plus a small
        /// status strip under the top bar while skipping or when the measured speed is well below the requested one.</summary>
        void DrawSpeedControls(float x, float w, SimulationTime t)
        {
            bool skipping = _clock.IsSkipping;
            if (GUI.Button(new Rect(x, 8f, 54f, 30f), SimulationTime.SpeedLabelOf(0), t.IsPaused ? UiStyles.ButtonActive : UiStyles.Button))
                t.SetSpeedIndex(0);
            for (int i = 1; i < SimulationTime.NormalSpeedCount; i++)
                if (GUI.Button(new Rect(x + 56f + (i - 1) * 40f, 8f, 38f, 30f), SimulationTime.SpeedLabelOf(i), t.SpeedIndex == i ? UiStyles.ButtonActive : UiStyles.Button))
                    t.SetSpeedIndex(i);

            var panel = TimeControlPanel.Instance;
            bool fast = t.SpeedIndex >= SimulationTime.FirstFastSpeedIndex;
            string more = skipping ? "» " + Mathf.RoundToInt(_clock.SkipProgress01 * 100f) + "%" : fast ? "» " + t.SpeedLabel : "»";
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
                string text = _clock.IsSkipHeld
                    ? "Перемотка на паузі"
                    : "Перемотка " + Mathf.RoundToInt(_clock.SkipProgress01 * 100f) + "%";   // details in TimeControlPanel
                GUI.Label(new Rect(_speedStrip.x, _speedStrip.y, _speedStrip.width - 62f, 24f), text, UiStyles.Toast);
                if (GUI.Button(new Rect(_speedStrip.xMax - 58f, _speedStrip.y, 58f, 24f), "Стоп", UiStyles.Button)) _clock.CancelSkip();
            }
            else
            {
                GUI.Label(_speedStrip, t.SpeedLabel + " (фактично " + TimeControlPanel.FormatSpeed(_clock.EffectiveSpeed) + ")", UiStyles.Toast);
            }
        }

        readonly List<SettlementData> _shownSettlements = new List<SettlementData>();

        void DrawSettlementList(SettlementData focus)
        {
            _shownSettlements.Clear();
            foreach (var s0 in _settlements.Settlements) if (!s0.Erased) _shownSettlements.Add(s0);   // Stage 14
            var list = _shownSettlements;
            int shown = Mathf.Min(list.Count, 8);
            float detail = focus != null ? 272f : 0f;   // Fix pack (UI): was 250, the wrapped stock lines pushed the priority buttons out of the area
            _list = new Rect(10f, 56f, 300f, 44f + Mathf.Max(1, shown) * 30f + detail);
            GUI.Box(_list, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(22f, 62f, 150f, 24f), "Поселення", UiStyles.Header);
            // Stage 8: diplomacy and wars (L)
            if (GUI.Button(new Rect(160f, 60f, 118f, 24f), "Дипломатія (" + InputService.KeyName(GameAction.Diplomacy) + ")", UiStyles.Button) &&
                DiplomacyPanel.Instance != null) DiplomacyPanel.Instance.Toggle();
            if (list.Count == 0)
                GUI.Label(new Rect(22f, 90f, 280f, 24f), "Немає. Створіть першу людину", UiStyles.Small);
            for (int i = 0; i < shown; i++)
            {
                var s = list[i];
                Rect r = new Rect(20f, 90f + i * 30f, 280f, 26f);
                UiStyles.Swatch(new Rect(r.x, r.y + 6f, 6f, 14f), s.Banner);
                bool empty = s.Population == 0;
                float bw = r.width - 10f - (empty ? 32f : 0f);
                if (GUI.Button(new Rect(r.x + 10f, r.y, bw, r.height), s.Name + "  ·  " + (empty ? (s.EraseQueued ? "метеорит!" : "покинуте") : s.Population + " мешк."), s == focus ? UiStyles.ButtonActive : UiStyles.Button))
                    _camera.FocusOn(s.Center, _camera.SettlementAltitude);
                // Stage 14: an empty settlement can be closed: a huge meteor wipes it out
                if (empty && !s.EraseQueued && GUI.Button(new Rect(r.xMax - 28f, r.y, 28f, r.height), "✕", UiStyles.Button))
                {
                    _camera.FocusOn(s.Center, _camera.RegionAltitude);
                    _settlements.EraseSettlement(s, true, out string m);
                    if (m != null) Notifications.Post(m, s.Center);
                }
            }
            if (focus == null) return;
            float y = 96f + Mathf.Max(1, shown) * 30f;
            GUILayout.BeginArea(new Rect(20f, y, 280f, detail - 10f));
            GUILayout.Label("«" + focus.Name + "»", UiStyles.Header);
            var st = focus.Stock;
            GUILayout.Label("Їжа: " + st.Food.ToString("0") + " (ягоди " + st.Berries.ToString("0") + ", риба " + st.Fish.ToString("0") + ")   Деревина: " + st.Wood.ToString("0") + "   Камінь: " + st.Stone.ToString("0"), UiStyles.Small);
            int building = 0, done = 0;
            foreach (var b in focus.Buildings) { if (b.UnderConstruction) building++; if (b.Usable) done++; }
            GUILayout.Label("Ліжок: " + focus.Beds + "/" + focus.Population + "   Будівель: " + done + (building > 0 ? " (+" + building + " будується)" : ""), UiStyles.Small);
            GUILayout.Label("Народилося: " + focus.Births + "   Сімей: " + focus.Marriages + "   Померло: " + focus.Deaths, UiStyles.Small);
            GUILayout.Space(4f);
            GUILayout.Label("Пріоритети роботи (клацніть, щоб змінити)", UiStyles.Small);
            focus.FoodPriority = PriorityButton("Їжа", focus.FoodPriority);
            focus.WoodPriority = PriorityButton("Деревина", focus.WoodPriority);
            focus.BuildPriority = PriorityButton("Будівництво", focus.BuildPriority);
            GUILayout.EndArea();
        }

        static TaskPriority PriorityButton(string label, TaskPriority p)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, UiStyles.Small, GUILayout.Width(110f));
            var style = p >= TaskPriority.High ? UiStyles.ButtonActive : UiStyles.Button;
            if (GUILayout.Button(PriorityInfo.GetName(p), style, GUILayout.Height(22f))) p = (TaskPriority)(((int)p + 1) % 4);
            GUILayout.EndHorizontal();
            return p;
        }

        void DrawMarkers()
        {
            _markerRects.Clear();
            if (_camera.Level == ZoomLevel.Settlement) return;
            Vector3 camPos = _camera.transform.position;
            foreach (var s in _settlements.Settlements)
            {
                if (s.Erased) continue;   // Stage 14
                Vector3 anchor = s.SurfacePoint + s.Center * 3f;
                if (Vector3.Dot(camPos - s.SurfacePoint, s.Center) <= 0f) continue; // beyond the horizon
                Vector3 sp = _camera.Cam.WorldToScreenPoint(anchor);
                if (sp.z <= 0f) continue;
                Vector2 g = UiScale.ScreenToGui(new Vector2(sp.x, sp.y));
                // Stage 13: markers of nearby villages are stacked instead of covering each other
                string label = s.Name + " (" + s.Population + ")";
                float mw = Mathf.Clamp(UiStyles.Button.CalcSize(new GUIContent(label)).x + 18f, 90f, 280f);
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
            // Stage 13: in a human body the news go to the top centre, never over the prompt, the needs card or the
            // action windows; in god mode they stay above the bottom panels. A line never covers a window or another line.
            int maxRows = body ? 3 : 5;
            float tw = body ? Mathf.Clamp(w - 760f, 360f, 720f) : 760f;
            float x = body ? (w - tw) * 0.5f : 320f;
            float y = body ? pc.TopHudBottom + 4f : h - 150f;
            float step = body ? 30f : -30f;
            int row = 0;
            for (int i = all.Count - 1; i >= 0 && row < maxRows; i--)
            {
                if (Time.unscaledTime - all[i].RealTime > (body ? 7f : 10f)) break;
                var e = all[i];
                var r = new Rect(x, y, tw, 26f);
                int guard = 0;
                while (UiBlocker.OverlapsUi(r) && guard++ < 14) r.y += step;
                if (guard > 14 || r.y < 48f || r.yMax > h - 4f) break;   // no free line left
                _toastRects.Add(r);
                // Stage 12: a click flies the camera to the event
                if (GUI.Button(r, (e.HasWhere ? "◎ " : "") + "День " + e.Day + ": " + e.Text, UiStyles.Toast)) UiPanels.FocusOn(e);
                y = r.y + step;
                row++;
            }
        }

        void DrawHover()
        {
            string text = _interaction.HoverText;
            if (string.IsNullOrEmpty(text)) return;
            Vector2 g = UiScale.ScreenToGui(InputService.PointerPosition);
            var size = UiStyles.Toast.CalcSize(new GUIContent(text));
            GUI.Label(new Rect(g.x + 18f, g.y + 18f, Mathf.Min(size.x + 4f, 620f), 26f), text, UiStyles.Toast);
        }

        // ---------------------------------------------------------------- Stage 12: the "Вікна" menu

        bool _windowsOpen;
        Rect _windowsRect;
        readonly List<Rect> _toastRects = new List<Rect>();

        void DrawWindowsMenu()
        {
            if (!_windowsOpen) { _windowsRect = Rect.zero; return; }
            var items = UiPanels.Managed;
            int extra = 10;   // Stage 27: + races, the missing, statues
            _windowsRect = new Rect(10f, 48f, 300f, 40f + (items.Length + extra) * 26f + 14f);
            GUI.Box(_windowsRect, GUIContent.none, UiStyles.Panel);
            float x = _windowsRect.x + 12f, y = _windowsRect.y + 8f, w = _windowsRect.width - 24f;
            GUI.Label(new Rect(x, y, w, 24f), "Вікна: показати / сховати", UiStyles.Header);
            y += 30f;
            foreach (var it in items)
            {
                bool on = !UiPanels.IsHidden(it.Key);
                if (GUI.Button(new Rect(x, y, w, 24f), (on ? "☑ " : "☐ ") + it.Label, on ? UiStyles.Button : UiStyles.PowerButton)) UiPanels.Toggle(it.Key);
                y += 26f;
            }
            if (GUI.Button(new Rect(x, y, w, 24f), "Технології (T)", UiStyles.Button) && TechPanel.Instance != null) TechPanel.Instance.Visible = !TechPanel.Instance.Visible;
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Літопис (J)", UiStyles.Button) && JournalPanel.Instance != null) JournalPanel.Instance.Visible = !JournalPanel.Instance.Visible;
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Молитви (P)", UiStyles.Button) && PrayersPanel.Instance != null) PrayersPanel.Instance.Toggle();
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Дипломатія (L)", UiStyles.Button) && DiplomacyPanel.Instance != null) DiplomacyPanel.Instance.Toggle();
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Добро і зло (" + InputService.KeyName(GameAction.Karma) + ")", UiStyles.Button)) KarmaPanel.Open = !KarmaPanel.Open;   // Stage 23
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Час і перемотка", UiStyles.Button) && TimeControlPanel.Instance != null) TimeControlPanel.Instance.Toggle();
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Народи світу (творення рас)", UiStyles.Button)) RacePanel.Toggle();   // Stage 27
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Зниклі люди", UiStyles.Button)) MissingPanel.Toggle();   // Stage 27
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Статуї пам'яті", UiStyles.Button)) StatuePanel.OpenList();   // Stage 27
            y += 26f;
            if (GUI.Button(new Rect(x, y, w, 24f), "Показати все", UiStyles.ButtonActive)) foreach (var it in items) UiPanels.Show(it.Key);
        }

        void DrawFirstSteps(float w, float h)
        {
            if (_settlements.TotalPopulation > 0 || _interaction.Mode == InteractionMode.CreateLife) return;
            if (PlayerPrefs.GetInt("VL_FirstStepsClosed30", 0) == 1) return;   // Stage 30: closed by the player
            var r = new Rect(w * 0.5f - 330f, 70f, 660f, 92f);
            GUI.Box(r, GUIContent.none, UiStyles.Panel);
            if (GUI.Button(new Rect(r.xMax - 30f, r.y + 6f, 24f, 22f), "✕", UiStyles.Button)) { PlayerPrefs.SetInt("VL_FirstStepsClosed30", 1); PlayerPrefs.Save(); return; }
            GUI.Label(new Rect(r.x + 16f, r.y + 10f, r.width - 56f, 26f), "Ви — Творець цієї планети", UiStyles.Title);
            GUI.Label(new Rect(r.x + 16f, r.y + 40f, r.width - 32f, 50f),
                "Оберіть «Чоловік» на панелі внизу й клацніть на зеленій землі біля води. Потім оберіть «Жінка» і клацніть поруч: вони стануть парою й почнуть власне життя.",
                UiStyles.Small);
        }
    }
}
