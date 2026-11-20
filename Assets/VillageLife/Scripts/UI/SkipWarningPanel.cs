using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.UI.Toolkit;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 27: before time is skipped (presets, the skip-a-day key) or the game is sped up to 16x and more, the
    /// villages are checked (SettlementManager.ExtinctionRisk27). When every inhabited village is in mortal danger —
    /// hunger without stores, thirst, a plague, a stronger enemy, nobody left to continue the line — a warning comes up:
    /// «Якщо ви не втрутитеся, люди можуть усі загинути». The player skips anyway, stays, or flies to the village in the
    /// worst state. The check box «Більше не попереджати» switches the warning off (also in Settings → Підказки).
    /// After "skip anyway" the warning keeps quiet for six game hours.
    /// </summary>
    public sealed class SkipWarningPanel : MonoBehaviour
    {
        const string PrefsKey = "VL_SkipDeathWarning";
        const float WinWidth = 560f;
        static bool _loaded, _enabled = true;
        static SkipWarningPanel _instance;
        static double _quietUntil = -1.0;

        /// <summary>Warn before skipping time when all the people may die (saved between sessions).</summary>
        public static bool Enabled
        {
            get { if (!_loaded) { _loaded = true; _enabled = PlayerPrefs.GetInt(PrefsKey, 1) == 1; } return _enabled; }
            set { _loaded = true; _enabled = value; PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        SimulationClock _clock;
        float _minutes;
        int _speed = -1;
        Vector3 _worst;
        VisualElement _overlay, _win, _box, _mark;
        Label _title, _text, _reasons;
        readonly List<string> _why = new List<string>();

        public static bool IsOpen => _instance != null && _instance._overlay != null && _instance._overlay.style.display == DisplayStyle.Flex;

        /// <summary>Skips 'minutes' of game time, after a warning if all the people may die.</summary>
        public static void RequestSkip(SimulationClock clock, float minutes)
        {
            if (clock == null) return;
            if (!NeedsWarning(clock, minutes, out var panel)) { clock.SkipAhead(minutes); return; }
            panel.Show(clock, minutes, -1);
        }

        /// <summary>Sets a fast speed (16x and more), after a warning if all the people may die.</summary>
        public static void RequestSpeed(SimulationClock clock, int speedIndex)
        {
            if (clock == null) return;
            if (speedIndex < SimulationTime.FirstFastSpeedIndex || clock.State.SpeedIndex == speedIndex ||
                !NeedsWarning(clock, SimulationTime.MinutesPerDay, out var panel)) { clock.State.SetSpeedIndex(speedIndex); return; }
            panel.Show(clock, SimulationTime.MinutesPerDay, speedIndex);
        }

        static bool NeedsWarning(SimulationClock clock, float minutes, out SkipWarningPanel panel)
        {
            panel = null;
            if (!Enabled || minutes < 90f || clock.State.TotalMinutes < _quietUntil) return false;
            var root = GameRoot.Instance;
            var sm = root != null ? root.SettlementSystem : null;
            if (sm == null || sm.TotalPopulation == 0) return false;
            if (_instance == null) _instance = new GameObject("SkipWarningPanel").AddComponent<SkipWarningPanel>();
            panel = _instance;
            return sm.ExtinctionRisk27(minutes, panel._why, out panel._worst);
        }

        void Show(SimulationClock clock, float minutes, int speed)
        {
            _clock = clock;
            _minutes = minutes;
            _speed = speed;
            if (_overlay == null) Build();
            if (_overlay == null) { Proceed(); return; }   // no UI: never block the player
            _title.text = "Якщо ви не втрутитеся, люди можуть усі загинути!";
            _text.text = speed >= 0
                ? "Ви вмикаєте швидку гру (" + SimulationTime.SpeedLabelOf(speed) + "). За цей час ваші люди можуть не вижити:"
                : "Ви перемотуєте " + Describe(minutes) + ". За цей час ваші люди можуть не вижити:";
            _reasons.text = "• " + string.Join("\n• ", _why);
            SetMark(!Enabled);
            _overlay.style.display = DisplayStyle.Flex;
            _overlay.BringToFront();
        }

        static string Describe(float minutes)
        {
            float days = minutes / SimulationTime.MinutesPerDay;
            if (days >= 1.5f) return Mathf.RoundToInt(days) + " дн.";
            if (days >= 0.95f) return "добу";
            return Mathf.RoundToInt(minutes / 60f) + " год.";
        }

        void Build()
        {
            var ui = UiToolkitRoot.Instance;
            if (ui == null || ui.Root == null) return;
            _overlay = new VisualElement();
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = _overlay.style.right = _overlay.style.top = _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = new Color(0f, 0f, 0f, 0.45f);
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;
            _win = UiToolkitRoot.Window("Небезпека", Cancel, WinWidth);
            _win.style.position = Position.Relative;
            _title = UiToolkitRoot.Label("", 18, UiToolkitRoot.Warn, true);
            _title.style.marginBottom = 6;
            _win.Add(_title);
            _text = UiToolkitRoot.Label("", 14, UiToolkitRoot.Text);
            _win.Add(_text);
            _reasons = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _reasons.style.marginTop = 4;
            _reasons.style.marginBottom = 8;
            _win.Add(_reasons);
            var hint = UiToolkitRoot.Label("Допоможіть їм силами бога: дар їжі, дощ, зцілення, нові люди — або перемотайте все одно.", 13, UiToolkitRoot.TextDim);
            hint.style.marginBottom = 8;
            _win.Add(hint);
            var row = UiToolkitRoot.Row();
            row.style.flexWrap = Wrap.Wrap;
            var stay = UiToolkitRoot.Button("Не перемотувати", null, Cancel);
            UiToolkitRoot.SetOn(stay, true);
            row.Add(stay);
            var go = UiToolkitRoot.Button("Показати, де біда", null, () =>
            {
                var root = GameRoot.Instance;
                if (root != null && root.CameraRig != null && _worst.sqrMagnitude > 0.1f) root.CameraRig.FocusOn(_worst, root.CameraRig.SettlementAltitude * 0.8f, null);
                Cancel();
            });
            row.Add(go);
            var anyway = UiToolkitRoot.Button("Перемотати все одно", null, Proceed);
            row.Add(anyway);
            _win.Add(row);
            // the check box: "do not warn me again"
            _box = UiToolkitRoot.Row();
            _box.style.marginTop = 10;
            var square = new VisualElement();
            square.pickingMode = PickingMode.Ignore;
            square.style.width = 16; square.style.height = 16;
            square.style.marginRight = 6;
            square.style.backgroundColor = UiToolkitRoot.ButtonBg;
            square.style.borderTopColor = square.style.borderBottomColor = square.style.borderLeftColor = square.style.borderRightColor = UiToolkitRoot.PanelBorder;
            square.style.borderTopWidth = square.style.borderBottomWidth = square.style.borderLeftWidth = square.style.borderRightWidth = 1;
            square.style.alignItems = Align.Center;
            square.style.justifyContent = Justify.Center;
            _mark = new VisualElement();
            _mark.pickingMode = PickingMode.Ignore;
            _mark.style.width = 9; _mark.style.height = 9;
            _mark.style.backgroundColor = UiToolkitRoot.Accent;
            square.Add(_mark);
            _box.Add(square);
            var lbl = UiToolkitRoot.Label("Більше не попереджати (увімкнути знову: Налаштування → Підказки)", 13, UiToolkitRoot.Text);
            lbl.pickingMode = PickingMode.Ignore;
            _box.Add(lbl);
            _box.RegisterCallback<ClickEvent>(e => { Enabled = !Enabled; SetMark(!Enabled); });
            _win.Add(_box);
            _overlay.Add(_win);
            _overlay.style.display = DisplayStyle.None;
            ui.Add(_overlay);
        }

        void SetMark(bool on)
        {
            if (_mark != null) _mark.style.visibility = on ? Visibility.Visible : Visibility.Hidden;
        }

        void Proceed()
        {
            Hide();
            if (_clock == null) return;
            _quietUntil = _clock.State.TotalMinutes + 6.0 * 60.0;
            if (_speed >= 0) _clock.State.SetSpeedIndex(_speed); else _clock.SkipAhead(_minutes);
        }

        void Cancel() => Hide();

        void Hide()
        {
            if (_overlay != null) _overlay.style.display = DisplayStyle.None;
        }

        void Update()
        {
            if (IsOpen && (MainMenuPanel.IsBlocking || InputService.Pressed(GameAction.Cancel))) Hide();
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
            if (_overlay != null) _overlay.RemoveFromHierarchy();
        }
    }
}
