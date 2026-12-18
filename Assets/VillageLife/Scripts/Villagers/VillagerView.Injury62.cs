using UnityEngine;
using VillageLife.Graphics;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 62: Visual 3D representation of battle &amp; accident injuries, missing limbs (bandaged stumps),
    /// active wound bandages, eyepatches, and 4-tier era prosthetics (Wood, Iron, Mechanical, Bionic) on living villagers.
    /// Automatically syncs whenever Data.Injuries61 or Data.Prosthetics61 changes (including instant restoration on GodFullHeal62).
    /// </summary>
    public sealed partial class VillagerView
    {
        int _injuryHash62 = int.MinValue;
        GameObject _injArmObj62, _injLegObj62, _injEyeObj62;
        GameObject _injWoundArm62, _injWoundLeg62, _injWoundChest62;

        // Cached shared procedural meshes for all injury/prosthetic visuals (built once, zero per-villager GC)
        static AssetMesh _mArmStump62, _mLegStump62, _mEyepatch62;
        static readonly AssetMesh[] _mArmPros62 = new AssetMesh[4];
        static readonly AssetMesh[] _mLegPros62 = new AssetMesh[4];
        static readonly AssetMesh[] _mEyePros62 = new AssetMesh[4];
        static AssetMesh _mBandageArm62, _mBandageLeg62, _mBandageChest62;

        bool HasUnreplacedMissingArm62() =>
            Data != null && Data.HasInjury61(InjuryKind61.MissingArm) && !Data.HasProsthetic61(ProstheticSlot61.Arm, out _);

        void ResetInjuriesVisual62()
        {
            _injuryHash62 = int.MinValue;
            _injArmObj62 = _injLegObj62 = _injEyeObj62 = null;
            _injWoundArm62 = _injWoundLeg62 = _injWoundChest62 = null;
            UpdateInjuriesVisual62();
        }

        int ComputeInjuryHash62()
        {
            if (Data == null) return 0;
            int h = 17;
            var injs = Data.Injuries61;
            if (injs != null)
            {
                for (int i = 0; i < injs.Count; i++)
                {
                    if (injs[i] == null) continue;
                    h = h * 31 + (injs[i].Kind + 3);
                }
            }
            var pros = Data.Prosthetics61;
            if (pros != null)
            {
                for (int i = 0; i < pros.Count; i++)
                {
                    if (pros[i] == null) continue;
                    h = h * 37 + ((pros[i].Slot + 1) * 13 + pros[i].Tier + 1);
                }
            }
            return h;
        }

        void UpdateInjuriesVisual62()
        {
            if (Data == null || _rig == null) return;
            int hash = ComputeInjuryHash62();
            if (hash == _injuryHash62) return;
            _injuryHash62 = hash;

            // Clear previous injury/prosthetic attachments
            DestroyAttachment62(ref _injArmObj62);
            DestroyAttachment62(ref _injLegObj62);
            DestroyAttachment62(ref _injEyeObj62);
            DestroyAttachment62(ref _injWoundArm62);
            DestroyAttachment62(ref _injWoundLeg62);
            DestroyAttachment62(ref _injWoundChest62);

            bool missArm = Data.HasInjury61(InjuryKind61.MissingArm);
            bool missLeg = Data.HasInjury61(InjuryKind61.MissingLeg);
            bool eyeInj = Data.HasInjury61(InjuryKind61.EyeInjury);
            bool armWound = Data.HasInjury61(InjuryKind61.ArmWound);
            bool legWound = Data.HasInjury61(InjuryKind61.LegWound);
            bool deepWound = Data.HasInjury61(InjuryKind61.DeepWound);

            bool hasArmPros = Data.HasProsthetic61(ProstheticSlot61.Arm, out var armTier);
            bool hasLegPros = Data.HasProsthetic61(ProstheticSlot61.Leg, out var legTier);
            bool hasEyePros = Data.HasProsthetic61(ProstheticSlot61.Eye, out var eyeTier);

            // 1) Left Arm: hide native forearm & hand if MissingArm; show bandaged stump OR era prosthetic arm
            var jLoArmL = _rig.Joints[CharacterRig.JLowerArmL];
            var jHandL = _rig.Joints[CharacterRig.JHandL];
            SetNativeChildActive62(jLoArmL, "LowerArmMesh", !missArm);
            SetNativeChildActive62(jHandL, "HandMesh", !missArm);
            if (missArm && jLoArmL != null)
            {
                // Stage 92 (report 125551): keep prosthetic arm snugly anchored to elbow pivot with natural proportion scale
                float sx = Mathf.Clamp(_rig.ArmRadius / 0.046f, 0.72f, 1.05f);
                float sy = Mathf.Clamp(_rig.LowerArmLength / 0.28f, 0.72f, 1.05f);
                var mesh = hasArmPros ? GetArmProstheticMesh62(armTier) : GetArmStumpMesh62();
                _injArmObj62 = mesh.Spawn(hasArmPros ? "ProstheticArm62" : "ArmStump62",
                    jLoArmL, new Vector3(0f, 0.01f, 0f), Quaternion.identity, new Vector3(sx, sy, sx));
            }

            // 2) Left Leg: hide native lower leg & shoe if MissingLeg; show bandaged stump OR era prosthetic leg
            var jLoLegL = _rig.Joints[CharacterRig.JLowerLegL];
            var jFootL = _rig.Joints[CharacterRig.JFootL];
            SetNativeChildActive62(jLoLegL, "LowerLegMesh", !missLeg);
            SetNativeChildActive62(jFootL, "ShoeMesh", !missLeg);
            if (missLeg && jLoLegL != null)
            {
                float sx = Mathf.Max(0.55f, _rig.LegRadius / 0.075f);
                float sy = Mathf.Max(0.55f, (_rig.LowerLegLength + _rig.AnkleHeight) / 0.46f);
                var mesh = hasLegPros ? GetLegProstheticMesh62(legTier) : GetLegStumpMesh62();
                _injLegObj62 = mesh.Spawn(hasLegPros ? "ProstheticLeg62" : "LegStump62",
                    jLoLegL, Vector3.zero, Quaternion.identity, new Vector3(sx, sy, sx));
            }

            // 3) Eye Injury: leather eyepatch OR mechanical/bionic ocular prosthetic on JHead
            var jHead = _rig.Joints[CharacterRig.JHead];
            if (eyeInj && jHead != null)
            {
                Vector3 eyePivot = _rig.Eyelids != null ? _rig.Eyelids.localPosition : new Vector3(0f, 0.089f, 0.111f);
                float hs = Mathf.Clamp(eyePivot.y / 0.089f, 0.68f, 1.35f);
                var mesh = hasEyePros ? GetEyeProstheticMesh62(eyeTier) : GetEyepatchMesh62();
                _injEyeObj62 = mesh.Spawn(hasEyePros ? "ProstheticEye62" : "Eyepatch62",
                    jHead, new Vector3(0f, eyePivot.y, 0f), Quaternion.identity, Vector3.one * hs);
            }

            // 4) Active Healable Wounds: visible cloth-and-crimson bandages
            if (armWound)
            {
                var targetArm = missArm ? _rig.Joints[CharacterRig.JLowerArmR] : jLoArmL;
                if (targetArm != null)
                {
                    float sx = Mathf.Max(0.55f, _rig.ArmRadius / 0.046f);
                    float sy = Mathf.Max(0.55f, _rig.LowerArmLength / 0.258f);
                    _injWoundArm62 = GetArmBandageMesh62().Spawn("ArmBandage62",
                        targetArm, Vector3.zero, Quaternion.identity, new Vector3(sx, sy, sx));
                }
            }
            if (legWound)
            {
                var targetLeg = missLeg ? _rig.Joints[CharacterRig.JLowerLegR] : jLoLegL;
                if (targetLeg != null)
                {
                    float sx = Mathf.Max(0.55f, _rig.LegRadius / 0.075f);
                    float sy = Mathf.Max(0.55f, _rig.LowerLegLength / 0.38f);
                    _injWoundLeg62 = GetLegBandageMesh62().Spawn("LegBandage62",
                        targetLeg, Vector3.zero, Quaternion.identity, new Vector3(sx, sy, sx));
                }
            }
            if (deepWound && _rig.Joints[JChest] != null)
            {
                float sx = Mathf.Max(0.6f, _rig.ShoulderHalfWidth / 0.19f);
                float sy = Mathf.Max(0.6f, _rig.TorsoLength / 0.52f);
                _injWoundChest62 = GetChestBandageMesh62().Spawn("ChestBandage62",
                    _rig.Joints[JChest], Vector3.zero, Quaternion.identity, new Vector3(sx, sy, sx));
            }

            // Refresh renderer list so distance LOD & visibility toggles include new prosthetic/bandage meshes
            _renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null && _renderers[i].gameObject != _ring) _renderers[i].enabled = _renderersOn;
        }

        static void DestroyAttachment62(ref GameObject go)
        {
            if (go == null) return;
            go.transform.SetParent(null, false);
            Destroy(go);
            go = null;
        }

        static void SetNativeChildActive62(Transform joint, string childName, bool active)
        {
            if (joint == null) return;
            var child = joint.Find(childName);
            if (child != null && child.gameObject.activeSelf != active)
                child.gameObject.SetActive(active);
        }

        // ------------------------------------------------------------------ Procedural 3D Meshes (Cached)

        static AssetMesh GetArmStumpMesh62()
        {
            if (_mArmStump62 != null && _mArmStump62.Mesh != null) return _mArmStump62;
            var b = new MeshBuilder();
            int wrap = b.Col(new Color(0.92f, 0.90f, 0.84f), 0.10f);
            int wrapDark = b.Col(new Color(0.80f, 0.77f, 0.70f), 0.10f);
            int stain = b.Col(new Color(0.68f, 0.14f, 0.13f), 0.18f);
            b.Capsule(new Vector3(0f, 0.01f, 0f), new Vector3(0f, -0.075f, 0f), 0.044f, 0.036f, 8, 2, wrap);
            b.Cylinder(new Vector3(0f, -0.035f, 0f), 0.045f, 0.043f, 0.024f, 8, wrapDark);
            b.Ellipsoid(new Vector3(0f, -0.082f, 0f), new Vector3(0.034f, 0.022f, 0.034f), 5, 8, stain);
            _mArmStump62 = b.BuildSmooth("ArmStump62", 0.0005f, 75f);
            return _mArmStump62;
        }

        static AssetMesh GetLegStumpMesh62()
        {
            if (_mLegStump62 != null && _mLegStump62.Mesh != null) return _mLegStump62;
            var b = new MeshBuilder();
            int wrap = b.Col(new Color(0.92f, 0.90f, 0.84f), 0.10f);
            int wrapDark = b.Col(new Color(0.80f, 0.77f, 0.70f), 0.10f);
            int stain = b.Col(new Color(0.68f, 0.14f, 0.13f), 0.18f);
            b.Capsule(new Vector3(0f, 0.015f, 0f), new Vector3(0f, -0.105f, 0f), 0.064f, 0.052f, 8, 2, wrap);
            b.Cylinder(new Vector3(0f, -0.045f, 0f), 0.066f, 0.062f, 0.030f, 8, wrapDark);
            b.Ellipsoid(new Vector3(0f, -0.115f, 0f), new Vector3(0.048f, 0.028f, 0.048f), 5, 8, stain);
            _mLegStump62 = b.BuildSmooth("LegStump62", 0.0005f, 75f);
            return _mLegStump62;
        }

        static AssetMesh GetArmProstheticMesh62(ProstheticTier61 tier)
        {
            int idx = Mathf.Clamp((int)tier, 0, 3);
            if (_mArmPros62[idx] != null && _mArmPros62[idx].Mesh != null) return _mArmPros62[idx];
            var b = new MeshBuilder();
            int leather = b.Col(new Color(0.32f, 0.20f, 0.12f), 0.22f);
            int wood = b.Col(new Color(0.50f, 0.32f, 0.17f), 0.22f);
            int iron = b.Col(new Color(0.36f, 0.39f, 0.43f), 0.65f);
            int steel = b.Col(new Color(0.62f, 0.66f, 0.72f), 0.78f);
            int brass = b.Col(new Color(0.84f, 0.66f, 0.24f), 0.75f);
            int titanium = b.Col(new Color(0.86f, 0.89f, 0.94f), 0.85f);
            int glowCyan = b.Col(new Color(0.18f, 0.92f, 1.0f), 0.9f, 2.4f);

            if (tier == ProstheticTier61.Wood)
            {
                // Leather elbow cuff + carved wooden forearm + curved iron hook
                b.Cylinder(new Vector3(0f, -0.055f, 0f), 0.046f, 0.043f, 0.075f, 8, leather);
                b.Capsule(new Vector3(0f, -0.05f, 0f), new Vector3(0f, -0.255f, 0f), 0.036f, 0.027f, 8, 2, wood);
                b.Cylinder(new Vector3(0f, -0.270f, 0f), 0.030f, 0.028f, 0.030f, 8, iron);
                b.Capsule(new Vector3(0f, -0.27f, 0f), new Vector3(0f, -0.34f, 0.028f), 0.011f, 0.009f, 6, 1, steel);
                b.Capsule(new Vector3(0f, -0.34f, 0.028f), new Vector3(0f, -0.36f, -0.018f), 0.009f, 0.004f, 6, 1, steel);
            }
            else if (tier == ProstheticTier61.Iron)
            {
                // Forged iron socket, banded iron arm, dark-iron pincer gauntlet
                b.Cylinder(new Vector3(0f, -0.055f, 0f), 0.048f, 0.044f, 0.07f, 8, iron);
                b.Capsule(new Vector3(0f, -0.04f, 0f), new Vector3(0f, -0.26f, 0f), 0.039f, 0.031f, 8, 2, iron);
                b.Cylinder(new Vector3(0f, -0.15f, 0f), 0.042f, 0.042f, 0.022f, 8, steel);
                b.Box(new Vector3(0f, -0.305f, 0.004f), new Vector3(0.044f, 0.085f, 0.052f), iron);
                b.Capsule(new Vector3(0f, -0.345f, 0.020f), new Vector3(0f, -0.395f, 0.006f), 0.011f, 0.006f, 5, 1, steel);
                b.Capsule(new Vector3(0f, -0.345f, -0.016f), new Vector3(0f, -0.395f, -0.004f), 0.011f, 0.006f, 5, 1, steel);
            }
            else if (tier == ProstheticTier61.Mechanical)
            {
                // Brass clockwork elbow gear + steel forearm with brass pistons + articulated metal hand
                b.Cylinder(new Vector3(0f, -0.035f, 0f), 0.049f, 0.046f, 0.06f, 10, brass);
                b.Capsule(new Vector3(0f, -0.04f, 0f), new Vector3(0f, -0.255f, 0f), 0.036f, 0.028f, 8, 2, steel);
                b.Beam(new Vector3(-0.034f, -0.04f, 0.012f), new Vector3(-0.026f, -0.25f, 0.012f), 0.008f, 6, brass);
                b.Beam(new Vector3(0.030f, -0.04f, -0.012f), new Vector3(0.024f, -0.25f, -0.012f), 0.008f, 6, brass);
                b.Cylinder(new Vector3(0f, -0.26f, 0f), 0.034f, 0.034f, 0.026f, 8, brass);
                b.Box(new Vector3(0f, -0.315f, 0.004f), new Vector3(0.042f, 0.088f, 0.054f), steel);
                b.Box(new Vector3(0f, -0.372f, 0.006f), new Vector3(0.034f, 0.046f, 0.042f), brass);
            }
            else
            {
                // Bionic: sleek silver-titanium arm with glowing cyan joints & conduit
                b.Cylinder(new Vector3(0f, -0.03f, 0f), 0.048f, 0.046f, 0.045f, 10, glowCyan);
                b.Capsule(new Vector3(0f, -0.035f, 0f), new Vector3(0f, -0.26f, 0f), 0.041f, 0.032f, 10, 2, titanium);
                b.Box(new Vector3(-0.038f, -0.15f, 0f), new Vector3(0.012f, 0.17f, 0.016f), glowCyan);
                b.Cylinder(new Vector3(0f, -0.262f, 0f), 0.034f, 0.034f, 0.022f, 10, glowCyan);
                b.Ellipsoid(new Vector3(0f, -0.318f, 0.004f), new Vector3(0.024f, 0.054f, 0.038f), 5, 8, titanium);
                b.Ellipsoid(new Vector3(0f, -0.375f, 0.004f), new Vector3(0.019f, 0.040f, 0.032f), 4, 8, steel);
            }

            _mArmPros62[idx] = b.BuildSmooth("ProstheticArm62_" + idx, 0.0005f, 75f);
            return _mArmPros62[idx];
        }

        static AssetMesh GetLegProstheticMesh62(ProstheticTier61 tier)
        {
            int idx = Mathf.Clamp((int)tier, 0, 3);
            if (_mLegPros62[idx] != null && _mLegPros62[idx].Mesh != null) return _mLegPros62[idx];
            var b = new MeshBuilder();
            int leather = b.Col(new Color(0.32f, 0.20f, 0.12f), 0.22f);
            int wood = b.Col(new Color(0.50f, 0.32f, 0.17f), 0.22f);
            int iron = b.Col(new Color(0.36f, 0.39f, 0.43f), 0.65f);
            int steel = b.Col(new Color(0.62f, 0.66f, 0.72f), 0.78f);
            int brass = b.Col(new Color(0.84f, 0.66f, 0.24f), 0.75f);
            int titanium = b.Col(new Color(0.86f, 0.89f, 0.94f), 0.85f);
            int glowCyan = b.Col(new Color(0.18f, 0.92f, 1.0f), 0.9f, 2.4f);

            if (tier == ProstheticTier61.Wood)
            {
                // Classic wooden peg-leg: leather knee cup + tapered oak peg + iron ferrule tip
                b.Cylinder(new Vector3(0f, -0.095f, 0f), 0.068f, 0.056f, 0.12f, 8, leather);
                b.Cylinder(new Vector3(0f, -0.105f, 0f), 0.062f, 0.060f, 0.022f, 8, iron);
                b.Cylinder(new Vector3(0f, -0.43f, 0f), 0.026f, 0.044f, 0.34f, 8, wood);
                b.Cylinder(new Vector3(0f, -0.46f, 0f), 0.024f, 0.028f, 0.045f, 8, iron);
            }
            else if (tier == ProstheticTier61.Iron)
            {
                // Forged iron knee socket + iron strut + iron foot plate
                b.Cylinder(new Vector3(0f, -0.095f, 0f), 0.068f, 0.056f, 0.12f, 8, iron);
                b.Capsule(new Vector3(0f, -0.09f, 0f), new Vector3(0f, -0.42f, 0f), 0.036f, 0.028f, 8, 2, iron);
                b.Cylinder(new Vector3(0f, -0.25f, 0f), 0.042f, 0.042f, 0.028f, 8, steel);
                b.Box(new Vector3(0f, -0.44f, 0.048f), new Vector3(0.088f, 0.042f, 0.185f), iron);
            }
            else if (tier == ProstheticTier61.Mechanical)
            {
                // Brass knee gear + steel strut with twin brass hydraulic pistons + hinged metal foot
                b.Cylinder(new Vector3(0f, -0.08f, 0f), 0.068f, 0.058f, 0.10f, 10, brass);
                b.Capsule(new Vector3(0f, -0.08f, 0f), new Vector3(0f, -0.415f, 0f), 0.038f, 0.030f, 8, 2, steel);
                b.Beam(new Vector3(-0.044f, -0.08f, 0.015f), new Vector3(-0.034f, -0.40f, 0.015f), 0.010f, 6, brass);
                b.Beam(new Vector3(0.044f, -0.08f, -0.015f), new Vector3(0.034f, -0.40f, -0.015f), 0.010f, 6, brass);
                b.Cylinder(new Vector3(0f, -0.41f, 0f), 0.040f, 0.040f, 0.030f, 8, brass);
                b.Box(new Vector3(0f, -0.44f, 0.052f), new Vector3(0.092f, 0.044f, 0.195f), steel);
            }
            else
            {
                // Bionic: sleek silver-titanium cybernetic leg with glowing cyan energy strips & joints
                b.Cylinder(new Vector3(0f, -0.055f, 0f), 0.068f, 0.064f, 0.055f, 10, glowCyan);
                b.Capsule(new Vector3(0f, -0.06f, 0f), new Vector3(0f, -0.415f, 0f), 0.054f, 0.038f, 10, 2, titanium);
                b.Box(new Vector3(-0.052f, -0.23f, 0.008f), new Vector3(0.014f, 0.27f, 0.020f), glowCyan);
                b.Cylinder(new Vector3(0f, -0.412f, 0f), 0.042f, 0.042f, 0.026f, 10, glowCyan);
                b.Ellipsoid(new Vector3(0f, -0.435f, 0.056f), new Vector3(0.048f, 0.032f, 0.105f), 5, 8, titanium);
            }

            _mLegPros62[idx] = b.BuildSmooth("ProstheticLeg62_" + idx, 0.0005f, 75f);
            return _mLegPros62[idx];
        }

        static AssetMesh GetEyepatchMesh62()
        {
            if (_mEyepatch62 != null && _mEyepatch62.Mesh != null) return _mEyepatch62;
            var b = new MeshBuilder();
            int leather = b.Col(new Color(0.14f, 0.10f, 0.09f), 0.22f);
            int rim = b.Col(new Color(0.28f, 0.20f, 0.14f), 0.28f);
            // Patch oval over the left eye (local -X, +Z)
            b.Ellipsoid(new Vector3(-0.042f, 0f, 0.136f), new Vector3(0.028f, 0.026f, 0.012f), 5, 10, leather);
            b.Ellipsoid(new Vector3(-0.042f, 0f, 0.133f), new Vector3(0.031f, 0.029f, 0.008f), 4, 10, rim);
            // Diagonal leather strap wrapping neatly around the head
            b.Capsule(new Vector3(-0.042f, 0.006f, 0.132f), new Vector3(0.075f, 0.068f, 0.088f), 0.0065f, 0.006f, 5, 1, leather);
            b.Capsule(new Vector3(0.075f, 0.068f, 0.088f), new Vector3(0.098f, 0.045f, -0.055f), 0.006f, 0.006f, 5, 1, leather);
            b.Capsule(new Vector3(-0.042f, -0.004f, 0.132f), new Vector3(-0.108f, -0.022f, 0.045f), 0.0065f, 0.006f, 5, 1, leather);
            b.Capsule(new Vector3(-0.108f, -0.022f, 0.045f), new Vector3(-0.095f, -0.015f, -0.075f), 0.006f, 0.006f, 5, 1, leather);
            _mEyepatch62 = b.BuildSmooth("Eyepatch62", 0.0004f, 75f);
            return _mEyepatch62;
        }

        static AssetMesh GetEyeProstheticMesh62(ProstheticTier61 tier)
        {
            int idx = Mathf.Clamp((int)tier, 0, 3);
            if (_mEyePros62[idx] != null && _mEyePros62[idx].Mesh != null) return _mEyePros62[idx];
            var b = new MeshBuilder();
            int wood = b.Col(new Color(0.46f, 0.28f, 0.15f), 0.25f);
            int iron = b.Col(new Color(0.36f, 0.39f, 0.44f), 0.70f);
            int brass = b.Col(new Color(0.86f, 0.68f, 0.24f), 0.78f);
            int titanium = b.Col(new Color(0.86f, 0.90f, 0.96f), 0.85f);
            int amber = b.Col(new Color(0.95f, 0.65f, 0.18f), 0.85f, 1.5f);
            int cyan = b.Col(new Color(0.18f, 0.94f, 1.0f), 0.9f, 2.6f);

            int rimCol = tier == ProstheticTier61.Wood ? wood
                       : tier == ProstheticTier61.Iron ? iron
                       : tier == ProstheticTier61.Mechanical ? brass : titanium;
            int lensCol = tier == ProstheticTier61.Bionic ? cyan : amber;

            // Ocular housing + glowing lens over left eye + temple band
            b.Ellipsoid(new Vector3(-0.042f, 0f, 0.135f), new Vector3(0.028f, 0.027f, 0.014f), 5, 10, rimCol);
            b.Ellipsoid(new Vector3(-0.042f, 0f, 0.144f), new Vector3(0.017f, 0.017f, 0.010f), 4, 8, lensCol);
            b.Capsule(new Vector3(-0.066f, 0f, 0.125f), new Vector3(-0.109f, 0.004f, 0.010f), 0.007f, 0.006f, 5, 1, rimCol);
            if (tier == ProstheticTier61.Bionic)
                b.Box(new Vector3(-0.068f, 0f, 0.122f), new Vector3(0.046f, 0.016f, 0.018f), titanium);

            _mEyePros62[idx] = b.BuildSmooth("ProstheticEye62_" + idx, 0.0004f, 75f);
            return _mEyePros62[idx];
        }

        static AssetMesh GetArmBandageMesh62()
        {
            if (_mBandageArm62 != null && _mBandageArm62.Mesh != null) return _mBandageArm62;
            var b = new MeshBuilder();
            int wrap = b.Col(new Color(0.94f, 0.92f, 0.87f), 0.08f);
            int blood = b.Col(new Color(0.74f, 0.15f, 0.14f), 0.15f);
            b.Cylinder(new Vector3(0f, -0.17f, 0f), 0.040f, 0.044f, 0.11f, 8, wrap);
            b.Ellipsoid(new Vector3(-0.036f, -0.12f, 0.018f), new Vector3(0.016f, 0.026f, 0.018f), 4, 6, blood);
            _mBandageArm62 = b.BuildSmooth("ArmBandage62", 0.0004f, 75f);
            return _mBandageArm62;
        }

        static AssetMesh GetLegBandageMesh62()
        {
            if (_mBandageLeg62 != null && _mBandageLeg62.Mesh != null) return _mBandageLeg62;
            var b = new MeshBuilder();
            int wrap = b.Col(new Color(0.94f, 0.92f, 0.87f), 0.08f);
            int blood = b.Col(new Color(0.74f, 0.15f, 0.14f), 0.15f);
            b.Cylinder(new Vector3(0f, -0.24f, 0f), 0.056f, 0.063f, 0.15f, 8, wrap);
            b.Ellipsoid(new Vector3(0f, -0.17f, 0.054f), new Vector3(0.024f, 0.032f, 0.016f), 4, 6, blood);
            _mBandageLeg62 = b.BuildSmooth("LegBandage62", 0.0004f, 75f);
            return _mBandageLeg62;
        }

        static AssetMesh GetChestBandageMesh62()
        {
            if (_mBandageChest62 != null && _mBandageChest62.Mesh != null) return _mBandageChest62;
            var b = new MeshBuilder();
            int wrap = b.Col(new Color(0.94f, 0.92f, 0.87f), 0.08f);
            int blood = b.Col(new Color(0.76f, 0.14f, 0.13f), 0.16f);
            // Wide torso wrap around the chest + visible crimson wound patch on the front
            b.Cylinder(new Vector3(0f, 0.04f, 0f), 0.188f, 0.196f, 0.12f, 10, wrap);
            b.Ellipsoid(new Vector3(0.045f, 0.095f, 0.158f), new Vector3(0.042f, 0.038f, 0.022f), 4, 8, blood);
            _mBandageChest62 = b.BuildSmooth("ChestBandage62", 0.0005f, 75f);
            return _mBandageChest62;
        }
    }
}
