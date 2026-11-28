using UnityEngine;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.World;

namespace VillageLife.Villagers
{
    /// <summary>Stage 12: anglers face the water and the line runs from the rod tip to a bobber on the water surface.</summary>
    public sealed partial class VillagerView
    {
        Vector3 _waterTangent;
        float _waterDist = -1f, _waterTimer;
        Vector3 _waterAt;

        bool IsFishing => Data.Phase == ActionPhase.Performing && Data.Action == ActionType.Work && Data.WorkType == ResourceType.Fish;

        void RefreshWater(Vector3 dir)
        {
            _waterTimer -= Time.deltaTime;
            if (_waterTimer > 0f && (dir - _waterAt).sqrMagnitude < 1e-9f) return;
            _waterTimer = 1f;
            _waterAt = dir;
            if (!ShoreUtil.NearestWater(_planet.Data, dir, 9f, out _waterTangent, out _waterDist)) _waterDist = -1f;
        }

        bool TryFishingFace(Vector3 p, Vector3 dir, out Vector3 face)
        {
            face = Vector3.zero;
            if (!IsFishing) return false;
            RefreshWater(dir);
            if (_waterDist < 0f) return false;
            face = SphericalMath.ProjectTangent(_waterTangent, dir, transform.forward);
            return true;
        }

        /// <summary>Points the fishing line from the rod tip at a bobber floating on the water in front of the angler.</summary>
        void AimFishingLine(CharacterRig r)
        {
            var line = r.RodLine;
            // Stage 72 (report 165349): hide stretched fishing line during high-speed fast-forward!
            if (_clock != null && _clock.EffectiveSpeed > 8f)
            {
                line.localScale = Vector3.zero;
                return;
            }
            Vector3 dir = Data.Position.normalized;
            RefreshWater(dir);
            Vector3 tip = line.position;
            Vector3 target;
            if (_waterDist >= 0f)
                target = ShoreUtil.WaterPoint(_planet.Center, _planet.Data, dir, _waterTangent, _waterDist + 1.8f + Mathf.Sin(Time.time * 0.7f + Data.Id) * 0.15f);
            else
                target = tip - transform.up * 1.2f + transform.forward * 0.4f;   // no water near: the line just hangs
            Vector3 d = target - tip;
            float len = d.magnitude;
            if (len < 0.05f || len > 5.5f) { line.localScale = Vector3.zero; return; }
            line.rotation = Quaternion.FromToRotation(Vector3.down, d / len);
            float parentScale = line.parent != null ? Mathf.Max(0.01f, line.parent.lossyScale.y) : 1f;
            line.localScale = new Vector3(1f, Mathf.Clamp(len / (1.85f * parentScale), 0.2f, 4.5f), 1f);
        }
    }
}
