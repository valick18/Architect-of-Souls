using UnityEngine;
using VillageLife.Villagers;

namespace VillageLife.Buildings
{
    /// <summary>
    /// «Зазирнути всередину»: the god looks into one building. While PeekBuildingId is set, that building's view cuts
    /// away its roof and upper walls (BuildingView.Peek) and the people sleeping in it are drawn lying on their
    /// sleeping places inside the footprint instead of being hidden (VillagerView asks TryGetInsideSpot).
    /// Set by the building window (BuildingPanel); cleared when the window closes or another building is chosen.
    /// </summary>
    public static class HousePeek
    {
        /// <summary>Id of the building the god looks into, -1 = none.</summary>
        public static int PeekBuildingId = -1;

        /// <summary>Walls are cut at this height above the model origin (local units of the model mesh).</summary>
        public const float CutHeight = 1.05f;

        /// <summary>Horizontal faces inside the walls are kept only below this height (the floor), so solid wall
        /// blocks and inner boxes do not hide the room.</summary>
        public const float FloorKeepHeight = 0.32f;

        static BuildingView _cached;

        public static bool IsPeeking(int buildingId) => buildingId >= 0 && buildingId == PeekBuildingId;

        public static void Clear() => PeekBuildingId = -1;

        /// <summary>Buildings with walls and a roof that can be looked into (not fields, pens, wells or hives).</summary>
        public static bool CanPeek(BuildingData b)
        {
            if (b == null || b.Burned || b.UnderConstruction || !b.Usable) return false;
            // Stage 33 (report: «певні будинки зрізати не потрібно, наприклад криниця чи вежа»): only buildings with a room
            // inside open up; wells, towers, mills, the shrine, fields, pens and hives are never cut
            switch (b.Type)
            {
                case BuildingType.Hut: case BuildingType.Storehouse: case BuildingType.Granary: case BuildingType.Workshop:
                case BuildingType.Smithy: case BuildingType.Tavern: case BuildingType.Barn: case BuildingType.Bakery:
                case BuildingType.Dairy: case BuildingType.Smokehouse: case BuildingType.Pantry: case BuildingType.Winery:
                case BuildingType.School:
                    return true;
            }
            return false;
        }

        /// <summary>Top of the floor inside the model (hut 0.15, wooden house 0.2, stone house 0.25).</summary>
        public static float FloorHeight(BuildingData b)
        {
            if (b == null) return 0.05f;
            if (b.Type != BuildingType.Hut) return 0.05f;
            return b.Level >= 3 ? 0.25f : b.Level == 2 ? 0.2f : 0.15f;
        }

        /// <summary>Sleeping place number slot inside the building (local space of the BuildingView). The body lies along
        /// the local x axis (feet at +x), the places are side by side along z, inside every house shape.</summary>
        public static Vector3 BedLocal(BuildingData b, int slot)
        {
            int n = Mathf.Max(0, slot);
            float z = ((n % 5) - 2) * 0.45f + ((n / 5) % 2) * 0.22f;
            return new Vector3(0.8f, FloorHeight(b), z);
        }

        /// <summary>The view of a building by id (cached; null when it has none).</summary>
        public static BuildingView ViewOf(int buildingId)
        {
            if (buildingId < 0) return null;
            if (_cached != null && _cached.Data != null && _cached.Data.Id == buildingId) return _cached;
            _cached = null;
            var all = BuildingView.All;
            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];
                if (v != null && v.Data != null && v.Data.Id == buildingId) { _cached = v; break; }
            }
            return _cached;
        }

        /// <summary>True when this villager sleeps in the building the god looks into and its roof is off now: then
        /// position / forward are the world point and the facing of the sleeping place.</summary>
        public static bool TryGetInsideSpot(VillagerData d, out Vector3 position, out Vector3 forward)
        {
            position = Vector3.zero;
            forward = Vector3.forward;
            if (PeekBuildingId < 0 || d == null || d.HomeBuildingId != PeekBuildingId) return false;
            if (!d.Alive || d.Carried || d.Possessed || d.Action != ActionType.Sleep || d.Phase != ActionPhase.Performing) return false;
            var view = ViewOf(PeekBuildingId);
            if (view == null || view.Data == null || !view.PeekShown) return false;
            int slot = view.Data.Residents.IndexOf(d.Id);
            if (slot < 0) slot = Mathf.Abs(d.Id) % 5;
            var t = view.transform;
            position = t.TransformPoint(BedLocal(view.Data, slot));
            forward = t.forward;
            return true;
        }

        /// <summary>True when the sleeper is shown inside the opened building (VillagerView must not hide it).</summary>
        public static bool ShowsSleeperInside(VillagerData d) => TryGetInsideSpot(d, out _, out _);
    }
}
