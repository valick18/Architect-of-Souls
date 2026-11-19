using System.Collections.Generic;
using UnityEngine;
using VillageLife.Graphics;

namespace VillageLife.Animals
{
    /// <summary>The separately animated parts of one animal model and where they are attached (model space:
    /// +Z forward, +Y up, origin on the ground under the body).</summary>
    public sealed class AnimalParts
    {
        public AssetMesh Body, Head, Leg, Tail, Wing;
        public Vector3 HeadPivot, TailPivot;
        public Vector3[] LegPivots;
        public Vector3[] WingPivots;
        public float LegLength;
        public float BodyHeight;     // body centre height
        public bool Bird;
    }

    /// <summary>
    /// Procedural low-poly animals built with MeshBuilder ONCE per kind + coat variant (+ sex for antlers and
    /// horns) and cached: ellipsoid bodies, heads with snouts, ears, horns, antlers or tusks, tails, four legs
    /// (birds: two legs and wings) as separate meshes so the view can animate a walk cycle.
    /// </summary>
    public static class AnimalModels
    {
        static readonly Dictionary<string, AnimalParts> Cache = new Dictionary<string, AnimalParts>();

        // proportions relative to the body length S
        struct Q
        {
            public float Rz, Ry, Rx, Leg, LegR, Head, Snout, Neck;
            public int Ears, Horns, Tail;
            public bool Mane, Wool;
        }

        static Q Prop(AnimalKind k, bool male)
        {
            switch (k)
            {
                case AnimalKind.Rabbit: return new Q { Rz = .32f, Ry = .26f, Rx = .22f, Leg = .16f, LegR = .06f, Head = .19f, Snout = .07f, Neck = .06f, Ears = 2, Tail = 4 };
                case AnimalKind.Deer: return new Q { Rz = .36f, Ry = .17f, Rx = .14f, Leg = .55f, LegR = .035f, Head = .10f, Snout = .12f, Neck = .34f, Ears = 1, Horns = male ? 3 : 0, Tail = 4 };
                case AnimalKind.Boar: return new Q { Rz = .42f, Ry = .22f, Rx = .18f, Leg = .22f, LegR = .06f, Head = .16f, Snout = .18f, Neck = .04f, Ears = 1, Horns = 4, Tail = 0, Mane = true };
                case AnimalKind.Wolf: return new Q { Rz = .38f, Ry = .15f, Rx = .13f, Leg = .38f, LegR = .045f, Head = .12f, Snout = .15f, Neck = .12f, Ears = 1, Tail = 1 };
                case AnimalKind.Bear: return new Q { Rz = .40f, Ry = .25f, Rx = .22f, Leg = .30f, LegR = .09f, Head = .15f, Snout = .10f, Neck = .08f, Ears = 4, Tail = 0 };
                case AnimalKind.Fox: return new Q { Rz = .34f, Ry = .13f, Rx = .11f, Leg = .26f, LegR = .04f, Head = .12f, Snout = .16f, Neck = .08f, Ears = 1, Tail = 5 };
                case AnimalKind.Goat: return new Q { Rz = .36f, Ry = .18f, Rx = .15f, Leg = .40f, LegR = .045f, Head = .12f, Snout = .10f, Neck = .18f, Ears = 3, Horns = 1, Tail = 0 };
                case AnimalKind.Sheep: return new Q { Rz = .38f, Ry = .25f, Rx = .22f, Leg = .28f, LegR = .045f, Head = .12f, Snout = .09f, Neck = .10f, Ears = 3, Horns = male ? 5 : 0, Tail = 0, Wool = true };
                case AnimalKind.Cow: return new Q { Rz = .40f, Ry = .20f, Rx = .18f, Leg = .36f, LegR = .06f, Head = .13f, Snout = .10f, Neck = .10f, Ears = 3, Horns = 2, Tail = 2 };
                case AnimalKind.Horse: return new Q { Rz = .38f, Ry = .17f, Rx = .13f, Leg = .52f, LegR = .045f, Head = .11f, Snout = .17f, Neck = .36f, Ears = 1, Tail = 3, Mane = true };
                default: return new Q { Rz = .36f, Ry = .15f, Rx = .12f, Leg = .32f, LegR = .045f, Head = .13f, Snout = .11f, Neck = .12f, Ears = 1, Tail = 1 }; // dog
            }
        }

