using UnityEngine;
using VillageLife.Core;
using VillageLife.Settlements;
using VillageLife.World;
using VillageLife.Villagers;

namespace VillageLife.Graphics
{
    /// <summary>
    /// Visual of a trade caravan: a wooden cart on two wheels with sacks of goods, the sender's banner, and two
    /// porters. Reads the plain Caravan data the SettlementManager ticks (no simulation here) and interpolates
    /// between simulation ticks. No colliders: it never blocks picking or ground raycasts.
    /// </summary>
    public sealed class CaravanView : MonoBehaviour
    {
        static AssetMesh _cartMesh, _porterMesh, _draftHorseMesh67;

        Caravan _data;
        Planet _planet;
        SimulationClock _clock;
        Transform _model, _front, _rear, _draftHorse67;
        GameObject _cart34, _boat34, _banner74;   // Stage 34 + 74: cart, boat, and cart banner (hidden when cart is hidden!)
        readonly System.Collections.Generic.List<GameObject> _baskets34 = new System.Collections.Generic.List<GameObject>();
        int _mode34 = -1;
        float _walkPhase;

        public Caravan Data => _data;

        public void Init(Caravan data, Planet planet, SimulationClock clock)
        {
            _data = data;
            _planet = planet;
            _clock = clock;
            _model = new GameObject("Model").transform;
            _model.SetParent(transform, false);
            _cart34 = CartMesh().Spawn("Cart", _model);
            // Stage 68: hitch the REAL sculpted AnimalModels Horse in front of the shafts!
            if (data.HorseDrawn67)
            {
                var hRoot = new GameObject("DraftHorse68").transform;
                hRoot.SetParent(_model, false);
                hRoot.localPosition = new Vector3(0f, 0f, 1.85f);
                var parts = VillageLife.Animals.AnimalModels.Get(VillageLife.Animals.AnimalKind.Horse, 0, true);
                parts.Body.Spawn("Body", hRoot);
                if (parts.Head != null) parts.Head.Spawn("Head", hRoot, parts.HeadPivot, Quaternion.identity, Vector3.one);
                if (parts.Tail != null) parts.Tail.Spawn("Tail", hRoot, parts.TailPivot, Quaternion.identity, Vector3.one);
                for (int li = 0; li < parts.LegPivots.Length; li++)
                    ((li >= 2 && parts.BackLeg != null) ? parts.BackLeg : parts.Leg).Spawn("Leg" + li, hRoot, parts.LegPivots[li], Quaternion.identity, Vector3.one);
                _draftHorse67 = hRoot;
                _front = Person30(0, new Vector3(0f, 0.90f, 1.82f)); // Stage 70 + 74: seated rider cleanly on horseback
            }
            else
            {
                // Stage 30: the people of the village who really travel with this caravan, in their own look and clothes
                _front = Person30(0, new Vector3(0f, 0f, 1.55f));
            }
            // Stage 81: horse-drawn cart caravan has only the mounted driver — no extra foot walker beside the wagon!
            _rear = data.HorseDrawn67 ? null : Person30(1, new Vector3(0.75f, 0f, -0.9f));
            if (_front == null) _front = PorterMesh().Spawn("Porter", _model, new Vector3(0f, 0f, 1.55f), Quaternion.identity, Vector3.one).transform;   // data from before Stage 30
            if (_rear == null) { _rear = new GameObject("NoSecondPorter").transform; _rear.SetParent(_model, false); }
            _banner74 = PrimitiveFactory.Create("Banner", PrimitiveType.Cube, _model, new Vector3(0f, 1.95f, -0.86f),
                                    new Vector3(0.03f, 0.3f, 0.44f), MaterialFactory.Get(data.Banner));
            _boat34 = AssetLibrary.Boat34().Spawn("Boat", transform);   // Stage 34 + 82 (report 112557): clearly visible sailing trade boat with mast, white sail & banner!
            _boat34.transform.localScale = Vector3.one * 1.35f;
            PrimitiveFactory.Create("BoatMast82", PrimitiveType.Cylinder, _boat34.transform, new Vector3(0f, 1.05f, 0.05f),
                                    new Vector3(0.08f, 1.0f, 0.08f), MaterialFactory.Get(new Color(0.38f, 0.24f, 0.12f)));
            PrimitiveFactory.Create("BoatSail82", PrimitiveType.Cube, _boat34.transform, new Vector3(0f, 1.25f, 0.16f),
                                    new Vector3(1.15f, 1.05f, 0.05f), MaterialFactory.Get(new Color(0.95f, 0.92f, 0.84f)));
            PrimitiveFactory.Create("BoatBanner74", PrimitiveType.Cube, _boat34.transform, new Vector3(0f, 2.02f, -0.18f),
                                    new Vector3(0.04f, 0.30f, 0.48f), MaterialFactory.Get(data.Banner));
            _boat34.SetActive(false);
            foreach (var porter in new[] { _front, _rear })
                if (porter != null)
                {
                    var bk = AssetLibrary.FoodBasket().Spawn("Basket34", porter, new Vector3(0.3f, 0.8f, 0.15f), Quaternion.identity, Vector3.one * 0.35f, false);
                    bk.SetActive(false);
                    _baskets34.Add(bk);
                }
            Place(1f, true);
        }

