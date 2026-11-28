using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Audio;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;

namespace VillageLife.UI
{
    /// <summary>
    /// "Молитви" window (P): for every settlement, the settlement-level prayer (with its power answers) and every
    /// villager who prays right now and what for (computed live by PrayerSystem.CollectPersonal), with name, age,
    /// a short quote and a button that answers that prayer directly (faith cost; answering gives prayer faith).
    /// Sorted by urgency; filter "лише поселення в кадрі".
    /// Stage 26: UI Toolkit (built lazily once UiToolkitRoot exists; the list is rebuilt only when what it shows
    /// changes, so clicks are never lost to a refresh). UiToolkitRoot blocks world clicks under the window.
    /// </summary>
    public sealed class PrayersPanel : MonoBehaviour
    {
        public static PrayersPanel Instance { get; private set; }

        const float Width = 780f;
        const float WinHeight = 820f;          // the old rect: 70 .. vh - 190 on a 1080 p screen
        const float ContentWidth = 728f;       // inside the padding and room for the scrollbar
        const float RowTextWidth = 496f;
        const int MaxRowsPerSettlement = 40;

        static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);
        static readonly Color SmallColor = new Color(0.70f, 0.75f, 0.80f);
        static readonly Color QuoteColor = new Color(0.85f, 0.82f, 0.7f);
        static readonly Color WarnColor = new Color(1f, 0.55f, 0.45f);
        static readonly Color PowerBg = new Color(0.16f, 0.20f, 0.28f, 0.95f);
        static readonly Color PowerText = new Color(1f, 0.93f, 0.8f);

        InteractionController _interaction;
        SettlementManager _settlements;
        PrayerSystem _prayers;
        PlanetCamera _camera;
        bool _open;
        bool _onlyInFrame;
        float _refreshAt;
        string _shownKey;

        VisualElement _win;
        TabBar _tabs51;
        Button _onlyCheck;
        Label _faith, _count;
        ScrollView _scroll;

        readonly List<PersonalPrayer> _all = new List<PersonalPrayer>();
        readonly List<SettlementData> _order = new List<SettlementData>();
        readonly Dictionary<int, List<PersonalPrayer>> _bySettlement = new Dictionary<int, List<PersonalPrayer>>();
        readonly System.Text.StringBuilder _key = new System.Text.StringBuilder(512);

        public void Init(InteractionController interaction, SettlementManager settlements, PrayerSystem prayers, PlanetCamera camera)
        {
            Instance = this;
            _interaction = interaction;
            _settlements = settlements;
            _prayers = prayers;
            _camera = camera;
        }

        public bool IsOpen => _open;

        /// <summary>Stage 51: opens the full rich Prayers tab directly (linked with KarmaPanel tabs).</summary>
        public void OpenDirect51()
        {
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            KarmaPanel.Open = false;
            _open = true;
            _refreshAt = 0f;
            _shownKey = null;
            if (_tabs51 != null) _tabs51.Select(1, false);
        }

        /// <summary>Stage 51: hotkey P toggles the full rich Prayers view (with Good/Evil tab right at the top).</summary>
        public void Toggle()
        {
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            if (_open) { _open = false; return; }
            KarmaPanel.Open = false;
            _open = true;
            _refreshAt = 0f;
            _shownKey = null;
            if (_tabs51 != null) _tabs51.Select(1, false);
        }

        public void Close() { if (_open) _open = false; }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Kept for callers of the old IMGUI panel: true when the pointer (GUI space) is over the window.</summary>
        public bool ContainsPointer(Vector2 p) => _open && PointerOver(_win, p);

        void Update()
        {
            if (!MainMenuPanel.IsBlocking && !TypingInTextField())
            {
                if (InputService.Pressed(GameAction.Prayers)) Toggle();
                else if (_open && InputService.Pressed(GameAction.Cancel)) Close();
            }
            if (_win == null) Build();
            if (_win == null) return;
            bool show = _open && !MainMenuPanel.IsBlocking && _interaction != null && _settlements != null;   // Stage 13: nothing but the main menu
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            UiToolkitRoot.FitHeight(_win, 70f, WinHeight, 190f, 360f);   // Fix pack (UI): 70 .. screen - 190 like the old rect, on every screen
            if (Time.unscaledTime < _refreshAt) return;
            Refresh();
            Fill();
        }

