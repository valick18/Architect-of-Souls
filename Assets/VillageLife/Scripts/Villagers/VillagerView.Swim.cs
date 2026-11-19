using UnityEngine;
using VillageLife.Core;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 24: swimming. In deep water (more than half a unit, and the real ground lies under the surface) a
    /// villager is drawn at the surface of the sea or the lake, never walking on it or on the bottom: lying in the
    /// water with a crawl stroke while moving, treading water up to the chest while standing.
    /// </summary>
    public sealed partial class VillagerView
    {
        bool InDeepWater(Vector3 dir, Vector3 ground)
        {
            var pd = _planet.Data;
            if (!pd.IsWater(dir) || pd.WaterDepth(dir) < 0.5f) return false;
            float surface = pd.Radius + Mathf.Max(0f, pd.WaterLevelAt(dir));
            return (ground - _planet.Center).magnitude < surface + 0.05f;
        }

        void SwimFrame(Vector3 dir, Vector3 face, bool moving, float dt, float camDist)
        {
            var pd = _planet.Data;
            float surface = pd.Radius + Mathf.Max(0f, pd.WaterLevelAt(dir));
            float sc = _visual != null ? _visual.localScale.y : 1f;
            Vector3 right = Vector3.Cross(dir, face).normalized;
            Quaternion upright = Quaternion.LookRotation(face, dir);
            Quaternion rot = moving ? Quaternion.AngleAxis(72f, right) * upright : upright;
            Vector3 pos = _planet.Center + dir * (surface - (moving ? 0.3f : 1.25f) * sc);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, pos, MathUtil.Damp(10f, dt)), Quaternion.Slerp(transform.rotation, rot, MathUtil.Damp(6f, dt)));
            _lastPos = transform.position;
            UpdateCarry(false);
            SetTool(-1);
            if (camDist >= AnimationDistance) return;
            float t = Time.time * (moving ? 2.6f : 1.6f) + Data.Id;
            BeginPose();
            for (int side = 0; side < 2; side++)
            {
                float ph = side == 0 ? 0f : Mathf.PI;
                if (moving)
                {
                    float s = Mathf.Sin(t + ph);
                    Arm(_pose, side, -90f - s * 80f, 15f + Mathf.Max(0f, s) * 20f, -25f - Mathf.Max(0f, -s) * 40f);
                    Leg(_pose, side, Mathf.Sin(t * 2.4f + ph) * 18f, 2f, 12f, 25f);
                }
                else
                {
                    Arm(_pose, side, -25f, 55f + Mathf.Sin(t + ph) * 20f, -45f);
                    Leg(_pose, side, -30f + Mathf.Sin(t * 1.3f + ph) * 25f, 4f, 45f + Mathf.Sin(t * 1.3f + ph + 1f) * 25f, 20f);
                }
            }
            _pose[JHead] = moving ? new Vector3(-35f, Mathf.Sin(t) * 25f, 0f) : new Vector3(-6f, Mathf.Sin(t * 0.4f) * 20f, 0f);
            _tMouth = moving ? 0.3f : 0.1f;
            BlendPose(0f);
            _moveBlend = 0f;
            ApplyPose(dt, false, t);
            _visual.localPosition = Vector3.zero;
            _visual.localRotation = Quaternion.Slerp(_visual.localRotation, Quaternion.identity, MathUtil.Damp(10f, dt));
        }
    }
}
