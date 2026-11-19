using UnityEngine;
using VillageLife.Audio;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Settlements;

namespace VillageLife.UI
{
    /// <summary>
    /// Right edge under the top bar: a short summary of the settlements' prayers ("Відкрити молитви (P)" opens
    /// PrayersPanel), the running trials with progress, then the
    /// goals of the world with progress bars and faith rewards, and the thought-bubble checkbox. Collapsible
    /// ("Цілі ▾"). Hidden while the villager or building panel (same screen corner) or life creation is shown.
    /// </summary>
    public sealed class GoalsPanel : MonoBehaviour, IUiPanel
    {
        const float Width = 330f;
        const int MaxPrayersShown = 2;

        InteractionController _interaction;
        SettlementManager _settlements;
        PrayerSystem _prayers;
        GoalSystem _goals;
        PlanetCamera _camera;
        Rect _rect;
        bool _visible;
        bool _collapsed;
        bool _showDone;
        bool _flipCollapsed, _flipShowDone;   // applied on the next Layout event (keeps IMGUI layout consistent)
        Vector2 _scroll;
        GUIStyle _toggle;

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
            set { _collapsed = value; _flipCollapsed = false; }
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => _visible && (_rect.Contains(p) || new Rect(_rect.xMax - 26f, _rect.yMax, 26f, 28f).Contains(p));

        bool OtherPanelShown()
        {
            var mode = _interaction.Mode;
            if (mode == InteractionMode.CreateLife) return true;                                  // LifeCreationPanel
            if (mode != InteractionMode.Normal) return false;
            if (_interaction.Selected != null && _interaction.Selected.Data != null) return true;   // VillagerPanel
            var b = _interaction.SelectedBuilding;
            return b != null && b.Data != null;                                                    // BuildingPanel
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (Event.current.type == EventType.Layout) _visible = _interaction != null && _settlements != null && !OtherPanelShown() && !UiPanels.IsHidden("goals");
            if (!_visible) { _rect = Rect.zero; return; }
            if (Event.current.type == EventType.Layout)
            {
                if (_flipCollapsed) { _collapsed = !_collapsed; _flipCollapsed = false; }
                if (_flipShowDone) { _showDone = !_showDone; _flipShowDone = false; }
            }
            UiStyles.Ensure();
            UiScale.Apply();
            if (_toggle == null || _toggle.normal.textColor != UiStyles.Label.normal.textColor)
            {
                _toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 13 };
                _toggle.normal.textColor = UiStyles.Label.normal.textColor;
                _toggle.onNormal.textColor = UiStyles.Label.normal.textColor;
                _toggle.hover.textColor = Color.white;
                _toggle.onHover.textColor = Color.white;
            }

            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            int done = _goals != null ? _goals.DoneCount : 0;
            int praying = _prayers != null ? _prayers.OpenCount : 0;
            string caption = (_collapsed ? "Цілі ▸" : "Цілі ▾") + "   " + done + "/" + GoalCatalog.Count +
                             (praying > 0 ? "   · молитв: " + praying : "") +
                             (Trials.Instance != null && Trials.Instance.Active.Count > 0 ? "   · випробувань: " + Trials.Instance.Active.Count : "");

            if (_collapsed)
            {
                _rect = new Rect(vw - Width - 10f, 56f, Width, 40f);
                GUILayout.BeginArea(_rect, UiStyles.Panel);
                if (GUILayout.Button(caption, praying > 0 ? UiStyles.ButtonActive : UiStyles.Button, GUILayout.Height(22f))) Toggle();
                GUILayout.EndArea();
                UiPanels.CloseButton(new Rect(_rect.x, _rect.yMax + 2f, _rect.width, 24f), "goals");
                return;
            }

            _rect = new Rect(vw - Width - 10f, 56f, Width, Mathf.Clamp(vh - 56f - 210f, 220f, 640f));
            GUILayout.BeginArea(_rect, UiStyles.Panel);
            if (GUILayout.Button(caption, UiStyles.Button, GUILayout.Height(24f))) Toggle();

