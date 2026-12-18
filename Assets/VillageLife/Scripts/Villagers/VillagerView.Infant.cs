using UnityEngine;
using VillageLife.Core;
using VillageLife.World;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 23: the first day of a life. A newborn is a tiny swaddled baby tied in a sling over the shoulder of its
    /// mother (or whoever carries it, VillagerData.CarrierId): it rides on her chest wherever she goes, curled up,
    /// the head on her shoulder, and hides with her when she sleeps indoors. Without a carrier it lies swaddled.
    /// </summary>
    public sealed partial class VillagerView
    {
        GameObject _swaddle, _sling;

        void EnsureSwaddle()
        {
            if (_swaddle != null) return;
            var cloth = MaterialFactory.Get(new Color(0.93f, 0.89f, 0.80f));
            float H = _rig != null && _rig.Height > 0.1f ? _rig.Height : 1.1f;   // model units (the visual scales it)
            // a soft bundle from the feet up to the chest: only the head peeps out
            _swaddle = PrimitiveFactory.Create("Swaddle", PrimitiveType.Capsule, _visual, new Vector3(0f, 0.34f * H, 0.02f * H), new Vector3(0.34f * H, 0.35f * H, 0.3f * H), cloth);
            _renderers = GetComponentsInChildren<Renderer>(true);
        }

        void DropSwaddle()
        {
            if (_swaddle != null) { Destroy(_swaddle); _swaddle = null; }
            if (_sling != null) { Destroy(_sling); _sling = null; }
            if (_renderers != null) _renderers = GetComponentsInChildren<Renderer>(true);
        }

        /// <summary>True when this frame was handled (the baby rides on its carrier).</summary>
        bool UpdateInfant(float dt)
        {
            if (!_species.IsInfant(Data.AgeYears))
            {
                if (Data.CarrierId >= 0) Data.CarrierId = -1;
                if (_swaddle != null || _sling != null) DropSwaddle();
                return false;
            }
            EnsureSwaddle();
            VillagerView carrier = null;
            if (Data.CarrierId >= 0) s_byId.TryGetValue(Data.CarrierId, out carrier);
            if (carrier == null || carrier.Data == null || carrier._rig == null || carrier._visual == null)
            {
                if (_sling != null) _sling.SetActive(false);
                return false;   // lies swaddled by the fire: the ordinary update (rest pose)
            }
            bool visible = carrier._renderersOn;
            SetRenderers(visible);
            Transform ct = carrier.transform;
            if (!visible) { transform.position = ct.position; _lastPos = ct.position; return true; }

            float cs = carrier._visual.localScale.y;
            float h = carrier.HeadHeight();
            // Fix pack 3: the seat follows the carrier's real pose (her chest joint). It hung at a fixed height over her
            // feet, so when she sat, knelt, bowed or lay down to sleep or rest the baby floated in the air.
            var cr = carrier._rig;
            Transform chest = cr.Joints[JChest];
            float chestRest = cr.HipsRest.y + cr.Joints[JSpine].localPosition.y + chest.localPosition.y;   // model units, standing
            float hm = h / Mathf.Max(1e-3f, cs);   // her head height in model units
            bool lying = carrier._lie > 0.5f;
            Vector3 up = chest.up, fwd = chest.forward, right = chest.right;
            Vector3 seat;
            Quaternion rot;
            if (lying)
            {
                // she lies on her side: the baby is laid on the ground in front of her chest, on its back, head by hers
                Vector3 near = chest.position + ct.forward * (0.42f * cs);
                Vector3 gdir = _planet.DirectionOf(near);
                if (!_planet.TryGetGround(gdir, out var gp, out _)) gp = near;
                Vector3 along = Vector3.ProjectOnPlane(chest.up, gdir);
                if (along.sqrMagnitude < 1e-6f) along = Vector3.ProjectOnPlane(-ct.right, gdir);
                if (along.sqrMagnitude < 1e-6f) along = Vector3.ProjectOnPlane(ct.forward, gdir);
                seat = gp + gdir * (HeadHeight() * 0.15f);
                rot = Quaternion.LookRotation(gdir, along.normalized);
            }
            else
            {
                // on the chest, a little to the left, the head on the left shoulder; turned toward the mother
                seat = chest.position + chest.rotation * (new Vector3(-0.07f, hm * 0.55f - chestRest, 0.2f) * cs);
                rot = Quaternion.LookRotation(-fwd, Quaternion.AngleAxis(-12f, right) * up) * Quaternion.Euler(-14f, 0f, 8f);
            }
            // Stage 89: snap directly to chest seat so the baby never lags onto the mother's back during fast-forward!
            transform.SetPositionAndRotation(seat, rot);
            _lastPos = transform.position;

            // the sling: from the baby's back over the mother's right shoulder
            if (_sling == null)
            {
                var c = carrier.Data.Appearance != null ? carrier.Data.Appearance.Clothes * 0.75f : new Color(0.5f, 0.35f, 0.25f);
                c.a = 1f;
                _sling = PrimitiveFactory.Create("Sling", PrimitiveType.Cube, transform, Vector3.zero, Vector3.one, MaterialFactory.Get(c));
                _renderers = GetComponentsInChildren<Renderer>(true);
            }
            _sling.SetActive(!lying);   // Fix pack 3: laid down beside her: no sling
            Vector3 a = transform.position + up * (HeadHeight() * 0.35f) + fwd * (0.05f * cs);
            Vector3 b = chest.position + chest.rotation * (new Vector3(0.16f, hm * 0.83f - chestRest, -0.02f) * cs);   // her right shoulder
            Vector3 d = b - a;
            if (!lying && d.sqrMagnitude > 1e-6f)
            {
                _sling.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(d, fwd));
                Vector3 ls = transform.lossyScale;
                _sling.transform.localScale = new Vector3(0.09f / Mathf.Max(1e-3f, ls.x), 0.018f / Mathf.Max(1e-3f, ls.y), d.magnitude / Mathf.Max(1e-3f, ls.z));
            }

            // curled up: knees drawn in, little fists by the face, the head resting on the shoulder
            float t = Time.time + Data.Id;
            BeginPose();
            for (int side = 0; side < 2; side++)
            {
                Leg(_pose, side, -75f, 6f, 85f, 15f);
                Arm(_pose, side, -55f + Mathf.Sin(t * 0.8f + side) * 4f, 12f, -110f);
            }
            _pose[JSpine] = new Vector3(18f, 0f, 0f);
            _pose[JHead] = new Vector3(8f + Mathf.Sin(t * 0.5f) * 3f, 35f, 12f);
            _tMouth = 0f;
            _tLid = lying ? 1f : 0.7f;   // dozing (asleep when laid down beside her: fix pack 3)
            BlendPose(0f);
            _moveBlend = 0f;
            ApplyPose(dt, false, t);
            _visual.localPosition = Vector3.zero;
            _visual.localRotation = Quaternion.Slerp(_visual.localRotation, Quaternion.identity, MathUtil.Damp(10f, dt));
            UpdateCarry(false);
            SetTool(-1);
            return true;
        }
    }
}
