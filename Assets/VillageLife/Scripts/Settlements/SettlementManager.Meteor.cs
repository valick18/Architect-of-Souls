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
    /// Fix pack: the pasture of the herd is no longer immune. Hit in its middle it is wiped out (fence, hay, troughs;
    /// people fence a new one only after a few days); touched at the edge, the fence posts and rails inside the blast
    /// are broken and mended a day later. The scorch follows the ground with a ragged edge instead of a flat disc.
    /// </summary>
    public sealed partial class SettlementManager
    {
        readonly HashSet<int> _vaporized = new HashSet<int>();
        readonly Dictionary<int, double> _pastureRebuildAfter = new Dictionary<int, double>();   // fix pack
        readonly Dictionary<int, double> _pastureRepairAt = new Dictionary<int, double>();
        const double PastureRebuildDelay = 3 * 24 * 60;   // game minutes before a destroyed pasture is fenced again
        const double PastureRepairDelay = 24 * 60;        // a broken fence is mended after a day

        /// <summary>True (and forgets it) when this villager died in a meteor: no body is left.</summary>
        bool TakeVaporized(int id) => _vaporized.Remove(id);

        public bool MeteorObliterate(Vector3 dir, float radius, out string message, out float harm)
        {
            dir.Normalize();
            harm = 0f;
            float rp = _planet.Data.Radius;
            int people = 0, houses = 0, trees = 0, beasts = 0, yards = 0, graves = 0, dens = 0, pens = 0, fences = 0;
            var names = new List<string>();

            // people (not the god's own body) — Stage 54: check BOTH v.Position and home building position for indoor sleepers!
            var everyone = _villagerList.ToArray();
            for (int i = 0; i < everyone.Length; i++)
            {
                var v = everyone[i];
                if (v == null || !v.Alive || v.Possessed) continue;
                var rt = GetRuntime(v.SettlementId);
                if (rt == null) continue;
                bool inBlast = SphericalMath.ArcDistance(v.Position, dir, rp) <= radius + 2.5f;
                if (!inBlast && v.HomeBuildingId >= 0)
                {
                    var hb = rt.GetBuilding(v.HomeBuildingId);
                    if (hb != null && SphericalMath.ArcDistance(hb.Position, dir, rp) <= radius + BuildingCatalog.Footprint(hb.Type) * 0.5f)
                        inBlast = true;
                }
                if (!inBlast) continue;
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
                // Fix pack: the pasture (fenced pen of the herd)
                if (s.HasPasture)
                {
                    float pr = PastureRadiusOf(s);
                    float dp = SphericalMath.ArcDistance(s.Pasture, dir, rp);
                    if (dp <= radius + pr)
                    {
                        if (dp <= radius) { DestroyPasture(rt); pens++; }
                        else if (DamagePasture(s, dir, radius) > 0) fences++;
                    }
                }
                // Stage 29: the meteor wipes out cemeteries too (the owner's decision: even though the god can then no longer
                // raise the people buried there). Hit in the middle, the whole cemetery is gone (fence, graves); touched at
                // the edge, the graves inside the blast are gone. Bodies still waiting for burial stay (Stage 26) and get a
                // grave elsewhere; the family tree keeps every dead person.
                EnsureFuneralLists(s);
                yards += MeteorWipeYards29(rt, dir, radius, out int lostGraves);
                graves += lostGraves;
                // Stage 71 (report 154804): vaporize ALL unburied corpses & skeletons inside the meteor blast radius!
                if (s.Corpses != null)
                {
                    bool wipedCorpse = false;
                    for (int ci = s.Corpses.Count - 1; ci >= 0; ci--)
                    {
                        var cr = s.Corpses[ci];
                        if (cr == null || SphericalMath.ArcDistance(cr.Position, dir, rp) > radius + 2.5f) continue;
                        s.Corpses.RemoveAt(ci);
                        wipedCorpse = true;
                    }
                    if (wipedCorpse)
                    {
                        foreach (var cv in FindObjectsByType<VillageLife.Villagers.CorpseView>(FindObjectsSortMode.None))
                            if (cv != null && cv.Record != null && SphericalMath.ArcDistance(cv.Record.Position, dir, rp) <= radius + 2.5f)
                                Destroy(cv.gameObject);
                    }
                }
                // Stage 71 (report 154937): destroy planted tree groves (Groves40) inside the meteor blast radius!
                if (s.Groves40 != null)
                {
                    for (int gi = s.Groves40.Count - 1; gi >= 0; gi--)
                    {
                        var gr = s.Groves40[gi];
                        if (gr == null || SphericalMath.ArcDistance(gr.Center, dir, rp) > radius + GroveRadius40) continue;
                        s.Groves40.RemoveAt(gi);
                        if (_roots.TryGetValue(s.Id, out var gRoot) && gRoot != null)
                        {
                            for (int chIdx = gRoot.transform.childCount - 1; chIdx >= 0; chIdx--)
                            {
                                var ch = gRoot.transform.GetChild(chIdx);
                                if (ch != null && ch.name.Contains("Grove") && Vector3.Angle((ch.position - _planet.Center).normalized, gr.Center.normalized) * Mathf.Deg2Rad * rp <= GroveRadius40 + 4f)
                                    Destroy(ch.gameObject);
                            }
                        }
                        trees++;
                    }
                }
                // Stage 71 (report 154937): rebuild/remove water stilt platforms & bridges after buildings are destroyed!
                if (s.OnWater && SphericalMath.ArcDistance(s.Center, dir, rp) <= radius + WaterDeckRadius)
                    s.OnWater = false;
                BuildWalkways(s);
                // Stage 54: destroy memorial statues inside the meteor blast radius too!
                if (s.Statues != null)
                {
                    bool anyDestroyed = false;
                    for (int si = s.Statues.Count - 1; si >= 0; si--)
                    {
                        var st = s.Statues[si];
                        if (st == null || SphericalMath.ArcDistance(st.Position, dir, rp) > radius + 2f) continue;
                        s.Statues.RemoveAt(si);
                        anyDestroyed = true;
                    }
                    if (anyDestroyed)
                    {
                        foreach (var sv in FindObjectsByType<VillageLife.Graphics.StatueView>(FindObjectsSortMode.None))
                            if (sv != null && sv.Record != null && SphericalMath.ArcDistance(sv.Record.Position, dir, rp) <= radius + 2f)
                                Destroy(sv.gameObject);
                    }
                }
                // Stage 68: Meteor destroys the settlement's campfire, plaza, and market stalls when inside the blast radius!
                if (SphericalMath.ArcDistance(s.Center, dir, rp) <= radius + 4.8f)
                {
                    s.PlazaLevel = 0;
                    if (_roots.TryGetValue(s.Id, out var sRoot) && sRoot != null)
                    {
                        for (int ci = sRoot.transform.childCount - 1; ci >= 0; ci--)
                        {
                            var ch = sRoot.transform.GetChild(ci);
                            if (ch == null) continue;
                            string cn = ch.name;
                            if (cn.Contains("Campfire") || cn.Contains("Plaza") || cn.Contains("Square"))
                            { Destroy(ch.gameObject); houses++; }
                        }
                    }
                    if (_plazaViews.TryGetValue(s.Id, out var pv) && pv != null) { Destroy(pv); _plazaViews.Remove(s.Id); }
                }
                if (s.Market34.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(s.Market34, dir, rp) <= radius + 5.5f)
                {
                    s.Market34 = Vector3.zero;
                    s.MarketBuilt34 = 0f;
                    if (_marketViews34.TryGetValue(s.Id, out var mv) && mv != null) { Destroy(mv); _marketViews34.Remove(s.Id); }
                    houses++;
                }
                // Stage 54: clean up any dead villager references so population count updates immediately (even while paused)
                rt.Residents.RemoveAll(rv => rv == null || !rv.Alive);
                // Stage 71 (reports 154727, 154856): if NO living people AND NO buildings remain (including abandoned settlements!), erase the settlement & its label completely!
                if (rt.Population == 0 && s.Buildings.Count == 0 && !s.Erased)
                {
                    s.Erased = true;
                    s.ExtinctReported = true;
                    Walkways.RemoveOwner(s.Id);
                    if (_roots.TryGetValue(s.Id, out var erRoot) && erRoot != null) { Destroy(erRoot); _roots.Remove(s.Id); }
                    if (_deckViews.TryGetValue(s.Id, out var erDeck) && erDeck != null) { Destroy(erDeck); _deckViews.Remove(s.Id); }
                    if (_plazaViews.TryGetValue(s.Id, out var erPlaza) && erPlaza != null) { Destroy(erPlaza); _plazaViews.Remove(s.Id); }
                    if (_marketViews34.TryGetValue(s.Id, out var erMkt) && erMkt != null) { Destroy(erMkt); _marketViews34.Remove(s.Id); }
                    Notifications.Post("Поселення «" + s.Name + "» повністю стерте з лиця землі!", dir);
                }
                _roadsDirty = true;
            }

            // scenery (grass, flowers, pebbles, decorative trees and rocks) and any leftover object on the ground
            ClearSceneryAt(dir, radius);
            WildNature.Instance?.AddClearing(dir, radius);   // Stage 30: the wild nature of the planet burns too
            ScorchMark(dir, radius);
            int scared = WrathFrighten(dir, radius * 3f, 12f);
            harm += scared;

            var parts = new List<string>();
            if (people > 0) parts.Add("загинуло людей: " + people + (names.Count > 0 ? " (" + string.Join(", ", names) + (people > names.Count ? "..." : "") + ")" : ""));
            if (houses > 0) parts.Add("знищено будівель: " + houses);
            if (yards > 0) parts.Add("знищено кладовищ: " + yards);
            if (graves > 0) parts.Add("зруйновано могил: " + graves + " (цих людей уже не воскресити)");
            if (trees > 0) parts.Add("дерев, кущів і скель: " + trees);
            if (beasts > 0) parts.Add("тварин: " + beasts);
            if (dens > 0) parts.Add("лігв: " + dens);
            if (pens > 0) parts.Add("знищено загонів: " + pens);
            if (fences > 0) parts.Add("поламано огорож: " + fences);
            message = "Метеорит упав і випалив усе довкола" + (parts.Count > 0 ? ": " + string.Join(", ", parts) : ": там нічого не було") +
                      (scared > 0 ? ". Налякано людей: " + scared : "");
            return true;
        }

        /// <summary>Fix pack: the whole pasture is gone; the village fences a new one only after PastureRebuildDelay.</summary>
        void DestroyPasture(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (_pastureViews.TryGetValue(s.Id, out var pv) && pv != null) Destroy(pv);
            _pastureViews.Remove(s.Id);
            _pastureRepairAt.Remove(s.Id);
            s.HasPasture = false;
            s.PastureLevel = 0;
            _pastureRebuildAfter[s.Id] = NowMinutes + PastureRebuildDelay;
            _roadsDirty = true;
        }

        /// <summary>Fix pack: breaks every part of the pasture (posts, rails, hay, troughs) inside the blast; count of parts.</summary>
        int DamagePasture(SettlementData s, Vector3 dir, float radius)
        {
            if (!_pastureViews.TryGetValue(s.Id, out var pv) || pv == null) return 0;
            float minDot = Mathf.Cos(radius / _planet.Data.Radius);
            int broken = 0;
            for (int i = pv.transform.childCount - 1; i >= 0; i--)
            {
                var c = pv.transform.GetChild(i);
                Vector3 rel = c.position - _planet.Center;
                if (rel.sqrMagnitude < 1f || Vector3.Dot(rel.normalized, dir) < minDot) continue;
                Destroy(c.gameObject);
                broken++;
            }
            if (broken > 0) _pastureRepairAt[s.Id] = NowMinutes + PastureRepairDelay;
            return broken;
        }

        bool PastureRebuildWaits(SettlementData s) => _pastureRebuildAfter.TryGetValue(s.Id, out var t) && NowMinutes < t;

        void RepairPastureIfDue(SettlementData s)
        {
            if (!_pastureRepairAt.TryGetValue(s.Id, out var t) || NowMinutes < t) return;
            _pastureRepairAt.Remove(s.Id);
            if (!s.HasPasture) return;
            SpawnPasture(s);
            Notifications.Post("«" + s.Name + "»: люди полагодили огорожу пасовища після метеорита", s.Pasture);
        }

        /// <summary>A building leaves no trace: fire, view, workers, residents' home, its field / well node.</summary>
        void RemoveBuildingCompletely(SettlementRuntime rt, BuildingData b)
        {
            var s = rt.Data;
            // Stage 29: a house on stilts owns its deck and its footbridge (Walkways + the «Decks» models). They were only
            // rebuilt on founding, on placing a house and on loading, so after demolition the planks (and the invisible
            // walkable ground of Walkways) stayed until a reload. The shared deck of the village and its pier stay.
            bool ownDeck = s.OnWater && _planet.Data.IsWaterRaw(b.Position);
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
            if (ownDeck) RefreshWalkways29(rt);
        }

        /// <summary>Stage 29: every cemetery (of any settlement) under the meteor that erases an abandoned village.</summary>
        void MeteorWipeYardsAround29(Vector3 dir, float radius)
        {
            int yards = 0, graves = 0;
            foreach (var o in _runtimes)
            {
                yards += MeteorWipeYards29(o, dir, radius, out int g);
                graves += g;
            }
            if (yards > 0 || graves > 0)
                Notifications.Post("Метеорит знищив кладовищ: " + yards + ", могил: " + graves + " — цих людей уже не воскресити", dir);
        }

        /// <summary>
        /// Stage 29: the cemeteries of a settlement under a meteor. A yard whose middle is hit disappears with all its graves;
        /// a yard touched at the edge loses the graves inside the blast. Returns the number of yards destroyed.
        /// </summary>
        int MeteorWipeYards29(SettlementRuntime rt, Vector3 dir, float radius, out int graves)
        {
            var s = rt.Data;
            graves = 0;
            if (!s.HasCemetery) return 0;
            ConvertYards26(rt);
            float rp = _planet.Data.Radius;
            int gone = 0;
            bool changed = false;
            for (int k = YardCount(s) - 1; k >= 0; k--)
            {
                float d = SphericalMath.ArcDistance(YardCenter(s, k), dir, rp);
                float yr = YardRadius(s, k);
                if (d > radius + yr) continue;
                if (d <= radius + yr * 0.5f)
                {
                    graves += RemoveYard29(rt, k);
                    gone++;
                    changed = true;
                    continue;
                }
                for (int i = s.Graves.Count - 1; i >= 0; i--)
                {
                    var g = s.Graves[i];
                    if (g == null || g.Yard != k || SphericalMath.ArcDistance(GravePlace(s, g), dir, rp) > radius) continue;
                    if (!g.Raised) graves++;
                    s.Graves.RemoveAt(i);
                    changed = true;
                }
            }
            if (!changed) return gone;
            for (int k = 0; k < 64; k++) DropYardView(s, k);   // views are rebuilt for what is left
            if (s.HasCemetery) EnsureCemetery(rt);
            return gone;
        }

        /// <summary>Stage 29: removes yard k of a settlement with all its graves (the first inherited yard becomes the own one
        /// when the own yard goes); plots reserved there are released. Returns the graves lost (open, emptied ones not counted).</summary>
        int RemoveYard29(SettlementRuntime rt, int k)
        {
            var s = rt.Data;
            EnsureFuneralLists(s);
            int lost = 0;
            for (int i = s.Graves.Count - 1; i >= 0; i--)
            {
                var g = s.Graves[i];
                if (g == null) { s.Graves.RemoveAt(i); continue; }
                if (g.Yard == k) { if (!g.Raised) lost++; s.Graves.RemoveAt(i); }
                else if (g.Yard > k) g.Yard--;
            }
            foreach (var c in s.Corpses)
            {
                if (c == null || !c.HasPlot) continue;
                if (c.Yard == k) { ReleaseDigger(c, false); c.HasPlot = false; }   // the funeral finds a new plot (ReservePlot)
                else if (c.Yard > k) c.Yard--;
            }
            if (k == 0)
            {
                if (s.InheritedYards.Count > 0)
                {
                    var y = s.InheritedYards[0];
                    s.InheritedYards.RemoveAt(0);
                    s.Cemetery = y.Center;
                    s.CemeteryRadius = y.Radius;
                    s.CemeteryToward = y.Toward;
                    s.HasCemeteryToward = true;
                }
                else
                {
                    s.HasCemetery = false;   // the village lays out a new cemetery at the next burial (EnsureCemetery)
                    s.InheritedYards.Clear();
                }
            }
            else if (k - 1 < s.InheritedYards.Count) s.InheritedYards.RemoveAt(k - 1);
            _roadsDirty = true;
            return lost;
        }

        /// <summary>Destroys every scenery object inside the radius (the campfire and roads stay: the village goes on).</summary>
        void ClearSceneryAt(Vector3 dir, float radius)
        {
            float minDot = Mathf.Cos(radius / _planet.Data.Radius);
            var roots = new List<Transform>();
            var top = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var go in top) CollectSceneryRoots(go.transform, roots, 0);
            foreach (var r in roots) ClearScenery(r, dir, minDot, 0);
            GroundDetails.HideAround(dir, radius, _planet.Data.Radius);   // fix pack: the merged grass mesh too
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
                if (n == "Roads" || n == "Campfire" || n.StartsWith("Building_") || n == "Villager" || n == "Corpse" || n.StartsWith("Cemetery") || n == "Scorch" || n == "GravePit" || n == "Pasture" || n == "Plaza" || n == "Decks" || n.StartsWith("Grove40")) continue;   // Stage 40: the stones of a grove
                if (t.GetComponent<VillagerView>() != null || t.GetComponent<BuildingView>() != null || t.GetComponent<StockpileView>() != null) continue;
                // Fix pack 3: bodies (named "Corpse_<id>_<name>": the name test above never matched them), grave pits and
                // cemeteries are never scenery: a paving or square rebuild destroyed bodies and people carried 'air'
                if (n.StartsWith("Corpse") || t.GetComponent<CorpseView>() != null || t.GetComponent<GravePitView>() != null || t.GetComponent<CemeteryView>() != null) continue;
                // Stage 68 (report 221703): orchard fruit trees inside a Garden (GardenTreeView) are settlement buildings/crops, never wild scenery!
                if (t.GetComponent<GardenTreeView>() != null) continue;
                var rnv = t.GetComponent<ResourceNodeView>();
                if (rnv != null && rnv.Node != null && FloraInfo.IsGarden(rnv.Node.Flora)) continue;
                if (n == "Nature" || (depth < 2 && t.childCount > 6 && t.GetComponent<Renderer>() == null && rnv == null))
                {
                    ClearScenery(t, dir, minDot, depth + 1);
                    continue;
                }
                Vector3 rel = t.position - _planet.Center;
                if (rel.sqrMagnitude < 1f || Vector3.Dot(rel.normalized, dir) < minDot) continue;
                Destroy(t.gameObject);
            }
        }

        /// <summary>
        /// Scorched ground where the meteor fell (no crater); it fades away after a few minutes.
        /// Fix pack: a thin mesh laid on the real ground (it never floats over a dip or hides in a rise), with a ragged
        /// edge, nothing on the water.
        /// </summary>
        void ScorchMark(Vector3 dir, float radius)
        {
            float R = _planet.Data.Radius;
            dir.Normalize();
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            const int segs = 40, rings = 6;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var water = new List<bool>();
            var tris = new List<int>();
            float seed = (dir.x * 13.1f + dir.z * 7.3f) % 50f;
            var edge = new float[segs];
            for (int j = 0; j < segs; j++)
            {
                float a = j * Mathf.PI * 2f / segs;
                edge[j] = radius * (0.8f + 0.2f * Mathf.PerlinNoise(Mathf.Cos(a) * 2.4f + seed, Mathf.Sin(a) * 2.4f + 5.7f));
            }
            void Add(float r, float a)
            {
                Vector3 d = r < 1e-4f ? dir : SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), r / R);
                _planet.TryGetGround(d, out var g, out _);
                verts.Add(g + d * 0.04f);
                normals.Add(d);
                water.Add(_planet.Data.IsWater(d));
            }
            Add(0f, 0f);
            for (int i = 1; i <= rings; i++)
                for (int j = 0; j < segs; j++) Add(edge[j] * i / rings, j * Mathf.PI * 2f / segs);
            int V(int ring, int seg) => ring == 0 ? 0 : 1 + (ring - 1) * segs + ((seg % segs) + segs) % segs;
            void Tri(int a, int b, int c)
            {
                if (water[a] || water[b] || water[c]) return;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(a); tris.Add(c); tris.Add(b);   // both windings: seen from above whatever the tangent frame
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    if (i == 0) { Tri(0, V(1, j), V(1, j + 1)); continue; }
                    Tri(V(i, j), V(i, j + 1), V(i + 1, j));
                    Tri(V(i, j + 1), V(i + 1, j + 1), V(i + 1, j));
                }
            if (tris.Count == 0) return;
            var mesh = new Mesh { name = "Scorch" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("Scorch");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            // Stage 40 (reports «після метеоритного удару ... залишилось чорне пятно», «залишаються чорні елементи»): the scar
            // was pitch black (0.12) for four minutes and then vanished at once; at night and on a lit square it read as a
            // hole in the world. Now it is burnt earth (brown-grey), cools down and fades into the colour of the ground.
            var groundColor = BiomeInfo.GetColor(_planet.Data.Sample(dir).Biome);
            var mat = new Material(MaterialFactory.Get(ScorchFade40.Burnt)) { name = "VL_Scorch40" };
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.AddComponent<RoadMeshOwner>().Mesh = mesh;   // the mesh is freed with the object
            go.AddComponent<ScorchFade40>().Init(mat, groundColor, 32f);   // Stage 54: scorch fades cleanly in 32s instead of lingering black
        }
    }

    /// <summary>Stage 40: the meteor scar cools from burnt earth into the colour of the ground, then goes.</summary>
    public sealed class ScorchFade40 : MonoBehaviour
    {
        public static readonly Color Burnt = new Color(0.27f, 0.21f, 0.16f);
        Material _mat;
        Color _ground;
        float _life, _age;

        public void Init(Material mat, Color ground, float seconds)
        {
            _mat = mat;
            _ground = ground * 0.9f;
            _ground.a = 1f;
            _life = Mathf.Max(5f, seconds);
        }

        void Update()
        {
            _age += Time.deltaTime;
            if (_mat != null)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_age / _life - 0.25f) / 0.75f));
                var c = Color.Lerp(Burnt, _ground, k);
                if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", c);
                if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", c);
            }
            if (_age >= _life) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
