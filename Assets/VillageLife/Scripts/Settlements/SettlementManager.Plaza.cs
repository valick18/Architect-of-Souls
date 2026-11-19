using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 24: the village square and clean ground.
    /// The square round the fire grows with the village: 1 trodden earth without grass (from the first people),
    /// 2 stone paving with a dark kerb and stone paths (building or masonry, 7 people), 3 a paved square in rings
    /// with a raised kerb, benches and lanterns (masonry, 14 people), 4 the main square: a patterned pavement, a
    /// stone hearth ring, lanterns, benches and flower beds (masonry, 25 people, 12 buildings).
    /// Stage 25: the paving is no longer a disc round the fire: it covers the whole village, out to the farthest house
    /// or workshop (trodden earth, then cobbles, then paved stone), with a ragged edge; fields, pens, apiaries, the
    /// pasture, cemeteries and water stay unpaved, paths are drawn only outside it. The benches, lanterns and the
    /// pattern stay on the central square round the fire (PlazaRadius, where nothing may be built).
    /// Nothing grows on built ground: trees, bushes and rocks are never left in a house, a field, on the square,
    /// in a cemetery, the pasture or on a deck; a new building site is first cleared by the villagers (felled trees go
    /// to the stock, the building waits until the site is clear).
    /// </summary>
    public sealed partial class SettlementManager
    {
        static readonly float[] PlazaBaseRadius = { 0f, 4.5f, 6f, 7.5f, 9.5f };
        static readonly string[] PlazaNames = { "", "утоптана земля", "вимощена каменем площа", "брукована площа з лавками й ліхтарями", "головна площа з візерунком і квітниками" };
        readonly Dictionary<int, GameObject> _plazaViews = new Dictionary<int, GameObject>();
        readonly Dictionary<int, float> _plazaRadius = new Dictionary<int, float>();
        readonly Dictionary<int, float> _pavedRadius = new Dictionary<int, float>();   // Stage 25

        /// <summary>Stage 25: the paving covers the whole village: out to the farthest house or workshop plus a margin.</summary>
        float PavedRadius(SettlementRuntime rt, int level)
        {
            if (level <= 0) return 0f;
            var s = rt.Data;
            float R = _planet.Data.Radius;
            float r = PlazaBaseRadius[Mathf.Clamp(level, 0, 4)] + 2f;
            foreach (var b in s.Buildings)
            {
                if (b == null || b.Type == BuildingType.Farm || b.Type == BuildingType.Pen || b.Type == BuildingType.Apiary) continue;
                float d = SphericalMath.ArcDistance(b.Position, s.Center, R) + BuildingCatalog.Footprint(b.Type) + 2.5f;
                if (d > r) r = d;
            }
            return Mathf.Min(r, s.Radius * 1.25f);
        }

        /// <summary>Stage 25: ground inside the village that stays unpaved: fields, pens, apiaries, the pasture, cemeteries, water, decks.</summary>
        bool Unpaved(SettlementRuntime rt, Vector3 d)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            if (_planet.Data.IsWater(d) || Walkways.Covers(d, R)) return true;
            foreach (var b in s.Buildings)
            {
                if (b == null) continue;
                if (b.Type == BuildingType.Farm) { if (SphericalMath.ArcDistance(d, b.Position, R) < FieldHalf * 1.45f) return true; continue; }
                if ((b.Type == BuildingType.Pen || b.Type == BuildingType.Apiary) && SphericalMath.ArcDistance(d, b.Position, R) < BuildingCatalog.Footprint(b.Type) + 0.4f) return true;
            }
            for (int k = 0; k < YardCount(s); k++) if (SphericalMath.ArcDistance(d, YardCenter(s, k), R) < CemeteryView.FenceRadius + 0.5f) return true;
            if (s.HasPasture && SphericalMath.ArcDistance(d, s.Pasture, R) < PastureRadiusOf(s) + 0.4f) return true;
            return false;
        }

        /// <summary>Stage 25: true on the village paving (the whole village, not only the square).</summary>
        public bool IsPaved(SettlementRuntime rt, Vector3 d)
        {
            if (rt == null || rt.Data.PlazaLevel <= 0 || !_pavedRadius.TryGetValue(rt.Data.Id, out var pr)) return false;
            return SphericalMath.ArcDistance(d, rt.Data.Center, _planet.Data.Radius) < pr && !Unpaved(rt, d);
        }

        int PlazaLevelFor(SettlementRuntime rt)
        {
            var s = rt.Data;
            int pop = rt.Population;
            if (s.OnWater || pop < 2) return 0;
            bool masonry = TechTree.Has(s, TechId.Masonry), construction = TechTree.Has(s, TechId.Construction);
            int built = 0;
            foreach (var b in s.Buildings) if (b != null && b.Usable && b.Type != BuildingType.Farm) built++;
            if (masonry && pop >= 25 && built >= 12) return 4;
            if (masonry && pop >= 14) return 3;
            if ((construction || masonry) && pop >= 7) return 2;
            return 1;
        }

        /// <summary>Radius of the square: by level, but never under a building.</summary>
        float PlazaRadius(SettlementRuntime rt, int level)
        {
            if (level <= 0) return 0f;
            float R = _planet.Data.Radius;
            float r = PlazaBaseRadius[Mathf.Clamp(level, 0, 4)];
            foreach (var b in rt.Data.Buildings)
            {
                if (b == null) continue;
                float foot = b.Type == BuildingType.Farm ? FieldHalf * 1.42f : BuildingCatalog.Footprint(b.Type);
                r = Mathf.Min(r, SphericalMath.ArcDistance(b.Position, rt.Data.Center, R) - foot - 0.8f);
            }
            return Mathf.Max(3.2f, r);
        }

        /// <summary>No tree may grow here: built ground of the settlement.</summary>
        public bool IsBuiltUp(SettlementRuntime rt, Vector3 d)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            if (Walkways.Covers(d, R)) return true;
            foreach (var b in s.Buildings)
            {
                if (b == null) continue;
                float r = b.Type == BuildingType.Farm ? FieldHalf * 1.42f + 0.6f : BuildingCatalog.Footprint(b.Type) + 0.9f;
                if (SphericalMath.ArcDistance(d, b.Position, R) < r) return true;
            }
            if (s.PlazaLevel > 0 && SphericalMath.ArcDistance(d, s.Center, R) < PlazaRadius(rt, s.PlazaLevel) + 1f) return true;
            if (IsPaved(rt, d)) return true;   // Stage 25: the paved village
            for (int k = 0; k < YardCount(s); k++) if (SphericalMath.ArcDistance(d, YardCenter(s, k), R) < CemeteryView.FenceRadius + 1.2f) return true;
            if (s.HasPasture && SphericalMath.ArcDistance(d, s.Pasture, R) < PastureRadiusOf(s) + 0.5f) return true;
            return false;
        }

        /// <summary>Hourly: built ground is cleared (one or two trees an hour on a building site, the rest at once).</summary>
        void ClearBuiltGround(SettlementRuntime rt)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            foreach (var b in s.Buildings) if (b != null) b.Blockers = 0;
            float plazaR = s.PlazaLevel > 0 ? PlazaRadius(rt, s.PlazaLevel) : 0f;
            var felledFor = new Dictionary<int, int>();
            for (int i = rt.Nodes.Count - 1; i >= 0; i--)
            {
                var n = rt.Nodes[i];
                if (n == null || n.Type == ResourceType.Water || n.Type == ResourceType.Fish) continue;
                BuildingData on = null;
                foreach (var b in s.Buildings)
                {
                    if (b == null) continue;
                    float r = b.Type == BuildingType.Farm ? FieldHalf * 1.3f : BuildingCatalog.Footprint(b.Type) * 0.9f + 0.6f;
                    if (SphericalMath.ArcDistance(n.Position, b.Position, R) < r) { on = b; break; }
                }
                bool square = plazaR > 0f && SphericalMath.ArcDistance(n.Position, s.Center, R) < plazaR + 0.5f
                              || n.Type != ResourceType.Stone && IsPaved(rt, n.Position);   // Stage 25: nothing grows on the paving
                bool deck = Walkways.Covers(n.Position, R);
                if (on == null && !square && !deck) continue;
                if (on == null && n.Type == ResourceType.Stone && !square) continue;
                if (on != null && on.UnderConstruction && on.Level == 0)
                {
                    // a building site: the villagers fell one or two trees an hour; the house waits until it is clear
                    felledFor.TryGetValue(on.Id, out int done);
                    if (done >= 2) { on.Blockers++; continue; }
                    felledFor[on.Id] = done + 1;
                }
                if (n.Type == ResourceType.Wood && !n.Felled) rt.Stock.AddCarry(ResourceType.Wood, Mathf.Min(Mathf.Max(n.Amount, 0f), 6f), -1);
                Vector3 at = n.Position;
                rt.RemoveNode(n);
                ClearSceneryAt(at, 0.9f);
            }
            foreach (var kv in felledFor)
            {
                var b = rt.GetBuilding(kv.Key);
                if (b == null) continue;
                Notifications.Post("«" + s.Name + "»: люди розчищають місце під " + b.Name.ToLower() + (b.Blockers > 0 ? " (ще " + b.Blockers + ")" : " — місце вільне"), b.Position);
            }
        }

        void BuildPlaza(SettlementRuntime rt)
        {
            var s = rt.Data;
            int level = PlazaLevelFor(rt);
            if (_plazaViews.TryGetValue(s.Id, out var old) && old != null) Destroy(old);
            _plazaViews.Remove(s.Id);
            bool grew = level > s.PlazaLevel;
            s.PlazaLevel = level;
            if (level <= 0 || !_roots.TryGetValue(s.Id, out var root) || root == null) { _plazaRadius.Remove(s.Id); _pavedRadius.Remove(s.Id); return; }
            float R = _planet.Data.Radius;
            float radius = PlazaRadius(rt, level);          // the central square (benches, lanterns, no buildings)
            float paved = Mathf.Max(radius + 1f, PavedRadius(rt, level));   // Stage 25: the whole village
            _plazaRadius[s.Id] = radius;
            _pavedRadius[s.Id] = paved;
            // no grass, no bushes, no trees on the paving (rocks of the quarry stay)
            for (int i = rt.Nodes.Count - 1; i >= 0; i--)
            {
                var n = rt.Nodes[i];
                if (n == null || n.Type == ResourceType.Water || n.Type == ResourceType.Fish) continue;
                float dn = SphericalMath.ArcDistance(n.Position, s.Center, R);
                if (dn < radius + 0.6f || n.Type != ResourceType.Stone && IsPaved(rt, n.Position))
                {
                    if (n.Type == ResourceType.Wood && !n.Felled) rt.Stock.AddCarry(ResourceType.Wood, Mathf.Min(Mathf.Max(n.Amount, 0f), 6f), -1);
                    rt.RemoveNode(n);
                }
            }
            var up = s.Center.normalized;
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            ClearSceneryAt(s.Center, radius + 0.4f);
            for (float x = -paved; x <= paved; x += 4.5f)
                for (float y = -paved; y <= paved; y += 4.5f)
                {
                    float rr = Mathf.Sqrt(x * x + y * y);
                    if (rr < radius || rr > paved) continue;
                    Vector3 d = SphericalMath.Rotate(up, (t1 * x + t2 * y) / rr, rr / R);
                    if (IsPaved(rt, d)) ClearSceneryAt(d, 3.2f);
                }
            if (grew && level >= 1)
                Notifications.Post("«" + s.Name + "»: " + (level == 1 ? "землю по всьому селу витоптали" : level == 2 ? "село вимощене бруківкою" : level == 3 ? "весь простір села викладений каменем, на площі лавки й ліхтарі" : "головна площа з візерунком, усе село в камені"), s.Center);

            Color[] palette;
            switch (level)
            {
                case 1: palette = new[] { new Color(0.50f, 0.40f, 0.28f), new Color(0.45f, 0.36f, 0.25f), new Color(0.40f, 0.33f, 0.24f) }; break;
                case 2: palette = new[] { new Color(0.58f, 0.56f, 0.52f), new Color(0.50f, 0.48f, 0.45f), new Color(0.40f, 0.38f, 0.36f) }; break;
                case 3: palette = new[] { new Color(0.66f, 0.63f, 0.58f), new Color(0.55f, 0.53f, 0.49f), new Color(0.38f, 0.36f, 0.34f) }; break;
                default: palette = new[] { new Color(0.72f, 0.68f, 0.60f), new Color(0.55f, 0.36f, 0.28f), new Color(0.36f, 0.35f, 0.34f), new Color(0.60f, 0.58f, 0.54f) }; break;
            }
            const float step = 0.8f;
            int rings = Mathf.Max(3, Mathf.CeilToInt(paved / step));
            int segs = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * paved / 0.9f), 48, 360);
            // a ragged outer edge: the paving does not end in a perfect circle
            var edge = new float[segs];
            for (int j = 0; j < segs; j++)
            {
                float a = j * Mathf.PI * 2f / segs;
                edge[j] = paved * (0.9f + 0.1f * Mathf.PerlinNoise(Mathf.Cos(a) * 2.2f + s.Id * 0.37f, Mathf.Sin(a) * 2.2f + 3.1f));
            }
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var dirs = new List<Vector3>();
            var subs = new List<int>[palette.Length];
            for (int k = 0; k < subs.Length; k++) subs[k] = new List<int>();
            float kerb = level >= 3 ? 0.08f : 0f;
            void AddPoint(float r, float a, float extra)
            {
                Vector3 d = r < 1e-4f ? up : SphericalMath.Rotate(up, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / R);
                _planet.TryGetGround(d, out var g, out _);
                verts.Add(g + d * (0.045f + extra));
                normals.Add(d);
                dirs.Add(d);
            }
            AddPoint(0f, 0f, 0f);
            for (int i = 1; i <= rings; i++)
                for (int j = 0; j < segs; j++)
                    AddPoint(edge[j] * i / rings, j * Mathf.PI * 2f / segs, i == rings ? kerb : 0f);
            int V(int ring, int seg) => ring == 0 ? 0 : 1 + (ring - 1) * segs + ((seg % segs) + segs) % segs;
            for (int i = 0; i < rings; i++)
            {
                for (int j = 0; j < segs; j++)
                {
                    int a0 = V(i, j), a1 = V(i, j + 1), b0 = V(i + 1, j), b1 = V(i + 1, j + 1);
                    Vector3 mid = (dirs[a0] + dirs[a1] + dirs[b0] + dirs[b1]).normalized;
                    if (Unpaved(rt, mid)) continue;   // fields, pens, the pasture, cemeteries, water
                    float rMid = SphericalMath.ArcDistance(mid, s.Center, R);
                    int m = PaveTone(level, i, j, rings, rMid, radius, s.Id);
                    var list = subs[Mathf.Clamp(m, 0, subs.Length - 1)];
                    // both windings: the paving is seen from above whatever the tangent frame
                    if (i == 0) { list.Add(0); list.Add(b1); list.Add(b0); list.Add(0); list.Add(b0); list.Add(b1); continue; }
                    list.Add(a0); list.Add(a1); list.Add(b0);
                    list.Add(a1); list.Add(b1); list.Add(b0);
                    list.Add(a0); list.Add(b0); list.Add(a1);
                    list.Add(a1); list.Add(b0); list.Add(b1);
                }
            }
            var mesh = new Mesh { name = "Plaza_" + s.Id };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.subMeshCount = palette.Length;
            for (int k = 0; k < palette.Length; k++) mesh.SetTriangles(subs[k], k);
            mesh.RecalculateBounds();
            var go = new GameObject("Plaza");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mats = new Material[palette.Length];
            for (int k = 0; k < palette.Length; k++) mats[k] = MaterialFactory.Get(palette[k], level >= 2 ? 0.25f : 0.05f);
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<RoadMeshOwner>().Mesh = mesh;
            _plazaViews[s.Id] = go;
            if (level >= 3) PlazaFurniture(go.transform, up, t1, t2, radius, level);
        }

        static int PaveHash(int a, int b, int c)
        {
            unchecked
            {
                int h = a * 73856093 ^ b * 19349663 ^ c * 83492791;
                h ^= h >> 13;
                h *= 0x5bd1e995;
                return (h ^ (h >> 15)) & 0x7fffffff;
            }
        }

        /// <summary>Stage 25: which stone a piece of the paving gets (index into the palette).</summary>
        static int PaveTone(int level, int ring, int seg, int rings, float r, float square, int seed)
        {
            bool edge = ring >= rings - 1;
            int h = PaveHash(ring, seg, seed);
            switch (level)
            {
                case 1:   // trodden earth in patches, darker at the edge
                    if (edge) return 2;
                    return h % 5 == 0 ? 1 : 0;
                case 2:   // cobbles: three tones mottled, a dark border
                    if (edge) return 2;
                    return h % 7 == 0 ? 2 : h % 3 == 0 ? 1 : 0;
                case 3:   // paved stone: blocks in courses; light and dark rings on the square, a kerb
                    if (edge) return 2;
                    if (r < 1.7f) return 2;                          // a stone ring round the fire
                    if (r < square) return (int)(r / 1.4f) % 2 == 0 ? 0 : 1;
                    return ((ring / 2) + (seg / 3)) % 2 == 0 ? (h % 6 == 0 ? 1 : 0) : (h % 6 == 0 ? 0 : 1);
                default:  // the main square with a sun pattern; the streets of pale and grey stone
                    if (edge) return 2;
                    if (r < 1.7f) return 2;
                    if (r < square)
                    {
                        if (r > square - 2.2f) return (seg / 2) % 2 == 0 ? 1 : 0;   // a border of red and pale stone
                        return ((seg / 5) + ring) % 2 == 0 ? 0 : 1;
                    }
                    if (r < square + 0.8f) return 2;                  // a dark band round the square
                    return ((ring / 2) + (seg / 3)) % 2 == 0 ? (h % 5 == 0 ? 0 : 3) : (h % 5 == 0 ? 3 : 0);
            }
        }

        void PlazaFurniture(Transform parent, Vector3 up, Vector3 t1, Vector3 t2, float radius, int level)
        {
            float R = _planet.Data.Radius;
            var wood = MaterialFactory.Get(new Color(0.45f, 0.31f, 0.2f));
            var iron = MaterialFactory.Get(new Color(0.18f, 0.17f, 0.17f));
            var glow = MaterialFactory.GetLit(new Color(1f, 0.82f, 0.45f), 0.2f, 1.6f);
            var leaf = MaterialFactory.Get(new Color(0.3f, 0.55f, 0.25f));
            var flower = MaterialFactory.Get(new Color(0.92f, 0.4f, 0.55f));
            int lamps = level >= 4 ? 8 : 4;
            for (int i = 0; i < lamps; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / lamps;
                Vector3 tan = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                Vector3 d = SphericalMath.Rotate(up, tan, (radius - 0.5f) / R);
                _planet.TryGetGround(d, out var g, out _);
                var rot = Quaternion.LookRotation(SphericalMath.ProjectTangent(tan, d, t1), d);
                var pole = PrimitiveFactory.Create("LampPost", PrimitiveType.Cylinder, parent, Vector3.zero, new Vector3(0.1f, 1.1f, 0.1f), iron);
                pole.transform.SetPositionAndRotation(g + d * 1.1f, rot);
                var lamp = PrimitiveFactory.Create("Lamp", PrimitiveType.Cube, parent, Vector3.zero, new Vector3(0.28f, 0.34f, 0.28f), glow);
                lamp.transform.SetPositionAndRotation(g + d * 2.35f, rot);
                // a bench between two lamps, facing the fire
                float ab = a + Mathf.PI / lamps;
                Vector3 tb = t1 * Mathf.Cos(ab) + t2 * Mathf.Sin(ab);
                Vector3 db = SphericalMath.Rotate(up, tb, (radius - 0.9f) / R);
                _planet.TryGetGround(db, out var gb, out _);
                var brot = Quaternion.LookRotation(SphericalMath.ProjectTangent(-tb, db, t1), db);
                var seat = PrimitiveFactory.Create("Bench", PrimitiveType.Cube, parent, Vector3.zero, new Vector3(1.4f, 0.1f, 0.45f), wood);
                seat.transform.SetPositionAndRotation(gb + db * 0.45f, brot);
                var back = PrimitiveFactory.Create("BenchBack", PrimitiveType.Cube, parent, Vector3.zero, new Vector3(1.4f, 0.45f, 0.08f), wood);
                back.transform.SetPositionAndRotation(gb + db * 0.72f - (brot * Vector3.forward) * 0.2f, brot);
                if (level >= 4)
                {
                    // flower beds between the benches and the lamps
                    float af = a + Mathf.PI / lamps * 0.5f;
                    Vector3 df = SphericalMath.Rotate(up, t1 * Mathf.Cos(af) + t2 * Mathf.Sin(af), (radius - 1.3f) / R);
                    _planet.TryGetGround(df, out var gf, out _);
                    var bed = PrimitiveFactory.Create("FlowerBed", PrimitiveType.Sphere, parent, Vector3.zero, new Vector3(0.9f, 0.35f, 0.9f), leaf);
                    bed.transform.SetPositionAndRotation(gf + df * 0.12f, Quaternion.LookRotation(t1, df));
                    var bloom = PrimitiveFactory.Create("Flowers", PrimitiveType.Sphere, parent, Vector3.zero, new Vector3(0.55f, 0.22f, 0.55f), flower);
                    bloom.transform.SetPositionAndRotation(gf + df * 0.3f, Quaternion.LookRotation(t1, df));
                }
            }
        }
    }
}