        public static AnimalParts Get(AnimalKind kind, int variant, bool male)
        {
            var info = AnimalInfo.Get(kind);
            variant = Mathf.Clamp(variant, 0, info.Coats.Length - 1);
            bool sexMatters = kind == AnimalKind.Deer || kind == AnimalKind.Sheep || kind == AnimalKind.Chicken;
            string key = kind + "_" + variant + (sexMatters && male ? "m" : "f");
            if (Cache.TryGetValue(key, out var p) && p != null && p.Body != null && p.Body.Mesh != null) return p;
            p = info.Bird ? BuildBird(kind, info, variant, male) : BuildQuadruped(kind, info, variant, male);
            Cache[key] = p;
            return p;
        }

        static Color Dark(Color c, float k) => Color.Lerp(c, Color.black, k);
        static Color Light(Color c, float k) => Color.Lerp(c, Color.white, k);

        static AnimalParts BuildQuadruped(AnimalKind kind, AnimalKindInfo info, int variant, bool male)
        {
            var q = Prop(kind, male);
            float S = info.Size;
            Color coat = info.Coats[variant];
            Color belly = kind == AnimalKind.Fox || kind == AnimalKind.Deer || kind == AnimalKind.Goat ? Light(coat, 0.55f) : Light(coat, 0.2f);
            Color dark = Dark(coat, 0.55f);
            Color hoof = new Color(0.16f, 0.13f, 0.11f);
            Color eye = new Color(0.05f, 0.04f, 0.04f);
            Color horn = kind == AnimalKind.Boar ? new Color(0.93f, 0.90f, 0.80f) : new Color(0.62f, 0.55f, 0.45f);
            Color wool = kind == AnimalKind.Sheep ? coat : coat;
            Color face = kind == AnimalKind.Sheep ? (variant == 2 ? new Color(0.92f, 0.90f, 0.86f) : new Color(0.22f, 0.20f, 0.19f)) : coat;
            string name = kind + "_" + variant + (male ? "m" : "f");

            float legLen = q.Leg * S;
            float bodyY = legLen + q.Ry * S * 0.55f;
            Vector3 radii = new Vector3(q.Rx, q.Ry, q.Rz) * S;
            var parts = new AnimalParts { LegLength = legLen, BodyHeight = bodyY };

            // ---- body (+ neck, mane, udder) ----
            var b = new MeshBuilder();
            int cCoat = b.Col(coat), cBelly = b.Col(belly), cDark = b.Col(dark);
            Vector3 bc = new Vector3(0f, bodyY, 0f);
            if (q.Wool)
            {
                int cWool = b.Col(wool), cWool2 = b.Col(Dark(wool, 0.08f));
                b.Blob(bc, radii * 1.08f, 1, 0.12f, 31 + variant, cWool, cWool2, 0.4f);
            }
            else if (kind == AnimalKind.Cow && variant != 2)
            {
                int cSpot = b.Col(variant == 1 ? new Color(0.22f, 0.18f, 0.16f) : new Color(0.93f, 0.91f, 0.87f));
                b.Ellipsoid(bc, radii, 10, 16, cCoat, null, d =>
                    Mathf.Sin(d.x * 7.1f + 1.3f) + Mathf.Sin(d.z * 8.3f + d.y * 4.1f) > 0.9f ? cSpot : d.y < -0.55f ? cBelly : cCoat);
            }
            else
                b.Ellipsoid(bc, radii, 10, 16, cCoat, null, d => d.y < -0.5f ? cBelly : cCoat);
            // shoulders / haunches make the silhouette less egg-like
            b.Ellipsoid(bc + new Vector3(0f, q.Ry * S * 0.15f, q.Rz * S * 0.45f), radii * 0.62f, 8, 12, q.Wool ? b.Col(wool) : cCoat);
            // Stage 22: rump and chest for a natural silhouette (not an egg on sticks)
            b.Ellipsoid(bc + new Vector3(0f, q.Ry * S * 0.1f, -q.Rz * S * 0.5f), new Vector3(radii.x * 0.92f, radii.y * 0.78f, radii.z * 0.5f), 8, 12, q.Wool ? b.Col(wool) : cCoat);
            if (!q.Wool) b.Ellipsoid(bc + new Vector3(0f, -q.Ry * S * 0.15f, q.Rz * S * 0.62f), new Vector3(radii.x * 0.7f, radii.y * 0.7f, radii.z * 0.35f), 7, 10, cBelly);
            Vector3 neckBase = bc + new Vector3(0f, q.Ry * S * 0.35f, q.Rz * S * 0.72f);
            Vector3 neckTip = neckBase + new Vector3(0f, q.Neck * S * 0.85f, q.Neck * S * 0.45f + q.Head * S * 0.2f);
            b.Capsule(neckBase, neckTip, q.Ry * S * 0.55f, q.Head * S * 0.75f, 10, 3, q.Wool ? b.Col(wool) : cCoat);
            if (q.Mane)
            {
                Color maneC = kind == AnimalKind.Horse ? (variant == 2 ? new Color(0.9f, 0.88f, 0.8f) : Dark(coat, 0.6f)) : Dark(coat, 0.35f);
                int cMane = b.Col(maneC);
                Vector3 back = kind == AnimalKind.Boar ? bc + new Vector3(0f, q.Ry * S * 0.9f, -q.Rz * S * 0.2f) : neckBase + new Vector3(0f, q.Ry * S * 0.4f, -q.Ry * S * 0.2f);
                b.Capsule(back, neckTip + new Vector3(0f, q.Head * S * 0.5f, -q.Head * S * 0.3f), S * 0.035f, S * 0.025f, 5, 2, cMane);
            }
            if (kind == AnimalKind.Cow && !male)
                b.Ellipsoid(bc + new Vector3(0f, -q.Ry * S * 0.85f, -q.Rz * S * 0.35f), new Vector3(0.07f, 0.05f, 0.08f) * S, 3, 6, b.Col(new Color(0.92f, 0.70f, 0.68f)));
            parts.Body = b.BuildSmooth("AnimalBody_" + name, 0.0005f, 55f);   // Stage 22: soft, rounded shading
            parts.HeadPivot = neckTip;

            // ---- head ----
            var h = new MeshBuilder();
            int hCoat = h.Col(face), hDark = h.Col(dark), hEye = h.Col(eye, 0.6f), hHorn = h.Col(horn, 0.2f);
            int hMuzzle = h.Col(kind == AnimalKind.Bear || kind == AnimalKind.Fox || kind == AnimalKind.Deer ? Light(face, 0.35f) :
                                kind == AnimalKind.Cow ? new Color(0.85f, 0.65f, 0.62f) : kind == AnimalKind.Boar ? new Color(0.55f, 0.40f, 0.38f) : Dark(face, 0.1f));
            float hr = q.Head * S;
            Vector3 hc = new Vector3(0f, hr * 0.25f, hr * 0.35f);
            h.Ellipsoid(hc, new Vector3(hr * 0.9f, hr * 0.95f, hr * 1.05f), 8, 12, hCoat);
            Vector3 snoutEnd = hc + new Vector3(0f, -hr * 0.3f, hr * 0.7f + q.Snout * S);
            h.Capsule(hc + new Vector3(0f, -hr * 0.15f, hr * 0.4f), snoutEnd, hr * 0.62f, hr * 0.42f, 7, 2, kind == AnimalKind.Wolf || kind == AnimalKind.Dog || kind == AnimalKind.Horse ? hCoat : hMuzzle);
            h.Ellipsoid(snoutEnd + new Vector3(0f, hr * 0.08f, hr * 0.25f), Vector3.one * hr * 0.2f, 2, 6, kind == AnimalKind.Boar ? hMuzzle : hDark);
            // Stage 22: eyes with a white, a dark iris and a catch-light; nostrils; a brow ridge
            int hWhite = h.Col(kind == AnimalKind.Wolf || kind == AnimalKind.Fox ? new Color(0.85f, 0.7f, 0.3f) : new Color(0.9f, 0.86f, 0.8f), 0.6f);
            int hGlint = h.Col(Color.white, 0.9f, 0.4f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 ec = hc + new Vector3(s * hr * 0.6f, hr * 0.25f, hr * 0.55f);
                Vector3 n = new Vector3(s * 0.8f, 0.15f, 0.6f).normalized;
                h.Ellipsoid(ec, Vector3.one * hr * 0.16f, 4, 7, hWhite);
                h.Ellipsoid(ec + n * hr * 0.07f, Vector3.one * hr * 0.11f, 4, 7, hEye);
                h.Octa(ec + n * hr * 0.16f + new Vector3(0f, hr * 0.05f, 0f), hr * 0.03f, hGlint);
                h.Capsule(ec + new Vector3(-s * hr * 0.1f, hr * 0.16f, hr * 0.02f), ec + new Vector3(s * hr * 0.12f, hr * 0.14f, -hr * 0.05f), hr * 0.07f, hr * 0.05f, 4, 1, hCoat);
                h.Ellipsoid(snoutEnd + new Vector3(s * hr * 0.14f, hr * 0.12f, hr * 0.4f), new Vector3(hr * 0.06f, hr * 0.05f, hr * 0.04f), 2, 5, hEye);
            }
            // ears
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 baseP = hc + new Vector3(s * hr * 0.55f, hr * 0.75f, -hr * 0.1f);
                switch (q.Ears)
                {
                    case 1: // pointy
                        h.Capsule(baseP, baseP + new Vector3(s * hr * 0.25f, hr * 0.8f, -hr * 0.1f), hr * 0.25f, hr * 0.04f, 5, 1, hCoat);
                        break;
                    case 2: // long rabbit ears
                        h.Capsule(baseP, baseP + new Vector3(s * hr * 0.3f, hr * 2.1f, -hr * 0.5f), hr * 0.22f, hr * 0.15f, 5, 2, hCoat);
                        break;
                    case 3: // floppy, to the side
                        h.Capsule(baseP + new Vector3(0f, -hr * 0.2f, 0f), baseP + new Vector3(s * hr * 0.95f, -hr * 0.35f, -hr * 0.05f), hr * 0.2f, hr * 0.12f, 5, 1, hCoat);
                        break;
                    case 4: // round
                        h.Ellipsoid(baseP + new Vector3(0f, hr * 0.1f, 0f), new Vector3(hr * 0.3f, hr * 0.3f, hr * 0.15f), 3, 6, hCoat);
                        break;
                }
                switch (q.Horns)
                {
                    case 1: // goat: curved back
                    {
                        Vector3 h0 = hc + new Vector3(s * hr * 0.3f, hr * 0.85f, hr * 0.1f);
                        Vector3 h1 = h0 + new Vector3(s * hr * 0.15f, hr * 0.7f, -hr * 0.5f);
                        h.Capsule(h0, h1, hr * 0.16f, hr * 0.12f, 5, 1, hHorn);
                        h.Capsule(h1, h1 + new Vector3(s * hr * 0.1f, hr * 0.1f, -hr * 0.6f), hr * 0.12f, hr * 0.03f, 5, 1, hHorn);
                        break;
                    }
                    case 2: // cow: sideways and up
                    {
                        Vector3 h0 = hc + new Vector3(s * hr * 0.6f, hr * 0.8f, 0f);
                        Vector3 h1 = h0 + new Vector3(s * hr * 0.8f, hr * 0.15f, 0f);
                        h.Capsule(h0, h1, hr * 0.17f, hr * 0.12f, 5, 1, hHorn);
                        h.Capsule(h1, h1 + new Vector3(s * hr * 0.15f, hr * 0.5f, hr * 0.05f), hr * 0.12f, hr * 0.03f, 5, 1, hHorn);
                        break;
                    }
                    case 3: // antlers
                    {
                        int hAnt = h.Col(new Color(0.70f, 0.60f, 0.45f));
                        Vector3 a0 = hc + new Vector3(s * hr * 0.35f, hr * 0.85f, 0f);
                        Vector3 a1 = a0 + new Vector3(s * hr * 0.7f, hr * 1.6f, -hr * 0.4f);
                        Vector3 a2 = a1 + new Vector3(s * hr * 0.4f, hr * 1.2f, hr * 0.2f);
                        h.Capsule(a0, a1, hr * 0.1f, hr * 0.08f, 4, 1, hAnt);
                        h.Capsule(a1, a2, hr * 0.08f, hr * 0.04f, 4, 1, hAnt);
                        h.Capsule(a1, a1 + new Vector3(s * hr * 0.05f, hr * 0.8f, hr * 0.7f), hr * 0.07f, hr * 0.03f, 4, 1, hAnt);
                        h.Capsule(Vector3.Lerp(a0, a1, 0.45f), Vector3.Lerp(a0, a1, 0.45f) + new Vector3(0f, hr * 0.5f, hr * 0.7f), hr * 0.07f, hr * 0.03f, 4, 1, hAnt);
                        break;
                    }
                    case 4: // boar tusks
                    {
                        Vector3 t0 = snoutEnd + new Vector3(s * hr * 0.35f, -hr * 0.15f, -hr * 0.2f);
                        h.Capsule(t0, t0 + new Vector3(s * hr * 0.15f, hr * 0.45f, hr * 0.1f), hr * 0.09f, hr * 0.02f, 4, 1, hHorn);
                        break;
                    }
                    case 5: // curled ram horns
                    {
                        Vector3 r0 = hc + new Vector3(s * hr * 0.55f, hr * 0.6f, -hr * 0.1f);
                        h.Capsule(r0, r0 + new Vector3(s * hr * 0.45f, hr * 0.1f, -hr * 0.5f), hr * 0.22f, hr * 0.18f, 5, 1, hHorn);
                        h.Capsule(r0 + new Vector3(s * hr * 0.45f, hr * 0.1f, -hr * 0.5f), r0 + new Vector3(s * hr * 0.55f, -hr * 0.55f, -hr * 0.1f), hr * 0.18f, hr * 0.12f, 5, 1, hHorn);
                        h.Capsule(r0 + new Vector3(s * hr * 0.55f, -hr * 0.55f, -hr * 0.1f), r0 + new Vector3(s * hr * 0.4f, -hr * 0.45f, hr * 0.35f), hr * 0.12f, hr * 0.05f, 5, 1, hHorn);
                        break;
                    }
                }
            }
            if (kind == AnimalKind.Goat)
                h.Capsule(snoutEnd + new Vector3(0f, -hr * 0.3f, -hr * 0.45f), snoutEnd + new Vector3(0f, -hr * 1.0f, -hr * 0.6f), hr * 0.15f, hr * 0.03f, 4, 1, h.Col(Dark(face, 0.25f)));
            parts.Head = h.BuildSmooth("AnimalHead_" + name, 0.0005f, 60f);

