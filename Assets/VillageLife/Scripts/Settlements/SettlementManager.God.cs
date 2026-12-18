using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// What the god can do to the world. Creating people is the core act: the first human founds a settlement,
    /// the next one of the opposite sex nearby becomes the partner, and from there the couple lives on its own.
    /// Other powers help (food, harvest, rain, healing, fertility, inspiration, forests, lightning on predators).
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float JoinDistance = 120f;

        public VillagerData CreateHuman(Vector3 dir, Gender gender, SpeciesDefinition sp, out string message, bool bypassPlanetGate = false)
        {
            dir.Normalize();
            message = null;
            // Stage 90 (report_20261210_112122): require terraforming >= 50% on uninhabitable non-home planets before God spawns humans (bypassed for real rocket colonists!).
            var mp90 = VillageLife.Rocketry.MultiPlanetManager90.Instance;
            if (!bypassPlanetGate && mp90 != null && !mp90.CanSettleCurrentPlanet90(out string whyTerra))
            {
                message = whyTerra;
                return null;
            }
            var near = NearestSettlement(dir, JoinDistance);
            if (_planet.Data.IsWater(dir))
            {
                // Stage 28: next to a village the person appears on its dry ground (or its deck); far from villages a shallow
                // shore water takes a new village on stilts; deep water stays forbidden
                if (near != null) dir = FindLandNear(near.Center, 6f);
                else if (!WaterSiteOk(dir, out string why)) { message = why ?? "Людину не можна створити у воді"; return null; }
            }
            SettlementRuntime rt;
            bool founded = false;
            if (near != null) rt = GetRuntime(near.Id);
            else
            {
                rt = CreateSettlement(dir, null, sp);
                founded = true;
            }
            var v = _factory.Create(rt.Data.Id, sp.Id, gender, 19f + (float)_rng.NextDouble() * 5f, dir);
            v.CreatedByGod = true;
            v.Needs = new[] { 95f, 95f, 95f, 100f, 60f, 95f };
            AddVillager(v, rt);

            // The god gives a partner: pair with the nearest single adult of the opposite sex.
            VillagerData partner = null;
            float best = 40f;
            foreach (var o in rt.Residents)
            {
                if (o == v || !SocialUtil.GodMayPair(v, o) || SpeciesRegistry.Get(o.SpeciesId).StageOf(o.AgeYears) < LifeStage.Adult) continue;   // Stage 28
                float d = SphericalMath.ArcDistance(o.Position, dir, _planet.Data.Radius);
                if (d < best) { best = d; partner = o; }
            }
            if (partner != null)
            {
                SocialUtil.Change(v, partner, 50f);
                Marry(rt, v, partner, false);
                message = "Створено " + (gender == Gender.Male ? "чоловіка " : "жінку ") + v.FirstName + ". " + partner.FirstName + " і " +
                          v.FirstName + " стали парою, тепер вони житимуть разом.";
            }
            else if (founded)
                message = "Створено першу людину: " + v.FullName + ". Поруч виникло поселення «" + rt.Data.Name + "». Створіть їй пару!";
            else
                message = "Створено " + (gender == Gender.Male ? "чоловіка " : "жінку ") + v.FullName + " у поселенні «" + rt.Data.Name + "»";
            return v;
        }

        SettlementRuntime RuntimeNear(Vector3 dir, float max, out string message)
        {
            var s = NearestSettlement(dir, max);
            message = s == null ? "Поруч немає поселення" : null;
            return s != null ? GetRuntime(s.Id) : null;
        }

        public bool GiftFood(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 90f, out message);
            if (rt == null) return false;
            float amount = 12f + rt.Population * 2f;
            rt.Stock.Berries += amount * 0.6f;
            rt.Stock.Fish += amount * 0.4f;
            message = "«" + rt.Data.Name + "» отримало дар: " + amount.ToString("0") + " їжі";
            return true;
        }

        public bool GiftWood(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 90f, out message);
            if (rt == null) return false;
            rt.Stock.Wood += 15f;
            message = "«" + rt.Data.Name + "» отримало 15 деревини";
            return true;
        }

        /// <summary>Stage 30: the god's gift of stone (12), like the gift of wood.</summary>
        public bool GiftStone30(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 90f, out message);
            if (rt == null) return false;
            rt.Stock.Stone += 12f;
            message = "«" + rt.Data.Name + "» отримало 12 каменю";
            return true;
        }

        public bool BlessHarvest(Vector3 dir, float radius, out string message)
        {
            var rt = RuntimeNear(dir, 90f, out message);
            if (rt == null) return false;
            int refilled = 0;
            foreach (var n in rt.Nodes)
            {
                if (n.Infinite || SphericalMath.ArcDistance(n.Position, dir, _planet.Data.Radius) > radius) continue;
                n.Amount = n.MaxAmount;
                refilled++;
            }
            int planted = 0;
            var rng = new System.Random(_rng.Next());
            for (int i = 0; i < 20 && planted < 5; i++)
            {
                Vector3 d = SphericalMath.RandomNearby(dir, radius * 0.7f / _planet.Data.Radius, rng);
                if (_planet.Data.IsWater(d) || rt.NearestNode(d, 2.5f) != null || IsBuiltUp(rt, d)) continue;   // Stage 24: not on built ground
                WorldDecorator.SpawnBerryBush(NatureOf30(rt), _planet, d, rng, CreateNode(rt, ResourceType.Berries, d, 8f, 5f));
                planted++;
            }
            message = "Благословення врожаю: відновлено " + refilled + " джерел їжі та деревини, виросло " + planted + " кущів ягід";
            return true;
        }

        Vector3 _lastPlantedTreeDir81;

        public bool PlantForest(Vector3 dir, out string message)
        {
            // Stage 81: Precision Tree Brush! Plants a single chosen tree type right where the player paints,
            // respecting clean spacing (~3.2u) so players can paint neat alleys, parks & forests (never chaotic random blobs!).
            float R = _planet.Data.Radius;
            Vector3 d = dir.normalized;
            var s = _planet.Data.Sample(d);
            if (s.IsWater)
            {
                message = "Не можна посадити дерево у воді.";
                return false;
            }
            if (_lastPlantedTreeDir81.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(d, _lastPlantedTreeDir81, R) < 3.1f)
            {
                message = null;
                return false; // Wait until brush moves >= 3.1 units for neat spacing!
            }

            var rt = RuntimeNear(d, 110f, out _);
            if (rt != null)
            {
                if (rt.NearestNode(d, 2.9f) != null || SphericalMath.ArcDistance(d, rt.Camp, R) < 6.5f)
                { message = null; return false; }
                foreach (var b in rt.Data.Buildings)
                    if (b != null && SphericalMath.ArcDistance(d, b.Position, R) < 4.2f)
                    { message = "Занадто близько до будівлі."; return false; }
                if (IsBuiltUp(rt, d) || StatueBlocks27(rt, d, 3.0f))
                { message = "Тут забудова або площа."; return false; }
            }

            Transform parent = rt != null ? NatureOf30(rt) : _planet.transform;
            var rng = new System.Random(_rng.Next());
            var biome = s.Biome == Biome.Desert || s.Biome == Biome.Beach ? Biome.Grassland : s.Biome;
            int chosenKind = VillageLife.God.GodPowers.ForestTreeKind81;

            ResourceNode node = rt != null ? CreateNode(rt, ResourceType.Wood, d, 26f, 1.4f) : new ResourceNode { Type = ResourceType.Wood, Position = d, Amount = 26f, MaxAmount = 26f };
            if (chosenKind > 0) node.Flora = chosenKind;
            WorldDecorator.SpawnTree(parent, _planet, d, rng, node, biome);
            _lastPlantedTreeDir81 = d;

            string treeLabel = chosenKind > 0 ? FloraInfo.Name(chosenKind) : "Дерево";
            message = "Посаджено: " + treeLabel;
            return true;
        }

        /// <summary>Stage 81 + 82 (report 094527): protect only villager-planted crops, Garden orchards &amp; Groves40 — allow clearing wild/standalone fruit trees!</summary>
        bool IsVillagerPlantedTree81(SettlementRuntime rt, ResourceNode n)
        {
            if (n == null) return false;
            if (n.Crop >= 0) return true;
            var s = rt != null ? rt.Data : null;
            if (s != null && IsGrovePlot40(s, n.Id)) return true;
            return IsInsideVillagerGroveOrGarden81(rt, n.Position);
        }

        bool IsInsideVillagerGroveOrGarden81(SettlementRuntime rt, Vector3 dir)
        {
            var s = rt != null ? rt.Data : null;
            if (s == null || _planet == null) return false;
            float R = _planet.Data.Radius;
            if (s.Groves40 != null)
            {
                for (int g = 0; g < s.Groves40.Count; g++)
                {
                    var gr = s.Groves40[g];
                    if (gr != null && SphericalMath.ArcDistance(gr.Center, dir, R) <= gr.Radius + 1.5f) return true;
                }
            }
            if (s.Buildings != null)
            {
                for (int b = 0; b < s.Buildings.Count; b++)
                {
                    var bd = s.Buildings[b];
                    if (bd != null && bd.Type == VillageLife.Buildings.BuildingType.Garden && SphericalMath.ArcDistance(bd.Position, dir, R) <= VillageLife.Buildings.BuildingCatalog.Footprint(VillageLife.Buildings.BuildingType.Garden) + 1.4f)
                        return true;
                }
            }
            return false;
        }

        int ClearSettlementNatureInRadius81(Vector3 center, float radius)
        {
            float R = _planet.Data.Radius;
            int removed = 0;
            GroundDetails.HideAround(center, radius, R);

            for (int rIdx = 0; rIdx < _runtimes.Count; rIdx++)
            {
                var rt = _runtimes[rIdx];
                if (rt == null) continue;
                if (SphericalMath.ArcDistance(center, rt.Camp, R) > rt.Radius * 3.5f + radius + 35f) continue;

                if (rt.Nodes != null)
                {
                    for (int i = rt.Nodes.Count - 1; i >= 0; i--)
                    {
                        var n = rt.Nodes[i];
                        if (n == null) continue;
                        if (n.Type != ResourceType.Wood && n.Type != ResourceType.Berries && n.Type != ResourceType.Stone) continue;
                        // NEVER clear trees planted by villagers (orchard Gardens, Groves40, crops)
                        if (IsVillagerPlantedTree81(rt, n)) continue;
                        if (SphericalMath.ArcDistance(n.Position, center, R) <= radius)
                        {
                            n.Amount = 0f;
                            rt.Nodes.RemoveAt(i);
                            removed++;
                        }
                    }
                }

                var nature = NatureOf30(rt);
                if (nature == null && _roots.TryGetValue(rt.Data.Id, out var rGo) && rGo != null)
                    nature = rGo.transform.Find("Nature");
                if (nature != null)
                {
                    var gd = nature.GetComponentInChildren<GroundDetails>(true);
                    if (gd != null) gd.HideCleared81(p => SphericalMath.ArcDistance(p, center, R) <= radius);

                    for (int i = nature.childCount - 1; i >= 0; i--)
                    {
                        var ch = nature.GetChild(i);
                        if (ch == null || ch.GetComponent<GroundDetails>() != null) continue;
                        // NEVER destroy villager-planted trees (Garden orchards, Groves40 stone-ringed groves, crops)
                        var rnv = ch.GetComponent<ResourceNodeView>();
                        if (rnv != null && rnv.Node != null && IsVillagerPlantedTree81(rt, rnv.Node)) continue;
                        Vector3 chDir = _planet.DirectionOf(ch.position);
                        if (IsInsideVillagerGroveOrGarden81(rt, chDir)) continue;
                        if (SphericalMath.ArcDistance(chDir, center, R) <= radius + 1.2f)
                        {
                            UnityEngine.Object.Destroy(ch.gameObject);
                            removed++;
                        }
                    }
                }
            }

            // Also remove any standalone planet-parented wild trees outside settlements
            for (int i = _planet.transform.childCount - 1; i >= 0; i--)
            {
                var ch = _planet.transform.GetChild(i);
                if (ch == null) continue;
                var rnv = ch.GetComponent<ResourceNodeView>();
                if (rnv == null) continue;
                if (rnv.Node != null && rnv.Node.Crop >= 0) continue;
                if (SphericalMath.ArcDistance(_planet.DirectionOf(ch.position), center, R) <= radius)
                {
                    UnityEngine.Object.Destroy(ch.gameObject);
                    removed++;
                }
            }
            return removed;
        }

        public bool ClearNatureArea81(Vector3 dir, float radius, out string message)
        {
            Vector3 center = dir.normalized;
            int removed = 0;

            // 1. Clear wild trees, bushes, rocks & ground details permanently (persisted in save via WildClearings; +1.8u margin catches edge boulders/trees)
            float effectiveR = radius + 1.8f;
            if (WildNature.Instance != null)
            {
                WildNature.Instance.AddClearing(center, effectiveR);
                removed++;
            }

            // 2. Clear settlement wild nature & GroundDetails while strictly preserving villager-planted trees (Gardens & Groves)
            removed += ClearSettlementNatureInRadius81(center, effectiveR);

            message = removed > 0 ? "Територію очищено від дикої рослинності та каменів (дерева, посаджені людьми, збережено)." : null;
            return removed > 0;
        }

        /// <summary>Stage 81: replays saved WildClearings onto settlement nature &amp; GroundDetails on load so cleared land NEVER grows back after reload!</summary>
        public void ApplySavedClearings81(System.Collections.Generic.List<WildClearing30> clearings)
        {
            if (clearings == null || clearings.Count == 0 || _planet == null) return;
            for (int i = 0; i < clearings.Count; i++)
            {
                var c = clearings[i];
                if (c != null && c.Radius > 0f)
                    ClearSettlementNatureInRadius81(c.Center.normalized, c.Radius);
            }
        }

        public int Heal(Vector3 dir, float radius)
        {
            int n = 0;
            foreach (var v in _villagerList)
            {
                if (SphericalMath.ArcDistance(v.Position, dir, _planet.Data.Radius) > radius) continue;
                v.Health = 100f;
                v.SetNeed(NeedType.Food, v.Need(NeedType.Food) + 40f);
                v.SetNeed(NeedType.Water, v.Need(NeedType.Water) + 40f);
                v.SetNeed(NeedType.Rest, 100f);
                v.SetNeed(NeedType.Safety, 100f);
                v.Happiness = Mathf.Min(100f, v.Happiness + 20f);
                n++;
            }
            return n;
        }

        public int BlessFertility(Vector3 dir, float radius)
        {
            int n = 0;
            foreach (var rt in _runtimes)
                foreach (var v in rt.Residents)
                {
                    if (!v.Alive || v.Gender != Gender.Female || SphericalMath.ArcDistance(v.Position, dir, _planet.Data.Radius) > radius) continue;
                    var sp = SpeciesRegistry.Get(v.SpeciesId);
                    if (v.Pregnant) { v.PregnancyYears = Mathf.Max(v.PregnancyYears, sp.PregnancyYears * 0.9f); n++; }
                    else if (v.IsMarried) { v.BirthCooldownYears = 0f; if (TryConceive(rt, v, sp, 10f)) n++; }
                    else if (TryBlessedConception(rt, v, sp)) n++;   // Fix pack 6: a single adult woman: no husband needed, no father
                }
            return n;
        }

        public int Inspire(Vector3 dir, float radius)
        {
            int n = 0;
            double until = _clock.State.TotalMinutes + SimulationTime.MinutesPerDay;
            foreach (var v in _villagerList)
            {
                if (SphericalMath.ArcDistance(v.Position, dir, _planet.Data.Radius) > radius) continue;
                v.InspiredUntil = until;
                v.Happiness = Mathf.Min(100f, v.Happiness + 10f);
                n++;
            }
            return n;
        }

        /// <summary>Lets children in the area grow up faster (+3 years).</summary>
        public int Grow(Vector3 dir, float radius)
        {
            int n = 0;
            foreach (var v in _villagerList)
            {
                if (v.AgeYears >= 16f || SphericalMath.ArcDistance(v.Position, dir, _planet.Data.Radius) > radius) continue;
                v.AgeYears = Mathf.Min(16f, v.AgeYears + 3f);
                n++;
            }
            return n;
        }

        public bool Smite(Vector3 dir, out string message)
        {
            message = "Поруч немає хижаків";
            foreach (var rt in _runtimes)
            {
                for (int i = rt.Data.Dangers.Count - 1; i >= 0; i--)
                {
                    var z = rt.Data.Dangers[i];
                    if (SphericalMath.ArcDistance(z.Center, dir, _planet.Data.Radius) > z.Radius + 12f) continue;
                    rt.Data.Dangers.RemoveAt(i);
                    if (_dangerObjects.TryGetValue(z.Id, out var go) && go != null) Destroy(go);
                    _dangerObjects.Remove(z.Id);
                    message = "Блискавка вигнала вовків із лігва біля «" + rt.Data.Name + "». Тепер там безпечно.";
                    return true;
                }
            }
            return false;
        }

        public bool SendRain(Vector3 dir, out string message)
        {
            var rt = RuntimeNear(dir, 120f, out message);
            if (rt == null) return false;
            rt.Data.RainMinutesLeft = Mathf.Max(rt.Data.RainMinutesLeft, 240f);
            foreach (var v in rt.Residents) v.SetNeed(NeedType.Water, v.Need(NeedType.Water) + 50f);
            message = "Над «" + rt.Data.Name + "» пішов благодатний дощ";
            return true;
        }
    }
}
