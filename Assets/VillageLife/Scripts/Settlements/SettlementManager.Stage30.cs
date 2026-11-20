using UnityEngine;
using VillageLife.Economy;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 30 (task part 9): consistency of the world after a settlement is erased (meteor or overgrown ruins).
    /// Cause of the bug: DoErase destroyed the root GameObject and removed it from _roots, but the settlement stays in
    /// _settlements (Erased = true, it is saved and shown in the chronicle). Update() read _roots[s.Id] for every
    /// settlement: a KeyNotFoundException every frame, so the loop stopped at the erased one and every settlement after it
    /// in the list never switched its detail again: its root stayed inactive (no people, houses, labels) and its
    /// simulation detail stayed stale, although the data was intact. After a reload the erased one got a new root and
    /// even a new campfire, so the problem "went away" until the next meteor.
    /// Now the invariant is: every settlement in the list has a root. An erased one keeps an empty root with only its
    /// nature; the meteor clears its own nature inside the blast and the scar is replayed on loading.
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Root transform of a settlement or null (never throws).</summary>
        Transform RootOf30(int id) => _roots.TryGetValue(id, out var r) && r != null ? r.transform : null;

        /// <summary>The "Nature" group of a settlement, created on demand (never throws).</summary>
        Transform NatureOf30(SettlementRuntime rt)
        {
            if (rt == null) return null;
            int id = rt.Data.Id;
            if (_natureRoots.TryGetValue(id, out var n) && n != null) return n;
            var root = RootOf30(id);
            if (root == null) return null;
            var t = root.Find("Nature");
            if (t == null)
            {
                t = new GameObject("Nature").transform;
                t.SetParent(root, false);
            }
            _natureRoots[id] = t;
            return t;
        }

        static float MeteorBlast30(SettlementRuntime rt) => Mathf.Max(rt.Radius, rt.Data.Radius) * 1.6f + 10f;

        /// <summary>Everything man-made of an erased settlement goes; the root and its nature stay.</summary>
        void ClearErasedRoot30(SettlementRuntime rt, bool meteor)
        {
            var s = rt.Data;
            s.PlazaLevel = 0;            // the paving goes with the village (only here: never because of fewer people)
            s.PavedRadiusKept = 0f;
            _plazaViews.Remove(s.Id);
            _plazaRadius.Remove(s.Id);
            _pavedRadius.Remove(s.Id);
            foreach (var z in s.Dangers)
            {
                if (z == null) continue;
                if (_dangerObjects.TryGetValue(z.Id, out var den) && den != null) Destroy(den);
                _dangerObjects.Remove(z.Id);
            }
            s.Dangers.Clear();
            // springs and fishing piers were part of the village (their views lived on the root)
            for (int i = rt.Nodes.Count - 1; i >= 0; i--)
            {
                var n = rt.Nodes[i];
                if (n != null && (n.Type == ResourceType.Water || n.Type == ResourceType.Fish)) rt.RemoveNode(n);
            }
            var root = RootOf30(s.Id);
            if (root == null)
            {
                var go = new GameObject("Settlement_" + s.Id + "_" + s.Name);
                go.transform.SetParent(transform, false);
                _roots[s.Id] = go;
                root = go.transform;
            }
            var nature = NatureOf30(rt);
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var c = root.GetChild(i);
                if (c != nature) Destroy(c.gameObject);
            }
            if (!meteor) return;
            float blast = MeteorBlast30(rt);
            s.MeteorBlastRadius = blast;
            for (int i = rt.Nodes.Count - 1; i >= 0; i--)
            {
                var n = rt.Nodes[i];
                if (n != null && SphericalMath.ArcDistance(n.Position, s.Center, _planet.Data.Radius) <= blast) rt.RemoveNode(n);
            }
            ScarNature30(s, nature, blast);
            WildNature.Instance?.AddClearing(s.Center, blast);
            ScorchMark(s.Center, blast);
        }

        void ScarNature30(SettlementData s, Transform nature, float blast)
        {
            if (nature != null) ClearScenery(nature, s.Center, Mathf.Cos(blast / _planet.Data.Radius), 0);
            GroundDetails.HideAround(s.Center, blast, _planet.Data.Radius);
        }

        /// <summary>On loading: the decorator regrows scenery-only trees of an erased settlement; the meteor scar is replayed.</summary>
        void ReapplyErased30()
        {
            foreach (var rt in _runtimes)
            {
                var s = rt.Data;
                if (!s.Erased || s.MeteorBlastRadius <= 0f) continue;
                ScarNature30(s, NatureOf30(rt), s.MeteorBlastRadius);
            }
        }
    }
}
