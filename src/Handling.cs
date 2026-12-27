// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the rider does with their weapon, as far as it changes how the horse goes.</summary>
[Flags]
internal enum RiderStance
{
    None = 0,
    /// <summary>The walk key.</summary>
    Walks = 1,
    /// <summary>Behind the shield. A locked foe is none of it: a rider who looks at one steers as always.</summary>
    Guards = 2,
    /// <summary>With a drawn bow or a charged staff.</summary>
    Aims = 4,
}

/// <summary>One step of a ride as the horse feels it.</summary>
/// <param name="Speed">Metres per second along the ground, measured; null while nothing is.</param>
/// <param name="Yaw">Where the body faces, in degrees; null while nobody knows.</param>
/// <param name="Airborne">In a jump.</param>
/// <param name="Busy">It rears or kicks: its legs are taken.</param>
/// <param name="Halt">Its rider wants to get off: it is pulled up, whatever the keys say.</param>
/// <param name="Winded">It is out of breath (<see cref="HorseWind"/>): asked for a gallop it canters.</param>
/// <param name="Water">Metres of water over the ground it stands on.</param>
/// <param name="Swims">It floats: no hoof reaches the ground.</param>
/// <param name="Slower">The share of the speed asked for that it doesn't go, while it gathers for a leap.</param>
/// <param name="Springs">A leap: it jumps now, going at least this fast ahead (0: as for any jump).</param>
/// <param name="Most">A move with a speed of its own runs: it goes no faster.</param>
/// <param name="Stroke">Afloat: the share of its pace that its stroke makes it faster in this step, below 0 slower (<see cref="Strokes"/>).</param>
/// <param name="Pace">It comes to a stand as its landing was made: it goes just so fast, and nobody asks it for anything (<see cref="Leaping"/>).</param>
/// <param name="Leaves">The share of its pace that the ground leaves it: tar holds a body back, and that isn't a wall.</param>
internal readonly record struct HandlingStep(double Seconds, PlayerInputSample Keys, RiderStance Stance, double? Speed, double? Yaw, bool Airborne, bool Busy, bool Halt = false,
    bool Winded = false, double Water = 0, bool Swims = false, double Slower = 0, double? Springs = null, double? Most = null,
    double? Pace = null, double Stroke = 0, double Leaves = 1);

/// <summary>What the horse's body is told for one step.</summary>
/// <param name="Move">The way it goes: X and Z of the world, length 1, or zero to stand.</param>
/// <param name="Look">The way it faces.</param>
/// <param name="Speed">Metres per second it should go.</param>
/// <param name="Flies">It is in the air: this speed is what it flies on with.</param>
/// <param name="Lift">Metres per second up that it gets on top of the game's own jump, once (<see cref="Leap"/>).</param>
/// <param name="Rise">Metres per second up that it goes in this step, on a great leap (<see cref="Leaping"/>); null: as the game lets it.</param>
internal readonly record struct HandlingOrder(Vector2 Move, Vector2 Look, double Speed, bool Jump, bool Flies = false, double Lift = 0, double? Rise = null);

/// <summary>
/// How a ridden horse answers its rider. Kiln's own seat gives the body full speed or none, and turns it at one rate from the first moment
/// to the last. This horse has a weight: it works up through its gaits and runs out through them, its turns build up and fade, and a jump
/// carries what it had. Nothing here knows the game: keys and what was measured go in, one order for the body comes out.
/// </summary>
/// <param name="reins">The numbers of its kind.</param>
/// <param name="own">This one's own; null for an average one.</param>
internal sealed class Handling(Reins reins, HorseNumbers? own = null)
{
    private readonly HorseNumbers _own = own ?? HorseNumbers.Average;
    private Reins Reins => reins;
    private double Canter => Reins.Canter * _own.Speed;
    private double Gallop => Reins.Gallop * _own.Speed;
    private double Swim => Reins.Swim * _own.Speed;

