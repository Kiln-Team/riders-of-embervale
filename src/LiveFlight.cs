// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The running game as a flight sees it: Kiln's calls for flying on a creature, which it has from 0.2.0-dev.33.28 on. Nobody else in the mod names one of
/// them, and this class is only made where Kiln says that players can fly: on an older one it is never looked at, and the pegasus stays on the ground.
/// </summary>
internal sealed partial class LiveFlight(HorseShow show, HorseTurns turns, Logger log) : IFlightHost, IDiveHost
{
    private const string Ridden = "creature_control.flight.ridden", Landing = "creature_control.flight.landing";
    private static bool _saidNo;
    private const string Shaped = "creature_control.flight.body";
    private static bool _saidShape;
    private readonly LiveDust _dust = new(log);
    private string? _why;
    private int _waits;

    /// <summary>Whether players can fly here; the log says once why not.</summary>
    internal static bool Can(Logger log)
    {
        var no = !Capabilities.Is(Ridden) ? Ridden : !Capabilities.Is(Landing) ? Landing : null;
        if (no is null) return true;
        if (!_saidNo) log.Info($"A pegasus stays on the ground here, like any horse: {Capabilities.Why(no) ?? "this Kiln can't let players fly"}.");
        _saidNo = true;
        return false;
    }

    public bool PlainLooks => Settings.Rules.PlainFlight;
    public RollKey RollKeys => AirReins.KeysFor(Settings.Rules.BarrelRoll);

    private static ControlLeaseSnapshot? Lease(RideSnapshot ride)
    {
        // The ride's own snapshot is a step old at most; its lease stays the same from boarding on.
        if (!CreatureControl.Available) return null;
        return CreatureControl.Inspect(ride.Lease) is { CanDrive: true } lease ? lease : null;
    }

    public AirNow Read(RideSnapshot ride) => Of(RideSeats.ReadFlight(ride.Id));

    internal static AirNow Of(in FlightReading now)
    {
        var place = now.Step == 0 ? AirPlace.Unknown : now.Phase switch
        {
            FlightPhase.Grounded or FlightPhase.TimedOut => AirPlace.Ground,
            FlightPhase.TakingOff => AirPlace.TakesOff,
            FlightPhase.Airborne or FlightPhase.Suspended => AirPlace.Air,
            FlightPhase.Landing => AirPlace.Lands,
            FlightPhase.Falling => AirPlace.Falls,
            _ => AirPlace.Lost,
        };
        return new(place, now.Ground == FlightGround.Ground ? now.Height : null, now.Velocity, now.CommandedVelocity, Of(now.Landing.Refusal), now.Landing.Reason,
            now.TakeOff == FlightResult.Accepted ? null : now.TakeOff?.ToString() ?? "nothing read yet",
            now.Contact is { } hit ? new AirMet(hit.Normal, hit.ImpactSpeed, hit.Kind is FlightContactKind.Creature or FlightContactKind.Player, hit.Kind.ToString(), hit.Step, hit.Position) : null);
    }

    internal static LandNo Of(LandingRefusal no) => no switch
    {
        LandingRefusal.None => LandNo.None,
        LandingRefusal.Pending or LandingRefusal.NotLoaded => LandNo.Later,
        LandingRefusal.Water => LandNo.Water,
        LandingRefusal.Uneven => LandNo.Uneven,
        LandingRefusal.Blocked => LandNo.Blocked,
        LandingRefusal.NoGround or LandingRefusal.TooFar => LandNo.NoGround,
        _ => LandNo.Other,
    };

    public string? TakeOff(RideSnapshot ride, Wings how, out bool later)
    {
        later = false;
        try
        {
            return Goes(ride, Shape(how), out later);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return e.Message; }
    }

    /// <summary>A flight in the shape of this animal.</summary>
    internal FlightTakeOff Shape(Wings how)
    {
        var flight = new FlightTakeOff { Mode = FlightMode.Hover, Style = TakeOffStyle.Running };
        // What it collides with in the air, the animal's own: from its belly to over its rider's head, and it turns with them. (No field: this class is looked at on every Kiln.)
        if (Capabilities.Is(Shaped)) flight = flight with { Body = new FlightBody(how.BodyLow, how.BodyHigh, how.BodyRadius) };
        else if (!_saidShape) log.Info($"A pegasus has the shape it has on foot in the air too: {Capabilities.Why(Shaped) ?? "this Kiln can't give it another"}.");
        _saidShape = true;
        return flight;
    }

    /// <summary>The same from where it swims, with the shape it has on foot.</summary>
    public string? TakeOff(RideSnapshot ride, out bool later)
    {
        later = false;
        try { return Goes(ride, new FlightTakeOff { Mode = FlightMode.Hover, Style = TakeOffStyle.Running }, out later); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return e.Message; }
    }

    private string? Goes(RideSnapshot ride, FlightTakeOff flight, out bool later)
    {
        var state = RideSeats.TakeOff(ride.Id, flight);
        later = state.Result == FlightResult.NotReady;
        if (state.Result != FlightResult.Accepted) return $"{state.Result} ({state.Phase}); before it Kiln said {Read(ride).TakeOffNo ?? "yes"}";
        // Only our orders from here on: Kiln's own seat would go up with Jump and down with Sneak.
        _ = RideSeats.SetDrive(ride.Id, RideDrive.Mod);
        return null;
    }

    public void Breathe(EntityId horse)
    {
        try
        {
            if (Attributes.Get(horse, GameAttribute.Oxygen) is { } air && air.Current < air.Max) _ = Attributes.TrySet(horse, GameAttribute.Oxygen, (int)air.Max, out _);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { log.Info($"War Horse {horse}: its air isn't filled up: {e.Message}."); }
    }

    public bool Fly(RideSnapshot ride, in AirOrder order) =>
        Drive(ride, new FlightVelocity(order.Velocity, order.Look) { Attitude = order.Attitude });

    private bool Drive(RideSnapshot ride, in FlightVelocity order)
    {
        try
        {
            if (Lease(ride) is not { } lease) return Say("no lease to steer it by");
            var answer = CreatureControl.DriveFlightVelocity(lease, order);
            // Not now is no answer: it is told again in the next step, for as long as it takes, and its rider can get off all the while.
            if (answer == FlightResult.NotReady)
            {
                if (_waits++ == 0) log.Info($"War Horse {ride.Id.Body}: the game isn't ready for an order (NotReady): it gets one again in each step.");
                return false;
            }
            if (_waits > 0) log.Info($"War Horse {ride.Id.Body}: after {_waits} steps the answer is {answer}.");
            _waits = 0;
            if (answer != FlightResult.Accepted) return Say(answer.ToString());
            _why = null;
            return true;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return Say(e.Message); }

        bool Say(string why)
        {
            if (why != _why) log.Info($"War Horse {ride.Id.Body}: an order in the air wasn't taken: {why}.");
            _why = why;
            return false;
        }
    }

    public string? TouchDown(RideSnapshot ride, out LandNo no)
    {
        no = LandNo.Other;
        try
        {
            var check = RideSeats.Land(ride.Id, new FlightLanding { Style = LandingStyle.Running });
            no = Of(check.Refusal);
            return check.Ok ? null : check.Reason ?? check.Refusal.ToString();
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return e.Message; }
    }

    public bool Drop(RideSnapshot ride)
    {
        try { return RideSeats.Land(ride.Id, new FlightLanding { Style = LandingStyle.Drop }).Ok; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            log.Info($"War Horse {ride.Id.Body}: it doesn't stop flying: {e.Message}.");
            return false;
        }
    }

    public void KeepFlying(RideSnapshot ride)
    {
        try
        {
            var state = RideSeats.TakeOff(ride.Id);
            if (state.Result is not (FlightResult.Accepted or FlightResult.NotReady)) log.Info($"Pegasus {ride.Id.Body}: a landing wasn't broken off: {state.Result} ({state.Phase}).");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Info($"Pegasus {ride.Id.Body}: a landing wasn't broken off: {e.Message}."); }
    }

    public void Landed(RideSnapshot ride)
    {
        try { _ = RideSeats.SetDrive(ride.Id, RideDrive.Seat); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Info($"Pegasus {ride.Id.Body}: Kiln's seat doesn't steer it again: {e.Message}."); }
    }

    /// <summary>Lets the rider go up here: they fall without harm and can glide.</summary>
    internal static RideSnapshot LetGo(RideSessionId ride) => RideSeats.EndAs(ride, RideExit.SafeFall);

    /// <summary>Whether a ride's body is off the ground on a flight.</summary>
    internal static bool IsUp(RideSessionId ride) =>
        RideSeats.ReadFlight(ride) is { Step: not 0, Phase: FlightPhase.TakingOff or FlightPhase.Airborne or FlightPhase.Landing or FlightPhase.Falling or FlightPhase.Suspended };

    public void Show(EntityId horse, in AirPicture picture)
    {
        show.Show(horse, picture.State);
        turns.Tell(horse, PlainLooks ? 0 : picture.Turn, PlainLooks ? 0 : picture.Climb, picture.Hind, state: picture.State);
    }

    public void Stir(EntityId horse, in AirOverGround now) => _dust.Step(horse, now);

    public string? Seen(EntityId horse) => turns.Seen(horse);

    public string? Lead(RideSnapshot ride, in AirLead lead)
    {
        try
        {
            LiveAirLead.Set(ride.Id, lead);
            return null;
        }
        // The first two: this Kiln has no such thing.
        catch (Exception e) when (e is TypeLoadException or MissingMemberException or KilnUnavailableException or InvalidOperationException or ArgumentException) { return e.Message; }
    }

    public double WaterOver(WorldPosition ground) => Waters.Over(ground);
}
