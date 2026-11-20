using UnityEngine;
using VillageLife.Animals;
using VillageLife.Audio;
using VillageLife.Buildings;
using VillageLife.Economy;
using VillageLife.God;
using VillageLife.Graphics;
using VillageLife.Villagers;
using VillageLife.World;

namespace VillageLife.Settlements
{
    /// <summary>
    /// Stage 17: lightning that strikes whatever is at the point (a person, an animal, a building, a wolf den,
    /// a tree, a rock, water or bare ground) and the follow-up of a new lake (fishing spot, water for the village).
    /// </summary>
    public sealed partial class SettlementManager
    {
        enum StrikeTarget { Ground, Person, Animal, Building, Den, Tree, Rock, Water }

        /// <summary>
        /// One bolt at dir. Picks the closest thing within a few steps of the click, applies the effect, shows the
        /// bolt where it really hit (hit) and returns harm (fear faith = harm x 0.5 when people were hurt).
        /// Always takes effect: a bolt into the ground still scorches it and frightens the people nearby.
        /// </summary>
        public bool LightningStrike(Vector3 dir, out string message, out float harm, out Vector3 hit)
        {
            dir.Normalize();
            harm = 0f;
            hit = dir;
            float rp = _planet.Data.Radius;
            var kind = StrikeTarget.Ground;
            float best = 1.5f;   // Stage 20: the bolt falls exactly on the point; only what stands right there is hit

            VillagerData person = null;
            for (int i = 0; i < _villagerList.Count; i++)
            {
                var v = _villagerList[i];
                if (!v.Alive || v.Carried || v.Possessed || v.InArms) continue;   // never the god's own body; Stage 29: nor a baby in arms
                float d = WrathDist(v.Position, dir);
                if (d < best) { best = d; person = v; kind = StrikeTarget.Person; }
            }

            AnimalData beast = null;
            var am = AnimalManager.Instance;
            if (am != null)
            {
                var a = am.Nearest(dir, 1.8f, false);
                if (a != null && WrathDist(a.Position.normalized, dir) < best) { beast = a; best = WrathDist(a.Position.normalized, dir); kind = StrikeTarget.Animal; }
            }

            BuildingData building = null;
            SettlementRuntime owner = null;
            DangerZone den = null;
            SettlementRuntime denOwner = null;
            ResourceNode node = null;
            foreach (var rt in _runtimes)
            {
                foreach (var b in rt.Data.Buildings)
                {
                    if (b == null || b.Burned) continue;
                    if (kind == StrikeTarget.Person || kind == StrikeTarget.Animal) continue;
                    float d = WrathDist(b.Position, dir) - BuildingCatalog.Footprint(b.Type) * 0.9f;
                    if (d <= 0f && building == null) { building = b; owner = rt; kind = StrikeTarget.Building; }
                }
                foreach (var z in rt.Data.Dangers)
                {
                    if (z == null) continue;
                    if (kind != StrikeTarget.Ground) continue;
                    if (WrathDist(z.Center, dir) <= z.Radius + 1f) { den = z; denOwner = rt; kind = StrikeTarget.Den; }
                }
                foreach (var n in rt.Nodes)
                {
                    if (n == null || (n.Type != ResourceType.Wood && n.Type != ResourceType.Stone)) continue;
                    if (kind != StrikeTarget.Ground && kind != StrikeTarget.Tree && kind != StrikeTarget.Rock) continue;
                    float d = WrathDist(n.Position, dir);
                    if (d < Mathf.Min(best, 1.3f)) { best = d; node = n; kind = n.Type == ResourceType.Wood ? StrikeTarget.Tree : StrikeTarget.Rock; }
                }
            }
            // Stage 30: what the god pointed at (InteractionController.AimUnder30) is struck, whatever stands next to it
            if (AimTarget.TryTake(dir, out var aimKind, out int aimId))
            {
                switch (aimKind)
                {
                    case AimKind.Villager:
                    {
                        var av = GetVillager(aimId);
                        if (av != null && av.Alive && !av.Carried && !av.Possessed && !av.InArms) { person = av; kind = StrikeTarget.Person; }
                        break;
                    }
                    case AimKind.Animal:
                    {
                        var aa = am != null ? am.Get(aimId) : null;
                        if (aa != null && aa.Alive) { beast = aa; kind = StrikeTarget.Animal; }
                        break;
                    }
                    case AimKind.Building:
                        foreach (var art in _runtimes)
                            foreach (var ab in art.Data.Buildings)
                                if (ab != null && ab.Id == aimId && !ab.Burned) { building = ab; owner = art; kind = StrikeTarget.Building; }
                        break;
                    case AimKind.Node:
                        foreach (var art in _runtimes)
                        {
                            var an = art.GetNode(aimId);
                            if (an != null && (an.Type == ResourceType.Wood || an.Type == ResourceType.Stone)) { node = an; kind = an.Type == ResourceType.Wood ? StrikeTarget.Tree : StrikeTarget.Rock; }
                        }
                        break;
                }
            }
            if (kind == StrikeTarget.Ground && _planet.Data.IsWater(dir)) kind = StrikeTarget.Water;

            Vector3 at;
            switch (kind)
            {
                case StrikeTarget.Person:
                {
                    hit = dir;
                    at = WrathGround(hit);
                    Bolt(at, hit);
                    bool female = person.Gender == Gender.Female;
                    string who = person.FirstName;
                    var s = GetSettlement(person.SettlementId);
                    harm = WrathHurt(person, 0.5f, "удару блискавки");
                    bool died = harm >= 10f;
                    if (!died && _rng.NextDouble() < 0.35) IgniteVillager(person, PersonBurnMinutes * 0.5f);
                    int scared = WrathFrighten(hit, 14f, 12f);
                    harm += scared;
                    message = (s != null ? "«" + s.Name + "»: " : "") + "блискавка влучила в " + who + " — " +
                              (died ? WrathText.Died(female) : WrathText.Wounded(female)) +
                              (person.BurnMinutes > 0f && person.Alive ? ", одяг зайнявся" : "") +
                              (scared > 0 ? ". Налякано людей поруч: " + scared : "");
                    return true;
                }
                case StrikeTarget.Animal:
                {
                    hit = dir;
                    at = WrathGround(hit);
                    Bolt(at, hit);
                    string name = AnimalManager.KindName(beast.Kind);
                    bool tame = beast.Tame;
                    am.Damage(beast, 999f, null);
                    if (beast.Alive) am.Kill(beast, "удару блискавки");
                    int scared = WrathFrighten(hit, 10f, tame ? 6f : 2f);
                    if (tame) harm = 2f + scared;
                    message = "Блискавка вразила тварину: " + name.ToLowerInvariant() + (tame ? " (свійська — господарі в розпачі)" : "") +
                              (beast.Kind == AnimalKind.Wolf || beast.Kind == AnimalKind.Bear ? ". Хижак більше нікому не загрожує." : ".");
                    return true;
                }
                case StrikeTarget.Building:
                {
                    hit = dir;
                    at = WrathGround(hit);
                    Bolt(at, hit);
                    double now = _clock.State.TotalMinutes;
                    bool already = WrathState.IsBurning(building.Id, now);
                    if (!already) WrathIgnite(owner, building, 120f + (float)_rng.NextDouble() * 90f);
                    AudioManager.PlayAt(AudioManager.Sfx.Crackle, at);   // Stage 19
                    int scared = WrathFrighten(hit, 12f, 6f);
                    harm = 5f + scared * 0.5f;
                    message = "«" + owner.Data.Name + "»: блискавка влучила в «" + building.Name + "»" +
                              (already ? ", вогонь розгорівся ще дужче" : " і підпалила дах! Люди біжать гасити.");
                    return true;
                }
                case StrikeTarget.Den:
                {
                    hit = dir;
                    at = WrathGround(hit);
                    Bolt(at, hit);
                    denOwner.Data.Dangers.Remove(den);
                    if (_dangerObjects.TryGetValue(den.Id, out var go) && go != null) Destroy(go);
                    _dangerObjects.Remove(den.Id);
                    message = "Блискавка вигнала вовків із лігва біля «" + denOwner.Data.Name + "». Тепер там безпечно.";
                    return true;
                }
                case StrikeTarget.Tree:
                {
                    hit = dir;
                    at = WrathGround(hit);
                    Bolt(at, hit);
                    bool stood = !node.Felled;
                    node.Felled = true;
                    node.Growth = 0f;
                    GestureFx.Sparkles(at + hit * 2.5f, hit, new Color(1f, 0.55f, 0.15f), 40, 2.6f);
                    AudioManager.PlayAt(AudioManager.Sfx.Crackle, at);   // Stage 19: the split trunk crackles
                    GestureFx.Dust(at, hit);
                    DivineEffect.Beam(at, hit, new Color(1f, 0.45f, 0.1f, 0.8f), 1.4f, 6f, 2.4f);
                    WrathFrighten(hit, 8f, 2f);
                    message = stood ? "Блискавка розколола дерево: воно впало й тліє, лишилися колоди" : "Блискавка вдарила в пень, і він спалахнув";
                    return true;
                }
                case StrikeTarget.Rock:
                {
                    hit = dir;
                    at = WrathGround(hit);
                    Bolt(at, hit);
                    node.Amount = Mathf.Max(node.Amount, node.MaxAmount);
                    GestureFx.Dust(at, hit);
                    GestureFx.Sparkles(at + hit * 1.2f, hit, new Color(0.9f, 0.9f, 1f), 24, 1.2f);
                    message = "Блискавка розколола скелю: тепер камінь легко добувати";
                    return true;
                }
                case StrikeTarget.Water:
                {
                    at = WrathGround(dir);
                    Bolt(at, dir);
                    GestureFx.Splash(at, dir);
                    int fish = 0;
                    foreach (var rt in _runtimes)
                        foreach (var n in rt.Nodes)
                            if (n != null && n.Type == ResourceType.Fish && WrathDist(n.Position, dir) < 25f)
                            {
                                n.Amount = Mathf.Min(n.MaxAmount * 1.5f, n.Amount + 6f);
                                fish++;
                            }
                    message = fish > 0 ? "Блискавка вдарила у воду: оглушена риба спливла, рибалкам буде легше" : "Блискавка вдарила у воду, аж закипіли хвилі";
                    return true;
                }
                default:
                {
                    at = WrathGround(dir);
                    Bolt(at, dir);
                    GestureFx.Dust(at, dir);
                    GestureFx.Sparkles(at + dir * 0.4f, dir, new Color(1f, 0.7f, 0.3f), 18, 1.4f);
                    int scared = WrathFrighten(dir, 10f, 3f);
                    message = "Блискавка вдарила в землю" + (scared > 0 ? ": люди поруч перелякані (" + scared + ")" : "");
                    return true;
                }
            }
        }

