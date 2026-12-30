// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The horse comes at a gallop from where its owner looks, and waits outside while they are in a house.</summary>
public sealed class ArrivalAndShelterTests : IDisposable
{
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Player = new(16), Player2 = new(17), Horse = new(2048);

    private readonly FakeWorld _world = new();
    private readonly HorseArrival _arrival;
    private readonly List<(EntityId Owner, WorldPosition At, double Yaw)> _announced = [];

    public ArrivalAndShelterTests()
    {
        _world.Characters[Player] = Owner;
        _world.Places[Player] = new(0, 0, 0);
        _arrival = new HorseArrival(_world, null!);
        HorseEvents.Reset();
        HorseEvents.Arriving += (owner, at, yaw) => _announced.Add((owner, at, yaw));
    }

    public void Dispose() => HorseEvents.Reset();

    /// <summary>Lets the time between the announcement and the horse go by.</summary>
    private async Task Expect(EntityId player)
    {
        var expecting = _arrival.Expect(player, "bay", null);
        _arrival.Tick(HorseEvents.ArrivalLead);
        await expecting;
    }

    // --------------------------------------------------------------------------------------------------------- arrival

    // Kiln.Pets has a creature block's body made by its template's name, and then the event carries no GUID. (Lab 2: no horse ran in.)
    [Theory]
    [InlineData("kiln-warhorse.war-horse", false, "bay")]
    [InlineData("kiln-warhorse.war-horse-grey", false, "grey")]
    [InlineData(null, true, "grey")]
    [InlineData("kiln-warhorse.war-horse-of-another-mod", false, null)]
    [InlineData("Enemy_Wildbeast_Wolf", false, null)]
    [InlineData(null, false, null)]
    public void ABodyIsKnownByItsTemplatesNameOrGuid(string? name, bool byGuid, string? livery)
    {
        var grey = Guid.NewGuid();
        (string, Guid)? Body(string creature) => ($"kiln-warhorse.{creature}", creature == "war-horse-grey" ? grey : Guid.NewGuid());
        Assert.Equal(livery, HorseKinds.LiveryOfBody(name, byGuid ? grey : null, Body));
        Assert.Null(HorseKinds.LiveryOfBody(name, byGuid ? grey : null, _ => null));
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(4, null)]
    [InlineData(12, "it is not there")]
    public async Task ABodyThatIsNotThereYetIsMovedAStepLater(int late, string? why)
    {
        var (tries, steps) = (0, 0);
        var left = await LiveWorld.MoveWhenItCan(() => Task.FromResult(tries++ < late ? "it is not there" : null), () => { steps++; return Task.CompletedTask; });
        Assert.Equal((why, Math.Min(late, 12)), (left, steps));
    }

