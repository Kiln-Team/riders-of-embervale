// SPDX-License-Identifier: MIT
using System.Diagnostics;
using Xunit;

namespace WarHorse.Tests;

public class JobTimesTests
{
    [Fact]
    public void AJobIsCountedAndStartsAnewOnceItWasAsked()
    {
        JobCost cost = new("The horses", Side.World);
        cost.Add(Stopwatch.Frequency / 1000, 2048);
        cost.Add(Stopwatch.Frequency / 500, 0);
        var sum = cost.Take();
        Assert.Equal((2, 3, 2, 2), (sum.Runs, Math.Round(sum.Ms, 3), Math.Round(sum.Longest, 3), sum.Kb));
        Assert.Equal(new JobSum("The horses", Side.World, 0, 0, 0, 0), cost.Take());
    }

    [Fact]
    public void EveryJobThatGoesThroughAloneIsCountedAlsoWhenItFails()
    {
        Alone one = new("A job of JobTimesTests", () => null) { Side = Side.World };
        JobTimes.Closely = true;
        try
        {
            one.Does(() => GC.KeepAlive(new byte[10_000]));
            one.Does(() => throw new InvalidOperationException());
            one.Does(() => { });  // rests
        }
        finally { JobTimes.Closely = false; }
        var sum = Assert.Single(JobTimes.Take(), j => j.What == "A job of JobTimesTests");
        Assert.True(sum is { Side: Side.World, Runs: 2, Kb: > 9 }, sum.ToString());
    }

    [Fact]
    public void OneRunInSixteenIsTimedUnlessSomebodyLooksCloser()
    {
        Assert.Equal([0u, 16u, 32u], Enumerable.Range(0, 40).Select(i => (uint)i).Where(JobTimes.Counts));
        Assert.True(JobTimes.Counts(uint.MaxValue - 15));  // and it goes on after the last number
    }

    [Fact]
    public void TheLineNamesTheDearestJobsAndTheLongestStep()
    {
        JobSum[] jobs = [new("The mounts at home", Side.World, 1000, 200, 1.5, 4000), new("The places of the mounts", Side.World, 1000, 100, 11.26, 0), new("The traps", Side.World, 1000, 1, 0.1, 0)];
        Assert.Equal("Time this mod took in the world's step within 5 min: 0.301 ms and 4.0 KB a step. Most of it: The mounts at home 0.200, The places of the mounts 0.100, The traps 0.001. "
            + "The longest step 12.8 ms, the longest job 11.3 ms: The places of the mounts.", JobTimes.Line(jobs, 5, 12.8));
        Assert.Contains("on this screen", JobTimes.Line([new("The dragon's bar", Side.Screen, 10, 5, 1, 0)], 5));
        Assert.Contains("beside the game within 5 min: 0.500 ms and 0.0 KB a round", JobTimes.Line([new("The thoughts of a herd", Side.Beside, 10, 5, 1, 0)], 5));
    }

    [Fact]
    public void LittleSaysNothingUnlessOneStepWasLong()
    {
        JobSum[] jobs = [new("The traps", Side.World, 1000, 1, 0.1, 0)];
        Assert.Null(JobTimes.Line(jobs, 5, 2));
        Assert.NotNull(JobTimes.Line(jobs, 5, 8));
        Assert.Null(JobTimes.Line([], 5));
    }
}
