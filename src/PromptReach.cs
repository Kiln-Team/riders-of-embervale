// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

/// <summary>The animal whose prompt a player has just now.</summary>
/// <param name="Body">None: no animal's, also where the game itself would give them one.</param>
/// <param name="Offer">The game's own number of that prompt.</param>
/// <param name="Part">Where on the animal it is drawn.</param>
/// <param name="Over">Only this other thing gives way, and only while they clearly look at the animal.</param>
internal readonly record struct Reached(EntityId Body, uint Offer = 0, PromptPart Part = PromptPart.Saddle, EntityId Over = default)
{
    internal bool Before => !Over.IsNone;
}

/// <summary>What <see cref="PromptReach"/> asks of the running game.</summary>
internal interface IReachHost
{
    EntityTransform? TransformOf(EntityId entity);
    /// <summary>Everybody in the world, where they stand and which way they look (without length: nobody knows).</summary>
    IEnumerable<(EntityId Who, WorldPosition At, Vector3 Looks)> Players { get; }
    /// <summary>The game lets them take up something now. False: they are at something else, sit on an animal, or are down.</summary>
    bool MayReach(EntityId player);
    /// <summary>The game's number of the prompt that is on this body; 0: there is none yet.</summary>
    uint OfferOn(EntityId body);
    /// <summary>Whether nothing of the land and of what is built stands between two places.</summary>
    Probe Clear(WorldPosition from, WorldPosition to);
    (Probe Found, WorldPosition At) Ground(WorldPosition from, double down);
    /// <summary>The other thing the game has for them at this moment, a chest or a plant; none: there is none.</summary>
    EntityId OtherThing(EntityId player);
    /// <summary>Whether <paramref name="other"/> always gives way to <paramref name="animal"/> (e.g. a mount's bed or stall yields to the mount standing on it).</summary>
    bool YieldsTo(EntityId other, EntityId animal) => false;
    /// <summary>What they have from now on. Null: the game's own choice stands.</summary>
    void Gives(EntityId player, Reached? what);
    void Failed(Exception error);
}

/// <summary>
/// Whose prompt a player has. The game gives them what is within 1.25 m of their feet, measured to the narrow post in an animal's middle that one bumps into: at a horse that is under its neck, and at a
/// crocodile nowhere, since its game asks for more distance than that. So the mod picks among the animals by itself: from their skin (<see cref="Hand"/>), the nearest first, and never through a wall or over
/// the edge of a cliff.
/// </summary>
internal sealed class PromptReach(IReachHost host)
{
    /// <summary>Another animal has to be so much nearer before the prompt goes over to it.</summary>
    internal const double Stays = 0.25;
    /// <summary>Steps between two looks for something in the way.</summary>
    internal const int LooksEvery = 6;
    /// <summary>Somebody's eyes over their feet, and the animal's flank, by the height of its back.</summary>
    private const double Eyes = 1.5;
    private const float Flank = 0.75f;
    /// <summary>So many degrees nearer to where they look the animal has to be than another thing that is there too.</summary>
    internal const double Clearly = 25;

    private sealed class One
    {
        internal Reached? Has;
        internal int Step;
        /// <summary>What was seen of the way to each animal, and in which step.</summary>
        internal readonly Dictionary<EntityId, (bool Open, int At, WorldPosition Player, WorldPosition Body, bool Plays)> Ways = [];
    }

    private readonly Dictionary<EntityId, One> _players = [];
    private readonly HashSet<EntityId> _here = [];
    // The number is on the body, the same for every player in this step.
    private readonly Dictionary<EntityId, uint> _offers = [];

    internal Reached? Of(EntityId player) => _players.GetValueOrDefault(player)?.Has;

    /// <summary>The tick thread, every step.</summary>
    internal void Step(IReadOnlyDictionary<EntityId, LitPrompt> lit)
    {
        if (lit.Count == 0 && _players.Count == 0) return;
        try { Pick(lit); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Reset();
            host.Failed(e);
        }
    }

