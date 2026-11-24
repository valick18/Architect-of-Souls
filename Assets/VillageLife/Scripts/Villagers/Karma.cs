using System.Collections.Generic;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 23: good and evil deeds of a person. Good deeds (healing the sick, taking in an orphan, building for the
    /// village, digging graves for the dead, putting out fires, helping the family) raise GoodDeeds; evil ones stay in Misdeeds
    /// (Fix pack 6: carrying a coffin is karma-neutral; digging the grave still counts)
    /// (pranks, theft, fights, betrayal, coups). The window «Добро і зло» lists the kindest and the most wicked
    /// people, the god blesses or punishes them there.
    /// </summary>
    public static class Karma
    {
        /// <summary>Current game day (set by SettlementManager), for the life story.</summary>
        public static System.Func<int> Today;

        public static void Good(VillagerData v, int points, string what, bool story = false)
        {
            if (v == null || !v.Alive) return;
            v.GoodDeeds += points;
            if (v.Misdeeds > 0 || v.Murders68 > 0)
            {
                v.GoodDeedsSinceSin67 += points;
                int needed = v.Murders68 > 0 ? v.Murders68 * 10 : 3;
                if (v.GoodDeedsSinceSin67 >= needed) v.Repented67 = true;
            }
            if (string.IsNullOrEmpty(what)) return;
            v.LastGoodDeed = what;
            if (v.GoodLog67 == null) v.GoodLog67 = new List<string>();
            int day = Today != null ? Today() : 0;
            v.GoodLog67.Add(day > 0 ? ("Д." + day + ": " + what) : what);
            if (v.GoodLog67.Count > 12) v.GoodLog67.RemoveAt(0);
            if (story) Story(v, what);
        }

        public static void Bad(VillagerData v, string what, bool story = false)
        {
            if (v == null || string.IsNullOrEmpty(what)) return;
            v.LastMisdeed = what;
            v.Repented67 = false;
            v.GoodDeedsSinceSin67 = 0;
            if (v.SinLog67 == null) v.SinLog67 = new List<string>();
            int day = Today != null ? Today() : 0;
            v.SinLog67.Add(day > 0 ? ("Д." + day + ": " + what) : what);
            if (v.SinLog67.Count > 15) v.SinLog67.RemoveAt(0);
            if (story) Story(v, what);
        }

        /// <summary>
        /// Stage 68: Records a human kill.
        /// - If selfDefense is true (defending oneself or home village against an attacker): the kill is FORGIVEN (0 Misdeeds, recorded in GoodLog67/History as forgiven self-defense).
        /// - If selfDefense is false (murder / unprovoked kill): adds +1 to Murders68 and +5 to Misdeeds (-10 KarmaScore, requiring 10 good deeds to atone!).
        /// </summary>
        public static void RecordKill68(VillagerData killer, string victimName, bool selfDefense)
        {
            if (killer == null) return;
            string who = string.IsNullOrEmpty(victimName) ? "людину" : victimName;
            if (selfDefense)
            {
                killer.SelfDefenseKills68++;
                string msg = "самооборона: захищаючись, убив(ла) нападника " + who + " (пробачено)";
                if (killer.GoodLog67 == null) killer.GoodLog67 = new List<string>();
                int day = Today != null ? Today() : 0;
                killer.GoodLog67.Add(day > 0 ? ("Д." + day + ": " + msg) : msg);
                if (killer.GoodLog67.Count > 12) killer.GoodLog67.RemoveAt(0);
                Story(killer, msg);
            }
            else
            {
                killer.Murders68++;
                killer.Misdeeds += 5;   // 5 Misdeeds x 2 = -10 KarmaScore -> requires 10 GoodDeeds to atone!
                Bad(killer, "вбивство " + who + " (потрібно 10 добрих справ для спокути)", true);
            }
        }

        /// <summary>Stage 67: marks genuine repentance (e.g., church prayer, divine pardon, or prolonged good deeds).</summary>
        public static void MarkRepented67(VillagerData v)
        {
            if (v == null || v.Misdeeds <= 0) return;
            v.Repented67 = true;
        }

        /// <summary>Above zero: kind, below zero: wicked. One misdeed weighs as two good deeds.</summary>
        public static int Score(VillagerData v) => v == null ? 0 : v.GoodDeeds - v.Misdeeds * 2;

        static void Story(VillagerData v, string text)
        {
            if (v.History == null) v.History = new List<string>();
            v.History.Add("День " + (Today != null ? Today() : 0) + ": " + text);
            if (v.History.Count > 60) v.History.RemoveAt(0);
        }
    }
}
