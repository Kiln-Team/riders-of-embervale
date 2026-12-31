// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a ridden horse's body shows. Each is a state of the graph "warhorse-moves" (blocks/animations.json). A canter, a gallop and a
/// landing have two sides: "off" is on the right lead. Wading is the walk with the head held out of the water, treading is swimming on the spot.</summary>
internal enum Legs { Stand, TurnLeft, TurnRight, Walk, Trot, Canter, Gallop, Leap, Hop, Fall, LandRunning, Land, Stop, StopShort, CanterOff, GallopOff, LandRunningOff, Wade, Swim, Tread }

/// <summary>What begins in the back in this step: nothing, one more stride of the gait it goes in, or the gait itself, at its first picture.</summary>
internal enum Beat { None, Stride, Gait }

/// <summary>One step of a ride as the legs need it.</summary>
/// <param name="Pace">Metres per second the horse goes by; below zero it steps back.</param>
/// <param name="Turn">Degrees it turns each second, to the right.</param>
/// <param name="Air">What the body did in this step.</param>
/// <param name="HardStop">Its rider pulls it up out of a run: 0 for none, 1 for a stop from a full gallop.</param>
/// <param name="Bend">How sharp it turns for its speed: -1 to 1, to the right.</param>
/// <param name="Water">Metres of water over the ground it stands on.</param>
/// <param name="Swims">It floats: no hoof reaches the ground.</param>
/// <param name="Wants">Metres per second its rider asks for, 0 for nothing and less for the reins pulled (<see cref="Handling.Wants"/>); null: nobody knows, or its body has something else to do. Only then does it
/// go over a bridge (<see cref="Bridge"/>).</param>
/// <param name="Mixes">Its graph can be told a number (<see cref="Goes"/>). Without that each gait is a state of its own and begins at its first picture.</param>
internal readonly record struct LegsStep(double Seconds, double Pace, double Turn, JumpWatch.Moment Air, bool Airborne, double HardStop, double Bend = 0, double Water = 0, bool Swims = false,
    double? Wants = null, bool Mixes = true);

/// <summary>
/// Chooses what a ridden horse shows: its gait by its pace, its lead by its turn, the leap, the landing and the hard stop. All of it goes to
/// the game as the way the body stands and moves, never as an action played on it: an action takes the body's legs, and a horse at a gallop
/// would stand there until it is over.
/// Every clip begins with its first footfall, so a gait goes over into the next where the legs fit that, as far as there is time to wait
/// for it.
/// </summary>
internal sealed class HorseLegs(Mount mount, double wrongLeadFor = HorseLegs.WrongLeadFor)
{
    /// <summary>Seconds a gait is shown at least. The rider's pose changes with it, and that takes a moment too.</summary>
    internal const double Least = 0.25;
    /// <summary>Degrees per second from which a standing horse steps round, and below which it stands again.</summary>
    internal const double TurnFrom = 18, TurnUntil = 10;
    /// <summary>It changes its lead when it has turned the other way this sharp for so many seconds: not at every flick of the rein.</summary>
    internal const double WrongLeadFrom = 0.3, WrongLeadFor = 0.35;
    /// <summary>A canter or a gallop that begins in a turn as sharp as this begins on the inner lead.</summary>
    internal const double LeadFrom = 0.12;
    /// <summary>The next gait begins within so many seconds of the best moment for it, and waits so long for that at most.</summary>
    internal const double Near = 0.035, Waits = 0.22;
    /// <summary>From canter to gallop and back it waits up to a whole stride, unless its pace is off by more than this.</summary>
    internal const double OutOfStride = 1.3;

    /// <summary>Metres per second from which on one that floats swims, and below which it treads water.</summary>
    internal const double SwimsFrom = 0.8, SwimsUntil = 0.5;

    /// <summary>The rider sits as one does in a turn from this sharp a turn on, and straight again below the other.</summary>
    internal const double LooksFrom = 0.4, LooksUntil = 0.22;

    /// <summary>Seconds of a trot it has just begun after which it can come to a stand out of it. Out of another gait it can at once, for its legs are in that stride already: there isn't time for more on the way
    /// down from a run.</summary>
    private const double Soon = 0.1;

