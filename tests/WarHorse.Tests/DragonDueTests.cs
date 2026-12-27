// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the world keeps of its dragons, and who is visited when.</summary>
public sealed class DragonDueTests
{
    private static readonly Flat Here = new(3000, 4000);

    private sealed class World
    {
        internal readonly WildDragonsRecord Record = new();
        internal readonly DragonBook Book;
        internal readonly DragonDue Due;
        internal DragonRules Rules = new();
        internal readonly List<DragonWatcher> Players = [];
        internal double Hours;

        internal World(ulong seed = 7, WildDragonsRecord? record = null)
        {
            Record = record ?? Record;
            Book = new(Record, seed);
            Due = new(Book, () => Rules);
        }

        /// <summary>Plays until a dragon comes, at most so long.</summary>
        internal DragonCall? Play(double hours, double step = 1)
        {
            for (var t = 0.0; t < hours * 3600; t += step)
            {
                Hours += step / 3600;
                if (Due.Step(step, Players) is { } call) return call;
            }
            return null;
        }

        /// <summary>A visit that everybody at a place has seen.</summary>
        internal void Visit(DragonEnd? end = DragonEnd.Flew, double health = 1, params string[] saw)
        {
            Due.Saw([.. saw.Select((s, i) => new DragonVisitor(new EntityId((uint)i + 1), s, default))], default);
            Due.Over(end, Here, health);
        }
    }

    [Theory]
    [InlineData(false, DragonNumbers.RareLeast, DragonNumbers.RareMost)]
    [InlineData(true, DragonNumbers.OftenLeast, DragonNumbers.OftenMost)]
    public void ASightingComesAfterTheHoursTheSettingSays(bool often, double least, double most)
    {
        List<double> waits = [];
        var world = new World { Rules = new() { Amount = often ? WildDragonsAmount.Often : WildDragonsAmount.Rare } };
        world.Players.Add(new("ada", Here, true));
        for (var i = 0; i < 12; i++)
        {
            var from = world.Hours;
            var call = world.Play(5, 5);
            Assert.NotNull(call);
            Assert.Equal("ada", call.Character);
            waits.Add(world.Hours - from);
            world.Visit(saw: "ada");
        }
        // And the way there: at most 3 km at 20 m/s, or another place it was just at.
        Assert.All(waits, w => Assert.InRange(w, least, most + 0.1));
        Assert.True(waits.Max() - waits.Min() > (most - least) / 4, "always the same wait");
    }

    [Fact]
    public void OnlyTimeInDragonCountryCounts()
    {
        var world = new World();
        world.Players.Add(new("ada", Here, false));
        Assert.Null(world.Play(20, 30));
        Assert.Equal(0, world.Book.Met("ada").Waited);
        world.Players[0] = new("ada", Here, true);
        Assert.NotNull(world.Play(4, 5));
    }

    [Fact]
    public void WithoutPlayersTheWorldStandsStill()
    {
        var world = new World();
        world.Players.Add(new("ada", Here, true));
        world.Play(0.5, 5);
        var before = JsonSerializer.Serialize(world.Record);
        world.Players.Clear();
        Assert.Null(world.Play(50, 60));
        Assert.Equal(before, JsonSerializer.Serialize(world.Record));
    }

    [Theory]
    [InlineData(true, 120, 80, true)]
    [InlineData(false, 0, 500, false)]
    [InlineData(true, 121, 500, false)]
    [InlineData(true, 0, 79, false)]
    public void DragonCountryIsOpenSkyNearTheShroudAndAwayFromBases(bool sky, double shroud, double fromBase, bool country) =>
        Assert.Equal(country, DragonDue.IsCountry(sky, shroud, fromBase));

    [Fact]
    public void WhoeverHasWaitedLongestOverTheirTimeIsVisited()
    {
        var world = new World();
        world.Book.Met("ada").Waited = 3.1;
        world.Book.Met("bo").Waited = 8;
        world.Players.AddRange([new("ada", Here, true), new("bo", new(-5000, 200), true)]);
        Assert.Equal("bo", world.Play(1)?.Character);
        // And whoever isn't out there has their turn later.
        world.Visit(saw: "bo");
        world.Book.Met("bo").Waited = 9;
        world.Players[1] = world.Players[1] with { InCountry = false };
        Assert.Equal("ada", world.Play(1)?.Character);
    }

