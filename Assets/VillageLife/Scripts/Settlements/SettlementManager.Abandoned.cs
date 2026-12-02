using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 14: empty settlements. A village whose people all died or left stands abandoned: neighbours come to
    /// plunder its stores, its houses fall into ruin one by one, and after a while the ruins vanish. A crowded
    /// neighbour may send a family to move in and bring it back to life. The god can wipe an empty settlement off
    /// the planet at once from the settlement list: a huge meteor falls on it.
    /// </summary>
    public sealed partial class SettlementManager
    {
        const float LootReach = 260f;

        /// <summary>Stage 27: a living village within reach (its people would bury the dead of an emptied one).</summary>
        bool HasNeighbour27(SettlementRuntime rt, float reach)
        {
            float R = _planet.Data.Radius;
            foreach (var o in _runtimes)
                if (o != rt && o.Population > 0 && !o.Data.Erased && SphericalMath.ArcDistance(o.Data.Center, rt.Data.Center, R) < reach) return true;
            return false;
        }

        void DailyAbandoned(int day)
        {
            float R = _planet.Data.Radius;
            for (int i = 0; i < _runtimes.Count; i++)
            {
                var rt = _runtimes[i];
                var s = rt.Data;
                if (s.Erased || s.EraseQueued) continue;
                if (rt.Population > 0) { s.AbandonedDay = -1; continue; }
                if (s.AbandonedDay < 0)
                {
                    s.AbandonedDay = day;
                    if (s.Deaths > 0 || s.Births > 0) Notifications.Post("«" + s.Name + "» спорожніло: хати стоять покинуті. Його можна закрити в списку поселень (×).", s.Center);
                    continue;
                }
                int age = day - s.AbandonedDay;
                // Stage 26: the bodies left in an emptied village are buried (by the neighbours) the next day: they never
                // vanish, and whoever moves in later does not find a village full of the dead
                if (age >= 1 && s.Corpses != null && s.Corpses.Count > 0 && HasNeighbour27(rt, LootReach))   // Stage 27: with nobody near, the bodies decay
                {
                    int buried = QuietBurials26(rt);
                    if (buried > 0) Notifications.Post("Покійних спорожнілого «" + s.Name + "» поховали на його кладовищі (" + buried + ")", s.HasCemetery ? s.Cemetery : s.Center);
                }
                SettlementRuntime near = null;
                float best = LootReach;
                foreach (var o in _runtimes)
                {
                    if (o == rt || o.Population == 0 || o.Data.Erased) continue;
                    float d = SphericalMath.ArcDistance(o.Data.Center, s.Center, R);
                    if (d < best) { best = d; near = o; }
                }
                // Stage 82 (report 092315): if an abandoned settlement sits close to a living neighbour (within MergeReach6B),
                // automatically absorb it after 1 day so its buildings, land & cemeteries join the neighbour (e.g. Ivanivka -> Landing)
                // instead of lingering as an empty ghost town!
                if (age >= 1 && near != null && !s.OnWater && !near.Data.OnWater &&
                    near.Data.SpeciesId == s.SpeciesId && best <= MergeReach6B(near.Data) &&
                    !WarbandsInvolve6B(near.Data) && !WarbandsInvolve6B(s))
                {
                    string oldName = s.Name;
                    MergeSettlements6B(near.Data, s, false);
                    Notifications.Post(Loc.T(
                        "«" + near.Data.Name + "» приєднало спорожніле сусіднє поселення «" + oldName + "» — його будівлі та землі тепер належать їм!",
                        "«" + near.Data.Name + "» absorbed the abandoned neighbour «" + oldName + "» — its buildings and lands are now theirs!"),
                        near.Data.Center);
                    continue;
                }
                // plunder
                var st = s.Stock;
                float goods = st.Food + st.Wood + st.Stone + st.Wool;
                if (near != null && goods > 3f && _rng.NextDouble() < 0.6)
                {
                    float food = st.Food * 0.5f, wood = st.Wood * 0.5f, stone = st.Stone * 0.5f;
                    st.Berries *= 0.5f; st.Fish *= 0.5f; st.Meat *= 0.5f; st.Milk *= 0.5f; st.Eggs *= 0.5f;
                    st.Wood -= wood; st.Stone -= stone;
                    near.Stock.Berries += food; near.Stock.Wood += wood; near.Stock.Stone += stone;
                    Notifications.Post("Люди з «" + near.Data.Name + "» розграбували покинуте «" + s.Name + "»: їжа " + food.ToString("0") +
                                       ", деревина " + wood.ToString("0") + (stone >= 1f ? ", камінь " + stone.ToString("0") : ""), s.Center);
                }
                // a crowded neighbour moves in
                if (age >= 2 && near != null && near.Population >= 10 && UsableHomes(s) > 0 &&
                    (near.Data.Beds < near.Population + 2 || _rng.NextDouble() < 0.25) && _rng.NextDouble() < 0.35)
                {
                    if (Resettle(near, rt)) continue;
                }
                // the houses fall into ruin
                if (age >= 4)
                {
                    foreach (var b in s.Buildings)
                    {
                        if (b == null || b.Burned || !b.Usable || _rng.NextDouble() > 0.5) continue;
                        b.Burned = true;
                        b.Level = 0;
                        b.TargetLevel = 1;
                        b.WoodDelivered = 0f;
                        b.WorkDone = 0f;
                        b.Residents.Clear();
                        break;
                    }
                }
                bool ruined = true;
                foreach (var b in s.Buildings) if (b != null && !b.Burned) { ruined = false; break; }
                if (age >= 18 || (age >= 8 && ruined && s.Stock.Food + s.Stock.Wood < 2f)) DoErase(rt, false);
            }
        }

        static int UsableHomes(SettlementData s)
        {
            int n = 0;
            foreach (var b in s.Buildings) if (b != null && b.Type == BuildingType.Hut && b.Usable && !b.Burned) n++;
            return n;
        }

        /// <summary>A family (a couple with their children, or a few young adults) of a crowded village moves into the empty one.</summary>
        bool Resettle(SettlementRuntime from, SettlementRuntime to)
        {
            var movers = new List<VillagerData>();
            foreach (var v in from.Residents)
            {
                if (!v.Alive || v.Possessed || v.Carried || v.Undertaker || v.Brawling || v.CampaignId != 0 || v.Id == from.Data.LeaderId) continue;
                if (SpeciesRegistry.Get(v.SpeciesId).StageOf(v.AgeYears) != LifeStage.Adult) continue;
                var sp = GetVillager(v.SpouseId);
                if (sp == null || sp.SettlementId != from.Data.Id || sp.Id == from.Data.LeaderId) continue;
                movers.Add(v);
                movers.Add(sp);
                foreach (var c in from.Residents)
                    if (c.Alive && c.AgeYears < 16f && (c.MotherId == v.Id || c.FatherId == v.Id || c.MotherId == sp.Id || c.FatherId == sp.Id) && !movers.Contains(c)) movers.Add(c);
                break;
            }
            if (movers.Count == 0) return false;
            if (movers.Count > 7) movers.RemoveRange(7, movers.Count - 7);
            // Stage 26: the newcomers first lay the old dead to rest (quietly, all at once): they came to live, not to dig
            int laid = QuietBurials26(to);
            if (laid > 0) Notifications.Post("Переселенці спершу поховали " + laid + " покійних «" + to.Data.Name + "» на старому кладовищі", to.Data.HasCemetery ? to.Data.Cemetery : to.Data.Center);
            foreach (var v in movers) MoveVillagerTo(v, from, to);
            var s = to.Data;
            s.AbandonedDay = -1;
            s.ExtinctReported = false;
            AssignHomes(to);
            Notifications.Post("Родина " + movers[0].FamilyName + " з «" + from.Data.Name + "» переселилася в покинуте «" + s.Name +
                               "» (" + movers.Count + " люд.) і відроджує його", s.Center);
            return true;
        }

        /// <summary>Stage 14: wipes an empty settlement off the planet (with a huge meteor when asked from the list).</summary>
        public bool EraseSettlement(SettlementData s, bool meteor, out string message)
        {
            message = null;
            var rt = s != null ? GetRuntime(s.Id) : null;
            if (rt == null || s.Erased || s.EraseQueued) { message = "Цього поселення вже немає"; return false; }
            if (rt.Population > 0) { message = "У «" + s.Name + "» ще живуть люди"; return false; }
            var powers = GameRoot.Instance != null ? GameRoot.Instance.Powers : null;
            if (meteor && powers != null)
            {
                s.EraseQueued = true;
                powers.LaunchMeteor(s.Center, 3f, () => DoErase(rt, true));
                message = "На покинуте «" + s.Name + "» падає величезний метеорит...";
                return true;
            }
            DoErase(rt, false);
            return true;
        }

        /// <summary>
        /// Stage 40 (report «звязки з іншими поселеннями яких уже не має бути»): an erased village stayed in every
        /// neighbour's contacts, alliances, truces, grievances and tribute, so the world map kept drawing lines to it.
        /// </summary>
        void ForgetContacts40(SettlementData gone)
        {
            if (gone == null) return;
            foreach (var o in _settlements)
            {
                if (o == null || o == gone) continue;
                if (o.Contacts != null)
                    for (int i = o.Contacts.Count - 1; i >= 0; i--)
                    {
                        if (o.Contacts[i] != gone.Id) continue;
                        o.Contacts.RemoveAt(i);
                        if (o.ContactRelations != null && i < o.ContactRelations.Count) o.ContactRelations.RemoveAt(i);
                        if (o.ContactQuarrel != null && i < o.ContactQuarrel.Count) o.ContactQuarrel.RemoveAt(i);
                    }
                o.Allies?.RemoveAll(id => id == gone.Id);
                o.Truces?.RemoveAll(t => t == null || t.OtherId == gone.Id);
                o.Grievances?.RemoveAll(g => g == null || g.OtherId == gone.Id);
                o.Wars?.RemoveAll(w => w == null || w.EnemyId == gone.Id);
                if (o.TributeTo == gone.Id) { o.TributeTo = -1; o.TributeUntilDay = -1; }
            }
            gone.Contacts?.Clear();
            gone.ContactRelations?.Clear();
            gone.ContactQuarrel?.Clear();
            gone.Allies?.Clear();
            gone.Truces?.Clear();
            gone.Grievances?.Clear();
            gone.Wars?.Clear();
            gone.TributeTo = -1;
        }

        void DoErase(SettlementRuntime rt, bool meteor)
        {
            var s = rt.Data;
            if (s.Erased) return;
            if (rt.Population > 0) { s.EraseQueued = false; return; }   // people moved in meanwhile
            HandOverDead26(rt, meteor);   // Stage 26: bodies buried, the cemetery stays (with the nearest living village)
            if (meteor) MeteorWipeYardsAround29(s.Center, Mathf.Max(rt.Radius, s.Radius) * 1.6f + 10f);   // Stage 29: the meteor takes them
            foreach (var b in s.Buildings)
            {
                if (b == null) continue;
                WrathState.FireUntil.Remove(b.Id);
                WrathState.FireStarted.Remove(b.Id);
                if (_wrathFires.TryGetValue(b.Id, out var fx) && fx != null) Destroy(fx.gameObject);
                _wrathFires.Remove(b.Id);
                _buildingViews.Remove(b.Id);
            }
            s.Buildings.Clear();
            EnsureFuneralLists(s);
            for (int i = s.Corpses.Count - 1; i >= 0; i--) RemoveCorpse(s, s.Corpses[i]);   // only when nobody at all is left alive
            if (s.Graves.Count == 0)   // Stage 26: a cemetery with graves outlives its village (see HandOverDead26)
            {
                for (int k = 0; k < 64; k++) _cemeteryViews.Remove(s.Id * 64 + k);
                s.HasCemetery = false;
                s.InheritedYards.Clear();
            }
            s.MoreCemeteries.Clear();
            s.HasPasture = false;
            if (_pastureViews.TryGetValue(s.Id, out var pv) && pv != null) Destroy(pv);
            _pastureViews.Remove(s.Id);
            if (_roadViews.TryGetValue(s.Id, out var road) && road != null) Destroy(road);
            _roadViews.Remove(s.Id);
            _roadSignature.Remove(s.Id);
            s.Stock.Berries = s.Stock.Fish = s.Stock.Wood = s.Stock.Stone = s.Stock.Meat = s.Stock.Milk = s.Stock.Eggs = s.Stock.Wool = 0f;
            ClearErasedRoot30(rt, meteor);   // Stage 30: the root stays (empty, with its nature); see SettlementManager.Stage30
            // Stage 29: the decks and piers of a village on the water go with it (they were left as invisible walkable planks)
            Walkways.RemoveOwner(s.Id);
            _deckViews.Remove(s.Id);
            VillageLife.Villagers.AI.Pathfinder.ForgetAll();
            // Stage 30: the nature of the place stays registered (seasons, reload give the same trees)
            if (meteor) AnimalsKilled(s.Center, s.Radius + 10f);
            ForgetGroves40(s);      // Stage 40
            ForgetContacts40(s);    // Stage 40: no lines, alliances or tribute towards a village that is gone
            s.Erased = true;
            s.EraseQueued = false;
            _roadsDirty = true;
            Notifications.Post(meteor ? "Величезний метеорит стер покинуте «" + s.Name + "» з лиця планети"
                                      : "Руїни «" + s.Name + "» поросли травою й зникли", s.Center);
        }
    }
}