    /// <summary>Seconds after which a canter it left with has to be fast enough for one.</summary>
    private const double LeavesFor = 1;

    private Reins Reins => mount.Reins;
    private Clips Clips => mount.Clips;
    /// <summary>What it leaves with: its canter, or what it has instead.</summary>
    private readonly int _leavesIn = mount.Gaits.BandOf(mount.Gaits.InsteadOf(HorseGait.Canter));

    private int _band;
    /// <summary>Seconds of its clip that are gone, and seconds it has shown it: not the same for a gait that took its stride over from the one before.</summary>
    private double _since = double.PositiveInfinity, _shown = double.PositiveInfinity;
    private double _wrong;
    private bool _leaves;
    /// <summary>The clip that leads it into what it shows, which begins when <see cref="_since"/> is 0; null: it is in that.</summary>
    private Bridge? _bridge;
    /// <summary>What it showed before, and seconds it has waited for the moment at which a bridge begins.</summary>
    private Legs _before;
    private double _waits;
    /// <summary>It goes ahead, and its graph can mix its gaits; and that is so only since this step, or no more.</summary>
    private bool _mixes = true, _other;
    /// <summary>Where the number for its gait has glided to by now.</summary>
    private double _between;

    internal Legs Shows { get; private set; }
    /// <summary>The gait it shows.</summary>
    internal HorseGait Gait { get; private set; }
    /// <summary>On the right lead.</summary>
    internal bool Off { get; private set; }
    /// <summary>The way the rider looks and sits: -1 into a turn to the left, 1 to the right. It changes only where a stride begins, because each
    /// of the rider's clips begins there.</summary>
    internal int Looks { get; private set; }

    internal Legs Step(in LegsStep step)
    {
        _step = step.Seconds;
        (_since, _shown) = (_since + Passes(step.Seconds), _shown + step.Seconds);
        _band = mount.Gaits.Band(Math.Abs(step.Pace), _band);
        if (Mixed) _number = Goes.At(Shows)!.Value;
        // Backwards it goes in another state, and that begins at its first picture. So does this one when it goes ahead again.
        var mixes = step.Mixes && step.Pace >= 0;
        (_other, _mixes) = (mixes != _mixes, mixes);
        // It came out of a jump aside right into a canter, and is only just getting that fast.
        if (_leaves && step.Pace >= Reins.LeapFrom && step.Pace < mount.Gaits.From(HorseGait.Canter) && _shown < LeavesFor) _band = _leavesIn;
        else _leaves = false;
        _wrong = (Off ? -step.Bend : step.Bend) > WrongLeadFrom ? _wrong + step.Seconds : Math.Max(0, _wrong - 2 * step.Seconds);
        var legs = Choose(step);
        if (_other && _shown > 0 && _bridge is null && Clips.InStep(Shows, Shows)) Begin(Shows);
        if (_bridge is not null || Clips.StrideOf(legs) is not { } stride) Looks = 0;
        else if (_shown == 0 || Math.Floor(_since / stride + 1e-6) > Math.Floor((_since - step.Seconds) / stride + 1e-6)) Looks = LooksInto(step.Bend);
        Gait = step.Airborne ? HorseGait.Airborne : legs switch
        {
            Legs.Walk => step.Pace < 0 ? HorseGait.Backing : HorseGait.Walk,
            Legs.Wade => HorseGait.Walk,
            Legs.Swim or Legs.Tread => HorseGait.Swimming,
            Legs.Trot => HorseGait.Trot,
            Legs.Canter or Legs.CanterOff => HorseGait.Canter,
            Legs.Gallop or Legs.GallopOff => HorseGait.Gallop,
            // One that comes to a stand over a clip is a little faster than that still, and its rider sits: they'd begin to post before it goes on again.
            Legs.Stand when _bridge is null => HorseGait.Standing,
            _ => _band == 0 ? HorseGait.Standing : step.Pace < 0 ? HorseGait.Backing : mount.Gaits.GaitOf(_band),
        };
        return legs;
    }

