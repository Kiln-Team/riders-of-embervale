// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What becomes of a dragon that was in somebody else's hands.</summary>
internal enum DragonLoanEnd
{
    /// <summary>It is free again and flies off with the wounds it has.</summary>
    Back,
    /// <summary>It is gone from the wild: tamed. Its body goes too, or stays with whoever had it.</summary>
    Gone, GoneWithBody,
}

/// <summary>
/// The dragon of a visit in somebody else's hands (<see cref="WildDragons.Lend"/>): a rider's code gives the orders, and its own mind rests. Nobody can hurt it meanwhile unless that code lets them (<see cref="Takes"/>), no other one comes,
/// and /horse dragon end does nothing. The world's record goes on: a server that stops now has it in the wild again, with the health of the last second. Everything on the server's tick thread.
/// </summary>
internal sealed class DragonLoan(IDragonsHost host, string name, EntityId body, int level, double health, Action<DragonLoanEnd> ends, Func<IReadOnlyCollection<EntityId>, DragonDeath?, bool> dies)
{
    /// <summary>Seconds without an order after which it is free again: whoever had it has forgotten it, or their code stopped with an error.</summary>
    internal const double SilentMost = 5;

    private double _health = health;
    private ControlLeaseId? _rider;
    private bool _ridden;
    private Func<EntityId, double, WorldPosition?, double>? _takes;

    internal string Name => name;
    internal EntityId Body => body;
    internal int Level => level;
    /// <summary>For how many hunters its health was made as it came (<see cref="HuntNumbers.Strength"/>); 0: not by their number.</summary>
    internal int MadeFor { get; init; }
    /// <summary>Of its health, 0 to 1. It is in the record a second later, and what it has when it is given back.</summary>
    internal double Health
    {
        get => _health;
        set
        {
            var now = double.IsFinite(value) ? Math.Clamp(value, 0, 1) : _health;
            if (now == _health) return;
            _health = now;
            // Whoever fights it sees it on its bar.
            if (!Over && _takes is not null) host.Heal(body, now);
        }
    }
    /// <summary>Where it is and how it hangs in the air, as of this step. Null: not known yet, or its body is gone.</summary>
    internal DragonBody? Now { get; private set; }
    /// <summary>It isn't theirs any more: given back, gone, too long without an order, or the game took its body away.</summary>
    internal bool Over { get; private set; }
    /// <summary>Seconds since the last order.</summary>
    internal double Silent { get; private set; }
    /// <summary>The last order it got.</summary>
    internal DragonOrder? Last { get; private set; }

    /// <summary>The right to steer it that came with the rider's seat (<see cref="ControlRole.Ridden"/>). As long as it is set, orders go by it and none is asked for here; null: it gets its own again.</summary>
    internal ControlLeaseId? Rider
    {
        get => _rider;
        set
        {
            if (Over || value == _rider) return;
            _rider = value;
            host.Steers(body, value);
        }
    }

    /// <summary>Somebody sits on it: the spikes in their lap lie down. It shows with the next <see cref="Show"/>.</summary>
    internal bool Ridden
    {
        get => _ridden;
        set
        {
            if (Over || value == _ridden) return;
            _ridden = value;
            host.Sits(body, value);
        }
    }

    /// <summary>
    /// Asked about every hit on it: who hits, how much of its full health that is, and where. Its answer is what of it reaches the dragon, more than was hit too, and that is what
    /// <see cref="Health"/> falls by; the last of its health it never loses to a hit. Null, as at first: nobody can hurt it. It may end the loan from in there, and then the hit does nothing.
    /// </summary>
    internal Func<EntityId, double, WorldPosition?, double>? Takes
    {
        get => _takes;
        set
        {
            if (Over) return;
            var was = _takes;
            _takes = value;
            if (was is null == value is null) return;
            if (value is not null) host.Heal(body, _health);
            host.Shield(body, value is null);
        }
    }

    /// <summary>The hit <see cref="Takes"/> is asked about is no new blow: a fire or a poison from an earlier one goes on.</summary>
    internal bool Lingers { get; private set; }

    /// <summary>Somebody hits it.</summary>
    /// <returns>What of its full health it loses by that.</returns>
    internal double Hit(EntityId by, double share, WorldPosition? at, bool lingers = false)
    {
        if (Over || share <= 0 || _takes is not { } takes) return 0;
        Lingers = lingers;
        var reaches = takes(by, share, at);
        if (Over || !(reaches > 0)) return 0;
        reaches = Math.Min(reaches, Math.Max(_health - DragonNumbers.HeldAt, 0));
        _health -= reaches;
        return reaches;
    }

    /// <summary>How it flies, in every step.</summary>
    /// <returns>Whether the game took the order. It may not for a few steps, when a rider gets on or off: that ends nothing.</returns>
    internal bool Fly(in DragonOrder order)
    {
        if (Over) return false;
        (Silent, Last) = (0, order);
        return host.Fly(body, order);
    }

    /// <summary>Whoever has it hasn't forgotten it: no order can reach it now, for the game has put its body to sleep.</summary>
    internal void Waits()
    {
        if (!Over) Silent = 0;
    }

    /// <summary>What it looks like, and its moments (<see cref="DragonStep.Moments"/>) as they sound on a visit. Fire that leaves its mouth is seen and heard, but burns nothing.</summary>
    internal void Show(in DragonStep step)
    {
        if (Over || Now is not { } now) return;
        host.Show(body, step);
        var off = Vector3.Transform(DragonNumbers.Turns, now.Attitude) + Vector3.Transform(DragonNumbers.Mouth, step.Order.Attitude);
        foreach (var moment in step.Moments)
            if (moment != DragonMoment.Burns) host.Happens(body, moment, new(now.Feet.X + off.X, now.Feet.Y + off.Y, now.Feet.Z + off.Z), null);
    }

    /// <summary>It flies off from where it is, as it flew with the last order, with <see cref="Health"/>.</summary>
    internal void GiveBack()
    {
        if (!Over) ends(DragonLoanEnd.Back);
    }

    /// <summary>It is gone from the wild. Another one of its colour comes after as many hours as after a death.</summary>
    /// <param name="keepBody">Its body stays, and is theirs: nobody can hurt it until they say so, and it is never in a save.</param>
    internal void Gone(bool keepBody = false)
    {
        if (!Over) ends(keepBody ? DragonLoanEnd.GoneWithBody : DragonLoanEnd.Gone);
    }

    /// <summary>It is killed: from here on as if it had been beaten on its visit, in the record, with what it leaves and the experience for whoever hurt it. It lies where it is; one that is in the air falls.</summary>
    /// <param name="by">Who gets the experience too. Everybody whose hits reached it does anyway.</param>
    /// <param name="how">What it shows when it is killed on the ground. Null: it lies there dead at once.</param>
    /// <returns>False: nothing happened, for wild dragons can't be beaten in this world, or it isn't theirs any more.</returns>
    internal bool Dies(IReadOnlyCollection<EntityId> by, DragonDeath? how = null) => !Over && dies(by, how);

    /// <summary>One step of the server.</summary>
    internal void Step(double seconds, in DragonBody now) => (Now, Silent) = (now, Silent + seconds);

    internal void Close() => (Over, Now, _takes) = (true, null, null);
}
