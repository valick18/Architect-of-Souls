using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Settlements
{
    /// <summary>What the council of a settlement currently focuses on (chosen daily by SettlementManager.Council).</summary>
    public enum CivPolicy { Growth, Food, Defense, War, Trade, Science, Expansion }

    /// <summary>Long-term development path a settlement chooses once it reaches the age of crafts.</summary>
    public enum CivPath { None, Military, Trade, Science, Faith, Agrarian }

    /// <summary>Historical age of a settlement, derived from its technologies and size.</summary>
    public enum CivEra { Nomads, Tribe, Crafts, Bronze, Iron, Kingdom, Enlightenment }

    /// <summary>A war between this settlement and EnemyId. Stored on both sides (mirrored).</summary>
    [Serializable]
    public sealed class WarRecord
    {
        public int EnemyId;
        public int StartDay;
        public string Cause;
        /// <summary>True on the side that declared the war.</summary>
        public bool Aggressor;
        /// <summary>Battles won minus battles lost by this side.</summary>
        public int Score;
        public int Battles;
        public int Fallen;        // own dead
        public int EnemyFallen;   // enemy dead
        public double NextRaidMinutes;
        /// <summary>Id of the ally this side joined the war for (-1 = own war). It leaves when that ally makes peace.</summary>
        public int HelpingId = -1;
    }

    /// <summary>A peace treaty: no new war with OtherId before UntilDay.</summary>
    [Serializable]
    public sealed class Truce
    {
        public int OtherId;
        public int UntilDay;
    }

    /// <summary>Remembered wrong done by another settlement (assault, murder, theft, insult). Fades daily.</summary>
    [Serializable]
    public sealed class Grievance
    {
        public int OtherId;
        public float Amount;
        public string Reason;
    }

    public static class CivInfo
    {
        static readonly string[] PolicyNames = { "Зростання", "Запаси їжі", "Оборона", "Війна", "Торгівля", "Наука", "Розселення" };
        static readonly string[] PathNames = { "ще не обрано", "Войовничий шлях", "Торговий шлях", "Шлях мудрості", "Духовний шлях", "Хліборобський шлях" };
        static readonly string[] PathEffects =
        {
            "",
            "Військова сила ×1.25, воїни відважніші, легше перемагають у набігах.",
            "Каравани везуть більше, кожна угода дружить народи сильніше.",
            "Дослідження ×1.2, мудреці частіше роблять відкриття.",
            "Щодня дарує богові віру, люди щасливіші й рідше зраджують.",
            "Збирання й поля родять на 15% більше, діти народжуються частіше."
        };
        static readonly string[] EraNames = { "Кочова доба", "Племінна доба", "Доба ремесел", "Бронзова доба", "Залізна доба", "Доба держав", "Доба просвітництва" };

        public static string Policy(CivPolicy p) => PolicyNames[Mathf.Clamp((int)p, 0, PolicyNames.Length - 1)];
        public static string Path(CivPath p) => PathNames[Mathf.Clamp((int)p, 0, PathNames.Length - 1)];
        public static string PathEffect(CivPath p) => PathEffects[Mathf.Clamp((int)p, 0, PathEffects.Length - 1)];
        public static string Era(CivEra e) => EraNames[Mathf.Clamp((int)e, 0, EraNames.Length - 1)];
    }

    /// <summary>Social actions of the god in a human body (Tab menu in possession).</summary>
    public enum AvatarAct { Joke, Hug, Praise, Insult, Gift, Teach, Reconcile, Gossip, Rob, Comfort, Bless }

    /// <summary>Kinds of mischief villagers play on each other (SettlementManager.Society).</summary>
    /// <summary>Stage 12: what the god's romance (V) achieved, for the gestures.</summary>
    public enum RomanceResult { None, Spouse, Kin, Married, Affair, Flirt }

    public enum PrankType { HideTools, FrogInBed, Gossip, StealFood, Splash, ScatterWood }

    public static class PrankInfo
    {
        public const int Count = 6;
        static readonly string[] VerbsMale =
        {
            "сховав чужі інструменти", "підклав жабу в постіль", "розпустив плітки", "поцупив їжу зі складу",
            "облив когось водою", "розкидав дрова зі складу"
        };
        static readonly string[] VerbsFemale =
        {
            "сховала чужі інструменти", "підклала жабу в постіль", "розпустила плітки", "поцупила їжу зі складу",
            "облила когось водою", "розкидала дрова зі складу"
        };
        public static string Verb(PrankType t, bool female = false) =>
            (female ? VerbsFemale : VerbsMale)[Mathf.Clamp((int)t, 0, VerbsMale.Length - 1)];
    }
}