            // ---- leg (shared by all four) ----
            var l = new MeshBuilder();
            int lCoat = l.Col(kind == AnimalKind.Sheep ? face : kind == AnimalKind.Fox ? Dark(coat, 0.6f) : coat), lHoof = l.Col(hoof);
            float lr = q.LegR * S;
            // Stage 22: a muscled upper leg, a knee, a slim shank; hooves for grazers, round paws for predators and rabbits
            bool paws = kind == AnimalKind.Wolf || kind == AnimalKind.Fox || kind == AnimalKind.Bear || kind == AnimalKind.Dog || kind == AnimalKind.Rabbit;
            l.Capsule(new Vector3(0f, lr * 0.5f, 0f), new Vector3(0f, -legLen * 0.55f, lr * 0.3f), lr * 1.55f, lr, 8, 2, lCoat);
            l.Ellipsoid(new Vector3(0f, -legLen * 0.55f, lr * 0.35f), Vector3.one * lr * 1.1f, 4, 7, lCoat);
            l.Capsule(new Vector3(0f, -legLen * 0.55f, lr * 0.3f), new Vector3(0f, -legLen + lr * 0.9f, 0f), lr * 0.95f, lr * 0.7f, 8, 2, lCoat);
            if (paws)
                l.Ellipsoid(new Vector3(0f, -legLen + lr * 0.55f, lr * 0.45f), new Vector3(lr * 1.3f, lr * 0.75f, lr * 1.6f), 4, 7, kind == AnimalKind.Fox ? l.Col(Dark(coat, 0.7f)) : lCoat);
            else
                l.Cylinder(new Vector3(0f, -legLen, lr * 0.15f), lr * 1.05f, lr * 0.8f, lr * 0.95f, 8, lHoof);
            parts.Leg = l.BuildSmooth("AnimalLeg_" + name, 0.0005f, 50f);
            float lx = q.Rx * S * 0.62f, lz = q.Rz * S * 0.62f;
            parts.LegPivots = new[]
            {
                new Vector3(-lx, legLen, lz), new Vector3(lx, legLen, lz),
                new Vector3(-lx, legLen, -lz), new Vector3(lx, legLen, -lz)
            };

