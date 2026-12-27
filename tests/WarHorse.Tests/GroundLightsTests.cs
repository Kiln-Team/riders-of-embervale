// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>All that burns on the ground shares a few lights (<see cref="GroundLights"/>).</summary>
public sealed class GroundLightsTests
{
    private sealed class Screen : IGroundLightScreen
    {
        internal sealed class Light_(WorldPosition at, float metres)
        {
            internal readonly WorldPosition At = at;
            internal readonly float Metres = metres;
            internal float Share;
        }
        internal readonly Dictionary<uint, Light_> There = [];
        internal WorldPosition Eye;
        internal int Begun, Popped;
        internal bool Works = true;
        private uint _next;
        public WorldPosition? Here() => Eye;
        public VfxHandle Light(WorldPosition at, float metres)
        {
            Begun++;
            if (!Works) return VfxHandle.None;
            There[++_next] = new(at, metres);
            return new(_next);
        }
        public void Brightens(VfxHandle light, float share) => There[light.Value].Share = share;
        public void End(VfxHandle look, bool atOnce)
        {
            if (There[look.Value].Share > 0.1f) Popped++;
            There.Remove(look.Value);
        }
    }

    private static void For(GroundLights lights, Screen screen, ref double now, double seconds)
    {
        for (var end = now + seconds; now < end; now += 1 / 60.0)
        {
            lights.Step(now);
            Assert.InRange(screen.There.Count, 0, GroundLights.Most);
        }
    }

    [Fact]
    public void ALightComesGoesOnAndIsOutWhenTheFireIs()
    {
        Screen screen = new();
        GroundLights lights = new(screen);
        var now = 10.0;
        lights.Burns(new(5, 0, 0), 4, 12);
        lights.Step(now);
        var light = Assert.Single(screen.There).Value;
        Assert.Equal((12f, 0f), (light.Metres, light.Share));
        For(lights, screen, ref now, 0.25);
        Assert.InRange(light.Share, 0.4f, 0.6f);
        For(lights, screen, ref now, 0.5);
        Assert.Equal(1, light.Share);
        // Fire is held on the same place: the same light goes on.
        lights.Burns(new(5.5, 0, 1), 4, 12);
        For(lights, screen, ref now, 2.6);
        Assert.Equal(1, light.Share);
        For(lights, screen, ref now, 1);
        Assert.InRange(light.Share, 0.01f, 0.99f);
        For(lights, screen, ref now, 1);
        Assert.Empty(screen.There);
        Assert.Equal((1, 0, false), (screen.Begun, screen.Popped, lights.Any));
    }

    [Fact]
    public void AFireThatIsBlownOutHasNoLightAnyMore()
    {
        Screen screen = new();
        GroundLights lights = new(screen);
        var now = 0.0;
        lights.Burns(new(5, 0, 0), 8, 12);
        lights.Burns(new(30, 0, 0), 8, 12);
        For(lights, screen, ref now, 1);
        lights.Douses(new(5, 0, 0));
        // Where nothing burns, blowing does nothing.
        lights.Douses(new(60, 0, 0));
        For(lights, screen, ref now, 0.1);
        Assert.Equal(30, Assert.Single(screen.There).Value.At.X);
    }

    [Fact]
    public void OnlyTheNearestShine()
    {
        Screen screen = new();
        GroundLights lights = new(screen);
        var now = 0.0;
        // Two dragons, a trail each, and the rocks of a third: sixty places.
        for (var i = 0; i < 60; i++) lights.Burns(new(10 * i, 0, 0), 30, 10);
        For(lights, screen, ref now, 2);
        Assert.Equal(Enumerable.Range(0, GroundLights.Anywhere).Select(i => 10.0 * i), screen.There.Values.Select(l => l.At.X).Order());
        Assert.All(screen.There.Values, l => Assert.Equal(1, l.Share));
        // The viewer flies along them: the lights go with the viewer, one after the other, and none goes out at once.
        for (var x = 0; x <= 400; x += 2)
        {
            screen.Eye = new(x, 0, 0);
            For(lights, screen, ref now, 0.05);
        }
        For(lights, screen, ref now, 3);
        Assert.Equal(GroundLights.Anywhere, screen.There.Count);
        Assert.All(screen.There.Values, l => Assert.InRange(l.At.X, 400 - 100, 400 + 100));
        Assert.Equal(0, screen.Popped);
        // A step to and fro changes none.
        var begun = screen.Begun;
        for (var i = 0; i < 20; i++)
        {
            screen.Eye = new(400 + i % 2 * 2, 0, 0);
            For(lights, screen, ref now, 0.3);
        }
        Assert.Equal(begun, screen.Begun);
        screen.Eye = new(0, 0, 5000);
        For(lights, screen, ref now, 2);
        Assert.Empty(screen.There);
        lights.End();
        Assert.False(lights.Any);
    }

