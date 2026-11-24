using System.Collections.Generic;
using UnityEngine;
using VillageLife.Buildings;
using VillageLife.CameraSystem;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.Villagers.AI;

namespace VillageLife.UI
{
    /// <summary>
    /// Small speech / thought labels over the heads of villagers near the camera (max 12, nearest first):
    /// a short Ukrainian phrase from their state and personality (hunger, thirst, tiredness, illness, love,
    /// pregnancy, grief, work, fear of wolves, prayers, obeying the god). A phrase changes every ~8 s per villager
    /// (deterministic pick by id and time). Toggle: ThoughtBubbles.Enabled (checkbox in the goals panel).
    /// Not an IUiPanel: it never blocks world input.
    /// </summary>
    public sealed partial class ThoughtBubbles : MonoBehaviour
    {
        /// <summary>Show bubbles (default on).</summary>
        public static bool Enabled = true;

        public const float MaxDistance = 45f;
        public const int MaxBubbles = 12;
        const float PhraseSeconds = 8f;
        const float HeadHeight = 2.3f;

        SettlementManager _settlements;
        PlanetCamera _camera;
        SimulationClock _clock;
        InteractionController _interaction;
        GUIStyle _style;
        Texture2D _bg;

        struct Cached { public int Slot; public string Text; }
        readonly Dictionary<int, Cached> _cache = new Dictionary<int, Cached>();
        readonly VillagerView[] _near = new VillagerView[MaxBubbles];
        readonly float[] _nearDist = new float[MaxBubbles];
        // Stage 13: laid-out bubbles of this frame
        readonly Rect[] _rects = new Rect[MaxBubbles];
        readonly Vector2[] _anchors = new Vector2[MaxBubbles];
        readonly GUIContent[] _texts = new GUIContent[MaxBubbles];
        readonly bool[] _placed = new bool[MaxBubbles];
        int _nearCount;

        public void Init(SettlementManager settlements, PlanetCamera camera, SimulationClock clock, InteractionController interaction = null)
        {
            _settlements = settlements;
            _camera = camera;
            _clock = clock;
            _interaction = interaction;
            _settlements.VillagerRemoved += v => _cache.Remove(v.Id);
        }

        void OnDestroy()
        {
            if (_bg != null) Destroy(_bg);
        }

