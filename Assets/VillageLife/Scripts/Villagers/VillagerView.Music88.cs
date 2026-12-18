using UnityEngine;
using VillageLife.Core;
using VillageLife.Graphics;

namespace VillageLife.Villagers
{
    /// <summary>
    /// Stage 88: Era-appropriate 3D musical instruments (Flute, Frame Drum, Lute/Kobza, Violin + Bow),
    /// expressive playing animations, and floating golden 3D music notes overhead so concerts are
    /// immediately readable from Settlement zoom.
    /// </summary>
    public sealed partial class VillagerView
    {
        static AssetMesh _instFlute88, _instDrum88, _instLute88, _instViolin88, _instBow88, _noteMesh88;
        GameObject _musicProp88, _musicBow88, _musicNoteA88, _musicNoteB88;
        int _musicPropKind88 = -1;

        /// <summary>0 = Flute (Era 0–2), 1 = Drum (Era 0–2), 2 = Lute/Kobza (Era 3–5), 3 = Violin (Era 6+).</summary>
        public int MusicInstrument88()
        {
            int era = CurrentEra41();
            if (era >= 6) return 3;
            if (era >= 3) return 2;
            return (Data != null && (Data.Id & 1) == 1) ? 1 : 0;
        }

        static void EnsureInstrumentMeshes88()
        {
            if (_instFlute88 != null) return;
            // 0. Carved wooden folk flute (Сопілка)
            {
                var b = new MeshBuilder { TwoSided = true };
                int wood = b.Col(new Color(0.64f, 0.42f, 0.20f));
                int ring = b.Col(new Color(0.28f, 0.17f, 0.08f));
                b.Cylinder(new Vector3(0f, -0.08f, 0f), 0.022f, 0.018f, 0.44f, 8, wood);
                b.Cylinder(new Vector3(0f, 0.04f, 0f), 0.025f, 0.025f, 0.03f, 8, ring);
                b.Cylinder(new Vector3(0f, 0.28f, 0f), 0.021f, 0.021f, 0.03f, 8, ring);
                _instFlute88 = b.Build("InstFlute88");
            }
            // 1. Hand frame drum (Бубен / Барабан)
            {
                var b = new MeshBuilder { TwoSided = true };
                int rim = b.Col(new Color(0.46f, 0.28f, 0.14f));
                int skin = b.Col(new Color(0.92f, 0.85f, 0.70f));
                int brass = b.Col(new Color(0.90f, 0.74f, 0.24f), 0.65f);
                b.Cylinder(new Vector3(0f, -0.06f, 0f), 0.22f, 0.22f, 0.12f, 12, rim, skin);
                for (int k = 0; k < 6; k++)
                {
                    float a = k * Mathf.PI / 3f;
                    b.Ellipsoid(new Vector3(Mathf.Cos(a) * 0.23f, 0f, Mathf.Sin(a) * 0.23f), new Vector3(0.03f, 0.02f, 0.03f), 2, 5, brass);
                }
                _instDrum88 = b.Build("InstDrum88");
            }
            // 2. Pear-shaped wooden Lute / Kobza (Лютня / Кобза)
            {
                var b = new MeshBuilder { TwoSided = true };
                int body = b.Col(new Color(0.68f, 0.44f, 0.20f));
                int dark = b.Col(new Color(0.32f, 0.19f, 0.10f));
                int hole = b.Col(new Color(0.14f, 0.09f, 0.06f));
                int str = b.Col(new Color(0.94f, 0.88f, 0.72f));
                b.Ellipsoid(new Vector3(0f, 0f, 0f), new Vector3(0.18f, 0.24f, 0.10f), 4, 10, body);
                b.Cylinder(new Vector3(0f, 0.02f, 0.09f), 0.055f, 0.055f, 0.02f, 8, hole);
                b.Box(new Vector3(0f, 0.40f, 0.02f), new Vector3(0.065f, 0.42f, 0.045f), dark);
                b.Box(new Vector3(0f, 0.64f, 0.01f), new Vector3(0.09f, 0.10f, 0.05f), body);
                b.Box(new Vector3(0f, 0.22f, 0.06f), new Vector3(0.035f, 0.52f, 0.012f), str);
                _instLute88 = b.Build("InstLute88");
            }
            // 3. Contoured Violin (Скрипка) + separate Bow
            {
                var b = new MeshBuilder { TwoSided = true };
                int varn = b.Col(new Color(0.66f, 0.26f, 0.10f), 0.45f);
                int dark = b.Col(new Color(0.18f, 0.12f, 0.08f));
                b.Ellipsoid(new Vector3(0f, -0.06f, 0f), new Vector3(0.12f, 0.14f, 0.05f), 4, 8, varn);
                b.Ellipsoid(new Vector3(0f, 0.10f, 0f), new Vector3(0.095f, 0.11f, 0.045f), 4, 8, varn);
                b.Box(new Vector3(0f, 0.30f, 0.01f), new Vector3(0.04f, 0.26f, 0.03f), dark);
                _instViolin88 = b.Build("InstViolin88");

                var bw = new MeshBuilder { TwoSided = true };
                int bWood = bw.Col(new Color(0.48f, 0.26f, 0.12f));
                int hair = bw.Col(new Color(0.95f, 0.94f, 0.88f));
                bw.Box(new Vector3(0f, 0.24f, 0f), new Vector3(0.016f, 0.56f, 0.016f), bWood);
                bw.Box(new Vector3(0f, 0.24f, 0.022f), new Vector3(0.010f, 0.52f, 0.010f), hair);
                _instBow88 = bw.Build("InstBow88");
            }
            // Glowing golden 3D music note (♪)
            {
                var nb = new MeshBuilder { TwoSided = true };
                int gold = nb.Col(new Color(1.0f, 0.88f, 0.32f), 0.3f, 2.2f);
                nb.Ellipsoid(new Vector3(-0.04f, 0f, 0f), new Vector3(0.08f, 0.06f, 0.05f), 3, 7, gold);
                nb.Box(new Vector3(0.025f, 0.13f, 0f), new Vector3(0.028f, 0.26f, 0.028f), gold);
                nb.Box(new Vector3(0.09f, 0.23f, 0f), new Vector3(0.12f, 0.055f, 0.028f), gold);
                _noteMesh88 = nb.Build("MusicNote88");
            }
        }

