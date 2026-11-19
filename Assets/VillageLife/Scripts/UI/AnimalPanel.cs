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
            var row = UiToolkitRoot.Row();
            row.Add(UiToolkitRoot.Button("Слідувати камерою", null, () => _interaction.FocusOnSelectedAnimal()));
            row.Add(UiToolkitRoot.Button("Закрити", null, Close));
            _win.Add(row);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        void Close() => _interaction.SelectAnimal(null);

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
            Line("Стать", d.Male ? "самець" : "самка");
            Line("Вік", Mathf.FloorToInt(d.AgeDays) + " дн. (" + (d.AgeDays >= AdultDays ? "доросла" : "молода") + ")");
            Line("Здоров'я", Mathf.RoundToInt(d.Health) + " / " + Mathf.RoundToInt(d.MaxHealth), d.Health < d.MaxHealth * 0.3f ? UiToolkitRoot.Warn : UiToolkitRoot.Text);
            Line("Ситість", Mathf.RoundToInt(d.Hunger) + " / 100", d.Hunger < 25f ? UiToolkitRoot.Warn : UiToolkitRoot.Text);
            Line("Стан", StateName(d.State));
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
