// SPDX-License-Identifier: MIT
// What a blow does to the mounts and riders that no hit of the game could do: a dragon's (src/Dragon/Hunt/HuntMounts.cs).
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Somebody whom a blow has thrown out of the saddle.</summary>
/// <param name="Lets">What the claws or the shell of what they sat on let through of it: the game asks for that only while they sit there.</param>
/// <param name="Up">They came off up in the air: they fall without harm, and can glide.</param>
internal readonly record struct ThrownOff(double Lets, bool Up);

internal sealed partial class SaddleCoordinator
{
    /// <summary>Mounts that are shoved as soon as nobody sits on them: while somebody does, the reins say how fast they go.</summary>
    private readonly List<(EntityId Horse, Vector3 Way, double Until)> _shoves = [];
    /// <summary>Those that are being shoved.</summary>
    private readonly Dictionary<EntityId, Shoving> _shoving = [];

    /// <summary>Every mount that is there, with somebody on it or without.</summary>
    internal IReadOnlyCollection<HorseBody> Bodies => _horses.Values;

    /// <summary>A blow throws somebody out of the saddle: the seat lets go of them right where they are, in this step or as soon as it can. Null: they sit on none of these.</summary>
    internal ThrownOff? ThrowsOff(EntityId rider, EntityId by)
    {
        foreach (var ride in _rides.Values)
        {
            if (ride.Rider != rider || !ride.IsCurrent()) continue;
            ThrownOff off = new(ride.Lets(by), ride.Up);
            (ride.Thrown, ride.ThrownTill) = (true, _clock + HuntUnseats.Most);
            End(ride);
            return off;
        }
        return null;
    }

    /// <summary>
    /// A blow lands on a mount. It is no hit: Kiln takes none on a pet but from the creatures it fights, and a dragon is none of those. Straight from its health goes what its own armor, and its claws
    /// or shell if somebody holds them up, let through.
    /// </summary>
    /// <param name="share">Of its health, by what gets through to it (<see cref="HuntHarm.OnMount"/>).</param>
    /// <param name="way">The way it is shoved, one metre long; nothing: not at all.</param>
    /// <param name="covers">Whether claws or a shell help against it: not against ground that burns.</param>
    /// <returns>The share of its health that is gone.</returns>
    internal double Struck(EntityId horse, EntityId by, Func<double, double> share, Vector3 way, bool covers)
    {
        if (!_horses.TryGetValue(horse, out var body) || _host.IsHorseDead(horse)) return 0;
        var lets = covers && On(horse) is [var ride, ..] ? ride.Lets(by) : 1;
        var takes = share(lets / Math.Max(0.01, _host.Rules.HealthFactor * body.Toughness(_host.Rules)));
        if (takes <= 0) return 0;
        _host.Loses(horse, takes);
        if (way != default) _shoves.Add((horse, way, _clock + HuntUnseats.Most));
        return takes;
    }

    private void Shoves(double seconds)
    {
        for (var i = _shoves.Count - 1; i >= 0; i--)
        {
            var (horse, way, until) = _shoves[i];
            var there = _horses.ContainsKey(horse) && !_host.IsHorseDead(horse) && _clock <= until;
            if (there && !RiderOf(horse).IsNone) continue;
            _shoves.RemoveAt(i);
            // What swims or is off the ground has nothing to be shoved over.
            if (!there || _shoving.ContainsKey(horse) || _host.Swims(horse) || _host.InAir(horse) == true) continue;
            if (_host.Shoved(horse) is { } body) _shoving[horse] = new(body, new Vector2(way.X, way.Z) * HuntShoves.Fast, HuntShoves.Up);
        }
        foreach (var (horse, shove) in _shoving.ToArray())
        {
            var goesOn = false;
            // Whoever gets on has it to themselves at once.
            if (_horses.ContainsKey(horse) && !_host.IsHorseDead(horse) && RiderOf(horse).IsNone) Quietly(() => goesOn = shove.Step(seconds));
            if (goesOn) continue;
            _shoving.Remove(horse);
            Quietly(shove.Dispose);
        }
    }
}
