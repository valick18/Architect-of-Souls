using System.Collections.Generic;
using UnityEngine;
using VillageLife.Graphics;

namespace VillageLife.Animals
{
    /// <summary>The separately animated parts of one animal model and where they are attached (model space:
    /// +Z forward, +Y up, origin on the ground under the body).</summary>
    public sealed class AnimalParts
    {
        public AssetMesh Body, Head, Leg, BackLeg, Tail, Wing;
        public Vector3 HeadPivot, TailPivot;
        public Vector3[] LegPivots;
        public Vector3[] WingPivots;
        public float LegLength;
        public float BodyHeight;     // body centre height
        public bool Bird;
    }

    /// <summary>
    /// Procedural stylized low-poly animals built with MeshBuilder ONCE per kind + coat variant (+ sex) and cached:
    /// anatomical torsos (chest, waist taper, shoulders, haunches, species details like manes, wool clusters, dewlap,
    /// shoulder humps), sculpted heads (cheeks, jaws, species muzzles, inner ears, expressive eyes, multi-tine antlers
    /// and curved horns), separate front and hind legs (with hock joints, paws/claws or hooves), rich tails, and
    /// detailed chickens/roosters and ducks/drakes.
    /// </summary>
    public static class AnimalModels
    {
        static readonly Dictionary<string, AnimalParts> Cache = new Dictionary<string, AnimalParts>();

        // proportions relative to the body length S
        struct Q
        {
            public float Rz, Ry, Rx, Leg, LegR, Head, Snout, Neck;
            public int Ears, Horns, Tail;
            public bool Mane, Wool, Predator;
        }

        static Q Prop(AnimalKind k, bool male)
        {
            switch (k)
            {
                case AnimalKind.Rabbit: return new Q { Rz = .30f, Ry = .23f, Rx = .20f, Leg = .16f, LegR = .052f, Head = .18f, Snout = .065f, Neck = .05f, Ears = 2, Tail = 4 };
                case AnimalKind.Deer:   return new Q { Rz = .36f, Ry = .165f, Rx = .13f, Leg = .56f, LegR = .032f, Head = .10f, Snout = .125f, Neck = .36f, Ears = 1, Horns = male ? 3 : 0, Tail = 4 };
                case AnimalKind.Boar:   return new Q { Rz = .40f, Ry = .22f, Rx = .18f, Leg = .23f, LegR = .056f, Head = .155f, Snout = .17f, Neck = .04f, Ears = 1, Horns = 4, Tail = 6, Mane = true };
                case AnimalKind.Wolf:   return new Q { Rz = .38f, Ry = .15f, Rx = .125f, Leg = .40f, LegR = .042f, Head = .12f, Snout = .155f, Neck = .14f, Ears = 1, Tail = 1, Predator = true };
                case AnimalKind.Bear:   return new Q { Rz = .40f, Ry = .25f, Rx = .22f, Leg = .32f, LegR = .085f, Head = .15f, Snout = .11f, Neck = .09f, Ears = 4, Tail = 0, Predator = true };
                case AnimalKind.Fox:    return new Q { Rz = .34f, Ry = .125f, Rx = .105f, Leg = .28f, LegR = .036f, Head = .115f, Snout = .165f, Neck = .10f, Ears = 1, Tail = 5, Predator = true };
                case AnimalKind.Goat:   return new Q { Rz = .35f, Ry = .17f, Rx = .14f, Leg = .40f, LegR = .040f, Head = .115f, Snout = .105f, Neck = .20f, Ears = 3, Horns = 1, Tail = 7 };
                case AnimalKind.Sheep:  return new Q { Rz = .37f, Ry = .24f, Rx = .21f, Leg = .29f, LegR = .042f, Head = .115f, Snout = .085f, Neck = .10f, Ears = 3, Horns = male ? 5 : 0, Tail = 0, Wool = true };
                case AnimalKind.Cow:    return new Q { Rz = .44f, Ry = .205f, Rx = .175f, Leg = .42f, LegR = .044f, Head = .12f, Snout = .125f, Neck = .16f, Ears = 3, Horns = 2, Tail = 2 };
                case AnimalKind.Horse:  return new Q { Rz = .39f, Ry = .17f, Rx = .13f, Leg = .54f, LegR = .042f, Head = .11f, Snout = .185f, Neck = .38f, Ears = 1, Tail = 3, Mane = true };
                default:                return new Q { Rz = .35f, Ry = .145f, Rx = .115f, Leg = .34f, LegR = .042f, Head = .125f, Snout = .115f, Neck = .13f, Ears = 1, Tail = 8, Predator = true }; // dog
            }
        }

