// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>One step of a ride on an animal that can leap, as the leap sees it.</summary>
/// <param name="Keys">The rider's keys.</param>
/// <param name="Ready">It could leap now: its rider sits, its legs are free and it has ground under them.</param>
/// <param name="Airborne">In a jump or a fall.</param>
/// <param name="TookOff">In this step it left the ground on a jump.</param>
/// <param name="Y">The height of its body.</param>
/// <param name="Breath">What is left of its breath, 0 to 1; 1 for one that never tires.</param>
/// <param name="Runs">It goes faster than its walk.</param>
/// <param name="Pace">Metres per second it goes ahead.</param>
/// <param name="Gait">The gait it shows.</param>
/// <param name="Stride">How far it is through its stride by the end of this step, 0 to 1, and how many seconds one takes; null: it has none.</param>
internal readonly record struct LeapStep(double Seconds, PlayerInputSample Keys, bool Ready, bool Airborne, bool TookOff, double Y, double Breath, bool Runs, double Pace = 0,
    HorseGait Gait = HorseGait.Standing, (double Share, double Seconds)? Stride = null);

/// <summary>What the ride does with it.</summary>
/// <param name="Keys">What the animal's own handling reads: a press that may still become a leap is kept from it.</param>
/// <param name="Springs">Jump now, going at least this fast ahead (0: the plain jump); null: nothing of the kind.</param>
/// <param name="Slower">The share of its speed that gathering takes.</param>
/// <param name="Rise">Metres per second up that it goes in this step, on a leap; null: as the game lets it.</param>
/// <param name="Breath">The share of its breath that this step takes.</param>
/// <param name="Landed">A great leap came down in this step, from so many metres above; null: none did.</param>
/// <param name="Pace">Metres per second it goes in this step whatever its rider asks: it comes to a stand as its landing was made. Null: as they ask.</param>
internal readonly record struct LeapOrder(PlayerInputSample Keys, double? Springs = null, double Slower = 0, double? Rise = null, double Breath = 0,
    double? Landed = null, double? Pace = null);

/// <summary>
/// A leap under way (<see cref="Leaps"/>). The game's own jump throws the body up at one speed; from the step it leaves the ground the leap says the speed up
/// itself, along the arc it wants, until it is at the top or something is in the way. Coming down is the game's. Nothing here knows the game.
/// </summary>
/// <param name="gift">How much higher or lower than others this one leaps.</param>
internal sealed class Leaping(Leaps how, double gift)
{
    internal double JumpFactor { get; set; } = gift;

    /// <summary>What the game takes off a body's speed up, each second.</summary>
    internal const double Gravity = 25;
    /// <summary>A jump that hasn't left the ground after so many seconds doesn't come.</summary>
    private const double Waits = Reins.HopWaits + JumpWatch.TakeOffSeconds;
    /// <summary>So many steps in a row that it gets up by less than <see cref="Gets"/> of what it was told: something is over it.</summary>
    private const int Blocked = 2;
    private const double Gets = 0.25;
    /// <summary>One that lands on the spot has lost what pace it had after so many seconds: its paws are down, and stay where they are.</summary>
    private const double Plants = 0.1;
    /// <summary>So much faster than its faster clip it can still brake: the paws slide by the rest, and nobody sees it.</summary>
    private const double Braves = 1.1;
    /// <summary>From the step it is told to jump until the game has it off the ground.</summary>
    private const double TakesOff = 2 / 60.0;

    private double _held = -1;      // seconds Jump has been held for a leap; below 0: not
    private double _late, _wait;    // without the rider's keys, and until the next leap
    private ulong _lastPress;
    private double _breath = 1;

    private double _coming;         // metres of the leap that is about to leave the ground; 0: none
    private double _takes, _comes;  // its breath, and how long it may still take
    private double _speed, _since;  // the speed up it began with, and seconds since
    private double _flown;          // the same, but only as long as the game really moved its body meanwhile (SaddleTick.Moved): its arc goes by that, or a slow server's leap would be half as high
    private double? _asked;         // metres it was told to get up by in the last step
    private bool _rising, _leapt, _aloft;
    private int _stuck;
    private double _y, _top, _lands;
    private LeapClip? _landing;
    private bool _ahead;            // its rider asks it to go on, as far as anybody knows
    private bool _runsOn;           // it came down running
    private Halt? _halt;            // it comes to a stand; so many seconds since it is down:
    private double _down;

