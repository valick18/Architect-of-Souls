using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>Stage 13: new village buildings - shrine, smithy, tavern and barn.</summary>
    public static partial class AssetLibrary
    {
        /// <summary>
        /// Stage 31 (bug report «святилище потрібно переробити модель і зробити церкву»): the village sanctuary is a small
        /// church instead of a stone circle with a crystal. A stone plinth with steps, a whitewashed nave under a steep
        /// shingle roof, a round apse at the back, a porch with a carved door at the front (+Z, towards the village), arched
        /// windows that glow warm at night, a drum on the roof with a green onion dome, a golden cross and two lanterns by
        /// the steps. The footprint is the same (2.3), so nothing in the village has to move.
        /// </summary>
        /// <summary>Stage 51: humble rustic wooden chapel for early villages before Masonry is discovered.</summary>
        public static AssetMesh ShrineWooden51() => Cached("shrine_wood51", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank);
            int roof = b.Col(new Color(0.42f, 0.30f, 0.18f)), roofDark = b.Col(new Color(0.32f, 0.22f, 0.13f));
            int door = b.Col(Door), window = b.Col(new Color(1f, 0.80f, 0.45f), 0.3f, 1.0f);
            // Low timber deck + rustic log chapel nave
            b.Box(new Vector3(0f, 0.08f, 0f), new Vector3(2.8f, 0.18f, 3.4f), logDark, plank);
            b.Box(new Vector3(0f, 1.05f, -0.15f), new Vector3(2.1f, 1.85f, 2.6f), log, logDark);
            Vector3 inNave = new Vector3(0f, 1.2f, -0.15f);
            float eave = 1.95f, ridge = 3.15f, z0 = -1.65f, z1 = 1.35f;
            b.Quad(new Vector3(-1.35f, eave, z0), new Vector3(-1.35f, eave, z1), new Vector3(0f, ridge, z1), new Vector3(0f, ridge, z0), roof, inNave);
            b.Quad(new Vector3(1.35f, eave, z0), new Vector3(1.35f, eave, z1), new Vector3(0f, ridge, z1), new Vector3(0f, ridge, z0), roofDark, inNave);
            b.Tri(new Vector3(-1.05f, eave, 1.15f), new Vector3(1.05f, eave, 1.15f), new Vector3(0f, ridge - 0.05f, 1.15f), plank, inNave);
            b.Tri(new Vector3(-1.05f, eave, -1.45f), new Vector3(1.05f, eave, -1.45f), new Vector3(0f, ridge - 0.05f, -1.45f), plank, inNave);
            // Carved wooden door, warm windows & simple wooden cross on roof
            b.Box(new Vector3(0f, 0.78f, 1.18f), new Vector3(0.68f, 1.25f, 0.08f), door);
            foreach (float x in new[] { -1.07f, 1.07f })
                b.Box(new Vector3(x, 1.15f, -0.15f), new Vector3(0.05f, 0.45f, 0.45f), window);
            b.Box(new Vector3(0f, 3.65f, 0.85f), new Vector3(0.08f, 1.10f, 0.08f), logDark);
            b.Box(new Vector3(0f, 3.88f, 0.85f), new Vector3(0.55f, 0.08f, 0.08f), logDark);
            return b.Build("ShrineWooden51");
        });

        public static AssetMesh Shrine() => Cached("shrine31", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark);
            int wall = b.Col(new Color(0.93f, 0.91f, 0.85f)), wallShade = b.Col(new Color(0.84f, 0.81f, 0.74f));
            int roof = b.Col(new Color(0.36f, 0.25f, 0.18f)), roofDark = b.Col(new Color(0.28f, 0.19f, 0.14f));
            int dome = b.Col(new Color(0.24f, 0.52f, 0.36f), 0.45f), gold = b.Col(new Color(0.95f, 0.76f, 0.3f), 0.7f, 0.25f);
            int wood = b.Col(LogDark), door = b.Col(new Color(0.42f, 0.24f, 0.13f));
            int window = b.Col(new Color(1f, 0.82f, 0.5f), 0.4f, 1.1f), frame = b.Col(new Color(0.55f, 0.4f, 0.25f));
            int lamp = b.Col(new Color(1f, 0.85f, 0.45f), 0.3f, 2.4f);

            // plinth and steps
            b.Box(new Vector3(0f, 0.08f, -0.1f), new Vector3(3.3f, 0.26f, 4.1f), stoneDark, stone);
            b.Box(new Vector3(0f, 0.04f, 2.15f), new Vector3(1.4f, 0.16f, 0.4f), stoneDark, stone);
            Vector3 inNave = new Vector3(0f, 1.3f, -0.3f);
            // the nave
            b.Box(new Vector3(0f, 1.31f, -0.3f), new Vector3(2.3f, 2.2f, 2.9f), wall, wallShade);
            b.Box(new Vector3(0f, 0.32f, -0.3f), new Vector3(2.36f, 0.2f, 2.96f), wallShade);   // a painted base band
            // the gable roof with an overhang
            float eave = 2.38f, ridge = 3.45f, z0 = -1.95f, z1 = 1.35f;
            b.Quad(new Vector3(-1.42f, eave, z0), new Vector3(-1.42f, eave, z1), new Vector3(0f, ridge, z1), new Vector3(0f, ridge, z0), roof, inNave);
            b.Quad(new Vector3(1.42f, eave, z0), new Vector3(1.42f, eave, z1), new Vector3(0f, ridge, z1), new Vector3(0f, ridge, z0), roof, inNave);
            b.Tri(new Vector3(-1.15f, 2.41f, 1.25f), new Vector3(1.15f, 2.41f, 1.25f), new Vector3(0f, 3.35f, 1.25f), wall, inNave);
            b.Tri(new Vector3(-1.15f, 2.41f, -1.85f), new Vector3(1.15f, 2.41f, -1.85f), new Vector3(0f, 3.35f, -1.85f), wall, inNave);
            b.Beam(new Vector3(0f, ridge + 0.02f, z0), new Vector3(0f, ridge + 0.02f, z1), 0.05f, 4, roofDark);
            // the apse at the back with a conical roof
            b.Cylinder(new Vector3(0f, 0.2f, -1.8f), 0.95f, 0.95f, 1.95f, 12, wall, wallShade);
            b.Cylinder(new Vector3(0f, 2.15f, -1.8f), 1.08f, 0.12f, 0.75f, 12, roof, roofDark);
            // the porch, the door and a small cross above it
            b.Box(new Vector3(0f, 0.95f, 1.5f), new Vector3(1.3f, 1.5f, 0.7f), wall, wallShade);
            b.Quad(new Vector3(-0.8f, 1.7f, 1.12f), new Vector3(-0.8f, 1.7f, 1.95f), new Vector3(0f, 2.15f, 1.95f), new Vector3(0f, 2.15f, 1.12f), roof, new Vector3(0f, 1f, 1.5f));
            b.Quad(new Vector3(0.8f, 1.7f, 1.12f), new Vector3(0.8f, 1.7f, 1.95f), new Vector3(0f, 2.15f, 1.95f), new Vector3(0f, 2.15f, 1.12f), roof, new Vector3(0f, 1f, 1.5f));
            b.Tri(new Vector3(-0.65f, 1.71f, 1.86f), new Vector3(0.65f, 1.71f, 1.86f), new Vector3(0f, 2.08f, 1.86f), wall, new Vector3(0f, 1f, 1.5f));
            b.Box(new Vector3(0f, 0.85f, 1.86f), new Vector3(0.62f, 1.1f, 0.04f), door);
            b.Box(new Vector3(0f, 1.42f, 1.86f), new Vector3(0.72f, 0.06f, 0.05f), frame);
            b.Box(new Vector3(0f, 1.9f, 1.87f), new Vector3(0.05f, 0.24f, 0.03f), gold);
            b.Box(new Vector3(0f, 1.95f, 1.87f), new Vector3(0.16f, 0.04f, 0.03f), gold);
            // arched windows on both sides of the nave and in the apse
            foreach (float x in new[] { -1.16f, 1.16f })
                foreach (float z in new[] { -1.1f, -0.2f, 0.7f })
                {
                    b.Box(new Vector3(x, 1.45f, z), new Vector3(0.04f, 0.62f, 0.32f), window);
                    b.Box(new Vector3(x, 1.8f, z), new Vector3(0.05f, 0.1f, 0.38f), frame);
                    b.Box(new Vector3(x, 1.12f, z), new Vector3(0.06f, 0.05f, 0.4f), frame);
                }
            b.Box(new Vector3(0f, 1.4f, -2.76f), new Vector3(0.3f, 0.55f, 0.04f), window);
            // the drum, the onion dome and the cross
            Vector3 c = new Vector3(0f, 0f, -0.35f);
            b.Cylinder(c + new Vector3(0f, 3.05f, 0f), 0.5f, 0.5f, 0.75f, 10, wall, wallShade);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f + 0.3f;
                b.Box(c + new Vector3(Mathf.Cos(a) * 0.5f, 3.45f, Mathf.Sin(a) * 0.5f), new Vector3(0.1f, 0.34f, 0.1f), window);
            }
            b.Cylinder(c + new Vector3(0f, 3.78f, 0f), 0.56f, 0.56f, 0.06f, 10, roofDark);
            b.Ellipsoid(c + new Vector3(0f, 4.3f, 0f), new Vector3(0.62f, 0.55f, 0.62f), 8, 12, dome, d =>
            {
                float up = Mathf.Max(0f, d.y);
                float k = 0.62f * (1f - 0.42f * up);
                return new Vector3(d.x * k, d.y * 0.5f + up * up * up * 0.42f, d.z * k);   // an onion: round below, pointed on top
            });
            b.Beam(c + new Vector3(0f, 5.1f, 0f), c + new Vector3(0f, 5.85f, 0f), 0.035f, 4, gold);
            b.Box(c + new Vector3(0f, 5.6f, 0f), new Vector3(0.42f, 0.045f, 0.045f), gold);
            b.Box(c + new Vector3(0f, 5.78f, 0f), new Vector3(0.22f, 0.04f, 0.04f), gold);
            b.Box(c + new Vector3(0f, 5.3f, 0f), Vector3.one * 0.08f, gold);
            // two lanterns on posts by the steps
            foreach (float x in new[] { -0.95f, 0.95f })
            {
                b.Beam(new Vector3(x, 0.15f, 2.2f), new Vector3(x, 1.2f, 2.2f), 0.045f, 5, wood);
                b.Box(new Vector3(x, 1.3f, 2.2f), new Vector3(0.18f, 0.22f, 0.18f), lamp);
                b.Box(new Vector3(x, 1.45f, 2.2f), new Vector3(0.24f, 0.05f, 0.24f), roofDark);
            }
            return b.Build("Shrine");
        });

        /// <summary>Open-fronted smithy: stone back wall, forge with glowing coals and a chimney, anvil, quench barrel, tools.</summary>
        public static AssetMesh Smithy() => Cached("smithy", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark), log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank);
            int roof = b.Col(new Color(0.36f, 0.33f, 0.32f)), roofDark = b.Col(new Color(0.28f, 0.26f, 0.25f));
            int iron = b.Col(Iron, 0.5f), coal = b.Col(new Color(1f, 0.42f, 0.10f), 0.2f, 2.8f), water = b.Col(new Color(0.28f, 0.50f, 0.78f), 0.9f);
            int leather = b.Col(new Color(0.45f, 0.30f, 0.18f));
            const float hx = 2.3f, hz = 1.8f, wallH = 2.3f;
            b.Box(new Vector3(0f, 0.05f, 0f), new Vector3(hx * 2f + 0.24f, 0.2f, hz * 2f + 0.24f), stoneDark, stone);
            b.Box(new Vector3(0f, 0.17f + wallH * 0.5f, -hz + 0.16f), new Vector3(hx * 2f - 0.04f, wallH - 0.04f, 0.3f), stone, stoneDark);
            b.Box(new Vector3(-hx + 0.12f, 0.17f + wallH * 0.5f, 0.05f), new Vector3(0.2f, wallH - 0.04f, hz * 2f - 0.65f), log, logDark);
            for (int x = -1; x <= 1; x += 2)
                b.Beam(new Vector3(x * (hx - 0.1f), 0.1f, hz - 0.1f), new Vector3(x * (hx - 0.1f), 0.15f + wallH, hz - 0.1f), 0.13f, 6, logDark);
            b.Beam(new Vector3(-hx, 0.15f + wallH, hz - 0.1f), new Vector3(hx, 0.15f + wallH, hz - 0.1f), 0.13f, 6, logDark);
            float ry = 0.15f + wallH, ridge = ry + 1.3f, over = hx + 0.3f, half = hz + 0.45f;
            Vector3 inside = new Vector3(0f, ry + 0.4f, 0f);
            b.Quad(new Vector3(-over, ry, -half), new Vector3(over, ry, -half), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roof, inside);
            b.Quad(new Vector3(-over, ry, half), new Vector3(over, ry, half), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roofDark, inside);
            b.Tri(new Vector3(-hx, ry, -hz), new Vector3(-hx, ry, hz), new Vector3(-hx, ridge - 0.1f, 0f), plank, inside);
            b.Tri(new Vector3(hx, ry, -hz), new Vector3(hx, ry, hz), new Vector3(hx, ridge - 0.1f, 0f), plank, inside);
            // forge, coals and the chimney
            b.Box(new Vector3(1.3f, 0.65f, -1.0f), new Vector3(1.3f, 1.0f, 1.0f), stone, stoneDark);
            b.Box(new Vector3(1.3f, 1.17f, -0.95f), new Vector3(0.9f, 0.06f, 0.7f), coal);
            b.Box(new Vector3(1.3f, 0.6f, -0.48f), new Vector3(0.5f, 0.35f, 0.05f), coal);
            b.Box(new Vector3(1.3f, 2.6f, -1.2f), new Vector3(0.6f, 3.0f, 0.6f), stone, stoneDark);
            b.Box(new Vector3(0.45f, 0.55f, -1.0f), new Vector3(0.55f, 0.25f, 0.6f), leather, plank);   // bellows
            // anvil on a stump
            b.Cylinder(new Vector3(-0.4f, 0.15f, 0.5f), 0.32f, 0.28f, 0.55f, 8, logDark);
            b.Box(new Vector3(-0.4f, 0.8f, 0.5f), new Vector3(0.6f, 0.18f, 0.26f), iron);
            b.Box(new Vector3(-0.4f, 0.92f, 0.5f), new Vector3(0.75f, 0.08f, 0.3f), iron);
            // quench barrel, tools on the wall, iron bars
            b.Cylinder(new Vector3(-1.5f, 0.15f, 0.9f), 0.32f, 0.3f, 0.7f, 9, plank);
            b.Cylinder(new Vector3(-1.5f, 0.83f, 0.9f), 0.27f, 0.27f, 0.03f, 9, water);
            for (int i = 0; i < 4; i++)
            {
                float x = -1.4f + i * 0.45f;
                b.Beam(new Vector3(x, 1.9f, -hz + 0.33f), new Vector3(x, 1.3f, -hz + 0.33f), 0.03f, 4, iron);
                b.Box(new Vector3(x, 1.28f, -hz + 0.33f), new Vector3(0.14f, 0.1f, 0.06f), iron);
            }
            for (int i = 0; i < 3; i++) b.Box(new Vector3(-1.9f, 0.2f + i * 0.1f, 1.45f), new Vector3(0.12f, 0.08f, 0.7f), iron);
            return b.Build("Smithy");
        });

        /// <summary>Stage 73 (report 175819): Primitive / early-era Tavern (Шинкарня) for undeveloped villages:
        /// rustic single-storey timber &amp; wattle drinking hall with thick golden thatch roof, wooden porch awning,
        /// outdoor drinking table &amp; benches, ale barrels, warm window, and hanging wooden mug sign.</summary>
        public static AssetMesh TavernPrimitive73() => Cached("tavern_prim73", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank), clay = b.Col(new Color(0.76f, 0.67f, 0.54f));
            int thatch = b.Col(new Color(0.74f, 0.60f, 0.30f)), thatchDark = b.Col(new Color(0.58f, 0.45f, 0.22f));
            int stone = b.Col(StoneDark), door = b.Col(Door), win = b.Col(WindowGlow, 0.2f, 1.4f);
            int barrel = b.Col(new Color(0.48f, 0.32f, 0.17f)), hoop = b.Col(Iron, 0.4f), mug = b.Col(new Color(0.92f, 0.78f, 0.32f));

            // Packed-earth & timber deck base (reaches forward under the porch & outdoor table)
            b.Box(new Vector3(0f, -0.05f, 0.45f), new Vector3(5.6f, 0.46f, 5.2f), stone, plank);

            // Single-storey rustic wattle-and-log hall
            const float hx = 2.25f, hz = 1.65f, wallH = 2.15f;
            b.Box(new Vector3(0f, 0.18f + wallH * 0.5f, -0.25f), new Vector3(hx * 2f, wallH, hz * 2f), clay, logDark);
            // Corner log posts & horizontal wall beams
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Beam(new Vector3(sx * hx, 0.15f, -0.25f + sz * hz), new Vector3(sx * hx, 0.25f + wallH, -0.25f + sz * hz), 0.14f, 6, logDark);
            for (int i = 0; i < 3; i++)
            {
                float y = 0.38f + i * 0.85f;
                b.Beam(new Vector3(-hx, y, -0.25f + hz), new Vector3(hx, y, -0.25f + hz), 0.09f, 5, log);
            }

            // Thick rustic sloped thatch gable roof extending forward into a porch canopy
            Vector3 inside = new Vector3(0f, 2.2f, -0.25f);
            float eaveY = 0.18f + wallH - 0.05f, ridgeY = eaveY + 1.55f;
            b.Quad(new Vector3(-hx - 0.55f, eaveY, -0.25f - hz - 0.45f), new Vector3(hx + 0.55f, eaveY, -0.25f - hz - 0.45f),
                   new Vector3(hx + 0.55f, ridgeY, -0.25f), new Vector3(-hx - 0.55f, ridgeY, -0.25f), thatch, inside);
            b.Quad(new Vector3(-hx - 0.55f, eaveY - 0.18f, -0.25f + hz + 1.25f), new Vector3(hx + 0.55f, eaveY - 0.18f, -0.25f + hz + 1.25f),
                   new Vector3(hx + 0.55f, ridgeY, -0.25f), new Vector3(-hx - 0.55f, ridgeY, -0.25f), thatchDark, inside);
            b.Tri(new Vector3(-hx, eaveY, -0.25f - hz), new Vector3(-hx, eaveY, -0.25f + hz), new Vector3(-hx, ridgeY - 0.05f, -0.25f), logDark, inside);
            b.Tri(new Vector3(hx, eaveY, -0.25f - hz), new Vector3(hx, eaveY, -0.25f + hz), new Vector3(hx, ridgeY - 0.05f, -0.25f), logDark, inside);
            b.Beam(new Vector3(-hx - 0.6f, ridgeY + 0.04f, -0.25f), new Vector3(hx + 0.6f, ridgeY + 0.04f, -0.25f), 0.11f, 6, logDark);

            // Rustic porch support posts
            foreach (float px in new[] { -2.1f, -0.75f, 0.75f, 2.1f })
                b.Beam(new Vector3(px, 0.15f, 2.50f), new Vector3(px, eaveY - 0.12f, 2.50f), 0.09f, 5, logDark);

            // Stage 73 (report 222427): Grounded stone hearth chimney resting solidly on the base deck (y=0.12 to y=3.82, never floats during construction!)
            b.Box(new Vector3(1.45f, 1.97f, -1.25f), new Vector3(0.56f, 3.70f, 0.56f), stone);
            b.Box(new Vector3(1.45f, 3.84f, -1.25f), new Vector3(0.66f, 0.10f, 0.66f), logDark);

            // Doorway + warm lit windows + hanging mug sign
            b.Box(new Vector3(0f, 0.96f, 1.44f), new Vector3(0.98f, 1.56f, 0.12f), door);
            foreach (float wx in new[] { -1.35f, 1.35f })
            {
                b.Box(new Vector3(wx, 1.32f, 1.43f), new Vector3(0.68f, 0.62f, 0.10f), logDark);
                b.Box(new Vector3(wx, 1.32f, 1.46f), new Vector3(0.54f, 0.48f, 0.08f), win);
            }
            // Hanging wooden tavern sign with mug emblem
            b.Beam(new Vector3(0.75f, 1.95f, 2.50f), new Vector3(0.75f, 1.95f, 2.95f), 0.045f, 4, logDark);
            b.Box(new Vector3(0.75f, 1.68f, 2.86f), new Vector3(0.46f, 0.36f, 0.06f), plank);
            b.Cylinder(new Vector3(0.75f, 1.60f, 2.90f), 0.08f, 0.08f, 0.18f, 6, mug);

            // Outdoor wooden drinking table + 2 benches on the front porch deck
            b.Box(new Vector3(-1.25f, 0.72f, 2.10f), new Vector3(1.15f, 0.08f, 0.62f), plank);
            b.Box(new Vector3(-1.25f, 0.44f, 2.10f), new Vector3(0.14f, 0.50f, 0.46f), logDark);
            b.Box(new Vector3(-1.25f, 0.46f, 1.62f), new Vector3(1.05f, 0.07f, 0.22f), plank);
            b.Box(new Vector3(-1.25f, 0.46f, 2.58f), new Vector3(1.05f, 0.07f, 0.22f), plank);

            // Pair of wooden ale barrels on the right porch
            foreach (float bx in new[] { 1.35f, 1.85f })
            {
                b.Cylinder(new Vector3(bx, 0.18f, 2.02f), 0.22f, 0.20f, 0.62f, 8, barrel);
                b.Cylinder(new Vector3(bx, 0.34f, 2.02f), 0.23f, 0.23f, 0.04f, 8, hoop);
                b.Cylinder(new Vector3(bx, 0.64f, 2.02f), 0.22f, 0.22f, 0.04f, 8, hoop);
            }
            return b.Build("TavernPrimitive73");
        });

        /// <summary>Two-storey log tavern: wide door, lit windows, a hanging sign with a mug, lanterns, a table, benches, barrels.</summary>
        /// <summary>Stage 32 (report «корчма виглядає дивно: певні елементи літають в повітрі, а вхід вище в повітрі»): the
        /// table, the benches and the barrels stood outside the stone base, on the bare ground beside it, so on any slope
        /// they hung in the air; the sign hung off a thin pole. Now the base reaches forward into a stone terrace with
        /// the table and the benches on it, the barrels stand on the base at the side, the sign hangs on a bracket on the
        /// wall, and the foundation under it is as big as the terrace (BuildingView.FoundationOf). Steps lead up to the
        /// door when the ground in front is lower (BuildingView.Steps32).</summary>
        public static AssetMesh Tavern() => Cached("tavern32", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank), stone = b.Col(Stone), stoneDark = b.Col(StoneDark);
            int roof = b.Col(new Color(0.60f, 0.28f, 0.18f)), roofDark = b.Col(new Color(0.48f, 0.22f, 0.15f)), door = b.Col(Door), win = b.Col(WindowGlow, 0.2f, 1.6f);
            int sign = b.Col(new Color(0.78f, 0.62f, 0.30f)), mug = b.Col(new Color(0.95f, 0.85f, 0.40f)), lamp = b.Col(new Color(1f, 0.8f, 0.45f), 0.2f, 2.4f);
            int barrel = b.Col(new Color(0.50f, 0.33f, 0.18f)), hoop = b.Col(Iron, 0.4f);
            const float hx = 2.6f, hz = 2.0f, wallH = 3.6f;
            b.Box(new Vector3(0.2f, -0.05f, 0.55f), new Vector3(hx * 2f + 1.1f, 0.5f, hz * 2f + 1.4f), stoneDark, stone);   // Stage 32: base + terrace
            b.Box(new Vector3(0f, 0.2f + wallH * 0.5f, 0f), new Vector3(hx * 2f - 0.2f, wallH, hz * 2f - 0.2f), logDark);
            for (int i = 0; i < 10; i++)
            {
                float y = 0.35f + i * 0.36f;
                int c = (i & 1) == 0 ? log : logDark;
                b.Beam(new Vector3(-hx, y, hz - 0.05f), new Vector3(hx, y, hz - 0.05f), 0.19f, 6, c);
                b.Beam(new Vector3(-hx, y, -hz + 0.05f), new Vector3(hx, y, -hz + 0.05f), 0.19f, 6, c);
                b.Beam(new Vector3(-hx + 0.1f, y + 0.18f, -hz - 0.1f), new Vector3(-hx + 0.1f, y + 0.18f, hz + 0.1f), 0.19f, 6, c);
                b.Beam(new Vector3(hx - 0.1f, y + 0.18f, -hz - 0.1f), new Vector3(hx - 0.1f, y + 0.18f, hz + 0.1f), 0.19f, 6, c);
            }
            float ry = 0.2f + wallH + 0.1f, ridge = ry + 1.8f, over = hx + 0.35f, half = hz + 0.5f;
            Vector3 inside = new Vector3(0f, ry + 0.5f, 0f);
            b.Quad(new Vector3(-over, ry, -half), new Vector3(over, ry, -half), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roof, inside);
            b.Quad(new Vector3(-over, ry, half), new Vector3(over, ry, half), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roofDark, inside);
            b.Tri(new Vector3(-hx + 0.05f, ry, -hz), new Vector3(-hx + 0.05f, ry, hz), new Vector3(-hx + 0.05f, ridge - 0.1f, 0f), logDark, inside);
            b.Tri(new Vector3(hx - 0.05f, ry, -hz), new Vector3(hx - 0.05f, ry, hz), new Vector3(hx - 0.05f, ridge - 0.1f, 0f), logDark, inside);
            b.Box(new Vector3(-1.5f, ridge - 0.2f, -0.7f), new Vector3(0.6f, 1.8f, 0.6f), stone, stoneDark);
            b.Box(new Vector3(0f, 1.0f, hz + 0.08f), new Vector3(1.2f, 1.6f, 0.12f), door);
            foreach (float x in new[] { -1.7f, -0.9f, 0.9f, 1.7f })
            {
                if (Mathf.Abs(x) > 1.2f) b.Box(new Vector3(x, 1.4f, hz + 0.08f), new Vector3(0.5f, 0.5f, 0.1f), win);
                b.Box(new Vector3(x, 2.9f, hz + 0.08f), new Vector3(0.45f, 0.45f, 0.1f), win);
            }
            b.Box(new Vector3(1.0f, 2.3f, hz + 0.3f), new Vector3(0.08f, 0.08f, 0.6f), logDark);   // Stage 32: a short bracket on the wall
            b.Box(new Vector3(1.0f, 2.0f, hz + 0.5f), new Vector3(0.06f, 0.5f, 0.6f), sign);
            b.Cylinder(new Vector3(1.05f, 1.85f, hz + 0.5f), 0.1f, 0.1f, 0.25f, 6, mug);
            foreach (float x in new[] { -0.85f, 0.85f }) b.Octa(new Vector3(x, 2.0f, hz + 0.2f), 0.12f, lamp);
            // Stage 32: the table and its benches on the terrace (top of the base: y = 0.2)
            b.Box(new Vector3(-1.7f, 0.85f, hz + 0.75f), new Vector3(1.2f, 0.08f, 0.5f), plank);
            b.Beam(new Vector3(-1.7f, 0.2f, hz + 0.75f), new Vector3(-1.7f, 0.85f, hz + 0.75f), 0.07f, 4, logDark);
            foreach (float bz in new[] { hz + 0.35f, hz + 1.15f })
            {
                b.Box(new Vector3(-1.7f, 0.52f, bz), new Vector3(1.1f, 0.06f, 0.22f), plank);
                b.Box(new Vector3(-2.15f, 0.36f, bz), new Vector3(0.06f, 0.32f, 0.16f), logDark);
                b.Box(new Vector3(-1.25f, 0.36f, bz), new Vector3(0.06f, 0.32f, 0.16f), logDark);
            }
            for (int i = 0; i < 2; i++) Barrel(b, new Vector3(hx + 0.42f, 0.2f, -0.6f + i * 0.75f), barrel, hoop);   // Stage 32: on the base
            return b.Build("Tavern");
        });

        /// <summary>Big red barn: gable end with double doors facing the village, a hay loft, hay bales, white trims.</summary>
        public static AssetMesh Barn() => Cached("barn", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int wall = b.Col(new Color(0.58f, 0.24f, 0.17f)), wallDark = b.Col(new Color(0.46f, 0.19f, 0.14f)), trim = b.Col(new Color(0.92f, 0.90f, 0.84f));
            int roof = b.Col(new Color(0.40f, 0.38f, 0.36f)), roofDark = b.Col(new Color(0.32f, 0.30f, 0.29f)), stoneDark = b.Col(StoneDark), stone = b.Col(Stone);
            int door = b.Col(new Color(0.38f, 0.17f, 0.12f)), hay = b.Col(Hay), hayDark = b.Col(ThatchDark), logDark = b.Col(LogDark);
            const float hx = 2.8f, hz = 2.2f, wallH = 2.8f;
            b.Box(new Vector3(0f, 0f, 0f), new Vector3(hx * 2f + 0.2f, 0.3f, hz * 2f + 0.2f), stoneDark, stone);
            b.Box(new Vector3(0f, 0.15f + wallH * 0.5f, 0f), new Vector3(hx * 2f, wallH, hz * 2f), wall, wallDark);
            for (int i = -5; i <= 5; i++)
            {
                b.Box(new Vector3(i * 0.5f, 0.15f + wallH * 0.5f, -hz - 0.01f), new Vector3(0.04f, wallH, 0.02f), wallDark);
                if (Mathf.Abs(i) > 2) b.Box(new Vector3(i * 0.5f, 0.15f + wallH * 0.5f, hz + 0.01f), new Vector3(0.04f, wallH, 0.02f), wallDark);
            }
            float ry = 0.15f + wallH, ridge = ry + 2.2f, overZ = hz + 0.35f, halfX = hx + 0.4f;
            Vector3 inside = new Vector3(0f, ry + 0.6f, 0f);
            b.Quad(new Vector3(-halfX, ry, -overZ), new Vector3(-halfX, ry, overZ), new Vector3(0f, ridge, overZ), new Vector3(0f, ridge, -overZ), roof, inside);
            b.Quad(new Vector3(halfX, ry, -overZ), new Vector3(halfX, ry, overZ), new Vector3(0f, ridge, overZ), new Vector3(0f, ridge, -overZ), roofDark, inside);
            b.Tri(new Vector3(-hx, ry, hz), new Vector3(hx, ry, hz), new Vector3(0f, ridge - 0.1f, hz), wall, inside);
            b.Tri(new Vector3(-hx, ry, -hz), new Vector3(hx, ry, -hz), new Vector3(0f, ridge - 0.1f, -hz), wall, inside);
            b.Box(new Vector3(0f, 1.3f, hz + 0.04f), new Vector3(2.2f, 2.3f, 0.1f), door);
            b.Box(new Vector3(0f, 1.3f, hz + 0.1f), new Vector3(0.08f, 2.3f, 0.04f), trim);
            b.Box(new Vector3(0f, 2.47f, hz + 0.1f), new Vector3(2.3f, 0.1f, 0.04f), trim);
            b.Box(new Vector3(0f, 0.17f, hz + 0.1f), new Vector3(2.3f, 0.1f, 0.04f), trim);
            foreach (float s in new[] { -1f, 1f })
            {
                b.Beam(new Vector3(s * 0.08f, 0.25f, hz + 0.12f), new Vector3(s * 1.05f, 2.4f, hz + 0.12f), 0.04f, 4, trim);
                b.Beam(new Vector3(s * 1.05f, 0.25f, hz + 0.12f), new Vector3(s * 0.08f, 2.4f, hz + 0.12f), 0.04f, 4, trim);
            }
            b.Box(new Vector3(0f, 3.6f, hz + 0.04f), new Vector3(0.9f, 0.8f, 0.1f), door);
            b.Box(new Vector3(0f, 3.3f, hz + 0.18f), new Vector3(0.7f, 0.2f, 0.22f), hay);
            b.Beam(new Vector3(0f, ridge - 0.35f, hz), new Vector3(0f, ridge - 0.35f, hz + 0.7f), 0.07f, 4, logDark);
            b.Box(new Vector3(-2.2f, 0.45f, hz + 0.5f), new Vector3(0.9f, 0.6f, 0.6f), hay, hayDark);
            b.Box(new Vector3(-2.1f, 1.05f, hz + 0.45f), new Vector3(0.8f, 0.6f, 0.55f), hay, hayDark);
            b.Box(new Vector3(2.2f, 0.45f, hz + 0.5f), new Vector3(0.9f, 0.6f, 0.6f), hay, hayDark);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    b.Box(new Vector3(x * hx, 0.15f + wallH * 0.5f, z * hz), new Vector3(0.14f, wallH, 0.14f), trim);
            return b.Build("Barn");
        });
    }
}
