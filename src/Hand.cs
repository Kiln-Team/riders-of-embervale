// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Which part of an animal a prompt belongs to: there it is drawn (<see cref="PromptSpots"/>), and from there somebody reaches it.</summary>
internal enum PromptPart : byte
{
    /// <summary>To get on: beside the saddle.</summary>
    Saddle,
    /// <summary>To feed it, and whatever else it gets or gives with its mouth.</summary>
    Muzzle,
    Tail,
    /// <summary>It lies there and is to be helped up.</summary>
    Lying,
    /// <summary>To get on while it holds its back down for that (<see cref="IPlayLife.Low"/>).</summary>
    Low,
}

/// <summary>
/// From where somebody has an animal's prompt. It is measured from its skin (<see cref="MountTimes.Outline"/>) and not from its middle, so that nobody has to stand in the chest of a long one: with an arm
/// stretched out from beside it or before its nose. These are the numbers for all prompts on animals, wild and tamed. The games some of them play have a rule of their own for who may do the
/// next thing (<see cref="IWildPlay.Offer"/>); whoever that names has the prompt where they stand.
/// </summary>
internal static class Hand
{
    /// <summary>So far from its skin at least.</summary>
    internal const double Arm = 1.5;
    /// <summary>So much higher or lower than its feet somebody stands on any ground; and on a slope, where the ground goes evenly from one to the other.</summary>
    internal const double Step = 1.2, Slope = 2.6;
    /// <summary>Of the height between the two, how much the ground halfway may be off its own half: more is an edge.</summary>
    private const double Even = 0.35;
    /// <summary>It is fed from before its nose or from beside its neck and its shoulders, down to so far ahead of its middle.</summary>
    private const float Shoulder = -0.5f;

    internal static PromptPart PartOf(string key) => key switch
    {
        "cool/pour" or "prompt/feed" or "prompt/lay-meat" or "prompt/take-back" or "prompt/take-along" => PromptPart.Muzzle,
        "prompt/tug-tail" => PromptPart.Tail,
        "prompt/help-up" => PromptPart.Lying,
        _ => PromptPart.Saddle,
    };

    /// <summary>How far from its skin its prompts are taken. Before its nose that is as far as its file says somebody is offered one (from its middle).</summary>
    internal static double ArmTo(Mount mount) => Math.Max(Arm, (mount.Wild?.OffersWithin ?? Prompts.Reach) - mount.Times.Outline.Front);

    /// <summary>From how far off its middle at most, wherever one stands around it: Kiln has to take the press from there.</summary>
    internal static double Farthest(Mount mount) => mount.Times.Outline.Corners.Max(corner => corner.Length()) + ArmTo(mount);

    /// <summary>Where somebody stands on it, seen from above: x to its right, y ahead, in metres of one as big as it is made.</summary>
    internal static Vector2 On(WorldPosition animal, double yaw, WorldPosition who, float size = 1)
    {
        var (sin, cos) = Math.SinCos(yaw * Math.PI / 180);
        double x = who.X - animal.X, z = who.Z - animal.Z;
        return new((float)((x * cos - z * sin) / size), (float)((x * sin + z * cos) / size));
    }

    /// <summary>Metres to its skin; 0 for whoever stands in its room already.</summary>
    internal static double Skin(Mount mount, Vector2 at, float size = 1) => mount.Times.Outline.Far(at) * size;

    /// <summary>Whether somebody who stands there has this prompt on it.</summary>
    internal static bool Reaches(Mount mount, string key, WorldPosition animal, double yaw, WorldPosition who, float size = 1)
    {
        if (Math.Abs(who.Y - animal.Y) > Slope) return false;
        var at = On(animal, yaw, who, size);
        if (Skin(mount, at, size) > ArmTo(mount)) return false;
        return PartOf(key) switch
        {
            PromptPart.Muzzle => key != "prompt/feed" || at.Y >= Shoulder,
            // Kiln counts both from place to place, up and down as well.
            PromptPart.Lying => who.DistanceTo(animal) <= HorseKinds.ReviveRange,
            PromptPart.Saddle => who.DistanceTo(animal) <= mount.Times.Reach && GetsOn(mount, at),
            _ => true,
        };
    }

    /// <summary>From there they can walk to where one gets on it. From farther off they would be thrown into the saddle (<see cref="ClimbWay.Plan"/>), so nobody is offered that.</summary>
    internal static bool GetsOn(Mount mount, Vector2 at) =>
        MountOutline.Length(mount.Times.WayTo(Sides.Of(new(at.X, 0, at.Y)), at)) <= mount.Times.LongestWalk;

    /// <summary>Nobody has a prompt from over the edge of a cliff or from under it: so much higher or lower on a slope, and not down a wall.</summary>
    /// <param name="ground">The ground under a place; Later: ask again. Asked only where they stand much higher or lower.</param>
    internal static Probe OnOneGround(WorldPosition animal, WorldPosition who, Func<WorldPosition, double, (Probe Found, WorldPosition At)> ground)
    {
        var up = Math.Abs(who.Y - animal.Y);
        if (up <= Step) return Probe.Yes;
        if (up > Slope) return Probe.No;
        var (found, at) = ground(new((who.X + animal.X) / 2, Math.Max(who.Y, animal.Y) + 0.5, (who.Z + animal.Z) / 2), up + 1);
        return found != Probe.Yes ? found : Math.Abs(at.Y - (who.Y + animal.Y) / 2) <= Even * up ? Probe.Yes : Probe.No;
    }
}
