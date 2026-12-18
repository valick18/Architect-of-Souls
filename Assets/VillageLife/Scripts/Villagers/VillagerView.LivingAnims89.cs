using UnityEngine;
using VillageLife.Buildings;
using VillageLife.Core;
using VillageLife.Economy;
using VillageLife.Graphics;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 89: Additional expressive 3D living-village props &amp; micro-animations:
    /// - Open 3D Book held during Study (school, library, campfire)
    /// - Curved Harvest Sickle during farming/gathering
    /// - Glowing rhythmic forge sparks during crafting/building near workshops &amp; smithies
    /// - Festive ribbon/lantern waved during Celebrations
    /// </summary>
    public sealed partial class VillagerView
    {
        static AssetMesh _bookMesh89, _sickleMesh89, _festMesh89, _sparkMesh89;
        GameObject _studyBook89, _sickleProp89, _festProp89, _sparkProp89;

        static void EnsureLivingMeshes89()
        {
            if (_bookMesh89 != null) return;
            // 1. Open 3D Book (leather cover + cream pages)
            {
                var b = new MeshBuilder { TwoSided = true };
                int cover = b.Col(new Color(0.46f, 0.20f, 0.12f));
                int page = b.Col(new Color(0.96f, 0.93f, 0.84f));
                int gold = b.Col(new Color(0.92f, 0.78f, 0.28f), 0.4f);
                b.Box(new Vector3(-0.10f, 0f, 0f), new Vector3(0.20f, 0.025f, 0.28f), cover);
                b.Box(new Vector3(0.10f, 0f, 0f), new Vector3(0.20f, 0.025f, 0.28f), cover);
                b.Box(new Vector3(-0.095f, 0.018f, 0f), new Vector3(0.18f, 0.020f, 0.25f), page);
                b.Box(new Vector3(0.095f, 0.018f, 0f), new Vector3(0.18f, 0.020f, 0.25f), page);
                b.Box(new Vector3(0f, 0.005f, 0f), new Vector3(0.025f, 0.032f, 0.28f), gold);
                _bookMesh89 = b.Build("OpenBook89");
            }
            // 2. Harvest Sickle (wooden grip + curved steel blade)
            {
                var b = new MeshBuilder { TwoSided = true };
                int wood = b.Col(new Color(0.52f, 0.34f, 0.16f));
                int steel = b.Col(new Color(0.80f, 0.84f, 0.90f), 0.7f);
                b.Cylinder(new Vector3(0f, 0f, 0f), 0.024f, 0.022f, 0.22f, 6, wood);
                b.Box(new Vector3(0.06f, 0.25f, 0f), new Vector3(0.14f, 0.045f, 0.014f), steel);
                b.Box(new Vector3(0.15f, 0.21f, 0f), new Vector3(0.12f, 0.036f, 0.012f), steel);
                _sickleMesh89 = b.Build("HarvestSickle89");
            }
            // 3. Festive Celebration Lantern / Ribbon Stick
            {
                var b = new MeshBuilder { TwoSided = true };
                int stick = b.Col(new Color(0.56f, 0.36f, 0.18f));
                int ribbonA = b.Col(new Color(0.96f, 0.28f, 0.36f), 0.15f, 0.4f);
                int lantern = b.Col(new Color(1.0f, 0.84f, 0.30f), 0.2f, 2.2f);
                b.Cylinder(new Vector3(0f, 0f, 0f), 0.020f, 0.018f, 0.42f, 6, stick);
                b.Ellipsoid(new Vector3(0f, 0.46f, 0f), new Vector3(0.085f, 0.11f, 0.085f), 3, 7, lantern);
                b.Box(new Vector3(0.08f, 0.34f, 0f), new Vector3(0.18f, 0.045f, 0.014f), ribbonA);
                _festMesh89 = b.Build("FestiveStick89");
            }
            // 4. Golden Forge / Craft Spark Cluster
            {
                var b = new MeshBuilder { TwoSided = true };
                int spark = b.Col(new Color(1.0f, 0.78f, 0.22f), 0.2f, 2.6f);
                b.Ellipsoid(new Vector3(0f, 0f, 0f), new Vector3(0.055f, 0.055f, 0.055f), 2, 5, spark);
                b.Ellipsoid(new Vector3(0.14f, 0.11f, 0.06f), new Vector3(0.038f, 0.038f, 0.038f), 2, 5, spark);
                b.Ellipsoid(new Vector3(-0.12f, 0.14f, -0.05f), new Vector3(0.036f, 0.036f, 0.036f), 2, 5, spark);
                _sparkMesh89 = b.Build("ForgeSparks89");
            }
        }

        void UpdateLivingAnims89(bool performing, bool visible, float t)
        {
            if (!visible || !performing || _rig == null || Data == null)
            {
                if (_studyBook89 != null && _studyBook89.activeSelf) _studyBook89.SetActive(false);
                if (_sickleProp89 != null && _sickleProp89.activeSelf) _sickleProp89.SetActive(false);
                if (_festProp89 != null && _festProp89.activeSelf) _festProp89.SetActive(false);
                if (_sparkProp89 != null && _sparkProp89.activeSelf) _sparkProp89.SetActive(false);
                return;
            }

            bool isStudy = Data.Action == ActionType.Study;
            bool isFest = Data.Action == ActionType.Celebrate;
            bool isHarvest = Data.Action == ActionType.Work && Data.Profession == VillageLife.Jobs.Profession.Gatherer;
            bool isSmithOrCraft = Data.Action == ActionType.Build || (Data.Action == ActionType.Work && Data.Profession == VillageLife.Jobs.Profession.Builder);

            if (!isStudy && !isFest && !isHarvest && !isSmithOrCraft)
            {
                if (_studyBook89 != null && _studyBook89.activeSelf) _studyBook89.SetActive(false);
                if (_sickleProp89 != null && _sickleProp89.activeSelf) _sickleProp89.SetActive(false);
                if (_festProp89 != null && _festProp89.activeSelf) _festProp89.SetActive(false);
                if (_sparkProp89 != null && _sparkProp89.activeSelf) _sparkProp89.SetActive(false);
                return;
            }

            EnsureLivingMeshes89();
            Transform handR = _rig.Joints[CharacterRig.JHandR];
            Transform handL = _rig.Joints[CharacterRig.JHandL];

            // 1. Open Book during Study
            if (isStudy && handL != null)
            {
                if (_studyBook89 == null)
                    _studyBook89 = _bookMesh89.Spawn("StudyBook89", handL, new Vector3(0.08f, 0.06f, 0.14f), Quaternion.Euler(28f, -15f, 0f), Vector3.one);
                if (!_studyBook89.activeSelf) _studyBook89.SetActive(true);
            }
            else if (_studyBook89 != null && _studyBook89.activeSelf) _studyBook89.SetActive(false);

            // 2. Harvest Sickle during Farm work
            if (isHarvest && handR != null)
            {
                if (_sickleProp89 == null)
                    _sickleProp89 = _sickleMesh89.Spawn("Sickle89", handR, new Vector3(0f, 0.05f, 0.06f), Quaternion.Euler(75f, 0f, -15f), Vector3.one);
                if (!_sickleProp89.activeSelf) _sickleProp89.SetActive(true);
            }
            else if (_sickleProp89 != null && _sickleProp89.activeSelf) _sickleProp89.SetActive(false);

            // 3. Festive Lantern/Ribbon during Celebrate
            if (isFest && handR != null)
            {
                if (_festProp89 == null)
                    _festProp89 = _festMesh89.Spawn("FestStick89", handR, new Vector3(0f, 0.06f, 0.04f), Quaternion.Euler(15f, 0f, 0f), Vector3.one);
                if (!_festProp89.activeSelf) _festProp89.SetActive(true);
                _festProp89.transform.localRotation = Quaternion.Euler(15f, Mathf.Sin(t * 7f) * 35f, Mathf.Cos(t * 6f) * 18f);
            }
            else if (_festProp89 != null && _festProp89.activeSelf) _festProp89.SetActive(false);

            // 4. Golden Forge/Build Sparks pulsing on hammer strike
            if (isSmithOrCraft && handR != null)
            {
                if (_sparkProp89 == null)
                    _sparkProp89 = _sparkMesh89.Spawn("Sparks89", handR, new Vector3(0f, 0.18f, 0.18f), Quaternion.identity, Vector3.one);
                float strike = Mathf.Sin(t * 5.0f);
                bool burst = strike > 0.72f;
                if (_sparkProp89.activeSelf != burst) _sparkProp89.SetActive(burst);
                if (burst)
                {
                    float s = 0.7f + (strike - 0.72f) * 2.5f;
                    _sparkProp89.transform.localScale = Vector3.one * s;
                    _sparkProp89.transform.localRotation = Quaternion.Euler(0f, t * 220f, 0f);
                }
            }
            else if (_sparkProp89 != null && _sparkProp89.activeSelf) _sparkProp89.SetActive(false);
        }
    }
}
