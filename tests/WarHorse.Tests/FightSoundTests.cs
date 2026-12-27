// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What of her fight each player's own game lets them hear, and the wind of her gust at their feet.</summary>
public class FightSoundTests
{
    private static readonly EntityId She = new(77);
    private static readonly WorldPosition Me = new(1000, 101.7, 2000);

    private sealed class Screen : IFeltScreen
    {
        internal WorldPosition? Stands = Me;
        internal double Floor = 100;
        internal double Clock;
        internal readonly List<(string Cue, WorldPosition At, double Loud, double When)> Heard = [];
        internal readonly List<(string Look, WorldPosition At)> Shown = [];
        public WorldPosition? Here() => Stands;
        public FlightFeel Wanted { get; set; } = FlightFeel.Full;
        public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
        {
            (mouth, way) = (default, Vector3.UnitZ);
            return JawsSeen.Nowhere;
        }
        public void Once(string look, WorldPosition at, Quaternion turn, float size) => Shown.Add((look, at));
        public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts) => new(1);
        public VfxHandle Wear(string look, EntityId body, Slot slot) => new(1);
        public void CallsOff(VfxHandle look) { }
        public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) { }
        public void Stops(VfxHandle look) { }
        public void Shake(double now, double metres, double hertz, double down) { }
        public void Knock(double now, Vector3 way, double metres, bool thrown) { }
        public double? Ground(WorldPosition at) => Floor;
        public void Sounds(DragonCue cue, WorldPosition from, double loud) => Heard.Add((cue.Cue, from, loud, Clock));
    }

    private static WorldPosition Off(double metres) => Me with { X = Me.X + metres, Y = 100 };
    private static DragonFeltWord Spit(DragonPhase phase, WorldPosition at, double seconds) => new(DragonDoes.Spit, phase, She, at, Vector3.UnitZ, 1) { Seconds = (float)seconds, Far = 20 };

    /// <summary>Gobs that come down at such distances and such seconds, as the server says them.</summary>
    private static Screen Volley(Action<Screen>? before, params (double Metres, double At, bool Aloft)[] gobs)
    {
        var screen = new Screen();
        before?.Invoke(screen);
        var feels = new DragonFeels(screen);
        foreach (var gob in gobs) feels.Hear(Spit(DragonPhase.Sign, Off(gob.Metres), gob.At));
        var left = gobs.ToList();
        for (screen.Clock = 0; screen.Clock < 6; screen.Clock += 1 / 60.0)
        {
            foreach (var gob in left.Where(g => g.At <= screen.Clock).ToArray())
            {
                feels.Hear(Spit(DragonPhase.Now, Off(gob.Metres), gob.Aloft ? 0 : 8));
                left.Remove(gob);
            }
            feels.Step(screen.Clock);
        }
        return screen;
    }

    [Fact]
    public void WhatSheSpitsBurstsWithADeepBlowWhereItComesDown()
    {
        var screen = Volley(null, (6, 1.2, false));
        Assert.Equal([("dragon-spat", 1.0), ("dragon-burst", 1.0)], screen.Heard.Select(h => (h.Cue, h.Loud)));
        Assert.All(screen.Heard, h => Assert.Equal(Off(6), h.At));
        Assert.All(screen.Heard, h => Assert.InRange(h.When, 1.2, 1.2 + 2 / 60.0));
    }

    [Theory]
    [InlineData(3, 14, 30)]
    [InlineData(14, 3, 30)]
    [InlineData(30, 14, 3)]
    public void OfAVolleyTheNearestLeads(double first, double second, double third)
    {
        var screen = Volley(null, (first, 1.5, false), (second, 1.75, false), (third, 2, false));
        Assert.Equal(2, screen.Heard.Count(h => h.Cue == "dragon-spat"));
        Assert.Equal(Off(3), Assert.Single(screen.Heard, h => h.Cue == "dragon-burst").At);
        Assert.Equal(1, Assert.Single(screen.Heard, h => h.Cue == "dragon-spat" && h.At == Off(3)).Loud);
        Assert.InRange(Assert.Single(screen.Heard, h => h.Cue == "dragon-spat" && h.At == Off(14)).Loud, 0.1, SpitHeard.Follows * 0.7);
        Assert.InRange(Assert.Single(screen.Heard, h => h.Cue == "dragon-spat-far" && h.At == Off(30)).Loud, 0.1, SpitHeard.Follows * 0.6);
    }

    /// <summary>Close by nothing is taken from it; further off it sinks steadily, its bright part faster than the deep blow, and from far off only the dull sound is left.</summary>
    [Fact]
    public void ABurstFarOffIsQuieterAndDull()
    {
        (string Cue, double Bright, double Deep) At(double metres)
        {
            var heard = Volley(null, (metres, 1.2, false)).Heard;
            Assert.Equal(2, heard.Count);
            return (heard[0].Cue, heard[0].Loud, Assert.Single(heard, h => h.Cue == "dragon-burst").Loud);
        }
        Assert.All(new double[] { 1, 3, 8.8 }, metres => Assert.Equal(("dragon-spat", 1.0, 1.0), At(metres)));
        var last = At(8.8);
        foreach (var metres in new double[] { 12, 17, 20, 30, 45, 60 })
        {
            var now = At(metres);
            var far = metres > SpitHeard.FarOff;
            Assert.Equal(far ? "dragon-spat-far" : "dragon-spat", now.Cue);
            Assert.True(now.Deep < last.Deep && (now.Cue != last.Cue || now.Bright < last.Bright) && (far ? now.Bright == now.Deep : now.Bright < now.Deep), $"{metres} m");
            last = now;
        }
        Assert.InRange(At(30).Bright, 0.4, 0.6);
        // Nobody knows where the player is: as close by.
        Assert.Equal(["dragon-spat", "dragon-burst"], Volley(s => s.Stands = null, (30, 1.2, false)).Heard.Where(h => h.Loud == 1).Select(h => h.Cue));
    }

    /// <summary>Two seconds apart they are blows of their own; and where nobody knows where the player is each of them is.</summary>
    [Fact]
    public void WhatComesDownLaterIsABlowOfItsOwn()
    {
        Assert.Equal(2, Volley(null, (3, 1, false), (20, 3, false)).Heard.Count(h => h.Cue == "dragon-burst"));
        Assert.Equal(2, Volley(s => s.Stands = null, (3, 1, false), (20, 1.3, false)).Heard.Count(h => h.Cue == "dragon-burst"));
    }

    [Fact]
    public void OneThatBurstsInTheAirHasNoGroundUnderIt() =>
        Assert.Equal([("dragon-spat", SpitHeard.Aloft)], Volley(null, (6, 1, true)).Heard.Select(h => (h.Cue, h.Loud)));

    private static Screen Struck(DragonDoes what, Action<Screen>? before = null)
    {
        var screen = new Screen();
        before?.Invoke(screen);
        var feels = new DragonFeels(screen);
        feels.Hear(new DragonLandedWord(She, what, Vector3.UnitX, 0.3f, true));
        feels.Step(10);
        return screen;
    }

    [Theory]
    [InlineData(nameof(DragonDoes.Swipe), 1)]
    [InlineData(nameof(DragonDoes.Lash), 1)]
    [InlineData(nameof(DragonDoes.Bite), 0)]
    [InlineData(nameof(DragonDoes.Gust), 0)]
    public void HerWingAndHerTailSlapWhomTheyStrike(string what, int slaps)
    {
        // Also for whoever wants to feel nothing of it in their view.
        foreach (var wants in new[] { FlightFeel.Full, FlightFeel.Off })
            Assert.Equal(Enumerable.Repeat(("dragon-slap", Me), slaps), Struck(Enum.Parse<DragonDoes>(what), s => s.Wanted = wants).Heard.Select(h => (h.Cue, h.At)));
    }

    [Fact]
    public void TheWindOfHerGustRunsOutOverTheGroundAtTheirFeet()
    {
        Assert.Equal([(DragonKinds.Dust, Me with { Y = 100 }), (DragonKinds.Sweep, Me with { Y = 100 })], Struck(DragonDoes.Gust).Shown);
        Assert.Empty(Struck(DragonDoes.Gust, s => s.Floor = 90).Shown);
        Assert.Empty(Struck(DragonDoes.Gust, s => s.Stands = null).Shown);
        Assert.Empty(Struck(DragonDoes.Swipe).Shown);
    }

    /// <summary>Whoever she has thrown is heard once as they come down, and once more after the next throw.</summary>
    [Fact]
    public void AFallIsHeardOnce()
    {
        HuntAirborne flies = new();
        List<int> down = [];
        for (var i = 0; i < 100; i++)
        {
            if (i == 60) flies.Again();
            flies.Step(0.04, i < 60 ? 1 : 2, grounded: i is < 2 or > 24 and < 61 or > 90, wet: false);
            if (flies.ComesDown) down.Add(i);
        }
        Assert.Equal([25, 91], down);
    }
}
