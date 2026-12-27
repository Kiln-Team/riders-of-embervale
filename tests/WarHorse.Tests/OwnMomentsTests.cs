// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The moments of her flight, as the air, the view and her rider take them.</summary>
public class OwnMomentsTests
{
    private const double Tick = 1 / 60.0;

    private sealed class Flight
    {
        internal readonly OwnMoments Moments = new();
        internal readonly List<(string What, double At, double Hard)> Once = [];
        internal double Clock;

        /// <summary>One clip from its beginning, for so long.</summary>
        internal Flight Fly(string clip, double seconds, double speed, double path = 0, double load = 1, double height = double.PositiveInfinity)
        {
            var it = OwnAirClips.Of(clip) ?? throw new InvalidOperationException(clip);
            for (var at = 0.0; at < seconds - 1e-9; at += Tick) Step(new(it, at, speed, path, 0, load, height));
            return this;
        }

        internal void Step(in OwnFlown now)
        {
            Clock += Tick;
            Moments.Step(Tick, now);
            if (Moments.Stroke > 0) Once.Add(("stroke", Clock, Moments.Stroke));
            if (Moments.Boost) Once.Add(("boost", Clock, 1));
            if (Moments.Tucks) Once.Add(("tucks", Clock, 1));
            if (Moments.Shuts) Once.Add(("shuts", Clock, 1));
            if (Moments.Opens > 0) Once.Add(("opens", Clock, Moments.Opens));
            if (Moments.Tops > 0) Once.Add(("tops", Clock, Moments.Tops));
        }

        internal string Said => string.Join(" ", Once.Select(o => o.What));
    }