        public static AnimalParts Get(AnimalKind kind, int variant, bool male)
        {
            var info = AnimalInfo.Get(kind);
            variant = Mathf.Clamp(variant, 0, info.Coats.Length - 1);
            bool sexMatters = kind == AnimalKind.Deer || kind == AnimalKind.Sheep || kind == AnimalKind.Chicken ||
                              kind == AnimalKind.Duck || kind == AnimalKind.Cow;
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
            Color belly = kind == AnimalKind.Fox ? new Color(0.96f, 0.94f, 0.90f)
                        : kind == AnimalKind.Deer || kind == AnimalKind.Rabbit ? Light(coat, 0.62f)
                        : kind == AnimalKind.Wolf || kind == AnimalKind.Goat ? Light(coat, 0.45f)
                        : Light(coat, 0.22f);
            Color dark = Dark(coat, 0.55f);
            Color backTone = kind == AnimalKind.Wolf ? Dark(coat, 0.35f)
                           : kind == AnimalKind.Deer ? Dark(coat, 0.14f)
                           : Dark(coat, 0.12f);
            Color hoof = new Color(0.14f, 0.12f, 0.10f);
            Color eye = new Color(0.04f, 0.03f, 0.03f);
            Color horn = kind == AnimalKind.Boar ? new Color(0.95f, 0.92f, 0.82f)
                       : kind == AnimalKind.Deer ? new Color(0.72f, 0.62f, 0.46f)
                       : new Color(0.64f, 0.56f, 0.44f);
            Color hornTip = Dark(horn, 0.55f);
            Color face = kind == AnimalKind.Sheep ? (variant == 2 ? new Color(0.90f, 0.88f, 0.84f) : new Color(0.22f, 0.20f, 0.19f)) : coat;
            Color innerEar = kind == AnimalKind.Rabbit || kind == AnimalKind.Boar || kind == AnimalKind.Cow || kind == AnimalKind.Sheep
                           ? new Color(0.82f, 0.56f, 0.56f)
                           : Light(face, 0.45f);
            string name = kind + "_" + variant + (male ? "m" : "f");

            float legLen = q.Leg * S;
            float bodyY = legLen + q.Ry * S * 0.54f;
            Vector3 radii = new Vector3(q.Rx, q.Ry, q.Rz) * S;
            var parts = new AnimalParts { LegLength = legLen, BodyHeight = bodyY };

            // ================================================================
            // 1. BODY (anatomical ribcage, waist, shoulders, rump, neck, details)
            // ================================================================
            var b = new MeshBuilder();
            int cCoat = b.Col(coat), cBelly = b.Col(belly), cDark = b.Col(dark), cBack = b.Col(backTone);
            Vector3 bc = new Vector3(0f, bodyY, 0f);

            if (q.Wool)
            {
                // Fluffy multi-cluster wool coat for sheep
                int cWool = b.Col(coat), cWool2 = b.Col(Dark(coat, 0.08f)), cWoolHi = b.Col(Light(coat, 0.08f));
                b.Blob(bc, radii * 1.05f, 1, 0.11f, 31 + variant, cWool, cWool2, 0.4f);
                // Layered wool puffs around shoulders, flanks and rump
                b.Blob(bc + new Vector3(0f, radii.y * 0.22f, radii.z * 0.48f), radii * 0.66f, 1, 0.13f, 41 + variant, cWoolHi, cWool, 0.5f);
                b.Blob(bc + new Vector3(0f, radii.y * 0.18f, -radii.z * 0.48f), radii * 0.68f, 1, 0.13f, 53 + variant, cWool, cWool2, 0.5f);
                for (int s = -1; s <= 1; s += 2)
                {
                    b.Blob(bc + new Vector3(s * radii.x * 0.55f, radii.y * 0.05f, radii.z * 0.12f), new Vector3(radii.x * 0.55f, radii.y * 0.65f, radii.z * 0.48f), 1, 0.12f, 67 + s + variant, cWool, cWool2, 0.45f);
                    b.Blob(bc + new Vector3(s * radii.x * 0.50f, -radii.y * 0.05f, -radii.z * 0.22f), new Vector3(radii.x * 0.52f, radii.y * 0.60f, radii.z * 0.42f), 1, 0.12f, 79 + s + variant, cWool, cWool2, 0.45f);
                }
            }
            else
            {
                bool athletic = kind == AnimalKind.Wolf || kind == AnimalKind.Fox || kind == AnimalKind.Deer || kind == AnimalKind.Horse || kind == AnimalKind.Dog;
                // Main torso with species coat markings
                if (kind == AnimalKind.Cow && variant != 2)
                {
                    int cSpot = b.Col(variant == 1 ? new Color(0.16f, 0.14f, 0.13f) : new Color(0.96f, 0.94f, 0.90f));
                    b.Ellipsoid(bc, radii, 14, 22, cCoat, null, d =>
                        Mathf.Sin(d.x * 4.2f + 0.8f) + Mathf.Cos(d.z * 4.8f - d.y * 2.5f) > 0.55f ? cSpot : d.y < -0.58f ? cBelly : cCoat);
                }
                else if (kind == AnimalKind.Wolf)
                {
                    b.Ellipsoid(bc, new Vector3(radii.x * 0.92f, radii.y * 0.88f, radii.z), 10, 16, cCoat, null, d =>
                        d.y > 0.42f ? cBack : d.y < -0.35f ? cBelly : cCoat);
                }
                else if (kind == AnimalKind.Deer && variant == 1)
                {
                    int cFawn = b.Col(Light(coat, 0.55f));
                    b.Ellipsoid(bc, new Vector3(radii.x * 0.92f, radii.y * 0.9f, radii.z), 10, 16, cCoat, null, d =>
                        d.y > 0.15f && d.y < 0.7f && Mathf.Sin(d.z * 26f) * Mathf.Cos(d.x * 18f) > 0.65f ? cFawn : d.y < -0.45f ? cBelly : cCoat);
                }
                else
                {
                    Vector3 torsoR = athletic ? new Vector3(radii.x * 0.90f, radii.y * 0.86f, radii.z) : radii;
                    b.Ellipsoid(bc, torsoR, 10, 16, cCoat, null, d => d.y < -0.45f ? cBelly : d.y > 0.62f ? cBack : cCoat);
                }

                // Deep ribcage / chest (gives athletic animals a tucked waist!)
                float chestZ = radii.z * (athletic ? 0.42f : 0.46f);
                float chestY = athletic ? -radii.y * 0.08f : radii.y * 0.06f;
                b.Ellipsoid(bc + new Vector3(0f, chestY, chestZ),
                    new Vector3(radii.x * (athletic ? 1.04f : 0.95f), radii.y * (athletic ? 1.02f : 0.92f), radii.z * 0.56f),
                    9, 14, cCoat, null, d => d.y < -0.25f ? cBelly : cCoat);

                // Pronounced chest front / ruff
                b.Ellipsoid(bc + new Vector3(0f, -radii.y * 0.10f, radii.z * 0.72f),
                    new Vector3(radii.x * 0.72f, radii.y * 0.74f, radii.z * 0.34f),
                    8, 12, kind == AnimalKind.Fox || kind == AnimalKind.Wolf || kind == AnimalKind.Rabbit ? cBelly : cCoat);

                // Muscular hindquarters / haunches
                float rumpY = kind == AnimalKind.Rabbit ? radii.y * 0.22f : radii.y * 0.10f;
                float rumpScale = kind == AnimalKind.Rabbit ? 1.08f : 0.96f;
                int rumpCol = kind == AnimalKind.Deer ? b.Col(new Color(0.95f, 0.93f, 0.88f)) : cCoat;
                b.Ellipsoid(bc + new Vector3(0f, rumpY, -radii.z * 0.54f),
                    new Vector3(radii.x * rumpScale, radii.y * (kind == AnimalKind.Rabbit ? 1.02f : 0.86f), radii.z * 0.52f),
                    9, 14, cCoat, null, d => (kind == AnimalKind.Deer && d.z < -0.55f) ? rumpCol : cCoat);

                // Bear grizzly shoulder hump
                if (kind == AnimalKind.Bear)
                {
                    b.Ellipsoid(bc + new Vector3(0f, radii.y * 0.62f, radii.z * 0.42f),
                        new Vector3(radii.x * 0.78f, radii.y * 0.52f, radii.z * 0.42f), 8, 12, cBack);
                }
                // Cow withers ridge, spine, dewlap (hanging throat fold) & female udder with teats
                if (kind == AnimalKind.Cow)
                {
                    // Defined shoulder withers & level dairy spine line
                    b.Ellipsoid(bc + new Vector3(0f, radii.y * 0.56f, radii.z * 0.45f),
                        new Vector3(radii.x * 0.58f, radii.y * 0.36f, radii.z * 0.38f), 8, 12, cCoat);
                    b.Capsule(bc + new Vector3(0f, -radii.y * 0.28f, radii.z * 0.74f),
                              bc + new Vector3(0f, radii.y * 0.16f, radii.z * 1.04f),
                              radii.x * 0.22f, radii.x * 0.16f, 6, 2, cBelly);
                    if (!male)
                    {
                        int cUdder = b.Col(new Color(0.94f, 0.73f, 0.71f));
                        Vector3 uc = bc + new Vector3(0f, -radii.y * 0.86f, -radii.z * 0.34f);
                        b.Ellipsoid(uc, new Vector3(0.095f, 0.068f, 0.110f) * S, 6, 10, cUdder);
                        for (int sx = -1; sx <= 1; sx += 2)
                            for (int sz = -1; sz <= 1; sz += 2)
                                b.Capsule(uc + new Vector3(sx * 0.034f * S, -0.035f * S, sz * 0.034f * S),
                                          uc + new Vector3(sx * 0.036f * S, -0.078f * S, sz * 0.036f * S),
                                          0.012f * S, 0.008f * S, 4, 1, cUdder);
                    }
                }
                // Wolf / Fox fluffy cheek-to-chest ruff
                if (kind == AnimalKind.Wolf || kind == AnimalKind.Fox)
                {
                    b.Ellipsoid(bc + new Vector3(0f, radii.y * 0.12f, radii.z * 0.78f),
                        new Vector3(radii.x * 0.88f, radii.y * 0.78f, radii.z * 0.32f), 8, 12,
                        kind == AnimalKind.Fox ? cBelly : cCoat);
                }
            }

            // Sculpted Neck (2-segment arched neck for Horse and Deer, single tapered capsule for others)
            Vector3 neckBase = bc + new Vector3(0f, radii.y * 0.34f, radii.z * 0.70f);
            Vector3 neckTip;
            int neckCol = q.Wool ? b.Col(coat) : cCoat;
            if (kind == AnimalKind.Horse || kind == AnimalKind.Deer)
            {
                Vector3 neckMid = neckBase + new Vector3(0f, q.Neck * S * 0.56f, q.Neck * S * 0.32f);
                neckTip = neckMid + new Vector3(0f, q.Neck * S * 0.42f, q.Neck * S * 0.24f + q.Head * S * 0.14f);
                b.Capsule(neckBase, neckMid, radii.y * 0.62f, radii.y * 0.48f, 10, 3, neckCol);
                b.Capsule(neckMid, neckTip, radii.y * 0.48f, q.Head * S * 0.72f, 10, 3, neckCol);
            }
            else
            {
                neckTip = neckBase + new Vector3(0f, q.Neck * S * 0.82f, q.Neck * S * 0.48f + q.Head * S * 0.18f);
                b.Capsule(neckBase, neckTip, radii.y * 0.58f, q.Head * S * 0.74f, 10, 3, neckCol);
            }

            // Manes & Dorsal Bristles
            if (q.Mane)
            {
                Color maneC = kind == AnimalKind.Horse ? (variant == 2 ? new Color(0.92f, 0.90f, 0.82f) : Dark(coat, 0.65f)) : Dark(coat, 0.45f);
                int cMane = b.Col(maneC);
                if (kind == AnimalKind.Horse)
                {
                    // Layered crest mane tufts along the arched neck
                    Vector3 m0 = neckBase + new Vector3(0f, radii.y * 0.52f, -radii.y * 0.15f);
                    Vector3 m1 = Vector3.Lerp(neckBase, neckTip, 0.55f) + new Vector3(0f, radii.y * 0.42f, -radii.y * 0.32f);
                    Vector3 m2 = neckTip + new Vector3(0f, q.Head * S * 0.52f, -q.Head * S * 0.22f);
                    b.Capsule(m0, m1, S * 0.042f, S * 0.036f, 6, 2, cMane);
                    b.Capsule(m1, m2, S * 0.036f, S * 0.026f, 6, 2, cMane);
                    for (int k = 0; k < 4; k++)
                    {
                        float f = (k + 0.5f) / 4f;
                        Vector3 p = Vector3.Lerp(m0, m2, f);
                        b.Capsule(p, p + new Vector3(S * 0.045f, -S * 0.07f, -S * 0.02f), S * 0.022f, S * 0.008f, 5, 1, cMane);
                    }
                }
                else
                {
                    // Boar dorsal bristle ridge from neck to rump
                    Vector3 r0 = bc + new Vector3(0f, radii.y * 0.88f, -radii.z * 0.48f);
                    Vector3 r1 = bc + new Vector3(0f, radii.y * 0.98f, radii.z * 0.35f);
                    Vector3 r2 = neckTip + new Vector3(0f, q.Head * S * 0.48f, -q.Head * S * 0.20f);
                    b.Capsule(r0, r1, S * 0.032f, S * 0.045f, 6, 2, cMane);
                    b.Capsule(r1, r2, S * 0.045f, S * 0.030f, 6, 2, cMane);
                }
            }
            parts.Body = b.BuildSmooth("AnimalBody_" + name, 0.0005f, 55f);
            parts.HeadPivot = neckTip;

            // ================================================================
            // 2. HEAD (skull, cheeks, jaw, species muzzle, eyes, inner ears, horns)
            // ================================================================
            var h = new MeshBuilder();
            int hCoat = h.Col(face), hDark = h.Col(dark), hEye = h.Col(eye, 0.7f), hHorn = h.Col(horn, 0.2f), hHornTip = h.Col(hornTip, 0.25f);
            int hInnerEar = h.Col(innerEar);
            int hBelly = h.Col(belly);
            Color muzzleC = kind == AnimalKind.Bear || kind == AnimalKind.Deer ? Light(face, 0.35f)
                          : kind == AnimalKind.Fox ? new Color(0.96f, 0.94f, 0.90f)
                          : kind == AnimalKind.Cow ? new Color(0.86f, 0.64f, 0.62f)
                          : kind == AnimalKind.Boar ? new Color(0.56f, 0.38f, 0.36f)
                          : kind == AnimalKind.Horse ? Dark(face, 0.16f)
                          : Dark(face, 0.08f);
            int hMuzzle = h.Col(muzzleC);
            float hr = q.Head * S;
            Vector3 hc = new Vector3(0f, hr * 0.24f, hr * 0.32f);

            // Cranium + Cheekbones
            h.Ellipsoid(hc, new Vector3(hr * 0.88f, hr * 0.90f, hr * 1.05f), 9, 14, hCoat);
            for (int s = -1; s <= 1; s += 2)
            {
                h.Ellipsoid(hc + new Vector3(s * hr * 0.52f, -hr * 0.16f, hr * 0.18f),
                    new Vector3(hr * 0.44f, hr * 0.42f, hr * 0.56f), 6, 10,
                    kind == AnimalKind.Fox || kind == AnimalKind.Wolf ? hBelly : hCoat);
            }

            // Sheep woolly topknot on forehead; Horse white forehead blaze
            if (kind == AnimalKind.Sheep)
            {
                h.Blob(hc + new Vector3(0f, hr * 0.68f, hr * 0.08f), new Vector3(hr * 0.76f, hr * 0.48f, hr * 0.68f), 1, 0.12f, 19 + variant, h.Col(coat), h.Col(Dark(coat, 0.08f)), 0.4f);
            }
            else if (kind == AnimalKind.Horse)
            {
                Color maneC = variant == 2 ? new Color(0.92f, 0.90f, 0.82f) : Dark(coat, 0.65f);
                h.Capsule(hc + new Vector3(0f, hr * 0.85f, hr * 0.10f), hc + new Vector3(0f, hr * 0.30f, hr * 0.92f), hr * 0.20f, hr * 0.07f, 5, 1, h.Col(maneC));
                if (variant != 2)
                    h.Capsule(hc + new Vector3(0f, hr * 0.42f, hr * 0.86f), hc + new Vector3(0f, -hr * 0.12f, hr * 1.55f), hr * 0.14f, hr * 0.10f, 5, 1, h.Col(new Color(0.94f, 0.92f, 0.88f)));
            }

            // Snout, Upper Bridge, Lower Jaw & Nose
            Vector3 snoutEnd = hc + new Vector3(0f, -hr * 0.28f, hr * 0.68f + q.Snout * S);
            int upperSnoutCol = (kind == AnimalKind.Wolf || kind == AnimalKind.Dog || kind == AnimalKind.Horse || kind == AnimalKind.Fox || kind == AnimalKind.Deer) ? hCoat : hMuzzle;
            h.Capsule(hc + new Vector3(0f, -hr * 0.08f, hr * 0.42f), snoutEnd + new Vector3(0f, hr * 0.04f, 0f),
                hr * (kind == AnimalKind.Cow || kind == AnimalKind.Bear ? 0.64f : 0.52f),
                hr * (kind == AnimalKind.Cow ? 0.56f : kind == AnimalKind.Boar ? 0.46f : 0.34f),
                8, 3, upperSnoutCol);
            // Lower jaw / chin
            h.Capsule(hc + new Vector3(0f, -hr * 0.38f, hr * 0.30f), snoutEnd + new Vector3(0f, -hr * 0.22f, -hr * 0.10f),
                hr * 0.42f, hr * 0.26f, 7, 2, (kind == AnimalKind.Wolf || kind == AnimalKind.Fox || kind == AnimalKind.Deer) ? hBelly : hMuzzle);

            // Species nose tip
            if (kind == AnimalKind.Boar)
            {
                // Flat snout disc
                h.Ellipsoid(snoutEnd + new Vector3(0f, hr * 0.02f, hr * 0.26f), new Vector3(hr * 0.42f, hr * 0.34f, hr * 0.16f), 5, 10, hMuzzle);
            }
            else if (kind == AnimalKind.Cow)
            {
                // Clean bovine bridge & soft pink/cream nose pad (not a giant swollen ball)
                h.Ellipsoid(hc + new Vector3(0f, hr * 0.42f, hr * 0.56f), new Vector3(hr * 0.24f, hr * 0.16f, hr * 0.48f), 5, 8, h.Col(new Color(0.96f, 0.95f, 0.92f)));
                h.Ellipsoid(snoutEnd + new Vector3(0f, -hr * 0.04f, hr * 0.16f), new Vector3(hr * 0.44f, hr * 0.32f, hr * 0.24f), 6, 10, hMuzzle);
            }
            else if (kind == AnimalKind.Rabbit)
            {
                int hPink = h.Col(new Color(0.90f, 0.58f, 0.62f));
                h.Ellipsoid(snoutEnd + new Vector3(0f, hr * 0.04f, hr * 0.20f), new Vector3(hr * 0.18f, hr * 0.14f, hr * 0.14f), 4, 7, hPink);
            }
            else
            {
                h.Ellipsoid(snoutEnd + new Vector3(0f, hr * 0.06f, hr * 0.24f), new Vector3(hr * 0.22f, hr * 0.18f, hr * 0.18f), 4, 8, hDark);
            }

            // Eyes (forward-angled for predators, side-set for prey) + iris + catch-light + brow + nostrils
            Color irisC = kind == AnimalKind.Wolf || kind == AnimalKind.Fox ? new Color(0.88f, 0.68f, 0.22f)
                        : kind == AnimalKind.Goat ? new Color(0.82f, 0.72f, 0.32f)
                        : new Color(0.92f, 0.88f, 0.82f);
            int hWhite = h.Col(irisC, 0.65f);
            int hGlint = h.Col(Color.white, 0.9f, 0.45f);
            float eyeX = q.Predator ? 0.52f : 0.66f;
            float eyeZ = q.Predator ? 0.68f : 0.48f;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 ec = hc + new Vector3(s * hr * eyeX, hr * 0.26f, hr * eyeZ);
                Vector3 n = new Vector3(s * (q.Predator ? 0.48f : 0.82f), 0.12f, q.Predator ? 0.86f : 0.55f).normalized;
                h.Ellipsoid(ec, Vector3.one * hr * 0.165f, 5, 8, hWhite);
                h.Ellipsoid(ec + n * hr * 0.075f, Vector3.one * hr * 0.115f, 5, 8, hEye);
                h.Octa(ec + n * hr * 0.165f + new Vector3(0f, hr * 0.045f, 0f), hr * 0.032f, hGlint);
                // Brow ridge
                h.Capsule(ec + new Vector3(-s * hr * 0.10f, hr * 0.17f, hr * 0.02f),
                          ec + new Vector3(s * hr * 0.14f, hr * 0.14f, -hr * 0.06f), hr * 0.075f, hr * 0.055f, 5, 1, hCoat);
                // Nostrils
                float nosX = kind == AnimalKind.Cow ? 0.26f : kind == AnimalKind.Boar ? 0.16f : 0.12f;
                float nosZ = kind == AnimalKind.Boar ? 0.40f : 0.36f;
                h.Ellipsoid(snoutEnd + new Vector3(s * hr * nosX, hr * 0.06f, hr * nosZ), new Vector3(hr * 0.065f, hr * 0.055f, hr * 0.045f), 3, 6, hEye);
            }

