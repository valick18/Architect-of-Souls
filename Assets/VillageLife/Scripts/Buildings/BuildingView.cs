using System.Collections.Generic;
using UnityEngine;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.World;

namespace VillageLife.Buildings
{
    /// <summary>
    /// Visual of a building: a construction site (stakes, rope, logs) while being built, the model rising from
    /// the ground with progress, the finished model afterwards and the next level's model during an upgrade.
    /// Door faces the campfire. Trigger collider for picking / drag targets.
    /// Ground fit: the ground is sampled (raycast along the planet normal) at the centre, on the footprint ring and
    /// at the corners / edges of the foundation; the building stands on the HIGHEST sample and a foundation
    /// (stone plinth, or an earth bank for fields and pens) reaches down below the LOWEST one, so nothing is
    /// buried on the uphill side or floats on the downhill side. Re-fitted when the god edits the terrain nearby.
    /// </summary>
    public sealed partial class BuildingView : MonoBehaviour
    {
        public BuildingData Data { get; private set; }

        /// <summary>Stage 13: every live building view (villagers look for a shrine, a tavern or a smithy nearby).</summary>
        public static readonly List<BuildingView> All = new List<BuildingView>();

        /// <summary>Nearest finished, not burnt building of a type within maxDist world units (null when none).</summary>
        public static BuildingView NearestUsable(Vector3 worldPos, BuildingType type, float maxDist)
        {
            BuildingView best = null;
            float bd = maxDist * maxDist;
            for (int i = 0; i < All.Count; i++)
            {
                var v = All[i];
                if (v == null || v.Data == null || v.Data.Type != type || !v.Data.Usable || v.Data.Burned || v.Data.UnderConstruction) continue;
                float d = (v.transform.position - worldPos).sqrMagnitude;
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }
        GameObject _site, _model, _plinth, _cosmicAccent89;
        int _shownLevel = -1;
        int _shownCosmic89;
        float _timer;
        Planet _planet;
        Vector3 _up;
        Quaternion _rot;
        float _minH, _maxH;     // ground heights along the up axis (from the planet centre)
        // Stage 30: the yard of a home (fence, bench, barrel, the corner tower) reaches beyond the foundation; on a slope
        // it hung in the air on the downhill side. The yard ground is sampled too and an earth bank fills under it.
        GameObject _yard30;
        float _yardMinH;

        bool YardOf30(int level, out float yx, out float yz, out bool round)
        {
            yx = yz = 0f; round = false;
            if (Data == null || Data.Type != BuildingType.Hut) return false;
            int v = Mathf.Abs(Data.Id * 7 + 3) % AssetLibrary.HouseVariants;   // the same variant as the model
            if (level <= 1) { yx = yz = 2.85f; round = true; return true; }
            // Stage 40: the tower variant has its tower on the roof now (no wider yard for it)
            yx = 2.6f; yz = 2.95f;
            return true;
        }
        bool _refit;

        // Stage 18: crops on the field, goods in the store, sails / smoke / bees on workshops
        bool _plotShown;

        void AttachFoodViews()
        {
            if (_model == null || Data == null) return;
            switch (Data.Type)
            {
                case BuildingType.Farm:
                    _plotShown = Data.Crop >= 0;
                    if (_plotShown) _model.AddComponent<FieldView>().Init(Data);
                    break;
                case BuildingType.Storehouse:
                {
                    var sm = VillageLife.Core.GameRoot.Instance != null ? VillageLife.Core.GameRoot.Instance.SettlementSystem : null;
                    var s = sm != null ? sm.GetSettlement(Data.SettlementId) : null;
                    if (s != null) _model.AddComponent<StoreGoodsView>().Init(s, Data);
                    break;
                }
                case BuildingType.Windmill:
                case BuildingType.Bakery:
                case BuildingType.Dairy:
                case BuildingType.Smokehouse:
                case BuildingType.Apiary:
                case BuildingType.Pantry:
                case BuildingType.Watermill:
                case BuildingType.Winery:
                    _model.AddComponent<WorkshopFx>().Init(Data, _model.transform);
                    break;
            }
        }

        // Stage 17: construction piece by piece (log by log, stone by stone)
        ConstructionMesh _cm;
        Mesh _partial;
        int _shownPieces = -1;
        GameObject _placing, _scaffold;
        Transform _plank;
        float _placeT = -1f;
        Vector3 _placeCenter;

        const float TopOffset = 0.03f;   // foundation top above the highest ground sample
        const float BottomExtra = 0.3f;  // foundation reaches this far below the lowest sample

        public void Init(BuildingData data, Planet planet, Vector3 camp)
        {
            Data = data;
            _planet = planet;
            name = "Building_" + data.Id + "_" + data.Type;
            planet.TryGetGround(data.Position, out var p, out _);
            _up = data.Position.normalized;
            Vector3 toCamp = SphericalMath.ProjectTangent(planet.ApproxSurfacePoint(camp) - p, _up, Vector3.forward);
            // Stage 74 (report 235622): Shipyard pier (+Z) & moored ship must ALWAYS face OUT INTO THE WATER, never inland toward the town square!
            if (data.Type == BuildingType.Shipyard)
            {
                Vector3 toWater = FindWaterDirection74(planet, _up, toCamp);
                _rot = Quaternion.LookRotation(toWater, _up);
            }
            else
            {
                _rot = Quaternion.LookRotation(toCamp, _up);
            }
            if (Mathf.Abs(data.CustomYawDeg81) > 0.01f)
                _rot = _rot * Quaternion.Euler(0f, data.CustomYawDeg81, 0f);
            data.HeadingDeg = data.CustomYawDeg81;
            float foot = BuildingCatalog.Footprint(data.Type);
            var col = gameObject.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = foot;
            col.center = new Vector3(0f, 1.5f, 0f);
            planet.TerrainChanged += HandleTerrainChanged;
            if (!All.Contains(this)) All.Add(this);
            _timer = (data.Id % 16) * 0.04f;   // Stage 68: stagger Refresh() across frames!
            Fit();
            Refresh();
        }

        void OnDestroy()
        {
            if (_partial != null) Destroy(_partial);
            All.Remove(this);
            if (_planet != null) _planet.TerrainChanged -= HandleTerrainChanged;
            if (Data != null) Walkways.RemovePlatform31(Data.Id);   // Stage 31
        }

        void HandleTerrainChanged(Vector3 center, float radius)
        {
            if (Data == null || _planet == null) return;
            if (float.IsInfinity(radius) ||
                SphericalMath.ArcDistance(center, Data.Position, _planet.Data.Radius) < radius + BuildingCatalog.Footprint(Data.Type) + 1f)
                _refit = true;
        }

        /// <summary>Foundation shape of the model at this level: half sizes in local x / z, round or box, earth or stone.</summary>
        internal static void FoundationOf(BuildingType t, int level, out float hx, out float hz, out bool round, out bool earth)
        {
            round = false; earth = false;
            switch (t)
            {
                case BuildingType.Farm: hx = 3.60f; hz = 3.60f; earth = true; return;
                case BuildingType.Pen: hx = 5.05f; hz = 5.05f; round = true; earth = true; return;
                case BuildingType.Storehouse: hx = 2.3f; hz = 1.8f; return;
                case BuildingType.Well: hx = 1.05f; hz = 1.05f; round = true; return;
                case BuildingType.Watchtower: hx = 1.45f; hz = 1.45f; return;
                case BuildingType.Workshop: hx = 2.45f; hz = 1.9f; return;
                case BuildingType.Granary: hx = 1.8f; hz = 2.8f; return;
                case BuildingType.Shrine: hx = 1.7f; hz = 2.2f; return;   // Stage 31: the church stands on a long stone plinth
                case BuildingType.Smithy: hx = 2.45f; hz = 1.95f; return;
                case BuildingType.Tavern: hx = 3.35f; hz = 3.4f; return;   // Stage 32: the base and the terrace in front
                case BuildingType.Barn: hx = 2.95f; hz = 2.35f; return;
                case BuildingType.Windmill: hx = 1.9f; hz = 1.9f; round = true; return;   // Stage 18
                case BuildingType.Watermill: hx = 2.3f; hz = 1.9f; return;   // Stage 21
                case BuildingType.Winery: hx = 2.4f; hz = 1.9f; return;
                case BuildingType.School: hx = 2.45f; hz = 1.95f; return;   // Fix pack 6B
                case BuildingType.Hospital: hx = 2.65f; hz = 2.15f; return;   // Stage 70
                case BuildingType.Library: hx = 2.60f; hz = 2.05f; return;    // Stage 70
                case BuildingType.Garden: hx = 2.85f; hz = 2.25f; return;   // Stage 27
                case BuildingType.Bakery: hx = 2.45f; hz = 1.95f; return;
                case BuildingType.Dairy: hx = 2.3f; hz = 1.85f; return;
                case BuildingType.Smokehouse: hx = 1.6f; hz = 1.5f; return;
                case BuildingType.Apiary: hx = 3.0f; hz = 2.4f; earth = true; return;
                case BuildingType.Pantry: hx = 2.3f; hz = 1.8f; return;
                case BuildingType.Coop: hx = 1.45f; hz = 1.85f; earth = true; return;
                case BuildingType.Castle: hx = 4.35f; hz = 4.35f; return;
                case BuildingType.ClayPit: hx = 2.4f; hz = 2.1f; earth = true; return;
                case BuildingType.Brickworks: hx = 2.5f; hz = 2.1f; return;
                case BuildingType.SandQuarry: hx = 2.4f; hz = 2.1f; earth = true; return;
                case BuildingType.Glassworks: hx = 2.5f; hz = 2.1f; return;
                case BuildingType.Spaceport: hx = 4.2f; hz = 4.2f; return;
                case BuildingType.OilRig: hx = 2.8f; hz = 2.5f; return;
                case BuildingType.Refinery: hx = 3.4f; hz = 2.9f; return;
                case BuildingType.BatteryFactory: hx = 3.0f; hz = 2.6f; return;
                case BuildingType.LandingPad:
                case BuildingType.CarPad: hx = 3.2f; hz = 3.2f; return;
                case BuildingType.SteelMill: hx = 2.7f; hz = 2.2f; return;
                case BuildingType.ConcretePlant: hx = 2.7f; hz = 2.25f; return;
                case BuildingType.WoodYard: hx = 2.35f; hz = 1.95f; earth = true; return;
                case BuildingType.MaterialYard: hx = 2.85f; hz = 2.35f; return;
                case BuildingType.Shipyard: hx = 2.85f; hz = 2.45f; return;
                case BuildingType.CopperMine:
                case BuildingType.IronMine:
                case BuildingType.GoldSilverMine: hx = 2.65f; hz = 2.25f; earth = true; return;
                case BuildingType.Mint: hx = 2.45f; hz = 2.05f; return;
            }
            if (level >= 4) { hx = 2.65f; hz = 2.25f; return; }
            if (level >= 3) { hx = 2.5f; hz = 2.1f; return; }
            if (level >= 2) { hx = 2.35f; hz = 1.95f; return; }
            hx = 2.1f; hz = 2.1f; round = true;
        }

        /// <summary>Samples the ground and places the building on the highest point; rebuilds foundation and site.</summary>
        void Fit()
        {
            Walkways.IgnorePlatforms31 = true;   // Stage 31: the foundation is fitted to the bare ground (not to a field top)
            try { FitOnGround(); }
            finally { Walkways.IgnorePlatforms31 = false; }
            // Stage 31 + Stage 47: raised floors of Farm, Pen and Coop register their top surface so villagers & animals never sink into the slab
            if (_planet != null)
            {
                if (Data.Type == BuildingType.Farm)
                    Walkways.SetPlatform31(Data.Id, _up, _rot * Vector3.right, _rot * Vector3.forward, FieldHalf31, FieldHalf31,
                                           _maxH + TopOffset + FieldTop31);
                else if (Data.Type == BuildingType.Pen)
                    Walkways.SetPlatform31(Data.Id, _up, _rot * Vector3.right, _rot * Vector3.forward, 3.45f, 3.45f,
                                           _maxH + TopOffset + 0.14f);
                else if (Data.Type == BuildingType.Coop)
                    Walkways.SetPlatform31(Data.Id, _up, _rot * Vector3.right, _rot * Vector3.forward, 1.45f, 1.85f,
                                           _maxH + TopOffset + 0.10f);
            }
        }

        const float FieldHalf31 = 3.75f;   // the soil slab of AssetLibrary.FarmPlot (3.8) a little inside the fence
        const float FieldTop31 = 0.13f;    // the slab top (0.1) and half the furrows (0.18)

        void FitOnGround()
        {
            int level = Mathf.Max(1, Data.UnderConstruction ? Data.TargetLevel : Data.Level);
            FoundationOf(Data.Type, level, out float hx, out float hz, out bool round, out _);
            float foot = BuildingCatalog.Footprint(Data.Type);
            Vector3 center = _planet.Center;
            Vector3 right = _rot * Vector3.right, fwd = _rot * Vector3.forward;
            _planet.TryGetGround(_up, out var g0, out _);
            Vector3 basePoint = g0;
            _minH = _maxH = Vector3.Dot(g0 - center, _up);

            void Sample(float x, float z)
            {
                Vector3 w = basePoint + right * x + fwd * z;
                _planet.TryGetGround((w - center).normalized, out var g, out _);
                float h = Vector3.Dot(g - center, _up);
                if (h < _minH) _minH = h;
                if (h > _maxH) _maxH = h;
            }

            const int ring = 12;
            for (int i = 0; i < ring; i++)
            {
                float a = i * Mathf.PI * 2f / ring;
                Sample(Mathf.Cos(a) * foot, Mathf.Sin(a) * foot);
            }
            if (round)
            {
                for (int i = 0; i < 8; i++)
                {
                    float a = (i + 0.5f) * Mathf.PI * 0.25f;
                    Sample(Mathf.Cos(a) * hx, Mathf.Sin(a) * hx);
                }
            }
            else
            {
                for (int ix = -1; ix <= 1; ix++)
                    for (int iz = -1; iz <= 1; iz++)
                        if (ix != 0 || iz != 0) Sample(ix * hx, iz * hz);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.4f;
                Sample(Mathf.Cos(a) * hx * 0.5f, Mathf.Sin(a) * hz * 0.5f);
            }

            // Stage 30: the yard: its lowest ground decides how deep the earth bank under it goes (the house keeps its height)
            _yardMinH = _minH;
            if (YardOf30(level, out float yx, out float yz, out bool yRound))
            {
                float keepMin = _minH, keepMax = _maxH;
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI * 2f / 16f;
                    Sample(Mathf.Cos(a) * yx, Mathf.Sin(a) * yz);
                }
                if (!yRound) { Sample(yx, yz); Sample(-yx, yz); Sample(yx, -yz); Sample(-yx, -yz); }
                _yardMinH = _minH;
                _minH = keepMin;
                _maxH = keepMax;
            }
            float placeH = _maxH + TopOffset;
            // Stage 74 (report 235622): keep Shipyard dock & pier anchored right at the waterline so pilings stand in the ocean and ships float on water!
            if (Data.Type == BuildingType.Shipyard)
            {
                float sea = _planet.Data.Radius;
                placeH = Mathf.Clamp(placeH, sea + 0.06f, sea + 0.45f);
            }
            transform.SetPositionAndRotation(center + _up * placeH, _rot);
            RebuildFoundation(level);
            if (_site != null) Destroy(_site);
            _site = AssetLibrary.BuildSite(foot, Depth).Spawn("Site", transform);
            _site.SetActive(Data.UnderConstruction);
        }

