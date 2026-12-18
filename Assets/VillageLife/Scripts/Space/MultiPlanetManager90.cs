using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Saving;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Rocketry
{
    public enum ExoticMineral90 { Titanium = 0, Helium3 = 1, CryoCrystals = 2, Iridium = 3 }

    /// <summary>
    /// Stage 90: Full Real Planetary &amp; Lunar Colonization + Terraforming Manager.
    /// - Exact player-chosen moons (1..3 from Universe30.Moons, indices 100..102) + all rocky/icy/volcanic planets (no gas/ice giants).
    /// - Planetary Map unlocks ONLY after first visit to a moon AND researching InterplanetaryFlight.
    /// - No Man's Sky–style Warp Tunnel light animation when switching worlds.
    /// - Background daily macro-simulation on inactive colonies (population, terraforming, exotic mining, cargo shipments).
    /// - God powers locked on non-home planets until Terraforming >= 80%; 0 wild animals/birds until Ark Rocket at >= 75%.
    /// - Real colonists depart from a real Spaceport (optional God villager picker or auto), land in a 3D Landing Module,
    ///   build a pressurized Colony Dome (with living trees &amp; crops inside) + 3D Atmosphere/Oxygen/Water Generators,
    ///   wear 3D spacesuits outside until 80%, then dismantle the dome and expand normally!
    /// </summary>
    public sealed class MultiPlanetManager90 : MonoBehaviour
    {
        public static MultiPlanetManager90 Instance { get; private set; }

        public const int MoonIndexBase = 100;
        public const int MoonPlanetIndex = MoonIndexBase; // Moon #1 alias

        [Serializable]
        public sealed class ColonistPassenger90
        {
            public string FirstName;
            public string FamilyName;
            public int Gender;
            public float AgeYears;
            public float[] SkillXp;
            public string OriginSettlement;
            public int OriginSettlementId;
            public string SpeciesId;
            public bool AlliedWithExisting90;
        }

        [Serializable]
        public sealed class PlanetRecord90
        {
            public int PlanetIndex;
            public string PlanetName;
            public bool Visited;
            public bool Probed90;
            public bool Colonized;
            public float Terraforming01;
            public float LastRenderedTerra01;
            public int LastStageApplied90; // 0:<25, 1:25..49, 2:50..74, 3:75..79, 4:80+
            public int CachedPopulation;
            public int CachedSettlements;
            public string SavedWorldJson;
            public bool AnimalsImported90;
            public bool BirdsImported90;
            public bool PendingArkAnimals90;
            public bool PendingArkBirds90;
            public float PendingCargoFood90;
            public float PendingCargoMaterials90;
            public float MinedExotic90;
            public int PrimaryOriginSettlementId90 = -1;
            public List<ColonistPassenger90> PendingColonists = new List<ColonistPassenger90>();
            public List<int> CarriedTechIds = new List<int>();
        }

        [Serializable]
        sealed class MultiPlanetSaveBlob90
        {
            public int HomePlanetIndex;
            public int CurrentPlanetIndex;
            public bool FirstMoonVisited90;
            public float GlobalTitanium90;
            public float GlobalHelium3_90;
            public float GlobalCryo90;
            public float GlobalIridium90;
            public bool UpgradeTitanium90;
            public bool UpgradeHelium3_90;
            public bool UpgradeCryo90;
            public bool UpgradeIridium90;
            public List<PlanetRecord90> Records = new List<PlanetRecord90>();
        }

        public int HomePlanetIndex { get; private set; } = -1;
        public int CurrentPlanetIndex { get; private set; } = -1;
        public bool FirstMoonVisited90 { get; private set; }
        public float GlobalTitanium90 { get; private set; }
        public float GlobalHelium3_90 { get; private set; }
        public float GlobalCryo90 { get; private set; }
        public float GlobalIridium90 { get; private set; }
        public bool UpgradeTitanium90 { get; private set; }
        public bool UpgradeHelium3_90 { get; private set; }
        public bool UpgradeCryo90 { get; private set; }
        public bool UpgradeIridium90 { get; private set; }

        public bool IsOnHomePlanet => HomePlanetIndex < 0 || CurrentPlanetIndex == HomePlanetIndex;
        public static bool IsMoonIndex90(int idx) => idx >= MoonIndexBase && idx < MoonIndexBase + 3;
        public bool IsOnMoon90 => IsMoonIndex90(CurrentPlanetIndex);
        public int HomeMoonCount90 => Mathf.Clamp(Universe30.Moons, 0, 3);

        public bool NeedsSpacesuitOnCurrentPlanet90
        {
            get
            {
                if (IsOnHomePlanet) return false;
                var rec = GetRecord(CurrentPlanetIndex);
                return rec == null || rec.Terraforming01 < 0.80f;
            }
        }

        public bool AreGodPowersLocked90(out string reason)
        {
            reason = null;
            if (IsOnHomePlanet) return false;
            var rec = GetRecord(CurrentPlanetIndex);
            if (rec != null && rec.Terraforming01 >= 0.80f) return false;
            int pct = rec != null ? Mathf.RoundToInt(rec.Terraforming01 * 100f) : 0;
            reason = Loc.T(
                $"Сили Бога заблоковані на нетераформованій планеті ({pct}% / 80%). Люди мають тераформувати світ самі!",
                $"God powers are locked on an un-terraformed world ({pct}% / 80%). Colonists must terraform it themselves!");
            return true;
        }

        public bool CanSpawnWildAnimals90()
        {
            if (IsOnHomePlanet) return true;
            var rec = GetRecord(CurrentPlanetIndex);
            return rec != null && rec.Terraforming01 >= 0.75f && rec.AnimalsImported90;
        }

        public bool CanSpawnBirds90()
        {
            if (IsOnHomePlanet) return true;
            var rec = GetRecord(CurrentPlanetIndex);
            return rec != null && rec.Terraforming01 >= 0.75f && rec.BirdsImported90;
        }

        public bool CanSettleCurrentPlanet90(out string reason)
        {
            reason = null;
            if (IsOnHomePlanet) return true;
            var rec = GetRecord(CurrentPlanetIndex);
            if (rec != null && rec.Terraforming01 >= 0.80f) return true;
            int pct = rec != null ? Mathf.RoundToInt(rec.Terraforming01 * 100f) : 0;
            reason = Loc.T(
                $"На нетераформованій планеті ({pct}%) жителі прилітають лише на ракетах з Космодрому!",
                $"On an un-terraformed world ({pct}%), colonists can only arrive by rocket from a Spaceport!");
            return false;
        }

        public static Universe30.SolarPlanet BuildMoonDescriptor90(int moonIdx)
        {
            int slot = Mathf.Clamp(moonIdx - MoonIndexBase, 0, 2);
            string[] ukNames = { "Селена (Місяць I)", "Фобос (Місяць II)", "Титан (Місяць III)" };
            string[] enNames = { "Selene (Moon I)", "Phobos (Moon II)", "Titan (Moon III)" };
            Color[] mainCols = { new Color(0.62f, 0.63f, 0.67f), new Color(0.56f, 0.45f, 0.40f), new Color(0.72f, 0.64f, 0.46f) };
            Color[] accCols = { new Color(0.36f, 0.37f, 0.41f), new Color(0.32f, 0.25f, 0.22f), new Color(0.45f, 0.38f, 0.26f) };
            return new Universe30.SolarPlanet
            {
                Name = Loc.T(ukNames[slot], enNames[slot]),
                Kind = Universe30.PlanetKind.Tundra,
                Habitable = false,
                Moons = 0,
                ColorMain = mainCols[slot],
                ColorAccent = accCols[slot],
                Seed = (Universe30.SystemSeed != 0 ? Universe30.SystemSeed : 1337) ^ (0x4D4F4F4E + slot * 7919),
                Profile = new Universe30.PlanetProfile86
                {
                    SeaLevelBias = -0.95f,
                    ContinentFrequency = 2.0f + slot * 0.25f,
                    LandHeight = 16f,
                    TempOffset = -20f + slot * 4f,
                    MoistureBias = -0.50f,
                    SeasonalAmplitude = 4f
                }
            };
        }

        public static ExoticMineral90 MineralForBody90(int planetIndex)
        {
            if (IsMoonIndex90(planetIndex)) return ExoticMineral90.Helium3;
            if (planetIndex >= 0 && planetIndex < Universe30.SystemPlanets.Count)
            {
                var k = Universe30.SystemPlanets[planetIndex].Kind;
                if (k == Universe30.PlanetKind.Molten) return ExoticMineral90.Iridium;
                if (k == Universe30.PlanetKind.Tundra) return ExoticMineral90.CryoCrystals;
            }
            return ExoticMineral90.Titanium;
        }

        public static string MineralName90(ExoticMineral90 m)
        {
            switch (m)
            {
                case ExoticMineral90.Helium3: return Loc.T("Гелій-3", "Helium-3");
                case ExoticMineral90.CryoCrystals: return Loc.T("Кріо-кристали", "Cryo-crystals");
                case ExoticMineral90.Iridium: return Loc.T("Іридій", "Iridium");
                default: return Loc.T("Титан", "Titanium");
            }
        }

        readonly Dictionary<int, PlanetRecord90> _records = new Dictionary<int, PlanetRecord90>();
        float _tickTimer;
        int _lastMacroDay90 = -1;
        float _autoLaunchTimer90 = 45f;

        // Smooth async No Man's Sky–style Warp Tunnel state (zero freeze, real smooth radial textures!)
        bool _warpActive90;
        float _warpAlpha90;
        float _warpPhase90;
        string _warpTargetName90 = "";
        static Texture2D _warpBlackTex90, _warpGlowTex90, _warpStreakTex90;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("MultiPlanetManager90");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MultiPlanetManager90>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void EnsureSystemInitialized()
        {
            if (Universe30.SystemPlanets.Count == 0)
            {
                int seed = Universe30.SystemSeed != 0 ? Universe30.SystemSeed : 1337;
                Universe30.GenerateSystem(Universe30.Star, seed);
            }
            if (HomePlanetIndex < 0 || HomePlanetIndex >= Universe30.SystemPlanets.Count)
            {
                int idx = Universe30.SelectedPlanetIndex;
                if (idx < 0 || idx >= Universe30.SystemPlanets.Count)
                {
                    idx = 0;
                    for (int i = 0; i < Universe30.SystemPlanets.Count; i++)
                        if (Universe30.SystemPlanets[i].Habitable) { idx = i; break; }
                }
                HomePlanetIndex = idx;
                CurrentPlanetIndex = idx;
                Universe30.SelectedPlanetIndex = idx;
            }
            for (int i = 0; i < Universe30.SystemPlanets.Count; i++)
            {
                if (!_records.ContainsKey(i))
                {
                    var sp = Universe30.SystemPlanets[i];
                    bool isHome = (i == HomePlanetIndex);
                    _records[i] = new PlanetRecord90
                    {
                        PlanetIndex = i,
                        PlanetName = sp.Name,
                        Visited = isHome,
                        Colonized = isHome,
                        Terraforming01 = isHome ? 1f : 0f,
                        LastRenderedTerra01 = isHome ? 1f : 0f,
                        LastStageApplied90 = isHome ? 4 : 0,
                        AnimalsImported90 = isHome,
                        BirdsImported90 = isHome
                    };
                }
            }
            // Exact player-chosen moons (1..3 from Universe30.Moons)
            int moons = HomeMoonCount90;
            for (int m = 0; m < moons; m++)
            {
                int mIdx = MoonIndexBase + m;
                if (!_records.ContainsKey(mIdx))
                {
                    var md = BuildMoonDescriptor90(mIdx);
                    _records[mIdx] = new PlanetRecord90
                    {
                        PlanetIndex = mIdx,
                        PlanetName = md.Name,
                        Visited = false,
                        Colonized = false,
                        Terraforming01 = 0f,
                        LastRenderedTerra01 = 0f,
                        LastStageApplied90 = 0
                    };
                }
            }
        }

        public PlanetRecord90 GetRecord(int idx)
        {
            EnsureSystemInitialized();
            return _records.TryGetValue(idx, out var rec) ? rec : null;
        }

        public List<PlanetRecord90> GetColonizableTargets90()
        {
            EnsureSystemInitialized();
            var list = new List<PlanetRecord90>();
            int moons = HomeMoonCount90;
            for (int m = 0; m < moons; m++)
            {
                var r = GetRecord(MoonIndexBase + m);
                if (r != null) list.Add(r);
            }
            for (int i = 0; i < Universe30.SystemPlanets.Count; i++)
            {
                if (i == HomePlanetIndex || !IsLandable(Universe30.SystemPlanets[i])) continue;
                var r = GetRecord(i);
                if (r != null) list.Add(r);
            }
            return list;
        }

        public int ColonizedSiblingCount
        {
            get
            {
                EnsureSystemInitialized();
                int c = 0;
                foreach (var kv in _records)
                    if (kv.Key != HomePlanetIndex && (kv.Value.Colonized || kv.Value.PendingColonists.Count > 0)) c++;
                return c;
            }
        }

        public static bool IsLandable(Universe30.SolarPlanet sp)
            => sp.Kind != Universe30.PlanetKind.GasGiant && sp.Kind != Universe30.PlanetKind.IceGiant;

        public bool IsSpaceEraUnlocked()
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return false;
            foreach (var s in root.SettlementSystem.Settlements)
                if (s != null && s.Population > 0 && (TechTree.Has(s, TechId.Rocketry) || TechTree.Has(s, TechId.InterplanetaryFlight)))
                    return true;
            return !IsOnHomePlanet || ColonizedSiblingCount > 0;
        }

        /// <summary>Planetary Map unlocks ONLY after first trip to a moon AND researching InterplanetaryFlight!</summary>
        public bool IsPlanetaryMapUnlocked90()
        {
            if (!IsOnHomePlanet || ColonizedSiblingCount > 0) return true;
            if (!FirstMoonVisited90 && HomeMoonCount90 > 0) return false;
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return false;
            foreach (var s in root.SettlementSystem.Settlements)
                if (s != null && s.Population > 0 && TechTree.Has(s, TechId.InterplanetaryFlight))
                    return true;
            return false;
        }

        public string CurrentPlanetName()
        {
            EnsureSystemInitialized();
            var rec = GetRecord(CurrentPlanetIndex);
            if (rec != null && !string.IsNullOrEmpty(rec.PlanetName)) return rec.PlanetName;
            return Loc.T("Рідна планета", "Home Planet");
        }

        public void ResetForNewWorld90()
        {
            _records.Clear();
            HomePlanetIndex = -1;
            CurrentPlanetIndex = -1;
            FirstMoonVisited90 = false;
            GlobalTitanium90 = GlobalHelium3_90 = GlobalCryo90 = GlobalIridium90 = 0f;
            UpgradeTitanium90 = UpgradeHelium3_90 = UpgradeCryo90 = UpgradeIridium90 = false;
            _lastMacroDay90 = -1;
            _warpActive90 = false;
            _warpAlpha90 = 0f;
            PlanetBuilder.AlienPaletteActive90 = false;
            PlanetData.DryPlanet90 = false;
            WildNature.SuppressVegetation90 = false;
            ColonyStructures90.Instance?.ClearAll90();
            VillageFootpaths91.Instance?.ClearAll91();
            var ocean = GameRoot.Instance != null && GameRoot.Instance.World != null ? GameRoot.Instance.World.transform.Find("Ocean") : null;
            if (ocean != null) ocean.gameObject.SetActive(true);
            VillageLife.Graphics.EnvironmentFx.Instance?.SetPlanetEnvironment90(true, true);
        }

        public void ToggleMoonPlanet90()
        {
            EnsureSystemInitialized();
            if (IsOnMoon90) { SwitchToHomePlanet(); return; }
            if (HomeMoonCount90 <= 0)
            {
                Notifications.Post(Loc.T("У цієї планети немає супутників.", "This planet has no moons."));
                return;
            }
            var rec = GetRecord(MoonPlanetIndex);
            var sp74 = SpaceProgram74.Instance;
            // If SpaceProgram74 already launched a lunar mission and no colonists queued yet, queue real volunteers from home!
            if (rec != null && !rec.Visited && !rec.Colonized && sp74 != null && sp74.ColonyFounded && rec.PendingColonists.Count == 0)
                LaunchColonistMission90(MoonPlanetIndex, 4, null, out _);
            SwitchToPlanet(MoonPlanetIndex);
        }

        public void SnapshotCurrentPlanet()
        {
            EnsureSystemInitialized();
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || !GameSession.IsReady) return;
            if (!_records.TryGetValue(CurrentPlanetIndex, out var rec)) return;

            var save = GameSession.Capture();
            if (save != null)
            {
                rec.SavedWorldJson = JsonUtility.ToJson(save, false);
                rec.CachedPopulation = root.SettlementSystem.TotalPopulation;
                rec.CachedSettlements = root.SettlementSystem.Settlements.Count;
                rec.Visited = true;
                if (rec.CachedPopulation > 0) rec.Colonized = true;
            }
        }

        /// <summary>Starts the smooth async 60 FPS Warp Tunnel transition to targetIndex (zero freeze!).</summary>
        public bool SwitchToPlanet(int targetIndex)
        {
            EnsureSystemInitialized();
            bool isMoon = IsMoonIndex90(targetIndex);
            if (!isMoon && (targetIndex < 0 || targetIndex >= Universe30.SystemPlanets.Count)) return false;
            if (targetIndex == CurrentPlanetIndex || _warpActive90) return true;

            var rec = GetRecord(targetIndex);
            _warpTargetName90 = rec != null ? rec.PlanetName : Loc.T("Планета", "Planet");
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            StartCoroutine(SwitchToPlanetCoroutine90(targetIndex));
            return true;
        }

        System.Collections.IEnumerator SwitchToPlanetCoroutine90(int targetIndex)
        {
            _warpActive90 = true;
            _warpAlpha90 = 0f;
            _warpPhase90 = 0f;

            // Phase 1: smooth fade-in into the hyperspace star tunnel (~0.35s)
            float t = 0f;
            while (t < 0.35f)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                t += dt;
                _warpAlpha90 = Mathf.Clamp01(t / 0.35f);
                _warpPhase90 += dt;
                yield return null;
            }
            _warpAlpha90 = 1f;

            EnsureSystemInitialized();
            bool isMoon = IsMoonIndex90(targetIndex);
            var root = GameRoot.Instance;
            if (root == null || root.World == null || root.SettlementSystem == null) { _warpActive90 = false; yield break; }

            // Stage 90 (report 123732): capture lunar colony status BEFORE ResetForNewWorld74 clears SpaceProgram74!
            var sp74 = SpaceProgram74.Instance;
            bool hadLunarColony = targetIndex == MoonPlanetIndex && sp74 != null && sp74.ColonyFounded;
            int lunarCrewCount = sp74 != null ? Mathf.Clamp(sp74.ColonistCount, 2, 6) : 4;
            var homeTechs = new List<int>();
            if (IsOnHomePlanet && root.SettlementSystem.Settlements.Count > 0)
            {
                var homeCity = root.SettlementSystem.Settlements[0];
                foreach (TechId tid in Enum.GetValues(typeof(TechId)))
                    if (TechTree.Has(homeCity, tid)) homeTechs.Add((int)tid);
            }

            SnapshotCurrentPlanet();
            yield return null;

            double keepMinutes = root.Clock != null ? root.Clock.State.TotalMinutes : 0.0;
            long keepTicks = root.Clock != null ? root.Clock.State.TickCount : 0L;
            int keepSpeed = root.Clock != null ? Mathf.Max(1, root.Clock.State.SpeedIndex) : 1;
            float keepFaith = root.Powers != null ? root.Powers.Faith : 80f;
            float keepFaithCap = root.Powers != null ? root.Powers.FaithCapacity : 200f;

            CurrentPlanetIndex = targetIndex;
            if (!isMoon) Universe30.SelectedPlanetIndex = targetIndex;
            if (isMoon) FirstMoonVisited90 = true;

            var sp = isMoon ? BuildMoonDescriptor90(targetIndex) : Universe30.SystemPlanets[targetIndex];
            var rec = GetRecord(targetIndex);
            rec.Visited = true;

            // Guarantee real lunar colony crew if SpaceProgram74 already landed on the Moon!
            if (hadLunarColony && !rec.Colonized && rec.PendingColonists.Count == 0)
            {
                string[] fNames = { "Олексій", "Марія", "Богдан", "Софія", "Тарас", "Ірина" };
                string[] lNames = { "Космонавт", "Зоряна", "Орбіта", "Селена", "Галактій", "Коваль" };
                for (int i = 0; i < lunarCrewCount; i++)
                {
                    rec.PendingColonists.Add(new ColonistPassenger90
                    {
                        FirstName = fNames[i % fNames.Length],
                        FamilyName = lNames[i % lNames.Length],
                        Gender = (i % 2 == 0) ? (int)Gender.Male : (int)Gender.Female,
                        AgeYears = 25f + i * 2f,
                        OriginSettlement = "Spaceport",
                        OriginSettlementId = -1,
                        SpeciesId = "human"
                    });
                }
                for (int ti = 0; ti < homeTechs.Count; ti++)
                    if (!rec.CarriedTechIds.Contains(homeTechs[ti])) rec.CarriedTechIds.Add(homeTechs[ti]);
            }

            var settings = root.World.Settings;
            bool isTargetHome = (targetIndex == HomePlanetIndex);
            Universe30.Set(settings, Universe30.Star, isTargetHome ? HomeMoonCount90 : Mathf.Clamp(sp.Moons, 0, 3));
            Universe30.ApplyCustomProfile(settings, ComputeEffectiveProfile(sp, rec), true);
            rec.LastRenderedTerra01 = rec.Terraforming01;
            rec.LastStageApplied90 = StageOf(rec.Terraforming01);

            PlanetBuilder.AlienPaletteActive90 = !isTargetHome;
            PlanetBuilder.AlienMain90 = sp.ColorMain;
            PlanetBuilder.AlienAccent90 = sp.ColorAccent;
            PlanetBuilder.AlienTerra01_90 = rec.Terraforming01;
            PlanetData.DryPlanet90 = !isTargetHome && rec.Terraforming01 < 0.50f;
            WildNature.SuppressVegetation90 = !isTargetHome && rec.Terraforming01 < 0.75f;
            var oceanTr = root.World.transform.Find("Ocean");
            if (oceanTr != null) oceanTr.gameObject.SetActive(!PlanetData.DryPlanet90);
            VillageLife.Graphics.EnvironmentFx.Instance?.SetPlanetEnvironment90(
                hasAtmosphere: isTargetHome || rec.Terraforming01 >= 0.25f,
                hasClouds: isTargetHome || rec.Terraforming01 >= 0.25f);

            // Phase 2: Async frame-spread planet mesh rebuild (1 chunk per frame while Warp Tunnel keeps animating at 60 FPS!)
            yield return root.World.Reseed30Async90(sp.Seed);

            WorldWonders90.Instance?.ClearForPlanetSwitch90();
            ColonyStructures90.Instance?.ClearAll90();
            VillageFootpaths91.Instance?.ClearAll91();
            SpaceProgram74.Instance?.ResetForNewWorld74();
            LunarProgram82.Instance?.ResetForNewWorld82();
            RoadAndCars76.Instance?.ResetForNewWorld76();
            Bridges80.Instance?.ResetForNewWorld80();
            PowerGrid78.Instance?.ResetForNewWorld78();
            NaturalEvents78.Instance?.ResetForNewWorld78();
            yield return null;

            bool restored = false;
            if (!string.IsNullOrEmpty(rec.SavedWorldJson))
            {
                try
                {
                    var loaded = JsonUtility.FromJson<SaveGame>(rec.SavedWorldJson);
                    if (loaded != null)
                    {
                        double savedMin = loaded.TotalMinutes;
                        loaded.TotalMinutes = keepMinutes;
                        loaded.TickCount = keepTicks;
                        loaded.SpeedIndex = keepSpeed;
                        loaded.Faith = keepFaith;
                        loaded.FaithCap = keepFaithCap;
                        restored = GameSession.Apply(loaded);
                        // Real background macro-sim aging when returning to a planet after time passed!
                        if (restored && keepMinutes > savedMin + 60.0)
                        {
                            float yrs = Mathf.Clamp((float)((keepMinutes - savedMin) / (60.0 * 24.0 * 12.0)), 0f, 8f);
                            if (yrs > 0.05f)
                            {
                                foreach (var v in root.SettlementSystem.Villagers)
                                    if (v != null && v.Alive) v.AgeYears = Mathf.Min(72f, v.AgeYears + yrs);
                            }
                        }
                    }
                }
                catch (Exception e) { Debug.LogError("[MultiPlanet90] Restore error: " + e); }
            }

            if (!restored)
            {
                try { root.SettlementSystem.ClearAll(); } catch { }
                AnimalManager.Instance?.ClearAll();
                if (root.Clock != null)
                {
                    root.Clock.State.TotalMinutes = keepMinutes;
                    root.Clock.State.TickCount = keepTicks;
                    root.Clock.State.SetSpeedIndex(keepSpeed);
                }
                if (root.Powers != null)
                {
                    root.Powers.SetFaithCap(keepFaithCap);
                    root.Powers.SetFaith(keepFaith);
                }
                if (root.CameraRig != null)
                {
                    var human = SpeciesRegistry.Get("human");
                    Vector3 viewDir = SiteEvaluator.FindGoodSite(root.World.Data, human, new System.Random(sp.Seed), 200, out _);
                    root.CameraRig.Teleport(viewDir, root.CameraRig.RegionAltitude * 1.15f);
                }
                SeasonSystem.Instance?.SyncImmediately68();
            }

            if (!isTargetHome)
            {
                if (!CanSpawnWildAnimals90()) AnimalManager.Instance?.ClearAll();
                else AnimalManager.Instance?.CullUnderwaterAnimals90();
                root.SettlementSystem.SyncColonyEnvironmentAndTech90(rec.CarriedTechIds);
            }

            // Stage 92: Self-heal any colonized moon/planet from older saves that landed with 0 residents!
            if (!isTargetHome && rec.Colonized && root.SettlementSystem.TotalPopulation == 0 && rec.PendingColonists.Count == 0)
            {
                string[] fNames = { "Олексій", "Марія", "Богдан", "Софія" };
                string[] lNames = { "Коваленко", "Бондар", "Ткаченко", "Мороз" };
                for (int i = 0; i < 4; i++)
                {
                    rec.PendingColonists.Add(new ColonistPassenger90
                    {
                        FirstName = fNames[i],
                        FamilyName = lNames[i],
                        Gender = i % 2,
                        AgeYears = 24f + i * 2f,
                        OriginSettlement = "Spaceport",
                        OriginSettlementId = -1,
                        SpeciesId = "human"
                    });
                }
            }

            if (rec.PendingColonists.Count > 0)
                LandPendingColonists(root, sp, rec);

            DeliverPendingCargoAndArk90(root, rec);

            if (!isTargetHome)
                ColonyStructures90.Instance?.SyncColonyStructures90(rec);

            Notifications.Post(Loc.T(
                $"Прибуття на «{sp.Name}»" + (isTargetHome ? " (Рідна планета)" : $" (Тераформинг {Mathf.RoundToInt(rec.Terraforming01 * 100f)}%)"),
                $"Arrived at «{sp.Name}»" + (isTargetHome ? " (Home Planet)" : $" (Terraforming {Mathf.RoundToInt(rec.Terraforming01 * 100f)}%)")));

            // Phase 3: smooth fade-out into the newly loaded planet (~0.45s)
            float f = 0.45f;
            while (f > 0f)
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                f -= dt;
                _warpAlpha90 = Mathf.Clamp01(f / 0.45f);
                _warpPhase90 += dt;
                yield return null;
            }
            _warpAlpha90 = 0f;
            _warpActive90 = false;
        }

        public void SwitchToHomePlanet()
        {
            EnsureSystemInitialized();
            if (HomePlanetIndex >= 0) SwitchToPlanet(HomePlanetIndex);
        }

        static int StageOf(float t) => t >= 0.80f ? 4 : t >= 0.75f ? 3 : t >= 0.50f ? 2 : t >= 0.25f ? 1 : 0;

        Universe30.PlanetProfile86 ComputeEffectiveProfile(Universe30.SolarPlanet sp, PlanetRecord90 rec)
        {
            if (rec.PlanetIndex == HomePlanetIndex) return sp.Profile;
            float t = Mathf.Clamp01(rec.Terraforming01);
            float seaLevel = t < 0.50f ? -0.95f : Mathf.Lerp(-0.30f, 0.08f, Mathf.InverseLerp(0.50f, 1.0f, t));
            float moisture = t < 0.50f ? -0.50f : Mathf.Lerp(-0.22f, 0.12f, Mathf.InverseLerp(0.50f, 1.0f, t));
            float barrenTemp = sp.Kind == Universe30.PlanetKind.Molten ? 22f
                             : sp.Kind == Universe30.PlanetKind.Tundra ? -24f
                             : sp.Profile.TempOffset + (sp.Kind == Universe30.PlanetKind.Arid ? 10f : -8f);
            return new Universe30.PlanetProfile86
            {
                SeaLevelBias = seaLevel,
                ContinentFrequency = sp.Profile.ContinentFrequency,
                LandHeight = sp.Profile.LandHeight,
                TempOffset = Mathf.Lerp(barrenTemp, 0f, t),
                MoistureBias = moisture,
                SeasonalAmplitude = Mathf.Lerp(sp.Profile.SeasonalAmplitude, 10f, t)
            };
        }

        // ---- Spaceport Mission Launch APIs ----

        public bool LaunchColonistMission90(int targetIndex, int desiredCount, List<int> specificVillagerIds, out string status, SettlementData explicitPortCity = null)
        {
            EnsureSystemInitialized();
            status = "";
            bool isMoon = IsMoonIndex90(targetIndex);
            if (targetIndex == HomePlanetIndex || (!isMoon && (targetIndex < 0 || targetIndex >= Universe30.SystemPlanets.Count)))
            {
                status = Loc.T("Оберіть супутник або планету системи.", "Select a moon or planet in the system.");
                return false;
            }
            var sp = isMoon ? BuildMoonDescriptor90(targetIndex) : Universe30.SystemPlanets[targetIndex];
            if (!IsLandable(sp)) { status = Loc.T("Газовий гігант непридатний для посадки.", "Cannot land on a gas giant."); return false; }
            if (!IsOnHomePlanet) { status = Loc.T("Експедиції стартують із Космодрому Рідної планети.", "Expeditions launch from a Spaceport on the Home Planet."); return false; }

            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return false;

            SettlementData portCity = explicitPortCity;
            if (portCity == null)
            {
                foreach (var s in root.SettlementSystem.Settlements)
                {
                    if (s == null || s.Population < 8) continue;
                    for (int i = 0; i < s.Buildings.Count; i++)
                    {
                        var b = s.Buildings[i];
                        if (b != null && !b.UnderConstruction && b.Type == BuildingType.Spaceport)
                        {
                            if (portCity == null || s.Population > portCity.Population) portCity = s;
                            break;
                        }
                    }
                }
            }
            if (portCity == null)
            {
                status = Loc.T("Потрібен збудований Космодром і щонайменше 8 мешканців у місті.", "Need a built Spaceport and at least 8 residents.");
                return false;
            }

            var chosen = new List<VillagerData>();
            if (specificVillagerIds != null && specificVillagerIds.Count > 0)
            {
                for (int i = 0; i < specificVillagerIds.Count; i++)
                {
                    var v = root.SettlementSystem.GetVillager(specificVillagerIds[i]);
                    if (v != null && v.Alive && !v.Possessed && !v.Carried && v.SettlementId == portCity.Id)
                        chosen.Add(v);
                }
            }
            else
            {
                var males = new List<VillagerData>();
                var females = new List<VillagerData>();
                foreach (var v in root.SettlementSystem.Villagers)
                {
                    if (v == null || !v.Alive || v.SettlementId != portCity.Id || v.Possessed || v.Carried) continue;
                    var spDef = SpeciesRegistry.Get(v.SpeciesId);
                    if (spDef.StageOf(v.AgeYears) < LifeStage.Adult) continue;
                    if (v.Gender == Gender.Male) males.Add(v); else females.Add(v);
                }
                int maxSend = Mathf.Min(desiredCount, Mathf.Max(0, portCity.Population - 6));
                int pairs = Mathf.Min(maxSend / 2, Mathf.Min(males.Count, females.Count));
                for (int i = 0; i < pairs; i++) { chosen.Add(males[i]); chosen.Add(females[i]); }
            }

            if (chosen.Count < 2)
            {
                status = Loc.T("Потрібно щонайменше 2 дорослих колоністи (у місті має лишитись хоча б 6 людей).",
                               "Need at least 2 adult colonists (at least 6 must remain in the home city).");
                return false;
            }

            var rec = GetRecord(targetIndex);
            var names = new List<string>();
            Vector3 padDir = portCity.Center.normalized;
            for (int bi = 0; bi < portCity.Buildings.Count; bi++)
                if (portCity.Buildings[bi] != null && !portCity.Buildings[bi].UnderConstruction && portCity.Buildings[bi].Type == BuildingType.Spaceport)
                { padDir = portCity.Buildings[bi].Position.normalized; break; }

            // Carry technologies from the departing colonists' settlement
            foreach (TechId tid in Enum.GetValues(typeof(TechId)))
                if (TechTree.Has(portCity, tid) && !rec.CarriedTechIds.Contains((int)tid))
                    rec.CarriedTechIds.Add((int)tid);

            for (int i = 0; i < chosen.Count; i++) names.Add(chosen[i].FullName);
            rec.Colonized = true;
            if (isMoon) FirstMoonVisited90 = true;

            // Stage 90: Physical boarding + real 3D rocket liftoff from the Home Planet Spaceport!
            StartCoroutine(BoardAndLaunchColonistsCoroutine90(root, portCity, padDir, chosen, rec, sp.Name));

            AudioManager.Play2D(AudioManager.Sfx.Chime);
            string listTxt = string.Join(", ", names.GetRange(0, Mathf.Min(3, names.Count))) + (names.Count > 3 ? "..." : "");
            status = Loc.T(
                $"Посадка на ракету в «{portCity.Name}» до «{sp.Name}»! Колоністи ({chosen.Count}): {listTxt}.",
                $"Boarding rocket at «{portCity.Name}» for «{sp.Name}»! Colonists ({chosen.Count}): {listTxt}.");
            Notifications.Post(status, padDir);
            return true;
        }

        System.Collections.IEnumerator BoardAndLaunchColonistsCoroutine90(GameRoot root, SettlementData portCity, Vector3 padDir, List<VillagerData> chosen, PlanetRecord90 rec, string targetName)
        {
            // Guide chosen colonists toward the Spaceport pad for ~2.6s so the player visibly sees them board!
            float t = 0f;
            float R = root.World != null && root.World.Data != null ? root.World.Data.Radius : 220f;
            while (t < 2.6f)
            {
                float dt = Time.deltaTime;
                t += dt;
                for (int i = 0; i < chosen.Count; i++)
                {
                    var v = chosen[i];
                    if (v == null || !v.Alive) continue;
                    v.Destination = padDir;
                    v.Position = SphericalMath.MoveTowards(v.Position, padDir, 4.5f * dt / R);
                    v.Action = ActionType.MoveOrder;
                    v.Phase = ActionPhase.Moving;
                }
                yield return null;
            }

            // Check diplomatic alliance/friendship with the existing colony's home city on the Home Planet!
            bool alliedExisting = (rec.PrimaryOriginSettlementId90 < 0 || rec.PrimaryOriginSettlementId90 == portCity.Id);
            if (!alliedExisting && portCity.Contacts != null && portCity.ContactRelations != null)
            {
                int ci = portCity.Contacts.IndexOf(rec.PrimaryOriginSettlementId90);
                if (ci >= 0 && ci < portCity.ContactRelations.Count && portCity.ContactRelations[ci] >= 20f)
                    alliedExisting = true;
            }
            // Board colonists into the rocket & remove from Home Planet
            for (int i = 0; i < chosen.Count; i++)
            {
                var v = chosen[i];
                if (v == null || !v.Alive) continue;
                rec.PendingColonists.Add(new ColonistPassenger90
                {
                    FirstName = v.FirstName,
                    FamilyName = v.FamilyName,
                    Gender = (int)v.Gender,
                    AgeYears = v.AgeYears,
                    SkillXp = v.SkillXp != null ? (float[])v.SkillXp.Clone() : null,
                    OriginSettlement = portCity.Name,
                    OriginSettlementId = portCity.Id,
                    SpeciesId = string.IsNullOrEmpty(v.SpeciesId) ? "human" : v.SpeciesId,
                    AlliedWithExisting90 = alliedExisting
                });
                root.SettlementSystem.RemoveDepartedColonist90(v);
            }

            // Ignite & blast the real 3D rocket off the Spaceport pad into space!
            if (IsOnHomePlanet)
            {
                ColonyStructures90.Instance?.SpawnRocketLiftoff90(padDir, false);
                SnapshotCurrentPlanet();
            }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            Notifications.Post(Loc.T(
                $"СТАРТ! Ракета з «{portCity.Name}» злетіла до «{targetName}» ({chosen.Count} колоністів на борту)!",
                $"LIFTOFF! Rocket from «{portCity.Name}» blasted off to «{targetName}» ({chosen.Count} colonists aboard)!"), padDir);
        }

        public bool LaunchColonistRocket(int targetIndex, int desiredCount, out string status)
            => LaunchColonistMission90(targetIndex, desiredCount, null, out status);

        public bool LaunchCargoRocket90(int targetIndex, out string status)
        {
            EnsureSystemInitialized();
            status = "";
            var rec = GetRecord(targetIndex);
            if (rec == null || targetIndex == HomePlanetIndex) { status = Loc.T("Оберіть колонію.", "Select a colony."); return false; }
            var root = GameRoot.Instance;
            if (!IsOnHomePlanet || root == null || root.SettlementSystem == null) { status = Loc.T("Запуск лише з Рідної планети.", "Launch from Home Planet only."); return false; }
            SettlementData src = null;
            foreach (var s in root.SettlementSystem.Settlements)
                if (s != null && s.Stock != null && s.Stock.Food >= 40f && s.Stock.Wood >= 30f) { src = s; break; }
            if (src == null) { status = Loc.T("Потрібно хоча б 40 їжі та 30 дерева на складі.", "Need at least 40 food and 30 wood in storage."); return false; }
            for (int fi = 0; fi < 40 && src.Stock.TakeFood(out _); fi++) { }
            src.Stock.Wood = Mathf.Max(0f, src.Stock.Wood - 30f);
            rec.PendingCargoFood90 += 50f;
            rec.PendingCargoMaterials90 += 40f;
            Vector3 cargoPad = src.Center.normalized;
            for (int bi = 0; bi < src.Buildings.Count; bi++)
                if (src.Buildings[bi] != null && !src.Buildings[bi].UnderConstruction && src.Buildings[bi].Type == BuildingType.Spaceport)
                { cargoPad = src.Buildings[bi].Position.normalized; break; }
            ColonyStructures90.Instance?.SpawnRocketLiftoff90(cargoPad, true);
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            status = Loc.T($"Вантажна ракета з їжею та матеріалами полетіла до «{rec.PlanetName}»!", $"Cargo rocket with food & materials launched to «{rec.PlanetName}»!");
            Notifications.Post(status, cargoPad);
            return true;
        }

        /// <summary>Launches an unmanned 6-wheel reconnaissance rover to a dead planet/moon (+6% survey boost &amp; real 3D rover on surface!).</summary>
        public bool LaunchUnmannedProbe90(int targetIndex, out string status)
        {
            EnsureSystemInitialized();
            status = "";
            var rec = GetRecord(targetIndex);
            if (rec == null || targetIndex == HomePlanetIndex) { status = Loc.T("Оберіть супутник або планету.", "Select a moon or planet."); return false; }
            if (rec.Probed90) { status = Loc.T("На цій планеті вже працює безпілотний зонд.", "An unmanned probe is already operating on this world."); return false; }
            var root = GameRoot.Instance;
            if (!IsOnHomePlanet || root == null || root.SettlementSystem == null) { status = Loc.T("Запуск зонду лише з Рідної планети.", "Launch probes from Home Planet only."); return false; }
            SettlementData port = null;
            Vector3 padDir = Vector3.up;
            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Buildings == null) continue;
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                    if (s.Buildings[bi] != null && !s.Buildings[bi].UnderConstruction && s.Buildings[bi].Type == BuildingType.Spaceport)
                    { port = s; padDir = s.Buildings[bi].Position.normalized; break; }
                if (port != null) break;
            }
            if (port == null) { status = Loc.T("Потрібен збудований Космодром.", "Need a built Spaceport."); return false; }
            rec.Probed90 = true;
            if (rec.Terraforming01 < 0.06f) rec.Terraforming01 = 0.06f;
            ColonyStructures90.Instance?.SpawnRocketLiftoff90(padDir, true);
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            status = Loc.T($"Безпілотний ровер запущено на «{rec.PlanetName}»! (+6% розвідки)", $"Unmanned rover launched to «{rec.PlanetName}»! (+6% survey)");
            Notifications.Post(status, padDir);
            return true;
        }

        /// <summary>Spends mined exotic colony minerals (Titanium, Helium-3, Cryo-crystals, Iridium) on permanent planetary futuristic upgrades!</summary>
        public bool PurchaseExoticUpgrade90(ExoticMineral90 m, out string status)
        {
            status = "";
            const float cost = 30f;
            switch (m)
            {
                case ExoticMineral90.Titanium:
                    if (UpgradeTitanium90) { status = Loc.T("Вже активовано!", "Already unlocked!"); return false; }
                    if (GlobalTitanium90 < cost) { status = Loc.T($"Потрібно {cost:0} Титану.", $"Need {cost:0} Titanium."); return false; }
                    GlobalTitanium90 -= cost; UpgradeTitanium90 = true;
                    status = Loc.T("Активовано «Титанові мега-конструкції»: +35% до будівництва та виробництва!", "Unlocked «Titanium Megastructures»: +35% build & production speed!");
                    break;
                case ExoticMineral90.Helium3:
                    if (UpgradeHelium3_90) { status = Loc.T("Вже активовано!", "Already unlocked!"); return false; }
                    if (GlobalHelium3_90 < cost) { status = Loc.T($"Потрібно {cost:0} Гелію-3.", $"Need {cost:0} Helium-3."); return false; }
                    GlobalHelium3_90 -= cost; UpgradeHelium3_90 = true;
                    status = Loc.T("Активовано «Термоядерний реактор (Гелій-3)»: +50% до швидкості тераформингу!", "Unlocked «Helium-3 Fusion»: +50% terraforming speed!");
                    break;
                case ExoticMineral90.CryoCrystals:
                    if (UpgradeCryo90) { status = Loc.T("Вже активовано!", "Already unlocked!"); return false; }
                    if (GlobalCryo90 < cost) { status = Loc.T($"Потрібно {cost:0} Кріо-кристалів.", $"Need {cost:0} Cryo-crystals."); return false; }
                    GlobalCryo90 -= cost; UpgradeCryo90 = true;
                    status = Loc.T("Активовано «Кріо-квантові лабораторії»: +45% до швидкості досліджень!", "Unlocked «Cryo-Quantum Labs»: +45% research speed!");
                    break;
                case ExoticMineral90.Iridium:
                    if (UpgradeIridium90) { status = Loc.T("Вже активовано!", "Already unlocked!"); return false; }
                    if (GlobalIridium90 < cost) { status = Loc.T($"Потрібно {cost:0} Іридію.", $"Need {cost:0} Iridium."); return false; }
                    GlobalIridium90 -= cost; UpgradeIridium90 = true;
                    if (GameRoot.Instance != null && GameRoot.Instance.Powers != null)
                        GameRoot.Instance.Powers.SetFaithCap(GameRoot.Instance.Powers.FaithCapacity + 25f);
                    status = Loc.T("Активовано «Іридієві двигуни»: +40% видобутку мінералів і +25 до макс. Віри!", "Unlocked «Iridium Drives»: +40% mineral mining & +25 Max Faith!");
                    break;
            }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            Notifications.Post("✦ " + status);
            return true;
        }

        public bool LaunchArkRocket90(int targetIndex, bool includeBirds, out string status)
        {
            EnsureSystemInitialized();
            status = "";
            var rec = GetRecord(targetIndex);
            if (rec == null || targetIndex == HomePlanetIndex) { status = Loc.T("Оберіть планету.", "Select a planet."); return false; }
            if (rec.Terraforming01 < 0.75f)
            {
                int pct = Mathf.RoundToInt(rec.Terraforming01 * 100f);
                status = Loc.T($"Ковчег тварин/птахів можливий лише при 75%+ тераформингу (зараз {pct}%).",
                               $"Animal & Bird Ark requires 75%+ terraforming (currently {pct}%).");
                return false;
            }
            rec.AnimalsImported90 = true;
            rec.PendingArkAnimals90 = true;
            if (includeBirds) { rec.BirdsImported90 = true; rec.PendingArkBirds90 = true; }
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            status = Loc.T(
                includeBirds ? $"Ковчег із тваринами та птахами вилетів на «{rec.PlanetName}»!" : $"Ковчег із тваринами вилетів на «{rec.PlanetName}»!",
                includeBirds ? $"Animal & Bird Ark launched to «{rec.PlanetName}»!" : $"Animal Ark launched to «{rec.PlanetName}»!");
            Notifications.Post(status);
            return true;
        }

        public bool ReturnColonistsHome90(int count, out string status)
        {
            status = "";
            if (IsOnHomePlanet) { status = Loc.T("Ви вже на Рідній планеті.", "Already on the Home Planet."); return false; }
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || root.SettlementSystem.TotalPopulation < count + 2)
            {
                status = Loc.T("У колонії має лишитись хоча б 2 мешканці.", "At least 2 colonists must remain in the colony.");
                return false;
            }
            var homeRec = GetRecord(HomePlanetIndex);
            int sent = 0;
            var toRemove = new List<VillagerData>();
            foreach (var v in root.SettlementSystem.Villagers)
            {
                if (sent >= count) break;
                if (v == null || !v.Alive || v.Possessed || v.Carried) continue;
                homeRec.PendingColonists.Add(new ColonistPassenger90
                {
                    FirstName = v.FirstName, FamilyName = v.FamilyName, Gender = (int)v.Gender,
                    AgeYears = v.AgeYears, SkillXp = v.SkillXp != null ? (float[])v.SkillXp.Clone() : null,
                    OriginSettlement = CurrentPlanetName(), OriginSettlementId = -1,
                    SpeciesId = string.IsNullOrEmpty(v.SpeciesId) ? "human" : v.SpeciesId
                });
                toRemove.Add(v);
                sent++;
            }
            for (int i = 0; i < toRemove.Count; i++) root.SettlementSystem.RemoveDepartedColonist90(toRemove[i]);
            if (root.SettlementSystem.Settlements.Count > 0)
                ColonyStructures90.Instance?.SpawnRocketLiftoff90(root.SettlementSystem.Settlements[0].Center.normalized, false);
            AudioManager.Play2D(AudioManager.Sfx.Chime);
            status = Loc.T($"Зворотний рейс! {sent} колоністів повертаються на Рідну планету.", $"Return flight! {sent} colonists are heading back to the Home Planet.");
            Notifications.Post(status);
            return true;
        }

        void LandPendingColonists(GameRoot root, Universe30.SolarPlanet sp, PlanetRecord90 rec)
        {
            // Allied/friendly home settlements merge into one colony; rivals/neutrals found competing colonies!
            int incomingOrigin = rec.PendingColonists[0].OriginSettlementId;
            bool mergeIntoExisting = root.SettlementSystem.Settlements.Count > 0 &&
                (incomingOrigin < 0 || rec.PrimaryOriginSettlementId90 < 0 || incomingOrigin == rec.PrimaryOriginSettlementId90 || rec.PendingColonists[0].AlliedWithExisting90);

            Vector3 site;
            if (mergeIntoExisting)
            {
                site = root.SettlementSystem.Settlements[0].Center.normalized;
            }
            else
            {
                var rng = new System.Random(sp.Seed ^ (7919 + root.SettlementSystem.Settlements.Count * 1013));
                var humanDef = SpeciesRegistry.Get("human");
                site = SiteEvaluator.FindGoodSite(root.World.Data, humanDef, rng, 260, out _);
                if (root.SettlementSystem.Settlements.Count > 0)
                {
                    // Pick a competing colony site far enough from existing colony
                    for (int k = 0; k < 20; k++)
                    {
                        var cand = SiteEvaluator.FindGoodSite(root.World.Data, humanDef, rng, 60, out _);
                        if (Vector3.Angle(cand, root.SettlementSystem.Settlements[0].Center) > 35f) { site = cand; break; }
                    }
                }
            }
            if (rec.PrimaryOriginSettlementId90 < 0 && incomingOrigin >= 0)
                rec.PrimaryOriginSettlementId90 = incomingOrigin;

            // Spawn the real 3D Landing Module touchdown animation!
            ColonyStructures90.Instance?.SpawnLandingModule90(site);

            SettlementData colony = null;
            float R = root.World.Data.Radius;
            for (int i = 0; i < rec.PendingColonists.Count; i++)
            {
                var p = rec.PendingColonists[i];
                var spDef = SpeciesRegistry.TryGet(p.SpeciesId) ?? SpeciesRegistry.Get("human");
                float ang = i * (Mathf.PI * 2f / Mathf.Max(1, rec.PendingColonists.Count));
                Vector3 pos = SphericalMath.Rotate(site, Vector3.up, Mathf.Cos(ang) * 2.4f / R);
                pos = SphericalMath.Rotate(pos, Vector3.right, Mathf.Sin(ang) * 2.4f / R).normalized;
                if (root.World.Data.IsWater(pos)) pos = site;

                var v = root.SettlementSystem.CreateHuman(pos, (Gender)p.Gender, spDef, out _, true);
                if (v != null)
                {
                    if (!string.IsNullOrEmpty(p.FirstName)) v.FirstName = p.FirstName;
                    if (!string.IsNullOrEmpty(p.FamilyName)) v.FamilyName = p.FamilyName;
                    v.AgeYears = Mathf.Clamp(p.AgeYears, 18f, 55f);
                    if (p.SkillXp != null && v.SkillXp != null)
                    {
                        int n = Mathf.Min(p.SkillXp.Length, v.SkillXp.Length);
                        for (int k = 0; k < n; k++) v.SkillXp[k] = p.SkillXp[k];
                    }
                    if (colony == null) colony = root.SettlementSystem.GetSettlement(v.SettlementId);
                }
            }

            if (colony != null)
            {
                for (int i = 0; i < rec.CarriedTechIds.Count; i++)
                {
                    var tid = (TechId)rec.CarriedTechIds[i];
                    if (!TechTree.Has(colony, tid)) colony.Techs.Add((int)tid);
                }
                if (colony.Stock != null)
                {
                    colony.Stock.Wood += 50f;
                    colony.Stock.Stone += 40f;
                    colony.Stock.Steel += 22f;
                    colony.Stock.Concrete += 18f;
                    colony.Stock.AddFood(FoodKind.Bread, 70f);
                }
            }

            int landed = rec.PendingColonists.Count;
            rec.PendingColonists.Clear();
            rec.Colonized = true;
            rec.CachedPopulation = root.SettlementSystem.TotalPopulation;
            rec.CachedSettlements = root.SettlementSystem.Settlements.Count;

            if (root.CameraRig != null)
                root.CameraRig.FocusOn(site, root.CameraRig.SettlementAltitude * 1.15f);

            Notifications.Post(Loc.T(
                $"Посадковий модуль приземлився на «{sp.Name}»! Вийшли {landed} колоністів" + (mergeIntoExisting ? "." : " (засновано окрему колонію!)."),
                $"Landing module touched down on «{sp.Name}»! {landed} colonists emerged" + (mergeIntoExisting ? "." : " (competing colony founded!).")), site);
        }

        void DeliverPendingCargoAndArk90(GameRoot root, PlanetRecord90 rec)
        {
            if (root.SettlementSystem.Settlements.Count == 0) return;
            var mainCity = root.SettlementSystem.Settlements[0];
            if (rec.PendingCargoFood90 > 0.1f || rec.PendingCargoMaterials90 > 0.1f)
            {
                if (mainCity.Stock != null)
                {
                    mainCity.Stock.AddFood(FoodKind.Bread, rec.PendingCargoFood90);
                    mainCity.Stock.Wood += rec.PendingCargoMaterials90 * 0.6f;
                    mainCity.Stock.Steel += rec.PendingCargoMaterials90 * 0.4f;
                }
                rec.PendingCargoFood90 = 0f;
                rec.PendingCargoMaterials90 = 0f;
            }
            if (rec.PendingArkAnimals90 && AnimalManager.Instance != null)
            {
                rec.PendingArkAnimals90 = false;
                // Spawn a small founder herd that will reproduce naturally!
                AnimalManager.Instance.SpawnAnimals(mainCity.Center, AnimalKind.Deer, 3, false, mainCity.Id);
                AnimalManager.Instance.SpawnAnimals(mainCity.Center, AnimalKind.Sheep, 3, true, mainCity.Id);
                AnimalManager.Instance.SpawnAnimals(mainCity.Center, AnimalKind.Rabbit, 4, false, mainCity.Id);
                Notifications.Post(Loc.T("Ковчег доставив перших тварин! Популяція зростатиме природно.", "Ark delivered starter animals! Their population will grow naturally."));
            }
            if (rec.PendingArkBirds90)
            {
                rec.PendingArkBirds90 = false;
                Notifications.Post(Loc.T("У небі з'явилися перші завезені птахи!", "Imported birds have taken flight in the sky!"));
            }
        }

        void Update()
        {
            if (_warpActive90)
                _warpPhase90 += Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (!GameSession.Live30) return;
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.Clock.State.IsPaused || root.SettlementSystem == null) return;

            // 2. Daily Background Macro-Simulation for all inactive colonized planets & moons!
            int today = root.Clock.State.Day;
            if (_lastMacroDay90 < 0) _lastMacroDay90 = today;
            if (today > _lastMacroDay90)
            {
                int daysPassed = Mathf.Clamp(today - _lastMacroDay90, 1, 5);
                _lastMacroDay90 = today;
                TickBackgroundMacroSim90(daysPassed);
            }

            // 3. Autonomous Home-Planet Rocket Launch (villagers can launch their own expeditions when ready!)
            if (IsOnHomePlanet)
            {
                _autoLaunchTimer90 -= Time.deltaTime;
                if (_autoLaunchTimer90 <= 0f)
                {
                    _autoLaunchTimer90 = 75f;
                    TryAutonomousVillagerLaunch90(root);
                }
                return;
            }

            // 4. Active Colony Terraforming Progression & Automatic 4-Stage Surface Refresh (NO manual button!)
            _tickTimer += Time.deltaTime;
            if (_tickTimer < 2.0f) return;
            _tickTimer = 0f;

            var rec = GetRecord(CurrentPlanetIndex);
            if (rec == null) return;
            rec.CachedPopulation = root.SettlementSystem.TotalPopulation;
            rec.CachedSettlements = root.SettlementSystem.Settlements.Count;
            if (rec.CachedPopulation <= 0) return;

            int builtCount = 0;
            int realGenCount = 0;
            int realMineCount = 0;
            bool hasOxy = false, hasAtmo = false, hasWater = false, hasBio = false;
            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Population <= 0) continue;
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b == null || b.UnderConstruction || b.Burned) continue;
                    builtCount++;
                    if (b.Type == BuildingType.AtmosphereGenerator || b.Type == BuildingType.OxygenGenerator ||
                        b.Type == BuildingType.WaterGenerator || b.Type == BuildingType.SolarStation)
                        realGenCount++;
                    if (b.Type == BuildingType.ExoticMine) realMineCount++;
                }
                if (TechTree.Has(s, TechId.OxygenGenerator)) hasOxy = true;
                if (TechTree.Has(s, TechId.AtmosphericEngineering)) hasAtmo = true;
                if (TechTree.Has(s, TechId.WaterGenerator)) hasWater = true;
                if (TechTree.Has(s, TechId.BiosphereGenesis)) hasBio = true;
            }

            // Live exotic mining from real built ExoticMine buildings on this colony!
            if (realMineCount > 0)
            {
                float gain = realMineCount * 0.45f * (UpgradeIridium90 ? 1.40f : 1f) * Mathf.Clamp(root.Clock.State.Speed, 1f, 8f);
                var m = MineralForBody90(CurrentPlanetIndex);
                switch (m)
                {
                    case ExoticMineral90.Helium3: GlobalHelium3_90 += gain; break;
                    case ExoticMineral90.CryoCrystals: GlobalCryo90 += gain; break;
                    case ExoticMineral90.Iridium: GlobalIridium90 += gain; break;
                    default: GlobalTitanium90 += gain; break;
                }
            }

            // Colonists with their real built 3D generators organically terraform the planet!
            if (rec.Terraforming01 < 1f)
            {
                float cap = hasBio ? 1.0f : hasWater ? 0.85f : hasAtmo ? 0.60f : hasOxy ? 0.35f : 0.30f;
                float genBonus = realGenCount * 0.0028f + 0.0012f;
                float speed = (0.0018f + builtCount * 0.0003f + genBonus) * (UpgradeHelium3_90 ? 1.50f : 1f) * Mathf.Clamp(root.Clock.State.Speed, 1f, 8f);
                if (rec.Terraforming01 < cap)
                    rec.Terraforming01 = Mathf.Min(cap, rec.Terraforming01 + speed);
            }

            // Automatic 4-stage visual refresh when crossing 25% / 50% / 75% / 80%!
            int newStage = StageOf(rec.Terraforming01);
            if (newStage > rec.LastStageApplied90)
            {
                rec.LastStageApplied90 = newStage;
                ApplyTerraformingSurfaceNow();
                ColonyStructures90.Instance?.SyncColonyStructures90(rec);
                string stageMsg = newStage == 1 ? Loc.T("Етап 1 (25%): з'явилася атмосфера та хмари!", "Stage 1 (25%): atmosphere & clouds formed!")
                                : newStage == 2 ? Loc.T("Етап 2 (50%): з'явилася вода та океани!", "Stage 2 (50%): water & oceans formed!")
                                : newStage == 3 ? Loc.T("Етап 3 (75%): проростає унікальна флора! Можна запускати Ковчег тварин і птахів.", "Stage 3 (75%): alien flora emerging! Animal & Bird Ark unlocked.")
                                : Loc.T("Етап 4 (80%+): ПЛАНЕТА ПРИДАТНА! Купол розібрано, скафандри знято, сили Бога розблоковані!", "Stage 4 (80%+): PLANET HABITABLE! Dome dismantled, spacesuits off, God powers unlocked!");
                Notifications.Post($"✦ {rec.PlanetName}: {stageMsg}");
            }
        }

        void TickBackgroundMacroSim90(int daysPassed)
        {
            EnsureSystemInitialized();
            foreach (var kv in _records)
            {
                if (kv.Key == CurrentPlanetIndex || kv.Key == HomePlanetIndex) continue;
                var rec = kv.Value;
                if (!rec.Colonized || rec.CachedPopulation <= 0) continue;

                // Population growth & terraforming in background
                if (rec.CachedPopulation < 80 && UnityEngine.Random.value < 0.35f * daysPassed)
                    rec.CachedPopulation++;
                if (rec.Terraforming01 < 1f)
                    rec.Terraforming01 = Mathf.Min(1f, rec.Terraforming01 + 0.018f * daysPassed);

                // Mine unique exotic mineral & periodically ship cargo to Home Planet!
                float mined = (1.5f + rec.CachedPopulation * 0.15f) * daysPassed;
                rec.MinedExotic90 += mined;
                if (rec.MinedExotic90 >= 15f)
                {
                    float shipped = rec.MinedExotic90;
                    rec.MinedExotic90 = 0f;
                    var m = MineralForBody90(kv.Key);
                    switch (m)
                    {
                        case ExoticMineral90.Helium3: GlobalHelium3_90 += shipped; break;
                        case ExoticMineral90.CryoCrystals: GlobalCryo90 += shipped; break;
                        case ExoticMineral90.Iridium: GlobalIridium90 += shipped; break;
                        default: GlobalTitanium90 += shipped; break;
                    }
                    // Stage 90 (report 131134): ONLY deliver & notify when a living Home settlement actually has a built Spaceport!
                    if (IsOnHomePlanet && GameRoot.Instance != null && GameRoot.Instance.SettlementSystem != null)
                    {
                        SettlementData homePort = null;
                        foreach (var hs in GameRoot.Instance.SettlementSystem.Settlements)
                        {
                            if (hs == null || hs.Erased || hs.Population <= 0 || hs.Buildings == null) continue;
                            for (int bi = 0; bi < hs.Buildings.Count; bi++)
                                if (hs.Buildings[bi] != null && !hs.Buildings[bi].UnderConstruction && !hs.Buildings[bi].Burned && hs.Buildings[bi].Type == BuildingType.Spaceport)
                                { homePort = hs; break; }
                            if (homePort != null) break;
                        }
                        if (homePort != null)
                        {
                            if (homePort.Stock != null) { homePort.Stock.Steel += shipped * 0.4f; homePort.Stock.Concrete += shipped * 0.3f; }
                            Notifications.Post(Loc.T(
                                $"Вантажна ракета з «{rec.PlanetName}» доставила +{shipped:0} {MineralName90(m)} на Космодром «{homePort.Name}»!",
                                $"Cargo rocket from «{rec.PlanetName}» delivered +{shipped:0} {MineralName90(m)} to «{homePort.Name}» Spaceport!"));
                        }
                    }
                }
            }
        }

        void TryAutonomousVillagerLaunch90(GameRoot root)
        {
            // Stage 92: Any Home settlement with a built Spaceport, Rocketry/InterplanetaryFlight, and >= 10 people autonomously launches colonization expeditions!
            SettlementData richPort = null;
            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Population < 10 || (!TechTree.Has(s, TechId.Rocketry) && !TechTree.Has(s, TechId.InterplanetaryFlight))) continue;
                for (int i = 0; i < s.Buildings.Count; i++)
                    if (s.Buildings[i] != null && !s.Buildings[i].UnderConstruction && s.Buildings[i].Type == BuildingType.Spaceport) { richPort = s; break; }
                if (richPort != null) break;
            }
            if (richPort == null) return;
            var targets = GetColonizableTargets90();
            for (int i = 0; i < targets.Count; i++)
            {
                if (!targets[i].Colonized && targets[i].PendingColonists.Count == 0)
                {
                    LaunchColonistMission90(targets[i].PlanetIndex, 4, null, out _, richPort);
                    break;
                }
            }
        }

        public void ApplyTerraformingSurfaceNow()
        {
            if (IsOnHomePlanet) return;
            var rec = GetRecord(CurrentPlanetIndex);
            var root = GameRoot.Instance;
            if (rec == null || root == null || root.World == null) return;
            var sp = IsMoonIndex90(CurrentPlanetIndex) ? BuildMoonDescriptor90(CurrentPlanetIndex) : Universe30.SystemPlanets[CurrentPlanetIndex];

            SnapshotCurrentPlanet();
            PlanetBuilder.AlienPaletteActive90 = true;
            PlanetBuilder.AlienMain90 = sp.ColorMain;
            PlanetBuilder.AlienAccent90 = sp.ColorAccent;
            PlanetBuilder.AlienTerra01_90 = rec.Terraforming01;
            PlanetData.DryPlanet90 = rec.Terraforming01 < 0.50f;
            WildNature.SuppressVegetation90 = rec.Terraforming01 < 0.75f;
            var oceanTr = root.World.transform.Find("Ocean");
            if (oceanTr != null) oceanTr.gameObject.SetActive(!PlanetData.DryPlanet90);
            VillageLife.Graphics.EnvironmentFx.Instance?.SetPlanetEnvironment90(
                hasAtmosphere: rec.Terraforming01 >= 0.25f,
                hasClouds: rec.Terraforming01 >= 0.25f);
            Universe30.ApplyCustomProfile(root.World.Settings, ComputeEffectiveProfile(sp, rec), true);
            rec.LastRenderedTerra01 = rec.Terraforming01;
            root.World.Reseed30(sp.Seed);
            if (!string.IsNullOrEmpty(rec.SavedWorldJson))
            {
                var loaded = JsonUtility.FromJson<SaveGame>(rec.SavedWorldJson);
                if (loaded != null) GameSession.Apply(loaded);
            }
            if (!CanSpawnWildAnimals90()) AnimalManager.Instance?.ClearAll();
            else AnimalManager.Instance?.CullUnderwaterAnimals90();
            root.SettlementSystem.SyncColonyEnvironmentAndTech90(rec.CarriedTechIds);
            ColonyStructures90.Instance?.SyncColonyStructures90(rec);
        }

        void OnGUI()
        {
            if (_warpActive90 && _warpAlpha90 > 0.005f)
                DrawWarpTunnel90();
        }

        static void EnsureWarpTextures90()
        {
            if (_warpBlackTex90 == null)
            {
                _warpBlackTex90 = new Texture2D(1, 1);
                _warpBlackTex90.SetPixel(0, 0, Color.white);
                _warpBlackTex90.Apply();
            }
            if (_warpGlowTex90 == null)
            {
                const int sz = 128;
                _warpGlowTex90 = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < sz; y++)
                    for (int x = 0; x < sz; x++)
                    {
                        float dx = (x + 0.5f) / sz * 2f - 1f;
                        float dy = (y + 0.5f) / sz * 2f - 1f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - r);
                        a = a * a * a; // silky radial Gaussian-like falloff (ZERO hard square edges!)
                        _warpGlowTex90.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                    }
                _warpGlowTex90.Apply();
            }
            if (_warpStreakTex90 == null)
            {
                const int sw = 64, sh = 16;
                _warpStreakTex90 = new Texture2D(sw, sh, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < sh; y++)
                {
                    float vy = 1f - Mathf.Abs((y + 0.5f) / sh * 2f - 1f);
                    vy = vy * vy;
                    for (int x = 0; x < sw; x++)
                    {
                        float vx = (x + 0.5f) / sw; // soft tail (0) -> bright comet head (1)
                        float a = Mathf.Pow(vx, 1.8f) * (1f - Mathf.Max(0f, (vx - 0.90f) * 10f)) * vy;
                        _warpStreakTex90.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
                    }
                }
                _warpStreakTex90.Apply();
            }
        }

        void DrawWarpTunnel90()
        {
            EnsureWarpTextures90();
            GUI.depth = -1200;
            float w = Screen.width, h = Screen.height;
            float alpha = _warpAlpha90;
            float u = _warpPhase90;
            var old = GUI.color;

            // Deep starless void base
            GUI.color = new Color(0.01f, 0.02f, 0.06f, alpha * 0.97f);
            GUI.DrawTexture(new Rect(0, 0, w, h), _warpBlackTex90);

            float cx = w * 0.5f, cy = h * 0.5f;
            float maxR = Mathf.Sqrt(cx * cx + cy * cy);

            // Soft smooth circular radial nebula glow (ZERO squares/rectangles!)
            float r1 = maxR * 0.95f;
            GUI.color = new Color(0.14f, 0.24f, 0.62f, alpha * 0.42f);
            GUI.DrawTexture(new Rect(cx - r1, cy - r1, r1 * 2f, r1 * 2f), _warpGlowTex90);

            float r2 = maxR * 0.52f * (0.94f + 0.06f * Mathf.Sin(u * 5f));
            GUI.color = new Color(0.38f, 0.78f, 1.00f, alpha * 0.34f);
            GUI.DrawTexture(new Rect(cx - r2, cy - r2, r2 * 2f, r2 * 2f), _warpGlowTex90);

            // 80 smooth tapered comet star-trails streaming outward at 60 FPS
            for (int i = 0; i < 80; i++)
            {
                float ang = i * 2.39996f + u * 0.18f;
                float phase = ((u * 1.65f + (i * 0.173f)) % 1f);
                float r0 = maxR * 0.04f + maxR * 0.92f * phase * phase;
                float len = 48f + 220f * phase;
                float thick = 3.5f + 5.5f * phase;
                float px = cx + Mathf.Cos(ang) * r0;
                float py = cy + Mathf.Sin(ang) * r0;
                float sAlpha = Mathf.Sin(phase * Mathf.PI) * alpha;
                Color c = (i % 4 == 0) ? new Color(0.48f, 0.90f, 1.0f, sAlpha)
                        : (i % 4 == 1) ? new Color(1.0f, 0.90f, 0.65f, sAlpha * 0.9f)
                        : (i % 4 == 2) ? new Color(0.76f, 0.58f, 1.0f, sAlpha * 0.85f)
                                       : new Color(0.96f, 0.98f, 1.0f, sAlpha);
                GUI.color = c;
                Matrix4x4 m = GUI.matrix;
                GUIUtility.RotateAroundPivot(ang * Mathf.Rad2Deg, new Vector2(px, py));
                GUI.DrawTexture(new Rect(px, py - thick * 0.5f, len, thick), _warpStreakTex90);
                GUI.matrix = m;
            }

            // Crisp destination label
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 28, fontStyle = FontStyle.Bold };
            string title = $"✦  {_warpTargetName90}  ✦";
            GUI.color = new Color(0f, 0f, 0f, alpha * 0.70f);
            GUI.Label(new Rect(2f, h * 0.5f - 22f, w, 48f), title, st);
            GUI.color = new Color(0.96f, 0.98f, 1f, alpha);
            GUI.Label(new Rect(0f, h * 0.5f - 24f, w, 48f), title, st);
            GUI.color = old;
        }

        // ---- Persistence sidecar per save slot ----
        static string SidecarPath(int slot) => Path.Combine(SaveSystem.SaveFolder, $"slot{slot}_planets90.json");
        static string MirrorKey(int slot) => $"VL_Planets90_slot{slot}";

        public void SaveToSlot90(int slot)
        {
            try
            {
                SnapshotCurrentPlanet();
                var blob = new MultiPlanetSaveBlob90
                {
                    HomePlanetIndex = HomePlanetIndex,
                    CurrentPlanetIndex = CurrentPlanetIndex,
                    FirstMoonVisited90 = FirstMoonVisited90,
                    GlobalTitanium90 = GlobalTitanium90,
                    GlobalHelium3_90 = GlobalHelium3_90,
                    GlobalCryo90 = GlobalCryo90,
                    GlobalIridium90 = GlobalIridium90,
                    UpgradeTitanium90 = UpgradeTitanium90,
                    UpgradeHelium3_90 = UpgradeHelium3_90,
                    UpgradeCryo90 = UpgradeCryo90,
                    UpgradeIridium90 = UpgradeIridium90
                };
                foreach (var kv in _records) blob.Records.Add(kv.Value);
                string json = JsonUtility.ToJson(blob, false);
                File.WriteAllText(SidecarPath(slot), json);
                SaveSystem.FlushWebGLPersistence75(MirrorKey(slot), json);
            }
            catch (Exception e) { Debug.LogError("[MultiPlanet90] Save failed: " + e); }
        }

        public void LoadFromSlot90(int slot)
        {
            ResetForNewWorld90();
            try
            {
                string path = SidecarPath(slot);
                string json = File.Exists(path) ? File.ReadAllText(path) : SaveSystem.TryReadMirror75(MirrorKey(slot));
                if (string.IsNullOrEmpty(json)) { EnsureSystemInitialized(); return; }
                var blob = JsonUtility.FromJson<MultiPlanetSaveBlob90>(json);
                if (blob != null)
                {
                    HomePlanetIndex = blob.HomePlanetIndex;
                    CurrentPlanetIndex = blob.CurrentPlanetIndex;
                    FirstMoonVisited90 = blob.FirstMoonVisited90;
                    GlobalTitanium90 = blob.GlobalTitanium90;
                    GlobalHelium3_90 = blob.GlobalHelium3_90;
                    GlobalCryo90 = blob.GlobalCryo90;
                    GlobalIridium90 = blob.GlobalIridium90;
                    UpgradeTitanium90 = blob.UpgradeTitanium90;
                    UpgradeHelium3_90 = blob.UpgradeHelium3_90;
                    UpgradeCryo90 = blob.UpgradeCryo90;
                    UpgradeIridium90 = blob.UpgradeIridium90;
                    for (int i = 0; i < blob.Records.Count; i++)
                        _records[blob.Records[i].PlanetIndex] = blob.Records[i];
                }
                EnsureSystemInitialized();
            }
            catch (Exception e) { Debug.LogError("[MultiPlanet90] Load failed: " + e); EnsureSystemInitialized(); }
        }
    }
}
