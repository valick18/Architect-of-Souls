using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;
using VillageLife.Jobs;
using VillageLife.Technologies;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 26: people learn to treat themselves. A sick person who is not being nursed goes out for herbs (kneels and
    /// picks them by a bush), walks home, grinds a remedy in a clay pot with a pestle (steam rises), drinks it and feels
    /// better: the illness wears the body down much slower for some hours, health comes back and there is a chance to get
    /// well at once. A parent (or another grown-up of the family) does the same for a sick child and gives it the bowl.
    /// Every treatment teaches: the knowledge (VillagerData.HealingXp) grows with each remedy made or given, with nursing
    /// others and being nursed, and those standing by learn a little; Herbalism, Medicine and the healer's trade add to it.
    /// The sick also cough and hold their hot forehead (gestures in VillagerView.Gestures). Fewer people die of illness.
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Knowledge (HealingXp) at which a person treats as well as a person can without the healer's trade.</summary>
        public const float SelfCareXpFull = 14f;
        static readonly float[] SelfCareLevels = { 0f, 2f, 6f, 14f };
        static readonly string[] SelfCareLevelNames = { "не знає трав", "знає кілька трав", "вміє лікуватися", "знахар(ка)" };

        const float HerbMinutes = 25f, BrewMinutes = 30f, DrinkMinutes = 6f, WalkTimeout = 150f;

        sealed class SelfCareJob
        {
            public int Phase;            // 0 to the herbs, 1 picking, 2 home (or to the patient), 3 brewing, 4 drinking / giving
            public Vector3 Spot;
            public double PhaseStarted;
            public int PatientId;        // the person treated (the carer's own id when treating himself)
            public GameObject Pot;
            public float FxTimer;
        }

        readonly Dictionary<int, SelfCareJob> _selfCare = new Dictionary<int, SelfCareJob>();

        // ---------------------------------------------------------------- skill

        /// <summary>The person's own knowledge of treating illness, 0..1.</summary>
        public static float SelfCareKnowledge(VillagerData v) => v == null ? 0f : Mathf.Clamp01(v.HealingXp / SelfCareXpFull);

        /// <summary>How well this person treats (own knowledge, the village's medicine, the healer's trade), 0..1.</summary>
        float SelfCareSkill(SettlementData s, VillagerData v)
        {
            if (v == null) return 0f;
            float k = SelfCareKnowledge(v);
            if (s != null && TechTree.Has(s, TechId.Herbalism)) k += 0.15f;
            if (s != null && TechTree.Has(s, TechId.Medicine)) k += 0.2f;
            if (v.Profession == Profession.Healer) k += 0.3f;
            return Mathf.Clamp01(k);
        }

        static int SelfCareLevel(float xp)
        {
            int l = 0;
            for (int i = 0; i < SelfCareLevels.Length; i++) if (xp >= SelfCareLevels[i]) l = i;
            return l;
        }

        /// <summary>For the villager card: the level of the knowledge in words.</summary>
        public static string SelfCareLevelName(VillagerData v) => v == null ? "" : SelfCareLevelNames[SelfCareLevel(v.HealingXp)];

        /// <summary>For the villager card: what the person does about the illness now (null when nothing).</summary>
        public string SelfCareStatus(VillagerData v)
        {
            if (v == null) return null;
            foreach (var kv in _selfCare)
            {
                var j = kv.Value;
                bool self = kv.Key == v.Id;
                if (!self && j.PatientId != v.Id) continue;
                string who = self ? "" : (GetVillager(kv.Key) != null ? GetVillager(kv.Key).FirstName + " " : "рідні ");
                switch (j.Phase)
                {
                    case 0: return self ? "іде по лікувальні трави" : who + "іде по трави для " + v.FirstName;
                    case 1: return self ? "збирає лікувальні трави" : who + "збирає трави для " + v.FirstName;
                    case 2: return self ? "несе трави додому" : who + "несе трави хворому";
                    case 3: return self ? "готує відвар" : who + "готує відвар";
                    default: return self ? "п'є відвар" : who + "дає хворому відвар";
                }
            }
            if (v.Sick && v.TreatedUntil > _clock.State.TotalMinutes) return "відвар ще діє: хвороба відступає повільніше";
            return null;
        }

        // ---------------------------------------------------------------- hourly: who starts

        static bool SelfCareBusy(VillagerData v) =>
            v == null || !v.Alive || v.Possessed || v.Carried || v.Brawling || v.CampaignId != 0 || v.Undertaker || v.IsBound ||
            v.BurnMinutes > 0f || v.MourningFor >= 0 || v.Verdict != 0 || v.ReturningHome;

        bool BeingNursed(SettlementRuntime rt, VillagerData v)
        {
            foreach (var o in rt.Residents)
                if (o != v && o.Alive && o.Action == ActionType.Heal && o.PartnerId == v.Id) return true;
            foreach (var kv in _selfCare) if (kv.Value.PatientId == v.Id) return true;
            return false;
        }

        /// <summary>A grown-up of the family (else any free adult with knowledge) who will treat a sick child.</summary>
        VillagerData CarerFor(SettlementRuntime rt, VillagerData child)
        {
            VillagerData best = null;
            float bestScore = float.MinValue;
            float R = _planet.Data.Radius;
            foreach (var o in rt.Residents)
            {
                if (o == child || o.Sick || SelfCareBusy(o) || _selfCare.ContainsKey(o.Id) || VillagerBrain.HasUrgentNeed(o)) continue;
                var sp = SpeciesRegistry.Get(o.SpeciesId);
                var stage = sp.StageOf(o.AgeYears);
                if (stage != LifeStage.Adult && stage != LifeStage.Elder) continue;
                bool family = o.Id == child.MotherId || o.Id == child.FatherId || child.MotherId >= 0 && o.SpouseId == child.MotherId ||
                              (o.ChildrenIds != null && o.ChildrenIds.Contains(child.Id));
                float know = SelfCareSkill(rt.Data, o);
                if (!family && know < 0.25f) continue;
                float score = (family ? 50f : 0f) + know * 30f - SphericalMath.ArcDistance(o.Position, child.Position, R) * 0.2f;
                if (score > bestScore) { bestScore = score; best = o; }
            }
            return best;
        }

        /// <summary>Hourly (after HourlyHealth): the sick who are not being nursed start a treatment.</summary>
        void HourlySelfCare(SettlementRuntime rt)
        {
            double now = _clock.State.TotalMinutes;
            int started = 0;
            foreach (var v in rt.Residents)
            {
                if (started >= 6) break;   // a few at a time (an epidemic does not freeze the whole village at once)
                if (!v.Sick || SelfCareBusy(v) || _selfCare.ContainsKey(v.Id) || v.IsCaptive) continue;
                if (v.TreatedUntil > now || BeingNursed(rt, v) || VillagerBrain.HasUrgentNeed(v)) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                var stage = sp.StageOf(v.AgeYears);
                bool small = sp.IsInfant(v.AgeYears) || stage == LifeStage.Child;
                VillagerData carer = small ? CarerFor(rt, v) : v;
                if (carer == null) continue;
                float skill = SelfCareSkill(rt.Data, carer);
                // instinct first, knowledge makes it sooner; the worse the illness, the sooner
                float chance = 0.3f + 0.45f * skill + (v.Health < 60f ? 0.3f : 0f) + (v.SickHours > 6f ? 0.15f : 0f);
                if (_rng.NextDouble() >= chance) continue;
                if (StartSelfCare(rt, carer, v)) started++;
            }
        }

        bool StartSelfCare(SettlementRuntime rt, VillagerData carer, VillagerData patient)
        {
            var job = new SelfCareJob { Phase = 0, PatientId = patient.Id, PhaseStarted = _clock.State.TotalMinutes };
            job.Spot = HerbSpot(rt, carer);
            _selfCare[carer.Id] = job;
            _brain.StopCurrent(carer, rt);
            if (!_brain.OrderMove(carer, rt, job.Spot)) { job.Phase = 1; job.Spot = carer.Position; }
            var view = GetView(carer.Id);
            if (view != null)
                FloatingText.Spawn(view.transform.position + view.transform.up * 2.3f, view.transform.up,
                                   carer == patient ? "Піду по трави" : "Треба трав для " + patient.FirstName, new Color(0.6f, 0.95f, 0.6f), 14, 0f, 1.6f);
            return true;
        }

        /// <summary>A bush (or a tree) not far from the carer's home where herbs grow; else a meadow at the village edge.</summary>
        Vector3 HerbSpot(SettlementRuntime rt, VillagerData v)
        {
            float R = _planet.Data.Radius;
            Vector3 from = v.Position;
            ResourceNode best = null;
            float bestD = Mathf.Max(30f, rt.Radius * 1.2f);
            foreach (var n in rt.Nodes)
            {
                if (n == null || (n.Type != ResourceType.Berries && n.Type != ResourceType.Wood)) continue;
                float d = SphericalMath.ArcDistance(from, n.Position, R) + (n.Type == ResourceType.Wood ? 6f : 0f);
                if (d < bestD) { bestD = d; best = n; }
            }
            if (best != null)
            {
                Vector3 p = SphericalMath.MoveTowards(best.Position, from, 1.3f / R);
                if (!_planet.Data.IsWater(p)) return p;
            }
            return FindLandNear(SphericalMath.MoveTowards(rt.Camp, from, -Mathf.Min(rt.Radius * 0.6f, 20f) / R), 6f);
        }

        Vector3 HomeSpot(SettlementRuntime rt, VillagerData v)
        {
            var home = rt.GetBuilding(v.HomeBuildingId);
            if (home != null && home.Usable) return home.DoorPosition;
            return FindLandNear(rt.Camp, 5f);
        }

        // ---------------------------------------------------------------- every tick: the treatment itself

        void TickSelfCare(float minutes)
        {
            if (_selfCare.Count == 0) return;
            double now = _clock.State.TotalMinutes;
            float R = _planet.Data.Radius;
            List<int> done = null;
            foreach (var kv in _selfCare)
            {
                var carer = GetVillager(kv.Key);
                var job = kv.Value;
                var patient = job.PatientId == kv.Key ? carer : GetVillager(job.PatientId);
                var rt = carer != null ? GetRuntime(carer.SettlementId) : null;
                bool stop = rt == null || carer == null || patient == null || SelfCareBusy(carer) || !patient.Alive ||
                            (!patient.Sick && job.Phase < 4) || VillagerBrain.HasUrgentNeed(carer) || now - job.PhaseStarted > WalkTimeout * 2;
                if (stop) { (done ??= new List<int>()).Add(kv.Key); continue; }
                var view = GetView(carer.Id);
                switch (job.Phase)
                {
                    case 0:   // walking to the herbs
                    case 2:   // walking home / to the patient
                    {
                        if (job.Phase == 2 && patient != carer) job.Spot = SphericalMath.MoveTowards(patient.Position, carer.Position, 1.1f / R);
                        float d = SphericalMath.ArcDistance(carer.Position, job.Spot, R);
                        if (d <= 1.6f || now - job.PhaseStarted > WalkTimeout)
                        {
                            job.Phase++;
                            job.PhaseStarted = now;
                            if (job.Phase == 3) SpawnPot(rt, carer, job);
                            break;
                        }
                        if (carer.Action != ActionType.MoveOrder || SphericalMath.ArcDistance(carer.Destination, job.Spot, R) > 1.5f)
                            if (!_brain.OrderMove(carer, rt, job.Spot)) { job.Phase++; job.PhaseStarted = now; }
                        break;
                    }
                    case 1:   // picking herbs on the knees
                    {
                        HoldVillager(carer, 3f, job.Spot);
                        if (view != null && view.CurrentGesture != Gesture.HerbPick) view.PlayGesture(Gesture.HerbPick, 4f);
                        job.FxTimer -= minutes;
                        if (view != null && job.FxTimer <= 0f)
                        {
                            job.FxTimer = 6f;
                            GestureFx.Sparkles(view.transform.position + view.transform.forward * 0.5f + view.transform.up * 0.3f, view.transform.up, new Color(0.45f, 0.85f, 0.35f), 4, 1.2f);
                        }
                        if (now - job.PhaseStarted >= HerbMinutes)
                        {
                            job.Phase = 2;
                            job.PhaseStarted = now;
                            job.Spot = patient != carer ? patient.Position : HomeSpot(rt, carer);
                            carer.HoldUntil = 0;
                            if (view != null) view.StopGesture();
                            _brain.OrderMove(carer, rt, job.Spot);
                        }
                        break;
                    }
                    case 3:   // grinding and brewing the remedy by the pot
                    {
                        Vector3 look = job.Pot != null ? _planet.DirectionOf(job.Pot.transform.position) : carer.Position;
                        HoldVillager(carer, 3f, look);
                        if (view != null && view.CurrentGesture != Gesture.GrindHerbs) view.PlayGesture(Gesture.GrindHerbs, 4f);
                        job.FxTimer -= minutes;
                        if (job.Pot != null && job.FxTimer <= 0f)   // steam over the pot
                        {
                            job.FxTimer = 4f;
                            GestureFx.Sparkles(job.Pot.transform.position + job.Pot.transform.up * 0.35f, job.Pot.transform.up, new Color(0.9f, 0.92f, 0.95f, 0.7f), 3, 1.6f);
                        }
                        if (now - job.PhaseStarted >= BrewMinutes)
                        {
                            job.Phase = 4;
                            job.PhaseStarted = now;
                            if (view != null) view.StopGesture();
                            if (patient == carer) VillagerView.Play(carer.Id, Gesture.DrinkRemedy, 2.6f);
                            else
                            {
                                VillagerView.Play(carer.Id, Gesture.Offer, 1.6f, 0f, patient.Id);
                                VillagerView.Play(patient.Id, Gesture.DrinkRemedy, 2.6f, 1.2f);
                            }
                        }
                        break;
                    }
                    default:   // drinking (or giving) the remedy
                    {
                        HoldVillager(carer, 2f, patient != carer ? patient.Position : carer.Position);
                        if (now - job.PhaseStarted < DrinkMinutes) break;
                        ApplyRemedy(rt, carer, patient);
                        (done ??= new List<int>()).Add(kv.Key);
                        break;
                    }
                }
            }
            if (done == null) return;
            foreach (int id in done) EndSelfCare(id);
        }

        void EndSelfCare(int carerId)
        {
            if (!_selfCare.TryGetValue(carerId, out var job)) return;
            _selfCare.Remove(carerId);
            if (job.Pot != null) Destroy(job.Pot);
            var carer = GetVillager(carerId);
            if (carer != null && carer.Alive && !carer.Possessed)
            {
                carer.HoldUntil = 0;
                var view = GetView(carerId);
                if (view != null && (view.CurrentGesture == Gesture.HerbPick || view.CurrentGesture == Gesture.GrindHerbs)) view.StopGesture();
            }
        }

        /// <summary>A small clay pot with the herbs in it on the ground in front of the carer (gone when the job ends).</summary>
        void SpawnPot(SettlementRuntime rt, VillagerData carer, SelfCareJob job)
        {
            if (!_roots.TryGetValue(rt.Data.Id, out var root) || root == null) return;
            var view = GetView(carer.Id);
            Vector3 up = carer.Position.normalized;
            Vector3 fwd = view != null ? SphericalMath.ProjectTangent(view.transform.forward, up, view.transform.forward) : Vector3.zero;
            if (fwd.sqrMagnitude < 1e-6f) SphericalMath.TangentBasis(up, out fwd, out _);
            Vector3 at = SphericalMath.Rotate(up, fwd.normalized, 0.75f / _planet.Data.Radius);
            if (!_planet.TryGetGround(at, out var ground, out _)) return;
            var go = new GameObject("RemedyPot");
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(ground, Quaternion.LookRotation(fwd.normalized, at.normalized));
            var clay = MaterialFactory.Get(new Color(0.55f, 0.33f, 0.2f));
            var dark = MaterialFactory.Get(new Color(0.36f, 0.22f, 0.14f));
            var herbs = MaterialFactory.Get(new Color(0.35f, 0.62f, 0.25f));
            PrimitiveFactory.Create("Pot", PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.12f, 0f), new Vector3(0.34f, 0.12f, 0.34f), clay);
            PrimitiveFactory.Create("Rim", PrimitiveType.Cylinder, go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.38f, 0.02f, 0.38f), dark);
            PrimitiveFactory.Create("Herbs", PrimitiveType.Sphere, go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.26f, 0.08f, 0.26f), herbs);
            PrimitiveFactory.Create("Bundle", PrimitiveType.Capsule, go.transform, new Vector3(0.3f, 0.04f, 0.05f), new Vector3(0.07f, 0.12f, 0.07f), herbs).transform.localRotation = Quaternion.Euler(0f, 0f, 80f);
            job.Pot = go;
        }

        /// <summary>The remedy works: health back, the illness slower for hours, a chance to get well; everybody learns.</summary>
        void ApplyRemedy(SettlementRuntime rt, VillagerData carer, VillagerData patient)
        {
            double now = _clock.State.TotalMinutes;
            float skill = SelfCareSkill(rt.Data, carer);
            patient.Health = Mathf.Min(100f, patient.Health + 3f + 15f * skill);
            patient.SickHours = Mathf.Max(0f, patient.SickHours - (4f + 10f * skill));
            patient.TreatedUntil = System.Math.Max(patient.TreatedUntil, now + 60.0 * (6f + 8f * skill));
            patient.SetNeed(NeedType.Rest, patient.Need(NeedType.Rest) + 8f);
            bool cured = _rng.NextDouble() < 0.08 + 0.5 * skill;
            if (cured) { patient.Sick = false; patient.SickHours = 0f; }
            // learning: the one who made the remedy, the patient, and the family standing by
            LearnHealing(rt, carer, 1f);
            if (patient != carer) LearnHealing(rt, patient, 0.3f);
            float R = _planet.Data.Radius;
            foreach (var o in rt.Residents)
            {
                if (o == carer || o == patient || !o.Alive || o.Possessed) continue;
                if (SphericalMath.ArcDistance(o.Position, carer.Position, R) > 7f) continue;
                LearnHealing(rt, o, 0.25f);
            }
            var view = GetView(patient.Id);
            if (view != null)
            {
                GestureFx.Sparkles(view.transform.position + view.transform.up * 1.2f, view.transform.up, new Color(0.55f, 1f, 0.6f), cured ? 14 : 6, 1.6f);
                FloatingText.Spawn(view.transform.position + view.transform.up * 2.3f, view.transform.up,
                                   cured ? "Одужав" + (patient.Gender == Gender.Female ? "ла" : "") + "!" : "Полегшало", new Color(0.6f, 1f, 0.6f), 15, 0.4f, 1.8f);
            }
            if (cured)
            {
                if (patient != carer) VillagerView.Queue(patient.Id, Gesture.Cheer, 1.6f);
                Notifications.Post("«" + rt.Data.Name + "»: " + patient.FirstName + (patient.Gender == Gender.Female ? " одужала" : " одужав") +
                                   (patient == carer ? " завдяки власному відвару з трав" : " — " + carer.FirstName + " вилікував" + (carer.Gender == Gender.Female ? "ла" : "") + " травами"), patient.Position);
                if (patient != carer) Karma.Good(carer, 1, "вилікував(ла) травами " + patient.FirstName);
            }
            AddHistory(carer, _clock.State.Day, patient == carer ? "лікувався(лася) відваром із трав" : "лікував(ла) травами " + patient.FirstName);
        }

        void LearnHealing(SettlementRuntime rt, VillagerData v, float amount)
        {
            if (v == null) return;
            int before = SelfCareLevel(v.HealingXp);
            v.HealingXp += amount * (0.6f + 0.8f * (v.Traits != null ? v.Traits.LearningAptitude : 0.5f)) * (0.7f + 0.6f * (v.Traits != null ? v.Traits.Intelligence : 0.5f));
            int after = SelfCareLevel(v.HealingXp);
            if (after > before && SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) != LifeStage.Child)
                Notifications.Post("«" + rt.Data.Name + "»: " + v.FirstName + " тепер " + SelfCareLevelNames[after] + " — хворіє легше і може лікувати рідних", v.Position);
        }

        /// <summary>Damage per hour of illness (HourlyHealth): knowledge and a working remedy slow it down.</summary>
        float IllnessDamage(SettlementData s, VillagerData v, float med)
        {
            float skill = SelfCareSkill(s, v);
            bool treated = v.TreatedUntil > _clock.State.TotalMinutes;
            return 2.2f * med * (1f - 0.35f * skill) * (treated ? 0.8f - 0.35f * skill : 1f);   // a beginner's remedy helps a little, a healer's a lot
        }

        /// <summary>Chance per hour to get well on one's own (HourlyHealth).</summary>
        float RecoveryChance(SettlementData s, VillagerData v, float med)
        {
            float skill = SelfCareSkill(s, v);
            bool treated = v.TreatedUntil > _clock.State.TotalMinutes;
            return (0.03f + 0.04f * skill + (treated ? 0.02f : 0f)) / Mathf.Max(0.1f, med);
        }

        void ClearSelfCare()
        {
            foreach (var kv in _selfCare) if (kv.Value.Pot != null) Destroy(kv.Value.Pot);
            _selfCare.Clear();
        }
    }
}
