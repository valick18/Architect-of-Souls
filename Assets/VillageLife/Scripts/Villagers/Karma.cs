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
            if (string.IsNullOrEmpty(what)) return;
            v.LastGoodDeed = what;
            if (story) Story(v, what);
        }

        public static void Bad(VillagerData v, string what, bool story = false)
        {
            if (v == null || string.IsNullOrEmpty(what)) return;
            v.LastMisdeed = what;
            if (story) Story(v, what);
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
