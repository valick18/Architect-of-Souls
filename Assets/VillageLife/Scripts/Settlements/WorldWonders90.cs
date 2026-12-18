using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Saving;
using VillageLife.Technologies;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 90: Epochal World Wonders (Great Pyramid, Colosseum, Gothic Cathedral, Orbital Elevator).
    /// Each wonder can be built once per planet by a qualifying large settlement and grants a permanent
    /// planet-wide civilization bonus (Faith, Research, Happiness, Planetary Mining).
    /// </summary>
    public sealed class WorldWonders90 : MonoBehaviour
    {
        public static WorldWonders90 Instance { get; private set; }

        public enum WonderKind { GreatPyramid, Colosseum, GothicCathedral, OrbitalElevator }

        [Serializable]
        public sealed class WonderRecord
        {
            public int Kind;
            public int SettlementId;
            public string SettlementName;
            public Vector3 Dir;
            public float Progress01; // 0..1
            public bool Completed;
        }

        [Serializable]
        sealed class SaveBundle
        {
            public int Seed;
            public List<WonderRecord> Wonders = new List<WonderRecord>();
        }

        readonly Dictionary<int, WonderRecord> _records = new Dictionary<int, WonderRecord>();
        readonly Dictionary<int, GameObject> _visuals = new Dictionary<int, GameObject>();
        int _loadedSeed = -1;
        float _tickTimer;

        public IReadOnlyDictionary<int, WonderRecord> Records => _records;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("WorldWonders90");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<WorldWonders90>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            ClearVisuals();
            if (Instance == this) Instance = null;
        }

        void ClearVisuals()
        {
            foreach (var kv in _visuals)
                if (kv.Value != null) Destroy(kv.Value);
            _visuals.Clear();
        }

        /// <summary>Stage 90 (report_20261209_203819): clears wonder meshes when switching to another planet.</summary>
        public void ClearForPlanetSwitch90()
        {
            ClearVisuals();
            _records.Clear();
            _loadedSeed = -1;
        }

        public static string WonderName(WonderKind k)
        {
            switch (k)
            {
                case WonderKind.GreatPyramid: return Loc.T("Велика Піраміда", "Great Pyramid");
                case WonderKind.Colosseum: return Loc.T("Колізей", "Colosseum");
                case WonderKind.GothicCathedral: return Loc.T("Готичний Собор", "Gothic Cathedral");
                default: return Loc.T("Орбітальний Ліфт", "Orbital Elevator");
            }
        }

        public static string WonderBonusText(WonderKind k)
        {
            switch (k)
            {
                case WonderKind.GreatPyramid: return Loc.T("+15% Віри та престиж", "+15% Faith & prestige");
                case WonderKind.Colosseum: return Loc.T("+10 Щастя всім містам", "+10 Happiness planet-wide");
                case WonderKind.GothicCathedral: return Loc.T("+25% Науки та +Віра", "+25% Research & +Faith");
                default: return Loc.T("+50% видобуток колоній", "+50% Colony Mining");
            }
        }

        public bool IsCompleted(WonderKind k) => _records.TryGetValue((int)k, out var r) && r != null && r.Completed;

        void EnsureLoaded()
        {
            var mp = VillageLife.Rocketry.MultiPlanetManager90.Instance;
            int pIdx = mp != null && !mp.IsOnHomePlanet ? mp.CurrentPlanetIndex : 0;
            int seed = Universe30.SystemSeed ^ (pIdx * 7919);
            if (seed == _loadedSeed) return;
            _loadedSeed = seed;
            _records.Clear();
            ClearVisuals();
            string key = pIdx == 0 ? ("VL_WorldWonders90_" + Universe30.SystemSeed) : ("VL_WorldWonders90_" + Universe30.SystemSeed + "_p" + pIdx);
            string json = SaveSystem.TryReadMirror75(key);
            if (string.IsNullOrEmpty(json)) json = PlayerPrefs.GetString(key, "");
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var b = JsonUtility.FromJson<SaveBundle>(json);
                    if (b != null && b.Wonders != null)
                        for (int i = 0; i < b.Wonders.Count; i++)
                            _records[b.Wonders[i].Kind] = b.Wonders[i];
                }
                catch { }
            }
        }

        void Persist()
        {
            int seed = Universe30.SystemSeed;
            var b = new SaveBundle { Seed = seed };
            foreach (var kv in _records) b.Wonders.Add(kv.Value);
            string json = JsonUtility.ToJson(b);
            string key = "VL_WorldWonders90_" + seed;
            PlayerPrefs.SetString(key, json);
            PlayerPrefs.Save();
            SaveSystem.FlushWebGLPersistence75(key, json);
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || root.World == null || root.Clock == null) return;
            if (!GameSession.Live30) { if (_visuals.Count > 0) ClearVisuals(); return; }
            if (root.Clock.State.IsPaused) return;

            _tickTimer += Time.deltaTime * Mathf.Clamp(root.Clock.EffectiveSpeed, 1f, 20f);
            if (_tickTimer < 10f) return;
            _tickTimer = 0f;
            EnsureLoaded();

            bool dirty = false;
            var sm = root.SettlementSystem;

            // 1. Check if any large settlement can start an unbuilt Epochal Wonder
            for (int k = 0; k < 4; k++)
            {
                var kind = (WonderKind)k;
                if (_records.ContainsKey(k)) continue;
                foreach (var s in sm.Settlements)
                {
                    if (s == null || s.Erased || s.Stock == null) continue;
                    int era = TechTree.EraOf(s);
                    var sBiome = root.World.Data.Sample(s.Center).Biome;
                    bool isDesert = sBiome == Biome.Desert;
                    bool ok = (kind == WonderKind.GreatPyramid && isDesert && era >= 2 && s.Population >= 16 && s.Stock.Stone >= 35f)
                           || (kind == WonderKind.Colosseum && era >= 3 && s.Population >= 20 && s.Stock.Stone >= 45f && s.Stock.Brick >= 20f)
                           || (kind == WonderKind.GothicCathedral && era >= 4 && s.Population >= 24 && s.Stock.Brick >= 35f && s.Stock.Glass >= 15f)
                           || (kind == WonderKind.OrbitalElevator && era >= 7 && s.Population >= 28 && s.Stock.Concrete >= 40f && s.Stock.Steel >= 40f);
                    if (!ok) continue;

                    // Spend starter materials and place Wonder near settlement edge
                    if (kind == WonderKind.GreatPyramid) s.Stock.Stone -= 35f;
                    else if (kind == WonderKind.Colosseum) { s.Stock.Stone -= 45f; s.Stock.Brick -= 20f; }
                    else if (kind == WonderKind.GothicCathedral) { s.Stock.Brick -= 35f; s.Stock.Glass -= 15f; }
                    else { s.Stock.Concrete -= 40f; s.Stock.Steel -= 40f; }

                    Vector3 up = s.Center.normalized;
                    SphericalMath.TangentBasis(up, out var t1, out var t2);
                    float ang = k * 1.57f + 0.4f;
                    Vector3 tan = t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang);
                    Vector3 dir = SphericalMath.Rotate(up, tan, 22f / root.World.Data.Radius);
                    if (root.World.Data.IsWater(dir)) dir = SphericalMath.Rotate(up, -tan, 20f / root.World.Data.Radius);

                    _records[k] = new WonderRecord
                    {
                        Kind = k,
                        SettlementId = s.Id,
                        SettlementName = s.Name,
                        Dir = dir,
                        Progress01 = 0.2f,
                        Completed = false
                    };
                    dirty = true;
                    Notifications.Post(Loc.T(
                        $"ЧУДО СВІТУ: «{s.Name}» заклало будівництво монумента «{WonderName(kind)}»!",
                        $"WORLD WONDER: «{s.Name}» began building the «{WonderName(kind)}»!"));
                    break;
                }
            }

            // 2. Advance construction & apply permanent global planet-wide bonuses
            foreach (var kv in _records)
            {
                var rec = kv.Value;
                if (rec == null) continue;
                // Stage 90: remove any legacy Great Pyramid saved on a non-desert settlement
                if ((WonderKind)rec.Kind == WonderKind.GreatPyramid)
                {
                    var bio = root.World.Data.Sample(rec.Dir).Biome;
                    if (bio != Biome.Desert)
                    {
                        if (_visuals.TryGetValue(rec.Kind, out var oldG) && oldG != null) Destroy(oldG);
                        _visuals.Remove(rec.Kind);
                        continue;
                    }
                }
                EnsureVisual(rec, root.World);
                if (!rec.Completed)
                {
                    rec.Progress01 = Mathf.Min(1f, rec.Progress01 + 0.10f);
                    dirty = true;
                    if (rec.Progress01 >= 1f)
                    {
                        rec.Completed = true;
                        AudioManager.Play2D(AudioManager.Sfx.Chime);
                        Notifications.Post(Loc.T(
                            $"ЧУДО ЗАВЕРШЕНО! «{rec.SettlementName}» збудувало «{WonderName((WonderKind)rec.Kind)}» ({WonderBonusText((WonderKind)rec.Kind)})!",
                            $"WONDER COMPLETE! «{rec.SettlementName}» built «{WonderName((WonderKind)rec.Kind)}» ({WonderBonusText((WonderKind)rec.Kind)})!"));
                    }
                    if (_visuals.TryGetValue(rec.Kind, out var vg) && vg != null)
                        vg.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.0f, rec.Progress01);
                }
                else
                {
                    var kind = (WonderKind)rec.Kind;
                    if (kind == WonderKind.GreatPyramid && root.Powers != null) root.Powers.AddFaith(0.55f);
                    else if (kind == WonderKind.GothicCathedral)
                    {
                        if (root.Powers != null) root.Powers.AddFaith(0.75f);
                        foreach (var s in sm.Settlements) if (s != null && !s.Erased) s.ResearchPoints += 0.9f;
                    }
                    else if (kind == WonderKind.Colosseum)
                    {
                        foreach (var s in sm.Settlements)
                        {
                            var rt = s != null && !s.Erased ? sm.GetRuntime(s.Id) : null;
                            if (rt == null) continue;
                            for (int i = 0; i < rt.Residents.Count; i++)
                                if (rt.Residents[i] != null && rt.Residents[i].Alive)
                                    rt.Residents[i].Happiness = Mathf.Min(100f, rt.Residents[i].Happiness + 0.6f);
                        }
                    }
                }
            }
            if (dirty) Persist();
        }

        void EnsureVisual(WonderRecord rec, Planet planet)
        {
            if (_visuals.TryGetValue(rec.Kind, out var existing) && existing != null) return;
            Vector3 dir = rec.Dir.normalized;
            Vector3 pos = planet.TryGetGround(dir, out var gp, out _) ? gp : planet.ApproxSurfacePoint(dir);
            var go = new GameObject("Wonder_" + (WonderKind)rec.Kind);
            go.transform.SetPositionAndRotation(pos, Quaternion.FromToRotation(Vector3.up, dir));
            go.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.0f, rec.Progress01);

            var sand = MaterialFactory.GetLit(new Color(0.86f, 0.76f, 0.54f), 0.12f, 0f);
            var stone = MaterialFactory.GetLit(new Color(0.74f, 0.72f, 0.68f), 0.15f, 0f);
            var gold = MaterialFactory.GetLit(new Color(0.98f, 0.82f, 0.26f), 0.75f, 0.6f);
            var glass = MaterialFactory.GetLit(new Color(0.32f, 0.76f, 0.98f), 0.85f, 0.5f);
            var beam = MaterialFactory.GetLit(new Color(0.28f, 0.90f, 1.0f), 0.2f, 2.8f);

            switch ((WonderKind)rec.Kind)
            {
                case WonderKind.GreatPyramid:
                {
                    // Stage 90 (report_20261210_105804): True smooth-sloped 4-sided Giza Pyramid with golden apex,
                    // stepped sandstone terrace, grand ceremonial portal, and twin flanking obelisks!
                    var b = new MeshBuilder();
                    int baseStone = b.Col(new Color(0.76f, 0.66f, 0.46f), 0.12f);
                    int bodySand  = b.Col(new Color(0.88f, 0.77f, 0.54f), 0.10f);
                    int trimSand  = b.Col(new Color(0.72f, 0.60f, 0.40f), 0.14f);
                    int apexGold  = b.Col(new Color(0.98f, 0.82f, 0.28f), 0.80f, 0.45f);
                    int darkDoor  = b.Col(new Color(0.14f, 0.11f, 0.08f), 0.05f);

                    // Stepped plinth terrace
                    b.Box(new Vector3(0f, 0.18f, 0f), new Vector3(7.6f, 0.36f, 7.6f), baseStone);
                    b.Box(new Vector3(0f, 0.46f, 0f), new Vector3(6.9f, 0.24f, 6.9f), trimSand);
                    // True 4-sided sloped Giza pyramid (rotated 45 deg so flat faces align with axes)
                    b.SetTRS(Vector3.zero, Quaternion.Euler(0f, 45f, 0f), Vector3.one);
                    b.Cylinder(new Vector3(0f, 0.55f, 0f), 4.55f, 0.72f, 4.45f, 4, bodySand);
                    // Gleaming golden pyramidion capstone
                    b.Cylinder(new Vector3(0f, 5.00f, 0f), 0.74f, 0.02f, 0.92f, 4, apexGold);
                    b.ResetTransform();
                    // Ceremonial stone entrance portal + twin obelisks
                    b.Box(new Vector3(0f, 1.05f, 3.25f), new Vector3(1.55f, 1.25f, 0.95f), trimSand);
                    b.Box(new Vector3(0f, 0.85f, 3.74f), new Vector3(0.68f, 0.88f, 0.10f), darkDoor);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        b.SetTRS(new Vector3(s * 1.45f, 0f, 3.95f), Quaternion.Euler(0f, 45f, 0f), Vector3.one);
                        b.Cylinder(new Vector3(0f, 0.20f, 0f), 0.28f, 0.16f, 2.35f, 4, baseStone);
                        b.Cylinder(new Vector3(0f, 2.55f, 0f), 0.16f, 0.01f, 0.35f, 4, apexGold);
                        b.ResetTransform();
                    }
                    b.Build("GreatPyramid90").Spawn("PyramidMesh", go.transform);
                    break;
                }
                case WonderKind.Colosseum:
                {
                    // Stage 92 (report 132410): clean classical stone amphitheatre (no weird overlapping monoliths!)
                    var b = new MeshBuilder();
                    int trav = b.Col(new Color(0.82f, 0.78f, 0.68f), 0.14f);
                    int arena = b.Col(new Color(0.76f, 0.68f, 0.50f), 0.08f);
                    b.Cylinder(new Vector3(0f, 0.12f, 0f), 3.6f, 3.6f, 0.24f, 16, arena);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI * 2f / 12f;
                        b.SetTRS(new Vector3(Mathf.Cos(a) * 3.55f, 1.15f, Mathf.Sin(a) * 3.55f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), Vector3.one);
                        b.Box(Vector3.zero, new Vector3(0.45f, 2.1f, 1.35f), trav);
                    }
                    b.ResetTransform();
                    b.Build("Colosseum92").Spawn("ColosseumMesh", go.transform);
                    break;
                }
                case WonderKind.GothicCathedral:
                    PrimitiveFactory.Create("Nave", PrimitiveType.Cube, go.transform, new Vector3(0f, 2.2f, 0f), new Vector3(3.6f, 4.4f, 6.2f), stone);
                    PrimitiveFactory.Create("SpireL", PrimitiveType.Cylinder, go.transform, new Vector3(-1.3f, 5.0f, 2.4f), new Vector3(0.85f, 3.6f, 0.85f), stone);
                    PrimitiveFactory.Create("SpireR", PrimitiveType.Cylinder, go.transform, new Vector3(1.3f, 5.0f, 2.4f), new Vector3(0.85f, 3.6f, 0.85f), stone);
                    PrimitiveFactory.Create("RoseWin", PrimitiveType.Cylinder, go.transform, new Vector3(0f, 3.2f, 3.15f), new Vector3(1.3f, 0.15f, 1.3f), glass).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    PrimitiveFactory.Create("CrossV", PrimitiveType.Cube, go.transform, new Vector3(0f, 6.4f, 0f), new Vector3(0.2f, 1.4f, 0.2f), gold);
                    PrimitiveFactory.Create("CrossH", PrimitiveType.Cube, go.transform, new Vector3(0f, 6.7f, 0f), new Vector3(0.85f, 0.2f, 0.2f), gold);
                    break;
                case WonderKind.OrbitalElevator:
                {
                    // Stage 92 (report 132410): sleek grounded Orbital Spire Monument (removed ugly giant white laser pillar!)
                    var b = new MeshBuilder();
                    int baseM = b.Col(new Color(0.58f, 0.62f, 0.68f), 0.35f);
                    int spire = b.Col(new Color(0.86f, 0.89f, 0.94f), 0.55f);
                    int accent = b.Col(new Color(0.22f, 0.72f, 0.96f), 0.75f);
                    b.Cylinder(new Vector3(0f, 0.35f, 0f), 3.1f, 2.6f, 0.7f, 12, baseM);
                    b.Cylinder(new Vector3(0f, 3.2f, 0f), 0.75f, 0.18f, 5.4f, 10, spire);
                    b.Cylinder(new Vector3(0f, 2.4f, 0f), 1.65f, 1.65f, 0.22f, 12, accent);
                    b.Build("OrbitalSpire92").Spawn("OrbitalSpireMesh", go.transform);
                    break;
                }
            }
            _visuals[rec.Kind] = go;
        }
    }
}
