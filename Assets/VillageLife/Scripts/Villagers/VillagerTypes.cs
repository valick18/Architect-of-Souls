using System;
using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.Villagers
{
    public enum Gender { Male, Female }
    public enum LifeStage { Child, Teen, Adult, Elder }
    public enum ActionType { Idle, Wander, Eat, Drink, Sleep, Rest, Socialize, Work, MoveOrder, Flee, Build, Play, Study, Explore, Heal, Celebrate, Tame, Hunt, Herd, Fight, Pray, PlayMusic }
    public enum ActionPhase { Moving, Performing }

    public static class ActionInfo
    {
        static readonly string[] Names =
        {
            "вільний час", "прогулюється", "їсть", "п'є воду", "спить", "відпочиває",
            "спілкується", "працює", "виконує наказ (йде до точки)", "тікає від небезпеки", "будує", "грається", "вивчає світ біля вогнища", "досліджує околиці", "лікує хворого", "святкує",
            "приручає тварину", "полює", "пасе худобу", "б'ється з хижаком", "молиться", "грає на музичному інструменті"
        };
        public static string GetName(ActionType a) => Names[(int)a];

        /// <summary>Fix pack 6B: the action as the panels show it (a lesson at the school reads as such).</summary>
        public static string Describe(VillagerData v) =>
            v == null ? "" : v.Action == ActionType.Study && v.TargetBuildingId >= 0
                ? (v.Profession == VillageLife.Jobs.Profession.Scholar ? "навчає дітей у школі" : "навчається в школі") : GetName(v.Action);
    }

    [Serializable]
    public sealed class Appearance
    {
        public Color Skin, Hair, Clothes, Pants;
        public float Height = 1f;
        public float Build = 1f;
        public int HairStyle;
        /// <summary>Stage 27 (races of the god): 0 ordinary ears, 1 pointed, 2 long (elven), 3 big round.</summary>
        public int Ears;
        /// <summary>Stage 27: 0 no horns, 1 small, 2 big curved, 3 straight long.</summary>
        public int Horns;
        /// <summary>Stage 27: 0 no tail, 1 a thin tail, 2 a bushy tail.</summary>
        public int Tail;
        /// <summary>Stage 27: size of the head (0 in old saves = 1).</summary>
        public float HeadSize = 1f;
        /// <summary>Stage 27: 0 = eyes from the hair (as before), 1..8 = RaceEyeColors[i-1].</summary>
        public int EyeColor;
        /// <summary>Stage 27: colour of horns (alpha 0 = ivory).</summary>
        public Color HornColor;
        /// <summary>Stage 27: 0 = the haircut is chosen by fate (as before), 1..12 = a fixed haircut (HairCutNames).</summary>
        public int HairCut;
        /// <summary>Stage 27: 0 = by fate, 1 no beard, 2 full beard, 3 moustache, 4 goatee (grown men).</summary>
        public int Beard;
        public static readonly string[] HairCutNames = { "Як випаде", "Лиса", "Підкова", "Коротка", "На проділ", "Кошлата", "Кучерява", "Довга", "Хвіст", "Гулька", "Коса", "Дві коси", "Довгі кучері" };
        public static readonly string[] BeardNames = { "Як випаде", "Без бороди", "Повна борода", "Вуса", "Цапина борідка" };

        public float HeadScale => HeadSize > 0.01f ? Mathf.Clamp(HeadSize, 0.8f, 1.3f) : 1f;

        public static readonly string[] EarNames = { "Звичайні", "Гострі", "Довгі", "Великі круглі" };
        public static readonly string[] HornNames = { "Без рогів", "Малі роги", "Великі закручені", "Прямі довгі" };
        public static readonly string[] TailNames = { "Без хвоста", "Тонкий хвіст", "Пухнастий хвіст" };
        public static readonly string[] EyeNames = { "Як у роду", "Карі", "Горіхові", "Блакитні", "Зелені", "Сірі", "Золоті", "Червоні", "Фіалкові" };

        /// <summary>Stage 27: a copy (the god's template of a race is never changed by its members).</summary>
        public Appearance Clone()
        {
            return new Appearance
            {
                Skin = Skin, Hair = Hair, Clothes = Clothes, Pants = Pants, Height = Height, Build = Build, HairStyle = HairStyle,
                Ears = Ears, Horns = Horns, Tail = Tail, HeadSize = HeadSize, EyeColor = EyeColor, HornColor = HornColor,
                HairCut = HairCut, Beard = Beard
            };
        }

        static readonly Color[] SkinTones = { new Color(0.98f, 0.84f, 0.72f), new Color(0.92f, 0.74f, 0.60f), new Color(0.80f, 0.60f, 0.45f), new Color(0.62f, 0.44f, 0.32f), new Color(0.45f, 0.31f, 0.22f) };
        static readonly Color[] HairTones = { new Color(0.10f, 0.08f, 0.07f), new Color(0.30f, 0.18f, 0.10f), new Color(0.55f, 0.36f, 0.18f), new Color(0.85f, 0.70f, 0.40f), new Color(0.60f, 0.22f, 0.10f) };
        static readonly Color[] ClothTones = { new Color(0.70f, 0.25f, 0.20f), new Color(0.25f, 0.45f, 0.70f), new Color(0.85f, 0.65f, 0.25f), new Color(0.35f, 0.55f, 0.30f), new Color(0.55f, 0.35f, 0.60f), new Color(0.80f, 0.78f, 0.70f), new Color(0.45f, 0.30f, 0.20f) };

        public static Appearance Random(System.Random rng, Gender g)
        {
            return new Appearance
            {
                Skin = SkinTones[rng.Next(SkinTones.Length)],
                Hair = HairTones[rng.Next(HairTones.Length)],
                Clothes = ClothTones[rng.Next(ClothTones.Length)],
                Pants = Color.Lerp(ClothTones[rng.Next(ClothTones.Length)], Color.black, 0.45f),
                Height = (g == Gender.Male ? 1.03f : 0.97f) * (0.92f + (float)rng.NextDouble() * 0.16f),
                Build = 0.88f + (float)rng.NextDouble() * 0.27f,
                HairStyle = g == Gender.Female ? 1 + rng.Next(2) : rng.Next(2) * 3
            };
        }

        /// <summary>Child look: skin and hair blended from the parents, own clothes, small random height variation.</summary>
        public static Appearance Inherit(Appearance mother, Appearance father, System.Random rng, Gender g)
        {
            var a = Random(rng, g);
            float k = (float)rng.NextDouble();
            a.Skin = Color.Lerp(mother.Skin, father.Skin, k);
            a.Hair = rng.NextDouble() < 0.5 ? mother.Hair : father.Hair;
            float h = Mathf.Lerp(mother.Height / (g == Gender.Male ? 0.97f : 1.03f), father.Height, 0.5f);
            a.Height = Mathf.Clamp(h * (0.96f + (float)rng.NextDouble() * 0.08f), 0.85f, 1.18f);
            a.Build = Mathf.Clamp(Mathf.Lerp(mother.Build, father.Build, 0.5f) + ((float)rng.NextDouble() - 0.5f) * 0.1f, 0.85f, 1.2f);
            // Stage 27: the features of the parents' race (ears, horns, tail, eyes, head) are passed on
            var from = rng.NextDouble() < 0.5 ? mother : father;
            a.Ears = from.Ears;
            a.Horns = (rng.NextDouble() < 0.5 ? mother : father).Horns;
            a.Tail = (rng.NextDouble() < 0.5 ? mother : father).Tail;
            a.HeadSize = Mathf.Lerp(mother.HeadScale, father.HeadScale, 0.5f);
            a.EyeColor = (rng.NextDouble() < 0.5 ? mother : father).EyeColor;
            a.HornColor = Color.Lerp(mother.HornColor, father.HornColor, 0.5f);
            return a;
        }
    }

    /// <summary>
    /// Personality axes in [0,1]. Opposite poles from the design doc are one axis:
    /// Diligence (low = laziness), Bravery (low = cowardice).
    /// </summary>
    [Serializable]
    public sealed class PersonalityTraits
    {
        public float Diligence, Curiosity, Bravery, Sociability, Friendliness, Aggression, Intelligence, LearningAptitude;

        public const int Count = 8;
        public static readonly string[] Names =
            { "Працьовитість", "Допитливість", "Сміливість", "Комунікабельність", "Дружелюбність", "Агресивність", "Інтелект", "Навчання" };
        static readonly string[] LowNames = { "Лінощі", null, "Боягузтво", "Замкненість", null, null, null, null };

        public float this[int i]
        {
            get
            {
                switch (i)
                {
                    case 0: return Diligence; case 1: return Curiosity; case 2: return Bravery; case 3: return Sociability;
                    case 4: return Friendliness; case 5: return Aggression; case 6: return Intelligence; default: return LearningAptitude;
                }
            }
            set
            {
                switch (i)
                {
                    case 0: Diligence = value; break; case 1: Curiosity = value; break; case 2: Bravery = value; break;
                    case 3: Sociability = value; break; case 4: Friendliness = value; break; case 5: Aggression = value; break;
                    case 6: Intelligence = value; break; default: LearningAptitude = value; break;
                }
            }
        }

        public static PersonalityTraits Random(System.Random rng)
        {
            var t = new PersonalityTraits();
            for (int i = 0; i < Count; i++)
                t[i] = Mathf.Clamp01((float)((rng.NextDouble() + rng.NextDouble() + rng.NextDouble()) / 3.0) * 1.3f - 0.15f);
            return t;
        }

        /// <summary>Stage 27: a copy of the character.</summary>
        public PersonalityTraits Clone()
        {
            var t = new PersonalityTraits();
            for (int i = 0; i < Count; i++) t[i] = this[i];
            return t;
        }

        /// <summary>Children inherit the parents' average with personal variation (and their own temperament).</summary>
        public static PersonalityTraits Inherit(PersonalityTraits a, PersonalityTraits b, System.Random rng)
        {
            var t = new PersonalityTraits();
            for (int i = 0; i < Count; i++)
            {
                float avg = (a[i] + b[i]) * 0.5f;
                float own = (float)rng.NextDouble();
                t[i] = Mathf.Clamp01(Mathf.Lerp(avg, own, 0.35f) + ((float)rng.NextDouble() - 0.5f) * 0.15f);
            }
            return t;
        }

        /// <summary>Most pronounced traits as readable labels (e.g. "Сміливість", "Лінощі").</summary>
        public List<string> Describe()
        {
            var list = new List<string>();
            for (int i = 0; i < Count; i++)
            {
                if (this[i] >= 0.72f) list.Add(Names[i]);
                else if (this[i] <= 0.28f && LowNames[i] != null) list.Add(LowNames[i]);
            }
            return list;
        }
    }
}