            // Ears (with sculpted inner ear!) & Horns/Antlers/Tusks
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 baseP = hc + new Vector3(s * hr * 0.54f, hr * 0.72f, -hr * 0.14f);
                switch (q.Ears)
                {
                    case 1: // pointy (wolf, fox, dog, deer, horse, boar)
                    {
                        float earH = kind == AnimalKind.Fox || kind == AnimalKind.Deer ? 0.95f : 0.78f;
                        Vector3 tip = baseP + new Vector3(s * hr * 0.28f, hr * earH, -hr * 0.08f);
                        h.Capsule(baseP, tip, hr * 0.27f, hr * 0.04f, 6, 1, kind == AnimalKind.Fox ? hDark : hCoat);
                        // Inner ear depression
                        h.Capsule(baseP + new Vector3(s * hr * 0.02f, hr * 0.06f, hr * 0.11f),
                                  Vector3.Lerp(baseP, tip, 0.78f) + new Vector3(0f, 0f, hr * 0.08f),
                                  hr * 0.15f, hr * 0.025f, 5, 1, hInnerEar);
                        break;
                    }
                    case 2: // long rabbit ears with pink inner canal
                    {
                        Vector3 mid = baseP + new Vector3(s * hr * 0.22f, hr * 1.15f, -hr * 0.28f);
                        Vector3 tip = mid + new Vector3(s * hr * 0.14f, hr * 1.05f, -hr * 0.36f);
                        h.Capsule(baseP, mid, hr * 0.22f, hr * 0.20f, 6, 2, hCoat);
                        h.Capsule(mid, tip, hr * 0.20f, hr * 0.11f, 6, 2, hCoat);
                        h.Capsule(baseP + new Vector3(0f, hr * 0.12f, hr * 0.10f),
                                  Vector3.Lerp(mid, tip, 0.65f) + new Vector3(0f, 0f, hr * 0.09f),
                                  hr * 0.12f, hr * 0.06f, 5, 1, hInnerEar);
                        break;
                    }
                    case 3: // floppy curved ears (cow, goat, sheep)
                    {
                        Vector3 e0 = baseP + new Vector3(0f, -hr * 0.16f, 0f);
                        Vector3 e1 = e0 + new Vector3(s * hr * 0.56f, -hr * 0.12f, -hr * 0.02f);
                        Vector3 e2 = e1 + new Vector3(s * hr * 0.42f, -hr * 0.28f, hr * 0.04f);
                        h.Capsule(e0, e1, hr * 0.20f, hr * 0.18f, 6, 1, hCoat);
                        h.Capsule(e1, e2, hr * 0.18f, hr * 0.08f, 6, 1, hCoat);
                        h.Capsule(e0 + new Vector3(s * hr * 0.10f, -hr * 0.04f, hr * 0.09f),
                                  e1 + new Vector3(s * hr * 0.18f, -hr * 0.10f, hr * 0.07f), hr * 0.10f, hr * 0.05f, 4, 1, hInnerEar);
                        break;
                    }
                    case 4: // round bear ears
                    {
                        Vector3 ec2 = baseP + new Vector3(s * hr * 0.04f, hr * 0.08f, 0f);
                        h.Ellipsoid(ec2, new Vector3(hr * 0.32f, hr * 0.30f, hr * 0.16f), 5, 8, hCoat);
                        h.Ellipsoid(ec2 + new Vector3(0f, 0f, hr * 0.08f), new Vector3(hr * 0.18f, hr * 0.17f, hr * 0.09f), 4, 6, hDark);
                        break;
                    }
                }