    /// <summary>The search stopped, possibly halfway through the list of players. Leave every prompt to the game.</summary>
    internal void Reset()
    {
        foreach (var (who, one) in _players) Gives(who, one, null);
        _players.Clear();
    }

    private void Pick(IReadOnlyDictionary<EntityId, LitPrompt> lit)
    {
        _offers.Clear();
        _here.Clear();
        if (lit.Count > 0)
        {
            var animals = lit.Select(one => (Body: one.Key, Prompt: one.Value, Is: host.TransformOf(one.Key))).Where(one => one.Is is not null).ToList();
            foreach (var (who, at, looks) in host.Players)
            {
                // Farther from every animal than any of them is taken from: the game's own choice stands, and nothing is asked.
                if (!animals.Exists(one => Nearby(one.Is!.Value.Position, at))) continue;
                _here.Add(who);
                if (!_players.TryGetValue(who, out var one)) _players[who] = one = new();
                one.Step++;
                Gives(who, one, host.MayReach(who) ? For(who, one, at, looks, animals) : null);
            }
        }
        foreach (var gone in _players.Keys.Where(who => !_here.Contains(who)).ToArray())
        {
            Gives(gone, _players[gone], null);
            _players.Remove(gone);
        }
    }

    /// <summary>No animal's prompt is taken from as far as this.</summary>
    private const double Around = 12;
    private static bool Nearby(WorldPosition there, WorldPosition at) => Math.Abs(there.X - at.X) < Around && Math.Abs(there.Z - at.Z) < Around;

    private void Gives(EntityId who, One one, Reached? what)
    {
        if (one.Has == what) return;
        one.Has = what;
        host.Gives(who, what);
    }

    private Reached For(EntityId who, One one, WorldPosition at, Vector3 looks, List<(EntityId Body, LitPrompt Prompt, EntityTransform? Is)> animals)
    {
        List<(double Far, EntityId Body, LitPrompt Prompt, EntityTransform Is)> near = [];
        EntityId hide = default;
        var hideFar = double.MaxValue;
        foreach (var (body, prompt, there) in animals)
        {
            var animal = there!.Value;
            if (!Nearby(animal.Position, at)) continue;
            if (!prompt.Reader.IsNone && prompt.Reader != who)
            {
                // A non-mount prop (e.g. a dragon's neck prompt) is not recognized by DrawnLooks on the client,
                // so send its id in Over when stripping it for non-owners.
                if (prompt.Mount is null && Flat.Of(at).To(Flat.Of(animal.Position)) is var dist && dist <= Math.Max(prompt.Within, 2.5) && dist < hideFar)
                    (hide, hideFar) = (body, dist);
                continue;
            }
            double far;
            if (prompt.Mount is { } mount)
            {
                var (yaw, size) = (ClimbWay.Yaw(animal.Rotation), SaddlePolicy.ResolveBodyScale(there));
                if ((!prompt.Plays || prompt.Reader.IsNone) && !Hand.Reaches(mount, prompt.Key, animal.Position, yaw, at, size)) continue;
                far = Hand.Skin(mount, Hand.On(animal.Position, yaw, at, size), size);
            }
            else if ((far = Flat.Of(at).To(Flat.Of(animal.Position))) > prompt.Within) continue;
            near.Add((one.Has?.Body == body ? far - Stays : far, body, prompt, animal));
        }
        foreach (var (_, body, prompt, animal) in near.OrderBy(one => one.Far))
        {
            if (!Open(one, body, prompt, animal, at)) continue;
            if (!_offers.TryGetValue(body, out var offer)) _offers[body] = offer = host.OfferOn(body);
            if (offer == 0) continue;
            var part = Hand.PartOf(prompt.Key);
            if (part == PromptPart.Saddle && prompt is { Plays: true, Mount.Wild.Plays.Low: not null }) part = PromptPart.Low;
            return new(body, offer, part, Before(who, one, body, prompt.Mount, animal, at, looks));
        }
        return hide.IsNone ? default : new(EntityId.None, 0, PromptPart.Saddle, hide);
    }

