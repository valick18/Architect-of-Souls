using System.Collections.Generic;
using UnityEngine;
using VillageLife.Afterlife;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.Technologies;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 63: Rich mechanic-driven thoughts &amp; two-person dialogues grounded in real world state:
    /// - Heaven, Hell, Golden Gate, Divine Spirit, Dark Lord, real departed villagers &amp; past-life reincarnation memories!
    /// - Religion, Faith, Shrines/Temples, God's miracles («Повне зцілення», blessings, wrath).
    /// - People, morality (righteous neighbours &amp; notorious troublemakers), monarchy/rulers, quarrels &amp; crimes.
    /// - Battle injuries, bandages, missing limbs &amp; era-tiered prosthetics (Wood, Iron, Mechanical, Bionic).
    /// - Civilizational eras &amp; researched technologies.
    /// </summary>
    public sealed partial class ThoughtBubbles
    {
        void AddMechanicThoughts63(VillagerData v, SettlementRuntime rt, bool child, LifeStage stage)
        {
            if (v == null || rt == null) return;
            var s = rt.Data;
            var after = AfterlifeManager55.Instance;

            // 1. Personal past-life memories (reincarnated souls!)
            if (v.PastLives60 != null && v.PastLives60.Count > 0)
            {
                var prev = v.PastLives60[v.PastLives60.Count - 1];
                if (prev != null)
                {
                    _lines.Add("Мені знову снилося минуле життя — колись я " + G(v, "був", "була") + " " + prev.FullName + "...");
                    _lines.Add("Моя душа вже не вперше на цій землі!");
                    if (!string.IsNullOrEmpty(prev.AfterlifeRealm))
                        _lines.Add("Уві сні я бачу " + prev.AfterlifeRealm + " з минулого втілення...");
                }
            }

            // 2. Pregnant mother carrying a reincarnating soul
            if (v.Pregnant && after != null)
            {
                var incoming = after.GetReincarnatingSoulForMother(v.Id);
                if (incoming != null)
                {
                    _lines.Add("Відчуваю, під серцем прокидається давня душа...");
                    _lines.Add("Небеса дарують нашому дитя особливу долю!");
                }
            }

            // 3. Personal injuries & prosthetics
            if (v.Injuries61 != null && v.Injuries61.Count > 0)
            {
                if (v.Prosthetics61 != null && v.Prosthetics61.Count > 0)
                {
                    var pr = v.Prosthetics61[0];
                    string pName = InjuryInfo61.ProstheticName((ProstheticSlot61)pr.Slot, (ProstheticTier61)pr.Tier);
                    _lines.Add("Мій " + pName + " служить вірно — я ще стану в пригоді!");
                    _lines.Add("Слава нашим майстрам за " + pName + "!");
                    if ((ProstheticTier61)pr.Tier == ProstheticTier61.Bionic)
                        _lines.Add("Біонічний протез відчувається майже як рідна рука!");
                }
                else
                {
                    _lines.Add("Болить рана... О Архітекторе Душ, даруй повне зцілення!");
                    _lines.Add("Хоч і " + G(v, "поранений", "поранена") + ", але не здамся!");
                    if (v.HasInjury61(InjuryKind61.MissingArm) || v.HasInjury61(InjuryKind61.MissingLeg))
                        _lines.Add("Тяжко без кінцівки... Може, у майстерні зроблять протез?");
                }
            }

            // 4. Heaven, Hell, Divine Spirit & Dark Lord reflections
            if (after != null)
            {
                int inHeaven = after.CountIn(AfterlifeRealm55.Heaven);
                int inHell = after.CountIn(AfterlifeRealm55.Hell);
                if (inHeaven > 0)
                {
                    var departed = FindDepartedFromSettlement63(after, s.Id, AfterlifeRealm55.Heaven);
                    if (departed != null)
                        _lines.Add("Кажуть, " + departed.FirstName + " тепер гуляє Небесним Садом...");
                    _lines.Add("Цікаво, як там за Золотою Аркою Раю?");
                    if (after.UnitedWithSpiritCount > 0)
                        _lines.Add("Найсвітліші душі зливаються з Божественним Духом!");
                }
                if (inHell > 0)
                {
                    _lines.Add("Треба жити по совісті, щоб не потрапити до Темного Владики!");
                    if (v.Misdeeds > v.GoodDeeds)
                        _lines.Add("Серце неспокійне... Чи простить мене Небо за провини?");
                    if (after.AbsorbedByDarkLordCount > 0)
                        _lines.Add("Кажуть, Темний Владика поглинає нерозкаяні душі у Пеклі...");
                }
            }

            // 5. Religion, Faith, Shrines & God's Will
            bool hasShrine = HasShrineOrTemple63(rt);
            if (hasShrine)
            {
                _lines.Add("Треба зайти до святині подякувати Архітектору Душ");
                _lines.Add("Молитва додає сил усьому «" + s.Name + "»");
            }
            if (!child)
            {
                if (v.GoodDeeds >= 3)
                    _lines.Add("Добра справа гріє душу — Небеса все бачать!");
                else if (v.Misdeeds >= 2)
                    _lines.Add("Аби Творець не покарав мене за минулі гріхи...");
                else
                    _lines.Add("Хто знає, куди веде нас воля Творця?");
            }
            else
            {
                _lines.Add("А ангели на небі справді мають крила?");
                _lines.Add("Дідусю, а Бог зараз дивиться на нас?");
            }

            // 6. Technology & Civilizational Era pride
            if (!child && s.Techs != null && s.Techs.Count > 0)
            {
                int lastId = s.Techs[s.Techs.Count - 1];
                var tDef = TechTree.Get((TechId)lastId);
                if (tDef != null)
                    _lines.Add("Відколи відкрили «" + tDef.Name + "», жити стало куди легше!");
                if (s.Era >= (int)CivEra.Kingdom)
                    _lines.Add("Які величні часи настали для «" + s.Name + "»!");
            }

            // 7. Thoughts about real neighbours (righteous, troublemakers, elders)
            if (rt.Residents != null && rt.Residents.Count > 2)
            {
                var goodN = FindNotableNeighbour63(rt, v.Id, true);
                if (goodN != null)
                    _lines.Add(goodN.FirstName + " — золота людина, точно потрапить у Рай!");
                var badN = FindNotableNeighbour63(rt, v.Id, false);
                if (badN != null)
                    _lines.Add("Остерігайся " + badN.FirstName + " — знову щось замишляє!");
            }
        }

        void AddMechanicSocialLines63(VillagerData v, VillagerData p, SettlementRuntime rt, string n)
        {
            if (v == null || rt == null) return;
            var s = rt.Data;
            var after = AfterlifeManager55.Instance;

            // 1. Talking directly about partner's injuries or prosthetics!
            if (p != null && p.Injuries61 != null && p.Injuries61.Count > 0)
            {
                if (p.Prosthetics61 != null && p.Prosthetics61.Count > 0)
                {
                    var pr = p.Prosthetics61[0];
                    string pName = InjuryInfo61.ProstheticName((ProstheticSlot61)pr.Slot, (ProstheticTier61)pr.Tier);
                    _lines.Add("Ого, " + n + ", оце в тебе " + pName + "! Майстерна робота!");
                    _lines.Add("Не болить, " + n + "? Ти справжній герой!");
                }
                else
                {
                    _lines.Add("Тримайся, " + n + "! Молимося, щоб Бог дарував тобі зцілення");
                    _lines.Add("Як ти тримаєшся після тієї травми, " + n + "?");
                }
            }

            // 2. Talking about Heaven, Hell, Religion & the Afterlife
            if (after != null)
            {
                int inHeaven = after.CountIn(AfterlifeRealm55.Heaven);
                int inHell = after.CountIn(AfterlifeRealm55.Hell);
                if (inHeaven > 0)
                {
                    var dep = FindDepartedFromSettlement63(after, s.Id, AfterlifeRealm55.Heaven);
                    if (dep != null)
                        _lines.Add("Пам'ятаєш " + dep.FirstName + ", " + n + "? Вірю, душа вже в Небесному Саду");
                    _lines.Add("Як думаєш, " + n + ", чи справді за хмарами стоїть Золота Арка?");
                    if (after.UnitedWithSpiritCount > 0)
                        _lines.Add("Чув" + G(v, "", "ла") + ", " + n + "? Праведники можуть злитися з Божественним Духом!");
                }
                if (inHell > 0)
                {
                    _lines.Add("Страшно подумати про Темного Владику в Пеклі, " + n + "...");
                    _lines.Add("Живімо чесно, " + n + ", щоб ангели пропустили нас у Рай!");
                }
            }

            // 3. Reincarnation & Past Lives conversation
            if (v.PastLives60 != null && v.PastLives60.Count > 0)
            {
                var prev = v.PastLives60[v.PastLives60.Count - 1];
                if (prev != null)
                    _lines.Add("Не повіриш, " + n + ", але я пам'ятаю своє минуле життя як " + prev.FullName + "!");
            }

            // 4. Religion, Faith & God's presence
            if (HasShrineOrTemple63(rt))
                _lines.Add("Ходімо разом до святині помолитись, " + n + "?");
            _lines.Add("Чи відчуваєш ти, " + n + ", що Архітектор Душ оберігає нас?");
            if (p != null && p.GoodDeeds >= 3)
                _lines.Add("Усі в селі поважають тебе за добрі справи, " + n + "!");
            if (p != null && p.Misdeeds >= 2)
                _lines.Add("Схаменися, " + n + ", Небеса все бачать!");

            // 5. Gossip about other people in the settlement
            var notableBad = FindNotableNeighbour63(rt, v.Id, false);
            if (notableBad != null && (p == null || notableBad.Id != p.Id))
                _lines.Add("Чув" + G(v, "", "ла") + ", " + n + ", що накоїв" + (notableBad.Gender == Gender.Female ? "ла" : "") + " " + notableBad.FirstName + "?");
            var notableGood = FindNotableNeighbour63(rt, v.Id, true);
            if (notableGood != null && (p == null || notableGood.Id != p.Id))
                _lines.Add("Ось би всі були такими добрими, як " + notableGood.FirstName + ", правда, " + n + "?");

            // 6. Technology & progress discussion
            if (s != null && s.Techs != null && s.Techs.Count > 0)
            {
                var tDef = TechTree.Get((TechId)s.Techs[s.Techs.Count - 1]);
                if (tDef != null)
                    _lines.Add("Як тобі наше нове ремесло «" + tDef.Name + "», " + n + "?");
            }
        }

        static bool HasShrineOrTemple63(SettlementRuntime rt)
        {
            if (rt == null || rt.Data == null || rt.Data.Buildings == null) return false;
            for (int i = 0; i < rt.Data.Buildings.Count; i++)
            {
                var b = rt.Data.Buildings[i];
                if (b != null && b.Usable && b.Type == BuildingType.Shrine) return true;
            }
            return false;
        }

        static AfterlifeSoul55 FindDepartedFromSettlement63(AfterlifeManager55 after, int settlementId, AfterlifeRealm55 realm)
        {
            var list = after.Souls;
            if (list == null) return null;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var s = list[i];
                if (s != null && s.Realm == (int)realm && s.SettlementId == settlementId) return s;
            }
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var s = list[i];
                if (s != null && s.Realm == (int)realm) return s;
            }
            return null;
        }

        static VillagerData FindNotableNeighbour63(SettlementRuntime rt, int selfId, bool good)
        {
            if (rt == null || rt.Residents == null) return null;
            VillagerData best = null;
            int bestVal = good ? 2 : 1;
            for (int i = 0; i < rt.Residents.Count; i++)
            {
                var o = rt.Residents[i];
                if (o == null || !o.Alive || o.Id == selfId) continue;
                int val = good ? o.GoodDeeds : o.Misdeeds;
                if (val > bestVal) { bestVal = val; best = o; }
            }
            return best;
        }
    }
}
