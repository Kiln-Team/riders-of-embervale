// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// Everything that can go wrong with somebody on the back of a wild one that flies (src/Wild/Air), in each part of such a ride, and in a server that stutters: nobody stays hanging up there, what was won is in one stable once
/// and nowhere else, and what wasn't is wild and flies or stands.
/// </summary>
public sealed class SkyTroubleTests : IDisposable
{
    private static readonly EntityId Ann = new(16), Bob = new(17);

    public enum Part { Rises, Between, Throws, Calms, Theirs, TheyLand, Carried, SetsThemDown, Shakes, GetsOff }
    public enum Trouble { Leaves, Dies, SeatEnds, BodyGone, NobodySteers, NoOrders, WorldEnds, NoBook, AsksDown, NoMoreWild }

    private readonly IDisposable _lives = WildWings.Lives();
    private readonly Moments _moments = new();
    private readonly FakeWild _wild = new();
    private readonly Flat _home;
    private readonly WildHerds _herds;
    private readonly Random _dice = new(7);
    private ulong _step;
    private double _time;
    /// <summary>How long the next step is.</summary>
    private Func<double> _long = static () => 1 / 30.0;

    public SkyTroubleTests()
    {
        var map = WildWings.Life.Map;
        _wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        foreach (var mount in Mounts.All)
            if (mount.Wild is { } life)
                for (var x = 0; x < 7; x++)
                    for (var z = 0; z < 7; z++) _wild.Notes.Nothing(new(x, z, life.Map), 1);
        var plan = (from x in Enumerable.Range(1, 5) from z in Enumerable.Range(1, 5) select HerdPlan.Of(5, new(x, z, map))).MinBy(plan => plan.Luck)!;
        _home = plan.Spots().First();
        _wild.Notes.Found(plan.Square, new(_home.X, 0, _home.Z), 1, 1);
        (_wild.World.CanDrive, _wild.World.KnowsFeet) = (true, true);
        _herds = new WildHerds(_wild, _wild.World, null!);
        foreach (var player in (EntityId[])[Ann, Bob]) _wild.World.Characters[player] = new CharacterKey(player.Value, Guid.NewGuid());
    }

    public void Dispose()
    {
        _moments.Dispose();
        _lives.Dispose();
    }

    private void Stutters() => _long = () => _dice.Next(5) switch { 0 => 0.7, 1 => 0.25, 2 => 0.12, 3 => 0.05, _ => 1 / 60.0 };

    private void Put(EntityId who, Flat at, bool sneaks = false)
    {
        _wild.Players[who] = new WildVisitor(who, who.Value, new(at.X, 0, at.Z), Sneaks: sneaks);
        _wild.World.Places[who] = new(at.X, 0, at.Z);
    }

    private bool Until(Func<bool> done, double most, Action? each = null)
    {
        for (var until = _time + most; _time < until && !done();)
        {
            var dt = _long();
            each?.Invoke();
            (_wild.World.Asked, _wild.Looked) = (false, 0);
            _herds.Tick(new SaddleTick(++_step, dt));
            _wild.Obey(dt);
            _wild.World.StepMoves();
            _wild.World.SeatAll();
            _time += dt;
        }
        return done();
    }

    private void Run(double seconds, Action? each = null) => Until(static () => false, seconds, each);

    private HerdHorse One => Assert.Single(Assert.Single(_herds.All).Horses);
    private HerdHorse[] Wild => [.. _herds.All.SelectMany(herd => herd.Horses)];
    private bool Offers(string key) => _wild.Prompts.TryGetValue(One.Body, out var prompt) && prompt.Key == key;
    private string Notes => string.Join("\n", _wild.Infos.Concat(_wild.World.Notes).Concat(_wild.World.Warnings).TakeLast(25)) + "\n" + string.Join(", ", _wild.Lines);
    private void Beside(EntityId who, double metres = 2.4) => Put(who, Flat.Of(One.At).Along(One.Yaw + 90, metres));

    private void GetsOn(EntityId who)
    {
        Put(who, _home.Along(0, 120));
        Assert.True(Until(() => _herds.All.Count == 1 && One.Aloft, 6), Notes);
        Run(8);
        Put(who, _home.Along(0, 20), sneaks: true);
        Assert.True(Until(() => !One.Aloft, 60), Notes);
        Run(2);
        Beside(who);
        for (var meals = 0; meals < 12 && !Offers("prompt/get-on"); meals++)
        {
            Assert.True(Until(() => Offers("prompt/feed") || Offers("prompt/get-on"), 40), Notes);
            if (Offers("prompt/get-on")) break;
            _wild.Prompts[One.Body].Accept(who);
            Assert.True(Until(() => !One.Eats, WildNumbers.EatsAnyway + 4), Notes);
            Beside(who);
        }
        Assert.True(Until(() => Offers("prompt/get-on"), 40), Notes);
        Beside(who, 1.6);
        _wild.World.SeatBody = One.Body;
        Run(0.03);
        _wild.Prompts[One.Body].Accept(who);
        Assert.True(Until(() => One.Ride is { Bucks: true }, 6), Notes);
        _wild.Players.Remove(who);
    }

