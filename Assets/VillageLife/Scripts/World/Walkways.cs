using System.Collections.Generic;
using UnityEngine;

namespace VillageLife.World
{
    /// <summary>
    /// Stage 24: wooden decks on stilts and piers over the water (villages on the water). Everything that asks
    /// PlanetData.IsWater sees them as dry land (people walk, stand, sleep and build there) and Planet.TryGetGround
    /// puts things on the planks. Rebuilt from the settlement data (SettlementManager.BuildWalkways), never saved.
    /// </summary>
    public static class Walkways
    {
        public struct Deck { public int Owner; public Vector3 Center; public float Radius, Height; }
        public struct Pier { public int Owner; public Vector3 A, B; public float HalfWidth, Height; }

        static readonly List<Deck> Decks = new List<Deck>();
        static readonly List<Pier> Piers = new List<Pier>();

        public static int Count => Decks.Count + Piers.Count;
        public static IReadOnlyList<Deck> AllDecks => Decks;
        public static IReadOnlyList<Pier> AllPiers => Piers;

        public static void Clear() { Decks.Clear(); Piers.Clear(); }

        public static void RemoveOwner(int owner)
        {
            Decks.RemoveAll(d => d.Owner == owner);
            Piers.RemoveAll(p => p.Owner == owner);
        }

        public static void AddDeck(int owner, Vector3 center, float radius, float height) =>
            Decks.Add(new Deck { Owner = owner, Center = center.normalized, Radius = radius, Height = height });

        public static void AddPier(int owner, Vector3 a, Vector3 b, float halfWidth, float height) =>
            Piers.Add(new Pier { Owner = owner, A = a.normalized, B = b.normalized, HalfWidth = halfWidth, Height = height });

        /// <summary>Height above sea level of the planks at dir (the highest walkway there); false where there is none.</summary>
        public static bool TryHeight(Vector3 dir, float planetRadius, out float height)
        {
            height = 0f;
            if (Decks.Count == 0 && Piers.Count == 0) return false;
            dir.Normalize();
            bool found = false;
            for (int i = 0; i < Decks.Count; i++)
            {
                var d = Decks[i];
                float chord = (dir - d.Center).magnitude * planetRadius;
                if (chord > d.Radius) continue;
                if (!found || d.Height > height) height = d.Height;
                found = true;
            }
            for (int i = 0; i < Piers.Count; i++)
            {
                var p = Piers[i];
                Vector3 ab = (p.B - p.A) * planetRadius, ap = (dir - p.A) * planetRadius;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-6f ? Mathf.Clamp01(Vector3.Dot(ap, ab) / len2) : 0f;
                if ((ap - ab * t).sqrMagnitude > p.HalfWidth * p.HalfWidth) continue;
                if (!found || p.Height > height) height = p.Height;
                found = true;
            }
            return found;
        }

        public static bool Covers(Vector3 dir, float planetRadius) => TryHeight(dir, planetRadius, out _);

        // ------------------------------------------------------------------ Stage 31: raised fields
        // Bug report «в текстури поля входе» (the god in a girl's body stood knee-deep in the furrows of a field): a field
        // is a flat soil slab put on the HIGHEST ground point of its square (BuildingView.Fit) with an earth bank under
        // the low side, but people inside it followed the terrain under the slab, so on any slope their legs went into
        // the soil and the furrows. A field now registers its top surface here and Planet.TryGetGround puts people (and
        // anything else placed on the ground) on that surface inside the square. Not saved: rebuilt by the views.
        public struct Platform31 { public int Owner; public Vector3 Center, Right, Fwd; public float HalfX, HalfZ, Top; }
        static readonly List<Platform31> Platforms31 = new List<Platform31>();
        /// <summary>True while a building samples the bare ground for its own foundation.</summary>
        public static bool IgnorePlatforms31;

        /// <summary>The top of a raised square (distance from the planet centre); owner = the view that made it.</summary>
        public static void SetPlatform31(int owner, Vector3 centerDir, Vector3 right, Vector3 fwd, float halfX, float halfZ, float top)
        {
            RemovePlatform31(owner);
            Platforms31.Add(new Platform31 { Owner = owner, Center = centerDir.normalized, Right = right.normalized, Fwd = fwd.normalized, HalfX = halfX, HalfZ = halfZ, Top = top });
        }

        public static void RemovePlatform31(int owner)
        {
            for (int i = Platforms31.Count - 1; i >= 0; i--) if (Platforms31[i].Owner == owner) Platforms31.RemoveAt(i);
        }

        /// <summary>Distance from the planet centre of the raised surface at dir; false outside every raised square.</summary>
        public static bool TryPlatformTop31(Vector3 dir, float planetRadius, out float top)
        {
            top = 0f;
            if (IgnorePlatforms31 || Platforms31.Count == 0) return false;
            dir.Normalize();
            bool found = false;
            for (int i = 0; i < Platforms31.Count; i++)
            {
                var p = Platforms31[i];
                Vector3 d = (dir - p.Center) * planetRadius;
                if (d.sqrMagnitude > 100f) continue;
                if (Mathf.Abs(Vector3.Dot(d, p.Right)) > p.HalfX || Mathf.Abs(Vector3.Dot(d, p.Fwd)) > p.HalfZ) continue;
                if (!found || p.Top > top) top = p.Top;
                found = true;
            }
            return found;
        }
    }
}
