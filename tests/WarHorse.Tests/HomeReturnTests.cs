// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class HomeReturnTests
{
    private sealed class FakeReturnHost : IHomeReturnHost
    {
        public bool Ready { get; set; } = true;
        public HorseRules Rules { get; set; } = new();
        public List<EntityId> Players { get; } = [];
        public Dictionary<EntityId, WorldPosition> Positions { get; } = [];
        public Dictionary<EntityId, List<OutMountRef>> Mounts { get; } = [];
        public List<(EntityId Player, OutMountRef Mount)> SentHome { get; } = [];
        public List<(EntityId Player, StableReply Reply)> Told { get; } = [];
        public TaskCompletionSource<bool>? PendingSend { get; set; }

        public IEnumerable<EntityId> InGamePlayers => Players;
        public WorldPosition? PositionOf(EntityId entity) => Positions.TryGetValue(entity, out var p) ? p : null;
        public IReadOnlyList<OutMountRef> OutMountsOf(EntityId player) => Mounts.GetValueOrDefault(player, []);

        public Task<bool> SendMountHomeAsync(EntityId player, OutMountRef mount)
        {
            SentHome.Add((player, mount));
            if (PendingSend is { } pending) return pending.Task;
            Mounts.GetValueOrDefault(player)?.RemoveAll(m => m.Body == mount.Body);
            return Task.FromResult(true);
        }

        public void Tell(EntityId player, StableReply reply) => Told.Add((player, reply));
    }

    [Fact]
    public void OffSettingNeverSendsLeftBehindMountHome()
    {
        var host = new FakeReturnHost { Rules = new HorseRules { MountsGoHomeByThemselves = false } };
        var alice = new EntityId(10);
        var horseBody = new EntityId(501);
        host.Players.Add(alice);
        host.Positions[alice] = new WorldPosition(500, 0, 0);
        host.Mounts[alice] = [new OutMountRef(horseBody, Guid.NewGuid(), false, Mounts.Default, "Ember", new WorldPosition(0, 0, 0), false, false)];

        var hr = new HomeReturn(host);
        for (var i = 0; i < 120; i++) hr.Tick(1.0);

        Assert.Empty(host.SentHome);
        Assert.False(hr.IsReturning(horseBody));
    }

    [Fact]
    public void MountBeyondDistanceForOneMinuteGoesHomeAndPausesDrainOnTheWay()
    {
        var host = new FakeReturnHost { Rules = new HorseRules { MountsGoHomeByThemselves = true, CareLeaveHomeMeters = 150 } };
        var alice = new EntityId(10);
        var horseBody = new EntityId(501);
        host.Players.Add(alice);
        host.Positions[alice] = new WorldPosition(100, 0, 0);
        host.Mounts[alice] = [new OutMountRef(horseBody, Guid.NewGuid(), false, Mounts.Default, "Ember", new WorldPosition(0, 0, 0), false, false)];

        var hr = new HomeReturn(host);
        // Within 150 m -> "with you", never leaves!
        for (var i = 0; i < 90; i++) hr.Tick(1.0);
        Assert.Empty(host.SentHome);
        Assert.False(hr.IsReturning(horseBody));

        // Owner walks/teleports 200 m away -> returning pauses drain immediately, sends home at 60 s!
        host.Positions[alice] = new WorldPosition(200, 0, 0);
        for (var i = 0; i < 30; i++) hr.Tick(1.0);
        Assert.True(hr.IsReturning(horseBody));
        Assert.Empty(host.SentHome);

        // Come back within 150 m -> timer resets!
        host.Positions[alice] = new WorldPosition(100, 0, 0);
        hr.Tick(1.0);
        Assert.False(hr.IsReturning(horseBody));

        // Leave 200 m away for full 60 s -> goes home and tells owner!
        host.Positions[alice] = new WorldPosition(200, 0, 0);
        for (var i = 0; i < 59; i++) hr.Tick(1.0);
        Assert.Empty(host.SentHome);
        hr.Tick(1.0);
        Assert.Single(host.SentHome);
        Assert.Contains(host.Told, t => t.Player == alice && t.Reply.Key == "care/went-home");
    }

    [Theory]
    [InlineData("Cinder", "Cinder")]
    [InlineData(null, "Your dragon")]
    public void CustomDistanceSettingAndDragonAutoReturnWork(string? name, string shown)
    {
        var host = new FakeReturnHost { Rules = new HorseRules { MountsGoHomeByThemselves = true, CareLeaveHomeMeters = 75 } };
        var alice = new EntityId(10);
        var dragonBody = new EntityId(601);
        host.Players.Add(alice);
        host.Positions[alice] = new WorldPosition(90, 0, 0);
        host.Mounts[alice] = [new OutMountRef(dragonBody, Guid.NewGuid(), true, null, name, new WorldPosition(0, 0, 0), false, false)];

        var hr = new HomeReturn(host);
        for (var i = 0; i < 60; i++) hr.Tick(1.0);

        Assert.Single(host.SentHome);
        Assert.True(host.SentHome[0].Mount.IsDragon);
        Assert.Equal($"{shown} went home.", Assert.Single(host.Told).Reply.For(EntityId.None));
    }

    [Fact]
    public void ResetIgnoresStaleInFlightSendHomeAndSwitchingOffClearsCountdown()
    {
        var host = new FakeReturnHost { Rules = new HorseRules { MountsGoHomeByThemselves = true, CareLeaveHomeMeters = 100 } };
        var alice = new EntityId(10);
        var horseBody = new EntityId(501);
        host.Players.Add(alice);
        host.Positions[alice] = new WorldPosition(200, 0, 0);
        host.Mounts[alice] = [new OutMountRef(horseBody, Guid.NewGuid(), false, Mounts.Default, "Ember", new WorldPosition(0, 0, 0), false, false)];

        var hr = new HomeReturn(host);
        for (var i = 0; i < 20; i++) hr.Tick(1.0);
        Assert.True(hr.IsReturning(horseBody));

        // Switching off immediately clears returning state so care resumes normally!
        host.Rules.MountsGoHomeByThemselves = false;
        hr.Tick(1.0);
        Assert.False(hr.IsReturning(horseBody));

        // Re-enable and start an in-flight SendHomeAsync, then Reset() before it completes -> must NOT tell player!
        host.Rules.MountsGoHomeByThemselves = true;
        host.PendingSend = new TaskCompletionSource<bool>();
        for (var i = 0; i < 60; i++) hr.Tick(1.0);
        Assert.Single(host.SentHome);
        hr.Reset();
        host.PendingSend.SetResult(true);
        Assert.Empty(host.Told);
        Assert.False(hr.IsReturning(horseBody));
    }

    [Fact]
    public void AReusedBodyStartsANewMinuteEvenWithTheSameOwner()
    {
        var host = new FakeReturnHost { Rules = new HorseRules { MountsGoHomeByThemselves = true } };
        var owner = new EntityId(10);
        host.Players.Add(owner);
        host.Positions[owner] = new(151, 0, 0);
        var first = new OutMountRef(new(5), Guid.NewGuid(), false, Mounts.Default, null, default, false, false);
        host.Mounts[owner] = [first];
        var life = new HomeReturn(host);
        for (var i = 0; i < 59; i++) life.Tick(1);
        host.Mounts[owner] = [first with { MountId = Guid.NewGuid() }];
        life.Tick(1);
        Assert.Empty(host.SentHome);
    }

    [Fact]
    public void TheServerMayShortenTheReturnDelayWhileAMountIsAway()
    {
        var host = new FakeReturnHost();
        var player = new EntityId(7);
        host.Players.Add(player);
        host.Positions[player] = new(151, 0, 0);
        host.Mounts[player] = [new(new(15), Guid.NewGuid(), false, Mounts.Default, null, default, false, false)];
        var life = new HomeReturn(host);
        for (var i = 0; i < 19; i++) life.Tick(1);
        host.Rules = new HorseRules(new HorseSettings { Care = System.Text.Json.JsonSerializer.Deserialize<CareSettings>(
            """{"SecondsBeforeGoingHome":20}""")! });
        life.Tick(1);
        Assert.Single(host.SentHome);
    }

    internal sealed class DragonReturnHost(FakeOwn game, EntityId player) : IHomeReturnHost
    {
        public bool Ready { get; set; } = true;
        public HorseRules Rules => game.Rule;
        public List<(EntityId Player, StableReply Reply)> Told { get; } = [];
        public IEnumerable<EntityId> InGamePlayers => game.TooFar ? [] : [player];

        public WorldPosition? PositionOf(EntityId entity) =>
            entity == player ? game.PlaceOf(player)?.At
            : game.Bodies.TryGetValue(entity, out var body) && !body.Gone ? FakeOwn.World(body.Feet) : null;

        public IReadOnlyList<OutMountRef> OutMountsOf(EntityId p)
        {
            if (p != player || game.All.RideOf(p) is not { Borrowed: false, CanLeaveAlone: true } ride || ride.Body.IsNone)
                return [];
            if (PositionOf(ride.Body) is not { } pos) return [];
            var dragon = game.StallOf(p)?.Chosen;
            return [new OutMountRef(ride.Body, dragon?.Id ?? Guid.Empty, IsDragon: true, null, dragon?.Name, pos, ride.Carries, IsDowned: false)];
        }

        public Task<bool> SendMountHomeAsync(EntityId p, OutMountRef mount)
        {
            if (!Ready || !Rules.MountsGoHomeByThemselves || p != player) return Task.FromResult(false);
            if (game.All.RideOf(p) is not { Borrowed: false, CanLeaveAlone: true } ride || ride.Body != mount.Body)
                return Task.FromResult(false);
            return Task.FromResult(game.All.Home(p).Ok);
        }

        public void Tell(EntityId p, StableReply reply) => Told.Add((p, reply));
    }

    internal static void StepBoth(FakeOwn game, HomeReturn homeReturn, double seconds)
    {
        for (var end = game.Clock + seconds; game.Clock < end - 1e-9;)
        {
            var before = game.Clock;
            game.Run(game.Step);
            homeReturn.Tick(game.Clock - before);
        }
    }

    private static FakeOwn WaitingOwnedDragon(string name, HorseRules? rules = null)
    {
        var game = new FakeOwn();
        if (rules is not null) game.Rule = rules;
        Assert.True(game.All.Give(FakeOwn.Ann, "b").Ok);
        var dragon = game.StallOf(FakeOwn.Ann)!.Chosen!;
        dragon.Name = name;
        Assert.True(game.All.Call(FakeOwn.Ann).Ok);
        game.Run(90, () => game.All.RideOf(FakeOwn.Ann)?.Phase == OwnPhase.Waits);
        Assert.Equal(OwnPhase.Waits, game.Ride.Phase);
        Assert.True(game.All.Order(FakeOwn.Ann, stay: true)!.Value.Ok);
        return game;
    }

    [Fact]
    public void WaitingOwnedDragonHonorsAutoReturnSwitchDistanceDelayAndNotification()
    {
        var game = WaitingOwnedDragon("Cinder", new HorseRules { MountsNeedCare = false, MountsGoHomeByThemselves = false });
        var host = new DragonReturnHost(game, FakeOwn.Ann);
        var hr = new HomeReturn(host);
        var feet = game.Dragon.Feet;
        var body = game.Ride.Body;
        var dragon = game.Dragon;

        // Auto-return off: stays waiting at 90 m and 200 m well past both the old 5 s timer and the 60 s delay.
        game.AnnAt = feet + new Vector3(90, 0, 0);
        StepBoth(game, hr, 70);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None, false), (game.Ride.Phase, game.Ride.End, hr.IsReturning(body)));
        Assert.Empty(game.Lines);
        Assert.Empty(host.Told);

        game.AnnAt = feet + new Vector3(200, 0, 0);
        StepBoth(game, hr, 70);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None, false), (game.Ride.Phase, game.Ride.End, hr.IsReturning(body)));
        Assert.Empty(game.Lines);
        Assert.Empty(host.Told);

        // Auto-return on with default 150 m / 60 s: stays waiting at 90 m.
        game.Rule.MountsGoHomeByThemselves = true;
        game.AnnAt = feet + new Vector3(90, 0, 0);
        StepBoth(game, hr, 70);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None, false), (game.Ride.Phase, game.Ride.End, hr.IsReturning(body)));
        Assert.Empty(game.Lines);
        Assert.Empty(host.Told);

        // Beyond 150 m: waits for the full 60 s delay (not 5 s), pauses drain on the way, then sends home with care/went-home.
        game.AnnAt = feet + new Vector3(160, 0, 0);
        StepBoth(game, hr, 10);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None, true), (game.Ride.Phase, game.Ride.End, hr.IsReturning(body)));
        Assert.Empty(game.Lines);
        Assert.Empty(host.Told);

        StepBoth(game, hr, 48);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None, true), (game.Ride.Phase, game.Ride.End, hr.IsReturning(body)));
        Assert.Empty(host.Told);

        StepBoth(game, hr, 4);
        Assert.Equal((OwnPhase.Goes, OwnEnd.Sent), (game.Ride.Phase, game.Ride.End));
        var told = Assert.Single(host.Told);
        Assert.Equal((FakeOwn.Ann, "care/went-home", (object?)"Cinder"), (told.Player, told.Reply.Key, told.Reply.Args[0]));
        Assert.Empty(game.Lines);

        // She takes off, flies away, clears the prompt, and can be called again.
        StepBoth(game, hr, 8);
        Assert.True(dragon.At.Y > 20 && !dragon.Gone, $"{dragon.At.Y}");
        StepBoth(game, hr, OwnNumbers.LeavesFor + 5);
        Assert.Equal((0, true), (game.All.Out, dragon.Gone));
        Assert.Null(game.Prompt);
        game.AnnAt = default;
        Assert.True(game.All.Call(FakeOwn.Ann).Ok);
    }

    [Fact]
    public void WaitingOwnedDragonHonorsCustomDistanceAndDelay()
    {
        var rules = new HorseRules(new HorseSettings
        {
            Care = new CareSettings
            {
                MountsNeedCare = false,
                MountsGoHomeByThemselves = true,
                HowFarYouCanLeaveIt = 75,
                SecondsBeforeGoingHome = 20,
            },
        });
        var game = WaitingOwnedDragon("Ember", rules);
        var host = new DragonReturnHost(game, FakeOwn.Ann);
        var hr = new HomeReturn(host);
        var feet = game.Dragon.Feet;
        var body = game.Ride.Body;

        // Within 75 m: stays waiting.
        game.AnnAt = feet + new Vector3(60, 0, 0);
        StepBoth(game, hr, 30);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None, false), (game.Ride.Phase, game.Ride.End, hr.IsReturning(body)));

        // At 90 m: does not leave after 5 s; returning within 75 m resets the countdown.
        game.AnnAt = feet + new Vector3(90, 0, 0);
        StepBoth(game, hr, 10);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None, true), (game.Ride.Phase, game.Ride.End, hr.IsReturning(body)));
        Assert.Empty(game.Lines);
        Assert.Empty(host.Told);

        game.AnnAt = feet + new Vector3(60, 0, 0);
        StepBoth(game, hr, 2);
        Assert.False(hr.IsReturning(body));

        // Leave 90 m away again for the configured 20 s delay.
        game.AnnAt = feet + new Vector3(90, 0, 0);
        StepBoth(game, hr, 18);
        Assert.Equal((OwnPhase.Waits, OwnEnd.None, true), (game.Ride.Phase, game.Ride.End, hr.IsReturning(body)));
        Assert.Empty(host.Told);

        StepBoth(game, hr, 4);
        Assert.Equal((OwnPhase.Goes, OwnEnd.Sent), (game.Ride.Phase, game.Ride.End));
        var told = Assert.Single(host.Told);
        Assert.Equal((FakeOwn.Ann, "care/went-home", (object?)"Ember"), (told.Player, told.Reply.Key, told.Reply.Args[0]));
        Assert.Empty(game.Lines);
    }
}
