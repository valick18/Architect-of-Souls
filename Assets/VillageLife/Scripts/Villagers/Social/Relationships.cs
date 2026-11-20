using System;
using UnityEngine;

namespace VillageLife.Villagers
{
    [Serializable]
    public sealed class Relationship
    {
        public int OtherId;
        public float Value;     // -100..100
        public int Meetings;
    }

    public static class SocialUtil
    {
        /// <summary>Fix pack 5: how much faster affection grows between two who may court (was 1.6).</summary>
        public const float CourtshipWarmth = 2.2f;

        public static Relationship Get(VillagerData v, int otherId, bool create)
        {
            for (int i = 0; i < v.Relationships.Count; i++)
                if (v.Relationships[i].OtherId == otherId) return v.Relationships[i];
            if (!create) return null;
            var r = new Relationship { OtherId = otherId };
            v.Relationships.Add(r);
            return r;
        }

        public static float ValueOf(VillagerData v, int otherId)
        {
            var r = Get(v, otherId, false);
            return r != null ? r.Value : 0f;
        }

        public static float ValueOf(VillagerData v, VillagerData other) => other == null ? 0f : ValueOf(v, other.Id);

        /// <summary>One conversation step. Friendly pairs bond, two aggressive villagers may quarrel.</summary>
        public static void Interact(VillagerData a, VillagerData b, float minutes, System.Random rng)
        {
            float h = minutes / 60f;
            float warmth = (a.Traits.Friendliness + b.Traits.Friendliness) * 0.5f;
            float clash = a.Traits.Aggression * b.Traits.Aggression;
            float delta = (6f + 10f * warmth) * h;
            if (clash > 0.45f && rng.NextDouble() < 0.3 * h * 10.0) delta = -12f * h * 3f;
            else if (CanCourt(a, b)) delta *= CourtshipWarmth; // romance between unmarried adults grows faster
            Change(a, b, delta);
        }

        public static void Change(VillagerData a, VillagerData b, float delta)
        {
            var ra = Get(a, b.Id, true);
            var rb = Get(b, a.Id, true);
            ra.Value = Mathf.Clamp(ra.Value + delta, -100f, 100f);
            rb.Value = Mathf.Clamp(rb.Value + delta, -100f, 100f);
        }

        public static void CountMeeting(VillagerData a, VillagerData b)
        {
            Get(a, b.Id, true).Meetings++;
            Get(b, a.Id, true).Meetings++;
        }

        /// <summary>
        /// Unmarried adults of opposite gender. Stage 28: kinship no longer forbids a couple (brothers and sisters of the
        /// first families must be able to marry, or a village founded by two people could never grow): the family tree
        /// is only the history of the people. Courtship still prefers somebody outside the family when there is anyone
        /// (SettlementManager.BestSweetheart: KinPreference).
        /// </summary>
        public static bool CanCourt(VillagerData a, VillagerData b)
        {
            if (a == null || b == null || a == b) return false;
            if (a.Gender == b.Gender || a.IsMarried || b.IsMarried) return false;
            if (a.IsCaptive || b.IsCaptive) return false;   // prisoners of war are never courted
            if (a.AgeYears < 16f || b.AgeYears < 16f) return false;
            return true;
        }

        /// <summary>
        /// Stage 28: may the GOD make these two a couple («Звести пару», «Знайти пару», a prayer for a partner, a person
        /// created next to a single one)? Two unmarried free adults of opposite sex — kinship is never asked: when the god
        /// steps in, a brother and a sister (or any relatives) always may become a family, whatever courtship prefers.
        /// </summary>
        public static bool GodMayPair(VillagerData a, VillagerData b)
        {
            if (a == null || b == null || a == b) return false;
            if (a.Gender == b.Gender || a.IsMarried || b.IsMarried) return false;
            if (a.IsCaptive || b.IsCaptive) return false;
            return a.AgeYears >= 16f && b.AgeYears >= 16f;
        }

        public static bool Related(VillagerData a, VillagerData b)
        {
            if (a.MotherId == b.Id || a.FatherId == b.Id || b.MotherId == a.Id || b.FatherId == a.Id) return true;
            if (a.MotherId >= 0 && a.MotherId == b.MotherId) return true;
            if (a.FatherId >= 0 && a.FatherId == b.FatherId) return true;
            return false;
        }

        public static string Label(float value) =>
            value >= 60f ? "друг" : value >= 20f ? "приятель" : value <= -40f ? "неприязнь" : "знайомий";

        public static int CountFriends(VillagerData v)
        {
            int n = 0;
            foreach (var r in v.Relationships) if (r.Value >= 60f) n++;
            return n;
        }
    }
}