    private Legs Choose(in LegsStep step)
    {
        // Whatever it did before, a fall into the water too: nothing carries its hooves any more.
        if (step.Swims) return Swims(Math.Abs(step.Pace));
        switch (step.Air)
        {
            case JumpWatch.Moment.TookOff: return Show(step.Pace >= Reins.LeapFrom ? Legs.Leap : Legs.Hop);
            case JumpWatch.Moment.Fell: return Show(Legs.Fall);
            case JumpWatch.Moment.Landed when step.HardStop == 0:
                if (step.Pace < Reins.LeapFrom) return Show(Legs.Land);
                TakeLead(step.Bend);
                return Show(Off ? Legs.LandRunningOff : Legs.LandRunning);
        }
        if (step.Airborne) return Shows;
        if (step.HardStop > 0) return Shows is Legs.Stop or Legs.StopShort ? Shows : Show(step.Pace > Reins.LongStopFrom ? Legs.Stop : Legs.StopShort);
        if (_bridge is not null)
        {
            // Its end shows the first pictures of what it leads into, so that begins now.
            if (_since >= -step.Seconds / 2 || step.Wants is null) return Begin(Shows);
            if (Leads(step)) return Shows;
        }
        // It wades in water that isn't its home, and nothing leads into that.
        if (step.Wants is { } wants && Clips.Bridges.Count > 0 && (_bridge is null || Shows == Legs.Stand) && (Reins.Swimmer is not null || step.Water < Reins.WadesFrom) && Crosses(step, wants) is { } crosses) return crosses;
        var over = Shows switch
        {
            // It comes up from its haunches once it stands. Ridden on it goes at once.
            Legs.Stop => step.Pace != 0 || _since >= Clips.StopSeconds,
            Legs.StopShort => step.Pace != 0 || _since >= Clips.StopShortSeconds,
            Legs.LandRunning or Legs.LandRunningOff => _since >= Clips.LandRunningSeconds || step.Pace < Reins.LeapFrom,
            Legs.Land => _since >= Clips.LandSeconds || step.Pace >= Reins.LeapFrom,
            Legs.Stand or Legs.TurnLeft or Legs.TurnRight or Legs.Leap or Legs.Hop or Legs.Fall => true,
            _ => _shown >= Math.Max(Least, GaitOf(Shows) is { } now ? mount.Gaits.Settles(now) : 0),
        };
        if (!over) return Shows;
        var next = Next(step.Turn, step.Bend);
        // A walk or a trot, not backwards. Faster it is only on its way in, and the water slows it in a moment.
        // One that is at home in the water goes through the shallows as it goes anywhere.
        if (next is Legs.Walk or Legs.Trot && Reins.Swimmer is null && step.Pace > 0 && step.Water >= (Shows is Legs.Wade or Legs.Swim or Legs.Tread ? Reins.WadesUntil : Reins.WadesFrom)) next = Legs.Wade;
        next = Clips.InsteadOf(Towards(Clips.InsteadOf(next), step.Bend));
        return next != Shows && InStride(next, Math.Abs(step.Pace), step.Seconds) ? Show(next) : Shows;
    }

    /// <summary>It goes on over its bridge as long as that is the way its rider wants to go.</summary>
    private bool Leads(in LegsStep step) => Shows == Legs.Stand ? step.Wants <= 0 && step.Pace >= 0
        : _shown < Least || step.Pace > 0 && _band > 0 && (Shows != Legs.Walk || step.Wants < mount.Gaits.From(HorseGait.Trot));