    private double _heading, _turn, _turnRate, _rein, _reinSide, _bendRate;
    private double _pace, _push, _stood, _stuck, _late, _hop, _leaves = 1;
    /// <summary>Afloat: degrees that the way it goes is behind its nose, and how much of its strokes there is.</summary>
    private double _behind, _strokes;
    private bool _knowsHeading, _stopping, _mayBack = true;
    private int _gear;
    private ulong _lastJump;
    private Asks _asks;
    /// <summary>The way it goes as its body sees it: X to the right, Y ahead.</summary>
    private Vector2 _aside = Vector2.UnitY;
    private bool _stands = true;

    /// <summary>Metres per second it goes by now; below zero it steps back.</summary>
    internal double Pace => _pace;
    /// <summary>Degrees it turns each second, to the right.</summary>
    internal double Turn => _turn;
    internal double Heading => _heading;
    /// <summary>How sharp it turns for its speed: -1 as sharp to the left as it can, 1 to the right. The body leans and bends by it.</summary>
    internal double Bend { get; private set; }
    /// <summary>Its rider pulls it up out of a run: 0 for none, 1 for a stop from a full gallop. Stays until it stands or goes on.</summary>
    internal double HardStop { get; private set; }
    /// <summary>Metres per second its rider asks for right now: 0 for nothing, less for the reins pulled.</summary>
    internal double Wants { get; private set; }

    private readonly record struct Asks(double Throttle, double Rein, Vector2 Stick, bool Sprint);

    /// <summary>Takes the horse over as it goes: somebody sat down on it, or something else let go of it.</summary>
    internal void Take(double? yaw, double speed, ulong lastSample)
    {
        (_heading, _knowsHeading) = (yaw ?? 0, yaw is not null);
        (_turn, _turnRate, _rein, _reinSide, _push, _stood, _stuck, _late, _hop, _leaves) = (0, 0, 0, 0, 0, 0, 0, 0, 0, 1);
        (Bend, _bendRate, _behind, _strokes) = (0, 0, 0, 0);
        _pace = double.IsFinite(speed) ? Math.Clamp(speed, 0, Gallop) : 0;
        (_stopping, _mayBack, _gear, _asks, _aside, _stands, HardStop, Wants) = (false, true, 0, default, Vector2.UnitY, _pace == 0, 0, 0);
        _lastJump = lastSample;
    }

    internal HandlingOrder Step(in HandlingStep step)
    {
        var dt = double.IsFinite(step.Seconds) ? Math.Clamp(step.Seconds, 0, 0.25) : 0;
        var jump = Read(step, dt);
        if (!_knowsHeading)
        {
            // Nobody knows where it faces: it stands, and turns to nowhere.
            if (step.Yaw is not { } yaw) return default;
            (_heading, _knowsHeading) = (yaw, true);
        }
        jump |= step.Springs is not null;
        LetsGo(step.Leaves);
        if (step.Pace is { } goes)
        {
            (_asks, _pace, _push, _hop, _stopping, HardStop) = (default, goes, 0, 0, false, 0);
            // Whoever still pulls when it stands pulled to stop: it doesn't step back before they let go.
            _mayBack = false;
            Steer(step, false, dt);
            return Order(false, false, dt);
        }
        if (step.Busy) (_asks, jump) = (default, false);
        if (step.Halt) (_asks, jump, _mayBack) = (new Asks(-1, 0, default, false), false, false);
        jump &= !step.Swims;
        var aside = !step.Swims && StepsAside(step.Stance);
        if (jump && !step.Airborne && _pace >= 0 && _pace < Reins.HopSpeed && _asks.Throttle > -Reins.BackPull) (_pace, _push, _hop) = (Reins.HopSpeed, 0, Reins.HopWaits);
        // A great leap carries it forward at least as fast as it says.
        if (jump && step.Springs is > 0 and var ahead && !step.Airborne && _pace >= 0 && _asks.Throttle > -Reins.BackPull) (_pace, _push, _hop) = (Math.Max(_pace, ahead), 0, Reins.HopWaits);
        // What it has when it leaves the ground it keeps until it is down again.
        if (step.Airborne)
        {
            _hop = 0;
            Stuck(step.Speed, dt);
        }
        else if (_hop > 0) _hop -= dt;
        else if (step.Swims) Swims(step, dt);
        else SetPace(step, aside, dt);
        Steer(step, aside, dt);
        return Afloat(step, Order(aside, jump, dt), dt) with { Flies = step.Airborne };
    }

