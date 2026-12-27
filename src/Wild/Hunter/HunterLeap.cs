// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The arithmetic of a hunting animal's leap, of what comes after it, and of who sees it.</summary>
internal static class HunterLeap
{
    /// <summary>A player's eyes over their feet, and their middle.</summary>
    internal const double Eyes = 1.6, Middle = 1;

    /// <summary>Seconds in the air for so many metres: more the farther, and never faster than it can.</summary>
    internal static double Seconds(HunterLife life, double metres) =>
        Math.Max(life.Air.Least + (life.Air.Most - life.Air.Least) * Math.Clamp(metres / life.Farthest, 0, 1), metres / life.Fastest);

    /// <summary>Metres a second up at a moment of a leap that ends <paramref name="higher"/> than it began. Beyond the end it must come down even when it leapt up a hill steeper than the last part of its arc.</summary>
    internal static double Rise(HunterLife life, double at, double lasts, double higher) =>
        (at >= lasts ? Math.Min(0, higher) : higher) / lasts + 4 * life.High / lasts * (1 - 2 * Math.Clamp(at / lasts, 0, 1));

    /// <summary>Degrees its nose is up then.</summary>
    internal static double Nose(HunterLife life, double at, double lasts, double rise, double along) =>
        Math.Atan2(rise, along) * 180 / Math.PI * life.Nose.Share * Math.Clamp(at / life.Nose.In, 0, 1) * Math.Clamp((lasts - life.Nose.Level - at) / life.Nose.In, 0, 1);

    /// <summary>What a hit takes from somebody: a share of their full health, and never so much that less than the other share is left.</summary>
    internal static double Harm(double health, double full, double share, double leaves) => Math.Max(0, Math.Min(full * share, health - full * leaves));

    /// <summary>Whether something at a place is within so many degrees of the middle of their picture.</summary>
    internal static bool Faces(in WildVisitor who, WorldPosition what, double degrees)
    {
        var to = new Vector3((float)(what.X - who.At.X), (float)(what.Y - who.At.Y - Eyes), (float)(what.Z - who.At.Z));
        if (to.LengthSquared() < 1e-6f || who.Looks.LengthSquared() < 1e-6f) return false;
        return Vector3.Dot(Vector3.Normalize(who.Looks), Vector3.Normalize(to)) >= Math.Cos(degrees * Math.PI / 180);
    }

    /// <summary>Whether they see it: it is in their picture and nothing solid is between. Later: the game can't say in this step, which is neither.</summary>
    internal static Probe Sees(in WildVisitor who, WorldPosition middle, double degrees, IPlayGround ground) =>
        Faces(who, middle, degrees) ? ground.AwaitsClear(who.At with { Y = who.At.Y + Eyes }, middle) : Probe.No;

    /// <summary>Whether nobody near sees it where it is, or would be. As long as the game can't say, somebody may.</summary>
    internal static bool Unseen(HunterLife life, WorldPosition feet, IReadOnlyList<WildVisitor> players, IPlayGround ground)
    {
        var middle = feet with { Y = feet.Y + life.Height };
        foreach (var who in players)
            if (who.Up && Flat.Of(who.At).To(Flat.Of(feet)) <= life.LosesBeyond && Sees(who, middle, life.Unseen, ground) != Probe.No)
                return false;
        return true;
    }

    /// <summary>A place behind somebody where it can come into the world: out of everybody's picture, on ground with room for it. Null: there is none at this moment.</summary>
    /// <param name="reaches">Metres of room it needs about it.</param>
    /// <param name="runs">They run: it is nearer to them then.</param>
    /// <param name="walks">The how-manieth look this is for one from which it can walk to them (<see cref="HunterComes"/>): a single place each time. Null: any place does, and six are looked at.</param>
    internal static (WorldPosition At, double Yaw)? Behind(HunterLife life, double reaches, in WildVisitor prey, bool runs, IReadOnlyList<WildVisitor> players, IPlayGround ground, ref WildDice dice, int? walks = null)
    {
        var looks = prey.Looks.X * prey.Looks.X + prey.Looks.Z * prey.Looks.Z > 1e-4f ? Math.Atan2(prey.Looks.X, prey.Looks.Z) * 180 / Math.PI : 0;
        var from = Flat.Of(prey.At);
        var (least, most) = runs ? life.BehindRunner : life.Behind;
        for (var tries = walks ?? 0; tries < (walks + 1 ?? 6); tries++)
        {
            // Straight behind them first, then more to one side or the other.
            var way = looks + 180 + (tries == 0 ? 0 : dice.Between(-60, 60));
            var place = from.Along(way, dice.Between(least, most));
            var (found, at) = ground.Ground(new(place.X, prey.At.Y + 10, place.Z), 20);
            if (found != Probe.Yes || ground.Water(at) || !Unseen(life, at, players, ground) || !Room(at)) continue;
            return (at, place.Toward(from));
        }
        return null;

        bool Room(WorldPosition at)
        {
            var chest = at with { Y = at.Y + life.Height };
            for (var way = 0; way < 360; way += 90)
            {
                var to = Flat.Of(at).Along(way, reaches);
                var (found, ground2) = ground.Ground(new(to.X, at.Y + WildNumbers.StepUp, to.Z), 2 * WildNumbers.StepUp);
                if (found != Probe.Yes || ground.Water(ground2) || ground.Clear(chest, ground2 with { Y = ground2.Y + life.Height }) != Probe.Yes) return false;
            }
            return true;
        }
    }
}

/// <summary>
/// A place behind somebody, and the way from it straight on to where it leaps from, by the same looks ahead as when it creeps: behind a rock or under a wall it went to and fro for minutes and never came. Measured more kindly than that, it
/// came under slopes it doesn't get up (all-38). The way is looked at bit by bit: the whole of it takes some twenty questions to the ground, and all animals together have 64 in one step.
/// </summary>
/// <param name="prey">Who it is behind.</param>
/// <param name="walks">The how-manieth look for such a place this is.</param>
internal sealed class HunterComes(HunterLife life, in WildVisitor prey, (WorldPosition At, double Yaw) place, int walks)
{
    /// <summary>So many looks for a place from which it creeps straight up to them, and then as many for one without a wall between, where it has to go aside on its way.</summary>
    internal const int Looks = 10;
    /// <summary>Metres up or down for every metre on, from which on it is a wall.</summary>
    private const double Wall = 0.9;
    /// <summary>Looks ahead in one step, of two questions each. The longest way is through in four steps, before the next place is looked for.</summary>
    private const int AStep = 3;

    private readonly double _far = Flat.Of(place.At).To(Flat.Of(prey.At)) - life.LeapsWithin, _climbs = walks < Looks ? WildNumbers.StepUp / WildNumbers.Stride : Wall, _height = life.Height;
    private WorldPosition _at = place.At;
    private double _gone;

    internal uint Prey { get; } = prey.Id;
    internal (WorldPosition At, double Yaw) Place { get; } = place;

    /// <summary>The next bit of the way. Yes: it can walk all of it. Later: so far it can.</summary>
    internal Probe Step(IPlayGround ground)
    {
        for (var look = 0; look < AStep && _gone < _far; look++)
        {
            var (found, next) = PlayWalk.Free(ground, _at, Place.Yaw, PlayWalk.Ahead, _height, false, _climbs);
            if (found != Probe.Yes) return Probe.No;
            (_at, _gone) = (next, _gone + PlayWalk.Ahead);
        }
        return _gone < _far ? Probe.Later : Probe.Yes;
    }
}
