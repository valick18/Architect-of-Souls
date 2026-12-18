using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using VillageLife.Buildings;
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
    /// Stage 82: Lunar Program 2.0 & Moon Terraforming!
    /// - Astronaut Training Center (AstronautTrainer82.fbx + spinning centrifuge) near Spaceports.
    /// - Crew Shift Rotation (72h shifts) mining Helium-3 & Lunar Titanium via LunarDrill82.fbx.
    /// - Animated 3D Return Rocket Landing onto home Spaceport + Hero Return Parade (fireworks, +20 morale, +Faith, Space Hero Monument).
    /// - Soft buffs: Helium-3 boosts PowerGrid78, Science, Faith & Flying Cars; Lunar Titanium accelerates Lv 21 Skyscrapers & Atmosphere Generators.
    /// - Moon Terraforming (0% -> 100% per moon): passive + Faith button in Moon HUD; turns LunarSphere green, adds crater lakes, exterior trees,
    ///   sky-blue atmosphere, and greens the orbital moon in MoonBodies30!
    /// - Exposes clean public hooks for Stage 84 First-Person Moon Expeditions.
    /// </summary>
    public sealed class LunarProgram82 : MonoBehaviour
    {
        public static LunarProgram82 Instance { get; private set; }

        public const float ShiftDurationHours = 72f;
        public const float GodTerraformFaithCost = 25f;

        // Public events & hooks for Stage 84
        public event Action<int> OnReturnRocketLanded;
        public event Action<int, float> OnMoonTerraformingChanged;

        public float TotalHelium3 { get; private set; }
        public float TotalTitanium { get; private set; }
        public float PendingHelium3 { get; private set; }
        public float PendingTitanium { get; private set; }
        public float ShiftHours { get; private set; }
        public float TrainingProgress01 { get; private set; }
        public int CompletedRotations { get; private set; }
        public int SpaceHeroesCount { get; private set; }
        public int HomeSettlementId { get; private set; } = -1;

        readonly float[] _terraforming01 = new float[3];
        readonly int[] _atmoGeneratorsBuilt = new int[3];
        readonly Dictionary<int, float> _cityHelium3 = new Dictionary<int, float>();
        readonly Dictionary<int, float> _cityTitanium = new Dictionary<int, float>();
        readonly List<string> _nextCrewNames = new List<string>();
        readonly List<string> _spaceHeroNames = new List<string>();

        // Earth-side props per Spaceport settlement
        sealed class EarthSpaceSite82
        {
            public int SettlementId;
            public GameObject TrainerGo;
            public Transform CentrifugeArm;
            public GameObject MonumentGo;
        }
        readonly Dictionary<int, EarthSpaceSite82> _earthSites = new Dictionary<int, EarthSpaceSite82>();

        // Return Rocket Landing animation
        GameObject _returnRocket;
        Vector3 _returnTargetPos, _returnTargetUp;
        float _returnT = -1f;
        int _returnSettlementId = -1;
        int _returnCrewSize = 4;
        float _returnHe3Payload, _returnTiPayload;

        // Moon-side 3D props (attached under SpaceProgram74's _moonRoot)
        Transform _moonRoot;
        MeshRenderer _lunarGroundMr;
        GameObject _drillGo;
        Transform _drillBeacon;
        readonly GameObject[] _atmoTowerGos = new GameObject[3];
        readonly List<GameObject> _craterLakes = new List<GameObject>();
        readonly List<GameObject> _exteriorTrees = new List<GameObject>();
        int _lastAppliedMoonIdx = -1;
        float _lastAppliedTerra = -1f;

        float _hourlyAccum;
        float _scanAccum;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("LunarProgram82");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<LunarProgram82>();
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

        // ------------------------------------------------------------------ Public API (for PowerGrid78, MoonBodies30, SpaceProgram74, Stage 84)

        public float GetTerraforming01(int moonIndex)
        {
            if (moonIndex < 0 || moonIndex >= _terraforming01.Length) return 0f;
            return Mathf.Clamp01(_terraforming01[moonIndex]);
        }

        public bool IsMoonBreathable(int moonIndex) => GetTerraforming01(moonIndex) >= 0.65f;

        public float GetCityHelium3(int settlementId) => _cityHelium3.TryGetValue(settlementId, out float v) ? v : 0f;
        public float GetCityTitanium(int settlementId) => _cityTitanium.TryGetValue(settlementId, out float v) ? v : 0f;
        public bool HasHelium3Boost(int settlementId) => GetCityHelium3(settlementId) >= 0.5f;
        public float GetAirSpeedFactor82() => TotalHelium3 >= 1f ? 1.45f : 1.0f;

        public Color GetMoonSkyColor(int moonIndex)
        {
            float t = GetTerraforming01(moonIndex);
            Color spaceBlack = new Color(0.015f, 0.022f, 0.048f, 1f);
            Color paleAtmo = new Color(0.10f, 0.24f, 0.44f, 1f);
            Color lushSky = new Color(0.28f, 0.58f, 0.88f, 1f);
            return t < 0.5f ? Color.Lerp(spaceBlack, paleAtmo, t * 2f) : Color.Lerp(paleAtmo, lushSky, (t - 0.5f) * 2f);
        }

        public Color GetMoonGroundColor(int moonIndex, Color baseColor)
        {
            float t = GetTerraforming01(moonIndex);
            Color moss = new Color(0.38f, 0.54f, 0.34f);
            Color lush = new Color(0.24f, 0.58f, 0.25f);
            if (t <= 0.01f) return baseColor;
            return t < 0.5f ? Color.Lerp(baseColor, moss, t * 2f) : Color.Lerp(moss, lush, (t - 0.5f) * 2f);
        }

        /// <summary>Called by SpaceProgram74 when building the Lunar Colony scene.</summary>
        public void AttachToMoonScene(Transform moonRoot, MeshRenderer lunarGroundMr)
        {
            _moonRoot = moonRoot;
            _lunarGroundMr = lunarGroundMr;
            if (_moonRoot == null) return;
            EnsureMoonProps82();
            _lastAppliedMoonIdx = -1;
            _lastAppliedTerra = -1f;
            RefreshMoonVisuals82();
        }

        /// <summary>Called by SpaceProgram74 right before launching a rocket so we supply trained real villager names.</summary>
        public List<string> ConsumeTrainedCrewNames(SettlementData s, int count)
        {
            if (s != null) HomeSettlementId = s.Id;
            var result = new List<string>(count);
            for (int i = 0; i < count && i < _nextCrewNames.Count; i++)
                result.Add(_nextCrewNames[i]);
            _nextCrewNames.Clear();
            TrainingProgress01 = 0f;

            // Fill remaining slots from real settlement residents if needed
            var root = GameRoot.Instance;
            if (result.Count < count && s != null && root != null && root.SettlementSystem != null)
            {
                var rt = root.SettlementSystem.GetRuntime(s.Id);
                if (rt != null)
                {
                    for (int i = 0; i < rt.Residents.Count && result.Count < count; i++)
                    {
                        var v = rt.Residents[i];
                        if (v != null && v.Alive && v.AgeYears >= 18f && v.AgeYears <= 50f && !result.Contains(v.FirstName))
                            result.Add(v.FirstName);
                    }
                }
            }
            return result;
        }

        /// <summary>Called by SpaceProgram74 when a rocket arrives at the Moon.</summary>
        public void NotifyRocketArrived(int moonIndex)
        {
            int mi = Mathf.Clamp(moonIndex, 0, 2);
            // Each supply rocket brings water & seeds -> +6% terraforming!
            AddTerraforming(mi, 0.06f);
            RefreshMoonVisuals82();
        }

        /// <summary>Moon HUD button: spend Faith to boost Terraforming by +15% on the active moon.</summary>
        public bool TryGodTerraformActiveMoon()
        {
            var sp = SpaceProgram74.Instance;
            var root = GameRoot.Instance;
            if (sp == null || root == null || root.Powers == null || !sp.ColonyFounded) return false;
            int mi = Mathf.Clamp(sp.ActiveMoonIndex, 0, 2);
            if (_terraforming01[mi] >= 0.999f)
            {
                Notifications.Post(Loc.T("Цей супутник уже на 100% тераформований!", "This moon is already 100% terraformed!"));
                return false;
            }
            if (!root.Powers.TrySpend(GodTerraformFaithCost))
            {
                Notifications.Post(Loc.T("Недостатньо Віри для тераформування (потрібно 25).", "Not enough Faith to terraform (requires 25)."));
                return false;
            }
            AddTerraforming(mi, 0.15f);
            if (_atmoGeneratorsBuilt[mi] < 3) _atmoGeneratorsBuilt[mi]++;
            RefreshMoonVisuals82();

            int pct = Mathf.RoundToInt(_terraforming01[mi] * 100f);
            Notifications.Post(Loc.T(
                "ТЕРАФОРМУВАННЯ МІСЯЦЯ! Атмосфера «" + sp.ColonyName + "» досягла " + pct + "%!",
                "MOON TERRAFORMING! Atmosphere on «" + sp.ColonyName + "» reached " + pct + "%!"));
            return true;
        }

        /// <summary>Moon HUD button or automatic shift completion: launch the Return Rocket back to Earth with mined He-3 & Titanium!</summary>
        public bool TriggerCrewReturnNow()
        {
            var sp = SpaceProgram74.Instance;
            if (sp == null || !sp.ColonyFounded || sp.ColonistCount < 2 || _returnRocket != null) return false;
            LaunchReturnRocketToEarth(sp);
            return true;
        }

        void AddTerraforming(int moonIndex, float delta)
        {
            int mi = Mathf.Clamp(moonIndex, 0, 2);
            float prev = _terraforming01[mi];
            float next = Mathf.Clamp01(prev + delta);
            _terraforming01[mi] = next;
            if (Mathf.Abs(next - prev) > 0.0001f)
            {
                OnMoonTerraformingChanged?.Invoke(mi, next);
                if (prev < 0.25f && next >= 0.25f)
                    Notifications.Post(Loc.T("ТЕРАФОРМУВАННЯ (25%): на поверхні Місяця з'явилися перші кратерні озера та мох!", "TERRAFORMING (25%): first crater lakes and moss appeared on the Moon!"));
                else if (prev < 0.65f && next >= 0.65f)
                    Notifications.Post(Loc.T("ТЕРАФОРМУВАННЯ (65%): небо Місяця стало блакитним — атмосфера придатна для дихання!", "TERRAFORMING (65%): lunar sky turned blue — the atmosphere is now breathable!"));
                else if (prev < 0.999f && next >= 0.999f)
                    Notifications.Post(Loc.T("МІСЯЦЬ ТЕРАФОРМОВАНО (100%)! Зелений рай із лісами й озерами просто на орбіті!", "MOON TERRAFORMED (100%)! A green paradise with forests and lakes in orbit!"));
            }
        }

        // ------------------------------------------------------------------ Update Loop

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.World == null || root.SettlementSystem == null) return;

            bool simPaused = root.Clock.State.IsPaused || root.Clock.EffectiveSpeed <= 0.001f || Time.timeScale <= 0.001f;
            float dt = Time.deltaTime;
            float simDt = simPaused ? 0f : dt * Mathf.Clamp(root.Clock.EffectiveSpeed, 0.5f, 4f);

            // 1. Animate Earth Centrifuge Arms & Moon Drill Beacon (frozen on Pause)
            if (!simPaused)
            {
                float spinRate = TrainingProgress01 > 0.05f ? 220f : 65f;
                foreach (var kv in _earthSites)
                {
                    if (kv.Value.CentrifugeArm != null)
                        kv.Value.CentrifugeArm.Rotate(0f, spinRate * simDt, 0f, Space.Self);
                }
                if (_drillBeacon != null && SpaceProgram74.IsViewingMoon)
                    _drillBeacon.Rotate(0f, 180f * simDt, 0f, Space.Self);

                // Animate Return Rocket descending onto Earth Spaceport
                UpdateReturnRocket(simDt);

                // Hourly simulation tick
                _hourlyAccum += simDt * 18f; // ~1 sim hour every ~3.3s at 1x
                if (_hourlyAccum >= 60f)
                {
                    _hourlyAccum -= 60f;
                    TickHourly82(root);
                }
            }

            // 2. Periodic scan for Spaceports (spawn Astronaut Training Centers)
            _scanAccum -= dt;
            if (_scanAccum <= 0f)
            {
                _scanAccum = 2.5f;
                SyncEarthSpaceSites(root);
                if (SpaceProgram74.IsViewingMoon) RefreshMoonVisuals82();
            }
        }

        void TickHourly82(GameRoot root)
        {
            var sp = SpaceProgram74.Instance;
            if (sp == null) return;

            // A. Astronaut Training Center progression on Earth
            var list = root.SettlementSystem.Settlements;
            SettlementData spaceCity = null;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased) continue;
                if (HasUsableSpaceport(s))
                {
                    if (spaceCity == null || s.Id == HomeSettlementId) spaceCity = s;
                }
            }
            if (spaceCity != null)
            {
                if (HomeSettlementId < 0) HomeSettlementId = spaceCity.Id;
                if (TrainingProgress01 < 1f)
                {
                    TrainingProgress01 = Mathf.Clamp01(TrainingProgress01 + 0.08f);
                    if (_nextCrewNames.Count < 4)
                    {
                        var rt = root.SettlementSystem.GetRuntime(spaceCity.Id);
                        if (rt != null)
                        {
                            for (int i = 0; i < rt.Residents.Count && _nextCrewNames.Count < 4; i++)
                            {
                                var v = rt.Residents[i];
                                if (v != null && v.Alive && v.AgeYears >= 18f && v.AgeYears <= 48f && !_nextCrewNames.Contains(v.FirstName))
                                    _nextCrewNames.Add(v.FirstName);
                            }
                        }
                    }
                }
            }

            // B. Lunar Shift Mining (Helium-3 + Lunar Titanium) & Passive Terraforming
            if (sp.ColonyFounded && sp.ColonistCount > 0)
            {
                int mi = Mathf.Clamp(sp.ActiveMoonIndex, 0, 2);
                float workers = Mathf.Clamp(sp.ColonistCount, 1, 12);
                PendingHelium3 = Mathf.Min(120f, PendingHelium3 + 0.45f * workers);
                PendingTitanium = Mathf.Min(120f, PendingTitanium + 0.35f * workers);

                // Passive Terraforming from crew + atmospheric generators
                if (_atmoGeneratorsBuilt[mi] == 0 && TotalTitanium >= 12f)
                {
                    TotalTitanium -= 12f;
                    _atmoGeneratorsBuilt[mi] = 1;
                    Notifications.Post(Loc.T(
                        "МІСЯЦЬ: збудовано перший Генератор Атмосфери з Місячного титану!",
                        "MOON: built the first Atmosphere Generator using Lunar Titanium!"));
                    RefreshMoonVisuals82();
                }
                else if (_atmoGeneratorsBuilt[mi] < 3 && TotalTitanium >= 22f)
                {
                    TotalTitanium -= 22f;
                    _atmoGeneratorsBuilt[mi]++;
                    RefreshMoonVisuals82();
                }

                float terraRate = 0.0012f + _atmoGeneratorsBuilt[mi] * 0.0028f;
                if (_terraforming01[mi] < 1f) AddTerraforming(mi, terraRate);

                // Shift timer -> Return Rocket Launch!
                ShiftHours += 1f;
                if (ShiftHours >= ShiftDurationHours && sp.ColonistCount >= 2 && _returnRocket == null)
                {
                    ShiftHours = 0f;
                    LaunchReturnRocketToEarth(sp);
                }
            }

            // C. Apply Soft Earth Buffs (Helium-3 -> Power/Science/Faith; Titanium -> Lv 21 Skyscrapers)
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased || s.Population < 4) continue;

                if (_cityHelium3.TryGetValue(s.Id, out float he3) && he3 >= 0.5f)
                {
                    _cityHelium3[s.Id] = Mathf.Max(0f, he3 - 0.18f);
                    TotalHelium3 = Mathf.Max(0f, TotalHelium3 - 0.18f);
                    s.ResearchPoints += 3.5f;
                    if (root.Powers != null) root.Powers.AddFaith(0.45f);
                }

                if (_cityTitanium.TryGetValue(s.Id, out float ti) && ti >= 8f && s.Buildings != null)
                {
                    // Soft boost: accelerate one high-tier house (Lv 17..20) toward Lv 21 Glass Skyscraper
                    for (int bi = 0; bi < s.Buildings.Count; bi++)
                    {
                        var b = s.Buildings[bi];
                        if (b != null && b.Type == BuildingType.Hut && b.Usable && !b.Burned && b.Level >= 17 && b.Level < 21)
                        {
                            b.Level = Mathf.Min(21, b.Level + 1);
                            _cityTitanium[s.Id] = Mathf.Max(0f, ti - 8f);
                            TotalTitanium = Mathf.Max(0f, TotalTitanium - 8f);
                            break;
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Return Rocket Landing & Hero Parade

        void LaunchReturnRocketToEarth(SpaceProgram74 sp)
        {
            var root = GameRoot.Instance;
            if (root == null || root.World == null || root.SettlementSystem == null) return;

            SettlementData targetCity = null;
            BuildingData targetPad = null;
            var list = root.SettlementSystem.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased) continue;
                var pad = FindSpaceport(s);
                if (pad != null && (targetCity == null || s.Id == HomeSettlementId))
                {
                    targetCity = s;
                    targetPad = pad;
                }
            }
            if (targetCity == null || targetPad == null) return;

            _returnSettlementId = targetCity.Id;
            _returnCrewSize = Mathf.Clamp(sp.ColonistCount > 4 ? 4 : sp.ColonistCount - 1, 1, 4);
            _returnHe3Payload = Mathf.Max(12f, PendingHelium3);
            _returnTiPayload = Mathf.Max(10f, PendingTitanium);
            PendingHelium3 = 0f;
            PendingTitanium = 0f;

            _returnTargetUp = targetPad.Position.normalized;
            _returnTargetPos = root.World.ApproxSurfacePoint(targetPad.Position);
            if (root.World.TryGetGround(targetPad.Position, out var gp, out _)) _returnTargetPos = gp;

            _returnRocket = BlenderModelLoader72.TrySpawn("Models/RocketOnly74", "ReturnRocket82", null, 0.92f)
                            ?? PrimitiveFactory.Create("ReturnRocket82", PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(1.1f, 3.8f, 1.1f), MaterialFactory.GetLit(Color.white, 0.4f, 0.2f));
            _returnRocket.transform.SetPositionAndRotation(_returnTargetPos + _returnTargetUp * 260f, Quaternion.FromToRotation(Vector3.up, _returnTargetUp));

            // Retro-braking thruster exhaust (ParticleSystem + MaterialFactory.NewGlow)
            var fxGo = new GameObject("RetroExhaust82");
            fxGo.transform.SetParent(_returnRocket.transform, false);
            fxGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            fxGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var ps = fxGo.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 12f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.6f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.92f, 1f, 0.95f), new Color(1f, 0.58f, 0.15f, 0.88f));
            m.maxParticles = 140;
            var em = ps.emission;
            em.rateOverTime = 110f;
            var pr = fxGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null) pr.sharedMaterial = MaterialFactory.NewGlow(new Color(0.75f, 0.88f, 1f, 0.92f), 2.4f, true, true, 1);

            _returnT = 0f;
            sp.RotateReturningColonists82(_returnCrewSize);

            Notifications.Post(Loc.T(
                "ПОВЕРНЕННЯ З МІСЯЦЯ! Екіпаж (" + _returnCrewSize + " астронавтів) заходить на посадку в «" + targetCity.Name + "» із вантажем Гелію-3 та Титану!",
                "LUNAR RETURN! Crew (" + _returnCrewSize + " astronauts) descending to «" + targetCity.Name + "» with Helium-3 & Titanium cargo!"),
                targetPad.Position);
        }

        void UpdateReturnRocket(float simDt)
        {
            if (_returnRocket == null || _returnT < 0f) return;
            _returnT += simDt / 8.5f;
            float u = Mathf.Clamp01(_returnT);
            // Smooth retro-braking curve (fast from orbit, gentle touchdown)
            float alt = Mathf.Pow(1f - u, 2.2f) * 260f;
            _returnRocket.transform.position = _returnTargetPos + _returnTargetUp * (0.5f + alt);
            if (_returnT >= 1f) CompleteReturnLanding();
        }

        void CompleteReturnLanding()
        {
            if (_returnRocket != null) { Destroy(_returnRocket); _returnRocket = null; }
            _returnT = -1f;
            CompletedRotations++;
            SpaceHeroesCount += _returnCrewSize;

            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return;

            // Credit Helium-3 & Lunar Titanium to home settlement + global totals
            if (!_cityHelium3.ContainsKey(_returnSettlementId)) _cityHelium3[_returnSettlementId] = 0f;
            if (!_cityTitanium.ContainsKey(_returnSettlementId)) _cityTitanium[_returnSettlementId] = 0f;
            _cityHelium3[_returnSettlementId] += _returnHe3Payload;
            _cityTitanium[_returnSettlementId] += _returnTiPayload;
            TotalHelium3 += _returnHe3Payload;
            TotalTitanium += _returnTiPayload;

            var rt = root.SettlementSystem.GetRuntime(_returnSettlementId);
            if (rt != null)
            {
                // Stage 90: unify Lunar Helium-3 & Titanium directly into home settlement Stockpile for Cosmic Upgrades!
                if (rt.Data != null && rt.Data.Stock != null)
                {
                    rt.Data.Stock.Helium3 += _returnHe3Payload;
                    rt.Data.Stock.Titanium += _returnTiPayload;
                }
                // Hero Return Parade: fireworks, +20 morale/happiness, +18 Faith, Hero Monument!
                root.SettlementSystem.LaunchFestivalFireworks74(rt, false);
                int boosted = 0;
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v == null || !v.Alive) continue;
                    v.Mood = Mathf.Min(100f, v.Mood + 20f);
                    v.Happiness = Mathf.Min(100f, v.Happiness + 20f);
                    if (boosted < _returnCrewSize && v.AgeYears >= 18f)
                    {
                        v.GoodDeeds += 3;
                        v.LastGoodDeed = Loc.T("Герой космосу (Місячна експедиція)", "Space Hero (Lunar Expedition)");
                        if (_spaceHeroNames.Count < 16 && !_spaceHeroNames.Contains(v.FirstName))
                            _spaceHeroNames.Add(v.FirstName);
                        boosted++;
                    }
                }
                if (root.Powers != null) root.Powers.AddFaith(18f);

                // Ensure Space Heroes Monument exists near the Spaceport!
                if (_earthSites.TryGetValue(_returnSettlementId, out var site) && site.MonumentGo == null)
                    SpawnHeroMonument(root.World, rt.Data, site);

                Notifications.Post(Loc.T(
                    "ПАРАД ГЕРОЇВ КОСМОСУ в «" + rt.Data.Name + "»! Доставлено +" + Mathf.RoundToInt(_returnHe3Payload) + " Гелію-3 та +" + Mathf.RoundToInt(_returnTiPayload) + " Місячного титану (+20 моралі, +18 Віри)!",
                    "SPACE HEROES PARADE in «" + rt.Data.Name + "»! Delivered +" + Mathf.RoundToInt(_returnHe3Payload) + " Helium-3 & +" + Mathf.RoundToInt(_returnTiPayload) + " Lunar Titanium (+20 Morale, +18 Faith)!"),
                    rt.Data.Center);
            }

            OnReturnRocketLanded?.Invoke(_returnSettlementId);
        }

        // ------------------------------------------------------------------ Earth Props (Training Center + Centrifuge + Hero Monument)

        void SyncEarthSpaceSites(GameRoot root)
        {
            var list = root.SettlementSystem.Settlements;
            var activeIds = new HashSet<int>();
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Erased) continue;
                var pad = FindSpaceport(s);
                if (pad == null) continue;
                activeIds.Add(s.Id);

                if (!_earthSites.TryGetValue(s.Id, out var site) || site.TrainerGo == null)
                {
                    site = new EarthSpaceSite82 { SettlementId = s.Id };
                    SpawnAstronautTrainer(root.World, s, pad, site);
                    if (CompletedRotations > 0) SpawnHeroMonument(root.World, s, site);
                    _earthSites[s.Id] = site;
                }
            }

            var dead = new List<int>();
            foreach (var kv in _earthSites) if (!activeIds.Contains(kv.Key)) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++)
            {
                var site = _earthSites[dead[i]];
                if (site.TrainerGo != null) Destroy(site.TrainerGo);
                if (site.MonumentGo != null) Destroy(site.MonumentGo);
                _earthSites.Remove(dead[i]);
            }
        }

        void SpawnAstronautTrainer(Planet planet, SettlementData s, BuildingData pad, EarthSpaceSite82 site)
        {
            // Stage 90 (report_20261209_203912): disabled auto-spawned spinning centrifuge prop next to Spaceport.
            return;
        }

        void UnusedOldSpawnAstronautTrainer82(Planet planet, SettlementData s, BuildingData pad, EarthSpaceSite82 site)
        {
            Vector3 dir = FindDryOffsetNear(planet, pad.Position, 7.2f, s.Id * 37);
            Vector3 up = dir.normalized;
            Vector3 pos = planet.ApproxSurfacePoint(dir);
            if (planet.TryGetGround(dir, out var gp, out _)) pos = gp;

            var holder = new GameObject("AstronautTrainerSite_" + s.Id);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.FromToRotation(Vector3.up, up);

            var model = BlenderModelLoader72.TrySpawn("Models/AstronautTrainer82", "AstronautTrainer82", holder.transform, 0.85f);
            if (model == null)
                PrimitiveFactory.Create("TrainerFallback", PrimitiveType.Cylinder, holder.transform, new Vector3(0f, 0.25f, 0f), new Vector3(3.6f, 0.5f, 3.6f), MaterialFactory.GetLit(Color.gray, 0.3f, 0.4f));

            // Spinning Centrifuge Arm + twin Astronaut Training Capsules at pedestal top (y = 0.96)
            var arm = new GameObject("CentrifugeArm82").transform;
            arm.SetParent(holder.transform, false);
            arm.localPosition = new Vector3(0f, 0.96f, 0f);
            var steel = MaterialFactory.GetLit(new Color(0.28f, 0.32f, 0.38f), 0.55f, 0.7f);
            var white = MaterialFactory.GetLit(new Color(0.95f, 0.97f, 0.99f), 0.35f, 0.2f);
            var cyan = MaterialFactory.NewGlow(new Color(0.20f, 0.88f, 1.0f), 2.2f, false);
            PrimitiveFactory.Create("ArmBar", PrimitiveType.Cube, arm, Vector3.zero, new Vector3(3.1f, 0.14f, 0.18f), steel);
            for (int side = -1; side <= 1; side += 2)
            {
                PrimitiveFactory.Create("Pod" + side, PrimitiveType.Capsule, arm, new Vector3(side * 1.55f, 0.02f, 0f), new Vector3(0.46f, 0.38f, 0.46f), white);
                PrimitiveFactory.Create("PodVisor" + side, PrimitiveType.Sphere, arm, new Vector3(side * 1.55f, 0.08f, 0.18f), Vector3.one * 0.24f, cyan);
            }

            site.TrainerGo = holder;
            site.CentrifugeArm = arm;
        }

        void SpawnHeroMonument(Planet planet, SettlementData s, EarthSpaceSite82 site)
        {
            // Stage 90 (report_20261210_105954): removed ugly auto-spawned floating rocket statue on a pedestal!
            return;
        }

        void UnusedOldSpawnHeroMonument82(Planet planet, SettlementData s, EarthSpaceSite82 site)
        {
            var pad = FindSpaceport(s);
            Vector3 anchor = pad != null ? pad.Position : s.Center;
            Vector3 dir = FindDryOffsetNear(planet, anchor, 5.4f, s.Id * 71 + 19);
            Vector3 up = dir.normalized;
            Vector3 pos = planet.ApproxSurfacePoint(dir);
            if (planet.TryGetGround(dir, out var gp, out _)) pos = gp;

            var holder = new GameObject("SpaceHeroMonument_" + s.Id);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.FromToRotation(Vector3.up, up);

            var pedestal = BlenderModelLoader72.TrySpawn("Models/StatuePedestal", "MonumentBase", holder.transform, 0.85f);
            if (pedestal == null)
                PrimitiveFactory.Create("MonumentBase", PrimitiveType.Cylinder, holder.transform, new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 1.0f, 1.4f), MaterialFactory.GetLit(new Color(0.80f, 0.82f, 0.86f), 0.3f, 0.2f));

            // Golden miniature rocket sculpture atop pedestal
            var gold = MaterialFactory.GetLit(new Color(0.95f, 0.78f, 0.24f), 0.22f, 0.85f);
            var statue = BlenderModelLoader72.TrySpawn("Models/RocketOnly74", "GoldRocketStatue", holder.transform, 0.26f);
            if (statue != null)
            {
                statue.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                foreach (var r in statue.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = gold;
            }
            site.MonumentGo = holder;
        }

        // ------------------------------------------------------------------ Moon Scene Props (Drill, Atmo Generators, Crater Lakes, Exterior Trees)

        void EnsureMoonProps82()
        {
            if (_moonRoot == null || _drillGo != null) return;
            Vector3 sphereC = new Vector3(0f, -48.0f, 0f);
            var steel = MaterialFactory.GetLit(new Color(0.30f, 0.34f, 0.40f), 0.5f, 0.65f);

            // 1. Lunar Helium-3 & Titanium Drill Rig
            Vector3 drillDir = new Vector3(0f, 48.0f, 16.5f).normalized;
            var drillRoot = new GameObject("LunarDrillRoot82");
            drillRoot.transform.SetParent(_moonRoot, false);
            drillRoot.transform.localPosition = sphereC + drillDir * 48.0f;
            drillRoot.transform.localRotation = Quaternion.FromToRotation(Vector3.up, drillDir);
            PrimitiveFactory.Create("DrillFoundation", PrimitiveType.Cylinder, drillRoot.transform, new Vector3(0f, -0.85f, 0f), new Vector3(3.6f, 1.8f, 3.6f), steel);
            var drillModel = BlenderModelLoader72.TrySpawn("Models/LunarDrill82", "LunarDrill82", drillRoot.transform, 1.05f);
            if (drillModel != null) drillModel.transform.localPosition = new Vector3(0f, 0.02f, 0f);

            // Rotating beacon & cyan Helium-3 extraction glow particles
            var beaconGo = new GameObject("DrillBeacon82");
            beaconGo.transform.SetParent(drillRoot.transform, false);
            beaconGo.transform.localPosition = new Vector3(0f, 4.35f, 0f);
            _drillBeacon = beaconGo.transform;
            AttachMistParticles(drillRoot.transform, new Vector3(0f, 1.2f, 0f), new Color(0.25f, 0.90f, 1.0f, 0.75f), 14f, 0.55f);
            _drillGo = drillRoot;

            // 2. Three Atmosphere Terraforming Generators around the perimeter (revealed as built)
            Vector3[] atmoOffsets =
            {
                new Vector3(-13.5f, 48.0f, -11.5f),
                new Vector3(13.5f, 48.0f, -11.5f),
                new Vector3(-11.0f, 48.0f, 14.0f)
            };
            for (int i = 0; i < 3; i++)
            {
                Vector3 aDir = atmoOffsets[i].normalized;
                var aRoot = new GameObject("AtmoGenRoot82_" + i);
                aRoot.transform.SetParent(_moonRoot, false);
                aRoot.transform.localPosition = sphereC + aDir * 48.0f;
                aRoot.transform.localRotation = Quaternion.FromToRotation(Vector3.up, aDir);
                PrimitiveFactory.Create("AtmoFoundation", PrimitiveType.Cylinder, aRoot.transform, new Vector3(0f, -0.9f, 0f), new Vector3(4.0f, 1.9f, 4.0f), steel);
                var aModel = BlenderModelLoader72.TrySpawn("Models/AtmoGenerator82", "AtmoGenerator82", aRoot.transform, 0.95f);
                if (aModel != null) aModel.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                AttachMistParticles(aRoot.transform, new Vector3(0f, 4.9f, 0f), new Color(0.45f, 0.85f, 1.0f, 0.65f), 20f, 1.15f);
                aRoot.SetActive(false);
                _atmoTowerGos[i] = aRoot;
            }

            // 3. Terraformed Crater Lakes (revealed at >= 25% Terraforming)
            var lakeMat = MaterialFactory.NewGlow(new Color(0.16f, 0.68f, 0.92f, 0.88f), 0.65f, false, false, 0)
                          ?? MaterialFactory.GetLit(new Color(0.16f, 0.68f, 0.92f), 0.92f, 0.1f);
            Vector3[] lakeSpots =
            {
                new Vector3(11.5f, 48.0f, 13.5f),
                new Vector3(-15.5f, 48.0f, 7.5f),
                new Vector3(5.5f, 48.0f, -16.5f),
                new Vector3(-6.5f, 48.0f, -15.0f)
            };
            for (int i = 0; i < lakeSpots.Length; i++)
            {
                Vector3 lDir = lakeSpots[i].normalized;
                var lk = PrimitiveFactory.Create("MoonLake82_" + i, PrimitiveType.Cylinder, _moonRoot,
                    sphereC + lDir * 47.95f, new Vector3(6.4f + (i % 2) * 2.2f, 0.22f, 5.2f + (i % 2) * 1.8f), lakeMat);
                lk.transform.localRotation = Quaternion.FromToRotation(Vector3.up, lDir);
                lk.SetActive(false);
                _craterLakes.Add(lk);
            }

            // 4. Exterior Terraformed Trees & Meadows (revealed at >= 50% Terraforming)
            var rng = new System.Random(8282);
            for (int i = 0; i < 18; i++)
            {
                float ang = (i / 18f) * Mathf.PI * 2f + 0.15f;
                float dist = 14.5f + (float)rng.NextDouble() * 9.0f;
                Vector3 tDir = new Vector3(Mathf.Cos(ang) * dist, 48.0f, Mathf.Sin(ang) * dist).normalized;
                int fk = (i % 3 == 0) ? (int)FloraKind.WildApple : (i % 3 == 1) ? (int)FloraKind.WildPear : (int)FloraKind.WildCherry;
                var tr = AssetLibrary.FloraPlantBase(fk, i % 3).Spawn(
                    "TerraTree82_" + i, _moonRoot,
                    sphereC + tDir * 47.90f,
                    Quaternion.FromToRotation(Vector3.up, tDir) * Quaternion.Euler(0f, i * 47f, 0f),
                    Vector3.one * (0.95f + (float)rng.NextDouble() * 0.45f), false);
                if (tr != null)
                {
                    tr.SetActive(false);
                    _exteriorTrees.Add(tr);
                }
            }
        }

        static void AttachMistParticles(Transform parent, Vector3 localPos, Color col, float rate, float size)
        {
            var go = new GameObject("Fx82");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            m.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            m.startColor = col;
            m.maxParticles = 60;
            var em = ps.emission;
            em.rateOverTime = rate;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (pr != null) pr.sharedMaterial = MaterialFactory.NewGlow(col, 1.5f, true, true, 1);
        }

        public void RefreshMoonVisuals82()
        {
            var sp = SpaceProgram74.Instance;
            if (sp == null || _moonRoot == null) return;
            int mi = Mathf.Clamp(sp.ActiveMoonIndex, 0, 2);
            float t = GetTerraforming01(mi);

            // Show Atmosphere Generators
            int towers = Mathf.Max(_atmoGeneratorsBuilt[mi], t >= 0.65f ? 3 : t >= 0.30f ? 2 : t >= 0.10f ? 1 : 0);
            for (int i = 0; i < 3; i++)
                if (_atmoTowerGos[i] != null && _atmoTowerGos[i].activeSelf != (i < towers))
                    _atmoTowerGos[i].SetActive(i < towers);

            // Show Crater Lakes progressively from 25% -> 80%
            int showLakes = t < 0.25f ? 0 : Mathf.Clamp(Mathf.CeilToInt(Mathf.InverseLerp(0.25f, 0.80f, t) * _craterLakes.Count), 1, _craterLakes.Count);
            for (int i = 0; i < _craterLakes.Count; i++)
                if (_craterLakes[i] != null && _craterLakes[i].activeSelf != (i < showLakes))
                    _craterLakes[i].SetActive(i < showLakes);

            // Show Exterior Trees progressively from 50% -> 100%
            int showTrees = t < 0.50f ? 0 : Mathf.Clamp(Mathf.CeilToInt(Mathf.InverseLerp(0.50f, 1.0f, t) * _exteriorTrees.Count), 1, _exteriorTrees.Count);
            for (int i = 0; i < _exteriorTrees.Count; i++)
                if (_exteriorTrees[i] != null && _exteriorTrees[i].activeSelf != (i < showTrees))
                    _exteriorTrees[i].SetActive(i < showTrees);

            // Blend LunarSphere ground color & camera sky color
            if (_lastAppliedMoonIdx != mi || Mathf.Abs(_lastAppliedTerra - t) > 0.005f)
            {
                _lastAppliedMoonIdx = mi;
                _lastAppliedTerra = t;
                if (_lunarGroundMr != null)
                {
                    Color col = GetMoonGroundColor(mi, sp.GetBaseMoonGroundColor82(mi));
                    _lunarGroundMr.sharedMaterial = MaterialFactory.GetLit(col, 0.08f, 0f);
                }
            }
            if (SpaceProgram74.IsViewingMoon && GameRoot.Instance?.CameraRig != null && GameRoot.Instance.CameraRig.Cam != null)
                GameRoot.Instance.CameraRig.Cam.backgroundColor = GetMoonSkyColor(mi);
        }

        // ------------------------------------------------------------------ Helpers

        static bool HasUsableSpaceport(SettlementData s) => FindSpaceport(s) != null;

        static BuildingData FindSpaceport(SettlementData s)
        {
            if (s == null || s.Buildings == null) return null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b != null && b.Type == BuildingType.Spaceport && b.Usable && !b.Burned) return b;
            }
            return null;
        }

        static Vector3 FindDryOffsetNear(Planet planet, Vector3 centerDir, float arcDist, int seed)
        {
            if (planet == null || planet.Data == null) return centerDir;
            float R = planet.Data.Radius;
            SphericalMath.TangentBasis(centerDir.normalized, out var t1, out var t2);
            for (int k = 0; k < 12; k++)
            {
                float ang = (seed * 0.7f) + k * (Mathf.PI * 2f / 12f);
                Vector3 cand = SphericalMath.Rotate(centerDir.normalized, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), arcDist / R);
                if (!planet.Data.IsWater(cand)) return cand;
            }
            return centerDir;
        }

        // ------------------------------------------------------------------ Save / Load Persistence (WebGL-safe)

        [Serializable]
        sealed class CityStockEntry82
        {
            public int Id;
            public float He3;
            public float Ti;
        }

        [Serializable]
        sealed class LunarSave82
        {
            public float TotalHelium3, TotalTitanium, PendingHelium3, PendingTitanium;
            public float ShiftHours, TrainingProgress01;
            public int CompletedRotations, SpaceHeroesCount, HomeSettlementId = -1;
            public float[] Terraforming = new float[3];
            public int[] AtmoGenerators = new int[3];
            public List<CityStockEntry82> CityStocks = new List<CityStockEntry82>();
            public List<string> SpaceHeroNames = new List<string>();
        }

        static string SlotPath82(int slot) => Path.Combine(Application.persistentDataPath, "lunar82_slot" + slot + ".json");

        public void SaveToSlot82(int slot)
        {
            try
            {
                var data = new LunarSave82
                {
                    TotalHelium3 = TotalHelium3,
                    TotalTitanium = TotalTitanium,
                    PendingHelium3 = PendingHelium3,
                    PendingTitanium = PendingTitanium,
                    ShiftHours = ShiftHours,
                    TrainingProgress01 = TrainingProgress01,
                    CompletedRotations = CompletedRotations,
                    SpaceHeroesCount = SpaceHeroesCount,
                    HomeSettlementId = HomeSettlementId,
                    SpaceHeroNames = new List<string>(_spaceHeroNames)
                };
                for (int i = 0; i < 3; i++)
                {
                    data.Terraforming[i] = _terraforming01[i];
                    data.AtmoGenerators[i] = _atmoGeneratorsBuilt[i];
                }
                var ids = new HashSet<int>(_cityHelium3.Keys);
                foreach (var k in _cityTitanium.Keys) ids.Add(k);
                foreach (var id in ids)
                {
                    data.CityStocks.Add(new CityStockEntry82
                    {
                        Id = id,
                        He3 = GetCityHelium3(id),
                        Ti = GetCityTitanium(id)
                    });
                }
                string json = JsonUtility.ToJson(data, false);
                File.WriteAllText(SlotPath82(slot), json);
                VillageLife.Saving.SaveSystem.FlushWebGLPersistence75("lunar82_slot" + slot, json);
            }
            catch (Exception e) { Debug.LogWarning("[LunarProgram82] Save failed: " + e.Message); }
        }

        public void LoadFromSlot82(int slot)
        {
            ResetForNewWorld82();
            string path = SlotPath82(slot);
            string json = File.Exists(path) ? File.ReadAllText(path) : VillageLife.Saving.SaveSystem.TryReadMirror75("lunar82_slot" + slot);
            if (string.IsNullOrEmpty(json)) return;
            try
            {
                var data = JsonUtility.FromJson<LunarSave82>(json);
                if (data == null) return;
                TotalHelium3 = data.TotalHelium3;
                TotalTitanium = data.TotalTitanium;
                PendingHelium3 = data.PendingHelium3;
                PendingTitanium = data.PendingTitanium;
                ShiftHours = data.ShiftHours;
                TrainingProgress01 = data.TrainingProgress01;
                CompletedRotations = data.CompletedRotations;
                SpaceHeroesCount = data.SpaceHeroesCount;
                HomeSettlementId = data.HomeSettlementId;
                if (data.Terraforming != null)
                    for (int i = 0; i < 3 && i < data.Terraforming.Length; i++)
                        _terraforming01[i] = Mathf.Clamp01(data.Terraforming[i]);
                if (data.AtmoGenerators != null)
                    for (int i = 0; i < 3 && i < data.AtmoGenerators.Length; i++)
                        _atmoGeneratorsBuilt[i] = Mathf.Clamp(data.AtmoGenerators[i], 0, 3);
                if (data.CityStocks != null)
                {
                    for (int i = 0; i < data.CityStocks.Count; i++)
                    {
                        var cs = data.CityStocks[i];
                        _cityHelium3[cs.Id] = cs.He3;
                        _cityTitanium[cs.Id] = cs.Ti;
                    }
                }
                if (data.SpaceHeroNames != null) _spaceHeroNames.AddRange(data.SpaceHeroNames);
                RefreshMoonVisuals82();
            }
            catch (Exception e) { Debug.LogWarning("[LunarProgram82] Load failed: " + e.Message); }
        }

        public void ResetForNewWorld82()
        {
            if (_returnRocket != null) { Destroy(_returnRocket); _returnRocket = null; }
            _returnT = -1f;
            foreach (var kv in _earthSites)
            {
                if (kv.Value.TrainerGo != null) Destroy(kv.Value.TrainerGo);
                if (kv.Value.MonumentGo != null) Destroy(kv.Value.MonumentGo);
            }
            _earthSites.Clear();
            TotalHelium3 = TotalTitanium = PendingHelium3 = PendingTitanium = 0f;
            ShiftHours = 0f;
            TrainingProgress01 = 0f;
            CompletedRotations = 0;
            SpaceHeroesCount = 0;
            HomeSettlementId = -1;
            for (int i = 0; i < 3; i++) { _terraforming01[i] = 0f; _atmoGeneratorsBuilt[i] = 0; }
            _cityHelium3.Clear();
            _cityTitanium.Clear();
            _nextCrewNames.Clear();
            _spaceHeroNames.Clear();
            _lastAppliedMoonIdx = -1;
            _lastAppliedTerra = -1f;
            RefreshMoonVisuals82();
        }
    }
}