        void UpdateMusicProp88(bool playing, float t)
        {
            if (!playing || _rig == null)
            {
                if (_musicProp88 != null && _musicProp88.activeSelf) _musicProp88.SetActive(false);
                if (_musicBow88 != null && _musicBow88.activeSelf) _musicBow88.SetActive(false);
                if (_musicNoteA88 != null && _musicNoteA88.activeSelf) _musicNoteA88.SetActive(false);
                if (_musicNoteB88 != null && _musicNoteB88.activeSelf) _musicNoteB88.SetActive(false);
                return;
            }
            EnsureInstrumentMeshes88();
            int kind = MusicInstrument88();
            if (_musicProp88 == null || _musicPropKind88 != kind)
            {
                if (_musicProp88 != null) Destroy(_musicProp88);
                if (_musicBow88 != null) Destroy(_musicBow88);
                _musicPropKind88 = kind;
                Transform handR = _rig.Joints[CharacterRig.JHandR];
                Transform handL = _rig.Joints[CharacterRig.JHandL];
                Transform chest = _rig.Joints[CharacterRig.JChest];
                if (kind == 0 && handR != null)
                {
                    _musicProp88 = _instFlute88.Spawn("Flute88", handR, new Vector3(-0.02f, 0.06f, 0.04f), Quaternion.Euler(78f, 0f, -20f), Vector3.one);
                }
                else if (kind == 1 && chest != null)
                {
                    _musicProp88 = _instDrum88.Spawn("Drum88", chest, new Vector3(0f, -0.14f, 0.26f), Quaternion.Euler(25f, 0f, 0f), Vector3.one);
                }
                else if (kind == 2 && chest != null)
                {
                    _musicProp88 = _instLute88.Spawn("Lute88", chest, new Vector3(-0.04f, -0.06f, 0.20f), Quaternion.Euler(10f, 12f, 52f), Vector3.one);
                }
                else if (handL != null)
                {
                    _musicProp88 = _instViolin88.Spawn("Violin88", handL, new Vector3(0.05f, 0.06f, 0.05f), Quaternion.Euler(65f, 20f, -15f), Vector3.one);
                    if (handR != null)
                        _musicBow88 = _instBow88.Spawn("Bow88", handR, new Vector3(0f, 0.02f, 0.04f), Quaternion.Euler(82f, 0f, 80f), Vector3.one);
                }
            }
            if (_musicProp88 != null && !_musicProp88.activeSelf) _musicProp88.SetActive(true);
            if (_musicBow88 != null && !_musicBow88.activeSelf) _musicBow88.SetActive(true);

            // Floating animated golden notes rising above the musician's head!
            if (_musicNoteA88 == null && _visual != null)
            {
                _musicNoteA88 = _noteMesh88.Spawn("NoteA88", _visual, Vector3.up * 2.1f, Quaternion.identity, Vector3.one * 0.85f);
                _musicNoteB88 = _noteMesh88.Spawn("NoteB88", _visual, Vector3.up * 2.3f, Quaternion.identity, Vector3.one * 0.72f);
            }
            if (_musicNoteA88 != null)
            {
                if (!_musicNoteA88.activeSelf) _musicNoteA88.SetActive(true);
                float f1 = Mathf.Repeat(t * 0.55f, 1f);
                _musicNoteA88.transform.localPosition = new Vector3(Mathf.Sin(t * 2.4f) * 0.22f - 0.12f, 1.95f + f1 * 0.75f, 0.05f);
                _musicNoteA88.transform.localRotation = Quaternion.Euler(0f, t * 70f, Mathf.Sin(t * 4f) * 14f);
                float sc1 = Mathf.Sin(f1 * Mathf.PI) * 0.95f;
                _musicNoteA88.transform.localScale = Vector3.one * Mathf.Max(0.01f, sc1);
            }
            if (_musicNoteB88 != null)
            {
                if (!_musicNoteB88.activeSelf) _musicNoteB88.SetActive(true);
                float f2 = Mathf.Repeat(t * 0.55f + 0.5f, 1f);
                _musicNoteB88.transform.localPosition = new Vector3(Mathf.Cos(t * 2.1f) * 0.22f + 0.14f, 1.95f + f2 * 0.75f, -0.05f);
                _musicNoteB88.transform.localRotation = Quaternion.Euler(0f, -t * 60f, Mathf.Cos(t * 3.5f) * 14f);
                float sc2 = Mathf.Sin(f2 * Mathf.PI) * 0.82f;
                _musicNoteB88.transform.localScale = Vector3.one * Mathf.Max(0.01f, sc2);
            }
        }

