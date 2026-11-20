using UnityEngine;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.God
{
    /// <summary>Stage 28: the settings of the god's tool «Розширити плато» (PlateauPanel changes them).</summary>
    public static class PlateauTool
    {
        /// <summary>Radius of the perfectly flat ground under the brush (world units).</summary>
        public static float Radius = 10f;
        /// <summary>Width of the smooth slope round it.</summary>
        public static float Slope = 9f;
        /// <summary>Keep one height for every stroke (true) or take the height of the point where a stroke starts.</summary>
        public static bool FixedHeight;
        /// <summary>The height of the plateau (units above the sea): of the last stroke, or the fixed one.</summary>
        public static float Height = 2f;
        public const float MinRadius = 4f, MaxRadius = 40f, MinSlope = 3f, MaxSlope = 40f;

        /// <summary>Faith for one imprint of the brush (bigger brushes cost more).</summary>
        public static float StampCost => 0.6f + Radius * 0.07f;
    }

    /// <summary>
    /// Stage 28: «Розширити плато». The god presses on level ground (a village square, the top of a hill) and drags:
    /// wherever the brush goes, the ground is pulled to the height of that first point — hills are cut, hollows filled,
    /// the top of a hill grows into a wide plateau — with a smooth slope down to the natural land at the edge (no walls,
    /// no pits). Stroke by stroke the level ground grows in any direction. Works everywhere on the planet, also next to
    /// villages: the brush never moves the ground under houses, fires, cemeteries or statues, never floods anything and
    /// keeps away from villages on stilts. Every imprint is a real TerrainEdit (saved; meshes and colliders rebuilt).
    /// </summary>
    public sealed partial class GodPowers
    {
        bool _plateauStroke;
        Vector3 _plateauLast;
        float _plateauTimer;
        int _plateauStamps;
        float _plateauFaith;
        string _plateauRefusal;

        public bool PlateauStroking => _plateauStroke;

        /// <summary>The height the brush would use at dir (the fixed height or the ground there, never under the sea).</summary>
        public float PlateauHeightAt(Vector3 dir)
        {
            var data = _planet.Data;
            if (PlateauTool.FixedHeight) return PlateauTool.Height;
            float e = data.IsWaterRaw(dir) ? data.Settings.LandBase + 0.6f : data.ElevationAt(dir.normalized);
            return Mathf.Max(e, data.Settings.LandBase + 0.6f);
        }

        /// <summary>Mouse pressed: the stroke takes its height here and makes the first imprint.</summary>
        public void PlateauBegin(Vector3 dir)
        {
            dir.Normalize();
            _plateauStroke = true;
            _plateauStamps = 0;
            _plateauFaith = 0f;
            _plateauRefusal = null;
            if (!PlateauTool.FixedHeight) PlateauTool.Height = PlateauHeightAt(dir);
            _plateauLast = dir;
            _plateauTimer = 0f;
            StampPlateau(dir, PlateauTool.Height);
        }

        /// <summary>Mouse held: a new imprint whenever the brush has moved far enough (a continuous plateau).</summary>
        public void PlateauDrag(Vector3 dir)
        {
            if (!_plateauStroke) return;
            dir.Normalize();
            _plateauTimer -= Time.unscaledDeltaTime;
            float step = Mathf.Max(1.2f, PlateauTool.Radius * 0.35f);
            float moved = SphericalMath.ArcDistance(dir, _plateauLast, _planet.Data.Radius);
            if (moved < step || _plateauTimer > 0f) return;
            // fill the gap so a fast stroke leaves no dents
            int n = Mathf.Clamp(Mathf.CeilToInt(moved / step), 1, 6);
            Vector3 from = _plateauLast;
            _plateauBatch.Clear();
            for (int i = 1; i <= n; i++)
            {
                Vector3 p = Vector3.Slerp(from, dir, i / (float)n).normalized;
                if (!StampPlateau(p, PlateauTool.Height, _plateauBatch)) break;
                _plateauLast = p;
            }
            // Stage 29: the imprints of this frame rebuild the ground once, not once each
            TerrainShaper.ApplyMany(_planet, _plateauBatch);
            _plateauBatch.Clear();
            _plateauLast = dir;
            _plateauTimer = 0.06f;
        }

        /// <summary>Mouse released: what the stroke did.</summary>
        public void PlateauEnd()
        {
            if (!_plateauStroke) return;
            _plateauStroke = false;
            string msg = _plateauStamps > 0
                ? "Плато розширено: " + _plateauStamps + " мазк" + (_plateauStamps == 1 ? "а" : "ів") + " на висоті " + PlateauTool.Height.ToString("0.0") + " (віри: " + _plateauFaith.ToString("0") + ")" +
                  (_plateauRefusal != null ? ". " + _plateauRefusal : "")
                : _plateauRefusal ?? "Тут земля вже рівна на цій висоті";
            Notifications.Post(msg);
            PowerApplied?.Invoke(GodPower.Plateau, _plateauLast, _plateauStamps > 0);
        }

        /// <summary>One imprint of the brush at dir. False when it may not be made here (the reason is kept for the stroke).</summary>
        readonly System.Collections.Generic.List<TerrainEdit> _plateauBatch = new System.Collections.Generic.List<TerrainEdit>();

        /// <summary>batch != null: the edit is only added (the caller rebuilds the ground once for the whole batch).</summary>
        bool StampPlateau(Vector3 dir, float height, System.Collections.Generic.List<TerrainEdit> batch = null)
        {
            var data = _planet.Data;
            // Stage 29: no cap on the number of strokes: the planet keeps the result per area (TerrainTileStore)
            float cost = PlateauTool.StampCost;
            if (Faith < cost) { _plateauRefusal = "Бракує віри для плато (" + cost.ToString("0.0") + " за мазок)"; return false; }
            var e = TerrainShaper.Plateau(dir, PlateauTool.Radius, PlateauTool.Slope, height);
            // already level at this height: nothing to do (no useless edits)
            float before = data.ElevationAt(dir);
            float worst = Mathf.Abs(before - height);
            SphericalMath.TangentBasis(dir, out var t1, out var t2);
            for (int k = 0; k < 8 && worst < 0.15f; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector3 q = SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), PlateauTool.Radius * 0.9f / data.Radius);
                worst = Mathf.Max(worst, Mathf.Abs(data.ElevationAt(q) - height));
            }
            if (worst < 0.15f) return true;
            if (!_settlements.GroundEditSafe28(e, 0.35f, out string what))
            {
                _plateauRefusal = "Земля під " + what + " не зрушить: ведіть пензель поруч";
                return true;   // the stroke goes on elsewhere
            }
            if (height < before)
            {
                data.Edits.Add(e);
                string drowned = FloodedBy(dir, e.Radius);
                data.Edits.Remove(e);
                if (drowned != null) { _plateauRefusal = "Вода затопила б " + drowned; return true; }
            }
            if (batch != null) { data.Edits.Add(e); batch.Add(e); }
            else TerrainShaper.Apply(_planet, e);
            Faith -= cost;
            _plateauFaith += cost;
            _plateauStamps++;
            return true;
        }

        /// <summary>A single click (the right-click menu or a click without dragging): one imprint.</summary>
        bool PlateauClick(Vector3 dir, out string message)
        {
            PlateauBegin(dir);
            _plateauStroke = false;
            message = _plateauStamps > 0 ? "Земля вирівнялася на висоті " + PlateauTool.Height.ToString("0.0") + ": ведіть затиснутою ЛКМ, щоб розширити плато"
                                          : _plateauRefusal ?? "Тут земля вже рівна";
            return _plateauStamps > 0;
        }
    }
}