        /// <summary>Stage 34: 0 the cart on land, 1 the boat on water, 2 the people with baskets (a boat leg, on land).</summary>
        void ApplyMode34(int mode)
        {
            if (_model != null) _model.gameObject.SetActive(mode != 1);
            if (_boat34 != null) _boat34.SetActive(mode == 1);
            if (_cart34 != null) _cart34.SetActive(mode == 0);
            if (_banner74 != null) _banner74.SetActive(mode == 0);
            if (_draftHorse67 != null) _draftHorse67.gameObject.SetActive(mode == 0);
            if (_front != null && _data != null && _data.HorseDrawn67)
                _front.localPosition = mode == 0 ? new Vector3(0f, 0.90f, 1.82f) : new Vector3(0f, 0f, 0.85f);
            foreach (var bk in _baskets34) if (bk != null) bk.SetActive(mode == 2);
            foreach (var cg in _cargo) if (cg != null) cg.SetActive(mode == 0);
        }

        // Stage 21: cargo props on the cart bed, shown as they are loaded / unloaded
        readonly System.Collections.Generic.List<GameObject> _cargo = new System.Collections.Generic.List<GameObject>();
        int _cargoKind = -2, _shownCargo = -1;
        static readonly Vector3[] CargoSlots =
        {
            new Vector3(-0.22f, 0.78f, 0.45f), new Vector3(0.22f, 0.78f, 0.45f), new Vector3(-0.22f, 0.78f, 0f),
            new Vector3(0.22f, 0.78f, 0f), new Vector3(-0.22f, 0.78f, -0.45f), new Vector3(0.22f, 0.78f, -0.45f)
        };

        void Update()
        {
            if (_data == null || _planet == null) return;
            Place(_clock != null ? _clock.State.TickAlpha : 1f, false);
            UpdateCargo();
        }

