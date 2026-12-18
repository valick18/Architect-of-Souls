using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Rocketry
{
    /// <summary>
    /// Stage 74 (report 223323): End-game Rocketry, Spaceport resource loading, animated 3D Rocket Launch,
    /// and interactive Lunar Dome Colony on the nearest Moon with seamless Planet <-> Moon camera switching!
    /// </summary>
    public sealed class SpaceProgram74 : MonoBehaviour, IUiPanel
    {
        public static SpaceProgram74 Instance { get; private set; }
        public static bool IsViewingMoon => Instance != null && Instance._viewingMoon;
        public bool IsRocketInFlight90 => _launchingRocket != null;

        Planet _planet;
        SettlementManager _settlements;
        PlanetCamera _camera;
        SimulationClock _clock;

        // Rocket cargo loading state (Oil -> Refined Fuel + Batteries + Food + Wood + Stone)
        public float LoadedFood { get; private set; }
        public float LoadedWood { get; private set; }
        public float LoadedStone { get; private set; }
        public float LoadedFuel { get; private set; }
        public float LoadedBatteries { get; private set; }
        public const float NeedFood = 60f, NeedWood = 90f, NeedStone = 70f, NeedFuel = 40f, NeedBatteries = 20f;
        public float LoadProgress01 => Mathf.Clamp01((LoadedFood / NeedFood + LoadedWood / NeedWood + LoadedStone / NeedStone + LoadedFuel / NeedFuel + LoadedBatteries / NeedBatteries) / 5f);

        public bool ColonyFounded { get; private set; }
        public int ColonizedMoons { get; private set; }
        public int ActiveMoonIndex { get; private set; }
        static readonly string[] MoonNamesUk = { "Нова Селена", "Червоний Зеніт", "Лазурова Орбіта" };
        static readonly string[] MoonNamesEn = { "New Selene", "Crimson Zenith", "Azure Orbit" };
        static readonly Color[] MoonGroundColors = { new Color(0.56f, 0.57f, 0.60f), new Color(0.68f, 0.46f, 0.36f), new Color(0.46f, 0.56f, 0.70f) };
        public string ColonyName => Loc.IsEn ? MoonNamesEn[Mathf.Clamp(ActiveMoonIndex, 0, 2)] : MoonNamesUk[Mathf.Clamp(ActiveMoonIndex, 0, 2)];
        public float MoonFood { get; private set; } = 60f;
        public float MoonOxygen { get; private set; } = 100f;
        public int RocketsLaunched { get; private set; }
        int _lastHolidayYear = -1;
        float _moonExpeditionHours74;
        MeshRenderer _lunarGroundMr;

        sealed class MoonColonist
        {
            public string Name;
            public bool Female;
            public float Age;
            public GameObject Go;
            public CharacterRig Rig;
            public Vector3 Target;
            public float Wait;
            public float WalkPhase;
        }
        readonly List<MoonColonist> _colonists = new List<MoonColonist>();
        public int ColonistCount => _colonists.Count;

        // Launch animation state
        GameObject _launchingRocket;
        Vector3 _launchOrigin, _launchUp;
        float _launchT = -1f;
        int _launchSettlementId = -1;

        // Lunar Colony 3D scene (isolated in dedicated space so zero collision with Planet or Afterlife)
        static readonly Vector3 MoonOrigin = new Vector3(0f, -12000f, 0f);
        GameObject _moonRoot;
        bool _viewingMoon;
        int _possessedIdx = -1;
        float _possessYaw = 0f, _possessPitch = 14f;
        readonly HashSet<int> _fruitSeeded74 = new HashSet<int>();

        // Stage 74 + Stage 91 (report 124750): Inter-settlement Helicopters & Flying Cars transporting REAL villagers who disembark, do errands & fly home!
        sealed class AirVehicle74
        {
            public GameObject Go, PassengerGo;
            public Transform Rotor1, Rotor2;
            public bool IsFlyingCar;
            public bool IsReturnTrip;
            public int OriginPadId, DestPadId, Lane;
            public int OriginSettlementId, DestSettlementId;
            public string OriginName, DestName;
            public VillagerData PassengerData;
            public Vector3 FromDir, ToDir;
            public float T; // 0..0.14 takeoff, 0.14..0.86 cruise, 0.86..1.0 land, 1.0..1.08 disembark
            public float Dur;
            public bool Exited;
        }
        sealed class AirVisitor91
        {
            public VillagerData Villager;
            public int HomeSettlementId, VisitedSettlementId;
            public int HomePadId, VisitPadId;
            public bool IsFlyingCar;
            public float ReturnAtTime;
        }
        readonly List<AirVehicle74> _airVehicles74 = new List<AirVehicle74>();
        readonly List<AirVisitor91> _airVisitors91 = new List<AirVisitor91>();
        float _camYaw = 35f, _camPitch = 30f, _camDist = 34f;
        float _targetYaw = 35f, _targetPitch = 30f, _targetDist = 34f;
        Vector3 _camPan = Vector3.zero, _targetPan = Vector3.zero;
        bool _orbiting;
        Vector2 _lastPointer;
        Rect _moonHudRect;
        float _hourlyAccum;

        // Saved Earth atmosphere & camera state (exact same pattern as AfterlifeSystem55)
        bool _savedAtmosphere;
        CameraClearFlags _savedClearFlags;
        Color _savedBgColor;
        float _savedNear, _savedFar;
        AmbientMode _savedAmbientMode;
        Color _savedAmbSky, _savedAmbEq, _savedAmbGround, _savedAmbLight;
        bool _savedFog;
        FogMode _savedFogMode;
        Color _savedFogColor;
        float _savedFogDensity;
        Quaternion _savedSunRot;
        Color _savedSunColor;
        float _savedSunIntensity;
        LightShadows _savedSunShadows;

        public void Init(Planet planet, SettlementManager settlements, PlanetCamera camera, SimulationClock clock)
        {
            Instance = this;
            _planet = planet;
            _settlements = settlements;
            _camera = camera;
            _clock = clock;
            if (_clock != null) _clock.Tick += OnSimTick;
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);

        void OnDestroy()
        {
            for (int i = 0; i < _airVehicles74.Count; i++)
                if (_airVehicles74[i].PassengerData != null) _airVehicles74[i].PassengerData.InAirVehicle91 = false;
            _airVisitors91.Clear();
            if (_clock != null) _clock.Tick -= OnSimTick;
            if (Instance == this) Instance = null;
        }

        public bool ContainsPointer(Vector2 p) => _viewingMoon && _moonHudRect.Contains(p);

        public bool HasAnySpaceportOrColony()
        {
            if (ColonyFounded || RocketsLaunched > 0 || _launchingRocket != null) return true;
            if (_settlements == null) return false;
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased) continue;
                if (TechTree.Has(s, TechId.Rocketry)) return true;
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                    if (s.Buildings[bi] != null && s.Buildings[bi].Type == BuildingType.Spaceport) return true;
            }
            return false;
        }

        public void EnterMoonView()
        {
            if (_viewingMoon || _camera == null || _camera.Cam == null) return;
            // Ensure Afterlife realm is closed first so camera controls never clash
            var afterlife = VillageLife.Afterlife.AfterlifeManager55.Instance;
            if (afterlife != null && afterlife.ViewingRealm != 0) afterlife.EnterRealm(0);

            SaveEarthAtmosphere();
            EnsureMoonScene();
            _moonRoot.SetActive(true);
            _viewingMoon = true;
            _camera.ExternalControl = true;
            _camera.Cam.clearFlags = CameraClearFlags.SolidColor;
            _camera.Cam.backgroundColor = new Color(0.015f, 0.022f, 0.048f, 1f);
            _camera.Cam.nearClipPlane = 0.35f;
            _camera.Cam.farClipPlane = 2400f;
            ApplyMoonAtmosphere();

            _camYaw = _targetYaw = 38f;
            _camPitch = _targetPitch = 28f;
            _camDist = _targetDist = 32f;
            _camPan = _targetPan = Vector3.zero;
            _orbiting = false;
            LunarProgram82.Instance?.RefreshMoonVisuals82();
            ApplyMoonCameraImmediate();
        }

        public void ExitMoonView()
        {
            if (!_viewingMoon) return;
            _viewingMoon = false;
            _possessedIdx = -1;
            _orbiting = false;
            if (_camera != null) _camera.ExternalControl = false;
            if (_moonRoot != null) _moonRoot.SetActive(false);
            RestoreEarthAtmosphere();
        }

        void SaveEarthAtmosphere()
        {
            if (_savedAtmosphere || _camera == null || _camera.Cam == null) return;
            _savedAtmosphere = true;
            _savedClearFlags = _camera.Cam.clearFlags;
            _savedBgColor = _camera.Cam.backgroundColor;
            _savedNear = _camera.Cam.nearClipPlane;
            _savedFar = _camera.Cam.farClipPlane;
            _savedAmbientMode = RenderSettings.ambientMode;
            _savedAmbSky = RenderSettings.ambientSkyColor;
            _savedAmbEq = RenderSettings.ambientEquatorColor;
            _savedAmbGround = RenderSettings.ambientGroundColor;
            _savedAmbLight = RenderSettings.ambientLight;
            _savedFog = RenderSettings.fog;
            _savedFogMode = RenderSettings.fogMode;
            _savedFogColor = RenderSettings.fogColor;
            _savedFogDensity = RenderSettings.fogDensity;
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                _savedSunRot = sun.transform.rotation;
                _savedSunColor = sun.color;
                _savedSunIntensity = sun.intensity;
                _savedSunShadows = sun.shadows;
            }
        }

        void ApplyMoonAtmosphere()
        {
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.62f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.48f, 0.54f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.34f, 0.38f);
            RenderSettings.ambientLight = RenderSettings.ambientSkyColor;
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
                sun.color = new Color(1.0f, 0.99f, 0.96f);
                sun.intensity = 2.05f;
                sun.shadows = LightShadows.Soft;
            }
        }

        void RestoreEarthAtmosphere()
        {
            if (!_savedAtmosphere) return;
            _savedAtmosphere = false;
            if (_camera != null && _camera.Cam != null)
            {
                _camera.Cam.clearFlags = _savedClearFlags;
                _camera.Cam.backgroundColor = _savedBgColor;
                if (_savedNear > 0f) _camera.Cam.nearClipPlane = _savedNear;
                if (_savedFar > 0f) _camera.Cam.farClipPlane = _savedFar;
            }
            RenderSettings.ambientMode = _savedAmbientMode;
            RenderSettings.ambientSkyColor = _savedAmbSky;
            RenderSettings.ambientEquatorColor = _savedAmbEq;
            RenderSettings.ambientGroundColor = _savedAmbGround;
            RenderSettings.ambientLight = _savedAmbLight;
            RenderSettings.fog = _savedFog;
            RenderSettings.fogMode = _savedFogMode;
            RenderSettings.fogColor = _savedFogColor;
            RenderSettings.fogDensity = _savedFogDensity;
            var sun = RenderSettings.sun;
            if (sun != null)
            {
                sun.transform.rotation = _savedSunRot;
                sun.color = _savedSunColor;
                sun.intensity = _savedSunIntensity;
                sun.shadows = _savedSunShadows;
            }
        }

        // ------------------------------------------------------------------ Stage 74 (report 000149): Save / Load Persistence

        [Serializable]
        sealed class ColonistSave74
        {
            public string Name;
            public bool Female;
            public float Age;
        }

        [Serializable]
        sealed class SpaceSave74
        {
            public bool ColonyFounded;
            public int ColonizedMoons;
            public int ActiveMoonIndex;
            public int RocketsLaunched;
            public float LoadedFood, LoadedWood, LoadedStone, LoadedFuel, LoadedBatteries;
            public float MoonFood = 60f, MoonOxygen = 100f;
            public List<ColonistSave74> Colonists = new List<ColonistSave74>();
        }

        static string SlotPath74(int slot) => Path.Combine(Application.persistentDataPath, "space74_slot" + slot + ".json");

        public void SaveToSlot74(int slot)
        {
            try
            {
                var data = new SpaceSave74
                {
                    ColonyFounded = ColonyFounded,
                    ColonizedMoons = ColonizedMoons,
                    ActiveMoonIndex = ActiveMoonIndex,
                    RocketsLaunched = RocketsLaunched,
                    LoadedFood = LoadedFood,
                    LoadedWood = LoadedWood,
                    LoadedStone = LoadedStone,
                    LoadedFuel = LoadedFuel,
                    LoadedBatteries = LoadedBatteries,
                    MoonFood = MoonFood,
                    MoonOxygen = MoonOxygen
                };
                for (int i = 0; i < _colonists.Count; i++)
                {
                    var c = _colonists[i];
                    if (c != null) data.Colonists.Add(new ColonistSave74 { Name = c.Name, Female = c.Female, Age = c.Age });
                }
                string json = JsonUtility.ToJson(data, false);
                File.WriteAllText(SlotPath74(slot), json);
                VillageLife.Saving.SaveSystem.FlushWebGLPersistence75("space74_slot" + slot, json);
            }
            catch (Exception e) { Debug.LogWarning("[SpaceProgram74] Save failed: " + e.Message); }
        }

        public void LoadFromSlot74(int slot)
        {
            ResetForNewWorld74();
            string path = SlotPath74(slot);
            string json = File.Exists(path) ? File.ReadAllText(path) : VillageLife.Saving.SaveSystem.TryReadMirror75("space74_slot" + slot);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var data = JsonUtility.FromJson<SpaceSave74>(json);
                if (data == null) return;
                ColonyFounded = data.ColonyFounded;
                ColonizedMoons = data.ColonizedMoons;
                ActiveMoonIndex = Mathf.Clamp(data.ActiveMoonIndex, 0, 2);
                RocketsLaunched = data.RocketsLaunched;
                LoadedFood = data.LoadedFood;
                LoadedWood = data.LoadedWood;
                LoadedStone = data.LoadedStone;
                LoadedFuel = data.LoadedFuel;
                LoadedBatteries = data.LoadedBatteries;
                MoonFood = data.MoonFood;
                MoonOxygen = data.MoonOxygen;
                if (ColonyFounded)
                {
                    EnsureMoonScene();
                    if (_lunarGroundMr != null)
                        _lunarGroundMr.sharedMaterial = MaterialFactory.GetLit(MoonGroundColors[ActiveMoonIndex], 0.06f, 0f);
                    if (data.Colonists != null)
                        for (int i = 0; i < data.Colonists.Count; i++)
                            SpawnMoonColonist(data.Colonists[i].Name, data.Colonists[i].Female, data.Colonists[i].Age);
                }
            }
            catch (Exception e) { Debug.LogWarning("[SpaceProgram74] Load failed: " + e.Message); }
        }

        public void ResetForNewWorld74()
        {
            if (_viewingMoon) ExitMoonView();
            if (_launchingRocket != null) { Destroy(_launchingRocket); _launchingRocket = null; }
            _launchT = -1f;
            for (int i = 0; i < _colonists.Count; i++)
                if (_colonists[i]?.Go != null) Destroy(_colonists[i].Go);
            _colonists.Clear();
            ColonyFounded = false;
            ColonizedMoons = 0;
            ActiveMoonIndex = 0;
            RocketsLaunched = 0;
            LoadedFood = LoadedWood = LoadedStone = LoadedFuel = 0f;
            MoonFood = 60f;
            MoonOxygen = 100f;
            _lastHolidayYear = -1;
            _fruitSeeded74.Clear();
            _possessedIdx = -1;
            // Stage 92 (report 132118): clear all active Earth helicopters & flying cars when switching planets/worlds!
            for (int i = 0; i < _airVehicles74.Count; i++)
            {
                if (_airVehicles74[i].PassengerData != null) _airVehicles74[i].PassengerData.InAirVehicle91 = false;
                if (_airVehicles74[i].Go != null) Destroy(_airVehicles74[i].Go);
            }
            _airVehicles74.Clear();
            _airVisitors91.Clear();
        }

        public void ToggleMoonView()
        {
            // Stage 90 (report_20261210_105553): Moon is now a REAL full-scale navigable & terraformable 3D Planet
            // managed by MultiPlanetManager90 (no more plastic sphere diorama or broken camera/tabs!).
            if (_viewingMoon) ExitMoonView();
            MultiPlanetManager90.Instance?.ToggleMoonPlanet90();
        }

        void OnSimTick(float minutes)
        {
            _hourlyAccum += minutes;
            if (_hourlyAccum < 60f) return;
            _hourlyAccum -= 60f;
            TickHourlySpaceProgram();
        }

        void TickHourlySpaceProgram()
        {
            if (_settlements == null || _planet == null) return;
            var list = _settlements.Settlements;
            // Holiday Fireworks on New Year's Day for every settlement that unlocked Fireworks!
            if (_clock != null && _clock.State.Year != _lastHolidayYear && (_clock.State.Day % SimulationTime.DaysPerYear) == 1)
            {
                _lastHolidayYear = _clock.State.Year;
                for (int i = 0; i < list.Count; i++)
                {
                    var st = list[i];
                    if (st == null || st.Erased || st.Population < 4) continue;
                    var rtH = _settlements.GetRuntime(st.Id);
                    if (rtH != null) _settlements.LaunchFestivalFireworks74(rtH);
                }
            }

            // Stage 74 (report 145848): once ANY settlement has Helicopters/FlyingCars or a pad, ALL settlements can build their own Helipads & Flying-Car Pads!
            bool anyHeliWorld = false, anyCarWorld = false;
            for (int i = 0; i < list.Count; i++)
            {
                var st = list[i];
                if (st == null || st.Erased) continue;
                if (TechTree.Has(st, TechId.Helicopters)) anyHeliWorld = true;
                if (TechTree.Has(st, TechId.FlyingCars)) anyCarWorld = true;
                for (int bi = 0; bi < st.Buildings.Count; bi++)
                {
                    var bb = st.Buildings[bi];
                    if (bb == null || bb.Burned) continue;
                    if (bb.Type == BuildingType.LandingPad) anyHeliWorld = true;
                    else if (bb.Type == BuildingType.CarPad) anyCarWorld = true;
                }
            }

            int maxMoons = Mathf.Clamp(Universe30.Moons, 1, 3);
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased || s.Population < 6) continue;

                // 0. Oil Extraction -> Fuel Refining & Battery Factory + Separate Helipad & CarPad + Tobacco/Alcohol + Rare Habits!
                // Stage 82 (reports 095221, 095953): count BOTH finished (usable*) AND total (including under-construction) so settlements NEVER spam multiple Refineries or Battery Factories!
                int rigs = 0, refs = 0, batFacts = 0;
                int totalRigs = 0, totalRefs = 0, totalBatFacts = 0, heliPads = 0, carPads = 0;
                BuildingData pad = null, heliPad = null, carPad = null;
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                {
                    var b = s.Buildings[bi];
                    if (b == null || b.Burned) continue;
                    if (b.Type == BuildingType.OilRig) { totalRigs++; if (b.Usable) rigs++; }
                    else if (b.Type == BuildingType.Refinery) { totalRefs++; if (b.Usable) refs++; }
                    else if (b.Type == BuildingType.BatteryFactory) { totalBatFacts++; if (b.Usable) batFacts++; }
                    else if (b.Type == BuildingType.LandingPad) { heliPads++; if (b.Usable) heliPad = b; }
                    else if (b.Type == BuildingType.CarPad) { carPads++; if (b.Usable) carPad = b; }
                    else if (b.Type == BuildingType.Spaceport) pad = b;
                }
                if (rigs > 0) s.Stock.Oil = Mathf.Min(400f, s.Stock.Oil + rigs * 4.5f);
                if (refs > 0 && s.Stock.Oil >= 2f)
                {
                    float conv = Mathf.Min(s.Stock.Oil, refs * 4.0f);
                    s.Stock.Oil -= conv;
                    s.Stock.Fuel = Mathf.Min(400f, s.Stock.Fuel + conv * 0.85f);
                }
                // Battery Factory produces rechargeable Batteries (used by Flashlights at night & Rockets!)
                if (batFacts > 0) s.Stock.Batteries = Mathf.Min(300f, s.Stock.Batteries + batFacts * 3.5f);
                if (TechTree.Has(s, TechId.Flashlights) && s.Stock.Batteries > 0f && _clock != null && (_clock.State.HourOfDay < 6f || _clock.State.HourOfDay >= 20f))
                    s.Stock.Batteries = Mathf.Max(0f, s.Stock.Batteries - 0.04f);

                // Stage 74 (report 004544): Tobacco/Cigarettes & Alcohol production + rare villager habits + Heresies/False-God Cults!
                var rt = _settlements.GetRuntime(s.Id);
                if (rt != null)
                {
                    TickHabits74(rt);
                    TickHeresy74(rt);
                }

                // Auto-plan OilRig, Refinery, BatteryFactory, Helipad & Flying-Car Pad once unlocked (strictly max 1 each + cooldown against pending surveyor sites!)
                float nowT82 = Time.time;
                bool canPlanInd82 = !_indPlanCooldown82.TryGetValue(s.Id, out float nextPlanT) || nowT82 >= nextPlanT;
                if (rt != null && canPlanInd82 && s.Population >= 6 && s.Stock.Wood >= 12f)
                {
                    bool queuedAny = false;
                    if (totalRigs == 0 && s.Population >= 12 && BuildingCatalog.Unlocked(BuildingType.OilRig, s))
                    {
                        var spot = _settlements.FindBuildingSpot(rt, BuildingType.OilRig);
                        if (spot.HasValue) { _settlements.PlaceBuilding(rt, BuildingType.OilRig, spot.Value, false); queuedAny = true; }
                    }
                    else if (totalRefs == 0 && rigs > 0 && BuildingCatalog.Unlocked(BuildingType.Refinery, s))
                    {
                        var spot = _settlements.FindBuildingSpot(rt, BuildingType.Refinery);
                        if (spot.HasValue) { _settlements.PlaceBuilding(rt, BuildingType.Refinery, spot.Value, false); queuedAny = true; }
                    }
                    else if (totalBatFacts == 0 && BuildingCatalog.Unlocked(BuildingType.BatteryFactory, s))
                    {
                        var spot = _settlements.FindBuildingSpot(rt, BuildingType.BatteryFactory);
                        if (spot.HasValue) { _settlements.PlaceBuilding(rt, BuildingType.BatteryFactory, spot.Value, false); queuedAny = true; }
                    }
                    // Stage 74 (report 165054): plan Helipad & CarPad independently so neighbor cities build CarPads promptly!
                    if (heliPads == 0 && anyHeliWorld)
                    {
                        var spot = _settlements.FindBuildingSpot(rt, BuildingType.LandingPad);
                        if (spot.HasValue) { _settlements.PlaceBuilding(rt, BuildingType.LandingPad, spot.Value, false); queuedAny = true; }
                    }
                    if (carPads == 0 && anyCarWorld)
                    {
                        var spot = _settlements.FindBuildingSpot(rt, BuildingType.CarPad);
                        if (spot.HasValue) { _settlements.PlaceBuilding(rt, BuildingType.CarPad, spot.Value, false); queuedAny = true; }
                    }
                    if (queuedAny) _indPlanCooldown82[s.Id] = nowT82 + 45f;
                }
                // Stage 74 (reports 145848, 165054): Pad-to-Pad flights (up to 4 concurrent air vehicles: Flying Cars & Helicopters!)
                if (_airVehicles74.Count < 4)
                {
                    int activeCars = 0, activeHelis = 0;
                    for (int ai = 0; ai < _airVehicles74.Count; ai++)
                        if (_airVehicles74[ai].IsFlyingCar) activeCars++; else activeHelis++;
                    if (carPad != null && activeCars < 2 && UnityEngine.Random.value < 0.65f)
                        TryLaunchAirVehicle74(rt, carPad, true, list);
                    if (heliPad != null && activeHelis < 2 && UnityEngine.Random.value < 0.55f)
                        TryLaunchAirVehicle74(rt, heliPad, false, list);
                }

                if (!TechTree.Has(s, TechId.Rocketry)) continue;

                // 1. Auto-plan Spaceport
                if (pad == null && rt != null && s.Population >= 12 && s.Stock.Wood >= 40f)
                {
                    var spot = _settlements.FindBuildingSpot(rt, BuildingType.Spaceport);
                    if (spot.HasValue) _settlements.PlaceBuilding(rt, BuildingType.Spaceport, spot.Value, false);
                    continue;
                }
                if (pad == null || !pad.Usable || _launchingRocket != null) continue;

                // 2. Load Food, Wood, Stone, Refined Rocket Fuel AND Batteries from settlement stock into the rocket!
                if (LoadedFood < NeedFood && s.Stock.Food > s.Population * 2f + 4f)
                {
                    int want = Mathf.Min(6, Mathf.CeilToInt(NeedFood - LoadedFood));
                    for (int fi = 0; fi < want && s.Stock.TakeFood(out _); fi++) LoadedFood += 1f;
                }
                if (LoadedWood < NeedWood && s.Stock.Wood > 20f)
                {
                    float take = Mathf.Min(8f, NeedWood - LoadedWood, s.Stock.Wood - 20f);
                    if (take > 0f) { s.Stock.Wood -= take; LoadedWood += take; }
                }
                if (LoadedStone < NeedStone && s.Stock.Stone > 10f)
                {
                    float take = Mathf.Min(7f, NeedStone - LoadedStone, s.Stock.Stone - 10f);
                    if (take > 0f) { s.Stock.Stone -= take; LoadedStone += take; }
                }
                if (LoadedFuel < NeedFuel && s.Stock.Fuel > 0.5f)
                {
                    float take = Mathf.Min(6f, NeedFuel - LoadedFuel, s.Stock.Fuel);
                    if (take > 0f) { s.Stock.Fuel -= take; LoadedFuel += take; }
                }
                if (LoadedBatteries < NeedBatteries && s.Stock.Batteries > 0.5f)
                {
                    float take = Mathf.Min(4f, NeedBatteries - LoadedBatteries, s.Stock.Batteries);
                    if (take > 0f) { s.Stock.Batteries -= take; LoadedBatteries += take; }
                }

                // 3. Launch up to maxMoons colonies (and expand up to 8 colonists per moon)!
                int maxColonists = maxMoons * 8;
                if (LoadProgress01 >= 0.999f && s.Population >= 8 && _colonists.Count < maxColonists)
                {
                    LaunchRocketFrom(s, pad);
                    break;
                }
            }

            // Simulate Lunar Colony life + Stage 82 crew rotation (delegated to LunarProgram82 when active)
            if (ColonyFounded && _colonists.Count > 0)
            {
                MoonFood = Mathf.Clamp(MoonFood + 1.2f - _colonists.Count * 0.08f, 10f, 999f);
                MoonOxygen = 100f;
                if (LunarProgram82.Instance == null)
                {
                    _moonExpeditionHours74 += 1f;
                    if (_moonExpeditionHours74 >= 96f && _colonists.Count > 4)
                    {
                        _moonExpeditionHours74 = 0f;
                        int ret = Mathf.Min(4, _colonists.Count - 2);
                        RotateReturningColonists82(ret);
                        Notifications.Post(Loc.T(
                            "ПОВЕРНЕННЯ З МІСЯЦЯ! Екіпаж із " + ret + " колоністів успішно повернувся на ракеті додому після 4-денної експедиції!",
                            "LUNAR RETURN! Crew of " + ret + " colonists safely returned home by rocket after a 4-day expedition!"));
                    }
                }
            }
        }

        public Color GetBaseMoonGroundColor82(int moonIndex) => MoonGroundColors[Mathf.Clamp(moonIndex, 0, 2)];

        public void RotateReturningColonists82(int count)
        {
            int ret = Mathf.Clamp(count, 0, Mathf.Max(0, _colonists.Count - 1));
            for (int k = 0; k < ret; k++)
            {
                var last = _colonists[_colonists.Count - 1];
                if (last?.Go != null) Destroy(last.Go);
                _colonists.RemoveAt(_colonists.Count - 1);
            }
            if (_possessedIdx >= _colonists.Count) _possessedIdx = -1;
        }

        void TickHabits74(SettlementRuntime rt)
        {
            var s = rt.Data;
            // Stage 74 (report 011708): seed new wild fruit trees (apples, pears, cherries, sweet cherries, apricots, walnuts, desert bananas) into existing saved worlds!
            if (_fruitSeeded74.Add(s.Id)) EnsureWildFruitTrees74(rt);

            bool hasTobacco = TechTree.Has(s, TechId.TobaccoCultivation);
            bool hasAlcohol = TechTree.Has(s, TechId.Brewing) || TechTree.Has(s, TechId.Winemaking) || TechTree.Has(s, TechId.Distillation);
            if (!hasTobacco && !hasAlcohol) return;

            // Stage 74 (report 011633): Tobacco is GROWN on usable settlement Farms, then dried & rolled into cigarettes!
            bool hasFarm = false;
            for (int bi = 0; bi < s.Buildings.Count; bi++)
                if (s.Buildings[bi] != null && s.Buildings[bi].Type == BuildingType.Farm && s.Buildings[bi].Usable && !s.Buildings[bi].Burned) { hasFarm = true; break; }

            if (hasTobacco)
            {
                float tobRate = hasFarm ? 0.8f : 0.35f;
                s.Stock.Tobacco = Mathf.Min(200f, s.Stock.Tobacco + tobRate);
                if (s.Stock.Tobacco >= 1f) { s.Stock.Tobacco -= 0.5f; s.Stock.Cigarettes = Mathf.Min(200f, s.Stock.Cigarettes + 0.6f); }
            }
            if (hasAlcohol)
            {
                float rate = TechTree.Has(s, TechId.Distillation) ? 1.2f : 0.75f;
                s.Stock.Alcohol = Mathf.Min(250f, s.Stock.Alcohol + rate);
            }

            // Stage 89: clearly visible, realistic smoking & drinking habits (~15-22% adults once techs are unlocked)
            var res = rt.Residents;
            for (int i = 0; i < res.Count; i++)
            {
                var v = res[i];
                if (v == null || !v.Alive || v.AgeYears < 18f) continue;

                bool prohibited = VillageLife.God.CommandmentsSystem90.Instance != null && VillageLife.God.CommandmentsSystem90.Instance.IsProhibitionActive(v);
                // Smoking habit (~18% prevalence; blocked under Strict Sobriety except secret heretics!)
                if (hasTobacco && s.Stock.Cigarettes > 1f)
                {
                    if (!v.Smokes74 && !prohibited && UnityEngine.Random.value < 0.009f) v.Smokes74 = true;
                    else if (v.Smokes74)
                    {
                        if (UnityEngine.Random.value < (prohibited ? 0.06f : 0.0020f)) v.Smokes74 = false; // quit smoking!
                        else
                        {
                            s.Stock.Cigarettes = Mathf.Max(0f, s.Stock.Cigarettes - 0.02f);
                            v.Health = Mathf.Max(20f, v.Health - 0.05f);
                        }
                    }
                }

                // Drinking habit (Beer / Wine / Vodka ~20% prevalence; blocked under Strict Sobriety!)
                if (hasAlcohol && s.Stock.Alcohol > 1f)
                {
                    if (!v.Drinks74 && !prohibited && UnityEngine.Random.value < 0.012f) v.Drinks74 = true;
                    else if (v.Drinks74)
                    {
                        if (UnityEngine.Random.value < (prohibited ? 0.06f : 0.0020f)) v.Drinks74 = false; // quit drinking!
                        else
                        {
                            s.Stock.Alcohol = Mathf.Max(0f, s.Stock.Alcohol - 0.03f);
                            float harsh = TechTree.Has(s, TechId.Distillation) ? 0.11f : 0.05f;
                            v.Health = Mathf.Max(15f, v.Health - harsh);
                            v.HabitRisk74 += harsh * 0.02f;
                            // Rare accidental intoxication incident if drinking heavily
                            if (v.HabitRisk74 > 1.8f && UnityEngine.Random.value < 0.00025f)
                            {
                                v.HabitRisk74 = 0f;
                                v.Health = Mathf.Max(0f, v.Health - 35f);
                                if (v.Health <= 0.5f)
                                {
                                    v.Alive = false;
                                    Notifications.Post("«" + s.Name + "»: " + v.FirstName + " загинув(ла) у нещасному випадку через надмірне сп'яніння.", v.Position);
                                }
                            }
                        }
                    }
                }
            }
        }

        readonly Dictionary<int, float> _indPlanCooldown82 = new Dictionary<int, float>();
        readonly Dictionary<int, double> _heresyRitualCooldown82 = new Dictionary<int, double>();

        static readonly string[] CultNamesUk = { "", "Культ Темного Ідола", "Секта Вогняного Змія", "Культ Безодні (Сатанізм)" };
        static readonly string[] CultNamesEn = { "", "Cult of the Dark Idol", "Sect of the Fire Serpent", "Cult of the Abyss (Satanism)" };

        void TickHeresy74(SettlementRuntime rt)
        {
            var s = rt.Data;
            // Stage 82 (report 095257): allow secret false-god cults in settlements with >= 10 people and make nocturnal rituals visibly happen!
            if (s.Population < 10) return;
            var res = rt.Residents;
            int cultists = 0;
            VillagerData leader = null;
            int maxCultists = Mathf.Max(3, s.Population / 15);
            float recruitChance = 0.0085f + (s.Morale < 60f ? 0.006f : 0f);
            for (int i = 0; i < res.Count; i++)
            {
                var v = res[i];
                if (v == null || !v.Alive || v.AgeYears < 16f) continue;
                if (v.Heresy74 > 0)
                {
                    cultists++;
                    if (leader == null) leader = v;
                    // Small chance a heretic repents and returns to the true faith
                    if (UnityEngine.Random.value < 0.0012f) v.Heresy74 = 0;
                }
                else if (cultists < maxCultists && UnityEngine.Random.value < recruitChance)
                {
                    v.Heresy74 = leader != null ? leader.Heresy74 : UnityEngine.Random.Range(1, 4);
                    cultists++;
                    if (leader == null) leader = v;
                }
            }

            // At night (20:00..05:00), active heretic cultists gather on the outskirts for a visible forbidden ritual to a false god!
            bool isNight = _clock != null && (_clock.State.HourOfDay >= 20f || _clock.State.HourOfDay < 5f);
            double nowMin = _clock != null ? _clock.State.TotalMinutes : 0.0;
            bool offCooldown = !_heresyRitualCooldown82.TryGetValue(s.Id, out double nextMin) || nowMin >= nextMin;
            if (isNight && offCooldown && cultists >= 2 && leader != null && UnityEngine.Random.value < 0.22f)
            {
                _heresyRitualCooldown82[s.Id] = nowMin + 1320.0; // ~1 game day between secret rituals per settlement
                int cultId = Mathf.Clamp(leader.Heresy74, 1, 3);
                string cultName = Loc.IsEn ? CultNamesEn[cultId] : CultNamesUk[cultId];
                // Pick a secluded ritual spot near the cult leader (or village outskirts)
                Vector3 ritualSpot = leader.Position.normalized;
                int participants = 0;
                for (int i = 0; i < res.Count; i++)
                {
                    var v = res[i];
                    if (v == null || !v.Alive || v.Heresy74 <= 0) continue;
                    v.Misdeeds += 2;
                    v.SevereCrimes66 += 1;
                    if (v.SinLog67 != null && v.SinLog67.Count < 16)
                        v.SinLog67.Add(Loc.T("Єресь і жертвоприношення лжебогу (" + CultNamesUk[cultId] + ")", "Heresy & false-god sacrifice (" + CultNamesEn[cultId] + ")"));
                    // Gather nearby cultists around the ritual circle so the player can literally see them performing it!
                    if (v != leader && !v.Possessed && !v.Carried && v.CampaignId == 0 && _planet != null)
                    {
                        float R = _planet.Data.Radius;
                        SphericalMath.TangentBasis(ritualSpot, out var rt1, out var rt2);
                        float ang = participants * 2.1f;
                        Vector3 spot = SphericalMath.Rotate(ritualSpot, rt1 * Mathf.Cos(ang) + rt2 * Mathf.Sin(ang), 1.6f / R);
                        if (!_planet.Data.IsWater(spot)) v.Destination = spot;
                    }
                    participants++;
                }
                // Spawn eerie crimson ritual flame ring + floating warning text at the ritual spot
                if (_planet != null)
                {
                    Vector3 up = ritualSpot;
                    Vector3 pos = _planet.ApproxSurfacePoint(ritualSpot);
                    if (_planet.TryGetGround(ritualSpot, out var gp, out _)) pos = gp;
                    VillageLife.Graphics.GestureFx.Sparkles(pos + up * 1.1f, up, new Color(0.95f, 0.10f, 0.22f), 28, 2.6f, 0f);
                    VillageLife.UI.FloatingText.Spawn(pos + up * 2.6f, up, Loc.T("Таємний обряд: " + cultName, "Secret ritual: " + cultName), new Color(1f, 0.28f, 0.32f), 14, 0f, 3.2f);
                }
                Notifications.Post(Loc.T(
                    "«" + s.Name + "»: єретики («" + cultName + "», " + participants + " ос.) провели таємний нічний ритуал іншому богу! (Тяжкий гріх)",
                    "«" + s.Name + "»: heretics («" + cultName + "», " + participants + ") held a secret night ritual to another god! (Grave Sin)"),
                    ritualSpot);
            }
        }

        void EnsureWildFruitTrees74(SettlementRuntime rt)
        {
            if (rt == null || _planet == null || _settlements == null) return;
            int existing = 0;
            for (int i = 0; i < rt.Nodes.Count; i++)
                if (rt.Nodes[i] != null && FloraInfo.IsWildFruitTree(rt.Nodes[i].Flora)) existing++;
            if (existing >= 4) return;
            var pd = _planet.Data;
            float R = pd.Radius;
            var rng = new System.Random(rt.Data.Id * 919 + 74);
            SphericalMath.TangentBasis(rt.Data.Center, out var t1, out var t2);
            FloraKind[] temperate = { FloraKind.WildApple, FloraKind.WildPear, FloraKind.WildCherry, FloraKind.WildSweetCherry, FloraKind.WildApricot, FloraKind.WildWalnut };
            int spawned = 0;
            for (int attempt = 0; attempt < 28 && spawned < (4 - existing); attempt++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float dist = Mathf.Max(14f, rt.Radius * 0.85f) + (float)rng.NextDouble() * 26f;
                Vector3 dir = SphericalMath.Rotate(rt.Data.Center, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), dist / R);
                if (pd.IsWater(dir)) continue;
                var smp = pd.Sample(dir);
                FloraKind fk = (smp.Biome == Biome.Desert || smp.Biome == Biome.Beach) ? FloraKind.WildBanana : temperate[(rt.Data.Id + spawned + attempt) % temperate.Length];
                var n = new ResourceNode
                {
                    Id = 740000 + rt.Data.Id * 100 + spawned,
                    Type = ResourceType.Berries,
                    Position = dir,
                    Amount = 12f,
                    MaxAmount = 12f,
                    RegenPerDay = 3.5f,
                    Flora = (int)fk,
                    Crop = FloraInfo.Product((int)fk)
                };
                rt.AddNode(n);
                FloraDecorator.SpawnWildPlant(_settlements.transform, _planet, dir, rng, n);
                spawned++;
            }
        }

        bool IsPadReserved74(int padId)
        {
            for (int i = 0; i < _airVehicles74.Count; i++)
                if (_airVehicles74[i].OriginPadId == padId || _airVehicles74[i].DestPadId == padId) return true;
            return false;
        }

        int PickFreeAirLane74()
        {
            for (int lane = 0; lane < 4; lane++)
            {
                bool used = false;
                for (int i = 0; i < _airVehicles74.Count; i++)
                    if (_airVehicles74[i].Lane == lane) { used = true; break; }
                if (!used) return lane;
            }
            return _airVehicles74.Count % 4;
        }

        bool IsVillagerBookedAir91(int villagerId)
        {
            for (int i = 0; i < _airVehicles74.Count; i++)
                if (_airVehicles74[i].PassengerData != null && _airVehicles74[i].PassengerData.Id == villagerId) return true;
            for (int i = 0; i < _airVisitors91.Count; i++)
                if (_airVisitors91[i].Villager != null && _airVisitors91[i].Villager.Id == villagerId) return true;
            return false;
        }

        void TryLaunchAirVehicle74(SettlementRuntime originRt, BuildingData originPad, bool flyingCar, IReadOnlyList<SettlementData> all)
        {
            if (originRt == null || originPad == null || _planet == null) return;
            // Stage 92 (report 132118): NEVER fly helicopters/flying cars on un-terraformed moons/planets!
            var mp92 = MultiPlanetManager90.Instance;
            if (mp92 != null && !mp92.IsOnHomePlanet)
            {
                var curRec = mp92.GetRecord(mp92.CurrentPlanetIndex);
                if (curRec == null || curRec.Terraforming01 < 0.80f) return;
            }
            // Stage 74 (report 174457): NEVER launch from a pad that already has an active takeoff or incoming landing!
            if (IsPadReserved74(originPad.Id)) return;
            BuildingType needPad = flyingCar ? BuildingType.CarPad : BuildingType.LandingPad;
            SettlementData dest = null;
            BuildingData destPad = null;
            Vector3 destDir = Vector3.zero;
            for (int i = 0; i < all.Count; i++)
            {
                var cand = all[i];
                if (cand == null || cand.Erased || cand.Id == originRt.Data.Id) continue;
                for (int bi = 0; bi < cand.Buildings.Count; bi++)
                {
                    var bb = cand.Buildings[bi];
                    if (bb != null && bb.Type == needPad && bb.Usable && !bb.Burned && !IsPadReserved74(bb.Id))
                    {
                        dest = cand;
                        destPad = bb;
                        destDir = bb.Position;
                        break;
                    }
                }
                if (dest != null) break;
            }
            // Stage 74 (reports 145848, 165054, 174457): prefer matching free pad; if only 1 settlement has a CarPad, allow landing at a free Helipad
            if (dest == null && flyingCar)
            {
                for (int i = 0; i < all.Count && dest == null; i++)
                {
                    var cand = all[i];
                    if (cand == null || cand.Erased || cand.Id == originRt.Data.Id) continue;
                    for (int bi = 0; bi < cand.Buildings.Count; bi++)
                    {
                        var bb = cand.Buildings[bi];
                        if (bb != null && bb.Type == BuildingType.LandingPad && bb.Usable && !bb.Burned && !IsPadReserved74(bb.Id))
                        {
                            dest = cand;
                            destPad = bb;
                            destDir = bb.Position;
                            break;
                        }
                    }
                }
            }
            if (dest == null || destPad == null) return;

            // Stage 91 (report 124750): Pick a REAL free living adult villager to physically board, fly, visit & later fly home!
            VillagerData pax = null;
            int startIdx = originRt.Residents.Count > 0 ? UnityEngine.Random.Range(0, originRt.Residents.Count) : 0;
            for (int k = 0; k < originRt.Residents.Count; k++)
            {
                var candV = originRt.Residents[(startIdx + k) % originRt.Residents.Count];
                if (candV == null || !candV.Alive || candV.AgeYears < 18f) continue;
                if (candV.Possessed || candV.Carried || candV.InAirVehicle91 || candV.CampaignId != 0 || candV.CaravanId30 != 0 || candV.IsCaptive || candV.InArms || candV.Sick) continue;
                if (IsVillagerBookedAir91(candV.Id)) continue;
                pax = candV;
                break;
            }
            if (pax == null) return;

            LaunchAirFlight91(pax, originRt.Data, originPad, dest, destPad, flyingCar, false);
        }

        void LaunchAirFlight91(VillagerData pax, SettlementData origin, BuildingData originPad, SettlementData dest, BuildingData destPad, bool flyingCar, bool isReturn)
        {
            if (pax == null || origin == null || originPad == null || dest == null || destPad == null || _planet == null) return;
            var go = flyingCar ? BuildModernFlyingCar74() : BuildModernHelicopter74();
            if (go == null) return;

            // Board the real villager into the vehicle!
            pax.InAirVehicle91 = true;
            pax.Position = originPad.Position.normalized;
            pax.PreviousPosition = pax.Position;

            GameObject paxGo = new GameObject("AirPassenger74");
            paxGo.transform.SetParent(go.transform, false);
            paxGo.transform.localPosition = flyingCar ? new Vector3(0f, 0.14f, -0.18f) : new Vector3(0f, 0.42f, 0.48f);
            paxGo.transform.localScale = Vector3.one * 0.68f;
            try
            {
                var rig = CharacterBuilder.Build(paxGo.transform, pax, LifeStage.Adult, SpeciesRegistry.Get(pax.SpeciesId));
                if (rig != null)
                {
                    if (rig.Joints[CharacterRig.JHips] != null) rig.Joints[CharacterRig.JHips].localPosition += new Vector3(0f, -0.22f, 0f);
                    if (rig.Joints[CharacterRig.JUpperLegL] != null) rig.Joints[CharacterRig.JUpperLegL].localRotation *= Quaternion.Euler(-86f, 0f, -6f);
                    if (rig.Joints[CharacterRig.JUpperLegR] != null) rig.Joints[CharacterRig.JUpperLegR].localRotation *= Quaternion.Euler(-86f, 0f, 6f);
                    if (rig.Joints[CharacterRig.JLowerLegL] != null) rig.Joints[CharacterRig.JLowerLegL].localRotation *= Quaternion.Euler(84f, 0f, 0f);
                    if (rig.Joints[CharacterRig.JLowerLegR] != null) rig.Joints[CharacterRig.JLowerLegR].localRotation *= Quaternion.Euler(84f, 0f, 0f);
                    if (rig.Joints[CharacterRig.JUpperArmL] != null) rig.Joints[CharacterRig.JUpperArmL].localRotation *= Quaternion.Euler(-52f, 0f, 10f);
                    if (rig.Joints[CharacterRig.JUpperArmR] != null) rig.Joints[CharacterRig.JUpperArmR].localRotation *= Quaternion.Euler(-52f, 0f, -10f);
                }
            }
            catch { }

            Vector3 destDir = destPad.Position.normalized;
            float dist = SphericalMath.ArcDistance(originPad.Position, destDir, _planet.Data.Radius);
            var av = new AirVehicle74
            {
                Go = go,
                PassengerGo = paxGo,
                Rotor1 = go.transform.Find("MainRotorHub74"),
                Rotor2 = go.transform.Find("TailRotorHub74"),
                IsFlyingCar = flyingCar,
                IsReturnTrip = isReturn,
                OriginPadId = originPad.Id,
                DestPadId = destPad.Id,
                OriginSettlementId = origin.Id,
                DestSettlementId = dest.Id,
                OriginName = origin.Name,
                DestName = dest.Name,
                PassengerData = pax,
                Lane = PickFreeAirLane74(),
                FromDir = originPad.Position.normalized,
                ToDir = destDir,
                T = 0f,
                Dur = Mathf.Clamp(dist * 0.14f + 8f, 12f, 34f)
            };
            _airVehicles74.Add(av);
        }

        /// <summary>Stage 74 (reports 172750, 173305): modern streamlined executive helicopter with horizontal 4-blade main rotor + vertical tail rotor.</summary>
        static GameObject BuildModernHelicopter74()
        {
            var root = new GameObject("ModernHelicopter74");
            var hullWhite = MaterialFactory.Get(new Color(0.94f, 0.96f, 0.98f), 0.72f);
            var hullNavy = MaterialFactory.Get(new Color(0.12f, 0.28f, 0.56f), 0.68f);
            var goldTrim = MaterialFactory.Get(new Color(0.92f, 0.74f, 0.24f), 0.78f);
            var darkMetal = MaterialFactory.Get(new Color(0.18f, 0.20f, 0.24f), 0.58f);
            var glassMat = MaterialFactory.Get(new Color(0.10f, 0.24f, 0.38f), 0.92f);
            var redGlow = MaterialFactory.NewGlow(new Color(1.0f, 0.16f, 0.14f), 2.2f, false);
            var greenGlow = MaterialFactory.NewGlow(new Color(0.16f, 1.0f, 0.34f), 2.2f, false);

            // Streamlined cabin & aerodynamic nose
            PrimitiveFactory.Create("CabinRear", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.95f, -0.35f), new Vector3(1.48f, 1.28f, 2.35f), hullWhite);
            PrimitiveFactory.Create("CabinBelly", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.52f, 0.15f), new Vector3(1.36f, 0.32f, 2.55f), hullNavy);
            PrimitiveFactory.Create("NoseCone", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.72f, 1.25f), new Vector3(1.22f, 0.78f, 1.35f), hullWhite);
            PrimitiveFactory.Create("GoldStripe", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.70f, 0.05f), new Vector3(1.44f, 0.09f, 2.65f), goldTrim);
            // Cockpit floor, pilot seat & sleek angled windshield smoothly connecting nose cone to roof cap (Stage 74 report 174937)
            PrimitiveFactory.Create("SeatBack", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.98f, 0.12f), new Vector3(0.68f, 0.72f, 0.14f), darkMetal);
            PrimitiveFactory.Create("RoofCap", PrimitiveType.Cube, root.transform, new Vector3(0f, 1.62f, 0.22f), new Vector3(1.16f, 0.14f, 1.65f), hullWhite);
            PrimitiveFactory.Create("Windshield", PrimitiveType.Cube, root.transform, new Vector3(0f, 1.24f, 1.18f), new Vector3(1.06f, 0.72f, 0.07f), glassMat).transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
            PrimitiveFactory.Create("PillarL", PrimitiveType.Cube, root.transform, new Vector3(-0.54f, 1.24f, 1.16f), new Vector3(0.08f, 0.74f, 0.09f), hullWhite).transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
            PrimitiveFactory.Create("PillarR", PrimitiveType.Cube, root.transform, new Vector3(0.54f, 1.24f, 1.16f), new Vector3(0.08f, 0.74f, 0.09f), hullWhite).transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
            PrimitiveFactory.Create("TurbineCowling", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 1.72f, -0.25f), new Vector3(0.76f, 0.22f, 0.92f), hullNavy);

            // Tapered tail boom + vertical fin + horizontal stabilizer
            PrimitiveFactory.Create("TailBoom", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 1.08f, -2.45f), new Vector3(0.28f, 1.55f, 0.28f), hullWhite).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            PrimitiveFactory.Create("TailFin", PrimitiveType.Cube, root.transform, new Vector3(0f, 1.48f, -3.72f), new Vector3(0.10f, 1.15f, 0.58f), hullNavy).transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            PrimitiveFactory.Create("TailStab", PrimitiveType.Cube, root.transform, new Vector3(0f, 1.08f, -3.15f), new Vector3(1.15f, 0.07f, 0.34f), goldTrim);

            // Twin chrome landing skids + angled struts
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 0.74f;
                PrimitiveFactory.Create("Skid" + side, PrimitiveType.Cylinder, root.transform, new Vector3(sx, 0.08f, 0.25f), new Vector3(0.08f, 1.45f, 0.08f), darkMetal).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                PrimitiveFactory.Create("StrutF" + side, PrimitiveType.Cube, root.transform, new Vector3(sx * 0.85f, 0.30f, 0.85f), new Vector3(0.07f, 0.48f, 0.07f), darkMetal).transform.localRotation = Quaternion.Euler(0f, 0f, side * -18f);
                PrimitiveFactory.Create("StrutR" + side, PrimitiveType.Cube, root.transform, new Vector3(sx * 0.85f, 0.30f, -0.45f), new Vector3(0.07f, 0.48f, 0.07f), darkMetal).transform.localRotation = Quaternion.Euler(0f, 0f, side * -18f);
            }
            // Nav lights
            PrimitiveFactory.Create("NavL", PrimitiveType.Sphere, root.transform, new Vector3(-0.76f, 0.76f, 0.25f), Vector3.one * 0.14f, redGlow);
            PrimitiveFactory.Create("NavR", PrimitiveType.Sphere, root.transform, new Vector3(0.76f, 0.76f, 0.25f), Vector3.one * 0.14f, greenGlow);

            // Clean HORIZONTAL 4-blade Main Rotor (rotates strictly around local Y = Vector3.up!)
            var mainHub = new GameObject("MainRotorHub74").transform;
            mainHub.SetParent(root.transform, false);
            mainHub.localPosition = new Vector3(0f, 2.04f, -0.15f);
            PrimitiveFactory.Create("Mast", PrimitiveType.Cylinder, mainHub, new Vector3(0f, -0.10f, 0f), new Vector3(0.14f, 0.18f, 0.14f), darkMetal);
            PrimitiveFactory.Create("HubCap", PrimitiveType.Cylinder, mainHub, Vector3.zero, new Vector3(0.32f, 0.07f, 0.32f), goldTrim);
            PrimitiveFactory.Create("BladeX", PrimitiveType.Cube, mainHub, Vector3.zero, new Vector3(5.6f, 0.04f, 0.22f), darkMetal);
            PrimitiveFactory.Create("BladeZ", PrimitiveType.Cube, mainHub, Vector3.zero, new Vector3(0.22f, 0.04f, 5.6f), darkMetal);

            // Clean VERTICAL Tail Rotor (rotates around local X = Vector3.right!)
            var tailHub = new GameObject("TailRotorHub74").transform;
            tailHub.SetParent(root.transform, false);
            tailHub.localPosition = new Vector3(0.14f, 1.56f, -3.76f);
            PrimitiveFactory.Create("TailBladeA", PrimitiveType.Cube, tailHub, Vector3.zero, new Vector3(0.04f, 0.92f, 0.12f), goldTrim);
            PrimitiveFactory.Create("TailBladeB", PrimitiveType.Cube, tailHub, Vector3.zero, new Vector3(0.04f, 0.12f, 0.92f), goldTrim);

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        static AssetMesh _flyingCarMesh90;

        /// <summary>Stage 90 (report_20261210_111605): clean, recognizable futuristic sports hover-car with proper car proportions, open/low cockpit where the driver sits cleanly inside, and 4 glowing grav-wheel arches.</summary>
        static GameObject BuildModernFlyingCar74()
        {
            if (_flyingCarMesh90 == null || _flyingCarMesh90.Mesh == null)
            {
                var b = new MeshBuilder();
                int body = b.Col(new Color(0.90f, 0.92f, 0.96f), 0.78f);
                int accent = b.Col(new Color(0.14f, 0.42f, 0.84f), 0.72f);
                int dark = b.Col(new Color(0.14f, 0.16f, 0.20f), 0.45f);
                int glass = b.Col(new Color(0.14f, 0.30f, 0.48f), 0.92f, 0.18f);
                int cyan = b.Col(new Color(0.20f, 0.90f, 1.0f), 0.2f, 2.6f);
                int head = b.Col(new Color(1.0f, 0.98f, 0.85f), 0.2f, 2.4f);
                int tail = b.Col(new Color(1.0f, 0.16f, 0.16f), 0.2f, 2.4f);

                // Clean low-slung car body (compact 1.25 x 2.65 footprint, NOT a giant flying saucer!)
                b.Box(new Vector3(0f, 0.28f, 0f), new Vector3(1.18f, 0.28f, 2.52f), body, body);
                b.Box(new Vector3(0f, 0.16f, 0f), new Vector3(1.10f, 0.10f, 2.38f), dark);
                // Sloped front hood & rear trunk deck
                b.SetTRS(new Vector3(0f, 0.42f, 0.86f), Quaternion.Euler(9f, 0f, 0f), Vector3.one);
                b.Box(Vector3.zero, new Vector3(1.10f, 0.16f, 0.86f), body);
                b.ResetTransform();
                b.SetTRS(new Vector3(0f, 0.44f, -0.84f), Quaternion.Euler(-7f, 0f, 0f), Vector3.one);
                b.Box(Vector3.zero, new Vector3(1.12f, 0.20f, 0.82f), body);
                b.ResetTransform();
                // Racing side stripes & fenders
                for (int s = -1; s <= 1; s += 2)
                {
                    b.Box(new Vector3(s * 0.61f, 0.30f, 0f), new Vector3(0.06f, 0.14f, 2.30f), accent);
                    // Front & rear recessed grav-wheel pods tucked cleanly under fenders
                    for (int f = -1; f <= 1; f += 2)
                    {
                        b.Cylinder(new Vector3(s * 0.62f, 0.18f, f * 0.78f), 0.22f, 0.22f, 0.10f, 10, dark);
                        b.Cylinder(new Vector3(s * 0.62f, 0.11f, f * 0.78f), 0.16f, 0.16f, 0.05f, 10, cyan);
                    }
                }
                // Sloped wrap-around windshield pushed cleanly forward (z=0.68) so seated driver at z=-0.14 never clips glass!
                b.SetTRS(new Vector3(0f, 0.62f, 0.68f), Quaternion.Euler(-40f, 0f, 0f), Vector3.one);
                b.Box(Vector3.zero, new Vector3(1.02f, 0.42f, 0.06f), glass);
                b.ResetTransform();
                b.Box(new Vector3(0f, 0.56f, -0.52f), new Vector3(0.96f, 0.34f, 0.10f), dark); // seat back
                // Subtle rear spoiler + crisp LED headlights & taillights
                b.Box(new Vector3(0f, 0.60f, -1.24f), new Vector3(1.16f, 0.05f, 0.20f), dark);
                b.Box(new Vector3(0f, 0.34f, 1.28f), new Vector3(0.98f, 0.08f, 0.06f), head);
                b.Box(new Vector3(0f, 0.38f, -1.27f), new Vector3(1.02f, 0.08f, 0.06f), tail);

                _flyingCarMesh90 = b.Build("ModernFlyingCar90");
            }
            return _flyingCarMesh90.Spawn("ModernFlyingCar74", null, Vector3.zero, Quaternion.identity, Vector3.one, false);
        }

        void UpdateAirTraffic74(float dt)
        {
            if (_planet == null) return;
            UpdateAirVisitors91();
            if (_airVehicles74.Count == 0) return;
            float airBoost = LunarProgram82.Instance != null ? LunarProgram82.Instance.GetAirSpeedFactor82() : 1f;
            float R = _planet.Data != null ? _planet.Data.Radius : 220f;
            for (int i = _airVehicles74.Count - 1; i >= 0; i--)
            {
                var av = _airVehicles74[i];
                if (av.Go == null)
                {
                    if (av.PassengerData != null) av.PassengerData.InAirVehicle91 = false;
                    _airVehicles74.RemoveAt(i);
                    continue;
                }
                av.T += (dt / av.Dur) * (av.IsFlyingCar ? airBoost : 1f);
                if (av.Rotor1 != null) av.Rotor1.Rotate(Vector3.up, dt * 1080f, Space.Self);
                if (av.Rotor2 != null) av.Rotor2.Rotate(Vector3.right, dt * 1440f, Space.Self);

                float flightT = Mathf.Clamp01(av.T);
                // Stage 74 (report 174457): distinct altitude corridors (Cars 12..22u, Helis 24..37u) + right-hand lateral offset so aircraft NEVER intersect!
                float cruiseAlt = av.IsFlyingCar ? (12f + av.Lane * 3.5f) : (24f + av.Lane * 4.5f);
                Vector3 dir;
                float alt;
                float lateralOffset = 0f;
                if (flightT < 0.14f)
                {
                    dir = av.FromDir;
                    alt = Mathf.SmoothStep(0.88f, cruiseAlt, flightT / 0.14f);
                }
                else if (flightT < 0.86f)
                {
                    float u = (flightT - 0.14f) / 0.72f;
                    dir = Vector3.Slerp(av.FromDir, av.ToDir, u).normalized;
                    alt = cruiseAlt + Mathf.Sin(u * Mathf.PI) * 5.5f;
                    lateralOffset = Mathf.Sin(u * Mathf.PI) * (2.8f + av.Lane * 1.8f);
                }
                else
                {
                    dir = av.ToDir;
                    alt = Mathf.SmoothStep(cruiseAlt, 0.88f, (flightT - 0.86f) / 0.14f);
                }

                // Keep real villager's planet coordinates synced live during flight!
                if (av.PassengerData != null && !av.Exited)
                {
                    av.PassengerData.Position = dir;
                    av.PassengerData.PreviousPosition = dir;
                }

                Vector3 ground = _planet.ApproxSurfacePoint(dir);
                if (_planet.TryGetGround(dir, out var gp, out _)) ground = gp;
                Vector3 up = dir.normalized;
                Vector3 fwd = SphericalMath.ProjectTangent(av.ToDir - av.FromDir, up, Vector3.forward);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.Cross(up, Vector3.right);
                Vector3 right = Vector3.Cross(up, fwd.normalized).normalized;
                av.Go.transform.SetPositionAndRotation(ground + up * alt + right * lateralOffset, Quaternion.LookRotation(fwd.normalized, up));

                // Stage 91 (report 124750): As soon as the craft touches down, disembark the REAL villager so they walk into the city & do real business!
                if (av.T >= 1.0f && !av.Exited)
                {
                    av.Exited = true;
                    if (av.PassengerGo != null) av.PassengerGo.SetActive(false);
                    DisembarkAirPassenger91(av, R);
                }

                if (av.T >= 1.08f)
                {
                    if (av.Go != null) Destroy(av.Go);
                    _airVehicles74.RemoveAt(i);
                }
            }
        }

        void DisembarkAirPassenger91(AirVehicle74 av, float R)
        {
            var pax = av.PassengerData;
            if (pax == null) return;
            pax.InAirVehicle91 = false;
            if (!pax.Alive) return;

            Vector3 stepOff = av.ToDir;
            SphericalMath.TangentBasis(av.ToDir, out var t1, out var t2);
            Vector3 beside = SphericalMath.Rotate(av.ToDir, t1, 2.2f / R);
            if (_planet.Data != null && !_planet.Data.IsWater(beside)) stepOff = beside;
            pax.Position = stepOff;
            pax.PreviousPosition = stepOff;

            var destS = _settlements != null ? _settlements.GetSettlement(av.DestSettlementId) : null;
            var origS = _settlements != null ? _settlements.GetSettlement(av.OriginSettlementId) : null;

            if (!av.IsReturnTrip)
            {
                // Real visit & business errand in the destination city!
                Vector3 walkTarget = destS != null ? destS.Center.normalized : stepOff;
                pax.Destination = walkTarget;
                pax.Action = ActionType.Socialize;
                pax.Phase = ActionPhase.Moving;
                pax.Happiness = Mathf.Min(100f, pax.Happiness + 8f);
                if (pax.History != null && pax.History.Count < 48)
                    pax.History.Add(Loc.T($"Прилетів у справах до «{av.DestName}»", $"Flew on business to «{av.DestName}»"));
                if (destS != null && destS.Stock != null) destS.Stock.Money += 8f;
                if (origS != null && origS.Stock != null) origS.Stock.Money += 8f;

                _airVisitors91.Add(new AirVisitor91
                {
                    Villager = pax,
                    HomeSettlementId = av.OriginSettlementId,
                    VisitedSettlementId = av.DestSettlementId,
                    HomePadId = av.OriginPadId,
                    VisitPadId = av.DestPadId,
                    IsFlyingCar = av.IsFlyingCar,
                    ReturnAtTime = Time.time + UnityEngine.Random.Range(16f, 26f)
                });
            }
            else
            {
                // Safely returned home!
                if (destS != null) pax.Destination = destS.Center.normalized;
                pax.Action = ActionType.Socialize;
                pax.Phase = ActionPhase.Moving;
                pax.Happiness = Mathf.Min(100f, pax.Happiness + 6f);
                if (pax.History != null && pax.History.Count < 48)
                    pax.History.Add(Loc.T($"Повернувся додому з «{av.OriginName}»", $"Returned home from «{av.OriginName}»"));
            }
        }

        void UpdateAirVisitors91()
        {
            if (_airVisitors91.Count == 0 || _settlements == null) return;
            float now = Time.time;
            for (int i = _airVisitors91.Count - 1; i >= 0; i--)
            {
                var vis = _airVisitors91[i];
                var v = vis.Villager;
                if (v == null || !v.Alive) { _airVisitors91.RemoveAt(i); continue; }
                if (now < vis.ReturnAtTime) continue;
                if (v.Carried || v.Possessed || v.InAirVehicle91) continue;

                var visitS = _settlements.GetSettlement(vis.VisitedSettlementId);
                var homeS = _settlements.GetSettlement(vis.HomeSettlementId);
                BuildingData fromPad = FindPadById91(visitS, vis.VisitPadId);
                BuildingData toPad = FindPadById91(homeS, vis.HomePadId);

                if (visitS != null && homeS != null && fromPad != null && toPad != null)
                {
                    if (_airVehicles74.Count < 6 && !IsPadReserved74(fromPad.Id) && !IsPadReserved74(toPad.Id))
                    {
                        _airVisitors91.RemoveAt(i);
                        LaunchAirFlight91(v, visitS, fromPad, homeS, toPad, vis.IsFlyingCar, true);
                    }
                }
                else
                {
                    // Fallback if a pad was demolished: safely walk/return home
                    if (homeS != null)
                    {
                        v.Position = homeS.Center.normalized;
                        v.PreviousPosition = v.Position;
                        v.Destination = v.Position;
                    }
                    _airVisitors91.RemoveAt(i);
                }
            }
        }

        static BuildingData FindPadById91(SettlementData s, int padId)
        {
            if (s == null || s.Erased || s.Buildings == null) return null;
            BuildingData fallback = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || !b.Usable || b.Burned) continue;
                if (b.Id == padId) return b;
                if (b.Type == BuildingType.LandingPad || b.Type == BuildingType.CarPad) fallback = b;
            }
            return fallback;
        }

        void LaunchRocketFrom(SettlementData s, BuildingData pad)
        {
            LoadedFood = LoadedWood = LoadedStone = LoadedFuel = LoadedBatteries = 0f;
            _launchSettlementId = s.Id;
            _launchUp = pad.Position.normalized;
            _launchOrigin = _planet.ApproxSurfacePoint(pad.Position);
            if (_planet.TryGetGround(pad.Position, out var gp, out _)) _launchOrigin = gp;

            // Stage 74 (report 234647): spawn ONLY the sleek Orbital Rocket (NOT the concrete launchpad & gantry tower!)
            _launchingRocket = BlenderModelLoader72.TrySpawn("Models/RocketOnly74", "LaunchRocket74", null, 0.92f)
                               ?? PrimitiveFactory.Create("LaunchRocket74", PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(1.1f, 3.8f, 1.1f), MaterialFactory.GetLit(Color.white, 0.4f, 0.2f));
            _launchingRocket.transform.SetPositionAndRotation(_launchOrigin + _launchUp * 0.6f, Quaternion.FromToRotation(Vector3.up, _launchUp));

            var fxGo = new GameObject("RocketExhaust");
            fxGo.transform.SetParent(_launchingRocket.transform, false);
            fxGo.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            fxGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var ps = fxGo.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(6f, 14f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.86f, 0.25f, 0.95f), new Color(1f, 0.35f, 0.05f, 0.90f));
            m.maxParticles = 160;
            var em = ps.emission;
            em.rateOverTime = 120f;
            var pr = fxGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null) pr.sharedMaterial = MaterialFactory.NewGlow(new Color(1f, 0.65f, 0.15f, 0.9f), 2.5f, true, true, 1);

            _launchT = 0f;
            RocketsLaunched++;
            ColonyStructures90.Instance?.MarkPadLaunched91(pad.Position, 40f);
            Notifications.Post("ЗАПУСК РАКЕТИ! «" + s.Name + "» відправило 4 колоністів на супутник для заснування купольної колонії!", pad.Position);
        }

        void ArriveAtMoon()
        {
            if (_launchingRocket != null) { Destroy(_launchingRocket); _launchingRocket = null; }
            _launchT = -1f;
            ColonyFounded = true;
            int maxMoons = Mathf.Clamp(Universe30.Moons, 1, 3);
            ColonizedMoons = Mathf.Clamp(RocketsLaunched, 1, maxMoons);
            ActiveMoonIndex = Mathf.Clamp(ColonizedMoons - 1, 0, maxMoons - 1);
            MoonFood += NeedFood;
            EnsureMoonScene();
            if (_lunarGroundMr != null)
                _lunarGroundMr.sharedMaterial = MaterialFactory.GetLit(MoonGroundColors[ActiveMoonIndex], 0.06f, 0f);

            // Pick 4 trained real colonist names from LunarProgram82 (or fallback names)
            SettlementData launchCity = null;
            if (_settlements != null && _launchSettlementId >= 0)
            {
                var slist = _settlements.Settlements;
                for (int si = 0; si < slist.Count; si++)
                    if (slist[si] != null && slist[si].Id == _launchSettlementId) { launchCity = slist[si]; break; }
            }
            var trained = LunarProgram82.Instance?.ConsumeTrainedCrewNames(launchCity, 4);
            string[] names = { "Олександр", "Марія", "Богдан", "Софія", "Дмитро", "Анна", "Тарас", "Олена" };
            for (int k = 0; k < 4; k++)
            {
                bool fem = (k % 2 == 1);
                string baseName = (trained != null && k < trained.Count && !string.IsNullOrEmpty(trained[k]))
                    ? trained[k]
                    : names[(RocketsLaunched * 4 + k) % names.Length];
                string nm = baseName + Loc.T(" (Астронавт)", " (Astronaut)");
                SpawnMoonColonist(nm, fem, 22f + k * 3f);
            }
            LunarProgram82.Instance?.NotifyRocketArrived(ActiveMoonIndex);
            Notifications.Post(Loc.T(
                "КОЛОНІЯ НА СУПУТНИКУ! Ракета успішно сіла — під куполом «" + ColonyName + "» уже живуть " + _colonists.Count + " астронавтів! Натисніть «Місяць» угорі.",
                "LUNAR COLONY! Rocket landed safely — " + _colonists.Count + " astronauts are now working in «" + ColonyName + "»! Click «Moon» at the top."));
        }

        void EnsureMoonScene()
        {
            if (_moonRoot != null) return;
            _moonRoot = new GameObject("MoonColonyScene74");
            _moonRoot.transform.position = MoonOrigin;

            var lunarRegolith = MaterialFactory.GetLit(new Color(0.56f, 0.57f, 0.60f), 0.06f, 0f);
            var craterRim = MaterialFactory.GetLit(new Color(0.46f, 0.47f, 0.51f), 0.06f, 0f);
            var steel = MaterialFactory.GetLit(new Color(0.32f, 0.36f, 0.44f), 0.55f, 0.65f);
            var whiteHull = MaterialFactory.GetLit(new Color(0.92f, 0.94f, 0.97f), 0.35f, 0.15f);
            var solarBlue = MaterialFactory.GetLit(new Color(0.10f, 0.24f, 0.58f), 0.78f, 0.45f);
            var grass = MaterialFactory.GetLit(new Color(0.28f, 0.62f, 0.26f), 0.12f, 0f);
            var soil = MaterialFactory.GetLit(new Color(0.36f, 0.25f, 0.16f), 0.08f, 0f);
            var glowCyan = MaterialFactory.NewGlow(new Color(0.35f, 0.82f, 1.0f, 0.90f), 1.6f, true, true, 1) ?? steel;

            // Stage 74 (reports 140940, 141008, 141025): position LunarSphere at y = -48.95 and flatten north pole (n.y > 0.90)
            // so the curved lunar mesh NEVER pokes up through DomeGrassFloor or buries colonists, trees & crops!
            var gObj = new GameObject("LunarSphere");
            gObj.transform.SetParent(_moonRoot.transform, false);
            gObj.transform.localPosition = new Vector3(0f, -48.95f, 0f);
            var sphereMesh = PlanetBuilder.BuildSphere(28, 48.0f, "MoonSurface74");
            var verts = sphereMesh.vertices;
            for (int vi = 0; vi < verts.Length; vi++)
            {
                Vector3 n = verts[vi].normalized;
                float poleFade = Mathf.Clamp01((0.90f - n.y) * 5.0f);
                float hNoise = (Mathf.PerlinNoise(n.x * 4.2f + 11f, n.z * 4.2f + n.y * 3.1f) - 0.5f) * 1.35f
                             + (Mathf.PerlinNoise(n.x * 11f + 3f, n.y * 11f + n.z * 9f) - 0.5f) * 0.40f;
                verts[vi] = n * (48.0f + hNoise * poleFade);
            }
            sphereMesh.vertices = verts;
            sphereMesh.RecalculateNormals();
            gObj.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            _lunarGroundMr = gObj.AddComponent<MeshRenderer>();
            _lunarGroundMr.sharedMaterial = lunarRegolith;

            // Stage 74 (report 011300): subtle, natural small regolith pebbles & stones (NO oversized dark blobs!)
            var rockDark = MaterialFactory.GetLit(new Color(0.42f, 0.43f, 0.46f), 0.02f, 0f);
            var rockLight = MaterialFactory.GetLit(new Color(0.60f, 0.61f, 0.64f), 0.02f, 0f);
            var rng = new System.Random(7474);
            for (int i = 0; i < 55; i++)
            {
                Vector3 dir = new Vector3((float)(rng.NextDouble() * 2 - 1), (float)(rng.NextDouble() * 2 - 1), (float)(rng.NextDouble() * 2 - 1)).normalized;
                if (dir.y > 0.90f) continue; // keep dome interior completely clear
                float sz = 0.14f + (float)rng.NextDouble() * 0.34f;
                var rk = PrimitiveFactory.Create("MoonRock" + i, PrimitiveType.Sphere, _moonRoot.transform,
                    new Vector3(0f, -48.95f, 0f) + dir * 47.95f,
                    new Vector3(sz * 1.25f, sz * 0.55f, sz * 0.95f), (i & 1) == 0 ? rockDark : rockLight);
                rk.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir) * Quaternion.Euler(0f, i * 31f, 0f);
            }

            // Pressurized Geodesic Biodome: Unity Cylinder has native height 2.0, so scale.y=0.35 -> top at +0.43m, Grass top at +0.50m -> ZERO clipping!
            PrimitiveFactory.Create("DomeBaseRing", PrimitiveType.Cylinder, _moonRoot.transform, new Vector3(0f, 0.08f, 0f), new Vector3(24.6f, 0.35f, 24.6f), steel);
            PrimitiveFactory.Create("DomeGrassFloor", PrimitiveType.Cylinder, _moonRoot.transform, new Vector3(0f, 0.45f, 0f), new Vector3(22.8f, 0.05f, 22.8f), grass);

            // Crystal-clear Translucent Glass Biodome (alpha 0.07 so interior is never foggy!) + Geodesic Ribs
            var dome = PrimitiveFactory.Create("GlassBiodome", PrimitiveType.Sphere, _moonRoot.transform, new Vector3(0f, 0.35f, 0f), new Vector3(23.8f, 21.6f, 23.8f), null);
            var dmr = dome.GetComponent<MeshRenderer>();
            if (dmr != null)
            {
                Shader gSh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var gMat = new Material(gSh);
                if (gMat.HasProperty("_BaseColor")) gMat.SetColor("_BaseColor", new Color(0.70f, 0.92f, 1.0f, 0.07f));
                if (gMat.HasProperty("_Surface")) gMat.SetFloat("_Surface", 1f);
                if (gMat.HasProperty("_SrcBlend")) gMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (gMat.HasProperty("_DstBlend")) gMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (gMat.HasProperty("_ZWrite")) gMat.SetFloat("_ZWrite", 0f);
                gMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                gMat.renderQueue = 3000;
                dmr.sharedMaterial = gMat;
                dmr.shadowCastingMode = ShadowCastingMode.Off;
            }
            // 6 arched titanium geodesic ribs framing the glass dome
            for (int r = 0; r < 6; r++)
            {
                float yaw = r * 30f;
                for (int s = 0; s < 10; s++)
                {
                    float elev = (s + 0.5f) * Mathf.PI / 10f;
                    float radH = Mathf.Cos(elev) * 11.92f;
                    float radY = Mathf.Sin(elev) * 10.82f + 0.25f;
                    Vector3 rp = Quaternion.Euler(0f, yaw, 0f) * new Vector3(radH, radY, 0f);
                    var rib = PrimitiveFactory.Create("DomeRib", PrimitiveType.Cube, _moonRoot.transform, rp, new Vector3(0.24f, 3.8f, 0.24f), steel);
                    rib.transform.localRotation = Quaternion.Euler(0f, yaw, elev * Mathf.Rad2Deg);
                }
            }

            // Inside the Dome: Habitat Pods + Central O2 Core + REAL Trees + Varied Crops (wheat, vegetables, flowers)!
            for (int i = 0; i < 3; i++)
            {
                float a = i * (Mathf.PI * 2f / 3f) + 0.4f;
                Vector3 hp = new Vector3(Mathf.Cos(a) * 7.2f, 1.32f, Mathf.Sin(a) * 7.2f);
                PrimitiveFactory.Create("HabPod" + i, PrimitiveType.Capsule, _moonRoot.transform, hp, new Vector3(2.8f, 1.3f, 2.8f), whiteHull);
                PrimitiveFactory.Create("HabWindow" + i, PrimitiveType.Cube, _moonRoot.transform, hp + new Vector3(0f, 0.2f, 0f), new Vector3(3.0f, 0.45f, 0.9f), glowCyan);
            }
            PrimitiveFactory.Create("O2Core", PrimitiveType.Cylinder, _moonRoot.transform, new Vector3(0f, 2.0f, 0f), new Vector3(1.8f, 3.4f, 1.8f), whiteHull);
            PrimitiveFactory.Create("O2Glow", PrimitiveType.Cylinder, _moonRoot.transform, new Vector3(0f, 3.2f, 0f), new Vector3(2.0f, 0.45f, 2.0f), glowCyan);

            // Real stylized fruit trees growing inside the pressurized Biodome!
            Vector3[] treeSpots = { new Vector3(-4.2f, 0.40f, 4.6f), new Vector3(4.5f, 0.40f, 4.2f), new Vector3(-5.0f, 0.40f, -3.8f), new Vector3(4.8f, 0.40f, -4.4f) };
            for (int ti = 0; ti < treeSpots.Length; ti++)
            {
                int fk = (ti & 1) == 0 ? (int)FloraKind.WildApple : (int)FloraKind.WildPear;
                var tr = AssetLibrary.FloraPlantBase(fk, ti % 3).Spawn("MoonTree_" + ti, _moonRoot.transform, treeSpots[ti], Quaternion.Euler(0f, ti * 77f, 0f), Vector3.one * 0.95f, false);
                AssetLibrary.FloraHarvest(fk, ti % 3).Spawn("MoonFruit_" + ti, tr.transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
            }

            // Varied crop plots (wheat, potato, cabbage, flowers) growing inside the dome!
            CropKind[] moonCrops = { CropKind.Wheat, CropKind.Potato, CropKind.Cabbage, CropKind.Flowers };
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.78f;
                Vector3 fp = new Vector3(Mathf.Cos(a) * 4.0f, 0.56f, Mathf.Sin(a) * 4.0f);
                PrimitiveFactory.Create("HydroBed" + i, PrimitiveType.Cube, _moonRoot.transform, fp, new Vector3(2.8f, 0.32f, 1.5f), soil);
                var plantMesh = AssetLibrary.CropPlant(moonCrops[i], 5, i % 3);
                if (plantMesh != null)
                {
                    for (int px = -1; px <= 1; px++)
                        plantMesh.Spawn("MoonCrop_" + i + "_" + px, _moonRoot.transform, fp + new Vector3(px * 0.72f, 0.18f, 0f), Quaternion.Euler(0f, (i + px) * 40f, 0f), Vector3.one * 1.15f, false);
                }
            }

            // Stage 74 (reports 011116, 011130, 011329): Anchor Airlock, Rocket Landing Pad & Solar Collector DIRECTLY onto the curved Moon sphere (ZERO floating!)
            Vector3 sphereC = new Vector3(0f, -48.0f, 0f);
            Vector3 padDir = new Vector3(17.5f, 48.0f, 0f).normalized;
            Vector3 padSurf = sphereC + padDir * 48.0f;
            Quaternion padRot = Quaternion.FromToRotation(Vector3.up, padDir);

            PrimitiveFactory.Create("Airlock", PrimitiveType.Cube, _moonRoot.transform, new Vector3(12.2f, 0.15f, 0f), new Vector3(4.8f, 2.2f, 2.4f), steel);

            var padRoot = new GameObject("MoonPadRoot").transform;
            padRoot.SetParent(_moonRoot.transform, false);
            padRoot.localPosition = padSurf;
            padRoot.localRotation = padRot;
            // Deep grounded pedestal extending 2.6m INTO the lunar sphere so it NEVER floats on the curve!
            PrimitiveFactory.Create("MoonPad", PrimitiveType.Cylinder, padRoot, new Vector3(0f, -1.15f, 0f), new Vector3(6.6f, 2.6f, 6.6f), steel);
            var lr = BlenderModelLoader72.TrySpawn("Models/RocketOnly74", "LandedRocket74", padRoot, 0.92f);
            if (lr != null) lr.transform.localPosition = new Vector3(0f, 0.15f, 0f);

            Vector3 solDir = new Vector3(-16.5f, 48.0f, 0f).normalized;
            Vector3 solSurf = sphereC + solDir * 48.0f;
            Quaternion solRot = Quaternion.FromToRotation(Vector3.up, solDir);
            var solRoot = new GameObject("LunarSolarRoot").transform;
            solRoot.SetParent(_moonRoot.transform, false);
            solRoot.localPosition = solSurf;
            solRoot.localRotation = solRot;
            PrimitiveFactory.Create("SolarFoundation", PrimitiveType.Cube, solRoot, new Vector3(0f, -0.85f, 0f), new Vector3(2.4f, 1.9f, 2.0f), steel);
            var solarGo = BlenderModelLoader72.TrySpawn("Models/SolarArray74", "LunarSolarStation74", solRoot, 1.05f);
            if (solarGo != null) solarGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);

            // Bright warm dome interior light
            var ltGo = new GameObject("DomeLight");
            ltGo.transform.SetParent(_moonRoot.transform, false);
            ltGo.transform.localPosition = new Vector3(0f, 8.5f, 0f);
            var lt = ltGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(0.95f, 0.97f, 1.0f);
            lt.intensity = 3.2f;
            lt.range = 42f;

            // Stage 82: attach Lunar Drill, Atmosphere Generators, Crater Lakes & Exterior Terraforming Trees
            LunarProgram82.Instance?.AttachToMoonScene(_moonRoot.transform, _lunarGroundMr);

            _moonRoot.SetActive(false);
        }

        void SpawnMoonColonist(string name, bool female, float age)
        {
            if (_moonRoot == null) return;
            var go = new GameObject("MoonColonist_" + _colonists.Count);
            go.transform.SetParent(_moonRoot.transform, false);
            float ang = _colonists.Count * 1.4f;
            Vector3 start = new Vector3(Mathf.Cos(ang) * 4.5f, 0.56f, Mathf.Sin(ang) * 4.5f);
            go.transform.localPosition = start;

            // Stage 74 (report 001630): spawn REAL stylized game villagers via CharacterBuilder so colonists match the game's art style 100%!
            var rng = new System.Random(7400 + _colonists.Count * 37);
            var sp = SpeciesRegistry.Get("human");
            var vd = new VillagerData
            {
                Id = -(74000 + _colonists.Count),
                FirstName = name,
                Gender = female ? Gender.Female : Gender.Male,
                AgeYears = age,
                SpeciesId = "human",
                Appearance = Appearance.Random(rng, female ? Gender.Female : Gender.Male)
            };
            CharacterRig rig = null;
            try { rig = CharacterBuilder.Build(go.transform, vd, LifeStage.Adult, sp); }
            catch { }

            _colonists.Add(new MoonColonist { Name = name, Female = female, Age = age, Go = go, Rig = rig, Target = start, Wait = 1f });
        }

        void Update()
        {
            // Stage 74 (report 234718): allow pressing F2 OR clicking the 3D Moon sphere in space to jump straight into the Lunar Colony!
            if (ColonyFounded && !MainMenuPanel.IsBlocking)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.f2Key.wasPressedThisFrame) ToggleMoonView();
                var mouse = Mouse.current;
                if (!_viewingMoon && mouse != null && mouse.leftButton.wasPressedThisFrame && !UiBlocker.IsPointerOverUi && _camera != null && _camera.Cam != null)
                {
                    Ray ray = _camera.Cam.ScreenPointToRay(mouse.position.ReadValue());
                    if (Physics.Raycast(ray, out var hit, 5000f) && hit.collider != null && hit.collider.name.StartsWith("Moon"))
                    {
                        EnterMoonView();
                        return;
                    }
                }
            }

            var clk = _clock ?? (GameRoot.Instance != null ? GameRoot.Instance.Clock : null);
            bool simPaused = (clk != null && (clk.State.IsPaused || clk.EffectiveSpeed <= 0.001f)) || Time.timeScale <= 0.001f;
            float simDt = simPaused ? 0f : Time.deltaTime * Mathf.Clamp(clk != null ? clk.EffectiveSpeed : 1f, 0.5f, 4f);

            // 1. Animate active Rocket Launch off the planet into space (freezes cleanly on Pause!)
            if (!simPaused && _launchingRocket != null && _launchT >= 0f)
            {
                _launchT += simDt / 9.5f;
                float alt = Mathf.Pow(Mathf.Clamp01(_launchT), 2.4f) * 320f;
                _launchingRocket.transform.position = _launchOrigin + _launchUp * (0.5f + alt);
                if (_launchT >= 1f) ArriveAtMoon();
            }

            // 1b. Animate inter-settlement Helicopters & Flying Cars (Stage 74 report 171402: freezes cleanly on Pause!)
            if (!simPaused) UpdateAirTraffic74(simDt);

            // 2. Animate Lunar Colonists walking naturally (with leg/arm stride!) inside the Biodome + optional Possession control!
            if (_viewingMoon && _moonRoot != null)
            {
                var kb = Keyboard.current;
                if (kb != null && kb.gKey.wasPressedThisFrame && _colonists.Count > 0)
                {
                    _possessedIdx = _possessedIdx >= 0 ? -1 : 0;
                    if (_possessedIdx >= 0 && _colonists[_possessedIdx].Go != null)
                        _possessYaw = _colonists[_possessedIdx].Go.transform.localEulerAngles.y;
                }

                float dt = Time.deltaTime;
                for (int i = 0; i < _colonists.Count; i++)
                {
                    var c = _colonists[i];
                    if (c.Go == null) continue;
                    bool moving = false;

                    if (i == _possessedIdx)
                    {
                        // Stage 74 (report 011234): direct player control of the possessed Lunar Colonist!
                        Vector2 mv = Vector2.zero;
                        if (kb != null)
                        {
                            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mv.y += 1f;
                            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mv.y -= 1f;
                            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mv.x += 1f;
                            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mv.x -= 1f;
                            if (kb.qKey.isPressed) _possessYaw -= 90f * Time.unscaledDeltaTime;
                            if (kb.eKey.isPressed) _possessYaw += 90f * Time.unscaledDeltaTime;
                        }
                        if (mv.sqrMagnitude > 0.01f)
                        {
                            mv.Normalize();
                            float rad = _possessYaw * Mathf.Deg2Rad;
                            Vector3 f = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                            Vector3 r = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                            Vector3 dir = (f * mv.y + r * mv.x).normalized;
                            Vector3 next = c.Go.transform.localPosition + dir * (3.2f * Time.unscaledDeltaTime);
                            next.y = 0.54f;
                            Vector2 xz = new Vector2(next.x, next.z);
                            if (xz.magnitude > 10.2f) { xz = xz.normalized * 10.2f; next.x = xz.x; next.z = xz.y; }
                            c.Go.transform.localPosition = next;
                            c.Go.transform.localRotation = Quaternion.Slerp(c.Go.transform.localRotation, Quaternion.LookRotation(dir, Vector3.up), Time.unscaledDeltaTime * 10f);
                            moving = true;
                        }
                    }
                    else
                    {
                        Vector3 pos = c.Go.transform.localPosition;
                        Vector3 diff = c.Target - pos; diff.y = 0f;
                        if (diff.sqrMagnitude < 0.25f)
                        {
                            c.Wait -= dt;
                            if (c.Wait <= 0f)
                            {
                                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                                float r = UnityEngine.Random.Range(2.4f, 9.2f);
                                c.Target = new Vector3(Mathf.Cos(a) * r, 0.54f, Mathf.Sin(a) * r);
                                c.Wait = UnityEngine.Random.Range(1.5f, 4.5f);
                            }
                        }
                        else
                        {
                            Vector3 step = diff.normalized * (1.8f * dt);
                            c.Go.transform.localPosition = pos + step;
                            c.Go.transform.localRotation = Quaternion.Slerp(c.Go.transform.localRotation, Quaternion.LookRotation(diff.normalized, Vector3.up), dt * 6f);
                            moving = true;
                        }
                    }

                    // Stage 74 (report 011213): smooth natural walking limb animation on CharacterRig!
                    if (c.Rig != null && c.Rig.Joints != null)
                    {
                        c.WalkPhase = moving ? (c.WalkPhase + Time.unscaledDeltaTime * 7.5f) : Mathf.Lerp(c.WalkPhase, 0f, Time.unscaledDeltaTime * 8f);
                        float sw = moving ? Mathf.Sin(c.WalkPhase) * 26f : 0f;
                        if (c.Rig.Joints[CharacterRig.JUpperLegL] != null) c.Rig.Joints[CharacterRig.JUpperLegL].localRotation = Quaternion.Euler(sw, 0f, 0f);
                        if (c.Rig.Joints[CharacterRig.JUpperLegR] != null) c.Rig.Joints[CharacterRig.JUpperLegR].localRotation = Quaternion.Euler(-sw, 0f, 0f);
                        if (c.Rig.Joints[CharacterRig.JUpperArmL] != null) c.Rig.Joints[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-sw * 0.7f, 0f, 0f);
                        if (c.Rig.Joints[CharacterRig.JUpperArmR] != null) c.Rig.Joints[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(sw * 0.7f, 0f, 0f);
                    }
                }
            }
        }

        void LateUpdate()
        {
            // Stage 74 (report 233233): drive Moon camera in LateUpdate so PlanetCamera/EnvironmentFx never overwrite it!
            if (_viewingMoon && _moonRoot != null)
            {
                RenderSettings.fog = false;
                UpdateMoonCamera();
            }
        }

        void UpdateMoonCamera()
        {
            if (_camera == null || _camera.Cam == null) return;
            float dt = Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (_possessedIdx >= 0) { _possessedIdx = -1; return; }
                ExitMoonView();
                return;
            }

            // Stage 74 (report 011234): 3rd-person follow camera when possessing a Moon Colonist!
            if (_possessedIdx >= 0 && _possessedIdx < _colonists.Count && _colonists[_possessedIdx].Go != null)
            {
                if (mouse != null && !UiBlocker.IsPointerOverUi && (mouse.rightButton.isPressed || mouse.middleButton.isPressed))
                {
                    Vector2 d = mouse.delta.ReadValue();
                    _possessYaw += d.x * 0.25f;
                    _possessPitch = Mathf.Clamp(_possessPitch - d.y * 0.18f, 4f, 55f);
                }
                Vector3 cPos = _colonists[_possessedIdx].Go.transform.position;
                Quaternion rot = Quaternion.Euler(_possessPitch, _possessYaw, 0f);
                Vector3 camPos = cPos + Vector3.up * 1.65f - rot * Vector3.forward * 4.2f;
                _camera.transform.position = Vector3.Lerp(_camera.transform.position, camPos, MathUtil.Damp(14f, dt));
                _camera.transform.LookAt(cPos + Vector3.up * 1.25f);
                return;
            }
            if (kb != null)
            {
                Vector2 move = Vector2.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (move.sqrMagnitude > 0.001f)
                {
                    move.Normalize();
                    float rad = _targetYaw * Mathf.Deg2Rad;
                    Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                    Vector3 right = new Vector3(Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                    float speed = Mathf.Lerp(10f, 36f, Mathf.InverseLerp(10f, 75f, _targetDist));
                    _targetPan += (fwd * move.y + right * move.x) * (speed * dt);
                    _targetPan.x = Mathf.Clamp(_targetPan.x, -45f, 45f);
                    _targetPan.z = Mathf.Clamp(_targetPan.z, -45f, 45f);
                }
                if (kb.qKey.isPressed) _targetYaw -= 75f * dt;
                if (kb.eKey.isPressed) _targetYaw += 75f * dt;
            }

            if (mouse != null && !UiBlocker.IsPointerOverUi)
            {
                if (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
                {
                    _orbiting = true;
                    _lastPointer = mouse.position.ReadValue();
                }
                if (mouse.rightButton.wasReleasedThisFrame || mouse.middleButton.wasReleasedThisFrame) _orbiting = false;
                if (_orbiting)
                {
                    Vector2 cur = mouse.position.ReadValue();
                    Vector2 d = cur - _lastPointer;
                    _lastPointer = cur;
                    _targetYaw += d.x * 0.32f;
                    // Stage 74 (report 001630): full spherical rotation around the Moon planet when zoomed out, or smooth colony orbit close up!
                    float minPitch = _targetDist > 60f ? -82f : 8f;
                    _targetPitch = Mathf.Clamp(_targetPitch - d.y * 0.28f, minPitch, 85f);
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    _targetDist = Mathf.Clamp(_targetDist - Mathf.Sign(scroll) * Mathf.Max(2.2f, _targetDist * 0.16f), 8f, 155f);
            }
            else _orbiting = false;

            float k = MathUtil.Damp(10f, dt);
            _camPan = Vector3.Lerp(_camPan, _targetPan, k);
            _camYaw = Mathf.Lerp(_camYaw, _targetYaw, k);
            _camPitch = Mathf.Lerp(_camPitch, _targetPitch, k);
            _camDist = Mathf.Lerp(_camDist, _targetDist, k);
            ApplyMoonCameraImmediate();
        }

        void ApplyMoonCameraImmediate()
        {
            if (_camera == null) return;
            Quaternion q = Quaternion.Euler(_camPitch, _camYaw, 0f);
            // Smoothly shift orbit center from colony pad (close-up) to true Moon sphere center (planet-view spin!)
            float globeT = Mathf.InverseLerp(52f, 95f, _camDist);
            Vector3 colonyFocus = MoonOrigin + new Vector3(_camPan.x, 2.2f, _camPan.z);
            Vector3 globeCenter = MoonOrigin + new Vector3(0f, -47.9f, 0f);
            Vector3 lookAt = Vector3.Lerp(colonyFocus, globeCenter, globeT);
            _camera.transform.position = lookAt - q * Vector3.forward * _camDist;
            _camera.transform.LookAt(lookAt);
        }

        void OnGUI()
        {
            if (!_viewingMoon || MainMenuPanel.IsBlocking) return;
            UiStyles.Ensure();
            UiScale.Apply();
            float w = UiScale.VirtualWidth;
            var lp = LunarProgram82.Instance;
            int terraPct = lp != null ? Mathf.RoundToInt(lp.GetTerraforming01(ActiveMoonIndex) * 100f) : 0;
            float panelH = ColonizedMoons > 1 ? 128f : 96f;
            _moonHudRect = new Rect((w - 760f) * 0.5f, 54f, 760f, panelH);
            GUI.Box(_moonHudRect, GUIContent.none, UiStyles.Panel);

            string title = Loc.T("Колонія на супутнику «" + ColonyName + "»", "Lunar Dome Colony «" + ColonyName + "»");
            string stats = Loc.T(
                "Астронавтів: " + _colonists.Count + "  ·  Їжа: " + MoonFood.ToString("0") + "  ·  Кисень: " + MoonOxygen.ToString("0") + "%  ·  Супутників: " + ColonizedMoons + "/" + Mathf.Clamp(Universe30.Moons, 1, 3),
                "Astronauts: " + _colonists.Count + "  ·  Food: " + MoonFood.ToString("0") + "  ·  Oxygen: " + MoonOxygen.ToString("0") + "%  ·  Moons: " + ColonizedMoons + "/" + Mathf.Clamp(Universe30.Moons, 1, 3));

            GUI.Label(new Rect(_moonHudRect.x + 16f, _moonHudRect.y + 6f, 440f, 24f), title, UiStyles.Header);
            GUI.Label(new Rect(_moonHudRect.x + 16f, _moonHudRect.y + 29f, 440f, 20f), stats, UiStyles.Small);

            if (lp != null)
            {
                int shiftPct = Mathf.Clamp(Mathf.RoundToInt((lp.ShiftHours / LunarProgram82.ShiftDurationHours) * 100f), 0, 100);
                string stats82 = Loc.T(
                    "He-3: " + lp.TotalHelium3.ToString("0") + " (+" + lp.PendingHelium3.ToString("0") + ")  ·  Титан: " + lp.TotalTitanium.ToString("0") + " (+" + lp.PendingTitanium.ToString("0") + ")  ·  Тераформування: " + terraPct + "%  ·  Зміна: " + shiftPct + "%  ·  Героїв: " + lp.SpaceHeroesCount,
                    "He-3: " + lp.TotalHelium3.ToString("0") + " (+" + lp.PendingHelium3.ToString("0") + ")  ·  Titanium: " + lp.TotalTitanium.ToString("0") + " (+" + lp.PendingTitanium.ToString("0") + ")  ·  Terraforming: " + terraPct + "%  ·  Shift: " + shiftPct + "%  ·  Heroes: " + lp.SpaceHeroesCount);
                GUI.Label(new Rect(_moonHudRect.x + 16f, _moonHudRect.y + 50f, 728f, 20f), stats82, UiStyles.Small);

                // Stage 82 action buttons: Terraform (+15% for 25 Faith) & Return Crew now
                string terraBtn = terraPct >= 100
                    ? Loc.T("Тераформовано 100%", "Terraformed 100%")
                    : Loc.T("Тераформувати +15% (25 Віри)", "Terraform +15% (25 Faith)");
                if (GUI.Button(new Rect(_moonHudRect.x + 16f, _moonHudRect.y + 70f, 224f, 22f), terraBtn, terraPct >= 100 ? UiStyles.ButtonActive : UiStyles.Button))
                    lp.TryGodTerraformActiveMoon();

                if (_colonists.Count >= 2)
                {
                    if (GUI.Button(new Rect(_moonHudRect.x + 248f, _moonHudRect.y + 70f, 196f, 22f),
                        Loc.T("Повернути зміну на Землю", "Return Crew to Earth"), UiStyles.Button))
                        lp.TriggerCrewReturnNow();
                }
            }

            if (_colonists.Count > 0)
            {
                string posLbl = _possessedIdx >= 0 ? Loc.T("Вийти (G)", "Exit Body (G)") : Loc.T("Вселитися (G)", "Possess (G)");
                if (GUI.Button(new Rect(_moonHudRect.xMax - 310f, _moonHudRect.y + 12f, 134f, 32f), posLbl, _possessedIdx >= 0 ? UiStyles.ButtonActive : UiStyles.Button))
                {
                    _possessedIdx = _possessedIdx >= 0 ? -1 : 0;
                    if (_possessedIdx >= 0 && _colonists[_possessedIdx].Go != null)
                        _possessYaw = _colonists[_possessedIdx].Go.transform.localEulerAngles.y;
                }
            }
            if (GUI.Button(new Rect(_moonHudRect.xMax - 168f, _moonHudRect.y + 12f, 154f, 32f),
                Loc.T("← На планету", "← Back to Planet"), UiStyles.ButtonActive))
                ExitMoonView();

            if (ColonizedMoons > 1)
            {
                for (int mi = 0; mi < ColonizedMoons; mi++)
                {
                    string lbl = Loc.IsEn ? MoonNamesEn[mi] : MoonNamesUk[mi];
                    if (GUI.Button(new Rect(_moonHudRect.x + 16f + mi * 158f, _moonHudRect.y + 98f, 150f, 24f), lbl, ActiveMoonIndex == mi ? UiStyles.ButtonActive : UiStyles.Button))
                    {
                        ActiveMoonIndex = mi;
                        if (lp != null) lp.RefreshMoonVisuals82();
                        else if (_lunarGroundMr != null)
                            _lunarGroundMr.sharedMaterial = MaterialFactory.GetLit(MoonGroundColors[mi], 0.06f, 0f);
                    }
                }
            }
        }
    }
}