        void Refresh()
        {
            _refreshAt = Time.unscaledTime + 0.5f;
            if (_prayers == null) return;
            _prayers.CollectPersonal(_all, _onlyInFrame);
            foreach (var kv in _bySettlement) kv.Value.Clear();
            _order.Clear();
            var urgency = new Dictionary<int, float>();
            for (int i = 0; i < _all.Count; i++)
            {
                var p = _all[i];
                if (!_bySettlement.TryGetValue(p.Settlement.Id, out var list)) _bySettlement[p.Settlement.Id] = list = new List<PersonalPrayer>();
                if (list.Count == 0) { _order.Add(p.Settlement); urgency[p.Settlement.Id] = p.Urgency; }
                list.Add(p);   // _all is sorted: the first row is the most urgent
            }
            var all = _settlements.Settlements;
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                if (_onlyInFrame && s.Detail != SimulationDetail.Full) continue;
                if (PrayerInfo.Of(s) == PrayerType.None) continue;
                if (!urgency.ContainsKey(s.Id)) { _order.Add(s); urgency[s.Id] = 0f; }
                urgency[s.Id] += 1f;   // an open settlement prayer goes first
            }
            _order.Sort((a, b) => urgency[b.Id].CompareTo(urgency[a.Id]));
        }

        // ------------------------------------------------------------------ building

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Молитви людей", null, Width);
            _win.style.left = new Length(50, LengthUnit.Percent);
            _win.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            _win.style.top = 70;
            _win.style.height = WinHeight;

            // header: title · faith · "Закрити (P)"
            var head = _win.childCount > 0 ? _win[0] : null;
            _faith = UiToolkitRoot.Label("", 15, HeaderColor, true);
            _faith.style.flexShrink = 0;
            _faith.style.whiteSpace = WhiteSpace.NoWrap;
            _faith.style.marginRight = 10;
            var close = UiToolkitRoot.Button("Закрити (P)", null, () => Toggle());
            close.style.width = 110;
            if (head != null) { head.Add(_faith); head.Add(close); }
            else { _win.Add(_faith); _win.Add(close); }

            // Stage 51 + 52: unified window tabs matching KarmaPanel (always resets selection cleanly on reopen)
            _tabs51 = new TabBar(new[] { "Добро і зло", "Молитви людей" }, 1, i =>
            {
                if (i == 0) { _open = false; KarmaPanel.Open = true; }
            });
            _tabs51.style.marginTop = 4;
            _tabs51.style.marginBottom = 6;
            _win.Add(_tabs51);

            // filter + count
            var filter = UiToolkitRoot.Row();
            filter.style.width = ContentWidth;
            filter.style.flexShrink = 0;
            filter.style.marginBottom = 4;
            _onlyCheck = CheckBox(" Лише поселення в кадрі", () =>
            {
                _onlyInFrame = !_onlyInFrame;
                SetCheck(_onlyCheck, _onlyInFrame);
                _refreshAt = 0f;
            });
            SetCheck(_onlyCheck, _onlyInFrame);
            filter.Add(_onlyCheck);
            filter.Add(Spacer());
            _count = UiToolkitRoot.Label("", 13, SmallColor);
            _count.style.flexShrink = 0;
            _count.style.whiteSpace = WhiteSpace.NoWrap;
            filter.Add(_count);
            _win.Add(filter);

            _scroll = UiToolkitRoot.Scroll(700f);
            _scroll.style.flexGrow = 1;
            _win.Add(_scroll);

            var foot = UiToolkitRoot.Label("Відповідь на молитву коштує віри, але вдячні люди повертають її з лихвою.", 13, SmallColor);
            foot.style.width = ContentWidth;
            foot.style.flexShrink = 0;
            foot.style.marginTop = 4;
            _win.Add(foot);

            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        // ------------------------------------------------------------------ content

        void Fill()
        {
            var god = _interaction.God;
            _faith.text = god != null ? "Віра: " + god.Faith.ToString("0") + " / " + god.MaxFaith.ToString("0") : "";
            _faith.style.display = god != null ? DisplayStyle.Flex : DisplayStyle.None;
            _count.text = "Моляться: " + _all.Count + " люд.";
            SetCheck(_onlyCheck, _onlyInFrame);
            string key = ContentKey(god);
            if (key == _shownKey) return;   // nothing visible changed: keep the elements (hover, clicks, scroll)
            _shownKey = key;
            _scroll.Clear();
            if (_order.Count == 0)
            {
                var empty = UiToolkitRoot.Label(_settlements.TotalPopulation > 0
                    ? "Зараз ніхто не молиться. Люди звертаються до бога, коли їм чогось бракує."
                    : "Коли з'являться люди, вони звертатимуться до вас із проханнями.", 15);
                empty.style.width = ContentWidth;
                empty.style.flexShrink = 0;
                _scroll.Add(empty);
            }
            for (int i = 0; i < _order.Count; i++) BuildSettlement(_order[i], god);
        }

        /// <summary>Everything the list shows (texts, enabled and active states) in one string.</summary>
        string ContentKey(GodPowers god)
        {
            var sb = _key;
            sb.Length = 0;
            sb.Append(_camera != null ? 'c' : '-').Append(_settlements.TotalPopulation > 0 ? 'p' : '0').Append('|');
            for (int i = 0; i < _order.Count; i++)
            {
                var s = _order[i];
                sb.Append(s.Id).Append(':').Append(s.Name).Append(':').Append(s.Population);
                var t = PrayerInfo.Of(s);
                sb.Append(':').Append((int)t);
                if (t != PrayerType.None)
                {
                    sb.Append(':').Append(HoursLeft(s));
                    foreach (var p in PrayerInfo.Answers(t))
                    {
                        bool active = IsActive(p);
                        sb.Append((int)p).Append(active ? 'a' : '-').Append(god != null && god.CanAfford(p) ? 'y' : 'n');
                    }
                }
                if (_bySettlement.TryGetValue(s.Id, out var rows))
                {
                    int shown = 0;
                    for (int r = 0; r < rows.Count; r++)
                    {
                        if (shown >= MaxRowsPerSettlement) { sb.Append('+').Append(rows.Count - shown); break; }
                        shown++;
                        var pr = rows[r];
                        var v = pr.Villager;
                        if (v == null) { sb.Append(",x"); continue; }
                        float cost = PersonalPrayerInfo.Cost(pr.Need);
                        sb.Append(',').Append(v.Id).Append('.').Append((int)pr.Need).Append('.').Append(Mathf.FloorToInt(v.AgeYears))
                          .Append(pr.Urgency >= 0.6f ? 'u' : '-').Append(god != null && god.Faith >= cost ? 'y' : 'n');
                    }
                }
                sb.Append(';');
            }
            return sb.ToString();
        }

        int HoursLeft(SettlementData s)
        {
            double left = _prayers != null ? _prayers.MinutesLeft(s) : 0.0;
            return Mathf.CeilToInt((float)(left / 60.0));
        }

        bool IsActive(GodPower p) => _interaction != null && _interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == p;

        void FocusSettlement(SettlementData s)
        {
            if (_camera == null || s == null) return;
            _camera.FocusOn(s.Center, Mathf.Min(_camera.Altitude, _camera.SettlementAltitude * 1.4f));
        }

        void BuildSettlement(SettlementData s, GodPowers god)
        {
            var head = UiToolkitRoot.Row();
            head.style.width = ContentWidth;
            head.style.flexShrink = 0;
            head.style.marginTop = 8;
            var name = UiToolkitRoot.Label("«" + s.Name + "»  ·  " + s.Population + " мешк.", 15, HeaderColor, true);
            name.style.width = ContentWidth - 104f;
            name.style.flexShrink = 0;
            head.Add(name);
            head.Add(Spacer());
            if (_camera != null)
            {
                var showBtn = UiToolkitRoot.Button("Показати", null, () =>
                {
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    FocusSettlement(s);
                });
                showBtn.style.width = 90;
                head.Add(showBtn);
            }
            _scroll.Add(head);

            // The settlement-level prayer (PrayerSystem): answered by using a power in the settlement.
            var t = PrayerInfo.Of(s);
            if (t != PrayerType.None)
            {
                var plea = UiToolkitRoot.Label("Усе поселення молиться " + PrayerInfo.Title(t) + ": «" + PrayerInfo.Plea(t) + "»  Залишилось ~" +
                                               HoursLeft(s) + " год.", 14, WarnColor);
                plea.style.width = ContentWidth;
                plea.style.flexShrink = 0;
                plea.style.marginTop = 2;
                _scroll.Add(plea);
                var answers = UiToolkitRoot.Row();
                answers.style.width = ContentWidth;
                answers.style.flexShrink = 0;
                answers.style.flexWrap = Wrap.Wrap;
                answers.style.marginTop = 2;
                foreach (var p in PrayerInfo.Answers(t))
                {
                    var power = p;
                    bool active = IsActive(power);
                    var b = PowerButton(GodPowerInfo.Name(power) + " · " + GodPowerInfo.Cost(power).ToString("0"), () =>
                    {
                        if (_interaction == null) return;
                        var g = _interaction.God;
                        bool nowActive = IsActive(power);
                        if (!nowActive && (g == null || !g.CanAfford(power))) return;
                        AudioManager.Play2D(AudioManager.Sfx.UiClick);
                        if (!nowActive) _interaction.TogglePower(power);
                        FocusSettlement(s);
                        _refreshAt = 0f;
                    }, 170f, 26f);
                    if (active) UiToolkitRoot.SetOn(b, true);
                    SetEnabledLook(b, (god != null && god.CanAfford(power)) || active);
                    answers.Add(b);
                }
                _scroll.Add(answers);
            }

            if (!_bySettlement.TryGetValue(s.Id, out var rows) || rows.Count == 0) return;
            int shown = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                if (shown >= MaxRowsPerSettlement)
                {
                    var more = UiToolkitRoot.Label("… і ще " + (rows.Count - shown) + " молитв", 13, SmallColor);
                    more.style.width = ContentWidth;
                    more.style.flexShrink = 0;
                    _scroll.Add(more);
                    break;
                }
                shown++;
                BuildRow(rows[i], god);
            }
        }

        void BuildRow(PersonalPrayer p, GodPowers god)
        {
            var v = p.Villager;
            if (v == null) return;
            float cost = PersonalPrayerInfo.Cost(p.Need);
            var row = UiToolkitRoot.Row();
            row.style.width = ContentWidth;
            row.style.flexShrink = 0;
            row.style.marginTop = 3;
            row.style.minHeight = 34;

            var sw = new VisualElement();
            sw.pickingMode = PickingMode.Ignore;
            sw.style.width = 4;
            sw.style.height = 28;
            sw.style.marginRight = 4;
            sw.style.flexShrink = 0;
            sw.style.backgroundColor = Color.Lerp(new Color(0.6f, 0.6f, 0.6f), PersonalPrayerInfo.Tint(p.Need), Mathf.Clamp01(p.Urgency));
            row.Add(sw);

            var text = new VisualElement();
            text.style.width = RowTextWidth;
            text.style.flexShrink = 0;
            text.Add(UiToolkitRoot.Label(v.FullName + ", " + Mathf.FloorToInt(v.AgeYears) + " р.  —  " + PersonalPrayerInfo.Title(p.Need) +
                                         (p.Urgency >= 0.6f ? "  (терміново)" : ""), 15));
            var quote = UiToolkitRoot.Label("«" + PersonalPrayerInfo.Quote(p.Need, v.Id) + "»", 13, QuoteColor);
            quote.style.unityFontStyleAndWeight = FontStyle.Italic;
            text.Add(quote);
            row.Add(text);
            row.Add(Spacer());

            if (_camera != null)
            {
                var focus = UiToolkitRoot.Button("●", null, () =>
                {
                    if (_camera == null) return;
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    var view = _settlements.GetView(v.Id);
                    _camera.FocusOn(v.Position, Mathf.Min(_camera.Altitude, _camera.SettlementAltitude), view != null ? view.transform : null);
                });
                focus.style.width = 32;
                focus.style.height = 30;
                focus.style.paddingLeft = focus.style.paddingRight = 0;
                row.Add(focus);
            }

            var prayer = p;
            var answer = PowerButton(PersonalPrayerInfo.AnswerLabel(p.Need) + " · " + cost.ToString("0"), () =>
            {
                if (_prayers == null || _interaction == null) return;
                var g = _interaction.God;
                if (g == null || g.Faith < cost) return;
                AudioManager.Play2D(AudioManager.Sfx.Chime);
                _prayers.AnswerPersonal(prayer, out string message);
                if (message != null) Notifications.Post(message);
                _refreshAt = 0f;
            }, 170f, 30f);
            SetEnabledLook(answer, god != null && god.Faith >= cost);
            row.Add(answer);
            _scroll.Add(row);
        }

        // ------------------------------------------------------------------ helpers (private to this panel)

        static VisualElement Spacer()
        {
            var e = new VisualElement();
            e.pickingMode = PickingMode.Ignore;
            e.style.flexGrow = 1;
            e.style.flexShrink = 1;
            return e;
        }

        /// <summary>The old PowerButton style: dark blue, small wrapped text.</summary>
        static Button PowerButton(string text, System.Action click, float width, float height)
        {
            var b = UiToolkitRoot.Button(text, null, click);
            b.style.width = width;
            b.style.height = height;
            b.style.fontSize = 12;
            b.style.whiteSpace = WhiteSpace.Normal;
            b.style.color = PowerText;
            b.style.backgroundColor = PowerBg;
            b.style.marginTop = 2;
            b.style.marginBottom = 2;
            // registered after the helper's own handler, so this colour wins when the pointer leaves
            b.RegisterCallback<MouseLeaveEvent>(_ => b.style.backgroundColor = b.userData is bool on && on ? UiToolkitRoot.ButtonOn : PowerBg);
            return b;
        }

        static void SetEnabledLook(VisualElement e, bool enabled)
        {
            e.SetEnabled(enabled);
            e.style.opacity = enabled ? 1f : 0.45f;
        }

        /// <summary>A check box drawn from plain elements (works with or without the runtime theme).</summary>
        static Button CheckBox(string text, System.Action click)
        {
            var b = UiToolkitRoot.Button("", null, click);
            b.style.justifyContent = Justify.FlexStart;
            b.style.paddingLeft = 6;
            b.style.paddingRight = 10;
            var box = new VisualElement();
            box.pickingMode = PickingMode.Ignore;
            box.style.width = 14;
            box.style.height = 14;
            box.style.flexShrink = 0;
            box.style.marginRight = 4;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            box.style.borderTopWidth = box.style.borderBottomWidth = box.style.borderLeftWidth = box.style.borderRightWidth = 1;
            box.style.borderTopColor = box.style.borderBottomColor = box.style.borderLeftColor = box.style.borderRightColor = UiToolkitRoot.TextDim;
            box.style.borderTopLeftRadius = box.style.borderTopRightRadius = box.style.borderBottomLeftRadius = box.style.borderBottomRightRadius = 3;
            var mark = new VisualElement { name = "check-mark" };
            mark.pickingMode = PickingMode.Ignore;
            mark.style.width = 8;
            mark.style.height = 8;
            mark.style.backgroundColor = UiToolkitRoot.Accent;
            mark.style.borderTopLeftRadius = mark.style.borderTopRightRadius = mark.style.borderBottomLeftRadius = mark.style.borderBottomRightRadius = 2;
            mark.style.display = DisplayStyle.None;
            box.Add(mark);
            b.Add(box);
            var l = UiToolkitRoot.Label(text, 13);
            l.pickingMode = PickingMode.Ignore;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.flexShrink = 0;
            b.Add(l);
            return b;
        }

        static void SetCheck(Button b, bool on)
        {
            if (b == null) return;
            var mark = b.Q("check-mark");
            if (mark != null) mark.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Hotkeys stay quiet while an IMGUI or a UI Toolkit text field has the keyboard.</summary>
        static bool TypingInTextField()
        {
            if (GUIUtility.keyboardControl != 0) return true;
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            var panel = root != null ? root.panel : null;
            var fc = panel != null ? panel.focusController : null;
            var ve = fc != null ? fc.focusedElement as VisualElement : null;
            while (ve != null)
            {
                if (ve is TextField) return true;
                ve = ve.parent;
            }
            return false;
        }

        static bool PointerOver(VisualElement win, Vector2 gui)
        {
            if (win == null || win.panel == null || win.style.display.value == DisplayStyle.None) return false;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(win.panel, gui * UiScale.Factor);
            return win.worldBound.Contains(p);
        }
    }
}
