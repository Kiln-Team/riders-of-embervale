// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Everybody beside the one who tames an animal: they are told that somebody does, as they come near it and when they strike it.</summary>
internal sealed class Bystanders
{
    /// <summary>Metres from its middle within which they are told, along the ground and up or down.</summary>
    internal const double Within = 8, Level = 6;
    /// <summary>Seconds until somebody who comes back is told again, and somebody who goes on striking it.</summary>
    internal const double Again = 120, AfterBlow = 5;

    private readonly Dictionary<uint, double> _told = [];
    private readonly HashSet<uint> _struck = [];
    private uint _keeper;
    private double _clock;

    /// <summary>Somebody has struck it, and it did nothing. Only noted: asked in the middle of the game's own work on the hit.</summary>
    internal void Struck(uint by) => _struck.Add(by);

    /// <summary>A few times a second.</summary>
    /// <param name="keeper">Who tames it (<see cref="WildVisitor.Id"/>); 0: nobody.</param>
    internal void Look(double seconds, uint keeper, WorldPosition at, IReadOnlyList<WildVisitor> visitors, Action<EntityId> tells)
    {
        _clock += seconds;
        if (keeper != 0 && keeper != _keeper)
        {
            _keeper = keeper;
            _told.Clear();
        }
        if (keeper != 0)
            foreach (var who in visitors)
            {
                if (who.Id == keeper || !who.Up || who.Away) continue;
                var struck = _struck.Contains(who.Id);
                if (!struck && (Flat.Of(who.At).To(Flat.Of(at)) > Within || Math.Abs(who.At.Y - at.Y) > Level)) continue;
                if (_told.TryGetValue(who.Id, out var last) && _clock - last < (struck ? AfterBlow : Again)) continue;
                _told[who.Id] = _clock;
                tells(who.Entity);
            }
        _struck.Clear();
    }
}
