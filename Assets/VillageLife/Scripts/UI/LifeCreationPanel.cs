using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>Life-creation tool: shows terrain data and suitability of the picked point, lets the player
    /// choose species, founder count and name, then founds a new independent settlement.
    /// UI Toolkit since the move from IMGUI (stage 26): the aiming hint on top and the window on the right are built
    /// lazily once the toolkit root exists and refreshed on a short timer. The toolkit root blocks world clicks under
    /// them, so this is no longer an IUiPanel. While the name field has the keyboard, game hotkeys are suspended
    /// (InputService.Suspended); Esc in the field cancels life creation as before.</summary>
    public sealed class LifeCreationPanel : MonoBehaviour
    {
        const float WinWidth = 370f, WinHeight = 600f;
        const float Inner = WinWidth - 30f;   // window padding and border

        static readonly Color HeaderColor = new Color(0.95f, 0.85f, 0.6f);
        static readonly Color WarningColor = new Color(1f, 0.55f, 0.45f);

        InteractionController _interaction;
        SettlementManager _settlements;
        bool _visible;
        int _count = 2;
        string _name = "";
        readonly List<SpeciesDefinition> _species = new List<SpeciesDefinition>();
        readonly List<Button> _speciesButtons = new List<Button>();
        string _speciesKey;
        float _refresh;
        bool _suspendedByMe;
        int _releaseFrame = -1;

        VisualElement _win, _speciesRow;
        Label _hint, _coords, _biome, _elevation, _temperature, _suitability, _countLabel, _warning;
        readonly VisualElement[] _bars = new VisualElement[5];
        SliderInt _slider;
        TextField _nameField;
        Button _create;

        public void Init(InteractionController interaction, SettlementManager settlements)
        {
            _interaction = interaction;
            _settlements = settlements;
        }

        void OnDisable() => ReleaseKeyboard(true);

        void OnDestroy()
        {
            if (_win != null) _win.RemoveFromHierarchy();
            if (_hint != null) _hint.RemoveFromHierarchy();
        }

        void Update()
        {
            if (_win == null) Build();
            if (_win == null) return;
            var poss = VillageLife.Possession.PossessionController.Instance;
            _visible = !MainMenuPanel.IsBlocking && _interaction != null && _settlements != null && _interaction.Mode == InteractionMode.CreateLife && !(poss != null && poss.HudActive);
            bool site = _visible && _interaction.HasSite;
            _hint.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
            _win.style.display = site ? DisplayStyle.Flex : DisplayStyle.None;
            UpdateKeyboard(site);
            if (!site) { _refresh = 0f; return; }
            _refresh -= Time.unscaledDeltaTime;
            if (_refresh > 0f) return;
            _refresh = 0.2f;
            Fill();
        }

        // ------------------------------------------------------------------ build

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;

            _hint = UiToolkitRoot.Label("Нове плем'я: оберіть точку на поверхні (ЛКМ). Або створюйте людей по одній силами «Чоловік» і «Жінка». Esc: скасувати", 14);
            _hint.style.position = Position.Absolute;
            _hint.style.left = new Length(50, LengthUnit.Percent);
            _hint.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            _hint.style.top = 56;
            _hint.style.width = 720;
            _hint.style.minHeight = 30;
            _hint.style.marginLeft = _hint.style.marginRight = 0;
            _hint.style.paddingLeft = _hint.style.paddingRight = 10;
            _hint.style.paddingTop = _hint.style.paddingBottom = 4;
            _hint.style.unityTextAlign = TextAnchor.MiddleLeft;
            _hint.style.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
            _hint.style.borderTopLeftRadius = _hint.style.borderTopRightRadius = _hint.style.borderBottomLeftRadius = _hint.style.borderBottomRightRadius = 5;
            _hint.style.display = DisplayStyle.None;
            ui.Add(_hint);

            _win = UiToolkitRoot.Window("Нове плем'я", null, WinWidth);
            _win.style.right = 10;
            _win.style.top = 96;
            _win.style.height = WinHeight;

            _coords = Text(15, UiToolkitRoot.Text);
            _biome = Text(15, UiToolkitRoot.Text);
            _elevation = Text(15, UiToolkitRoot.Text);
            _temperature = Text(15, UiToolkitRoot.Text);
            Space(6f);
            _bars[0] = BarRow(_win, "Вода поблизу", new Color(0.35f, 0.6f, 1f));
            _bars[1] = BarRow(_win, "Родючість ґрунту", new Color(0.45f, 0.8f, 0.35f));
            _bars[2] = BarRow(_win, "Їжа (рослинність)", new Color(0.75f, 0.85f, 0.3f));
            _bars[3] = BarRow(_win, "Комфорт клімату", new Color(1f, 0.7f, 0.3f));
            _bars[4] = BarRow(_win, "Природні небезпеки", new Color(1f, 0.4f, 0.35f));
            Space(6f);
            _suitability = Text(15, HeaderColor, true);
            Space(8f);

            Text(13, UiToolkitRoot.TextDim).text = "Вид істот";
            _speciesRow = UiToolkitRoot.Row();
            _speciesRow.style.flexWrap = Wrap.Wrap;
            _speciesRow.style.width = Inner;
            _speciesRow.style.flexShrink = 0;
            _speciesRow.style.marginTop = 2;
            _speciesRow.style.marginBottom = 4;
            _win.Add(_speciesRow);

            _countLabel = Text(13, UiToolkitRoot.TextDim);
            _slider = new SliderInt(1, 20);
            _slider.style.width = Inner;
            _slider.style.height = 22;
            _slider.style.flexShrink = 0;
            _slider.style.marginLeft = _slider.style.marginRight = 0;
            _slider.style.marginTop = 10;
            _slider.style.marginBottom = 8;
            StyleSlider(_slider);
            _slider.SetValueWithoutNotify(_count);
            _slider.RegisterValueChangedCallback(e => { _count = e.newValue; ShowCount(); });
            _win.Add(_slider);
            Space(10f);

            Text(13, UiToolkitRoot.TextDim).text = "Назва поселення (порожньо = автоматично)";
            _nameField = new TextField { maxLength = 32 };
            _nameField.SetValueWithoutNotify(_name ?? "");
            StyleTextField(_nameField);
            _nameField.RegisterValueChangedCallback(e => _name = e.newValue ?? "");
            _nameField.RegisterCallback<KeyDownEvent>(OnFieldKey, TrickleDown.TrickleDown);
            _win.Add(_nameField);

            _warning = Text(14, WarningColor);
            _warning.style.marginTop = 4;
            _warning.style.display = DisplayStyle.None;

            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            spacer.style.flexShrink = 1;
            _win.Add(spacer);

            _create = UiToolkitRoot.Button("Створити поселення", null, OnCreate);
            _create.style.height = 34;
            _create.style.width = Inner;
            _create.style.marginLeft = _create.style.marginRight = 0;
            _create.style.marginBottom = 4;
            _create.style.unityFontStyleAndWeight = FontStyle.Bold;
            UiToolkitRoot.SetOn(_create, true);
            _win.Add(_create);
            var cancel = UiToolkitRoot.Button("Скасувати", null, OnCancel);
            cancel.style.width = Inner;
            cancel.style.marginLeft = cancel.style.marginRight = 0;
            _win.Add(cancel);

            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        Label Text(int size, Color color, bool bold = false)
        {
            var l = UiToolkitRoot.Label("", size, color, bold);
            l.style.width = Inner;
            l.style.flexShrink = 0;
            l.style.marginLeft = l.style.marginRight = 0;
            l.style.marginBottom = 1;
            _win.Add(l);
            return l;
        }

        void Space(float h)
        {
            var e = new VisualElement();
            e.style.height = h;
            e.style.flexShrink = 0;
            _win.Add(e);
        }

        /// <summary>Label + bar row (like UiStyles.BarRow); returns the fill element.</summary>
        static VisualElement BarRow(VisualElement parent, string label, Color color)
        {
            var row = UiToolkitRoot.Row();
            row.style.width = Inner;
            row.style.height = 20;
            row.style.flexShrink = 0;
            var l = UiToolkitRoot.Label(label, 13, UiToolkitRoot.TextDim);
            l.style.width = 170;
            l.style.flexShrink = 0;
            l.style.marginLeft = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            row.Add(l);
            var bg = new VisualElement();
            bg.style.flexGrow = 1;
            bg.style.height = 12;
            bg.style.backgroundColor = new Color(0f, 0f, 0f, 0.5f);
            var fill = new VisualElement();
            fill.style.height = new Length(100, LengthUnit.Percent);
            fill.style.width = new Length(0, LengthUnit.Percent);
            fill.style.backgroundColor = color;
            bg.Add(fill);
            row.Add(bg);
            parent.Add(row);
            return fill;
        }

        static void SetBar(VisualElement fill, float value01)
        {
            if (fill != null) fill.style.width = new Length(Mathf.Clamp01(value01) * 100f, LengthUnit.Percent);
        }

        static void StyleSlider(SliderInt s)
        {
            var input = s.Q(className: "unity-base-slider__input");
            if (input != null) { input.style.flexGrow = 1; input.style.height = 20; }
            var drag = s.Q(className: "unity-base-slider__drag-container");
            if (drag != null) { drag.style.flexGrow = 1; drag.style.height = 20; }
            var tracker = s.Q(className: "unity-base-slider__tracker");
            if (tracker != null)
            {
                tracker.style.position = Position.Absolute;
                tracker.style.left = 0; tracker.style.right = 0;
                tracker.style.top = 8; tracker.style.height = 4;
                tracker.style.backgroundColor = new Color(1f, 1f, 1f, 0.18f);
                tracker.style.borderLeftWidth = tracker.style.borderRightWidth = tracker.style.borderTopWidth = tracker.style.borderBottomWidth = 0;
                tracker.style.borderTopLeftRadius = tracker.style.borderTopRightRadius = tracker.style.borderBottomLeftRadius = tracker.style.borderBottomRightRadius = 2;
            }
            var dragger = s.Q(className: "unity-base-slider__dragger");
            if (dragger != null)
            {
                dragger.style.position = Position.Absolute;
                dragger.style.width = 14; dragger.style.height = 14;
                dragger.style.top = 3;
                dragger.style.backgroundColor = UiToolkitRoot.Accent;
                dragger.style.borderLeftWidth = dragger.style.borderRightWidth = dragger.style.borderTopWidth = dragger.style.borderBottomWidth = 0;
                dragger.style.borderTopLeftRadius = dragger.style.borderTopRightRadius = dragger.style.borderBottomLeftRadius = dragger.style.borderBottomRightRadius = 7;
            }
        }

        static void StyleTextField(TextField f)
        {
            f.style.width = Inner;
            f.style.height = 26;
            f.style.flexShrink = 0;
            f.style.marginLeft = f.style.marginRight = 0;
            f.style.marginTop = 2;
            f.style.marginBottom = 2;
            f.style.fontSize = 14;
            f.style.color = UiToolkitRoot.Text;
            var input = f.Q(className: "unity-base-text-field__input");
            if (input == null) input = f.Q(className: "unity-text-field__input");
            if (input == null) return;
            input.style.flexGrow = 1;
            input.style.backgroundColor = new Color(0.04f, 0.05f, 0.07f, 1f);
            input.style.color = UiToolkitRoot.Text;
            input.style.borderTopColor = input.style.borderBottomColor = input.style.borderLeftColor = input.style.borderRightColor = UiToolkitRoot.PanelBorder;
            input.style.borderTopWidth = input.style.borderBottomWidth = input.style.borderLeftWidth = input.style.borderRightWidth = 1;
            input.style.borderTopLeftRadius = input.style.borderTopRightRadius = input.style.borderBottomLeftRadius = input.style.borderBottomRightRadius = 4;
            input.style.paddingLeft = input.style.paddingRight = 6;
            input.style.unityTextAlign = TextAnchor.MiddleLeft;
        }

        // ------------------------------------------------------------------ content

        void Fill()
        {
            var r = _interaction.Site;
            var sp = _interaction.SelectedSpecies;
            SphericalMath.ToLatLon(_interaction.SiteDirection, out float lat, out float lon);
            _coords.text = "Координати: " + Mathf.Abs(lat).ToString("0.0") + "° " + (lat >= 0f ? "пн. ш." : "пд. ш.") + ", " +
                           Mathf.Abs(lon).ToString("0.0") + "° " + (lon >= 0f ? "сх. д." : "зх. д.");
            _biome.text = "Біом: " + BiomeInfo.GetName(r.Center.Biome);
            _elevation.text = "Висота над рівнем моря: " + r.Center.Elevation.ToString("0.0") + " од.";
            _temperature.text = "Температура зараз: " + r.TemperatureNow.ToString("0") + " °C (середня " + r.Center.TemperatureC.ToString("0") + " °C)";
            SetBar(_bars[0], r.Water);
            SetBar(_bars[1], r.Fertility);
            SetBar(_bars[2], r.Food);
            SetBar(_bars[3], r.Comfort);
            SetBar(_bars[4], r.Hazard);
            _suitability.text = "Придатність (" + (sp != null ? sp.DisplayName : "") + "): " + r.Score.ToString("0") + "/100. " + r.Verdict;

            SyncSpecies(sp);
            if (sp != null)
            {
                int min = sp.MinFounders, max = Mathf.Max(sp.MinFounders, sp.MaxFounders);
                if (_slider.lowValue != min || _slider.highValue != max)
                {
                    if (min > _slider.highValue) { _slider.highValue = max; _slider.lowValue = min; }
                    else { _slider.lowValue = min; _slider.highValue = max; }
                }
                _count = Mathf.Clamp(_count, min, max);
            }
            if (_slider.value != _count) _slider.SetValueWithoutNotify(_count);
            ShowCount();
            if (!IsFocused(_nameField) && _nameField.value != (_name ?? "")) _nameField.SetValueWithoutNotify(_name ?? "");

            bool can = _settlements.CanFoundAt(_interaction.SiteDirection, out string reason) && r.Valid;
            string warn = !can ? (reason ?? r.Verdict) : r.Score < 30f ? "Умови дуже суворі: вижити буде складно." : null;
            _warning.text = warn ?? "";
            _warning.style.display = string.IsNullOrEmpty(warn) ? DisplayStyle.None : DisplayStyle.Flex;
            if (_create.enabledSelf != can)
            {
                _create.SetEnabled(can);
                _create.style.opacity = can ? 1f : 0.45f;
            }
        }

        void ShowCount()
        {
            _countLabel.text = "Початкова кількість людей: " + _count + (_count == 2 ? " (перша пара)" : "");
        }

        /// <summary>The species toolbar (GUILayout.Toolbar before): one button per species, the chosen one lit.</summary>
        void SyncSpecies(SpeciesDefinition sp)
        {
            _species.Clear();
            _species.AddRange(SpeciesRegistry.Species);
            string key = "";
            for (int i = 0; i < _species.Count; i++) key += _species[i].DisplayName + "|";
            if (key != _speciesKey)
            {
                _speciesKey = key;
                _speciesRow.Clear();
                _speciesButtons.Clear();
                for (int i = 0; i < _species.Count; i++)
                {
                    int index = i;
                    var b = UiToolkitRoot.Button(_species[i].DisplayName, null, () => PickSpecies(index));
                    b.style.flexGrow = 1;
                    b.style.marginTop = b.style.marginBottom = 2;
                    _speciesButtons.Add(b);
                    _speciesRow.Add(b);
                }
            }
            int idx = Mathf.Max(0, _species.IndexOf(sp));
            for (int i = 0; i < _speciesButtons.Count; i++) UiToolkitRoot.SetOn(_speciesButtons[i], i == idx);
        }

        void PickSpecies(int picked)
        {
            if (_interaction == null || !_interaction.HasSite) return;
            var sp = _interaction.SelectedSpecies;
            int idx = Mathf.Max(0, _species.IndexOf(sp));
            if (picked == idx || picked < 0 || picked >= _species.Count) return;
            _interaction.SelectedSpecies = _species[picked];
            _interaction.SetSite(_interaction.SiteDirection);
            _refresh = 0f;
        }

        void OnCreate()
        {
            if (_interaction == null || !_interaction.HasSite) return;
            GUIUtility.keyboardControl = 0;
            BlurField();
            if (_interaction.ConfirmCreateLife(_count, _name) != null)
            {
                _name = "";
                _nameField.SetValueWithoutNotify("");
            }
            _refresh = 0f;
        }

        void OnCancel()
        {
            GUIUtility.keyboardControl = 0;
            BlurField();
            if (_interaction != null) _interaction.CancelCreateLife();
        }

        /// <summary>Esc in the name field: hotkeys are suspended while typing, so the field cancels life creation itself
        /// (the old IMGUI field let GameAction.Cancel through).</summary>
        void OnFieldKey(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Escape) return;
            evt.StopPropagation();
            OnCancel();
        }

        // ------------------------------------------------------------------ keyboard

        static bool IsFocused(TextField f)
        {
            if (f == null || f.panel == null || f.panel.focusController == null) return false;
            var ve = f.panel.focusController.focusedElement as VisualElement;
            return ve != null && (ve == f || ve.GetFirstAncestorOfType<TextField>() == f);
        }

        /// <summary>True while any UI Toolkit text field has the keyboard.</summary>
        static bool TypingInToolkit()
        {
            var ui = UiToolkitRoot.Instance;
            var root = ui != null ? ui.Root : null;
            var fc = root != null && root.panel != null ? root.panel.focusController : null;
            var focused = fc != null ? fc.focusedElement : null;
            if (focused is TextField) return true;
            var ve = focused as VisualElement;
            return ve != null && ve.GetFirstAncestorOfType<TextField>() != null;
        }

        void BlurField()
        {
            if (_nameField != null && IsFocused(_nameField)) _nameField.Blur();
        }

        /// <summary>Suspends game hotkeys while the name field is typed in (released one frame after it loses focus, so
        /// the key that ended typing never reaches the game). A click outside the toolkit windows ends typing.</summary>
        void UpdateKeyboard(bool shown)
        {
            if (!shown) BlurField();
            else if (IsFocused(_nameField) && InputService.LeftPressed && UiToolkitRoot.Instance != null &&
                     !UiToolkitRoot.Instance.ContainsPointer(UiScale.ScreenToGui(InputService.PointerPosition)))
                BlurField();
            bool typing = shown && IsFocused(_nameField);
            if (typing)
            {
                _releaseFrame = -1;
                if (!InputService.Suspended) { InputService.Suspended = true; _suspendedByMe = true; }
                return;
            }
            ReleaseKeyboard(false);
        }

        void ReleaseKeyboard(bool now)
        {
            if (!_suspendedByMe) return;
            if (!now && TypingInToolkit()) return;   // another toolkit field took the keyboard: keep the game quiet
            if (!now && _releaseFrame < 0) { _releaseFrame = Time.frameCount + 1; return; }
            if (!now && Time.frameCount < _releaseFrame) return;
            InputService.Suspended = false;
            _suspendedByMe = false;
            _releaseFrame = -1;
        }
    }
}
