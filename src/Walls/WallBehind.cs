// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The foot of the wall it has come down head first, and which way is straight away from there.</summary>
internal readonly record struct WallBehind(WorldPosition Foot, Vector3 Away)
{
    /// <summary>Its tail is long: as it walks off, that still lies up the rock behind it, and comes down by and by (<see cref="Clings.TailAlong"/>).</summary>
    /// <param name="speed">Metres a second.</param>
    internal double Tail(Clings how, EntityTransform body, double speed)
    {
        var looks = Vector3.Dot(Ride.AheadOf(body.YawDegrees), Away);
        var off = Vector3.Dot(WallSense.Delta(body.Position, Foot), Away);
        return looks > 0.05f ? how.TailAlong(off / looks + speed * how.TailAhead) : 0;
    }
}

/// <summary>Those that stand with such a wall behind them and nobody on them any more. Their tail stays up the rock, and comes down as they walk away. It is told only as that changes.</summary>
internal sealed class WallTails(ISaddleHost host)
{
    private readonly Dictionary<EntityId, (WallBehind Wall, Clings How, double Told)> _stand = [];

    /// <summary>Its rider gets off, and its reins are free already.</summary>
    internal void Stays(HorseBody horse, WallBehind? behind)
    {
        if (behind is not { } wall) return;
        _stand[horse.Horse] = (wall, horse.Mount.Clings!, 0);
        Step(horse.Horse);
    }

    /// <summary>Somebody rides it again, and sees to its tail.</summary>
    internal WallBehind? Takes(EntityId horse) => _stand.Remove(horse, out var stood) ? stood.Wall : null;

    internal void Step()
    {
        foreach (var horse in _stand.Keys) Step(horse);
    }

    private void Step(EntityId horse)
    {
        var (wall, how, told) = _stand[horse];
        var body = host.TransformOf(horse);
        var tail = body is { } at ? wall.Tail(how, at, 0) : 0;
        if (tail <= 0) _stand.Remove(horse);
        if (body is null || tail == told || tail > 0 && Math.Abs(tail - told) < 0.005) return;
        host.Straightens(horse, tail);
        if (tail > 0) _stand[horse] = (wall, how, tail);
    }

    internal void Clear() => _stand.Clear();
}
