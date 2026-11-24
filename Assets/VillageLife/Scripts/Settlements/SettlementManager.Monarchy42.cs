using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 42: Full monarchy & political lifecycle system.
    /// - Single official ruler per settlement/kingdom (explicit RoyalStatus42).
    /// - Automatic hereditary succession on monarch death (eldest son -> daughter -> nearest kin -> throne struggle).
    /// - Trait & context-driven ruling styles (Just, Tyrant, Warrior, Peacemaker, Merchant, Religious, Spendthrift).
    /// - Autonomous ruler decisions (taxes, laws, wars, alliances, construction, festivals).
    /// - Merit-based royal statues & historical memory (keep, relocate, demolish, replace).
    /// - Grievance-driven revolutions (Discontent -> Protests -> Uprising -> Civil War).
    /// - Royal family fate (exile to another realm, imprisonment, execution, abdication) & heir restoration uprisings.
    /// - Post-revolution government transitions (Monarchy, Republic, Dictatorship, Oligarchy, Theocracy).
    /// </summary>
    public sealed partial class SettlementManager
    {
        public MonarchyState42 EnsureMonarchy42(SettlementData s)
        {
            if (s == null) return null;
            if (s.Monarchy42 == null) s.Monarchy42 = new MonarchyState42();
            if (s.Monarchy42.History == null) s.Monarchy42.History = new List<RulerHistoryEntry42>();
            return s.Monarchy42;
        }

        /// <summary>Called daily from DailyCouncil for every active settlement.</summary>
        void DailyMonarchy42(SettlementRuntime rt, int day)
        {
            var s = rt.Data;
            if (s == null || s.Erased || rt.Population <= 0) return;
            var m = EnsureMonarchy42(s);

            var ruler = GetValidRuler42(rt, m);
            if (ruler == null)
            {
                // Synchronize with LeaderId if already set, otherwise crown/elect initial ruler
                var existingLeader = LeaderOf(s);
                if (existingLeader != null && existingLeader.Alive && !existingLeader.IsCaptive)
                {
                    InstallRuler42(rt, existingLeader, day, false, null);
                    ruler = existingLeader;
                }
                else
                {
                    ruler = HandleVacantThrone42(rt, day, null, "відсутність правителя");
                }
            }
            if (ruler == null) return;

            // Keep LeaderId and Monarchy42.RulerId strictly in sync
            s.LeaderId = ruler.Id;
            m.RulerId = ruler.Id;

            // Republics hold periodic elections every 2 game years
            if (m.Government == (int)GovernmentType42.Republic && day - m.ReignStartDay >= SimulationTime.DaysPerYear * 2)
            {
                var elected = PickPoliticalCandidate42(rt, GovernmentType42.Republic, ruler);
                if (elected != null && elected.Id != ruler.Id)
                {
                    RecordRulerEnd42(m, ruler, day, "завершення строку (вибори)");
                    InstallRuler42(rt, elected, day, false, null);
                    Notifications.Post("«" + s.Name + "»: на виборах обрано нового " +
                        MonarchyNames42.RulerTitle(m.Government, elected.Gender == Gender.Female).ToLowerInvariant() +
                        " — " + elected.FullName, s.Center);
                    ruler = elected;
                }
                else
                {
                    m.ReignStartDay = day;
                }
            }

            // Re-evaluate ruling style from character & realm situation
            m.RuleStyle = (int)ComputeRuleStyle42(rt, ruler);

            // Guarantee strictly one monarch & accurate family/heir titles
            SyncRoyalTitles42(rt, ruler);

            // Stage 47: Royal family never performs manual labor — they hold court, inspect the realm & issue orders
            TickRoyalGovernance47(rt, ruler);

            // Autonomous ruler decisions (taxes, laws, policy, diplomacy, construction)
            ApplyRulerDecisions42(rt, ruler, day);

            // Update realm metrics (popularity, stability, unrest)
            UpdateRealmMetrics42(rt, ruler, day);

            // Evaluate real achievements for a royal statue
            EvaluateRoyalStatue42(rt, ruler, day);

            // Grievance-driven revolution & deposed dynasty restoration checks
            TickRevolution42(rt, ruler, day);
        }

        /// <summary>Stage 47: true when this living villager is an active member of the ruling royal family (has a Castle).</summary>
        public static bool IsRoyalFamily42(VillagerData v, SettlementData s) =>
            v != null && v.Alive && v.RoyalTitle42 != 0 && v.RoyalTitle42 != (int)RoyalStatus42.DeceasedMonarch && HasUsableCastle42(s);

        /// <summary>
        /// Stage 47: Royal family members never perform manual labor. Instead they hold court at the Castle,
        /// inspect construction sites and workshops, and issue royal decrees that inspire nearby workers.
        /// </summary>
        void TickRoyalGovernance47(SettlementRuntime rt, VillagerData ruler)
        {
            var s = rt.Data;
            if (!HasUsableCastle42(s)) return;

            BuildingData castle = null;
            BuildingData activeSite = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b == null || b.Burned) continue;
                if (b.Type == BuildingType.Castle && b.Usable) castle = b;
                if (b.UnderConstruction && activeSite == null) activeSite = b;
            }

            double now = _clock != null ? _clock.State.TotalMinutes : 0.0;
            float localH = SphericalMath.LocalSolarHour(_clock != null ? _clock.State.HourOfDay : 12f, s.Center);
            bool dayTime = localH >= 7f && localH <= 20f;

            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (!IsRoyalFamily42(v, s) || v.Possessed || v.Carried || v.CampaignId != 0) continue;

                // Strip any manual labor profession or active labor task
                if (v.Profession != Profession.None) v.Profession = Profession.None;
                if (v.Task != null && v.Task.Active) v.Task.Active = false;
                if (v.Action == ActionType.Work || v.Action == ActionType.Build || v.Action == ActionType.Hunt || v.Action == ActionType.Herd || v.Action == ActionType.Tame)
                {
                    _brain.StopCurrent(v, rt);
                    v.Action = ActionType.Idle;
                    v.Phase = ActionPhase.Performing;
                }

                // Clear from any building worker slot
                for (int bi = 0; bi < s.Buildings.Count; bi++)
                {
                    var b = s.Buildings[bi];
                    if (b != null && b.WorkerId == v.Id) b.WorkerId = -1;
                }

                if (!dayTime || v.Brawling || v.Undertaker) continue;
                if (v.Action != ActionType.Idle && v.Action != ActionType.Wander) continue;

                // Monarch & Heir actively inspect the realm and issue orders to workers; Consort holds court near Castle
                bool isCommander = v.RoyalTitle42 == (int)RoyalStatus42.Monarch || v.RoyalTitle42 == (int)RoyalStatus42.Heir;
                Vector3 goal = castle != null ? castle.DoorPosition : s.Center;
                if (isCommander && activeSite != null && ((_clock != null ? _clock.State.Day : 0) + v.Id) % 2 == 0)
                    goal = activeSite.DoorPosition;

                float dist = SphericalMath.ArcDistance(v.Position, goal, _planet.Data.Radius);
                if (dist > 3.2f)
                {
                    v.Destination = goal;
                    v.Action = ActionType.MoveOrder;
                    v.Phase = ActionPhase.Moving;
                }
                else if (isCommander)
                {
                    // Issue a royal order boosting nearby workers & builders!
                    int inspired = 0;
                    for (int j = 0; j < rt.Residents.Count; j++)
                    {
                        var w = rt.Residents[j];
                        if (w == null || !w.Alive || w.Id == v.Id || IsRoyalFamily42(w, s)) continue;
                        if (SphericalMath.ArcDistance(w.Position, v.Position, _planet.Data.Radius) <= 12f)
                        {
                            if (w.InspiredUntil < now + 90.0) w.InspiredUntil = now + 90.0;
                            inspired++;
                        }
                    }
                    if (inspired > 0)
                    {
                        VillagerView.Play(v.Id, Gesture.Wave, 1.4f);
                        var view = GetView(v.Id);
                        if (view != null && _rng.NextDouble() < 0.35)
                        {
                            string decree = v.RoyalTitle42 == (int)RoyalStatus42.Monarch
                                ? (activeSite != null ? "Наказ короля: прискорити будову!" : "Указ правителя: до праці!")
                                : "Наказ спадкоємця!";
                            FloatingText.Spawn(view.transform.position + view.transform.up * 2.2f, view.transform.up, decree, new Color(1f, 0.86f, 0.36f), 15, 0f, 2.2f);
                        }
                    }
                }
            }
        }

        /// <summary>Stage 68 (report 224359): when a king, queen or royal family member is resettled to another settlement, they relinquish the throne of their old settlement immediately.</summary>
        void OnVillagerMigratedMonarchy68(SettlementRuntime from, SettlementRuntime to, VillagerData v)
        {
            if (from == null || from.Data == null || v == null) return;
            var sFrom = from.Data;
            var mFrom = EnsureMonarchy42(sFrom);
            int day = _clock != null ? _clock.State.Day : 1;

            bool wasRuler = mFrom.RulerId == v.Id || sFrom.LeaderId == v.Id;
            if (wasRuler)
            {
                string toName = to != null && to.Data != null ? to.Data.Name : "інше поселення";
                AddHistory(v, day, "склав(ла) повноваження правителя «" + sFrom.Name + "» через переселення до «" + toName + "»");
                RecordRulerEnd42(mFrom, v, day, "переселився(лась) до «" + toName + "»");
                mFrom.RulerId = -1;
                sFrom.LeaderId = -1;
                v.RoyalTitle42 = (int)RoyalStatus42.None;
                v.Dynasty42 = null;

                if (from.Population > 0)
                {
                    if (mFrom.Government == (int)GovernmentType42.Monarchy)
                    {
                        var heir = FindHeir42(from, v, out string relation);
                        if (heir != null)
                        {
                            InstallRuler42(from, heir, day, true, mFrom.DynastyName);
                            Notifications.Post("«" + sFrom.Name + "»: після переселення " + v.FullName + " престол успадкував(ла) " +
                                relation + " — " + MonarchyNames42.RulerTitle(mFrom.Government, heir.Gender == Gender.Female) +
                                " " + heir.FullName + "!", sFrom.Center);
                        }
                        else
                        {
                            var next = HandleVacantThrone42(from, day, v, "переселення правителя");
                            if (next != null)
                                Notifications.Post("«" + sFrom.Name + "»: після переселення " + v.FullName + " новим правителем став(ла) " + next.FullName, sFrom.Center);
                        }
                    }
                    else
                    {
                        var next = HandleVacantThrone42(from, day, v, "переселення керівника");
                        if (next != null)
                            Notifications.Post("«" + sFrom.Name + "»: після переселення " + v.FullName + " новим лідером став(ла) " + next.FullName, sFrom.Center);
                    }
                }
            }
            else if (v.RoyalTitle42 != (int)RoyalStatus42.None)
            {
                v.RoyalTitle42 = (int)RoyalStatus42.None;
                v.Dynasty42 = null;
                var curRuler = GetValidRuler42(from, mFrom);
                if (curRuler != null) SyncRoyalTitles42(from, curRuler);
            }

            if (to != null && to.Data != null)
            {
                var mTo = EnsureMonarchy42(to.Data);
                var toRuler = GetValidRuler42(to, mTo);
                if (toRuler != null) SyncRoyalTitles42(to, toRuler);
                else if (to.Population == 1) DailyMonarchy42(to, day);
            }
        }

        /// <summary>Called immediately from ProcessDeaths when any villager dies.</summary>
        void OnVillagerDiedMonarchy42(SettlementRuntime rt, VillagerData dead, string cause)
        {
            if (rt == null || dead == null) return;
            var s = rt.Data;
            var m = EnsureMonarchy42(s);
            if (m.RulerId != dead.Id && s.LeaderId != dead.Id) return;

            int day = _clock != null ? _clock.State.Day : 1;
            dead.RoyalTitle42 = (int)RoyalStatus42.DeceasedMonarch;
            AddHistory(dead, day, "завершив(ла) правління (" + cause + ")");
            RecordRulerEnd42(m, dead, day, "помер(ла) від " + cause);

            m.RulerId = -1;
            s.LeaderId = -1;

            if (rt.Population <= 0) return;

            if (m.Government == (int)GovernmentType42.Monarchy)
            {
                var heir = FindHeir42(rt, dead, out string relation);
                if (heir != null)
                {
                    InstallRuler42(rt, heir, day, true, m.DynastyName);
                    Notifications.Post("«" + s.Name + "»: після смерті " + dead.FullName + " корону успадкував(ла) " +
                        relation + " — " + MonarchyNames42.RulerTitle(m.Government, heir.Gender == Gender.Female) +
                        " " + heir.FullName + " (" + m.DynastyName + ")!", s.Center);
                    AddHistory(heir, day, "успадкував(ла) корону «" + s.Name + "» (" + m.DynastyName + ")");
                    return;
                }
                // No legal heir: throne struggle / noble election
                m.Stability = Mathf.Max(15f, m.Stability - 15f);
                var next = HandleVacantThrone42(rt, day, dead, "боротьба за престол");
                if (next != null)
                {
                    Notifications.Post("«" + s.Name + "»: прямих спадкоємців не знайдено — після боротьби за престол новим правителем став(ла) " +
                        next.FullName + " (" + m.DynastyName + ")", s.Center);
                }
            }
            else
            {
                var next = HandleVacantThrone42(rt, day, dead, "смерть керівника");
                if (next != null)
                {
                    Notifications.Post("«" + s.Name + "» (" + MonarchyNames42.Government(m.Government) + "): новим лідером став(ла) " +
                        MonarchyNames42.RulerTitle(m.Government, next.Gender == Gender.Female) + " " + next.FullName, s.Center);
                }
            }
        }

        /// <summary>Public helper for UI: finds the current heir of the settlement's ruler.</summary>
        public VillagerData GetHeir42(SettlementData s, out string relation)
        {
            relation = "немає";
            if (s == null) return null;
            var rt = GetRuntime(s.Id);
            if (rt == null) return null;
            var m = EnsureMonarchy42(s);
            if (m.Government != (int)GovernmentType42.Monarchy)
            {
                relation = m.Government == (int)GovernmentType42.Republic ? "обирається голосуванням" :
                           m.Government == (int)GovernmentType42.Theocracy ? "обирається духовенством" :
                           m.Government == (int)GovernmentType42.Oligarchy ? "рада впливових родин" : "визначається силою";
                return null;
            }
            var ruler = GetValidRuler42(rt, m);
            if (ruler == null) return null;
            return FindHeir42(rt, ruler, out relation);
        }

        VillagerData GetValidRuler42(SettlementRuntime rt, MonarchyState42 m)
        {
            if (m == null || m.RulerId < 0) return null;
            var v = GetVillager(m.RulerId);
            if (v == null || !v.Alive || v.SettlementId != rt.Data.Id || v.IsCaptive) return null;
            return v;
        }

        /// <summary>
        /// Hereditary succession rules:
        /// 1. Eldest living son in the kingdom (primogeniture).
        /// 2. Eldest living daughter if no sons.
        /// 3. Nearest living sibling (shared parent).
        /// 4. Eldest living grandchild.
        /// 5. Eldest living member of the same dynasty / family name.
        /// </summary>
        VillagerData FindHeir42(SettlementRuntime rt, VillagerData monarch, out string relation)
        {
            relation = "немає";
            if (rt == null || monarch == null) return null;
            int sid = rt.Data.Id;
            string dyn = !string.IsNullOrEmpty(monarch.Dynasty42) ? monarch.Dynasty42 : ("Дім " + monarch.FamilyName);

            VillagerData bestSon = null, bestDaughter = null, bestSibling = null, bestGrandchild = null, bestKin = null;

            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive || v.Id == monarch.Id || v.SettlementId != sid || v.IsCaptive) continue;
                if (v.RoyalTitle42 == (int)RoyalStatus42.Imprisoned || v.RoyalTitle42 == (int)RoyalStatus42.Exiled) continue;

                bool isChild = v.FatherId == monarch.Id || v.MotherId == monarch.Id;
                if (isChild)
                {
                    if (v.Gender == Gender.Male)
                    {
                        if (bestSon == null || v.AgeYears > bestSon.AgeYears) bestSon = v;
                    }
                    else
                    {
                        if (bestDaughter == null || v.AgeYears > bestDaughter.AgeYears) bestDaughter = v;
                    }
                    continue;
                }

                bool isSibling = (monarch.FatherId >= 0 && v.FatherId == monarch.FatherId) ||
                                 (monarch.MotherId >= 0 && v.MotherId == monarch.MotherId);
                if (isSibling)
                {
                    if (bestSibling == null || v.AgeYears > bestSibling.AgeYears) bestSibling = v;
                    continue;
                }

                // Grandchild check
                bool isGrand = false;
                if (monarch.ChildrenIds != null)
                {
                    for (int c = 0; c < monarch.ChildrenIds.Count; c++)
                    {
                        int cid = monarch.ChildrenIds[c];
                        if (v.FatherId == cid || v.MotherId == cid) { isGrand = true; break; }
                    }
                }
                if (isGrand)
                {
                    if (bestGrandchild == null || v.AgeYears > bestGrandchild.AgeYears) bestGrandchild = v;
                    continue;
                }

                bool sameDynasty = (!string.IsNullOrEmpty(v.Dynasty42) && v.Dynasty42 == dyn) ||
                                   (!string.IsNullOrEmpty(monarch.FamilyName) && v.FamilyName == monarch.FamilyName);
                if (sameDynasty)
                {
                    if (bestKin == null || v.AgeYears > bestKin.AgeYears) bestKin = v;
                }
            }

            if (bestSon != null) { relation = "старший син"; return bestSon; }
            if (bestDaughter != null) { relation = "старша донька"; return bestDaughter; }
            if (bestSibling != null) { relation = bestSibling.Gender == Gender.Female ? "сестра" : "брат"; return bestSibling; }
            if (bestGrandchild != null) { relation = bestGrandchild.Gender == Gender.Female ? "онука" : "онук"; return bestGrandchild; }
            if (bestKin != null) { relation = "родич династії"; return bestKin; }
            return null;
        }

        VillagerData HandleVacantThrone42(SettlementRuntime rt, int day, VillagerData exclude, string reason)
        {
            var s = rt.Data;
            var m = EnsureMonarchy42(s);
            var candidate = PickPoliticalCandidate42(rt, (GovernmentType42)m.Government, exclude);
            if (candidate == null)
            {
                m.RulerId = -1;
                s.LeaderId = -1;
                return null;
            }
            InstallRuler42(rt, candidate, day, false, null);
            return candidate;
        }

        VillagerData PickPoliticalCandidate42(SettlementRuntime rt, GovernmentType42 gov, VillagerData exclude)
        {
            VillagerData best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive || v == exclude || v.IsCaptive || v.Traits == null) continue;
                var st = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
                if (st != LifeStage.Adult && st != LifeStage.Elder) continue;
                if (v.RoyalTitle42 == (int)RoyalStatus42.Imprisoned) continue;

                float score = 0f;
                switch (gov)
                {
                    case GovernmentType42.Republic:
                        score = v.Traits.Intelligence * 35f + v.Traits.Friendliness * 25f + v.Traits.Sociability * 20f - v.Misdeeds * 10f;
                        break;
                    case GovernmentType42.Dictatorship:
                        score = v.Traits.Bravery * 35f + v.Traits.Aggression * 30f + v.Victories * 8f;
                        break;
                    case GovernmentType42.Oligarchy:
                        score = (v.ChildrenIds != null ? v.ChildrenIds.Count * 8f : 0f) + v.Traits.Intelligence * 20f + v.Traits.Diligence * 25f;
                        break;
                    case GovernmentType42.Theocracy:
                        score = v.Traits.Intelligence * 30f + v.Traits.Friendliness * 30f + v.GoodDeeds * 4f - v.Misdeeds * 15f;
                        break;
                    default: // Monarchy
                        score = v.Traits.Intelligence * 25f + v.Traits.Bravery * 22f + v.Traits.Sociability * 15f + v.Victories * 5f - v.Misdeeds * 6f;
                        break;
                }
                score += (float)_rng.NextDouble() * 6f;
                if (score > bestScore) { bestScore = score; best = v; }
            }
            // Fallback to teens if no adults alive
            if (best == null)
            {
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v != null && v.Alive && v != exclude && !v.IsCaptive)
                        if (best == null || v.AgeYears > best.AgeYears) best = v;
                }
            }
            return best;
        }

        void InstallRuler42(SettlementRuntime rt, VillagerData ruler, int day, bool keepDynasty, string dynastyOverride)
        {
            var s = rt.Data;
            var m = EnsureMonarchy42(s);

            string oldDynasty = m.DynastyName;
            m.Initialized = true;
            m.RulerId = ruler.Id;
            s.LeaderId = ruler.Id;
            s.LeaderSinceDay = day;
            m.ReignStartDay = day;
            m.RuleStyle = (int)ComputeRuleStyle42(rt, ruler);

            if (keepDynasty && !string.IsNullOrEmpty(dynastyOverride))
                m.DynastyName = dynastyOverride;
            else if (!string.IsNullOrEmpty(ruler.Dynasty42))
                m.DynastyName = ruler.Dynasty42;
            else
                m.DynastyName = "Дім " + (string.IsNullOrEmpty(ruler.FamilyName) ? ruler.FirstName : ruler.FamilyName);

            ruler.Dynasty42 = m.DynastyName;
            ruler.DeposedFromSettlement42 = -1;

            // Snapshot metrics for honest achievement evaluation
            m.StartPopulation = rt.Population;
            m.StartTechCount = s.Techs != null ? s.Techs.Count : 0;
            m.StartBattlesWon = s.BattlesWon;
            m.Achievements = 0;
            m.StatueErected = false;

            SyncRoyalTitles42(rt, ruler);

            // Move new ruler & family into the Castle if one exists
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b != null && b.Type == BuildingType.Castle && b.Usable && !b.Burned)
                {
                    MoveRulingFamilyToCastle41(rt, b, false);
                    break;
                }
            }

            // Historical memory: new dynasty or new regime decides what to do with predecessors' statues
            if (!string.IsNullOrEmpty(oldDynasty) && oldDynasty != m.DynastyName)
                HandlePredecessorStatues42(rt, ruler, day);
        }

        public static bool HasUsableCastle42(SettlementData s)
        {
            if (s == null || s.Buildings == null) return false;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b != null && b.Type == BuildingType.Castle && b.Usable && !b.Burned) return true;
            }
            return false;
        }

        /// <summary>Strictly enforces: at most ONE official Monarch per settlement, ONLY when a usable Castle exists.</summary>
        void SyncRoyalTitles42(SettlementRuntime rt, VillagerData ruler)
        {
            var s = rt.Data;
            var m = EnsureMonarchy42(s);
            bool isMonarchy = m.Government == (int)GovernmentType42.Monarchy && HasUsableCastle42(s);
            var heir = isMonarchy ? FindHeir42(rt, ruler, out _) : null;

            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive) continue;

                // Preserve deposed/exiled/imprisoned statuses for non-rulers
                if (v.Id != ruler.Id &&
                    (v.RoyalTitle42 == (int)RoyalStatus42.Deposed ||
                     v.RoyalTitle42 == (int)RoyalStatus42.Exiled ||
                     v.RoyalTitle42 == (int)RoyalStatus42.Imprisoned))
                    continue;

                if (v.Id == ruler.Id)
                {
                    v.RoyalTitle42 = isMonarchy ? (int)RoyalStatus42.Monarch : (int)RoyalStatus42.None;
                    if (isMonarchy && string.IsNullOrEmpty(v.Dynasty42)) v.Dynasty42 = m.DynastyName;
                }
                else if (isMonarchy && ruler.SpouseId == v.Id)
                {
                    v.RoyalTitle42 = (int)RoyalStatus42.Consort;
                    if (string.IsNullOrEmpty(v.Dynasty42)) v.Dynasty42 = m.DynastyName;
                }
                else if (isMonarchy && heir != null && v.Id == heir.Id)
                {
                    v.RoyalTitle42 = (int)RoyalStatus42.Heir;
                    if (string.IsNullOrEmpty(v.Dynasty42)) v.Dynasty42 = m.DynastyName;
                }
                else if (isMonarchy && (v.FatherId == ruler.Id || v.MotherId == ruler.Id || v.Id == ruler.FatherId || v.Id == ruler.MotherId))
                {
                    v.RoyalTitle42 = (int)RoyalStatus42.RoyalFamily;
                    if (string.IsNullOrEmpty(v.Dynasty42)) v.Dynasty42 = m.DynastyName;
                }
                else
                {
                    if (v.RoyalTitle42 == (int)RoyalStatus42.Monarch ||
                        v.RoyalTitle42 == (int)RoyalStatus42.Consort ||
                        v.RoyalTitle42 == (int)RoyalStatus42.Heir ||
                        v.RoyalTitle42 == (int)RoyalStatus42.RoyalFamily)
                        v.RoyalTitle42 = (int)RoyalStatus42.None;
                }
            }
        }

        void RecordRulerEnd42(MonarchyState42 m, VillagerData ruler, int day, string endReason)
        {
            if (m == null || ruler == null) return;
            m.History.Add(new RulerHistoryEntry42
            {
                VillagerId = ruler.Id,
                Name = ruler.FullName,
                Dynasty = !string.IsNullOrEmpty(m.DynastyName) ? m.DynastyName : ("Дім " + ruler.FamilyName),
                Government = m.Government,
                RuleStyle = m.RuleStyle,
                StartDay = m.ReignStartDay,
                EndDay = day,
                EndReason = endReason,
                Achievements = m.Achievements,
                HadStatue = m.StatueErected
            });
            if (m.History.Count > 30) m.History.RemoveAt(0);
        }

        // ---------- Rule Style & Autonomous Decisions ----------

        RuleStyle42 ComputeRuleStyle42(SettlementRuntime rt, VillagerData r)
        {
            var s = rt.Data;
            var tr = r.Traits;
            if (tr == null) return RuleStyle42.Just;

            bool hasShrine = false;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i] != null && s.Buildings[i].Type == BuildingType.Shrine && s.Buildings[i].Usable) { hasShrine = true; break; }

            float tyrant = tr.Aggression * 1.15f + (1f - tr.Friendliness) * 0.95f + r.Misdeeds * 0.12f + (s.Monarchy42.Government == (int)GovernmentType42.Dictatorship ? 0.35f : 0f);
            float warrior = tr.Bravery * 1.1f + tr.Aggression * 0.8f + r.Victories * 0.15f + (AtWarAny(s) ? 0.35f : 0f);
            float just = tr.Friendliness * 1.0f + tr.Intelligence * 0.85f + r.GoodDeeds * 0.08f - r.Misdeeds * 0.15f;
            float peacemaker = tr.Friendliness * 1.25f + (1f - tr.Aggression) * 0.85f + (s.WarWeariness > 40f ? 0.3f : 0f);
            float merchant = tr.Diligence * 1.05f + tr.Sociability * 0.8f + (ContactCount(s) > 0 ? 0.25f : 0f);
            float religious = tr.Intelligence * 0.8f + tr.Friendliness * 0.7f + (hasShrine ? 0.45f : 0f) + (s.Monarchy42.Government == (int)GovernmentType42.Theocracy ? 0.8f : 0f);
            float spendthrift = (1f - tr.Diligence) * 0.95f + tr.Sociability * 0.85f + (s.Stock.Money > 400f ? 0.35f : 0f);

            RuleStyle42 best = RuleStyle42.Just;
            float bestV = just;
            if (tyrant > bestV) { bestV = tyrant; best = RuleStyle42.Tyrant; }
            if (warrior > bestV) { bestV = warrior; best = RuleStyle42.Warrior; }
            if (peacemaker > bestV) { bestV = peacemaker; best = RuleStyle42.Peacemaker; }
            if (merchant > bestV) { bestV = merchant; best = RuleStyle42.Merchant; }
            if (religious > bestV) { bestV = religious; best = RuleStyle42.Religious; }
            if (spendthrift > bestV) { bestV = spendthrift; best = RuleStyle42.Spendthrift; }
            return best;
        }

        void ApplyRulerDecisions42(SettlementRuntime rt, VillagerData ruler, int day)
        {
            var s = rt.Data;
            var m = s.Monarchy42;
            var style = (RuleStyle42)m.RuleStyle;
            int pop = Mathf.Max(1, rt.Population);

            // 1. Tax rate & laws driven by ruling style and treasury state
            float targetTax;
            switch (style)
            {
                case RuleStyle42.Tyrant:
                    targetTax = s.Stock.Money < 200f ? 0.36f : 0.28f;
                    s.GodLaw = 2; // harsh laws
                    break;
                case RuleStyle42.Spendthrift:
                    targetTax = s.Stock.Money < 150f ? 0.30f : 0.18f;
                    if (s.Stock.Money > 80f && s.FestivalMinutesLeft <= 0f && day % 14 == 0)
                    {
                        s.Stock.Money = Mathf.Max(0f, s.Stock.Money - 60f);
                        s.FestivalMinutesLeft = 180f;
                        Notifications.Post("«" + s.Name + "»: " + ruler.FullName + " влаштовує розкішний королівський бенкет коштом скарбниці", s.Center);
                    }
                    break;
                case RuleStyle42.Warrior:
                    targetTax = AtWarAny(s) ? 0.22f : 0.15f;
                    if (s.Policy != (int)CivPolicy.War && s.Policy != (int)CivPolicy.Defense) s.Policy = (int)CivPolicy.Defense;
                    break;
                case RuleStyle42.Merchant:
                    targetTax = 0.09f;
                    s.Stock.Money += pop * 0.4f; // merchant trade efficiency bonus
                    break;
                case RuleStyle42.Peacemaker:
                    targetTax = 0.10f;
                    s.GodLaw = 0; // mild laws
                    s.WarWeariness = Mathf.Max(0f, s.WarWeariness - 3f);
                    break;
                case RuleStyle42.Religious:
                    targetTax = 0.11f;
                    s.Morale = Mathf.Min(100f, s.Morale + 1.5f);
                    break;
                default: // Just
                    targetTax = 0.10f;
                    s.GodLaw = 1;
                    break;
            }
            m.TaxRate = Mathf.Lerp(m.TaxRate, targetTax, 0.35f);

            // Collect daily taxes into settlement treasury
            float taxIncome = pop * m.TaxRate * 3.5f;
            s.Stock.Money += taxIncome;

            // High taxes weigh on citizen happiness
            if (m.TaxRate > 0.20f)
            {
                float penalty = (m.TaxRate - 0.20f) * 18f;
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v != null && v.Alive && v.Id != ruler.Id)
                        v.Happiness = Mathf.Max(0f, v.Happiness - penalty);
                }
            }
            else if (style == RuleStyle42.Just && rt.Stock.Food / pop >= 3f)
            {
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v != null && v.Alive) v.Happiness = Mathf.Min(100f, v.Happiness + 1.2f);
                }
            }

            // Ruler-initiated diplomatic & civic actions every ~8 days
            if ((day + s.Id) % 8 == 0 && pop >= 8)
            {
                if (style == RuleStyle42.Peacemaker && s.Contacts.Count > 0)
                {
                    for (int k = 0; k < s.Contacts.Count; k++)
                        if (k < s.ContactRelations.Count && s.ContactRelations[k] < 60f)
                            s.ContactRelations[k] = Mathf.Min(100f, s.ContactRelations[k] + 5f);
                }
                else if (style == RuleStyle42.Religious && s.Stock.Wood >= 20f && BuildingCatalog.Unlocked(BuildingType.Shrine, s))
                {
                    bool hasShrine = false;
                    for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i] != null && s.Buildings[i].Type == BuildingType.Shrine) { hasShrine = true; break; }
                    if (!hasShrine)
                    {
                        var spot = FindBuildingSpot(rt, BuildingType.Shrine);
                        if (spot.HasValue) PlaceBuilding(rt, BuildingType.Shrine, spot.Value, false);
                    }
                }
                else if (style == RuleStyle42.Warrior && s.Stock.Wood >= 18f && BuildingCatalog.Unlocked(BuildingType.Watchtower, s))
                {
                    int towers = 0;
                    for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i] != null && s.Buildings[i].Type == BuildingType.Watchtower) towers++;
                    if (towers < 2)
                    {
                        var spot = FindBuildingSpot(rt, BuildingType.Watchtower);
                        if (spot.HasValue) PlaceBuilding(rt, BuildingType.Watchtower, spot.Value, false);
                    }
                }
            }
        }

        // ---------- Realm Metrics & Royal Statues ----------

        void UpdateRealmMetrics42(SettlementRuntime rt, VillagerData ruler, int day)
        {
            var s = rt.Data;
            var m = s.Monarchy42;
            int pop = Mathf.Max(1, rt.Population);
            float foodPer = rt.Stock.Food / pop;

            float avgHappy = 0f;
            for (int i = 0; i < rt.Residents.Count; i++) avgHappy += rt.Residents[i].Happiness;
            avgHappy /= pop;

            var style = (RuleStyle42)m.RuleStyle;
            float popDelta = 0f;
            if (avgHappy > 60f) popDelta += 1.5f;
            else if (avgHappy < 40f) popDelta -= 2.5f;

            if (foodPer < 2.2f) popDelta -= 3.5f;
            else if (foodPer > 5f) popDelta += 1.0f;

            if (m.TaxRate > 0.22f) popDelta -= (m.TaxRate - 0.18f) * 28f;
            if (style == RuleStyle42.Tyrant) popDelta -= 2.2f;
            if (style == RuleStyle42.Spendthrift && s.Stock.Money < 100f) popDelta -= 1.8f;
            if (style == RuleStyle42.Just || style == RuleStyle42.Peacemaker) popDelta += 1.2f;
            if (s.WarWeariness > 50f) popDelta -= 2.0f;

            m.Popularity = Mathf.Clamp(m.Popularity + popDelta, 0f, 100f);

            // Stability tracks popularity, morale, and peace
            float targetStab = Mathf.Clamp(m.Popularity * 0.55f + s.Morale * 0.35f + (AtWarAny(s) ? -10f : 10f), 5f, 100f);
            m.Stability = Mathf.Lerp(m.Stability, targetStab, 0.18f);

            // Grievance-driven Unrest (NOT random: strictly accumulated from real problems)
            float unrestDelta = 0f;
            if (m.TaxRate > 0.22f) unrestDelta += (m.TaxRate - 0.20f) * 32f;   // excessive taxes
            if (foodPer < 2.0f) unrestDelta += 4.5f;                            // famine
            if (avgHappy < 42f) unrestDelta += (42f - avgHappy) * 0.16f;        // poverty / misery
            if (style == RuleStyle42.Tyrant) unrestDelta += 2.6f;               // royal cruelty
            if (s.GodLaw == 2) unrestDelta += 1.2f;                             // harsh laws
            if (s.WarWeariness > 45f) unrestDelta += (s.WarWeariness - 45f) * 0.08f; // war defeats / exhaustion
            if (style == RuleStyle42.Spendthrift && s.Stock.Money < 120f) unrestDelta += 1.8f; // royal extravagance

            // Cooling factors when the realm is well-governed
            if (foodPer >= 4f && avgHappy >= 58f && m.TaxRate <= 0.16f) unrestDelta -= 3.2f;
            if (style == RuleStyle42.Just) unrestDelta -= 1.5f;
            if (s.IsFestival) unrestDelta -= 2.0f;

            m.Unrest = Mathf.Clamp(m.Unrest + unrestDelta, 0f, 100f);
        }

        void EvaluateRoyalStatue42(SettlementRuntime rt, VillagerData ruler, int day)
        {
            var s = rt.Data;
            var m = s.Monarchy42;
            int reignDays = Mathf.Max(0, day - m.ReignStartDay);

            int wonDelta = Mathf.Max(0, s.BattlesWon - m.StartBattlesWon);
            int techDelta = Mathf.Max(0, (s.Techs != null ? s.Techs.Count : 0) - m.StartTechCount);
            int popDelta = Mathf.Max(0, rt.Population - m.StartPopulation);

            int score = wonDelta * 3 + techDelta / 2 + popDelta / 6 + (s.Stock.Money >= 600f ? 2 : 0) +
                        (reignDays >= 60 && m.Popularity >= 60f ? 2 : 0) +
                        (reignDays >= 140 && m.Popularity >= 65f ? 3 : 0);
            m.Achievements = score;

            if (m.StatueErected || score < 5 || reignDays < 15) return;

            int kind;
            string deed;
            if (wonDelta >= 2)
            {
                kind = 7; // Conqueror with sword & crown
                deed = "уславився перемогами у війнах (" + wonDelta + ") і захистом кордонів";
            }
            else if (techDelta >= 4)
            {
                kind = 8; // Reformer / Scholar with scroll & crown
                deed = "привів державу до наукового й культурного розквіту (+" + techDelta + " технологій)";
            }
            else if (popDelta >= 10 || s.Stock.Money >= 600f)
            {
                kind = 8; // Builder / Economic prosperity
                deed = "збудував могутню економіку та примножив населення «" + s.Name + "»";
            }
            else if ((RuleStyle42)m.RuleStyle == RuleStyle42.Peacemaker || (RuleStyle42)m.RuleStyle == RuleStyle42.Just)
            {
                kind = 10; // Wise Peacemaker with staff & crown
                deed = "мудро й справедливо правив «" + s.Name + "» протягом " + reignDays + " днів";
            }
            else
            {
                kind = 9; // Defender / Savior
                deed = "зберіг і зміцнив державу в складні часи";
            }

            var rec = ErectStatue(rt, ruler, kind, MonarchyNames42.RulerTitle(m.Government, ruler.Gender == Gender.Female) + " " + ruler.FullName + " — " + deed);
            if (rec != null)
            {
                m.StatueErected = true;
                AddHistory(ruler, day, "удостоївся(лася) королівської статуї на площі");
                Notifications.Post("«" + s.Name + "»: за видатні заслуги встановлено пам'ятник правителю " + ruler.FullName + "!", rec.Position);
            }
        }

        /// <summary>Historical memory: a new dynasty or post-revolution regime may keep, relocate, or demolish predecessors' statues.</summary>
        void HandlePredecessorStatues42(SettlementRuntime rt, VillagerData newRuler, int day)
        {
            var s = rt.Data;
            EnsureStage27(s);
            if (s.Statues == null || s.Statues.Count == 0) return;

            var style = (RuleStyle42)s.Monarchy42.RuleStyle;
            for (int i = s.Statues.Count - 1; i >= 0; i--)
            {
                var st = s.Statues[i];
                if (st == null || st.VillagerId == newRuler.Id || st.Kind < 7 || st.Kind > 10) continue;

                // Tyrants or revolutionaries tear down hated predecessors' monuments
                if (style == RuleStyle42.Tyrant || day - s.Monarchy42.LastRevolutionDay <= 2)
                {
                    if (_statueViews.TryGetValue(st, out var view))
                    {
                        if (view != null) Destroy(view.gameObject);
                        _statueViews.Remove(st);
                    }
                    s.Statues.RemoveAt(i);
                    Notifications.Post("«" + s.Name + "»: нова влада знесла пам'ятник колишньому правителю " + st.Name, s.Center);
                    break;
                }
                // Merchants / Reformers may relocate an old statue to another spot
                if ((style == RuleStyle42.Merchant || style == RuleStyle42.Spendthrift) && _rng.NextDouble() < 0.35)
                {
                    var spot = FindBuildingSpot(rt, BuildingType.Well);
                    if (spot.HasValue)
                    {
                        st.Position = spot.Value;
                        if (_statueViews.TryGetValue(st, out var view) && view != null)
                        {
                            Destroy(view.gameObject);
                            _statueViews.Remove(st);
                        }
                        SpawnStatueView(st);
                        Notifications.Post("«" + s.Name + "»: статую колишнього правителя " + st.Name + " перенесено на нове місце", st.Position);
                        break;
                    }
                }
            }
        }

        // ---------- Revolutions, Royal Family Fate & Restoration ----------

        void TickRevolution42(SettlementRuntime rt, VillagerData ruler, int day)
        {
            var s = rt.Data;
            var m = s.Monarchy42;
            if (rt.Population < 6) { m.RevStage = (int)RevolutionStage42.None; m.RebelLeaderId = -1; return; }

            // Check if an exiled/deposed dynasty heir can return to spark a restoration uprising
            CheckDynastyRestoration42(rt, day);

            var stage = (RevolutionStage42)m.RevStage;
            m.RevStageDays++;

            if (stage == RevolutionStage42.None)
            {
                if (m.Unrest >= 32f && day - m.LastRevolutionDay >= 10)
                {
                    m.RevStage = (int)RevolutionStage42.Discontent;
                    m.RevStageDays = 0;
                    Notifications.Post("«" + s.Name + "»: серед мешканців зростає невдоволення правлінням " + ruler.FullName + "!", s.Center);
                }
                return;
            }

            // De-escalation if grievances are resolved before civil war
            if (stage != RevolutionStage42.CivilWar && m.Unrest < 20f)
            {
                m.RevStage = (int)RevolutionStage42.None;
                m.RebelLeaderId = -1;
                m.RevStageDays = 0;
                Notifications.Post("«" + s.Name + "»: напруга в державі спала — народ заспокоївся.", s.Center);
                return;
            }

            if (stage == RevolutionStage42.Discontent && m.Unrest >= 55f)
            {
                m.RevStage = (int)RevolutionStage42.Protests;
                m.RevStageDays = 0;
                s.Morale = Mathf.Max(10f, s.Morale - 10f);
                Notifications.Post("«" + s.Name + "»: спалахнули протести проти " + ruler.FullName + "! Люди вимагають змін.", s.Center);
                return;
            }

            if (stage == RevolutionStage42.Protests && m.Unrest >= 75f)
            {
                var rebel = PickRebelLeader42(rt, ruler);
                if (rebel != null)
                {
                    m.RevStage = (int)RevolutionStage42.Uprising;
                    m.RebelLeaderId = rebel.Id;
                    m.RevStageDays = 0;
                    Notifications.Post("«" + s.Name + "»: формується повстання! Невдоволених очолив(ла) " + rebel.FullName + ".", s.Center);
                    AddHistory(rebel, day, "очолив(ла) повстання проти " + ruler.FullName);
                }
                return;
            }

            if (stage == RevolutionStage42.Uprising && (m.Unrest >= 88f || m.RevStageDays >= 3))
            {
                m.RevStage = (int)RevolutionStage42.CivilWar;
                m.RevStageDays = 0;
                // Compute real strengths: rebels vs loyalists (with crafted armor & morale)
                int angry = 0, loyal = 0;
                for (int i = 0; i < rt.Residents.Count; i++)
                {
                    var v = rt.Residents[i];
                    if (v == null || !v.Alive || v.IsCaptive) continue;
                    if (v.Id == ruler.Id || v.SpouseId == ruler.Id || v.Happiness > 62f) loyal++;
                    else if (v.Happiness < 52f || v.Id == m.RebelLeaderId) angry++;
                }
                float armorBonus = 1f + Mathf.Min(0.6f, s.Armor41 * 0.04f);
                m.RebelStrength = Mathf.Max(2f, angry * (0.8f + m.Unrest * 0.008f));
                m.LoyalistStrength = Mathf.Max(2f, (loyal + 2f) * armorBonus * (0.6f + m.Stability * 0.006f));
                Notifications.Post("«" + s.Name + "»: почалося збройне протистояння! Повстанці штурмують владу " + ruler.FullName + "!", s.Center);
                return;
            }

            if (stage == RevolutionStage42.CivilWar && m.RevStageDays >= 2)
            {
                ResolveRevolutionBattle42(rt, ruler, day);
            }
        }

        VillagerData PickRebelLeader42(SettlementRuntime rt, VillagerData ruler)
        {
            VillagerData best = null;
            float bestScore = float.MinValue;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive || v.Id == ruler.Id || v.SpouseId == ruler.Id || v.IsCaptive || v.Traits == null) continue;
                var st = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
                if (st != LifeStage.Adult && st != LifeStage.Elder) continue;
                float score = v.Traits.Bravery * 30f + v.Traits.Intelligence * 20f + (100f - v.Happiness) * 0.5f + v.Victories * 5f;
                if (score > bestScore) { bestScore = score; best = v; }
            }
            return best;
        }

        void ResolveRevolutionBattle42(SettlementRuntime rt, VillagerData ruler, int day)
        {
            var s = rt.Data;
            var m = s.Monarchy42;
            m.LastRevolutionDay = day;
            var rebel = GetVillager(m.RebelLeaderId);
            if (rebel == null || !rebel.Alive || rebel.SettlementId != s.Id)
                rebel = PickRebelLeader42(rt, ruler);

            bool rebelsWin = m.RebelStrength >= m.LoyalistStrength * (0.92f + (float)_rng.NextDouble() * 0.18f);

            if (!rebelsWin)
            {
                // Loyalists crushed the uprising
                m.RevStage = (int)RevolutionStage42.None;
                m.Unrest = Mathf.Max(15f, m.Unrest - 42f);
                m.Stability = Mathf.Clamp(m.Stability + 12f, 0f, 100f);
                if (rebel != null)
                {
                    rebel.RoyalTitle42 = (int)RoyalStatus42.Imprisoned;
                    AddHistory(rebel, day, "ув'язнений(а) після поразки повстання");
                }
                m.RebelLeaderId = -1;
                Notifications.Post("«" + s.Name + "»: королівська гвардія придушила повстання! " + ruler.FullName + " утримав(ла) владу.", s.Center);
                return;
            }

            // REBELS WIN: Overthrow monarch, decide fate of king & royal family, choose new government!
            string oldDynasty = m.DynastyName;
            m.ExiledDynastyName = oldDynasty;
            m.DeposedAtDay = day;

            var fate = DecideDeposedFate42(rt, ruler, rebel, m);
            RecordRulerEnd42(m, ruler, day, fate);

            // Handle royal family fate (exile, prison, execution, or commoners) — NEVER delete the dynasty!
            ApplyRoyalFamilyFate42(rt, ruler, rebel, fate, day);

            // Choose new government type based on rebel leader's character & realm
            GovernmentType42 newGov = ChoosePostRevolutionGovernment42(rt, rebel, m);
            m.Government = (int)newGov;
            m.RevStage = (int)RevolutionStage42.None;
            m.RebelLeaderId = -1;
            m.RevStageDays = 0;
            m.Unrest = 18f;
            m.Popularity = 68f;
            m.Stability = 52f;
            m.TaxRate = 0.11f;

            var newRuler = rebel != null && rebel.Alive && rebel.SettlementId == s.Id
                ? rebel : PickPoliticalCandidate42(rt, newGov, ruler);
            if (newRuler != null)
            {
                bool restoreDynasty = !string.IsNullOrEmpty(newRuler.Dynasty42) && newRuler.Dynasty42 == oldDynasty;
                InstallRuler42(rt, newRuler, day, restoreDynasty, restoreDynasty ? oldDynasty : null);
                AddHistory(newRuler, day, "очолив(ла) «" + s.Name + "» після революції (" + MonarchyNames42.Government((int)newGov) + ")");
                Notifications.Post("РЕВОЛЮЦІЯ в «" + s.Name + "»! " + ruler.FullName + " втратив(ла) владу (" + fate + "). " +
                    "Новий устрій: " + MonarchyNames42.Government((int)newGov) + ", правитель — " + newRuler.FullName + "!", s.Center);
            }
        }

        string DecideDeposedFate42(SettlementRuntime rt, VillagerData ruler, VillagerData rebel, MonarchyState42 m)
        {
            float agg = rebel != null && rebel.Traits != null ? rebel.Traits.Aggression : 0.4f;
            float fr = rebel != null && rebel.Traits != null ? rebel.Traits.Friendliness : 0.5f;
            bool wasTyrant = m.RuleStyle == (int)RuleStyle42.Tyrant;

            if (wasTyrant && agg > 0.68f && m.Unrest >= 88f) return "страта після революції";
            if (fr > 0.62f) return "добровільне зречення престолу";
            if (agg > 0.52f) return "ув'язнення";
            return "вигнання з держави";
        }

        void ApplyRoyalFamilyFate42(SettlementRuntime rt, VillagerData ruler, VillagerData rebel, string fate, int day)
        {
            var s = rt.Data;
            var m = s.Monarchy42;
            string dyn = !string.IsNullOrEmpty(m.DynastyName) ? m.DynastyName : ("Дім " + ruler.FamilyName);

            // Collect royal family members (ruler, spouse, children)
            var family = new List<VillagerData> { ruler };
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var v = rt.Residents[i];
                if (v == null || !v.Alive || v.Id == ruler.Id) continue;
                if (v.Id == ruler.SpouseId || v.FatherId == ruler.Id || v.MotherId == ruler.Id)
                    family.Add(v);
            }

            // Pick a refuge settlement for exile/flight if another living settlement exists
            SettlementRuntime refuge = null;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var o = _runtimes[i];
                if (o != null && o.Data.Id != s.Id && !o.Data.Erased && o.Population > 0) { refuge = o; break; }
            }

            // Remember an heir claimant so the deposed dynasty can attempt restoration years later
            for (int i = 0; i < family.Count; i++)
            {
                var f = family[i];
                f.Dynasty42 = dyn;
                f.DeposedFromSettlement42 = s.Id;
                f.DeposedDay42 = day;
                if (f.Id != ruler.Id && (f.FatherId == ruler.Id || f.MotherId == ruler.Id))
                    m.ClaimantId = f.Id;
            }

            if (fate.Contains("страта"))
            {
                ruler.RoyalTitle42 = (int)RoyalStatus42.Executed;
                AddHistory(ruler, day, "страчений(а) повстанцями після революції в «" + s.Name + "»");
                _pendingDeaths.Add(new KeyValuePair<VillagerData, string>(ruler, "страти після революції"));
                // Remaining family flees to refuge or becomes commoners/exiles
                for (int i = 1; i < family.Count; i++)
                    ExileOrDemoteMember42(rt, refuge, family[i], day);
            }
            else if (fate.Contains("вигнання"))
            {
                for (int i = 0; i < family.Count; i++)
                    ExileOrDemoteMember42(rt, refuge, family[i], day);
            }
            else if (fate.Contains("ув'язнення"))
            {
                ruler.RoyalTitle42 = (int)RoyalStatus42.Imprisoned;
                AddHistory(ruler, day, "ув'язнений(а) після революції в «" + s.Name + "»");
                for (int i = 1; i < family.Count; i++)
                {
                    family[i].RoyalTitle42 = (int)RoyalStatus42.Deposed;
                    AddHistory(family[i], day, "втратив(ла) королівський статус після революції");
                }
            }
            else // abdication — stay as ordinary citizens with dynasty history intact
            {
                ruler.RoyalTitle42 = (int)RoyalStatus42.Deposed;
                AddHistory(ruler, day, "зрікся(лася) престолу «" + s.Name + "»");
                for (int i = 1; i < family.Count; i++)
                {
                    family[i].RoyalTitle42 = (int)RoyalStatus42.None;
                    AddHistory(family[i], day, "став(ла) звичайним мешканцем після зречення монарха");
                }
            }
        }

        void ExileOrDemoteMember42(SettlementRuntime from, SettlementRuntime refuge, VillagerData v, int day)
        {
            v.RoyalTitle42 = (int)RoyalStatus42.Exiled;
            if (refuge != null && refuge != from)
            {
                from.RemoveResident(v);
                v.SettlementId = refuge.Data.Id;
                v.HomeBuildingId = -1;
                v.Position = FindLandNear(refuge.Data.Center, 8f);
                v.PreviousPosition = v.Position;
                v.Destination = v.Position;
                refuge.AddResident(v);
                if (_views.TryGetValue(v.Id, out var vw) && vw != null)
                    vw.transform.SetParent(RootOf30(refuge.Data.Id), false);
                AddHistory(v, day, "вигнаний(а) з «" + from.Data.Name + "», знайшов(ла) притулок у «" + refuge.Data.Name + "»");
            }
            else
            {
                AddHistory(v, day, "позбавлений(а) титулу після революції в «" + from.Data.Name + "»");
            }
        }

        GovernmentType42 ChoosePostRevolutionGovernment42(SettlementRuntime rt, VillagerData rebel, MonarchyState42 m)
        {
            var s = rt.Data;
            var tr = rebel != null ? rebel.Traits : null;
            if (tr == null) return GovernmentType42.Republic;

            bool hasShrine = false;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i] != null && s.Buildings[i].Type == BuildingType.Shrine && s.Buildings[i].Usable) { hasShrine = true; break; }

            if (m.Government != (int)GovernmentType42.Monarchy && tr.Bravery > 0.6f && tr.Sociability > 0.55f)
                return GovernmentType42.Monarchy; // full historical cycle back to Monarchy!
            if (tr.Intelligence >= 0.60f && tr.Friendliness >= 0.52f)
                return GovernmentType42.Republic;
            if (tr.Aggression >= 0.62f && tr.Bravery >= 0.55f)
                return GovernmentType42.Dictatorship;
            if (hasShrine && tr.Friendliness >= 0.55f && tr.Aggression < 0.45f)
                return GovernmentType42.Theocracy;
            if (tr.Diligence >= 0.55f)
                return GovernmentType42.Oligarchy;
            return GovernmentType42.Republic;
        }

        /// <summary>An exiled/deposed royal heir can return years later to lead a restoration uprising when unrest rises.</summary>
        void CheckDynastyRestoration42(SettlementRuntime rt, int day)
        {
            var s = rt.Data;
            var m = s.Monarchy42;
            if (m.ClaimantId < 0 || m.RevStage >= (int)RevolutionStage42.Uprising) return;
            if (m.Unrest < 48f || day - m.DeposedAtDay < SimulationTime.DaysPerYear) return;

            var claimant = GetVillager(m.ClaimantId);
            if (claimant == null || !claimant.Alive || claimant.IsCaptive) { m.ClaimantId = -1; return; }
            var st = SpeciesRegistry.Get(claimant.SpeciesId).StageOf(claimant.AgeYears);
            if (st != LifeStage.Adult && st != LifeStage.Elder) return;

            // Bring exiled claimant back to their homeland to lead the restoration uprising!
            if (claimant.SettlementId != s.Id)
            {
                var oldRt = GetRuntime(claimant.SettlementId);
                if (oldRt != null) oldRt.RemoveResident(claimant);
                claimant.SettlementId = s.Id;
                claimant.HomeBuildingId = -1;
                claimant.Position = FindLandNear(s.Center, 10f);
                claimant.PreviousPosition = claimant.Position;
                claimant.Destination = claimant.Position;
                rt.AddResident(claimant);
                if (_views.TryGetValue(claimant.Id, out var vw) && vw != null)
                    vw.transform.SetParent(RootOf30(s.Id), false);
            }

            m.RevStage = (int)RevolutionStage42.Uprising;
            m.RebelLeaderId = claimant.Id;
            m.RevStageDays = 0;
            m.Unrest = Mathf.Max(m.Unrest, 82f);
            AddHistory(claimant, day, "повернувся(лася) до «" + s.Name + "», щоб повернути трон династії " + m.ExiledDynastyName);
            Notifications.Post("«" + s.Name + "»: нащадок поваленої династії " + claimant.FullName + " (" + m.ExiledDynastyName +
                ") повернувся й очолив повстання за повернення трону!", s.Center);
        }
    }
}
