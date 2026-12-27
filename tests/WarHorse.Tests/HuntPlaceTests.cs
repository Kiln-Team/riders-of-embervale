// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The level place that her head breaks into the ground beside it (<see cref="HuntGround.HeadFalls"/>), so that whoever finishes her can stand there.</summary>
public sealed class HuntPlaceTests
{
    /// <summary>The earth round one that lies there, as both ways to her ask the game for it.</summary>
    internal sealed class Around(Vector3 feet, Quaternion lies, FakeEarth earth) : IClimbLand
    {
        public float? Ground(Vector2 at)
        {
            var over = feet + Vector3.Transform(new(at.X, 0, at.Y), lies);
            var y = earth.High(over.X, over.Z);
            // The game is asked from 1.4 m over the plane she lies in, and 4 m down.
            if (y > over.Y + 1.4f || y < over.Y - 2.6f) return null;
            return Vector3.Transform(over with { Y = y } - feet, Quaternion.Inverse(lies)).Y;
        }
        public bool Wet(Vector3 ground) => false;
        public Probe Clear(Vector3 from, Vector3 to) => Probe.Yes;
    }

    private static readonly Vector3 s_head = new(-0.89f, 0.79f, 5.41f);
    private static WorldPosition World(Vector3 at) => new(FakeHunt.Bait.X + at.X, FakeHunt.Bait.Y + at.Y, FakeHunt.Bait.Z + at.Z);

    /// <summary>From how many of the places where one is asked to finish her there is a way to her head.</summary>
    internal static (int Yes, int Of, string Why) Finishes(FakeEarth earth, Vector3 feet, Quaternion lies)
    {
        Around land = new(feet, lies, earth);
        EntityTransform her = new(World(feet), lies, Vector3.One);
        var (yes, of, why) = (0, 0, "");
        foreach (var place in FinishPlaces.Of(her, 1, SaddleRoom.InWorld(her, s_head), p => FakeHunt.Bait.Y + earth.High((float)(p.X - FakeHunt.Bait.X), (float)(p.Z - FakeHunt.Bait.Z))))
        {
            var at = SaddleRoom.OnHorse(her, place);
            of++;
            if (land.Ground(new(at.X, at.Z)) is not { } y) why = "nobody can stand there";
            else if (FinishWay.Plan(new(at.X, y, at.Z), Quaternion.Identity, land, Slope.Of(lies), 1, out _, no => why = no) == Probe.Yes) yes++;
        }
        return (yes, of, why);
    }

    /// <summary>On how many sides of her neck somebody can stand and get on.</summary>
    internal static int Climbs(FakeEarth earth, Vector3 feet, Quaternion lies)
    {
        Around land = new(feet, lies, earth);
        return new[] { MountSide.Left, MountSide.Right }.Count(side => ClimbsOnWay.Stand(side) is var at && land.Ground(at) is { } y
            && ClimbsOnWay.Plan(lies: true, new(at.X, y, at.Y), Quaternion.Identity, land, Slope.Of(lies), 1, out _) == Probe.Yes);
    }

    /// <summary>A whole fight on that land, until she sinks down dazed.</summary>
    internal static FakeHunt Beaten(string kind, int seed, out FakeEarth earth)
    {
        var land = earth = HuntGroundTests.Land(kind);
        HuntPlayer[] four = [HuntReviewTests.Keeps(11, 0.4f, 7), HuntReviewTests.Circles(12, 6), HuntReviewTests.Keeps(13, 1, -6), HuntReviewTests.Stays(14, 14, 16)];
        var hunt = HuntReviewTests.Fights((ulong)seed, seed % 2 == 1 ? 150 : 240, 1 / 30.0, land, () => four).Hunt;
        for (var n = 0; n < 30 * 90 && hunt.Mind.Stage != HuntStage.Dazed && !hunt.Mind.Over; n++)
        {
            hunt.Health = Math.Min(hunt.Health, HuntNumbers.WeakAt + 0.0005);
            foreach (var one in four) one.Goes(hunt, land, 1 / 30.0);
            _ = hunt.Hit(four[0].Who, 0.05);
            hunt.Step();
        }
        Assert.Equal(HuntStage.Dazed, hunt.Mind.Stage);
        return hunt;
    }

