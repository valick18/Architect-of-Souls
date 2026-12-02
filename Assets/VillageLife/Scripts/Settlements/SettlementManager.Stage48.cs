using System.Collections.Generic;
using UnityEngine;
using VillageLife.Animals;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 48: WoodYard & MaterialYard auto-planning, multiple Storehouses, guaranteed Stone mining nodes,
    /// livestock feeding with human food priority, animal carcass butchering, proactive inter-building stone paths,
    /// adjacent friendly settlement merging, anti-stuck villager watchdog, real supply/demand economy,
    /// tidy outskirts, tree clearing around houses, and Shipbuilding &amp; maritime colonization.
    /// </summary>
    public sealed partial class SettlementManager
    {
        readonly Dictionary<int, Vector3> _lastPos48 = new Dictionary<int, Vector3>();
        readonly Dictionary<int, int> _stuckCount48 = new Dictionary<int, int>();
        readonly Dictionary<int, GameObject> _pathNodes48 = new Dictionary<int, GameObject>();
        readonly Dictionary<int, float> _lastTidyRadius50 = new Dictionary<int, float>();

        sealed class SailingShip48
        {
            public int OriginSettlementId;
            public string OriginName;
            public Vector3 Position;
            public Vector3 HomeHarbor;
            public Vector3 TargetShore;
            public Vector3 SmoothFwd;
            public int SteerSign;
            public float SteerHold;
            public string SpeciesId;
            public GameObject View;
            public GameObject ColonistsHolder;
            public bool Returning;
            public float SailHours;
        }
        readonly List<SailingShip48> _ships48 = new List<SailingShip48>();

        /// <summary>True while this settlement's sailing ship is currently out at sea (hides moored ship at the dock).</summary>
        public bool HasShipAtSea74(int settlementId)
        {
            for (int i = 0; i < _ships48.Count; i++)
                if (_ships48[i] != null && _ships48[i].OriginSettlementId == settlementId) return true;
            return false;
        }

        void HourlyStage48(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s == null || s.Erased || rt.Population <= 0) return;

            // Stage 54: emergency famine safeguard so settlements never suddenly starve when FoodPriority was left on Low
            if (s.Stock.Food < rt.Population * 0.45f && s.FoodPriority < VillageLife.Jobs.TaskPriority.High)
                s.FoodPriority = VillageLife.Jobs.TaskPriority.High;

            EnsureStoneNodes48(rt);
            FeedLivestock48(rt);
            ButcherCarcasses48(rt);
            UnstickVillagers48(rt);
            TickEconomy48(rt);
            TickWinterHeating82(rt);
            AutoPlanStorageAndShipyard48(rt);

            // Periodic checks (spread across settlements by Id)
            int hour = _clock != null ? (int)(_clock.State.TotalMinutes / 60.0) : 0;
            if ((hour + s.Id) % 6 == 0)
            {
                BuildInterBuildingPaths48(rt);
                CheckAdjacentMerge48(rt);
                TidyOutskirts48(rt);
            }
            if ((hour + s.Id) % 4 == 0)
            {
                TryLaunchColonyShip48(rt);
            }
        }

        /// <summary>Called from SettlementManager.Update to smoothly sail active ships across oceans (round-trip).</summary>
        void TickShips48(float dt)
        {
            if (_ships48.Count == 0 || _planet == null) return;
            float effSpeed = _clock != null ? _clock.EffectiveSpeed : 1f;
            if (effSpeed <= 0.001f || dt <= 1e-6f) return;   // Stage 71: respect pause cleanly
            float R = _planet.Data.Radius;
            float stepDist = 5.5f * Mathf.Min(effSpeed, 24f) * Mathf.Min(dt, 0.05f);
            for (int i = _ships48.Count - 1; i >= 0; i--)
            {
                var sh = _ships48[i];
                float dist = SphericalMath.ArcDistance(sh.Position, sh.TargetShore, R);
                if (dist <= 2.8f || sh.SailHours > 240f)
                {
                    if (!sh.Returning)
                    {
                        // Outbound leg complete: disembark colonists and found overseas colony!
                        if (!_planet.Data.IsWater(sh.TargetShore) && NearestSettlement(sh.TargetShore, 36f) == null)
                        {
                            var sp = SpeciesRegistry.Get(sh.SpeciesId);
                            var founderM = CreateHuman(sh.TargetShore, Gender.Male, sp, out _);
                            var founderF = CreateHuman(SphericalMath.Rotate(sh.TargetShore, Vector3.up, 1.5f / R), Gender.Female, sp, out _);
                            if (founderM != null)
                            {
                                var ns = GetSettlement(founderM.SettlementId);
                                if (ns != null)
                                {
                                    ns.Stock.Wood += 24f;
                                    ns.Stock.Berries += 35f;
                                    Notifications.Post("Корабель із «" + sh.OriginName + "» досяг нових берегів і заснував заморське поселення «" + ns.Name + "»!", sh.TargetShore);
                                }
                            }
                        }
                        // Stage 71: colonists stepped ashore — turn the ship around cleanly and sail BACK to home harbor!
                        if (sh.ColonistsHolder != null) sh.ColonistsHolder.SetActive(false);
                        if (sh.HomeHarbor.sqrMagnitude > 0.5f && SphericalMath.ArcDistance(sh.Position, sh.HomeHarbor, R) > 4f)
                        {
                            sh.Returning = true;
                            sh.TargetShore = sh.HomeHarbor;
                            sh.SailHours = 0f;
                            sh.SteerSign = 0;
                            sh.SteerHold = 0f;
                            Vector3 waterBack = ShoreUtil.SnapToShore(_planet.Data, sh.Position, 12f, -3.5f);
                            if (_planet.Data.IsWater(waterBack)) sh.Position = waterBack.normalized;
                            sh.SmoothFwd = SphericalMath.ProjectTangent(sh.TargetShore - sh.Position, sh.Position, Vector3.forward).normalized;
                            continue;
                        }
                    }
                    else
                    {
                        Notifications.Post("Корабель повернувся до порту «" + sh.OriginName + "» після морського плавання.", sh.HomeHarbor);
                    }

                    if (sh.View != null) Destroy(sh.View);
                    _ships48.RemoveAt(i);
                    continue;
                }

                // Stage 71 (report 143612): stable tangent heading — never jitters from tiny Vector3 diffs or flips left/right!
                Vector3 up = sh.Position.normalized;
                Vector3 toTarget = SphericalMath.ProjectTangent(sh.TargetShore - up, up, Vector3.forward);
                if (toTarget.sqrMagnitude < 1e-8f) { sh.SailHours = 999f; continue; }
                Vector3 moveDir = toTarget.normalized;
                float move = Mathf.Min(dist, stepDist);
                Vector3 lookAhead = SphericalMath.Rotate(up, moveDir, Mathf.Min(dist, Mathf.Max(move, 2.5f)) / R);

                if (dist > 4.5f && !_planet.Data.IsWater(lookAhead))
                {
                    // Commit to one steering side (left or right) for 1.2s so the ship glides smoothly around headlands
                    if (sh.SteerSign == 0 || sh.SteerHold <= 0f)
                    {
                        Vector3 leftDir = Quaternion.AngleAxis(60f, up) * moveDir;
                        Vector3 rightDir = Quaternion.AngleAxis(-60f, up) * moveDir;
                        bool okL = _planet.Data.IsWater(SphericalMath.Rotate(up, leftDir, 3.0f / R));
                        bool okR = _planet.Data.IsWater(SphericalMath.Rotate(up, rightDir, 3.0f / R));
                        if (okL && !okR) sh.SteerSign = 1;
                        else if (okR && !okL) sh.SteerSign = -1;
                        else if (okL && okR) sh.SteerSign = sh.SteerSign != 0 ? sh.SteerSign : 1;
                        else { sh.SailHours = 999f; continue; }
                        sh.SteerHold = 1.2f;
                    }
                    moveDir = (Quaternion.AngleAxis(60f * sh.SteerSign, up) * moveDir).normalized;
                }
                else if (sh.SteerHold > 0f)
                {
                    sh.SteerHold -= dt;
                    if (sh.SteerHold <= 0f) sh.SteerSign = 0;
                }

                Vector3 next = SphericalMath.Rotate(up, moveDir, move / R).normalized;
                sh.Position = next;
                sh.SailHours += dt * 0.5f * Mathf.Min(effSpeed, 8f);

                // Smoothly rotate bow (+Z) into the direction of travel so the ship NEVER sails backward or jitters
                Vector3 desiredFwd = SphericalMath.ProjectTangent(moveDir, next, Vector3.forward).normalized;
                if (sh.SmoothFwd.sqrMagnitude < 1e-5f) sh.SmoothFwd = desiredFwd;
                else
                {
                    Vector3 curTan = SphericalMath.ProjectTangent(sh.SmoothFwd, next, desiredFwd).normalized;
                    sh.SmoothFwd = Vector3.Slerp(curTan, desiredFwd, Mathf.Clamp01(dt * 4.5f)).normalized;
                }

                if (sh.View != null)
                {
                    float bob = Mathf.Sin(Time.time * 2.0f + sh.OriginSettlementId) * 0.05f;
                    float roll = Mathf.Sin(Time.time * 1.4f + sh.OriginSettlementId * 1.7f) * 2.8f;
                    float pitch = Mathf.Cos(Time.time * 1.7f + sh.OriginSettlementId) * 1.8f;
                    // Stage 71 (report 150756): sit genuinely IN the water at the hull's waterline, never floating above the surface!
                    Vector3 pos = _planet.Center + next * (_planet.Data.SurfaceRadius(next) - 0.18f + bob);
                    Quaternion baseRot = Quaternion.LookRotation(sh.SmoothFwd, next);
                    sh.View.transform.SetPositionAndRotation(pos, baseRot * Quaternion.Euler(pitch, 0f, roll));
                }
            }
        }

        void TryLaunchColonyShip48(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (rt.Population < 10 || !TechTree.Has(s, TechId.Shipbuilding) || _ships48.Count >= 6 || _settlements.Count >= 28) return;
            if (s.Stock.Wood < 12f) return;
            BuildingData shipyard = null;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i] != null && s.Buildings[i].Type == BuildingType.Shipyard && s.Buildings[i].Usable && !s.Buildings[i].Burned)
                { shipyard = s.Buildings[i]; break; }
            if (shipyard == null) return;
            // Already has a ship at sea from this settlement?
            for (int i = 0; i < _ships48.Count; i++) if (_ships48[i].OriginSettlementId == s.Id) return;

            // Stage 69: robustly find harbor water near the Shipyard (up to 28 units in 8 directions)
            Vector3 launch = ShoreUtil.SnapToShore(_planet.Data, shipyard.Position, 20f, -2.5f);
            if (!_planet.Data.IsWater(launch))
            {
                float R = _planet.Data.Radius;
                Vector3 up = shipyard.Position.normalized;
                Vector3 t1 = SphericalMath.ProjectTangent(Vector3.right, up, Vector3.forward).normalized;
                Vector3 t2 = Vector3.Cross(up, t1).normalized;
                for (float d = 4f; d <= 28f && !_planet.Data.IsWater(launch); d += 4f)
                {
                    for (int a = 0; a < 8; a++)
                    {
                        float ang = a * Mathf.PI * 0.25f;
                        Vector3 p = SphericalMath.Rotate(up, t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang), d / R);
                        if (_planet.Data.IsWater(p)) { launch = p; break; }
                    }
                }
            }
            if (!_planet.Data.IsWater(launch)) return;

            // Stage 69 + 82 (report 103119): cast 16 radial ocean rays to find uninhabited colony shores, OR if all nearby
            // coasts are settled, launch a lively maritime trade/fishing voyage across open water and back!
            Vector3 target = Vector3.zero;
            bool isTradeVoyage = false;
            {
                float R = _planet.Data.Radius;
                Vector3 lUp = launch.normalized;
                Vector3 lt1 = SphericalMath.ProjectTangent(Vector3.right, lUp, Vector3.forward).normalized;
                Vector3 lt2 = Vector3.Cross(lUp, lt1).normalized;
                int startRay = Random.Range(0, 16);
                Vector3 fallbackSea = Vector3.zero;
                float bestSeaDist = 0f;
                for (int ri = 0; ri < 16 && target.sqrMagnitude < 0.5f; ri++)
                {
                    float ang = ((startRay + ri) % 16) * (Mathf.PI * 2f / 16f);
                    Vector3 dir = lt1 * Mathf.Cos(ang) + lt2 * Mathf.Sin(ang);
                    // Step across open water from 10u up to 220u until hitting dry uninhabited land >= 45u from origin
                    for (float dist = 10f; dist <= 220f; dist += 6f)
                    {
                        Vector3 p = SphericalMath.Rotate(lUp, dir, dist / R);
                        if (_planet.Data.IsWaterRaw(p))
                        {
                            if (dist >= 32f && dist <= 95f && dist > bestSeaDist) { bestSeaDist = dist; fallbackSea = p; }
                            continue;
                        }
                        if (dist >= 45f && NearestSettlement(p, 38f) == null)
                        {
                            target = p;
                        }
                        break; // hit land along this ray
                    }
                }
                if (target.sqrMagnitude < 0.5f && fallbackSea.sqrMagnitude > 0.5f)
                {
                    target = fallbackSea;
                    isTradeVoyage = true;
                }
            }
            if (target.sqrMagnitude < 0.5f) return;

            if (!isTradeVoyage) s.Stock.Wood = Mathf.Max(0f, s.Stock.Wood - 12f);
            // Stage 74 (reports 141701, 141720): use upgraded ShipDetailed74 (no flat coin wheel or sticking-out pole!)
            var go = BlenderModelLoader72.TrySpawn("Models/ShipDetailed74", "Ship48_" + s.Name, transform)
                     ?? AssetLibrary.Ship48().Spawn("Ship48_" + s.Name, transform);
            var colonistsHolder = SpawnShipCrew69(go.transform, rt);
            var ship = new SailingShip48
            {
                OriginSettlementId = s.Id,
                OriginName = s.Name,
                Position = launch.normalized,
                HomeHarbor = launch.normalized,
                TargetShore = target.normalized,
                SpeciesId = rt.Residents.Count > 0 ? rt.Residents[0].SpeciesId : null,
                View = go,
                ColonistsHolder = colonistsHolder,
                Returning = false
            };
            _ships48.Add(ship);
            Notifications.Post(isTradeVoyage
                ? Loc.T("«" + s.Name + "»: з верфі вийшов вітрильник у морське плавання!", "«" + s.Name + "»: a sailing ship departed the Shipyard on a sea voyage!")
                : "«" + s.Name + "»: з верфі зійшов вітрильник із колоністами на пошуки нових земель!", shipyard.Position);
        }

        /// <summary>Stage 71: places real CharacterBuilder villagers (helmsman + 2 colonists) standing on the ship deck.</summary>
        static GameObject SpawnShipCrew69(Transform shipRoot, SettlementRuntime rt)
        {
            if (shipRoot == null) return null;
            var colonistsGo = new GameObject("ShipColonists");
            colonistsGo.transform.SetParent(shipRoot, false);

            // Pick real adult residents from the origin settlement so the ship crew matches the settlement's race, clothes & faces!
            VillagerData captain = null, colA = null, colB = null;
            if (rt != null && rt.Residents != null)
            {
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v == null || !v.Alive || v.AgeYears < 16f) continue;
                    if (captain == null) captain = v;
                    else if (colA == null && v.Gender == Gender.Male) colA = v;
                    else if (colB == null && v.Gender == Gender.Female) colB = v;
                    if (captain != null && colA != null && colB != null) break;
                }
                if (colA == null) colA = captain;
                if (colB == null) colB = captain;
            }

            // 1. Helmsman / Captain at the quarterdeck steering wheel (stays aboard for the return voyage!)
            SpawnDeckPerson71(shipRoot, captain, "ShipCaptain", new Vector3(0f, 1.25f, -1.22f), 0f);
            // 2. Two colonists on the open deck (Stage 74 report 164944: positioned cleanly clear of both masts and sails!)
            SpawnDeckPerson71(colonistsGo.transform, colA, "ShipColonistA", new Vector3(-0.58f, 0.78f, 1.05f), 14f);
            SpawnDeckPerson71(colonistsGo.transform, colB, "ShipColonistB", new Vector3(0.58f, 0.78f, -0.45f), -16f);

            return colonistsGo;
        }

        static void SpawnDeckPerson71(Transform parent, VillagerData v, string name, Vector3 localPos, float yaw)
        {
            if (parent == null || v == null) return;
            var holder = new GameObject(name);
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            holder.transform.localScale = Vector3.one * 0.72f;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            try { CharacterBuilder.Build(holder.transform, v, sp.StageOf(v.AgeYears), sp); }
            catch { }
        }

        void AutoPlanStorageAndShipyard48(SettlementRuntime rt)
        {
            var s = rt.Data;
            int stores = 0, farms = 0;
            bool hasWoodYard = false, hasMatYard = false, hasShipyard = false, busy = false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.Burned) continue;
                if (b.UnderConstruction && !b.OrderedByGod && b.OwnerFamilyId < 0) busy = true;
                if (b.Type == BuildingType.Storehouse) stores++;
                else if (b.Type == BuildingType.Farm) farms++;
                else if (b.Type == BuildingType.WoodYard) hasWoodYard = true;
                else if (b.Type == BuildingType.MaterialYard) hasMatYard = true;
                else if (b.Type == BuildingType.Shipyard) hasShipyard = true;
            }
            if (busy) return;

            // Stage 50: food-security auto-farm scaling for large cities so 100+ population cities don't starve
            int wantFarms = Mathf.Clamp(rt.Population / 12, 1, 14);
            if (rt.Population >= 24 && farms < wantFarms && s.Stock.Food < rt.Population * 0.9f && s.Stock.Wood >= 8f && TechTree.Has(s, TechId.Farming))
            {
                var spot = FindBuildingSpot(rt, BuildingType.Farm);
                if (spot.HasValue) { PlaceBuilding(rt, BuildingType.Farm, spot.Value, false); return; }
            }

            // 1. Early WoodYard so logs are neatly stored off the central square
            if (!hasWoodYard && rt.Population >= 4 && s.Stock.Wood >= 10f)
            {
                var spot = FindBuildingSpot(rt, BuildingType.WoodYard);
                if (spot.HasValue) { PlaceBuilding(rt, BuildingType.WoodYard, spot.Value, false); return; }
            }
            // 2. Multiple Storehouses for growing settlements (1 per 25 people, up to 4)
            int wantStores = Mathf.Clamp(1 + rt.Population / 25, 1, 4);
            if (stores < wantStores && rt.Population >= 8 && s.Stock.Wood >= 16f && TechTree.Has(s, TechId.Storage))
            {
                var spot = FindBuildingSpot(rt, BuildingType.Storehouse);
                if (spot.HasValue) { PlaceBuilding(rt, BuildingType.Storehouse, spot.Value, false); return; }
            }
            // 3. Visual MaterialYard once Masonry or Brickmaking is unlocked
            if (!hasMatYard && rt.Population >= 12 && s.Stock.Wood >= 18f && BuildingCatalog.Unlocked(BuildingType.MaterialYard, s))
            {
                var spot = FindBuildingSpot(rt, BuildingType.MaterialYard);
                if (spot.HasValue) { PlaceBuilding(rt, BuildingType.MaterialYard, spot.Value, false); return; }
            }
            // 4. Coastal Shipyard once Shipbuilding is researched (Stage 51 + 69 + 74 report 141749: keep Shipyard & moored ship clear of houses!)
            if (!hasShipyard && rt.Population >= 10 && s.Stock.Wood >= 18f && TechTree.Has(s, TechId.Shipbuilding))
            {
                var shore = SiteSurvey.FindShorePoints(_planet.Data, s.Center, Mathf.Max(55f, s.Radius * 3.0f), 20);
                Vector3 bestShore = default;
                float R = _planet.Data.Radius;
                for (int si = 0; si < shore.Count; si++)
                {
                    bool clear = true;
                    for (int bi = 0; bi < s.Buildings.Count; bi++)
                    {
                        var bb = s.Buildings[bi];
                        if (bb != null && SphericalMath.ArcDistance(shore[si], bb.Position, R) < 9.5f) { clear = false; break; }
                    }
                    if (clear) { bestShore = shore[si]; break; }
                }
                if (bestShore.sqrMagnitude > 0.5f)
                {
                    PlaceBuilding(rt, BuildingType.Shipyard, bestShore, false);
                    Notifications.Post("«" + s.Name + "»: на березі закладено Верф для будівництва кораблів!", bestShore);
                }
            }
        }

        /// <summary>Stage 48: guarantees every settlement has accessible Stone nodes nearby so miners always harvest stone.</summary>
        void EnsureStoneNodes48(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (rt.Population < 4) return;
            int stoneCount = 0;
            float R = _planet.Data.Radius;
            for (int i = 0; i < rt.Nodes.Count; i++)
            {
                var n = rt.Nodes[i];
                if (n != null && n.Type == ResourceType.Stone && SphericalMath.ArcDistance(n.Position, s.Center, R) <= Mathf.Max(45f, rt.Radius * 2.2f))
                {
                    stoneCount++;
                    if (n.Amount < 4f) n.Amount = Mathf.Min(n.MaxAmount, n.Amount + 2f);
                }
            }
            if (stoneCount < 2)
            {
                if (FindFreeSpot(rt, Mathf.Max(10f, rt.Radius * 0.65f), Mathf.Max(22f, rt.Radius * 1.45f), 2.5f, out var spot))
                {
                    CreateNode(rt, ResourceType.Stone, spot, 16f, 3.5f);
                }
            }
        }

        /// <summary>Stage 48: feeds tame animals ONLY when humans have a healthy food surplus (humans always have strict priority).</summary>
        void FeedLivestock48(SettlementRuntime rt)
        {
            var s = rt.Data;
            var am = AnimalManager.Instance;
            if (am == null) return;
            float humanReserve = rt.Population * 2.5f;
            if (s.Stock.Food <= humanReserve) return;   // strict human food priority!
            int tameCount = 0;
            foreach (var a in am.Animals)
                if (a != null && a.Alive && a.Tame && a.OwnerSettlementId == s.Id) tameCount++;
            if (tameCount <= 0) return;
            if (s.Stock.TakeFood(out _))
            {
                // Well-fed livestock produce bonus milk, eggs & wool
                s.Stock.Milk += tameCount * 0.08f;
                s.Stock.Eggs += tameCount * 0.06f;
                s.Stock.Wool += tameCount * 0.04f;
            }
        }

        /// <summary>Stage 48: hunters/adults butcher nearby dead animal carcasses into meat.</summary>
        void ButcherCarcasses48(SettlementRuntime rt)
        {
            var am = AnimalManager.Instance;
            if (am == null) return;
            var s = rt.Data;
            float R = _planet.Data.Radius;
            foreach (var a in am.Animals)
            {
                if (a == null || a.Alive || a.State != AnimalState.Dead) continue;
                if (SphericalMath.ArcDistance(a.Position, s.Center, R) > Mathf.Max(30f, rt.Radius * 2f)) continue;
                // Find a nearby living adult villager to butcher it
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v == null || !v.Alive || IsRoyalFamily42(v, s)) continue;
                    if (SphericalMath.ArcDistance(v.Position, a.Position, R) <= 8f)
                    {
                        float meat = Mathf.Max(2f, a.Info.Meat);
                        s.Stock.Meat += meat;
                        a.DiedAt = am.NowMinutes - 10000.0;   // mark carcass cleaned up
                        var view = GetView(v.Id);
                        if (view != null)
                            FloatingText.Spawn(view.transform.position + view.transform.up * 2f, view.transform.up, "+" + meat.ToString("0") + " м'яса", new Color(0.95f, 0.55f, 0.45f), 14, 0f, 1.5f);
                        break;
                    }
                }
            }
        }

        /// <summary>Stage 48 + 49: universal anti-stuck &amp; water-rescue watchdog so no villager walks on water or freezes.</summary>
        void UnstickVillagers48(SettlementRuntime rt)
        {
            float R = _planet.Data.Radius;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive || v.Possessed || v.Carried || v.Undertaker || v.CampaignId != 0) continue;

                // Stage 49: immediately rescue any villager who stepped onto water (never walk/get stuck on water!)
                if (_planet.Data.IsWater(v.Position))
                {
                    Vector3 dry = FindLandNear(v.Position, 10f);
                    if (_planet.Data.IsWater(dry)) dry = rt.Camp;
                    v.Position = dry;
                    v.PreviousPosition = dry;
                    v.Destination = dry;
                    v.HoldUntil = 0;
                    v.Action = ActionType.Idle;
                    v.Phase = ActionPhase.Performing;
                    _brain.StopCurrent(v, rt);
                    _stuckCount48[v.Id] = 0;
                    _lastPos48[v.Id] = dry;
                    continue;
                }

                // Stage 53: villagers who own a home sleep INDOORS at home, never lying out on the street!
                if (v.Action == ActionType.Sleep && v.Phase == ActionPhase.Performing && v.HomeBuildingId >= 0)
                {
                    var home = rt.GetBuilding(v.HomeBuildingId);
                    if (home != null && home.Usable && !home.Burned && SphericalMath.ArcDistance(v.Position, home.Position, R) > 3.5f)
                    {
                        v.Position = home.Position;
                        v.PreviousPosition = home.Position;
                        v.Destination = home.Position;
                    }
                    _stuckCount48.Remove(v.Id);
                    _lastPos48[v.Id] = v.Position;
                    continue;
                }

                // Stage 53: prevent crowds from getting trapped spinning inside fenced Gardens (Сад)
                for (int bi = 0; bi < rt.Data.Buildings.Count; bi++)
                {
                    var b = rt.Data.Buildings[bi];
                    if (b == null || b.Type != BuildingType.Garden || b.Burned) continue;
                    if (SphericalMath.ArcDistance(v.Position, b.Position, R) < BuildingCatalog.Footprint(b.Type) - 0.1f)
                    {
                        // Relocate tired/hungry/crowded villagers cleanly outside the garden fence gate
                        if (v.Need(NeedType.Sleep) < 35f || v.Need(NeedType.Food) < 35f || v.Action != ActionType.Work)
                        {
                            Vector3 outPos = SphericalMath.MoveTowards(b.DoorPosition, rt.Camp, 2.2f / R);
                            if (_planet.Data.IsWater(outPos)) outPos = rt.Camp;
                            v.Position = outPos;
                            v.PreviousPosition = outPos;
                            v.Destination = outPos;
                            v.Action = ActionType.Idle;
                            v.Phase = ActionPhase.Performing;
                            _brain.StopCurrent(v, rt);
                        }
                        break;
                    }
                }

                // Stage 52: also catch villagers bugged/twitching while sitting or performing in one spot for 4+ hours
                if (v.Phase != ActionPhase.Moving && v.Action != ActionType.Sleep && v.Action != ActionType.Work)
                {
                    if (_lastPos48.TryGetValue(v.Id, out var pSit) && SphericalMath.ArcDistance(v.Position, pSit, R) < 0.15f)
                    {
                        int sc = _stuckCount48.TryGetValue(v.Id, out int curS) ? curS + 1 : 1;
                        _stuckCount48[v.Id] = sc;
                        if (sc >= 4)
                        {
                            _stuckCount48[v.Id] = 0;
                            v.HoldUntil = 0;
                            v.Action = ActionType.Idle;
                            v.Phase = ActionPhase.Performing;
                            v.Destination = v.Position;
                            _brain.StopCurrent(v, rt);
                        }
                    }
                    else _stuckCount48[v.Id] = 0;
                    _lastPos48[v.Id] = v.Position;
                    continue;
                }
                if (v.Phase != ActionPhase.Moving)
                {
                    _stuckCount48.Remove(v.Id);
                    _lastPos48[v.Id] = v.Position;
                    continue;
                }
                if (_lastPos48.TryGetValue(v.Id, out var prev) && SphericalMath.ArcDistance(v.Position, prev, R) < 0.45f)
                {
                    int c = _stuckCount48.TryGetValue(v.Id, out int cur) ? cur + 1 : 1;
                    _stuckCount48[v.Id] = c;
                    if (c >= 2)
                    {
                        _stuckCount48[v.Id] = 0;
                        v.HoldUntil = 0;
                        v.Action = ActionType.Idle;
                        v.Phase = ActionPhase.Performing;
                        v.Destination = v.Position;
                        // Stage 51: if stuck inside/against an Orchard (Garden) fence, relocate cleanly outside its gate
                        Vector3 nudged = SphericalMath.MoveTowards(v.Position, rt.Camp, 2.2f / R);
                        for (int bi = 0; bi < rt.Data.Buildings.Count; bi++)
                        {
                            var b = rt.Data.Buildings[bi];
                            if (b != null && b.Type == BuildingType.Garden && SphericalMath.ArcDistance(v.Position, b.Position, R) < BuildingCatalog.Footprint(b.Type) + 1.5f)
                            {
                                nudged = SphericalMath.MoveTowards(b.DoorPosition, rt.Camp, 1.8f / R);
                                break;
                            }
                        }
                        if (_planet.Data.IsWater(nudged)) nudged = rt.Camp;
                        v.Position = nudged;
                        v.PreviousPosition = nudged;
                        _brain.StopCurrent(v, rt);
                    }
                }
                else
                {
                    _stuckCount48[v.Id] = 0;
                }
                _lastPos48[v.Id] = v.Position;
            }
        }

        /// <summary>Stage 49: removes legacy disconnected grey cube slabs (the built-in Walkways system handles smooth paths cleanly).</summary>
        void BuildInterBuildingPaths48(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (_pathNodes48.TryGetValue(s.Id, out var existing) && existing != null)
            {
                Destroy(existing);
                _pathNodes48.Remove(s.Id);
            }
        }

        /// <summary>Stage 48: merges two friendly/neutral adjacent settlements whose territories touch.</summary>
        void CheckAdjacentMerge48(SettlementRuntime rt)
        {
            var a = rt.Data;
            if (a == null || a.Erased || rt.Population <= 0) return;
            float R = _planet.Data.Radius;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var otherRt = _runtimes[i];
                if (otherRt == null || otherRt == rt) continue;
                var b = otherRt.Data;
                if (b == null || b.Erased || otherRt.Population <= 0 || a.Id >= b.Id) continue;
                if (AtWar(a, b) || Relation(a, b) < -5f) continue;
                float dist = SphericalMath.ArcDistance(a.Center, b.Center, R);
                float touch = Mathf.Max(22f, rt.Radius + otherRt.Radius + 8f);
                if (dist > touch) continue;

                // Stage 70: use the canonical full merge so the old settlement is cleanly removed (never left as a 0-pop abandoned ghost)
                var bigRt = rt.Population >= otherRt.Population ? rt : otherRt;
                var smallRt = bigRt == rt ? otherRt : rt;
                var big = bigRt.Data;
                var small = smallRt.Data;
                string smallName = small.Name;
                MergeSettlements6B(big, small, false);
                Notifications.Post("Поселення «" + smallName + "» та «" + big.Name + "» об'єдналися в єдине місто «" + big.Name + "»!", big.Center);
                return;
            }
        }

        /// <summary>Stage 48: real supply &amp; demand economy driven by goods availability &amp; diversity.</summary>
        void TickEconomy48(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (!TechTree.Has(s, TechId.Currency)) return;
            var st = s.Stock;
            int diversity = 0;
            if (st.Food >= 10f) diversity++;
            if (st.Wood >= 10f) diversity++;
            if (st.Stone >= 6f) diversity++;
            if (st.Wool >= 4f) diversity++;
            if (st.Brick >= 5f) diversity++;
            if (st.Glass >= 5f) diversity++;
            if (st.Steel >= 4f) diversity++;
            if (st.Concrete >= 4f) diversity++;
            // Market tax & trade prosperity scales directly with real goods availability & population
            float gdpPerHour = (0.35f + diversity * 0.45f) * Mathf.Sqrt(Mathf.Max(1, rt.Population));
            st.Money += gdpPerHour;
        }

        /// <summary>Stage 48 + 73: removes wild trees/bushes (both resource nodes AND WildNature forest trees) and ground pebbles overlapping a building or pasture pen.</summary>
        void ClearTreesNearBuilding48(SettlementRuntime rt, Vector3 pos, float footprint)
        {
            if (rt == null || _planet == null || _planet.Data == null) return;
            float R = _planet.Data.Radius;
            float clearR = footprint + 2.4f;
            GroundDetails.HideAround(pos, clearR + 1.5f, R);
            if (WildNature.Instance != null) WildNature.Instance.AddClearing(pos, clearR + 1.2f);
            if (rt.Nodes == null) return;
            for (int i = rt.Nodes.Count - 1; i >= 0; i--)
            {
                var n = rt.Nodes[i];
                if (n == null || (n.Type != ResourceType.Wood && n.Type != ResourceType.Berries)) continue;
                if (SphericalMath.ArcDistance(n.Position, pos, R) <= clearR)
                {
                    n.Amount = 0f;
                    n.Felled = true;
                    n.Growth = -1f;
                }
            }
        }

        readonly Dictionary<int, int> _lastColdWarnDay82 = new Dictionary<int, int>();

        /// <summary>Stage 82: Firewood (Wood) is consumed for heating houses in Winter!</summary>
        void TickWinterHeating82(SettlementRuntime rt)
        {
            if (rt == null || rt.Data == null || _clock == null) return;
            if (_clock.State.Season != Season.Winter) return;
            var s = rt.Data;
            int houses = 0;
            if (s.Buildings != null)
            {
                for (int i = 0; i < s.Buildings.Count; i++)
                {
                    var b = s.Buildings[i];
                    if (b != null && b.Usable && !b.Burned && b.Type == BuildingType.Hut) houses++;
                }
            }
            float burn = Mathf.Max(0.8f, houses * 0.55f + rt.Population * 0.16f);
            // Modern power grids reduce firewood heating demand by 35%
            if (TechTree.Has(s, TechId.SolarNuclearPower) || TechTree.Has(s, TechId.Electricity)) burn *= 0.65f;

            if (s.Stock.Wood >= burn)
            {
                s.Stock.Wood -= burn;
            }
            else
            {
                s.Stock.Wood = 0f;
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v == null || !v.Alive) continue;
                    v.Mood = Mathf.Max(15f, v.Mood - 2.0f);
                    v.Happiness = Mathf.Max(15f, v.Happiness - 1.5f);
                }
                int day = _clock.State.Day;
                if (!_lastColdWarnDay82.TryGetValue(s.Id, out int lastD) || day - lastD >= 2)
                {
                    _lastColdWarnDay82[s.Id] = day;
                    Notifications.Post(Loc.T(
                        "«" + s.Name + "»: взимку закінчилися дрова для опалення! Мешканці мерзнуть.",
                        "«" + s.Name + "»: ran out of firewood for winter heating! Villagers are freezing."), s.Center);
                }
            }
        }

        /// <summary>Stage 48 + 49 + 73 + 82: clears stray pebbles/grass, removes boulders blocking the cemetery entrance, and clears encroaching trees &amp; bushes inside settlements!</summary>
        void TidyOutskirts48(SettlementRuntime rt)
        {
            if (rt == null || rt.Data == null || _planet == null || _planet.Data == null) return;
            var s = rt.Data;
            float R = _planet.Data.Radius;
            // Stage 82 (reports 125122, 125730): keep the settlement core & EVERY building clear of regrowing trees AND bushes!
            float coreClear = Mathf.Clamp(s.Radius * 0.48f, 9f, 18f);
            if (WildNature.Instance != null) WildNature.Instance.AddClearing(rt.Camp, coreClear);
            ClearTreesNearBuilding48(rt, rt.Camp, coreClear * 0.72f);

            if (s.Buildings != null)
            {
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                {
                    var b = s.Buildings[bi];
                    if (b == null || b.Burned) continue;
                    float clearR = b.Type == BuildingType.Pen ? 6.2f : BuildingCatalog.Footprint(b.Type) + 1.8f;
                    ClearTreesNearBuilding48(rt, b.Position, clearR);
                }
            }
            // Stage 49: remove any Stone boulder overlapping the cemetery perimeter or gate
            if (s.HasCemetery && rt.Nodes != null)
            {
                for (int i = rt.Nodes.Count - 1; i >= 0; i--)
                {
                    var n = rt.Nodes[i];
                    if (n == null || n.Type != ResourceType.Stone) continue;
                    if (SphericalMath.ArcDistance(n.Position, s.Cemetery, R) < 12f)
                    {
                        n.Amount = 0f;
                        n.Felled = true;
                        n.Growth = -1f;
                    }
                }
                GroundDetails.HideAround(s.Cemetery, 11f, R);
            }
            if (rt.Population < 10 && s.Buildings.Count < 4) return;
            float maxDist = 14f;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.Burned) continue;
                float d = SphericalMath.ArcDistance(s.Center, b.Position, R) + BuildingCatalog.Footprint(b.Type) + 3.5f;
                if (d > maxDist) maxDist = d;
            }
            float clamped = Mathf.Min(maxDist, 42f);
            // Stage 50: only scan & hide GroundDetails vertices when the settlement perimeter actually grows
            if (_lastTidyRadius50.TryGetValue(s.Id, out float prevR) && clamped <= prevR + 0.5f) return;
            _lastTidyRadius50[s.Id] = clamped;
            GroundDetails.HideAround(s.Center, clamped, R);
        }
    }
}
