using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Combat
{
    /// <summary>
    /// Stage 76D: Modern Firearms (Revolver, Pistol, Assault Rifle, Grenades) & Nuclear Weapons!
    /// - Bullet tracers + muzzle flashes for ranged gunfights (Warbands & Possession).
    /// - Parabolic grenades with AoE explosion VFX & damage.
    /// - Nuclear Silo built by settlements with TechId.NuclearWeapons.
    /// - Ballistic Nuclear Missile flight -> blinding flash -> rising Mushroom Cloud -> expanding shockwave ->
    ///   50-75% devastation + temporary Radiation Zone!
    /// - AI only launches in desperate late-game wars (with a warning!), and God can also trigger a strike.
    /// </summary>
    public sealed class ModernWeapons76 : MonoBehaviour
    {
        public static ModernWeapons76 Instance { get; private set; }

        public enum FirearmKind { None = 0, Revolver = 1, Pistol = 2, AssaultRifle = 3 }

        sealed class TracerFx
        {
            public GameObject Go;
            public Vector3 Start, End;
            public float Age, Duration;
        }

        sealed class GrenadeFx
        {
            public GameObject Go;
            public Vector3 StartDir, EndDir;
            public float Age, Duration;
            public int AttackerSettlementId;
        }

        sealed class ExplosionFx
        {
            public GameObject Go;
            public float Age, Duration, MaxScale;
        }

        sealed class NukeMissileFx
        {
            public GameObject Go;
            public Vector3 FromDir, TargetDir;
            public float Age, Duration;
            public int TargetSettlementId;
        }

        sealed class MushroomFx
        {
            public GameObject Root;
            public Transform Stem, Cap, Ring;
            public float Age, Duration;
        }

        sealed class RadiationZone
        {
            public Vector3 Dir;
            public float RadiusArc;
            public float RemainingSec;
            public float TickAccum;
            public GameObject Go;
        }

        readonly Dictionary<int, GameObject> _silos = new Dictionary<int, GameObject>();
        readonly Dictionary<int, Vector3> _siloDirs = new Dictionary<int, Vector3>();
        readonly List<TracerFx> _tracers = new List<TracerFx>();
        readonly List<GrenadeFx> _grenades = new List<GrenadeFx>();
        readonly List<ExplosionFx> _explosions = new List<ExplosionFx>();
        readonly List<NukeMissileFx> _missiles = new List<NukeMissileFx>();
        readonly List<MushroomFx> _mushrooms = new List<MushroomFx>();
        readonly List<RadiationZone> _radZones = new List<RadiationZone>();

        static AssetMesh _tracerMesh, _grenadeMesh, _explosionMesh, _siloMesh, _missileMesh, _stemMesh, _capMesh, _ringMesh, _radMesh;

        float _scanTimer;
        float _battleFxTimer;
        float _aiNukeCooldown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("ModernWeapons76");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ModernWeapons76>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public static FirearmKind BestFirearm(SettlementData s)
        {
            if (s == null) return FirearmKind.None;
            if (TechTree.Has(s, TechId.AssaultRifles)) return FirearmKind.AssaultRifle;
            if (TechTree.Has(s, TechId.Pistols)) return FirearmKind.Pistol;
            if (TechTree.Has(s, TechId.Revolvers)) return FirearmKind.Revolver;
            return FirearmKind.None;
        }

        public static bool HasFirearm(SettlementData s) => BestFirearm(s) != FirearmKind.None;
        public static bool HasGrenades(SettlementData s) => s != null && TechTree.Has(s, TechId.Grenades);
        public static bool HasNukes(SettlementData s) => s != null && TechTree.Has(s, TechId.NuclearWeapons);

        public void ResetForNewWorld76()
        {
            foreach (var kv in _silos) if (kv.Value != null) Destroy(kv.Value);
            _silos.Clear();
            _siloDirs.Clear();
            for (int i = 0; i < _tracers.Count; i++) if (_tracers[i].Go != null) Destroy(_tracers[i].Go);
            _tracers.Clear();
            for (int i = 0; i < _grenades.Count; i++) if (_grenades[i].Go != null) Destroy(_grenades[i].Go);
            _grenades.Clear();
            for (int i = 0; i < _explosions.Count; i++) if (_explosions[i].Go != null) Destroy(_explosions[i].Go);
            _explosions.Clear();
            for (int i = 0; i < _missiles.Count; i++) if (_missiles[i].Go != null) Destroy(_missiles[i].Go);
            _missiles.Clear();
            for (int i = 0; i < _mushrooms.Count; i++) if (_mushrooms[i].Root != null) Destroy(_mushrooms[i].Root);
            _mushrooms.Clear();
            for (int i = 0; i < _radZones.Count; i++) if (_radZones[i].Go != null) Destroy(_radZones[i].Go);
            _radZones.Clear();
            _aiNukeCooldown = 0f;
        }

        public void SpawnTracer(Vector3 startWorld, Vector3 endWorld)
        {
            if (_tracerMesh == null || _tracerMesh.Mesh == null)
            {
                var b = new MeshBuilder();
                int c = b.Col(new Color(1f, 0.82f, 0.24f), 0.1f, 3.2f);
                // Stage 82 (report 105239): clearly visible glowing bullet tracer streak!
                b.Box(Vector3.zero, new Vector3(0.055f, 0.055f, 0.95f), c);
                _tracerMesh = b.Build("BulletTracer76");
            }
            Vector3 diff = endWorld - startWorld;
            if (diff.sqrMagnitude < 0.09f) return;
            var go = _tracerMesh.Spawn("Tracer", transform, startWorld, Quaternion.LookRotation(diff.normalized), Vector3.one, false);
            Destroy(go, 0.26f); // Hard failsafe so a tracer can NEVER freeze on screen
            _tracers.Add(new TracerFx { Go = go, Start = startWorld, End = endWorld, Duration = 0.16f });
            // Muzzle flash sparks + crisp gunshot crack SFX
            GestureFx.Sparkles(startWorld, diff.normalized, new Color(1f, 0.78f, 0.22f), 6, 0.45f, 0f);
            VillageLife.Audio.AudioManager.PlayAt(VillageLife.Audio.AudioManager.Sfx.Gunshot, startWorld, 0.92f);
        }

        public void ThrowGrenade(Vector3 startDir, Vector3 endDir, int attackerSettlementId)
        {
            if (_grenadeMesh == null || _grenadeMesh.Mesh == null)
            {
                var b = new MeshBuilder();
                int body = b.Col(new Color(0.24f, 0.34f, 0.20f), 0.25f);
                int pin = b.Col(new Color(0.75f, 0.72f, 0.45f), 0.5f);
                b.Ellipsoid(Vector3.zero, new Vector3(0.11f, 0.14f, 0.11f), 5, 6, body);
                b.Box(new Vector3(0f, 0.15f, 0f), new Vector3(0.06f, 0.05f, 0.06f), pin);
                _grenadeMesh = b.Build("GrenadeProj76");
            }
            var go = _grenadeMesh.Spawn("Grenade", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
            _grenades.Add(new GrenadeFx { Go = go, StartDir = startDir.normalized, EndDir = endDir.normalized, Duration = 0.85f, AttackerSettlementId = attackerSettlementId });
        }

        public void LaunchNuclearStrike(Vector3 fromDir, Vector3 targetDir, int targetSettlementId, string launcherName, string targetName)
        {
            if (_missileMesh == null || _missileMesh.Mesh == null)
            {
                // Stage 82 (report 112934): sleek, detailed multi-stage ICBM ballistic missile with fins, stripes & warhead cone
                var b = new MeshBuilder();
                int body = b.Col(new Color(0.92f, 0.93f, 0.95f), 0.42f);
                int dark = b.Col(new Color(0.22f, 0.24f, 0.28f), 0.50f);
                int nose = b.Col(new Color(0.88f, 0.16f, 0.14f), 0.35f);
                int warn = b.Col(new Color(0.95f, 0.78f, 0.12f), 0.25f);
                int flame = b.Col(new Color(1f, 0.68f, 0.16f), 0.15f, 3.6f);
                b.Cylinder(new Vector3(0f, -0.35f, 0f), 0.28f, 0.25f, 1.55f, 12, body);
                b.Cylinder(new Vector3(0f, 0.55f, 0f), 0.25f, 0.20f, 0.95f, 12, dark);
                b.Cylinder(new Vector3(0f, 1.15f, 0f), 0.20f, 0.20f, 0.28f, 12, warn);
                b.Cylinder(new Vector3(0f, 1.68f, 0f), 0.20f, 0.02f, 0.85f, 12, nose);
                // 4 swept stabilizer tail fins
                for (int f = 0; f < 4; f++)
                {
                    b.SetTRS(new Vector3(0f, -0.85f, 0f), Quaternion.Euler(0f, f * 90f, 0f), Vector3.one);
                    b.Box(new Vector3(0.32f, 0f, 0f), new Vector3(0.32f, 0.62f, 0.05f), dark);
                }
                b.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one);
                b.Cylinder(new Vector3(0f, -1.45f, 0f), 0.22f, 0.04f, 0.72f, 8, flame);
                _missileMesh = b.Build("NukeMissile82");
            }
            var go = _missileMesh.Spawn("NuclearMissile", transform, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, false);
            // Live soft-glowing smoke & fire exhaust trail behind the ICBM
            var trailGo = new GameObject("ExhaustTrail82");
            trailGo.transform.SetParent(go.transform, false);
            trailGo.transform.localPosition = new Vector3(0f, -1.6f, 0f);
            var ps = trailGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            main.startColor = new Color(1f, 0.72f, 0.30f, 0.55f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 45f;
            var rend = trailGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.material = MaterialFactory.NewGlow(new Color(1f, 0.72f, 0.28f, 0.55f), 2.0f, true, false, 1);
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _missiles.Add(new NukeMissileFx
            {
                Go = go,
                FromDir = fromDir.normalized,
                TargetDir = targetDir.normalized,
                Duration = 5.5f,
                TargetSettlementId = targetSettlementId
            });
            Notifications.Post("ЯДЕРНА ТРИВОГА! «" + launcherName + "» запустило ядерну ракету по «" + targetName + "»!", targetDir);
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.World == null || root.SettlementSystem == null) return;

            float dt = Time.deltaTime;
            // Stage 79 (report 224939): ALWAYS expire short bullet tracers & explosions even when paused so no glowing rod freezes in mid-air!
            TickTracers(dt);
            TickExplosions(dt);
            if (root.Clock.State.IsPaused) return;

            float simDt = dt * Mathf.Clamp(root.Clock.State.Speed, 0.25f, 6f);

            _scanTimer -= dt;
            if (_scanTimer <= 0f)
            {
                _scanTimer = 3.5f;
                EnsureNuclearSilos(root.World, root.SettlementSystem);
            }

            if (_aiNukeCooldown > 0f) _aiNukeCooldown -= simDt;
            TickWarbandGunfireAndNukes(root.World, root.SettlementSystem, simDt);
            TickGrenades(root.World, root.SettlementSystem, dt);
            TickMissiles(root.World, root.SettlementSystem, dt);
            TickMushrooms(dt);
            TickRadiationZones(root.World, root.SettlementSystem, simDt);
        }

        /// <summary>Stage 79 (report 225729): God can launch a nuclear strike anywhere on the planet once ANY settlement unlocks NuclearWeapons!</summary>
        public bool GodNuclearStrike79(Vector3 targetDir, out string message, out float harm)
        {
            harm = 0f;
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) { message = "Світ не готовий"; return false; }

            SettlementData nukeOwner = null;
            var list = root.SettlementSystem.Settlements;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && HasNukes(list[i])) { nukeOwner = list[i]; break; }

            if (nukeOwner == null)
            {
                message = "Спочатку хоча б одне поселення має дослідити «Ядерну зброю»!";
                return false;
            }

            Vector3 fromDir = _siloDirs.TryGetValue(nukeOwner.Id, out var sd) ? sd : nukeOwner.Center;
            var targetS = root.SettlementSystem.NearestSettlement(targetDir, 32f);
            string targetName = targetS != null ? targetS.Name : "обрану ціль";
            LaunchNuclearStrike(fromDir, targetDir.normalized, targetS != null ? targetS.Id : -1, "Воля Бога (" + nukeOwner.Name + ")", targetName);
            harm = 65f;
            message = "Ядерну ракету запущено по «" + targetName + "»!";
            return true;
        }

        void EnsureNuclearSilos(Planet planet, SettlementManager sm)
        {
            // Stage 90 (reports 112604 & 111436): disabled blind auto-spawn of unclickable nuclear silo mesh
            // that overlapped village wells and buildings! Launch coordinates still use settlement center.
            return;
        }

        void UnusedOldEnsureNuclearSilos76(Planet planet, SettlementManager sm)
        {
            var list = sm.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || s.Population <= 0 || !HasNukes(s)) continue;
                if (_silos.ContainsKey(s.Id)) continue;

                Vector3 center = s.Center.normalized;
                Vector3 right = Vector3.Cross(center, Mathf.Abs(center.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 dir = (center + right * (13f / planet.Data.Radius)).normalized;
                if (planet.Data.IsWater(dir)) dir = (center - right * (13f / planet.Data.Radius)).normalized;

                Vector3 pos = planet.ApproxSurfacePoint(dir) + dir * 0.08f;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);
                var go = GetSiloMesh().Spawn("NuclearSilo76_" + s.Id, transform, pos, rot, Vector3.one, false);
                _silos[s.Id] = go;
                _siloDirs[s.Id] = dir;
                Notifications.Post("«" + s.Name + "»: збудовано Ядерну шахту!", dir);
            }
        }

        void TickWarbandGunfireAndNukes(Planet planet, SettlementManager sm, float simDt)
        {
            _battleFxTimer -= simDt;
            if (_battleFxTimer > 0f) return;
            _battleFxTimer = 0.36f;

            var settlements = sm.Settlements;
            for (int i = 0; i < settlements.Count; i++)
            {
                var s = settlements[i];
                if (s == null || s.Population <= 0 || s.Wars == null || s.Wars.Count == 0) continue;

                // Desperate AI nuclear strike: only if settlement has NuclearWeapons, is at war, and population dropped < 22 or morale < 28
                if (_aiNukeCooldown <= 0f && HasNukes(s) && _siloDirs.TryGetValue(s.Id, out var siloDir) && (s.Morale < 28f || s.Population < 22))
                {
                    var enemy = sm.GetSettlement(s.Wars[0].EnemyId);
                    if (enemy != null && enemy.Population >= 8)
                    {
                        _aiNukeCooldown = 180f;
                        LaunchNuclearStrike(siloDir, enemy.Center, enemy.Id, s.Name, enemy.Name);
                    }
                }
            }

            // Stage 79 + 91 (report 131007): REAL lethal gunfire tracers & muzzle flashes against BOTH enemy warriors AND attacking predators!
            var villagers = sm.Villagers;
            var animals = VillageLife.Animals.AnimalManager.Instance != null ? VillageLife.Animals.AnimalManager.Instance.Animals : null;
            float R = planet.Data.Radius;
            int shots = 0;
            for (int i = 0; i < villagers.Count && shots < 14; i++)
            {
                var v = villagers[i];
                if (v == null || !v.Alive) continue;
                bool inCombat = v.Action == ActionType.Fight || v.CampaignId != 0 || v.Brawling;
                if (!inCombat) continue;
                var home = sm.GetSettlement(v.SettlementId);
                var gun = BestFirearm(home);
                if (gun == FirearmKind.None) continue;

                // 1. Shoot nearest living enemy soldier within 22 units
                VillagerData targetEnemy = null;
                float bestDist = 22f;
                for (int j = 0; j < villagers.Count; j++)
                {
                    var o = villagers[j];
                    if (o == null || !o.Alive || o.Id == v.Id || o.SettlementId == v.SettlementId) continue;
                    var oHome = sm.GetSettlement(o.SettlementId);
                    bool hostile = (oHome != null && sm.AtWar(home, oHome)) || (v.CampaignId != 0 && o.CampaignId == -v.CampaignId);
                    if (!hostile) continue;
                    float d = SphericalMath.ArcDistance(v.Position, o.Position, R);
                    if (d < bestDist) { bestDist = d; targetEnemy = o; }
                }

                if (targetEnemy != null)
                {
                    Vector3 from = planet.ApproxSurfacePoint(v.Position) + v.Position.normalized * 1.1f;
                    Vector3 to = planet.ApproxSurfacePoint(targetEnemy.Position) + targetEnemy.Position.normalized * 1.0f;
                    SpawnTracer(from, to);
                    float dmg = gun == FirearmKind.AssaultRifle ? 38f : gun == FirearmKind.Pistol ? 28f : 22f;
                    targetEnemy.Health -= dmg;
                    GestureFx.Sparkles(to, targetEnemy.Position.normalized, new Color(0.95f, 0.18f, 0.14f), 5, 0.4f, 0f);
                    if (targetEnemy.Health <= 0f) { targetEnemy.Health = 0f; targetEnemy.Alive = false; }
                    shots++;

                    if (HasGrenades(home) && UnityEngine.Random.value < 0.18f)
                        ThrowGrenade(v.Position, targetEnemy.Position, v.SettlementId);
                    continue;
                }

                // 2. Shoot nearest attacking wild predator within 18 units (wolves, bears, boars!)
                if (animals != null)
                {
                    VillageLife.Animals.AnimalData targetPred = null;
                    float bestPredDist = 18f;
                    for (int a = 0; a < animals.Count; a++)
                    {
                        var an = animals[a];
                        if (an == null || !an.Alive || an.Info.Diet != VillageLife.Animals.AnimalDiet.Predator) continue;
                        float d = SphericalMath.ArcDistance(v.Position, an.Position, R);
                        if (d < bestPredDist) { bestPredDist = d; targetPred = an; }
                    }
                    if (targetPred != null)
                    {
                        Vector3 from = planet.ApproxSurfacePoint(v.Position) + v.Position.normalized * 1.1f;
                        Vector3 to = planet.ApproxSurfacePoint(targetPred.Position) + targetPred.Position.normalized * 0.7f;
                        SpawnTracer(from, to);
                        float dmg = gun == FirearmKind.AssaultRifle ? 42f : gun == FirearmKind.Pistol ? 32f : 26f;
                        targetPred.Health -= dmg;
                        GestureFx.Sparkles(to, targetPred.Position.normalized, new Color(0.95f, 0.22f, 0.14f), 5, 0.4f, 0f);
                        if (targetPred.Health <= 0f) { targetPred.Health = 0f; targetPred.Alive = false; }
                        shots++;
                    }
                    else if (v.Action == ActionType.Fight && v.CampaignId == 0 && !v.Brawling)
                    {
                        // No enemy and no predator nearby: release villager from stuck Fight crouch!
                        v.Action = ActionType.Idle;
                    }
                }
            }
        }

        void TickTracers(float dt)
        {
            for (int i = _tracers.Count - 1; i >= 0; i--)
            {
                var tr = _tracers[i];
                tr.Age += dt;
                if (tr.Age >= tr.Duration || tr.Go == null)
                {
                    if (tr.Go != null) Destroy(tr.Go);
                    _tracers.RemoveAt(i);
                    continue;
                }
                float t = tr.Age / tr.Duration;
                tr.Go.transform.position = Vector3.Lerp(tr.Start, tr.End, t);
            }
        }

        void TickGrenades(Planet planet, SettlementManager sm, float dt)
        {
            for (int i = _grenades.Count - 1; i >= 0; i--)
            {
                var g = _grenades[i];
                g.Age += dt;
                if (g.Go == null) { _grenades.RemoveAt(i); continue; }
                float t = Mathf.Clamp01(g.Age / g.Duration);
                Vector3 dir = Vector3.Slerp(g.StartDir, g.EndDir, t).normalized;
                float arcH = Mathf.Sin(t * Mathf.PI) * 3.2f + 0.35f;
                g.Go.transform.position = planet.ApproxSurfacePoint(dir) + dir * arcH;
                g.Go.transform.Rotate(360f * dt, 220f * dt, 0f, Space.Self);

                if (t >= 1f)
                {
                    Vector3 blastPos = planet.ApproxSurfacePoint(g.EndDir) + g.EndDir * 0.4f;
                    SpawnExplosion(blastPos, 2.8f, 0.55f);
                    ApplyGrenadeDamage(planet, sm, g.EndDir, g.AttackerSettlementId);
                    Destroy(g.Go);
                    _grenades.RemoveAt(i);
                }
            }
        }

        void ApplyGrenadeDamage(Planet planet, SettlementManager sm, Vector3 blastDir, int attackerSettlementId)
        {
            float R = planet.Data.Radius;
            var all = sm.Villagers;
            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];
                if (v == null || !v.Alive || v.SettlementId == attackerSettlementId) continue;
                if (SphericalMath.ArcDistance(v.Position, blastDir, R) <= 4.2f)
                {
                    v.Health -= 42f;
                    if (v.Health <= 0f) { v.Health = 0f; v.Alive = false; }
                }
            }
        }

        void SpawnExplosion(Vector3 pos, float maxScale, float duration)
        {
            if (_explosionMesh == null || _explosionMesh.Mesh == null)
            {
                var b = new MeshBuilder();
                int c = b.Col(new Color(1f, 0.52f, 0.12f), 0.1f, 2.8f);
                b.Ellipsoid(Vector3.zero, Vector3.one * 0.5f, 6, 8, c);
                _explosionMesh = b.Build("ExplosionSphere76");
            }
            var go = _explosionMesh.Spawn("Explosion76", transform, pos, Quaternion.identity, Vector3.one * 0.2f, false);
            _explosions.Add(new ExplosionFx { Go = go, Duration = duration, MaxScale = maxScale });
        }

        void TickExplosions(float dt)
        {
            for (int i = _explosions.Count - 1; i >= 0; i--)
            {
                var e = _explosions[i];
                e.Age += dt;
                if (e.Age >= e.Duration || e.Go == null)
                {
                    if (e.Go != null) Destroy(e.Go);
                    _explosions.RemoveAt(i);
                    continue;
                }
                float t = e.Age / e.Duration;
                float s = Mathf.Lerp(0.3f, e.MaxScale, Mathf.Sqrt(t)) * (1f - Mathf.Clamp01((t - 0.55f) / 0.45f));
                e.Go.transform.localScale = Vector3.one * Mathf.Max(0.05f, s);
            }
        }

        void TickMissiles(Planet planet, SettlementManager sm, float dt)
        {
            for (int i = _missiles.Count - 1; i >= 0; i--)
            {
                var m = _missiles[i];
                m.Age += dt;
                if (m.Go == null) { _missiles.RemoveAt(i); continue; }
                float t = Mathf.Clamp01(m.Age / m.Duration);
                Vector3 dir = Vector3.Slerp(m.FromDir, m.TargetDir, t).normalized;
                float alt = Mathf.Sin(t * Mathf.PI) * 32f + 0.8f;
                Vector3 pos = planet.ApproxSurfacePoint(dir) + dir * alt;

                float tNext = Mathf.Clamp01(t + 0.02f);
                Vector3 dirN = Vector3.Slerp(m.FromDir, m.TargetDir, tNext).normalized;
                float altN = Mathf.Sin(tNext * Mathf.PI) * 32f + 0.8f;
                Vector3 nextPos = planet.ApproxSurfacePoint(dirN) + dirN * altN;
                Vector3 vel = nextPos - pos;
                m.Go.transform.position = pos;
                if (vel.sqrMagnitude > 1e-5f)
                    m.Go.transform.rotation = Quaternion.FromToRotation(Vector3.up, vel.normalized);

                if (t >= 1f)
                {
                    DetonateNuclear(planet, sm, m.TargetDir, m.TargetSettlementId);
                    Destroy(m.Go);
                    _missiles.RemoveAt(i);
                }
            }
        }

        void DetonateNuclear(Planet planet, SettlementManager sm, Vector3 impactDir, int targetSettlementId)
        {
            Vector3 surf = planet.ApproxSurfacePoint(impactDir);
            if (planet.TryGetGround(impactDir, out var hitGp, out _)) surf = hitGp;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, impactDir);

            // 1. Thunderous audio + dramatic soft-particle Fireball, Mushroom Cloud & Shockwave Ring
            VillageLife.Audio.AudioManager.PlayAt(VillageLife.Audio.AudioManager.Sfx.Thunder, surf, 1.0f);
            VillageLife.Audio.AudioManager.PlayAt(VillageLife.Audio.AudioManager.Sfx.Firework, surf, 1.0f);
            SpawnMushroomCloud(surf, rot);

            // 2. Stage 82 (report 112934): REAL nuclear devastation!
            // Inner core (< 16u): 100% lethal to villagers & animals; outer ring (16..24u): 70% lethal + severe radiation sickness.
            float R = planet.Data.Radius;
            var villagers = new List<VillagerData>(sm.Villagers);
            int casualties = 0;
            for (int i = 0; i < villagers.Count; i++)
            {
                var v = villagers[i];
                if (v == null || !v.Alive) continue;
                float d = SphericalMath.ArcDistance(v.Position, impactDir, R);
                if (d < 16f || (d < 24f && UnityEngine.Random.value < 0.70f))
                {
                    var rt = sm.GetRuntime(v.SettlementId);
                    if (rt != null && sm.Brain != null) sm.Brain.Kill(v, rt, "ядерного вибуху");
                    else { v.Health = 0f; v.Alive = false; }
                    casualties++;
                }
                else if (d < 28f)
                {
                    v.Health = Mathf.Min(v.Health, 25f);
                    v.Sick = true;
                }
            }

            // Destroy buildings in blast radius & wipe any settlement fully caught inside the nuclear blast!
            var settlements = sm.Settlements;
            int wipedCount = 0;
            if (settlements != null)
            {
                for (int si = 0; si < settlements.Count; si++)
                {
                    var s = settlements[si];
                    if (s == null || s.Erased) continue;
                    float sd = SphericalMath.ArcDistance(s.Center, impactDir, R);
                    if (s.Buildings != null)
                    {
                        for (int bi = 0; bi < s.Buildings.Count; bi++)
                        {
                            var bd = s.Buildings[bi];
                            if (bd == null || bd.Burned) continue;
                            if (SphericalMath.ArcDistance(bd.Position, impactDir, R) < 20f)
                            {
                                bd.Burned = true;
                                bd.Level = 0;
                                bd.TargetLevel = 1;
                                bd.Residents.Clear();
                            }
                        }
                    }
                    // If the settlement's center was inside the blast zone and everyone perished, completely obliterate it!
                    var rt = sm.GetRuntime(s.Id);
                    if (sd < 20f && (rt == null || rt.Population <= 0))
                    {
                        sm.EraseSettlement(s, false, out _);
                        wipedCount++;
                    }
                }
            }

            // Scorch trees & vegetation in blast zone
            if (WildNature.Instance != null) WildNature.Instance.AddClearing(impactDir, 18f);

            // 3. Soft round glowing Radiation Zone (90s)
            SpawnRadiationZone(surf + impactDir * 0.12f, rot, impactDir);
            string wipedSuffix = wipedCount > 0
                ? Loc.T(" Поселення в епіцентрі повністю знищено!", " The settlement at ground zero was completely obliterated!")
                : "";
            Notifications.Post(Loc.T(
                "ЯДЕРНИЙ ВИБУХ! Загинуло " + casualties + " мешканців, утворилася зона радіації!" + wipedSuffix,
                "NUCLEAR BLAST! " + casualties + " casualties, radiation zone formed!" + wipedSuffix), impactDir);
        }

        void SpawnMushroomCloud(Vector3 surf, Quaternion rot)
        {
            // Stage 82 (report 112934): clean, dramatic multi-layer ParticleSystem mushroom cloud (uvMode=1 soft round puffs, zero blocky primitives!)
            var root = new GameObject("NuclearMushroom82");
            root.transform.SetParent(transform, false);
            root.transform.position = surf;
            root.transform.rotation = rot;

            // Layer 1: Bright blinding fiery core + rising stem
            var stemGo = new GameObject("StemFire82");
            stemGo.transform.SetParent(root.transform, false);
            var psStem = stemGo.AddComponent<ParticleSystem>();
            var ms = psStem.main;
            ms.loop = false;
            ms.duration = 4.5f;
            ms.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
            ms.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            ms.startSize = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            ms.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.58f, 0.14f, 0.85f), new Color(0.95f, 0.28f, 0.08f, 0.75f));
            ms.maxParticles = 90;
            var emS = psStem.emission; emS.rateOverTime = 26f;
            var shS = psStem.shape; shS.shapeType = ParticleSystemShapeType.Cone; shS.angle = 12f; shS.radius = 1.6f; shS.rotation = new Vector3(-90f, 0f, 0f);
            var rS = stemGo.GetComponent<ParticleSystemRenderer>();
            if (rS != null) { rS.material = MaterialFactory.NewGlow(new Color(1f, 0.52f, 0.14f, 0.85f), 2.6f, true, true, 1); rS.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

            // Layer 2: Wide billowing mushroom cap high above ground zero
            var capGo = new GameObject("MushroomCap82");
            capGo.transform.SetParent(root.transform, false);
            capGo.transform.localPosition = new Vector3(0f, 10.5f, 0f);
            var psCap = capGo.AddComponent<ParticleSystem>();
            var mc = psCap.main;
            mc.loop = false;
            mc.duration = 5.5f;
            mc.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 6.5f);
            mc.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            mc.startSize = new ParticleSystem.MinMaxCurve(5.5f, 9.5f);
            mc.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.12f, 0.78f), new Color(0.55f, 0.46f, 0.40f, 0.65f));
            mc.maxParticles = 110;
            var emC = psCap.emission; emC.rateOverTime = 24f;
            var shC = psCap.shape; shC.shapeType = ParticleSystemShapeType.Sphere; shC.radius = 4.2f;
            var rC = capGo.GetComponent<ParticleSystemRenderer>();
            if (rC != null) { rC.material = MaterialFactory.NewGlow(new Color(0.95f, 0.48f, 0.18f, 0.78f), 2.0f, true, true, 1); rC.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

            // Layer 3: Expanding ground shockwave ring (burst of soft white-gold smoke puffs)
            var ringGo = new GameObject("ShockwaveRing82");
            ringGo.transform.SetParent(root.transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            var psRing = ringGo.AddComponent<ParticleSystem>();
            var mr = psRing.main;
            mr.loop = false;
            mr.duration = 1.5f;
            mr.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
            mr.startSpeed = new ParticleSystem.MinMaxCurve(7.5f, 11.0f);
            mr.startSize = new ParticleSystem.MinMaxCurve(2.4f, 4.2f);
            mr.startColor = new Color(1f, 0.90f, 0.72f, 0.65f);
            mr.maxParticles = 64;
            var emR = psRing.emission; emR.rateOverTime = 0f; emR.SetBursts(new[] { new ParticleSystem.Burst(0f, 48) });
            var shR = psRing.shape; shR.shapeType = ParticleSystemShapeType.Circle; shR.radius = 1.2f; shR.rotation = new Vector3(90f, 0f, 0f);
            var rR = ringGo.GetComponent<ParticleSystemRenderer>();
            if (rR != null) { rR.material = MaterialFactory.NewGlow(new Color(1f, 0.88f, 0.70f, 0.65f), 2.2f, true, false, 1); rR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }

            Destroy(root, 12.5f);
        }

        void TickMushrooms(float dt)
        {
            for (int i = _mushrooms.Count - 1; i >= 0; i--)
            {
                var m = _mushrooms[i];
                m.Age += dt;
                if (m.Age >= m.Duration || m.Root == null)
                {
                    if (m.Root != null) Destroy(m.Root);
                    _mushrooms.RemoveAt(i);
                    continue;
                }
                float t = m.Age / m.Duration;
                float grow = Mathf.SmoothStep(0.25f, 1.5f, Mathf.Clamp01(t * 2.2f));
                float fade = 1f - Mathf.Clamp01((t - 0.72f) / 0.28f);
                if (m.Stem != null) m.Stem.localScale = new Vector3(grow * 0.9f, grow * 1.2f, grow * 0.9f) * fade;
                if (m.Cap != null) m.Cap.localScale = Vector3.one * (grow * 1.35f * fade);
                if (m.Ring != null)
                {
                    float rs = Mathf.Lerp(0.4f, 4.8f, Mathf.Clamp01(t * 3.5f));
                    float rf = 1f - Mathf.Clamp01(t * 2.8f);
                    m.Ring.localScale = new Vector3(rs, Mathf.Max(0.05f, rf), rs);
                }
            }
        }

        void SpawnRadiationZone(Vector3 surf, Quaternion rot, Vector3 dir)
        {
            // Stage 80 (report 111140): Soft glowing ParticleSystem radioactive mist instead of a solid opaque green disc!
            var go = new GameObject("RadiationZone80");
            go.transform.SetParent(transform, false);
            go.transform.position = surf + dir * 0.25f;
            go.transform.rotation = rot;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            main.startColor = new Color(0.30f, 0.94f, 0.22f, 0.34f);
            main.maxParticles = 45;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = ps.emission;
            em.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 7.5f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                // Stage 82 (report 112934): uvMode=1 renders smooth ROUND glowing radioactive mist instead of green squares!
                rend.material = MaterialFactory.NewGlow(new Color(0.32f, 0.95f, 0.22f, 0.30f), 1.4f, true, false, 1);
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            _radZones.Add(new RadiationZone { Dir = dir, RadiusArc = 12f, RemainingSec = 90f, Go = go });
        }

        void TickRadiationZones(Planet planet, SettlementManager sm, float simDt)
        {
            float R = planet.Data.Radius;
            for (int i = _radZones.Count - 1; i >= 0; i--)
            {
                var z = _radZones[i];
                z.RemainingSec -= simDt;
                if (z.RemainingSec <= 0f)
                {
                    if (z.Go != null) Destroy(z.Go);
                    _radZones.RemoveAt(i);
                    continue;
                }
                z.TickAccum += simDt;
                if (z.TickAccum >= 2.5f)
                {
                    z.TickAccum = 0f;
                    var all = sm.Villagers;
                    for (int k = 0; k < all.Count; k++)
                    {
                        var v = all[k];
                        if (v == null || !v.Alive) continue;
                        if (SphericalMath.ArcDistance(v.Position, z.Dir, R) <= z.RadiusArc)
                        {
                            v.Health -= 4.5f;
                            v.Sick = true;
                            if (v.Health <= 0f) { v.Health = 0f; v.Alive = false; }
                        }
                    }
                }
            }
        }

        static AssetMesh GetSiloMesh()
        {
            // Stage 80 (report 111101): Detailed concrete missile silo bunker, steel launch gantry, and white/red ICBM rocket!
            if (_siloMesh != null && _siloMesh.Mesh != null) return _siloMesh;
            var b = new MeshBuilder();
            int concrete = b.Col(new Color(0.58f, 0.60f, 0.63f), 0.16f);
            int darkSteel = b.Col(new Color(0.26f, 0.28f, 0.32f), 0.48f);
            int gantryRed = b.Col(new Color(0.76f, 0.24f, 0.18f), 0.35f);
            int warn = b.Col(new Color(0.95f, 0.76f, 0.10f), 0.20f);
            int rocketWhite = b.Col(new Color(0.93f, 0.94f, 0.96f), 0.40f);
            int noseRed = b.Col(new Color(0.88f, 0.16f, 0.14f), 0.35f);

            // Reinforced octagonal concrete bunker pad + hazard rim + open blast doors
            b.Cylinder(new Vector3(0f, 0.24f, 0f), 2.5f, 2.25f, 0.48f, 8, concrete);
            b.Cylinder(new Vector3(0f, 0.50f, 0f), 1.65f, 1.65f, 0.08f, 8, warn);
            b.Cylinder(new Vector3(0f, 0.54f, 0f), 1.25f, 1.25f, 0.08f, 8, darkSteel);
            b.Box(new Vector3(-1.45f, 0.78f, 0f), new Vector3(0.18f, 0.65f, 1.55f), darkSteel);
            b.Box(new Vector3(1.45f, 0.78f, 0f), new Vector3(0.18f, 0.65f, 1.55f), darkSteel);

            // Tall steel launch gantry tower beside the rocket
            b.Box(new Vector3(-0.92f, 2.1f, -0.35f), new Vector3(0.22f, 3.2f, 0.22f), gantryRed);
            b.Box(new Vector3(-0.92f, 2.1f, 0.35f), new Vector3(0.22f, 3.2f, 0.22f), gantryRed);
            for (int lv = 0; lv < 4; lv++)
                b.Box(new Vector3(-0.62f, 1.1f + lv * 0.75f, 0f), new Vector3(0.72f, 0.10f, 0.76f), darkSteel);

            // Sleek white ballistic missile with red warhead cone & 4 tail stabilizer fins
            b.Cylinder(new Vector3(0f, 1.85f, 0f), 0.36f, 0.32f, 2.65f, 10, rocketWhite);
            b.Cylinder(new Vector3(0f, 2.35f, 0f), 0.35f, 0.35f, 0.14f, 10, warn);
            b.Cylinder(new Vector3(0f, 3.55f, 0f), 0.32f, 0.03f, 0.85f, 10, noseRed);
            for (int f = 0; f < 4; f++)
            {
                b.SetTRS(new Vector3(0f, 0.82f, 0f), Quaternion.Euler(0f, f * 90f, 0f), Vector3.one);
                b.Box(new Vector3(0.42f, 0f, 0f), new Vector3(0.32f, 0.56f, 0.06f), darkSteel);
            }
            b.SetTRS(Vector3.zero, Quaternion.identity, Vector3.one);

            _siloMesh = b.Build("NuclearSilo80");
            return _siloMesh;
        }
    }
}
