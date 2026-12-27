// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>The dragon-sized flyer of the tests (<see cref="Drake"/>): it is read, and what it shows and hears of its flight is its own.</summary>
public sealed class DrakeTests
{
    [Fact]
    public void ItIsReadWithoutAFaultAndFliesWithWhatItHasClipsFor()
    {
        using var lives = Drake.Lives();
        Assert.Empty(Mounts.Faults);
        var air = Drake.Mount.Air!;
        Assert.Equal([AirLook.Glide, AirLook.Flap, AirLook.FlapHard, AirLook.Stoop, AirLook.Harder, AirLook.Easier, AirLook.Tuck, AirLook.Unfurl,
            AirLook.TakeOff, AirLook.Landing, AirLook.TakeOffRun, AirLook.TouchDownRun, AirLook.Crash, AirLook.CrashDown], air.Looks.All.Order());
        Assert.Equal((true, false, false, false), (air.Wings.CanBoost, air.Wings.CanBeat, air.Wings.CanRoll, air.Wings.CanStartFromWater));
        Assert.Equal(AirLook.Glide, air.Looks.Shows(AirLook.Hover));

        var (its, theirs) = (air.Wings, Mounts.Find("pegasus")!.Air!.Wings);
        Assert.True(its.Settles > theirs.Settles && its.Fastest > theirs.Fastest);
        Assert.True(its.Steepest < theirs.Steepest);
        Assert.All(new[] { 0.0, 20, 40 }, speed => Assert.True(Wings.At(its.TightTurns, speed) < Wings.At(theirs.TightTurns, speed) / 2, $"{speed} m/s"));
        Assert.True(its.BodyRadius > theirs.BodyRadius);
    }

    [Fact]
    public void ItsMarksAndItsCameraAreItsOwn()
    {
        using var lives = Drake.Lives();
        var (its, pegasus) = (Drake.Mount.Air!.Marks, Mounts.Find("pegasus")!.Air!.Marks);
        static string[] Named(AirMarks marks) =>
            [.. marks.Once.Concat(marks.Running).Concat(marks.Ground!.Effects).Select(effect => effect.Look), marks.Wind!.Rush!, marks.Wind.Roar!, .. marks.Stroke, .. marks.Hushed];
        Assert.All(Named(its), name => Assert.StartsWith("drake-", name));
        Assert.Empty(Named(its).Intersect(Named(pegasus)));
        Assert.Null(its.Loose);                                 // no feathers
        Assert.Null(its.Breath);                                // and no hover to breathe in
        Assert.True(its.Far > pegasus.Far && its.Ground!.Low > pegasus.Ground!.Low);

        foreach (var feel in new[] { FlightFeel.Full, FlightFeel.Calm }) Assert.NotEqual(pegasus.Camera(feel)!.BySpeed, its.Camera(feel)!.BySpeed);
        var (wide, near) = (its.Camera(FlightFeel.Full)!, pegasus.Camera(FlightFeel.Full)!);
        Assert.True(wide.At(58).Back > near.At(45).Back);
        Assert.True(wide.Boost.Back > near.Boost.Back);
    }

    [Fact]
    public void NothingInItNamesThePegasus()
    {
        Assert.DoesNotContain("pegas", Drake.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("pegas", Mounts.Files()["horse"], StringComparison.OrdinalIgnoreCase);        // what it is like on the ground
    }
}
