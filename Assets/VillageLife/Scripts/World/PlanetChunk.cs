using UnityEngine;

namespace VillageLife.World
{
    /// <summary>One of the 20 icosahedron-face regions of the planet. Unit of culling, terrain rebuilds and future streaming/LOD.</summary>
    public sealed class PlanetChunk : MonoBehaviour
    {
        public int RegionIndex;
        public MeshRenderer Renderer;
        /// <summary>Icosahedron vertex indices of this face (PlanetBuilder), used to rebuild the region after terrain edits.</summary>
        public int CornerA, CornerB, CornerC;
        /// <summary>Subdivisions per face edge the chunk was built with.</summary>
        public int Resolution;
    }
}
