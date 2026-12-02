using System;
using System.Collections.Generic;

namespace VillageLife.Settlements
{
    /// <summary>Stage 42: Political system of a settlement / kingdom.</summary>
    public enum GovernmentType42
    {
        Monarchy = 0,
        Republic = 1,
        Dictatorship = 2,
        Oligarchy = 3,
        Theocracy = 4,
        // Stage 79: Modern constitutional government forms
        Parliamentary = 5,
        ParliamentaryPresidential = 6,
        Presidential = 7
    }

    /// <summary>Stage 42: Emergent ruling style derived from the ruler's traits and state of the realm.</summary>
    public enum RuleStyle42
    {
        Just = 0,
        Tyrant = 1,
        Warrior = 2,
        Peacemaker = 3,
        Merchant = 4,
        Religious = 5,
        Spendthrift = 6
    }

    /// <summary>Stage 42: Escalation stages of a revolution driven by accumulated grievances.</summary>
    public enum RevolutionStage42
    {
        None = 0,
        Discontent = 1,
        Protests = 2,
        Uprising = 3,
        CivilWar = 4
    }

    /// <summary>Stage 42: Explicit royal status stored on VillagerData (separate from visual crown).</summary>
    public enum RoyalStatus42
    {
        None = 0,
        Monarch = 1,
        Consort = 2,
        Heir = 3,
        RoyalFamily = 4,
        Deposed = 5,
        Exiled = 6,
        Imprisoned = 7,
        Executed = 8,
        DeceasedMonarch = 9
    }

    [Serializable]
    public sealed class RulerHistoryEntry42
    {
        public int VillagerId = -1;
        public string Name;
        public string Dynasty;
        public int Government;
        public int RuleStyle;
        public int StartDay;
        public int EndDay;
        public string EndReason;
        public int Achievements;
        public bool HadStatue;
    }

    [Serializable]
    public sealed class MonarchyState42
    {
        public bool Initialized;
        public int Government = (int)GovernmentType42.Monarchy;
        public int RulerId = -1;
        public string DynastyName = "";
        public int ReignStartDay = 1;
        public int RuleStyle = (int)RuleStyle42.Just;

        // Economy & realm metrics (0..100)
        public float TaxRate = 0.10f;
        public float Popularity = 70f;
        public float Stability = 75f;
        public float Unrest = 5f;

        // Revolution state
        public int RevStage = (int)RevolutionStage42.None;
        public int RebelLeaderId = -1;
        public int RevStageDays;
        public float RebelStrength;
        public float LoyalistStrength;
        public int LastRevolutionDay = -100;

        // Ruler achievement tracking (for royal statues)
        public int StartPopulation;
        public int StartTechCount;
        public int StartBattlesWon;
        public int Achievements;
        public bool StatueErected;

        // Deposed dynasty memory (for heir restoration uprisings years later)
        public string ExiledDynastyName = "";
        public int ClaimantId = -1;
        public int DeposedAtDay = -1;

        public List<RulerHistoryEntry42> History = new List<RulerHistoryEntry42>();
    }

    public static class MonarchyNames42
    {
        public static string Government(int g)
        {
            switch ((GovernmentType42)g)
            {
                case GovernmentType42.Monarchy: return "Монархія";
                case GovernmentType42.Republic: return "Республіка";
                case GovernmentType42.Dictatorship: return "Диктатура";
                case GovernmentType42.Oligarchy: return "Олігархія";
                case GovernmentType42.Theocracy: return "Теократія";
                case GovernmentType42.Parliamentary: return "Парламентська республіка";
                case GovernmentType42.ParliamentaryPresidential: return "Парламентсько-президентська республіка";
                case GovernmentType42.Presidential: return "Президентська республіка";
                default: return "Монархія";
            }
        }

        public static string RulerTitle(int gov, bool female, bool modern = false)
        {
            if (gov == (int)GovernmentType42.Parliamentary)
                return female ? "Прем'єр-міністерка" : "Прем'єр-міністр";
            if (gov == (int)GovernmentType42.ParliamentaryPresidential || gov == (int)GovernmentType42.Presidential)
                return female ? "Президентка" : "Президент";
            // Stage 74 (report 141151): in Modernism era, Kings/Queens transition into Presidents governing from Parliament!
            if (modern && (gov == (int)GovernmentType42.Monarchy || gov == (int)GovernmentType42.Republic))
                return female ? "Президентка" : "Президент";
            switch ((GovernmentType42)gov)
            {
                case GovernmentType42.Monarchy: return female ? "Королева" : "Король";
                case GovernmentType42.Republic: return female ? "Консулка" : "Консул";
                case GovernmentType42.Dictatorship: return female ? "Диктаторка" : "Диктатор";
                case GovernmentType42.Oligarchy: return female ? "Архонтка" : "Архонт";
                case GovernmentType42.Theocracy: return female ? "Верховна жриця" : "Верховний жрець";
                default: return female ? "Правителька" : "Правитель";
            }
        }

        public static string Style(int s)
        {
            switch ((RuleStyle42)s)
            {
                case RuleStyle42.Just: return "Справедливий";
                case RuleStyle42.Tyrant: return "Тиран";
                case RuleStyle42.Warrior: return "Воїн";
                case RuleStyle42.Peacemaker: return "Миротворець";
                case RuleStyle42.Merchant: return "Торговець";
                case RuleStyle42.Religious: return "Релігійний";
                case RuleStyle42.Spendthrift: return "Марнотратник";
                default: return "Справедливий";
            }
        }

        public static string RevStage(int st)
        {
            switch ((RevolutionStage42)st)
            {
                case RevolutionStage42.None: return "Спокій";
                case RevolutionStage42.Discontent: return "Невдоволення";
                case RevolutionStage42.Protests: return "Протести";
                case RevolutionStage42.Uprising: return "Формування повстання";
                case RevolutionStage42.CivilWar: return "Збройне протистояння";
                default: return "Спокій";
            }
        }

        public static string RoyalStatus(int st, bool female)
        {
            switch ((RoyalStatus42)st)
            {
                case RoyalStatus42.Monarch: return female ? "Королева" : "Король";
                case RoyalStatus42.Consort: return female ? "Королева-консорт" : "Принц-консорт";
                case RoyalStatus42.Heir: return female ? "Спадкоємиця престолу" : "Спадкоємець престолу";
                case RoyalStatus42.RoyalFamily: return "Королівська родина";
                case RoyalStatus42.Deposed: return female ? "Повалена правителька" : "Повалений монарх";
                case RoyalStatus42.Exiled: return female ? "Вигнанка династії" : "Вигнанець династії";
                case RoyalStatus42.Imprisoned: return female ? "Ув'язнена" : "Ув'язнений";
                case RoyalStatus42.Executed: return female ? "Страчена" : "Страчений";
                case RoyalStatus42.DeceasedMonarch: return female ? "Померла монархиня" : "Померлий монарх";
                default: return "";
            }
        }
    }
}
