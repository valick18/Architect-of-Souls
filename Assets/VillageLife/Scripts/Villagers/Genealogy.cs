using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Villagers
{
    /// <summary>Stage 28: one union of a person (marriage or love), from the day it began to the day it ended.</summary>
    [Serializable]
    public sealed class PartnerRecord
    {
        public int PartnerId = -1;
        public bool Married;
        public int FromDay;
        /// <summary>-1 while the union lasts.</summary>
        public int ToDay = -1;
        /// <summary>"смерть", "розлучення", "розлука" (empty while it lasts).</summary>
        public string EndReason = "";
    }

    /// <summary>
    /// Stage 28: everything the family tree needs to know about one person, alive or long dead: name, sex, race, birth
    /// and death, parents, children and every union. Kept for ever (saved with the game), so the tree shows ancestors
    /// whose bodies are long gone.
    /// </summary>
    [Serializable]
    public sealed class PersonRecord
    {
        public int Id = -1;
        public string FirstName = "", FamilyName = "";
        public bool Female;
        public string SpeciesId = "human";
        public int BornDay;
        public float BornAge;            // age when the record began (founders created grown up)
        public int DiedDay = -1;
        public float AgeAtDeath = -1f;
        public string DeathCause = "";
        public bool Vanished;
        public int MotherId = -1, FatherId = -1;
        public int Generation = 1;
        public int SettlementId = -1;
        public string SettlementName = "";
        public bool CreatedByGod;
        public Appearance Look;
        public List<int> Children = new List<int>();
        public List<PartnerRecord> Partners = new List<PartnerRecord>();

        public string FullName => string.IsNullOrEmpty(FamilyName) ? FirstName : FirstName + " " + FamilyName;
        public bool Alive => DiedDay < 0;
    }

    /// <summary>
    /// Stage 28: the genealogy of the planet — an information system of the history of the population. It records
    /// births (both parents, both ways), unions and their ends, deaths and returns from the dead, without duplicates,
    /// and builds the relations (parents, children, brothers and sisters, grandparents, great-grandparents,
    /// grandchildren, uncles and aunts, cousins, nephews, partners) from the ids. It never decides who may marry or have
    /// children (SocialUtil.CanCourt does not ask it). Saved with the game (SaveGame.Genealogy).
    /// </summary>
    public static class GenealogyBook
    {
        static readonly Dictionary<int, PersonRecord> _byId = new Dictionary<int, PersonRecord>();
        public static int Count => _byId.Count;

        public static PersonRecord Get(int id) => id >= 0 && _byId.TryGetValue(id, out var p) ? p : null;

        public static void Clear() => _byId.Clear();

        public static List<PersonRecord> Capture() => new List<PersonRecord>(_byId.Values);

        public static void Restore(List<PersonRecord> list)
        {
            _byId.Clear();
            if (list == null) return;
            foreach (var p in list)
            {
                if (p == null || p.Id < 0) continue;
                if (p.Children == null) p.Children = new List<int>();
                if (p.Partners == null) p.Partners = new List<PartnerRecord>();
                _byId[p.Id] = p;
            }
        }

        static PersonRecord Ensure(int id)
        {
            if (id < 0) return null;
            if (!_byId.TryGetValue(id, out var p)) { p = new PersonRecord { Id = id }; _byId[id] = p; }
            return p;
        }

        static void AddChild(int parentId, int childId)
        {
            if (parentId < 0 || childId < 0 || parentId == childId) return;
            var p = Ensure(parentId);
            if (!p.Children.Contains(childId)) p.Children.Add(childId);
        }

        /// <summary>A living person (born, created, resurrected, loaded): the record is made or brought up to date.</summary>
        public static void Register(VillagerData v, int day, string settlementName)
        {
            if (v == null || v.Id < 0) return;
            var p = Ensure(v.Id);
            bool fresh = string.IsNullOrEmpty(p.FirstName);
            p.FirstName = v.FirstName ?? "";
            p.FamilyName = v.FamilyName ?? "";
            p.Female = v.Gender == Gender.Female;
            p.SpeciesId = string.IsNullOrEmpty(v.SpeciesId) ? "human" : v.SpeciesId;
            if (fresh || p.BornDay == 0) { p.BornDay = v.BornDay; p.BornAge = Mathf.Max(0f, v.AgeYears - Mathf.Max(0, day - v.BornDay) / Mathf.Max(0.01f, SpeciesRegistry.Get(p.SpeciesId).GameDaysPerYear)); }
            if (v.Alive) { p.DiedDay = -1; p.AgeAtDeath = -1f; p.DeathCause = ""; p.Vanished = false; }
            if (v.MotherId >= 0) p.MotherId = v.MotherId;
            if (v.FatherId >= 0) p.FatherId = v.FatherId;
            p.Generation = Mathf.Max(1, v.Generation);
            p.SettlementId = v.SettlementId;
            if (!string.IsNullOrEmpty(settlementName)) p.SettlementName = settlementName;
            p.CreatedByGod = v.CreatedByGod;
            if (v.Appearance != null) p.Look = v.Appearance.Clone();
            AddChild(p.MotherId, v.Id);
            AddChild(p.FatherId, v.Id);
            if (v.ChildrenIds != null) foreach (int c in v.ChildrenIds) AddChild(v.Id, c);
            if (v.SpouseId >= 0) BeginUnion(v.Id, v.SpouseId, day, true);
            if (v.LoverId >= 0) BeginUnion(v.Id, v.LoverId, day, false);
        }

        /// <summary>A person known only from old data (a grave, a body, the missing): filled in without overwriting.</summary>
        public static void RegisterDead(VillagerData v, int diedDay, string cause, bool vanished, string settlementName)
        {
            if (v == null || v.Id < 0) return;
            var p = Get(v.Id);
            bool known = p != null && !string.IsNullOrEmpty(p.FirstName);
            if (!known) Register(v, diedDay, settlementName);
            p = Get(v.Id);
            if (p.Alive || !known)
            {
                p.DiedDay = Mathf.Max(0, diedDay);
                p.AgeAtDeath = v.AgeYears;
                p.DeathCause = cause ?? "";
            }
            p.Vanished = p.Vanished || vanished;
        }

        /// <summary>A union begins (no duplicate while one with the same person lasts; a love affair that becomes a marriage is upgraded).</summary>
        public static void BeginUnion(int a, int b, int day, bool married)
        {
            if (a < 0 || b < 0 || a == b) return;
            Union(Ensure(a), b, day, married);
            Union(Ensure(b), a, day, married);
        }

        static void Union(PersonRecord p, int other, int day, bool married)
        {
            foreach (var u in p.Partners)
                if (u.PartnerId == other && u.ToDay < 0) { if (married) u.Married = true; return; }
            p.Partners.Add(new PartnerRecord { PartnerId = other, Married = married, FromDay = day });
        }

        public static void EndUnion(int a, int b, int day, string reason)
        {
            End(Get(a), b, day, reason);
            End(Get(b), a, day, reason);
        }

        static void End(PersonRecord p, int other, int day, string reason)
        {
            if (p == null) return;
            foreach (var u in p.Partners)
                if (u.PartnerId == other && u.ToDay < 0) { u.ToDay = day; u.EndReason = reason ?? ""; }
        }

        /// <summary>A death: the record keeps the day, the age and the cause; every lasting union ends with it.</summary>
        public static void Died(VillagerData v, int day, string cause)
        {
            if (v == null) return;
            var p = Ensure(v.Id);
            if (string.IsNullOrEmpty(p.FirstName)) Register(v, day, null);
            p.DiedDay = day;
            p.AgeAtDeath = v.AgeYears;
            p.DeathCause = cause ?? "";
            foreach (var u in p.Partners)
                if (u.ToDay < 0) { u.ToDay = day; u.EndReason = "смерть"; End(Get(u.PartnerId), v.Id, day, "смерть"); }
        }

        public static void MarkVanished(int id) { var p = Get(id); if (p != null) p.Vanished = true; }

        /// <summary>Daily check of the living: unions that ended without a word (separation, the end of an affair) are closed.</summary>
        public static void Sync(IReadOnlyList<VillagerData> living, int day)
        {
            var alive = new Dictionary<int, VillagerData>();
            foreach (var v in living) if (v != null && v.Alive) alive[v.Id] = v;
            foreach (var v in alive.Values)
            {
                var p = Get(v.Id);
                if (p == null) continue;
                foreach (var u in p.Partners)
                {
                    if (u.ToDay >= 0) continue;
                    if (u.PartnerId == v.SpouseId || u.PartnerId == v.LoverId) continue;
                    var other = Get(u.PartnerId);
                    if (other != null && !other.Alive) { u.ToDay = other.DiedDay; u.EndReason = "смерть"; continue; }
                    if (alive.ContainsKey(u.PartnerId)) { u.ToDay = day; u.EndReason = u.Married ? "розлучення" : "розлука"; }
                }
            }
        }

        // ---------------------------------------------------------------- relations

        public static List<int> Parents(int id)
        {
            var list = new List<int>(2);
            var p = Get(id);
            if (p == null) return list;
            if (p.MotherId >= 0) list.Add(p.MotherId);
            if (p.FatherId >= 0 && p.FatherId != p.MotherId) list.Add(p.FatherId);
            return list;
        }

        public static List<int> Children(int id)
        {
            var p = Get(id);
            var list = new List<int>();
            if (p == null) return list;
            foreach (int c in p.Children) if (c != id && !list.Contains(c)) list.Add(c);
            list.Sort((x, y) => (Get(x) != null ? Get(x).BornDay : 0).CompareTo(Get(y) != null ? Get(y).BornDay : 0));
            return list;
        }

        /// <summary>Brothers and sisters (full and half: at least one shared parent).</summary>
        public static List<int> Siblings(int id)
        {
            var list = new List<int>();
            foreach (int parent in Parents(id))
                foreach (int c in Children(parent))
                    if (c != id && !list.Contains(c)) list.Add(c);
            return list;
        }

        public static bool FullSiblings(int a, int b)
        {
            var pa = Get(a); var pb = Get(b);
            return pa != null && pb != null && pa.MotherId >= 0 && pa.FatherId >= 0 && pa.MotherId == pb.MotherId && pa.FatherId == pb.FatherId;
        }

        /// <summary>The ancestors 'generations' up (1 parents, 2 grandparents, 3 great-grandparents...).</summary>
        public static List<int> Ancestors(int id, int generations)
        {
            var level = new List<int> { id };
            for (int g = 0; g < generations; g++)
            {
                var next = new List<int>();
                foreach (int x in level) foreach (int p in Parents(x)) if (!next.Contains(p)) next.Add(p);
                level = next;
                if (level.Count == 0) break;
            }
            return generations == 0 ? new List<int> { id } : level;
        }

        /// <summary>The descendants 'generations' down (1 children, 2 grandchildren...).</summary>
        public static List<int> Descendants(int id, int generations)
        {
            var level = new List<int> { id };
            for (int g = 0; g < generations; g++)
            {
                var next = new List<int>();
                foreach (int x in level) foreach (int c in Children(x)) if (!next.Contains(c)) next.Add(c);
                level = next;
                if (level.Count == 0) break;
            }
            return level;
        }

        public static List<PartnerRecord> Unions(int id)
        {
            var p = Get(id);
            var list = p != null ? new List<PartnerRecord>(p.Partners) : new List<PartnerRecord>();
            list.Sort((x, y) => x.FromDay.CompareTo(y.FromDay));
            return list;
        }

        /// <summary>The children of a person with one partner (both are their parents).</summary>
        public static List<int> ChildrenWith(int id, int partner)
        {
            var list = new List<int>();
            foreach (int c in Children(id))
            {
                var k = Get(c);
                if (k != null && ((k.MotherId == id && k.FatherId == partner) || (k.FatherId == id && k.MotherId == partner))) list.Add(c);
            }
            return list;
        }

        /// <summary>The relation of 'other' to 'focus' in words ("батько", "сестра", "прабабуся", "двоюрідний брат"...).
        /// Stage 32 (report «Євген … перестав відображатись як син після того як став у шлюбі з Ганною, потрібно щоб
        /// відображало всі родинні звязки»): only the FIRST relation found was named, and a partner always came first, so
        /// a husband who was also an uncle (or a wife who was also a cousin) showed only «чоловік». Now every relation is
        /// named, joined by « · » («чоловік · дядько»), and the family of the partner is named too: «свекор», «свекруха»
        /// (the husband's parents), «тесть», «теща» (the wife's parents), «зять», «невістка» (the partner of a child).</summary>
        public static string RelationName(int focus, int other)
        {
            if (focus == other) return "";
            bool en = VillageLife.Core.Loc.IsEn;
            var o = Get(other);
            bool f = o != null && o.Female;
            var me = Get(focus);
            bool meFemale = me != null && me.Female;
            var roles = new List<string>();
            void Add(string r) { if (!string.IsNullOrEmpty(r) && !roles.Contains(r)) roles.Add(r); }
            if (me != null)
            {
                foreach (var u in me.Partners)
                    if (u.PartnerId == other)
                    {
                        if (en)
                            Add(u.ToDay < 0 ? (u.Married ? (f ? "wife" : "husband") : (f ? "girlfriend" : "boyfriend")) :
                                (u.Married ? (f ? "ex-wife" : "ex-husband") : "ex-partner"));
                        else
                            Add(u.ToDay < 0 ? (u.Married ? (f ? "дружина" : "чоловік") : (f ? "кохана" : "коханий")) :
                                (u.Married ? (f ? "колишня дружина" : "колишній чоловік") : (f ? "колишня кохана" : "колишній коханий")));
                        break;
                    }
            }
            if (Parents(focus).Contains(other)) Add(en ? (f ? "mother" : "father") : (f ? "мати" : "батько"));
            if (Children(focus).Contains(other)) Add(en ? (f ? "daughter" : "son") : (f ? "донька" : "син"));
            if (Siblings(focus).Contains(other))
                Add(en ? ((FullSiblings(focus, other) ? "" : "half-") + (f ? "sister" : "brother"))
                       : ((FullSiblings(focus, other) ? "" : f ? "зведена " : "зведений ") + (f ? "сестра" : "брат")));
            bool ancestor = false;
            if (Ancestors(focus, 2).Contains(other)) { Add(en ? (f ? "grandmother" : "grandfather") : (f ? "бабуся" : "дідусь")); ancestor = true; }
            else if (Ancestors(focus, 3).Contains(other)) { Add(en ? (f ? "great-grandmother" : "great-grandfather") : (f ? "прабабуся" : "прадід")); ancestor = true; }
            else for (int g = 4; g <= 8 && !ancestor; g++) if (Ancestors(focus, g).Contains(other)) { Add(en ? (Repeat("great-", g - 2) + (f ? "grandmother" : "grandfather")) : (Repeat("пра", g - 2) + (f ? "бабуся" : "дід"))); ancestor = true; }
            if (Descendants(focus, 2).Contains(other)) Add(en ? (f ? "granddaughter" : "grandson") : (f ? "онука" : "онук"));
            else if (Descendants(focus, 3).Contains(other)) Add(en ? (f ? "great-granddaughter" : "great-grandson") : (f ? "правнучка" : "правнук"));
            foreach (int parent in Parents(focus))
            {
                if (Siblings(parent).Contains(other)) Add(en ? (f ? "aunt" : "uncle") : (f ? "тітка" : "дядько"));
                foreach (int aunt in Siblings(parent)) if (Children(aunt).Contains(other)) Add(en ? "cousin" : (f ? "двоюрідна сестра" : "двоюрідний брат"));
            }
            foreach (int sib in Siblings(focus)) if (Children(sib).Contains(other)) Add(en ? (f ? "niece" : "nephew") : (f ? "племінниця" : "племінник"));
            foreach (int c in Children(focus))
            {
                var k = Get(c);
                if (k != null) foreach (var u in k.Partners) if (u.PartnerId == other && u.Married) Add(en ? (f ? "daughter-in-law" : "son-in-law") : (f ? "невістка" : "зять"));
            }
            if (me != null)
                foreach (var u in me.Partners)
                {
                    if (u == null || !u.Married || u.PartnerId < 0) continue;
                    if (Parents(u.PartnerId).Contains(other))
                        Add(en ? (f ? "mother-in-law" : "father-in-law") : (meFemale ? (f ? "свекруха" : "свекор") : (f ? "теща" : "тесть")));
                }
            foreach (int parent in Parents(focus))
            {
                var pr = Get(parent);
                if (pr != null)
                    foreach (var u in pr.Partners)
                        if (u != null && u.Married && u.PartnerId == other && !Parents(focus).Contains(other)) Add(en ? (f ? "stepmother" : "stepfather") : (f ? "мачуха" : "вітчим"));
                foreach (int aunt in Siblings(parent))
                {
                    var ar = Get(aunt);
                    if (ar != null) foreach (var u in ar.Partners) if (u != null && u.Married && u.PartnerId == other) Add(en ? (f ? "aunt" : "uncle") : (f ? "тітка" : "дядько"));
                }
                foreach (int gp in Parents(parent))
                {
                    if (Siblings(gp).Contains(other)) Add(en ? (f ? "great-aunt" : "great-uncle") : (f ? "двоюрідна бабуся" : "двоюрідний дід"));
                    foreach (int ga in Siblings(gp)) if (Children(ga).Contains(other)) Add(en ? "first cousin once removed" : (f ? "двоюрідна тітка" : "двоюрідний дядько"));
                }
                foreach (int aunt in Siblings(parent))
                    foreach (int cousin in Children(aunt))
                        if (Children(cousin).Contains(other)) Add(en ? "first cousin once removed" : (f ? "двоюрідна племінниця" : "двоюрідний племінник"));
            }
            if (me != null)
                foreach (var u in me.Partners)
                {
                    if (u == null || !u.Married || u.PartnerId < 0) continue;
                    if (Children(u.PartnerId).Contains(other) && !Children(focus).Contains(other)) Add(en ? (f ? "stepdaughter" : "stepson") : (f ? "падчерка" : "пасинок"));
                    if (Siblings(u.PartnerId).Contains(other)) Add(en ? (f ? "sister-in-law" : "brother-in-law") : (meFemale ? (f ? "зовиця" : "дівер") : (f ? "своячка" : "шурин")));
                }
            foreach (int sib in Siblings(focus))
            {
                var sr = Get(sib);
                if (sr != null) foreach (var u in sr.Partners) if (u != null && u.Married && u.PartnerId == other) Add(en ? (f ? "sister-in-law" : "brother-in-law") : (f ? "невістка" : "зять"));
                foreach (int nep in Children(sib)) if (Children(nep).Contains(other)) Add(en ? (f ? "grandniece" : "grandnephew") : (f ? "внучата племінниця" : "внучатий племінник"));
            }
            foreach (int c in Children(focus))
            {
                var k = Get(c);
                if (k != null)
                    foreach (var u in k.Partners)
                        if (u != null && u.Married && u.PartnerId >= 0 && Parents(u.PartnerId).Contains(other)) Add(en ? "co-parent-in-law" : (f ? "сваха" : "сват"));
                foreach (int gc in Children(c))
                {
                    var g = Get(gc);
                    if (g != null) foreach (var u in g.Partners) if (u != null && u.Married && u.PartnerId == other) Add(en ? (f ? "granddaughter-in-law" : "grandson-in-law") : (f ? "дружина онука" : "чоловік онуки"));
                }
            }
            if (roles.Count == 0) return en ? "relative" : (f ? "родичка" : "родич");
            return string.Join(" · ", roles);
        }

        static string Repeat(string s, int n) { var r = ""; for (int i = 0; i < n; i++) r += s; return r; }
    }
}
