using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.Technologies;

namespace VillageLife.God
{
    /// <summary>Milestones of the world (design doc 12: small tasks and long-term goals) with their faith rewards.</summary>
    public static class GoalCatalog
    {
        public const int Count = 14;

        static readonly string[] Names =
        {
            "Перша пара", "Перша дитина", "10 людей", "Перша хатина", "Перша технологія", "3 технології",
            "Дерев'яний будинок", "Друге поселення", "Торгівля між поселеннями", "25 людей", "3 покоління",
            "Дослідити 5 місць", "50 людей", "Усі технології"
        };

        static readonly string[] Hints =
        {
            "Створіть чоловіка й жінку поруч", "Подружжя народить дитину", "Населення світу: 10", "Люди збудують першу хатину",
            "Будь-яке поселення відкриє технологію", "Одне поселення знає 3 технології", "Перебудуйте хатину на будинок",
            "Заснуйте ще одне поселення або дочекайтеся переселенців", "Каравани між знайомими поселеннями",
            "Населення світу: 25", "Онуки перших людей", "Дослідники ходять по околицях", "Населення світу: 50",
            "Одне поселення знає всі технології"
        };

        static readonly float[] Rewards = { 10f, 15f, 15f, 15f, 15f, 20f, 25f, 30f, 25f, 30f, 35f, 25f, 50f, 80f };

        public static string Name(int id) => id >= 0 && id < Count ? Names[id] : "";
        public static string Hint(int id) => id >= 0 && id < Count ? Hints[id] : "";
        public static float Reward(int id) => id >= 0 && id < Count ? Rewards[id] : 0f;
    }

    /// <summary>
    /// Checks the milestones once a second; a completed goal posts "Досягнення: ..." and gives faith once.
    /// Completed ids are stored in the oldest settlement's SettlementData.GoalsDone (saved with it).
    /// </summary>
    public sealed class GoalSystem : MonoBehaviour
    {
        public static GoalSystem Instance { get; private set; }

        SettlementManager _settlements;
        GodPowers _god;
        float _timer;
        readonly float[] _current = new float[GoalCatalog.Count];
        readonly float[] _target = new float[GoalCatalog.Count];

        public void Init(SettlementManager settlements, GodPowers god)
        {
            Instance = this;
            _settlements = settlements;
            _god = god;
            for (int i = 0; i < GoalCatalog.Count; i++) _target[i] = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Settlement whose data stores the completed goals (the first one founded).</summary>
        SettlementData Anchor => _settlements != null && _settlements.Settlements.Count > 0 ? _settlements.Settlements[0] : null;

        public bool IsDone(int id)
        {
            var a = Anchor;
            return a != null && a.GoalsDone != null && a.GoalsDone.Contains(id);
        }

        public int DoneCount
        {
            get
            {
                var a = Anchor;
                return a != null && a.GoalsDone != null ? a.GoalsDone.Count : 0;
            }
        }

        /// <summary>Progress 0..1 and a "3 / 10" text, from the last check.</summary>
        public float Progress(int id, out string text)
        {
            if (id < 0 || id >= GoalCatalog.Count) { text = ""; return 0f; }
            float cur = Mathf.Min(_current[id], _target[id]);
            text = cur.ToString("0") + " / " + _target[id].ToString("0");
            return _target[id] > 0f ? Mathf.Clamp01(cur / _target[id]) : 0f;
        }

        void Update()
        {
            if (_settlements == null) return;
            _timer += Time.unscaledDeltaTime;
            if (_timer < 1f) return;
            _timer = 0f;
            Measure();
            var a = Anchor;
            if (a == null) return;
            if (a.GoalsDone == null) a.GoalsDone = new List<int>();
            for (int id = 0; id < GoalCatalog.Count; id++)
            {
                if (a.GoalsDone.Contains(id) || _current[id] < _target[id]) continue;
                a.GoalsDone.Add(id);
                float reward = GoalCatalog.Reward(id);
                if (_god != null) _god.AddFaith(reward);
                Notifications.Post("Досягнення: " + GoalCatalog.Name(id) + "! +" + reward.ToString("0") + " віри");
            }
        }

        void Measure()
        {
            int marriages = 0, births = 0, huts = 0, houses = 0, maxTechs = 0, trades = 0, explored = 0;
            var list = _settlements.Settlements;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                marriages += s.Marriages;
                births += s.Births;
                trades += s.TradesDone;
                explored += s.ExploredCount;
                if (s.Techs != null) maxTechs = Mathf.Max(maxTechs, s.Techs.Count);
                foreach (var b in s.Buildings)
                {
                    if (b == null || b.Type != BuildingType.Hut) continue;
                    if (b.Usable) huts++;
                    if (b.Level >= 2) houses++;
                }
            }
            int maxGeneration = 0;
            var people = _settlements.Villagers;
            for (int i = 0; i < people.Count; i++) if (people[i].Generation > maxGeneration) maxGeneration = people[i].Generation;
            int pop = _settlements.TotalPopulation;

            Set(0, marriages, 1);
            Set(1, births, 1);
            Set(2, pop, 10);
            Set(3, huts, 1);
            Set(4, maxTechs, 1);
            Set(5, maxTechs, 3);
            Set(6, houses, 1);
            Set(7, list.Count, 2);
            Set(8, trades, 1);
            Set(9, pop, 25);
            Set(10, maxGeneration, 3);
            Set(11, explored, 5);
            Set(12, pop, 50);
            Set(13, maxTechs, Mathf.Max(1, TechTree.Defs.Count));
        }

        void Set(int id, float current, float target)
        {
            _current[id] = current;
            _target[id] = target;
        }
    }
}
