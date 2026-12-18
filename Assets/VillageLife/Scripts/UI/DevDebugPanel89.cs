using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Rocketry;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 89: Private Developer QA / Debug Window (draggable separate floating window).
    /// Strictly locked to the developer's machine (Unity Editor or local %USERPROFILE%\.architect_dev_mode / dev_debug.key),
    /// so regular players in release/WebGL builds can NEVER open or see it.
    /// Hotkey: F12 or Ctrl+Shift+D.
    /// </summary>
    public sealed class DevDebugPanel89 : MonoBehaviour, IUiPanel
    {
        public static DevDebugPanel89 Instance { get; private set; }

        bool _authorized;
        bool _open;
        int _selectedSettlementIdx; // 0 = All Settlements, 1..N = specific settlement
        Rect _winRect = new Rect(60f, 88f, 430f, 560f);
        Vector2 _scroll;
        bool _dragging;
        Vector2 _dragOffset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("DevDebugPanel89");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DevDebugPanel89>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            _authorized = CheckDeveloperAccess();
            if (_authorized) UiBlocker.Register(this);
        }

        void OnDestroy()
        {
            if (_authorized) UiBlocker.Unregister(this);
            if (Instance == this) Instance = null;
        }

        static bool CheckDeveloperAccess()
        {
#if UNITY_EDITOR
            return true;
#elif UNITY_WEBGL
            return false;
#else
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(home) && File.Exists(Path.Combine(home, ".architect_dev_mode")))
                    return true;
                string exeDir = Path.GetDirectoryName(Application.dataPath);
                if (!string.IsNullOrEmpty(exeDir) && File.Exists(Path.Combine(exeDir, "dev_debug.key")))
                    return true;
            }
            catch { }
            return false;
