// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeHunt
{
    /// <summary>What her ride has made of her by the time she throws somebody off: up there, somewhere round the bait, in the middle of a figure.</summary>
    internal void Ridden(Vector3 at, Vector3 velocity, Quaternion attitude)
    {
        (_at, _velocity, _attitude) = (at, velocity, attitude);
        _told = _sent = (velocity, attitude);
    }
}

/// <summary>She has thrown somebody off after the fight: once she comes down again, and lies there for the last time.</summary>
public sealed class HuntAgainTests
{
    private static readonly EntityId Ada = FakeHunt.Ada, Bo = FakeHunt.Bo, Cy = FakeHunt.Cy;

    /// <summary>A meadow on which anybody may build, dig and plant while she is ridden.</summary>
    private sealed class Meadow : IHuntPlace
    {
        internal Func<Vector3, double> High = static _ => 0;
        internal Func<Vector3, bool> Base = static _ => false;
        internal List<HuntSolid> Stand = [];
        private static Vector3 Off(WorldPosition at) => new((float)(at.X - FakeHunt.Bait.X), 0, (float)(at.Z - FakeHunt.Bait.Z));
        public double? Ground(WorldPosition place) => FakeHunt.Bait.Y + High(Off(place));
        public bool? Clear(WorldPosition from, WorldPosition to) => true;
        public bool? Deadly(WorldPosition feet) => false;
        public bool NearBase(WorldPosition place) => false;
        public bool Taken(WorldPosition feet) => Base(Off(feet));
        public IHuntLook Around(WorldPosition min, WorldPosition max) => new Look([.. Stand]);
        public void Blocks(in HuntSolid by) { }
        private sealed class Look(HuntSolid[] all) : IHuntLook { public IReadOnlyList<HuntSolid>? Next() => all; }
    }

    /// <summary>Beaten, climbed on by Ada, and she has just thrown them off.</summary>
    private static FakeHunt Climbed(Meadow? land = null, float yaw = 0)
    {
        var hunt = new FakeHunt(yaw, clearing: true, land: land ?? new());
        hunt.Put(Ada, hunt.At(20, 3));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(Ada);
        hunt.Until(HuntStage.Fights);
        for (var i = 0; i < 9; i++) hunt.Hit(Ada, 0.1);
        hunt.Until(HuntStage.Dazed, 5);
        hunt.Put(Ada, hunt.Beside(3, 3));
        hunt.For(HuntClips.DazedIn.Seconds + 0.1);
        Assert.True(hunt.Mind.Climb(Ada));
        return hunt;
    }

