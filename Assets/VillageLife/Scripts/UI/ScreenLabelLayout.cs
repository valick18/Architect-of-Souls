using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 13: one shared layout for every label drawn over the world (speech bubbles, floating texts, settlement
    /// markers). Each repaint frame starts empty; a label reserves its rectangle and the next one that would cover
    /// it is lifted above it (or moved aside), or skipped when there is no room. Windows are never covered.
    /// </summary>
    public static class ScreenLabelLayout
    {
        static int _frame = -1;
        static readonly List<Rect> Taken = new List<Rect>(64);

        static void Sync()
        {
            if (Time.frameCount == _frame) return;
            _frame = Time.frameCount;
            Taken.Clear();
        }

        public static bool Overlaps(Rect r)
        {
            Sync();
            for (int i = 0; i < Taken.Count; i++) if (Taken[i].Overlaps(r)) return true;
            return false;
        }

        public static void Reserve(Rect r)
        {
            Sync();
            Taken.Add(r);
        }

        /// <summary>Finds a free place for r: as is, then lifted by step up to 'lifts' times, then moved left / right.
        /// On success r is moved there, reserved and true is returned.</summary>
        public static bool TryPlace(ref Rect r, float step, int lifts = 3)
        {
            Sync();
            Rect c = r;
            for (int i = 0; i <= lifts; i++)
            {
                c.y = r.y - i * step;
                if (Free(c)) { r = c; Taken.Add(c); return true; }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                c = r;
                c.x = r.x + s * (r.width * 0.55f + 6f);
                if (Free(c)) { r = c; Taken.Add(c); return true; }
            }
            return false;
        }

        static bool Free(Rect c) => !Overlaps(c) && !UiBlocker.OverlapsUi(c);
    }
}