    [Fact]
    public void OnlyOneIsInTheAirAndTheNextOneComesLater()
    {
        var world = new World();
        foreach (var name in new[] { "ada", "bo" }) world.Book.Met(name).Waited = 9;
        world.Players.AddRange([new("ada", Here, true), new("bo", new(-5000, 200), true)]);
        var first = world.Play(1)!;
        Assert.Equal(first.Name, world.Due.InTheAir);
        Assert.Null(world.Play(2, 5));
        world.Visit(saw: first.Character);
        var from = world.Hours;
        var second = world.Play(2)!;
        Assert.NotEqual(first.Character, second.Character);
        Assert.True(world.Hours - from >= DragonNumbers.BetweenVisits);
    }

    [Fact]
    public void EverybodyNearAVisitHasSeenItOnce()
    {
        var world = new World();
        foreach (var name in new[] { "ada", "bo", "cy" }) world.Book.Met(name).Waited = 9;
        world.Players.Add(new("ada", Here, true));
        Assert.NotNull(world.Play(1));
        DragonVisitor[] there = [new(new(1), "ada", new(10, 0, 0)), new(new(2), "bo", new(0, 40, 99)), new(new(3), "cy", new(101, 0, 0))];
        world.Due.Saw(there, default);
        Assert.Equal((0.0, 0.0, 9.0), (world.Book.Met("ada").Waited, world.Book.Met("bo").Waited, world.Book.Met("cy").Waited));
        // The same visit later: what they have waited since stays.
        world.Book.Met("ada").Waited = 0.01;
        world.Due.Saw(there, default);
        Assert.Equal(0.01, world.Book.Met("ada").Waited);
    }

    /// <summary>One that could come down nowhere was hardly a visit: whoever has seen it waits half as long for the next.</summary>
    [Theory]
    [InlineData(WildDragonsAmount.Rare)]
    [InlineData(WildDragonsAmount.Often)]
    public void AfterOneWithoutAWayDownTheNextComesInHalfTheTime(WildDragonsAmount amount)
    {
        var book = new DragonBook(new(), 5);
        book.Saw("p");
        var all = -book.Over("p", amount);
        book.Soon("p", amount);
        Assert.Equal(all / 2, -book.Over("p", amount), 1e-9);
        // Switched off, nobody waits for anything.
        book.Soon("p", WildDragonsAmount.Off);
        Assert.Equal(all / 2, -book.Over("p", amount), 1e-9);
    }

    [Fact]
    public void ItComesFromWhereItWasAndNoFasterThanItFlies()
    {
        var world = new World();
        world.Book.Met("ada").Waited = 9;
        (world.Record.Dragons["a"].X, world.Record.Dragons["a"].Z, world.Record.Dragons["a"].Placed) = (Here.X + 2000, Here.Z, true);
        (world.Record.Dragons["b"].X, world.Record.Dragons["b"].Z, world.Record.Dragons["b"].Placed) = (Here.X - 9000, Here.Z, true);
        world.Players.Add(new("ada", Here, true));
        var call = world.Play(1)!;
        Assert.Equal("a", call.Name);
        Assert.Equal(90, call.FromYaw, 1.0);
        Assert.InRange(world.Hours * 3600, 1800 / DragonNumbers.Travels - 1, 2000 / DragonNumbers.Travels + 2);
    }

    [Fact]
    public void AwayItHealsAndComesOnlyWhenItIsWellAgain()
    {
        var world = new World();
        world.Record.Dragons["a"].Health = world.Record.Dragons["b"].Health = 0.2;
        world.Book.Met("ada").Waited = 9;
        world.Players.Add(new("ada", Here, true));
        var call = world.Play(10, 5)!;
        Assert.InRange(world.Hours, 5, 5.2);
        Assert.InRange(call.Health, DragonNumbers.ComesFrom, 0.62);
        // Its wounds of the visit stay with it.
        world.Visit(health: 0.35, saw: "ada");
        Assert.Equal(0.35, world.Record.Dragons[call.Name].Health);
    }

    [Fact]
    public void ADeadOneIsAwayForTwentyHoursOfPlayAndTheOtherOneComesInstead()
    {
        var world = new World();
        world.Players.Add(new("ada", Here, true));
        world.Book.Met("ada").Waited = 9;
        var dead = world.Play(1)!.Name;
        world.Visit(DragonEnd.Beaten, 0, "ada");
        var died = world.Hours;
        Assert.False(world.Book.Alive(dead));
        while (world.Hours < died + 19.8)
        {
            if (world.Play(0.1, 5) is not { } call) continue;
            Assert.NotEqual(dead, call.Name);
            world.Visit(saw: "ada");
            // However much nearer the dead one would be.
            (world.Book.Dragon(call.Name).X, world.Book.Dragon(dead).X, world.Book.Dragon(dead).Z) = (Here.X + 9000, Here.X, Here.Z);
        }
        world.Players[0] = world.Players[0] with { InCountry = false };
        world.Play(0.5, 5);
        Assert.True(world.Book.Alive(dead));
        Assert.Equal(1, world.Book.Dragon(dead).Health);
    }

