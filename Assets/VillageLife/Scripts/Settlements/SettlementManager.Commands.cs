using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Direct orders of the god to one villager (context menu, villager panel): go home, eat, rest, talk to a friend,
    /// celebrate, work, explore, study, heal, "everybody to the building site", and renaming.
    /// The villager obeys for about three game hours (VillagerBrain.Command / VillagerData.OrderUntil).
    /// </summary>
    public sealed partial class SettlementManager
    {
        /// <summary>Most builders "Усі на будову!" sends to one site (including those already there).</summary>
        public const int MaxOrderedBuilders = 6;

        /// <summary>Gives a direct order. targetId: node (Eat/Work), villager (Socialize/Heal) or building (Build); -1 = auto.</summary>
        public bool Command(VillagerData v, ActionType a, out string message, int targetId = -1)
        {
            message = null;
            if (v == null || !v.Alive) { message = "Цієї людини вже немає"; return false; }
            var rt = GetRuntime(v.SettlementId);
            if (rt == null) { message = "Поселення не знайдено"; return false; }
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            if (!_brain.Command(v, rt, sp, a, targetId, out string reason))
            {
                message = reason;
                return false;
            }
            message = v.FirstName + ": " + OrderPhrase(v, rt, a);
            return true;
        }

        /// <summary>Order to gather berries, fish or cut wood at the nearest free spot.</summary>
        public bool CommandWork(VillagerData v, ResourceType resource, out string message)
        {
            message = null;
            var rt = v != null ? GetRuntime(v.SettlementId) : null;
            if (rt == null) { message = "Поселення не знайдено"; return false; }
            if (resource == ResourceType.Water) return Command(v, ActionType.Drink, out message);
            var node = rt.FindNode(resource, v.Position, rt.Radius * 4f, v, true) ?? rt.FindNode(resource, v.Position, rt.Radius * 4f, v, false);
            if (node == null)
            {
                message = resource == ResourceType.Berries ? "Поблизу немає ягід" : resource == ResourceType.Fish ? "Поблизу немає місць для риболовлі" : "Поблизу немає дерев";
                return false;
            }
            return Command(v, ActionType.Work, out message, node.Id);
        }

        /// <summary>"Усі на будову!": sends idle teens and adults of the settlement to the site. Returns how many went.</summary>
        public int SendIdleToBuild(BuildingData b)
        {
            if (b == null || !b.UnderConstruction) return 0;
            var rt = GetRuntime(b.SettlementId);
            if (rt == null || rt.GetBuilding(b.Id) == null) return 0;
            if (b.WoodNeeded > 0.01f && rt.Stock.Wood < 1f) return 0;
            int free = MaxOrderedBuilders - b.Builders;
            int sent = 0;
            for (int i = 0; i < rt.Residents.Count && sent < free; i++)
            {
                var v = rt.Residents[i];
                if (!v.Alive || v.Carried || v.Sick || !IsIdle(v)) continue;
                if (v.Action == ActionType.Build && v.TargetBuildingId == b.Id) continue;
                var sp = SpeciesRegistry.Get(v.SpeciesId);
                if (sp.StageOf(v.AgeYears) < LifeStage.Teen || VillagerBrain.HasCriticalNeed(v) || VillagerBrain.HasUrgentNeed(v)) continue;   // Fix pack 3
                if (_brain.Command(v, rt, sp, ActionType.Build, b.Id, out _)) sent++;
            }
            if (sent > 0) b.OrderedByGod = true;
            return sent;
        }

        /// <summary>Not busy with anything important: may be called away by the god.</summary>
        static bool IsIdle(VillagerData v) =>
            v.Action == ActionType.Idle || v.Action == ActionType.Wander || v.Action == ActionType.Rest ||
            v.Action == ActionType.Socialize || v.Action == ActionType.Study || v.Action == ActionType.Play;

        /// <summary>Best friend nearby for "Поговори з ...": highest relationship, then distance; any neighbour if no friends.</summary>
        public VillagerData FindFriendFor(VillagerData v)
        {
            var rt = v != null ? GetRuntime(v.SettlementId) : null;
            if (rt == null) return null;
            VillagerData best = null;
            float bestScore = float.MinValue;
            float r = _planet.Data.Radius;
            foreach (var o in rt.Residents)
            {
                if (o == v || !o.Alive || o.Carried) continue;
                float d = SphericalMath.ArcDistance(v.Position, o.Position, r);
                if (d > rt.Radius * 3f) continue;
                float score = SocialUtil.ValueOf(v, o.Id) + (o.Id == v.SpouseId ? 30f : 0f) - d * 0.5f;
                if (score > bestScore) { bestScore = score; best = o; }
            }
            return best;
        }

        /// <summary>A sick villager the given one could heal (never itself), or null.</summary>
        public VillagerData FindSickFor(VillagerData v)
        {
            var rt = v != null ? GetRuntime(v.SettlementId) : null;
            return rt != null ? rt.FindSick(v, rt.Radius * 6f) : null;
        }

        /// <summary>True while the villager carries out a direct order.</summary>
        public bool IsObeying(VillagerData v) => VillagerBrain.IsObeying(v, _clock.State.TotalMinutes);

        /// <summary>Changes the first name (1-20 characters, letters, apostrophe, hyphen and spaces).</summary>
        public bool RenameVillager(VillagerData v, string newFirstName, out string message)
        {
            message = null;
            if (v == null || !v.Alive) { message = "Цієї людини вже немає"; return false; }
            string name = newFirstName != null ? newFirstName.Trim() : "";
            if (name.Length == 0) { message = "Ім'я не може бути порожнім"; return false; }
            if (name.Length > 20) { message = "Ім'я задовге (до 20 літер)"; return false; }
            foreach (char ch in name)
                if (!char.IsLetter(ch) && ch != '\'' && ch != '’' && ch != '-' && ch != ' ') { message = "Ім'я може містити лише літери"; return false; }
            name = char.ToUpperInvariant(name[0]) + name.Substring(1);
            if (name == v.FirstName) return false;
            string old = v.FirstName;
            v.FirstName = name;
            _names.Reserve(v.FullName);
            message = "За волею бога " + old + " тепер зветься " + name;
            return true;
        }

        /// <summary>Fix pack 4: changes the first name and/or the family name (the villager card has a field for each). A
        /// changed part is checked like RenameVillager does: 1-20 letters for the first name, 1-24 for the family name
        /// (letters, apostrophe, hyphen, spaces; the first letter is made capital); an unchanged part is kept as it is.
        /// Only this person is renamed: the spouse, children and the rest of the family keep their family name; children
        /// born later take the father's family name as it is at their birth, a wedding still gives the wife the husband's.</summary>
        public bool RenameVillagerFull(VillagerData v, string newFirstName, string newFamilyName, out string message)
        {
            message = null;
            if (v == null || !v.Alive) { message = "Цієї людини вже немає"; return false; }
            string oldFirst = v.FirstName ?? "", oldFamily = v.FamilyName ?? "";
            string first = newFirstName != null ? newFirstName.Trim() : "";
            string family = newFamilyName != null ? newFamilyName.Trim() : "";
            if (first != oldFirst && !CheckPersonName(ref first, 20, "Ім'я", "Ім'я задовге (до 20 літер)", out message)) return false;
            if (family != oldFamily && !CheckPersonName(ref family, 24, "Прізвище", "Прізвище задовге (до 24 літер)", out message)) return false;
            if (first == oldFirst && family == oldFamily) return false;
            string oldFull = v.FullName;
            v.FirstName = first;
            v.FamilyName = family;
            if (family != oldFamily) v.FamilyNameByGod33 = true;   // Stage 33: the village never renames it by trade
            _names.Reserve(v.FullName);
            SyncStatueNames68(v);   // Stage 68 (report 224703): update hero's memorial statue name immediately
            message = family == oldFamily ? "За волею бога " + oldFirst + " тепер зветься " + first
                                          : "За волею бога " + oldFull + " тепер зветься " + v.FullName;
            return true;
        }

        /// <summary>Fix pack 4: the checks of a first or family name (what = «Ім'я» / «Прізвище»); capitalises the first letter.</summary>
        static bool CheckPersonName(ref string name, int maxLength, string what, string tooLong, out string message)
        {
            message = null;
            if (name.Length == 0) { message = what + " не може бути порожнім"; return false; }
            if (name.Length > maxLength) { message = tooLong; return false; }
            foreach (char ch in name)
                if (!char.IsLetter(ch) && ch != '\'' && ch != '’' && ch != '-' && ch != ' ') { message = what + " може містити лише літери"; return false; }
            name = char.ToUpperInvariant(name[0]) + name.Substring(1);
            return true;
        }

        string OrderPhrase(VillagerData v, SettlementRuntime rt, ActionType a)
        {
            switch (a)
            {
                case ActionType.Sleep: return v.HomeBuildingId >= 0 ? "іде додому відпочивати" : "іде спати до вогнища";
                case ActionType.Eat: return "іде поїсти";
                case ActionType.Drink: return "іде напитися води";
                case ActionType.Rest: return "відпочиває";
                case ActionType.Socialize:
                    var p = rt.GetVillager(v.PartnerId);
                    return "іде поговорити" + (p != null ? " з " + p.FirstName : "");
                case ActionType.Celebrate: return rt.Data.IsFestival ? "приєднується до свята" : "влаштовує маленьке свято біля вогнища";
                case ActionType.Work:
                    var n = rt.GetNode(v.TargetNodeId);
                    if (n == null) return "іде працювати";
                    return n.Type == ResourceType.Berries ? "іде збирати ягоди" : n.Type == ResourceType.Fish ? "іде рибалити" : "іде рубати дерево";
                case ActionType.Build:
                    var b = rt.GetBuilding(v.TargetBuildingId);
                    return "іде на будову" + (b != null ? ": " + b.Name : "");
                case ActionType.Explore: return "вирушає досліджувати околиці";
                case ActionType.Study: return "навчається біля вогнища";
                case ActionType.Heal:
                    var s = rt.GetVillager(v.PartnerId);
                    return "іде лікувати" + (s != null ? " " + s.FirstName : " хворого");
                case ActionType.Play: return "біжить гратися";
                case ActionType.Flee: return "ховається вдома";
                case ActionType.Wander: return "іде прогулятися";
                default: return "слухається";
            }
        }
    }
}
