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
    /// Stage 42 + Stage 84 Royal Court Redesign: Dedicated Monarchy &amp; Kingdom window (hotkey K).
    /// Clean pill kingdom tabs, framed royal sovereign banner with crisp unclipped stat chips,
    /// Realm Stability bars + Heir card on the left, interactive Royal Family portrait gallery
    /// (click any face to inspect details &amp; locate) + Chronicle of Past Rulers on the right.
    /// </summary>
    public sealed class MonarchyPanel : MonoBehaviour, IUiPanel
    {
        public static MonarchyPanel Instance { get; private set; }
        public bool Visible;

        SettlementManager _settlements;
        PlanetCamera _camera;
        SimulationClock _clock;
        Rect _win;
        Vector2 _rightScroll84;
        int _tabPage84;
        int _selectedSettlementId = -1;
        int _selectedFamilyId84 = -1;

        readonly List<SettlementData> _living84 = new List<SettlementData>();
        GUIStyle _chipCap84, _chipVal84, _subTitle84, _cardText84, _cardDim84, _pctStyle84, _faceName84;

        struct FamilyMemberEntry84
        {
            public VillagerData Villager;
            public string Role;
            public bool IsHeir;
        }

        readonly List<FamilyMemberEntry84> _family84 = new List<FamilyMemberEntry84>();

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

        void EnsureStyles84()
        {
            if (_chipVal84 != null) return;
            var zeroPad = new RectOffset(0, 0, 0, 0);

            _chipCap84 = new GUIStyle(UiStyles.Small)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = zeroPad,
                margin = zeroPad
            };
            _chipCap84.normal.textColor = new Color(0.76f, 0.82f, 0.91f, 1f);

            _chipVal84 = new GUIStyle(UiStyles.Small)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = zeroPad,
                margin = zeroPad
            };
            _chipVal84.normal.textColor = new Color(0.96f, 0.93f, 0.84f, 1f);

            _subTitle84 = new GUIStyle(UiStyles.Header) { fontSize = 14, padding = zeroPad };
            _subTitle84.normal.textColor = new Color(0.98f, 0.84f, 0.48f, 1f);

            _cardText84 = new GUIStyle(UiStyles.Small) { fontSize = 13, wordWrap = true, padding = zeroPad };
            _cardText84.normal.textColor = new Color(0.96f, 0.97f, 1.00f, 1f);

            _cardDim84 = new GUIStyle(UiStyles.Small) { fontSize = 12, wordWrap = true, padding = zeroPad };
            _cardDim84.normal.textColor = new Color(0.80f, 0.86f, 0.94f, 1f);

            _pctStyle84 = new GUIStyle(UiStyles.Small)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                padding = zeroPad
            };
            _pctStyle84.normal.textColor = Color.white;

            _faceName84 = new GUIStyle(UiStyles.Small)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = zeroPad
            };
            _faceName84.normal.textColor = new Color(0.94f, 0.96f, 0.99f, 1f);
        }

        static void DrawCardRect(Rect r, Color bg, Color border)
        {
            UiStyles.Swatch(r, border);
            UiStyles.Swatch(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), bg);
        }

        void OnGUI()
        {
            if (!Visible || MainMenuPanel.IsBlocking || _settlements == null) return;
            UiStyles.Ensure();
            UiScale.Apply();
            EnsureStyles84();
            GUI.depth = -10;

            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            float w = Mathf.Min(790f, vw - 40f);
            float h = Mathf.Min(580f, vh - 80f);
            _win = new Rect((vw - w) * 0.5f, Mathf.Max(52f, (vh - h) * 0.5f), w, h);

            GUI.Box(_win, GUIContent.none, UiStyles.Panel);

            // Royal header band + gold rule
            UiStyles.Swatch(new Rect(_win.x + 2f, _win.y + 2f, w - 4f, 42f), new Color(0.09f, 0.13f, 0.23f, 0.99f));
            UiStyles.Swatch(new Rect(_win.x + 2f, _win.y + 44f, w - 4f, 2f), new Color(0.88f, 0.70f, 0.28f, 0.90f));

            Icons.Draw(new Rect(_win.x + 14f, _win.y + 9f, 26f, 26f), "castle");
            GUI.Label(new Rect(_win.x + 48f, _win.y + 10f, w - 240f, 28f), Loc.Tr("Королівство і влада (K)"), UiStyles.Title);

            if (DiplomacyPanel.Instance != null && GUI.Button(new Rect(_win.xMax - 178f, _win.y + 9f, 132f, 26f), Loc.Tr("Дипломатія (L)"), UiStyles.Button))
            {
                Visible = false;
                DiplomacyPanel.Instance.Toggle();
                return;
            }
            if (GUI.Button(new Rect(_win.xMax - 38f, _win.y + 9f, 26f, 26f), "×", UiStyles.Button))
            {
                Visible = false;
                return;
            }

            // Gather living settlements
            _living84.Clear();
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && !list[i].Erased && list[i].Population > 0) _living84.Add(list[i]);

            SettlementData current = null;
            if (_selectedSettlementId > 0)
            {
                var found = _settlements.GetSettlement(_selectedSettlementId);
                if (found != null && !found.Erased && found.Population > 0) current = found;
            }
            if (current == null && _camera != null)
                current = _settlements.NearestSettlement(_camera.FocusDirection, 250f);
            if (current == null && _living84.Count > 0)
                current = _living84[0];

            float x0 = _win.x + 16f;
            float innerW = w - 32f;
            float y = _win.y + 54f;

            if (current == null)
            {
                GUI.Label(new Rect(x0, y + 12f, innerW, 30f), Loc.Tr("На планеті ще немає активних поселень чи королівств."), _cardText84);
                return;
            }
            if (_selectedSettlementId != current.Id)
            {
                _selectedSettlementId = current.Id;
                _selectedFamilyId84 = -1;
            }

            // Paginated pill selector bar (no ugly scrollbar)
            const int perPage = 5;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_living84.Count / (float)perPage));
            _tabPage84 = Mathf.Clamp(_tabPage84, 0, totalPages - 1);
            bool needPager = totalPages > 1;
            float pagerW = needPager ? 28f : 0f;
            float tabsX = x0 + (needPager ? pagerW + 6f : 0f);
            float tabsW = innerW - (needPager ? (pagerW + 6f) * 2f : 0f);

            if (needPager)
            {
                GUI.enabled = _tabPage84 > 0;
                if (GUI.Button(new Rect(x0, y, pagerW, 28f), "◀", UiStyles.Button)) _tabPage84--;
                GUI.enabled = _tabPage84 < totalPages - 1;
                if (GUI.Button(new Rect(x0 + innerW - pagerW, y, pagerW, 28f), "▶", UiStyles.Button)) _tabPage84++;
                GUI.enabled = true;
            }

            int startIdx = _tabPage84 * perPage;
            int countOnPage = Mathf.Min(perPage, _living84.Count - startIdx);
            float tabGap = 6f;
            float tabW = (tabsW - tabGap * Mathf.Max(0, countOnPage - 1)) / Mathf.Max(1, countOnPage);
            for (int ti = 0; ti < countOnPage; ti++)
            {
                var s = _living84[startIdx + ti];
                Rect tr = new Rect(tabsX + ti * (tabW + tabGap), y, tabW, 28f);
                var st = s.Id == current.Id ? UiStyles.ButtonActive : UiStyles.Button;
                if (GUI.Button(tr, "   " + Loc.Tr(s.Name), st))
                {
                    _selectedSettlementId = s.Id;
                    _selectedFamilyId84 = -1;
                    current = s;
                }
                UiStyles.Swatch(new Rect(tr.x + 8f, tr.y + 7f, 6f, 14f), s.Banner);
            }
            y += 36f;

            var m = _settlements.EnsureMonarchy42(current);
            var ruler = _settlements.GetVillager(m.RulerId);
            if (ruler == null || !ruler.Alive) ruler = _settlements.GetVillager(current.LeaderId);
            int curDay = _clock != null ? _clock.State.Day : 1;

            bool hasCastle = SettlementManager.HasUsableCastle42(current);
            bool isCrownedMonarchy = m.Government == (int)GovernmentType42.Monarchy && hasCastle;
            string govShort = m.Government == (int)GovernmentType42.Monarchy && !hasCastle
                ? Loc.T("Вождівство", "Chiefdom")
                : Loc.Tr(MonarchyNames42.Government(m.Government));
            string title = ruler == null ? Loc.T("Правитель", "Ruler")
                : (m.Government == (int)GovernmentType42.Monarchy && !hasCastle
                    ? Loc.T(ruler.Gender == Gender.Female ? "Вождиня" : "Вождь", ruler.Gender == Gender.Female ? "Chieftainess" : "Chief")
                    : Loc.Tr(MonarchyNames42.RulerTitle(m.Government, ruler.Gender == Gender.Female, Technologies.TechTree.Has(current, Technologies.TechId.Modernism))));

            // ==================== TOP ROYAL SOVEREIGN BANNER ====================
            float heroH = 134f;
            Rect heroRect = new Rect(x0, y, innerW, heroH);
            DrawCardRect(heroRect, new Color(0.08f, 0.12f, 0.21f, 0.99f), new Color(0.86f, 0.68f, 0.30f, 0.62f));
            UiStyles.Swatch(new Rect(heroRect.x + 1f, heroRect.y + 1f, 5f, heroRect.height - 2f), current.Banner);

            // Framed Portrait (clickable to locate ruler!)
            Rect portRect = new Rect(heroRect.x + 16f, heroRect.y + 19f, 96f, 96f);
            UiStyles.Swatch(portRect, new Color(0.90f, 0.72f, 0.30f, 0.95f));
            UiStyles.Swatch(new Rect(portRect.x + 2f, portRect.y + 2f, portRect.width - 4f, portRect.height - 4f), new Color(0.10f, 0.14f, 0.22f, 1f));
            Texture portrait = ruler != null ? PortraitStudio.Get(ruler) : null;
            if (portrait != null)
                GUI.DrawTexture(new Rect(portRect.x + 3f, portRect.y + 3f, portRect.width - 6f, portRect.height - 6f), portrait, ScaleMode.ScaleToFit);
            else
                Icons.Draw(new Rect(portRect.x + 16f, portRect.y + 16f, 64f, 64f), "man");

            float infoX = portRect.xMax + 16f;
            float infoW = heroRect.xMax - infoX - 14f;

            GUI.Label(new Rect(infoX, heroRect.y + 10f, infoW - 216f, 28f),
                title + ": " + (ruler != null ? ruler.FullName : Loc.T("немає", "none")), UiStyles.Title);

            if (ruler != null && ruler.Alive && _camera != null &&
                GUI.Button(new Rect(heroRect.xMax - 224f, heroRect.y + 11f, 84f, 26f), Loc.T("Знайти", "Locate"), UiStyles.Button))
                _camera.FocusOn(ruler.Position, _camera.SettlementAltitude * 0.65f);

            if (ruler != null &&
                GUI.Button(new Rect(heroRect.xMax - 134f, heroRect.y + 11f, 120f, 26f), Loc.T("Родинне дерево", "Family Tree"), UiStyles.Button))
                FamilyTreePanel.Open(ruler.Id);

            int age = ruler != null ? Mathf.FloorToInt(ruler.AgeYears) : 0;
            int reignDays = Mathf.Max(0, curDay - m.ReignStartDay);
            float reignYears = reignDays / (float)SimulationTime.DaysPerYear;
            string dynastyPart = isCrownedMonarchy && !string.IsNullOrEmpty(m.DynastyName)
                ? "   ·   " + Loc.T("Династія: ", "Dynasty: ") + m.DynastyName
                : (!hasCastle && m.Government == (int)GovernmentType42.Monarchy
                    ? "   ·   " + Loc.T("Потрібен Замок для коронації", "Castle required for coronation")
                    : "");
            GUI.Label(new Rect(infoX, heroRect.y + 44f, infoW, 20f),
                Loc.T("Вік: ", "Age: ") + (ruler != null ? age + Loc.T(" р.", " y.") : "—") +
                "   ·   " + Loc.T("На троні: ", "Reign: ") + reignYears.ToString("0.0") + Loc.T(" р. (", " y. (") + reignDays + Loc.T(" дн.)", " d.)") + dynastyPart,
                _cardDim84);

            // 4 Unclipped Stat Chips Row (height 44px)
            float chipY = heroRect.y + 74f;
            float chipGap = 8f;
            float chipW = (infoW - chipGap * 3f) / 4f;
            DrawStatChip(new Rect(infoX + 0f * (chipW + chipGap), chipY, chipW, 44f), Loc.T("Устрій", "Realm"), govShort, new Color(0.98f, 0.82f, 0.44f));
            DrawStatChip(new Rect(infoX + 1f * (chipW + chipGap), chipY, chipW, 44f), Loc.T("Стиль", "Style"), Loc.Tr(MonarchyNames42.Style(m.RuleStyle)), new Color(0.86f, 0.92f, 1.00f));
            DrawStatChip(new Rect(infoX + 2f * (chipW + chipGap), chipY, chipW, 44f), Loc.T("Податок", "Tax"), Mathf.RoundToInt(m.TaxRate * 100f) + "%", new Color(0.98f, 0.78f, 0.40f));
            DrawStatChip(new Rect(infoX + 3f * (chipW + chipGap), chipY, chipW, 44f), Loc.T("Заслуги", "Merit"), m.Achievements + "/5" + (m.StatueErected ? " ★" : ""), new Color(0.55f, 0.92f, 0.62f));

            y += heroH + 12f;

            // ==================== 2-COLUMN BALANCED BODY ====================
            float bodyH = _win.yMax - y - 14f;
            float leftW = Mathf.Floor(innerW * 0.45f);
            float rightX = x0 + leftW + 12f;
            float rightW = innerW - leftW - 12f;

            // ---- LEFT COLUMN: REALM METRICS + HEIR CARD ----
            float metricsH = 166f;
            Rect metricsRect = new Rect(x0, y, leftW, metricsH);
            DrawCardRect(metricsRect, new Color(0.08f, 0.11f, 0.19f, 0.98f), new Color(0.60f, 0.70f, 0.88f, 0.30f));

            GUI.Label(new Rect(metricsRect.x + 12f, metricsRect.y + 8f, leftW - 24f, 22f), Loc.T("Стан держави", "Realm Stability"), _subTitle84);

            string revLabel = Loc.Tr(MonarchyNames42.RevStage(m.RevStage));
            if (m.RevStage == 0)
            {
                if (m.Unrest >= 70f) revLabel = Loc.T("Критичне", "Critical");
                else if (m.Unrest >= 35f) revLabel = Loc.T("Напруга", "Tense");
            }
            Color unrestCol = m.Unrest >= 70f ? new Color(0.92f, 0.26f, 0.24f) :
                              m.Unrest >= 35f ? new Color(0.95f, 0.66f, 0.22f) : new Color(0.42f, 0.80f, 0.50f);

            DrawRoyalBar(new Rect(metricsRect.x + 12f, metricsRect.y + 38f, leftW - 24f, 36f), Loc.T("Популярність", "Popularity"), m.Popularity, new Color(0.36f, 0.84f, 0.50f));
            DrawRoyalBar(new Rect(metricsRect.x + 12f, metricsRect.y + 78f, leftW - 24f, 36f), Loc.T("Стабільність", "Stability"), m.Stability, new Color(0.36f, 0.72f, 0.98f));
            DrawRoyalBar(new Rect(metricsRect.x + 12f, metricsRect.y + 118f, leftW - 24f, 36f), Loc.T("Невдоволення", "Unrest") + " (" + revLabel + ")", m.Unrest, unrestCol);

            // Heir Card below metrics
            float heirY = metricsRect.yMax + 10f;
            float heirH = bodyH - metricsH - 10f;
            Rect heirRect = new Rect(x0, heirY, leftW, heirH);
            DrawCardRect(heirRect, new Color(0.08f, 0.11f, 0.19f, 0.98f), new Color(0.84f, 0.68f, 0.34f, 0.38f));

            GUI.Label(new Rect(heirRect.x + 12f, heirRect.y + 8f, leftW - 24f, 22f), Loc.T("Спадкоємець престолу", "Heir to the Throne"), _subTitle84);
            var heir = _settlements.GetHeir42(current, out string heirRel);
            if (heir != null)
            {
                Rect hp = new Rect(heirRect.x + 12f, heirRect.y + 36f, 58f, 58f);
                UiStyles.Swatch(hp, new Color(0.86f, 0.68f, 0.30f, 0.90f));
                UiStyles.Swatch(new Rect(hp.x + 2f, hp.y + 2f, 54f, 54f), new Color(0.10f, 0.14f, 0.22f, 1f));
                Texture hTex = PortraitStudio.Get(heir);
                if (hTex != null) GUI.DrawTexture(new Rect(hp.x + 2f, hp.y + 2f, 54f, 54f), hTex, ScaleMode.ScaleToFit);
                else Icons.Draw(new Rect(hp.x + 9f, hp.y + 9f, 40f, 40f), "man");

                GUI.Label(new Rect(hp.xMax + 10f, heirRect.y + 38f, leftW - 160f, 20f), heir.FullName, _cardText84);
                GUI.Label(new Rect(hp.xMax + 10f, heirRect.y + 60f, leftW - 160f, 20f),
                    Loc.Tr(heirRel) + " · " + Mathf.FloorToInt(heir.AgeYears) + Loc.T(" р.", " y."), _cardDim84);
                if (heir.Alive && _camera != null &&
                    GUI.Button(new Rect(heirRect.xMax - 82f, heirRect.y + 46f, 70f, 26f), Loc.T("Знайти", "Locate"), UiStyles.Button))
                    _camera.FocusOn(heir.Position, _camera.SettlementAltitude * 0.65f);
            }
            else
            {
                GUI.Label(new Rect(heirRect.x + 12f, heirRect.y + 38f, leftW - 24f, 38f), Loc.Tr(heirRel), _cardDim84);
            }

            float alertY = heirRect.y + 106f;
            if (m.RevStage >= (int)RevolutionStage42.Uprising && m.RebelLeaderId >= 0 && alertY + 34f <= heirRect.yMax - 6f)
            {
                var rl = _settlements.GetVillager(m.RebelLeaderId);
                Rect ar = new Rect(heirRect.x + 10f, alertY, leftW - 20f, 36f);
                DrawCardRect(ar, new Color(0.24f, 0.08f, 0.10f, 0.98f), new Color(0.95f, 0.35f, 0.30f, 0.72f));
                GUI.Label(new Rect(ar.x + 8f, ar.y + 6f, ar.width - 16f, 24f),
                    Loc.Tr("Повстання: " + (rl != null ? rl.FullName : "невідомий") +
                    (m.RevStage == (int)RevolutionStage42.CivilWar ? " (" + m.RebelStrength.ToString("0") + " vs " + m.LoyalistStrength.ToString("0") + ")" : "")),
                    _cardText84);
            }
            else if (!string.IsNullOrEmpty(m.ExiledDynastyName) && m.ClaimantId >= 0 && alertY + 34f <= heirRect.yMax - 6f)
            {
                var cl = _settlements.GetVillager(m.ClaimantId);
                if (cl != null && cl.Alive)
                {
                    Rect ar = new Rect(heirRect.x + 10f, alertY, leftW - 20f, 36f);
                    DrawCardRect(ar, new Color(0.20f, 0.14f, 0.08f, 0.98f), new Color(0.92f, 0.70f, 0.28f, 0.65f));
                    GUI.Label(new Rect(ar.x + 8f, ar.y + 6f, ar.width - 16f, 24f),
                        Loc.T("Претендент: ", "Claimant: ") + cl.FullName + " (" + m.ExiledDynastyName + ")", _cardText84);
                }
            }

            // ---- RIGHT COLUMN: ROYAL FAMILY PORTRAITS + DETAIL CARD + CHRONICLE ----
            Rect rightRect = new Rect(rightX, y, rightW, bodyH);
            DrawCardRect(rightRect, new Color(0.08f, 0.11f, 0.19f, 0.98f), new Color(0.60f, 0.70f, 0.88f, 0.30f));

            GUILayout.BeginArea(new Rect(rightRect.x + 12f, rightRect.y + 10f, rightRect.width - 24f, rightRect.height - 20f));
            _rightScroll84 = GUILayout.BeginScrollView(_rightScroll84, false, false);

            GUILayout.Label(Loc.T("Родина правителя (натисніть на обличчя)", "Royal Family (click a portrait)"), _subTitle84);
            GUILayout.Space(6f);

            // Build portrait list: Spouse + Children + Grandchildren
            _family84.Clear();
            if (ruler != null)
            {
                var spouse = ruler.SpouseId >= 0 ? _settlements.GetVillager(ruler.SpouseId) : null;
                if (spouse != null && spouse.Alive)
                {
                    _family84.Add(new FamilyMemberEntry84
                    {
                        Villager = spouse,
                        Role = Loc.T(spouse.Gender == Gender.Female ? "Дружина" : "Чоловік", spouse.Gender == Gender.Female ? "Wife" : "Husband"),
                        IsHeir = false
                    });
                }

                var kids = new List<VillagerData>();
                foreach (var cid in GenealogyBook.Children(ruler.Id))
                {
                    var kv = _settlements.GetVillager(cid);
                    if (kv != null && kv.Alive) kids.Add(kv);
                }
                kids.Sort((a, b) => b.AgeYears.CompareTo(a.AgeYears));
                for (int ki = 0; ki < kids.Count; ki++)
                {
                    var k = kids[ki];
                    bool isH = heir != null && k.Id == heir.Id;
                    string role = isH
                        ? Loc.T("Спадкоємець #1", "Heir #1")
                        : Loc.T(k.Gender == Gender.Female ? "Донька" : "Син", k.Gender == Gender.Female ? "Daughter" : "Son") + " #" + (ki + 1);
                    _family84.Add(new FamilyMemberEntry84 { Villager = k, Role = role, IsHeir = isH });

                    var gkids = GenealogyBook.Children(k.Id);
                    for (int gi = 0; gi < gkids.Count; gi++)
                    {
                        var gv = _settlements.GetVillager(gkids[gi]);
                        if (gv == null || !gv.Alive) continue;
                        _family84.Add(new FamilyMemberEntry84
                        {
                            Villager = gv,
                            Role = Loc.T(gv.Gender == Gender.Female ? "Онука" : "Онук", "Grandchild"),
                            IsHeir = heir != null && gv.Id == heir.Id
                        });
                    }
                }
            }

            if (_family84.Count == 0)
            {
                GUILayout.Label(Loc.T("Прямих членів родини поки немає.", "No direct royal family members yet."), _cardDim84);
            }
            else
            {
                // Draw portrait cards in rows of 4
                const int cols = 4;
                float cardW = 84f, cardH = 88f, gap = 8f;
                int rows = Mathf.CeilToInt(_family84.Count / (float)cols);
                Rect gridArea = GUILayoutUtility.GetRect(cols * cardW + (cols - 1) * gap, rows * cardH + (rows - 1) * gap);
                for (int fi = 0; fi < _family84.Count; fi++)
                {
                    var fm = _family84[fi];
                    int rIdx = fi / cols;
                    int cIdx = fi % cols;
                    Rect fr = new Rect(gridArea.x + cIdx * (cardW + gap), gridArea.y + rIdx * (cardH + gap), cardW, cardH);
                    bool sel = fm.Villager.Id == _selectedFamilyId84;

                    Color bdr = sel ? new Color(1.00f, 0.84f, 0.30f, 1f) :
                                fm.IsHeir ? new Color(0.88f, 0.68f, 0.28f, 0.85f) :
                                new Color(0.55f, 0.65f, 0.82f, 0.35f);
                    Color bg = sel ? new Color(0.16f, 0.22f, 0.35f, 0.99f) : new Color(0.06f, 0.09f, 0.16f, 0.98f);
                    DrawCardRect(fr, bg, bdr);

                    // Face thumbnail
                    Rect pr = new Rect(fr.x + 14f, fr.y + 6f, 56f, 56f);
                    UiStyles.Swatch(pr, new Color(0.11f, 0.15f, 0.24f, 1f));
                    Texture fTex = PortraitStudio.Get(fm.Villager);
                    if (fTex != null) GUI.DrawTexture(pr, fTex, ScaleMode.ScaleToFit);
                    else Icons.Draw(new Rect(pr.x + 8f, pr.y + 8f, 40f, 40f), "man");

                    // Heir star badge
                    if (fm.IsHeir)
                    {
                        UiStyles.Swatch(new Rect(fr.x + 4f, fr.y + 4f, 18f, 16f), new Color(0.86f, 0.62f, 0.16f, 0.96f));
                        GUI.Label(new Rect(fr.x + 4f, fr.y + 4f, 18f, 16f), "★", _faceName84);
                    }

                    // First name below face
                    GUI.Label(new Rect(fr.x + 3f, fr.y + 65f, fr.width - 6f, 19f), fm.Villager.FirstName, _faceName84);

                    // Invisible click hit area over the entire portrait card
                    if (GUI.Button(fr, GUIContent.none, GUIStyle.none))
                        _selectedFamilyId84 = sel ? -1 : fm.Villager.Id;
                }

                // Detailed dossier card for clicked family member!
                if (_selectedFamilyId84 >= 0)
                {
                    FamilyMemberEntry84 picked = default;
                    bool found = false;
                    for (int fi = 0; fi < _family84.Count; fi++)
                        if (_family84[fi].Villager.Id == _selectedFamilyId84) { picked = _family84[fi]; found = true; break; }

                    if (found && picked.Villager != null)
                    {
                        var v = picked.Villager;
                        GUILayout.Space(8f);
                        Rect det = GUILayoutUtility.GetRect(300f, 76f, GUILayout.ExpandWidth(true));
                        DrawCardRect(det, new Color(0.11f, 0.16f, 0.27f, 0.99f), new Color(0.92f, 0.74f, 0.34f, 0.78f));

                        GUI.Label(new Rect(det.x + 10f, det.y + 7f, det.width - 110f, 20f), v.FullName + "  ·  " + picked.Role, _subTitle84);
                        GUI.Label(new Rect(det.x + 10f, det.y + 30f, det.width - 110f, 18f),
                            Loc.T("Вік: ", "Age: ") + Mathf.FloorToInt(v.AgeYears) + Loc.T(" р.", " y.") +
                            "   ·   " + Loc.T("Здоров'я: ", "Health: ") + Mathf.RoundToInt(v.Health) + "%",
                            _cardText84);
                        GUI.Label(new Rect(det.x + 10f, det.y + 50f, det.width - 110f, 18f),
                            Loc.T("Настрій: ", "Mood: ") + Mathf.RoundToInt(v.Mood) + "%" +
                            "   ·   " + Loc.T("Щастя: ", "Happiness: ") + Mathf.RoundToInt(v.Happiness) + "%",
                            _cardDim84);

                        if (_camera != null && GUI.Button(new Rect(det.xMax - 92f, det.y + 12f, 82f, 26f), Loc.T("Знайти", "Locate"), UiStyles.ButtonActive))
                            _camera.FocusOn(v.Position, _camera.SettlementAltitude * 0.65f);
                        if (GUI.Button(new Rect(det.xMax - 92f, det.y + 42f, 82f, 24f), Loc.T("Сховати", "Hide"), UiStyles.Button))
                            _selectedFamilyId84 = -1;
                    }
                }
            }

            GUILayout.Space(12f);
            Rect divR = GUILayoutUtility.GetRect(100f, 1f, GUILayout.ExpandWidth(true));
            UiStyles.Swatch(divR, new Color(0.84f, 0.68f, 0.34f, 0.35f));
            GUILayout.Space(8f);

            GUILayout.Label(Loc.T("Хроніка правителів", "History of Rulers") + " (" + m.History.Count + ")", _subTitle84);
            GUILayout.Space(4f);
            if (m.History.Count == 0)
            {
                GUILayout.Label(Loc.T("Це перший правитель в історії «" + current.Name + "».", "This is the first ruler in the history of «" + current.Name + "»."), _cardDim84);
            }
            else
            {
                for (int i = m.History.Count - 1; i >= 0; i--)
                {
                    var e = m.History[i];
                    GUILayout.BeginVertical(UiStyles.Panel);
                    GUILayout.Label(e.Name + " (" + e.Dynasty + ")" + (e.HadStatue ? " ★" : ""), _subTitle84);
                    GUILayout.Label(
                        Loc.Tr(MonarchyNames42.Government(e.Government)) + ", " + Loc.Tr(MonarchyNames42.Style(e.RuleStyle)) +
                        " · " + Loc.T("дні ", "days ") + e.StartDay + "–" + e.EndDay +
                        "\n" + Loc.Tr(e.EndReason),
                        _cardDim84);
                    GUILayout.EndVertical();
                    GUILayout.Space(4f);
                }
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawStatChip(Rect r, string caption, string value, Color valColor)
        {
            DrawCardRect(r, new Color(0.05f, 0.08f, 0.14f, 0.98f), new Color(0.66f, 0.74f, 0.88f, 0.28f));
            GUI.Label(new Rect(r.x + 4f, r.y + 3f, r.width - 8f, 17f), caption, _chipCap84);
            var old = _chipVal84.normal.textColor;
            _chipVal84.normal.textColor = valColor;
            GUI.Label(new Rect(r.x + 4f, r.y + 21f, r.width - 8f, 20f), value, _chipVal84);
            _chipVal84.normal.textColor = old;
        }

        void DrawRoyalBar(Rect r, string label, float value0100, Color fillCol)
        {
            GUI.Label(new Rect(r.x, r.y, r.width - 48f, 20f), label, _cardText84);
            GUI.Label(new Rect(r.xMax - 46f, r.y, 46f, 20f), Mathf.RoundToInt(value0100) + "%", _pctStyle84);
            Rect track = new Rect(r.x, r.y + 22f, r.width, 10f);
            UiStyles.Swatch(track, new Color(0.03f, 0.05f, 0.09f, 0.94f));
            float fillW = (track.width - 2f) * Mathf.Clamp01(value0100 / 100f);
            if (fillW > 0.5f)
                UiStyles.Swatch(new Rect(track.x + 1f, track.y + 1f, fillW, track.height - 2f), fillCol);
        }
    }
}
