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
    }
}
