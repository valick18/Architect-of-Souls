using System;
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
            head.Add(Label(title, 20, Accent, true));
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
    }
}