    /// <summary>
    /// Whether there is a bridge to where its rider wants to go. Then it goes over that, or stays in the stride it is in until the moment at which one begins; null: neither, it goes over as it does without any.
    /// Standing it doesn't walk first when they want more than that, and neither if it has only just begun to.
    /// </summary>
    private Legs? Crosses(in LegsStep step, double wants)
    {
        var trot = mount.Gaits.Has(HorseGait.Trot);
        var stands = step.Pace < mount.Gaits.Until(HorseGait.Trot)
            && (Shows is Legs.Stand or Legs.TurnLeft or Legs.TurnRight || Shows == Legs.Walk && _before is Legs.Stand or Legs.TurnLeft or Legs.TurnRight && _shown < Bridge.Waits);
        // It comes to a stand, and is as good as there.
        if (Shows == Legs.Stand && Clips.ComesToStand && wants <= 0 && step.Pace > 0 && step.Pace <= Reins.SetOff) return Shows;
        (Legs From, Legs To, double Left)? way = !trot || step.Pace <= 0 ? null
            : wants >= mount.Gaits.From(HorseGait.Trot) ? stands ? (Legs.Stand, Legs.Trot, 0) : Shows == Legs.Walk ? (Legs.Walk, Legs.Trot, 0) : null
            : Shows != Legs.Trot ? null
            : wants <= 0 ? _shown < Soon && !On ? null : (Legs.Trot, Legs.Stand, StandsIn(step.Pace, wants))
            : _shown >= Least && wants < mount.Gaits.Until(HorseGait.Trot) && step.Pace <= mount.Gaits.From(HorseGait.Trot) ? (Legs.Trot, Legs.Walk, 0) : null;
        var (next, soonest, many) = (default(Bridge), double.PositiveInfinity, 0);
        if (way is { } over)
            foreach (var bridge in Clips.Bridges)
            {
                if (bridge.From != over.From || bridge.To != over.To) continue;
                many++;
                var until = 0.0;
                if (bridge.Begins is { } begins && Clips.StrideOf(Shows) is { } stride)
                {
                    until = ((begins - _since / stride) % 1 + 1) % 1 * stride;
                    if (stride - until <= step.Seconds / 2) until = 0;
                }
                if (until < soonest) (next, soonest) = (bridge, until);
            }
        if (next is null)
        {
            _waits = 0;
            return null;
        }
        if (next.To == Legs.Stand)
        {
            // It is a stand when the clip is one, more or less: the moments at which one begins lie so far apart.
            var (left, apart) = (way!.Value.Left, Clips.StrideOf(Legs.Trot)!.Value / many);
            if (left - soonest > next.Until + apart / 2) return null;
            if (left - soonest < next.Until - 1.5 * apart) return null;
        }
        else if (_waits + soonest > Bridge.Waits)
        {
            _waits += step.Seconds;
            return null;
        }
        if (soonest > step.Seconds / 2)
        {
            _waits += step.Seconds;
            return Shows;
        }
        (_before, _bridge, _waits) = (Shows, next, 0);
        (Shows, _since, _shown, On) = (next.To, -next.Until, 0, false);
        return Shows;
    }

    /// <summary>Seconds until one that runs out, or is held back, stands.</summary>
    private double StandsIn(double pace, double wants) => wants < 0 ? Math.Max(0, pace - Reins.Stand) / Reins.Pull
        : Reins.RunOutPerSpeed > 0 ? Math.Log((Reins.RunOut + Reins.RunOutPerSpeed * Math.Max(pace, Reins.Stand)) / (Reins.RunOut + Reins.RunOutPerSpeed * Reins.Stand)) / Reins.RunOutPerSpeed
        : Math.Max(0, pace - Reins.Stand) / Reins.RunOut;

    /// <summary>What it shows begins in this step, at its first picture.</summary>
    private Legs Begin(Legs legs)
    {
        (_bridge, Shows, _since, _shown, On, _between) = (null, legs, 0, 0, false, Goes.At(legs) ?? _between);
        return legs;
    }

    /// <summary>Seconds of the clip of its gait that go by. While the number glides from one gait to the next both are mixed, and go on by the mix of their lengths.</summary>
    private double Passes(double seconds)
    {
        if (Mixed) seconds *= Tempo;
        if (!Mixed || Goes.At(Shows) is not { } to || seconds <= 0 || _between == to) return seconds;
        var before = _between;
        _between = to + (_between - to) * Math.Exp(-seconds / Goes.Glides);
        if (Math.Abs(_between - to) < 0.01) _between = to;
        return seconds * Clips.StrideOf(Shows)!.Value / Clips.StrideAt((before + _between) / 2);
    }

