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
            public Vector3 TargetShore;
            public string SpeciesId;
            public GameObject View;
            public float SailHours;
        }
        readonly List<SailingShip48> _ships48 = new List<SailingShip48>();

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

        /// <summary>Called from SettlementManager.Update to smoothly sail active ships across oceans.</summary>
        void TickShips48(float dt)
        {
            if (_ships48.Count == 0 || _planet == null) return;
            float R = _planet.Data.Radius;
            float speed = 5.5f * (_clock != null ? Mathf.Max(0.5f, _clock.EffectiveSpeed) : 1f);
            for (int i = _ships48.Count - 1; i >= 0; i--)
            {
                var sh = _ships48[i];
                float dist = SphericalMath.ArcDistance(sh.Position, sh.TargetShore, R);
                if (dist <= 2.5f || sh.SailHours > 240f)
                {
                    if (sh.View != null) Destroy(sh.View);
                    _ships48.RemoveAt(i);
                    // Found a brand new overseas coastal colony!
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
                    continue;
                }
                Vector3 next = SphericalMath.MoveTowards(sh.Position, sh.TargetShore, Mathf.Min(dist, speed * dt) / R);
                // Stage 52: ships NEVER sail across dry land — steer tangentially around any headland/cape!
                if (dist > 4.5f && !_planet.Data.IsWater(next))
                {
                    Vector3 toT = SphericalMath.ProjectTangent(sh.TargetShore - sh.Position, sh.Position, Vector3.forward).normalized;
                    Vector3 left = Quaternion.AngleAxis(65f, sh.Position) * toT;
                    Vector3 right = Quaternion.AngleAxis(-65f, sh.Position) * toT;
                    Vector3 altL = SphericalMath.Rotate(sh.Position, left, Mathf.Min(dist, speed * dt) / R);
                    Vector3 altR = SphericalMath.Rotate(sh.Position, right, Mathf.Min(dist, speed * dt) / R);
                    if (_planet.Data.IsWater(altL)) next = altL;
                    else if (_planet.Data.IsWater(altR)) next = altR;
                    else { sh.SailHours = 999f; continue; } // landlocked: cleanly complete voyage
                }
                Vector3 fwd = SphericalMath.ProjectTangent(next - sh.Position, next, Vector3.forward);
                sh.Position = next;
                sh.SailHours += dt * 0.5f;
                if (sh.View != null)
                {
                    Vector3 pos = _planet.Center + next * (_planet.Data.SurfaceRadius(next) + 0.12f);
                    sh.View.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.sqrMagnitude > 1e-5f ? fwd.normalized : Vector3.forward, next));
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

            // Stage 52: find a distant uninhabited dry shore reachable via an OPEN-WATER route (no sailing over continents!)
            Vector3 launch = ShoreUtil.SnapToShore(_planet.Data, shipyard.Position, 12f, -2.0f);
            if (!_planet.Data.IsWater(launch)) return;
            Vector3 target = Vector3.zero;
            for (int tries = 0; tries < 40; tries++)
            {
                Vector3 cand = Random.onUnitSphere;
                if (_planet.Data.IsWater(cand)) continue;
                if (SphericalMath.ArcDistance(s.Center, cand, _planet.Data.Radius) < 65f) continue;
                if (NearestSettlement(cand, 42f) != null) continue;
                Vector3 shore = ShoreUtil.SnapToShore(_planet.Data, cand, 16f, 1.0f);
                if (_planet.Data.IsWater(shore)) continue;
                // Verify all 16 intermediate sea waypoints are open water
                bool seaClear = true;
                for (int w = 1; w <= 15; w++)
                {
                    Vector3 mid = Vector3.Slerp(launch, shore, w / 16f).normalized;
                    if (!_planet.Data.IsWater(mid)) { seaClear = false; break; }
                }
                if (seaClear) { target = shore; break; }
            }
            if (target.sqrMagnitude < 0.5f) return;

            s.Stock.Wood = Mathf.Max(0f, s.Stock.Wood - 12f);
            var go = AssetLibrary.Ship48().Spawn("Ship48_" + s.Name, transform);
            var ship = new SailingShip48
            {
                OriginSettlementId = s.Id,
                OriginName = s.Name,
                Position = launch.normalized,
                TargetShore = target.normalized,
                SpeciesId = rt.Residents.Count > 0 ? rt.Residents[0].SpeciesId : null,
                View = go
            };
            _ships48.Add(ship);
            Notifications.Post("«" + s.Name + "»: з верфі зійшов вітрильник на пошуки нових земель!", shipyard.Position);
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
            // 4. Coastal Shipyard once Shipbuilding is researched (Stage 51: lower threshold so coastal towns build ships readily)
            if (!hasShipyard && rt.Population >= 10 && s.Stock.Wood >= 18f && TechTree.Has(s, TechId.Shipbuilding))
            {
                var shore = SiteSurvey.FindShorePoints(_planet.Data, s.Center, Mathf.Max(35f, s.Radius * 2.4f), 10);
                if (shore.Count > 0)
                {
                    PlaceBuilding(rt, BuildingType.Shipyard, shore[0], false);
                    Notifications.Post("«" + s.Name + "»: на березі закладено Верф для будівництва кораблів!", shore[0]);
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

                // Merge smaller settlement into larger settlement
                var bigRt = rt.Population >= otherRt.Population ? rt : otherRt;
                var smallRt = bigRt == rt ? otherRt : rt;
                var big = bigRt.Data;
                var small = smallRt.Data;
                foreach (var v in new List<VillagerData>(smallRt.Residents))
                {
                    v.SettlementId = big.Id;
                    smallRt.Residents.Remove(v);
                    bigRt.Residents.Add(v);
                }
                foreach (var bld in small.Buildings)
                {
                    if (bld == null) continue;
                    bld.SettlementId = big.Id;
                    big.Buildings.Add(bld);
                }
                small.Buildings.Clear();
                big.Stock.Berries += small.Stock.Berries;
                big.Stock.Wood += small.Stock.Wood;
                big.Stock.Stone += small.Stock.Stone;
                big.Stock.Brick += small.Stock.Brick;
                big.Stock.Glass += small.Stock.Glass;
                big.Stock.Steel += small.Stock.Steel;
                big.Stock.Concrete += small.Stock.Concrete;
                big.Stock.Money += small.Stock.Money;
                small.Erased = true;
                Notifications.Post("Поселення «" + small.Name + "» та «" + big.Name + "» об'єдналися в єдине місто «" + big.Name + "»!", big.Center);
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

        /// <summary>Stage 48: removes wild trees/bushes and ground pebbles/tufts overlapping a newly placed building footprint.</summary>
        void ClearTreesNearBuilding48(SettlementRuntime rt, Vector3 pos, float footprint)
        {
            if (rt == null || _planet == null || _planet.Data == null) return;
            float R = _planet.Data.Radius;
            float clearR = footprint + 2.2f;
            GroundDetails.HideAround(pos, clearR + 1.5f, R);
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

        /// <summary>Stage 48 + 49: clears stray pebbles/grass on outskirts and removes boulders blocking the cemetery entrance.</summary>
        void TidyOutskirts48(SettlementRuntime rt)
        {
            if (rt == null || rt.Data == null || _planet == null || _planet.Data == null) return;
            var s = rt.Data;
            float R = _planet.Data.Radius;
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