    [Fact]
    public void EveryClipARiderCanSeeHerFlyInIsKnownByItsState()
    {
        foreach (var show in OwnClipSet.Made.All.Where(s => s.Clip.Name.StartsWith("ride_", StringComparison.Ordinal) || OwnClipSet.IsFire(s.Clip)))
        {
            if (DragonTables.Of(show.Clip.Name) is null || show.Clip.Name is "burn_stand" || show.Clip.Name.Contains("walk", StringComparison.Ordinal) || show.Clip.Name.Contains("step", StringComparison.Ordinal)) continue;
            var names = new List<string?> { show.Clip.Name, show.Out, show.Again, show.On, show.Low?.Clip.Name };
            if (OwnClipSet.IsFire(show.Clip)) names.AddRange([OwnClipSet.HeldBack(show.On!), OwnClipSet.HeldFull(show.On!), OwnClipSet.LetGo(show.On!)]);
            foreach (var name in names.OfType<string>())
            {
                var (clip, goesOn) = Assert.NotNull(OwnAirClips.Shown(PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, name))));
                Assert.Equal(name == show.Low?.Clip.Name ? name : show.Clip.Name, clip.Name);
                Assert.Equal(name != show.Clip.Name && name != show.Out && name != show.Again && name != show.Low?.Clip.Name, goesOn);
            }
        }
        Assert.All(OwnClipSet.Made.Soars, soar => Assert.Equal(OwnLook.Glide, OwnAirClips.Of(soar)?.Look));
        // On her feet she doesn't fly.
        Assert.Null(OwnAirClips.Shown(PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, "stand"))));
        Assert.Null(OwnAirClips.Shown(PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, "burn_stand"))));
    }

    [Fact]
    public void EveryStrokeIsSaidOnceAndTheHardOnesHarder()
    {
        var beats = new Flight().Fly("ride_beat", 10.4, 35);
        Assert.Equal(4, beats.Once.Count);
        Assert.All(beats.Once, o => Assert.Equal(("stroke", 0.55), (o.What, o.Hard)));
        var race = new Flight().Fly("ride_race", 7, 56);
        Assert.Equal(4, race.Once.Count(o => o.What == "stroke" && o.Hard == 1));
        Assert.Empty(new Flight().Fly("ride_glide", 5, 27).Once);
    }

    [Fact]
    public void ABoostSucksTheAirAwayAndThenThrowsItBack()
    {
        var flight = new Flight().Fly("ride_glide", 6, 30).Fly("ride_surge", 0.43, 30);
        Assert.Empty(flight.Once);
        Assert.InRange(flight.Moments.Gasp, 0.9, 1);
        var whole = new Flight().Fly("ride_glide", 6, 30).Fly("ride_surge", 1.6, 36);
        Assert.Equal("boost stroke", whole.Said);
        Assert.InRange(whole.Once[0].At, 6.43, 6.48);
        Assert.InRange(whole.Moments.Gasp, 0, 0.01);
    }

    [Fact]
    public void OutOfADeepFastDiveHerWingsSlamOpenAndOutOfADipTheyDont()
    {
        var deep = new Flight().Fly("ride_glide", 2, 28).Fly("ride_tuck", 1.1, 34, -40).Fly("ride_dive", 1, 48, -50).Fly("ride_fold", 0.9, 60, -60).Fly("ride_plunge", 2, 70, -70).Fly("ride_burst", 1.8, 66, -20, 5);
        Assert.Equal("tucks shuts opens", deep.Said);
        Assert.InRange(deep.Once[^1].Hard, 0.95, 1);
        // At the moment her wings catch her, not as the clip begins.
        Assert.InRange(deep.Once[^1].At - 7 - OwnAirClips.Of("ride_burst")!.Opens, 0, 0.05);
        var dip = new Flight().Fly("ride_tuck", 0.6, 30, -34).Fly("ride_unfold", 1.5, 31);
        Assert.Equal("tucks", dip.Said);
        // A short one from the boost is something between.
        var half = new Flight().Fly("ride_tuck", 1.1, 50, -40).Fly("ride_dive", 0.8, 56, -40).Fly("ride_unfold", 1.5, 56, 0, 4);
        Assert.InRange(Assert.Single(half.Once, o => o.What == "opens").Hard, 0.4, 0.8);
    }

    [Fact]
    public void OneThatShutsHerWingsAgainAtOnceIsInTheSameDive()
    {
        var flight = new Flight().Fly("ride_tuck", 1.1, 60, -50).Fly("ride_unfold", 0.15, 60, -40).Fly("ride_dive", 1, 60, -50).Fly("ride_unfold", 1.5, 60);
        Assert.Equal("tucks opens", flight.Said);
    }

    [Fact]
    public void AHighSteepClimbHasATopAndASlowOrSmallOneHasNone()
    {
        var high = new Flight().Fly("ride_glide", 2, 50, 60).Fly("ride_glide", 0.5, 30, 20);
        Assert.Empty(high.Once);
        high.Fly("ride_glide", 1, 24, 5);
        Assert.InRange(Assert.Single(high.Once).Hard, 0.9, 1);
        // Straight over into a dive it is said as her wings shut.
        var over = new Flight().Fly("ride_glide", 2, 50, 60).Fly("ride_glide", 0.5, 30, 20).Fly("ride_tuck", 1.1, 28, 12).Fly("ride_dive", 1, 30, -30);
        Assert.Equal("tucks tops", over.Said);
        Assert.InRange(over.Once[1].At, 2.7, 2.8);
        // It took her too long; it was a small one; she has landed.
        Assert.Empty(new Flight().Fly("ride_glide", 2, 50, 60).Fly("ride_glide", 4.5, 30, 15).Fly("ride_glide", 1, 24, 0).Once);
        Assert.Empty(new Flight().Fly("ride_glide", 0.4, 30, 28).Fly("ride_glide", 1, 24, 0).Once);
        var lands = new Flight().Fly("ride_glide", 2, 50, 60);
        lands.Step(new(null, 0, 0, 0, 0, 1));
        Assert.Empty(lands.Fly("ride_glide", 1, 24, 0).Once);
    }

    [Fact]
    public void ALongClimbIsFeltSlowly()
    {
        Assert.InRange(new Flight().Fly("ride_drive", 1.2, 40, 50).Moments.Climbs, 0.55, 0.7);
        Assert.InRange(new Flight().Fly("ride_drive", 8, 40, 50).Moments.Climbs, 0.98, 1);
        Assert.Equal(0, new Flight().Fly("ride_drive", 8, 40, 10).Moments.Climbs);
    }

    [Fact]
    public void WhatGoesOnBuildsUpSlowlyAndFadesMoreSlowly()
    {
        var flight = new Flight().Fly("ride_glide", 3, 26);
        Assert.InRange(flight.Moments.Wind, 0.4, 0.6);
        Assert.Equal(0, flight.Moments.Rush);
        Assert.Equal(0, flight.Moments.Roar);
        Assert.InRange(flight.Fly("ride_race", 0.25, 58).Moments.Rush, 0.2, 0.5);
        Assert.InRange(flight.Fly("ride_race", 3, 58).Moments.Rush, 0.98, 1);
        Assert.InRange(flight.Fly("ride_glide", 0.5, 27).Moments.Rush, 0.5, 0.8);
    }

    [Fact]
    public void VapourPoursOffHerWingsByWhatTheyHold()
    {
        Assert.InRange(new Flight().Fly("ride_glide", 3, 46, 0, 1.4).Moments.Pour, 0, 0.001);
        Assert.InRange(new Flight().Fly("ride_glide", 3, 46, 0, 4.6).Moments.Pour, 0.95, 1);
        // So slow the air has none to give.
        Assert.Equal(0, new Flight().Fly("ride_glide", 3, 14, 0, 4.6).Moments.Pour);
    }

    [Fact]
    public void WhileSheAimsHerFireAThirdOfItIsLeft()
    {
        var free = new Flight().Fly("ride_race", 4, 60, 0, 5).Moments;
        var aims = new Flight().Fly("burn_drive", 4, 60, 0, 5).Moments;
        Assert.Equal(free.Rush / 3, aims.Rush, 2);
        Assert.Equal(free.Pour / 3, aims.Pour, 2);
        Assert.Equal(free.Wind, aims.Wind, 6);
        Assert.Equal(new Flight().Fly("ride_dive", 6, 70, -60).Moments.Cone / 3, new Flight().Fly("burn_dive", 6, 70, -60).Moments.Cone, 2);
    }

    [Fact]
    public void OnlyNearTheGroundIsSheLow()
    {
        Assert.Equal(0, new Flight().Fly("ride_glide", 2, 30).Moments.Low);
        Assert.Equal(0, new Flight().Fly("ride_glide", 2, 30, 0, 1, double.NaN).Moments.Low);
        Assert.Equal(0, new Flight().Fly("ride_glide", 2, 30, 0, 1, 40).Moments.Low);
        Assert.InRange(new Flight().Fly("ride_glide", 3, 30, 0, 1, 4).Moments.Low, 0.95, 1);
    }

    [Fact]
    public void OnTheGroundAllOfItFades()
    {
        var flight = new Flight().Fly("ride_dive", 4, 70, -60);
        for (var i = 0; i < 600; i++) flight.Step(new(null, 0, 0, 0, 0, 1));
        var m = flight.Moments;
        Assert.All(new[] { m.Wind, m.Roar, m.Rush, m.Pour, m.Cone, m.Strain, m.Low, m.Gasp, m.Climbs }, level => Assert.InRange(level, 0, 0.01));
        // And it was no pull-out.
        Assert.DoesNotContain(flight.Once, o => o.What == "opens");
    }
}
