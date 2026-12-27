// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

// A wild body that flies with nobody on it: the same calls as under a rider (LiveFlight), by the herds' own right to steer it.
internal sealed partial class LiveWild
{
    public IFlightHost? Wings(EntityId body) => _bodies.TryGetValue(body, out var mine) && saddle.Air is LiveFlight air ? mine.Wings ??= new InTheAir(this, air, body, mine) : null;

    private sealed class InTheAir(LiveWild wild, LiveFlight air, EntityId body, Body mine) : IFlightHost
    {
        private string? _why;

        public bool PlainLooks => air.PlainLooks;
        public RollKey RollKeys => air.RollKeys;

        /// <summary>Nobody has to be told twice in a row why an order wasn't taken.</summary>
        private void Say(string? why)
        {
            if (why is not null && why != _why) wild.Info($"A wild animal {body} in the air: {why}.");
            _why = why;
        }

        private T Asks<T>(T otherwise, Func<ControlLeaseSnapshot, T> what)
        {
            try { return mine.Ref.IsAlive && CreatureControl.Available && Holds(mine) is { } state ? what(state) : otherwise; }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
            {
                Say(e.Message);
                return otherwise;
            }
        }

        public AirNow Read(RideSnapshot ride) => Asks(new AirNow(AirPlace.Lost, null, default, default, LandNo.Other, "nobody steers it", "nobody steers it"), static state => LiveFlight.Of(CreatureControl.ReadFlight(state)));

        /// <summary>Its limits are given to it: Kiln would take them from the speed its body has just now, and one that came to a stand slowly couldn't take off any more (prowl-34).</summary>
        private FlightTakeOff How(Wings how) => air.Shape(how) with { Profile = LeapsWithin(mine.Mount.Reins) };

        public string? TakeOff(RideSnapshot ride, Wings how, out bool later)
        {
            var (why, waits) = Asks(("nobody has the right to steer it yet", true), state =>
            {
                var up = CreatureControl.TakeOff(state, How(how));
                if (up.Result != FlightResult.Accepted) return ($"{up.Result} ({up.Phase})", up.Result == FlightResult.NotReady);
                (mine.Flies, mine.Rode, mine.Lands, mine.Told, mine.Same) = (true, false, false, default, 0);
                return ((string?)null, false);
            });
            later = waits;
            return why;
        }

        public bool Fly(RideSnapshot ride, in AirOrder order)
        {
            var velocity = new FlightVelocity(order.Velocity, order.Look) { Attitude = order.Attitude };
            return Asks(false, state =>
            {
                var answer = CreatureControl.DriveFlightVelocity(state, velocity);
                // The right to steer it has ended up there and it has another one: the flight goes on, but it belongs to nobody until it is taken over.
                if (answer == FlightResult.NotStarted && CreatureControl.TakeOff(state, How(mine.Mount.Air!.Wings)).Result == FlightResult.Accepted) answer = CreatureControl.DriveFlightVelocity(state, velocity);
                Say(answer == FlightResult.Accepted ? null : $"an order wasn't taken ({answer})");
                return answer == FlightResult.Accepted;
            });
        }

        public string? TouchDown(RideSnapshot ride, out LandNo no)
        {
            var (why, kind) = Asks(("nobody steers it", LandNo.Later), static state =>
            {
                var check = CreatureControl.Land(state, new FlightLanding { Style = LandingStyle.Running });
                return (check.Ok ? null : check.Reason ?? check.Refusal.ToString(), LiveFlight.Of(check.Refusal));
            });
            no = kind;
            return why;
        }

        public bool Drop(RideSnapshot ride) => Asks(false, static state => CreatureControl.Land(state, new FlightLanding { Style = LandingStyle.Drop }).Ok);

        public void KeepFlying(RideSnapshot ride) => Asks(false, state =>
        {
            var up = CreatureControl.TakeOff(state, How(mine.Mount.Air!.Wings));
            if (up.Result is not (FlightResult.Accepted or FlightResult.NotReady)) Say($"a landing wasn't broken off ({up.Result}, {up.Phase})");
            return up.Result == FlightResult.Accepted;
        });

        /// <summary>From the next step on it is steered on foot again (<see cref="Steer"/>).</summary>
        public void Landed(RideSnapshot ride) { }

        public void Show(EntityId horse, in AirPicture picture) => air.Show(horse, picture);

        public void Stands(EntityId horse, ISaddleHost world) => Asks(false, state =>
            wild.TransformOf(horse) is { } at && wild.Stays(horse, mine.Mount, state, Way(at.YawDegrees)));

        public void Stir(EntityId horse, in AirOverGround now) => air.Stir(horse, now);
        public double WaterOver(WorldPosition ground) => air.WaterOver(ground);
        public string? Seen(EntityId horse) => air.Seen(horse);
    }

    private bool Stays(EntityId body, Mount mount, ControlLeaseSnapshot state, Vector2 look) => saddle.Drive(body, mount, state, new HandlingOrder(Vector2.Zero, look, 0, false));
}
