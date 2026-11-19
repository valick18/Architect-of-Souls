using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;

namespace VillageLife.UI.Toolkit
{
    /// <summary>
    /// Stage 22: the base of the move from IMGUI to UI Toolkit. One UIDocument with panel settings made at run
    /// time (no assets needed): scales with the screen like the old UI (reference 1080 p), uses the game's font,
    /// draws over the IMGUI windows and blocks world clicks under its windows (registered with UiBlocker).
    /// Windows are built from the small helpers below (Window, Row, Label, Button, Icon) in the game's colours.
    /// Migrated so far: the storehouse window, the journal of the god's interventions.
    /// Stage 25: the panel uses the default runtime theme (Resources/UI/VillageLifeTheme.tss) so scroll views, buttons
    /// and scrollbars lay out as they should; without it the helpers below still set every style they depend on
    /// (scroll view layout, clipping, buttons that never shrink or wrap). TabBar: real tabs with an underline.
    /// </summary>
    public sealed class UiToolkitRoot : MonoBehaviour, IUiPanel
    {
        public static UiToolkitRoot Instance { get; private set; }

        public static readonly Color PanelBg = new Color(0.09f, 0.1f, 0.13f, 0.94f);
        public static readonly Color PanelBorder = new Color(0.95f, 0.72f, 0.35f, 0.55f);
        public static readonly Color Text = new Color(0.93f, 0.92f, 0.88f);
        public static readonly Color TextDim = new Color(0.72f, 0.72f, 0.7f);
        public static readonly Color Accent = new Color(0.95f, 0.65f, 0.25f);
        public static readonly Color Warn = new Color(1f, 0.55f, 0.4f);
        public static readonly Color ButtonBg = new Color(0.2f, 0.22f, 0.27f, 1f);
        public static readonly Color ButtonOn = new Color(0.62f, 0.4f, 0.14f, 1f);

        UIDocument _doc;
        PanelSettings _settings;
        Font _font;

        public VisualElement Root => _doc != null ? _doc.rootVisualElement : null;

        public static UiToolkitRoot Ensure(GameObject host)
        {
            if (Instance != null) return Instance;
            var r = host.GetComponent<UiToolkitRoot>();
            if (r == null) r = host.AddComponent<UiToolkitRoot>();
            return r;
        }

        void Awake()
        {
            Instance = this;
            _settings = ScriptableObject.CreateInstance<PanelSettings>();
            _settings.name = "VillageLifePanel";
            _settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            _settings.referenceResolution = new Vector2Int(1920, 1080);
            _settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            _settings.match = 1f;
            _settings.sortingOrder = 50;
            _settings.clearColor = false;
            // Stage 25: without a theme the built-in controls (ScrollView, Scroller) had no layout: content spilled out of
            // the windows, rows overlapped and buttons were squeezed to a few letters
            ThemeStyleSheet theme = null;
            try { theme = Resources.Load<ThemeStyleSheet>("UI/VillageLifeTheme"); } catch (Exception) { theme = null; }
            if (theme != null) _settings.themeStyleSheet = theme;
            _doc = gameObject.AddComponent<UIDocument>();
            _doc.panelSettings = _settings;
            try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { _font = null; }
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_settings != null) Destroy(_settings);
        }

        /// <summary>Adds a window (or any element) to the root, with the game's font.</summary>
        public void Add(VisualElement e)
        {
            var root = Root;
            if (root == null) return;
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = 0; root.style.top = 0; root.style.right = 0; root.style.bottom = 0;
            if (_font != null) root.style.unityFontDefinition = FontDefinition.FromFont(_font);
            root.Add(e);
        }

        /// <summary>IUiPanel: true when the pointer (GUI space) is over a visible UI Toolkit window.</summary>
        public bool ContainsPointer(Vector2 gui)
        {
            var root = Root;
            if (root == null || root.panel == null) return false;
            Vector2 p = RuntimePanelUtils.ScreenToPanel(root.panel, gui * UiScale.Factor);
            var picked = root.panel.Pick(p);
            return picked != null && picked != root;
        }

        // ------------------------------------------------------------------ helpers