        void UpdateCargo()
        {
            var goods = _data.Goods;
            int kind = -1;
            float best = 0.5f;
            for (int i = 0; i < Economy.FoodInfo.Count; i++) { float q = goods.GetFood((Economy.FoodKind)i); if (q > best) { best = q; kind = i; } }
            bool wood = kind < 0 && goods.Wood >= 0.5f;
            if (kind != _cargoKind)
            {
                foreach (var g in _cargo) if (g != null) Destroy(g);
                _cargo.Clear();
                _cargoKind = kind;
                _shownCargo = -1;
                var mesh = kind >= 0 ? AssetLibrary.FoodProp((Economy.FoodKind)kind) : wood ? AssetLibrary.LogPiece() : null;
                if (mesh != null)
                    for (int i = 0; i < CargoSlots.Length; i++)
                        _cargo.Add(mesh.Spawn("Cargo", _model, CargoSlots[i], Quaternion.Euler(0f, i * 31f, 0f), Vector3.one * 0.75f, false));
            }
            float t = _data.LoadMinutes > 0f ? 1f - _data.LoadMinutes / Caravan.LoadTime : 1f;
            // at home: load 0 -> 6; at the partner (return leg): unload the goods, then load the payment
            float full = !_data.Returning ? t : Mathf.Abs(1f - 2f * t);
            bool hasGoods = kind >= 0 || wood || goods.Money >= 1f;
            int n = hasGoods ? Mathf.RoundToInt(full * _cargo.Count) : 0;
            if (n != _shownCargo)
            {
                _shownCargo = n;
                for (int i = 0; i < _cargo.Count; i++) if (_cargo[i] != null) _cargo[i].SetActive(i < n);
            }
            bool paused = _clock != null && (_clock.State.IsPaused || _clock.EffectiveSpeed <= 0.001f);
            if (!paused && _data.LoadMinutes > 0f && _front != null)   // the porters bend to lift the goods
            {
                float bend = Mathf.Max(0f, Mathf.Sin(Time.time * 3f)) * 28f;
                if (!_data.HorseDrawn67 || _mode34 != 0) _front.localRotation = Quaternion.Euler(bend, 0f, 0f);
                _rear.localRotation = Quaternion.Euler(bend, 0f, 0f);
            }
        }

        void Place(float alpha, bool snap)
        {
            Vector3 dir = Vector3.Slerp(_data.PreviousPosition, _data.Position, alpha);
            if (dir.sqrMagnitude < 1e-6f) dir = _data.Position;
            dir.Normalize();
            _planet.TryGetGround(dir, out var ground, out _);
            var pd34 = _planet.Data;
            bool water34 = pd34.IsWaterRaw(dir) && !Walkways.Covers(dir, pd34.Radius);
            if (water34) ground = _planet.Center + dir * (pd34.Radius + Mathf.Max(0f, pd34.WaterLevelAt(dir)) + 0.42f);   // Stage 34 + 74 + 82: clearly afloat above waves!
            int mode34 = water34 ? 1 : _data.ByBoat34 ? 2 : 0;
            if (mode34 != _mode34) { _mode34 = mode34; ApplyMode34(mode34); }
            Vector3 forward = SphericalMath.ProjectTangent((_data.Heading33.sqrMagnitude > 0.5f ? _data.Heading33 : _data.End) - dir, dir, transform.forward);
            var rot = Quaternion.LookRotation(forward, dir);
            bool paused = _clock != null && (_clock.State.IsPaused || _clock.EffectiveSpeed <= 0.001f);
            if (snap) transform.SetPositionAndRotation(ground, rot);
            else if (!paused) transform.SetPositionAndRotation(ground, Quaternion.Slerp(transform.rotation, rot, Mathf.Clamp01(Time.deltaTime * 6f)));

            bool moving = !paused && (_data.Position - _data.PreviousPosition).sqrMagnitude > 1e-12f;
            if (moving) _walkPhase += Time.deltaTime * 7f;
            float bob = moving ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.04f : 0f;
            _model.localPosition = new Vector3(0f, bob, 0f);
            float sway = moving ? Mathf.Sin(_walkPhase) * 4f : 0f;
            if (_data.HorseDrawn67 && _mode34 == 0) _front.localRotation = Quaternion.Euler(0f, 0f, sway * 0.35f);
            else _front.localRotation = Quaternion.Euler(0f, 0f, sway);
            _rear.localRotation = Quaternion.Euler(0f, 0f, -sway);
            if (_draftHorse67 != null)
                _draftHorse67.localPosition = new Vector3(0f, moving ? Mathf.Abs(Mathf.Sin(_walkPhase * 1.25f)) * 0.08f : 0f, 1.85f);
            Walk30(moving);
        }

        // ---------- Stage 30: the caravan's people ----------

