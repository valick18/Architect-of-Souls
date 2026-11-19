using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 23: the god's hand over good and evil, youth, and where people live.
    /// Bless (health, joy, inspiration), punish (misfortune and illness) or strike with lightning a person from the
    /// window «Добро і зло» or the card; give back years of life (rejuvenation); move a person with the family to
    /// any village the god points at, or let them found a new settlement on the chosen spot. Everything goes to the
    /// life story and the journal of the god's interventions.
    /// </summary>
    public sealed partial class SettlementManager
    {
        public const float RejuvenateYears = 15f;

        static string Ending(VillagerData v, string male, string female) => v.Gender == Gender.Female ? female : male;

        void Glow(VillagerData v, Color c)
        {
            Vector3 at = _planet.TryGetGround(v.Position, out var g, out _) ? g : _planet.ApproxSurfacePoint(v.Position);
            DivineEffect.Beam(at, v.Position.normalized, c, 1.6f, 30f, 2f);
        }

        /// <summary>Kindest first: (people, settlement filter or -1, max). Wicked: by misdeeds.</summary>
        public List<VillagerData> KindestPeople(int settlementId, int max)
        {
            var list = new List<VillagerData>();
            foreach (var v in _villagerList)
                if (v != null && v.Alive && v.GoodDeeds > 0 && Karma.Score(v) > 0 && (settlementId < 0 || v.SettlementId == settlementId)) list.Add(v);
            list.Sort((a, b) => b.GoodDeeds != a.GoodDeeds ? b.GoodDeeds.CompareTo(a.GoodDeeds) : a.Misdeeds.CompareTo(b.Misdeeds));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        public List<VillagerData> WickedPeople(int settlementId, int max)
        {
            var list = new List<VillagerData>();
            foreach (var v in _villagerList)
                if (v != null && v.Alive && v.Misdeeds > 0 && (settlementId < 0 || v.SettlementId == settlementId)) list.Add(v);
            list.Sort((a, b) => b.Misdeeds != a.Misdeeds ? b.Misdeeds.CompareTo(a.Misdeeds) : a.GoodDeeds.CompareTo(b.GoodDeeds));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        public bool GodBless(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.Alive) { message = "Цієї людини вже немає"; return false; }
            v.Health = 100f;
            v.Sick = false;
            v.SickHours = 0f;
            v.Happiness = Mathf.Min(100f, v.Happiness + 30f);
            for (int i = 0; i < NeedInfo.Count; i++) v.Needs[i] = Mathf.Min(100f, v.Needs[i] + 40f);
            v.InspiredUntil = System.Math.Max(v.InspiredUntil, NowMinutes + 2 * 24 * 60);
            var rt = GetRuntime(v.SettlementId);
            if (rt != null)
                foreach (var o in rt.Residents)
                    if (o != v && o.Alive && SocialUtil.ValueOf(o, v.Id) > -30f) SocialUtil.Change(o, v, 5f);
            Glow(v, new Color(1f, 0.88f, 0.45f, 0.85f));
            VillagerView.Play(v.Id, Gesture.Cheer, 0f);
            message = v.FirstName + " благословен" + Ending(v, "ий", "а") + ": здоров'я, радість і натхнення на два дні, сусіди шанують " + Ending(v, "його", "її");
            Deed(v, "благословення для " + v.FullName, message);
            return true;
        }

        /// <summary>Misfortune: pain, illness and sorrow (nobody dies of it); the others see the god's judgement.</summary>
        public bool GodPunish(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.Alive) { message = "Цієї людини вже немає"; return false; }
            v.Health = Mathf.Max(10f, v.Health - 35f);
            v.Sick = true;
            v.SickHours = 0f;
            v.Happiness = Mathf.Max(0f, v.Happiness - 40f);
            v.InspiredUntil = 0;
            v.PardonedUntil = 0;
            ReactToGodWill(GetRuntime(v.SettlementId), v, false);
            Glow(v, new Color(0.45f, 0.2f, 0.6f, 0.85f));
            VillagerView.Play(v.Id, Gesture.Cower, 0f);
            message = v.FirstName + " покаран" + Ending(v, "ий", "а") + " богом: хвороба, біль і журба" + (v.Misdeeds > 0 ? " — за провини (" + v.Misdeeds + ")" : "");
            Deed(v, "кара для " + v.FullName, message);
            return true;
        }

        /// <summary>The heaviest punishment: lightning into this very person (may kill).</summary>
        public bool GodSmitePerson(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.Alive) { message = "Цієї людини вже немає"; return false; }
            if (v.Possessed) { message = "Ви зараз у тілі цієї людини"; return false; }
            Vector3 at = WrathGround(v.Position);
            DivineEffect.Lightning(at, v.Position);
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, at);
            string who = v.FullName;
            bool died = WrathHurt(v, 0.5f, "божої кари (блискавка)") >= 10f;
            WrathFrighten(v.Position, 12f, 10f);
            message = "Блискавка влучила в " + who + " — " + (died ? WrathText.Died(v.Gender == Gender.Female) : WrathText.Wounded(v.Gender == Gender.Female));
            Deed(v, "блискавка в " + who, message);
            return true;
        }

        /// <summary>Gives back years of life: an elder becomes a grown-up again (never younger than a young adult).</summary>
        public bool GodRejuvenate(VillagerData v, out string message)
        {
            message = null;
            if (v == null || !v.Alive) { message = "Цієї людини вже немає"; return false; }
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            float youngest = sp.AdultAge + 2f;
            if (v.AgeYears <= youngest + 0.5f) { message = v.FirstName + " і так молод" + Ending(v, "ий", "а") + ": молодити немає куди"; return false; }
            float before = v.AgeYears;
            v.AgeYears = Mathf.Max(youngest, v.AgeYears - RejuvenateYears);
            float given = before - v.AgeYears;
            v.YearsGiven += given;
            v.Health = 100f;
            v.Sick = false;
            v.SickHours = 0f;
            v.Happiness = Mathf.Min(100f, v.Happiness + 20f);
            if (v.Gender == Gender.Female && v.AgeYears < sp.FertileMaxAge) v.BirthCooldownYears = 0f;
            Glow(v, new Color(0.55f, 1f, 0.75f, 0.85f));
            VillagerView.Play(v.Id, Gesture.Cheer, 0f);
            message = v.FirstName + " помолодша" + Ending(v, "в", "ла") + " на " + Mathf.RoundToInt(given) + " р. — тепер " + Mathf.FloorToInt(v.AgeYears) + " (було " + Mathf.FloorToInt(before) + ")";
            Deed(v, "молодість для " + v.FullName, message);
            return true;
        }

        /// <summary>
        /// The god moves the person (with the spouse and the under-age children) to the clicked place: into the village
        /// there (a free home if there is one), or, foundNew, they found a new settlement on that very spot.
        /// </summary>
        public bool GodRelocate(VillagerData v, Vector3 dir, bool foundNew, out string message)
        {
            message = null;
            var rt = v != null ? GetRuntime(v.SettlementId) : null;
            if (v == null || !v.Alive || rt == null) { message = "Цієї людини вже немає"; return false; }
            dir.Normalize();
            if (_planet.Data.IsWater(dir)) { message = "Тут вода: оберіть суходіл";  return false; }
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            if (sp.IsInfant(v.AgeYears)) { message = "Немовля не розлучають з матір'ю: переселіть матір"; return false; }
            if (v.Possessed || v.CampaignId != 0 || v.Undertaker) { message = v.FirstName + " зараз не може покинути поселення"; return false; }
            var head = HeadOf(rt, v);
            var family = head != null ? HouseholdOf(rt, head) : new List<VillagerData> { v };
            if (!family.Contains(v)) family.Insert(0, v);
            for (int i = family.Count - 1; i >= 0; i--)
                if (family[i] != v && (family[i].Possessed || family[i].CampaignId != 0 || family[i].Undertaker)) family.RemoveAt(i);
            string who = family.Count > 1 ? v.FirstName + " з родиною (" + family.Count + " осіб)" : v.FirstName;

            if (foundNew)
            {
                if (IsMinor(v)) { message = v.FirstName + " ще дитина і не може заснувати поселення"; return false; }
                if (!CanFoundAt(dir, out string reason)) { message = reason; return false; }
                var colony = CreateSettlement(dir, null, sp);
                foreach (var m in family)
                {
                    if (rt.Data.LeaderId == m.Id) rt.Data.LeaderId = -1;
                    MoveVillagerTo(m, rt, colony);
                    AddHistory(m, _clock.State.Day, "за волею бога заснував(ла) «" + colony.Data.Name + "»");
                }
                colony.Data.LeaderId = (head ?? v).Id;
                Glow(v, new Color(1f, 0.9f, 0.6f, 0.8f));
                message = who + " за волею бога заснувал" + (family.Count > 1 ? "и" : Ending(v, "", "а")) + " нове поселення «" + colony.Data.Name + "»";
                Deed(v, "нове поселення «" + colony.Data.Name + "»", message);
                return true;
            }

            var target = NearestSettlement(dir, 70f);
            if (target == null) { message = "Тут немає поселення. Щоб поселити людей тут, оберіть «Заснувати поселення»"; return false; }
            var to = GetRuntime(target.Id);
            if (to == null) { message = "Це поселення недоступне"; return false; }
            if (to == rt)
            {
                if (!GodOrderMove(v, dir)) { message = v.FirstName + ": туди неможливо пройти"; return false; }
                message = v.FirstName + " іде туди, куди ви вказали (це й так ї" + Ending(v, "його", "ї") + " поселення)";
                return true;
            }
            int k = 0;
            foreach (var m in family)
            {
                if (rt.Data.LeaderId == m.Id) rt.Data.LeaderId = -1;
                MoveVillagerTo(m, rt, to);
                if (SphericalMath.ArcDistance(dir, to.Camp, _planet.Data.Radius) < to.Radius * 3f)
                {
                    SphericalMath.TangentBasis(dir, out var t1, out var t2);
                    float a = k++ * 2.1f;
                    Vector3 spot = SphericalMath.Rotate(dir, t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a), (k > 1 ? 1.2f : 0f) / _planet.Data.Radius);
                    if (!_planet.Data.IsWater(spot) && !SpeciesRegistry.Get(m.SpeciesId).IsInfant(m.AgeYears)) _brain.PlaceAt(m, to, spot);
                }
                AddHistory(m, _clock.State.Day, "за волею бога переселився(лася) до «" + to.Data.Name + "»");
            }
            AssignHomes(to);
            Glow(v, new Color(1f, 0.9f, 0.6f, 0.8f));
            message = who + " переселил" + (family.Count > 1 ? "ися" : Ending(v, "ся", "ася")) + " до «" + to.Data.Name + "»";
            Deed(v, "переселення до «" + to.Data.Name + "»", message);
            return true;
        }
    }
}
