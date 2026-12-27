// SPDX-License-Identifier: MIT
using System.Numerics;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A tamed dragon's flying, by the keys of its rider.</summary>
public sealed class OwnWayTests
{
    internal static AirWish Keys(double forward = 0, double side = 0, bool sprint = false, bool beats = false, bool beating = false, int rolls = 0, double? yaw = 0, double pitch = Wings.LevelLook) =>
        new(forward, side, sprint, beats, beating, rolls, yaw, pitch);

    /// <summary>One in the air over level ground, which moves as she is told.</summary>
    private sealed class Air(float speed = 26, float high = 300, Quaternion? attitude = null)
    {
        internal readonly OwnWay Way = new(new Vector3(0, 0, speed), attitude ?? Quaternion.Identity);
        internal Vector3 At = new(0, high, 0), Velocity = new(0, 0, speed);
        internal double Strains, Rests, Clock, Turned, Jolted;
        internal float Lowest = high;
        private Quaternion _was = attitude ?? Quaternion.Identity;
        internal Quaternion Attitude => _was;
        internal double? Over => At.Y - DragonNumbers.Turns.Y;

        internal Air Fly(double seconds, AirWish wish, bool breath = true, double step = 1 / 30.0, bool land = true)
        {
            var first = true;
            for (var end = Clock + seconds; Clock < end - 1e-9; Clock += step)
            {
                var order = Way.Step(step, first ? wish : wish with { Beats = false, Rolls = 0 }, breath, land ? Math.Min(Over!.Value, Over.Value + Velocity.Y * OwnNumbers.LooksAhead) : null, out var effort);
                first = false;
                Assert.InRange(order.Attitude.Length(), 0.999f, 1.001f);
                Assert.True(float.IsFinite(order.Velocity.Length()));
                if (Way.Rolls == 0) Turned = Math.Max(Turned, 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(_was, order.Attitude)), 0, 1)) * 180 / Math.PI / step);
                Jolted = Math.Max(Jolted, (order.Velocity - Velocity).Length() / step);
                (_was, Velocity) = (order.Attitude, order.Velocity);
                At += order.Velocity * (float)step;
                Lowest = MathF.Min(Lowest, At.Y);
                (Strains, Rests) = (Strains + effort.Strains, Rests + effort.Rests);
            }
            return this;
        }
    }

    [Fact]
    public void ForwardIsHerEasyPaceAndCostsHardlyAnything()
    {
        var air = new Air().Fly(20, Keys(1));
        Assert.InRange(air.Way.Speed, OwnNumbers.Works - 2, OwnNumbers.Works + 0.5);
        Assert.InRange(air.At.Y, 290, 312);
        // Some minutes of it in a full breath of half a minute's hard work.
        Assert.InRange(air.Strains, 1, 3);
        Assert.True(air.Way.Works);
    }

    [Fact]
    public void WithNoKeyAtAllSheGlidesOnAndSinksSlowly()
    {
        var air = new Air().Fly(30, Keys());
        Assert.InRange(air.Way.Speed, 24, 28);
        // One metre on about thirty: it is height she glides on.
        Assert.InRange((300 - air.At.Y) / air.At.Z, 1 / 36.0, 1 / 24.0);
        Assert.False(air.Way.Works);
        Assert.True(air.Rests > 0);
    }

    [Fact]
    public void SheIsVeryFast()
    {
        var air = new Air().Fly(6, Keys(1, sprint: true));
        Assert.InRange(air.Way.Speed, OwnNumbers.Boosts - 2.5, OwnNumbers.Boosts + 0.5);
        Assert.True(air.Strains > 0.5);
        // Faster than a pegasus flies at its best on the level, and faster still in a dive.
        air = new Air(high: 600).Fly(7, Keys(1, sprint: true, pitch: -60));
        Assert.InRange(air.Way.Speed, 47, OwnNumbers.Fastest);
    }

    [Fact]
    public void ADiveBeginsBySteeringDownAndEndsBySteeringOut()
    {
        var air = new Air(high: 700);
        air.Fly(3, Keys(pitch: -60));
        Assert.True(air.Way.Dives);
        Assert.InRange(air.Way.Path, -61, -40);
        air.Fly(0.2, Keys(pitch: 0));
        Assert.False(air.Way.Dives);
        // A shallow way down is no dive.
        Assert.False(new Air(high: 500).Fly(6, Keys(pitch: -25)).Way.Dives);
        // And out of it she has the speed to go up again for nothing.
        var low = air.Fly(2.5, Keys(pitch: 20)).At.Y;
        var before = air.Strains;
        air.Fly(4, Keys(pitch: 20));
        Assert.True(air.At.Y > low + 18, $"{air.At.Y - low}");
        Assert.Equal(before, air.Strains);
    }

    [Fact]
    public void SheClimbsWithHerWingsAndOnlyWhileSheHasTheBreath()
    {
        var works = new Air().Fly(8, Keys(1, pitch: 60));
        Assert.InRange(works.Way.Path, 18, OwnNumbers.WorksUp + 1);
        Assert.True(works.At.Y > 340);
        var boosts = new Air().Fly(8, Keys(1, sprint: true, pitch: 60));
        Assert.InRange(boosts.Way.Path, 48, OwnNumbers.BoostsUp + 1);
        Assert.True(boosts.At.Y > works.At.Y + 40);
        // Out of breath she goes on as a glider: up only as far as her speed carries her.
        var spent = new Air().Fly(12, Keys(1, sprint: true, pitch: 60), breath: false);
        Assert.InRange(spent.At.Y, 270, 325);
        Assert.InRange(spent.Way.Speed, 20, 32);
        Assert.Equal(0, spent.Strains);
    }

    /// <summary>What the owner missed on the first ones: she went after the look too late, and hardly up.</summary>
    [Fact]
    public void SheGoesWhereTheyLookAndUpWithoutWaiting()
    {
        static double Until(Func<Air, bool> so, AirWish wish)
        {
            var air = new Air((float)OwnNumbers.Works).Fly(2, Keys(1));
            var t = 0.0;
            for (; !so(air) && t < 10; t += 1 / 30.0) air.Fly(1 / 30.0, wish);
            return t;
        }
        Assert.InRange(Until(a => a.Way.Path > 10, Keys(1, pitch: 40)), 0, 0.3);
        Assert.InRange(Until(a => a.Way.Heading > 85, Keys(1, yaw: 90)), 1.2, 1.9);
        Assert.InRange(Until(a => a.Way.Heading > 175, Keys(1, yaw: 179.9)), 2, 3.4);
        // And not past it.
        var most = 0.0;
        var turns = new Air((float)OwnNumbers.Works);
        for (var i = 0; i < 90; i++) most = Math.Max(most, turns.Fly(0.1, Keys(1, yaw: 90)).Way.Heading);
        Assert.InRange(most, 88, 92);
        double Up(AirWish wish) { var air = new Air((float)OwnNumbers.Works).Fly(5, wish); var y = air.At.Y; return (air.Fly(4, wish).At.Y - y) / 4; }
        Assert.InRange(Up(Keys(1, pitch: 60)), 16, 21);
        Assert.InRange(Up(Keys(1, sprint: true, pitch: 60)), 38, 46);
        Assert.InRange(Up(Keys(1, beating: true)), 11, 18);
    }

    [Theory]
    [InlineData(true, false, 0.7, 0.9)]
    [InlineData(false, false, 0.8, 0.95)]
    [InlineData(false, true, 0.65, 0.85)]
    public void AClimbDoesNotEmptyTheBar(bool sprint, bool space, double least, double most)
    {
        var (way, wind, rules) = (new OwnWay(new(0, 0, 35), Quaternion.Identity) { Toll = OwnNumbers.TollOf(FlightStamina.Normal) }, new HorseWind(Mounts.Winged.Gaits), WindRules.Of(new HorseRules()));
        for (var i = 0; i < 450; i++)
        {
            way.Bar = wind.Share;
            _ = way.Step(1 / 30.0, Keys(1, sprint: sprint, beating: space, pitch: space ? Wings.LevelLook : 60), !wind.Spent, null, out var effort);
            wind.Fly(1 / 30.0, effort, rules, way.Toll.Back);
        }
        Assert.InRange(wind.Share, least, most);
    }

    [Fact]
    public void ABeatLiftsHerAndHeldTheyFollowOneAnother()
    {
        var one = new Air().Fly(2, Keys(beats: true));
        Assert.InRange(one.At.Y - 300, OwnNumbers.BeatMetres * 0.75, OwnNumbers.BeatMetres);
        Assert.InRange(one.Strains, 0.5, 1);
        var way = new OwnWay(new(0, 0, 26), Quaternion.Identity);
        List<double> beats = [];
        for (var t = 0; t < 300; t++)
        {
            _ = way.Step(1 / 30.0, Keys(beats: t == 0, beating: true), true, null, out _);
            if (way.Beat) beats.Add(t / 30.0);
        }
        Assert.InRange(beats.Count, 5, 8);
        Assert.All(beats.Zip(beats.Skip(1)), b => Assert.InRange(b.Second - b.First, OwnClipSet.Made.BeatWait - 0.05, OwnClipSet.Made.BeatWait + 0.05));
    }

    [Fact]
    public void SheStandsInTheAirAndTurnsThere()
    {
        var air = new Air(34).Fly(6, Keys(-1, sprint: true));
        Assert.True(air.Way.Stands);
        Assert.Equal(0, air.Way.Speed);
        Assert.InRange(air.At.Y, 295, 306);
        var at = air.At;
        air.Fly(6, Keys(-1, sprint: true, yaw: 90));
        Assert.InRange(air.Way.Heading, 75, 95);
        Assert.True((air.At - at).Length() < 1.5f);
        // Upright while she stands, as the clips for it want her, and leaning to no side.
        Assert.InRange(MathF.Asin(Vector3.Transform(Vector3.UnitZ, air.Attitude).Y) * 180 / MathF.PI, 38, 42);
        Assert.Equal(0, Vector3.Transform(Vector3.UnitX, air.Attitude).Y, 0.03f);
        // And off again.
        air.Fly(5, Keys(1, yaw: 90));
        Assert.True(air.Way.Speed > 20 && !air.Way.Hovers);
    }

    [Fact]
    public void SheLeansIntoEveryTurnAndIsHeavy()
    {
        var air = new Air(34).Fly(0.3, Keys(1, yaw: 120));
        Assert.True(air.Way.Turn < 60);
        air.Fly(1, Keys(1, yaw: 120));
        Assert.InRange(air.Way.Turn, 50, 70);
        // To the right, and her right wing is down.
        Assert.True(Vector3.Transform(Vector3.UnitX, air.Attitude).Y < -0.5f);
        air.Fly(8, Keys(1, yaw: 120));
        Assert.InRange(air.Way.Heading, 112, 122);
        Assert.True(Math.Abs(Vector3.Transform(Vector3.UnitX, air.Attitude).Y) < 0.08f);
        // A quicker one turns wider.
        var fast = new Air(42).Fly(3, Keys(1, sprint: true, side: 1, yaw: null));
        var slow = new Air(20).Fly(3, Keys(side: 1, yaw: null));
        Assert.True(fast.Way.Turn < slow.Way.Turn);
    }

    [Fact]
    public void ARollGoesRoundOnceAndLeavesHerAsSheWas()
    {
        var air = new Air(34).Fly(2, Keys(1));
        air.Fly(0.1, Keys(1, rolls: 1));
        Assert.Equal(1, air.Way.Rolls);
        var upside = false;
        for (var t = 0; t < 180 && air.Way.Rolls != 0; t++)
        {
            air.Fly(1 / 30.0, Keys(1));
            upside |= Vector3.Transform(Vector3.UnitY, air.Attitude).Y < -0.9f;
        }
        Assert.True(upside);
        Assert.Equal(0, air.Way.Rolls);
        Assert.True(Vector3.Transform(Vector3.UnitY, air.Attitude).Y > 0.98f);
        Assert.InRange(air.Way.Heading, -2, 2);
        // At any height, in a dive too, and she jinks to that side; but not too slowly, not twice at once, and not without breath. The log hears why.
        air = new Air(34, high: 12).Fly(0.1, Keys(1, rolls: 1));
        Assert.Equal((1, null), (air.Way.Rolls, air.Way.NoRoll));
        Assert.InRange(air.Fly(OwnClipSet.Made.Roll(1).Clip.Seconds, Keys(1)).At.X, OwnNumbers.RollAside * 0.9f, OwnNumbers.RollAside * 1.1f);
        Assert.Equal(-1, new Air(40).Fly(3, Keys(pitch: -60)).Fly(0.1, Keys(pitch: -60, rolls: -1)).Way.Rolls);
        Assert.Equal(0, new Air(15).Fly(0.1, Keys(rolls: 1)).Way.Rolls);
        Assert.Equal(0, new Air(34).Fly(0.1, Keys(1, rolls: -1), breath: false).Way.Rolls);
    }

    [Theory]
    [InlineData(-80, 30)]
    [InlineData(-80, 10)]
    [InlineData(-45, 30)]
    [InlineData(-20, 30)]
    public void SheKeepsOffTheGroundByHerself(double pitch, double perSecond)
    {
        foreach (var sprint in new[] { false, true })
        {
            var air = new Air(40, 260).Fly(25, Keys(1, sprint: sprint, pitch: pitch), step: 1 / perSecond);
            Assert.True(air.Lowest - DragonNumbers.Turns.Y > 3, $"her feet came down to {air.Lowest - DragonNumbers.Turns.Y:0.0} m");
            // She flies on, low over the ground.
            Assert.True(air.At.Y < 40 && air.Way.Speed > 24, $"{air.At.Y} {air.Way.Speed}");
        }
    }

    private static readonly double s_shallow = Wings.LevelLook - 9;
    private static AirMet Ground(float slope = 0) => new(Vector3.Normalize(new(0, 1, -slope)), 0);

    /// <summary>Flies her for so long over land that lies like this ahead of her; the engine holds her on its surface and tells of it one step later.</summary>
    private static List<(float Y, double Struck, double Speed, float Nose)> Over(OwnWay way, Vector3 at, double seconds, AirWish wish, Func<float, float> land)
    {
        List<(float, double, double, float)> all = [];
        AirMet? met = null;
        for (var t = 0.0; t < seconds; t += 1 / 30.0)
        {
            var order = way.Step(1 / 30.0, wish, true, null, out _, met);
            at += order.Velocity / 30;
            met = null;
            if (at.Y < land(at.Z))
            {
                var up = Vector3.Normalize(new(0, 1, land(at.Z - 0.5f) - land(at.Z + 0.5f)));
                met = new AirMet(up, Math.Max(0, -Vector3.Dot(order.Velocity, up)));
                at.Y = land(at.Z);
            }
            all.Add((at.Y, way.Struck, way.Speed, MathF.Asin(Vector3.Transform(Vector3.UnitZ, order.Attitude).Y) * 180 / MathF.PI));
        }
        return all;
    }

    /// <summary>There is no cushion: held down she touches the land and goes along it, up a hillside too, in one line and without a blow.</summary>
    [Fact]
    public void HeldDownSheBrushesOverTheLand()
    {
        var way = new OwnWay(new(0, 0, 34), Quaternion.Identity);
        var flown = Over(way, new(0, 8, 0), 16, Keys(1, pitch: s_shallow - 6), z => z < 250 ? 0 : (z - 250) * 0.25f);
        Assert.Contains(flown, f => f.Y == 0);
        Assert.All(flown, f => Assert.Equal(0, f.Struck));
        Assert.True(way.Speed > 24, $"{way.Speed}");
        // Once she lies on the slope neither her height nor her nose goes to and fro.
        var slope = flown.Skip(12 * 30).Select(f => f.Nose).ToList();
        Assert.InRange(slope.Max() - slope.Min(), 0, 3);
    }

    [Fact]
    public void StraightIntoTheGroundIsABlowAndSheFliesOn()
    {
        var way = new OwnWay(new(0, 0, 40), Quaternion.Identity);
        var flown = Over(way, new(0, 90, 0), 5, Keys(pitch: -60), _ => 0);
        Assert.InRange(flown.Max(f => f.Struck), 30, 60);
        // Thrown off it once, not again and again.
        Assert.InRange(flown.Count(f => f.Struck > 0), 1, 2);
        flown = Over(way, new(0, 0, 0), 5, Keys(1, pitch: 10), _ => 0);
        Assert.True(flown[^1].Y > 10 && way.Speed > 22, $"{flown[^1]}");
    }

    [Fact]
    public void AWallStopsHerAndAlongOneSheSlides()
    {
        var way = new OwnWay(new(0, 0, 46), Quaternion.Identity);
        var order = way.Step(1 / 30.0, Keys(1, sprint: true), true, null, out _, new AirMet(-Vector3.UnitZ, 46));
        Assert.True(way.Struck > 40 && order.Velocity.Z < 0, $"{order.Velocity}");
        // Aslant only what goes into it is gone.
        way = new OwnWay(Vector3.Transform(new(0, 0, 40), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.2f)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.2f));
        for (var t = 0; t < 60; t++) order = way.Step(1 / 30.0, Keys(1, yaw: 60), true, null, out _, new AirMet(-Vector3.UnitZ, Math.Max(0, order.Velocity.Z)));
        Assert.InRange(way.Speed, 25, 40);
        Assert.InRange(way.Heading, 80, 100);
        // She doesn't lean into the rock though her rider looks there.
        Assert.InRange(Vector3.Transform(Vector3.UnitX, order.Attitude).Y, -0.4f, 0.4f);
        // A roof takes the rise of a beat, and a creature gives no blow.
        way = new OwnWay(new(0, 0, 30), Quaternion.Identity);
        for (var t = 0; t < 30; t++) _ = way.Step(1 / 30.0, Keys(1, beats: t == 0), true, null, out _);
        Assert.True(way.Lift > 3);
        _ = way.Step(1 / 30.0, Keys(1), true, null, out _, new AirMet(-Vector3.UnitY, way.Lift));
        Assert.InRange(way.Lift, 0, 0.6);
        _ = way.Step(1 / 30.0, Keys(1), true, null, out _, new AirMet(-Vector3.UnitZ, 30, Alive: true));
        Assert.Equal(0, way.Struck);
    }

    /// <summary>Along a rock face that goes up by so many degrees from 150 metres ahead on: where she is after each step.</summary>
    private static List<(Vector3 At, double Speed, double Struck, bool Parts)> At(OwnWay way, double steep, double seconds, Func<double, AirWish> wish, bool breath = true)
    {
        List<(Vector3, double, double, bool)> all = [];
        var (sin, cos) = Math.SinCos(steep * Math.PI / 180);
        Vector3 at = new(0, 60, 0), face = new(0, (float)cos, (float)-sin), foot = new(0, 0, 150);
        AirMet? met = null;
        for (var t = 0.0; t < seconds; t += 1 / 30.0)
        {
            var order = way.Step(1 / 30.0, wish(t), breath, null, out _, met);
            at += order.Velocity / 30;
            var deep = -Vector3.Dot(at - foot, face);
            met = deep > 0 ? new AirMet(face, Math.Max(0, -Vector3.Dot(order.Velocity, face))) : null;
            if (deep > 0) at += face * deep;
            all.Add((at, way.Speed, way.Struck, way.Parts));
        }
        return all;
    }

    /// <summary>On a hillside one could stand on, but without a place to land, she doesn't crawl up for ever.</summary>
    [Fact]
    public void OnAHillsideWithoutAPlaceSheBeatsHerselfUpAgain()
    {
        var way = new OwnWay(new(0, 0, 26), Quaternion.Identity);
        var flown = At(way, 42, 30, _ => Keys());
        var touched = flown.FindIndex(f => f.At.Z > 100 && f.Speed < 12);
        Assert.True(touched > 0);
        Assert.InRange(flown.Skip(touched).Max(f => Vector3.Dot(f.At - new Vector3(0, 0, 150), Vector3.Normalize(new(0, MathF.Cos(42 * MathF.PI / 180), -MathF.Sin(42 * MathF.PI / 180))))), 4, 60);
    }

    /// <summary>With no key pressed and their look into the mountain she once hung there for half a minute.</summary>
    [Theory]
    [InlineData(48, true)]
    [InlineData(55, true)]
    [InlineData(63, true)]
    [InlineData(75, true)]
    [InlineData(89, true)]
    [InlineData(55, false)]
    [InlineData(80, false)]
    public void SheNeverHangsAtAMountain(double steep, bool breath)
    {
        // Without breath forward does nothing either.
        var way = new OwnWay(new(0, 0, 26), Quaternion.Identity);
        var flown = At(way, steep, 25, _ => Keys(breath ? 0 : 1), breath);
        var leaves = flown.FindIndex(f => f.Parts);
        Assert.InRange(leaves / 30.0, 3, 12);
        // Up along it, off it and round: she is never long in one place, and soon on her way again.
        for (var i = 0; i + 75 < flown.Count; i++) Assert.True(flown.Skip(i).Take(75).Max(f => (f.At - flown[i].At).Length()) > 5, $"{i / 30.0:0.0}: {flown[i]} {flown[i + 75]}");
        Assert.True(flown[leaves + 90].Speed > 14, $"{flown[leaves + 90]}");
        if (!breath) return;
        // Nobody has said anything: she glides on into the open, without another blow.
        Assert.True(Vector3.Distance(flown[^1].At, flown[leaves].At) > 60, $"{flown[leaves]} {flown[^1]}");
        Assert.InRange(flown.Count(f => f.Struck > 0), 0, 1);
        Assert.Single(flown.Zip(flown.Skip(1)), p => !p.First.Parts && p.Second.Parts);
    }

    [Fact]
    public void OffAMountainSheListensAgainAsSoonAsSheIsAsked()
    {
        var way = new OwnWay(new(0, 0, 26), Quaternion.Identity);
        var began = double.PositiveInfinity;
        var flown = At(way, 60, 16, t =>
        {
            if (way.Parts) began = Math.Min(began, t);
            return Keys(t > began + 2 ? 1 : 0, yaw: t > began + 2 ? -120 : 0);
        });
        Assert.False(way.Parts);
        Assert.InRange(way.Heading, -125, -115);
        // With forward held she goes up over it by the work of her wings, and nothing is taken out of their hands.
        way = new OwnWay(new(0, 0, 35), Quaternion.Identity);
        flown = At(way, 55, 12, _ => Keys(1));
        Assert.DoesNotContain(flown, f => f.Parts);
        Assert.True(flown[^1].At.Y > flown[^60].At.Y + 8, $"{flown[^60]} {flown[^1]}");
    }

    /// <summary>In the first tenth of a second one sees that she has heard, though her weight needs a moment.</summary>
    [Fact]
    public void EveryKeyIsAnsweredAtOnce()
    {
        static (float Nose, float Lean) After(AirWish wish)
        {
            var air = new Air(30).Fly(1, Keys()).Fly(0.1, wish);
            var (ahead, right) = (Vector3.Transform(Vector3.UnitZ, air.Attitude), Vector3.Transform(Vector3.UnitX, air.Attitude));
            return (MathF.Asin(ahead.Y) * 180 / MathF.PI, MathF.Asin(-right.Y) * 180 / MathF.PI);
        }
        var (nose, lean) = After(Keys());
        void Leans(string key, float by) => Assert.True(by > 1.5f, $"{key}: {by:0.0} degrees");
        Leans("D", After(Keys(side: 1)).Lean - lean);
        Leans("a look aside", After(Keys(yaw: 60)).Lean - lean);
        Leans("a look up", After(Keys(pitch: 40)).Nose - nose);
        Leans("a look down", nose - After(Keys(pitch: -60)).Nose);
        Leans("Space", After(Keys(beats: true)).Nose - nose);
        Leans("Shift and W", nose - After(Keys(1, sprint: true)).Nose);
        Leans("S", After(Keys(-1)).Nose - nose);
    }

    [Fact]
    public void SomethingInHerWayAndSheGoesOverIt()
    {
        var air = new Air(34).Fly(1, Keys(1));
        air.Way.Bumps(3);
        Assert.InRange(air.Way.Speed, 7, 9);
        var at = air.At.Y;
        air.Fly(OwnNumbers.FreesFor, Keys(1, pitch: -40), land: false);
        Assert.True(air.At.Y > at + 3, $"{air.At.Y - at}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void WhateverIsPressedSheKeepsHerWeight(int seed)
    {
        var random = new Random(seed);
        var air = new Air(high: 400);
        for (var i = 0; i < 120; i++)
            air.Fly(0.2 + random.NextDouble(), Keys(random.Next(-1, 2), random.Next(-1, 2), random.Next(2) == 0, random.Next(4) == 0, random.Next(4) == 0, 0, random.NextDouble() * 360 - 180, random.NextDouble() * 160 - 80),
                random.Next(5) > 0);
        // Nobody's neck breaks: neither her way nor she herself jumps.
        Assert.True(air.Jolted < 125, $"{air.Jolted} m/s²");
        Assert.True(air.Turned < 320, $"{air.Turned} degrees a second");
        Assert.True(air.Lowest - DragonNumbers.Turns.Y > 2, $"{air.Lowest}");
    }

    [Fact]
    public void SheIsTakenOverWithoutAJolt()
    {
        var leans = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.7f);
        var way = new OwnWay(new(0, 0, 26), leans);
        var was = leans;
        for (var t = 0; t < 60; t++)
        {
            var order = way.Step(1 / 30.0, Keys(1), true, null, out _);
            Assert.True(2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(was, order.Attitude)), 0, 1)) * 180 / Math.PI < 4);
            was = order.Attitude;
        }
        Assert.True(Vector3.Transform(Vector3.UnitY, was).Y > 0.97f);
    }
}
