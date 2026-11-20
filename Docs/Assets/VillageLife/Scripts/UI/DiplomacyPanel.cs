using UnityEngine;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 8 (L): the settlement in view: its chief, council policy, era, development path, military strength,
    /// morale and war weariness, the life of its people (pranks, brawls, affairs, betrayals, divorces, new clans),
    /// its neighbours with relations, alliances, wars, truces and tribute, and the god's diplomacy: make peace,
    /// bless an alliance, sow enmity or command a war. Also lists every war on the planet.
    /// </summary>
    public sealed class DiplomacyPanel : MonoBehaviour, IUiPanel
    {
        public const float PeaceCost = 40f, AllianceCost = 35f, InciteCost = 20f, WarCost = 30f;

        public static DiplomacyPanel Instance { get; private set; }
        SettlementManager _settlements;
        GodPowers _god;
        PlanetCamera _camera;
        Rect _rect;
        Vector2 _scroll;
        System.Action _pending;   // god actions run in Update, never in the middle of an IMGUI pass
        public bool Visible;

        public void Init(SettlementManager settlements, GodPowers god, PlanetCamera camera)
        {
            Instance = this;
            _settlements = settlements;
            _god = god;
            _camera = camera;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => Visible && _rect.Contains(p);
        public void Toggle() => Visible = !Visible;

        void Update()
        {
            if (InputService.Pressed(GameAction.Diplomacy)) Visible = !Visible;
            if (_pending != null)
            {
                var p = _pending;
                _pending = null;
                p();
            }
        }

        enum GodAct { Peace, Alliance, Incite, War }

        void Queue(GodAct act, float cost, SettlementData a, SettlementData b) => _pending = () => Execute(act, cost, a, b);

        void Execute(GodAct act, float cost, SettlementData a, SettlementData b)
        {
            if (!_god.TrySpend(cost)) { Notifications.Post("Бракує віри: потрібно " + cost.ToString("0")); return; }
            string msg;
            bool ok;
            switch (act)
            {
                case GodAct.Peace: ok = _settlements.GodPeace(a, b, out msg); break;
                case GodAct.Alliance: ok = _settlements.GodAlliance(a, b, out msg); break;
                case GodAct.Incite: ok = _settlements.GodIncite(a, b, out msg); break;
                default: ok = _settlements.GodDeclareWar(a, b, out msg); break;
            }
            if (!ok) _god.AddFaith(cost); // nothing happened: the faith is returned
            if (!string.IsNullOrEmpty(msg)) Notifications.Post(msg);
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (!Visible || _settlements == null) return;
            UiStyles.Ensure();
            UiScale.Apply();
            var s = _settlements.NearestSettlement(_camera.FocusDirection, 150f);
            _rect = new Rect(UiScale.VirtualWidth * 0.5f - 380f, 60f, 760f, 680f);
            GUILayout.BeginArea(_rect, UiStyles.Panel);
            GUILayout.Label("Дипломатія й війни" + (s != null ? " · «" + s.Name + "»" : ""), UiStyles.Title);
            _scroll = GUILayout.BeginScrollView(_scroll);
            if (s == null || s.Population == 0)
                GUILayout.Label("Наблизьте камеру до живого поселення, щоб побачити його раду, сусідів і війни.", UiStyles.Label);
            else
            {
                DrawSettlement(s);
                DrawSociety(s);
                DrawGodRule(s);   // Stage 21
                DrawNeighbours(s);
            }
            DrawWorldWars();
            GUILayout.EndScrollView();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Закрити (" + InputService.KeyName(GameAction.Diplomacy) + ")", UiStyles.Button)) Visible = false;
            GUILayout.EndArea();
        }

        void DrawSettlement(SettlementData s)
        {
            GUILayout.Label("Рада поселення", UiStyles.Header);
            var chief = _settlements.LeaderOf(s);
            GUILayout.Label("Вождь: " + (chief != null ? chief.FullName + " (" + Mathf.FloorToInt(chief.AgeYears) + " р.)" +
                            Traits(chief) : "ще не обрано"), UiStyles.Label);
            GUILayout.Label("Курс ради: " + CivInfo.Policy((CivPolicy)s.Policy) + "   ·   Епоха: " + CivInfo.Era((CivEra)s.Era), UiStyles.Label);
            GUILayout.Label("Шлях розвитку: " + CivInfo.Path((CivPath)s.Path) +
                            (s.Path != 0 ? ". " + CivInfo.PathEffect((CivPath)s.Path) : " (обирається з доби ремесел)"), UiStyles.Small);
            GUILayout.Label("Військова сила: " + _settlements.MilitaryStrength(s).ToString("0.0") + "   ·   Перемог: " + s.BattlesWon +
                            ", поразок: " + s.BattlesLost + ", воєн: " + s.WarsFought + ", союзів: " + s.AlliancesMade, UiStyles.Small);
            UiStyles.BarRow("Бойовий дух", s.Morale / 100f, new Color(0.45f, 0.8f, 0.45f));
            UiStyles.BarRow("Втома від війни", s.WarWeariness / 100f, new Color(0.9f, 0.45f, 0.3f));
            if (s.TributeTo >= 0)
            {
                var lord = _settlements.GetSettlement(s.TributeTo);
                if (lord != null) GUILayout.Label("Платить данину «" + lord.Name + "» до дня " + s.TributeUntilDay, UiStyles.Warning);
            }
            string vassals = "";
            foreach (var o in _settlements.Settlements)
                if (o.TributeTo == s.Id && o.Population > 0) vassals += (vassals.Length > 0 ? ", " : "") + "«" + o.Name + "»";
            if (vassals.Length > 0) GUILayout.Label("Отримує данину від: " + vassals, UiStyles.Small);
            GUILayout.Space(6f);
        }

        static string Traits(VillagerData v)
        {
            var t = v.Traits != null ? v.Traits.Describe() : null;
            return t != null && t.Count > 0 ? ", " + string.Join(", ", t).ToLowerInvariant() : "";
        }

        void DrawSociety(SettlementData s)
        {
            GUILayout.Label("Життя людей", UiStyles.Header);
            GUILayout.Label("Пакостей: " + s.Pranks + " · бійок: " + s.Brawls + " · таємних романів: " + s.Affairs + " · зрад: " + s.Betrayals +
                            " · розлучень: " + s.Divorces + " · нових родів: " + s.NewClans + " · усиновлень: " + s.Adoptions, UiStyles.Small);
            var rt = _settlements.GetRuntime(s.Id);
            if (rt == null) return;
            string romances = "", rascals = "", defectors = "";
            foreach (var v in rt.Residents)
            {
                if (!v.Alive) continue;
                if (v.LoverId >= 0 && v.Id < v.LoverId)
                {
                    var l = rt.GetVillager(v.LoverId);
                    if (l != null) romances += (romances.Length > 0 ? "; " : "") + v.FirstName + " і " + l.FirstName + (v.IsMarried || l.IsMarried ? " (зрада)" : "");
                }
                if (v.Misdeeds >= 2) rascals += (rascals.Length > 0 ? ", " : "") + v.FirstName + " (" + v.Misdeeds + ")";
                if (v.Defector) defectors += (defectors.Length > 0 ? ", " : "") + v.FirstName;
            }
            GUILayout.Label("Таємні романи (бачить лише бог): " + (romances.Length > 0 ? romances : "немає"), UiStyles.Small);
            if (rascals.Length > 0) GUILayout.Label("Бешкетники й винуватці (провини): " + rascals, UiStyles.Small);
            if (defectors.Length > 0) GUILayout.Label("Перебіжчики з інших поселень: " + defectors, UiStyles.Small);
            GUILayout.Label("Порада: вселіться в людину (G) і натисніть X біля людини з іншого поселення: напад може спричинити війну.", UiStyles.Small);
            GUILayout.Space(6f);
        }

        void DrawNeighbours(SettlementData s)
        {
            GUILayout.Label("Сусіди", UiStyles.Header);
            if (s.Contacts == null || s.Contacts.Count == 0)
            {
                GUILayout.Label("Поселення ще не знає сусідів. Дослідники, каравани та картографія допоможуть їх знайти.", UiStyles.Small);
                return;
            }
            GUILayout.Label("Віра: " + _god.Faith.ToString("0") + ". Примирити " + PeaceCost + " · союз " + AllianceCost + " · ворожнеча " + InciteCost + " · війна " + WarCost, UiStyles.Small);
            for (int k = 0; k < s.Contacts.Count; k++)
            {
                var o = _settlements.GetSettlement(s.Contacts[k]);
                if (o == null) continue;
                float rel = _settlements.Relation(s, o);
                string status;
                var war = SettlementManager.WarWith(s, o.Id);
                if (o.Population == 0) status = o.AbsorbedBy >= 0 ? "підкорене" : "вимерле";
                else if (war != null) status = "ВІЙНА з дня " + war.StartDay + ", битв " + war.Battles + ", загинуло " + war.Fallen + "/" + war.EnemyFallen;
                else if (_settlements.IsAllied(s, o)) status = "союзники";
                else if (_settlements.HasTruce(s, o)) status = "перемир'я";
                else status = SettlementManager.RelationLabel(rel);
                if (o.TributeTo == s.Id) status += ", платить нам данину";
                float grievance = _settlements.GrievanceAgainst(s, o.Id);

                GUILayout.BeginVertical(UiStyles.Panel);
                GUILayout.Label("«" + o.Name + "» · " + o.Population + " мешк. · стосунки " + rel.ToString("0") + " · " + status, UiStyles.Label);
                GUILayout.Label("Їхня сила " + _settlements.MilitaryStrength(o).ToString("0.0") + " · курс: " + CivInfo.Policy((CivPolicy)o.Policy) +
                                " · " + CivInfo.Era((CivEra)o.Era) + (grievance > 1f ? " · образа " + grievance.ToString("0") : ""), UiStyles.Small);
                if (o.Population > 0)
                {
                    GUILayout.BeginHorizontal();
                    if (war != null)
                    {
                        if (Button("Примирити", PeaceCost, "reconcile")) Queue(GodAct.Peace, PeaceCost, s, o);
                    }
                    else
                    {
                        if (!_settlements.IsAllied(s, o) && Button("Благословити союз", AllianceCost, "matchmake")) Queue(GodAct.Alliance, AllianceCost, s, o);
                        if (Button("Посіяти ворожнечу", InciteCost, "curse")) Queue(GodAct.Incite, InciteCost, s, o);
                        if (Button("Наказати війну", WarCost, "fight")) Queue(GodAct.War, WarCost, s, o);
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }
            GUILayout.Space(6f);
        }

        /// <summary>Draws a power button (greyed out without enough faith); true when clicked.</summary>
        bool Button(string label, float cost, string icon = null)
        {
            GUI.enabled = _god.Faith >= cost;
            bool clicked = icon != null ? UiStyles.IconButton(icon, label + " (" + cost.ToString("0") + ")", UiStyles.Button, 26f)
                                        : GUILayout.Button(label + " (" + cost.ToString("0") + ")", UiStyles.Button, GUILayout.Height(26f));
            GUI.enabled = true;
            return clicked;
        }

        /// <summary>
        /// Stage 21: the god's will over the whole village: its law (mild / usual / harsh: who is exiled or put to
        /// death), what the community works on first, whether it takes in exiles, peace with everyone, a feast,
        /// and who leads it. Every choice goes to the journal of interventions.
        /// </summary>
        void DrawGodRule(SettlementData s)
        {
            var rt = _settlements.GetRuntime(s.Id);
            if (rt == null || rt.Population == 0) return;
            GUILayout.Label("Воля бога над поселенням", UiStyles.Header);
            string[] laws = { "М'який закон", "Звичайний", "Суворий закон" };
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
                if (GUILayout.Button(laws[i], s.GodLaw == i ? UiStyles.ButtonActive : UiStyles.Button, GUILayout.Height(24f)) && s.GodLaw != i)
                {
                    s.GodLaw = i;
                    _settlements.LogSettlementDeed(s, "закон: " + laws[i].ToLowerInvariant(), i == 0 ? "нікого не страчують, виганяють лише закоренілих" : i == 2 ? "за провини швидко виганяють і страчують" : "громада судить за звичаєм");
                }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            string[] focus = { "Усе рівно", "Їжа понад усе", "Деревина", "Будівництво" };
            int cur = s.FoodPriority == Jobs.TaskPriority.High ? 1 : s.WoodPriority == Jobs.TaskPriority.High ? 2 : s.BuildPriority == Jobs.TaskPriority.High ? 3 : 0;
            for (int i = 0; i < 4; i++)
                if (GUILayout.Button(focus[i], cur == i ? UiStyles.ButtonActive : UiStyles.Button, GUILayout.Height(24f)) && cur != i)
                {
                    s.FoodPriority = i == 1 ? Jobs.TaskPriority.High : Jobs.TaskPriority.Normal;
                    s.WoodPriority = i == 2 ? Jobs.TaskPriority.High : Jobs.TaskPriority.Normal;
                    s.BuildPriority = i == 3 ? Jobs.TaskPriority.High : Jobs.TaskPriority.Normal;
                    _settlements.LogSettlementDeed(s, "громада працює: " + focus[i].ToLowerInvariant(), null);
                }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (UiStyles.IconButton("exile", s.GodNoExiles ? "Вигнанців не приймають" : "Вигнанців приймають", UiStyles.Button, 26f))
            {
                s.GodNoExiles = !s.GodNoExiles;
                _settlements.LogSettlementDeed(s, s.GodNoExiles ? "не приймати вигнанців" : "приймати вигнанців", null);
            }
            int wars = 0;
            if (s.Contacts != null) foreach (int id in s.Contacts) { var o = _settlements.GetSettlement(id); if (o != null && SettlementManager.WarWith(s, o.Id) != null) wars++; }
            GUI.enabled = wars > 0 && _god.Faith >= PeaceCost * wars;
            if (UiStyles.IconButton("reconcile", "Мир з усіма (" + (PeaceCost * wars).ToString("0") + ")", UiStyles.Button, 26f) && _god.TrySpend(PeaceCost * wars))
            {
                foreach (int id in s.Contacts.ToArray())
                {
                    var o = _settlements.GetSettlement(id);
                    if (o != null && SettlementManager.WarWith(s, o.Id) != null) _settlements.GodPeace(s, o, out _);
                }
                _settlements.LogSettlementDeed(s, "мир з усіма сусідами", "війн закінчено: " + wars);
            }
            GUI.enabled = true;
            if (UiStyles.IconButton("festival", "Свято (" + GodPowerInfo.Cost(GodPower.Festival).ToString("0") + ")", UiStyles.Button, 26f))
            {
                _god.Apply(GodPower.Festival, s.Center, null, out string m);
                if (m != null) Notifications.Post(m);
            }
            GUILayout.EndHorizontal();
            // a new leader: the three most respected grown-ups
            var cands = new System.Collections.Generic.List<VillagerData>();
            foreach (var v in rt.Residents)
                if (v.Alive && v.Id != s.LeaderId && v.AgeYears >= 18f) cands.Add(v);
            cands.Sort((a, b) => (b.Victories * 2 - b.Misdeeds * 3 + SocialUtil.CountFriends(b)).CompareTo(a.Victories * 2 - a.Misdeeds * 3 + SocialUtil.CountFriends(a)));
            if (cands.Count > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Новий вождь:", UiStyles.Small, GUILayout.Width(90f));
                for (int i = 0; i < cands.Count && i < 3; i++)
                    if (UiStyles.IconButton("leader", cands[i].FirstName, UiStyles.Button, 24f)) _settlements.GodMakeLeader(cands[i], out _);
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(6f);
        }

        void DrawWorldWars()
        {
            GUILayout.Label("Війни світу", UiStyles.Header);
            int n = 0;
            foreach (var s in _settlements.Settlements)
            {
                if (s.Erased) continue;   // Stage 14
                if (s.Wars == null) continue;
                foreach (var w in s.Wars)
                {
                    if (w.EnemyId < s.Id) continue; // each pair once
                    var e = _settlements.GetSettlement(w.EnemyId);
                    if (e == null) continue;
                    n++;
                    string helper = w.HelpingId >= 0 ? " (за союзника)" : "";
                    GUILayout.Label("«" + s.Name + "» проти «" + e.Name + "»" + helper + ": з дня " + w.StartDay + ", битв " + w.Battles +
                                    ", рахунок " + w.Score.ToString("+0;-0;0") + ", загинуло " + w.Fallen + " / " + w.EnemyFallen + ". Причина: " + w.Cause, UiStyles.Small);
                }
            }
            if (n == 0) GUILayout.Label("На планеті мир.", UiStyles.Small);
            var bands = _settlements.Warbands;
            if (bands.Count > 0)
            {
                GUILayout.Label("Походи", UiStyles.Header);
                foreach (var wb in bands)
                {
                    var from = _settlements.GetSettlement(wb.FromId);
                    var to = _settlements.GetSettlement(wb.ToId);
                    if (from == null || to == null) continue;
                    float left = wb.Phase == 1 ? wb.BattleMinutes : Mathf.Max(0f, wb.Distance - wb.Travelled) / SettlementManager.WarbandSpeed;
                    GUILayout.Label("«" + from.Name + "» → «" + to.Name + "»: " + wb.Members.Count + " воїнів, " + wb.PhaseName +
                                    (wb.LedByGod ? " (веде бог)" : "") + ", ще ~" + Mathf.CeilToInt(left / 60f) + " год.", UiStyles.Small);
                }
            }
        }
    }
}