#endif
        }

        public bool ContainsPointer(Vector2 p) => _authorized && _open && _winRect.Contains(p);

        void Update()
        {
            if (!_authorized) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            bool f12 = kb.f12Key.wasPressedThisFrame;
            bool ctrlShiftD = (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed)
                              && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)
                              && kb.dKey.wasPressedThisFrame;
            if (f12 || ctrlShiftD)
            {
                _open = !_open;
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
            }
        }

        List<SettlementData> TargetSettlements(SettlementManager sm)
        {
            var list = new List<SettlementData>();
            if (sm == null) return list;
            var live = new List<SettlementData>();
            foreach (var s in sm.Settlements)
                if (s != null && !s.Erased) live.Add(s);
            if (live.Count == 0) return list;
            if (_selectedSettlementIdx <= 0 || _selectedSettlementIdx > live.Count)
                return live;
            list.Add(live[_selectedSettlementIdx - 1]);
            return list;
        }

        void OnGUI()
        {
            if (!_authorized) return;
            var root = GameRoot.Instance;
            if (root == null) return;

            // Stage 90: Developer-only Headless Turbo overlay (shown while 3D camera is muted for max CPU speed!)
            if (root.Clock != null && root.Clock.IsDevTurbo90)
            {
                DrawDevTurboOverlay90(root);
                return;
            }

            if (!_open) return;

            UiStyles.Ensure();
            UiScale.Apply();
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            _winRect.x = Mathf.Clamp(_winRect.x, 8f, Mathf.Max(8f, vw - _winRect.width - 8f));
            _winRect.y = Mathf.Clamp(_winRect.y, 44f, Mathf.Max(44f, vh - _winRect.height - 8f));

            // Drag handle on title bar
            var titleBar = new Rect(_winRect.x, _winRect.y, _winRect.width - 34f, 34f);
            var ev = Event.current;
            if (ev != null)
            {
                if (ev.type == EventType.MouseDown && ev.button == 0 && titleBar.Contains(ev.mousePosition))
                {
                    _dragging = true;
                    _dragOffset = ev.mousePosition - new Vector2(_winRect.x, _winRect.y);
                    ev.Use();
                }
                else if (ev.type == EventType.MouseDrag && _dragging)
                {
                    _winRect.position = ev.mousePosition - _dragOffset;
                    ev.Use();
                }
                else if (ev.type == EventType.MouseUp && _dragging)
                {
                    _dragging = false;
                    ev.Use();
                }
            }

            GUI.depth = -250;
            GUI.Box(_winRect, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(_winRect.x + 12f, _winRect.y + 7f, _winRect.width - 48f, 24f),
                "DEV DEBUG [F12 / Ctrl+Shift+D]", UiStyles.Header);
            if (UiPanels.DrawCloseButton(new Rect(_winRect.xMax - 28f, _winRect.y + 6f, 22f, 22f)))
            {
                _open = false;
                return;
            }

            var sm = root.SettlementSystem;
            var live = new List<SettlementData>();
            if (sm != null)
                foreach (var s in sm.Settlements)
                    if (s != null && !s.Erased) live.Add(s);

            if (_selectedSettlementIdx > live.Count) _selectedSettlementIdx = 0;

            float x = _winRect.x + 12f;
            float w = _winRect.width - 24f;
            float y = _winRect.y + 38f;

            // Target selector row
            string targetLabel = _selectedSettlementIdx == 0
                ? $"Ціль: Усі поселення ({live.Count})"
                : $"Ціль: {live[_selectedSettlementIdx - 1].Name}";
            if (GUI.Button(new Rect(x, y, w, 26f), targetLabel + "  [змінити]", UiStyles.ButtonActive))
            {
                _selectedSettlementIdx = live.Count > 0 ? (_selectedSettlementIdx + 1) % (live.Count + 1) : 0;
            }
            y += 32f;

            var scrollViewRect = new Rect(x, y, w, _winRect.yMax - y - 10f);
            var contentRect = new Rect(0f, 0f, w - 18f, 710f);
            _scroll = GUI.BeginScrollView(scrollViewRect, _scroll, contentRect);

            float cy = 0f;
            float cw = contentRect.width;
            float half = (cw - 6f) * 0.5f;

            // --- 1. Technologies ---
            GUI.Label(new Rect(0f, cy, cw, 20f), "1. Технології та епохи", UiStyles.Small);
            cy += 22f;
            if (GUI.Button(new Rect(0f, cy, cw, 28f), "Відкрити ВСІ технології", UiStyles.ButtonActive))
                GrantAllTechs(sm, false);
            cy += 32f;
            if (GUI.Button(new Rect(0f, cy, cw, 26f), "Відкрити Космос + Тераформінг + Музику", UiStyles.Button))
                GrantAllTechs(sm, true);
            cy += 34f;

            // --- 2. Resources & Faith ---
            GUI.Label(new Rect(0f, cy, cw, 20f), "2. Ресурси та Віра", UiStyles.Small);
            cy += 22f;
            if (GUI.Button(new Rect(0f, cy, half, 26f), "+1000 Віри", UiStyles.Button))
            {
                if (root.Powers != null)
                {
                    root.Powers.SetFaithCap(God.GodPowers.FaithCapCeiling);
                    root.Powers.SetFaith(Mathf.Min(God.GodPowers.FaithCapCeiling, root.Powers.Faith + 1000f));
                    Notifications.Post("[DEV] +1000 Віри");
                }
            }
            if (GUI.Button(new Rect(half + 6f, cy, half, 26f), "Повний склад (+200)", UiStyles.Button))
                FillStockpiles(sm, false);
            cy += 30f;
            if (GUI.Button(new Rect(0f, cy, cw, 26f), "+50 Позаземних ресурсів (Ti / He-3 / Cryo / Ir)", UiStyles.ButtonActive))
                FillStockpiles(sm, true);
            cy += 34f;

            // --- 3. Buildings & Villagers ---
            GUI.Label(new Rect(0f, cy, cw, 20f), "3. Будівлі та мешканці", UiStyles.Small);
            cy += 22f;
            if (GUI.Button(new Rect(0f, cy, half, 26f), "Добудувати все", UiStyles.Button))
                FinishAllBuildings(sm);
            if (GUI.Button(new Rect(half + 6f, cy, half, 26f), "Космо-апгрейд +1", UiStyles.Button))
                BoostCosmicBuildings(sm);
            cy += 30f;
            if (GUI.Button(new Rect(0f, cy, half, 26f), "+10 дорослих", UiStyles.Button))
                SpawnTenAdults(sm);
            if (GUI.Button(new Rect(half + 6f, cy, half, 26f), "Вилікувати всіх 100%", UiStyles.Button))
                HealAndHappyAll(sm);
            cy += 30f;
            if (GUI.Button(new Rect(0f, cy, cw, 26f), "Тест звичок: 30% курці / випиваки", UiStyles.Button))
                TriggerTestHabits(sm);
            cy += 34f;

            // --- 4. Time, Seasons & Colonies ---
            GUI.Label(new Rect(0f, cy, cw, 20f), "4. Час, сезони та колонії", UiStyles.Small);
            cy += 22f;
            if (GUI.Button(new Rect(0f, cy, half, 26f), "Наступний сезон (+3 дні)", UiStyles.Button))
            {
                if (root.Clock != null)
                {
                    root.Clock.State.TotalMinutes += SimulationTime.MinutesPerDay * SimulationTime.DaysPerSeason;
                    if (World.SeasonSystem.Instance != null) World.SeasonSystem.Instance.SyncImmediately68();
                }
            }
            if (GUI.Button(new Rect(half + 6f, cy, half, 26f), "День / Ніч (12:00 / 00:00)", UiStyles.Button))
            {
                if (root.Clock != null)
                {
                    float h = root.Clock.State.HourOfDay;
                    float deltaH = (h >= 6f && h < 18f) ? (24f - h) : (12f - h + (h >= 18f ? 24f : 0f));
                    root.Clock.State.TotalMinutes += deltaH * 60f;
                }
            }
            cy += 30f;
            if (GUI.Button(new Rect(0f, cy, cw, 26f), "Відкрити вікно колоній «Планети»", UiStyles.ButtonActive))
            {
                if (PlanetaryColonization88.Instance != null)
                    PlanetaryColonization88.Instance.TogglePanel();
            }
            cy += 34f;

            // --- Section 6: Developer-only Headless Turbo ×1000+ (no 3D rendering, real simulation ticks!) ---
            GUI.Label(new Rect(0f, cy, cw, 22f), "6. HEADLESS TURBO ×1000 (реальний ШІ)", UiStyles.Header);
            cy += 22f;
            if (GUI.Button(new Rect(0f, cy, half, 26f), "+10 днів (Турбо)", UiStyles.Button))
                root.Clock?.StartDevTurboSkip90(10f * SimulationTime.MinutesPerDay);
            if (GUI.Button(new Rect(half + 6f, cy, half, 26f), "+30 днів (Турбо)", UiStyles.Button))
                root.Clock?.StartDevTurboSkip90(30f * SimulationTime.MinutesPerDay);
            cy += 30f;
            if (GUI.Button(new Rect(0f, cy, half, 26f), "+100 днів (Турбо)", UiStyles.Button))
                root.Clock?.StartDevTurboSkip90(100f * SimulationTime.MinutesPerDay);
            if (GUI.Button(new Rect(half + 6f, cy, half, 26f), "+400 дн (5хв×1000)", UiStyles.ButtonActive))
                root.Clock?.StartDevTurboSkip90(400f * SimulationTime.MinutesPerDay);

            GUI.EndScrollView();
        }

        static Texture2D _turboBgTex90;
        void DrawDevTurboOverlay90(GameRoot root)
        {
            if (_turboBgTex90 == null)
            {
                _turboBgTex90 = new Texture2D(1, 1);
                _turboBgTex90.SetPixel(0, 0, Color.white);
                _turboBgTex90.Apply();
            }
            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = -1400;
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;

            var old = GUI.color;
            GUI.color = new Color(0.03f, 0.05f, 0.10f, 0.98f);
            GUI.DrawTexture(new Rect(0f, 0f, vw, vh), _turboBgTex90);
            GUI.color = old;

            float pw = 520f, ph = 210f;
            var r = new Rect((vw - pw) * 0.5f, (vh - ph) * 0.5f, pw, ph);
            GUI.Box(r, GUIContent.none, UiStyles.Panel);

            var clk = root.Clock;
            float prog = clk.SkipProgress01;
            int pop = root.SettlementSystem != null ? root.SettlementSystem.TotalPopulation : 0;
            int cities = 0;
            if (root.SettlementSystem != null)
                foreach (var s in root.SettlementSystem.Settlements)
                    if (s != null && !s.Erased && s.Population > 0) cities++;
            float remDays = clk.SkipRemainingMinutes / SimulationTime.MinutesPerDay;

            GUI.Label(new Rect(r.x + 18f, r.y + 16f, pw - 36f, 28f),
                $"DEV HEADLESS TURBO  —  {Mathf.RoundToInt(prog * 100f)}%  (~{Mathf.RoundToInt(clk.EffectiveSpeed)}x)", UiStyles.Title);
            UiStyles.Bar(new Rect(r.x + 18f, r.y + 56f, pw - 36f, 18f), prog, new Color(0.32f, 0.82f, 1f));
            GUI.Label(new Rect(r.x + 18f, r.y + 88f, pw - 36f, 24f),
                $"День: {clk.State.Day}   ·   Рік: {clk.State.Year}   ·   Залишилось: {remDays:0.0} дн.", UiStyles.Header);
            GUI.Label(new Rect(r.x + 18f, r.y + 116f, pw - 36f, 24f),
                $"Населення: {pop}   ·   Поселень: {cities}   (3D-рендер вимкнено для макс. швидкості)", UiStyles.Small);

            if (GUI.Button(new Rect(r.x + (pw - 220f) * 0.5f, r.yMax - 52f, 220f, 36f), "СТОП (показати результат)", UiStyles.ButtonActive))
                clk.CancelSkip();
        }

        void GrantAllTechs(SettlementManager sm, bool spaceAndMusicOnly)
        {
            var targets = TargetSettlements(sm);
            if (targets.Count == 0) { Notifications.Post("[DEV] Немає поселень на планеті."); return; }
            var allIds = (TechId[])Enum.GetValues(typeof(TechId));
            int added = 0;
            foreach (var s in targets)
            {
                if (s.Techs == null) s.Techs = new List<int>();
                for (int i = 0; i < allIds.Length; i++)
                {
                    var id = allIds[i];
                    if (id == TechId.Automobiles) continue;
                    if (spaceAndMusicOnly)
                    {
                        bool keep = id == TechId.Music || id == TechId.Rocketry || id == TechId.InterplanetaryFlight
                                    || id == TechId.AtmosphericEngineering || id == TechId.HydrosphereTerraforming
                                    || id == TechId.BiosphereGenesis || id == TechId.OxygenGenerator
                                    || id == TechId.WaterGenerator || id == TechId.MagnetosphereShield
                                    || id == TechId.ClimateRegulator || id == TechId.SoilBioengineering
                                    || id == TechId.DeepCoreExtractor || id == TechId.SolarNuclearPower
                                    || id == TechId.Modernism || id == TechId.Steelmaking || id == TechId.Batteries;
                        if (!keep) continue;
                    }
                    if (!s.Techs.Contains((int)id)) { s.Techs.Add((int)id); added++; }
                }
                s.Era = TechTree.EraOf(s);
            }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            Notifications.Post($"[DEV] Відкрито технологій: +{added} (поселень: {targets.Count})");
        }

        void FillStockpiles(SettlementManager sm, bool exoticOnly)
        {
            var targets = TargetSettlements(sm);
            if (targets.Count == 0) return;
            foreach (var s in targets)
            {
                if (s.Stock == null) continue;
                var st = s.Stock;
                if (exoticOnly)
                {
                    st.Titanium += 50f;
                    st.Helium3 += 50f;
                    st.CryoCrystals += 50f;
                    st.Iridium += 50f;
                }
                else
                {
                    st.Berries += 200f; st.Fish += 100f; st.Meat += 100f;
                    st.Wood += 200f; st.Stone += 200f;
                    st.Clay += 150f; st.Brick += 150f; st.Sand += 150f;
                    st.Glass += 150f; st.Steel += 150f; st.Concrete += 150f;
                    st.Copper += 100f; st.Iron += 100f; st.Silver += 60f; st.Gold += 60f; st.Nails += 120f;
                    st.Oil += 100f; st.Fuel += 100f; st.Batteries += 80f;
                    st.Tobacco += 80f; st.Cigarettes += 80f; st.Alcohol += 100f;
                    st.Money += 500f;
                }
            }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            Notifications.Post(exoticOnly ? "[DEV] +50 усіх позаземних ресурсів!" : "[DEV] Склади поповнено (+200 усіх ресурсів)!");
        }

        void FinishAllBuildings(SettlementManager sm)
        {
            var targets = TargetSettlements(sm);
            int done = 0;
            foreach (var s in targets)
            {
                if (s.Buildings == null) continue;
                foreach (var b in s.Buildings)
                {
                    if (b == null || !b.UnderConstruction) continue;
                    b.WoodDelivered = b.WoodRequired;
                    b.WorkDone = b.WorkRequired;
                    b.Level = b.TargetLevel;
                    done++;
                }
            }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            Notifications.Post($"[DEV] Добудовано будівель: {done}");
        }

        void BoostCosmicBuildings(SettlementManager sm)
        {
            var targets = TargetSettlements(sm);
            int up = 0;
            foreach (var s in targets)
            {
                if (s.Buildings == null) continue;
                foreach (var b in s.Buildings)
                {
                    if (b == null || !b.Usable || b.UnderConstruction || b.Burned || b.CosmicLevel89 >= 3) continue;
                    b.CosmicLevel89++;
                    up++;
                }
            }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            Notifications.Post($"[DEV] Космічний рівень +1 для {up} будівель!");
        }

        void SpawnTenAdults(SettlementManager sm)
        {
            var targets = TargetSettlements(sm);
            if (targets.Count == 0 || sm == null) return;
            var s = targets[0];
            var sp = SpeciesRegistry.Get(s.SpeciesId);
            int spawned = 0;
            for (int i = 0; i < 10; i++)
            {
                Vector3 dir = World.SphericalMath.RandomNearby(s.Center, 5f / Mathf.Max(50f, sm.World.Data.Radius), new System.Random(Environment.TickCount + i * 31));
                if (sm.CreateHuman(dir, (i & 1) == 0 ? Gender.Male : Gender.Female, sp, out _) != null)
                    spawned++;
            }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            Notifications.Post($"[DEV] Створено жителів біля «{s.Name}»: +{spawned}");
        }

        void HealAndHappyAll(SettlementManager sm)
        {
            var targets = TargetSettlements(sm);
            int n = 0;
            foreach (var s in targets)
            {
                var rt = sm.GetRuntime(s.Id);
                if (rt == null || rt.Residents == null) continue;
                foreach (var v in rt.Residents)
                {
                    if (v == null || !v.Alive) continue;
                    v.Health = 100f;
                    v.Happiness = 100f;
                    v.Sick = false;
                    v.SetNeed(NeedType.Food, 100f);
                    v.SetNeed(NeedType.Water, 100f);
                    v.SetNeed(NeedType.Sleep, 100f);
                    v.SetNeed(NeedType.Rest, 100f);
                    v.SetNeed(NeedType.Social, 100f);
                    n++;
                }
            }
            Notifications.Post($"[DEV] Вилікувано й ощасливлено жителів: {n}");
        }

        void TriggerTestHabits(SettlementManager sm)
        {
            var targets = TargetSettlements(sm);
            int n = 0;
            foreach (var s in targets)
            {
                if (s.Stock != null) { s.Stock.Cigarettes += 50f; s.Stock.Alcohol += 50f; }
                var rt = sm.GetRuntime(s.Id);
                if (rt == null || rt.Residents == null) continue;
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v == null || !v.Alive || v.AgeYears < 18f) continue;
                    if (i % 3 == 0) { v.Smokes74 = true; v.Drinks74 = true; n++; }
                }
            }
            Notifications.Post($"[DEV] Активовано звички куріння/алкоголю для {n} дорослих.");
        }
    }
}