                switch (q.Horns)
                {
                    case 1: // goat: swept-back scimitar horns
                    {
                        Vector3 h0 = hc + new Vector3(s * hr * 0.28f, hr * 0.82f, hr * 0.08f);
                        Vector3 h1 = h0 + new Vector3(s * hr * 0.16f, hr * 0.65f, -hr * 0.38f);
                        Vector3 h2 = h1 + new Vector3(s * hr * 0.14f, hr * 0.22f, -hr * 0.58f);
                        Vector3 h3 = h2 + new Vector3(s * hr * 0.08f, -hr * 0.18f, -hr * 0.35f);
                        h.Capsule(h0, h1, hr * 0.16f, hr * 0.13f, 6, 1, hHorn);
                        h.Capsule(h1, h2, hr * 0.13f, hr * 0.08f, 6, 1, hHorn);
                        h.Capsule(h2, h3, hr * 0.08f, hr * 0.025f, 5, 1, hHornTip);
                        break;
                    }
                    case 2: // Stage 73 (report 173025): only bulls (male) have horns; cows have no horns!
                    {
                        if (!male) break;
                        Vector3 h0 = hc + new Vector3(s * hr * 0.58f, hr * 0.78f, 0f);
                        Vector3 h1 = h0 + new Vector3(s * hr * 0.62f, hr * 0.10f, hr * 0.12f);
                        Vector3 h2 = h1 + new Vector3(s * hr * 0.34f, hr * 0.42f, hr * 0.22f);
                        Vector3 h3 = h2 + new Vector3(-s * hr * 0.08f, hr * 0.36f, hr * 0.10f);
                        h.Capsule(h0, h1, hr * 0.17f, hr * 0.13f, 6, 1, hHorn);
                        h.Capsule(h1, h2, hr * 0.13f, hr * 0.08f, 6, 1, hHorn);
                        h.Capsule(h2, h3, hr * 0.08f, hr * 0.025f, 5, 1, hHornTip);
                        break;
                    }
                    case 3: // deer antlers: multi-tine branching rack
                    {
                        Vector3 a0 = hc + new Vector3(s * hr * 0.32f, hr * 0.82f, 0f);
                        Vector3 a1 = a0 + new Vector3(s * hr * 0.58f, hr * 1.15f, -hr * 0.32f);
                        Vector3 a2 = a1 + new Vector3(s * hr * 0.45f, hr * 1.15f, -hr * 0.08f);
                        Vector3 a3 = a2 + new Vector3(s * hr * 0.18f, hr * 0.85f, hr * 0.36f);
                        h.Capsule(a0, a1, hr * 0.11f, hr * 0.085f, 5, 1, hHorn);
                        h.Capsule(a1, a2, hr * 0.085f, hr * 0.065f, 5, 1, hHorn);
                        h.Capsule(a2, a3, hr * 0.065f, hr * 0.025f, 4, 1, hHornTip);
                        // Brow tine
                        Vector3 brow = Vector3.Lerp(a0, a1, 0.35f);
                        h.Capsule(brow, brow + new Vector3(s * hr * 0.08f, hr * 0.48f, hr * 0.78f), hr * 0.065f, hr * 0.02f, 4, 1, hHornTip);
                        // Trez tine
                        h.Capsule(a1, a1 + new Vector3(s * hr * 0.12f, hr * 0.75f, hr * 0.72f), hr * 0.07f, hr * 0.022f, 4, 1, hHornTip);
                        // Crown fork
                        h.Capsule(a2, a2 + new Vector3(s * hr * 0.42f, hr * 0.72f, -hr * 0.25f), hr * 0.055f, hr * 0.02f, 4, 1, hHornTip);
                        break;
                    }
                    case 4: // boar curved ivory tusks
                    {
                        Vector3 t0 = snoutEnd + new Vector3(s * hr * 0.34f, -hr * 0.18f, -hr * 0.18f);
                        Vector3 t1 = t0 + new Vector3(s * hr * 0.22f, hr * 0.22f, hr * 0.12f);
                        Vector3 t2 = t1 + new Vector3(s * hr * 0.06f, hr * 0.36f, -hr * 0.04f);
                        h.Capsule(t0, t1, hr * 0.095f, hr * 0.065f, 5, 1, hHorn);
                        h.Capsule(t1, t2, hr * 0.065f, hr * 0.018f, 5, 1, hHorn);
                        break;
                    }
                    case 5: // curled ram spiral horns (5 segments)
                    {
                        Vector3 r0 = hc + new Vector3(s * hr * 0.50f, hr * 0.62f, -hr * 0.06f);
                        Vector3 r1 = r0 + new Vector3(s * hr * 0.36f, hr * 0.20f, -hr * 0.34f);
                        Vector3 r2 = r1 + new Vector3(s * hr * 0.24f, -hr * 0.36f, -hr * 0.22f);
                        Vector3 r3 = r2 + new Vector3(s * hr * 0.08f, -hr * 0.36f, hr * 0.26f);
                        Vector3 r4 = r3 + new Vector3(-s * hr * 0.06f, hr * 0.08f, hr * 0.38f);
                        h.Capsule(r0, r1, hr * 0.23f, hr * 0.20f, 6, 1, hHorn);
                        h.Capsule(r1, r2, hr * 0.20f, hr * 0.16f, 6, 1, hHorn);
                        h.Capsule(r2, r3, hr * 0.16f, hr * 0.12f, 6, 1, hHorn);
                        h.Capsule(r3, r4, hr * 0.12f, hr * 0.045f, 5, 1, hHornTip);
                        break;
                    }
                }
            }
            // Goat goatee beard
            if (kind == AnimalKind.Goat)
            {
                h.Capsule(snoutEnd + new Vector3(0f, -hr * 0.28f, -hr * 0.38f),
                          snoutEnd + new Vector3(0f, -hr * 1.05f, -hr * 0.54f), hr * 0.16f, hr * 0.03f, 5, 1, h.Col(Dark(face, 0.22f)));
            }
            parts.Head = h.BuildSmooth("AnimalHead_" + name, 0.0005f, 60f);

