using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 23: one home, one family. A house holds at most five people (BuildingCatalog.HouseCapacity): a husband,
    /// a wife and their children. A young couple (or a grown-up son or daughter, or anyone living in a crowded house)
    /// lays out its own house; the builders of the village and, first of all, the parents of both come to help. When
    /// it is finished the family moves in. Nobody new moves into a full house and a wife in a full house does not
    /// conceive. Each home remembers whose it is (BuildingData.OwnerFamilyId); a widow or an heir keeps it.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const int MaxFamilyProjects = 2;
        /// <summary>A grown-up child moves out of the parents' home a few years after coming of age.</summary>
        const float LeaveHomeYears = 3f;

        static int Cap => BuildingCatalog.HouseCapacity;
        static int HomeCap68(BuildingData b) => b != null ? Mathf.Max(BuildingCatalog.HouseCapacity, b.Beds) : BuildingCatalog.HouseCapacity;

        static bool IsMinor(VillagerData v) => SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) < LifeStage.Adult;

        static bool IsParentOf(VillagerData parent, VillagerData child) =>
            parent != null && child != null && (child.MotherId == parent.Id || child.FatherId == parent.Id);

        /// <summary>The head of a household: the husband of a couple living together, else the adult himself.</summary>
        VillagerData HeadOf(SettlementRuntime rt, VillagerData v)
        {
            if (v == null || !v.Alive || IsMinor(v) || v.IsCaptive) return null;   // a prisoner heads no household
            var s = rt.GetVillager(v.SpouseId);
            if (s != null && s.Alive && !s.IsCaptive && s.Gender == Gender.Male && v.Gender == Gender.Female) return s;
            return v;
        }

        /// <summary>Head, spouse and the under-age children of either of them (living in this settlement).</summary>
        List<VillagerData> HouseholdOf(SettlementRuntime rt, VillagerData head)
        {
            var list = new List<VillagerData>();
            if (head == null) return list;
            list.Add(head);
            var spouse = rt.GetVillager(head.SpouseId);
            if (spouse != null && spouse.Alive && !spouse.IsCaptive) list.Add(spouse);
            foreach (var c in rt.Residents)
            {
                if (c == null || !c.Alive || list.Contains(c) || !IsMinor(c) || c.IsCaptive) continue;
                if (IsParentOf(head, c) || IsParentOf(spouse, c)) list.Add(c);
            }
            return list;
        }

        /// <summary>This home is the person's own (built for, given to or inherited by the person or the spouse).</summary>
        bool OwnsHome(SettlementRuntime rt, VillagerData v, BuildingData b)
        {
            if (v == null || b == null) return false;
            if (b.OwnerFamilyId >= 0) return b.OwnerFamilyId == v.Id || b.OwnerFamilyId == v.SpouseId;
            // old saves: a home without an owner belongs to whoever lives there without his parents
            foreach (int id in b.Residents)
            {
                var o = rt.GetVillager(id);
                if (o != null && o.Alive && IsParentOf(o, v)) return false;
            }
            return true;
        }

        /// <summary>The household of this head has to get (build) a home of its own.</summary>
        bool NeedsOwnHome(SettlementRuntime rt, VillagerData head)
        {
            if (head == null || !head.Alive || IsMinor(head)) return false;
            var home = rt.GetBuilding(head.HomeBuildingId);
            if (home == null || !home.Usable) return true;
            if (home.Type == BuildingType.Castle) return false;    // Stage 68: ruling family living in the Castle already has a royal home
            if (OwnsHome(rt, head, home)) return false;
            if (head.IsMarried) return true;                       // a married couple lives on its own
            if (home.Residents.Count > HomeCap68(home)) return true; // the house is crowded
            var sp = SpeciesRegistry.Get(head.SpeciesId);
            return head.AgeYears >= sp.AdultAge + LeaveHomeYears;   // a grown-up child leaves the parents' home
        }

        /// <summary>Who should own a home whose owner died or left: a married man living there, else the oldest adult
        /// who does not live with his parents.</summary>
        int PickOwner(SettlementRuntime rt, BuildingData b)
        {
            VillagerData best = null;
            foreach (int id in b.Residents)
            {
                var o = rt.GetVillager(id);
                if (o == null || !o.Alive || IsMinor(o)) continue;
                bool withParents = false;
                foreach (int pid in b.Residents) { var p = rt.GetVillager(pid); if (p != null && p.Alive && IsParentOf(p, o)) { withParents = true; break; } }
                if (withParents) continue;
                var head = HeadOf(rt, o);
                if (best == null || head.AgeYears > best.AgeYears) best = head;
            }
            return best != null ? best.Id : -1;
        }

        void AssignHomes(SettlementRuntime rt)
        {
            var s = rt.Data;
            // 1. owners: an heir keeps the home of the dead or departed
            foreach (var home in s.Buildings)
            {
                if (home.Type != BuildingType.Hut) continue;
                var owner = rt.GetVillager(home.OwnerFamilyId);
                if (home.OwnerFamilyId >= 0 && (owner == null || !owner.Alive) && home.Usable) home.OwnerFamilyId = PickOwner(rt, home);
            }
            // Stage 30 (bug report, «Витоки» day 98): a family that owned TWO homes moved back and forth between them on
            // every call (5800 «оселилася у власній хаті» messages, up to 160 a second, frame hitches). Now a family keeps one
            // home: the one its head lives in (else the first); any other home of it is freed for a family in need.
            var primary30 = new Dictionary<int, BuildingData>();
            foreach (var home in s.Buildings)
            {
                if (home.Type != BuildingType.Hut || !home.Usable || home.OwnerFamilyId < 0) continue;
                var h0 = HeadOf(rt, rt.GetVillager(home.OwnerFamilyId));
                if (h0 == null) continue;
                if (!primary30.TryGetValue(h0.Id, out var first) || (h0.HomeBuildingId == home.Id && first.Id != h0.HomeBuildingId)) primary30[h0.Id] = home;
            }
            foreach (var home in s.Buildings)
            {
                if (home.Type != BuildingType.Hut || !home.Usable || home.OwnerFamilyId < 0) continue;
                var h0 = HeadOf(rt, rt.GetVillager(home.OwnerFamilyId));
                if (h0 != null && primary30.TryGetValue(h0.Id, out var keep) && keep != home) home.OwnerFamilyId = -1;   // a second home: freed
            }
            // 2. a finished home of a family: the family moves in
            foreach (var home in s.Buildings)
            {
                if (home.Type != BuildingType.Hut || !home.Usable || home.OwnerFamilyId < 0) continue;
                var head = HeadOf(rt, rt.GetVillager(home.OwnerFamilyId));
                if (head == null) continue;
                // Stage 68: if the head of this household now resides in the Castle, release the old Hut instead of yanking them back out of the Castle!
                var headCurHome = rt.GetBuilding(head.HomeBuildingId);
                if (headCurHome != null && headCurHome.Usable && headCurHome.Type == BuildingType.Castle)
                {
                    home.OwnerFamilyId = PickOwner(rt, home);
                    continue;
                }
                if (head.Id != home.OwnerFamilyId) home.OwnerFamilyId = head.Id;
                bool movedIn = false;
                foreach (var m in HouseholdOf(rt, head))
                {
                    if (m.HomeBuildingId == home.Id) continue;
                    if (home.Residents.Count >= HomeCap68(home)) break;
                    var cur = rt.GetBuilding(m.HomeBuildingId);
                    if (cur != null && cur.Usable && cur.Type == BuildingType.Castle) continue;   // Stage 68: never pull a castle resident into a hut
                    if (cur != null && cur.Usable && OwnsHome(rt, m, cur) && cur.OwnerFamilyId == m.Id) continue;   // keeps a home of his own
                    if (cur != null && cur.Usable && cur.OwnerFamilyId == head.Id) continue;   // Stage 30: already in a home of this family
                    // Stage 40 (report 20261121_195928: «сім'я Мороз / Ковальчук оселилася у власній хаті» every game hour and a
                    // 1-3 s frame after it): a child of a remarried mother belongs to the household of the stepfather AND of its
                    // own father; the two homes took it in turn every hour. A minor who already lives with one of its parents stays.
                    if (cur != null && cur.Usable && IsMinor(m) && LivesWithParent40(rt, m, cur)) continue;
                    MoveHome(rt, m, home.Id);
                    movedIn = true;
                }
                if (movedIn) Notifications.Post("«" + s.Name + "»: " + (head.IsMarried ? "сім'я " + head.FamilyName + " оселилася" : head.FirstName + " осел" + (head.Gender == Gender.Female ? "илася" : "ився")) + " у власній хаті", home.Position);
            }
            // 3. an empty home without an owner goes to a family that needs one (couples first)
            foreach (var home in s.Buildings)
            {
                if (home.Type != BuildingType.Hut || !home.Usable || home.Residents.Count > 0) continue;
                if (home.OwnerFamilyId >= 0 && rt.GetVillager(home.OwnerFamilyId) != null) continue;
                VillagerData best = null;
                foreach (var v in rt.Residents)
                {
                    var head = HeadOf(rt, v);
                    if (head != v || !NeedsOwnHome(rt, head) || HasFamilyProject(rt, head)) continue;
                    if (best == null || (head.IsMarried && !best.IsMarried) || (head.IsMarried == best.IsMarried && head.AgeYears > best.AgeYears)) best = head;
                }
                if (best == null) continue;
                home.OwnerFamilyId = best.Id;
                foreach (var m in HouseholdOf(rt, best)) if (home.Residents.Count < HomeCap68(home)) MoveHome(rt, m, home.Id);
                Notifications.Post("«" + s.Name + "»: " + best.FirstName + (best.IsMarried ? " і сім'я отримали" : " отримав(ла)") + " вільну хату", home.Position);
            }
            // 4. homeless people: children to their parents, single grown-ups to their parents or a relative with room
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || v.IsCaptive || (v.HomeBuildingId >= 0 && rt.GetBuilding(v.HomeBuildingId) != null)) continue;
                if (v.IsMarried && !IsMinor(v)) continue;   // a couple waits for its own home
                BuildingData target = null;
                foreach (int pid in new[] { v.MotherId, v.FatherId })
                {
                    var p = rt.GetVillager(pid);
                    var ph = p != null && p.Alive ? rt.GetBuilding(p.HomeBuildingId) : null;
                    if (ph != null && ph.Usable && ph.Residents.Count < HomeCap68(ph)) { target = ph; break; }
                }
                if (target == null && IsMinor(v))
                    foreach (var home in s.Buildings)
                        if (home.Type == BuildingType.Hut && home.Usable && home.Residents.Count == 0) { target = home; break; }
                if (target != null) MoveHome(rt, v, target.Id);
            }
            // 5. Stage 70: never leave villagers sleeping on the ground when any usable house/apartment/tower has free beds!
            foreach (var v in rt.Residents)
            {
                if (v == null || !v.Alive || v.IsCaptive) continue;
                var cur = rt.GetBuilding(v.HomeBuildingId);
                if (cur != null && cur.Usable && !cur.Burned) continue;
                v.HomeBuildingId = -1;
                BuildingData bestHome = null;
                int bestOcc = int.MaxValue;
                foreach (var home in s.Buildings)
                {
                    if (home == null || home.Type != BuildingType.Hut || !home.Usable || home.Burned) continue;
                    int cap = HomeCap68(home);
                    if (home.Residents.Count >= cap) continue;
                    // Prefer spouse's home if it has room
                    if (v.SpouseId >= 0)
                    {
                        var sp = rt.GetVillager(v.SpouseId);
                        if (sp != null && sp.HomeBuildingId == home.Id) { bestHome = home; break; }
                    }
                    if (home.Residents.Count < bestOcc) { bestOcc = home.Residents.Count; bestHome = home; }
                }
                if (bestHome != null) MoveHome(rt, v, bestHome.Id);
            }
        }

        /// <summary>Stage 40: a living parent of the child lives in this home.</summary>
        bool LivesWithParent40(SettlementRuntime rt, VillagerData child, BuildingData home)
        {
            foreach (int id in home.Residents)
            {
                var p = rt.GetVillager(id);
                if (p != null && p.Alive && IsParentOf(p, child)) return true;
            }
            return false;
        }

        bool HasFamilyProject(SettlementRuntime rt, VillagerData head)
        {
            foreach (var b in rt.Data.Buildings)
                if (b.Type == BuildingType.Hut && b.OwnerFamilyId >= 0 && (b.OwnerFamilyId == head.Id || b.OwnerFamilyId == head.SpouseId) && (b.UnderConstruction || !b.Usable)) return true;
            return false;
        }

        /// <summary>Stage 23: lays out a house for a family that needs its own (at most two such projects at a time).</summary>
        void PlanFamilyHomes(SettlementRuntime rt)
        {
            var s = rt.Data;
            // Stage 68: Do NOT build extra houses when the settlement already has plenty of free beds!
            int totalBeds = 0, plannedBeds = 0;
            int projects = 0;
            foreach (var b in s.Buildings)
            {
                if (b == null || b.Type != BuildingType.Hut) continue;
                if (b.Usable) totalBeds += BuildingCatalog.Beds(b.Type, b.Level);
                else if (b.UnderConstruction)
                {
                    plannedBeds += BuildingCatalog.Beds(b.Type, Mathf.Max(1, b.Level));
                    if (b.OwnerFamilyId >= 0 && b.Level == 0) projects++;
                }
            }
            if (totalBeds + plannedBeds >= rt.Population + Mathf.Max(4, rt.Population / 8)) return;
            if (projects >= MaxFamilyProjects + Mathf.Min(10, rt.Population / 20)) return;   // Fix pack 6B / Stage 26: one more home at once per 20 people (a village of 300 builds up to 12)
            VillagerData best = null;
            foreach (var v in rt.Residents)
            {
                var head = HeadOf(rt, v);
                if (head != v || !NeedsOwnHome(rt, head) || HasFamilyProject(rt, head)) continue;
                if (best == null || (head.IsMarried && !best.IsMarried) || (head.IsMarried == best.IsMarried && head.AgeYears > best.AgeYears)) best = head;
            }
            if (best == null) return;
            var spot = FindBuildingSpot(rt, BuildingType.Hut);
            if (!spot.HasValue && WidenLevelGround28(rt)) spot = FindBuildingSpot(rt, BuildingType.Hut);   // Stage 28: more level ground for the family
            if (!spot.HasValue) return;
            // Stage 71 (report 143907): in visible settlements, the family head walks to the spot to stake out their house!
            if (rt.Data.Detail == SimulationDetail.Full && _clock != null)
            {
                if (TryQueueSiteByVillager71(rt, BuildingType.Hut, spot.Value, best.Id, best.Id))
                    return;
            }
            var hut = PlaceBuildingImmediate71(rt, BuildingType.Hut, spot.Value, false);
            if (hut != null) hut.OwnerFamilyId = best.Id;
            var wife = rt.GetVillager(best.SpouseId);
            string who = wife != null ? best.FirstName + " і " + wife.FirstName : best.FirstName;
            int parents = 0;
            foreach (var m in new[] { best, wife })
            {
                if (m == null) continue;
                foreach (int pid in new[] { m.MotherId, m.FatherId }) { var p = rt.GetVillager(pid); if (p != null && p.Alive && !IsMinor(p)) parents++; }
            }
            Notifications.Post("«" + s.Name + "»: " + who + " заклада" + (wife != null ? "ють" : "є") + " власну хату" +
                               (parents > 0 ? ", батьки допомагають будувати" : ", сусіди допомагають будувати"), spot.Value);
            AddHistory(best, _clock.State.Day, "заклав власну хату");
        }

        /// <summary>Stage 23: a new couple lives in the husband's or the wife's own home when there is room, else both
        /// stay with their parents until their own house is built.</summary>
        void SettleNewCouple(SettlementRuntime rt, VillagerData man, VillagerData woman, bool announce)
        {
            var mh = rt.GetBuilding(man.HomeBuildingId);
            var wh = rt.GetBuilding(woman.HomeBuildingId);
            var wives = new List<VillagerData> { woman };
            foreach (var c in rt.Residents) if (c.Alive && IsMinor(c) && IsParentOf(woman, c) && !IsParentOf(man, c)) wives.Add(c);
            var his = new List<VillagerData> { man };
            foreach (var c in rt.Residents) if (c.Alive && IsMinor(c) && IsParentOf(man, c) && !IsParentOf(woman, c)) his.Add(c);
            if (mh != null && mh.Usable && OwnsHome(rt, man, mh) && mh.Residents.Count + wives.Count <= HomeCap68(mh))
            {
                mh.OwnerFamilyId = man.Id;
                foreach (var m in wives) MoveHome(rt, m, mh.Id);
                return;
            }
            if (wh != null && wh.Usable && OwnsHome(rt, woman, wh) && wh.Residents.Count + his.Count <= HomeCap68(wh))
            {
                wh.OwnerFamilyId = man.Id;
                foreach (var m in his) MoveHome(rt, m, wh.Id);
                return;
            }
            if (announce) Notifications.Post("«" + rt.Data.Name + "»: " + man.FirstName + " і " + woman.FirstName + " поки живуть у батьків — сім'я збудує власну хату, батьки допоможуть");
        }

        /// <summary>True when v is one of the family the home is built for, or a parent of the husband or the wife.</summary>
        public bool IsFamilyHomeOf(VillagerData v, BuildingData b)
        {
            if (v == null || b == null || b.OwnerFamilyId < 0 || b.Type != BuildingType.Hut) return false;
            var owner = GetVillager(b.OwnerFamilyId);
            if (owner == null) return false;
            if (v.Id == owner.Id || v.Id == owner.SpouseId || IsParentOf(v, owner)) return true;
            var spouse = GetVillager(owner.SpouseId);
            return spouse != null && IsParentOf(v, spouse);
        }

        static bool CanNurse(VillagerData c, VillagerData baby) =>
            c != null && c != baby && c.Alive && c.SettlementId == baby.SettlementId &&
            SpeciesRegistry.Get(c.SpeciesId).StageOf(c.AgeYears) >= LifeStage.Teen;

        /// <summary>Stage 23: who carries each baby (mother, father, else the kindest grown woman); the first steps.</summary>
        void HourlyInfants(SettlementRuntime rt)
        {
            foreach (var v in rt.Residents)
            {
                if (!v.Alive) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                if (!sp.IsInfant(v.AgeYears))
                {
                    if (v.CarrierId < 0) continue;
                    var was = rt.GetVillager(v.CarrierId);
                    v.CarrierId = -1;
                    if (was != null) v.Position = v.PreviousPosition = v.Destination = FindLandNear(was.Position, 1.2f);
                    AddHistory(v, _clock.State.Day, "зробив(ла) перші кроки");
                    Notifications.Post("«" + rt.Data.Name + "»: " + v.FirstName + (v.Gender == Gender.Female ? " зробила" : " зробив") + " перші кроки!", v.Position);
                    continue;
                }
                var carrier = rt.GetVillager(v.CarrierId);
                if (CanNurse(carrier, v)) continue;
                carrier = rt.GetVillager(v.MotherId);
                if (!CanNurse(carrier, v)) carrier = rt.GetVillager(v.FatherId);
                if (!CanNurse(carrier, v))
                {
                    carrier = null;
                    float best = float.MinValue;
                    foreach (var o in rt.Residents)
                    {
                        if (!CanNurse(o, v) || o.Gender != Gender.Female || IsMinor(o)) continue;
                        float score = (o.Traits != null ? o.Traits.Friendliness : 0.5f) * 10f - SphericalMath.ArcDistance(o.Position, v.Position, _planet.Data.Radius) * 0.05f;
                        if (score > best) { best = score; carrier = o; }
                    }
                    if (carrier != null)
                    {
                        Karma.Good(carrier, 2, "взяла під опіку немовля " + v.FirstName);
                        Notifications.Post("«" + rt.Data.Name + "»: " + carrier.FirstName + " доглядає немовля " + v.FirstName + ", у якого немає батьків", carrier.Position);
                    }
                }
                v.CarrierId = carrier != null ? carrier.Id : -1;
            }
        }

        /// <summary>Stage 23: where the person lives, for the card (own home, with the parents, by the fire; a home being built).</summary>
        public string HomeLabel(VillagerData v)
        {
            var rt = v != null ? GetRuntime(v.SettlementId) : null;
            if (rt == null) return "-";
            var b = rt.GetBuilding(v.HomeBuildingId);
            var head = HeadOf(rt, v);
            bool building = head != null && HasFamilyProject(rt, head);
            if (b == null) return "спить біля вогнища" + (building ? " · сім'я будує власну хату" : "");
            bool withParents = false;
            foreach (int id in b.Residents) { var o = rt.GetVillager(id); if (o != null && o.Alive && IsParentOf(o, v)) { withParents = true; break; } }
            string where = OwnsHome(rt, v, b) || (head != null && OwnsHome(rt, head, b)) ? "власна хата" : withParents ? "у батьків" : "у родичів";
            return where + " (" + b.Residents.Count + "/" + HomeCap68(b) + ")" + (building ? " · будує власну хату" : "");
        }

        /// <summary>Room left in a home (supports modern multi-family housing via HomeCap68).</summary>
        public static int FreeBeds(BuildingData b) => b == null || !b.Usable ? 0 : Mathf.Max(0, HomeCap68(b) - b.Residents.Count);
    }
}
