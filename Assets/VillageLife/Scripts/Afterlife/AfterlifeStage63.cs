using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Villagers;

namespace VillageLife.Afterlife
{
    /// <summary>
    /// Stage 63:
    /// - Exact MeshCollider triangle surface snapping so souls &amp; angels never sink into or float above low-poly slopes.
    /// - Obstacle avoidance (temples, gazebos, fountains, cauldrons, torture wheels, altars, lakes, lava) + strict bridge corridor clamping.
    /// - Queue bridge visibility cap (MaxVisibleQueueOnBridge = 68) with smooth automatic emergence as spots free up.
    /// - Incremental single-soul rig creation/removal (eliminating 8 FPS AutoJudge rebuild freezes!).
    /// - Divine Spirit («Божественний Дух») in Heaven &amp; Dark Lord absorption in Hell: unite individual or batches of souls
    ///   to clear overcrowding and earn Faith!
    /// </summary>
    public sealed partial class AfterlifeManager55
    {
        public const int MaxVisibleQueueOnBridge = 68;
        public const float FaithPerSpiritUnion = 15f;
        public const float FaithPerDarkLordUnion = 12f;

        public int UnitedWithSpiritCount { get; private set; }
        public int AbsorbedByDarkLordCount { get; private set; }

        MeshCollider _heavenTerrainCol, _hellTerrainCol;
        readonly List<Vector3> _heavenObstacles63 = new List<Vector3>();
        readonly List<Vector3> _hellObstacles63 = new List<Vector3>();

        Transform _divineSpiritCore63, _divineSpiritRingA63, _divineSpiritRingB63;
        Vector3 _divineSpiritLocalPos63, _darkLordAbsorbLocalPos63;

        sealed class SoulMergeOrb63
        {
            public Transform Tr;
            public Vector3 Start, End;
            public float T, Duration;
            public bool Heaven;
        }
        readonly List<SoulMergeOrb63> _mergeOrbs63 = new List<SoulMergeOrb63>();
        static AssetMesh _orbGoldMesh63, _orbCrimsonMesh63;
        float _autoJudgeCooldown63;

        // ------------------------------------------------------------------ Exact Surface & Obstacles

        void RegisterTerrainCollider63(GameObject terrainGo, bool heaven)
        {
            if (terrainGo == null) return;
            var mf = terrainGo.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var col = terrainGo.AddComponent<MeshCollider>();
            col.sharedMesh = mf.sharedMesh;
            if (heaven) _heavenTerrainCol = col;
            else _hellTerrainCol = col;
        }

        float SampleTerrainSurfaceY(bool heaven, float x, float z)
        {
            // Bridge deck & Gate Apron top is strictly at y = 0.08f (never let souls sink into the gate threshold!)
            if (z < GateZ + 10.5f && Mathf.Abs(x) <= 9.2f) return 0.08f;

            var col = heaven ? _heavenTerrainCol : _hellTerrainCol;
            if (col != null)
            {
                Vector3 origin = heaven ? HeavenOrigin : HellOrigin;
                var ray = new Ray(origin + new Vector3(x, 80f, z), Vector3.down);
                if (col.Raycast(ray, out var hit, 160f))
                    return hit.point.y - origin.y;
            }
            return heaven ? SampleHeavenHeight(x, z) : SampleHellHeight(x, z);
        }

