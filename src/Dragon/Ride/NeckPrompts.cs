// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The prompt where one gets on a dragon that lies there: beside her neck, on either side. The game shows somebody a prompt from 1.25 m off, and measures that to the body one bumps into. Hers is a post
/// under the middle of her wings, 3 to 4 m behind the place where one climbs up. So a thing of its own stands at each of the two places, too small to be seen, and has the same prompt as she has.
/// Where none can stand there is hers all the same. A wild one that lies there beaten has hers only then: from most places under her wings nobody gets on her.
/// </summary>
internal sealed class NeckPrompts(Action<string> fails)
{
    /// <summary>Over the ground: near enough to the feet of whoever stands there, for from those the game measures.</summary>
    internal const float High = 0.6f;
    /// <summary>The ground there may be so much higher or lower than she lies: nobody gets on her from the foot of a cliff.</summary>
    internal const float Uneven = 0.7f;
    /// <summary>The ground is looked for from so high over her own, for she may lie under a roof.</summary>
    private const float LooksFrom = 1.4f;
    /// <summary>The head of a beaten one lies beside her neck, and "Finish it" is in it. Each of the two shows from 1.25 m off: so far apart, over the ground, nobody ever gets both at once. For that this one goes back along her neck,
    /// at the most so far (times her size): behind that is her shoulder.</summary>
    internal const float FromHead = 2.5f, BackMost = 0.8f;
    /// <summary>
    /// The one at her neck reaches hardly a metre out from it. Whoever walks up to a beaten one looks for the prompt sooner: so there is one more on each side, so far to the right of the place where one climbs up and ahead of it, along her
    /// neck. It goes back too, until it is as far from every "Finish it".
    /// </summary>
    private static readonly Vector2 s_outLeft = new(-0.95f, 0.5f), s_outRight = new(1.15f, -0.75f);
    private const float OutBackMost = 0.5f;
    /// <summary>
    /// And one before each shoulder of a beaten one, on her: X to her right and Z ahead of her feet. From there too one walks to her neck, and the prompt on herself, which showed there and far behind it, is gone. They are as far back
    /// as they may be: every place from which nobody gets on is 1.33 m off or more, and they show from 1.25 m.
    /// </summary>
    private static readonly Vector2[] s_shoulders = [new(-1.6f, 2.5f), new(1.3f, 2.85f)];
    /// <summary>From there they walk to her neck, so the ground may be more uneven than where they climb.</summary>
    internal const float OutUneven = 1.2f;
    /// <summary>
    /// Round your own one, folded up as she lies for you: on her, X to her right and Z ahead of her feet. "Press E" was only at her neck, and one had to look for it. From everywhere here one walks to her neck by oneself,
    /// round her head and along her shoulders; farther back it is too far for that (<see cref="ClimbsOnWay.LongestWalk"/>), and there her own prompt says where to go. Measured for all sizes a server may choose: where one of them is too
    /// far from her neck on a large one it isn't there.
    /// </summary>
    private static readonly Vector2[] s_round = [new(-0.6f, 7.8f), new(-2.4f, 6.6f), new(-2.8f, 4.6f), new(-4.6f, 4.2f), new(-5.2f, 2.2f), new(0.6f, 6), new(2, 4), new(4.2f, 3.8f)];
    /// <summary>What an earlier run of the server may have left where she lies is taken away so far around her.</summary>
    private const double Clears = 8;

    private readonly List<OurThing> _there = [];
    internal IEnumerable<WorldPosition> At => _there.Select(static one => one.Put);
    internal IEnumerable<EntityId> Entities => _there.Select(static one => one.Entity);
    private IDisposable? _whole;

