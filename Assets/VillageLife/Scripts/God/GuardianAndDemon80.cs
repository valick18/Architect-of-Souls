using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.God
{
    /// <summary>
    /// Stage 80: Guardian Angel & Tempter Demon God Powers!
    /// - Guardian Angel (Aid tab): hovers beside the chosen villager with glowing white wings & golden halo;
    ///   protects them from harm/sickness, keeps them from crimes/heresies, and boosts happiness & faith!
    /// - Tempter Demon (Wrath tab): hovers beside the chosen villager with crimson horns & dark bat wings;
    ///   whispers temptation, nudging them toward misdeeds, brawls, bad habits, heresy, and unrest!
    /// </summary>
    public sealed class GuardianAndDemon80 : MonoBehaviour
    {
        public static GuardianAndDemon80 Instance { get; private set; }

        sealed class SpiritCompanion
        {
            public int VillagerId;
            public bool IsAngel; // true = Guardian Angel, false = Tempter Demon
            public float RemainingSec;
            public float EffectTimer;
            public GameObject Go;
            public Transform WingL, WingR;
        }

        readonly List<SpiritCompanion> _companions = new List<SpiritCompanion>();
        static AssetMesh _angelMesh, _demonMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBoot()
        {
            if (Instance != null) return;
            var go = new GameObject("GuardianAndDemon80");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GuardianAndDemon80>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void ResetForNewWorld80()
        {
            for (int i = 0; i < _companions.Count; i++) if (_companions[i].Go != null) Destroy(_companions[i].Go);
            _companions.Clear();
        }

        public bool AssignSpirit(Vector3 dir, bool isAngel, out string message, out float harm)
        {
            harm = 0f;
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null || root.World == null)
            {
                message = "Світ не готовий";
                return false;
            }

            float R = root.World.Data.Radius;
            VillagerData best = null;
            float bestD = 18f;
            var all = root.SettlementSystem.Villagers;
            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];
                if (v == null || !v.Alive || v.Carried) continue;
                float d = SphericalMath.ArcDistance(v.Position, dir, R);
                if (d < bestD) { bestD = d; best = v; }
            }

            if (best == null)
            {
                message = "Поруч немає людини, до якої можна відправити " + (isAngel ? "Ангела-охоронця." : "Демона-спокусника.");
                return false;
            }

            // Stage 82 (report 124733): clicking GuardianAngel/TempterDemon on a villager who ALREADY has a spirit
            // dismisses/banishes it! (Angel cancels Angel OR banishes Demon; Demon cancels Demon!)
            for (int i = _companions.Count - 1; i >= 0; i--)
            {
                if (_companions[i].VillagerId == best.Id)
                {
                    bool wasAngel = _companions[i].IsAngel;
                    if (_companions[i].Go != null) Destroy(_companions[i].Go);
                    _companions.RemoveAt(i);
                    Vector3 up = best.Position.normalized;
                    Vector3 fxPos = root.World.ApproxSurfacePoint(best.Position) + up * 1.6f;
                    if (isAngel && wasAngel)
                    {
                        GestureFx.Sparkles(fxPos, up, new Color(0.95f, 0.96f, 1f), 14, 1.2f, 0f);
                        message = Loc.T("Бог відкликав Ангела-охоронця від " + best.FullName + ".", "God dismissed the Guardian Angel from " + best.FullName + ".");
                        Notifications.Post(message, best.Position);
                        return true;
                    }
                    if (isAngel && !wasAngel)
                    {
                        GestureFx.Sparkles(fxPos, up, new Color(1f, 0.92f, 0.45f), 20, 1.6f, 0f);
                        best.Heresy74 = 0;
                        message = Loc.T("Бог вигнав Демона-спокусника від " + best.FullName + "!", "God banished the Tempter Demon from " + best.FullName + "!");
                        Notifications.Post(message, best.Position);
                        return true;
                    }
                    if (!isAngel && !wasAngel)
                    {
                        GestureFx.Sparkles(fxPos, up, new Color(0.85f, 0.35f, 0.35f), 14, 1.2f, 0f);
                        message = Loc.T("Бог відкликав Демона-спокусника від " + best.FullName + ".", "God dismissed the Tempter Demon from " + best.FullName + ".");
                        Notifications.Post(message, best.Position);
                        return true;
                    }
                }
            }

            // Stage 82 + 81 fix: miniature shoulder-sized Guardian Angel & Tempter Demon (0.26 scale!)
            Transform wingL = null, wingR = null;
            GameObject go = VillageLife.Afterlife.AfterlifeManager55.SpawnCompanionSpirit82(transform, isAngel, 0.26f, out wingL, out wingR);
            if (go == null)
            {
                var mesh = isAngel ? GetAngelMesh() : GetDemonMesh();
                go = mesh.Spawn(isAngel ? "GuardianAngel80" : "TempterDemon80", transform, Vector3.zero, Quaternion.identity, Vector3.one * 0.65f, false);
            }
            // Place immediately beside the villager so it's visible even when the game is Paused!
            var initView = VillagerView.Find(best.Id);
            Vector3 initUp = best.Position.normalized;
            Vector3 initBase = initView != null ? initView.HeadWorld : (root.World.ApproxSurfacePoint(best.Position) + initUp * 1.6f);
            Vector3 initSide = Vector3.Cross(initUp, Mathf.Abs(initUp.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            go.transform.position = initBase + initSide * 0.65f + initUp * 0.35f;
            go.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(initBase - go.transform.position, initUp).normalized, initUp);

            _companions.Add(new SpiritCompanion
            {
                VillagerId = best.Id,
                IsAngel = isAngel,
                RemainingSec = 180f, // 3 real minutes of companionship
                EffectTimer = 1.5f,
                Go = go,
                WingL = wingL,
                WingR = wingR
            });

            if (isAngel)
            {
                best.Health = Mathf.Min(100f, best.Health + 25f);
                best.Sick = false;
                best.Heresy74 = 0;
                message = "Ангел-охоронець прилетів оберігати " + best.FullName + "!";
            }
            else
            {
                harm = 8f;
                message = "Демон-спокусник почав підбурювати " + best.FullName + "!";
            }
            Notifications.Post(message, best.Position);
            return true;
        }

        void Update()
        {
            var root = GameRoot.Instance;
            if (root == null || root.Clock == null || root.SettlementSystem == null) return;
            if (root.Clock.State.IsPaused) return;

            float dt = Time.deltaTime;
            float simDt = dt * Mathf.Clamp(root.Clock.State.Speed, 0.25f, 4f);

            for (int i = _companions.Count - 1; i >= 0; i--)
            {
                var c = _companions[i];
                var v = root.SettlementSystem.GetVillager(c.VillagerId);
                c.RemainingSec -= dt;
                if (v == null || !v.Alive || c.RemainingSec <= 0f || c.Go == null)
                {
                    if (c.Go != null) Destroy(c.Go);
                    _companions.RemoveAt(i);
                    continue;
                }

                // Hover and gently orbit beside the villager's shoulder
                var view = VillagerView.Find(v.Id);
                Vector3 up = v.Position.normalized;
                Vector3 basePos = view != null ? view.HeadWorld : (root.World.ApproxSurfacePoint(v.Position) + up * 1.6f);
                float ang = Time.time * (c.IsAngel ? 1.4f : 2.1f) + c.VillagerId;
                Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 fwd = Vector3.Cross(side, up).normalized;
                float bob = Mathf.Sin(Time.time * 3.4f + i) * 0.10f;
                Vector3 pos = basePos + (side * Mathf.Cos(ang) + fwd * Mathf.Sin(ang)) * 0.44f + up * (0.34f + bob);
                c.Go.transform.position = pos;
                c.Go.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(basePos - pos, up).normalized, up);
                float flap = Mathf.Sin(Time.time * (c.IsAngel ? 5.2f : 7.0f) + i) * 22f;
                if (c.WingL != null) c.WingL.localRotation = Quaternion.Euler(0f, flap, 0f);
                if (c.WingR != null) c.WingR.localRotation = Quaternion.Euler(0f, -flap, 0f);

                // Periodic gameplay effects
                c.EffectTimer -= simDt;
                if (c.EffectTimer <= 0f)
                {
                    c.EffectTimer = 5.5f;
                    if (c.IsAngel)
                    {
                        // Guardian Angel: protects health, cures illness, inspires good deeds, boosts happiness!
                        if (v.Health < 95f) v.Health = Mathf.Min(100f, v.Health + 18f);
                        if (v.Sick) v.Sick = false;
                        v.Heresy74 = 0;
                        v.Drinks74 = false;
                        v.Smokes74 = false;
                        if (v.Misdeeds > 0) v.Misdeeds--;
                        v.Happiness = Mathf.Min(100f, v.Happiness + 8f);
                        if (v.Need(NeedType.Safety) < 90f) v.SetNeed(NeedType.Safety, 95f);

                        // Stage 81: If assigned to a Settlement Ruler, Angel inspires peace & improves diplomatic relations!
                        var sm = root.SettlementSystem;
                        var s = sm.GetSettlement(v.SettlementId);
                        bool isRuler = s != null && (s.LeaderId == v.Id || (s.Monarchy42 != null && s.Monarchy42.RulerId == v.Id));
                        if (isRuler && sm.Settlements.Count > 1)
                        {
                            // First try to diplomatically settle an active war
                            if (s.Wars != null && s.Wars.Count > 0 && Random.value < 0.38f)
                            {
                                var foe = sm.GetSettlement(s.Wars[0].EnemyId);
                                if (foe != null && foe.Population > 0)
                                {
                                    sm.MakePeace(s, foe, Loc.T("дипломатія під надиханням Ангела", "Angel-inspired diplomacy"));
                                    Notifications.Post(Loc.T("Ангел-охоронець надихнув правителя «" + s.Name + "» укласти мир із «" + foe.Name + "»!", "A Guardian Angel inspired the ruler of «" + s.Name + "» to make peace with «" + foe.Name + "»!"), v.Position);
                                }
                            }
                            else if (Random.value < 0.45f)
                            {
                                // Improve diplomatic relations with all neighbors!
                                for (int si = 0; si < sm.Settlements.Count; si++)
                                {
                                    var other = sm.Settlements[si];
                                    if (other == null || other == s || other.Population <= 0) continue;
                                    sm.ChangeRelation(s, other, 12f);
                                }
                                FloatingText.Spawn(pos + up * 0.35f, up, Loc.T("Дипломатія Ангела (+відносини)", "Angel diplomacy (+relations)"), new Color(0.65f, 0.96f, 1f), 13, 0f, 1.9f);
                            }
                        }
                        else if (Random.value < 0.25f)
                            FloatingText.Spawn(pos + up * 0.35f, up, Loc.T("Ангел надихає на добро!", "Angel inspires good deeds!"), new Color(1f, 0.95f, 0.62f), 13, 0f, 1.8f);
                    }
                    else
                    {
                        // Stage 82 (report 124733): Church (Shrine) automatically exorcises a Tempter Demon if the villager comes near!
                        var s = root.SettlementSystem.GetSettlement(v.SettlementId);
                        if (s != null && s.Buildings != null && root.World != null)
                        {
                            float R = root.World.Data.Radius;
                            bool banishedByChurch = false;
                            for (int bi = 0; bi < s.Buildings.Count; bi++)
                            {
                                var b = s.Buildings[bi];
                                if (b != null && b.Type == VillageLife.Buildings.BuildingType.Shrine && b.Usable && !b.Burned &&
                                    SphericalMath.ArcDistance(v.Position, b.Position, R) <= 11.5f)
                                {
                                    banishedByChurch = true;
                                    break;
                                }
                            }
                            if (banishedByChurch)
                            {
                                GestureFx.Sparkles(pos, up, new Color(1f, 0.94f, 0.55f), 20, 1.5f, 0f);
                                FloatingText.Spawn(pos + up * 0.4f, up, Loc.T("Церква вигнала демона!", "Church banished the demon!"), new Color(1f, 0.95f, 0.60f), 13, 0f, 2.0f);
                                Notifications.Post(Loc.T("У церкві «" + s.Name + "» вигнали Демона-спокусника від " + v.FullName + "!", "The church in «" + s.Name + "» banished the Tempter Demon from " + v.FullName + "!"), v.Position);
                                if (c.Go != null) Destroy(c.Go);
                                _companions.RemoveAt(i);
                                continue;
                            }
                        }

                        // Tempter Demon: whispers temptation, fuels misdeeds, habits, heresy & unrest!
                        v.Misdeeds++;
                        v.Happiness = Mathf.Max(15f, v.Happiness - 7f);
                        if (Random.value < 0.35f) v.Drinks74 = true;
                        if (Random.value < 0.30f) v.Smokes74 = true;
                        if (v.Heresy74 == 0 && Random.value < 0.35f) v.Heresy74 = 1;
                        if (s != null && s.Monarchy42 != null) s.Monarchy42.Unrest = Mathf.Min(100f, s.Monarchy42.Unrest + 3.5f);

                        // Stage 81: If assigned to a Settlement Ruler, Demon provokes hostility & high chance of declaring WAR!
                        var sm = root.SettlementSystem;
                        bool isRuler = s != null && (s.LeaderId == v.Id || (s.Monarchy42 != null && s.Monarchy42.RulerId == v.Id));
                        if (isRuler && sm.Settlements.Count > 1)
                        {
                            SettlementData target = null;
                            for (int si = 0; si < sm.Settlements.Count; si++)
                            {
                                var other = sm.Settlements[si];
                                if (other == null || other == s || other.Population <= 0 || sm.AtWar(s, other)) continue;
                                sm.ChangeRelation(s, other, -14f);
                                if (target == null || Random.value < 0.45f) target = other;
                            }
                            if (target != null && Random.value < 0.32f)
                            {
                                if (sm.DeclareWar(s, target, Loc.T("підбурювання Демона-спокусника", "Tempter Demon's provocation")))
                                    Notifications.Post(Loc.T("Демон-спокусник підбурив правителя «" + s.Name + "» оголосити війну «" + target.Name + "»!", "A Tempter Demon provoked the ruler of «" + s.Name + "» into declaring war on «" + target.Name + "»!"), v.Position);
                            }
                            else if (Random.value < 0.35f)
                                FloatingText.Spawn(pos + up * 0.35f, up, Loc.T("Демон підбурює до війни!", "Demon incites war!"), new Color(1f, 0.22f, 0.24f), 13, 0f, 1.9f);
                        }
                        else if (Random.value < 0.30f)
                            FloatingText.Spawn(pos + up * 0.35f, up, Loc.T("Демон спокушає на зло...", "Demon tempts to evil..."), new Color(0.95f, 0.24f, 0.28f), 13, 0f, 1.8f);
                    }
                }
            }
        }

        static AssetMesh GetAngelMesh()
        {
            if (_angelMesh != null && _angelMesh.Mesh != null) return _angelMesh;
            var b = new MeshBuilder();
            int robe = b.Col(new Color(0.96f, 0.97f, 1f), 0.15f, 0.9f);
            int gold = b.Col(new Color(1f, 0.86f, 0.30f), 0.3f, 2.2f);
            int wing = b.Col(new Color(0.92f, 0.96f, 1f), 0.1f, 1.4f);
            b.Cylinder(new Vector3(0f, 0f, 0f), 0.11f, 0.06f, 0.32f, 8, robe);
            b.Ellipsoid(new Vector3(0f, 0.23f, 0f), Vector3.one * 0.085f, 5, 7, robe);
            b.Cylinder(new Vector3(0f, 0.35f, 0f), 0.095f, 0.095f, 0.022f, 10, gold);
            b.Box(new Vector3(-0.18f, 0.12f, -0.05f), new Vector3(0.24f, 0.14f, 0.03f), wing);
            b.Box(new Vector3(0.18f, 0.12f, -0.05f), new Vector3(0.24f, 0.14f, 0.03f), wing);
            _angelMesh = b.Build("GuardianAngel80");
            return _angelMesh;
        }

        static AssetMesh GetDemonMesh()
        {
            if (_demonMesh != null && _demonMesh.Mesh != null) return _demonMesh;
            var b = new MeshBuilder();
            int body = b.Col(new Color(0.76f, 0.12f, 0.14f), 0.25f, 0.7f);
            int wing = b.Col(new Color(0.22f, 0.08f, 0.12f), 0.20f);
            int horn = b.Col(new Color(0.16f, 0.14f, 0.16f), 0.35f);
            int eye = b.Col(new Color(1f, 0.72f, 0.10f), 0.2f, 2.4f);
            b.Cylinder(Vector3.zero, 0.10f, 0.07f, 0.30f, 7, body);
            b.Ellipsoid(new Vector3(0f, 0.22f, 0f), Vector3.one * 0.085f, 5, 7, body);
            b.Cylinder(new Vector3(-0.05f, 0.32f, 0f), 0.022f, 0.005f, 0.10f, 5, horn);
            b.Cylinder(new Vector3(0.05f, 0.32f, 0f), 0.022f, 0.005f, 0.10f, 5, horn);
            b.Box(new Vector3(0f, 0.23f, 0.078f), new Vector3(0.08f, 0.025f, 0.02f), eye);
            b.Box(new Vector3(-0.20f, 0.12f, -0.05f), new Vector3(0.28f, 0.16f, 0.03f), wing);
            b.Box(new Vector3(0.20f, 0.12f, -0.05f), new Vector3(0.28f, 0.16f, 0.03f), wing);
            _demonMesh = b.Build("TempterDemon80");
            return _demonMesh;
        }
    }
}
