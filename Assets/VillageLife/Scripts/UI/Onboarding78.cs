using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Possession;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 78 + 83: Interactive 4-step Creator's First Steps card for new players.
    /// Styled with UiStyles divine glassmorphic panels; clicking the active step selects
    /// the right power (Auto Man/Woman pairs, Rain/Forest miracle) or immediately enters
    /// 3rd-person Villager Possession!
    /// </summary>
    public sealed class Onboarding78 : MonoBehaviour
    {
        public static Onboarding78 Instance { get; private set; }
        const string PrefDismissed = "VL_StarterQuestDone83";

        bool _dismissed;
        bool _miracleUsed83;
        bool _everPossessed;
        bool _hookedPowers83;
        GUIStyle _stepStyle, _doneStyle, _actBtnStyle, _closeStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("Onboarding78");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<Onboarding78>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _dismissed = PlayerPrefs.GetInt(PrefDismissed, 0) != 0;
        }

        void OnDestroy()
        {
            var root = GameRoot.Instance;
            if (_hookedPowers83 && root != null && root.Powers != null)
                root.Powers.PowerApplied -= OnPowerApplied83;
        }

        void OnPowerApplied83(GodPower p, Vector3 dir, bool ok)
        {
            if (!ok) return;
            if (p != GodPower.CreateMan && p != GodPower.CreateWoman)
                _miracleUsed83 = true;
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (!_hookedPowers83 && root != null && root.Powers != null)
            {
                root.Powers.PowerApplied += OnPowerApplied83;
                _hookedPowers83 = true;
            }
            if (!_everPossessed && PossessionController.Instance != null && PossessionController.Instance.IsActive)
                _everPossessed = true;
        }

        void EnsureStyles()
        {
            UiStyles.Ensure();
            if (_stepStyle != null) return;
            _stepStyle = new GUIStyle(UiStyles.Small) { fontSize = 12, wordWrap = true, alignment = TextAnchor.MiddleLeft };
            _stepStyle.normal.textColor = new Color(0.92f, 0.95f, 0.99f);
            _doneStyle = new GUIStyle(_stepStyle);
            _doneStyle.normal.textColor = new Color(0.38f, 0.90f, 0.56f);
            _actBtnStyle = new GUIStyle(UiStyles.ButtonActive) { fontSize = 12, padding = new RectOffset(8, 8, 3, 3) };
            _closeStyle = new GUIStyle(UiStyles.Button) { fontSize = 11, padding = new RectOffset(2, 2, 1, 1) };
        }

        void OnGUI()
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || !VillageLife.Saving.GameSession.Live30) return;
            if (MainMenuPanel.IsBlocking) return;
            if (PossessionController.Instance != null && PossessionController.Instance.IsActive) return;
            if (VillageLife.Afterlife.AfterlifeManager55.Instance != null && VillageLife.Afterlife.AfterlifeManager55.Instance.ViewingRealm != 0) return;
            if (VillageLife.Rocketry.SpaceProgram74.IsViewingMoon) return;

            if (_dismissed) return;
            EnsureStyles();

            int pop = root.SettlementSystem.TotalPopulation;
            bool step1 = pop >= 2;
            bool step2 = HasAnyHouse(root.SettlementSystem);
            bool step3 = _miracleUsed83;
            bool step4 = _everPossessed;

            if (step1 && step2 && step3 && step4)
            {
                _dismissed = true;
                PlayerPrefs.SetInt(PrefDismissed, 1);
                PlayerPrefs.Save();
                if (root.Powers != null) root.Powers.AddFaith(25f);
                Notifications.Post(Loc.T("Перші кроки Творця завершено! +25 Віри!", "Creator's First Steps complete! +25 Faith!"));
                return;
            }

            UiScale.Apply();
            float cw = 296f, ch = 202f;
            float cx = UiPanels.IsHidden("settlements") ? 14f : 326f;
            var card = new Rect(cx, 60f, cw, ch);
            GUI.Box(card, GUIContent.none, UiStyles.Panel);

            GUI.Label(new Rect(card.x + 12f, card.y + 8f, cw - 46f, 28f),
                Loc.T("Перші кроки Творця", "Creator's First Steps"), UiStyles.Header);
            if (UiPanels.DrawCloseButton(new Rect(card.x + cw - 28f, card.y + 8f, 22f, 22f)))
            {
                _dismissed = true;
                PlayerPrefs.SetInt(PrefDismissed, 1);
                PlayerPrefs.Save();
                return;
            }

            float y = card.y + 39f;
            GUI.Label(new Rect(card.x + 12f, y, cw - 24f, 22f),
                (step1 ? "✓ " : "1. ") + Loc.T("Створи пару людей (Авто)", "Create a Man & Woman (Auto)"), step1 ? _doneStyle : _stepStyle);
            y += 24f;
            GUI.Label(new Rect(card.x + 12f, y, cw - 24f, 22f),
                (step2 ? "✓ " : "2. ") + Loc.T("Дочекайся першого дому", "Watch them build the first Hut"), step2 ? _doneStyle : _stepStyle);
            y += 24f;
            GUI.Label(new Rect(card.x + 12f, y, cw - 24f, 22f),
                (step3 ? "✓ " : "3. ") + Loc.T("Сотвори чудо (Дощ / Ліс / Дар)", "Cast a Miracle (Rain / Forest / Gift)"), step3 ? _doneStyle : _stepStyle);
            y += 24f;
            GUI.Label(new Rect(card.x + 12f, y, cw - 24f, 22f),
                (step4 ? "✓ " : "4. ") + Loc.T("Вселися в жителя (вид від 3-ї особи)", "Possess a Villager (3rd-person view)"), step4 ? _doneStyle : _stepStyle);

            // Interactive one-click action button for the current active step
            Rect actRect = new Rect(card.x + 12f, card.y + ch - 38f, cw - 24f, 28f);
            if (!step1)
            {
                if (GUI.Button(actRect, Loc.T("Обрати: Авто-пари (Чол → Жін)", "Select: Auto Pairs (Man → Woman)"), _actBtnStyle))
                {
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    GodPowers.AutoSpawnPairs83 = true;
                    GodPowers.ResetAutoPairOrder83();
                    if (root.Interaction != null && root.Interaction.ActivePower != GodPower.CreateMan)
                        root.Interaction.TogglePower(GodPower.CreateMan);
                }
            }
            else if (!step2)
            {
                if (GUI.Button(actRect, Loc.T("Прискорити час (4×) / Фокус", "Focus Village & Speed 4×"), _actBtnStyle))
                {
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    if (root.SettlementSystem.Settlements.Count > 0 && root.CameraRig != null)
                        root.CameraRig.FocusOn(root.SettlementSystem.Settlements[0].Center, root.CameraRig.SettlementAltitude);
                    if (root.Clock != null && root.Clock.State.SpeedIndex < 3)
                        root.Clock.State.SetSpeedIndex(3);
                }
            }
            else if (!step3)
            {
                if (GUI.Button(actRect, Loc.T("Обрати чудо: Дощ", "Select Miracle: Rain"), _actBtnStyle))
                {
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    if (root.Interaction != null && root.Interaction.ActivePower != GodPower.Rain)
                        root.Interaction.TogglePower(GodPower.Rain);
                }
            }
            else if (!step4)
            {
                var target = PickVillagerToPossess(root);
                GUI.enabled = target != null && PossessionController.Instance != null;
                if (GUI.Button(actRect, Loc.T("Вселитися в жителя зараз!", "Possess a Villager Now!"), _actBtnStyle) && target != null)
                {
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                    PossessionController.Instance.Enter(target);
                }
                GUI.enabled = true;
            }
        }

        static bool HasAnyHouse(Settlements.SettlementManager sm)
        {
            var list = sm.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Buildings == null) continue;
                for (int b = 0; b < s.Buildings.Count; b++)
                    if (s.Buildings[b] != null && !s.Buildings[b].UnderConstruction && s.Buildings[b].Type == BuildingType.Hut) return true;
            }
            return false;
        }

        static VillagerData PickVillagerToPossess(GameRoot root)
        {
            var list = root.SettlementSystem.Villagers;
            VillagerData fallback = null;
            for (int i = 0; i < list.Count; i++)
            {
                var v = list[i];
                if (v == null || !v.Alive || v.Carried) continue;
                if (fallback == null) fallback = v;
                if (v.AgeYears >= 16f) return v;
            }
            return fallback;
        }
    }
}
