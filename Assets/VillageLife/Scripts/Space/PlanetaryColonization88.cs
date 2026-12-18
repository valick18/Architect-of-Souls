using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using VillageLife.Audio;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.World;

namespace VillageLife.Rocketry
{
    /// <summary>
    /// Stage 88: Interplanetary Colonization &amp; 4-Stage Visual Terraforming of sibling planets
    /// in the active Solar System (Universe30.SystemPlanets).
    /// Stages: 0..24% Barren/Ice/Volcanic + Dome -> 25..49% Atmosphere Towers + Blue Sky + Clouds
    /// -> 50..79% Hydrosphere Lake + Green Terrain -> 80..100% Full Biosphere Forest + Open City (dome lifted!).
    /// </summary>
    public sealed class PlanetaryColonization88 : MonoBehaviour, IUiPanel
    {
        public static PlanetaryColonization88 Instance { get; private set; }
        public static bool IsViewingColony => Instance != null && Instance._viewing;

        static readonly Vector3 ColonyOrigin = new Vector3(0f, -24000f, 0f);

        [Serializable]
        public sealed class ColonyState
        {
            public int PlanetIndex;
            public bool Colonized;
            public float Terra01; // 0..1
            public int Population;
            public int ExtractorLevel = 1; // 1..3
            public float StoredResource;
            // Stage 90: Named villagers & fauna transferred from the home planet once terraformed >= 80%
            public List<string> NamedColonists = new List<string>();
            public List<string> SentAnimals = new List<string>();
        }

        [Serializable]
        sealed class SaveBundle
        {
            public int SystemSeed;
            public List<ColonyState> Colonies = new List<ColonyState>();
        }

        readonly Dictionary<int, ColonyState> _states = new Dictionary<int, ColonyState>();
        bool _panelOpen;
        bool _viewing;
        int _activePlanetIdx = -1;
        int _loadedSeed = -1;

        // 3D colony scene objects
        GameObject _sceneRoot;
        MeshRenderer _groundMr, _domeMr, _skyMr;
        GameObject _atmoGroup, _waterGroup, _forestGroup, _openCityGroup;
        GameObject _extractorGroup, _extractorLv2, _extractorLv3;
        GameObject _oxyGenGroup89, _waterGenGroup89, _magShieldGroup89, _climateMirrorGroup89;
        Transform _extractorSpinner;
        MeshRenderer _extractorCoreMr;
        // Stage 89: Home-planet visual cargo shuttle arriving on delivery
        GameObject _shuttleGo89;
        Vector3 _shuttleStart89, _shuttleEnd89, _shuttleUp89;
        float _shuttleT89 = -1f;
        float _cosmicBuffTimer89;
        readonly List<Transform> _cloudTrs = new List<Transform>();
        readonly List<Transform> _colonistTrs = new List<Transform>();
        readonly List<Vector3> _colonistTargets = new List<Vector3>();
        readonly List<Transform> _faunaTrs90 = new List<Transform>();
        readonly List<Vector3> _faunaTargets90 = new List<Vector3>();
        GameObject _faunaGroup90;

        // Orbit camera state while visiting a colonized planet
        float _camYaw = 28f, _camPitch = 28f, _camDist = 34f;
        Vector3 _savedCamPos;
        Quaternion _savedCamRot;
        Color _savedBg;
        CameraClearFlags _savedClear;

        Rect _hudRect, _listRect;
        float _tickTimer, _deliveryTimer, _autoUpgradeTimer;

        public enum ExoticResource { Titanium, Helium3, CryoCrystals, Iridium }

        public static ExoticResource ResourceForPlanet(Universe30.PlanetKind kind)
        {
            switch (kind)
            {
                case Universe30.PlanetKind.Molten: return ExoticResource.Iridium;
                case Universe30.PlanetKind.GasGiant: return ExoticResource.Helium3;
                case Universe30.PlanetKind.IceGiant:
                case Universe30.PlanetKind.Tundra: return ExoticResource.CryoCrystals;
                default: return ExoticResource.Titanium;
            }
        }

        public static string ResourceName(ExoticResource r)
        {
            switch (r)
            {
                case ExoticResource.Titanium: return Loc.T("Титан", "Titanium");
                case ExoticResource.Helium3: return Loc.T("Гелій-3", "Helium-3");
                case ExoticResource.CryoCrystals: return Loc.T("Кріо-кристали", "Cryo-Crystals");
                default: return Loc.T("Іридій", "Iridium");
            }
        }

        public static Color ResourceColor(ExoticResource r)
        {
            switch (r)
            {
                case ExoticResource.Titanium: return new Color(0.68f, 0.84f, 0.98f);
                case ExoticResource.Helium3: return new Color(0.76f, 0.42f, 1.0f);
                case ExoticResource.CryoCrystals: return new Color(0.26f, 0.92f, 1.0f);
                default: return new Color(1.0f, 0.50f, 0.16f);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("PlanetaryColonization88");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PlanetaryColonization88>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            UiBlocker.Register(this);
        }

        void OnDestroy()
        {
            UiBlocker.Unregister(this);
            if (Instance == this) Instance = null;
        }

        public bool ContainsPointer(Vector2 p)
        {
            if (_viewing && _hudRect.Contains(p)) return true;
            if (_panelOpen && _listRect.Contains(p)) return true;
            return false;
        }

        public bool IsUnlocked()
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return false;
            foreach (var s in root.SettlementSystem.Settlements)
                if (!s.Erased && TechTree.Has(s, TechId.InterplanetaryFlight)) return true;
            return ColonizedCount > 0;
        }

        public bool HasAnyTech(TechId id)
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return false;
            foreach (var s in root.SettlementSystem.Settlements)
                if (!s.Erased && TechTree.Has(s, id)) return true;
            return false;
        }

        public int ColonizedCount
        {
            get
            {
                EnsureLoaded();
                int c = 0;
                foreach (var kv in _states) if (kv.Value.Colonized) c++;
                return c;
            }
        }

        public int TotalSiblingPlanets => Mathf.Max(0, Universe30.SystemPlanets.Count - 1);

        public void TogglePanel()
        {
            // Stage 90: redirected to the real Planetary System Map (UniversePanel) + MultiPlanetManager90!
            _panelOpen = false;
            UniversePanel.Instance?.OpenInGamePlanetaryMap90();
        }

