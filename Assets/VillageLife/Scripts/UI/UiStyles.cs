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
            if (f != null && GUI.skin != null)
            {
                if (GUI.skin.font != f) GUI.skin.font = f;
                // Stage 86: WebGLFont has taller vertical metrics than Windows Arial — never slice descenders!
                GUI.skin.label.clipping = TextClipping.Overflow;
                GUI.skin.label.padding.top = 0;
                GUI.skin.label.padding.bottom = 0;
            }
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

            // Stage 83 + 84: Solid, high-contrast divine navy panels & crisp opaque toast cards
            var panelBg   = MakeRoundedTex(24, 8, new Color(0.05f, 0.08f, 0.15f, 0.96f), new Color(0.84f, 0.68f, 0.34f, 0.56f), new Color(0.45f, 0.62f, 0.92f, 0.14f));
            var btnNorm   = MakeRoundedTex(20, 6, new Color(0.11f, 0.16f, 0.26f, 0.96f), new Color(0.56f, 0.66f, 0.84f, 0.36f), new Color(0.75f, 0.85f, 1.00f, 0.10f));
            var btnHover  = MakeRoundedTex(20, 6, new Color(0.18f, 0.25f, 0.40f, 0.99f), new Color(0.92f, 0.76f, 0.38f, 0.82f), new Color(1.00f, 0.92f, 0.72f, 0.16f));
            var btnAct    = MakeRoundedTex(20, 6, new Color(0.78f, 0.50f, 0.13f, 0.99f), new Color(1.00f, 0.86f, 0.48f, 0.94f), new Color(1.00f, 0.95f, 0.78f, 0.22f));
            var btnActHov = MakeRoundedTex(20, 6, new Color(0.88f, 0.58f, 0.16f, 1.00f), new Color(1.00f, 0.90f, 0.58f, 1.00f), new Color(1.00f, 0.97f, 0.84f, 0.26f));
            var toastBg   = MakeRoundedTex(20, 7, new Color(0.05f, 0.08f, 0.14f, 0.97f), new Color(0.88f, 0.72f, 0.38f, 0.58f), new Color(0.60f, 0.75f, 1.00f, 0.08f));

            Panel = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(14, 14, 11, 11),
                border = new RectOffset(8, 8, 8, 8),
                alignment = TextAnchor.UpperLeft
            };
            Panel.normal.background = panelBg;

            Title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow, padding = new RectOffset(2, 2, 0, 0) };
            Title.normal.textColor = new Color(1f, 0.91f, 0.68f);

            Header = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow, padding = new RectOffset(2, 2, 0, 0) };
            Header.normal.textColor = new Color(0.98f, 0.85f, 0.52f);

            Label = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, clipping = TextClipping.Overflow, padding = new RectOffset(2, 2, 0, 0) };
            Label.normal.textColor = new Color(0.96f, 0.97f, 0.99f, 1f);

            Small = new GUIStyle(Label) { fontSize = 13, clipping = TextClipping.Overflow, padding = new RectOffset(2, 2, 0, 0) };
            Small.normal.textColor = new Color(0.88f, 0.91f, 0.96f, 1f);

            SmallRight = new GUIStyle(Small) { alignment = TextAnchor.MiddleRight };

            Warning = new GUIStyle(Label) { fontSize = 14, fontStyle = FontStyle.Bold };
            Warning.normal.textColor = new Color(1f, 0.54f, 0.44f);

            Button = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(4, 4, 0, 0),
                wordWrap = false,
                clipping = TextClipping.Clip,
                alignment = TextAnchor.MiddleCenter
            };
            Button.normal.background = btnNorm;
            Button.normal.textColor = new Color(0.95f, 0.96f, 0.99f);
            Button.hover.background = btnHover;
            Button.hover.textColor = Color.white;
            Button.active.background = btnAct;
            Button.active.textColor = Color.white;

            ButtonActive = new GUIStyle(Button) { fontStyle = FontStyle.Normal, wordWrap = false, clipping = TextClipping.Clip };
            ButtonActive.normal.background = btnAct;
            ButtonActive.normal.textColor = Color.white;
            ButtonActive.hover.background = btnActHov;
            ButtonActive.hover.textColor = Color.white;
            ButtonActive.active.background = btnActHov;
            ButtonActive.active.textColor = Color.white;

            PowerButton = new GUIStyle(Button) { fontSize = 12, wordWrap = true, alignment = TextAnchor.MiddleCenter };
            PowerButton.normal.background = btnNorm;
            PowerButton.normal.textColor = new Color(1f, 0.93f, 0.78f);
            PowerButton.hover.background = btnHover;
            PowerButton.hover.textColor = Color.white;

            Toast = new GUIStyle(Label)
            {
                fontSize = 14,
                border = new RectOffset(7, 7, 7, 7),
                padding = new RectOffset(12, 12, 2, 2),
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Overflow
            };
            Toast.normal.background = toastBg;
            Toast.normal.textColor = new Color(0.98f, 0.98f, 1.00f, 1f);
            Toast.hover.background = toastBg;
            Toast.hover.textColor = new Color(1.00f, 0.94f, 0.74f, 1f);

            // Top bar text: bright, one line, crisp vertical centering with zero top/bottom padding clipping
            TopInfo = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(0, 0, 0, 0) };
            TopInfo.normal.textColor = new Color(0.98f, 0.96f, 0.90f);
            TopInfoSmall = new GUIStyle(TopInfo) { fontSize = 13 };
        }

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        /// <summary>Stage 83: Crisp procedural 9-slice rounded texture with 1px rim border &amp; subtle top sheen.</summary>
        public static Texture2D MakeRoundedTex(int size, int radius, Color fill, Color border, Color topSheen)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float r = radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = 0f, dy = 0f;
                    if (x < r) dx = r - x - 0.5f;
                    else if (x >= size - r) dx = x - (size - r) + 0.5f;
                    if (y < r) dy = r - y - 0.5f;
                    else if (y >= size - r) dy = y - (size - r) + 0.5f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > r + 0.5f)
                    {
                        t.SetPixel(x, y, Color.clear);
                        continue;
                    }
                    float edgeAlpha = Mathf.Clamp01(r + 0.5f - dist);
                    bool isBorder = dist > r - 1.35f || x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    Color c = isBorder ? border : fill;
                    if (!isBorder && y >= size - 3)
                        c = Color.Lerp(c, new Color(topSheen.r, topSheen.g, topSheen.b, c.a), topSheen.a);
                    c.a *= edgeAlpha;
                    t.SetPixel(x, y, c);
                }
            }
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