            DrawPrayers();
            DrawTrials();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Цілі світу", UiStyles.Header);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(_showDone ? "Сховати виконані" : "Виконані (" + done + ")", UiStyles.Button, GUILayout.Width(150f))) _flipShowDone = true;
            GUILayout.EndHorizontal();
            _scroll = GUILayout.BeginScrollView(_scroll);
            DrawGoals();
            GUILayout.EndScrollView();

            ThoughtBubbles.Enabled = GUILayout.Toggle(ThoughtBubbles.Enabled, " Думки людей над головами", _toggle);
            GUILayout.EndArea();
            UiPanels.CloseButton(new Rect(_rect.x, _rect.yMax + 2f, _rect.width, 24f), "goals");
        }

        void Toggle()
        {
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            _flipCollapsed = true;
        }

        void DrawPrayers()
        {
            int open = _prayers != null ? _prayers.OpenCount : 0;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Молитви людей", UiStyles.Header);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Відкрити молитви (P)", open > 0 ? UiStyles.ButtonActive : UiStyles.Button, GUILayout.Width(170f), GUILayout.Height(22f)))
            {
                if (PrayersPanel.Instance != null) PrayersPanel.Instance.Toggle();
            }
            GUILayout.EndHorizontal();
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
                GUILayout.Label("«" + s.Name + "» молиться " + PrayerInfo.Title(t) + " (~" + Mathf.CeilToInt((float)(left / 60.0)) + " год.)", UiStyles.Small);
            }
            if (hidden > 0) GUILayout.Label("… і ще " + hidden + " молитв", UiStyles.Small);
            if (shown == 0)
                GUILayout.Label(_settlements.TotalPopulation > 0
                    ? "Поселення зараз не моляться. Особисті молитви людей — у вікні молитов."
                    : "Коли з'являться люди, вони звертатимуться до вас із проханнями.", UiStyles.Small);
        }

        void DrawTrials()
        {
            var trials = Trials.Instance;
            if (trials == null || trials.Active.Count == 0) return;
            GUILayout.Space(4f);
            GUILayout.Label("Випробування", UiStyles.Header);
            var list = trials.Active;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                var s = _settlements.GetSettlement(t.SettlementId);
                if (s == null) continue;
                float p = trials.Progress(t, out string text);
                GUILayout.Label("«" + s.Name + "»: " + TrialInfo.Name(t.Kind), UiStyles.Warning);
                GUILayout.Label(TrialInfo.Objective(t.Kind) + (t.Deaths > 0 ? ". Втрати: " + t.Deaths : ""), UiStyles.Small);
                GUILayout.BeginHorizontal();
                Rect r = GUILayoutUtility.GetRect(120f, 10f, GUILayout.ExpandWidth(true));
                r.y += 4f;
                UiStyles.Bar(r, p, new Color(0.95f, 0.55f, 0.35f));
                GUILayout.Label(text, UiStyles.Small, GUILayout.Width(90f));
                GUILayout.EndHorizontal();
            }
        }

        void DrawGoals()
        {
            if (_goals == null) { GUILayout.Label("Цілі недоступні.", UiStyles.Small); return; }
            for (int id = 0; id < GoalCatalog.Count; id++)
            {
                if (_goals.IsDone(id)) continue;
                float p = _goals.Progress(id, out string text);
                GUILayout.BeginHorizontal();
                GUILayout.Label(GoalCatalog.Name(id), UiStyles.Label);
                GUILayout.FlexibleSpace();
                GUILayout.Label("+" + GoalCatalog.Reward(id).ToString("0") + " віри", UiStyles.Small);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                Rect r = GUILayoutUtility.GetRect(120f, 10f, GUILayout.ExpandWidth(true));
                r.y += 4f;
                UiStyles.Bar(r, p, new Color(0.55f, 0.85f, 0.45f));
                GUILayout.Label(text, UiStyles.Small, GUILayout.Width(70f));
                GUILayout.EndHorizontal();
                GUILayout.Label(GoalCatalog.Hint(id), UiStyles.Small);
                GUILayout.Space(2f);
            }
            if (!_showDone) return;
            for (int id = 0; id < GoalCatalog.Count; id++)
                if (_goals.IsDone(id)) GUILayout.Label(GoalCatalog.Name(id) + " — виконано (+" + GoalCatalog.Reward(id).ToString("0") + " віри)", UiStyles.Small);
        }
    }
}