    /// <summary>
    /// What a whole fight leaves of the ground kept them from her head in every second one, and she died without the scene (12-25). Since 12-26 she looks for level ground and an ordinary landing digs no hole, so she seldom lies in a
    /// crater any more: of twelve fights her place opens more ways in three, and is the only way in one. That is less than it was, and it has to stay: without it that one ends without the scene. What counts more holds for all
    /// twelve now, where one of six was let off before: everybody who is asked can finish her, and on both sides of her neck one gets on.
    /// Counted over twelve: a fight is thousands of steps, and a machine that rounds in another way (a Mac) plays another one from the same seed, with other craters.
    /// </summary>
    [Fact]
    public void AfterAWholeFightSomebodyCanFinishHerAndSomebodyCanClimbOn()
    {
        var (only, more, told, bad) = (0, 0, new List<string>(), new List<string>());
        (string Kind, int Seed)[] fights = [("even", 1), ("even", 2), ("even", 3), ("even", 4), ("rolls", 1), ("rolls", 2), ("rolls", 3), ("rolls", 12), ("humps", 1), ("humps", 2), ("humps", 5), ("humps", 13)];
        foreach (var (kind, seed) in fights)
        {
            var hunt = Beaten(kind, seed, out var earth);
            hunt.For(DragonFeel.HeadFalls - 0.1);
            var (feet, lies) = (hunt.Mind.Way!.Feet, hunt.Flown[^1].Attitude);
            var before = Finishes(earth, feet, lies).Yes;
            // It is all there before anybody is asked.
            hunt.For(HuntNumbers.Once(HuntClips.DazedIn) - DragonFeel.HeadFalls);
            Assert.True(Vector3.Distance(feet, hunt.Mind.Way.Feet) < 0.15f, $"{feet} {hunt.Mind.Way.Feet}");
            (feet, lies) = (hunt.Mind.Way.Feet, hunt.Flown[^1].Attitude);
            var (yes, of, why) = Finishes(earth, feet, lies);
            var climbs = Climbs(earth, feet, lies);
            told.Add($"{kind} {seed}: {before} before, {yes} of {of} after, {climbs} of 2 sides to climb: {why}; {hunt.Mind.Scarred!.NoPlace}");
            if (of == 0 || yes < of || climbs < 2) bad.Add(told[^1]);
            if (yes > before) more++;
            if (before == 0 && yes > 0) only++;
        }
        Assert.True(bad.Count == 0, string.Join('\n', bad));
        Assert.True(more >= 2 && only >= 1, $"her place opened more ways in {more} and was the only way in {only}\n{string.Join('\n', told)}");
    }

    /// <summary>
    /// In the game her body rests on the highest ground round it, and not on what is right under her (12-25, on the lab's server: 0.8 m over it, and all of the place came out 0.8 m too low). It goes by where the game has her: nothing is
    /// taken from under the plane she really lies in.
    /// </summary>
    [Theory, InlineData(0.4f), InlineData(0.8f)]
    public void ThePlaceIsAsHighAsTheGameHasHer(float higher)
    {
        var hunt = Beaten("even", 6, out var earth);
        hunt.Holds = _ => higher;
        hunt.For(DragonFeel.HeadFalls - 0.1);
        var (feet, lies) = (hunt.Flown[^1].Feet, hunt.Flown[^1].Attitude);
        Assert.InRange(feet.Y - hunt.Mind.Way!.Feet.Y, higher - 0.05f, higher + 0.05f);
        var middle = feet + Vector3.Transform(new(HuntGround.PlaceAt.X, 0, HuntGround.PlaceAt.Y), lies);
        earth.Rises(new(middle.X, middle.Z), 1.8f, 1.2f + higher);
        Assert.Equal(0, Finishes(earth, feet, lies).Yes);
        var rises = Vector3.Transform(Vector3.UnitY, lies) is var up ? new Vector3(-up.X, 0, -up.Z) / up.Y : default;
        Dictionary<(float X, float Z), float> before = [];
        for (var x = -8f; x <= 8; x += 0.5f)
            for (var z = -8f; z <= 8; z += 0.5f) before[(middle.X + x, middle.Z + z)] = earth.High(middle.X + x, middle.Z + z);
        hunt.For(HuntNumbers.Once(HuntClips.DazedIn) - DragonFeel.HeadFalls);
        foreach (var ((x, z), was) in before)
            if (earth.High(x, z) is var now && now < was - 0.001f)
            {
                var plane = feet.Y + rises.X * (x - feet.X) + rises.Z * (z - feet.Z);
                Assert.True(now >= plane + HuntGround.PlaceOver - 0.06f, $"{x - middle.X:0.0} {z - middle.Z:0.0}: {was - plane:0.00} to {now - plane:0.00} over her");
            }
        var (yes, of, why) = Finishes(earth, hunt.Flown[^1].Feet, hunt.Flown[^1].Attitude);
        Assert.True(yes * 2 >= of && of > 0, $"{yes} of {of}: {why}; {hunt.Mind.Scarred!.NoPlace}");
    }

