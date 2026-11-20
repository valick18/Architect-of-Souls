using UnityEngine;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;

namespace VillageLife.UI
{
    /// <summary>Bottom bar of divine powers grouped in category tabs ("Життя", "Допомога", "Будівництво", "Планета", "Гнів"):
    /// name and faith cost per power, active power highlighted, description of the hovered/active power and an aiming hint.</summary>
    public sealed class GodPanel : MonoBehaviour, IUiPanel
    {
        InteractionController _interaction;
        Rect _bar, _info, _tabs;
        int _tab;
        GodPower _lastActive = GodPower.None;
        GUIStyle _caption;

        public void Init(InteractionController interaction) => _interaction = interaction;

        /// <summary>Index into GodPowerInfo.Tabs of the shown tab.</summary>
        public int SelectedTab
        {
            get => _tab;
            set => _tab = Mathf.Clamp(value, 0, GodPowerInfo.Tabs.Length - 1);
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => _bar.Contains(p) || _info.Contains(p) || _tabs.Contains(p) || new Rect(_tabs.xMax, _tabs.y, 26f, _tabs.height).Contains(p);

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (_interaction == null) return;
            if (UiPanels.IsHidden("god")) { _bar = _info = _tabs = Rect.zero; return; }   // Stage 12
            if (VillageLife.Possession.PossessionController.Instance != null && VillageLife.Possession.PossessionController.Instance.HudActive) { _bar = _info = _tabs = Rect.zero; return; }   // Stage 15: in a human body the HUD of the body owns the bottom
            UiStyles.Ensure();
            UiScale.Apply();
            float w = UiScale.VirtualWidth, h = UiScale.VirtualHeight;
            var god = _interaction.God;
            bool powerMode = _interaction.Mode == InteractionMode.GodPower;

            // A power activated from elsewhere (hotkeys M / N) brings its tab to the front once.
            if (powerMode && _interaction.ActivePower != _lastActive)
            {
                int t = GodPowerInfo.TabOf(_interaction.ActivePower);
                if (t >= 0) _tab = t;
            }
            _lastActive = powerMode ? _interaction.ActivePower : GodPower.None;
            _tab = Mathf.Clamp(_tab, 0, GodPowerInfo.Tabs.Length - 1);

            var powers = GodPowerInfo.Tabs[_tab];
            const float bw = 90f, bh = 66f, gap = 4f;   // Stage 17: icon + name + cost
            float total = powers.Length * (bw + gap) - gap + 24f;

            // Tabs
            var names = GodPowerInfo.TabNames;
            const float tw = 118f, th = 26f, tgap = 4f;
            float tabsTotal = names.Length * (tw + tgap) - tgap + 16f;
            total = Mathf.Max(total, tabsTotal);
            _bar = new Rect(w * 0.5f - total * 0.5f, h - bh - 40f, total, bh + 12f);
            _tabs = new Rect(w * 0.5f - tabsTotal * 0.5f, _bar.y - th - 6f, tabsTotal, th + 6f);
            GUI.Box(_tabs, GUIContent.none, UiStyles.Panel);
            UiPanels.CloseButton(new Rect(_tabs.x, _tabs.y, _tabs.width + 26f, _tabs.height), "god");
            for (int t = 0; t < names.Length; t++)
            {
                Rect tr = new Rect(_tabs.x + 8f + t * (tw + tgap), _tabs.y + 3f, tw, th);
                bool holdsActive = powerMode && GodPowerInfo.TabOf(_interaction.ActivePower) == t;
                string caption = holdsActive && t != _tab ? names[t] + " •" : names[t];
                if (GUI.Button(tr, caption, t == _tab ? UiStyles.ButtonActive : UiStyles.PowerButton) && t != _tab)
                {
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    _tab = t;
                }
            }

            // Power buttons of the selected tab (Stage 17: icons; locked powers are greyed with a padlock and say why on hover)
            GUI.Box(_bar, GUIContent.none, UiStyles.Panel);
            GodPower hovered = GodPower.None;
            string hoveredLock = null;
            Vector2 mouse = Event.current.mousePosition;
            var context = PowerLocks.Context();
            if (_caption == null || _caption.normal.textColor != UiStyles.PowerButton.normal.textColor)
            {
                _caption = new GUIStyle(UiStyles.Small) { alignment = TextAnchor.UpperCenter, fontSize = 11, wordWrap = true, clipping = TextClipping.Clip };
                _caption.normal.textColor = UiStyles.PowerButton.normal.textColor;
            }
            float startX = _bar.x + (_bar.width - (powers.Length * (bw + gap) - gap)) * 0.5f;
            for (int i = 0; i < powers.Length; i++)
            {
                var p = powers[i];
                Rect r = new Rect(startX + i * (bw + gap), _bar.y + 6f, bw, bh);
                bool active = powerMode && _interaction.ActivePower == p;
                string locked = PowerLocks.Reason(p, context);
                bool afford = god.CanAfford(p);
                GUI.enabled = (afford && locked == null) || active;
                if (GUI.Button(r, GUIContent.none, active ? UiStyles.ButtonActive : UiStyles.PowerButton)) { AudioManager.Play2D(AudioManager.Sfx.UiClick); _interaction.TogglePower(p); }
                GUI.enabled = true;
                Icons.Draw(new Rect(r.x + (r.width - 28f) * 0.5f, r.y + 4f, 28f, 28f), PowerLocks.IconOf(p), locked != null || !afford);
                if (locked != null) Icons.DrawLock(r);
                var old = GUI.color;
                if (locked != null || !afford) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                GUI.Label(new Rect(r.x + 2f, r.y + 33f, r.width - 4f, 18f), GodPowerInfo.Name(p), _caption);
                GUI.color = locked != null ? new Color(1f, 0.6f, 0.45f, 0.9f) : afford ? new Color(1f, 0.9f, 0.55f) : new Color(1f, 0.6f, 0.5f, 0.8f);
                GUI.Label(new Rect(r.x + 2f, r.y + 49f, r.width - 4f, 16f), locked != null ? "заблоковано" : GodPowerInfo.Cost(p).ToString("0") + " віри", _caption);
                GUI.color = old;
                if (r.Contains(mouse)) { hovered = p; hoveredLock = locked; }
            }
            if (hovered != GodPower.None && hoveredLock != null) UiTooltip.Draw(GodPowerInfo.Name(hovered) + "\n" + hoveredLock);
            else if (hovered != GodPower.None && !god.CanAfford(hovered) && !(powerMode && _interaction.ActivePower == hovered))
                UiTooltip.Draw(GodPowerInfo.Name(hovered) + ": бракує віри (потрібно " + GodPowerInfo.Cost(hovered).ToString("0") + ", зараз " + god.Faith.ToString("0") + "). Віра зростає з часом і з кількістю людей.");

            var show = hovered != GodPower.None ? hovered : powerMode ? _interaction.ActivePower : GodPower.None;
            if (show == GodPower.None) { _info = Rect.zero; return; }
            string text = GodPowerInfo.Name(show) + ": " + GodPowerInfo.Description(show);
            if (GodPowerInfo.IsWrath(show))
                text += "  Гнів дає віру страху (половина заподіяної шкоди), але люди стають нещасними." +
                        (god.FearFaith > 0f ? " Зібрано віри страху: " + god.FearFaith.ToString("0") + "." : "");
            if (powerMode && show == _interaction.ActivePower)
                text += "   Клацніть на землі, щоб застосувати. ПКМ або Esc: скасувати.";
            float infoWidth = Mathf.Max(_bar.width, 620f);
            float infoHeight = Mathf.Max(30f, UiStyles.Toast.CalcHeight(new GUIContent(text), infoWidth));
            _info = new Rect(w * 0.5f - infoWidth * 0.5f, _tabs.y - infoHeight - 4f, infoWidth, infoHeight);
            GUI.Label(_info, text, UiStyles.Toast);
        }
    }
}
