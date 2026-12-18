using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.Rocketry;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 90: Spaceport Mission Control Window.
    /// Opened when clicking a built Spaceport on the Home Planet. Lets God choose a target Moon (1..N)
    /// or landable Solar System planet, pick specific villagers (or auto-select volunteers), and launch:
    /// - Colonist Expedition (real villagers depart &amp; land in a 3D Landing Module!)
    /// - Cargo Rocket (food &amp; construction materials)
    /// - Animal &amp; Bird Ark (at 75%+ terraforming)
    /// Also displays mined interplanetary exotic minerals (Titanium, Helium-3, Cryo-crystals, Iridium).
    /// </summary>
    public sealed class SpaceportMissionPanel90 : MonoBehaviour, IUiPanel
    {
        public static SpaceportMissionPanel90 Instance { get; private set; }
        public static bool IsOpen90 => Instance != null && Instance._open;

        bool _open;
        int _portSettlementId = -1;
        int _selectedTargetIdx = -1;
        int _autoCount = 4;
        readonly HashSet<int> _pickedVillagers = new HashSet<int>();
        Vector2 _targetScroll, _villagerScroll;
        Rect _rect;
        string _statusMsg;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("SpaceportMissionPanel90");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<SpaceportMissionPanel90>();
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

        public void OpenForSettlement90(int settlementId)
        {
            _portSettlementId = settlementId;
            _open = true;
            _statusMsg = null;
            _pickedVillagers.Clear();
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
        }

        void Update()
        {
            if (_open && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                _open = false;
        }

        void OnGUI()
        {
            if (!_open || !GameSession.Live30 || MainMenuPanel.IsBlocking || UniversePanel.Active) return;
            if (SaveMenuPanel.Instance != null && SaveMenuPanel.Instance.IsOpen) return;
            var mp = MultiPlanetManager90.Instance;
            var root = GameRoot.Instance;
            if (mp == null || root == null || root.SettlementSystem == null) return;

            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = -36;
            float w = UiScale.VirtualWidth, h = UiScale.VirtualHeight;
            float pw = Mathf.Min(860f, w - 36f);
            float ph = Mathf.Min(640f, h - 72f);
            _rect = new Rect((w - pw) * 0.5f, Mathf.Max(50f, (h - ph) * 0.5f), pw, ph);

            GUI.Box(_rect, GUIContent.none, UiStyles.Panel);
            UiStyles.Swatch(new Rect(_rect.x + 2f, _rect.y + 2f, pw - 4f, 44f), new Color(0.08f, 0.13f, 0.24f, 0.99f));
            UiStyles.Swatch(new Rect(_rect.x + 2f, _rect.y + 46f, pw - 4f, 2f), new Color(0.35f, 0.76f, 0.98f, 0.90f));

            float x0 = _rect.x + 16f;
            float innerW = pw - 32f;
            GUI.Label(new Rect(x0, _rect.y + 10f, innerW - 60f, 28f),
                Loc.T("Космодром — Керування міжпланетними місіями", "Spaceport — Interplanetary Mission Control"), UiStyles.Title);
            if (UiPanels.DrawCloseButton(new Rect(_rect.xMax - 36f, _rect.y + 11f, 24f, 24f))) { _open = false; return; }

            // Exotic minerals delivered from colonies + spendable permanent futuristic upgrades!
            float y = _rect.y + 54f;
            GUI.Label(new Rect(x0, y, innerW, 20f),
                Loc.T($"Позаземні ресурси колоній:  Титан {mp.GlobalTitanium90:0}  ·  Гелій-3 {mp.GlobalHelium3_90:0}  ·  Кріо-кристали {mp.GlobalCryo90:0}  ·  Іридій {mp.GlobalIridium90:0}",
                      $"Colony Exotic Minerals:  Titanium {mp.GlobalTitanium90:0}  ·  Helium-3 {mp.GlobalHelium3_90:0}  ·  Cryo-crystals {mp.GlobalCryo90:0}  ·  Iridium {mp.GlobalIridium90:0}"),
                UiStyles.Small);
            y += 22f;
            float upW = (innerW - 18f) * 0.25f;
            string tLbl = mp.UpgradeTitanium90 ? Loc.T("✓ Титан +35% праці", "✓ Titanium +35% Work") : Loc.T("Титан (30): +35% праці", "Titanium (30): +35% Work");
            string hLbl = mp.UpgradeHelium3_90 ? Loc.T("✓ Гелій-3 +50% тераф.", "✓ He-3 +50% Terra") : Loc.T("Гелій-3 (30): +50% тераф.", "He-3 (30): +50% Terra");
            string cLbl = mp.UpgradeCryo90 ? Loc.T("✓ Кріо +45% науки", "✓ Cryo +45% Sci") : Loc.T("Кріо (30): +45% науки", "Cryo (30): +45% Sci");
            string iLbl = mp.UpgradeIridium90 ? Loc.T("✓ Іридій +40% руди", "✓ Iridium +40% Ore") : Loc.T("Іридій (30): +40% руди", "Iridium (30): +40% Ore");
            if (GUI.Button(new Rect(x0, y, upW, 24f), tLbl, mp.UpgradeTitanium90 ? UiStyles.ButtonActive : UiStyles.Button)) mp.PurchaseExoticUpgrade90(ExoticMineral90.Titanium, out _statusMsg);
            if (GUI.Button(new Rect(x0 + (upW + 6f), y, upW, 24f), hLbl, mp.UpgradeHelium3_90 ? UiStyles.ButtonActive : UiStyles.Button)) mp.PurchaseExoticUpgrade90(ExoticMineral90.Helium3, out _statusMsg);
            if (GUI.Button(new Rect(x0 + (upW + 6f) * 2f, y, upW, 24f), cLbl, mp.UpgradeCryo90 ? UiStyles.ButtonActive : UiStyles.Button)) mp.PurchaseExoticUpgrade90(ExoticMineral90.CryoCrystals, out _statusMsg);
            if (GUI.Button(new Rect(x0 + (upW + 6f) * 3f, y, upW, 24f), iLbl, mp.UpgradeIridium90 ? UiStyles.ButtonActive : UiStyles.Button)) mp.PurchaseExoticUpgrade90(ExoticMineral90.Iridium, out _statusMsg);
            y += 30f;

            var targets = mp.GetColonizableTargets90();
            if (targets.Count == 0)
            {
                GUI.Label(new Rect(x0, y + 20f, innerW, 30f), Loc.T("Немає придатних для посадки тіл у цій системі.", "No landable worlds in this system."), UiStyles.Header);
                return;
            }
            MultiPlanetManager90.PlanetRecord90 activeTarget = null;
            for (int i = 0; i < targets.Count; i++)
                if (targets[i].PlanetIndex == _selectedTargetIdx) { activeTarget = targets[i]; break; }
            if (activeTarget == null) { activeTarget = targets[0]; _selectedTargetIdx = activeTarget.PlanetIndex; }

            // Split layout: Left column = Targets (Moons + Planets), Right column = Optional Villager Picker
            float colW = (innerW - 14f) * 0.5f;
            float listH = _rect.yMax - y - 134f;

            GUI.Label(new Rect(x0, y, colW, 22f), Loc.T("1. Цільова планета / супутник:", "1. Target Moon or Planet:"), UiStyles.Header);
            GUI.Label(new Rect(x0 + colW + 14f, y, colW, 22f),
                Loc.T($"2. Колоністи (обрано {_pickedVillagers.Count} · або авто {_autoCount}):", $"2. Colonists (picked {_pickedVillagers.Count} · or auto {_autoCount}):"), UiStyles.Header);
            y += 24f;

            // Left: Targets scroll
            Rect tView = new Rect(x0, y, colW, listH);
            Rect tCont = new Rect(0f, 0f, colW - 18f, Mathf.Max(listH, targets.Count * 58f + 6f));
            _targetScroll = GUI.BeginScrollView(tView, _targetScroll, tCont);
            for (int i = 0; i < targets.Count; i++)
            {
                var tr = targets[i];
                bool sel = tr.PlanetIndex == activeTarget.PlanetIndex;
                Rect r = new Rect(0f, i * 58f, tCont.width, 52f);
                string icon = MultiPlanetManager90.IsMoonIndex90(tr.PlanetIndex) ? "·" : "✦";
                int pct = Mathf.RoundToInt(tr.Terraforming01 * 100f);
                string mName = MultiPlanetManager90.MineralName90(MultiPlanetManager90.MineralForBody90(tr.PlanetIndex));
                string lbl = $"{icon} {tr.PlanetName}  ({pct}% · {mName})\n" +
                             (tr.PendingColonists.Count > 0 ? Loc.T($"Летять: {tr.PendingColonists.Count}", $"En route: {tr.PendingColonists.Count}")
                              : tr.Colonized ? Loc.T($"Колонія: {tr.CachedPopulation} мешк.", $"Colony: {tr.CachedPopulation} pop")
                              : Loc.T("Неосвоєна", "Uncolonized"));
                if (GUI.Button(r, lbl, sel ? UiStyles.ButtonActive : UiStyles.Button))
                {
                    _selectedTargetIdx = tr.PlanetIndex;
                    _statusMsg = null;
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                }
            }
            GUI.EndScrollView();

            // Right: Optional Specific Villagers picker from the Spaceport's city
            var portCity = root.SettlementSystem.GetSettlement(_portSettlementId);
            if (portCity == null && root.SettlementSystem.Settlements.Count > 0) portCity = root.SettlementSystem.Settlements[0];
            var adults = new List<VillagerData>();
            if (portCity != null)
            {
                foreach (var v in root.SettlementSystem.Villagers)
                {
                    if (v == null || !v.Alive || v.SettlementId != portCity.Id || v.Possessed || v.Carried) continue;
                    var spDef = SpeciesRegistry.Get(v.SpeciesId);
                    if (spDef.StageOf(v.AgeYears) >= LifeStage.Adult) adults.Add(v);
                }
            }

            Rect vView = new Rect(x0 + colW + 14f, y, colW, listH);
            Rect vCont = new Rect(0f, 0f, colW - 18f, Mathf.Max(listH, adults.Count * 30f + 6f));
            _villagerScroll = GUI.BeginScrollView(vView, _villagerScroll, vCont);
            for (int i = 0; i < adults.Count; i++)
            {
                var v = adults[i];
                bool picked = _pickedVillagers.Contains(v.Id);
                string gMark = v.Gender == Gender.Female ? "♀" : "♂";
                string lbl = (picked ? "✓ " : "○ ") + $"{gMark} {v.FullName} ({v.AgeYears:0}р)";
                if (GUI.Button(new Rect(0f, i * 30f, vCont.width, 26f), lbl, picked ? UiStyles.ButtonActive : UiStyles.Button))
                {
                    if (picked) _pickedVillagers.Remove(v.Id); else _pickedVillagers.Add(v.Id);
                    AudioManager.Play2D(AudioManager.Sfx.UiClick);
                }
            }
            GUI.EndScrollView();

            // Bottom Action Bar
            float by = _rect.yMax - 102f;
            if (!string.IsNullOrEmpty(_statusMsg))
                GUI.Label(new Rect(x0, by - 22f, innerW, 20f), _statusMsg, UiStyles.Small);

            // Auto-count toggle (2 / 4 / 6) when no specific villagers picked
            if (_pickedVillagers.Count == 0)
            {
                GUI.Label(new Rect(x0, by, 145f, 26f), Loc.T("Авто-екіпаж:", "Auto crew:"), UiStyles.Small);
                int[] counts = { 2, 4, 6 };
                for (int i = 0; i < 3; i++)
                    if (GUI.Button(new Rect(x0 + 148f + i * 48f, by, 44f, 24f), counts[i].ToString(), _autoCount == counts[i] ? UiStyles.ButtonActive : UiStyles.Button))
                        _autoCount = counts[i];
            }
            else if (GUI.Button(new Rect(x0, by, 180f, 24f), Loc.T("Скинути вибір жителів", "Clear picked villagers"), UiStyles.Button))
            {
                _pickedVillagers.Clear();
            }

            // Return Colonists Home button (when viewing from an off-world colony Spaceport!)
            if (!mp.IsOnHomePlanet)
            {
                if (GUI.Button(new Rect(_rect.xMax - 420f, by, 206f, 26f), Loc.T("← Повернути 2 додому", "← Return 2 Home"), UiStyles.ButtonActive))
                    mp.ReturnColonistsHome90(2, out _statusMsg);
            }

            // Travel straight to target button
            if (GUI.Button(new Rect(_rect.xMax - 206f, by, 190f, 26f), Loc.T("Перейти на планету →", "Travel to World →"), UiStyles.Button))
            {
                _open = false;
                mp.SwitchToPlanet(activeTarget.PlanetIndex);
                return;
            }

            float actY = by + 34f;
            float actW = (innerW - 24f) / 4f;

            // Mission 1: Colonists Rocket
            string colLbl = _pickedVillagers.Count > 0
                ? Loc.T($"Обрані ({_pickedVillagers.Count})", $"Picked ({_pickedVillagers.Count})")
                : Loc.T($"Колоністи ({_autoCount})", $"Colonists ({_autoCount})");
            if (GUI.Button(new Rect(x0, actY, actW, 38f), colLbl, UiStyles.ButtonActive))
            {
                var ids = _pickedVillagers.Count > 0 ? new List<int>(_pickedVillagers) : null;
                if (mp.LaunchColonistMission90(activeTarget.PlanetIndex, _autoCount, ids, out _statusMsg, portCity))
                    _pickedVillagers.Clear();
            }

            // Mission 2: Unmanned Probe / Rover
            string probeLbl = activeTarget.Probed90
                ? Loc.T("✓ Зонд на планеті", "✓ Probe Deployed")
                : Loc.T("Безпілотний зонд", "Unmanned Rover");
            if (GUI.Button(new Rect(x0 + actW + 8f, actY, actW, 38f), probeLbl, activeTarget.Probed90 ? UiStyles.ButtonActive : UiStyles.Button))
                mp.LaunchUnmannedProbe90(activeTarget.PlanetIndex, out _statusMsg);

            // Mission 3: Cargo Rocket
            if (GUI.Button(new Rect(x0 + (actW + 8f) * 2f, actY, actW, 38f), Loc.T("Вантаж (їжа+мат.)", "Cargo Rocket"), UiStyles.Button))
                mp.LaunchCargoRocket90(activeTarget.PlanetIndex, out _statusMsg);

            // Mission 4: Animal & Bird Ark (unlocked at 75%+ terraforming)
            bool arkReady = activeTarget.Terraforming01 >= 0.75f;
            string arkLbl = arkReady
                ? Loc.T("Ковчег фауни", "Animal & Bird Ark")
                : Loc.T($"Ковчег ({Mathf.RoundToInt(activeTarget.Terraforming01 * 100f)}%/75%)",
                        $"Ark ({Mathf.RoundToInt(activeTarget.Terraforming01 * 100f)}%/75%)");
            if (GUI.Button(new Rect(x0 + (actW + 8f) * 3f, actY, actW, 38f), arkLbl, arkReady ? UiStyles.ButtonActive : UiStyles.Button))
                mp.LaunchArkRocket90(activeTarget.PlanetIndex, true, out _statusMsg);
        }
    }
}