    private static FakeHunt Thrown(FakeHunt hunt, float high = 250, float bearing = 0, float speed = 24, float bank = 0, float nose = 0)
    {
        var at = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(bearing)) * 90;
        var goes = Vector3.Transform(Vector3.UnitX, HuntWay.Level(bearing + nose)) * speed;
        hunt.Ridden(at + Vector3.UnitY * high, goes, HuntWay.Level(HuntWay.YawOf(goes)) * Quaternion.CreateFromAxisAngle(-Vector3.UnitZ, bank * MathF.PI / 180));
        // They fall: high over it, and a little behind her.
        hunt.Put(Ada, at + Vector3.UnitY * (high - 5));
        hunt.Flown.Clear();
        hunt.Signs.Clear();
        hunt.Moments.Clear();
        hunt.News.Clear();
        Assert.True(hunt.Mind.FallsAgain());
        return hunt;
    }

    /// <summary>From wherever and however she threw them off: she lies there within 20 s, has come down as steep and as fast as onto the bait, and then all the seconds are there. She hurts nobody.</summary>
    [Theory]
    [InlineData(110, 0, 0, 0)]
    [InlineData(180, 75, 170, 40)]
    [InlineData(250, 150, 0, 0)]
    [InlineData(250, 225, -90, -70)]
    [InlineData(310, 300, 170, 40)]
    public void SheComesDownWhereTheTrapWasAndLiesThereForAMinute(float high, float bearing, float bank, float nose)
    {
        var hunt = Thrown(Climbed(yaw: bearing + 20), high, bearing, bank: bank, nose: nose);
        hunt.Put(Bo, hunt.Floor!.Middle + new Vector3(12, 0, 0));
        var (from, hits) = (hunt.Clock, hunt.Harmed.Count);
        hunt.Until(h => h.Mind.ComesDownTo is not null, 5);
        Assert.Equal([(HuntNews.ComesDown, default(EntityId))], hunt.News);
        var there = hunt.Mind.ComesDownTo!.Value;
        hunt.Until(HuntStage.Dazed, 21);
        Assert.InRange(hunt.Clock - from, 8, 20);
        Assert.InRange(DragonPrey.Flat(hunt.Mind.Way!.Feet - hunt.Floor!.Middle), 0, 0.1);
        Assert.Equal((there, (Vector3?)null), (hunt.Mind.Way.Feet, hunt.Mind.ComesDownTo));
        var way = hunt.Flown;
        for (var i = 1; i < way.Count; i++)
        {
            Assert.InRange(way[i].Velocity.Length(), 0, 40);
            Assert.True(way[i].Part != way[i - 1].Part || HuntWay.Between(way[i - 1].Attitude, way[i].Attitude) * 30 < 135, $"{way[i]}");
            // Her last two seconds and the landing are those of her fall onto the bait.
            if (way[i].Part is HuntPart.Circles or HuntPart.Flies && way[i - 1].Part == way[i].Part) Assert.InRange((way[i].Velocity - way[i - 1].Velocity).Length() * 30, 0, 25);
        }
        Assert.Equal(1, hunt.Moments.Count(m => m == DragonMoment.TipsOver));
        Assert.Equal(1, hunt.Moments.Count(m => m == DragonMoment.HitsGround));
        Assert.Equal([HuntClips.Falls, HuntClips.Flares, HuntClips.DazedIn], hunt.For(0.1).Played.Select(c => c.Clip).TakeLast(3));

        // The clock starts when she lies there.
        Assert.False(hunt.Mind.MayBeClimbed);
        hunt.Until(h => h.Mind.MayBeClimbed, 4);
        Assert.Equal((true, HuntNumbers.AgainFor), (hunt.Mind.Last, hunt.Mind.MayActOf));
        Assert.InRange(hunt.Mind.MayActFor, HuntNumbers.AgainFor - 0.1, HuntNumbers.AgainFor);
        Assert.Equal([HuntNews.ComesDown, HuntNews.DownAgain], hunt.News.Select(n => n.News));
        hunt.For(HuntNumbers.AgainFor - 0.3);
        Assert.True(hunt.Mind.MayBeClimbed);
        hunt.Until(h => h.Mind.Over, 30);
        Assert.Equal((HuntEnd.CameTo, 1, hits, false), (hunt.Mind.End, hunt.GivenBack, hunt.Harmed.Count, hunt.CanBeHit));
        Assert.False(hunt.Mind.FallsAgain());
    }

    [Fact]
    public void OnlyOnceAndOnlyAfterARide()
    {
        var hunt = Climbed();
        Assert.Equal((false, HuntNumbers.MayActFor), (hunt.Mind.Last, hunt.Mind.MayActOf));
        Thrown(hunt).Until(h => h.Mind.MayBeClimbed, 30);
        Assert.False(hunt.Mind.FallsAgain());
        Assert.False(hunt.Mind.Climb(Bo));
        // Anybody, as the first time: not only whoever fell.
        hunt.Put(Bo, hunt.Beside(3, 3));
        hunt.Step();
        Assert.True(hunt.Mind.Climb(Bo));
        Assert.Equal((HuntEnd.Climbed, 0), (hunt.Mind.End, hunt.GivenBack));
        Assert.False(hunt.Mind.FallsAgain());

        // And whoever finishes her shares with those who fought her.
        var kills = Thrown(Climbed()).Until(h => h.Mind.MayBeClimbed, 30);
        kills.Put(Cy, kills.Beside(1, 8));
        kills.Step();
        Assert.True(kills.Mind.Slay(Cy));
        Assert.Equal((true, HuntEnd.Killed), (kills.Dead, kills.Mind.End));
        Assert.Equal([Ada, Cy], kills.Mind.Hurt.Keys.OrderBy(k => k.Value));
        Assert.False(kills.Mind.FallsAgain());

        // Her body went while she was ridden, or the server has given her back.
        var gone = Climbed();
        gone.GiveBack();
        Assert.False(gone.Mind.FallsAgain());
    }

    /// <summary>She doesn't come down on anybody, on nothing they have built, planted or dug, and not beside a base: as near to the trap as there is room.</summary>
    [Theory]
    [InlineData("nothing", 0, 0.1)]
    [InlineData("somebody stands there", 10, 15)]
    [InlineData("somebody lies there", 10, 15)]
    [InlineData("a horse", 10, 15)]
    [InlineData("a base", 12, 16)]
    [InlineData("a wall", 6, 16)]
    [InlineData("a tree", 5, 13)]
    [InlineData("a pit", 6, 16)]
    [InlineData("somebody is high over it", 0, 0.1)]
    public void SheComesDownAsNearToTheTrapAsThereIsRoom(string what, float least, float most)
    {
        var land = new Meadow();
        var hunt = Climbed(land);
        var middle = hunt.Floor!.Middle;
        bool Near(Vector3 at, float far) => DragonPrey.Flat(at - middle) < far;
        switch (what)
        {
            case "somebody stands there": hunt.Put(Bo, middle); break;
            case "somebody lies there": hunt.Hunters[Bo] = new(Bo, "", middle) { Up = false }; break;
            case "somebody is high over it": hunt.Hunters[Bo] = new(Bo, "", middle + Vector3.UnitY * 60) { Flies = true }; break;
            case "a horse": hunt.Stable[new(50)] = new(new(50), middle); break;
            case "a base": land.Base = at => Near(at, 12); break;
            case "a wall": land.High = at => Near(at, 2) ? 3 : 0; break;
            case "a pit": land.High = at => Near(at, 4) ? -3 : 0; break;
            case "a tree": land.Stand.Add(FakeHunt.Tree(middle.X, middle.Z)); break;
        }
        Thrown(hunt).Until(HuntStage.Dazed, 30);
        Assert.InRange(DragonPrey.Flat(hunt.Mind.Way!.Feet - middle), least, most);
        Assert.InRange(hunt.Mind.Way.Feet.Y, -0.05f, 0.05f);
    }

    /// <summary>What she has dug herself is no reason to go elsewhere: she got over it in the fight, and comes down in it.</summary>
    [Fact]
    public void HerOwnCratersDontCount()
    {
        var land = new Meadow();
        var hunt = Climbed(land);
        var middle = hunt.Floor!.Middle;
        land.High = at => DragonPrey.Flat(at - middle) < 4 ? -2 : 0;
        hunt.Floor.Changed(middle, 5);
        for (var i = 0; hunt.Floor.Waiting > 0; i++)
        {
            Assert.True(i < 200);
            hunt.Floor.Look();
        }
        Thrown(hunt).Until(HuntStage.Dazed, 30);
        Assert.InRange(DragonPrey.Flat(hunt.Mind.Way!.Feet - middle), 0, 0.1);
        Assert.InRange(hunt.Mind.Way.Feet.Y, -2.1f, -1.9f);
    }

    /// <summary>Whoever is right under her at the last sends her to another place. If they won't leave her alone she comes down on the last one all the same: nobody is hurt, and nobody loses her for it.</summary>
    [Theory, InlineData(1, 0), InlineData(3, 0), InlineData(3, 4), InlineData(20, 0)]
    public void WhoeverIsRightUnderHerSendsHerElsewhere(int times, float off)
    {
        var hunt = Thrown(Climbed());
        hunt.Put(Bo, new(28, 0, 0));
        List<Vector3> places = [];
        Vector3? lands = null;
        var (from, hits) = (hunt.Clock, hunt.Harmed.Count);
        while (hunt.Mind.Stage == HuntStage.Returns)
        {
            Assert.True(hunt.Clock < from + 60);
            hunt.Step();
            if (hunt.Mind.ComesDownTo is not { } to) continue;
            // As she begins to come down Bo is under her, as often as that.
            if (hunt.Mind.Way is { Part: HuntPart.Flies, Left: < 2.5f } && places.Count < times && (places.Count == 0 || places[^1] != to))
            {
                places.Add(to);
                hunt.Put(Bo, to + new Vector3(off, 0, 0));
            }

            if (hunt.Mind.Way!.Part == HuntPart.Flares) lands ??= to;
        }
        Assert.Equal((HuntStage.Dazed, 0, hits), (hunt.Mind.Stage, hunt.GivenBack, hunt.Harmed.Count));
        var next = DragonPrey.Flat(hunt.Hunters[Bo].At - lands!.Value);
        if (times == 20) Assert.Equal((HuntNumbers.AgainElsewhere + 1, true), (places.Count, next < 0.1));
        else Assert.Equal((times, true), (places.Count, next >= HuntNumbers.AgainRoom - off));
        Assert.InRange(hunt.Clock - from, 10, 35);
    }

    /// <summary>The mark says where she comes down, and everybody runs there to climb on. Whoever stops beside it, or only runs through under it while she is far away, moves her nowhere.</summary>
    [Theory, InlineData(5.5f), InlineData(9)]
    public void WhoeverWaitsBesideTheMarkDoesntMoveIt(float stops)
    {
        var hunt = Thrown(Climbed());
        hunt.Put(Bo, new(28, 0, 0));
        hunt.Put(Cy, new(-28, 0, 0));
        hunt.Until(h => h.Mind.ComesDownTo is not null, 10);
        var mark = hunt.Mind.ComesDownTo!.Value;
        // Through under her, while she has a long way to go.
        Assert.True(hunt.Mind.Way!.Left > HuntNumbers.AgainLooks + 1);
        hunt.Put(Bo, mark);
        hunt.For(0.5);
        hunt.Put(Bo, mark + new Vector3(stops, 0, 0));
        hunt.Put(Cy, mark - new Vector3(0, 0, stops));
        while (hunt.Mind.Stage == HuntStage.Returns)
        {
            hunt.Step();
            Assert.True(hunt.Mind.ComesDownTo is null || hunt.Mind.ComesDownTo == mark, $"{mark}, and then {hunt.Mind.ComesDownTo}");
        }
        Assert.Equal((HuntStage.Dazed, mark), (hunt.Mind.Stage, hunt.Mind.Way.Feet));
    }

    /// <summary>In a small clearing somebody is near every place: then one will do where they aren't under her, and at the worst the only one there is.</summary>
    [Theory, InlineData(5f, 5, 8), InlineData(0f, 0, 5)]
    public void InASmallClearingSheComesDownBesideThem(float stands, float least, float most)
    {
        var land = new Meadow();
        var hunt = Climbed(land);
        var middle = hunt.Floor!.Middle;
        // Only three metres round the middle are nobody's.
        land.Base = at => DragonPrey.Flat(at - middle) > 3;
        var there = middle + new Vector3(stands, 0, 0);
        hunt.Put(Bo, there);
        var from = Thrown(hunt).Clock;
        hunt.Until(HuntStage.Dazed, 30);
        Assert.InRange(DragonPrey.Flat(hunt.Mind.Way!.Feet - middle), 0, 3);
        Assert.InRange(DragonPrey.Flat(hunt.Mind.Way.Feet - there), least, most);
        Assert.InRange(hunt.Clock - from, 8, 25);
    }

    [Theory, InlineData("a base all over"), InlineData("torn up"), InlineData("a wood")]
    public void WithNoRoomSheIsGoneAsBefore(string what)
    {
        var land = new Meadow();
        var hunt = Climbed(land);
        if (what == "a base all over") land.Base = static _ => true;
        else if (what == "torn up") land.High = static at => (int)MathF.Round(at.X / 3) % 2 * 4;
        else
            for (var x = -40; x <= 40; x += 6)
                for (var z = -40; z <= 40; z += 6) land.Stand.Add(FakeHunt.Tree(x, z));
        var from = Thrown(hunt).Clock;
        hunt.Until(h => h.Mind.Over, HuntNumbers.AgainMost + 1);
        Assert.Equal((HuntEnd.NoPlace, 1), (hunt.Mind.End, hunt.GivenBack));
        Assert.Equal([HuntNews.Flew], hunt.News.Select(n => n.News));
        // Where nothing bears her that is clear at once.
        if (what != "a base all over") Assert.InRange(hunt.Clock - from, 1, 10);
        Assert.False(hunt.Mind.FallsAgain());
    }

    /// <summary>Whoever fell has left the game, or died and woke far away: she lies there as long as she does, and is gone. Also where the game puts her to sleep because nobody is near.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void NothingHangsWhenNobodyComes(bool asleep)
    {
        var hunt = Thrown(Climbed());
        hunt.Hunters.Clear();
        if (!asleep) hunt.Until(HuntStage.Dazed, 25);
        else hunt.For(3).Asleep = true;
        hunt.Until(h => h.Mind.Over, HuntNumbers.AloneFor + 5);
        Assert.Equal((asleep ? HuntEnd.Alone : HuntEnd.CameTo, 1), (hunt.Mind.End, hunt.GivenBack));
        // Or an admin ends it, or the server stops.
        var stops = Thrown(Climbed()).For(4);
        stops.Mind.Stop();
        Assert.Equal((HuntEnd.Broken, 1), (stops.Mind.End, stops.GivenBack));
        Assert.False(stops.Mind.FallsAgain());
    }
}
