using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 46: Procedural 3D models for era construction material buildings:
    /// ClayPit, Brickworks, SandQuarry, Glassworks, SteelMill, and ConcretePlant.
    /// </summary>
    public static partial class AssetLibrary
    {
        static AssetMesh _clayPit46, _brickworks46, _sandQuarry46, _glassworks46, _steelMill46, _concretePlant46;

        public static AssetMesh ClayPit46()
        {
            if (_clayPit46 != null && _clayPit46.Mesh != null) return _clayPit46;
            var b = new MeshBuilder { TwoSided = true };
            int grass = b.Col(new Color(0.34f, 0.48f, 0.22f));
            int earth = b.Col(new Color(0.42f, 0.30f, 0.20f));
            int clay = b.Col(new Color(0.76f, 0.36f, 0.19f));
            int clayMid = b.Col(new Color(0.56f, 0.24f, 0.12f));
            int clayDeep = b.Col(new Color(0.28f, 0.11f, 0.06f));
            int pitShadow = b.Col(new Color(0.14f, 0.06f, 0.04f));
            int puddle = b.Col(new Color(0.26f, 0.44f, 0.52f), 0.85f);
            int wood = b.Col(new Color(0.48f, 0.32f, 0.18f));
            int woodDark = b.Col(new Color(0.30f, 0.19f, 0.10f));
            int iron = b.Col(new Color(0.28f, 0.30f, 0.34f), 0.55f);

            // Outer raised excavated earthen rim framing a deep recessed pit in the ground!
            b.Box(new Vector3(0f, 0.28f, -2.15f), new Vector3(5.6f, 0.64f, 0.90f), earth, grass);
            b.Box(new Vector3(-2.40f, 0.26f, -0.10f), new Vector3(0.86f, 0.60f, 4.1f), earth, grass);
            b.Box(new Vector3(2.40f, 0.26f, -0.10f), new Vector3(0.86f, 0.60f, 4.1f), earth, grass);
            b.Box(new Vector3(-1.62f, 0.20f, 2.02f), new Vector3(2.35f, 0.48f, 0.72f), earth, grass);
            b.Box(new Vector3(1.62f, 0.20f, 2.02f), new Vector3(2.35f, 0.48f, 0.72f), earth, grass);

            // Terraced inner clay pit walls descending down into a real deep shaded excavation (y = +0.18 -> -0.32 -> -0.82)
            // Upper terrace bench
            b.Box(new Vector3(0f, -0.02f, -1.52f), new Vector3(4.1f, 0.48f, 0.52f), clay);
            b.Box(new Vector3(-1.78f, -0.04f, -0.10f), new Vector3(0.54f, 0.44f, 3.1f), clay);
            b.Box(new Vector3(1.78f, -0.04f, -0.10f), new Vector3(0.54f, 0.44f, 3.1f), clay);
            // Lower deep terrace bench
            b.Box(new Vector3(0f, -0.34f, -1.06f), new Vector3(3.15f, 0.42f, 0.46f), clayMid);
            b.Box(new Vector3(-1.32f, -0.36f, -0.08f), new Vector3(0.46f, 0.38f, 2.2f), clayMid);
            b.Box(new Vector3(1.32f, -0.36f, -0.08f), new Vector3(0.46f, 0.38f, 2.2f), clayMid);
            // Deep pit floor + muddy clay-water pool at the very bottom
            b.Box(new Vector3(0f, -0.58f, -0.05f), new Vector3(2.45f, 0.14f, 2.05f), clayDeep, pitShadow);
            b.Box(new Vector3(-0.35f, -0.49f, -0.25f), new Vector3(1.15f, 0.04f, 0.85f), puddle);
            // Vertical dark interior pit walls so the hole looks genuinely carved down
            b.Box(new Vector3(0f, -0.22f, -1.78f), new Vector3(4.3f, 0.72f, 0.08f), pitShadow);
            b.Box(new Vector3(-2.05f, -0.22f, -0.10f), new Vector3(0.08f, 0.72f, 3.5f), pitShadow);
            b.Box(new Vector3(2.05f, -0.22f, -0.10f), new Vector3(0.08f, 0.72f, 3.5f), pitShadow);

            // Timber shoring posts & retaining planks along back pit wall
            for (int px = -2; px <= 2; px++)
                b.Beam(new Vector3(px * 0.78f, -0.52f, -1.32f), new Vector3(px * 0.78f, 0.74f, -1.32f), 0.06f, 5, woodDark);
            b.Box(new Vector3(0f, 0.36f, -1.28f), new Vector3(3.4f, 0.18f, 0.08f), wood);

            // Steep timber ramp with steel cart rails descending straight down into the pit!
            b.SetTRS(new Vector3(0f, -0.12f, 1.38f), Quaternion.Euler(22f, 0f, 0f), Vector3.one);
            b.Box(Vector3.zero, new Vector3(1.18f, 0.09f, 2.25f), wood);
            b.Box(new Vector3(-0.36f, 0.06f, 0f), new Vector3(0.06f, 0.05f, 2.25f), iron);
            b.Box(new Vector3(0.36f, 0.06f, 0f), new Vector3(0.06f, 0.05f, 2.25f), iron);
            b.ResetTransform();

            // Wooden A-frame hoist crane overhanging the deep clay pit with suspended clay bucket
            b.Beam(new Vector3(1.65f, 0.25f, -1.35f), new Vector3(0.45f, 2.35f, -0.45f), 0.08f, 5, woodDark);
            b.Beam(new Vector3(1.65f, 0.25f, 0.25f), new Vector3(0.45f, 2.35f, -0.45f), 0.08f, 5, woodDark);
            b.Beam(new Vector3(0.45f, 2.35f, -0.45f), new Vector3(0.45f, 0.55f, -0.45f), 0.024f, 4, iron);
            b.Cylinder(new Vector3(0.45f, 0.20f, -0.45f), 0.24f, 0.28f, 0.38f, 8, wood);
            b.Cylinder(new Vector3(0.45f, 0.50f, -0.45f), 0.22f, 0.14f, 0.14f, 8, clay);

            // Loaded clay cart & fresh excavated clay mounds on the rim
            b.Box(new Vector3(1.48f, 0.64f, 1.82f), new Vector3(0.88f, 0.42f, 0.62f), woodDark);
            b.Box(new Vector3(1.48f, 0.88f, 1.82f), new Vector3(0.76f, 0.24f, 0.50f), clay);
            b.Cylinder(new Vector3(-1.62f, 0.44f, 1.88f), 0.64f, 0.10f, 0.62f, 7, clay);
            b.Cylinder(new Vector3(-2.12f, 0.46f, 1.42f), 0.46f, 0.08f, 0.46f, 7, clayMid);

            _clayPit46 = b.Build("ClayPit46");
            return _clayPit46;
        }

        public static AssetMesh Brickworks46()
        {
            if (_brickworks46 != null && _brickworks46.Mesh != null) return _brickworks46;
            var b = new MeshBuilder { TwoSided = true };
            int plinth = b.Col(new Color(0.45f, 0.44f, 0.42f));
            int brick = b.Col(new Color(0.68f, 0.27f, 0.18f));
            int brickDark = b.Col(new Color(0.50f, 0.20f, 0.14f));
            int stone = b.Col(new Color(0.68f, 0.65f, 0.60f));
            int wood = b.Col(new Color(0.52f, 0.36f, 0.20f));
            int roof = b.Col(new Color(0.40f, 0.22f, 0.16f));
            int fire = b.Col(new Color(1.0f, 0.52f, 0.12f), 0.2f, 2.2f);
            int soot = b.Col(new Color(0.20f, 0.19f, 0.19f));

            b.Box(new Vector3(0f, -0.15f, 0f), new Vector3(5.0f, 0.65f, 4.2f), plinth, stone);
            // Main vaulted brick kiln body
            b.Box(new Vector3(-0.45f, 1.35f, -0.20f), new Vector3(2.9f, 2.35f, 2.6f), brick);
            b.Box(new Vector3(-0.45f, 2.58f, -0.20f), new Vector3(3.1f, 0.20f, 2.8f), brickDark);
            // Glowing kiln furnace mouth on front
            b.Box(new Vector3(-0.45f, 0.85f, 1.12f), new Vector3(1.15f, 1.15f, 0.16f), stone);
            b.Box(new Vector3(-0.45f, 0.78f, 1.18f), new Vector3(0.76f, 0.86f, 0.08f), fire);
            // Tall tapering brick smokestack chimney
            b.Cylinder(new Vector3(-1.35f, 2.55f, -0.85f), 0.52f, 0.30f, 3.85f, 8, brick);
            b.Cylinder(new Vector3(-1.35f, 6.40f, -0.85f), 0.36f, 0.34f, 0.25f, 8, soot);
            // Drying shed lean-to on right + neatly stacked fired brick pallets
            for (int px = 0; px < 2; px++)
                for (int pz = -1; pz <= 1; pz += 2)
                    b.Beam(new Vector3(1.25f + px * 0.95f, 0.18f, 0.15f + pz * 1.15f),
                           new Vector3(1.25f + px * 0.95f, 2.05f, 0.15f + pz * 1.15f), 0.07f, 5, wood);
            b.Box(new Vector3(1.72f, 2.12f, 0.15f), new Vector3(1.40f, 0.14f, 2.65f), roof);
            // Brick stacks
            b.Box(new Vector3(1.65f, 0.62f, -0.45f), new Vector3(0.82f, 0.82f, 0.72f), brick);
            b.Box(new Vector3(1.65f, 0.54f, 0.65f), new Vector3(0.82f, 0.66f, 0.72f), brickDark);
            b.Box(new Vector3(0.85f, 0.44f, 1.45f), new Vector3(0.75f, 0.46f, 0.45f), brick);

            _brickworks46 = b.Build("Brickworks46");
            return _brickworks46;
        }

        public static AssetMesh SandQuarry46()
        {
            if (_sandQuarry46 != null && _sandQuarry46.Mesh != null) return _sandQuarry46;
            var b = new MeshBuilder { TwoSided = true };
            int grass = b.Col(new Color(0.46f, 0.52f, 0.28f));
            int sand = b.Col(new Color(0.90f, 0.79f, 0.46f));
            int sandBright = b.Col(new Color(0.97f, 0.89f, 0.62f));
            int sandMid = b.Col(new Color(0.74f, 0.62f, 0.34f));
            int sandDeep = b.Col(new Color(0.42f, 0.33f, 0.16f));
            int pitShadow = b.Col(new Color(0.24f, 0.18f, 0.09f));
            int wood = b.Col(new Color(0.50f, 0.34f, 0.18f));
            int woodDark = b.Col(new Color(0.32f, 0.20f, 0.11f));
            int iron = b.Col(new Color(0.30f, 0.32f, 0.36f), 0.55f);

            // Raised sandy rim embankments surrounding a real stepped excavated sand pit!
            b.Box(new Vector3(0f, 0.28f, -2.15f), new Vector3(5.6f, 0.64f, 0.90f), sand, grass);
            b.Box(new Vector3(-2.40f, 0.26f, -0.10f), new Vector3(0.86f, 0.60f, 4.1f), sand, grass);
            b.Box(new Vector3(2.40f, 0.26f, -0.10f), new Vector3(0.86f, 0.60f, 4.1f), sand, grass);
            b.Box(new Vector3(-1.62f, 0.20f, 2.02f), new Vector3(2.35f, 0.48f, 0.72f), sand, sandBright);
            b.Box(new Vector3(1.62f, 0.20f, 2.02f), new Vector3(2.35f, 0.48f, 0.72f), sand, sandBright);

            // Multi-tier stepped sand quarry benches descending down into a deep shaded excavation
            b.Box(new Vector3(0f, -0.02f, -1.52f), new Vector3(4.1f, 0.48f, 0.52f), sandBright);
            b.Box(new Vector3(-1.78f, -0.04f, -0.10f), new Vector3(0.54f, 0.44f, 3.1f), sandBright);
            b.Box(new Vector3(1.78f, -0.04f, -0.10f), new Vector3(0.54f, 0.44f, 3.1f), sandBright);
            b.Box(new Vector3(0f, -0.34f, -1.06f), new Vector3(3.15f, 0.42f, 0.46f), sandMid);
            b.Box(new Vector3(-1.32f, -0.36f, -0.08f), new Vector3(0.46f, 0.38f, 2.2f), sandMid);
            b.Box(new Vector3(1.32f, -0.36f, -0.08f), new Vector3(0.46f, 0.38f, 2.2f), sandMid);
            // Deep pit floor & dark recessed inner walls
            b.Box(new Vector3(0f, -0.58f, -0.05f), new Vector3(2.45f, 0.14f, 2.05f), sandDeep, pitShadow);
            b.Box(new Vector3(0f, -0.22f, -1.78f), new Vector3(4.3f, 0.72f, 0.08f), pitShadow);
            b.Box(new Vector3(-2.05f, -0.22f, -0.10f), new Vector3(0.08f, 0.72f, 3.5f), pitShadow);
            b.Box(new Vector3(2.05f, -0.22f, -0.10f), new Vector3(0.08f, 0.72f, 3.5f), pitShadow);

            // Timber shoring posts along the deep cut
            for (int px = -2; px <= 2; px++)
                b.Beam(new Vector3(px * 0.78f, -0.52f, -1.32f), new Vector3(px * 0.78f, 0.74f, -1.32f), 0.06f, 5, woodDark);
            b.Box(new Vector3(0f, 0.36f, -1.28f), new Vector3(3.4f, 0.18f, 0.08f), wood);

            // Steep timber ramp with steel cart rails descending straight into the sand pit
            b.SetTRS(new Vector3(0f, -0.12f, 1.38f), Quaternion.Euler(22f, 0f, 0f), Vector3.one);
            b.Box(Vector3.zero, new Vector3(1.18f, 0.09f, 2.25f), wood);
            b.Box(new Vector3(-0.36f, 0.06f, 0f), new Vector3(0.06f, 0.05f, 2.25f), iron);
            b.Box(new Vector3(0.36f, 0.06f, 0f), new Vector3(0.06f, 0.05f, 2.25f), iron);
            b.ResetTransform();

            // Wooden A-frame hoist crane overhanging the deep pit with hanging sand bucket
            b.Beam(new Vector3(-1.65f, 0.25f, -1.35f), new Vector3(-0.45f, 2.35f, -0.45f), 0.08f, 5, woodDark);
            b.Beam(new Vector3(-1.65f, 0.25f, 0.25f), new Vector3(-0.45f, 2.35f, -0.45f), 0.08f, 5, woodDark);
            b.Beam(new Vector3(-0.45f, 2.35f, -0.45f), new Vector3(-0.45f, 0.55f, -0.45f), 0.024f, 4, iron);
            b.Cylinder(new Vector3(-0.45f, 0.20f, -0.45f), 0.24f, 0.28f, 0.38f, 8, wood);
            b.Cylinder(new Vector3(-0.45f, 0.50f, -0.45f), 0.22f, 0.14f, 0.14f, 8, sandBright);

            // Loaded sand cart & conical sifted quartz sand stockpiles on the rim
            b.Box(new Vector3(1.48f, 0.64f, 1.82f), new Vector3(0.88f, 0.42f, 0.62f), woodDark);
            b.Box(new Vector3(1.48f, 0.88f, 1.82f), new Vector3(0.76f, 0.24f, 0.50f), sandBright);
            b.Cylinder(new Vector3(-1.58f, 0.44f, 1.88f), 0.70f, 0.08f, 0.68f, 7, sandBright);
            b.Cylinder(new Vector3(2.10f, 0.46f, 1.30f), 0.52f, 0.06f, 0.52f, 7, sand);

            _sandQuarry46 = b.Build("SandQuarry46");
            return _sandQuarry46;
        }

        public static AssetMesh Glassworks46()
        {
            if (_glassworks46 != null && _glassworks46.Mesh != null) return _glassworks46;
            var b = new MeshBuilder { TwoSided = true };
            int plinth = b.Col(new Color(0.45f, 0.44f, 0.42f));
            int stone = b.Col(new Color(0.72f, 0.69f, 0.64f));
            int brick = b.Col(new Color(0.62f, 0.29f, 0.21f));
            int roof = b.Col(new Color(0.24f, 0.34f, 0.44f), 0.25f);
            int wood = b.Col(new Color(0.48f, 0.33f, 0.19f));
            int glass = b.Col(new Color(0.45f, 0.80f, 0.92f), 0.90f, 0.25f);
            int fire = b.Col(new Color(1.0f, 0.62f, 0.18f), 0.25f, 2.4f);

            b.Box(new Vector3(0f, -0.15f, 0f), new Vector3(5.0f, 0.65f, 4.2f), plinth, stone);
            // Main stone & brick glasshouse workshop
            b.Box(new Vector3(-0.35f, 1.55f, -0.15f), new Vector3(3.4f, 2.75f, 2.9f), stone);
            AddGableRoof(b, 3.8f, 3.3f, 2.90f, 4.15f, roof, roof, stone, -0.35f, -0.15f);
            // Conical glass-melting furnace dome & chimney
            b.Cylinder(new Vector3(-1.35f, 2.85f, -0.75f), 0.72f, 0.26f, 2.85f, 10, brick);
            // Glowing crucible viewport & arched door
            b.Box(new Vector3(-1.15f, 1.05f, 1.34f), new Vector3(0.76f, 0.88f, 0.12f), brick);
            b.Box(new Vector3(-1.15f, 1.05f, 1.40f), new Vector3(0.54f, 0.64f, 0.06f), fire);
            b.Box(new Vector3(0.35f, 0.96f, 1.34f), new Vector3(0.86f, 1.50f, 0.10f), wood);
            // Outdoor wooden A-frame rack holding finished shimmering glass sheets!
            b.Box(new Vector3(1.85f, 0.26f, 0.35f), new Vector3(0.95f, 0.16f, 1.85f), wood);
            for (int gx = -1; gx <= 1; gx++)
                b.Box(new Vector3(1.85f + gx * 0.24f, 1.08f, 0.35f), new Vector3(0.06f, 1.48f, 1.45f), glass);

            _glassworks46 = b.Build("Glassworks46");
            return _glassworks46;
        }

        public static AssetMesh SteelMill46()
        {
            if (_steelMill46 != null && _steelMill46.Mesh != null) return _steelMill46;
            var b = new MeshBuilder { TwoSided = true };
            int plinth = b.Col(new Color(0.38f, 0.39f, 0.41f));
            int brick = b.Col(new Color(0.52f, 0.24f, 0.20f));
            int steel = b.Col(new Color(0.32f, 0.38f, 0.46f), 0.68f);
            int steelBright = b.Col(new Color(0.62f, 0.68f, 0.74f), 0.75f);
            int slate = b.Col(new Color(0.22f, 0.24f, 0.28f));
            int fire = b.Col(new Color(1.0f, 0.45f, 0.10f), 0.2f, 2.6f);

            b.Box(new Vector3(0f, -0.15f, 0f), new Vector3(5.4f, 0.68f, 4.4f), plinth, slate);
            // Industrial foundry hall
            b.Box(new Vector3(-0.35f, 1.85f, -0.10f), new Vector3(3.8f, 3.35f, 3.2f), brick);
            // Sawtooth / monitor industrial roof
            AddGableRoof(b, 4.1f, 3.5f, 3.50f, 4.55f, slate, steel, brick, -0.35f, -0.10f);
            b.Box(new Vector3(-0.35f, 4.55f, -0.10f), new Vector3(2.8f, 0.48f, 0.95f), steel);
            // Twin tall blast-furnace steel smokestacks
            b.Cylinder(new Vector3(-1.45f, 3.50f, -1.05f), 0.46f, 0.34f, 3.85f, 10, slate);
            b.Cylinder(new Vector3(-0.35f, 3.50f, -1.05f), 0.42f, 0.30f, 3.45f, 10, slate);
            // Glowing molten steel furnace bay opening
            b.Box(new Vector3(-0.35f, 1.05f, 1.54f), new Vector3(1.55f, 1.65f, 0.12f), slate);
            b.Box(new Vector3(-0.35f, 0.98f, 1.59f), new Vector3(1.15f, 1.25f, 0.06f), fire);
            // Outdoor steel I-beam stack & gantry rack
            for (int i = 0; i < 3; i++)
                b.Box(new Vector3(2.05f, 0.38f + i * 0.24f, 0.35f), new Vector3(0.45f, 0.16f, 2.25f), steelBright);
            b.Box(new Vector3(2.05f, 2.25f, -0.75f), new Vector3(0.14f, 4.1f, 0.14f), steel);
            b.Box(new Vector3(2.05f, 2.25f, 1.45f), new Vector3(0.14f, 4.1f, 0.14f), steel);
            b.Box(new Vector3(2.05f, 4.25f, 0.35f), new Vector3(0.24f, 0.24f, 2.45f), steel);

            _steelMill46 = b.Build("SteelMill46");
            return _steelMill46;
        }

        public static AssetMesh ConcretePlant46()
        {
            if (_concretePlant46 != null && _concretePlant46.Mesh != null) return _concretePlant46;
            var b = new MeshBuilder { TwoSided = true };
            int plinth = b.Col(new Color(0.44f, 0.45f, 0.47f));
            int concrete = b.Col(new Color(0.80f, 0.82f, 0.84f));
            int concreteDark = b.Col(new Color(0.56f, 0.58f, 0.62f));
            int steel = b.Col(new Color(0.28f, 0.36f, 0.46f), 0.65f);
            int steelLight = b.Col(new Color(0.58f, 0.64f, 0.70f), 0.72f);
            int yellow = b.Col(new Color(0.94f, 0.72f, 0.14f), 0.38f);
            int sand = b.Col(new Color(0.92f, 0.82f, 0.48f));
            int gravel = b.Col(new Color(0.52f, 0.54f, 0.57f));
            int glass = b.Col(new Color(0.45f, 0.82f, 0.96f), 0.88f, 0.28f);

            // Heavy industrial foundation pad
            b.Box(new Vector3(0f, -0.15f, 0f), new Vector3(5.6f, 0.68f, 4.6f), plinth, concreteDark);

            // 1. Twin vertical cement silos on braced steel legs (back-left)
            for (int idx = 0; idx < 2; idx++)
            {
                float sx0 = -1.65f + idx * 1.35f;
                float sz0 = -0.95f;
                float sr = idx == 0 ? 0.62f : 0.54f;
                float sh = idx == 0 ? 3.55f : 3.10f;
                for (int lx = -1; lx <= 1; lx += 2)
                    for (int lz = -1; lz <= 1; lz += 2)
                        b.Beam(new Vector3(sx0 + lx * (sr * 0.68f), 0.18f, sz0 + lz * (sr * 0.68f)),
                               new Vector3(sx0 + lx * (sr * 0.62f), 1.65f, sz0 + lz * (sr * 0.62f)), 0.065f, 5, steel);
                // Silo lower cone hopper, main drum, safety band & top cone cap
                b.Cylinder(new Vector3(sx0, 1.05f, sz0), 0.16f, sr, 0.62f, 12, steelLight);
                b.Cylinder(new Vector3(sx0, 1.65f, sz0), sr, sr * 0.98f, sh, 12, concrete);
                b.Cylinder(new Vector3(sx0, 1.65f + sh * 0.68f, sz0), sr * 1.01f, sr * 1.01f, 0.28f, 12, yellow);
                b.Cylinder(new Vector3(sx0, 1.65f + sh, sz0), sr * 1.03f, 0.12f, 0.52f, 12, steel);
                // Top dust collector & safety railing ring
                b.Cylinder(new Vector3(sx0, 1.65f + sh + 0.45f, sz0), 0.16f, 0.16f, 0.42f, 8, steelLight);
            }
            // Connecting catwalk bridge between the twin silos
            b.Box(new Vector3(-0.98f, 5.15f, -0.95f), new Vector3(1.45f, 0.08f, 0.42f), steelLight);

            // 2. Central elevated batching plant tower & glazed operator control room (back-right)
            b.Box(new Vector3(1.25f, 1.45f, -0.65f), new Vector3(2.15f, 2.55f, 2.15f), concreteDark);
            b.Box(new Vector3(1.25f, 2.78f, -0.65f), new Vector3(2.30f, 0.16f, 2.30f), steel);
            // Operator control cabin with wrap-around windows on top of batching house
            b.Box(new Vector3(1.25f, 3.35f, -0.55f), new Vector3(1.65f, 1.02f, 1.55f), concrete);
            b.Box(new Vector3(1.25f, 3.40f, 0.24f), new Vector3(1.35f, 0.52f, 0.06f), glass);
            b.Box(new Vector3(0.41f, 3.40f, -0.55f), new Vector3(0.06f, 0.52f, 1.15f), glass);
            b.Box(new Vector3(1.25f, 3.92f, -0.55f), new Vector3(1.82f, 0.12f, 1.72f), steel);

            // 3. Horizontal twin-shaft industrial drum mixer on steel cradle (front-right)
            b.Box(new Vector3(1.25f, 0.52f, 1.15f), new Vector3(1.85f, 0.65f, 1.05f), steel);
            b.SetTRS(new Vector3(1.25f, 1.22f, 1.15f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
            b.Cylinder(new Vector3(0f, -0.82f, 0f), 0.54f, 0.54f, 1.64f, 12, yellow);
            b.Cylinder(new Vector3(0f, -0.35f, 0f), 0.57f, 0.57f, 0.14f, 12, steel);
            b.Cylinder(new Vector3(0f, 0.25f, 0f), 0.57f, 0.57f, 0.14f, 12, steel);
            b.ResetTransform();
            // Discharge chute from batching tower into mixer
            b.Beam(new Vector3(1.25f, 2.15f, 0.25f), new Vector3(1.25f, 1.45f, 1.05f), 0.18f, 6, steelLight);

            // 4. Aggregate feed bins (sand & gravel bays) + inclined steel truss conveyor belt (front-left)
            b.Box(new Vector3(-1.45f, 0.52f, 1.15f), new Vector3(1.75f, 0.68f, 1.15f), concreteDark);
            b.Box(new Vector3(-1.45f, 0.62f, 1.15f), new Vector3(0.10f, 0.78f, 1.12f), steel);
            b.Cylinder(new Vector3(-1.88f, 0.78f, 1.15f), 0.36f, 0.08f, 0.36f, 6, sand);
            b.Cylinder(new Vector3(-1.02f, 0.78f, 1.15f), 0.36f, 0.08f, 0.36f, 6, gravel);
            // Inclined conveyor belt from aggregate bins up to the batching tower
            b.Beam(new Vector3(-1.05f, 0.75f, 0.85f), new Vector3(0.65f, 2.65f, -0.35f), 0.16f, 6, steel);
            b.Beam(new Vector3(-0.30f, 3.45f, -0.90f), new Vector3(0.55f, 2.55f, -0.65f), 0.11f, 6, steelLight);

            // 5. Neat stack of reinforced concrete blocks & jersey barriers ready for shipment
            b.Box(new Vector3(-0.05f, 0.42f, 1.45f), new Vector3(0.76f, 0.46f, 0.54f), concrete);
            b.Box(new Vector3(-0.05f, 0.78f, 1.45f), new Vector3(0.64f, 0.32f, 0.46f), concreteDark);

            _concretePlant46 = b.Build("ConcretePlant46");
            return _concretePlant46;
        }

        // ------------------------------------------------------------------ Stage 48: WoodYard, MaterialYard, Shipyard & Sailing Ship
        static AssetMesh _woodYard48, _materialYard48, _shipyard48, _ship48;

        public static AssetMesh WoodYard48()
        {
            if (_woodYard48 != null && _woodYard48.Mesh != null) return _woodYard48;
            var b = new MeshBuilder { TwoSided = true };
            int earth = b.Col(new Color(0.48f, 0.40f, 0.28f));
            int log = b.Col(new Color(0.56f, 0.37f, 0.19f));
            int logDark = b.Col(new Color(0.38f, 0.24f, 0.12f));
            int roof = b.Col(new Color(0.52f, 0.30f, 0.18f));
            int plank = b.Col(new Color(0.66f, 0.48f, 0.28f));

            b.Box(new Vector3(0f, -0.14f, 0f), new Vector3(4.6f, 0.48f, 3.8f), earth);
            // Open timber shed posts & pitched roof
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Beam(new Vector3(sx * 1.95f, 0.08f, sz * 1.45f), new Vector3(sx * 1.95f, 2.25f, sz * 1.45f), 0.09f, 5, logDark);
            AddGableRoof(b, 4.5f, 3.5f, 2.22f, 3.25f, roof, logDark, plank);
            // Two neat stacked log pyramids inside the woodyard
            for (int side = -1; side <= 1; side += 2)
                for (int row = 0; row < 3; row++)
                    for (int k = 0; k < 4 - row; k++)
                    {
                        float z = -0.85f + (k + row * 0.5f) * 0.48f;
                        b.Beam(new Vector3(side * 0.95f - 0.72f, 0.28f + row * 0.32f, z),
                               new Vector3(side * 0.95f + 0.72f, 0.28f + row * 0.32f, z), 0.16f, 6, (k + row) % 2 == 0 ? log : logDark);
                    }
            _woodYard48 = b.Build("WoodYard48");
            return _woodYard48;
        }

        public static AssetMesh MaterialYard48()
        {
            if (_materialYard48 != null && _materialYard48.Mesh != null) return _materialYard48;
            var b = new MeshBuilder { TwoSided = true };
            int plinth = b.Col(new Color(0.50f, 0.50f, 0.52f));
            int roof = b.Col(new Color(0.28f, 0.36f, 0.46f));
            int steel = b.Col(new Color(0.55f, 0.62f, 0.70f), 0.72f);
            int clay = b.Col(new Color(0.74f, 0.38f, 0.20f));
            int brick = b.Col(new Color(0.72f, 0.26f, 0.18f));
            int sand = b.Col(new Color(0.94f, 0.85f, 0.50f));
            int glass = b.Col(new Color(0.42f, 0.78f, 0.92f), 0.88f, 0.22f);
            int concrete = b.Col(new Color(0.80f, 0.82f, 0.84f));
            int wood = b.Col(new Color(0.46f, 0.32f, 0.18f));

            // Paved industrial storage depot with canopy over back half
            b.Box(new Vector3(0f, -0.14f, 0f), new Vector3(5.6f, 0.56f, 4.6f), plinth);
            for (int sx = -1; sx <= 1; sx++)
            {
                b.Beam(new Vector3(sx * 2.4f, 0.14f, -1.95f), new Vector3(sx * 2.4f, 2.55f, -1.95f), 0.08f, 5, steel);
                b.Beam(new Vector3(sx * 2.4f, 0.14f, 0.15f), new Vector3(sx * 2.4f, 2.35f, 0.15f), 0.08f, 5, steel);
            }
            b.Box(new Vector3(0f, 2.52f, -0.90f), new Vector3(5.4f, 0.14f, 2.55f), roof);
            // Visual pallets of all 6 era materials!
            // 1. Clay bin (back-left)
            b.Box(new Vector3(-1.75f, 0.42f, -1.05f), new Vector3(1.15f, 0.48f, 1.05f), wood);
            b.Box(new Vector3(-1.75f, 0.72f, -1.05f), new Vector3(0.96f, 0.28f, 0.88f), clay);
            // 2. Red Brick pallets (back-center)
            b.Box(new Vector3(0f, 0.58f, -1.05f), new Vector3(1.10f, 0.82f, 0.95f), brick);
            // 3. Glass panes rack (back-right)
            b.Box(new Vector3(1.75f, 0.24f, -1.05f), new Vector3(1.05f, 0.16f, 1.05f), wood);
            for (int gi = -1; gi <= 1; gi++)
                b.Box(new Vector3(1.75f + gi * 0.26f, 0.98f, -1.05f), new Vector3(0.06f, 1.32f, 0.92f), glass);
            // 4. Golden Sand bin (front-left)
            b.Box(new Vector3(-1.75f, 0.42f, 1.15f), new Vector3(1.15f, 0.45f, 1.00f), wood);
            b.Cylinder(new Vector3(-1.75f, 0.62f, 1.15f), 0.48f, 0.10f, 0.36f, 6, sand);
            // 5. Steel I-beams stack (front-center)
            for (int si = 0; si < 3; si++)
                b.Box(new Vector3(0f, 0.28f + si * 0.22f, 1.15f), new Vector3(1.25f, 0.14f, 0.68f), steel);
            // 6. Concrete blocks (front-right)
            b.Box(new Vector3(1.75f, 0.52f, 1.15f), new Vector3(1.05f, 0.68f, 0.85f), concrete);

            _materialYard48 = b.Build("MaterialYard48");
            return _materialYard48;
        }

        public static AssetMesh Shipyard48()
        {
            if (_shipyard48 != null && _shipyard48.Mesh != null) return _shipyard48;
            var b = new MeshBuilder { TwoSided = true };
            int wood = b.Col(new Color(0.54f, 0.36f, 0.20f));
            int woodDark = b.Col(new Color(0.36f, 0.23f, 0.12f));
            int stone = b.Col(new Color(0.56f, 0.55f, 0.52f));
            int roof = b.Col(new Color(0.24f, 0.38f, 0.52f));
            int sail = b.Col(new Color(0.95f, 0.92f, 0.84f));

            b.Box(new Vector3(0f, -0.15f, 0f), new Vector3(5.6f, 0.62f, 4.8f), stone);
            // Timber slipway cradle with wooden ship hull being framed
            b.Box(new Vector3(-0.75f, 0.52f, 0.25f), new Vector3(1.45f, 0.68f, 3.25f), wood);
            b.Box(new Vector3(-0.75f, 0.98f, -1.05f), new Vector3(1.25f, 0.45f, 0.85f), woodDark);
            b.Beam(new Vector3(-0.75f, 0.85f, 0.35f), new Vector3(-0.75f, 3.65f, 0.35f), 0.08f, 6, woodDark);
            // Boatwright workshop & sail loft on right
            b.Box(new Vector3(1.55f, 1.25f, -0.35f), new Vector3(2.0f, 2.15f, 2.8f), wood);
            AddGableRoof(b, 2.35f, 3.15f, 2.30f, 3.35f, roof, woodDark, wood, 1.55f, -0.35f);
            // Folded white canvas sail roll outside
            b.Cylinder(new Vector3(1.55f, 0.35f, 1.55f), 0.24f, 0.24f, 1.45f, 8, sail);
            // Timber crane jib
            b.Beam(new Vector3(-2.15f, 0.15f, 0.25f), new Vector3(-2.15f, 3.45f, 0.25f), 0.10f, 6, woodDark);
            b.Beam(new Vector3(-2.15f, 3.25f, 0.25f), new Vector3(-0.45f, 3.85f, 0.25f), 0.08f, 5, woodDark);

            _shipyard48 = b.Build("Shipyard48");
            return _shipyard48;
        }

        public static AssetMesh Ship48()
        {
            if (_ship48 != null && _ship48.Mesh != null) return _ship48;
            // Stage 74 (report 233156): detailed Blender 5.3 Caravel with proper stern rudder, helm wheel, mast & billowing sail!
            var bl = BlenderModelLoader72.TryLoadAssetMesh(
                "Models/ShipDetailed74",
                VillageLife.Core.MaterialFactory.Get(new Color(0.46f, 0.30f, 0.17f)),
                VillageLife.Core.MaterialFactory.Get(new Color(0.30f, 0.19f, 0.11f)),
                VillageLife.Core.MaterialFactory.Get(new Color(0.62f, 0.45f, 0.26f)),
                VillageLife.Core.MaterialFactory.Get(new Color(0.95f, 0.92f, 0.84f)),
                VillageLife.Core.MaterialFactory.Get(new Color(0.82f, 0.22f, 0.18f)));
            if (bl != null) { _ship48 = bl; return _ship48; }
            var b = new MeshBuilder { TwoSided = true };
            int hull = b.Col(new Color(0.44f, 0.25f, 0.13f));
            int hullMid = b.Col(new Color(0.54f, 0.33f, 0.17f));
            int hullDark = b.Col(new Color(0.26f, 0.15f, 0.08f));
            int trimGold = b.Col(new Color(0.84f, 0.66f, 0.24f), 0.50f);
            int deck = b.Col(new Color(0.70f, 0.52f, 0.32f));
            int mast = b.Col(new Color(0.32f, 0.20f, 0.10f));
            int rope = b.Col(new Color(0.68f, 0.58f, 0.40f));
            int sail = b.Col(new Color(0.97f, 0.94f, 0.86f));
            int sailStripe = b.Col(new Color(0.76f, 0.18f, 0.16f));
            int flag = b.Col(new Color(0.86f, 0.18f, 0.16f));
            int iron = b.Col(new Color(0.24f, 0.26f, 0.30f), 0.55f);
            int lantern = b.Col(new Color(1.0f, 0.82f, 0.38f), 0.2f, 2.0f);
            int crate = b.Col(new Color(0.58f, 0.40f, 0.22f));
            int foam = b.Col(new Color(0.86f, 0.93f, 0.98f), 0.15f, 0.25f);

            // 1. Deep submerged keel & gracefully tapered wooden hull (extends below y=0 so it sits IN the water, never floating!)
            b.Box(new Vector3(0f, -0.08f, 0.05f), new Vector3(1.18f, 0.56f, 3.35f), hullDark);
            b.Box(new Vector3(0f, 0.48f, -0.05f), new Vector3(1.88f, 0.62f, 2.75f), hull, deck);
            // Smooth multi-step tapered bow/prow
            b.Box(new Vector3(0f, 0.50f, 1.56f), new Vector3(1.36f, 0.62f, 0.84f), hullMid, deck);
            b.Box(new Vector3(0f, 0.54f, 2.16f), new Vector3(0.82f, 0.62f, 0.58f), hull, deck);
            b.Box(new Vector3(0f, 0.58f, 2.58f), new Vector3(0.36f, 0.56f, 0.36f), hullDark, trimGold);
            // Subtle waterline wake foam ribbons flanking the bow & stern
            b.Box(new Vector3(-0.98f, 0.12f, -0.45f), new Vector3(0.14f, 0.04f, 3.10f), foam);
            b.Box(new Vector3(0.98f, 0.12f, -0.45f), new Vector3(0.14f, 0.04f, 3.10f), foam);
            b.Box(new Vector3(0f, 0.12f, -2.35f), new Vector3(1.15f, 0.04f, 0.85f), foam);
            // Decorative gold wales & oak rubbing strakes along hull sides
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(side * 0.96f, 0.58f, -0.05f), new Vector3(0.07f, 0.10f, 2.78f), trimGold);
                b.Box(new Vector3(side * 0.95f, 0.36f, -0.05f), new Vector3(0.06f, 0.09f, 2.74f), hullDark);
            }

            // 2. Raised quarterdeck (stern castle) & forecastle with glowing cabin windows & gilded stern lantern
            b.Box(new Vector3(0f, 0.98f, -1.25f), new Vector3(1.70f, 0.58f, 1.24f), hullMid, deck);
            b.Box(new Vector3(0f, 1.02f, -1.90f), new Vector3(1.26f, 0.34f, 0.09f), trimGold);
            for (int wx = -1; wx <= 1; wx++)
                b.Box(new Vector3(wx * 0.38f, 1.00f, -1.93f), new Vector3(0.24f, 0.24f, 0.06f), lantern);
            // Stern lantern post
            b.Beam(new Vector3(0f, 1.28f, -1.86f), new Vector3(0f, 1.82f, -1.98f), 0.035f, 4, iron);
            b.Box(new Vector3(0f, 1.86f, -2.00f), new Vector3(0.18f, 0.22f, 0.18f), lantern);
            // Stern rudder blade
            b.Box(new Vector3(0f, 0.32f, -2.02f), new Vector3(0.12f, 0.86f, 0.42f), hullDark);
            // Forecastle deck & bow rail
            b.Box(new Vector3(0f, 0.92f, 1.66f), new Vector3(1.22f, 0.28f, 0.78f), hullDark, deck);

            // 3. Gunwale bulwarks & wooden deck railings along both sides
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(side * 0.88f, 0.88f, -0.02f), new Vector3(0.11f, 0.24f, 2.68f), hullDark);
                b.Box(new Vector3(side * 0.82f, 1.36f, -1.25f), new Vector3(0.09f, 0.20f, 1.20f), hullDark);
                for (float rz = -0.55f; rz <= 1.25f; rz += 0.60f)
                    b.Beam(new Vector3(side * 0.88f, 0.76f, rz), new Vector3(side * 0.88f, 1.10f, rz), 0.035f, 4, mast);
                b.Beam(new Vector3(side * 0.88f, 1.10f, -0.62f), new Vector3(side * 0.88f, 1.10f, 1.32f), 0.045f, 4, trimGold);
            }
            // Captain's steering wheel / helm pedestal on quarterdeck
            b.Box(new Vector3(0f, 1.42f, -0.92f), new Vector3(0.20f, 0.36f, 0.20f), mast);
            b.SetTRS(new Vector3(0f, 1.58f, -0.80f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            b.Cylinder(Vector3.zero, 0.26f, 0.26f, 0.06f, 8, trimGold);
            b.ResetTransform();

            // 4. Cargo crates & oak barrels lashed on main deck
            b.Box(new Vector3(-0.48f, 0.94f, -0.35f), new Vector3(0.38f, 0.34f, 0.38f), crate);
            b.Cylinder(new Vector3(0.50f, 0.78f, -0.32f), 0.16f, 0.17f, 0.36f, 8, hullDark);
            b.Cylinder(new Vector3(0.50f, 0.78f, 0.88f), 0.15f, 0.16f, 0.34f, 8, hull);

            // 5. Angled bowsprit + triangular jib sail + anchor
            b.Beam(new Vector3(0f, 0.96f, 1.92f), new Vector3(0f, 1.70f, 3.45f), 0.07f, 6, mast);
            Vector3 jibInside = new Vector3(0f, 1.8f, 2.0f);
            b.Tri(new Vector3(0f, 1.66f, 3.35f), new Vector3(0f, 1.16f, 1.58f), new Vector3(0f, 3.05f, 1.40f), sail, jibInside);
            b.Beam(new Vector3(0.68f, 0.88f, 1.65f), new Vector3(0.68f, 0.42f, 1.65f), 0.035f, 4, iron);
            b.Box(new Vector3(0.68f, 0.46f, 1.65f), new Vector3(0.06f, 0.08f, 0.28f), iron);

            // 6. Main mast (center) with crow's nest, two yardarms, billowing curved main sail & crimson stripe
            b.Beam(new Vector3(0f, 0.76f, 0.10f), new Vector3(0f, 4.55f, 0.10f), 0.10f, 8, mast);
            b.Cylinder(new Vector3(0f, 3.52f, 0.10f), 0.25f, 0.32f, 0.30f, 8, hullDark, mast);
            b.Beam(new Vector3(-1.48f, 3.22f, 0.22f), new Vector3(1.48f, 3.22f, 0.22f), 0.06f, 6, mast);
            b.Beam(new Vector3(-1.06f, 4.08f, 0.20f), new Vector3(1.06f, 4.08f, 0.20f), 0.048f, 6, mast);
            b.Box(new Vector3(0f, 2.86f, 0.36f), new Vector3(2.65f, 0.64f, 0.07f), sail);
            b.Box(new Vector3(0f, 2.26f, 0.52f), new Vector3(2.72f, 0.64f, 0.07f), sailStripe);
            b.Box(new Vector3(0f, 1.68f, 0.36f), new Vector3(2.55f, 0.60f, 0.07f), sail);
            b.Box(new Vector3(0f, 3.66f, 0.34f), new Vector3(1.88f, 0.70f, 0.06f), sail);
            b.Box(new Vector3(0.48f, 4.42f, 0.10f), new Vector3(0.92f, 0.26f, 0.04f), flag);

            // 7. Foremast with smaller square sail
            b.Beam(new Vector3(0f, 0.96f, 1.40f), new Vector3(0f, 3.42f, 1.40f), 0.075f, 6, mast);
            b.Beam(new Vector3(-0.96f, 2.80f, 1.50f), new Vector3(0.96f, 2.80f, 1.50f), 0.048f, 5, mast);
            b.Box(new Vector3(0f, 2.18f, 1.64f), new Vector3(1.74f, 1.15f, 0.06f), sail);

            // 8. Standing rigging ropes (shrouds & stays)
            for (int side = -1; side <= 1; side += 2)
            {
                b.Beam(new Vector3(side * 0.86f, 1.04f, -0.05f), new Vector3(side * 0.12f, 3.52f, 0.10f), 0.022f, 4, rope);
                b.Beam(new Vector3(side * 0.82f, 1.04f, 0.28f), new Vector3(side * 0.12f, 3.52f, 0.10f), 0.022f, 4, rope);
                b.Beam(new Vector3(side * 0.62f, 1.06f, 1.38f), new Vector3(side * 0.08f, 2.90f, 1.40f), 0.020f, 4, rope);
            }
            b.Beam(new Vector3(0f, 4.22f, 0.10f), new Vector3(0f, 3.20f, 1.40f), 0.022f, 4, rope);
            b.Beam(new Vector3(0f, 3.52f, 0.10f), new Vector3(0f, 1.34f, -1.68f), 0.022f, 4, rope);

            _ship48 = b.Build("Ship48");
            return _ship48;
        }

        // ------------------------------------------------------------------ Stage 53: Era-Evolving Workshops (L2, L3, L4)
        static readonly AssetMesh[] _workshopEra53 = new AssetMesh[5];

        public static AssetMesh WorkshopEra53(int level)
        {
            int lv = Mathf.Clamp(level, 2, 4);
            if (_workshopEra53[lv] != null && _workshopEra53[lv].Mesh != null) return _workshopEra53[lv];
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(new Color(0.64f, 0.61f, 0.57f));
            int stoneDark = b.Col(new Color(0.45f, 0.43f, 0.40f));
            int brick = b.Col(new Color(0.66f, 0.28f, 0.20f));
            int brickDark = b.Col(new Color(0.50f, 0.21f, 0.15f));
            int roofTile = b.Col(new Color(0.56f, 0.24f, 0.16f));
            int slate = b.Col(new Color(0.24f, 0.27f, 0.32f));
            int steel = b.Col(new Color(0.32f, 0.38f, 0.46f), 0.55f);
            int concrete = b.Col(new Color(0.84f, 0.85f, 0.87f));
            int glass = b.Col(new Color(0.48f, 0.74f, 0.92f), 0.75f, 0.15f);
            int glow = b.Col(new Color(1.0f, 0.84f, 0.48f), 0.2f, 1.4f);
            int door = b.Col(new Color(0.38f, 0.24f, 0.14f));

            if (lv == 2)
            {
                // Stage 73 (report 174329): Level 2 Stone Guild Workshop (Кам'яна майстерня) — fully stone-clad with dressed ashlar blocks, stone quoins, stone plinth & stone chimney!
                int stoneLight = b.Col(new Color(0.73f, 0.70f, 0.65f));
                b.Box(new Vector3(0f, -0.10f, 0f), new Vector3(4.9f, 0.55f, 4.1f), stoneDark, stone);
                b.Box(new Vector3(0f, 1.35f, 0f), new Vector3(4.3f, 2.4f, 3.4f), stone, stoneDark);
                // Dressed cut-stone corner quoins (alternating wide/narrow ashlar courses)
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        for (int r = 0; r < 6; r++)
                        {
                            float qy = 0.36f + r * 0.40f;
                            bool wide = (r & 1) == 0;
                            b.Box(new Vector3(sx * 2.13f, qy, sz * 1.68f),
                                new Vector3(wide ? 0.38f : 0.26f, 0.34f, wide ? 0.26f : 0.38f),
                                wide ? stoneDark : stoneLight);
                        }
                // Horizontal relief ashlar stone courses around all 4 walls
                for (int r = 0; r < 5; r++)
                {
                    float by = 0.42f + r * 0.46f;
                    int cCol = (r & 1) == 0 ? stoneLight : stoneDark;
                    for (int k = -2; k <= 2; k++)
                    {
                        float ox = k * 0.78f + ((r & 1) == 0 ? 0.16f : -0.16f);
                        if (Mathf.Abs(ox) > 1.75f) continue;
                        b.Box(new Vector3(ox, by, -1.72f), new Vector3(0.64f, 0.34f, 0.08f), cCol);
                        if (by > 1.9f || Mathf.Abs(ox) > 0.72f)
                            b.Box(new Vector3(ox, by, 1.72f), new Vector3(0.64f, 0.34f, 0.08f), cCol);
                    }
                    for (int k = -1; k <= 1; k++)
                    {
                        float oz = k * 0.92f + ((r & 1) == 0 ? 0.14f : -0.14f);
                        b.Box(new Vector3(-2.17f, by, oz), new Vector3(0.08f, 0.34f, 0.74f), cCol);
                        b.Box(new Vector3(2.17f, by, oz), new Vector3(0.08f, 0.34f, 0.74f), cCol);
                    }
                }
                // Stone cornice band under eaves
                b.Box(new Vector3(0f, 2.52f, 0f), new Vector3(4.52f, 0.14f, 3.62f), stoneDark);
                Vector3 inside = new Vector3(0f, 2.8f, 0f);
                b.Quad(new Vector3(-2.48f, 2.55f, -1.96f), new Vector3(2.48f, 2.55f, -1.96f), new Vector3(2.48f, 3.85f, 0f), new Vector3(-2.48f, 3.85f, 0f), roofTile, inside);
                b.Quad(new Vector3(-2.48f, 2.55f, 1.96f), new Vector3(2.48f, 2.55f, 1.96f), new Vector3(2.48f, 3.85f, 0f), new Vector3(-2.48f, 3.85f, 0f), brickDark, inside);
                b.Tri(new Vector3(-2.15f, 2.55f, -1.70f), new Vector3(-2.15f, 2.55f, 1.70f), new Vector3(-2.15f, 3.80f, 0f), stone, inside);
                b.Tri(new Vector3(2.15f, 2.55f, -1.70f), new Vector3(2.15f, 2.55f, 1.70f), new Vector3(2.15f, 3.80f, 0f), stone, inside);
                // Cut-stone chimney with stone cap
                b.Box(new Vector3(1.35f, 3.45f, -0.75f), new Vector3(0.62f, 2.10f, 0.62f), stoneDark, stone);
                b.Box(new Vector3(1.35f, 4.54f, -0.75f), new Vector3(0.76f, 0.14f, 0.76f), stoneLight);
                // Stone-framed doorway + doorstep + stone-framed windows
                b.Box(new Vector3(0f, 0.10f, 1.92f), new Vector3(1.42f, 0.20f, 0.44f), stoneDark);
                b.Box(new Vector3(0f, 1.02f, 1.73f), new Vector3(1.24f, 1.72f, 0.14f), stoneDark);
                b.Box(new Vector3(0f, 0.96f, 1.77f), new Vector3(1.02f, 1.54f, 0.10f), door);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    b.Box(new Vector3(sx * 1.28f, 1.45f, 1.73f), new Vector3(0.84f, 0.86f, 0.12f), stoneDark);
                    b.Box(new Vector3(sx * 1.28f, 1.45f, 1.77f), new Vector3(0.66f, 0.68f, 0.08f), glow);
                    b.Box(new Vector3(sx * 1.28f, 1.02f, 1.80f), new Vector3(0.92f, 0.10f, 0.16f), stoneLight);
                }
            }
            else if (lv == 3)
            {
                // Stage 88 R2: 19th-Century Brick Industrial Manufactory with Square Brick Clock Tower, Dark Slate Roof & Tall Smokestack
                int brass = b.Col(new Color(0.84f, 0.64f, 0.24f), 0.65f);
                int iron = b.Col(new Color(0.18f, 0.20f, 0.24f), 0.58f);
                int woodCrate = b.Col(new Color(0.58f, 0.40f, 0.22f));
                int soot = b.Col(new Color(0.13f, 0.13f, 0.15f));
                int cream = b.Col(new Color(0.88f, 0.84f, 0.76f));
                int clockFace = b.Col(new Color(0.96f, 0.94f, 0.86f), 0.2f, 0.5f);

                b.Box(new Vector3(0f, -0.10f, 0f), new Vector3(6.0f, 0.50f, 4.8f), stoneDark, stone);
                // Main red-brick factory hall with cut-stone plinth & limestone cornice
                b.Box(new Vector3(0.35f, 1.75f, -0.05f), new Vector3(4.5f, 3.15f, 3.6f), brick, brickDark);
                b.Box(new Vector3(0.35f, 0.40f, -0.05f), new Vector3(4.65f, 0.48f, 3.74f), stoneDark, stone);
                b.Box(new Vector3(0.35f, 3.35f, -0.05f), new Vector3(4.74f, 0.20f, 3.84f), cream, slate);
                // Classic dark-slate pitched roof (clean, dignified, zero bright white spikes!)
                AddGableRoof(b, 4.95f, 4.05f, 3.44f, 4.78f, slate, iron, brickDark, 0.35f, -0.05f);

                // Square Victorian brick clock tower on front-left corner (iconic factory silhouette!)
                b.Box(new Vector3(-1.85f, 2.75f, 0.85f), new Vector3(1.65f, 5.15f, 1.65f), brickDark, stone);
                b.Box(new Vector3(-1.85f, 5.38f, 0.85f), new Vector3(1.82f, 0.20f, 1.82f), cream);
                // Pyramidal slate tower spire + brass finial
                Vector3 ctIn = new Vector3(-1.85f, 5.7f, 0.85f);
                b.Tri(new Vector3(-2.78f, 5.48f, -0.08f), new Vector3(-0.92f, 5.48f, -0.08f), new Vector3(-1.85f, 6.95f, 0.85f), slate, ctIn);
                b.Tri(new Vector3(-0.92f, 5.48f, -0.08f), new Vector3(-0.92f, 5.48f, 1.78f), new Vector3(-1.85f, 6.95f, 0.85f), iron, ctIn);
                b.Tri(new Vector3(-0.92f, 5.48f, 1.78f), new Vector3(-2.78f, 5.48f, 1.78f), new Vector3(-1.85f, 6.95f, 0.85f), slate, ctIn);
                b.Tri(new Vector3(-2.78f, 5.48f, 1.78f), new Vector3(-2.78f, 5.48f, -0.08f), new Vector3(-1.85f, 6.95f, 0.85f), iron, ctIn);
                b.Cylinder(new Vector3(-1.85f, 6.95f, 0.85f), 0.05f, 0.02f, 0.65f, 6, brass);
                // Illuminated factory clock faces on front & left of clock tower
                b.SetTRS(new Vector3(-1.85f, 4.45f, 1.70f), Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                b.Cylinder(new Vector3(0f, -0.03f, 0f), 0.46f, 0.46f, 0.06f, 12, brass);
                b.Cylinder(new Vector3(0f, -0.01f, 0f), 0.38f, 0.38f, 0.06f, 12, clockFace);
                b.ResetTransform();
                b.SetTRS(new Vector3(-2.70f, 4.45f, 0.85f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                b.Cylinder(new Vector3(0f, -0.03f, 0f), 0.46f, 0.46f, 0.06f, 12, brass);
                b.Cylinder(new Vector3(0f, -0.01f, 0f), 0.38f, 0.38f, 0.06f, 12, clockFace);
                b.ResetTransform();

                // Tall banded brick smokestack chimney rising cleanly from the CENTER of the manufactory roof!
                b.Cylinder(new Vector3(0.35f, 3.85f, -0.35f), 0.46f, 0.28f, 3.65f, 8, brick, soot);
                for (int r = 0; r < 3; r++)
                    b.Cylinder(new Vector3(0.35f, 4.65f + r * 0.95f, -0.35f), 0.42f - r * 0.05f, 0.42f - r * 0.05f, 0.10f, 8, iron);
                b.Cylinder(new Vector3(0.35f, 7.45f, -0.35f), 0.35f, 0.37f, 0.24f, 8, soot);

                // Heavy arched wooden factory doors + neat canopy STRICTLY above door (zero window overlap!)
                b.Box(new Vector3(0.45f, 1.18f, 1.78f), new Vector3(1.36f, 1.92f, 0.14f), cream);
                b.Box(new Vector3(0.45f, 1.14f, 1.84f), new Vector3(1.12f, 1.72f, 0.08f), door);
                b.Box(new Vector3(0.45f, 2.26f, 2.04f), new Vector3(1.52f, 0.10f, 0.56f), slate);
                foreach (float wx in new[] { -0.58f, 1.68f })
                {
                    b.Box(new Vector3(wx, 1.95f, 1.78f), new Vector3(0.72f, 1.42f, 0.10f), iron);
                    b.Box(new Vector3(wx, 1.95f, 1.82f), new Vector3(0.56f, 1.26f, 0.05f), glow);
                    b.Box(new Vector3(wx, 1.95f, -1.88f), new Vector3(0.82f, 1.42f, 0.10f), iron);
                    b.Box(new Vector3(wx, 1.95f, -1.92f), new Vector3(0.66f, 1.26f, 0.05f), glow);
                }
                for (int wz = -1; wz <= 1; wz += 2)
                {
                    b.Box(new Vector3(2.62f, 1.95f, -0.05f + wz * 0.78f), new Vector3(0.10f, 1.42f, 0.78f), iron);
                    b.Box(new Vector3(2.66f, 1.95f, -0.05f + wz * 0.78f), new Vector3(0.05f, 1.26f, 0.62f), glow);
                }
                b.Box(new Vector3(1.95f, 0.48f, 2.05f), new Vector3(0.56f, 0.54f, 0.52f), woodCrate);
            }
            else
            {
                // Stage 88 R4: Clean, solid, perfectly aligned 2-story Modern Tech Center (no overhanging broken planters!)
                int cream = b.Col(new Color(0.94f, 0.92f, 0.88f));
                int charcoal = b.Col(new Color(0.22f, 0.25f, 0.30f));
                int cedar = b.Col(new Color(0.72f, 0.48f, 0.24f));
                int darkWin = b.Col(new Color(0.20f, 0.30f, 0.40f), 0.72f);

                b.Box(new Vector3(0f, -0.10f, 0f), new Vector3(6.2f, 0.44f, 4.8f), stoneDark, cream);
                // Clean aligned 2-story building with crisp charcoal floor & roof bands
                b.Box(new Vector3(0f, 1.12f, 0f), new Vector3(5.5f, 1.95f, 3.9f), cream);
                b.Box(new Vector3(0f, 2.15f, 0f), new Vector3(5.68f, 0.18f, 4.08f), charcoal);
                b.Box(new Vector3(0f, 3.12f, 0f), new Vector3(5.15f, 1.76f, 3.55f), cream);
                b.Box(new Vector3(0f, 4.06f, 0f), new Vector3(5.38f, 0.20f, 3.78f), charcoal);
                // Warm cedar-wood entrance canopy & glass lobby on front center
                b.Box(new Vector3(0f, 0.96f, 1.98f), new Vector3(1.85f, 1.62f, 0.08f), darkWin);
                b.Box(new Vector3(0f, 0.96f, 2.01f), new Vector3(1.55f, 1.38f, 0.04f), glow);
                b.Box(new Vector3(0f, 1.88f, 2.26f), new Vector3(2.25f, 0.14f, 0.64f), cedar);
                // Clean aligned windows on all 4 facades (ground + 2nd floor)
                foreach (float wx in new[] { -1.85f, 1.85f })
                {
                    b.Box(new Vector3(wx, 1.12f, 1.98f), new Vector3(1.12f, 1.02f, 0.08f), charcoal);
                    b.Box(new Vector3(wx, 1.12f, 2.01f), new Vector3(0.96f, 0.86f, 0.05f), darkWin);
                    b.Box(new Vector3(wx, 1.12f, -1.98f), new Vector3(1.12f, 1.02f, 0.08f), charcoal);
                    b.Box(new Vector3(wx, 1.12f, -2.01f), new Vector3(0.96f, 0.86f, 0.05f), darkWin);
                }
                for (int wx = -1; wx <= 1; wx++)
                {
                    b.Box(new Vector3(wx * 1.50f, 3.12f, 1.80f), new Vector3(1.06f, 0.98f, 0.08f), charcoal);
                    b.Box(new Vector3(wx * 1.50f, 3.12f, 1.83f), new Vector3(0.90f, 0.82f, 0.05f), glow);
                    b.Box(new Vector3(wx * 1.50f, 3.12f, -1.80f), new Vector3(1.06f, 0.98f, 0.08f), charcoal);
                    b.Box(new Vector3(wx * 1.50f, 3.12f, -1.83f), new Vector3(0.90f, 0.82f, 0.05f), darkWin);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    b.Box(new Vector3(side * 2.78f, 1.12f, 0f), new Vector3(0.08f, 1.02f, 2.45f), charcoal);
                    b.Box(new Vector3(side * 2.81f, 1.12f, 0f), new Vector3(0.05f, 0.86f, 2.28f), darkWin);
                    b.Box(new Vector3(side * 2.60f, 3.12f, 0f), new Vector3(0.08f, 0.98f, 2.15f), charcoal);
                    b.Box(new Vector3(side * 2.63f, 3.12f, 0f), new Vector3(0.05f, 0.82f, 1.98f), darkWin);
                }
            }

            _workshopEra53[lv] = b.Build("WorkshopEra53_L" + lv);
            return _workshopEra53[lv];
        }

        static AssetMesh _greenhouse68;

        /// <summary>Stage 88 R2: Clean Classic Gabled Glass Greenhouse (single crisp glass pitched roof — NO extra roof-on-roof — with wrought-iron arches, stone dwarf wall & lush front flowerbeds).</summary>
        public static AssetMesh Greenhouse68()
        {
            if (_greenhouse68 != null && _greenhouse68.Mesh != null) return _greenhouse68;
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(new Color(0.62f, 0.59f, 0.54f), 0.14f);
            int stoneDark = b.Col(new Color(0.45f, 0.43f, 0.39f), 0.12f);
            int iron = b.Col(new Color(0.18f, 0.25f, 0.24f), 0.55f);
            int glass = b.Col(new Color(0.74f, 0.90f, 0.94f), 0.85f, 0.10f);
            int cropA = b.Col(new Color(0.22f, 0.64f, 0.20f), 0.12f);
            int cropB = b.Col(new Color(0.36f, 0.76f, 0.26f), 0.14f);
            int tomato = b.Col(new Color(0.90f, 0.22f, 0.16f));
            int door = b.Col(new Color(0.36f, 0.24f, 0.14f), 0.15f);

            // Stone dwarf-wall foundation with stone coping ledge
            b.Box(new Vector3(0f, 0.26f, 0f), new Vector3(4.85f, 0.64f, 3.65f), stoneDark, stone);
            b.Box(new Vector3(0f, 0.60f, 0f), new Vector3(4.98f, 0.10f, 3.78f), stone);

            // Glass side walls + single clean pitched gable glass roof (NO second roof on top!)
            b.Box(new Vector3(0f, 1.34f, 1.66f), new Vector3(4.45f, 1.38f, 0.07f), glass);
            b.Box(new Vector3(0f, 1.34f, -1.66f), new Vector3(4.45f, 1.38f, 0.07f), glass);
            b.Box(new Vector3(-2.24f, 1.34f, 0f), new Vector3(0.07f, 1.38f, 3.30f), glass);
            b.Box(new Vector3(2.24f, 1.34f, 0f), new Vector3(0.07f, 1.38f, 3.30f), glass);

            Vector3 ghIn = new Vector3(0f, 2.2f, 0f);
            b.Quad(new Vector3(-2.34f, 2.04f, -1.74f), new Vector3(2.34f, 2.04f, -1.74f), new Vector3(2.34f, 3.24f, 0f), new Vector3(-2.34f, 3.24f, 0f), glass, ghIn);
            b.Quad(new Vector3(-2.34f, 2.04f, 1.74f), new Vector3(2.34f, 2.04f, 1.74f), new Vector3(2.34f, 3.24f, 0f), new Vector3(-2.34f, 3.24f, 0f), glass, ghIn);
            b.Tri(new Vector3(-2.24f, 2.04f, -1.66f), new Vector3(-2.24f, 2.04f, 1.66f), new Vector3(-2.24f, 3.20f, 0f), glass, ghIn);
            b.Tri(new Vector3(2.24f, 2.04f, -1.66f), new Vector3(2.24f, 2.04f, 1.66f), new Vector3(2.24f, 3.20f, 0f), glass, ghIn);

            // Single sleek iron ridge crest & structural glazing ribs
            b.Box(new Vector3(0f, 3.26f, 0f), new Vector3(4.74f, 0.10f, 0.12f), iron);
            b.Box(new Vector3(0f, 2.04f, 1.70f), new Vector3(4.65f, 0.10f, 0.10f), iron);
            b.Box(new Vector3(0f, 2.04f, -1.70f), new Vector3(4.65f, 0.10f, 0.10f), iron);
            b.Box(new Vector3(-2.28f, 2.04f, 0f), new Vector3(0.10f, 0.10f, 3.46f), iron);
            b.Box(new Vector3(2.28f, 2.04f, 0f), new Vector3(0.10f, 0.10f, 3.46f), iron);
            for (int r = -2; r <= 2; r++)
            {
                float rx = r * 1.12f;
                b.Box(new Vector3(rx, 1.34f, 1.70f), new Vector3(0.09f, 1.44f, 0.10f), iron);
                b.Box(new Vector3(rx, 1.34f, -1.70f), new Vector3(0.09f, 1.44f, 0.10f), iron);
                b.Beam(new Vector3(rx, 2.04f, 1.70f), new Vector3(rx, 3.24f, 0f), 0.055f, 5, iron);
                b.Beam(new Vector3(rx, 2.04f, -1.70f), new Vector3(rx, 3.24f, 0f), 0.055f, 5, iron);
            }
            // Front wooden double door & lush outdoor stone planter beds with greenery & tomatoes
            b.Box(new Vector3(0f, 1.18f, 1.72f), new Vector3(1.12f, 1.74f, 0.10f), iron);
            b.Box(new Vector3(0f, 1.14f, 1.76f), new Vector3(0.92f, 1.60f, 0.06f), door);
            b.Box(new Vector3(0f, 1.38f, 1.80f), new Vector3(0.64f, 0.68f, 0.04f), glass);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                b.Box(new Vector3(sx * 1.42f, 0.36f, 2.02f), new Vector3(1.15f, 0.32f, 0.52f), stone);
                b.Ellipsoid(new Vector3(sx * 1.25f, 0.64f, 2.02f), new Vector3(0.32f, 0.22f, 0.22f), 2, 6, cropA);
                b.Ellipsoid(new Vector3(sx * 1.65f, 0.62f, 2.02f), new Vector3(0.28f, 0.20f, 0.22f), 2, 6, cropB);
                b.Ellipsoid(new Vector3(sx * 1.30f, 0.78f, 2.05f), new Vector3(0.08f, 0.08f, 0.08f), 2, 5, tomato);
            }
            _greenhouse68 = b.Build("Greenhouse68");
            return _greenhouse68;
        }

        static AssetMesh _copperMine69, _ironMine69, _goldSilverMine69, _mint69;

        static AssetMesh BuildMetalMine69(string name, Color oreMain, Color oreBright)
        {
            var b = new MeshBuilder { TwoSided = true };
            int rock = b.Col(new Color(0.45f, 0.43f, 0.41f));
            int rockDark = b.Col(new Color(0.31f, 0.30f, 0.30f));
            int rockLight = b.Col(new Color(0.57f, 0.54f, 0.50f));
            int grass = b.Col(new Color(0.32f, 0.49f, 0.24f));
            int tunnel = b.Col(new Color(0.05f, 0.05f, 0.07f));
            int wood = b.Col(new Color(0.48f, 0.31f, 0.16f));
            int woodDark = b.Col(new Color(0.30f, 0.19f, 0.10f));
            int rail = b.Col(new Color(0.36f, 0.38f, 0.42f), 0.65f);
            int lantern = b.Col(new Color(1.0f, 0.82f, 0.34f), 0.2f, 2.2f);
            int oreA = b.Col(oreMain, 0.68f);
            int oreB = b.Col(oreBright, 0.82f, 0.15f);
            int h = Mathf.Abs(name.GetHashCode()) & 0x3FF;

            // Natural low grassy/rocky hillside mound (smooth dome-shaped hill with stone cut face — NOT stalagmites, NOT Minecraft cubes!)
            b.Cylinder(new Vector3(0f, -0.06f, 0.15f), 3.05f, 2.85f, 0.22f, 12, rockDark, rock);
            b.Ellipsoid(new Vector3(0f, 0.55f, -1.05f), new Vector3(2.65f, 1.95f, 2.05f), 5, 12, rock);
            b.Ellipsoid(new Vector3(0f, 1.55f, -1.15f), new Vector3(2.35f, 1.15f, 1.75f), 4, 12, grass);
            b.Ellipsoid(new Vector3(-1.55f, 0.35f, -0.25f), new Vector3(1.15f, 1.05f, 1.15f), 4, 10, rockDark);
            b.Ellipsoid(new Vector3(1.55f, 0.35f, -0.25f), new Vector3(1.15f, 1.05f, 1.15f), 4, 10, rockDark);

            // Deep dark mine cave adit + heavy timber A-frame shoring portal + glowing miner's lantern!
            b.Box(new Vector3(0f, 1.02f, 0.05f), new Vector3(1.62f, 1.82f, 0.85f), tunnel);
            for (int depth = 0; depth < 2; depth++)
            {
                float z = 0.58f - depth * 0.42f;
                b.Beam(new Vector3(-0.88f, 0.10f, z), new Vector3(-0.76f, 2.02f, z), 0.10f, 5, woodDark);
                b.Beam(new Vector3(0.88f, 0.10f, z), new Vector3(0.76f, 2.02f, z), 0.10f, 5, woodDark);
                b.Box(new Vector3(0f, 2.02f, z), new Vector3(1.92f, 0.22f, 0.22f), wood);
            }
            b.Box(new Vector3(0f, 2.16f, 0.35f), new Vector3(1.84f, 0.08f, 0.68f), woodDark);
            b.Beam(new Vector3(0f, 1.96f, 0.60f), new Vector3(0f, 1.72f, 0.60f), 0.025f, 4, rail);
            b.Box(new Vector3(0f, 1.62f, 0.60f), new Vector3(0.18f, 0.22f, 0.18f), lantern);

            // Steel minecart rails with wooden sleepers coming straight out to +Z
            b.Box(new Vector3(-0.34f, 0.13f, 1.25f), new Vector3(0.06f, 0.05f, 2.45f), rail);
            b.Box(new Vector3(0.34f, 0.13f, 1.25f), new Vector3(0.06f, 0.05f, 2.45f), rail);
            for (int t = 0; t < 6; t++)
                b.Box(new Vector3(0f, 0.10f, 0.25f + t * 0.42f), new Vector3(0.98f, 0.05f, 0.10f), woodDark);

            // Detailed wheeled iron-banded ore minecart overflowing with gleaming ore
            b.Box(new Vector3(0f, 0.54f, 1.65f), new Vector3(0.86f, 0.48f, 0.92f), rail);
            b.Box(new Vector3(0f, 0.56f, 1.65f), new Vector3(0.76f, 0.42f, 0.82f), wood);
            for (int wx = -1; wx <= 1; wx += 2)
                for (int wz = -1; wz <= 1; wz += 2)
                {
                    b.SetTRS(new Vector3(wx * 0.36f, 0.24f, 1.65f + wz * 0.28f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                    b.Cylinder(new Vector3(0f, -0.04f, 0f), 0.14f, 0.14f, 0.08f, 8, rail);
                    b.ResetTransform();
                }
            b.Box(new Vector3(0f, 0.82f, 1.65f), new Vector3(0.70f, 0.24f, 0.72f), oreA);
            b.Octa(new Vector3(-0.14f, 0.98f, 1.56f), 0.16f, oreB);
            b.Octa(new Vector3(0.16f, 0.96f, 1.74f), 0.14f, oreB);

            // Gleaming ore crystal veins embedded naturally in the rock slopes & ore pile on right
            b.Octa(new Vector3(1.42f, 0.38f, 1.48f), 0.34f, oreA);
            b.Octa(new Vector3(1.66f, 0.48f, 1.32f), 0.22f, oreB);
            b.Octa(new Vector3(-1.45f, 0.42f, 1.35f), 0.28f, oreA);
            b.Octa(new Vector3(-1.55f, 1.48f, 0.12f), 0.24f, oreB);
            b.Octa(new Vector3(1.52f, 1.42f, 0.18f), 0.22f, oreA);
            b.Octa(new Vector3(-0.55f, 2.75f, -0.82f), 0.24f, oreB);

            return b.Build(name);
        }

        static AssetMesh _spaceport88, _spaceportRocket90;

        /// <summary>Stage 88 / 90: Sleek Heavy-Lift Orbital Spaceport pad, red umbilical tower, cryogenic fuel spheres &amp; mission control bunker (rocket spawned separately so pad is empty during launch!).</summary>
        public static AssetMesh Spaceport88()
        {
            if (_spaceport88 != null && _spaceport88.Mesh != null) return _spaceport88;
            var b = new MeshBuilder { TwoSided = true };
            int pad = b.Col(new Color(0.46f, 0.48f, 0.52f));
            int padDark = b.Col(new Color(0.24f, 0.26f, 0.30f));
            int trench = b.Col(new Color(0.11f, 0.12f, 0.14f));
            int white = b.Col(new Color(0.95f, 0.96f, 0.98f), 0.35f);
            int red = b.Col(new Color(0.84f, 0.20f, 0.16f), 0.25f);
            int steel = b.Col(new Color(0.58f, 0.62f, 0.68f), 0.65f);
            int glass = b.Col(new Color(0.32f, 0.72f, 0.96f), 0.85f, 0.45f);
            int hazard = b.Col(new Color(0.96f, 0.76f, 0.16f));

            // Heavy concrete launchpad apron with yellow hazard perimeter & recessed flame trench
            b.Box(new Vector3(0f, -0.08f, 0f), new Vector3(8.2f, 0.44f, 8.2f), padDark, pad);
            b.Box(new Vector3(0f, 0.18f, 0f), new Vector3(3.8f, 0.22f, 3.8f), padDark);
            b.Box(new Vector3(0f, 0.24f, 0f), new Vector3(2.4f, 0.18f, 2.4f), trench);
            // Yellow launch-zone markings
            b.Box(new Vector3(0f, 0.16f, 2.25f), new Vector3(4.2f, 0.04f, 0.16f), hazard);
            b.Box(new Vector3(0f, 0.16f, -2.25f), new Vector3(4.2f, 0.04f, 0.16f), hazard);

            // ---- TALL RED-AND-WHITE LATTICE UMBILICAL LAUNCH TOWER (left side X=-2.25) ----
            float tx = -2.25f, tz = -0.35f;
            b.Box(new Vector3(tx, 0.35f, tz), new Vector3(1.25f, 0.52f, 1.25f), padDark);
            for (int c = 0; c < 4; c++)
            {
                float cx = tx + ((c & 1) == 0 ? -0.46f : 0.46f);
                float cz = tz + ((c < 2) ? -0.46f : 0.46f);
                b.Beam(new Vector3(cx, 0.55f, cz), new Vector3(cx, 8.95f, cz), 0.065f, 5, red);
            }
            for (int lv = 0; lv < 7; lv++)
            {
                float ly = 1.45f + lv * 1.15f;
                int col = (lv % 2 == 0) ? red : white;
                b.Box(new Vector3(tx, ly, tz), new Vector3(1.02f, 0.10f, 1.02f), col);
                b.Beam(new Vector3(tx - 0.46f, ly - 1.10f, tz + 0.46f), new Vector3(tx + 0.46f, ly, tz + 0.46f), 0.035f, 4, col);
                b.Beam(new Vector3(tx - 0.46f, ly - 1.10f, tz - 0.46f), new Vector3(tx + 0.46f, ly, tz - 0.46f), 0.035f, 4, col);
            }
            // Twin swing umbilical arms reaching toward the rocket + lightning rod
            b.Box(new Vector3(-1.28f, 5.25f, -0.15f), new Vector3(1.55f, 0.22f, 0.32f), white);
            b.Box(new Vector3(-1.32f, 7.55f, -0.15f), new Vector3(1.48f, 0.26f, 0.38f), red);
            b.Cylinder(new Vector3(tx, 8.95f, tz), 0.06f, 0.015f, 1.35f, 6, steel);

            // ---- CRYOGENIC FUEL SPHERES (right rear) ----
            for (int s = 0; s < 2; s++)
            {
                Vector3 sp = new Vector3(2.55f, 1.18f, -1.65f + s * 1.65f);
                b.Ellipsoid(sp, new Vector3(0.76f, 0.76f, 0.76f), 6, 12, white);
                b.Cylinder(sp + Vector3.down * 1.02f, 0.12f, 0.12f, 0.55f, 6, steel);
                b.Beam(sp + new Vector3(-0.65f, -0.35f, 0f), new Vector3(0.85f, 0.45f, sp.z * 0.4f), 0.07f, 6, steel);
            }

            // ---- MISSION CONTROL BUNKER & RADAR DISH (front-right) ----
            b.Box(new Vector3(2.35f, 0.92f, 2.35f), new Vector3(2.35f, 1.45f, 1.65f), white, padDark);
            b.Box(new Vector3(2.35f, 1.18f, 3.20f), new Vector3(1.85f, 0.56f, 0.08f), glass);
            b.Cylinder(new Vector3(2.85f, 1.65f, 2.15f), 0.12f, 0.10f, 0.65f, 8, steel);
            b.SetTRS(new Vector3(2.85f, 2.42f, 2.15f), Quaternion.Euler(-32f, 25f, 0f), Vector3.one);
            b.Cylinder(Vector3.zero, 0.52f, 0.10f, 0.22f, 12, white);
            b.Cylinder(new Vector3(0f, 0.22f, 0f), 0.03f, 0.02f, 0.42f, 5, red);
            b.ResetTransform();

            _spaceport88 = b.Build("Spaceport88");
            return _spaceport88;
        }

        /// <summary>Stage 90 (report_20261210_105424): Standalone rocket sitting on the Spaceport pad (hidden while a rocket is in flight!).</summary>
        public static AssetMesh SpaceportRocket90()
        {
            if (_spaceportRocket90 != null && _spaceportRocket90.Mesh != null) return _spaceportRocket90;
            var b = new MeshBuilder { TwoSided = true };
            int white = b.Col(new Color(0.95f, 0.96f, 0.98f), 0.35f);
            int graphite = b.Col(new Color(0.16f, 0.18f, 0.22f), 0.45f);
            int red = b.Col(new Color(0.84f, 0.20f, 0.16f), 0.25f);
            int steel = b.Col(new Color(0.58f, 0.62f, 0.68f), 0.65f);
            int gold = b.Col(new Color(0.94f, 0.74f, 0.22f), 0.65f);
            int engineGlow = b.Col(new Color(0.42f, 0.78f, 1.0f), 0.2f, 1.8f);

            for (int e = 0; e < 4; e++)
            {
                float a = e * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 ep = new Vector3(Mathf.Cos(a) * 0.34f, 0.45f, Mathf.Sin(a) * 0.34f);
                b.Cylinder(ep, 0.22f, 0.14f, 0.46f, 10, graphite);
                b.Cylinder(ep + Vector3.down * 0.02f, 0.16f, 0.10f, 0.08f, 10, engineGlow);
            }
            b.Cylinder(new Vector3(0f, 0.88f, 0f), 0.72f, 0.70f, 4.10f, 16, white);
            b.Cylinder(new Vector3(0f, 0.88f, 0f), 0.75f, 0.75f, 0.48f, 16, graphite);
            for (int f = 0; f < 4; f++)
            {
                float a = f * 90f;
                b.SetTRS(Vector3.zero, Quaternion.Euler(0f, a, 0f), Vector3.one);
                b.Beam(new Vector3(0.68f, 2.55f, 0f), new Vector3(1.38f, 0.32f, 0f), 0.11f, 6, graphite);
                b.Box(new Vector3(1.42f, 0.28f, 0f), new Vector3(0.32f, 0.10f, 0.28f), steel);
                b.Cylinder(new Vector3(0.95f, 0.92f, 0f), 0.24f, 0.24f, 2.85f, 10, white);
                b.Cylinder(new Vector3(0.95f, 3.77f, 0f), 0.24f, 0.02f, 0.58f, 10, red);
                b.ResetTransform();
            }
            b.Cylinder(new Vector3(0f, 4.98f, 0f), 0.72f, 0.66f, 0.65f, 16, graphite);
            b.Cylinder(new Vector3(0f, 5.63f, 0f), 0.66f, 0.64f, 2.05f, 16, white);
            b.Cylinder(new Vector3(0f, 6.45f, 0f), 0.67f, 0.67f, 0.18f, 16, gold);
            b.Cylinder(new Vector3(0f, 7.68f, 0f), 0.74f, 0.62f, 1.15f, 16, white);
            b.Cylinder(new Vector3(0f, 8.83f, 0f), 0.62f, 0.04f, 1.25f, 16, white);
            b.Cylinder(new Vector3(0f, 9.68f, 0f), 0.18f, 0.02f, 0.75f, 8, red);

            _spaceportRocket90 = b.Build("SpaceportRocket90");
            return _spaceportRocket90;
        }

        public static AssetMesh CopperMine69()
        {
            if (_copperMine69 != null && _copperMine69.Mesh != null) return _copperMine69;
            _copperMine69 = BuildMetalMine69("CopperMine69", new Color(0.76f, 0.42f, 0.22f), new Color(0.26f, 0.72f, 0.58f));
            return _copperMine69;
        }

        public static AssetMesh IronMine69()
        {
            if (_ironMine69 != null && _ironMine69.Mesh != null) return _ironMine69;
            _ironMine69 = BuildMetalMine69("IronMine69", new Color(0.46f, 0.49f, 0.54f), new Color(0.70f, 0.74f, 0.80f));
            return _ironMine69;
        }

        public static AssetMesh GoldSilverMine69()
        {
            if (_goldSilverMine69 != null && _goldSilverMine69.Mesh != null) return _goldSilverMine69;
            _goldSilverMine69 = BuildMetalMine69("GoldSilverMine69", new Color(0.95f, 0.78f, 0.20f), new Color(0.84f, 0.88f, 0.94f));
            return _goldSilverMine69;
        }

        public static AssetMesh Mint69()
        {
            if (_mint69 != null && _mint69.Mesh != null) return _mint69;
            var b = new MeshBuilder { TwoSided = true };
            int plinth = b.Col(new Color(0.54f, 0.52f, 0.48f));
            int wall = b.Col(new Color(0.82f, 0.78f, 0.70f));
            int trim = b.Col(new Color(0.66f, 0.62f, 0.55f));
            int roof = b.Col(new Color(0.24f, 0.46f, 0.40f));   // verdigris copper roof
            int gold = b.Col(new Color(0.96f, 0.80f, 0.22f), 0.85f);
            int door = b.Col(new Color(0.32f, 0.20f, 0.12f));
            int fire = b.Col(new Color(1.0f, 0.55f, 0.14f), 0.2f, 2.0f);

            // Classical stone plinth & main treasury-mint building
            b.Box(new Vector3(0f, -0.10f, 0f), new Vector3(4.8f, 0.55f, 4.0f), plinth);
            b.Box(new Vector3(0f, 1.35f, -0.15f), new Vector3(4.0f, 2.35f, 3.0f), wall);
            b.Box(new Vector3(0f, 2.58f, -0.15f), new Vector3(4.3f, 0.22f, 3.3f), trim);
            // Verdigris copper hip roof & golden coin medallion on facade
            b.Box(new Vector3(0f, 3.05f, -0.15f), new Vector3(3.6f, 0.72f, 2.6f), roof);
            b.Cylinder(new Vector3(0f, 2.15f, 1.42f), 0.36f, 0.36f, 0.10f, 12, gold);
            // Front colonnade pillars & vaulted iron-bound treasury door
            for (int c = -1; c <= 1; c += 2)
                b.Cylinder(new Vector3(c * 1.35f, 0.20f, 1.55f), 0.18f, 0.16f, 2.35f, 8, trim);
            b.Box(new Vector3(0f, 1.00f, 1.38f), new Vector3(0.96f, 1.65f, 0.12f), door);
            // Smelting chimney & glowing furnace window on the side
            b.Cylinder(new Vector3(1.45f, 2.55f, -0.95f), 0.36f, 0.24f, 2.15f, 8, trim);
            b.Box(new Vector3(-1.35f, 1.15f, 1.38f), new Vector3(0.52f, 0.62f, 0.08f), fire);
            // Stacked ingots outside
            b.Box(new Vector3(1.55f, 0.34f, 1.55f), new Vector3(0.55f, 0.28f, 0.42f), gold);

            _mint69 = b.Build("Mint69");
            return _mint69;
        }

        static AssetMesh _schoolLv2_70, _schoolLv3_70;

        /// <summary>Stage 70: Upgraded School visuals — Lv2 Stone Academy with clock tower; Lv3 Grand University with marble colonnade & golden dome.</summary>
        public static AssetMesh SchoolLevel70(int level)
        {
            if (level >= 3)
            {
                if (_schoolLv3_70 != null && _schoolLv3_70.Mesh != null) return _schoolLv3_70;
                var b = new MeshBuilder { TwoSided = true };
                int plinth = b.Col(new Color(0.56f, 0.55f, 0.53f));
                int marble = b.Col(new Color(0.92f, 0.90f, 0.85f));
                int trim = b.Col(new Color(0.76f, 0.72f, 0.65f));
                int roof = b.Col(new Color(0.22f, 0.36f, 0.52f));
                int gold = b.Col(new Color(0.94f, 0.78f, 0.24f), 0.78f);
                int win = b.Col(new Color(0.95f, 0.85f, 0.50f), 0.2f, 1.1f);
                int door = b.Col(new Color(0.34f, 0.20f, 0.12f));

                b.Box(new Vector3(0f, -0.06f, 0f), new Vector3(5.6f, 0.50f, 4.4f), plinth);
                b.Box(new Vector3(0f, 1.55f, -0.15f), new Vector3(5.0f, 2.75f, 3.4f), marble);
                b.Box(new Vector3(0f, 2.98f, -0.15f), new Vector3(5.3f, 0.22f, 3.7f), trim);
                b.Box(new Vector3(0f, 3.38f, -0.15f), new Vector3(4.6f, 0.58f, 3.0f), roof);
                // Classical 4-column portico
                for (int c = 0; c < 4; c++)
                    b.Cylinder(new Vector3(-1.35f + c * 0.90f, 0.18f, 1.85f), 0.14f, 0.12f, 2.72f, 8, marble);
                b.Box(new Vector3(0f, 2.95f, 1.82f), new Vector3(3.4f, 0.26f, 0.65f), trim);
                // Central grand observatory / university golden dome
                b.Cylinder(new Vector3(0f, 3.65f, -0.15f), 1.05f, 1.02f, 0.85f, 12, marble);
                b.Ellipsoid(new Vector3(0f, 4.48f, -0.15f), new Vector3(1.06f, 0.82f, 1.06f), 5, 12, gold);
                b.Cylinder(new Vector3(0f, 5.25f, -0.15f), 0.08f, 0.02f, 0.65f, 6, gold);
                // Door & 2 rows of tall arched windows
                b.Box(new Vector3(0f, 0.95f, 1.58f), new Vector3(0.95f, 1.55f, 0.08f), door);
                foreach (float wx in new[] { -1.85f, -0.95f, 0.95f, 1.85f })
                {
                    b.Box(new Vector3(wx, 1.10f, 1.58f), new Vector3(0.45f, 0.72f, 0.06f), win);
                    b.Box(new Vector3(wx, 2.25f, 1.58f), new Vector3(0.45f, 0.72f, 0.06f), win);
                }
                _schoolLv3_70 = b.Build("SchoolUniversity70");
                return _schoolLv3_70;
            }
            if (_schoolLv2_70 != null && _schoolLv2_70.Mesh != null) return _schoolLv2_70;
            {
                var b = new MeshBuilder { TwoSided = true };
                int plinth = b.Col(new Color(0.52f, 0.50f, 0.48f));
                int brick = b.Col(new Color(0.76f, 0.42f, 0.30f));
                int trim = b.Col(new Color(0.88f, 0.84f, 0.76f));
                int roof = b.Col(new Color(0.30f, 0.34f, 0.42f));
                int clock = b.Col(new Color(0.96f, 0.94f, 0.86f), 0.1f, 0.6f);
                int win = b.Col(new Color(0.96f, 0.84f, 0.46f), 0.1f, 0.9f);
                int door = b.Col(new Color(0.36f, 0.22f, 0.12f));

                b.Box(new Vector3(0f, -0.06f, 0f), new Vector3(5.2f, 0.48f, 4.0f), plinth);
                b.Box(new Vector3(0f, 1.42f, 0f), new Vector3(4.6f, 2.50f, 3.2f), brick);
                AddGableRoof(b, 4.9f, 3.5f, 2.66f, 3.65f, roof, trim, brick);
                // Central stone clock tower
                b.Box(new Vector3(0f, 3.65f, 0.35f), new Vector3(1.15f, 1.75f, 1.15f), trim);
                b.Cylinder(new Vector3(0f, 4.52f, 0.35f), 0.75f, 0.04f, 0.95f, 4, roof);
                b.Cylinder(new Vector3(0f, 3.92f, 0.94f), 0.28f, 0.28f, 0.05f, 10, clock);
                // Front door & tall academy windows
                b.Box(new Vector3(0f, 0.90f, 1.63f), new Vector3(0.85f, 1.45f, 0.08f), door);
                foreach (float wx in new[] { -1.55f, -0.82f, 0.82f, 1.55f })
                {
                    b.Box(new Vector3(wx, 1.05f, 1.63f), new Vector3(0.42f, 0.64f, 0.06f), win);
                    b.Box(new Vector3(wx, 2.02f, 1.63f), new Vector3(0.42f, 0.60f, 0.06f), win);
                }
                _schoolLv2_70 = b.Build("SchoolAcademy70");
                return _schoolLv2_70;
            }
        }

        static AssetMesh[] _hospital70 = new AssetMesh[4];
        static AssetMesh[] _library70 = new AssetMesh[2];

        /// <summary>Stage 70: Redesigned Hospital with 4 authentic era tiers (Lv1 rustic timber Healer's Hut → Lv2 medieval Infirmary → Lv3 classical City Hospital → Lv4 Modern Medical Center).</summary>
        public static AssetMesh HospitalLevel70(int level)
        {
            int idx = Mathf.Clamp(level - 1, 0, 3);
            if (_hospital70[idx] != null && _hospital70[idx].Mesh != null) return _hospital70[idx];
            var b = new MeshBuilder { TwoSided = true };
            int plinth = b.Col(new Color(0.48f, 0.46f, 0.42f));
            int white = b.Col(new Color(0.93f, 0.91f, 0.87f));
            int cream = b.Col(new Color(0.88f, 0.82f, 0.72f));
            int red = b.Col(new Color(0.80f, 0.16f, 0.14f), 0.12f, 0.35f);
            int glass = b.Col(new Color(0.42f, 0.68f, 0.82f), 0.72f);
            int winWarm = b.Col(new Color(0.96f, 0.82f, 0.44f), 0.1f, 0.85f);
            int door = b.Col(new Color(0.32f, 0.20f, 0.11f));
            int timber = b.Col(new Color(0.46f, 0.30f, 0.16f));
            int timberDark = b.Col(new Color(0.30f, 0.19f, 0.10f));
            int thatch = b.Col(new Color(0.68f, 0.56f, 0.30f));
            int roofTile = b.Col(new Color(0.64f, 0.26f, 0.18f));
            int slate = b.Col(new Color(0.28f, 0.32f, 0.38f));
            int stone = b.Col(new Color(0.58f, 0.56f, 0.52f));
            int herb = b.Col(new Color(0.28f, 0.56f, 0.24f));

            void Cross(Vector3 c, float s)
            {
                b.Box(c, new Vector3(s * 0.30f, s, 0.08f), red);
                b.Box(c, new Vector3(s, s * 0.30f, 0.08f), red);
            }

            if (idx == 0) // Stage 88 R2 Lv1: Warm Round-Log Folk Healer's Cottage (front-facing steep gable roof, log walls, stone chimney, herb garden & wooden red-cross sign!)
            {
                int logLight = b.Col(new Color(0.62f, 0.43f, 0.24f));
                int shingle = b.Col(new Color(0.46f, 0.27f, 0.16f));
                int shingleDark = b.Col(new Color(0.32f, 0.19f, 0.11f));
                int flower = b.Col(new Color(0.95f, 0.78f, 0.20f));
                b.Box(new Vector3(0f, -0.06f, 0.15f), new Vector3(4.6f, 0.40f, 4.8f), plinth, stone);
                // Warm stacked-log cottage walls (front gable faces +Z so front view shows full tall triangle roof, NOT a dark rectangle!)
                b.Box(new Vector3(0f, 1.05f, -0.25f), new Vector3(3.45f, 1.85f, 3.65f), logLight);
                // Horizontal decorative log courses wrapping all 4 walls
                for (int r = 0; r < 5; r++)
                {
                    float ly = 0.34f + r * 0.36f;
                    b.Box(new Vector3(0f, ly, 1.60f), new Vector3(3.62f, 0.12f, 0.10f), timber);
                    b.Box(new Vector3(0f, ly, -2.10f), new Vector3(3.62f, 0.12f, 0.10f), timber);
                    b.Box(new Vector3(-1.76f, ly, -0.25f), new Vector3(0.10f, 0.12f, 3.82f), timber);
                    b.Box(new Vector3(1.76f, ly, -0.25f), new Vector3(0.10f, 0.12f, 3.82f), timber);
                }
                // Steep front-facing pitched wooden shingle roof (gable triangle on +Z and -Z!)
                Vector3 hIn = new Vector3(0f, 2.6f, -0.25f);
                b.Quad(new Vector3(-2.18f, 1.94f, -2.35f), new Vector3(-2.18f, 1.94f, 1.95f), new Vector3(0f, 3.88f, 1.95f), new Vector3(0f, 3.88f, -2.35f), shingle, hIn);
                b.Quad(new Vector3(2.18f, 1.94f, -2.35f), new Vector3(2.18f, 1.94f, 1.95f), new Vector3(0f, 3.88f, 1.95f), new Vector3(0f, 3.88f, -2.35f), shingleDark, hIn);
                b.Tri(new Vector3(-1.75f, 1.96f, 1.58f), new Vector3(1.75f, 1.96f, 1.58f), new Vector3(0f, 3.82f, 1.58f), cream, hIn);
                b.Tri(new Vector3(-1.75f, 1.96f, -2.08f), new Vector3(1.75f, 1.96f, -2.08f), new Vector3(0f, 3.82f, -2.08f), cream, hIn);
                // Raised crisp crimson cross centered cleanly in the upper gable (no overlap with doorway!)
                Cross(new Vector3(0f, 2.72f, 1.64f), 0.56f);
                // Neat small rooftop chimney (no giant external side chimney!)
                b.Box(new Vector3(0.95f, 3.45f, -0.75f), new Vector3(0.46f, 0.95f, 0.46f), stone);
                b.Box(new Vector3(0.95f, 3.96f, -0.75f), new Vector3(0.56f, 0.10f, 0.56f), plinth);
                // Oak door + timber porch posts + raised medicinal herb garden flanking the entrance
                b.Box(new Vector3(0f, 0.92f, 1.62f), new Vector3(0.98f, 1.52f, 0.10f), timberDark);
                b.Box(new Vector3(0f, 0.88f, 1.66f), new Vector3(0.80f, 1.38f, 0.06f), door);
                b.Beam(new Vector3(-1.55f, 0.15f, 1.90f), new Vector3(-1.55f, 1.92f, 1.90f), 0.08f, 5, timberDark);
                b.Beam(new Vector3(1.55f, 0.15f, 1.90f), new Vector3(1.55f, 1.92f, 1.90f), 0.08f, 5, timberDark);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    b.Box(new Vector3(sx * 1.15f, 0.34f, 2.02f), new Vector3(0.92f, 0.28f, 0.55f), timber);
                    b.Ellipsoid(new Vector3(sx * 1.15f, 0.56f, 2.02f), new Vector3(0.36f, 0.18f, 0.20f), 2, 6, herb);
                    b.Ellipsoid(new Vector3(sx * 1.05f, 0.68f, 2.08f), new Vector3(0.10f, 0.08f, 0.10f), 2, 5, flower);
                    // Side glowing windows
                    b.Box(new Vector3(sx * 1.76f, 1.18f, 0.35f), new Vector3(0.08f, 0.70f, 0.72f), timberDark);
                    b.Box(new Vector3(sx * 1.79f, 1.18f, 0.35f), new Vector3(0.05f, 0.54f, 0.56f), winWarm);
                }
                b.Box(new Vector3(0f, 1.18f, -2.10f), new Vector3(0.82f, 0.70f, 0.08f), timberDark);
                b.Box(new Vector3(0f, 1.18f, -2.13f), new Vector3(0.66f, 0.54f, 0.05f), winWarm);
            }
            else if (idx == 1) // Stage 88 R2 Lv2: Medieval Monastery Infirmary (L-shaped stone & warm plaster wings, arched stone cloister gallery, cross-gables & red-cross pediment)
            {
                int tileDark = b.Col(new Color(0.46f, 0.19f, 0.13f));
                b.Box(new Vector3(0f, -0.06f, 0.10f), new Vector3(5.8f, 0.44f, 4.8f), plinth, stone);
                // Main rear infirmary hall (warm limestone + terracotta pitched roof)
                b.Box(new Vector3(0f, 1.48f, -0.55f), new Vector3(5.2f, 2.65f, 2.85f), cream, stone);
                b.Box(new Vector3(0f, 0.48f, -0.55f), new Vector3(5.32f, 0.68f, 2.98f), stone);
                AddGableRoof(b, 5.55f, 3.25f, 2.78f, 4.25f, roofTile, tileDark, cream, 0f, -0.55f);
                // Projecting front-center gabled entrance chapel wing (gives rich T/cross silhouette, NOT a flat box!)
                b.Box(new Vector3(0f, 1.58f, 1.15f), new Vector3(2.35f, 2.85f, 1.65f), white);
                Vector3 pIn = new Vector3(0f, 3.4f, 1.15f);
                b.Quad(new Vector3(-1.38f, 2.98f, 0.25f), new Vector3(-1.38f, 2.98f, 2.15f), new Vector3(0f, 4.18f, 2.15f), new Vector3(0f, 4.18f, 0.25f), roofTile, pIn);
                b.Quad(new Vector3(1.38f, 2.98f, 0.25f), new Vector3(1.38f, 2.98f, 2.15f), new Vector3(0f, 4.18f, 2.15f), new Vector3(0f, 4.18f, 0.25f), tileDark, pIn);
                b.Tri(new Vector3(-1.18f, 2.98f, 1.98f), new Vector3(1.18f, 2.98f, 1.98f), new Vector3(0f, 4.12f, 1.98f), white, pIn);
                // Prominent crimson cross emblem in the bright white front gable + stone bell turret above!
                Cross(new Vector3(0f, 3.35f, 2.02f), 0.72f);
                b.Cylinder(new Vector3(0f, 4.05f, -0.55f), 0.34f, 0.32f, 0.72f, 8, white);
                b.Cylinder(new Vector3(0f, 4.75f, -0.55f), 0.42f, 0.0f, 0.68f, 8, slate);
                // Front arched oak doorway & completely unobstructed tall infirmary windows on all 4 facades (no porch overlapping windows!)
                b.Box(new Vector3(0f, 0.98f, 2.00f), new Vector3(1.12f, 1.62f, 0.10f), stone);
                b.Box(new Vector3(0f, 0.94f, 2.04f), new Vector3(0.90f, 1.48f, 0.06f), door);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    b.Box(new Vector3(sx * 1.88f, 1.72f, 0.90f), new Vector3(0.76f, 1.05f, 0.08f), stone);
                    b.Box(new Vector3(sx * 1.88f, 1.72f, 0.93f), new Vector3(0.58f, 0.86f, 0.05f), winWarm);
                    b.Box(new Vector3(sx * 1.65f, 1.72f, -1.98f), new Vector3(0.80f, 1.05f, 0.08f), stone);
                    b.Box(new Vector3(sx * 1.65f, 1.72f, -2.01f), new Vector3(0.62f, 0.86f, 0.05f), winWarm);
                    b.Box(new Vector3(sx * 2.62f, 1.72f, -0.55f), new Vector3(0.08f, 1.05f, 0.92f), stone);
                    b.Box(new Vector3(sx * 2.65f, 1.72f, -0.55f), new Vector3(0.05f, 0.86f, 0.74f), winWarm);
                }
            }
            else if (idx == 2) // Lv3: Classical City Hospital (2-story warm brick & limestone with column portico & mansard roof)
            {
                int brick = b.Col(new Color(0.74f, 0.38f, 0.28f));
                b.Box(new Vector3(0f, -0.06f, 0f), new Vector3(5.6f, 0.50f, 4.4f), plinth);
                b.Box(new Vector3(0f, 2.00f, -0.1f), new Vector3(5.1f, 3.70f, 3.5f), brick);
                b.Box(new Vector3(0f, 3.92f, -0.1f), new Vector3(5.35f, 0.22f, 3.75f), white);
                b.Box(new Vector3(0f, 4.35f, -0.1f), new Vector3(4.65f, 0.68f, 3.10f), slate);
                // Classical limestone entry portico with 2 columns & crimson cross crest
                for (int c = -1; c <= 1; c += 2)
                    b.Cylinder(new Vector3(c * 0.88f, 0.18f, 1.98f), 0.14f, 0.12f, 2.05f, 8, white);
                b.Box(new Vector3(0f, 2.28f, 1.92f), new Vector3(2.25f, 0.24f, 0.68f), white);
                b.Box(new Vector3(0f, 3.20f, 1.72f), new Vector3(0.95f, 0.85f, 0.10f), white);
                Cross(new Vector3(0f, 3.20f, 1.78f), 0.62f);
                b.Box(new Vector3(0f, 0.90f, 1.68f), new Vector3(0.98f, 1.52f, 0.08f), door);
                foreach (float wx in new[] { -1.80f, -1.05f, 1.05f, 1.80f })
                {
                    b.Box(new Vector3(wx, 1.15f, 1.68f), new Vector3(0.48f, 0.68f, 0.06f), winWarm);
                    b.Box(new Vector3(wx, 2.85f, 1.68f), new Vector3(0.48f, 0.68f, 0.06f), winWarm);
                }
            }
            else // Lv4: Modern Medical Center (sleek 4-story glass & architectural limestone center with helipad & crimson cross)
            {
                int yellow = b.Col(new Color(0.96f, 0.82f, 0.22f));
                b.Box(new Vector3(0f, -0.06f, 0f), new Vector3(6.0f, 0.52f, 4.8f), plinth);
                b.Box(new Vector3(0f, 3.05f, -0.1f), new Vector3(5.4f, 5.8f, 3.8f), white);
                b.Box(new Vector3(0f, 6.02f, -0.1f), new Vector3(5.6f, 0.22f, 4.0f), slate);
                b.Cylinder(new Vector3(0f, 6.14f, -0.1f), 1.35f, 1.35f, 0.08f, 16, slate);
                b.Box(new Vector3(-0.35f, 6.20f, -0.1f), new Vector3(0.14f, 0.04f, 0.95f), yellow);
                b.Box(new Vector3(0.35f, 6.20f, -0.1f), new Vector3(0.14f, 0.04f, 0.95f), yellow);
                b.Box(new Vector3(0f, 6.20f, -0.1f), new Vector3(0.75f, 0.04f, 0.14f), yellow);
                for (int fl = 0; fl < 3; fl++)
                    b.Box(new Vector3(0f, 1.65f + fl * 1.45f, 1.83f), new Vector3(4.6f, 0.68f, 0.06f), glass);
                Cross(new Vector3(0f, 5.15f, 1.88f), 0.88f);
                b.Box(new Vector3(0f, 0.72f, 1.85f), new Vector3(1.6f, 1.25f, 0.10f), glass);
            }
            _hospital70[idx] = b.Build("Hospital70_Lv" + (idx + 1));
            return _hospital70[idx];
        }

        /// <summary>Stage 70 + 71 (report 145613): Grand Architectural Library with 2 tiers (Lv1 Classical Columned Library with Dome → Lv2 Modern Glass-and-Timber Public Library).</summary>
        public static AssetMesh LibraryLevel70(int level)
        {
            int idx = level >= 2 ? 1 : 0;
            if (_library70[idx] != null && _library70[idx].Mesh != null) return _library70[idx];
            var b = new MeshBuilder { TwoSided = true };
            int plinth = b.Col(new Color(0.56f, 0.54f, 0.50f));
            int door = b.Col(new Color(0.32f, 0.18f, 0.10f));
            int gold = b.Col(new Color(0.92f, 0.74f, 0.24f), 0.65f);
            int wood = b.Col(new Color(0.46f, 0.30f, 0.16f));

            if (idx == 0) // Lv1: Grand Classical Library (limestone portico, 4 fluted columns, triangular pediment, slate roof & central copper dome cupola)
            {
                int cream = b.Col(new Color(0.88f, 0.83f, 0.74f));
                int stoneTrim = b.Col(new Color(0.72f, 0.68f, 0.60f));
                int roof = b.Col(new Color(0.24f, 0.38f, 0.42f));
                int domeCopper = b.Col(new Color(0.28f, 0.54f, 0.48f), 0.35f);
                int win = b.Col(new Color(1.0f, 0.84f, 0.46f), 0.15f, 1.35f);

                // Stepped marble foundation & grand entry stairs
                b.Box(new Vector3(0f, -0.06f, 0f), new Vector3(5.6f, 0.44f, 4.4f), plinth, stoneTrim);
                b.Box(new Vector3(0f, 0.18f, 2.02f), new Vector3(2.8f, 0.18f, 0.52f), stoneTrim);
                b.Box(new Vector3(0f, 0.32f, 1.82f), new Vector3(2.4f, 0.14f, 0.34f), cream);

                // Main limestone archive hall with corner pilasters & upper cornice
                b.Box(new Vector3(0f, 1.56f, -0.15f), new Vector3(4.9f, 2.68f, 3.3f), cream);
                b.Box(new Vector3(0f, 2.94f, -0.15f), new Vector3(5.2f, 0.22f, 3.6f), stoneTrim);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        b.Box(new Vector3(sx * 2.42f, 1.56f, -0.15f + sz * 1.62f), new Vector3(0.26f, 2.72f, 0.26f), stoneTrim);

                // Pitched copper-slate roof + octagonal central cupola dome with golden spire!
                AddGableRoof(b, 5.35f, 3.75f, 3.04f, 4.18f, roof, stoneTrim, cream, 0f, -0.15f);
                b.Cylinder(new Vector3(0f, 3.95f, -0.15f), 0.78f, 0.76f, 0.65f, 8, cream);
                b.Cylinder(new Vector3(0f, 4.58f, -0.15f), 0.84f, 0.20f, 0.68f, 8, domeCopper);
                b.Cylinder(new Vector3(0f, 5.24f, -0.15f), 0.08f, 0.02f, 0.42f, 6, gold);

                // Classical front portico with 4 columns & triangular pediment
                float[] colX = { -1.25f, -0.45f, 0.45f, 1.25f };
                foreach (float cx in colX)
                {
                    b.Box(new Vector3(cx, 0.36f, 1.86f), new Vector3(0.28f, 0.14f, 0.28f), stoneTrim);
                    b.Cylinder(new Vector3(cx, 0.42f, 1.86f), 0.11f, 0.10f, 2.38f, 8, cream);
                    b.Box(new Vector3(cx, 2.82f, 1.86f), new Vector3(0.28f, 0.12f, 0.28f), stoneTrim);
                }
                b.Box(new Vector3(0f, 2.94f, 1.86f), new Vector3(3.1f, 0.22f, 0.45f), stoneTrim);
                Vector3 pedIn = new Vector3(0f, 3.05f, 1.55f);
                b.Tri(new Vector3(-1.60f, 3.05f, 2.08f), new Vector3(1.60f, 3.05f, 2.08f), new Vector3(0f, 3.82f, 2.08f), cream, pedIn);
                b.Quad(new Vector3(-1.68f, 3.05f, 2.12f), new Vector3(0f, 3.88f, 2.12f), new Vector3(0f, 3.88f, 1.45f), new Vector3(-1.68f, 3.05f, 1.45f), roof, pedIn);
                b.Quad(new Vector3(1.68f, 3.05f, 2.12f), new Vector3(0f, 3.88f, 2.12f), new Vector3(0f, 3.88f, 1.45f), new Vector3(1.68f, 3.05f, 1.45f), roof, pedIn);
                // Golden open-book crest centered in the pediment
                b.Box(new Vector3(-0.18f, 3.34f, 2.12f), new Vector3(0.28f, 0.22f, 0.06f), gold);
                b.Box(new Vector3(0.18f, 3.34f, 2.12f), new Vector3(0.28f, 0.22f, 0.06f), gold);

                // Recessed oak double doors & tall warm-lit mullioned library windows on front & sides
                b.Box(new Vector3(0f, 1.15f, 1.52f), new Vector3(1.06f, 1.72f, 0.10f), wood);
                b.Box(new Vector3(0f, 1.12f, 1.56f), new Vector3(0.86f, 1.54f, 0.06f), door);
                foreach (float wx in new[] { -1.85f, 1.85f })
                {
                    b.Box(new Vector3(wx, 1.55f, 1.52f), new Vector3(0.70f, 1.38f, 0.08f), stoneTrim);
                    b.Box(new Vector3(wx, 1.55f, 1.56f), new Vector3(0.52f, 1.18f, 0.05f), win);
                    b.Box(new Vector3(wx, 1.55f, 1.59f), new Vector3(0.54f, 0.05f, 0.04f), wood);
                    b.Box(new Vector3(wx, 1.55f, 1.59f), new Vector3(0.05f, 1.20f, 0.04f), wood);
                }
                for (int side = -1; side <= 1; side += 2)
                    for (int wz = -1; wz <= 1; wz += 2)
                    {
                        b.Box(new Vector3(side * 2.48f, 1.55f, -0.15f + wz * 0.78f), new Vector3(0.08f, 1.26f, 0.62f), stoneTrim);
                        b.Box(new Vector3(side * 2.51f, 1.55f, -0.15f + wz * 0.78f), new Vector3(0.05f, 1.08f, 0.46f), win);
                    }
            }
            else // Stage 88 R2 Lv2: Monumental Solid Stone & Bronze Modern Civic Library (NOT a glass aquarium! Warm travertine stone colonnade, recessed tall vertical windows, grand stepped portal & bronze open-book relief)
            {
                int travertine = b.Col(new Color(0.91f, 0.87f, 0.79f));
                int stoneTrim = b.Col(new Color(0.74f, 0.70f, 0.62f));
                int bronze = b.Col(new Color(0.32f, 0.25f, 0.18f), 0.55f);
                int slate = b.Col(new Color(0.22f, 0.25f, 0.30f));
                int warmGlow = b.Col(new Color(1.0f, 0.86f, 0.52f), 0.15f, 1.10f);

                // Grand stepped limestone civic plaza & entrance stairs
                b.Box(new Vector3(0f, -0.06f, 0.15f), new Vector3(6.4f, 0.44f, 5.0f), plinth, stoneTrim);
                b.Box(new Vector3(0f, 0.20f, 2.42f), new Vector3(3.4f, 0.16f, 0.52f), stoneTrim);
                b.Box(new Vector3(0f, 0.34f, 2.22f), new Vector3(3.0f, 0.14f, 0.36f), travertine);

                // Solid monumental travertine stone building with deep rhythmic stone pilasters on ALL 4 sides
                b.Box(new Vector3(0f, 2.15f, -0.08f), new Vector3(5.6f, 3.95f, 3.85f), travertine);
                b.Box(new Vector3(0f, 0.46f, -0.08f), new Vector3(5.8f, 0.56f, 4.05f), stoneTrim);
                // Deep projecting bronze & limestone architectural entablature cornice
                b.Box(new Vector3(0f, 4.22f, -0.08f), new Vector3(6.05f, 0.32f, 4.30f), stoneTrim);
                b.Box(new Vector3(0f, 4.44f, -0.08f), new Vector3(5.75f, 0.16f, 4.00f), bronze);
                // Stepped solid stone attic/archive block on roof (monumental, dignified!)
                b.Box(new Vector3(0f, 4.78f, -0.15f), new Vector3(3.85f, 0.58f, 2.45f), travertine, slate);

                // Rhythmic vertical travertine piers + recessed narrow tall warm-lit reading windows on front, back & sides
                for (int i = -3; i <= 3; i++)
                {
                    float x = i * 0.82f;
                    b.Box(new Vector3(x, 2.22f, 1.88f), new Vector3(0.28f, 3.65f, 0.24f), stoneTrim);
                    b.Box(new Vector3(x, 2.22f, -2.04f), new Vector3(0.28f, 3.65f, 0.24f), stoneTrim);
                    if (i < 3 && (i < -1 || i >= 1))
                    {
                        float wx = x + 0.41f;
                        b.Box(new Vector3(wx, 2.32f, 1.86f), new Vector3(0.42f, 2.65f, 0.08f), bronze);
                        b.Box(new Vector3(wx, 2.32f, 1.89f), new Vector3(0.30f, 2.45f, 0.05f), warmGlow);
                    }
                    if (i < 3)
                    {
                        float wx = x + 0.41f;
                        b.Box(new Vector3(wx, 2.32f, -2.02f), new Vector3(0.42f, 2.65f, 0.08f), bronze);
                        b.Box(new Vector3(wx, 2.32f, -2.05f), new Vector3(0.30f, 2.45f, 0.05f), warmGlow);
                    }
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int kz = -2; kz <= 2; kz++)
                    {
                        float z = -0.08f + kz * 0.82f;
                        b.Box(new Vector3(side * 2.84f, 2.22f, z), new Vector3(0.24f, 3.65f, 0.28f), stoneTrim);
                        if (kz < 2)
                        {
                            float wz = z + 0.41f;
                            b.Box(new Vector3(side * 2.82f, 2.32f, wz), new Vector3(0.08f, 2.65f, 0.42f), bronze);
                            b.Box(new Vector3(side * 2.85f, 2.32f, wz), new Vector3(0.05f, 2.45f, 0.30f), warmGlow);
                        }
                    }
                }

                // Monumental framed stone-and-oak central portal + warm entrance lanterns (no window above door!)
                b.Box(new Vector3(0f, 1.48f, 1.96f), new Vector3(1.92f, 2.28f, 0.26f), stoneTrim);
                b.Box(new Vector3(0f, 1.38f, 2.04f), new Vector3(1.38f, 1.98f, 0.12f), door);
                b.Box(new Vector3(0f, 2.66f, 2.08f), new Vector3(2.20f, 0.18f, 0.30f), stoneTrim);
                for (int lx = -1; lx <= 1; lx += 2)
                {
                    b.Cylinder(new Vector3(lx * 1.25f, 0.36f, 2.18f), 0.09f, 0.07f, 1.15f, 6, bronze);
                    b.Box(new Vector3(lx * 1.25f, 1.58f, 2.18f), new Vector3(0.18f, 0.24f, 0.18f), warmGlow);
                }
            }
            _library70[idx] = b.Build("Library70_Lv" + (idx + 1));
            return _library70[idx];
        }
    }
}