    // -------------------------------------------------------------------------------------------------------- the rider

    /// <summary>Takes the keys in. True when the rider asks for a jump: once for each press.</summary>
    private bool Read(in HandlingStep step, double dt)
    {
        var keys = step.Keys;
        if (keys.Status != PlayerInputStatus.Fresh || (keys.Fields & PlayerInputFields.Move) == 0)
        {
            _late += dt;
            if (_late > Reins.LateFor) _asks = default;
            return false;
        }
        _late = 0;
        var stick = float.IsFinite(keys.Move.X) && float.IsFinite(keys.Move.Y) ? keys.Move : Vector2.Zero;
        var length = stick.Length();
        if (length > 1) (stick, length) = (stick / length, 1);
        double throttle = 0, rein = 0;
        if (length > Reins.DeadZone)
        {
            // Two keys at once are a stick pushed into its corner: full speed and a full turn, not seven tenths of each.
            var scale = length / Math.Max(Math.Abs(stick.X), Math.Abs(stick.Y));
            (rein, throttle) = (Past(stick.X * scale), Past(stick.Y * scale));
        }
        _asks = new Asks(throttle, rein, stick, (keys.Fields & PlayerInputFields.Sprint) != 0 && (keys.Held & PlayerInputButtons.Sprint) != 0);
        var jump = (keys.Fields & PlayerInputFields.Jump) != 0 && keys.SampleStep > _lastJump && (keys.Pressed & PlayerInputButtons.Jump) != 0;
        if (jump) _lastJump = keys.SampleStep;
        return jump;

        static double Past(double v) => Math.Abs(v) <= Reins.DeadZone ? 0 : Math.Clamp(v, -1, 1);
    }

    /// <summary>With the shield up or the bow drawn, left and right are steps to the side, for a horse that stands or walks. At a trot and faster, and
    /// for a rider who rides on, they turn it as always.</summary>
    private bool StepsAside(RiderStance stance) => !_asks.Sprint && _asks.Rein != 0 && Math.Abs(_pace) <= Reins.Walk + 0.01 &&
        (stance & (RiderStance.Guards | RiderStance.Aims)) != 0 && ((stance & RiderStance.Walks) != 0 || _asks.Throttle <= Reins.AsidePush);

    /// <summary>The speed the keys ask for. A half pushed stick is a trot.</summary>
    private double Asked(RiderStance stance, bool winded)
    {
        var push = _asks.Throttle;
        if (push <= 0)
        {
            _gear = 0;
            return 0;
        }
        if (_asks.Sprint) return winded ? Canter : Gallop;
        if ((stance & RiderStance.Walks) != 0) return Reins.Walk;
        var slack = Reins.PushSlack;
        if (_gear < 2 && push >= Reins.CanterPush || _gear == 2 && push < Reins.CanterPush - slack || _gear == 1 && push < Reins.TrotPush - slack || _gear == 0 && push >= Reins.TrotPush)
            _gear = push >= Reins.CanterPush ? 2 : push >= Reins.TrotPush ? 1 : 0;
        return _gear switch { 2 => Canter, 1 => Reins.Trot, _ => Reins.Walk };
    }

    // --------------------------------------------------------------------------------------------------------- the pace