        /// <summary>Stage 88: 4 distinct musical instrument playing animations synced to rhythm.</summary>
        void PlayMusicPose88(Vector3[] a, float t)
        {
            int kind = MusicInstrument88();
            _key += kind;
            float sway = Mathf.Sin(t * 2.6f);
            float beat = Mathf.Sin(t * 6.5f);
            for (int side = 0; side < 2; side++)
                LegFlat(a, side, -6f - Mathf.Abs(sway) * 4f, 6f, 12f + Mathf.Abs(sway) * 8f);
            _tSway = sway * 0.03f;
            _tMouth = kind == 0 ? 0.18f : 0.28f + 0.15f * Mathf.Abs(beat);

            if (kind == 0) // Flute: both hands raised to mouth, gentle head & torso sway
            {
                Torso(a, 4f, 2f, 2f, -4f + sway * 5f, sway * 8f, sway * 8f);
                Arm(a, 1, -68f + Mathf.Sin(t * 8f) * 4f, 14f, -116f, -34f, -10f);
                Arm(a, 0, -64f + Mathf.Cos(t * 8f) * 4f, 16f, -110f, -26f, 12f);
            }
            else if (kind == 1) // Drum: alternating rhythmic drum beats in front of waist
            {
                float rBeat = Mathf.Max(0f, Mathf.Sin(t * 7.5f));
                float lBeat = Mathf.Max(0f, Mathf.Sin(t * 7.5f + Mathf.PI));
                Torso(a, 8f + (rBeat + lBeat) * 3f, 4f, 2f, 6f, 0f, sway * 5f);
                Arm(a, 1, -48f - rBeat * 22f, 12f, -72f + rBeat * 24f, -22f, 0f);
                Arm(a, 0, -48f - lBeat * 22f, 12f, -72f + lBeat * 24f, -22f, 0f);
            }
            else if (kind == 2) // Lute / Kobza: left hand fretting neck, right hand strumming body
            {
                float strum = Mathf.Sin(t * 9.5f);
                Torso(a, 6f, 2f, 2f, 6f + sway * 4f, -8f, sway * 7f);
                Arm(a, 0, -56f, 18f, -92f + Mathf.Sin(t * 3.5f) * 6f, -16f, 10f);
                Arm(a, 1, -36f + strum * 14f, 12f, -86f + strum * 18f, -38f, 0f);
            }
            else // Violin: left arm holding violin to shoulder, right arm bowing smoothly
            {
                float bow = Mathf.Sin(t * 4.4f);
                Torso(a, 2f, 0f, 4f, 8f, 14f, -10f + sway * 5f);
                Arm(a, 0, -76f, 22f, -106f, -18f, 18f);
                Arm(a, 1, -56f + bow * 24f, 26f + bow * 16f, -68f - bow * 28f, -18f, 0f);
            }
            _tNoLook = true;
        }

        /// <summary>True when any nearby live villager is currently performing PlayMusic (so listeners clap/cheer!).</summary>
        bool IsMusicianNearby88()
        {
            Vector3 me = transform.position;
            for (int i = 0; i < s_all.Count; i++)
            {
                var v = s_all[i];
                if (v == null || v == this || v.Data == null) continue;
                if (v.Data.Action == ActionType.PlayMusic && v.Data.Phase == ActionPhase.Performing)
                {
                    if ((v.transform.position - me).sqrMagnitude < 144f) return true;
                }
            }
            return false;
        }
    }
}
