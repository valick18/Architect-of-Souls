using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>Models of buildings unlocked by technologies: farm field and well (more in AssetLibrary.Buildings2).</summary>
    public static partial class AssetLibrary
    {
        public static AssetMesh Farm() => Cached("farm", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int soil = b.Col(new Color(0.45f, 0.32f, 0.20f)), soilDark = b.Col(new Color(0.36f, 0.25f, 0.16f));
            int wheat = b.Col(new Color(0.90f, 0.78f, 0.36f)), wheatDark = b.Col(new Color(0.78f, 0.64f, 0.28f));
            int leaf = b.Col(new Color(0.42f, 0.66f, 0.27f)), fence = b.Col(LogDark), pumpkin = b.Col(new Color(0.95f, 0.55f, 0.15f));
            const float half = 3.8f;
            // thick soil slab (top at y = 0.1, bottom at -0.5) so the field never shows a gap on uneven ground
            b.Box(new Vector3(0f, -0.2f, 0f), new Vector3(half * 2f, 0.6f, half * 2f), soilDark, soil);
            var rng = new System.Random(12);
            for (int row = 0; row < 7; row++)
            {
                float z = -half + 0.6f + row * 1.08f;
                b.Box(new Vector3(0f, 0.12f, z), new Vector3(half * 2f - 0.6f, 0.12f, 0.45f), soilDark);
                for (int i = 0; i < 12; i++)
                {
                    float x = -half + 0.6f + i * 0.6f;
                    Vector3 p = new Vector3(x + (float)rng.NextDouble() * 0.1f, 0.15f, z);
                    if (row == 3 && i % 3 == 0) { b.Blob(p + Vector3.up * 0.15f, new Vector3(0.22f, 0.17f, 0.22f), 0, 0.15f, i, pumpkin); continue; }
                    float h = 0.5f + (float)rng.NextDouble() * 0.3f;
                    int c = (i + row) % 3 == 0 ? wheatDark : wheat;
                    b.TriDouble(p + new Vector3(-0.08f, 0f, 0f), p + new Vector3(0.08f, 0f, 0f), p + new Vector3(0.02f, h, 0f), leaf);
                    b.Cylinder(p + new Vector3(0.02f, h - 0.12f, 0f), 0.05f, 0.03f, 0.22f, 4, c);
                }
            }
            for (int i = 0; i <= 8; i++)
            {
                float t = -half + i * half * 0.25f;
                b.Beam(new Vector3(t, -0.3f, -half), new Vector3(t, 0.7f, -half), 0.05f, 4, fence);
                b.Beam(new Vector3(t, -0.3f, half), new Vector3(t, 0.7f, half), 0.05f, 4, fence);
                b.Beam(new Vector3(-half, -0.3f, t), new Vector3(-half, 0.7f, t), 0.05f, 4, fence);
                if (Mathf.Abs(t) > 0.8f) b.Beam(new Vector3(half, -0.3f, t), new Vector3(half, 0.7f, t), 0.05f, 4, fence);
            }
            b.Beam(new Vector3(-half, 0.55f, -half), new Vector3(half, 0.55f, -half), 0.035f, 4, fence);
            b.Beam(new Vector3(-half, 0.55f, half), new Vector3(half, 0.55f, half), 0.035f, 4, fence);
            b.Beam(new Vector3(-half, 0.55f, -half), new Vector3(-half, 0.55f, half), 0.035f, 4, fence);
            // scarecrow
            int cloth = b.Col(new Color(0.65f, 0.25f, 0.2f)), straw = b.Col(Thatch);
            b.Beam(new Vector3(1.5f, 0f, 0.4f), new Vector3(1.5f, 1.9f, 0.4f), 0.05f, 4, fence);
            b.Beam(new Vector3(1.0f, 1.45f, 0.4f), new Vector3(2.0f, 1.45f, 0.4f), 0.04f, 4, fence);
            b.Cylinder(new Vector3(1.5f, 1.0f, 0.4f), 0.2f, 0.16f, 0.55f, 6, cloth);
            b.Blob(new Vector3(1.5f, 1.75f, 0.4f), Vector3.one * 0.15f, 0, 0.1f, 3, straw);
            b.Cylinder(new Vector3(1.5f, 1.86f, 0.4f), 0.24f, 0f, 0.22f, 7, straw);
            return b.Build("Farm");
        });

        public static AssetMesh Well() => Cached("well", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), dark = b.Col(StoneDark), water = b.Col(new Color(0.25f, 0.5f, 0.8f), 0.9f);
            int log = b.Col(LogDark), roof = b.Col(Thatch), roofDark = b.Col(ThatchDark), rope = b.Col(new Color(0.85f, 0.78f, 0.55f));
            b.Cylinder(Vector3.zero, 0.95f, 0.9f, 0.85f, 10, stone, dark, 0.04f, new System.Random(2), dark);
            b.Cylinder(new Vector3(0f, 0.6f, 0f), 0.7f, 0.7f, 0.05f, 10, water);
            b.Beam(new Vector3(-0.8f, 0.8f, 0f), new Vector3(-0.8f, 2.1f, 0f), 0.07f, 5, log);
            b.Beam(new Vector3(0.8f, 0.8f, 0f), new Vector3(0.8f, 2.1f, 0f), 0.07f, 5, log);
            b.Beam(new Vector3(-0.85f, 1.75f, 0f), new Vector3(0.85f, 1.75f, 0f), 0.06f, 6, log);
            b.Beam(new Vector3(0f, 1.72f, 0f), new Vector3(0f, 1.1f, 0f), 0.012f, 3, rope);
            b.Cylinder(new Vector3(0f, 0.92f, 0f), 0.13f, 0.15f, 0.2f, 7, b.Col(new Color(0.5f, 0.33f, 0.18f)));
            Vector3 inside = new Vector3(0f, 2.3f, 0f);
            b.Quad(new Vector3(-1.1f, 1.95f, -0.75f), new Vector3(1.1f, 1.95f, -0.75f), new Vector3(1.1f, 2.6f, 0f), new Vector3(-1.1f, 2.6f, 0f), roof, inside);
            b.Quad(new Vector3(-1.1f, 1.95f, 0.75f), new Vector3(1.1f, 1.95f, 0.75f), new Vector3(1.1f, 2.6f, 0f), new Vector3(-1.1f, 2.6f, 0f), roofDark, inside);
            return b.Build("Well");
        });
    }
}
