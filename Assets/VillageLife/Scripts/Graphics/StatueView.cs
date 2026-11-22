using UnityEngine;
using VillageLife.Core;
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

        static AssetMesh _pedestal;

        public void Init(StatueRecord rec, VillagerData data, Planet planet)
        {
            Record = rec;
            _planet = planet;
            name = "Statue_" + rec.Name;
            Place();
            Pedestal().Spawn("Pedestal", transform);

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
            bool isRoyalStatue = rec.Kind >= 7 && rec.Kind <= 10;
            if (isRoyalStatue) data.RoyalTitle42 = (int)RoyalStatus42.Monarch;
            _rig = CharacterBuilder.Build(figure, data, stage, sp);
            Pose(rec.Kind);
            Petrify(figure, isRoyalStatue ? _rig?.Crown41 : null);
            if (rec.Kind >= 3 && rec.Kind <= 6 && _rig != null && _rig.Joints[CharacterRig.JHead] != null)   // Stage 34: the messiah's golden halo
                AssetLibrary.Halo34().Spawn("Halo", _rig.Joints[CharacterRig.JHead], new Vector3(0f, 0.3f, -0.04f), Quaternion.Euler(-12f, 0f, 0f), Vector3.one, false);

            var col = gameObject.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1.9f, 0f);
            col.size = new Vector3(1.6f, 3.8f, 1.6f);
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

        void Pose(int kind)
        {
            var r = _rig;
            if (r == null) return;
            GameObject[] props = { r.Axe, r.Hammer, r.Rod, r.Spear, r.Club, r.Staff, r.Stick, r.Scroll, r.Shovel, r.Pick, r.BronzeSpear, r.IronSpear, r.ShortSword, r.IronSword, r.Shield, r.Belly, r.FishingNet41, r.ArmorHelmet41, r.ArmorChest41, r.ArmorCape41, r.Trowel46, r.Wrench46, r.ModernTool46, r.HardHat46 };
            foreach (var p in props) if (p != null) p.SetActive(false);
            var J = r.Joints;
            J[CharacterRig.JHead].localRotation = Quaternion.Euler(-8f, 0f, 0f);
            if (r.Eyelids != null) r.Eyelids.localRotation = Quaternion.Euler(CharacterRig.LidOpen, 0f, 0f);
            switch (kind)
            {
                case 0:   // a discoverer: the scroll held up high, facing forward
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-165f, 0f, 12f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-15f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(0f, 0f, -38f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-20f, 0f, 82f);
                    if (r.Scroll != null) { r.Scroll.SetActive(true); r.Scroll.transform.localRotation *= Quaternion.Euler(0f, 180f, 0f); }
                    break;
                case 1:   // a defender: sword raised, the shield before the body
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-70f, 0f, 10f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-55f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-35f, 0f, -8f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-65f, 0f, 0f);
                    if (r.IronSword != null) r.IronSword.SetActive(true); else if (r.ShortSword != null) r.ShortSword.SetActive(true);
                    if (r.Shield != null) r.Shield.SetActive(true);
                    J[CharacterRig.JUpperLegL].localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    J[CharacterRig.JLowerLegL].localRotation = Quaternion.Euler(10f, 0f, 0f);
                    break;
                case 3:   // Stage 34, the messiah who preached: both arms open towards the people
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-75f, 0f, 35f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-75f, 0f, -35f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    break;
                case 4:   // the healer: the right palm held out, the left hand on the heart, the head bowed
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-60f, 0f, 6f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-8f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-30f, 0f, -6f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-95f, 0f, 30f);
                    J[CharacterRig.JHead].localRotation = Quaternion.Euler(12f, 0f, 0f);
                    break;
                case 5:   // the one who raised the dead: both arms high to the sky, the face up
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-165f, 0f, 25f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-165f, 0f, -25f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    J[CharacterRig.JHead].localRotation = Quaternion.Euler(-25f, 0f, 0f);
                    break;
                case 6:   // the giver: both hands hold out the gift
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-55f, 0f, 12f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-45f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-55f, 0f, -12f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-45f, 0f, 0f);
                    break;
                case 7:   // Stage 42: King-Conqueror (raised sword, shield, royal crown)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-145f, 0f, 16f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-18f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-38f, 0f, -10f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-60f, 0f, 0f);
                    if (r.IronSword != null) r.IronSword.SetActive(true); else if (r.ShortSword != null) r.ShortSword.SetActive(true);
                    if (r.Shield != null) r.Shield.SetActive(true);
                    if (r.ArmorCape41 != null) r.ArmorCape41.SetActive(true);
                    break;
                case 8:   // Stage 42: King-Reformer / Builder / Scholar (scroll held high, royal crown)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-155f, 0f, 12f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-20f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-18f, 0f, -24f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-65f, 0f, 35f);
                    if (r.Scroll != null) r.Scroll.SetActive(true);
                    break;
                case 9:   // Stage 42: King-Defender / Savior (spear & shield, royal crown)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-35f, 0f, 14f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-60f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-35f, 0f, -10f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-65f, 0f, 0f);
                    if (r.IronSpear != null) r.IronSpear.SetActive(true); else if (r.Spear != null) r.Spear.SetActive(true);
                    if (r.Shield != null) r.Shield.SetActive(true);
                    break;
                case 10:  // Stage 42: King-Peacemaker / Wise Ruler (royal staff & open palm, royal crown)
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-40f, 0f, 12f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-50f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-65f, 0f, -20f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-15f, 0f, 0f);
                    if (r.Staff != null) r.Staff.SetActive(true);
                    break;
                default:  // valour: leaning on a spear, the free hand on the chest
                    J[CharacterRig.JUpperArmR].localRotation = Quaternion.Euler(-25f, 0f, 14f);
                    J[CharacterRig.JLowerArmR].localRotation = Quaternion.Euler(-70f, 0f, 0f);
                    J[CharacterRig.JUpperArmL].localRotation = Quaternion.Euler(-30f, 0f, -6f);
                    J[CharacterRig.JLowerArmL].localRotation = Quaternion.Euler(-95f, 0f, 30f);
                    if (r.IronSpear != null) r.IronSpear.SetActive(true); else if (r.Spear != null) r.Spear.SetActive(true);
                    break;
            }
        }

        /// <summary>Every material of the figure becomes stone of the same lightness (royal crown keeps a gilded bronze sheen).</summary>
        static void Petrify(Transform figure, GameObject keepGildedCrown = null)
        {
            foreach (var mr in figure.GetComponentsInChildren<Renderer>(true))
            {
                if (keepGildedCrown != null && (mr.gameObject == keepGildedCrown || mr.transform.IsChildOf(keepGildedCrown.transform)))
                {
                    var gmats = mr.sharedMaterials;
                    for (int i = 0; i < gmats.Length; i++) gmats[i] = MaterialFactory.Get(new Color(0.84f, 0.68f, 0.28f), 0.55f);
                    mr.sharedMaterials = gmats;
                    continue;
                }
                var mats = mr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Color c = Color.grey;
                    if (mats[i] != null) c = mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : mats[i].HasProperty("_Color") ? mats[i].color : Color.grey;
                    float l = Mathf.Clamp01(0.3f * c.r + 0.59f * c.g + 0.11f * c.b);
                    float stone = Mathf.Lerp(0.5f, 0.82f, l);
                    Color s = new Color(stone * 1.02f, stone, stone * 0.95f);
                    s = new Color(Mathf.Round(s.r * 24f) / 24f, Mathf.Round(s.g * 24f) / 24f, Mathf.Round(s.b * 24f) / 24f);   // few shared materials
                    mats[i] = MaterialFactory.Get(s, 0.12f);
                }
                mr.sharedMaterials = mats;
            }
        }

        static AssetMesh Pedestal()
        {
            if (_pedestal != null && _pedestal.Mesh != null) return _pedestal;
            var b = new MeshBuilder();
            int stone = b.Col(new Color(0.62f, 0.6f, 0.57f), 0.1f), dark = b.Col(new Color(0.5f, 0.48f, 0.46f), 0.1f), bronze = b.Col(new Color(0.62f, 0.45f, 0.22f), 0.55f);
            b.Box(new Vector3(0f, 0.12f, 0f), new Vector3(1.55f, 0.24f, 1.55f), dark, stone);
            b.Box(new Vector3(0f, 0.6f, 0f), new Vector3(1.15f, 0.74f, 1.15f), stone, stone);
            b.Box(new Vector3(0f, 1.01f, 0f), new Vector3(1.32f, 0.12f, 1.32f), dark, stone);
            b.Box(new Vector3(0f, 0.62f, 0.585f), new Vector3(0.72f, 0.32f, 0.03f), bronze);
            for (int i = 0; i < 3; i++) b.Box(new Vector3(0f, 0.7f - i * 0.08f, 0.603f), new Vector3(0.5f - i * 0.08f, 0.025f, 0.01f), dark);
            _pedestal = b.Build("StatuePedestal");
            return _pedestal;
        }

        void OnDestroy()
        {
            if (_rig != null) _rig.DestroyMeshes();
            _rig = null;
        }
    }
}