        void BuildObstacles63(bool heaven)
        {
            var list = heaven ? _heavenObstacles63 : _hellObstacles63;
            list.Clear();
            if (heaven)
            {
                // Golden Gate pillars & guardian angel plinths
                list.Add(new Vector3(-5.8f, GateZ, 3.2f));
                list.Add(new Vector3(5.8f, GateZ, 3.2f));
                // Central Fountain
                list.Add(new Vector3(0f, PlazaZ, 10.5f));
                // Northern Grand Sanctuary Rotunda & Side Pavilions
                list.Add(new Vector3(0f, TempleZ, 16.5f));
                list.Add(new Vector3(-115f, 160f, 10.5f));
                list.Add(new Vector3(115f, 160f, 10.5f));
                // 4 Gazebos
                list.Add(new Vector3(-56f, 128f, 5.6f));
                list.Add(new Vector3(56f, 128f, 5.6f));
                list.Add(new Vector3(-42f, 20f, 5.6f));
                list.Add(new Vector3(42f, 20f, 5.6f));
                // 4 Bell Towers
                list.Add(new Vector3(-26f, CrossRoadZ - 11f, 3.2f));
                list.Add(new Vector3(26f, CrossRoadZ - 11f, 3.2f));
                list.Add(new Vector3(-68f, CrossRoadZ + 11f, 3.2f));
                list.Add(new Vector3(68f, CrossRoadZ + 11f, 3.2f));
                // 6 Rose Beds
                list.Add(new Vector3(-16f, 22f, 3.8f));
                list.Add(new Vector3(16f, 22f, 3.8f));
                list.Add(new Vector3(-16f, 58f, 3.8f));
                list.Add(new Vector3(16f, 58f, 3.8f));
                list.Add(new Vector3(-22f, 178f, 3.8f));
                list.Add(new Vector3(22f, 178f, 3.8f));
                // 6 Ascent Fountains
                for (int k = 0; k < 3; k++)
                {
                    float z = 128f + k * 14f;
                    list.Add(new Vector3(-10.5f, z, 2.7f));
                    list.Add(new Vector3(10.5f, z, 2.7f));
                }
                // Pergolas & Harps
                list.Add(new Vector3(-16f, PlazaZ, 3.2f));
                list.Add(new Vector3(16f, PlazaZ, 3.2f));
            }
            else
            {
                // Hell Gate pillars
                list.Add(new Vector3(-5.8f, GateZ, 3.2f));
                list.Add(new Vector3(5.8f, GateZ, 3.2f));
                // Grand Obsidian Citadel & Dark Lord Throne
                list.Add(new Vector3(0f, TempleZ, 19.5f));
                list.Add(new Vector3(-115f, 160f, 11.5f));
                list.Add(new Vector3(115f, 160f, 11.5f));
                // 6 Courtyard Fire Pits
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI * 2f / 6f + 0.25f;
                    list.Add(new Vector3(Mathf.Cos(a) * 15.5f, PlazaZ + Mathf.Sin(a) * 15.5f, 3.4f));
                }
                // 14 Cauldrons (4 original + 10 extra)
                Vector2[] cauldrons =
                {
                    new Vector2(-24f, 44f), new Vector2(24f, 44f), new Vector2(-22f, 134f), new Vector2(22f, 134f),
                    new Vector2(-28f, 22f), new Vector2(28f, 22f), new Vector2(-36f, 64f), new Vector2(36f, 64f),
                    new Vector2(-22f, 106f), new Vector2(22f, 106f), new Vector2(-106f, 152f), new Vector2(106f, 152f),
                    new Vector2(-124f, 168f), new Vector2(124f, 168f)
                };
                for (int i = 0; i < cauldrons.Length; i++) list.Add(new Vector3(cauldrons[i].x, cauldrons[i].y, 3.6f));
                // 8 Torture Wheels
                Vector2[] wheels =
                {
                    new Vector2(-16f, -2f), new Vector2(16f, -2f), new Vector2(-30f, 44f), new Vector2(30f, 44f),
                    new Vector2(-44f, 118f), new Vector2(44f, 118f), new Vector2(-30f, 172f), new Vector2(30f, 172f)
                };
                for (int i = 0; i < wheels.Length; i++) list.Add(new Vector3(wheels[i].x, wheels[i].y, 2.8f));
                // 6 Bone Altars
                Vector2[] altars =
                {
                    new Vector2(-46f, CrossRoadZ - 11f), new Vector2(46f, CrossRoadZ - 11f),
                    new Vector2(-92f, CrossRoadZ + 11f), new Vector2(92f, CrossRoadZ + 11f),
                    new Vector2(-16f, 152f), new Vector2(16f, 152f)
                };
                for (int i = 0; i < altars.Length; i++) list.Add(new Vector3(altars[i].x, altars[i].y, 3.4f));
            }
        }