    private void Follows()
    {
        if (!_wild.World.Characters.ContainsKey(Ann) || !Wild.Any(h => h.Ride is not null)) return;
        var at = _wild.World.Places[One.Body];
        _wild.Players[Ann] = new WildVisitor(Ann, Ann.Value, at, Away: true);
        _wild.World.Places[Ann] = at;
    }

    /// <summary>What they press: against each throw, or nothing; and once they have the reins the key that lands it, when the test wants that. Not while it lands: a second tap calls the landing off.</summary>
    private void Presses(bool well, bool lands)
    {
        var ride = Wild.FirstOrDefault()?.Ride;
        var sneaks = lands && ride?.Run is SkyRide { Theirs: true } run && run.Flight?.Part is not (FlightPart.ComesDown or FlightPart.SetsDown or FlightPart.TouchesDown) && _step % 40 < 3;
        _wild.World.Input.Current = FakeWorld.Keys(_step + 1, sneaks ? PlayerInputButtons.Sneak : 0) with { Move = well ? ride?.Bucking.Sign ?? default : default };
        Follows();
    }

    private bool Is(Part part) => One.Ride is { Run: SkyRide run } ride && part switch
    {
        Part.Rises => ride.Bucks && ride.Bucking.Phase == BuckPhase.In && run.Up && _wild.World.Places[One.Body].Y > 12,
        Part.Between => ride.Bucks && ride.Bucking.Phase == BuckPhase.Gathered && ride.Bucking.At > 0 && run.Figure == SkyFigure.None,
        Part.Throws => ride.Bucks && run.Clock > 0.3 && run.Figure != SkyFigure.None,
        Part.Calms => ride.End == WildRideEnd.Won && run is { Up: true, Theirs: false },
        Part.Theirs => run is { Up: true, Theirs: true },
        Part.TheyLand => run.Theirs && run.Flight!.Part is FlightPart.SetsDown or FlightPart.TouchesDown,
        Part.Carried => ride.TakesBack && run.Up,
        Part.SetsThemDown => ride.TakesBack && run.Flight!.Part is FlightPart.SetsDown or FlightPart.TouchesDown,
        Part.Shakes => run is { Up: false, Shakes: true } && ride.End == WildRideEnd.Threw,
        _ => ride is { Bucks: false, TakesBack: false, End: WildRideEnd.Threw } && !run.Up,
    };

    private static bool IsWon(Part part) => part is Part.Calms or Part.Theirs or Part.TheyLand;

    public static TheoryData<Part, Trouble, bool> All()
    {
        TheoryData<Part, Trouble, bool> all = [];
        foreach (var part in Enum.GetValues<Part>())
            foreach (var trouble in Enum.GetValues<Trouble>())
                foreach (var stutters in (bool[])[false, true]) all.Add(part, trouble, stutters);
        return all;
    }