    private Legs Swims(double pace)
    {
        var next = Clips.InsteadOf(pace >= (Shows == Legs.Swim ? SwimsUntil : SwimsFrom) ? Legs.Swim : Legs.Tread);
        return next == Shows || Shows is Legs.Swim or Legs.Tread && _shown < Least ? Shows : Show(next);
    }

    private Legs Next(double turn, double bend)
    {
        if (_band == 0)
        {
            var from = Shows is Legs.TurnLeft or Legs.TurnRight ? TurnUntil : TurnFrom;
            return turn >= from ? Legs.TurnRight : turn <= -from ? Legs.TurnLeft : Legs.Stand;
        }
        var gait = mount.Gaits.GaitOf(_band);
        if (gait is not (HorseGait.Canter or HorseGait.Gallop)) return gait == HorseGait.Walk ? Legs.Walk : Legs.Trot;
        if (!Runs(Shows)) TakeLead(bend);
        var off = Off ^ _wrong >= wrongLeadFor;
        return gait == HorseGait.Canter ? off ? Legs.CanterOff : Legs.Canter : off ? Legs.GallopOff : Legs.Gallop;
    }

    /// <summary>A gait that may not follow the one it is in right away comes over another, and that one is shown until the body is all in it.</summary>
    private Legs Towards(Legs next, double bend)
    {
        if (GaitOf(Shows) is not { } now || GaitOf(next) is not { } wanted) return next;
        var over = mount.Gaits.Towards(now, wanted);
        if (over == wanted) return next;
        if (over >= HorseGait.Canter && !Runs(Shows)) TakeLead(bend);
        return over switch { HorseGait.Walk => Legs.Walk, HorseGait.Trot => Legs.Trot, HorseGait.Canter => Off ? Legs.CanterOff : Legs.Canter, _ => Off ? Legs.GallopOff : Legs.Gallop };
    }

    private static HorseGait? GaitOf(Legs legs) => legs switch
    {
        Legs.Walk => HorseGait.Walk,
        Legs.Trot => HorseGait.Trot,
        Legs.Canter or Legs.CanterOff => HorseGait.Canter,
        Legs.Gallop or Legs.GallopOff => HorseGait.Gallop,
        _ => null,
    };

    private int LooksInto(double bend)
    {
        var into = Math.Abs(bend) >= LooksFrom ? Math.Sign(bend) : Looks * bend > LooksUntil ? Looks : 0;
        // On the outer lead only until it is changed.
        return Runs(Shows) && into == (Off ? -1 : 1) ? 0 : into;
    }

    private void TakeLead(double bend)
    {
        if (Math.Abs(bend) >= LeadFrom) (Off, _wrong) = (bend > 0, 0);
    }

    private static bool Runs(Legs legs) => legs is Legs.Canter or Legs.CanterOff or Legs.Gallop or Legs.GallopOff or Legs.LandRunning or Legs.LandRunningOff;

    /// <summary>Whether this is the moment of the stride for <paramref name="next"/>, or it can't wait for that.</summary>
    private bool InStride(Legs next, double pace, double step)
    {
        // In step any moment is the right one. In the middle of a bridge none is.
        if (_bridge is not null || _mixes && Clips.InStep(Shows, next)) return true;
        if (Clips.Begins(Shows, next) is not { } begins || Clips.StrideOf(Shows) is not { } stride) return true;
        var until = ((begins - _since / stride) % 1 + 1) % 1 * stride;
        var near = Math.Max(Near, step / 2);
        if (until <= near || stride - until <= near) return true;
        // The same steps with the head higher: it goes over in step, however long that takes.
        if (Shows is Legs.Wade or Legs.Walk && next is Legs.Wade or Legs.Walk) return false;
        if (!Runs(next) || !Runs(Shows)) return until > Waits;
        var faster = next is Legs.Gallop or Legs.GallopOff;
        if (faster == (Shows is Legs.Gallop or Legs.GallopOff)) return false;                  // only another lead: a flying change comes in the air
        return faster ? pace > mount.Gaits.From(HorseGait.Gallop) + OutOfStride : pace < mount.Gaits.Until(HorseGait.Gallop) - OutOfStride;
    }

