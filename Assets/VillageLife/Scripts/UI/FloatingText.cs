using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 12: short texts that float up from a point in the world (damage numbers, "Блок!", "Промах", "♥",
    /// "Диво!"). Drawn with IMGUI behind the panels; created on demand, no setup needed.
    /// </summary>
    public sealed class FloatingText : MonoBehaviour
    {
        struct Item
        {
            public Vector3 Pos, Up;
            public string Text;
            public Color Color;
            public float Born, Life, Delay;
            public int Size;
        }

        static FloatingText _instance;
        readonly List<Item> _items = new List<Item>();
        GUIStyle _style;

        public static void Spawn(Vector3 worldPos, Vector3 up, string text, Color color, int size = 18, float delay = 0f, float life = 1.3f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_instance == null)
            {
                var go = new GameObject("FloatingText");
                _instance = go.AddComponent<FloatingText>();
            }
            if (_instance._items.Count > 60) _instance._items.RemoveAt(0);
            _instance._items.Add(new Item { Pos = worldPos, Up = up.normalized, Text = text, Color = color, Born = Time.unscaledTime, Life = life, Delay = delay, Size = size });
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking || VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife) return;   // Stage 13, 58
            GUI.depth = 15;
            if (Event.current.type != EventType.Repaint || _items.Count == 0) return;
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            if (_style == null) _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            UiScale.Apply();
            float now = Time.unscaledTime;
            Color old = GUI.color;
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                var it = _items[i];
                float age = now - it.Born - it.Delay;
                if (age > it.Life) { _items.RemoveAt(i); continue; }
                if (age < 0f) continue;
                float k = age / it.Life;
                Vector3 p = it.Pos + it.Up * (0.3f + k * 1.1f);
                Vector3 sp = cam.WorldToScreenPoint(p);
                if (sp.z <= 0f || sp.z > 80f) continue;
                Vector2 g = UiScale.ScreenToGui(new Vector2(sp.x, sp.y));
                if (UiBlocker.IsGuiPointOverUi(g)) continue;
                _style.fontSize = Mathf.RoundToInt(it.Size * (k < 0.15f ? 1f + (0.15f - k) * 3f : 1f));
                // Stage 13: texts never pile up on each other or on the speech bubbles
                string txt = Loc.Tr(it.Text);
                Vector2 size = UiStyles.Measure(_style, txt);
                var r = new Rect(g.x - size.x * 0.5f - 3f, g.y - size.y * 0.5f, size.x + 6f, size.y);
                if (!ScreenLabelLayout.TryPlace(ref r, size.y + 2f, 4)) continue;
                GUI.color = new Color(0f, 0f, 0f, 0.6f * (1f - k));
                GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), txt, _style);
                GUI.color = new Color(it.Color.r, it.Color.g, it.Color.b, 1f - k * k);
                GUI.Label(r, txt, _style);
            }
            GUI.color = old;
        }
    }
}
