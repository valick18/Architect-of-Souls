using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 17: which buttons are locked and why (shown on hover instead of a message after the click), and
    /// the icon of every power, miracle, command, need, skill, profession and resource.
    /// </summary>
    public static class PowerLocks
    {
        // ---------------------------------------------------------------- which settlement the panel talks about

        /// <summary>The settlement the god panel works on: the selected villager's, else the one nearest the camera.</summary>
        public static SettlementData Context()
        {
            var root = GameRoot.Instance;
            if (root == null || root.SettlementSystem == null) return null;
            var sm = root.SettlementSystem;
            var inter = root.Interaction;
            if (inter != null && inter.Selected != null && inter.Selected.Data != null)
            {
                var s = sm.GetSettlement(inter.Selected.Data.SettlementId);
                if (s != null) return s;
            }
            if (root.CameraRig != null)
            {
                var near = sm.NearestSettlement(root.CameraRig.FocusDirection, 260f);
                if (near != null) return near;
            }
            return null;
        }

        // ---------------------------------------------------------------- god powers

        public static BuildingType? BuildingOf(GodPower p)
        {
            switch (p)
            {
                case GodPower.BuildHut: return BuildingType.Hut;
                case GodPower.BuildStore: return BuildingType.Storehouse;
                case GodPower.BuildFarm: return BuildingType.Farm;
                case GodPower.BuildWell: return BuildingType.Well;
                case GodPower.BuildPen: return BuildingType.Pen;
                case GodPower.BuildTower: return BuildingType.Watchtower;
                case GodPower.BuildWorkshop: return BuildingType.Workshop;
                case GodPower.BuildGranary: return BuildingType.Granary;
                case GodPower.BuildShrine: return BuildingType.Shrine;
                case GodPower.BuildSmithy: return BuildingType.Smithy;
                case GodPower.BuildTavern: return BuildingType.Tavern;
                case GodPower.BuildBarn: return BuildingType.Barn;
                case GodPower.BuildMill: return BuildingType.Windmill;
                case GodPower.BuildBakery: return BuildingType.Bakery;
                case GodPower.BuildDairy: return BuildingType.Dairy;
                case GodPower.BuildSmokehouse: return BuildingType.Smokehouse;
                case GodPower.BuildApiary: return BuildingType.Apiary;
                case GodPower.BuildPantry: return BuildingType.Pantry;
                case GodPower.BuildWatermill: return BuildingType.Watermill;
                case GodPower.BuildWinery: return BuildingType.Winery;
                case GodPower.BuildSchool: return BuildingType.School;   // Fix pack 6B
                case GodPower.BuildGarden: return BuildingType.Garden;   // Stage 27
                case GodPower.BuildCoop: return BuildingType.Coop;       // Stage 41
                case GodPower.BuildCastle: return BuildingType.Castle;   // Stage 41
                case GodPower.BuildClayPit: return BuildingType.ClayPit;
                case GodPower.BuildBrickworks: return BuildingType.Brickworks;
                case GodPower.BuildSandQuarry: return BuildingType.SandQuarry;
                case GodPower.BuildGlassworks: return BuildingType.Glassworks;
                case GodPower.BuildSteelMill: return BuildingType.SteelMill;
                case GodPower.BuildConcretePlant: return BuildingType.ConcretePlant;
                case GodPower.BuildWoodYard: return BuildingType.WoodYard;
                case GodPower.BuildMaterialYard: return BuildingType.MaterialYard;
                case GodPower.BuildShipyard: return BuildingType.Shipyard;
                case GodPower.BuildGreenhouse: return BuildingType.Greenhouse;
                case GodPower.BuildHospital: return BuildingType.Hospital;
                case GodPower.BuildLibrary: return BuildingType.Library;
                case GodPower.BuildCopperMine: return BuildingType.CopperMine;
                case GodPower.BuildIronMine: return BuildingType.IronMine;
                case GodPower.BuildGoldSilverMine: return BuildingType.GoldSilverMine;
                case GodPower.BuildMint: return BuildingType.Mint;
            }
            return null;
        }

        /// <summary>Why the power cannot be used here and now (null = it can).</summary>
        public static string Reason(GodPower p, SettlementData s)
        {
            var bt = BuildingOf(p);
            if (bt.HasValue)
            {
                if (s == null) return "Поруч немає поселення: спершу створіть людей (вкладка «Життя») і наблизьте камеру до села.";
                if (!BuildingCatalog.Unlocked(bt.Value, s))
                    return "Заблоковано: у «" + s.Name + "» ще не відкрито потрібну технологію — " + BuildingCatalog.UnlockHint(bt.Value) + ". Дослідіть її у вікні технологій (T).";
            }
            if (p == GodPower.NuclearStrike)
            {
                var root = GameRoot.Instance;
                bool anyNuke = false;
                if (root != null && root.SettlementSystem != null)
                {
                    var all = root.SettlementSystem.Settlements;
                    for (int i = 0; i < all.Count; i++)
                        if (all[i] != null && all[i].Population > 0 && TechTree.Has(all[i], TechId.NuclearWeapons))
                        { anyNuke = true; break; }
                }
                if (!anyNuke)
                    return "Заблоковано: жодне поселення ще не дослідило технологію «Ядерна зброя».";
            }
            if ((p == GodPower.Festival || p == GodPower.FoodGift || p == GodPower.WoodGift || p == GodPower.StoneGift || p == GodPower.Gift30 || p == GodPower.Enlighten ||
                 p == GodPower.Matchmaker || p == GodPower.BlessMarriage || p == GodPower.Divorce || p == GodPower.Demolish) && s == null)   // Fix pack 6
                return "Поруч немає поселення: спершу створіть людей і наблизьте камеру до села.";
            return null;
        }

        public static string IconOf(GodPower p)
        {
            switch (p)
            {
                case GodPower.CreateMan: return "man";
                case GodPower.CreateWoman: return "woman";
                case GodPower.FoodGift: return "food";
                case GodPower.WoodGift: return "wood";
                case GodPower.StoneGift: return "res_stone";
                case GodPower.Gift30: return "food";
                case GodPower.Harvest: return "harvest";
                case GodPower.Rain: return "rain";
                case GodPower.Heal: return "heal";
                case GodPower.Fertility: return "fertility";
                case GodPower.Grow: return "grow";
                case GodPower.Inspire: return "inspire";
                case GodPower.Forest: return "forest";
                case GodPower.Lightning: return "lightning";
                case GodPower.BuildHut: return "hut";
                case GodPower.BuildStore: return "store";
                case GodPower.Festival: return "festival";
                case GodPower.Enlighten: return "enlighten";
                case GodPower.BuildFarm: return "farm";
                case GodPower.BuildWell: return "well";
                case GodPower.RaiseLand: return "raise";
                case GodPower.LowerLand: return "lower";
                case GodPower.CreateLake: return "lake";
                case GodPower.Mountain: return "mountain";
                case GodPower.Warm: return "warm";
                case GodPower.Cool: return "cool";
                case GodPower.Fertile: return "fertile";
                case GodPower.Meteor: return "meteor";
                case GodPower.StrikePerson: return "strike";
                case GodPower.MeteorStrike: return "meteorstrike";
                case GodPower.Fire: return "fire";
                case GodPower.Plague: return "plague";
                case GodPower.Drought: return "drought";
                case GodPower.Earthquake: return "earthquake";
                case GodPower.SendWolves: return "wolves";
                case GodPower.SendBear: return "bear";
                case GodPower.Cull34: return "cull";
                case GodPower.Curse: return "curse";
                case GodPower.Trial: return "trial";
                case GodPower.BuildPen: return "pen";
                case GodPower.BuildTower: return "tower";
                case GodPower.BuildWorkshop: return "workshop";
                case GodPower.BuildGranary: return "granary";
                case GodPower.Resurrect: return "resurrect";
                case GodPower.BuildShrine: return "shrine";
                case GodPower.BuildSmithy: return "smithy";
                case GodPower.BuildTavern: return "tavern";
                case GodPower.BuildBarn: return "barn";
                case GodPower.Flatten: return "flatten";
                case GodPower.Plateau: return "plateau";   // Stage 28 + 70: unique icon
                case GodPower.BuildMill: return "windmill";
                case GodPower.BuildBakery: return "bakery";
                case GodPower.BuildDairy: return "dairy";
                case GodPower.BuildSmokehouse: return "smokehouse";
                case GodPower.BuildApiary: return "apiary";
                case GodPower.BuildPantry: return "pantry";
                case GodPower.River: return "river";
                case GodPower.BuildWatermill: return "watermill";
                case GodPower.BuildWinery: return "winery";
                case GodPower.BuildSchool: return "study";   // Fix pack 6B: the existing book icon
                case GodPower.BuildGarden: return "garden";   // Stage 27
                case GodPower.BuildCoop: return "coop";       // Stage 41 + 70: unique icon
                case GodPower.BuildCastle: return "castle";   // Stage 41 + 70: unique icon
                case GodPower.BuildClayPit: return "clay";
                case GodPower.BuildBrickworks: return "brick";
                case GodPower.BuildSandQuarry: return "sand";
                case GodPower.BuildGlassworks: return "glass";
                case GodPower.BuildSteelMill: return "steel";
                case GodPower.BuildConcretePlant: return "concrete";
                case GodPower.BrickGift: return "brick";
                case GodPower.GlassGift: return "glass";
                case GodPower.SteelGift: return "steel";
                case GodPower.ConcreteGift: return "concrete";
                case GodPower.BuildWoodYard: return "woodyard";
                case GodPower.BuildMaterialYard: return "materials";
                case GodPower.BuildShipyard: return "shipyard";
                case GodPower.BuildGreenhouse: return "greenhouse";
                case GodPower.Hurricane: return "hurricane";
                case GodPower.BuildCopperMine: return "coppermine";
                case GodPower.BuildIronMine: return "ironmine";
                case GodPower.BuildGoldSilverMine: return "goldmine";
                case GodPower.BuildMint: return "mint";
                case GodPower.BuildHospital: return "hospital";
                case GodPower.BuildLibrary: return "library";
                case GodPower.ShrinkLand: return "shrink_land";
                case GodPower.ToxicAtmosphere: return "toxic";
                case GodPower.AcidRain: return "acid_rain";
                case GodPower.MeltPlanet: return "melt_planet";
                case GodPower.NuclearStrike: return "nuclear";
                case GodPower.BuildBridge: return "bridge";
                case GodPower.GuardianAngel: return "angel";
                case GodPower.TempterDemon: return "demon";
                case GodPower.MoveBuilding: return "move_building";
                case GodPower.ClearNature: return "clear_nature";
                // Fix pack 6 (existing Icons.cs keys)
                case GodPower.Matchmaker: return "matchmake";
                case GodPower.BlessMarriage: return "reconcile";
                case GodPower.Divorce: return "badname";
                case GodPower.Demolish: return "close";
            }
            return "dot";
        }

        /// <summary>Stage 19: the picture of a technology in the tech window.</summary>
        public static string IconOf(TechId t)
        {
            switch (t)
            {
                case TechId.Gathering: return "harvest";
                case TechId.Fishing: return "res_fish";
                case TechId.StoneTools: return "work";
                case TechId.Construction: return "build";
                case TechId.Storage: return "store";
                case TechId.Farming: return "farm";
                case TechId.Medicine: return "heal";
                case TechId.Cooking: return "fire";
                case TechId.Wells: return "well";
                case TechId.Architecture: return "hut";
                case TechId.Hunting: return "hunt";
                case TechId.Taming: return "tame";
                case TechId.Herding: return "herd";
                case TechId.Pottery: return "granary";
                case TechId.Weaving: return "socialize";
                case TechId.Herbalism: return "fertile";
                case TechId.Masonry: return "tower";
                case TechId.Bronze: return "smithy";
                case TechId.Iron: return "fight";
                case TechId.Writing: return "study";
                case TechId.Mathematics: return "teach";
                case TechId.Astronomy: return "sleep";
                case TechId.Wheel: return "explore";
                case TechId.Irrigation: return "lake";
                case TechId.Defense: return "need_safety";
                case TechId.Diplomacy: return "reconcile";
                case TechId.Law: return "history";
                case TechId.Warfare: return "fight";
                case TechId.Fortification: return "tower";
                case TechId.Currency: return "money";
                case TechId.Philosophy: return "enlighten";
                case TechId.Cartography: return "explore";
                case TechId.Gardening: return "food_carrot";
                case TechId.RiceFarming: return "food_rice";
                case TechId.Milling: return "windmill";
                case TechId.Baking: return "bakery";
                case TechId.Cheesemaking: return "food_cheese";
                case TechId.Smoking: return "smokehouse";
                case TechId.Preserving: return "pantry";
                case TechId.Beekeeping: return "apiary";
                case TechId.Floriculture: return "flowers";
                case TechId.Viticulture: return "food_grapes";
                case TechId.Winemaking: return "winery";
                case TechId.Waterwheel: return "watermill";
                case TechId.Orchards: return "garden";
                case TechId.Poultry: return "coop";
                case TechId.Armorsmithing: return "armor";
                case TechId.Castlecraft: return "castle";
                case TechId.GrandArchitecture: return "library";
                case TechId.UrbanPlanning: return "bridge";
                case TechId.RenaissanceArt: return "festival";
                case TechId.Classicism: return "shrine";
                case TechId.Industrialization: return "materials";
                case TechId.Modernism: return "concrete";
                case TechId.Skyscrapers: return "skyscraper";
                case TechId.Brickmaking: return "brick";
                case TechId.Glassmaking: return "glass";
                case TechId.Steelmaking: return "steel";
                case TechId.ConcreteTech: return "concrete";
                case TechId.HorseRiding: return "tame";
                case TechId.Carts: return "store";
                case TechId.Physics: return "physics";
                case TechId.Chemistry: return "chemistry";
                case TechId.Torches: return "torch";
                case TechId.OilLamps: return "oillamp";
                case TechId.Flashlights: return "flashlight";
                case TechId.CopperMining: return "coppermine";
                case TechId.IronMining: return "ironmine";
                case TechId.PreciousMining: return "goldmine";
                case TechId.IronTools: return "nails";
                case TechId.Ceramics: return "ceramics";
                case TechId.Glassware: return "glass";
                case TechId.Fertilizer: return "fertile";
                case TechId.Shipbuilding: return "shipyard";
                case TechId.Greenhouses: return "greenhouse";
                case TechId.Gunpowder: return "gunpowder";
                case TechId.Fireworks: return "fireworks";
                case TechId.Fountains: return "well";
                case TechId.HempCultivation: return "harvest";
                case TechId.Brewing: return "tavern";
                case TechId.TobaccoCultivation: return "forest";
                case TechId.Distillation: return "winery";
                case TechId.Batteries: return "battery";
                case TechId.Engines: return "engine";
                case TechId.Helicopters: return "helicopter";
                case TechId.FlyingCars: return "flying_car";
                case TechId.SettlementExpansion60: return "hut";
                case TechId.UrbanDistricts100: return "castle";
                case TechId.Metropolis200: return "skyscraper";
                case TechId.Automobiles: return "engine";
                case TechId.Revolvers: return "pistol";
                case TechId.Pistols: return "pistol";
                case TechId.AssaultRifles: return "rifle";
                case TechId.Grenades: return "grenade";
                case TechId.NuclearWeapons: return "nuclear";
                case TechId.Electricity: return "electricity";
                case TechId.SolarNuclearPower: return "solar";
                case TechId.Rocketry: return "rocket";
            }
            return "enlighten";
        }

        public static string IconOf(VillagerPower p) =>
            p == VillagerPower.Heal ? "heal" : p == VillagerPower.Inspire ? "inspire" : p == VillagerPower.Matchmake ? "matchmake" : "grow";

        public static string IconOf(MiracleKind k)
        {
            switch (k)
            {
                case MiracleKind.Heal: return "heal";
                case MiracleKind.Lightning: return "lightning";
                case MiracleKind.Resurrect: return "resurrect";
                case MiracleKind.Blessing: return "fertility";
                case MiracleKind.Fire: return "fire";
                case MiracleKind.Bread: return "bread";
                case MiracleKind.Calm: return "calm";
                case MiracleKind.Rain: return "rain";
                case MiracleKind.Harvest: return "harvest";
                case MiracleKind.Sermon: return "sermon";
                case MiracleKind.Tame: return "tame";
            }
            return "dot";
        }

        public static string IconOf(ActionType a)
        {
            switch (a)
            {
                case ActionType.Eat: return "eat";
                case ActionType.Drink: return "drink";
                case ActionType.Sleep: return "sleep";
                case ActionType.Rest: return "rest";
                case ActionType.Socialize: return "socialize";
                case ActionType.Work: return "work";
                case ActionType.MoveOrder: return "goto";
                case ActionType.Build: return "build";
                case ActionType.Play: return "play";
                case ActionType.Study: return "study";
                case ActionType.Explore: return "explore";
                case ActionType.Heal: return "heal";
                case ActionType.Celebrate: return "celebrate";
                case ActionType.Tame: return "tame";
                case ActionType.Hunt: return "hunt";
                case ActionType.Herd: return "herd";
                case ActionType.Fight: return "fight";
                case ActionType.Pray: return "pray";
            }
            return "person";
        }

        public static string IconOf(NeedType n)
        {
            switch (n)
            {
                case NeedType.Food: return "need_food";
                case NeedType.Water: return "need_water";
                case NeedType.Sleep: return "need_sleep";
                case NeedType.Safety: return "need_safety";
                case NeedType.Social: return "need_social";
            }
            return "need_rest";
        }

        public static string IconOf(SkillType s) =>
            s == SkillType.Gathering ? "skill_gathering" : s == SkillType.Fishing ? "skill_fishing" : s == SkillType.Woodcutting ? "skill_woodcutting" : "skill_building";

        public static string IconOf(ResourceType r) =>
            r == ResourceType.Berries ? "res_berries" : r == ResourceType.Fish ? "res_fish" : r == ResourceType.Wood ? "res_wood" : r == ResourceType.Stone ? "res_stone" : "res_water";

        public static string IconOf(Profession p)
        {
            switch (p)
            {
                case Profession.Gatherer: return "prof_gatherer";
                case Profession.Fisher: return "prof_fisher";
                case Profession.Woodcutter: return "prof_woodcutter";
                case Profession.Builder: return "prof_builder";
                case Profession.Scholar: return "prof_scholar";
                case Profession.Explorer: return "prof_explorer";
                case Profession.Healer: return "prof_healer";
                case Profession.Hunter: return "prof_hunter";
                case Profession.Herder: return "prof_herder";
                case Profession.Miner: return "prof_miner";
            }
            return "prof_none";
        }

        // ---------------------------------------------------------------- villagers

        /// <summary>Why a profession cannot be chosen yet in this settlement (null = it can).</summary>
        public static string Reason(Profession p, SettlementData s)
        {
            if (s == null) return null;
            switch (p)
            {
                case Profession.Herder:
                    return TechTree.Has(s, TechId.Taming) || TechTree.Has(s, TechId.Herding) ? null : "Заблоковано: пастухам нема кого пасти. Потрібна технологія «Приручення тварин» або «Скотарство».";
            }
            return null;
        }

        /// <summary>Why an order cannot be given because of a missing technology (null = it can).</summary>
        public static string Reason(ActionType a, SettlementData s)
        {
            if (s == null) return null;
            switch (a)
            {
                case ActionType.Tame:
                    return TechTree.Has(s, TechId.Taming) ? null : "Заблоковано: люди ще не вміють приручати тварин. Потрібна технологія «Приручення тварин».";
                case ActionType.Herd:
                    return TechTree.Has(s, TechId.Taming) || TechTree.Has(s, TechId.Herding) ? null : "Заблоковано: потрібна технологія «Приручення тварин» або «Скотарство».";
            }
            return null;
        }

        public static string Reason(ResourceType r, SettlementData s)
        {
            if (s == null) return null;
            return null;
        }
    }

    /// <summary>Stage 17: a hint box next to the mouse (locked buttons say why, others what they do).</summary>
    public static class UiTooltip
    {
        static GUIStyle _style;

        public static void Draw(string text)
        {
            if (string.IsNullOrEmpty(text) || Event.current == null) return;
            text = VillageLife.Core.Loc.Tr(text);
            if (_style == null || _style.normal.background == null)
            {
                _style = new GUIStyle(UiStyles.Small) { wordWrap = true, fontSize = 13, padding = new RectOffset(10, 10, 7, 7) };
                _style.normal.textColor = new Color(1f, 0.95f, 0.85f);
                var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                t.SetPixel(0, 0, new Color(0.05f, 0.06f, 0.09f, 0.96f));
                t.Apply();
                _style.normal.background = t;
            }
            const float w = 330f;
            float h = _style.CalcHeight(new GUIContent(text), w);
            Vector2 m = Event.current.mousePosition;
            float x = Mathf.Clamp(m.x + 16f, 4f, UiScale.VirtualWidth - w - 4f);
            float y = m.y + 20f;
            if (y + h > UiScale.VirtualHeight - 4f) y = m.y - h - 10f;
            int depth = GUI.depth;
            GUI.Box(new Rect(x, Mathf.Max(4f, y), w, h), text, _style);
            GUI.depth = depth;
        }
    }
}
