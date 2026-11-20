using System.Collections.Generic;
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
    /// "Молитви" window (P): for every settlement, the settlement-level prayer (with its power answers) and every
    /// villager who prays right now and what for (computed live by PrayerSystem.CollectPersonal), with name, age,
    /// a short quote and a button that answers that prayer directly (faith cost; answering gives prayer faith).
    /// Sorted by urgency; filter "лише поселення в кадрі".
    /// </summary>
    public sealed class PrayersPanel : MonoBehaviour, IUiPanel
    {
        public static PrayersPanel Instance { get; private set; }

        const float Width = 780f;
        const int MaxRowsPerSettlement = 40;

        InteractionController _interaction;
        SettlementManager _settlements;
        PrayerSystem _prayers;
        PlanetCamera _camera;
        Rect _rect;
        bool _open, _flipOpen;
        bool _onlyInFrame;
        Vector2 _scroll;
        float _refreshAt;
        GUIStyle _toggle, _quote;

        readonly List<PersonalPrayer> _all = new List<PersonalPrayer>();
        readonly List<SettlementData> _order = new List<SettlementData>();
        readonly Dictionary<int, List<PersonalPrayer>> _bySettlement = new Dictionary<int, List<PersonalPrayer>>();

        public void Init(InteractionController interaction, SettlementManager settlements, PrayerSystem prayers, PlanetCamera camera)
        {
            Instance = this;
            _interaction = interaction;
            _settlements = settlements;
            _prayers = prayers;
            _camera = camera;
        }

        public bool IsOpen => _open;

        /// <summary>Opens or closes the window (applied on the next Layout event).</summary>
        public void Toggle()
        {
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
            _flipOpen = !_flipOpen;
        }

        public void Close() { if (_open && !_flipOpen) _flipOpen = true; }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        void OnDestroy() { if (Instance == this) Instance = null; }
        public bool ContainsPointer(Vector2 p) => _open && _rect.Contains(p);

        void Update()
        {
            if (InputService.Pressed(GameAction.Prayers)) Toggle();
            else if (_open && InputService.Pressed(GameAction.Cancel)) Close();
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

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (Event.current.type == EventType.Layout)
            {
                if (_flipOpen) { _open = !_open; _flipOpen = false; if (_open) _refreshAt = 0f; }
                if (_open && Time.unscaledTime >= _refreshAt) Refresh();
            }
            if (!_open || _interaction == null || _settlements == null) { _rect = Rect.zero; return; }
            UiStyles.Ensure();
            UiScale.Apply();
            EnsureStyles();
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            float w = Mathf.Min(Width, vw - 40f);
            _rect = new Rect(vw * 0.5f - w * 0.5f, 70f, w, Mathf.Max(300f, vh - 70f - 190f));
            GUILayout.BeginArea(_rect, UiStyles.Panel);

            var god = _interaction.God;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Молитви людей", UiStyles.Title);
            GUILayout.FlexibleSpace();
            if (god != null) GUILayout.Label("Віра: " + god.Faith.ToString("0") + " / " + god.MaxFaith.ToString("0"), UiStyles.Header);
            GUILayout.Space(10f);
            if (GUILayout.Button("Закрити (P)", UiStyles.Button, GUILayout.Width(110f))) Toggle();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            bool only = GUILayout.Toggle(_onlyInFrame, " Лише поселення в кадрі", _toggle);
            if (only != _onlyInFrame) { _onlyInFrame = only; _refreshAt = 0f; }
            GUILayout.FlexibleSpace();
            GUILayout.Label("Моляться: " + _all.Count + " люд.", UiStyles.Small);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);

            _scroll = GUILayout.BeginScrollView(_scroll);
            if (_order.Count == 0)
                GUILayout.Label(_settlements.TotalPopulation > 0
                    ? "Зараз ніхто не молиться. Люди звертаються до бога, коли їм чогось бракує."
                    : "Коли з'являться люди, вони звертатимуться до вас із проханнями.", UiStyles.Label);
            for (int i = 0; i < _order.Count; i++) DrawSettlement(_order[i], god);
            GUILayout.EndScrollView();
            GUILayout.Label("Відповідь на молитву коштує віри, але вдячні люди повертають її з лихвою.", UiStyles.Small);
            GUILayout.EndArea();
        }

        void EnsureStyles()
        {
            if (_toggle == null || _toggle.normal.textColor != UiStyles.Label.normal.textColor)
            {
                _toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 13 };
                _toggle.normal.textColor = UiStyles.Label.normal.textColor;
                _toggle.onNormal.textColor = UiStyles.Label.normal.textColor;
                _toggle.hover.textColor = Color.white;
                _toggle.onHover.textColor = Color.white;
            }
            if (_quote == null)
            {
                _quote = new GUIStyle(UiStyles.Small) { fontStyle = FontStyle.Italic };
                _quote.normal.textColor = new Color(0.85f, 0.82f, 0.7f);
            }
        }

        void DrawSettlement(SettlementData s, GodPowers god)
        {
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("«" + s.Name + "»  ·  " + s.Population + " мешк.", UiStyles.Header);
            GUILayout.FlexibleSpace();
            if (_camera != null && GUILayout.Button("Показати", UiStyles.Button, GUILayout.Width(90f)))
            {
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                _camera.FocusOn(s.Center, Mathf.Min(_camera.Altitude, _camera.SettlementAltitude * 1.4f));
            }
            GUILayout.EndHorizontal();

            // The settlement-level prayer (PrayerSystem): answered by using a power in the settlement.
            var t = PrayerInfo.Of(s);
            if (t != PrayerType.None)
            {
                double left = _prayers != null ? _prayers.MinutesLeft(s) : 0.0;
                GUILayout.Label("Усе поселення молиться " + PrayerInfo.Title(t) + ": «" + PrayerInfo.Plea(t) + "»  Залишилось ~" +
                                Mathf.CeilToInt((float)(left / 60.0)) + " год.", UiStyles.Warning);
                GUILayout.BeginHorizontal();
                foreach (var p in PrayerInfo.Answers(t))
                {
                    bool active = _interaction.Mode == InteractionMode.GodPower && _interaction.ActivePower == p;
                    GUI.enabled = (god != null && god.CanAfford(p)) || active;
                    if (GUILayout.Button(GodPowerInfo.Name(p) + " · " + GodPowerInfo.Cost(p).ToString("0"), active ? UiStyles.ButtonActive : UiStyles.PowerButton,
                                         GUILayout.Height(26f), GUILayout.Width(170f)))
                    {
                        AudioManager.Play2D(AudioManager.Sfx.UiClick);
                        if (!active) _interaction.TogglePower(p);
                        if (_camera != null) _camera.FocusOn(s.Center, Mathf.Min(_camera.Altitude, _camera.SettlementAltitude * 1.4f));
                    }
                    GUI.enabled = true;
                }
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
            }

            if (!_bySettlement.TryGetValue(s.Id, out var rows) || rows.Count == 0) return;
            int shown = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                if (shown >= MaxRowsPerSettlement) { GUILayout.Label("… і ще " + (rows.Count - shown) + " молитв", UiStyles.Small); break; }
                shown++;
                DrawRow(rows[i], god);
            }
        }

        void DrawRow(PersonalPrayer p, GodPowers god)
        {
            var v = p.Villager;
            if (v == null) return;
            float cost = PersonalPrayerInfo.Cost(p.Need);
            GUILayout.BeginHorizontal();
            Rect sw = GUILayoutUtility.GetRect(6f, 34f, GUILayout.Width(6f));
            UiStyles.Swatch(new Rect(sw.x, sw.y + 4f, 4f, 28f), Color.Lerp(new Color(0.6f, 0.6f, 0.6f), PersonalPrayerInfo.Tint(p.Need), Mathf.Clamp01(p.Urgency)));
            GUILayout.BeginVertical();
            GUILayout.Label(v.FullName + ", " + Mathf.FloorToInt(v.AgeYears) + " р.  —  " + PersonalPrayerInfo.Title(p.Need) +
                            (p.Urgency >= 0.6f ? "  (терміново)" : ""), UiStyles.Label);
            GUILayout.Label("«" + PersonalPrayerInfo.Quote(p.Need, v.Id) + "»", _quote);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (_camera != null && GUILayout.Button("◎", UiStyles.Button, GUILayout.Width(32f), GUILayout.Height(30f)))
            {
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                var view = _settlements.GetView(v.Id);
                _camera.FocusOn(v.Position, Mathf.Min(_camera.Altitude, _camera.SettlementAltitude), view != null ? view.transform : null);
            }
            GUI.enabled = god != null && god.Faith >= cost;
            if (GUILayout.Button(PersonalPrayerInfo.AnswerLabel(p.Need) + " · " + cost.ToString("0"), UiStyles.PowerButton, GUILayout.Width(170f), GUILayout.Height(30f)))
            {
                AudioManager.Play2D(AudioManager.Sfx.Chime);
                _prayers.AnswerPersonal(p, out string message);
                if (message != null) Notifications.Post(message);
                _refreshAt = 0f;
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }
    }
}