            // ---- tail ----
            var t = new MeshBuilder();
            int tCoat = t.Col(coat), tTip = t.Col(kind == AnimalKind.Fox || kind == AnimalKind.Deer || kind == AnimalKind.Rabbit ? new Color(0.96f, 0.95f, 0.92f) : Dark(coat, 0.5f));
            switch (q.Tail)
            {
                case 1: // wolf / dog
                    t.Capsule(Vector3.zero, new Vector3(0f, -S * 0.12f, -S * 0.34f), S * 0.045f, S * 0.035f, 6, 2, tCoat);
                    break;
                case 5: // fox: big bushy with a white tip
                    t.Ellipsoid(new Vector3(0f, -S * 0.08f, -S * 0.26f), new Vector3(0.08f, 0.08f, 0.24f) * S, 4, 7, tCoat);
                    t.Ellipsoid(new Vector3(0f, -S * 0.14f, -S * 0.48f), new Vector3(0.055f, 0.055f, 0.08f) * S, 3, 6, tTip);
                    break;
                case 2: // cow: thin with tuft
                    t.Capsule(Vector3.zero, new Vector3(0f, -S * 0.32f, -S * 0.06f), S * 0.018f, S * 0.012f, 4, 1, tCoat);
                    t.Ellipsoid(new Vector3(0f, -S * 0.36f, -S * 0.07f), new Vector3(0.03f, 0.06f, 0.03f) * S, 3, 5, tTip);
                    break;
                case 3: // horse hair
                    t.Capsule(Vector3.zero, new Vector3(0f, -S * 0.30f, -S * 0.16f), S * 0.05f, S * 0.025f, 6, 2,
                              t.Col(variant == 2 ? new Color(0.9f, 0.88f, 0.8f) : Dark(coat, 0.6f)));
                    break;
                case 4: // puff
                    t.Ellipsoid(new Vector3(0f, 0f, -S * 0.03f), Vector3.one * S * 0.06f, 3, 6, tTip);
                    break;
                default: // stub
                    t.Capsule(Vector3.zero, new Vector3(0f, -S * 0.06f, -S * 0.08f), S * 0.03f, S * 0.015f, 4, 1, tCoat);
                    break;
            }
            parts.Tail = t.BuildSmooth("AnimalTail_" + name, 0.0005f, 60f);
            parts.TailPivot = bc + new Vector3(0f, q.Ry * S * 0.45f, -q.Rz * S * 0.95f);
            return parts;
        }

