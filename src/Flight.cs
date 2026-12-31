// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Where the game has a pegasus.</summary>
internal enum AirPlace { Unknown, Ground, TakesOff, Air, Lands, Falls, Lost }

/// <summary>Why it can't come down here.</summary>
internal enum LandNo { None, Later, Water, Uneven, Blocked, NoGround, Other }

/// <summary>What the game says of a flight in this step; it can be a step old.</summary>
/// <param name="Height">Metres from its feet to the ground; null when nobody knows, or nothing is near.</param>
/// <param name="Velocity">Metres per second it really has.</param>
/// <param name="Ordered">What it was told.</param>
/// <param name="Land">Whether it could stand right below.</param>
/// <param name="LandWhy">The same in Kiln's words.</param>
/// <param name="TakeOffNo">Why it can't take off now; null when it can.</param>
/// <param name="Met">What the body has met last on this flight, from a game that says so itself; it stays there. Null where it doesn't, or when it was nothing.</param>
internal readonly record struct AirNow(AirPlace Place, double? Height, Vector3 Velocity, Vector3 Ordered, LandNo Land, string? LandWhy, string? TakeOffNo, AirMet? Met = null);

/// <summary>What the body is told for one step in the air.</summary>
internal readonly record struct AirOrder(Vector3 Velocity, Vector3 Look, Quaternion? Attitude);

/// <summary>The game as a flight sees it.</summary>
internal interface IFlightHost
{
    /// <summary>How it moves in the air: only the plain looks, for a game that shows the blended ones wrong.</summary>
    bool PlainLooks { get; }
    RollKey RollKeys { get; }
    AirNow Read(RideSnapshot ride);
    /// <summary>Goes over into flight with the speed it has, and from here on only our orders steer it. Null: it does. Else why not.</summary>
    /// <param name="how">The animal's numbers: what it collides with up there.</param>
    /// <param name="later">It isn't decided yet: ask again in the next step.</param>
    string? TakeOff(RideSnapshot ride, Wings how, out bool later);
    bool Fly(RideSnapshot ride, in AirOrder order);
    /// <summary>It runs on as its feet touch. Null: it will. Else why not.</summary>
    string? TouchDown(RideSnapshot ride, out LandNo no);
    /// <summary>It stops flying where it is, from the next step on, and no order counts any more: it stands, falls or swims there. False: not yet.</summary>
    bool Drop(RideSnapshot ride);
    void KeepFlying(RideSnapshot ride);
    /// <summary>It stands on the ground again: the seat steers it as before.</summary>
    void Landed(RideSnapshot ride);
    void Show(EntityId horse, in AirPicture picture);
    /// <summary>It is down, and stays on its place while its clip ends. One with nobody on it is steered by somebody else than the saddle.</summary>
    void Stands(EntityId horse, ISaddleHost world) => world.HoldStill(horse);
    /// <summary>What the wind and the wings of a low flight drive off the ground.</summary>
    void Stir(EntityId horse, in AirOverGround now) { }
    /// <summary>How deep the water over this ground is; 0 for none.</summary>
    double WaterOver(WorldPosition ground);
    /// <summary>One line about what the body's graph got, when somebody knows it.</summary>
    string? Seen(EntityId horse);
    /// <summary>How far it may lean ahead on its rider's own screen, from now on. Null: it does. Else why not.</summary>
    string? Lead(RideSnapshot ride, in AirLead lead) => "nobody draws that";
}

/// <summary>Between the ground and the ground.</summary>
internal enum FlightPart
{
    Ground,
    /// <summary>From a stand: the clip that jumps up.</summary>
    LiftsOff,
    Flies,
    /// <summary>It comes down where it is.</summary>
    ComesDown,
    /// <summary>The clip that sets it on its feet.</summary>
    SetsDown,
    /// <summary>At a run: its feet touch, and what it has more than a gallop it runs off.</summary>
    TouchesDown,
    /// <summary>It went into the ground or into rock too hard to go on.</summary>
    Crashes,
    /// <summary>It goes under in deep water, and swims as soon as that has slowed it down.</summary>
    Dives,
}

/// <summary>One step of a flight, as the ride knows it.</summary>
/// <param name="Body">Where it is and how it stands.</param>
internal readonly record struct FlightTick(double Seconds, PlayerInputSample Keys, bool Dodge, EntityTransform Body);

/// <summary>
/// The flights of one ridden pegasus. On the ground it only listens for Jump being held; in the air it reads the rider (<see cref="AirReins"/>), flies
/// (<see cref="Flying"/>), shows it (<see cref="AirShow"/>) and brings it down again. What it does and why it doesn't is in the log, a line for each change.
/// </summary>
internal sealed partial class Flight(IFlightHost host, ISaddleHost world, HorseBody horse, HorseWind? wind)
{
    /// <summary>Seconds the game may take until it agrees that the pegasus is in the air, or down.</summary>
    private const double Agrees = 0.6;

    partial void CatchLip(RideSnapshot ride, in AirKeys keys, in AirNow now, AirMet? met, double dt, ref bool handled);
    partial void TryStrike(RideSnapshot ride, in AirKeys keys, in AirNow now, AirMet? met, double dt, ref bool handled);
    partial void Soar(in FlightTick tick, bool lands, ref Vector3 velocity);
    /// <summary>Seconds a touch-down may take until it flies on.</summary>
    internal const double SetsDownFor = 5;

    /// <summary>The numbers of the animal under the rider, and what it can show.</summary>
    private Wings _how => _wings.How;
    private readonly AirLooks _looks = horse.Mount.Air!.Looks;
    private readonly Flying _wings = new(horse.Mount.Air!.Wings, horse.Numbers);
    private readonly AirShow _show = new(horse.Mount.Air!.Looks, horse.WasWild);
    private readonly AirReins _reins = new();
    private readonly AirContact _contact = new();
    private Reins Reins => horse.Mount.Reins;
    private WorldPosition? _was;
    /// <summary>For how much of the last two steps the game moved the body.</summary>
    private (double Last, double Before) _moves = (SaddleTick.MovesFor, SaddleTick.MovesFor);
    private double _held, _time, _sink, _says, _off, _water, _waterIn, _skims, _asks, _airborne, _lost;
    private double _heading, _askew, _hits, _along, _offGround, _brushed;
    /// <summary>What it runs, slides or lies on: straight away from it.</summary>
    private Vector3 _on = Vector3.UnitY;
    private bool _touched, _lies;
    /// <summary>The game has said itself what it met, and in which step last.</summary>
    private bool _tells;
    private ulong _metIn;
    private double _untold, _gets = double.NaN;
    /// <summary>It came out of deep water and hasn't had its feet over it yet. Until then nothing counts as ground, and nothing as falling in.</summary>
    private bool _wet;
    /// <summary>It came out of deep water in this flight; and metres that its feet were over it by the last reading.</summary>
    private bool _swam;
    private double _over;
    /// <summary>How high the water below lies in the world; not a number where there is none.</summary>
    private double _surface = double.NaN;
    /// <summary>Metres of water over the ground below, where it isn't deep enough to swim in.</summary>
    private double _shallow;
    /// <summary>It runs in water in which the game knows no landing.</summary>
    private bool _wades;
    /// <summary>Whatever it touches is nothing that the game's look down sees: one of its own trees, rocks or posts, on which it knows no landing either.</summary>
    private bool _high;
    /// <summary>It stands on such a thing: it only has to come to a halt there and stop flying.</summary>
    private bool _settles;
    /// <summary>Seconds since something was under its feet, since anything touched it, for which it has hung there, and for which it slides off.</summary>
    private double _carried, _clear, _hangs, _slips;
    /// <summary>The way it slides off, level.</summary>
    private Vector3 _slipsTo;
    /// <summary>Where it has begun to hang, and metres it was told to sink since then. What is caught between two things trembles: only its way tells.</summary>
    private WorldPosition _hungAt;
    private double _told;
    /// <summary>It was told to stop flying (<see cref="IFlightHost.Drop"/>): so many seconds the game has let it fall, or fly on, since then.</summary>
    private bool _drops;
    private double _dropped;
    /// <summary>Metres of water where nobody can see the bed.</summary>
    private const double Unfathomed = 1000;
    /// <summary>Steps since somebody else ended the ride and the body was told to stand up; -1: nobody did.</summary>
    private int _rights = -1;
    private bool _waits, _leaps, _refused;
    private string? _why;
    /// <summary>What its rider's game was told last.</summary>
    private AirLead _lead;