        Vector3 ResolveWalkablePos63(bool heaven, Vector3 pos, bool onBridge)
        {
            if (onBridge || pos.z < GateZ + 1.5f)
            {
                pos.x = Mathf.Clamp(pos.x, -4.1f, 4.1f);
                pos.z = Mathf.Clamp(pos.z, BridgeStartZ + 3f, GateZ + 2f);
                pos.y = 0.08f;
                return pos;
            }

            // Keep safely inside the sculpted island coast (never over cliff edge!)
            Vector2 rel = new Vector2(pos.x, pos.z - IslandCZ);
            float ang = Mathf.Atan2(rel.y, rel.x);
            float maxR = (heaven ? HeavenCoastRadius(ang) : HellCoastRadius(ang)) - 14f;
            if (rel.magnitude > maxR && rel.magnitude > 0.01f)
            {
                rel = rel.normalized * maxR;
                pos.x = rel.x;
                pos.z = IslandCZ + rel.y;
            }
            if (pos.z < GateZ + 2f) pos.z = GateZ + 2f;

            // Push cleanly outside all buildings, pillars, fountains, cauldrons, throne & altars!
            var obs = heaven ? _heavenObstacles63 : _hellObstacles63;
            for (int k = 0; k < obs.Count; k++)
            {
                Vector3 o = obs[k];
                float dx = pos.x - o.x, dz = pos.z - o.y;
                float r = o.z;
                float d2 = dx * dx + dz * dz;
                if (d2 < r * r)
                {
                    float d = Mathf.Sqrt(d2);
                    if (d < 0.01f) { dx = 1f; dz = 0f; d = 1f; }
                    pos.x = o.x + (dx / d) * (r + 0.15f);
                    pos.z = o.y + (dz / d) * (r + 0.15f);
                }
            }

            // Keep out of Heaven lakes & Hell magma rivers
            if (heaven)
            {
                float dxE = (pos.x - 86f) / 47f, dzE = (pos.z - 62f) / 35f;
                float dE = Mathf.Sqrt(dxE * dxE + dzE * dzE);
                if (dE < 1.08f)
                {
                    if (dE < 0.01f) { dxE = -1f; dzE = 0f; dE = 1f; }
                    pos.x = 86f + (dxE / dE) * 47f * 1.10f;
                    pos.z = 62f + (dzE / dE) * 35f * 1.10f;
                }
                float dxW = (pos.x + 84f) / 39f, dzW = (pos.z - 58f) / 30f;
                float dW = Mathf.Sqrt(dxW * dxW + dzW * dzW);
                if (dW < 1.08f)
                {
                    if (dW < 0.01f) { dxW = 1f; dzW = 0f; dW = 1f; }
                    pos.x = -84f + (dxW / dW) * 39f * 1.10f;
                    pos.z = 58f + (dzW / dW) * 30f * 1.10f;
                }
            }
            else if (Mathf.Abs(pos.z - CrossRoadZ) > 6.5f)
            {
                float eastX = 68f + Mathf.Sin(pos.z * 0.032f) * 18f;
                if (Mathf.Abs(pos.x - eastX) < 13f) pos.x = eastX + (pos.x >= eastX ? 13.5f : -13.5f);
                float westX = -70f + Mathf.Cos(pos.z * 0.029f + 0.5f) * 17f;
                if (Mathf.Abs(pos.x - westX) < 13f) pos.x = westX + (pos.x >= westX ? 13.5f : -13.5f);
            }

            pos.y = Mathf.Max(0f, SampleTerrainSurfaceY(heaven, pos.x, pos.z));
            return pos;
        }

        // ------------------------------------------------------------------ Divine Spirit (Heaven) & Soul Merge FX

