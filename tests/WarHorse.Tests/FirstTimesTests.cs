// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The list of what a server was seen to compile in the middle of its steps (src/first-times.txt).</summary>
public sealed class FirstTimesTests
{
    private static readonly FirstTimes Times = new([typeof(FirstTimes).Assembly, typeof(EntityId).Assembly, typeof(Spawn).Assembly, typeof(object).Assembly, typeof(HashSet<>).Assembly, typeof(Enumerable).Assembly]);

    public static TheoryData<string, Type> Names() => new()
    {
        { "WarHorse.WarmUp", typeof(WarmUp) },
        { "System.Collections.Generic.Dictionary`2[Kiln.EntityId,System.__Canon]", typeof(Dictionary<EntityId, object>) },
        { "System.Collections.Generic.Dictionary`2+Enumerator[System.__Canon,System.ValueTuple`2[Kiln.EntityId,System.Nullable`1[System.Double]]]", typeof(Dictionary<object, (EntityId, double?)>.Enumerator) },
        { "System.Collections.Generic.List`1[System.Int32[]]", typeof(List<int[]>) },
    };

    [Theory]
    [MemberData(nameof(Names))]
    public void ATypeIsFoundByTheNameDotNetGivesIt(string name, Type type) => Assert.Equal([type], Times.TypesOf(name));

    [Theory]
    [InlineData("WarHorse.NoSuchThing"), InlineData("System.Collections.Generic.Dictionary`2"), InlineData("System.Collections.Generic.Dictionary`2[Kiln.NoSuchThing,System.Int32]"), InlineData("System.Nullable`1[System.__Canon]")]
    [InlineData("System.Collections.Generic.List`1[System.Int32"), InlineData("System.Collections.Generic.List`1[System.Int32]]"), InlineData("")]
    public void WhatIsNotThereIsPassedOver(string name) => Assert.Empty(Times.TypesOf(name));

    [Fact]
    public void ALineNamesATypeAndItsMethods()
    {
        Assert.Equal([".ctor", "Add"], Times.Methods("System.Collections.Generic.HashSet`1[Kiln.EntityId]\tAdd NoSuchMethod .ctor").Select(m => m.Name).Distinct().Order(StringComparer.Ordinal));
        Assert.Empty(Times.Methods("System.Collections.Generic.HashSet`1[Kiln.EntityId]"));
    }

    /// <summary>Kiln builds some of its sources into several of its libraries, and the log doesn't say whose was compiled.</summary>
    [Fact]
    public void ATypeThatSeveralLibrariesHaveIsTakenFromAllOfThem()
    {
        const string Shared = "Kiln.ReflectedEnum`1[Kiln.Biome]";
        FirstTimes times = new(typeof(FirstTimes).Assembly.GetReferencedAssemblies().Where(a => a.Name!.StartsWith("Kiln.", StringComparison.Ordinal)).Select(System.Reflection.Assembly.Load));
        var types = times.TypesOf(Shared);
        Assert.True(types.Count > 1, $"{types.Count}");
        Assert.Equal(types.Count, types.Select(t => t.Assembly).Distinct().Count());
    }

    /// <summary>It was written down on one Kiln and is read on many. When most of it is gone it is time to let the lab write it anew (lab/first_times.py).</summary>
    [Fact]
    public void MostOfTheListIsStillThere()
    {
        var times = FirstTimes.OfTheGame();
        var lines = FirstTimes.Lines().ToArray();
        string[] gone = [.. lines.Where(l => !times.Methods(l).Any())];
        Assert.NotEmpty(lines);
        Assert.True(gone.Length < lines.Length / 4, $"{gone.Length} of {lines.Length}:\n" + string.Join("\n", gone.Take(60)));
    }
}
