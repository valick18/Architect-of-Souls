using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 12: every window can be closed (× in its corner) and opened again from the "Вікна" menu in the top
    /// bar. Hidden windows are remembered between sessions. Changes are applied at the start of the next frame, so
    /// an IMGUI pass never sees a window vanish halfway.
    /// </summary>
    public static class UiPanels
    {
        public struct Item { public string Key, Label; }

        public static readonly Item[] Managed =
        {
            new Item { Key = "settlements", Label = "Список поселень" },
            new Item { Key = "toasts", Label = "Сповіщення внизу" },
            new Item { Key = "goals", Label = "Цілі та молитви (праворуч)" },
            new Item { Key = "god", Label = "Сили бога (внизу)" },
            new Item { Key = "map", Label = "Легенда карти світу" },
            new Item { Key = "bubbles", Label = "Думки людей над головами" },
            new Item { Key = "hints", Label = "Підказки клавіш" },
        };

        const string PrefsKey = "VL_HiddenPanels";
        static readonly HashSet<string> Hidden = new HashSet<string>();
        static readonly List<KeyValuePair<string, bool>> Pending = new List<KeyValuePair<string, bool>>();
        static bool _loaded;
        static GUIStyle _close;

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            if (!PlayerPrefs.HasKey(PrefsKey))
            {
                // Clean default HUD on fresh start: Settlement List & World Map Legend stay in Windows menu until needed.
                Hidden.Add("settlements");
                Hidden.Add("map");
                Save();
                return;
            }
            string s = PlayerPrefs.GetString(PrefsKey, "");
            foreach (var k in s.Split(',')) if (!string.IsNullOrEmpty(k)) Hidden.Add(k);
        }

        static void Save() => PlayerPrefs.SetString(PrefsKey, string.Join(",", Hidden));

        public static bool IsHidden(string key) { Load(); return Hidden.Contains(key); }
        public static void Hide(string key) => Pending.Add(new KeyValuePair<string, bool>(key, true));
        public static void Show(string key) => Pending.Add(new KeyValuePair<string, bool>(key, false));
        public static void Toggle(string key) { if (IsHidden(key)) Show(key); else Hide(key); }

        /// <summary>Applies queued changes (called once per frame from HudPanel.Update).</summary>
        public static void Commit()
        {
            Load();
            if (Pending.Count == 0) return;
            foreach (var p in Pending) { if (p.Value) Hidden.Add(p.Key); else Hidden.Remove(p.Key); }
            Pending.Clear();
            Save();
        }

        /// <summary>Unified styled × close button for IMGUI windows and cards.</summary>
        public static bool DrawCloseButton(Rect rect, string tooltip = null)
        {
            UiStyles.Ensure();
            if (_close == null)
            {
                _close = new GUIStyle(UiStyles.Button)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(0, 0, 0, 1)
                };
                var col = new Color(1f, 0.86f, 0.82f);
                _close.normal.textColor = col;
                _close.hover.textColor = Color.white;
                _close.active.textColor = Color.white;
            }
            var content = string.IsNullOrEmpty(tooltip) ? new GUIContent("×") : new GUIContent("×", tooltip);
            return GUI.Button(rect, content, _close);
        }

        /// <summary>A small × in the top-right corner of a window. True when it was clicked (the window hides next frame).</summary>
        public static bool CloseButton(Rect panel, string key)
        {
            if (panel.width < 30f || panel.height < 20f) return false;
            if (DrawCloseButton(new Rect(panel.xMax - 26f, panel.y + 4f, 22f, 22f), Loc.Tr("Закрити (відкрити знову: «Вікна» вгорі)")))
            {
                Hide(key);
                return true;
            }
            return false;
        }

        /// <summary>Flies the camera to the place of a notification (a person is followed).</summary>
        public static void FocusOn(Notifications.Entry e)
        {
            if (!e.HasWhere) return;
            var root = GameRoot.Instance;
            if (root == null || root.CameraRig == null) return;
            var poss = VillageLife.Possession.PossessionController.Instance;
            if (poss != null && poss.IsActive) return;
            var cam = root.CameraRig;
            Transform follow = null;
            Vector3 where = e.Where;
            if (e.VillagerId >= 0 && root.SettlementSystem != null)
            {
                var v = root.SettlementSystem.GetVillager(e.VillagerId);
                var view = root.SettlementSystem.GetView(e.VillagerId);
                if (v != null && v.Alive) { where = v.Position; if (view != null) follow = view.transform; }
            }
            cam.FocusOn(where, cam.SettlementAltitude * (follow != null ? 0.45f : 0.8f), follow);
        }
    }
}
