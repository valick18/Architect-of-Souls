using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Settlements;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 18: the plants of a field. Rows of the chosen crop, each plant at the field's growth stage: bare
    /// furrows while it is ploughed, seeds, sprouts, young plants, ripening and ready crops (golden wheat, rice in
    /// the paddy, potato flowers, carrot tops, cabbage heads, beet, onions, a meadow of flowers), stubble after
    /// the harvest. Harvested units remove plants row by row. Colours fade in autumn, nothing green in winter.
    /// </summary>
    public sealed class FieldView : MonoBehaviour
    {
        BuildingData _b;
        int _crop = -99, _stage = -1, _shownTier = -1, _shownSeason76 = -1;
        float _timer;
        GameObject _batchedGo;
        Mesh _batchedMesh;
        static AssetMesh _winterFurrowMesh76, _springFurrowMesh76;

        static AssetMesh WinterFurrowMesh76()
        {
            if (_winterFurrowMesh76 != null && _winterFurrowMesh76.Mesh != null) return _winterFurrowMesh76;
            var mb = new MeshBuilder();
            int frost = mb.Col(new Color(0.84f, 0.88f, 0.93f), 0.12f);
            int frozenSoil = mb.Col(new Color(0.42f, 0.40f, 0.39f), 0.08f);
            for (int r = 0; r < 6; r++)
            {
                float z = -1.65f + r * 0.66f;
                mb.Box(new Vector3(0f, 0.03f, z), new Vector3(3.7f, 0.055f, 0.36f), frozenSoil);
                mb.Box(new Vector3(0f, 0.062f, z), new Vector3(3.55f, 0.03f, 0.24f), frost);
            }
            _winterFurrowMesh76 = mb.Build("WinterDormantField76");
            return _winterFurrowMesh76;
        }

        static AssetMesh SpringFurrowMesh76()
        {
            if (_springFurrowMesh76 != null && _springFurrowMesh76.Mesh != null) return _springFurrowMesh76;
            var mb = new MeshBuilder();
            int richSoil = mb.Col(new Color(0.28f, 0.19f, 0.12f), 0.10f);
            int ridge = mb.Col(new Color(0.35f, 0.24f, 0.15f), 0.12f);
            for (int r = 0; r < 7; r++)
            {
                float z = -1.72f + r * 0.57f;
                mb.Box(new Vector3(0f, 0.035f, z), new Vector3(3.75f, 0.07f, 0.30f), richSoil);
                mb.Box(new Vector3(0f, 0.07f, z), new Vector3(3.65f, 0.025f, 0.14f), ridge);
            }
            _springFurrowMesh76 = mb.Build("SpringPloughedField76");
            return _springFurrowMesh76;
        }

        public void Init(BuildingData b) { _b = b; }

        void OnDestroy() { ClearBatch(); }

        void ClearBatch()
        {
            if (_batchedGo != null) { Destroy(_batchedGo); _batchedGo = null; }
            if (_batchedMesh != null) { Destroy(_batchedMesh); _batchedMesh = null; }
        }

        void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f || _b == null) return;
            _timer = 0.6f;
            int crop = _b.Crop, stage = _b.CropStage;
            int season = GameRoot.Instance != null && GameRoot.Instance.Clock != null ? (int)GameRoot.Instance.Clock.State.Season : 1;
            int tier = 4;
            if (stage == 5 && crop != (int)CropKind.Flowers)
            {
                var rt = GameRoot.Instance != null && GameRoot.Instance.SettlementSystem != null ? GameRoot.Instance.SettlementSystem.GetRuntime(_b.SettlementId) : null;
                var n = rt != null ? rt.GetNode(_b.NodeId) : null;
                float k = n != null && n.MaxAmount > 0f ? Mathf.Clamp01(n.Amount / n.MaxAmount) : 1f;
                tier = Mathf.Clamp(Mathf.CeilToInt(k * 4f), 0, 4);
            }
            if (crop != _crop || stage != _stage || tier != _shownTier || season != _shownSeason76) Rebuild(crop, stage, tier, season);
        }

        void Rebuild(int crop, int stage, int tier, int season)
        {
            _crop = crop; _stage = stage; _shownTier = tier; _shownSeason76 = season;
            ClearBatch();
            if (crop < 0) return;

            // Stage 76A: Distinct Winter dormant snow-dusted furrows (zero green plants)
            if (season == (int)Season.Winter)
            {
                _batchedGo = WinterFurrowMesh76().Spawn("WinterField76", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
                return;
            }
            // Stage 76A: Freshly ploughed moist dark soil furrows in Spring stage 0
            if (stage == 0)
            {
                _batchedGo = SpringFurrowMesh76().Spawn("SpringField76", transform, Vector3.zero, Quaternion.identity, Vector3.one, false);
                return;
            }
            if (tier <= 0) return;
            var kind = (CropKind)Mathf.Clamp(crop, 0, CropInfo.Count - 1);

            // Stage 74 optimization: combine all 49-56 plants of the field into ONE single batched Mesh (1 GameObject instead of 56!)
            var matMap = new Dictionary<Material, List<CombineInstance>>();
            var matOrder = new List<Material>();
            void AddPart(AssetMesh am, Vector3 pos, Quaternion rot, Vector3 scale)
            {
                if (am == null || am.Mesh == null || am.Materials == null) return;
                var mtx = Matrix4x4.TRS(pos, rot, scale);
                int subCount = Mathf.Min(am.Mesh.subMeshCount, am.Materials.Length);
                for (int si = 0; si < subCount; si++)
                {
                    var mat = am.Materials[si];
                    if (mat == null) continue;
                    if (!matMap.TryGetValue(mat, out var list))
                    {
                        list = new List<CombineInstance>(32);
                        matMap[mat] = list;
                        matOrder.Add(mat);
                    }
                    list.Add(new CombineInstance { mesh = am.Mesh, subMeshIndex = si, transform = mtx });
                }
            }

            if (stage >= 6)
            {
                var stub = CropPlantOrNull(CropKind.Wheat, 2, 0);
                for (int i = 0; i < 16 && stub != null; i++)
                    AddPart(stub, Pos(i, 16), Quaternion.Euler(0f, i * 37f, 0f), new Vector3(1.15f, 0.35f, 1.15f));
            }
            else
            {
                int s = Mathf.Clamp(stage, 1, 5);
                int rows = 7, perRow = kind == CropKind.Cabbage ? 6 : kind == CropKind.Wheat || kind == CropKind.Rice || kind == CropKind.Flowers ? 8 : 7;
                int total = rows * perRow;
                int limit = Mathf.CeilToInt(total * (tier / 4f));
                int count = 0;
                for (int r = 0; r < rows && count < limit; r++)
                    for (int i = 0; i < perRow && count < limit; i++, count++)
                    {
                        var mesh = CropPlantOrNull(kind, s, (r + i) % 3);
                        if (mesh == null) continue;
                        float x = -3.22f + i * (6.44f / (perRow - 1));
                        float z = -3.18f + r * (6.36f / (rows - 1));
                        float y = kind == CropKind.Rice ? 0.26f : 0.22f;
                        float sc = (kind == CropKind.Rice ? 1.52f : 1.18f) + ((i + r) % 4) * 0.06f;
                        AddPart(mesh, new Vector3(x + Mathf.Sin(i * 7.1f + r) * 0.09f, y, z + Mathf.Cos(r * 5.3f + i) * 0.06f),
                            Quaternion.Euler(0f, (i * 53 + r * 17) % 360, 0f), Vector3.one * sc);
                    }
            }

            if (matOrder.Count == 0) return;
            var subMeshes = new List<CombineInstance>(matOrder.Count);
            var tempMeshes = new List<Mesh>(matOrder.Count);
            for (int mi = 0; mi < matOrder.Count; mi++)
            {
                var sub = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                sub.CombineMeshes(matMap[matOrder[mi]].ToArray(), true, true);
                tempMeshes.Add(sub);
                subMeshes.Add(new CombineInstance { mesh = sub, subMeshIndex = 0, transform = Matrix4x4.identity });
            }
            _batchedMesh = new Mesh { name = "BatchedField74", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            _batchedMesh.CombineMeshes(subMeshes.ToArray(), false, false);
            _batchedMesh.RecalculateBounds();
            for (int mi = 0; mi < tempMeshes.Count; mi++) Destroy(tempMeshes[mi]);

            _batchedGo = new GameObject("CropsBatched");
            _batchedGo.transform.SetParent(transform, false);
            _batchedGo.AddComponent<MeshFilter>().sharedMesh = _batchedMesh;
            var mr = _batchedGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = matOrder.ToArray();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static AssetMesh CropPlantOrNull(CropKind c, int stage, int v)
        {
            try { return AssetLibrary.CropPlant(c, stage, v); } catch { return null; }
        }

        static Vector3 Pos(int i, int n) => new Vector3(-3.2f + (i % 6) * 1.28f, 0.16f, -3f + (i / 6) * 2f);
    }

    /// <summary>
    /// Stage 18: life of the food workshops: windmill sails turn while it grinds, bakery and smokehouse chimneys
    /// smoke while they work, and bees fly out of the apiary's hives to the flower fields and back.
    /// </summary>
    public sealed class WorkshopFx : MonoBehaviour
    {
        BuildingData _b;
        Transform _sails;
        float _spin, _smokeTimer, _beeTimer;
        Vector3 _chimney;
        readonly List<Bee> _bees = new List<Bee>();
        static Material _beeMat;

        sealed class Bee
        {
            public Transform T;
            public Vector3 Home, Target;
            public float T01, Speed, Phase;
            public bool Out;
        }

        public void Init(BuildingData b, Transform model)
        {
            _b = b;
            switch (b.Type)
            {
                case BuildingType.Windmill:
                    _sails = AssetLibrary.WindmillSails().Spawn("Sails", model, new Vector3(0f, 5.2f, 1.75f), Quaternion.identity, Vector3.one).transform;
                    break;
                case BuildingType.Watermill:   // Stage 21: the wheel at the side turns with the water
                    _sails = AssetLibrary.WaterWheel().Spawn("Wheel", model, new Vector3(2.55f, 1.3f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one).transform;
                    break;
                case BuildingType.Bakery: _chimney = new Vector3(1.4f, 4.6f, -0.6f); break;
                case BuildingType.Smokehouse: _chimney = new Vector3(0f, 3.4f, 0f); break;
                case BuildingType.Dairy: _chimney = Vector3.zero; break;
            }
        }

        void Update()
        {
            if (_b == null) return;
            if (WindSway.CameraTransform != null && (WindSway.CameraTransform.position - transform.position).sqrMagnitude > 140f * 140f) return;
            float dt = Time.deltaTime;
            bool working = _b.Producing && _b.Usable && !_b.Burned && !_b.UnderConstruction;
            if (_sails != null)
            {
                // Fix pack: the sails (the water wheel) are fitted only on the finished building, never over a bare
                // foundation while the tower is still being laid
                bool fitted = !_b.UnderConstruction;
                if (_sails.gameObject.activeSelf != fitted) _sails.gameObject.SetActive(fitted);
                _spin = Mathf.MoveTowards(_spin, working ? 70f : 6f, dt * 25f);
                _sails.Rotate(0f, 0f, _spin * dt, Space.Self);
            }
            if (_chimney != Vector3.zero && working)
            {
                _smokeTimer -= dt;
                if (_smokeTimer <= 0f)
                {
                    _smokeTimer = 0.7f;
                    GestureFx.Dust(transform.TransformPoint(_chimney), transform.up);
                }
            }
            if (_b.Type == BuildingType.Apiary) UpdateBees(dt, working);
        }

        void UpdateBees(float dt, bool working)
        {
            if (_beeMat == null) _beeMat = MaterialFactory.GetLit(new Color(0.95f, 0.75f, 0.15f), 0.2f, 1.5f);
            int want = working ? 14 : 3;
            _beeTimer -= dt;
            if (_bees.Count < want && _beeTimer <= 0f)
            {
                _beeTimer = 0.3f;
                var t = PrimitiveFactory.Create("Bee", PrimitiveType.Sphere, transform, Vector3.zero, new Vector3(0.09f, 0.07f, 0.13f), _beeMat).transform;
                var mr = t.GetComponent<MeshRenderer>();
                if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var home = AssetLibrary.HivePos(_bees.Count % 6) + new Vector3(0f, 0.6f, 0.35f);
                _bees.Add(new Bee { T = t, Home = home, Target = FlowerTarget(), T01 = Random.value, Speed = 0.25f + Random.value * 0.2f, Phase = Random.value * 10f, Out = true });
            }
            for (int i = 0; i < _bees.Count; i++)
            {
                var b = _bees[i];
                if (b.T == null) continue;
                b.T01 += dt * b.Speed * (b.Out ? 1f : 1.2f);
                if (b.T01 >= 1f) { b.T01 = 0f; b.Out = !b.Out; if (b.Out) b.Target = FlowerTarget(); }
                Vector3 a = b.Out ? b.Home : b.Target, c = b.Out ? b.Target : b.Home;
                Vector3 p = Vector3.Lerp(a, c, Mathf.SmoothStep(0f, 1f, b.T01));
                p += new Vector3(Mathf.Sin(Time.time * 9f + b.Phase) * 0.25f, Mathf.Sin(b.T01 * Mathf.PI) * 1.6f + Mathf.Sin(Time.time * 13f + b.Phase) * 0.12f, Mathf.Cos(Time.time * 7f + b.Phase) * 0.25f);
                Vector3 prev = b.T.localPosition;
                b.T.localPosition = p;
                if ((p - prev).sqrMagnitude > 1e-6f) b.T.localRotation = Quaternion.LookRotation(p - prev, Vector3.up);
            }
            if (!working && _bees.Count > want)
            {
                var last = _bees[_bees.Count - 1];
                if (last.T != null) Destroy(last.T.gameObject);
                _bees.RemoveAt(_bees.Count - 1);
            }
        }

        /// <summary>A flower field of the village within reach (local space), or a spot in the meadow around the apiary.</summary>
        Vector3 FlowerTarget()
        {
            var root = GameRoot.Instance;
            var s = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(_b.SettlementId) : null;
            if (s != null && root.World != null)
            {
                var options = new List<Vector3>();
                foreach (var f in s.Buildings)
                    if (f != null && f.Type == BuildingType.Farm && f.Crop == (int)CropKind.Flowers && f.CropStage >= 3)
                    {
                        root.World.TryGetGround(f.Position, out var g, out _);
                        Vector3 local = transform.InverseTransformPoint(g);
                        if (local.magnitude < 45f) options.Add(local + new Vector3(Random.Range(-3f, 3f), 0.6f, Random.Range(-3f, 3f)));
                    }
                if (options.Count > 0) return options[Random.Range(0, options.Count)];
            }
            float a = Random.value * Mathf.PI * 2f, r = Random.Range(4f, 10f);
            return new Vector3(Mathf.Cos(a) * r, 0.5f, Mathf.Sin(a) * r);
        }
    }

    /// <summary>
    /// Stage 18: the storehouse shows what it holds. Fix pack: everything lies ON the store, in its own place, and the
    /// number of things follows the stock: food on the shelves along the back wall (and, when they are full, in the
    /// middle of the floor; fix pack 3: never on the porch, which is outside), one stack per few units, kinds side by side in catalogue order; firewood as a neat stack of parallel
    /// logs on the left of the floor (one log per 3 units); stone as dressed blocks on the right (one block per 3).
    /// Things appear where they belong when goods are delivered and disappear when they are taken. Nothing is shown
    /// while the store is being built, and with several stores only the first one shows the common stock.
    /// </summary>
    public sealed class StoreGoodsView : MonoBehaviour
    {
        SettlementData _s;
        BuildingData _b;
        float _timer;
        readonly List<GameObject>[] _props = new List<GameObject>[FoodInfo.Count];
        readonly List<GameObject> _logs = new List<GameObject>();
        readonly List<GameObject> _stones = new List<GameObject>();
        public const float UnitsPerStack = 6f;
        public const float WoodPerLog = 3f, StonePerBlock = 3f;
        const float Floor = 0.85f;   // top of the store deck (model space)
        const int LogsPerLayer = 4, LogLayers = 4;
        const int StoneCols = 4, StoneRows = 5, StoneLayers = 3;
        static readonly List<Vector3> FoodSlots = BuildFoodSlots();

        public void Init(SettlementData s) => Init(s, null);

        public void Init(SettlementData s, BuildingData b)
        {
            _s = s;
            _b = b;
            _timer = 0f;
        }

        /// <summary>8 places on each of the 3 shelf levels (floor, two boards) along the back wall, then 8 in the middle of the floor.</summary>
        static List<Vector3> BuildFoodSlots()
        {
            var l = new List<Vector3>();
            float[] levels = { Floor + 0.01f, 1.445f, 2.045f };
            foreach (float y in levels)
                for (int bay = 0; bay < 4; bay++)
                    for (int j = 0; j < 2; j++)
                        l.Add(new Vector3(-1.85f + bay * 0.925f + 0.23f + j * 0.46f, y, -1.15f));
            // Fix pack 3: no porch places (in front of the posts, i.e. outside on the street); instead the free middle of the
            // floor between the woodpile (left) and the stone blocks (right), well behind the front posts (z = 1.05)
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 2; col++)
                    l.Add(new Vector3(-0.24f + col * 0.48f, Floor + 0.01f, -0.62f + row * 0.44f));
            return l;
        }

        void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f || _s == null) return;
            _timer = 1f;
            bool show = _b == null || (!_b.UnderConstruction && !_b.Burned && IsMainStore());
            RefreshFood(show);
            RefreshWood(show);
            RefreshStone(show);
        }

        bool IsMainStore()
        {
            foreach (var o in _s.Buildings)
                if (o != null && o.Type == BuildingType.Storehouse && o.Usable && !o.Burned) return o == _b;
            return false;
        }

        void RefreshFood(bool show)
        {
            int kinds = FoodInfo.Count;
            var want = new int[kinds];
            int total = 0, present = 0;
            for (int i = 0; i < kinds; i++)
            {
                float have = show ? _s.Stock.GetFood((FoodKind)i) : 0f;
                want[i] = have < 1f ? 0 : Mathf.Clamp(Mathf.CeilToInt(have / UnitsPerStack), 1, 6);
                total += want[i];
                if (want[i] > 0) present++;
            }
            int slots = FoodSlots.Count;
            if (total > slots)
            {
                // more stacks than places: every kind keeps one stack, the rest shrink in proportion
                float k = (slots - present) / (float)Mathf.Max(1, total - present);
                for (int i = 0; i < kinds; i++) if (want[i] > 0) want[i] = 1 + Mathf.FloorToInt((want[i] - 1) * Mathf.Max(0f, k));
            }
            int slot = 0;
            for (int i = 0; i < kinds; i++)
            {
                if (_props[i] == null) _props[i] = new List<GameObject>();
                var list = _props[i];
                int n = want[i];
                while (list.Count < n)
                    list.Add(AssetLibrary.FoodProp((FoodKind)i).Spawn("Food_" + (FoodKind)i, transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.9f, false));
                for (int k = 0; k < list.Count; k++)
                {
                    if (list[k] == null) continue;
                    bool on = k < n && slot < slots;
                    if (on)
                    {
                        list[k].transform.localPosition = FoodSlots[slot++];
                        list[k].transform.localRotation = Quaternion.Euler(0f, ((i + k) & 1) * 180f, 0f);
                    }
                    if (list[k].activeSelf != on) list[k].SetActive(on);
                }
            }
        }

        void RefreshWood(bool show)
        {
            float wood = show ? _s.Stock.Wood : 0f;
            int n = wood < 1f ? 0 : Mathf.Clamp(Mathf.CeilToInt(wood / WoodPerLog), 1, LogsPerLayer * LogLayers);
            if (n > _logs.Count)
            {
                var mesh = AssetLibrary.LogPiece();
                while (_logs.Count < n)
                {
                    int k = _logs.Count, layer = k / LogsPerLayer, col = k % LogsPerLayer;
                    var p = new Vector3(-1.7f + col * 0.34f, Floor + 0.16f + layer * 0.3f, 0.05f);   // parallel, along the depth
                    _logs.Add(mesh.Spawn("StoreLog", transform, p, Quaternion.Euler(0f, 90f, 0f), Vector3.one, false));
                }
            }
            for (int k = 0; k < _logs.Count; k++) if (_logs[k] != null && _logs[k].activeSelf != (k < n)) _logs[k].SetActive(k < n);
        }

        void RefreshStone(bool show)
        {
            float stone = show ? _s.Stock.Stone : 0f;
            int per = StoneCols * StoneRows;
            int n = stone < 1f ? 0 : Mathf.Clamp(Mathf.CeilToInt(stone / StonePerBlock), 1, per * StoneLayers);
            if (n > _stones.Count)
            {
                var mesh = AssetLibrary.StoneBlock();
                while (_stones.Count < n)
                {
                    int k = _stones.Count, layer = k / per, rem = k % per, col = rem % StoneCols, row = rem / StoneCols;
                    var p = new Vector3(0.65f + col * 0.36f, Floor + 0.14f + layer * 0.29f, -0.6f + row * 0.36f);
                    _stones.Add(mesh.Spawn("StoreStone", transform, p, Quaternion.identity, Vector3.one, false));
                }
            }
            for (int k = 0; k < _stones.Count; k++) if (_stones[k] != null && _stones[k].activeSelf != (k < n)) _stones[k].SetActive(k < n);
        }
    }

    /// <summary>
    /// Stage 18: wild birds. Now and then a small flock (sparrows, crows, white storks, gulls by the water) flies
    /// over the village near the camera, flapping and gliding, changing course; some birds land on a roof, a tree
    /// or the ground for a while and fly off again. At most two flocks at once, nothing when the camera is far.
    /// </summary>
    public sealed class BirdSystem : MonoBehaviour
    {
        sealed class Bird
        {
            public Transform T, WingL, WingR;
            public Vector3 Pos, Vel, Land;
            public float Flap, LandTimer, Size;
            public bool Glider, Landed, Landing;
        }

        sealed class Flock { public List<Bird> Birds = new List<Bird>(); public float Life; }

        readonly List<Flock> _flocks = new List<Flock>();
        float _next = 8f;

        void Update()
        {
            float dt = Time.deltaTime;
            var root = GameRoot.Instance;
            if (root == null || root.World == null || root.CameraRig == null || root.Clock == null || root.Clock.State.IsPaused) { Step(dt * 0f); return; }
            _next -= dt;
            if (_next <= 0f)
            {
                _next = Random.Range(18f, 45f);
                if (_flocks.Count < 2) Spawn(root);
            }
            Step(dt);
        }

        void Spawn(GameRoot root)
        {
            if (VillageLife.Rocketry.MultiPlanetManager90.Instance != null && !VillageLife.Rocketry.MultiPlanetManager90.Instance.CanSpawnBirds90())
                return;
            var planet = root.World;
            Vector3 focus = root.CameraRig.FocusDirection;
            var near = root.SettlementSystem != null ? root.SettlementSystem.NearestSettlement(focus, 120f) : null;
            if (near == null) return;
            planet.TryGetGround(near.Center, out var center, out _);
            Vector3 up = near.Center.normalized;
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            float a = Random.value * Mathf.PI * 2f;
            Vector3 dir = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
            bool water = ShoreUtil.NearestWater(planet.Data, near.Center, 40f, out _, out _);
            int kind = water && Random.value < 0.4f ? 3 : Random.Range(0, 3);   // 0 sparrow, 1 crow, 2 stork, 3 gull
            int count = kind == 2 ? Random.Range(1, 4) : kind == 1 ? Random.Range(2, 6) : Random.Range(3, 8);
            var flock = new Flock { Life = 70f };
            Vector3 start = center - dir * 70f + up * Random.Range(26f, 38f);
            for (int i = 0; i < count; i++) flock.Birds.Add(MakeBird(kind, start + (t1 * Random.Range(-3f, 3f) + t2 * Random.Range(-3f, 3f) + up * Random.Range(-1f, 1f)), dir * (kind == 2 ? 6f : 9f)));
            _flocks.Add(flock);
        }

        Bird MakeBird(int kind, Vector3 pos, Vector3 vel)
        {
            Color body = kind == 0 ? new Color(0.55f, 0.42f, 0.3f) : kind == 1 ? new Color(0.1f, 0.1f, 0.12f) : new Color(0.95f, 0.95f, 0.93f);
            Color wing = kind == 2 ? new Color(0.12f, 0.12f, 0.12f) : kind == 3 ? new Color(0.75f, 0.78f, 0.82f) : body * 0.85f;
            float size = kind == 0 ? 0.35f : kind == 1 ? 0.6f : kind == 2 ? 1.1f : 0.75f;
            var go = new GameObject("Bird");
            go.transform.SetParent(transform, false);
            var bm = MaterialFactory.Get(body);
            var wm = MaterialFactory.Get(wing);
            Part(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0f, 0f), new Vector3(0.35f, 0.3f, 0.9f) * size, bm);
            Part(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.1f, 0.42f) * size, Vector3.one * 0.28f * size, bm);
            Part(go.transform, PrimitiveType.Cube, new Vector3(0f, 0.08f, 0.62f) * size, new Vector3(0.06f, 0.05f, kind == 2 ? 0.4f : 0.16f) * size, MaterialFactory.Get(kind == 2 ? new Color(0.9f, 0.3f, 0.15f) : new Color(0.9f, 0.7f, 0.2f)));
            Part(go.transform, PrimitiveType.Cube, new Vector3(0f, 0f, -0.5f) * size, new Vector3(0.3f, 0.03f, 0.3f) * size, wm);
            var wl = new GameObject("WingL").transform; wl.SetParent(go.transform, false);
            var wr = new GameObject("WingR").transform; wr.SetParent(go.transform, false);
            Part(wl, PrimitiveType.Cube, new Vector3(-0.45f, 0f, 0f) * size, new Vector3(0.9f, 0.03f, 0.4f) * size, wm);
            Part(wr, PrimitiveType.Cube, new Vector3(0.45f, 0f, 0f) * size, new Vector3(0.9f, 0.03f, 0.4f) * size, wm);
            go.transform.position = pos;
            return new Bird { T = go.transform, WingL = wl, WingR = wr, Pos = pos, Vel = vel, Flap = Random.value * 6f, Size = size, Glider = kind >= 2 };
        }

        static void Part(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Material m)
        {
            var p = PrimitiveFactory.Create("Part", t, parent, pos, scale, m);
            var mr = p.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Step(float dt)
        {
            var planet = Planet.Instance;
            if (planet == null || dt <= 0f) return;
            for (int f = _flocks.Count - 1; f >= 0; f--)
            {
                var flock = _flocks[f];
                flock.Life -= dt;
                bool alive = false;
                Vector3 centre = Vector3.zero;
                foreach (var b in flock.Birds) centre += b.Pos;
                centre /= Mathf.Max(1, flock.Birds.Count);
                foreach (var b in flock.Birds)
                {
                    if (b.T == null) continue;
                    alive = true;
                    Vector3 up = (b.Pos - planet.Center).normalized;
                    if (b.Landed)
                    {
                        b.LandTimer -= dt;
                        b.WingL.localRotation = b.WingR.localRotation = Quaternion.identity;
                        if (b.LandTimer <= 0f) { b.Landed = false; b.Vel = (b.Vel.sqrMagnitude > 0.1f ? b.Vel.normalized : Vector3.Cross(up, Vector3.right)) * 7f + up * 4f; }
                        continue;
                    }
                    if (b.Landing)
                    {
                        Vector3 to = b.Land - b.Pos;
                        b.Vel = Vector3.Lerp(b.Vel, to.normalized * Mathf.Min(6f, to.magnitude * 2f), dt * 2f);
                        if (to.magnitude < 0.3f) { b.Landing = false; b.Landed = true; b.LandTimer = Random.Range(4f, 12f); b.Pos = b.Land; }
                    }
                    else
                    {
                        // Stage 81: fly high over mountains (look ahead + strong climb + hard floor clamp so birds NEVER clip mountain textures!)
                        b.Vel += (centre - b.Pos) * 0.05f * dt;
                        b.Vel = Quaternion.AngleAxis(Mathf.Sin(Time.time * 0.3f + b.Flap) * 25f * dt, up) * b.Vel;
                        Vector3 g = planet.ApproxSurfacePoint(up);
                        Vector3 aheadUp = (b.Pos + b.Vel * 1.1f - planet.Center).normalized;
                        Vector3 gAhead = planet.ApproxSurfacePoint(aheadUp);
                        float hNow = Vector3.Dot(b.Pos - g, up);
                        float hAhead = Vector3.Dot(b.Pos - gAhead, aheadUp);
                        float hEff = Mathf.Min(hNow, hAhead);
                        float targetAlt = b.Glider ? 32f : 26f;
                        float climb = Mathf.Clamp(targetAlt - hEff, -5f, 16f);
                        b.Vel += up * (climb * (hEff < 12f ? 1.8f : 0.55f) * dt);
                        b.Vel -= up * Vector3.Dot(b.Vel, up) * 0.35f * dt;
                        if (hNow < 7.5f) b.Pos = g + up * 7.5f;
                        if (flock.Life < 45f && flock.Life > 20f && !b.Glider && Random.value < dt * 0.04f)
                        {
                            b.Land = g + up * 0.15f;
                            b.Landing = true;
                        }
                    }
                    b.Pos += b.Vel * dt;
                    b.T.position = b.Pos;
                    if (b.Vel.sqrMagnitude > 0.01f) b.T.rotation = Quaternion.LookRotation(b.Vel, up);
                    b.Flap += dt * (b.Glider ? 5f : 14f);
                    float glide = b.Glider ? Mathf.Max(0f, Mathf.Sin(b.Flap * 0.3f)) : 1f;
                    float ang = Mathf.Sin(b.Flap) * 45f * glide;
                    b.WingL.localRotation = Quaternion.Euler(0f, 0f, ang);
                    b.WingR.localRotation = Quaternion.Euler(0f, 0f, -ang);
                }
                if (!alive || flock.Life <= 0f)
                {
                    foreach (var b in flock.Birds) if (b.T != null) Destroy(b.T.gameObject);
                    _flocks.RemoveAt(f);
                }
            }
        }
    }
}