    internal FlightPart Part { get; private set; }
    internal bool Up => Part != FlightPart.Ground;
    /// <summary>It has touched down at a run and shows that stride: so many seconds more.</summary>
    internal double RunsOut { get; private set; }
    internal Flying Wings => _wings;
    internal AirLook Look => _show.Look;
    /// <summary>The rider's pose, and what the graph is told.</summary>
    internal AirPicture Picture { get; private set; }
    /// <summary>The rider got off up here.</summary>
    internal bool LetsGo { get; private set; }
    /// <summary>Metres per second over the ground as it came down.</summary>
    internal double LandedAt { get; private set; }
    /// <summary>In this step it crashed into something, so many m/s straight into it; 0 in every other.</summary>
    internal double Crash { get; private set; }
    /// <summary>What it shows of that crash throws up its own dust and makes its own sounds, and its breast hits the ground <see cref="AirLooks.CrashHits"/> later.</summary>
    internal bool CrashShows => _lies && _looks.Has(_crash);
    private AirLook _crash = AirLook.CrashDown;
    /// <summary>In this step something began that pushes its rider's view, so many seconds from now.</summary>
    internal (AirPush Push, double After) Pushes { get; private set; }
    /// <summary>In this step it went into deep water, so many m/s straight into it; 0 in every other.</summary>
    internal double Splash { get; private set; }
    /// <summary>In this step its hooves touched, at a run.</summary>
    internal bool Touched { get; private set; }
    /// <summary>Its rider sees it lean at once (<see cref="AirLead"/>). Off until an admin tries it: how it feels without is what was accepted.</summary>
    internal bool Leads { get; private set; }

    /// <summary>It flies by itself: what it wants in a step, as if that were its rider's keys. Null: it does what its rider says.</summary>
    internal Func<double, AirKeys>? Own { get; private set; }
    internal NestRide? Lesson { get; set; }

    /// <summary>It goes its own way from now on, or (null) its rider has the reins.</summary>
    /// <param name="keys">What they hold at that moment is no press.</param>
    internal void Goes(Func<double, AirKeys>? own, in PlayerInputSample keys = default, bool dodge = false)
    {
        if (own is null && Own is not null) _reins.Take(keys, dodge);
        Own = own;
    }

    /// <summary>What its next hard beat shows instead of that, once (<see cref="AirShow.Instead"/>), and whether that shows now.</summary>
    internal AirState? Flings { get => _show.Instead; set => _show.Instead = value; }
    internal bool Flung => _show.Shown is not null;
    /// <summary>How far down its nose may be shown (<see cref="AirShow.DownMost"/>).</summary>
    internal double DownMost { set => _show.DownMost = value; }
    /// <summary>It wants no beat any more (<see cref="AirShow.Calm"/>).</summary>
    internal bool Calm { set => _show.Calm = value; }

    private WindRules Rules => WindRules.Of(world.Rules, horse.Numbers);
    private AirToll Toll => AirToll.Of(_how, world.Rules.FlightStamina);
    /// <summary>What a rider's flight costs. Where it goes by itself costs nobody anything.</summary>
    private HorseWind? Wind => Own is null ? wind : null;
    private void Tires(double seconds, in AirEffort effort = default) => Wind?.Fly(seconds, effort, Rules, Toll.Back);
    private bool Breath => Wind is not { Spent: true };
    private double Bar => Wind?.Share ?? 1;

    // ------------------------------------------------------------------------------------------------------- on the ground

    /// <summary>One step on the ground: the stride of a touchdown at a run goes on, whatever else happens. No hoof strides on in the water.</summary>
    internal void Runs(double seconds, bool swims) => RunsOut = swims ? 0 : Math.Max(0, RunsOut - seconds);

    /// <summary>One step on the ground. Jump held long enough takes it into the air; a tap is the jump it always was.</summary>
    /// <param name="keys">What the horse's own handling will read: a press that may still become a take-off is kept back.</param>
    /// <param name="turn">The graph's number.</param>
    /// <param name="swims">There is no jump there, but the same key, the same time and the same price take it out of the water.</param>
    /// <returns>True when it is in the air from this step on.</returns>
    internal bool Ground(in FlightTick tick, RideSnapshot ride, ref PlayerInputSample keys, double pace, bool airborne, double turn, bool swims = false)
    {
        if (keys.Status != PlayerInputStatus.Fresh || (keys.Fields & PlayerInputFields.Jump) == 0) return false;
        // Without a clip for it there is no way out of deep water.
        if (swims && !_how.CanStartFromWater)
        {
            (_waits, _leaps) = (false, false);
            return false;
        }
        var (held, pressed) = ((keys.Held & PlayerInputButtons.Jump) != 0, (keys.Pressed & PlayerInputButtons.Jump) != 0);
        if (pressed && !_waits && !_leaps)
        {
            (_held, _refused) = (0, false);
            if (swims || pace < Reins.Trot * 0.75 && !airborne) _waits = true;
            else _leaps = true;
        }
        else if (_waits || _leaps) _held += tick.Seconds;
        // The leap ended in the water, and Jump is still held.
        if (swims && _leaps) (_waits, _leaps) = (!_refused, false);
        if (_waits)
        {
            keys = keys with { Pressed = keys.Pressed & ~PlayerInputButtons.Jump };
            if (!held)
            {
                // A tap: the jump, a moment late.
                _waits = false;
                keys = keys with { Pressed = keys.Pressed | PlayerInputButtons.Jump };
                return false;
            }
            if (_held + 1e-6 < WarHorse.Wings.HoldFor) return false;
            if (Asks(ride) is not { } goes) return false;
            _waits = false;
            if (!goes)
            {
                keys = keys with { Pressed = keys.Pressed | PlayerInputButtons.Jump };
                return false;
            }
            if (swims)
            {
                Begin(FlightPart.Flies, tick, "out of the water");
                (_wet, _swam) = (true, true);
                var look = host.PlainLooks ? AirLook.Flap : AirLook.WaterOff;
                _wings.Take(_heading, Math.Max(pace, 0), _how.WaterUp, _how.ClimbOut, _how.WaterMetres, _looks.Later(look));
                _show.Take(look, turn, 0);
                Pushes = (AirPush.TakesOff, _looks.Later(look));
                return true;
            }
            Begin(FlightPart.LiftsOff, tick, "from a stand");
            _show.Take(AirLook.TakeOff, turn, _looks.NoseUp);
            return true;
        }
        if (!_leaps) return false;
        if (!held)
        {
            _leaps = false;
            return false;
        }
        // Out of the leap, once it is off the ground; or straight out of the gallop when no leap comes.
        if (_held < WarHorse.Wings.HoldFor || !airborne && _held < Reins.HopWaits || _refused) return false;
        if (Asks(ride) is not { } leaves) return false;
        _leaps = false;
        if (!leaves) return false;
        Begin(FlightPart.Flies, tick, airborne ? "out of a leap" : "at a run");
        _wings.Take(_heading, Math.Max(pace, 0), Math.Clamp(ride.Status == RideStatus.Active ? _rise : 0, 0, 9), _how.ClimbOut, _how.LeapMetres);
        _show.Take(host.PlainLooks ? AirLook.Flap : AirLook.LeapFly, turn, 0);
        Pushes = (AirPush.TakesOff, _how.LeapPresses);
        return true;
    }

