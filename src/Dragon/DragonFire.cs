// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a dragon's fire does to one of them in this step.</summary>
/// <param name="Share">Of their full health, before armour.</param>
/// <param name="Kills">One of the shroud's creatures: nothing is left of it.</param>
internal readonly record struct DragonBurn(EntityId Entity, double Share, bool Kills = false);

/// <summary>The strip of ground a dive burns. The jet runs along it, and behind it the grass burns for a while. It hurts players and the shroud's creatures;
/// buildings, plants, pets and everybody else are never even asked for, and whoever is at their base is safe.</summary>
internal sealed class DragonFire(Vector3 from, Vector3 to, double lasts, DragonRules rules)
{
    private sealed class Burnt { internal double Took, Next; internal bool Jet; }

    private readonly Dictionary<EntityId, Burnt> _burnt = [];
    private double _now, _stops = double.MaxValue;
    /// <summary>Seconds the jet stays on a place: a whole step of the server at least.</summary>
    private const double JetStays = 0.15;
    private double _stays = JetStays;

    internal Vector3 From { get; } = from;
    internal Vector3 To { get; } = to;
    /// <summary>Seconds the jet runs along it.</summary>
    internal double Lasts => lasts;
    internal double Long { get; } = Vector3.Distance(from, to);
    /// <summary>How far the jet has come, in metres.</summary>
    internal double Front => Math.Min(Long * Math.Clamp(_now / lasts, 0, 1), _stops);
    /// <summary>The jet goes out before it has come to the end: beyond that nothing burns.</summary>
    internal void Stops() => _stops = Front;
    /// <summary>Nothing burns any more.</summary>
    internal bool Out => _now >= lasts + DragonNumbers.StripBurns;

    /// <summary>Metres along the strip if a place lies on it.</summary>
    internal double? Along(Vector3 at, double more = 0)
    {
        var line = (To - From) / (float)Long;
        var off = at - From;
        var on = Vector3.Dot(off, line);
        var aside = off - line * on;
        return on >= -more && on <= Long + more && DragonPrey.Flat(aside) <= DragonNumbers.StripWide + more && Math.Abs(aside.Y) <= DragonNumbers.StripHigh ? on : null;
    }

    /// <summary>The fire burns on.</summary>
    /// <param name="behindWall">Whether something solid stands between the dragon's mouth and one of them. Asked only for whom the jet meets. Null: nobody could look in this step.</param>
    internal IReadOnlyList<DragonBurn> Step(double seconds, IReadOnlyList<DragonVisitor> players, IReadOnlyList<DragonCreature> creatures, Func<Vector3, bool?> behindWall)
    {
        (_now, _stays) = (_now + seconds, Math.Max(JetStays, seconds));
        List<DragonBurn> burns = [];
        foreach (var creature in creatures)
            if (creature is { Up: true, Boss: false } && Meets(creature.Entity, creature.At, behindWall, out _)) burns.Add(new(creature.Entity, 1, Kills: true));
        foreach (var player in players)
        {
            if (!player.Up || player.Flies || player.AtBase || DragonPrey.Spared(player, rules)) continue;
            var takes = 0.0;
            if (Meets(player.Entity, player.At, behindWall, out var burnt))
                takes += DragonNumbers.JetTakes * (player.Rolls ? rules.ThroughRoll : player.Shield ? rules.ThroughShield : 1);
            // Burning grass: whoever stands in it, and it needs a moment.
            if (Along(player.At) is { } on && Burns(on))
            {
                burnt ??= _burnt[player.Entity] = new() { Next = _now + DragonNumbers.GroundEvery };
                if (_now >= burnt.Next)
                {
                    burnt.Next = _now + DragonNumbers.GroundEvery;
                    takes += DragonNumbers.GroundTakes;
                }
            }
            if (burnt is null || (takes = Math.Min(takes, DragonNumbers.TakesMost - burnt.Took)) <= 0) continue;
            burnt.Took += takes;
            burns.Add(new(player.Entity, takes));
            if (rules.HorsesBurn && !player.Horse.IsNone) burns.Add(new(player.Horse, takes));
        }
        return burns;
    }

    /// <summary>The jet comes over somebody in this step, for the first time.</summary>
    private bool Meets(EntityId who, Vector3 at, Func<Vector3, bool?> behindWall, out Burnt? burnt)
    {
        burnt = _burnt.GetValueOrDefault(who);
        // Where the jet is now, and where it has just been.
        if (burnt is { Jet: true } || Along(at) is not { } on || on > Front || Since(on) > _stays) return false;
        // Nobody gets burnt through a wall because nobody could look: that is asked again in the next step, for as long as the jet is there.
        if (behindWall(at) is not { } wall) return false;
        burnt ??= _burnt[who] = new();
        (burnt.Jet, burnt.Next) = (true, _now + DragonNumbers.GroundEvery);
        return !wall;
    }

    /// <summary>Seconds since the jet went over a place on the strip.</summary>
    private double Since(double on) => _now - on / Long * lasts;

    private bool Burns(double on) => on <= Front && Since(on) is >= 0 and < DragonNumbers.StripBurns;
}
