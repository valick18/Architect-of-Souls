using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 42: Dedicated Monarchy & Kingdom information panel (hotkey K or «Вікна» menu).
    /// Displays ruler portrait & title, government form, dynasty, age, reign duration, heir,
    /// ruling style, taxes, popularity, stability, unrest/revolution stage, achievements,
    /// and scrollable history of past rulers for every independent kingdom on the planet.
    /// </summary>
    public sealed class MonarchyPanel : MonoBehaviour, IUiPanel
    {
        public static MonarchyPanel Instance { get; private set; }
        public bool Visible;

        SettlementManager _settlements;
        PlanetCamera _camera;
        SimulationClock _clock;
        Rect _win;
        Vector2 _scroll;
        Vector2 _tabScroll49;
        int _selectedSettlementId = -1;

        public void Init(SettlementManager settlements, PlanetCamera camera, SimulationClock clock)
        {
            Instance = this;
            _settlements = settlements;
            _camera = camera;
            _clock = clock;
        }

        public void Toggle() => Visible = !Visible;

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);

        public bool ContainsPointer(Vector2 p) => Visible && _win.Contains(p);

        void Update()
        {
            if (MainMenuPanel.IsBlocking) return;
            var kb = Keyboard.current;
            if (kb != null && kb.kKey.wasPressedThisFrame && GUIUtility.keyboardControl == 0)
                Toggle();
            if (Visible && kb != null && kb.escapeKey.wasPressedThisFrame)
                Visible = false;
        }

        void OnGUI()
        {
            if (!Visible || MainMenuPanel.IsBlocking || _settlements == null) return;
            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = -10;

            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            float w = Mathf.Min(720f, vw - 40f);
            float h = Mathf.Min(650f, vh - 90f);
            _win = new Rect((vw - w) * 0.5f, Mathf.Max(56f, (vh - h) * 0.5f), w, h);

            GUI.Box(_win, GUIContent.none, UiStyles.Panel);
            // Stage 73 (report 183503): sleek royal gold header bar & accent line
            var prevBg = GUI.color;
            GUI.color = new Color(0.16f, 0.19f, 0.26f, 0.96f);
            GUI.DrawTexture(new Rect(_win.x + 2f, _win.y + 2f, w - 4f, 40f), Texture2D.whiteTexture);
            GUI.color = new Color(0.88f, 0.68f, 0.24f, 0.85f);
            GUI.DrawTexture(new Rect(_win.x + 2f, _win.y + 42f, w - 4f, 2f), Texture2D.whiteTexture);
            GUI.color = prevBg;

            GUI.Label(new Rect(_win.x + 18f, _win.y + 10f, w - 200f, 28f), Loc.Tr("Королівство і влада (K)"), UiStyles.Title);
            if (DiplomacyPanel.Instance != null && GUI.Button(new Rect(_win.xMax - 172f, _win.y + 9f, 128f, 26f), Loc.Tr("Дипломатія (L)"), UiStyles.Button))
            {
                Visible = false;
                DiplomacyPanel.Instance.Toggle();
                return;
            }
            if (GUI.Button(new Rect(_win.xMax - 36f, _win.y + 9f, 26f, 26f), "×", UiStyles.Button))
            {
                Visible = false;
                return;
            }

            // Kingdom selector bar (supports multiple independent kingdoms)
            var list = _settlements.Settlements;
            SettlementData current = null;
            if (_selectedSettlementId > 0)
            {
                var found = _settlements.GetSettlement(_selectedSettlementId);
                if (found != null && !found.Erased && found.Population > 0) current = found;
            }
            if (current == null && _camera != null)
                current = _settlements.NearestSettlement(_camera.FocusDirection, 250f);
            if (current == null)
            {
                for (int i = 0; i < list.Count; i++)
                    if (list[i] != null && !list[i].Erased && list[i].Population > 0) { current = list[i]; break; }
            }

            float y = _win.y + 44f;
            GUILayout.BeginArea(new Rect(_win.x + 14f, y, w - 28f, h - 56f));

            if (current == null)
            {
                GUILayout.Label(Loc.Tr("На планеті ще немає активних поселень чи королівств."), UiStyles.Small);
                GUILayout.EndArea();
                return;
            }
            _selectedSettlementId = current.Id;

            // Stage 49: scrollable horizontal selector for ALL living kingdoms/settlements
            _tabScroll49 = GUILayout.BeginScrollView(_tabScroll49, true, false, GUILayout.Height(42f));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased || s.Population <= 0) continue;
                var st = s.Id == current.Id ? UiStyles.ButtonActive : UiStyles.Button;
                if (GUILayout.Button(Loc.Tr(s.Name), st, GUILayout.Height(24f), GUILayout.MinWidth(92f)))
                {
                    _selectedSettlementId = s.Id;
                    current = s;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.EndScrollView();
            GUILayout.Space(4f);

            var m = _settlements.EnsureMonarchy42(current);
            var ruler = _settlements.GetVillager(m.RulerId);
            if (ruler == null || !ruler.Alive) ruler = _settlements.GetVillager(current.LeaderId);
            int curDay = _clock != null ? _clock.State.Day : 1;

            // Top card: framed royal ruler card with gold portrait border
            GUILayout.BeginVertical(UiStyles.Panel);
            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            GUILayout.Space(8f);
            Rect portRect = GUILayoutUtility.GetRect(98f, 98f, GUILayout.Width(98f), GUILayout.Height(98f));
            var pc = GUI.color;
            GUI.color = new Color(0.86f, 0.66f, 0.24f, 0.90f);
            GUI.DrawTexture(portRect, Texture2D.whiteTexture);
            GUI.color = new Color(0.11f, 0.13f, 0.18f, 1f);
            GUI.DrawTexture(new Rect(portRect.x + 2f, portRect.y + 2f, portRect.width - 4f, portRect.height - 4f), Texture2D.whiteTexture);
            GUI.color = pc;
            Texture portrait = ruler != null ? PortraitStudio.Get(ruler) : null;
            if (portrait != null)
                GUI.DrawTexture(new Rect(portRect.x + 3f, portRect.y + 3f, portRect.width - 6f, portRect.height - 6f), portrait, ScaleMode.ScaleToFit);
            else
                GUI.Label(portRect, "♦", UiStyles.Title);

            GUILayout.Space(14f);
            GUILayout.BeginVertical();
            bool hasCastle = SettlementManager.HasUsableCastle42(current);
            bool isCrownedMonarchy = m.Government == (int)GovernmentType42.Monarchy && hasCastle;
            string govName = m.Government == (int)GovernmentType42.Monarchy && !hasCastle
                ? "Вождівство (потрібен Замок для коронації)"
                : MonarchyNames42.Government(m.Government);
            string title = ruler == null ? "Правитель"
                : (m.Government == (int)GovernmentType42.Monarchy && !hasCastle
                    ? (ruler.Gender == Gender.Female ? "Вождиня" : "Вождь")
                    : MonarchyNames42.RulerTitle(m.Government, ruler.Gender == Gender.Female, Technologies.TechTree.Has(current, Technologies.TechId.Modernism)));
            GUILayout.BeginHorizontal();
            GUILayout.Label(Loc.Tr(title + ": " + (ruler != null ? ruler.FullName : "немає")), UiStyles.Header);
            if (ruler != null && ruler.Alive && _camera != null && GUILayout.Button(Loc.Tr("Знайти"), UiStyles.Button, GUILayout.Width(80f), GUILayout.Height(24f)))
                _camera.FocusOn(ruler.Position, _camera.SettlementAltitude * 0.65f);
            GUILayout.Space(6f);
            GUILayout.EndHorizontal();
            GUILayout.Label(Loc.Tr("Устрій: " + govName + (isCrownedMonarchy ? "   ·   Династія: " + (string.IsNullOrEmpty(m.DynastyName) ? "—" : m.DynastyName) : "")), UiStyles.Small);

            int age = ruler != null ? Mathf.FloorToInt(ruler.AgeYears) : 0;
            int reignDays = Mathf.Max(0, curDay - m.ReignStartDay);
            float reignYears = reignDays / (float)SimulationTime.DaysPerYear;
            GUILayout.Label(Loc.Tr("Вік правителя: " + (ruler != null ? age + " р." : "—") +
                            "   ·   На троні: " + reignYears.ToString("0.0") + " р. (" + reignDays + " дн.)"), UiStyles.Small);

            var heir = _settlements.GetHeir42(current, out string heirRel);
            string heirLine = heir != null ? (heir.FullName + " (" + heirRel + ", " + Mathf.FloorToInt(heir.AgeYears) + " р.)") : heirRel;
            GUILayout.Label(Loc.Tr("Спадкоємець: " + heirLine), UiStyles.Small);

            GUILayout.Label(Loc.Tr("Стиль правління: " + MonarchyNames42.Style(m.RuleStyle) +
                            "   ·   Податок: " + Mathf.RoundToInt(m.TaxRate * 100f) + "%" +
                            "   ·   Заслуги: " + m.Achievements + "/5" + (m.StatueErected ? " (статуя встановлена)" : "")), UiStyles.Small);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            GUILayout.EndVertical();

            GUILayout.Space(8f);

            // Realm state progress bars inside a clean card
            GUILayout.BeginVertical(UiStyles.Panel);
            GUILayout.Space(6f);
            DrawMetricBar(Loc.Tr("Популярність"), m.Popularity, new Color(0.32f, 0.82f, 0.46f));
            DrawMetricBar(Loc.Tr("Стабільність"), m.Stability, new Color(0.32f, 0.68f, 0.96f));
            Color unrestCol = m.Unrest >= 70f ? new Color(0.92f, 0.22f, 0.20f) :
                              m.Unrest >= 35f ? new Color(0.95f, 0.65f, 0.20f) : new Color(0.45f, 0.72f, 0.50f);
            DrawMetricBar(Loc.Tr("Невдоволення (" + MonarchyNames42.RevStage(m.RevStage) + ")"), m.Unrest, unrestCol);
            GUILayout.Space(4f);
            GUILayout.EndVertical();

            if (m.RevStage >= (int)RevolutionStage42.Uprising && m.RebelLeaderId >= 0)
            {
                var rl = _settlements.GetVillager(m.RebelLeaderId);
                GUILayout.Label(Loc.Tr("Лідер повстання: " + (rl != null ? rl.FullName : "невідомий") +
                                (m.RevStage == (int)RevolutionStage42.CivilWar
                                    ? "  |  Сили: повстанці " + m.RebelStrength.ToString("0") + " vs лоялісти " + m.LoyalistStrength.ToString("0")
                                    : "")), UiStyles.Small);
            }
            if (!string.IsNullOrEmpty(m.ExiledDynastyName) && m.ClaimantId >= 0)
            {
                var cl = _settlements.GetVillager(m.ClaimantId);
                if (cl != null && cl.Alive)
                    GUILayout.Label(Loc.Tr("Претендент у вигнанні: " + cl.FullName + " (" + m.ExiledDynastyName + ")"), UiStyles.Small);
            }

            GUILayout.Space(8f);
            // Stage 49: Visual Succession Tree (Дерево спадкоємців)
            GUILayout.BeginHorizontal();
            GUILayout.Label(Loc.Tr("Дерево спадкоємців"), UiStyles.Header);
            if (ruler != null && GUILayout.Button(Loc.Tr("Родинне дерево"), UiStyles.Button, GUILayout.Width(140f), GUILayout.Height(22f)))
                FamilyTreePanel.Open(ruler.Id);
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            if (ruler != null)
            {
                var spouse = ruler.SpouseId >= 0 ? _settlements.GetVillager(ruler.SpouseId) : null;
                string rootLine = "♦ " + ruler.FullName + " (" + Mathf.FloorToInt(ruler.AgeYears) + " р.)" +
                                  (spouse != null && spouse.Alive ? "  +  " + spouse.FullName + " (" + Mathf.FloorToInt(spouse.AgeYears) + " р.)" : "");
                GUILayout.Label(Loc.Tr(rootLine), UiStyles.Small);

                var kids = new List<VillagerData>();
                foreach (var cid in GenealogyBook.Children(ruler.Id))
                {
                    var kv = _settlements.GetVillager(cid);
                    if (kv != null && kv.Alive) kids.Add(kv);
                }
                kids.Sort((a, b) => b.AgeYears.CompareTo(a.AgeYears));
                if (kids.Count == 0)
                {
                    GUILayout.Label(Loc.Tr("  +-- Прямих нащадків поки немає" + (heir != null ? " · Спадкоємець: " + heir.FullName : "")), UiStyles.Small);
                }
                else
                {
                    for (int ki = 0; ki < kids.Count; ki++)
                    {
                        var k = kids[ki];
                        bool last = ki == kids.Count - 1;
                        string branch = last ? "  +-- " : "  +-- ";
                        string badge = (heir != null && k.Id == heir.Id) ? " [Спадкоємець #1]" : " [#" + (ki + 1) + "]";
                        GUILayout.BeginHorizontal();
                        GUILayout.Label(Loc.Tr(branch + k.FullName + " (" + Mathf.FloorToInt(k.AgeYears) + " р.)" + badge), UiStyles.Small);
                        if (_camera != null && GUILayout.Button(Loc.Tr("Знайти"), UiStyles.Button, GUILayout.Width(64f), GUILayout.Height(20f)))
                            _camera.FocusOn(k.Position, _camera.SettlementAltitude * 0.65f);
                        GUILayout.EndHorizontal();
                        // Grandchildren
                        var gkids = GenealogyBook.Children(k.Id);
                        for (int gi = 0; gi < gkids.Count; gi++)
                        {
                            var gv = _settlements.GetVillager(gkids[gi]);
                            if (gv == null || !gv.Alive) continue;
                            string gPrefix = (last ? "        " : "  |     ") + (gi == gkids.Count - 1 ? "+-- " : "+-- ");
                            GUILayout.Label(Loc.Tr(gPrefix + gv.FullName + " (" + Mathf.FloorToInt(gv.AgeYears) + " р., онук/онука)"), UiStyles.Small);
                        }
                    }
                }
            }
            else
            {
                GUILayout.Label(Loc.Tr("Правителя ще не обрано."), UiStyles.Small);
            }

            GUILayout.Space(8f);
            GUILayout.Label(Loc.Tr("Історія правителів (" + m.History.Count + ")"), UiStyles.Header);
            if (m.History.Count == 0)
            {
                GUILayout.Label(Loc.Tr("Це перший правитель в історії «" + current.Name + "»."), UiStyles.Small);
            }
            else
            {
                for (int i = m.History.Count - 1; i >= 0; i--)
                {
                    var e = m.History[i];
                    string line = "• " + e.Name + " (" + e.Dynasty + ") — " + MonarchyNames42.Government(e.Government) +
                                  ", " + MonarchyNames42.Style(e.RuleStyle) +
                                  " · дні " + e.StartDay + "–" + e.EndDay +
                                  (e.HadStatue ? " · [Статуя]" : "") +
                                  " · " + e.EndReason;
                    GUILayout.Label(Loc.Tr(line), UiStyles.Small);
                }
            }
            GUILayout.EndScrollView();

            GUILayout.EndArea();
        }

        static void DrawMetricBar(string label, float value0100, Color color)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, UiStyles.Small, GUILayout.Width(240f));
            Rect r = GUILayoutUtility.GetRect(220f, 16f, GUILayout.ExpandWidth(true), GUILayout.Height(16f));
            UiStyles.Bar(new Rect(r.x, r.y + 3f, r.width, 12f), Mathf.Clamp01(value0100 / 100f), color);
            GUILayout.Label(Mathf.RoundToInt(value0100) + "%", UiStyles.Small, GUILayout.Width(42f));
            GUILayout.EndHorizontal();
        }
    }
}