    private readonly StrideLooks? _gathers = how.Running is { ByNumber: false } running ? new(running.On) : null;
    // Out of its stride: the spring it waits for or that runs, in how many seconds that begins, how long it has been running, and with how much of a leap.
    private RunningLeap.Spring? _spring;
    private double _beginsIn, _sprang, _metres;

    /// <summary>How its pace goes at a landing: it stays for a moment, goes evenly and is gone. From <paramref name="Frees"/> on its rider can ride off again.</summary>
    private readonly record struct Halt(double Pace, double Holds, double Stands, double Frees)
    {
        internal double At(double seconds) => Pace * Math.Clamp((Stands - seconds) / (Stands - Holds), 0, 1);
    }

    /// <summary>It is on the way off the ground for a leap, or in the air on one.</summary>
    internal bool Leaps => _coming > 0 || _leapt || _spring is not null;

    /// <summary>How much of a whole leap it has gathered, how much its breath lets it, each 0 to 1, and in how many seconds it has all of it; null: it isn't at that.</summary>
    internal (double Share, double Most, double Seconds)? Gathered => _held < how.Tap ? null
        : (Math.Min(1, (_held - how.Tap) / (how.Full - how.Tap)), how.High > how.Low ? Math.Clamp((Height(1, _breath) - how.Low) / (how.High - how.Low), 0, 1) : 1, Math.Max(0, how.Full - _held));

    /// <summary>The look it shows now; null: whatever its legs do. Once in every step.</summary>
    /// <param name="anew">They began that in this step, from the first picture.</param>
    internal LeapClip? Look(Legs legs, bool anew)
    {
        var look = Looks(legs, anew);
        InStride = look is not null && look == _gathers?.Look;
        return look;
    }

    /// <summary>The look it shows now goes on in the stride of its legs: whatever comes after it can do so too.</summary>
    internal bool InStride { get; private set; }

    /// <summary>It gathers itself as it runs, and its graph shows that by a number: the same gait, low (<see cref="Lands"/>).</summary>
    internal bool Low { get; private set; }

    private LeapClip? Looks(Legs legs, bool anew)
    {
        // It springs already, or still waits for its moment.
        var springs = _spring is not null && _beginsIn <= 0;
        var gathers = _held >= how.Tap || _spring is not null && !springs;
        var byNumber = how.Running is { ByNumber: true };
        var goes = byNumber && Goes.At(legs) is not null;
        // Until it has sprung: its gait is still on its way out then.
        Low = byNumber && (_held >= how.Tap || _coming > 0 || _spring is not null);
        var strides = _gathers?.Step(gathers, legs, anew);
        return springs && !(_aloft && _sprang >= _spring!.Look.Seconds) ? _spring!.Look
            // Until it leaves the ground, too: its legs don't come back for the step or two between.
            : _held >= how.Tap || _coming > 0 || _spring is not null && !_aloft ? goes ? null : strides ?? how.Gathers
            : _leapt && _aloft ? _spring is null && how.Springs is { } up && _since < up.Seconds ? up : how.Flies
            : _lands > 0 ? _landing
            : strides;
    }

    /// <summary>Its last feet still push it off: its rider goes on as in the gait, and rises with it as it leaves the ground, or a little sooner (<see cref="RunningLeap.RiderSooner"/>).</summary>
    internal bool Pushes => _spring is { } spring && !_aloft && _sprang < spring.Lifts - how.Running!.RiderSooner;

    /// <summary>What it shows in place of what its legs would as it runs on out of a leap; null: nothing else. Its legs say how long.</summary>
    internal LeapClip? RunsOn(Legs legs)
    {
        if (legs is not (Legs.LandRunning or Legs.LandRunningOff)) _runsOn = false;
        return _runsOn ? how.LandsRunning : null;
    }

    /// <summary>Metres per second that it brakes from, for its graph (<see cref="LeapBrake"/>): the pace it had as it came down last. Null: it has no such landing.</summary>
    internal double? Brakes { get; private set; } = how.Brakes is null ? null : 0;

    /// <summary>What its graph hears as "lands": <see cref="Brakes"/>, and with so much more its gaits are gathered (<see cref="RunningLeap.Low"/>). Null: it has neither.</summary>
    internal double? Lands => how.Running is { ByNumber: true } ? (Brakes ?? 0) + (Low ? RunningLeap.Low : 0) : Brakes;

