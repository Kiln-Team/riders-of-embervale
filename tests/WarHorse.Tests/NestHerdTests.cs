// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class NestHerdTests
{
    private const string Gold = "gryphon-gold", Storm = "gryphon-storm";

    [Fact]
    public void ANestHasOneCoatForGoodAndOneInFourIsDark()
    {
        using var both = TwoMounts.Load();
        var mount = Mounts.Find("gryphon")!;
        Assert.Equal([Gold, Storm], mount.WildCoats);
        HerdPlan[] nests = [.. from world in Enumerable.Range(1, 20) from x in Enumerable.Range(0, 10) from z in Enumerable.Range(0, 10)
                               select HerdPlan.Of((ulong)world, new(x, z, mount.Wild!.Map))];
        Assert.InRange(nests.Count(nest => nest.Horse(0, 0, mount.WildCoats).Coat == Storm), 430, 570);
        foreach (var plan in nests.Take(60))
        {
            WildRecord record = new() { World = 5 };
            var coat = plan.Horse(0, 0, mount.WildCoats).Coat;
            HashSet<HorseGifts> gifts = [];
            for (var turn = 0; turn < 8; turn++)
            {
                // The server starts anew, and the one that was tamed last has been followed by another.
                HerdBook book = new(record);
                var deal = Assert.Single(book.Horses(plan, mount.WildCoats));
                Assert.Equal((turn, coat), (deal.Turn, deal.Coat));
                gifts.Add(deal.Gifts);
                book.Lose(plan, deal);
                Assert.Empty(book.Horses(plan, mount.WildCoats));
                for (var day = 0; day < mount.Wild!.DaysUntilNext; day++) book.Morning();
            }
            Assert.True(gifts.Count > 1); // It is another animal all the same.
        }
    }

    /// <summary>One square in sixteen, everywhere: not three nests on one mountain and none on the next.</summary>
    [Fact]
    public void NestsAreSpreadOverTheMountains()
    {
        using var both = TwoMounts.Load();
        var map = Mounts.Find("gryphon")!.Wild!.Map;
        double all = 0;
        for (var world = 1ul; world <= 20; world++)
            for (var x = 0; x < 24; x += 4)
                for (var z = 0; z < 24; z += 4)
                {
                    double[] luck = [.. Enumerable.Range(0, 16).Select(i => HerdPlan.Of(world, new(x + i % 4, z + i / 4, map)).Luck).Order()];
                    for (var i = 0; i < 16; i++) Assert.InRange(luck[i], i / 16.0, (i + 1) / 16.0);
                    all += luck.Sum();
                }
        Assert.InRange(all / (20 * 24 * 24), 0.49, 0.51);
    }

    [Fact]
    public void TheCommandBringsEitherCoat()
    {
        using var both = TwoMounts.Load();
        var mount = Mounts.Find("gryphon")!;
        HashSet<string> seen = [];
        // One in four is dark: eighty golden ones in a row don't happen.
        for (var i = 0; i < 80 && seen.Count < 2; i++)
        {
            var wild = new FakeWild { Liked = _ => 0 };
            var ann = new EntityId(16);
            double Floor(double x) => x >= 88 ? 0 : -80;
            wild.World.Floor = at => Floor(at.X);
            wild.Land = at => (Probe.Yes, new(at.X, Floor(at.X), at.Z), true);
            wild.World.GroundAt = above => (Probe.Yes, above with { Y = Floor(above.X) });
            wild.Players[ann] = new WildVisitor(ann, 5, new(104, 0, 100));
            wild.World.Places[ann] = new(104, 0, 100);
            var herds = new WildHerds(wild, wild.World, null!);
            var asked = herds.Visit(ann, -90, mount);
            for (var step = 0ul; step < 300 && !asked.IsCompleted; step++)
            {
                (wild.World.Asked, wild.Looked) = (false, 0);
                herds.Tick(new(step, 1.0 / 30));
            }
            Assert.True(asked.IsCompleted && asked.Result.Ok);
            seen.Add(Assert.Single(herds.All.Single(h => h.Life == mount.Wild).Horses).Deal.Coat);
        }
        Assert.Equal([Gold, Storm], seen.Order());
    }

    [Theory]
    [InlineData(true, Gold)]
    [InlineData(false, Gold)]
    [InlineData(false, Storm)]
    public void FromAVisitOrARecordedHomeToTheStable(bool visit, string coat)
    {
        using var both = TwoMounts.Load();
        using var moments = new Moments();
        var mount = Mounts.Find("gryphon")!;
        var life = mount.Wild!;
        var nest = life.Nests!;
        var wild = new FakeWild { Liked = _ => 0 };
        var world = wild.World;
        var ann = new EntityId(16);
        world.CanDrive = world.KnowsFeet = true;
        world.Characters[ann] = new CharacterKey(5, Guid.NewGuid());
        var plan = (from x in Enumerable.Range(1, 12) from z in Enumerable.Range(1, 12)
                    select HerdPlan.Of(wild.Notes.World, new(x, z, life.Map))).Where(p => p.Horse(0, 0, mount.WildCoats).Coat == coat).MinBy(p => p.Luck)!;
        var middle = plan.Spots().First();
        var home = new WorldPosition(middle.X, 0, middle.Z);
        var edge = middle.X - nest.Setback;
        world.Floor = at => at.X >= edge ? 0 : -80;
        wild.Land = at => (Probe.Yes, new(at.X, at.X >= edge ? 0 : -80, at.Z), true);
        world.GroundAt = above => (Probe.Yes, above with { Y = world.Floor(above) });
        world.Rules.Perching = false;
        wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        var herds = new WildHerds(wild, world, null!);
        void Put(WorldPosition at)
        {
            wild.Players[ann] = new WildVisitor(ann, 5, at with { Y = 0 });
            world.Places[ann] = at with { Y = 0 };
        }
        ulong step = 0;
        HerdHorse? One() => herds.All.FirstOrDefault(h => h.Life == life)?.Horses.FirstOrDefault();
        WildGuide? Guide() => herds.SeenBy(ann)?.Guide;
        string Notes() => $"step {step}, {One()?.At}, {Guide()}, sky {world.Sky}, {string.Join(", ", wild.Told.Select(t => t.Line.Key))}\n{string.Join(" | ", wild.Infos.Concat(world.Notes.TakeLast(8)).Concat(world.Warnings))}";
        bool Until(Func<bool> done, double most)
        {
            const double dt = 1.0 / 30;
            for (var t = 0.0; t < most && !done(); t += dt)
            {
                (world.Asked, wild.Looked) = (false, 0);
                world.Input.Current = FakeWorld.Keys(++step);
                herds.Tick(new(step, dt));
                wild.Obey(dt);
                world.StepMoves();
                world.SeatAll();
            }
            return done();
        }
        if (visit)
        {
            Put(home with { X = home.X + 12 });
            var asked = herds.Visit(ann, -90, mount);
            Assert.True(Until(() => asked.IsCompleted, 10) && asked.Result.Ok, Notes());
            Assert.Equal("admin/nest", asked.Result.Key);
        }
        else
        {
            Put(home with { X = home.X + 120 });
            wild.Notes.Found(plan.Square, home, 1, 1);
            var asked = herds.Seek(ann, world.Places[ann], mount);
            Assert.True(Until(() => asked.Then.IsCompleted, 15), Notes());
            Assert.Equal(home, wild.Pins[ann].At);
            Assert.True(Until(() => One()?.Aloft == true, 10), Notes());
            Until(() => false, 8);
            Put(home);
            Assert.True(Until(() => Guide()?.Line == "wild/nest-wait", 2), Notes());
            Assert.True(One()?.Aloft);
        }
        Put(home with { X = home.X + 6 });
        Assert.True(Until(() => Guide()?.Line == "wild/nest-meat", 90), Notes());
        var horse = One()!;
        var spot = Assert.IsType<NestMind>(horse.Play).Ledge;
        Assert.True(spot.Home.DistanceTo(home) < nest.Bite);
        Assert.True(world.Rules.RisingAir.LiftAt(spot.Over(nest.Current)) > 0);
        Assert.Contains(wild.Prints, p => p.Effect == nest.Hollow);
        Assert.Equal(3, wild.Prints.Count);
        Assert.All(wild.Prints, p => Assert.True(p.Reached(5)));
        var second = new EntityId(17);
        wild.Players[second] = new(second, 6, home with { X = home.X + 130 });
        Assert.True(Until(() => wild.Prints.Count == 3 && wild.Prints.All(p => p.Reached(5) && p.Reached(6)), 2), Notes());
        wild.Players.Remove(second);
        Put(Guide()!.Value.First!.Value);
        bool Offers(string key) => wild.Prompts.TryGetValue(horse.Body, out var prompt) && prompt.Key == key;
        Assert.True(Until(() => Offers("prompt/lay-meat"), 2), Notes());
        wild.Prompts[horse.Body].Accept(ann);
        Assert.True(Until(() => Guide()?.Line == "wild/nest-back", 6), Notes());
        Assert.Single(wild.Things);
        Put(Guide()!.Value.First!.Value);
        Assert.True(Until(() => Guide()?.Line == "wild/nest-side", 20), Notes());
        Assert.Empty(wild.Things);
        Put(Guide()!.Value.First!.Value);
        world.SeatBody = horse.Body;
        Assert.True(Until(() => Offers("prompt/get-on"), 2), Notes());
        wild.Prompts[horse.Body].Accept(ann);
        Assert.True(Until(() => Guide()?.Line == "wild/nest-out", 10), Notes());
        wild.Players.Remove(ann);
        Assert.True(Until(() => Guide()?.Line == "wild/nest-bank-left", 25), Notes());
        Assert.Equal(spot.Lip, Guide()!.Value.Second);
        Assert.True(herds.SeenBy(ann)!.Value.Rides);
        herds.Answers(ann, true);
        Assert.True(Until(() => herds.FlownBy(ann) is not null, 150), Notes());
        var first = MountainHud.JustWon(world.Rules, Assert.IsType<Flight>(herds.WonFlight(ann)));
        Assert.Equal(MountainCue.None, first.Cue); // This server has perching off.
        Assert.Empty(MountMoveModel.RowFor(mount, first));
        // A visitor's coat is anybody's guess, a recorded nest has its own. Either way they get the one they flew.
        if (!visit) Assert.Equal(coat, horse.Deal.Coat);
        Assert.Equal((ann, horse.Deal.Coat), (Assert.Single(wild.Won).Player, wild.Won[0].Horse.Coat));
        Assert.Equal(99, wild.Food);
        herds.Reset();
        Assert.Empty(wild.Prints);
        Assert.Equal(0, world.Rules.RisingAir.LiftAt(spot.Over(nest.Current)));
    }

    [Fact]
    public void OnFlatLandTheCommandSaysWhereANestCanBe()
    {
        using var both = TwoMounts.Load();
        var wild = new FakeWild { Liked = _ => 0, Land = at => (Probe.Yes, new(at.X, 0, at.Z), true) };
        var ann = new EntityId(16);
        wild.Players[ann] = new WildVisitor(ann, 5, new(100, 0, 100));
        wild.World.Places[ann] = new(100, 0, 100);
        var herds = new WildHerds(wild, wild.World, null!);
        var asked = herds.Visit(ann, 0, Mounts.Find("gryphon")!);
        for (var step = 0ul; step < 30 * (WildNumbers.VisitWaits + 1) && !asked.IsCompleted; step++)
        {
            (wild.World.Asked, wild.Looked) = (false, 0);
            herds.Tick(new(step, 1.0 / 30));
        }
        Assert.True(asked.IsCompleted);
        Assert.Equal((false, "admin/nest-no-place"), (asked.Result.Ok, asked.Result.Key));
    }
}
