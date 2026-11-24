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
            int grass = b.Col(new Color(0.36f, 0.44f, 0.24f));
            int earth = b.Col(new Color(0.46f, 0.34f, 0.24f));
            int clay = b.Col(new Color(0.74f, 0.36f, 0.20f));
            int clayMid = b.Col(new Color(0.60f, 0.27f, 0.14f));
            int clayDeep = b.Col(new Color(0.36f, 0.16f, 0.09f));
            int wood = b.Col(new Color(0.48f, 0.32f, 0.18f));
            int woodDark = b.Col(new Color(0.32f, 0.21f, 0.12f));
            int iron = b.Col(new Color(0.28f, 0.30f, 0.34f), 0.55f);

            // Outer earthen quarry rim walls framing a real terraced open-pit clay excavation
            b.Box(new Vector3(0f, -0.14f, 0f), new Vector3(5.0f, 0.45f, 4.4f), earth);
            // Deep pit bottom & terraced excavation benches
            b.Box(new Vector3(-0.25f, 0.10f, -0.10f), new Vector3(3.1f, 0.08f, 2.5f), clayDeep);
            // Raised outer rim banks on North, West, East (leaving South entrance ramp open)
            b.Box(new Vector3(0f, 0.46f, -1.85f), new Vector3(4.9f, 0.72f, 0.72f), clay, grass);
            b.Box(new Vector3(-2.10f, 0.44f, -0.10f), new Vector3(0.75f, 0.68f, 3.6f), clay, grass);
            b.Box(new Vector3(2.10f, 0.40f, -0.25f), new Vector3(0.75f, 0.60f, 3.3f), clay, grass);
            // Inner stepped excavation terraces
            b.Box(new Vector3(-0.15f, 0.28f, -1.25f), new Vector3(3.4f, 0.34f, 0.52f), clayMid);
            b.Box(new Vector3(-1.45f, 0.26f, -0.15f), new Vector3(0.55f, 0.30f, 2.2f), clayMid);
            // Timber retaining planks along inner quarry cut
            for (int px = -2; px <= 2; px++)
                b.Beam(new Vector3(px * 0.75f, 0.08f, -1.52f), new Vector3(px * 0.75f, 0.88f, -1.52f), 0.055f, 4, woodDark);
            b.Box(new Vector3(0f, 0.56f, -1.50f), new Vector3(3.3f, 0.14f, 0.08f), wood);
            // Inclined wooden quarry ramp with rails leading out to the South
            b.SetTRS(new Vector3(0.15f, 0.24f, 1.35f), Quaternion.Euler(-12f, 0f, 0f), Vector3.one);
            b.Box(Vector3.zero, new Vector3(1.15f, 0.08f, 1.65f), wood);
            b.Box(new Vector3(-0.38f, 0.06f, 0f), new Vector3(0.06f, 0.05f, 1.65f), iron);
            b.Box(new Vector3(0.38f, 0.06f, 0f), new Vector3(0.06f, 0.05f, 1.65f), iron);
            b.ResetTransform();
            // Timber A-frame hoist crane & bucket overhanging the pit
            b.Beam(new Vector3(1.35f, 0.12f, -1.15f), new Vector3(0.55f, 2.25f, -0.55f), 0.07f, 5, woodDark);
            b.Beam(new Vector3(1.35f, 0.12f, 0.05f), new Vector3(0.55f, 2.25f, -0.55f), 0.07f, 5, woodDark);
            b.Beam(new Vector3(0.55f, 2.25f, -0.55f), new Vector3(0.55f, 1.05f, -0.55f), 0.022f, 4, iron);
            b.Cylinder(new Vector3(0.55f, 0.72f, -0.55f), 0.22f, 0.26f, 0.34f, 8, wood);
            b.Cylinder(new Vector3(0.55f, 0.96f, -0.55f), 0.20f, 0.14f, 0.12f, 8, clay);
            // Loaded wooden clay cart on rails & small excavated clay heap
            b.Box(new Vector3(1.35f, 0.44f, 1.45f), new Vector3(0.88f, 0.42f, 0.62f), woodDark);
            b.Box(new Vector3(1.35f, 0.68f, 1.45f), new Vector3(0.76f, 0.22f, 0.50f), clay);
            b.Box(new Vector3(-1.35f, 0.32f, 1.35f), new Vector3(0.85f, 0.36f, 0.72f), clay);
            b.Box(new Vector3(-1.35f, 0.56f, 1.35f), new Vector3(0.52f, 0.20f, 0.45f), clayMid);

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
            int earth = b.Col(new Color(0.56f, 0.48f, 0.32f));
            int sand = b.Col(new Color(0.92f, 0.82f, 0.50f));
            int sandBright = b.Col(new Color(0.97f, 0.90f, 0.64f));
            int sandDeep = b.Col(new Color(0.72f, 0.61f, 0.36f));
            int wood = b.Col(new Color(0.50f, 0.34f, 0.18f));
            int woodDark = b.Col(new Color(0.34f, 0.22f, 0.12f));
            int iron = b.Col(new Color(0.30f, 0.32f, 0.36f), 0.55f);

            // Terraced open-pit golden sand quarry with raised sandbanks & recessed pit floor
            b.Box(new Vector3(0f, -0.14f, 0f), new Vector3(5.0f, 0.45f, 4.4f), earth);
            // Deep recessed golden sand floor
            b.Box(new Vector3(-0.20f, 0.10f, -0.10f), new Vector3(3.2f, 0.08f, 2.6f), sandDeep);
            // Raised terraced quarry rim walls (North, West, East)
            b.Box(new Vector3(0f, 0.46f, -1.85f), new Vector3(4.9f, 0.72f, 0.72f), sand, sandBright);
            b.Box(new Vector3(-2.10f, 0.44f, -0.10f), new Vector3(0.75f, 0.68f, 3.6f), sand, sandBright);
            b.Box(new Vector3(2.10f, 0.40f, -0.25f), new Vector3(0.75f, 0.60f, 3.3f), sand, sandBright);
            // Inner stepped sandy benches
            b.Box(new Vector3(-0.15f, 0.28f, -1.25f), new Vector3(3.4f, 0.34f, 0.52f), sand);
            b.Box(new Vector3(-1.45f, 0.26f, -0.15f), new Vector3(0.55f, 0.30f, 2.2f), sand);
            // Wooden quarry timber shoring posts along the cut
            for (int px = -2; px <= 2; px++)
                b.Beam(new Vector3(px * 0.75f, 0.08f, -1.52f), new Vector3(px * 0.75f, 0.86f, -1.52f), 0.055f, 4, woodDark);
            b.Box(new Vector3(0f, 0.54f, -1.50f), new Vector3(3.3f, 0.14f, 0.08f), wood);
            // Inclined wooden quarry exit ramp with iron cart rails
            b.SetTRS(new Vector3(-0.10f, 0.24f, 1.35f), Quaternion.Euler(-12f, 0f, 0f), Vector3.one);
            b.Box(Vector3.zero, new Vector3(1.15f, 0.08f, 1.65f), wood);
            b.Box(new Vector3(-0.38f, 0.06f, 0f), new Vector3(0.06f, 0.05f, 1.65f), iron);
            b.Box(new Vector3(0.38f, 0.06f, 0f), new Vector3(0.06f, 0.05f, 1.65f), iron);
            b.ResetTransform();
            // Wooden A-frame quarry hoist crane with rope & sand bucket
            b.Beam(new Vector3(-1.25f, 0.12f, -1.05f), new Vector3(-0.45f, 2.25f, -0.45f), 0.07f, 5, woodDark);
            b.Beam(new Vector3(-1.25f, 0.12f, 0.15f), new Vector3(-0.45f, 2.25f, -0.45f), 0.07f, 5, woodDark);
            b.Beam(new Vector3(-0.45f, 2.25f, -0.45f), new Vector3(-0.45f, 1.05f, -0.45f), 0.022f, 4, iron);
            b.Cylinder(new Vector3(-0.45f, 0.72f, -0.45f), 0.22f, 0.26f, 0.34f, 8, wood);
            b.Cylinder(new Vector3(-0.45f, 0.96f, -0.45f), 0.20f, 0.14f, 0.12f, 8, sandBright);
            // Loaded wooden sand cart & sifted quartz sand hopper on right
            b.Box(new Vector3(1.30f, 0.44f, 1.40f), new Vector3(0.88f, 0.42f, 0.62f), woodDark);
            b.Box(new Vector3(1.30f, 0.68f, 1.40f), new Vector3(0.76f, 0.22f, 0.50f), sandBright);
            // Stepped golden sand stockpile cone (angular pyramid, not a giant grey ball!)
            b.Cylinder(new Vector3(1.15f, 0.14f, -0.20f), 0.68f, 0.08f, 0.68f, 6, sandBright);
            b.Cylinder(new Vector3(-1.35f, 0.14f, 1.35f), 0.56f, 0.06f, 0.52f, 6, sand);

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
            var b = new MeshBuilder { TwoSided = true };
            int hull = b.Col(new Color(0.48f, 0.30f, 0.15f));
            int deck = b.Col(new Color(0.68f, 0.50f, 0.30f));
            int mast = b.Col(new Color(0.36f, 0.23f, 0.12f));
            int sail = b.Col(new Color(0.96f, 0.94f, 0.88f));
            int flag = b.Col(new Color(0.84f, 0.18f, 0.16f));

            // Caravel wooden hull + stern cabin + bowsprit
            b.Box(new Vector3(0f, 0.42f, 0f), new Vector3(1.35f, 0.72f, 3.25f), hull, deck);
            b.Box(new Vector3(0f, 0.92f, -1.05f), new Vector3(1.22f, 0.58f, 0.95f), hull, deck);
            b.Beam(new Vector3(0f, 0.72f, 1.55f), new Vector3(0f, 1.15f, 2.55f), 0.06f, 5, mast);
            // Tall main mast + billowing square sail + fluttering pennant
            b.Beam(new Vector3(0f, 0.72f, 0.15f), new Vector3(0f, 3.65f, 0.15f), 0.08f, 6, mast);
            b.Beam(new Vector3(-1.15f, 2.85f, 0.24f), new Vector3(1.15f, 2.85f, 0.24f), 0.05f, 5, mast);
            b.Box(new Vector3(0f, 2.05f, 0.32f), new Vector3(2.15f, 1.55f, 0.08f), sail);
            b.Box(new Vector3(0.38f, 3.52f, 0.15f), new Vector3(0.75f, 0.26f, 0.04f), flag);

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
                // Level 2: Stone & Brick Guild Workshop (Кам'яна майстерня)
                b.Box(new Vector3(0f, -0.10f, 0f), new Vector3(4.8f, 0.50f, 4.0f), stoneDark, stone);
                b.Box(new Vector3(0f, 1.35f, 0f), new Vector3(4.3f, 2.4f, 3.4f), stone, stoneDark);
                // Brick corner quoins + terracotta gable roof + stone chimney
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        b.Box(new Vector3(sx * 2.12f, 1.35f, sz * 1.68f), new Vector3(0.26f, 2.42f, 0.26f), brick);
                Vector3 inside = new Vector3(0f, 2.8f, 0f);
                b.Quad(new Vector3(-2.45f, 2.55f, -1.95f), new Vector3(2.45f, 2.55f, -1.95f), new Vector3(2.45f, 3.85f, 0f), new Vector3(-2.45f, 3.85f, 0f), roofTile, inside);
                b.Quad(new Vector3(-2.45f, 2.55f, 1.95f), new Vector3(2.45f, 2.55f, 1.95f), new Vector3(2.45f, 3.85f, 0f), new Vector3(-2.45f, 3.85f, 0f), brickDark, inside);
                b.Tri(new Vector3(-2.15f, 2.55f, -1.70f), new Vector3(-2.15f, 2.55f, 1.70f), new Vector3(-2.15f, 3.80f, 0f), stone, inside);
                b.Tri(new Vector3(2.15f, 2.55f, -1.70f), new Vector3(2.15f, 2.55f, 1.70f), new Vector3(2.15f, 3.80f, 0f), stone, inside);
                b.Box(new Vector3(1.35f, 3.45f, -0.75f), new Vector3(0.58f, 2.10f, 0.58f), brick, brickDark);
                b.Box(new Vector3(0f, 0.95f, 1.74f), new Vector3(1.05f, 1.55f, 0.12f), door);
                for (int sx = -1; sx <= 1; sx += 2)
                    b.Box(new Vector3(sx * 1.25f, 1.45f, 1.74f), new Vector3(0.68f, 0.72f, 0.10f), glow);
            }
            else if (lv == 3)
            {
                // Stage 67: Upgraded Industrial Red-Brick Mechanical Manufactory (Механічна мануфактура)
                int brass = b.Col(new Color(0.78f, 0.58f, 0.22f), 0.68f);
                int iron = b.Col(new Color(0.18f, 0.20f, 0.24f), 0.58f);
                int woodCrate = b.Col(new Color(0.58f, 0.40f, 0.22f));
                int soot = b.Col(new Color(0.14f, 0.14f, 0.15f));

                // Heavy cut-stone factory foundation & cobblestone loading apron
                b.Box(new Vector3(0f, -0.10f, 0f), new Vector3(5.6f, 0.55f, 4.6f), stoneDark, stone);
                // Main red-brick hall with recessed stone plinth, stringcourse & corner pilasters
                b.Box(new Vector3(-0.20f, 1.80f, -0.05f), new Vector3(4.5f, 3.25f, 3.6f), brick, brickDark);
                b.Box(new Vector3(-0.20f, 0.40f, -0.05f), new Vector3(4.65f, 0.48f, 3.74f), stoneDark, stone);
                b.Box(new Vector3(-0.20f, 3.38f, -0.05f), new Vector3(4.72f, 0.20f, 3.82f), stone, slate);
                for (int px = -2; px <= 2; px++)
                {
                    float x = -0.20f + px * 1.08f;
                    b.Box(new Vector3(x, 1.82f, 1.78f), new Vector3(0.22f, 3.15f, 0.14f), brickDark);
                    b.Box(new Vector3(x, 1.82f, -1.88f), new Vector3(0.22f, 3.15f, 0.14f), brickDark);
                }

                // Authentic sloped sawtooth industrial factory roof with bright angled skylight bays
                Vector3 inside = new Vector3(-0.20f, 3.20f, -0.05f);
                for (int bay = -1; bay <= 1; bay++)
                {
                    float x0 = -0.20f + bay * 1.46f - 0.72f;
                    float x1 = x0 + 1.44f;
                    float xPeak = x0 + 1.16f;
                    b.Quad(new Vector3(x0, 3.48f, -1.86f), new Vector3(x0, 3.48f, 1.76f), new Vector3(xPeak, 4.46f, 1.76f), new Vector3(xPeak, 4.46f, -1.86f), slate, inside);
                    b.Quad(new Vector3(xPeak, 4.46f, -1.86f), new Vector3(xPeak, 4.46f, 1.76f), new Vector3(x1, 3.48f, 1.76f), new Vector3(x1, 3.48f, -1.86f), glass, inside);
                    b.Tri(new Vector3(x0, 3.48f, 1.76f), new Vector3(x1, 3.48f, 1.76f), new Vector3(xPeak, 4.46f, 1.76f), brickDark, inside);
                    b.Tri(new Vector3(x0, 3.48f, -1.86f), new Vector3(x1, 3.48f, -1.86f), new Vector3(xPeak, 4.46f, -1.86f), brickDark, inside);
                }

                // Tall octagonal banded brick smokestack chimney with iron reinforcement rings & flared crown
                b.Box(new Vector3(-1.92f, 1.95f, -1.30f), new Vector3(0.95f, 3.55f, 0.95f), brickDark, stone);
                b.Cylinder(new Vector3(-1.92f, 3.65f, -1.30f), 0.44f, 0.27f, 4.15f, 8, brick, soot);
                for (int r = 0; r < 3; r++)
                    b.Cylinder(new Vector3(-1.92f, 4.45f + r * 1.15f, -1.30f), 0.41f - r * 0.05f, 0.41f - r * 0.05f, 0.11f, 8, iron);
                b.Cylinder(new Vector3(-1.92f, 7.68f, -1.30f), 0.34f, 0.36f, 0.24f, 8, soot);

                // GIANT exterior mechanical gear / flywheel & brass cogwheel assembly on the right wall!
                Vector3 wheelC = new Vector3(2.26f, 1.65f, -0.05f);
                b.SetTRS(wheelC, Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                b.Cylinder(new Vector3(0f, -0.14f, 0f), 1.05f, 1.05f, 0.18f, 12, iron, brass);
                b.Cylinder(new Vector3(0f, -0.22f, 0f), 0.32f, 0.32f, 0.34f, 8, brass);
                b.ResetTransform();
                for (int t = 0; t < 10; t++)
                {
                    float a = t * Mathf.PI * 2f / 10f;
                    Vector3 rim = wheelC + new Vector3(0.02f, Mathf.Sin(a) * 1.14f, Mathf.Cos(a) * 1.14f);
                    b.Box(rim, new Vector3(0.22f, 0.16f, 0.16f), brass);
                    b.Beam(wheelC, rim, 0.055f, 4, iron);
                }
                // Secondary smaller meshing brass cogwheel above & forward
                Vector3 cog2 = new Vector3(2.28f, 2.65f, 0.92f);
                b.SetTRS(cog2, Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                b.Cylinder(new Vector3(0f, -0.10f, 0f), 0.48f, 0.48f, 0.14f, 10, brass, iron);
                b.ResetTransform();
                b.Beam(new Vector3(2.02f, 1.65f, -0.05f), new Vector3(2.42f, 1.65f, -0.05f), 0.10f, 6, steel);

                // Iron arched factory doors + timber loading canopy + jib hoist + cargo crates on front
                b.Box(new Vector3(-0.20f, 1.24f, 1.80f), new Vector3(1.52f, 2.08f, 0.16f), iron);
                b.Box(new Vector3(-0.20f, 1.20f, 1.88f), new Vector3(1.24f, 1.84f, 0.08f), door);
                b.Box(new Vector3(-0.20f, 2.48f, 2.15f), new Vector3(1.92f, 0.12f, 0.85f), slate);
                b.Beam(new Vector3(-1.05f, 1.75f, 1.82f), new Vector3(-1.05f, 2.44f, 2.45f), 0.05f, 4, iron);
                b.Beam(new Vector3(0.65f, 1.75f, 1.82f), new Vector3(0.65f, 2.44f, 2.45f), 0.05f, 4, iron);
                // Tall glowing multi-pane industrial windows with iron frames
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float wx = -0.20f + sx * 1.48f;
                    b.Box(new Vector3(wx, 1.88f, 1.78f), new Vector3(0.84f, 1.62f, 0.12f), iron);
                    b.Box(new Vector3(wx, 1.88f, 1.84f), new Vector3(0.68f, 1.44f, 0.06f), glow);
                    b.Box(new Vector3(wx, 1.88f, 1.88f), new Vector3(0.72f, 0.05f, 0.04f), iron);
                    b.Box(new Vector3(wx, 1.88f, 1.88f), new Vector3(0.05f, 1.48f, 0.04f), iron);
                    b.Box(new Vector3(wx, 1.88f, -1.88f), new Vector3(0.76f, 1.46f, 0.10f), glass);
                }
                // Cargo crates & brass steam pipe beside entrance
                b.Box(new Vector3(-1.82f, 0.48f, 2.02f), new Vector3(0.58f, 0.56f, 0.54f), woodCrate);
                b.Box(new Vector3(-1.32f, 0.40f, 2.08f), new Vector3(0.42f, 0.40f, 0.42f), woodCrate);
                b.Beam(new Vector3(-2.48f, 0.55f, 0.65f), new Vector3(-2.48f, 2.95f, 0.65f), 0.12f, 6, brass);
                b.Beam(new Vector3(-2.48f, 2.95f, 0.65f), new Vector3(-2.15f, 2.95f, 0.65f), 0.12f, 6, brass);
            }
            else
            {
                // Level 4: Modern High-Tech Production Center (Сучасний виробничий центр)
                b.Box(new Vector3(0f, -0.10f, 0f), new Vector3(5.4f, 0.50f, 4.4f), slate, concrete);
                b.Box(new Vector3(0f, 2.05f, 0f), new Vector3(4.9f, 3.8f, 3.8f), concrete);
                // Panoramic glass curtain wall + glowing clean-room band
                b.Box(new Vector3(0f, 2.15f, 1.92f), new Vector3(4.3f, 2.85f, 0.08f), glass);
                b.Box(new Vector3(0f, 2.15f, -1.92f), new Vector3(4.3f, 2.85f, 0.08f), glass);
                b.Box(new Vector3(0f, 3.25f, 1.96f), new Vector3(4.45f, 0.32f, 0.08f), glow);
                // Rooftop dark-blue solar panel array & architectural steel canopy
                b.Box(new Vector3(0f, 4.02f, 0f), new Vector3(5.05f, 0.22f, 3.95f), slate);
                for (int px = -1; px <= 1; px++)
                    b.Box(new Vector3(px * 1.45f, 4.24f, 0f), new Vector3(1.18f, 0.08f, 2.45f), steel);
                b.Box(new Vector3(0f, 1.10f, 2.02f), new Vector3(1.55f, 1.85f, 0.10f), slate);
            }

            _workshopEra53[lv] = b.Build("WorkshopEra53_L" + lv);
            return _workshopEra53[lv];
        }

        static AssetMesh _greenhouse68;

        /// <summary>Stage 68: Glass-and-iron arched Greenhouse (Теплиця) with lush green crop beds visible inside year-round!</summary>
        public static AssetMesh Greenhouse68()
        {
            if (_greenhouse68 != null && _greenhouse68.Mesh != null) return _greenhouse68;
            var b = new MeshBuilder { TwoSided = true };
            int stone = b.Col(new Color(0.56f, 0.54f, 0.50f), 0.14f);
            int iron = b.Col(new Color(0.24f, 0.28f, 0.30f), 0.55f);
            int glass = b.Col(new Color(0.68f, 0.88f, 0.94f), 0.85f);
            int soil = b.Col(new Color(0.32f, 0.22f, 0.14f), 0.06f);
            int cropA = b.Col(new Color(0.26f, 0.64f, 0.24f), 0.12f);
            int cropB = b.Col(new Color(0.38f, 0.74f, 0.28f), 0.14f);
            int door = b.Col(new Color(0.36f, 0.24f, 0.16f), 0.15f);

            // Low stone foundation curb
            b.Box(new Vector3(0f, 0.20f, 0f), new Vector3(4.6f, 0.45f, 3.4f), stone);
            // Interior raised soil beds & vibrant winter greenery
            for (int side = -1; side <= 1; side += 2)
            {
                b.Box(new Vector3(0f, 0.52f, side * 0.95f), new Vector3(3.9f, 0.24f, 0.92f), soil);
                for (int k = -3; k <= 3; k++)
                    b.Blob(new Vector3(k * 0.52f, 0.78f, side * 0.95f), new Vector3(0.22f, 0.20f, 0.26f), 0, 0.20f, 680 + k * 7 + side, (k & 1) == 0 ? cropA : cropB);
            }
            // Glass side walls & gable roof panels
            b.Box(new Vector3(0f, 1.30f, 1.56f), new Vector3(4.2f, 1.75f, 0.08f), glass);
            b.Box(new Vector3(0f, 1.30f, -1.56f), new Vector3(4.2f, 1.75f, 0.08f), glass);
            b.Box(new Vector3(-2.14f, 1.30f, 0f), new Vector3(0.08f, 1.75f, 3.05f), glass);
            b.Box(new Vector3(2.14f, 1.30f, 0f), new Vector3(0.08f, 1.75f, 3.05f), glass);
            // Glass pitched roof & iron ridge beam
            b.Box(new Vector3(0f, 2.42f, 0.78f), new Vector3(4.40f, 0.10f, 1.85f), glass);
            b.Box(new Vector3(0f, 2.42f, -0.78f), new Vector3(4.40f, 0.10f, 1.85f), glass);
            b.Box(new Vector3(0f, 2.75f, 0f), new Vector3(4.32f, 0.55f, 1.65f), glass, iron);
            // Iron structural ribs & ridge beam
            for (int r = -2; r <= 2; r++)
            {
                float rx = r * 1.02f;
                b.Box(new Vector3(rx, 1.30f, 1.60f), new Vector3(0.09f, 1.82f, 0.10f), iron);
                b.Box(new Vector3(rx, 1.30f, -1.60f), new Vector3(0.09f, 1.82f, 0.10f), iron);
            }
            b.Box(new Vector3(0f, 3.06f, 0f), new Vector3(4.52f, 0.10f, 0.12f), iron);
            // Entrance door frame on front
            b.Box(new Vector3(0f, 1.05f, 1.64f), new Vector3(0.95f, 1.65f, 0.10f), door);
            _greenhouse68 = b.Build("Greenhouse68");
            return _greenhouse68;
        }

        static AssetMesh _copperMine69, _ironMine69, _goldSilverMine69, _mint69;

        static AssetMesh BuildMetalMine69(string name, Color oreMain, Color oreBright)
        {
            var b = new MeshBuilder { TwoSided = true };
            int rock = b.Col(new Color(0.42f, 0.41f, 0.40f));
            int rockDark = b.Col(new Color(0.28f, 0.27f, 0.27f));
            int tunnel = b.Col(new Color(0.08f, 0.08f, 0.10f));
            int wood = b.Col(new Color(0.46f, 0.30f, 0.16f));
            int woodDark = b.Col(new Color(0.30f, 0.19f, 0.10f));
            int rail = b.Col(new Color(0.32f, 0.34f, 0.38f), 0.55f);
            int oreA = b.Col(oreMain, 0.65f);
            int oreB = b.Col(oreBright, 0.78f);

            // Base rock & rocky hillside mound at back
            b.Box(new Vector3(0f, -0.14f, 0f), new Vector3(5.2f, 0.45f, 4.4f), rockDark);
            b.Blob(new Vector3(0f, 1.55f, -0.85f), new Vector3(2.45f, 1.75f, 1.55f), 1, 0.22f, name.GetHashCode() & 0x7FF, rock);
            b.Blob(new Vector3(-1.45f, 1.05f, -0.35f), new Vector3(1.15f, 1.15f, 1.15f), 1, 0.20f, (name.GetHashCode() + 17) & 0x7FF, rockDark);
            b.Blob(new Vector3(1.45f, 1.05f, -0.35f), new Vector3(1.15f, 1.15f, 1.15f), 1, 0.20f, (name.GetHashCode() + 31) & 0x7FF, rockDark);
            // Dark timber-framed mine shaft entrance
            b.Box(new Vector3(0f, 1.00f, 0.25f), new Vector3(1.45f, 1.65f, 0.45f), tunnel);
            b.Beam(new Vector3(-0.78f, 0.10f, 0.52f), new Vector3(-0.78f, 1.92f, 0.52f), 0.09f, 5, woodDark);
            b.Beam(new Vector3(0.78f, 0.10f, 0.52f), new Vector3(0.78f, 1.92f, 0.52f), 0.09f, 5, woodDark);
            b.Box(new Vector3(0f, 1.92f, 0.52f), new Vector3(1.88f, 0.20f, 0.22f), wood);
            // Minecart rails coming out of the adit
            b.Box(new Vector3(-0.32f, 0.12f, 1.25f), new Vector3(0.06f, 0.05f, 1.95f), rail);
            b.Box(new Vector3(0.32f, 0.12f, 1.25f), new Vector3(0.06f, 0.05f, 1.95f), rail);
            for (int t = 0; t < 5; t++)
                b.Box(new Vector3(0f, 0.10f, 0.45f + t * 0.42f), new Vector3(0.92f, 0.04f, 0.10f), woodDark);
            // Loaded ore minecart on rails
            b.Box(new Vector3(0f, 0.48f, 1.55f), new Vector3(0.84f, 0.44f, 0.68f), wood);
            b.Box(new Vector3(0f, 0.74f, 1.55f), new Vector3(0.72f, 0.24f, 0.54f), oreA);
            b.Blob(new Vector3(0.08f, 0.88f, 1.52f), new Vector3(0.24f, 0.16f, 0.20f), 0, 0.20f, 71, oreB);
            // Ore veins glittering on the cliffside & excavated ore pile
            b.Blob(new Vector3(-1.30f, 0.42f, 1.35f), new Vector3(0.55f, 0.34f, 0.48f), 0, 0.24f, 19, oreA);
            b.Blob(new Vector3(-1.15f, 0.62f, 1.30f), new Vector3(0.28f, 0.20f, 0.26f), 0, 0.22f, 29, oreB);
            b.Blob(new Vector3(1.35f, 1.35f, 0.25f), new Vector3(0.32f, 0.24f, 0.24f), 0, 0.22f, 43, oreB);
            b.Blob(new Vector3(-1.15f, 1.65f, 0.15f), new Vector3(0.30f, 0.22f, 0.22f), 0, 0.22f, 59, oreA);
            return b.Build(name);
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
    }
}