    /// <summary>It takes off because it wants to (<see cref="Goes"/>): from where it stands, or out of its run.</summary>
    /// <param name="pace">Metres a second it goes.</param>
    /// <param name="turn">The graph's number.</param>
    /// <returns>True: it is in the air from this step on. Null: the game can't say yet. False: not here, and the log says why.</returns>
    internal bool? TakesOff(in FlightTick tick, RideSnapshot ride, double pace, double turn = 0)
    {
        if (Up) return true;
        if (host.TakeOff(ride, _how, out var later) is { } why)
        {
            if (later) return null;
            if (why != _why) Say($"take-off refused: {why}");
            _why = why;
            return false;
        }
        if (pace < Reins.Trot * 0.75)
        {
            Begin(FlightPart.LiftsOff, tick, "by itself, from a stand");
            _show.Take(AirLook.TakeOff, turn, _looks.NoseUp);
            return true;
        }
        Begin(FlightPart.Flies, tick, "by itself, at a run");
        _wings.Take(_heading, pace, 0, _how.ClimbOut, _how.LeapMetres);
        _show.Take(host.PlainLooks ? AirLook.Flap : AirLook.LeapFly, turn, 0);
        Pushes = (AirPush.TakesOff, _how.LeapPresses);
        return true;
    }

    /// <summary>It is up there already, somebody else has flown it, and from this step on it goes by itself (<see cref="Goes"/>).</summary>
    /// <returns>As <see cref="TakesOff"/>.</returns>
    internal bool? TakesOver(in FlightTick tick, RideSnapshot ride, double heading, double speed)
    {
        if (Up) return true;
        if (host.TakeOff(ride, _how, out var later) is { } why)
        {
            if (later) return null;
            if (why != _why) Say($"it can't be taken over in the air: {why}");
            _why = why;
            return false;
        }
        Begin(FlightPart.Flies, tick, "from where it was left in the air");
        _heading = heading;
        _wings.Take(heading, speed, 0, 0);
        _show.Take(AirLook.Glide, 0, 0);
        return true;
    }

    private double _rise, _y = double.NaN;

    /// <summary>How fast the body goes up by itself: a take-off out of a leap goes on with it. Each step on the ground.</summary>
    internal void Feel(double y, double seconds)
    {
        _rise = double.IsNaN(_y) || seconds <= 1e-4 ? 0 : (y - _y) / seconds;
        _y = y;
    }

    /// <summary>Null: the game can't say yet.</summary>
    private bool? Asks(RideSnapshot ride)
    {
        _refused = true;
        // Too tired to gallop is not too tired to fly: only with next to nothing it stays down. It is a share,
        // so a rested one always can, however short its breath is on this server.
        if (Rules.Limits && Bar < _how.TakeOffFrom) return No("air/winded", $"no breath, bar {Bar * 100:0} %");
        if (host.TakeOff(ride, _how, out var later) is { } why)
        {
            if (!later || _held > WarHorse.Wings.HoldFor + Agrees) return No("horse/try-again", why);
            _refused = false;
            return null;
        }
        _refused = false;
        return true;

        bool No(string line, string why)
        {
            Say($"take-off refused: {why}");
            world.Tell(ride.Rider, StableReply.No(line).On(horse.Mount));
            return false;
        }
    }