        static void Bolt(Vector3 ground, Vector3 up)
        {
            DivineEffect.Lightning(ground, up);
            AudioManager.PlayAt(AudioManager.Sfx.Thunder, ground);
        }

        /// <summary>Stage 17: the god made a lake: the nearest village gets a fishing spot and knows it has water.</summary>
        public void OnLakeCreated(Vector3 dir, float radius)
        {
            dir.Normalize();
            var near = NearestSettlement(dir, 140f);
            if (near == null) return;
            var rt = GetRuntime(near.Id);
            if (rt == null || !_roots.TryGetValue(near.Id, out var root) || root == null) return;
            near.HasWater = true;
            Vector3 toCamp = SphericalMath.ProjectTangent(rt.Camp - dir, dir, Vector3.Cross(dir, Vector3.up));
            if (toCamp.sqrMagnitude < 1e-8f) toCamp = Vector3.Cross(dir, Vector3.right);
            Vector3 shore = SphericalMath.Rotate(dir, toCamp.normalized, radius * 0.62f / _planet.Data.Radius);
            Vector3 spot = ShoreUtil.SnapToShore(_planet.Data, shore, radius * 0.6f, 0.7f);
            if (_planet.Data.IsWater(spot)) return;
            WorldDecorator.CreateFishingSpot(root.transform, _planet, CreateNode(rt, ResourceType.Fish, spot, 25f, 12f));
            WorldDecorator.CreateWaterPoint(root.transform, _planet, CreateNode(rt, ResourceType.Water, spot, 0f, 0f));
        }
    }
}
