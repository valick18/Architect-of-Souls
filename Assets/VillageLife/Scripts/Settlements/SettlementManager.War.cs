using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 8: wars between settlements. A war starts from a council decision, from grievances (assaults, murders,
    /// thefts) or when the god in a human body attacks a person of another settlement. While at war each side sends
    /// raids on its own schedule; battles are resolved from military strength (adults, bravery, health, techs,
    /// morale, fortifications), kill and wound fighters, carry off loot. Wars end in a white peace, a tribute or the
    /// conquest of a broken settlement. Allies are called to help and leave when their friend makes peace.
    /// All war state lives in SettlementData (saved automatically).
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const int TruceDays = 10;
        public const float WarRelation = -70f;
        public const float WitnessRange = 15f;

        public event Action<SettlementData, SettlementData> WarDeclared;
        public event Action<SettlementData, SettlementData> PeaceMade;

        readonly List<VillagerData> _warScratch = new List<VillagerData>();
        readonly List<KeyValuePair<SettlementData, SettlementData>> _pairScratch = new List<KeyValuePair<SettlementData, SettlementData>>();

        /// <summary>Optional sink for faith produced by settlements (set by GameRoot to GodPowers.AddFaith).</summary>
        public Action<float> FaithSink;

        // ---------- queries ----------

        static void EnsureCiv(SettlementData s)
        {
            if (s == null) return;
            if (s.Allies == null) s.Allies = new List<int>();
            if (s.Wars == null) s.Wars = new List<WarRecord>();
            if (s.Truces == null) s.Truces = new List<Truce>();
            if (s.Grievances == null) s.Grievances = new List<Grievance>();
        }

        public static WarRecord WarWith(SettlementData a, int enemyId)
        {
            if (a == null) return null;
            EnsureCiv(a);
            for (int i = 0; i < a.Wars.Count; i++) if (a.Wars[i].EnemyId == enemyId) return a.Wars[i];
            return null;
        }

        public bool AtWar(SettlementData a, SettlementData b) => a != null && b != null && a != b && WarWith(a, b.Id) != null;

        public bool AtWarAny(SettlementData a)
        {
            if (a == null) return false;
            EnsureCiv(a);
            return a.Wars.Count > 0;
        }

        public bool IsAllied(SettlementData a, SettlementData b)
        {
            if (a == null || b == null || a == b) return false;
            EnsureCiv(a);
            return a.Allies.Contains(b.Id);
        }

        public bool HasTruce(SettlementData a, SettlementData b)
        {
            if (a == null || b == null) return false;
            EnsureCiv(a);
            int day = _clock.State.Day;
            for (int i = 0; i < a.Truces.Count; i++) if (a.Truces[i].OtherId == b.Id && a.Truces[i].UntilDay > day) return true;
            return false;
        }

        public float GrievanceAgainst(SettlementData s, int otherId)
        {
            if (s == null) return 0f;
            EnsureCiv(s);
            for (int i = 0; i < s.Grievances.Count; i++) if (s.Grievances[i].OtherId == otherId) return s.Grievances[i].Amount;
            return 0f;
        }

        public void AddGrievance(SettlementData victim, SettlementData offender, float amount, string reason)
        {
            if (victim == null || offender == null || victim == offender) return;
            EnsureCiv(victim);
            Grievance g = null;
            for (int i = 0; i < victim.Grievances.Count; i++) if (victim.Grievances[i].OtherId == offender.Id) { g = victim.Grievances[i]; break; }
            if (g == null) { g = new Grievance { OtherId = offender.Id }; victim.Grievances.Add(g); }
            g.Amount = Mathf.Min(200f, g.Amount + amount);
            g.Reason = reason;
        }

        /// <summary>Elected chief, or null.</summary>
        public VillagerData LeaderOf(SettlementData s)
        {
            if (s == null || s.LeaderId < 0) return null;
            var v = GetVillager(s.LeaderId);
            return v != null && v.Alive && v.SettlementId == s.Id ? v : null;
        }

        /// <summary>Chief's trait (aggression / friendliness / bravery) or the adult average when there is no chief.</summary>
        float LeaderTrait(SettlementData s, int trait)
        {
            var l = LeaderOf(s);
            if (l != null && l.Traits != null) return l.Traits[trait];
            var rt = GetRuntime(s.Id);
            if (rt == null) return 0.5f;
            if (trait == 5) { float a = AverageAdultTrait(rt, true); return a >= 0f ? a : 0.5f; }
            if (trait == 4) { float f = AverageAdultTrait(rt, false); return f >= 0f ? f : 0.5f; }
            return 0.5f;
        }

        const int TraitBravery = 2, TraitFriendliness = 4, TraitAggression = 5, TraitIntelligence = 6;

        /// <summary>Fighting strength of a settlement: adults (teens and elders a little) by bravery, aggression and
        /// health, multiplied by techs, the military path and morale.</summary>
        public float MilitaryStrength(SettlementRuntime rt)
        {
            if (rt == null) return 0f;
            float sum = 0f;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (!v.Alive || v.Carried || v.Traits == null) continue;
                if (v.IsCaptive || v.ReturningHome) continue;   // prisoners do not fight for their captors
                float w = DraftWeight(v, DraftRule(rt.Data));   // war draft (rule 0 = the old weights)
                if (w <= 0f) continue;
                w *= (0.6f + 0.4f * v.Traits.Bravery + 0.3f * v.Traits.Aggression) * Mathf.Clamp01(v.Health / 100f) * (v.Sick ? 0.5f : 1f);
                if (v.Profession == Profession.Hunter) w *= 1.3f;
                sum += w;
            }
            return sum * TechTree.MilitaryFactor(rt.Data) * (0.7f + Mathf.Clamp(rt.Data.Morale, 0f, 100f) / 200f);
        }

        public float MilitaryStrength(SettlementData s) => MilitaryStrength(GetRuntime(s != null ? s.Id : -1));

        // ---------- war and peace ----------

        /// <summary>Starts a war. Allies of the defender (and, less eagerly, of the attacker) are called in.</summary>
        public bool DeclareWar(SettlementData attacker, SettlementData defender, string cause)
        {
            if (!StartWar(attacker, defender, cause, -1)) return false;
            Notifications.Post("ВІЙНА! «" + attacker.Name + "» оголосило війну «" + defender.Name + "». Причина: " + cause + ".");
            WarDeclared?.Invoke(attacker, defender);
            CallAllies(defender, attacker, true);
            CallAllies(attacker, defender, false);
            return true;
        }

        bool StartWar(SettlementData attacker, SettlementData defender, string cause, int helpingId)
        {
            if (attacker == null || defender == null || attacker == defender) return false;
            if (attacker.Population == 0 || defender.Population == 0) return false;
            if (AtWar(attacker, defender)) return false;
            EnsureCiv(attacker);
            EnsureCiv(defender);
            AddContact(attacker, defender, -40f, true); // a war makes them know each other
            BreakAlliance(attacker, defender, false);
            attacker.Truces.RemoveAll(t => t.OtherId == defender.Id);
            defender.Truces.RemoveAll(t => t.OtherId == attacker.Id);
            if (attacker.TributeTo == defender.Id) { attacker.TributeTo = -1; Notifications.Post("«" + attacker.Name + "» повстало проти данини «" + defender.Name + "»!"); }
            if (defender.TributeTo == attacker.Id) defender.TributeTo = -1;
            int day = _clock.State.Day;
            double now = _clock.State.TotalMinutes;
            double first = now + 18.0 + _rng.NextDouble() * 25.0;
            attacker.Wars.Add(new WarRecord { EnemyId = defender.Id, StartDay = day, Cause = cause, Aggressor = true, NextRaidMinutes = first, HelpingId = helpingId });
            defender.Wars.Add(new WarRecord { EnemyId = attacker.Id, StartDay = day, Cause = cause, Aggressor = false, NextRaidMinutes = first + 60.0 });
            SetRelation(attacker, defender, Mathf.Min(Relation(attacker, defender), WarRelation));
            SetQuarrel(attacker, defender, true);
            attacker.WarsFought++;
            defender.WarsFought++;
            return true;
        }

        void CallAllies(SettlementData side, SettlementData enemy, bool defensive)
        {
            EnsureCiv(side);
            for (int i = 0; i < side.Allies.Count; i++)
            {
                var ally = GetSettlement(side.Allies[i]);
                if (ally == null || ally.Population == 0 || ally == enemy || AtWar(ally, enemy) || IsAllied(ally, enemy)) continue;
                double chance = (defensive ? 0.75 : 0.35) + (LeaderTrait(ally, TraitBravery) - 0.5f) * 0.4;
                if (ally.TributeTo == enemy.Id) chance *= 0.3;
                if (_rng.NextDouble() < chance)
                {
                    if (StartWar(ally, enemy, "вірність союзу з «" + side.Name + "»", side.Id))
                        Notifications.Post("«" + ally.Name + "» стає на бік союзника «" + side.Name + "» у війні проти «" + enemy.Name + "»!");
                }
                else
                {
                    ChangeRelation(ally, side, -15f);
                    Notifications.Post("«" + ally.Name + "» відмовилося воювати за «" + side.Name + "». Союзник ображений.");
                }
            }
        }

        /// <summary>Ends the war between a and b (both directions), signs a truce and lets helping allies go home.</summary>
        public void MakePeace(SettlementData a, SettlementData b, string terms)
        {
            if (a == null || b == null) return;
            EndWarPair(a, b);
            Notifications.Post("МИР: «" + a.Name + "» і «" + b.Name + "» уклали мир" + (string.IsNullOrEmpty(terms) ? "." : ": " + terms + "."));
            PeaceMade?.Invoke(a, b);
            // allies who fought for one of them go home too
            _pairScratch.Clear();
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                EnsureCiv(s);
                for (int k = 0; k < s.Wars.Count; k++)
                {
                    var w = s.Wars[k];
                    bool helperOfA = w.HelpingId == a.Id && w.EnemyId == b.Id;
                    bool helperOfB = w.HelpingId == b.Id && w.EnemyId == a.Id;
                    if (helperOfA || helperOfB) _pairScratch.Add(new KeyValuePair<SettlementData, SettlementData>(s, GetSettlement(w.EnemyId)));
                }
            }
            foreach (var p in _pairScratch)
            {
                if (p.Value == null) continue;
                EndWarPair(p.Key, p.Value);
                Notifications.Post("«" + p.Key.Name + "» повертає воїнів додому: війна з «" + p.Value.Name + "» скінчилася");
            }
            _pairScratch.Clear();
        }

        void EndWarPair(SettlementData a, SettlementData b)
        {
            EnsureCiv(a);
            EnsureCiv(b);
            a.Wars.RemoveAll(w => w.EnemyId == b.Id);
            b.Wars.RemoveAll(w => w.EnemyId == a.Id);
            int until = _clock.State.Day + TruceDays;
            a.Truces.RemoveAll(t => t.OtherId == b.Id);
            b.Truces.RemoveAll(t => t.OtherId == a.Id);
            a.Truces.Add(new Truce { OtherId = b.Id, UntilDay = until });
            b.Truces.Add(new Truce { OtherId = a.Id, UntilDay = until });
            if (AreInContact(a, b))
            {
                SetRelation(a, b, Mathf.Max(Relation(a, b), -35f));
                SetQuarrel(a, b, false);
            }
            a.WarWeariness = Mathf.Max(0f, a.WarWeariness - 30f);
            b.WarWeariness = Mathf.Max(0f, b.WarWeariness - 30f);
            FreeCaptivesBetween(a, b);   // peace (and conquest) frees the prisoners of both sides
        }

        public bool FormAlliance(SettlementData a, SettlementData b, string how)
        {
            if (a == null || b == null || a == b || IsAllied(a, b) || AtWar(a, b)) return false;
            if (a.Population == 0 || b.Population == 0) return false;
            EnsureCiv(a);
            EnsureCiv(b);
            AddContact(a, b, 30f, false);
            a.Allies.Add(b.Id);
            b.Allies.Add(a.Id);
            a.AlliancesMade++;
            b.AlliancesMade++;
            SetRelation(a, b, Mathf.Max(Relation(a, b), 55f));
            SetQuarrel(a, b, false);
            Notifications.Post("СОЮЗ: «" + a.Name + "» і «" + b.Name + "» уклали союз" + (string.IsNullOrEmpty(how) ? "" : " (" + how + ")") + ". Тепер вони захищатимуть одне одного.");
            return true;
        }

        public void BreakAlliance(SettlementData a, SettlementData b, bool announce)
        {
            if (a == null || b == null) return;
            EnsureCiv(a);
            EnsureCiv(b);
            bool was = a.Allies.Remove(b.Id) | b.Allies.Remove(a.Id);
            if (was && announce) Notifications.Post("«" + a.Name + "» і «" + b.Name + "» розірвали союз");
        }

        // ---------- the god in a human body (and any villager) attacks someone ----------

        /// <summary>
        /// Somebody hit (or killed) a villager. Witnesses and relatives turn against the attacker. Inside one settlement
        /// it is a crime; against a person of another settlement it is an outrage that may start a war.
        /// </summary>
        public void ReportAssault(VillagerData attacker, VillagerData victim, bool killed, bool byGod, bool selfDefense = false)
        {
            if (attacker == null || victim == null || attacker == victim) return;
            float R = _planet.Data.Radius;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var o = _villagerList[i];
                if (o == attacker || o == victim || !o.Alive) continue;
                bool family = o.Id == victim.SpouseId || o.MotherId == victim.Id || o.FatherId == victim.Id ||
                              victim.MotherId == o.Id || victim.FatherId == o.Id || o.LoverId == victim.Id;
                bool friend = SocialUtil.ValueOf(o, victim.Id) >= 60f;
                bool witness = SphericalMath.ArcDistance(o.Position, victim.Position, R) < WitnessRange;
                if (family) SocialUtil.Change(o, attacker, killed ? -70f : -25f);
                else if (friend) SocialUtil.Change(o, attacker, killed ? -40f : -12f);
                else if (witness && !selfDefense) SocialUtil.Change(o, attacker, o.SettlementId == victim.SettlementId ? -10f : -4f);
            }
            SocialUtil.Change(attacker, victim, killed ? -100f : -35f);
            if (killed)
            {
                if (!selfDefense) attacker.SevereCrimes66 += 5;
                Karma.RecordKill68(attacker, victim.FullName, selfDefense);
            }
            else if (!selfDefense)
            {
                attacker.Misdeeds++;
                Karma.Bad(attacker, "напав(ла) на " + victim.FirstName, false);   // Stage 23
            }
            var sa = GetSettlement(attacker.SettlementId);
            var sv = GetSettlement(victim.SettlementId);
            if (sa == null || sv == null) return;
            string who = attacker.FullName + (byGod ? " (у тілі якого бог)" : "");
            if (sa == sv)
            {
                if (killed)
                {
                    sv.Betrayals++;
                    Notifications.Post("ВБИВСТВО у «" + sv.Name + "»: " + who + " вбив(ла) " + victim.FullName + ". Родина жадає помсти!");
                }
                else Notifications.Post("«" + sv.Name + "»: " + who + " напав(ла) на " + victim.FirstName + ". Люди обурені.");
                return;
            }

            AddGrievance(sv, sa, killed ? 80f : 30f, (killed ? "вбивство " : "напад на ") + victim.FullName);
            if (!AreInContact(sa, sv)) AddContact(sa, sv, -10f, true);
            ChangeRelation(sv, sa, killed ? -45f : -18f);
            if (AtWar(sv, sa))
            {
                Notifications.Post("«" + sv.Name + "»: ворог " + who + (killed ? " вбив(ла) " : " поранив(ла) ") + victim.FirstName + ". Гнів зростає.");
                return;
            }
            float chance = killed ? 0.75f : 0.3f;
            chance *= 0.6f + LeaderTrait(sv, TraitAggression) * 0.8f;
            if (Relation(sv, sa) < QuarrelRelation) chance += 0.25f;
            if (GrievanceAgainst(sv, sa.Id) > 90f) chance += 0.3f;
            if (IsAllied(sv, sa)) chance *= 0.4f;
            if (HasTruce(sv, sa)) chance *= 0.5f;
            if (sv.TributeTo == sa.Id) chance *= 0.5f;
            if (_rng.NextDouble() < chance)
                DeclareWar(sv, sa, (killed ? "вбивство " : "напад на ") + victim.FullName + " людиною з «" + sa.Name + "»");
            else
                Notifications.Post("«" + sv.Name + "» обурене: " + who + " з «" + sa.Name + "» " + (killed ? "вбив(ла) " : "напав(ла) на ") +
                                   victim.FullName + ". Поки що стримуються, але образу пам'ятають.");
        }

        // ---------- hourly: raids and battles ----------

        void HourlyWar()
        {
            double now = _clock.State.TotalMinutes;
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                EnsureCiv(s);
                if (s.Population == 0) continue;
                for (int k = s.Wars.Count - 1; k >= 0; k--)
                {
                    if (k >= s.Wars.Count) continue;
                    var w = s.Wars[k];
                    if (now < w.NextRaidMinutes) continue;
                    var enemy = GetSettlement(w.EnemyId);
                    if (enemy == null || enemy.Population == 0) continue; // cleaned up by DailyWars
                    float dist = SphericalMath.ArcDistance(s.Center, enemy.Center, _planet.Data.Radius);
                    // Stage 90 (report 133650): lively active-war raid cadence so armies visibly march & fight!
                    w.NextRaidMinutes = now + 120.0 + _rng.NextDouble() * 140.0 + dist / CaravanSpeed;
                    // a defensive side or a weary one raids less often
                    double eager = (w.Aggressor ? 0.85 : 0.45) + (LeaderTrait(s, TraitAggression) - 0.5f) * 0.5 - s.WarWeariness / 200.0;
                    if (s.Policy == (int)CivPolicy.War) eager += 0.2;
                    if (_rng.NextDouble() > eager) continue;
                    if (HasWarbandBetween(s.Id, enemy.Id)) continue;
                    // Stage 10: a real war party marches; a village too small for one fights a quick skirmish
                    if (LaunchWarband(GetRuntime(s.Id), GetRuntime(enemy.Id), false) == null && _rng.NextDouble() < 0.3)
                        Battle(GetRuntime(s.Id), GetRuntime(enemy.Id), w);
                }
            }
        }

        void Battle(SettlementRuntime att, SettlementRuntime def, WarRecord attRecord)
        {
            if (att == null || def == null) return;
            float a = MilitaryStrength(att) * (0.75f + (float)_rng.NextDouble() * 0.5f);
            float wallMul = CityFortifications89.Instance != null ? CityFortifications89.Instance.DefenseMultiplier(def.Data.Id) : 1f;
            float d = MilitaryStrength(def) * TechTree.FortifyFactor(def.Data) * wallMul * (0.75f + (float)_rng.NextDouble() * 0.5f);
            if (a < 0.5f) return; // nobody able to fight
            bool attackerWins = a > d;
            if (CityFortifications89.Instance != null && CityFortifications89.Instance.GetWallTier(def.Data.Id) > 0)
                CityFortifications89.Instance.DamageWall(def.Data.Id, attackerWins ? 0.30f : 0.14f, def.Data.Name);
            float ratio = attackerWins ? a / Mathf.Max(0.5f, d) : d / Mathf.Max(0.5f, a);
            var winner = attackerWins ? att : def;
            var loser = attackerWins ? def : att;
            int loserDead = Mathf.Clamp(Mathf.RoundToInt((float)_rng.NextDouble() * (0.4f + ratio * 0.8f)), 0, 4);
            int winnerDead = _rng.NextDouble() < 0.35 / ratio ? 1 : 0;
            if (TechTree.Has(loser.Data, TechId.Warfare) && loserDead > 0 && _rng.NextDouble() < 0.3) loserDead--;
            if (TechTree.Has(winner.Data, TechId.Warfare) && winnerDead > 0 && _rng.NextDouble() < 0.5) winnerDead--;

            string enemyOfLoser = "«" + winner.Data.Name + "»", enemyOfWinner = "«" + loser.Data.Name + "»";
            int ld = Casualties(loser, loserDead, "ран у битві з " + enemyOfLoser);
            int wd = Casualties(winner, winnerDead, "ран у битві з " + enemyOfWinner);
            Wound(loser, 1 + _rng.Next(3), enemyOfLoser);
            Wound(winner, _rng.Next(2), enemyOfWinner);
            var hero = Hero(winner, ld);
            if (!attackerWins) OnVillageDefended27(def, hero, att.Data, ld);   // Stage 27: a statue for the defender
            string captives = RaidCaptives(winner, loser, ratio);   // prisoners of war

            var defRecord = WarWith(def.Data, att.Data.Id);
            int attDead = attackerWins ? wd : ld, defDead = attackerWins ? ld : wd;
            RecordBattle(attRecord, attackerWins, attDead, defDead);
            RecordBattle(defRecord, !attackerWins, defDead, attDead);
            winner.Data.BattlesWon++;
            loser.Data.BattlesLost++;
            winner.Data.Morale = Mathf.Min(100f, winner.Data.Morale + 8f);
            loser.Data.Morale = Mathf.Max(0f, loser.Data.Morale - 10f);
            winner.Data.WarWeariness = Mathf.Min(100f, winner.Data.WarWeariness + 2f + 5f * (attackerWins ? attDead : defDead));
            loser.Data.WarWeariness = Mathf.Min(100f, loser.Data.WarWeariness + 8f + 7f * (attackerWins ? defDead : attDead));
            foreach (var v in loser.Residents) if (v.Alive) v.Happiness = Mathf.Max(0f, v.Happiness - 6f);
            foreach (var v in winner.Residents) if (v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 3f);
            AddGrievance(def.Data, att.Data, 10f + 10f * defDead, "набіг");

            string loot = "";
            if (attackerWins)
            {
                var spoils = new Stockpile();
                MoveFood(def.Stock, spoils, Mathf.Floor(Mathf.Min(def.Stock.Food * 0.3f, 20f)));
                MoveWood(def.Stock, spoils, Mathf.Floor(Mathf.Min(def.Stock.Wood * 0.25f, 15f)));
                if (spoils.Food + spoils.Wood >= 1f) { AddGoods(att.Stock, spoils); loot = " Здобич: " + DescribeGoods(spoils) + "."; }
                if (_rng.NextDouble() < 0.15) loot += StealTechnology(def.Data, att.Data);
            }
            Notifications.Post("БИТВА: воїни «" + att.Data.Name + "» напали на «" + def.Data.Name + "» і " +
                               (attackerWins ? "перемогли" : "були відбиті") + ". Загинуло: «" + att.Data.Name + "» " + attDead +
                               ", «" + def.Data.Name + "» " + defDead + "." + loot + captives);
        }

        static void RecordBattle(WarRecord r, bool won, int ownDead, int enemyDead)
        {
            if (r == null) return;
            r.Battles++;
            r.Score += won ? 1 : -1;
            r.Fallen += ownDead;
            r.EnemyFallen += enemyDead;
        }

        /// <summary>Kills up to n fighters; the bravest stand in front. Returns the number killed.</summary>
        int Casualties(SettlementRuntime rt, int n, string cause)
        {
            if (n <= 0) return 0;
            _warScratch.Clear();
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || v.Carried || v.Traits == null) continue;
                if (!MayFight(v, true, false, false)) continue;   // war draft; prisoners never fight
                var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
                bool front = stage == LifeStage.Adult || (stage == LifeStage.Teen && DraftRule(rt.Data) >= DraftNoChildren);
                if (front || _rng.NextDouble() < 0.3) _warScratch.Add(v);
            }
            int killed = 0;
            for (int k = 0; k < n && _warScratch.Count > 0; k++)
            {
                int best = 0;
                float bestScore = float.MinValue;
                for (int i = 0; i < _warScratch.Count; i++)
                {
                    float score = _warScratch[i].Traits.Bravery + (float)_rng.NextDouble() * 0.8f - _warScratch[i].Health / 400f;
                    if (score > bestScore) { bestScore = score; best = i; }
                }
                var v = _warScratch[best];
                _warScratch.RemoveAt(best);
                _brain.Kill(v, rt, cause);
                killed++;
            }
            _warScratch.Clear();
            return killed;
        }

        void Wound(SettlementRuntime rt, int n, string enemyName = null)
        {
            for (int k = 0; k < n && rt.Residents.Count > 0; k++)
            {
                var v = rt.Residents[_rng.Next(rt.Residents.Count)];
                if (!v.Alive || SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Child) continue;
                v.Health = Mathf.Max(5f, v.Health - (15f + (float)_rng.NextDouble() * 20f));
                if (_rng.NextDouble() < 0.55) InflictBattleInjury62(rt, v, enemyName);
            }
        }

        VillagerData Hero(SettlementRuntime rt, int victories)
        {
            if (victories <= 0 || rt.Residents.Count == 0) return null;
            VillagerData best = null;
            foreach (var v in rt.Residents)
                if (v.Alive && !v.IsCaptive && v.Traits != null && SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Adult &&
                    (best == null || v.Traits.Bravery > best.Traits.Bravery)) best = v;
            if (best == null) return null;
            best.Victories += victories;
            best.Happiness = Mathf.Min(100f, best.Happiness + 10f);
            return best;
        }

        string StealTechnology(SettlementData from, SettlementData to)
        {
            _techScratch.Clear();
            foreach (int t in from.Techs)
                if (TechTree.Available(to, (TechId)t) && !_techScratch.Contains(t)) _techScratch.Add(t);
            if (_techScratch.Count == 0) return "";
            int id = _techScratch[_rng.Next(_techScratch.Count)];
            _techScratch.Clear();
            to.Techs.Add(id);
            var def = TechTree.Get((TechId)id);
            return " Полонені майстри навчили переможців: " + (def != null ? def.Name : "нове ремесло") + ".";
        }

        // ---------- daily: peace, tribute, conquest ----------

        void DailyWars(int day)
        {
            // 1) collect each war pair once (own wars and helper wars)
            _pairScratch.Clear();
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                EnsureCiv(s);
                s.Truces.RemoveAll(t => t.UntilDay <= day);
                for (int k = 0; k < s.Wars.Count; k++)
                {
                    var e = GetSettlement(s.Wars[k].EnemyId);
                    if (e == null) { s.Wars.RemoveAt(k); k--; continue; }
                    if (s.Id < e.Id) _pairScratch.Add(new KeyValuePair<SettlementData, SettlementData>(s, e));
                }
            }
            var pairs = new List<KeyValuePair<SettlementData, SettlementData>>(_pairScratch);
            _pairScratch.Clear();
            foreach (var p in pairs) EvaluateWar(p.Key, p.Value, day);

            // 2) weariness, morale, tribute, grievances fade
            for (int i = 0; i < _settlements.Count; i++)
            {
                var s = _settlements[i];
                if (s.Population == 0) continue;
                if (s.Wars.Count > 0) s.WarWeariness = Mathf.Min(100f, s.WarWeariness + 1.5f);
                else s.WarWeariness = Mathf.Max(0f, s.WarWeariness - 5f);
                float target = 50f + LeaderTrait(s, TraitBravery) * 20f;
                s.Morale = Mathf.MoveTowards(s.Morale, target, 3f);
                PayTribute(s, day);
                for (int k = s.Grievances.Count - 1; k >= 0; k--)
                {
                    var g = s.Grievances[k];
                    g.Amount = g.Amount * 0.95f - 1f;
                    if (g.Amount <= 1f) s.Grievances.RemoveAt(k);
                }
            }
        }

        void EvaluateWar(SettlementData a, SettlementData b, int day)
        {
            if (!AtWar(a, b)) return;
            if (a.Population == 0 || b.Population == 0)
            {
                var alive = a.Population > 0 ? a : b;
                var gone = alive == a ? b : a;
                EndWarPair(a, b);
                Notifications.Post("Війна «" + alive.Name + "» з «" + gone.Name + "» скінчилася: ворога більше немає");
                return;
            }
            var ra = GetRuntime(a.Id);
            var rb = GetRuntime(b.Id);
            float sa = MilitaryStrength(ra), sb = MilitaryStrength(rb);
            var strong = sa >= sb ? a : b;
            var weak = strong == a ? b : a;
            float ratio = Mathf.Max(sa, sb) / Mathf.Max(0.5f, Mathf.Min(sa, sb));
            var wr = WarWith(a, b.Id);
            int days = wr != null ? day - wr.StartDay : 0;
            bool helperWar = wr != null && (wr.HelpingId >= 0 || (WarWith(b, a.Id) != null && WarWith(b, a.Id).HelpingId >= 0));

            // Stage 71 (report 152214): if either warring settlement has NO eligible warriors left, war ends decisively:
            // EITHER full annexation & change of power OR razing/burning the defeated settlement!
            int warA = CountEligibleWarriors71(ra), warB = CountEligibleWarriors71(rb);
            if (!helperWar && (warA == 0 || warB == 0) && (warA > 0 || warB > 0))
            {
                var win = warA > 0 ? a : b;
                var lose = win == a ? b : a;
                bool raze = LeaderTrait(win, TraitAggression) > 0.62f && _rng.NextDouble() < 0.45;
                if (raze) RazeSettlement71(win, lose);
                else Annex(win, lose);
                return;
            }

            // conquest: a broken village is absorbed by a much stronger enemy
            // Stage 26: also a larger village, worn out by the war, falls to an enemy at least twice its size
            bool broken = weak.Population <= 3 || (weak.WarWeariness > 70f && strong.Population >= weak.Population * 2 && ratio > 3f);
            if (!helperWar && broken && strong.Population >= 6 && ratio > 2.5f)
            {
                bool raze = LeaderTrait(strong, TraitAggression) > 0.68f && _rng.NextDouble() < 0.35;
                if (raze) RazeSettlement71(strong, weak);
                else Annex(strong, weak);
                return;
            }
            // surrender: the weak side pays tribute
            if (weak.WarWeariness > 65f && ratio > 1.5f && _rng.NextDouble() < 0.6)
            {
                weak.TributeTo = strong.Id;
                weak.TributeUntilDay = day + 14;
                MakePeace(a, b, "«" + weak.Name + "» визнало силу «" + strong.Name + "» і 14 днів платитиме данину");
                return;
            }
            // white peace: both are tired, peaceful chiefs, or a long stalemate
            float peaceful = (LeaderTrait(a, TraitFriendliness) + LeaderTrait(b, TraitFriendliness)) * 0.5f;
            bool tired = a.WarWeariness > 45f && b.WarWeariness > 45f;
            bool stalemate = days > 12 && _rng.NextDouble() < 0.25;
            bool diplomats = (TechTree.CanAlly(a) || TechTree.CanAlly(b)) && _rng.NextDouble() < 0.15;
            if (tired || stalemate || diplomats || (peaceful > 0.7f && days > 3 && _rng.NextDouble() < 0.3))
                MakePeace(a, b, "жоден не переміг, люди втомилися від війни");
        }

        /// <summary>Stage 71 (report 152214): decisive war ending #2 — burning and razing the defeated settlement to ashes!</summary>
        void RazeSettlement71(SettlementData winner, SettlementData loser)
        {
            var lrt = GetRuntime(loser.Id);
            if (lrt == null) return;
            EndWarPair(winner, loser);
            foreach (var b in loser.Buildings)
            {
                if (b == null) continue;
                b.Burned = true;
            }
            var victims = new List<VillagerData>(lrt.Residents);
            foreach (var v in victims)
            {
                if (v != null && v.Alive)
                    _brain.Kill(v, lrt, "пожежі при спаленні поселення у війні");
            }
            loser.ExtinctReported = true;
            loser.AbandonedDay = _clock != null ? _clock.State.Day : 0;
            Notifications.Post("ЗНИЩЕННЯ У ВІЙНІ: «" + winner.Name + "» вщент спалило переможене поселення «" + loser.Name + "»!", loser.Center);
        }

        void Annex(SettlementData winner, SettlementData loser)
        {
            var wrt = GetRuntime(winner.Id);
            var lrt = GetRuntime(loser.Id);
            if (wrt == null || lrt == null) return;
            EndWarPair(winner, loser);
            // Fix pack 6B: a conquered village close by is annexed whole (people with their homes, wells, fields and stock)
            if (MergeBlocker6B(winner, loser) == null)
            {
                string lname = loser.Name;
                int pop = lrt.Population;
                MergeSettlements6B(winner, loser, true);
                Notifications.Post("ЗАВОЮВАННЯ: «" + winner.Name + "» приєднало підкорене «" + lname + "»: " + pop + " мешк., їхні хати, колодязі, поля й запаси тепер належать «" +
                                   winner.Name + "». Тепер це одне поселення.", winner.Center);
                return;
            }
            var people = new List<VillagerData>(lrt.Residents);
            int moved = 0;
            foreach (var v in people)
            {
                if (!v.Alive) continue;
                MoveVillagerTo(v, lrt, wrt);
                v.Happiness = Mathf.Max(0f, v.Happiness - 20f);
                moved++;
            }
            var ws = wrt.Stock;
            var ls = lrt.Stock;
            ws.Berries += ls.Berries; ws.Fish += ls.Fish; ws.Wood += ls.Wood; ws.Stone += ls.Stone;
            ws.Meat += ls.Meat; ws.Milk += ls.Milk; ws.Eggs += ls.Eggs; ws.Wool += ls.Wool;
            ws.Clay += ls.Clay; ws.Brick += ls.Brick; ws.Sand += ls.Sand; ws.Glass += ls.Glass;
            ws.Steel += ls.Steel; ws.Concrete += ls.Concrete;
            ws.Copper += ls.Copper; ws.Iron += ls.Iron; ws.Silver += ls.Silver; ws.Gold += ls.Gold; ws.Nails += ls.Nails;
            ws.Oil += ls.Oil; ws.Fuel += ls.Fuel; ws.Batteries += ls.Batteries;
            ws.Titanium += ls.Titanium; ws.Helium3 += ls.Helium3; ws.CryoCrystals += ls.CryoCrystals; ws.Iridium += ls.Iridium;
            ws.Money += ls.Money;
            ls.Berries = ls.Fish = ls.Wood = ls.Stone = ls.Meat = ls.Milk = ls.Eggs = ls.Wool = 0f;
            ls.Clay = ls.Brick = ls.Sand = ls.Glass = ls.Steel = ls.Concrete = 0f;
            ls.Copper = ls.Iron = ls.Silver = ls.Gold = ls.Nails = ls.Oil = ls.Fuel = ls.Batteries = 0f;
            ls.Titanium = ls.Helium3 = ls.CryoCrystals = ls.Iridium = ls.Money = 0f;
            loser.AbsorbedBy = winner.Id;
            loser.ExtinctReported = true;
            loser.LeaderId = -1;
            if (loser.AbandonedDay < 0) loser.AbandonedDay = _clock != null ? _clock.State.Day : 0;
            foreach (int t in loser.Techs) if (!winner.Techs.Contains(t)) winner.Techs.Add(t);
            Notifications.Post("ЗАВОЮВАННЯ: «" + winner.Name + "» підкорило «" + loser.Name + "». " + moved +
                               " уцілілих переселено до переможців, їхні знання й запаси тепер належать «" + winner.Name + "».");
        }

        void PayTribute(SettlementData s, int day)
        {
            if (s.TributeTo < 0) return;
            var lord = GetSettlement(s.TributeTo);
            if (lord == null || lord.Population == 0 || day > s.TributeUntilDay)
            {
                if (lord != null) Notifications.Post("«" + s.Name + "» більше не платить данину «" + lord.Name + "»");
                s.TributeTo = -1;
                return;
            }
            var from = GetRuntime(s.Id);
            var to = GetRuntime(lord.Id);
            if (from == null || to == null) return;
            float amount = Mathf.Floor(Mathf.Min(from.Stock.Food * 0.1f, 2f + from.Population * 0.3f));
            if (amount >= 1f)
            {
                var goods = new Stockpile();
                MoveFood(from.Stock, goods, amount);
                AddGoods(to.Stock, goods);
            }
            float coinTribute = Mathf.Floor(from.Stock.Money * 0.12f);
            if (coinTribute >= 1f)
            {
                from.Stock.Money -= coinTribute;
                to.Stock.Money += coinTribute;
            }
            if (AreInContact(s, lord)) ChangeRelation(s, lord, -0.5f);
        }

        // ---------- the god's diplomacy (Diplomacy panel) ----------

        public bool GodPeace(SettlementData a, SettlementData b, out string message)
        {
            if (!AtWar(a, b)) { message = "Ці поселення не воюють"; return false; }
            MakePeace(a, b, "з волі бога, що явився у знаменнях");
            if (AreInContact(a, b)) ChangeRelation(a, b, 15f);
            message = "Ви примирили «" + a.Name + "» і «" + b.Name + "»";
            return true;
        }

        /// <summary>Stage 90: Dynastic Royal Marriage between two settlements — instant peace, alliance &amp; +80 relation!</summary>
        public bool ArrangeRoyalMarriage90(SettlementData a, SettlementData b, out string message)
        {
            message = null;
            if (a == null || b == null || a == b || a.Erased || b.Erased) { message = "Неможливо укласти династичний шлюб"; return false; }
            if (AtWar(a, b)) MakePeace(a, b, "через династичний шлюб правлячих родів");
            if (AreInContact(a, b)) ChangeRelation(a, b, 80f);
            if (a.Allies != null && !a.Allies.Contains(b.Id)) a.Allies.Add(b.Id);
            if (b.Allies != null && !b.Allies.Contains(a.Id)) b.Allies.Add(a.Id);
            var rta = GetRuntime(a.Id);
            var rtb = GetRuntime(b.Id);
            if (rta != null) foreach (var v in rta.Residents) if (v != null && v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 12f);
            if (rtb != null) foreach (var v in rtb.Residents) if (v != null && v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 12f);
            message = Loc.T($"Династичний шлюб об'єднав «{a.Name}» та «{b.Name}» у міцний союз!",
                            $"A Royal Marriage united «{a.Name}» and «{b.Name}» in a lasting alliance!");
            Notifications.Post(message);
            return true;
        }

        /// <summary>Stage 90: Peaceful Vassal Buyout / Integration (120 coins) — absorbs vassal population, stockpile &amp; techs peacefully.</summary>
        public bool IntegrateVassal90(SettlementData lord, SettlementData vassal, out string message)
        {
            message = null;
            if (lord == null || vassal == null || lord == vassal || lord.Erased || vassal.Erased) { message = "Неможливо інтегрувати васала"; return false; }
            if (vassal.TributeTo != lord.Id) { message = Loc.T("Це поселення не є васалом (не платить данину).", "This settlement is not a tribute-paying vassal."); return false; }
            if (lord.Stock == null || lord.Stock.Money < 120f) { message = Loc.T("Потрібно 120 монет для мирної інтеграції васала.", "Need 120 coins to peacefully integrate the vassal."); return false; }
            lord.Stock.Money -= 120f;
            vassal.TributeTo = -1;
            Annex(lord, vassal);
            message = Loc.T($"«{lord.Name}» мирно інтегрувало васала «{vassal.Name}» за 120 монет!",
                            $"«{lord.Name}» peacefully integrated vassal «{vassal.Name}» for 120 coins!");
            Notifications.Post(message);
            return true;
        }

        public bool GodIncite(SettlementData a, SettlementData b, out string message)
        {
            if (a == null || b == null || a == b) { message = "Немає цілі"; return false; }
            if (!AreInContact(a, b)) AddContact(a, b, 0f, true);
            ChangeRelation(a, b, -30f);
            AddGrievance(a, b, 35f, "лихе знамення");
            AddGrievance(b, a, 20f, "лихе знамення");
            message = "Лихі знамення посіяли ворожнечу між «" + a.Name + "» і «" + b.Name + "»";
            if (!AtWar(a, b) && Relation(a, b) < -55f && _rng.NextDouble() < 0.5)
                DeclareWar(a, b, "лихі знамення й давня ворожнеча");
            return true;
        }

        public bool GodAlliance(SettlementData a, SettlementData b, out string message)
        {
            if (a == null || b == null || a == b) { message = "Немає цілі"; return false; }
            if (AtWar(a, b)) { message = "Спершу примиріть їх"; return false; }
            if (IsAllied(a, b)) { message = "Вони вже союзники"; return false; }
            if (AreInContact(a, b) && Relation(a, b) < -20f) { message = "Вони надто ворожі одне до одного"; return false; }
            FormAlliance(a, b, "з благословення бога");
            message = "Ви поблагословили союз «" + a.Name + "» і «" + b.Name + "»";
            return true;
        }

        public bool GodDeclareWar(SettlementData a, SettlementData b, out string message)
        {
            if (a == null || b == null || a == b || a.Population == 0 || b.Population == 0) { message = "Немає цілі"; return false; }
            if (AtWar(a, b)) { message = "Вони вже воюють"; return false; }
            DeclareWar(a, b, "воля бога");
            message = "За вашою волею «" + a.Name + "» пішло війною на «" + b.Name + "»";
            return true;
        }
    }
}