            // ================================================================
            // 3. FRONT LEG & HIND LEG (separate anatomy with hock joint!)
            // ================================================================
            bool paws = q.Predator || kind == AnimalKind.Rabbit;
            Color legUpperC = kind == AnimalKind.Sheep ? face : coat;
            Color legLowerC = kind == AnimalKind.Fox ? Dark(coat, 0.72f)
                            : kind == AnimalKind.Horse && variant != 2 ? Dark(coat, 0.45f)
                            : kind == AnimalKind.Sheep ? face
                            : Dark(coat, 0.10f);
            float lr = q.LegR * S;

            // ---- Front leg ----
            var fl = new MeshBuilder();
            int flUp = fl.Col(legUpperC), flLow = fl.Col(legLowerC), flHoof = fl.Col(hoof);
            float elbowBend = (kind == AnimalKind.Cow || kind == AnimalKind.Horse || kind == AnimalKind.Deer) ? 0.14f : 0.45f;
            float topMul = (kind == AnimalKind.Cow || kind == AnimalKind.Horse || kind == AnimalKind.Deer) ? 1.18f : 1.55f;
            Vector3 fElbow = new Vector3(0f, -legLen * 0.46f, -lr * elbowBend);
            Vector3 fKnee = new Vector3(0f, -legLen * 0.76f, lr * 0.04f);
            Vector3 fAnkle = new Vector3(0f, -legLen + lr * 0.85f, lr * 0.08f);
            fl.Capsule(new Vector3(0f, lr * 0.40f, lr * 0.06f), fElbow, lr * topMul, lr * 0.94f, 8, 2, flUp);
            fl.Ellipsoid(fElbow, Vector3.one * lr * 0.96f, 4, 7, flUp);
            fl.Capsule(fElbow, fKnee, lr * 0.92f, lr * 0.76f, 8, 2, flUp);
            fl.Ellipsoid(fKnee, Vector3.one * lr * 0.80f, 4, 7, flLow);
            fl.Capsule(fKnee, fAnkle, lr * 0.74f, lr * 0.64f, 8, 2, flLow);
            if (paws)
            {
                int pawC = kind == AnimalKind.Fox ? flHoof : flLow;
                fl.Ellipsoid(new Vector3(0f, -legLen + lr * 0.50f, lr * 0.52f), new Vector3(lr * 1.32f, lr * 0.68f, lr * 1.65f), 5, 8, pawC);
                if (kind == AnimalKind.Bear)
                    for (int t = -1; t <= 1; t++)
                        fl.Capsule(new Vector3(t * lr * 0.55f, -legLen + lr * 0.42f, lr * 1.75f),
                                   new Vector3(t * lr * 0.58f, -legLen + lr * 0.15f, lr * 2.25f), lr * 0.18f, lr * 0.04f, 4, 1, flHoof);
            }
            else
            {
                fl.Cylinder(new Vector3(0f, -legLen, lr * 0.24f), lr * 1.06f, lr * 0.78f, lr * 0.96f, 8, flHoof);
            }
            parts.Leg = fl.BuildSmooth("AnimalFrontLeg_" + name, 0.0005f, 50f);

