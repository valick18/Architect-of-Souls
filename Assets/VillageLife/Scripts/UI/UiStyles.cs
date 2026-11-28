using UnityEngine;
using VillageLife.Core;

namespace VillageLife.UI
{
    /// <summary>Shared IMGUI styles (functional Stage 1 UI; to be migrated to UI Toolkit in the polish stage).</summary>
    public static class UiStyles
    {
        public static GUIStyle Panel, Title, Label, Small, SmallRight, Header, Button, ButtonActive, Toast, Warning, PowerButton;
        public static GUIStyle TopInfo, TopInfoSmall;   // Fix pack (UI): the info text of the top bar
        static readonly GUIContent _measureContent50 = new GUIContent();
        static Texture2D _white;
        static Font _webFont70;
        static bool _webFontTried70;

        /// <summary>Stage 70: Loads Cyrillic-capable WebGLFont from Resources (if bundled) so WebGL renders Ukrainian &amp; English text cleanly.</summary>
        public static Font WebFont
        {
            get
            {
                if (!_webFontTried70) { _webFontTried70 = true; _webFont70 = Resources.Load<Font>("WebGLFont"); }
                return _webFont70;
            }
        }

        public static void ApplyWebFontToSkin()
        {
            var f = WebFont;
            if (f != null && GUI.skin != null && GUI.skin.font != f) GUI.skin.font = f;
        }

        /// <summary>Stage 50: zero-allocation text measurement helper (avoids per-frame new GUIContent).</summary>
        public static Vector2 Measure(GUIStyle style, string text)
        {
            _measureContent50.text = text ?? "";
            return style.CalcSize(_measureContent50);
        }

        public static void Ensure()
        {
            ApplyWebFontToSkin();
            if (Panel != null && Panel.normal.background != null && TopInfo != null) return;
            Panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(12, 12, 10, 10), alignment = TextAnchor.UpperLeft };
            Panel.normal.background = MakeTex(new Color(0.08f, 0.10f, 0.13f, 0.97f));
            Title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            Title.normal.textColor = new Color(1f, 0.92f, 0.75f);
            Header = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold };
            Header.normal.textColor = new Color(0.95f, 0.85f, 0.6f);
            Label = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            Label.normal.textColor = new Color(0.92f, 0.94f, 0.96f);
            Small = new GUIStyle(Label) { fontSize = 13 };
            Small.normal.textColor = new Color(0.79f, 0.83f, 0.87f);   // Fix pack (UI): was 0.70/0.75/0.80, too dim on the dark panels
            SmallRight = new GUIStyle(Small) { alignment = TextAnchor.MiddleRight };
            Warning = new GUIStyle(Label) { fontSize = 14 };
            Warning.normal.textColor = new Color(1f, 0.55f, 0.45f);
            Button = new GUIStyle(GUI.skin.button) { fontSize = 14 };
            ButtonActive = new GUIStyle(Button);
            ButtonActive.normal.background = MakeTex(new Color(0.85f, 0.55f, 0.15f, 1f));
            ButtonActive.normal.textColor = Color.white;
            ButtonActive.hover.background = ButtonActive.normal.background;
            ButtonActive.hover.textColor = Color.white;
            PowerButton = new GUIStyle(Button) { fontSize = 12, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            PowerButton.normal.background = MakeTex(new Color(0.16f, 0.20f, 0.28f, 0.95f));
            PowerButton.normal.textColor = new Color(1f, 0.93f, 0.8f);
            PowerButton.hover.background = MakeTex(new Color(0.26f, 0.32f, 0.45f, 1f));
            PowerButton.hover.textColor = Color.white;
            ButtonActive.wordWrap = true;
            ButtonActive.alignment = TextAnchor.MiddleCenter;
            Toast = new GUIStyle(Label) { fontSize = 14, padding = new RectOffset(10, 10, 4, 4) };
            Toast.normal.background = MakeTex(new Color(0f, 0f, 0f, 0.6f));
            // Fix pack (UI): top bar text: bright, one line, clipped at its rectangle (the old Label style wrapped a long
            // line into a second line that fell out of the 46 px bar)
            TopInfo = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft };
            TopInfo.normal.textColor = new Color(0.97f, 0.95f, 0.89f);
            TopInfoSmall = new GUIStyle(TopInfo) { fontSize = 13 };
        }

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        static Texture2D White
        {
            get
            {
                if (_white == null) _white = MakeTex(Color.white);
                return _white;
            }
        }

        public static void Bar(Rect r, float value01, Color color)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(r, White);
            GUI.color = color;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(value01), r.height), White);
            GUI.color = old;
        }

        /// <summary>Label + bar row for GUILayout areas.</summary>
        public static void BarRow(string label, float value01, Color color)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Loc.Tr(label), Small, GUILayout.Width(170));
            Rect r = GUILayoutUtility.GetRect(120f, 12f, GUILayout.ExpandWidth(true));
            r.y += 5f;
            Bar(r, value01, color);
            GUILayout.EndHorizontal();
        }

        /// <summary>Stage 19: a layout button with an icon on its left (menus in a human body and elsewhere).</summary>
        public static bool IconButton(string icon, string label, GUIStyle style, float height)
        {
            bool click = GUILayout.Button("      " + Loc.Tr(label), style, GUILayout.Height(height));
            Rect r = GUILayoutUtility.GetLastRect();
            float sz = Mathf.Min(20f, r.height - 6f);
            Icons.Draw(new Rect(r.x + 5f, r.y + (r.height - sz) * 0.5f, sz, sz), icon, !GUI.enabled);
            return click;
        }

        /// <summary>Stage 17: icon + label + bar row (needs, skills, health on the villager card).</summary>
        public static void BarRowIcon(string icon, string label, float value01, Color color)
        {
            GUILayout.BeginHorizontal();
            Rect ir = GUILayoutUtility.GetRect(18f, 18f, GUILayout.Width(18f), GUILayout.Height(18f));
            Icons.Draw(ir, icon);
            GUILayout.Space(4f);
            GUILayout.Label(Loc.Tr(label), Small, GUILayout.Width(150));
            Rect r = GUILayoutUtility.GetRect(120f, 12f, GUILayout.ExpandWidth(true));
            r.y += 5f;
            Bar(r, value01, color);
            GUILayout.EndHorizontal();
        }

        public static void Swatch(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, White);
            GUI.color = old;
        }
    }
}
