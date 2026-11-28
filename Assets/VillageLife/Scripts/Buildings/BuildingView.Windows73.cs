using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Buildings
{
    public sealed partial class BuildingView
    {
        struct WinSlot73
        {
            public MeshRenderer Renderer;
            public int MatIndex;
            public Material LitMat;
        }

        List<WinSlot73> _winSlots73;
        int _winLitState73 = -1; // -1 uninitialized, 0 off, 1 on
        GameObject _winTrackedModel73;

        static Material _winOffMat73;
        static Material WinOffMat73 => _winOffMat73 != null
            ? _winOffMat73
            : (_winOffMat73 = MaterialFactory.GetLit(new Color(0.14f, 0.21f, 0.30f), 0.78f, 0.10f));

        void CacheWindowSlots73()
        {
            _winTrackedModel73 = _model;
            _winLitState73 = -1;
            if (_winSlots73 == null) _winSlots73 = new List<WinSlot73>(4);
            else _winSlots73.Clear();
            if (_model == null) return;

            var renderers = _model.GetComponentsInChildren<MeshRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var mr = renderers[r];
                if (mr == null) continue;
                var mats = mr.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty("_EmissionColor")) continue;
                    Color em = m.GetColor("_EmissionColor");
                    float peak = Mathf.Max(em.r, Mathf.Max(em.g, em.b));
                    // Detect warm glowing window glass materials (amber/yellow/cream emissive)
                    if (peak > 0.22f && em.r >= em.b * 1.12f)
                    {
                        _winSlots73.Add(new WinSlot73 { Renderer = mr, MatIndex = i, LitMat = m });
                    }
                }
            }
        }

        /// <summary>
        /// Stage 73 (report 171409): Windows stay dark reflective glass during daytime;
        /// at dusk/night they glow warmly only when occupants are present and awake/active
        /// (plus natural randomized evening activity for public buildings), and turn off when empty or sleeping.
        /// </summary>
        void UpdateWindowLights73()
        {
            if (_model == null || Data == null) return;
            if (_winTrackedModel73 != _model) CacheWindowSlots73();
            if (_winSlots73 == null || _winSlots73.Count == 0) return;

            bool shouldLight = ComputeWindowLit73();
            int targetState = shouldLight ? 1 : 0;
            if (targetState == _winLitState73) return;
            _winLitState73 = targetState;

            for (int i = 0; i < _winSlots73.Count; i++)
            {
                var s = _winSlots73[i];
                if (s.Renderer == null) continue;
                var mats = s.Renderer.sharedMaterials;
                if (mats == null || s.MatIndex >= mats.Length) continue;
                mats[s.MatIndex] = shouldLight ? s.LitMat : WinOffMat73;
                s.Renderer.sharedMaterials = mats;
            }
        }

        bool ComputeWindowLit73()
        {
            if (Data.UnderConstruction || Data.Burned) return false;
            var root = GameRoot.Instance;
            if (root == null || root.DayNight == null) return false;

            // 1. Daytime: windows never glow brightly
            float sunElev = root.DayNight.SunElevation(_up);
            if (sunElev > 0.08f) return false;

            var sm = root.SettlementSystem;
            if (sm == null) return false;
            float planetR = _planet != null ? _planet.Data.Radius : 120f;

            // 2. Residential buildings: light ONLY when at least one resident is inside/at home and NOT sleeping
            if (Data.Beds > 0)
            {
                if (Data.Residents == null || Data.Residents.Count == 0) return false;
                for (int i = 0; i < Data.Residents.Count; i++)
                {
                    var v = sm.GetVillager(Data.Residents[i]);
                    if (v == null || !v.Alive) continue;
                    if (v.Action == ActionType.Sleep) continue;
                    if (SphericalMath.ArcDistance(v.Position, Data.Position, planetR) < 5.0f)
                        return true;
                }
                return false;
            }

            // 3. Workplaces & civic buildings: light if an awake villager is right there doing something
            var all = sm.Villagers;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var v = all[i];
                    if (v == null || !v.Alive || v.SettlementId != Data.SettlementId) continue;
                    if (v.Action == ActionType.Sleep) continue;
                    if (SphericalMath.ArcDistance(v.Position, Data.Position, planetR) < 5.5f)
                        return true;
                }
            }

            // 4. Evening ambiance for Tavern / Shrine / Hospital / Castle: small deterministic chance of candlelit evening
            if (Data.Type == BuildingType.Tavern || Data.Type == BuildingType.Shrine ||
                Data.Type == BuildingType.Hospital || Data.Type == BuildingType.Castle)
            {
                var st = sm.GetSettlement(Data.SettlementId);
                if (st != null && all != null && all.Count > 0)
                {
                    int hourBucket = root.Clock != null ? (int)(root.Clock.State.TotalMinutes / 120.0) : 0;
                    uint h = (uint)(Data.Id * 73856093 ^ hourBucket * 19349663);
                    h ^= h >> 13;
                    h *= 0x5bd1e995u;
                    float r01 = (h & 0xFFFF) / 65535f;
                    // Tavern stays lit more often in evening; Shrine/Hospital/Castle occasionally
                    float chance = Data.Type == BuildingType.Tavern ? 0.55f : 0.30f;
                    return r01 < chance;
                }
            }

            return false;
        }
    }
}
