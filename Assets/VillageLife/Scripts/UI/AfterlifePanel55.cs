using System.Collections.Generic;
using UnityEngine;
using VillageLife.Afterlife;
using VillageLife.Villagers;
using VillageLife.Core;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 61: Cohesive VillageLife Heaven &amp; Hell HUD.
    /// - Every tab/panel on Heaven &amp; Hell is closable (× on Soul List, Soul Action Card, Detailed Soul Dossier Card,
    ///   and collapsible Top Bar!).
    /// - Painted face portraits (Icons.Portrait) beside every soul in the Soul List.
    /// - Full Detailed Soul Card («Картка душі») displaying biography, deeds, misdeeds, injuries, prosthetics,
    ///   life history, and all previous reincarnations.
    /// </summary>
    public sealed class AfterlifePanel55 : MonoBehaviour, IUiPanel
    {
        public static AfterlifePanel55 Instance { get; private set; }

        AfterlifeManager55 _mgr;
        bool _barHidden;
        bool _realmHudHidden;
        bool _listOpen;
        bool _cardDismissed;
        bool _dossierOpen;
        int _dossierSoulId = -1;
        Rect _barRect, _panelRect, _topRect, _cardRect, _dossierRect, _editorRect69, _confirmResetRect70, _topActionsRect70;
        bool _confirmResetOpen70;
        Vector2 _scroll, _dossierScroll;

        public void Init(AfterlifeManager55 mgr)
        {
            Instance = this;
            _mgr = mgr;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);

        public bool ContainsPointer(Vector2 p)
        {
            if (MainMenuPanel.IsBlocking || UniversePanel.Active) return false;
            if (_mgr != null && _mgr.ViewingRealm != 0)
                return _topRect.Contains(p) || _cardRect.Contains(p) ||
                       (_mgr.EditorOpen69 && (_editorRect69.Contains(p) || _topActionsRect70.Contains(p))) ||
                       (_confirmResetOpen70 && _confirmResetRect70.Contains(p)) ||
                       (_listOpen && _panelRect.Contains(p)) ||
                       (_dossierOpen && _dossierRect.Contains(p));
            return _barRect.Contains(p);
        }

        void OnGUI()
        {
            if (_mgr == null || MainMenuPanel.IsBlocking || UniversePanel.Active || VillageLife.Rocketry.SpaceProgram74.IsViewingMoon) return;
            UiStyles.Ensure();
            UiScale.Apply();
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;

            if (_mgr.ViewingRealm == 0)
            {
                DrawPlanetRealmBar(vw);
                _panelRect = _topRect = _cardRect = _dossierRect = Rect.zero;
                _realmHudHidden = false;
                _cardDismissed = false;
                _dossierOpen = false;
                return;
            }
            _barRect = Rect.zero;
            DrawRealmOverlay(vw, vh);
        }

        static bool IconButton(Rect r, string iconKey, string text, GUIStyle style, string tooltip = null)
        {
            bool clicked = GUI.Button(r, new GUIContent("", Loc.Tr(tooltip ?? "")), style);
            float iconSize = Mathf.Min(22f, r.height - 8f);
            float padL = string.IsNullOrEmpty(text) ? (r.width - iconSize) * 0.5f : 8f;
            Icons.Draw(new Rect(r.x + padL, r.y + (r.height - iconSize) * 0.5f, iconSize, iconSize), iconKey);
            if (!string.IsNullOrEmpty(text))
            {
                var tr = new Rect(r.x + padL + iconSize + 5f, r.y, r.width - (padL + iconSize + 9f), r.height);
                GUI.Label(tr, Loc.Tr(text), UiStyles.TopInfoSmall);
            }
            return clicked;
        }

        static readonly Dictionary<int, VillagerData> _portraitCache63 = new Dictionary<int, VillagerData>();

        static Texture PortraitOf(AfterlifeSoul55 s, bool request3D = true)
        {
            if (s == null) return Icons.Get("person");
            var app = AfterlifeManager55.EnsureAppearance(s);
            if (request3D)
            {
                if (!_portraitCache63.TryGetValue(s.SoulId, out var vd) || vd == null)
                {
                    vd = new VillagerData
                    {
                        Id = -(100000 + s.SoulId),
                        FirstName = s.FirstName,
                        FamilyName = s.LastName,
                        Gender = s.Female ? Gender.Female : Gender.Male,
                        AgeYears = s.AgeAtDeath > 0.01f ? s.AgeAtDeath : 28f,
                        SpeciesId = string.IsNullOrEmpty(s.SpeciesId) ? "human" : s.SpeciesId,
                        Appearance = app
                    };
                    _portraitCache63[s.SoulId] = vd;
                }
                var tex3D = PortraitStudio.Get(vd);
                if (tex3D != null) return tex3D;
            }
            int stage = s.AgeAtDeath >= 55f ? 3 : (s.AgeAtDeath >= 18f ? 2 : (s.AgeAtDeath >= 10f ? 1 : 0));
            return Icons.Portrait(app, s.Female, stage, false);
        }

        public static Rect LastBarRect84 { get; private set; }

        void DrawPlanetRealmBar(float vw)
        {
            int q = _mgr.CountIn(AfterlifeRealm55.Queue);
            int h = _mgr.CountIn(AfterlifeRealm55.Heaven);
            int d = _mgr.CountIn(AfterlifeRealm55.Hell);

            if (_barHidden)
            {
                _barRect = new Rect((vw - 44f) * 0.5f, 50f, 44f, 36f);
                LastBarRect84 = _barRect;
                if (IconButton(_barRect, "heaven", "", UiStyles.Button, "Показати портали Раю та Пекла"))
                    _barHidden = false;
                return;
            }

            float w = 300f;
            _barRect = new Rect((vw - w) * 0.5f, 50f, w, 44f);
            LastBarRect84 = _barRect;
            GUI.Box(_barRect, GUIContent.none, UiStyles.Panel);
            float x = _barRect.x + 6f, y = _barRect.y + 6f;

            string heavenLbl = Loc.Tr("Рай ") + h + (q > 0 ? " (+" + q + ")" : "");
            if (IconButton(new Rect(x, y, 140f, 32f), "heaven", heavenLbl, UiStyles.Button, Loc.Tr("Перейти в Небесний Сад (Золоті Ворота)")))
                _mgr.EnterRealm(1);

            string hellLbl = Loc.Tr("Пекло ") + d;
            if (IconButton(new Rect(x + 146f, y, 112f, 32f), "hell", hellLbl, UiStyles.Button, Loc.Tr("Перейти у Вулканічне Чистилище")))
                _mgr.EnterRealm(2);

            if (GUI.Button(new Rect(x + 264f, y, 24f, 32f), new GUIContent("▲", Loc.Tr("Приховати")), UiStyles.Button))
                _barHidden = true;
        }

        void DrawRealmOverlay(float vw, float vh)
        {
            bool inHeaven = _mgr.ViewingRealm == 1;
            int q = _mgr.CountIn(AfterlifeRealm55.Queue);
            int h = _mgr.CountIn(AfterlifeRealm55.Heaven);
            int d = _mgr.CountIn(AfterlifeRealm55.Hell);
            int pending = _mgr.CountPendingReincarnations();

            // Collapsed HUD mode: clean single restore button in top-left corner so 100% of the 3D world is open!
            if (_realmHudHidden)
            {
                _topRect = new Rect(10f, 8f, 160f, 34f);
                if (GUI.Button(_topRect, Loc.Tr("Показати панель v"), UiStyles.Button)) _realmHudHidden = false;
                _cardRect = _panelRect = _dossierRect = Rect.zero;
                return;
            }

            // Full-width 46px Top Bar matching HudPanel (with hide button!)
            _topRect = new Rect(0f, 0f, vw, 46f);
            GUI.Box(_topRect, GUIContent.none, UiStyles.Panel);

            float x = 10f, y = 7f;
            if (GUI.Button(new Rect(x, y, 150f, 32f), Loc.Tr("← На Землю (Esc)"), UiStyles.ButtonActive))
                _mgr.EnterRealm(0);
            x += 158f;

            if (IconButton(new Rect(x, y, 124f, 32f), "heaven", Loc.Tr("Рай (") + h + ")", inHeaven ? UiStyles.ButtonActive : UiStyles.Button))
            { _cardDismissed = false; _mgr.EnterRealm(1); }
            x += 130f;

            if (IconButton(new Rect(x, y, 124f, 32f), "hell", Loc.Tr("Пекло (") + d + ")", !inHeaven ? UiStyles.ButtonActive : UiStyles.Button))
            { _cardDismissed = false; _mgr.EnterRealm(2); }
            x += 134f;

            string qInfo = q > AfterlifeManager55.MaxVisibleQueueOnBridge
                ? (q + " (" + AfterlifeManager55.MaxVisibleQueueOnBridge + ")")
                : q.ToString();
            string title = Loc.Tr(inHeaven
                ? "Небесний Сад · Черга: " + qInfo + " · Злито з Духом: " + _mgr.UnitedWithSpiritCount + (pending > 0 ? " · Переродж.: " + pending : "")
                : "Вулканічне Чистилище · Грішників: " + d + " · Поглинуто Азазелем: " + _mgr.AbsorbedByDarkLordCount + (pending > 0 ? " · Переродж.: " + pending : ""));
            GUI.Label(new Rect(x, y, Mathf.Max(160f, vw - x - 404f), 32f), title, UiStyles.TopInfo);

            float rx = vw - 10f;
            // Collapse entire Afterlife HUD button
            rx -= 32f;
            if (GUI.Button(new Rect(rx, y, 32f, 32f), new GUIContent("▲", Loc.Tr("Приховати панель")), UiStyles.Button))
                _realmHudHidden = true;

            rx -= 182f;
            if (GUI.Button(new Rect(rx, y, 176f, 32f), Loc.Tr(_listOpen ? "Список душ ^" : "Список душ (" + (inHeaven ? h + q : d) + ") v"), _listOpen ? UiStyles.ButtonActive : UiStyles.Button))
                _listOpen = !_listOpen;

            rx -= 166f;
            string modeLbl = Loc.Tr(_mgr.ManualJudgment ? "Суд: Ручний" : "Суд: Авто");
            if (GUI.Button(new Rect(rx, y, 160f, 32f), modeLbl, _mgr.ManualJudgment ? UiStyles.ButtonActive : UiStyles.Button))
            {
                _mgr.ManualJudgment = !_mgr.ManualJudgment;
                _mgr.SaveState();
            }

            rx -= 136f;
            string editLbl = Loc.Tr(inHeaven ? "Редактор Раю" : "Редактор Пекла");
            if (GUI.Button(new Rect(rx, y, 130f, 32f), editLbl, _mgr.EditorOpen69 ? UiStyles.ButtonActive : UiStyles.Button))
            {
                _mgr.EditorOpen69 = !_mgr.EditorOpen69;
                if (!_mgr.EditorOpen69) _mgr.EditTool69 = -1;
            }

            // Stage 69 + 70: Heaven & Hell Interactive Builder & Terrain Sculpting Bar at bottom of screen
            if (_mgr.EditorOpen69)
            {
                // Stage 70: Top-right quick actions while Editor is open: Clear Island (1-click) & Reset to Default (with warning!)
                float topActY = 52f;
                float btnResetW = 166f, btnClearW = 160f;
                Rect rReset = new Rect(vw - 10f - btnResetW, topActY, btnResetW, 32f);
                Rect rClear = new Rect(rReset.x - 8f - btnClearW, topActY, btnClearW, 32f);
                _topActionsRect70 = new Rect(rClear.x, topActY, rReset.xMax - rClear.x, 32f);
                if (IconButton(rClear, "cull", Loc.T("Очистити острів", "Clear Island"), UiStyles.Button))
                    _mgr.ClearEntireIsland70(_mgr.ViewingRealm);
                if (IconButton(rReset, "ed_reset", Loc.T("Скинути острів", "Reset Default"), UiStyles.Button))
                    _confirmResetOpen70 = true;

                // Confirmation dialog for Reset to Default
                if (_confirmResetOpen70)
                {
                    float cw = 460f, ch = 154f;
                    _confirmResetRect70 = new Rect((vw - cw) * 0.5f, (vh - ch) * 0.5f, cw, ch);
                    GUI.Box(_confirmResetRect70, GUIContent.none, UiStyles.Panel);
                    GUI.Label(new Rect(_confirmResetRect70.x + 16f, _confirmResetRect70.y + 12f, cw - 32f, 26f),
                        Loc.T("Повернути острів до стандартного вигляду?", "Reset island to default?"), UiStyles.Header);
                    GUI.Label(new Rect(_confirmResetRect70.x + 16f, _confirmResetRect70.y + 42f, cw - 32f, 52f),
                        Loc.T("Увага! Усі зміни рельєфу, видалені об'єкти та ваші споруди на цьому острові буде втрачено.",
                              "Warning! All terrain edits, deleted elements, and custom structures on this island will be lost."),
                        UiStyles.Small);
                    if (GUI.Button(new Rect(_confirmResetRect70.x + 16f, _confirmResetRect70.y + ch - 46f, 200f, 34f),
                        Loc.T("Так, скинути", "Yes, Reset"), UiStyles.ButtonActive))
                    {
                        _confirmResetOpen70 = false;
                        _mgr.ResetIslandToDefault70(_mgr.ViewingRealm);
                    }
                    if (GUI.Button(new Rect(_confirmResetRect70.x + cw - 216f, _confirmResetRect70.y + ch - 46f, 200f, 34f),
                        Loc.T("Скасувати", "Cancel"), UiStyles.Button))
                    {
                        _confirmResetOpen70 = false;
                    }
                }
                else _confirmResetRect70 = Rect.zero;

                float ew = Mathf.Min(980f, vw - 24f);
                float eh = 132f;
                _editorRect69 = new Rect((vw - ew) * 0.5f, vh - eh - 22f, ew, eh);
                GUI.Box(_editorRect69, GUIContent.none, UiStyles.Panel);
                string[] names = inHeaven ? AfterlifeManager55.HeavenDecorNames69 : AfterlifeManager55.HellDecorNames69;
                int baseKind = inHeaven ? 0 : 10;
                GUI.Label(new Rect(_editorRect69.x + 12f, _editorRect69.y + 6f, ew - 24f, 22f),
                    Loc.Tr("Редактор світу: оберіть об'єкт і клацніть ЛКМ на острові · R — поворот (" + Mathf.RoundToInt(_mgr.EditYaw69) + "°) · ПКМ — скасувати"),
                    UiStyles.Small);
                // Row 1: 6 structures/decor with dedicated icons
                string[] decorIcons = inHeaven
                    ? new[] { "ed_gazebo", "ed_arch", "ed_harp", "ed_flowerbed", "ed_edentree", "ed_lightpillar" }
                    : new[] { "ed_magma", "ed_torment", "ed_altar", "ed_obelisk", "ed_brazier", "ed_bonearch" };
                float bx = _editorRect69.x + 10f;
                float by = _editorRect69.y + 32f;
                float bw = (ew - 20f - 6f * (names.Length - 1)) / names.Length;
                for (int i = 0; i < names.Length; i++)
                {
                    int kind = baseKind + i;
                    bool on = _mgr.EditTool69 == kind;
                    if (IconButton(new Rect(bx, by, bw, 42f), decorIcons[i], Loc.Tr(names[i]), on ? UiStyles.ButtonActive : UiStyles.Button))
                        _mgr.EditTool69 = on ? -1 : kind;
                    bx += bw + 6f;
                }
                // Row 2: Terrain sculpting (Raise, Lower, Flatten) + Delete + Clear — all with dedicated icons
                float by2 = by + 48f;
                float bx2 = _editorRect69.x + 10f;
                float tw = (ew - 20f - 6f * 4f) / 5f;
                if (IconButton(new Rect(bx2, by2, tw, 40f), "raise", Loc.T("Підняти рельєф", "Raise Terrain"), _mgr.EditTool69 == -3 ? UiStyles.ButtonActive : UiStyles.Button))
                    _mgr.EditTool69 = _mgr.EditTool69 == -3 ? -1 : -3;
                bx2 += tw + 6f;
                if (IconButton(new Rect(bx2, by2, tw, 40f), "lower", Loc.T("Опустити рельєф", "Lower Terrain"), _mgr.EditTool69 == -4 ? UiStyles.ButtonActive : UiStyles.Button))
                    _mgr.EditTool69 = _mgr.EditTool69 == -4 ? -1 : -4;
                bx2 += tw + 6f;
                if (IconButton(new Rect(bx2, by2, tw, 40f), "flatten", Loc.T("Вирівняти рельєф", "Flatten Terrain"), _mgr.EditTool69 == -5 ? UiStyles.ButtonActive : UiStyles.Button))
                    _mgr.EditTool69 = _mgr.EditTool69 == -5 ? -1 : -5;
                bx2 += tw + 6f;
                if (IconButton(new Rect(bx2, by2, tw, 40f), "close", Loc.Tr("Видалити"), _mgr.EditTool69 == -2 ? UiStyles.ButtonActive : UiStyles.Button))
                    _mgr.EditTool69 = _mgr.EditTool69 == -2 ? -1 : -2;
                bx2 += tw + 6f;
                if (IconButton(new Rect(bx2, by2, tw, 40f), "cull", Loc.Tr("Очистити"), UiStyles.Button))
                    _mgr.ClearRealmDecor69(_mgr.ViewingRealm);
                _cardRect = Rect.zero;
                return;
            }
            _editorRect69 = Rect.zero;

            // Bottom-center Judgment / Selected Soul Card (closable with × even for front-of-queue!)
            var focusSoul = _mgr.SelectedSoul;
            if (focusSoul != null) _cardDismissed = false;
            else if (inHeaven && !_cardDismissed) focusSoul = _mgr.FrontOfQueue();

            if (focusSoul != null)
            {
                if (_dossierSoulId != focusSoul.SoulId) { _dossierSoulId = focusSoul.SoulId; }
                int pastCount = focusSoul.PastLives != null ? focusSoul.PastLives.Count : 0;

                float cardW = 820f;
                bool hasSinsLine = focusSoul.BadDeeds > 0 || (focusSoul.SinLog67 != null && focusSoul.SinLog67.Count > 0) || !string.IsNullOrEmpty(focusSoul.LastMisdeed);
                float cardH = (focusSoul.PendingReincarnation ? 168f : 148f) + (hasSinsLine ? 24f : 0f);
                _cardRect = new Rect((vw - cardW) * 0.5f, vh - cardH - 36f, cardW, cardH);
                GUI.Box(_cardRect, GUIContent.none, UiStyles.Panel);

                GUI.DrawTexture(new Rect(_cardRect.x + 12f, _cardRect.y + 14f, 68f, 68f), PortraitOf(focusSoul, true), ScaleMode.ScaleToFit, true);

                // Explicit × close button in top-right corner of the card!
                if (GUI.Button(new Rect(_cardRect.xMax - 34f, _cardRect.y + 8f, 26f, 24f), "×", UiStyles.Button))
                {
                    _mgr.SelectedSoul = null;
                    _cardDismissed = true;
                    _dossierOpen = false;
                }

                GUILayout.BeginArea(new Rect(_cardRect.x + 86f, _cardRect.y + 10f, cardW - 126f, cardH - 18f));
                bool inQueue = focusSoul.Realm == (int)AfterlifeRealm55.Queue;
                string badge = inQueue ? "Біля Золотої Арки (черга: " + q + ")" : focusSoul.Realm == (int)AfterlifeRealm55.Heaven ? "Душа в Раю" : "Душа в Пеклі";
                string lifeTag = " · Життя #" + Mathf.Max(1, focusSoul.LivesLived);
                GUILayout.Label(Loc.Tr(badge + " — " + focusSoul.FullName + " (" + Mathf.FloorToInt(focusSoul.AgeAtDeath) + " р., «" + focusSoul.SettlementName + "»)" + lifeTag), UiStyles.Header);
                string repentStr = focusSoul.BadDeeds > 0
                    ? (focusSoul.Repented67 ? (focusSoul.Female ? " · Розкаялася √" : " · Розкаявся √")
                                            : (focusSoul.Female ? " · Не розкаялася" : " · Не розкаявся"))
                    : "";
                if (focusSoul.Murders68 > 0)
                    repentStr += " · Вбивств: " + focusSoul.Murders68 + " (потрібно " + (focusSoul.Murders68 * 10) + " добрих справ)";
                if (focusSoul.SelfDefenseKills68 > 0)
                    repentStr += " · Самооборона: " + focusSoul.SelfDefenseKills68 + " (пробачено)";
                bool angelsToHeaven = AfterlifeManager55.ShouldGoToHeaven68(focusSoul);
                GUILayout.Label(Loc.Tr("Добрі справи: " + focusSoul.GoodDeeds + " · Гріхи: " + focusSoul.BadDeeds + repentStr + " · " + focusSoul.CauseOfDeath + (inQueue ? (angelsToHeaven ? " · Ангели: у Рай" : " · Ангели: у Пекло") : "")), UiStyles.Small);
                // Stage 67: explicitly display committed sins (especially murders!) right at the Golden Gate!
                if (hasSinsLine)
                {
                    string sinsSummary = "";
                    if (focusSoul.SinLog67 != null && focusSoul.SinLog67.Count > 0)
                    {
                        int fromIdx = Mathf.Max(0, focusSoul.SinLog67.Count - 2);
                        for (int si = focusSoul.SinLog67.Count - 1; si >= fromIdx; si--)
                            sinsSummary += (sinsSummary.Length > 0 ? "; " : "") + focusSoul.SinLog67[si];
                    }
                    else if (!string.IsNullOrEmpty(focusSoul.LastMisdeed)) sinsSummary = focusSoul.LastMisdeed;
                    if (!string.IsNullOrEmpty(sinsSummary))
                        GUILayout.Label(Loc.Tr("Гріхи за життя: " + sinsSummary), UiStyles.Warning);
                }

                if (focusSoul.PendingReincarnation)
                {
                    string waitMsg = focusSoul.AssignedMotherId >= 0 && !string.IsNullOrEmpty(focusSoul.AssignedMotherName)
                        ? "Переродження: у лоні вагітної " + focusSoul.AssignedMotherName + " (народиться при пологах)"
                        : "Переродження: очікує на найближчу вагітність на планеті";
                    GUILayout.Label(Loc.Tr(waitMsg), UiStyles.Header);
                }

                GUILayout.Space(6f);
                GUILayout.BeginHorizontal();
                if (inQueue)
                {
                    if (GUILayout.Button(Loc.Tr("Пропустити в Рай"), UiStyles.ButtonActive, GUILayout.Height(30f)))
                        _mgr.JudgeSoul(focusSoul, true, true);
                    if (GUILayout.Button(Loc.Tr("Відправити в Пекло"), UiStyles.Button, GUILayout.Height(30f)))
                        _mgr.JudgeSoul(focusSoul, false, true);
                }
                else
                {
                    if (focusSoul.Realm == (int)AfterlifeRealm55.Hell && GUILayout.Button(Loc.Tr("Помилувати → Рай"), UiStyles.ButtonActive, GUILayout.Height(30f)))
                        _mgr.ForgiveToHeaven(focusSoul);
                    if (focusSoul.Realm == (int)AfterlifeRealm55.Heaven && GUILayout.Button(Loc.Tr("У Пекло"), UiStyles.Button, GUILayout.Height(30f)))
                        _mgr.BanishToHell(focusSoul);
                    if (GUILayout.Button(Loc.Tr("Воскреснути"), UiStyles.Button, GUILayout.Height(30f)))
                        _mgr.ReturnToEarth(focusSoul, false);
                    if (!focusSoul.PendingReincarnation)
                    {
                        if (GUILayout.Button(Loc.Tr("Переродитись"), UiStyles.ButtonActive, GUILayout.Height(30f)))
                            _mgr.RequestReincarnation(focusSoul);
                    }
                    else
                    {
                        if (GUILayout.Button(Loc.Tr("Скасувати переродж."), UiStyles.Button, GUILayout.Height(30f)))
                            _mgr.CancelReincarnation(focusSoul);
                    }
                    if (focusSoul.Realm == (int)AfterlifeRealm55.Heaven)
                    {
                        if (GUILayout.Button(Loc.Tr("Злитися з Духом (+15)"), UiStyles.Button, GUILayout.Height(30f)))
                            _mgr.UniteSoulWithEntity63(focusSoul);
                    }
                    else if (focusSoul.Realm == (int)AfterlifeRealm55.Hell)
                    {
                        if (GUILayout.Button(Loc.Tr("Злитися з Азазелем (+12)"), UiStyles.Button, GUILayout.Height(30f)))
                            _mgr.UniteSoulWithEntity63(focusSoul);
                    }
                }
                string cardLbl = _dossierOpen ? Loc.Tr("Картка ^") : (Loc.Tr("Картка") + (pastCount > 0 ? " (" + (pastCount + 1) + ")" : ""));
                if (GUILayout.Button(cardLbl, _dossierOpen ? UiStyles.ButtonActive : UiStyles.Button, GUILayout.Width(104f), GUILayout.Height(30f)))
                    _dossierOpen = !_dossierOpen;
                GUILayout.EndHorizontal();
                GUILayout.EndArea();

                // Detailed Soul Biography Dossier Window (left side, closable with ×!)
                if (_dossierOpen) DrawSoulDossier(focusSoul, vh);
                else _dossierRect = Rect.zero;
            }
            else
            {
                _cardRect = _dossierRect = Rect.zero;
                _dossierOpen = false;
            }

            // Bottom hint pill
            var hintRect = new Rect(vw - 810f, vh - 30f, 800f, 24f);
            GUI.Box(hintRect, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(hintRect.x + 10f, hintRect.y + 2f, hintRect.width - 16f, 20f),
                Loc.Tr("ЛКМ: обрати душу · WASD / Shift: рух по острову · ПКМ / Q,E: обертання · Колесо: масштаб · Esc: на Землю"), UiStyles.Small);

            // Collapsible Sidebar Soul List with × Close button, rich readable cards & Face Portraits beside every soul!
            if (!_listOpen) { _panelRect = Rect.zero; return; }
            float pw = 408f, ph = Mathf.Min(vh - 190f, 590f);
            _panelRect = new Rect(vw - pw - 10f, 54f, pw, ph);
            Color prevCol = GUI.color;
            if (!inHeaven) GUI.color = new Color(1f, 0.86f, 0.84f, 1f);
            GUI.Box(_panelRect, GUIContent.none, UiStyles.Panel);
            GUI.color = prevCol;

            // Header row with × close button
            GUI.Label(new Rect(_panelRect.x + 12f, _panelRect.y + 10f, pw - 54f, 24f),
                Loc.Tr(inHeaven ? "Душі у Раю (" + h + ")" : "Грішники у Пеклі (" + d + ")"), UiStyles.Header);
            if (GUI.Button(new Rect(_panelRect.xMax - 34f, _panelRect.y + 8f, 26f, 24f), "×", UiStyles.Button))
            { _listOpen = false; return; }

            GUILayout.BeginArea(new Rect(_panelRect.x + 10f, _panelRect.y + 38f, pw - 20f, ph - 48f));
            // Stage 64 + 68: Only soul fusion buttons (Divine Spirit in Heaven, Azazel in Hell)
            if (inHeaven && h > 0)
            {
                if (GUILayout.Button(Loc.Tr("Злитися з Божественним Духом (до 10 душ)"), UiStyles.ButtonActive, GUILayout.Height(30f)))
                    _mgr.UniteBatchWithEntity63(true, 10);
                GUILayout.Space(4f);
            }
            else if (!inHeaven && d > 0)
            {
                if (GUILayout.Button(Loc.Tr("Віддати душі Азазелю (до 10 душ)"), UiStyles.ButtonActive, GUILayout.Height(30f)))
                    _mgr.UniteBatchWithEntity63(false, 10);
                GUILayout.Space(4f);
            }
            if (inHeaven && q > 0)
                GUILayout.Label(Loc.Tr("У черзі: " + q + (q > AfterlifeManager55.MaxVisibleQueueOnBridge ? " (на мосту видно перші " + AfterlifeManager55.MaxVisibleQueueOnBridge + ")" : "")), UiStyles.Small);

            float scrollViewH = ph - 118f;
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            var all = _mgr.Souls;
            int shown = 0;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var s = all[i];
                if (inHeaven && s.Realm == (int)AfterlifeRealm55.Hell) continue;
                if (!inHeaven && s.Realm != (int)AfterlifeRealm55.Hell) continue;
                float rowH = inHeaven ? 46f : 56f;
                float estY = shown * (rowH + 4f);
                bool visibleRow = estY + rowH + 6f >= _scroll.y && estY <= _scroll.y + scrollViewH + rowH;
                shown++;
                string prefix = s.Realm == (int)AfterlifeRealm55.Queue ? "[Черга] " : (s.PendingReincarnation ? "[Переродж.] " : "");
                string life = s.LivesLived > 1 ? " · Ж#" + s.LivesLived : "";
                bool selected = _mgr.SelectedSoul == s;

                GUILayout.BeginHorizontal();
                var rowRect = GUILayoutUtility.GetRect(pw - 42f, rowH);
                if (GUI.Button(rowRect, GUIContent.none, selected ? UiStyles.ButtonActive : UiStyles.Button))
                {
                    _mgr.SelectedSoul = s;
                    _cardDismissed = false;
                    _mgr.FocusCameraOnSoul(s);
                }
                // Portrait frame
                float ps = rowH - 8f;
                GUI.DrawTexture(new Rect(rowRect.x + 5f, rowRect.y + 4f, ps, ps), PortraitOf(s, visibleRow), ScaleMode.ScaleToFit, true);
                float tx = rowRect.x + ps + 12f, tw = rowRect.width - ps - 18f;
                Color oldC = GUI.color;
                GUI.color = selected ? new Color(0.12f, 0.08f, 0.04f, 1f) : Color.white;
                GUI.Label(new Rect(tx, rowRect.y + 3f, tw, 19f), Loc.Tr(prefix + s.FullName + life), UiStyles.TopInfoSmall);
                GUI.color = selected ? new Color(0.18f, 0.12f, 0.06f, 1f) : new Color(0.84f, 0.87f, 0.92f, 1f);
                GUI.Label(new Rect(tx, rowRect.y + 22f, tw, 18f),
                    Loc.Tr("«" + s.SettlementName + "» · " + Mathf.FloorToInt(s.AgeAtDeath) + " р. · Д:" + s.GoodDeeds + " / Г:" + s.BadDeeds), UiStyles.Small);
                if (!inHeaven)
                {
                    string sinBrief = Loc.Tr((s.SinLog67 != null && s.SinLog67.Count > 0) ? s.SinLog67[s.SinLog67.Count - 1]
                        : (!string.IsNullOrEmpty(s.LastMisdeed) ? s.LastMisdeed : "тяжкі гріхи за життя"));
                    if (sinBrief.Length > 42) sinBrief = sinBrief.Substring(0, 41) + "…";
                    GUI.color = selected ? new Color(0.32f, 0.04f, 0.04f, 1f) : new Color(1f, 0.62f, 0.52f, 1f);
                    GUI.Label(new Rect(tx, rowRect.y + 38f, tw, 16f), Loc.Tr("Гріх: ") + sinBrief, UiStyles.Small);
                }
                GUI.color = oldC;
                GUILayout.EndHorizontal();
                GUILayout.Space(3f);
            }
            if (shown == 0)
                GUILayout.Label(Loc.Tr(inHeaven ? "Поки що жодна душа не прибула до Небесного Саду." : "У Чистилищі наразі немає грішних душ."), UiStyles.Small);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawSoulDossier(AfterlifeSoul55 s, float vh)
        {
            float dw = 390f, dh = Mathf.Min(vh - 210f, 540f);
            _dossierRect = new Rect(10f, 54f, dw, dh);
            GUI.Box(_dossierRect, GUIContent.none, UiStyles.Panel);

            GUI.Label(new Rect(_dossierRect.x + 12f, _dossierRect.y + 10f, dw - 54f, 24f), Loc.Tr("Картка душі"), UiStyles.Header);
            if (GUI.Button(new Rect(_dossierRect.xMax - 34f, _dossierRect.y + 8f, 26f, 24f), "×", UiStyles.Button))
            { _dossierOpen = false; return; }

            GUI.DrawTexture(new Rect(_dossierRect.x + 12f, _dossierRect.y + 40f, 68f, 68f), PortraitOf(s, true), ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(_dossierRect.x + 84f, _dossierRect.y + 40f, dw - 96f, 24f), Loc.Tr(s.FullName), UiStyles.Header);
            GUI.Label(new Rect(_dossierRect.x + 84f, _dossierRect.y + 64f, dw - 96f, 20f),
                Loc.Tr((s.Female ? "Жінка" : "Чоловік") + " · Прожито: " + Mathf.FloorToInt(s.AgeAtDeath) + " р. · Життя #" + Mathf.Max(1, s.LivesLived)), UiStyles.Small);
            GUI.Label(new Rect(_dossierRect.x + 84f, _dossierRect.y + 84f, dw - 96f, 20f),
                Loc.Tr("Поселення: «" + s.SettlementName + "» · День смерті: " + s.DiedDay), UiStyles.Small);

            GUILayout.BeginArea(new Rect(_dossierRect.x + 12f, _dossierRect.y + 112f, dw - 24f, dh - 122f));
            _dossierScroll = GUILayout.BeginScrollView(_dossierScroll, GUILayout.ExpandHeight(true));

            GUILayout.Label(Loc.Tr("Причина смерті: " + (string.IsNullOrEmpty(s.CauseOfDeath) ? "невідомо" : s.CauseOfDeath)), UiStyles.Small);
            string dRep = s.BadDeeds > 0
                ? (s.Repented67 ? (s.Female ? "Розкаялася перед смертю √" : "Розкаявся перед смертю √")
                                : (s.Female ? "Не розкаялася у гріхах" : "Не розкаявся у гріхах"))
                : "Без тяжких гріхів";
            GUILayout.Label(Loc.Tr("Карма: " + s.KarmaScore + " (Добро: " + s.GoodDeeds + " · Гріхи: " + s.BadDeeds + ")"), UiStyles.Header);
            if (s.Murders68 > 0)
                GUILayout.Label(Loc.Tr("Скоєно вбивств: " + s.Murders68 + " (для спокути потрібно " + (s.Murders68 * 10) + " добрих справ)"), UiStyles.Warning);
            if (s.SelfDefenseKills68 > 0)
                GUILayout.Label(Loc.Tr("Самооборона: " + s.SelfDefenseKills68 + " (захист життя — пробачено)"), UiStyles.Small);
            GUILayout.Label(Loc.Tr("Покаяння: " + dRep), s.BadDeeds > 0 && !s.Repented67 ? UiStyles.Warning : UiStyles.Small);
            if (s.SinLog67 != null && s.SinLog67.Count > 0)
            {
                GUILayout.Label(Loc.Tr("Скоєні гріхи та злочини:"), UiStyles.Header);
                for (int k = s.SinLog67.Count - 1; k >= 0; k--)
                    GUILayout.Label(Loc.Tr("• " + s.SinLog67[k]), UiStyles.Warning);
            }
            else if (!string.IsNullOrEmpty(s.LastMisdeed))
                GUILayout.Label(Loc.Tr("Остання провина / злочин: " + s.LastMisdeed), UiStyles.Warning);
            if (s.GoodLog67 != null && s.GoodLog67.Count > 0)
            {
                GUILayout.Label(Loc.Tr("Добрі вчинки:"), UiStyles.Header);
                for (int k = s.GoodLog67.Count - 1; k >= Mathf.Max(0, s.GoodLog67.Count - 5); k--)
                    GUILayout.Label(Loc.Tr("• " + s.GoodLog67[k]), UiStyles.Small);
            }
            else if (!string.IsNullOrEmpty(s.LastGoodDeed))
                GUILayout.Label(Loc.Tr("Остання добра справа: " + s.LastGoodDeed), UiStyles.Small);
            if (!string.IsNullOrEmpty(s.InjuriesSummary)) GUILayout.Label(Loc.Tr("Травми за життя: " + s.InjuriesSummary), UiStyles.Small);
            if (!string.IsNullOrEmpty(s.ProstheticsSummary)) GUILayout.Label(Loc.Tr("Протези: " + s.ProstheticsSummary), UiStyles.Small);

            int pastCount = s.PastLives != null ? s.PastLives.Count : 0;
            GUILayout.Space(8f);
            GUILayout.Label(Loc.Tr("Попередні реінкарнації (" + pastCount + ")"), UiStyles.Header);
            if (pastCount == 0) GUILayout.Label(Loc.Tr("Це перше втілення цієї душі."), UiStyles.Small);
            else
            {
                for (int k = s.PastLives.Count - 1; k >= 0; k--)
                {
                    var pl = s.PastLives[k];
                    if (pl == null) continue;
                    GUILayout.Label(Loc.Tr("Життя #" + pl.LifeNumber + ": " + pl.FullName + " («" + pl.SettlementName + "», " +
                                    Mathf.FloorToInt(pl.AgeAtDeath) + " р., " + pl.AfterlifeRealm + " · Д:" + pl.GoodDeeds + "/П:" + pl.BadDeeds + ")"), UiStyles.Small);
                }
            }

            int hCount = s.LifeHistory != null ? s.LifeHistory.Count : 0;
            GUILayout.Space(8f);
            GUILayout.Label(Loc.Tr("Події земного життя (" + hCount + ")"), UiStyles.Header);
            if (hCount == 0) GUILayout.Label(Loc.Tr("Літопис життя порожній."), UiStyles.Small);
            else
            {
                for (int k = s.LifeHistory.Count - 1; k >= 0; k--)
                    if (!string.IsNullOrEmpty(s.LifeHistory[k])) GUILayout.Label(Loc.Tr("• " + s.LifeHistory[k]), UiStyles.Small);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
