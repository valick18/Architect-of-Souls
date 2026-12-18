using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 41 procedural 3D models: Coop (Курник), Castle (Замок), Manor (Садиба, Hut Level 4),
    /// Watchtower Guard (Вартовий на вежі), and Fishing Net (Рибальська сітка).
    /// </summary>
    public static partial class AssetLibrary
    {
        static AssetMesh _coop41, _castle41, _guard41, _fishingNet41;
        static readonly AssetMesh[] _manor41 = new AssetMesh[4];

        // ------------------------------------------------------------------ 1. Coop (Курник)
        public static AssetMesh Coop41()
        {
            if (_coop41 != null && _coop41.Mesh != null) return _coop41;
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(new Color(0.58f, 0.42f, 0.25f));
            int woodDark = b.Col(new Color(0.40f, 0.28f, 0.16f));
            int plank = b.Col(new Color(0.68f, 0.52f, 0.32f));
            int roof = b.Col(new Color(0.66f, 0.28f, 0.16f));
            int straw = b.Col(new Color(0.86f, 0.74f, 0.36f));
            int dark = b.Col(new Color(0.14f, 0.11f, 0.09f));
            int post = b.Col(new Color(0.46f, 0.34f, 0.20f));

            // 4 stilts raising the coop house off the ground
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Box(new Vector3(sx * 0.72f, 0.35f, -0.45f + sz * 0.58f), new Vector3(0.12f, 0.70f, 0.12f), woodDark);

            // Coop cabin body
            b.Box(new Vector3(0f, 1.15f, -0.45f), new Vector3(1.65f, 1.05f, 1.35f), wood, plank);
            // Side nesting box with sloped lid
            b.Box(new Vector3(1.02f, 0.92f, -0.45f), new Vector3(0.44f, 0.50f, 0.95f), plank, roof);
            // Small arched chicken doorway + dark interior
            b.Box(new Vector3(0f, 0.92f, 0.23f), new Vector3(0.42f, 0.48f, 0.06f), dark);
            // Sloped chicken ramp ladder with rungs
            b.SetTRS(new Vector3(0f, 0.36f, 0.62f), Quaternion.Euler(34f, 0f, 0f), Vector3.one);
            b.Box(Vector3.zero, new Vector3(0.36f, 0.06f, 1.05f), plank);
            for (int r = -2; r <= 2; r++)
                b.Box(new Vector3(0f, 0.045f, r * 0.18f), new Vector3(0.34f, 0.04f, 0.05f), woodDark);
            b.ResetTransform();

            // Gabled shingled roof
            b.SetTRS(new Vector3(-0.56f, 1.88f, -0.45f), Quaternion.Euler(0f, 0f, 26f), Vector3.one);
            b.Box(Vector3.zero, new Vector3(1.22f, 0.10f, 1.65f), roof);
            b.SetTRS(new Vector3(0.56f, 1.88f, -0.45f), Quaternion.Euler(0f, 0f, -26f), Vector3.one);
            b.Box(Vector3.zero, new Vector3(1.22f, 0.10f, 1.65f), roof);
            b.ResetTransform();
            b.Box(new Vector3(0f, 2.12f, -0.45f), new Vector3(0.14f, 0.12f, 1.68f), woodDark);

            // Cozy fenced chicken run in front with straw & feed trough
            b.Box(new Vector3(0f, 0.04f, 0.95f), new Vector3(1.95f, 0.06f, 1.45f), straw);
            float[] fx = { -1.0f, 0f, 1.0f };
            float[] fz = { 0.25f, 1.65f };
            for (int i = 0; i < fx.Length; i++)
                for (int j = 0; j < fz.Length; j++)
                    if (!(i == 1 && j == 0))
                        b.Box(new Vector3(fx[i], 0.42f, fz[j]), new Vector3(0.09f, 0.84f, 0.09f), post);
            // Fence rails
            b.Box(new Vector3(-1.0f, 0.30f, 0.95f), new Vector3(0.06f, 0.08f, 1.45f), plank);
            b.Box(new Vector3(-1.0f, 0.62f, 0.95f), new Vector3(0.06f, 0.08f, 1.45f), plank);
            b.Box(new Vector3(1.0f, 0.30f, 0.95f), new Vector3(0.06f, 0.08f, 1.45f), plank);
            b.Box(new Vector3(1.0f, 0.62f, 0.95f), new Vector3(0.06f, 0.08f, 1.45f), plank);
            b.Box(new Vector3(0f, 0.30f, 1.65f), new Vector3(2.04f, 0.08f, 0.06f), plank);
            b.Box(new Vector3(0f, 0.62f, 1.65f), new Vector3(2.04f, 0.08f, 0.06f), plank);
            // Feed trough
            b.Box(new Vector3(-0.55f, 0.14f, 1.25f), new Vector3(0.55f, 0.14f, 0.22f), woodDark, straw);

            _coop41 = b.Build("Coop41");
            return _coop41;
        }

        // ------------------------------------------------------------------ 2. Castle (Замок)
        public static AssetMesh Castle41()
        {
            if (_castle41 != null && _castle41.Mesh != null) return _castle41;
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(new Color(0.74f, 0.70f, 0.63f));
            int stoneDark = b.Col(new Color(0.46f, 0.44f, 0.41f));
            int stoneTrim = b.Col(new Color(0.84f, 0.80f, 0.72f));
            int roof = b.Col(new Color(0.18f, 0.30f, 0.52f), 0.24f);
            int roofGold = b.Col(new Color(0.68f, 0.22f, 0.18f), 0.18f);
            int banner = b.Col(new Color(0.80f, 0.14f, 0.16f));
            int gold = b.Col(new Color(0.95f, 0.78f, 0.22f), 0.60f);
            int wood = b.Col(new Color(0.36f, 0.24f, 0.14f));
            int iron = b.Col(new Color(0.18f, 0.19f, 0.22f), 0.45f);
            int glow = b.Col(new Color(1.0f, 0.84f, 0.44f), 0.2f, 1.7f);

            // Grand tiered stone fortress mound & inner bailey courtyard
            b.Box(new Vector3(0f, 0.24f, 0f), new Vector3(8.8f, 0.52f, 8.8f), stoneDark, stone);
            b.Box(new Vector3(0f, 0.92f, -0.45f), new Vector3(5.6f, 0.88f, 5.2f), stoneDark, stoneTrim);

            // Thick outer curtain walls with stone buttresses & crenellations
            b.Box(new Vector3(0f, 1.75f, -3.85f), new Vector3(7.6f, 2.75f, 0.72f), stone, stoneTrim);
            b.Box(new Vector3(-3.85f, 1.75f, 0f), new Vector3(0.72f, 2.75f, 7.6f), stone, stoneTrim);
            b.Box(new Vector3(3.85f, 1.75f, 0f), new Vector3(0.72f, 2.75f, 7.6f), stone, stoneTrim);
            b.Box(new Vector3(-2.35f, 1.75f, 3.85f), new Vector3(2.9f, 2.75f, 0.72f), stone, stoneTrim);
            b.Box(new Vector3(2.35f, 1.75f, 3.85f), new Vector3(2.9f, 2.75f, 0.72f), stone, stoneTrim);

            for (int k = -3; k <= 3; k++)
            {
                b.Box(new Vector3(k * 0.98f, 3.30f, -3.85f), new Vector3(0.46f, 0.44f, 0.76f), stoneTrim);
                b.Box(new Vector3(-3.85f, 3.30f, k * 0.98f), new Vector3(0.76f, 0.44f, 0.46f), stoneTrim);
                b.Box(new Vector3(3.85f, 3.30f, k * 0.98f), new Vector3(0.76f, 0.44f, 0.46f), stoneTrim);
            }

            // 4 tall corner drum towers with sloped stone bases, machicolations, royal blue spires & crimson pennants
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 tc = new Vector3(sx * 3.92f, 0.45f, sz * 3.92f);
                    b.Cylinder(tc, 1.38f, 1.12f, 1.15f, 12, stoneDark);
                    b.Cylinder(tc + Vector3.up * 0.95f, 1.14f, 1.06f, 4.10f, 12, stone, stoneTrim);
                    b.Cylinder(tc + Vector3.up * 4.95f, 1.28f, 1.28f, 0.42f, 12, stoneDark, stoneTrim);
                    b.Box(tc + new Vector3(0f, 3.15f, sz * 1.10f), new Vector3(0.24f, 0.76f, 0.12f), glow);
                    b.Box(tc + new Vector3(sx * 1.10f, 3.15f, 0f), new Vector3(0.12f, 0.76f, 0.24f), glow);
                    b.Cylinder(tc + Vector3.up * 5.34f, 1.38f, 0.0f, 2.55f, 12, roof);
                    b.Cylinder(tc + Vector3.up * 7.85f, 0.05f, 0.03f, 0.75f, 6, gold);
                    b.Box(tc + new Vector3(0.35f, 8.32f, 0f), new Vector3(0.68f, 0.32f, 0.04f), banner);
                }

            // Monumental Twin-Tower Barbican Gatehouse + recessed stone archway + heavy double oak doors + iron portcullis
            b.Box(new Vector3(0f, 2.75f, 3.95f), new Vector3(2.85f, 4.55f, 1.65f), stone, stoneTrim);
            for (int gx = -1; gx <= 1; gx += 2)
            {
                b.Cylinder(new Vector3(gx * 1.42f, 0.45f, 4.25f), 0.62f, 0.56f, 5.2f, 10, stoneTrim);
                b.Cylinder(new Vector3(gx * 1.42f, 5.62f, 4.25f), 0.72f, 0.0f, 1.65f, 10, roof);
            }
            // Stone gatehouse frame & heavy oak double doors cleanly proud of the front wall (z = 4.775)
            b.Box(new Vector3(-0.88f, 1.46f, 4.82f), new Vector3(0.26f, 2.26f, 0.18f), stoneDark);
            b.Box(new Vector3(0.88f, 1.46f, 4.82f), new Vector3(0.26f, 2.26f, 0.18f), stoneDark);
            b.Box(new Vector3(0f, 2.62f, 4.84f), new Vector3(2.06f, 0.30f, 0.22f), stoneDark);
            b.Box(new Vector3(0f, 1.44f, 4.80f), new Vector3(1.56f, 2.12f, 0.12f), wood);
            // Clean iron door bands, center seam & raised portcullis grate
            b.Box(new Vector3(0f, 1.44f, 4.87f), new Vector3(0.05f, 2.10f, 0.04f), iron);
            b.Box(new Vector3(0f, 0.88f, 4.87f), new Vector3(1.54f, 0.09f, 0.04f), iron);
            b.Box(new Vector3(0f, 1.92f, 4.87f), new Vector3(1.54f, 0.09f, 0.04f), iron);
            b.Box(new Vector3(-0.24f, 1.38f, 4.89f), new Vector3(0.11f, 0.11f, 0.05f), gold);
            b.Box(new Vector3(0.24f, 1.38f, 4.89f), new Vector3(0.11f, 0.11f, 0.05f), gold);
            for (int bx = -2; bx <= 2; bx++)
                b.Box(new Vector3(bx * 0.28f, 2.26f, 4.88f), new Vector3(0.05f, 0.56f, 0.05f), iron);
            b.Box(new Vector3(0f, 3.65f, 4.80f), new Vector3(0.95f, 1.38f, 0.06f), banner);
            b.Box(new Vector3(0f, 3.70f, 4.84f), new Vector3(0.42f, 0.48f, 0.04f), gold);

            // Grand Palatial Great Hall + Tall Royal Donjon Spire (distinct asymmetrical fairytale/medieval palace silhouette!)
            b.Box(new Vector3(-0.35f, 3.75f, -0.55f), new Vector3(4.4f, 5.8f, 3.8f), stone, stoneTrim);
            b.Box(new Vector3(-0.35f, 6.72f, -0.55f), new Vector3(4.65f, 0.36f, 4.05f), stoneDark, stoneTrim);
            // Pitched royal-blue slate roof over the Great Hall (matching all tower spires!)
            Vector3 kIn = new Vector3(-0.35f, 7.2f, -0.55f);
            b.Quad(new Vector3(-2.75f, 6.88f, -2.65f), new Vector3(2.05f, 6.88f, -2.65f), new Vector3(2.05f, 8.75f, -0.55f), new Vector3(-2.75f, 8.75f, -0.55f), roof, kIn);
            b.Quad(new Vector3(-2.75f, 6.88f, 1.55f), new Vector3(2.05f, 6.88f, 1.55f), new Vector3(2.05f, 8.75f, -0.55f), new Vector3(-2.75f, 8.75f, -0.55f), roof, kIn);
            b.Tri(new Vector3(-2.55f, 6.90f, -2.45f), new Vector3(-2.55f, 6.90f, 1.35f), new Vector3(-2.55f, 8.70f, -0.55f), stoneTrim, kIn);
            b.Tri(new Vector3(1.85f, 6.90f, -2.45f), new Vector3(1.85f, 6.90f, 1.35f), new Vector3(1.85f, 8.70f, -0.55f), stoneTrim, kIn);

            // Soaring Cylindrical Royal Keep Tower on the right-rear of the Great Hall (so the castle towers majestically!)
            b.Cylinder(new Vector3(1.55f, 1.25f, -1.15f), 1.42f, 1.32f, 8.4f, 14, stoneTrim, stone);
            b.Cylinder(new Vector3(1.55f, 9.55f, -1.15f), 1.54f, 1.54f, 0.45f, 14, stoneDark, gold);
            b.Cylinder(new Vector3(1.55f, 9.95f, -1.15f), 1.62f, 0.0f, 3.25f, 14, roof);
            b.Cylinder(new Vector3(1.55f, 13.15f, -1.15f), 0.08f, 0.03f, 1.35f, 6, gold);
            b.Box(new Vector3(2.15f, 14.05f, -1.15f), new Vector3(1.15f, 0.52f, 0.05f), banner);
            b.Box(new Vector3(2.05f, 14.05f, -1.15f), new Vector3(0.42f, 0.24f, 0.07f), gold);

            // Golden rose window on front of Great Hall (centered cleanly above & between flanking windows — zero overlap!)
            b.SetTRS(new Vector3(-0.35f, 5.55f, 1.40f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            b.Cylinder(new Vector3(0f, -0.04f, 0f), 0.56f, 0.56f, 0.08f, 12, gold);
            b.Cylinder(new Vector3(0f, -0.02f, 0f), 0.42f, 0.42f, 0.09f, 12, glow);
            b.ResetTransform();

            // Warm glowing arched windows with stone frames symmetrically placed on the Great Hall (center x = -0.35f)
            for (int s = -1; s <= 1; s += 2)
            {
                float wx = -0.35f + s * 1.42f;
                b.Box(new Vector3(wx, 4.55f, 1.46f), new Vector3(0.52f, 0.92f, 0.08f), stoneTrim);
                b.Box(new Vector3(wx, 4.55f, 1.50f), new Vector3(0.38f, 0.78f, 0.06f), glow);
                b.Box(new Vector3(wx, 2.65f, 1.46f), new Vector3(0.52f, 0.84f, 0.08f), stoneTrim);
                b.Box(new Vector3(wx, 2.65f, 1.50f), new Vector3(0.38f, 0.70f, 0.06f), glow);
                b.Box(new Vector3(s * 1.82f, 4.6f, -0.35f), new Vector3(0.08f, 0.85f, 0.45f), glow);
                b.Box(new Vector3(wx, 4.6f, -2.18f), new Vector3(0.45f, 0.85f, 0.08f), glow);
            }
            // Gold trim band & arched stone gatehouse portal
            b.Box(new Vector3(0f, 3.55f, 3.62f), new Vector3(2.35f, 0.14f, 0.72f), gold);

            // Stage 51 & Stage 68 (report 221916): Royal cobblestone square with a completely clear central entrance path to the door (0, 1.35f, 4.25f) and twin flanking fountains!
            int cobble = b.Col(new Color(0.62f, 0.59f, 0.54f));
            int cobbleRim = b.Col(new Color(0.48f, 0.46f, 0.43f));
            int water = b.Col(new Color(0.32f, 0.64f, 0.86f), 0.85f, 0.15f);
            b.Cylinder(new Vector3(0f, -1.75f, 5.15f), 2.55f, 2.40f, 1.98f, 16, stoneDark, cobbleRim);
            b.Cylinder(new Vector3(0f, 0.22f, 5.15f), 2.40f, 2.32f, 0.14f, 16, cobbleRim, cobble);
            b.Box(new Vector3(0f, -0.70f, 4.15f), new Vector3(2.15f, 1.96f, 1.15f), stoneDark, cobble);
            // Royal crimson carpet & gold-trimmed central walkway straight to the gatehouse door (center kept 100% open!)
            b.Box(new Vector3(0f, 0.30f, 5.15f), new Vector3(1.18f, 0.04f, 2.35f), gold);
            b.Box(new Vector3(0f, 0.32f, 5.15f), new Vector3(0.98f, 0.04f, 2.32f), banner);
            // Twin flanking royal fountains & lanterns on the left and right sides of the entrance walkway
            for (int side = -1; side <= 1; side += 2)
            {
                float fx = side * 1.48f;
                b.Cylinder(new Vector3(fx, 0.34f, 5.20f), 0.50f, 0.45f, 0.34f, 12, stoneTrim);
                b.Cylinder(new Vector3(fx, 0.56f, 5.20f), 0.39f, 0.39f, 0.07f, 12, water);
                b.Cylinder(new Vector3(fx, 0.58f, 5.20f), 0.10f, 0.07f, 0.58f, 8, stoneTrim);
                b.Cylinder(new Vector3(fx, 1.08f, 5.20f), 0.23f, 0.18f, 0.10f, 10, stoneTrim);
                b.Octa(new Vector3(fx, 1.25f, 5.20f), 0.09f, water);
                b.Cylinder(new Vector3(side * 1.48f, 0.28f, 4.18f), 0.08f, 0.05f, 2.05f, 6, iron);
                b.Box(new Vector3(side * 1.48f, 2.40f, 4.18f), new Vector3(0.24f, 0.30f, 0.24f), glow);
                b.Cylinder(new Vector3(side * 1.48f, 2.57f, 4.18f), 0.20f, 0.04f, 0.18f, 6, iron);
            }

            _castle41 = b.Build("Castle41");
            return _castle41;
        }

        // ------------------------------------------------------------------ 3. Manor (Садиба, Hut Level 4 — Stage 43 refined)
        public static AssetMesh Manor41(int variant)
        {
            variant = Mathf.Abs(variant) % 4;
            if (_manor41[variant] != null && _manor41[variant].Mesh != null) return _manor41[variant];
            var b = new MeshBuilder { TwoSided = true };
            Color[] roofColors =
            {
                new Color(0.64f, 0.24f, 0.16f), // warm terracotta
                new Color(0.24f, 0.34f, 0.48f), // slate blue
                new Color(0.22f, 0.42f, 0.26f), // forest green tile
                new Color(0.48f, 0.24f, 0.22f)  // deep burgundy
            };
            int plinth = b.Col(new Color(0.46f, 0.45f, 0.42f));
            int stone = b.Col(new Color(0.68f, 0.65f, 0.60f));
            int stoneDark = b.Col(new Color(0.54f, 0.52f, 0.48f));
            int plaster = b.Col(new Color(0.92f, 0.89f, 0.81f));
            int timber = b.Col(new Color(0.32f, 0.21f, 0.13f));
            int roof = b.Col(roofColors[variant], 0.18f);
            int roofDark = b.Col(Color.Lerp(roofColors[variant], Color.black, 0.20f), 0.18f);
            int door = b.Col(new Color(0.36f, 0.22f, 0.12f));
            int glow = b.Col(new Color(1.0f, 0.82f, 0.44f), 0.2f, 1.4f);
            int shutter = b.Col(Color.Lerp(roofColors[variant], Color.black, 0.15f));
            int flower = b.Col(new Color(0.86f, 0.24f, 0.32f));
            int leaf = b.Col(new Color(0.26f, 0.56f, 0.22f));

            // Deep stone foundation plinth (prevents floating on slopes)
            b.Box(new Vector3(0f, -0.10f, 0f), new Vector3(4.6f, 0.60f, 3.8f), plinth, stoneDark);
            // Ground floor: dressed stone walls with corner quoins
            b.Box(new Vector3(0f, 1.05f, 0f), new Vector3(4.25f, 1.75f, 3.45f), stone, stoneDark);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Box(new Vector3(sx * 2.10f, 1.05f, sz * 1.70f), new Vector3(0.22f, 1.78f, 0.22f), stoneDark);

            // Slightly overhanging 2nd story: warm plaster + full 4-sided half-timbering
            b.Box(new Vector3(0f, 2.72f, 0f), new Vector3(4.55f, 1.62f, 3.75f), plaster);
            // Horizontal belt & eaves beams on all 4 sides
            b.Box(new Vector3(0f, 1.94f, 0f), new Vector3(4.66f, 0.14f, 3.86f), timber);
            b.Box(new Vector3(0f, 3.50f, 0f), new Vector3(4.66f, 0.14f, 3.86f), timber);
            // Vertical corner & wall timbers (front, back, sides)
            for (int sx = -2; sx <= 2; sx++)
            {
                float x = sx * 1.12f;
                b.Box(new Vector3(x, 2.72f, 1.88f), new Vector3(0.13f, 1.62f, 0.08f), timber);
                b.Box(new Vector3(x, 2.72f, -1.88f), new Vector3(0.13f, 1.62f, 0.08f), timber);
            }
            for (int sz = -1; sz <= 1; sz++)
            {
                float z = sz * 1.82f;
                b.Box(new Vector3(-2.28f, 2.72f, z), new Vector3(0.08f, 1.62f, 0.13f), timber);
                b.Box(new Vector3(2.28f, 2.72f, z), new Vector3(0.08f, 1.62f, 0.13f), timber);
            }

            // Proper gable roof with filled triangular gable ends (no floating slabs!)
            float ry = 3.55f, ridge = 5.20f, overX = 2.68f, overZ = 2.35f;
            Vector3 inside = new Vector3(0f, 4.1f, 0f);
            b.Quad(new Vector3(-overX, ry, -overZ), new Vector3(overX, ry, -overZ), new Vector3(overX, ridge, 0f), new Vector3(-overX, ridge, 0f), roof, inside);
            b.Quad(new Vector3(-overX, ry, overZ), new Vector3(overX, ry, overZ), new Vector3(overX, ridge, 0f), new Vector3(-overX, ridge, 0f), roofDark, inside);
            // Eaves fascia thickness
            b.Quad(new Vector3(-overX, ry - 0.16f, -overZ), new Vector3(overX, ry - 0.16f, -overZ), new Vector3(overX, ry, -overZ), new Vector3(-overX, ry, -overZ), timber, inside);
            b.Quad(new Vector3(-overX, ry - 0.16f, overZ), new Vector3(overX, ry - 0.16f, overZ), new Vector3(overX, ry, overZ), new Vector3(-overX, ry, overZ), timber, inside);
            // Filled plaster gable triangles on left & right sides + timber bargeboards
            b.Tri(new Vector3(-2.27f, ry, -1.88f), new Vector3(-2.27f, ry, 1.88f), new Vector3(-2.27f, ridge - 0.06f, 0f), plaster, inside);
            b.Tri(new Vector3(2.27f, ry, -1.88f), new Vector3(2.27f, ry, 1.88f), new Vector3(2.27f, ridge - 0.06f, 0f), plaster, inside);
            b.Beam(new Vector3(-overX - 0.04f, ridge + 0.04f, 0f), new Vector3(overX + 0.04f, ridge + 0.04f, 0f), 0.11f, 6, timber);

            // Front dormer window breaking the roofline cleanly
            b.Box(new Vector3(0f, 4.18f, 1.38f), new Vector3(0.95f, 0.72f, 0.78f), plaster);
            b.Box(new Vector3(0f, 4.16f, 1.78f), new Vector3(0.46f, 0.44f, 0.06f), glow);
            b.Box(new Vector3(0f, 4.16f, 1.80f), new Vector3(0.05f, 0.44f, 0.04f), timber);
            b.Quad(new Vector3(-0.60f, 4.52f, 1.86f), new Vector3(0f, 4.86f, 1.86f), new Vector3(0f, 4.86f, 0.90f), new Vector3(-0.60f, 4.52f, 0.90f), roof, inside);
            b.Quad(new Vector3(0.60f, 4.52f, 1.86f), new Vector3(0f, 4.86f, 1.86f), new Vector3(0f, 4.86f, 0.90f), new Vector3(0.60f, 4.52f, 0.90f), roofDark, inside);
            b.Tri(new Vector3(-0.48f, 4.52f, 1.77f), new Vector3(0.48f, 4.52f, 1.77f), new Vector3(0f, 4.82f, 1.77f), plaster, inside);

            // Tall stone chimney with cap
            b.Box(new Vector3(1.48f, 4.85f, -0.75f), new Vector3(0.56f, 1.95f, 0.56f), stone, stoneDark);
            b.Box(new Vector3(1.48f, 5.86f, -0.75f), new Vector3(0.68f, 0.12f, 0.68f), stoneDark);

            // Welcoming front porch with steps, timber posts, sloped canopy & arched wooden door
            b.Box(new Vector3(0f, 0.24f, 2.02f), new Vector3(1.55f, 0.24f, 0.68f), stoneDark);
            b.Box(new Vector3(0f, 0.08f, 2.38f), new Vector3(1.20f, 0.14f, 0.30f), stone);
            b.Box(new Vector3(0f, 1.00f, 1.74f), new Vector3(0.86f, 1.44f, 0.10f), door);
            b.Box(new Vector3(0f, 1.74f, 1.76f), new Vector3(1.00f, 0.10f, 0.14f), timber);
            b.Beam(new Vector3(-0.68f, 0.32f, 2.28f), new Vector3(-0.68f, 1.82f, 2.28f), 0.065f, 5, timber);
            b.Beam(new Vector3(0.68f, 0.32f, 2.28f), new Vector3(0.68f, 1.82f, 2.28f), 0.065f, 5, timber);
            b.Quad(new Vector3(-0.88f, 1.78f, 2.42f), new Vector3(0.88f, 1.78f, 2.42f), new Vector3(0.88f, 2.06f, 1.74f), new Vector3(-0.88f, 2.06f, 1.74f), roofDark, new Vector3(0f, 1.4f, 2.0f));

            // Symmetrical framed windows with shutters & flower boxes (zero overlap with timbers!)
            for (int s = -1; s <= 1; s += 2)
            {
                // Ground floor windows (left & right of porch)
                b.Box(new Vector3(s * 1.38f, 1.16f, 1.74f), new Vector3(0.56f, 0.58f, 0.06f), glow);
                b.Box(new Vector3(s * 1.38f, 1.16f, 1.77f), new Vector3(0.05f, 0.58f, 0.04f), timber);
                b.Box(new Vector3(s * 1.38f, 1.16f, 1.77f), new Vector3(0.56f, 0.05f, 0.04f), timber);
                b.Box(new Vector3(s * 1.38f, 0.82f, 1.82f), new Vector3(0.64f, 0.13f, 0.18f), timber, leaf);
                b.Box(new Vector3(s * 1.38f, 0.91f, 1.84f), new Vector3(0.46f, 0.08f, 0.12f), flower);

                // 2nd floor windows centered cleanly inside the timber bays (x = +-0.56 and +-1.68)
                float wx = s * 1.66f;
                b.Box(new Vector3(wx, 2.74f, 1.89f), new Vector3(0.52f, 0.60f, 0.06f), glow);
                b.Box(new Vector3(wx, 2.74f, 1.92f), new Vector3(0.05f, 0.60f, 0.04f), timber);
                b.Box(new Vector3(wx - 0.32f, 2.74f, 1.90f), new Vector3(0.11f, 0.60f, 0.05f), shutter);
                b.Box(new Vector3(wx + 0.32f, 2.74f, 1.90f), new Vector3(0.11f, 0.60f, 0.05f), shutter);
                b.Box(new Vector3(wx, 2.40f, 1.94f), new Vector3(0.64f, 0.07f, 0.12f), timber);

                // Side wall windows
                b.Box(new Vector3(s * 2.28f, 2.74f, 0f), new Vector3(0.06f, 0.60f, 0.62f), glow);
                b.Box(new Vector3(s * 2.31f, 2.74f, 0f), new Vector3(0.04f, 0.60f, 0.05f), timber);
                b.Box(new Vector3(s * 2.13f, 1.16f, 0f), new Vector3(0.06f, 0.56f, 0.58f), glow);
            }
            // Center 2nd floor window cleanly centered between x = -1.12 and +1.12
            b.Box(new Vector3(0f, 2.74f, 1.89f), new Vector3(0.58f, 0.64f, 0.06f), glow);
            b.Box(new Vector3(0f, 2.74f, 1.92f), new Vector3(0.05f, 0.64f, 0.04f), timber);
            b.Box(new Vector3(0f, 2.74f, 1.92f), new Vector3(0.58f, 0.05f, 0.04f), timber);
            b.Box(new Vector3(0f, 2.39f, 1.94f), new Vector3(0.70f, 0.07f, 0.14f), timber);

            _manor41[variant] = b.Build("Manor41_" + variant);
            return _manor41[variant];
        }

        // ------------------------------------------------------------------ 4. Watchtower Guard (Вартовий на вежі)
        public static AssetMesh WatchtowerGuard41()
        {
            if (_guard41 != null && _guard41.Mesh != null) return _guard41;
            var b = new MeshBuilder();
            int skin = b.Col(new Color(0.86f, 0.68f, 0.56f), 0.3f);
            int steel = b.Col(new Color(0.62f, 0.66f, 0.72f), 0.55f);
            int steelDark = b.Col(new Color(0.36f, 0.39f, 0.44f), 0.5f);
            int tunic = b.Col(new Color(0.20f, 0.32f, 0.58f));
            int cape = b.Col(new Color(0.68f, 0.16f, 0.16f));
            int boots = b.Col(new Color(0.28f, 0.18f, 0.12f));
            int wood = b.Col(new Color(0.48f, 0.32f, 0.18f));
            int gold = b.Col(new Color(0.88f, 0.72f, 0.24f), 0.5f);

            // Legs & boots
            for (int s = -1; s <= 1; s += 2)
            {
                b.Capsule(new Vector3(s * 0.12f, 0.05f, 0f), new Vector3(s * 0.12f, 0.55f, 0f), 0.09f, 0.08f, 6, 2, boots);
                b.Capsule(new Vector3(s * 0.12f, 0.55f, 0f), new Vector3(s * 0.12f, 0.88f, 0f), 0.10f, 0.09f, 6, 2, tunic);
            }
            // Armored torso + surcoat + cape
            b.Capsule(new Vector3(0f, 0.88f, 0f), new Vector3(0f, 1.38f, 0f), 0.21f, 0.23f, 8, 2, steel);
            b.Box(new Vector3(0f, 1.05f, 0f), new Vector3(0.34f, 0.45f, 0.26f), tunic);
            b.Box(new Vector3(0f, 1.02f, -0.18f), new Vector3(0.36f, 0.78f, 0.06f), cape);
            // Pauldrons
            for (int s = -1; s <= 1; s += 2)
                b.Ellipsoid(new Vector3(s * 0.26f, 1.36f, 0f), new Vector3(0.12f, 0.10f, 0.12f), 5, 8, steel);
            // Head + Steel Helmet with plume
            b.Ellipsoid(new Vector3(0f, 1.56f, 0f), new Vector3(0.14f, 0.16f, 0.14f), 6, 8, skin);
            b.Ellipsoid(new Vector3(0f, 1.63f, 0f), new Vector3(0.16f, 0.13f, 0.16f), 6, 8, steel);
            b.Box(new Vector3(0f, 1.76f, -0.02f), new Vector3(0.05f, 0.14f, 0.18f), cape);
            // Arms
            b.Capsule(new Vector3(-0.26f, 1.32f, 0f), new Vector3(-0.28f, 0.96f, 0.12f), 0.07f, 0.06f, 6, 1, steelDark);
            b.Capsule(new Vector3(0.26f, 1.32f, 0f), new Vector3(0.30f, 1.04f, 0.18f), 0.07f, 0.06f, 6, 1, steelDark);
            // Left arm: round kite shield with gold boss
            b.SetTRS(new Vector3(-0.34f, 1.02f, 0.22f), Quaternion.Euler(0f, -20f, 0f), Vector3.one);
            b.Cylinder(new Vector3(0f, 0f, -0.03f), 0.28f, 0.28f, 0.05f, 10, tunic);
            b.Ellipsoid(new Vector3(0f, 0f, 0.03f), new Vector3(0.08f, 0.08f, 0.04f), 4, 6, gold);
            b.ResetTransform();
            // Right arm: tall upright iron spear
            b.Cylinder(new Vector3(0.32f, 0.0f, 0.20f), 0.03f, 0.025f, 2.25f, 6, wood);
            b.Cylinder(new Vector3(0.32f, 2.25f, 0.20f), 0.06f, 0.0f, 0.36f, 4, steel);

            _guard41 = b.BuildSmooth("WatchtowerGuard41", 0.0005f, 55f);
            return _guard41;
        }

        // ------------------------------------------------------------------ 5. Fishing Net (Рибальська сітка — Stage 43 compact)
        public static AssetMesh FishingNet41()
        {
            if (_fishingNet41 != null && _fishingNet41.Mesh != null) return _fishingNet41;
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(new Color(0.50f, 0.34f, 0.18f));
            int rope = b.Col(new Color(0.76f, 0.68f, 0.52f));
            int net = b.Col(new Color(0.68f, 0.64f, 0.54f));

            // Compact wooden handle (held at origin, extending forward along +Z)
            b.SetTRS(new Vector3(0f, 0f, 0.36f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            b.Cylinder(new Vector3(0f, -0.42f, 0f), 0.015f, 0.012f, 0.84f, 6, wood);
            b.ResetTransform();
            // Compact wooden hoop ring at the end of the handle
            int segs = 10;
            float hr = 0.155f;
            Vector3 hc = new Vector3(0f, 0f, 0.92f);
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs;
                float a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector3 p0 = hc + new Vector3(Mathf.Cos(a0) * hr, 0f, Mathf.Sin(a0) * hr);
                Vector3 p1 = hc + new Vector3(Mathf.Cos(a1) * hr, 0f, Mathf.Sin(a1) * hr);
                b.Capsule(p0, p1, 0.011f, 0.011f, 4, 1, wood);
                Vector3 bot = hc + new Vector3(Mathf.Cos(a0) * hr * 0.32f, -0.20f, Mathf.Sin(a0) * hr * 0.32f);
                b.Capsule(p0, bot, 0.005f, 0.005f, 3, 1, rope);
            }
            // Compact woven net pouch
            b.Cylinder(hc + Vector3.down * 0.19f, hr * 0.30f, hr * 0.92f, 0.19f, 10, net);

            _fishingNet41 = b.Build("FishingNet41");
            return _fishingNet41;
        }
    }
}
