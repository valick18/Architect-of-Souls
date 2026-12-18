using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 45 + Stage 46 polish: Procedural 3D architectural models for residential housing tiers 5..21,
    /// with crisp framed/mullioned windows, zero overlapping geometry, and refined architectural silhouettes
    /// from merchant townhomes and Art Deco ziggurats to eco-towers and tapered glass skyscrapers.
    /// </summary>
    public static partial class AssetLibrary
    {
        static readonly AssetMesh[,] _house45 = new AssetMesh[22, 4];

        /// <summary>Returns the cached 3D model for residential tier 5..21 (with 4 subtle color variants).</summary>
        public static AssetMesh HouseTier45(int level, int variant)
        {
            level = Mathf.Clamp(level, 5, 21);
            int v = ((variant % 4) + 4) % 4;
            if (_house45[level, v] != null && _house45[level, v].Mesh != null) return _house45[level, v];
            _house45[level, v] = BuildHouseTier45(level, v);
            return _house45[level, v];
        }

        static AssetMesh BuildHouseTier45(int level, int v)
        {
            var b = new MeshBuilder { TwoSided = true };
            Color[] accents =
            {
                new Color(0.64f, 0.25f, 0.17f), // warm terracotta / brick
                new Color(0.24f, 0.36f, 0.52f), // slate / steel blue
                new Color(0.22f, 0.44f, 0.31f), // copper green / emerald
                new Color(0.50f, 0.24f, 0.26f)  // deep burgundy / bronze
            };
            Color ac = accents[v];
            int plinth = b.Col(new Color(0.45f, 0.44f, 0.42f));
            int stone = b.Col(new Color(0.73f, 0.70f, 0.65f));
            int marble = b.Col(new Color(0.92f, 0.90f, 0.85f));
            int limestone = b.Col(new Color(0.87f, 0.83f, 0.75f));
            int plaster = b.Col(new Color(0.90f, 0.86f, 0.77f));
            int brick = b.Col(Color.Lerp(new Color(0.62f, 0.28f, 0.20f), ac, 0.20f));
            int terracotta = b.Col(new Color(0.72f, 0.43f, 0.30f));
            int concrete = b.Col(new Color(0.86f, 0.87f, 0.88f));
            int slate = b.Col(new Color(0.24f, 0.27f, 0.32f));
            int darkTrim = b.Col(new Color(0.25f, 0.21f, 0.18f));
            int steel = b.Col(new Color(0.32f, 0.38f, 0.45f), 0.58f);
            int roof = b.Col(ac, 0.20f);
            int roofDark = b.Col(Color.Lerp(ac, Color.black, 0.22f), 0.20f);
            int copper = b.Col(new Color(0.26f, 0.62f, 0.56f), 0.45f);
            int gold = b.Col(new Color(0.86f, 0.70f, 0.28f), 0.65f);
            int door = b.Col(new Color(0.34f, 0.21f, 0.12f));
            int glow = b.Col(new Color(1.0f, 0.85f, 0.52f), 0.25f, 1.15f);
            int glass = b.Col(new Color(0.42f, 0.66f, 0.82f), 0.85f, 0.14f);
            int glassDark = b.Col(new Color(0.18f, 0.32f, 0.46f), 0.88f, 0.10f);
            int glassTeal = b.Col(new Color(0.22f, 0.46f, 0.54f), 0.85f, 0.14f);
            int leaf = b.Col(new Color(0.24f, 0.55f, 0.23f));
            int leafDark = b.Col(new Color(0.18f, 0.44f, 0.19f));
            int woodPanel = b.Col(new Color(0.62f, 0.42f, 0.24f));
            int beacon = b.Col(new Color(1f, 0.18f, 0.14f), 0.2f, 2.8f);

            // Deep grounded foundation plinth for every tier (zero slope floating)
            b.Box(new Vector3(0f, -0.18f, 0f), new Vector3(4.8f, 0.72f, 4.1f), plinth, stone);

            switch (level)
            {
                case 5: // Добротна хата з верандою
                {
                    b.Box(new Vector3(0f, 1.15f, -0.15f), new Vector3(4.4f, 1.9f, 3.2f), woodPanel, darkTrim);
                    b.Box(new Vector3(0f, 0.28f, 1.85f), new Vector3(4.4f, 0.22f, 0.95f), darkTrim);
                    for (int px = -2; px <= 2; px++)
                        b.Beam(new Vector3(px * 1.0f, 0.35f, 2.24f), new Vector3(px * 1.0f, 1.95f, 2.24f), 0.06f, 5, darkTrim);
                    b.Box(new Vector3(0f, 0.82f, 2.24f), new Vector3(4.1f, 0.08f, 0.08f), darkTrim);
                    AddGableRoof(b, 4.9f, 3.8f, 2.08f, 3.65f, roof, roofDark, woodPanel);
                    b.Quad(new Vector3(-2.3f, 1.90f, 2.38f), new Vector3(2.3f, 1.90f, 2.38f), new Vector3(2.3f, 2.28f, 1.45f), new Vector3(-2.3f, 2.28f, 1.45f), roofDark, new Vector3(0f, 1.5f, 1.9f));
                    b.Box(new Vector3(0f, 0.98f, 1.48f), new Vector3(0.84f, 1.42f, 0.08f), door);
                    AddFramedWindowRow(b, 1.25f, 1.48f, 3.2f, 2, 0.56f, 0.54f, glow, darkTrim);
                    AddFramedWindowRow(b, 1.25f, -1.78f, 3.0f, 2, 0.56f, 0.54f, glow, darkTrim);
                    b.Box(new Vector3(1.3f, 3.3f, -0.6f), new Vector3(0.55f, 1.5f, 0.55f), stone);
                    break;
                }
                case 6: // Міська кам'яниця (Таунхаус, 3 поверхи)
                {
                    b.Box(new Vector3(0f, 2.55f, 0f), new Vector3(3.6f, 4.8f, 3.6f), plaster, stone);
                    b.Box(new Vector3(0f, 0.90f, 0f), new Vector3(3.72f, 1.5f, 3.72f), stone);
                    AddGableRoof(b, 4.0f, 4.0f, 4.92f, 6.85f, roof, roofDark, plaster);
                    b.Box(new Vector3(0f, 0.88f, 1.88f), new Vector3(0.86f, 1.45f, 0.10f), door);
                    b.Box(new Vector3(0f, 1.92f, 2.12f), new Vector3(1.85f, 0.10f, 0.56f), stone);
                    b.Box(new Vector3(0f, 2.30f, 2.38f), new Vector3(1.85f, 0.06f, 0.05f), steel);
                    for (int bx = -3; bx <= 3; bx++) b.Box(new Vector3(bx * 0.28f, 2.12f, 2.38f), new Vector3(0.04f, 0.36f, 0.04f), steel);
                    AddFramedWindowRow(b, 2.72f, 1.83f, 2.4f, 3, 0.46f, 0.66f, glow, darkTrim);
                    AddFramedWindowRow(b, 4.18f, 1.83f, 2.4f, 3, 0.46f, 0.62f, glow, darkTrim);
                    // Stage 74 (report 233044): matching upper-floor back windows & side windows so every facade looks rich!
                    AddFramedWindowRow(b, 2.72f, -1.83f, 2.4f, 2, 0.46f, 0.65f, glow, darkTrim);
                    AddFramedWindowRow(b, 4.18f, -1.83f, 2.4f, 2, 0.46f, 0.62f, glow, darkTrim);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        b.Box(new Vector3(side * 1.83f, 2.72f, 0f), new Vector3(0.08f, 0.72f, 0.58f), darkTrim);
                        b.Box(new Vector3(side * 1.85f, 2.72f, 0f), new Vector3(0.06f, 0.58f, 0.44f), glow);
                        b.Box(new Vector3(side * 1.83f, 4.18f, 0f), new Vector3(0.08f, 0.68f, 0.56f), darkTrim);
                        b.Box(new Vector3(side * 1.85f, 4.18f, 0f), new Vector3(0.06f, 0.54f, 0.42f), glow);
                    }
                    break;
                }
                case 7: // Купецький особняк — Stage 46: removed boxy bay window, added refined merchant facade, quoins & dormer
                {
                    b.Box(new Vector3(0f, 1.95f, 0f), new Vector3(4.6f, 3.6f, 3.7f), plaster, stone);
                    // Stone belt course & cornice + corner quoins
                    b.Box(new Vector3(0f, 1.92f, 0f), new Vector3(4.74f, 0.14f, 3.84f), stone);
                    b.Box(new Vector3(0f, 3.72f, 0f), new Vector3(4.82f, 0.18f, 3.92f), stone);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            b.Box(new Vector3(sx * 2.28f, 1.95f, sz * 1.83f), new Vector3(0.22f, 3.55f, 0.22f), stone);
                    // Refined front portico with columns & hipped porch roof
                    for (int cx = -1; cx <= 1; cx += 2)
                        b.Cylinder(new Vector3(cx * 0.80f, 0.20f, 2.25f), 0.12f, 0.10f, 1.75f, 8, marble);
                    b.Box(new Vector3(0f, 1.98f, 2.15f), new Vector3(2.05f, 0.16f, 0.80f), marble);
                    AddHipRoof(b, 2.20f, 0.90f, 2.06f, 2.45f, roofDark, roof, 0f, 2.15f);
                    // Main hip roof + centered front dormer window + brick chimney
                    AddHipRoof(b, 5.15f, 4.25f, 3.80f, 5.35f, roof, roofDark);
                    b.Box(new Vector3(0f, 4.42f, 1.35f), new Vector3(1.05f, 0.85f, 0.90f), plaster);
                    AddGableRoof(b, 1.25f, 1.05f, 4.82f, 5.25f, roofDark, roof, plaster, 0f, 1.35f);
                    AddFramedWindow(b, 0f, 4.42f, 1.82f, 0.50f, 0.54f, glow, darkTrim, 1f);
                    b.Box(new Vector3(1.55f, 4.95f, -0.75f), new Vector3(0.50f, 1.55f, 0.50f), brick);
                    b.Box(new Vector3(1.55f, 5.75f, -0.75f), new Vector3(0.60f, 0.10f, 0.60f), stone);
                    // Entrance door & symmetrical mullioned windows on front, back & sides
                    b.Box(new Vector3(0f, 0.94f, 1.88f), new Vector3(0.92f, 1.52f, 0.10f), door);
                    AddFramedWindowRow(b, 1.15f, 1.88f, 3.1f, 2, 0.56f, 0.68f, glow, darkTrim);
                    AddFramedWindowRow(b, 2.86f, 1.88f, 3.2f, 3, 0.54f, 0.72f, glow, darkTrim);
                    AddFramedWindowRow(b, 2.86f, -1.88f, 3.2f, 3, 0.54f, 0.72f, glow, darkTrim);
                    // Clean side windows (no giant yellow protruding box!)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        b.Box(new Vector3(s * 2.33f, 2.86f, 0f), new Vector3(0.08f, 0.74f, 0.58f), darkTrim);
                        b.Box(new Vector3(s * 2.36f, 2.86f, 0f), new Vector3(0.05f, 0.62f, 0.46f), glow);
                        b.Box(new Vector3(s * 2.38f, 2.86f, 0f), new Vector3(0.04f, 0.05f, 0.46f), darkTrim);
                    }
                    break;
                }
                case 8: // Шляхетська вілла (Палаццо) — Stage 46: pilasters, window pediments, framed mullions, grand entry
                {
                    b.Box(new Vector3(0f, 2.15f, 0f), new Vector3(4.8f, 4.0f, 3.8f), limestone, stone);
                    b.Box(new Vector3(0f, 0.24f, 2.15f), new Vector3(1.75f, 0.24f, 0.65f), stone);
                    b.Box(new Vector3(0f, 2.12f, 0f), new Vector3(4.94f, 0.14f, 3.94f), marble);
                    b.Box(new Vector3(0f, 4.22f, 0f), new Vector3(5.08f, 0.22f, 4.08f), marble);
                    // Classical pilasters framing the facade
                    for (int px = -2; px <= 2; px++)
                        if (px != 0)
                            b.Box(new Vector3(px * 1.12f, 2.15f, 1.93f), new Vector3(0.16f, 3.95f, 0.10f), marble);
                    // Roof balustrade terrace
                    b.Box(new Vector3(0f, 4.60f, 1.95f), new Vector3(4.9f, 0.10f, 0.12f), marble);
                    b.Box(new Vector3(0f, 4.60f, -1.95f), new Vector3(4.9f, 0.10f, 0.12f), marble);
                    for (int bx = -4; bx <= 4; bx++)
                    {
                        b.Box(new Vector3(bx * 0.55f, 4.44f, 1.95f), new Vector3(0.09f, 0.30f, 0.09f), marble);
                        b.Box(new Vector3(bx * 0.55f, 4.44f, -1.95f), new Vector3(0.09f, 0.30f, 0.09f), marble);
                    }
                    AddHipRoof(b, 4.35f, 3.45f, 4.32f, 5.55f, roof, roofDark);
                    // Ornamental slender cypress trees flanking entrance
                    for (int s = -1; s <= 1; s += 2)
                    {
                        b.Box(new Vector3(s * 2.02f, 0.36f, 2.24f), new Vector3(0.38f, 0.32f, 0.38f), terracotta);
                        b.Cylinder(new Vector3(s * 2.02f, 0.48f, 2.24f), 0.24f, 0.04f, 1.95f, 7, leafDark);
                    }
                    // Arched grand door + lintel pediment
                    b.Box(new Vector3(0f, 1.00f, 1.94f), new Vector3(1.06f, 1.66f, 0.12f), marble);
                    b.Box(new Vector3(0f, 0.96f, 1.98f), new Vector3(0.86f, 1.54f, 0.08f), door);
                    b.Box(new Vector3(0f, 1.88f, 2.02f), new Vector3(1.26f, 0.12f, 0.18f), marble);
                    AddFramedWindowRow(b, 1.24f, 1.94f, 3.3f, 2, 0.54f, 0.76f, glow, darkTrim);
                    AddFramedWindowRow(b, 3.12f, 1.94f, 3.4f, 3, 0.54f, 0.84f, glow, darkTrim);
                    AddFramedWindowRow(b, 3.12f, -1.94f, 3.4f, 3, 0.54f, 0.84f, glow, darkTrim);
                    break;
                }
                case 9: // Велика резиденція (Малий палац)
                {
                    b.Box(new Vector3(0f, 2.4f, 0f), new Vector3(2.8f, 4.5f, 3.8f), marble);
                    b.Box(new Vector3(-1.95f, 1.85f, -0.15f), new Vector3(1.5f, 3.4f, 3.3f), plaster);
                    b.Box(new Vector3(1.95f, 1.85f, -0.15f), new Vector3(1.5f, 3.4f, 3.3f), plaster);
                    // Stage 68: pitched red roof matching both side wings instead of green dome!
                    AddHipRoof(b, 3.05f, 4.05f, 4.65f, 5.75f, roof, roofDark, 0f, 0f);
                    AddHipRoof(b, 1.75f, 3.6f, 3.55f, 4.35f, roof, roofDark, -1.95f, -0.15f);
                    AddHipRoof(b, 1.75f, 3.6f, 3.55f, 4.35f, roof, roofDark, 1.95f, -0.15f);
                    b.Box(new Vector3(0f, 0.25f, 2.25f), new Vector3(1.8f, 0.30f, 0.75f), stone);
                    b.Box(new Vector3(0f, 1.12f, 1.94f), new Vector3(1.1f, 1.75f, 0.10f), door);
                    AddFramedWindowRow(b, 3.15f, 1.94f, 1.6f, 2, 0.52f, 0.85f, glow, gold);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        AddFramedWindow(b, s * 1.95f, 1.25f, 1.53f, 0.54f, 0.72f, glow, darkTrim, 1f);
                        AddFramedWindow(b, s * 1.95f, 2.65f, 1.53f, 0.54f, 0.72f, glow, darkTrim, 1f);
                    }
                    break;
                }
                case 10: // Барокова садиба
                {
                    b.Box(new Vector3(0f, 2.25f, 0f), new Vector3(4.8f, 4.2f, 3.7f), plaster);
                    b.Box(new Vector3(0f, 4.35f, 0f), new Vector3(5.05f, 0.22f, 3.95f), gold);
                    b.Box(new Vector3(0f, 4.95f, 0f), new Vector3(4.4f, 1.1f, 3.3f), roofDark);
                    AddHipRoof(b, 4.5f, 3.4f, 5.48f, 6.25f, roof, roofDark);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        b.Cylinder(new Vector3(s * 0.75f, 0.2f, 2.15f), 0.12f, 0.11f, 2.2f, 8, marble);
                        b.Cylinder(new Vector3(s * 1.05f, 0.2f, 2.15f), 0.12f, 0.11f, 2.2f, 8, marble);
                    }
                    b.Box(new Vector3(0f, 2.48f, 2.10f), new Vector3(2.5f, 0.24f, 0.75f), marble);
                    b.Box(new Vector3(0f, 1.05f, 1.88f), new Vector3(1.05f, 1.75f, 0.10f), door);
                    AddFramedWindowRow(b, 1.25f, 1.88f, 3.5f, 2, 0.56f, 0.78f, glow, gold);
                    AddFramedWindowRow(b, 3.15f, 1.88f, 3.6f, 3, 0.56f, 0.84f, glow, gold);
                    AddFramedWindowRow(b, 4.95f, 1.68f, 2.8f, 3, 0.42f, 0.48f, glow, gold);
                    break;
                }
                case 11: // Класицистичний маєток
                {
                    b.Box(new Vector3(0f, 2.35f, -0.1f), new Vector3(5.0f, 4.4f, 3.6f), marble);
                    for (int cx = 0; cx < 4; cx++)
                    {
                        float x = -1.5f + cx * 1.0f;
                        b.Cylinder(new Vector3(x, 0.25f, 2.25f), 0.15f, 0.13f, 3.85f, 8, marble);
                    }
                    b.Box(new Vector3(0f, 4.20f, 2.10f), new Vector3(3.8f, 0.28f, 0.95f), marble);
                    b.Tri(new Vector3(-1.95f, 4.34f, 2.55f), new Vector3(1.95f, 4.34f, 2.55f), new Vector3(0f, 5.25f, 2.55f), marble, new Vector3(0f, 4.5f, 1.5f));
                    AddHipRoof(b, 5.25f, 3.9f, 4.52f, 5.65f, roofDark, roof);
                    b.Box(new Vector3(0f, 0.24f, 2.45f), new Vector3(3.6f, 0.28f, 0.75f), stone);
                    b.Box(new Vector3(0f, 1.12f, 1.74f), new Vector3(1.1f, 1.8f, 0.10f), door);
                    AddFramedWindowRow(b, 1.35f, 1.74f, 3.8f, 2, 0.56f, 0.88f, glow, stone);
                    AddFramedWindowRow(b, 3.20f, 1.74f, 3.8f, 3, 0.56f, 0.88f, glow, stone);
                    break;
                }
                case 12: // Прибутковий дім (4 поверхи) — Stage 46: zero turret-window & balcony-window overlap!
                {
                    // Warm brick upper stories over rusticated limestone ground floor
                    b.Box(new Vector3(0f, 3.55f, 0f), new Vector3(4.5f, 6.7f, 3.8f), brick);
                    b.Box(new Vector3(0f, 0.95f, 0f), new Vector3(4.64f, 1.55f, 3.94f), limestone);
                    // Horizontal stone belt courses between floors + dentil roof cornice
                    b.Box(new Vector3(0f, 1.78f, 0f), new Vector3(4.72f, 0.12f, 4.02f), stone);
                    b.Box(new Vector3(0f, 5.20f, 0f), new Vector3(4.68f, 0.10f, 3.98f), stone);
                    b.Box(new Vector3(0f, 6.92f, 0f), new Vector3(4.82f, 0.22f, 4.12f), stone);
                    // Stage 68: removed extra side corner turret pillar so the facade is clean & symmetrical!
                    // Steep mansard cap
                    b.Box(new Vector3(0f, 7.45f, 0f), new Vector3(4.25f, 0.95f, 3.55f), slate);
                    AddHipRoof(b, 4.35f, 3.65f, 7.90f, 8.45f, roofDark, roof);
                    // Framed grand entry door on left-center (balanced against right turret)
                    b.Box(new Vector3(-0.35f, 0.98f, 1.99f), new Vector3(1.06f, 1.62f, 0.10f), stone);
                    b.Box(new Vector3(-0.35f, 0.94f, 2.03f), new Vector3(0.84f, 1.48f, 0.08f), door);
                    // 3 neatly spaced front windows at x = -1.45, -0.35, +0.75 (completely clear of turret at x=2.24!)
                    float[] wx = { -1.45f, -0.35f, 0.75f };
                    for (int fl = 1; fl <= 3; fl++)
                    {
                        float y = 1.00f + fl * 1.64f;
                        for (int wi = 0; wi < wx.Length; wi++)
                        {
                            AddFramedWindow(b, wx[wi], y, 1.94f, 0.52f, 0.78f, glow, stone, 1f);
                            AddFramedWindow(b, wx[wi], y, -1.94f, 0.52f, 0.78f, glow, stone, -1f);
                        }
                        // Sleek stone & wrought-iron Juliette balcony strictly beneath middle window sill (zero overlap with lower floor!)
                        b.Box(new Vector3(-0.35f, y - 0.48f, 2.12f), new Vector3(0.96f, 0.08f, 0.36f), stone);
                        b.Box(new Vector3(-0.35f, y - 0.22f, 2.28f), new Vector3(0.96f, 0.04f, 0.04f), slate);
                        for (int bi = -2; bi <= 2; bi++)
                            b.Box(new Vector3(-0.35f + bi * 0.20f, y - 0.35f, 2.28f), new Vector3(0.03f, 0.26f, 0.03f), slate);
                    }
                    break;
                }
                case 13: // Вікторіанський особняк
                {
                    b.Box(new Vector3(-0.2f, 2.55f, 0f), new Vector3(4.4f, 4.8f, 3.6f), plaster, darkTrim);
                    b.Cylinder(new Vector3(1.88f, 0.15f, 1.28f), 0.90f, 0.88f, 5.4f, 8, plaster);
                    b.Cylinder(new Vector3(1.88f, 5.55f, 1.28f), 1.02f, 0.05f, 2.0f, 8, roofDark);
                    AddGableRoof(b, 4.7f, 4.0f, 4.92f, 6.65f, roofDark, roof, plaster, -0.2f, 0f);
                    b.Box(new Vector3(-0.5f, 0.30f, 2.12f), new Vector3(3.2f, 0.24f, 0.82f), darkTrim);
                    b.Box(new Vector3(-0.5f, 1.05f, 1.84f), new Vector3(0.92f, 1.55f, 0.10f), door);
                    AddFramedWindowRow(b, 2.85f, 1.84f, 2.2f, 2, 0.54f, 0.82f, glow, darkTrim, -0.55f);
                    AddFramedWindowRow(b, 4.25f, 1.84f, 2.2f, 2, 0.50f, 0.68f, glow, darkTrim, -0.55f);
                    b.Box(new Vector3(-1.35f, 5.8f, -0.7f), new Vector3(0.55f, 2.2f, 0.55f), brick);
                    break;
                }
                case 14: // Цегляний квартальний дім (Індустріальний)
                {
                    b.Box(new Vector3(0f, 3.85f, 0f), new Vector3(4.6f, 7.4f, 3.9f), brick);
                    b.Box(new Vector3(0f, 7.62f, 0f), new Vector3(4.82f, 0.26f, 4.12f), darkTrim);
                    for (int lx = -1; lx <= 1; lx += 2)
                        for (int lz = -1; lz <= 1; lz += 2)
                            b.Beam(new Vector3(1.25f + lx * 0.38f, 7.70f, -0.55f + lz * 0.38f), new Vector3(1.25f + lx * 0.32f, 8.65f, -0.55f + lz * 0.32f), 0.05f, 4, steel);
                    b.Cylinder(new Vector3(1.25f, 8.65f, -0.55f), 0.62f, 0.60f, 1.05f, 10, woodPanel);
                    b.Cylinder(new Vector3(1.25f, 9.70f, -0.55f), 0.68f, 0.04f, 0.45f, 10, darkTrim);
                    for (int fl = 1; fl <= 4; fl++)
                    {
                        float y = fl * 1.62f;
                        b.Box(new Vector3(2.55f, y, 0f), new Vector3(0.55f, 0.08f, 1.55f), steel);
                        b.Beam(new Vector3(2.65f, y, -0.65f), new Vector3(2.65f, y + 1.62f, 0.65f), 0.05f, 4, steel);
                    }
                    b.Box(new Vector3(0f, 0.95f, 1.98f), new Vector3(1.0f, 1.6f, 0.10f), door);
                    for (int fl = 1; fl <= 4; fl++)
                    {
                        float y = 0.85f + fl * 1.55f;
                        AddFramedWindowRow(b, y, 1.98f, 3.4f, 4, 0.48f, 0.78f, glow, darkTrim);
                        AddFramedWindowRow(b, y, -1.98f, 3.4f, 4, 0.48f, 0.78f, glow, darkTrim);
                    }
                    break;
                }
                case 15: // Будинок Модерн (Арт-Нуво) — Stage 68: refined European Art Nouveau townhouse (stone base, balconies, mansard roof & portico!)
                {
                    // Rusticated warm stone ground plinth
                    b.Box(new Vector3(0f, 0.95f, 0f), new Vector3(4.78f, 1.62f, 3.98f), limestone, slate);
                    // Main cream-marble upper facade (3 graceful stories) + horizontal cornice ledges
                    b.Box(new Vector3(0f, 4.15f, 0f), new Vector3(4.58f, 4.82f, 3.78f), marble, plaster);
                    b.Box(new Vector3(0f, 1.80f, 0f), new Vector3(4.86f, 0.16f, 4.06f), limestone);
                    b.Box(new Vector3(0f, 6.60f, 0f), new Vector3(4.92f, 0.22f, 4.12f), limestone, marble);
                    // Sculpted mansard slate roof with copper ridge crest!
                    b.Box(new Vector3(0f, 6.92f, 0f), new Vector3(4.56f, 0.55f, 3.80f), slate);
                    b.Box(new Vector3(0f, 7.36f, 0f), new Vector3(3.85f, 0.52f, 3.05f), slate, copper);
                    b.Box(new Vector3(0f, 7.66f, 0f), new Vector3(3.92f, 0.10f, 0.14f), copper);
                    b.Cylinder(new Vector3(0f, 7.70f, 0f), 0.06f, 0.015f, 0.65f, 6, gold);
                    // Vertical Art Nouveau corner pilasters framing the facade
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            b.Box(new Vector3(sx * 2.24f, 4.18f, sz * 1.84f), new Vector3(0.28f, 4.86f, 0.28f), limestone);
                    // Ornate copper-and-iron entrance portico with twin columns
                    b.Box(new Vector3(0f, 1.02f, 1.98f), new Vector3(1.22f, 1.66f, 0.10f), door);
                    b.Box(new Vector3(0f, 1.96f, 2.26f), new Vector3(1.86f, 0.14f, 0.72f), copper);
                    b.Cylinder(new Vector3(-0.78f, 0.16f, 2.48f), 0.08f, 0.07f, 1.78f, 6, limestone);
                    b.Cylinder(new Vector3(0.78f, 0.16f, 2.48f), 0.08f, 0.07f, 1.78f, 6, limestone);
                    // Graceful recessed windows + wrought-iron balconies on floors 2 & 3!
                    for (int fl = 0; fl < 3; fl++)
                    {
                        float y = 2.65f + fl * 1.48f;
                        AddFramedWindowRow(b, y, 1.92f, 3.25f, 3, 0.54f, 0.92f, glow, darkTrim);
                        AddFramedWindowRow(b, y, -1.92f, 3.25f, 3, 0.54f, 0.92f, glow, darkTrim);
                        if (fl >= 1)
                        {
                            // Central balcony slab & wrought-iron railing
                            b.Box(new Vector3(0f, y - 0.52f, 2.18f), new Vector3(1.38f, 0.10f, 0.50f), limestone);
                            b.Box(new Vector3(0f, y - 0.22f, 2.40f), new Vector3(1.34f, 0.06f, 0.06f), darkTrim);
                            b.Box(new Vector3(-0.66f, y - 0.34f, 2.18f), new Vector3(0.05f, 0.28f, 0.46f), darkTrim);
                            b.Box(new Vector3(0.66f, y - 0.34f, 2.18f), new Vector3(0.05f, 0.28f, 0.46f), darkTrim);
                        }
                    }
                    // Dormer windows in the mansard roof
                    AddFramedWindowRow(b, 7.18f, 1.46f, 1.95f, 2, 0.44f, 0.52f, glow, copper);
                    break;
                }
                case 16: // Арт-Деко висотка — Stage 46: limestone ziggurat, recessed dark-teal glass bays, gold fluted pilasters & stepped crown
                {
                    // Tier 1 base (4 floors) + dark granite ground plinth
                    b.Box(new Vector3(0f, 0.95f, 0f), new Vector3(4.74f, 1.60f, 4.04f), slate);
                    b.Box(new Vector3(0f, 4.10f, 0f), new Vector3(4.60f, 4.85f, 3.90f), limestone);
                    // Tier 2 setback (2 floors) + gold setback trim
                    b.Box(new Vector3(0f, 6.56f, 0f), new Vector3(4.70f, 0.14f, 4.00f), gold);
                    b.Box(new Vector3(0f, 7.95f, 0f), new Vector3(3.55f, 2.75f, 3.05f), limestone);
                    // Tier 3 crown + stepped Art Deco cap + gilded spire
                    b.Box(new Vector3(0f, 9.36f, 0f), new Vector3(3.65f, 0.14f, 3.15f), gold);
                    b.Box(new Vector3(0f, 10.15f, 0f), new Vector3(2.35f, 1.50f, 2.10f), limestone);
                    b.Box(new Vector3(0f, 11.02f, 0f), new Vector3(1.50f, 0.45f, 1.40f), gold);
                    b.Cylinder(new Vector3(0f, 11.25f, 0f), 0.14f, 0.02f, 1.95f, 6, gold);
                    // Vertical limestone & gold fluted pilasters between recessed dark glass bays
                    for (int fx = -2; fx <= 2; fx++)
                    {
                        float x = fx * 1.02f;
                        b.Box(new Vector3(x, 4.10f, 1.98f), new Vector3(0.24f, 4.95f, 0.14f), marble);
                        b.Box(new Vector3(x, 4.10f, 2.04f), new Vector3(0.08f, 4.95f, 0.06f), gold);
                        b.Box(new Vector3(x, 4.10f, -1.98f), new Vector3(0.24f, 4.95f, 0.14f), marble);
                    }
                    // Recessed dark-teal vertical window strips with subtle warm interior spandrels
                    for (int bay = 0; bay < 4; bay++)
                    {
                        float bx = -1.53f + bay * 1.02f;
                        b.Box(new Vector3(bx, 4.10f, 1.95f), new Vector3(0.56f, 4.45f, 0.06f), glassTeal);
                        b.Box(new Vector3(bx, 4.10f, -1.95f), new Vector3(0.56f, 4.45f, 0.06f), glassTeal);
                        for (int fl = 0; fl < 3; fl++)
                        {
                            float wy = 2.65f + fl * 1.48f;
                            if ((bay + fl) % 2 == 0) b.Box(new Vector3(bx, wy, 1.97f), new Vector3(0.46f, 0.62f, 0.04f), glow);
                            b.Box(new Vector3(bx, wy - 0.56f, 1.98f), new Vector3(0.60f, 0.16f, 0.08f), slate);
                        }
                    }
                    // Tier 2 recessed bays & pilasters — Stage 88: full 4-sided glazing, golden chevron crown & lit lobby canopy
                    float[] t2Pil = { -1.58f, -0.54f, 0.54f, 1.58f };
                    for (int pi = 0; pi < t2Pil.Length; pi++)
                    {
                        b.Box(new Vector3(t2Pil[pi], 7.95f, 1.56f), new Vector3(0.16f, 2.75f, 0.10f), gold);
                        b.Box(new Vector3(t2Pil[pi], 7.95f, -1.56f), new Vector3(0.16f, 2.75f, 0.10f), gold);
                    }
                    AddFramedWindowRow(b, 7.45f, 1.55f, 2.15f, 3, 0.44f, 0.72f, glassTeal, darkTrim);
                    AddFramedWindowRow(b, 8.55f, 1.55f, 2.15f, 3, 0.44f, 0.72f, glow, darkTrim);
                    AddFramedWindowRow(b, 7.45f, -1.55f, 2.15f, 3, 0.44f, 0.72f, glassTeal, darkTrim);
                    AddFramedWindowRow(b, 8.55f, -1.55f, 2.15f, 3, 0.44f, 0.72f, glow, darkTrim);
                    // Side facade glazing & fluted pilasters (so 90° and 270° views look equally rich!)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float sx = side * 2.33f;
                        for (int sz = -1; sz <= 1; sz++)
                        {
                            float bz = sz * 1.05f;
                            b.Box(new Vector3(sx, 4.10f, bz), new Vector3(0.08f, 4.45f, 0.58f), glassTeal);
                            for (int fl = 0; fl < 3; fl++)
                            {
                                float wy = 2.65f + fl * 1.48f;
                                if ((sz + fl + 2) % 2 == 0)
                                    b.Box(new Vector3(sx + side * 0.02f, wy, bz), new Vector3(0.05f, 0.62f, 0.46f), glow);
                                b.Box(new Vector3(sx + side * 0.03f, wy - 0.56f, bz), new Vector3(0.08f, 0.16f, 0.62f), slate);
                            }
                        }
                        for (int pz = -1; pz <= 1; pz += 2)
                        {
                            b.Box(new Vector3(sx + side * 0.02f, 4.10f, pz * 1.62f), new Vector3(0.14f, 4.95f, 0.24f), marble);
                            b.Box(new Vector3(sx + side * 0.06f, 4.10f, pz * 1.62f), new Vector3(0.06f, 4.95f, 0.08f), gold);
                        }
                        // Tier 2 side windows
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            b.Box(new Vector3(side * 1.80f, 7.95f, sz * 0.68f), new Vector3(0.08f, 1.95f, 0.52f), glassTeal);
                            b.Box(new Vector3(side * 1.82f, 8.45f, sz * 0.68f), new Vector3(0.05f, 0.62f, 0.40f), glow);
                        }
                    }
                    // Tier 3 crown illuminated Art Deco lancet windows on all 4 sides
                    for (int s = -1; s <= 1; s += 2)
                    {
                        b.Box(new Vector3(0f, 10.18f, s * 1.07f), new Vector3(0.95f, 0.85f, 0.08f), glow);
                        b.Box(new Vector3(s * 1.19f, 10.18f, 0f), new Vector3(0.08f, 0.85f, 0.88f), glow);
                    }
                    // Grand gilded Art Deco lobby entrance + overhanging marquee canopy
                    b.Box(new Vector3(0f, 0.98f, 2.04f), new Vector3(1.85f, 1.68f, 0.14f), gold);
                    b.Box(new Vector3(0f, 0.94f, 2.09f), new Vector3(1.45f, 1.48f, 0.08f), glow);
                    b.Box(new Vector3(0f, 1.84f, 2.34f), new Vector3(2.25f, 0.16f, 0.66f), slate);
                    b.Box(new Vector3(0f, 1.86f, 2.66f), new Vector3(2.28f, 0.08f, 0.06f), gold);
                    break;
                }
                case 17: // Модерністський дім — Stage 46: finished crisp concrete architecture, dark ribbon windows, lobby & rooftop pergola
                {
                    b.Box(new Vector3(0f, 4.45f, 0f), new Vector3(4.6f, 8.6f, 3.8f), concrete);
                    // Dark charcoal vertical core accent on left side
                    b.Box(new Vector3(-1.85f, 4.55f, 1.92f), new Vector3(0.86f, 8.8f, 0.12f), slate);
                    // Ground floor recessed glass lobby + overhanging white canopy
                    b.Box(new Vector3(0.35f, 0.95f, 1.92f), new Vector3(2.85f, 1.58f, 0.10f), glassDark);
                    b.Box(new Vector3(0.35f, 1.78f, 2.22f), new Vector3(3.10f, 0.14f, 0.75f), marble);
                    // 5 clean residential floors: continuous dark-glass ribbon windows + slim steel mullions + cantilevered balconies
                    for (int fl = 1; fl <= 4; fl++)
                    {
                        float y = 1.78f + fl * 1.66f;
                        // Cantilevered white concrete slab + crisp glass balustrade
                        b.Box(new Vector3(0.42f, y - 0.80f, 2.14f), new Vector3(3.55f, 0.14f, 0.56f), marble);
                        b.Box(new Vector3(0.42f, y - 0.50f, 2.40f), new Vector3(3.55f, 0.42f, 0.05f), glass);
                        b.Box(new Vector3(0.42f, y - 0.28f, 2.40f), new Vector3(3.58f, 0.04f, 0.06f), slate);
                        // Ribbon window band with vertical steel mullions (strictly inside [-1.25, +2.09] so windows never protrude past wall!)
                        b.Box(new Vector3(0.42f, y - 0.10f, 1.93f), new Vector3(3.35f, 0.92f, 0.06f), glassDark);
                        b.Box(new Vector3(0f, y - 0.10f, -1.93f), new Vector3(3.85f, 0.92f, 0.06f), glassDark);
                        for (int m = 0; m < 4; m++)
                        {
                            float mx = -1.05f + m * 0.98f;
                            if (m < 3 && (fl + m) % 3 == 0)
                                b.Box(new Vector3(mx + 0.49f, y - 0.10f, 1.95f), new Vector3(0.76f, 0.78f, 0.04f), glow);
                            b.Box(new Vector3(mx, y - 0.10f, 1.96f), new Vector3(0.07f, 0.96f, 0.08f), slate);
                        }
                    }
                    // Finished roof parapet, architectural pergola & neat wood planter beds
                    b.Box(new Vector3(0f, 8.85f, 0f), new Vector3(4.74f, 0.24f, 3.94f), marble);
                    b.Box(new Vector3(0.35f, 9.55f, -0.35f), new Vector3(3.2f, 0.12f, 2.4f), slate);
                    for (int px = -1; px <= 1; px += 2)
                        for (int pz = -1; pz <= 1; pz += 2)
                            b.Box(new Vector3(0.35f + px * 1.45f, 9.22f, -0.35f + pz * 1.05f), new Vector3(0.12f, 0.65f, 0.12f), slate);
                    b.Box(new Vector3(0f, 9.04f, 1.35f), new Vector3(3.4f, 0.26f, 0.55f), woodPanel);
                    for (int bx = -2; bx <= 2; bx++)
                        b.Ellipsoid(new Vector3(bx * 0.68f, 9.28f, 1.35f), new Vector3(0.30f, 0.24f, 0.28f), 4, 7, leaf);
                    break;
                }
                case 18: // Сучасний житловий комплекс — Stage 46: warm terracotta & concrete, aligned recessed loggias, oak louvers, rooftop glass penthouse
                {
                    b.Box(new Vector3(0f, 5.20f, 0f), new Vector3(4.65f, 10.1f, 3.85f), concrete);
                    // Side terracotta/brick architectural walls
                    b.Box(new Vector3(-2.34f, 5.20f, 0f), new Vector3(0.18f, 10.15f, 3.92f), terracotta);
                    b.Box(new Vector3(2.34f, 5.20f, 0f), new Vector3(0.18f, 10.15f, 3.92f), terracotta);
                    // Double-height glazed lobby entrance
                    b.Box(new Vector3(0f, 1.02f, 1.96f), new Vector3(3.6f, 1.72f, 0.10f), glassDark);
                    b.Box(new Vector3(0f, 1.92f, 2.18f), new Vector3(4.55f, 0.16f, 0.58f), slate);
                    // 5 clean residential stories with aligned recessed glass loggias + warm wood louver privacy screens
                    for (int fl = 1; fl <= 5; fl++)
                    {
                        float y = 1.95f + fl * 1.62f;
                        // Floor slab band wrapping facade
                        b.Box(new Vector3(0f, y - 0.78f, 0.12f), new Vector3(4.72f, 0.16f, 4.18f), marble);
                        // Recessed dark glass curtain across floor
                        b.Box(new Vector3(0f, y - 0.08f, 1.94f), new Vector3(4.10f, 1.15f, 0.06f), glassDark);
                        b.Box(new Vector3(0f, y - 0.08f, -1.94f), new Vector3(4.10f, 1.15f, 0.06f), glassDark);
                        // Warm lit apartment rooms + crisp vertical steel mullions
                        for (int c = -1; c <= 1; c++)
                        {
                            float cx = c * 1.32f;
                            if ((fl + c + 4) % 2 == 0)
                                b.Box(new Vector3(cx, y - 0.08f, 1.96f), new Vector3(1.02f, 0.96f, 0.04f), glow);
                            b.Box(new Vector3(cx - 0.64f, y - 0.08f, 1.98f), new Vector3(0.08f, 1.24f, 0.08f), slate);
                        }
                        // Sleek offset glass balcony + oak louver screen (strictly aligned with slab, zero clipping!)
                        float bx = (fl % 2 == 0) ? 0.68f : -0.68f;
                        b.Box(new Vector3(bx, y - 0.44f, 2.22f), new Vector3(2.65f, 0.46f, 0.05f), glass);
                        b.Box(new Vector3(bx, y - 0.20f, 2.22f), new Vector3(2.68f, 0.04f, 0.06f), slate);
                        b.Box(new Vector3(-bx * 2.1f, y - 0.12f, 2.08f), new Vector3(0.52f, 1.18f, 0.10f), woodPanel);
                    }
                    // Sleek rooftop glass penthouse pavilion
                    b.Box(new Vector3(0f, 10.35f, 0f), new Vector3(4.75f, 0.22f, 4.0f), marble);
                    b.Box(new Vector3(0f, 11.15f, -0.15f), new Vector3(3.2f, 1.38f, 2.5f), glassDark);
                    b.Box(new Vector3(0f, 11.15f, 1.12f), new Vector3(2.4f, 1.05f, 0.05f), glow);
                    b.Box(new Vector3(0f, 11.90f, -0.15f), new Vector3(3.6f, 0.14f, 2.9f), marble);
                    break;
                }
                case 19: // Еко-вежа з садом — Stage 46: ZERO greenery-on-window overlap! Dedicated projecting side/corner planter troughs below sills
                {
                    b.Box(new Vector3(0f, 6.0f, 0f), new Vector3(4.45f, 11.7f, 3.85f), concrete);
                    // Ground floor natural timber & glass atrium
                    b.Box(new Vector3(0f, 0.98f, 1.95f), new Vector3(3.5f, 1.65f, 0.08f), glassTeal);
                    for (int fl = 1; fl <= 6; fl++)
                    {
                        float y = 1.65f + fl * 1.66f;
                        // Continuous clean white terrace slab
                        b.Box(new Vector3(0f, y - 0.80f, 0f), new Vector3(4.92f, 0.18f, 4.32f), marble);
                        // Recessed tall glass bays (strictly in x = -1.15, 0, +1.15, centered at y + 0.05)
                        for (int wi = -1; wi <= 1; wi++)
                        {
                            float wx = wi * 1.18f;
                            int pane = ((fl + wi + 3) % 3 == 0) ? glow : glassTeal;
                            b.Box(new Vector3(wx, y + 0.02f, 1.94f), new Vector3(0.86f, 1.18f, 0.06f), pane);
                            b.Box(new Vector3(wx, y + 0.02f, -1.94f), new Vector3(0.86f, 1.18f, 0.06f), glassTeal);
                            // Slim vertical timber louver beside window
                            b.Box(new Vector3(wx + 0.56f, y + 0.02f, 1.96f), new Vector3(0.08f, 1.24f, 0.08f), woodPanel);
                        }
                        // Dedicated projecting planter boxes placed ONLY at outer terrace rim BELOW sill level (y - 0.58) & on side wings — NEVER over windows!
                        float sideSign = (fl % 2 == 0) ? 1f : -1f;
                        // Front corner planter trough (sits on slab at y - 0.58, height 0.24 -> top at y - 0.34, well below glass center!)
                        b.Box(new Vector3(sideSign * 1.78f, y - 0.62f, 2.08f), new Vector3(1.18f, 0.22f, 0.38f), woodPanel);
                        b.Ellipsoid(new Vector3(sideSign * 1.78f, y - 0.40f, 2.08f), new Vector3(0.46f, 0.24f, 0.22f), 4, 7, leaf);
                        b.Ellipsoid(new Vector3(sideSign * 2.15f, y - 0.42f, 2.06f), new Vector3(0.28f, 0.20f, 0.20f), 4, 6, leafDark);
                        // Side terrace lush garden planters (completely clear of front & back windows!)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            b.Box(new Vector3(sideSign * 2.34f, y - 0.62f, sz * 0.85f), new Vector3(0.38f, 0.22f, 1.10f), woodPanel);
                            b.Ellipsoid(new Vector3(sideSign * 2.34f, y - 0.38f, sz * 0.85f), new Vector3(0.24f, 0.28f, 0.48f), 4, 7, leaf);
                        }
                    }
                    // Rooftop glass conservatory & angled solar canopy
                    b.Box(new Vector3(0f, 11.95f, 0f), new Vector3(4.65f, 0.20f, 4.05f), marble);
                    b.Box(new Vector3(0f, 12.60f, 0.25f), new Vector3(2.8f, 1.10f, 2.2f), glass);
                    b.Ellipsoid(new Vector3(-1.55f, 12.45f, 0.4f), new Vector3(0.45f, 0.40f, 0.45f), 4, 7, leaf);
                    b.Ellipsoid(new Vector3(1.55f, 12.45f, 0.4f), new Vector3(0.45f, 0.40f, 0.45f), 4, 7, leafDark);
                    b.SetTRS(new Vector3(0f, 13.35f, -0.15f), Quaternion.Euler(14f, 0f, 0f), Vector3.one);
                    b.Box(Vector3.zero, new Vector3(3.4f, 0.08f, 2.3f), glassDark);
                    b.ResetTransform();
                    break;
                }
                case 20: // Панорамна резиденція — Stage 46: podium base, champagne-travertine ribbons, panoramic glass curtain wall & sky-garden terrace
                {
                    // Wide 2-floor luxury podium base
                    b.Box(new Vector3(0f, 1.45f, 0f), new Vector3(4.95f, 2.65f, 4.25f), limestone);
                    b.Box(new Vector3(0f, 1.35f, 2.15f), new Vector3(3.8f, 2.10f, 0.08f), glassDark);
                    b.Box(new Vector3(0f, 2.82f, 0f), new Vector3(5.10f, 0.18f, 4.40f), marble);
                    // Main panoramic glass tower (floors 3..9)
                    b.Box(new Vector3(0f, 8.20f, 0f), new Vector3(4.35f, 10.65f, 3.75f), glassDark);
                    // Mid-tower inset sky-garden terrace at floor 6 (y=8.2)
                    b.Box(new Vector3(0f, 8.15f, 0f), new Vector3(4.65f, 0.18f, 4.05f), marble);
                    for (int gx = -1; gx <= 1; gx += 2)
                        b.Ellipsoid(new Vector3(gx * 1.65f, 8.50f, 1.72f), new Vector3(0.36f, 0.28f, 0.24f), 4, 6, leaf);
                    // Crisp champagne-travertine floor bands & panoramic blue-silver glass mullions
                    for (int fl = 0; fl < 7; fl++)
                    {
                        float y = 3.55f + fl * 1.48f;
                        b.Box(new Vector3(0f, y - 0.66f, 0f), new Vector3(4.62f, 0.16f, 4.02f), marble);
                        // Continuous panoramic glass with slim vertical steel mullions
                        b.Box(new Vector3(0f, y, 1.90f), new Vector3(4.05f, 1.05f, 0.05f), glass);
                        b.Box(new Vector3(0f, y, -1.90f), new Vector3(4.05f, 1.05f, 0.05f), glass);
                        for (int m = -2; m <= 2; m++)
                            b.Box(new Vector3(m * 0.96f, y, 1.93f), new Vector3(0.06f, 1.15f, 0.07f), slate);
                        // Subtle warm interior apartment lighting on selected bays
                        float litX = ((fl % 3) - 1) * 0.96f;
                        b.Box(new Vector3(litX, y, 1.92f), new Vector3(0.84f, 0.88f, 0.04f), glow);
                    }
                    // Sleek overhanging architectural sky-canopy & recessed illuminated crown (no awkward beige box!)
                    b.Box(new Vector3(0f, 13.75f, 0f), new Vector3(4.68f, 0.22f, 4.08f), marble);
                    b.Box(new Vector3(0f, 14.35f, 0f), new Vector3(3.45f, 1.00f, 2.85f), glass);
                    b.Box(new Vector3(0f, 14.35f, 1.44f), new Vector3(2.85f, 0.72f, 0.04f), glow);
                    b.Box(new Vector3(0f, 14.95f, 0f), new Vector3(4.35f, 0.16f, 3.65f), marble);
                    break;
                }
                default: // 21: Скляний хмарочос — Stage 48: sleek crystalline silver-blue skyscraper with symmetrical sky-lobbies, sky-terrace & twin-fin spire
                {
                    // Grand 2-story marble & glass atrium podium
                    b.Box(new Vector3(0f, 1.40f, 0f), new Vector3(4.95f, 2.55f, 4.30f), marble);
                    b.Box(new Vector3(0f, 1.32f, 2.17f), new Vector3(4.05f, 2.05f, 0.08f), glass);
                    b.Box(new Vector3(0f, 1.32f, -2.17f), new Vector3(4.05f, 2.05f, 0.08f), glass);
                    // Stage 74 (report 003619): dark glass lobby door with steel frame (doors must NEVER glow bright white!)
                    b.Box(new Vector3(0f, 0.96f, 2.22f), new Vector3(1.55f, 1.42f, 0.06f), glassDark);
                    b.Box(new Vector3(0f, 0.96f, 2.24f), new Vector3(0.08f, 1.44f, 0.06f), slate);
                    b.Box(new Vector3(0f, 2.74f, 0f), new Vector3(5.16f, 0.18f, 4.50f), marble);

                    // Lower crystal shaft (bright reflective silver-cyan glass)
                    b.Box(new Vector3(0f, 6.95f, 0f), new Vector3(4.35f, 8.20f, 3.80f), glass);
                    // Mid-tower recessed sky-garden terrace
                    b.Box(new Vector3(0f, 11.15f, 0f), new Vector3(4.65f, 0.20f, 4.10f), marble);
                    for (int gx = -1; gx <= 1; gx += 2)
                        b.Ellipsoid(new Vector3(gx * 1.65f, 11.48f, 1.72f), new Vector3(0.36f, 0.28f, 0.24f), 4, 6, leaf);
                    // Upper tapered crystal shaft
                    b.Box(new Vector3(0f, 14.35f, 0f), new Vector3(3.55f, 6.20f, 3.10f), glassTeal);
                    // Illuminated crown pavilion & sleek diagonal glass fins
                    b.Box(new Vector3(0f, 18.25f, 0f), new Vector3(2.55f, 1.65f, 2.25f), glass);
                    b.Box(new Vector3(0f, 18.25f, 1.14f), new Vector3(2.10f, 0.95f, 0.04f), glow);
                    b.Box(new Vector3(0f, 18.25f, -1.14f), new Vector3(2.10f, 0.95f, 0.04f), glow);
                    b.Box(new Vector3(0f, 19.16f, 0f), new Vector3(2.85f, 0.16f, 2.55f), marble);

                    // Crisp white-steel corner fins & symmetrical horizontal architectural bands (no random blotches!)
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            b.Box(new Vector3(sx * 2.20f, 6.95f, sz * 1.92f), new Vector3(0.18f, 8.30f, 0.18f), marble);
                            b.Box(new Vector3(sx * 1.80f, 14.35f, sz * 1.56f), new Vector3(0.16f, 6.25f, 0.16f), marble);
                        }
                    // Stage 74 (report 233752): individual framed apartment windows across ALL floors with varied lit/unlit rooms (not a single solid bar!)
                    for (int fl = 0; fl < 5; fl++)
                    {
                        float y = 3.60f + fl * 1.56f;
                        b.Box(new Vector3(0f, y - 0.72f, 0f), new Vector3(4.50f, 0.14f, 3.95f), steel);
                        for (int m = -2; m <= 2; m++)
                        {
                            b.Box(new Vector3(m * 0.92f, y, 1.92f), new Vector3(0.08f, 1.48f, 0.08f), slate);
                            b.Box(new Vector3(m * 0.92f, y, -1.92f), new Vector3(0.08f, 1.48f, 0.08f), slate);
                        }
                        for (int bay = 0; bay < 4; bay++)
                        {
                            float bx = -1.38f + bay * 0.92f;
                            bool litFront = ((fl * 3 + bay + v) % 5) == 0 || ((fl + bay * 2 + v) % 7) == 0;
                            bool litBack  = ((fl * 5 + bay + v) % 4) == 1;
                            b.Box(new Vector3(bx, y, 1.92f), new Vector3(0.76f, 0.96f, 0.05f), litFront ? glow : glassDark);
                            b.Box(new Vector3(bx, y, -1.92f), new Vector3(0.76f, 0.96f, 0.05f), litBack ? glow : glassDark);
                        }
                    }
                    for (int fl = 0; fl < 4; fl++)
                    {
                        float y = 12.05f + fl * 1.50f;
                        b.Box(new Vector3(0f, y - 0.68f, 0f), new Vector3(3.70f, 0.14f, 3.24f), steel);
                        for (int m = -1; m <= 1; m++)
                        {
                            b.Box(new Vector3(m * 0.98f, y, 1.57f), new Vector3(0.08f, 1.44f, 0.08f), slate);
                            b.Box(new Vector3(m * 0.98f, y, -1.57f), new Vector3(0.08f, 1.44f, 0.08f), slate);
                        }
                        for (int bay = 0; bay < 3; bay++)
                        {
                            float bx = -0.98f + bay * 0.98f;
                            bool litF = ((fl * 2 + bay + v) % 3) == 0;
                            bool litB = ((fl * 3 + bay + v) % 4) == 0;
                            b.Box(new Vector3(bx, y, 1.57f), new Vector3(0.76f, 0.92f, 0.05f), litF ? glow : glassDark);
                            b.Box(new Vector3(bx, y, -1.57f), new Vector3(0.76f, 0.92f, 0.05f), litB ? glow : glassDark);
                        }
                    }
                    // Stage 51: sky-terrace greenery, warm glowing architectural crown halo & sleek twin spire
                    b.Box(new Vector3(-1.45f, 11.42f, 1.65f), new Vector3(0.95f, 0.22f, 0.32f), woodPanel);
                    b.Box(new Vector3(1.45f, 11.42f, 1.65f), new Vector3(0.95f, 0.22f, 0.32f), woodPanel);
                    for (int gx = -1; gx <= 1; gx += 2)
                        b.Ellipsoid(new Vector3(gx * 1.45f, 11.68f, 1.65f), new Vector3(0.42f, 0.28f, 0.28f), 5, 8, leaf);
                    b.Box(new Vector3(0f, 17.85f, 0f), new Vector3(3.76f, 0.18f, 3.30f), glow);
                    b.Box(new Vector3(-0.75f, 20.15f, 0f), new Vector3(0.12f, 1.95f, 1.45f), marble);
                    b.Box(new Vector3(0.75f, 20.15f, 0f), new Vector3(0.12f, 1.95f, 1.45f), marble);
                    b.Cylinder(new Vector3(0f, 19.22f, 0f), 0.11f, 0.02f, 4.10f, 8, steel);
                    b.Octa(new Vector3(0f, 23.38f, 0f), 0.18f, beacon);
                    break;
                }
            }

            return b.Build("House45_L" + level + "_V" + v);
        }

        static void AddFramedWindow(MeshBuilder b, float x, float y, float z, float w, float h, int glassCol, int frameCol, float dir)
        {
            // Outer frame, recessed glass pane, sill, lintel & cross mullions
            b.Box(new Vector3(x, y, z), new Vector3(w + 0.10f, h + 0.10f, 0.06f), frameCol);
            b.Box(new Vector3(x, y, z + dir * 0.02f), new Vector3(w, h, 0.05f), glassCol);
            b.Box(new Vector3(x, y, z + dir * 0.04f), new Vector3(0.04f, h, 0.03f), frameCol);
            b.Box(new Vector3(x, y + h * 0.06f, z + dir * 0.04f), new Vector3(w, 0.04f, 0.03f), frameCol);
            b.Box(new Vector3(x, y - h * 0.54f, z + dir * 0.05f), new Vector3(w + 0.14f, 0.06f, 0.10f), frameCol);
            b.Box(new Vector3(x, y + h * 0.54f, z + dir * 0.04f), new Vector3(w + 0.12f, 0.05f, 0.08f), frameCol);
        }

        static void AddFramedWindowRow(MeshBuilder b, float y, float z, float span, int count, float w, float h, int glassCol, int frameCol, float ox = 0f)
        {
            float dir = z >= 0f ? 1f : -1f;
            for (int i = 0; i < count; i++)
            {
                float x = ox + (count == 1 ? 0f : -span * 0.5f + span * (i / (float)(count - 1)));
                AddFramedWindow(b, x, y, z, w, h, glassCol, frameCol, dir);
            }
        }

        static void AddGableRoof(MeshBuilder b, float w, float d, float baseY, float ridgeY, int roofA, int roofB, int gableCol, float ox = 0f, float oz = 0f)
        {
            float hx = w * 0.5f, hz = d * 0.5f;
            Vector3 inside = new Vector3(ox, (baseY + ridgeY) * 0.5f, oz);
            b.Quad(new Vector3(ox - hx, baseY, oz - hz), new Vector3(ox + hx, baseY, oz - hz), new Vector3(ox + hx, ridgeY, oz), new Vector3(ox - hx, ridgeY, oz), roofA, inside);
            b.Quad(new Vector3(ox - hx, baseY, oz + hz), new Vector3(ox + hx, baseY, oz + hz), new Vector3(ox + hx, ridgeY, oz), new Vector3(ox - hx, ridgeY, oz), roofB, inside);
            b.Tri(new Vector3(ox - hx + 0.18f, baseY, oz - hz + 0.18f), new Vector3(ox - hx + 0.18f, baseY, oz + hz - 0.18f), new Vector3(ox - hx + 0.18f, ridgeY - 0.05f, oz), gableCol, inside);
            b.Tri(new Vector3(ox + hx - 0.18f, baseY, oz - hz + 0.18f), new Vector3(ox + hx - 0.18f, baseY, oz + hz - 0.18f), new Vector3(ox + hx - 0.18f, ridgeY - 0.05f, oz), gableCol, inside);
        }

        static void AddHipRoof(MeshBuilder b, float w, float d, float baseY, float ridgeY, int roofA, int roofB, float ox = 0f, float oz = 0f)
        {
            float hx = w * 0.5f, hz = d * 0.5f;
            float rx = Mathf.Max(0.15f, hx - hz * 0.55f);
            Vector3 inside = new Vector3(ox, baseY, oz);
            Vector3 bl = new Vector3(ox - hx, baseY, oz - hz), br = new Vector3(ox + hx, baseY, oz - hz);
            Vector3 fl = new Vector3(ox - hx, baseY, oz + hz), fr = new Vector3(ox + hx, baseY, oz + hz);
            Vector3 rl = new Vector3(ox - rx, ridgeY, oz), rr = new Vector3(ox + rx, ridgeY, oz);
            b.Quad(bl, br, rr, rl, roofA, inside);
            b.Quad(fl, fr, rr, rl, roofB, inside);
            b.Tri(bl, fl, rl, roofB, inside);
            b.Tri(br, fr, rr, roofA, inside);
        }
    }
}