    private void Begin(FlightPart part, in FlightTick tick, string how)
    {
        (OffOnShelf, OffAsOnGround) = (false, false);
        _heading = tick.Body.YawDegrees;
        (_waits, _leaps, _refused, LetsGo, RunsOut) = (false, false, false, false, 0);
        (_time, _sink, _says, _off, _water, _waterIn, _skims, _asks, _airborne, _lost, _untold) = (0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        (_wet, _swam, _over, _surface, _shallow, _wades, _drops, _dropped) = (false, false, 0, double.NaN, 0, false, false, 0);
        (_high, _settles, _carried, _clear, _hangs, _slips) = (false, false, double.PositiveInfinity, double.PositiveInfinity, 0, 0);
        _reins.Take(tick.Keys, tick.Dodge);
        _contact.Reset();
        _soar = default;
        _after = default;
        _was = null;
        (_show.Keeps, _gets, _rights, _hits, _touched, _askew, _offGround, _brushed) = ((1, 1), double.NaN, -1, 0, false, 0, 0, double.NegativeInfinity);
        // Whoever leaves the ground can use their wings, too tired to gallop or not: the wait for its breath ends here.
        Wind?.Fly(1e-3, default, Rules, 0);
        Tires(Math.Max(tick.Seconds, 1e-3), new AirEffort(Math.Min(_how.TakeOffTakes, Bar * Rules.Lasts / 2), 0, true));
        (Part, Pushes) = (part, default);
        Say($"takes off {how}, bar {Bar * 100:0} %");
    }

    // ---------------------------------------------------------------------------------------------------------- in the air

    /// <summary>One step in the air. False when it stands or runs on the ground again.</summary>
    internal bool Air(in FlightTick tick, RideSnapshot ride)
    {
        var dt = double.IsFinite(tick.Seconds) ? Math.Clamp(tick.Seconds, 0, 0.25) : 0;
        var now = host.Read(ride);
        var keys = Own?.Invoke(dt) ?? _reins.Read(tick.Keys, dt, tick.Dodge, host.RollKeys);
        if (keys.First is { } first) Say($"keys: {first}");
        (_time, _airborne, Crash, Splash, Touched, Pushes) = (_time + dt, _airborne + dt, 0, 0, false, default);
        // However it came there, from here on it swims.
        if (_airborne > Agrees && world.Swims(horse.Horse)) return Down(ride, "it swims", Math.Min(_wings.Level, Reins.Swim));
        if (_drops && now.Place is AirPlace.Falls or AirPlace.Air)
        {
            _dropped += dt;
            if (now.Place == AirPlace.Falls && _dropped > 3) return Down(ride, "it falls", 0);
            // It wasn't heard.
            if (now.Place == AirPlace.Air && _dropped > 0.5) (_drops, _dropped) = (false, 0);
        }
        var height = Over(now, tick.Body.Position, dt);
        var met = Feels(now, tick.Body.Position, dt);
        var handled = false;
        if (horse.Mount.Perches is not null && !Striking) CatchLip(ride, keys, now, met, dt, ref handled);
        if (!handled && horse.Mount.Strikes is not null) TryStrike(ride, keys, now, met, dt, ref handled);
        if (handled)
        {
            _soar = default;
            return Up;
        }
        keys = keys with { Lands = keys.Lands || _after.Lands, LetsGo = keys.LetsGo || _after.LetsGo };
        _after = default;
        Uprights(keys, dt);
        var before = Part;
        var goes = Part switch
        {
            FlightPart.LiftsOff => LiftsOff(ride, keys, now, dt),
            FlightPart.SetsDown => SetsDown(ride, keys, now, height, dt),
            FlightPart.TouchesDown => TouchesDown(ride, keys, now, met, height, dt),
            FlightPart.Crashes => Crashes(ride, now, met, dt),
            FlightPart.Dives => Dives(ride, now, met, height, dt),
            _ => Flies(ride, keys, now, met, height, dt, tick),
        };
        host.Stir(horse.Horse, new(dt, tick.Body, now.Height, Math.Max(_water, _shallow), _wings.Speed, _show.Look, _show.Since, horse.Mount.Air!.Marks));
        if (Part != before) _says = 0;
        else if ((_says += dt) >= 1)
        {
            _says = 0;
            Say($"{_wings.Speed:0.0} m/s, way {_wings.Path:0}°, {(height is { } h ? $"{h:0.0} m high" : "height unknown")}, bar {Bar * 100:0} %, look {_show.Look} (turn {_show.Turn:0.00}, climb {_show.Climb:0.00})" +
                (_off > 0 ? $", met something with up to {_off:0.0} m/s" : "") + (host.Seen(horse.Horse) is { } seen ? $"; {seen}" : ""));
            _off = 0;
        }
        return goes;
    }

    /// <summary>
    /// What it has met, as the game says it or as it is felt: who tells once tells always, and nothing is felt any more. The first moments of a flight are the
    /// engine's own take-off, which takes no orders yet.
    /// </summary>
    private AirMet? Feels(in AirNow now, WorldPosition at, double dt)
    {
        var ran = SaddleTick.Moved(dt);
        // The way it has come is that of a step or two ago. After short steps a long one would make a standstill of it, and a wall of the open sky: so the shortest of them counts.
        var least = Math.Min(ran, Math.Min(_moves.Last, _moves.Before));
        _moves = (ran, _moves.Last);
        Vector3? moved = _was is { } was && least > 1e-3 ? new Vector3((float)((at.X - was.X) / least), (float)((at.Y - was.Y) / least), (float)((at.Z - was.Z) / least)) : null;
        _was = at;
        // An order that wasn't taken is no wall.
        if (_untold > 0) _contact.Reset();
        AirMet? met;
        if (now.Met is { } told)
        {
            met = _tells && told.Step == _metIn ? null : told;
            (_tells, _metIn) = (true, told.Step);
        }
        // In the wind of a dragon's storm it comes somewhere else than its own speed says, and that is no wall: what stops it takes that speed from it too.
        else met = _tells ? null : _contact.Feel(now.Ordered, now.Velocity, world.Blown(horse.Horse, now.Velocity) == default ? moved : null);
        if (_airborne < 0.5 || now.Place is not (AirPlace.Air or AirPlace.Lands)) met = null;
        // The reading can be a step older than the touch.
        _high = now.Height is not { } far || far > _how.SeenWithin + 2 * ran * now.Ordered.Length();
        if (met is { } thing) met = Carries(thing, now.Height, at);
        (_clear, _carried) = (met is null ? _clear + dt : 0, met is { Ground: true, At: not null } ? 0 : _carried + dt);
        if (met is { Ground: true } bed && _shallow > 0) met = bed with { Hits = bed.Hits * (1 - _how.WaterSoftens * _shallow / Reins.FloatsFrom) };
        if (met is { } solid) _off = Math.Max(_off, solid.Hits);
        if (met is { Ground: true } ground)
        {
            // While it runs there the ground is felt with a light foot: not every reading counts for all of it.
            var runs = Part is FlightPart.TouchesDown or FlightPart.Crashes && _lies && _offGround <= dt;
            (_on, _offGround) = (runs ? Vector3.Normalize(Vector3.Lerp(_on, ground.Normal, 0.35f)) : ground.Normal, 0);
        }
        // Of all that a body meets in a step only the hardest is told: along a wall that isn't the ground it runs on.
        else if (_tells && now.Height < _how.Treads) _offGround = 0;
        else _offGround += dt;
        return met;
    }

    /// <summary>Whether that carries it. The land and buildings always do; of anything else the game has to say that it is under its feet.</summary>
    private AirMet Carries(in AirMet met, double? height, WorldPosition feet)
    {
        if (!_high || met.At is null && height is null) return met;
        var (over, beside) = met.At is { } at ? (at.Y - feet.Y, Math.Sqrt((at.X - feet.X) * (at.X - feet.X) + (at.Z - feet.Z) * (at.Z - feet.Z))) : (double.NaN, 0);
        var under = Math.Abs(over) < _how.UnderFeet && beside < _how.BesideFeet;
        var where = under ? "under its feet" : double.IsNaN(over) ? "nobody knows where" : $"{over:0.0} m over and {beside:0.0} m beside its feet";
        return met with { Carries = under, Named = $"{met.Named ?? "felt"}, {where}" };
    }

    /// <summary>For a rider who gets off it comes upright (<see cref="LetsGo"/> once it is).</summary>
    private void Uprights(in AirKeys keys, double dt)
    {
        var (nose, roll) = _show.Keeps;
        if (keys.LetsGo && double.IsNaN(_gets))
        {
            _gets = 0;
            Say("its rider lets go");
        }
        if (double.IsNaN(_gets)) return;
        // What it was told last counts by now.
        LetsGo = _gets > 0 && !_wings.Rolls && (_show.Leans < 2 || _gets > _how.LevelsIn + 0.3);
        _gets += dt;
        _show.Keeps = (Handling.Toward(nose, 0, dt / _how.LevelsIn), Handling.Toward(roll, 0, dt / _how.LevelsIn));
    }

    /// <summary>
    /// Metres from its way down to the ground, or to deep water on it, as this step's order begins to count: one step after the reading. Below zero it is under
    /// water. Only for a landing its rider has called for, for the water, which the game lets a body fly through, and for the log.
    /// </summary>
    private double? Over(in AirNow now, WorldPosition at, double dt)
    {
        var moves = now.Ordered.Y * SaddleTick.Moved(dt) - _show.Rise;
        if (now.Height is not { } height)
        {
            // Nobody sees the bed of a very deep lake. But whether there is water over its own feet can always be said.
            var over = host.WaterOver(at);
            (_waterIn, _surface, _shallow, _water, _over) = (0, double.NaN, 0, over > 0 ? Unfathomed : 0, -over);
            return over > 0 ? moves - over : null;
        }
        var bed = at.Y - height;
        if ((_waterIn -= dt) <= 0)
        {
            // A hand above the bed, or it might be asked for inside of it.
            var deep = height < 90 ? host.WaterOver(at with { Y = bed + 0.1 }) : 0;
            (_waterIn, _surface) = (0.1, deep > 0 ? bed + 0.1 + deep : double.NaN);
        }
        // The surface stays where it is, the bed is another one in each step: at a bank it comes up at once, and there is no water any more.
        var under = double.IsNaN(_surface) ? 0 : Math.Max(0, _surface - bed);
        _water = under >= Reins.FloatsFrom ? under : 0;
        _shallow = under - _water;
        _over = height - _water;
        return _over + moves;
    }

    private bool LiftsOff(RideSnapshot ride, in AirKeys keys, in AirNow now, double dt)
    {
        Tires(dt);
        var picture = _show.Move(dt, _looks.NoseUp);
        if (_looks.BodyUp(AirLook.TakeOff, _time) > _how.LeavesWith && _looks.BodyUp(AirLook.TakeOff, _time - dt) <= _how.LeavesWith) Pushes = (AirPush.TakesOff, 0);
        Order(ride, new Vector3(0, (float)_looks.BodyUp(AirLook.TakeOff, _time), 0), picture, dt, level: true);
        if (_time > _how.LeftBy && now.Place == AirPlace.Ground) return Down(ride, "it didn't leave the ground", 0);
        if (_time < _looks.Of(AirLook.TakeOff).GoOverAt) return true;
        _wings.Take(_heading, 0, _looks.BodyUp(AirLook.TakeOff, _time), _how.ClimbOut);
        To(FlightPart.Flies, "up");
        _show.Go(AirLook.Flap);
        return true;
    }

    /// <summary>What it can do something with of what is asked: no beat and no roll without the clips for them.</summary>
    private AirWish Hears(AirWish wish)
    {
        if (!_how.CanBeat) wish = wish with { Beats = false, Beating = false };
        return _how.CanRoll ? wish : wish with { Rolls = 0 };
    }

    private bool Flies(RideSnapshot ride, in AirKeys keys, in AirNow now, AirMet? met, double? height, double dt, in FlightTick tick)
    {
        var wish = Hears(keys.Wish);
        // A landing that was broken off, and the game hasn't taken it yet.
        if (now.Place == AirPlace.Lands) host.KeepFlying(ride);
        if (_airborne > Agrees && Gone(now, dt, out var why)) return Down(ride, why, _wings.Level);
        Calls(ride, keys, height);
        _skims = Math.Max(0, _skims - dt);
        var lands = Part == FlightPart.ComesDown;
        // Whoever gets off needs it upright; and out of the hover or the brake its nose is too high for a roll.
        var no = wish.Rolls == 0 ? null : !double.IsNaN(_gets) ? "its rider gets off" : _show.Look is AirLook.Hover or AirLook.HoverOff or AirLook.ReinIn or AirLook.Brake ? $"look {_show.Look}" : null;
        if (no is not null) wish = wish with { Rolls = 0 };
        (_wings.Toll, _wings.StrokeIn) = (Toll, _show.StrokeIn);
        var effort = _wings.Step(new AirStep(dt, wish, Breath, lands, Bar));
        Tires(dt, effort);
        if (_wings.Beat) Pushes = (AirPush.Beats, _how.PressesFrom);
        else if (_wings.BoostBegan) Pushes = (AirPush.Boosts, Math.Max(0, _wings.StrokeIn - _how.StrokeHalf));
        if (_wings.RollBegan) Say($"barrel roll to the {(_wings.RollSide < 0 ? "left" : "right")}, {_wings.Speed:0.0} m/s, {(height is { } up ? $"{up:0.0} m high" : "height unknown")}, bar {Bar * 100:0} %");
        else if ((no ?? _wings.NoRoll) is { } refused) Say($"no barrel roll: {refused}");
        Sinks(lands, height, dt);
        var rises = 0.0;
        if (_water > 0 && height is { } over)
        {
            _wet &= _over < 0.1;
            if (_wet && !lands ? _airborne > _how.SurfacesIn : GoesIn(wish, over, lands))
                return Plunges(ride, now, met, height, _wet ? 0 : Math.Max(0, _sink - _wings.Up), dt);
            // A low pass: the water bears its hooves up again.
            if (!_wet) rises = Math.Clamp(-_how.BearsUp * over, 0, _how.BearsUpMost);
        }
        else if (height is not null || _airborne > Agrees) _wet = false;
        if (met is { } solid)
        {
            // The bank in front of it: it is only held there while it rises, and goes on over the edge the way it came.
            var bank = _swam && _airborne < _how.SurfacesIn && Math.Abs(solid.Normal.Y) < 0.5f;
            if (!_wet && !bank && Crashed(solid)) return Crashes(ride, now, met, dt);
            if (bank) _wings.Presses(_how.BankPresses);
            else Along(solid.Normal);
            if (!_wet && !bank && solid.Ground && StaysDown(wish, solid, lands, height)) return TouchesDown(ride, keys, now, met, height, dt);
        }
        var slips = Slips(ride, met, _was ?? default, now.Ordered.Y * SaddleTick.Moved(dt), lands, dt);
        lands = Part == FlightPart.ComesDown;
        Faces(dt);
        _show.Dips = _looks.Has(AirLook.Brake) && _water > 0 && !_wet && height is { } left && left < (_sink - _wings.Up) * _looks.Of(AirLook.Brake).BlendIn;
        var velocity = slips ?? _wings.Velocity + new Vector3(0, (float)(rises - _sink), 0);
        if (slips is null && horse.Mount.Air!.SoarsInAir) Soar(tick, lands, ref velocity);
        else _soar = default;
        if (Lesson is not null && !lands && slips is null && met is null) velocity = Lesson.Velocity(velocity, _soar.Rise, dt);
        _show.Carried = _soar.Caught;
        Order(ride, velocity, Circles(dt) ?? _show.Fly(dt, _wings, wish, _sink, host.PlainLooks, _soar.Rise), dt);
        return !lands || slips is not null || Sets(ride, now, height);
    }

    // --------------------------------------------------------------------------------------------- it meets ground, a wall, a roof

    /// <summary>Its way goes along what it has met from now on, and its body turns to that in a moment.</summary>
    private void Along(Vector3 normal)
    {
        var before = _wings.Heading;
        _wings.Meets(normal);
        _askew = Handling.Off(_askew + before - _wings.Heading, 0);
    }

    /// <summary>
    /// Something holds it by its body and doesn't carry it, as a treetop does: it would hang there for as long as its wings have no breath. It slides off to the side,
    /// away from what holds it, and where that leads nowhere it beats itself free. The answer is its velocity as long as it does.
    /// </summary>
    private Vector3? Slips(RideSnapshot ride, AirMet? met, WorldPosition at, double sinks, bool lands, double dt)
    {
        // Out of the water a bank holds it for a moment, and there it wants to be.
        if (!_high || _carried < 0.1 || _clear > (_slips > 0 ? 0.1 : 0.25) || _wet || _swam && _airborne < _how.SurfacesIn)
        {
            // Off it: it flies on the way it slid.
            if (_slips > 0 && _clear > 0.1) TakesOver(_slipsTo, _how.SlipsWith, -_how.SlipsDown, 0);
            _hangs = _slips = 0;
            return null;
        }
        if (_slips <= 0)
        {
            var gone = new Vector3((float)(at.X - _hungAt.X), (float)(at.Y - _hungAt.Y), (float)(at.Z - _hungAt.Z));
            if (_hangs <= 0 || gone.Length() > _how.HangsWithin || !lands && (_wings.Powers || _wings.Hovers)) (_hangs, _told, _hungAt, gone) = (0, 0, at, default);
            (_hangs, _told) = (_hangs + dt, _told + sinks);
            if (_hangs < _how.HangsFor || met is not { } holds) return null;
            // A wall lets it down, and nobody is held up by a roof. Only what bears it from below, or takes what it was told to sink, holds it.
            if (holds.Normal.Y < -0.2f || holds.Normal.Y <= 0.2f && !(_told < -0.05 && gone.Y > 0.5 * _told)) return null;
            _slipsTo = Vector3.Zero;
            Say($"slides off {holds.What}: that holds it and doesn't carry it");
        }
        if (met is { } touched) _slipsTo = Past(touched.Normal, _slipsTo);
        if ((_slips += dt) <= _how.SlipsFor) return _slipsTo * (float)_how.SlipsWith - new Vector3(0, (float)_how.SlipsDown, 0);
        Say("it doesn't come off to the side, and beats itself free");
        (_hangs, _slips, _skims) = (0, 0, WarHorse.Wings.TouchDownAgain);
        TakesOver(_slipsTo, 0, _how.FreesUp, _how.FreesFor);
        _show.Go(AirLook.Flap);
        if (!lands) return null;
        Refuses(ride, "air/not-here", "nothing there carries it");
        FliesOn(ride, "no place to stand");
        return null;
    }

    /// <summary>A level way past what has this normal, as near as it can be to the one it is on; from a stand straight away from it.</summary>
    private Vector3 Past(Vector3 normal, Vector3 way)
    {
        var (sin, cos) = Math.SinCos(Flying.Radians(_heading));
        var (ahead, off) = (new Vector3((float)sin, 0, (float)cos), normal with { Y = 0 });
        if (off.Length() < 0.1f) return way == Vector3.Zero ? ahead : way;
        off = Vector3.Normalize(off);
        if (way == Vector3.Zero) return off;
        way -= Math.Min(0, Vector3.Dot(way, off)) * off;
        // Straight between two of them: out to the side, the one it looks to.
        if (way.Length() < 0.3f) way = new Vector3(off.Z, 0, -off.X) * (Vector3.Dot(ahead, new Vector3(off.Z, 0, -off.X)) < 0 ? -1 : 1);
        return Vector3.Normalize(way);
    }

    /// <summary>It flies on along this level way, and its body turns to it in a moment.</summary>
    private void TakesOver(Vector3 way, double speed, double up, double climbsOut)
    {
        var before = _wings.Heading;
        _wings.Take(Math.Atan2(way.X, way.Z) * 180 / Math.PI, speed, up, climbsOut);
        _askew = Handling.Off(_askew + before - _wings.Heading, 0);
    }

    /// <summary>Where it looks: along its way, but for a moment after something turned that.</summary>
    private void Faces(double dt)
    {
        _askew *= Math.Exp(-dt / _how.TurnsAlong);
        if (Math.Abs(_askew) < 0.05) _askew = 0;
        _heading = Handling.Off(_wings.Heading + _askew, 0);
    }

    /// <summary>Whether that was too hard to go on from.</summary>
    private bool Crashed(in AirMet met)
    {
        if (met.Alive || met.Hits <= (met.Flat ? _how.CrashFrom : _how.CrashIntoRock))
        {
            if (_airborne - _brushed > 1) Say($"brushes {met.What}, {met.Hits:0.0} m/s straight into it, {_wings.Speed:0.0} m/s on a way of {_wings.Path:0} degrees");
            _brushed = _airborne;
            return false;
        }
        (_hits, _lies, _on) = (met.Hits, met.Ground, met.Normal);
        To(FlightPart.Crashes, $"crashes into {met.What}, {met.Hits:0.0} m/s straight into it on a way of {_wings.Path:0} degrees");
        _wings.Crashes(met.Normal);
        if (met.Ground) Lies(_wings.Speed, met.Hits);
        else
        {
            // Out of anything it shows, also with its wings closed: a wall is never overlooked.
            var hit = AirLooks.Hit(_show.Look);
            if (_looks.Has(hit)) _show.Go(hit);
            else _show.Go(AirLook.Brake, 0.2);
            _show.Upright(_how.UprightInTheAir);
        }
        return true;
    }

    /// <summary>It has come down on the ground with these metres per second, along it and into it: it skids on as its clip does, or stays where it is.</summary>
    private void Lies(double along, double down)
    {
        (_lies, _along, _crash) = (true, along, _looks.CrashOf(along, down));
        if (_looks.Has(_crash)) _show.Go(_crash, _looks.Of(_crash).BlendIn);
        else _show.Go(AirLook.TouchDownRun, 0.2);
        _show.Upright(_looks.CrashHits);
    }

    /// <summary>It touches the ground: does it stay there? When its rider presses it down, and when it is slow and nothing is asked of its wings. Else its hooves only brush over it.</summary>
    private bool StaysDown(in AirWish wish, in AirMet ground, bool lands, double? height)
    {
        // For a landing on the spot there is a clip, unless nobody knows how far down it is, or it stands on something the game doesn't see.
        if (_wings.Rolls || _skims > 0 || _airborne < _how.TouchesAfter || lands && (height is not null && !_high || _wings.Speed > _how.SpotSpeed)) return false;
        if (!lands && !Slows(wish) && _wings.Wants >= Math.Min(ground.Slope(_wings.Heading), 0) - _how.GrazeWithin) return false;
        To(FlightPart.TouchesDown, $"touches down, {ground.Hits:0.0} m/s straight into {ground.What}");
        _show.Go(AirLook.TouchDownRun);
        _touched = false;
        return true;
    }

    /// <summary>It is slow, and nothing is asked of its wings.</summary>
    private bool Slows(in AirWish wish) =>
        _wings.Speed <= _how.TouchDownFrom && !wish.Surges && !wish.Hovers && wish is { Beats: false, Beating: false } && _wings.Lift < 0.5;

    /// <summary>A velocity that keeps it on what it stands on: as fast as this one, along it, and held there.</summary>
    private Vector3 OnGround(Vector3 way)
    {
        var along = way - Vector3.Dot(way, _on) * _on;
        var (fast, left) = (way.Length(), along.Length());
        return (left > 0.1f ? along * (fast / left) : Vector3.Zero) - _on * (float)WarHorse.Wings.Press;
    }

    /// <summary>Down on the spot: faster from high up, and only once it nearly stands.</summary>
    private void Sinks(bool lands, double? height, double dt)
    {
        var slow = Math.Clamp(1 - (_wings.Speed - 1) / _how.SettleFrom, 0, 1);
        var to = lands ? (height is { } high ? WarHorse.Wings.At(_how.ComesDown, high) : _how.ComesDownUnseen) * slow : 0;
        // Not into the ground, however old the reading is.
        if (lands && _water <= 0 && height is { } low) to = Math.Min(to, Math.Max(_how.SinksAtLeast, (low - _how.SinksAtLeastFrom) / 0.35));
        _sink += (to - _sink) * (1 - Math.Exp(-dt / _how.SinkEase));
        if (_sink < 0.01 && to == 0) _sink = 0;
    }

    /// <summary>The rider's tap on Sneak and on Jump, for a landing on the spot.</summary>
    private void Calls(RideSnapshot ride, in AirKeys keys, double? height)
    {
        if (Part == FlightPart.ComesDown)
        {
            if (keys.Wish.Beats) FliesOn(ride, "its rider flies on");
            else if (keys.Lands && _time > 0.5) FliesOn(ride, "its rider doesn't want to land any more");
            return;
        }
        if (keys.Lands) Land(height);
    }

    /// <summary>The rider wants down here. False: it can't, and they are told why.</summary>
    internal bool Land(RideSnapshot ride)
    {
        if (Part is FlightPart.ComesDown or FlightPart.SetsDown or FlightPart.TouchesDown or FlightPart.Dives or FlightPart.Ground) return true;
        if (Striking)
        {
            _after.Lands = true;
            return true;
        }
        var now = host.Read(ride);
        return Part == FlightPart.Flies && Land(now.Height - _water);
    }

    private bool Land(double? height)
    {
        if (!_how.CanHover)
        {
            Say("it can't come down on the spot: it has to touch down");
            return false;
        }
        // From any height, and where nobody knows it: then it comes down until it touches. In deep water it swims.
        To(FlightPart.ComesDown, height is { } high ? $"lands from {high:0.0} m" : "lands, and the ground isn't known");
        return true;
    }

    private void Refuses(RideSnapshot ride, string line, string why)
    {
        Say($"landing refused: {why}");
        // Nobody asked it to.
        if (Own is null) world.Tell(ride.Rider, StableReply.No(line).On(horse.Mount));
    }

    /// <summary>Low enough and standing still: the clip that sets it on its feet begins, if there is a place for them.</summary>
    private bool Sets(RideSnapshot ride, in AirNow now, double? height)
    {
        // Deep water takes it as it is.
        if (height is not { } high || _water > 0) return true;
        // One that flies itself knows where it will stand: what lies under it on the way there says nothing.
        if (high < _how.JudgedFrom && (Own is null || _wings.Speed <= _how.SpotSpeed) && now.Land is LandNo.Uneven or LandNo.Blocked)
        {
            // It may only be where it was a moment ago.
            if ((_asks += 1) > 12)
            {
                Refuses(ride, now.Land == LandNo.Blocked ? "air/no-room" : "air/not-here", now.LandWhy ?? now.Land.ToString());
                FliesOn(ride, "no place to stand");
                return true;
            }
        }
        else _asks = 0;
        if (high > _looks.LandingUpTo || _wings.Speed > _how.SetsBelow) return true;
        _wings.Stand();
        To(FlightPart.SetsDown, $"sets down from {high:0.00} m");
        _show.Go(AirLook.Landing);
        return true;
    }

    private bool SetsDown(RideSnapshot ride, in AirKeys keys, in AirNow now, double? height, double dt)
    {
        Tires(dt);
        var picture = _show.Move(dt);
        if (keys.Wish.Beats && _time < _how.BreaksOffFor)
        {
            _wings.Take(_heading, 0, _how.BreaksOffUp, _how.BreaksOffClimbs);
            _show.Go(AirLook.Flap);
            FliesOn(ride, "its rider flies on");
            Order(ride, new Vector3(0, (float)_how.BreaksOffUp, 0), picture, dt);
            return true;
        }
        // Where its feet should be by now, and a pull towards it: the clip counts on their height.
        var up = _looks.BodyUp(AirLook.Landing, _time);
        if (_time >= _how.FeetAt && _time - dt < _how.FeetAt) Pushes = (AirPush.Lands, 0);
        if (_time < _how.FeetAt) up += height is { } high ? Math.Clamp((ClipLeft(_time) - high) * _how.Corrects, _how.CorrectsWithin.Down, _how.CorrectsWithin.Up) : 0;
        else up = now.Place == AirPlace.Ground ? 0 : -_how.LastSink;
        if (now.Place == AirPlace.Ground && _time > 0.3)
        {
            if (_time < _looks.Of(AirLook.Landing).GoOverAt)
            {
                host.Stands(horse.Horse, world);
                Picture = picture;
                host.Show(horse.Horse, picture);
                return true;
            }
            return Down(ride, "landed", 0);
        }
        Order(ride, new Vector3(0, (float)up, 0), picture, dt);
        if (_time >= _how.FeetAt - 0.15 && now.Place != AirPlace.Lands && (_asks == 0 || _time - _asks > 0.5))
        {
            var no = host.TouchDown(ride, out var kind);
            // In a ford the game knows no landing: it stands in it, and has only to stop flying.
            if (no is not null && kind == LandNo.Water && Drops(ride)) no = null;
            if (no is null) _asks = _time;
            if (kind != LandNo.Later || no is null)
            {
                if (no is not null && no != _why) Say($"it can't set down yet: {no}");
                _why = no;
            }
        }
        if (_time < SetsDownFor) return true;
        Refuses(ride, "air/not-here", _why ?? "it never stood");
        _wings.Take(_heading, 0, _how.GivesUpUp, _how.GivesUpClimbs);
        _show.Go(AirLook.Flap);
        FliesOn(ride, "it couldn't set down");
        return true;
    }

    /// <summary>Metres it still has to go down in the clip.</summary>
    internal double ClipLeft(double time)
    {
        var left = 0.0;
        for (var t = time; t < _how.FeetAt; t += 0.02) left -= _looks.BodyUp(AirLook.Landing, t) * Math.Min(0.02, _how.FeetAt - t);
        return Math.Max(0, left);
    }

    /// <summary>Its hooves are on the ground. It is still flown until it is no faster than a gallop; then the ground has it.</summary>
    private bool TouchesDown(RideSnapshot ride, in AirKeys keys, in AirNow now, AirMet? met, double? height, double dt)
    {
        (Touched, _touched) = (!_touched, true);
        if (Touched) Pushes = (AirPush.Lands, 0);
        if (now.Place == AirPlace.Ground)
        {
            Tires(dt);
            // To the end of the stride it is in: that is where a gait takes over.
            RunsOut = _settles ? 0 : _how.Stride - Math.Max(0, _time - 0.1) % _how.Stride;
            return Down(ride, "touched down", _wings.Level);
        }
        // From the bank into the lake.
        if (_water > 0 && height is < 0) return Plunges(ride, now, met, height, 0, dt);
        if (keys.Wish.Beats)
        {
            FliesOn(ride, "its rider flies on");
            var wish = Hears(keys.Wish);
            (_wings.Toll, _wings.StrokeIn) = (Toll, _show.StrokeIn);
            var effort = _wings.Step(new AirStep(dt, wish, Breath, Bar: Bar));
            Tires(dt, effort);
            Order(ride, _wings.Velocity, _show.Fly(dt, _wings, wish, 0, host.PlainLooks), dt);
            return true;
        }
        if (met is { Ground: false } wall)
        {
            if (Crashed(wall)) return Crashes(ride, now, met, dt);
            Along(wall.Normal);
        }
        Tires(dt);
        var most = _settles ? 0 : _wades ? Reins.Trot : _wings.RunsOffTo;
        _wings.Runs(dt, keys.Wish, most);
        Faces(dt);
        Order(ride, OnGround(_wings.Velocity), _show.Move(dt), dt);
        if (_offGround > Math.Max(0.4, 5 * dt) && (now.Place != AirPlace.Lands || _time - _asks > 0.4))
        {
            FliesOn(ride, "the ground falls away under it");
            return true;
        }
        string? no = null;
        if (_asks > 0 && _time - _asks > 0.5 && now.Place == AirPlace.Air || _time > SetsDownFor) no = now.LandWhy ?? "it flew on";
        // On a bough the last step must have carried it too: past its edge it would only fall.
        else if (_asks == 0 && _wings.Level <= most + 0.01 && (!_settles || _carried < 0.05))
        {
            var kind = LandNo.Later;
            no = _wades || _settles ? Drops(ride) ? null : "Pending" : host.TouchDown(ride, out kind);
            if (no is null) _asks = Math.Max(_time, 1e-3);
            // In a ford the game knows no landing at a run: it runs on until it is as slow as it wades, and stops flying there.
            else if (kind is LandNo.Later or LandNo.Water) (_wades, no) = (_wades || kind == LandNo.Water, null);
        }
        // On a treetop it knows none either, and there it stands as well, as long as it is under its feet.
        if (no is not null && !_settles && _high && _carried < 0.2) (_settles, _asks, no) = (true, 0, null);
        if (no is null) return true;
        _skims = WarHorse.Wings.TouchDownAgain;
        FliesOn(ride, $"no ground to run on ({no})");
        return true;
    }

    /// <summary>It doesn't hear its rider until it has its legs or its wings again: on the ground it slides out and gets up, off a wall it falls back.</summary>
    private bool Crashes(RideSnapshot ride, in AirNow now, AirMet? met, double dt)
    {
        Tires(dt);
        (Crash, _hits) = (_hits, 0);
        if (!_lies && (met is { Ground: true } || now.Place == AirPlace.Ground))
        {
            Lies(0, _how.FallsOff(_time));
            (_time, _asks, _why) = (0, 0, null);
        }
        var picture = _show.Move(dt);
        if (!_lies)
        {
            var back = _on * (float)(_how.FallsBack * Math.Exp(-_time / _how.FallsBackFor));
            Order(ride, back with { Y = Math.Min(0, back.Y) - (float)_how.FallsOff(_time) }, picture, dt);
            if (_time < _how.CaughtSeconds) return true;
            _wings.Take(_heading, _how.CaughtSpeed, 0, 0);
            _show.Go(AirLook.Flap);
            FliesOn(ride, "it has its wings again");
            return true;
        }
        // Until its own clips are there: the hardest landing is the horse's out of a jump.
        if (!_looks.Has(_crash)) picture = picture with { State = HorseClips.IdOf(Legs.Land) };
        if (now.Place == AirPlace.Ground)
        {
            if (_time >= _looks.CrashStands) return Down(ride, "it has its legs under it again", 0);
            host.Stands(horse.Horse, world);
            Picture = picture;
            host.Show(horse.Horse, picture);
            return true;
        }
        _wings.Slides(dt, dt > 1e-6 ? (_looks.Slid(_crash, _along, _time + dt) - _looks.Slid(_crash, _along, _time)) / dt : 0);
        Order(ride, OnGround(_wings.Velocity), picture, dt);
        // It lies where it is, on a steep hillside too: nothing there has to be fit for a landing.
        if (_time > (_crash == AirLook.Crash ? _looks.SlideSeconds : _looks.CrashHits) && Drops(ride) || _time < 3) return true;
        // Where the game doesn't take it, it beats itself free.
        _wings.Take(_heading, 0, _how.FreesUp, _how.FreesFor);
        _show.Go(AirLook.Flap);
        _skims = WarHorse.Wings.TouchDownAgain;
        FliesOn(ride, "the game doesn't take it where it crashed");
        return true;
    }

    // ---------------------------------------------------------------------------------------------------------- into the water

    /// <summary>
    /// Deep water is under it. Does it go in? Where its rider looks down into it, where it comes down anyway, and when more than its hooves are wet: under water it
    /// never flies on. Else that was only a low pass.
    /// </summary>
    private bool GoesIn(in AirWish wish, double over, bool lands)
    {
        if (over < -_how.HoovesIn) return true;
        return over <= 0 && !_wings.Rolls && (lands || Slows(wish) || _wings.Asked(wish.Pitch) < -_how.GrazeWithin);
    }

    /// <param name="hits">Metres per second straight into it.</param>
    private bool Plunges(RideSnapshot ride, in AirNow now, AirMet? met, double? height, double hits, double dt)
    {
        To(FlightPart.Dives, _wet ? "doesn't get out of the water" : $"goes into the water, {hits:0.0} m/s straight into it");
        (Splash, _hits) = (hits, hits);
        _wings.Plunges(hits);
        _show.Upright(_how.UprightInTheAir);
        return Dives(ride, now, met, height, dt);
    }

    /// <summary>It goes under, the deeper the harder it came, and the water takes its speed. As soon as it is slow enough it stops flying there, and swims.</summary>
    private bool Dives(RideSnapshot ride, in AirNow now, AirMet? met, double? height, double dt)
    {
        Tires(dt);
        if (now.Place == AirPlace.Ground) return Down(ride, "it swims", Math.Min(_wings.Level, Reins.Swim));
        if (met is { Ground: false } wall) Along(wall.Normal);
        _wings.Ploughs(dt);
        Faces(dt);
        // A take-off that was broken off while it still was in the water: its first beat runs out there, or until it swims.
        if (!(_wet && _show.Look == AirLook.WaterOff && _show.Since < _looks.Of(AirLook.WaterOff).GoOverAt))
        {
            if (_looks.Has(AirLook.WaterIn) && !host.PlainLooks) _show.Go(AirLook.WaterIn, _looks.Of(AirLook.WaterIn).BlendIn);
            else _show.Go(AirLook.Brake, 0.2);
        }
        // Nobody can say how deep it is: then it is as deep as it has to be.
        var under = height is { } over ? -over : Reins.FloatsFrom;
        var to = Reins.FloatsFrom + Math.Clamp((_hits - _how.PlungesOver) * _how.Plunges, 0, _how.PlungesMost);
        to = Math.Min(to, Math.Max(_water, Reins.FloatsFrom) - 0.1);
        var from = Math.Max(_hits, _how.SinksFrom);
        var down = from + (_how.SinksIn - from) * Math.Clamp(under / to, 0, 1);
        // Not past it, however long a step is.
        if (dt > 1e-6) down = Math.Clamp((to - under) / dt, 0, down);
        Order(ride, _wings.Velocity - new Vector3(0, (float)down, 0), _show.Move(dt), dt);
        // On a shore that rises under it there is no water left to swim in.
        if (_water <= 0 || under > to - 0.1 && _wings.Level < Reins.Swim + 0.5 || _time > _how.DivesFor) Drops(ride);
        return true;
    }

    // -------------------------------------------------------------------------------------------------------------- the ends

    /// <summary>It stops flying where it is, and what becomes of it is the game's. False: it has to be told again.</summary>
    private bool Drops(RideSnapshot ride) => _drops = _drops || host.Drop(ride);

    /// <summary>The game has it on the ground, or nobody flies it any more.</summary>
    private bool Gone(in AirNow now, double dt, out string why)
    {
        why = now.Place switch
        {
            AirPlace.Ground => "it stands on the ground",
            AirPlace.Falls => "it falls",
            AirPlace.Lost => "nobody can steer it any more",
            _ => "",
        };
        _lost = why.Length > 0 ? _lost + dt : 0;
        return _lost > (now.Place == AirPlace.Ground ? 0.1 : 3);
    }

    private void FliesOn(RideSnapshot ride, string why)
    {
        if (host.Read(ride).Place == AirPlace.Lands) host.KeepFlying(ride);
        To(FlightPart.Flies, $"flies on: {why}");
    }

    private void To(FlightPart part, string line)
    {
        (Part, _time, _why, _asks, _wades, _settles, _drops, _dropped) = (part, 0, null, 0, false, false, false, 0);
        Say($"{line} ({part}, {_wings.Speed:0.0} m/s)");
    }

    private bool Down(RideSnapshot ride, string how, double speed)
    {
        _perch = null;
        (LandedAt, _y, _rise) = (speed, double.NaN, 0);
        TellsLead(ride, steered: false);
        host.Landed(ride);
        Say($"on the ground after {_airborne:0.0} s: {how}, {speed:0.0} m/s, bar {Bar * 100:0} %");
        Part = FlightPart.Ground;
        _strike = null;
        return false;
    }

    /// <summary>
    /// Somebody else ends the ride up here, and the rider may be on their head. The game keeps the body for two steps more at least: in the first it is told to stand
    /// up, without a way in, and with the second they are let go. False: they can be let go now.
    /// </summary>
    internal bool Rights(RideSnapshot ride)
    {
        if (!Up || OffOnShelf || _rights >= 2 || _rights < 0 && _show.Leans < TooFar) return false;
        if (_rights < 0) Say($"its ride is ended from outside while it leans {_show.Leans:0} degrees: it stands up first");
        _rights = Math.Max(0, _rights);
        return Stands(ride);                                                   // an order that isn't taken is nothing to wait for
    }

    /// <summary>So many degrees of nose and roll together are no way to get off.</summary>
    private const double TooFar = 15;

    /// <summary>Its feet stay on their way: round about its middle in one step would throw it.</summary>
    private bool Stands(RideSnapshot ride)
    {
        var heading = (float)Flying.Radians(_heading);
        return host.Fly(ride, new AirOrder(_wings.Velocity, new Vector3(MathF.Sin(heading), 0, MathF.Cos(heading)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading)));
    }

    /// <summary>A step of the server begins.</summary>
    internal void Counts()
    {
        if (_rights >= 0) _rights++;
    }

    /// <summary>It was told to stand up for the end of its ride.</summary>
    internal bool StandsUp => _rights >= 0;

    /// <summary>The seat never let go: it is flown on.</summary>
    internal void FliesOn()
    {
        _rights = -1;
        if (OffOnShelf) BackInSeat();
    }

    /// <summary>The ride is over.</summary>
    internal void Ends(string why)
    {
        Say(Up ? $"the ride ends in the air after {_airborne:0.0} s: {why}" : $"the ride ends on the ground: {why}");
        Part = FlightPart.Ground;
    }

    /// <summary>Switches that on or off, in the air too: Kiln eases it. Null: done. Else why this game can't.</summary>
    internal string? Lead(RideSnapshot ride, bool on)
    {
        if (host.Lead(ride, AirLead.Off) is { } why)
        {
            Say($"it can't lean ahead on its rider's screen: {why}");
            return why;
        }
        (Leads, _lead) = (on, AirLead.Off);
        Say($"it leans {(on ? "ahead on its rider's screen" : "as the server says")}");
        return null;
    }

    /// <summary>Tells it when it changes, and only then. What its rider doesn't steer isn't led.</summary>
    private void TellsLead(RideSnapshot ride, bool steered)
    {
        var lead = Leads && steered && !Catching && !_wings.Rolls && !_drops && _slips <= 0 && double.IsNaN(_gets) ? AirLead.Of(_looks, _show.Look) : AirLead.Off;
        if (lead == _lead) return;
        _lead = lead;
        if (host.Lead(ride, lead) is { } why) Say($"its lean on its rider's screen wasn't taken: {why}");
    }

    private void Order(RideSnapshot ride, Vector3 velocity, in AirPicture picture, double dt, bool level = false)
    {
        Picture = picture;
        host.Show(horse.Horse, picture);
        TellsLead(ride, Part is FlightPart.Flies or FlightPart.ComesDown);
        // Nobody listens any more.
        if (_drops) return;
        var heading = (float)Flying.Radians(_heading);
        var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading);
        var look = new Vector3(MathF.Sin(heading), 0, MathF.Cos(heading));
        var attitude = Quaternion.Normalize(yaw * picture.Lean);
        var told = host.Fly(ride, new AirOrder(velocity + Vector3.Transform(picture.Aside, yaw), look, level ? null : attitude));
        // One step without an answer is nothing.
        var before = _untold;
        _untold = told ? 0 : before + dt;
        if (_untold > 0.25 && before <= 0.25) Say("the game takes no orders");
    }

    private void Say(string line) => world.Info($"Pegasus {horse.Horse}: {line}.");
}
