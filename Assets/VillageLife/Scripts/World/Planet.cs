using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.World
{
    /// <summary>Scene-side planet: owns the generated chunks and answers physical ground queries.</summary>
    public sealed class Planet : MonoBehaviour
    {
        public static Planet Instance { get; private set; }
        public PlanetSettings Settings { get; private set; }
        public PlanetData Data { get; private set; }
        readonly List<PlanetChunk> _chunks = new List<PlanetChunk>();
        public IReadOnlyList<PlanetChunk> Chunks => _chunks;

        public Vector3 Center => transform.position;

        public void Initialize(PlanetSettings settings, PlanetData data)
        {
            Settings = settings;
            Data = data;
            Instance = this;
        }

        internal void AddChunk(PlanetChunk chunk) => _chunks.Add(chunk);

        /// <summary>
        /// Raised after terrain chunks were regenerated because of terrain edits: (centre direction, radius in
        /// world units). radius = float.PositiveInfinity means the whole planet was rebuilt.
        /// </summary>
        public event Action<Vector3, float> TerrainChanged;

        internal void RaiseTerrainChanged(Vector3 center, float radius)
        {
            var handler = TerrainChanged;
            if (handler == null) return;
            try { handler(center, radius); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Regenerates mesh + collider of every chunk the edit cap (centre direction, radius in world units) can touch.</summary>
        public static void RebuildRegions(Planet planet, Vector3 center, float radius) => PlanetBuilder.RebuildRegions(planet, center, radius);

        /// <summary>Regenerates every chunk (after loading a save / starting a new game).</summary>
        public static void RebuildAll(Planet planet) => PlanetBuilder.RebuildAll(planet);

        /// <summary>Stage 30 (task part 1): a new planet from a new seed: no edits, every chunk rebuilt, everybody told.</summary>
        public void Reseed30(int seed)
        {
            if (Data == null) return;
            Data.Reseed30(seed);
            ReplaceTerrainEdits(null);
            PlanetBuilder.RebuildAll(this);
            RaiseTerrainChanged(Vector3.up, float.PositiveInfinity);
        }

        /// <summary>Stage 90: non-blocking async reseed that yields across frames so the Warp Tunnel never freezes!</summary>
        public System.Collections.IEnumerator Reseed30Async90(int seed)
        {
            if (Data == null) yield break;
            Data.Reseed30(seed);
            Data.LoadEdits(null, null, 0);
            yield return PlanetBuilder.RebuildAllAsync90(this);
        }

        /// <summary>Stage 30: the climate changed (another star): the biome colours are drawn again.</summary>
        public void Recolor30()
        {
            PlanetBuilder.RebuildAll(this);
            RaiseTerrainChanged(Vector3.up, float.PositiveInfinity);
        }

        /// <summary>Adds one terrain edit and rebuilds the affected regions.</summary>
        public void AddTerrainEdit(TerrainEdit edit)
        {
            if (edit == null || Data == null) return;
            if (Data.Edits == null) Data.Edits = new List<TerrainEdit>();
            Data.Edits.Add(edit);
            PlanetBuilder.RebuildRegions(this, edit.Center, edit.Radius);
        }

        /// <summary>
        /// Replaces all terrain edits with a copy of the given list (null = none) and rebuilds the whole planet
        /// if anything was or is edited. Call BEFORE placing settlements / nature on the ground.
        /// </summary>
        public void ReplaceTerrainEdits(List<TerrainEdit> edits) => ReplaceTerrain(edits, null, 0);

        /// <summary>Stage 29: the same with the per-area store of a save (format 0 = old saves: the list is replayed).</summary>
        public void ReplaceTerrain(List<TerrainEdit> edits, List<TerrainTileRecord> tiles, int format)
        {
            if (Data == null) return;
            bool had = Data.HasEdits;
            Data.LoadEdits(edits, tiles, format);
            if (had || Data.HasEdits) PlanetBuilder.RebuildAll(this);
        }

        static readonly RaycastHit[] Hits = new RaycastHit[16];
        readonly Dictionary<int, bool> _terrainColliders = new Dictionary<int, bool>();

        /// <summary>Stage 20: true for the mesh collider of a planet chunk.</summary>
        public bool IsTerrain(Collider c)
        {
            if (c == null) return false;
            int id = c.GetHashCode();
            if (_terrainColliders.TryGetValue(id, out bool t)) return t;
            t = c.GetComponent<PlanetChunk>() != null || c.GetComponentInParent<PlanetChunk>() != null;
            _terrainColliders[id] = t;
            return t;
        }

        public Vector3 DirectionOf(Vector3 worldPos) => (worldPos - Center).normalized;

        /// <summary>Fix pack: set when a chunk collider was (re)built; the next ground query syncs physics first, so objects
        /// placed in the same frame are put on the new mesh, not on the smooth height estimate (which floats over flat faces).</summary>
        public static bool CollidersDirty;

        public Vector3 ApproxSurfacePoint(Vector3 dir)
        {
            dir.Normalize();
            return Center + dir * Data.SurfaceRadius(dir);
        }

        /// <summary>Exact ground point on the rendered mesh (raycast from above), clamped to sea level.</summary>
        public bool TryGetGround(Vector3 dir, out Vector3 point, out Vector3 normal)
        {
            dir.Normalize();
            if (CollidersDirty) { CollidersDirty = false; Physics.SyncTransforms(); }
            float top = Data.Radius + Settings.LandHeight * 2f + 20f;
            Vector3 origin = Center + dir * top;
            // Stage 20: only the planet's own ground counts (never the collider of a tree, a rock or a house), so things
            // put back on the ground after a terrain edit never hang in the air
            int count = Physics.RaycastNonAlloc(origin, -dir, Hits, top, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < count; i++)
                if (IsTerrain(Hits[i].collider) && (best < 0 || Hits[i].distance < Hits[best].distance)) best = i;
            if (best >= 0)
            {
                var hit = Hits[best];
                point = hit.point;
                normal = hit.normal;
                if ((point - Center).sqrMagnitude < Data.Radius * Data.Radius) { point = Center + dir * Data.Radius; normal = dir; }
                // Stage 24: people and houses stand on the planks of a deck or a pier over the water
                if (Walkways.TryHeight(dir, Data.Radius, out float deck) && (point - Center).magnitude < Data.Radius + deck) { point = Center + dir * (Data.Radius + deck); normal = dir; }
                // Stage 31: inside a field people stand on its soil, not on the slope buried under it
                if (Walkways.TryPlatformTop31(dir, Data.Radius, out float raised) && (point - Center).magnitude < raised) { point = Center + dir * raised; normal = dir; }
                return true;
            }
            point = ApproxSurfacePoint(dir);
            normal = dir;
            return false;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
