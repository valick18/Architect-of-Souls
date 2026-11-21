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

        // Stage 33 (report: «криниця виглядає наче забетонована, що немає куди відра навіть опустити»): the well was a solid
        // stone drum with a blue disc on its lid. Now it is an open shaft: three courses of dressed stones round a dark hole
        // with the water deep inside, a plank rim, two posts with a windlass and a crank, a rope with a wooden bucket over
        // the opening and a thatched gable roof.
        public static AssetMesh Well() => Cached("well33", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(Stone), dark = b.Col(StoneDark), shaft = b.Col(new Color(0.09f, 0.09f, 0.11f));
            int water = b.Col(new Color(0.12f, 0.30f, 0.50f), 0.95f), plank = b.Col(Log), log = b.Col(LogDark);
            int roof = b.Col(Thatch), roofDark = b.Col(ThatchDark), rope = b.Col(new Color(0.85f, 0.78f, 0.55f));
            int iron = b.Col(new Color(0.30f, 0.30f, 0.33f), 0.5f);
            const int n = 12;
            const float rOut = 0.95f, rIn = 0.66f, wall = 0.9f;
            float mid = (rOut + rIn) * 0.5f, thick = rOut - rIn, arc = 2f * Mathf.PI * mid / n;
            b.Cylinder(new Vector3(0f, -0.05f, 0f), 1.14f, 1.1f, 0.1f, 12, dark);   // stone apron
            for (int course = 0; course < 3; course++)
            {
                float y = 0.15f + course * 0.27f;
                for (int i = 0; i < n; i++)
                {
                    float ang = (i + (course % 2) * 0.5f) * 360f / n;
                    var rot = Quaternion.Euler(0f, ang, 0f);
                    b.SetTRS(rot * new Vector3(mid, y, 0f), rot, Vector3.one);
                    b.Box(Vector3.zero, new Vector3(thick, 0.25f, arc * 0.94f), (i + course) % 3 == 0 ? dark : stone);
                }
            }
            b.ResetTransform();
            for (int i = 0; i < 16; i++)   // the dark inner face of the shaft
            {
                float a0 = i * Mathf.PI * 2f / 16f, a1 = (i + 1) * Mathf.PI * 2f / 16f;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * rIn, 0.02f, Mathf.Sin(a0) * rIn), p1 = new Vector3(Mathf.Cos(a1) * rIn, 0.02f, Mathf.Sin(a1) * rIn);
                Vector3 h = Vector3.up * (wall + 0.04f);
                b.Quad(p0, p1, p1 + h, p0 + h, shaft, (p0 + p1) * 2f + h * 0.5f);
            }
            b.Cylinder(new Vector3(0f, 0.02f, 0f), rIn, rIn, 0.03f, 16, shaft);                 // the depth
            b.Cylinder(new Vector3(0f, 0.06f, 0f), rIn * 0.95f, rIn * 0.95f, 0.02f, 16, water);  // water far down
            for (int i = 0; i < n; i++)   // plank rim
            {
                float ang = (i + 0.25f) * 360f / n;
                var rot = Quaternion.Euler(0f, ang, 0f);
                b.SetTRS(rot * new Vector3(mid, wall + 0.03f, 0f), rot, Vector3.one);
                b.Box(Vector3.zero, new Vector3(thick + 0.06f, 0.06f, arc * 0.98f), plank);
            }
            b.ResetTransform();
            b.Beam(new Vector3(-1.04f, -0.05f, 0f), new Vector3(-1.04f, 2.15f, 0f), 0.07f, 6, log);   // posts
            b.Beam(new Vector3(1.04f, -0.05f, 0f), new Vector3(1.04f, 2.15f, 0f), 0.07f, 6, log);
            b.Beam(new Vector3(-1.1f, 1.45f, 0f), new Vector3(1.1f, 1.45f, 0f), 0.09f, 8, plank);      // windlass
            b.Beam(new Vector3(1.1f, 1.45f, 0f), new Vector3(1.22f, 1.45f, 0f), 0.03f, 5, iron);
            b.Beam(new Vector3(1.22f, 1.45f, 0f), new Vector3(1.22f, 1.17f, 0f), 0.025f, 5, iron);     // crank arm
            b.Beam(new Vector3(1.22f, 1.17f, 0f), new Vector3(1.38f, 1.17f, 0f), 0.03f, 5, log);       // handle
            // Stage 34: the rope and the bucket are moving parts of the view (BuildingView.Well33: AssetLibrary.WellRope34 / WellBucket34)
            b.Cylinder(new Vector3(0f, 1.36f, 0f), 0.1f, 0.1f, 0.18f, 8, rope);   // rope wound on the windlass
            b.Beam(new Vector3(-1.1f, 2.1f, 0f), new Vector3(1.1f, 2.1f, 0f), 0.06f, 6, log);
            Vector3 inside = new Vector3(0f, 2.3f, 0f);
            b.Quad(new Vector3(-1.25f, 1.95f, -0.8f), new Vector3(1.25f, 1.95f, -0.8f), new Vector3(1.25f, 2.6f, 0f), new Vector3(-1.25f, 2.6f, 0f), roof, inside);
            b.Quad(new Vector3(-1.25f, 1.95f, 0.8f), new Vector3(1.25f, 1.95f, 0.8f), new Vector3(1.25f, 2.6f, 0f), new Vector3(-1.25f, 2.6f, 0f), roofDark, inside);
            return b.Build("Well");
        });
    }
}