    /// <summary>Where they stand.</summary>
    /// <param name="ground">How high the ground is below a place; null: nobody knows.</param>
    /// <param name="head">Where "Finish it" is offered; null: nowhere.</param>
    /// <param name="finishes">All the places where it is, for a beaten one; null: there are only the two at her neck, and none before her shoulders.</param>
    /// <param name="own">She lies there for her own rider: all round her neck and her shoulders.</param>
    internal static IEnumerable<WorldPosition> Places(EntityTransform her, float size, Func<WorldPosition, double?> ground, WorldPosition? head = null, IReadOnlyCollection<WorldPosition>? finishes = null, bool own = false)
    {
        foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
        {
            var stand = ClimbsOnWay.Stand(side, size);
            // A tilt shortens the distance on the ground. Check every head prompt here, even at the farthest step back.
            for (var step = 0; step * 0.05f <= BackMost; step++)
            {
                var goes = stand + (ClimbsOnWay.OnHer(-step * 0.05f * Vector2.UnitY) - ClimbsOnWay.OnHer(default)) * size;
                var at = SaddleRoom.InWorld(her, new(goes.X, 0, goes.Y));
                if (NearHead(at)) continue;
                if (On(at, Uneven, finishes is null ? High : FinishPlaces.High) is { } place) yield return place;
                break;
            }
        }
        foreach (var one in own ? s_round : [])
            if (new Vector3(one.X * size, 0, one.Y * size) is var there && ClimbsOnWay.Reaches(lies: true, there, size) && On(SaddleRoom.InWorld(her, there), OutUneven, FinishPlaces.High) is { } place) yield return place;
        if (finishes is null) yield break;
        foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
            for (var back = 0f; back <= OutBackMost; back += 0.05f)
            {
                var goes = ClimbsOnWay.Stand(side, size) + (ClimbsOnWay.OnHer((side == MountSide.Left ? s_outLeft : s_outRight) - back * Vector2.UnitY) - ClimbsOnWay.OnHer(default)) * size;
                var at = SaddleRoom.InWorld(her, new(goes.X, 0, goes.Y));
                if (NearHead(at)) continue;
                if (On(at, OutUneven, FinishPlaces.High) is { } place) yield return place;
                break;
            }
        foreach (var one in s_shoulders)
            if (SaddleRoom.InWorld(her, new(one.X * size, 0, one.Y * size)) is var at && !NearHead(at) && On(at, OutUneven, FinishPlaces.High) is { } place) yield return place;

        bool NearHead(WorldPosition at) => head is { } nose && double.Hypot(at.X - nose.X, at.Z - nose.Z) < FromHead
            || finishes?.Any(finish => double.Hypot(at.X - finish.X, at.Z - finish.Z) < FromHead) == true;

        WorldPosition? On(WorldPosition at, float uneven, float over)
        {
            // On the bank of her own crater a look from 1.4 m can start inside the ground. The usual fallback then put the prompt inside it too.
            var dazed = !own && finishes is not null;
            var high = ground(at with { Y = at.Y + (dazed ? FinishPlaces.LooksFrom : LooksFrom) }) ?? at.Y;
            if (high < at.Y - uneven || high > at.Y + (dazed ? FinishPlaces.Above : uneven)) return null;
            if (high > at.Y + uneven && !ClimbsOnWay.Reaches(false, SaddleRoom.OnHorse(her, at with { Y = high }), size)) return null;
            return at with { Y = high + over };
        }
    }

    /// <summary>She lies there, and doesn't move any more.</summary>
    /// <param name="by">In whose words it is.</param>
    /// <param name="key">What it says.</param>
    /// <param name="head">Where "Finish it" is offered; null: nowhere.</param>
    /// <param name="finishes">As in <see cref="Places"/>, and <paramref name="own"/> too.</param>
    /// <returns>Whether at least one of them has the prompt.</returns>
    internal bool Put(EntityTransform her, float size, Func<WorldPosition, double?> ground, EntityId by, string key, Action<EntityId> taken, WorldPosition? head = null, IReadOnlyCollection<WorldPosition>? finishes = null, bool own = false)
    {
        Goes();
        // One that carries a prompt is this run's: another dragon's, or the one on the head of a beaten one.
        _ = OurThing.Clears(her.Position, Clears, static kind => kind == LiveDown.Thing, static thing => Offers.IsActive(thing));
        var any = false;
        foreach (var at in Places(her, size, ground, head, finishes, own))
        {
            Tries(() =>
            {
                // She may lie in somebody's base. Nobody gets anything for it, and nothing of it is written down for undoing.
                var thing = Build.PlaceProp(LiveDown.Thing, at, Quaternion.Identity, uint.MaxValue,
                    new BuildOptions { Flags = BuildFlags.InBases, Journal = false, Actor = by, Scale = LiveDown.Tiny, Label = "where one gets on a dragon" });
                if (thing.IsNone) return;
                _there.Add(OurThing.Of(thing, at));
                any |= DragonSeats.Offer(thing, by, taken, fails, key, canFinish: head is not null);
            });
        }
        // No blow and no fire takes it away.
        if (_there.Count > 0) Tries(() => _whole = Events.On<EntityHurtEvent>(static e => e.Cancel(), EventFilter.ForEntities([.. _there.Select(one => one.Entity)])));
        return any;
    }

    internal void Goes()
    {
        foreach (var one in _there)
        {
            _ = DragonSeats.Offer(one.Entity, EntityId.None, null, fails);
            Tries(one.Goes);
        }
        _there.Clear();
        _whole?.Dispose();
        _whole = null;
    }

    private void Tries(Action does)
    {
        try { does(); }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException or ArgumentException) { fails($"The prompt to get on a dragon isn't beside her neck, only at her middle: {e.Message}"); }
    }
}
