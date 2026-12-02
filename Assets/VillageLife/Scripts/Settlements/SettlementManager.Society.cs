using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 8: the inner life of a village. Mischievous villagers play pranks (hidden tools, frogs in beds, gossip,
    /// stolen food), get caught or blame an innocent, start brawls. Unfaithful spouses begin secret affairs (children
    /// may follow), friends betray secrets, affairs are exposed and marriages end in divorce, so new families form.
    /// Couples may found a new clan name, orphans are adopted, ambitious rivals overthrow chiefs, unhappy villagers
    /// defect to the enemy in war time. The god in a human body can attack, prank and court people directly.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const int MaxSocialPostsPerDay = 3;
        readonly List<VillagerData> _defectors = new List<VillagerData>();

        /// <summary>0..1: how faithful a villager is to spouse, friends and home.</summary>
        public static float Loyalty(VillagerData v)
        {
            if (v == null || v.Traits == null) return 0.5f;
            return Mathf.Clamp01(0.45f * v.Traits.Friendliness + 0.25f * (1f - v.Traits.Aggression) + 0.2f * v.Traits.Diligence + 0.1f +
                                 (v.Happiness - 50f) / 250f);
        }

        bool CanPostSocial(SettlementData s)
        {
            if (s.SocialPostsToday >= MaxSocialPostsPerDay) return false;
            s.SocialPostsToday++;
            return true;
        }

        static bool IsChild(VillagerData v) => SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) == LifeStage.Child;
        static bool IsGrownUp(VillagerData v) => SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) >= LifeStage.Adult;

        // ---------- hourly ----------

        void HourlySociety(SettlementRuntime rt)
        {
            var s = rt.Data;
            int n = rt.Residents.Count;
            if (n < 2) return;
            double now = rt.Now;
            float crime = TechTree.CrimeFactor(s), betray = TechTree.BetrayalFactor(s);
            bool war = AtWarAny(s);
            _defectors.Clear();
            for (int i = 0; i < n; i++)
            {
                var v = rt.Residents[i];
                if (!v.Alive || v.Possessed || v.Carried || v.Traits == null || IsChild(v) || v.IsCaptive) continue;

                // Stage 64: Cumulative conflict tension system (0..100) — NO constant random brawls!
                // Tension slowly builds from unhappiness, hunger, aggressive personality, or active grudges, and decays when peaceful & happy.
                float delta = -2.2f;
                if (v.Happiness < 45f) delta += (45f - v.Happiness) * 0.14f;
                else if (v.Happiness > 65f) delta -= 2.0f;
                if (v.Need(NeedType.Food) < 35f) delta += 2.2f;
                if (v.Traits.Aggression > 0.62f) delta += (v.Traits.Aggression - 0.55f) * 5.0f;
                if (v.Traits.Friendliness < 0.35f) delta += 1.4f;
                if (HasRival64(rt, v)) delta += 2.4f;
                v.ConflictTension64 = Mathf.Clamp(v.ConflictTension64 + delta, 0f, 100f);

                // Incidents only have a chance to fire once cumulative tension passes 48, with long cooldown (1080 min = ~18h)
                if (v.ConflictTension64 >= 48f && now - v.LastMischiefMinutes > 1080.0)
                {
                    float tNorm = Mathf.InverseLerp(48f, 100f, v.ConflictTension64);
                    double triggerChance = (0.012 + 0.055 * tNorm * tNorm) * crime;
                    if (_rng.NextDouble() < triggerChance)
                    {
                        v.LastMischiefMinutes = now;
                        double roll = _rng.NextDouble();
                        if (v.ConflictTension64 >= 88f && IsGrownUp(v) && v.Traits.Aggression > 0.68f && HasRival64(rt, v) && roll < 0.14)
                        {
                            MurderAttempt61(rt, v);
                            v.ConflictTension64 = 0f;
                        }
                        else if (v.ConflictTension64 >= 72f && roll < 0.40)
                        {
                            Quarrel61(rt, v);
                            v.ConflictTension64 *= 0.25f;
                        }
                        else if (v.ConflictTension64 >= 64f && roll < 0.62)
                        {
                            EvilDeed61(rt, v);
                            v.ConflictTension64 *= 0.20f;
                        }
                        else
                        {
                            Prank(rt, v);
                            v.ConflictTension64 *= 0.35f;
                        }
                    }
                }
                if (!IsGrownUp(v)) continue;

                if (v.IsMarried && v.LoverId < 0) TryAffair(rt, v, betray);
                if (v.LoverId >= 0 && v.Id < v.LoverId) CheckAffair(rt, v);
                else if (v.LoverId >= 0 && rt.GetVillager(v.LoverId) == null) v.LoverId = -1;

                if (war && v.CampaignId == 0 && v.Happiness < 30f && Loyalty(v) < 0.35f && _rng.NextDouble() < 0.004 * betray) _defectors.Add(v);
            }
            if (_defectors.Count > 0)
            {
                foreach (var v in _defectors) Defect(rt, v);
                _defectors.Clear();
            }
        }

        // ---------- pranks and brawls ----------

        VillagerData PickVictim(SettlementRuntime rt, VillagerData v)
        {
            VillagerData best = null;
            float worst = float.MaxValue;
            int n = rt.Residents.Count;
            for (int k = 0; k < 6; k++)
            {
                var o = rt.Residents[_rng.Next(n)];
                if (o == v || !o.Alive || o.Carried) continue;
                float rel = SocialUtil.ValueOf(v, o.Id) + (float)_rng.NextDouble() * 15f;
                if (rel < worst) { worst = rel; best = o; }
            }
            return best;
        }

        VillagerData RandomOther(SettlementRuntime rt, VillagerData a, VillagerData b)
        {
            int n = rt.Residents.Count;
            for (int k = 0; k < 8; k++)
            {
                var o = rt.Residents[_rng.Next(n)];
                if (o != a && o != b && o.Alive) return o;
            }
            return null;
        }

        /// <summary>Applies the effect of a prank. Returns false when it could not be done (e.g. empty stock).</summary>
        bool ApplyPrank(SettlementRuntime rt, VillagerData v, VillagerData victim, PrankType t)
        {
            switch (t)
            {
                case PrankType.HideTools:
                    victim.Happiness = Mathf.Max(0f, victim.Happiness - 6f);
                    victim.SetNeed(NeedType.Rest, victim.Need(NeedType.Rest) - 10f);
                    return true;
                case PrankType.FrogInBed:
                    victim.SetNeed(NeedType.Sleep, victim.Need(NeedType.Sleep) - 25f);
                    victim.SetNeed(NeedType.Safety, victim.Need(NeedType.Safety) - 10f);
                    return true;
                case PrankType.Gossip:
                {
                    var third = RandomOther(rt, v, victim);
                    if (third == null) return false;
                    SocialUtil.Change(third, victim, -10f);
                    return true;
                }
                case PrankType.StealFood:
                {
                    if (rt.Stock.Berries + rt.Stock.Fish < 2f) return false;
                    var loot = new Stockpile();
                    MoveFood(rt.Stock, loot, 2f);
                    v.SetNeed(NeedType.Food, v.Need(NeedType.Food) + 25f);
                    return true;
                }
                case PrankType.Splash:
                    victim.Happiness = Mathf.Max(0f, victim.Happiness - 4f);
                    return true;
                case PrankType.ScatterWood:
                    if (rt.Stock.Wood < 2f) return false;
                    rt.Stock.Wood -= 2f;
                    return true;
            }
            return false;
        }

        void Prank(SettlementRuntime rt, VillagerData v)
        {
            var s = rt.Data;
            var victim = PickVictim(rt, v);
            if (victim == null) return;
            var t = (PrankType)_rng.Next(PrankInfo.Count);
            if (!ApplyPrank(rt, v, victim, t)) return;
            NpcPrankGestures(v, victim, t);   // Stage 12: visible when the camera is near
            v.Happiness = Mathf.Min(100f, v.Happiness + 4f);
            s.Pranks++;
            bool caught = _rng.NextDouble() < 0.55 + (TechTree.Has(s, TechId.Law) ? 0.2 : 0.0);
            if (caught)
            {
                SocialUtil.Change(v, victim, -(8f + (float)_rng.NextDouble() * 8f));
                v.Misdeeds += t == PrankType.StealFood ? 2 : 1;
                string verb = PrankInfo.Verb(t, v.Gender == Gender.Female);
                string vicWord = victim.Gender == Gender.Female ? "постраждала " : "постраждав ";
                Karma.Bad(v, verb + " (" + vicWord + victim.FirstName + ")");   // Stage 23 + Stage 48 gendered
                victim.ConflictTension64 = Mathf.Min(100f, victim.ConflictTension64 + 18f);
                bool brawl = victim.Traits != null && !IsChild(victim) && victim.ConflictTension64 >= 72f && victim.Traits.Aggression > 0.58f && _rng.NextDouble() < 0.30;
                if (brawl) { Brawl(rt, victim, v, "пакості"); return; }
                if ((t == PrankType.StealFood || _rng.NextDouble() < 0.35) && CanPostSocial(s))
                    Notifications.Post("«" + s.Name + "»: " + v.FirstName + " " + verb + ", " + vicWord + victim.FirstName + ". Винуватця спіймали.");
            }
            else
            {
                var scapegoat = RandomOther(rt, v, victim);
                if (scapegoat != null)
                {
                    SocialUtil.Change(victim, scapegoat, -6f);
                    if (_rng.NextDouble() < 0.2 && CanPostSocial(s))
                        Notifications.Post("«" + s.Name + "»: хтось " + PrankInfo.Verb(t) + ". " + victim.FirstName + " звинувачує невинного " + scapegoat.FirstName + "!");
                }
            }
        }

        /// <summary>Stage 12: a prank between villagers is acted out when both stand close together.</summary>
        void NpcPrankGestures(VillagerData v, VillagerData victim, PrankType t)
        {
            if (v.Possessed || victim.Possessed) return;
            if (SphericalMath.ArcDistance(v.Position, victim.Position, _planet.Data.Radius) > 6f) return;
            Gesture doer = t == PrankType.Splash ? Gesture.PrankSplash : t == PrankType.FrogInBed ? Gesture.PrankThrow :
                           t == PrankType.Gossip ? Gesture.Whisper : t == PrankType.StealFood ? Gesture.Snatch :
                           t == PrankType.ScatterWood ? Gesture.KickScatter : Gesture.PrankHide;
            Gesture react = t == PrankType.Splash ? Gesture.WetShake : t == PrankType.FrogInBed ? Gesture.Startled :
                            t == PrankType.Gossip ? Gesture.HandsToMouth : t == PrankType.HideTools ? Gesture.ScratchHead : Gesture.ShakeFist;
            VillagerView.Play(v.Id, doer, 0f, 0f, victim.Id);
            VillagerView.Play(victim.Id, react, 0f, 0.6f, v.Id);
            VillagerView.Queue(v.Id, Gesture.PointLaugh, 0f, victim.Id);
        }

        /// <summary>Two villagers fight with fists: both are hurt (never killed), the relation sinks.</summary>
        void Brawl(SettlementRuntime rt, VillagerData a, VillagerData b, string reason)
        {
            var s = rt.Data;
            float pa = a.Traits.Bravery + a.Traits.Aggression + a.Health / 100f + (float)_rng.NextDouble();
            float pb = b.Traits.Bravery + b.Traits.Aggression + b.Health / 100f + (float)_rng.NextDouble();
            var winner = pa >= pb ? a : b;
            var loser = winner == a ? b : a;
            loser.Health = Mathf.Max(5f, loser.Health - (8f + (float)_rng.NextDouble() * 12f));
            winner.Health = Mathf.Max(5f, winner.Health - (2f + (float)_rng.NextDouble() * 6f));
            winner.Victories++;
            SocialUtil.Change(a, b, -20f);
            a.Misdeeds++;
            b.Misdeeds++;
            Karma.Bad(a, "бійка з " + b.FirstName);   // Stage 23
            Karma.Bad(b, "бійка з " + a.FirstName);
            a.Happiness = Mathf.Max(0f, a.Happiness - 6f);
            b.Happiness = Mathf.Max(0f, b.Happiness - 6f);
            a.ConflictTension64 = 0f;
            b.ConflictTension64 = 0f;
            a.LastMischiefMinutes = rt.Now;
            b.LastMischiefMinutes = rt.Now;
            s.Brawls++;
            // Stage 61: real brawls can inflict injuries (wounds, eye injury, or rare severe limb loss!)
            if (_rng.NextDouble() < 0.34)
            {
                double rInj = _rng.NextDouble();
                var kind = rInj < 0.35 ? InjuryKind61.ArmWound
                         : rInj < 0.65 ? InjuryKind61.LegWound
                         : rInj < 0.80 ? InjuryKind61.EyeInjury
                         : rInj < 0.92 ? InjuryKind61.DeepWound
                         : (rInj < 0.96 ? InjuryKind61.MissingArm : InjuryKind61.MissingLeg);
                InflictInjury61(rt, loser, kind, "бійка з " + winner.FirstName);
                // Stage 66: only permanent maiming in a brawl counts as a severe crime
                if (kind == InjuryKind61.MissingArm || kind == InjuryKind61.MissingLeg || kind == InjuryKind61.EyeInjury)
                    winner.SevereCrimes66++;
            }
            if (a.SettlementId == b.SettlementId) StartFistfight(a, b); // Stage 10: they really fight for a while
            if (CanPostSocial(s))
                Notifications.Post("«" + s.Name + "»: бійка! " + a.FirstName + " і " + b.FirstName + " побилися через " + reason + ". Верх узяв(ла) " + winner.FirstName + ".");
        }

        // ---------- Stage 61: quarrels, thefts/sabotage & murders (so real sinners exist alongside the righteous!) ----------

        static bool HasRival64(SettlementRuntime rt, VillagerData v)
        {
            if (v.Relationships == null) return false;
            for (int i = 0; i < v.Relationships.Count; i++)
                if (v.Relationships[i].Value <= -25f && rt.GetVillager(v.Relationships[i].OtherId) != null) return true;
            return false;
        }

        void Quarrel61(SettlementRuntime rt, VillagerData v)
        {
            var victim = PickVictim(rt, v);
            if (victim == null) return;
            var s = rt.Data;
            SocialUtil.Change(v, victim, -(12f + (float)_rng.NextDouble() * 10f));
            v.Happiness = Mathf.Max(0f, v.Happiness - 5f);
            victim.Happiness = Mathf.Max(0f, victim.Happiness - 6f);
            victim.ConflictTension64 = Mathf.Min(100f, victim.ConflictTension64 + 22f);
            v.Misdeeds++;
            Karma.Bad(v, "сварка та образи (" + victim.FirstName + ")");
            int day = _clock != null ? _clock.State.Day : 1;
            AddHistory(v, day, "посварився(лась) з " + victim.FirstName);
            // Stage 64: Quarrel escalates to a fistfight ONLY when cumulative tension is high (>= 75) or real mutual hostility exists!
            float rel = SocialUtil.ValueOf(v, victim.Id);
            float combinedTension = Mathf.Max(v.ConflictTension64, victim.ConflictTension64);
            if (!IsChild(victim) && (combinedTension >= 75f || rel <= -35f) && _rng.NextDouble() < 0.28)
            {
                Brawl(rt, v, victim, "накопичену ворожнечу");
                return;
            }
            if (CanPostSocial(s))
                Notifications.Post("«" + s.Name + "»: гучна сварка між " + v.FirstName + " та " + victim.FirstName + "!", v.Position);
        }

        void EvilDeed61(SettlementRuntime rt, VillagerData v)
        {
            var s = rt.Data;
            var victim = PickVictim(rt, v);
            int kind = _rng.Next(3);
            int day = _clock != null ? _clock.State.Day : 1;
            if (kind == 0) // Theft from granary/storehouse
            {
                if (rt.Stock.Wood >= 3f) rt.Stock.Wood -= 3f;
                else if (rt.Stock.Berries >= 3f) rt.Stock.Berries -= 3f;
                v.Misdeeds += 2;
                v.SevereCrimes66 += 1;
                Karma.Bad(v, "крадіжка зі складу");
                AddHistory(v, day, "обікрав(ла) поселення");
                if (CanPostSocial(s))
                    Notifications.Post("«" + s.Name + "»: " + v.FirstName + " вчинив(ла) крадіжку зі складу!", v.Position);
            }
            else if (kind == 1 && victim != null) // Brutal assault / ambush
            {
                victim.Health = Mathf.Max(6f, victim.Health - (14f + (float)_rng.NextDouble() * 14f));
                SocialUtil.Change(v, victim, -26f);
                v.Misdeeds += 3;
                v.SevereCrimes66 += 2;
                Karma.Bad(v, "підступний напад на " + victim.FirstName);
                AddHistory(v, day, "напав(ла) на " + victim.FirstName);
                if (_rng.NextDouble() < 0.48)
                {
                    var ik = _rng.NextDouble() < 0.4 ? InjuryKind61.DeepWound : (_rng.NextDouble() < 0.6 ? InjuryKind61.ArmWound : InjuryKind61.LegWound);
                    InflictInjury61(rt, victim, ik, "напад " + v.FirstName);
                }
                if (CanPostSocial(s))
                    Notifications.Post("«" + s.Name + "»: напад! " + v.FirstName + " підступно побив(ла) " + victim.FirstName + "!", v.Position);
            }
            else // Vandalism / sabotage
            {
                v.Misdeeds += 2;
                v.SevereCrimes66 += 1;
                Karma.Bad(v, "шкідництво у поселенні");
                AddHistory(v, day, "псував(ла) спільне майно");
                if (CanPostSocial(s))
                    Notifications.Post("«" + s.Name + "»: " + v.FirstName + " пошкодив(ла) майно громади!", v.Position);
            }
        }

        void MurderAttempt61(SettlementRuntime rt, VillagerData killer)
        {
            if (rt.Population < 4) return;   // never wipe out a tiny founder couple
            var victim = PickVictim(rt, killer);
            if (victim == null || IsChild(victim) || victim == killer) return;
            float rel = SocialUtil.ValueOf(killer, victim.Id);
            if (rel > -10f && killer.Misdeeds < 2) { Quarrel61(rt, killer); return; }

            var s = rt.Data;
            int day = _clock != null ? _clock.State.Day : 1;
            // 55% chance the victim survives with a severe injury/limb loss; 45% fatal murder!
            if (_rng.NextDouble() < 0.55)
            {
                victim.Health = Mathf.Max(8f, victim.Health - 32f);
                var severe = _rng.NextDouble() < 0.35 ? InjuryKind61.MissingArm
                           : _rng.NextDouble() < 0.70 ? InjuryKind61.MissingLeg : InjuryKind61.DeepWound;
                InflictInjury61(rt, victim, severe, "замах " + killer.FirstName);
                killer.Misdeeds += 4;
                killer.SevereCrimes66 += 3;
                Karma.Bad(killer, "замах на вбивство " + victim.FullName);
                AddHistory(killer, day, "скоїв(ла) замах на " + victim.FullName);
                Notifications.Post("«" + s.Name + "»: жорстокий замах! " + killer.FirstName + " важко скалічив(ла) " + victim.FirstName + "!", victim.Position);
                return;
            }

            killer.SevereCrimes66 += 5;
            Karma.RecordKill68(killer, victim.FullName, false);
            Notifications.Post("«" + s.Name + "»: ВБИВСТВО! " + killer.FullName + " вбив(ла) " + victim.FullName + "!", victim.Position);
            _brain.Kill(victim, rt, "вбивства (" + killer.FirstName + ")");
        }

        // ---------- affairs, betrayal, divorce ----------

        void TryAffair(SettlementRuntime rt, VillagerData v, float betray)
        {
            float loyal = Loyalty(v);
            if (loyal > 0.55f) return;
            var spouse = rt.GetVillager(v.SpouseId);
            float marriage = spouse != null ? SocialUtil.ValueOf(v, spouse.Id) : 0f;
            double chance = 0.006 * (0.6f - loyal) * betray * (marriage < 40f ? 2.0 : 1.0);
            if (_rng.NextDouble() >= chance) return;
            VillagerData lover = null;
            float best = 55f;
            foreach (var r in v.Relationships)
            {
                if (r.Value < best || r.OtherId == v.SpouseId) continue;
                var o = rt.GetVillager(r.OtherId);
                if (o == null || !o.Alive || o.Gender == v.Gender || o.LoverId >= 0 || !IsGrownUp(o) || SocialUtil.Related(v, o) || o.IsCaptive) continue;
                best = r.Value;
                lover = o;
            }
            if (lover == null) return;
            StartAffair(rt, v, lover);
        }

        void StartAffair(SettlementRuntime rt, VillagerData a, VillagerData b)
        {
            if (a == null || b == null || a.IsCaptive || b.IsCaptive) return;   // never with a prisoner
            a.LoverId = b.Id;
            b.LoverId = a.Id;
            SocialUtil.Change(a, b, 10f);
            rt.Data.Affairs++;
            var woman = a.Gender == Gender.Female ? a : b;
            var man = woman == a ? b : a;
            var sp = SpeciesRegistry.Get(woman.SpeciesId);
            if (!woman.Pregnant && woman.BirthCooldownYears <= 0f && woman.AgeYears >= sp.AdultAge && woman.AgeYears <= sp.FertileMaxAge && _rng.NextDouble() < 0.25)
            {
                woman.Pregnant = true;
                woman.PregnancyYears = 0f;
                woman.PregnancyFatherId = man.Id;
            }
        }

        void CheckAffair(SettlementRuntime rt, VillagerData v)
        {
            var lover = rt.GetVillager(v.LoverId);
            if (lover == null || !lover.Alive) { v.LoverId = -1; return; }
            if (!v.IsMarried && !lover.IsMarried) return; // free lovers: they may simply marry
            var woman = v.Gender == Gender.Female ? v : lover;
            bool child = woman.Pregnant && woman.PregnancyFatherId >= 0 && woman.PregnancyFatherId != woman.SpouseId;   // Fix pack 6: a child of the god's blessing (-1) betrays nobody
            double chance = 0.01 * (TechTree.Has(rt.Data, TechId.Law) ? 1.8 : 1.0) * (child ? 3.0 : 1.0);
            if (_rng.NextDouble() < chance) ExposeAffair(rt, v, lover);
        }

        void ExposeAffair(SettlementRuntime rt, VillagerData a, VillagerData b)
        {
            var s = rt.Data;
            s.Betrayals++;
            a.Misdeeds++;
            b.Misdeeds++;
            Karma.Bad(a, "зрада з " + b.FirstName, true);   // Stage 23
            Karma.Bad(b, "зрада з " + a.FirstName, true);
            // sometimes a friend betrays the secret
            VillagerData teller = null;
            foreach (var r in a.Relationships)
            {
                if (r.Value < 40f || r.OtherId == b.Id || r.OtherId == a.SpouseId) continue;
                var o = rt.GetVillager(r.OtherId);
                if (o != null && o.Alive && !IsChild(o) && Loyalty(o) < 0.5f) { teller = o; break; }
            }
            if (teller != null) SocialUtil.Change(a, teller, -40f);
            string text = "ЗРАДА у «" + s.Name + "»: " + a.FirstName + " і " + b.FirstName + " мали таємний роман" +
                          (teller != null ? " (таємницю видав(ла) друг " + teller.FirstName + ")" : "") + "!";
            bool divorced = Betrayed(rt, a, b, ref text) | Betrayed(rt, b, a, ref text);
            Notifications.Post(text);
            if (a.IsMarried || b.IsMarried) { a.LoverId = -1; b.LoverId = -1; }
            else if (divorced) Notifications.Post("«" + s.Name + "»: " + a.FirstName + " і " + b.FirstName + " більше не ховаються, можливо, скоро буде нова сім'я.");
        }

        /// <summary>The spouse of the cheater learns the truth. Returns true when the marriage ends.</summary>
        bool Betrayed(SettlementRuntime rt, VillagerData cheater, VillagerData lover, ref string text)
        {
            var spouse = rt.GetVillager(cheater.SpouseId);
            if (spouse == null || !spouse.Alive || spouse == lover) return false;
            SocialUtil.Change(spouse, cheater, -60f);
            SocialUtil.Change(spouse, lover, -45f);
            spouse.Happiness = Mathf.Max(0f, spouse.Happiness - 30f);
            if (spouse.Traits != null && spouse.Traits.Aggression > 0.5f && _rng.NextDouble() < 0.6) Brawl(rt, spouse, lover, "зради");
            bool divorce = SocialUtil.ValueOf(spouse, cheater) < -10f || _rng.NextDouble() < 0.5;
            if (divorce)
            {
                Divorce(rt, cheater, spouse, false);
                text += " " + spouse.FirstName + " розлучається з " + cheater.FirstName + ".";
                return true;
            }
            text += " " + spouse.FirstName + " пробачає " + cheater.FirstName + ".";
            return false;
        }

        public void Divorce(SettlementRuntime rt, VillagerData a, VillagerData b, bool announce)
        {
            if (rt == null || a == null) return;
            if (b == null) b = GetVillager(a.SpouseId);
            if (b != null) GenealogyBook.EndUnion(a.Id, b.Id, _clock.State.Day, "розлучення");   // Stage 28
            a.SpouseId = -1;
            a.ExSpouseId = b != null ? b.Id : -1;
            if (b != null && b.SpouseId == a.Id) { b.SpouseId = -1; b.ExSpouseId = a.Id; }
            rt.Data.Divorces++;
            if (b != null)
            {
                var man = a.Gender == Gender.Male ? a : b;
                var woman = man == a ? b : a;
                if (man.HomeBuildingId >= 0 && man.HomeBuildingId == woman.HomeBuildingId && rt.GetVillager(man.Id) != null) MoveHome(rt, man, -1);
            }
            if (announce && b != null)
                Notifications.Post("«" + rt.Data.Name + "»: " + a.FirstName + " і " + b.FirstName + " розлучилися. Тепер кожен може створити нову сім'ю.");
        }

        void Defect(SettlementRuntime rt, VillagerData v)
        {
            var s = rt.Data;
            if (!v.Alive || v.Possessed || rt.GetVillager(v.Id) == null) return;
            SettlementRuntime enemy = null;
            foreach (var w in s.Wars)
            {
                var e = GetRuntime(w.EnemyId);
                if (e != null && e.Population > 0) { enemy = e; break; }
            }
            if (enemy == null) return;
            if (v.IsMarried) Divorce(rt, v, GetVillager(v.SpouseId), false);
            v.LoverId = -1;
            MoveVillagerTo(v, rt, enemy);
            v.Defector = true;
            v.Misdeeds += 3;
            Karma.Bad(v, "зрадив(ла) своє поселення й втік(ла) до ворога", true);   // Stage 23
            s.Betrayals++;
            s.Morale = Mathf.Max(0f, s.Morale - 10f);
            enemy.Data.ResearchPoints += 15f;
            enemy.Data.Morale = Mathf.Min(100f, enemy.Data.Morale + 5f);
            foreach (var o in rt.Residents) if (o.Alive) SocialUtil.Change(o, v, -30f);
            Notifications.Post("ЗРАДНИК! " + v.FullName + " втік(ла) з «" + s.Name + "» до ворога «" + enemy.Data.Name + "» і видав(ла) таємниці (+15 знань ворогу).");
        }

        // ---------- daily: adoption, coups ----------

        void DailySociety(SettlementRuntime rt)
        {
            DailyMarriages(rt);   // Fix pack 6: couples drift apart or closer, a long crisis may end in a divorce (SettlementManager.Marriage)
            if (rt.Population < 3) return;
            TryAdopt(rt);
            TryCoup(rt);
            TryMigrate(rt);   // Stage 24: families may move to another village of their own will
            AutoProfessions30(rt);   // Stage 30: every grown-up has a trade
            TradeNames33(rt);        // Stage 33: families called after their trade
            DailyStage34(rt);        // Stage 34: trees planted by the houses
        }

        void TryAdopt(SettlementRuntime rt)
        {
            var s = rt.Data;
            VillagerData orphan = null;
            foreach (var v in rt.Residents)
            {
                if (!v.Alive || !IsChild(v)) continue;
                if (!HasNoCloseKin(v)) continue;   // Stage 23: parents, grandparents or a grown-up brother or sister take care of it
                orphan = v;
                break;
            }
            if (orphan == null) return;
            VillagerData mother = null;
            float best = 0.45f;
            foreach (var w in rt.Residents)
            {
                if (!w.Alive || w.Gender != Gender.Female || !w.IsMarried || w.Traits == null || w.ChildrenIds.Count >= 4) continue;
                var h = rt.GetVillager(w.SpouseId);
                if (h == null || !h.Alive) continue;
                var wh = rt.GetBuilding(w.HomeBuildingId);
                if (wh == null || FreeBeds(wh) < 1) continue;   // Stage 23: only a family with room in its home adopts
                float score = w.Traits.Friendliness + (w.ChildrenIds.Count == 0 ? 0.3f : 0f) + (float)_rng.NextDouble() * 0.2f;
                if (score > best) { best = score; mother = w; }
            }
            if (mother == null) return;
            var father = rt.GetVillager(mother.SpouseId);
            orphan.MotherId = mother.Id;
            orphan.FatherId = father.Id;
            if (!mother.ChildrenIds.Contains(orphan.Id)) mother.ChildrenIds.Add(orphan.Id);
            if (!father.ChildrenIds.Contains(orphan.Id)) father.ChildrenIds.Add(orphan.Id);
            SocialUtil.Change(orphan, mother, 40f);
            SocialUtil.Change(orphan, father, 35f);
            if (mother.HomeBuildingId >= 0) MoveHome(rt, orphan, mother.HomeBuildingId);
            mother.Happiness = Mathf.Min(100f, mother.Happiness + 10f);
            Karma.Good(mother, 5, "усиновила сироту " + orphan.FirstName, true);   // Stage 23
            Karma.Good(father, 5, "усиновив сироту " + orphan.FirstName, true);
            AddHistory(orphan, _clock.State.Day, "усиновлен" + (orphan.Gender == Gender.Female ? "а" : "ий") + " родиною " + father.FamilyName);
            s.Adoptions++;
            Notifications.Post("«" + s.Name + "»: " + mother.FirstName + " і " + father.FirstName + " прихистили сироту " + orphan.FirstName + ". Тепер у дитини нова родина.");
        }

        /// <summary>Stage 23: an orphan with nobody close left: no living parent, grandparent or grown-up brother or sister.</summary>
        bool HasNoCloseKin(VillagerData v)
        {
            var m = GetVillager(v.MotherId);
            var f = GetVillager(v.FatherId);
            if (m != null && m.Alive || f != null && f.Alive) return false;
            foreach (var p in new[] { m, f })
            {
                if (p == null) continue;
                var g1 = GetVillager(p.MotherId);
                var g2 = GetVillager(p.FatherId);
                if (g1 != null && g1.Alive || g2 != null && g2.Alive) return false;
            }
            var rt = GetRuntime(v.SettlementId);
            if (rt != null)
                foreach (var o in rt.Residents)
                    if (o != v && o.Alive && !IsMinor(o) && ((v.MotherId >= 0 && o.MotherId == v.MotherId) || (v.FatherId >= 0 && o.FatherId == v.FatherId))) return false;
            return true;
        }

        void TryCoup(SettlementRuntime rt)
        {
            var s = rt.Data;
            var chief = LeaderOf(s);
            if (chief == null || chief.Possessed) return;
            VillagerData rival = null;
            foreach (var v in rt.Residents)
            {
                if (v == chief || !v.Alive || v.Traits == null || !IsGrownUp(v) || v.Possessed) continue;
                if (v.Traits.Aggression < 0.6f || SocialUtil.ValueOf(v, chief.Id) > -30f) continue;
                if (rival == null || v.Traits.Bravery > rival.Traits.Bravery) rival = v;
            }
            if (rival == null) return;
            double chance = 0.08 * TechTree.CrimeFactor(s) * (chief.Happiness < 40f ? 1.5 : 1.0);
            if (_rng.NextDouble() >= chance) return;
            int supporters = 0;
            foreach (var o in rt.Residents)
                if (o != rival && o != chief && o.Alive && SocialUtil.ValueOf(o, rival.Id) > SocialUtil.ValueOf(o, chief.Id)) supporters++;
            if (supporters * 2 < rt.Population - 2)
            {
                rival.Misdeeds += 2;
                Karma.Bad(rival, "змова проти вождя " + chief.FirstName, true);   // Stage 23
                SocialUtil.Change(rival, chief, -20f);
                Notifications.Post("«" + s.Name + "»: " + rival.FullName + " спробував(ла) скинути вождя " + chief.FirstName + ", але громада не підтримала змовника.");
                return;
            }
            s.LeaderId = rival.Id;
            s.LeaderSinceDay = _clock.State.Day;
            chief.Happiness = Mathf.Max(0f, chief.Happiness - 25f);
            s.Betrayals++;
            Notifications.Post("ПЕРЕВОРОТ у «" + s.Name + "»: " + rival.FullName + " скинув(ла) вождя " + chief.FullName + " і сам(а) очолив(ла) поселення!");
        }

        // ---------- the god in a human body ----------

        /// <summary>X in possession: the possessed villager hits the person in front. May kill, may start a war.</summary>
        public bool GodAvatarAttack(VillagerData v, VillagerData o, out string message) => GodAvatarAttack(v, o, 1f, out message, out _);

        /// <summary>Hit with a strength multiplier (weapon, combo, stamina). fightsBack: the victim wants to fight on.</summary>
        public bool GodAvatarAttack(VillagerData v, VillagerData o, float strength, out string message, out bool fightsBack, bool isFirearm = false)
        {
            message = null;
            fightsBack = false;
            if (v == null || o == null || !o.Alive) return false;
            // Stage 29: a blow at a baby in someone's arms lands on the one who carries it (never the child)
            if (o.InArms) { var carrier = GetVillager(o.CarrierId); if (carrier != null && carrier.Alive && carrier != v) o = carrier; }
            bool alreadyFighting = o.Brawling; // a running fistfight is reported once, not for every blow
            if (!isFirearm && IsChild(o)) { message = "Рука не піднімається на дитину"; return false; }
            var rtO = GetRuntime(o.SettlementId);
            if (rtO == null) return false;
            float power = (0.7f + (v.Traits != null ? v.Traits.Aggression * 0.6f : 0.3f)) * Mathf.Clamp(v.Health / 100f, 0.4f, 1f);
            if (IsChild(v)) power *= 0.3f;
            float dmg = (14f + (float)_rng.NextDouble() * 12f) * power * Mathf.Max(0.1f, strength);
            o.Health -= dmg;
            o.Happiness = Mathf.Max(0f, o.Happiness - 10f);
            o.SetNeed(NeedType.Safety, o.Need(NeedType.Safety) - 30f);
            bool killed = o.Health <= 0f;
            if (killed)
            {
                o.Health = 0f;
                v.Victories++;
                _brain.Kill(o, rtO, isFirearm ? "пострілу " + v.FullName : "удару " + v.FullName);
                message = "Ви вбили " + o.FullName + "!";
            }
            else
            {
                bool fightBack = !IsChild(o) && (o.Brawling || (o.Traits != null && o.Health > 25f &&
                                 o.Traits.Bravery + o.Traits.Aggression > 0.9f + (float)_rng.NextDouble() * 0.4f));
                if (fightBack)
                {
                    fightsBack = true;
                    o.LookAt = v.Position;
                    o.HasLookAt = true;
                    message = o.FirstName + " б'ється! Здоров'я: ви " + Mathf.RoundToInt(v.Health) + ", " + o.FirstName + " " + Mathf.RoundToInt(o.Health);
                }
                else
                {
                    Vector3 away = (o.Position + (o.Position - v.Position) * 4f).normalized;
                    if (!_planet.Data.IsWater(away)) OrderMove(o, away);
                    message = o.FirstName + " тікає (здоров'я " + Mathf.RoundToInt(o.Health) + ")";
                }
            }
            // Stage 68: If the target was an enemy raider attacking our settlement or already attacking us, killing them is forgiven as self-defense!
            bool selfDefense = (o.CampaignId > 0 && o.SettlementId != v.SettlementId) ||
                               (o.Action == ActionType.Fight && o.PartnerId == v.Id && !v.Brawling);
            if (killed || !alreadyFighting) ReportAssault(v, o, killed, true, selfDefense);
            return true;
        }

        /// <summary>Stage 12: what the last GodAvatarPrank / GodAvatarRomance did (for the gestures).</summary>
        public PrankType LastAvatarPrank;
        public bool LastAvatarPrankAngry;
        public RomanceResult LastAvatarRomance;

        /// <summary>Z in possession: a prank on the person in front.</summary>
        public bool GodAvatarPrank(VillagerData v, VillagerData o, out string message)
        {
            message = null;
            if (v == null || o == null || !o.Alive) return false;
            var rt = GetRuntime(o.SettlementId);
            if (rt == null) return false;
            PrankType[] kinds = { PrankType.HideTools, PrankType.FrogInBed, PrankType.Splash, PrankType.Gossip };
            var t = kinds[_rng.Next(kinds.Length)];
            if (!ApplyPrank(rt, v, o, t)) t = PrankType.Splash;
            LastAvatarPrank = t;
            LastAvatarPrankAngry = false;
            rt.Data.Pranks++;
            v.Happiness = Mathf.Min(100f, v.Happiness + 5f);
            SocialUtil.Change(v, o, -8f);
            v.Misdeeds++;
            Karma.Bad(v, "пакость для " + o.FirstName);   // Stage 23
            // the young and the cheerful laugh, the grumpy get angry
            if (o.Traits != null && o.Traits.Aggression > 0.6f && !IsChild(o) && _rng.NextDouble() < 0.6)
            {
                o.LookAt = v.Position;
                o.HasLookAt = true;
                v.Health = Mathf.Max(3f, v.Health - 6f);
                SocialUtil.Change(v, o, -10f);
                LastAvatarPrankAngry = true;
                string pVerb = PrankInfo.Verb(t, v.Gender == Gender.Female);
                string angry = o.Gender == Gender.Female ? " розлютилася і штовхнула вас!" : " розлютився і штовхнув вас!";
                message = "Ви " + pVerb + ". " + o.FirstName + angry;
            }
            else message = "Ви " + PrankInfo.Verb(t, v.Gender == Gender.Female) + ". " + o.FirstName + ": " + SocialUtil.Label(SocialUtil.ValueOf(o, v.Id));
            var sv = GetSettlement(v.SettlementId);
            var so = GetSettlement(o.SettlementId);
            if (sv != null && so != null && sv != so)
            {
                AddGrievance(so, sv, 6f, "образа від " + v.FullName);
                if (AreInContact(sv, so)) ChangeRelation(sv, so, -3f);
            }
            return true;
        }

        /// <summary>V in possession: flirt, propose, or begin a secret affair with the person in front.</summary>
        public bool GodAvatarRomance(VillagerData v, VillagerData o, out string message)
        {
            message = null;
            LastAvatarRomance = RomanceResult.None;
            if (v == null || o == null || !o.Alive) return false;
            if (IsChild(o) || IsChild(v)) { message = "Діти ще замалі для кохання"; return false; }
            if (o.Id == v.SpouseId)
            {
                SocialUtil.Change(v, o, 10f);
                v.Happiness = Mathf.Min(100f, v.Happiness + 5f);
                o.Happiness = Mathf.Min(100f, o.Happiness + 5f);
                LastAvatarRomance = RomanceResult.Spouse;
                message = "Кохання з " + o.FirstName + " міцнішає";
                return true;
            }
            if (o.Gender == v.Gender) { LastAvatarRomance = RomanceResult.Kin; message = o.FirstName + " сприймає вас як друга"; SocialUtil.Change(v, o, 3f); return true; }   // Stage 28: kinship does not forbid love
            float charm = 6f + (v.Traits != null ? v.Traits.Sociability * 6f : 3f);
            SocialUtil.Change(v, o, charm);
            float rel = SocialUtil.ValueOf(v, o.Id);
            var rtV = GetRuntime(v.SettlementId);
            if (SocialUtil.CanCourt(v, o) && IsGrownUp(v) && IsGrownUp(o) && rel >= 40f && rtV != null)
            {
                var so = GetSettlement(o.SettlementId);
                var sv = rtV.Data;
                if (so != null && so != sv)
                {
                    var rtO = GetRuntime(so.Id);
                    if (rtO != null) MoveVillagerTo(o, rtO, rtV);
                    if (AreInContact(sv, so)) ChangeRelation(sv, so, 10f);
                    Notifications.Post("Шлюб поєднав «" + sv.Name + "» і «" + so.Name + "»: " + o.FirstName + " переїжджає до " + v.FirstName + ".");
                }
                Marry(rtV, v, o, true);
                LastAvatarRomance = RomanceResult.Married;
                message = "Ви одружилися з " + o.FirstName + "!";
                return true;
            }
            if ((v.IsMarried || o.IsMarried) && rel >= 50f && v.LoverId < 0 && o.LoverId < 0 && o.SettlementId == v.SettlementId && rtV != null && !v.IsCaptive && !o.IsCaptive)
            {
                StartAffair(rtV, v, o);
                LastAvatarRomance = RomanceResult.Affair;
                message = "Таємний роман з " + o.FirstName + "... Якщо дізнаються, буде скандал!";
                return true;
            }
            LastAvatarRomance = RomanceResult.Flirt;
            message = o.FirstName + ": " + SocialUtil.Label(rel) + " (" + Mathf.RoundToInt(rel) + "). " +
                      (v.IsMarried || o.IsMarried ? "Для роману потрібно 50+" : "Для шлюбу потрібно 40+");
            return true;
        }
    }
}
