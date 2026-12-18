using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Rocketry
{
    /// <summary>
    /// Stage 90 (Redesigned):
    /// - Geodesic Glass Bio-Dome with steel meridian ribs, ultra-clear glass, human-scale airlock tunnel,
    ///   and a REAL living green ecosystem (meadow turf, living trees &amp; garden crop beds) inside until 80% terraforming!
    /// - Authentic 2-stage Apollo/Artemis Landing Module with splayed legs, footpads, viewports &amp; dish.
    /// - Multi-stage Orbital Rocket with 4 radial boosters, swept fins, fairing &amp; 5 engine bells.
    /// - Unmanned 6-wheel Reconnaissance Rover landing &amp; surface deployment.
    /// - Dome-radius query (IsInsideAnyDome90) so colonists take OFF spacesuits inside the dome and put them ON outside!
    /// </summary>
    public sealed class ColonyStructures90 : MonoBehaviour
    {
        public static ColonyStructures90 Instance { get; private set; }

        public const float DomeRadiusMeters = 14.2f;

        sealed class ActiveLander90
        {
            public Transform Root;
            public Transform Flame;
            public Vector3 GroundPos;
            public Vector3 Up;
            public float Height;
            public bool Ascending;
            public float Speed;
        }

        readonly List<GameObject> _domeRoots = new List<GameObject>();
        readonly List<Vector3> _domeCenters = new List<Vector3>();
        readonly List<ActiveLander90> _landers = new List<ActiveLander90>();
        readonly List<GameObject> _probes = new List<GameObject>();
        readonly List<(Vector3 Dir, float EmptyUntil)> _emptyPads91 = new List<(Vector3, float)>();

        public int ActiveGeneratorCount90 => _domeRoots.Count * 3;

        /// <summary>Stage 91 (report 124709): marks a Spaceport pad empty after liftoff so no static rocket stays standing on the pad!</summary>
        public void MarkPadLaunched91(Vector3 padDir, float emptySeconds = 40f)
        {
            Vector3 d = padDir.normalized;
            float until = Time.time + emptySeconds;
            for (int i = 0; i < _emptyPads91.Count; i++)
            {
                if (Vector3.Dot(_emptyPads91[i].Dir, d) > 0.998f)
                {
                    _emptyPads91[i] = (d, Mathf.Max(_emptyPads91[i].EmptyUntil, until));
                    return;
                }
            }
            _emptyPads91.Add((d, until));
        }

        /// <summary>True while a rocket is actively ascending from this pad OR while the pad is empty after a launch.</summary>
        public bool IsPadLaunchingOrEmpty91(Vector3 padDir)
        {
            Vector3 d = padDir.normalized;
            for (int i = 0; i < _landers.Count; i++)
            {
                var l = _landers[i];
                if (l != null && l.Ascending && Vector3.Dot(l.Up, d) > 0.995f) return true;
            }
            float now = Time.time;
            for (int i = _emptyPads91.Count - 1; i >= 0; i--)
            {
                if (_emptyPads91[i].EmptyUntil <= now) { _emptyPads91.RemoveAt(i); continue; }
                if (Vector3.Dot(_emptyPads91[i].Dir, d) > 0.995f) return true;
            }
            return false;
        }

        static Material _glassDomeMat90;
        static AssetMesh _domeRimMesh90, _domeEcoMesh90, _landerMesh90, _rocketColonistMesh90, _rocketCargoMesh90;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("ColonyStructures90");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ColonyStructures90>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void ClearAll90()
        {
            for (int i = 0; i < _domeRoots.Count; i++) if (_domeRoots[i] != null) Destroy(_domeRoots[i]);
            for (int i = 0; i < _landers.Count; i++) if (_landers[i].Root != null) Destroy(_landers[i].Root.gameObject);
            for (int i = 0; i < _probes.Count; i++) if (_probes[i] != null) Destroy(_probes[i]);
            _domeRoots.Clear();
            _domeCenters.Clear();
            _landers.Clear();
            _probes.Clear();
        }

        /// <summary>True when a planet direction is inside any active pressurized Colony Bio-Dome (so colonists breathe without spacesuits!).</summary>
        public bool IsInsideAnyDome90(Vector3 dir)
        {
            if (_domeCenters.Count == 0) return false;
            var root = GameRoot.Instance;
            float R = root != null && root.World != null && root.World.Data != null ? root.World.Data.Radius : 220f;
            float maxRad = (DomeRadiusMeters - 0.8f) / Mathf.Max(20f, R);
            Vector3 n = dir.normalized;
            for (int i = 0; i < _domeCenters.Count; i++)
                if (Vector3.Angle(n, _domeCenters[i]) * Mathf.Deg2Rad <= maxRad)
                    return true;
            return false;
        }

        public static Material GetGlassDomeMat90()
        {
            if (_glassDomeMat90 != null) return _glassDomeMat90;
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Sprites/Default");
            _glassDomeMat90 = new Material(sh);
            _glassDomeMat90.SetColor("_BaseColor", new Color(0.76f, 0.92f, 1.00f, 0.14f));
            _glassDomeMat90.SetColor("_Color", new Color(0.76f, 0.92f, 1.00f, 0.14f));
            _glassDomeMat90.SetFloat("_Surface", 1f);
            _glassDomeMat90.SetFloat("_Blend", 0f);
            _glassDomeMat90.SetFloat("_Smoothness", 0.92f);
            _glassDomeMat90.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _glassDomeMat90.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _glassDomeMat90.SetInt("_ZWrite", 0);
            _glassDomeMat90.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _glassDomeMat90.SetOverrideTag("RenderType", "Transparent");
            _glassDomeMat90.renderQueue = 3000;
            return _glassDomeMat90;
        }

        /// <summary>Geodesic steel bio-dome frame (continuous concrete base ring, 6 curved meridian arches, 2 latitude rings, pressurized airlock tunnel).</summary>
        public static AssetMesh BuildDomeRimMesh90()
        {
            if (_domeRimMesh90 != null && _domeRimMesh90.Mesh != null) return _domeRimMesh90;
            var b = new MeshBuilder();
            int concrete = b.Col(new Color(0.45f, 0.48f, 0.52f), 0.12f);
            int steel = b.Col(new Color(0.72f, 0.76f, 0.82f), 0.34f);
            int dark = b.Col(new Color(0.22f, 0.26f, 0.32f), 0.24f);
            int cyan = b.Col(new Color(0.28f, 0.82f, 0.98f), 0.55f);

            const float R = DomeRadiusMeters;
            const float H = 10.0f;
            const int segs = 24;

            // 1. Continuous beveled concrete perimeter wall ring (leaving open doorway at i=0/+Z)
            for (int i = 0; i < segs; i++)
            {
                if (i == 0) continue;
                float a0 = (i / (float)segs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
                float am = (a0 + a1) * 0.5f;
                Vector3 p = new Vector3(Mathf.Sin(am) * R, 0.28f, Mathf.Cos(am) * R);
                // Base concrete curb & steel anchor stanchion
                b.Box(p, new Vector3(1.15f, 0.56f, 1.15f), concrete);
                b.Box(new Vector3(Mathf.Sin(am) * R, 0.64f, Mathf.Cos(am) * R), new Vector3(0.48f, 0.20f, 0.48f), dark);
            }

            // 2. Geodesic curved meridian steel arches (12 ribs arching cleanly to the zenith ring!)
            const int arches = 12;
            const int arcSteps = 8;
            for (int k = 0; k < arches; k++)
            {
                float az = (k / (float)arches) * Mathf.PI * 2f + Mathf.PI / arches;
                float sx = Mathf.Sin(az), cz = Mathf.Cos(az);
                for (int s = 0; s < arcSteps; s++)
                {
                    float eMid = ((s + 0.5f) / arcSteps) * (Mathf.PI * 0.48f);
                    float r = Mathf.Cos(eMid) * R;
                    float y = Mathf.Sin(eMid) * H;
                    b.Box(new Vector3(sx * r, y, cz * r), new Vector3(0.24f, 0.24f, 0.24f), steel);
                }
            }

            // 3. Two horizontal latitude structural rings + zenith cap ring
            float[] latAngles = { 0.45f, 0.95f };
            for (int li = 0; li < latAngles.Length; li++)
            {
                float r = Mathf.Cos(latAngles[li]) * R;
                float y = Mathf.Sin(latAngles[li]) * H;
                for (int i = 0; i < 24; i++)
                {
                    float a = (i / 24f) * Mathf.PI * 2f;
                    b.Box(new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r), new Vector3(0.26f, 0.16f, 0.26f), dark);
                }
            }
            b.Cylinder(new Vector3(0f, H - 0.18f, 0f), 1.45f, 1.25f, 0.28f, 12, steel);
            b.Cylinder(new Vector3(0f, H + 0.08f, 0f), 0.85f, 0.85f, 0.12f, 12, cyan);

            // 4. Pressurized human-scale airlock tunnel at +Z (width 2.8m, height 3.0m)
            float azPos = R + 0.35f;
            b.Box(new Vector3(-1.45f, 1.45f, azPos), new Vector3(0.48f, 2.90f, 2.40f), steel);
            b.Box(new Vector3(1.45f, 1.45f, azPos), new Vector3(0.48f, 2.90f, 2.40f), steel);
            b.Box(new Vector3(0f, 3.02f, azPos), new Vector3(3.46f, 0.40f, 2.52f), dark);
            b.Box(new Vector3(0f, 2.74f, azPos + 1.24f), new Vector3(2.30f, 0.14f, 0.08f), cyan);
            b.Box(new Vector3(0f, 0.08f, azPos + 1.45f), new Vector3(2.60f, 0.16f, 1.10f), concrete);

            _domeRimMesh90 = b.Build("ColonyDomeRim90");
            return _domeRimMesh90;
        }

        /// <summary>Living green bio-ecosystem thriving INSIDE the pressurized Colony Dome: green turf, lush trees &amp; garden beds!</summary>
        public static AssetMesh BuildDomeEcosystemMesh90()
        {
            if (_domeEcoMesh90 != null && _domeEcoMesh90.Mesh != null) return _domeEcoMesh90;
            var b = new MeshBuilder();
            int turf = b.Col(new Color(0.28f, 0.56f, 0.24f), 0.06f);
            int soil = b.Col(new Color(0.32f, 0.22f, 0.14f), 0.04f);
            int crop = b.Col(new Color(0.44f, 0.72f, 0.24f), 0.08f);
            int trunk = b.Col(new Color(0.40f, 0.27f, 0.16f), 0.05f);
            int leaf1 = b.Col(new Color(0.22f, 0.54f, 0.20f), 0.08f);
            int leaf2 = b.Col(new Color(0.30f, 0.62f, 0.24f), 0.08f);
            int wood = b.Col(new Color(0.54f, 0.38f, 0.22f), 0.06f);

            // Subtle pressurized green turf ring inside the perimeter (leaves center clear for buildings!)
            for (int i = 0; i < 16; i++)
            {
                if (i == 0) continue; // keep airlock path clear
                float a = (i / 16f) * Mathf.PI * 2f;
                float r = 10.6f;
                b.Cylinder(new Vector3(Mathf.Sin(a) * r, 0.02f, Mathf.Cos(a) * r), 2.35f, 2.25f, 0.08f, 8, turf);
            }

            // 6 living trees growing inside the dome perimeter
            float[] treeDeg = { 38f, 92f, 148f, 212f, 268f, 322f };
            for (int i = 0; i < treeDeg.Length; i++)
            {
                float rad = treeDeg[i] * Mathf.Deg2Rad;
                float r = 10.8f;
                float x = Mathf.Sin(rad) * r, z = Mathf.Cos(rad) * r;
                b.Cylinder(new Vector3(x, 0.06f, z), 0.20f, 0.14f, 1.55f, 7, trunk);
                b.Ellipsoid(new Vector3(x, 2.05f, z), new Vector3(1.15f, 0.95f, 1.15f), 6, 8, (i % 2 == 0) ? leaf1 : leaf2);
                b.Ellipsoid(new Vector3(x + 0.32f, 2.55f, z - 0.22f), new Vector3(0.75f, 0.65f, 0.75f), 5, 7, leaf2);
            }

            // 4 raised wooden hydroponic garden beds with green crops inside the dome
            float[] bedDeg = { 65f, 120f, 240f, 295f };
            for (int i = 0; i < bedDeg.Length; i++)
            {
                float rad = bedDeg[i] * Mathf.Deg2Rad;
                float r = 10.2f;
                float x = Mathf.Sin(rad) * r, z = Mathf.Cos(rad) * r;
                b.Box(new Vector3(x, 0.16f, z), new Vector3(2.10f, 0.28f, 1.25f), wood);
                b.Box(new Vector3(x, 0.30f, z), new Vector3(1.90f, 0.08f, 1.05f), soil);
                for (int row = -1; row <= 1; row++)
                    b.Box(new Vector3(x + row * 0.56f, 0.42f, z), new Vector3(0.28f, 0.22f, 0.88f), crop);
            }

            _domeEcoMesh90 = b.Build("ColonyDomeEcosystem90");
            return _domeEcoMesh90;
        }

        /// <summary>Authentic 2-stage Apollo/Artemis Lunar Lander with gold thermal foil descent stage, splayed legs, crew cabin &amp; dish.</summary>
        public static AssetMesh BuildLanderMesh90()
        {
            if (_landerMesh90 != null && _landerMesh90.Mesh != null) return _landerMesh90;
            var b = new MeshBuilder();
            int white = b.Col(new Color(0.88f, 0.90f, 0.94f), 0.26f);
            int grey = b.Col(new Color(0.52f, 0.56f, 0.62f), 0.30f);
            int gold = b.Col(new Color(0.84f, 0.64f, 0.18f), 0.56f);
            int dark = b.Col(new Color(0.18f, 0.21f, 0.26f), 0.24f);
            int glass = b.Col(new Color(0.12f, 0.22f, 0.34f), 0.72f);

            // Central engine bell beneath descent stage (y = 0.18..0.68)
            b.Cylinder(new Vector3(0f, 0.18f, 0f), 0.44f, 0.22f, 0.48f, 10, dark);
            // Octagonal gold thermal-foil descent stage (y = 0.62..1.42)
            b.Cylinder(new Vector3(0f, 0.62f, 0f), 1.18f, 1.24f, 0.80f, 8, gold);
            b.Cylinder(new Vector3(0f, 1.40f, 0f), 1.22f, 1.16f, 0.12f, 8, dark);

            // 4 splayed articulated landing legs with outriggers & wide circular footpads grounded at y = 0
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                // Upper & lower outrigger struts
                b.Box(new Vector3(ca * 1.32f, 1.02f, sa * 1.32f), new Vector3(0.45f, 0.11f, 0.11f), grey);
                b.Box(new Vector3(ca * 1.48f, 0.56f, sa * 1.48f), new Vector3(0.14f, 1.02f, 0.14f), dark);
                // Wide circular landing footpad at y = 0
                b.Cylinder(new Vector3(ca * 1.56f, 0.0f, sa * 1.56f), 0.34f, 0.26f, 0.10f, 8, gold);
            }

            // Crew ascent cabin (faceted white/grey module with dark twin cockpit viewports & hatch)
            b.Cylinder(new Vector3(0f, 1.50f, 0f), 0.94f, 0.74f, 1.12f, 8, white);
            b.Box(new Vector3(0f, 2.04f, 0.66f), new Vector3(0.92f, 0.66f, 0.48f), grey);
            b.Box(new Vector3(-0.22f, 2.16f, 0.91f), new Vector3(0.28f, 0.20f, 0.05f), glass);
            b.Box(new Vector3(0.22f, 2.16f, 0.91f), new Vector3(0.28f, 0.20f, 0.05f), glass);
            b.Box(new Vector3(0f, 1.78f, 0.91f), new Vector3(0.44f, 0.34f, 0.06f), dark); // EVA hatch

            // Side RCS thruster pods + upper docking collar & parabolic high-gain dish
            b.Box(new Vector3(-0.98f, 2.02f, 0f), new Vector3(0.22f, 0.26f, 0.26f), dark);
            b.Box(new Vector3(0.98f, 2.02f, 0f), new Vector3(0.22f, 0.26f, 0.26f), dark);
            b.Cylinder(new Vector3(0f, 2.60f, 0f), 0.42f, 0.42f, 0.20f, 10, dark);
            b.Cylinder(new Vector3(0.32f, 2.74f, -0.24f), 0.05f, 0.05f, 0.35f, 6, grey);
            b.Cylinder(new Vector3(0.32f, 3.06f, -0.24f), 0.08f, 0.32f, 0.14f, 10, white);

            _landerMesh90 = b.Build("LanderModule90");
            return _landerMesh90;
        }

        /// <summary>Multi-stage heavy orbital rocket with 4 radial boosters, swept fins, tapered fairing &amp; 5 engine bells.</summary>
        public static AssetMesh BuildRocketMesh90(bool isCargo = false)
        {
            if (!isCargo && _rocketColonistMesh90 != null && _rocketColonistMesh90.Mesh != null) return _rocketColonistMesh90;
            if (isCargo && _rocketCargoMesh90 != null && _rocketCargoMesh90.Mesh != null) return _rocketCargoMesh90;

            var b = new MeshBuilder();
            int white = b.Col(new Color(0.92f, 0.94f, 0.97f), 0.28f);
            int accent = b.Col(isCargo ? new Color(0.88f, 0.58f, 0.14f) : new Color(0.20f, 0.50f, 0.88f), 0.36f);
            int dark = b.Col(new Color(0.18f, 0.21f, 0.26f), 0.26f);
            int steel = b.Col(new Color(0.60f, 0.64f, 0.70f), 0.36f);
            int glass = b.Col(new Color(0.12f, 0.24f, 0.40f), 0.76f);

            // Central engine bell + core first & second stages (y = 0..4.55)
            b.Cylinder(new Vector3(0f, 0f, 0f), 0.36f, 0.20f, 0.42f, 10, dark);
            b.Cylinder(new Vector3(0f, 0.40f, 0f), 0.58f, 0.56f, 2.35f, 12, white);
            b.Cylinder(new Vector3(0f, 2.75f, 0f), 0.57f, 0.54f, 0.32f, 12, dark);   // interstage ring
            b.Cylinder(new Vector3(0f, 3.07f, 0f), 0.54f, 0.50f, 1.05f, 12, white);
            b.Cylinder(new Vector3(0f, 3.36f, 0f), 0.55f, 0.54f, 0.28f, 12, accent); // mission band
            // Crew cabin viewport band
            b.Box(new Vector3(0f, 3.74f, 0.48f), new Vector3(0.32f, 0.16f, 0.08f), glass);
            // Tapered nosecone payload fairing + launch escape spire
            b.Cylinder(new Vector3(0f, 4.12f, 0f), 0.52f, 0.26f, 0.85f, 12, white);
            b.Cylinder(new Vector3(0f, 4.97f, 0f), 0.26f, 0.04f, 0.55f, 10, accent);
            b.Cylinder(new Vector3(0f, 5.50f, 0f), 0.035f, 0.02f, 0.42f, 6, steel);

            // 4 radial side boosters with engine bells, decoupler struts & swept aerodynamic tail fins
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                float br = 0.78f;
                b.Cylinder(new Vector3(ca * br, 0.04f, sa * br), 0.20f, 0.11f, 0.34f, 8, dark);
                b.Cylinder(new Vector3(ca * br, 0.36f, sa * br), 0.24f, 0.24f, 1.85f, 10, white);
                b.Cylinder(new Vector3(ca * br, 1.65f, sa * br), 0.25f, 0.25f, 0.18f, 10, accent);
                b.Cylinder(new Vector3(ca * br, 2.21f, sa * br), 0.24f, 0.03f, 0.48f, 10, steel);
                // Swept aerodynamic fin at +45deg between boosters
                float fa = a + Mathf.PI * 0.25f;
                b.Box(new Vector3(Mathf.Cos(fa) * 0.74f, 0.72f, Mathf.Sin(fa) * 0.74f),
                    new Vector3(Mathf.Abs(Mathf.Cos(fa)) * 0.48f + 0.12f, 0.86f, Mathf.Abs(Mathf.Sin(fa)) * 0.48f + 0.12f), dark);
            }

            var built = b.Build(isCargo ? "CargoRocket90" : "ColonistRocket90");
            if (isCargo) _rocketCargoMesh90 = built; else _rocketColonistMesh90 = built;
            return built;
        }

        public void SpawnLandingModule90(Vector3 dir)
        {
            var root = GameRoot.Instance;
            if (root == null || root.World == null) return;
            Vector3 up = dir.normalized;
            Vector3 ground = root.World.TryGetGround(up, out var gp, out _) ? gp : root.World.ApproxSurfacePoint(up);

            var go = BlenderModelLoader72.TrySpawn("Models/LanderModule91", "LandingModule90", transform)
                  ?? BuildLanderMesh90().Spawn("LandingModule90", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
            go.transform.SetPositionAndRotation(ground + up * 38f, Quaternion.FromToRotation(Vector3.up, up));
            var flameMat = MaterialFactory.NewGlow(new Color(1f, 0.62f, 0.18f), 2.4f, true);
            var flame = PrimitiveFactory.Create("ThrusterFlame", PrimitiveType.Cylinder, go.transform, new Vector3(0f, -0.55f, 0f), new Vector3(0.42f, 1.1f, 0.42f), flameMat);

            _landers.Add(new ActiveLander90 { Root = go.transform, Flame = flame.transform, GroundPos = ground, Up = up, Height = 38f, Ascending = false, Speed = 0f });
        }

        /// <summary>Drops an unmanned 6-wheel reconnaissance rover onto a dead planet/moon and keeps it parked on the surface.</summary>
        public void SpawnUnmannedProbe90(Vector3 dir, bool animateDescent = true)
        {
            var root = GameRoot.Instance;
            if (root == null || root.World == null) return;
            Vector3 up = dir.normalized;
            Vector3 ground = root.World.TryGetGround(up, out var gp, out _) ? gp : root.World.ApproxSurfacePoint(up);
            float startH = animateDescent ? 28f : 0f;

            var go = BlenderModelLoader72.TrySpawn("Models/UnmannedProbe91", "UnmannedProbe90", transform)
                  ?? AssetLibrary.UnmannedProbe90().Spawn("UnmannedProbe90", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
            go.transform.SetPositionAndRotation(ground + up * startH, Quaternion.FromToRotation(Vector3.up, up));
            _probes.Add(go);
            if (animateDescent)
            {
                var flameMat = MaterialFactory.NewGlow(new Color(0.40f, 0.85f, 1.0f), 2.2f, true);
                var flame = PrimitiveFactory.Create("RetroFlame", PrimitiveType.Cylinder, go.transform, new Vector3(0f, -0.35f, 0f), new Vector3(0.28f, 0.7f, 0.28f), flameMat);
                _landers.Add(new ActiveLander90 { Root = go.transform, Flame = flame.transform, GroundPos = ground, Up = up, Height = startH, Ascending = false, Speed = 0f });
            }
        }

        /// <summary>Stage 90: Spawns a real multi-stage 3D rocket on the Spaceport pad that ignites &amp; physically blasts off into space!</summary>
        public void SpawnRocketLiftoff90(Vector3 padDir, bool isCargo = false)
        {
            var root = GameRoot.Instance;
            if (root == null || root.World == null) return;
            Vector3 up = padDir.normalized;
            Vector3 ground = root.World.TryGetGround(up, out var gp, out _) ? gp : root.World.ApproxSurfacePoint(up);

            var go = BlenderModelLoader72.TrySpawn("Models/ColonyRocket91", isCargo ? "CargoRocketLiftoff90" : "ColonistRocketLiftoff90", transform)
                  ?? BuildRocketMesh90(isCargo).Spawn(isCargo ? "CargoRocketLiftoff90" : "ColonistRocketLiftoff90", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
            go.transform.SetPositionAndRotation(ground + up * 0.3f, Quaternion.FromToRotation(Vector3.up, up));
            var flameMat = MaterialFactory.NewGlow(new Color(1.0f, 0.65f, 0.16f), 3.2f, true);
            var flame = PrimitiveFactory.Create("Exhaust", PrimitiveType.Cylinder, go.transform, new Vector3(0f, -1.1f, 0f), new Vector3(0.95f, 1.8f, 0.95f), flameMat);

            GestureFx.Sparkles(ground + up * 0.8f, up, new Color(1f, 0.82f, 0.42f), 18, 2.4f, 0f);
            MarkPadLaunched91(up, 40f);
            _landers.Add(new ActiveLander90 { Root = go.transform, Flame = flame.transform, GroundPos = ground, Up = up, Height = 0.3f, Ascending = true, Speed = 2.0f });
        }

        public void SyncColonyStructures90(MultiPlanetManager90.PlanetRecord90 rec)
        {
            for (int i = 0; i < _domeRoots.Count; i++) if (_domeRoots[i] != null) Destroy(_domeRoots[i]);
            _domeRoots.Clear();
            _domeCenters.Clear();

            var root = GameRoot.Instance;
            if (rec == null || root == null || root.World == null || root.SettlementSystem == null) return;

            // Spawn landed unmanned reconnaissance probe if this world was probed!
            if (rec.Probed90 && _probes.Count == 0 && root.World.Data != null)
            {
                Vector3 pDir = root.SettlementSystem.Settlements.Count > 0
                    ? SphericalMath.Rotate(root.SettlementSystem.Settlements[0].Center.normalized, Vector3.up, 18f / root.World.Data.Radius).normalized
                    : SiteEvaluator.FindGoodSite(root.World.Data, SpeciesRegistry.Get("human"), new System.Random(rec.PlanetIndex * 997 + 13), 80, out _);
                SpawnUnmannedProbe90(pDir, false);
            }

            if (rec.Terraforming01 >= 0.80f) return;

            foreach (var s in root.SettlementSystem.Settlements)
            {
                if (s == null || s.Erased || s.Population <= 0) continue;
                Vector3 up = s.Center.normalized;
                Vector3 pos = root.World.TryGetGround(up, out var gp, out _) ? gp : root.World.ApproxSurfacePoint(up);
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, up);

                var dome = BlenderModelLoader72.TrySpawn("Models/ColonyDome91", "ColonyDome90_" + s.Id, transform)
                        ?? BuildDomeRimMesh90().Spawn("ColonyDome90_" + s.Id, transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
                dome.transform.SetPositionAndRotation(pos, rot);
                // Living green ecosystem (turf, trees & hydroponic garden beds) thriving inside the pressurized dome!
                BuildDomeEcosystemMesh90().Spawn("DomeEcosystem90", dome.transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
                var glass = PrimitiveFactory.Create("GlassShell", PrimitiveType.Sphere, dome.transform, Vector3.zero, new Vector3(28.4f, 20.0f, 28.4f), GetGlassDomeMat90());
                var mr = glass.GetComponent<MeshRenderer>();
                if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                _domeRoots.Add(dome);
                _domeCenters.Add(up);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _landers.Count - 1; i >= 0; i--)
            {
                var l = _landers[i];
                if (l.Root == null) { _landers.RemoveAt(i); continue; }
                if (l.Ascending)
                {
                    l.Speed += 14f * dt;
                    l.Height += l.Speed * dt;
                    l.Root.position = l.GroundPos + l.Up * l.Height;
                    if (l.Flame != null)
                    {
                        float f = 0.85f + Mathf.Sin(Time.time * 32f) * 0.28f;
                        l.Flame.localScale = new Vector3(0.95f, 1.9f * f, 0.95f);
                    }
                    if (l.Height > 140f) { Destroy(l.Root.gameObject); _landers.RemoveAt(i); }
                }
                else if (l.Height > 0.02f)
                {
                    l.Height = Mathf.Max(0f, l.Height - Mathf.Max(4.5f, l.Height * 0.9f) * dt);
                    l.Root.position = l.GroundPos + l.Up * l.Height;
                    if (l.Flame != null)
                    {
                        float f = 0.8f + Mathf.Sin(Time.time * 28f) * 0.25f;
                        l.Flame.localScale = new Vector3(0.42f, 1.1f * f, 0.42f);
                        if (l.Height <= 0.02f) l.Flame.gameObject.SetActive(false);
                    }
                }
            }
        }
    }
}
