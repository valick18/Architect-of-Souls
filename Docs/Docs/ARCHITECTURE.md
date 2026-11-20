# Architecture decisions (Stage 1)

**ADR-1 Planet-first world.** The world is one icosphere planet (radius 600 u) split into 20 region chunks (icosahedron faces, 4096 flat-shaded triangles each, one sub-mesh per biome, MeshCollider). The design doc's "island" becomes a region of this planet, so the planet is one continuous world, never separate levels.

**ADR-2 Positions are unit directions.** Simulation stores positions as unit vectors from the planet centre. Movement = great-circle rotation (`SphericalMath`). No seams, no poles special-casing, curvature is native.

**ADR-3 No NavMesh in Stage 1.** Unity NavMesh assumes a global up axis and cannot bake a sphere. Villagers walk geodesics and validate against `PlanetData` (water = blocked). Stage 3 adds local grid A* per settlement (tangent-plane patch) for obstacles and buildings.

**ADR-4 Simulation separated from visuals.** `VillagerData` / `SettlementData` are plain serializable classes. `VillagerBrain` mutates data on fixed ticks. `VillagerView` only reads data, interpolates between ticks and animates. A settlement can be fully simulated with no GameObjects.

**ADR-5 Fixed simulation ticks.** `SimulationTime`: 0.5 game-minute ticks, 2 game-minutes per real second at 1x (day = 12 real min, 7-day seasons, 28-day year), speeds 0/1/2/4/8, max 64 ticks/frame. Independent of FPS (verified by self-check).

**ADR-6 Global simulation, local detail.** Every villager on the planet is ticked every tick. Distance only switches visual detail (`SimulationDetail` Full / Simplified / Aggregated; non-Full settlements hide their GameObjects). Aggregated population models are planned for Stage 4+ when per-agent cost grows.

**ADR-7 One continuous camera.** `PlanetCamera` state = focus direction + altitude + heading (parallel-transported, so no pole flip). Pitch derives from altitude: top-down from orbit, ~45 deg near ground. Planet/Region/Settlement are altitude bands of the same camera; long flights rise and descend automatically.

**ADR-8 Real day/night.** One directional sun orbits once per day with seasonal declination; each settlement has its own local solar time.

**ADR-9 Input facade.** `InputService` wraps the Input System package (or legacy input) and stores bindings as data, so rebinding is a data change.

**ADR-10 Temporary art.** Villagers, trees and rocks are built from built-in primitives with cached instanced materials. A `Resources/VL_Lit.mat` keeps the URP Lit shader in player builds.

**ADR-11 IMGUI for Stage 1 UI.** Functional, zero setup. Migration to UI Toolkit is planned for the polish stage.

**No DOTS/ECS**: not needed at the current scale (target 20-30 active villagers).