        void EnsureLoaded()
        {
            int seed = Universe30.SystemSeed;
            if (seed == _loadedSeed && _states.Count > 0) return;
            _loadedSeed = seed;
            _states.Clear();
            string key = "VL_PlanetColonies88_" + seed;
            string json = SaveSystem.TryReadMirror75(key);
            if (string.IsNullOrEmpty(json)) json = PlayerPrefs.GetString(key, "");
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var b = JsonUtility.FromJson<SaveBundle>(json);
                    if (b != null && b.Colonies != null)
                        for (int i = 0; i < b.Colonies.Count; i++)
                            _states[b.Colonies[i].PlanetIndex] = b.Colonies[i];
                }
                catch { }
            }
        }

        void Persist()
        {
            int seed = Universe30.SystemSeed;
            var b = new SaveBundle { SystemSeed = seed };
            foreach (var kv in _states) b.Colonies.Add(kv.Value);
            string json = JsonUtility.ToJson(b);
            string key = "VL_PlanetColonies88_" + seed;
            PlayerPrefs.SetString(key, json);
            PlayerPrefs.Save();
            SaveSystem.FlushWebGLPersistence75(key, json);
        }

        ColonyState GetState(int idx)
        {
            EnsureLoaded();
            if (!_states.TryGetValue(idx, out var st))
            {
                st = new ColonyState { PlanetIndex = idx, Colonized = false, Terra01 = 0f, Population = 0 };
                _states[idx] = st;
            }
            return st;
        }

        float MaxTerraAllowed()
        {
            if (HasAnyTech(TechId.BiosphereGenesis)) return 1.00f;
            if (HasAnyTech(TechId.HydrosphereTerraforming)) return 0.80f;
            if (HasAnyTech(TechId.AtmosphericEngineering)) return 0.50f;
            return 0.25f;
        }

        void TryColonize(int planetIdx)
        {
            var root = GameRoot.Instance;
            if (root == null || root.Powers == null) return;
            var st = GetState(planetIdx);
            if (st.Colonized) return;
            const float cost = 40f;
            if (root.Powers.Faith < cost)
            {
                Notifications.Post(Loc.T("Потрібно 40 Віри для запуску міжпланетної експедиції!", "Need 40 Faith to launch an interplanetary expedition!"));
                return;
            }
            root.Powers.SetFaith(root.Powers.Faith - cost);
            st.Colonized = true;
            st.Population = 6;
            st.Terra01 = 0.05f;
            st.ExtractorLevel = 1;
            st.StoredResource = 4f;
            Persist();
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            string pName = planetIdx < Universe30.SystemPlanets.Count ? Universe30.SystemPlanets[planetIdx].Name : "Planet";
            var res = planetIdx < Universe30.SystemPlanets.Count ? ResourceForPlanet(Universe30.SystemPlanets[planetIdx].Kind) : ExoticResource.Titanium;
            Notifications.Post(Loc.T($"Колонію засновано на планеті «{pName}»! Почато видобуток: {ResourceName(res)}.",
                                     $"Colony founded on «{pName}»! Mining started: {ResourceName(res)}."));
        }

        void TryTransferHomeVillager90(int planetIdx)
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return;
            var st = GetState(planetIdx);
            if (!st.Colonized || st.Terra01 < 0.80f)
            {
                Notifications.Post(Loc.T("Переселення жителів відкривається після 80% тераформінгу (Біосфера)!", "Villager relocation unlocks at 80%+ terraforming (Biosphere)!"));
                return;
            }
            Villagers.VillagerData chosen = null;
            SettlementRuntime homeRt = null;
            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Erased || s.Population <= 4) continue;
                var rt = root.SettlementSystem.GetRuntime(s.Id);
                if (rt == null) continue;
                foreach (var v in rt.Residents)
                {
                    if (v != null && v.Alive && v.AgeYears >= 16f && !v.Possessed && !v.Carried && v.CampaignId == 0)
                    {
                        chosen = v; homeRt = rt; break;
                    }
                }
                if (chosen != null) break;
            }
            if (chosen == null || homeRt == null)
            {
                Notifications.Post(Loc.T("Немає вільного дорослого жителя для переселення (потрібно місто з >4 людьми).", "No eligible adult villager to relocate (need a settlement with >4 people)."));
                return;
            }
            string fullName = chosen.FullName;
            chosen.Alive = false; // departed to colony!
            if (st.NamedColonists == null) st.NamedColonists = new List<string>();
            st.NamedColonists.Add(fullName);
            st.Population++;
            Persist();
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            string pName = planetIdx < Universe30.SystemPlanets.Count ? Universe30.SystemPlanets[planetIdx].Name : "Planet";
            Notifications.Post(Loc.T($"Житель {fullName} переселився з рідної планети на «{pName}»!",
                                     $"Villager {fullName} relocated from home planet to «{pName}»!"));
        }

        void TryTransferHomeAnimal90(int planetIdx)
        {
            var root = GameRoot.Instance;
            var st = GetState(planetIdx);
            if (!st.Colonized || st.Terra01 < 0.80f)
            {
                Notifications.Post(Loc.T("Заселення фауни відкривається після 80% тераформінгу (Біосфера)!", "Fauna seeding unlocks at 80%+ terraforming (Biosphere)!"));
                return;
            }
            string[] species = { "Олень", "Корова", "Вівця", "Кінь", "Пес" };
            string kind = species[(st.SentAnimals != null ? st.SentAnimals.Count : 0) % species.Length];
            if (st.SentAnimals == null) st.SentAnimals = new List<string>();
            if (st.SentAnimals.Count >= 12)
            {
                Notifications.Post(Loc.T("На планеті вже достатньо заселених тварин (12/12)!", "Planet already has a thriving fauna population (12/12)!"));
                return;
            }
            st.SentAnimals.Add(kind);
            Persist();
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            if (_viewing && _activePlanetIdx == planetIdx) RebuildColonyFauna90(st);
            string pName = planetIdx < Universe30.SystemPlanets.Count ? Universe30.SystemPlanets[planetIdx].Name : "Planet";
            Notifications.Post(Loc.T($"Фауну ({kind}) доставлено на тераформовану планету «{pName}»!",
                                     $"Fauna ({kind}) introduced to terraformed planet «{pName}»!"));
        }

        void RebuildColonyFauna90(ColonyState st)
        {
            if (_sceneRoot == null) return;
            if (_faunaGroup90 != null) Destroy(_faunaGroup90);
            _faunaTrs90.Clear();
            _faunaTargets90.Clear();
            int count = st != null && st.SentAnimals != null ? st.SentAnimals.Count : 0;
            if (count <= 0) return;
            _faunaGroup90 = new GameObject("ColonyFauna90");
            _faunaGroup90.transform.SetParent(_sceneRoot.transform, false);
            var coatA = MaterialFactory.GetLit(new Color(0.62f, 0.44f, 0.28f), 0.1f, 0f);
            var coatB = MaterialFactory.GetLit(new Color(0.92f, 0.90f, 0.84f), 0.1f, 0f);
            for (int i = 0; i < count; i++)
            {
                var an = new GameObject("Fauna_" + i).transform;
                an.SetParent(_faunaGroup90.transform, false);
                float a = i * 1.15f;
                an.localPosition = new Vector3(Mathf.Cos(a) * 11f, 0f, Mathf.Sin(a) * 11f);
                var mat = (i % 2 == 0) ? coatA : coatB;
                PrimitiveFactory.Create("Body", PrimitiveType.Capsule, an, new Vector3(0f, 0.55f, 0f), new Vector3(0.55f, 0.65f, 0.95f), mat);
                PrimitiveFactory.Create("Head", PrimitiveType.Sphere, an, new Vector3(0f, 0.85f, 0.55f), new Vector3(0.38f, 0.36f, 0.42f), mat);
                _faunaTrs90.Add(an);
                _faunaTargets90.Add(an.localPosition);
            }
        }

        void TryUpgradeExtractor(int planetIdx)
        {
            var root = GameRoot.Instance;
            if (root == null || root.Powers == null) return;
            var st = GetState(planetIdx);
            if (!st.Colonized) return;
            if (st.ExtractorLevel < 1) st.ExtractorLevel = 1;
            if (st.ExtractorLevel >= 3)
            {
                Notifications.Post(Loc.T("Екстрактор вже на максимальному 3-му рівні!", "Extractor is already at max level 3!"));
                return;
            }
            const float cost = 35f;
            if (root.Powers.Faith < cost)
            {
                Notifications.Post(Loc.T("Потрібно 35 Віри для покращення екстрактора!", "Need 35 Faith to upgrade the extractor!"));
                return;
            }
            root.Powers.SetFaith(root.Powers.Faith - cost);
            st.ExtractorLevel++;
            Persist();
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            if (_viewing && _activePlanetIdx == planetIdx) RefreshSceneVisuals();
            Notifications.Post(Loc.T($"Екстрактор покращено до рівня {st.ExtractorLevel}!", $"Extractor upgraded to level {st.ExtractorLevel}!"));
        }

        public bool DeliverCargoToHome(int singlePlanetIdx = -1, bool silent = false)
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return false;
            EnsureLoaded();
            var targets = new List<SettlementData>();
            foreach (var s in root.SettlementSystem.Settlements)
                if (s != null && !s.Erased && s.Stock != null) targets.Add(s);
            if (targets.Count == 0)
            {
                if (!silent) Notifications.Post(Loc.T("На рідній планеті немає поселень для прийому вантажу.", "No settlements on the home planet to receive cargo."));
                return false;
            }

            float dTi = 0f, dHe = 0f, dCr = 0f, dIr = 0f;
            foreach (var kv in _states)
            {
                if (singlePlanetIdx >= 0 && kv.Key != singlePlanetIdx) continue;
                var st = kv.Value;
                if (!st.Colonized || st.StoredResource < 1f) continue;
                if (kv.Key < 0 || kv.Key >= Universe30.SystemPlanets.Count) continue;
                float amt = Mathf.Floor(st.StoredResource);
                st.StoredResource -= amt;
                var res = ResourceForPlanet(Universe30.SystemPlanets[kv.Key].Kind);
                if (res == ExoticResource.Titanium) dTi += amt;
                else if (res == ExoticResource.Helium3) dHe += amt;
                else if (res == ExoticResource.CryoCrystals) dCr += amt;
                else dIr += amt;
            }

            float total = dTi + dHe + dCr + dIr;
            if (total < 1f)
            {
                if (!silent) Notifications.Post(Loc.T("На колоніях ще немає накопиченого вантажу.", "No mined cargo ready on colonies yet."));
                return false;
            }

            // Deliver full cargo to each active settlement's stockpile (split evenly, minimum 1 to capital)
            float share = 1f / targets.Count;
            for (int i = 0; i < targets.Count; i++)
            {
                var sp = targets[i].Stock;
                sp.Titanium += dTi * share;
                sp.Helium3 += dHe * share;
                sp.CryoCrystals += dCr * share;
                sp.Iridium += dIr * share;
            }
            Persist();
            if (!silent) AudioManager.Play2D(AudioManager.Sfx.Chime);
            SpawnCargoShuttle89(targets[0]);
            var parts = new List<string>();
            if (dTi >= 1f) parts.Add($"{ResourceName(ExoticResource.Titanium)} +{dTi:0}");
            if (dHe >= 1f) parts.Add($"{ResourceName(ExoticResource.Helium3)} +{dHe:0}");
            if (dCr >= 1f) parts.Add($"{ResourceName(ExoticResource.CryoCrystals)} +{dCr:0}");
            if (dIr >= 1f) parts.Add($"{ResourceName(ExoticResource.Iridium)} +{dIr:0}");
            Notifications.Post(Loc.T("Космічний вантаж доставлено на рідну планету: ", "Space cargo delivered to home planet: ") + string.Join(", ", parts));
            return true;
        }

        void TryAutoUpgradeHomeBuildings()
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return;
            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Erased || s.Stock == null || s.Buildings == null) continue;
                VillageLife.Buildings.BuildingData best = null;
                int lowestCosmic = 3;
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b == null || !b.Usable || b.UnderConstruction || b.Burned) continue;
                    if (b.CosmicLevel89 >= 3) continue;
                    if (b.CosmicLevel89 < lowestCosmic)
                    {
                        lowestCosmic = b.CosmicLevel89;
                        best = b;
                    }
                }
                if (best != null && VillageLife.Buildings.BuildingData.TrySpendCosmic89(s.Stock, best.CosmicLevel89 + 1))
                {
                    best.CosmicLevel89++;
                    Notifications.Post(Loc.T(
                        $"«{s.Name}»: мешканці виконали космічний апгрейд «{best.Name}» до рів. +{best.CosmicLevel89}!",
                        $"«{s.Name}»: citizens completed cosmic upgrade of «{best.Name}» to Lv +{best.CosmicLevel89}!"));
                }
            }
        }

        void TryBoostTerraform(int planetIdx)
        {
            var root = GameRoot.Instance;
            if (root == null || root.Powers == null) return;
            var st = GetState(planetIdx);
            if (!st.Colonized) return;
            float cap = MaxTerraAllowed();
            if (st.Terra01 >= cap - 0.001f)
            {
                string nextTech = cap < 0.50f ? Loc.T("«Генератор атмосфери»", "Atmospheric Engineering")
                                : cap < 0.80f ? Loc.T("«Гідросферний тераформинг»", "Hydrosphere Terraforming")
                                : Loc.T("«Біосферне заселення»", "Biosphere Genesis");
                Notifications.Post(Loc.T("Дослідіть технологію " + nextTech + " для наступного етапу тераформингу!", "Research " + nextTech + " to unlock the next terraforming stage!"));
                return;
            }
            const float cost = 30f;
            if (root.Powers.Faith < cost)
            {
                Notifications.Post(Loc.T("Потрібно 30 Віри для прискорення тераформингу!", "Need 30 Faith to accelerate terraforming!"));
                return;
            }
            root.Powers.SetFaith(root.Powers.Faith - cost);
            float terraMul = 1f + (HasAnyTech(TechId.WaterGenerator) ? 0.30f : 0f)
                                + (HasAnyTech(TechId.ClimateRegulator) ? 0.40f : 0f)
                                + (HasAnyTech(TechId.SoilBioengineering) ? 0.30f : 0f);
            int popCap = 60 + (HasAnyTech(TechId.OxygenGenerator) ? 20 : 0) + (HasAnyTech(TechId.MagnetosphereShield) ? 20 : 0);
            st.Terra01 = Mathf.Min(cap, st.Terra01 + 0.20f * terraMul);
            st.Population = Mathf.Min(popCap, st.Population + (HasAnyTech(TechId.OxygenGenerator) ? 6 : 4));
            Persist();
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            if (_viewing && _activePlanetIdx == planetIdx) RefreshSceneVisuals();
        }

        public void EnterColonyView(int planetIdx)
        {
            // Stage 90: NEVER open the fake y=-24000 diorama; switch to the real full-scale 3D planet instead!
            _panelOpen = false;
            _viewing = false;
            VillageLife.Rocketry.MultiPlanetManager90.Instance?.SwitchToPlanet(planetIdx);
            return;
        }

        void UnusedOldEnterColonyView88(int planetIdx)
        {
            var root = GameRoot.Instance;
            if (root == null || root.CameraRig == null) return;
            if (SpaceProgram74.IsViewingMoon && SpaceProgram74.Instance != null)
                SpaceProgram74.Instance.ToggleMoonView();
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife && VillageLife.Afterlife.AfterlifeManager55.Instance != null)
                VillageLife.Afterlife.AfterlifeManager55.Instance.EnterRealm(0);

            _activePlanetIdx = planetIdx;
            _panelOpen = false;
            if (!_viewing)
            {
                var cam = root.CameraRig.Cam;
                _savedCamPos = cam.transform.position;
                _savedCamRot = cam.transform.rotation;
                _savedBg = cam.backgroundColor;
                _savedClear = cam.clearFlags;
                root.CameraRig.enabled = false;
                _viewing = true;
            }
            BuildColonyScene();
            RefreshSceneVisuals();
            AudioManager.Play2D(AudioManager.Sfx.Whoosh);
        }

        public void ExitColonyView()
        {
            if (!_viewing) return;
            _viewing = false;
            var root = GameRoot.Instance;
            if (root != null && root.CameraRig != null)
            {
                var cam = root.CameraRig.Cam;
                cam.transform.SetPositionAndRotation(_savedCamPos, _savedCamRot);
                cam.backgroundColor = _savedBg;
                cam.clearFlags = _savedClear;
                root.CameraRig.enabled = true;
            }
            if (_sceneRoot != null) _sceneRoot.SetActive(false);
        }

        void BuildColonyScene()
        {
            if (_sceneRoot != null) { _sceneRoot.SetActive(true); return; }
            _sceneRoot = new GameObject("PlanetColony3D_88");
            _sceneRoot.transform.position = ColonyOrigin;

            // Ground terrain disc
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = "ColonyGround";
            g.transform.SetParent(_sceneRoot.transform, false);
            g.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            g.transform.localScale = new Vector3(56f, 1f, 56f);
            _groundMr = g.GetComponent<MeshRenderer>();

            // Protective translucent geodesic dome (shown until 80% Biosphere!)
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "HabitatDome";
            dome.transform.SetParent(_sceneRoot.transform, false);
            dome.transform.localPosition = new Vector3(0f, 0.2f, 0f);
            dome.transform.localScale = new Vector3(17f, 12f, 17f);
            Destroy(dome.GetComponent<Collider>());
            _domeMr = dome.GetComponent<MeshRenderer>();
            var dMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            dMat.SetFloat("_Surface", 1f);
            dMat.color = new Color(0.55f, 0.85f, 1f, 0.20f);
            dMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            dMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            dMat.SetInt("_ZWrite", 0);
            dMat.renderQueue = 3000;
            _domeMr.sharedMaterial = dMat;

            // Central Colony Habitat Hub + Rocket Pad
            var hub = AssetLibrary.WorkshopEra53(4).Spawn("ColonyHub", _sceneRoot.transform, new Vector3(0f, 0f, -2.5f), Quaternion.identity, Vector3.one * 0.9f);
            AssetLibrary.Spaceport88().Spawn("ColonyPad", _sceneRoot.transform, new Vector3(-13f, 0f, -8f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 0.65f);

            // Stage 89: 3D Planetary Resource Extractor Rig (drills & refines exotic planetary minerals)
            _extractorGroup = new GameObject("ResourceExtractor89");
            _extractorGroup.transform.SetParent(_sceneRoot.transform, false);
            _extractorGroup.transform.localPosition = new Vector3(9.5f, 0f, -7.8f);
            var rigDark = MaterialFactory.GetLit(new Color(0.24f, 0.28f, 0.34f), 0.55f, 0f);
            var rigSteel = MaterialFactory.GetLit(new Color(0.68f, 0.72f, 0.78f), 0.65f, 0f);
            PrimitiveFactory.Create("BasePad", PrimitiveType.Cylinder, _extractorGroup.transform, new Vector3(0f, 0.25f, 0f), new Vector3(5.2f, 0.25f, 5.2f), rigDark);
            PrimitiveFactory.Create("DrillShaft", PrimitiveType.Cylinder, _extractorGroup.transform, new Vector3(0f, 2.6f, 0f), new Vector3(0.95f, 2.6f, 0.95f), rigSteel);
            for (int leg = 0; leg < 3; leg++)
            {
                float la = leg * Mathf.PI * 2f / 3f;
                var legGo = PrimitiveFactory.Create("Leg" + leg, PrimitiveType.Cube, _extractorGroup.transform,
                    new Vector3(Mathf.Cos(la) * 1.6f, 2.1f, Mathf.Sin(la) * 1.6f), new Vector3(0.36f, 4.4f, 0.36f), rigDark);
                legGo.transform.localRotation = Quaternion.Euler(Mathf.Sin(la) * 18f, 0f, -Mathf.Cos(la) * 18f);
            }
            var coreGo = PrimitiveFactory.Create("EnergyCore", PrimitiveType.Sphere, _extractorGroup.transform, new Vector3(0f, 5.4f, 0f), new Vector3(1.5f, 1.8f, 1.5f),
                MaterialFactory.GetLit(new Color(0.4f, 0.9f, 1f), 0.3f, 2.2f));
            _extractorCoreMr = coreGo.GetComponent<MeshRenderer>();
            var spinGo = new GameObject("ExtractorRotor");
            spinGo.transform.SetParent(_extractorGroup.transform, false);
            spinGo.transform.localPosition = new Vector3(0f, 3.6f, 0f);
            _extractorSpinner = spinGo.transform;
            for (int b = 0; b < 4; b++)
            {
                float ba = b * Mathf.PI * 0.5f;
                PrimitiveFactory.Create("Fin" + b, PrimitiveType.Cube, _extractorSpinner,
                    new Vector3(Mathf.Cos(ba) * 1.8f, 0f, Mathf.Sin(ba) * 1.8f), new Vector3(1.1f, 0.28f, 0.45f), rigSteel);
            }
            _extractorLv2 = new GameObject("ExtractorLv2");
            _extractorLv2.transform.SetParent(_extractorGroup.transform, false);
            PrimitiveFactory.Create("TankA", PrimitiveType.Cylinder, _extractorLv2.transform, new Vector3(-2.6f, 1.4f, 0.8f), new Vector3(1.2f, 1.4f, 1.2f), rigSteel);
            PrimitiveFactory.Create("TankB", PrimitiveType.Cylinder, _extractorLv2.transform, new Vector3(2.6f, 1.4f, 0.8f), new Vector3(1.2f, 1.4f, 1.2f), rigSteel);
            _extractorLv3 = new GameObject("ExtractorLv3");
            _extractorLv3.transform.SetParent(_extractorGroup.transform, false);
            PrimitiveFactory.Create("TopBeacon", PrimitiveType.Cylinder, _extractorLv3.transform, new Vector3(0f, 7.6f, 0f), new Vector3(0.28f, 2.2f, 0.28f),
                MaterialFactory.GetLit(new Color(1f, 0.85f, 0.3f), 0.2f, 2.5f));

            // Stage 89: Dedicated 3D Tech Generators (Oxygen, Water, Magnetosphere Shield, Climate Mirror)
            _oxyGenGroup89 = new GameObject("OxygenGenerator89");
            _oxyGenGroup89.transform.SetParent(_sceneRoot.transform, false);
            _oxyGenGroup89.transform.localPosition = new Vector3(-7.5f, 0f, -10.5f);
            var oxyGreen = MaterialFactory.GetLit(new Color(0.24f, 0.94f, 0.56f), 0.25f, 2.0f);
            PrimitiveFactory.Create("OxyBase", PrimitiveType.Cylinder, _oxyGenGroup89.transform, new Vector3(0f, 0.4f, 0f), new Vector3(3.8f, 0.4f, 3.8f), rigDark);
            for (int k = 0; k < 3; k++)
            {
                float ka = k * Mathf.PI * 2f / 3f;
                PrimitiveFactory.Create("OxyTube" + k, PrimitiveType.Cylinder, _oxyGenGroup89.transform,
                    new Vector3(Mathf.Cos(ka) * 1.05f, 2.2f, Mathf.Sin(ka) * 1.05f), new Vector3(0.65f, 1.8f, 0.65f), oxyGreen);
            }

            _waterGenGroup89 = new GameObject("WaterGenerator89");
            _waterGenGroup89.transform.SetParent(_sceneRoot.transform, false);
            _waterGenGroup89.transform.localPosition = new Vector3(12.8f, 0f, 0.8f);
            var waterBlue = MaterialFactory.GetLit(new Color(0.22f, 0.74f, 1.0f), 0.45f, 1.8f);
            PrimitiveFactory.Create("WatBase", PrimitiveType.Cylinder, _waterGenGroup89.transform, new Vector3(0f, 0.5f, 0f), new Vector3(3.6f, 0.5f, 3.6f), rigSteel);
            PrimitiveFactory.Create("WatTower", PrimitiveType.Cylinder, _waterGenGroup89.transform, new Vector3(0f, 3.2f, 0f), new Vector3(1.1f, 2.7f, 1.1f), waterBlue);
            PrimitiveFactory.Create("WatDish", PrimitiveType.Cylinder, _waterGenGroup89.transform, new Vector3(0f, 6.0f, 0f), new Vector3(3.2f, 0.2f, 3.2f), rigSteel);

            _magShieldGroup89 = new GameObject("MagnetosphereShield89");
            _magShieldGroup89.transform.SetParent(_sceneRoot.transform, false);
            _magShieldGroup89.transform.localPosition = new Vector3(0f, 13.5f, 0f);
            var magViolet = MaterialFactory.GetLit(new Color(0.62f, 0.45f, 1.0f), 0.3f, 2.4f);
            for (int k = 0; k < 8; k++)
            {
                float ka = k * Mathf.PI * 2f / 8f;
                var seg = PrimitiveFactory.Create("MagSeg" + k, PrimitiveType.Cube, _magShieldGroup89.transform,
                    new Vector3(Mathf.Cos(ka) * 13.5f, 0f, Mathf.Sin(ka) * 13.5f), new Vector3(0.35f, 0.35f, 9.5f), magViolet);
                seg.transform.localRotation = Quaternion.Euler(0f, -ka * Mathf.Rad2Deg, 0f);
            }

            _climateMirrorGroup89 = new GameObject("ClimateRegulator89");
            _climateMirrorGroup89.transform.SetParent(_sceneRoot.transform, false);
            _climateMirrorGroup89.transform.localPosition = new Vector3(-11.5f, 16.5f, 11.5f);
            var mirrorGold = MaterialFactory.GetLit(new Color(1.0f, 0.84f, 0.32f), 0.85f, 1.8f);
            var dish = PrimitiveFactory.Create("SolarMirror", PrimitiveType.Cylinder, _climateMirrorGroup89.transform, Vector3.zero, new Vector3(6.5f, 0.18f, 6.5f), mirrorGold);
            dish.transform.localRotation = Quaternion.Euler(38f, 45f, 0f);

            // Stage 1 (25%+): Atmosphere Processor Towers + Floating Clouds
            _atmoGroup = new GameObject("AtmosphereStage");
            _atmoGroup.transform.SetParent(_sceneRoot.transform, false);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f + 0.5f;
                Vector3 tp = new Vector3(Mathf.Cos(a) * 14f, 0f, Mathf.Sin(a) * 14f);
                PrimitiveFactory.Create("AtmoTower" + i, PrimitiveType.Cylinder, _atmoGroup.transform, tp + Vector3.up * 3.2f, new Vector3(1.1f, 3.2f, 1.1f), MaterialFactory.GetLit(new Color(0.84f, 0.88f, 0.94f), 0.5f, 0f));
                PrimitiveFactory.Create("AtmoBeam" + i, PrimitiveType.Cylinder, _atmoGroup.transform, tp + Vector3.up * 11f, new Vector3(0.32f, 5.5f, 0.32f), MaterialFactory.GetLit(new Color(0.36f, 0.82f, 1f), 0.2f, 2.0f));
            }
            _cloudTrs.Clear();
            var cloudMat = MaterialFactory.GetLit(new Color(0.95f, 0.97f, 1f), 0.05f, 0f);
            for (int c = 0; c < 6; c++)
            {
                var cl = new GameObject("Cloud_" + c).transform;
                cl.SetParent(_atmoGroup.transform, false);
                float a = c * Mathf.PI / 3f;
                cl.localPosition = new Vector3(Mathf.Cos(a) * 16f, 15f + (c % 2) * 2.5f, Mathf.Sin(a) * 16f);
                PrimitiveFactory.Create("P1", PrimitiveType.Sphere, cl, Vector3.zero, new Vector3(4.5f, 1.5f, 2.8f), cloudMat);
                PrimitiveFactory.Create("P2", PrimitiveType.Sphere, cl, new Vector3(1.8f, 0.3f, 0.5f), new Vector3(3.2f, 1.2f, 2.2f), cloudMat);
                _cloudTrs.Add(cl);
            }

            // Stage 2 (50%+): Hydrosphere Shimmering Lake + Greenhouses
            _waterGroup = new GameObject("HydrosphereStage");
            _waterGroup.transform.SetParent(_sceneRoot.transform, false);
            PrimitiveFactory.Create("TerraLake", PrimitiveType.Cylinder, _waterGroup.transform, new Vector3(10.5f, 0.05f, 6.5f), new Vector3(11.5f, 0.08f, 8.8f), MaterialFactory.GetLit(new Color(0.18f, 0.58f, 0.86f), 0.85f, 0.1f));
            AssetLibrary.Greenhouse68().Spawn("ColonyGH1", _waterGroup.transform, new Vector3(5.8f, 0f, -4.2f), Quaternion.Euler(0f, -20f, 0f), Vector3.one * 0.85f);

            // Stage 3 (80%+): Full Biosphere Forest + Open City Buildings (dome removed!)
            _forestGroup = new GameObject("BiosphereForest");
            _forestGroup.transform.SetParent(_sceneRoot.transform, false);
            var trunkMat = MaterialFactory.GetLit(new Color(0.42f, 0.28f, 0.16f), 0.05f, 0f);
            var leafMat = MaterialFactory.GetLit(new Color(0.22f, 0.62f, 0.24f), 0.10f, 0f);
            for (int t = 0; t < 24; t++)
            {
                float a = t * 0.68f;
                float rad = 11f + (t % 4) * 3.8f;
                Vector3 tp = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                if (Vector3.Distance(tp, new Vector3(10.5f, 0f, 6.5f)) < 6.5f) continue;
                PrimitiveFactory.Create("Tr", PrimitiveType.Cylinder, _forestGroup.transform, tp + Vector3.up * 0.9f, new Vector3(0.26f, 0.9f, 0.26f), trunkMat);
                PrimitiveFactory.Create("Cr", PrimitiveType.Sphere, _forestGroup.transform, tp + Vector3.up * 2.2f, new Vector3(1.8f, 1.9f, 1.8f), leafMat);
            }
            _openCityGroup = new GameObject("OpenCityStage");
            _openCityGroup.transform.SetParent(_sceneRoot.transform, false);
            AssetLibrary.HouseTier45(16, 0).Spawn("CityTower1", _openCityGroup.transform, new Vector3(-7.5f, 0f, 6.5f), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 0.55f);
            AssetLibrary.LibraryLevel70(2).Spawn("CityLib", _openCityGroup.transform, new Vector3(6.5f, 0f, -11.5f), Quaternion.Euler(0f, -15f, 0f), Vector3.one * 0.8f);

            // Walking colonists
            _colonistTrs.Clear();
            _colonistTargets.Clear();
            var suitMat = MaterialFactory.GetLit(new Color(0.94f, 0.96f, 1f), 0.35f, 0f);
            var visorMat = MaterialFactory.GetLit(new Color(0.95f, 0.72f, 0.20f), 0.85f, 0.1f);
            for (int c = 0; c < 8; c++)
            {
                var col = new GameObject("Colonist_" + c).transform;
                col.SetParent(_sceneRoot.transform, false);
                col.localPosition = new Vector3(Mathf.Cos(c) * 4f, 0f, Mathf.Sin(c) * 4f);
                PrimitiveFactory.Create("Body", PrimitiveType.Capsule, col, new Vector3(0f, 0.75f, 0f), new Vector3(0.45f, 0.55f, 0.45f), suitMat);
                PrimitiveFactory.Create("Helm", PrimitiveType.Sphere, col, new Vector3(0f, 1.48f, 0f), new Vector3(0.36f, 0.36f, 0.36f), visorMat);
                _colonistTrs.Add(col);
                _colonistTargets.Add(col.localPosition);
            }
        }

        void RefreshSceneVisuals()
        {
            if (_sceneRoot == null || _activePlanetIdx < 0 || _activePlanetIdx >= Universe30.SystemPlanets.Count) return;
            var sp = Universe30.SystemPlanets[_activePlanetIdx];
            var st = GetState(_activePlanetIdx);
            float t = Mathf.Clamp01(st.Terra01);

            // Ground color smoothly morphs from alien planet color -> lush green grass!
            Color lushGreen = new Color(0.28f, 0.56f, 0.24f);
            Color groundCol = Color.Lerp(sp.ColorMain, lushGreen, Mathf.SmoothStep(0.35f, 0.92f, t));
            if (_groundMr != null) _groundMr.sharedMaterial = MaterialFactory.GetLit(groundCol, 0.08f, 0f);

            // Sky transitions from deep black space -> azure breathable sky!
            var root = GameRoot.Instance;
            if (root != null && root.CameraRig != null && root.CameraRig.Cam != null)
            {
                var cam = root.CameraRig.Cam;
                cam.clearFlags = CameraClearFlags.SolidColor;
                Color spaceSky = new Color(0.02f, 0.03f, 0.06f, 1f);
                Color blueSky = new Color(0.36f, 0.62f, 0.90f, 1f);
                cam.backgroundColor = Color.Lerp(spaceSky, blueSky, Mathf.SmoothStep(0.20f, 0.75f, t));
            }

            if (_domeMr != null) _domeMr.gameObject.SetActive(t < 0.80f);
            if (_atmoGroup != null) _atmoGroup.SetActive(t >= 0.25f);
            if (_waterGroup != null) _waterGroup.SetActive(t >= 0.50f);
            if (_forestGroup != null) _forestGroup.SetActive(t >= 0.80f);
            if (_openCityGroup != null) _openCityGroup.SetActive(t >= 0.80f);
            if (_extractorCoreMr != null)
            {
                var rCol = ResourceColor(ResourceForPlanet(sp.Kind));
                _extractorCoreMr.sharedMaterial = MaterialFactory.GetLit(rCol, 0.35f, 2.2f);
            }
            int exLv = Mathf.Max(1, st.ExtractorLevel);
            if (_extractorLv2 != null) _extractorLv2.SetActive(exLv >= 2);
            if (_extractorLv3 != null) _extractorLv3.SetActive(exLv >= 3);
            if (_oxyGenGroup89 != null) _oxyGenGroup89.SetActive(HasAnyTech(TechId.OxygenGenerator));
            if (_waterGenGroup89 != null) _waterGenGroup89.SetActive(HasAnyTech(TechId.WaterGenerator));
            if (_magShieldGroup89 != null) _magShieldGroup89.SetActive(HasAnyTech(TechId.MagnetosphereShield));
            if (_climateMirrorGroup89 != null) _climateMirrorGroup89.SetActive(HasAnyTech(TechId.ClimateRegulator));
            RebuildColonyFauna90(st);
        }

        void SpawnCargoShuttle89(SettlementData home)
        {
            // Stage 90 (report_20261209_200816): disabled primitive plastic cargo shuttle landing in settlement center.
            return;
        }

        void UpdateCargoShuttle89(float dt)
        {
            if (_shuttleGo89 != null) _shuttleGo89.SetActive(false);
            _shuttleT89 = -1f;
        }

        void UnusedOldShuttle89(SettlementData home)
        {
            var root = GameRoot.Instance;
            if (home == null || root == null || root.World == null) return;
            Vector3 targetDir = home.Center.normalized;
            if (home.Buildings != null)
            {
                for (int i = 0; i < home.Buildings.Count; i++)
                {
                    var b = home.Buildings[i];
                    if (b != null && b.Type == VillageLife.Buildings.BuildingType.Spaceport && b.Usable && !b.Burned)
                    {
                        targetDir = b.Position.normalized;
                        break;
                    }
                }
            }
            Vector3 landPos = root.World.TryGetGround(targetDir, out var gp, out _) ? gp : root.World.ApproxSurfacePoint(targetDir);
            _shuttleUp89 = targetDir;
            _shuttleEnd89 = landPos + _shuttleUp89 * 1.2f;
            _shuttleStart89 = landPos + _shuttleUp89 * 68f;
            _shuttleT89 = 0f;

            if (_shuttleGo89 == null)
            {
                _shuttleGo89 = new GameObject("CosmicCargoShuttle89");
                var hull = MaterialFactory.GetLit(new Color(0.92f, 0.94f, 0.98f), 0.55f, 0f);
                var wing = MaterialFactory.GetLit(new Color(0.24f, 0.34f, 0.52f), 0.45f, 0f);
                var flame = MaterialFactory.GetLit(new Color(0.28f, 0.90f, 1.0f), 0.2f, 2.8f);
                PrimitiveFactory.Create("Fuselage", PrimitiveType.Cylinder, _shuttleGo89.transform, new Vector3(0f, 1.2f, 0f), new Vector3(0.75f, 1.4f, 0.75f), hull);
                PrimitiveFactory.Create("Nose", PrimitiveType.Sphere, _shuttleGo89.transform, new Vector3(0f, 2.6f, 0f), new Vector3(0.72f, 0.95f, 0.72f), hull);
                PrimitiveFactory.Create("Wings", PrimitiveType.Cube, _shuttleGo89.transform, new Vector3(0f, 0.7f, 0f), new Vector3(2.8f, 0.14f, 0.9f), wing);
                PrimitiveFactory.Create("Exhaust", PrimitiveType.Cylinder, _shuttleGo89.transform, new Vector3(0f, -0.55f, 0f), new Vector3(0.45f, 0.75f, 0.45f), flame);
            }
            _shuttleGo89.SetActive(true);
            _shuttleGo89.transform.SetPositionAndRotation(_shuttleStart89, Quaternion.FromToRotation(Vector3.up, _shuttleUp89));
        }

        void UnusedUpdateCargoShuttle89(float dt)
        {
            if (_shuttleT89 < 0f || _shuttleGo89 == null) return;
            _shuttleT89 += dt / 5.5f;
            if (_shuttleT89 >= 1f)
            {
                _shuttleT89 = -1f;
                _shuttleGo89.SetActive(false);
                return;
            }
            // Smooth descent (0..0.55), brief unload hover (0.55..0.72), ascent back to orbit (0.72..1.0)
            float u = _shuttleT89 < 0.55f ? Mathf.SmoothStep(0f, 1f, _shuttleT89 / 0.55f)
                    : _shuttleT89 < 0.72f ? 1f
                    : 1f - Mathf.SmoothStep(0f, 1f, (_shuttleT89 - 0.72f) / 0.28f);
            _shuttleGo89.transform.position = Vector3.Lerp(_shuttleStart89, _shuttleEnd89, u);
        }

        void TickCosmicHomeBuffs89()
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return;
            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Erased || s.Buildings == null) continue;
                int hospLv = 0, faithLv = 0, sciLv = 0, farmLv = 0;
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b == null || !b.Usable || b.UnderConstruction || b.Burned || b.CosmicLevel89 <= 0) continue;
                    int lv = b.CosmicLevel89;
                    if (b.Type == VillageLife.Buildings.BuildingType.Hospital) hospLv += lv;
                    else if (b.Type == VillageLife.Buildings.BuildingType.Castle || b.Type == VillageLife.Buildings.BuildingType.Shrine) faithLv += lv;
                    else if (b.Type == VillageLife.Buildings.BuildingType.Library || b.Type == VillageLife.Buildings.BuildingType.School) sciLv += lv;
                    else if (b.Type == VillageLife.Buildings.BuildingType.Farm || b.Type == VillageLife.Buildings.BuildingType.Greenhouse) farmLv += lv;
                }
                if (faithLv > 0 && root.Powers != null) root.Powers.AddFaith(0.35f * faithLv);
                if (sciLv > 0) s.ResearchPoints += 0.55f * sciLv;
                if (farmLv > 0 && s.Stock != null) s.Stock.Berries = Mathf.Min(300f, s.Stock.Berries + 0.40f * farmLv);
                if (hospLv > 0)
                {
                    var rt = root.SettlementSystem.GetRuntime(s.Id);
                    if (rt != null && rt.Residents != null)
                    {
                        float heal = 3.0f * hospLv;
                        for (int r = 0; r < rt.Residents.Count; r++)
                        {
                            var v = rt.Residents[r];
                            if (v != null && v.Alive && v.Health < 98f)
                                v.Health = Mathf.Min(100f, v.Health + heal);
                        }
                    }
                }
            }
        }

        void Update()
        {
            // Stage 90 (report 131134): legacy fake passive cargo delivery & auto-upgrades permanently disabled —
            // all real planetary colonization & interplanetary cargo now run exclusively in MultiPlanetManager90!
            return;
        }

        void LegacyUnusedUpdate88()
        {
            // Passive terraforming tick, exotic resource mining, auto-delivery & home building cosmic auto-upgrades
            var root = GameRoot.Instance;
            if (root != null && root.Clock != null && !root.Clock.State.IsPaused && GameSession.Live30)
            {
                float simDt = Time.deltaTime * Mathf.Clamp(root.Clock.EffectiveSpeed, 1f, 24f);
                _tickTimer += simDt;
                _deliveryTimer += simDt;
                _autoUpgradeTimer += simDt;
                if (_tickTimer >= 4f)
                {
                    _tickTimer = 0f;
                    EnsureLoaded();
                    float cap = MaxTerraAllowed();
                    bool dirty = false;
                    float terraSpeedMul = 1f + (HasAnyTech(TechId.WaterGenerator) ? 0.30f : 0f)
                                             + (HasAnyTech(TechId.ClimateRegulator) ? 0.40f : 0f)
                                             + (HasAnyTech(TechId.SoilBioengineering) ? 0.30f : 0f);
                    float mineTechMul = 1f + (HasAnyTech(TechId.DeepCoreExtractor) ? 0.50f : 0f)
                                           + (HasAnyTech(TechId.MagnetosphereShield) ? 0.25f : 0f);
                    if (WorldWonders90.Instance != null && WorldWonders90.Instance.IsCompleted(WorldWonders90.WonderKind.OrbitalElevator))
                        mineTechMul *= 1.50f;
                    bool hasClimateReg = HasAnyTech(TechId.ClimateRegulator);
                    foreach (var kv in _states)
                    {
                        var st = kv.Value;
                        if (!st.Colonized) continue;
                        if (st.ExtractorLevel < 1) st.ExtractorLevel = 1;
                        if (st.Terra01 < cap)
                        {
                            st.Terra01 = Mathf.Min(cap, st.Terra01 + 0.004f * terraSpeedMul);
                            dirty = true;
                        }
                        if (st.Terra01 >= 0.99f && root.Powers != null)
                            root.Powers.AddFaith(0.25f);

                        // Stage 89: mine planetary exotic resource (boosted by DeepCoreExtractor, MagnetosphereShield & ClimateRegulator)
                        float extremeBonus = 1f;
                        if (hasClimateReg && kv.Key >= 0 && kv.Key < Universe30.SystemPlanets.Count)
                        {
                            var pk = Universe30.SystemPlanets[kv.Key].Kind;
                            if (pk == Universe30.PlanetKind.Molten || pk == Universe30.PlanetKind.IceGiant || pk == Universe30.PlanetKind.Tundra)
                                extremeBonus = 1.25f;
                        }
                        float mined = (0.45f + st.Population * 0.045f) * st.ExtractorLevel * mineTechMul * extremeBonus;
                        st.StoredResource = Mathf.Min(500f, st.StoredResource + mined);
                        dirty = true;
                    }
                    if (dirty)
                    {
                        Persist();
                        if (_viewing) RefreshSceneVisuals();
                    }
                }
                if (_deliveryTimer >= 42f)
                {
                    _deliveryTimer = 0f;
                    DeliverCargoToHome(-1, true);
                }
                if (_autoUpgradeTimer >= 60f)
                {
                    _autoUpgradeTimer = 0f;
                    TryAutoUpgradeHomeBuildings();
                }
                _cosmicBuffTimer89 += simDt;
                if (_cosmicBuffTimer89 >= 12f)
                {
                    _cosmicBuffTimer89 = 0f;
                    TickCosmicHomeBuffs89();
                }
            }
            UpdateCargoShuttle89(Time.deltaTime);

            if (!_viewing) return;

            if (InputService.Pressed(GameAction.Cancel)) { ExitColonyView(); return; }

            // Orbit camera controls (RMB drag + wheel zoom)
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    var d = mouse.delta.ReadValue();
                    _camYaw += d.x * 0.25f;
                    _camPitch = Mathf.Clamp(_camPitch - d.y * 0.22f, 10f, 75f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    _camDist = Mathf.Clamp(_camDist - scroll * 0.03f, 12f, 65f);
            }
            if (root != null && root.CameraRig != null && root.CameraRig.Cam != null)
            {
                var q = Quaternion.Euler(_camPitch, _camYaw, 0f);
                Vector3 focus = ColonyOrigin + new Vector3(0f, 2f, 0f);
                root.CameraRig.Cam.transform.position = focus - q * Vector3.forward * _camDist;
                root.CameraRig.Cam.transform.LookAt(focus);
            }

            // Animate clouds, extractor rotor & walking colonists
            float dt = Time.deltaTime;
            if (_extractorSpinner != null)
                _extractorSpinner.Rotate(Vector3.up, dt * 65f, Space.Self);
            if (_magShieldGroup89 != null && _magShieldGroup89.activeSelf)
                _magShieldGroup89.transform.Rotate(Vector3.up, dt * 14f, Space.Self);
            for (int i = 0; i < _cloudTrs.Count; i++)
                _cloudTrs[i].RotateAround(ColonyOrigin, Vector3.up, dt * 4f);
            float wanderRad = (_activePlanetIdx >= 0 && GetState(_activePlanetIdx).Terra01 >= 0.80f) ? 16f : 6.2f;
            for (int i = 0; i < _colonistTrs.Count; i++)
            {
                var tr = _colonistTrs[i];
                Vector3 tgt = _colonistTargets[i];
                if ((tr.localPosition - tgt).sqrMagnitude < 0.3f)
                {
                    float a = UnityEngine.Random.value * Mathf.PI * 2f;
                    float r = UnityEngine.Random.Range(1.5f, wanderRad);
                    _colonistTargets[i] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                }
                else
                {
                    tr.localPosition = Vector3.MoveTowards(tr.localPosition, tgt, dt * 1.6f);
                }
            }
            for (int i = 0; i < _faunaTrs90.Count; i++)
            {
                var tr = _faunaTrs90[i];
                if (tr == null) continue;
                Vector3 tgt = _faunaTargets90[i];
                if ((tr.localPosition - tgt).sqrMagnitude < 0.4f)
                {
                    float a = UnityEngine.Random.value * Mathf.PI * 2f;
                    float r = UnityEngine.Random.Range(6f, 18f);
                    _faunaTargets90[i] = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                }
                else
                {
                    Vector3 delta = tgt - tr.localPosition;
                    tr.localPosition = Vector3.MoveTowards(tr.localPosition, tgt, dt * 1.25f);
                    if (delta.sqrMagnitude > 0.01f) tr.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
                }
            }
        }

        void OnGUI()
        {
            if (MainMenuPanel.IsBlocking || UniversePanel.Active) return;
            UiStyles.Ensure();
            UiScale.Apply();
            float w = UiScale.VirtualWidth;

            if (_viewing && _activePlanetIdx >= 0 && _activePlanetIdx < Universe30.SystemPlanets.Count)
            {
                var sp = Universe30.SystemPlanets[_activePlanetIdx];
                var st = GetState(_activePlanetIdx);
                int exLv = Mathf.Max(1, st.ExtractorLevel);
                var res = ResourceForPlanet(sp.Kind);
                string resName = ResourceName(res);
                int pct = Mathf.RoundToInt(st.Terra01 * 100f);
                string stageName = pct >= 80 ? Loc.T("Біосфера (відкритий світ)", "Biosphere (Open World)")
                                 : pct >= 50 ? Loc.T("Гідросфера (вода й зелень)", "Hydrosphere (Water & Grass)")
                                 : pct >= 25 ? Loc.T("Атмосфера й хмари", "Atmosphere & Clouds")
                                 : Loc.T("Купольна база", "Dome Base");
                _hudRect = new Rect((w - 820f) * 0.5f, 54f, 820f, pct >= 80 ? 168f : 128f);
                GUI.Box(_hudRect, GUIContent.none, UiStyles.Panel);
                GUI.Label(new Rect(_hudRect.x + 16f, _hudRect.y + 8f, 560f, 24f),
                    Loc.T("Колонія на планеті «" + sp.Name + "»", "Planetary Colony «" + sp.Name + "»"), UiStyles.Header);
                int faunaN = st.SentAnimals != null ? st.SentAnimals.Count : 0;
                int namedN = st.NamedColonists != null ? st.NamedColonists.Count : 0;
                GUI.Label(new Rect(_hudRect.x + 16f, _hudRect.y + 33f, 610f, 20f),
                    Loc.T($"Тераформинг: {pct}% ({stageName})  ·  Колоністів: {st.Population} (переселенців: {namedN})  ·  Фауна: {faunaN}",
                          $"Terraforming: {pct}% ({stageName})  ·  Colonists: {st.Population} (relocated: {namedN})  ·  Fauna: {faunaN}"), UiStyles.Small);
                GUI.Label(new Rect(_hudRect.x + 16f, _hudRect.y + 54f, 610f, 20f),
                    Loc.T($"Видобуток: {resName}  ·  На складі колонії: {st.StoredResource:0}  ·  Екстрактор Рів. {exLv}/3",
                          $"Mining: {resName}  ·  Stored on colony: {st.StoredResource:0}  ·  Extractor Lv {exLv}/3"), UiStyles.Small);

                string tBtn = pct >= 100
                    ? Loc.T("Тераформовано 100%", "Terraformed 100%")
                    : Loc.T("Тераформувати +20% (30 В.)", "Terraform +20% (30 F)");
                if (GUI.Button(new Rect(_hudRect.x + 16f, _hudRect.y + 84f, 210f, 30f), tBtn, pct >= 100 ? UiStyles.ButtonActive : UiStyles.Button))
                    TryBoostTerraform(_activePlanetIdx);

                string exBtn = exLv >= 3
                    ? Loc.T("Екстрактор МАКС", "Extractor MAX")
                    : Loc.T($"Екстрактор Рів.{exLv + 1} (35 В.)", $"Extractor Lv.{exLv + 1} (35 F)");
                if (GUI.Button(new Rect(_hudRect.x + 234f, _hudRect.y + 84f, 196f, 30f), exBtn, exLv >= 3 ? UiStyles.ButtonActive : UiStyles.Button))
                    TryUpgradeExtractor(_activePlanetIdx);

                if (GUI.Button(new Rect(_hudRect.x + 438f, _hudRect.y + 84f, 190f, 30f),
                    Loc.T($"Доставити ({st.StoredResource:0})", $"Deliver ({st.StoredResource:0})"), UiStyles.ButtonActive))
                    DeliverCargoToHome(_activePlanetIdx, false);

                if (pct >= 80)
                {
                    if (GUI.Button(new Rect(_hudRect.x + 16f, _hudRect.y + 122f, 295f, 30f),
                        Loc.T("Переселити жителя з рідної планети", "Relocate Villager from Home Planet"), UiStyles.ButtonActive))
                        TryTransferHomeVillager90(_activePlanetIdx);
                    if (GUI.Button(new Rect(_hudRect.x + 320f, _hudRect.y + 122f, 308f, 30f),
                        Loc.T($"Заселити тварину ({faunaN}/12)", $"Introduce Fauna ({faunaN}/12)"), UiStyles.ButtonActive))
                        TryTransferHomeAnimal90(_activePlanetIdx);
                }

                if (GUI.Button(new Rect(_hudRect.xMax - 178f, _hudRect.y + 14f, 162f, 32f),
                    Loc.T("← Рідна планета", "← Home Planet"), UiStyles.ButtonActive))
                    ExitColonyView();
                if (GUI.Button(new Rect(_hudRect.xMax - 178f, _hudRect.y + 54f, 162f, 30f),
                    Loc.T("Список планет", "Planet List"), UiStyles.Button))
                    _panelOpen = !_panelOpen;
            }

            if (_panelOpen)
            {
                EnsureLoaded();
                var list = Universe30.SystemPlanets;
                int rows = Mathf.Max(1, list.Count - 1);
                float pw = 620f, ph = 132f + rows * 52f;
                _listRect = new Rect((w - pw) * 0.5f, 190f, pw, Mathf.Min(ph, 540f));
                GUI.Box(_listRect, GUIContent.none, UiStyles.Panel);
                GUI.Label(new Rect(_listRect.x + 16f, _listRect.y + 10f, pw - 60f, 26f),
                    Loc.T("Колонізація та видобуток ресурсів", "Colonization & Resource Mining"), UiStyles.Header);
                if (UiPanels.DrawCloseButton(new Rect(_listRect.xMax - 30f, _listRect.y + 8f, 22f, 22f)))
                    _panelOpen = false;

                // Top summary bar: home planet exotic stockpiles + deliver all button
                float sumTi = 0f, sumHe = 0f, sumCr = 0f, sumIr = 0f;
                var rootRef = GameRoot.Instance;
                if (rootRef != null && rootRef.SettlementSystem != null)
                {
                    foreach (var s in rootRef.SettlementSystem.Settlements)
                    {
                        if (s == null || s.Erased || s.Stock == null) continue;
                        sumTi += s.Stock.Titanium;
                        sumHe += s.Stock.Helium3;
                        sumCr += s.Stock.CryoCrystals;
                        sumIr += s.Stock.Iridium;
                    }
                }
                GUI.Label(new Rect(_listRect.x + 16f, _listRect.y + 40f, pw - 190f, 22f),
                    Loc.T($"Рідна планета: Титан {sumTi:0} · Кріо {sumCr:0} · Гелій-3 {sumHe:0} · Іридій {sumIr:0}",
                          $"Home Planet: Ti {sumTi:0} · Cryo {sumCr:0} · He-3 {sumHe:0} · Ir {sumIr:0}"), UiStyles.Small);
                if (GUI.Button(new Rect(_listRect.xMax - 172f, _listRect.y + 36f, 156f, 26f),
                    Loc.T("Доставити вантаж", "Deliver All Cargo"), UiStyles.ButtonActive))
                    DeliverCargoToHome(-1, false);

                float y = _listRect.y + 72f;
                for (int i = 0; i < list.Count; i++)
                {
                    if (i == Universe30.SelectedPlanetIndex) continue;
                    var sp = list[i];
                    var st = GetState(i);
                    var res = ResourceForPlanet(sp.Kind);
                    string rName = ResourceName(res);
                    int pct = Mathf.RoundToInt(st.Terra01 * 100f);
                    GUI.Box(new Rect(_listRect.x + 12f, y, pw - 24f, 44f), GUIContent.none, UiStyles.Panel);
                    string info = st.Colonized
                        ? Loc.T($"{sp.Name} [{rName}]  ·  Тера {pct}%  ·  Вантаж: {st.StoredResource:0} (Рів.{Mathf.Max(1, st.ExtractorLevel)})",
                                $"{sp.Name} [{rName}]  ·  Terra {pct}%  ·  Cargo: {st.StoredResource:0} (Lv.{Mathf.Max(1, st.ExtractorLevel)})")
                        : Loc.T($"{sp.Name} [{rName}]  ·  {sp.Kind} (не колонізована)", $"{sp.Name} [{rName}]  ·  {sp.Kind} (uncolonized)");
                    GUI.Label(new Rect(_listRect.x + 22f, y + 11f, pw - 205f, 24f), info, UiStyles.Small);

                    if (!st.Colonized)
                    {
                        if (GUI.Button(new Rect(_listRect.xMax - 172f, y + 7f, 152f, 30f),
                            Loc.T("Колонізувати (40 В.)", "Colonize (40 Faith)"), UiStyles.ButtonActive))
                            TryColonize(i);
                    }
                    else
                    {
                        if (GUI.Button(new Rect(_listRect.xMax - 172f, y + 7f, 152f, 30f),
                            Loc.T("Відвідати планету →", "Visit Planet →"), UiStyles.ButtonActive))
                            EnterColonyView(i);
                    }
                    y += 50f;
                }
            }
        }
    }
}
