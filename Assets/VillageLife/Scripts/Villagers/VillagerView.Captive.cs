using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Prisoners of war (SettlementManager.Captives): a bound prisoner wears rope round the wrists and the chest and
    /// sits with the hands tied behind the back; during forced labour only a rope on the ankles. Small primitives on
    /// the rig joints, built on demand; they die with the model when it is rebuilt (life stage) and are rebuilt then.
    /// </summary>
    public sealed partial class VillagerView
    {
        static Material s_ropeMat;
        CharacterRig _ropeRig;
        GameObject _ropeWristL, _ropeWristR, _ropeTorso, _ropeAnkleL, _ropeAnkleR;
        bool _ropesBound, _ropesAnkle;

        void UpdateCaptiveProps(bool visible)
        {
            var d = Data;
            bool bound = d != null && d.Alive && d.IsBound;
            bool labour = d != null && d.Alive && d.IsCaptive && !d.IsBound;
            if (_ropeRig != null && _ropeRig != _rig)
            {
                _ropeRig = null;   // the old model (and its ropes) is gone
                _ropeWristL = _ropeWristR = _ropeTorso = _ropeAnkleL = _ropeAnkleR = null;
                _ropesBound = _ropesAnkle = false;
            }
            if (!bound && !labour && _ropeRig == null) return;
            if (_ropeRig == null) BuildRopes();
            if (_ropeRig == null) return;
            bool show = visible && _renderersOn;
            ShowRopes(show && bound, show && labour);
        }

        void BuildRopes()
        {
            if (_rig == null || _rig.Joints == null) return;
            var J = _rig.Joints;
            if (J[CharacterRig.JHandL] == null || J[CharacterRig.JHandR] == null || J[CharacterRig.JChest] == null ||
                J[CharacterRig.JFootL] == null || J[CharacterRig.JFootR] == null) return;
            if (s_ropeMat == null) s_ropeMat = MaterialFactory.Get(new Color(0.66f, 0.55f, 0.36f), 0.05f);
            _ropeRig = _rig;
            float arm = Mathf.Max(0.035f, _rig.ArmRadius) * 2.6f;
            float leg = Mathf.Max(0.045f, _rig.LegRadius) * 2.4f;
            float chest = Mathf.Max(0.16f, _rig.ShoulderHalfWidth) * 2.2f;
            _ropeWristL = MakeRope("RopeWristL", J[CharacterRig.JHandL], Vector3.zero, new Vector3(arm, 0.025f, arm));
            _ropeWristR = MakeRope("RopeWristR", J[CharacterRig.JHandR], Vector3.zero, new Vector3(arm, 0.025f, arm));
            _ropeTorso = MakeRope("RopeTorso", J[CharacterRig.JChest], new Vector3(0f, _rig.TorsoLength * 0.12f, 0f), new Vector3(chest, 0.03f, chest * 0.8f));
            _ropeAnkleL = MakeRope("RopeAnkleL", J[CharacterRig.JFootL], Vector3.zero, new Vector3(leg, 0.025f, leg));
            _ropeAnkleR = MakeRope("RopeAnkleR", J[CharacterRig.JFootR], Vector3.zero, new Vector3(leg, 0.025f, leg));
            _ropesBound = _ropesAnkle = false;
        }

        static GameObject MakeRope(string name, Transform parent, Vector3 pos, Vector3 scale)
        {
            var go = PrimitiveFactory.Create(name, PrimitiveType.Cylinder, parent, pos, scale, s_ropeMat);
            go.SetActive(false);
            return go;
        }

        void ShowRopes(bool bound, bool ankles)
        {
            if (bound != _ropesBound)
            {
                _ropesBound = bound;
                if (_ropeWristL != null) _ropeWristL.SetActive(bound);
                if (_ropeWristR != null) _ropeWristR.SetActive(bound);
                if (_ropeTorso != null) _ropeTorso.SetActive(bound);
            }
            if (ankles != _ropesAnkle)
            {
                _ropesAnkle = ankles;
                if (_ropeAnkleL != null) _ropeAnkleL.SetActive(ankles);
                if (_ropeAnkleR != null) _ropeAnkleR.SetActive(ankles);
            }
        }

        /// <summary>After Modifiers: a bound prisoner sitting at the stake, hands behind the back, head hung low.</summary>
        int CaptivePose(bool moving, float t, int tool)
        {
            var d = Data;
            if (d == null || !d.IsBound || moving || d.Possessed || d.Phase != ActionPhase.Performing) return tool;
            var a = _ang;
            SitCrossLegged(a);
            for (int side = 0; side < 2; side++) Arm(a, side, 32f, 10f, -70f, -80f, 0f);
            float br = Mathf.Sin(t * 1.1f);
            Torso(a, 12f + br, 6f, 6f, 14f + Mathf.Sin(t * 0.3f) * 6f);
            _tLid = Mathf.Max(_tLid, 0.25f);
            _tNoLook = true;
            return -1;   // nothing in tied hands
        }
    }
}