    /// <summary>It is dead from the last hit on, and what is heard of its body after that changes nothing.</summary>
    [Fact]
    public void OneThatIsBeatenIsDeadBeforeItsBodyIsGoneAndDiesOnce()
    {
        var world = new World();
        world.Players.Add(new("ada", Here, true));
        world.Book.Met("ada").Waited = 9;
        var dead = world.Play(1)!.Name;
        world.Due.Beaten();
        var until = world.Book.Dragon(dead).DeadUntil;
        Assert.Equal(world.Book.Hours + 20, until, 6);
        world.Play(0.02, 5);
        world.Due.Beaten();
        world.Due.Keep(Here, 0.001);
        world.Due.Over(DragonEnd.Beaten, Here, 0.001);
        Assert.Equal((until, 1.0), (world.Book.Dragon(dead).DeadUntil, world.Book.Dragon(dead).Health));
        Assert.Null(world.Due.InTheAir);
    }

    [Fact]
    public void HowLongADeadOneIsAwayIsOneNumber()
    {
        var world = new World { Rules = new() { BackAfter = 2 } };
        world.Players.Add(new("ada", Here, true));
        world.Book.Met("ada").Waited = 9;
        var dead = world.Play(1)!.Name;
        world.Visit(DragonEnd.Beaten, 0, "ada");
        Assert.Equal(world.Book.Hours + 2, world.Book.Dragon(dead).DeadUntil, 6);
    }

    [Fact]
    public void SwitchedOffNobodyIsVisitedAndOftenCountsWhatWasWaited()
    {
        var world = new World { Rules = new() { Amount = WildDragonsAmount.Off } };
        world.Players.Add(new("ada", Here, true));
        Assert.Null(world.Play(6, 30));
        world.Rules = new() { Amount = WildDragonsAmount.Often };
        Assert.NotNull(world.Play(0.2, 5));
    }

    [Fact]
    public void ABodyThatCouldNotBeMadeCostsNobodyTheirTurn()
    {
        var world = new World();
        world.Players.Add(new("ada", Here, true));
        world.Book.Met("ada").Waited = 9;
        Assert.NotNull(world.Play(1));
        world.Due.Over(null, Here, 1);
        Assert.Null(world.Due.InTheAir);
        var from = world.Hours;
        Assert.NotNull(world.Play(1));
        Assert.InRange(world.Hours - from, DragonNumbers.BetweenVisits, DragonNumbers.BetweenVisits + 0.05);
    }

    [Fact]
    public void AnHourOfTheirOwnPlayIsPeace()
    {
        var world = new World();
        Assert.False(world.Book.InPeace("ada"));
        world.Book.Hunts("ada");
        Assert.True(world.Book.InPeace("ada"));
        world.Players.Add(new("bo", Here, false));
        world.Play(3, 30);
        Assert.True(world.Book.InPeace("ada"));
        world.Players[0] = new("ada", Here, false);
        world.Play(0.9, 30);
        Assert.True(world.Book.InPeace("ada"));
        world.Play(0.2, 30);
        Assert.False(world.Book.InPeace("ada"));
    }

    [Fact]
    public void TheRecordComesBackAsItWasSaved()
    {
        var world = new World();
        world.Players.Add(new("ada", Here, true));
        world.Play(1.5, 5);
        world.Book.Hunts("ada");
        world.Record.Dragons["b"].Health = 0.4;
        var saved = JsonSerializer.Serialize(world.Record);
        var again = new World(99, JsonSerializer.Deserialize<WildDragonsRecord>(saved));
        Assert.Equal(saved, JsonSerializer.Serialize(again.Record));
        Assert.True(again.Book.InPeace("ada"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"Dragons":null,"Players":null}""")]
    [InlineData("""{"Dragons":{"a":null,"c":{"Health":1}},"Players":{"ada":null}}""")]
    [InlineData("""{"Dragons":{"a":{"Health":-4},"b":{"Health":7}}}""")]
    public void ARecordWithHolesStillWorks(string saved)
    {
        var world = new World(3, JsonSerializer.Deserialize<WildDragonsRecord>(saved));
        world.Players.Add(new("ada", Here, true));
        world.Play(0.1, 5);
        Assert.All(DragonBook.Names, n => Assert.InRange(world.Book.Dragon(n).Health, 0, 1));
        Assert.True(world.Book.Met("ada").Waited > 0);
    }
}
