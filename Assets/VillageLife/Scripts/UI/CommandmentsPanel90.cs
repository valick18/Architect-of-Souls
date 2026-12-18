using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Saving;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 90: Per-Race Divine Commandments Rule Constructor (Заповіді Божі, hotkey O).
    /// Each race (Human + any God-created race from RaceBook) has 10 action axes set to:
    /// Sacred (Heaven) / Neutral / Sin (Hell) — preventing mutually exclusive opposites.
    /// Free to edit; God can reveal the Sacred Tablets with a golden light-pillar VFX!
    /// </summary>
    public sealed class CommandmentsPanel90 : MonoBehaviour, IUiPanel
    {
        public static CommandmentsPanel90 Instance { get; private set; }
        public static bool IsOpen90 => Instance != null && Instance._open;

        bool _open;
        string _selectedSpeciesId = "human";
        Vector2 _scroll;
        Rect _rect;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("CommandmentsPanel90");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<CommandmentsPanel90>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);
        void OnDestroy() { if (Instance == this) Instance = null; }

        public bool ContainsPointer(Vector2 p) => _open && _rect.Contains(p);

        public void Toggle()
        {
            _open = !_open;
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
        }

        void Update()
        {
            if (!GameSession.Live30 || MainMenuPanel.IsBlocking || UniversePanel.Active) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (_open && kb.escapeKey.wasPressedThisFrame) { _open = false; return; }
            if (kb.oKey.wasPressedThisFrame && !InputService.Suspended) Toggle();
        }

        void OnGUI()
        {
            if (!_open || !GameSession.Live30 || MainMenuPanel.IsBlocking || UniversePanel.Active) return;
            if (SaveMenuPanel.Instance != null && SaveMenuPanel.Instance.IsOpen) return;
            var sys = CommandmentsSystem90.Instance;
            if (sys == null) return;

            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = -35;
            float w = UiScale.VirtualWidth, h = UiScale.VirtualHeight;
            float pw = Mathf.Min(860f, w - 36f);
            float ph = Mathf.Min(680f, h - 72f);
            _rect = new Rect((w - pw) * 0.5f, Mathf.Max(48f, (h - ph) * 0.5f), pw, ph);

            GUI.Box(_rect, GUIContent.none, UiStyles.Panel);
            UiStyles.Swatch(new Rect(_rect.x + 2f, _rect.y + 2f, pw - 4f, 44f), new Color(0.09f, 0.13f, 0.23f, 0.99f));
            UiStyles.Swatch(new Rect(_rect.x + 2f, _rect.y + 46f, pw - 4f, 2f), new Color(0.92f, 0.74f, 0.30f, 0.92f));

            float x0 = _rect.x + 16f;
            float innerW = pw - 32f;
            GUI.Label(new Rect(x0, _rect.y + 10f, innerW - 90f, 28f),
                Loc.T("Заповіді Божі — Конструктор законів раси (Рай та Пекло)",
                      "Divine Commandments — Per-Race Law Constructor (Heaven & Hell)"),
                UiStyles.Title);
            if (UiPanels.DrawCloseButton(new Rect(_rect.xMax - 36f, _rect.y + 11f, 24f, 24f)))
            {
                _open = false;
                return;
            }

            // 1. Race / Species selector row (Human + all God-created races from RaceBook)
            var races = new List<SpeciesDefinition>();
            foreach (var sp in SpeciesRegistry.Species)
                if (sp != null) races.Add(sp);
            if (races.Count == 0) return;

            SpeciesDefinition activeRace = null;
            for (int i = 0; i < races.Count; i++)
                if (races[i].Id == _selectedSpeciesId) { activeRace = races[i]; break; }
            if (activeRace == null) { activeRace = races[0]; _selectedSpeciesId = activeRace.Id; }

            float y = _rect.y + 56f;
            float bx = x0;
            for (int i = 0; i < races.Count && i < 6; i++)
            {
                var sp = races[i];
                int cnt = sys.ActiveRuleCount(sp.Id);
                string lbl = $"{sp.DisplayName} ({cnt})";
                float bw = Mathf.Clamp(UiStyles.Measure(UiStyles.Button, lbl).x + 20f, 105f, 180f);
                if (bx + bw > _rect.xMax - 190f) break;
                if (GUI.Button(new Rect(bx, y, bw, 30f), lbl, sp.Id == activeRace.Id ? UiStyles.ButtonActive : UiStyles.Button))
                {
                    _selectedSpeciesId = sp.Id;
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                }
                bx += bw + 6f;
            }

            // Prominent "Reveal Tablets" golden button (free!)
            Rect proclaimR = new Rect(_rect.xMax - 186f, y, 170f, 30f);
            UiStyles.Swatch(proclaimR, new Color(0.86f, 0.66f, 0.22f, 0.95f));
            if (GUI.Button(new Rect(proclaimR.x + 1.5f, proclaimR.y + 1.5f, proclaimR.width - 3f, proclaimR.height - 3f),
                Loc.T("✦ Явити Скрижалі", "✦ Reveal Tablets"), UiStyles.ButtonActive))
            {
                sys.ProclaimTablets90(activeRace.Id);
            }
            y += 38f;

            // Info line
            int activeCnt = sys.ActiveRuleCount(activeRace.Id);
            GUI.Label(new Rect(x0, y, innerW, 22f),
                Loc.T($"Раса «{activeRace.DisplayName}»: активних правил {activeCnt}/{CommandmentsSystem90.AxisCount} (безкоштовно). " +
                      $"Взаємовиключні правила заборонені · ~12% можуть стати таємними єретиками.",
                      $"Race «{activeRace.DisplayName}»: {activeCnt}/{CommandmentsSystem90.AxisCount} active rules (free). " +
                      $"Mutually exclusive rules prevented · ~12% may become secret heretics."),
                UiStyles.Small);
            y += 26f;

            // 2. Scrollable 10-Axis Rule Constructor
            float listH = _rect.yMax - y - 14f;
            float cardH = 82f;
            float contentH = CommandmentsSystem90.Axes.Length * (cardH + 8f) + 6f;
            Rect viewR = new Rect(x0, y, innerW, listH);
            Rect contentR = new Rect(0f, 0f, innerW - 18f, Mathf.Max(listH, contentH));
            _scroll = GUI.BeginScrollView(viewR, _scroll, contentR);

            for (int i = 0; i < CommandmentsSystem90.Axes.Length; i++)
            {
                var ax = CommandmentsSystem90.Axes[i];
                var stance = sys.GetStance(activeRace.Id, ax.Axis);
                Rect cr = new Rect(0f, i * (cardH + 8f), contentR.width, cardH);

                Color border = stance == RuleStance90.Sacred ? new Color(0.94f, 0.78f, 0.30f, 0.95f)
                             : stance == RuleStance90.Sin ? new Color(0.88f, 0.30f, 0.24f, 0.95f)
                             : new Color(0.28f, 0.36f, 0.48f, 0.65f);
                UiStyles.Swatch(cr, border);
                UiStyles.Swatch(new Rect(cr.x + 1.5f, cr.y + 1.5f, cr.width - 3f, cr.height - 3f),
                    stance == RuleStance90.Sacred ? new Color(0.16f, 0.19f, 0.14f, 0.98f)
                    : stance == RuleStance90.Sin ? new Color(0.19f, 0.11f, 0.13f, 0.98f)
                    : new Color(0.08f, 0.11f, 0.19f, 0.98f));

                // Title & active stance effect
                string stanceTag = stance == RuleStance90.Sacred
                    ? $"✦ {Loc.T(ax.SacredUk, ax.SacredEn)}"
                    : stance == RuleStance90.Sin
                        ? $"× {Loc.T(ax.SinUk, ax.SinEn)}"
                        : Loc.T("Нейтрально", "Neutral");

                string effText = stance == RuleStance90.Sacred
                    ? Loc.T(ax.SacredEffUk, ax.SacredEffEn)
                    : stance == RuleStance90.Sin
                        ? Loc.T(ax.SinEffUk, ax.SinEffEn)
                        : Loc.T("Вільний вибір жителів (не впливає на Суд)", "Free choice (does not affect Afterlife Judgment)");

                GUI.Label(new Rect(cr.x + 12f, cr.y + 6f, cr.width - 24f, 22f),
                    $"{Loc.T(ax.TitleUk, ax.TitleEn)}  —  {stanceTag}", UiStyles.Header);
                GUI.Label(new Rect(cr.x + 12f, cr.y + 28f, cr.width - 24f, 20f),
                    effText, UiStyles.Small);

                // 3 mutually exclusive stance buttons: [Sacred (Heaven)] [Neutral] [Sin (Hell)]
                float btnY = cr.y + 50f;
                float btnW = (cr.width - 36f) / 3f;

                if (GUI.Button(new Rect(cr.x + 12f, btnY, btnW, 25f),
                    $"✦ {Loc.T(ax.SacredUk, ax.SacredEn)}",
                    stance == RuleStance90.Sacred ? UiStyles.ButtonActive : UiStyles.Button))
                {
                    sys.SetStance(activeRace.Id, ax.Axis, RuleStance90.Sacred);
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                }

                if (GUI.Button(new Rect(cr.x + 18f + btnW, btnY, btnW, 25f),
                    Loc.T("Нейтрально", "Neutral"),
                    stance == RuleStance90.Neutral ? UiStyles.ButtonActive : UiStyles.Button))
                {
                    sys.SetStance(activeRace.Id, ax.Axis, RuleStance90.Neutral);
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                }

                if (GUI.Button(new Rect(cr.x + 24f + btnW * 2f, btnY, btnW, 25f),
                    $"× {Loc.T(ax.SinUk, ax.SinEn)}",
                    stance == RuleStance90.Sin ? UiStyles.ButtonActive : UiStyles.Button))
                {
                    sys.SetStance(activeRace.Id, ax.Axis, RuleStance90.Sin);
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                }
            }
            GUI.EndScrollView();
        }
    }
}
