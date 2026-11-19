using UnityEngine;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>Side panel for the selected villager: identity, family, needs, current action, profession,
    /// skills, personality and commands.</summary>
    public sealed class VillagerPanel : MonoBehaviour, IUiPanel
    {
        InteractionController _interaction;
        SettlementManager _settlements;
        PlanetCamera _camera;
        SimulationClock _clock;
        Rect _rect;
        bool _visible;
        Vector2 _scroll;
        string _nameBuffer = "";
        int _nameFor = -1;
        GUIStyle _compact;
        string _tip;   // Stage 17: hover text of a locked button, drawn after the panel

        static readonly string[] StageNames = { "Дитинство", "Підлітковий вік", "Дорослість", "Старість" };
        static readonly Color[] NeedColors =
        {
            new Color(0.95f, 0.65f, 0.3f), new Color(0.35f, 0.65f, 1f), new Color(0.6f, 0.55f, 0.95f),
            new Color(0.9f, 0.9f, 0.4f), new Color(1f, 0.55f, 0.75f), new Color(0.45f, 0.85f, 0.6f)
        };

        public void Init(InteractionController interaction, SettlementManager settlements, PlanetCamera camera)
        {
            _interaction = interaction;
            _settlements = settlements;
            _camera = camera;
            _clock = GameRoot.Instance != null ? GameRoot.Instance.Clock : null;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        public bool ContainsPointer(Vector2 p) => _visible && _rect.Contains(p);

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            _visible = _interaction != null && _interaction.Selected != null && _interaction.Mode == InteractionMode.Normal && _interaction.Selected.Data != null && !UiPanels.IsHidden("villager");
            if (!_visible) return;
            UiStyles.Ensure();
            UiScale.Apply();
            _tip = null;
            var v = _interaction.Selected.Data;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            var home = _settlements.GetSettlement(v.SettlementId);

            _rect = new Rect(UiScale.VirtualWidth - 380f, 56f, 370f, Mathf.Min(UiScale.VirtualHeight - 170f, 820f));
            GUILayout.BeginArea(_rect, UiStyles.Panel);
            GUILayout.BeginHorizontal();
            Rect portrait = GUILayoutUtility.GetRect(72f, 72f, GUILayout.Width(72f), GUILayout.Height(72f));
            // Stage 21: a photograph of the person's own 3D face (the painted portrait until it is ready)
            var photo = PortraitStudio.Get(v);
            if (photo != null) GUI.DrawTexture(portrait, photo, ScaleMode.ScaleAndCrop, false);
            else GUI.DrawTexture(portrait, Icons.Portrait(v.Appearance, v.Gender == Gender.Female, (int)stage, v.Sick), ScaleMode.ScaleToFit, true);
            GUILayout.Space(8f);
            GUILayout.BeginVertical();
            GUILayout.Label(v.FullName, UiStyles.Title);
            GUILayout.Label(GenderLabel(v.Gender, stage) + " · " + AgeLabel(v.AgeYears) + " · " + StageNames[(int)stage], UiStyles.Small);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Label("Поселення: " + (home != null ? home.Name : "-") + " · покоління " + v.Generation + (v.CreatedByGod ? " · створений богом" : ""), UiStyles.Small);
            DrawRename(v);

            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label("Зараз: " + ActionInfo.GetName(v.Action) + (v.CarryAmount > 0f ? " (несе " + Economy.ResourceInfo.GetName(v.CarryType).ToLower() + ")" : ""), UiStyles.Label);
            if (v.Task.Active) GUILayout.Label("Завдання від бога · пріоритет " + PriorityInfo.GetName(v.Task.Priority), UiStyles.Small);
            if (v.Sick) GUILayout.Label("Хворіє вже " + Mathf.RoundToInt(v.SickHours) + " год.", UiStyles.Warning);
            if (_clock != null && _clock.State.TotalMinutes < v.InspiredUntil) GUILayout.Label("Натхнення бога: працює швидше", UiStyles.Small);
            UiStyles.BarRowIcon("health", "Здоров'я", v.Health / 100f, new Color(0.4f, 0.85f, 0.4f));
            UiStyles.BarRowIcon("happiness", "Щастя", v.Happiness / 100f, new Color(1f, 0.8f, 0.35f));
            for (int i = 0; i < NeedInfo.Count; i++)
                UiStyles.BarRowIcon(PowerLocks.IconOf((NeedType)i), NeedInfo.GetName((NeedType)i), v.Needs[i] / 100f, NeedColors[i]);

            GUILayout.Space(6f);
            GUILayout.Label("Родина", UiStyles.Header);
            var spouse = _settlements.GetVillager(v.SpouseId);
            GUILayout.Label((v.Gender == Gender.Male ? "Дружина: " : "Чоловік: ") + (spouse != null ? spouse.FirstName : "немає"), UiStyles.Small);
            var mother = _settlements.GetVillager(v.MotherId);
            var father = _settlements.GetVillager(v.FatherId);
            if (v.MotherId >= 0 || v.FatherId >= 0)
                GUILayout.Label("Батьки: " + (mother != null ? mother.FirstName : "(померла)") + " і " + (father != null ? father.FirstName : "(помер)"), UiStyles.Small);
            if (v.ChildrenIds.Count > 0)
            {
                string kids = "";
                foreach (int id in v.ChildrenIds)
                {
                    var c = _settlements.GetVillager(id);
                    if (c != null) kids += (kids.Length > 0 ? ", " : "") + c.FirstName + " (" + Mathf.FloorToInt(c.AgeYears) + ")";
                }
                GUILayout.Label("Діти: " + (kids.Length > 0 ? kids : "-"), UiStyles.Small);
            }
            if (v.Pregnant) GUILayout.Label("Чекає на дитину: " + Mathf.RoundToInt(v.PregnancyYears / sp.PregnancyYears * 100f) + "%", UiStyles.Header);
            GUILayout.Label("Домівка: " + _settlements.HomeLabel(v), UiStyles.Small);   // Stage 23
            if (sp.IsInfant(v.AgeYears))
            {
                var carrier = _settlements.GetVillager(v.CarrierId);
                GUILayout.Label("Немовля: " + (carrier != null ? "на плечі в " + carrier.FirstName : "лежить у пелюстках") + " · піде сам" + (v.Gender == Gender.Female ? "а" : "") + " за " + Mathf.Max(1, Mathf.CeilToInt((sp.InfantAge - v.AgeYears) * sp.GameDaysPerYear * 24f)) + " год.", UiStyles.Small);
            }
            if (v.YearsGiven > 0.5f) GUILayout.Label("Бог повернув років життя: " + Mathf.RoundToInt(v.YearsGiven), UiStyles.Small);
            // Stage 8: secrets only the god sees, reputation, rank
            var lover = _settlements.GetVillager(v.LoverId);
            if (lover != null) GUILayout.Label("Таємний роман: " + lover.FirstName + (v.IsMarried || lover.IsMarried ? " (зрада!)" : ""), UiStyles.Warning);
            var ex = _settlements.GetVillager(v.ExSpouseId);
            if (ex != null) GUILayout.Label("Колишн" + (ex.Gender == Gender.Female ? "я дружина: " : "ій чоловік: ") + ex.FirstName, UiStyles.Small);
            if (home != null && home.LeaderId == v.Id) GUILayout.Label(v.Gender == Gender.Female ? "Вождиня поселення" : "Вождь поселення", UiStyles.Header);
            if (v.ClanFounder) GUILayout.Label("Засновник роду " + v.FamilyName, UiStyles.Small);
            if (v.Defector) GUILayout.Label("Перебіжчик: зрадив(ла) своє колишнє поселення", UiStyles.Small);
            if (v.Misdeeds > 0 || v.Victories > 0)
                GUILayout.Label("Провини: " + v.Misdeeds + " · перемоги в бійках і битвах: " + v.Victories + " · вірність " +
                                Mathf.RoundToInt(SettlementManager.Loyalty(v) * 100f) + "%", UiStyles.Small);
            int enemies = 0;
            foreach (var r in v.Relationships) if (r.Value <= -40f) enemies++;
            if (enemies > 0) GUILayout.Label("Ворогів: " + enemies, UiStyles.Small);

            GUILayout.Space(6f);
            GUILayout.Label("Професія", UiStyles.Header);
            if (stage == LifeStage.Child) GUILayout.Label("Діти граються й ростуть. Працювати почнуть з 10 років.", UiStyles.Small);
            else
            {
                // Stage 17: profession buttons with icons; ones the village cannot use yet are locked (reason on hover)
                var order = ProfessionCatalog.Order;
                for (int i = 0; i < order.Length; i += 2)
                {
                    GUILayout.BeginHorizontal();
                    for (int k = i; k < i + 2 && k < order.Length; k++)
                    {
                        var prof = order[k];
                        string locked = PowerLocks.Reason(prof, home);
                        bool current = prof == v.Profession;
                        GUI.enabled = locked == null || current;
                        bool click = GUILayout.Button(new GUIContent("      " + ProfessionCatalog.GetName(prof)), current ? UiStyles.ButtonActive : UiStyles.Button, GUILayout.Height(26f));
                        GUI.enabled = true;
                        Rect br = GUILayoutUtility.GetLastRect();
                        Icons.Draw(new Rect(br.x + 4f, br.y + 3f, 20f, 20f), PowerLocks.IconOf(prof), locked != null);
                        if (locked != null) { Icons.DrawLock(br); if (br.Contains(Event.current.mousePosition)) _tip = locked; }
                        if (click && !current && locked == null) _settlements.SetProfession(v, prof);
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.Label("Без професії мешканець сам обирає роботу, якої бракує поселенню.", UiStyles.Small);
            }

            GUILayout.Space(6f);
            GUILayout.Label("Навички", UiStyles.Header);
            for (int i = 0; i < SkillInfo.Count; i++)
            {
                var s = (SkillType)i;
                int lvl = v.SkillLevel(s);
                UiStyles.BarRowIcon(PowerLocks.IconOf(s), SkillInfo.GetName(s) + ": " + SkillInfo.LevelName(lvl), (lvl + SkillInfo.Progress(v.SkillXp[i])) / 5f, new Color(0.5f, 0.8f, 1f));
            }

            GUILayout.Space(6f);
            GUILayout.Label("Характер", UiStyles.Header);
            for (int i = 0; i < PersonalityTraits.Count; i++)
                UiStyles.BarRow(PersonalityTraits.Names[i], v.Traits[i], new Color(0.95f, 0.7f, 0.3f));
            var tags = v.Traits.Describe();
            if (tags.Count > 0) GUILayout.Label("Виразні риси: " + string.Join(", ", tags), UiStyles.Small);
            GUILayout.Label("Друзів: " + SocialUtil.CountFriends(v), UiStyles.Small);
            DrawFate(v, home);
            GUILayout.EndScrollView();

            DrawCommands(v, stage);
            GUILayout.BeginHorizontal();
            foreach (VillagerPower vp in new[] { VillagerPower.Heal, VillagerPower.Inspire, VillagerPower.Matchmake, VillagerPower.Grow })
            {
                if (vp == VillagerPower.Grow && stage >= LifeStage.Adult) continue;
                if (vp == VillagerPower.Matchmake && (stage < LifeStage.Adult || v.IsMarried)) continue;
                bool can = _interaction.God.Faith >= GodPowers.VillagerCost(vp);
                GUI.enabled = can;
                if (GUILayout.Button("      " + GodPowers.VillagerPowerName(vp) + "\n      " + GodPowers.VillagerCost(vp).ToString("0") + " віри", UiStyles.PowerButton, GUILayout.Height(40f)))
                {
                    _interaction.God.ApplyToVillager(vp, v, out string msg);
                    if (msg != null) Notifications.Post(msg);
                }
                GUI.enabled = true;
                Rect pr = GUILayoutUtility.GetLastRect();
                Icons.Draw(new Rect(pr.x + 4f, pr.y + (pr.height - 22f) * 0.5f, 22f, 22f), PowerLocks.IconOf(vp), !can);
                if (!can && pr.Contains(Event.current.mousePosition)) _tip = "Бракує віри: потрібно " + GodPowers.VillagerCost(vp).ToString("0") + ", зараз " + _interaction.God.Faith.ToString("0") + ".";
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (IconButton("focus", "Фокус (F)", UiStyles.Button, 26f)) _interaction.FocusOnSelected();
            if (IconButton("stop", "Зупинити", UiStyles.Button, 26f)) _settlements.Stop(v);
            if (IconButton("close", "Закрити", UiStyles.Button, 26f)) _interaction.Select(null);
            GUILayout.EndHorizontal();
            GUILayout.Label("Перетягніть людину на дерево, кущ, причал чи будову, щоб дати завдання. ПКМ по людині: накази, ПКМ по землі: відправити.", UiStyles.Small);
            GUILayout.EndArea();
            if (_tip != null) UiTooltip.Draw(_tip);   // Stage 17: why a button is locked
        }

        /// <summary>First name editing: text field + "Перейменувати".</summary>
        void DrawRename(VillagerData v)
        {
            if (_nameFor != v.Id) { _nameFor = v.Id; _nameBuffer = v.FirstName; }
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("VillagerRename");
            _nameBuffer = GUILayout.TextField(_nameBuffer ?? "", 20, GUILayout.Height(24f), GUILayout.ExpandWidth(true));
            GUI.enabled = !string.IsNullOrWhiteSpace(_nameBuffer) && _nameBuffer.Trim() != v.FirstName;
            if (GUILayout.Button("Перейменувати", UiStyles.Button, GUILayout.Width(130f), GUILayout.Height(24f)))
            {
                if (_settlements.RenameVillager(v, _nameBuffer, out string msg)) _nameBuffer = v.FirstName;
                if (msg != null) Notifications.Post(msg);
                GUIUtility.keyboardControl = 0;
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        /// <summary>Compact rows of direct orders (same as the right-click menu).</summary>
        void DrawCommands(VillagerData v, LifeStage stage)
        {
            if (_compact == null || _compact.normal.background != UiStyles.PowerButton.normal.background)
                _compact = new GUIStyle(UiStyles.PowerButton) { fontSize = 12, wordWrap = false };
            GUILayout.Label("Накази" + (_settlements.IsObeying(v) ? " · виконує наказ" : ""), UiStyles.Header);
            GUILayout.BeginHorizontal();
            CommandButton(v, "Додому", ActionType.Sleep);
            CommandButton(v, "Їсти", ActionType.Eat);
            CommandButton(v, "Відпочити", ActionType.Rest);
            CommandButton(v, "Святкувати", ActionType.Celebrate);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (stage == LifeStage.Child) CommandButton(v, "Гратися", ActionType.Play);
            else
            {
                CommandButton(v, "Досліджувати", ActionType.Explore);
                CommandButton(v, "Навчатися", ActionType.Study);
                CommandButton(v, "Працювати", ActionType.Work);
            }
            if (IconButton("socialize", "Поговорити", _compact, 26f))
            {
                var friend = _settlements.FindFriendFor(v);
                string msg;
                if (friend == null) msg = v.FirstName + ": поруч немає з ким поговорити";
                else _settlements.Command(v, ActionType.Socialize, out msg, friend.Id);
                if (msg != null) Notifications.Post(msg);
            }
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// Stage 18: «Доля» — the god's hand in this life: the community's verdict (and the god's answer to it),
        /// exile, sentence, pardon, leadership, moving, teaching, illness, good or bad name, reconciliation;
        /// then the story of the life. Every deed goes to the journal of interventions.
        /// </summary>
        void DrawFate(VillagerData v, SettlementData home)
        {
            if (_compact == null || _compact.normal.background != UiStyles.PowerButton.normal.background)
                _compact = new GUIStyle(UiStyles.PowerButton) { fontSize = 12, wordWrap = false };
            GUILayout.Space(6f);
            GUILayout.Label("Доля (воля бога)", UiStyles.Header);
            double now = _clock != null ? _clock.State.TotalMinutes : 0;
            if (v.Verdict != 0)
            {
                float hours = Mathf.Max(0f, (float)((v.VerdictAt - now) / 60.0));
                GUILayout.Label("Вирок громади: " + (v.Verdict == 2 ? "страта" : "вигнання") + " · виконають за " + hours.ToString("0") + " год.", UiStyles.Warning);
            }
            else if (now < v.PardonedUntil) GUILayout.Label("Під божим захистом: громада не судитиме", UiStyles.Small);
            else if (v.Misdeeds >= SettlementManager.ExileMisdeeds - 2) GUILayout.Label("Громада невдоволена: провин " + v.Misdeeds + " (вигнання з " + SettlementManager.ExileMisdeeds + ")", UiStyles.Small);
            string msg = null;
            GUILayout.BeginHorizontal();
            if (IconButton("pardon", v.Verdict != 0 ? "Помилувати" : "Захистити", _compact, 26f)) _settlements.GodPardon(v, out msg);
            if (IconButton("exile", "Вигнати", _compact, 26f)) _settlements.GodSentence(v, 1, out msg);
            if (IconButton("execute", "Стратити", _compact, 26f)) _settlements.GodSentence(v, 2, out msg);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            bool leader = home != null && home.LeaderId == v.Id;
            GUI.enabled = !leader;
            if (IconButton("leader", "Зробити вождем", _compact, 26f)) _settlements.GodMakeLeader(v, out msg);
            GUI.enabled = true;
            if (IconButton("migrate", "До сусідів", _compact, 26f)) _settlements.GodMoveToNeighbour(v, out msg);
            if (IconButton("teach", "Навчити", _compact, 26f)) _settlements.GodTeach(v, out msg);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (IconButton("goodname", "Добре ім'я", _compact, 26f)) _settlements.GodReputation(v, true, out msg);
            if (IconButton("badname", "Зганьбити", _compact, 26f)) _settlements.GodReputation(v, false, out msg);
            if (IconButton("reconcile", "Помирити", _compact, 26f)) { if (!_settlements.GodReconcile(v, out msg) && msg != null) Notifications.Post(msg); }
            if (IconButton("sicken", "Хвороба", _compact, 26f)) _settlements.GodSicken(v, out msg);
            GUILayout.EndHorizontal();
            // Stage 23: where to live, youth, blessing and punishment
            GUILayout.BeginHorizontal();
            if (IconButton("migrate", "Переселити куди…", _compact, 26f)) _interaction.BeginRelocate(v, false);
            if (IconButton("home", "Заснувати поселення…", _compact, 26f)) _interaction.BeginRelocate(v, true);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (IconButton("heal", "Омолодити (−" + Mathf.RoundToInt(SettlementManager.RejuvenateYears) + " р.)", _compact, 26f)) { if (!_settlements.GodRejuvenate(v, out msg) && msg != null) { Notifications.Post(msg); msg = null; } }
            if (IconButton("goodname", "Благословити", _compact, 26f)) _settlements.GodBless(v, out msg);
            if (IconButton("curse", "Покарати", _compact, 26f)) _settlements.GodPunish(v, out msg);
            GUILayout.EndHorizontal();
            GUILayout.Label("Добрих справ: " + v.GoodDeeds + " · провин: " + v.Misdeeds + (string.IsNullOrEmpty(v.LastGoodDeed) ? "" : "\nОстання добра справа: " + v.LastGoodDeed) +
                            (string.IsNullOrEmpty(v.LastMisdeed) ? "" : "\nОстання провина: " + v.LastMisdeed), UiStyles.Small);
            GUILayout.BeginHorizontal();
            if (IconButton("history", "Журнал втручань", UiStyles.Button, 24f)) GodJournalPanel.Open = !GodJournalPanel.Open;
            if (IconButton("goodname", "Добро і зло (" + InputService.KeyName(GameAction.Karma) + ")", UiStyles.Button, 24f)) KarmaPanel.Open = !KarmaPanel.Open;
            GUILayout.EndHorizontal();
            GUILayout.Label("Історія життя", UiStyles.Header);
            if (v.History == null || v.History.Count == 0) GUILayout.Label("Поки нічого визначного.", UiStyles.Small);
            else for (int i = v.History.Count - 1; i >= 0 && i >= v.History.Count - 12; i--) GUILayout.Label(v.History[i], UiStyles.Small);
        }

        /// <summary>Stage 17: a layout button with an icon on its left.</summary>
        static bool IconButton(string icon, string label, GUIStyle style, float height)
        {
            bool click = GUILayout.Button("     " + label, style, GUILayout.Height(height));
            Rect r = GUILayoutUtility.GetLastRect();
            float s = Mathf.Min(18f, r.height - 6f);
            Icons.Draw(new Rect(r.x + 4f, r.y + (r.height - s) * 0.5f, s, s), icon, !GUI.enabled);
            return click;
        }

        void CommandButton(VillagerData v, string label, ActionType a)
        {
            if (!IconButton(a == ActionType.Sleep ? "home" : PowerLocks.IconOf(a), label, _compact, 26f)) return;
            _settlements.Command(v, a, out string msg);
            if (msg != null) Notifications.Post(msg);
        }

        static void DrawPortrait(Rect r, Appearance a)
        {
            UiStyles.Swatch(r, a.Clothes);
            UiStyles.Swatch(new Rect(r.x + 14f, r.y + 8f, 28f, 30f), a.Skin);
            if (a.HairStyle != 3) UiStyles.Swatch(new Rect(r.x + 12f, r.y + 4f, 32f, 9f), a.Hair);
            if (a.HairStyle == 2) UiStyles.Swatch(new Rect(r.x + 12f, r.y + 10f, 5f, 26f), a.Hair);
            UiStyles.Swatch(new Rect(r.x + 20f, r.y + 20f, 4f, 4f), Color.black);
            UiStyles.Swatch(new Rect(r.x + 32f, r.y + 20f, 4f, 4f), Color.black);
        }

        static string GenderLabel(Gender g, LifeStage s)
        {
            if (s == LifeStage.Child) return g == Gender.Male ? "Хлопчик" : "Дівчинка";
            if (s == LifeStage.Teen) return g == Gender.Male ? "Юнак" : "Дівчина";
            return g == Gender.Male ? "Чоловік" : "Жінка";
        }

        static string AgeLabel(float age)
        {
            int n = Mathf.FloorToInt(age);
            int m10 = n % 10, m100 = n % 100;
            string word = m10 == 1 && m100 != 11 ? "рік" : (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) ? "роки" : "років";
            return n + " " + word;
        }
    }
}
