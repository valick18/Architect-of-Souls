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
                int c = b.Col(new Color(1f, 0.78f, 0.26f), 0.15f, 1.8f);
                // Stage 81: sleek, thin muzzle flash/tracer (no thick white rods!)
                b.Box(Vector3.zero, new Vector3(0.018f, 0.018f, 0.30f), c);
                _tracerMesh = b.Build("BulletTracer76");
            }
            Vector3 diff = endWorld - startWorld;
            if (diff.sqrMagnitude < 2.25f) return; // Never spawn bullet streaks in point-blank melee!
            var go = _tracerMesh.Spawn("Tracer", transform, startWorld, Quaternion.LookRotation(diff.normalized), Vector3.one, false);
            Destroy(go, 0.18f); // Hard failsafe so a tracer can NEVER freeze on screen
            _tracers.Add(new TracerFx { Go = go, Start = startWorld, End = endWorld, Duration = 0.09f });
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
                var b = new MeshBuilder();
                int body = b.Col(new Color(0.88f, 0.89f, 0.92f), 0.35f);
                int nose = b.Col(new Color(0.88f, 0.18f, 0.14f), 0.35f);
                int flame = b.Col(new Color(1f, 0.62f, 0.12f), 0.2f, 3.0f);
                b.Cylinder(Vector3.zero, 0.22f, 0.22f, 2.2f, 8, body);
                b.Cylinder(new Vector3(0f, 1.35f, 0f), 0.22f, 0.02f, 0.65f, 8, nose);
                b.Cylinder(new Vector3(0f, -1.35f, 0f), 0.20f, 0.04f, 0.75f, 6, flame);
                _missileMesh = b.Build("NukeMissile76");
            }
            var go = _missileMesh.Spawn("NuclearMissile", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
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
            _battleFxTimer = 0.85f;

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

            // Visible & REAL damaging gunfire tracers & grenades during active fights/warbands (Stage 79: report 225228)
            var villagers = sm.Villagers;
            float R = planet.Data.Radius;
            int shots = 0;
            for (int i = 0; i < villagers.Count && shots < 6; i++)
            {
                var v = villagers[i];
                if (v == null || !v.Alive || (v.Action != ActionType.Fight && v.CampaignId == 0)) continue;
                var home = sm.GetSettlement(v.SettlementId);
                var gun = BestFirearm(home);
                if (gun == FirearmKind.None) continue;

                // Find nearest living enemy within 14 units
                VillagerData targetEnemy = null;
                float bestDist = 14f;
                for (int j = 0; j < villagers.Count; j++)
                {
                    var o = villagers[j];
                    if (o == null || !o.Alive || o.SettlementId == v.SettlementId) continue;
                    var oHome = sm.GetSettlement(o.SettlementId);
                    if (oHome == null || !sm.AtWar(home, oHome)) continue;
                    float d = SphericalMath.ArcDistance(v.Position, o.Position, R);
                    if (d < bestDist) { bestDist = d; targetEnemy = o; }
                }
                if (targetEnemy == null) continue;

                Vector3 from = planet.ApproxSurfacePoint(v.Position) + v.Position.normalized * 1.1f;
                Vector3 to = planet.ApproxSurfacePoint(targetEnemy.Position) + targetEnemy.Position.normalized * 1.0f;
                SpawnTracer(from, to);
                float dmg = gun == FirearmKind.AssaultRifle ? 28f : gun == FirearmKind.Pistol ? 20f : 16f;
                targetEnemy.Health -= dmg;
                if (targetEnemy.Health <= 0f) { targetEnemy.Health = 0f; targetEnemy.Alive = false; }
                shots++;

                if (HasGrenades(home) && UnityEngine.Random.value < 0.16f)
                    ThrowGrenade(v.Position, targetEnemy.Position, v.SettlementId);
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
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, impactDir);

            // 1. Blinding flash + growing Mushroom Cloud + Shockwave Ring
            SpawnExplosion(surf + impactDir * 1.5f, 16f, 1.4f);
            SpawnMushroomCloud(surf, rot);

            // 2. 50-75% devastation to target settlement
            float R = planet.Data.Radius;
            var villagers = sm.Villagers;
            int casualties = 0;
            for (int i = 0; i < villagers.Count; i++)
            {
                var v = villagers[i];
                if (v == null || !v.Alive) continue;
                float d = SphericalMath.ArcDistance(v.Position, impactDir, R);
                if (d < 16f)
                {
                    if (UnityEngine.Random.value < 0.65f) { v.Health = 0f; v.Alive = false; casualties++; }
                    else { v.Health = Mathf.Min(v.Health, 25f); v.Sick = true; }
                }
            }

            // 3. Temporary glowing Radiation Zone (90s)
            SpawnRadiationZone(surf + impactDir * 0.09f, rot, impactDir);
            Notifications.Post("ЯДЕРНИЙ ВИБУХ! Загинуло " + casualties + " мешканців, утворилася зона радіації!", impactDir);
        }

        void SpawnMushroomCloud(Vector3 surf, Quaternion rot)
        {
            if (_stemMesh == null || _stemMesh.Mesh == null)
            {
                var b1 = new MeshBuilder();
                int stemCol = b1.Col(new Color(0.75f, 0.62f, 0.50f), 0.1f, 0.7f);
                b1.Cylinder(new Vector3(0f, 3.5f, 0f), 1.6f, 0.9f, 7f, 10, stemCol);
                _stemMesh = b1.Build("NukeStem76");

                var b2 = new MeshBuilder();
                int capCol = b2.Col(new Color(0.95f, 0.45f, 0.14f), 0.1f, 1.8f);
                b2.Ellipsoid(new Vector3(0f, 7.2f, 0f), new Vector3(4.5f, 2.2f, 4.5f), 8, 12, capCol);
                _capMesh = b2.Build("NukeCap76");

                var b3 = new MeshBuilder();
                int ringCol = b3.Col(new Color(0.95f, 0.88f, 0.78f), 0.1f, 1.2f);
                b3.Cylinder(new Vector3(0f, 0.4f, 0f), 3.6f, 3.2f, 0.4f, 14, ringCol);
                _ringMesh = b3.Build("NukeRing76");
            }
            var root = new GameObject("NuclearMushroom76");
            root.transform.SetParent(transform, false);
            root.transform.position = surf;
            root.transform.rotation = rot;
            var stem = _stemMesh.Spawn("Stem", root.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.2f, false).transform;
            var cap = _capMesh.Spawn("Cap", root.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.2f, false).transform;
            var ring = _ringMesh.Spawn("Ring", root.transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.2f, false).transform;
            _mushrooms.Add(new MushroomFx { Root = root, Stem = stem, Cap = cap, Ring = ring, Duration = 9.0f });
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
                rend.material = MaterialFactory.NewGlow(new Color(0.32f, 0.95f, 0.22f, 0.42f), 1.6f, true);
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
