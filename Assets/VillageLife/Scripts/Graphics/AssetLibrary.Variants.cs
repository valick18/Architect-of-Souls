using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 13: house variants (palette swaps plus porches, blue shutters of a whitewashed "мазанка", sunflowers,
    /// sheds, woodpiles, barrels, a corner tower ...). Every home picks its look from its id, so a village is varied.
    /// All building meshes are two-sided, so nothing looks see-through from below or from the side.
    /// </summary>
    public static partial class AssetLibrary
    {
        public const int HouseVariants = 4;

        static readonly Color White = new Color(0.93f, 0.91f, 0.85f), WhiteDark = new Color(0.83f, 0.81f, 0.75f);
        static readonly Color TrimBlue = new Color(0.24f, 0.42f, 0.76f), Clay = new Color(0.72f, 0.42f, 0.26f);
        static readonly Color FlowerRed = new Color(0.86f, 0.18f, 0.22f), FlowerYellow = new Color(0.98f, 0.82f, 0.20f), Stem = new Color(0.30f, 0.55f, 0.25f);
        static readonly Color Iron = new Color(0.27f, 0.28f, 0.31f);
        static readonly Color HouseRoof = new Color(0.55f, 0.30f, 0.20f), HouseRoofDark = new Color(0.45f, 0.24f, 0.16f);
        static readonly Color StoneRoof = new Color(0.50f, 0.34f, 0.22f), StoneRoofDark = new Color(0.41f, 0.27f, 0.17f);
        static readonly Color StoneLight = new Color(0.70f, 0.68f, 0.64f);

        static MeshBuilder NewBuilder(System.Func<Color, Color> remap) => new MeshBuilder { TwoSided = true, Remap = remap };

        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f;

        /// <summary>Colour remap from pairs (from, to, from, to ...).</summary>
        static System.Func<Color, Color> Swap(params Color[] pairs) => c =>
        {
            for (int i = 0; i + 1 < pairs.Length; i += 2)
                if (Near(c, pairs[i])) return pairs[i + 1];
            return c;
        };

        static System.Func<Color, Color> HutRemap(int v)
        {
            switch (v)
            {
                case 1: return Swap(Wattle, White, WattleDark, WhiteDark);
                case 2: return Swap(Thatch, new Color(0.62f, 0.52f, 0.34f), ThatchDark, new Color(0.50f, 0.42f, 0.28f));
                case 3: return Swap(Thatch, new Color(0.42f, 0.56f, 0.28f), ThatchDark, new Color(0.34f, 0.47f, 0.24f));
            }
            return null;
        }

        static System.Func<Color, Color> HouseRemap(int v)
        {
            switch (v)
            {
                case 1: return Swap(HouseRoof, new Color(0.68f, 0.26f, 0.18f), HouseRoofDark, new Color(0.56f, 0.20f, 0.15f));
                case 2: return Swap(Log, White, LogDark, WhiteDark, HouseRoof, Thatch, HouseRoofDark, ThatchDark);
                case 3: return Swap(HouseRoof, new Color(0.38f, 0.42f, 0.50f), HouseRoofDark, new Color(0.30f, 0.34f, 0.42f), Log, new Color(0.47f, 0.33f, 0.20f));
            }
            return null;
        }

        static System.Func<Color, Color> StoneRemap(int v)
        {
            switch (v)
            {
                case 1: return Swap(Stone, new Color(0.78f, 0.68f, 0.52f), StoneDark, new Color(0.62f, 0.54f, 0.42f), StoneLight, new Color(0.85f, 0.76f, 0.60f),
                                    StoneRoof, new Color(0.66f, 0.26f, 0.18f), StoneRoofDark, new Color(0.54f, 0.20f, 0.15f));
                case 2: return Swap(StoneRoof, new Color(0.32f, 0.35f, 0.40f), StoneRoofDark, new Color(0.26f, 0.28f, 0.33f));
                case 3: return Swap(Stone, new Color(0.88f, 0.87f, 0.83f), StoneLight, new Color(0.93f, 0.92f, 0.88f),
                                    StoneRoof, new Color(0.30f, 0.46f, 0.34f), StoneRoofDark, new Color(0.24f, 0.38f, 0.28f));
            }
            return null;
        }

        static void Flower(MeshBuilder b, Vector3 p, int pot, int bloom, int stem)
        {
            b.Cylinder(p, 0.14f, 0.17f, 0.24f, 7, pot);
            b.Beam(p + new Vector3(0f, 0.2f, 0f), p + new Vector3(0f, 0.5f, 0f), 0.025f, 4, stem);
            b.Octa(p + new Vector3(0f, 0.55f, 0f), 0.1f, bloom);
        }

        static void Woodpile(MeshBuilder b, Vector3 at, float length, int log, int dark)
        {
            for (int row = 0; row < 3; row++)
                for (int k = 0; k < 3 - row; k++)
                {
                    float x = at.x + (k - (2 - row) * 0.5f) * 0.22f;
                    float y = at.y + 0.1f + row * 0.19f;
                    b.Beam(new Vector3(x, y, at.z - length * 0.5f), new Vector3(x, y, at.z + length * 0.5f), 0.1f, 6, (row + k) % 2 == 0 ? log : dark);
                }
        }

        static void Barrel(MeshBuilder b, Vector3 p, int wood, int hoop)
        {
            b.Cylinder(p, 0.3f, 0.32f, 0.75f, 9, wood);
            b.Cylinder(p + new Vector3(0f, 0.18f, 0f), 0.33f, 0.33f, 0.05f, 9, hoop);
            b.Cylinder(p + new Vector3(0f, 0.55f, 0f), 0.33f, 0.33f, 0.05f, 9, hoop);
        }

        static void Bench(MeshBuilder b, Vector3 p, float length, int plank, int leg)
        {
            b.Box(p + new Vector3(0f, 0.42f, 0f), new Vector3(length, 0.07f, 0.3f), plank);
            b.Beam(p + new Vector3(-length * 0.4f, 0f, 0f), p + new Vector3(-length * 0.4f, 0.4f, 0f), 0.05f, 4, leg);
            b.Beam(p + new Vector3(length * 0.4f, 0f, 0f), p + new Vector3(length * 0.4f, 0.4f, 0f), 0.05f, 4, leg);
        }

        static void HutExtras(MeshBuilder b, int v)
        {
            int log = b.Col(Log), dark = b.Col(LogDark), plank = b.Col(Plank);
            switch (v)
            {
                case 1:   // whitewashed hut with a blue base band and flower pots by the door
                {
                    int blue = b.Col(TrimBlue), pot = b.Col(Clay), red = b.Col(FlowerRed), yel = b.Col(FlowerYellow), stem = b.Col(Stem);
                    b.Cylinder(new Vector3(0f, 0.1f, 0f), 1.83f, 1.82f, 0.22f, 12, blue);
                    Flower(b, new Vector3(-0.8f, 0.05f, 1.95f), pot, red, stem);
                    Flower(b, new Vector3(0.8f, 0.05f, 1.95f), pot, yel, stem);
                    break;
                }
                case 2:   // reed roof, a woodpile under the eaves and a smoke cap
                    Woodpile(b, new Vector3(-2.05f, 0f, 0f), 1.4f, log, dark);
                    b.Cylinder(new Vector3(0f, 3.85f, 0f), 0.26f, 0.12f, 0.3f, 6, dark);
                    break;
                case 3:   // sod roof, a bench in front and a short wattle fence
                {
                    Bench(b, new Vector3(1.25f, 0f, 2.25f), 0.9f, plank, dark);
                    int wattle = b.Col(WattleDark);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = 2.3f + i * 0.28f;
                        Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 2.45f;
                        b.Beam(p, p + Vector3.up * 0.75f, 0.04f, 4, dark);
                        if (i < 3)
                        {
                            float a2 = a + 0.28f;
                            Vector3 q = new Vector3(Mathf.Cos(a2), 0f, Mathf.Sin(a2)) * 2.45f;
                            b.Beam(p + Vector3.up * 0.35f, q + Vector3.up * 0.35f, 0.05f, 4, wattle);
                            b.Beam(p + Vector3.up * 0.6f, q + Vector3.up * 0.6f, 0.05f, 4, wattle);
                        }
                    }
                    break;
                }
            }
        }

        static void HouseExtras(MeshBuilder b, int v)
        {
            int log = b.Col(Log), dark = b.Col(LogDark), plank = b.Col(Plank);
            switch (v)
            {
                case 1:   // red roof and a covered porch with a bench
                {
                    int roof = b.Col(HouseRoofDark);
                    b.Box(new Vector3(0f, 0.08f, 2.3f), new Vector3(2.2f, 0.16f, 0.7f), plank);
                    b.Beam(new Vector3(-0.95f, 0f, 2.55f), new Vector3(-0.95f, 2.2f, 2.55f), 0.07f, 5, dark);
                    b.Beam(new Vector3(0.95f, 0f, 2.55f), new Vector3(0.95f, 2.2f, 2.55f), 0.07f, 5, dark);
                    b.Quad(new Vector3(-1.15f, 2.5f, 1.98f), new Vector3(1.15f, 2.5f, 1.98f), new Vector3(1.15f, 2.15f, 2.75f), new Vector3(-1.15f, 2.15f, 2.75f), roof, new Vector3(0f, 1.5f, 2.3f));
                    Bench(b, new Vector3(-1.65f, 0f, 2.3f), 0.8f, plank, dark);
                    break;
                }
                case 2:   // whitewashed "мазанка": blue shutters and base band, sunflowers
                {
                    int blue = b.Col(TrimBlue), yel = b.Col(FlowerYellow), stem = b.Col(Stem), brown = b.Col(new Color(0.35f, 0.22f, 0.12f));
                    foreach (float x in new[] { -1.2f, 1.2f })
                    {
                        b.Box(new Vector3(x - 0.42f, 1.45f, 2.0f), new Vector3(0.24f, 0.55f, 0.06f), blue);
                        b.Box(new Vector3(x + 0.42f, 1.45f, 2.0f), new Vector3(0.24f, 0.55f, 0.06f), blue);
                    }
                    b.Box(new Vector3(0f, 0.32f, 1.99f), new Vector3(4.3f, 0.22f, 0.04f), blue);
                    foreach (float x in new[] { -1.95f, -1.55f, 1.8f })
                    {
                        b.Beam(new Vector3(x, 0f, 2.45f), new Vector3(x, 1.7f, 2.45f), 0.04f, 4, stem);
                        b.Cylinder(new Vector3(x, 1.68f, 2.5f), 0.24f, 0.2f, 0.08f, 9, yel);
                        b.Cylinder(new Vector3(x, 1.74f, 2.52f), 0.11f, 0.1f, 0.05f, 8, brown);
                    }
                    break;
                }
                case 3:   // shingle roof, a lean-to shed with firewood and a rain barrel
                {
                    int roof = b.Col(HouseRoofDark), hoop = b.Col(Iron, 0.4f);
                    b.Beam(new Vector3(2.65f, -0.05f, -1.2f), new Vector3(2.65f, 1.55f, -1.2f), 0.06f, 4, dark);
                    b.Beam(new Vector3(2.65f, -0.05f, 0.4f), new Vector3(2.65f, 1.55f, 0.4f), 0.06f, 4, dark);
                    b.Quad(new Vector3(2.15f, 2.1f, -1.35f), new Vector3(2.15f, 2.1f, 0.55f), new Vector3(2.8f, 1.55f, 0.55f), new Vector3(2.8f, 1.55f, -1.35f), roof, new Vector3(2.4f, 0.5f, -0.4f));
                    Woodpile(b, new Vector3(2.4f, 0f, -0.4f), 1.4f, log, dark);
                    Barrel(b, new Vector3(-2.45f, 0.05f, 1.35f), plank, hoop);
                    break;
                }
            }
        }

        static void StoneExtras(MeshBuilder b, int v)
        {
            int dark = b.Col(LogDark), plank = b.Col(Plank);
            switch (v)
            {
                case 1:   // sandstone, flower boxes under the windows and a low garden fence
                {
                    int red = b.Col(FlowerRed), yel = b.Col(FlowerYellow), stem = b.Col(Stem);
                    foreach (float x in new[] { -1.4f, 1.4f })
                    {
                        b.Box(new Vector3(x, 1.1f, 2.0f), new Vector3(0.75f, 0.16f, 0.22f), plank);
                        for (int k = -1; k <= 1; k++) b.Octa(new Vector3(x + k * 0.22f, 1.26f, 2.02f), 0.09f, (k & 1) == 0 ? red : yel);
                        b.Octa(new Vector3(x, 1.2f, 2.05f), 0.08f, stem);
                    }
                    foreach (float s in new[] { -1f, 1f })
                        for (int i = 0; i < 3; i++)
                        {
                            Vector3 p = new Vector3(s * (1.25f + i * 0.5f), 0f, 2.55f);
                            b.Beam(p, p + Vector3.up * 0.6f, 0.04f, 4, dark);
                            if (i < 2) b.Beam(p + Vector3.up * 0.4f, new Vector3(s * (1.75f + i * 0.5f), 0.4f, 2.55f), 0.03f, 4, plank);
                        }
                    break;
                }
                case 2:   // slate roof and a small tower on the roof ridge (no chimney)
                {
                    int stone = b.Col(Stone), roof = b.Col(StoneRoof), win = b.Col(WindowGlow, 0.2f, 1.6f);
                    int stoneDark = b.Col(StoneDark), timber = b.Col(LogDark);
                    // Stage 40 (report «частина типу вежі повинна бути десь на криші, а не збоку будинка»): the tower stood
                    // on the ground beside the back corner (Stage 25) and looked like a separate building. It is now a
                    // roof turret: a square stone base set astride the ridge (its foot hidden in both roof slopes), an
                    // octagonal stone drum with a lit window towards the street, a slate cone and a little spire.
                    const float ridge = 0.25f + 2.4f + 1.7f, tx = -1.25f;   // = StoneHouse ridge height
                    b.Box(new Vector3(tx, ridge - 0.25f, 0f), new Vector3(0.95f, 1.1f, 0.95f), stone, stoneDark);
                    b.Box(new Vector3(tx, ridge + 0.32f, 0f), new Vector3(1.05f, 0.08f, 1.05f), stoneDark);
                    b.Cylinder(new Vector3(tx, ridge + 0.36f, 0f), 0.42f, 0.39f, 1.05f, 8, stone, stoneDark);
                    b.Box(new Vector3(tx, ridge + 0.85f, 0.4f), new Vector3(0.22f, 0.36f, 0.06f), win);
                    b.Box(new Vector3(tx + 0.4f, ridge + 0.85f, 0f), new Vector3(0.06f, 0.36f, 0.22f), win);
                    b.Cylinder(new Vector3(tx, ridge + 1.38f, 0f), 0.6f, 0.58f, 0.06f, 8, stoneDark);
                    b.Cylinder(new Vector3(tx, ridge + 1.42f, 0f), 0.56f, 0f, 1.05f, 8, roof);
                    b.Beam(new Vector3(tx, ridge + 2.4f, 0f), new Vector3(tx, ridge + 2.85f, 0f), 0.035f, 4, timber);
                    break;
                }
                case 3:   // whitewashed walls, green roof, a bench and a barrel by the door
                {
                    int hoop = b.Col(Iron, 0.4f);
                    Bench(b, new Vector3(1.55f, 0.2f, 2.45f), 0.9f, plank, dark);
                    Barrel(b, new Vector3(-1.6f, 0.2f, 2.35f), plank, hoop);
                    break;
                }
            }
        }
    }
}
