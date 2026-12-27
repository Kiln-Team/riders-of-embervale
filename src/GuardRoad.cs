// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>A short look ahead, repeated as the body moves. A leap needs a safe landing before takeoff.</summary>
internal static class GuardRoad
{
    internal static bool Clear(IHorseGuardHost host, WorldPosition start, WorldPosition to) =>
        start == to || host.Clear(start with { Y = start.Y + 1 }, to with { Y = to.Y + 1 }) == Probe.Yes;

    internal static bool Approach(IHorseGuardHost host, HorseBody body, WorldPosition start, WorldPosition to)
    {
        if (!host.Swims(body.Horse)) return Safe(host, start, to);
        // Never lead a mount into deep water. One already afloat can snap within reach.
        foreach (var move in body.Mount.KeyMoves)
            if (move.Grabs is { Water: not null } grab && Pouncing.Flat(start, to) <= grab.Reach &&
                Math.Abs(start.Y - to.Y) <= move.Height)
                return !host.Danger(start, swimming: true) && !host.Danger(to, swimming: true) && Clear(host, start, to);
        return false;
    }

    // Ground rays miss bodies and narrow props. Try one short step sideways and
    // slightly back from the obstruction. Keep the regular ground and hazard checks.
    internal static WorldPosition? Around(IHorseGuardHost host, WorldPosition from, WorldPosition target, WorldPosition owner, bool otherSide)
    {
        var flat = Pouncing.Flat(from, target);
        if (flat < 6 || !double.IsFinite(flat)) return null;
        var x = (target.X - from.X) / flat;
        var z = (target.Z - from.Z) / flat;
        var side = (owner.X - from.X) * z - (owner.Z - from.Z) * x;
        var right = Pouncing.Flat(from, owner) < 3 ? side <= 0 : !otherSide;
        for (var i = 0; i < 2; i++)
        {
            var across = right ? 3.5 : -3.5;
            var via = new WorldPosition(from.X + across * z - x * 0.4, from.Y, from.Z - across * x - z * 0.4);
            if (Safe(host, from, via)) return via;
            right = !right;
        }
        return null;
    }

    internal static bool Safe(IHorseGuardHost host, WorldPosition start, WorldPosition to, bool landing = false)
    {
        var flat = Pouncing.Flat(start, to);
        if (!double.IsFinite(flat) || !double.IsFinite(to.Y) || !double.IsFinite(start.Y)) return false;
        var far = landing ? flat : Math.Min(flat, 4.5);
        var count = Math.Max(1, (int)Math.Ceiling(far / 1.5));
        var last = start;
        for (var i = 1; i <= count; i++)
        {
            var share = flat < 0.01 ? 1 : far * i / count / flat;
            var at = new WorldPosition(double.Lerp(start.X, to.X, share), last.Y + 1.1, double.Lerp(start.Z, to.Z, share));
            if (host.Ground(at, 2.5) is not (Probe.Yes, var feet) || Math.Abs(feet.Y - last.Y) > 1.2 ||
                host.Danger(feet) || !Clear(host, last, feet)) return false;
            last = feet;
        }
        return far < flat || Math.Abs(last.Y - to.Y) <= 1.5;
    }
}