    /// <summary>Called at the edge of a tar pit it comes from the other side; and where tar is in every way it could come, it stands beside its owner on firm ground, not where Kiln.Pets would put it.</summary>
    [Theory]
    [InlineData(8, true)]
    [InlineData(1.5, false)]
    public async Task NoCallPutsItIntoTar(double tarFrom, bool runs)
    {
        // Ahead of them it is tar from there on. In the second case it is behind them too, and they stand on a strip of firm ground.
        _world.Tar = at => at.Z > tarFrom && at.X > -4 || !runs && at.DistanceTo(new(0, 0, 0)) > 7;
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 1));
        var (_, at, _) = Assert.Single(_world.Moves);
        Assert.False(_world.Tar(at), $"{at.X:0.0}, {at.Z:0.0}");
        Assert.Equal(runs, at.DistanceTo(new(0, 0, 0)) > 15);
        Assert.Equal(runs ? 1 : 0, _announced.Count);
        for (var part = 0.0; part < 1; part += 0.05) Assert.False(_world.Tar(new(at.X * part, 0, at.Z * part)) && runs);
    }

    /// <summary>The game stops answering after it has shown some tar beside them: it stands where its owner stands, not where Kiln.Pets would put it.</summary>
    [Fact]
    public async Task WhereTheGameSaysNoMoreAfterSomeTarItStandsAtItsOwners()
    {
        _world.Tar = at => at.DistanceTo(new(0, 0, 0)) > 2;
        var free = _world.GroundAt;
        _world.GroundAt = above => new WorldPosition(above.X, 0, above.Z).DistanceTo(new(0, 0, 0)) < 4 && above.Z < 2.5 ? (Probe.Later, default) : free(above);
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 1));
        var (_, at, _) = Assert.Single(_world.Moves);
        Assert.InRange(at.DistanceTo(new(0, 0, 0)), 0, 0.01);
    }

    [Fact]
    public async Task ItRunsInFromWhereItsOwnerLooksAndFacesThem()
    {
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        var (horse, at, yaw) = Assert.Single(_world.Moves);
        Assert.Equal(Horse, horse);
        Assert.Equal(HorseArrival.Distance, at.DistanceTo(new(0, 0, 0)), 0.01);
        // The owner looks along +Z: they see it break out of the embers, a little to the side, and its nose points at them.
        Assert.InRange(Math.Abs(Math.Atan2(at.X, at.Z) * 180 / Math.PI), 20, 45);
        Assert.Equal(-at.X, Math.Sin(yaw * Math.PI / 180) * HorseArrival.Distance, 0.01);
        Assert.Equal(-at.Z, Math.Cos(yaw * Math.PI / 180) * HorseArrival.Distance, 0.01);
        Assert.Equal(1, _arrival.Running);

        _arrival.Tick(1);
        Assert.False(_world.Hurries[0].Disposed);
        _world.Places[Horse] = new(HorseArrival.There - 1, 0, 0);
        _arrival.Tick(1);
        Assert.True(_world.Hurries[0].Disposed);
        Assert.Equal(0, _arrival.Running);
    }

    /// <summary>The game moves the new body only some steps after the run began. (Lab: the run ended in its first step, and the horse came at 7.5 m/s instead of 12.)</summary>
    [Fact]
    public async Task ItStillRunsWhenItsBodyIsMovedAFewStepsLater()
    {
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        var far = _world.Places[Horse];
        _world.Places.Remove(Horse);                                       // the world doesn't know it yet
        _arrival.Tick(0.1);
        _world.Places[Horse] = new(2, 0, 0);
        _arrival.Tick(0.1);
        Assert.True(_arrival.Comes(Horse));
        Assert.False(_world.Hurries[0].Disposed);
        _world.Places[Horse] = far;
        _arrival.Tick(HorseArrival.MovedWithin);
        Assert.True(_arrival.Comes(Horse));
        _world.Places[Horse] = new(HorseArrival.There - 1, 0, 0);
        _arrival.Tick(0.1);
        Assert.False(_arrival.Comes(Horse));
        Assert.True(_world.Hurries[0].Disposed);
    }

    [Fact]
    public async Task OneThatIsNeverMovedDoesNotHurryOn()
    {
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        _world.Places[Horse] = new(2, 0, 0);
        _arrival.Tick(HorseArrival.MovedWithin);
        Assert.Equal(0, _arrival.Running);
        Assert.True(_world.Hurries[0].Disposed);
    }

    /// <summary>The moment in which it still stands beside its owner, and what they can do in it.</summary>
    [Theory]
    [InlineData("stays", true)]
    [InlineData("runs off", true)]
    [InlineData("mounts", false)]
    [InlineData("leaves", false)]
    [InlineData("horse gone", false)]
    public async Task WhatItsOwnerDoesBeforeItsBodyIsMovedCounts(string what, bool runs)
    {
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        var far = _world.Places[Horse];
        _world.Places[Horse] = new(2, 0, 0);
        _arrival.Tick(0.1);
        if (what == "runs off") _world.Places[Player] = new(HorseArrival.There + 4, 0, 0);
        if (what == "mounts") _world.Riders[Horse] = Player;
        if (what == "leaves") _world.Gone.Add(Player);
        if (what == "horse gone") _arrival.Finish(Horse);
        _arrival.Tick(0.1);
        Assert.Equal(runs, _arrival.Comes(Horse));
        Assert.Equal(!runs, _world.Hurries[0].Disposed);
        if (!runs) return;

        // Moved, it runs after them all the way, wherever they are by now.
        _world.Places[Horse] = far;
        _arrival.Tick(HorseArrival.MovedWithin);
        Assert.True(_arrival.Comes(Horse));
        _world.Places[Horse] = _world.Places[Player] with { Z = 2 };
        _arrival.Tick(0.1);
        Assert.False(_arrival.Comes(Horse));
        Assert.True(_world.Hurries[0].Disposed);
    }

    /// <summary>The second one lends a new hurry, and gives the first one's back.</summary>
    [Fact]
    public async Task CalledTwiceItRunsOnce()
    {
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        _arrival.Tick(1.5);
        await Expect(Player);
        _world.Places[Horse] = new(2, 0, 0);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        Assert.Equal(1, _arrival.Running);
        Assert.Equal([true, false], _world.Hurries.Select(h => h.Disposed));
        // Its two seconds begin again.
        _world.Places[Horse] = new(2, 0, 0);
        _arrival.Tick(1);
        Assert.True(_arrival.Comes(Horse));
    }

    [Fact]
    public async Task ItStandsWhereItWasAnnouncedAMomentBefore()
    {
        var expecting = _arrival.Expect(Player, "bay", null);
        var (owner, at, yaw) = Assert.Single(_announced);
        Assert.Equal(Player, owner);
        _arrival.Tick(HorseEvents.ArrivalLead - 0.01);
        Assert.False(expecting.IsCompleted);
        // Its owner walks on and looks elsewhere.
        _world.Places[Player] = new(3, 0, 0);
        _world.Yaws[Player] = 90;
        _arrival.Tick(0.01);
        Assert.True(expecting.IsCompleted);
        await expecting;
        _arrival.Made(Horse, "bay", new(5, 0, 0));
        Assert.Equal((Horse, at, yaw), Assert.Single(_world.Moves));
        Assert.Single(_announced);
    }

    [Fact]
    public async Task WhatStandsBesideItsOwnerIsNotAnnounced()
    {
        // A new coat in place, and no way in.
        Assert.True(await _arrival.Expect(Player, "bay", new(9, 0, 0)));
        _world.GroundAt = _ => (Probe.No, default);
        Assert.False(await _arrival.Expect(Player, "bay", null));
        Assert.Empty(_announced);
        Assert.Equal(0, _arrival.Waiting);
    }

    [Theory]
    [InlineData("owner left")]
    [InlineData("owner far away")]
    [InlineData("world ended")]
    public async Task NobodyWaitsForAHorseThatWasOnlyAnnounced(string what)
    {
        var expecting = _arrival.Expect(Player, "bay", null);
        if (what == "owner left") _world.Gone.Add(Player);
        if (what == "owner far away") _world.Places[Player] = new(500, 0, 0);
        if (what == "world ended") _arrival.Reset();
        _arrival.Tick(HorseEvents.ArrivalLead);
        Assert.False(await expecting);
        Assert.Equal(0, _arrival.Waiting);
    }

    [Theory]
    [InlineData("late")]
    [InlineData("mounted")]
    [InlineData("gone")]
    [InlineData("owner left")]
    public async Task NoHorseGallopsForever(string why)
    {
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        if (why == "mounted") _world.Riders[Horse] = Player;
        if (why == "gone") _world.Gone.Add(Horse);
        if (why == "owner left") _world.Gone.Add(Player);
        for (var t = 0.0; t <= (why == "late" ? HorseArrival.LongestRun : 1); t += 1) _arrival.Tick(1);
        Assert.True(_world.Hurries[0].Disposed);
    }

    [Fact]
    public async Task APlaceHasGroundNoWaterHeadroomAndAWayIn()
    {
        // Water on the right, a wall on the left, and behind the player the ground is gone.
        _world.Water = p => p.X > 1;
        _world.Sight = (from, to) => from.X < -1 && Math.Abs(to.X) < 1 ? Probe.No : Probe.Yes;
        _world.GroundAt = p => p.Z < -1 ? (Probe.No, default) : (Probe.Yes, p with { Y = 0 });
        var place = await _arrival.FindPlace(Player, Mounts.Default);
        Assert.NotNull(place);
        Assert.Equal((0, HorseArrival.Distance), (Math.Round(place.Value.X, 3), Math.Round(place.Value.Z, 3)));

        _world.GroundAt = _ => (Probe.No, default);
        Assert.Null(await _arrival.FindPlace(Player, Mounts.Default));
        await Expect(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        Assert.Empty(_world.Moves);
    }

    // The owner stands at (0, 0, 0). What lies between 6 and 14 m from them, all around.
    [Theory]
    [InlineData("ravine")]
    [InlineData("cliff")]
    [InlineData("river")]
    [InlineData("wall of rock")]
    public async Task ItNeverStartsWhereItCannotRunFrom(string between)
    {
        static double From(WorldPosition p) => double.Hypot(p.X, p.Z);
        _world.GroundAt = above =>
        {
            var y = between switch
            {
                "ravine" when From(above) is > 6 and < 14 => -30.0,
                "cliff" when From(above) > 10 => 4,
                "wall of rock" when From(above) is > 6 and < 14 => 5,
                _ => 0,
            };
            // From inside the rock there is no ground.
            return y >= above.Y ? (Probe.No, default) : (Probe.Yes, above with { Y = y });
        };
        if (between == "river") _world.Water = p => From(p) is > 6 and < 14;
        Assert.Null(await _arrival.FindPlace(Player, Mounts.Default));
    }

    [Fact]
    public async Task ItComesUpAndDownASlope()
    {
        _world.GroundAt = above => above.X * 0.2 < above.Y ? (Probe.Yes, above with { Y = above.X * 0.2 }) : (Probe.No, default);
        var place = await _arrival.FindPlace(Player, Mounts.Default);
        Assert.NotNull(place);
        Assert.Equal(place.Value.X * 0.2, place.Value.Y, 3);
    }

    [Fact]
    public async Task ABusyServerIsAskedAgainAFewStepsAndNotForever()
    {
        var no = 5;
        _world.GroundAt = p => no-- > 0 ? (Probe.Later, default) : (Probe.Yes, p with { Y = 0 });
        Assert.NotNull(await _arrival.FindPlace(Player, Mounts.Default));
        Assert.Equal(5, _world.StepsWaited);
        _world.GroundAt = _ => (Probe.Later, default);
        Assert.Null(await _arrival.FindPlace(Player, Mounts.Default));
        Assert.InRange(_world.StepsWaited, 6, 5 + HorseArrival.Patience);
    }

    [Fact]
    public async Task TwoCallersEachGetTheirOwnHorse()
    {
        _world.Places[Player2] = new(15, 0, 0);
        await _arrival.Expect(Player, "bay", new(-30, 0, 0));
        await _arrival.Expect(Player2, "bay", new(40, 0, 0));
        Assert.True(_arrival.Made(new EntityId(2050), "black", new(16, 0, 0)).IsNone);
        Assert.Empty(_world.Moves);
        Assert.Equal(Player2, _arrival.Made(Horse, "bay", new(17, 0, 0)));
        Assert.Equal(40, Assert.Single(_world.Moves).At.X);
        Assert.Equal(Player, _arrival.Made(new EntityId(2049), "bay", new(2, 0, 0)));
        Assert.Equal(-30, _world.Moves[1].At.X);
        // A new coat in place: it stands there and doesn't run.
        Assert.Equal(0, _arrival.Running);
        Assert.Equal(0, _arrival.Waiting);
    }

    [Fact]
    public async Task NearbyCallersDoNotClaimEachOthersSpawn()
    {
        _world.Places[Player2] = new(5, 0, 0);
        await _arrival.Expect(Player, "bay", new(-30, 0, 0));
        await _arrival.Expect(Player2, "bay", new(40, 0, 0));
        // Kiln creates Player's body three metres toward Player2, hence two metres from Player2.
        Assert.True(_arrival.Made(Horse, "bay", new(3, 0, 0)).IsNone);
        Assert.Empty(_world.Moves);
        Assert.Equal(2, _arrival.Waiting);
        var horse2 = new EntityId(2049);
        Assert.True(_arrival.Made(horse2, "bay", new(7, 0, 0)).IsNone);
        Assert.Empty(_world.Moves);
        Assert.Equal(2, _arrival.Waiting);
        // Once Kiln confirms ownership, each body moves to its own owner's place.
        _arrival.Arrived(Player, Horse, "bay");
        _arrival.Arrived(Player2, horse2, "bay");
        Assert.Equal([(Horse, -30.0), (horse2, 40.0)], _world.Moves.Select(m => (m.Horse, m.At.X)));
        Assert.Equal(0, _arrival.Running);
        Assert.Equal(0, _arrival.Waiting);
    }

    [Fact]
    public async Task AHorseNobodyCalledStaysWhereItIsMade()
    {
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        await _arrival.Expect(Player, "bay", new(9, 0, 0));
        _arrival.Forget(Player);
        _arrival.Made(Horse, "bay", new(2, 0, 0));
        Assert.Empty(_world.Moves);
    }

    // --------------------------------------------------------------------------------------------------------- shelter

    [Fact]
    public void ItWaitsOutsideAndComesAlongAgain()
    {
        var shelter = new HorseShelter(_world);
        var body = new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay");
        shelter.Add(body);
        _world.Roof = true;
        shelter.Tick(1);
        Assert.Empty(_world.Orders);
        shelter.Tick(1);
        Assert.Equal([(Horse, PetOrder.Stay)], _world.Orders);
        Assert.True(shelter.WaitsOutside(body.Pet));
        // It can't be told for a moment: nothing changes.
        _world.Roof = null;
        shelter.Tick(1);
        _world.Roof = false;
        shelter.Tick(1);
        shelter.Tick(1);
        Assert.Equal([(Horse, PetOrder.Stay), (Horse, PetOrder.Follow)], _world.Orders);
        Assert.False(shelter.WaitsOutside(body.Pet));
    }

    [Fact]
    public void AnOrderOfItsOwnerAndAFightAndARideCount()
    {
        var shelter = new HorseShelter(_world);
        var body = new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay");
        shelter.Add(body);
        _world.Roof = true;
        _world.CurrentOrder = PetOrder.Attack;
        for (var i = 0; i < 5; i++) shelter.Tick(1);
        _world.CurrentOrder = PetOrder.Stay;
        for (var i = 0; i < 5; i++) shelter.Tick(1);
        _world.CurrentOrder = PetOrder.Follow;
        _world.Riders[Horse] = Player;
        for (var i = 0; i < 5; i++) shelter.Tick(1);
        Assert.Empty(_world.Orders);

        _world.Riders.Clear();
        for (var i = 0; i < 2; i++) shelter.Tick(1);
        Assert.True(shelter.WaitsOutside(body.Pet));
        // "Wait here", said indoors, holds outdoors too.
        shelter.Forget(body.Pet);
        _world.Roof = false;
        for (var i = 0; i < 5; i++) shelter.Tick(1);
        Assert.Single(_world.Orders);
    }

    private (HorseShelter Shelter, HorseBody Body) Follower()
    {
        var shelter = new HorseShelter(_world);
        var body = new HorseBody(Horse, Owner, new PetId(Guid.NewGuid()), "bay");
        shelter.Add(body);
        return (shelter, body);
    }

    [Fact]
    public void ItWaitsOnTheGroundWhileItsOwnerFlies()
    {
        var (shelter, body) = Follower();
        _world.Air = OwnerAir.Flies;
        shelter.Tick(0.75);
        Assert.Empty(_world.Orders);
        for (var i = 0; i < 10; i++) shelter.Tick(0.75);
        Assert.Equal([(Horse, PetOrder.Stay)], _world.Orders);
        Assert.True(shelter.WaitsOutside(body.Pet));

        // The glider is put away above the ground: they are not down yet, however slowly they sink.
        _world.Air = OwnerAir.Falls;
        for (var i = 0; i < 5; i++) shelter.Tick(0.75);
        Assert.Single(_world.Orders);

        _world.Air = OwnerAir.No;
        shelter.Tick(0.75);
        Assert.Single(_world.Orders);
        shelter.Tick(0.75);
        Assert.Equal([(Horse, PetOrder.Stay), (Horse, PetOrder.Follow)], _world.Orders);
        Assert.False(shelter.WaitsOutside(body.Pet));
    }

    [Fact]
    public void AGlideOverInAMomentDoesNotMakeItWait()
    {
        var (shelter, _) = Follower();
        for (var i = 0; i < 6; i++)
        {
            _world.Air = i % 2 == 0 ? OwnerAir.Flies : OwnerAir.No;
            shelter.Tick(0.75);
        }
        Assert.Empty(_world.Orders);
    }

    // Every look finds them off the ground: somebody who jumps all the time.
    [Theory]
    [InlineData("jumps on the spot", 0.0, 1.2, 0.3, 1.1, 0.0, 0.9)]
    [InlineData("jumps down a hill", 0.0, -2.5, -5.0, -8.0, -11.0, -14.0)]
    [InlineData("steps off a wall", 0.0, 0.0, -2.7, -9.0, -9.0, -9.0)]
    public void AJumpAndAStepOffAWallDoNotMakeItWait(string what, params double[] heights)
    {
        var (shelter, body) = Follower();
        _world.Air = OwnerAir.Falls;
        foreach (var y in heights)
        {
            _world.Places[Player] = new(0, y, 0);
            shelter.Tick(0.75);
        }
        Assert.True(_world.Orders.Count == 0, what);
        Assert.False(shelter.WaitsOutside(body.Pet));
    }

    [Fact]
    public void ALongFallMakesItWaitUntilTheyAreDown()
    {
        var (shelter, body) = Follower();
        _world.Air = OwnerAir.Falls;
        foreach (var y in (double[])[0, -2.7, -11, -24])
        {
            _world.Places[Player] = new(0, y, 0);
            shelter.Tick(0.75);
        }
        Assert.Equal([(Horse, PetOrder.Stay)], _world.Orders);
        _world.Air = OwnerAir.No;
        for (var i = 0; i < 2; i++) shelter.Tick(0.75);
        Assert.Equal([(Horse, PetOrder.Stay), (Horse, PetOrder.Follow)], _world.Orders);
        // Down again, they jump about: that is a jump like any other.
        _world.Air = OwnerAir.Falls;
        for (var i = 0; i < 5; i++) shelter.Tick(0.75);
        Assert.Equal(2, _world.Orders.Count);
        Assert.False(shelter.WaitsOutside(body.Pet));
    }

    [Fact]
    public void ARoofAndTheAirWorkTogether()
    {
        var (shelter, body) = Follower();
        _world.Air = OwnerAir.Flies;
        _world.Roof = null;
        for (var i = 0; i < 2; i++) shelter.Tick(0.75);
        Assert.Equal([(Horse, PetOrder.Stay)], _world.Orders);
        // They land in a doorway and go in: it goes on waiting.
        (_world.Air, _world.Roof) = (OwnerAir.No, true);
        for (var i = 0; i < 5; i++) shelter.Tick(0.75);
        Assert.Single(_world.Orders);
        // One of the two can't be told: nothing changes, and it isn't called back into a house.
        (_world.Air, _world.Roof) = (null, false);
        for (var i = 0; i < 5; i++) shelter.Tick(0.75);
        (_world.Air, _world.Roof) = (OwnerAir.No, null);
        for (var i = 0; i < 5; i++) shelter.Tick(0.75);
        Assert.Single(_world.Orders);
        Assert.True(shelter.WaitsOutside(body.Pet));
        _world.Roof = false;
        for (var i = 0; i < 2; i++) shelter.Tick(0.75);
        Assert.Equal([(Horse, PetOrder.Stay), (Horse, PetOrder.Follow)], _world.Orders);
    }

    [Fact]
    public void WhoTakesOffFromTheRoofOfTheHouseItWaitsAtIsWaitedForUntilTheyAreDown()
    {
        var (shelter, _) = Follower();
        _world.Roof = true;
        for (var i = 0; i < 2; i++) shelter.Tick(0.75);
        (_world.Roof, _world.Air) = (false, OwnerAir.Flies);
        for (var i = 0; i < 3; i++) shelter.Tick(0.75);
        _world.Air = OwnerAir.Falls;
        for (var i = 0; i < 4; i++) shelter.Tick(0.75);
        Assert.Equal([(Horse, PetOrder.Stay)], _world.Orders);
    }

    [Fact]
    public void WhatItsOwnerSaysFromTheAirCounts()
    {
        var (shelter, body) = Follower();
        _world.Air = OwnerAir.Flies;
        for (var i = 0; i < 2; i++) shelter.Tick(0.75);
        // Whistled for from up there: it is on its way for a moment, then waits below them again.
        _world.CurrentOrder = PetOrder.Follow;
        shelter.Tick(0.75);
        Assert.Single(_world.Orders);
        shelter.Tick(0.75);
        Assert.Equal([(Horse, PetOrder.Stay), (Horse, PetOrder.Stay)], _world.Orders);
        Assert.True(shelter.WaitsOutside(body.Pet));
        // "Wait here", said in the air, holds on the ground too.
        shelter.Forget(body.Pet);
        _world.Air = OwnerAir.No;
        for (var i = 0; i < 5; i++) shelter.Tick(0.75);
        Assert.Equal(2, _world.Orders.Count);
        Assert.Equal(PetOrder.Stay, _world.CurrentOrder);
    }

    [Fact]
    public void AnOrderThatWasSkippedIsGivenAgain()
    {
        var (shelter, body) = Follower();
        _world.Air = OwnerAir.Flies;
        _world.OrdersGetLost = true;
        for (var i = 0; i < 2; i++) shelter.Tick(0.75);
        Assert.Equal(PetOrder.Follow, _world.CurrentOrder);
        _world.OrdersGetLost = false;
        for (var i = 0; i < 2; i++) shelter.Tick(0.75);
        Assert.Equal(PetOrder.Stay, _world.CurrentOrder);

        _world.Air = OwnerAir.No;
        _world.OrdersGetLost = true;
        for (var i = 0; i < 2; i++) shelter.Tick(0.75);
        // Still standing for the mod's reason alone: the window goes on saying that it follows.
        Assert.Equal(PetOrder.Stay, _world.CurrentOrder);
        Assert.True(shelter.WaitsOutside(body.Pet));
        _world.OrdersGetLost = false;
        shelter.Tick(0.75);
        Assert.Equal(PetOrder.Follow, _world.CurrentOrder);
        Assert.False(shelter.WaitsOutside(body.Pet));
    }
}