        static AnimalParts BuildBird(AnimalKind kind, AnimalKindInfo info, int variant, bool male)
        {
            float S = info.Size;
            bool duck = kind == AnimalKind.Duck;
            Color coat = info.Coats[variant];
            Color beakC = duck ? new Color(0.95f, 0.62f, 0.15f) : new Color(0.95f, 0.78f, 0.25f);
            Color legC = duck ? new Color(0.95f, 0.55f, 0.15f) : new Color(0.92f, 0.72f, 0.30f);
            string name = kind + "_" + variant + (male ? "m" : "f");
            float legLen = (duck ? 0.18f : 0.28f) * S;
            Vector3 radii = duck ? new Vector3(0.24f, 0.20f, 0.36f) * S : new Vector3(0.22f, 0.25f, 0.30f) * S;
            float bodyY = legLen + radii.y * 0.75f;
            var parts = new AnimalParts { Bird = true, LegLength = legLen, BodyHeight = bodyY };

            var b = new MeshBuilder();
            int cCoat = b.Col(coat), cLight = b.Col(Light(coat, 0.3f));
            Vector3 bc = new Vector3(0f, bodyY, 0f);
            b.Ellipsoid(bc, radii, 5, 9, cCoat, null, d => d.y < -0.5f ? cLight : cCoat);
            Vector3 neckTip = bc + new Vector3(0f, radii.y * 1.05f, radii.z * 0.75f);
            b.Capsule(bc + new Vector3(0f, radii.y * 0.4f, radii.z * 0.55f), neckTip, radii.x * 0.55f, radii.x * 0.45f, 6, 1, cCoat);
            // tail feathers
            if (duck) b.Ellipsoid(bc + new Vector3(0f, radii.y * 0.35f, -radii.z * 0.95f), new Vector3(0.10f, 0.05f, 0.10f) * S, 3, 6, cCoat);
            else
            {
                int cTail = b.Col(male ? new Color(0.12f, 0.20f, 0.18f) : Dark(coat, 0.15f), 0.3f);
                b.Ellipsoid(bc + new Vector3(0f, radii.y * 0.9f, -radii.z * 0.85f), new Vector3(0.05f, male ? 0.24f : 0.16f, 0.12f) * S, 3, 6, cTail);
            }
            parts.Body = b.BuildSmooth("BirdBody_" + name, 0.0005f, 60f);
            parts.HeadPivot = neckTip;

            var h = new MeshBuilder();
            Color headC = duck && variant == 0 && male ? new Color(0.10f, 0.42f, 0.22f) : coat;
            int hCoat = h.Col(headC, duck ? 0.35f : 0.05f), hBeak = h.Col(beakC), hEye = h.Col(new Color(0.05f, 0.04f, 0.04f), 0.6f);
            float hr = 0.13f * S;
            Vector3 hc = new Vector3(0f, hr * 0.4f, hr * 0.2f);
            h.Ellipsoid(hc, new Vector3(hr * 0.85f, hr, hr), 4, 7, hCoat);
            if (duck) h.Ellipsoid(hc + new Vector3(0f, -hr * 0.2f, hr * 1.25f), new Vector3(hr * 0.5f, hr * 0.16f, hr * 0.65f), 3, 6, hBeak);
            else h.Capsule(hc + new Vector3(0f, -hr * 0.1f, hr * 0.7f), hc + new Vector3(0f, -hr * 0.3f, hr * 1.4f), hr * 0.28f, hr * 0.04f, 5, 1, hBeak);
            for (int s = -1; s <= 1; s += 2) h.Ellipsoid(hc + new Vector3(s * hr * 0.65f, hr * 0.2f, hr * 0.35f), Vector3.one * hr * 0.15f, 2, 5, hEye);
            if (!duck)
            {
                int hComb = h.Col(new Color(0.85f, 0.12f, 0.12f));
                float combH = male ? 0.55f : 0.3f;
                h.Ellipsoid(hc + new Vector3(0f, hr * (0.9f + combH * 0.4f), hr * 0.1f), new Vector3(hr * 0.12f, hr * combH, hr * 0.5f), 3, 6, hComb);
                h.Ellipsoid(hc + new Vector3(0f, -hr * 0.65f, hr * 0.75f), new Vector3(hr * 0.12f, hr * 0.28f, hr * 0.15f), 2, 5, hComb);
            }
            parts.Head = h.BuildSmooth("BirdHead_" + name, 0.0005f, 60f);

            var l = new MeshBuilder();
            int lc = l.Col(legC);
            l.Capsule(Vector3.zero, new Vector3(0f, -legLen + 0.01f, 0f), S * 0.022f, S * 0.016f, 4, 1, lc);
            l.Box(new Vector3(0f, -legLen + S * 0.01f, S * 0.04f), new Vector3(S * (duck ? 0.12f : 0.08f), S * 0.015f, S * 0.12f), lc);
            parts.Leg = l.Build("BirdLeg_" + name);
            parts.LegPivots = new[] { new Vector3(-radii.x * 0.4f, legLen, 0f), new Vector3(radii.x * 0.4f, legLen, 0f) };

            var w = new MeshBuilder();
            int wc = w.Col(Dark(coat, 0.12f));
            w.Ellipsoid(new Vector3(0f, -radii.y * 0.15f, -radii.z * 0.2f), new Vector3(0.035f, 0.15f, 0.26f) * S, 3, 6, wc);
            parts.Wing = w.Build("BirdWing_" + name);
            parts.WingPivots = new[] { bc + new Vector3(-radii.x * 0.92f, radii.y * 0.25f, 0f), bc + new Vector3(radii.x * 0.92f, radii.y * 0.25f, 0f) };

            var t = new MeshBuilder();
            t.Ellipsoid(Vector3.zero, Vector3.one * S * 0.01f, 2, 4, t.Col(coat));
            parts.Tail = t.Build("BirdTail_" + name);
            parts.TailPivot = bc + new Vector3(0f, radii.y * 0.3f, -radii.z);
            return parts;
        }
    }
}
