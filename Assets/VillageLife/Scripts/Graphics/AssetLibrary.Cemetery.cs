using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>Stage 13: cemetery props - stone posts and picket fence, a roofed gate with a cross, a memorial cross,
    /// a bench, lanterns, grave mounds (with a stone border for stone graves), five kinds of grave markers, candles, flowers.</summary>
    public static partial class AssetLibrary
    {
        static readonly Color GraveStone = new Color(0.64f, 0.64f, 0.62f), GraveStoneDark = new Color(0.50f, 0.50f, 0.49f);
        static readonly Color GraveEarth = new Color(0.40f, 0.30f, 0.20f), GraveEarthTop = new Color(0.33f, 0.42f, 0.22f);
        static readonly Color GraveWood = new Color(0.45f, 0.32f, 0.20f), GraveWoodDark = new Color(0.35f, 0.24f, 0.15f);

        public static AssetMesh CemeteryPost() => Cached("cem_post", () =>
        {
            var b = new MeshBuilder();
            int s = b.Col(GraveStone), d = b.Col(GraveStoneDark);
            b.Box(new Vector3(0f, 0.25f, 0f), new Vector3(0.3f, 1.0f, 0.3f), s, d);
            b.Box(new Vector3(0f, 0.8f, 0f), new Vector3(0.38f, 0.1f, 0.38f), d);
            b.Cylinder(new Vector3(0f, 0.85f, 0f), 0.13f, 0f, 0.18f, 4, d);
            return b.Build("CemPost");
        });

        /// <summary>Picket fence segment along local Z (two rails, pointed pickets).</summary>
        public static AssetMesh CemeteryPickets(float len)
        {
            int key = Mathf.RoundToInt(len * 10f);
            return Cached("cem_pick" + key, () =>
            {
                var b = new MeshBuilder();
                int w = b.Col(GraveWood), dk = b.Col(GraveWoodDark);
                float h = len * 0.5f;
                b.Box(new Vector3(0f, 0.3f, 0f), new Vector3(0.05f, 0.06f, len), dk);
                b.Box(new Vector3(0f, 0.62f, 0f), new Vector3(0.05f, 0.06f, len), dk);
                int n = Mathf.Max(2, Mathf.RoundToInt(len / 0.26f));
                for (int i = 0; i < n; i++)
                {
                    float z = -h + 0.13f + i * (len - 0.26f) / Mathf.Max(1, n - 1);
                    b.Box(new Vector3(0f, 0.35f, z), new Vector3(0.04f, 0.8f, 0.09f), w);
                    b.Cylinder(new Vector3(0f, 0.75f, z), 0.065f, 0f, 0.12f, 4, w);
                }
                return b.Build("CemPickets");
            });
        }

        /// <summary>Two stone pillars, a beam resting solidly on the capitals, a gable roof and a cross on top (width along local X).</summary>
        public static AssetMesh CemeteryGate() => Cached("cem_gate", () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int s = b.Col(GraveStone), d = b.Col(GraveStoneDark), w = b.Col(GraveWood), roof = b.Col(new Color(0.36f, 0.30f, 0.26f));
            foreach (float x in new[] { -1.5f, 1.5f })
            {
                // Grounded stone pillar from y=-0.35 to y=1.88, with stone capital from y=1.86 to y=1.98 (flush under beam at y=1.96)
                b.Box(new Vector3(x, 0.765f, 0f), new Vector3(0.42f, 2.23f, 0.42f), s, d);
                b.Box(new Vector3(x, 1.92f, 0f), new Vector3(0.52f, 0.12f, 0.52f), d);
            }
            // Crossbeam resting directly on the pillar capitals (bottom at y=1.96, top at y=2.14)
            b.Box(new Vector3(0f, 2.05f, 0f), new Vector3(3.56f, 0.18f, 0.34f), w);
            Vector3 inside = new Vector3(0f, 1.8f, 0f);
            b.Quad(new Vector3(-1.82f, 2.10f, -0.46f), new Vector3(1.82f, 2.10f, -0.46f), new Vector3(1.82f, 2.55f, 0f), new Vector3(-1.82f, 2.55f, 0f), roof, inside);
            b.Quad(new Vector3(-1.82f, 2.10f, 0.46f), new Vector3(1.82f, 2.10f, 0.46f), new Vector3(1.82f, 2.55f, 0f), new Vector3(-1.82f, 2.55f, 0f), roof, inside);
            // Solid wooden gable end-caps so the roof rests cleanly on the beam
            foreach (float x in new[] { -1.72f, 1.72f })
                b.Tri(new Vector3(x, 2.12f, -0.42f), new Vector3(x, 2.12f, 0.42f), new Vector3(x, 2.54f, 0f), w, inside);
            b.Box(new Vector3(0f, 2.9f, 0f), new Vector3(0.08f, 0.7f, 0.08f), w);
            b.Box(new Vector3(0f, 3.02f, 0f), new Vector3(0.4f, 0.08f, 0.08f), w);
            return b.Build("CemGate");
        });

        public static AssetMesh MemorialCross() => Cached("cem_memorial", () =>
        {
            var b = new MeshBuilder();
            int s = b.Col(GraveStone, 0.2f), d = b.Col(GraveStoneDark, 0.2f);
            b.Box(new Vector3(0f, 0.05f, 0f), new Vector3(1.3f, 0.3f, 1.3f), d, s);
            b.Box(new Vector3(0f, 0.3f, 0f), new Vector3(0.9f, 0.2f, 0.9f), s, s);
            b.Box(new Vector3(0f, 1.35f, 0f), new Vector3(0.22f, 2.0f, 0.22f), s, d);
            b.Box(new Vector3(0f, 1.85f, 0f), new Vector3(0.95f, 0.2f, 0.2f), s, d);
            return b.Build("MemorialCross");
        });

        /// <summary>
        /// Stage 20: a stone grave like the memorial: a stone kerb sunk into the ground (never buried by the slope),
        /// gravel or grass inside, and at the head (local -Z) a stone cross on a stepped pedestal facing +Z (the gate).
        /// v: 0 cross on a pedestal, 1 headstone with a cross, 2 tall cross with a slab.
        /// </summary>
        public static AssetMesh StoneGrave(int v) => Cached("stonegrave" + v, () =>
        {
            var b = new MeshBuilder();
            int s = b.Col(GraveStone, 0.2f), d = b.Col(GraveStoneDark, 0.2f), fill = b.Col(v == 1 ? GraveEarthTop : new Color(0.58f, 0.56f, 0.52f));
            // Stage 43: taller stone kerb rising cleanly above uneven slopes + deep foundation below ground
            b.Box(new Vector3(0f, -0.14f, 0f), new Vector3(1.02f, 0.64f, 2.08f), d, s);
            b.Box(new Vector3(0f, 0.20f, 0.08f), new Vector3(0.80f, 0.05f, 1.72f), fill);
            float hz = -0.88f;
            b.Box(new Vector3(0f, 0.25f, hz), new Vector3(0.92f, 0.18f, 0.38f), d, s);
            b.Box(new Vector3(0f, 0.39f, hz), new Vector3(0.64f, 0.15f, 0.30f), s, s);
            if (v == 1)
            {
                b.Box(new Vector3(0f, 0.84f, hz), new Vector3(0.56f, 0.8f, 0.14f), s, d);
                b.Box(new Vector3(0f, 1.34f, hz), new Vector3(0.1f, 0.3f, 0.1f), s, d);
                b.Box(new Vector3(0f, 1.39f, hz), new Vector3(0.3f, 0.08f, 0.1f), s, d);
            }
            else
            {
                float h = v == 2 ? 1.5f : 1.1f;
                b.Box(new Vector3(0f, 0.46f + h * 0.5f, hz), new Vector3(0.14f, h, 0.14f), s, d);
                b.Box(new Vector3(0f, 0.46f + h * 0.78f, hz), new Vector3(0.6f, 0.13f, 0.13f), s, d);
            }
            return b.Build("StoneGrave" + v);
        });

        public static AssetMesh CemeteryBench() => Cached("cem_bench", () =>
        {
            var b = new MeshBuilder();
            int p = b.Col(Plank), d = b.Col(LogDark);
            Bench(b, Vector3.zero, 1.3f, p, d);
            b.Box(new Vector3(0f, 0.75f, -0.16f), new Vector3(1.3f, 0.22f, 0.05f), p);
            b.Beam(new Vector3(-0.52f, 0.42f, -0.16f), new Vector3(-0.52f, 0.86f, -0.16f), 0.04f, 4, d);
            b.Beam(new Vector3(0.52f, 0.42f, -0.16f), new Vector3(0.52f, 0.86f, -0.16f), 0.04f, 4, d);
            return b.Build("CemBench");
        });

        public static AssetMesh CemeteryLantern() => Cached("cem_lantern", () =>
        {
            var b = new MeshBuilder();
            int d = b.Col(Iron, 0.4f), glow = b.Col(new Color(1f, 0.82f, 0.45f), 0.2f, 2.4f);
            b.Beam(new Vector3(0f, -0.1f, 0f), new Vector3(0f, 1.45f, 0f), 0.05f, 5, d);
            b.Box(new Vector3(0f, 1.62f, 0f), new Vector3(0.26f, 0.32f, 0.26f), d);
            b.Box(new Vector3(0f, 1.62f, 0f), new Vector3(0.2f, 0.24f, 0.28f), glow);
            b.Cylinder(new Vector3(0f, 1.78f, 0f), 0.2f, 0f, 0.16f, 4, d);
            return b.Build("CemLantern");
        });

        /// <summary>Grave mound; variants 2-3 have a border of small stones.</summary>
        public static AssetMesh GraveMound(int v) => Cached("mound" + v, () =>
        {
            var b = new MeshBuilder();
            int e = b.Col(GraveEarth), top = b.Col((v & 1) == 0 ? GraveEarthTop : GraveEarth);
            b.SetTRS(Vector3.zero, Quaternion.identity, new Vector3(0.42f, 1f, 0.82f));
            b.Cylinder(new Vector3(0f, -0.06f, 0f), 1f, 0.72f, 0.26f, 10, e, top);
            b.ResetTransform();
            if (v >= 2)
            {
                int st = b.Col(GraveStoneDark);
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI * 2f / 12f;
                    b.Box(new Vector3(Mathf.Sin(a) * 0.5f, 0.03f, Mathf.Cos(a) * 0.92f), new Vector3(0.14f, 0.1f, 0.14f), st);
                }
            }
            return b.Build("Mound" + v);
        });

        /// <summary>0 wooden cross, 1 wooden cross with a little roof, 2 rounded headstone, 3 stone cross, 4 obelisk.</summary>
        public static AssetMesh GraveMarker(int kind) => Cached("marker" + kind, () =>
        {
            var b = new MeshBuilder { TwoSided = true };
            int w = b.Col(GraveWood), wd = b.Col(GraveWoodDark), s = b.Col(GraveStone, 0.2f), sd = b.Col(GraveStoneDark, 0.2f);
            switch (kind)
            {
                case 0:
                    b.Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.09f, 1.15f, 0.09f), w);
                    b.Box(new Vector3(0f, 0.78f, 0f), new Vector3(0.55f, 0.09f, 0.09f), w);
                    break;
                case 1:
                {
                    b.Box(new Vector3(0f, 0.6f, 0f), new Vector3(0.1f, 1.35f, 0.1f), w);
                    b.Box(new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 0.09f, 0.09f), w);
                    b.Box(new Vector3(0f, 0.62f, 0f), new Vector3(0.36f, 0.07f, 0.07f), wd);
                    Vector3 inside = new Vector3(0f, 1f, 0f);
                    b.Quad(new Vector3(-0.42f, 1.18f, -0.2f), new Vector3(0.42f, 1.18f, -0.2f), new Vector3(0.42f, 1.4f, 0f), new Vector3(-0.42f, 1.4f, 0f), wd, inside);
                    b.Quad(new Vector3(-0.42f, 1.18f, 0.2f), new Vector3(0.42f, 1.18f, 0.2f), new Vector3(0.42f, 1.4f, 0f), new Vector3(-0.42f, 1.4f, 0f), wd, inside);
                    break;
                }
                case 2:
                    b.Box(new Vector3(0f, 0.32f, 0f), new Vector3(0.62f, 0.75f, 0.16f), s, sd);
                    b.SetTRS(new Vector3(0f, 0.69f, 0f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                    b.Cylinder(new Vector3(0f, -0.08f, 0f), 0.31f, 0.31f, 0.16f, 10, s, sd);
                    b.ResetTransform();
                    b.Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.8f, 0.1f, 0.3f), sd);
                    break;
                case 3:
                    b.Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.5f, 0.14f, 0.3f), sd);
                    b.Box(new Vector3(0f, 0.55f, 0f), new Vector3(0.16f, 1.0f, 0.14f), s);
                    b.Box(new Vector3(0f, 0.78f, 0f), new Vector3(0.55f, 0.15f, 0.14f), s);
                    break;
                case 5:   // Stage 15: headstone with a cross on top
                    b.Box(new Vector3(0f, 0.28f, 0f), new Vector3(0.6f, 0.62f, 0.16f), s, sd);
                    b.Box(new Vector3(0f, 0.02f, 0f), new Vector3(0.8f, 0.1f, 0.3f), sd);
                    b.Box(new Vector3(0f, 0.95f, 0f), new Vector3(0.11f, 0.7f, 0.11f), s);
                    b.Box(new Vector3(0f, 1.08f, 0f), new Vector3(0.42f, 0.11f, 0.11f), s);
                    break;
                default:
                    b.Box(new Vector3(0f, 0.08f, 0f), new Vector3(0.5f, 0.18f, 0.5f), sd);
                    b.Cylinder(new Vector3(0f, 0.16f, 0f), 0.2f, 0.12f, 1.1f, 4, s, sd);
                    b.Cylinder(new Vector3(0f, 1.26f, 0f), 0.12f, 0f, 0.16f, 4, s);
                    break;
            }
            return b.Build("Marker" + kind);
        });

        public static AssetMesh GraveCandle() => Cached("cem_candle", () =>
        {
            var b = new MeshBuilder();
            int wax = b.Col(new Color(0.95f, 0.92f, 0.82f)), flame = b.Col(new Color(1f, 0.75f, 0.3f), 0.2f, 3f);
            b.Cylinder(Vector3.zero, 0.05f, 0.05f, 0.16f, 6, wax);
            b.Octa(new Vector3(0f, 0.22f, 0f), 0.045f, flame);
            return b.Build("Candle");
        });

        public static AssetMesh FlowerBunch(int v) => Cached("cem_flowers" + v, () =>
        {
            var b = new MeshBuilder();
            int stem = b.Col(Stem);
            Color[] cols = { FlowerRed, FlowerYellow, new Color(0.95f, 0.95f, 0.98f), new Color(0.62f, 0.38f, 0.85f) };
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.26f + v;
                Vector3 top = new Vector3(Mathf.Cos(a) * 0.12f, 0.28f + (i % 2) * 0.06f, Mathf.Sin(a) * 0.12f);
                b.Beam(Vector3.zero, top, 0.015f, 3, stem);
                b.Octa(top, 0.06f, b.Col(cols[(i + v) % cols.Length], 0.1f, 0.2f));
            }
            return b.Build("Flowers" + v);
        });

        /// <summary>Stage 14: a wooden coffin (domovyna) with a lid, a cross and handles; 2 units long along Z, bottom at y = 0.</summary>
        public static AssetMesh Coffin() => Cached("coffin", () =>
        {
            var b = new MeshBuilder();
            int w = b.Col(GraveWood), d = b.Col(GraveWoodDark), cross = b.Col(new Color(0.85f, 0.75f, 0.45f), 0.3f);
            b.Box(new Vector3(0f, 0.18f, 0f), new Vector3(0.62f, 0.36f, 2f), w, d);
            b.Box(new Vector3(0f, 0.4f, 0f), new Vector3(0.68f, 0.08f, 2.06f), d);
            b.Box(new Vector3(0f, 0.45f, 0.25f), new Vector3(0.06f, 0.02f, 0.9f), cross);
            b.Box(new Vector3(0f, 0.45f, 0.45f), new Vector3(0.4f, 0.02f, 0.06f), cross);
            for (int i = -1; i <= 1; i += 2)
                for (int k = -1; k <= 1; k++)
                    b.Box(new Vector3(i * 0.36f, 0.2f, k * 0.6f), new Vector3(0.06f, 0.06f, 0.2f), d);
            return b.Build("Coffin");
        });

        /// <summary>Stage 15: an opened, empty grave: a dark pit, the earth heaped beside it, the cross lying on the ground.</summary>
        public static AssetMesh OpenGrave() => Cached("open_grave", () =>
        {
            var b = new MeshBuilder();
            int pit = b.Col(new Color(0.16f, 0.12f, 0.09f)), e = b.Col(GraveEarth), w = b.Col(GraveWood);
            b.Box(new Vector3(0f, -0.02f, 0f), new Vector3(0.8f, 0.06f, 1.7f), pit);
            b.SetTRS(new Vector3(0.75f, 0f, 0f), Quaternion.identity, new Vector3(0.35f, 1f, 0.8f));
            b.Cylinder(new Vector3(0f, -0.05f, 0f), 1f, 0.5f, 0.35f, 9, e, e);
            b.ResetTransform();
            b.SetTRS(new Vector3(-0.7f, 0.05f, 0.2f), Quaternion.Euler(0f, 20f, 90f), Vector3.one);
            b.Box(new Vector3(0f, 0.5f, 0f), new Vector3(0.09f, 1.1f, 0.09f), w);
            b.Box(new Vector3(0f, 0.78f, 0f), new Vector3(0.5f, 0.09f, 0.09f), w);
            b.ResetTransform();
            return b.Build("OpenGrave");
        });
    }
}
