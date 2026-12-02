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
        readonly Dictionary<int, int> _groundSig = new Dictionary<int, int>();   // fix pack: when the grass was last cleared
        readonly HashSet<int> _groundRegrow = new HashSet<int>();   // Fix pack 3: the paving shrank: grass may grow back there
        readonly HashSet<int> _sceneryCleared44 = new HashSet<int>();   // Stage 44: decorative trees/bushes cleared per building id

        static readonly float[] PlazaBaseRadius = { 0f, 4.5f, 6f, 7.5f, 9.5f };
        static readonly string[] PlazaNames = { "", "утоптана земля", "вимощена каменем площа", "брукована площа з лавками й ліхтарями", "головна площа з візерунком і квітниками" };
        readonly Dictionary<int, GameObject> _plazaViews = new Dictionary<int, GameObject>();
        readonly Dictionary<int, float> _plazaRadius = new Dictionary<int, float>();
        readonly Dictionary<int, float> _pavedRadius = new Dictionary<int, float>();   // Stage 25

        /// <summary>Paving stays on the central square only; footpaths & streets connect the rest of the village.</summary>
        float PavedRadius(SettlementRuntime rt, int level) => PlazaRadius(rt, level);

        /// <summary>Stage 25: ground inside the village that stays unpaved: fields, pens, apiaries, the pasture, cemeteries, water, decks.</summary>
        bool Unpaved(SettlementRuntime rt, Vector3 d)
        {
            var s = rt.Data;
            float R = _planet.Data.Radius;
            if (_planet.Data.IsWater(d) || Walkways.Covers(d, R)) return true;
            foreach (var b in s.Buildings)
            {
                if (b == null || (b.Type != BuildingType.Farm && b.Type != BuildingType.Pen && b.Type != BuildingType.Apiary && b.Type != BuildingType.Garden)) continue;   // Stage 30: the garden stays earth
                // Fix pack: the hole in the paving follows the real outline of the field / pen (it was a wide circle that
                // left a ring of bare green ground round every field inside the village)
                if (_buildingViews.TryGetValue(b.Id, out var view) && view != null)
                {
                    BuildingView.FoundationOf(b.Type, Mathf.Max(1, b.Level), out float hx, out float hz, out bool round, out _);
                    Vector3 local = view.transform.InverseTransformPoint(_planet.Center + d.normalized * R);
                    const float edge = 0.35f;   // the earth bank of the field
                    if (round ? new Vector2(local.x, local.z).magnitude < hx + edge : Mathf.Abs(local.x) < hx + edge && Mathf.Abs(local.z) < hz + edge) return true;
                    continue;
                }
                if (b.Type == BuildingType.Farm) { if (SphericalMath.ArcDistance(d, b.Position, R) < FieldHalf * 1.45f) return true; continue; }
                if (SphericalMath.ArcDistance(d, b.Position, R) < BuildingCatalog.Footprint(b.Type) + 0.4f) return true;
            }
            for (int k = 0; k < YardCount(s); k++) if (SphericalMath.ArcDistance(d, YardCenter(s, k), R) < YardRadius(s, k) + 0.5f) return true;
            if (s.HasPasture && SphericalMath.ArcDistance(d, s.Pasture, R) < PastureRadiusOf(s) + 0.4f) return true;
            return false;
        }

        /// <summary>Stage 25: true on the village paving (the whole village, not only the square).</summary>
        public bool IsPaved(SettlementRuntime rt, Vector3 d)
        {
            if (rt == null || rt.Data.PlazaLevel <= 0 || !_pavedRadius.TryGetValue(rt.Data.Id, out var pr)) return false;
            return SphericalMath.ArcDistance(d, rt.Data.Center, _planet.Data.Radius) < pr && !Unpaved(rt, d);
        }

        /// <summary>Fix pack 3: people (and buildings) a village may lose below a level's line before the square goes back.</summary>
        const int PlazaShrinkMargin = 2;

        /// <summary>
        /// The level of the square and the paving. Fix pack 3: it also goes back down when the village shrinks (the road
        /// signature includes it, so the paving is rebuilt in either direction), with a small hysteresis so it does not
        /// flicker at a boundary: a lower level only when the village is PlazaShrinkMargin people / buildings below the line.
        /// </summary>
        int PlazaLevelFor(SettlementRuntime rt)
        {
            // Stage 30 (task part 6): the square and the paving are what people built. They no longer go back down when the
            // village loses people (fix pack 3 did that, so the stones "vanished" with every death). Decay of a dying village,
            // if it ever comes, must be a mechanic of its own. Only an erased settlement loses its ground (DoErase).
            if (rt.Data.OnWater || rt.Data.Erased) return 0;
            return Mathf.Max(rt.Data.PlazaLevel, PlazaLevelAt(rt, 0));
        }

        /// <summary>The level by the thresholds; margin is added to the people and building counts (hysteresis).</summary>
        int PlazaLevelAt(SettlementRuntime rt, int margin)
        {
            var s = rt.Data;
            int pop = rt.Population + margin;
            if (s.OnWater || rt.Population <= 0 || pop < 2) return 0;
            bool masonry = TechTree.Has(s, TechId.Masonry), construction = TechTree.Has(s, TechId.Construction);
            int built = margin;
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
            for (int k = 0; k < YardCount(s); k++) if (SphericalMath.ArcDistance(d, YardCenter(s, k), R) < YardRadius(s, k) + 1.2f) return true;
            if (s.HasPasture && SphericalMath.ArcDistance(d, s.Pasture, R) < PastureRadiusOf(s) + 0.5f) return true;
            if (InCemetery32(s, d, 1.2f)) return true;   // Stage 32: nothing grows in the cemetery
            return false;
        }

        /// <summary>Stage 32 (report «дерево росте на кладбиші»): inside the fence of the cemetery (plus a margin).</summary>
        bool InCemetery32(SettlementData s, Vector3 d, float margin)
        {
            if (s == null || !s.HasCemetery) return false;
            float r = Mathf.Max(VillageLife.Villagers.CemeteryView.FenceRadius, s.CemeteryRadius);
            return SphericalMath.ArcDistance(d, s.Cemetery, _planet.Data.Radius) < r + margin;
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
                if (FloraInfo.IsGarden(n.Flora)) continue;   // Stage 30: the plots of a garden are not "built ground" (they were removed an hour after the garden was fenced)
                BuildingData on = null;
                foreach (var b in s.Buildings)
                {
                    if (b == null) continue;
                    // Stage 43: clear full farm diagonal (no trees on fields) and generous margin around apiaries & buildings (no bushes clipping fences)
                    float r = b.Type == BuildingType.Farm ? FieldHalf * 1.50f + 0.9f
                            : b.Type == BuildingType.Apiary ? Mathf.Max(4.4f, BuildingCatalog.Footprint(b.Type) + 1.3f)
                            : BuildingCatalog.Footprint(b.Type) + 1.05f;
                    if (n.Type == ResourceType.Berries) r += 0.85f;
                    if (SphericalMath.ArcDistance(n.Position, b.Position, R) < r) { on = b; break; }
                }
                if (IsGrovePlot40(s, n.Id) && on == null) continue;   // Stage 44: never allow grove trees inside ANY building or house!
                bool square = plazaR > 0f && SphericalMath.ArcDistance(n.Position, s.Center, R) < plazaR + 0.5f
                              || n.Type != ResourceType.Stone && IsPaved(rt, n.Position);   // Stage 25: nothing grows on the paving
                bool deck = Walkways.Covers(n.Position, R) || (n.Type != ResourceType.Stone && InCemetery32(s, n.Position, 1.2f));   // Stage 32: trees in the cemetery go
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
            // Stage 43-44: sweep decorative (non-node) trees/bushes inside all buildings, farms & apiaries (once per building id)
            for (int bi = 0; bi < s.Buildings.Count; bi++)
            {
                var b = s.Buildings[bi];
                if (b == null || b.Burned || b.Type == BuildingType.Garden || _sceneryCleared44.Contains(b.Id)) continue;
                _sceneryCleared44.Add(b.Id);
                float sr = b.Type == BuildingType.Farm ? FieldHalf * 1.48f + 0.6f
                         : b.Type == BuildingType.Apiary ? 4.2f
                         : BuildingCatalog.Footprint(b.Type) + 0.85f;
                ClearSceneryAt(b.Position, sr);
            }
            foreach (var kv in felledFor)
            {
                var b = rt.GetBuilding(kv.Key);
                if (b == null) continue;
                Notifications.Post("«" + s.Name + "»: люди розчищають місце під " + b.Name.ToLower() + (b.Blockers > 0 ? " (ще " + b.Blockers + ")" : " — місце вільне"), b.Position);
            }
            ClearGroundDetails(rt);
        }

        /// <summary>
        /// Fix pack: no grass tuft, flower or pebble on built ground: in and right round houses, fields, pens and apiaries,
        /// on the paving, the square, the paths, in cemeteries and along the pasture fence (the meadow inside the
        /// pasture keeps its grass). Runs again only when buildings, paths or the square changed.
        /// </summary>
        void ClearGroundDetails(SettlementRuntime rt)
        {
            if (SimulationClock.FastMode) { _roadsDirty = true; return; }
            var s = rt.Data;
            if (!_natureRoots.TryGetValue(s.Id, out var nature) || nature == null) return;
            var gd = nature.GetComponentInChildren<GroundDetails>(true);
            if (gd == null) return;
            int sig;
            unchecked { sig = RoadSignature(rt) * 31 + s.PlazaLevel * 7 + s.Buildings.Count; }
            if (_groundSig.TryGetValue(s.Id, out var old) && old == sig) return;
            _groundSig[s.Id] = sig;
            float R = _planet.Data.Radius;
            float pr = s.HasPasture ? PastureRadiusOf(s) : 0f;
            double nowMin81 = NowMinutes;
            System.Func<Vector3, bool> hide = d =>
            {
                if (WildNature.Instance != null && WildNature.Instance.ShouldHideGrass81(d, nowMin81, 0)) return true;
                if (s.HasPasture)
                {
                    float dp = SphericalMath.ArcDistance(d, s.Pasture, R);
                    if (dp < pr - 0.6f) return false;   // the meadow of the herd
                    if (dp < pr + 0.6f) return true;    // the fence line
                }
                // Stage 81: inner village footpaths removed — only clear grass under buildings, plaza, and pasture fence
                return IsBuiltUp(rt, d);
            };
            if (_groundRegrow.Remove(s.Id)) gd.Show(d => !hide(d));   // Fix pack 3: grass back where the paving was taken up
            gd.Hide(hide);
        }

        /// <summary>Distance (world units) from a point to a great-circle segment a-b on the planet.</summary>
        static float DistToArc(Vector3 p, Vector3 a, Vector3 b, float R)
        {
            p.Normalize(); a.Normalize(); b.Normalize();
            Vector3 n = Vector3.Cross(a, b);
            if (n.sqrMagnitude < 1e-12f) return SphericalMath.ArcDistance(p, a, R);
            n.Normalize();
            if (Vector3.Dot(Vector3.Cross(a, p), n) >= 0f && Vector3.Dot(Vector3.Cross(p, b), n) >= 0f)
                return Mathf.Abs(Mathf.Asin(Mathf.Clamp(Vector3.Dot(p, n), -1f, 1f))) * R;
            return Mathf.Min(SphericalMath.ArcDistance(p, a, R), SphericalMath.ArcDistance(p, b, R));
        }

        void BuildPlaza(SettlementRuntime rt)
        {
            var s = rt.Data;
            int level = PlazaLevelFor(rt);
            if (_plazaViews.TryGetValue(s.Id, out var old) && old != null) Destroy(old);
            _plazaViews.Remove(s.Id);
            bool grew = level > s.PlazaLevel;
            bool shrank = level < s.PlazaLevel;   // Fix pack 3: the village got smaller
            s.PlazaLevel = level;
            _pavedRadius.TryGetValue(s.Id, out float oldPaved);
            if (shrank)
            {
                _groundRegrow.Add(s.Id);   // the grass grows back where the paving was taken up (ClearGroundDetails)
                _groundSig.Remove(s.Id);
                if (rt.Population > 0)
                    Notifications.Post("«" + s.Name + "»: " + (level == 0 ? "людей майже не лишилося, витоптана земля заростає травою" :
                        level == 1 ? "людей поменшало: бруківку розібрали, лишилася утоптана земля" :
                        level == 2 ? "людей поменшало: лавки й ліхтарі з площі прибрали, лишилася бруківка" :
                        "людей поменшало: візерунок і квітники головної площі занедбали"), s.Center);
            }
            if (level <= 0 || !_roots.TryGetValue(s.Id, out var root) || root == null) { _plazaRadius.Remove(s.Id); _pavedRadius.Remove(s.Id); return; }
            float R = _planet.Data.Radius;
            float radius = PlazaRadius(rt, level);          // cozy central square (benches, lanterns, campfire); streets connect everything outside
            float paved = radius;
            s.PavedRadiusKept = radius;
            _plazaRadius[s.Id] = radius;
            _pavedRadius[s.Id] = radius;
            // no grass, no bushes, no trees on the paving (rocks of the quarry stay)
            for (int i = rt.Nodes.Count - 1; i >= 0; i--)
            {
                var n = rt.Nodes[i];
                if (n == null || n.Type == ResourceType.Water || n.Type == ResourceType.Fish) continue;
                if (FloraInfo.IsGarden(n.Flora)) continue;   // Stage 30: the plots of a garden are not "built ground" (they were removed an hour after the garden was fenced)
                if (IsGrovePlot40(s, n.Id)) continue;        // Stone-ringed trees planted beside houses stay on the plaza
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
                case 1: palette = new[] { new Color(0.48f, 0.39f, 0.28f), new Color(0.43f, 0.35f, 0.25f), new Color(0.38f, 0.31f, 0.23f) }; break;
                // Natural hand-laid medieval stone paving: warm limestone, sandstone, cool granite, dark kerb, weathered slate, terracotta accent
                case 2: palette = new[] { new Color(0.56f, 0.54f, 0.50f), new Color(0.53f, 0.49f, 0.44f), new Color(0.36f, 0.34f, 0.32f), new Color(0.50f, 0.50f, 0.49f), new Color(0.46f, 0.44f, 0.41f), new Color(0.60f, 0.55f, 0.48f) }; break;
                case 3: palette = new[] { new Color(0.64f, 0.61f, 0.56f), new Color(0.61f, 0.56f, 0.50f), new Color(0.38f, 0.36f, 0.34f), new Color(0.58f, 0.58f, 0.57f), new Color(0.52f, 0.50f, 0.47f), new Color(0.68f, 0.62f, 0.54f) }; break;
                default: palette = new[] { new Color(0.68f, 0.65f, 0.59f), new Color(0.65f, 0.60f, 0.53f), new Color(0.39f, 0.37f, 0.35f), new Color(0.61f, 0.61f, 0.60f), new Color(0.55f, 0.52f, 0.48f), new Color(0.66f, 0.48f, 0.38f) }; break;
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
                // Stage 81: evaluate exact mathematical surface height (includes all Flatten/Raise/Lower edits) with ZERO Physics.Raycast stutter!
                Vector3 g = _planet.ApproxSurfacePoint(d);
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
                    int m = PaveTone(level, i, j, rings, segs, rMid, radius, s.Id);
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

        /// <summary>Natural hand-laid stone mix (mostly neutral limestone, warm sandstone, cool granite, occasional weathered slate).</summary>
        static int Mottle31(int h, bool accent)
        {
            if (accent) return 4;
            int k = h % 12;
            if (k < 4) return 0;
            if (k < 7) return 1;
            if (k < 10) return 3;
            return 4;
        }

        /// <summary>Staggered running-bond cobblestone/flagstone pattern (uniform world-size slabs, zero concentric zebra stripes).</summary>
        static int PaveTone(int level, int ring, int seg, int rings, int segs, float r, float square, int seed)
        {
            bool edge = ring >= rings - 1;
            // Convert polar (ring, seg) into a staggered running-bond stone block index of ~1.15 units arc length
            float arcLen = (2f * Mathf.PI * Mathf.Max(0.8f, r)) / Mathf.Max(1, segs);
            float slabPos = (seg * arcLen) / 1.15f + (ring % 2 == 0 ? 0f : 0.5f);
            int block = Mathf.FloorToInt(slabPos);
            int h = PaveHash(ring, block, seed);
            switch (level)
            {
                case 1:   // trodden earth in patches, darker at the edge
                    if (edge) return 2;
                    return h % 5 == 0 ? 1 : 0;
                case 2:   // rough cobbles: varied natural stone blocks, crisp dark border
                    if (edge) return 2;
                    return Mottle31(h, h % 11 == 0);
                case 3:   // dressed stone plaza with kerb around the central square and staggered flagstones outside
                    if (edge) return 2;
                    if (r < 1.6f) return 2;   // stone curb around the fire/center
                    if (r < square - 0.7f) return (h % 6 == 0) ? 5 : Mottle31(h, false);
                    if (r < square + 0.15f) return 2;   // clean kerb framing the central square
                    return Mottle31(h, h % 14 == 0);
                default:  // grand medieval stone square: central medallion + terracotta trim + staggered cobblestone streets
                    if (edge) return 2;
                    if (r < 1.6f) return 2;
                    if (r < square - 0.8f)
                    {
                        if (r > square - 1.7f) return block % 2 == 0 ? 5 : 0;   // decorative terracotta & limestone border
                        int sector = Mathf.FloorToInt((seg / (float)segs) * 8f);
                        return (sector % 2 == 0) ? (h % 5 == 0 ? 1 : 0) : (h % 5 == 0 ? 0 : 1);
                    }
                    if (r < square + 0.2f) return 2;   // crisp granite kerb around the main square
                    return Mottle31(h, h % 14 == 0);
            }
        }

        /// <summary>
        /// Fix pack: a tidy square instead of a random set of props. Lamps and benches alternate on one ring, evenly
        /// spaced, every bench facing the fire; benches have legs that each reach the real ground; the bush-like flower
        /// beds are gone; on a small square (where people sit round the fire) only the lamps stand, no benches in their way.
        /// </summary>
        void PlazaFurniture(Transform parent, Vector3 up, Vector3 t1, Vector3 t2, float radius, int level)
        {
            float R = _planet.Data.Radius;
            var wood = MaterialFactory.Get(new Color(0.45f, 0.31f, 0.2f));
            var woodDark = MaterialFactory.Get(new Color(0.36f, 0.25f, 0.16f));
            var iron = MaterialFactory.Get(new Color(0.18f, 0.17f, 0.17f));
            var glow = MaterialFactory.GetLit(new Color(1f, 0.82f, 0.45f), 0.2f, 1.6f);
            int lamps = level >= 4 ? 8 : 4;
            float lampR = radius - 0.5f;
            float benchR = radius - 1.0f;
            bool benches = benchR >= 3.3f;
            for (int i = 0; i < lamps; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / lamps;
                Vector3 tan = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
                Vector3 d = SphericalMath.Rotate(up, tan, lampR / R);
                _planet.TryGetGround(d, out var g, out _);
                var rot = Quaternion.LookRotation(SphericalMath.ProjectTangent(tan, d, t1), d);
                var lamp = new GameObject("LampPost").transform;
                lamp.SetParent(parent, false);
                lamp.SetPositionAndRotation(g, rot);
                PrimitiveFactory.Create("Pole", PrimitiveType.Cylinder, lamp, new Vector3(0f, 1.05f, 0f), new Vector3(0.1f, 1.15f, 0.1f), iron);   // from 0.1 under the ground to 2.2
                PrimitiveFactory.Create("Foot", PrimitiveType.Cylinder, lamp, new Vector3(0f, 0.05f, 0f), new Vector3(0.26f, 0.1f, 0.26f), iron);
                PrimitiveFactory.Create("Lamp", PrimitiveType.Cube, lamp, new Vector3(0f, 2.35f, 0f), new Vector3(0.28f, 0.34f, 0.28f), glow);
                PrimitiveFactory.Create("Cap", PrimitiveType.Cube, lamp, new Vector3(0f, 2.55f, 0f), new Vector3(0.36f, 0.06f, 0.36f), iron);
                if (!benches) continue;
                // a bench half way to the next lamp, facing the fire
                float ab = a + Mathf.PI / lamps;
                Vector3 tb = t1 * Mathf.Cos(ab) + t2 * Mathf.Sin(ab);
                Vector3 db = SphericalMath.Rotate(up, tb, benchR / R);
                _planet.TryGetGround(db, out var gb, out _);
                var bench = new GameObject("Bench").transform;
                bench.SetParent(parent, false);
                bench.SetPositionAndRotation(gb, Quaternion.LookRotation(SphericalMath.ProjectTangent(-tb, db, t1), db));
                PrimitiveFactory.Create("Seat", PrimitiveType.Cube, bench, new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 0.08f, 0.45f), wood);
                PrimitiveFactory.Create("Back", PrimitiveType.Cube, bench, new Vector3(0f, 0.75f, -0.2f), new Vector3(1.4f, 0.4f, 0.07f), wood);
                for (int k = 0; k < 4; k++)
                {
                    float lx = (k & 1) == 0 ? -0.6f : 0.6f, lz = (k & 2) == 0 ? -0.17f : 0.17f;
                    Vector3 lw = bench.TransformPoint(new Vector3(lx, 0f, lz));
                    _planet.TryGetGround(_planet.DirectionOf(lw), out var lg, out _);
                    float foot = Mathf.Clamp(bench.InverseTransformPoint(lg).y, -0.3f, 0.3f) - 0.06f;   // each leg reaches the ground
                    float h = 0.41f - foot;
                    PrimitiveFactory.Create("Leg", PrimitiveType.Cube, bench, new Vector3(lx, foot + h * 0.5f, lz), new Vector3(0.08f, h, 0.08f), woodDark);
                }
            }
        }
    }
}