    /// <summary>Nothing is between them, as far as the last look says.</summary>
    private bool Open(One one, EntityId body, LitPrompt prompt, EntityTransform animal, WorldPosition at)
    {
        // Even one slow step can take somebody around a wall or over a ledge.
        var known = one.Ways.TryGetValue(body, out var last) && last.Plays == prompt.Plays &&
            last.Player.DistanceTo(at) <= Stays && last.Body.DistanceTo(animal.Position) <= Stays;
        if (known && one.Step - last.At < LooksEvery) return last.Open;
        var way = Way(prompt, animal, at);
        // It couldn't be looked at in this step: what was seen before holds, and it is asked again in the next one.
        if (way == Probe.Later) return known && last.Open;
        one.Ways[body] = (way == Probe.Yes, one.Step, at, animal.Position, prompt.Plays);
        return way == Probe.Yes;
    }

    private Probe Way(LitPrompt prompt, EntityTransform animal, WorldPosition at)
    {
        var eyes = at with { Y = at.Y + Eyes };
        if (prompt.Mount is not { } mount) return Math.Abs(animal.Position.Y - at.Y) > Hand.Slope ? Probe.No : host.Clear(eyes, animal.Position);
        var level = prompt.Plays ? Probe.Yes : Hand.OnOneGround(animal.Position, at, host.Ground);
        if (level != Probe.Yes) return level;
        var size = SaddlePolicy.ResolveBodyScale(animal);
        var on = Hand.On(animal.Position, ClimbWay.Yaw(animal.Rotation), at, size);
        // They touch it.
        if (mount.Times.Outline.Far(on) <= 0) return Probe.Yes;
        var (skin, back) = (mount.Times.Outline.Skin(on), mount.Times.Seat.Position.Y);
        var flank = host.Clear(eyes, SaddleRoom.InWorld(animal, new Vector3(skin.X, back * Flank, skin.Y) * size));
        // A stone or a hump of the ground before its feet isn't a wall: they see its back over it.
        return flank != Probe.No ? flank : host.Clear(eyes, SaddleRoom.InWorld(animal, new Vector3(0, back + 0.2f, mount.Times.Seat.Position.Z) * size));
    }

    /// <summary>A chest or a plant that lies there has its prompt as it always had, unless they plainly look at the animal or the prop yields to the animal.</summary>
    private EntityId Before(EntityId who, One one, EntityId body, Mount? mount, EntityTransform animal, WorldPosition at, Vector3 looks)
    {
        if (host.OtherThing(who) is not { IsNone: false } other) return default;
        if (host.YieldsTo(other, body)) return other;
        if (new Vector2(looks.X, looks.Z).LengthSquared() < 0.01f || host.TransformOf(other) is not { } thing) return default;
        var view = Math.Atan2(looks.X, looks.Z) * 180 / Math.PI;
        var clearly = one.Has is { Before: true } has && has.Body == body && has.Over == other ? Clearly / 2 : Clearly;
        return Off(view, at, thing.Position) - ToAnimal() >= clearly ? other : default;

        // By the part of it that is nearest to their view.
        double ToAnimal() => mount is null ? Off(view, at, animal.Position) : mount.Times.Outline.Corners.Append(default).Min(corner => Off(view, at, SaddleRoom.InWorld(animal, new Vector3(corner.X, 0, corner.Y) * SaddlePolicy.ResolveBodyScale(animal))));
    }

    private static double Off(double view, WorldPosition from, WorldPosition to) =>
        Flat.Of(from).To(Flat.Of(to)) < 0.05 ? 0 : Math.Abs(Handling.Off(Flat.Of(from).Toward(Flat.Of(to)), view));
}
