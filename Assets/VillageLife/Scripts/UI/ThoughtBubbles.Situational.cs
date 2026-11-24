using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 27: situational words. People talk about what is really going on around them and in their village: bones
    /// lying in the grass, the statue of a hero (their own one, of a relative, of a neighbour), the war and the enemy by
    /// name, an attack, empty stores, a plague, the rain, the cold of winter or the heat, spring sowing and autumn
    /// mushrooms, the night sky, a feast, the garden in blossom, the chief's worries, a return from the dead, other
    /// races. Conversations (Socialize) take up the same news and depend on how the two feel about each other.
    /// Character colours the words (brave, cowardly, friendly, quarrelsome, curious); old people and children speak
    /// in their own way.
    /// </summary>
    public sealed partial class ThoughtBubbles
    {
        /// <summary>Stage 30: people talk only about what their village already knows.</summary>
        static bool Knows30(SettlementData s, VillageLife.Technologies.TechId t) => s != null && VillageLife.Technologies.TechTree.Has(s, t);

        /// <summary>Stage 30: the weapons the other village can really have.</summary>
        static string Weapons30(SettlementData e) =>
            Knows30(e, VillageLife.Technologies.TechId.Bronze) || Knows30(e, VillageLife.Technologies.TechId.Iron) ? "мечі" :
            Knows30(e, VillageLife.Technologies.TechId.Hunting) ? "списи" : "дручки";

        readonly List<string> _lines = new List<string>();

        string Of(VillagerData v, int slot)
        {
            if (_lines.Count == 0) return null;
            return _lines[Mathf.Abs(v.Id * 7 + slot * 13) % _lines.Count];
        }

        static bool Brave(VillagerData v) => v.Traits != null && v.Traits.Bravery > 0.66f;
        static bool Coward(VillagerData v) => v.Traits != null && v.Traits.Bravery < 0.3f;
        static bool Kind(VillagerData v) => v.Traits != null && v.Traits.Friendliness > 0.7f;
        static bool Grumpy(VillagerData v) => v.Traits != null && (v.Traits.Aggression > 0.7f || v.Traits.Friendliness < 0.25f);

        string SituationThought(VillagerData v, SettlementRuntime rt, int slot, bool odd, bool free)
        {
            if (rt == null || v.Traits == null) return null;
            var s = rt.Data;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            bool child = stage == LifeStage.Child;
            bool ambient = (v.Id + slot) % 3 == 0;
            _lines.Clear();

            // back from the dead
            if (v.History != null && v.History.Count > 0 && _clock != null)
            {
                string last = v.History[v.History.Count - 1];
                if (last.Contains("з небуття") && (last.StartsWith("День " + _clock.State.Day + ":") || last.StartsWith("День " + (_clock.State.Day - 1) + ":")))
                {
                    _lines.Add("Я " + G(v, "був", "була") + " там, де немає нічого...");
                    _lines.Add("Дякую, Творце, що повернув мене!");
                    _lines.Add("Як яскраво світить сонце!");
                    _lines.Add("Чи пам'ятають мене ще?");
                    return Of(v, slot);
                }
            }

            // bones in the grass
            if (_settlements.SkeletonNear(v.Position, 12f))
            {
                _lines.Add("Чиї це кістки?..");
                _lines.Add("Моторошно тут...");
                _lines.Add("Бідолаху так ніхто й не поховав");
                if (Brave(v)) _lines.Add("Треба б поховати по-людськи");
                if (Coward(v)) _lines.Add("Тікаймо звідси, тут мертві!");
                if (child) _lines.Add("Мамо, там скелет!");
                return Of(v, slot);
            }

            // a memorial statue near
            if (_settlements.StatueNear(v.Position, 8f, out var statue) && (odd || statue.VillagerId == v.Id))
            {
                string first = statue.Name != null && statue.Name.IndexOf(' ') > 0 ? statue.Name.Substring(0, statue.Name.IndexOf(' ')) : statue.Name;
                if (statue.VillagerId == v.Id)
                {
                    _lines.Add("Це ж я на постаменті!");
                    _lines.Add("Не думав" + G(v, "", "ла") + ", що вирізьблять мене в камені");
                    _lines.Add("Ніс у мене не такий великий!");
                }
                else if (v.SpouseId == statue.VillagerId || v.MotherId == statue.VillagerId || v.FatherId == statue.VillagerId)
                {
                    string who = v.SpouseId == statue.VillagerId ? (statue.Female ? "Моя дружина" : "Мій чоловік") : v.MotherId == statue.VillagerId ? "Моя мати" : "Мій батько";
                    _lines.Add(who + " — у камені! Пишаюся");
                    _lines.Add("Хочу бути гідн" + G(v, "им", "ою") + " цієї статуї");
                }
                else
                {
                    _lines.Add("Слава тобі, " + first + "!");
                    _lines.Add(statue.Kind == 1 ? first + " " + (statue.Female ? "вберегла" : "вберіг") + " нас від ворога" : statue.Kind == 0 ? first + " " + (statue.Female ? "відкрила" : "відкрив") + " нам світ" : "Сміливіш" + (statue.Female ? "ої" : "ого") + " за " + first + " не було");
                    _lines.Add(child ? "Коли виросту — буду як " + first + "!" : "Колись і мені поставлять статую");
                }
                return Of(v, slot);
            }

            // an attack and the war
            if (rt.UnderAttack)
            {
                _lines.Add(Brave(v) ? "До зброї! Захистимо село!" : Coward(v) ? "Ховаймося, нападають!" : "Нападають! Тримаймося разом!");
                _lines.Add(child ? "Мені страшно!" : "Бережіть дітей!");
                return Of(v, slot);
            }
            if (_settlements.AtWarAny(s) && s.Wars != null && s.Wars.Count > 0 && (odd || ambient))
            {
                var enemy = _settlements.GetSettlement(s.Wars[0].EnemyId);
                string en = enemy != null ? "«" + enemy.Name + "»" : "вороги";
                if (Brave(v)) { _lines.Add("Хай тільки " + en + " сунуться!"); _lines.Add("Ми вистоїмо проти " + en); }
                else if (Coward(v)) { _lines.Add("Боюся я цієї війни..."); _lines.Add("А раптом " + en + " прийдуть уночі?"); }
                else { _lines.Add("Хоч би війна з " + en + " скінчилася"); _lines.Add("Скільки ще воювати?"); }
                if (Grumpy(v)) _lines.Add("Кляті " + en + "!");
                if (s.Morale < 35f) _lines.Add("Сили в нас уже не ті...");
                return Of(v, slot);
            }

            int pop = Mathf.Max(1, rt.Population);
            // the stores run low
            if (rt.Stock.Food < pop * 2f && v.Need(NeedType.Food) >= 30f && (odd || ambient))
            {
                _lines.Add("Запаси тануть...");
                _lines.Add(child ? "Я їстиму менше, мамо" : "Чим годуватимемо дітей?");
                _lines.Add("Треба більше збирати й ловити");
                if (_clock != null && _clock.State.Season == Season.Autumn) _lines.Add("Ходімо по гриби, поки не пізно");
                if (_clock != null && _clock.State.Season == Season.Winter) _lines.Add("Аби дотягти до весни...");
                return Of(v, slot);
            }

            // a plague in the village
            int sick = 0;
            foreach (var o in rt.Residents) if (o != null && o.Sick) sick++;
            if (sick >= Mathf.Max(2, pop / 4) && !v.Sick && (odd || ambient))
            {
                _lines.Add("Пошесть ходить селом...");
                _lines.Add("Аби тільки не захворіти");
                _lines.Add(v.HealingXp > 5f ? "Треба назбирати трав для хворих" : "Хто вміє лікувати травами?");
                return Of(v, slot);
            }

            if (s.IsFestival && free) { _lines.Add("Яке гарне свято!"); _lines.Add("Сьогодні всі разом!"); _lines.Add(child ? "Ура, свято!" : "Отак би щодня"); return Of(v, slot); }

            if (!ambient) return null;
            // the chief
            if (s.LeaderId == v.Id && odd)
            {
                _lines.Add("Громада на мене покладається");
                _lines.Add("Що буде з нами далі?");
                _lines.Add("Треба вирішити, що будувати");
                return Of(v, slot);
            }
            // weather and seasons
            var season = _clock != null ? _clock.State.Season : Season.Summer;
            bool night = rt.IsNightAt(v.Position);
            if (s.IsRaining)
            {
                _lines.Add("Знову дощ...");
                _lines.Add(v.Profession == VillageLife.Jobs.Profession.Gatherer ? "Після дощу підуть гриби!" : Knows30(s, VillageLife.Technologies.TechId.Farming) ? "Дощ — добре для полів" : "Дощ напоїть ягідники");
                if (Grumpy(v)) _lines.Add("Наскрізь промок" + G(v, "", "ла") + "!");
                return Of(v, slot);
            }
            if (night && v.Action != ActionType.Sleep)
            {
                _lines.Add("Зорі сьогодні ясні");
                _lines.Add("Пора б уже спати");
                if (v.Traits.Curiosity > 0.65f) _lines.Add("Що там, між зірками?");
                if (Coward(v)) _lines.Add("Не люблю темряву...");
                return Of(v, slot);
            }
            switch (season)
            {
                case Season.Winter:
                    _lines.Add("Холодно, аж зуби цокотять");
                    _lines.Add("Скоріше б весна");
                    if (child) _lines.Add("Сніг! Зліпимо бабу?");
                    break;
                case Season.Spring:
                    _lines.Add(Knows30(s, VillageLife.Technologies.TechId.Farming) ? "Весна! Пора сіяти" : "Весна! Усе оживає");
                    _lines.Add("Пташки повернулися");
                    if (HasGarden(rt)) _lines.Add("Наші яблуні зацвітають!");
                    break;
                case Season.Summer:
                    _lines.Add("Спекотно сьогодні...");
                    _lines.Add("Добре влітку!");
                    if (HasGarden(rt)) _lines.Add("Вишні вже червоніють");
                    break;
                case Season.Autumn:
                    _lines.Add("Листя жовтіє...");
                    _lines.Add("Пора по гриби!");
                    _lines.Add("Треба запасти на зиму");
                    if (HasGarden(rt)) _lines.Add("У саду яблука налилися");
                    break;
            }
            // age and character
            if (stage == LifeStage.Elder)
            {
                _lines.Add("У мої роки вже не бігають...");
                if (_clock != null && _clock.State.Day - s.FoundedDay > 30) _lines.Add("Пам'ятаю, як «" + s.Name + "» було зовсім маленьким");
                if (v.ChildrenIds != null && v.ChildrenIds.Count > 0) _lines.Add("Як швидко ростуть онуки");
            }
            else if (child)
            {
                _lines.Add("Мамо, дивись!");
                _lines.Add("А чому небо синє?");
                _lines.Add("Коли виросту, буду " + (v.Gender == Gender.Female ? "знахаркою" : Knows30(s, VillageLife.Technologies.TechId.Hunting) ? "мисливцем" : Knows30(s, VillageLife.Technologies.TechId.Fishing) ? "рибалкою" : "збирачем") + "!");
            }
            if (Kind(v)) _lines.Add("Усім гарного дня!");
            if (Grumpy(v)) _lines.Add("Хто там знову галасує?");
            // other races
            string race = RaceThought(v, s);
            if (race != null) _lines.Add(race);
            // Stage 63: Heaven, Hell, Religion, People, Past Lives, Injuries/Prosthetics & Tech thoughts
            AddMechanicThoughts63(v, rt, child, stage);
            return Of(v, slot);
        }

        static bool HasGarden(SettlementRuntime rt)
        {
            foreach (var b in rt.Data.Buildings) if (b != null && b.Type == BuildingType.Garden && b.Usable) return true;
            return false;
        }

        string RaceThought(VillagerData v, SettlementData s)
        {
            if (s.Contacts == null || s.ContactRelations == null) return null;
            for (int i = 0; i < s.Contacts.Count && i < s.ContactRelations.Count; i++)
            {
                var o = _settlements.GetSettlement(s.Contacts[i]);
                if (o == null || o.SpeciesId == s.SpeciesId) continue;
                string people = RaceBook.NameOf(o.SpeciesId);
                float rel = s.ContactRelations[i];
                if (rel <= -40f) return "Не довіряю я " + people.ToLowerInvariant() + " з «" + o.Name + "»";
                if (rel >= 50f) return people + " з «" + o.Name + "» — добрі сусіди";
            }
            return null;
        }

        // ---------------------------------------------------------------- conversations

        string SocialLine(VillagerData v, SettlementRuntime rt, int slot)
        {
            var p = _settlements.GetVillager(v.PartnerId);
            _lines.Clear();
            string n = p != null ? p.FirstName : "друже";
            float rel = p != null ? SocialUtil.ValueOf(v, p.Id) : 0f;
            var s = rt != null ? rt.Data : null;
            if (p != null && rel < -30f)
            {
                _lines.Add("Ти знову за своє, " + n + "?");
                _lines.Add("Не повчай мене!");
                _lines.Add("Іди своєю дорогою");
                return Of(v, slot);
            }
            if (p != null && (v.SpouseId == p.Id || v.LoverId == p.Id))
            {
                _lines.Add("Як добре з тобою, " + n);
                _lines.Add("Ходімо ввечері до вогню?");
                if (v.Pregnant || p.Pregnant) _lines.Add("Як назвемо маля?");
                return Of(v, slot);
            }
            if (s != null)
            {
                if (_settlements.AtWarAny(s) && s.Wars != null && s.Wars.Count > 0)
                {
                    var e = _settlements.GetSettlement(s.Wars[0].EnemyId);
                    if (e != null) _lines.Add("Чув" + G(v, "", "ла") + ", що «" + e.Name + "» знову готують " + Weapons30(e) + "?");
                }
                if (rt.Stock.Food < rt.Population * 3f) _lines.Add("Як ділитимемо їжу, " + n + "?");
                if (s.Statues != null && s.Statues.Count > 0) { var st = s.Statues[s.Statues.Count - 1]; _lines.Add("Бачив" + G(v, "", "ла") + " статую " + st.Name + "?"); }
                if (s.Missing != null && s.Missing.Count > 0) { var m = s.Missing[s.Missing.Count - 1]; if (!m.Raised) _lines.Add("Кажуть, " + m.Name + " так і " + (m.Female ? "зникла" : "зник") + "..."); }
                var chief = _settlements.GetVillager(s.LeaderId);
                if (chief != null && chief != v && chief != p) _lines.Add("Що вирішить вождь " + chief.FirstName + "?");
                if (s.IsRaining) _lines.Add("Ну й злива, правда?");
                if (_clock != null && _clock.State.Season == Season.Autumn) _lines.Add("Ходімо завтра по гриби?");
                if (_clock != null && _clock.State.Season == Season.Spring && HasGarden(rt)) _lines.Add("Посадимо ще одну яблуню?");
                if (s.Contacts != null && s.Contacts.Count > 0)
                {
                    var o = _settlements.GetSettlement(s.Contacts[(v.Id + slot) % s.Contacts.Count]);
                    if (o != null) _lines.Add("Що там нового в «" + o.Name + "»?");
                }
            }
            if (p != null && p.Sick) _lines.Add("Як ти, " + n + "? Одужуєш?");
            if (p != null && SpeciesRegistry.Get(p.SpeciesId).StageOf(p.AgeYears) == LifeStage.Child) _lines.Add("Слухайся маму, " + n + "!");
            if (rel > 60f) _lines.Add("Ти мій найкращий друг, " + n + "!");
            // Stage 63: Rich mechanic-driven two-person dialogues (Heaven/Hell, Religion, People, Prosthetics, Tech)
            AddMechanicSocialLines63(v, p, rt, n);
            _lines.Add("Як справи, " + n + "?");
            _lines.Add("Слухай, що розкажу...");
            _lines.Add("Ха-ха, от сміх!");
            return Of(v, slot);
        }

        // ---------------------------------------------------------------- gathering

        string GatherThought(VillagerData v, SettlementRuntime rt, int slot)
        {
            var node = rt != null ? rt.GetNode(v.TargetNodeId) : null;
            _lines.Clear();
            int f = node != null ? node.Flora : 0;
            if (FloraInfo.IsMushroom(f)) { _lines.Add("Ось і грибочки!"); _lines.Add("Білий гриб — цар грибів!"); _lines.Add("Тільки не мухомори..."); }
            else if (f == (int)FloraKind.Hazel || f == (int)FloraKind.GardenWalnut) { _lines.Add("Горішки на зиму"); _lines.Add("Білки все не з'їли!"); }
            else if (f == (int)FloraKind.Herbs) { _lines.Add("Звіробій від хвороб"); _lines.Add("Ромашка для відвару"); }
            else if (f == (int)FloraKind.WildApple || f == (int)FloraKind.GardenApple) { _lines.Add("Які рум'яні яблука!"); _lines.Add("Кисленькі, але смачні"); }
            else if (f == (int)FloraKind.GardenCherry) { _lines.Add("Вишні — як намисто!"); }
            else if (f == (int)FloraKind.GardenPlum) { _lines.Add("Сливи солодкі, як мед"); }
            else if (f == (int)FloraKind.GardenPear) { _lines.Add("Груші налилися!"); }
            else if (f == (int)FloraKind.WildGarlic) { _lines.Add("Черемша пахне на весь ліс"); }
            else if (f == (int)FloraKind.Raspberry) { _lines.Add("Малина колеться, але яка смачна!"); }
            else if (f == (int)FloraKind.Blueberry) { _lines.Add("Руки сині від чорниць"); }
            else if (f == (int)FloraKind.Strawberry) { _lines.Add("Суниці пахнуть літом"); }
            else { _lines.Add("Ягідка до ягідки..."); _lines.Add("Солодкі ягоди!"); _lines.Add("Кошик майже повний"); }
            if (rt != null && rt.Stock.Food < rt.Population * 2f) _lines.Add("Треба більше, село голодне");
            return Of(v, slot);
        }
    }
}
