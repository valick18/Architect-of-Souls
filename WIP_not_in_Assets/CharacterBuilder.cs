using System.Collections.Generic;
using UnityEngine;
using VillageLife.Jobs;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Skeleton, meshes and props of one generated villager (made by <see cref="CharacterBuilder"/>).
    /// Joint transforms start at identity rotation; the owner animates their localRotation (and Hips localPosition).
    /// The meshes in OwnedMeshes belong to this rig: call DestroyMeshes when the model is rebuilt or destroyed.
    /// </summary>
    public sealed class CharacterRig
    {
        public const int JHips = 0, JSpine = 1, JChest = 2, JNeck = 3, JHead = 4,
            JShoulderL = 5, JUpperArmL = 6, JLowerArmL = 7, JHandL = 8,
            JShoulderR = 9, JUpperArmR = 10, JLowerArmR = 11, JHandR = 12,
            JUpperLegL = 13, JLowerLegL = 14, JFootL = 15,
            JUpperLegR = 16, JLowerLegR = 17, JFootR = 18,
            JointCount = 19;

        /// <summary>Eyelid rotation about X (degrees): open, closed.</summary>
        public const float LidOpen = 2f, LidClosed = 64f;

        public Transform Root;
        public readonly Transform[] Joints = new Transform[JointCount];
        public Transform Eyelids, Mouth, Skirt, HairTail, RodLine;
        public GameObject Belly, Axe, Hammer, Rod;
        public MeshFilter MouthFilter;
        /// <summary>0 = frown, 1 = neutral, 2 = smile.</summary>
        public readonly Mesh[] MouthMeshes = new Mesh[3];
        public Renderer[] DetailRenderers;
        public readonly List<Mesh> OwnedMeshes = new List<Mesh>();

        public Vector3 HipsRest;
        public float Height, HipJointOffset, UpperLegLength, LowerLegLength, AnkleHeight;
        public float UpperArmLength, LowerArmLength, ShoulderHalfWidth, TorsoLength;
        public bool Female, LongSkirt;

        public Transform this[int joint] => Joints[joint];

        public void DestroyMeshes()
        {
            for (int i = 0; i < OwnedMeshes.Count; i++)
                if (OwnedMeshes[i] != null) Object.Destroy(OwnedMeshes[i]);
            OwnedMeshes.Clear();
        }
    }

    /// <summary>
    /// Builds stylized-realistic villagers from Appearance, gender, life stage and Id: smooth-shaded anatomy with
    /// stage/gender proportions, a sculpted head (jaw, ears, nose, eyes with iris and pupil, eyelids, brows, mouth),
    /// many hair styles and beards, period clothing (tunic, dress, apron, shawl, vest, mantle, headscarf, straw hat,
    /// belts, boots) and articulated limbs (elbows, knees, wrists, ankles). Model space: feet at y = 0, +Z forward.
    /// Per-villager meshes are built fresh (colours differ); tool props are cached and shared.
    /// </summary>
    public static class CharacterBuilder
    {
        enum HairKind { Bald, Horseshoe, Cropped, SidePart, Shaggy, Curly, Long, Ponytail, Bun, Braid, TwoBraids, CurlyLong }
        enum BeardKind { None, Full, Moustache, Goatee }

        sealed class Ctx
        {
            public VillagerData D;
            public bool Female, Child, Teen, Elder, Grown;
            public int Id;
            public float H, HeadS, Wb, Depth;
            public float AnkleH, UpLeg, LoLeg, HipJointY, HipsY, SpineLocal, ChestLocal, NeckLocal, NeckLen, ShoulderLocal, T;
            public float UpArm, LoArm, HandLen, ShoulderX, ClavX, LegX, ArmR, LegR, NeckR, FootLen, FootW;
            public float WaistR, ChestR, HipR, Bust;
            public Vector3 SkullC, SkullR;
            public float Jaw, ChinFwd, Cheek;
            public Color Skin, Hair, HairHi, Brow, Clothes, ClothesDark, Trim, Pants, PantsDark, Leather, LeatherDark, Sole,
                         Lip, Blush, Iris, Linen, Accent, Stocking, Metal;
            public HairKind Hair_;
            public BeardKind Beard;
            public bool LongSleeves, Boots, Hat, Scarf, Apron, Shawl, Vest, Mantle, RopeBelt;
        }

        const float SkinSmooth = 0.35f, FabricSmooth = 0.08f, LeatherSmooth = 0.22f, EyeSmooth = 0.8f;

        static readonly Color[] Accents =
        {
            new Color(0.62f, 0.20f, 0.18f), new Color(0.22f, 0.29f, 0.50f), new Color(0.78f, 0.60f, 0.25f),
            new Color(0.36f, 0.46f, 0.25f), new Color(0.46f, 0.26f, 0.42f), new Color(0.86f, 0.82f, 0.70f)
        };
        static readonly Color[] EyeColors =
        {
            new Color(0.33f, 0.20f, 0.11f),  // brown
            new Color(0.48f, 0.36f, 0.16f),  // hazel
            new Color(0.30f, 0.50f, 0.74f),  // blue
            new Color(0.32f, 0.52f, 0.33f),  // green
            new Color(0.50f, 0.56f, 0.60f)   // grey
        };

        public static int Hash(int id, int salt)
        {
            unchecked
            {
                uint h = (uint)id * 2654435761u ^ (uint)(salt + 1) * 0x9E3779B9u;
                h ^= h >> 15; h *= 0x85EBCA6Bu; h ^= h >> 13; h *= 0xC2B2AE35u; h ^= h >> 16;
                return (int)(h & 0x7FFFFFFF);
            }
        }

        static float Hash01(int id, int salt) => (Hash(id, salt) % 10000) / 10000f;
        static Vector2 V(float r, float y) => new Vector2(r, y);

        // ---------------------------------------------------------------- entry point

        public static CharacterRig Create(Transform visual, VillagerData data, LifeStage stage)
        {
            var c = MakeContext(data, stage);
            var r = new CharacterRig
            {
                Root = visual, Height = c.H, Female = c.Female,
                HipJointOffset = c.HipsY - c.HipJointY, UpperLegLength = c.UpLeg, LowerLegLength = c.LoLeg,
                AnkleHeight = c.AnkleH, UpperArmLength = c.UpArm, LowerArmLength = c.LoArm,
                ShoulderHalfWidth = c.ShoulderX, TorsoLength = c.T
            };
            var j = r.Joints;
            j[CharacterRig.JHips] = Node("Hips", visual, new Vector3(0f, c.HipsY, 0f));
            j[CharacterRig.JSpine] = Node("Spine", j[CharacterRig.JHips], new Vector3(0f, c.SpineLocal, 0f));
            j[CharacterRig.JChest] = Node("Chest", j[CharacterRig.JSpine], new Vector3(0f, c.ChestLocal, 0f));
            j[CharacterRig.JNeck] = Node("Neck", j[CharacterRig.JChest], new Vector3(0f, c.NeckLocal, -0.008f * c.Wb));
            j[CharacterRig.JHead] = Node("Head", j[CharacterRig.JNeck], new Vector3(0f, c.NeckLen, 0.004f));
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? -1f : 1f;
                int o = side == 0 ? 0 : 4;
                j[CharacterRig.JShoulderL + o] = Node(side == 0 ? "ShoulderL" : "ShoulderR", j[CharacterRig.JChest], new Vector3(s * c.ClavX, c.ShoulderLocal, -0.012f * c.Wb));
                j[CharacterRig.JUpperArmL + o] = Node(side == 0 ? "UpperArmL" : "UpperArmR", j[CharacterRig.JShoulderL + o], new Vector3(s * (c.ShoulderX - c.ClavX), 0f, 0f));
                j[CharacterRig.JLowerArmL + o] = Node(side == 0 ? "LowerArmL" : "LowerArmR", j[CharacterRig.JUpperArmL + o], new Vector3(0f, -c.UpArm, 0f));
                j[CharacterRig.JHandL + o] = Node(side == 0 ? "HandL" : "HandR", j[CharacterRig.JLowerArmL + o], new Vector3(0f, -c.LoArm, 0f));
                int l = side == 0 ? 0 : 3;
                j[CharacterRig.JUpperLegL + l] = Node(side == 0 ? "UpperLegL" : "UpperLegR", j[CharacterRig.JHips], new Vector3(s * c.LegX, -(c.HipsY - c.HipJointY), 0f));
                j[CharacterRig.JLowerLegL + l] = Node(side == 0 ? "LowerLegL" : "LowerLegR", j[CharacterRig.JUpperLegL + l], new Vector3(0f, -c.UpLeg, 0f));
                j[CharacterRig.JFootL + l] = Node(side == 0 ? "FootL" : "FootR", j[CharacterRig.JLowerLegL + l], new Vector3(0f, -c.LoLeg, 0f));
            }
            r.HipsRest = j[CharacterRig.JHips].localPosition;
            r.Skirt = Node("Skirt", j[CharacterRig.JHips], Vector3.zero);

            BuildTorso(r, c);
            BuildHead(r, c);
            for (int side = 0; side < 2; side++)
            {
                BuildArm(r, c, side);
                BuildLeg(r, c, side);
            }
            BuildProps(r, c);
            return r;
        }

        static Transform Node(string n, Transform parent, Vector3 pos)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static GameObject Put(CharacterRig r, AssetMesh m, string name, Transform parent, bool shadows = true)
        {
            r.OwnedMeshes.Add(m.Mesh);
            return m.Spawn(name, parent, Vector3.zero, Quaternion.identity, Vector3.one, shadows);
        }

        // ---------------------------------------------------------------- proportions, colours, variants

        static Ctx MakeContext(VillagerData d, LifeStage stage)
        {
            var a = d.Appearance;
            var c = new Ctx
            {
                D = d, Id = d.Id, Female = d.Gender == Gender.Female,
                Child = stage == LifeStage.Child, Teen = stage == LifeStage.Teen, Elder = stage == LifeStage.Elder
            };
            c.Grown = stage == LifeStage.Adult || stage == LifeStage.Elder;
            float legFrac, wS, neck;
            switch (stage)
            {
                case LifeStage.Child: c.H = 1.0f; c.HeadS = 0.86f; legFrac = 0.43f; wS = 0.66f; neck = 0.035f; break;
                case LifeStage.Teen: c.H = 1.45f; c.HeadS = 0.95f; legFrac = 0.475f; wS = 0.85f; neck = 0.058f; break;
                case LifeStage.Elder: c.H = 1.74f; c.HeadS = 1.0f; legFrac = 0.495f; wS = 0.96f; neck = 0.068f; break;
                default: c.H = 1.78f; c.HeadS = 1.0f; legFrac = 0.5f; wS = 1f; neck = 0.075f; break;
            }
            float build = Mathf.Clamp(a.Build, 0.8f, 1.25f);
            c.Wb = wS * Mathf.Lerp(1f, build, 0.8f);
            float hs = c.HeadS;

            // head
            c.SkullR = new Vector3(0.104f, 0.123f, 0.114f) * hs;
            if (c.Child) { c.SkullR.x *= 1.05f; c.SkullR.z *= 1.03f; }
            c.SkullC = new Vector3(0f, 0.095f * hs, 0.014f * hs);
            c.Jaw = c.Child ? 0.22f : c.Female ? 0.36f : 0.27f;
            c.ChinFwd = c.Child ? 0.04f : c.Female ? 0.08f : 0.12f;
            c.Cheek = c.Child ? 0.07f : 0.035f;

            // vertical layout
            float headPivotY = c.H - (c.SkullC.y + c.SkullR.y);
            c.NeckLen = neck;
            float neckPivotY = headPivotY - neck;
            float shoulderY = neckPivotY - 0.015f * hs;
            c.HipJointY = legFrac * c.H;
            c.HipsY = c.HipJointY + 0.035f * wS;
            c.T = shoulderY - c.HipsY;
            c.SpineLocal = 0.2f * c.T;
            c.ChestLocal = 0.36f * c.T;
            float chestY = c.HipsY + 0.56f * c.T;
            c.NeckLocal = neckPivotY - chestY;
            c.ShoulderLocal = shoulderY - chestY;
            c.AnkleH = 0.045f * c.H * (c.Child ? 1.1f : 1f);
            c.UpLeg = 0.53f * (c.HipJointY - c.AnkleH);
            c.LoLeg = 0.47f * (c.HipJointY - c.AnkleH);
            float up = c.Child ? 0.155f : c.Teen ? 0.162f : 0.165f, lo = c.Child ? 0.13f : c.Teen ? 0.14f : 0.145f;
            c.UpArm = up * c.H;
            c.LoArm = lo * c.H;
            c.HandLen = (c.Child ? 0.105f : 0.1f) * c.H;

            // widths
            c.ShoulderX = (c.Child ? 0.18f : c.Female ? 0.172f : 0.195f) * c.Wb;
            c.ClavX = 0.05f * c.Wb;
            c.LegX = (c.Female ? 0.094f : 0.098f) * c.Wb;
            c.ChestR = (c.Child ? 0.175f : c.Female ? 0.163f : 0.19f) * c.Wb;
            c.WaistR = (c.Child ? 0.17f : c.Female ? 0.13f : 0.158f) * c.Wb * (c.Elder ? 1.04f : 1f);
            c.HipR = (c.Child ? 0.168f : c.Female ? 0.182f : 0.165f) * c.Wb;
            c.Depth = c.Child ? 0.74f : c.Female ? 0.68f : 0.64f;
            c.ArmR = (c.Female ? 0.043f : 0.049f) * c.Wb * (c.Child ? 1.08f : 1f);
            c.LegR = (c.Female ? 0.074f : 0.076f) * c.Wb * (c.Child ? 1.05f : 1f);
            c.NeckR = (c.Child ? 0.036f : c.Female ? 0.039f : 0.047f) * (c.Child ? 1f : c.Wb);
            c.FootLen = 0.25f * c.H / 1.78f * (c.Child ? 1.15f : 1f);
            c.FootW = 0.046f * c.Wb;
            c.Bust = c.Female ? (c.Child ? 0f : c.Teen ? 0.55f : 1f) : 0f;

            // colours
            c.Skin = a.Skin;
            Color hair = a.Hair;
            if (c.Elder) hair = Color.Lerp(a.Hair, new Color(0.86f, 0.86f, 0.84f), 0.75f);
            c.Hair = hair;
            c.HairHi = Color.Lerp(hair, new Color(1f, 0.94f, 0.82f), 0.12f);
            c.Brow = Color.Lerp(hair, Color.black, 0.2f);
            c.Clothes = a.Clothes;
            c.ClothesDark = Color.Lerp(a.Clothes, Color.black, 0.2f);
            c.Linen = new Color(0.88f, 0.84f, 0.74f);
            c.Accent = Accents[Hash(c.Id, 3) % Accents.Length];
            c.Trim = Hash(c.Id, 4) % 2 == 0 ? Color.Lerp(a.Clothes, c.Linen, 0.55f) : Color.Lerp(c.Accent, a.Clothes, 0.25f);
            c.Pants = a.Pants;
            c.PantsDark = Color.Lerp(a.Pants, Color.black, 0.2f);
            float lb = 0.85f + Hash01(c.Id, 5) * 0.3f;
            c.Leather = new Color(0.38f * lb, 0.25f * lb, 0.15f * lb);
            c.LeatherDark = new Color(0.24f, 0.155f, 0.095f);
            c.Sole = new Color(0.15f, 0.10f, 0.07f);
            c.Metal = new Color(0.72f, 0.64f, 0.42f);
            c.Lip = Color.Lerp(a.Skin, new Color(0.70f, 0.30f, 0.30f), c.Female ? 0.5f : 0.33f);
            c.Blush = Color.Lerp(a.Skin, new Color(0.96f, 0.50f, 0.50f), c.Female || c.Child ? 0.28f : 0.15f);
            c.Stocking = Color.Lerp(a.Pants, c.Linen, 0.35f);
            c.Iris = EyeColors[EyeIndex(c.Id, a.Hair)];

            // hair & beard
            int hv = Hash(c.Id, 11);
            if (!c.Female)
            {
                if (a.HairStyle == 3 && !c.Child && !c.Teen) c.Hair_ = c.Elder || hv % 2 == 0 ? HairKind.Horseshoe : HairKind.Bald;
                else if (c.Elder) c.Hair_ = hv % 3 == 0 ? HairKind.Horseshoe : hv % 3 == 1 ? HairKind.Cropped : HairKind.SidePart;
                else
                {
                    HairKind[] men = { HairKind.Cropped, HairKind.SidePart, HairKind.Shaggy, HairKind.Curly, HairKind.Cropped, HairKind.SidePart, HairKind.Ponytail };
                    c.Hair_ = men[hv % (c.Child ? 6 : men.Length)];
                }
                if (c.Grown)
                {
                    int bv = Hash(c.Id, 12) % 6;
                    BeardKind[] adult = { BeardKind.None, BeardKind.Full, BeardKind.Moustache, BeardKind.Goatee, BeardKind.None, BeardKind.Full };
                    BeardKind[] elder = { BeardKind.Full, BeardKind.Full, BeardKind.Goatee, BeardKind.Moustache, BeardKind.Full, BeardKind.None };
                    c.Beard = c.Elder ? elder[bv] : adult[bv];
                    if (a.HairStyle == 3 && c.Beard == BeardKind.None) c.Beard = BeardKind.Full;
                }
            }
            else if (c.Child) { HairKind[] girls = { HairKind.TwoBraids, HairKind.Ponytail, HairKind.Long, HairKind.Braid }; c.Hair_ = girls[hv % girls.Length]; }
            else if (c.Elder) c.Hair_ = hv % 3 == 2 ? HairKind.Braid : HairKind.Bun;
            else if (a.HairStyle == 1) { HairKind[] up = { HairKind.Bun, HairKind.Ponytail, HairKind.Braid }; c.Hair_ = up[hv % up.Length]; }
            else { HairKind[] down = { HairKind.Long, HairKind.CurlyLong, HairKind.TwoBraids, HairKind.Long }; c.Hair_ = down[hv % down.Length]; }

            // outfit
            int ov = Hash(c.Id, 13);
            var prof = d.Profession;
            bool outdoorWorker = prof == Profession.Gatherer || prof == Profession.Woodcutter || prof == Profession.Builder || prof == Profession.Fisher;
            if (c.Female)
            {
                int f = ov % 5;
                c.Apron = f == 0 || f == 2 || (c.Child && ov % 2 == 0);
                c.Scarf = !c.Child && (f == 2 || f == 4 || (c.Elder && ov % 3 == 0));
                c.Shawl = !c.Child && (f == 1 || (c.Elder && ov % 2 == 0));
                c.LongSleeves = !c.Child;
            }
            else
            {
                int m = ov % 6;
                c.Vest = !c.Child && (m == 1 || m == 4);
                c.Mantle = c.Grown && (m == 2 || (c.Elder && ov % 4 == 1));
                c.RopeBelt = m == 3 || m == 4 || c.Child;
                c.LongSleeves = !c.Child && (Hash(c.Id, 14) % 2 == 0 || c.Elder);
                c.Boots = !c.Child && Hash(c.Id, 15) % 3 != 0;
            }
            c.Hat = c.Grown && !c.Scarf && outdoorWorker && Hash(c.Id, 16) % 2 == 0 && c.Hair_ != HairKind.Bun;
            return c;
        }

        static int EyeIndex(int id, Color hair)
        {
            float lum = hair.r * 0.3f + hair.g * 0.59f + hair.b * 0.11f;
            int e = Hash(id, 21) % 100;
            // indices: 0 brown, 1 hazel, 2 blue, 3 green, 4 grey
            if (lum < 0.15f) return e < 70 ? 0 : e < 88 ? 1 : e < 94 ? 3 : 4;
            if (lum < 0.33f) return e < 45 ? 0 : e < 68 ? 1 : e < 82 ? 3 : e < 94 ? 2 : 4;
            return e < 38 ? 2 : e < 62 ? 3 : e < 77 ? 4 : e < 93 ? 1 : 0;
        }

        static void Torus(MeshBuilder b, Vector3 offset, float radius, float tube, int segs, int col, Vector2 scale, int ringPts = 6)
        {
            var prof = new Vector2[ringPts + 1];
            for (int i = 0; i <= ringPts; i++)
            {
                float t = -Mathf.PI * 0.5f + i * Mathf.PI * 2f / ringPts;
                prof[i] = new Vector2(radius + tube * Mathf.Cos(t), tube * Mathf.Sin(t));
            }
            b.Lathe(prof, segs, col, offset, scale, 0f, 360f, null);
        }

        /// <summary>Radius of a (radius, y) profile at height y (linear interpolation, clamped).</summary>
        static float ProfileR(Vector2[] p, float y)
        {
            if (y <= p[0].y) return p[0].x;
            for (int i = 0; i < p.Length - 1; i++)
                if (y <= p[i + 1].y) return Mathf.Lerp(p[i].x, p[i + 1].x, Mathf.InverseLerp(p[i].y, p[i + 1].y, y));
            return p[p.Length - 1].x;
        }

        static Vector2[] Inflate(Vector2[] p, float add)
        {
            var q = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) q[i] = new Vector2(p[i].x + add, p[i].y);
            return q;
        }
        // ---------------------------------------------------------------- torso & clothing

        static void BuildTorso(CharacterRig r, Ctx c)
        {
            var hips = r.Joints[CharacterRig.JHips];
            var spine = r.Joints[CharacterRig.JSpine];
            var chest = r.Joints[CharacterRig.JChest];
            float T = c.T, w = c.Wb, dep = c.Depth;
            var dscale = new Vector2(1f, dep);
            float jo = c.HipsY - c.HipJointY;
            const int Seg = 16;

            // pelvis / trouser seat (hidden under dresses)
            {
                var b = new MeshBuilder();
                int col = b.Col(c.Female ? c.ClothesDark : c.Pants, FabricSmooth);
                b.Lathe(new[] { V(0f, -jo - 0.05f * w), V(c.LegX * 1.1f, -jo - 0.045f * w), V(c.HipR * 0.95f, -jo * 0.2f), V(c.HipR, 0.05f * T), V(c.WaistR * 1.02f, 0.22f * T) },
                        Seg, col, Vector3.zero, dscale, 0f, 360f, null);
                Put(r, b.BuildSmooth("Pelvis"), "Pelvis", hips);
            }

            // lower torso (waist, belt, sash, vest)
            var spineProf = new[] { V(c.HipR * 0.97f, -0.17f * T), V(c.WaistR * 1.03f, 0f), V(c.WaistR, 0.14f * T), V(Mathf.Lerp(c.WaistR, c.ChestR, 0.5f), 0.3f * T), V(c.ChestR * 0.96f, 0.42f * T) };
            {
                var b = new MeshBuilder();
                int main = b.Col(c.Female ? c.ClothesDark : c.Clothes, FabricSmooth);
                b.Lathe(spineProf, Seg, main, Vector3.zero, dscale, 0f, 360f, null);
                if (!c.Female)
                {
                    float yb = -0.07f * T;
                    float rb = ProfileR(spineProf, yb) + 0.004f;
                    if (c.RopeBelt)
                    {
                        int rope = b.Col(new Color(0.78f, 0.68f, 0.46f), FabricSmooth), ropeDark = b.Col(new Color(0.62f, 0.52f, 0.34f), FabricSmooth);
                        Torus(b, new Vector3(0f, yb, 0f), rb + 0.006f, 0.009f * w + 0.002f, Seg, rope, dscale);
                        Vector3 knot = new Vector3(0.05f * w, yb, rb * dep + 0.012f);
                        b.Ellipsoid(knot, new Vector3(0.014f, 0.013f, 0.011f) * (w + 0.2f) / 1.2f, 4, 8, ropeDark);
                        b.Capsule(knot, knot + new Vector3(0.008f, -0.11f * w, 0.006f), 0.007f, 0.005f, 6, 1, rope);
                        b.Capsule(knot, knot + new Vector3(0.028f, -0.085f * w, 0.004f), 0.007f, 0.005f, 6, 1, rope);
                    }
                    else
                    {
                        int belt = b.Col(c.Leather, LeatherSmooth), buckle = b.Col(c.Metal, 0.6f);
                        b.Lathe(new[] { V(rb - 0.003f, yb - 0.024f * w), V(rb + 0.011f, yb - 0.02f * w), V(rb + 0.011f, yb + 0.02f * w), V(rb - 0.003f, yb + 0.024f * w) },
                                Seg, belt, Vector3.zero, dscale, 0f, 360f, null);
                        b.Box(new Vector3(0f, yb, rb * dep + 0.012f), new Vector3(0.04f, 0.04f, 0.012f) * Mathf.Max(0.7f, w), buckle);
                    }
                    if (!c.Child)
                    {
                        int pouch = b.Col(c.LeatherDark, LeatherSmooth);
                        float ang = 32f * Mathf.Deg2Rad;
                        Vector3 pp = new Vector3(rb * Mathf.Cos(ang) + 0.012f, yb - 0.05f * w, rb * Mathf.Sin(ang) * dep + 0.01f);
                        b.SetTRS(pp, Quaternion.Euler(0f, -32f, 0f), Vector3.one);
                        b.Box(Vector3.zero, new Vector3(0.028f, 0.075f, 0.065f) * w, pouch);
                        b.Box(new Vector3(0.004f, 0.022f * w, 0f), new Vector3(0.03f, 0.03f, 0.07f) * w, b.Col(c.Leather, LeatherSmooth));
                        b.ResetTransform();
                    }
                }
                else
                {
                    // sash / waistband and bodice lacing
                    float ys = 0.03f * T;
                    float rs = ProfileR(spineProf, ys) + 0.003f;
                    int sash = b.Col(c.Apron ? c.Linen : c.Accent, FabricSmooth);
                    b.Lathe(new[] { V(rs - 0.003f, ys - 0.018f), V(rs + 0.007f, ys - 0.015f), V(rs + 0.007f, ys + 0.015f), V(rs - 0.003f, ys + 0.018f) },
                            Seg, sash, Vector3.zero, dscale, 0f, 360f, null);
                    if (c.Grown || c.Teen)
                    {
                        int lace = b.Col(c.Trim, FabricSmooth);
                        float zf = ProfileR(spineProf, 0.2f * T) * dep;
                        for (int i = 0; i < 3; i++)
                        {
                            float y0 = 0.07f * T + i * 0.1f * T;
                            Vector3 a0 = new Vector3(-0.022f, y0, zf + 0.004f), a1 = new Vector3(0.022f, y0 + 0.08f * T, zf + 0.004f);
                            b.Capsule(a0, a1, 0.0035f, 0.0035f, 4, 1, lace);
                            b.Capsule(new Vector3(0.022f, y0, zf + 0.004f), new Vector3(-0.022f, y0 + 0.08f * T, zf + 0.004f), 0.0035f, 0.0035f, 4, 1, lace);
                        }
                    }
                }
                if (c.Vest)
                {
                    int vest = b.Col(c.Leather, LeatherSmooth);
                    var vp = Inflate(new[] { V(c.HipR * 0.97f, -0.1f * T), V(c.WaistR * 1.03f, 0f), V(c.WaistR, 0.14f * T), V(Mathf.Lerp(c.WaistR, c.ChestR, 0.5f), 0.3f * T), V(c.ChestR * 0.96f, 0.42f * T) }, 0.009f);
                    b.Lathe(vp, Seg, vest, Vector3.zero, dscale, 112f, 428f, null);
                }
                Put(r, b.BuildSmooth("Waist"), "Waist", spine);
            }

            // pregnant belly (toggled by the view)
            {
                var b = new MeshBuilder();
                int col = b.Col(c.Female ? c.ClothesDark : c.Clothes, FabricSmooth);
                b.Ellipsoid(new Vector3(0f, 0.08f * T, c.WaistR * dep * 0.62f), new Vector3(c.WaistR * 0.92f, 0.2f * T, c.WaistR * 0.95f), 8, 12, col);
                r.Belly = Put(r, b.BuildSmooth("Belly"), "Belly", spine);
                r.Belly.SetActive(false);
            }

            // chest, shoulders, collar, bust, wraps
            {
                var b = new MeshBuilder();
                float SL = c.ShoulderLocal;
                int main = b.Col(c.Clothes, FabricSmooth), trim = b.Col(c.Trim, FabricSmooth), skin = b.Col(c.Skin, SkinSmooth);
                var chestProf = new[]
                {
                    V(c.WaistR, -0.12f * T), V(c.ChestR * 0.97f, 0.1f * T), V(c.ChestR, 0.26f * T), V(c.ChestR * 0.99f, SL - 0.03f * w),
                    V(c.ShoulderX * 0.96f, SL), V(c.ShoulderX * 0.78f, SL + 0.035f * w), V(c.NeckR * 1.9f, SL + 0.06f * w),
                    V(c.NeckR * 1.15f, SL + 0.068f * w), V(0f, SL + 0.07f * w)
                };
                b.Lathe(chestProf, Seg, main, Vector3.zero, dscale, 0f, 360f, null);
                float zFront = ProfileR(chestProf, SL - 0.02f) * dep;
                if (c.Female)
                {
                    // rounded neckline trim + modest bust
                    Torus(b, new Vector3(0f, SL + 0.064f * w, 0.003f), c.NeckR * 1.38f, 0.007f * w + 0.002f, 14, trim, Vector2.one);
                    if (c.Bust > 0f)
                    {
                        float bs = c.Bust * w;
                        float zb = ProfileR(chestProf, 0.2f * T) * dep;
                        for (int s = -1; s <= 1; s += 2)
                            b.Ellipsoid(new Vector3(s * 0.056f * w, 0.19f * T, zb - 0.022f * bs), new Vector3(0.062f, 0.058f, 0.05f) * bs, 6, 10, main);
                    }
                }
                else
                {
                    // tunic collar with a laced keyhole opening
                    Torus(b, new Vector3(0f, SL + 0.07f * w, 0.002f), c.NeckR * 1.12f, 0.011f * w + 0.002f, 14, trim, Vector2.one);
                    b.Ellipsoid(new Vector3(0f, SL - 0.012f * w, zFront - 0.006f), new Vector3(0.022f, 0.055f, 0.014f) * w, 5, 8, skin);
                    for (int s = -1; s <= 1; s += 2)
                        b.Capsule(new Vector3(s * 0.024f * w, SL + 0.04f * w, zFront - 0.002f), new Vector3(s * 0.006f * w, SL - 0.07f * w, zFront + 0.004f), 0.006f * w, 0.005f * w, 5, 1, trim);
                }
                if (c.Vest)
                {
                    int vest = b.Col(c.Leather, LeatherSmooth);
                    var vp = Inflate(new[] { V(c.WaistR, -0.12f * T), V(c.ChestR * 0.97f, 0.1f * T), V(c.ChestR, 0.26f * T), V(c.ChestR * 0.99f, SL - 0.03f * w), V(c.ShoulderX * 0.9f, SL + 0.01f) }, 0.009f);
                    b.Lathe(vp, Seg, vest, Vector3.zero, dscale, 118f, 422f, null);
                }
                if (c.Mantle || c.Shawl)
                {
                    // thick wrap over the shoulders (outer wall walked upward, inner wall downward)
                    Color wc = c.Mantle ? Color.Lerp(c.Accent, new Color(0.35f, 0.3f, 0.24f), 0.55f) : Color.Lerp(c.Accent, c.Linen, 0.25f);
                    int wrap = b.Col(wc, FabricSmooth), wrapDark = b.Col(Color.Lerp(wc, Color.black, 0.15f), FabricSmooth);
                    float sx = c.ShoulderX + c.ArmR * 1.25f, bottom = c.Mantle ? 0.12f * T : 0.2f * T;
                    var wp = new[]
                    {
                        V(c.ChestR * 1.1f, bottom), V(sx * 1.02f, SL - 0.02f * w), V(sx * 0.86f, SL + 0.045f * w), V(c.NeckR * 1.95f, SL + 0.08f * w),
                        V(c.NeckR * 1.6f, SL + 0.088f * w), V(c.NeckR * 1.5f, SL + 0.07f * w), V(sx * 0.8f, SL + 0.03f * w), V(sx * 0.96f, SL - 0.025f * w),
                        V(c.ChestR * 1.04f, bottom + 0.004f), V(c.ChestR * 1.1f, bottom)
                    };
                    b.Lathe(wp, Seg, wrap, Vector3.zero, new Vector2(1f, dep * 1.08f), 0f, 360f, new[] { wrapDark, -1, -1, -1, -1, -1, -1, -1, wrapDark });
                    if (c.Mantle)
                        b.Ellipsoid(new Vector3(0f, SL + 0.035f * w, -sx * dep * 0.9f), new Vector3(0.11f, 0.075f, 0.055f) * w, 6, 10, wrapDark);
                    else
                        b.Ellipsoid(new Vector3(0f, SL - 0.04f * w, zFront + 0.03f), new Vector3(0.025f, 0.022f, 0.018f) * w, 5, 8, wrapDark);
                }
                Put(r, b.BuildSmooth("Chest"), "Chest", chest);
            }

            // tunic skirt or dress (on the Skirt node so it can flare with the stride)
            {
                var b = new MeshBuilder();
                float zs = c.Female ? 0.8f : 0.74f;
                float topR = c.WaistR * dep / zs;
                int main = b.Col(c.Clothes, FabricSmooth), dark = b.Col(c.ClothesDark, FabricSmooth), trim = b.Col(c.Trim, FabricSmooth);
                Vector2[] sp;
                if (c.Female)
                {
                    float hem = c.Child ? -(c.HipsY - (c.AnkleH + c.LoLeg)) - 0.03f : -(c.HipsY - 0.1f * c.H / 1.78f);
                    float hemR = (c.Child ? 0.24f : 0.31f) * w;
                    sp = new[] { V(hemR, hem), V(hemR * 0.95f, hem + 0.05f), V(hemR * 0.84f, hem * 0.6f), V(c.HipR * 1.08f, -0.08f), V(c.HipR * 1.02f, 0.03f), V(topR, 0.2f * T) };
                    b.Lathe(sp, 18, main, Vector3.zero, new Vector2(1f, zs), 0f, 360f, new[] { dark, -1, -1, -1, -1 });
                    Torus(b, new Vector3(0f, hem + 0.004f, 0f), hemR - 0.004f, 0.009f * w + 0.002f, 18, trim, new Vector2(1f, zs));
                    r.LongSkirt = true;
                    if (c.Apron)
                    {
                        int apron = b.Col(c.Linen, FabricSmooth), apronDark = b.Col(Color.Lerp(c.Linen, Color.black, 0.1f), FabricSmooth);
                        var ap = new[] { V(hemR * 1.01f + 0.01f, hem + 0.09f), V(hemR * 0.86f + 0.01f, hem * 0.6f), V(c.HipR * 1.1f + 0.01f, -0.08f), V(c.HipR * 1.04f + 0.01f, 0.03f), V(topR + 0.012f, 0.17f * T) };
                        b.Lathe(ap, 8, apron, Vector3.zero, new Vector2(1f, zs), 52f, 128f, new[] { apronDark, -1, -1, -1 });
                    }
                }
                else
                {
                    float hem = (c.Child ? -0.13f : -0.22f) * c.H / (c.Child ? 1f : 1.78f);
                    if (c.Child) hem = -0.16f * c.T / 0.31f;
                    float hemR = c.HipR * 1.2f;
                    sp = new[] { V(hemR, hem), V(c.HipR * 1.1f, hem * 0.45f), V(c.HipR * 1.04f, 0.04f), V(topR, 0.2f * T) };
                    b.Lathe(sp, 16, main, Vector3.zero, new Vector2(1f, zs), 0f, 360f, new[] { dark, -1, -1 });
                    Torus(b, new Vector3(0f, hem + 0.004f, 0f), hemR - 0.003f, 0.01f * w + 0.002f, 16, trim, new Vector2(1f, zs));
                }
                Put(r, b.BuildSmooth("Skirt"), "SkirtMesh", r.Skirt);
            }
        }
//PART3
    }
}