    private void SetPace(in HandlingStep step, bool aside, double dt)
    {
        if (dt <= 0) return;
        Stuck(step.Speed, dt);
        var pulls = _asks.Throttle < -Reins.BackPull;
        Wants = aside ? Reins.Walk : pulls ? -Reins.Back : 0;
        if (aside)
        {
            HardStop = 0;
            _stopping = false;
            Go(Reins.Walk * Math.Min(1, _asks.Stick.Length()), Reins.Pull, Reins.Build, dt);
            return;
        }
        if (pulls && _pace > 0)
        {
            if (!_stopping) (_stopping, HardStop) = (true, _pace >= Reins.HardStopFrom ? Math.Min(1, _pace / Reins.Gallop) : 0);
            _mayBack = false;
            var pull = Reins.Pull + (Reins.PullAtGallop - Reins.Pull) * Reins.Share(_pace, Reins.Trot, Reins.Gallop);
            Slow(Math.Max(pull, _stopping && HardStop > 0 ? Reins.PullAtGallop * HardStop : 0), Reins.PullBuild, dt);
            return;
        }
        if (_pace == 0)
        {
            _stood += dt;
            (_stopping, HardStop) = (false, 0);
            if (!step.Halt && (_stood >= Reins.BackAfter || !pulls)) _mayBack = true;
        }
        if (pulls)
        {
            if (_mayBack) Go(-Reins.Back * Math.Min(1, -_asks.Throttle), Reins.BackPush, Reins.Build, dt);
            return;
        }
        // One that is at home in the water loses nothing in the shallows, and coming ashore faster than it runs it settles down like any other.
        var home = Reins.Swimmer is not null;
        var most = home ? Gallop : Reins.Wading(step.Water, Gallop);
        var asked = Math.Min(Asked(step.Stance, step.Winded), most) * (1 - step.Slower);
        if (step.Most is { } cap) asked = Math.Min(asked, cap);
        Wants = asked;
        if (asked > 0) (_stopping, HardStop) = (false, 0);
        // One that swam up to here is no faster than that, and just settles down to its walk.
        if (!home && Braked(Math.Max(most, Swim), dt)) return;
        if (asked > 0)
        {
            // A tight turn at speed costs some of it.
            asked *= 1 - Reins.TurnCosts * Math.Clamp(asked / Reins.Gallop, 0, 1) * Math.Min(1, Math.Abs(_turn) / Reins.TurnRate(_pace));
            var push = _asks.Sprint ? Reins.SprintPush + (Reins.SprintPushAtGallop - Reins.SprintPush) * Math.Clamp(_pace / Reins.Gallop, 0, 1) : Reins.Push;
            Go(asked, _pace > asked ? Reins.Settle : push, Reins.Build, dt);
            return;
        }
        if (_pace < 0) Go(0, Reins.BackPush, Reins.Build, dt);
        else Slow(Reins.RunOut + Reins.RunOutPerSpeed * _pace, Reins.Build, dt);
    }

    /// <summary>No hoof has any hold: it goes up and down with its speed slowly, stands on its haunches for nobody and never steps back.</summary>
    private void Swims(in HandlingStep step, double dt)
    {
        if (dt <= 0) return;
        Stuck(step.Speed, dt);
        (_stopping, HardStop) = (false, 0);
        var home = Reins.Swimmer;
        if (Braked(home is null ? Swim : home.Sprint * _own.Speed, dt)) return;
        var asked = Asked(step.Stance, step.Winded && home is null);
        if (asked > 0 && home is not null) AtHome(home, asked, step, dt);
        // One without a faster gait than its trot swims with all it has as well.
        else if (asked > 0) Swims((asked > Reins.Trot || asked >= Canter) && !step.Winded ? Swim : Reins.Walk, Reins.SwimPush, dt);
        else if (_pace < 0) Go(0, Reins.Drag, Reins.Build, dt);
        else if (_pace > 0) Swims(0, Reins.SwimPush, dt);
    }

    /// <summary>One that is at home there has two speeds, as on land, and a tight turn costs some of them. Faster than asked, as out of a run on land, it
    /// settles down as it does there.</summary>
    private void AtHome(Swimmer home, double asked, in HandlingStep step, double dt)
    {
        var fastest = home.Sprint * _own.Speed;
        // Out of breath it still has whatever costs none.
        var sprints = _asks.Sprint && !(step.Winded && home.SprintCosts > 0);
        var to = sprints ? fastest : (asked > Reins.Trot || asked >= Canter) && !(step.Winded && home.Costs > 0) ? Swim : Reins.Walk;
        to *= 1 - home.TurnCosts * Math.Clamp(to / fastest, 0, 1) * Math.Min(1, Math.Abs(_turn) / Reins.Between(home.Turns, _pace).Rate);
        Swims(to, sprints ? home.SprintPush : Reins.SwimPush, dt);
    }

