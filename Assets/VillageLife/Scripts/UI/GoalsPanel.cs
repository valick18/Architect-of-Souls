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
    /// Right edge under the top bar: a short summary of the settlements' prayers ("Відкрити молитви (P)" opens
    /// PrayersPanel), the running trials with progress, then the
    /// goals of the world with progress bars and faith rewards, and the thought-bubble checkbox. Collapsible
    /// ("Цілі v"). Hidden while the villager or building panel (same screen corner) or life creation is shown.
    /// UI Toolkit since the move from IMGUI (stage 26): built lazily once the toolkit root exists, refreshed on a
    /// timer; the goal rows are made once and only updated, so the scroll position stays. The toolkit root blocks
    /// world clicks under it, so this is no longer an IUiPanel.
    /// </summary>
    public sealed class GoalsPanel : MonoBehaviour
    {
        const float Width = 330f;
        const int MaxPrayersShown = 2;
        const float Inner = Width - 26f;          // window padding and border
        const float RowWidth = Inner - 14f;       // room for the scrollbar

        static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);
        static readonly Color LabelColor = new Color(0.92f, 0.94f, 0.96f);
        static readonly Color SmallColor = new Color(0.70f, 0.75f, 0.80f);
        static readonly Color WarningColor = new Color(1f, 0.55f, 0.45f);

        sealed class GoalRow
        {
            public VisualElement Root, Fill;
            public Label Progress, Done;
        }

        InteractionController _interaction;
        SettlementManager _settlements;
        PrayerSystem _prayers;
        GoalSystem _goals;
        PlanetCamera _camera;
        bool _visible;
        bool _collapsed;
        bool _showDone;
        bool _dirty = true;
        bool _builtEn69;
        float _refresh;

        VisualElement _host, _win, _body, _prayerList, _trialList, _checkmark;
        Button _caption, _openPrayers, _doneButton;
        ScrollView _scroll;
        Label _noGoals;
        Toggle _bubbles;
        readonly List<GoalRow> _rows = new List<GoalRow>();

        public void Init(InteractionController interaction, SettlementManager settlements, PrayerSystem prayers, GoalSystem goals, PlanetCamera camera)
        {
            _interaction = interaction;
            _settlements = settlements;
            _prayers = prayers;
            _goals = goals;
            _camera = camera;
        }

        public bool Collapsed
        {
            get => _collapsed;
            set { _collapsed = value; _dirty = true; }
        }

        void OnDestroy()
        {
            if (_host != null) _host.RemoveFromHierarchy();
        }

        bool OtherPanelShown()
        {
            var mode = _interaction.Mode;
            if (mode == InteractionMode.CreateLife) return true;                                  // LifeCreationPanel
            if (mode != InteractionMode.Normal) return false;
            if (_interaction.Selected != null && _interaction.Selected.Data != null) return true;   // VillagerPanel
            var b = _interaction.SelectedBuilding;
            return b != null && b.Data != null;                                                    // BuildingPanel
        }

        void Update()
        {
            if (_host == null) Build();
            if (_host == null) return;
            _visible = !MainMenuPanel.IsBlocking && !VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife && _interaction != null && _settlements != null && !OtherPanelShown() && !UiPanels.IsHidden("goals");
            _host.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!_visible) { _dirty = true; return; }
            _refresh -= Time.unscaledDeltaTime;
            if (!_dirty && _refresh > 0f) return;
            _refresh = 0.5f;
            _dirty = false;
            Fill();
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _host = new VisualElement();
            _host.pickingMode = PickingMode.Ignore;
            _host.style.position = Position.Absolute;
            _host.style.right = 10;
            _host.style.top = 56;
            _host.style.width = Width;
            _host.style.flexDirection = FlexDirection.Column;
            _host.style.alignItems = Align.FlexEnd;

            _win = new VisualElement();
            _win.style.width = Width;
            _win.style.flexShrink = 0;
            _win.style.backgroundColor = UiToolkitRoot.PanelBg;
            _win.style.borderTopColor = _win.style.borderBottomColor = _win.style.borderLeftColor = _win.style.borderRightColor = UiToolkitRoot.PanelBorder;
            _win.style.borderTopWidth = _win.style.borderBottomWidth = _win.style.borderLeftWidth = _win.style.borderRightWidth = 1;
            _win.style.borderTopLeftRadius = _win.style.borderTopRightRadius = _win.style.borderBottomLeftRadius = _win.style.borderBottomRightRadius = 8;
            _win.style.paddingLeft = _win.style.paddingRight = 12;
            _win.style.paddingTop = _win.style.paddingBottom = 8;
            _win.style.overflow = Overflow.Hidden;
            _host.Add(_win);

            _caption = UiToolkitRoot.Button("Цілі v", null, ToggleCollapsed);
            _caption.style.width = Inner;
            _caption.style.height = 24;
            _caption.style.marginLeft = _caption.style.marginRight = 0;
            _caption.style.flexShrink = 0;
            _win.Add(_caption);

            _body = new VisualElement();
            _body.style.flexGrow = 1;
            _body.style.flexShrink = 1;
            _body.style.width = Inner;
            _win.Add(_body);

            // prayers
            var head = HeaderRow("Молитви людей");
            head.style.marginTop = 4;
            _openPrayers = UiToolkitRoot.Button("Відкрити молитви (P)", null, () => { if (PrayersPanel.Instance != null) PrayersPanel.Instance.Toggle(); });
            _openPrayers.style.width = 170;
            _openPrayers.style.height = 22;
            _openPrayers.style.marginRight = 0;
            head.Add(_openPrayers);
            _body.Add(head);
            _prayerList = Column();
            _body.Add(_prayerList);

            // trials
            _trialList = Column();
            _body.Add(_trialList);

            // goals
            var goalsHead = HeaderRow("Цілі світу");
            goalsHead.style.marginTop = 4;
            _doneButton = UiToolkitRoot.Button("Виконані (0)", null, () => { _showDone = !_showDone; _dirty = true; });
            _doneButton.style.width = 150;
            _doneButton.style.marginRight = 0;
            goalsHead.Add(_doneButton);
            _body.Add(goalsHead);
            _scroll = UiToolkitRoot.Scroll(2000f);
            _scroll.style.flexGrow = 1;
            _scroll.style.flexShrink = 1;
            _scroll.style.width = Inner;
            _scroll.style.marginTop = 2;
            _body.Add(_scroll);
            _noGoals = Text("Цілі недоступні.", 13, SmallColor, RowWidth);
            _noGoals.style.display = DisplayStyle.None;
            _scroll.Add(_noGoals);

            // thought bubbles
            _bubbles = new Toggle();
            _bubbles.text = " Думки людей над головами";
            _bubbles.style.fontSize = 13;
            _bubbles.style.color = LabelColor;
            _bubbles.style.flexShrink = 0;
            _bubbles.style.marginLeft = _bubbles.style.marginRight = 0;
            _bubbles.style.marginTop = 4;
            _bubbles.style.height = 22;
            _bubbles.SetValueWithoutNotify(ThoughtBubbles.Enabled);
            _checkmark = _bubbles.Q(className: "unity-toggle__checkmark");
            if (_checkmark != null)
            {
                _checkmark.style.width = 14;
                _checkmark.style.height = 14;
                _checkmark.style.flexShrink = 0;
                _checkmark.style.borderTopColor = _checkmark.style.borderBottomColor = _checkmark.style.borderLeftColor = _checkmark.style.borderRightColor = UiToolkitRoot.TextDim;
                _checkmark.style.borderTopWidth = _checkmark.style.borderBottomWidth = _checkmark.style.borderLeftWidth = _checkmark.style.borderRightWidth = 1;
                _checkmark.style.borderTopLeftRadius = _checkmark.style.borderTopRightRadius = _checkmark.style.borderBottomLeftRadius = _checkmark.style.borderBottomRightRadius = 3;
            }
            PaintCheck();
            _bubbles.RegisterValueChangedCallback(e => { ThoughtBubbles.Enabled = e.newValue; PaintCheck(); });
            _body.Add(_bubbles);

            // × under the window (open again from «Вікна» in the top bar)
            var close = new Button(() => UiPanels.Hide("goals")) { text = "×" };
            close.tooltip = "Закрити (відкрити знову: «Вікна» вгорі)";
            close.style.width = 21;
            close.style.height = 19;
            close.style.fontSize = 13;
            close.style.marginTop = 5;
            close.style.marginRight = 3;
            close.style.marginLeft = close.style.marginBottom = 0;
            close.style.paddingLeft = close.style.paddingRight = close.style.paddingTop = close.style.paddingBottom = 0;
            close.style.unityTextAlign = TextAnchor.MiddleCenter;
            close.style.color = new Color(1f, 0.85f, 0.8f);
            close.style.backgroundColor = UiToolkitRoot.ButtonBg;
            close.style.borderTopWidth = close.style.borderBottomWidth = close.style.borderLeftWidth = close.style.borderRightWidth = 0;
            close.style.borderTopLeftRadius = close.style.borderTopRightRadius = close.style.borderBottomLeftRadius = close.style.borderBottomRightRadius = 4;
            close.style.flexShrink = 0;
            _host.Add(close);

            _host.style.display = DisplayStyle.None;
            ui.Add(_host);
        }

        static VisualElement HeaderRow(string title)
        {
            var row = UiToolkitRoot.Row();
            row.style.width = Inner;
            row.style.flexShrink = 0;
            row.style.justifyContent = Justify.SpaceBetween;
            var l = UiToolkitRoot.Label(title, 15, HeaderColor, true);
            l.style.flexGrow = 1;
            l.style.marginLeft = 0;
            row.Add(l);
            return row;
        }

        static VisualElement Column()
        {
            var c = new VisualElement();
            c.style.width = Inner;
            c.style.flexShrink = 0;
            return c;
        }

        static Label Text(string text, int size, Color color, float width)
        {
            var l = UiToolkitRoot.Label(text, size, color);
            l.style.width = width;
            l.style.flexShrink = 0;
            l.style.marginLeft = l.style.marginRight = 0;
            l.style.marginTop = 1;
            return l;
        }

        /// <summary>A progress bar (like UiStyles.Bar) that grows in a row; returns the fill element.</summary>
        static VisualElement Bar(VisualElement row, Color color)
        {
            var bg = new VisualElement();
            bg.style.flexGrow = 1;
            bg.style.flexShrink = 1;
            bg.style.height = 10;
            bg.style.marginRight = 6;
            bg.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            var fill = new VisualElement();
            fill.style.height = new Length(100, LengthUnit.Percent);
            fill.style.width = new Length(0, LengthUnit.Percent);
            fill.style.backgroundColor = color;
            bg.Add(fill);
            row.Add(bg);
            return fill;
        }

        static void SetBar(VisualElement fill, float value01)
        {
            if (fill != null) fill.style.width = new Length(Mathf.Clamp01(value01) * 100f, LengthUnit.Percent);
        }

        static float PanelHeight()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            float h = root != null ? root.layout.height : float.NaN;
            return float.IsNaN(h) || h < 200f ? 1080f : h;
        }

        void PaintCheck()
        {
            if (_checkmark == null || _bubbles == null) return;
            _checkmark.style.backgroundColor = _bubbles.value ? UiToolkitRoot.Accent : new Color(0f, 0f, 0f, 0.3f);
        }

        void ToggleCollapsed()
        {
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            _collapsed = !_collapsed;
            _dirty = true;
        }

        // ------------------------------------------------------------------ content

        void Fill()
        {
            int done = _goals != null ? _goals.DoneCount : 0;
            int praying = _prayers != null ? _prayers.OpenCount : 0;
            var trials = Trials.Instance;
            string caption = (_collapsed ? "Цілі >" : "Цілі v") + "   " + done + "/" + GoalCatalog.Count +
                             (praying > 0 ? "   · молитв: " + praying : "") +
                             (trials != null && trials.Active.Count > 0 ? "   · випробувань: " + trials.Active.Count : "");
            if (_caption.text != caption) _caption.text = caption;
            UiToolkitRoot.SetOn(_caption, _collapsed && praying > 0);

            if (_collapsed)
            {
                _win.style.height = 40;
                _caption.style.height = 22;
                _body.style.display = DisplayStyle.None;
                return;
            }
            _win.style.height = Mathf.Clamp(PanelHeight() - 56f - 210f, 220f, 640f);
            _caption.style.height = 24;
            _body.style.display = DisplayStyle.Flex;

            FillPrayers();
            FillTrials();
            FillGoals(done);
            if (_bubbles.value != ThoughtBubbles.Enabled) _bubbles.SetValueWithoutNotify(ThoughtBubbles.Enabled);
            PaintCheck();
        }

        void FillPrayers()
        {
            int open = _prayers != null ? _prayers.OpenCount : 0;
            UiToolkitRoot.SetOn(_openPrayers, open > 0);
            _prayerList.Clear();
            var list = _settlements.Settlements;
            int shown = 0, hidden = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                var t = PrayerInfo.Of(s);
                if (t == PrayerType.None) continue;
                if (shown >= MaxPrayersShown) { hidden++; continue; }
                shown++;
                double left = _prayers != null ? _prayers.MinutesLeft(s) : 0.0;
                _prayerList.Add(Text("«" + s.Name + "» молиться " + PrayerInfo.Title(t) + " (~" + Mathf.CeilToInt((float)(left / 60.0)) + " год.)", 13, SmallColor, Inner));
            }
            if (hidden > 0) _prayerList.Add(Text("… і ще " + hidden + " молитв", 13, SmallColor, Inner));
            if (shown == 0)
                _prayerList.Add(Text(_settlements.TotalPopulation > 0
                    ? "Поселення зараз не моляться. Особисті молитви людей — у вікні молитов."
                    : "Коли з'являться люди, вони звертатимуться до вас із проханнями.", 13, SmallColor, Inner));
        }

        void FillTrials()
        {
            _trialList.Clear();
            var trials = Trials.Instance;
            if (trials == null || trials.Active.Count == 0) { _trialList.style.display = DisplayStyle.None; return; }
            _trialList.style.display = DisplayStyle.Flex;
            var head = UiToolkitRoot.Label("Випробування", 15, HeaderColor, true);
            head.style.marginLeft = 0;
            head.style.marginTop = 4;
            _trialList.Add(head);
            var list = trials.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                var s = _settlements.GetSettlement(t.SettlementId);
                if (s == null) continue;
                float p = trials.Progress(t, out string text);
                _trialList.Add(Text("«" + s.Name + "»: " + TrialInfo.Name(t.Kind), 14, WarningColor, Inner));
                _trialList.Add(Text(TrialInfo.Objective(t.Kind) + (t.Deaths > 0 ? ". Втрати: " + t.Deaths : ""), 13, SmallColor, Inner));
                var row = UiToolkitRoot.Row();
                row.style.width = Inner;
                row.style.flexShrink = 0;
                SetBar(Bar(row, new Color(0.95f, 0.55f, 0.35f)), p);
                var l = Text(text, 13, SmallColor, 90f);
                l.style.whiteSpace = WhiteSpace.NoWrap;
                row.Add(l);
                _trialList.Add(row);
            }
        }

        void BuildGoalRows()
        {
            _builtEn69 = Loc.IsEn;
            foreach (var r in _rows)
            {
                r.Root.RemoveFromHierarchy();
                r.Done.RemoveFromHierarchy();
            }
            _rows.Clear();
            for (int id = 0; id < GoalCatalog.Count; id++)
            {
                var r = new GoalRow();
                r.Root = new VisualElement();
                r.Root.style.width = RowWidth;
                r.Root.style.flexShrink = 0;
                r.Root.style.marginBottom = 2;
                var head = UiToolkitRoot.Row();
                head.style.width = RowWidth;
                head.style.alignItems = Align.FlexStart;
                var name = UiToolkitRoot.Label(GoalCatalog.Name(id), 15, LabelColor);
                name.style.flexGrow = 1;
                name.style.marginLeft = 0;
                head.Add(name);
                var reward = UiToolkitRoot.Label("+" + GoalCatalog.Reward(id).ToString("0") + " віри", 13, SmallColor);
                reward.style.flexShrink = 0;
                reward.style.whiteSpace = WhiteSpace.NoWrap;
                reward.style.marginTop = 2;
                head.Add(reward);
                r.Root.Add(head);
                var bar = UiToolkitRoot.Row();
                bar.style.width = RowWidth;
                bar.style.height = 18;
                r.Fill = Bar(bar, new Color(0.55f, 0.85f, 0.45f));
                r.Progress = Text("", 13, SmallColor, 70f);
                r.Progress.style.whiteSpace = WhiteSpace.NoWrap;
                bar.Add(r.Progress);
                r.Root.Add(bar);
                r.Root.Add(Text(GoalCatalog.Hint(id), 13, SmallColor, RowWidth));
                _scroll.Add(r.Root);
                _rows.Add(r);
            }
            // the done goals come after every open one (as before)
            for (int id = 0; id < _rows.Count; id++)
            {
                var d = Text(GoalCatalog.Name(id) + " — виконано (+" + GoalCatalog.Reward(id).ToString("0") + " віри)", 13, SmallColor, RowWidth);
                d.style.display = DisplayStyle.None;
                _rows[id].Done = d;
                _scroll.Add(d);
            }
        }

        void FillGoals(int done)
        {
            string label = _showDone ? "Сховати виконані" : "Виконані (" + done + ")";
            if (_doneButton.text != label) _doneButton.text = label;
            if (_goals == null)
            {
                _noGoals.style.display = DisplayStyle.Flex;
                foreach (var r in _rows) { r.Root.style.display = DisplayStyle.None; r.Done.style.display = DisplayStyle.None; }
                return;
            }
            _noGoals.style.display = DisplayStyle.None;
            if (_rows.Count != GoalCatalog.Count || _builtEn69 != Loc.IsEn) BuildGoalRows();
            // Stage 69: Progressive reveal — show only the next 5 active uncompleted goals at a time!
            const int MaxVisibleActive69 = 5;
            int shownActive = 0;
            for (int id = 0; id < _rows.Count; id++)
            {
                var r = _rows[id];
                bool isDone = _goals.IsDone(id);
                r.Done.style.display = _showDone && isDone ? DisplayStyle.Flex : DisplayStyle.None;
                if (isDone)
                {
                    r.Root.style.display = DisplayStyle.None;
                    continue;
                }
                if (shownActive >= MaxVisibleActive69)
                {
                    r.Root.style.display = DisplayStyle.None;
                    continue;
                }
                shownActive++;
                r.Root.style.display = DisplayStyle.Flex;
                float p = _goals.Progress(id, out string text);
                SetBar(r.Fill, p);
                if (r.Progress.text != text) r.Progress.text = text ?? "";
            }
        }
    }
}
