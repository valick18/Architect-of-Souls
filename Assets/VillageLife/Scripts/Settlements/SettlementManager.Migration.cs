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
            int myCap = Technologies.TechTree.PopulationCap(rt.Data);
            bool overCap = rt.Population > myCap;
            // Stage 65 + 74: when over era population cap, bypass random gate so excess families promptly relocate to other towns!
            if (rt.Population < 12 || (!overCap && _rng.NextDouble() > 0.12)) return;
            int today = _clock != null ? _clock.State.Day : 0;
            float R = _planet.Data.Radius;
            VillagerData who = null;
            SettlementRuntime best = null;
            float bestScore = 0f;
            string why = null;
            float food = rt.Stock.Food / Mathf.Max(1, rt.Population);
            bool overcrowded = rt.Population > rt.Data.Beds + 2 || rt.Population >= myCap - 2;
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || HeadOf(rt, v) != v || v.Possessed || v.Carried || v.CampaignId != 0 || v.Undertaker || v.Verdict != 0 || rt.Data.LeaderId == v.Id) continue;
                if (today - v.LastMigrationDay65 < 12) continue;
                var spouse = rt.GetVillager(v.SpouseId);
                bool homeless = rt.GetBuilding(v.HomeBuildingId) == null && !HasFamilyProject(rt, v);
                float push = Mathf.Clamp01((48f - v.Happiness) / 48f) + (homeless ? 0.30f : 0f) + (food < 1f ? 0.25f : 0f);
                bool young = IsYoungAdult(v, SpeciesRegistry.Get(v.SpeciesId));
                if (push < 0.30f && !(young && overcrowded)) continue;   // content, housed people stay home!
                foreach (var o in _runtimes)
                {
                    if (o == rt || o.Population == 0 || o.Data.Erased) continue;
                    // Stage 74 (report 165420): don't migrate into a town that is already at its era population cap!
                    if (o.Population >= Technologies.TechTree.PopulationCap(o.Data)) continue;
                    float d = SphericalMath.ArcDistance(o.Camp, rt.Camp, R);
                    if (d > MigrationReach || AtWarWithId(rt.Data, o.Data.Id) || AtWarWithId(o.Data, rt.Data.Id)) continue;
                    int kin = KinIn(v, spouse, o);
                    int free = 0;
                    foreach (var b in o.Data.Buildings) if (b != null && b.Type == BuildingType.Hut && b.Usable && b.Residents.Count == 0) free++;
                    float ofood = o.Stock.Food / Mathf.Max(1, o.Population);
                    float pull = kin * 0.45f + (free > 0 ? 0.35f : 0f) + (ofood > food + 1.5f ? 0.2f : 0f) + (o.Data.Morale - rt.Data.Morale) / 160f +
                                 Mathf.Clamp(RelationBetween(rt.Data, o.Data), -50f, 50f) / 260f - d / 700f;
                    bool colony = o.Population < 12 && overcrowded && (o.Data.MotherSettlementId == rt.Data.Id || o.Data.SpeciesId == rt.Data.SpeciesId) && young;
                    if (colony) pull += 0.30f;
                    float score = push + pull + (float)_rng.NextDouble() * 0.12f;
                    if (score <= (colony ? 0.90f : 1.30f) || score <= bestScore) continue;
                    if (!colony && push < 0.30f) continue;
                    bestScore = score;
                    who = v;
                    best = o;
                    why = colony && kin == 0 ? "допомогти молодому селу" : kin > 0 ? "до рідних" : free > 0 ? "там є вільна хата" : ofood > food + 1.5f ? "там ситніше" : homeless ? "тут немає де жити" : "там живуть щасливіше";
                }
            }
            if (who == null || best == null || (!overCap && _rng.NextDouble() > 0.35)) return;
            var family = HouseholdOf(rt, who);
            foreach (var m in family)
            {
                if (m.Possessed || m.CampaignId != 0 || m.Undertaker) continue;
                m.LastMigrationDay65 = today;
                MoveVillagerTo(m, rt, best);
                AddHistory(m, today, "переселився(лася) з «" + rt.Data.Name + "» до «" + best.Data.Name + "»: " + why);
            }
            AssignHomes(best);
            Notifications.Post("«" + rt.Data.Name + "»: " + (family.Count > 1 ? "сім'я " + who.FamilyName + " (" + family.Count + " осіб) переїжджає" : who.FullName + " переїжджає") +
                               " до «" + best.Data.Name + "» — " + why, best.Camp);
        }
    }
}