    [Fact]
    public void WhoStandsInTheMiddleOfAFireHasMoreOfThem()
    {
        Screen screen = new();
        GroundLights lights = new(screen);
        var now = 0.0;
        // A field that burns on all sides of the viewer.
        for (var i = 0; i < 169; i++) lights.Burns(new(7.5 * (i % 13 - 6), 0, 7.5 * (i / 13 - 6)), 50, 12);
        For(lights, screen, ref now, 2);
        Assert.Equal(GroundLights.Most, screen.There.Count);
        Assert.All(screen.There.Values, l => Assert.InRange(l.At.DistanceTo(screen.Eye), 0, GroundLights.Round));
        // From up in the air it is only light over there.
        screen.Eye = new(0, 60, 0);
        For(lights, screen, ref now, 3);
        Assert.Equal(GroundLights.Anywhere, screen.There.Count);
        Assert.Equal(0, screen.Popped);
    }

    [Fact]
    public void ItIsKnownWhichPlacesStillBurn()
    {
        Screen screen = new();
        GroundLights lights = new(screen);
        var now = 0.0;
        // A long place, turned to +X: fire at its far end, and beside it.
        BurntMark place = new(1, new(100, 0, 0), MathF.PI / 2, 8, 3.5f);
        lights.Burns(new(107, 1, 0), 4, 10);
        lights.Burns(new(100, 0, 12), 30, 10);
        For(lights, screen, ref now, 3);
        Assert.True(lights.Burns(place));
        Assert.False(lights.Burns(place with { Yaw = 0 }));
        For(lights, screen, ref now, 0.5);
        Assert.False(lights.Burns(place));
    }

    [Fact]
    public void AlsoOfVeryManyFiresTheNearOnesAreKnownToBurn()
    {
        Screen screen = new();
        GroundLights lights = new(screen);
        var now = 0.0;
        for (var i = 0; i < 2 * GroundLights.Kept; i++) lights.Burns(new(3 * i, 0, 0), 10, 10);
        For(lights, screen, ref now, 2);
        // Only the first few have a light, and over a hundred flames more stand near.
        for (var i = 0; i < GroundLights.Kept - 5; i++) Assert.True(lights.Burns(new BurntMark(1, new(3 * i, 0, 0), 0, 3, 3)));
        Assert.False(lights.Burns(new BurntMark(1, new(3 * (GroundLights.Kept + 10), 0, 0), 0, 3, 3)));
    }

    [Fact]
    public void WhereNoEffectIsLeftALightIsNotTriedInEveryPicture()
    {
        Screen screen = new() { Works = false };
        GroundLights lights = new(screen);
        var now = 0.0;
        lights.Burns(new(5, 0, 0), 20, 10);
        For(lights, screen, ref now, 3);
        Assert.InRange(screen.Begun, 2, 14);
        screen.Works = true;
        For(lights, screen, ref now, 1);
        Assert.Equal(1, Assert.Single(screen.There).Value.Share);
    }

    [Fact]
    public void ItIsBrightFromBeforeSunriseUntilAfterSunset()
    {
        Assert.Equal([false, false, true, true, true, false], new[] { 0.0, 5.4, 5.6, 12, 20.4, 20.6 }.Select(h => Daylight.Bright(h, 6, 20)));
    }

    [Fact]
    public void AWordGoesOverTheWireAsItWas()
    {
        DragonBurnsWord word = new(new(1, 2, 3), Quaternion.CreateFromYawPitchRoll(1, 0.2f, 0), 4);
        var w = new NetWriter();
        word.Encode(w);
        var r = new NetReader(w.ToArray());
        Assert.Equal(word, DragonBurnsWord.Decode(ref r));
        // In a trench: how its flames stand.
        word = word with { Ground = [0, 0.5f, 1, -0.5f, 0, 0.25f, 30] };
        w = new NetWriter();
        word.Encode(w);
        r = new NetReader(w.ToArray());
        var again = DragonBurnsWord.Decode(ref r);
        Assert.Equal(word.Ground, again.Ground);
        Assert.True(again.Sound);
        Assert.False((word with { Ground = [float.NaN] }).Sound);
    }
}