    /// <summary>Thrown off, and she lies there for the last time: on other ground, and her head falls on it once more. Somebody has heaped something up there, so the game has it higher than anybody reckoned.</summary>
    [Fact]
    public void AlsoTheSecondTimeSheLiesThere()
    {
        var hunt = Beaten("even", 1, out var earth);
        hunt.For(HuntClips.DazedIn.Seconds + 0.2);
        hunt.Put(FakeHunt.Ada, hunt.Beside(3, 3));
        hunt.For(0.1);
        Assert.True(hunt.Mind.Climb(FakeHunt.Ada));
        hunt.Ridden(new(90, 200, 0), Vector3.UnitZ * 24, Quaternion.Identity);
        hunt.Put(FakeHunt.Ada, new Vector3(90, 195, 0));
        Assert.True(hunt.Mind.FallsAgain());
        hunt.Until(HuntStage.Dazed, 60);
        hunt.For(DragonFeel.HeadFalls - 0.2);
        var (feet, lies) = (hunt.Mind.Way!.Feet, hunt.Flown[^1].Attitude);
        var middle = feet + Vector3.Transform(new(HuntGround.PlaceAt.X, 0, HuntGround.PlaceAt.Y), lies);
        earth.Rises(new(middle.X, middle.Z), 1.8f, 1.2f);
        Assert.Equal(0, Finishes(earth, feet, lies).Yes);
        hunt.For(1.5);
        var (yes, of, why) = Finishes(earth, hunt.Mind.Way.Feet, hunt.Flown[^1].Attitude);
        Assert.True(yes * 2 >= of && of > 0, $"{yes} of {of}: {why}; {hunt.Mind.Scarred!.NoPlace}");
    }

    /// <summary>She lies there like that, with a bank beside her head that is so high.</summary>
    private static (FakeEarth Earth, HuntGround Ground, HuntFloor Floor) Bank(float high, float nose = 0, float bank = 0)
    {
        var rises = Rises(nose, bank);
        var earth = new FakeEarth((x, z) => rises.X * x + rises.Z * z + high * Math.Clamp((-1.6f - x) / 1.2f, 0, 1));
        var (floor, ground) = HuntGroundTests.Clearing(earth);
        return (earth, ground, floor);
    }

    private static Quaternion Lies(float nose, float bank) => DragonWay.Attitude(0, nose, bank) is var turned ? HuntWay.Level(0) * Quaternion.Normalize(turned) : default;
    private static Vector3 Rises(float nose, float bank) => Vector3.Transform(Vector3.UnitY, Lies(nose, bank)) is var up ? new Vector3(-up.X, 0, -up.Z) / up.Y : default;

