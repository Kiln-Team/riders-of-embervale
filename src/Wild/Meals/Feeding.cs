// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How far somebody is with feeding an animal (<see cref="IFeeding"/>).</summary>
internal enum Fed
{
    /// <summary>The food is on its way out of their bag.</summary>
    Asks,
    /// <summary>They have it, and it is the animal's turn (<see cref="IFeeding.Starts"/>).</summary>
    Ready,
    /// <summary>Both clips run, and the food is still in their hand.</summary>
    Runs,
    /// <summary>It has left their hand.</summary>
    Given,
    /// <summary>Over. Whoever gave nothing has it back in their bag.</summary>
    Over,
}

/// <summary>Somebody feeds an animal that is at its game, as that game sees it (<see cref="IPlayHost.Feeds"/>). The herd looks after it: it ends by itself when they are gone, or the animal is before it got anything.</summary>
internal interface IFeeding
{
    /// <summary><see cref="WildVisitor.Id"/>.</summary>
    uint From { get; }
    Fed Is { get; }
    /// <summary>The food has left their hand; also once all of it is over.</summary>
    bool Gave { get; }
    /// <summary>Seconds since both clips began.</summary>
    double Since { get; }
    /// <summary>What the food is worth to it (<see cref="WildMeal.Worth"/>), once they have it.</summary>
    double Worth { get; }
    /// <summary>To be said in the step in which the animal's own clip begins: they are put into their place before it, and theirs begins too. Only counts while <see cref="Fed.Ready"/>.</summary>
    void Starts(WorldPosition animal, double yaw);
    /// <summary>It breaks off, and what hasn't left their hand goes back into their bag. Twice is fine.</summary>
    void Ends();
}

internal sealed class Feeding(IWildHost host, ISaddleHost saddle, WildVisitor who, Mount mount, WildLife life, MealLife how) : IFeeding
{
    /// <summary>Seconds they have it ready at the most: an animal that hasn't begun by then doesn't want it.</summary>
    internal const double Waits = 10;
    /// <summary>The ground of their place is no farther up or down than this, metres; and so high over it nothing stands in the way there.</summary>
    internal const double Even = 0.75, High = 0.9;
    /// <summary>Seconds after the clip's start in which they may still be put into their place: later it would be seen.</summary>
    internal const double PlacesWithin = 0.2;

    private WildVisitor _who = who;
    private WildMeal? _meal;
    private IOpenHand? _hand;
    private IDisposable? _walk, _dodge;
    private double _waited;
    /// <summary>Their place and the way they face there, as long as the game hasn't said whether it is free.</summary>
    private (Flat At, double Faces)? _place;

    internal EntityId Player => _who.Entity;
    public uint From => _who.Id;
    public Fed Is { get; private set; }
    public bool Gave { get; private set; }
    public double Since { get; private set; }
    public double Worth => _meal?.Worth ?? 0;

    internal async Task Asks()
    {
        var meal = await host.TakeMeal(Player, life);
        // They or the animal are gone since.
        if (Is == Fed.Over) meal?.GiveBack();
        else if (meal is not null) (_meal, Is) = (meal, Fed.Ready);
        else
        {
            Is = Fed.Over;
            host.Tell(Player, StableReply.No("wild/no-food").On(mount));
        }
    }

    public void Starts(WorldPosition animal, double yaw)
    {
        if (Is != Fed.Ready) return;
        Is = Fed.Runs;
        var (hand, why) = host.HoldsOut(Player, _meal!.Item, mount.Rider.Full(how.Clip));
        host.Info(hand is not null ? FormattableString.Invariant($"Player {From} feeds the wild {mount.Key}: their hand is held out, {Flat.Of(_who.At).To(how.Before(Flat.Of(animal), yaw).At):0.00} m off its place, {_waited:0.0} s after they had the food.")
            : $"Player {From} feeds the wild {mount.Key}: no hand is held out, for {why ?? "nobody says why"}.");
        // Without the clip they give it as they stand, in the same time.
        if (hand is null) return;
        (_hand, _walk, _dodge) = (hand, saddle.HoldWalk(Player), saddle.HoldDodge(Player));
        _place = how.Before(Flat.Of(animal), yaw);
        // From where they stand they face it at least.
        if (!Places()) host.Puts(Player, _who.At, Flat.Of(_who.At).Toward(Flat.Of(animal)));
    }

    /// <summary>They are put into their place, if a step takes them there. As long as the game can't say, it is asked again in the next step.</summary>
    private bool Places()
    {
        if (_place is not (var at, var faces)) return false;
        var (free, ground) = Stands(at);
        if (free != Probe.Later) _place = null;
        if (free == Probe.Yes) host.Puts(Player, ground, faces);
        return free == Probe.Yes;
    }

    /// <summary>The ground of their place, if a step takes them there. Later: the game can't say in this step.</summary>
    private (Probe Free, WorldPosition Ground) Stands(Flat at)
    {
        var stood = _who.At;
        if (Flat.Of(stood).To(at) > how.Reaches) return (Probe.No, default);
        var (found, ground) = host.Ground(new(at.X, stood.Y + Even, at.Z), 2 * Even);
        if (found != Probe.Yes) return (found, default);
        if (Math.Abs(ground.Y - stood.Y) > Even || host.Water(ground) && !(how.Wades > 0 && host.Depth(ground) <= how.Wades)) return (Probe.No, default);
        return (Flat.Of(stood).To(at) <= 0.1 ? Probe.Yes : host.Clear(stood with { Y = stood.Y + High }, ground with { Y = ground.Y + High }), ground);
    }

    /// <summary>One step, before the animal's own: both count the same time from <see cref="Starts"/> on.</summary>
    /// <param name="now">They as they are in this step. Null: they are gone, or it isn't at its game any more.</param>
    /// <returns>False: it is over.</returns>
    internal bool Step(double seconds, WildVisitor? now)
    {
        if (Is == Fed.Over) return false;
        if (now is not { } who || who.Entity != Player || who.Id != From || Is is Fed.Asks or Fed.Ready && (_waited += seconds) > Waits)
        {
            Ends();
            return false;
        }
        _who = who;
        if (Is is Fed.Asks or Fed.Ready) return true;
        Since += seconds;
        if (Since <= PlacesWithin) Places();
        if (Is == Fed.Runs && Since >= how.Gives)
        {
            (Is, Gave) = (Fed.Given, true);
            _hand?.Empty();
            Frees();
        }
        if (Is == Fed.Given && (Since >= how.Lasts || saddle.Walks(Player))) Ends();
        return Is != Fed.Over;
    }

    public void Ends()
    {
        if (Is == Fed.Over) return;
        if (Is == Fed.Ready) host.Info($"Player {From} feeds the wild {mount.Key}: no hand is held out, for it never began.");
        Is = Fed.Over;
        Frees();
        if (_hand is { } hand) SaddleCoordinator.Quietly(hand.Dispose);
        _hand = null;
        if (!Gave) _meal?.GiveBack();
        _meal = null;
    }

    private void Frees()
    {
        var (walk, dodge) = (_walk, _dodge);
        (_walk, _dodge) = (null, null);
        if (walk is not null) SaddleCoordinator.Quietly(walk.Dispose);
        if (dodge is not null) SaddleCoordinator.Quietly(dodge.Dispose);
    }
}