            // ---- Hind leg (with backward-angled hock joint!) ----
            var bl = new MeshBuilder();
            int blUp = bl.Col(legUpperC), blLow = bl.Col(legLowerC), blHoof = bl.Col(hoof);
            if (kind == AnimalKind.Rabbit)
            {
                // Big folded crouching rabbit hind leg + long flat foot
                Vector3 rStifle = new Vector3(0f, -legLen * 0.35f, lr * 1.15f);
                Vector3 rHock = new Vector3(0f, -legLen + lr * 0.65f, -lr * 1.25f);
                bl.Ellipsoid(new Vector3(0f, -legLen * 0.15f, lr * 0.25f), new Vector3(lr * 1.45f, lr * 2.0f, lr * 2.25f), 6, 10, blUp);
                bl.Capsule(rStifle, rHock, lr * 1.1f, lr * 0.75f, 7, 2, blUp);
                bl.Capsule(rHock, new Vector3(0f, -legLen + lr * 0.45f, lr * 1.45f), lr * 0.78f, lr * 0.68f, 7, 2, blLow);
            }
            else
            {
                bool ungulate = kind == AnimalKind.Cow || kind == AnimalKind.Horse || kind == AnimalKind.Deer;
                Vector3 bStifle = new Vector3(0f, -legLen * 0.36f, lr * (ungulate ? 0.38f : 0.65f));
                Vector3 bHock = new Vector3(0f, -legLen * 0.68f, -lr * (ungulate ? 0.52f : 0.85f));
                Vector3 bAnkle = new Vector3(0f, -legLen + lr * 0.85f, -lr * 0.12f);
                bl.Capsule(new Vector3(0f, lr * 0.45f, -lr * 0.08f), bStifle, lr * (ungulate ? 1.42f : 1.85f), lr * (ungulate ? 1.04f : 1.22f), 8, 2, blUp);
                bl.Ellipsoid(bStifle, Vector3.one * lr * (ungulate ? 1.06f : 1.25f), 4, 7, blUp);
                bl.Capsule(bStifle, bHock, lr * (ungulate ? 1.00f : 1.18f), lr * (ungulate ? 0.78f : 0.85f), 8, 2, blUp);
                bl.Ellipsoid(bHock, Vector3.one * lr * (ungulate ? 0.82f : 0.92f), 4, 7, blLow);
                bl.Capsule(bHock, bAnkle, lr * (ungulate ? 0.74f : 0.82f), lr * (ungulate ? 0.64f : 0.68f), 8, 2, blLow);
                if (paws)
                {
                    int pawC = kind == AnimalKind.Fox ? blHoof : blLow;
                    bl.Ellipsoid(new Vector3(0f, -legLen + lr * 0.50f, lr * 0.30f), new Vector3(lr * 1.32f, lr * 0.68f, lr * 1.65f), 5, 8, pawC);
                    if (kind == AnimalKind.Bear)
                        for (int t = -1; t <= 1; t++)
                            bl.Capsule(new Vector3(t * lr * 0.55f, -legLen + lr * 0.42f, lr * 1.55f),
                                       new Vector3(t * lr * 0.58f, -legLen + lr * 0.15f, lr * 2.05f), lr * 0.18f, lr * 0.04f, 4, 1, blHoof);
                }
                else
                {
                    bl.Cylinder(new Vector3(0f, -legLen, 0f), lr * 1.06f, lr * 0.78f, lr * 0.96f, 8, blHoof);
                }
            }
            parts.BackLeg = bl.BuildSmooth("AnimalBackLeg_" + name, 0.0005f, 50f);

            float lx = q.Rx * S * 0.62f, lzF = q.Rz * S * 0.62f, lzB = q.Rz * S * 0.60f;
            parts.LegPivots = new[]
            {
                new Vector3(-lx, legLen, lzF), new Vector3(lx, legLen, lzF),
                new Vector3(-lx, legLen, -lzB), new Vector3(lx, legLen, -lzB)
            };