        static Vector3 FindWaterDirection74(Planet planet, Vector3 up, Vector3 fallback)
        {
            if (planet == null || planet.Data == null) return fallback;
            var pd = planet.Data;
            float R = pd.Radius;
            Vector3 t1 = SphericalMath.ProjectTangent(fallback, up, Vector3.forward);
            Vector3 t2 = Vector3.Cross(up, t1).normalized;
            Vector3 waterSum = Vector3.zero;
            int hits = 0;
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                Vector3 tan = (t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a)).normalized;
                for (float dist = 3.5f; dist <= 12f; dist += 2.5f)
                {
                    Vector3 d = SphericalMath.Rotate(up, tan, dist / R);
                    if (pd.IsWater(d)) { waterSum += tan * (14f - dist); hits++; break; }
                }
            }
            if (hits > 0 && waterSum.sqrMagnitude > 1e-4f)
                return SphericalMath.ProjectTangent(waterSum, up, fallback);
            return -fallback;
        }

        bool IsBlenderBuilding74(int level)
        {
            if (Data == null) return false;
            switch (Data.Type)
            {
                case BuildingType.Spaceport:
                case BuildingType.OilRig:
                case BuildingType.Refinery:
                case BuildingType.BatteryFactory:
                case BuildingType.LandingPad:
                case BuildingType.CarPad:
                case BuildingType.Shipyard:
                case BuildingType.CopperMine:
                case BuildingType.IronMine:
                case BuildingType.GoldSilverMine:
                case BuildingType.Glassworks:
                case BuildingType.AtmosphereGenerator:
                case BuildingType.OxygenGenerator:
                case BuildingType.WaterGenerator:
                case BuildingType.SolarStation:
                case BuildingType.ExoticMine:
                    return true;
                case BuildingType.Castle:
                    return IsModernSettlement74();
                case BuildingType.School:
                    return level >= 2;
                case BuildingType.Workshop:
                    return level >= 4;
                case BuildingType.Hospital:
                    return level >= 4;
                case BuildingType.Library:
                    return level <= 1;
                default:
                    return false;
            }
        }

        bool IsModernSettlement74()
        {
            if (Data == null) return false;
            var sm = VillageLife.Core.GameRoot.Instance != null ? VillageLife.Core.GameRoot.Instance.SettlementSystem : null;
            var st = sm != null ? sm.GetSettlement(Data.SettlementId) : null;
            return st != null && VillageLife.Technologies.TechTree.Has(st, VillageLife.Technologies.TechId.Modernism);
        }

        /// <summary>Distance from the foundation top down to the lowest ground sample plus the safety margin.</summary>
        float Depth => (_maxH - _minH) + TopOffset + BottomExtra;

        void RebuildFoundation(int level)
        {
            FoundationOf(Data.Type, level, out float hx, out float hz, out bool round, out bool earth);
            if (_plinth != null) Destroy(_plinth);
            _plinth = null;
            // Stage 70 + 74: skip square plinth for Farms and water Shipyards (driven pilings); keep compact stone plinth for Mines so they NEVER float on slopes (report 141638)!
            bool skipPlinth = Data.Type == BuildingType.Farm || Data.Type == BuildingType.Shipyard;
            if (!skipPlinth)
            {
                _plinth = AssetLibrary.Plinth(hx, hz, Depth, round, earth).Spawn("Foundation", transform);
                if (!earth) Steps32(hz);   // Stage 32: steps up to a door above the ground
            }
            if (_yard30 != null) Destroy(_yard30);
            _yard30 = null;
            if (Data.Type != BuildingType.Farm && YardOf30(level, out float yx, out float yz, out bool yRound))
            {
                float bank = Mathf.Max(0f, _maxH - _yardMinH);
                _yard30 = AssetLibrary.Plinth(yx, yz, bank + TopOffset + BottomExtra, yRound, true).Spawn(bank > 0.12f ? "YardBank30" : "YardLawn40", transform);
                _yard30.transform.localPosition = new Vector3(0f, 0.012f, 0f);   // just above the ground, never in it
            }
        }

        /// <summary>
        /// Stage 32 (report «вхід вище в повітрі»): a building stands on the highest ground of its place, so on a slope its
        /// door was up to a metre above the ground in front of it, with no way up. When the ground in front of the door
        /// (the +Z side, towards the village) is more than 0.2 lower than the floor, stone steps lead down to it. They are
        /// part of the foundation (rebuilt with it).
        /// </summary>
        void Steps32(float hz)
        {
            if (_plinth == null || _planet == null || Data == null) return;
            if (Data.Type == BuildingType.Farm || Data.Type == BuildingType.Pen || Data.Type == BuildingType.Garden) return;
            Vector3 front = transform.TransformPoint(new Vector3(0f, 0f, hz + 0.55f));
            _planet.TryGetGround(_planet.DirectionOf(front), out var g, out _);
            float drop = -transform.InverseTransformPoint(g).y;
            if (drop < 0.2f || drop > 2.5f) return;
            int count = Mathf.Clamp(Mathf.RoundToInt(drop / 0.22f), 1, 8);
            float stepH = drop / (count + 1);
            var mat = VillageLife.Core.MaterialFactory.Get(new Color(0.55f, 0.53f, 0.5f), 0.1f);
            for (int i = 0; i < count; i++)
            {
                float top = -(i + 1) * stepH, bottom = -drop - 0.15f;
                float h = top - bottom;
                float z = hz + 0.18f + i * 0.34f;
                VillageLife.Core.PrimitiveFactory.Create("Step", PrimitiveType.Cube, _plinth.transform, new Vector3(0f, bottom + h * 0.5f, z), new Vector3(1.3f, h, 0.36f), mat);
            }
        }

        AssetMesh ModelFor(int level)
        {
            switch (Data.Type)
            {
                case BuildingType.Storehouse: return AssetLibrary.Storehouse();
                case BuildingType.Farm: return (Data.UnderConstruction || Data.Crop >= 0) ? AssetLibrary.FarmPlot(Data.Crop == (int)CropKind.Rice && !Data.UnderConstruction) : AssetLibrary.Farm();   // Stage 18 + 74 (report 004808): clean plowed dirt during construction, no premature crops/pumpkins!
                case BuildingType.Well: return AssetLibrary.Well();
                case BuildingType.Pen: return AssetLibrary.Pen();
                case BuildingType.Watchtower: return level >= 2 ? AssetLibrary.StoneWatchtower81() : AssetLibrary.Watchtower();
                case BuildingType.Workshop: return level >= 2 ? AssetLibrary.WorkshopEra53(level) : AssetLibrary.Workshop();
                case BuildingType.Granary: return AssetLibrary.Granary();
                case BuildingType.Shrine:
                {
                    var sm51 = VillageLife.Core.GameRoot.Instance != null ? VillageLife.Core.GameRoot.Instance.SettlementSystem : null;
                    var st51 = sm51 != null ? sm51.GetSettlement(Data.SettlementId) : null;
                    bool hasMasonry = st51 != null && Technologies.TechTree.Has(st51, Technologies.TechId.Masonry);
                    return hasMasonry ? AssetLibrary.Shrine() : AssetLibrary.ShrineWooden51();
                }
                case BuildingType.Smithy: return AssetLibrary.Smithy();
                case BuildingType.Tavern:
                {
                    // Stage 73 (report 175819): primitive rustic thatched alehouse for early/undeveloped villages; full 2-storey log tavern once Masonry is unlocked or Lv2+
                    var sm73 = VillageLife.Core.GameRoot.Instance != null ? VillageLife.Core.GameRoot.Instance.SettlementSystem : null;
                    var st73 = sm73 != null && Data != null ? sm73.GetSettlement(Data.SettlementId) : null;
                    bool developed = level >= 2 || (st73 != null && (VillageLife.Technologies.TechTree.Has(st73, VillageLife.Technologies.TechId.Masonry) || st73.Techs.Count >= 10));
                    return developed ? AssetLibrary.Tavern() : AssetLibrary.TavernPrimitive73();
                }
                case BuildingType.Barn: return AssetLibrary.Barn();
                case BuildingType.Windmill: return AssetLibrary.Windmill();   // Stage 18
                case BuildingType.Watermill: return AssetLibrary.Watermill();   // Stage 21
                case BuildingType.Winery: return AssetLibrary.Winery();
                case BuildingType.School: return Data.Level >= 3 ? AssetLibrary.SchoolLevel70(3) : Data.Level == 2 ? AssetLibrary.SchoolLevel70(2) : AssetLibrary.School();   // Fix pack 6B + Stage 70 upgrades
                case BuildingType.Hospital: return AssetLibrary.HospitalLevel70(Data.Level);   // Stage 70: 4 tiers
                case BuildingType.Library: return AssetLibrary.LibraryLevel70(Data.Level);     // Stage 70: 2 tiers
                case BuildingType.Garden: return AssetLibrary.Garden();   // Stage 27
                case BuildingType.Bakery: return AssetLibrary.Bakery();
                case BuildingType.Dairy: return AssetLibrary.Dairy();
                case BuildingType.Smokehouse: return AssetLibrary.Smokehouse();
                case BuildingType.Apiary: return AssetLibrary.Apiary();
                case BuildingType.Pantry: return AssetLibrary.Pantry();
                case BuildingType.Coop: return AssetLibrary.Coop41();
                case BuildingType.Castle: return AssetLibrary.Castle41();
                case BuildingType.ClayPit: return AssetLibrary.ClayPit46();
                case BuildingType.Brickworks: return AssetLibrary.Brickworks46();
                case BuildingType.SandQuarry: return AssetLibrary.SandQuarry46();
                case BuildingType.Glassworks: return AssetLibrary.Glassworks46();
                case BuildingType.SteelMill: return AssetLibrary.SteelMill46();
                case BuildingType.ConcretePlant: return AssetLibrary.ConcretePlant46();
                case BuildingType.WoodYard:
                {
                    if (GetComponent<WoodYardFill51>() == null) gameObject.AddComponent<WoodYardFill51>().Init(Data.SettlementId);
                    return AssetLibrary.WoodYard48();
                }
                case BuildingType.MaterialYard: return AssetLibrary.MaterialYard48();
                case BuildingType.Shipyard: return AssetLibrary.Shipyard48();
                case BuildingType.Greenhouse: return AssetLibrary.Greenhouse68();
                case BuildingType.CopperMine: return AssetLibrary.CopperMine69();
                case BuildingType.IronMine: return AssetLibrary.IronMine69();
                case BuildingType.GoldSilverMine: return AssetLibrary.GoldSilverMine69();
                case BuildingType.Mint: return AssetLibrary.Mint69();
                case BuildingType.AtmosphereGenerator: return AssetLibrary.AtmosphereGenerator90();
                case BuildingType.OxygenGenerator: return AssetLibrary.OxygenGenerator90();
                case BuildingType.WaterGenerator: return AssetLibrary.WaterGenerator90();
                case BuildingType.SolarStation: return AssetLibrary.SolarStation90();
                case BuildingType.ExoticMine: return AssetLibrary.ExoticMine90();
            }
            // Stage 13 + 41 + 45: residential architecture tiers 1..21
            int v = Mathf.Abs(Data.Id * 7 + 3) % AssetLibrary.HouseVariants;
            if (level >= 5) return AssetLibrary.HouseTier45(level, v);
            return level >= 4 ? AssetLibrary.Manor41(v) : level >= 3 ? AssetLibrary.StoneHouse(v) : AssetLibrary.Hut(level, v);
        }

        // Stage 44: real villagers (via BuildingView.TryGuardSpot34) stand guard on watchtowers instead of a static dummy prop.
        void UpdateWatchGuard41() { }

        void Update()
        {
            AnimatePlacing();
            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                bool activeWork = Data != null && (Data.UnderConstruction || Data.Burned || _refit);
                _timer = activeWork ? 0.25f : 1.0f;   // Stage 68: finished buildings only need 1 Hz refresh
                Refresh();
            }
            UpdatePeek();   // «Зазирнути всередину»: roof and upper walls cut away (BuildingView.Peek, HousePeek)
            NoteWell33();   // Stage 33: villagers drinking here draw water with the windlass
            UpdateWatchGuard41();
            if (_spaceportRocket90 != null && Data != null)
            {
                var sp = VillageLife.Rocketry.SpaceProgram74.Instance;
                var cs = VillageLife.Rocketry.ColonyStructures90.Instance;
                bool padEmpty = (sp != null && (sp.IsRocketInFlight90 || (sp.RocketsLaunched > 0 && sp.LoadProgress01 < 0.45f)))
                             || (cs != null && cs.IsPadLaunchingOrEmpty91(Data.Position));
                if (_spaceportRocket90.activeSelf == padEmpty) _spaceportRocket90.SetActive(!padEmpty);
            }
            UpdateActiveWorkFx92();
        }

        float _workFxTimer92;

        void UpdateActiveWorkFx92()
        {
            if (Data == null || !Data.Usable || Data.UnderConstruction || Data.Burned || !Data.IsActivelyWorked92) return;
            _workFxTimer92 -= Time.deltaTime;
            if (_workFxTimer92 > 0f) return;
            _workFxTimer92 = UnityEngine.Random.Range(1.1f, 1.8f);

            Vector3 up = transform.up;
            Vector3 top = transform.position + up * 2.4f;
            switch (Data.Type)
            {
                case BuildingType.Smithy:
                case BuildingType.SteelMill:
                case BuildingType.Workshop:
                case BuildingType.Mint:
                    // Warm golden-orange forge sparks when blacksmith/steelworker is actively working!
                    GestureFx.Sparkles(transform.position + up * 1.3f, up, new Color(1.0f, 0.66f, 0.16f), 5, 0.9f, 0f);
                    break;
                case BuildingType.Bakery:
                case BuildingType.Brickworks:
                case BuildingType.Glassworks:
                case BuildingType.Smokehouse:
                case BuildingType.Refinery:
                case BuildingType.BatteryFactory:
                case BuildingType.ConcretePlant:
                    // Rising chimney smoke puffs ONLY when a real worker is operating the building!
                    GestureFx.Sparkles(top, up, new Color(0.76f, 0.78f, 0.82f), 3, 0.7f, 0f);
                    break;
                case BuildingType.Spaceport:
                case BuildingType.OilRig:
                    GestureFx.Sparkles(transform.position + up * 1.8f, up, new Color(0.55f, 0.88f, 1.0f), 4, 1.0f, 0f);
                    break;
            }
        }

        GameObject _spaceportRocket90;

        void RefreshCosmicAccent89()
        {
            // Stage 90 (report_20261210_105804): removed floating glowing orbs on sticks above upgraded buildings!
            if (_cosmicAccent89 != null) { Destroy(_cosmicAccent89); _cosmicAccent89 = null; }
            _shownCosmic89 = 0;
            return;
        }

        void UnusedOldRefreshCosmicAccent89()
        {
            int clv = (Data != null && Data.Usable && !Data.UnderConstruction && !Data.Burned) ? Data.CosmicLevel89 : 0;
            if (clv == _shownCosmic89 && (_cosmicAccent89 != null || clv <= 0)) return;
            _shownCosmic89 = clv;
            if (_cosmicAccent89 != null) { Destroy(_cosmicAccent89); _cosmicAccent89 = null; }
            if (clv <= 0 || _model == null) return;

            // Compute top of model bounds in local space
            float topY = 3.2f;
            var mrs = _model.GetComponentsInChildren<MeshRenderer>();
            if (mrs != null && mrs.Length > 0)
            {
                float maxLocalY = 0f;
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] == null) continue;
                    Vector3 topWorld = mrs[i].bounds.center + _up * mrs[i].bounds.extents.magnitude * 0.72f;
                    float ly = Vector3.Dot(topWorld - transform.position, _up);
                    if (ly > maxLocalY) maxLocalY = ly;
                }
                if (maxLocalY > 0.8f) topY = Mathf.Min(maxLocalY + 0.35f, 14f);
            }

            _cosmicAccent89 = new GameObject("CosmicUpgradeAccent89");
            _cosmicAccent89.transform.SetParent(transform, false);
            _cosmicAccent89.transform.localPosition = new Vector3(0f, topY, 0f);

            Color glowCol = clv >= 3 ? new Color(0.86f, 0.42f, 1.0f)
                          : clv == 2 ? new Color(1.0f, 0.82f, 0.28f)
                                     : new Color(0.28f, 0.90f, 1.0f);
            var metalMat = VillageLife.Core.MaterialFactory.GetLit(new Color(0.74f, 0.80f, 0.88f), 0.7f, 0f);
            var coreMat = VillageLife.Core.MaterialFactory.GetLit(glowCol, 0.25f, 2.2f);

            VillageLife.Core.PrimitiveFactory.Create("Spire", PrimitiveType.Cylinder, _cosmicAccent89.transform,
                new Vector3(0f, 0.35f, 0f), new Vector3(0.14f, 0.35f, 0.14f), metalMat);
            VillageLife.Core.PrimitiveFactory.Create("Orb", PrimitiveType.Sphere, _cosmicAccent89.transform,
                new Vector3(0f, 0.82f, 0f), Vector3.one * (0.34f + clv * 0.08f), coreMat);
            if (clv >= 2)
            {
                for (int k = 0; k < clv + 1; k++)
                {
                    float a = k * Mathf.PI * 2f / (clv + 1);
                    VillageLife.Core.PrimitiveFactory.Create("Sat" + k, PrimitiveType.Sphere, _cosmicAccent89.transform,
                        new Vector3(Mathf.Cos(a) * 0.65f, 0.82f, Mathf.Sin(a) * 0.65f), Vector3.one * 0.14f, coreMat);
                }
            }
            foreach (var r in _cosmicAccent89.GetComponentsInChildren<MeshRenderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Refresh()
        {
            if (Data == null) return;
            int level = Data.UnderConstruction ? Data.TargetLevel : Data.Level;
            if (_refit) { _refit = false; Fit(); }
            if (RefreshFire()) return;   // Stage 12: charring while it burns, a charred frame afterwards
            RefreshCosmicAccent89();
            if (level != _shownLevel)
            {
                bool first = _shownLevel < 0;
                _shownLevel = level;
                if (_model != null) Destroy(_model);
                // Stage 72 + 74: Blender 5.3 high-detail FBX models with seamless procedural fallback!
            if (Data.Type == BuildingType.Spaceport)
            {
                _model = AssetLibrary.Spaceport88().Spawn("Model", transform);
                _spaceportRocket90 = AssetLibrary.SpaceportRocket90().Spawn("PadRocket90", _model.transform);
            }
            else if (Data.Type == BuildingType.OilRig)
                _model = BlenderModelLoader72.TrySpawn("Models/OilRig74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.Refinery)
                _model = BlenderModelLoader72.TrySpawn("Models/Refinery74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.BatteryFactory)
                _model = BlenderModelLoader72.TrySpawn("Models/BatteryFactory74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.LandingPad)
            {
                _model = BlenderModelLoader72.TrySpawn("Models/LandingPad74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
                // Stage 92 (report 132506): hide the blue control-tower booth on the helipad so the pad is clean & open!
                if (_model != null)
                {
                    foreach (var mf in _model.GetComponentsInChildren<MeshFilter>())
                    {
                        if (mf == null || mf.sharedMesh == null) continue;
                        var bnd = mf.sharedMesh.bounds;
                        if (bnd.max.y > 0.75f && bnd.size.x < 2.2f && bnd.size.z < 2.2f)
                            mf.gameObject.SetActive(false);
                    }
                }
            }
            else if (Data.Type == BuildingType.CarPad)
                _model = BlenderModelLoader72.TrySpawn("Models/CarPad74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.Castle && IsModernSettlement74())
            {
                _model = BlenderModelLoader72.TrySpawn("Models/Parliament74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
                // Stage 92 (report 125808): tint the Parliament dome flag to the settlement's own banner colors!
                var parlSett = VillageLife.Core.GameRoot.Instance != null && VillageLife.Core.GameRoot.Instance.SettlementSystem != null
                    ? VillageLife.Core.GameRoot.Instance.SettlementSystem.GetSettlement(Data.SettlementId) : null;
                if (_model != null && parlSett != null)
                {
                    Color c1 = parlSett.Banner.a > 0.01f ? parlSett.Banner : Color.HSVToRGB((parlSett.Id * 0.237f) % 1f, 0.65f, 0.78f);
                    Color c2 = Color.Lerp(c1, new Color(0.95f, 0.92f, 0.82f), 0.55f);
                    foreach (var mr in _model.GetComponentsInChildren<MeshRenderer>())
                    {
                        var mats = mr.sharedMaterials;
                        bool changed = false;
                        for (int mi = 0; mi < mats.Length; mi++)
                        {
                            var m = mats[mi];
                            if (m == null || !m.HasProperty("_BaseColor")) continue;
                            Color bc = m.GetColor("_BaseColor");
                            bool isFlagBlue = bc.b > 0.55f && bc.r < 0.28f && bc.g < 0.52f;
                            bool isFlagYellow = bc.r > 0.78f && bc.g > 0.65f && bc.b < 0.28f;
                            if (isFlagBlue) { mats[mi] = VillageLife.Core.MaterialFactory.GetLit(c1, 0.15f, 0f); changed = true; }
                            else if (isFlagYellow) { mats[mi] = VillageLife.Core.MaterialFactory.GetLit(c2, 0.15f, 0f); changed = true; }
                        }
                        if (changed) mr.sharedMaterials = mats;
                    }
                }
            }
            else if (Data.Type == BuildingType.Hospital && level >= 4)
                _model = BlenderModelLoader72.TrySpawn("Models/ModernHospital74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.CopperMine || Data.Type == BuildingType.IronMine || Data.Type == BuildingType.GoldSilverMine)
            {
                string res = Data.Type == BuildingType.CopperMine ? "Models/MineCopper74" : Data.Type == BuildingType.IronMine ? "Models/MineIron74" : "Models/MineGold74";
                _model = BlenderModelLoader72.TrySpawn(res, "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
                // Stage 88 R4: orient portal straight to +Z (0°) and settle wide & grounded into the earth (no floating boulder!)
                if (_model != null)
                {
                    _model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    _model.transform.localScale = new Vector3(1.26f, 0.86f, 1.24f);
                    _model.transform.localPosition = new Vector3(0f, -0.26f, 0f);
                }
            }
            else if (Data.Type == BuildingType.Shipyard)
            {
                _model = BlenderModelLoader72.TrySpawn("Models/ShipyardDock74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
                // Stage 90 (report 133225): rotate ShipyardDock74 by 180° so the wooden pier extends OUT into the water, not onto the beach!
                if (_model != null) _model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            else if (Data.Type == BuildingType.Glassworks)
                _model = BlenderModelLoader72.TrySpawn("Models/Glassworks74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.School && level >= 2)
            {
                _model = BlenderModelLoader72.TrySpawn("Models/Academy74", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
                // Stage 74 (report 010930): orient Academy portico & front entrance door (+Z) straight toward the front steps!
                if (_model != null) _model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            else if (Data.Type == BuildingType.Workshop && level >= 4)
                _model = ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.Library && level <= 1)
                _model = BlenderModelLoader72.TrySpawn("Models/LibraryClassic", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.Watchtower && level >= 2)
                _model = BlenderModelLoader72.TrySpawn("Models/StoneWatchtower82", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.AtmosphereGenerator)
                _model = BlenderModelLoader72.TrySpawn("Models/AtmosphereGenerator91", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.OxygenGenerator)
                _model = BlenderModelLoader72.TrySpawn("Models/OxygenGenerator91", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.WaterGenerator)
                _model = BlenderModelLoader72.TrySpawn("Models/WaterGenerator91", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.SolarStation)
                _model = BlenderModelLoader72.TrySpawn("Models/SolarStation91", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else if (Data.Type == BuildingType.ExoticMine)
                _model = BlenderModelLoader72.TrySpawn("Models/ExoticMine91", "Model", transform) ?? ModelFor(level).Spawn("Model", transform);
            else
                _model = ModelFor(level).Spawn("Model", transform);
                // Stage 81: keep ShipyardDock74 clean & harmonious — do not stack overlapping procedural awnings/cranes/lamps on top of the pier!
                ResetConstruction();
                AttachFoodViews();
                if (!first) RebuildFoundation(Mathf.Max(1, level)); // hut -> house changes the foundation shape
            }
            // Stage 74 (report 164920) + Stage 79 (report 225320): hide moored ship if sailing OR if terrain sculpting left the Shipyard stranded on dry land!
            if (Data.Type == BuildingType.Shipyard && !Data.UnderConstruction && _model != null)
            {
                var dockedTr = _model.transform.Find("MooredShip74");
                var sm74 = VillageLife.Core.GameRoot.Instance != null ? VillageLife.Core.GameRoot.Instance.SettlementSystem : null;
                bool atSea = sm74 != null && sm74.HasShipAtSea74(Data.SettlementId);
                Vector3 pierTipDir = (transform.position + transform.forward * 4.5f - _planet.Center).normalized;
                bool strandedOnLand = _planet != null && !_planet.Data.IsWater(pierTipDir) && !_planet.Data.IsWater(Data.Position);
                bool showShip = !atSea && !strandedOnLand;
                if (dockedTr == null && showShip)
                {
                    var docked = BlenderModelLoader72.TrySpawn("Models/ShipDetailed74", "MooredShip74", _model.transform, 0.85f);
                    // Stage 90 (report_20261210_112521): place moored ship further out in the water & lower hull to waterline so it never clips the boathouse or floats!
                    if (docked != null) { docked.transform.localPosition = new Vector3(2.85f, -0.72f, 5.10f); docked.transform.localRotation = Quaternion.Euler(0f, 18f, 0f); }
                }
                else if (dockedTr != null && dockedTr.gameObject.activeSelf != showShip)
                {
                    dockedTr.gameObject.SetActive(showShip);
                }
            }
            // Stage 18: a field that got (or changed) its crop gets the plot without the old wheat
            if (Data.Type == BuildingType.Farm && (Data.Crop >= 0) != _plotShown && !Data.UnderConstruction) { _shownLevel = -3; return; }
            bool building = Data.UnderConstruction;
            if (_site != null) _site.SetActive(building);
            if (building && ShowConstruction()) return;
            if (!building) EndConstruction();
            float k = building ? Mathf.Lerp(0.06f, 1f, Data.Progress01) : 1f;
            if (building && Data.Level >= 1) k = Mathf.Lerp(0.5f, 1f, Data.Progress01); // upgrading on top of the old house
            Vector3 target = new Vector3(1f, k, 1f);
            _model.transform.localScale = Vector3.Lerp(_model.transform.localScale, target, 0.5f);
            UpdateWindowLights73();
        }

        // ---------------------------------------------------------------- Stage 17: piece by piece

        /// <summary>Shows only the pieces laid so far; the newest one is lowered into place. False = old squash look.</summary>
        bool ShowConstruction()
        {
            if (_model == null) return false;
            // Stage 74 (reports 233539, 234435, 235622-235712): Blender FBX buildings rise cleanly with scale instead of swapping to procedural meshes!
            if (IsBlenderBuilding74(Mathf.Max(1, _shownLevel)))
                return false;
            var asset = ModelFor(Mathf.Max(1, _shownLevel));
            if (_cm == null) _cm = ConstructionMesh.For(asset);
            var mf = _model.GetComponent<MeshFilter>();
            if (_cm == null || mf == null || _cm.PieceCount < 4) return false;
            _model.transform.localScale = Vector3.one;
            // Fix pack: pieces appear only when the builders lay them (their work), never while the wood is still
            // being carried in: the delivered material waits on the site pile until the builders start
            float work = Data.WorkRequired > 0f ? Mathf.Clamp01(Data.WorkDone / Data.WorkRequired) : Data.Progress01;
            float p = work;
            if (Data.Level >= 1) p = Mathf.Lerp(0.4f, 1f, p);   // upgrading over the standing house
            int n = Mathf.Clamp(Mathf.FloorToInt(p * _cm.PieceCount), 0, _cm.PieceCount);
            if (n == _shownPieces) return true;
            int prev = _shownPieces;
            _shownPieces = n;
            bool animate = prev >= 0 && n > prev && n > 0;
            SetPartial(mf, animate ? n - 1 : n);
            if (animate) StartPlacing(n - 1);   // Stage 20: no scaffold (it looked worse than the bare build)
            return true;
        }

        void SetPartial(MeshFilter mf, int count)
        {
            var old = _partial;
            _partial = _cm.MeshUpTo(count);
            mf.sharedMesh = _partial;
            if (old != null) Destroy(old);
        }

        void StartPlacing(int index)
        {
            if (_placing != null) FinishPlacing();
            var mesh = _cm.PieceMesh(index, out _placeCenter, out int sub);
            if (mesh == null) return;
            var mr0 = _model.GetComponent<MeshRenderer>();
            var mats = mr0 != null ? mr0.sharedMaterials : null;
            _placing = new GameObject("Placing");
            _placing.transform.SetParent(_model.transform, false);
            _placing.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = _placing.AddComponent<MeshRenderer>();
            if (mats != null && sub < mats.Length) mr.sharedMaterial = mats[sub];
            _placeT = 0f;
            AnimatePlacing();
            bool stone = Data.Type == BuildingType.Watchtower || Data.Type == BuildingType.Windmill || Data.Type == BuildingType.Shrine || Data.Type == BuildingType.Castle || (Data.Type == BuildingType.Hut && _shownLevel >= 3);
            VillageLife.Audio.AudioManager.PlayAt(stone ? VillageLife.Audio.AudioManager.Sfx.Stone : VillageLife.Audio.AudioManager.Sfx.Hammer, transform.position, 0.6f);   // Stage 19
        }

        void AnimatePlacing()
        {
            if (_placing == null || _placeT < 0f) return;
            _placeT += Time.unscaledDeltaTime / 0.45f;
            float e = Mathf.Clamp01(_placeT);
            float drop = (1f - e) * (1f - e) * 1.1f;
            _placing.transform.localPosition = _placeCenter + Vector3.up * drop;
            _placing.transform.localRotation = Quaternion.Euler((1f - e) * 12f, 0f, (1f - e) * -8f);
            if (e >= 1f) FinishPlacing();
        }

        void FinishPlacing()
        {
            if (_placing != null)
            {
                var mf = _placing.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
                Destroy(_placing);
                _placing = null;
            }
            _placeT = -1f;
            if (_model != null && _cm != null && Data != null && Data.UnderConstruction && _shownPieces >= 0)
            {
                var mmf = _model.GetComponent<MeshFilter>();
                if (mmf != null) SetPartial(mmf, _shownPieces);
            }
        }

        /// <summary>Poles at the corners and a plank walkway at the height the builders have reached.</summary>
        void UpdateScaffold(int n)
        {
            if (_cm == null || _cm.Top - _cm.Bottom < 1.6f) return;   // fields, pens, wells: no scaffold
            if (_scaffold == null)
            {
                FoundationOf(Data.Type, Mathf.Max(1, _shownLevel), out float hx, out float hz, out _, out _);
                hx += 0.35f; hz += 0.35f;
                var wood = VillageLife.Core.MaterialFactory.Get(new Color(0.55f, 0.4f, 0.24f));
                var plankMat = VillageLife.Core.MaterialFactory.Get(new Color(0.68f, 0.52f, 0.32f));
                _scaffold = new GameObject("Scaffold");
                _scaffold.transform.SetParent(transform, false);
                float h = _cm.Top * 0.9f;
                for (int i = 0; i < 4; i++)
                {
                    float x = (i & 1) == 0 ? -hx : hx, z = (i & 2) == 0 ? -hz : hz;
                    VillageLife.Core.PrimitiveFactory.Create("Pole", PrimitiveType.Cube, _scaffold.transform, new Vector3(x, h * 0.5f, z), new Vector3(0.1f, h, 0.1f), wood);
                }
                _plank = new GameObject("Walkway").transform;
                _plank.SetParent(_scaffold.transform, false);
                VillageLife.Core.PrimitiveFactory.Create("Plank", PrimitiveType.Cube, _plank, new Vector3(0f, 0f, -hz), new Vector3(hx * 2f + 0.2f, 0.06f, 0.35f), plankMat);
                VillageLife.Core.PrimitiveFactory.Create("Plank", PrimitiveType.Cube, _plank, new Vector3(0f, 0f, hz), new Vector3(hx * 2f + 0.2f, 0.06f, 0.35f), plankMat);
                VillageLife.Core.PrimitiveFactory.Create("Plank", PrimitiveType.Cube, _plank, new Vector3(-hx, 0f, 0f), new Vector3(0.35f, 0.06f, hz * 2f), plankMat);
                VillageLife.Core.PrimitiveFactory.Create("Plank", PrimitiveType.Cube, _plank, new Vector3(hx, 0f, 0f), new Vector3(0.35f, 0.06f, hz * 2f), plankMat);
                foreach (var r in _scaffold.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            float y = Mathf.Clamp(_cm.HeightAt(Mathf.Max(1, n)) - 0.9f, 0.4f, _cm.Top * 0.85f);
            if (_plank != null) _plank.localPosition = new Vector3(0f, y, 0f);
            _scaffold.SetActive(n < _cm.PieceCount);
        }

        void ResetConstruction()
        {
            if (_placing != null) { var mf = _placing.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh); Destroy(_placing); _placing = null; }
            _placeT = -1f;
            if (_partial != null) { Destroy(_partial); _partial = null; }
            if (_scaffold != null) { Destroy(_scaffold); _scaffold = null; _plank = null; }
            _cm = null;
            _shownPieces = -1;
        }

        /// <summary>Finished: the whole model again, scaffold gone.</summary>
        void EndConstruction()
        {
            if (_partial == null && _scaffold == null && _placing == null) return;
            ResetConstruction();
            if (_model != null && !IsBlenderBuilding74(Mathf.Max(1, _shownLevel)))
            {
                var mf = _model.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = ModelFor(Mathf.Max(1, _shownLevel)).Mesh;
                VillageLife.Graphics.GestureFx.Dust(transform.position, _up);
            }
        }

        /// <summary>Stage 74 (report 164920): nautical pier details (harbor lantern, flagpole, mooring bollards, cargo crates &amp; barrels).</summary>
        static void AttachShipyardDecor74(Transform parent)
        {
            var root = new GameObject("HarborDecor74");
            root.transform.SetParent(parent, false);
            var woodDark = VillageLife.Core.MaterialFactory.Get(new Color(0.32f, 0.22f, 0.14f));
            var woodCrate = VillageLife.Core.MaterialFactory.Get(new Color(0.62f, 0.45f, 0.26f));
            var ropeMat = VillageLife.Core.MaterialFactory.Get(new Color(0.76f, 0.66f, 0.44f));
            var ironMat = VillageLife.Core.MaterialFactory.Get(new Color(0.24f, 0.26f, 0.28f), 0.55f);
            var flagMat = VillageLife.Core.MaterialFactory.Get(new Color(0.18f, 0.46f, 0.78f));
            var goldTrim = VillageLife.Core.MaterialFactory.Get(new Color(0.92f, 0.76f, 0.26f));
            var lampGlow = VillageLife.Core.MaterialFactory.NewGlow(new Color(1.0f, 0.84f, 0.42f), 2.4f, false);

            // 1. Harbor lantern post at the end of the pier
            VillageLife.Core.PrimitiveFactory.Create("LanternPost", PrimitiveType.Cylinder, root.transform, new Vector3(-1.35f, 1.35f, 3.35f), new Vector3(0.11f, 1.35f, 0.11f), woodDark);
            VillageLife.Core.PrimitiveFactory.Create("LanternArm", PrimitiveType.Cube, root.transform, new Vector3(-1.12f, 2.55f, 3.35f), new Vector3(0.52f, 0.08f, 0.08f), ironMat);
            VillageLife.Core.PrimitiveFactory.Create("LanternGlass", PrimitiveType.Cube, root.transform, new Vector3(-0.92f, 2.34f, 3.35f), new Vector3(0.24f, 0.30f, 0.24f), lampGlow);
            VillageLife.Core.PrimitiveFactory.Create("LanternCap", PrimitiveType.Cube, root.transform, new Vector3(-0.92f, 2.52f, 3.35f), new Vector3(0.30f, 0.08f, 0.30f), ironMat);

            // 2. Maritime flagpole with blue-and-gold pennant beside the harbor shed
            VillageLife.Core.PrimitiveFactory.Create("FlagPole", PrimitiveType.Cylinder, root.transform, new Vector3(-2.35f, 2.25f, 0.65f), new Vector3(0.07f, 2.25f, 0.07f), woodDark);
            VillageLife.Core.PrimitiveFactory.Create("FlagCloth", PrimitiveType.Cube, root.transform, new Vector3(-1.82f, 4.15f, 0.65f), new Vector3(1.02f, 0.48f, 0.05f), flagMat);
            VillageLife.Core.PrimitiveFactory.Create("FlagStripe", PrimitiveType.Cube, root.transform, new Vector3(-1.82f, 4.15f, 0.65f), new Vector3(1.04f, 0.12f, 0.06f), goldTrim);

            // 3. Mooring bollards & coiled ropes along both sides of the wooden pier
            float[] bz = { 1.45f, 2.65f, 3.65f };
            for (int i = 0; i < bz.Length; i++)
            {
                VillageLife.Core.PrimitiveFactory.Create("BollardR" + i, PrimitiveType.Cylinder, root.transform, new Vector3(1.38f, 0.46f, bz[i]), new Vector3(0.16f, 0.24f, 0.16f), ironMat);
                VillageLife.Core.PrimitiveFactory.Create("RopeR" + i, PrimitiveType.Cylinder, root.transform, new Vector3(1.38f, 0.34f, bz[i]), new Vector3(0.24f, 0.06f, 0.24f), ropeMat);
            }

            // 4. Stacked cargo crates & harbor barrels near the pier entrance
            VillageLife.Core.PrimitiveFactory.Create("CrateA", PrimitiveType.Cube, root.transform, new Vector3(-0.95f, 0.48f, 1.15f), new Vector3(0.58f, 0.56f, 0.58f), woodCrate);
            VillageLife.Core.PrimitiveFactory.Create("CrateB", PrimitiveType.Cube, root.transform, new Vector3(-0.42f, 0.42f, 0.92f), new Vector3(0.46f, 0.44f, 0.46f), woodDark);
            VillageLife.Core.PrimitiveFactory.Create("CrateTop", PrimitiveType.Cube, root.transform, new Vector3(-0.92f, 0.94f, 1.12f), new Vector3(0.40f, 0.38f, 0.40f), woodCrate);
            VillageLife.Core.PrimitiveFactory.Create("BarrelA", PrimitiveType.Cylinder, root.transform, new Vector3(0.95f, 0.48f, 0.85f), new Vector3(0.36f, 0.34f, 0.36f), woodCrate);
            VillageLife.Core.PrimitiveFactory.Create("BarrelB", PrimitiveType.Cylinder, root.transform, new Vector3(1.28f, 0.48f, 0.55f), new Vector3(0.36f, 0.34f, 0.36f), woodDark);

            // 5. Stage 80: Wooden harbor cargo crane with hanging rope/hook, twin pier railings & striped boathouse awning!
            VillageLife.Core.PrimitiveFactory.Create("CraneMast", PrimitiveType.Cylinder, root.transform, new Vector3(1.42f, 1.55f, 2.05f), new Vector3(0.16f, 1.55f, 0.16f), woodDark);
            var boom = VillageLife.Core.PrimitiveFactory.Create("CraneBoom", PrimitiveType.Cube, root.transform, new Vector3(1.95f, 2.75f, 2.65f), new Vector3(0.14f, 0.14f, 1.85f), woodDark);
            boom.transform.localRotation = Quaternion.Euler(-28f, 38f, 0f);
            VillageLife.Core.PrimitiveFactory.Create("CraneRope", PrimitiveType.Cylinder, root.transform, new Vector3(2.42f, 2.15f, 3.25f), new Vector3(0.03f, 0.85f, 0.03f), ropeMat);
            VillageLife.Core.PrimitiveFactory.Create("CraneHook", PrimitiveType.Cube, root.transform, new Vector3(2.42f, 1.28f, 3.25f), new Vector3(0.16f, 0.16f, 0.16f), ironMat);

            // Wooden pier guardrails + second harbor beacon on right side
            VillageLife.Core.PrimitiveFactory.Create("PierRailL", PrimitiveType.Cube, root.transform, new Vector3(-1.45f, 0.78f, 2.35f), new Vector3(0.08f, 0.08f, 2.4f), woodCrate);
            VillageLife.Core.PrimitiveFactory.Create("PierRailR", PrimitiveType.Cube, root.transform, new Vector3(1.45f, 0.78f, 2.35f), new Vector3(0.08f, 0.08f, 2.4f), woodCrate);
            VillageLife.Core.PrimitiveFactory.Create("LanternPostR", PrimitiveType.Cylinder, root.transform, new Vector3(1.35f, 1.35f, 3.65f), new Vector3(0.11f, 1.35f, 0.11f), woodDark);
            VillageLife.Core.PrimitiveFactory.Create("LanternGlassR", PrimitiveType.Cube, root.transform, new Vector3(1.12f, 2.34f, 3.65f), new Vector3(0.24f, 0.30f, 0.24f), lampGlow);
            var awning = VillageLife.Core.PrimitiveFactory.Create("PierAwning", PrimitiveType.Cube, root.transform, new Vector3(-1.15f, 1.85f, 1.05f), new Vector3(1.45f, 0.08f, 1.25f), flagMat);
            awning.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public string Describe()
        {
            if (Data == null) return "";
            string s = (Data.Type == BuildingType.Castle && IsModernSettlement74()) ? VillageLife.Core.Loc.T("Парламент", "Parliament") : Data.Name;
            if (Data.CosmicLevel89 > 0)
                s += $" [★+{Data.CosmicLevel89}]";
            if (Data.UnderConstruction)
            {
                string eraMat = BuildingCatalog.EraMaterialSummary46(Data.Type, Data.TargetLevel);
                s += ": будується " + Mathf.RoundToInt(Data.Progress01 * 100f) + "% (деревина " + Data.WoodDelivered.ToString("0") + "/" +
                     Data.WoodRequired.ToString("0") + (string.IsNullOrEmpty(eraMat) ? "" : " · " + eraMat) + ", будівельників " + Data.Builders + ")";
            }
            else if (Data.Beds > 0) s += ": мешканців " + Data.Residents.Count + "/" + Data.Beds;
            // Stage 18: crop and stage of a field, work of a workshop
            if (!Data.UnderConstruction && Data.Type == BuildingType.Farm && Data.Crop >= 0)
            {
                string[] stages = { "оранка", "сівба", "сходи", "ріст", "дозрівання", "урожай готовий", "стерня" };
                var crop = (CropKind)Mathf.Clamp(Data.Crop, 0, CropInfo.Count - 1);
                s += "\n" + CropInfo.FieldName(crop) + ": " + stages[Mathf.Clamp(Data.CropStage, 0, 6)] +
                     (Data.CropStage >= 2 && Data.CropStage <= 4 ? " (" + Mathf.RoundToInt(100f * Data.CropDays / CropInfo.GrowDays(crop)) + "%)" : "");
            }
            else if (!Data.UnderConstruction && (Data.Type == BuildingType.Windmill || Data.Type == BuildingType.Bakery || Data.Type == BuildingType.Dairy ||
                     Data.Type == BuildingType.Smokehouse || Data.Type == BuildingType.Pantry || Data.Type == BuildingType.Apiary ||
                     Data.Type == BuildingType.Watermill || Data.Type == BuildingType.Winery ||
                     Data.Type == BuildingType.ClayPit || Data.Type == BuildingType.Brickworks || Data.Type == BuildingType.SandQuarry ||
                     Data.Type == BuildingType.Glassworks || Data.Type == BuildingType.SteelMill || Data.Type == BuildingType.ConcretePlant ||
                     Data.Type == BuildingType.CopperMine || Data.Type == BuildingType.IronMine || Data.Type == BuildingType.GoldSilverMine ||
                     Data.Type == BuildingType.Mint || Data.Type == BuildingType.Smithy))
                s += "\n" + (Data.Producing ? "Працює" + (Data.WorkerId >= 0 ? " (є працівник)" : "") : "Чекає на сировину або працівника");
            else if (!Data.UnderConstruction && (Data.Type == BuildingType.Barn || Data.Type == BuildingType.Pen || Data.Type == BuildingType.Coop))
            {
                var am = Animals.AnimalManager.Instance;
                if (am != null)
                {
                    var counts = new System.Collections.Generic.Dictionary<Animals.AnimalKind, int>();
                    int total = 0;
                    foreach (var a in am.Animals)
                    {
                        if (a == null || !a.Alive || !a.Tame || a.OwnerSettlementId != Data.SettlementId) continue;
                        bool poultry = a.Kind == Animals.AnimalKind.Chicken || a.Kind == Animals.AnimalKind.Duck;
                        if (Data.Type == BuildingType.Coop && !poultry) continue;
                        if (Data.Type != BuildingType.Coop && poultry) continue;
                        counts[a.Kind] = counts.TryGetValue(a.Kind, out int c) ? c + 1 : 1;
                        total++;
                    }
                    if (total == 0) s += "\nТварини: поки що порожньо";
                    else
                    {
                        var sb = new System.Text.StringBuilder("\nТварини (" + total + "): ");
                        bool first = true;
                        foreach (var kv in counts)
                        {
                            if (!first) sb.Append(", ");
                            sb.Append(Animals.AnimalInfo.Name(kv.Key)).Append(" ").Append(kv.Value);
                            first = false;
                        }
                        s += sb.ToString();
                    }
                }
            }
            return s;
        }
    }

    /// <summary>Communal stock next to the campfire: the food basket fills, the woodpile grows with the stock.</summary>
    public sealed class StockpileView : MonoBehaviour
    {
        SettlementData _data;
        GameObject _basket;
        Transform _woodRoot;
        GameObject[] _logs;
        float _timer;

        public void Init(SettlementData data)
        {
            _data = data;
            _basket = AssetLibrary.FoodBasket().Spawn("FoodBasket", transform, new Vector3(2.4f, 0f, 0.8f), Quaternion.identity, Vector3.one);
            _woodRoot = new GameObject("WoodPile").transform;
            _woodRoot.SetParent(transform, false);
            PlaceWoodPile();   // Stage 25: on land next to the campfire, never over water
            _logs = new GameObject[12];
            var log = AssetLibrary.LogPiece();
            int[] layerCount = { 5, 4, 3 };   // Stage 25: pyramid of parallel logs
            int n = 0;
            for (int layer = 0; layer < layerCount.Length; layer++)
                for (int k = 0; k < layerCount[layer]; k++)
                {
                    float z = (k - (layerCount[layer] - 1) * 0.5f) * 0.34f;
                    _logs[n++] = log.Spawn("Log", _woodRoot, new Vector3(0f, 0.17f + layer * 0.29f, z), Quaternion.identity, Vector3.one);
                }
            Refresh();
        }

        // Stage 25: pick a dry spot beside the fire (all footprint and ring samples on land) and rest the pile on the ground
        void PlaceWoodPile()
        {
            var planet = Planet.Instance;
            if (planet == null) { _woodRoot.localPosition = new Vector3(-2.6f, 0.1f, 0.6f); return; }
            var pd = planet.Data;
            float R = pd.Radius;
            Vector3 dir = transform.up;
            Vector3 best = new Vector3(-2.6f, 0f, 0.6f);
            int bestHits = int.MaxValue;
            float[] radii = { 2.8f, 3.6f, 4.6f };
            for (int ri = 0; ri < radii.Length && bestHits > 0; ri++)
                for (int ai = 0; ai < 12 && bestHits > 0; ai++)
                {
                    float ang = 180f + ((ai & 1) == 0 ? 1 : -1) * ((ai + 1) / 2) * 30f;
                    float rad = ang * Mathf.Deg2Rad;
                    Vector3 local = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * radii[ri];
                    int hits = 0;
                    for (int s = 0; s < 13; s++)
                    {
                        Vector3 off = s == 0 ? Vector3.zero : new Vector3(Mathf.Cos(s * 0.5236f * 2f), 0f, Mathf.Sin(s * 0.5236f * 2f)) * 1.5f;
                        Vector3 w = transform.TransformDirection(local + off);
                        float len = w.magnitude;
                        Vector3 d = len < 1e-4f ? dir : SphericalMath.Rotate(dir, w / len, len / R);
                        if (pd.IsWater(d)) hits++;
                    }
                    if (hits < bestHits) { bestHits = hits; best = local; }
                }
            Vector3 wd = transform.TransformDirection(best);
            Vector3 cd = SphericalMath.Rotate(dir, wd.normalized, wd.magnitude / R);
            // Stage 74 (report 011517): never float the campfire woodpile over open water!
            if (pd.IsWater(cd)) { _woodRoot.gameObject.SetActive(false); return; }
            if (!planet.TryGetGround(cd, out var p0, out var n0)) { _woodRoot.localPosition = best + new Vector3(0f, 0.1f, 0f); return; }
            Quaternion rot = Quaternion.FromToRotation(transform.up, n0) * transform.rotation;
            // the pile rests on the highest ground under its footprint
            float rise = 0f;
            Vector3[] foot = { new Vector3(-0.8f, 0f, -0.8f), new Vector3(0.8f, 0f, -0.8f), new Vector3(-0.8f, 0f, 0.8f), new Vector3(0.8f, 0f, 0.8f) };
            for (int i = 0; i < foot.Length; i++)
            {
                Vector3 fw = rot * foot[i];
                Vector3 fd = SphericalMath.Rotate(cd, fw.normalized, fw.magnitude / R);
                if (!pd.IsWater(fd) && planet.TryGetGround(fd, out var fp, out _)) rise = Mathf.Max(rise, Vector3.Dot(fp - p0, n0));
            }
            _woodRoot.rotation = rot;
            _woodRoot.position = p0 + n0 * (rise + 0.02f);
        }

        void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.5f;
            Refresh();
        }

        void Refresh()
        {
            if (_data == null) return;
            // Stage 18: once the village has a storehouse the food is kept (and shown) there, not in the basket by the fire;
            // fix pack: the firewood too (it is stacked on the store floor, no second pile by the campfire)
            var sm = VillageLife.Core.GameRoot.Instance != null ? VillageLife.Core.GameRoot.Instance.SettlementSystem : null;
            bool stored = sm != null && sm.HasStorehouse(_data);
            bool hasWoodYard = false;
            if (_data.Buildings != null)
                for (int bi = 0; bi < _data.Buildings.Count; bi++)
                    if (_data.Buildings[bi] != null && _data.Buildings[bi].Type == BuildingType.WoodYard && _data.Buildings[bi].Usable && !_data.Buildings[bi].Burned)
                    { hasWoodYard = true; break; }
            int shown = (stored || hasWoodYard) ? 0 : Mathf.Clamp(Mathf.CeilToInt(_data.Stock.Wood / 3f), 0, _logs.Length);
            for (int i = 0; i < _logs.Length; i++) _logs[i].SetActive(i < shown);
            float food = Mathf.Clamp01(_data.Stock.Food / 30f);
            _basket.SetActive(_data.Stock.Food >= 1f && !stored);
            // Stage 44: compact food basket clearly smaller than villagers
            _basket.transform.localScale = Vector3.one * (0.48f + 0.24f * food);
        }
    }

    /// <summary>Stage 51: dynamically displays stacked logs inside «Склад дров» proportional to the settlement's Wood stock.</summary>
    public sealed class WoodYardFill51 : MonoBehaviour
    {
        int _settlementId;
        GameObject[] _logs;
        float _timer;

        public void Init(int settlementId)
        {
            _settlementId = settlementId;
            if (_logs != null) return;
            _logs = new GameObject[10];
            var mat = VillageLife.Core.MaterialFactory.GetLit(new Color(0.46f, 0.28f, 0.14f), 0.08f, 0f);
            for (int i = 0; i < _logs.Length; i++)
            {
                int side = i < 5 ? -1 : 1;
                int idx = i % 5;
                int row = idx < 3 ? 0 : 1;
                int col = idx < 3 ? idx : (idx - 3);
                var log = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                log.name = "YardLog" + i;
                Destroy(log.GetComponent<Collider>());
                log.transform.SetParent(transform, false);
                float zOff = (col - (row == 0 ? 1f : 0.5f)) * 0.40f;
                log.transform.localPosition = new Vector3(side * 0.95f, 0.96f + row * 0.24f, zOff);
                log.transform.localScale = new Vector3(0.22f, 0.68f, 0.22f);
                log.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var mr = log.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = mat;
                log.SetActive(false);
                _logs[i] = log;
            }
        }

        void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f || _logs == null) return;
            _timer = 1f;
            var sm = VillageLife.Core.GameRoot.Instance != null ? VillageLife.Core.GameRoot.Instance.SettlementSystem : null;
            var s = sm != null ? sm.GetSettlement(_settlementId) : null;
            int shown = s != null ? Mathf.Clamp(Mathf.CeilToInt(s.Stock.Wood / 8f), 0, _logs.Length) : 0;
            for (int i = 0; i < _logs.Length; i++) if (_logs[i] != null) _logs[i].SetActive(i < shown);
        }
    }
}
