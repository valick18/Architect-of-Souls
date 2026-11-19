using System;
using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Interaction;
using VillageLife.Settlements;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Right-click menu at the cursor (Black &amp; White style direct commands):
    /// villager: go home, eat, rest, talk to a friend, celebrate, work, explore, study, heal, follow, blessings;
    /// building: open its panel, speed up, priority, "everybody to the building site";
    /// ground with nobody selected: quick god powers at that point.
    /// Opened by InteractionController.ContextMenuRequested; closes on a click outside, Esc or a mode change.
    /// </summary>
    public sealed class ContextMenuPanel : MonoBehaviour, IUiPanel
    {
        const float Width = 280f, RowHeight = 26f, HeaderHeight = 24f, Pad = 8f;

        public static ContextMenuPanel Instance { get; private set; }

        struct Row
        {
            public string Label;
            public bool Enabled;
            public bool Header;
            public Action Click;   // null and !Header: information line
            public string Icon;    // Stage 17: icon key (UI.Icons)
            public string Lock;    // Stage 17: why it is locked (shown on hover), null = open
        }

        InteractionController _interaction;
        SettlementManager _settlements;
        GodPowers _god;
        bool _open;
        ContextRequest _req;
        Vector2 _guiPos;
        Rect _rect;
        int _openedFrame;
        GUIStyle _rowStyle;
        Action _pending;   // clicked row: runs in the next Update, so no panel changes in the middle of an IMGUI event
        readonly List<Row> _rows = new List<Row>();

        static readonly GodPower[] GroundPowers =
            { GodPower.FoodGift, GodPower.Rain, GodPower.Heal, GodPower.Festival, GodPower.Lightning, GodPower.CreateMan, GodPower.CreateWoman };
        static readonly VillagerPower[] Blessings = { VillagerPower.Heal, VillagerPower.Inspire, VillagerPower.Matchmake, VillagerPower.Grow };

        public bool IsOpen => _open;

        public void Init(InteractionController interaction, SettlementManager settlements, GodPowers god)
        {
            Instance = this;
            _interaction = interaction;
            _settlements = settlements;
            _god = god;
            _interaction.ContextMenuRequested += Open;
            _settlements.VillagerRemoved += v =>
            {
                if (_open && _req.Villager != null && _req.Villager.Data == v) Close();
            };
        }

        void OnEnable() => UiBlocker.Register(this);
        void OnDisable() => UiBlocker.Unregister(this);

        void OnDestroy()
        {
            if (_interaction != null) _interaction.ContextMenuRequested -= Open;
            if (Instance == this) Instance = null;
        }

        public bool ContainsPointer(Vector2 p) => _open && _rect.Contains(p);

        void Open(ContextRequest request)
        {
            _req = request;
            _open = true;
            _openedFrame = Time.frameCount;
            _guiPos = UiScale.ScreenToGui(request.ScreenPosition);
            _rect = new Rect(_guiPos.x, _guiPos.y, Width, 60f);
            AudioManager.Play2D(AudioManager.Sfx.UiClick);
        }

        public void Close()
        {
            _open = false;
            _rect = Rect.zero;
        }

        void Update()
        {
            if (_pending != null)
            {
                var run = _pending;
                _pending = null;
                run();
            }
            if (!_open || Time.frameCount == _openedFrame) return;
            if (_interaction == null || _interaction.Mode != InteractionMode.Normal) { Close(); return; }
            if (InputService.Pressed(GameAction.Cancel)) { Close(); return; }
            if (InputService.LeftPressed || InputService.RightPressed)
            {
                Vector2 p = UiScale.ScreenToGui(InputService.PointerPosition);
                if (!_rect.Contains(p)) Close();
            }
        }

        // ---------------------------------------------------------------- drawing

        void OnGUI()
        {
            if (VillageLife.UI.MainMenuPanel.IsBlocking) return;   // Stage 13: nothing but the main menu
            if (!_open || _interaction == null) return;
            UiStyles.Ensure();
            UiScale.Apply();
            GUI.depth = -50;   // above the other panels
            if (_rowStyle == null || _rowStyle.normal.background == null)
            {
                _rowStyle = new GUIStyle(UiStyles.PowerButton) { alignment = TextAnchor.MiddleLeft, fontSize = 13, wordWrap = false };
                _rowStyle.padding = new RectOffset(10, 6, 2, 2);
            }

            _rows.Clear();
            bool ok;
            switch (_req.Kind)
            {
                case ContextTargetKind.Villager: ok = BuildVillagerRows(); break;
                case ContextTargetKind.Building: ok = BuildBuildingRows(); break;
                default: ok = BuildGroundRows(); break;
            }
            if (!ok) { Close(); return; }
            Add("Закрити", true, () => { });

            float h = Pad * 2f;
            for (int i = 0; i < _rows.Count; i++) h += RowH(_rows[i]);
            float vw = UiScale.VirtualWidth, vh = UiScale.VirtualHeight;
            float x = Mathf.Clamp(_guiPos.x + 6f, 4f, Mathf.Max(4f, vw - Width - 4f));
            float y = Mathf.Clamp(_guiPos.y + 6f, 50f, Mathf.Max(50f, vh - h - 4f));
            _rect = new Rect(x, y, Width, h);
            GUI.Box(_rect, GUIContent.none, UiStyles.Panel);

            Action clicked = null;
            string tip = null;
            Vector2 mouse = Event.current.mousePosition;
            float cy = y + Pad;
            for (int i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                float rh = RowH(row);
                Rect r = new Rect(x + 8f, cy, Width - 16f, rh - 2f);
                if (row.Header) GUI.Label(r, row.Label, UiStyles.Header);
                else if (row.Click == null) GUI.Label(r, row.Label, UiStyles.Small);
                else
                {
                    bool open = row.Enabled && row.Lock == null;
                    GUI.enabled = open;
                    bool icon = !string.IsNullOrEmpty(row.Icon);
                    if (GUI.Button(r, new GUIContent((icon ? "      " : "") + row.Label), _rowStyle)) clicked = row.Click;
                    GUI.enabled = true;
                    if (icon) Icons.Draw(new Rect(r.x + 5f, r.y + 2f, r.height - 4f, r.height - 4f), row.Icon, !open);
                    if (row.Lock != null) { Icons.DrawLock(r); if (r.Contains(mouse)) tip = row.Lock; }
                }
                cy += rh;
            }
            if (tip != null) UiTooltip.Draw(tip);
            if (clicked != null)
            {
                AudioManager.Play2D(AudioManager.Sfx.UiClick);
                _pending = clicked;
                _open = false;
            }
        }

        float RowH(Row row)
        {
            if (row.Header) return HeaderHeight + 2f;
            if (row.Click == null) return Mathf.Max(20f, UiStyles.Small.CalcHeight(new GUIContent(row.Label), Width - 16f) + 2f);
            return RowHeight;
        }

        void Header(string text) => _rows.Add(new Row { Label = text, Header = true });
        void Info(string text) => _rows.Add(new Row { Label = text });
        void Add(string label, bool enabled, Action click) => _rows.Add(new Row { Label = label, Enabled = enabled, Click = click });
        void Add(string label, bool enabled, Action click, string icon, string locked = null) =>
            _rows.Add(new Row { Label = label, Enabled = enabled, Click = click ?? (() => { }), Icon = icon, Lock = locked });

        // ---------------------------------------------------------------- villager

        bool BuildVillagerRows()
        {
            var view = _req.Villager;
            if (view == null || view.Data == null || !view.Data.Alive) return false;
            var v = view.Data;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            var stage = sp.StageOf(v.AgeYears);
            var rt = _settlements.GetRuntime(v.SettlementId);
            if (rt == null) return false;

            Header(v.FirstName + " · " + ActionInfo.GetName(v.Action));
            if (_settlements.IsObeying(v)) Info("Виконує ваш наказ");
            var home = rt.Data;
            Cmd(v, v.HomeBuildingId >= 0 ? "Іди додому / спати" : "Іди спати (до вогнища)", ActionType.Sleep);
            Cmd(v, "Поїж", ActionType.Eat);
            Cmd(v, "Відпочинь", ActionType.Rest);
            var friend = _settlements.FindFriendFor(v);
            if (friend != null)
            {
                int fid = friend.Id;
                Add("Поговори з " + friend.FirstName + (friend.Id == v.SpouseId ? " (пара)" : SocialUtil.ValueOf(v, fid) >= 60f ? " (друг)" : ""),
                    true, () => Do(v, ActionType.Socialize, fid), "socialize");
            }
            else Add("Поговори з ... (нікого поруч)", false, null, "socialize");
            Cmd(v, rt.Data.IsFestival ? "Святкуй з усіма" : "Святкуй", ActionType.Celebrate);

            if (stage == LifeStage.Child) Cmd(v, "Грайся", ActionType.Play);
            else
            {
                AddWork(v, "Працюй: збирати ягоди", ResourceType.Berries);
                AddWork(v, "Працюй: рибалити", ResourceType.Fish);
                AddWork(v, "Працюй: рубати дерева", ResourceType.Wood);
            AddWork(v, "Працюй: добувати камінь", ResourceType.Stone);   // Stage 14
                bool site = false;
                foreach (var b in rt.Data.Buildings) if (b.UnderConstruction) { site = true; break; }
                Add("Працюй: будувати" + (site ? "" : " (немає будов)"), site, () => Do(v, ActionType.Build, -1), "build");
                // Stage 17: animal work; locked until the technology is known (the reason shows on hover)
                if (stage >= LifeStage.Teen)
                {
                    Add("Приручи дику тварину", true, () => Do(v, ActionType.Tame, -1), "tame", PowerLocks.Reason(ActionType.Tame, home));
                    Add("Полюй на дичину", true, () => Do(v, ActionType.Hunt, -1), "hunt", PowerLocks.Reason(ActionType.Hunt, home));
                    Add("Паси худобу", true, () => Do(v, ActionType.Herd, -1), "herd", PowerLocks.Reason(ActionType.Herd, home));
                }
                Cmd(v, "Досліджуй околиці", ActionType.Explore);
                Cmd(v, "Навчайся біля вогнища", ActionType.Study);
                var sick = stage >= LifeStage.Adult && !v.Sick ? _settlements.FindSickFor(v) : null;
                if (sick != null)
                {
                    int sid = sick.Id;
                    Add("Лікуй хворого: " + sick.FirstName, true, () => Do(v, ActionType.Heal, sid), "heal");
                }
            }
            Add("Слідувати камерою", true, () => _interaction.Follow(view), "follow");
            var possession = Possession.PossessionController.Instance;
            if (possession != null)
                Add("Вселитися (" + InputService.KeyName(GameAction.Possess) + ")", !v.Carried && !v.Possessed, () =>
                {
                    if (v.Alive && Possession.PossessionController.Instance != null) Possession.PossessionController.Instance.Enter(v);
                }, "possess");
            // Stage 24: where this person (with the family) lives
            Add("Переселити куди… (клік на землі)", !sp.IsInfant(v.AgeYears), () => _interaction.BeginRelocate(v, false), "migrate");
            Add("Заснувати нове поселення… (клік на землі чи мілкій воді)", stage >= LifeStage.Adult, () => _interaction.BeginRelocate(v, true), "home");
            Add("Омолодити (−" + Mathf.RoundToInt(SettlementManager.RejuvenateYears) + " р.)", stage >= LifeStage.Adult, () =>
            {
                if (!_settlements.GodRejuvenate(v, out string msg) && msg != null) Notifications.Post(msg);
            }, "heal");

            Header("Благословення бога");
            foreach (var vp in Blessings)
            {
                if (vp == VillagerPower.Grow && stage >= LifeStage.Adult) continue;
                if (vp == VillagerPower.Matchmake && (stage < LifeStage.Adult || v.IsMarried)) continue;
                if (vp == VillagerPower.Heal && !v.Sick && v.Health > 95f) continue;
                float cost = GodPowers.VillagerCost(vp);
                var power = vp;
                Add(GodPowers.VillagerPowerName(vp) + " (" + cost.ToString("0") + " віри)", _god.Faith >= cost, () =>
                {
                    _god.ApplyToVillager(power, v, out string msg);
                    if (msg != null) Notifications.Post(msg);
                }, PowerLocks.IconOf(vp));
            }
            return true;
        }

        void Cmd(VillagerData v, string label, ActionType a) => Add(label, true, () => Do(v, a, -1), a == ActionType.Sleep && v.HomeBuildingId >= 0 ? "home" : PowerLocks.IconOf(a));

        void AddWork(VillagerData v, string label, ResourceType res) => Add(label, true, () =>
        {
            _settlements.CommandWork(v, res, out string msg);
            if (msg != null) Notifications.Post(msg);
        }, PowerLocks.IconOf(res), PowerLocks.Reason(res, _settlements.GetSettlement(v.SettlementId)));

        void Do(VillagerData v, ActionType a, int target)
        {
            if (v == null || !v.Alive) return;
            _settlements.Command(v, a, out string msg, target);
            if (msg != null) Notifications.Post(msg);
        }

        // ---------------------------------------------------------------- building

        bool BuildBuildingRows()
        {
            var view = _req.Building;
            if (view == null || view.Data == null) return false;
            var b = view.Data;
            var rt = _settlements.GetRuntime(b.SettlementId);
            Header(b.Name + (b.UnderConstruction ? " · " + Mathf.RoundToInt(b.Progress01 * 100f) + "%" : ""));
            Add("Відкрити панель будівлі", true, () =>
            {
                _interaction.Select(null);
                _interaction.SelectBuilding(view);
            });
            if (b.UnderConstruction)
            {
                Add("Прискорити будову (10 віри)", _god.Faith >= 10f, () =>
                {
                    if (!_god.TrySpend(10f)) return;
                    b.WoodDelivered = b.WoodRequired;
                    b.WorkDone = Mathf.Max(b.WorkDone, b.WorkRequired * 0.85f);
                    Notifications.Post(b.Name + ": божа допомога, будова майже завершена");
                });
                bool high = b.OrderedByGod;
                Add(high ? "Пріоритет: високий (зняти)" : "Зробити пріоритетною", true, () => b.OrderedByGod = !high);
                bool wood = b.WoodNeeded <= 0.01f || (rt != null && rt.Stock.Wood >= 1f);
                Add("Усі на будову!" + (wood ? "" : " (немає деревини)"), wood, () =>
                {
                    int n = _settlements.SendIdleToBuild(b);
                    Notifications.Post(n > 0 ? b.Name + ": на будову пішли " + n + " " + PeopleWord(n) : b.Name + ": немає вільних людей для будови");
                });
                var sel = _interaction.Selected;
                if (sel != null && sel.Data != null && sel.Data.Alive && sel.Data.SettlementId == b.SettlementId)
                {
                    var sv = sel.Data;
                    Add(sv.FirstName + ": будуй тут", true, () => Do(sv, ActionType.Build, b.Id));
                }
            }
            else if (b.Type == BuildingType.Hut && _settlements.GetRuntime(b.SettlementId) is SettlementRuntime crt && b.Level < BuildingCatalog.MaxLevel(b.Type, crt.Data))
            {
                Add(b.Level == 2 ? "Перебудувати на кам'яний будинок (8 віри)" : "Перебудувати на дерев'яний будинок (8 віри)", _god.Faith >= 8f, () =>
                {
                    if (!_god.TrySpend(8f)) return;
                    _settlements.StartUpgrade(crt, b);
                    b.OrderedByGod = true;
                    Notifications.Post(b.Name + ": за божою волею почалася перебудова");
                });
            }
            // Stage 18: what the field grows (locked crops say which technology they need), the storehouse window
            if (b.Type == BuildingType.Farm && b.Usable && rt != null)
            {
                Header("Що сіяти" + (b.Crop >= 0 ? " · зараз: " + CropInfo.Name((CropKind)b.Crop).ToLowerInvariant() : ""));
                for (int i = 0; i < CropInfo.Count; i++)
                {
                    var crop = (CropKind)i;
                    string locked = _settlements.KnowsCrop(rt.Data, crop) ? null : "Заблоковано: " + SettlementManager.CropLockReason(crop);
                    bool current = b.Crop == i;
                    Add(CropInfo.FieldName(crop) + (current ? " ✓" : "") + (CropInfo.CanSow(crop, GameRoot.Instance != null ? GameRoot.Instance.Clock.State.Season : Season.Summer) ? "" : " (сіють навесні)"),
                        !current, () =>
                        {
                            _settlements.SetCrop(b, crop, out string msg);
                            if (msg != null) Notifications.Post(msg);
                        }, CropInfo.Icon(crop), locked);
                }
            }
            if (b.Type == BuildingType.Storehouse && b.Usable)
                Add("Відкрити склад продуктів", true, () => { _interaction.Select(null); _interaction.SelectBuilding(view); }, "store");
            if (b.Residents.Count > 0)
            {
                string names = "";
                foreach (int id in b.Residents)
                {
                    var r = _settlements.GetVillager(id);
                    if (r != null) names += (names.Length > 0 ? ", " : "") + r.FirstName;
                }
                if (names.Length > 0) Info("Живуть: " + names);
            }
            return true;
        }

        static string PeopleWord(int n)
        {
            int m10 = n % 10, m100 = n % 100;
            if (m10 == 1 && m100 != 11) return "людина";
            if (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) return "людини";
            return "людей";
        }

        // ---------------------------------------------------------------- ground

        bool BuildGroundRows()
        {
            Vector3 dir = _req.Direction;
            if (dir.sqrMagnitude < 0.5f) return false;
            Header("Сила бога тут");
            var near = _settlements.NearestSettlement(dir, 120f);
            if (near != null)
            {
                var t = PrayerInfo.Of(near);
                Info("Поруч: «" + near.Name + "»" + (t != PrayerType.None ? " · молиться " + PrayerInfo.Title(t) : ""));
            }
            foreach (var p in GroundPowers)
            {
                var power = p;
                Add(GodPowerInfo.Name(p) + " (" + GodPowerInfo.Cost(p).ToString("0") + " віри)", _god.CanAfford(p), () =>
                {
                    _god.Apply(power, dir, _interaction.SelectedSpecies, out string msg);
                    if (msg != null) Notifications.Post(msg);
                }, PowerLocks.IconOf(p), PowerLocks.Reason(p, near));
            }
            return true;
        }
    }
}
