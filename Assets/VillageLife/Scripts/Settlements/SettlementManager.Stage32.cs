using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Technologies;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 32: the villagers build their fishing docks themselves, and a growing village levels its ground as it grows.
    /// <para>Fishing docks (bug report «рибальські місця повинні будуватись поселенцями за ресурси»): a new village got
    /// three docks for free on the day it was founded. Now it starts without any. When a village by the water has enough
    /// wood in its store, it builds a dock at the nearest free place of its shore: one first (from 3 people, or at once
    /// with «Рибальство»), then one more for every 10 people, at most three. A dock costs 8 wood, taken from the store.
    /// Old saves keep the docks they have.</para>
    /// <para>Level ground (bug report «потрібно вирівнювалась площа біля села коли воно розширюється»): the level ground
    /// was widened only when no level place was left for a new building, so the outskirts (pasture, new houses on the
    /// edge, the cemetery) stood on the old slopes. Now the level ground follows the territory: once a day, while it is
    /// smaller than the village (up to 1.15 x its radius), it widens by one ring, as long as no house would move
    /// (SettlementManager.Terrain28.WidenLevelGround28, the same safe rules).</para>
    /// </summary>
    public sealed partial class SettlementManager
    {
        const float DockWood32 = 8f;
        const int MaxDocks32 = 3;

        /// <summary>Called every game hour from PlanBuildings.</summary>
        void PlanStage32(SettlementRuntime rt)
        {
            if (rt == null || rt.Data == null || rt.Data.Erased) return;
            // Stage 33 (report «щоб поселення автоматично розподіляло роботи»): the community gives out the trades every
            // 6 hours (was once a day), so a newcomer or a new grown-up gets work the same day
            if (((int)(_clock.State.TotalMinutes / 60.0)) % 6 == Mathf.Abs(rt.Data.Id) % 6 && rt.Population >= 3) AutoProfessions30(rt);
            try { PlanFishingDocks32(rt); }
            catch (System.Exception e) { Debug.LogException(e); }
            try { KeepGroundLevel32(rt); }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        void PlanFishingDocks32(SettlementRuntime rt)
        {
            var s = rt.Data;
            int pop = rt.Population;
            if (pop <= 0 || s.OnWater) return;
            bool fishing = TechTree.Has(s, TechId.Fishing);
            if (!fishing && pop < 3) return;
            int docks = 0;
            foreach (var n in rt.Nodes) if (n != null && n.Type == ResourceType.Fish) docks++;
            int wanted = Mathf.Min(MaxDocks32, 1 + pop / 10);
            if (docks >= wanted || s.Stock.Wood < DockWood32) return;
            if (!_roots.TryGetValue(s.Id, out var root) || root == null) return;
            float R = _planet.Data.Radius;
            var shore = SiteSurvey.FindShorePoints(_planet.Data, s.Center, Mathf.Max(30f, s.Radius * 2.5f), 12);
            if (shore.Count == 0) return;
            Vector3 best = Vector3.zero;
            float bestD = float.MaxValue;
            foreach (var p in shore)
            {
                Vector3 spot = ShoreUtil.SnapToShore(_planet.Data, p, 8f, 0.7f);
                if (_planet.Data.IsWater(spot)) continue;
                bool taken = false;
                foreach (var n in rt.Nodes)
                    if (n != null && n.Type == ResourceType.Fish && SphericalMath.ArcDistance(n.Position, spot, R) < 10f) { taken = true; break; }
                if (taken) continue;
                float d = SphericalMath.ArcDistance(spot, s.Center, R);
                if (d < bestD) { bestD = d; best = spot; }
            }
            if (bestD == float.MaxValue) return;
            s.Stock.Wood -= DockWood32;
            WorldDecorator.CreateFishingSpot(root.transform, _planet, CreateNode(rt, ResourceType.Fish, best, 25f, 12f));
            s.HasWater = true;
            Notifications.Post("«" + s.Name + "»: люди збудували рибальський поміст (−" + Mathf.RoundToInt(DockWood32) + " деревини)", best);
        }

        void KeepGroundLevel32(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s.OnWater || rt.Population <= 0) return;
            if (s.LevelRadius > 0f && s.LevelRadius >= s.Radius * 1.1f) return;   // the level ground already covers the village
            WidenLevelGround28(rt);   // once a day at most, never moves a house (its own checks)
        }
    }
}
