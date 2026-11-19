using System.Collections.Generic;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 19: a meteor wipes out everything it falls on. No crater: inside the radius people and animals
    /// vanish (no bodies), houses and every other building, trees, bushes, rocks, springs and fishing spots,
    /// wolf dens, bodies waiting for burial and whole cemeteries disappear; the ground stays as it was, only
    /// scorched. Outside the radius people are terrified.
    /// </summary>
    public sealed partial class SettlementManager
    {
        readonly HashSet<int> _vaporized = new HashSet<int>();

        /// <summary>True (and forgets it) when this villager died in a meteor: no body is left.</summary>
        bool TakeVaporized(int id) => _vaporized.Remove(id);

        public bool MeteorObliterate(Vector3 dir, float radius, out string message, out float harm)
        {
            dir.Normalize();
            harm = 0f;
            float rp = _planet.Data.Radius;
            int people = 0, houses = 0, trees = 0, beasts = 0, yards = 0, dens = 0;
            var names = new List<string>();

            // people (not the god's own body)
            var everyone = _villagerList.ToArray();
            for (int i = 0; i < everyone.Length; i++)
            {
                var v = everyone[i];
                if (v == null || !v.Alive || v.Possessed || SphericalMath.ArcDistance(v.Position, dir, rp) > radius) continue;
                var rt = GetRuntime(v.SettlementId);
                if (rt == null) continue;
                _vaporized.Add(v.Id);
                if (names.Count < 3) names.Add(v.FirstName);
                _brain.Kill(v, rt, "падіння метеорита");
                people++;
            }
            harm += people * 10f;

            // animals
            var am = AnimalManager.Instance;
            if (am != null)
            {
                var list = am.Animals;
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    var a = list[i];
                    if (a == null || !a.Alive || SphericalMath.ArcDistance(a.Position.normalized, dir, rp) > radius) continue;
                    am.Kill(a, "метеорита");
                    beasts++;
                }
            }

            foreach (var rt in _runtimes)
            {
                var s = rt.Data;
                if (SphericalMath.ArcDistance(s.Center, dir, rp) > radius + s.Radius * 6f + 30f) continue;
                // buildings
                for (int i = s.Buildings.Count - 1; i >= 0; i--)
                {
                    var b = s.Buildings[i];
                    if (b == null || SphericalMath.ArcDistance(b.Position, dir, rp) > radius + BuildingCatalog.Footprint(b.Type) * 0.5f) continue;
                    RemoveBuildingCompletely(rt, b);
                    houses++;
                }
                // trees, bushes, rocks, springs, fishing spots
                for (int i = rt.Nodes.Count - 1; i >= 0; i--)
                {
                    var n = rt.Nodes[i];
                    if (n == null || SphericalMath.ArcDistance(n.Position, dir, rp) > radius) continue;
                    rt.RemoveNode(n);
                    trees++;
                }
                // wolf dens
                for (int i = s.Dangers.Count - 1; i >= 0; i--)
                {
                    var z = s.Dangers[i];
                    if (z == null || SphericalMath.ArcDistance(z.Center, dir, rp) > radius + z.Radius) continue;
                    s.Dangers.RemoveAt(i);
                    if (_dangerObjects.TryGetValue(z.Id, out var go) && go != null) Destroy(go);
                    _dangerObjects.Remove(z.Id);
                    dens++;
                }
                // bodies waiting for burial
                EnsureFuneralLists(s);
                for (int i = s.Corpses.Count - 1; i >= 0; i--)
                    if (SphericalMath.ArcDistance(s.Corpses[i].Position, dir, rp) <= radius) RemoveCorpse(s, s.Corpses[i]);
                // cemeteries the meteor touches vanish with their graves
                for (int k = YardCount(s) - 1; k >= 0; k--)
                    if (SphericalMath.ArcDistance(YardCenter(s, k), dir, rp) <= radius + CemeteryView.FenceRadius) { RemoveYard(rt, k); yards++; }
                _roadsDirty = true;
            }

            // scenery (grass, flowers, pebbles, decorative trees and rocks) and any leftover object on the ground
            ClearSceneryAt(dir, radius);
            ScorchMark(dir, radius);
            int scared = WrathFrighten(dir, radius * 3f, 12f);
            harm += scared;

            var parts = new List<string>();
            if (people > 0) parts.Add("загинуло людей: " + people + (names.Count > 0 ? " (" + string.Join(", ", names) + (people > names.Count ? "..." : "") + ")" : ""));
            if (houses > 0) parts.Add("знищено будівель: " + houses);
            if (yards > 0) parts.Add("зникло кладовищ: " + yards);
            if (trees > 0) parts.Add("дерев, кущів і скель: " + trees);
            if (beasts > 0) parts.Add("тварин: " + beasts);
            if (dens > 0) parts.Add("лігв: " + dens);
            message = "Метеорит упав і випалив усе довкола" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : ": там нічого не було") +
                      (scared > 0 ? ". Налякано людей: " + scared : "");
            return true;
        }

        /// <summary>A building leaves no trace: fire, view, workers, residents' home, its field / well node.</summary>
        void RemoveBuildingCompletely(SettlementRuntime rt, BuildingData b)
        {
            var s = rt.Data;
            WrathState.FireUntil.Remove(b.Id);
            WrathState.FireStarted.Remove(b.Id);
            if (_wrathFires.TryGetValue(b.Id, out var fx) && fx != null) Destroy(fx.gameObject);
            _wrathFires.Remove(b.Id);
            if (_buildingViews.TryGetValue(b.Id, out var view) && view != null) Destroy(view.gameObject);
            _buildingViews.Remove(b.Id);
            ReleaseWorker(b);
            foreach (var v in rt.Residents) if (v.HomeBuildingId == b.Id) v.HomeBuildingId = -1;
            if (b.NodeId >= 0) { var n = rt.GetNode(b.NodeId); if (n != null) rt.RemoveNode(n); }
            if (b.Type == BuildingType.Well)
            {
                bool other = false;
                foreach (var o in s.Buildings) if (o != null && o != b && o.Type == BuildingType.Well) other = true;
                if (!other) s.HasWater = SiteSurvey.FindShorePoints(_planet.Data, s.Center, s.Radius * 4f, 1).Count > 0;
            }
            s.Buildings.Remove(b);
        }

        /// <summary>Removes cemetery k with all its graves; the yards after it move down one place.</summary>
        void RemoveYard(SettlementRuntime rt, int k)
        {
            var s = rt.Data;
            s.Graves.RemoveAll(g => g == null || g.Yard == k);
            foreach (var g in s.Graves) if (g.Yard > k) g.Yard--;
            foreach (var c in s.Corpses) if (c.HasPlot) { ReleaseDigger(c, false); c.HasPlot = false; }
            if (k == 0)
            {
                if (s.MoreCemeteries.Count > 0) { s.Cemetery = s.MoreCemeteries[0]; s.MoreCemeteries.RemoveAt(0); }
                else s.HasCemetery = false;
            }
            else if (k - 1 < s.MoreCemeteries.Count) s.MoreCemeteries.RemoveAt(k - 1);
            for (int i = 0; i < 64; i++)
            {
                if (_cemeteryViews.TryGetValue(s.Id * 64 + i, out var cv) && cv != null) Destroy(cv.gameObject);
                _cemeteryViews.Remove(s.Id * 64 + i);
            }
            if (s.HasCemetery) EnsureCemetery(rt);
            _roadsDirty = true;
        }

        /// <summary>Destroys every scenery object inside the radius (the campfire and roads stay: the village goes on).</summary>
        void ClearSceneryAt(Vector3 dir, float radius)
        {
            float minDot = Mathf.Cos(radius / _planet.Data.Radius);
            var roots = new List<Transform>();
            var top = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var go in top) CollectSceneryRoots(go.transform, roots, 0);
            foreach (var r in roots) ClearScenery(r, dir, minDot, 0);
        }

        static void CollectSceneryRoots(Transform t, List<Transform> roots, int depth)
        {
            if (t == null) return;
            string n = t.name;
            if (n == "Nature" || n.StartsWith("Settlement_")) { roots.Add(t); return; }
            if (depth >= 2) return;
            for (int i = 0; i < t.childCount; i++) CollectSceneryRoots(t.GetChild(i), roots, depth + 1);
        }

        void ClearScenery(Transform parent, Vector3 dir, float minDot, int depth)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var t = parent.GetChild(i);
                string n = t.name;
                if (n == "Roads" || n == "Campfire" || n.StartsWith("Building_") || n == "Villager" || n == "Corpse" || n.StartsWith("Cemetery") || n == "Scorch" || n == "GravePit" || n == "Pasture" || n == "Plaza" || n == "Decks") continue;
                if (t.GetComponent<VillagerView>() != null || t.GetComponent<BuildingView>() != null || t.GetComponent<StockpileView>() != null) continue;
                if (n == "Nature" || (depth < 2 && t.childCount > 6 && t.GetComponent<Renderer>() == null && t.GetComponent<ResourceNodeView>() == null))
                {
                    ClearScenery(t, dir, minDot, depth + 1);
                    continue;
                }
                Vector3 rel = t.position - _planet.Center;
                if (rel.sqrMagnitude < 1f || Vector3.Dot(rel.normalized, dir) < minDot) continue;
                Destroy(t.gameObject);
            }
        }

        /// <summary>Scorched ground where the meteor fell (no crater); it fades away after a few minutes.</summary>
        void ScorchMark(Vector3 dir, float radius)
        {
            _planet.TryGetGround(dir, out var g, out _);
            var go = PrimitiveFactory.Create("Scorch", PrimitiveType.Cylinder, null, Vector3.zero, new Vector3(radius * 2f, 0.03f, radius * 2f), MaterialFactory.Get(new Color(0.12f, 0.1f, 0.09f)));
            go.transform.SetPositionAndRotation(g + dir * 0.05f, Quaternion.FromToRotation(Vector3.up, dir));
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(go, 240f);
        }
    }
}
