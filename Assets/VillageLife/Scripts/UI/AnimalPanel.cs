using System.Text;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Animals;
using VillageLife.Core;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.UI.Toolkit;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 25 (UI Toolkit): info window of the animal the god clicked (InteractionController.SelectedAnimal):
    /// species, wild / tame, age, health, hunger, state, sex, herd, produce. Refreshes twice a second; closes
    /// with the animal's death, Esc or a click on empty ground (the controller clears the selection).
    /// </summary>
    public sealed class AnimalPanel : MonoBehaviour
    {
        const float AdultDays = 10f;

        InteractionController _interaction;
        SettlementManager _settlements;
        VisualElement _win, _body;
        Label _title;
        AnimalView _shown;
        float _refresh;

        public void Init(InteractionController interaction, SettlementManager settlements)
        {
            _interaction = interaction;
            _settlements = settlements;
        }

        void Update()
        {
            if (_interaction == null) return;
            if (_win == null) Build();
            if (_win == null) return;
            var a = _interaction.SelectedAnimal;
            bool show = a != null && a.Data != null && a.Data.Alive && !MainMenuPanel.IsBlocking;
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) { _shown = null; return; }
            _refresh -= Time.unscaledDeltaTime;
            if (_shown == a && _refresh > 0f) return;
            _shown = a;
            _refresh = 0.5f;
            Fill(a.Data);
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui.Root == null) return;
            _win = UiToolkitRoot.Window("Тварина", Close, 340);
            _win.style.right = 20;
            _win.style.top = 120;
            _title = UiToolkitRoot.Label("", 17, UiToolkitRoot.Text, true);
            _win.Add(_title);
            _body = new VisualElement();
            _body.style.marginTop = 4;
            _body.style.marginBottom = 8;
            _win.Add(_body);
            // Stage 30 (task part 5): the god acts on the animal from its card
            var acts = UiToolkitRoot.Row();
            acts.style.marginBottom = 6;
            var kill = UiToolkitRoot.Button("Вбити", null, KillShown);
            kill.style.flexGrow = 1;
            acts.Add(kill);
            var shoo = UiToolkitRoot.Button("Прогнати", null, ShooShown);
            shoo.style.flexGrow = 1;
            acts.Add(shoo);
            _win.Add(acts);
            var row = UiToolkitRoot.Row();
            row.Add(UiToolkitRoot.Button("Вселитися (G)", null, () =>
            {
                var cur = _interaction.SelectedAnimal;
                if (cur != null && cur.Data != null && AnimalManager.Instance != null)
                {
                    AnimalManager.Instance.TogglePossessAnimal48(cur.Data);
                    bool on = AnimalManager.Instance.PossessedAnimalId48 == cur.Data.Id;
                    if (on) _interaction.FocusOnSelectedAnimal();
                    Notifications.Post(on ? "Ви вселилися у тварину (WASD — рух, G або Esc — вийти)" : "Ви залишили тіло тварини");
                }
            }));
            row.Add(UiToolkitRoot.Button("Слідувати камерою", null, () => _interaction.FocusOnSelectedAnimal()));
            row.Add(UiToolkitRoot.Button("Закрити", null, Close));
            _win.Add(row);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        void Close() => _interaction.SelectAnimal(null);

        void KillShown()
        {
            var a = _interaction.SelectedAnimal;
            var mgr = AnimalManager.Instance;
            if (a == null || a.Data == null || mgr == null) return;
            Vector3 at = a.Data.Position;
            mgr.GodKill(a.Data, out string msg);
            if (msg != null) Notifications.Post(msg, at);
            _interaction.SelectAnimal(null);
        }

        void ShooShown()
        {
            var a = _interaction.SelectedAnimal;
            var mgr = AnimalManager.Instance;
            if (a == null || a.Data == null || mgr == null) return;
            mgr.DriveAway(a.Data, out string msg);
            if (msg != null) Notifications.Post(msg, a.Data.Position);
            _shown = null;   // refresh the card now
        }

        string TargetText(AnimalData d)
        {
            if (d.TargetVillagerId >= 0)
            {
                var v = _settlements != null ? _settlements.GetVillager(d.TargetVillagerId) : null;
                if (v != null && v.Alive) return (d.State == AnimalState.Attack ? "атакує: " : "переслідує: ") + v.FullName;
            }
            if (d.TargetAnimalId >= 0)
            {
                var o = AnimalManager.Instance != null ? AnimalManager.Instance.Get(d.TargetAnimalId) : null;
                if (o != null && o.Alive) return "полює на: " + o.Name;
            }
            return "немає";
        }

        void Fill(AnimalData d)
        {
            var info = d.Info;
            _title.text = Cap(info.Name) + (d.Tame ? " · свійська" : " · дика");
            _body.Clear();
            string owner = null;
            if (d.Tame)
            {
                var s = d.OwnerSettlementId >= 0 && _settlements != null ? _settlements.GetSettlement(d.OwnerSettlementId) : null;
                owner = s != null ? "поселення «" + s.Name + "»" : "без господаря";
            }
            Line("Вид", info.Name + (info.Diet == AnimalDiet.Predator ? " (хижак)" : info.Diet == AnimalDiet.Omnivore ? " (всеїдна)" : " (травоїдна)"));
            Line("Статус", d.Tame ? "свійська, " + owner : "дика");
            if (d.Kind == AnimalKind.Dog && d.Tame && d.OwnerVillagerId67 >= 0 && _settlements != null)
            {
                var dogOwner = _settlements.GetVillager(d.OwnerVillagerId67);
                if (dogOwner != null && dogOwner.Alive)
                    Line("Господар", dogOwner.FullName + " (захищає власника)", new Color(0.75f, 0.94f, 0.65f));
            }
            Line("Стать", d.Male ? "самець" : "самка");
            Line("Вік", Mathf.FloorToInt(d.AgeDays) + " дн. (" + (d.AgeDays >= AdultDays ? "доросла" : "молода") + ")");
            Line("Здоров'я", Mathf.RoundToInt(d.Health) + " / " + Mathf.RoundToInt(d.MaxHealth), d.Health < d.MaxHealth * 0.3f ? UiToolkitRoot.Warn : UiToolkitRoot.Text);
            Line("Ситість", Mathf.RoundToInt(d.Hunger) + " / 100", d.Hunger < 25f ? UiToolkitRoot.Warn : UiToolkitRoot.Text);
            Line("Стан", StateName(d.State));
            Line("Ціль", TargetText(d), d.TargetVillagerId >= 0 ? UiToolkitRoot.Warn : UiToolkitRoot.Text);   // Stage 30
            if (d.Raider) Line("Набіг", "нападає на поселення", UiToolkitRoot.Warn);
            var mgr = AnimalManager.Instance;
            if (mgr != null && d.ShooedUntil > mgr.NowMinutes)
                Line("Прогнана", "тримається далеко від селища ще " + Mathf.CeilToInt((float)((d.ShooedUntil - mgr.NowMinutes) / 60.0)) + " год.");
            Line("Череда", HerdText(d, info));
            if (d.Tame && info.Product != AnimalProduct.None)
            {
                var sb = new StringBuilder();
                sb.Append(AnimalInfo.ProductName(info.Product)).Append(": ").Append(d.Produce.ToString("0.0"));
                if (info.Product2 != AnimalProduct.None)
                    sb.Append("; ").Append(AnimalInfo.ProductName(info.Product2)).Append(": ").Append(d.Produce2.ToString("0.0"));
                Line("Продукція", sb.ToString());
            }
            else if (!d.Tame && info.Tameable) Line("Приручення", Mathf.RoundToInt(d.TameProgress) + " (можна приручити)");
            Line("Небезпека", info.Diet == AnimalDiet.Predator ? "хижак" + (info.AttacksVillagers ? ", нападає на людей" : "") : info.Dangerous ? "огризається, якщо зачепити" : "безпечна");
        }

        void Line(string key, string value, Color? color = null)
        {
            var r = UiToolkitRoot.Row();
            r.style.alignItems = Align.FlexStart;
            var k = UiToolkitRoot.Label(key + ":", 13, UiToolkitRoot.TextDim);
            k.style.width = 90;
            r.Add(k);
            var v = UiToolkitRoot.Label(value, 13, color ?? UiToolkitRoot.Text);
            v.style.flexShrink = 1;
            r.Add(v);
            _body.Add(r);
        }

        static string HerdText(AnimalData d, AnimalKindInfo info)
        {
            int n = 0;
            var mgr = AnimalManager.Instance;
            if (mgr != null)
                foreach (var o in mgr.Animals)
                    if (o.Alive && o.HerdId == d.HerdId && o.Kind == d.Kind) n++;
            string noun = info.Diet == AnimalDiet.Predator ? "зграя" : "череда";
            if (n <= 1) return "сама";
            return noun + " №" + Mathf.Abs(d.HerdId) + ", " + n + " ос.";
        }

        static string StateName(AnimalState s)
        {
            switch (s)
            {
                case AnimalState.Idle: return "стоїть";
                case AnimalState.Wander: return "блукає";
                case AnimalState.Graze: return "пасеться";
                case AnimalState.Sleep: return "спить";
                case AnimalState.Flee: return "тікає";
                case AnimalState.Chase: return "переслідує";
                case AnimalState.Attack: return "атакує";
                case AnimalState.Eat: return "їсть";
                case AnimalState.Follow: return "йде за зграєю";
                case AnimalState.Raid: return "здійснює набіг";
                case AnimalState.Dead: return "мертва";
                default: return s.ToString();
            }
        }

        static string Cap(string t) => string.IsNullOrEmpty(t) ? t : char.ToUpper(t[0]) + t.Substring(1);
    }
}
