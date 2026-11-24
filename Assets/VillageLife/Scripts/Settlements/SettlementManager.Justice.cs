using System.Collections.Generic;
using UnityEngine;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.Technologies;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>Stage 18: one entry of the journal of the god's interventions.</summary>
    public sealed class GodDeed
    {
        public int Day;
        public string Who, What, Result;
        public Vector3 Where;
    }

    /// <summary>
    /// Stage 18: justice and the god's hand in people's fates.
    /// The community judges whoever does too much harm (exile, or death in a village with laws for the worst);
    /// a verdict is carried out a day later, so the god can pardon, change or cancel it. An exile leaves: a
    /// neighbour may take him in, otherwise he founds a new settlement alone. The god can also exile, sentence,
    /// pardon, crown a leader, move, teach, heal or strike with illness, clear or stain a name and reconcile
    /// enemies; the god's choice wins over the community's AI for ten days (they grumble or rejoice by character).
    /// Every intervention goes into the person's life story and the god's journal.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const int ExileMisdeeds = 9, DeathMisdeeds = 16;
        /// <summary>Stage 66: Only real serious crimes (thefts, sabotage, brutal assaults, maiming, murder) can trigger exile or execution — never minor pranks!</summary>
        public const int ExileSevereCrimes66 = 3, DeathSevereCrimes66 = 5;
        const double VerdictDelayMinutes = 24 * 60;
        static readonly List<GodDeed> Deeds = new List<GodDeed>();
        public static IReadOnlyList<GodDeed> GodJournal => Deeds;

        /// <summary>Stage 31: the god's journal belongs to one world (a new or loaded game starts it empty).</summary>
        public static void ClearGodDeeds31() => Deeds.Clear();

        double NowMinutes => _clock.State.TotalMinutes;

        public static void AddHistory(VillagerData v, int day, string text)
        {
            if (v == null || string.IsNullOrEmpty(text)) return;
            if (v.History == null) v.History = new List<string>();
            v.History.Add("День " + day + ": " + text);
            if (v.History.Count > 60) v.History.RemoveAt(0);
        }

        void Deed(VillagerData v, string what, string result)
        {
            var d = new GodDeed { Day = _clock.State.Day, Who = v != null ? v.FullName : "—", What = what, Result = result, Where = v != null ? v.Position : Vector3.up };
            Deeds.Add(d);
            if (Deeds.Count > 200) Deeds.RemoveAt(0);
            if (v != null) AddHistory(v, d.Day, "Бог: " + what + (string.IsNullOrEmpty(result) ? "" : " — " + result));
            Notifications.Post("Воля бога: " + what + (string.IsNullOrEmpty(result) ? "" : ". " + result), d.Where);
        }

        /// <summary>The others react to the god's will by their character and their bond with the person.</summary>
        void ReactToGodWill(SettlementRuntime rt, VillagerData v, bool mercy)
        {
            if (rt == null) return;
            foreach (var o in rt.Residents)
            {
                if (o == v || !o.Alive) continue;
                float rel = SocialUtil.ValueOf(o, v.Id);
                float faith = o.Traits != null ? o.Traits.Sociability : 0.5f;
                if (mercy) o.Happiness = Mathf.Clamp(o.Happiness + (rel >= 30f ? 6f : rel <= -30f ? -8f : faith > 0.5f ? 2f : -2f), 0f, 100f);
                else o.Happiness = Mathf.Clamp(o.Happiness + (rel >= 30f ? -8f : rel <= -30f ? 5f : 0f), 0f, 100f);
            }
        }

        // ---------------------------------------------------------------- the community's justice

        void HourlyJustice(SettlementRuntime rt)
        {
            double now = NowMinutes;
            var list = rt.Residents;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var v = list[i];
                if (v == null || !v.Alive || v.Possessed || v.IsCaptive) continue;
                if (v.Verdict == 0)
                {
                    // Stage 66: Fair justice — exile and execution require REAL severe crimes (never silly pranks like a frog in bed!)
                    int law = rt.Data.GodLaw;
                    int exileAt = law == 0 ? ExileSevereCrimes66 + 2 : law == 2 ? Mathf.Max(2, ExileSevereCrimes66 - 1) : ExileSevereCrimes66;
                    int deathAt = law == 0 ? int.MaxValue : law == 2 ? DeathSevereCrimes66 - 1 : DeathSevereCrimes66;
                    if (now < v.PardonedUntil || v.SevereCrimes66 < exileAt || rt.Population < 5) continue;
                    if (rt.Data.LeaderId == v.Id && v.SevereCrimes66 < deathAt) continue;   // a chief is hard to judge
                    bool laws = (TechTree.Has(rt.Data, TechId.Law) || law == 2) && rt.Population >= 8;
                    v.Verdict = laws && v.SevereCrimes66 >= deathAt ? 2 : 1;
                    v.VerdictAt = now + VerdictDelayMinutes;
                    string what = v.Verdict == 2 ? "засудила до страти" : "вирішила вигнати";
                    AddHistory(v, _clock.State.Day, "громада " + what + " за тяжкі злочини (" + v.SevereCrimes66 + ")");
                    Notifications.Post("«" + rt.Data.Name + "»: громада " + what + " " + v.FullName + " за тяжкі злочини. Вирок виконають завтра — бог може втрутитися (картка людини → «Доля»).", v.Position);
                    continue;
                }
                if (now < v.VerdictAt) continue;
                int verdict = v.Verdict;
                v.Verdict = 0;
                if (verdict == 2)
                {
                    AddHistory(v, _clock.State.Day, "страчений за вироком громади");
                    Notifications.Post("«" + rt.Data.Name + "»: вирок виконано — " + v.FullName + " страчено.", v.Position);
                    _brain.Kill(v, rt, "страти за вироком громади");
                }
                else Exile(v, rt, false);
            }
        }

        /// <summary>The exile leaves: a neighbour that thinks well enough of the village takes him in, or he founds his own.</summary>
        public void Exile(VillagerData v, SettlementRuntime rt, bool byGod)
        {
            if (v == null || rt == null || !v.Alive) return;
            if (rt.Data.LeaderId == v.Id) rt.Data.LeaderId = -1;
            SettlementRuntime best = null;
            float bestScore = 0f;
            foreach (var o in _runtimes)
            {
                if (o == rt || o.Population == 0 || o.Data.GodNoExiles) continue;
                float d = SphericalMath.ArcDistance(o.Camp, rt.Camp, _planet.Data.Radius);
                if (d > 450f) continue;
                float rel = RelationBetween(rt.Data, o.Data);
                float score = (rel + 60f) / (1f + d / 120f) - v.Misdeeds * 3f + (float)_rng.NextDouble() * 20f;
                if (score > bestScore) { bestScore = score; best = o; }
            }
            // Stage 65+66+68: Reset local severe-crime verdict counter & grant 14-day grace period in the new home,
            // but KEEP lifetime v.Misdeeds and v.Murders68 on their soul for Afterlife judgment!
            v.SevereCrimes66 = 0;
            v.ConflictTension64 = 0f;
            v.PardonedUntil = System.Math.Max(v.PardonedUntil, NowMinutes + 14.0 * 24.0 * 60.0);
            v.LastMigrationDay65 = _clock != null ? _clock.State.Day : 0;
            v.Happiness = Mathf.Max(0f, v.Happiness - 20f);
            if (best != null)
            {
                MoveVillagerTo(v, rt, best);
                AddHistory(v, _clock.State.Day, "вигнаний із «" + rt.Data.Name + "», прийнятий у «" + best.Data.Name + "»");
                Notifications.Post(v.FullName + " вигнан" + (v.Gender == Gender.Female ? "а" : "ий") + " із «" + rt.Data.Name + "» і знайш" + (v.Gender == Gender.Female ? "ла" : "ов") + " притулок у «" + best.Data.Name + "»", v.Position);
                return;
            }
            Vector3 site = rt.Camp;
            for (int k = 0; k < 24; k++)
            {
                SphericalMath.TangentBasis(rt.Camp, out var t1, out var t2);
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f;
                Vector3 d = SphericalMath.Rotate(rt.Camp, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), (110f + k * 6f) / _planet.Data.Radius);
                if (_planet.Data.IsWater(d) || NearestSettlement(d, 70f) != null) continue;
                site = d;
                break;
            }
            if (site == rt.Camp) { AddHistory(v, _clock.State.Day, "вигнання не вдалося: нікуди йти"); return; }
            var colony = CreateSettlement(site, null, SpeciesRegistry.Get(v.SpeciesId));
            MoveVillagerTo(v, rt, colony);
            AddHistory(v, _clock.State.Day, "вигнаний із «" + rt.Data.Name + "», заснував «" + colony.Data.Name + "»");
            Notifications.Post(v.FullName + ": вигнанець пішов у пущу й заснував нове поселення «" + colony.Data.Name + "»", site);
        }

        float RelationBetween(SettlementData a, SettlementData b)
        {
            EnsureDiplomacy(a);
            int i = ContactIndex(a, b.Id);
            return i >= 0 ? a.ContactRelations[i] : 0f;
        }

        /// <summary>Stage 21: a decision of the god over a whole settlement (laws, priorities, peace) for the journal.</summary>
        public void LogSettlementDeed(SettlementData s, string what, string result)
        {
            var d = new GodDeed { Day = _clock.State.Day, Who = "«" + s.Name + "»", What = what, Result = result, Where = s.Center };
            Deeds.Add(d);
            if (Deeds.Count > 200) Deeds.RemoveAt(0);
            Notifications.Post("Воля бога над «" + s.Name + "»: " + what + (string.IsNullOrEmpty(result) ? "" : ". " + result), s.Center);
        }

        // ---------------------------------------------------------------- the god's hand (villager card -> «Доля»)

        public bool GodPardon(VillagerData v, out string message)
        {
            var rt = GetRuntime(v.SettlementId);
            bool had = v.Verdict != 0;
            v.Verdict = 0;
            v.SevereCrimes66 = 0;
            v.PardonedUntil = NowMinutes + 10 * 24 * 60;
            v.Misdeeds = Mathf.Max(0, v.Misdeeds - 3);
            ReactToGodWill(rt, v, true);
            message = had ? v.FirstName + " помилуван" + (v.Gender == Gender.Female ? "а" : "ий") + ": громада скасувала вирок" : v.FirstName + " під божим захистом: десять днів ніхто не судитиме";
            Deed(v, had ? "помилування " + v.FullName : "захист для " + v.FullName, message);
            return true;
        }

        /// <summary>The god makes the community pass a verdict (1 exile, 2 death): carried out within the hour.</summary>
        public bool GodSentence(VillagerData v, int verdict, out string message)
        {
            v.Verdict = Mathf.Clamp(verdict, 1, 2);
            v.VerdictAt = NowMinutes + 60;
            v.PardonedUntil = 0;
            ReactToGodWill(GetRuntime(v.SettlementId), v, false);
            message = v.FirstName + ": з волі бога громада " + (verdict == 2 ? "засудила до страти" : "вирішила вигнати") + " — вирок за годину";
            Deed(v, (verdict == 2 ? "вирок смерті для " : "вигнання для ") + v.FullName, message);
            return true;
        }

        public bool GodExileNow(VillagerData v, out string message)
        {
            var rt = GetRuntime(v.SettlementId);
            if (rt == null) { message = null; return false; }
            v.Verdict = 0;
            Exile(v, rt, true);
            message = v.FirstName + " покидає «" + rt.Data.Name + "»";
            Deed(v, "негайне вигнання " + v.FullName, message);
            return true;
        }

        public bool GodMakeLeader(VillagerData v, out string message)
        {
            var s = GetSettlement(v.SettlementId);
            if (s == null) { message = null; return false; }
            var old = GetVillager(s.LeaderId);
            s.LeaderId = v.Id;
            v.Verdict = 0;
            message = "«" + s.Name + "»: " + v.FullName + (v.Gender == Gender.Female ? " стала вождинею" : " став вождем") + (old != null && old != v ? " замість " + old.FirstName : "");
            Deed(v, "новий вождь «" + s.Name + "»", message);
            return true;
        }

        public bool GodMoveToNeighbour(VillagerData v, out string message)
        {
            var rt = GetRuntime(v.SettlementId);
            message = null;
            if (rt == null) return false;
            SettlementRuntime best = null;
            float bd = float.MaxValue;
            foreach (var o in _runtimes)
            {
                if (o == rt || o.Population == 0) continue;
                float d = SphericalMath.ArcDistance(o.Camp, rt.Camp, _planet.Data.Radius);
                if (d < bd) { bd = d; best = o; }
            }
            if (best == null) { message = "Поруч немає іншого поселення"; return false; }
            if (rt.Data.LeaderId == v.Id) rt.Data.LeaderId = -1;
            MoveVillagerTo(v, rt, best);
            message = v.FirstName + (v.Gender == Gender.Female ? " переселилася" : " переселився") + " до «" + best.Data.Name + "»";
            Deed(v, "переселення " + v.FullName, message);
            return true;
        }

        public bool GodTeach(VillagerData v, out string message)
        {
            for (int i = 0; i < Jobs.SkillInfo.Count; i++) v.AddXp((Jobs.SkillType)i, 45f);
            message = v.FirstName + " раптом опанував" + (v.Gender == Gender.Female ? "ла" : "") + " ремесла: усі навички зросли";
            Deed(v, "божественне навчання", message);
            return true;
        }

        public bool GodSicken(VillagerData v, out string message)
        {
            v.Sick = true;
            v.SickHours = 0f;
            v.Health = Mathf.Max(20f, v.Health - 20f);
            message = v.FirstName + " занедужав" + (v.Gender == Gender.Female ? "ла" : "");
            Deed(v, "хвороба для " + v.FullName, message);
            return true;
        }

        public bool GodReputation(VillagerData v, bool good, out string message)
        {
            if (good) { v.Misdeeds = 0; v.Verdict = 0; }
            else v.Misdeeds += 3;
            var rt = GetRuntime(v.SettlementId);
            if (rt != null)
                foreach (var o in rt.Residents)
                    if (o != v) SocialUtil.Change(o, v, good ? 10f : -12f);
            message = v.FirstName + (good ? ": громада згадала лише добре, провини забуто" : ": по селу пішли чутки, люди відвертаються");
            Deed(v, good ? "добре ім'я для " + v.FullName : "ганьба для " + v.FullName, message);
            return true;
        }

        public bool GodReconcile(VillagerData v, out string message)
        {
            VillagerData worst = null;
            float wv = -20f;
            if (v.Relationships != null)
                foreach (var r in v.Relationships)
                    if (r != null && r.Value < wv) { var o = GetVillager(r.OtherId); if (o != null && o.Alive) { wv = r.Value; worst = o; } }
            if (worst == null) { message = v.FirstName + " ні з ким не ворогує"; return false; }
            SocialUtil.Change(v, worst, 50f - wv * 0.5f);
            SocialUtil.Change(worst, v, 50f - wv * 0.5f);
            VillagerView.Play(v.Id, Gesture.Handshake, 0f, 0f, worst.Id);
            message = v.FirstName + " і " + worst.FirstName + " помирилися";
            Deed(v, "примирення з " + worst.FirstName, message);
            return true;
        }
    }
}
