using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Jobs;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Prisoners of war. When a campaign battle or a raid is won, some beaten and wounded enemies (more when the
    /// winners' chief is not bloodthirsty) are taken prisoner instead of fleeing. A prisoner is moved into the
    /// captors' runtime (MoveVillagerTo) and keeps the id of the home village (HomeSettlementBeforeCapture).
    /// Held (CaptiveMode 0): bound at a stake near the campfire, the brain does nothing, the captors feed and water
    /// him; the captors ask a ransom in coins that the home village may pay (it cares more for kin and good
    /// neighbours); after RansomDays without payment the prisoner goes to forced labour (CaptiveMode 1): works like a
    /// resident but stays unhappy, never gets a house, never marries and may escape. Peace (EndWarPair) frees the
    /// prisoners of both sides; freed people walk home across the land. Prisoners are excluded from courtship,
    /// marriage, affairs and conception everywhere (SocialUtil.CanCourt, Marry, StartAffair, TryConceive...).
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const int CaptiveHeld = 0, CaptiveLabour = 1;
        /// <summary>Days the captors wait for a ransom before the prisoner is put to work.</summary>
        public const int RansomDays = 4;
        const int MaxCaptivesPerBattle = 3;
        /// <summary>CampaignId of a freed prisoner walking home (the brain waits, TickWalkers moves him).</summary>
        const int WalkHomeCampaign = -1000000;
        const float CaptiveWalkSpeed = 0.8f;   // world units per game minute
        const float StakeRing = 1.6f;          // prisoners sit in a ring round the stake

        readonly List<VillagerData> _captives = new List<VillagerData>();
        readonly List<VillagerData> _walkers = new List<VillagerData>();
        readonly List<VillagerData> _captiveScratch = new List<VillagerData>();
        readonly List<VillagerData> _dailyCaptives = new List<VillagerData>();
        readonly Dictionary<int, GameObject> _stakes = new Dictionary<int, GameObject>();
        readonly Dictionary<int, Vector3> _stakePoints = new Dictionary<int, Vector3>();
        bool _captivesDirty = true;

        // ---------------------------------------------------------------- taking prisoners

        bool CanBeCaptured(VillagerData v)
        {
            if (v == null || !v.Alive || v.IsCaptive || v.ReturningHome || v.Possessed || v.Carried || v.Brawling || v.Undertaker) return false;
            if (v.Pregnant || CarriesBaby(v)) return false;   // a pregnant woman or a mother with her baby is let go
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            if (sp.StageOf(v.AgeYears) == LifeStage.Child) return false;   // children are never taken
            return v.Health < 90f;   // beaten and wounded, not killed
        }

        int CaptiveRoom(SettlementRuntime rt)
        {
            int held = 0;
            foreach (var v in rt.Residents) if (v.IsCaptive) held++;
            return Mathf.Max(0, 2 + rt.Population / 6 - held);
        }

        int HowManyCaptives(SettlementRuntime winner, int candidates, float ratio)
        {
            if (winner == null || candidates <= 0) return 0;
            float blood = Mathf.Clamp01(LeaderTrait(winner.Data, TraitAggression));   // a bloodthirsty chief takes few
            float share = 0.12f + 0.4f * (1f - blood);
            float expect = candidates * share * Mathf.Clamp(ratio, 0.8f, 2f) * 0.6f;
            int n = Mathf.FloorToInt(expect + (float)_rng.NextDouble());
            return Mathf.Clamp(n, 0, Mathf.Min(MaxCaptivesPerBattle, CaptiveRoom(winner)));
        }

        /// <summary>After a campaign battle: the worst wounded losers are taken. Defenders taken by a victorious
        /// warband march home with it; beaten attackers stay with the defenders. Returns the text for the battle news.</summary>
        string CampaignCaptives(Warband wb, bool attWins, SettlementRuntime winnerRt, SettlementRuntime loserRt, float ratio)
        {
            if (wb == null || winnerRt == null || loserRt == null) return "";
            var pool = attWins ? wb.Defenders : wb.Members;
            _captiveScratch.Clear();
            foreach (var v in pool) if (v != null && v.SettlementId == loserRt.Data.Id && CanBeCaptured(v)) _captiveScratch.Add(v);
            int n = HowManyCaptives(winnerRt, _captiveScratch.Count, ratio);
            if (n <= 0) { _captiveScratch.Clear(); return ""; }
            _captiveScratch.Sort((a, b) => a.Health.CompareTo(b.Health));   // the worst wounded cannot run away
            string names = "";
            for (int i = 0; i < n && i < _captiveScratch.Count; i++)
            {
                var v = _captiveScratch[i];
                if (attWins)
                {
                    wb.Defenders.Remove(v);
                    v.CampaignId = 0;
                    TakeCaptive(v, loserRt, winnerRt, true);
                    v.CampaignId = wb.Id;   // led home with the warband (PlaceInFormation moves him)
                    v.Action = ActionType.Wander;
                    v.Phase = ActionPhase.Moving;
                    v.HasLookAt = false;
                    if (_views.TryGetValue(v.Id, out var view) && view != null) view.transform.SetParent(transform, true);
                    wb.Members.Add(v);
                }
                else
                {
                    wb.Members.Remove(v);
                    v.CampaignId = 0;
                    TakeCaptive(v, loserRt, winnerRt, true);
                }
                names += (names.Length > 0 ? ", " : "") + v.FirstName;
            }
            _captiveScratch.Clear();
            return names.Length > 0 ? " У полон узято: " + names + "." : "";
        }

        /// <summary>After a quick raid (War.Battle): one or two wounded fighters of the losers are taken.</summary>
        string RaidCaptives(SettlementRuntime winner, SettlementRuntime loser, float ratio)
        {
            if (winner == null || loser == null || winner == loser) return "";
            _captiveScratch.Clear();
            foreach (var v in loser.Residents)
                if (v.CampaignId == 0 && v.Health < 80f && CanBeCaptured(v) && MayFight(v, true, false, false)) _captiveScratch.Add(v);
            int n = Mathf.Min(2, HowManyCaptives(winner, Mathf.Min(_captiveScratch.Count, 4), ratio));
            if (n <= 0) { _captiveScratch.Clear(); return ""; }
            _captiveScratch.Sort((a, b) => a.Health.CompareTo(b.Health));
            var taken = new List<VillagerData>();
            for (int i = 0; i < n && i < _captiveScratch.Count; i++) taken.Add(_captiveScratch[i]);
            _captiveScratch.Clear();
            string names = "";
            foreach (var v in taken)
            {
                TakeCaptive(v, loser, winner, false);
                names += (names.Length > 0 ? ", " : "") + v.FirstName;
            }
            return " Полонені: " + names + ".";
        }

        void TakeCaptive(VillagerData v, SettlementRuntime from, SettlementRuntime captor, bool keepPosition)
        {
            int day = _clock.State.Day;
            int price = RansomPrice(v, from.Data);   // before the chief loses his title
            if (from.Data.LeaderId == v.Id) from.Data.LeaderId = -1;
            if (v.LoverId >= 0)
            {
                var lover = GetVillager(v.LoverId);
                if (lover != null && lover.LoverId == v.Id) lover.LoverId = -1;
                v.LoverId = -1;
            }
            Vector3 at = v.Position;
            v.Task.Active = false;
            v.OrderUntil = 0;
            v.Verdict = 0;
            v.HoldUntil = 0;
            MoveVillagerTo(v, from, captor);
            if (keepPosition) v.Position = v.PreviousPosition = v.Destination = at;
            v.HomeSettlementBeforeCapture = from.Data.Id;
            v.CaptorSettlementId = captor.Data.Id;
            v.CaptiveSinceDay = day;
            v.CaptiveMode = CaptiveHeld;
            v.RansomAsked = price;
            v.ReturningHome = false;
            v.Happiness = Mathf.Min(v.Happiness, 25f);
            AddHistory(v, day, "потрапив(ла) у полон до «" + captor.Data.Name + "»");
            AddGrievance(from.Data, captor.Data, 12f, "полон " + v.FullName);
            if (!_captives.Contains(v)) _captives.Add(v);
        }

        /// <summary>Ransom in coins: by age, health and fame (victories, good deeds); a chief costs much more.</summary>
        public int RansomPrice(VillagerData v) => RansomPrice(v, GetSettlement(v != null ? v.HomeSettlementBeforeCapture : -1));

        int RansomPrice(VillagerData v, SettlementData home)
        {
            if (v == null) return 0;
            var stage = SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears);
            float p = stage == LifeStage.Adult ? 20f : stage == LifeStage.Teen ? 12f : stage == LifeStage.Elder ? 8f : 6f;
            p *= 0.5f + 0.5f * Mathf.Clamp01(v.Health / 100f);
            p += Mathf.Min(v.Victories, 10) * 3f + Mathf.Clamp(v.GoodDeeds, 0, 20) * 0.5f;
            if (home != null && home.LeaderId == v.Id) p *= 2.5f;
            return Mathf.Max(3, Mathf.RoundToInt(p));
        }

        // ---------------------------------------------------------------- freeing

        static void ClearCaptiveState(VillagerData v)
        {
            v.CaptorSettlementId = -1;
            v.CaptiveMode = CaptiveHeld;
            v.RansomAsked = 0;
            v.CaptiveSinceDay = 0;
            v.HomeSettlementBeforeCapture = -1;
        }

        Warband FindWarbandOf(VillagerData v)
        {
            for (int i = 0; i < _warbands.Count; i++) if (_warbands[i].Members.Contains(v)) return _warbands[i];
            return null;
        }

        /// <summary>Frees a prisoner. goHome: he walks back to his village; otherwise he stays among the captors as a
        /// free resident (also when there is no home left to return to).</summary>
        void FreeCaptive(VillagerData v, bool goHome)
        {
            if (v == null || !v.IsCaptive) return;
            var captorRt = GetRuntime(v.SettlementId);
            var homeRt = GetRuntime(v.HomeSettlementBeforeCapture);
            if (homeRt != null && homeRt.Population == 0 && homeRt.Data.AbsorbedBy >= 0) homeRt = GetRuntime(homeRt.Data.AbsorbedBy);
            bool labour = v.CaptiveMode == CaptiveLabour;
            if (v.CampaignId > 0) { var wb = FindWarbandOf(v); if (wb != null) wb.Members.Remove(v); }
            if (v.CampaignId > 0) v.CampaignId = 0;
            ClearCaptiveState(v);
            if (labour) v.Profession = Profession.None;
            v.Happiness = Mathf.Max(v.Happiness, 45f);
            if (_views.TryGetValue(v.Id, out var view) && view != null && _roots.TryGetValue(v.SettlementId, out var root) && root != null)
                view.transform.SetParent(root.transform, true);
            if (!v.Alive) return;
            bool canGo = goHome && captorRt != null && homeRt != null && homeRt != captorRt && homeRt.Population > 0 && !homeRt.Data.Erased;
            if (!canGo)
            {
                if (captorRt != null && !v.Possessed) _brain.StopCurrent(v, captorRt);
                if (!v.Possessed) { v.Action = ActionType.Idle; v.Phase = ActionPhase.Performing; v.HasLookAt = false; }
                return;
            }
            Vector3 at = v.Position;
            MoveVillagerTo(v, captorRt, homeRt);
            v.Position = v.PreviousPosition = v.Destination = at;
            StartWalkHome(v);
        }

        /// <summary>Peace (EndWarPair): both sides let their prisoners of the other side go home.</summary>
        void FreeCaptivesBetween(SettlementData a, SettlementData b)
        {
            if (a == null || b == null || a == b) return;
            var list = new List<VillagerData>();
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v == null || !v.Alive || !v.IsCaptive) continue;
                bool ab = v.CaptorSettlementId == a.Id && v.HomeSettlementBeforeCapture == b.Id;
                bool ba = v.CaptorSettlementId == b.Id && v.HomeSettlementBeforeCapture == a.Id;
                if (ab || ba) list.Add(v);
            }
            if (list.Count == 0) return;
            foreach (var v in list)
            {
                AddHistory(v, _clock.State.Day, "звільнений(а) з полону за мирною угодою");
                FreeCaptive(v, true);
            }
            Notifications.Post("«" + a.Name + "» і «" + b.Name + "» за мирною угодою відпустили полонених: " + list.Count + " ос. повертаються додому.", a.Center);
        }

        // ---------------------------------------------------------------- walking home

        void StartWalkHome(VillagerData v)
        {
            var rt = GetRuntime(v.SettlementId);
            if (rt == null || !v.Alive) return;
            if (!v.Possessed) _brain.StopCurrent(v, rt);
            float d = SphericalMath.ArcDistance(v.Position, rt.Camp, _planet.Data.Radius);
            if (v.Possessed || d <= rt.Radius * 0.6f) { v.ReturningHome = false; return; }   // already home (or the god walks him)
            v.ReturningHome = true;
            v.CampaignId = WalkHomeCampaign;
            if (_views.TryGetValue(v.Id, out var view) && view != null) view.transform.SetParent(transform, true);   // visible far from home
            if (!_walkers.Contains(v)) _walkers.Add(v);
        }

        void EndWalkHome(VillagerData v, bool arrived)
        {
            if (v.CampaignId == WalkHomeCampaign) v.CampaignId = 0;
            v.ReturningHome = false;
            if (_views.TryGetValue(v.Id, out var view) && view != null && _roots.TryGetValue(v.SettlementId, out var root) && root != null)
                view.transform.SetParent(root.transform, true);
            if (!v.Alive || v.Possessed) return;
            var rt = GetRuntime(v.SettlementId);
            v.PreviousPosition = v.Position;
            v.Destination = v.Position;
            v.Action = ActionType.Idle;
            v.Phase = ActionPhase.Performing;
            v.HasLookAt = false;
            if (rt == null) return;
            _brain.StopCurrent(v, rt);
            if (!arrived) return;
            v.Happiness = Mathf.Min(100f, v.Happiness + 15f);
            foreach (var o in rt.Residents)
                if (o != v && o.Alive && (o.Id == v.SpouseId || IsKin(o, v))) o.Happiness = Mathf.Min(100f, o.Happiness + 10f);
            AddHistory(v, _clock.State.Day, "повернувся(лася) з полону додому");
            Notifications.Post("«" + rt.Data.Name + "»: " + v.FullName + " повернувся(лася) з полону. Рідні радіють!", v.Position);
        }

        void TickWalkers(float minutes)
        {
            float R = _planet.Data.Radius;
            for (int i = _walkers.Count - 1; i >= 0; i--)
            {
                var v = _walkers[i];
                if (v == null || !v.Alive) { _walkers.RemoveAt(i); continue; }
                var rt = GetRuntime(v.SettlementId);
                if (rt == null || v.Possessed || v.Carried || v.IsCaptive || v.CampaignId != WalkHomeCampaign)
                {
                    _walkers.RemoveAt(i);
                    EndWalkHome(v, false);
                    continue;
                }
                float d = SphericalMath.ArcDistance(v.Position, rt.Camp, R);
                if (d <= rt.Radius * 0.5f + 2f)
                {
                    _walkers.RemoveAt(i);
                    EndWalkHome(v, true);
                    continue;
                }
                v.PreviousPosition = v.Position;
                v.Position = v.Destination = SphericalMath.MoveTowards(v.Position, rt.Camp, Mathf.Min(d, CaptiveWalkSpeed * minutes) / R);
                v.Action = ActionType.Wander;
                v.Phase = ActionPhase.Moving;
                v.HasLookAt = false;
                Provision(v);
            }
        }

        // ---------------------------------------------------------------- the stake

        Vector3 StakePointOf(SettlementRuntime rt)
        {
            if (_stakePoints.TryGetValue(rt.Data.Id, out var p)) return p;
            float R = _planet.Data.Radius;
            Vector3 c = rt.Camp.normalized;
            Vector3 east = SphericalMath.ProjectTangent(Vector3.right, c, Vector3.forward);
            p = c;
            for (int k = 0; k < 6; k++)
            {
                Vector3 off = Quaternion.AngleAxis(k * 60f + 30f, c) * east;
                Vector3 q = SphericalMath.Rotate(c, off, (rt.Radius * 0.2f + 5f) / R);
                if (!_planet.Data.IsWater(q)) { p = q; break; }
            }
            _stakePoints[rt.Data.Id] = p;
            return p;
        }

        /// <summary>Every tick: a bound prisoner walks to (and then sits at) his place in the ring round the stake.</summary>
        void PinCaptive(VillagerData v, SettlementRuntime rt, float minutes, float R)
        {
            Vector3 stake = StakePointOf(rt);
            Vector3 tan = SphericalMath.ProjectTangent(Vector3.right, stake, Vector3.forward);
            Vector3 off = Quaternion.AngleAxis(((v.Id * 7) % 8) * 45f, stake) * tan;
            Vector3 seat = SphericalMath.Rotate(stake, off, StakeRing / R);
            float d = SphericalMath.ArcDistance(v.Position, seat, R);
            v.PreviousPosition = v.Position;
            if (d > 0.6f)
            {
                v.Position = SphericalMath.MoveTowards(v.Position, seat, Mathf.Min(d, 1.2f * minutes) / R);
                v.Action = ActionType.Wander;
                v.Phase = ActionPhase.Moving;
                v.HasLookAt = false;
            }
            else
            {
                v.Action = ActionType.Rest;
                v.Phase = ActionPhase.Performing;
                v.LookAt = SphericalMath.Rotate(stake, off, (StakeRing + 3f) / R);   // back to the stake, facing out
                v.HasLookAt = true;
            }
            v.Destination = v.Position;
            v.Task.Active = false;
            v.OrderUntil = 0;
            v.TargetNodeId = -1;
            v.PartnerId = -1;
        }

        void UpdateStakes()
        {
            for (int r = 0; r < _runtimes.Count; r++)
            {
                var rt = _runtimes[r];
                bool need = false;
                foreach (var v in rt.Residents) if (v.Alive && v.IsBound) { need = true; break; }
                _stakes.TryGetValue(rt.Data.Id, out var go);
                if (need && go == null)
                {
                    if (!_roots.TryGetValue(rt.Data.Id, out var root) || root == null) continue;
                    Vector3 dir = StakePointOf(rt);
                    if (!_planet.TryGetGround(dir, out var ground, out _)) ground = _planet.ApproxSurfacePoint(dir);
                    Vector3 up = _planet.DirectionOf(ground);
                    go = PrimitiveFactory.Create("CaptiveStake", PrimitiveType.Cylinder, root.transform, Vector3.zero,
                                                 new Vector3(0.16f, 0.75f, 0.16f), MaterialFactory.Get(new Color(0.42f, 0.3f, 0.18f)));
                    go.transform.SetPositionAndRotation(ground + up * 0.7f, Quaternion.FromToRotation(Vector3.up, up));
                    _stakes[rt.Data.Id] = go;
                }
                else if (!need && go != null)
                {
                    Destroy(go);
                    _stakes.Remove(rt.Data.Id);
                }
            }
        }

        // ---------------------------------------------------------------- ticks (hooked in SettlementManager.cs)

        void RebuildCaptiveLists()
        {
            _captivesDirty = false;
            _captives.Clear();
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v == null || !v.Alive) continue;
                if (v.IsCaptive) _captives.Add(v);
                else if (v.ReturningHome && v.CampaignId == 0 && !_walkers.Contains(v)) StartWalkHome(v);   // e.g. after loading a game
            }
        }

        void TickCaptives(float minutes)
        {
            if (_captivesDirty) RebuildCaptiveLists();
            if (_walkers.Count > 0) TickWalkers(minutes);
            if (_captives.Count == 0) return;
            float R = _planet.Data.Radius;
            for (int i = _captives.Count - 1; i >= 0; i--)
            {
                var v = _captives[i];
                if (v == null || !v.Alive || !v.IsCaptive) { _captives.RemoveAt(i); continue; }
                if (!v.IsBound || v.CampaignId != 0 || v.Possessed || v.Carried || v.Brawling) continue;
                var rt = GetRuntime(v.SettlementId);
                if (rt != null) PinCaptive(v, rt, minutes, R);
            }
        }

        /// <summary>False when the person is no longer a prisoner (freed here when the data no longer fits).</summary>
        bool ValidateCaptive(VillagerData v)
        {
            if (v == null || !v.Alive || !v.IsCaptive) return false;
            if (v.SettlementId == v.CaptorSettlementId) return true;
            var captor = GetSettlement(v.CaptorSettlementId);
            if (v.SettlementId != v.HomeSettlementBeforeCapture && captor != null && captor.AbsorbedBy == v.SettlementId)
            {
                v.CaptorSettlementId = v.SettlementId;   // the captors were conquered: new masters
                return true;
            }
            FreeCaptive(v, false);   // back home, exiled or moved by the god: free
            return false;
        }

        void HourlyCaptives()
        {
            RebuildCaptiveLists();
            for (int i = _captives.Count - 1; i >= 0; i--)
            {
                if (i >= _captives.Count) continue;
                var v = _captives[i];
                if (!ValidateCaptive(v)) continue;
                var rt = GetRuntime(v.SettlementId);
                if (rt == null) continue;
                if (v.HomeBuildingId >= 0) MoveHome(rt, v, -1);   // never a house of the captors
                v.Happiness = Mathf.Min(v.Happiness, v.IsBound ? 25f : 30f);
                if (v.IsBound && v.CampaignId == 0) FeedCaptive(v, rt);
            }
            UpdateStakes();
        }

        /// <summary>The captors bring food (from their own store) and water to a bound prisoner; he dozes at the stake.</summary>
        void FeedCaptive(VillagerData v, SettlementRuntime rt)
        {
            if (v.Need(NeedType.Food) < 60f)
            {
                var bowl = new Stockpile();
                float got = MoveFood(rt.Stock, bowl, 1f);
                if (got > 0f) v.SetNeed(NeedType.Food, v.Need(NeedType.Food) + 40f * got);
            }
            if (rt.Data.HasWater || rt.Data.IsRaining) v.SetNeed(NeedType.Water, Mathf.Max(v.Need(NeedType.Water), 70f));
            v.SetNeed(NeedType.Sleep, Mathf.Max(v.Need(NeedType.Sleep), 45f));
            v.SetNeed(NeedType.Rest, Mathf.Max(v.Need(NeedType.Rest), 55f));
        }

        SettlementRuntime HomeOfCaptive(VillagerData v)
        {
            var home = GetRuntime(v.HomeSettlementBeforeCapture);
            if (home != null && home.Population == 0 && home.Data.AbsorbedBy >= 0)
            {
                v.HomeSettlementBeforeCapture = home.Data.AbsorbedBy;   // the family went with the conquerors
                home = GetRuntime(home.Data.AbsorbedBy);
            }
            if (home == null || home.Population == 0 || home.Data.Erased || home.Data.Id == v.SettlementId) return null;
            return home;
        }

        bool HasKinIn(VillagerData v, SettlementRuntime rt)
        {
            foreach (var o in rt.Residents) if (o != v && o.Alive && (o.Id == v.SpouseId || IsKin(o, v))) return true;
            return false;
        }

        void DailyCaptives(int day)
        {
            for (int i = 0; i < _runtimes.Count; i++) if (_runtimes[i].Population > 0) CouncilDraft(_runtimes[i]);
            RebuildCaptiveLists();
            _dailyCaptives.Clear();
            _dailyCaptives.AddRange(_captives);
            foreach (var v in _dailyCaptives)
            {
                if (!ValidateCaptive(v)) continue;
                var captor = GetRuntime(v.SettlementId);
                if (captor == null) continue;
                var home = HomeOfCaptive(v);
                if (home == null)
                {
                    string where = captor.Data.Name;
                    FreeCaptive(v, false);
                    AddHistory(v, day, "залишився(лася) вільним(ою) в «" + where + "»: повертатися нікуди");
                    Notifications.Post("«" + where + "»: " + v.FullName + " не має куди повертатися й лишається жити серед колишніх ворогів вільною людиною.", v.Position);
                    continue;
                }
                if (TryPayRansom(v, captor, home)) continue;
                if (v.CaptiveMode == CaptiveHeld)
                {
                    if (v.CampaignId == 0 && day - v.CaptiveSinceDay >= RansomDays) SetLabour(v, captor, home.Data, false);
                }
                else if (v.CampaignId == 0 && !TryIntegrateCaptive(v, captor, home, day)) TryEscape(v, captor, home);   // Fix pack 6: or settles in
            }
            _dailyCaptives.Clear();
        }

        /// <summary>The home village pays when it can afford it and cares (kin, good relations, a hero).</summary>
        bool TryPayRansom(VillagerData v, SettlementRuntime captor, SettlementRuntime home)
        {
            if (v.RansomAsked <= 0 || v.CampaignId != 0 || v.Possessed) return false;
            float price = v.RansomAsked;
            if (home.Stock.Money < price) return false;
            float care = 0.2f;
            if (HasKinIn(v, home)) care += 0.35f;
            care += Mathf.Clamp(Relation(home.Data, captor.Data), -60f, 60f) / 300f;
            if (v.Victories > 0) care += 0.1f;
            if (home.Stock.Money > price * 3f) care += 0.15f;
            if (v.CaptiveMode == CaptiveLabour) care *= 0.6f;
            if (_rng.NextDouble() >= care) return false;
            home.Stock.Money -= price;
            captor.Stock.Money += price;
            int coins = v.RansomAsked;
            string hn = home.Data.Name, cn = captor.Data.Name;
            AddHistory(v, _clock.State.Day, "«" + hn + "» викупило з полону за " + coins + " монет");
            if (AreInContact(home.Data, captor.Data)) ChangeRelation(home.Data, captor.Data, 3f);
            Notifications.Post("ВИКУП: «" + hn + "» заплатило «" + cn + "» " + coins + " монет за " + v.FullName + ". " + v.FirstName + " повертається додому.", v.Position);
            FreeCaptive(v, true);
            return true;
        }

        void SetLabour(VillagerData v, SettlementRuntime captor, SettlementData home, bool ordered)
        {
            if (v.CaptiveMode == CaptiveLabour) return;
            v.CaptiveMode = CaptiveLabour;
            v.Profession = captor.Stock.Food < captor.Population * 4f ? Profession.Gatherer : Profession.Woodcutter;
            v.Happiness = Mathf.Min(v.Happiness, 20f);
            if (!v.Possessed)
            {
                _brain.StopCurrent(v, captor);
                v.Action = ActionType.Idle;
                v.Phase = ActionPhase.Performing;
                v.HasLookAt = false;
            }
            var chief = LeaderOf(captor.Data);
            if (chief != null) Karma.Bad(chief, "примусова праця полонених");
            AddHistory(v, _clock.State.Day, "примусова праця в «" + captor.Data.Name + "»");
            if (home != null) AddGrievance(home, captor.Data, 8f, "неволя " + v.FullName);
            if (!ordered)
                Notifications.Post("«" + captor.Data.Name + "»: за " + v.FullName + " викупу не дали — тепер полонен" + (v.Gender == Gender.Female ? "а" : "ий") +
                                   " працює на громаду.", v.Position);
        }

        /// <summary>Daily for forced labour: a brave prisoner may run away (less often when guards are near).</summary>
        void TryEscape(VillagerData v, SettlementRuntime captor, SettlementRuntime home)
        {
            if (v.Possessed || v.Carried || v.Brawling || v.Traits == null) return;
            float chance = 0.03f + 0.12f * v.Traits.Bravery;
            float R = _planet.Data.Radius;
            int guards = 0;
            foreach (var o in captor.Residents)
            {
                if (o == v || !o.Alive || o.IsCaptive || o.Traits == null || o.Traits.Bravery < 0.4f || !IsGrownUp(o)) continue;
                if (SphericalMath.ArcDistance(o.Position, v.Position, R) < 20f) guards++;
                if (guards >= 2) break;
            }
            if (guards >= 2) chance *= 0.4f;
            if (_rng.NextDouble() >= chance) return;
            string cn = captor.Data.Name;
            AddHistory(v, _clock.State.Day, "утік(ла) з полону в «" + cn + "»");
            AddGrievance(captor.Data, home.Data, 4f, "втеча " + v.FullName);
            Notifications.Post("ВТЕЧА: " + v.FullName + " утік(ла) з полону в «" + cn + "» і пробирається додому до «" + home.Data.Name + "».", v.Position);
            FreeCaptive(v, true);
        }

        /// <summary>ClearAll: walkers whose views hang under the manager are destroyed here; stakes go with the roots.</summary>
        void ClearCaptives()
        {
            foreach (var v in _walkers)
            {
                if (v == null) continue;
                if (v.CampaignId == WalkHomeCampaign) v.CampaignId = 0;
                if (_views.TryGetValue(v.Id, out var view) && view != null && view.transform.parent == transform) Destroy(view.gameObject);
            }
            _walkers.Clear();
            _captives.Clear();
            _captiveScratch.Clear();
            _dailyCaptives.Clear();
            foreach (var kv in _stakes) if (kv.Value != null) Destroy(kv.Value);
            _stakes.Clear();
            _stakePoints.Clear();
            _captivesDirty = true;
        }

        static int CountWarriors(Warband wb)
        {
            int n = 0;
            foreach (var m in wb.Members) if (m != null && !m.IsCaptive) n++;
            return n;
        }

        static string CaptivesInBand(Warband wb)
        {
            int n = wb.Members.Count - CountWarriors(wb);
            return n > 0 ? ", ведуть полонених: " + n : "";
        }

        // ---------------------------------------------------------------- UI (villager card, Diplomacy panel)

        /// <summary>Prisoners held by s (its runtime residents that are captives).</summary>
        public void CaptivesHeldBy(SettlementData s, List<VillagerData> into)
        {
            into.Clear();
            var rt = s != null ? GetRuntime(s.Id) : null;
            if (rt == null) return;
            foreach (var v in rt.Residents) if (v.Alive && v.IsCaptive) into.Add(v);
        }

        /// <summary>People of s held prisoner by other settlements.</summary>
        public void CaptivesFrom(SettlementData s, List<VillagerData> into)
        {
            into.Clear();
            if (s == null) return;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (v != null && v.Alive && v.IsCaptive && v.HomeSettlementBeforeCapture == s.Id && v.SettlementId != s.Id) into.Add(v);
            }
        }

        /// <summary>«Полонений у «X» з дня N · викуп: M монет» / «... · примусова праця»; null for a free person.</summary>
        public string CaptiveStatus(VillagerData v)
        {
            if (v == null) return null;
            if (!v.IsCaptive)
            {
                if (!v.ReturningHome) return null;
                var h = GetSettlement(v.SettlementId);
                return "Повертається з полону додому" + (h != null ? " до «" + h.Name + "»" : "");
            }
            var c = GetSettlement(v.CaptorSettlementId);
            string text = (v.Gender == Gender.Female ? "Полонена" : "Полонений") + " у «" + (c != null ? c.Name : "?") + "» з дня " + v.CaptiveSinceDay;
            text += v.CaptiveMode == CaptiveLabour ? " · примусова праця" : " · викуп: " + v.RansomAsked + " монет";
            var home = GetSettlement(v.HomeSettlementBeforeCapture);
            if (home != null) text += " · родом з «" + home.Name + "»";
            return text;
        }

        public bool CaptorDemandRansom(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.IsCaptive) { message = "Ця людина не в полоні"; return false; }
            if (v.CaptiveMode == CaptiveHeld && v.RansomAsked > 0) { message = "За " + v.FirstName + " уже вимагають викуп: " + v.RansomAsked + " монет"; return false; }
            var rt = GetRuntime(v.SettlementId);
            if (rt == null) return false;
            var home = GetSettlement(v.HomeSettlementBeforeCapture);
            bool labour = v.CaptiveMode == CaptiveLabour;
            v.CaptiveMode = CaptiveHeld;
            v.CaptiveSinceDay = _clock.State.Day;
            v.RansomAsked = RansomPrice(v, home);
            if (labour) v.Profession = Profession.None;
            if (!v.Possessed && v.CampaignId == 0) _brain.StopCurrent(v, rt);
            message = "за " + v.FullName + " вимагають викуп " + v.RansomAsked + " монет" + (home != null ? " від «" + home.Name + "»" : "");
            LogSettlementDeed(rt.Data, message, "чекатимуть " + RansomDays + " дн., далі — примусова праця");
            return true;
        }

        public bool CaptorSendToLabour(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.IsCaptive) { message = "Ця людина не в полоні"; return false; }
            if (v.CaptiveMode == CaptiveLabour) { message = v.FirstName + " уже на примусових роботах"; return false; }
            if (v.CampaignId != 0) { message = v.FirstName + " ще в дорозі із загоном"; return false; }
            var rt = GetRuntime(v.SettlementId);
            if (rt == null) return false;
            SetLabour(v, rt, GetSettlement(v.HomeSettlementBeforeCapture), true);
            message = v.FullName + " — на примусові роботи";
            LogSettlementDeed(rt.Data, message, null);
            return true;
        }

        public bool CaptorRelease(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.IsCaptive) { message = "Ця людина не в полоні"; return false; }
            var captor = GetSettlement(v.SettlementId);
            var home = GetSettlement(v.HomeSettlementBeforeCapture);
            if (captor != null && home != null && AreInContact(captor, home)) ChangeRelation(captor, home, 8f);
            string name = v.FullName;
            AddHistory(v, _clock.State.Day, "відпущений(а) з полону");
            FreeCaptive(v, true);
            message = "відпустити " + name + " без викупу";
            if (captor != null) LogSettlementDeed(captor, message, home != null ? "повертається до «" + home.Name + "»" : null);
            return true;
        }

        /// <summary>Villager card: the god frees the prisoner, who walks home.</summary>
        public bool GodFreeCaptive(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.IsCaptive) { message = v != null ? v.FirstName + " не в полоні" : null; return false; }
            var home = GetSettlement(v.HomeSettlementBeforeCapture);
            string name = v.FullName;
            FreeCaptive(v, true);
            message = name + " вільн" + (v.Gender == Gender.Female ? "а" : "ий") + (home != null ? " і йде додому до «" + home.Name + "»" : "");
            Deed(v, "звільнення з полону " + name, message);
            return true;
        }

        /// <summary>Villager card: the god frees the prisoner, who stays among the former captors as a free person.</summary>
        public bool GodSettleCaptive(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.IsCaptive) { message = v != null ? v.FirstName + " не в полоні" : null; return false; }
            var here = GetSettlement(v.SettlementId);
            string name = v.FullName;
            FreeCaptive(v, false);
            v.Happiness = Mathf.Max(v.Happiness, 50f);
            message = name + " вільн" + (v.Gender == Gender.Female ? "а" : "ий") + " і лишається жити в «" + (here != null ? here.Name : "?") + "» як рівн" + (v.Gender == Gender.Female ? "а" : "ий");
            Deed(v, "звільнення з полону " + name, message);
            return true;
        }
    }
}