    [Theory]
    [MemberData(nameof(All))]
    public void NobodyStaysHangingAndNothingIsWonTwice(Part part, Trouble trouble, bool stutters)
    {
        GetsOn(Ann);
        var (one, body) = (One, One.Body);
        if (stutters) Stutters();
        var (well, lands) = (part is Part.Between or Part.Throws || IsWon(part), part == Part.TheyLand);
        Assert.True(Until(() => Is(part), 400, () => Presses(well, lands)), $"it never comes to {part}\n{Notes}");
        var (ride, run) = (one.Ride!, (SkyRide)one.Ride!.Run!);
        var (up, lets) = (run.Up, _wild.World.LetGoCalls);
        Assert.Equal(IsWon(part) ? 1 : 0, _wild.Won.Count);

        Put(Bob, Flat.Of(_wild.World.Places[body]).Along(0, 60));
        switch (trouble)
        {
            case Trouble.Leaves:
                _wild.World.Characters.Remove(Ann);
                _wild.Players.Remove(Ann);
                break;
            case Trouble.Dies:
                _wild.World.SetSeat(RideStatus.Ended, RideReason.Forced);
                break;
            case Trouble.SeatEnds:
                _wild.World.SetSeat(RideStatus.Ended, RideReason.OwnerUnloaded);
                break;
            case Trouble.BodyGone:
                _wild.World.Gone.Add(body);
                break;
            case Trouble.NobodySteers:
                _wild.Skies[body].Place = AirPlace.Lost;
                break;
            case Trouble.NoOrders:
                _wild.Skies[body].TakesNone = true;
                break;
            case Trouble.WorldEnds:
                _herds.Reset();
                break;
            case Trouble.NoBook:
                _wild.Closed = true;
                break;
            case Trouble.AsksDown:
                _herds.LetsGo(Ann);
                break;
            case Trouble.NoMoreWild:
                _wild.Settings.Taming.WildHerds = WildHerdsAmount.None;
                break;
        }
        // Those that end a ride do so in a moment. With the others it goes on to its own end. A body that hears nobody for good hangs under them until they ask to be let down.
        var most = trouble is Trouble.NobodySteers ? 30 : trouble is Trouble.NoOrders ? (stutters ? 400 : 110) : trouble is Trouble.AsksDown ? 90 : trouble is Trouble.NoMoreWild ? 400 : 3;
        var ends = Until(() => ride.Over, most, () => Presses(well, lands: true));
        if (!ends && trouble == Trouble.NoOrders && run.Theirs)
        {
            _herds.LetsGo(Ann);
            ends = Until(() => ride.Over, most, () => Presses(well, lands: true));
        }
        Assert.True(ends, $"{Ann} hangs there for {most} s\n{Notes}");
        if (up && trouble is Trouble.Leaves or Trouble.WorldEnds or Trouble.NoBook && up) Assert.Equal(lets + 1, _wild.World.LetGoCalls);
        // Whoever was let go up there falls; the next one may stand right under them.
        if (trouble == Trouble.WorldEnds) _wild.World.Places[Ann] = _wild.World.Places[Ann] with { Y = 0 };
        // Where it was won, now or later, it is theirs once, and there is no other one of it.
        Run(4);
        Assert.Equal(ride.End == WildRideEnd.Won ? 1 : 0, _wild.Won.Count);
        if (_wild.Won.Count > 0)
        {
            Assert.Empty(Wild);
            Assert.DoesNotContain(body, _wild.Bodies);
            Assert.All(_wild.TakenIn, taken => Assert.Equal(_wild.Won[0].Id, taken.Kept));
            Assert.InRange(_wild.TakenIn.Count, 0, 1);
        }
        else Assert.Empty(_wild.TakenIn);
        Assert.Equal(0, _wild.Held);
        Assert.False(_herds.HasUpThere(Ann));
        if (trouble is Trouble.BodyGone or Trouble.WorldEnds) Assert.DoesNotContain(body, _wild.Bodies);
        if (Wild is not [var left] || left.Body != body) return;
        // As wild as it was: it flies on, or it stands, and in the end it is down.
        _wild.Skies[body].TakesNone = false;
        Assert.True(Until(() => !left.Aloft && _wild.World.Places[body].Y < 1, stutters ? 900 : 200, () => Put(Bob, Flat.Of(_wild.World.Places[body]).Along(0, 60))), $"it stays up at {_wild.World.Places[body].Y:0} m\n{Notes}");
    }

    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(0.05)]
    [InlineData(0.12)]
    [InlineData(0.25)]
    [InlineData(0.7)]
    [InlineData(0)]
    public void InAServerThatStuttersItIsWonAndLostAsInAnyOther(double step)
    {
        foreach (var well in (bool[])[true, false])
        {
            using var one = new SkyTroubleTests();
            one.GetsOn(Ann);
            if (step > 0) one._long = () => step;
            else one.Stutters();
            var (ride, body) = (one.One.Ride!, one.One.Body);
            var run = (SkyRide)ride.Run!;
            var (lowest, highest, farthest) = (double.MaxValue, 0.0, 0.0);
            var from = Flat.Of(one._wild.World.Places[body]);
            Assert.True(one.Until(() => !ride.Bucks, 900, () =>
            {
                one.Presses(well, false);
                var at = one._wild.World.Places[body];
                if (run.Figure != SkyFigure.None) lowest = Math.Min(lowest, at.Y);
                (highest, farthest) = (Math.Max(highest, at.Y), Math.Max(farthest, Flat.Of(at).To(from)));
                Assert.True(run.Flight!.Crash <= 0, $"it crashes with {run.Flight.Crash:0.0} m/s, {at.Y:0.0} m up, {run.Flight.Part}, {ride.Bucking.Phase}\n{one.Notes}");
            }), $"never decided at {step:0.00} s a step\n{one.Notes}");
            Assert.Equal(well ? WildRideEnd.Won : WildRideEnd.Threw, ride.End);
            Assert.True(lowest > 15, $"{lowest:0} m over the ground at {step:0.00} s a step, {(well ? "won" : "lost")}");
            Assert.InRange(highest, 30, 120);
            Assert.InRange(farthest, 10, 250);
            var was = one._time;
            Assert.True(one.Until(() => ride.Over, 900, () => one.Presses(false, lands: true)), $"never down at {step:0.00} s a step\n{one.Notes}");
            Assert.True(one._wild.World.LetGoCalls == 0, $"let go up there after {one._time - was:0} s at {step:0.00} s a step, {(well ? "won" : "lost")}\n{one.Notes}");
        }
    }
}
