using UnityEngine;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.Technologies;

namespace VillageLife.UI
{
    /// <summary>Technology tree of the settlement in view: researched, in progress, available and locked.</summary>
    public sealed class TechPanel : MonoBehaviour, IUiPanel
    {
        public static TechPanel Instance { get; private set; }
        SettlementManager _settlements;
        PlanetCamera _camera;
        Rect _rect;
        Vector2 _scroll;
        public bool Visible;

        public void Init(SettlementManager settlements, PlanetCamera camera)
        {
            Instance = this;
            _settlements = settlements;
            _camera = camera;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => Visible && _rect.Contains(p);

        void Update()
        {
            if (InputService.Pressed(GameAction.TechTree)) Visible = !Visible;
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (!Visible || _settlements == null) return;
            UiStyles.Ensure();
            UiScale.Apply();
            var s = _settlements.NearestSettlement(_camera.FocusDirection, 150f);
            _rect = new Rect(UiScale.VirtualWidth * 0.5f - 360f, 60f, 720f, 660f);
            GUILayout.BeginArea(_rect, UiStyles.Panel);
            GUILayout.Label("Технології" + (s != null ? " · «" + s.Name + "»" : ""), UiStyles.Title);
            if (s == null)
            {
                GUILayout.Label("Наблизьте камеру до поселення, щоб побачити його знання.", UiStyles.Label);
            }
            else
            {
                var cur = s.Researching >= 0 ? TechTree.Get((TechId)s.Researching) : null;
                GUILayout.Label("Знання: " + s.ResearchPoints.ToString("0") + (cur != null ? " / " + cur.Cost.ToString("0") + " (" + cur.Name + ")" : ""), UiStyles.Label);
                if (cur != null) UiStyles.BarRow("Дослідження", s.ResearchPoints / cur.Cost, new Color(0.55f, 0.75f, 1f));
                GUILayout.Label("Знання дають дорослі (розумніші більше), мудреці біля вогнища, руїни, які знаходять дослідники, і сила «Осяяння». Клацніть доступну технологію, щоб вивчати її першою.", UiStyles.Small);
                int known = 0;
                foreach (var d in TechTree.Defs) if (TechTree.Has(s, d.Id)) known++;
                GUILayout.Label("Відкрито " + known + " з " + TechTree.Defs.Count, UiStyles.Small);
                GUILayout.Space(4f);
                _scroll = GUILayout.BeginScrollView(_scroll);
                int maxTier = TechTree.MaxTier;
                for (int tier = 0; tier <= maxTier; tier++)
                {
                    GUILayout.Label(TierName(tier), UiStyles.Header);
                    foreach (var d in TechTree.Defs)
                    {
                        if (d.Tier != tier) continue;
                        bool has = TechTree.Has(s, d.Id), avail = TechTree.Available(s, d.Id), active = cur != null && cur.Id == d.Id;
                        string req = "";
                        foreach (var r in d.Requires)
                        {
                            if (TechTree.Has(s, r)) continue;
                            var rd = TechTree.Get(r);
                            if (rd != null) req += (req.Length > 0 ? ", " : "") + rd.Name;
                        }
                        string state = has ? "відкрито" : active ? "вивчається" : avail ? d.Cost.ToString("0") + " знань" :
                            "потрібно: " + req + " (" + d.Cost.ToString("0") + " знань)";
                        GUILayout.BeginHorizontal();
                        GUI.enabled = avail && !has;
                        if (GUILayout.Button("      " + d.Name, active ? UiStyles.ButtonActive : UiStyles.Button, GUILayout.Width(200f), GUILayout.Height(28f)))
                            _settlements.SetResearch(s, d.Id);
                        GUI.enabled = true;
                        Rect tr = GUILayoutUtility.GetLastRect();   // Stage 19: an icon per technology, a padlock while it is out of reach
                        Icons.Draw(new Rect(tr.x + 4f, tr.y + 3f, 22f, 22f), PowerLocks.IconOf(d.Id), !has && !avail);
                        if (!has && !avail) Icons.DrawLock(tr);
                        GUILayout.BeginVertical();
                        GUILayout.Label(state + " · " + d.Description, has ? UiStyles.Small : UiStyles.Label);
                        GUILayout.Label("Ефект: " + d.Effect, UiStyles.Small);
                        GUILayout.EndVertical();
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.Space(4f);
                }
                GUILayout.Space(4f);
                GUILayout.Label("Зараз діє: робота ×" + TechTree.GeneralWorkBonus(s).ToString("0.00") +
                                ", дослідження ×" + TechTree.ResearchBonus(s).ToString("0.00") +
                                ", псування їжі ×" + TechTree.FoodDecayFactor(s).ToString("0.00") +
                                ", напади хижаків ×" + TechTree.DefenseFactor(s).ToString("0.00"), UiStyles.Small);
                GUILayout.EndScrollView();
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Закрити (T)", UiStyles.Button)) Visible = false;
            GUILayout.EndArea();
        }

        static string TierName(int tier) =>
            tier == 0 ? "Рівень 1 · Основи" : tier == 1 ? "Рівень 2 · Ремесла" : tier == 2 ? "Рівень 3 · Господарство" :
            tier == 3 ? "Рівень 4 · Майстерність" : "Рівень " + (tier + 1) + " · Знання";
    }

    /// <summary>History of the world: every notification with its day (design doc 12: events are stored).</summary>
    public sealed class JournalPanel : MonoBehaviour, IUiPanel
    {
        public static JournalPanel Instance { get; private set; }
        Rect _rect;
        GUIStyle _link;
        Vector2 _scroll;
        public bool Visible;

        public void Init() => Instance = this;
        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => Visible && _rect.Contains(p);

        void Update()
        {
            if (InputService.Pressed(GameAction.Journal)) Visible = !Visible;
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (!Visible) return;
            UiStyles.Ensure();
            UiScale.Apply();
            _rect = new Rect(UiScale.VirtualWidth * 0.5f - 360f, 70f, 720f, 620f);
            GUILayout.BeginArea(_rect, UiStyles.Panel);
            GUILayout.Label("Літопис світу", UiStyles.Title);
            _scroll = GUILayout.BeginScrollView(_scroll);
            var all = Notifications.All;
            if (_link == null)
            {
                _link = new GUIStyle(UiStyles.Small) { wordWrap = true };
                _link.hover.textColor = new Color(1f, 0.85f, 0.45f);
            }
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var e = all[i];
                // Stage 12: a click on a line with a place flies the camera there
                if (e.HasWhere) { if (GUILayout.Button("◎ День " + e.Day + ": " + e.Text, _link)) UiPanels.FocusOn(e); }
                else GUILayout.Label("День " + e.Day + ": " + e.Text, UiStyles.Small);
            }
            if (all.Count == 0) GUILayout.Label("Історія ще не почалася.", UiStyles.Label);
            GUILayout.EndScrollView();
            if (GUILayout.Button("Закрити (J)", UiStyles.Button)) Visible = false;
            GUILayout.EndArea();
        }
    }

    /// <summary>Selected building: state, residents, and the god's help (rebuild, speed up, priority).</summary>
    public sealed class BuildingPanel : MonoBehaviour, IUiPanel
    {
        InteractionController _interaction;
        SettlementManager _settlements;
        Rect _rect;
        bool _visible;

        public void Init(InteractionController interaction, SettlementManager settlements)
        {
            _interaction = interaction;
            _settlements = settlements;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => _visible && _rect.Contains(p);

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            var view = _interaction != null ? _interaction.SelectedBuilding : null;
            _visible = view != null && view.Data != null && _interaction.Mode == InteractionMode.Normal && !UiPanels.IsHidden("building");
            if (!_visible) return;
            UiStyles.Ensure();
            UiScale.Apply();
            var b = view.Data;
            var god = _interaction.God;
            _rect = new Rect(UiScale.VirtualWidth - 380f, 56f, 370f, 380f);
            GUILayout.BeginArea(_rect, UiStyles.Panel);
            GUILayout.Label(b.Name, UiStyles.Title);
            GUILayout.Label(view.Describe(), UiStyles.Label);
            if (b.UnderConstruction)
            {
                UiStyles.BarRow("Будівництво", b.Progress01, new Color(1f, 0.75f, 0.35f));
                UiStyles.BarRow("Деревина", b.WoodDelivered / Mathf.Max(1f, b.WoodRequired), new Color(0.75f, 0.55f, 0.35f));
            }
            if (b.Residents.Count > 0)
            {
                string names = "";
                foreach (int id in b.Residents)
                {
                    var v = _settlements.GetVillager(id);
                    if (v != null) names += (names.Length > 0 ? ", " : "") + v.FirstName;
                }
                GUILayout.Label("Живуть: " + names, UiStyles.Small);
            }
            GUILayout.Space(8f);
            GUILayout.Label("Допомога бога", UiStyles.Header);
            if (b.UnderConstruction)
            {
                GUI.enabled = god.Faith >= 10f;
                if (GUILayout.Button("Прискорити будову (10 віри)", UiStyles.Button) && god.TrySpend(10f))
                {
                    b.WoodDelivered = b.WoodRequired;
                    b.WorkDone = Mathf.Max(b.WorkDone, b.WorkRequired * 0.85f);
                    Notifications.Post(b.Name + ": божа допомога, будова майже завершена");
                }
                GUI.enabled = true;
                bool high = b.OrderedByGod;
                if (GUILayout.Button(high ? "Пріоритет: високий" : "Зробити пріоритетною", high ? UiStyles.ButtonActive : UiStyles.Button)) b.OrderedByGod = !high;
            }
            else if (b.Type == BuildingType.Hut && _settlements.GetRuntime(b.SettlementId) is SettlementRuntime hrt &&
                     b.Level < BuildingCatalog.MaxLevel(b.Type, hrt.Data))
            {
                bool stone = b.Level >= 2;
                float price = stone ? 12f : 8f;
                GUI.enabled = god.Faith >= price;
                string label = (stone ? "Перебудувати на кам'яний будинок (" : "Перебудувати на дерев'яний будинок (") + price.ToString("0") + " віри)";
                if (GUILayout.Button(label, UiStyles.Button) && god.Faith >= price && _settlements.StartUpgrade(hrt, b) && god.TrySpend(price))
                {
                    b.OrderedByGod = true;
                    Notifications.Post(b.Name + ": за божою волею почалася перебудова");
                }
                GUI.enabled = true;
            }
            else if (b.Type == BuildingType.Hut && b.Level == 2 && !b.UnderConstruction)
                GUILayout.Label("Кам'яний будинок відкриє технологія «Кам'яна кладка».", UiStyles.Small);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Закрити", UiStyles.Button)) _interaction.SelectBuilding(null);
            GUILayout.EndArea();
        }
    }
}