        readonly System.Collections.Generic.List<CharacterRig> _rigs30 = new System.Collections.Generic.List<CharacterRig>();
        readonly System.Collections.Generic.List<Quaternion[]> _rest30 = new System.Collections.Generic.List<Quaternion[]>();
        static readonly int[] Swing30 =
        {
            CharacterRig.JUpperLegL, CharacterRig.JUpperLegR, CharacterRig.JUpperArmL, CharacterRig.JUpperArmR,
            CharacterRig.JLowerLegL, CharacterRig.JLowerLegR
        };

        /// <summary>The model of the index-th villager who goes with the caravan (null: nobody).</summary>
        Transform Person30(int index, Vector3 local)
        {
            if (_data.Escorts30 == null || index >= _data.Escorts30.Count) return null;
            var sm = GameRoot.Instance != null ? GameRoot.Instance.SettlementSystem : null;
            var v = sm != null ? sm.GetVillager(_data.Escorts30[index]) : null;
            if (v == null || !v.Alive) return null;
            var holder = new GameObject("Escort_" + v.Id).transform;
            holder.SetParent(_model, false);
            holder.localPosition = local;
            holder.localRotation = Quaternion.identity;
            var sp = SpeciesRegistry.Get(v.SpeciesId);
            CharacterRig rig;
            try { rig = CharacterBuilder.Build(holder, v, sp.StageOf(v.AgeYears), sp); }
            catch (System.Exception e) { Debug.LogException(e); Destroy(holder.gameObject); return null; }
            if (rig == null) return holder;
            var rest = new Quaternion[Swing30.Length];
            for (int j = 0; j < Swing30.Length; j++) rest[j] = rig.Joints[Swing30[j]] != null ? rig.Joints[Swing30[j]].localRotation : Quaternion.identity;
            _rigs30.Add(rig);
            _rest30.Add(rest);
            return holder;
        }

        void Walk30(bool moving)
        {
            float s = moving ? Mathf.Sin(_walkPhase) : 0f;
            for (int r = 0; r < _rigs30.Count; r++)
            {
                var rig = _rigs30[r];
                var rest = _rest30[r];
                if (rig == null) continue;
                // Stage 74 (report 171328): caravan horse rider SITS astride the saddle (never walks on horseback!)
                if (_data != null && _data.HorseDrawn67 && r == 0 && _mode34 == 0)
                {
                    if (rig.Joints[CharacterRig.JUpperLegL] != null) rig.Joints[CharacterRig.JUpperLegL].localRotation = rest[0] * Quaternion.Euler(-66f, 0f, -24f);
                    if (rig.Joints[CharacterRig.JUpperLegR] != null) rig.Joints[CharacterRig.JUpperLegR].localRotation = rest[1] * Quaternion.Euler(-66f, 0f, 24f);
                    if (rig.Joints[CharacterRig.JUpperArmL] != null) rig.Joints[CharacterRig.JUpperArmL].localRotation = rest[2] * Quaternion.Euler(-44f, 0f, 8f);
                    if (rig.Joints[CharacterRig.JUpperArmR] != null) rig.Joints[CharacterRig.JUpperArmR].localRotation = rest[3] * Quaternion.Euler(-44f, 0f, -8f);
                    if (rig.Joints[CharacterRig.JLowerLegL] != null) rig.Joints[CharacterRig.JLowerLegL].localRotation = rest[4] * Quaternion.Euler(62f, 0f, 0f);
                    if (rig.Joints[CharacterRig.JLowerLegR] != null) rig.Joints[CharacterRig.JLowerLegR].localRotation = rest[5] * Quaternion.Euler(62f, 0f, 0f);
                    continue;
                }
                float ph = r == 0 ? s : -s;
                for (int j = 0; j < Swing30.Length; j++)
                {
                    var jt = rig.Joints[Swing30[j]];
                    if (jt == null) continue;
                    float a = j == 0 ? 28f * ph : j == 1 ? -28f * ph : j == 2 ? -22f * ph : j == 3 ? 22f * ph : j == 4 ? Mathf.Max(0f, -ph) * 30f : Mathf.Max(0f, ph) * 30f;
                    jt.localRotation = rest[j] * Quaternion.Euler(a, 0f, 0f);
                }
            }
        }

