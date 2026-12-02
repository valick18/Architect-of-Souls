using System;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 70: Hospital (4 upgrade tiers + Doctor profession + sick villagers walking to the hospital for rapid recovery)
    /// and Library (2 tiers — classic & modern — where adults read books to improve their skills & boost research).
    /// </summary>
    public sealed partial class SettlementManager
    {
        void HourlyCivic70(SettlementRuntime rt, ref int workers)
        {
            if (rt == null || rt.Data == null) return;
            var s = rt.Data;
            int pop = rt.Population;
            int hospitals = 0, libraries = 0;
            BuildingData activeHospital = null;
            BuildingData activeLibrary = null;

            foreach (var b in s.Buildings)
            {
                if (b == null || b.Burned) continue;
                if (b.Type == BuildingType.Hospital)
                {
                    hospitals++;
                    if (b.Usable)
                    {
                        if (activeHospital == null || b.Level > activeHospital.Level) activeHospital = b;
                        // Auto-upgrade Hospital through 4 tiers as settlement grows & unlocks Medicine -> Masonry -> Chemistry -> Modernism
                        int maxLv = BuildingCatalog.MaxLevel(BuildingType.Hospital, s);
                        int popReq = b.Level == 1 ? 16 : b.Level == 2 ? 36 : 70;
                        if (b.Level < maxLv && pop >= popReq && s.Stock.Wood >= 14f && _rng.NextDouble() < 0.08)
                        {
                            s.Stock.Wood = Mathf.Max(0f, s.Stock.Wood - 12f);
                            b.Level++;
                            Notifications.Post("«" + s.Name + "»: лікарню покращено до рівня " + b.Level + " («" + BuildingCatalog.Name(BuildingType.Hospital, b.Level) + "»)", b.Position);
                        }
                    }
                }
                else if (b.Type == BuildingType.Library)
                {
                    libraries++;
                    if (b.Usable)
                    {
                        if (activeLibrary == null || b.Level > activeLibrary.Level) activeLibrary = b;
                        // Auto-upgrade Library from Classic (Lv1) -> Modern Library (Lv2) at Modernism
                        int maxLv = BuildingCatalog.MaxLevel(BuildingType.Library, s);
                        if (b.Level < maxLv && pop >= 40 && s.Stock.Wood >= 14f && _rng.NextDouble() < 0.08)
                        {
                            s.Stock.Wood = Mathf.Max(0f, s.Stock.Wood - 12f);
                            b.Level++;
                            Notifications.Post("«" + s.Name + "»: відкрито оновлену «" + BuildingCatalog.Name(BuildingType.Library, b.Level) + "»!", b.Position);
                        }
                    }
                }
            }

            // 0. Stage 70 + 71 (reports 122347, 134427): villagers reliably chop down wild trees inside their settlement territory for wood!
            if (pop >= 2 && WildNature.Instance != null)
            {
                float clearChance = rt.Stock.Wood < 35f ? 0.92f : 0.55f;
                int clearPasses = rt.Stock.Wood < 25f ? 2 : 1;
                float R = _planet.Data.Radius;
                for (int cp = 0; cp < clearPasses; cp++)
                {
                    if (_rng.NextDouble() >= clearChance) continue;
                    float dist = 6.5f + (float)_rng.NextDouble() * Mathf.Max(8f, s.Radius - 5.5f);
                    Vector3 spot = SphericalMath.RandomNearby(s.Center, dist / R, _rng);
                    if (!_planet.Data.IsWater(spot))
                    {
                        WildNature.Instance.AddClearing(spot, 3.8f);
                        rt.Stock.Wood += 3.5f;
                    }
                }
            }

            // 0b. Stage 71 + 72 (reports 145807, 165904, 165930): rare arson in the woods (5x rarer, 90% rarer in winter, never in rain!)
            bool winter72 = _clock != null && _clock.State.Season == Season.Winter;
            double arsonChance72 = winter72 ? 0.00008 : 0.00075;
            if (pop >= 8 && WildNature.Instance != null && !IsRainingNear(s.Center) && _rng.NextDouble() < arsonChance72)
            {
                for (int ri = 0; ri < rt.Residents.Count; ri++)
                {
                    var v = rt.Residents[ri];
                    if (v == null || !v.Alive || v.Sick || v.Possessed || v.Carried || v.IsCaptive) continue;
                    if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) < LifeStage.Adult) continue;
                    if (v.Traits.Friendliness > 0.24f && Karma.Score(v) > -5) continue;
                    float R = _planet.Data.Radius;
                    // Stage 73 (report 171652): always pick a ring FAR outside the settlement (s.Radius + 28..48u), never inside!
                    SphericalMath.TangentBasis(s.Center, out var ft1, out var ft2);
                    float fang = (float)(_rng.NextDouble() * Mathf.PI * 2.0);
                    float fdist = s.Radius + 28f + (float)_rng.NextDouble() * 20f;
                    Vector3 spot = SphericalMath.Rotate(s.Center, ft1 * Mathf.Cos(fang) + ft2 * Mathf.Sin(fang), fdist / R);
                    if (!_planet.Data.IsWater(spot) && WildNature.Instance.IgniteForest71(spot, 10f, true, v.FullName))
                    {
                        Karma.Bad(v, "підпалив(ла) ліс", true);
                        AddHistory(v, _clock != null ? _clock.State.Day : 0, "вчинив(ла) підпал лісу (зло)");
                        break;
                    }
                }
            }

            // 1. Auto-plan Hospital once Medicine is unlocked (max 2 per big city)
            if (BuildingCatalog.Unlocked(BuildingType.Hospital, s) && pop >= 8 && s.Stock.Wood >= 12f)
            {
                int wantHosp = pop >= 90 ? 2 : 1;
                if (hospitals < wantHosp && _rng.NextDouble() < 0.09)
                {
                    var spot = FindBuildingSpot(rt, BuildingType.Hospital);
                    if (spot.HasValue) PlaceBuilding(rt, BuildingType.Hospital, spot.Value, false);
                }
            }

            // 2. Auto-plan Library once Writing + (Philosophy or Mathematics) is unlocked (max 2 per big city)
            if (BuildingCatalog.Unlocked(BuildingType.Library, s) && pop >= 12 && s.Stock.Wood >= 12f)
            {
                int wantLib = pop >= 100 ? 2 : 1;
                if (libraries < wantLib && _rng.NextDouble() < 0.08)
                {
                    var spot = FindBuildingSpot(rt, BuildingType.Library);
                    if (spot.HasValue) PlaceBuilding(rt, BuildingType.Library, spot.Value, false);
                }
            }

            // 2b. Stage 72 + 81 + 82 (reports 094917, 095153): only build TownFountain in developed settlements (pop >= 14, >= 6 buildings, PlazaLevel >= 1),
            // never in brand-new starter camps, and strictly keep clear of statues, buildings & campfires!
            bool eligibleForFountain82 = TechTree.Has(s, TechId.Fountains) && pop >= 14 && s.Buildings != null && s.Buildings.Count >= 6 && s.PlazaLevel >= 1;
            if (eligibleForFountain82 && _roots.TryGetValue(s.Id, out var fRoot) && fRoot != null && fRoot.transform.Find("TownFountain72") == null)
            {
                float fR = _planet.Data.Radius;
                Vector3 fSpot = s.FountainPos81.sqrMagnitude > 0.5f ? s.FountainPos81.normalized : default;
                // Validate saved spot isn't clipping a statue or building
                if (fSpot.sqrMagnitude > 0.5f && IsFountainSpotBlocked82(s, fSpot, fR))
                    fSpot = default;
                bool freshlyPlaced = false;
                if (fSpot.sqrMagnitude < 0.5f)
                {
                    for (int tries = 0; tries < 8 && fSpot.sqrMagnitude < 0.5f; tries++)
                    {
                        if (!FindFreeSpot(rt, 7.5f + tries * 1.8f, Mathf.Max(18f, s.Radius * 0.62f), 4.0f, out var cand)) continue;
                        if (!IsFountainSpotBlocked82(s, cand, fR)) { fSpot = cand; freshlyPlaced = true; }
                    }
                }
                if (fSpot.sqrMagnitude > 0.5f)
                {
                    s.FountainPos81 = fSpot;
                    var fGo = VillageLife.Graphics.BlenderModelLoader72.TrySpawn("Models/TownFountain", "TownFountain72", fRoot.transform);
                    if (fGo != null)
                    {
                        Vector3 upF = fSpot.normalized;
                        Vector3 gp = _planet.ApproxSurfacePoint(upF);
                        if (_planet.TryGetGround(upF, out var hit, out _)) gp = hit;
                        SphericalMath.TangentBasis(upF, out var ft1, out _);
                        Quaternion fRot = Quaternion.LookRotation(ft1, upF) * Quaternion.Euler(0f, s.FountainYaw81, 0f);
                        fGo.transform.SetPositionAndRotation(gp, fRot);
                        fGo.SetActive(true);
                        // Stage 74 (report 232639): always clear any trees/bushes right under the fountain!
                        ClearTreesNearBuilding48(rt, upF, 3.8f);
                        if (freshlyPlaced) Notifications.Post("«" + s.Name + "»: на площі відкрито мармуровий фонтан!", upF);
                    }
                }
            }

            // 3. Hospital Doctor & Patient Treatment
            if (activeHospital != null)
            {
                bool hasDoctor = TendBuilding(rt, activeHospital, Gesture.None, ref workers);
                if (activeHospital.WorkerId >= 0)
                {
                    var doc = rt.GetVillager(activeHospital.WorkerId);
                    if (doc != null && doc.Alive && doc.Profession != Profession.Doctor)
                        doc.Profession = Profession.Doctor;
                }
                activeHospital.Producing = hasDoctor;
                float healBoost = 1f + activeHospital.Level * 0.65f + (hasDoctor ? 0.85f : 0f);
                Vector3 door = activeHospital.DoorPosition.sqrMagnitude > 0.5f ? activeHospital.DoorPosition : activeHospital.Position;
                float R = _planet.Data.Radius;
                foreach (var v in rt.Residents)
                {
                    if (v == null || !v.Alive || v.Possessed || v.Carried || v.CampaignId != 0) continue;
                    if (!v.Sick && v.Health > 85f) continue;
                    float d = SphericalMath.ArcDistance(v.Position, door, R);
                    if (d > 5.0f)
                    {
                        if (v.Sick && v.Action != ActionType.MoveOrder && v.Action != ActionType.Sleep)
                            _brain.OrderMove(v, rt, door);
                    }
                    else
                    {
                        // Patient at the Hospital: rapid HP recovery & fast cure!
                        v.Health = Mathf.Min(100f, v.Health + 10f * healBoost);
                        if (v.Sick && _rng.NextDouble() < Mathf.Clamp01(0.22f * healBoost))
                        {
                            v.Sick = false;
                            v.SickHours = 0f;
                            v.Happiness = Mathf.Min(100f, v.Happiness + 10f);
                            Notifications.Post("«" + s.Name + "»: " + v.FirstName + " вилікувався(лась) у лікарні!", activeHospital.Position);
                        }
                    }
                }
            }

            // 4. Library Adult Reading (adults visit to read books, improve skills & add research)
            if (activeLibrary != null && !rt.IsNightAt(activeLibrary.Position))
            {
                Vector3 libDoor = activeLibrary.DoorPosition.sqrMagnitude > 0.5f ? activeLibrary.DoorPosition : activeLibrary.Position;
                float R = _planet.Data.Radius;
                int readers = 0;
                int maxReaders = activeLibrary.Level >= 2 ? 6 : 3;
                foreach (var v in rt.Residents)
                {
                    if (readers >= maxReaders) break;
                    if (v == null || !v.Alive || v.Sick || v.Possessed || v.Carried || v.CampaignId != 0 || v.IsCaptive) continue;
                    var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
                    if (stage != LifeStage.Adult && stage != LifeStage.Elder) continue;
                    if (v.Action != ActionType.Idle && v.Action != ActionType.Wander && v.Action != ActionType.Rest && v.Action != ActionType.Study) continue;
                    if (VillagerBrain.HasUrgentNeed(v)) continue;
                    float d = SphericalMath.ArcDistance(v.Position, libDoor, R);
                    if (d > 5.2f)
                    {
                        if (_rng.NextDouble() < 0.14)
                        {
                            _brain.OrderMove(v, rt, libDoor);
                            readers++;
                        }
                    }
                    else
                    {
                        readers++;
                        activeLibrary.Producing = true;
                        // Reading improves villager skills + settlement research + happiness!
                        float xp = activeLibrary.Level >= 2 ? 12f : 7f;
                        int skCount = Enum.GetValues(typeof(SkillType)).Length;
                        var sk = (SkillType)((v.Id + (int)(_clock.State.TotalMinutes / 60.0)) % skCount);
                        v.AddXp(sk, xp);
                        v.Happiness = Mathf.Min(100f, v.Happiness + 3f);
                        s.ResearchPoints += activeLibrary.Level >= 2 ? 0.65f : 0.35f;
                    }
                }
            }
        }

        /// <summary>Stage 82 (report 095153): keeps fountains well clear of statues, buildings, campfires, cemeteries and plazas.</summary>
        static bool IsFountainSpotBlocked82(SettlementData s, Vector3 cand, float R)
        {
            if (s == null) return true;
            if (SphericalMath.ArcDistance(cand, s.Center, R) < 6.8f) return true;
            if (s.Statues != null)
            {
                for (int si = 0; si < s.Statues.Count; si++)
                    if (s.Statues[si] != null && SphericalMath.ArcDistance(cand, s.Statues[si].Position, R) < 6.8f)
                        return true;
            }
            if (s.Buildings != null)
            {
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                {
                    var bd = s.Buildings[bi];
                    if (bd == null || bd.Burned) continue;
                    float clear = BuildingCatalog.Footprint(bd.Type) + 4.4f;
                    if (SphericalMath.ArcDistance(cand, bd.Position, R) < clear)
                        return true;
                }
            }
            if (s.HasCemetery && SphericalMath.ArcDistance(cand, s.Cemetery, R) < Mathf.Max(6.5f, s.CemeteryRadius) + 4.5f)
                return true;
            return false;
        }
    }
}
