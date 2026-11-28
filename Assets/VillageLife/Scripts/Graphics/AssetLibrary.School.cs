using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>Fix pack 6B: the village school.</summary>
    public static partial class AssetLibrary
    {
        /// <summary>Fix pack 6B: a small log school with a plank roof: an open door to the village (+Z), windows, rows of
        /// benches and a blackboard inside, a blackboard and two benches by the door outside, a little bell on a post.</summary>
        public static AssetMesh School() => Cached("school", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int log = b.Col(Log), logDark = b.Col(LogDark), plank = b.Col(Plank), stone = b.Col(Stone), stoneDark = b.Col(StoneDark);
            int roof = b.Col(new Color(0.47f, 0.36f, 0.24f)), roofDark = b.Col(new Color(0.38f, 0.29f, 0.19f));
            int door = b.Col(Door), win = b.Col(WindowGlow, 0.2f, 1.4f);
            int board = b.Col(new Color(0.16f, 0.30f, 0.22f)), chalk = b.Col(new Color(0.93f, 0.93f, 0.88f), 0.1f, 0.4f);
            int bell = b.Col(new Color(0.85f, 0.66f, 0.25f), 0.6f);
            const float hx = 2.3f, hz = 1.8f;
            void Bench(Vector3 c, float len)
            {
                b.Box(c + new Vector3(0f, 0.42f, 0f), new Vector3(len, 0.07f, 0.3f), plank);
                foreach (float s in new[] { -1f, 1f })
                    b.Box(c + new Vector3(s * (len * 0.5f - 0.12f), 0.21f, 0f), new Vector3(0.08f, 0.42f, 0.26f), logDark);
            }
            b.Box(new Vector3(0f, -0.05f, 0f), new Vector3(hx * 2f + 0.3f, 0.4f, hz * 2f + 0.3f), stoneDark, stone);
            b.Box(new Vector3(0f, 0.17f, 0f), new Vector3(hx * 2f - 0.3f, 0.05f, hz * 2f - 0.3f), plank);   // floor
            for (int i = 0; i < 7; i++)
            {
                float y = 0.3f + i * 0.34f;
                int c = (i & 1) == 0 ? log : logDark;
                b.Beam(new Vector3(-hx, y, -hz + 0.05f), new Vector3(hx, y, -hz + 0.05f), 0.18f, 6, c);
                b.Beam(new Vector3(-hx + 0.1f, y + 0.17f, -hz - 0.1f), new Vector3(-hx + 0.1f, y + 0.17f, hz + 0.1f), 0.18f, 6, c);
                b.Beam(new Vector3(hx - 0.1f, y + 0.17f, -hz - 0.1f), new Vector3(hx - 0.1f, y + 0.17f, hz + 0.1f), 0.18f, 6, c);
                // the front wall leaves the doorway open
                b.Beam(new Vector3(-hx, y, hz - 0.05f), new Vector3(-0.6f, y, hz - 0.05f), 0.18f, 6, c);
                b.Beam(new Vector3(0.6f, y, hz - 0.05f), new Vector3(hx, y, hz - 0.05f), 0.18f, 6, c);
            }
            b.Box(new Vector3(0f, 2.3f, hz - 0.05f), new Vector3(1.3f, 0.4f, 0.32f), logDark);   // lintel over the door
            b.Box(new Vector3(0.72f, 1.15f, hz + 0.38f), new Vector3(0.08f, 1.9f, 0.85f), door);   // the door stands open
            // Stage 72 (report 170856): only left front window (-1.5f) so the right chalkboard (+1.55f) never overlaps a window!
            b.Box(new Vector3(-1.5f, 1.4f, hz + 0.12f), new Vector3(0.6f, 0.5f, 0.1f), win);
            foreach (float x in new[] { -1f, 1f }) b.Box(new Vector3(x * (hx + 0.06f), 1.4f, 0f), new Vector3(0.1f, 0.55f, 0.9f), win);
            float ry = 2.55f, ridge = ry + 1.4f, over = hx + 0.35f, half = hz + 0.5f;
            Vector3 inside = new Vector3(0f, ry + 0.4f, 0f);
            b.Quad(new Vector3(-over, ry, -half), new Vector3(over, ry, -half), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roof, inside);
            b.Quad(new Vector3(-over, ry, half), new Vector3(over, ry, half), new Vector3(over, ridge, 0f), new Vector3(-over, ridge, 0f), roofDark, inside);
            b.Tri(new Vector3(-hx + 0.05f, ry, -hz), new Vector3(-hx + 0.05f, ry, hz), new Vector3(-hx + 0.05f, ridge - 0.1f, 0f), plank, inside);
            b.Tri(new Vector3(hx - 0.05f, ry, -hz), new Vector3(hx - 0.05f, ry, hz), new Vector3(hx - 0.05f, ridge - 0.1f, 0f), plank, inside);
            // inside: the teacher's blackboard on the back wall, a desk, three rows of benches
            b.Box(new Vector3(0f, 1.35f, -hz + 0.26f), new Vector3(1.7f, 0.8f, 0.06f), board);
            b.Box(new Vector3(-0.2f, 1.5f, -hz + 0.3f), new Vector3(0.9f, 0.04f, 0.01f), chalk);
            b.Box(new Vector3(0.1f, 1.3f, -hz + 0.3f), new Vector3(0.7f, 0.04f, 0.01f), chalk);
            b.Box(new Vector3(1.4f, 0.7f, -0.95f), new Vector3(0.75f, 0.08f, 0.45f), plank);
            b.Box(new Vector3(1.4f, 0.42f, -0.95f), new Vector3(0.6f, 0.5f, 0.06f), logDark);
            foreach (float z in new[] { -0.3f, 0.35f, 1.0f }) Bench(new Vector3(-0.35f, 0.15f, z), 2.4f);
            // outside: a blackboard on the wall by the door and two benches flanking the left and right sides of the door
            b.Box(new Vector3(1.55f, 1.25f, hz + 0.16f), new Vector3(1.0f, 0.65f, 0.06f), board);
            b.Box(new Vector3(1.5f, 1.35f, hz + 0.2f), new Vector3(0.6f, 0.03f, 0.01f), chalk);
            b.Box(new Vector3(1.45f, 1.18f, hz + 0.2f), new Vector3(0.45f, 0.03f, 0.01f), chalk);
            Bench(new Vector3(1.48f, 0.1f, hz + 0.92f), 1.35f);
            Bench(new Vector3(-1.28f, 0.1f, hz + 0.92f), 1.35f);
            // the school bell
            b.Beam(new Vector3(-1.9f, 0.1f, hz + 0.9f), new Vector3(-1.9f, 2.2f, hz + 0.9f), 0.06f, 5, logDark);
            b.Beam(new Vector3(-1.9f, 2.15f, hz + 0.9f), new Vector3(-1.45f, 2.15f, hz + 0.9f), 0.04f, 4, logDark);
            b.Cylinder(new Vector3(-1.45f, 1.8f, hz + 0.9f), 0.16f, 0.07f, 0.3f, 8, bell);
            return b.Build("School");
        });
    }
}
