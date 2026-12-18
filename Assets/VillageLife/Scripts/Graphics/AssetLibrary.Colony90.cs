using UnityEngine;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 90 (Redesigned): High-detail, game-faithful 3D Colonial &amp; Space Models.
    /// Grounded beveled concrete/stone foundations, architectural steel trusses, curved pipe manifolds,
    /// tilted multi-panel solar arrays, borehole lattice derricks, and Mars reconnaissance rovers.
    /// </summary>
    public static partial class AssetLibrary
    {
        static AssetMesh _atmoGen90, _oxyGen90, _waterGen90, _solarStation90, _exoticMine90, _probe90;

        /// <summary>1. Atmospheric Processor — heavy industrial cooling tower with intake louvers, copper manifolds &amp; cyan ionizer crown.</summary>
        public static AssetMesh AtmosphereGenerator90()
        {
            if (_atmoGen90 != null && _atmoGen90.Mesh != null) return _atmoGen90;
            var b = new MeshBuilder();
            int concrete = b.Col(new Color(0.46f, 0.48f, 0.50f), 0.10f);
            int darkSteel = b.Col(new Color(0.22f, 0.26f, 0.31f), 0.24f);
            int hullWhite = b.Col(new Color(0.82f, 0.84f, 0.87f), 0.26f);
            int copper = b.Col(new Color(0.72f, 0.44f, 0.24f), 0.42f);
            int cyanGlow = b.Col(new Color(0.26f, 0.78f, 0.96f), 0.58f);
            int vent = b.Col(new Color(0.11f, 0.14f, 0.18f), 0.14f);

            // Stepped beveled octagonal concrete foundation (y = 0..0.34)
            b.Cylinder(new Vector3(0f, 0f, 0f), 1.95f, 1.85f, 0.22f, 8, concrete);
            b.Cylinder(new Vector3(0f, 0.20f, 0f), 1.62f, 1.54f, 0.14f, 8, darkSteel);

            // Lower intake chamber with dark louver core & 6 steel structural buttresses
            b.Cylinder(new Vector3(0f, 0.32f, 0f), 1.18f, 1.12f, 0.78f, 12, vent);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                b.Box(new Vector3(ca * 1.18f, 0.88f, sa * 1.18f), new Vector3(0.24f, 1.18f, 0.24f), darkSteel);
                b.Box(new Vector3(ca * 1.48f, 0.34f, sa * 1.48f), new Vector3(0.30f, 0.28f, 0.30f), concrete);
            }

            // Main tapered reactor tower + horizontal reinforcement collars
            b.Cylinder(new Vector3(0f, 1.05f, 0f), 1.08f, 0.78f, 1.55f, 12, hullWhite);
            b.Cylinder(new Vector3(0f, 1.48f, 0f), 1.02f, 0.96f, 0.14f, 12, darkSteel);
            b.Cylinder(new Vector3(0f, 2.08f, 0f), 0.90f, 0.85f, 0.14f, 12, darkSteel);

            // Glowing cyan ionization ring + flared upper diffuser crown
            b.Cylinder(new Vector3(0f, 2.55f, 0f), 0.80f, 0.80f, 0.18f, 12, cyanGlow);
            b.Cylinder(new Vector3(0f, 2.72f, 0f), 0.74f, 0.96f, 0.56f, 12, darkSteel);
            b.Cylinder(new Vector3(0f, 3.22f, 0f), 0.82f, 0.82f, 0.10f, 12, vent);

            // Side compressor module + copper heat-exchanger manifold pipes
            b.Box(new Vector3(1.38f, 0.72f, 0f), new Vector3(0.76f, 0.82f, 1.05f), hullWhite);
            b.Box(new Vector3(1.38f, 1.16f, 0f), new Vector3(0.82f, 0.10f, 1.12f), darkSteel);
            b.Cylinder(new Vector3(1.22f, 1.18f, 0.28f), 0.11f, 0.11f, 0.92f, 8, copper);
            b.Cylinder(new Vector3(1.22f, 1.18f, -0.28f), 0.11f, 0.11f, 0.92f, 8, copper);
            b.Box(new Vector3(0.95f, 2.04f, 0.28f), new Vector3(0.58f, 0.16f, 0.16f), copper);
            b.Box(new Vector3(0.95f, 2.04f, -0.28f), new Vector3(0.58f, 0.16f, 0.16f), copper);

            // Front access stairs
            b.Box(new Vector3(0f, 0.10f, 1.88f), new Vector3(0.78f, 0.18f, 0.36f), concrete);
            b.Box(new Vector3(0f, 0.22f, 1.66f), new Vector3(0.74f, 0.16f, 0.30f), concrete);

            _atmoGen90 = b.Build("AtmosphereGenerator90");
            return _atmoGen90;
        }

        /// <summary>2. Oxygen Generation Plant — triple ribbed cryo-tanks, steel gantry bridge &amp; windowed control booth.</summary>
        public static AssetMesh OxygenGenerator90()
        {
            if (_oxyGen90 != null && _oxyGen90.Mesh != null) return _oxyGen90;
            var b = new MeshBuilder();
            int concrete = b.Col(new Color(0.45f, 0.47f, 0.50f), 0.10f);
            int darkSteel = b.Col(new Color(0.24f, 0.28f, 0.34f), 0.24f);
            int tankWhite = b.Col(new Color(0.86f, 0.89f, 0.92f), 0.28f);
            int emerald = b.Col(new Color(0.18f, 0.66f, 0.44f), 0.32f);
            int pipeSteel = b.Col(new Color(0.58f, 0.62f, 0.68f), 0.36f);
            int glass = b.Col(new Color(0.16f, 0.28f, 0.38f), 0.68f);

            // Grounded concrete pad with steel safety curb (y = 0..0.28)
            b.Box(new Vector3(0f, 0.11f, 0f), new Vector3(3.45f, 0.22f, 2.55f), concrete);
            b.Box(new Vector3(0f, 0.24f, 0f), new Vector3(3.25f, 0.08f, 2.35f), darkSteel);

            // 3 vertical ribbed cryo-O2 tanks along the rear
            float[] tx = { -0.96f, 0f, 0.96f };
            for (int i = 0; i < 3; i++)
            {
                float x = tx[i];
                b.Cylinder(new Vector3(x, 0.26f, -0.35f), 0.44f, 0.42f, 0.16f, 10, darkSteel);
                b.Cylinder(new Vector3(x, 0.40f, -0.35f), 0.38f, 0.38f, 1.72f, 12, tankWhite);
                b.Cylinder(new Vector3(x, 1.12f, -0.35f), 0.40f, 0.40f, 0.24f, 12, emerald);
                b.Cylinder(new Vector3(x, 1.78f, -0.35f), 0.40f, 0.40f, 0.08f, 12, darkSteel);
                b.Ellipsoid(new Vector3(x, 2.12f, -0.35f), new Vector3(0.38f, 0.20f, 0.38f), 6, 10, tankWhite);
                b.Cylinder(new Vector3(x, 2.30f, -0.35f), 0.09f, 0.09f, 0.18f, 6, pipeSteel);
            }

            // Overhead manifold pipe header linking all 3 tanks
            b.Box(new Vector3(0f, 2.40f, -0.35f), new Vector3(2.12f, 0.11f, 0.11f), pipeSteel);
            b.Box(new Vector3(0f, 1.62f, -0.35f), new Vector3(2.10f, 0.09f, 0.14f), darkSteel);

            // Front-left windowed control booth
            b.Box(new Vector3(-0.75f, 0.72f, 0.58f), new Vector3(1.22f, 0.92f, 0.82f), tankWhite);
            b.Box(new Vector3(-0.75f, 1.21f, 0.58f), new Vector3(1.30f, 0.09f, 0.90f), darkSteel);
            b.Box(new Vector3(-0.75f, 0.84f, 1.00f), new Vector3(0.76f, 0.34f, 0.05f), glass);
            b.Box(new Vector3(-0.75f, 1.06f, 1.00f), new Vector3(0.86f, 0.07f, 0.06f), emerald);

            // Front-right horizontal electrolysis compressor drum + connecting pipe
            b.Box(new Vector3(0.78f, 0.54f, 0.58f), new Vector3(1.10f, 0.52f, 0.62f), darkSteel);
            b.Box(new Vector3(0.78f, 0.86f, 0.58f), new Vector3(0.92f, 0.14f, 0.44f), pipeSteel);
            b.Box(new Vector3(0.78f, 0.86f, 0.12f), new Vector3(0.14f, 0.14f, 0.58f), pipeSteel);

            _oxyGen90 = b.Build("OxygenGenerator90");
            return _oxyGen90;
        }

        /// <summary>3. Atmospheric Water Condenser — recessed stone/concrete water basin beneath a 4-strut louvered collector tower.</summary>
        public static AssetMesh WaterGenerator90()
        {
            if (_waterGen90 != null && _waterGen90.Mesh != null) return _waterGen90;
            var b = new MeshBuilder();
            int concrete = b.Col(new Color(0.46f, 0.48f, 0.50f), 0.10f);
            int darkSteel = b.Col(new Color(0.24f, 0.28f, 0.34f), 0.24f);
            int steel = b.Col(new Color(0.74f, 0.78f, 0.83f), 0.32f);
            int water = b.Col(new Color(0.14f, 0.56f, 0.86f), 0.62f);
            int blueTrim = b.Col(new Color(0.18f, 0.46f, 0.76f), 0.34f);

            // Octagonal concrete basin rim + shimmering water pool surface
            b.Cylinder(new Vector3(0f, 0f, 0f), 1.75f, 1.68f, 0.58f, 8, concrete);
            b.Cylinder(new Vector3(0f, 0.54f, 0f), 1.40f, 1.40f, 0.08f, 8, water);
            // Outer rim curb segments (8 low walls around the pool)
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                b.Box(new Vector3(Mathf.Cos(a) * 1.54f, 0.62f, Mathf.Sin(a) * 1.54f), new Vector3(0.42f, 0.16f, 0.42f), darkSteel);
            }

            // Central condenser column + 4 support pillars rising from the basin
            b.Cylinder(new Vector3(0f, 0.52f, 0f), 0.42f, 0.32f, 1.48f, 10, steel);
            b.Cylinder(new Vector3(0f, 1.15f, 0f), 0.48f, 0.48f, 0.22f, 10, blueTrim);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                b.Box(new Vector3(ca * 0.86f, 1.18f, sa * 0.86f), new Vector3(0.14f, 1.32f, 0.14f), darkSteel);
            }

            // Multi-tiered louvered vapor collector canopy
            b.Cylinder(new Vector3(0f, 1.82f, 0f), 0.52f, 1.28f, 0.34f, 10, steel);
            b.Cylinder(new Vector3(0f, 2.16f, 0f), 1.28f, 1.18f, 0.12f, 10, darkSteel);
            b.Cylinder(new Vector3(0f, 2.28f, 0f), 0.96f, 0.52f, 0.24f, 10, steel);
            b.Cylinder(new Vector3(0f, 2.52f, 0f), 0.24f, 0.12f, 0.22f, 8, blueTrim);

            // Side filtration pump house with pipe feeding into basin
            b.Box(new Vector3(1.48f, 0.56f, 0f), new Vector3(0.68f, 0.84f, 0.92f), steel);
            b.Box(new Vector3(1.48f, 1.02f, 0f), new Vector3(0.74f, 0.08f, 0.98f), darkSteel);
            b.Box(new Vector3(1.06f, 0.72f, 0f), new Vector3(0.45f, 0.14f, 0.14f), blueTrim);

            _waterGen90 = b.Build("WaterGenerator90");
            return _waterGen90;
        }

        /// <summary>4. Solar Power Array — articulated pedestal with tilted 2x3 silver-framed photovoltaic wings &amp; battery inverter.</summary>
        public static AssetMesh SolarStation90()
        {
            if (_solarStation90 != null && _solarStation90.Mesh != null) return _solarStation90;
            var b = new MeshBuilder();
            int concrete = b.Col(new Color(0.46f, 0.48f, 0.50f), 0.10f);
            int darkSteel = b.Col(new Color(0.24f, 0.28f, 0.34f), 0.24f);
            int frame = b.Col(new Color(0.78f, 0.82f, 0.87f), 0.34f);
            int cell = b.Col(new Color(0.08f, 0.18f, 0.44f), 0.64f);
            int amber = b.Col(new Color(0.92f, 0.64f, 0.16f), 0.46f);

            // Grounded concrete pad (y = 0..0.22)
            b.Box(new Vector3(0f, 0.11f, 0f), new Vector3(3.4f, 0.22f, 2.6f), concrete);

            // Rear transformer & lithium battery bank with cooling ribs and amber status bar
            b.Box(new Vector3(0f, 0.54f, -0.78f), new Vector3(1.55f, 0.66f, 0.64f), darkSteel);
            b.Box(new Vector3(0f, 0.89f, -0.78f), new Vector3(1.62f, 0.06f, 0.70f), frame);
            b.Box(new Vector3(0f, 0.72f, -0.45f), new Vector3(0.46f, 0.09f, 0.04f), amber);
            b.Box(new Vector3(-0.55f, 0.54f, -1.11f), new Vector3(0.28f, 0.44f, 0.06f), frame);
            b.Box(new Vector3(0.55f, 0.54f, -1.11f), new Vector3(0.28f, 0.44f, 0.06f), frame);

            // Dual articulated tracking pedestals
            b.Cylinder(new Vector3(-0.92f, 0.20f, 0.22f), 0.22f, 0.16f, 0.96f, 8, darkSteel);
            b.Cylinder(new Vector3(0.92f, 0.20f, 0.22f), 0.22f, 0.16f, 0.96f, 8, darkSteel);
            b.Box(new Vector3(0f, 1.16f, 0.22f), new Vector3(2.35f, 0.14f, 0.16f), darkSteel);

            // Stepped tilted 2x3 photovoltaic panel array (higher at back -Z, lower at front +Z -> realistic sun tilt!)
            float[] px = { -1.04f, 0f, 1.04f };
            for (int row = 0; row < 2; row++)
            {
                float rz = row == 0 ? -0.18f : 0.62f;
                float ry = row == 0 ? 1.56f : 1.24f; // ~22-degree visual sun angle!
                b.Box(new Vector3(0f, ry - 0.08f, rz), new Vector3(3.16f, 0.08f, 0.74f), frame);
                for (int col = 0; col < 3; col++)
                {
                    b.Box(new Vector3(px[col], ry, rz), new Vector3(0.94f, 0.06f, 0.66f), frame);
                    b.Box(new Vector3(px[col], ry + 0.035f, rz), new Vector3(0.84f, 0.025f, 0.56f), cell);
                }
            }

            _solarStation90 = b.Build("SolarStation90");
            return _solarStation90;
        }

        /// <summary>5. Exotic Mineral Drill Rig — recessed borehole pit, tapered lattice steel derrick, rotary drill &amp; ore hopper.</summary>
        public static AssetMesh ExoticMine90()
        {
            if (_exoticMine90 != null && _exoticMine90.Mesh != null) return _exoticMine90;
            var b = new MeshBuilder();
            int concrete = b.Col(new Color(0.42f, 0.44f, 0.47f), 0.10f);
            int darkPit = b.Col(new Color(0.08f, 0.09f, 0.11f), 0.08f);
            int steel = b.Col(new Color(0.56f, 0.60f, 0.66f), 0.30f);
            int darkSteel = b.Col(new Color(0.22f, 0.25f, 0.30f), 0.24f);
            int hazard = b.Col(new Color(0.88f, 0.66f, 0.14f), 0.28f);
            int crystal = b.Col(new Color(0.28f, 0.86f, 0.98f), 0.62f);
            int cabin = b.Col(new Color(0.80f, 0.83f, 0.86f), 0.24f);

            // Heavy concrete pad + dark borehole pit collar
            b.Box(new Vector3(0f, 0.14f, 0f), new Vector3(3.4f, 0.28f, 3.2f), concrete);
            b.Cylinder(new Vector3(-0.22f, 0.24f, 0f), 0.66f, 0.66f, 0.10f, 10, hazard);
            b.Cylinder(new Vector3(-0.22f, 0.28f, 0f), 0.48f, 0.48f, 0.08f, 10, darkPit);

            // Tapered 4-leg industrial lattice derrick (wider at base, narrower at crown)
            for (int tier = 0; tier < 3; tier++)
            {
                float y0 = 0.28f + tier * 0.85f;
                float r = Mathf.Lerp(0.82f, 0.48f, tier / 2.5f);
                for (int c = 0; c < 4; c++)
                {
                    float sx = (c % 2 == 0) ? -r : r;
                    float sz = (c < 2) ? -r : r;
                    b.Box(new Vector3(-0.22f + sx, y0 + 0.42f, sz), new Vector3(0.14f, 0.88f, 0.14f), steel);
                }
                // Horizontal cross-bracing ring per tier
                float span = r * 2f + 0.12f;
                b.Box(new Vector3(-0.22f, y0 + 0.82f, r), new Vector3(span, 0.10f, 0.10f), darkSteel);
                b.Box(new Vector3(-0.22f, y0 + 0.82f, -r), new Vector3(span, 0.10f, 0.10f), darkSteel);
                b.Box(new Vector3(-0.22f + r, y0 + 0.82f, 0f), new Vector3(0.10f, 0.10f, span), darkSteel);
                b.Box(new Vector3(-0.22f - r, y0 + 0.82f, 0f), new Vector3(0.10f, 0.10f, span), darkSteel);
            }
            // Derrick crown block + central rotary drill column
            b.Box(new Vector3(-0.22f, 2.94f, 0f), new Vector3(1.18f, 0.22f, 1.18f), hazard);
            b.Cylinder(new Vector3(-0.22f, 0.28f, 0f), 0.13f, 0.13f, 2.75f, 8, darkSteel);
            b.Cylinder(new Vector3(-0.22f, 1.32f, 0f), 0.28f, 0.28f, 0.42f, 8, hazard);

            // Side ore chute + heavy steel hopper brimming with glowing exotic crystal ore
            b.Box(new Vector3(0.55f, 0.82f, 0.42f), new Vector3(0.75f, 0.14f, 0.34f), darkSteel);
            b.Box(new Vector3(1.12f, 0.56f, 0.48f), new Vector3(0.92f, 0.58f, 0.92f), darkSteel);
            b.Ellipsoid(new Vector3(1.06f, 0.88f, 0.44f), new Vector3(0.28f, 0.22f, 0.24f), 5, 7, crystal);
            b.Ellipsoid(new Vector3(1.26f, 0.84f, 0.58f), new Vector3(0.20f, 0.16f, 0.22f), 5, 6, crystal);

            // Operator control cabin on the rear-right corner
            b.Box(new Vector3(1.10f, 0.72f, -0.78f), new Vector3(0.88f, 0.88f, 0.88f), cabin);
            b.Box(new Vector3(1.10f, 1.20f, -0.78f), new Vector3(0.96f, 0.08f, 0.96f), darkSteel);

            _exoticMine90 = b.Build("ExoticMine90");
            return _exoticMine90;
        }

        /// <summary>6. Unmanned Reconnaissance Rover / Probe — 6-wheel Mars rover with gold foil body, solar wings, camera mast &amp; dish.</summary>
        public static AssetMesh UnmannedProbe90()
        {
            if (_probe90 != null && _probe90.Mesh != null) return _probe90;
            var b = new MeshBuilder();
            int gold = b.Col(new Color(0.84f, 0.64f, 0.18f), 0.52f);
            int white = b.Col(new Color(0.88f, 0.90f, 0.94f), 0.28f);
            int dark = b.Col(new Color(0.18f, 0.20f, 0.24f), 0.20f);
            int solar = b.Col(new Color(0.08f, 0.20f, 0.48f), 0.62f);
            int cyan = b.Col(new Color(0.28f, 0.84f, 1.0f), 0.65f);

            // 6 grounded rover wheels + rocker-bogie suspension struts
            float[] wz = { -0.58f, 0f, 0.58f };
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box(new Vector3(s * 0.56f, 0.34f, 0f), new Vector3(0.07f, 0.07f, 1.22f), dark);
                for (int i = 0; i < 3; i++)
                {
                    b.Box(new Vector3(s * 0.56f, 0.24f, wz[i]), new Vector3(0.06f, 0.22f, 0.06f), white);
                    b.Cylinder(new Vector3(s * 0.62f, 0.0f, wz[i]), 0.16f, 0.16f, 0.14f, 8, dark);
                }
            }

            // Gold thermal-foil electronics chassis + white top deck
            b.Box(new Vector3(0f, 0.54f, 0f), new Vector3(0.86f, 0.36f, 1.26f), gold);
            b.Box(new Vector3(0f, 0.74f, 0f), new Vector3(0.92f, 0.06f, 1.32f), white);

            // Twin unfolded side solar wings
            b.Box(new Vector3(-1.02f, 0.74f, 0f), new Vector3(1.06f, 0.05f, 0.78f), white);
            b.Box(new Vector3(-1.02f, 0.77f, 0f), new Vector3(0.96f, 0.02f, 0.68f), solar);
            b.Box(new Vector3(1.02f, 0.74f, 0f), new Vector3(1.06f, 0.05f, 0.78f), white);
            b.Box(new Vector3(1.02f, 0.77f, 0f), new Vector3(0.96f, 0.02f, 0.68f), solar);

            // Front stereoscopic camera mast + glowing cyan optical sensor
            b.Cylinder(new Vector3(0f, 0.76f, 0.42f), 0.06f, 0.05f, 0.72f, 6, white);
            b.Box(new Vector3(0f, 1.52f, 0.44f), new Vector3(0.38f, 0.18f, 0.20f), white);
            b.Box(new Vector3(-0.09f, 1.52f, 0.55f), new Vector3(0.08f, 0.08f, 0.04f), cyan);
            b.Box(new Vector3(0.09f, 1.52f, 0.55f), new Vector3(0.08f, 0.08f, 0.04f), cyan);

            // Rear parabolic high-gain dish antenna
            b.Cylinder(new Vector3(0f, 0.76f, -0.36f), 0.05f, 0.05f, 0.36f, 6, dark);
            b.Cylinder(new Vector3(0f, 1.12f, -0.36f), 0.10f, 0.38f, 0.18f, 10, white);
            b.Cylinder(new Vector3(0f, 1.24f, -0.36f), 0.03f, 0.03f, 0.18f, 6, gold);

            _probe90 = b.Build("UnmannedProbe90");
            return _probe90;
        }
    }
}
