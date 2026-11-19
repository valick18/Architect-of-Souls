using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 16: the window of a cemetery (click it in god mode): everybody buried there, newest first, with the age,
    /// what they died of and the day of the burial; a person can be raised from the grave for faith.
    /// UI Toolkit since the move from IMGUI (stage 26): built lazily once the toolkit root exists, shown with
    /// style.display, the list rebuilt only when the graves or the faith needed change. The toolkit root blocks world
    /// clicks under the window, so this is no longer an IUiPanel.
    /// </summary>
    public sealed class CemeteryPanel : MonoBehaviour
    {
        public static CemeteryPanel Instance { get; private set; }

        const float WinWidth = 470f;
        const float RowWidth = WinWidth - 28f - 18f;   // window padding and the scrollbar

        int _settlementId = -1, _yard;
        bool _open, _dirty = true;
        string _status;
        string _shownKey;
        float _refresh;
        VisualElement _win;
        Label _title, _summary, _statusLabel;
        ScrollView _scroll;
        readonly List<GraveData> _list = new List<GraveData>();

        public static void Open(int settlementId, int yard)
        {
            if (Instance == null) Instance = new GameObject("CemeteryPanel").AddComponent<CemeteryPanel>();
            Instance._settlementId = settlementId;
            Instance._yard = yard;
            Instance._open = true;
            Instance._status = null;
            Instance._dirty = true;
            Instance._shownKey = null;
            if (Instance._scroll != null) Instance._scroll.scrollOffset = Vector2.zero;
        }

        public static void Close() { if (Instance != null) Instance._open = false; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_win != null) _win.RemoveFromHierarchy();
        }

        void Update()
        {
            if (_win == null) Build();
            if (_win == null) return;
            if (MainMenuPanel.IsBlocking || !_open) { Hide(); return; }
            var root = GameRoot.Instance;
            var sm = root != null ? root.SettlementSystem : null;
            var rt = sm != null ? sm.GetRuntime(_settlementId) : null;
            if (rt == null || rt.Data.Erased) { _open = false; Hide(); return; }
            _win.style.display = DisplayStyle.Flex;
            _win.style.height = Mathf.Min(560f, PanelHeight() - 140f);
            _refresh -= Time.unscaledDeltaTime;
            if (!_dirty && _refresh > 0f) return;
            _refresh = 0.5f;
            _dirty = false;
            Fill(sm, rt.Data);
        }

        void Hide()
        {
            _win.style.display = DisplayStyle.None;
            _dirty = true;
        }

        static float PanelHeight()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            float h = root != null ? root.layout.height : float.NaN;
            return float.IsNaN(h) || h < 200f ? 1080f : h;
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Кладовище", () => _open = false, WinWidth);
            _win.style.right = 14;
            _win.style.top = 60;
            _win.style.height = 560;
            _title = _win.Q<Label>();   // the window title (first label of the header row)
            _summary = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _summary.style.marginBottom = 6;
            _summary.style.flexShrink = 0;
            _win.Add(_summary);
            _scroll = UiToolkitRoot.Scroll(2000f);
            _scroll.style.flexGrow = 1;
            _win.Add(_scroll);
            _statusLabel = UiToolkitRoot.Label("", 13, UiToolkitRoot.TextDim);
            _statusLabel.style.marginTop = 6;
            _statusLabel.style.flexShrink = 0;
            _statusLabel.style.display = DisplayStyle.None;
            _win.Add(_statusLabel);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        void Fill(SettlementManager sm, SettlementData s)
        {
            _list.Clear();
            int raised = 0;
            if (s.Graves != null)
                foreach (var g in s.Graves)
                    if (g != null && g.Yard == _yard) { _list.Add(g); if (g.Raised) raised++; }
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            float cost = GodPowerInfo.Cost(GodPower.Resurrect);
            bool afford = powers == null || powers.Faith >= cost;
            string title = "Кладовище «" + s.Name + "»" + (_yard > 0 ? " № " + (_yard + 1) : "");
            if (_title != null && _title.text != title) _title.text = title;
            _summary.text = "Поховано: " + (_list.Count - raised) + (raised > 0 ? " · воскреслих: " + raised : "") +
                            (powers != null ? " · віра " + powers.Faith.ToString("0") : "");
            bool hasStatus = !string.IsNullOrEmpty(_status);
            _statusLabel.text = hasStatus ? _status : "";
            _statusLabel.style.display = hasStatus ? DisplayStyle.Flex : DisplayStyle.None;

            string key = _settlementId + "|" + _yard + "|" + _list.Count + "|" + raised + "|" + afford;
            if (key == _shownKey) return;
            _shownKey = key;
            _scroll.Clear();
            if (_list.Count == 0)
            {
                var empty = UiToolkitRoot.Label("Тут ще нікого не поховали.", 13, UiToolkitRoot.TextDim);
                empty.style.width = RowWidth;
                _scroll.Add(empty);
            }
            for (int i = _list.Count - 1; i >= 0; i--) _scroll.Add(GraveRow(sm, s, _list[i], cost, afford));
        }

        VisualElement GraveRow(SettlementManager sm, SettlementData s, GraveData g, float cost, bool afford)
        {
            var box = new VisualElement();
            box.style.width = RowWidth;
            box.style.flexShrink = 0;
            box.style.marginBottom = 8;
            box.Add(Line(g.Name + " (" + Mathf.FloorToInt(g.AgeYears) + " р.)", 15, UiToolkitRoot.Text));
            string cause = string.IsNullOrEmpty(g.Cause) ? "невідомої причини" : g.Cause;
            box.Add(Line((g.Female ? "померла" : "помер") + " від " + cause + " · похован" + (g.Female ? "а" : "ий") + " у день " + g.BuriedDay, 13, UiToolkitRoot.TextDim));
            if (g.Raised) box.Add(Line(g.Female ? "Воскресла, могила порожня" : "Воскрес, могила порожня", 13, UiToolkitRoot.TextDim));
            else if (string.IsNullOrEmpty(g.Json)) box.Add(Line("Давня могила: воскресити не можна", 13, UiToolkitRoot.TextDim));
            else
            {
                var chosen = g;
                var b = UiToolkitRoot.Button("Воскресити (" + cost.ToString("0") + " віри)", null, () =>
                {
                    Raise(sm, s, chosen, cost);
                    _shownKey = null;
                    _dirty = true;
                });
                b.style.height = 24;
                b.style.marginTop = 3;
                b.style.alignSelf = Align.FlexStart;
                b.SetEnabled(afford);
                if (!afford) b.style.opacity = 0.5f;
                box.Add(b);
            }
            return box;
        }

        static Label Line(string text, int size, Color color)
        {
            var l = UiToolkitRoot.Label(text, size, color);
            l.style.width = RowWidth;
            l.style.flexShrink = 0;
            return l;
        }

        void Raise(SettlementManager sm, SettlementData s, GraveData g, float cost)
        {
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            if (powers != null && powers.Faith < cost) { _status = "Бракує віри: потрібно " + cost.ToString("0"); return; }
            if (sm.ResurrectGrave(s, g, out string msg)) { if (powers != null) powers.TrySpend(cost); }
            _status = msg;
        }
    }
}