    [Theory, InlineData(1.3f, 0, 0), InlineData(1.3f, 12, 0), InlineData(1.3f, -9, 10), InlineData(1.8f, 0, 0), InlineData(3, 0, 0)]
    public void OnlyWhatStandsHigherThanSheLiesGoesAndNobodyFalls(float high, float nose, float bank)
    {
        var (earth, ground, floor) = Bank(high, nose, bank);
        var lies = Lies(nose, bank);
        Assert.Equal(0, Finishes(earth, default, lies).Yes);
        var was = new Dictionary<(float, float), float>();
        for (var x = -9f; x <= 6; x += 0.5f)
            for (var z = -4f; z <= 12; z += 0.5f) was[(x, z)] = earth.High(x, z);
        var before = new Dictionary<(float, float), float>(was);
        ground.HeadFalls(default, lies, last: false);
        var steps = 0f;
        for (var i = 0; i < 40; i++)
        {
            HuntGroundTests.Run(ground, floor, 0.05);
            // All of it is there before somebody is asked, with time for the game to show it: a turn of this loop is two steps.
            if (i == 21) Assert.Equal(0, ground.Queued);
            foreach (var ((x, z), y) in before.ToArray())
            {
                var now = earth.High(x, z);
                steps = Math.Max(steps, y - now);
                before[(x, z)] = now;
            }
        }
        Assert.Null(ground.NoPlace);
        Assert.InRange(steps, 0.2f, 0.75f);
        var (yes, of, why) = Finishes(earth, default, lies);
        Assert.True(yes == of && of > 0, $"{yes} of {of}: {why}");
        var rises = Rises(nose, bank);
        foreach (var ((x, z), y) in was)
        {
            var now = earth.High(x, z);
            Assert.True(now <= y + 0.001f);
            if (now < y - 0.001f) Assert.True(now >= rises.X * x + rises.Z * z + HuntGround.PlaceOver - 0.01f, $"{x} {z}: {y:0.00} to {now:0.00}");
        }
        // A bank as high as a wall may leave an edge no higher than itself; one walks out ahead of her.
        if (high > 2) return;
        // And no side of it is steeper than one walks, but for what was there before.
        foreach (var (x, z) in was.Keys)
            foreach (var next in ((float, float)[])[(x + 0.5f, z), (x, z + 0.5f)])
                if (was.TryGetValue(next, out var other)) Assert.True(Math.Abs(before[next] - before[(x, z)]) <= Math.Max(0.55f, Math.Abs(other - was[(x, z)]) + 0.01f), $"{x} {z}: {before[(x, z)]:0.00} beside {before[next]:0.00}");
    }