        void BuildDivineSpirit63(Transform heavenRoot)
        {
            float baseY = SampleTerrainSurfaceY(true, 0f, TempleZ);
            _divineSpiritLocalPos63 = new Vector3(0f, baseY + 17.5f, TempleZ);
            _darkLordAbsorbLocalPos63 = new Vector3(0f, SampleHellHeight(0f, TempleZ) + 7.2f, TempleZ + 1.5f);

            var holder = new GameObject("DivineSpirit63").transform;
            holder.SetParent(heavenRoot, false);
            holder.localPosition = _divineSpiritLocalPos63;
            _divineSpiritCore63 = holder;

            var b = new MeshBuilder();
            int core = b.Col(new Color(0.55f, 0.98f, 1.0f), 0.9f, 2.8f);
            int gold = b.Col(new Color(1.0f, 0.88f, 0.42f), 0.75f, 1.8f);
            b.Octa(Vector3.zero, 2.35f, core);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                b.Octa(new Vector3(Mathf.Cos(a) * 3.1f, Mathf.Sin(a * 2f) * 0.6f, Mathf.Sin(a) * 3.1f), 0.55f, gold);
            }
            b.Build("DivineSpiritCore63").Spawn("Core", holder, Vector3.zero, Quaternion.identity, Vector3.one, false);

            AssetMesh ringMesh = BuildSpiritRingMesh63(4.2f, 0.24f);
            _divineSpiritRingA63 = ringMesh.Spawn("RingA", holder, Vector3.zero, Quaternion.Euler(28f, 0f, 0f), Vector3.one, false).transform;
            _divineSpiritRingB63 = ringMesh.Spawn("RingB", holder, Vector3.zero, Quaternion.Euler(-34f, 45f, 22f), Vector3.one * 1.24f, false).transform;

            var l = new GameObject("DivineSpiritLight").AddComponent<Light>();
            l.transform.SetParent(holder, false);
            l.type = LightType.Point;
            l.color = new Color(0.75f, 0.95f, 1.0f);
            l.range = 65f;
            l.intensity = 3.2f;