    /// <summary>Faster it gets by itself; slower it is the water that takes it, whether its rider lets it go or only asks for less.</summary>
    private void Swims(double to, double push, double dt)
    {
        if (_pace <= to + 0.02)
        {
            Go(to, push, Reins.Build, dt);
            return;
        }
        var pulled = _asks.Throttle < -Reins.BackPull;
        var takes = Math.Max(pulled ? Reins.SwimPull : 0, Reins.Brakes.At(_pace));
        _push = Toward(Math.Min(_push, 0), -takes, (pulled ? Reins.Build : takes / WaterBrakes.ComesIn) * dt);
        _pace += _push * dt;
        if (_pace <= to || _pace < Reins.Stand) (_pace, _push) = (to, 0);
    }

    /// <summary>In the water nothing holds it on its way: it goes on where it went while its nose is already round, and with its strokes. On land again the rest of that is gone in a moment.</summary>
    private HandlingOrder Afloat(in HandlingStep step, in HandlingOrder order, double dt)
    {
        var drift = step.Swims ? Reins.Drift : 0;
        _behind = (_behind + (drift > 0 ? _turn * dt : 0)) * Math.Exp(-dt / Math.Max(drift, Ashore));
        if (Math.Abs(_behind) < 0.05 || order.Move == Vector2.Zero || _pace <= 0) _behind = 0;
        _strokes = Toward(_strokes, step.Swims && _asks.Throttle > 0 ? 1 : 0, dt / Strokes.ComeIn);
        var speed = step.Swims ? order.Speed * (1 + step.Stroke * _strokes) : order.Speed;
        if (_behind == 0) return order with { Speed = speed };
        var (sin, cos) = Math.SinCos(_behind * Math.PI / 180);
        return order with { Speed = speed, Move = new((float)(order.Move.X * cos - order.Move.Y * sin), (float)(order.Move.Y * cos + order.Move.X * sin)) };
    }

    private const double Ashore = 0.05;

    /// <summary>The water takes from it what it has too much. True while it does.</summary>
    private bool Braked(double most, double dt)
    {
        if (_pace <= most + 0.02) return false;
        _push = Toward(Math.Min(_push, 0), -Reins.Drag, Reins.PullBuild * dt);
        _pace = Math.Max(most, _pace + _push * dt);
        if (_pace == most) _push = 0;
        return true;
    }

    /// <summary>Comes up or down to a speed: the push builds up, and fades as the speed is reached.</summary>
    private void Go(double to, double push, double build, double dt)
    {
        if (_pace == 0 && to != 0) (_pace, _stood) = (Math.CopySign(Math.Min(Reins.SetOff, Math.Abs(to)), to), 0);
        var missing = to - _pace;
        var want = Math.Clamp(missing * Reins.EaseIn, -push, push);
        _push = Toward(_push, want, build * dt);
        var next = _pace + _push * dt;
        // Close enough, or past it: there.
        if (Math.Abs(missing) < 0.02 || (to - next) * missing < 0) (next, _push) = (to, 0);
        if (to == 0 && Math.Abs(next) < Reins.Stand) (next, _push) = (0, 0);
        _pace = next;
    }

    private void Slow(double pull, double build, double dt)
    {
        _push = Toward(Math.Min(_push, 0), -pull, build * dt);
        _pace += _push * dt;
        if (_pace < Reins.Stand) (_pace, _push) = (0, 0);
    }

    /// <summary>The ground that held it back lets go of it: it comes out with the pace it really had, and works itself up from there.</summary>
    private void LetsGo(double leaves)
    {
        leaves = Math.Clamp(leaves, 0.05, 1);
        if (leaves > _leaves) (_pace, _push) = (_pace * _leaves / leaves, 0);
        _leaves = leaves;
    }

    /// <summary>A horse that runs against a wall has no speed, whatever it was asked for: it keeps none for when the wall ends.</summary>
    private void Stuck(double? speed, double dt)
    {
        _stuck = speed is { } goes && _pace >= Reins.SetOff && goes < _pace * _leaves * Reins.StuckShare ? _stuck + dt : 0;
        if (_stuck > Reins.StuckAfter && _pace > Reins.StuckSpeed) (_pace, _push) = (Math.Max(Reins.StuckSpeed, _pace - Reins.StuckLoses * dt), 0);
    }

    // --------------------------------------------------------------------------------------------------------- the reins

