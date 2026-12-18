using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.UI
{
    /// <summary>
    /// Stage 17: procedural icons for every power, miracle, command, need, skill, profession and resource.
    /// Each icon is painted once at runtime into a 64x64 texture from a few anti-aliased shapes (signed distance
    /// coverage, so edges are smooth at any UI scale) with a soft dark outline for contrast, then cached.
    /// Coordinates of the shapes are 0..1 with y pointing down, like the GUI.
    /// </summary>
    public static class Icons
    {
        const int N = 96;
        static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        public static Texture2D Get(string key)
        {
            if (string.IsNullOrEmpty(key)) key = "dot";
            if (Cache.TryGetValue(key, out var t) && t != null) return t;
            // Stage 83: Prefer hand-painted AAA PNG icons from Resources/Icons/<key> when bundled!
            var png = Resources.Load<Texture2D>("Icons/" + key);
            if (png != null)
            {
                Cache[key] = png;
                return png;
            }
            var c = new Canvas();
            Paint(c, key);
            t = c.ToTexture(key);
            Cache[key] = t;
            return t;
        }

        /// <summary>Draws an icon into r; dim greys it out (locked / unaffordable).</summary>
        public static void Draw(Rect r, string key, bool dim = false)
        {
            var old = GUI.color;
            if (dim) GUI.color = new Color(0.55f, 0.55f, 0.6f, 0.55f);
            GUI.DrawTexture(r, Get(key), ScaleMode.ScaleToFit, true);
            GUI.color = old;
        }

        /// <summary>A padlock in the corner of a locked button.</summary>
        public static void DrawLock(Rect button)
        {
            float s = Mathf.Min(20f, button.height * 0.45f);
            GUI.DrawTexture(new Rect(button.xMax - s - 2f, button.y + 2f, s, s), Get("lock"), ScaleMode.ScaleToFit, true);
        }

        /// <summary>
        /// Stage 17: a painted portrait for the villager card: shoulders in the person's clothes, skin tone, hair
        /// style and colour (grey in old age), beard for grown men, big eyes for children, pale when sick.
        /// stage: 0 child, 1 teen, 2 adult, 3 elder.
        /// </summary>
        public static Texture2D Portrait(VillageLife.Villagers.Appearance a, bool female, int stage, bool sick)
        {
            if (a == null) return Get("person");
            Color32 sk = a.Skin, hr = a.Hair, cl = a.Clothes;
            string key = "portrait_" + sk.r + "_" + sk.g + "_" + hr.r + "_" + hr.g + "_" + hr.b + "_" + cl.r + "_" + cl.g + "_" + cl.b + "_" + a.HairStyle + "_" + (female ? 1 : 0) + "_" + stage + "_" + (sick ? 1 : 0);
            if (Cache.TryGetValue(key, out var t) && t != null) return t;
            var c = new Canvas();
            Color skin = sick ? Color.Lerp(a.Skin, new Color(0.75f, 0.85f, 0.6f), 0.35f) : a.Skin;
            Color hair = stage >= 3 ? Color.Lerp(a.Hair, new Color(0.85f, 0.85f, 0.88f), 0.75f) : a.Hair;
            Color clothes = a.Clothes;
            Color shade = Color.Lerp(skin, Black, 0.25f);
            bool child = stage == 0;
            float hs = child ? 0.86f : 1f;   // head size
            float cy = child ? 0.46f : 0.42f;
            c.Circle(0.5f, 0.5f, 0.49f, Color.Lerp(clothes, new Color(0.12f, 0.14f, 0.18f), 0.7f));
            // shoulders and collar
            c.Ellipse(0.5f, 0.98f, 0.42f * (child ? 0.8f : 1f), 0.3f, clothes);
            c.Poly(Color.Lerp(clothes, Black, 0.25f), 0.42f, 0.7f, 0.58f, 0.7f, 0.5f, 0.84f);
            c.Rect(0.44f, 0.6f, 0.12f, 0.14f, shade);
            // hair behind the head
            if (a.HairStyle == 1 || (female && a.HairStyle != 3)) c.Ellipse(0.5f, cy + 0.12f * hs, 0.27f * hs, 0.32f * hs, hair);
            if (a.HairStyle == 2) { c.Line(0.27f, cy, 0.25f, cy + 0.36f, 0.08f, hair); c.Line(0.73f, cy, 0.75f, cy + 0.36f, 0.08f, hair); }
            // ears and head
            c.Circle(0.5f - 0.22f * hs, cy + 0.02f, 0.05f * hs, shade);
            c.Circle(0.5f + 0.22f * hs, cy + 0.02f, 0.05f * hs, shade);
            c.Ellipse(0.5f, cy, 0.21f * hs, 0.25f * hs, skin);
            // hair on top
            if (a.HairStyle != 3 || stage < 2)
            {
                c.Ellipse(0.5f, cy - 0.15f * hs, 0.22f * hs, 0.12f * hs, hair);
                c.Poly(hair, 0.29f, cy - 0.12f * hs, 0.36f, cy - 0.02f, 0.44f, cy - 0.12f * hs);
                c.Poly(hair, 0.71f, cy - 0.12f * hs, 0.64f, cy - 0.02f, 0.56f, cy - 0.12f * hs);
            }
            else c.Arc(0.5f, cy - 0.02f, 0.21f * hs, 0.05f, 150f, 210f, hair);   // bald with a fringe at the sides
            // beard for grown men
            if (!female && stage >= 2 && (a.HairStyle == 3 || (a.HairStyle + (int)(a.Skin.r * 10f)) % 2 == 0))
                c.Poly(hair, 0.32f, cy + 0.05f, 0.68f, cy + 0.05f, 0.62f, cy + 0.24f, 0.5f, cy + 0.3f, 0.38f, cy + 0.24f);
            // face
            float ey = cy + 0.01f, er = child ? 0.05f : 0.04f;
            c.Circle(0.42f, ey, er, White); c.Circle(0.58f, ey, er, White);
            c.Circle(0.42f, ey + 0.005f, er * 0.55f, new Color(0.2f, 0.25f, 0.35f)); c.Circle(0.58f, ey + 0.005f, er * 0.55f, new Color(0.2f, 0.25f, 0.35f));
            c.Line(0.37f, ey - 0.06f, 0.46f, ey - 0.065f, 0.02f, Color.Lerp(hair, Black, 0.3f));
            c.Line(0.54f, ey - 0.065f, 0.63f, ey - 0.06f, 0.02f, Color.Lerp(hair, Black, 0.3f));
            c.Line(0.5f, ey + 0.02f, 0.49f, ey + 0.08f, 0.025f, shade);
            c.Arc(0.5f, ey + 0.1f, 0.06f, 0.02f, 25f, 155f, new Color(0.55f, 0.22f, 0.2f));
            if (female || child) { c.Circle(0.37f, ey + 0.08f, 0.03f, new Color(1f, 0.55f, 0.55f, 0.45f)); c.Circle(0.63f, ey + 0.08f, 0.03f, new Color(1f, 0.55f, 0.55f, 0.45f)); }
            if (stage >= 3) { c.Line(0.36f, ey + 0.05f, 0.4f, ey + 0.06f, 0.012f, shade); c.Line(0.6f, ey + 0.06f, 0.64f, ey + 0.05f, 0.012f, shade); }
            t = c.ToTexture(key);
            Cache[key] = t;
            return t;
        }

        // ---------------------------------------------------------------- palette

        static readonly Color Skin = new Color(0.98f, 0.8f, 0.62f), Blue = new Color(0.35f, 0.6f, 1f), Pink = new Color(1f, 0.5f, 0.72f),
            Green = new Color(0.35f, 0.85f, 0.4f), DarkGreen = new Color(0.18f, 0.55f, 0.22f), Gold = new Color(1f, 0.83f, 0.25f),
            Orange = new Color(1f, 0.55f, 0.15f), Red = new Color(0.92f, 0.22f, 0.18f), Brown = new Color(0.6f, 0.4f, 0.22f),
            DarkBrown = new Color(0.38f, 0.24f, 0.12f), Grey = new Color(0.62f, 0.64f, 0.68f), DarkGrey = new Color(0.35f, 0.36f, 0.4f),
            White = new Color(0.97f, 0.97f, 1f), Water = new Color(0.3f, 0.62f, 1f), Purple = new Color(0.62f, 0.35f, 0.85f),
            Yellow = new Color(1f, 0.95f, 0.35f), Wheat = new Color(0.95f, 0.78f, 0.35f), Cloud = new Color(0.82f, 0.85f, 0.9f), Black = new Color(0.1f, 0.1f, 0.12f);

        // ---------------------------------------------------------------- catalogue

        static void Paint(Canvas c, string key)
        {
            switch (key)
            {
                // people and life
                case "man": Person(c, 0.5f, Blue, false); break;
                case "woman": Person(c, 0.5f, Pink, true); break;
                case "person": Person(c, 0.5f, Grey, false); break;
                case "child": Person(c, 0.5f, Green, false, 0.75f); break;
                case "fertility": Heart(c, 0.5f, 0.45f, 0.36f, Pink); c.Circle(0.5f, 0.46f, 0.1f, Skin); break;
                case "grow": Person(c, 0.4f, Green, false, 0.7f); Arrow(c, 0.78f, 0.82f, 0.78f, 0.18f, Gold); break;
                case "heal": c.Circle(0.5f, 0.5f, 0.42f, White); c.Rect(0.42f, 0.2f, 0.16f, 0.6f, Green); c.Rect(0.2f, 0.42f, 0.6f, 0.16f, Green); break;
                case "festival": Campfire(c); c.Star(0.2f, 0.22f, 0.1f, 0.04f, 5, Gold); c.Star(0.82f, 0.2f, 0.08f, 0.035f, 5, Pink); break;
                case "resurrect": Rays(c, 0.5f, 0.5f, 0.3f, 0.46f, 12, Gold); c.Rect(0.44f, 0.18f, 0.12f, 0.66f, White); c.Rect(0.28f, 0.34f, 0.44f, 0.11f, White); break;
                case "health": Heart(c, 0.5f, 0.5f, 0.4f, Red); break;
                case "happiness": c.Circle(0.5f, 0.5f, 0.4f, Gold); c.Circle(0.37f, 0.42f, 0.05f, Black); c.Circle(0.63f, 0.42f, 0.05f, Black); c.Arc(0.5f, 0.52f, 0.2f, 0.05f, 20f, 160f, Black); break;
                case "matchmake": Heart(c, 0.38f, 0.48f, 0.26f, Pink); Heart(c, 0.62f, 0.52f, 0.26f, Red); break;
                // gifts and help
                case "food": case "eat": case "need_food": Apple(c); break;
                case "bread": c.Ellipse(0.5f, 0.56f, 0.4f, 0.24f, Wheat); c.Line(0.32f, 0.5f, 0.4f, 0.62f, 0.04f, Brown); c.Line(0.47f, 0.47f, 0.55f, 0.62f, 0.04f, Brown); c.Line(0.62f, 0.47f, 0.69f, 0.6f, 0.04f, Brown); break;
                case "wood": case "res_wood": Logs(c); break;
                case "harvest": case "res_berries": case "skill_gathering": case "prof_gatherer": Berries(c); break;
                case "rain": Cloud3(c, 0.5f, 0.38f, Cloud); for (int i = 0; i < 3; i++) c.Line(0.32f + i * 0.17f, 0.62f, 0.27f + i * 0.17f, 0.82f, 0.05f, Water); break;
                case "inspire": c.Star(0.5f, 0.52f, 0.42f, 0.18f, 5, Gold); break;
                case "enlighten": Rays(c, 0.5f, 0.4f, 0.28f, 0.44f, 9, Yellow); c.Circle(0.5f, 0.42f, 0.22f, Yellow); c.Rect(0.4f, 0.62f, 0.2f, 0.16f, Grey); break;
                case "forest": Tree(c, 0.34f, 0.85f, 0.26f, DarkGreen); Tree(c, 0.64f, 0.88f, 0.32f, Green); break;
                // buildings
                case "hut": House(c, Brown, Red); break;
                case "store": c.Rect(0.18f, 0.3f, 0.64f, 0.54f, Brown); c.Line(0.2f, 0.32f, 0.8f, 0.82f, 0.06f, DarkBrown); c.Line(0.8f, 0.32f, 0.2f, 0.82f, 0.06f, DarkBrown); c.Rect(0.14f, 0.24f, 0.72f, 0.09f, DarkBrown); break;
                case "farm": c.Rect(0.14f, 0.48f, 0.72f, 0.38f, Brown); for (int i = 0; i < 4; i++) c.Line(0.2f + i * 0.2f, 0.82f, 0.24f + i * 0.17f, 0.52f, 0.05f, Green); c.Circle(0.75f, 0.24f, 0.12f, Gold); break;
                case "well": c.Rect(0.24f, 0.56f, 0.52f, 0.3f, Grey); c.Rect(0.26f, 0.28f, 0.06f, 0.3f, DarkBrown); c.Rect(0.68f, 0.28f, 0.06f, 0.3f, DarkBrown); c.Poly(Red, 0.16f, 0.32f, 0.5f, 0.12f, 0.84f, 0.32f); c.Rect(0.44f, 0.36f, 0.12f, 0.12f, Brown); break;
                case "pen": for (int i = 0; i < 4; i++) c.Rect(0.16f + i * 0.21f, 0.3f, 0.07f, 0.55f, Brown); c.Rect(0.12f, 0.42f, 0.76f, 0.07f, Wheat); c.Rect(0.12f, 0.64f, 0.76f, 0.07f, Wheat); break;
                case "tower": c.Rect(0.32f, 0.3f, 0.36f, 0.58f, Grey); for (int i = 0; i < 3; i++) c.Rect(0.3f + i * 0.15f, 0.16f, 0.1f, 0.16f, Grey); c.Rect(0.45f, 0.5f, 0.1f, 0.16f, Black); break;
                case "workshop": case "build": case "skill_building": case "prof_builder": Hammer(c); break;
                case "granary": c.Ellipse(0.5f, 0.58f, 0.28f, 0.3f, Orange); c.Rect(0.38f, 0.2f, 0.24f, 0.14f, Orange); c.Rect(0.33f, 0.16f, 0.34f, 0.07f, Brown); c.Line(0.28f, 0.6f, 0.72f, 0.6f, 0.04f, DarkBrown); break;
                case "shrine": Rays(c, 0.5f, 0.3f, 0.12f, 0.24f, 8, Gold); c.Poly(Gold, 0.18f, 0.44f, 0.5f, 0.26f, 0.82f, 0.44f); for (int i = 0; i < 3; i++) c.Rect(0.24f + i * 0.21f, 0.46f, 0.1f, 0.34f, White); c.Rect(0.16f, 0.8f, 0.68f, 0.08f, Grey); break;
                case "smithy": c.Poly(DarkGrey, 0.18f, 0.42f, 0.82f, 0.42f, 0.66f, 0.56f, 0.62f, 0.72f, 0.74f, 0.84f, 0.26f, 0.84f, 0.38f, 0.72f, 0.34f, 0.56f); c.Star(0.62f, 0.24f, 0.13f, 0.05f, 4, Orange); break;
                case "tavern": c.Rect(0.24f, 0.32f, 0.4f, 0.52f, Wheat); c.Ring(0.7f, 0.56f, 0.13f, 0.06f, Wheat); c.Cloud(0.44f, 0.3f, 0.2f, White); break;
                case "barn": c.Poly(Red, 0.14f, 0.86f, 0.14f, 0.42f, 0.5f, 0.16f, 0.86f, 0.42f, 0.86f, 0.86f); c.Rect(0.36f, 0.52f, 0.28f, 0.34f, White); c.Line(0.38f, 0.54f, 0.62f, 0.84f, 0.04f, Red); c.Line(0.62f, 0.54f, 0.38f, 0.84f, 0.04f, Red); break;
                // the planet
                case "raise": c.Poly(Brown, 0.08f, 0.88f, 0.3f, 0.56f, 0.5f, 0.5f, 0.7f, 0.56f, 0.92f, 0.88f); Arrow(c, 0.5f, 0.46f, 0.5f, 0.1f, Gold); break;
                case "lower": c.Poly(Brown, 0.08f, 0.5f, 0.3f, 0.78f, 0.5f, 0.84f, 0.7f, 0.78f, 0.92f, 0.5f, 0.92f, 0.9f, 0.08f, 0.9f); Arrow(c, 0.5f, 0.1f, 0.5f, 0.6f, Gold); break;
                case "flatten": c.Rect(0.08f, 0.66f, 0.84f, 0.22f, Brown); c.Rect(0.08f, 0.62f, 0.84f, 0.06f, Green); Arrow(c, 0.1f, 0.36f, 0.44f, 0.36f, Gold); Arrow(c, 0.9f, 0.36f, 0.56f, 0.36f, Gold); break;
                case "lake": case "drink": case "need_water": case "res_water": c.Ellipse(0.5f, 0.6f, 0.4f, 0.24f, Green); c.Ellipse(0.5f, 0.6f, 0.33f, 0.18f, Water); c.Arc(0.4f, 0.6f, 0.08f, 0.03f, 200f, 340f, White); c.Arc(0.6f, 0.64f, 0.08f, 0.03f, 200f, 340f, White); if (key != "lake") { c.Clear(); Drop(c, 0.5f, 0.5f, 0.32f, Water); } break;
                case "mountain": c.Poly(DarkGrey, 0.06f, 0.88f, 0.42f, 0.18f, 0.94f, 0.88f); c.Poly(White, 0.32f, 0.38f, 0.42f, 0.18f, 0.53f, 0.4f, 0.46f, 0.36f, 0.4f, 0.42f); c.Poly(Grey, 0.5f, 0.88f, 0.7f, 0.42f, 0.94f, 0.88f); break;
                case "meteor": Meteor(c, Orange); break;
                case "lightning": Bolt(c, Yellow); break;
                case "warm": Rays(c, 0.5f, 0.5f, 0.3f, 0.46f, 10, Orange); c.Circle(0.5f, 0.5f, 0.25f, Gold); break;
                case "cool": for (int i = 0; i < 3; i++) { float a = i * Mathf.PI / 3f; c.Line(0.5f + Mathf.Cos(a) * 0.38f, 0.5f + Mathf.Sin(a) * 0.38f, 0.5f - Mathf.Cos(a) * 0.38f, 0.5f - Mathf.Sin(a) * 0.38f, 0.06f, Cloud); } c.Circle(0.5f, 0.5f, 0.08f, White); break;
                case "fertile": c.Poly(Green, 0.2f, 0.8f, 0.3f, 0.36f, 0.78f, 0.22f, 0.66f, 0.66f); c.Line(0.22f, 0.8f, 0.6f, 0.4f, 0.03f, DarkGreen); Drop(c, 0.72f, 0.66f, 0.16f, Water); break;
                // wrath
                case "strike": Person(c, 0.55f, Grey, false); Bolt(c, Yellow, 0.3f); break;
                case "meteorstrike": Meteor(c, Red); c.Poly(Orange, 0.1f, 0.9f, 0.2f, 0.74f, 0.3f, 0.84f, 0.38f, 0.7f, 0.46f, 0.9f); break;
                case "fire": Flame(c, 0.5f, 0.5f, 1f); break;
                case "plague": Skull(c, new Color(0.7f, 0.9f, 0.55f)); break;
                case "drought": c.Rect(0.1f, 0.6f, 0.8f, 0.3f, Wheat); c.Line(0.2f, 0.62f, 0.35f, 0.78f, 0.03f, DarkBrown); c.Line(0.35f, 0.78f, 0.3f, 0.9f, 0.03f, DarkBrown); c.Line(0.55f, 0.6f, 0.62f, 0.74f, 0.03f, DarkBrown); c.Line(0.62f, 0.74f, 0.8f, 0.82f, 0.03f, DarkBrown); c.Circle(0.5f, 0.3f, 0.16f, Orange); break;
                case "earthquake": c.Rect(0.08f, 0.56f, 0.84f, 0.34f, Brown); c.Poly(Black, 0.46f, 0.56f, 0.56f, 0.56f, 0.5f, 0.68f, 0.6f, 0.76f, 0.48f, 0.9f, 0.52f, 0.76f, 0.42f, 0.68f); for (int i = 0; i < 3; i++) c.Arc(0.5f, 0.42f, 0.14f + i * 0.1f, 0.03f, 200f, 340f, Orange); break;
                case "wolves": Wolf(c); break;
                case "bear": c.Circle(0.28f, 0.28f, 0.12f, Brown); c.Circle(0.72f, 0.28f, 0.12f, Brown); c.Circle(0.5f, 0.55f, 0.33f, Brown); c.Ellipse(0.5f, 0.66f, 0.15f, 0.11f, Wheat); c.Circle(0.5f, 0.62f, 0.05f, Black); c.Circle(0.38f, 0.48f, 0.04f, Black); c.Circle(0.62f, 0.48f, 0.04f, Black); break;
                case "curse": c.Ellipse(0.5f, 0.5f, 0.42f, 0.26f, Purple); c.Circle(0.5f, 0.5f, 0.16f, White); c.Circle(0.5f, 0.5f, 0.08f, Black); break;
                case "trial": Shield(c, Orange); c.Rect(0.46f, 0.3f, 0.08f, 0.26f, White); c.Circle(0.5f, 0.66f, 0.05f, White); break;
                // commands, needs
                case "sleep": case "need_sleep": c.Circle(0.48f, 0.5f, 0.34f, Yellow); c.Erase(0.62f, 0.4f, 0.3f); c.Star(0.78f, 0.22f, 0.08f, 0.03f, 4, White); break;
                case "rest": case "need_rest": c.Rect(0.3f, 0.24f, 0.14f, 0.52f, Green); c.Rect(0.56f, 0.24f, 0.14f, 0.52f, Green); break;
                case "socialize": case "need_social": c.Cloud(0.4f, 0.4f, 0.28f, White); c.Cloud(0.64f, 0.62f, 0.22f, Blue); break;
                case "need_safety": Shield(c, Blue); break;
                case "celebrate": c.Star(0.36f, 0.4f, 0.22f, 0.09f, 5, Gold); c.Star(0.7f, 0.62f, 0.16f, 0.07f, 5, Pink); c.Circle(0.3f, 0.76f, 0.05f, Green); c.Circle(0.76f, 0.24f, 0.05f, Blue); break;
                case "work": case "skill_woodcutting": case "prof_woodcutter": Axe(c); break;
                case "explore": case "prof_explorer": c.Circle(0.5f, 0.5f, 0.4f, Wheat); c.Circle(0.5f, 0.5f, 0.32f, White); c.Poly(Red, 0.5f, 0.16f, 0.58f, 0.5f, 0.42f, 0.5f); c.Poly(DarkGrey, 0.5f, 0.84f, 0.58f, 0.5f, 0.42f, 0.5f); break;
                case "study": case "prof_scholar": Book(c); break;
                case "play": c.Circle(0.5f, 0.52f, 0.34f, Red); c.Arc(0.5f, 0.52f, 0.34f, 0.06f, 150f, 210f, White); c.Line(0.2f, 0.4f, 0.8f, 0.62f, 0.06f, White); break;
                case "tame": Paw(c, Brown); Heart(c, 0.76f, 0.24f, 0.18f, Pink); break;
                case "hunt": case "prof_hunter": c.Line(0.2f, 0.8f, 0.76f, 0.24f, 0.05f, Brown); c.Poly(Grey, 0.84f, 0.16f, 0.62f, 0.24f, 0.76f, 0.38f); c.Poly(Red, 0.2f, 0.8f, 0.16f, 0.66f, 0.3f, 0.7f); break;
                case "herd": case "prof_herder": Sheep(c); break;
                case "fight": Sword(c); break;
                case "pray": Rays(c, 0.5f, 0.32f, 0.12f, 0.24f, 7, Gold); c.Poly(Skin, 0.5f, 0.3f, 0.66f, 0.84f, 0.34f, 0.84f); c.Line(0.5f, 0.34f, 0.5f, 0.82f, 0.02f, DarkBrown); break;
                case "follow": c.Ellipse(0.5f, 0.5f, 0.42f, 0.24f, White); c.Circle(0.5f, 0.5f, 0.16f, Blue); c.Circle(0.5f, 0.5f, 0.07f, Black); break;
                case "possess": c.Poly(White, 0.24f, 0.86f, 0.24f, 0.42f, 0.5f, 0.14f, 0.76f, 0.42f, 0.76f, 0.86f, 0.64f, 0.76f, 0.5f, 0.86f, 0.36f, 0.76f); c.Circle(0.42f, 0.44f, 0.05f, Black); c.Circle(0.58f, 0.44f, 0.05f, Black); break;
                case "focus": c.Ring(0.5f, 0.5f, 0.36f, 0.06f, White); c.Ring(0.5f, 0.5f, 0.18f, 0.05f, Red); c.Circle(0.5f, 0.5f, 0.05f, Red); break;
                case "stop": c.Rect(0.24f, 0.24f, 0.52f, 0.52f, Red); break;
                case "close": c.Line(0.24f, 0.24f, 0.76f, 0.76f, 0.1f, Red); c.Line(0.76f, 0.24f, 0.24f, 0.76f, 0.1f, Red); break;
                case "home": House(c, Wheat, Brown); break;
                case "goto": c.Poly(Red, 0.5f, 0.9f, 0.24f, 0.46f, 0.5f, 0.12f, 0.76f, 0.46f); c.Circle(0.5f, 0.4f, 0.11f, White); break;
                // resources, skills, professions
                case "res_fish": case "skill_fishing": case "prof_fisher": Fish(c); break;
                case "res_stone": case "prof_miner": c.Poly(Grey, 0.12f, 0.8f, 0.24f, 0.46f, 0.5f, 0.34f, 0.72f, 0.5f, 0.88f, 0.8f); c.Poly(DarkGrey, 0.5f, 0.34f, 0.62f, 0.62f, 0.88f, 0.8f, 0.72f, 0.5f); if (key == "prof_miner") { c.Line(0.3f, 0.2f, 0.7f, 0.34f, 0.05f, Grey); c.Line(0.5f, 0.26f, 0.42f, 0.6f, 0.05f, Brown); } break;
                case "prof_none": Person(c, 0.5f, Grey, false); break;
                case "prof_healer": c.Circle(0.5f, 0.5f, 0.4f, White); c.Rect(0.42f, 0.2f, 0.16f, 0.6f, Red); c.Rect(0.2f, 0.42f, 0.6f, 0.16f, Red); break;
                // miracles in a human body
                case "calm": c.Ellipse(0.48f, 0.54f, 0.26f, 0.16f, White); c.Circle(0.72f, 0.4f, 0.12f, White); c.Poly(Gold, 0.82f, 0.38f, 0.94f, 0.42f, 0.82f, 0.46f); c.Poly(White, 0.3f, 0.5f, 0.1f, 0.3f, 0.5f, 0.44f); c.Line(0.66f, 0.62f, 0.86f, 0.7f, 0.03f, Green); break;
                case "sermon": c.Cloud(0.5f, 0.42f, 0.32f, White); Rays(c, 0.5f, 0.42f, 0.36f, 0.48f, 10, Gold); c.Rect(0.36f, 0.36f, 0.28f, 0.05f, DarkGrey); c.Rect(0.36f, 0.46f, 0.2f, 0.05f, DarkGrey); break;
                case "lock": c.Ring(0.5f, 0.38f, 0.17f, 0.07f, Grey); c.Rect(0.26f, 0.42f, 0.48f, 0.42f, Gold); c.Circle(0.5f, 0.58f, 0.06f, DarkBrown); c.Rect(0.47f, 0.6f, 0.06f, 0.14f, DarkBrown); break;
                case "faith": Rays(c, 0.5f, 0.5f, 0.22f, 0.42f, 12, Gold); c.Circle(0.5f, 0.5f, 0.2f, Yellow); break;
                // Stage 18: food kinds
                case "food_wheat": for (int i = 0; i < 3; i++) { float x = 0.32f + i * 0.18f; c.Line(x, 0.9f, x + 0.04f, 0.35f, 0.035f, Wheat); for (int k = 0; k < 4; k++) c.Ellipse(x + 0.04f + (k % 2 == 0 ? -0.04f : 0.04f), 0.18f + k * 0.07f, 0.035f, 0.05f, Gold); } break;
                case "food_rice": c.Ellipse(0.5f, 0.7f, 0.36f, 0.16f, new Color(0.55f, 0.4f, 0.25f)); c.Ellipse(0.5f, 0.6f, 0.3f, 0.12f, White); for (int i = 0; i < 5; i++) c.Ellipse(0.32f + i * 0.09f, 0.52f - (i % 2) * 0.04f, 0.04f, 0.025f, Cloud); break;
                case "food_flour": c.Poly(White, 0.26f, 0.88f, 0.22f, 0.4f, 0.34f, 0.2f, 0.66f, 0.2f, 0.78f, 0.4f, 0.74f, 0.88f); c.Line(0.34f, 0.24f, 0.66f, 0.24f, 0.05f, Brown); c.Rect(0.36f, 0.52f, 0.28f, 0.14f, Wheat); break;
                case "food_bread": c.Ellipse(0.5f, 0.56f, 0.4f, 0.24f, new Color(0.82f, 0.55f, 0.26f)); c.Line(0.32f, 0.5f, 0.4f, 0.62f, 0.04f, DarkBrown); c.Line(0.47f, 0.47f, 0.55f, 0.62f, 0.04f, DarkBrown); c.Line(0.62f, 0.47f, 0.69f, 0.6f, 0.04f, DarkBrown); break;
                case "food_potato": c.Ellipse(0.42f, 0.56f, 0.26f, 0.2f, new Color(0.75f, 0.58f, 0.36f)); c.Ellipse(0.66f, 0.62f, 0.18f, 0.15f, new Color(0.68f, 0.52f, 0.32f)); c.Circle(0.36f, 0.5f, 0.025f, DarkBrown); c.Circle(0.48f, 0.62f, 0.025f, DarkBrown); break;
                case "food_carrot": c.Poly(Orange, 0.3f, 0.3f, 0.5f, 0.3f, 0.78f, 0.88f); c.Line(0.4f, 0.3f, 0.3f, 0.1f, 0.05f, Green); c.Line(0.42f, 0.3f, 0.48f, 0.08f, 0.05f, Green); c.Line(0.45f, 0.3f, 0.62f, 0.14f, 0.05f, Green); break;
                case "food_cabbage": c.Circle(0.5f, 0.55f, 0.36f, new Color(0.42f, 0.66f, 0.38f)); c.Circle(0.5f, 0.55f, 0.25f, new Color(0.62f, 0.82f, 0.48f)); c.Arc(0.5f, 0.55f, 0.15f, 0.03f, 200f, 340f, DarkGreen); break;
                case "food_beet": c.Circle(0.5f, 0.62f, 0.26f, new Color(0.58f, 0.12f, 0.25f)); c.Poly(new Color(0.58f, 0.12f, 0.25f), 0.42f, 0.84f, 0.58f, 0.84f, 0.5f, 0.96f); c.Ellipse(0.42f, 0.26f, 0.08f, 0.16f, Green); c.Ellipse(0.58f, 0.24f, 0.08f, 0.16f, DarkGreen); break;
                case "food_onion": c.Circle(0.5f, 0.62f, 0.28f, new Color(0.88f, 0.72f, 0.45f)); c.Poly(new Color(0.88f, 0.72f, 0.45f), 0.4f, 0.4f, 0.6f, 0.4f, 0.5f, 0.18f); c.Line(0.5f, 0.2f, 0.5f, 0.06f, 0.04f, Green); c.Arc(0.5f, 0.62f, 0.18f, 0.02f, 240f, 300f, Brown); break;
                case "food_fruit": c.Circle(0.4f, 0.58f, 0.22f, Red); c.Circle(0.64f, 0.6f, 0.2f, new Color(0.85f, 0.8f, 0.3f)); c.Line(0.4f, 0.36f, 0.44f, 0.24f, 0.03f, DarkBrown); c.Ellipse(0.52f, 0.24f, 0.08f, 0.04f, Green); break;
                case "food_berries": Berries(c); break;
                case "food_meat": c.Ellipse(0.46f, 0.56f, 0.32f, 0.24f, new Color(0.8f, 0.3f, 0.28f)); c.Ellipse(0.46f, 0.56f, 0.18f, 0.12f, new Color(0.95f, 0.75f, 0.7f)); c.Line(0.7f, 0.42f, 0.88f, 0.24f, 0.06f, White); c.Circle(0.9f, 0.22f, 0.05f, White); break;
                case "food_fish": Fish(c); break;
                case "food_milk": c.Poly(White, 0.32f, 0.88f, 0.32f, 0.4f, 0.4f, 0.24f, 0.6f, 0.24f, 0.68f, 0.4f, 0.68f, 0.88f); c.Rect(0.38f, 0.14f, 0.24f, 0.1f, Brown); c.Rect(0.32f, 0.55f, 0.36f, 0.14f, Blue); break;
                case "food_cheese": c.Poly(Gold, 0.12f, 0.72f, 0.88f, 0.42f, 0.88f, 0.72f); c.Poly(Yellow, 0.12f, 0.72f, 0.88f, 0.72f, 0.88f, 0.84f, 0.12f, 0.84f); c.Circle(0.6f, 0.62f, 0.05f, Wheat); c.Circle(0.76f, 0.56f, 0.04f, Wheat); break;
                case "food_eggs": c.Ellipse(0.38f, 0.58f, 0.18f, 0.24f, new Color(0.97f, 0.93f, 0.84f)); c.Ellipse(0.64f, 0.62f, 0.16f, 0.22f, new Color(0.9f, 0.78f, 0.6f)); break;
                case "food_honey": c.Poly(Orange, 0.3f, 0.88f, 0.26f, 0.42f, 0.74f, 0.42f, 0.7f, 0.88f); c.Rect(0.28f, 0.3f, 0.44f, 0.12f, White); c.Line(0.5f, 0.12f, 0.5f, 0.3f, 0.04f, Brown); c.Ellipse(0.5f, 0.66f, 0.14f, 0.1f, Yellow); break;
                case "food_smokedmeat": c.Ellipse(0.46f, 0.56f, 0.32f, 0.24f, new Color(0.5f, 0.24f, 0.16f)); c.Line(0.7f, 0.42f, 0.88f, 0.24f, 0.06f, White); for (int i = 0; i < 3; i++) c.Arc(0.3f + i * 0.14f, 0.2f, 0.06f, 0.025f, 180f, 360f, Grey); break;
                case "food_smokedfish": c.Ellipse(0.46f, 0.56f, 0.3f, 0.17f, new Color(0.75f, 0.55f, 0.3f)); c.Poly(new Color(0.75f, 0.55f, 0.3f), 0.72f, 0.56f, 0.92f, 0.36f, 0.92f, 0.76f); for (int i = 0; i < 3; i++) c.Arc(0.3f + i * 0.14f, 0.2f, 0.06f, 0.025f, 180f, 360f, Grey); break;
                // Stage 27: mushrooms, nuts, herbs and garden fruit; the garden, races, statues, the missing
                case "food_mushrooms": c.Rect(0.42f, 0.5f, 0.16f, 0.36f, new Color(0.95f, 0.92f, 0.84f)); c.Ellipse(0.5f, 0.46f, 0.36f, 0.18f, new Color(0.55f, 0.34f, 0.18f)); c.Circle(0.4f, 0.42f, 0.04f, new Color(0.75f, 0.55f, 0.35f)); break;
                case "food_nuts": c.Ellipse(0.4f, 0.6f, 0.2f, 0.22f, new Color(0.62f, 0.42f, 0.22f)); c.Ellipse(0.64f, 0.56f, 0.17f, 0.19f, new Color(0.52f, 0.34f, 0.18f)); c.Ellipse(0.4f, 0.4f, 0.14f, 0.06f, Green); break;
                case "food_herbs": for (int i = 0; i < 4; i++) { float x = 0.3f + i * 0.13f; c.Line(x, 0.9f, x + 0.03f, 0.3f, 0.04f, Green); c.Circle(x + 0.03f, 0.26f, 0.06f, i % 2 == 0 ? Yellow : Cloud); } break;
                case "food_cherries": c.Circle(0.36f, 0.7f, 0.15f, new Color(0.8f, 0.1f, 0.15f)); c.Circle(0.64f, 0.72f, 0.15f, new Color(0.8f, 0.1f, 0.15f)); c.Line(0.36f, 0.56f, 0.52f, 0.2f, 0.03f, DarkBrown); c.Line(0.64f, 0.58f, 0.52f, 0.2f, 0.03f, DarkBrown); c.Ellipse(0.6f, 0.2f, 0.1f, 0.05f, Green); break;
                case "food_plums": c.Ellipse(0.42f, 0.6f, 0.2f, 0.24f, new Color(0.35f, 0.2f, 0.5f)); c.Ellipse(0.64f, 0.62f, 0.17f, 0.21f, new Color(0.45f, 0.25f, 0.55f)); c.Line(0.42f, 0.36f, 0.46f, 0.22f, 0.03f, DarkBrown); break;
                case "food_pears": c.Circle(0.5f, 0.68f, 0.24f, new Color(0.82f, 0.8f, 0.35f)); c.Circle(0.5f, 0.42f, 0.14f, new Color(0.82f, 0.8f, 0.35f)); c.Line(0.5f, 0.28f, 0.53f, 0.14f, 0.03f, DarkBrown); c.Ellipse(0.6f, 0.16f, 0.08f, 0.04f, Green); break;
                case "garden": c.Rect(0.47f, 0.55f, 0.06f, 0.35f, DarkBrown); c.Circle(0.5f, 0.42f, 0.28f, Green); c.Circle(0.4f, 0.4f, 0.05f, new Color(0.85f, 0.15f, 0.15f)); c.Circle(0.6f, 0.36f, 0.05f, new Color(0.85f, 0.15f, 0.15f)); c.Circle(0.52f, 0.52f, 0.05f, new Color(0.85f, 0.15f, 0.15f)); c.Line(0.1f, 0.9f, 0.9f, 0.9f, 0.04f, DarkBrown); break;
                case "race": c.Circle(0.5f, 0.3f, 0.16f, Skin); c.Poly(Blue, 0.28f, 0.9f, 0.34f, 0.5f, 0.66f, 0.5f, 0.72f, 0.9f); c.Poly(Gold, 0.36f, 0.2f, 0.4f, 0.06f, 0.44f, 0.18f); c.Poly(Gold, 0.64f, 0.2f, 0.6f, 0.06f, 0.56f, 0.18f); break;
                case "statue": c.Rect(0.3f, 0.78f, 0.4f, 0.14f, Grey); c.Circle(0.5f, 0.24f, 0.1f, Cloud); c.Poly(Cloud, 0.4f, 0.76f, 0.42f, 0.38f, 0.58f, 0.38f, 0.6f, 0.76f); c.Line(0.58f, 0.42f, 0.72f, 0.16f, 0.04f, Cloud); break;
                case "missing": c.Circle(0.5f, 0.34f, 0.16f, Grey); c.Poly(Grey, 0.28f, 0.9f, 0.34f, 0.54f, 0.66f, 0.54f, 0.72f, 0.9f); c.Line(0.62f, 0.2f, 0.84f, 0.06f, 0.04f, Yellow); c.Circle(0.84f, 0.06f, 0.04f, Yellow); break;
                case "food_driedfruit": for (int i = 0; i < 5; i++) c.Ellipse(0.24f + (i % 3) * 0.26f, 0.42f + (i / 3) * 0.24f, 0.11f, 0.08f, new Color(0.62f, 0.38f, 0.2f)); break;
                case "food_jam": c.Poly(new Color(0.6f, 0.12f, 0.25f), 0.3f, 0.88f, 0.26f, 0.42f, 0.74f, 0.42f, 0.7f, 0.88f); c.Rect(0.26f, 0.3f, 0.48f, 0.12f, Red); c.Rect(0.36f, 0.56f, 0.28f, 0.16f, White); break;
                case "food_butter": c.Poly(Yellow, 0.14f, 0.6f, 0.36f, 0.42f, 0.86f, 0.42f, 0.86f, 0.72f, 0.64f, 0.84f, 0.14f, 0.84f); c.Poly(Gold, 0.14f, 0.6f, 0.64f, 0.6f, 0.64f, 0.84f, 0.14f, 0.84f); break;
                // Stage 18: buildings of the food economy, fate of a person
                case "windmill": c.Poly(Grey, 0.36f, 0.9f, 0.42f, 0.42f, 0.58f, 0.42f, 0.64f, 0.9f); c.Poly(Wheat, 0.38f, 0.44f, 0.5f, 0.3f, 0.62f, 0.44f); for (int i = 0; i < 4; i++) { float a = 0.6f + i * Mathf.PI * 0.5f; c.Line(0.5f, 0.38f, 0.5f + Mathf.Cos(a) * 0.36f, 0.38f + Mathf.Sin(a) * 0.36f, 0.07f, White); } c.Circle(0.5f, 0.38f, 0.05f, Brown); break;
                case "bakery": c.Ellipse(0.5f, 0.6f, 0.38f, 0.3f, new Color(0.66f, 0.36f, 0.26f)); c.Ellipse(0.5f, 0.68f, 0.16f, 0.12f, Orange); c.Ellipse(0.5f, 0.26f, 0.26f, 0.12f, new Color(0.82f, 0.55f, 0.26f)); break;
                case "dairy": c.Poly(Grey, 0.18f, 0.88f, 0.2f, 0.36f, 0.3f, 0.24f, 0.44f, 0.24f, 0.52f, 0.36f, 0.54f, 0.88f); c.Poly(Gold, 0.46f, 0.84f, 0.9f, 0.6f, 0.9f, 0.84f); break;
                case "smokehouse": c.Rect(0.24f, 0.46f, 0.52f, 0.42f, Brown); c.Poly(DarkGrey, 0.16f, 0.5f, 0.5f, 0.28f, 0.84f, 0.5f); for (int i = 0; i < 3; i++) c.Circle(0.5f + i * 0.08f, 0.2f - i * 0.06f, 0.06f + i * 0.02f, Cloud); break;
                case "apiary": c.Rect(0.24f, 0.36f, 0.52f, 0.5f, Gold); c.Rect(0.2f, 0.28f, 0.6f, 0.1f, Brown); c.Rect(0.24f, 0.56f, 0.52f, 0.04f, Brown); c.Rect(0.42f, 0.74f, 0.16f, 0.06f, Black); c.Ellipse(0.78f, 0.2f, 0.08f, 0.06f, Yellow); c.Line(0.74f, 0.2f, 0.82f, 0.2f, 0.025f, Black); break;
                case "pantry": c.Poly(new Color(0.6f, 0.12f, 0.25f), 0.12f, 0.88f, 0.1f, 0.5f, 0.42f, 0.5f, 0.4f, 0.88f); c.Rect(0.1f, 0.42f, 0.32f, 0.08f, White); for (int i = 0; i < 3; i++) c.Ellipse(0.66f, 0.3f + i * 0.2f, 0.16f, 0.07f, new Color(0.62f, 0.38f, 0.2f)); break;
                case "flowers": for (int i = 0; i < 3; i++) { float x = 0.26f + i * 0.24f; c.Line(x, 0.9f, x, 0.48f, 0.035f, Green); Color pc = i == 0 ? Pink : i == 1 ? Gold : Purple; for (int k = 0; k < 5; k++) { float a = k * Mathf.PI * 0.4f; c.Circle(x + Mathf.Cos(a) * 0.07f, 0.4f + Mathf.Sin(a) * 0.07f, 0.055f, pc); } c.Circle(x, 0.4f, 0.04f, Yellow); } break;
                case "money": c.Circle(0.42f, 0.58f, 0.26f, Gold); c.Ring(0.42f, 0.58f, 0.19f, 0.03f, Orange); c.Circle(0.64f, 0.42f, 0.24f, Yellow); c.Ring(0.64f, 0.42f, 0.17f, 0.03f, Orange); break;
                case "exile": Person(c, 0.36f, Grey, false, 0.8f); Arrow(c, 0.56f, 0.5f, 0.92f, 0.5f, Red); break;
                case "pardon": c.Ellipse(0.5f, 0.55f, 0.24f, 0.14f, White); c.Circle(0.7f, 0.42f, 0.1f, White); c.Poly(White, 0.32f, 0.5f, 0.14f, 0.28f, 0.5f, 0.44f); c.Line(0.66f, 0.62f, 0.86f, 0.72f, 0.03f, Green); break;
                case "execute": c.Line(0.3f, 0.86f, 0.62f, 0.24f, 0.07f, Brown); c.Poly(DarkGrey, 0.5f, 0.12f, 0.86f, 0.22f, 0.8f, 0.48f, 0.58f, 0.36f); break;
                case "leader": c.Poly(Gold, 0.16f, 0.72f, 0.2f, 0.32f, 0.36f, 0.5f, 0.5f, 0.24f, 0.64f, 0.5f, 0.8f, 0.32f, 0.84f, 0.72f); c.Circle(0.5f, 0.6f, 0.05f, Red); break;
                case "migrate": House(c, Wheat, Brown); Arrow(c, 0.1f, 0.92f, 0.5f, 0.92f, Gold); break;
                case "sicken": Skull(c, new Color(0.7f, 0.9f, 0.55f)); break;
                case "teach": Book(c); c.Star(0.8f, 0.2f, 0.12f, 0.05f, 5, Gold); break;
                case "goodname": c.Star(0.5f, 0.5f, 0.4f, 0.17f, 5, Gold); c.Circle(0.5f, 0.5f, 0.1f, White); break;
                case "badname": c.Cloud(0.5f, 0.5f, 0.34f, DarkGrey); Bolt(c, Yellow, 0f); break;
                case "reconcile": c.Line(0.18f, 0.6f, 0.5f, 0.5f, 0.12f, Skin); c.Line(0.82f, 0.6f, 0.5f, 0.5f, 0.12f, new Color(0.85f, 0.65f, 0.48f)); c.Circle(0.5f, 0.5f, 0.09f, Skin); break;
                case "food_grapes": for (int i = 0; i < 6; i++) c.Circle(0.38f + (i % 3) * 0.12f + (i / 3) * 0.06f, 0.42f + (i / 3) * 0.14f + (i == 5 ? 0.12f : 0f), 0.08f, Purple); c.Ellipse(0.62f, 0.22f, 0.14f, 0.07f, Green); c.Line(0.5f, 0.32f, 0.54f, 0.16f, 0.03f, DarkBrown); break;
                case "food_wine": c.Poly(new Color(0.45f, 0.08f, 0.2f), 0.4f, 0.88f, 0.38f, 0.42f, 0.44f, 0.3f, 0.44f, 0.12f, 0.56f, 0.12f, 0.56f, 0.3f, 0.62f, 0.42f, 0.6f, 0.88f); c.Rect(0.42f, 0.56f, 0.16f, 0.16f, Wheat); break;
                case "watermill": House(c, Brown, Red); c.Ring(0.78f, 0.62f, 0.2f, 0.06f, DarkBrown); for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 4f; c.Line(0.78f - Mathf.Cos(a) * 0.2f, 0.62f - Mathf.Sin(a) * 0.2f, 0.78f + Mathf.Cos(a) * 0.2f, 0.62f + Mathf.Sin(a) * 0.2f, 0.03f, DarkBrown); } c.Rect(0.0f, 0.86f, 1f, 0.1f, Water); break;
                case "winery": c.Ellipse(0.5f, 0.58f, 0.3f, 0.3f, new Color(0.5f, 0.33f, 0.18f)); c.Rect(0.2f, 0.4f, 0.6f, 0.05f, Grey); c.Rect(0.2f, 0.72f, 0.6f, 0.05f, Grey); c.Circle(0.5f, 0.58f, 0.06f, new Color(0.45f, 0.08f, 0.2f)); break;
                case "river": c.Poly(Green, 0.0f, 1f, 0f, 0f, 1f, 0f, 1f, 1f); for (int k = 0; k < 6; k++) { float y0 = k / 6f, y1 = (k + 1) / 6f; c.Line(0.5f + Mathf.Sin(y0 * 6f) * 0.2f, y0, 0.5f + Mathf.Sin(y1 * 6f) * 0.2f, y1, 0.16f, Water); } break;
                case "history": c.Rect(0.24f, 0.16f, 0.52f, 0.72f, Wheat); for (int i = 0; i < 5; i++) c.Line(0.32f, 0.28f + i * 0.12f, 0.68f, 0.28f + i * 0.12f, 0.025f, Brown); break;
                // Stage 48: crisp icons for era materials & new buildings
                case "clay": c.Poly(new Color(0.76f, 0.38f, 0.20f), 0.16f, 0.78f, 0.34f, 0.34f, 0.64f, 0.30f, 0.84f, 0.78f); c.Poly(new Color(0.58f, 0.26f, 0.14f), 0.26f, 0.78f, 0.50f, 0.44f, 0.76f, 0.78f); break;
                case "brick": c.Rect(0.14f, 0.52f, 0.34f, 0.24f, new Color(0.76f, 0.28f, 0.18f)); c.Rect(0.52f, 0.52f, 0.34f, 0.24f, new Color(0.68f, 0.24f, 0.15f)); c.Rect(0.32f, 0.24f, 0.36f, 0.24f, new Color(0.84f, 0.34f, 0.22f)); break;
                case "sand": c.Poly(new Color(0.95f, 0.85f, 0.48f), 0.12f, 0.80f, 0.50f, 0.26f, 0.88f, 0.80f); c.Poly(new Color(0.84f, 0.72f, 0.36f), 0.34f, 0.80f, 0.64f, 0.44f, 0.88f, 0.80f); break;
                case "glass": c.Rect(0.18f, 0.16f, 0.64f, 0.68f, new Color(0.45f, 0.82f, 0.96f)); c.Line(0.26f, 0.36f, 0.46f, 0.22f, 0.06f, White); c.Line(0.36f, 0.62f, 0.68f, 0.34f, 0.05f, White); c.Rect(0.18f, 0.16f, 0.64f, 0.06f, Grey); c.Rect(0.18f, 0.78f, 0.64f, 0.06f, Grey); break;
                case "steel": c.Rect(0.18f, 0.20f, 0.64f, 0.14f, new Color(0.65f, 0.72f, 0.80f)); c.Rect(0.42f, 0.34f, 0.16f, 0.32f, new Color(0.45f, 0.52f, 0.60f)); c.Rect(0.18f, 0.66f, 0.64f, 0.14f, new Color(0.65f, 0.72f, 0.80f)); break;
                case "concrete": c.Rect(0.16f, 0.32f, 0.68f, 0.46f, new Color(0.76f, 0.78f, 0.80f)); c.Poly(new Color(0.88f, 0.90f, 0.92f), 0.16f, 0.32f, 0.32f, 0.18f, 0.84f, 0.18f, 0.84f, 0.32f); break;
                case "shipyard": c.Poly(Brown, 0.14f, 0.62f, 0.86f, 0.62f, 0.74f, 0.82f, 0.26f, 0.82f); c.Line(0.48f, 0.16f, 0.48f, 0.62f, 0.05f, DarkBrown); c.Poly(White, 0.50f, 0.18f, 0.80f, 0.54f, 0.50f, 0.54f); c.Rect(0.10f, 0.80f, 0.80f, 0.10f, Water); break;
                case "woodyard": for (int i = 0; i < 3; i++) c.Circle(0.28f + i * 0.22f, 0.68f, 0.12f, Brown); for (int i = 0; i < 2; i++) c.Circle(0.39f + i * 0.22f, 0.48f, 0.12f, DarkBrown); c.Circle(0.50f, 0.28f, 0.12f, Brown); break;
                case "materials": c.Rect(0.14f, 0.50f, 0.34f, 0.26f, new Color(0.76f, 0.28f, 0.18f)); c.Rect(0.52f, 0.50f, 0.34f, 0.26f, new Color(0.74f, 0.76f, 0.78f)); c.Rect(0.30f, 0.20f, 0.40f, 0.26f, new Color(0.45f, 0.82f, 0.96f)); break;
                // Stage 69: metals, mines, mint, and iron nails
                case "copper": c.Poly(new Color(0.84f, 0.46f, 0.22f), 0.18f, 0.74f, 0.30f, 0.34f, 0.70f, 0.34f, 0.82f, 0.74f); c.Poly(new Color(0.96f, 0.64f, 0.38f), 0.30f, 0.34f, 0.70f, 0.34f, 0.64f, 0.48f, 0.36f, 0.48f); break;
                case "iron": c.Poly(new Color(0.48f, 0.52f, 0.58f), 0.18f, 0.74f, 0.30f, 0.34f, 0.70f, 0.34f, 0.82f, 0.74f); c.Poly(new Color(0.76f, 0.80f, 0.86f), 0.30f, 0.34f, 0.70f, 0.34f, 0.64f, 0.48f, 0.36f, 0.48f); break;
                case "silver": c.Poly(new Color(0.78f, 0.83f, 0.90f), 0.18f, 0.74f, 0.30f, 0.34f, 0.70f, 0.34f, 0.82f, 0.74f); c.Poly(White, 0.30f, 0.34f, 0.70f, 0.34f, 0.64f, 0.48f, 0.36f, 0.48f); break;
                case "gold": c.Poly(new Color(0.94f, 0.74f, 0.14f), 0.18f, 0.74f, 0.30f, 0.34f, 0.70f, 0.34f, 0.82f, 0.74f); c.Poly(Yellow, 0.30f, 0.34f, 0.70f, 0.34f, 0.64f, 0.48f, 0.36f, 0.48f); break;
                case "nails": c.Line(0.28f, 0.24f, 0.72f, 0.76f, 0.08f, Grey); c.Line(0.20f, 0.30f, 0.38f, 0.16f, 0.09f, new Color(0.72f, 0.76f, 0.82f)); c.Line(0.56f, 0.26f, 0.80f, 0.54f, 0.06f, Grey); c.Line(0.48f, 0.32f, 0.62f, 0.20f, 0.08f, new Color(0.72f, 0.76f, 0.82f)); break;
                case "coppermine": c.Poly(new Color(0.44f, 0.42f, 0.40f), 0.10f, 0.82f, 0.28f, 0.24f, 0.72f, 0.24f, 0.90f, 0.82f); c.Rect(0.36f, 0.42f, 0.28f, 0.40f, new Color(0.12f, 0.10f, 0.10f)); c.Circle(0.26f, 0.68f, 0.10f, new Color(0.86f, 0.48f, 0.22f)); c.Circle(0.74f, 0.64f, 0.09f, new Color(0.26f, 0.76f, 0.60f)); break;
                case "ironmine": c.Poly(new Color(0.42f, 0.42f, 0.44f), 0.10f, 0.82f, 0.28f, 0.24f, 0.72f, 0.24f, 0.90f, 0.82f); c.Rect(0.36f, 0.42f, 0.28f, 0.40f, new Color(0.12f, 0.10f, 0.10f)); c.Circle(0.26f, 0.68f, 0.10f, new Color(0.68f, 0.74f, 0.82f)); c.Circle(0.74f, 0.64f, 0.09f, new Color(0.52f, 0.58f, 0.66f)); break;
                case "goldmine": c.Poly(new Color(0.44f, 0.42f, 0.40f), 0.10f, 0.82f, 0.28f, 0.24f, 0.72f, 0.24f, 0.90f, 0.82f); c.Rect(0.36f, 0.42f, 0.28f, 0.40f, new Color(0.12f, 0.10f, 0.10f)); c.Circle(0.26f, 0.68f, 0.10f, Gold); c.Circle(0.74f, 0.64f, 0.09f, new Color(0.86f, 0.90f, 0.96f)); break;
                case "mint": c.Circle(0.42f, 0.58f, 0.26f, Gold); c.Circle(0.62f, 0.42f, 0.24f, new Color(0.84f, 0.88f, 0.94f)); c.Circle(0.42f, 0.58f, 0.15f, Yellow); break;
                // Stage 58: cohesive Afterlife icons (Heaven & Hell)
                case "heaven":
                    Rays(c, 0.5f, 0.36f, 0.18f, 0.36f, 10, Gold);
                    c.Circle(0.5f, 0.36f, 0.14f, Yellow);
                    Cloud3(c, 0.5f, 0.64f, Cloud);
                    break;
                case "hell":
                    c.Poly(new Color(0.86f, 0.22f, 0.10f), 0.50f, 0.12f, 0.76f, 0.56f, 0.68f, 0.86f, 0.32f, 0.86f, 0.24f, 0.56f);
                    c.Poly(new Color(1.00f, 0.56f, 0.14f), 0.50f, 0.30f, 0.66f, 0.62f, 0.60f, 0.86f, 0.40f, 0.86f, 0.34f, 0.62f);
                    c.Poly(Yellow, 0.50f, 0.52f, 0.58f, 0.74f, 0.50f, 0.86f, 0.42f, 0.74f);
                    break;
                // Stage 68: swirling tornado/hurricane funnel icon + crisp Main Menu button icons
                case "hurricane":
                    for (int i = 0; i < 6; i++)
                    {
                        float t = i / 5f;
                        float y = Mathf.Lerp(0.18f, 0.84f, t);
                        float x = 0.50f + Mathf.Sin(t * 4.2f) * 0.08f;
                        float rx = Mathf.Lerp(0.36f, 0.08f, t);
                        float ry = Mathf.Lerp(0.08f, 0.045f, t);
                        c.Ellipse(x, y, rx, ry, Color.Lerp(Cloud, DarkGrey, t * 0.45f));
                        c.Arc(x, y, rx * 0.85f, 0.025f, 15f, 165f, White);
                    }
                    c.Circle(0.22f, 0.38f, 0.035f, Brown);
                    c.Circle(0.78f, 0.30f, 0.035f, Green);
                    c.Circle(0.74f, 0.56f, 0.03f, Brown);
                    break;
                case "menu_continue":
                    c.Circle(0.5f, 0.5f, 0.40f, new Color(0.20f, 0.52f, 0.34f));
                    c.Ring(0.5f, 0.5f, 0.40f, 0.045f, Gold);
                    c.Poly(White, 0.38f, 0.28f, 0.72f, 0.50f, 0.38f, 0.72f);
                    break;
                case "menu_newworld":
                    c.Circle(0.48f, 0.52f, 0.36f, Water);
                    c.Poly(Green, 0.30f, 0.36f, 0.48f, 0.28f, 0.56f, 0.42f, 0.44f, 0.56f, 0.28f, 0.50f);
                    c.Poly(Green, 0.52f, 0.54f, 0.72f, 0.48f, 0.74f, 0.68f, 0.56f, 0.76f);
                    c.Ring(0.48f, 0.52f, 0.36f, 0.035f, new Color(0.75f, 0.90f, 1f));
                    c.Star(0.78f, 0.22f, 0.16f, 0.06f, 4, Gold);
                    break;
                case "menu_load":
                    c.Poly(new Color(0.82f, 0.62f, 0.22f), 0.14f, 0.30f, 0.42f, 0.30f, 0.48f, 0.38f, 0.86f, 0.38f, 0.86f, 0.82f, 0.14f, 0.82f);
                    c.Rect(0.16f, 0.42f, 0.68f, 0.38f, Gold);
                    Arrow(c, 0.50f, 0.74f, 0.50f, 0.20f, White);
                    break;
                case "menu_settings":
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI * 0.25f;
                        c.Circle(0.5f + Mathf.Cos(a) * 0.31f, 0.5f + Mathf.Sin(a) * 0.31f, 0.085f, Grey);
                    }
                    c.Circle(0.5f, 0.5f, 0.28f, Cloud);
                    c.Circle(0.5f, 0.5f, 0.13f, DarkGrey);
                    break;
                case "menu_quit":
                    c.Rect(0.18f, 0.16f, 0.44f, 0.68f, DarkBrown);
                    c.Rect(0.23f, 0.21f, 0.34f, 0.58f, Brown);
                    c.Circle(0.51f, 0.50f, 0.035f, Gold);
                    Arrow(c, 0.44f, 0.50f, 0.88f, 0.50f, Red);
                    break;
                // Stage 70: unique icons (zero duplicates across tabs) + Hospital & Library
                case "greenhouse":
                    c.Rect(0.14f, 0.72f, 0.72f, 0.16f, DarkBrown);
                    c.Ellipse(0.50f, 0.56f, 0.36f, 0.32f, new Color(0.55f, 0.85f, 0.96f, 0.85f));
                    c.Rect(0.14f, 0.56f, 0.72f, 0.18f, new Color(0.45f, 0.78f, 0.92f, 0.85f));
                    c.Circle(0.38f, 0.60f, 0.11f, Green); c.Circle(0.62f, 0.60f, 0.11f, new Color(0.45f, 0.85f, 0.35f));
                    c.Line(0.50f, 0.24f, 0.50f, 0.72f, 0.03f, White);
                    c.Line(0.18f, 0.52f, 0.82f, 0.52f, 0.03f, White);
                    break;
                case "coop":
                    c.Poly(Orange, 0.14f, 0.44f, 0.50f, 0.16f, 0.86f, 0.44f);
                    c.Rect(0.20f, 0.44f, 0.60f, 0.40f, Brown);
                    c.Ellipse(0.50f, 0.66f, 0.14f, 0.17f, White);
                    c.Circle(0.50f, 0.62f, 0.05f, Yellow);
                    break;
                case "castle":
                    c.Rect(0.14f, 0.34f, 0.18f, 0.52f, Grey); c.Rect(0.68f, 0.34f, 0.18f, 0.52f, Grey);
                    c.Rect(0.30f, 0.44f, 0.40f, 0.42f, new Color(0.72f, 0.74f, 0.78f));
                    c.Rect(0.12f, 0.26f, 0.22f, 0.10f, Grey); c.Rect(0.66f, 0.26f, 0.22f, 0.10f, Grey);
                    c.Rect(0.42f, 0.62f, 0.16f, 0.24f, DarkBrown);
                    c.Poly(Gold, 0.50f, 0.12f, 0.64f, 0.18f, 0.50f, 0.24f);
                    c.Line(0.50f, 0.12f, 0.50f, 0.44f, 0.03f, Gold);
                    break;
                case "plateau":
                    c.Poly(new Color(0.58f, 0.46f, 0.32f), 0.08f, 0.84f, 0.24f, 0.36f, 0.76f, 0.36f, 0.92f, 0.84f);
                    c.Rect(0.22f, 0.32f, 0.56f, 0.09f, new Color(0.45f, 0.85f, 0.35f));
                    break;
                case "cull":
                    c.Circle(0.50f, 0.50f, 0.36f, new Color(0.65f, 0.22f, 0.18f));
                    c.Line(0.24f, 0.76f, 0.76f, 0.24f, 0.08f, Yellow);
                    c.Line(0.24f, 0.24f, 0.76f, 0.76f, 0.08f, White);
                    break;
                case "hospital":
                    c.Rect(0.16f, 0.32f, 0.68f, 0.54f, White);
                    c.Poly(new Color(0.84f, 0.22f, 0.22f), 0.12f, 0.34f, 0.50f, 0.12f, 0.88f, 0.34f);
                    c.Rect(0.43f, 0.44f, 0.14f, 0.32f, Red);
                    c.Rect(0.34f, 0.53f, 0.32f, 0.14f, Red);
                    break;
                case "library":
                    c.Poly(new Color(0.42f, 0.56f, 0.78f), 0.12f, 0.34f, 0.50f, 0.12f, 0.88f, 0.34f);
                    c.Rect(0.18f, 0.34f, 0.64f, 0.50f, new Color(0.86f, 0.82f, 0.72f));
                    c.Rect(0.24f, 0.46f, 0.22f, 0.28f, new Color(0.72f, 0.28f, 0.24f));
                    c.Rect(0.54f, 0.46f, 0.22f, 0.28f, new Color(0.24f, 0.46f, 0.72f));
                    c.Line(0.50f, 0.44f, 0.50f, 0.76f, 0.04f, Gold);
                    break;
                // Stage 70: Heaven & Hell Editor icons
                case "ed_gazebo":
                    c.Ellipse(0.50f, 0.34f, 0.34f, 0.16f, Gold);
                    c.Rect(0.24f, 0.38f, 0.08f, 0.38f, White); c.Rect(0.68f, 0.38f, 0.08f, 0.38f, White);
                    c.Rect(0.16f, 0.74f, 0.68f, 0.12f, White);
                    break;
                case "ed_arch":
                    c.Arc(0.50f, 0.56f, 0.30f, 0.10f, 180f, 360f, White);
                    c.Rect(0.18f, 0.54f, 0.10f, 0.30f, White); c.Rect(0.72f, 0.54f, 0.10f, 0.30f, White);
                    c.Circle(0.32f, 0.32f, 0.08f, Red); c.Circle(0.50f, 0.25f, 0.08f, new Color(1f, 0.55f, 0.70f)); c.Circle(0.68f, 0.32f, 0.08f, Red);
                    break;
                case "ed_harp":
                    c.Arc(0.46f, 0.52f, 0.30f, 0.08f, 230f, 95f, Gold);
                    c.Line(0.28f, 0.22f, 0.28f, 0.82f, 0.08f, Gold);
                    c.Line(0.38f, 0.34f, 0.38f, 0.76f, 0.03f, Yellow);
                    c.Line(0.48f, 0.38f, 0.48f, 0.76f, 0.03f, Yellow);
                    c.Line(0.58f, 0.46f, 0.58f, 0.76f, 0.03f, Yellow);
                    break;
                case "ed_flowerbed":
                    c.Rect(0.14f, 0.64f, 0.72f, 0.20f, Green);
                    c.Circle(0.28f, 0.50f, 0.10f, Red); c.Circle(0.50f, 0.44f, 0.11f, Yellow); c.Circle(0.72f, 0.50f, 0.10f, new Color(0.85f, 0.45f, 0.95f));
                    break;
                case "ed_edentree":
                    c.Rect(0.44f, 0.52f, 0.12f, 0.34f, Brown);
                    c.Circle(0.50f, 0.36f, 0.22f, new Color(1f, 0.66f, 0.80f));
                    c.Circle(0.36f, 0.44f, 0.15f, new Color(1f, 0.78f, 0.88f));
                    c.Circle(0.64f, 0.44f, 0.15f, new Color(1f, 0.78f, 0.88f));
                    break;
                case "ed_lightpillar":
                    c.Rect(0.36f, 0.16f, 0.28f, 0.68f, Yellow);
                    c.Rect(0.42f, 0.16f, 0.16f, 0.68f, White);
                    c.Rect(0.26f, 0.76f, 0.48f, 0.12f, Gold);
                    break;
                case "ed_magma":
                    c.Ellipse(0.50f, 0.60f, 0.32f, 0.24f, new Color(0.24f, 0.22f, 0.24f));
                    c.Ellipse(0.50f, 0.42f, 0.26f, 0.10f, Orange);
                    c.Circle(0.42f, 0.34f, 0.07f, Yellow); c.Circle(0.58f, 0.32f, 0.06f, Red);
                    break;
                case "ed_torment":
                    c.Ellipse(0.50f, 0.62f, 0.30f, 0.22f, new Color(0.20f, 0.18f, 0.20f));
                    c.Ellipse(0.50f, 0.44f, 0.24f, 0.09f, new Color(0.65f, 0.90f, 0.22f));
                    c.Line(0.34f, 0.22f, 0.34f, 0.40f, 0.05f, Orange); c.Line(0.66f, 0.22f, 0.66f, 0.40f, 0.05f, Orange);
                    break;
                case "ed_altar":
                    c.Rect(0.18f, 0.54f, 0.64f, 0.30f, new Color(0.34f, 0.30f, 0.32f));
                    c.Rect(0.12f, 0.44f, 0.76f, 0.12f, new Color(0.84f, 0.80f, 0.72f));
                    c.Circle(0.50f, 0.32f, 0.11f, White);
                    break;
                case "ed_obelisk":
                    c.Poly(new Color(0.22f, 0.18f, 0.24f), 0.34f, 0.86f, 0.40f, 0.24f, 0.50f, 0.12f, 0.60f, 0.24f, 0.66f, 0.86f);
                    c.Line(0.50f, 0.30f, 0.50f, 0.74f, 0.05f, Red);
                    break;
                case "ed_brazier":
                    c.Poly(new Color(0.28f, 0.24f, 0.24f), 0.24f, 0.52f, 0.76f, 0.52f, 0.64f, 0.84f, 0.36f, 0.84f);
                    Flame(c, 0.50f, 0.36f, 0.65f);
                    break;
                case "ed_bonearch":
                    c.Arc(0.50f, 0.62f, 0.32f, 0.11f, 185f, 355f, new Color(0.88f, 0.84f, 0.74f));
                    c.Line(0.24f, 0.50f, 0.34f, 0.60f, 0.06f, White);
                    c.Line(0.76f, 0.50f, 0.66f, 0.60f, 0.06f, White);
                    break;
                case "ed_reset":
                    c.Arc(0.50f, 0.50f, 0.28f, 0.09f, 40f, 320f, Yellow);
                    c.Poly(Yellow, 0.70f, 0.18f, 0.84f, 0.38f, 0.60f, 0.38f);
                    break;
                // Stage 81: Crisp custom icons for all new God Powers & modern technologies!
                case "nuclear":
                    // Radiation trefoil + mushroom cloud glow
                    c.Circle(0.50f, 0.50f, 0.42f, new Color(0.95f, 0.78f, 0.12f));
                    c.Arc(0.50f, 0.50f, 0.23f, 0.18f, 240f, 300f, Black);
                    c.Arc(0.50f, 0.50f, 0.23f, 0.18f, 0f, 60f, Black);
                    c.Arc(0.50f, 0.50f, 0.23f, 0.18f, 120f, 180f, Black);
                    c.Circle(0.50f, 0.50f, 0.10f, new Color(0.95f, 0.78f, 0.12f));
                    c.Circle(0.50f, 0.50f, 0.06f, Black);
                    break;
                case "bridge":
                    // Arched stone/timber bridge over blue river
                    c.Rect(0.08f, 0.66f, 0.84f, 0.22f, new Color(0.20f, 0.58f, 0.88f));
                    c.Rect(0.10f, 0.42f, 0.80f, 0.12f, new Color(0.74f, 0.52f, 0.28f));
                    c.Arc(0.50f, 0.74f, 0.26f, 0.10f, 190f, 350f, new Color(0.58f, 0.40f, 0.20f));
                    c.Rect(0.16f, 0.50f, 0.10f, 0.34f, new Color(0.54f, 0.36f, 0.18f));
                    c.Rect(0.74f, 0.50f, 0.10f, 0.34f, new Color(0.54f, 0.36f, 0.18f));
                    c.Line(0.12f, 0.34f, 0.88f, 0.34f, 0.05f, new Color(0.84f, 0.66f, 0.40f));
                    break;
                case "angel":
                    // Glowing golden halo + spread white angel wings
                    c.Ellipse(0.50f, 0.22f, 0.20f, 0.07f, Yellow);
                    c.Ellipse(0.50f, 0.22f, 0.12f, 0.03f, new Color(0.15f, 0.20f, 0.30f));
                    c.Poly(White, 0.44f, 0.52f, 0.12f, 0.30f, 0.16f, 0.62f, 0.42f, 0.70f);
                    c.Poly(White, 0.56f, 0.52f, 0.88f, 0.30f, 0.84f, 0.62f, 0.58f, 0.70f);
                    c.Circle(0.50f, 0.44f, 0.10f, new Color(1f, 0.96f, 0.82f));
                    c.Poly(new Color(0.92f, 0.96f, 1f), 0.38f, 0.84f, 0.62f, 0.84f, 0.55f, 0.54f, 0.45f, 0.54f);
                    break;
                case "demon":
                    // Crimson horned demon head + bat wings + glowing eyes
                    c.Poly(new Color(0.45f, 0.08f, 0.14f), 0.42f, 0.54f, 0.10f, 0.34f, 0.18f, 0.72f, 0.40f, 0.68f);
                    c.Poly(new Color(0.45f, 0.08f, 0.14f), 0.58f, 0.54f, 0.90f, 0.34f, 0.82f, 0.72f, 0.60f, 0.68f);
                    c.Poly(new Color(0.24f, 0.16f, 0.20f), 0.36f, 0.34f, 0.26f, 0.14f, 0.44f, 0.28f);
                    c.Poly(new Color(0.24f, 0.16f, 0.20f), 0.64f, 0.34f, 0.74f, 0.14f, 0.56f, 0.28f);
                    c.Circle(0.50f, 0.48f, 0.18f, new Color(0.84f, 0.14f, 0.18f));
                    c.Circle(0.43f, 0.46f, 0.04f, Yellow);
                    c.Circle(0.57f, 0.46f, 0.04f, Yellow);
                    break;
                case "kraken":
                    // Deep-teal giant squid mantle + glowing eyes + curling tentacles
                    c.Ellipse(0.50f, 0.34f, 0.22f, 0.24f, new Color(0.14f, 0.52f, 0.58f));
                    c.Circle(0.42f, 0.40f, 0.045f, Yellow);
                    c.Circle(0.58f, 0.40f, 0.045f, Yellow);
                    c.Arc(0.26f, 0.70f, 0.14f, 0.07f, 90f, 290f, new Color(0.18f, 0.62f, 0.66f));
                    c.Arc(0.74f, 0.70f, 0.14f, 0.07f, 250f, 90f, new Color(0.18f, 0.62f, 0.66f));
                    c.Line(0.44f, 0.54f, 0.38f, 0.86f, 0.07f, new Color(0.24f, 0.56f, 0.62f));
                    c.Line(0.56f, 0.54f, 0.62f, 0.86f, 0.07f, new Color(0.24f, 0.56f, 0.62f));
                    break;
                case "move_building":
                    // 4-way crisp move arrows around a miniature house
                    c.Line(0.50f, 0.12f, 0.50f, 0.88f, 0.07f, new Color(0.35f, 0.85f, 1f));
                    c.Line(0.12f, 0.50f, 0.88f, 0.50f, 0.07f, new Color(0.35f, 0.85f, 1f));
                    c.Poly(new Color(0.35f, 0.85f, 1f), 0.50f, 0.08f, 0.38f, 0.22f, 0.62f, 0.22f);
                    c.Poly(new Color(0.35f, 0.85f, 1f), 0.50f, 0.92f, 0.38f, 0.78f, 0.62f, 0.78f);
                    c.Poly(new Color(0.35f, 0.85f, 1f), 0.08f, 0.50f, 0.22f, 0.38f, 0.22f, 0.62f);
                    c.Poly(new Color(0.35f, 0.85f, 1f), 0.92f, 0.50f, 0.78f, 0.38f, 0.78f, 0.62f);
                    c.Rect(0.38f, 0.42f, 0.24f, 0.20f, Yellow);
                    c.Poly(new Color(0.90f, 0.36f, 0.20f), 0.34f, 0.44f, 0.66f, 0.44f, 0.50f, 0.30f);
                    break;
                case "acid_rain":
                    // Dark toxic cloud + glowing neon green rain droplets
                    c.Ellipse(0.50f, 0.32f, 0.30f, 0.14f, new Color(0.28f, 0.36f, 0.30f));
                    c.Circle(0.34f, 0.32f, 0.12f, new Color(0.32f, 0.42f, 0.34f));
                    c.Circle(0.64f, 0.32f, 0.11f, new Color(0.32f, 0.42f, 0.34f));
                    c.Line(0.30f, 0.50f, 0.24f, 0.76f, 0.07f, new Color(0.28f, 0.98f, 0.22f));
                    c.Line(0.50f, 0.52f, 0.44f, 0.82f, 0.07f, new Color(0.28f, 0.98f, 0.22f));
                    c.Line(0.70f, 0.50f, 0.64f, 0.76f, 0.07f, new Color(0.28f, 0.98f, 0.22f));
                    break;
                case "toxic":
                    // Green biohazard / toxic gas cloud with skull
                    c.Circle(0.50f, 0.50f, 0.36f, new Color(0.20f, 0.78f, 0.24f));
                    c.Circle(0.50f, 0.45f, 0.16f, new Color(0.92f, 0.98f, 0.88f));
                    c.Rect(0.42f, 0.56f, 0.16f, 0.12f, new Color(0.92f, 0.98f, 0.88f));
                    c.Circle(0.44f, 0.44f, 0.04f, Black);
                    c.Circle(0.56f, 0.44f, 0.04f, Black);
                    break;
                case "melt_planet":
                    // Cracked molten lava globe
                    c.Circle(0.50f, 0.50f, 0.36f, new Color(0.26f, 0.12f, 0.10f));
                    c.Line(0.26f, 0.32f, 0.52f, 0.52f, 0.07f, new Color(1f, 0.48f, 0.08f));
                    c.Line(0.52f, 0.52f, 0.76f, 0.36f, 0.06f, Yellow);
                    c.Line(0.52f, 0.52f, 0.44f, 0.80f, 0.06f, new Color(1f, 0.32f, 0.08f));
                    break;
                case "shrink_land":
                    // Island sinking into rising ocean waves
                    c.Rect(0.10f, 0.62f, 0.80f, 0.24f, new Color(0.18f, 0.56f, 0.88f));
                    c.Poly(new Color(0.44f, 0.72f, 0.32f), 0.24f, 0.64f, 0.76f, 0.64f, 0.58f, 0.44f, 0.42f, 0.44f);
                    c.Line(0.50f, 0.14f, 0.50f, 0.42f, 0.07f, Yellow);
                    c.Poly(Yellow, 0.50f, 0.48f, 0.36f, 0.32f, 0.64f, 0.32f);
                    break;
                case "pistol":
                    c.Rect(0.22f, 0.34f, 0.56f, 0.15f, new Color(0.45f, 0.48f, 0.54f));
                    c.Poly(new Color(0.44f, 0.28f, 0.16f), 0.24f, 0.46f, 0.40f, 0.46f, 0.34f, 0.76f, 0.20f, 0.76f);
                    break;
                case "rifle":
                    c.Line(0.14f, 0.68f, 0.84f, 0.28f, 0.10f, new Color(0.32f, 0.35f, 0.40f));
                    c.Line(0.46f, 0.50f, 0.54f, 0.74f, 0.08f, new Color(0.24f, 0.26f, 0.30f));
                    break;
                case "grenade":
                    c.Ellipse(0.50f, 0.58f, 0.22f, 0.26f, new Color(0.30f, 0.46f, 0.24f));
                    c.Rect(0.43f, 0.24f, 0.14f, 0.10f, Grey);
                    c.Ring(0.64f, 0.26f, 0.08f, 0.035f, Yellow);
                    break;
                case "car":
                    c.Rect(0.14f, 0.46f, 0.72f, 0.22f, new Color(0.86f, 0.26f, 0.24f));
                    c.Poly(new Color(0.55f, 0.82f, 0.96f), 0.26f, 0.48f, 0.70f, 0.48f, 0.60f, 0.30f, 0.34f, 0.30f);
                    c.Circle(0.30f, 0.70f, 0.10f, Black);
                    c.Circle(0.70f, 0.70f, 0.10f, Black);
                    break;
                case "electricity":
                    c.Poly(Yellow, 0.58f, 0.10f, 0.28f, 0.54f, 0.48f, 0.54f, 0.38f, 0.90f, 0.72f, 0.44f, 0.52f, 0.44f);
                    break;
                case "solar":
                    c.Circle(0.50f, 0.34f, 0.16f, Yellow);
                    c.Poly(new Color(0.18f, 0.46f, 0.86f), 0.18f, 0.82f, 0.82f, 0.82f, 0.72f, 0.54f, 0.28f, 0.54f);
                    c.Line(0.50f, 0.54f, 0.50f, 0.82f, 0.03f, White);
                    break;
                case "rocket":
                    c.Poly(White, 0.50f, 0.12f, 0.64f, 0.44f, 0.60f, 0.70f, 0.40f, 0.70f, 0.36f, 0.44f);
                    c.Poly(new Color(0.88f, 0.22f, 0.20f), 0.36f, 0.56f, 0.24f, 0.74f, 0.40f, 0.70f);
                    c.Poly(new Color(0.88f, 0.22f, 0.20f), 0.64f, 0.56f, 0.76f, 0.74f, 0.60f, 0.70f);
                    c.Circle(0.50f, 0.42f, 0.07f, new Color(0.32f, 0.74f, 0.98f));
                    c.Poly(Yellow, 0.42f, 0.70f, 0.58f, 0.70f, 0.50f, 0.90f);
                    break;
                case "fireworks":
                    c.Circle(0.50f, 0.46f, 0.08f, Yellow);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * 45f * Mathf.Deg2Rad;
                        Color fc = (k % 2 == 0) ? new Color(1f, 0.32f, 0.45f) : new Color(0.30f, 0.88f, 1f);
                        c.Line(0.50f, 0.46f, 0.50f + Mathf.Cos(a) * 0.34f, 0.46f + Mathf.Sin(a) * 0.34f, 0.055f, fc);
                    }
                    break;
                case "gunpowder":
                    c.Ellipse(0.50f, 0.58f, 0.24f, 0.26f, new Color(0.42f, 0.26f, 0.14f));
                    c.Line(0.28f, 0.48f, 0.72f, 0.48f, 0.05f, Grey);
                    c.Line(0.28f, 0.68f, 0.72f, 0.68f, 0.05f, Grey);
                    c.Circle(0.58f, 0.24f, 0.09f, Yellow);
                    break;
                case "clear_nature":
                    // Golden broom sweeping clean flat ground + sparkles
                    c.Line(0.76f, 0.14f, 0.42f, 0.54f, 0.08f, new Color(0.68f, 0.46f, 0.24f));
                    c.Poly(new Color(0.95f, 0.78f, 0.28f), 0.34f, 0.48f, 0.52f, 0.62f, 0.26f, 0.88f, 0.12f, 0.74f);
                    c.Circle(0.72f, 0.72f, 0.06f, new Color(0.60f, 0.96f, 1f));
                    c.Circle(0.84f, 0.58f, 0.045f, White);
                    break;
                case "res_coins":
                    // Stacked gleaming gold coins with inner rim and glint
                    c.Ellipse(0.42f, 0.68f, 0.26f, 0.14f, new Color(0.78f, 0.54f, 0.08f));
                    c.Ellipse(0.42f, 0.60f, 0.26f, 0.14f, Gold);
                    c.Ellipse(0.42f, 0.50f, 0.26f, 0.14f, new Color(0.82f, 0.58f, 0.10f));
                    c.Ellipse(0.42f, 0.42f, 0.26f, 0.14f, Yellow);
                    c.Circle(0.66f, 0.60f, 0.22f, new Color(0.82f, 0.58f, 0.10f));
                    c.Circle(0.66f, 0.60f, 0.18f, Gold);
                    c.Circle(0.66f, 0.60f, 0.12f, Yellow);
                    c.Circle(0.60f, 0.53f, 0.04f, White);
                    break;
                case "res_oil":
                    // Glossy dark crude oil drop
                    Drop(c, 0.50f, 0.54f, 0.40f, new Color(0.14f, 0.16f, 0.22f));
                    c.Circle(0.40f, 0.60f, 0.07f, new Color(0.48f, 0.56f, 0.72f));
                    break;
                case "res_fuel":
                    // Red/amber fuel jerrycan with bright flame emblem
                    c.Rect(0.24f, 0.26f, 0.52f, 0.62f, new Color(0.82f, 0.24f, 0.16f));
                    c.Rect(0.32f, 0.14f, 0.24f, 0.14f, new Color(0.66f, 0.18f, 0.12f));
                    c.Rect(0.58f, 0.16f, 0.12f, 0.12f, Yellow);
                    c.Circle(0.50f, 0.62f, 0.14f, Orange);
                    c.Circle(0.50f, 0.65f, 0.07f, Yellow);
                    break;
                case "res_battery":
                    // Glowing power battery cell with green charge bars
                    c.Rect(0.28f, 0.22f, 0.44f, 0.66f, new Color(0.22f, 0.30f, 0.42f));
                    c.Rect(0.40f, 0.12f, 0.20f, 0.12f, Grey);
                    c.Rect(0.34f, 0.30f, 0.32f, 0.13f, new Color(0.26f, 0.92f, 0.46f));
                    c.Rect(0.34f, 0.48f, 0.32f, 0.13f, new Color(0.26f, 0.92f, 0.46f));
                    c.Rect(0.34f, 0.66f, 0.32f, 0.13f, new Color(0.26f, 0.92f, 0.46f));
                    break;
                default: c.Circle(0.5f, 0.5f, 0.25f, Grey); break;
            }
        }

        // ---------------------------------------------------------------- composite shapes

        static void Person(Canvas c, float x, Color clothes, bool dress, float scale = 1f)
        {
            float s = scale;
            float top = 1f - 0.86f * s;
            c.Circle(x, top + 0.14f * s, 0.13f * s, Skin);
            if (dress) c.Poly(clothes, x - 0.08f * s, top + 0.3f * s, x + 0.08f * s, top + 0.3f * s, x + 0.26f * s, top + 0.86f * s, x - 0.26f * s, top + 0.86f * s);
            else c.Poly(clothes, x - 0.2f * s, top + 0.32f * s, x + 0.2f * s, top + 0.32f * s, x + 0.17f * s, top + 0.86f * s, x - 0.17f * s, top + 0.86f * s);
            if (dress) c.Arc(x, top + 0.12f * s, 0.15f * s, 0.06f * s, 180f, 360f, DarkBrown);
        }

        static void Heart(Canvas c, float x, float y, float s, Color col)
        {
            c.Circle(x - s * 0.25f, y - s * 0.1f, s * 0.28f, col);
            c.Circle(x + s * 0.25f, y - s * 0.1f, s * 0.28f, col);
            c.Poly(col, x - s * 0.52f, y - s * 0.02f, x + s * 0.52f, y - s * 0.02f, x, y + s * 0.6f);
        }

        static void Arrow(Canvas c, float x0, float y0, float x1, float y1, Color col)
        {
            c.Line(x0, y0, x1, y1, 0.07f, col);
            Vector2 d = new Vector2(x1 - x0, y1 - y0).normalized, n = new Vector2(-d.y, d.x);
            c.Poly(col, x1 + d.x * 0.08f, y1 + d.y * 0.08f, x1 - d.x * 0.1f + n.x * 0.11f, y1 - d.y * 0.1f + n.y * 0.11f, x1 - d.x * 0.1f - n.x * 0.11f, y1 - d.y * 0.1f - n.y * 0.11f);
        }

        static void Rays(Canvas c, float x, float y, float r0, float r1, int n, Color col)
        {
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                c.Line(x + Mathf.Cos(a) * r0, y + Mathf.Sin(a) * r0, x + Mathf.Cos(a) * r1, y + Mathf.Sin(a) * r1, 0.035f, col);
            }
        }

        static void Apple(Canvas c)
        {
            c.Circle(0.4f, 0.56f, 0.26f, Red);
            c.Circle(0.6f, 0.56f, 0.26f, Red);
            c.Line(0.5f, 0.34f, 0.54f, 0.18f, 0.04f, DarkBrown);
            c.Ellipse(0.66f, 0.22f, 0.1f, 0.05f, Green);
        }

        static void Logs(Canvas c)
        {
            for (int i = 0; i < 3; i++)
            {
                float x = i == 2 ? 0.5f : 0.32f + i * 0.36f, y = i == 2 ? 0.38f : 0.66f;
                c.Circle(x, y, 0.17f, Brown);
                c.Ring(x, y, 0.1f, 0.025f, Wheat);
                c.Circle(x, y, 0.035f, Wheat);
            }
        }

        static void Berries(Canvas c)
        {
            c.Ellipse(0.5f, 0.24f, 0.2f, 0.08f, Green);
            c.Circle(0.38f, 0.52f, 0.15f, Purple); c.Circle(0.62f, 0.52f, 0.15f, Purple); c.Circle(0.5f, 0.72f, 0.15f, Purple);
            c.Circle(0.34f, 0.47f, 0.04f, White); c.Circle(0.58f, 0.47f, 0.04f, White);
        }

        static void Cloud3(Canvas c, float x, float y, Color col)
        {
            c.Circle(x - 0.18f, y + 0.05f, 0.15f, col); c.Circle(x, y - 0.04f, 0.2f, col); c.Circle(x + 0.2f, y + 0.06f, 0.14f, col);
            c.Rect(x - 0.18f, y + 0.02f, 0.38f, 0.18f, col);
        }

        static void Tree(Canvas c, float x, float bottom, float w, Color col)
        {
            c.Rect(x - 0.04f, bottom - 0.18f, 0.08f, 0.18f, DarkBrown);
            c.Poly(col, x - w, bottom - 0.16f, x, bottom - 0.16f - w * 2.6f, x + w, bottom - 0.16f);
        }

        static void House(Canvas c, Color wall, Color roof)
        {
            c.Rect(0.22f, 0.46f, 0.56f, 0.4f, wall);
            c.Poly(roof, 0.12f, 0.5f, 0.5f, 0.14f, 0.88f, 0.5f);
            c.Rect(0.44f, 0.62f, 0.13f, 0.24f, DarkBrown);
            c.Rect(0.28f, 0.56f, 0.1f, 0.1f, Yellow);
        }

        static void Hammer(Canvas c)
        {
            c.Line(0.3f, 0.82f, 0.62f, 0.34f, 0.07f, Brown);
            c.Poly(DarkGrey, 0.44f, 0.2f, 0.7f, 0.16f, 0.86f, 0.36f, 0.78f, 0.42f, 0.62f, 0.34f, 0.5f, 0.42f);
        }

        static void Axe(Canvas c)
        {
            c.Line(0.28f, 0.86f, 0.62f, 0.18f, 0.07f, Brown);
            c.Poly(Grey, 0.52f, 0.2f, 0.84f, 0.18f, 0.88f, 0.44f, 0.6f, 0.4f);
        }

        static void Sword(Canvas c)
        {
            c.Poly(White, 0.76f, 0.14f, 0.84f, 0.18f, 0.42f, 0.62f, 0.36f, 0.56f);
            c.Line(0.28f, 0.5f, 0.48f, 0.7f, 0.06f, Gold);
            c.Line(0.38f, 0.62f, 0.2f, 0.8f, 0.07f, Brown);
        }

        static void Book(Canvas c)
        {
            c.Poly(White, 0.12f, 0.28f, 0.48f, 0.34f, 0.48f, 0.84f, 0.12f, 0.76f);
            c.Poly(Cloud, 0.88f, 0.28f, 0.52f, 0.34f, 0.52f, 0.84f, 0.88f, 0.76f);
            c.Line(0.5f, 0.34f, 0.5f, 0.84f, 0.03f, Brown);
            for (int i = 0; i < 3; i++) c.Line(0.18f, 0.42f + i * 0.1f, 0.42f, 0.46f + i * 0.1f, 0.02f, DarkGrey);
        }

        static void Fish(Canvas c)
        {
            c.Ellipse(0.46f, 0.5f, 0.3f, 0.17f, Water);
            c.Poly(Water, 0.72f, 0.5f, 0.92f, 0.3f, 0.92f, 0.7f);
            c.Circle(0.3f, 0.46f, 0.04f, Black);
        }

        static void Sheep(Canvas c)
        {
            c.Cloud(0.48f, 0.5f, 0.32f, White);
            c.Ellipse(0.78f, 0.46f, 0.1f, 0.13f, DarkGrey);
            c.Rect(0.32f, 0.68f, 0.06f, 0.18f, DarkGrey);
            c.Rect(0.56f, 0.68f, 0.06f, 0.18f, DarkGrey);
        }

        static void Paw(Canvas c, Color col)
        {
            c.Ellipse(0.46f, 0.64f, 0.2f, 0.17f, col);
            c.Circle(0.24f, 0.46f, 0.08f, col); c.Circle(0.36f, 0.32f, 0.08f, col); c.Circle(0.54f, 0.3f, 0.08f, col); c.Circle(0.66f, 0.44f, 0.08f, col);
        }

        static void Wolf(Canvas c)
        {
            c.Poly(Grey, 0.2f, 0.12f, 0.36f, 0.34f, 0.64f, 0.34f, 0.8f, 0.12f, 0.84f, 0.5f, 0.5f, 0.9f, 0.16f, 0.5f);
            c.Poly(Cloud, 0.36f, 0.6f, 0.64f, 0.6f, 0.5f, 0.88f);
            c.Circle(0.38f, 0.48f, 0.04f, Yellow); c.Circle(0.62f, 0.48f, 0.04f, Yellow);
            c.Circle(0.5f, 0.82f, 0.04f, Black);
        }

        static void Skull(Canvas c, Color col)
        {
            c.Circle(0.5f, 0.44f, 0.32f, col);
            c.Rect(0.34f, 0.6f, 0.32f, 0.22f, col);
            c.Circle(0.38f, 0.44f, 0.08f, Black); c.Circle(0.62f, 0.44f, 0.08f, Black);
            c.Poly(Black, 0.5f, 0.54f, 0.45f, 0.64f, 0.55f, 0.64f);
            c.Rect(0.42f, 0.74f, 0.03f, 0.08f, Black); c.Rect(0.55f, 0.74f, 0.03f, 0.08f, Black);
        }

        static void Shield(Canvas c, Color col)
        {
            c.Poly(col, 0.2f, 0.18f, 0.8f, 0.18f, 0.78f, 0.56f, 0.5f, 0.88f, 0.22f, 0.56f);
            c.Poly(White, 0.5f, 0.24f, 0.72f, 0.24f, 0.7f, 0.55f, 0.5f, 0.78f);
        }

        static void Bolt(Canvas c, Color col, float shift = 0f)
        {
            c.Poly(col, 0.58f + shift, 0.04f, 0.24f + shift, 0.54f, 0.46f + shift, 0.54f, 0.36f + shift, 0.96f, 0.78f + shift, 0.4f, 0.54f + shift, 0.4f, 0.7f + shift, 0.04f);
        }

        static void Flame(Canvas c, float x, float y, float s)
        {
            c.Poly(Orange, x - 0.3f * s, y + 0.38f * s, x - 0.26f * s, y - 0.04f * s, x - 0.06f * s, y - 0.42f * s, x + 0.04f * s, y - 0.12f * s, x + 0.16f * s, y - 0.3f * s, x + 0.3f * s, y + 0.04f * s, x + 0.3f * s, y + 0.38f * s);
            c.Circle(x, y + 0.26f * s, 0.3f * s, Orange);
            c.Poly(Yellow, x - 0.14f * s, y + 0.4f * s, x - 0.1f * s, y + 0.06f * s, x + 0.02f * s, y - 0.14f * s, x + 0.14f * s, y + 0.1f * s, x + 0.14f * s, y + 0.4f * s);
            c.Circle(x, y + 0.34f * s, 0.14f * s, Yellow);
        }

        static void Campfire(Canvas c)
        {
            c.Line(0.2f, 0.86f, 0.8f, 0.72f, 0.07f, Brown);
            c.Line(0.2f, 0.72f, 0.8f, 0.86f, 0.07f, DarkBrown);
            Flame(c, 0.5f, 0.42f, 0.8f);
        }

        static void Meteor(Canvas c, Color col)
        {
            c.Line(0.62f, 0.38f, 0.92f, 0.08f, 0.1f, new Color(col.r, col.g, col.b, 0.55f));
            c.Line(0.5f, 0.32f, 0.76f, 0.06f, 0.05f, new Color(1f, 0.85f, 0.4f, 0.7f));
            c.Line(0.68f, 0.5f, 0.94f, 0.26f, 0.05f, new Color(1f, 0.85f, 0.4f, 0.7f));
            c.Circle(0.4f, 0.6f, 0.26f, col);
            c.Circle(0.34f, 0.66f, 0.13f, Yellow);
        }

        static void Drop(Canvas c, float x, float y, float s, Color col)
        {
            c.Circle(x, y + s * 0.3f, s * 0.6f, col);
            c.Poly(col, x - s * 0.52f, y + s * 0.1f, x, y - s * 0.95f, x + s * 0.52f, y + s * 0.1f);
            c.Circle(x - s * 0.22f, y + s * 0.3f, s * 0.14f, White);
        }

        // ---------------------------------------------------------------- canvas

        sealed class Canvas
        {
            readonly Color[] _px = new Color[N * N];

            public void Clear() { for (int i = 0; i < _px.Length; i++) _px[i] = Color.clear; }

            void Blend(int x, int y, Color col, float cover)
            {
                if (x < 0 || y < 0 || x >= N || y >= N || cover <= 0f) return;
                int i = (N - 1 - y) * N + x;   // texture rows go up, the icon's y goes down
                float a = Mathf.Clamp01(cover) * col.a;
                Color d = _px[i];
                float outA = a + d.a * (1f - a);
                if (outA <= 1e-5f) return;
                Color rgb = (col * a + d * d.a * (1f - a)) / outA;
                _px[i] = new Color(rgb.r, rgb.g, rgb.b, outA);
            }

            /// <summary>Fills a shape given its signed distance (in icon units, negative inside) over a bounding box.</summary>
            void Fill(float x0, float y0, float x1, float y1, System.Func<float, float, float> sdf, Color col)
            {
                int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0 * N) - 1), iy0 = Mathf.Max(0, Mathf.FloorToInt(y0 * N) - 1);
                int ix1 = Mathf.Min(N - 1, Mathf.CeilToInt(x1 * N) + 1), iy1 = Mathf.Min(N - 1, Mathf.CeilToInt(y1 * N) + 1);
                for (int y = iy0; y <= iy1; y++)
                    for (int x = ix0; x <= ix1; x++)
                    {
                        float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                        float d = sdf(u, v) * N;
                        Blend(x, y, col, 0.5f - d);
                    }
            }

            public void Circle(float cx, float cy, float r, Color col)
            {
                if (r <= 0f) return;
                Fill(cx - r, cy - r, cx + r, cy + r, (u, v) => Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)) - r, col);
            }

            public void Erase(float cx, float cy, float r)
            {
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N, v = (y + 0.5f) / N;
                        float d = (Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)) - r) * N;
                        float keep = Mathf.Clamp01(0.5f + d);
                        int i = (N - 1 - y) * N + x;
                        _px[i].a *= keep;
                    }
            }

            public void Ellipse(float cx, float cy, float rx, float ry, Color col)
            {
                Fill(cx - rx, cy - ry, cx + rx, cy + ry, (u, v) =>
                {
                    float qx = (u - cx) / rx, qy = (v - cy) / ry;
                    float k = Mathf.Sqrt(qx * qx + qy * qy);
                    return (k - 1f) * Mathf.Min(rx, ry);
                }, col);
            }

            public void Ring(float cx, float cy, float r, float w, Color col)
            {
                Fill(cx - r - w, cy - r - w, cx + r + w, cy + r + w, (u, v) => Mathf.Abs(Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)) - r) - w * 0.5f, col);
            }

            /// <summary>Arc of a ring between two angles in degrees (0 = right, 90 = down).</summary>
            public void Arc(float cx, float cy, float r, float w, float a0, float a1, Color col)
            {
                float lo = a0 * Mathf.Deg2Rad, hi = a1 * Mathf.Deg2Rad;
                Fill(cx - r - w, cy - r - w, cx + r + w, cy + r + w, (u, v) =>
                {
                    float ang = Mathf.Atan2(v - cy, u - cx);
                    if (ang < 0f) ang += Mathf.PI * 2f;
                    float l = lo < 0f ? lo + Mathf.PI * 2f : lo;
                    bool inside = l <= hi ? ang >= l && ang <= hi : ang >= l || ang <= hi;
                    float ring = Mathf.Abs(Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)) - r) - w * 0.5f;
                    return inside ? ring : Mathf.Max(ring, 0.03f);
                }, col);
            }

            public void Line(float x0, float y0, float x1, float y1, float w, Color col)
            {
                float r = w * 0.5f;
                Fill(Mathf.Min(x0, x1) - r, Mathf.Min(y0, y1) - r, Mathf.Max(x0, x1) + r, Mathf.Max(y0, y1) + r, (u, v) =>
                {
                    float px = u - x0, py = v - y0, dx = x1 - x0, dy = y1 - y0;
                    float h = Mathf.Clamp01((px * dx + py * dy) / Mathf.Max(1e-6f, dx * dx + dy * dy));
                    float ex = px - dx * h, ey = py - dy * h;
                    return Mathf.Sqrt(ex * ex + ey * ey) - r;
                }, col);
            }

            public void Rect(float x, float y, float w, float h, Color col)
            {
                float cx = x + w * 0.5f, cy = y + h * 0.5f, hx = w * 0.5f, hy = h * 0.5f;
                Fill(x, y, x + w, y + h, (u, v) =>
                {
                    float dx = Mathf.Abs(u - cx) - hx, dy = Mathf.Abs(v - cy) - hy;
                    float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
                    return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f);
                }, col);
            }

            /// <summary>Speech-bubble / cloud blob: three overlapping circles.</summary>
            public void Cloud(float cx, float cy, float r, Color col)
            {
                Circle(cx - r * 0.45f, cy + r * 0.1f, r * 0.55f, col);
                Circle(cx + r * 0.1f, cy - r * 0.2f, r * 0.65f, col);
                Circle(cx + r * 0.55f, cy + r * 0.15f, r * 0.5f, col);
            }

            public void Star(float cx, float cy, float rOut, float rIn, int points, Color col)
            {
                var xy = new float[points * 4];
                for (int i = 0; i < points * 2; i++)
                {
                    float a = -Mathf.PI * 0.5f + i * Mathf.PI / points;
                    float r = (i & 1) == 0 ? rOut : rIn;
                    xy[i * 2] = cx + Mathf.Cos(a) * r;
                    xy[i * 2 + 1] = cy + Mathf.Sin(a) * r;
                }
                Poly(col, xy);
            }

            public void Poly(Color col, params float[] xy)
            {
                int n = xy.Length / 2;
                if (n < 3) return;
                float x0 = 1f, y0 = 1f, x1 = 0f, y1 = 0f;
                for (int i = 0; i < n; i++)
                {
                    x0 = Mathf.Min(x0, xy[i * 2]); x1 = Mathf.Max(x1, xy[i * 2]);
                    y0 = Mathf.Min(y0, xy[i * 2 + 1]); y1 = Mathf.Max(y1, xy[i * 2 + 1]);
                }
                Fill(x0, y0, x1, y1, (u, v) =>
                {
                    float best = float.MaxValue;
                    bool inside = false;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        float ax = xy[j * 2], ay = xy[j * 2 + 1], bx = xy[i * 2], by = xy[i * 2 + 1];
                        float ex = bx - ax, ey = by - ay, wx = u - ax, wy = v - ay;
                        float h = Mathf.Clamp01((wx * ex + wy * ey) / Mathf.Max(1e-8f, ex * ex + ey * ey));
                        float dx = wx - ex * h, dy = wy - ey * h;
                        best = Mathf.Min(best, dx * dx + dy * dy);
                        if ((ay > v) != (by > v) && u < (bx - ax) * (v - ay) / (by - ay) + ax) inside = !inside;
                    }
                    float d = Mathf.Sqrt(best);
                    return inside ? -d : d;
                }, col);
            }

            public Texture2D ToTexture(string name)
            {
                // Stage 70: HD 96x96 icons with subtle top-left specular sheen, soft drop shadow, and crisp dark outline
                var outline = new Color[_px.Length];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float a = 0f;
                        for (int oy = -2; oy <= 2; oy++)
                            for (int ox = -2; ox <= 2; ox++)
                            {
                                int xx = x + ox, yy = y + oy;
                                if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue;
                                float k = (ox * ox + oy * oy) <= 2 ? 1f : 0.55f;
                                a = Mathf.Max(a, _px[yy * N + xx].a * k);
                            }
                        // Soft directional drop shadow slightly below-right
                        int sx = x - 1, sy = y + 2;
                        float sh = (sx >= 0 && sx < N && sy >= 0 && sy < N) ? _px[sy * N + sx].a * 0.42f : 0f;
                        float bgA = Mathf.Clamp01(Mathf.Max(a * 0.82f, sh));
                        outline[y * N + x] = new Color(0.04f, 0.05f, 0.09f, bgA);
                    }
                var result = new Color[_px.Length];
                for (int y = 0; y < N; y++)
                {
                    float grad = (y / (float)(N - 1)) * 0.18f - 0.08f; // subtle top-to-bottom illumination
                    for (int x = 0; x < N; x++)
                    {
                        int i = y * N + x;
                        Color f = _px[i], b = outline[i];
                        if (f.a > 0.02f)
                        {
                            float hi = Mathf.Clamp01(grad + (0.5f - x / (float)N) * 0.08f);
                            f.r = Mathf.Clamp01(f.r + hi * 0.22f);
                            f.g = Mathf.Clamp01(f.g + hi * 0.22f);
                            f.b = Mathf.Clamp01(f.b + hi * 0.20f);
                        }
                        float outA = f.a + b.a * (1f - f.a);
                        Color rgb = outA > 1e-5f ? (f * f.a + b * b.a * (1f - f.a)) / outA : Color.clear;
                        result[i] = new Color(rgb.r, rgb.g, rgb.b, outA);
                    }
                }
                var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "VL_Icon_" + name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                t.SetPixels(result);
                t.Apply(true, false);
                return t;
            }
        }
    }
}
