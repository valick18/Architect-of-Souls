using System.Collections.Generic;
using UnityEngine;
using VillageLife.Graphics;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>A war party on the move (runtime only, like caravans). Members are real villagers driven by the
    /// SettlementManager: they march in formation, fight at the enemy camp and walk home with the loot.</summary>
    public sealed class Warband
    {
        public int Id;
        public int FromId, ToId;
        public readonly List<VillagerData> Members = new List<VillagerData>();
        public readonly List<VillagerData> Defenders = new List<VillagerData>();
        /// <summary>0 = marching, 1 = fighting at the enemy camp, 2 = going home.</summary>
        public int Phase;
        public Vector3 Start, End, Position, Heading;
        public float Distance, Travelled, BattleMinutes;
        public Stockpile Loot = new Stockpile();
        public bool LedByGod;
        public Color Banner = Color.white;
        public GameObject ShipView71;   // Stage 71 (report 151640): warship transport when crossing seas!
        internal SettlementRuntime HomeRt, TargetRt;
        public string PhaseName => Phase == 0 ? "марш" : Phase == 1 ? "битва" : "повернення";
    }

    /// <summary>
    /// Stage 10: wars you can see. Raids are no longer abstract: the attacker sends a warband of its bravest adults
    /// that marches to the enemy, the defenders rally at their campfire, both sides fight there (Fight animations,
    /// spears and clubs) for about 45 game minutes, the battle is resolved from the fighters who are actually there
    /// (their health, bravery, weapons, fortifications, and the god's body if it fights among them), then the
    /// survivors walk home with the loot. Also: visible fistfights inside villages, dynastic marriages and feasts
    /// between allies.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float WarbandSpeed = 1.05f;        // world units per game minute (a brisk walk)
        public const float BattleDuration = 45f;        // game minutes at the enemy camp
        public const float GodPresenceRange = 25f;
        public const int MaxWarband = 8;

        readonly List<Warband> _warbands = new List<Warband>();
        int _nextWarbandId = 1;

        sealed class Fistfight
        {
            public float Beat;   // Stage 12: game minutes until the next visible exchange of blows
            public VillagerData A, B;
            public float Minutes;
        }
        readonly List<Fistfight> _fistfights = new List<Fistfight>();

        public IReadOnlyList<Warband> Warbands => _warbands;

        public bool HasWarbandBetween(int from, int to)
        {
            foreach (var w in _warbands) if (w.FromId == from && w.ToId == to) return true;
            return false;
        }

        // ---------- launching ----------

        /// <summary>Stage 71 (report 152214): checks whether villager v matches the settlement's conscription policy (0=M&amp;F, 1=Men, 2=Women, 3=All Teen+).</summary>
        static bool MatchesConscription71(SettlementData s, VillagerData v)
        {
            if (v == null || !v.Alive || v.IsCaptive) return false;
            var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
            int pol = s != null ? s.ConscriptionPolicy71 : 0;
            if (pol == 3) return stage >= LifeStage.Teen;
            if (stage != LifeStage.Adult) return false;
            if (pol == 1) return v.Gender == Gender.Male;
            if (pol == 2) return v.Gender == Gender.Female;
            return true;
        }

        int CountEligibleWarriors71(SettlementRuntime rt)
        {
            if (rt == null || rt.Data == null) return 0;
            int n = 0;
            foreach (var v in rt.Residents)
                if (MatchesConscription71(rt.Data, v) && !v.Sick && v.Health >= 25f) n++;
            return n;
        }

        /// <summary>Sends a war party from att to def. Returns null when there are not enough fighters.</summary>
        public Warband LaunchWarband(SettlementRuntime att, SettlementRuntime def, bool ledByGod)
        {
            if (att == null || def == null || att == def || HasWarbandBetween(att.Data.Id, def.Data.Id)) return null;
            var fighters = new List<VillagerData>();
            int adults = 0;
            foreach (var v in att.Residents)
            {
                if (!v.Alive || v.IsCaptive) continue;
                if (!IsChild(v)) adults++;
                if (!MatchesConscription71(att.Data, v)) continue;
                if (!MayFight(v, false, false, false) || v.Sick || v.Health < 50f || v.Possessed || v.Carried || v.Brawling || v.CampaignId != 0 || v.CaravanId30 != 0 || v.Traits == null) continue;   // Stage 30: not those away with a caravan
                if (CarriesBaby(v)) continue;   // Stage 24: a mother with a baby stays at home
                if (att.Data.ConscriptionPolicy71 != 3 && SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Elder) continue;
                fighters.Add(v);
            }
            int want = Mathf.Clamp(Mathf.RoundToInt(fighters.Count * 0.5f), 2, MaxWarband);
            want = Mathf.Min(want, Mathf.Max(0, adults - 2)); // somebody stays at home
            if (fighters.Count < 2 || want < 2) return null;
            fighters.Sort((a, b) => (b.Traits.Bravery + b.Traits.Aggression * 0.5f).CompareTo(a.Traits.Bravery + a.Traits.Aggression * 0.5f));
            var wb = new Warband
            {
                Id = _nextWarbandId++,
                FromId = att.Data.Id,
                ToId = def.Data.Id,
                HomeRt = att,
                TargetRt = def,
                LedByGod = ledByGod,
                Banner = att.Data.Banner
            };
            for (int i = 0; i < want; i++)
            {
                var v = fighters[i];
                _brain.StopCurrent(v, att);
                v.CampaignId = wb.Id;
                v.Action = ActionType.Wander;
                v.Phase = ActionPhase.Moving;
                v.HasLookAt = false;
                if (_views.TryGetValue(v.Id, out var view) && view != null) view.transform.SetParent(transform, true); // visible far from home
                wb.Members.Add(v);
            }
            Vector3 stop = SphericalMath.MoveTowards(def.Camp, att.Camp, (def.Radius * 0.35f + 6f) / _planet.Data.Radius);
            StartWarbandLeg(wb, att.Camp, stop);
            _warbands.Add(wb);
            Notifications.Post("ПОХІД: загін «" + att.Data.Name + "» (" + wb.Members.Count + " воїнів" + (ledByGod ? ", з ними бог у людському тілі" : "") +
                               ") вирушив на «" + def.Data.Name + "». Дорога займе близько " + Mathf.CeilToInt(wb.Distance / WarbandSpeed / 60f) + " год.");
            return wb;
        }

        void StartWarbandLeg(Warband wb, Vector3 from, Vector3 to)
        {
            wb.Start = from.normalized;
            wb.End = to.normalized;
            wb.Distance = SphericalMath.ArcDistance(wb.Start, wb.End, _planet.Data.Radius);
            wb.Travelled = 0f;
            wb.Position = wb.Start;
            wb.Heading = SphericalMath.ProjectTangent(wb.End - wb.Start, wb.Start, Vector3.up);
        }

        // ---------- ticking ----------

        void TickCampaigns(float minutes)
        {
            TickFistfights(minutes);
            if (_warbands.Count == 0) return;
            float R = _planet.Data.Radius;
            for (int i = _warbands.Count - 1; i >= 0; i--)
            {
                var wb = _warbands[i];
                if (!_runtimeById.TryGetValue(wb.FromId, out var home) || !ReferenceEquals(home, wb.HomeRt)) { DisbandWarband(i, null); continue; }
                wb.Members.RemoveAll(m => m == null || !m.Alive);
                for (int k = wb.Members.Count - 1; k >= 0; k--)
                    if (wb.Members[k].SettlementId != wb.FromId) { ReleaseMember(wb.Members[k], GetRuntime(wb.Members[k].SettlementId)); wb.Members.RemoveAt(k); }
                if (wb.Members.Count == 0) { DisbandWarband(i, "Загін «" + wb.HomeRt.Data.Name + "» поліг увесь, додому ніхто не повернувся."); continue; }
                foreach (var m in wb.Members) Provision(m);

                if (wb.Phase != 2)
                {
                    bool targetGone = !_runtimeById.TryGetValue(wb.ToId, out var tgt) || !ReferenceEquals(tgt, wb.TargetRt) || tgt.Population == 0;
                    if (targetGone || !AtWar(wb.HomeRt.Data, wb.TargetRt.Data))
                    {
                        ReleaseDefenders(wb);
                        TurnHome(wb);
                        Notifications.Post("Загін «" + wb.HomeRt.Data.Name + "» повертає додому: " + (targetGone ? "ворога більше немає" : "надійшла звістка про мир"));
                        continue;
                    }
                }

                if (wb.Phase == 1)
                {
                    wb.BattleMinutes -= minutes;
                    AnimateBattle(wb, minutes);
                    if (wb.BattleMinutes <= 0f) ResolveCampaignBattle(wb);
                    continue;
                }

                // Stage 68 (report 225747): if wild wolves/bears attack warband members on the march, warriors immediately fight back and kill them!
                if (DefendWarbandFromPredators68(wb, minutes, R)) continue;

                bool hasCavalry67 = TechTree.Has(wb.HomeRt.Data, TechId.HorseRiding);
                bool atSea71 = _planet.Data.IsWater(wb.Position);
                float speedMult = atSea71 ? 1.65f : (hasCavalry67 ? 1.38f : 1f);
                wb.Travelled += WarbandSpeed * speedMult * minutes;
                float t = Mathf.Min(wb.Travelled, wb.Distance);
                wb.Position = SphericalMath.MoveTowards(wb.Start, wb.End, t / R);
                wb.Heading = SphericalMath.ProjectTangent(wb.End - wb.Position, wb.Position, wb.Heading);
                // Stage 71 (report 151640): warbands crossing the sea sail aboard a real Warship instead of swimming!
                UpdateWarbandShip71(wb, R);
                PlaceInFormation(wb, R);
                if (wb.Travelled < wb.Distance) continue;
                if (wb.Phase == 0) BeginBattle(wb);
                else { ReturnHome(wb); _warbands.RemoveAt(i); }
            }
        }

        bool DefendWarbandFromPredators68(Warband wb, float minutes, float R)
        {
            var am = VillageLife.Animals.AnimalManager.Instance;
            if (am == null || wb.Members.Count == 0) return false;
            VillageLife.Animals.AnimalData threat = null;
            float best = 14f;
            var all = am.Animals;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                if (a == null || !a.Alive || a.Tame || !VillageLife.Animals.AnimalInfo.IsPredator(a.Kind)) continue;
                bool attackingMember = false;
                if (a.TargetVillagerId >= 0)
                {
                    for (int m = 0; m < wb.Members.Count; m++)
                        if (wb.Members[m] != null && wb.Members[m].Id == a.TargetVillagerId) { attackingMember = true; break; }
                }
                float d = SphericalMath.ArcDistance(a.Position, wb.Position, R);
                if (!attackingMember && a.State != VillageLife.Animals.AnimalState.Chase && a.State != VillageLife.Animals.AnimalState.Attack && a.State != VillageLife.Animals.AnimalState.Raid && d > 7f)
                    continue;
                if (d < best) { best = d; threat = a; }
            }
            if (threat == null) return false;

            for (int k = 0; k < wb.Members.Count; k++)
            {
                var m = wb.Members[k];
                if (m == null || !m.Alive || m.Possessed) continue;
                m.PreviousPosition = m.Position;
                float dist = SphericalMath.ArcDistance(m.Position, threat.Position, R);
                if (dist > 1.8f)
                {
                    float step = Mathf.Min(dist - 1.3f, WarbandSpeed * (m.Mounted67 ? 2.2f : 1.7f) * minutes);
                    m.Position = m.Destination = SphericalMath.MoveTowards(m.Position, threat.Position, step / R);
                    m.Action = ActionType.Fight;
                    m.Phase = ActionPhase.Moving;
                    m.HasLookAt = false;
                }
                else
                {
                    m.Destination = m.Position;
                    m.Action = ActionType.Fight;
                    m.Phase = ActionPhase.Performing;
                    m.LookAt = threat.Position;
                    m.HasLookAt = true;
                    float cmdMult = VillageLife.God.CommandmentsSystem90.Instance != null ? VillageLife.God.CommandmentsSystem90.Instance.CombatMultiplier(m.SpeciesId) : 1f;
            float dmg = (6f + (m.Traits != null ? m.Traits.Bravery * 4f : 2f)) * TechTree.MilitaryFactor(wb.HomeRt.Data) * cmdMult * minutes;
                    am.Damage(threat, dmg, m);
                    if (_rng.NextDouble() < 0.25 * minutes)
                        VillagerView.Play(m.Id, k % 2 == 0 ? Gesture.Slash : Gesture.Thrust, 0f);
                }
            }
            return true;
        }

        static void Provision(VillagerData m)
        {
            // they carry provisions: nobody starves on the march
            if (m.Need(NeedType.Food) < 35f) m.SetNeed(NeedType.Food, 35f);
            if (m.Need(NeedType.Water) < 35f) m.SetNeed(NeedType.Water, 35f);
            if (m.Need(NeedType.Sleep) < 25f) m.SetNeed(NeedType.Sleep, 25f);
        }

        void PlaceInFormation(Warband wb, float R)
        {
            // Stage 67: structured military column! Commander in front vanguard, Shield-line in rank 1, Spearmen in rank 2, Cavalry on flanks!
            Vector3 up = wb.Position;
            Vector3 fwd = wb.Heading;
            Vector3 right = Vector3.Cross(up, fwd);
            bool hasCavalry = wb.HomeRt != null && TechTree.Has(wb.HomeRt.Data, TechId.HorseRiding);
            for (int k = 0; k < wb.Members.Count; k++)
            {
                var m = wb.Members[k];
                if (m.Possessed) continue; // the god walks this body himself
                float side, back;
                bool flankRider = hasCavalry && (k == 0 || k >= wb.Members.Count - 2);
                if (k == 0) { side = 0f; back = -1.6f; }   // Commander at the spearhead!
                else if (flankRider)
                {
                    side = (k % 2 == 0 ? -3.4f : 3.4f);
                    back = 0.6f;
                }
                else
                {
                    int idx = k - 1;
                    int rank = idx / 4;
                    int col = idx % 4;
                    side = (col - 1.5f) * 1.45f;
                    back = rank * 1.85f;
                }
                Vector3 off = right * side - fwd * back;
                Vector3 p = off.sqrMagnitude > 1e-6f ? SphericalMath.Rotate(up, off, off.magnitude / R) : up;
                m.PreviousPosition = m.Position;
                m.Position = m.Destination = p;
                m.Mounted67 = flankRider;
                m.Action = ActionType.Wander;
                m.Phase = ActionPhase.Moving;
                m.HasLookAt = false;
            }
        }

        void BeginBattle(Warband wb)
        {
            wb.Phase = 1;
            wb.BattleMinutes = BattleDuration;
            var def = wb.TargetRt;
            int want = wb.Members.Count + 2;
            var pool = new List<VillagerData>();
            foreach (var v in def.Residents)
                if (MayFight(v, false, true, false) && !v.Possessed && !v.Carried && !v.Brawling && v.CampaignId == 0 && v.CaravanId30 == 0 && v.Traits != null && v.Health > 25f && !CarriesBaby(v)) pool.Add(v);   // war draft
            pool.Sort((a, b) => b.Traits.Bravery.CompareTo(a.Traits.Bravery));
            for (int i = 0; i < pool.Count && wb.Defenders.Count < want; i++)
            {
                var v = pool[i];
                _brain.StopCurrent(v, def);
                v.CampaignId = -wb.Id;   // negative: defending against this warband
                wb.Defenders.Add(v);
            }
            // Tactical battle-cry war horn & spark burst on arrival!
            if (_planet != null && _planet.TryGetGround(wb.Position, out var bg, out _))
                GestureFx.Sparkles(bg + wb.Position.normalized * 1.6f, wb.Position.normalized, wb.Banner, 18, 3.2f, 0f);
            Notifications.Post("БИТВА: військо «" + wb.HomeRt.Data.Name + "» (" + wb.Members.Count + " бійців у строю) штурмує «" + def.Data.Name +
                               "»! На оборону вийшли " + wb.Defenders.Count + " захисників.");
        }

        void AnimateBattle(Warband wb, float minutes)
        {
            // Stage 67: 3-phase tactical battle (1: Shield-Line Formation & Battle Cry -> 2: Paired Melee Duels with Blade Sparks & Gestures -> 3: Flanking Surge / Morale Push)
            float R = _planet.Data.Radius;
            float progress = 1f - Mathf.Clamp01(wb.BattleMinutes / BattleDuration);
            Vector3 up = wb.Position.normalized;
            Vector3 fwd = wb.Heading.sqrMagnitude > 0.01f ? SphericalMath.ProjectTangent(wb.Heading, up, Vector3.forward) : SphericalMath.ProjectTangent(Vector3.forward, up, Vector3.right);
            Vector3 right = Vector3.Cross(up, fwd).normalized;

            int attCount = wb.Members.Count;
            int defCount = wb.Defenders.Count;
            for (int sideIdx = 0; sideIdx < 2; sideIdx++)
            {
                bool attacker = sideIdx == 0;
                var friends = attacker ? wb.Members : wb.Defenders;
                var foes = attacker ? wb.Defenders : wb.Members;
                float sideSign = attacker ? -1f : 1f;
                for (int k = 0; k < friends.Count; k++)
                {
                    var v = friends[k];
                    if (v == null || !v.Alive || v.Possessed) continue;
                    v.PreviousPosition = v.Position;
                    // Phase 1 (0..22%): Form disciplined opposing battle lines across a 4.5-unit clash zone before charging!
                    if (progress < 0.22f)
                    {
                        int rank = k / 4;
                        int col = k % 4;
                        float spread = (col - 1.5f) * 1.55f;
                        float depth = (2.3f + rank * 1.6f) * sideSign;
                        Vector3 off = right * spread + fwd * depth;
                        Vector3 slot = off.sqrMagnitude > 1e-6f ? SphericalMath.Rotate(up, off, off.magnitude / R) : up;
                        float distSlot = SphericalMath.ArcDistance(v.Position, slot, R);
                        if (distSlot > 0.7f)
                        {
                            v.Position = SphericalMath.MoveTowards(v.Position, slot, Mathf.Min(distSlot, WarbandSpeed * 1.8f * minutes) / R);
                            v.Action = ActionType.Wander;
                            v.Phase = ActionPhase.Moving;
                            v.HasLookAt = false;
                        }
                        else
                        {
                            v.Action = ActionType.Fight;
                            v.Phase = ActionPhase.Performing;
                            v.LookAt = SphericalMath.Rotate(up, fwd * -sideSign, 4f / R);
                            v.HasLookAt = true;
                            if (_rng.NextDouble() < 0.08 * minutes)
                                VillagerView.Play(v.Id, k == 0 ? Gesture.Cheer : Gesture.Block, 0.8f);
                        }
                        v.Destination = v.Position;
                        continue;
                    }

                    // Phase 2 & 3 (22..100%): Structured paired duels + flanking clashes + real weapon gestures & metallic hit sparks!
                    VillagerData foe = null;
                    if (foes.Count > 0 && foes[k % foes.Count] != null && foes[k % foes.Count].Alive)
                        foe = foes[k % foes.Count];
                    else
                    {
                        float best = float.MaxValue;
                        foreach (var f in foes)
                        {
                            if (f == null || !f.Alive) continue;
                            float d = SphericalMath.ArcDistance(v.Position, f.Position, R);
                            if (d < best) { best = d; foe = f; }
                        }
                    }
                    Vector3 goal = foe != null ? foe.Position : wb.Position;
                    float dist = SphericalMath.ArcDistance(v.Position, goal, R);
                    var myRt = attacker ? wb.HomeRt : wb.TargetRt;
                    var foeRt = attacker ? wb.TargetRt : wb.HomeRt;
                    bool hasGun = myRt != null && (TechTree.Has(myRt.Data, TechId.Revolvers) || TechTree.Has(myRt.Data, TechId.Pistols) || TechTree.Has(myRt.Data, TechId.AssaultRifles) || TechTree.Has(myRt.Data, TechId.Gunpowder));
                    float engageDist = hasGun ? 7.5f : 1.35f;
                    if (dist > engageDist)
                    {
                        float step = Mathf.Min(dist - (engageDist - 0.3f), WarbandSpeed * (v.Mounted67 ? 2.1f : 1.65f) * minutes);
                        v.Position = SphericalMath.MoveTowards(v.Position, goal, step / R);
                        v.Action = ActionType.Wander;
                        v.Phase = ActionPhase.Moving;
                        v.HasLookAt = false;
                    }
                    else
                    {
                        v.Action = ActionType.Fight;
                        v.Phase = ActionPhase.Performing;
                        v.LookAt = goal;
                        v.HasLookAt = true;
                        float fireChance = hasGun ? 0.24f : 0.16f;
                        if (_rng.NextDouble() < fireChance * minutes)
                        {
                            int roll = _rng.Next(4);
                            Gesture g = hasGun ? Gesture.Thrust : (roll == 0 ? Gesture.Slash : roll == 1 ? Gesture.Thrust : roll == 2 ? Gesture.Smash : Gesture.Block);
                            VillagerView.Play(v.Id, g, 0f, 0f, foe != null ? foe.Id : -1);
                            if (hasGun && _planet.TryGetGround(v.Position, out var vg, out _))
                                GestureFx.Sparkles(vg + v.Position.normalized * 1.15f, v.Position.normalized, new Color(1f, 0.85f, 0.30f), 4, 0.6f, 0f);
                            if (foe != null && foe.Alive && (hasGun || roll < 3))
                            {
                                if (_planet.TryGetGround(foe.Position, out var fg, out _))
                                    GestureFx.Hit(fg + foe.Position.normalized * 1.1f, foe.Position.normalized, hasGun || roll == 2, 0.1f);
                                VillagerView.Play(foe.Id, hasGun || roll == 2 ? Gesture.HitReact : Gesture.BlockImpact, 0f, 0.1f, v.Id);
                                // Stage 90 (report 133650): live visible shooting & melee damage with real kills on screen!
                                float cmdMult90 = VillageLife.God.CommandmentsSystem90.Instance != null ? VillageLife.God.CommandmentsSystem90.Instance.CombatMultiplier(v.SpeciesId) : 1f;
                                float dmg = (hasGun ? 22f : 14f) * (myRt != null ? TechTree.MilitaryFactor(myRt.Data) : 1f) * cmdMult90;
                                foe.Health -= dmg;
                                if (foe.Health <= 0f && foeRt != null)
                                {
                                    string enemyName = myRt != null ? "«" + myRt.Data.Name + "»" : "ворога";
                                    _brain.Kill(foe, foeRt, "ран у битві з " + enemyName);
                                }
                            }
                        }
                    }
                    v.Destination = v.Position;
                }
            }
        }

        float FightersStrength(List<VillagerData> list, SettlementData side)
        {
            float sum = 0f;
            foreach (var v in list)
            {
                if (!v.Alive || v.Traits == null) continue;
                sum += (0.6f + 0.4f * v.Traits.Bravery + 0.3f * v.Traits.Aggression) * Mathf.Clamp01(v.Health / 100f);
            }
            return sum * TechTree.MilitaryFactor(side) * (0.7f + Mathf.Clamp(side.Morale, 0f, 100f) / 200f);
        }

        /// <summary>The possessed villager fights in this battle: returns +1 for the attackers, -1 for the defenders.</summary>
        int GodSide(Warband wb)
        {
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (!v.Possessed || !v.Alive) continue;
                if (SphericalMath.ArcDistance(v.Position, wb.Position, _planet.Data.Radius) > GodPresenceRange) return 0;
                if (v.SettlementId == wb.FromId) return 1;
                if (v.SettlementId == wb.ToId) return -1;
                return 0;
            }
            return 0;
        }

        void ResolveCampaignBattle(Warband wb)
        {
            var att = wb.HomeRt;
            var def = wb.TargetRt;
            int god = GodSide(wb);
            float a = FightersStrength(wb.Members, att.Data) * (0.8f + (float)_rng.NextDouble() * 0.4f) * (god > 0 ? 1.4f : 1f);
            float d = (FightersStrength(wb.Defenders, def.Data) + 0.5f) * TechTree.FortifyFactor(def.Data) * (0.8f + (float)_rng.NextDouble() * 0.4f) * (god < 0 ? 1.4f : 1f);
            bool attWins = a > d;
            float ratio = attWins ? a / Mathf.Max(0.5f, d) : d / Mathf.Max(0.5f, a);
            var losers = attWins ? wb.Defenders : wb.Members;
            var winners = attWins ? wb.Members : wb.Defenders;
            var loserRt = attWins ? def : att;
            var winnerRt = attWins ? att : def;
            int loserDead = Mathf.Clamp(Mathf.RoundToInt((float)_rng.NextDouble() * (0.5f + ratio * 0.9f)), 0, Mathf.Max(0, losers.Count));
            int winnerDead = _rng.NextDouble() < 0.4 / ratio ? 1 : 0;
            if (TechTree.Has(winnerRt.Data, TechId.Warfare)) winnerDead = 0;
            int ld = KillAmong(losers, loserRt, loserDead, "ран у битві з «" + winnerRt.Data.Name + "»");
            int wd = KillAmong(winners, winnerRt, winnerDead, "ран у битві з «" + loserRt.Data.Name + "»");
            foreach (var v in losers)
            {
                if (!v.Alive) continue;
                v.Health = Mathf.Max(10f, v.Health - (10f + (float)_rng.NextDouble() * 20f));
                if (_rng.NextDouble() < 0.34) InflictBattleInjury62(loserRt, v, "«" + winnerRt.Data.Name + "»");
            }
            foreach (var v in winners)
            {
                if (!v.Alive) continue;
                if (_rng.NextDouble() < 0.16) InflictBattleInjury62(winnerRt, v, "«" + loserRt.Data.Name + "»");
            }
            if (ld > 0)
            {
                var hero = Hero(winnerRt, ld);
                if (!attWins) OnVillageDefended27(def, hero, att.Data, ld);   // Stage 27: a statue for the defender
            }

            int attDead = attWins ? wd : ld, defDead = attWins ? ld : wd;
            // Stage 68: Attackers who kill defenders commit a raid murder (requires 10 good deeds to atone);
            // Defenders who kill attacking invaders act in self-defense of their home (forgiven!).
            if (defDead > 0 && wb.Members.Count > 0)
            {
                for (int k = 0; k < defDead; k++)
                {
                    var killer = wb.Members[(k + wb.Id) % wb.Members.Count];
                    if (killer != null) Karma.RecordKill68(killer, "жителя «" + def.Data.Name + "» у набігу", false);
                }
            }
            if (attDead > 0 && wb.Defenders.Count > 0)
            {
                for (int k = 0; k < attDead; k++)
                {
                    var defender = wb.Defenders[(k + wb.Id) % wb.Defenders.Count];
                    if (defender != null) Karma.RecordKill68(defender, "нападника з «" + att.Data.Name + "»", true);
                }
            }
            RecordBattle(WarWith(att.Data, def.Data.Id), attWins, attDead, defDead);
            RecordBattle(WarWith(def.Data, att.Data.Id), !attWins, defDead, attDead);
            winnerRt.Data.BattlesWon++;
            loserRt.Data.BattlesLost++;
            winnerRt.Data.Morale = Mathf.Min(100f, winnerRt.Data.Morale + 8f);
            loserRt.Data.Morale = Mathf.Max(0f, loserRt.Data.Morale - 10f);
            winnerRt.Data.WarWeariness = Mathf.Min(100f, winnerRt.Data.WarWeariness + 2f + 5f * (attWins ? attDead : defDead));
            loserRt.Data.WarWeariness = Mathf.Min(100f, loserRt.Data.WarWeariness + 8f + 7f * (attWins ? defDead : attDead));
            AddGrievance(def.Data, att.Data, 10f + 10f * defDead, "набіг");

            string loot = "";
            if (attWins)
            {
                MoveFood(def.Stock, wb.Loot, Mathf.Floor(Mathf.Min(def.Stock.Food * 0.3f, 4f + wb.Members.Count * 3f)));
                MoveWood(def.Stock, wb.Loot, Mathf.Floor(Mathf.Min(def.Stock.Wood * 0.25f, 3f + wb.Members.Count * 2f)));
                if (wb.Loot.Food + wb.Loot.Wood >= 1f) loot = " Несуть здобич: " + DescribeGoods(wb.Loot) + ".";
                if (_rng.NextDouble() < 0.15) loot += StealTechnology(def.Data, att.Data);
            }
            string captives = CampaignCaptives(wb, attWins, winnerRt, loserRt, ratio);   // prisoners of war
            string godText = god != 0 ? " Бог у людському тілі бився на боці «" + (god > 0 ? att.Data.Name : def.Data.Name) + "»." : "";
            Notifications.Post("БИТВА біля «" + def.Data.Name + "»: " + (attWins ? "загін «" + att.Data.Name + "» переміг" : "захисники відбили загін «" + att.Data.Name + "»") +
                               ". Загинуло: нападники " + attDead + ", захисники " + defDead + "." + loot + godText + captives);
            ReleaseDefenders(wb);
            TurnHome(wb);
        }

        int KillAmong(List<VillagerData> list, SettlementRuntime rt, int n, string cause)
        {
            int killed = 0;
            for (int k = 0; k < n; k++)
            {
                VillagerData pick = null;
                float bestScore = float.MinValue;
                foreach (var v in list)
                {
                    if (!v.Alive || v.Possessed) continue;
                    float score = (v.Traits != null ? v.Traits.Bravery : 0.5f) + (float)_rng.NextDouble() - v.Health / 200f;
                    if (score > bestScore) { bestScore = score; pick = v; }
                }
                if (pick == null) break;
                _brain.Kill(pick, rt, cause);
                killed++;
            }
            return killed;
        }

        void ReleaseDefenders(Warband wb)
        {
            foreach (var v in wb.Defenders)
            {
                if (v == null) continue;
                v.CampaignId = 0;
                if (!v.Alive) continue;
                v.PreviousPosition = v.Position;
                v.Destination = v.Position;
                v.Action = ActionType.Idle;
                v.Phase = ActionPhase.Performing;
                v.HasLookAt = false;
                var rt = GetRuntime(v.SettlementId);
                if (rt != null) _brain.StopCurrent(v, rt);
            }
            wb.Defenders.Clear();
        }

        void TurnHome(Warband wb)
        {
            wb.Phase = 2;
            StartWarbandLeg(wb, wb.Position, wb.HomeRt.Camp);
        }

        void ReturnHome(Warband wb)
        {
            var home = wb.HomeRt;
            AddGoods(home.Stock, wb.Loot);
            bool loot = wb.Loot.Food + wb.Loot.Wood >= 1f;
            foreach (var m in wb.Members) ReleaseMember(m, home);
            if (loot) foreach (var v in home.Residents) if (v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 4f);
            Notifications.Post("Загін повернувся до «" + home.Data.Name + "» (" + CountWarriors(wb) + " воїнів" + CaptivesInBand(wb) + ")" + (loot ? " зі здобиччю: " + DescribeGoods(wb.Loot) : "") + ".");
        }

        void ReleaseMember(VillagerData m, SettlementRuntime home)
        {
            if (m == null) return;
            m.CampaignId = 0;
            if (!m.Possessed) m.Mounted67 = false;
            if (_views.TryGetValue(m.Id, out var view) && view != null && _roots.TryGetValue(m.SettlementId, out var root) && root != null)
                view.transform.SetParent(root.transform, true);
            if (!m.Alive || m.Possessed) return;
            m.PreviousPosition = m.Position;
            m.Destination = m.Position;
            m.Action = ActionType.Idle;
            m.Phase = ActionPhase.Performing;
            m.HasLookAt = false;
            if (home != null) _brain.StopCurrent(m, home);
        }

        void UpdateWarbandShip71(Warband wb, float R)
        {
            if (wb == null || _planet == null) return;
            bool onWater = _planet.Data.IsWater(wb.Position);
            if (onWater)
            {
                if (wb.ShipView71 == null)
                    wb.ShipView71 = BlenderModelLoader72.TrySpawn("Models/ShipDetailed74", "WarShip71_" + wb.Id, transform)
                                    ?? AssetLibrary.Ship48().Spawn("WarShip71_" + wb.Id, transform);
                Vector3 up = wb.Position.normalized;
                Vector3 fwd = wb.Heading.sqrMagnitude > 1e-5f ? wb.Heading.normalized : SphericalMath.ProjectTangent(wb.End - up, up, Vector3.forward).normalized;
                Vector3 pos = _planet.Center + up * (_planet.Data.SurfaceRadius(up) - 0.18f);
                wb.ShipView71.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, up));
            }
            else if (wb.ShipView71 != null)
            {
                Destroy(wb.ShipView71);
                wb.ShipView71 = null;
            }
        }

        void DisbandWarband(int index, string text)
        {
            var wb = _warbands[index];
            _warbands.RemoveAt(index);
            if (wb.ShipView71 != null) { Destroy(wb.ShipView71); wb.ShipView71 = null; }
            ReleaseDefenders(wb);
            foreach (var m in wb.Members) ReleaseMember(m, GetRuntime(m.SettlementId));
            if (!string.IsNullOrEmpty(text)) Notifications.Post(text);
        }

        /// <summary>Drops every warband and fistfight (ClearAll). Views moved under the manager are destroyed here,
        /// because they no longer live under a settlement root.</summary>
        void ClearCampaigns()
        {
            foreach (var wb in _warbands)
            {
                foreach (var m in wb.Members)
                {
                    if (m == null) continue;
                    m.CampaignId = 0;
                    if (_views.TryGetValue(m.Id, out var view) && view != null && view.transform.parent == transform) Destroy(view.gameObject);
                }
                foreach (var d in wb.Defenders) if (d != null) d.CampaignId = 0;
            }
            _warbands.Clear();
            foreach (var f in _fistfights) { if (f.A != null) f.A.Brawling = false; if (f.B != null) f.B.Brawling = false; }
            _fistfights.Clear();
            _nextWarbandId = 1;
        }

        // ---------- visible fistfights inside a village ----------

        void StartFistfight(VillagerData a, VillagerData b)
        {
            if (a == null || b == null || a.Possessed || b.Possessed || a.Brawling || b.Brawling || a.CampaignId != 0 || b.CampaignId != 0 || a.IsBound || b.IsBound) return;
            var rt = GetRuntime(a.SettlementId);
            if (rt == null) return;
            _brain.StopCurrent(a, rt);
            var rtb = GetRuntime(b.SettlementId);
            if (rtb != null) _brain.StopCurrent(b, rtb);
            a.Brawling = b.Brawling = true;
            _fistfights.Add(new Fistfight { A = a, B = b, Minutes = 15f + (float)_rng.NextDouble() * 15f });
        }

        void TickFistfights(float minutes)
        {
            if (_fistfights.Count == 0) return;
            float R = _planet.Data.Radius;
            for (int i = _fistfights.Count - 1; i >= 0; i--)
            {
                var f = _fistfights[i];
                f.Minutes -= minutes;
                bool over = f.Minutes <= 0f || f.A == null || f.B == null || !f.A.Alive || !f.B.Alive || f.A.Possessed || f.B.Possessed;
                if (over)
                {
                    _fistfights.RemoveAt(i);
                    EndFighter(f.A);
                    EndFighter(f.B);
                    continue;
                }
                float d = SphericalMath.ArcDistance(f.A.Position, f.B.Position, R);
                f.B.PreviousPosition = f.B.Position;
                f.A.PreviousPosition = f.A.Position;
                if (d > 1.1f) f.B.Position = SphericalMath.MoveTowards(f.B.Position, f.A.Position, Mathf.Min(d - 1f, 2f * minutes) / R);
                Face(f.A, f.B);
                Face(f.B, f.A);
                FistfightBeat(f, minutes);
            }
        }

        /// <summary>Stage 12: every few game minutes one fighter swings and the other flinches, blocks or dodges.</summary>
        void FistfightBeat(Fistfight f, float minutes)
        {
            f.Beat -= minutes;
            if (f.Beat > 0f) return;
            f.Beat = 1.6f + (float)_rng.NextDouble() * 2.2f;
            var s = GetSettlement(f.A.SettlementId);
            if (s == null || s.Detail != SimulationDetail.Full) return;
            bool aHits = _rng.NextDouble() < 0.5;
            var att = aHits ? f.A : f.B;
            var def = aHits ? f.B : f.A;
            double r = _rng.NextDouble();
            var swing = r < 0.45 ? Gesture.Punch : r < 0.75 ? Gesture.Hook : r < 0.9 ? Gesture.Uppercut : Gesture.Kick;
            VillagerView.Play(att.Id, swing, 0f, 0f, def.Id);
            float impact = VillagerView.DefaultDuration(swing) * 0.44f;
            double d = _rng.NextDouble();
            var react = d < 0.55 ? Gesture.HitReact : d < 0.75 ? Gesture.BlockImpact : d < 0.9 ? Gesture.Dodge : Gesture.HeavyHit;
            VillagerView.Play(def.Id, react, 0f, impact, att.Id);
            if (react == Gesture.HitReact || react == Gesture.HeavyHit)
            {
                var dv = GetView(def.Id);
                if (dv != null) GestureFx.Hit(dv.transform.position + dv.transform.up * 1.2f, dv.transform.up, react == Gesture.HeavyHit, impact);
            }
        }

        static void Face(VillagerData v, VillagerData other)
        {
            v.Action = ActionType.Fight;
            v.Phase = ActionPhase.Performing;
            v.LookAt = other.Position;
            v.HasLookAt = true;
            v.Destination = v.Position;
        }

        void EndFighter(VillagerData v)
        {
            if (v == null) return;
            v.Brawling = false;
            if (!v.Alive) return;
            v.Action = ActionType.Idle;
            v.HasLookAt = false;
            var rt = GetRuntime(v.SettlementId);
            if (rt != null) _brain.StopCurrent(v, rt);
        }

        /// <summary>Tab menu in possession: the god's body leads a war party of its village to the nearest enemy.</summary>
        public Warband GodLeadWarband(VillagerData v, out string message)
        {
            message = null;
            var home = GetRuntime(v != null ? v.SettlementId : -1);
            if (home == null) return null;
            EnsureCiv(home.Data);
            SettlementRuntime target = null;
            float best = float.MaxValue;
            foreach (var w in home.Data.Wars)
            {
                var e = GetRuntime(w.EnemyId);
                if (e == null || e.Population == 0 || HasWarbandBetween(home.Data.Id, e.Data.Id)) continue;
                float d = SphericalMath.ArcDistance(home.Camp, e.Camp, _planet.Data.Radius);
                if (d < best) { best = d; target = e; }
            }
            if (target == null) { message = AtWarAny(home.Data) ? "Загін уже в поході" : "«" + home.Data.Name + "» ні з ким не воює"; return null; }
            var wb = LaunchWarband(home, target, true);
            if (wb == null) { message = "Бракує здорових воїнів для походу"; return null; }
            home.Data.Morale = Mathf.Min(100f, home.Data.Morale + 10f);
            message = "Ви ведете загін (" + wb.Members.Count + ") на «" + target.Data.Name + "». Ідіть з ними: у битві ви дасте +40% сили!";
            return wb;
        }

        // ---------- allies: dynastic marriages and feasts ----------

        void DailyAllies()
        {
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                if (s.Population == 0 || s.Allies == null) continue;
                for (int k = 0; k < s.Allies.Count; k++)
                {
                    var o = GetSettlement(s.Allies[k]);
                    if (o == null || o.Id <= s.Id || o.Population == 0) continue;
                    double roll = _rng.NextDouble();
                    if (roll < 0.08) DynasticMarriage(GetRuntime(s.Id), GetRuntime(o.Id));
                    else if (roll < 0.13) AlliedFeast(GetRuntime(s.Id), GetRuntime(o.Id));
                }
            }
        }

        static bool Eligible(VillagerData v, Gender g) =>
            v.Alive && !v.IsCaptive && v.Gender == g && !v.IsMarried && v.LoverId < 0 && !v.Possessed && !v.Brawling && v.CampaignId == 0 && IsGrownUp(v) &&
            SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Adult;

        void DynasticMarriage(SettlementRuntime a, SettlementRuntime b)
        {
            if (a == null || b == null) return;
            // the groom stays, the bride moves (either direction)
            for (int dir = 0; dir < 2; dir++)
            {
                var home = dir == 0 ? a : b;
                var other = dir == 0 ? b : a;
                VillagerData groom = null, bride = null;
                foreach (var v in home.Residents) if (Eligible(v, Gender.Male)) { groom = v; break; }
                if (groom == null) continue;
                foreach (var v in other.Residents)
                    if (Eligible(v, Gender.Female) && !SocialUtil.Related(groom, v) && Mathf.Abs(v.AgeYears - groom.AgeYears) < 15f) { bride = v; break; }
                if (bride == null) continue;
                if (bride.Brawling) continue;
                MoveVillagerTo(bride, other, home);
                SocialUtil.Change(groom, bride, 40f);
                Marry(home, groom, bride, false);
                ChangeRelation(a.Data, b.Data, 10f);
                Notifications.Post("ДИНАСТИЧНИЙ ШЛЮБ: " + groom.FirstName + " з «" + home.Data.Name + "» і " + bride.FirstName + " з «" + other.Data.Name +
                                   "» одружилися й скріпили союз. Наречена переїхала до чоловіка.");
                return;
            }
        }

        void AlliedFeast(SettlementRuntime a, SettlementRuntime b)
        {
            if (a == null || b == null || FoodSurplus(a) < 4f || FoodSurplus(b) < 4f || AtWarAny(a.Data) || AtWarAny(b.Data)) return;
            foreach (var rt in new[] { a, b })
            {
                rt.Data.FestivalMinutesLeft = Mathf.Max(rt.Data.FestivalMinutesLeft, 120f);
                foreach (var v in rt.Residents) if (v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 6f);
                var spent = new Stockpile();
                MoveFood(rt.Stock, spent, 3f);
            }
            ChangeRelation(a.Data, b.Data, 5f);
            Notifications.Post("СВЯТО СОЮЗУ: «" + a.Data.Name + "» і «" + b.Data.Name + "» влаштували спільний бенкет. Люди танцюють, дружба міцнішає.");
        }
    }
}
