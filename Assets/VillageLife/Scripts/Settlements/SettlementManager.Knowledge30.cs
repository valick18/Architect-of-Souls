using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Technologies;
using VillageLife.Villagers;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 30 (task part 8): technologies travel with people.
    /// Cause of the loss: knowledge lived only in SettlementData.Techs. Only the colony of the diplomacy AI copied it; people
    /// who left by other ways (god relocation and founding, exiles, karma, migration, a family resettling an abandoned
    /// village) arrived with nothing and their new village started from zero.
    /// Now every teen or adult who moves carries the technologies of the village they leave (VillagerData.KnownTechs,
    /// saved). A new or small village (founded in the last 3 days or up to 7 people) gets them at once; a grown one learns
    /// them from the newcomers over the next days (one a day, 35 %, lowest tier first, prerequisites first). Groups merge,
    /// nothing is duplicated, nothing is lost when the carrier dies or leaves, nothing comes without a carrier.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const float KnowledgeAdoptChance30 = 0.35f;

        static bool Carrier30(VillagerData v) =>
            v != null && v.Alive && SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) >= LifeStage.Teen;

        void CarryKnowledge30(VillagerData v, SettlementRuntime from, SettlementRuntime to)
        {
            if (v == null || from == null || to == null || from == to || !Carrier30(v)) return;
            if (v.KnownTechs == null) v.KnownTechs = new List<int>();
            if (from.Data.Techs != null)
                foreach (int t in from.Data.Techs) if (!v.KnownTechs.Contains(t)) v.KnownTechs.Add(t);
            var s = to.Data;
            if (s.Techs == null) s.Techs = new List<int>();
            int day = _clock != null ? _clock.State.Day : 0;
            bool young = day - s.FoundedDay <= 3 || to.Population <= 7;
            if (!young) return;   // a grown village learns from them over the next days (DailyKnowledge30)
            var learned = new List<string>();
            foreach (int t in v.KnownTechs)
                if (!s.Techs.Contains(t)) { s.Techs.Add(t); learned.Add(TechName30(t)); }
            if (learned.Count > 0)
                Notifications.Post("«" + s.Name + "»: " + v.FirstName + (v.Gender == Gender.Female ? " принесла" : " приніс") +
                                   " знання: " + Join30(learned), s.Center);
        }

        void DailyKnowledge30(int day)
        {
            foreach (var rt in _runtimes)
            {
                var s = rt.Data;
                if (s.Erased || rt.Population == 0) continue;
                if (s.Techs == null) s.Techs = new List<int>();
                TechDef best = null;
                VillagerData teacher = null;
                foreach (var v in rt.Residents)
                {
                    if (!Carrier30(v) || v.KnownTechs == null) continue;
                    foreach (int t in v.KnownTechs)
                    {
                        if (s.Techs.Contains(t)) continue;
                        var def = TechTree.Get((TechId)t);
                        if (def == null || !RequirementsMet30(s, def)) continue;
                        if (best == null || def.Tier < best.Tier) { best = def; teacher = v; }
                    }
                }
                if (best == null || _rng.NextDouble() > KnowledgeAdoptChance30) continue;
                s.Techs.Add((int)best.Id);
                Notifications.Post("«" + s.Name + "» перейняли від " + teacher.FirstName + ": " + best.Name, s.Center);
            }
        }

        static bool RequirementsMet30(SettlementData s, TechDef d)
        {
            if (d.Requires == null) return true;
            foreach (var r in d.Requires) if (!s.Techs.Contains((int)r)) return false;
            return true;
        }

        static string TechName30(int t)
        {
            var d = TechTree.Get((TechId)t);
            return d != null ? d.Name : ((TechId)t).ToString();
        }

        static string Join30(List<string> names)
        {
            if (names.Count <= 4) return string.Join(", ", names);
            return string.Join(", ", names.GetRange(0, 4)) + " та ще " + (names.Count - 4);
        }
    }
}
