// SPDX-License-Identifier: MIT
using Kiln;
using WarHorseLab;
using Xunit;

namespace WarHorse.Tests;

/// <summary>lab/WarHorseLab asks the mod by reflection: a name that changes here must change there.</summary>
public sealed class LabProbeTests
{
    private static readonly CharacterKey Owner = new(5, Guid.NewGuid());
    private static readonly EntityId Player = new(16), Horse = new(2048);

    // KitModTests loads the mod as a server does, into a context of its own. Whether that happens before these tests hangs on the order
    // xUnit picks, so here it always has.
    public LabProbeTests()
    {
        new System.Runtime.Loader.AssemblyLoadContext("another War Horse").LoadFromAssemblyPath(typeof(Stable).Assembly.Location);
        Reach.Find = static () => typeof(Stable).Assembly;
    }

    [Fact]
    public void TheProbeHearsEveryMoment()
    {
        HorseEvents.Reset();
        List<string> heard = [];
        Reach.ListenToAll((name, args) => heard.Add($"{name} {args.Length}"));
        var moment = new HorseMoment(Horse, Player, Player);
        HorseEvents.RaiseMounted(moment, null!);
        HorseEvents.RaiseGaitChanged(moment, HorseGait.Walk, HorseGait.Trot, null!);
        HorseEvents.RaiseBlowLanded(moment, HorseBlow.Kick, Horse, 0, null!);
        HorseEvents.Reset();
        Assert.Equal(["Mounted 1", "GaitChanged 3", "BlowLanded 4"], heard);
    }

    [Fact]
    public void TheProbeReadsTheHorsesState()
    {
        var state = Reach.Call(Reach.Type("Stable"), "StateOf", Player)!;
        foreach (var name in (string[])["Where", "Order", "Name", "Livery", "Health", "HealthMax", "Level", "Horse", "Rider", "Position"]) Reach.Get(state, name);
        var reply = Reach.Call(Reach.Type("Stable"), "Rename", Player, "Bella")!;
        Assert.Equal("horse/not-ready", Reach.Get(reply, "Key"));
        Assert.Equal(false, Reach.Get(reply, "Ok"));
    }

    [Fact]
    public async Task TheProbeWaitsForAnAnswer() =>
        Assert.Equal("horse/not-ready", Reach.Get((await Reach.Await(Reach.Call(Reach.Type("Stable"), "SetLivery", Player, "bay")))!, "Key"));

    [Fact]
    public void TheProbeDressesABodyAndKnowsTheStatuses()
    {
        var body = new HorseBody(Horse, Owner, default, Liveries.Default, Worn: new Worn("t1"));
        Assert.Equal("l2", Reach.Set(Reach.Get(body, "Worn")!, "Armor", "l2"));
        Assert.Equal("l2", body.Worn!.Armor);
        Assert.Equal("armor-power-l2", Reach.Call(Reach.Type("ArmorPowers"), "StatusOf", "l2"));
    }

    [Theory]
    [InlineData("Rear", "rear")]
    [InlineData("Kick", "kick")]
    public void TheProbeStartsABlowInTheRunningRide(string which, string clip)
    {
        var world = new FakeWorld { SeatBody = Horse };
        world.Characters[Player] = Owner;
        world.Places[Horse] = new(0, 0, 0);
        world.SetHealth(Horse, 500, 500);
        var herd = new Herd(world, world, world, world, world, world, world, null!);
        herd.Saddle.Offer(new HorseBody(Horse, Owner, default, Liveries.Default));
        world.Press(Player, Horse);
        world.SeatAll();
        herd.Saddle.Tick(new SaddleTick(1, 1 / 30.0));
        world.Herd = herd;

        Stable.Open(herd.Keeper);
        try
        {
            var keeper = Reach.Get(Reach.Type("Stable"), "s_keeper")!;
            var saddle = Reach.Get(Reach.Get(Reach.Get(keeper, "host")!, "Herd")!, "Saddle")!;
            var ride = Assert.Single((System.Collections.IEnumerable)Reach.Get(saddle, "Rides")!)!;
            Assert.Equal(Player, Reach.Get(ride, "Rider"));
            var blows = Reach.Get(ride, "_blows")!;
            Reach.Call(blows, "Begin", Reach.Get(Reach.Get(Reach.Horse, "Fights")!, which == "Rear" ? "Front" : "Behind"), Activator.CreateInstance(Reach.Type("RideStep")));
            Assert.Equal(true, Reach.Get(blows, "Striking"));
            Assert.Equal([clip], world.Clips.Select(c => c.Name));
        }
        finally
        {
            Stable.Reset();
            HorseEvents.Reset();
        }
    }
}