    internal LeapOrder Step(in LeapStep step)
    {
        var dt = double.IsFinite(step.Seconds) ? Math.Clamp(step.Seconds, 0, 0.25) : 0;
        (_wait, _breath) = (Math.Max(0, _wait - dt), step.Breath);
        _lands = Math.Max(0, _lands - dt);
        if (step.Keys.Status == PlayerInputStatus.Fresh && (step.Keys.Fields & PlayerInputFields.Move) != 0) _ahead = step.Keys.Move.Y > Reins.DeadZone;
        // One that lands running goes on: a soft landing isn't worth stopping its legs for.
        if (step.Runs && _landing == how.LandsSoft) _lands = 0;
        var (keys, springs) = Press(step, dt);
        springs ??= Strides(step, dt);
        var takes = Fly(step, dt, out var rise, out var landed);
        return new LeapOrder(keys, springs, _held >= how.Tap || _spring is not null && !_aloft ? 1 - how.GathersAt : 0, rise, takes, landed, Halts(dt));
    }

    /// <summary>Jump: pressed, held and let go. A press it can't leap with goes through as it is, and is the jump it always was.</summary>
    private (PlayerInputSample Keys, double? Springs) Press(in LeapStep step, double dt)
    {
        var keys = step.Keys;
        var known = keys.Status == PlayerInputStatus.Fresh && (keys.Fields & PlayerInputFields.Jump) != 0;
        var pressed = known && keys.SampleStep > _lastPress && (keys.Pressed & PlayerInputButtons.Jump) != 0;
        if (pressed) _lastPress = keys.SampleStep;
        var held = known && (keys.Held & PlayerInputButtons.Jump) != 0;
        var without = keys with { Pressed = keys.Pressed & ~PlayerInputButtons.Jump };
        // One that gathers itself on the spot doesn't step back.
        if (_held >= how.Tap && step.Pace <= 0) without = without with { Move = keys.Move with { Y = Math.Max(0, keys.Move.Y) } };

        if (_held < 0)
        {
            // It is on its way already.
            if (_spring is not null && !_aloft) return (without, null);
            if (!pressed || !step.Ready || _wait > 0 || Leaps || Height(1, step.Breath) < how.Low) return (keys, null);
            // Down and up again in one sample: a tap.
            if (!held) return (without, 0);
            (_held, _late) = (0, 0);
            return (without, null);
        }
        if (!step.Ready)
        {
            _held = -1;
            return (keys, null);
        }
        if (!known)
        {
            // Keys that are late say nothing: it waits for them a moment.
            if ((_late += dt) > Reins.LateFor) _held = -1;
            return (keys, null);
        }
        _late = 0;
        if (held)
        {
            _held += dt;
            return (without, null);
        }
        var seconds = _held;
        _held = -1;
        if (seconds < how.Tap) return (without, 0);
        var metres = Height((seconds - how.Tap) / (how.Full - how.Tap), step.Breath);
        if (metres < how.Low) return (without, 0);
        if (step.Stride is { } stride && how.Running?.Next(step.Gait, stride.Share, stride.Seconds) is { } next)
        {
            // From this step on: Strides takes it off again right away.
            (_spring, _beginsIn, _sprang, _metres) = (next.Spring, next.In + dt, 0, metres);
            return (without, null);
        }
        return (without, Off(metres));
    }

    /// <summary>It jumps now. Returns how fast it goes ahead at least.</summary>
    private double Off(double metres)
    {
        (_coming, _takes, _comes) = (metres * JumpFactor, how.Stamina * metres / how.High, Waits);
        return how.Ahead * metres / how.High;
    }

    /// <summary>Out of its stride: it waits for its moment, and its last feet push it off before it jumps. How fast it goes ahead then; null: not yet, or it is off already.</summary>
    private double? Strides(in LeapStep step, double dt)
    {
        if (_spring is not { } spring) return null;
        if (_beginsIn > 0)
        {
            // The step that is nearest to its moment.
            _beginsIn -= dt;
            if (_beginsIn < dt / 2) _beginsIn = 0;
        }
        else _sprang += dt;
        if (_metres <= 0) return null;
        if (!step.Ready)
        {
            _spring = null;
            return null;
        }
        if (_beginsIn > 0 || _sprang + dt / 2 < spring.Lifts - TakesOff) return null;
        var metres = _metres;
        _metres = 0;
        return Off(metres);
    }

