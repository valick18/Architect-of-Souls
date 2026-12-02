using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Possession;
using VillageLife.UI;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 78 (from real itch.io analytics insight: 0% external players discovered Possession!):
    /// - Prominent one-click "Possess Villager" ("Вселитись") quick button at bottom-right above HUD.
    /// - Clean, dismissible 3-step Starter Quest Card for new players:
    ///   1) Create a Man & Woman -> 2) Build the first House -> 3) Try Villager Possession!
    /// </summary>
    public sealed class Onboarding78 : MonoBehaviour
    {
        public static Onboarding78 Instance { get; private set; }
        const string PrefDismissed = "VL_StarterQuestDone78";

        bool _dismissed;
        bool _everPossessed;
        GUIStyle _cardStyle, _titleStyle, _stepStyle, _doneStyle, _btnStyle, _closeStyle;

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

        void Update()
        {
            if (!_everPossessed && PossessionController.Instance != null && PossessionController.Instance.IsActive)
                _everPossessed = true;
        }

        void EnsureStyles()
        {
            if (_cardStyle != null) return;
            var bg = new Texture2D(1, 1); bg.SetPixel(0, 0, new Color(0.08f, 0.10f, 0.16f, 0.86f)); bg.Apply();
            var btnBg = new Texture2D(1, 1); btnBg.SetPixel(0, 0, new Color(0.76f, 0.52f, 0.14f, 0.94f)); btnBg.Apply();
            var btnHov = new Texture2D(1, 1); btnHov.SetPixel(0, 0, new Color(0.90f, 0.64f, 0.18f, 0.98f)); btnHov.Apply();

            _cardStyle = new GUIStyle(GUI.skin.box) { normal = { background = bg }, padding = new RectOffset(12, 12, 10, 10) };
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.86f, 0.44f) } };
            _stepStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.90f, 0.93f, 0.98f) } };
            _doneStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true, normal = { textColor = new Color(0.36f, 0.88f, 0.54f) } };
            _btnStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { background = btnBg, textColor = Color.white },
                hover = { background = btnHov, textColor = Color.white }
            };
            _closeStyle = new GUIStyle(GUI.skin.button) { fontSize = 11, alignment = TextAnchor.MiddleCenter };
        }

        void OnGUI()
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || !VillageLife.Saving.GameSession.Live30) return;
            if (PossessionController.Instance != null && PossessionController.Instance.IsActive) return;
            if (VillageLife.Afterlife.AfterlifeManager55.Instance != null && VillageLife.Afterlife.AfterlifeManager55.Instance.ViewingRealm != 0) return;
            if (VillageLife.Rocketry.SpaceProgram74.IsViewingMoon) return;

            EnsureStyles();

            int pop = root.SettlementSystem.TotalPopulation;
            bool step1 = pop >= 2;
            bool step2 = HasAnyHouse(root.SettlementSystem);
            bool step3 = _everPossessed;

            // Stage 81: removed bottom-right "Possess Villager" button per user request

            // 2) Clean 3-step Starter Quest Card (auto-hides once all 3 steps are done or dismissed)
            if (_dismissed) return;
            if (step1 && step2 && step3)
            {
                _dismissed = true;
                PlayerPrefs.SetInt(PrefDismissed, 1);
                PlayerPrefs.Save();
                return;
            }

            float cw = 268f, ch = 122f;
            var card = new Rect(16f, 84f, cw, ch);
            GUI.Box(card, GUIContent.none, _cardStyle);
            GUI.Label(new Rect(card.x + 12f, card.y + 8f, cw - 42f, 20f), Loc.T("Перші кроки Творця", "Creator's First Steps"), _titleStyle);
            if (GUI.Button(new Rect(card.x + cw - 28f, card.y + 6f, 22f, 20f), "x", _closeStyle))
            {
                _dismissed = true;
                PlayerPrefs.SetInt(PrefDismissed, 1);
                PlayerPrefs.Save();
            }

            GUI.Label(new Rect(card.x + 12f, card.y + 32f, cw - 24f, 24f),
                (step1 ? "[v] " : "[ ] ") + Loc.T("1. Створи чоловіка й жінку", "1. Create a Man & Woman"), step1 ? _doneStyle : _stepStyle);
            GUI.Label(new Rect(card.x + 12f, card.y + 58f, cw - 24f, 24f),
                (step2 ? "[v] " : "[ ] ") + Loc.T("2. Дочекайся першого дому", "2. Build your first House"), step2 ? _doneStyle : _stepStyle);
            GUI.Label(new Rect(card.x + 12f, card.y + 84f, cw - 24f, 26f),
                (step3 ? "[v] " : "[ ] ") + Loc.T("3. Спробуй Вселення (кнопка справа)", "3. Try Villager Possession (button right)"), step3 ? _doneStyle : _stepStyle);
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