            SpawnAmbientParticles("DivineSpiritMotes63", heavenRoot, _divineSpiritLocalPos63, new Vector3(5.5f, 4.5f, 5.5f),
                new Color(0.72f, 0.96f, 1.0f, 0.78f), 0.28f, 0.65f, 4.2f, 24f, 1.4f);
        }

        static AssetMesh BuildSpiritRingMesh63(float radius, float thick)
        {
            var b = new MeshBuilder();
            int gold = b.Col(new Color(1.0f, 0.86f, 0.36f), 0.72f, 1.6f);
            const int Segs = 24;
            for (int i = 0; i < Segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / Segs;
                float a1 = (i + 1) * Mathf.PI * 2f / Segs;
                b.Beam(new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius),
                       new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius), thick, 6, gold);
            }
            return b.Build("DivineSpiritRing63");
        }

        void SpawnMergeOrb63(Vector3 startLocalPos, bool heaven)
        {
            Transform parent = heaven ? _heavenRoot : _hellRoot;
            if (parent == null) return;
            if (_orbGoldMesh63 == null)
            {
                var b = new MeshBuilder();
                int c = b.Col(new Color(0.65f, 0.98f, 1.0f), 0.9f, 3.0f);
                int g = b.Col(new Color(1.0f, 0.90f, 0.45f), 0.7f, 2.2f);
                b.Octa(Vector3.zero, 0.55f, c);
                b.Octa(Vector3.zero, 0.35f, g);
                _orbGoldMesh63 = b.Build("SoulAscendOrb63");
            }
            if (_orbCrimsonMesh63 == null)
            {
                var b = new MeshBuilder();
                int c = b.Col(new Color(1.0f, 0.28f, 0.08f), 0.8f, 3.2f);
                b.Octa(Vector3.zero, 0.60f, c);
                _orbCrimsonMesh63 = b.Build("SoulDarkOrb63");
            }

            var go = (heaven ? _orbGoldMesh63 : _orbCrimsonMesh63).Spawn("SoulMergeOrb", parent, startLocalPos + Vector3.up * 1.4f, Quaternion.identity, Vector3.one, false);
            _mergeOrbs63.Add(new SoulMergeOrb63
            {
                Tr = go.transform,
                Start = startLocalPos + Vector3.up * 1.4f,
                End = heaven ? _divineSpiritLocalPos63 : _darkLordAbsorbLocalPos63,
                T = 0f,
                Duration = 1.65f + (_mergeOrbs63.Count % 5) * 0.18f,
                Heaven = heaven
            });
        }

        void AnimateStage63(float dt)
        {
            float t = Time.unscaledTime;
            if (ViewingRealm == 1 && _divineSpiritCore63 != null)
            {
                _divineSpiritCore63.localPosition = _divineSpiritLocalPos63 + new Vector3(0f, Mathf.Sin(t * 1.2f) * 1.15f, 0f);
                if (_divineSpiritRingA63 != null) _divineSpiritRingA63.Rotate(0f, dt * 28f, dt * 14f, Space.Self);
                if (_divineSpiritRingB63 != null) _divineSpiritRingB63.Rotate(dt * 18f, -dt * 34f, 0f, Space.Self);
            }

            for (int i = _mergeOrbs63.Count - 1; i >= 0; i--)
            {
                var o = _mergeOrbs63[i];
                if (o.Tr == null) { _mergeOrbs63.RemoveAt(i); continue; }
                o.T += dt / Mathf.Max(0.2f, o.Duration);
                if (o.T >= 1f)
                {
                    Destroy(o.Tr.gameObject);
                    _mergeOrbs63.RemoveAt(i);
                    continue;
                }
                float u = Mathf.SmoothStep(0f, 1f, o.T);
                Vector3 p = Vector3.Lerp(o.Start, o.End, u);
                p.y += Mathf.Sin(u * Mathf.PI) * 24f;
                o.Tr.localPosition = p;
                o.Tr.Rotate(0f, dt * 240f, dt * 140f, Space.Self);
                float sc = Mathf.Lerp(1.1f, 0.35f, u * u);
                o.Tr.localScale = Vector3.one * sc;
            }
        }

        // ------------------------------------------------------------------ Unite with Divine Spirit / Dark Lord!

        public bool UniteSoulWithEntity63(AfterlifeSoul55 soul)
        {
            if (soul == null || soul.Realm == (int)AfterlifeRealm55.Queue) return false;
            bool heaven = soul.Realm == (int)AfterlifeRealm55.Heaven;
            Vector3 startPos = _rigs.TryGetValue(soul.SoulId, out var sr) && sr.Root != null
                ? sr.Root.localPosition
                : (heaven ? new Vector3(0f, 1f, PlazaZ) : new Vector3(0f, 1f, PlazaZ));

            if (SelectedSoul == soul) SelectedSoul = null;
            RemoveSingleSoulRig63(soul.SoulId);
            _souls.Remove(soul);

            float faith = heaven ? FaithPerSpiritUnion : FaithPerDarkLordUnion;
            if (heaven) UnitedWithSpiritCount++;
            else AbsorbedByDarkLordCount++;

            if (_settlements != null) _settlements.FaithSink?.Invoke(faith);
            if ((heaven && ViewingRealm == 1) || (!heaven && ViewingRealm == 2))
                SpawnMergeOrb63(startPos, heaven);

            SaveState();
            AudioManager.Play2D(heaven ? AudioManager.Sfx.Chime : AudioManager.Sfx.Thunder, 0.55f);
            Notifications.Post(heaven
                ? "Возз'єднання! Душа " + soul.FullName + " злилася з Божественним Духом (+" + Mathf.RoundToInt(faith) + " віри)."
                : "Поглинання! Азазель поглинув душу " + soul.FullName + " (+" + Mathf.RoundToInt(faith) + " віри).");
            return true;
        }

        /// <summary>Bulk clear overcrowding in Heaven (Divine Spirit) or Hell (Azazel). Skips souls pending reincarnation.</summary>
        public int UniteBatchWithEntity63(bool heaven, int maxCount)
        {
            int targetRealm = (int)(heaven ? AfterlifeRealm55.Heaven : AfterlifeRealm55.Hell);
            int count = 0;
            for (int i = 0; i < _souls.Count && (maxCount <= 0 || count < maxCount); )
            {
                var s = _souls[i];
                if (s.Realm != targetRealm || s.PendingReincarnation) { i++; continue; }

                Vector3 startPos = _rigs.TryGetValue(s.SoulId, out var sr) && sr.Root != null
                    ? sr.Root.localPosition
                    : new Vector3(0f, 1f, PlazaZ);
                if (SelectedSoul == s) SelectedSoul = null;
                RemoveSingleSoulRig63(s.SoulId);
                _souls.RemoveAt(i);
                if (count < 24 && ((heaven && ViewingRealm == 1) || (!heaven && ViewingRealm == 2)))
                    SpawnMergeOrb63(startPos, heaven);
                count++;
            }
            if (count == 0) return 0;

            float faith = count * (heaven ? FaithPerSpiritUnion : FaithPerDarkLordUnion);
            if (heaven) UnitedWithSpiritCount += count;
            else AbsorbedByDarkLordCount += count;

            if (_settlements != null) _settlements.FaithSink?.Invoke(faith);
            SaveState();
            AudioManager.Play2D(heaven ? AudioManager.Sfx.Chime : AudioManager.Sfx.Thunder, 0.65f);
            Notifications.Post(heaven
                ? "Возз'єднання з Божественним Духом: " + count + " душ злилося зі світлом (+" + Mathf.RoundToInt(faith) + " віри)!"
                : "Азазель поглинув " + count + " грішних душ (+" + Mathf.RoundToInt(faith) + " віри)!");
            return count;
        }

        // ------------------------------------------------------------------ Fast Incremental Soul Rigs & Queue Cap

        void RemoveSingleSoulRig63(int soulId)
        {
            if (!_rigs.TryGetValue(soulId, out var sr)) return;
            if (sr.Halo != null) _haloSpinners.Remove(sr.Halo);
            sr.Rig?.DestroyMeshes();
            if (sr.Root != null) Destroy(sr.Root.gameObject);
            _rigs.Remove(soulId);
        }

        SoulRig58 CreateSingleSoulRig63(AfterlifeSoul55 s, Vector3 localPos)
        {
            RemoveSingleSoulRig63(s.SoulId);
            if (_heavenRoot == null || _hellRoot == null) return null;

            bool inHell = s.Realm == (int)AfterlifeRealm55.Hell;
            bool inHeaven = s.Realm == (int)AfterlifeRealm55.Heaven;
            Transform parent = inHell ? _hellRoot : _heavenRoot;

            var root = new GameObject("Soul_" + s.SoulId + "_" + s.FirstName).transform;
            root.SetParent(parent, false);
            root.localPosition = localPos;
            root.localRotation = Quaternion.identity;

            var baseApp = EnsureAppearance(s).Clone();
            if (inHeaven)
            {
                baseApp.Clothes = new Color(0.95f, 0.93f, 0.84f);
                baseApp.Pants = new Color(0.86f, 0.80f, 0.64f);
            }
            else if (inHell)
            {
                baseApp.Skin = Color.Lerp(baseApp.Skin, new Color(0.58f, 0.50f, 0.48f), 0.35f);
                baseApp.Clothes = new Color(0.38f, 0.17f, 0.15f);
                baseApp.Pants = new Color(0.20f, 0.16f, 0.16f);
            }
            else
            {
                baseApp.Clothes = new Color(0.80f, 0.88f, 0.95f);
                baseApp.Pants = new Color(0.64f, 0.72f, 0.82f);
            }

            var sp = SpeciesRegistry.Get(string.IsNullOrEmpty(s.SpeciesId) ? "human" : s.SpeciesId);
            float age = s.AgeAtDeath > 0.01f ? s.AgeAtDeath : 28f;
            var stage = sp != null ? sp.StageOf(age) : (age < 10f ? LifeStage.Child : age < 18f ? LifeStage.Teen : age >= 55f ? LifeStage.Elder : LifeStage.Adult);
            var tempData = new VillagerData
            {
                Id = s.OriginalVillagerId > 0 ? s.OriginalVillagerId : 10000 + s.SoulId,
                Gender = s.Female ? Gender.Female : Gender.Male,
                AgeYears = age,
                SpeciesId = string.IsNullOrEmpty(s.SpeciesId) ? "human" : s.SpeciesId,
                Appearance = baseApp,
                Injuries61 = null,
                Prosthetics61 = null
            };

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root, false);
            float stageK = 1f;
            if (sp != null)
            {
                if (stage == LifeStage.Child)
                    stageK = sp.IsInfant(age) ? 0.55f : Mathf.Lerp(0.75f, 1.3f, Mathf.Clamp01(age / Mathf.Max(1f, sp.TeenAge)));
                else if (stage == LifeStage.Teen)
                    stageK = Mathf.Lerp(0.92f, 1.2f, Mathf.InverseLerp(sp.TeenAge, sp.AdultAge, age));
            }
            float bodyScale = (sp != null ? sp.BodyScale : 1f) * Mathf.Clamp(baseApp.Height, 0.85f, 1.15f) * stageK;
            visual.localScale = Vector3.one * bodyScale;

            var rig = CharacterBuilder.Create(visual, tempData, stage);
            HideAllProps(rig);

            if (rig.MouthFilter != null)
            {
                int mIdx = inHeaven ? 2 : (inHell ? 0 : 1);
                if (rig.MouthMeshes[mIdx] != null) rig.MouthFilter.sharedMesh = rig.MouthMeshes[mIdx];
            }

            Transform halo = null;
            if (inHeaven && rig.Joints[CharacterRig.JHead] != null)
            {
                float haloY = stage == LifeStage.Child ? 0.25f : 0.30f;
                var hGo = AssetLibrary.Halo34().Spawn("Halo", rig.Joints[CharacterRig.JHead],
                    new Vector3(0f, haloY, -0.02f), Quaternion.Euler(-8f, 0f, 0f), Vector3.one, false);
                halo = hGo.transform;
                _haloSpinners.Add(halo);
            }

            var sr = new SoulRig58
            {
                Root = root,
                Rig = rig,
                Halo = halo,
                Target = localPos,
                BlinkTimer = 1.5f + (s.SoulId % 7) * 0.5f,
                PauseTimer = (s.SoulId % 5) * 0.8f
            };
            _rigs[s.SoulId] = sr;
            return sr;
        }

        /// <summary>Ensures only the first MaxVisibleQueueOnBridge queued souls exist on the bridge, smoothly spawning newcomers at BridgeStartZ as space opens!</summary>
        void SyncVisibleQueueOnBridge63()
        {
            if (ViewingRealm != 1) return;
            int qIdx = 0;
            for (int i = 0; i < _souls.Count; i++)
            {
                var s = _souls[i];
                if (s.Realm != (int)AfterlifeRealm55.Queue) continue;
                if (qIdx < MaxVisibleQueueOnBridge)
                {
                    Vector3 slotPos = QueueSlot(qIdx);
                    if (!_rigs.TryGetValue(s.SoulId, out var sr) || sr.Root == null)
                    {
                        // Spawn newly visible queue soul cleanly at the far end of the bridge so it walks forward!
                        Vector3 entryPos = new Vector3(slotPos.x, 0.08f, Mathf.Max(BridgeStartZ + 3.5f, slotPos.z - 6f));
                        sr = CreateSingleSoulRig63(s, entryPos);
                    }
                    if (sr != null) sr.Target = slotPos;
                }
                else
                {
                    // Hide overflow queued souls until a spot on the bridge frees up!
                    if (_rigs.ContainsKey(s.SoulId)) RemoveSingleSoulRig63(s.SoulId);
                }
                qIdx++;
            }
        }
    }
}
