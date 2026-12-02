using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 7 buildings: stone house, livestock pen, watchtower, workshop, granary, plus the foundations
    /// (stone plinth / earth bank) and the construction site that reach down to sloped ground.
    /// Local space: +Y up, door faces +Z, y = 0 is the top of the foundation.
    /// </summary>
    public static partial class AssetLibrary
    {
        public static readonly Color EarthBank = new Color(0.46f, 0.36f, 0.24f);
        public static readonly Color EarthBankDark = new Color(0.38f, 0.29f, 0.19f);
        public static readonly Color Hay = new Color(0.88f, 0.76f, 0.40f);

        // ---------- foundations ----------

        /// <summary>
        /// Foundation under a building: top at y = 0, bottom at y = -depth, slightly wider at the bottom.
        /// round = cylinder of radius halfX; otherwise a rectangle halfX x halfZ. earth = packed earth bank with
        /// a grass rim (fields, pens), otherwise stone courses. Cached by size and depth (0.25 steps).
        /// </summary>
        public static AssetMesh Plinth(float halfX, float halfZ, float depth, bool round, bool earth)
        {
            depth = Mathf.Max(0.3f, Mathf.Ceil(depth * 4f) / 4f);
            string key = "plinth" + (round ? "R" : "B") + (earth ? "E" : "S") + Mathf.RoundToInt(halfX * 10f) + "_" +
                         Mathf.RoundToInt(halfZ * 10f) + "_" + Mathf.RoundToInt(depth * 4f);
            return Cached(key, () => BuildPlinth(halfX, halfZ, depth, round, earth));
        }

        static AssetMesh BuildPlinth(float hx, float hz, float depth, bool round, bool earth)
        {
            var b = new MeshBuilder { TwoSided = true };
            int a = b.Col(earth ? EarthBank : Stone), c = b.Col(earth ? EarthBankDark : StoneDark);
            int top = b.Col(earth ? new Color(0.40f, 0.55f, 0.25f) : StoneDark);
            float taper = earth ? Mathf.Min(1.2f, 0.25f + depth * 0.45f) : Mathf.Min(0.35f, 0.08f + depth * 0.06f);
            float course = earth ? 0.6f : 0.42f;
            int rows = Mathf.Max(1, Mathf.CeilToInt(depth / course));
            var rng = new System.Random(31 + rows);
            for (int i = 0; i < rows; i++)
            {
                float y1 = -i * depth / rows, y0 = -(i + 1) * depth / rows;
                float t1 = taper * (-y1 / depth), t0 = taper * (-y0 / depth);
                int col = (i & 1) == 0 ? a : c;
                if (round)
                    b.Cylinder(new Vector3(0f, y0, 0f), hx + t0, hx + t1, y1 - y0, 14, col, i == 0 ? top : col, earth ? 0.02f : 0.04f, rng, earth ? -1 : c);
                else
                    Frustum(b, y0, y1, hx + t0, hz + t0, hx + t1, hz + t1, col, i == 0 ? top : col);
            }
            if (!earth)
            {
                // a few rough corner stones so the plinth does not look like a plain box
                for (int i = 0; i < 4; i++)
                {
                    float ang = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    Vector3 p = round ? new Vector3(Mathf.Cos(ang) * hx, -depth * 0.5f, Mathf.Sin(ang) * hx)
                                      : new Vector3((i == 0 || i == 3 ? 1f : -1f) * hx, -depth * 0.5f, (i < 2 ? 1f : -1f) * hz);
                    b.Blob(p, new Vector3(0.28f, Mathf.Min(0.3f, depth * 0.45f), 0.28f), 0, 0.2f, 900 + i, c, a);
                }
            }
            return b.Build("Plinth");
        }

        /// <summary>Rectangular frustum: bottom (hx0,hz0) at y0, top (hx1,hz1) at y1, with a top cap.</summary>
        static void Frustum(MeshBuilder b, float y0, float y1, float hx0, float hz0, float hx1, float hz1, int col, int topCol)
        {
            Vector3 inside = new Vector3(0f, (y0 + y1) * 0.5f, 0f);
            Vector3 b00 = new Vector3(-hx0, y0, -hz0), b10 = new Vector3(hx0, y0, -hz0), b11 = new Vector3(hx0, y0, hz0), b01 = new Vector3(-hx0, y0, hz0);
            Vector3 t00 = new Vector3(-hx1, y1, -hz1), t10 = new Vector3(hx1, y1, -hz1), t11 = new Vector3(hx1, y1, hz1), t01 = new Vector3(-hx1, y1, hz1);
            b.Quad(b00, b10, t10, t00, col, inside);
            b.Quad(b10, b11, t11, t10, col, inside);
            b.Quad(b11, b01, t01, t11, col, inside);
            b.Quad(b01, b00, t00, t01, col, inside);
            b.Quad(t00, t10, t11, t01, topCol, inside);
        }

        /// <summary>
        /// Construction site for sloped ground: stakes long enough to reach `depth` below the site floor, a rope ring,
        /// a dirt pad and a log pile. Cached by radius and depth.
        /// </summary>
        public static AssetMesh BuildSite(float radius, float depth)
        {
            depth = Mathf.Max(0.3f, Mathf.Ceil(depth * 4f) / 4f);
            return Cached("site2_" + Mathf.RoundToInt(radius * 10f) + "_" + Mathf.RoundToInt(depth * 4f), () =>
            {
                var b = new MeshBuilder { TwoSided = true };
                int stake = b.Col(LogDark), rope = b.Col(new Color(0.85f, 0.78f, 0.55f)), log = b.Col(Log), dirt = b.Col(new Color(0.50f, 0.40f, 0.28f));
                b.Cylinder(new Vector3(0f, -0.12f, 0f), radius * 0.8f, radius * 0.8f - 0.1f, 0.16f, 14, dirt);
                const int n = 8;
                for (int i = 0; i < n; i++)
                {
                    float an = i * Mathf.PI * 2f / n, a2 = (i + 1) * Mathf.PI * 2f / n;
                    Vector3 p = new Vector3(Mathf.Cos(an), 0f, Mathf.Sin(an)) * radius;
                    Vector3 q = new Vector3(Mathf.Cos(a2), 0f, Mathf.Sin(a2)) * radius;
                    b.Beam(p - Vector3.up * (depth + 0.2f), p + Vector3.up * 0.9f, 0.06f, 4, stake);
                    b.Beam(p + Vector3.up * 0.75f, q + Vector3.up * 0.75f, 0.025f, 3, rope);
                }
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.12f + (i % 2) * 0.25f, z = 0.4f + i * 0.26f - radius * 0.3f;
                    b.Beam(new Vector3(-radius * 0.55f, y, z), new Vector3(-radius * 0.55f + 1.4f, y, z), 0.13f, 6, log);
                }
                return b.Build("BuildSite");
            });
        }

        // ---------- stone house (hut level 3) ----------

        /// <summary>Level 3 home: rubble-stone walls with corner quoins, a timber gable roof, chimney and porch.</summary>
        public static AssetMesh StoneHouse() => StoneHouse(0);

        // Stage 32 (report «модел будинка дивна камяного потрібно поправити»): six alternating light and dark stone slabs,
        // 18 random stones stuck on the faces and corner blocks standing out of every corner made the walls look like a
        // stack of loose boxes. Now the walls are one dressed-stone body with thin mortar courses, flush corner quoins in
        // a regular long-short bond, a plinth course and window sills; the roof, the porch and the variants stay.
        public static AssetMesh StoneHouse(int variant) => Cached("hut3v32_" + (((variant % HouseVariants) + HouseVariants) % HouseVariants), () =>
        {
            int v = ((variant % HouseVariants) + HouseVariants) % HouseVariants;
            var b = NewBuilder(StoneRemap(v));
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark), stoneLight = b.Col(new Color(0.70f, 0.68f, 0.64f));
            int timber = b.Col(LogDark), plank = b.Col(Plank), roof = b.Col(new Color(0.50f, 0.34f, 0.22f)), roofDark = b.Col(new Color(0.41f, 0.27f, 0.17f));
            int door = b.Col(Door), win = b.Col(WindowGlow, 0.2f, 1.6f);
            const float hx = 2.3f, hz = 1.9f, wallH = 2.4f;
            b.Box(new Vector3(0f, 0.1f, 0f), new Vector3(hx * 2f + 0.3f, 0.3f, hz * 2f + 0.3f), stoneDark);
            b.Box(new Vector3(0f, 0.25f + wallH * 0.5f, 0f), new Vector3(hx * 2f, wallH, hz * 2f), stone, stoneDark);   // Stage 32: one wall body
            for (int i = 1; i < 6; i++)   // thin mortar courses
                b.Box(new Vector3(0f, 0.25f + i * 0.4f, 0f), new Vector3(hx * 2f + 0.02f, 0.035f, hz * 2f + 0.02f), stoneDark);
            b.Box(new Vector3(0f, 0.35f, 0f), new Vector3(hx * 2f + 0.08f, 0.2f, hz * 2f + 0.08f), stoneDark);   // plinth course
            for (int x = -1; x <= 1; x += 2)   // flush corner quoins, long and short in turn
                for (int z = -1; z <= 1; z += 2)
                    for (int k = 0; k < 5; k++)
                    {
                        bool longX = (k & 1) == 0;
                        Vector3 size = longX ? new Vector3(0.62f, 0.36f, 0.34f) : new Vector3(0.34f, 0.36f, 0.62f);
                        Vector3 c = new Vector3(x * (hx - size.x * 0.5f + 0.025f), 0.45f + k * 0.4f + 0.2f, z * (hz - size.z * 0.5f + 0.025f));
                        b.Box(c, size, stoneLight, stoneLight);
                    }
            // timber plate and gable roof
            float ry = 0.25f + wallH, ridge = ry + 1.7f, over = hx + 0.3f, half = hz + 0.45f;
            b.Beam(new Vector3(-hx - 0.1f, ry, hz), new Vector3(hx + 0.1f, ry, hz), 0.14f, 6, timber);
            b.Beam(new Vector3(-hx - 0.1f, ry, -hz), new Vector3(hx + 0.1f, ry, -hz), 0.14f, 6, timber);
            Vector3 inside = new Vector3(0f, ry + 0.5f, 0f);
            b.Quad(new Vector3(-over, ry, -half), new Vector3(over, ry, -half), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roof, inside);
            b.Quad(new Vector3(-over, ry, half), new Vector3(over, ry, half), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roofDark, inside);
            b.Quad(new Vector3(-over, ry - 0.16f, -half), new Vector3(over, ry - 0.16f, -half), new Vector3(over, ry, -half), new Vector3(-over, ry, -half), roofDark, inside);
            b.Quad(new Vector3(-over, ry - 0.16f, half), new Vector3(over, ry - 0.16f, half), new Vector3(over, ry, half), new Vector3(-over, ry, half), roofDark, inside);
            b.Tri(new Vector3(-hx, ry, -hz), new Vector3(-hx, ry, hz), new Vector3(-hx, ridge - 0.1f, 0f), plank, inside);
            b.Tri(new Vector3(hx, ry, -hz), new Vector3(hx, ry, hz), new Vector3(hx, ridge - 0.1f, 0f), plank, inside);
            for (int i = 0; i < 5; i++)
            {
                float x = -over + 0.2f + i * (over * 2f - 0.4f) / 4f;
                b.Beam(new Vector3(x, ry + 0.02f, half), new Vector3(x, ridge + 0.03f, 0f), 0.06f, 4, timber);
            }
            b.Beam(new Vector3(-over, ridge + 0.05f, 0f), new Vector3(over, ridge + 0.05f, 0f), 0.1f, 6, timber);
            // Stage 25: the tower variant (2) has no chimney - it stood inside the tower's cone
            if (v != 2) b.Box(new Vector3(-1.4f, ridge, -0.8f), new Vector3(0.65f, 1.7f, 0.65f), stone, stoneDark);
            // door with timber frame and a small porch roof
            b.Box(new Vector3(0f, 1.05f, hz + 0.04f), new Vector3(0.95f, 1.6f, 0.1f), door);
            b.Beam(new Vector3(-0.55f, 0.25f, hz + 0.1f), new Vector3(-0.55f, 1.95f, hz + 0.1f), 0.07f, 4, timber);
            b.Beam(new Vector3(0.55f, 0.25f, hz + 0.1f), new Vector3(0.55f, 1.95f, hz + 0.1f), 0.07f, 4, timber);
            b.Beam(new Vector3(-0.65f, 1.95f, hz + 0.1f), new Vector3(0.65f, 1.95f, hz + 0.1f), 0.08f, 4, timber);
            Vector3 pin = new Vector3(0f, 1.8f, hz);
            b.Quad(new Vector3(-0.9f, 2.25f, hz), new Vector3(0.9f, 2.25f, hz), new Vector3(0.9f, 1.95f, hz + 0.8f), new Vector3(-0.9f, 1.95f, hz + 0.8f), roofDark, pin);
            b.Beam(new Vector3(-0.85f, 0.25f, hz + 0.75f), new Vector3(-0.85f, 1.95f, hz + 0.75f), 0.06f, 4, timber);
            b.Beam(new Vector3(0.85f, 0.25f, hz + 0.75f), new Vector3(0.85f, 1.95f, hz + 0.75f), 0.06f, 4, timber);
            // windows with timber lintels
            foreach (float x in new[] { -1.4f, 1.4f })
            {
                b.Box(new Vector3(x, 1.45f, hz + 0.02f), new Vector3(0.55f, 0.55f, 0.08f), win);
                b.Box(new Vector3(x, 1.8f, hz + 0.05f), new Vector3(0.75f, 0.12f, 0.12f), timber);
                b.Box(new Vector3(x, 1.12f, hz + 0.06f), new Vector3(0.7f, 0.07f, 0.14f), stoneLight);   // Stage 32: a stone sill
            }
            b.Box(new Vector3(hx + 0.02f, 1.45f, 0f), new Vector3(0.08f, 0.55f, 0.6f), win);
            b.Box(new Vector3(-hx - 0.02f, 1.45f, 0.5f), new Vector3(0.08f, 0.55f, 0.6f), win);
            StoneExtras(b, v);
            return b.Build("StoneHouse" + v);
        });

        // ---------- livestock pen ----------

        /// <summary>Round wooden fence ring with a gate, a water trough, hay stacks and a small lean-to shelter.</summary>
        public static AssetMesh Pen() => Cached("pen", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int post = b.Col(LogDark), rail = b.Col(Log), ground = b.Col(new Color(0.48f, 0.40f, 0.26f)), hay = b.Col(Hay), hayDark = b.Col(ThatchDark);
            int water = b.Col(new Color(0.28f, 0.52f, 0.80f), 0.9f), plank = b.Col(Plank);
            const float r = 4.8f; // Stage 73 (report 173025): spacious livestock pen (>2x area so animals fit cleanly inside)
            b.Cylinder(new Vector3(0f, -0.1f, 0f), r + 0.2f, r + 0.1f, 0.14f, 16, ground);
            const int n = 16;
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 p = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * r;
                Vector3 q = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * r;
                b.Beam(p - Vector3.up * 0.2f, p + Vector3.up * 1.05f, 0.07f, 4, post);
                bool gate = i == 4; // segment facing +Z (towards the campfire)
                if (gate) continue;
                b.Beam(p + Vector3.up * 0.45f, q + Vector3.up * 0.45f, 0.045f, 4, rail);
                b.Beam(p + Vector3.up * 0.9f, q + Vector3.up * 0.9f, 0.045f, 4, rail);
            }
            // open gate leaf
            Vector3 g0 = new Vector3(Mathf.Cos(4 * Mathf.PI * 2f / n), 0f, Mathf.Sin(4 * Mathf.PI * 2f / n)) * r;
            Vector3 g1 = g0 + new Vector3(0.6f, 0f, 1.0f);
            b.Beam(g0 + Vector3.up * 0.4f, g1 + Vector3.up * 0.4f, 0.04f, 4, plank);
            b.Beam(g0 + Vector3.up * 0.85f, g1 + Vector3.up * 0.85f, 0.04f, 4, plank);
            b.Beam(g1, g1 + Vector3.up * 0.95f, 0.05f, 4, plank);
            // trough (Stage 48: water surface lifted 4cm above wood top to eliminate z-fighting)
            b.Box(new Vector3(-1.6f, 0.25f, 0.6f), new Vector3(0.5f, 0.4f, 1.5f), plank, plank);
            b.Box(new Vector3(-1.6f, 0.465f, 0.6f), new Vector3(0.36f, 0.05f, 1.35f), water);
            b.Beam(new Vector3(-1.85f, -0.1f, 0.0f), new Vector3(-1.85f, 0.1f, 0.0f), 0.06f, 4, post);
            b.Beam(new Vector3(-1.85f, -0.1f, 1.2f), new Vector3(-1.85f, 0.1f, 1.2f), 0.06f, 4, post);
            // hay stacks
            b.Blob(new Vector3(1.4f, 0.4f, -1.2f), new Vector3(0.6f, 0.5f, 0.55f), 1, 0.15f, 41, hay, hayDark, 0.35f, -0.5f);
            b.Blob(new Vector3(2.0f, 0.3f, -0.4f), new Vector3(0.45f, 0.38f, 0.45f), 1, 0.15f, 42, hay, hayDark, 0.35f, -0.5f);
            b.Box(new Vector3(0.7f, 0.25f, -2.0f), new Vector3(0.9f, 0.5f, 0.6f), hay, hayDark);
            // lean-to shelter at the back
            b.Beam(new Vector3(-1.0f, -0.1f, -2.4f), new Vector3(-1.0f, 1.6f, -2.4f), 0.07f, 4, post);
            b.Beam(new Vector3(0.6f, -0.1f, -2.4f), new Vector3(0.6f, 1.6f, -2.4f), 0.07f, 4, post);
            b.Beam(new Vector3(-1.0f, -0.1f, -1.4f), new Vector3(-1.0f, 1.1f, -1.4f), 0.06f, 4, post);
            b.Beam(new Vector3(0.6f, -0.1f, -1.4f), new Vector3(0.6f, 1.1f, -1.4f), 0.06f, 4, post);
            Vector3 lin = new Vector3(-0.2f, 0.5f, -1.9f);
            b.Quad(new Vector3(-1.2f, 1.65f, -2.6f), new Vector3(0.8f, 1.65f, -2.6f), new Vector3(0.8f, 1.1f, -1.2f), new Vector3(-1.2f, 1.1f, -1.2f), b.Col(Thatch), lin);
            return b.Build("Pen");
        });

        // ---------- watchtower ----------

        /// <summary>Tall wooden tower: four leaning posts with cross braces, a railed platform, ladder and a thatched roof.</summary>
        public static AssetMesh Watchtower() => Cached("watchtower", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int post = b.Col(LogDark), brace = b.Col(Log), plank = b.Col(Plank), roof = b.Col(Thatch), roofDark = b.Col(ThatchDark);
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark), flag = b.Col(new Color(0.75f, 0.2f, 0.18f));
            const float baseH = 1.05f, topH = 0.8f, deck = 5.2f;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    b.Blob(new Vector3(x * baseH, 0.05f, z * baseH), new Vector3(0.32f, 0.22f, 0.32f), 0, 0.2f, 60 + x * 3 + z, stone, stoneDark);
                    b.Beam(new Vector3(x * baseH, 0f, z * baseH), new Vector3(x * topH, deck + 1.9f, z * topH), 0.11f, 6, post);
                }
            for (int k = 0; k < 3; k++)
            {
                float y0 = 0.4f + k * 1.6f, y1 = y0 + 1.5f;
                float h0 = Mathf.Lerp(baseH, topH, y0 / (deck + 1.9f)), h1 = Mathf.Lerp(baseH, topH, y1 / (deck + 1.9f));
                b.Beam(new Vector3(-h0, y0, h0), new Vector3(h1, y1, h1), 0.05f, 4, brace);
                b.Beam(new Vector3(-h0, y0, -h0), new Vector3(h1, y1, -h1), 0.05f, 4, brace);
                b.Beam(new Vector3(h0, y0, -h0), new Vector3(h1, y1, h1), 0.05f, 4, brace);
                b.Beam(new Vector3(-h0, y0, -h0), new Vector3(-h1, y1, h1), 0.05f, 4, brace);
            }
            float hd = Mathf.Lerp(baseH, topH, deck / (deck + 1.9f));
            b.Box(new Vector3(0f, deck, 0f), new Vector3(hd * 2f + 0.6f, 0.16f, hd * 2f + 0.6f), plank);
            float hr = hd + 0.3f;
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(-hr, 0f, hr);
                Vector3 c = Quaternion.Euler(0f, i * 90f, 0f) * new Vector3(hr, 0f, hr);
                b.Beam(a + Vector3.up * (deck + 0.85f), c + Vector3.up * (deck + 0.85f), 0.045f, 4, brace);
                b.Beam(a + Vector3.up * (deck + 0.08f), a + Vector3.up * (deck + 0.9f), 0.05f, 4, post);
                for (int s = 1; s < 4; s++)
                {
                    Vector3 m = Vector3.Lerp(a, c, s / 4f);
                    b.Beam(m + Vector3.up * (deck + 0.08f), m + Vector3.up * (deck + 0.85f), 0.03f, 3, brace);
                }
            }
            // ladder on the door side (+Z)
            Vector3 l0 = new Vector3(-0.3f, 0f, baseH + 0.6f), l1 = new Vector3(-0.3f, deck + 0.3f, hd + 0.35f);
            Vector3 r0 = new Vector3(0.3f, 0f, baseH + 0.6f), r1 = new Vector3(0.3f, deck + 0.3f, hd + 0.35f);
            b.Beam(l0, l1, 0.045f, 4, post);
            b.Beam(r0, r1, 0.045f, 4, post);
            for (int i = 1; i < 14; i++)
            {
                float t = i / 14f;
                b.Beam(Vector3.Lerp(l0, l1, t), Vector3.Lerp(r0, r1, t), 0.028f, 3, brace);
            }
            // roof
            b.SetTRS(Vector3.zero, Quaternion.Euler(0f, 45f, 0f), Vector3.one);
            b.Cylinder(new Vector3(0f, deck + 1.85f, 0f), (hr + 0.45f) * 1.42f, 0f, 1.5f, 4, roof, roofDark, 0.03f, null, roofDark);
            b.ResetTransform();
            b.Beam(new Vector3(0f, deck + 3.3f, 0f), new Vector3(0f, deck + 4.2f, 0f), 0.03f, 3, post);
            b.Quad(new Vector3(0f, deck + 4.15f, 0f), new Vector3(0.55f, deck + 4.0f, 0.02f), new Vector3(0.55f, deck + 3.75f, 0.02f),
                   new Vector3(0f, deck + 3.85f, 0f), flag, new Vector3(0.2f, deck + 3.9f, -0.3f));
            return b.Build("Watchtower");
        });

        /// <summary>Stage 81: Upgraded Stone Watchtower (Level 2) — fortified medieval stone tower with crenellated battlements, arrow slits, oak gate, and crimson banner!</summary>
        public static AssetMesh StoneWatchtower81() => Cached("stone_watchtower81", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(new Color(0.60f, 0.60f, 0.57f), 0.14f);
            int stoneDark = b.Col(new Color(0.42f, 0.43f, 0.41f), 0.16f);
            int trim = b.Col(new Color(0.72f, 0.71f, 0.67f), 0.12f);
            int slit = b.Col(new Color(0.10f, 0.11f, 0.13f), 0.20f);
            int door = b.Col(new Color(0.36f, 0.22f, 0.12f), 0.18f);
            int iron = b.Col(new Color(0.20f, 0.22f, 0.24f), 0.45f);
            int flag = b.Col(new Color(0.80f, 0.18f, 0.16f), 0.14f);
            int torch = b.Col(new Color(1.0f, 0.68f, 0.16f), 0.15f, 2.2f);

            b.Box(new Vector3(0f, 0.35f, 0f), new Vector3(2.85f, 0.70f, 2.85f), stoneDark);
            b.Box(new Vector3(0f, 2.65f, 0f), new Vector3(2.35f, 4.10f, 2.35f), stone);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(new Vector3(x * 1.18f, 2.50f, z * 1.18f), new Vector3(0.34f, 4.40f, 0.34f), trim);
            b.Box(new Vector3(0f, 1.05f, 1.19f), new Vector3(0.78f, 1.38f, 0.10f), door);
            b.Box(new Vector3(0f, 1.05f, 1.24f), new Vector3(0.76f, 0.08f, 0.04f), iron);
            b.Box(new Vector3(0f, 1.45f, 1.24f), new Vector3(0.76f, 0.08f, 0.04f), iron);
            for (int side = 0; side < 4; side++)
            {
                Vector3 n = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 sz = (side % 2 == 0) ? new Vector3(0.14f, 0.62f, 0.08f) : new Vector3(0.08f, 0.62f, 0.14f);
                b.Box(n * 1.19f + Vector3.up * 2.85f, sz, slit);
                b.Box(n * 1.19f + Vector3.up * 3.95f, sz, slit);
            }
            b.Box(new Vector3(0f, 4.82f, 0f), new Vector3(2.85f, 0.36f, 2.85f), trim);
            b.Box(new Vector3(0f, 5.05f, 0f), new Vector3(2.65f, 0.12f, 2.65f), stoneDark);
            for (int i = -1; i <= 1; i++)
            {
                b.Box(new Vector3(i * 0.96f, 5.42f, 1.28f), new Vector3(0.56f, 0.72f, 0.28f), stone);
                b.Box(new Vector3(i * 0.96f, 5.42f, -1.28f), new Vector3(0.56f, 0.72f, 0.28f), stone);
                if (i == 0)
                {
                    b.Box(new Vector3(1.28f, 5.42f, 0f), new Vector3(0.28f, 0.72f, 0.56f), stone);
                    b.Box(new Vector3(-1.28f, 5.42f, 0f), new Vector3(0.28f, 0.72f, 0.56f), stone);
                }
            }
            b.Cylinder(new Vector3(-0.75f, 5.10f, 0.75f), 0.22f, 0.14f, 0.45f, 7, iron);
            b.Ellipsoid(new Vector3(-0.75f, 5.65f, 0.75f), new Vector3(0.16f, 0.24f, 0.16f), 5, 6, torch);
            b.Cylinder(new Vector3(0.85f, 5.10f, -0.85f), 0.05f, 0.035f, 2.45f, 6, iron);
            b.Box(new Vector3(1.38f, 7.15f, -0.85f), new Vector3(1.02f, 0.48f, 0.05f), flag);
            return b.Build("StoneWatchtower81");
        });

        // ---------- workshop ----------

        /// <summary>Open-front timber workshop on a stone sill: potter's wheel, kiln, shelf of pots and a loom.</summary>
        public static AssetMesh Workshop() => Cached("workshop", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank), stone = b.Col(Stone), stoneDark = b.Col(StoneDark);
            int roof = b.Col(new Color(0.56f, 0.36f, 0.22f)), roofDark = b.Col(new Color(0.46f, 0.29f, 0.18f));
            int clay = b.Col(new Color(0.72f, 0.42f, 0.26f)), clayDark = b.Col(new Color(0.58f, 0.32f, 0.20f));
            int yarn = b.Col(new Color(0.88f, 0.84f, 0.76f)), cloth = b.Col(new Color(0.35f, 0.45f, 0.70f)), fire = b.Col(new Color(1f, 0.45f, 0.12f), 0.2f, 2.2f);
            const float hx = 2.3f, hz = 1.7f, wallH = 2.2f;
            b.Box(new Vector3(0f, 0.05f, 0f), new Vector3(hx * 2f + 0.2f, 0.2f, hz * 2f + 0.2f), stoneDark, plank);
            // back and side walls (front +Z is open)
            b.Box(new Vector3(0f, 0.15f + wallH * 0.5f, -hz + 0.1f), new Vector3(hx * 2f, wallH, 0.2f), log, logDark);
            b.Box(new Vector3(-hx + 0.1f, 0.15f + wallH * 0.5f, 0f), new Vector3(0.2f, wallH, hz * 2f), log, logDark);
            b.Box(new Vector3(hx - 0.1f, 0.15f + wallH * 0.5f, -0.5f), new Vector3(0.2f, wallH, hz * 2f - 1.0f), log, logDark);
            for (int x = -1; x <= 1; x++)
                b.Beam(new Vector3(x * (hx - 0.1f), 0.1f, hz - 0.1f), new Vector3(x * (hx - 0.1f), 0.15f + wallH, hz - 0.1f), 0.12f, 6, logDark);
            b.Beam(new Vector3(-hx, 0.15f + wallH, hz - 0.1f), new Vector3(hx, 0.15f + wallH, hz - 0.1f), 0.13f, 6, logDark);
            // mono-pitch roof sloping to the back
            Vector3 inside = new Vector3(0f, 1.2f, 0f);
            float yf = 0.15f + wallH + 0.35f, yb = 0.15f + wallH - 0.1f;
            b.Quad(new Vector3(-hx - 0.3f, yb, -hz - 0.4f), new Vector3(hx + 0.3f, yb, -hz - 0.4f), new Vector3(hx + 0.3f, yf, hz + 0.5f), new Vector3(-hx - 0.3f, yf, hz + 0.5f), roof, inside);
            b.Quad(new Vector3(-hx - 0.3f, yb - 0.14f, -hz - 0.4f), new Vector3(hx + 0.3f, yb - 0.14f, -hz - 0.4f), new Vector3(hx + 0.3f, yf - 0.14f, hz + 0.5f), new Vector3(-hx - 0.3f, yf - 0.14f, hz + 0.5f), roofDark, new Vector3(0f, 5f, 0f));
            // potter's wheel
            b.Cylinder(new Vector3(-1.0f, 0.15f, 0.6f), 0.35f, 0.3f, 0.12f, 10, logDark);
            b.Beam(new Vector3(-1.0f, 0.27f, 0.6f), new Vector3(-1.0f, 0.65f, 0.6f), 0.05f, 4, logDark);
            b.Cylinder(new Vector3(-1.0f, 0.65f, 0.6f), 0.3f, 0.3f, 0.06f, 10, plank);
            b.Cylinder(new Vector3(-1.0f, 0.71f, 0.6f), 0.14f, 0.09f, 0.22f, 8, clay);
            b.Box(new Vector3(-1.55f, 0.35f, 0.6f), new Vector3(0.4f, 0.4f, 0.4f), log, plank);
            // kiln (outside, right front)
            b.Cylinder(new Vector3(1.75f, 0.15f, 1.0f), 0.55f, 0.25f, 1.1f, 9, clayDark, clayDark, 0.03f, new System.Random(5), stoneDark);
            b.Box(new Vector3(1.75f, 0.4f, 1.45f), new Vector3(0.3f, 0.3f, 0.12f), fire);
            // shelf with pots on the back wall
            b.Box(new Vector3(0.3f, 1.3f, -hz + 0.38f), new Vector3(2.2f, 0.08f, 0.35f), plank);
            b.Box(new Vector3(0.3f, 0.7f, -hz + 0.38f), new Vector3(2.2f, 0.08f, 0.35f), plank);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.6f + i * 0.45f;
                b.Cylinder(new Vector3(x, 1.34f, -hz + 0.38f), 0.1f + (i % 2) * 0.03f, 0.07f, 0.24f + (i % 3) * 0.05f, 7, i % 2 == 0 ? clay : clayDark);
                b.Cylinder(new Vector3(x + 0.1f, 0.74f, -hz + 0.38f), 0.12f, 0.1f, 0.18f, 7, clayDark);
            }
            // loom
            b.Beam(new Vector3(0.6f, 0.15f, 0.1f), new Vector3(0.6f, 1.6f, 0.1f), 0.05f, 4, logDark);
            b.Beam(new Vector3(1.5f, 0.15f, 0.1f), new Vector3(1.5f, 1.6f, 0.1f), 0.05f, 4, logDark);
            b.Beam(new Vector3(0.55f, 1.55f, 0.1f), new Vector3(1.55f, 1.55f, 0.1f), 0.05f, 4, logDark);
            b.Beam(new Vector3(0.6f, 0.55f, 0.1f), new Vector3(1.5f, 0.55f, 0.1f), 0.045f, 4, logDark);
            b.Box(new Vector3(1.05f, 1.0f, 0.1f), new Vector3(0.85f, 0.9f, 0.02f), cloth);
            for (int i = 0; i < 7; i++) b.Beam(new Vector3(0.68f + i * 0.12f, 0.58f, 0.12f), new Vector3(0.68f + i * 0.12f, 1.52f, 0.12f), 0.008f, 3, yarn);
            b.Blob(new Vector3(0.2f, 0.32f, 0.9f), new Vector3(0.18f, 0.16f, 0.18f), 1, 0.1f, 88, yarn);
            return b.Build("Workshop");
        });

        // ---------- granary ----------

        /// <summary>Granary raised on staddle stones (mushroom stones keep mice out): timber box, steep thatch, steps and sacks.</summary>
        public static AssetMesh Granary() => Cached("granary", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark), log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank);
            int roof = b.Col(Thatch), roofDark = b.Col(ThatchDark), sack = b.Col(new Color(0.85f, 0.76f, 0.56f)), door = b.Col(Door);
            const float hx = 1.6f, hz = 1.6f, floorY = 0.9f, wallH = 1.8f;
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    Vector3 p = new Vector3(x * (hx - 0.25f), 0f, z * (hz - 0.25f));
                    b.Cylinder(p - Vector3.up * 0.1f, 0.2f, 0.12f, floorY - 0.15f, 6, stone, stoneDark);
                    b.Cylinder(p + Vector3.up * (floorY - 0.25f), 0.34f, 0.3f, 0.12f, 8, stoneDark, stone);
                }
            b.Box(new Vector3(0f, floorY - 0.05f, 0f), new Vector3(hx * 2f + 0.2f, 0.14f, hz * 2f + 0.2f), plank);
            b.Box(new Vector3(0f, floorY + wallH * 0.5f, 0f), new Vector3(hx * 2f, wallH, hz * 2f), log, logDark);
            for (int i = 0; i < 5; i++)
            {
                float y = floorY + 0.2f + i * 0.4f;
                b.Beam(new Vector3(-hx - 0.02f, y, hz + 0.02f), new Vector3(hx + 0.02f, y, hz + 0.02f), 0.035f, 4, logDark);
                b.Beam(new Vector3(-hx - 0.02f, y, -hz - 0.02f), new Vector3(hx + 0.02f, y, -hz - 0.02f), 0.035f, 4, logDark);
            }
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Beam(new Vector3(x * hx, floorY, z * hz), new Vector3(x * hx, floorY + wallH, z * hz), 0.09f, 5, logDark);
            b.SetTRS(Vector3.zero, Quaternion.Euler(0f, 45f, 0f), Vector3.one);
            b.Cylinder(new Vector3(0f, floorY + wallH - 0.05f, 0f), (hx + 0.4f) * 1.42f, 0f, 2.1f, 4, roof, roofDark, 0.04f, null, roofDark);
            b.ResetTransform();
            b.Cylinder(new Vector3(0f, floorY + wallH + 1.85f, 0f), 0.18f, 0.04f, 0.4f, 5, roofDark);
            b.Box(new Vector3(0f, floorY + 0.75f, hz + 0.05f), new Vector3(0.8f, 1.3f, 0.08f), door);
            for (int i = 0; i < 3; i++)
                b.Box(new Vector3(0f, 0.15f + i * 0.28f, hz + 0.95f - i * 0.28f), new Vector3(0.9f, 0.1f, 0.3f), plank);
            b.Beam(new Vector3(-0.45f, -0.1f, hz + 1.1f), new Vector3(-0.45f, floorY, hz + 0.15f), 0.05f, 4, logDark);
            b.Beam(new Vector3(0.45f, -0.1f, hz + 1.1f), new Vector3(0.45f, floorY, hz + 0.15f), 0.05f, 4, logDark);
            b.Blob(new Vector3(1.1f, 0.25f, hz + 0.7f), new Vector3(0.32f, 0.28f, 0.28f), 1, 0.15f, 5, sack);
            b.Blob(new Vector3(1.5f, 0.22f, hz + 0.3f), new Vector3(0.28f, 0.24f, 0.26f), 1, 0.15f, 6, sack);
            return b.Build("Granary");
        });
    }
}