    /// <summary>How high a leap goes after this share of the hold that makes it higher. With little breath it leaps less high.</summary>
    private double Height(double share, double breath)
    {
        var metres = how.Low + (how.High - how.Low) * Math.Clamp(share, 0, 1);
        return how.Stamina > 0 ? Math.Min(metres, how.High * Math.Max(0, breath) / how.Stamina + 1e-9) : metres;
    }

    /// <summary>What it does in the air. Returns the breath that the leap takes in the step it begins.</summary>
    private double Fly(in LeapStep step, double dt, out double? rise, out double? landed)
    {
        (rise, landed) = (null, null);
        var takes = 0.0;
        if (_coming > 0 && step.TookOff)
        {
            (_speed, _since, _flown, _asked, _stuck, _rising, _leapt) = (Math.Sqrt(2 * Gravity * _coming), 0, 0, null, 0, true, true);
            (takes, _coming) = (_takes, 0);
        }
        else if (_coming > 0 && (_comes -= dt) <= 0) (_coming, _spring) = (0, null);

        if (step.Airborne)
        {
            (_top, _aloft) = (_aloft ? Math.Max(_top, step.Y) : step.Y, true);
            if (_rising)
            {
                _stuck = _asked is { } asked && asked > 0 && step.Y - _y < asked * Gets ? _stuck + 1 : 0;
                // What it goes up by in the middle of this step; the game takes its share off again.
                var moves = SaddleTick.Moved(dt);
                var up = _speed - Gravity * _flown + Gravity * moves / 2;
                if (up <= 0 || _stuck >= Blocked) _rising = false;
                else (rise, _asked) = (up, (up - Gravity * moves) * moves);
                _flown += moves;
            }
            if (_leapt) _since += dt;
        }
        else if (_aloft) landed = Down(step);
        _y = step.Y;
        return takes;
    }

    /// <returns>Metres it came down, if it was a great leap.</returns>
    private double? Down(in LeapStep step)
    {
        var fell = _top - step.Y;
        var hard = fell >= how.HardFrom;
        var brakes = hard && how.Brakes is { } made && step.Pace >= made.From ? made : null;
        (_landing, _lands, _runsOn, _halt, _down, _spring) = (null, 0, false, null, 0, null);
        // Its rider wants to go on, or it is faster than it could brake: it lands in its stride and loses nothing.
        if (step.Runs && (_ahead || !hard || step.Pace > brakes?.Fastest * Braves)) _runsOn = hard || _leapt;
        else if (brakes is not null)
        {
            (_landing, _lands, Brakes) = (brakes.Look, brakes.Look.Seconds, step.Pace);
            _halt = new(step.Pace, brakes.Holds, brakes.Stands, brakes.Stands);
        }
        else if (hard)
        {
            (_landing, _lands) = (how.LandsHard, how.LandsHard?.Seconds ?? 0);
            if (how.GoesOn is { } frees) _halt = new(Math.Max(0, step.Pace), 0, Plants, frees);
        }
        else if (_leapt)
        {
            (_landing, _lands) = (how.LandsSoft, how.LandsSoft?.Seconds ?? 0);
            if (!_ahead && how.GoesOn is { } frees) _halt = new(Math.Max(0, step.Pace), 0, Plants, Math.Min(frees, _lands / 3));
        }
        if (_leapt) _wait = how.Again;
        double? leapt = _leapt ? Math.Max(0, fell) : null;
        (_aloft, _leapt, _rising) = (false, false, false);
        return leapt;
    }

    /// <summary>The pace of its landing in this step; null: it is over, or its rider rides off again.</summary>
    private double? Halts(double dt)
    {
        if (_halt is not { } halt) return null;
        if (_down >= halt.Frees && (_lands <= 0 || _ahead || _held >= 0 || _coming > 0))
        {
            (_halt, _lands) = (null, 0);
            return null;
        }
        // What it goes in the middle of this step: all of them together are the way its clip goes.
        var pace = halt.At(_down + dt / 2);
        _down += dt;
        return pace;
    }

    /// <summary>The rider doesn't steer any more, or it came down in water: nothing of the leap is left but the wait.</summary>
    internal void Drop()
    {
        if (_leapt) _wait = how.Again;
        (_held, _coming, _lands, _aloft, _leapt, _rising, _runsOn, _halt, _spring) = (-1, 0, 0, false, false, false, false, null, null);
        _gathers?.Drop();
    }
}
