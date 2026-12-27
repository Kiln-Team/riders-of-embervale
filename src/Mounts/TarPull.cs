// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// An animal that can't swim in tar, in it (<see cref="TarHold"/>): it sinks step by step until it is gone, chokes from when its mouth is under, and is up again a moment after it has firm ground
/// under its feet. The game alone would hold it a little over a metre deep for ever. Its body is told how deep it is in every step, also one that is dead: the game would lift it again.
/// </summary>
internal sealed class TarPull(ISaddleHost host, EntityId body, Mount mount, TarBath bath)
{
    /// <summary>How far the crown of a rider's head is over where they are put in the saddle (their hips are 0.64 over it), and what is on top of that when nothing is seen of them.</summary>
    internal const double Crown = 1.49;
    private const double Gone = 0.1;
    /// <summary>Metres after which its rider is told: at once, for at a gallop they have about three seconds to turn round. And seconds out of it before they are told again: nobody hears it at every puddle.</summary>
    internal const double Told = 0.03, Quiet = 5;

    private readonly TarHold _hold = bath.Holds;
    private readonly TarBanks _banks = new(bath.Holds);
    private double _off = TarDepth.Leaves, _harm, _dry = Quiet;
    private IDisposable? _turns;

    private double Mouth => mount.Reins.BreathesAt;
    /// <summary>Metres a second it goes down.</summary>
    private readonly double _sinks = mount.Reins.BreathesAt / (mount.Reins.SinksFor ?? bath.Holds.Under);
    private double Seat => mount.Times.Seat.Position.Y;
    private double Deepest => Math.Max(Mouth, Seat + Crown) + Gone;

    /// <summary>Metres its feet are below the top of it.</summary>
    internal double Depth { get; private set; }
    /// <summary>Where it is, at the top of it.</summary>
    internal WorldPosition Top { get; private set; }
    private bool In => _off < TarDepth.Leaves;

    /// <summary>Its mouth is under.</summary>
    internal bool Chokes => Depth >= Mouth;
    /// <summary>It is held too fast to jump, to leap or to strike.</summary>
    internal bool Sticks => Depth > _hold.Jumps;
    /// <summary>Not even wings get it out any more.</summary>
    internal bool Caught => Depth > Mouth * _hold.Flies;
    /// <summary>It goes down where it is, or has: by the bank it lies no deeper than somebody wades.</summary>
    internal bool Swallows => In && (!_banks.Bank || Depth > Mouth * _hold.Wades + 0.1);
    /// <summary>Its saddle is so low that nobody climbs down from it, or up: whoever wants out of it lets go.</summary>
    internal bool Deep => Depth > SaddleRoom.HighestStep;
    /// <summary>As deep the game may think its rider is, who sits up there: it has them choke when the tar is over their own head.</summary>
    internal double Rider => Math.Max(0, Depth - (Seat + Crown - _hold.Chokes));

    /// <summary>One step. True once in each bath: it begins to sink, and somebody is there to hear it.</summary>
    /// <param name="up">It is in the air.</param>
    /// <param name="ridden">Somebody sits on it.</param>
    internal bool Step(double seconds, bool up, bool ridden)
    {
        if (host.TransformOf(body) is not { } at) return false;
        var was = Depth;
        if (up)
        {
            // It comes out of it upwards: what is still under is told on, or the tar would be a rock around its legs.
            _off = TarDepth.Leaves;
            Depth = Math.Clamp(Top.Y - at.Position.Y, 0, Depth);
        }
        else
        {
            // One that is dead goes nowhere any more: the game may not say what is under it.
            var dead = In && host.IsHorseDead(body);
            var stands = dead || host.OnTar(body, bath);
            if (stands && !In)
            {
                Depth = Math.Max(Depth, host.SunkBy(body));
                _banks.Begins();
            }
            _off = stands ? 0 : Math.Min(TarDepth.Leaves, _off + seconds);
            if (In)
            {
                // Whoever hears that it sinks turns round at once: the slow pace is the tar's, the way is theirs.
                if (!dead) _turns ??= host.TurnsInTar(body, bath);
                Top = at.Position with { Y = at.Position.Y + Depth };
                if (stands && !dead) _banks.Looks(host, at.Position, Top.Y);
            }
            var to = !In ? 0 : _banks.Edge ? _hold.Steps : _banks.Bank ? Mouth * _hold.Wades : Deepest;
            Depth = Depth < to ? Math.Min(to, Depth + _sinks * seconds) : Math.Max(to, Depth - Math.Min(TarDepth.MostUp, _hold.Rises * seconds));
        }
        if (Depth > 0 || was > 0) host.LiesIn(body, Depth);
        Suffocates(seconds);
        if (!In) _dry += seconds;
        if (!In || up || !ridden || Depth < Told) return false;
        var begins = _dry >= Quiet;
        _dry = 0;
        return begins;
    }

    /// <summary>It is gone, or somebody else's.</summary>
    internal void Ends()
    {
        if (_turns is { } turns) SaddleCoordinator.Quietly(turns.Dispose);
        _turns = null;
    }

    private void Suffocates(double seconds)
    {
        if (!Chokes || host.IsHorseDead(body))
        {
            _harm = 0;
            return;
        }
        if ((_harm += seconds) < _hold.Every) return;
        _harm -= _hold.Every;
        host.Loses(body, _hold.Takes);
    }
}
