using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using VillageLife.Core;
using VillageLife.Interaction;
using VillageLife.UI.Toolkit;
using VillageLife.Villagers;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 27: «Народи світу» — the god creates his own races. For each race he designs the first man and the first
    /// woman in every detail (skin, hair and its cut, beard, eyes, clothes, height, build, head, ears, horns, tail) and
    /// the body plan and character of the whole race (size, length of life, speed, learning, climate, the eight traits,
    /// how alike its members are). Everybody else of the race — children, wanderers, the people the god creates — is
    /// made in their likeness. Relations: how each race feels about every other race (and about its own kind); the
    /// settlements of the races drift towards these attitudes. «Заснувати плем'я» founds a tribe of the race whose first
    /// pair is exactly the designed one.
    /// </summary>
    public sealed class RacePanel : MonoBehaviour
    {
        public static RacePanel Instance { get; private set; }
        const float WinWidth = 1060f;   // Stage 85: 3-column RPG Character Studio layout (List | 3D Studio | Inspector)
        const float ListWidth = 186f;
        const float StudioWidth = 304f;
        const float EdWidth = WinWidth - ListWidth - StudioWidth - 52f;

        bool _open, _rebuild = true, _dirtyApply;
        float _applyTimer;
        string _selected = RaceBook.HumanId;
        bool _female;
        VisualElement _win, _list, _studioCol85, _editor, _editorHead85;
        ScrollView _edScroll;
        Image _preview;
        Label _status;
        VillagerData _previewData;
        bool _suspendedByMe;
        // Stage 30 + Stage 85: categories of the editor and the 3D studio
        int _tab, _cat = -1, _studioVersion;
        VisualElement[] _cats;
        Button[] _tabButtons;
        const float PreviewW = 280f, PreviewH = 360f;
        static readonly string[] TabNames30 = { "Загальні", "Голова й обличчя", "Тіло й пропорції", "Зовнішність", "Особливості народу" };
        static readonly string[] TabTitles30 = { "Загальні параметри", "Голова та обличчя", "Тіло та пропорції", "Зовнішність", "Особливості народу" };
        VisualElement Target => _cats != null && _cat >= 0 && _cat < _cats.Length && _cats[_cat] != null ? _cats[_cat] : (VisualElement)_edScroll;

        static readonly Color[] SkinPalette =
        {
            new Color(0.98f, 0.84f, 0.72f), new Color(0.92f, 0.74f, 0.60f), new Color(0.80f, 0.60f, 0.45f), new Color(0.62f, 0.44f, 0.32f),
            new Color(0.45f, 0.31f, 0.22f), new Color(0.30f, 0.2f, 0.15f), new Color(0.55f, 0.72f, 0.45f), new Color(0.48f, 0.62f, 0.85f),
            new Color(0.7f, 0.72f, 0.76f), new Color(0.82f, 0.4f, 0.35f), new Color(0.66f, 0.5f, 0.8f), new Color(0.95f, 0.93f, 0.9f)
        };
        static readonly Color[] HairPalette =
        {
            new Color(0.10f, 0.08f, 0.07f), new Color(0.30f, 0.18f, 0.10f), new Color(0.55f, 0.36f, 0.18f), new Color(0.85f, 0.70f, 0.40f),
            new Color(0.60f, 0.22f, 0.10f), new Color(0.92f, 0.9f, 0.85f), new Color(0.55f, 0.56f, 0.6f), new Color(0.2f, 0.45f, 0.25f),
            new Color(0.25f, 0.35f, 0.75f), new Color(0.75f, 0.15f, 0.2f), new Color(0.6f, 0.3f, 0.7f), new Color(0.95f, 0.75f, 0.2f)
        };
        static readonly Color[] ClothPalette =
        {
            new Color(0.70f, 0.25f, 0.20f), new Color(0.25f, 0.45f, 0.70f), new Color(0.85f, 0.65f, 0.25f), new Color(0.35f, 0.55f, 0.30f),
            new Color(0.55f, 0.35f, 0.60f), new Color(0.80f, 0.78f, 0.70f), new Color(0.45f, 0.30f, 0.20f), new Color(0.15f, 0.15f, 0.18f),
            new Color(0.9f, 0.9f, 0.92f), new Color(0.2f, 0.55f, 0.55f), new Color(0.6f, 0.1f, 0.15f), new Color(0.35f, 0.38f, 0.45f)
        };
        static readonly Color[] HornPalette =
        {
            new Color(0f, 0f, 0f, 0f), new Color(0.3f, 0.25f, 0.2f), new Color(0.15f, 0.13f, 0.12f), new Color(0.75f, 0.55f, 0.3f),
            new Color(0.8f, 0.2f, 0.15f), new Color(0.6f, 0.62f, 0.66f)
        };

        /// <summary>Stage 31: for the «Вікна» menu (● when open).</summary>
        public static bool IsOpen => Instance != null && Instance._open;

        public static void Toggle()
        {
            if (Instance == null) Instance = new GameObject("RacePanel").AddComponent<RacePanel>();
            Instance._open = !Instance._open;
            Instance._rebuild = true;
        }

        public static void Open(string raceId = null)
        {
            if (Instance == null) Instance = new GameObject("RacePanel").AddComponent<RacePanel>();
            Instance._open = true;
            if (!string.IsNullOrEmpty(raceId)) Instance._selected = raceId;
            Instance._rebuild = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_win != null) _win.RemoveFromHierarchy();
            if (_suspendedByMe) InputService.Suspended = false;
        }

        void Update()
        {
            if (_win == null) Build();
            if (_win == null) return;
            bool show = _open && !MainMenuPanel.IsBlocking;
            _win.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            Keyboard(show);
            if (!show) return;
            _win.style.height = Mathf.Min(636f, UiToolkitRoot.PanelHeight() - 92f);
            if (_rebuild) { _rebuild = false; Rebuild(); }
            if (_dirtyApply)
            {
                _applyTimer -= Time.unscaledDeltaTime;
                if (_applyTimer <= 0f)
                {
                    _dirtyApply = false;
                    var r = RaceBook.Get(_selected);
                    if (r != null) RaceBook.Register(r);
                    RefreshPreview();
                    _studioVersion++;   // Stage 30: the 3D model is rebuilt with the new look
                }
            }
            if (_preview != null && _previewData != null)
            {
                // Stage 30 (task part 13): a full-body 3D model in its own studio (was a face photo)
                var tex = RaceStudio3D.Show(_previewData, _studioVersion);
                if (tex != null && _preview.image != tex) { _preview.scaleMode = ScaleMode.ScaleToFit; _preview.image = tex; }
            }
        }

        void Keyboard(bool shown)
        {
            bool typing = false;
            if (shown)
            {
                var fc = _win.panel != null ? _win.panel.focusController : null;
                var f = fc != null ? fc.focusedElement as VisualElement : null;
                typing = f != null && (f is TextField || f.GetFirstAncestorOfType<TextField>() != null) && _win.Contains(f);
            }
            if (typing && !InputService.Suspended) { InputService.Suspended = true; _suspendedByMe = true; }
            else if (!typing && _suspendedByMe) { InputService.Suspended = false; _suspendedByMe = false; }
        }

        static VisualElement MakeStudioCard85(float padX = 10f, float padY = 9f)
        {
            var card = new VisualElement();
            card.style.backgroundColor = new Color(0.08f, 0.12f, 0.21f, 0.96f);
            card.style.borderTopColor = card.style.borderBottomColor = card.style.borderLeftColor = card.style.borderRightColor = new Color(0.84f, 0.68f, 0.34f, 0.38f);
            card.style.borderTopWidth = card.style.borderBottomWidth = card.style.borderLeftWidth = card.style.borderRightWidth = 1;
            card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 8;
            card.style.paddingLeft = card.style.paddingRight = padX;
            card.style.paddingTop = card.style.paddingBottom = padY;
            return card;
        }

        void Build()
        {
            var ui = UiToolkitRoot.Ensure(gameObject);
            if (ui == null || ui.Root == null) return;
            _win = UiToolkitRoot.Window("Народи світу", () => _open = false, WinWidth);
            _win.style.left = new Length(50, LengthUnit.Percent);
            _win.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0);
            _win.style.top = 56;

            var body = UiToolkitRoot.Row();
            body.style.alignItems = Align.Stretch;
            body.style.flexGrow = 1;
            body.style.flexShrink = 1;
            body.style.marginTop = 4;

            // Column 1: Race List Card
            _list = MakeStudioCard85(9f, 9f);
            _list.style.width = ListWidth;
            _list.style.flexShrink = 0;
            _list.style.marginRight = 10;
            body.Add(_list);

            // Column 2: 3D Live Studio Card (hidden for primordial Humans)
            _studioCol85 = MakeStudioCard85(10f, 9f);
            _studioCol85.style.width = StudioWidth;
            _studioCol85.style.flexShrink = 0;
            _studioCol85.style.marginRight = 10;
            _studioCol85.style.flexDirection = FlexDirection.Column;
            _studioCol85.style.alignItems = Align.Center;
            body.Add(_studioCol85);

            // Column 3: Full-Height Inspector Card (pinned Race Name + Tabs on top, full scroll below)
            _editor = MakeStudioCard85(12f, 9f);
            _editor.style.flexGrow = 1;
            _editor.style.flexShrink = 1;
            _editor.style.flexBasis = 0;
            _editor.style.flexDirection = FlexDirection.Column;

            _editorHead85 = new VisualElement();
            _editorHead85.style.flexShrink = 0;
            _editor.Add(_editorHead85);

            _edScroll = UiToolkitRoot.Scroll(4000f);
            _edScroll.style.flexGrow = 1;
            _edScroll.style.flexShrink = 1;
            _edScroll.style.flexBasis = 0;
            _edScroll.style.marginTop = 4;
            _editor.Add(_edScroll);
            body.Add(_editor);

            _win.Add(body);
            _status = UiToolkitRoot.Label("", 13, UiToolkitRoot.Accent);
            _status.style.marginTop = 4;
            _win.Add(_status);
            _win.style.display = DisplayStyle.None;
            ui.Add(_win);
        }

        // ---------------------------------------------------------------- the list of races

        void Rebuild()
        {
            _list.Clear();
            _list.Add(UiToolkitRoot.Label("Народи", 15, UiToolkitRoot.Accent, true));
            AddRaceButton(RaceBook.HumanId, SpeciesRegistry.Get(RaceBook.HumanId).DisplayName + " (споконвічні)");
            foreach (var r in RaceBook.Races) if (r != null) AddRaceButton(r.Id, r.Name);
            var add = UiToolkitRoot.Button("+ Створити народ", null, () =>
            {
                var root = GameRoot.Instance;
                int day = root != null && root.Clock != null ? root.Clock.State.Day : 1;
                var r = RaceBook.Create("Народ " + (RaceBook.Races.Count + 1), day, new System.Random(System.Environment.TickCount));
                _selected = r.Id;
                _status.text = "Створено новий народ. Задайте вигляд першого чоловіка й першої жінки — усі інші будуть схожі на них.";
                _rebuild = true;
            });
            add.style.marginTop = 8;
            UiToolkitRoot.SetOn(add, true);
            _list.Add(add);
            var hint = UiToolkitRoot.Label("Діти, мандрівники й люди, яких створює бог, народжуються на подобу першої пари свого народу.", 12, UiToolkitRoot.TextDim);
            hint.style.marginTop = 8;
            _list.Add(hint);
            BuildEditor();
        }

        void AddRaceButton(string id, string text)
        {
            var b = UiToolkitRoot.Button(text, null, () => { _selected = id; _rebuild = true; _status.text = ""; });
            b.style.marginBottom = 4;
            b.style.width = ListWidth - 22f;
            UiToolkitRoot.SetOn(b, _selected == id);
            _list.Add(b);
        }

        // ---------------------------------------------------------------- the editor

        void BuildEditor()
        {
            float keep = _edScroll.scrollOffset.y;
            _edScroll.Clear();
            _editorHead85.Clear();
            _studioCol85.Clear();
            _cats = null;
            _cat = -1;
            var r = RaceBook.Get(_selected);
            if (r == null) _selected = RaceBook.HumanId;
            if (r == null)
            {
                _studioCol85.style.display = DisplayStyle.None;
                Header("Люди");
                Note("Споконвічний народ планети. Їхній вигляд різноманітний. Ви можете задати, як люди ставляться до інших народів.");
                Relations(RaceBook.HumanId);
                _preview = null;
                _previewData = null;
                return;
            }

            // Column 2: First Man / First Woman toggle + Live 3D Studio Pedestal
            _studioCol85.style.display = DisplayStyle.Flex;
            var who = UiToolkitRoot.Row();
            who.style.width = PreviewW;
            who.style.marginBottom = 6;
            var mb = UiToolkitRoot.Button("Перший чоловік", null, () => { _female = false; _rebuild = true; });
            mb.style.flexGrow = 1; mb.style.marginRight = 3;
            var fb = UiToolkitRoot.Button("Перша жінка", null, () => { _female = true; _rebuild = true; });
            fb.style.flexGrow = 1; fb.style.marginLeft = 3;
            UiToolkitRoot.SetOn(mb, !_female);
            UiToolkitRoot.SetOn(fb, _female);
            who.Add(mb);
            who.Add(fb);
            _studioCol85.Add(who);
            _studioCol85.Add(BuildPreview30());

            // Column 3 Top (pinned above ScrollView): Race Name & Description side-by-side + 5 Category Tabs
            var metaRow = UiToolkitRoot.Row();
            metaRow.style.marginBottom = 6;
            var nameBox = new VisualElement();
            nameBox.style.width = 185;
            nameBox.style.marginRight = 10;
            nameBox.Add(SmallLabel("Назва народу"));
            nameBox.Add(Field(r.Name, 24, v => r.Name = v));
            var descBox = new VisualElement();
            descBox.style.flexGrow = 1;
            descBox.style.flexBasis = 0;
            descBox.Add(SmallLabel("Про цей народ"));
            descBox.Add(Field(r.Description, 120, v => r.Description = v));
            metaRow.Add(nameBox);
            metaRow.Add(descBox);
            _editorHead85.Add(metaRow);

            RefreshPreview();
            BuildTabs30();   // Pinned tabs in _editorHead85, category content inside _edScroll!

            var a = _female ? r.Female : r.Male;
            _cat = 0;
            Header(_female ? "Перша жінка народу" : "Перший чоловік народу");
            var names = UiToolkitRoot.Row();
            var nameCol = new VisualElement(); nameCol.style.width = EdWidth * 0.5f - 6f;
            nameCol.Add(SmallLabel("Ім'я (порожньо = як випаде)"));
            nameCol.Add(Field(_female ? r.FemaleName : r.MaleName, 24, v => { if (_female) r.FemaleName = v; else r.MaleName = v; }));
            var famCol = new VisualElement(); famCol.style.width = EdWidth * 0.5f - 6f; famCol.style.marginLeft = 8;
            famCol.Add(SmallLabel("Прізвище роду"));
            famCol.Add(Field(r.FamilyName, 24, v => r.FamilyName = v));
            names.Add(nameCol);
            names.Add(famCol);
            Target.Add(names);

            _cat = 3;
            Swatches("Шкіра", SkinPalette, () => a.Skin, c => { a.Skin = c; if (!_female) r.Female.Skin = Color.Lerp(r.Female.Skin, c, 0.85f); });
            _cat = 1;
            Swatches("Волосся", HairPalette, () => a.Hair, c => a.Hair = c);
            _cat = 3;
            Swatches("Одяг", ClothPalette, () => a.Clothes, c => a.Clothes = c);
            Swatches("Штани / спідниця", ClothPalette, () => a.Pants, c => a.Pants = Color.Lerp(c, Color.black, 0.35f));
            _cat = 1;
            Choice("Зачіска", Appearance.HairCutNames, () => a.HairCut, i => a.HairCut = i);
            if (!_female) Choice("Борода", Appearance.BeardNames, () => a.Beard, i => a.Beard = i);
            Choice("Очі", Appearance.EyeNames, () => a.EyeColor, i => a.EyeColor = i);
            Choice("Вуха", Appearance.EarNames, () => a.Ears, i => a.Ears = i);
            _cat = 4;
            Choice("Роги", Appearance.HornNames, () => a.Horns, i => a.Horns = i);
            if (a.Horns > 0) Swatches("Колір рогів", HornPalette, () => a.HornColor, c => a.HornColor = c);
            Choice("Хвіст", Appearance.TailNames, () => a.Tail, i => a.Tail = i);
            _cat = 2;
            SliderRow("Зріст", 0.75f, 1.3f, a.Height, v => a.Height = v, v => Mathf.RoundToInt(v * 100f) + "%");
            SliderRow("Статура", 0.8f, 1.25f, a.Build, v => a.Build = v, v => v < 0.92f ? "худорлява" : v > 1.1f ? "кремезна" : "звичайна");
            _cat = 1;
            SliderRow("Голова", 0.8f, 1.3f, a.HeadScale, v => a.HeadSize = v, v => Mathf.RoundToInt(v * 100f) + "%");
            _cat = 4;
            // Stage 31 (bug report «скопіювати параметри для жінки кнопка не працює»): the button copied only ears, horns,
            // tail, eyes and the head, which usually were the same already, and the editor stayed on the man, so nothing
            // visibly happened. Now it copies every shared parameter (skin, hair colour, clothes, eyes, height, build, head,
            // ears, horns, tail; the cut of the hair and the beard stay the woman's own), switches to the woman and says so.
            var copy = UiToolkitRoot.Button(_female ? "Взяти всі риси чоловіка" : "Скопіювати параметри для жінки", null, () =>
            {
                CopyLook31(r.Male, r.Female);
                MarkDirty();
                bool wasFemale = _female;
                _female = true;
                _rebuild = true;
                if (_status != null) _status.text = wasFemale ? "Жінка тепер має ті самі риси, що й чоловік (зачіска лишилась її власна)." : "Параметри чоловіка скопійовано для першої жінки. Показано жінку.";
            });
            copy.style.alignSelf = Align.FlexStart;
            copy.style.marginTop = 4;
            Target.Add(copy);

            _cat = 2;
            SliderRow("Розмір тіла", 0.6f, 1.5f, r.BodyScale, v => r.BodyScale = v, v => Mathf.RoundToInt(v * 100f) + "%");
            _cat = 0;
            Header("Тіло й життя народу");
            SliderRow("Тривалість життя", 30f, 300f, r.LifespanYears, v => r.LifespanYears = v, v => Mathf.RoundToInt(v) + " р.");
            SliderRow("Швидкість ходи", 0.4f, 1.6f, r.WalkSpeed, v => r.WalkSpeed = v, v => (v / 0.8f).ToString("0.00") + "×");
            SliderRow("Навчання", 0.3f, 3f, r.LearningRate, v => r.LearningRate = v, v => v.ToString("0.0") + "×");
            SliderRow("Холод до", -30f, 20f, r.MinComfortTemp, v => r.MinComfortTemp = v, v => Mathf.RoundToInt(v) + " °C");
            SliderRow("Спека до", 15f, 50f, r.MaxComfortTemp, v => r.MaxComfortTemp = v, v => Mathf.RoundToInt(v) + " °C");
            SliderRow("Схожість", 0f, 1f, 1f - r.Variation, v => r.Variation = 1f - v, v => v > 0.85f ? "усі як одна родина" : v > 0.55f ? "дуже схожі" : v > 0.3f ? "схожі" : "різноманітні");

            _cat = 4;
            Header("Вдача народу");
            for (int i = 0; i < PersonalityTraits.Count; i++)
            {
                int t = i;
                SliderRow(PersonalityTraits.Names[i], 0f, 1f, r.Traits[i], v => r.Traits[t] = v, v => Mathf.RoundToInt(v * 100f) + "");
            }

            _cat = 0;
            Relations(r.Id);

            Header("Дії");
            var acts = UiToolkitRoot.Row();
            acts.style.flexWrap = Wrap.Wrap;
            var found = UiToolkitRoot.Button("Заснувати плем'я цього народу", null, () => Found(r));
            UiToolkitRoot.SetOn(found, true);
            acts.Add(found);
            var pick = UiToolkitRoot.Button("Обрати для сил «Чоловік» / «Жінка»", null, () =>
            {
                var it = GameRoot.Instance != null ? GameRoot.Instance.Interaction : null;
                var sp = SpeciesRegistry.TryGet(r.Id);
                if (it != null && sp != null) { it.SelectedSpecies = sp; _status.text = "Сили «Чоловік» і «Жінка» тепер створюють народ «" + r.Name + "»"; }
            });
            acts.Add(pick);
            var del = UiToolkitRoot.Button("Видалити народ", null, () => Delete(r));
            acts.Add(del);
            Target.Add(acts);
            _edScroll.schedule.Execute(() => _edScroll.scrollOffset = new Vector2(0f, keep));
        }

        void Relations(string raceId)
        {
            Header("Стосунки з іншими народами");
            Note("Від -100 (вороги) до 100 (братні народи). Стосунки їхніх поселень поволі тягнуться до цієї думки; перша зустріч теж нею забарвлена.");
            var ids = new List<string> { RaceBook.HumanId };
            foreach (var x in RaceBook.Races) if (x != null) ids.Add(x.Id);
            foreach (var other in ids)
            {
                string o = other;
                string label = o == raceId ? "До своїх" : RaceBook.NameOf(o);
                SliderRow(label, -100f, 100f, RaceBook.Relation(raceId, o), v => RaceBook.SetRelation(raceId, o, v),
                          v => Mathf.RoundToInt(v) + " · " + RaceBook.AttitudeLabel(v), false);
            }
        }

        void Found(RaceRecord r)
        {
            RaceBook.Register(r);
            var root = GameRoot.Instance;
            var it = root != null ? root.Interaction : null;
            var sp = SpeciesRegistry.TryGet(r.Id);
            if (it == null || sp == null) return;
            it.SelectedSpecies = sp;
            it.BeginCreateLife();
            _open = false;
            Notifications.Post("Оберіть місце для племені народу «" + r.Name + "»: перша пара буде саме такою, як ви її створили");
        }

        void Delete(RaceRecord r)
        {
            var sm = GameRoot.Instance != null ? GameRoot.Instance.SettlementSystem : null;
            if (sm != null)
            {
                foreach (var v in sm.Villagers) if (v != null && v.Alive && v.SpeciesId == r.Id) { _status.text = "Народ «" + r.Name + "» ще живе на планеті: видалити не можна"; return; }
                foreach (var s in sm.Settlements) if (s != null && !s.Erased && s.SpeciesId == r.Id) { _status.text = "Є поселення народу «" + r.Name + "»: видалити не можна"; return; }
            }
            var it = GameRoot.Instance != null ? GameRoot.Instance.Interaction : null;
            if (it != null && it.SelectedSpecies != null && it.SelectedSpecies.Id == r.Id) it.SelectedSpecies = SpeciesRegistry.Get(RaceBook.HumanId);
            RaceBook.Remove(r);
            _selected = RaceBook.HumanId;
            _status.text = "Народ видалено";
            _rebuild = true;
        }

        void RefreshPreview()
        {
            var r = RaceBook.Get(_selected);
            if (r == null || _preview == null) { _previewData = null; return; }
            int index = 0;
            for (int i = 0; i < RaceBook.Races.Count; i++) if (RaceBook.Races[i] == r) index = i;
            var a = (_female ? r.Female : r.Male).Clone();
            _previewData = new VillagerData
            {
                Id = -1000 - index * 2 - (_female ? 1 : 0), SpeciesId = r.Id, Gender = _female ? Gender.Female : Gender.Male, AgeYears = 25f,
                Appearance = a, Traits = r.Traits != null ? r.Traits.Clone() : PersonalityTraits.Random(new System.Random(1)),
                FirstName = _female ? r.FemaleName : r.MaleName, FamilyName = r.FamilyName
            };
        }

        /// <summary>Stage 31: the man's look for the woman (everything except the haircut and the beard).</summary>
        static void CopyLook31(Appearance from, Appearance to)
        {
            if (from == null || to == null) return;
            to.Skin = from.Skin; to.Hair = from.Hair; to.Clothes = from.Clothes; to.Pants = from.Pants;
            to.Height = from.Height; to.Build = from.Build; to.HeadSize = from.HeadSize;
            to.Ears = from.Ears; to.Horns = from.Horns; to.HornColor = from.HornColor; to.Tail = from.Tail; to.EyeColor = from.EyeColor;
        }

        void MarkDirty()
        {
            _dirtyApply = true;
            _applyTimer = 0.15f;   // Stage 30: the preview follows every change almost at once
        }

        // ---------------------------------------------------------------- controls

        VisualElement BuildPreview30()
        {
            var col = new VisualElement();
            col.style.flexShrink = 0;
            col.style.width = PreviewW;
            var img = new Image { scaleMode = ScaleMode.ScaleToFit };
            img.style.width = PreviewW;
            img.style.height = PreviewH;
            img.style.backgroundColor = new Color(0.06f, 0.09f, 0.16f, 1f);
            img.style.borderTopColor = img.style.borderBottomColor = img.style.borderLeftColor = img.style.borderRightColor = new Color(0.88f, 0.70f, 0.32f, 0.55f);
            img.style.borderTopWidth = img.style.borderBottomWidth = img.style.borderLeftWidth = img.style.borderRightWidth = 1;
            img.style.borderTopLeftRadius = img.style.borderTopRightRadius = img.style.borderBottomLeftRadius = img.style.borderBottomRightRadius = 6;
            bool drag = false;
            Vector2 last = Vector2.zero;
            img.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                drag = true;
                last = e.position;
                img.CapturePointer(e.pointerId);
                e.StopPropagation();
            });
            img.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!drag) return;
                Vector2 p = e.position;
                Vector2 d = p - last;
                last = p;
                RaceStudio3D.Orbit(d.x * 0.6f, d.y * 0.3f);
                e.StopPropagation();
            });
            img.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!drag) return;
                drag = false;
                if (img.HasPointerCapture(e.pointerId)) img.ReleasePointer(e.pointerId);
                e.StopPropagation();
            });
            img.RegisterCallback<WheelEvent>(e => { RaceStudio3D.Zoom(e.delta.y < 0f ? 1.12f : 1f / 1.12f); e.StopPropagation(); });
            _preview = img;
            col.Add(img);

            // Compact 2-row studio camera bar (explicit compact padding & Loc.T labels so every button fits cleanly!)
            static Button StudioBtn85(string label, System.Action onClick, float width = 0f, float marginLeft = 0f)
            {
                var b = UiToolkitRoot.Button(label, null, onClick);
                b.style.paddingLeft = b.style.paddingRight = 4;
                b.style.paddingTop = b.style.paddingBottom = 2;
                b.style.minWidth = 0;
                b.style.height = 26;
                b.style.fontSize = 12;
                b.style.marginLeft = marginLeft;
                b.style.marginRight = 0;
                if (width > 0f) b.style.width = width;
                else { b.style.flexGrow = 1; b.style.flexBasis = 0; }
                return b;
            }

            var views = UiToolkitRoot.Row();
            views.style.marginTop = 6;
            views.style.width = PreviewW;
            views.Add(StudioBtn85(Loc.T("Спереду", "Front"), () => RaceStudio3D.SetView(0f)));
            views.Add(StudioBtn85(Loc.T("Збоку", "Side"), () => RaceStudio3D.SetView(90f), 0f, 3f));
            views.Add(StudioBtn85(Loc.T("Ззаду", "Back"), () => RaceStudio3D.SetView(180f), 0f, 3f));
            Button spin = null;
            spin = StudioBtn85(Loc.T("Крутити", "Spin"), () => { RaceStudio3D.ToggleSpin(); UiToolkitRoot.SetOn(spin, RaceStudio3D.Spinning); }, 64f, 3f);
            UiToolkitRoot.SetOn(spin, RaceStudio3D.Spinning);
            views.Add(spin);
            col.Add(views);

            var zoom = UiToolkitRoot.Row();
            zoom.style.marginTop = 4;
            zoom.style.width = PreviewW;
            zoom.Add(StudioBtn85("← 45°", () => RaceStudio3D.Turn(-45f)));
            zoom.Add(StudioBtn85("45° →", () => RaceStudio3D.Turn(45f), 0f, 3f));
            zoom.Add(StudioBtn85("−", () => RaceStudio3D.Zoom(1f / 1.2f), 28f, 3f));
            zoom.Add(StudioBtn85("+", () => RaceStudio3D.Zoom(1.2f), 28f, 3f));
            zoom.Add(StudioBtn85(Loc.T("Скинути", "Reset"), RaceStudio3D.ResetView, 68f, 3f));
            col.Add(zoom);

            var hint = UiToolkitRoot.Label(Loc.T("Тягніть мишею — обертати · Колесо — зум", "Drag mouse to rotate · Scroll to zoom"), 11, UiToolkitRoot.TextDim);
            hint.style.width = PreviewW;
            hint.style.marginTop = 4;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            col.Add(hint);
            return col;
        }

        void BuildTabs30()
        {
            var bar = UiToolkitRoot.Row();
            bar.style.flexWrap = Wrap.Wrap;
            bar.style.marginTop = 2;
            bar.style.paddingBottom = 4;
            bar.style.borderBottomColor = new Color(0.84f, 0.68f, 0.34f, 0.32f);
            bar.style.borderBottomWidth = 1;
            _tabButtons = new Button[TabNames30.Length];
            _cats = new VisualElement[TabNames30.Length];
            for (int i = 0; i < TabNames30.Length; i++)
            {
                int k = i;
                var b = UiToolkitRoot.Button(TabNames30[i], null, () => { _tab = k; ApplyTab30(); });
                b.style.marginBottom = 3;
                b.style.marginRight = 4;
                _tabButtons[i] = b;
                bar.Add(b);
            }
            _editorHead85.Add(bar);
            for (int i = 0; i < _cats.Length; i++)
            {
                var c = new VisualElement();
                c.style.flexDirection = FlexDirection.Column;
                c.style.flexShrink = 0;
                var title = UiToolkitRoot.Label(TabTitles30[i], 15, UiToolkitRoot.Accent, true);
                title.style.marginTop = 6;
                c.Add(title);
                _cats[i] = c;
                _edScroll.Add(c);
            }
            _cat = 0;
            ApplyTab30();
        }

        void ApplyTab30()
        {
            if (_cats == null) return;
            for (int i = 0; i < _cats.Length; i++)
            {
                if (_cats[i] != null) _cats[i].style.display = i == _tab ? DisplayStyle.Flex : DisplayStyle.None;
                if (_tabButtons != null && _tabButtons[i] != null) UiToolkitRoot.SetOn(_tabButtons[i], i == _tab);
            }
        }

        void Header(string text)
        {
            var l = UiToolkitRoot.Label(text, 15, UiToolkitRoot.Accent, true);
            l.style.marginTop = 10;
            l.style.marginBottom = 2;
            Target.Add(l);
        }

        void Note(string text)
        {
            var l = UiToolkitRoot.Label(text, 12, UiToolkitRoot.TextDim);
            l.style.width = EdWidth - 20f;
            Target.Add(l);
        }

        static Label SmallLabel(string text) => UiToolkitRoot.Label(text, 12, UiToolkitRoot.TextDim);

        TextField Field(string value, int max, System.Action<string> set)
        {
            var f = new TextField { maxLength = max };
            f.SetValueWithoutNotify(value ?? "");
            TextInputFocus.StyleField31(f, 30f, 15);   // Stage 31: the text was cut to a stripe in the 26 px field
            f.RegisterValueChangedCallback(e => { set(e.newValue ?? ""); MarkDirty(); });
            return f;
        }

        void Swatches(string label, Color[] palette, System.Func<Color> get, System.Action<Color> set)
        {
            var row = UiToolkitRoot.Row();
            row.style.marginTop = 3;
            var l = UiToolkitRoot.Label(label, 13, UiToolkitRoot.Text);
            l.style.width = 120;
            l.style.flexShrink = 0;
            row.Add(l);
            var buttons = new List<Button>();
            Color now = get();
            for (int i = 0; i < palette.Length; i++)
            {
                Color c = palette[i];
                var b = new Button { text = c.a < 0.05f ? "×" : "" };
                b.style.width = 24; b.style.height = 22;
                b.style.marginLeft = b.style.marginRight = 1;
                b.style.backgroundColor = c.a < 0.05f ? new Color(0.86f, 0.8f, 0.66f) : c;
                b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 2;
                b.clicked += () =>
                {
                    set(c);
                    foreach (var o in buttons) Outline(o, false);
                    Outline(b, true);
                    MarkDirty();
                };
                Outline(b, Close(now, c));
                buttons.Add(b);
                row.Add(b);
            }
            Target.Add(row);
        }

        static bool Close(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) + Mathf.Abs(a.a - b.a) * (b.a < 0.05f ? 1f : 0f) < 0.06f;

        static void Outline(Button b, bool on)
        {
            Color c = on ? Color.white : new Color(0f, 0f, 0f, 0.4f);
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = c;
        }

        void Choice(string label, string[] names, System.Func<int> get, System.Action<int> set)
        {
            var wrap = new VisualElement();
            wrap.style.marginTop = 3;
            var l = UiToolkitRoot.Label(label, 13, UiToolkitRoot.Text);
            wrap.Add(l);
            var row = UiToolkitRoot.Row();
            row.style.flexWrap = Wrap.Wrap;
            var buttons = new List<Button>();
            int cur = get();
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var b = UiToolkitRoot.Button(names[i], null, null);
                b.style.height = 22;
                b.style.fontSize = 12;
                b.style.marginBottom = 2;
                b.clicked += () =>
                {
                    set(idx);
                    for (int k = 0; k < buttons.Count; k++) UiToolkitRoot.SetOn(buttons[k], k == idx);
                    MarkDirty();
                    if (label == "Роги") _rebuild = true;   // the horn colour row appears / disappears
                };
                UiToolkitRoot.SetOn(b, i == cur);
                buttons.Add(b);
                row.Add(b);
            }
            wrap.Add(row);
            Target.Add(wrap);
        }

        void SliderRow(string label, float lo, float hi, float value, System.Action<float> set, System.Func<float, string> show, bool applies = true)
        {
            var row = UiToolkitRoot.Row();
            row.style.marginTop = 2;
            var l = UiToolkitRoot.Label(label, 13, UiToolkitRoot.Text);
            l.style.width = 140;
            l.style.flexShrink = 0;
            row.Add(l);
            var s = new Slider(lo, hi);
            s.SetValueWithoutNotify(Mathf.Clamp(value, lo, hi));
            s.style.flexGrow = 1;
            s.style.height = 20;
            var val = UiToolkitRoot.Label(show(value), 12, UiToolkitRoot.TextDim);
            val.style.width = 150;
            val.style.flexShrink = 0;
            s.RegisterValueChangedCallback(e =>
            {
                set(e.newValue);
                val.text = show(e.newValue);
                if (applies) MarkDirty();
            });
            row.Add(s);
            row.Add(val);
            Target.Add(row);
        }
    }
}
