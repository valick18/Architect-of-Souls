using UnityEngine;
using VillageLife.Economy;
using VillageLife.Jobs;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 33: tools by trade and drawing water at a well.
    /// - Every grown-up with a trade carries its tool while walking or standing about: the woodcutter an axe, the miner a
    ///   pickaxe, the builder a hammer, the hunter a spear, the herder a crook, the scholar a scroll, the explorer a stick.
    ///   The worker carries the tool of the work on the way to it too (before, the tool showed only during the work).
    /// - At a well (BuildingView.IsWellNode33) the drinker stands, turns the windlass with one hand and holds the post with
    ///   the other, then lifts the bucket with both hands and drinks.
    /// </summary>
    public sealed partial class VillagerView
    {
        // Stage 34: the healer's bundle of herbs and the fisher's rod carried upright (no line)
        const int ToolHerbs34 = 14, ToolRodCarry34 = 15;

        int WorkTool33(ActionType action)
        {
            if (action == ActionType.Build) return ToolHammer;
            var w = Data.WorkType;
            return w == ResourceType.Wood ? ToolAxe : w == ResourceType.Stone ? ToolPick : w == ResourceType.Fish ? (UsesFishingNet41() ? ToolFishingNet41 : ToolRodCarry34) : -1;
        }

        int ProfessionTool33()
        {
            if (_stage != LifeStage.Adult) return -1;
            switch (Data.Profession)
            {
                case Profession.Woodcutter: return ToolAxe;
                case Profession.Miner: return ToolPick;
                case Profession.Builder: return ToolHammer;
                case Profession.Hunter: return ToolSpear;
                case Profession.Herder: return ToolStaff;
                case Profession.Scholar: return ToolScroll;
                case Profession.Explorer: return ToolStick;
                case Profession.Fisher: return UsesFishingNet41() ? ToolFishingNet41 : ToolRodCarry34;   // Stage 34 + Stage 41
                case Profession.Healer: return ToolHerbs34;
            }
            return -1;
        }

        void WellDrawPose33(Vector3[] a, float t)
        {
            float f = Mathf.Repeat(t / 9f, 1f);
            VillageLife.Buildings.BuildingView.WellBusy34[Data.TargetNodeId] = new Vector2(Time.time, f);   // Stage 34: the bucket follows the crank
            for (int side = 0; side < 2; side++) LegFlat(a, side, side == 0 ? -8f : 6f, 6f, 10f);
            if (f < 0.72f)   // turning the crank: the bucket goes down and comes up
            {
                float c = t * 3.2f;
                Torso(a, 12f + Mathf.Sin(c) * 4f, 6f, 2f, 8f);
                Arm(a, 1, -70f + Mathf.Sin(c) * 28f, 10f, -50f + Mathf.Cos(c) * 26f, -10f, 0f);
                Arm(a, 0, -62f, 6f, -40f, -18f, 0f);
                _key += 1;
            }
            else             // the bucket is up: both hands lift it, a long drink
            {
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - 0.72f) / 0.08f));
                Torso(a, Mathf.Lerp(12f, 2f, u), 4f, 2f, Mathf.Lerp(8f, -14f, u));
                for (int side = 0; side < 2; side++) Arm(a, side, Mathf.Lerp(-60f, -95f, u), 10f, Mathf.Lerp(-40f, -120f, u), -24f, 10f);
                _tMouth = u > 0.9f ? 0.15f + 0.1f * Mathf.Abs(Mathf.Sin(t * 6f)) : 0f;
                _key += 2;
            }
            _tNoLook = true;
        }
    }
}
