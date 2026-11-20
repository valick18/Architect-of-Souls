using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 24: people move on their own. Once a day a family (or a single grown-up) that is unhappy, homeless,
    /// hungry or shunned may decide to move with all its members to another village within reach that is not at
    /// war with theirs: to relatives living there, to a free house, to a happier or friendlier village. Leaders,
    /// those on a campaign, at a funeral or waiting for a verdict stay. A mother with her baby takes it along.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const float MigrationReach = 300f;

        /// <summary>Stage 24: this person carries (or nurses) a baby.</summary>
        bool CarriesBaby(VillagerData v)
        {
            var rt = v != null ? GetRuntime(v.SettlementId) : null;
            if (rt == null) return false;
            foreach (var o in rt.Residents)
                if (o != v && o.Alive && (o.CarrierId == v.Id || (o.CarrierId < 0 && o.MotherId == v.Id)) && SpeciesRegistry.Get(o.SpeciesId).IsInfant(o.AgeYears)) return true;
            return false;
        }

        static bool AtWarWithId(SettlementData a, int otherId)
        {
            if (a == null || a.Wars == null) return false;
            foreach (var w in a.Wars) if (w != null && w.EnemyId == otherId) return true;
            return false;
        }

        static bool IsKin(VillagerData a, VillagerData b) =>
            a != null && b != null && a != b &&
            (IsParentOf(a, b) || IsParentOf(b, a) || (a.MotherId >= 0 && a.MotherId == b.MotherId) || (a.FatherId >= 0 && a.FatherId == b.FatherId));

        int KinIn(VillagerData v, VillagerData spouse, SettlementRuntime o)
        {
            int n = 0;
            foreach (var x in o.Residents) if (x.Alive && (IsKin(v, x) || IsKin(spouse, x))) n++;
            return n;
        }

        void TryMigrate(SettlementRuntime rt)
        {
            if (rt.Population < 4 || _rng.NextDouble() > 0.4) return;
            float R = _planet.Data.Radius;
            VillagerData who = null;
            SettlementRuntime best = null;
            float bestScore = 0f;   // Stage 30: the bar depends on the target (see below)
            string why = null;
            float food = rt.Stock.Food / Mathf.Max(1, rt.Population);
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || HeadOf(rt, v) != v || v.Possessed || v.Carried || v.CampaignId != 0 || v.Undertaker || v.Verdict != 0 || rt.Data.LeaderId == v.Id) continue;
                var spouse = rt.GetVillager(v.SpouseId);
                bool homeless = rt.GetBuilding(v.HomeBuildingId) == null && !HasFamilyProject(rt, v);
                float push = Mathf.Clamp01((55f - v.Happiness) / 55f) + (homeless ? 0.25f : 0f) + (food < 1f ? 0.25f : 0f) + (v.Misdeeds >= 4 ? 0.2f : 0f);
                // Stage 30: young grown-ups go to a young village gladly (they used to need to be unhappy first)
                bool young = IsYoungAdult(v, SpeciesRegistry.Get(v.SpeciesId));
                if (push < 0.2f && !young) continue;   // content people stay
                foreach (var o in _runtimes)
                {
                    if (o == rt || o.Population == 0 || o.Data.Erased) continue;
                    float d = SphericalMath.ArcDistance(o.Camp, rt.Camp, R);
                    if (d > MigrationReach || AtWarWithId(rt.Data, o.Data.Id) || AtWarWithId(o.Data, rt.Data.Id)) continue;
                    int kin = KinIn(v, spouse, o);
                    int free = 0;
                    foreach (var b in o.Data.Buildings) if (b != null && b.Type == BuildingType.Hut && b.Usable && b.Residents.Count == 0) free++;
                    float ofood = o.Stock.Food / Mathf.Max(1, o.Population);
                    float pull = kin * 0.45f + (free > 0 ? 0.35f : 0f) + (ofood > food + 1f ? 0.2f : 0f) + (o.Data.Morale - rt.Data.Morale) / 150f +
                                 Mathf.Clamp(RelationBetween(rt.Data, o.Data), -50f, 50f) / 250f - d / 700f;
                    // Stage 30: a young village (under 15 people; a daughter of this one or of the same people) draws settlers
                    bool colony = o.Population < 15 && (o.Data.MotherSettlementId == rt.Data.Id || o.Data.SpeciesId == rt.Data.SpeciesId) && young;
                    if (colony) pull += 0.35f + (rt.Population > rt.Data.Beds ? 0.15f : 0f);
                    float score = push + pull + (float)_rng.NextDouble() * 0.15f;
                    if (score <= (colony ? 0.5f : 1.05f) || score <= bestScore) continue;
                    if (!colony && push < 0.2f) continue;   // content people move only to a young village
                    bestScore = score;
                    who = v;
                    best = o;
                    why = colony && kin == 0 ? "допомогти молодому селу" : kin > 0 ? "до рідних" : free > 0 ? "там є вільна хата" : ofood > food + 1f ? "там ситніше" : homeless ? "тут немає де жити" : "там живуть щасливіше";
                }
            }
            if (who == null || best == null || _rng.NextDouble() > 0.5) return;
            var family = HouseholdOf(rt, who);
            foreach (var m in family)
            {
                if (m.Possessed || m.CampaignId != 0 || m.Undertaker) continue;
                MoveVillagerTo(m, rt, best);
                AddHistory(m, _clock.State.Day, "переселився(лася) з «" + rt.Data.Name + "» до «" + best.Data.Name + "»: " + why);
            }
            AssignHomes(best);
            Notifications.Post("«" + rt.Data.Name + "»: " + (family.Count > 1 ? "сім'я " + who.FamilyName + " (" + family.Count + " осіб) переїжджає" : who.FullName + " переїжджає") +
                               " до «" + best.Data.Name + "» — " + why, best.Camp);
        }
    }
}