        public static VisualElement Window(string title, Action onClose, float width)
        {
            var w = new VisualElement();
            w.style.position = Position.Absolute;
            w.style.width = width;
            w.style.backgroundColor = PanelBg;
            w.style.borderTopColor = w.style.borderBottomColor = w.style.borderLeftColor = w.style.borderRightColor = PanelBorder;
            w.style.borderTopWidth = w.style.borderBottomWidth = w.style.borderLeftWidth = w.style.borderRightWidth = 1;
            w.style.borderTopLeftRadius = w.style.borderTopRightRadius = w.style.borderBottomLeftRadius = w.style.borderBottomRightRadius = 8;
            w.style.paddingLeft = w.style.paddingRight = 14;
            w.style.paddingTop = w.style.paddingBottom = 10;
            var head = Row();
            head.style.justifyContent = Justify.SpaceBetween;
            head.style.marginBottom = 6;
            var t = Label(title, 20, Accent, true);
            t.style.flexGrow = 1;
            head.Add(t);
            if (onClose != null)
            {
                var x = Button("✕", null, onClose);
                x.style.width = 30;
                head.Add(x);
            }
            w.Add(head);
            return w;
        }

        public static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        public static Label Label(string text, int size = 14, Color? color = null, bool bold = false)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color ?? Text;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.whiteSpace = WhiteSpace.Normal;
            l.style.marginLeft = l.style.marginRight = 2;
            l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            l.style.flexShrink = 1;
            return l;
        }

        public static Button Button(string text, string icon, Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.style.height = 28;
            b.style.fontSize = 14;
            b.style.color = Text;
            b.style.backgroundColor = ButtonBg;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 0;
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 5;
            b.style.marginLeft = b.style.marginRight = 2;
            b.style.paddingLeft = b.style.paddingRight = 8;
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.flexShrink = 0;                       // Stage 25: never squeezed into syllables
            b.style.whiteSpace = WhiteSpace.NoWrap;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.marginTop = b.style.marginBottom = 0;
            b.style.paddingTop = b.style.paddingBottom = 0;
            if (icon != null)
            {
                var img = Icon(icon, 20);
                img.style.marginRight = 6;
                b.Insert(0, img);
            }
            b.RegisterCallback<MouseEnterEvent>(_ => b.style.backgroundColor = Color.Lerp(ButtonBg, Accent, 0.25f));
            b.RegisterCallback<MouseLeaveEvent>(_ => b.style.backgroundColor = b.userData is bool on && on ? ButtonOn : ButtonBg);
            return b;
        }

        public static void SetOn(Button b, bool on)
        {
            b.userData = on;
            b.style.backgroundColor = on ? ButtonOn : ButtonBg;
        }

        public static Image Icon(string key, float size)
        {
            var img = new Image { image = Icons.Get(key), scaleMode = ScaleMode.ScaleToFit };
            img.style.width = size;
            img.style.height = size;
            img.pickingMode = PickingMode.Ignore;
            return img;
        }

        /// <summary>Stage 25: a vertical scroll view that keeps its content inside (clipped, scrollbar on the right).</summary>
        public static ScrollView Scroll(float maxHeight)
        {
            var s = new ScrollView(ScrollViewMode.Vertical);
            s.style.maxHeight = maxHeight;
            s.style.flexShrink = 1;
            s.style.overflow = Overflow.Hidden;
            s.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            s.verticalScrollerVisibility = ScrollerVisibility.Auto;
            var box = s.Q(className: "unity-scroll-view__content-and-vertical-scroll-container");
            if (box != null)
            {
                box.style.flexDirection = FlexDirection.Row;
                box.style.flexGrow = 1;
                box.style.flexShrink = 1;
            }
            var vp = s.contentViewport;
            if (vp != null)
            {
                vp.style.overflow = Overflow.Hidden;
                vp.style.flexGrow = 1;
                vp.style.flexShrink = 1;
            }
            s.contentContainer.style.flexShrink = 0;
            StyleScroller(s.verticalScroller);
            return s;
        }

        static void StyleScroller(Scroller sc)
        {
            if (sc == null) return;
            sc.style.width = 10;
            sc.style.flexShrink = 0;
            sc.style.marginLeft = 4;
            sc.style.borderLeftWidth = sc.style.borderRightWidth = sc.style.borderTopWidth = sc.style.borderBottomWidth = 0;
            sc.style.backgroundColor = new Color(0f, 0f, 0f, 0f);
            if (sc.lowButton != null) sc.lowButton.style.display = DisplayStyle.None;
            if (sc.highButton != null) sc.highButton.style.display = DisplayStyle.None;
            if (sc.slider != null)
            {
                sc.slider.style.flexGrow = 1;
                sc.slider.style.marginLeft = sc.slider.style.marginRight = sc.slider.style.marginTop = sc.slider.style.marginBottom = 0;
            }
            var tracker = sc.Q(className: "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.backgroundColor = new Color(1f, 1f, 1f, 0.06f);
                tracker.style.borderLeftWidth = tracker.style.borderRightWidth = tracker.style.borderTopWidth = tracker.style.borderBottomWidth = 0;
                tracker.style.borderTopLeftRadius = tracker.style.borderTopRightRadius = tracker.style.borderBottomLeftRadius = tracker.style.borderBottomRightRadius = 4;
            }
            var drag = sc.Q(className: "unity-base-slider__dragger");
            if (drag != null)
            {
                drag.style.backgroundColor = Color.Lerp(ButtonBg, Accent, 0.45f);
                drag.style.borderLeftWidth = drag.style.borderRightWidth = drag.style.borderTopWidth = drag.style.borderBottomWidth = 0;
                drag.style.borderTopLeftRadius = drag.style.borderTopRightRadius = drag.style.borderBottomLeftRadius = drag.style.borderBottomRightRadius = 4;
            }
        }

        /// <summary>Stage 25: a thin separator line.</summary>
        public static VisualElement Separator(float marginY = 6f)
        {
            var e = new VisualElement();
            e.style.height = 1;
            e.style.flexShrink = 0;
            e.style.marginTop = e.style.marginBottom = marginY;
            e.style.backgroundColor = new Color(PanelBorder.r, PanelBorder.g, PanelBorder.b, 0.3f);
            return e;
        }
    }

    /// <summary>
    /// Stage 25: a row of tabs (one selected, underlined in the accent colour). Tabs keep their natural width and wrap
    /// to a second line when the window is narrow, they are never squeezed.
    /// </summary>
    public sealed class TabBar : VisualElement
    {
        readonly List<Button> _tabs = new List<Button>();
        readonly Action<int> _changed;
        public int Selected { get; private set; } = -1;

        public TabBar(IList<string> names, int selected, Action<int> changed)
        {
            _changed = changed;
            style.flexDirection = FlexDirection.Row;
            style.flexWrap = Wrap.Wrap;
            style.flexShrink = 0;
            style.marginTop = 4;
            style.marginBottom = 8;
            style.borderBottomWidth = 1;
            style.borderBottomColor = new Color(UiToolkitRoot.PanelBorder.r, UiToolkitRoot.PanelBorder.g, UiToolkitRoot.PanelBorder.b, 0.35f);
            for (int i = 0; i < names.Count; i++)
            {
                int index = i;
                var b = new Button(() => Select(index, true)) { text = names[i] };
                b.style.height = 30;
                b.style.fontSize = 14;
                b.style.flexShrink = 0;
                b.style.whiteSpace = WhiteSpace.NoWrap;
                b.style.unityTextAlign = TextAnchor.MiddleCenter;
                b.style.marginLeft = b.style.marginRight = b.style.marginTop = 0;
                b.style.marginBottom = -1;
                b.style.paddingLeft = b.style.paddingRight = 12;
                b.style.paddingTop = b.style.paddingBottom = 0;
                b.style.borderLeftWidth = b.style.borderRightWidth = b.style.borderTopWidth = 0;
                b.style.borderBottomWidth = 3;
                b.style.borderTopLeftRadius = b.style.borderTopRightRadius = 6;
                b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 0;
                b.RegisterCallback<MouseEnterEvent>(_ => { if (index != Selected) b.style.backgroundColor = new Color(1f, 1f, 1f, 0.06f); });
                b.RegisterCallback<MouseLeaveEvent>(_ => Paint(index));
                _tabs.Add(b);
                Add(b);
            }
            Select(selected, false);
        }

        public int Count => _tabs.Count;

        public void SetText(int i, string text) { if (i >= 0 && i < _tabs.Count) _tabs[i].text = text; }

        public void SetVisible(int i, bool visible) { if (i >= 0 && i < _tabs.Count) _tabs[i].style.display = visible ? DisplayStyle.Flex : DisplayStyle.None; }

        public void Select(int index, bool notify)
        {
            if (index < 0 || index >= _tabs.Count) index = 0;
            bool changed = index != Selected;
            Selected = index;
            for (int i = 0; i < _tabs.Count; i++) Paint(i);
            if (notify && changed && _changed != null) _changed(index);
        }

        void Paint(int i)
        {
            var b = _tabs[i];
            bool on = i == Selected;
            b.style.backgroundColor = on ? new Color(UiToolkitRoot.Accent.r, UiToolkitRoot.Accent.g, UiToolkitRoot.Accent.b, 0.14f) : new Color(0f, 0f, 0f, 0f);
            b.style.borderBottomColor = on ? UiToolkitRoot.Accent : new Color(0f, 0f, 0f, 0f);
            b.style.color = on ? UiToolkitRoot.Text : UiToolkitRoot.TextDim;
            b.style.unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal;
        }
    }
}