    private void Steer(in HandlingStep step, bool aside, double dt)
    {
        if (dt <= 0) return;
        var rein = aside ? 0 : _asks.Rein;
        // A side just taken starts light. The same side held, or a stick pushed on, counts in full after a moment.
        if (rein == 0 || Math.Sign(rein) != _reinSide) (_rein, _reinSide) = (0, Math.Sign(rein));
        else _rein = Math.Min(1, _rein + dt / Reins.FullReinAfter);
        var hand = Reins.LightRein + (1 - Reins.LightRein) * _rein * _rein * (3 - 2 * _rein);
        var speed = Math.Abs(_pace);
        var (most, ease) = !step.Swims ? (Reins.TurnRate(speed), Reins.TurnEase(speed))
            : Reins.Swimmer is { } home ? Reins.Between(home.Turns, speed) : (Reins.SwimTurn, Reins.SwimEase);
        // In the water no hoof has to stand: there its gift counts at any speed.
        var able = step.Swims ? most * _own.Turning : Reins.TurnRate(speed, _own.Turning);
        var wanted = rein * hand * able * (step.Airborne ? Reins.TurnInAir : 1);
        (_turn, _turnRate) = Ease(_turn, wanted, _turnRate, ease, dt);
        var bend = aside || _pace < 0 ? 0 : Math.Clamp((_turn + Reins.BendAhead * _turnRate) / most, -1, 1);
        var (hundredths, rate) = Ease(Bend * 100, bend * 100, _bendRate, step.Airborne ? Reins.BendEaseInAir : Reins.BendEase, dt);
        (Bend, _bendRate) = (hundredths / 100, rate);
        _heading += _turn * dt;
        if (step.Yaw is { } body && Off(_heading, body) is var off && Math.Abs(off) > Reins.Lag) _heading = body + Math.CopySign(Reins.Lag, off);
        _heading = Off(_heading, 0);
    }

    /// <summary>A critically damped spring: the turn itself begins and ends without an edge, and never swings past.</summary>
    internal static (double Value, double Speed) Ease(double value, double to, double speed, double ease, double dt)
    {
        var w = 2 / Math.Max(1e-3, ease);
        var x = w * dt;
        var decay = 1 / (1 + x + 0.48 * x * x + 0.235 * x * x * x);
        var gap = value - to;
        var step = (speed + w * gap) * dt;
        speed = (speed - w * step) * decay;
        var next = to + (gap + step) * decay;
        return Math.Abs(next - to) < 0.05 && Math.Abs(speed) < 1 ? (to, 0) : (next, speed);
    }

    private HandlingOrder Order(bool aside, bool jump, double dt)
    {
        var radians = _heading * Math.PI / 180;
        var ahead = new Vector2((float)Math.Sin(radians), (float)Math.Cos(radians));
        var speed = Math.Abs(_pace);
        var stick = _asks.Stick;
        var to = aside && stick.LengthSquared() > 1e-4f ? Vector2.Normalize(stick) : Vector2.UnitY;
        // From a stand it goes the way it is asked at once. On its way it comes round to it, slower while it does, and with nothing asked it
        // stops the way it went.
        if (_pace <= 0 || _stands) _aside = to;
        else if (aside || _asks.Throttle > 0 || _asks.Rein != 0) _aside = Vector2.Lerp(_aside, to, (float)(1 - Math.Exp(-dt / Reins.AsideEase)));
        if (Vector2.DistanceSquared(_aside, to) < 1e-4f) _aside = to;
        _stands = speed < 1e-3;
        var goes = _aside.Length();
        if (_stands || _pace > 0 && goes < 1e-3) return new HandlingOrder(Vector2.Zero, ahead, 0, jump);
        if (_pace < 0 || _aside == Vector2.UnitY) return new HandlingOrder(_pace < 0 ? -ahead : ahead, ahead, speed, jump);
        return new HandlingOrder((new Vector2(ahead.Y, -ahead.X) * _aside.X + ahead * _aside.Y) / goes, ahead, speed * Math.Min(1, goes), jump);
    }

    internal static double Toward(double value, double to, double most) => Math.Abs(to - value) <= most ? to : value + Math.CopySign(most, to - value);

    /// <summary>From one direction to another, -180 to 180 degrees.</summary>
    internal static double Off(double yaw, double from) => ((yaw - from + 180) % 360 + 360) % 360 - 180;
}
