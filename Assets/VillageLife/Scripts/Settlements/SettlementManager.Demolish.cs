using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Fix pack 6: the god demolishes a building or a construction site with one click (power «Знести будівлю» in the
    /// «Будівництво» tab, or the building menu). The meteor's removal path is reused (RemoveBuildingCompletely: fire, view,
    /// the worker, the residents' home, the field / well node, the water flag); builders on a site stop; a site gives back the
    /// wood delivered to it, a finished building a quarter of its wood; a dust cloud and a notification.
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Fix pack 6: the building under the click (within its footprint + 2), or null.</summary>
        public BuildingData BuildingNear(Vector3 dir)
        {
            dir.Normalize();
            float rp = _planet.Data.Radius;
            BuildingData best = null;
            float bestD = float.MaxValue;
            foreach (var rt in _runtimes)
            {
                var list = rt.Data.Buildings;
                for (int i = 0; i < list.Count; i++)
                {
                    var b = list[i];
                    if (b == null) continue;
                    float d = SphericalMath.ArcDistance(b.Position, dir, rp);
                    if (d > BuildingCatalog.Footprint(b.Type) * 0.5f + 2f || d >= bestD) continue;
                    bestD = d;
                    best = b;
                }
            }
            return best;
        }

        /// <summary>Fix pack 6: removes the building completely. False (with a message) when it is already gone.</summary>
        public bool GodDemolish(BuildingData b, out string message)
        {
            message = null;
            if (b == null) return false;
            var rt = GetRuntime(b.SettlementId);
            if (rt == null || !rt.Data.Buildings.Contains(b)) { message = "Цієї будівлі вже немає"; return false; }
            string name = b.Name;
            bool site = b.UnderConstruction;
            int homeless = 0;
            foreach (var v in rt.Residents)
            {
                if (v.HomeBuildingId == b.Id) homeless++;
                if (v.TargetBuildingId != b.Id) continue;
                v.TargetBuildingId = -1;   // builders of the site: the brain also drops a missing site
                if (v.Action == ActionType.Build && !v.Possessed) _brain.StopCurrent(v, rt);
            }
            float wood = site ? b.WoodDelivered : BuildingCatalog.WoodCost(b.Type, b.Level) * 0.25f;
            float size = BuildingCatalog.Footprint(b.Type);
            Vector3 at = b.Position.normalized;
            RemoveBuildingCompletely(rt, b);
            _roadsDirty = true;
            if (wood > 0.5f) rt.Stock.Wood += wood;
            // the dust of the fall: a ring of puffs over the footprint
            _planet.TryGetGround(at, out var ground, out _);
            SphericalMath.TangentBasis(at, out var t1, out var t2);
            GestureFx.Dust(ground, at);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                GestureFx.Dust(ground + (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)) * size * 0.35f, at, 0.05f + k * 0.06f);
            }
            AudioManager.PlayAt(AudioManager.Sfx.Stone, ground);
            message = "«" + rt.Data.Name + "»: з волі бога " + (site ? "будову «" + name + "» розібрано" : "«" + name + "» знесено") +
                      " — лишився тільки пил" +
                      (homeless > 0 ? ". Без даху лишилося людей: " + homeless + ", вони шукатимуть нову домівку" : "") +
                      (wood >= 1f ? ". Деревини повернулося на склад: " + Mathf.RoundToInt(wood) : "") + ".";
            return true;
        }
    }
}
