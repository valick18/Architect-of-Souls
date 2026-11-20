using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>Stage 13: new village buildings - shrine, smithy, tavern and barn.</summary>
    public static partial class AssetLibrary
    {
        /// <summary>Stone circle on a round platform, an altar with a glowing crystal, a carved pole and two braziers.</summary>
        public static AssetMesh Shrine() => Cached("shrine", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            var rng = new System.Random(901);
            int stone = b.Col(Stone), stoneDark = b.Col(StoneDark), moss = b.Col(new Color(0.40f, 0.56f, 0.27f));
            int wood = b.Col(LogDark), cloth = b.Col(new Color(0.85f, 0.20f, 0.20f));
            int glow = b.Col(new Color(1f, 0.85f, 0.45f), 0.3f, 2.6f), crystal = b.Col(new Color(0.65f, 0.85f, 1f), 0.8f, 2.2f);
            b.Cylinder(new Vector3(0f, -0.1f, 0f), 1.9f, 1.75f, 0.3f, 14, stoneDark, stone, 0.03f, rng);
            b.Cylinder(new Vector3(0f, 0.2f, 0f), 1.2f, 1.05f, 0.22f, 12, stone, stone, 0.02f, rng);
            for (int i = 0; i < 6; i++)
            {
                if (i == 1) continue;   // the entrance faces the village (+Z)
                float a = i * Mathf.PI * 2f / 6f + 0.26f;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 1.55f;
                float h = 1.1f + (i % 3) * 0.25f;
                b.Box(p + new Vector3(0f, 0.2f + h * 0.5f, 0f), new Vector3(0.32f, h, 0.26f), i % 2 == 0 ? stone : stoneDark, moss);
            }
            b.Box(new Vector3(0f, 0.75f, 0f), new Vector3(0.9f, 0.6f, 0.6f), stone, stoneDark);
            b.Octa(new Vector3(0f, 1.35f, 0f), 0.28f, crystal);
            b.Beam(new Vector3(0f, 0.2f, -0.9f), new Vector3(0f, 2.9f, -0.9f), 0.11f, 6, wood);
            b.Box(new Vector3(0f, 2.6f, -0.9f), new Vector3(0.7f, 0.12f, 0.12f), wood);
            b.Box(new Vector3(0.28f, 2.25f, -0.84f), new Vector3(0.12f, 0.6f, 0.02f), cloth);
            foreach (float x in new[] { -0.75f, 0.75f })
            {
                b.Cylinder(new Vector3(x, 0.2f, 1.2f), 0.12f, 0.2f, 0.55f, 7, stoneDark);
                b.Octa(new Vector3(x, 0.85f, 1.2f), 0.14f, glow);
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
            b.Box(new Vector3(0f, 0.05f, 0f), new Vector3(hx * 2f + 0.2f, 0.2f, hz * 2f + 0.2f), stoneDark, stone);
            b.Box(new Vector3(0f, 0.15f + wallH * 0.5f, -hz + 0.15f), new Vector3(hx * 2f, wallH, 0.3f), stone, stoneDark);
            b.Box(new Vector3(-hx + 0.1f, 0.15f + wallH * 0.5f, -0.2f), new Vector3(0.2f, wallH, hz * 2f - 0.4f), log, logDark);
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

        /// <summary>Two-storey log tavern: wide door, lit windows, a hanging sign with a mug, lanterns, a table, benches, barrels.</summary>
        public static AssetMesh Tavern() => Cached("tavern", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank), stone = b.Col(Stone), stoneDark = b.Col(StoneDark);
            int roof = b.Col(new Color(0.60f, 0.28f, 0.18f)), roofDark = b.Col(new Color(0.48f, 0.22f, 0.15f)), door = b.Col(Door), win = b.Col(WindowGlow, 0.2f, 1.6f);
            int sign = b.Col(new Color(0.78f, 0.62f, 0.30f)), mug = b.Col(new Color(0.95f, 0.85f, 0.40f)), lamp = b.Col(new Color(1f, 0.8f, 0.45f), 0.2f, 2.4f);
            int barrel = b.Col(new Color(0.50f, 0.33f, 0.18f)), hoop = b.Col(Iron, 0.4f);
            const float hx = 2.6f, hz = 2.0f, wallH = 3.6f;
            b.Box(new Vector3(0f, -0.05f, 0f), new Vector3(hx * 2f + 0.3f, 0.5f, hz * 2f + 0.3f), stoneDark, stone);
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
            b.Box(new Vector3(hx + 0.02f, 1.4f, 0f), new Vector3(0.1f, 0.5f, 0.7f), win);
            b.Box(new Vector3(-hx - 0.02f, 2.9f, 0.6f), new Vector3(0.1f, 0.45f, 0.6f), win);
            b.Beam(new Vector3(1.0f, 2.3f, hz + 0.1f), new Vector3(1.0f, 2.3f, hz + 0.9f), 0.05f, 4, logDark);
            b.Box(new Vector3(1.0f, 1.95f, hz + 0.75f), new Vector3(0.06f, 0.5f, 0.7f), sign);
            b.Cylinder(new Vector3(1.05f, 1.8f, hz + 0.75f), 0.1f, 0.1f, 0.25f, 6, mug);
            foreach (float x in new[] { -0.85f, 0.85f }) b.Octa(new Vector3(x, 2.0f, hz + 0.2f), 0.12f, lamp);
            b.Box(new Vector3(-1.7f, 0.55f, hz + 0.75f), new Vector3(1.2f, 0.08f, 0.5f), plank);
            b.Beam(new Vector3(-1.7f, 0.1f, hz + 0.75f), new Vector3(-1.7f, 0.55f, hz + 0.75f), 0.07f, 4, logDark);
            b.Box(new Vector3(-1.7f, 0.35f, hz + 0.3f), new Vector3(1.1f, 0.06f, 0.22f), plank);
            b.Box(new Vector3(-1.7f, 0.35f, hz + 1.2f), new Vector3(1.1f, 0.06f, 0.22f), plank);
            for (int i = 0; i < 2; i++) Barrel(b, new Vector3(hx + 0.35f, 0.1f, -0.6f + i * 0.75f), barrel, hoop);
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
