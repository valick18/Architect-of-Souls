using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>Life-creation tool: shows terrain data and suitability of the picked point, lets the player
    /// choose species, founder count and name, then founds a new independent settlement.</summary>
    public sealed class LifeCreationPanel : MonoBehaviour, IUiPanel
    {
        InteractionController _interaction;
        SettlementManager _settlements;
        Rect _rect, _hint;
        bool _visible;
        int _count = 2;
        string _name = "";
        readonly List<SpeciesDefinition> _species = new List<SpeciesDefinition>();

        public void Init(InteractionController interaction, SettlementManager settlements)
        {
            _interaction = interaction;
            _settlements = settlements;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => _visible && (_rect.Contains(p) || _hint.Contains(p));

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            _visible = _interaction != null && _interaction.Mode == InteractionMode.CreateLife && !(VillageLife.Possession.PossessionController.Instance != null && VillageLife.Possession.PossessionController.Instance.HudActive);
            if (!_visible) { _rect = _hint = Rect.zero; return; }
            UiStyles.Ensure();
            UiScale.Apply();
            float w = UiScale.VirtualWidth;
            _hint = new Rect(w * 0.5f - 360f, 56f, 720f, 30f);
            GUI.Label(_hint, "Нове плем'я: оберіть точку на поверхні (ЛКМ). Або створюйте людей по одній силами «Чоловік» і «Жінка». Esc: скасувати", UiStyles.Toast);
            if (!_interaction.HasSite) { _rect = Rect.zero; return; }

            var r = _interaction.Site;
            var sp = _interaction.SelectedSpecies;
            _rect = new Rect(w - 380f, 96f, 370f, 600f);
            GUILayout.BeginArea(_rect, UiStyles.Panel);
            GUILayout.Label("Нове плем'я", UiStyles.Title);
            SphericalMath.ToLatLon(_interaction.SiteDirection, out float lat, out float lon);
            GUILayout.Label("Координати: " + Mathf.Abs(lat).ToString("0.0") + "° " + (lat >= 0f ? "пн. ш." : "пд. ш.") + ", " +
                            Mathf.Abs(lon).ToString("0.0") + "° " + (lon >= 0f ? "сх. д." : "зх. д."), UiStyles.Label);
            GUILayout.Label("Біом: " + BiomeInfo.GetName(r.Center.Biome), UiStyles.Label);
            GUILayout.Label("Висота над рівнем моря: " + r.Center.Elevation.ToString("0.0") + " од.", UiStyles.Label);
            GUILayout.Label("Температура зараз: " + r.TemperatureNow.ToString("0") + " °C (середня " + r.Center.TemperatureC.ToString("0") + " °C)", UiStyles.Label);
            GUILayout.Space(6f);
            UiStyles.BarRow("Вода поблизу", r.Water, new Color(0.35f, 0.6f, 1f));
            UiStyles.BarRow("Родючість ґрунту", r.Fertility, new Color(0.45f, 0.8f, 0.35f));
            UiStyles.BarRow("Їжа (рослинність)", r.Food, new Color(0.75f, 0.85f, 0.3f));
            UiStyles.BarRow("Комфорт клімату", r.Comfort, new Color(1f, 0.7f, 0.3f));
            UiStyles.BarRow("Природні небезпеки", r.Hazard, new Color(1f, 0.4f, 0.35f));
            GUILayout.Space(6f);
            GUILayout.Label("Придатність (" + sp.DisplayName + "): " + r.Score.ToString("0") + "/100. " + r.Verdict, UiStyles.Header);
            GUILayout.Space(8f);

            _species.Clear();
            _species.AddRange(SpeciesRegistry.Species);
            var names = new string[_species.Count];
            for (int i = 0; i < names.Length; i++) names[i] = _species[i].DisplayName;
            int idx = Mathf.Max(0, _species.IndexOf(sp));
            GUILayout.Label("Вид істот", UiStyles.Small);
            int picked = GUILayout.Toolbar(idx, names, UiStyles.Button);
            if (picked != idx && picked >= 0 && picked < _species.Count)
            {
                _interaction.SelectedSpecies = _species[picked];
                _interaction.SetSite(_interaction.SiteDirection);
            }
            GUILayout.Label("Початкова кількість людей: " + _count + (_count == 2 ? " (перша пара)" : ""), UiStyles.Small);
            _count = Mathf.RoundToInt(GUILayout.HorizontalSlider(_count, sp.MinFounders, sp.MaxFounders));
            GUILayout.Space(10f);
            GUILayout.Label("Назва поселення (порожньо = автоматично)", UiStyles.Small);
            _name = GUILayout.TextField(_name ?? "", 32);

            bool can = _settlements.CanFoundAt(_interaction.SiteDirection, out string reason) && r.Valid;
            if (!can) GUILayout.Label(reason ?? r.Verdict, UiStyles.Warning);
            else if (r.Score < 30f) GUILayout.Label("Умови дуже суворі: вижити буде складно.", UiStyles.Warning);
            GUILayout.FlexibleSpace();
            GUI.enabled = can;
            if (GUILayout.Button("Створити поселення", UiStyles.ButtonActive, GUILayout.Height(34f)))
            {
                GUIUtility.keyboardControl = 0;
                if (_interaction.ConfirmCreateLife(_count, _name) != null) _name = "";
            }
            GUI.enabled = true;
            if (GUILayout.Button("Скасувати", UiStyles.Button))
            {
                GUIUtility.keyboardControl = 0;
                _interaction.CancelCreateLife();
            }
            GUILayout.EndArea();
        }
    }
}
