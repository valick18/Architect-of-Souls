using UnityEngine;
using VillageLife.Core;
using VillageLife.Jobs;
using VillageLife.Settlements;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Stage 27: a memorial statue: the villager's own model (CharacterBuilder: face, hair, clothes, race features)
    /// carved in stone at full height on a pedestal with a bronze plaque. The pose tells the deed: a discoverer holds
    /// up a scroll, a defender stands with a sword and a shield, a valiant fighter leans on a spear. A click opens the
    /// statue window (StatuePanel): to whom it stands and for what.
    /// </summary>
    public sealed class StatueView : MonoBehaviour
    {
        public StatueRecord Record { get; private set; }
        CharacterRig _rig;
        Planet _planet;

        static readonly AssetMesh[] _pedestals67 = new AssetMesh[4];

        public void Init(StatueRecord rec, VillagerData data, Planet planet)
        {
            Record = rec;
            _planet = planet;
            name = "Statue_" + rec.Name;
            Place();
            // Stage 68: Statue archetype strictly matches what the person ACTUALLY did (NO Astronomer, NO random mismatched props!)
            int archetype = PickArchetype68(rec, data);
            if (BlenderModelLoader72.TrySpawn("Models/StatuePedestal", "Pedestal", transform) == null)
                Pedestal(archetype % 4).Spawn("Pedestal", transform);

            var sp = SpeciesRegistry.Get(data.SpeciesId);
            var stage = sp.StageOf(data.AgeYears);
            float k = stage == LifeStage.Child ? 0.75f : stage == LifeStage.Teen ? 0.92f : 1f;
            float scale = sp.BodyScale * (data.Appearance != null ? data.Appearance.Height : 1f) * k * 1.08f;
            var figure = new GameObject("Figure").transform;
            figure.SetParent(transform, false);
            figure.localPosition = new Vector3(0f, 1.07f, 0f);
            figure.localScale = Vector3.one * scale;
            data.Sick = false;
            data.Pregnant = false;
            bool isRoyalStatue = (rec.Kind >= 7 && rec.Kind <= 10) || data.RoyalTitle42 == (int)RoyalStatus42.Monarch;
            if (isRoyalStatue) data.RoyalTitle42 = (int)RoyalStatus42.Monarch;
            _rig = CharacterBuilder.Build(figure, data, stage, sp);
            PoseArchetype68(archetype, rec.Kind, figure);
            bool bronzeStatue = isRoyalStatue || rec.Kind == 1 || rec.Kind == 2;
            Petrify(figure, isRoyalStatue ? _rig?.Crown41 : null, bronzeStatue);
            if ((rec.Kind >= 3 && rec.Kind <= 6) && _rig != null && _rig.Joints[CharacterRig.JHead] != null)   // Stage 34: the messiah's golden halo
                AssetLibrary.Halo34().Spawn("Halo", _rig.Joints[CharacterRig.JHead], new Vector3(0f, 0.3f, -0.04f), Quaternion.Euler(-12f, 0f, 0f), Vector3.one, false);

            var col = gameObject.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1.9f, 0f);
            col.size = new Vector3(1.6f, 3.8f, 1.6f);
        }

        /// <summary>Stage 68: maps each statue strictly to what the person ACTUALLY did (role, royal status, deeds, profession).</summary>
        static int PickArchetype68(StatueRecord rec, VillagerData data)
        {
            if (rec == null) return 0;
            // 1. Royal monarchs (7..10) -> regal royal stances (NEVER wheat sheaf or unrelated tools!)
            if (rec.Kind == 7) return 0;       // Royal Conqueror (Sword, Shield, Cape, Crown)
            if (rec.Kind == 8) return 11;      // Royal Reformer / Lawgiver (Scroll, Cape, Crown)
            if (rec.Kind == 9) return 1;       // Royal Defender (Spear, Armor, Cape, Crown)
            if (rec.Kind == 10) return 10;     // Sovereign Monarch (Staff/Scepter, Cape, Crown)
            // 2. Messiah statues (3..6) -> sacred angelic/prophet stances
            if (rec.Kind == 3) return 9;       // Winged Prophet (Outstretched blessing arms & marble wings)
            if (rec.Kind == 4) return 6;       // Sacred Healer (Staff & compassionate blessing)
            if (rec.Kind == 5) return 9;       // Miracle-worker (Outstretched blessing arms)
            if (rec.Kind == 6) return 6;       // Provider / Giver (Staff & open hand)
            // 3. Match actual Deed text first (including specific Discovery/Technology domains so statues are NEVER all scrolls!)
            string reason = (rec.Deed ?? "").ToLowerInvariant();
            if (reason.Contains("корол") || reason.Contains("монарх") || reason.Contains("вожд") || (data != null && data.RoyalTitle42 == (int)RoyalStatus42.Monarch))
                return 10; // Sovereign
            if (reason.Contains("захис") || reason.Contains("перемог") || reason.Contains("бій") || reason.Contains("воїн") || reason.Contains("війн")
                || reason.Contains("збро") || reason.Contains("порох") || reason.Contains("меч") || reason.Contains("пістол") || reason.Contains("автомат") || reason.Contains("ядерн") || reason.Contains("брон"))
                return (rec.VillagerId & 1) == 0 ? 0 : 1; // Sword+Shield or Spear Warrior
            if (reason.Contains("будів") || reason.Contains("збудув") || reason.Contains("майстер") || reason.Contains("мурув") || reason.Contains("цегл") || reason.Contains("бетон") || reason.Contains("замок") || reason.Contains("архітект"))
                return 2; // Master Builder (Hammer)
            if (reason.Contains("ковал") || reason.Contains("метал") || reason.Contains("кузн") || reason.Contains("стал") || reason.Contains("заліз") || reason.Contains("мід") || reason.Contains("бронз"))
                return 7; // Master Blacksmith (Hammer + Anvil)
            if (reason.Contains("лісоруб") || reason.Contains("дерев") || reason.Contains("руб") || reason.Contains("тесл"))
                return 3; // Woodcutter (Axe)
            if (reason.Contains("риб") || reason.Contains("море") || reason.Contains("корабл") || reason.Contains("верф") || reason.Contains("навігац"))
                return 4; // Navigator / Fisher
            if (reason.Contains("шахт") || reason.Contains("камен") || reason.Contains("руд") || reason.Contains("гірнич"))
                return 8; // Miner / Mason (Pickaxe)
            if (reason.Contains("полюв") || reason.Contains("мислив") || reason.Contains("вовк") || reason.Contains("ведмед"))
                return 1; // Hunter / Defender (Spear)
            if (reason.Contains("врожа") || reason.Contains("ферм") || reason.Contains("поле") || reason.Contains("хліб") || reason.Contains("землероб") || reason.Contains("теплиц") || reason.Contains("добрив") || reason.Contains("сад"))
                return 5; // Farmer (Shovel/Hoe)
            if (reason.Contains("лікар") || reason.Contains("медиц") || reason.Contains("цілит") || reason.Contains("хімі"))
                return 6; // Healer / Alchemist (Staff)
            if (reason.Contains("відкри") || reason.Contains("технолог") || reason.Contains("винахід") || reason.Contains("вчен") || reason.Contains("наук") || reason.Contains("космос") || reason.Contains("електр") || reason.Contains("двигун"))
            {
                // Rotate across 4 distinct discovery archetypes: Scroll (11), Torch of Enlightenment (12), Inventor Wrench (13), Globe/Sphere Pioneer (14)!
                int hash = Mathf.Abs((rec.VillagerId * 31) ^ (rec.Deed != null ? rec.Deed.Length * 17 : 0));
                return 11 + (hash % 4);
            }
            // 4. Fallback to the villager's actual Profession!
            if (data != null)
            {
                switch (data.Profession)
                {
                    case Profession.Hunter: return 1;
                    case Profession.Builder: return 2;
                    case Profession.Woodcutter: return 3;
                    case Profession.Fisher: return 4;
                    case Profession.Gatherer:
                    case Profession.Herder: return 5;
                    case Profession.Healer: return 6;
                    case Profession.Steelworker: return 7;
                    case Profession.Miner:
                    case Profession.ClayDigger: return 8;
                    case Profession.Scholar: return 11;
                }
            }
            // 5. Fallback by original statue Kind (0 = Discoverer, 1 = Defender, 2 = Valiant)
            if (rec.Kind == 0) return 11;
            if (rec.Kind == 1) return 0;
            if (rec.Kind == 2) return 1;
            return 6;
        }

        void Place()
        {
            Vector3 up = Record.Position.normalized;
            _planet.TryGetGround(up, out var g, out _);
            SphericalMath.TangentBasis(up, out var t1, out var t2);
            float a = Record.HeadingDeg * Mathf.Deg2Rad;
            Vector3 fwd = t1 * Mathf.Cos(a) + t2 * Mathf.Sin(a);
            transform.SetPositionAndRotation(g - up * 0.05f, Quaternion.LookRotation(fwd, up));
        }

        /// <summary>Stage 68: 12 clean, grounded heroic statue stances using ONLY properly fitted CharacterRig tools (NO misaligned hand blobs!).</summary>
        void PoseArchetype68(int archetype, int origKind, Transform figure)
        {
            var r = _rig;
            if (r == null) return;
            GameObject[] props = { r.Axe, r.Hammer, r.Rod, r.Spear, r.Club, r.Staff, r.Stick, r.Scroll, r.Shovel, r.Pick, r.BronzeSpear, r.IronSpear, r.ShortSword, r.IronSword, r.Shield, r.Belly, r.FishingNet41, r.ArmorHelmet41, r.ArmorChest41, r.ArmorCape41, r.Trowel46, r.Wrench46, r.ModernTool46, r.HardHat46 };
            foreach (var p in props) if (p != null) p.SetActive(false);
            var J = r.Joints;
            var chest = J[CharacterRig.JChest];
            J[CharacterRig.JHead].localRotation = Quaternion.Euler(-8f, 0f, 0f);
            if (r.Eyelids != null) r.Eyelids.localRotation = Quaternion.Euler(CharacterRig.LidOpen, 0f, 0f);

            switch (archetype)
            {
                case 0:   // 1. Sword & Shield Warrior / Conqueror
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-138f, 0f, 16f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-18f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-38f, 0f, -10f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-62f, 0f, 0f);
                    J[CharacterRig.JUpperLegL].localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    if (r.IronSword != null) r.IronSword.SetActive(true);
                    if (r.Shield != null) r.Shield.SetActive(true);
                    if (r.ArmorCape41 != null) r.ArmorCape41.SetActive(true);
                    break;
                case 1:   // 2. Spearman Defender / Hunter (Stage 68: clean upright spear beside hand, no bulky clipping armor!)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-48f, 0f, 18f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-38f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-24f, 0f, -10f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-68f, 0f, 20f);
                    if (r.IronSpear != null) r.IronSpear.SetActive(true); else if (r.Spear != null) r.Spear.SetActive(true);
                    break;
                case 2:   // 3. Master Builder (Hammer raised proudly)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-118f, -10f, 16f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-62f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-28f, 0f, -14f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-74f, 0f, 26f);
                    if (r.Hammer != null) r.Hammer.SetActive(true);
                    break;
                case 3:   // 4. Master Woodcutter (Axe on shoulder)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-112f, -8f, 18f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-78f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-22f, 0f, -14f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-48f, 0f, 12f);
                    if (r.Axe != null) r.Axe.SetActive(true);
                    break;
                case 4:   // 5. Master Fisher (Fishing rod)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-48f, 0f, 14f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-45f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-32f, 0f, -12f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-64f, 0f, 18f);
                    if (r.Rod != null) r.Rod.SetActive(true);
                    break;
                case 5:   // 6. Master Farmer (Shovel planted beside stance)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-42f, 0f, 14f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-52f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-24f, 0f, -14f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-68f, 0f, 22f);
                    if (r.Shovel != null) r.Shovel.SetActive(true);
                    break;
                case 6:   // 7. Wise Healer / Elder (Staff + open blessing hand)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-38f, 0f, 12f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-58f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-68f, 8f, -16f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-24f, 0f, 0f);
                    if (r.Staff != null) r.Staff.SetActive(true);
                    break;
                case 7:   // 8. Master Blacksmith (Hammer raised + carved stone anvil beside feet)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-122f, 0f, 18f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-52f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-36f, 0f, -14f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-42f, 0f, 0f);
                    if (r.Hammer != null) r.Hammer.SetActive(true);
                    SpawnProp67("Anvil", figure, b => { int s = b.Col(Color.grey); b.Box(new Vector3(-0.42f, 0.18f, 0.22f), new Vector3(0.32f, 0.36f, 0.26f), s); b.Box(new Vector3(-0.42f, 0.44f, 0.22f), new Vector3(0.56f, 0.18f, 0.28f), s); });
                    break;
                case 8:   // 9. Master Miner / Stone Mason (Pickaxe)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-118f, -8f, 16f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-70f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-28f, 0f, -12f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-52f, 0f, 12f);
                    if (r.Pick != null) r.Pick.SetActive(true);
                    break;
                case 9:   // 10. Winged Prophet / Messiah (Outstretched blessing arms & marble wings)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-78f, 0f, 38f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-14f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-78f, 0f, -38f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-14f, 0f, 0f);
                    if (chest != null) SpawnProp67("StoneWings", chest, b =>
                    {
                        int s = b.Col(Color.grey);
                        for (int side = -1; side <= 1; side += 2)
                            for (int f = 0; f < 5; f++)
                            {
                                float fx = side * (0.28f + f * 0.18f);
                                float fy = 0.42f - f * 0.14f;
                                b.Beam(new Vector3(side * 0.12f, 0.22f - f * 0.04f, -0.18f), new Vector3(fx, fy, -0.34f - f * 0.03f), 0.065f - f * 0.007f, 4, s);
                            }
                    });
                    break;
                case 10:  // 11. Sovereign Monarch (Royal cape, Staff/Scepter, majestic gaze)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-44f, 0f, 14f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-54f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-26f, 0f, -12f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-72f, 0f, 24f);
                    if (r.Staff != null) r.Staff.SetActive(true);
                    if (r.ArmorCape41 != null) r.ArmorCape41.SetActive(true);
                    break;
                case 12:  // 13. Pioneer / Torch of Enlightenment (torch firmly gripped in right hand!)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-132f, -6f, 12f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-24f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-22f, 0f, -10f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-48f, 0f, 16f);
                    SpawnProp67("Torch81", J[CharacterRig.JHandR], b =>
                    {
                        int handle = b.Col(new Color(0.55f, 0.55f, 0.58f));
                        int flame = b.Col(new Color(0.95f, 0.85f, 0.45f));
                        b.Cylinder(new Vector3(0f, -0.10f, 0.04f), 0.030f, 0.052f, 0.46f, 8, handle);
                        b.Ellipsoid(new Vector3(0f, 0.40f, 0.04f), new Vector3(0.085f, 0.14f, 0.085f), 7, 8, flame);
                    });
                    break;
                case 13:  // 14. Inventor / Engineer (sculpted gear wheel held cleanly in palm!)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-84f, -12f, 14f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-48f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-28f, 0f, -12f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-66f, 0f, 22f);
                    SpawnProp67("Gear81", J[CharacterRig.JHandR], b =>
                    {
                        int metal = b.Col(new Color(0.72f, 0.74f, 0.78f));
                        int hub = b.Col(new Color(0.52f, 0.54f, 0.58f));
                        Vector3 p = new Vector3(0f, -0.14f, 0.06f);
                        b.Cylinder(p, 0.16f, 0.16f, 0.05f, 12, metal);
                        b.Cylinder(p + new Vector3(0f, -0.01f, 0f), 0.06f, 0.06f, 0.07f, 8, hub);
                        for (int t = 0; t < 8; t++)
                        {
                            float a = t * 45f * Mathf.Deg2Rad;
                            b.Box(p + new Vector3(Mathf.Cos(a) * 0.17f, 0.025f, Mathf.Sin(a) * 0.17f), new Vector3(0.055f, 0.05f, 0.055f), metal);
                        }
                    });
                    break;
                case 14:  // 15. Explorer / Scientist (Celestial Globe cradled cleanly in right hand in front of chest!)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-70f, 14f, 10f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-52f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-34f, -8f, -12f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-64f, 0f, 18f);
                    SpawnProp67("Globe81", J[CharacterRig.JHandR], b =>
                    {
                        int orb = b.Col(new Color(0.76f, 0.79f, 0.84f));
                        int ring = b.Col(new Color(0.58f, 0.60f, 0.65f));
                        Vector3 p = new Vector3(0f, -0.18f, 0.05f);
                        b.Ellipsoid(p, Vector3.one * 0.14f, 10, 12, orb);
                        b.Cylinder(p + new Vector3(0f, -0.012f, 0f), 0.18f, 0.18f, 0.024f, 14, ring);
                    });
                    break;
                default:  // 12. Scholar / Discoverer / Lawgiver (Scroll held aloft + cape if royal)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-112f, -10f, 14f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-28f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-32f, 0f, -12f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-66f, 0f, 22f);
                    if (r.Scroll != null) r.Scroll.SetActive(true);
                    if (origKind == 8 && r.ArmorCape41 != null) r.ArmorCape41.SetActive(true);
                    break;
            }
        }

        static void SpawnProp67(string propName, Transform parent, System.Action<MeshBuilder> build)
        {
            var b = new MeshBuilder();
            build(b);
            b.Build("StatueProp_" + propName).Spawn(propName, parent);
        }

        /// <summary>Stage 73: Sculpted statue materials — burnished antique bronze for monarchs &amp; war heroes, polished Carrara marble for scholars/prophets/citizens, gilded gold for royal crowns.</summary>
        static void Petrify(Transform figure, GameObject keepGildedCrown = null, bool bronzeStatue = false)
        {
            foreach (var mr in figure.GetComponentsInChildren<Renderer>(true))
            {
                if (keepGildedCrown != null && (mr.gameObject == keepGildedCrown || mr.transform.IsChildOf(keepGildedCrown.transform)))
                {
                    var gmats = mr.sharedMaterials;
                    for (int i = 0; i < gmats.Length; i++) gmats[i] = MaterialFactory.GetLit(new Color(0.92f, 0.74f, 0.24f), 0.68f, 0.80f);
                    mr.sharedMaterials = gmats;
                    continue;
                }
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Color c = Color.grey;
                    if (mats[i] != null) c = mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : mats[i].HasProperty("_Color") ? mats[i].color : Color.grey;
                    float l = Mathf.Clamp01(0.3f * c.r + 0.59f * c.g + 0.11f * c.b);
                    Color s;
                    float smooth, metal;
                    if (bronzeStatue)
                    {
                        float shade = Mathf.Lerp(0.68f, 1.18f, l);
                        s = new Color(Mathf.Clamp01(0.58f * shade), Mathf.Clamp01(0.44f * shade), Mathf.Clamp01(0.24f * shade));
                        smooth = 0.48f;
                        metal = 0.62f;
                    }
                    else
                    {
                        float marble = Mathf.Lerp(0.76f, 0.96f, l);
                        s = new Color(marble, marble * 0.985f, marble * 0.955f);
                        smooth = 0.30f;
                        metal = 0.04f;
                    }
                    s = new Color(Mathf.Round(s.r * 24f) / 24f, Mathf.Round(s.g * 24f) / 24f, Mathf.Round(s.b * 24f) / 24f);   // few shared materials
                    mats[i] = MaterialFactory.GetLit(s, smooth, metal);
                }
                mr.sharedMaterials = mats;
            }
        }

        static AssetMesh Pedestal(int style = 0)
        {
            int idx = Mathf.Abs(style) % 4;
            if (_pedestals67[idx] != null && _pedestals67[idx].Mesh != null) return _pedestals67[idx];
            var b = new MeshBuilder();
            int stone = b.Col(new Color(0.64f, 0.62f, 0.58f), 0.1f);
            int dark = b.Col(new Color(0.48f, 0.46f, 0.44f), 0.1f);
            int marble = b.Col(new Color(0.80f, 0.78f, 0.74f), 0.18f);
            int bronze = b.Col(new Color(0.68f, 0.49f, 0.22f), 0.58f);
            if (idx == 0)
            {
                // Classic stepped square plinth with bronze plaque
                b.Box(new Vector3(0f, 0.12f, 0f), new Vector3(1.62f, 0.24f, 1.62f), dark, stone);
                b.Box(new Vector3(0f, 0.60f, 0f), new Vector3(1.18f, 0.74f, 1.18f), stone, stone);
                b.Box(new Vector3(0f, 1.01f, 0f), new Vector3(1.36f, 0.12f, 1.36f), dark, marble);
                b.Box(new Vector3(0f, 0.62f, 0.60f), new Vector3(0.74f, 0.34f, 0.04f), bronze);
            }
            else if (idx == 1)
            {
                // Octagonal classical column pedestal
                b.Cylinder(new Vector3(0f, 0f, 0f), 0.96f, 0.88f, 0.24f, 8, dark, stone);
                b.Cylinder(new Vector3(0f, 0.24f, 0f), 0.68f, 0.62f, 0.72f, 8, marble, stone);
                b.Cylinder(new Vector3(0f, 0.96f, 0f), 0.78f, 0.82f, 0.12f, 8, dark, marble);
                b.Box(new Vector3(0f, 0.60f, 0.64f), new Vector3(0.58f, 0.28f, 0.04f), bronze);
            }
            else if (idx == 2)
            {
                // Fluted temple plinth with corner pilasters
                b.Box(new Vector3(0f, 0.14f, 0f), new Vector3(1.70f, 0.28f, 1.70f), dark, marble);
                b.Box(new Vector3(0f, 0.62f, 0f), new Vector3(1.12f, 0.68f, 1.12f), marble, marble);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        b.Cylinder(new Vector3(sx * 0.56f, 0.28f, sz * 0.56f), 0.12f, 0.11f, 0.68f, 6, stone);
                b.Box(new Vector3(0f, 1.01f, 0f), new Vector3(1.42f, 0.12f, 1.42f), dark, marble);
                b.Box(new Vector3(0f, 0.62f, 0.58f), new Vector3(0.68f, 0.30f, 0.04f), bronze);
            }
            else
            {
                // Heroic tiered dark granite monument with gilded molding
                b.Box(new Vector3(0f, 0.10f, 0f), new Vector3(1.78f, 0.20f, 1.78f), dark);
                b.Box(new Vector3(0f, 0.28f, 0f), new Vector3(1.48f, 0.18f, 1.48f), stone);
                b.Box(new Vector3(0f, 0.66f, 0f), new Vector3(1.16f, 0.58f, 1.16f), dark, stone);
                b.Box(new Vector3(0f, 0.99f, 0f), new Vector3(1.32f, 0.08f, 1.32f), bronze);
                b.Box(new Vector3(0f, 1.05f, 0f), new Vector3(1.24f, 0.06f, 1.24f), marble);
            }
            _pedestals67[idx] = b.Build("StatuePedestal67_" + idx);
            return _pedestals67[idx];
        }

        void OnDestroy()
        {
            if (_rig != null) _rig.DestroyMeshes();
            _rig = null;
        }
    }
}