    [Fact]
    public void WhereNothingStandsNothingIsTaken()
    {
        var (earth, ground, floor) = Bank(0.2f);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 2);
        Assert.Empty(earth.Cut);
        Assert.Empty(earth.Dug);
        Assert.Null(ground.NoPlace);
        Assert.Equal(0, ground.Queued);
    }

    /// <summary>Beside a hill that goes on rising the place is wider, so that it doesn't end in front of a wall.</summary>
    [Fact]
    public void ItEndsInFrontOfNoWall()
    {
        var earth = new FakeEarth(static (x, _) => Math.Clamp(0.5f * (-1.6f - x), 0, 3.5f));
        var (floor, ground) = HuntGroundTests.Clearing(earth);
        Assert.Equal(0, Finishes(earth, default, Quaternion.Identity).Yes);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 2);
        var (yes, of, why) = Finishes(earth, default, Quaternion.Identity);
        Assert.True(yes == of && of > 0, $"{yes} of {of}: {why}; {ground.NoPlace}");
        // Along the way out over the hill.
        for (var x = -14f; x < -3; x += 0.5f) Assert.InRange(earth.High(x, 5.5f) - earth.High(x + 0.5f, 5.5f), -0.01f, 0.8f);
    }

    /// <summary>
    /// Beside a hill too steep for a side that is walked up the hill stands over the place, and one walks out of it to her other sides (12-25, on the lab's server: one cut of four came, and the bank stayed 1.26 m too high). What is begun
    /// always ends as a place somebody can stand in.
    /// </summary>
    [Theory, InlineData(0.6f, 6), InlineData(0.8f, 6), InlineData(0.95f, 3.5f), InlineData(1.3f, 3.5f)]
    public void BesideASteepHillTheHillStandsOverIt(float steep, float top)
    {
        var earth = new FakeEarth((x, _) => Math.Clamp(steep * (-1.2f - x), 0, top));
        var (floor, ground) = HuntGroundTests.Clearing(earth);
        Assert.Equal(0, Finishes(earth, default, Quaternion.Identity).Yes);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 2.2);
        Assert.True(ground.NoPlace is null, ground.NoPlace);
        var (yes, of, why) = Finishes(earth, default, Quaternion.Identity);
        Assert.True(yes == of && of > 0, $"{yes} of {of}: {why}");
        Assert.True(Climbs(earth, default, Quaternion.Identity) > 0);
        // Ahead of her they walk out of it.
        for (var z = 5.5f; z < 16; z += 0.5f) Assert.InRange(earth.High(-1.2f, z), -0.01f, 0.15f);
    }

    /// <summary>Under a hill so high that the place would go too deep into it, and where everybody who walked in would be shut in afterwards, nothing is begun: not one cut comes, and the log says why.</summary>
    [Fact]
    public void WhereItWouldBeNoPlaceNothingIsBegun()
    {
        foreach (var land in (Func<float, float, float>[])[static (x, _) => Math.Clamp(1.3f * (-1.2f - x), 0, 6),
            static (x, z) => new Vector2(x + 2.9f, z - 5.5f).Length() is var off ? Math.Min(6, 0.9f + 0.9f * Math.Max(0, off - 2.5f)) : 0])
        {
            var earth = new FakeEarth(land);
            var (floor, ground) = HuntGroundTests.Clearing(earth);
            ground.HeadFalls(default, Quaternion.Identity, last: false);
            HuntGroundTests.Run(ground, floor, 2.2);
            Assert.Empty(earth.Cut);
            Assert.Equal(("no hole without a wall", 0), (ground.NoPlace, ground.Queued));
        }
    }

    /// <summary>Where the ground is too low beside her head the blow throws earth up there (12-25, on the lab's server: in 5 of 23 fights it lay 1.2 to 2.2 m under her).</summary>
    [Theory, InlineData(1.05f), InlineData(1.2f), InlineData(1.45f), InlineData(1.6f)]
    public void WhereTheGroundIsTooLowEarthIsThrownUpThere(float deep)
    {
        var (earth, ground, floor) = Hollow(deep);
        Assert.Equal(0, Finishes(earth, default, Quaternion.Identity).Yes);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 2.2);
        var (yes, of, why) = Finishes(earth, default, Quaternion.Identity);
        Assert.True(yes * 2 >= of && of > 0, $"{yes} of {of}: {why}; heaps {ground.Count.Heaps}");
        Assert.True(Climbs(earth, default, Quaternion.Identity) > 0);
        Assert.Equal((1, 0), (ground.Count.Heaps, earth.Cut.Count));
        // It stands no higher than she lies, and no higher over the land than any heap of hers.
        for (var x = -7f; x <= 1; x += 0.5f)
            for (var z = 1f; z <= 10; z += 0.5f) Assert.True(earth.High(x, z) <= Math.Max(earth.Was(x, z), 0) + 0.01f && earth.High(x, z) - earth.Was(x, z) <= HuntGround.HeapHigh + 0.01f, $"{x} {z}: {earth.High(x, z):0.00}");
    }

    /// <summary>A dip where they come to her head, or where they stand at it, and level ground between: the heap lies in the dip.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void WhereOnlyOneOfTheTwoIsInADipTheEarthLiesInThatOne(bool come)
    {
        var dip = come ? FinishWay.From.At : FinishWay.To.At;
        var earth = new FakeEarth((x, z) => -1.2f * Math.Clamp((1.1f - Vector2.Distance(new(x, z), dip)) / 0.7f, 0, 1));
        var (floor, ground) = HuntGroundTests.Clearing(earth);
        Assert.Equal(0, Finishes(earth, default, Quaternion.Identity).Yes);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 2.2);
        var (yes, of, why) = Finishes(earth, default, Quaternion.Identity);
        Assert.True(yes * 2 >= of && of > 0, $"{yes} of {of}: {why}; heaps {ground.Count.Heaps}, {ground.LeftOut()}; {ground.NoPlace}");
        Assert.Equal((1, 0, null), (ground.Count.Heaps, earth.Cut.Count, ground.NoPlace));
    }

    /// <summary>But on nobody: it waits a little for them to go. And none where the highest of them wouldn't be high enough. The log says why.</summary>
    [Fact]
    public void NobodyIsBuriedAndNoHeapIsThrownForNothing()
    {
        Vector3 there = new(-2.9f, -1.3f, 5.5f);
        var (earth, ground, floor) = Hollow(1.3f);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 2.2, there);
        Assert.Equal((0, 0, 0), (ground.Count.Heaps, earth.Cut.Count, ground.Queued));
        Assert.Equal("the ground is 1.3 m lower there than she lies, and no earth can be thrown up: somebody stands there", ground.NoPlace);
        HuntGroundTests.Run(ground, floor, 1);
        Assert.Equal(0, ground.Count.Heaps);
        (earth, ground, floor) = Hollow(1.3f);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 1, there);
        Assert.Equal(0, ground.Count.Heaps);
        HuntGroundTests.Run(ground, floor, 0.3, there + Vector3.UnitZ * 6);
        Assert.Equal((1, 0), (ground.Count.Heaps, earth.Cut.Count));
        (earth, ground, floor) = Hollow(2.4f);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 2.2);
        Assert.Equal((0, 0), (ground.Count.Heaps, earth.Cut.Count));
        Assert.Equal(0, ground.Queued);
        Assert.Equal("the ground is 2.4 m lower there than she lies, and no earth can be thrown up: it wouldn't hold", ground.NoPlace);
    }

    /// <summary>To her left the land goes down beside her neck, and stays down.</summary>
    private static (FakeEarth Earth, HuntGround Ground, HuntFloor Floor) Hollow(float deep)
    {
        var earth = new FakeEarth((x, _) => -deep * Math.Clamp((-0.8f - x) / 1.4f, 0, 1));
        var (floor, ground) = HuntGroundTests.Clearing(earth);
        return (earth, ground, floor);
    }

    /// <summary>Where nobody can tell what the land there is before somebody is asked to finish her, nothing comes any more: the ground doesn't go from under them.</summary>
    [Fact]
    public void NothingComesTooLate()
    {
        var (earth, ground, floor) = Bank(1.3f);
        var known = false;
        earth.Shroud = _ => false;
        earth.Land = _ => known ? OwnLand.Wild : OwnLand.NotYet;
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        // The prompts come then.
        var asked = HuntNumbers.Once(HuntClips.DazedIn) - DragonFeel.HeadFalls;
        Assert.InRange(asked, HuntGround.PlaceWaits + 0.35, 3);
        HuntGroundTests.Run(ground, floor, asked - 0.05);
        Assert.Equal(("nobody could tell in time what is there", 0), (ground.NoPlace, ground.Queued));
        known = true;
        HuntGroundTests.Run(ground, floor, 1);
        Assert.Empty(earth.Cut);
        Assert.Equal(0, ground.Count.Heaps);
        // Known half a second before: all the cuts of so high a bank don't fit in any more, and none is made.
        (earth, ground, floor) = Bank(3);
        known = false;
        earth.Land = _ => known ? OwnLand.Wild : OwnLand.NotYet;
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, HuntGround.PlaceWaits - 0.5);
        known = true;
        HuntGroundTests.Run(ground, floor, 1);
        Assert.Empty(earth.Cut);
        Assert.NotNull(ground.NoPlace);
    }

    [Fact]
    public void SheCanStillSinkAfterHerHeadFirstStrikes()
    {
        var hunt = Beaten("even", 6, out var earth);
        hunt.Holds = _ => 0.9f;
        hunt.For(DragonFeel.HeadFalls - 0.15);
        var (feet, lies) = (hunt.Mind.Way!.Feet, hunt.Flown[^1].Attitude);
        var middle = feet + Vector3.Transform(new(HuntGround.PlaceAt.X, 0, HuntGround.PlaceAt.Y), lies);
        earth.Rises(new(middle.X, middle.Z), 1.8f, middle.Y + 0.95f - earth.High(middle.X, middle.Z));
        hunt.For(0.2);
        hunt.Holds = _ => 0;
        hunt.For(HuntNumbers.Once(HuntClips.DazedIn) - DragonFeel.HeadFalls);
        Assert.True(hunt.Mind.MayBeClimbed);
        var high = earth.High(middle.X, middle.Z) - middle.Y;
        Assert.InRange(high, -0.1f, HuntGround.PlaceOver + 0.12f);
    }

    [Theory, InlineData(true), InlineData(false)]
    public void NoEarthIsThrownUpUnderAMountEvenWithItsOwnerAway(bool there)
    {
        var (earth, _, _) = Hollow(1.3f);
        var hunt = new FakeHunt(clearing: true, land: earth);
        hunt.Put(FakeHunt.Ada, new(10, 0, 10));
        if (there) hunt.Stable[new(2048)] = new(new(2048), new(-2.9f, -1.3f, 5.5f));
        hunt.Mind.Scarred!.HeadFalls(default, Quaternion.Identity, last: false);
        hunt.For(2);
        Assert.Equal(there ? 0 : 1, earth.Dug.Count(d => d.Heap));
    }

    [Fact]
    public void ADelayedCutChecksAgainBeforeItIsSent()
    {
        var (earth, ground, floor) = Bank(1.3f);
        HuntGroundTests.Run(ground, floor, 4);
        earth.StepMs = 0;
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        for (var n = 0; n < 30 && ground.Count.Started == 0; n++) HuntGroundTests.Run(ground, floor, 1 / 30.0);
        Assert.Equal(1, ground.Count.Started);
        Assert.Empty(earth.Cut);
        earth.Land = _ => OwnLand.Spared;
        HuntGroundTests.Run(ground, floor, 2);
        Assert.Empty(earth.Cut);
    }

    [Fact]
    public void NoTreesOrRocksFallWhenThePlaceIsProtected()
    {
        var (earth, ground, floor) = Bank(1.3f);
        earth.Destroys = FireDestroys.AlsoBases;
        earth.Land = _ => OwnLand.Theirs;
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(ground, floor, 2);
        Assert.Empty(earth.Cut);
        Assert.Empty(earth.Broke);
    }

    [Fact]
    public void ABaseBuiltBetweenCutsStopsTheNextOne()
    {
        var (earth, ground, floor) = Bank(1.8f);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        for (var n = 0; n < 30 && earth.Cut.Count == 0; n++) HuntGroundTests.Run(ground, floor, 1 / 30.0);
        Assert.Single(earth.Cut);
        earth.Land = _ => OwnLand.Theirs;
        HuntGroundTests.Run(ground, floor, 2);
        Assert.Single(earth.Cut);
        Assert.Equal("somebody's base", ground.NoPlace);
    }

    [Fact]
    public void TheWholeCutKeepsOutOfProtectedGroundEvenOnTheDownhillSide()
    {
        var (earth, ground, floor) = Bank(1.3f, 12);
        var lies = Lies(12, 0);
        var middle = Vector3.Transform(new Vector3(HuntGround.PlaceAt.X, 0, HuntGround.PlaceAt.Y), lies);
        var slope = Rises(12, 0);
        var there = middle - Vector3.Normalize(slope) * 1.9f;
        there.Y = HuntGround.PlaceFloor(there, middle + Vector3.UnitY * HuntGround.PlaceOver, 5.3f, HuntGround.PlaceHalf, slope)!.Value + 0.05f;
        Assert.True(earth.High(there.X, there.Z) > there.Y);
        earth.Wide = (at, radius) => Vector3.Distance(there, at) <= radius ? OwnLand.Spared : OwnLand.Wild;
        ground.HeadFalls(default, lies, last: false);
        HuntGroundTests.Run(ground, floor, 2);
        Assert.Empty(earth.Cut);
    }

    [Fact]
    public void TheCutDoesNotRunOnIntoThePromptOnASlowServer()
    {
        var (_, ground, floor) = Bank(3.5f);
        HuntGroundTests.Run(ground, floor, 2);
        ground.HeadFalls(default, Quaternion.Identity, last: false);
        for (var step = 0; step < 6; step++)
        {
            floor.Look();
            ground.Step(0.25, []);
        }
        Assert.Equal(0, ground.Queued);
    }

    /// <summary>In a base, beside a chest or in water it stays as it is, and the log says why.</summary>
    [Fact]
    public void ItKeepsToTheRulesOfAllHerBlows()
    {
        foreach (var (what, says) in ((Action<FakeEarth>, string)[])[(e => e.Land = _ => OwnLand.Theirs, "somebody's base"), (e => e.Land = _ => OwnLand.Spared, "land that is spared"), (e => e.Wet = _ => true, "water"),
            (e => e.Shroud = _ => true, "deadly Shroud under it")])
        {
            var (earth, ground, floor) = Bank(1.3f);
            what(earth);
            ground.HeadFalls(default, Quaternion.Identity, last: false);
            HuntGroundTests.Run(ground, floor, 2);
            Assert.Empty(earth.Cut);
            Assert.Equal((says, 0), (ground.NoPlace, ground.Queued));
        }
        var (untouched, none, about) = Bank(1.3f);
        untouched.Destroys = FireDestroys.Nothing;
        none.HeadFalls(default, Quaternion.Identity, last: false);
        HuntGroundTests.Run(none, about, 2);
        Assert.Empty(untouched.Cut);
    }
}