    private Legs Show(Legs next)
    {
        next = Clips.InsteadOf(next);
        if (next is Legs.Canter or Legs.Gallop && Off || next is Legs.CanterOff or Legs.GallopOff && !Off) (Off, _wrong) = (!Off, 0);
        On = _bridge is null && _mixes && !_other && Clips.InStep(Shows, next) && double.IsFinite(_since);
        var goesOn = On ? _since / Clips.StrideOf(Shows)!.Value % 1 * Clips.StrideOf(next)!.Value : 0;
        if (!On) _between = Goes.At(next) ?? _between;
        (_before, Shows, _since, _shown, _bridge, _waits) = (Shows, next, goesOn, 0, null, 0);
        return next;
    }

    /// <summary>A horse that shied is in the first stride of a canter from now on, on the left lead, though it is no faster than at a trot yet: the clip ends just there.</summary>
    internal void Leave()
    {
        (Off, _wrong, _band, _leaves) = (false, 0, _leavesIn, true);
        Show(mount.Gaits.Has(HorseGait.Canter) ? Legs.Canter : Next(0, 0));
    }

    /// <summary>Something else ended in the first picture of the gait of this pace: it is in that from now on, on the left lead.</summary>
    internal void Leave(double pace)
    {
        (Off, _wrong, _band, _leaves) = (false, 0, mount.Gaits.Band(pace, 0), false);
        Begin(Clips.InsteadOf(Next(0, 0)));
    }

    /// <summary>Seconds it has shown it.</summary>
    internal double Since => _since;

    /// <summary>How fast its strides go by, against what its clips on level ground take: over rock its graph mixes others in.</summary>
    internal double Tempo { get; set; } = 1;

    /// <summary>What it shows began in this step.</summary>
    internal bool Anew => _shown == 0;

    /// <summary>What it shows began in this step, at its first picture.</summary>
    internal bool Begins => Anew && !On && _bridge is null;

    /// <summary>What begins in it in this step, as near as steps go.</summary>
    internal Beat Beat => Begins ? Beat.Gait : _bridge is null && Clips.StrideOf(Shows) is { } stride && double.IsFinite(_since) && _since % stride is var into && (into <= _step / 2 || stride - into < _step / 2) ? Beat.Stride : Beat.None;
    private double _step;

    /// <summary>It is on its way into what it shows, over a clip for just that.</summary>
    internal bool Crossing => _bridge is not null;

    /// <summary>The gait it shows went on in the stride of the one before it; otherwise it began at its first picture.</summary>
    internal bool On { get; private set; }

    /// <summary>Its gait is one of those that lie in one state of its graph (<see cref="Goes"/>).</summary>
    internal bool Mixed => _bridge is null && _mixes && Clips.InStep(Shows, Shows);

    /// <summary>What it shows, as its graph has it.</summary>
    internal uint State => _bridge?.State ?? (Mixed ? Goes.StateId : HorseClips.IdOf(Shows));

    /// <summary>The number for its gait. It keeps the last one while it shows something else: that state is still on its way out then. Null: its graph knows none.</summary>
    internal int? Number => !Clips.GoInStep ? null : Mixed ? Goes.At(Shows)!.Value : _number;
    private int _number;

    /// <summary>How far it is through a stride of its gait, 0 to 1, and how many seconds one takes; null: it isn't in one.</summary>
    internal (double Share, double Seconds)? StrideAfter(double seconds) => _bridge is null && Clips.StrideOf(Shows) is { } stride && double.IsFinite(_since) ? ((_since + seconds) / stride % 1, stride) : null;

    /// <summary>Its body showed something else for a while, and the gait begins from the first picture again.</summary>
    internal void Again()
    {
        if (Clips.StrideOf(Shows) is not null) Begin(Shows);
    }

    internal void Reset()
    {
        (Shows, Gait, _band, _since, _shown, _wrong, Off, Looks, _leaves, On) = (Legs.Stand, HorseGait.Standing, 0, double.PositiveInfinity, double.PositiveInfinity, 0, false, 0, false, false);
        (_bridge, _before, _waits, Tempo) = (null, Legs.Stand, 0, 1);
    }
}
