using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VillageLife.Core
{
    public enum GameLang { Ukrainian = 0, English = 1 }

    /// <summary>
    /// Stage 68: Full Ukrainian / English localization engine for Architect of Souls.
    /// Supports instant live language switching (persisted in PlayerPrefs) across both
    /// UI Toolkit (text + tooltips, zero-frame LateUpdate/onBeforeRender hook) and all IMGUI panels,
    /// thought bubbles, floating text, world map, possession HUD, settlement/villager names,
    /// case-insensitive word matching, and Cyrillic-to-Latin fallback.
    /// </summary>
    public static partial class Loc
    {
        const string PrefKey = "ao_lang";
        static bool _loaded;
        static GameLang _current = GameLang.English;
        static readonly Dictionary<string, string> _cache = new Dictionary<string, string>(4096, StringComparer.Ordinal);

        public static event Action Changed;

        public static GameLang Current
        {
            get
            {
                if (!_loaded)
                {
                    _loaded = true;
                    int saved = PlayerPrefs.GetInt(PrefKey, 1);
                    _current = saved == 0 ? GameLang.Ukrainian : GameLang.English;
                }
                return _current;
            }
        }

        public static bool IsEn => Current == GameLang.English;
        public static string LanguageLabel => IsEn ? "English" : "Українська";

        public static void Set(GameLang lang)
        {
            if (!_loaded) { _loaded = true; }
            if (_current == lang) return;
            _current = lang;
            PlayerPrefs.SetInt(PrefKey, (int)lang);
            PlayerPrefs.Save();
            _cache.Clear();
            Changed?.Invoke();
        }

        public static void Toggle() => Set(IsEn ? GameLang.Ukrainian : GameLang.English);

        public static string T(string uk, string en) => IsEn ? en : uk;

        /// <summary>Translates any Ukrainian UI string into English when English is active; returns original text in Ukrainian.</summary>
        public static string Tr(string text)
        {
            if (!IsEn || string.IsNullOrEmpty(text)) return text;
            // Keep the Ukrainian language selector button label in Settings untouched
            if (text == "Українська" || text == "  Мова: Українська") return text;
            if (_cache.TryGetValue(text, out string cached)) return cached;
            EnsureTables();
            string res = TranslateInternal(text);
            if (_cache.Count < 16384) _cache[text] = res;
            if (res != text && _enToUk != null && _enToUk.Count < 24576 && !_enToUk.ContainsKey(res) && HasCyrillic(text))
                _enToUk[res] = text;
            return res;
        }

        /// <summary>Stage 68: Reverse-maps an already-translated English string back to its canonical Ukrainian source string.</summary>
        public static string ToUk(string text)
        {
            if (string.IsNullOrEmpty(text) || HasCyrillic(text)) return text;
            EnsureTables();
            if (_enToUk != null && _enToUk.TryGetValue(text, out string uk)) return uk;
            return text;
        }

        struct ReplEntry
        {
            public string Key;
            public string Val;
            public bool CheckLeft;
            public bool CheckRight;
        }

        static Dictionary<string, string> _exact;
        static Dictionary<string, string> _exactIgnoreCase;
        static Dictionary<string, string> _wordIgnoreCase;
        static Dictionary<string, string> _enToUk;
        static ReplEntry[] _replacements;

        static bool IsCyrillic(char c) => (c >= '\u0400' && c <= '\u04FF');

        static bool HasCyrillic(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (IsCyrillic(s[i])) return true;
            return false;
        }

        static bool IsPureCyrillicWord(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (!IsCyrillic(c) && c != '\'' && c != '’') return false;
            }
            return true;
        }

        static void EnsureTables()
        {
            if (_exact != null) return;
            var exact = new Dictionary<string, string>(8192, StringComparer.Ordinal);
            var exactIC = new Dictionary<string, string>(8192, StringComparer.OrdinalIgnoreCase);
            var wordIC = new Dictionary<string, string>(4096, StringComparer.OrdinalIgnoreCase);
            var repl = new Dictionary<string, string>(6144, StringComparer.Ordinal);

            void A(string uk, string en)
            {
                if (string.IsNullOrEmpty(uk) || en == null) return;
                exact[uk] = en;
                exactIC[uk] = en;
                if (IsPureCyrillicWord(uk)) wordIC[uk] = en;
                // Stage 69: Full sentences & phrases registered via A(...) MUST also match inside concatenated tooltips/notifications!
                if (uk.Length >= 8) repl[uk] = en;
            }

            void R(string uk, string en)
            {
                if (string.IsNullOrEmpty(uk) || en == null) return;
                exact[uk] = en;
                exactIC[uk] = en;
                string trimUk = uk.Trim();
                string trimEn = en.Trim();
                if (IsPureCyrillicWord(trimUk) && trimUk.Length >= 2)
                    wordIC[trimUk] = trimEn;
                // Avoid blind 1-2 char bare Cyrillic substring replacements that could corrupt names/words
                if (uk.Length <= 2 && IsPureCyrillicWord(uk)) return;
                repl[uk] = en;
            }

            // Register all 6 extracted game modules (later registrations override earlier on overlap)
            RegisterSettlements(A, R);
            RegisterThoughts(A, R);
            RegisterPossession(A, R);
            RegisterDataTech(A, R);
            RegisterUiPanels(A, R);
            RegisterUiCore(A, R);
            RegisterStage82(A, R);
            RegisterCoreOverrides(A, R);
            RegisterNamesAndPlaces(A, R);
            RegisterCommonWords(wordIC, R);

            var list = new List<ReplEntry>(repl.Count);
            foreach (var kv in repl)
            {
                string k = kv.Key;
                bool cl = k.Length > 0 && IsCyrillic(k[0]);
                bool cr = k.Length > 0 && IsCyrillic(k[k.Length - 1]);
                list.Add(new ReplEntry { Key = k, Val = kv.Value, CheckLeft = cl, CheckRight = cr });
            }
            // Longest keys first so specific phrases always match before shorter substrings
            list.Sort((x, y) => y.Key.Length.CompareTo(x.Key.Length));

            var enToUk = new Dictionary<string, string>(exact.Count, StringComparer.Ordinal);
            foreach (var kv in exact)
            {
                if (!string.IsNullOrEmpty(kv.Value) && !enToUk.ContainsKey(kv.Value) && HasCyrillic(kv.Key))
                    enToUk[kv.Value] = kv.Key;
            }

            _exact = exact;
            _exactIgnoreCase = exactIC;
            _wordIgnoreCase = wordIC;
            _enToUk = enToUk;
            _replacements = list.ToArray();
        }

        static string MatchCase(string srcWord, string translated)
        {
            if (string.IsNullOrEmpty(srcWord) || string.IsNullOrEmpty(translated)) return translated;
            bool firstUpper = char.IsUpper(srcWord[0]);
            bool firstTransUpper = char.IsUpper(translated[0]);
            if (firstUpper && !firstTransUpper)
                return char.ToUpperInvariant(translated[0]) + (translated.Length > 1 ? translated.Substring(1) : "");
            if (!firstUpper && firstTransUpper && srcWord.Length > 1 && char.IsLower(srcWord[1]))
                return char.ToLowerInvariant(translated[0]) + (translated.Length > 1 ? translated.Substring(1) : "");
            return translated;
        }

        static string TranslateInternal(string s)
        {
            if (_exact.TryGetValue(s, out string hit)) return hit;
            if (_exactIgnoreCase.TryGetValue(s, out string hitIC)) return MatchCase(s, hitIC);

            string trimmed = s.Trim();
            if (trimmed.Length != s.Length && trimmed.Length > 0)
            {
                if (_exact.TryGetValue(trimmed, out string trimHit))
                    return s.Replace(trimmed, trimHit);
                if (_exactIgnoreCase.TryGetValue(trimmed, out string trimHitIC))
                    return s.Replace(trimmed, MatchCase(trimmed, trimHitIC));
            }

            if (!HasCyrillic(s)) return s;

            string cur = s;
            var repls = _replacements;
            for (int i = 0; i < repls.Length; i++)
            {
                var p = repls[i];
                int klen = p.Key.Length;
                if (cur.Length < klen) continue;
                int idx = cur.IndexOf(p.Key, StringComparison.Ordinal);
                if (idx < 0) continue;

                if (!p.CheckLeft && !p.CheckRight)
                {
                    cur = cur.Replace(p.Key, p.Val);
                }
                else
                {
                    int pos = 0;
                    bool changed = false;
                    while (pos <= cur.Length - klen)
                    {
                        int at = cur.IndexOf(p.Key, pos, StringComparison.Ordinal);
                        if (at < 0) break;
                        bool leftOk = !p.CheckLeft || at == 0 || !IsCyrillic(cur[at - 1]);
                        bool rightOk = !p.CheckRight || (at + klen) >= cur.Length || !IsCyrillic(cur[at + klen]);
                        if (leftOk && rightOk)
                        {
                            cur = cur.Substring(0, at) + p.Val + cur.Substring(at + klen);
                            pos = at + p.Val.Length;
                            changed = true;
                        }
                        else
                        {
                            pos = at + 1;
                        }
                    }
                    if (!changed) continue;
                }

                if (!HasCyrillic(cur)) return cur;
            }

            // Pass 2: Tokenize any remaining Cyrillic words and translate via case-insensitive word dictionary or stem/transliteration
            if (HasCyrillic(cur))
                cur = TranslateRemainingCyrillicTokens(cur);

            return cur;
        }

        static string TranslateRemainingCyrillicTokens(string s)
        {
            var sb = new StringBuilder(s.Length + 16);
            int i = 0;
            int n = s.Length;
            while (i < n)
            {
                if (!IsCyrillic(s[i]))
                {
                    sb.Append(s[i]);
                    i++;
                    continue;
                }
                int start = i;
                while (i < n && (IsCyrillic(s[i]) || ((s[i] == '\'' || s[i] == '’') && i + 1 < n && IsCyrillic(s[i + 1]))))
                    i++;
                string word = s.Substring(start, i - start);
                if (_wordIgnoreCase.TryGetValue(word, out string wEn))
                {
                    sb.Append(MatchCase(word, wEn));
                }
                else if (TryStemLookup(word, out string stemEn))
                {
                    sb.Append(MatchCase(word, stemEn));
                }
                else
                {
                    sb.Append(TransliterateWord(word));
                }
            }
            return sb.ToString();
        }

        static bool TryStemLookup(string word, out string en)
        {
            // Try stripping 1..3 letter Ukrainian inflectional endings to match a root word in _wordIgnoreCase
            int len = word.Length;
            if (len >= 5)
            {
                for (int cut = 1; cut <= 3 && len - cut >= 4; cut++)
                {
                    string stem = word.Substring(0, len - cut);
                    if (_wordIgnoreCase.TryGetValue(stem, out en)) return true;
                }
            }
            en = null;
            return false;
        }

        static string TransliterateWord(string w)
        {
            var sb = new StringBuilder(w.Length + 4);
            for (int i = 0; i < w.Length; i++)
            {
                char c = w[i];
                bool upper = char.IsUpper(c);
                char lo = char.ToLowerInvariant(c);
                string lat;
                switch (lo)
                {
                    case 'а': lat = "a"; break;
                    case 'б': lat = "b"; break;
                    case 'в': lat = "v"; break;
                    case 'г': lat = "h"; break;
                    case 'ґ': lat = "g"; break;
                    case 'д': lat = "d"; break;
                    case 'е': lat = "e"; break;
                    case 'є': lat = i == 0 ? "ye" : "ie"; break;
                    case 'ж': lat = "zh"; break;
                    case 'з': lat = "z"; break;
                    case 'и': lat = "y"; break;
                    case 'і': lat = "i"; break;
                    case 'ї': lat = i == 0 ? "yi" : "i"; break;
                    case 'й': lat = i == 0 ? "y" : "i"; break;
                    case 'к': lat = "k"; break;
                    case 'л': lat = "l"; break;
                    case 'м': lat = "m"; break;
                    case 'н': lat = "n"; break;
                    case 'о': lat = "o"; break;
                    case 'п': lat = "p"; break;
                    case 'р': lat = "r"; break;
                    case 'с': lat = "s"; break;
                    case 'т': lat = "t"; break;
                    case 'у': lat = "u"; break;
                    case 'ф': lat = "f"; break;
                    case 'х': lat = "kh"; break;
                    case 'ц': lat = "ts"; break;
                    case 'ч': lat = "ch"; break;
                    case 'ш': lat = "sh"; break;
                    case 'щ': lat = "shch"; break;
                    case 'ь': lat = ""; break;
                    case 'ю': lat = i == 0 ? "yu" : "iu"; break;
                    case 'я': lat = i == 0 ? "ya" : "ia"; break;
                    case '\'':
                    case '’': lat = ""; break;
                    default: lat = c.ToString(); break;
                }
                if (lat.Length > 0)
                {
                    if (upper)
                    {
                        sb.Append(char.ToUpperInvariant(lat[0]));
                        if (lat.Length > 1) sb.Append(lat.Substring(1));
                    }
                    else sb.Append(lat);
                }
            }
            return sb.ToString();
        }

        static void RegisterCoreOverrides(Action<string, string> A, Action<string, string> R)
        {
            // Bug report dialog (DiagnosticsRecorder)
            R("Звіт про помилку (F8)", "Bug Report (F8)");
            A("Опишіть, що сталося і де (необов'язково). Звіт збере журнал, стан світу, усіх людей, збереження й знімок екрана.",
              "Describe what happened and where (optional). The report saves the log, world state, all villagers, save file, and a screenshot.");
            R("Створити звіт", "Create Report");
            R("Збираю звіт…", "Collecting report…");
            R("Закрити (відкрити знову: «Вікна» вгорі)", "Close (reopen via 'Windows' at top)");
            R("Мова / Language", "Language");

            // Core menu & HUD canonical labels
            R("►  Продовжити", "►  Continue");
            R("♦  Новий світ", "♦  New World");
            R("=  Завантажити", "=  Load Game");
            R("*  Налаштування", "*  Settings");
            R("×  Вийти", "×  Quit");
            R("Вікна ▼", "Windows ▼");
            R("Вікна ▲", "Windows ▲");
            R("Меню (F10)", "Menu (F10)");
            R("Створити плем'я (C)", "Create Tribe (C)");
            R("Плем'я (C)", "Tribe (C)");
            R("Держава (K/L)", "Realm (K/L)");
            R("Королівство і влада (K)", "Kingdom & Rule (K)");
            R("Дипломатія (L)", "Diplomacy (L)");
            R("Зв'язки: є", "Links: on");
            R("Зв'язки: так", "Links: on");
            R("Зв'язки: ні", "Links: off");
            R("День ", "Day ");
            R("Рік ", "Year ");
            R(" р.", " y.");
            R(" дн.)", " d.)");
            R(" дн.", " d.");
            R(" д.)", " d.)");
            R(" мешк.", " pop.");
            R(" віри", " faith");
            R(" монет", " coins");
        }

        static void RegisterNamesAndPlaces(Action<string, string> A, Action<string, string> R)
        {
            // All 56 Settlement Names from NameGenerator.Places
            R("Вербівка", "Willowbrook");
            R("Калинівка", "Redberry Vale");
            R("Соснівка", "Pinewood");
            R("Березівка", "Birchvale");
            R("Липове", "Lindenwood");
            R("Яблунівка", "Appleford");
            R("Зелений Гай", "Green Grove");
            R("Тихий Берег", "Quiet Shore");
            R("Сонячне", "Sunnyvale");
            R("Вишневе", "Cherrywood");
            R("Дубове", "Oakridge");
            R("Ясенівка", "Ashford");
            R("Кринички", "Wellspring");
            R("Витоки", "Headwaters");
            R("Світлодар", "Brightgift");
            R("Заріччя", "Rivershore");
            R("Поділля", "Lowlands");
            R("Малинівка", "Briarvale");
            R("Озерне", "Lakeside");
            R("Степове", "Steppeholm");
            R("Гірське", "Highmount");
            R("Лугівка", "Meadowbrook");
            R("Річкове", "Riverdale");
            R("Лісове", "Forestholm");
            R("Квітневе", "Bloomvale");
            R("Журавлівка", "Craneford");
            R("Соколівка", "Falconridge");
            R("Орлівка", "Eaglecrest");
            R("Лебедин", "Swansmere");
            R("Ластівка", "Swallowcroft");
            R("Черешневе", "Sweetcherry");
            R("Горіхове", "Hazelnut");
            R("Тополеве", "Poplarvale");
            R("Кленове", "Maplehorst");
            R("Вільхівка", "Alderbrook");
            R("Романівка", "Romanivka");
            R("Богданівка", "Bohdanivka");
            R("Іванівка", "Ivanivka");
            R("Миколаївка", "Mykolaivka");
            R("Тарасівка", "Tarasivka");
            R("Зоряне", "Starlight");
            R("Веселка", "Rainbow");
            R("Світанок", "Dawnbreak");
            R("Затишне", "Cozyhollow");
            R("Приморське", "Seaside");
            R("Затока", "Bayhaven");
            R("Гавань", "Harborview");
            R("Пристань", "Landing");
            R("Берегове", "Coastline");
            R("Хвильове", "Wavecrest");
            R("Кам'янка", "Stonebrook");
            R("Піщане", "Sandford");
            R("Глиняне", "Clayridge");
            R("Золотий Луг", "Golden Meadow");
            R("Тиха Долина", "Silent Valley");
            R("Білий Яр", "White Ravine");

            // All 24 Male first names from NameGenerator.Male
            R("Андрій", "Andriy");
            R("Богдан", "Bohdan");
            R("Василь", "Vasyl");
            R("Григорій", "Hryhoriy");
            R("Дмитро", "Dmytro");
            R("Євген", "Yevhen");
            R("Іван", "Ivan");
            R("Олег", "Oleh");
            R("Тарас", "Taras");
            R("Микола", "Mykola");
            R("Петро", "Petro");
            R("Остап", "Ostap");
            R("Ярослав", "Yaroslav");
            R("Максим", "Maksym");
            R("Роман", "Roman");
            R("Степан", "Stepan");
            R("Юрій", "Yuriy");
            R("Святослав", "Sviatoslav");
            R("Назар", "Nazar");
            R("Матвій", "Matviy");
            R("Орест", "Orest");
            R("Захар", "Zakhar");
            R("Мирон", "Myron");
            R("Лука", "Luka");

            // All 24 Female first names from NameGenerator.Female
            R("Оксана", "Oksana");
            R("Олена", "Olena");
            R("Марія", "Maria");
            R("Ганна", "Hanna");
            R("Ірина", "Iryna");
            R("Катерина", "Kateryna");
            R("Соломія", "Solomia");
            R("Леся", "Lesia");
            R("Дарина", "Daryna");
            R("Зоряна", "Zoriana");
            R("Наталія", "Natalia");
            R("Христина", "Khrystyna");
            R("Мирослава", "Myroslava");
            R("Софія", "Sofia");
            R("Яна", "Yana");
            R("Уляна", "Uliana");
            R("Віра", "Vira");
            R("Надія", "Nadia");
            R("Любов", "Liubov");
            R("Злата", "Zlata");
            R("Мар'яна", "Mariana");
            R("Ольга", "Olha");
            R("Тетяна", "Tetiana");
            R("Василина", "Vasylyna");

            // All 24 Family surnames from NameGenerator.Family
            R("Коваленко", "Kovalenko");
            R("Шевченко", "Shevchenko");
            R("Бондаренко", "Bondarenko");
            R("Ткаченко", "Tkachenko");
            R("Кравчук", "Kravchuk");
            R("Мельник", "Melnyk");
            R("Поліщук", "Polishchuk");
            R("Савчук", "Savchuk");
            R("Гончаренко", "Honcharenko");
            R("Лисенко", "Lysenko");
            R("Руденко", "Rudenko");
            R("Марченко", "Marchenko");
            R("Петренко", "Petrenko");
            R("Клименко", "Klymenko");
            R("Олійник", "Oliynyk");
            R("Бойко", "Boiko");
            R("Ковальчук", "Kovalchuk");
            R("Мороз", "Moroz");
            R("Сидоренко", "Sydorenko");
            R("Павленко", "Pavlenko");
            R("Вовк", "Vovk");
            R("Гнатюк", "Hnatiuk");
            R("Дорошенко", "Doroshenko");
            R("Ничипорук", "Nychyporuk");
            // Stage 89: Settings audio/graphics/UI scale labels
            R("Масштаб інтерфейсу", "UI Scale");
            R("Загальна гучність", "Master Volume");
            R("Музика", "Music");
            R("Ефекти та UI", "SFX & UI");
            R("Оточення", "Ambience");
            R(" Фонова музика увімкнена", " Background music enabled");
            R("Низька", "Low");
            R("Середня", "Medium");
            R("Висока", "High");
            R("Титан", "Titanium");
            R("Гелій-3", "Helium-3");
            R("Кріо-кристали", "Cryo-Crystals");
            R("Іридій", "Iridium");
            R("Космічний апгрейд", "Cosmic Upgrade");
            R("Генератор кисню", "Oxygen Generator");
            R("Генератор атмосфери", "Atmosphere Generator");
            R("Генератор води", "Water Generator");
            R("Магнітний щит планети", "Planetary Magnetosphere Shield");
            R("Кліматичний стабілізатор", "Climate Stabilizer");
            R("Біоінженерія ґрунтів", "Soil Bioengineering");
            R("Глибинне буріння", "Deep Core Drilling");
            R("Меню (Esc)", "Menu (Esc)");
            R("Династичний шлюб", "Royal Marriage");
            R("Інтегрувати васала (120 м.)", "Integrate Vassal (120 c.)");
            R("Велика Піраміда", "Great Pyramid");
            R("Колізей", "Colosseum");
            R("Готичний Собор", "Gothic Cathedral");
            R("Орбітальний Ліфт", "Orbital Elevator");
        }

        static void RegisterCommonWords(Dictionary<string, string> w, Action<string, string> R)
        {
            void W(string uk, string en) => w[uk] = en;

            // Common prepositions, conjunctions, particles, pronouns, and inflected forms
            W("і", "and"); W("й", "and"); W("та", "and"); W("або", "or"); W("чи", "or");
            W("але", "but"); W("бо", "because"); W("що", "that"); W("щоб", "to");
            W("як", "as"); W("якщо", "if"); W("коли", "when"); W("де", "where");
            W("не", "not"); W("ні", "no"); W("так", "yes"); W("ще", "still"); W("вже", "already");
            W("у", "in"); W("в", "in"); W("на", "on"); W("до", "to"); W("з", "from");
            W("із", "from"); W("зі", "with"); W("від", "from"); W("для", "for");
            W("за", "for"); W("по", "by"); W("під", "under"); W("над", "above");
            W("біля", "near"); W("поруч", "nearby"); W("між", "between"); W("через", "through");
            W("після", "after"); W("перед", "before"); W("без", "without"); W("про", "about");
            W("це", "this"); W("цей", "this"); W("ця", "this"); W("ці", "these");
            W("він", "he"); W("вона", "she"); W("вони", "they"); W("ми", "we"); W("ви", "you");
            W("його", "his"); W("її", "her"); W("їх", "their"); W("свій", "own"); W("свою", "own");
            W("усі", "all"); W("всі", "all"); W("все", "all"); W("ніхто", "nobody"); W("нічого", "nothing");
            W("людина", "person"); W("людини", "person"); W("людину", "person"); W("люди", "people"); W("людей", "people");
            W("житель", "villager"); W("жителі", "villagers"); W("жителів", "villagers");
            W("чоловік", "man"); W("жінка", "woman"); W("дитина", "child"); W("діти", "children"); W("дітей", "children");
            W("поселення", "settlement"); W("поселень", "settlements"); W("місто", "town"); W("село", "village");
            W("будівля", "building"); W("будівлі", "buildings"); W("будівель", "buildings"); W("дім", "house"); W("будинок", "house");
            W("їжа", "food"); W("їжі", "food"); W("їжу", "food");
            W("вода", "water"); W("води", "water"); W("воду", "water");
            W("дерево", "tree"); W("дерева", "trees"); W("деревина", "wood"); W("деревини", "wood");
            W("камінь", "stone"); W("каменю", "stone"); W("глина", "clay"); W("глини", "clay");
            W("цегла", "brick"); W("цегли", "brick"); W("пісок", "sand"); W("піску", "sand");
            W("скло", "glass"); W("скла", "glass"); W("сталь", "steel"); W("сталі", "steel");
            W("бетон", "concrete"); W("бетону", "concrete"); W("монети", "coins"); W("монет", "coins");
            W("віра", "faith"); W("віри", "faith"); W("бог", "god"); W("бога", "god");
            W("душа", "soul"); W("душі", "souls"); W("душ", "souls");
            W("рай", "Heaven"); W("раю", "Heaven"); W("пекло", "Hell"); W("пекла", "Hell");
            W("гріх", "sin"); W("гріхи", "sins"); W("гріхів", "sins");
            W("добро", "good"); W("зло", "evil"); W("карма", "karma");
            W("смерть", "death"); W("смерті", "death"); W("життя", "life");
            W("голод", "hunger"); W("голоду", "starvation"); W("спрага", "thirst"); W("спраги", "dehydration");
            W("холод", "cold"); W("холоду", "freezing"); W("хвороба", "illness"); W("хвороби", "illness");
            W("старість", "old age"); W("старості", "old age"); W("втома", "fatigue");
            W("війна", "war"); W("війни", "war"); W("мир", "peace"); W("союз", "alliance");
            W("торгівля", "trade"); W("караван", "caravan"); W("ярмарок", "fair");
            W("король", "king"); W("королева", "queen"); W("вождь", "chieftain"); W("вождиня", "chieftainess");
            W("правитель", "ruler"); W("династія", "dynasty"); W("спадкоємець", "heir");
            W("день", "day"); W("дні", "days"); W("днів", "days"); W("рік", "year"); W("роки", "years"); W("років", "years");
            W("весна", "spring"); W("літо", "summer"); W("осінь", "autumn"); W("зима", "winter");
            W("немає", "none"); W("невідомо", "unknown"); W("невідомий", "unknown"); W("порожньо", "empty");
        }
    }
}