            // ================================================================
            // 4. TAIL
            // ================================================================
            var tMesh = new MeshBuilder();
            int tCoat = tMesh.Col(coat);
            int tTip = tMesh.Col(kind == AnimalKind.Fox || kind == AnimalKind.Deer || kind == AnimalKind.Rabbit
                                 ? new Color(0.96f, 0.95f, 0.92f) : Dark(coat, 0.55f));
            switch (q.Tail)
            {
                case 1: // wolf: thick curved brush tail with dark tip
                {
                    Vector3 p1 = new Vector3(0f, -S * 0.10f, -S * 0.18f);
                    Vector3 p2 = new Vector3(0f, -S * 0.22f, -S * 0.36f);
                    tMesh.Capsule(Vector3.zero, p1, S * 0.045f, S * 0.062f, 7, 2, tCoat);
                    tMesh.Capsule(p1, p2, S * 0.062f, S * 0.025f, 7, 2, tTip);
                    break;
                }
                case 8: // dog: cheerful curved-up tail
                {
                    Vector3 p1 = new Vector3(0f, S * 0.06f, -S * 0.16f);
                    Vector3 p2 = new Vector3(0f, S * 0.22f, -S * 0.24f);
                    tMesh.Capsule(Vector3.zero, p1, S * 0.042f, S * 0.036f, 6, 2, tCoat);
                    tMesh.Capsule(p1, p2, S * 0.036f, S * 0.018f, 6, 2, tTip);
                    break;
                }
                case 5: // fox: lush multi-segment plume with crisp white tip
                {
                    Vector3 p1 = new Vector3(0f, -S * 0.04f, -S * 0.22f);
                    Vector3 p2 = new Vector3(0f, -S * 0.12f, -S * 0.44f);
                    Vector3 p3 = new Vector3(0f, -S * 0.10f, -S * 0.58f);
                    tMesh.Capsule(Vector3.zero, p1, S * 0.048f, S * 0.095f, 8, 2, tCoat);
                    tMesh.Capsule(p1, p2, S * 0.095f, S * 0.072f, 8, 2, tCoat);
                    tMesh.Capsule(p2, p3, S * 0.072f, S * 0.022f, 7, 2, tTip);
                    break;
                }
                case 2: // cow: long slender tail with fluffy dark tassel
                {
                    Vector3 p1 = new Vector3(0f, -S * 0.18f, -S * 0.06f);
                    Vector3 p2 = new Vector3(0f, -S * 0.38f, -S * 0.07f);
                    tMesh.Capsule(Vector3.zero, p1, S * 0.022f, S * 0.015f, 5, 1, tCoat);
                    tMesh.Capsule(p1, p2, S * 0.015f, S * 0.011f, 5, 1, tCoat);
                    tMesh.Ellipsoid(p2 + new Vector3(0f, -S * 0.045f, 0f), new Vector3(0.035f, 0.07f, 0.035f) * S, 4, 7, tTip);
                    break;
                }
                case 3: // horse: flowing multi-strand arched tail
                {
                    int hHair = tMesh.Col(variant == 2 ? new Color(0.92f, 0.90f, 0.82f) : Dark(coat, 0.65f));
                    Vector3 p1 = new Vector3(0f, -S * 0.04f, -S * 0.12f);
                    Vector3 p2 = new Vector3(0f, -S * 0.34f, -S * 0.18f);
                    tMesh.Capsule(Vector3.zero, p1, S * 0.048f, S * 0.062f, 7, 2, hHair);
                    tMesh.Capsule(p1, p2, S * 0.062f, S * 0.028f, 7, 2, hHair);
                    tMesh.Capsule(p1, p2 + new Vector3(S * 0.035f, S * 0.04f, -S * 0.02f), S * 0.038f, S * 0.015f, 5, 1, hHair);
                    tMesh.Capsule(p1, p2 + new Vector3(-S * 0.035f, S * 0.04f, -S * 0.02f), S * 0.038f, S * 0.015f, 5, 1, hHair);
                    break;
                }
                case 4: // deer / rabbit fluffy puff tail
                {
                    tMesh.Ellipsoid(new Vector3(0f, S * 0.01f, -S * 0.045f), new Vector3(0.065f, 0.075f, 0.07f) * S, 5, 8, tTip);
                    if (kind == AnimalKind.Deer)
                        tMesh.Ellipsoid(new Vector3(0f, S * 0.03f, -S * 0.065f), new Vector3(0.038f, 0.05f, 0.04f) * S, 4, 6, tCoat);
                    break;
                }
                case 6: // boar: thin curved tail with tassel
                {
                    tMesh.Capsule(Vector3.zero, new Vector3(0f, -S * 0.14f, -S * 0.09f), S * 0.016f, S * 0.010f, 5, 1, tCoat);
                    tMesh.Ellipsoid(new Vector3(0f, -S * 0.16f, -S * 0.10f), new Vector3(0.024f, 0.036f, 0.024f) * S, 4, 6, tTip);
                    break;
                }
                case 7: // goat: short upturned tail
                {
                    tMesh.Capsule(Vector3.zero, new Vector3(0f, S * 0.09f, -S * 0.09f), S * 0.034f, S * 0.016f, 5, 1, tCoat);
                    break;
                }
                default: // stub (bear, sheep)
                {
                    tMesh.Ellipsoid(new Vector3(0f, -S * 0.02f, -S * 0.04f), new Vector3(0.055f, 0.055f, 0.065f) * S, 4, 7, tCoat);
                    break;
                }
            }
            parts.Tail = tMesh.BuildSmooth("AnimalTail_" + name, 0.0005f, 60f);
            parts.TailPivot = bc + new Vector3(0f, q.Ry * S * 0.42f, -q.Rz * S * 0.92f);
            return parts;
        }

        // ====================================================================
        // BIRDS (Chicken / Rooster & Duck / Drake)
        // ====================================================================
        static AnimalParts BuildBird(AnimalKind kind, AnimalKindInfo info, int variant, bool male)
        {
            float S = info.Size;
            bool duck = kind == AnimalKind.Duck;
            Color coat = info.Coats[variant];
            Color beakC = duck ? new Color(0.95f, 0.62f, 0.12f) : new Color(0.94f, 0.76f, 0.22f);
            Color legC = duck ? new Color(0.94f, 0.52f, 0.12f) : new Color(0.90f, 0.70f, 0.26f);
            string name = kind + "_" + variant + (male ? "m" : "f");
            float legLen = (duck ? 0.19f : 0.30f) * S;
            Vector3 radii = duck ? new Vector3(0.24f, 0.19f, 0.38f) * S : new Vector3(0.22f, 0.24f, 0.31f) * S;
            float bodyY = legLen + radii.y * 0.74f;
            var parts = new AnimalParts { Bird = true, LegLength = legLen, BodyHeight = bodyY };

            // ---- Bird Body ----
            var b = new MeshBuilder();
            bool mallardDrake = duck && variant == 0 && male;
            int cCoat = b.Col(mallardDrake ? new Color(0.54f, 0.52f, 0.48f) : coat);
            int cBreast = b.Col(mallardDrake ? new Color(0.46f, 0.22f, 0.12f) : Light(coat, 0.24f));
            int cBack = b.Col(Dark(coat, 0.18f));
            Vector3 bc = new Vector3(0f, bodyY, 0f);

            // Plump breast + tapered torso
            b.Ellipsoid(bc, radii, 8, 12, cCoat, null, d => d.z > 0.35f ? cBreast : d.y > 0.55f ? cBack : cCoat);
            b.Ellipsoid(bc + new Vector3(0f, radii.y * 0.05f, radii.z * 0.42f), new Vector3(radii.x * 0.86f, radii.y * 0.88f, radii.z * 0.62f), 7, 10, cBreast);

            // Graceful curved neck
            Vector3 neckBase = bc + new Vector3(0f, radii.y * 0.35f, radii.z * 0.58f);
            Vector3 neckMid = neckBase + new Vector3(0f, radii.y * (duck ? 0.65f : 0.55f), radii.z * 0.18f);
            Vector3 neckTip = neckMid + new Vector3(0f, radii.y * (duck ? 0.60f : 0.48f), radii.z * (duck ? 0.16f : 0.10f));
            int cNeck = mallardDrake ? b.Col(new Color(0.10f, 0.46f, 0.24f), 0.35f)
                      : (!duck && male) ? b.Col(new Color(0.88f, 0.56f, 0.16f))
                      : cCoat;
            b.Capsule(neckBase, neckMid, radii.x * 0.54f, radii.x * 0.42f, 8, 2, cCoat);
            b.Capsule(neckMid, neckTip, radii.x * 0.42f, radii.x * 0.36f, 8, 2, cNeck);
            if (mallardDrake)
            {
                // Crisp white mallard neck collar ring
                b.Ellipsoid(neckMid + new Vector3(0f, radii.y * 0.12f, 0f), new Vector3(radii.x * 0.45f, radii.y * 0.12f, radii.x * 0.45f), 5, 10, b.Col(Color.white));
            }
            // Tail feathers
            if (duck)
            {
                int cTail = b.Col(mallardDrake ? new Color(0.14f, 0.16f, 0.16f) : Dark(coat, 0.22f));
                b.Capsule(bc + new Vector3(0f, radii.y * 0.12f, -radii.z * 0.72f),
                          bc + new Vector3(0f, radii.y * 0.52f, -radii.z * 1.24f), radii.x * 0.45f, radii.x * 0.12f, 6, 2, cTail);
            }
            else if (male)
            {
                // Lush arched rooster sickle tail feathers!
                int cSickle = b.Col(new Color(0.08f, 0.26f, 0.20f), 0.4f);
                int cSickle2 = b.Col(new Color(0.12f, 0.14f, 0.18f), 0.35f);
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 t0 = bc + new Vector3(k * radii.x * 0.16f, radii.y * 0.35f, -radii.z * 0.72f);
                    Vector3 t1 = t0 + new Vector3(k * radii.x * 0.10f, radii.y * 1.05f, -radii.z * 0.48f);
                    Vector3 t2 = t1 + new Vector3(k * radii.x * 0.08f, -radii.y * 0.25f, -radii.z * 0.52f);
                    int fc = k == 0 ? cSickle : cSickle2;
                    b.Capsule(t0, t1, radii.x * 0.18f, radii.x * 0.14f, 5, 1, fc);
                    b.Capsule(t1, t2, radii.x * 0.14f, radii.x * 0.04f, 5, 1, fc);
                }
            }
            else
            {
                // Neat fanned hen tail feathers
                int cTail = b.Col(Dark(coat, 0.18f));
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 t0 = bc + new Vector3(k * radii.x * 0.14f, radii.y * 0.28f, -radii.z * 0.72f);
                    Vector3 t1 = t0 + new Vector3(k * radii.x * 0.22f, radii.y * 0.72f, -radii.z * 0.45f);
                    b.Capsule(t0, t1, radii.x * 0.16f, radii.x * 0.08f, 5, 1, cTail);
                }
            }
            parts.Body = b.BuildSmooth("BirdBody_" + name, 0.0005f, 60f);
            parts.HeadPivot = neckTip;

            // ---- Bird Head ----
            var h = new MeshBuilder();
            Color headC = mallardDrake ? new Color(0.10f, 0.46f, 0.24f) : coat;
            int hCoat = h.Col(headC, mallardDrake ? 0.42f : 0.08f);
            int hBeak = h.Col(beakC, 0.25f);
            int hBeakDark = h.Col(Dark(beakC, 0.38f), 0.25f);
            int hEye = h.Col(new Color(0.04f, 0.03f, 0.03f), 0.7f);
            int hRing = h.Col(new Color(0.95f, 0.88f, 0.65f), 0.5f);
            int hGlint = h.Col(Color.white, 0.9f, 0.45f);
            float hr = 0.135f * S;
            Vector3 hc = new Vector3(0f, hr * 0.38f, hr * 0.22f);
            h.Ellipsoid(hc, new Vector3(hr * 0.84f, hr * 0.96f, hr * 1.05f), 7, 10, hCoat);

            if (duck)
            {
                // Broad flat duck bill with darker nail tip
                h.Ellipsoid(hc + new Vector3(0f, -hr * 0.20f, hr * 1.25f), new Vector3(hr * 0.50f, hr * 0.18f, hr * 0.72f), 5, 9, hBeak);
                h.Ellipsoid(hc + new Vector3(0f, -hr * 0.22f, hr * 1.88f), new Vector3(hr * 0.24f, hr * 0.12f, hr * 0.14f), 4, 6, hBeakDark);
            }
            else
            {
                // Upper + lower pointed chicken beak
                h.Capsule(hc + new Vector3(0f, -hr * 0.04f, hr * 0.78f), hc + new Vector3(0f, -hr * 0.22f, hr * 1.52f), hr * 0.26f, hr * 0.03f, 6, 1, hBeak);
                h.Capsule(hc + new Vector3(0f, -hr * 0.26f, hr * 0.74f), hc + new Vector3(0f, -hr * 0.34f, hr * 1.30f), hr * 0.18f, hr * 0.03f, 5, 1, hBeakDark);
            }

            // Expressive bird eyes
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 ec = hc + new Vector3(s * hr * 0.62f, hr * 0.20f, hr * 0.38f);
                Vector3 n = new Vector3(s * 0.85f, 0.1f, 0.5f).normalized;
                h.Ellipsoid(ec, Vector3.one * hr * 0.17f, 4, 7, hRing);
                h.Ellipsoid(ec + n * hr * 0.06f, Vector3.one * hr * 0.125f, 4, 7, hEye);
                h.Octa(ec + n * hr * 0.15f + new Vector3(0f, hr * 0.04f, 0f), hr * 0.03f, hGlint);
            }

            if (!duck)
            {
                // Scalloped 3-lobe red comb + paired wattles
                int hComb = h.Col(new Color(0.88f, 0.12f, 0.12f));
                float combS = male ? 1.0f : 0.52f;
                for (int k = 0; k < 3; k++)
                {
                    float zOff = hr * (0.42f - k * 0.34f);
                    float yOff = hr * (0.92f + (k == 1 ? 0.34f : 0.22f) * combS);
                    h.Ellipsoid(hc + new Vector3(0f, yOff, zOff), new Vector3(hr * 0.12f, hr * 0.36f * combS, hr * 0.22f), 4, 7, hComb);
                }
                for (int s = -1; s <= 1; s += 2)
                    h.Ellipsoid(hc + new Vector3(s * hr * 0.16f, -hr * 0.58f, hr * 0.68f),
                        new Vector3(hr * 0.10f, hr * (male ? 0.32f : 0.18f), hr * 0.14f), 4, 6, hComb);
            }
            parts.Head = h.BuildSmooth("BirdHead_" + name, 0.0005f, 60f);

            // ---- Bird Legs & Feet (3-toed chicken feet or webbed duck feet) ----
            var l = new MeshBuilder();
            int lc = l.Col(legC);
            Vector3 bKnee = new Vector3(0f, -legLen * 0.42f, -S * 0.025f);
            Vector3 bFoot = new Vector3(0f, -legLen + S * 0.015f, 0f);
            l.Capsule(Vector3.zero, bKnee, S * 0.032f, S * 0.022f, 5, 1, lc);
            l.Capsule(bKnee, bFoot, S * 0.020f, S * 0.016f, 5, 1, lc);
            if (duck)
            {
                // Webbed triangular duck foot
                for (int t = -1; t <= 1; t++)
                    l.Capsule(bFoot, bFoot + new Vector3(t * S * 0.055f, 0f, S * 0.12f), S * 0.014f, S * 0.010f, 4, 1, lc);
                l.Box(bFoot + new Vector3(0f, -S * 0.003f, S * 0.065f), new Vector3(S * 0.11f, S * 0.010f, S * 0.095f), lc);
            }
            else
            {
                // 3 forward splayed toes + back toe
                for (int t = -1; t <= 1; t++)
                    l.Capsule(bFoot, bFoot + new Vector3(t * S * 0.048f, -S * 0.004f, S * (t == 0 ? 0.105f : 0.088f)), S * 0.012f, S * 0.006f, 4, 1, lc);
                l.Capsule(bFoot, bFoot + new Vector3(0f, -S * 0.004f, -S * 0.048f), S * 0.011f, S * 0.006f, 4, 1, lc);
            }
            parts.Leg = l.BuildSmooth("BirdLeg_" + name, 0.0005f, 50f);
            parts.LegPivots = new[] { new Vector3(-radii.x * 0.42f, legLen, 0f), new Vector3(radii.x * 0.42f, legLen, 0f) };

            // ---- Bird Folded Layered Wings ----
            var w = new MeshBuilder();
            int wc = w.Col(Dark(coat, 0.12f));
            int wcTip = w.Col(mallardDrake ? new Color(0.14f, 0.34f, 0.72f) : Dark(coat, 0.32f), mallardDrake ? 0.4f : 0.08f);
            w.Ellipsoid(new Vector3(0f, -radii.y * 0.12f, -radii.z * 0.12f), new Vector3(0.042f, 0.15f, 0.25f) * S, 5, 8, wc);
            w.Ellipsoid(new Vector3(0f, -radii.y * 0.18f, -radii.z * 0.34f), new Vector3(0.032f, 0.11f, 0.18f) * S, 4, 7, wcTip);
            parts.Wing = w.BuildSmooth("BirdWing_" + name, 0.0005f, 55f);
            parts.WingPivots = new[] { bc + new Vector3(-radii.x * 0.90f, radii.y * 0.24f, 0f), bc + new Vector3(radii.x * 0.90f, radii.y * 0.24f, 0f) };

            // Dummy tail pivot (main feathers are sculpted onto the body)
            var tDummy = new MeshBuilder();
            tDummy.Ellipsoid(Vector3.zero, Vector3.one * S * 0.01f, 2, 4, tDummy.Col(coat));
            parts.Tail = tDummy.Build("BirdTail_" + name);
            parts.TailPivot = bc + new Vector3(0f, radii.y * 0.3f, -radii.z);
            return parts;
        }
    }
}