        void OnDestroy()
        {
            foreach (var r in _rigs30) if (r != null) r.DestroyMeshes();
        }

        // ---------- models (built once, shared) ----------

        static AssetMesh CartMesh()
        {
            if (_cartMesh != null && _cartMesh.Mesh != null) return _cartMesh;
            var b = new MeshBuilder();
            int wood = b.Col(new Color(0.55f, 0.38f, 0.22f));
            int plank = b.Col(new Color(0.66f, 0.48f, 0.29f));
            int dark = b.Col(AssetLibrary.BarkDark);
            int sack = b.Col(new Color(0.83f, 0.74f, 0.55f));
            int sackDark = b.Col(new Color(0.72f, 0.62f, 0.44f));

            // Box body: floor, two sides, front and back boards.
            b.Box(new Vector3(0f, 0.72f, 0f), new Vector3(1.0f, 0.12f, 1.5f), wood, plank);
            b.Box(new Vector3(0.47f, 0.95f, 0f), new Vector3(0.07f, 0.36f, 1.5f), wood, plank);
            b.Box(new Vector3(-0.47f, 0.95f, 0f), new Vector3(0.07f, 0.36f, 1.5f), wood, plank);
            b.Box(new Vector3(0f, 0.95f, 0.72f), new Vector3(1.0f, 0.36f, 0.07f), wood, plank);
            b.Box(new Vector3(0f, 0.95f, -0.72f), new Vector3(1.0f, 0.36f, 0.07f), wood, plank);

            // Stage 21: the goods are separate props (what the caravan really carries), loaded one by one

            // Two wheels on an axle (cylinders turned onto the X axis).
            for (int side = -1; side <= 1; side += 2)
            {
                b.SetTRS(new Vector3(0.6f * side, 0.42f, 0f), Quaternion.Euler(0f, 0f, 90f), Vector3.one);
                b.Cylinder(new Vector3(0f, -0.06f, 0f), 0.42f, 0.42f, 0.12f, 9, dark, wood);
                b.Cylinder(new Vector3(0f, -0.1f, 0f), 0.09f, 0.09f, 0.2f, 6, wood);
                b.ResetTransform();
            }
            b.Beam(new Vector3(-0.62f, 0.42f, 0f), new Vector3(0.62f, 0.42f, 0f), 0.05f, 5, dark);

            // Shafts the front porter holds, and the banner pole.
            b.Beam(new Vector3(0.3f, 0.72f, 0.7f), new Vector3(0.3f, 0.84f, 1.75f), 0.04f, 5, wood);
            b.Beam(new Vector3(-0.3f, 0.72f, 0.7f), new Vector3(-0.3f, 0.84f, 1.75f), 0.04f, 5, wood);
            b.Beam(new Vector3(0f, 0.8f, -0.62f), new Vector3(0f, 2.15f, -0.62f), 0.03f, 5, dark);
            _cartMesh = b.Build("Caravan_Cart");
            return _cartMesh;
        }

