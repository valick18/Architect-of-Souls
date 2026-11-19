using UnityEngine;
using VillageLife.Core;
using VillageLife.Villagers;

namespace VillageLife.Settlements
{
    /// <summary>
    /// War draft: who of a settlement goes to war (warbands, defenders at the campfire, the fighters of a quick
    /// raid, people who rush to help against the god's body). SettlementData.WarDraft: 0 = the custom of the
    /// community (grown-up men and women, exactly the behaviour before the draft existed), 1 men only, 2 women only,
    /// 3 men and women, 4 everybody but children (teens of both sexes too), 5 everybody, even children.
    /// Mothers with babies, the sick, the badly wounded, prisoners, the possessed body and elders (from warbands)
    /// stay excluded by the callers as before. The god sets the rule in the Diplomacy panel; while the god has not
    /// chosen, the council may call everyone but children to arms when the enemy is much stronger.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const int DraftCustom = 0, DraftMen = 1, DraftWomen = 2, DraftBoth = 3, DraftNoChildren = 4, DraftEveryone = 5;

        public static readonly string[] DraftNames =
            { "Звичай громади", "Лише чоловіки", "Лише жінки", "Чоловіки й жінки", "Усі, крім дітей", "Усі, навіть діти" };

        /// <summary>The stored rule (0..5); anything out of range counts as the custom of the community.</summary>
        public static int DraftRule(SettlementData s) => s == null || s.WarDraft < DraftCustom || s.WarDraft > DraftEveryone ? DraftCustom : s.WarDraft;

        /// <summary>The rule in force (the custom of the community is "men and women").</summary>
        public static int EffectiveDraft(SettlementData s)
        {
            int r = DraftRule(s);
            return r == DraftCustom ? DraftBoth : r;
        }

        public static string DraftName(int rule) => DraftNames[Mathf.Clamp(rule, 0, DraftNames.Length - 1)];

        static float MinChildFighterAge(SpeciesDefinition sp) => Mathf.Max(7f, sp.TeenAge * 0.7f);

        static bool DraftSexOk(VillagerData v, int rule) =>
            rule == DraftMen ? v.Gender == Gender.Male : rule == DraftWomen ? v.Gender == Gender.Female : true;

        /// <summary>
        /// May this person be picked as a fighter under the draft of its settlement? The flags keep the old behaviour
        /// of each caller under the custom rule: teens / elders / children that the caller already allowed before.
        /// Prisoners and people walking home from captivity never fight.
        /// </summary>
        public bool MayFight(VillagerData v, bool teensByCustom, bool eldersByCustom, bool childrenByCustom)
        {
            if (v == null || !v.Alive || v.IsCaptive || v.ReturningHome) return false;
            int rule = DraftRule(GetSettlement(v.SettlementId));
            if (!DraftSexOk(v, rule)) return false;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            switch (sp.StageOf(v.AgeYears))
            {
                case LifeStage.Child:
                    if (sp.IsInfant(v.AgeYears)) return false;
                    if (rule == DraftEveryone) return v.AgeYears >= MinChildFighterAge(sp);
                    return childrenByCustom && (rule == DraftCustom || rule == DraftBoth);
                case LifeStage.Teen:
                    return teensByCustom || rule >= DraftNoChildren;
                case LifeStage.Elder:
                    return eldersByCustom;
                default:
                    return true;
            }
        }

        /// <summary>Weight of a resident in the fighting strength of the village. Rule 0 / 3 give the old weights
        /// (adult 1, teen 0.4, elder 0.3, child 0); people the draft leaves at home count a little (they defend the camp).</summary>
        static float DraftWeight(VillagerData v, int rule)
        {
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            float w;
            if (stage == LifeStage.Adult) w = 1f;
            else if (stage == LifeStage.Teen) w = rule >= DraftNoChildren ? 0.7f : 0.4f;
            else if (stage == LifeStage.Elder) w = 0.3f;
            else w = rule == DraftEveryone && !sp.IsInfant(v.AgeYears) && v.AgeYears >= MinChildFighterAge(sp) ? 0.25f : 0f;
            if (w > 0f && !DraftSexOk(v, rule)) w *= 0.3f;
            return w;
        }

        /// <summary>The god decides who goes to war (Diplomacy panel). The council does not change it afterwards.</summary>
        public void GodSetDraft(SettlementData s, int rule)
        {
            if (s == null) return;
            rule = Mathf.Clamp(rule, DraftCustom, DraftEveryone);
            s.WarDraft = rule;
            s.WarDraftByCouncil = false;
            LogSettlementDeed(s, "на війну йдуть: " + DraftName(rule).ToLowerInvariant(),
                rule == DraftEveryone ? "зброю беруть навіть діти" : rule == DraftNoChildren ? "підлітки стають поряд із дорослими" : null);
        }

        /// <summary>Daily: while the god has not chosen, the council calls everyone but children to arms when the
        /// enemy is much stronger or the village is worn out by war, and goes back to the custom when the danger is over.</summary>
        void CouncilDraft(SettlementRuntime rt)
        {
            var s = rt.Data;
            if (s.WarDraft != DraftCustom && !s.WarDraftByCouncil) return;   // the god's choice stays
            int want = DraftCustom;
            if (AtWarAny(s))
            {
                float mine = MilitaryStrength(rt), worst = 0f;
                foreach (var w in s.Wars)
                {
                    var e = GetSettlement(w.EnemyId);
                    if (e != null && e.Population > 0) worst = Mathf.Max(worst, MilitaryStrength(e));
                }
                bool active = s.WarDraftByCouncil && s.WarDraft == DraftNoChildren;
                if (worst > mine * (active ? 1.1f : 1.4f) || s.WarWeariness > 70f) want = DraftNoChildren;
            }
            int now = s.WarDraftByCouncil ? s.WarDraft : DraftCustom;
            if (want == now) return;
            if (want == DraftCustom)
            {
                s.WarDraft = DraftCustom;
                s.WarDraftByCouncil = false;
                Notifications.Post("«" + s.Name + "»: рада розпустила підлітків додому: на війну знову йдуть лише дорослі.", s.Center);
            }
            else
            {
                s.WarDraft = want;
                s.WarDraftByCouncil = true;
                Notifications.Post("«" + s.Name + "»: ворог сильніший, рада кличе до зброї всіх, крім дітей.", s.Center);
            }
        }
    }
}
