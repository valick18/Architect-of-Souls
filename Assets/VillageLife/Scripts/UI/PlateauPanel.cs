using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.UI.Toolkit;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 28: the small window of the god's tool «Розширити плато» (shown while the tool is chosen): the radius of the
    /// flat ground under the brush, the width of the slope round it, the height (taken where a stroke starts, or fixed
    /// and changed in steps), the faith per imprint. Two rings on the ground under the cursor show the flat part and the
    /// end of the slope.
    /// </summary>
    public sealed class PlateauPanel : MonoBehaviour
    {
        const float WinWidth = 380f;
        VisualElement _win;
        Slider _radius, _slope;
        Label _radiusVal, _slopeVal, _height, _cost;
        Button _fixed;
        LineRenderer _inner, _outer;
        bool _shown;

        static InteractionController Interaction => GameRoot.Instance != null ? GameRoot.Instance.Interaction : null;
        static GodPowers Powers => GameRoot.Instance != null ? GameRoot.Instance.Powers : null;

        public static void Ensure()
        {
            if (FindFirstObjectByType<PlateauPanel>() == null) new GameObject("PlateauPanel").AddComponent<PlateauPanel>();
        }

        void Update()
        {
            var it = Interaction;
            bool active = it != null && it.Mode == InteractionMode.GodPower && it.ActivePower == GodPower.Plateau && !MainMenuPanel.IsBlocking;
            var powers = Powers;
            if (!active && powers != null && powers.PlateauStroking) powers.PlateauEnd();
            if (_win == null) Build();
            if (_win != null && active != _shown)
            {
                _shown = active;
                _win.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
            }
            UpdateRings(active);
            if (!active || _win == null) return;
            _radiusVal.text = Mathf.RoundToInt(PlateauTool.Radius) + " од.";
            _slopeVal.text = Mathf.RoundToInt(PlateauTool.Slope) + " од.";
            _height.text = (PlateauTool.FixedHeight ? "Висота (фіксована): " : "Висота останнього мазка: ") + PlateauTool.Height.ToString("0.00") + " од. над морем";
            _cost.text = "Віра за мазок: " + PlateauTool.StampCost.ToString("0.0") + (powers != null ? " · є " + powers.Faith.ToString("0") : "");
            UiToolkitRoot.SetOn(_fixed, PlateauTool.FixedHeight);
        }

        void Build()
        {
            var ui = UiToolkitRoot.Instance;
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Розширити плато", () => { var it = Interaction; if (it != null) it.CancelMode(); }, WinWidth);
            _win.style.left = 14;
            _win.style.top = 300;
            var hint = UiToolkitRoot.Label("Натисніть ЛКМ на рівній землі й ведіть: земля під пензлем стане рівною на цій висоті. Ведіть по краях пагорба, щоб розширити верхівку. ПКМ або Esc — завершити.", 12, UiToolkitRoot.TextDim);
            hint.style.marginBottom = 6;
            _win.Add(hint);
            _radius = SliderRow("Рівна ділянка", PlateauTool.MinRadius, PlateauTool.MaxRadius, PlateauTool.Radius, v => PlateauTool.Radius = v, out _radiusVal);
            _slope = SliderRow("Схил по краю", PlateauTool.MinSlope, PlateauTool.MaxSlope, PlateauTool.Slope, v => PlateauTool.Slope = v, out _slopeVal);
            _height = UiToolkitRoot.Label("", 13, UiToolkitRoot.Text);
            _height.style.marginTop = 6;
            _win.Add(_height);
            var row = UiToolkitRoot.Row();
            row.style.flexWrap = Wrap.Wrap;
            _fixed = UiToolkitRoot.Button("Тримати висоту", null, () => PlateauTool.FixedHeight = !PlateauTool.FixedHeight);
            row.Add(_fixed);
            foreach (float step in new[] { -1f, -0.25f, 0.25f, 1f })
            {
                float s = step;
                var b = UiToolkitRoot.Button((s > 0f ? "+" : "") + s.ToString("0.##"), null, () =>
                {
                    PlateauTool.FixedHeight = true;
                    var w = GameRoot.Instance != null && GameRoot.Instance.World != null ? GameRoot.Instance.World.Data : null;
                    float min = w != null ? w.Settings.LandBase + 0.6f : 0.9f;
                    PlateauTool.Height = Mathf.Max(min, PlateauTool.Height + s);
                });
                b.style.width = 50;
                row.Add(b);
            }
            row.style.marginTop = 4;
            _win.Add(row);
            _cost = UiToolkitRoot.Label("", 12, UiToolkitRoot.TextDim);
            _cost.style.marginTop = 4;
            _win.Add(_cost);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        Slider SliderRow(string label, float lo, float hi, float value, System.Action<float> set, out Label val)
        {
            var row = UiToolkitRoot.Row();
            var l = UiToolkitRoot.Label(label, 13, UiToolkitRoot.Text);
            l.style.width = 120;
            l.style.flexShrink = 0;
            row.Add(l);
            var s = new Slider(lo, hi);
            s.SetValueWithoutNotify(value);
            s.style.flexGrow = 1;
            s.style.height = 20;
            row.Add(s);
            var v = UiToolkitRoot.Label("", 12, UiToolkitRoot.TextDim);
            v.style.width = 60;
            v.style.flexShrink = 0;
            row.Add(v);
            s.RegisterValueChangedCallback(e => set(e.newValue));
            _win.Add(row);
            val = v;
            return s;
        }

        // ---------------------------------------------------------------- the brush on the ground

        void UpdateRings(bool active)
        {
            var root = GameRoot.Instance;
            bool show = active && root != null && root.CameraRig != null && root.CameraRig.Cam != null && root.World != null && !UiBlocker.IsPointerOverUi;
            Vector3 dir = Vector3.zero;
            if (show)
            {
                var ray = root.CameraRig.Cam.ScreenPointToRay(InputService.PointerPosition);
                if (Physics.Raycast(ray, out var hit, 100000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) dir = root.World.DirectionOf(hit.point);
                else show = false;
            }
            if (_inner == null && show) { _inner = MakeRing(new Color(1f, 0.85f, 0.35f, 0.9f)); _outer = MakeRing(new Color(1f, 0.6f, 0.25f, 0.5f)); }
            if (_inner == null) return;
            _inner.enabled = _outer.enabled = show;
            if (!show) return;
            Ring(_inner, root.World, dir, PlateauTool.Radius);
            Ring(_outer, root.World, dir, PlateauTool.Radius + PlateauTool.Slope);
        }

        LineRenderer MakeRing(Color c)
        {
            var go = new GameObject("PlateauRing");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.loop = true;
            lr.positionCount = 48;
            lr.useWorldSpace = true;
            lr.widthMultiplier = 0.25f;
            lr.material = MaterialFactory.NewGlow(c, 1.2f);
            lr.startColor = lr.endColor = c;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        static void Ring(LineRenderer lr, Planet planet, Vector3 dir, float radius)
        {
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            for (int i = 0; i < lr.positionCount; i++)
            {
                float a = i * Mathf.PI * 2f / lr.positionCount;
                Vector3 d = SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), radius / planet.Data.Radius);
                planet.TryGetGround(d, out var p, out _);
                lr.SetPosition(i, p + d * 0.25f);
            }
        }
    }
}