        static AssetMesh PorterMesh()
        {
            if (_porterMesh != null && _porterMesh.Mesh != null) return _porterMesh;
            var b = new MeshBuilder();
            int skin = b.Col(new Color(0.87f, 0.68f, 0.52f));
            int tunic = b.Col(new Color(0.47f, 0.37f, 0.25f));
            int pants = b.Col(new Color(0.30f, 0.26f, 0.22f));
            int hair = b.Col(new Color(0.25f, 0.17f, 0.10f));
            b.Cylinder(new Vector3(-0.1f, 0f, 0f), 0.075f, 0.09f, 0.72f, 6, pants);
            b.Cylinder(new Vector3(0.1f, 0f, 0f), 0.075f, 0.09f, 0.72f, 6, pants);
            b.Cylinder(new Vector3(0f, 0.7f, 0f), 0.22f, 0.25f, 0.66f, 8, tunic);
            b.Cylinder(new Vector3(0f, 1.34f, 0f), 0.07f, 0.065f, 0.12f, 6, skin);
            b.Blob(new Vector3(0f, 1.6f, 0f), new Vector3(0.17f, 0.19f, 0.17f), 1, 0.02f, 5, skin);
            b.Blob(new Vector3(0f, 1.7f, -0.03f), new Vector3(0.18f, 0.1f, 0.18f), 1, 0.05f, 6, hair);
            b.Beam(new Vector3(0.26f, 1.25f, 0f), new Vector3(0.3f, 0.86f, -0.04f), 0.06f, 5, tunic);
            b.Beam(new Vector3(-0.26f, 1.25f, 0f), new Vector3(-0.3f, 0.86f, -0.04f), 0.06f, 5, tunic);
            b.Octa(new Vector3(0.3f, 0.82f, -0.05f), 0.07f, skin);
            b.Octa(new Vector3(-0.3f, 0.82f, -0.05f), 0.07f, skin);
            _porterMesh = b.Build("Caravan_Porter");
            return _porterMesh;
        }

        static AssetMesh DraftHorseMesh67()
        {
            if (_draftHorseMesh67 != null && _draftHorseMesh67.Mesh != null) return _draftHorseMesh67;
            var b = new MeshBuilder();
            int coat = b.Col(new Color(0.52f, 0.32f, 0.16f), 0.12f);
            int mane = b.Col(new Color(0.18f, 0.11f, 0.06f), 0.08f);
            int harness = b.Col(new Color(0.24f, 0.14f, 0.08f), 0.25f);
            int brass = b.Col(new Color(0.86f, 0.68f, 0.22f), 0.58f);
            int hoof = b.Col(new Color(0.12f, 0.11f, 0.10f), 0.2f);
            b.Ellipsoid(new Vector3(0f, 0.94f, 0f), new Vector3(0.32f, 0.33f, 0.72f), 4, 8, coat);
            // Leather collar & harness straps connecting back to cart shafts
            b.Cylinder(new Vector3(0f, 0.94f, 0.40f), 0.34f, 0.32f, 0.12f, 8, harness);
            b.Beam(new Vector3(-0.30f, 0.88f, 0.35f), new Vector3(-0.30f, 0.82f, -0.55f), 0.035f, 4, harness);
            b.Beam(new Vector3(0.30f, 0.88f, 0.35f), new Vector3(0.30f, 0.82f, -0.55f), 0.035f, 4, harness);
            b.Octa(new Vector3(0f, 1.24f, 0.42f), 0.06f, brass);
            b.Capsule(new Vector3(0f, 1.04f, 0.50f), new Vector3(0f, 1.50f, 0.74f), 0.17f, 0.13f, 7, 1, coat);
            b.Box(new Vector3(0f, 1.54f, 0.90f), new Vector3(0.19f, 0.21f, 0.42f), coat);
            b.Box(new Vector3(0f, 1.34f, 0.58f), new Vector3(0.08f, 0.45f, 0.10f), mane);
            b.Beam(new Vector3(0f, 0.98f, -0.68f), new Vector3(0f, 0.42f, -0.84f), 0.07f, 5, mane);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                b.Beam(new Vector3(sx * 0.19f, 0.80f, 0.46f), new Vector3(sx * 0.19f, 0.06f, 0.50f), 0.07f, 5, coat);
                b.Beam(new Vector3(sx * 0.19f, 0.80f, -0.46f), new Vector3(sx * 0.19f, 0.06f, -0.50f), 0.072f, 5, coat);
                b.Cylinder(new Vector3(sx * 0.19f, 0f, 0.50f), 0.075f, 0.07f, 0.08f, 5, hoof);
                b.Cylinder(new Vector3(sx * 0.19f, 0f, -0.50f), 0.075f, 0.07f, 0.08f, 5, hoof);
            }
            _draftHorseMesh67 = b.BuildSmooth("Caravan_DraftHorse67", 0.01f, 75f);
            return _draftHorseMesh67;
        }
    }
}
