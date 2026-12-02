using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 78: City Electricity, Power Plants (Wind/Thermal -> Solar/Nuclear), and Night Illumination!
    /// - Settlements with TechId.Electricity build a Power Plant (wind turbine + thermal plant) on the outskirts.
    /// - Upgrading to TechId.SolarNuclearPower upgrades it into a Solar Panel Array + Nuclear Reactor Dome.
    /// - At night (HourOfDay < 6 || >= 20), electrified cities light up with warm streetlamps along plazas/paths
    ///   and glowing window accents around buildings (1 batched mesh per city for smooth WebGL FPS!).
    /// </summary>
    public sealed class PowerGrid78 : MonoBehaviour
    {
        public static PowerGrid78 Instance { get; private set; }

        sealed class GridEntry
        {
            public int SettlementId;
            public int Tier; // 1 = Electricity (Wind/Thermal), 2 = Solar/Nuclear
            public int BuildingSig;
            public GameObject PlantGo;
            public Transform Rotor;
            public GameObject NightLightsGo;
            public Mesh NightLightsMesh;
        }

        readonly Dictionary<int, GridEntry> _entries = new Dictionary<int, GridEntry>();
        static AssetMesh _thermalPlantMesh, _solarNuclearMesh, _turbineBladeMesh;
        float _scanTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("PowerGrid78");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PowerGrid78>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void ResetForNewWorld78()
        {
            foreach (var kv in _entries)
            {
                if (kv.Value.PlantGo != null) Destroy(kv.Value.PlantGo);
                if (kv.Value.NightLightsGo != null) Destroy(kv.Value.NightLightsGo);
                if (kv.Value.NightLightsMesh != null) Destroy(kv.Value.NightLightsMesh);
            }
            _entries.Clear();
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.World == null || root.SettlementSystem == null) return;

            bool isNight = root.Clock.State.HourOfDay < 6.0f || root.Clock.State.HourOfDay >= 19.8f;
            bool paused = root.Clock.State.IsPaused;

            // Rotate wind turbine blades smoothly (frozen on Pause; Stage 82 Helium-3 supercharges speed!)
            if (!paused)
            {
                var lp = VillageLife.Rocketry.LunarProgram82.Instance;
                float baseSpin = 95f * Time.deltaTime * Mathf.Clamp(root.Clock.State.Speed, 0.25f, 4f);
                foreach (var kv in _entries)
                {
                    float he3Mult = (lp != null && lp.HasHelium3Boost(kv.Key)) ? 1.8f : 1.0f;
                    if (kv.Value.Rotor != null) kv.Value.Rotor.Rotate(0f, 0f, baseSpin * he3Mult, Space.Self);
                    if (kv.Value.NightLightsGo != null && kv.Value.NightLightsGo.activeSelf != isNight)
                        kv.Value.NightLightsGo.SetActive(isNight);
                }
            }

            _scanTimer -= Time.deltaTime;
            if (_scanTimer > 0f) return;
            _scanTimer = 3.0f;

            var list = root.SettlementSystem.Settlements;
            var active = new HashSet<int>();
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Population <= 0) continue;
                int tier = TechTree.Has(s, TechId.SolarNuclearPower) ? 2 : TechTree.Has(s, TechId.Electricity) ? 1 : 0;
                if (tier == 0) continue;

                active.Add(s.Id);
                int bSig = s.Buildings != null ? s.Buildings.Count : 0;
                if (_entries.TryGetValue(s.Id, out var e) && e.Tier == tier && e.BuildingSig == bSig && e.PlantGo != null)
                {
                    if (e.NightLightsGo != null) e.NightLightsGo.SetActive(isNight);
                    continue;
                }
                BuildOrUpgradeGrid(root.World, s, tier, bSig, isNight);
            }

            var dead = new List<int>();
            foreach (var kv in _entries) if (!active.Contains(kv.Key)) dead.Add(kv.Key);
            for (int i = 0; i < dead.Count; i++)
            {
                var e = _entries[dead[i]];
                if (e.PlantGo != null) Destroy(e.PlantGo);
                if (e.NightLightsGo != null) Destroy(e.NightLightsGo);
                if (e.NightLightsMesh != null) Destroy(e.NightLightsMesh);
                _entries.Remove(dead[i]);
            }
        }

        void BuildOrUpgradeGrid(Planet planet, SettlementData s, int tier, int bSig, bool isNight)
        {
            bool isNew = !_entries.ContainsKey(s.Id);
            if (_entries.TryGetValue(s.Id, out var old))
            {
                if (old.PlantGo != null) Destroy(old.PlantGo);
                if (old.NightLightsGo != null) Destroy(old.NightLightsGo);
                if (old.NightLightsMesh != null) Destroy(old.NightLightsMesh);
            }

            Vector3 center = s.Center.normalized;
            Vector3 right = Vector3.Cross(center, Mathf.Abs(center.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 fwd = Vector3.Cross(right, center).normalized;
            Vector3 plantDir = (center + (right * 0.7f - fwd * 0.7f) * (15.5f / planet.Data.Radius)).normalized;
            if (planet.Data.IsWater(plantDir))
                plantDir = (center - (right * 0.7f - fwd * 0.7f) * (15.5f / planet.Data.Radius)).normalized;

            Vector3 pos = planet.ApproxSurfacePoint(plantDir) + plantDir * 0.08f;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, plantDir) * Quaternion.Euler(0f, (s.Id * 41) % 360, 0f);
            var plantMesh = tier >= 2 ? GetSolarNuclearMesh() : GetThermalPlantMesh();
            var plantGo = plantMesh.Spawn("PowerPlant78_" + s.Id, transform, pos, rot, Vector3.one, false);

            Transform rotor = null;
            if (tier == 1)
            {
                var bladeGo = GetTurbineBladesMesh().Spawn("WindRotor", plantGo.transform, new Vector3(1.55f, 3.05f, 0.16f), Quaternion.identity, Vector3.one, false);
                rotor = bladeGo.transform;
            }

            // Build ONE batched night-lights mesh (streetlamps + warm glowing window accents on buildings)
            var mb = new MeshBuilder();
            int poleCol = mb.Col(new Color(0.28f, 0.30f, 0.34f), 0.35f);
            int glowWarm = mb.Col(new Color(1f, 0.88f, 0.52f), 0.1f, 2.8f);
            int glowModern = mb.Col(new Color(0.86f, 0.95f, 1f), 0.1f, 2.8f);
            int bulbCol = tier >= 2 ? glowModern : glowWarm;

            Vector3 origin = planet.ApproxSurfacePoint(center);
            if (s.Buildings != null)
            {
                int count = Mathf.Min(s.Buildings.Count, 36);
                for (int i = 0; i < count; i++)
                {
                    var b = s.Buildings[i];
                    if (b == null || b.UnderConstruction || b.Type == BuildingType.Farm) continue;
                    Vector3 bDir = b.Position.normalized;
                    Vector3 bUp = bDir;
                    Vector3 bRight = Vector3.Cross(bUp, Mathf.Abs(bUp.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                    Vector3 bSurf = planet.ApproxSurfacePoint(bDir) - origin;

                    // Streetlamp near every 2nd building
                    if ((i & 1) == 0)
                    {
                        Vector3 lp = bSurf + bRight * 1.45f;
                        mb.SetTRS(lp, Quaternion.FromToRotation(Vector3.up, bUp), Vector3.one);
                        mb.Cylinder(new Vector3(0f, 0.72f, 0f), 0.04f, 0.03f, 1.44f, 5, poleCol);
                        mb.Ellipsoid(new Vector3(0f, 1.48f, 0f), new Vector3(0.14f, 0.11f, 0.14f), 4, 6, bulbCol);
                    }

                    // Warm glowing window lantern dots on residential/public buildings at night
                    if (b.Type == BuildingType.Hut || b.Type == BuildingType.Hospital || b.Type == BuildingType.School || b.Type == BuildingType.Library || b.Type == BuildingType.Castle)
                    {
                        float h = b.Type == BuildingType.Hut ? Mathf.Clamp(0.65f + b.Level * 0.14f, 0.7f, 2.4f) : 1.0f;
                        mb.SetTRS(bSurf + bUp * h, Quaternion.FromToRotation(Vector3.up, bUp), Vector3.one);
                        mb.Box(new Vector3(0f, 0f, 0.72f), new Vector3(0.55f, 0.24f, 0.06f), glowWarm);
                        mb.Box(new Vector3(0f, 0f, -0.72f), new Vector3(0.55f, 0.24f, 0.06f), glowWarm);
                    }
                }
            }
            mb.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one);

            var lightAm = mb.Build("CityNightLights78_" + s.Id);
            var lightGo = lightAm.Spawn("CityNightLights78_" + s.Id, transform, origin, Quaternion.identity, Vector3.one, false);
            lightGo.SetActive(isNight);

            _entries[s.Id] = new GridEntry
            {
                SettlementId = s.Id,
                Tier = tier,
                BuildingSig = bSig,
                PlantGo = plantGo,
                Rotor = rotor,
                NightLightsGo = lightGo,
                NightLightsMesh = lightAm.Mesh
            };

            if (isNew)
                Notifications.Post("«" + s.Name + "»: запущено " + (tier >= 2 ? "Сонячно-атомну електростанцію!" : "Електростанцію! Вночі місто сяє вогнями."), plantDir);
        }

        static AssetMesh GetThermalPlantMesh()
        {
            if (_thermalPlantMesh != null && _thermalPlantMesh.Mesh != null) return _thermalPlantMesh;
            var b = new MeshBuilder();
            int hall = b.Col(new Color(0.56f, 0.34f, 0.26f), 0.14f);
            int roof = b.Col(new Color(0.28f, 0.30f, 0.34f), 0.25f);
            int stack = b.Col(new Color(0.72f, 0.72f, 0.74f), 0.18f);
            int band = b.Col(new Color(0.86f, 0.22f, 0.18f), 0.20f);
            int tower = b.Col(new Color(0.90f, 0.92f, 0.95f), 0.30f);

            // Powerhouse hall + 2 smokestacks + wind turbine tower
            b.Box(new Vector3(-0.6f, 0.65f, 0f), new Vector3(2.2f, 1.3f, 1.6f), hall);
            b.Box(new Vector3(-0.6f, 1.38f, 0f), new Vector3(2.35f, 0.16f, 1.75f), roof);
            b.Cylinder(new Vector3(-1.1f, 1.95f, -0.35f), 0.22f, 0.16f, 2.2f, 8, stack);
            b.Cylinder(new Vector3(-1.1f, 2.75f, -0.35f), 0.18f, 0.17f, 0.25f, 8, band);
            b.Cylinder(new Vector3(1.55f, 1.55f, 0f), 0.14f, 0.08f, 3.1f, 8, tower);
            b.Ellipsoid(new Vector3(1.55f, 3.05f, 0.06f), new Vector3(0.14f, 0.14f, 0.22f), 5, 6, tower);

            _thermalPlantMesh = b.Build("ThermalWindPlant78");
            return _thermalPlantMesh;
        }

        static AssetMesh GetTurbineBladesMesh()
        {
            if (_turbineBladeMesh != null && _turbineBladeMesh.Mesh != null) return _turbineBladeMesh;
            var b = new MeshBuilder();
            int blade = b.Col(new Color(0.95f, 0.96f, 0.98f), 0.35f);
            for (int i = 0; i < 3; i++)
            {
                b.SetTRS(Vector3.zero, Quaternion.Euler(0f, 0f, i * 120f), Vector3.one);
                b.Box(new Vector3(0f, 0.65f, 0f), new Vector3(0.11f, 1.25f, 0.03f), blade);
            }
            _turbineBladeMesh = b.Build("WindBlades78");
            return _turbineBladeMesh;
        }

        static AssetMesh GetSolarNuclearMesh()
        {
            if (_solarNuclearMesh != null && _solarNuclearMesh.Mesh != null) return _solarNuclearMesh;
            var b = new MeshBuilder();
            int dome = b.Col(new Color(0.86f, 0.88f, 0.92f), 0.28f);
            int cool = b.Col(new Color(0.76f, 0.78f, 0.82f), 0.18f);
            int panel = b.Col(new Color(0.12f, 0.26f, 0.58f), 0.72f);
            int frame = b.Col(new Color(0.78f, 0.80f, 0.84f), 0.40f);
            int glow = b.Col(new Color(0.32f, 0.88f, 1f), 0.2f, 2.2f);

            // Clean reactor dome + cooling tower
            b.Cylinder(new Vector3(-1.1f, 0.55f, 0f), 1.05f, 1.05f, 1.1f, 12, dome);
            b.Ellipsoid(new Vector3(-1.1f, 1.15f, 0f), new Vector3(1.02f, 0.72f, 1.02f), 8, 12, dome);
            b.Cylinder(new Vector3(-1.1f, 1.12f, 0f), 1.08f, 1.08f, 0.09f, 12, glow);
            b.Cylinder(new Vector3(0.45f, 1.15f, -0.7f), 0.65f, 0.45f, 2.3f, 10, cool);

            // 4 angled blue solar panel arrays
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < 2; c++)
                {
                    Vector3 p = new Vector3(0.85f + c * 1.15f, 0.36f, 0.35f + r * 0.85f);
                    b.SetTRS(p, Quaternion.Euler(26f, 0f, 0f), Vector3.one);
                    b.Box(Vector3.zero, new Vector3(0.95f, 0.05f, 0.62f), frame);
                    b.Box(new Vector3(0f, 0.032f, 0f), new Vector3(0.88f, 0.025f, 0.55f), panel);
                }
            }
            _solarNuclearMesh = b.Build("SolarNuclearPlant78");
            return _solarNuclearMesh;
        }
    }
}