        void EnsureStyle()
        {
            if (_style != null && _bg != null) return;
            _bg = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            _bg.SetPixel(0, 0, new Color(1f, 0.98f, 0.92f, 0.92f));
            _bg.Apply();
            _style = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(7, 7, 3, 3)
            };
            _style.normal.background = _bg;
            _style.normal.textColor = new Color(0.15f, 0.12f, 0.1f);
        }

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (VillageLife.Afterlife.AfterlifeManager55.IsInAfterlife) return;   // Stage 58: hide Earth villager bubbles in Afterlife
            GUI.depth = 20;   // behind the panels (set for every event, not only Repaint)
            if (!Enabled || _settlements == null || _camera == null || _camera.Cam == null || UiPanels.IsHidden("bubbles")) return;
            if (Event.current.type != EventType.Repaint) return;
            if (_camera.Level == ZoomLevel.Planet) return;
            CollectNearest();
            if (_nearCount == 0) return;
            UiStyles.Ensure();
            EnsureStyle();
            UiScale.Apply();
            GUI.depth = 20;   // behind the panels
            var cam = _camera.Cam;
            float now = Time.unscaledTime;
            Color old = GUI.color;
            // Stage 13: lay the bubbles out nearest first, so two bubbles never cover each other: a bubble that does
            // not fit is lifted above its neighbour (a thin line still points at the speaker) or skipped this frame.
            for (int i = 0; i < _nearCount; i++)
            {
                _placed[i] = false;
                var view = _near[i];
                string text = Loc.Tr(PhraseFor(view.Data, now));
                if (string.IsNullOrEmpty(text)) continue;
                Vector3 head = view.transform.position + view.transform.up * HeadHeight;
                Vector3 sp = cam.WorldToScreenPoint(head);
                if (sp.z <= 0f) continue;
                Vector2 g = UiScale.ScreenToGui(new Vector2(sp.x, sp.y));
                var content = new GUIContent(text);
                Vector2 size = _style.CalcSize(content);
                Rect probe = new Rect(g.x - size.x * 0.5f - 3f, g.y - size.y - 8f, size.x + 6f, size.y + 4f);
                if (!ScreenLabelLayout.TryPlace(ref probe, size.y + 6f, 3)) continue;
                _rects[i] = new Rect(probe.x + 3f, probe.y + 2f, size.x, size.y);
                _anchors[i] = g;
                _texts[i] = content;
                _placed[i] = true;
            }
            for (int i = _nearCount - 1; i >= 0; i--)   // farthest first, nearest on top
            {
                if (!_placed[i]) continue;
                Rect r = _rects[i];
                Vector2 g = _anchors[i];
                float alpha = Mathf.Clamp01(1.25f - _nearDist[i] / MaxDistance);
                GUI.color = new Color(1f, 1f, 1f, Mathf.Max(0.35f, alpha));
                GUI.Label(r, _texts[i], _style);
                var tail = new Color(1f, 0.98f, 0.92f, 0.9f * GUI.color.a);
                float tx = Mathf.Clamp(g.x, r.x + 6f, r.xMax - 6f);
                float gap = (g.y - 6f) - r.yMax;
                if (gap > 8f) UiStyles.Swatch(new Rect(tx - 1f, r.yMax, 2f, gap), tail);   // lifted: a leader line
                else
                {
                    UiStyles.Swatch(new Rect(tx - 3f, r.yMax, 6f, 3f), tail);
                    UiStyles.Swatch(new Rect(tx - 1.5f, r.yMax + 3f, 3f, 3f), tail);
                }
            }
            GUI.color = old;
        }

        void CollectNearest()
        {
            _nearCount = 0;
            Vector3 camPos = _camera.Cam.transform.position;
            float max = MaxDistance * MaxDistance;
            var list = _settlements.Villagers;
            for (int i = 0; i < list.Count; i++)
            {
                var v = list[i];
                if (!v.Alive || v.Possessed) continue;   // Stage 67: God in a human body never pops autonomous villager speech bubbles!
                var view = _settlements.GetView(v.Id);
                if (view == null || !view.gameObject.activeInHierarchy) continue;
                if (v.Action == ActionType.Sleep && v.Phase == ActionPhase.Performing && v.HomeBuildingId >= 0) continue; // inside the hut
                float d = (view.transform.position - camPos).sqrMagnitude;
                if (d > max) continue;
                Insert(view, d);
            }
            for (int i = 0; i < _nearCount; i++) _nearDist[i] = Mathf.Sqrt(_nearDist[i]);
        }

        void Insert(VillagerView view, float d)
        {
            if (_nearCount == MaxBubbles && d >= _nearDist[_nearCount - 1]) return;
            int i = _nearCount < MaxBubbles ? _nearCount++ : MaxBubbles - 1;
            while (i > 0 && _nearDist[i - 1] > d)
            {
                _near[i] = _near[i - 1];
                _nearDist[i] = _nearDist[i - 1];
                i--;
            }
            _near[i] = view;
            _nearDist[i] = d;
        }

        string PhraseFor(VillagerData v, float now)
        {
            int slot = Mathf.FloorToInt((now + (v.Id % 13) * 0.61f) / PhraseSeconds);
            if (_cache.TryGetValue(v.Id, out var c) && c.Slot == slot) return c.Text;
            string text = Compose(v, slot);
            _cache[v.Id] = new Cached { Slot = slot, Text = text };
            return text;
        }

        static string Pick(string[] list, VillagerData v, int slot) => list[Mathf.Abs(v.Id * 7 + slot * 13) % list.Length];

        static string G(VillagerData v, string male, string female) => v.Gender == Gender.Female ? female : male;

        // ---------------------------------------------------------------- phrases

        static readonly string[] Carried = { "Ой, я лечу!", "Обережно, Творце!", "Яка висота!" };
        static readonly string[] Scared = { "Тут вовки...", "Страшно!", "Чуєте виття?", "Тікаймо!" };
        static readonly string[] Fleeing = { "Вовки! Тікаймо!", "Рятуйте!", "Швидше додому!" };
        static readonly string[] Sick = { "Мені погано...", "Голова болить...", "Кхе-кхе...", "Мене морозить..." };
        static readonly string[] Thirsty = { "Пити...", "Так хочеться води!", "У горлі пересохло" };
        static readonly string[] Hungry = { "Їсти хочеться...", "Живіт бурчить", "Де б знайти їжі?" };
        static readonly string[] Obey = { "Слухаюся, Творце!", "Як скажеш!", "Воля Творця!" };
        static readonly string[] Pregnant = { "Скоро буде маля!", "Маля штовхається", "Як назвемо дитину?" };
        static readonly string[] Grief = { "Сумую...", "Бракує рідних...", "Важко на серці..." };
        static readonly string[] Berries = { "Ягідка до ягідки...", "Солодкі ягоди!", "Кошик майже повний" };
        static readonly string[] Fish = { "Клює!", "Ну ж бо, рибко...", "Буде юшка!" };
        static readonly string[] Wood = { "Тук-тук!", "Ще одне дерево...", "Деревина для хат" };
        static readonly string[] StoneWork = { "Камінь до каменю...", "Важкий камінь!", "Буде кам'яний дім" };
        // Stage 30: the same work before the village knows masonry / cooking (people never speak of what they do not know)
        static readonly string[] StoneWorkEarly30 = { "Камінь до каменю...", "Важкий камінь!", "Згодиться в господарстві" };
        static readonly string[] FishEarly30 = { "Клює!", "Ну ж бо, рибко...", "Буде вечеря!" };
        static readonly string[] Deliver = { "Несу до запасів", "Важкувато...", "Ще трохи!" };
        static readonly string[] Build = { "Будуємо дім!", "Ще кілька колод...", "Стіни ростуть!" };
        static readonly string[] Eat = { "Смачно!", "Ммм, ситно", "Дякую за їжу!" };
        static readonly string[] Drink = { "Яка свіжа вода!", "Ах, добре!" };
        static readonly string[] Sleep = { "Хрр...", "Zzz..." };
        static readonly string[] Rest = { "Перепочину трохи", "Ох, ноги гудуть", "Гарно тут сидіти" };
        static readonly string[] Play = { "Наздоганяй!", "Ха-ха-ха!", "Я найшвидший!", "Грай зі мною!" };
        static readonly string[] Study = { "Чому зорі світять?", "Запам'ятаю це...", "Мудрість предків", "Цікаво..." };
        static readonly string[] Explore = { "Що там за пагорбом?", "Нові землі!", "Треба розвідати" };
        static readonly string[] Celebrate = { "Свято!", "Танцюймо!", "Слава Творцю!", "Як весело!" };
        static readonly string[] Move = { "Іду, куди велено", "Слухаюся!" };
        static readonly string[] Happy = { "Гарний день!", "Як добре жити!", "Життя прекрасне" };
        static readonly string[] Bored = { "Нудно...", "Чим би зайнятися?", "Ех..." };
        static readonly string[] Lazy = { "Ліньки щось робити...", "Може, завтра...", "Полежати б" };
        static readonly string[] Curious = { "Цікаво, що там далі?", "А що як...", "Скільки всього довкола!" };
        static readonly string[] Lonely = { "З ким би поговорити?", "Сумно самому" };
        // Stage 14: words that match what is really happening
        static readonly string[] Burning = { "Горю! Води!", "Рятуйте, горю!", "А-а-а! Вогонь!" };
        static readonly string[] Funeral = { "Прощавай...", "Спочивай з миром", "Несемо в останню путь" };
        static readonly string[] FleeGod = { "Кара небесна!", "Рятуйтеся!", "Боже, помилуй!" };
        static readonly string[] FleeFire = { "Пожежа! Тікаймо!", "Вогонь! Рятуйтеся!" };
        static readonly string[] FleeBear = { "Ведмідь! Рятуйтеся!", "Тікайте, ведмідь!" };
        static readonly string[] FleeBeast = { "Звір! Тікаймо!", "Рятуйте!" };
        static readonly string[] Den = { "Тут десь лігво звірів...", "Обережно, звірі близько" };
        static readonly string[] Uneasy = { "Неспокійно на душі...", "Щось мені тривожно" };

        string Compose(VillagerData v, int slot)
        {
            var rt = _settlements.GetRuntime(v.SettlementId);
            bool selected = _interaction != null && _interaction.Selected != null && _interaction.Selected.Data == v;
            bool odd = ((slot + v.Id) & 1) == 1;

            if (v.Carried) return Pick(Carried, v, slot);
            if (v.BurnMinutes > 0f) return Pick(Burning, v, slot);
            if (v.Undertaker) return Pick(Funeral, v, slot);
            string mourn = MourningThought(v, rt, slot);   // Stage 15: at a funeral
            if (mourn != null) return mourn;
            if (v.Action == ActionType.Flee) return FleeThought(v, rt, slot);
            if (rt != null && (rt.DangerAt(v.Position) > 0f || v.Need(NeedType.Safety) < 35f))
            {
                string fear = ScaredThought(v, rt, slot);
                if (fear != null) return fear;
            }
            if (v.Sick) return Pick(Sick, v, slot);
            if (v.Need(NeedType.Water) < 30f && v.Action != ActionType.Drink) return Pick(Thirsty, v, slot);
            if (v.Need(NeedType.Food) < 30f && v.Action != ActionType.Eat) return Pick(Hungry, v, slot);
            if ((v.Need(NeedType.Sleep) < 25f || v.Need(NeedType.Rest) < 20f) && v.Action != ActionType.Sleep && v.Action != ActionType.Rest)
                return Pick(new[] { "Очі злипаються...", G(v, "Втомився...", "Втомилася..."), "Сили закінчуються" }, v, slot);

            double minutes = _clock != null ? _clock.State.TotalMinutes : 0.0;
            if (VillagerBrain.IsObeying(v, minutes) && v.ActionMinutes < 25f) return Pick(Obey, v, slot);

            // The settlement prays: some people kneel in thought.
            var prayer = PrayerInfo.Of(rt != null ? rt.Data : null);
            bool free = v.Action == ActionType.Idle || v.Action == ActionType.Rest || v.Action == ActionType.Wander || v.Action == ActionType.Study;
            if (prayer != PrayerType.None && free && (v.Id + slot) % 3 == 0) return PrayerInfo.Bubble(prayer);

            string situation = SituationThought(v, rt, slot, odd, free);   // Stage 27: words that fit what is going on around
            if (situation != null) return situation;

            if (v.Pregnant && odd) return Pick(Pregnant, v, slot);
            if (rt != null && (RelativeDied(v, rt) || (v.Happiness < 35f && v.AgeYears < 14f && MissingParent(v))) && odd) return Pick(Grief, v, slot);
            string love = LoveThought(v, slot);
            if (love != null && odd) return love;

            string act = ActionThought(v, rt, slot);
            // Calm everyday thoughts appear only every other phrase (less clutter); the selected villager always talks.
            if (!selected && !odd && (v.Action == ActionType.Idle || v.Action == ActionType.Wander || v.Action == ActionType.Sleep)) return null;
            return act;
        }

        // ---------------------------------------------------------------- Stage 14: the real cause

        string FleeThought(VillagerData v, SettlementRuntime rt, int slot)
        {
            var threat = rt != null ? rt.NearestThreat(v.Position, 35f) : null;
            if (threat != null)
                return Pick(threat.Kind == VillageLife.Animals.AnimalKind.Wolf ? Fleeing : threat.Kind == VillageLife.Animals.AnimalKind.Bear ? FleeBear : FleeBeast, v, slot);
            if (_settlements.FireNear(v.Position, 18f)) return Pick(FleeFire, v, slot);
            return Pick(FleeGod, v, slot);
        }

        string ScaredThought(VillagerData v, SettlementRuntime rt, int slot)
        {
            var threat = rt.NearestThreat(v.Position, 35f);
            if (threat != null)
                return Pick(threat.Kind == VillageLife.Animals.AnimalKind.Wolf ? Scared : threat.Kind == VillageLife.Animals.AnimalKind.Bear ? FleeBear : FleeBeast, v, slot);
            if (_settlements.FireNear(v.Position, 18f)) return Pick(FleeFire, v, slot);
            if (rt.DangerAt(v.Position) > 0f) return Pick(Den, v, slot);
            return ((slot + v.Id) & 1) == 1 ? Pick(Uneasy, v, slot) : null;
        }

        bool RelativeDied(VillagerData v, SettlementRuntime rt)
        {
            var list = rt.Data.Corpses;
            if (list == null) return false;
            foreach (var c in list)
                if (c.VillagerId == v.SpouseId || c.VillagerId == v.MotherId || c.VillagerId == v.FatherId ||
                    (v.ChildrenIds != null && v.ChildrenIds.Contains(c.VillagerId))) return true;
            return false;
        }

        string BuildThought(VillagerData v, SettlementRuntime rt, int slot)
        {
            var b = rt != null ? rt.GetBuilding(v.TargetBuildingId) : null;
            if (v.Undertaker) return Pick(Funeral, v, slot);
            if (b == null) return Pick(Build, v, slot);
            if (b.Burned) return Pick(new[] { "Розбираємо згарище...", "Відбудуємо!" }, v, slot);
            switch (b.Type)
            {
                case BuildingType.Hut: return b.TargetLevel >= 3 ? "Кам'яний дім буде міцним" : b.TargetLevel == 2 ? "Будуємо новий дім!" : Pick(Build, v, slot);
                case BuildingType.Storehouse: return "Склад для запасів";
                case BuildingType.Farm: return "Обробляємо поле";
                case BuildingType.Well: return "Копаємо колодязь";
                case BuildingType.Pen: return "Ставимо загін";
                case BuildingType.Watchtower: return "Вежа росте!";
                case BuildingType.Workshop: return "Майстерня буде!";
                case BuildingType.Granary: return "Комора для зерна";
                case BuildingType.Shrine: return "Церква для Творця";   // Stage 31
                case BuildingType.Smithy: return "Кузня буде!";
                case BuildingType.Tavern: return "Скоро корчма!";
                case BuildingType.Barn: return "Хлів для худоби";
                case BuildingType.School: return "Школа для дітей!";   // Fix pack 6B
                case BuildingType.Garden: return Pick(new[] { "Тут буде сад!", "Яблуні, груші, вишні...", "Огорожу ставимо міцну" }, v, slot);   // Stage 27
            }
            return Pick(Build, v, slot);
        }

        bool MissingParent(VillagerData v) =>
            (v.MotherId >= 0 && _settlements.GetVillager(v.MotherId) == null) || (v.FatherId >= 0 && _settlements.GetVillager(v.FatherId) == null);

        /// <summary>Stage 15: words of love that fit: the name always in the nominative, "far" words only when apart.</summary>
        string LoveThought(VillagerData v, int slot)
        {
            if (v.IsMarried)
            {
                var sp = _settlements.GetVillager(v.SpouseId);
                if (sp == null || !sp.Alive || (slot % 4) != 1) return null;
                bool near = Near(v, sp, 12f);
                if (near) return Pick(new[] { (v.Gender == Gender.Female ? "Мій коханий — " : "Моя кохана — ") + sp.FirstName, "Добре, коли поруч " + sp.FirstName }, v, slot);
                return Pick(new[] { "Як там " + sp.FirstName + "?", "Скоріше б додому..." }, v, slot);
            }
            if (v.AgeYears < 16f) return null;
            VillagerData best = null;
            float bestValue = 35f;
            foreach (var r in v.Relationships)
            {
                if (r.Value < bestValue) continue;
                var o = _settlements.GetVillager(r.OtherId);
                if (o == null || !o.Alive || !SocialUtil.CanCourt(v, o)) continue;
                best = o;
                bestValue = r.Value;
            }
            if (best == null || !Near(v, best, 15f)) return null;   // only when the loved one is in sight
            string nice = best.Gender == Gender.Female ? " така гарна..." : " такий гарний...";
            return Pick(new[] { "Ех, " + best.FirstName + "...", best.FirstName + nice, "Коли поруч " + best.FirstName + ", серце б'ється" }, v, slot);
        }

        bool Near(VillagerData a, VillagerData b, float dist)
        {
            var va = _settlements.GetView(a.Id);
            var vb = _settlements.GetView(b.Id);
            return va != null && vb != null && (va.transform.position - vb.transform.position).sqrMagnitude < dist * dist;
        }

        static readonly string[] MournFamily = { "Прощавай, рідненький...", "Як же ми без тебе...", "Чому так рано..." };
        static readonly string[] MournOthers = { "Вічна пам'ять", "Спочивай з миром", "Гарна була людина..." };
        static readonly string[] ToFuneral = { "Іду на похорон...", "Треба попрощатися" };

        /// <summary>Stage 15: words of a mourner (walking to the funeral or standing at the grave), by closeness to the dead.</summary>
        string MourningThought(VillagerData v, SettlementRuntime rt, int slot)
        {
            if (v.MourningFor < 0) return null;
            bool family = v.SpouseId == v.MourningFor || v.MotherId == v.MourningFor || v.FatherId == v.MourningFor ||
                          (v.ChildrenIds != null && v.ChildrenIds.Contains(v.MourningFor));
            bool standing = _clock != null && v.HoldUntil > _clock.State.TotalMinutes;
            if (!standing) return Pick(ToFuneral, v, slot);
            return family || SocialUtil.ValueOf(v, v.MourningFor) >= 45f ? Pick(MournFamily, v, slot) : Pick(MournOthers, v, slot);
        }

        string ActionThought(VillagerData v, SettlementRuntime rt, int slot)
        {
            switch (v.Action)
            {
                case ActionType.Work:
                    if (v.Delivering) return Pick(Deliver, v, slot);
                    return v.WorkType == ResourceType.Fish ? Pick(Knows30(rt?.Data, VillageLife.Technologies.TechId.Cooking) ? Fish : FishEarly30, v, slot) : v.WorkType == ResourceType.Wood ? Pick(Wood, v, slot) :
                           v.WorkType == ResourceType.Stone ? Pick(Knows30(rt?.Data, VillageLife.Technologies.TechId.Masonry) ? StoneWork : StoneWorkEarly30, v, slot) : GatherThought(v, rt, slot);   // Stage 27 (Stage 30: by what is known)
                case ActionType.Build: return BuildThought(v, rt, slot);
                case ActionType.Eat: return Pick(Eat, v, slot);
                case ActionType.Drink: return Pick(Drink, v, slot);
                case ActionType.Sleep: return Pick(Sleep, v, slot);
                case ActionType.Rest: return Pick(Rest, v, slot);
                case ActionType.Play: return Pick(Play, v, slot);
                case ActionType.Study: return Pick(Study, v, slot);
                case ActionType.Explore: return Pick(Explore, v, slot);
                case ActionType.Celebrate: return Pick(Celebrate, v, slot);
                case ActionType.MoveOrder: return Pick(Move, v, slot);
                case ActionType.Socialize:
                {
                    return SocialLine(v, rt, slot);   // Stage 27: talk about what really happens
                }
                case ActionType.Heal:
                {
                    var p = _settlements.GetVillager(v.PartnerId);
                    return Pick(new[] { "Тримайся" + (p != null ? ", " + p.FirstName : "") + "!", "Ці трави допоможуть", "Скоро одужаєш" }, v, slot);
                }
                default:
                    if (v.Happiness > 75f) return Pick(Happy, v, slot);
                    if (v.Traits.Diligence < 0.3f) return Pick(Lazy, v, slot);
                    if (v.Traits.Curiosity > 0.7f) return Pick(Curious, v, slot);
                    if (v.Need(NeedType.Social) < 40f) return Pick(Lonely, v, slot);
                    if (v.Happiness < 45f) return Pick(Bored, v, slot);
                    if (rt != null && rt.Data.PrayersAnswered > 0 && v.Happiness > 65f && (slot % 5) == 0) return "Дякую, Творце!";
                    return null;   // Stage 15: nothing to say without a reason
            }
        }
    }
}
