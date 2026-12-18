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

        /// <summary>Eyelid rotation about X (degrees): open (bright alert eyes), closed.</summary>
        public const float LidOpen = -16f, LidClosed = 62f;

        public Transform Root;
        public readonly Transform[] Joints = new Transform[JointCount];
        public Transform Eyelids, Mouth, Skirt, HairTail, RodLine;
        public GameObject Belly, Axe, Hammer, Rod;
        /// <summary>Extra right-hand props (hidden until their action): spear, club, shepherd's crook, walking stick, open scroll.</summary>
        public GameObject Spear, Club, Staff, Stick, Scroll;
        /// <summary>Stage 17: a spade for graves and a pickaxe for the quarry.</summary>
        public GameObject Shovel, Pick;
        /// <summary>Stage 34: the healer's herbs and the fisher's rod carried upright.</summary>
        public GameObject Herbs34, RodCarry34;
        /// <summary>Stage 25: metal weapons by the village's techs (bronze / iron spear, bronze short sword, iron sword) and a round shield in the left hand.</summary>
        public GameObject BronzeSpear, IronSpear, ShortSword, IronSword, Shield;
        /// <summary>Stage 41: fishing net, forged warrior battle armor, straw hat, and royal crown for the ruling family.</summary>
        public GameObject FishingNet41, ArmorHelmet41, ArmorChest41, ArmorCape41, Crown41, StrawHat68;
        /// <summary>Stage 46: era construction tools (masonry trowel, steel wrench, modern power tool &amp; safety hard hat).</summary>
        public GameObject Trowel46, Wrench46, ModernTool46, HardHat46;
        /// <summary>Stage 68 (report 230204): era night-lighting hand props (torch, oil lamp, electric flashlight).</summary>
        public GameObject NightTorch68, NightLamp68, NightFlashlight68;
        public MeshFilter MouthFilter;
        /// <summary>0 = frown, 1 = neutral, 2 = smile.</summary>
        public readonly Mesh[] MouthMeshes = new Mesh[3];
        public Renderer[] DetailRenderers;
        public readonly List<Mesh> OwnedMeshes = new List<Mesh>();

        public Vector3 HipsRest;
        public float Height, HipJointOffset, UpperLegLength, LowerLegLength, AnkleHeight;
        public float UpperArmLength, LowerArmLength, ShoulderHalfWidth, TorsoLength;
        public float FootLength, LegRadius, ArmRadius, HandLength;
        public bool Female, LongSkirt;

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
            public bool LongSleeves, Boots, Hat, Scarf, Apron, Shawl, Vest, Mantle, RopeBelt, CombatUniform82, SpaceSuit90;
        }

        // Stage 72: crisper stylized-realistic shading for all villagers (livelier eyes, warmer skin, richer fabric & leather sheen)
        const float SkinSmooth = 0.42f, FabricSmooth = 0.14f, LeatherSmooth = 0.34f, EyeSmooth = 0.92f;
        /// <summary>Smooth-shading weld distance and crease angle (faces meeting at more than this stay hard).</summary>
        const float Weld = 0.0004f, Crease = 78f;

        static readonly Color[] Accents =
        {
            new Color(0.76f, 0.22f, 0.20f), new Color(0.22f, 0.36f, 0.64f), new Color(0.88f, 0.68f, 0.24f),
            new Color(0.28f, 0.56f, 0.32f), new Color(0.58f, 0.26f, 0.54f), new Color(0.92f, 0.87f, 0.74f)
        };
        static readonly Color[] EyeColors =
        {
            new Color(0.33f, 0.20f, 0.11f),  // brown
            new Color(0.48f, 0.36f, 0.16f),  // hazel
            new Color(0.30f, 0.50f, 0.74f),  // blue
            new Color(0.32f, 0.52f, 0.33f),  // green
            new Color(0.50f, 0.56f, 0.60f)   // grey
        };

        /// <summary>Stage 27: eye colours the god can give a race (Appearance.EyeColor 1..8).</summary>
        static readonly Color[] RaceEyeColors =
        {
            new Color(0.33f, 0.20f, 0.11f), new Color(0.48f, 0.36f, 0.16f), new Color(0.30f, 0.50f, 0.74f), new Color(0.32f, 0.52f, 0.33f),
            new Color(0.50f, 0.56f, 0.60f), new Color(0.92f, 0.72f, 0.18f), new Color(0.80f, 0.16f, 0.14f), new Color(0.55f, 0.32f, 0.78f)
        };

        /// <summary>Deterministic non-negative hash used for per-villager variety.</summary>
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

        /// <summary>Builds the full character under 'visual' (feet at its origin). The caller owns the returned rig.</summary>
        /// <summary>Same as Create; the species argument is reserved for non-human body plans.</summary>
        public static CharacterRig Build(Transform visual, VillagerData data, LifeStage stage, SpeciesDefinition species, bool combatUniform = false, bool spaceSuit = false) =>
            Create(visual, data, stage, combatUniform, spaceSuit);

        public static CharacterRig Create(Transform visual, VillagerData data, LifeStage stage, bool combatUniform = false, bool spaceSuit = false)
        {
            var c = MakeContext(data, stage, combatUniform, spaceSuit);
            var r = new CharacterRig
            {
                Root = visual, Height = c.H, Female = c.Female,
                HipJointOffset = c.HipsY - c.HipJointY, UpperLegLength = c.UpLeg, LowerLegLength = c.LoLeg,
                AnkleHeight = c.AnkleH, UpperArmLength = c.UpArm, LowerArmLength = c.LoArm,
                ShoulderHalfWidth = c.ShoulderX, TorsoLength = c.T,
                FootLength = c.FootLen, LegRadius = c.LegR, ArmRadius = c.ArmR, HandLength = c.HandLen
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
                j[CharacterRig.JShoulderL + o] = Node(side == 0 ? "ShoulderL" : "ShoulderR", j[CharacterRig.JChest], new Vector3(s * c.ClavX, c.ShoulderLocal - 0.028f * c.Wb, -0.012f * c.Wb));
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
            BuildRaceFeatures(r, c);   // Stage 27: horns and tail of the god's races
            return r;
        }

        /// <summary>Stage 27: horns on the head and a tail on the hips (Appearance.Horns / Tail), sized with the head and age.</summary>
        static void BuildRaceFeatures(CharacterRig r, Ctx c)
        {
            var a = c.D.Appearance;
            if (a == null || (a.Horns <= 0 && a.Tail <= 0)) return;
            float age = c.Child ? 0.45f : c.Teen ? 0.75f : 1f;
            if (a.Horns > 0)
            {
                var b = new MeshBuilder();
                Color hc = a.HornColor.a > 0.05f ? a.HornColor : new Color(0.86f, 0.80f, 0.66f);
                int horn = b.Col(hc, 0.3f), tip = b.Col(Color.Lerp(hc, Color.black, 0.35f), 0.3f);
                Vector3 C = c.SkullC, R = c.SkullR;
                float k = c.HeadS * age;
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 p0 = C + new Vector3(s * R.x * 0.55f, R.y * 0.72f, R.z * 0.15f);
                    if (a.Horns == 1)
                    {
                        Vector3 p1 = p0 + new Vector3(s * 0.012f, 0.045f, -0.01f) * k;
                        b.Capsule(p0, p1, 0.016f * k, 0.004f * k, 7, 2, horn);
                    }
                    else if (a.Horns == 2)
                    {
                        Vector3 p1 = p0 + new Vector3(s * 0.04f, 0.05f, -0.03f) * k;
                        Vector3 p2 = p1 + new Vector3(s * 0.035f, 0.01f, -0.06f) * k;
                        Vector3 p3 = p2 + new Vector3(s * 0.005f, -0.045f, -0.02f) * k;
                        b.Capsule(p0, p1, 0.022f * k, 0.017f * k, 7, 2, horn);
                        b.Capsule(p1, p2, 0.017f * k, 0.011f * k, 7, 2, horn);
                        b.Capsule(p2, p3, 0.011f * k, 0.003f * k, 7, 2, tip);
                    }
                    else
                    {
                        Vector3 p1 = p0 + new Vector3(s * 0.025f, 0.11f, -0.04f) * k;
                        Vector3 p2 = p1 + new Vector3(s * 0.01f, 0.07f, -0.035f) * k;
                        b.Capsule(p0, p1, 0.018f * k, 0.011f * k, 7, 2, horn);
                        b.Capsule(p1, p2, 0.011f * k, 0.002f * k, 7, 2, tip);
                    }
                }
                Put(r, b.BuildSmooth("Horns", Weld, Crease), "HornsMesh", r.Joints[CharacterRig.JHead]);
            }
            if (a.Tail > 0)
            {
                var b = new MeshBuilder();
                Color tc = a.Tail == 2 ? c.Hair : Color.Lerp(c.Skin, c.Hair, 0.35f);
                int col = b.Col(tc, a.Tail == 2 ? FabricSmooth : SkinSmooth);
                float k = c.Wb * age;
                Vector3 p0 = new Vector3(0f, -0.02f * k, -c.HipR * c.Depth * 0.95f);
                Vector3 p1 = p0 + new Vector3(0f, -0.12f, -0.16f) * k;
                Vector3 p2 = p1 + new Vector3(0.04f, -0.14f, -0.1f) * k;
                Vector3 p3 = p2 + new Vector3(0.05f, -0.05f, -0.12f) * k;
                float t = a.Tail == 2 ? 2.4f : 1f;
                b.Capsule(p0, p1, 0.028f * k * t, 0.024f * k * t, 7, 2, col);
                b.Capsule(p1, p2, 0.024f * k * t, 0.022f * k * t, 7, 2, col);
                b.Capsule(p2, p3, 0.022f * k * t, (a.Tail == 2 ? 0.012f : 0.006f) * k * t, 7, 2, col);
                Put(r, b.BuildSmooth("Tail", Weld, Crease), "TailMesh", r.Joints[CharacterRig.JHips]);
            }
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

        static Ctx MakeContext(VillagerData d, LifeStage stage, bool combatUniform = false, bool spaceSuit = false)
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
                case LifeStage.Child: c.H = 1.0f; c.HeadS = 0.86f; legFrac = 0.43f; wS = 0.66f; neck = 0.045f; break;
                case LifeStage.Teen: c.H = 1.45f; c.HeadS = 0.95f; legFrac = 0.475f; wS = 0.85f; neck = 0.07f; break;
                case LifeStage.Elder: c.H = 1.68f; c.HeadS = 1.0f; legFrac = 0.49f; wS = 0.94f; neck = 0.075f; break;   // Stage 21: old people are shorter
                default: c.H = 1.78f; c.HeadS = 1.0f; legFrac = 0.5f; wS = 1f; neck = 0.09f; break;
            }
            c.HeadS *= a.HeadScale;   // Stage 27: a race of the god may have bigger or smaller heads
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
            if (c.Elder)
            {
                // Stage 21: white hair, paler and duller skin
                hair = Color.Lerp(a.Hair, new Color(0.9f, 0.9f, 0.88f), 0.9f);
                float grey = (a.Skin.r + a.Skin.g + a.Skin.b) / 3f;
                c.Skin = Color.Lerp(a.Skin, new Color(grey * 1.02f, grey * 0.97f, grey * 0.94f), 0.22f);
            }
            c.Hair = hair;
            c.HairHi = Color.Lerp(hair, new Color(1f, 0.95f, 0.84f), 0.24f);   // Stage 72: richer hair sheen highlight
            c.Brow = Color.Lerp(hair, Color.black, 0.22f);
            // Stage 72: slightly richer, cleaner garment saturation & embroidered trim contrast so villagers pop crisply against terrain!
            c.Clothes = Color.Lerp(a.Clothes, Accents[Hash(c.Id, 2) % Accents.Length], 0.16f);
            c.ClothesDark = Color.Lerp(c.Clothes, Color.black, 0.24f);
            c.Linen = new Color(0.92f, 0.88f, 0.78f);
            c.Accent = Accents[Hash(c.Id, 3) % Accents.Length];
            c.Trim = Hash(c.Id, 4) % 2 == 0 ? Color.Lerp(c.Clothes, c.Linen, 0.62f) : Color.Lerp(c.Accent, c.Linen, 0.28f);
            c.Pants = a.Pants;
            c.PantsDark = Color.Lerp(a.Pants, Color.black, 0.24f);
            float lb = 0.88f + Hash01(c.Id, 5) * 0.28f;
            c.Leather = new Color(0.42f * lb, 0.27f * lb, 0.16f * lb);
            c.LeatherDark = new Color(0.24f, 0.15f, 0.09f);
            c.Sole = new Color(0.14f, 0.09f, 0.06f);
            c.Metal = new Color(0.86f, 0.72f, 0.34f);   // brighter warm brass buckles & clasps
            c.Lip = Color.Lerp(a.Skin, new Color(0.70f, 0.30f, 0.30f), c.Female ? 0.5f : 0.33f);
            c.Blush = Color.Lerp(a.Skin, new Color(0.96f, 0.50f, 0.50f), c.Female || c.Child ? 0.28f : 0.15f);
            c.Stocking = Color.Lerp(a.Pants, c.Linen, 0.35f);
            c.Iris = a.EyeColor > 0 && a.EyeColor <= RaceEyeColors.Length ? RaceEyeColors[a.EyeColor - 1] : EyeColors[EyeIndex(c.Id, a.Hair)];   // Stage 27

            // hair & beard
            int hv = Hash(c.Id, 11);
            if (!c.Female)
            {
                if (a.HairStyle == 3 && c.Grown) c.Hair_ = c.Elder || hv % 2 == 0 ? HairKind.Horseshoe : HairKind.Bald;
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
            else if (a.HairStyle == 1) { HairKind[] up2 = { HairKind.Bun, HairKind.Ponytail, HairKind.Braid }; c.Hair_ = up2[hv % up2.Length]; }
            else { HairKind[] down = { HairKind.Long, HairKind.CurlyLong, HairKind.TwoBraids, HairKind.Long }; c.Hair_ = down[hv % down.Length]; }

            // Stage 27: the god fixed the haircut / beard of a race
            if (a.HairCut > 0 && !c.Child) c.Hair_ = (HairKind)Mathf.Clamp(a.HairCut - 1, 0, 11);
            if (a.Beard > 0 && !c.Female && c.Grown) c.Beard = (BeardKind)Mathf.Clamp(a.Beard - 1, 0, 3);

            // outfit
            int ov = Hash(c.Id, 13);
            var prof = d.Profession;
            bool outdoorWorker = prof == Profession.Gatherer || prof == Profession.Woodcutter || prof == Profession.Builder || prof == Profession.Fisher;
            if (c.Female)
            {
                int f = ov % 5;
                c.Apron = f == 0 || f == 2 || f == 3 || (c.Child && ov % 2 == 0);
                c.Scarf = !c.Child && (f == 2 || f == 4 || (c.Elder && ov % 3 == 0));
                c.Shawl = !c.Child && (f == 1 || f == 3 || (c.Elder && ov % 2 == 0));
                c.LongSleeves = !c.Child;
            }
            else
            {
                int m = ov % 6;
                c.Vest = !c.Child && (m == 0 || m == 1 || m == 4);
                c.Mantle = c.Grown && (m == 2 || m == 5 || (c.Elder && ov % 3 == 1));
                c.RopeBelt = m == 3 || c.Child;
                c.LongSleeves = !c.Child && (Hash(c.Id, 14) % 3 != 0 || c.Elder);
                c.Boots = !c.Child;
            }
            c.Hat = c.Grown && !c.Scarf && outdoorWorker && Hash(c.Id, 16) % 2 == 0 && c.Hair_ != HairKind.Bun;

            // Stage 41: evolving fashion with civilization era (Stone Age -> Medieval -> Kingdom/Renaissance)
            var root = VillageLife.Core.GameRoot.Instance;
            var s = root != null && root.SettlementSystem != null ? root.SettlementSystem.GetSettlement(d.SettlementId) : null;
            int era = VillageLife.Technologies.TechTree.EraOf(s);
            bool royal = s != null && (s.LeaderId == d.Id || (s.LeaderId >= 0 && (d.SpouseId == s.LeaderId || d.FatherId == s.LeaderId || d.MotherId == s.LeaderId)));
            if (era == 0)
            {
                // Primitive Stone Age: muted earthy tunics & rope belts
                c.Clothes = Color.Lerp(c.Clothes, new Color(0.56f, 0.46f, 0.34f), 0.50f);
                c.ClothesDark = Color.Lerp(c.Clothes, Color.black, 0.22f);
                c.Mantle = false;
                c.Vest = false;
                c.RopeBelt = true;
            }
            else if (era >= 3)
            {
                // Medieval & Kingdom eras: richer dyed garments, mantles, boots and embroidery trim
                Color[] noble = { new Color(0.68f, 0.16f, 0.20f), new Color(0.18f, 0.28f, 0.56f), new Color(0.18f, 0.46f, 0.28f), new Color(0.48f, 0.18f, 0.46f), new Color(0.76f, 0.52f, 0.16f) };
                Color dye = noble[Hash(c.Id, 41) % noble.Length];
                c.Clothes = Color.Lerp(c.Clothes, dye, era >= 4 ? 0.65f : 0.35f);
                c.ClothesDark = Color.Lerp(c.Clothes, Color.black, 0.22f);
                c.Trim = era >= 4 || royal ? new Color(0.92f, 0.78f, 0.30f) : Color.Lerp(c.Accent, new Color(0.90f, 0.80f, 0.42f), 0.45f);
                if (!c.Child)
                {
                    c.Boots = true;
                    c.RopeBelt = false;
                    if (era >= 4 || royal || Hash(c.Id, 42) % 3 == 0) { if (c.Female) c.Shawl = true; else c.Mantle = true; }
                    if (!c.Female && (era >= 4 || Hash(c.Id, 43) % 2 == 0)) c.Vest = true;
                    if (era >= 4 && !c.Scarf && !royal && Hash(c.Id, 44) % 3 == 0 && c.Hair_ != HairKind.Bun) c.Hat = true;
                }
            }

            // Stage 92 (reports 125615, 125648): Distinct profession uniforms & high-status Monarch/President attire!
            if (!c.Child && !combatUniform)
            {
                bool isMonarch92 = d.RoyalTitle42 == 1 || d.RoyalTitle42 == 2; // Monarch / Consort
                bool isPresident92 = s != null && s.LeaderId == d.Id && !isMonarch92 && era >= 4;
                if (isMonarch92)
                {
                    // Royal Crimson-Purple Robes & Gold Embroidery
                    c.Clothes = new Color(0.56f, 0.08f, 0.16f);
                    c.ClothesDark = new Color(0.36f, 0.04f, 0.10f);
                    c.Trim = new Color(0.96f, 0.80f, 0.24f);
                    c.Accent = new Color(0.94f, 0.78f, 0.22f);
                    c.Mantle = !c.Female;
                    c.Shawl = c.Female;
                    c.Boots = true;
                    c.Apron = false;
                }
                else if (isPresident92)
                {
                    // Formal Tailored Dark Navy Suit + Gold Sash Trim
                    c.Clothes = new Color(0.13f, 0.17f, 0.27f);
                    c.ClothesDark = new Color(0.08f, 0.10f, 0.17f);
                    c.Pants = new Color(0.10f, 0.12f, 0.18f);
                    c.PantsDark = new Color(0.06f, 0.07f, 0.12f);
                    c.Trim = new Color(0.94f, 0.80f, 0.28f);
                    c.Vest = true;
                    c.LongSleeves = true;
                    c.Boots = true;
                    c.Apron = false;
                    c.Hat = false;
                }
                else
                {
                    switch (d.Profession)
                    {
                        case Profession.Farmer:
                            c.Clothes = new Color(0.68f, 0.56f, 0.30f);
                            c.ClothesDark = new Color(0.48f, 0.38f, 0.18f);
                            c.Apron = true;
                            c.Hat = !c.Scarf && c.Hair_ != HairKind.Bun;
                            break;
                        case Profession.Baker:
                            c.Clothes = new Color(0.92f, 0.90f, 0.85f);
                            c.ClothesDark = new Color(0.76f, 0.73f, 0.68f);
                            c.Apron = true;
                            c.Trim = new Color(0.84f, 0.68f, 0.42f);
                            break;
                        case Profession.Blacksmith:
                        case Profession.Steelworker:
                            c.Clothes = new Color(0.24f, 0.23f, 0.24f);
                            c.ClothesDark = new Color(0.15f, 0.14f, 0.15f);
                            c.Accent = new Color(0.42f, 0.24f, 0.12f);
                            c.Apron = true;
                            c.Vest = true;
                            c.Boots = true;
                            break;
                        case Profession.Doctor:
                        case Profession.Healer:
                            c.Clothes = new Color(0.93f, 0.95f, 0.97f);
                            c.ClothesDark = new Color(0.78f, 0.82f, 0.86f);
                            c.Trim = new Color(0.84f, 0.18f, 0.18f);
                            c.LongSleeves = true;
                            c.Apron = false;
                            break;
                        case Profession.Guard:
                            c.Clothes = new Color(0.18f, 0.28f, 0.48f);
                            c.ClothesDark = new Color(0.11f, 0.18f, 0.32f);
                            c.Trim = new Color(0.84f, 0.72f, 0.28f);
                            c.Vest = true;
                            c.Boots = true;
                            c.Apron = false;
                            break;
                        case Profession.Priest:
                            c.Clothes = new Color(0.86f, 0.82f, 0.72f);
                            c.ClothesDark = new Color(0.68f, 0.62f, 0.52f);
                            c.Trim = new Color(0.92f, 0.76f, 0.24f);
                            c.LongSleeves = true;
                            c.Apron = false;
                            break;
                        case Profession.Innkeeper:
                            c.Clothes = new Color(0.54f, 0.20f, 0.22f);
                            c.ClothesDark = new Color(0.36f, 0.12f, 0.14f);
                            c.Apron = true;
                            c.Vest = true;
                            break;
                        case Profession.Engineer:
                            c.Clothes = new Color(0.86f, 0.46f, 0.14f);
                            c.ClothesDark = new Color(0.62f, 0.30f, 0.08f);
                            c.Pants = new Color(0.18f, 0.22f, 0.28f);
                            c.PantsDark = new Color(0.12f, 0.15f, 0.20f);
                            c.Vest = true;
                            c.Boots = true;
                            c.Apron = false;
                            break;
                        case Profession.Scholar:
                            c.Clothes = new Color(0.20f, 0.22f, 0.46f);
                            c.ClothesDark = new Color(0.12f, 0.14f, 0.32f);
                            c.Trim = new Color(0.88f, 0.74f, 0.32f);
                            c.LongSleeves = true;
                            c.Apron = false;
                            break;
                        case Profession.Hunter:
                            c.Clothes = new Color(0.20f, 0.38f, 0.20f);
                            c.ClothesDark = new Color(0.12f, 0.24f, 0.12f);
                            c.Vest = true;
                            c.Boots = true;
                            break;
                    }
                }
            }

            // Stage 82: full native modern military combat uniform swap (clean tailored olive tunic, dark tactical vest,
            // camo cargo trousers & black combat boots — completely replaces civilian dress/clothes with zero overlapping boxes!)
            if (combatUniform && !c.Child)
            {
                c.CombatUniform82 = true;
                c.Clothes = new Color(0.25f, 0.31f, 0.21f);
                c.ClothesDark = new Color(0.17f, 0.21f, 0.14f);
                c.Trim = new Color(0.42f, 0.39f, 0.28f);
                c.Pants = new Color(0.20f, 0.24f, 0.17f);
                c.PantsDark = new Color(0.14f, 0.17f, 0.12f);
                c.Leather = new Color(0.13f, 0.14f, 0.13f);
                c.LeatherDark = new Color(0.08f, 0.09f, 0.08f);
                c.Sole = new Color(0.06f, 0.06f, 0.07f);
                c.Metal = new Color(0.38f, 0.40f, 0.42f);
                c.LongSleeves = true;
                c.Boots = true;
                c.Vest = true;
                c.Apron = false;
                c.Shawl = false;
                c.Mantle = false;
                c.Scarf = false;
                c.Hat = false;
                c.RopeBelt = false;
            }
            // Stage 91: 100% clean one-piece NASA spacesuit jumpsuit — completely replaces civilian clothes/skirts,
            // keeps natural skin on the face so the colonist's REAL face is clearly visible through the transparent helmet!
            if (spaceSuit && !c.Child)
            {
                c.SpaceSuit90 = true;
                c.CombatUniform82 = true; // forces fitted trousers & clean torso, zero female dress/skirt!
                c.Clothes = new Color(0.93f, 0.95f, 0.98f);
                c.ClothesDark = new Color(0.76f, 0.80f, 0.86f);
                c.Trim = new Color(0.18f, 0.48f, 0.84f);
                c.Pants = new Color(0.90f, 0.92f, 0.96f);
                c.PantsDark = new Color(0.72f, 0.76f, 0.82f);
                c.Leather = new Color(0.28f, 0.32f, 0.38f);
                c.LeatherDark = new Color(0.16f, 0.19f, 0.24f);
                c.Sole = new Color(0.14f, 0.16f, 0.20f);
                c.Metal = new Color(0.78f, 0.82f, 0.86f);
                c.LongSleeves = true;
                c.Boots = true;
                c.Vest = false;
                c.Apron = false;
                c.Shawl = false;
                c.Mantle = false;
                c.Scarf = false;
                c.Hat = false;
                c.RopeBelt = false;
            }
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

        static void Torus(MeshBuilder b, Vector3 offset, float radius, float tube, int segs, int col, Vector2 scale, int ringPts = 5)
        {
            var prof = new Vector2[ringPts + 1];
            for (int i = 0; i <= ringPts; i++)
            {
                float t = -Mathf.PI * 0.5f + i * Mathf.PI * 2f / ringPts;
                prof[i] = new Vector2(radius + tube * Mathf.Cos(t), tube * Mathf.Sin(t));
            }
            b.Lathe(prof, segs, col, offset, scale, 0f, 360f, null);
        }

        /// <summary>Rounded fabric band (hems, cuffs) hugging a surface of the given radius at offset.y.</summary>
        static void Band(MeshBuilder b, Vector3 offset, float radius, float thick, float half, int segs, int col, Vector2 scale)
        {
            b.Lathe(new[] { V(radius - thick * 0.3f, -half), V(radius + thick, -half * 0.4f), V(radius + thick, half * 0.4f), V(radius - thick * 0.3f, half) },
                    segs, col, offset, scale, 0f, 360f, null);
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
                int col = b.Col(c.Female && !c.CombatUniform82 ? c.ClothesDark : c.Pants, FabricSmooth);
                b.Lathe(new[] { V(0f, -jo - 0.05f * w), V(c.LegX * 1.1f, -jo - 0.045f * w), V(c.HipR * 0.95f, -jo * 0.2f), V(c.HipR, 0.05f * T), V(c.WaistR * 1.02f, 0.22f * T) },
                        12, col, Vector3.zero, dscale, 0f, 360f, null);
                Put(r, b.BuildSmooth("Pelvis", Weld, Crease), "Pelvis", hips);
            }

            // lower torso (waist, belt, sash, vest)
            var spineProf = new[] { V(c.HipR * 0.97f, -0.17f * T), V(c.WaistR * 1.03f, 0f), V(c.WaistR, 0.14f * T), V(Mathf.Lerp(c.WaistR, c.ChestR, 0.5f), 0.3f * T), V(c.ChestR * 0.96f, 0.42f * T) };
            {
                var b = new MeshBuilder();
                int main = b.Col(c.Female && !c.CombatUniform82 ? c.ClothesDark : c.Clothes, FabricSmooth);
                b.Lathe(spineProf, Seg, main, Vector3.zero, dscale, 0f, 360f, null);
                if (!c.Female || c.CombatUniform82)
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
                Put(r, b.BuildSmooth("Waist", Weld, Crease), "Waist", spine);
            }

            // pregnant belly (toggled by the view)
            {
                var b = new MeshBuilder();
                int col = b.Col(c.Female ? c.ClothesDark : c.Clothes, FabricSmooth);
                b.Ellipsoid(new Vector3(0f, 0.08f * T, c.WaistR * dep * 0.62f), new Vector3(c.WaistR * 0.92f, 0.2f * T, c.WaistR * 0.95f), 8, 12, col);
                r.Belly = Put(r, b.BuildSmooth("Belly", Weld, Crease), "Belly", spine);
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
                    V(c.ShoulderX * 0.96f, SL), V(c.ShoulderX * 0.8f, SL + 0.03f * w), V(c.NeckR * 1.7f, SL + 0.045f * w),
                    V(c.NeckR * 1.12f, SL + 0.05f * w), V(0f, SL + 0.052f * w)
                };
                b.Lathe(chestProf, Seg, main, Vector3.zero, dscale, 0f, 360f, null);
                float zFront = ProfileR(chestProf, SL - 0.02f) * dep;
                if (c.Female)
                {
                    // rounded neckline trim + modest bust
                    Torus(b, new Vector3(0f, SL + 0.046f * w, 0.003f), c.NeckR * 1.3f, 0.007f * w + 0.002f, 12, trim, Vector2.one);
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
                    Torus(b, new Vector3(0f, SL + 0.052f * w, 0.002f), c.NeckR * 1.1f, 0.011f * w + 0.002f, 12, trim, Vector2.one);
                    b.Ellipsoid(new Vector3(0f, SL - 0.02f * w, zFront - 0.006f), new Vector3(0.022f, 0.05f, 0.014f) * w, 5, 8, skin);
                    for (int s = -1; s <= 1; s += 2)
                        b.Capsule(new Vector3(s * 0.024f * w, SL + 0.03f * w, zFront - 0.002f), new Vector3(s * 0.006f * w, SL - 0.07f * w, zFront + 0.004f), 0.006f * w, 0.005f * w, 5, 1, trim);
                }
                if (c.Vest)
                {
                    int vest = b.Col(c.Leather, LeatherSmooth);
                    var vp = Inflate(new[] { V(c.WaistR, -0.12f * T), V(c.ChestR * 0.97f, 0.1f * T), V(c.ChestR, 0.26f * T), V(c.ChestR * 0.99f, SL - 0.03f * w), V(c.ShoulderX * 0.9f, SL + 0.01f), V(c.ShoulderX * 0.72f, SL + 0.032f * w) }, 0.009f);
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
                    if (!c.Mantle)
                        b.Ellipsoid(new Vector3(0f, SL - 0.04f * w, zFront + 0.03f), new Vector3(0.025f, 0.022f, 0.018f) * w, 5, 8, wrapDark);
                }
                Put(r, b.BuildSmooth("Chest", Weld, Crease), "Chest", chest);
            }

            // tunic skirt or dress (on the Skirt node so it can flare with the stride — skipped for airtight spacesuits!)
            if (!c.SpaceSuit90)
            {
                var b = new MeshBuilder();
                float zs = c.Female && !c.CombatUniform82 ? 0.8f : 0.74f;
                float topR = c.WaistR * dep / zs;
                int main = b.Col(c.Clothes, FabricSmooth), dark = b.Col(c.ClothesDark, FabricSmooth), trim = b.Col(c.Trim, FabricSmooth);
                Vector2[] sp;
                if (c.Female && !c.CombatUniform82)
                {
                    float hem = c.Child ? -(c.HipsY - (c.AnkleH + c.LoLeg)) - 0.03f : -(c.HipsY - 0.1f * c.H / 1.78f);
                    float hemR = (c.Child ? 0.24f : 0.31f) * w;
                    sp = new[] { V(hemR, hem), V(hemR * 0.95f, hem + 0.05f), V(hemR * 0.84f, hem * 0.6f), V(c.HipR * 1.08f, -0.08f), V(c.HipR * 1.02f, 0.03f), V(topR, 0.2f * T) };
                    b.Lathe(sp, 18, main, Vector3.zero, new Vector2(1f, zs), 0f, 360f, new[] { dark, -1, -1, -1, -1 });
                    Band(b, new Vector3(0f, hem + 0.012f, 0f), hemR * 0.985f, 0.008f * w + 0.002f, 0.014f, 18, trim, new Vector2(1f, zs));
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
                    Band(b, new Vector3(0f, hem + 0.012f, 0f), hemR * 0.985f, 0.009f * w + 0.002f, 0.014f, 16, trim, new Vector2(1f, zs));
                }
                Put(r, b.BuildSmooth("Skirt", Weld, Crease), "SkirtMesh", r.Skirt);
            }
        }
        // ---------------------------------------------------------------- head & face

        /// <summary>Sculpted skull surface: unit direction -> offset from SkullC (jaw taper, chin, cranium, cheeks).</summary>
        static Vector3 HeadAt(Ctx c, Vector3 d, float inflate)
        {
            Vector3 R = c.SkullR;
            Vector3 p = new Vector3(d.x * R.x, d.y * R.y, d.z * R.z);
            float low = Mathf.Clamp01(-d.y), front = Mathf.Clamp01(d.z), back = Mathf.Clamp01(-d.z), up = Mathf.Clamp01(d.y + 0.3f);
            p.x *= 1f - c.Jaw * low * low * (0.55f + 0.45f * front);
            p.z += c.ChinFwd * low * front * front * R.z;
            p.y -= 0.1f * low * front * R.y;
            p.z -= 0.1f * back * up * R.z;
            p.y *= 1f - 0.16f * low * back;
            float cheekBand = Mathf.Clamp01(1f - Mathf.Abs(d.y + 0.3f) * 3.5f);
            p.x *= 1f + c.Cheek * front * cheekBand;
            p.z *= 1f - 0.06f * front * Mathf.Clamp01(1f - Mathf.Abs(d.x) * 2f) * Mathf.Clamp01(d.y + 0.2f);
            return p * inflate;
        }

        /// <summary>Point on the (inflated) face surface roughly at head-local (x, y), on the front side.</summary>
        static Vector3 FacePoint(Ctx c, float x, float y, float inflate = 1f)
        {
            Vector3 R = c.SkullR;
            float nx = x / R.x, ny = (y - c.SkullC.y) / R.y;
            float nz = Mathf.Sqrt(Mathf.Max(0.02f, 1f - nx * nx - ny * ny));
            return c.SkullC + HeadAt(c, new Vector3(nx, ny, nz).normalized, inflate);
        }

        static System.Func<float, Vector2> Hairline(float tFront, float tSide, float tBack, float sideburn)
        {
            return phi =>
            {
                float f = Mathf.Sin(phi);
                float t = f >= 0f ? Mathf.Lerp(tSide, tFront, Mathf.SmoothStep(0f, 1f, f)) : Mathf.Lerp(tSide, tBack, Mathf.SmoothStep(0f, 1f, -f));
                if (sideburn > 0f) { float g = (f - 0.38f) / 0.13f; t += sideburn * Mathf.Exp(-g * g); }
                return new Vector2(0f, t);
            };
        }

        static void Shell(MeshBuilder b, Ctx c, int col, int colB, float inflate, int rings, int segs, System.Func<float, Vector2> range, float bump)
        {
            int seed = c.Id * 7 + 3;
            Vector3 off = new Vector3(c.Id * 0.37f, 1.3f, 2.1f);
            System.Func<Vector3, Vector3> shape = d =>
            {
                float k = inflate;
                if (bump > 0f) k *= 1f + bump * (Noise3D.Value(d * 4.5f + off, seed) - 0.5f) * 2f;
                return HeadAt(c, d, k);
            };
            System.Func<Vector3, int> colorAt = null;
            if (colB >= 0)
                colorAt = d =>
                {
                    float phi = Mathf.Atan2(d.z, d.x);
                    int band = Mathf.FloorToInt((phi + Mathf.PI) / (Mathf.PI * 2f) * segs * 0.5f + 0.5f);
                    return (band & 1) == 0 ? col : colB;
                };
            b.SphereBand(c.SkullC, c.SkullR, rings, segs, range, 0f, 0f, col, shape, colorAt, 0f, Mathf.PI * 2f, 1f - 1f / inflate);
        }

        static void BuildHead(CharacterRig r, Ctx c)
        {
            var head = r.Joints[CharacterRig.JHead];
            float hs = c.HeadS;
            Vector3 C = c.SkullC, R = c.SkullR;

            // neck
            {
                var nb = new MeshBuilder();
                int nsk = nb.Col(c.Skin, SkinSmooth);
                nb.Capsule(new Vector3(0f, -0.045f * c.Wb, 0f), new Vector3(0f, c.NeckLen + 0.035f * hs, 0.006f), c.NeckR * 1.08f, c.NeckR * 0.95f, 10, 2, nsk);
                Put(r, nb.BuildSmooth("Neck", Weld, Crease), "NeckMesh", r.Joints[CharacterRig.JNeck]);
            }

            var b = new MeshBuilder();
            int skin = b.Col(c.Skin, SkinSmooth), blush = b.Col(c.Blush, SkinSmooth);
            b.Ellipsoid(C, R, 12, 18, skin, d => HeadAt(c, d, 1f));

            // ears (Stage 27: the races of the god may have pointed, long elven or big round ears)
            int earKind = c.D.Appearance != null ? c.D.Appearance.Ears : 0;
            for (int s = -1; s <= 1; s += 2)
            {
                float ek = hs * (c.Elder ? 1.1f : 1f);
                switch (earKind)
                {
                    case 1:   // pointed: a little taller, the tip leaning outwards and up
                        b.SetTRS(C + new Vector3(s * R.x * 0.95f, -0.004f * hs, -0.014f * hs), Quaternion.Euler(-12f, -s * 22f, -s * 24f), Vector3.one);
                        b.Ellipsoid(Vector3.zero, new Vector3(0.012f, 0.042f, 0.02f) * ek, 4, 7, skin);
                        b.Capsule(new Vector3(0f, 0.02f * ek, 0f), new Vector3(s * 0.006f * ek, 0.05f * ek, -0.004f * ek), 0.008f * ek, 0.002f * ek, 5, 1, skin);
                        break;
                    case 2:   // long elven ears swept back
                        b.SetTRS(C + new Vector3(s * R.x * 0.95f, 0f, -0.016f * hs), Quaternion.Euler(-28f, -s * 26f, -s * 52f), Vector3.one);
                        b.Ellipsoid(new Vector3(0f, 0.018f * ek, 0f), new Vector3(0.011f, 0.06f, 0.019f) * ek, 4, 8, skin);
                        b.Capsule(new Vector3(0f, 0.05f * ek, 0f), new Vector3(0f, 0.095f * ek, -0.006f * ek), 0.008f * ek, 0.0015f * ek, 5, 1, skin);
                        break;
                    case 3:   // big round ears standing out
                        b.SetTRS(C + new Vector3(s * R.x * 1.0f, 0.004f * hs, -0.01f * hs), Quaternion.Euler(0f, -s * 55f, 0f), Vector3.one);
                        b.Ellipsoid(Vector3.zero, new Vector3(0.012f, 0.045f, 0.04f) * ek, 4, 8, skin);
                        break;
                    default:
                        b.SetTRS(C + new Vector3(s * R.x * 0.95f, -0.012f * hs, -0.012f * hs), Quaternion.Euler(0f, -s * 18f, 0f), Vector3.one);
                        b.Ellipsoid(Vector3.zero, new Vector3(0.013f, 0.03f, 0.021f) * ek, 4, 7, skin);
                        break;
                }
                b.ResetTransform();
            }

            // nose (clean, sculpted stylized bridge + soft rounded tip, no protruding side-balls)
            float eyeY = C.y - 0.006f * hs;
            float ns = (c.Female ? 0.86f : 0.96f) * (0.92f + 0.16f * Hash01(c.Id, 31)) * hs * (c.Child ? 0.78f : 1f);
            Vector3 n0 = FacePoint(c, 0f, eyeY - 0.008f * hs) + new Vector3(0f, 0f, -0.005f);
            Vector3 n1 = FacePoint(c, 0f, eyeY - 0.031f * hs) + new Vector3(0f, 0f, 0.0075f * ns);
            b.Capsule(n0, n1, 0.0065f * ns, 0.0088f * ns, 8, 2, skin);
            b.Ellipsoid(FacePoint(c, 0f, eyeY - 0.034f * hs) + new Vector3(0f, 0f, 0.0085f * ns), new Vector3(0.0102f, 0.0082f, 0.0088f) * ns, 6, 10, skin);

            // cheeks (subtle flush only on women & children, sitting flat against the cheek)
            if (c.Female || c.Child)
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 cp = FacePoint(c, s * 0.056f * hs, eyeY - 0.033f * hs);
                    Vector3 nrm = (cp - C).normalized;
                    b.SetTRS(cp - nrm * 0.0044f * hs, Quaternion.LookRotation(nrm, Vector3.up), Vector3.one);
                    b.Ellipsoid(Vector3.zero, new Vector3(0.017f, 0.010f, 0.0032f) * hs, 4, 10, blush);
                    b.ResetTransform();
                }
            }

            // eyes: smoother sclera, larger expressive iris, pupil, bright catch-light
            float er = (c.Child ? 0.023f : 0.0205f) * hs;
            float ex = (c.Child ? 0.04f : 0.041f) * hs;
            Vector3 sp = FacePoint(c, ex, eyeY);
            float ey = sp.y, ez = sp.z - er * 0.62f;
            int white = b.Col(new Color(0.96f, 0.95f, 0.93f), EyeSmooth), iris = b.Col(c.Iris, EyeSmooth);
            int pupil = b.Col(new Color(0.03f, 0.025f, 0.025f), 0.90f), glint = b.Col(Color.white, 0.95f, 0.35f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 ec = new Vector3(s * ex, ey, ez);
                b.Ellipsoid(ec, new Vector3(er, er, er), 6, 12, white);
                b.Ellipsoid(ec + new Vector3(0f, 0f, er * 0.90f), new Vector3(er * 0.60f, er * 0.63f, er * 0.20f), 4, 12, iris);
                b.Ellipsoid(ec + new Vector3(0f, 0f, er * 0.99f), new Vector3(er * 0.28f, er * 0.30f, er * 0.14f), 3, 10, pupil);
                b.Octa(ec + new Vector3(er * 0.22f, er * 0.28f, er * 1.11f), er * 0.12f, glint);
            }

            // eyebrows
            int brow = b.Col(c.Brow, 0.3f);
            float bt = (c.Female ? 0.0042f : c.Elder ? 0.0068f : 0.006f) * hs;
            float bx0 = 0.016f * hs, bx1 = 0.04f * hs, bx2 = 0.063f * hs;
            float by0 = (c.Female ? 0.011f : 0.012f) * hs, by1 = (c.Female ? 0.018f : 0.0145f) * hs, by2 = (c.Female ? 0.012f : 0.01f) * hs;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 p0 = FacePoint(c, s * bx0, ey + er + by0, 1.03f);
                Vector3 p1 = FacePoint(c, s * bx1, ey + er + by1, 1.03f);
                Vector3 p2 = FacePoint(c, s * bx2, ey + er + by2, 1.03f);
                b.Capsule(p0, p1, bt * 1.1f, bt, 6, 1, brow);
                b.Capsule(p1, p2, bt, bt * 0.65f, 6, 1, brow);
            }

            // Stage 21: the face of old age: forehead lines, crow's feet, bags under the eyes, deep folds by the nose
            if (c.Elder)
            {
                int wr = b.Col(Color.Lerp(c.Skin, new Color(0.32f, 0.22f, 0.16f), 0.4f), SkinSmooth);
                for (int k = 0; k < 3; k++)
                {
                    float y = ey + er + by1 + (0.013f + k * 0.009f) * hs;
                    b.Capsule(FacePoint(c, -0.034f * hs, y, 1.025f), FacePoint(c, 0.034f * hs, y, 1.025f), 0.0019f * hs, 0.0019f * hs, 4, 1, wr);
                }
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int k = -1; k <= 1; k++)
                        b.Capsule(FacePoint(c, s * (ex + er * 1.05f), ey + k * 0.005f * hs, 1.015f), FacePoint(c, s * (ex + er * 1.05f + 0.013f * hs), ey + k * 0.011f * hs, 1.01f), 0.0016f * hs, 0.0011f * hs, 4, 1, wr);
                    b.Capsule(FacePoint(c, s * (ex - er * 0.65f), ey - er * 1.2f, 1.025f), FacePoint(c, s * (ex + er * 0.65f), ey - er * 1.12f, 1.025f), 0.0024f * hs, 0.0024f * hs, 4, 1, wr);
                    b.Capsule(FacePoint(c, s * 0.02f * hs, eyeY - 0.046f * hs, 1.02f), FacePoint(c, s * 0.034f * hs, eyeY - 0.082f * hs, 1.015f), 0.0024f * hs, 0.0018f * hs, 4, 1, wr);
                }
            }

            BuildHair(b, r, c);
            Put(r, b.BuildSmooth("Head", Weld, Crease), "HeadMesh", head);

            // eyelids (one mesh, both lids pivot on the shared eye axis — sleeker & higher so eyes look bright and alert)
            r.Eyelids = Node("Eyelids", head, new Vector3(0f, ey, ez));
            {
                var lb = new MeshBuilder();
                int lid = lb.Col(Color.Lerp(c.Skin, Color.black, 0.04f), SkinSmooth), lash = lb.Col(Color.Lerp(c.Brow, Color.black, 0.30f), 0.32f);
                float lr = er * 1.11f, edge = Mathf.Cos(0.94f);
                for (int s = -1; s <= 1; s += 2)
                    lb.SphereSection(new Vector3(s * ex, 0f, 0f), new Vector3(lr, lr, lr), 5, 12, 0f, 1.06f, 0f, Mathf.PI * 2f, lid, null, d => d.y < edge ? lash : lid);
                Put(r, lb.BuildSmooth("Eyelids", Weld, Crease), "EyelidsMesh", r.Eyelids, false);
            }
            r.Eyelids.localRotation = Quaternion.Euler(CharacterRig.LidOpen, 0f, 0f);

            // mouth: clean, natural curved lips (no dark hole under the nose)
            float my = C.y - 0.074f * hs;
            r.Mouth = Node("Mouth", head, FacePoint(c, 0f, my) + new Vector3(0f, 0f, 0.0008f));
            float mw = (c.Child ? 0.022f : c.Female ? 0.025f : 0.026f) * hs;
            var frown = MouthMesh(c, mw, -0.0055f * hs);
            var neutral = MouthMesh(c, mw, 0.0022f * hs);
            var smile = MouthMesh(c, mw, 0.0078f * hs);
            r.OwnedMeshes.Add(frown.Mesh);
            r.OwnedMeshes.Add(smile.Mesh);
            r.MouthMeshes[0] = frown.Mesh;
            r.MouthMeshes[1] = neutral.Mesh;
            r.MouthMeshes[2] = smile.Mesh;
            var mouthGo = Put(r, neutral, "MouthMesh", r.Mouth, false);
            r.MouthFilter = mouthGo.GetComponent<MeshFilter>();
            r.DetailRenderers = new Renderer[] { r.Eyelids.GetComponentInChildren<Renderer>(true), mouthGo.GetComponent<Renderer>() };
        }

        static AssetMesh MouthMesh(Ctx c, float w, float curve)
        {
            var b = new MeshBuilder();
            Color naturalLip = Color.Lerp(c.Skin, c.Lip, c.Female ? 0.78f : 0.45f);
            int lip = b.Col(naturalLip, 0.38f);
            int parting = b.Col(Color.Lerp(naturalLip, new Color(0.38f, 0.16f, 0.14f), 0.55f), 0.25f);
            float h = (c.Female ? 0.0044f : 0.0034f) * c.HeadS, dz = 0.0036f * c.HeadS, wrap = 0.014f * c.HeadS;
            b.Ellipsoid(Vector3.zero, Vector3.one, 4, 14, lip, d => new Vector3(d.x * w, d.y * h + curve * d.x * d.x, d.z * dz - wrap * d.x * d.x));
            b.Ellipsoid(Vector3.zero, Vector3.one, 2, 12, parting, d =>
            {
                float u = d.x * 0.88f;
                return new Vector3(u * w, d.y * h * 0.22f + curve * u * u, d.z * dz * 1.03f - wrap * u * u + 0.0002f);
            });
            return b.BuildSmooth("Mouth", Weld, Crease);
        }

        // ---------------------------------------------------------------- hair, beards, headwear

        static void BuildHair(MeshBuilder b, CharacterRig r, Ctx c)
        {
            Vector3 C = c.SkullC, R = c.SkullR;
            float hs = c.HeadS;
            int hair = b.Col(c.Hair, 0.38f), hi = b.Col(c.HairHi, 0.42f);
            if (c.Scarf) BuildScarf(b, c);
            else
            {
                switch (c.Hair_)
                {
                    case HairKind.Bald:
                        break;
                    case HairKind.Horseshoe:
                        Shell(b, c, hair, -1, 1.045f, 5, 20, phi =>
                        {
                            float f = Mathf.Sin(phi);
                            float t1 = f >= 0f ? Mathf.Lerp(1.62f, 1.25f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(f / 0.4f))) : Mathf.Lerp(1.62f, 1.95f, Mathf.SmoothStep(0f, 1f, -f));
                            return new Vector2(1.25f, Mathf.Max(1.25f, t1));
                        }, 0.02f);
                        break;
                    case HairKind.Cropped:
                        Shell(b, c, hair, -1, 1.032f, 9, 20, Hairline(0.92f, 1.42f, 1.95f, c.Female ? 0f : 0.22f), 0.012f);
                        break;
                    case HairKind.SidePart:
                    {
                        Shell(b, c, hair, hi, 1.075f, 9, 20, Hairline(0.86f, 1.45f, 1.95f, 0.2f), 0f);
                        Vector3 dir = new Vector3(-0.32f, 0.72f, 0.6f).normalized;
                        b.SetTRS(C + HeadAt(c, dir, 1.05f), Quaternion.FromToRotation(Vector3.up, dir) * Quaternion.Euler(0f, 25f, 0f), Vector3.one);
                        b.Ellipsoid(Vector3.zero, new Vector3(0.068f, 0.026f, 0.05f) * hs, 5, 10, hi);
                        b.ResetTransform();
                        break;
                    }
                    case HairKind.Shaggy:
                        Shell(b, c, hair, hi, 1.1f, 10, 20, Hairline(0.8f, 1.62f, 2.1f, 0.15f), 0.035f);
                        break;
                    case HairKind.Curly:
                        Shell(b, c, hair, -1, 1.13f, 10, 22, Hairline(0.84f, 1.55f, 2.0f, 0f), 0.09f);
                        break;
                    case HairKind.Long:
                        Shell(b, c, hair, hi, 1.08f, 10, 20, Hairline(0.9f, 1.75f, 2.05f, 0f), 0f);
                        Curtain(b, c, hair, hi, (c.Child ? -0.12f : -0.2f) * hs, 1.12f);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Vector3 p0 = C + new Vector3(s * R.x * 0.9f, 0f, 0.035f * hs);
                            Vector3 p1 = C + new Vector3(s * R.x * 1.0f, -0.1f * hs, 0.022f * hs);
                            Vector3 p2 = new Vector3(s * R.x * 1.06f, (c.Child ? -0.04f : -0.1f) * hs, C.z - 0.004f);
                            b.Capsule(p0, p1, 0.022f * hs, 0.018f * hs, 8, 1, hair);
                            b.Capsule(p1, p2, 0.018f * hs, 0.012f * hs, 8, 1, hi);
                        }
                        break;
                    case HairKind.CurlyLong:
                        Shell(b, c, hair, -1, 1.13f, 10, 22, Hairline(0.86f, 1.8f, 2.1f, 0f), 0.08f);
                        Curtain(b, c, hair, hair, -0.13f * hs, 1.28f);
                        break;
                    case HairKind.Ponytail:
                        Shell(b, c, hair, hi, 1.06f, 9, 20, Hairline(0.92f, 1.55f, 1.85f, 0f), 0f);
                        BuildTail(r, c, false);
                        break;
                    case HairKind.Bun:
                    {
                        Shell(b, c, hair, hi, 1.06f, 9, 20, Hairline(0.9f, 1.55f, 1.85f, 0f), 0f);
                        Vector3 dir = new Vector3(0f, 0.55f, -0.83f).normalized;
                        Vector3 bp = C + HeadAt(c, dir, 1.06f) + dir * 0.03f * hs;
                        b.Ellipsoid(bp, new Vector3(0.052f, 0.046f, 0.046f) * hs, 6, 10, hair);
                        b.Ellipsoid(bp + dir * 0.03f * hs + new Vector3(0.01f, 0.004f, 0f) * hs, new Vector3(0.032f, 0.03f, 0.03f) * hs, 5, 8, hi);
                        break;
                    }
                    case HairKind.Braid:
                        Shell(b, c, hair, hi, 1.06f, 9, 20, Hairline(0.9f, 1.55f, 1.9f, 0f), 0f);
                        BuildTail(r, c, true);
                        break;
                    case HairKind.TwoBraids:
                    {
                        Shell(b, c, hair, hi, 1.06f, 9, 20, Hairline(0.88f, 1.6f, 1.9f, 0f), 0f);
                        int tie = b.Col(c.Accent, FabricSmooth);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            Vector3 start = C + HeadAt(c, new Vector3(s * 0.85f, -0.25f, -0.45f).normalized, 1.05f);
                            Vector3 step = new Vector3(s * 0.004f, -0.034f, 0.024f) * hs;
                            float len = c.Child ? 4 : 5;
                            for (int i = 0; i < len; i++)
                            {
                                b.SetTRS(start + step * i, Quaternion.Euler(0f, 0f, (i & 1) == 0 ? 24f : -24f), Vector3.one);
                                b.Ellipsoid(Vector3.zero, new Vector3(0.019f, 0.024f, 0.018f) * hs * (1f - i * 0.05f), 5, 8, (i & 1) == 0 ? hair : hi);
                                b.ResetTransform();
                            }
                            Vector3 e = start + step * len;
                            b.Ellipsoid(e, new Vector3(0.013f, 0.009f, 0.013f) * hs, 4, 8, tie);
                            b.Ellipsoid(e + new Vector3(0f, -0.02f, 0.004f) * hs, new Vector3(0.012f, 0.018f, 0.012f) * hs, 4, 8, hair);
                        }
                        break;
                    }
                }
            }

            // beards
            if (c.Beard != BeardKind.None)
            {
                int bc = b.Col(Color.Lerp(c.Hair, Color.black, 0.08f), 0.3f);
                float my = C.y - 0.071f * hs;
                if (c.Beard == BeardKind.Full)
                {
                    int seed = c.Id * 13 + 5;
                    Vector3 off = new Vector3(2.3f, c.Id * 0.21f, 0.7f);
                    b.SphereBand(C, R, 5, 14, phi =>
                    {
                        float f = Mathf.Sin(phi);
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(f));
                        float t0 = Mathf.Lerp(1.45f, 2.3f, k);
                        float t1 = Mathf.Lerp(2.55f, 2.95f, k);
                        return new Vector2(t0, Mathf.Lerp(t0, t1, Mathf.Clamp01((f + 0.15f) / 0.3f)));
                    }, 0f, 0f, bc, d => HeadAt(c, d, 1.075f * (1f + 0.05f * (Noise3D.Value(d * 6f + off, seed) - 0.5f) * 2f)), null,
                    -0.35f, Mathf.PI + 0.35f, 1f - 1f / 1.075f);
                    b.Ellipsoid(FacePoint(c, 0f, C.y - 0.112f * hs, 1.02f) + new Vector3(0f, -0.006f, 0.002f) * hs, new Vector3(0.042f, 0.034f, 0.03f) * hs, 6, 10, bc);
                }
                for (int s = -1; s <= 1; s += 2)
                    b.Capsule(FacePoint(c, s * 0.004f * hs, my + 0.011f * hs, 1.045f), FacePoint(c, s * 0.027f * hs, my - 0.005f * hs, 1.035f), 0.0075f * hs, 0.0045f * hs, 6, 1, bc);
                if (c.Beard == BeardKind.Goatee)
                    b.Ellipsoid(FacePoint(c, 0f, my - 0.032f * hs, 1.03f), new Vector3(0.016f, 0.024f, 0.012f) * hs, 5, 8, bc);
            }

            // straw hat for outdoor workers (spawned as a child GameObject so it can be hidden when wearing a battle helmet!)
            if (c.Hat)
            {
                var hb = new MeshBuilder();
                int straw = hb.Col(new Color(0.86f, 0.74f, 0.45f), 0.15f), strawDark = hb.Col(new Color(0.74f, 0.60f, 0.34f), 0.15f), band = hb.Col(c.Accent, FabricSmooth);
                float k = hs;
                hb.SetTRS(C + new Vector3(0f, R.y * 0.5f, -0.004f), Quaternion.Euler(-6f, 0f, 0f), Vector3.one);
                var prof = new[] { V(0.112f * k, 0f), V(0.215f * k, -0.014f * k), V(0.218f * k, -0.004f * k), V(0.125f * k, 0.012f * k), V(0.12f * k, 0.035f * k), V(0.11f * k, 0.085f * k), V(0.08f * k, 0.102f * k), V(0f, 0.106f * k) };
                hb.Lathe(prof, 16, straw, Vector3.zero, new Vector2(1f, 1.1f), 0f, 360f, new[] { strawDark, straw, straw, band, straw, strawDark, straw });
                hb.ResetTransform();
                r.StrawHat68 = Put(r, hb.BuildSmooth("StrawHat68", Weld, Crease), "StrawHat68", r.Joints[CharacterRig.JHead]);
            }
        }

        static void Curtain(MeshBuilder b, Ctx c, int col, int colB, float bottom, float flare)
        {
            Vector3 C = c.SkullC, R = c.SkullR;
            float hs = c.HeadS, rx = R.x;
            float mid = C.y - 0.08f * hs;
            // closed profile: outer wall up, over the top edge, inner wall down, bottom edge out
            var prof = new[] { V(rx * flare, bottom), V(rx * 1.06f, mid), V(rx * 1.03f, C.y), V(rx * 0.97f, C.y - 0.004f), V(rx * 0.98f, mid), V(rx * flare - 0.012f, bottom + 0.006f), V(rx * flare, bottom) };
            b.Lathe(prof, 12, col, new Vector3(0f, 0f, C.z - 0.012f * hs), new Vector2(1f, R.z / R.x * 1.04f), 192f, 348f, new[] { col, colB, col, col, colB, col });
        }

        static void BuildScarf(MeshBuilder b, Ctx c)
        {
            Vector3 C = c.SkullC;
            float hs = c.HeadS;
            Color sc = Color.Lerp(c.Accent, c.Linen, 0.2f);
            int col = b.Col(sc, FabricSmooth), border = b.Col(Color.Lerp(sc, Color.black, 0.2f), FabricSmooth);
            var range = Hairline(0.78f, 2.05f, 2.25f, 0f);
            b.SphereBand(C, c.SkullR, 10, 22, range, 0f, 0f, col, d => HeadAt(c, d, 1.12f), d =>
            {
                float phi = Mathf.Atan2(d.z, d.x);
                float th = Mathf.Acos(Mathf.Clamp(d.y, -1f, 1f));
                return th > range(phi).y - 0.16f ? border : col;
            }, 0f, Mathf.PI * 2f, 1f - 1f / 1.12f);
            Vector3 knot = C + HeadAt(c, new Vector3(0f, -0.55f, -0.83f).normalized, 1.14f);
            b.Ellipsoid(knot, new Vector3(0.03f, 0.025f, 0.022f) * hs, 5, 8, border);
            for (int s = -1; s <= 1; s += 2)
                b.Capsule(knot, knot + new Vector3(s * 0.022f, -0.09f, -0.018f) * hs, 0.014f * hs, 0.007f * hs, 6, 1, col);
        }

        static void BuildTail(CharacterRig r, Ctx c, bool braid)
        {
            Vector3 C = c.SkullC;
            float hs = c.HeadS * (c.Child ? 0.85f : 1f);
            Vector3 d0 = braid ? new Vector3(0f, -0.45f, -0.89f).normalized : new Vector3(0f, 0.25f, -0.97f).normalized;
            r.HairTail = Node("HairTail", r.Joints[CharacterRig.JHead], C + HeadAt(c, d0, 1.04f));
            var b = new MeshBuilder();
            int hair = b.Col(c.Hair, 0.38f), hi = b.Col(c.HairHi, 0.42f), tie = b.Col(c.Accent, FabricSmooth);
            if (!braid)
            {
                b.Ellipsoid(Vector3.zero, new Vector3(0.024f, 0.02f, 0.016f) * hs, 4, 8, tie);
                b.Capsule(new Vector3(0f, 0f, -0.006f) * hs, new Vector3(0f, -0.07f, -0.04f) * hs, 0.026f * hs, 0.027f * hs, 8, 2, hair);
                b.Capsule(new Vector3(0f, -0.07f, -0.04f) * hs, new Vector3(0f, -0.2f, -0.05f) * hs, 0.027f * hs, 0.018f * hs, 8, 2, hi);
                b.Capsule(new Vector3(0f, -0.2f, -0.05f) * hs, new Vector3(0f, -0.29f, -0.03f) * hs, 0.018f * hs, 0.006f * hs, 8, 2, hair);
            }
            else
            {
                for (int i = 0; i < 6; i++)
                {
                    b.SetTRS(new Vector3(0f, -0.038f * i, -0.008f * i) * hs, Quaternion.Euler(0f, 0f, (i & 1) == 0 ? 22f : -22f), Vector3.one);
                    b.Ellipsoid(Vector3.zero, new Vector3(0.02f, 0.026f, 0.019f) * hs * (1f - i * 0.06f), 5, 8, (i & 1) == 0 ? hair : hi);
                    b.ResetTransform();
                }
                Vector3 e = new Vector3(0f, -0.038f * 6f, -0.048f) * hs;
                b.Ellipsoid(e, new Vector3(0.014f, 0.01f, 0.014f) * hs, 4, 8, tie);
                b.Ellipsoid(e + new Vector3(0f, -0.022f, 0f) * hs, new Vector3(0.013f, 0.02f, 0.013f) * hs, 4, 8, hair);
            }
            Put(r, b.BuildSmooth("HairTail", Weld, Crease), "HairTailMesh", r.HairTail);
        }
        // ---------------------------------------------------------------- limbs

        static void BuildArm(CharacterRig r, Ctx c, int side)
        {
            float s = side == 0 ? -1f : 1f;
            int o = side == 0 ? 0 : 4;
            float w = c.Wb;

            var b = new MeshBuilder();
            int cloth = b.Col(c.Clothes, FabricSmooth), trim = b.Col(c.Trim, FabricSmooth);
            b.Capsule(Vector3.zero, new Vector3(0f, -c.UpArm, 0f), c.ArmR * (c.Female ? 1.18f : 1.12f), c.ArmR * 0.95f, 8, 2, cloth);
            if (!c.LongSleeves) Band(b, new Vector3(0f, -c.UpArm + 0.025f * w, 0f), c.ArmR * 0.98f, 0.007f * w + 0.002f, 0.012f * w + 0.004f, 8, trim, Vector2.one);
            Put(r, b.BuildSmooth("UpperArm", Weld, Crease), "UpperArmMesh", r.Joints[CharacterRig.JUpperArmL + o]);

            b = new MeshBuilder();
            if (c.LongSleeves)
            {
                int cl = b.Col(c.Clothes, FabricSmooth), tr = b.Col(c.Trim, FabricSmooth);
                b.Capsule(Vector3.zero, new Vector3(0f, -c.LoArm + 0.014f, 0f), c.ArmR * 0.93f, c.ArmR * 0.74f, 8, 2, cl);
                Band(b, new Vector3(0f, -c.LoArm + 0.03f, 0f), c.ArmR * 0.76f, 0.008f * w + 0.002f, 0.012f * w + 0.004f, 8, tr, Vector2.one);
            }
            else
            {
                int sk = b.Col(c.Skin, SkinSmooth);
                b.Capsule(Vector3.zero, new Vector3(0f, -c.LoArm, 0f), c.ArmR * 0.8f, c.ArmR * 0.6f, 8, 2, sk);
            }
            Put(r, b.BuildSmooth("LowerArm", Weld, Crease), "LowerArmMesh", r.Joints[CharacterRig.JLowerArmL + o]);

            // hand: palm, fingers block (curled toward the palm), thumb on the front side (pressurized white gloves in spacesuit!)
            b = new MeshBuilder();
            int skin = b.Col(c.SpaceSuit90 ? c.ClothesDark : c.Skin, c.SpaceSuit90 ? LeatherSmooth : SkinSmooth);
            float hk = c.HandLen / 0.178f;
            b.Ellipsoid(new Vector3(0f, -0.045f, 0.004f) * hk, new Vector3(0.021f, 0.048f, 0.038f) * hk, 4, 7, skin);
            b.SetTRS(new Vector3(-s * 0.004f, -0.1f, 0.004f) * hk, Quaternion.Euler(0f, 0f, -s * 12f), Vector3.one);
            b.Ellipsoid(Vector3.zero, new Vector3(0.018f, 0.04f, 0.035f) * hk, 4, 7, skin);
            b.ResetTransform();
            b.Capsule(new Vector3(-s * 0.008f, -0.03f, 0.03f) * hk, new Vector3(-s * 0.021f, -0.072f, 0.046f) * hk, 0.012f * hk, 0.0095f * hk, 6, 1, skin);
            Put(r, b.BuildSmooth("Hand", Weld, Crease), "HandMesh", r.Joints[CharacterRig.JHandL + o]);
        }

        static void BuildLeg(CharacterRig r, Ctx c, int side)
        {
            int l = side == 0 ? 0 : 3;
            float w = c.Wb;
            Color legCol = c.Female ? c.Stocking : c.Pants;

            var b = new MeshBuilder();
            int pants = b.Col(legCol, FabricSmooth);
            b.Capsule(Vector3.zero, new Vector3(0f, -c.UpLeg, 0f), c.LegR, c.LegR * 0.78f, 8, 2, pants);
            Put(r, b.BuildSmooth("UpperLeg", Weld, Crease), "UpperLegMesh", r.Joints[CharacterRig.JUpperLegL + l]);

            b = new MeshBuilder();
            pants = b.Col(legCol, FabricSmooth);
            b.Capsule(Vector3.zero, new Vector3(0f, -c.LoLeg, 0f), c.LegR * 0.76f, c.LegR * 0.48f, 8, 2, pants);
            if (c.Boots)
            {
                int boot = b.Col(c.Leather, LeatherSmooth), cuff = b.Col(c.LeatherDark, LeatherSmooth);
                b.Capsule(new Vector3(0f, -c.LoLeg * 0.52f, 0f), new Vector3(0f, -c.LoLeg + 0.005f, 0f), c.LegR * 0.7f, c.LegR * 0.6f, 8, 1, boot);
                Band(b, new Vector3(0f, -c.LoLeg * 0.52f, 0f), c.LegR * 0.71f, 0.009f * w + 0.002f, 0.016f * w + 0.004f, 8, cuff, Vector2.one);
            }
            else if (!c.Female && !c.Child)
            {
                // linen leg wraps
                int wrap = b.Col(Color.Lerp(c.Linen, c.Pants, 0.3f), FabricSmooth);
                for (int i = 0; i < 2; i++)
                {
                    float y = -c.LoLeg * (0.66f + i * 0.14f);
                    float rr = Mathf.Lerp(c.LegR * 0.76f, c.LegR * 0.48f, -y / c.LoLeg);
                    Band(b, new Vector3(0f, y, 0f), rr, 0.005f * w + 0.002f, 0.01f * w + 0.003f, 8, wrap, Vector2.one);
                }
            }
            Put(r, b.BuildSmooth("LowerLeg", Weld, Crease), "LowerLegMesh", r.Joints[CharacterRig.JLowerLegL + l]);

            // shoe: flat-soled, wider at the toes
            b = new MeshBuilder();
            int shoe = b.Col(c.Boots ? c.Leather : c.LeatherDark, LeatherSmooth), sole = b.Col(c.Sole, 0.15f);
            float ah = c.AnkleH;
            Vector3 fc = new Vector3(0f, -ah * 0.48f, c.FootLen * 0.26f);
            Vector3 fr = new Vector3(c.FootW, ah * 0.62f, c.FootLen * 0.52f);
            b.Ellipsoid(fc, fr, 5, 8, shoe, d =>
            {
                Vector3 p = Vector3.Scale(d, fr);
                p.y = Mathf.Max(p.y, -fr.y * 0.7f);
                p.x *= 0.82f + 0.18f * Mathf.Clamp01(d.z + 0.5f);
                return p;
            });
            b.Ellipsoid(new Vector3(0f, -ah * 0.86f, c.FootLen * 0.26f), new Vector3(c.FootW * 1.04f, ah * 0.16f, c.FootLen * 0.535f), 3, 8, sole, d =>
            {
                Vector3 p = new Vector3(d.x * c.FootW * 1.04f, d.y * ah * 0.16f, d.z * c.FootLen * 0.535f);
                p.x *= 0.82f + 0.18f * Mathf.Clamp01(d.z + 0.5f);
                return p;
            });
            Put(r, b.BuildSmooth("Shoe", Weld, Crease), "ShoeMesh", r.Joints[CharacterRig.JFootL + l]);
        }

        // ---------------------------------------------------------------- tool props (shared, cached)

        static AssetMesh _axe, _hammer, _rod, _line;
        static AssetMesh _shovel, _pick;

        /// <summary>Stage 17: spade along local -Y from the grip (long handle with a T grip, iron blade at the end).</summary>
        public static AssetMesh ShovelProp()
        {
            if (_shovel != null && _shovel.Mesh != null) return _shovel;
            var b = new MeshBuilder();
            int wood = b.Col(Wood, 0.2f), iron = b.Col(Iron, 0.55f), edge = b.Col(Edge, 0.8f);
            b.Beam(new Vector3(0f, 0.32f, 0f), new Vector3(0f, -0.62f, 0f), 0.015f, 6, wood);
            b.Box(new Vector3(0f, 0.33f, 0f), new Vector3(0.11f, 0.024f, 0.024f), wood);
            b.Box(new Vector3(0f, -0.72f, 0f), new Vector3(0.16f, 0.2f, 0.012f), iron);
            b.Box(new Vector3(0f, -0.83f, 0f), new Vector3(0.15f, 0.025f, 0.01f), edge);
            _shovel = b.Build("Shovel");
            return _shovel;
        }

        /// <summary>Stage 17 + 81: authentic curved forged iron pickaxe along local -Y from the grip, curved head arcing downward across local Z.</summary>
        public static AssetMesh PickProp()
        {
            if (_pick != null && _pick.Mesh != null) return _pick;
            var b = new MeshBuilder();
            int wood = b.Col(WoodDark, 0.18f), iron = b.Col(Iron, 0.52f), edge = b.Col(Edge, 0.80f);
            // Smooth wooden handle with slightly thicker grip near head
            b.Beam(new Vector3(0f, 0.08f, 0f), new Vector3(0f, -0.52f, 0f), 0.016f, 7, wood);
            // Forged iron socket collar around the handle top
            b.Box(new Vector3(0f, -0.49f, 0f), new Vector3(0.044f, 0.068f, 0.056f), iron);
            // Front curved pointed pick spike (-Z swing side, curving gracefully back toward handle)
            b.Beam(new Vector3(0f, -0.49f, -0.02f), new Vector3(0f, -0.48f, -0.11f), 0.019f, 6, iron);
            b.Beam(new Vector3(0f, -0.48f, -0.11f), new Vector3(0f, -0.44f, -0.19f), 0.014f, 6, iron);
            b.Beam(new Vector3(0f, -0.44f, -0.19f), new Vector3(0f, -0.38f, -0.25f), 0.008f, 5, edge);
            // Rear curved chisel/adze blade (+Z side, curving gently downward)
            b.Beam(new Vector3(0f, -0.49f, 0.02f), new Vector3(0f, -0.48f, 0.10f), 0.019f, 6, iron);
            b.Beam(new Vector3(0f, -0.48f, 0.10f), new Vector3(0f, -0.44f, 0.17f), 0.016f, 6, iron);
            b.Box(new Vector3(0f, -0.42f, 0.19f), new Vector3(0.036f, 0.016f, 0.045f), edge);
            _pick = b.Build("Pickaxe");
            return _pick;
        }
        static readonly Color Wood = new Color(0.55f, 0.38f, 0.22f), WoodDark = new Color(0.42f, 0.28f, 0.16f);
        static readonly Color Iron = new Color(0.62f, 0.65f, 0.70f), Edge = new Color(0.90f, 0.92f, 0.96f);   // Stage 25 (v4): brighter

        /// <summary>Axe along local -Y from the grip; the blade faces local -Z (the swing direction of a raised arm).</summary>
        public static AssetMesh AxeProp()
        {
            if (_axe != null && _axe.Mesh != null) return _axe;
            var b = new MeshBuilder();
            int wood = b.Col(Wood, 0.2f), iron = b.Col(Iron, 0.6f), edge = b.Col(Edge, 0.8f);
            b.Beam(new Vector3(0f, 0.05f, 0f), new Vector3(0f, -0.56f, 0f), 0.016f, 6, wood);
            b.Box(new Vector3(0f, -0.51f, -0.035f), new Vector3(0.024f, 0.065f, 0.075f), iron);
            b.Box(new Vector3(0f, -0.51f, -0.082f), new Vector3(0.012f, 0.11f, 0.03f), edge);
            b.Box(new Vector3(0f, -0.51f, 0.024f), new Vector3(0.03f, 0.045f, 0.032f), iron);
            _axe = b.Build("Axe");
            return _axe;
        }

        /// <summary>Hammer along local -Y from the grip, striking faces along local Z.</summary>
        public static AssetMesh HammerProp()
        {
            if (_hammer != null && _hammer.Mesh != null) return _hammer;
            var b = new MeshBuilder();
            int wood = b.Col(Wood, 0.2f), iron = b.Col(Iron, 0.55f);
            b.Beam(new Vector3(0f, 0.04f, 0f), new Vector3(0f, -0.3f, 0f), 0.013f, 6, wood);
            b.Box(new Vector3(0f, -0.29f, -0.01f), new Vector3(0.042f, 0.046f, 0.12f), iron);
            _hammer = b.Build("Hammer");
            return _hammer;
        }

        /// <summary>Fishing rod along local -Y (1.75 long) with a cork grip.</summary>
        public static AssetMesh RodProp()
        {
            if (_rod != null && _rod.Mesh != null) return _rod;
            var b = new MeshBuilder();
            int wood = b.Col(WoodDark, 0.25f), grip = b.Col(new Color(0.70f, 0.55f, 0.36f), 0.1f);
            b.Capsule(new Vector3(0f, 0.12f, 0f), new Vector3(0f, -1.75f, 0f), 0.013f, 0.004f, 5, 1, wood);
            b.Cylinder(new Vector3(0f, -0.06f, 0f), 0.019f, 0.017f, 0.2f, 6, grip);
            _rod = b.Build("FishingRod");
            return _rod;
        }

        /// <summary>Fishing line hanging along local -Y with a bobber.</summary>
        public static AssetMesh LineProp()
        {
            if (_line != null && _line.Mesh != null) return _line;
            var b = new MeshBuilder();
            int line = b.Col(new Color(0.9f, 0.9f, 0.85f), 0.3f), red = b.Col(new Color(0.85f, 0.18f, 0.15f), 0.5f), white = b.Col(new Color(0.95f, 0.95f, 0.92f), 0.5f);
            b.Beam(Vector3.zero, new Vector3(0f, -1.85f, 0f), 0.004f, 3, line);
            b.Blob(new Vector3(0f, -1.85f, 0f), new Vector3(0.028f, 0.03f, 0.028f), 1, 0f, 3, red, white, 0.5f);
            _line = b.Build("FishingLine");
            return _line;
        }

        static AssetMesh _spear, _club, _staff, _stick, _scroll;

        /// <summary>Spear across the fist along local Z: butt at z = -0.75, stone tip at z = +1.1 (points forward while the arm hangs).</summary>
        public static AssetMesh SpearProp()
        {
            if (_spear != null && _spear.Mesh != null) return _spear;
            var b = new MeshBuilder();
            int wood = b.Col(Wood, 0.2f), stone = b.Col(new Color(0.36f, 0.35f, 0.37f), 0.45f), cord = b.Col(new Color(0.62f, 0.52f, 0.36f), 0.1f);
            b.Beam(new Vector3(0f, 0f, -0.75f), new Vector3(0f, 0f, 0.96f), 0.014f, 6, wood);
            b.Cylinder(new Vector3(0f, 0f, 0.9f), 0.019f, 0.019f, 0.06f, 6, cord);
            b.Octa(new Vector3(0f, 0f, 1.0f), 0.035f, stone);
            b.SetTRS(new Vector3(0f, 0f, 1.04f), Quaternion.identity, new Vector3(0.7f, 0.35f, 2.2f));
            b.Octa(Vector3.zero, 0.04f, stone);
            b.ResetTransform();
            _spear = b.Build("Spear");
            return _spear;
        }

        /// <summary>Knobbed wooden club along local -Y from the grip (swings like the hammer).</summary>
        public static AssetMesh ClubProp()
        {
            if (_club != null && _club.Mesh != null) return _club;
            var b = new MeshBuilder();
            int wood = b.Col(WoodDark, 0.2f), knot = b.Col(Wood, 0.15f);
            b.Capsule(new Vector3(0f, 0.05f, 0f), new Vector3(0f, -0.5f, 0f), 0.017f, 0.04f, 6, 1, wood);
            b.Ellipsoid(new Vector3(0f, -0.5f, 0f), new Vector3(0.055f, 0.08f, 0.055f), 3, 6, wood);
            for (int i = 0; i < 4; i++)
                b.Octa(new Vector3(Mathf.Cos(i * 1.57f) * 0.05f, -0.46f - i * 0.025f, Mathf.Sin(i * 1.57f) * 0.05f), 0.018f, knot);
            _club = b.Build("Club");
            return _club;
        }

        /// <summary>Shepherd's crook along local Y: foot at y = -1.0, hook above the grip at y = +0.75 (spawned tilted so it stands upright).</summary>
        public static AssetMesh StaffProp()
        {
            if (_staff != null && _staff.Mesh != null) return _staff;
            var b = new MeshBuilder();
            int wood = b.Col(Wood, 0.2f);
            b.Beam(new Vector3(0f, -1.0f, 0f), new Vector3(0f, 0.75f, 0f), 0.015f, 6, wood);
            Vector3 prev = new Vector3(0f, 0.75f, 0f);
            for (int i = 1; i <= 6; i++)
            {
                float a = i / 6f * Mathf.PI * 1.15f;
                var p = new Vector3(0f, 0.75f + Mathf.Sin(a) * 0.09f, 0.09f - Mathf.Cos(a) * 0.09f);
                b.Beam(prev, p, 0.014f, 5, wood);
                prev = p;
            }
            _staff = b.Build("ShepherdStaff");
            return _staff;
        }

        /// <summary>Walking stick along local -Y from the grip (knob at y = +0.06, tip at y = -0.9).</summary>
        public static AssetMesh StickProp()
        {
            if (_stick != null && _stick.Mesh != null) return _stick;
            var b = new MeshBuilder();
            int wood = b.Col(WoodDark, 0.25f);
            b.Capsule(new Vector3(0f, 0.04f, 0f), new Vector3(0f, -0.9f, 0f), 0.016f, 0.012f, 6, 1, wood);
            b.Ellipsoid(new Vector3(0f, 0.06f, 0f), new Vector3(0.026f, 0.024f, 0.03f), 3, 6, wood);
            _stick = b.Build("WalkingStick");
            return _stick;
        }

        /// <summary>Open scroll held at the right roller: the sheet spans toward local -X in the X-Y plane, written side facing +Z.</summary>
        public static AssetMesh ScrollProp()
        {
            if (_scroll != null && _scroll.Mesh != null) return _scroll;
            var b = new MeshBuilder();
            int paper = b.Col(new Color(0.90f, 0.84f, 0.68f), 0.1f), ink = b.Col(new Color(0.22f, 0.16f, 0.12f), 0.05f), wood = b.Col(WoodDark, 0.2f);
            b.Box(new Vector3(-0.15f, -0.1f, 0f), new Vector3(0.28f, 0.2f, 0.004f), paper);
            for (int i = 0; i < 4; i++) b.Box(new Vector3(-0.15f, -0.04f - i * 0.04f, 0.0035f), new Vector3(0.2f - (i & 1) * 0.05f, 0.008f, 0.002f), ink);
            b.Beam(new Vector3(0f, 0.02f, 0f), new Vector3(0f, -0.22f, 0f), 0.013f, 6, wood);
            b.Beam(new Vector3(-0.3f, 0.02f, 0f), new Vector3(-0.3f, -0.22f, 0f), 0.013f, 6, wood);
            _scroll = b.Build("Scroll");
            return _scroll;
        }

        // ---------- Stage 25: metal weapons ----------

        static readonly Color Bronze = new Color(0.86f, 0.62f, 0.28f), BronzeEdge = new Color(1f, 0.83f, 0.5f);   // Stage 25 (v4): brighter
        static readonly Color GripLeather = new Color(0.36f, 0.22f, 0.13f);
        static AssetMesh _bronzeSpear, _ironSpear, _shortSword, _ironSword, _shield;

        /// <summary>Stage 25: spear like <see cref="SpearProp"/> (local Z, butt -0.75) with a socketed leaf-shaped metal head.</summary>
        public static AssetMesh MetalSpearProp(bool iron)
        {
            if (iron && _ironSpear != null && _ironSpear.Mesh != null) return _ironSpear;
            if (!iron && _bronzeSpear != null && _bronzeSpear.Mesh != null) return _bronzeSpear;
            var b = new MeshBuilder();
            int wood = b.Col(Wood, 0.2f), metal = iron ? b.Col(Iron, 0.6f) : b.Col(Bronze, 0.6f), edge = iron ? b.Col(Edge, 0.8f) : b.Col(BronzeEdge, 0.75f);
            b.Beam(new Vector3(0f, 0f, -0.75f), new Vector3(0f, 0f, 0.96f), 0.014f, 6, wood);
            b.Beam(new Vector3(0f, 0f, 0.9f), new Vector3(0f, 0f, 1.0f), 0.019f, 6, metal);   // socket
            b.SetTRS(new Vector3(0f, 0f, 1.08f), Quaternion.identity, new Vector3(0.9f, 0.22f, 2.6f));
            b.Octa(Vector3.zero, 0.045f, edge);
            b.ResetTransform();
            b.Beam(new Vector3(0f, 0f, 1.0f), new Vector3(0f, 0f, 1.17f), 0.006f, 4, metal);    // midrib
            var m = b.Build(iron ? "IronSpear" : "BronzeSpear");
            if (iron) _ironSpear = m; else _bronzeSpear = m;
            return m;
        }

        /// <summary>Stage 25: bronze short sword along local -Y from the grip: leaf blade (0.38) with its edges along local Z, small guard.</summary>
        public static AssetMesh ShortSwordProp()
        {
            if (_shortSword != null && _shortSword.Mesh != null) return _shortSword;
            var b = new MeshBuilder();
            // Stage 25 (v4): bigger and brighter so it reads as a bronze sword, not a stick, from the game camera
            int grip = b.Col(GripLeather, 0.1f), metal = b.Col(Bronze, 0.75f, 0.08f), edge = b.Col(BronzeEdge, 0.9f, 0.18f);
            b.Beam(new Vector3(0f, 0.07f, 0f), new Vector3(0f, -0.07f, 0f), 0.02f, 6, grip);
            b.Octa(new Vector3(0f, 0.09f, 0f), 0.032f, metal);                                   // pommel
            b.Box(new Vector3(0f, -0.08f, 0f), new Vector3(0.036f, 0.032f, 0.15f), metal);       // guard
            b.Box(new Vector3(0f, -0.36f, 0f), new Vector3(0.016f, 0.52f, 0.085f), edge);       // leaf blade
            b.Box(new Vector3(0f, -0.34f, 0f), new Vector3(0.024f, 0.46f, 0.022f), metal);      // midrib
            b.SetTRS(new Vector3(0f, -0.64f, 0f), Quaternion.identity, new Vector3(0.3f, 2.0f, 1.7f));
            b.Octa(Vector3.zero, 0.045f, edge);                                                   // point
            b.ResetTransform();
            _shortSword = b.Build("ShortSword");
            return _shortSword;
        }

        /// <summary>Stage 25: iron sword along local -Y from the grip: long straight blade (0.62), edges along local Z, crossguard and pommel.</summary>
        public static AssetMesh IronSwordProp()
        {
            if (_ironSword != null && _ironSword.Mesh != null) return _ironSword;
            var b = new MeshBuilder();
            // Stage 25 (v4): a long bright steel blade (the old one was thin and had a brown fuller: it looked wooden)
            int grip = b.Col(GripLeather, 0.1f), iron = b.Col(Iron, 0.75f, 0.05f), edge = b.Col(Edge, 0.95f, 0.22f), steel = b.Col(new Color(Iron.r * 0.8f, Iron.g * 0.8f, Iron.b * 0.8f), 0.8f, 0.02f);
            b.Beam(new Vector3(0f, 0.1f, 0f), new Vector3(0f, -0.07f, 0f), 0.019f, 6, grip);
            b.Octa(new Vector3(0f, 0.12f, 0f), 0.034f, iron);                                     // pommel
            b.Box(new Vector3(0f, -0.085f, 0f), new Vector3(0.036f, 0.036f, 0.27f), iron);         // crossguard
            b.Octa(new Vector3(0f, -0.085f, 0.135f), 0.024f, iron);
            b.Octa(new Vector3(0f, -0.085f, -0.135f), 0.024f, iron);
            b.Box(new Vector3(0f, -0.48f, 0f), new Vector3(0.016f, 0.76f, 0.075f), edge);         // blade
            b.Box(new Vector3(0f, -0.44f, 0f), new Vector3(0.02f, 0.62f, 0.018f), steel);         // fuller
            b.SetTRS(new Vector3(0f, -0.88f, 0f), Quaternion.identity, new Vector3(0.28f, 1.8f, 1.55f));
            b.Octa(Vector3.zero, 0.04f, edge);                                                    // point
            b.ResetTransform();
            _ironSword = b.Build("IronSword");
            return _ironSword;
        }

        /// <summary>Stage 25: round wooden shield with an iron rim and boss; disc along local Y (spawned rotated so it faces out of the left hand).</summary>
        public static AssetMesh ShieldProp()
        {
            if (_shield != null && _shield.Mesh != null) return _shield;
            var b = new MeshBuilder();
            int wood = b.Col(Wood, 0.15f), plank = b.Col(WoodDark, 0.15f), iron = b.Col(Iron, 0.55f);
            b.Cylinder(new Vector3(0f, 0f, 0f), 0.23f, 0.23f, 0.025f, 14, wood, plank, 0f, null, plank);
            b.Cylinder(new Vector3(0f, -0.003f, 0f), 0.245f, 0.245f, 0.022f, 14, iron);          // rim
            b.Ellipsoid(new Vector3(0f, 0.03f, 0f), new Vector3(0.06f, 0.035f, 0.06f), 3, 8, iron); // boss
            _shield = b.Build("RoundShield");
            return _shield;
        }

        static AssetMesh _herbs34;

        /// <summary>Stage 34: a bundle of herbs and flowers tied with twine, hanging down along -Y from the grip.</summary>
        public static AssetMesh HerbBundleProp34()
        {
            if (_herbs34 != null && _herbs34.Mesh != null) return _herbs34;
            var b = new MeshBuilder();
            int stem = b.Col(new Color(0.35f, 0.55f, 0.22f)), leaf = b.Col(new Color(0.30f, 0.62f, 0.25f));
            int flower = b.Col(new Color(0.85f, 0.75f, 0.30f)), twine = b.Col(new Color(0.80f, 0.70f, 0.50f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.2566f;
                Vector3 tip = new Vector3(Mathf.Cos(a) * 0.045f, -0.26f, Mathf.Sin(a) * 0.045f);
                b.Beam(Vector3.zero, tip, 0.006f, 3, stem);
                b.Ellipsoid(tip, new Vector3(0.03f, 0.05f, 0.03f), 2, 5, i % 2 == 0 ? leaf : flower);
            }
            b.Cylinder(new Vector3(0f, -0.07f, 0f), 0.02f, 0.02f, 0.03f, 6, twine);
            _herbs34 = b.Build("HerbBundle34");
            return _herbs34;
        }

        static void BuildProps(CharacterRig r, Ctx c)
        {
            var hand = r.Joints[CharacterRig.JHandR];
            float hk = c.HandLen / 0.178f;
            Vector3 grip = new Vector3(-0.004f, -0.07f, 0.004f) * hk;
            r.Axe = AxeProp().Spawn("Axe", hand, grip, Quaternion.Euler(-25f, 0f, 0f), Vector3.one);
            r.Hammer = HammerProp().Spawn("Hammer", hand, grip, Quaternion.Euler(-15f, 0f, 0f), Vector3.one);
            r.Rod = RodProp().Spawn("FishingRod", hand, grip, Quaternion.FromToRotation(Vector3.down, new Vector3(0f, -0.82f, 0.57f)), Vector3.one);
            r.RodLine = LineProp().Spawn("FishingLine", r.Rod.transform, new Vector3(0f, -1.75f, 0f), Quaternion.identity, Vector3.one, false).transform;
            r.Axe.SetActive(false);
            r.Hammer.SetActive(false);
            r.Rod.SetActive(false);
            r.Spear = SpearProp().Spawn("Spear", hand, grip, Quaternion.identity, Vector3.one);
            r.Club = ClubProp().Spawn("Club", hand, grip, Quaternion.Euler(-20f, 0f, 0f), Vector3.one);
            r.Staff = StaffProp().Spawn("ShepherdStaff", hand, grip, Quaternion.Euler(55f, 0f, 0f), Vector3.one);
            r.Stick = StickProp().Spawn("WalkingStick", hand, grip, Quaternion.Euler(30f, 0f, 0f), Vector3.one);
            r.Scroll = ScrollProp().Spawn("Scroll", hand, grip + new Vector3(0f, -0.02f, 0.02f) * hk, Quaternion.identity, Vector3.one, false);
            r.Spear.SetActive(false);
            r.Club.SetActive(false);
            r.Staff.SetActive(false);
            r.Stick.SetActive(false);
            r.Scroll.SetActive(false);
            r.Shovel = ShovelProp().Spawn("Shovel", hand, grip, Quaternion.Euler(-35f, 0f, 0f), Vector3.one);
            r.Pick = PickProp().Spawn("Pickaxe", hand, grip, Quaternion.Euler(-25f, 0f, 0f), Vector3.one);
            r.Shovel.SetActive(false);
            r.Pick.SetActive(false);
            r.Herbs34 = HerbBundleProp34().Spawn("HerbBundle", hand, grip, Quaternion.Euler(-20f, 0f, 0f), Vector3.one, false);   // Stage 34
            r.RodCarry34 = RodProp().Spawn("RodCarried", hand, grip, Quaternion.Euler(-150f, 0f, 0f), Vector3.one);
            r.Herbs34.SetActive(false);
            r.RodCarry34.SetActive(false);
            // Stage 25: metal weapons (spears like the stone spear, swords like the club) and a shield on the left hand
            r.BronzeSpear = MetalSpearProp(false).Spawn("BronzeSpear", hand, grip, Quaternion.identity, Vector3.one);
            r.IronSpear = MetalSpearProp(true).Spawn("IronSpear", hand, grip, Quaternion.identity, Vector3.one);
            r.ShortSword = ShortSwordProp().Spawn("ShortSword", hand, grip, Quaternion.Euler(-15f, 0f, 0f), Vector3.one);
            r.IronSword = IronSwordProp().Spawn("IronSword", hand, grip, Quaternion.Euler(-15f, 0f, 0f), Vector3.one);
            var handL = r.Joints[CharacterRig.JHandL];
            r.Shield = ShieldProp().Spawn("RoundShield", handL, new Vector3(-0.035f, -0.06f, 0.01f) * hk, Quaternion.Euler(0f, 0f, 90f), Vector3.one);
            r.BronzeSpear.SetActive(false);
            r.IronSpear.SetActive(false);
            r.ShortSword.SetActive(false);
            r.IronSword.SetActive(false);
            r.Shield.SetActive(false);

            // Stage 41: Fishing Net, Warrior Battle Armor (forged in workshops/smithies) & Ruling Family Crown
            r.FishingNet41 = AssetLibrary.FishingNet41().Spawn("FishingNet41", hand, grip, Quaternion.Euler(-20f, 0f, 0f), Vector3.one);
            r.FishingNet41.SetActive(false);

            // Stage 46: Era Construction Tools (masonry trowel, steel wrench, modern power tool & hard hat)
            r.Trowel46 = TrowelProp46().Spawn("Trowel46", hand, grip, Quaternion.Euler(12f, 0f, 0f), Vector3.one);
            r.Wrench46 = WrenchProp46().Spawn("Wrench46", hand, grip, Quaternion.Euler(8f, 0f, 0f), Vector3.one);
            r.ModernTool46 = ModernToolProp46().Spawn("ModernTool46", hand, grip, Quaternion.Euler(0f, 0f, 0f), Vector3.one);
            r.Trowel46.SetActive(false);
            r.Wrench46.SetActive(false);
            r.ModernTool46.SetActive(false);

            // Stage 68 + 69: era night-lighting props in raised left hand (-90 deg X arm pose -> +90 deg X prop = upright/forward in world space!)
            Vector3 gripL = new Vector3(0.0f, -0.055f, 0.015f) * hk;
            r.NightTorch68 = TorchProp68().Spawn("NightTorch68", handL, gripL, Quaternion.Euler(80f, 0f, 0f), Vector3.one);
            r.NightLamp68 = LampProp68().Spawn("NightLamp68", handL, gripL, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            r.NightFlashlight68 = FlashlightProp68().Spawn("NightFlashlight68", handL, gripL, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            r.NightTorch68.SetActive(false);
            r.NightLamp68.SetActive(false);
            r.NightFlashlight68.SetActive(false);

            var headJ = r.Joints[CharacterRig.JHead];
            var chestJ = r.Joints[CharacterRig.JChest];
            float headS = c.HeadS;
            r.HardHat46 = HardHatProp46().Spawn("HardHat46", headJ, c.SkullC + new Vector3(0f, c.SkullR.y * 0.42f, 0f), Quaternion.identity, Vector3.one * headS);
            r.HardHat46.SetActive(false);
            r.ArmorHelmet41 = ArmorHelmetProp41().Spawn("ArmorHelmet41", headJ, c.SkullC, Quaternion.identity, Vector3.one * headS);
            r.ArmorChest41 = ArmorChestProp41().Spawn("ArmorChest41", chestJ, new Vector3(0f, c.NeckLocal * 0.45f, 0f), Quaternion.identity, new Vector3(c.ChestR / 0.16f, c.T / 0.45f, c.ChestR / 0.16f));
            r.ArmorCape41 = ArmorCapeProp41().Spawn("ArmorCape41", chestJ, new Vector3(0f, c.NeckLocal * 0.85f, -c.ChestR * 0.72f), Quaternion.identity, Vector3.one * (c.H / 1.75f));
            r.ArmorHelmet41.SetActive(false);
            r.ArmorChest41.SetActive(false);
            r.ArmorCape41.SetActive(false);

            // Stage 42: Proportional golden crown ONLY for official Monarch (and smaller diadem for Consort)
            // Attached directly to headJ so it follows all head animations, rotations, and proportions cleanly.
            int royalTitle = c.D.RoyalTitle42;
            bool showMonarchCrown = royalTitle == (int)VillageLife.Settlements.RoyalStatus42.Monarch;
            bool showConsortCrown = royalTitle == (int)VillageLife.Settlements.RoyalStatus42.Consort;
            if ((showMonarchCrown || showConsortCrown) && !c.Child)
            {
                float crownScale = headS * (showMonarchCrown ? 1.0f : 0.82f);
                Vector3 crownPos = c.SkullC + new Vector3(0f, c.SkullR.y * 0.86f, -0.008f * headS);
                r.Crown41 = CrownProp41().Spawn("Crown41", headJ, crownPos, Quaternion.Euler(-7f, 0f, 0f), Vector3.one * crownScale);
            }
        }

        static AssetMesh _armorHelmet41, _armorChest41, _armorCape41, _crown41;
        static AssetMesh _trowel46, _wrench46, _modernTool46, _hardHat46;
        static AssetMesh _torch68, _lamp68, _flashlight68;

        /// <summary>Stage 68 (report 230204): wooden torch with wrapped cloth head and bright glowing fire flame.</summary>
        static AssetMesh TorchProp68()
        {
            if (_torch68 != null && _torch68.Mesh != null) return _torch68;
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(WoodDark, 0.2f);
            int wrap = b.Col(new Color(0.28f, 0.22f, 0.16f), 0.1f);
            int flameOuter = b.Col(new Color(1f, 0.45f, 0.08f), 0f, 3.6f);
            int flameCore = b.Col(new Color(1f, 0.90f, 0.45f), 0f, 4.8f);
            b.Beam(new Vector3(0f, -0.10f, 0f), new Vector3(0f, 0.28f, 0f), 0.016f, 6, wood);
            b.Cylinder(new Vector3(0f, 0.25f, 0f), 0.028f, 0.036f, 0.09f, 7, wrap);
            b.Cylinder(new Vector3(0f, 0.34f, 0f), 0.044f, 0.005f, 0.18f, 6, flameOuter);
            b.Cylinder(new Vector3(0f, 0.34f, 0f), 0.026f, 0.004f, 0.12f, 6, flameCore);
            _torch68 = b.Build("NightTorch68");
            return _torch68;
        }

        /// <summary>Stage 68 (report 230204): handheld brass-and-glass oil lantern hanging from the left hand with warm golden glow.</summary>
        static AssetMesh LampProp68()
        {
            if (_lamp68 != null && _lamp68.Mesh != null) return _lamp68;
            var b = new MeshBuilder { TwoSided = true };
            int brass = b.Col(new Color(0.74f, 0.56f, 0.22f), 0.65f);
            int dark = b.Col(new Color(0.24f, 0.20f, 0.16f), 0.5f);
            int glassGlow = b.Col(new Color(1f, 0.80f, 0.34f), 0.2f, 4.0f);
            // Wire bail handle
            b.Beam(new Vector3(-0.04f, -0.08f, 0f), new Vector3(0f, 0.01f, 0f), 0.006f, 4, dark);
            b.Beam(new Vector3(0.04f, -0.08f, 0f), new Vector3(0f, 0.01f, 0f), 0.006f, 4, dark);
            // Top cap, chimney, glowing glass globe, bottom fuel reservoir & guard struts
            b.Cylinder(new Vector3(0f, -0.10f, 0f), 0.058f, 0.025f, 0.045f, 8, brass);
            b.Cylinder(new Vector3(0f, -0.22f, 0f), 0.046f, 0.046f, 0.12f, 8, glassGlow);
            b.Cylinder(new Vector3(0f, -0.27f, 0f), 0.062f, 0.055f, 0.05f, 8, brass);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                b.Beam(new Vector3(Mathf.Cos(a) * 0.052f, -0.10f, Mathf.Sin(a) * 0.052f),
                       new Vector3(Mathf.Cos(a) * 0.052f, -0.24f, Mathf.Sin(a) * 0.052f), 0.005f, 4, dark);
            }
            _lamp68 = b.Build("NightLamp68");
            return _lamp68;
        }

        /// <summary>Stage 68 (report 230204): modern electric flashlight pointing forward with glowing cool-white LED lens.</summary>
        static AssetMesh FlashlightProp68()
        {
            if (_flashlight68 != null && _flashlight68.Mesh != null) return _flashlight68;
            var b = new MeshBuilder { TwoSided = true };
            int body = b.Col(new Color(0.16f, 0.18f, 0.22f), 0.65f);
            int bezel = b.Col(new Color(0.70f, 0.74f, 0.80f), 0.78f);
            int led = b.Col(new Color(0.88f, 0.96f, 1f), 0.1f, 5.5f);
            b.Beam(new Vector3(0f, 0f, -0.08f), new Vector3(0f, 0f, 0.11f), 0.020f, 8, body);
            b.Beam(new Vector3(0f, 0f, 0.11f), new Vector3(0f, 0f, 0.155f), 0.032f, 8, bezel);
            b.Ellipsoid(new Vector3(0f, 0f, 0.158f), new Vector3(0.027f, 0.027f, 0.010f), 3, 8, led);
            _flashlight68 = b.Build("NightFlashlight68");
            return _flashlight68;
        }

        static AssetMesh TrowelProp46()
        {
            if (_trowel46 != null && _trowel46.Mesh != null) return _trowel46;
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(new Color(0.54f, 0.34f, 0.16f));
            int steel = b.Col(new Color(0.76f, 0.80f, 0.85f), 0.72f);
            b.Cylinder(new Vector3(0f, 0f, -0.02f), 0.018f, 0.016f, 0.13f, 6, wood);
            b.Beam(new Vector3(0f, 0.12f, -0.02f), new Vector3(0f, 0.18f, 0.04f), 0.010f, 4, steel);
            b.Box(new Vector3(0f, 0.25f, 0.06f), new Vector3(0.095f, 0.14f, 0.014f), steel);
            _trowel46 = b.Build("Trowel46");
            return _trowel46;
        }

        static AssetMesh WrenchProp46()
        {
            if (_wrench46 != null && _wrench46.Mesh != null) return _wrench46;
            var b = new MeshBuilder { TwoSided = true };
            int steel = b.Col(new Color(0.58f, 0.64f, 0.70f), 0.78f);
            int dark = b.Col(new Color(0.28f, 0.32f, 0.38f), 0.60f);
            b.Box(new Vector3(0f, 0.14f, 0f), new Vector3(0.032f, 0.32f, 0.018f), steel);
            b.Box(new Vector3(0f, 0.31f, 0f), new Vector3(0.085f, 0.065f, 0.024f), dark);
            b.Box(new Vector3(0f, -0.02f, 0f), new Vector3(0.060f, 0.045f, 0.022f), dark);
            _wrench46 = b.Build("Wrench46");
            return _wrench46;
        }

        static AssetMesh ModernToolProp46()
        {
            if (_modernTool46 != null && _modernTool46.Mesh != null) return _modernTool46;
            var b = new MeshBuilder { TwoSided = true };
            int yellow = b.Col(new Color(0.95f, 0.72f, 0.12f), 0.38f);
            int dark = b.Col(new Color(0.18f, 0.20f, 0.24f), 0.45f);
            int steel = b.Col(new Color(0.75f, 0.79f, 0.84f), 0.80f);
            // Stage 68 (report 224520): proper cordless power drill silhouette with forward-pointing chuck & steel bit along +Z
            b.Box(new Vector3(0f, -0.02f, 0f), new Vector3(0.032f, 0.12f, 0.038f), dark);
            b.Box(new Vector3(0f, -0.09f, 0.005f), new Vector3(0.048f, 0.035f, 0.068f), dark);
            b.Box(new Vector3(0f, 0.055f, 0.035f), new Vector3(0.046f, 0.055f, 0.15f), yellow);
            b.Beam(new Vector3(0f, 0.055f, 0.105f), new Vector3(0f, 0.055f, 0.145f), 0.018f, 6, dark);
            b.Beam(new Vector3(0f, 0.055f, 0.145f), new Vector3(0f, 0.055f, 0.235f), 0.007f, 6, steel);
            _modernTool46 = b.Build("ModernTool46");
            return _modernTool46;
        }

        static AssetMesh HardHatProp46()
        {
            if (_hardHat46 != null && _hardHat46.Mesh != null) return _hardHat46;
            var b = new MeshBuilder { TwoSided = true };
            int yellow = b.Col(new Color(0.96f, 0.76f, 0.14f), 0.40f);
            int stripe = b.Col(new Color(0.98f, 0.94f, 0.78f), 0.35f);
            b.Ellipsoid(new Vector3(0f, 0.035f, 0f), new Vector3(0.132f, 0.095f, 0.142f), 5, 10, yellow);
            b.Cylinder(new Vector3(0f, -0.01f, 0.012f), 0.148f, 0.144f, 0.020f, 10, yellow);
            b.Box(new Vector3(0f, 0.095f, 0f), new Vector3(0.028f, 0.032f, 0.18f), stripe);
            _hardHat46 = b.Build("HardHat46");
            return _hardHat46;
        }

        static AssetMesh ArmorHelmetProp41()
        {
            if (_armorHelmet41 != null && _armorHelmet41.Mesh != null) return _armorHelmet41;
            var b = new MeshBuilder();
            int steel = b.Col(new Color(0.66f, 0.71f, 0.78f), 0.72f);
            int dark = b.Col(new Color(0.32f, 0.36f, 0.42f), 0.62f);
            int plume = b.Col(new Color(0.76f, 0.14f, 0.16f));
            int gold = b.Col(new Color(0.92f, 0.76f, 0.24f), 0.68f);
            // Anatomical medieval spangenhelm dome & brow band fitted to skull (no oversized spheres)
            b.Ellipsoid(new Vector3(0f, 0.025f, -0.005f), new Vector3(0.116f, 0.105f, 0.124f), 7, 12, steel);
            b.Cylinder(new Vector3(0f, -0.015f, -0.005f), 0.120f, 0.118f, 0.022f, 12, gold);
            // Cross ribs & nasal guard
            b.Box(new Vector3(0f, 0.055f, -0.005f), new Vector3(0.020f, 0.115f, 0.244f), gold);
            b.Box(new Vector3(0f, -0.028f, 0.118f), new Vector3(0.018f, 0.068f, 0.014f), dark);
            // Cheek guards
            for (int s = -1; s <= 1; s += 2)
                b.Box(new Vector3(s * 0.110f, -0.045f, 0.032f), new Vector3(0.014f, 0.068f, 0.058f), steel);
            // Compact crest plume
            b.Box(new Vector3(0f, 0.135f, -0.020f), new Vector3(0.024f, 0.058f, 0.135f), plume);
            _armorHelmet41 = b.BuildSmooth("ArmorHelmet41", 0.0004f, 55f);
            return _armorHelmet41;
        }

        static AssetMesh ArmorChestProp41()
        {
            if (_armorChest41 != null && _armorChest41.Mesh != null) return _armorChest41;
            var b = new MeshBuilder();
            int steel = b.Col(new Color(0.64f, 0.69f, 0.76f), 0.72f);
            int dark = b.Col(new Color(0.32f, 0.35f, 0.40f), 0.60f);
            int gold = b.Col(new Color(0.90f, 0.74f, 0.24f), 0.65f);
            int leather = b.Col(new Color(0.38f, 0.23f, 0.13f), 0.25f);
            // Fitted contoured steel breastplate & gorget collar
            b.Cylinder(new Vector3(0f, -0.15f, 0f), 0.152f, 0.168f, 0.30f, 12, steel);
            b.Cylinder(new Vector3(0f, 0.13f, 0f), 0.145f, 0.125f, 0.045f, 12, dark);
            // Gold center ridge & waist fauld belt with tassets
            b.Box(new Vector3(0f, 0.0f, 0.158f), new Vector3(0.036f, 0.26f, 0.016f), gold);
            b.Cylinder(new Vector3(0f, -0.17f, 0f), 0.158f, 0.164f, 0.038f, 12, leather);
            for (int s = -1; s <= 1; s += 2)
            {
                // Sleek contoured shoulder pauldrons (no giant Mickey-Mouse spheres!)
                b.SetTRS(new Vector3(s * 0.178f, 0.105f, 0f), Quaternion.Euler(0f, 0f, -s * 24f), Vector3.one);
                b.Box(Vector3.zero, new Vector3(0.088f, 0.042f, 0.128f), steel);
                b.Box(new Vector3(s * 0.022f, -0.026f, 0f), new Vector3(0.072f, 0.032f, 0.114f), dark);
                b.Box(new Vector3(0f, 0.022f, 0f), new Vector3(0.082f, 0.010f, 0.132f), gold);
                b.ResetTransform();
                // Thigh tasset plates
                b.Box(new Vector3(s * 0.082f, -0.22f, 0.132f), new Vector3(0.068f, 0.075f, 0.018f), steel);
            }
            _armorChest41 = b.BuildSmooth("ArmorChest41", 0.0004f, 55f);
            return _armorChest41;
        }

        static AssetMesh ArmorCapeProp41()
        {
            if (_armorCape41 != null && _armorCape41.Mesh != null) return _armorCape41;
            var b = new MeshBuilder { TwoSided = true };
            int cape = b.Col(new Color(0.66f, 0.14f, 0.16f));
            int trim = b.Col(new Color(0.88f, 0.74f, 0.26f), 0.5f);
            b.SetTRS(new Vector3(0f, -0.34f, -0.05f), Quaternion.Euler(10f, 0f, 0f), Vector3.one);
            b.Box(Vector3.zero, new Vector3(0.36f, 0.72f, 0.03f), cape);
            b.Box(new Vector3(0f, -0.35f, 0f), new Vector3(0.37f, 0.05f, 0.035f), trim);
            b.ResetTransform();
            _armorCape41 = b.Build("ArmorCape41");
            return _armorCape41;
        }

        static AssetMesh CrownProp41()
        {
            if (_crown41 != null && _crown41.Mesh != null) return _crown41;
            var b = new MeshBuilder();
            int gold = b.Col(new Color(0.95f, 0.78f, 0.22f), 0.72f);
            int goldDark = b.Col(new Color(0.78f, 0.58f, 0.14f), 0.65f);
            int ruby = b.Col(new Color(0.88f, 0.14f, 0.20f), 0.8f);
            // Compact, refined royal circlet sized directly in head-unit meters (fits SkullR ~ 0.104..0.114)
            b.Cylinder(Vector3.zero, 0.086f, 0.092f, 0.024f, 12, gold, goldDark);
            for (int k = 0; k < 5; k++)
            {
                float a = k * Mathf.PI * 2f / 5f;
                float h = k == 0 ? 0.032f : 0.024f;
                b.Cylinder(new Vector3(Mathf.Sin(a) * 0.086f, 0.022f, Mathf.Cos(a) * 0.086f), 0.013f, 0.003f, h, 4, gold);
            }
            b.Octa(new Vector3(0f, 0.014f, 0.093f), 0.010f, ruby);
            _crown41 = b.Build("Crown41");
            return _crown41;
        }
    }
}
