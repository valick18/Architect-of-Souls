using UnityEngine;
using VillageLife.Core;

namespace VillageLife.UI
{
    public enum HintPlace { Bottom, Top, Left, Right, Off }

    /// <summary>
    /// Stage 16: where the control hints are shown (bottom, top, bottom-left, bottom-right or not at all) and whether
    /// they are compact (only the main keys). Saved between sessions; changed in Settings, section "Підказки".
    /// </summary>
    public static class HintSettings
    {
        const string KeyPlace = "VL_HintPlace", KeyCompact = "VL_HintCompact";
        public static readonly string[] PlaceNames = { "Внизу", "Вгорі", "Ліворуч", "Праворуч", "Вимкнено" };
        static bool _loaded, _compact = true;
        static HintPlace _place = HintPlace.Bottom;
        static GUIStyle _style;

        static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _place = (HintPlace)Mathf.Clamp(PlayerPrefs.GetInt(KeyPlace, 0), 0, 4);
            _compact = PlayerPrefs.GetInt(KeyCompact, 1) == 1;
        }

        public static HintPlace Place
        {
            get { Load(); return _place; }
            set { Load(); _place = value; PlayerPrefs.SetInt(KeyPlace, (int)value); PlayerPrefs.Save(); }
        }

        public static bool Compact
        {
            get { Load(); return _compact; }
            set { Load(); _compact = value; PlayerPrefs.SetInt(KeyCompact, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static bool Visible => Place != HintPlace.Off;

        /// <summary>Draws a hint box; bottomSlot is where it goes for "Внизу" (alignRight: anchored at the right edge of the
        /// slot). Returns the drawn rectangle (zero when hints are off).</summary>
        public static Rect Draw(string full, string compact, float vw, float vh, Rect bottomSlot, bool alignRight)
        {
            if (!Visible) return Rect.zero;
            UiStyles.Ensure();
            if (_style == null) _style = new GUIStyle(UiStyles.Small) { wordWrap = true, alignment = TextAnchor.MiddleCenter, fontSize = 13 };
            var content = new GUIContent(Loc.Tr(Compact ? compact : full));
            var p = Place;
            bool side = p == HintPlace.Left || p == HintPlace.Right;
            float w = side ? 360f : Mathf.Min(p == HintPlace.Bottom ? bottomSlot.width : vw - 40f, _style.CalcSize(content).x + 24f);
            float h = Mathf.Max(22f, _style.CalcHeight(content, w - 12f) + 6f);
            Rect r;
            switch (p)
            {
                case HintPlace.Top: r = new Rect((vw - w) * 0.5f, 52f, w, h); break;
                case HintPlace.Left: r = new Rect(10f, vh - h - 10f, w, h); break;
                case HintPlace.Right: r = new Rect(vw - w - 10f, vh - h - 10f, w, h); break;
                default:
                    r = alignRight ? new Rect(bottomSlot.xMax - w, bottomSlot.y, w, h)
                                   : new Rect(bottomSlot.x + (bottomSlot.width - w) * 0.5f, bottomSlot.y, w, h);
                    break;
            }
            GUI.Box(r, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(r.x + 6f, r.y + 3f, r.width - 12f, r.height - 6f), content, _style);
            return r;
        }
    }
}
