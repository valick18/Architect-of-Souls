using System.Collections.Generic;
using UnityEngine;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.Settlements;
using VillageLife.UI;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Possession
{
    /// <summary>
    /// Stage 12: miracles the god can work while walking in a human body (H opens the list, or keys 1-7 while it is
    /// open): heal, call lightning, raise the dead, bless with a child, set fire, bread from the sky, calm the
    /// quarrels. Each costs faith and has a short cooldown; the body plays a casting gesture and every witness
    /// reacts (SettlementManager.MiracleWitnesses): worship, awe, cheers, flight, prayers for mercy or anger.
    /// </summary>
    public sealed partial class PossessionController
    {
        struct MiracleDef
        {
            public MiracleKind Kind;
            public string Name, Hint;
            public float Cost;
        }

        static readonly MiracleDef[] Miracles =
        {
            new MiracleDef { Kind = MiracleKind.Heal, Name = "Зцілення", Hint = "людина перед вами (або ви самі)", Cost = 8f },
            new MiracleDef { Kind = MiracleKind.Lightning, Name = "Блискавка", Hint = "у людину перед вами або в землю", Cost = 12f },
            new MiracleDef { Kind = MiracleKind.Resurrect, Name = "Воскресіння", Hint = "тіло або могила поруч (до 6 кроків)", Cost = 30f },
            new MiracleDef { Kind = MiracleKind.Blessing, Name = "Благословити дитям", Hint = "жінка перед вами", Cost = 20f },
            new MiracleDef { Kind = MiracleKind.Fire, Name = "Вогонь", Hint = "людина перед вами або будівля", Cost = 15f },
            new MiracleDef { Kind = MiracleKind.Bread, Name = "Хліб з неба", Hint = "їжа на склад села", Cost = 10f },
            new MiracleDef { Kind = MiracleKind.Calm, Name = "Умиротворення", Hint = "зупиняє бійки поруч", Cost = 8f },
            // Stage 13
            new MiracleDef { Kind = MiracleKind.Rain, Name = "Викликати дощ", Hint = "над селом, втамовує спрагу", Cost = 10f },
            new MiracleDef { Kind = MiracleKind.Harvest, Name = "Рясний врожай", Hint = "кущі й дерева довкола", Cost = 14f },
            new MiracleDef { Kind = MiracleKind.Sermon, Name = "Проповідь", Hint = "люди поруч слухають і вірять", Cost = 6f },
            new MiracleDef { Kind = MiracleKind.Tame, Name = "Приручити звіра", Hint = "дика тварина до 8 кроків", Cost = 12f },
        };

        bool _miracleMenu;
        float _miracleCooldown;
        /// <summary>Stage 20: lightning in a human body is aimed: the next left click on the ground is where it strikes.</summary>
        bool _aimLightning;
        Vector3 _aimPoint;
        bool _hasAim;
        readonly List<VillagerData> _miracleAttackers = new List<VillagerData>();

        void HandleMiracleKeys()
        {
            if (_miracleCooldown > 0f) _miracleCooldown -= Time.unscaledDeltaTime;
            if (_aimLightning)
            {
                if (InputService.Pressed(GameAction.Cancel)) { _aimLightning = false; Flash("Блискавку скасовано"); }
                else if (InputService.LeftPressed && !UiBlocker.IsPointerOverUi && AimAtCursor(out _aimPoint))
                {
                    _aimLightning = false;
                    _hasAim = true;
                    for (int i = 0; i < Miracles.Length; i++) if (Miracles[i].Kind == MiracleKind.Lightning) { WorkMiracle(i); break; }
                    _hasAim = false;
                    return;
                }
            }
            if (InputService.Pressed(GameAction.Miracles)) _miracleMenu = !_miracleMenu;
            if (!_miracleMenu) return;
            for (int i = 0; i < Miracles.Length && i < 10; i++)   // Stage 13: keys 1-9 and 0
                if (DigitPressed(i + 1)) { WorkMiracle(i); break; }
        }

        static bool DigitPressed(int n)
        {
#if ENABLE_INPUT_SYSTEM
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return false;
            switch (n)
            {
                case 1: return k.digit1Key.wasPressedThisFrame;
                case 2: return k.digit2Key.wasPressedThisFrame;
                case 3: return k.digit3Key.wasPressedThisFrame;
                case 4: return k.digit4Key.wasPressedThisFrame;
                case 5: return k.digit5Key.wasPressedThisFrame;
                case 6: return k.digit6Key.wasPressedThisFrame;
                case 7: return k.digit7Key.wasPressedThisFrame;
                case 8: return k.digit8Key.wasPressedThisFrame;
                case 9: return k.digit9Key.wasPressedThisFrame;
                case 10: return k.digit0Key.wasPressedThisFrame;
            }
            return false;
#else
            return Input.GetKeyDown(KeyCode.Alpha0 + (n % 10));
#endif
        }

        GodPowers Powers => GameRoot.Instance != null ? GameRoot.Instance.Powers : null;

        void WorkMiracle(int index)
        {
            var me = _target;
            if (me == null) return;
            var def = Miracles[index];
            if (_miracleCooldown > 0f) { Flash("Сили ще збираються: " + _miracleCooldown.ToString("0.0") + " с"); return; }
            var powers = Powers;
            if (powers != null && powers.Faith < def.Cost) { Flash("Бракує віри: потрібно " + def.Cost.ToString("0")); return; }
            Vector3 up = me.Position.normalized;
            var meView = _view;
            Vector3 front = SphericalMath.Rotate(up, SphericalMath.ProjectTangent(meView.transform.forward, up, _camFwd), 4f / _planet.Data.Radius);
            var other = _kind == TargetKind.Villager ? _other : null;
            string msg = null;
            bool ok = false;
            Vector3 at = me.Position;
            VillagerData subject = null;
            _miracleAttackers.Clear();

            switch (def.Kind)
            {
                case MiracleKind.Heal:
                {
                    subject = other ?? me;
                    _settlements.MiracleHeal(subject);
                    at = subject.Position;
                    VillagerView.Play(me.Id, subject == me ? Gesture.CastUp : Gesture.CastForward, 0f, 0f, subject == me ? -1 : subject.Id);
                    var sp = GroundOf(subject.Position);
                    GestureFx.Sparkles(sp, subject.Position.normalized, new Color(0.55f, 1f, 0.6f), 18, 2f, 0.4f);
                    if (subject != me) VillagerView.Play(subject.Id, Gesture.HandsToMouth, 0f, 0.6f, me.Id);
                    FloatingText.Spawn(sp + subject.Position.normalized * 1.6f, subject.Position.normalized, "+здоров'я", new Color(0.5f, 1f, 0.55f), 19, 0.5f);
                    msg = (subject == me ? "Ви зцілили себе" : subject.FirstName + " зцілений(а) вашим дотиком!");
                    ok = true;
                    break;
                }
                case MiracleKind.Lightning:
                {
                    if (!_hasAim)
                    {
                        // Stage 20: choose the spot: the bolt falls exactly where you click
                        _aimLightning = true;
                        _miracleMenu = false;
                        Flash("Клацніть ЛКМ по землі, куди вдарити блискавку (Esc — скасувати)");
                        return;
                    }
                    if (_hasAim) { other = null; front = _aimPoint; }
                    VillagerView.Play(me.Id, Gesture.CallLightning, 0f, 0f, other != null ? other.Id : -1);
                    Vector3 hitDir = other != null ? other.Position : front;
                    at = hitDir;
                    Vector3 g = GroundOf(hitDir);
                    if (other != null)
                    {
                        DivineEffect.Lightning(g, hitDir.normalized);
                        AudioManager.PlayAt(AudioManager.Sfx.Thunder, g);
                        subject = other;
                        float harm = _settlements.WrathHurt(other, 0.45f, "блискавки з рук " + me.FullName);
                        msg = harm >= 10f ? "Блискавка вбила " + other.FirstName + "!" : "Блискавка вразила " + other.FirstName + "!";
                        if (other.Alive) VillagerView.Play(other.Id, Gesture.HeavyHit, 0f, 0.05f, me.Id);
                        GestureFx.Stars(g + hitDir.normalized * 1.7f, hitDir.normalized, 0.1f);
                    }
                    else
                    {
                        // Stage 17: whatever is in front: an animal, a house, a tree, a rock, water or the ground
                        _settlements.LightningStrike(front, out msg, out _, out var struck);
                        at = struck;
                        hitDir = struck;
                    }
                    _settlements.WrathFrighten(hitDir, 6f, 5f);
                    ok = true;
                    break;
                }
                case MiracleKind.Resurrect:
                {
                    var c = _settlements.NearestCorpse(me.Position, 6f, out var owner);
                    if (c == null)   // Stage 15 + 67: raise someone buried OR a fallen loyal dog / animal nearby!
                    {
                        VillagerView.Play(me.Id, Gesture.CastUp, 2f);
                        ok = _settlements.ResurrectFromGrave(me.Position, 6f, out msg);
                        if (!ok && VillageLife.Animals.AnimalManager.Instance != null)
                            ok = VillageLife.Animals.AnimalManager.Instance.ResurrectAnimal48(me.Position, 8f, out msg);
                        if (!ok) { Flash(msg ?? "Поруч немає тіл, могил чи загиблих тварин"); return; }
                        break;
                    }
                    VillagerView.Play(me.Id, Gesture.CastUp, 2f);
                    at = c.Position;
                    ok = _settlements.Resurrect(c, owner, out msg);
                    break;
                }
                case MiracleKind.Blessing:
                {
                    if (other == null) { Flash("Станьте перед жінкою, яку хочете благословити"); return; }
                    var woman = other.Gender == Gender.Female ? other : _settlements.GetVillager(other.SpouseId);
                    if (woman == null) { Flash(other.FirstName + " не має дружини, яку можна благословити"); return; }
                    if (!_settlements.MiracleChild(woman, me, out msg)) { Flash(msg); return; }
                    subject = woman;
                    at = woman.Position;
                    VillagerView.Play(me.Id, Gesture.Bless, 0f, 0f, woman.Id);
                    VillagerView.Play(woman.Id, Gesture.HandsToMouth, 0f, 0.5f, me.Id);
                    VillagerView.Queue(woman.Id, Gesture.Cheer, 1.6f);
                    Vector3 g = GroundOf(woman.Position);
                    GestureFx.Sparkles(g, woman.Position.normalized, new Color(1f, 0.8f, 0.9f), 20, 2.2f, 0.3f);
                    GestureFx.Hearts(g + woman.Position.normalized * 1.8f, woman.Position.normalized, 4, 0.6f);
                    ok = true;
                    break;
                }
                case MiracleKind.Fire:
                {
                    if (other != null && other.Alive)   // Stage 14: the person in front catches fire
                    {
                        VillagerView.Play(me.Id, Gesture.CastForward, 0f, 0f, other.Id);
                        _settlements.IgniteVillager(other, SettlementManager.PersonBurnMinutes);
                        subject = other;
                        at = other.Position;
                        msg = other.FirstName + " спалахнув(ла) від вашого жесту!";
                        ok = true;
                        break;
                    }
                    var rt = _settlements.GetRuntime(me.SettlementId);
                    BuildingData best = null;
                    SettlementRuntime owner = null;
                    float bestD = 10f;
                    foreach (var s in _settlements.Settlements)
                    {
                        var r = _settlements.GetRuntime(s.Id);
                        if (r == null) continue;
                        foreach (var b in s.Buildings)
                        {
                            if (b == null || b.Burned) continue;
                            float d = SphericalMath.ArcDistance(b.Position, me.Position, _planet.Data.Radius) - BuildingCatalog.Footprint(b.Type);
                            if (d < bestD) { bestD = d; best = b; owner = r; }
                        }
                    }
                    if (best == null) { Flash("Поруч немає будівлі, яку можна підпалити"); return; }
                    VillagerView.Play(me.Id, Gesture.CastForward, 0f, 0f, -1);
                    _settlements.WrathIgnite(owner, best, 150f + Random.value * 60f);
                    at = best.Position;
                    msg = "Від вашого жесту спалахнуло «" + best.Name + "»!";
                    ok = true;
                    break;
                }
                case MiracleKind.Bread:
                {
                    float got = _settlements.MiracleBread(me);
                    VillagerView.Play(me.Id, Gesture.CastUp, 1.6f);
                    Vector3 g = GroundOf(me.Position);
                    GestureFx.Sparkles(g, up, new Color(1f, 0.85f, 0.45f), 16, 2f, 0.3f);
                    msg = got > 0f ? "З неба падає хліб: +" + got.ToString("0") + " їжі на склад" : "Тут немає села, яке можна нагодувати";
                    ok = got > 0f;
                    break;
                }
                case MiracleKind.Calm:
                {
                    int n = _settlements.MiracleCalm(me.Position, 20f);
                    for (int i = _brawlers.Count - 1; i >= 0; i--) EndBrawl(i, null, false);
                    VillagerView.Play(me.Id, Gesture.CastUp, 1.6f);
                    GestureFx.Sparkles(GroundOf(me.Position), up, new Color(0.7f, 0.85f, 1f), 18, 2f, 0.3f);
                    msg = n > 0 ? "Мир спускається на людей: зупинено бійок " + n : "Навколо запанував спокій";
                    ok = true;
                    break;
                }
                // ---------------------------------------------------------------- Stage 13
                case MiracleKind.Rain:
                {
                    ok = _settlements.SendRain(me.Position, out msg);
                    if (!ok) break;
                    VillagerView.Play(me.Id, Gesture.CastUp, 2f);
                    GestureFx.Sparkles(GroundOf(me.Position), up, new Color(0.6f, 0.8f, 1f), 18, 2.2f, 0.3f);
                    break;
                }
                case MiracleKind.Harvest:
                {
                    ok = _settlements.BlessHarvest(me.Position, 14f, out msg);
                    if (!ok) break;
                    VillagerView.Play(me.Id, Gesture.Bless, 0f);
                    GestureFx.Sparkles(GroundOf(me.Position), up, new Color(0.6f, 1f, 0.45f), 22, 2.4f, 0.3f);
                    break;
                }
                case MiracleKind.Sermon:
                {
                    int n = _settlements.MiracleSermon(me, 16f);
                    VillagerView.Play(me.Id, Gesture.Preach, 4f);
                    if (n == 0) { Flash("Поруч немає нікого, хто би слухав проповідь"); return; }
                    GestureFx.Sparkles(GroundOf(me.Position), up, new Color(1f, 0.9f, 0.55f), 14, 2f, 0.5f);
                    msg = "Вашу проповідь слухають: " + n + " люд. Віра міцнішає";
                    ok = true;
                    break;
                }
                case MiracleKind.Tame:
                {
                    var am = VillageLife.Animals.AnimalManager.Instance;
                    var beast = am != null ? am.Nearest(me.Position, 8f, true) : null;
                    if (beast == null) { Flash("Поруч немає диких тварин (підійдіть ближче, до 8 кроків)"); return; }
                    var home = _settlements.GetRuntime(me.SettlementId);
                    if (home == null || !home.TameAnimal(me, beast)) { Flash("Ця тварина не піддається"); return; }
                    at = beast.Position;
                    VillagerView.Play(me.Id, Gesture.Pet, 0f);
                    Vector3 bg = GroundOf(beast.Position);
                    GestureFx.Hearts(bg + beast.Position.normalized * 1.2f, beast.Position.normalized, 3, 0.4f);
                    GestureFx.Sparkles(bg, beast.Position.normalized, new Color(1f, 0.85f, 0.6f), 12, 1.8f, 0.2f);
                    msg = "Звір лагідно схиляє голову: тепер він свійський";
                    ok = true;
                    break;
                }
            }
            if (!ok) { if (msg != null) Flash(msg); return; }
            if (powers != null) powers.TrySpend(def.Cost);
            _settlements.MessiahDeed34(me, def.Kind.ToString());   // Stage 34: good miracles seen by the people make a messiah
            _miracleCooldown = 4f;
            _actionHold = 1.6f;
            if (def.Kind != MiracleKind.Resurrect && def.Kind != MiracleKind.Sermon)   // they report their witnesses themselves
            {
                int seen = _settlements.MiracleWitnesses(me, at, def.Kind, subject, _miracleAttackers);
                if (seen > 0) msg += " · свідків: " + seen;
            }
            foreach (var a in _miracleAttackers)
                if (a.Alive) StartBrawl(a, a.FirstName + " кидається на вас: «Ти вбивця!»");
            if (msg != null) Flash(msg);
        }

        /// <summary>Stage 20: the point of the ground under the mouse cursor (planet chunks only), within 60 steps.</summary>
        bool AimAtCursor(out Vector3 dir)
        {
            dir = Vector3.zero;
            var cam = Camera.main;
            if (cam == null || _planet == null) return false;
            var ray = cam.ScreenPointToRay(InputService.PointerPosition);
            var hits = Physics.RaycastAll(ray, 2000f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
                if (_planet.IsTerrain(h.collider) && h.distance < best) { best = h.distance; dir = _planet.DirectionOf(h.point); }
            if (best == float.MaxValue) return false;
            if (_target != null && SphericalMath.ArcDistance(dir, _target.Position, _planet.Data.Radius) > 60f) { Flash("Занадто далеко: блискавку з рук можна кинути на 60 кроків"); return false; }
            return true;
        }

        Vector3 GroundOf(Vector3 dir)
        {
            _planet.TryGetGround(dir.normalized, out var g, out _);
            return g;
        }

        void DrawMiracleMenu(float vw, float vh)
        {
            if (!_miracleMenu) return;
            var powers = Powers;
            float w = 360f, rowH = 28f;
            float h = 44f + Miracles.Length * (rowH + 4f) + 26f;
            Rect r = new Rect(vw - w - 16f, vh * 0.5f - h * 0.5f, w, h);
            if (_menuOpen) r.x -= 314f;   // Stage 13: next to the interaction window, never on top of it
            _hudRects.Add(r);
            GUI.Box(r, GUIContent.none, UiStyles.Panel);
            GUI.Label(new Rect(r.x + 12f, r.y + 8f, w - 60f, 24f), Loc.Tr("Чудеса" + (powers != null ? " · віра " + powers.Faith.ToString("0") : "")), UiStyles.Header);
            if (GUI.Button(new Rect(r.xMax - 34f, r.y + 6f, 26f, 24f), "×", UiStyles.Button)) _miracleMenu = false;
            float y = r.y + 40f;
            for (int i = 0; i < Miracles.Length; i++)
            {
                var m = Miracles[i];
                bool can = (powers == null || powers.Faith >= m.Cost) && _miracleCooldown <= 0f;
                GUI.enabled = can;
                int idx = i;
                Rect row = new Rect(r.x + 10f, y, w - 20f, rowH);
                if (GUI.Button(row, "       " + (i < 9 ? (i + 1).ToString() : i == 9 ? "0" : "·") + ". " + Loc.Tr(m.Name) + " (" + m.Cost.ToString("0") + ") — " + Loc.Tr(m.Hint), UiStyles.PowerButton))
                    _menuPending = () => WorkMiracle(idx);
                GUI.enabled = true;
                VillageLife.UI.Icons.Draw(new Rect(row.x + 4f, row.y + 2f, rowH - 4f, rowH - 4f), VillageLife.UI.PowerLocks.IconOf(m.Kind), !can);   // Stage 17
                y += rowH + 4f;
            }
            GUI.Label(new Rect(r.x + 12f, y, w - 24f, 22f), Loc.Tr(InputService.KeyName(GameAction.Miracles) + ": закрити · 1-9, 0: швидкий вибір"), UiStyles.Small);
        }
    }
}
