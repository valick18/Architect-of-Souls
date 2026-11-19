using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 16: the window of a cemetery (click it in god mode): everybody buried there, newest first, with the age,
    /// what they died of and the day of the burial; a person can be raised from the grave for faith.
    /// </summary>
    public sealed class CemeteryPanel : MonoBehaviour, IUiPanel
    {
        public static CemeteryPanel Instance { get; private set; }

        int _settlementId = -1, _yard;
        bool _open;
        Rect _rect;
        Vector2 _scroll;
        string _status;
        System.Action _pending;
        readonly List<GraveData> _list = new List<GraveData>();

        public static void Open(int settlementId, int yard)
        {
            if (Instance == null) Instance = new GameObject("CemeteryPanel").AddComponent<CemeteryPanel>();
            Instance._settlementId = settlementId;
            Instance._yard = yard;
            Instance._open = true;
            Instance._status = null;
            Instance._scroll = Vector2.zero;
        }

        public static void Close() { if (Instance != null) Instance._open = false; }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        void OnDestroy() { if (Instance == this) Instance = null; }
        public bool ContainsPointer(Vector2 p) => _open && _rect.Contains(p);

        void Update()
        {
            if (_pending == null) return;
            var p = _pending;
            _pending = null;
            p();
        }

        void OnGUI()
        {
            if (MainMenuPanel.IsBlocking || !_open) { _rect = Rect.zero; return; }
            var root = GameRoot.Instance;
            var sm = root != null ? root.SettlementSystem : null;
            var rt = sm != null ? sm.GetRuntime(_settlementId) : null;
            if (rt == null || rt.Data.Erased) { _open = false; _rect = Rect.zero; return; }
            var s = rt.Data;
            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = -30;
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            float w = 470f, h = Mathf.Min(560f, vh - 140f);
            _rect = new Rect(vw - w - 14f, 60f, w, h);
            _list.Clear();
            int raised = 0;
            if (s.Graves != null)
                foreach (var g in s.Graves)
                    if (g != null && g.Yard == _yard) { _list.Add(g); if (g.Raised) raised++; }
            var powers = root.Powers;
            float cost = GodPowerInfo.Cost(GodPower.Resurrect);
            GUILayout.BeginArea(_rect, UiStyles.Panel);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Кладовище «" + s.Name + "»" + (_yard > 0 ? " № " + (_yard + 1) : ""), UiStyles.Header);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("✕", UiStyles.Button, GUILayout.Width(30f))) _open = false;
            GUILayout.EndHorizontal();
            GUILayout.Label("Поховано: " + (_list.Count - raised) + (raised > 0 ? " · воскреслих: " + raised : "") +
                            (powers != null ? " · віра " + powers.Faith.ToString("0") : ""), UiStyles.Small);
            _scroll = GUILayout.BeginScrollView(_scroll);
            if (_list.Count == 0) GUILayout.Label("Тут ще нікого не поховали.", UiStyles.Small);
            for (int i = _list.Count - 1; i >= 0; i--)
            {
                var g = _list[i];
                GUILayout.Label(g.Name + " (" + Mathf.FloorToInt(g.AgeYears) + " р.)", UiStyles.Label);
                string cause = string.IsNullOrEmpty(g.Cause) ? "невідомої причини" : g.Cause;
                GUILayout.Label((g.Female ? "померла" : "помер") + " від " + cause + " · похован" + (g.Female ? "а" : "ий") + " у день " + g.BuriedDay, UiStyles.Small);
                if (g.Raised) GUILayout.Label(g.Female ? "Воскресла, могила порожня" : "Воскрес, могила порожня", UiStyles.Small);
                else if (string.IsNullOrEmpty(g.Json)) GUILayout.Label("Давня могила: воскресити не можна", UiStyles.Small);
                else
                {
                    GUI.enabled = powers == null || powers.Faith >= cost;
                    if (GUILayout.Button("Воскресити (" + cost.ToString("0") + " віри)", UiStyles.Button, GUILayout.Height(24f)))
                    {
                        var chosen = g;
                        _pending = () => Raise(sm, s, chosen, cost);
                    }
                    GUI.enabled = true;
                }
                GUILayout.Space(8f);
            }
            GUILayout.EndScrollView();
            if (!string.IsNullOrEmpty(_status)) GUILayout.Label(_status, UiStyles.Small);
            GUILayout.EndArea();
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
