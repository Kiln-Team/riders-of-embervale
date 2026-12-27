// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace WarHorse.Tests;

/// <summary>How a trap goes off (<see cref="TrapPlay"/>): what is shown in which second, and that nothing is left over.</summary>
public sealed class TrapPlayTests
{
    private const double Step = 1 / 30.0;

    internal sealed class Stage : ITrapStage
    {
        internal double Now;
        internal bool Works = true, There, Even = true, Late;
        internal readonly List<(double At, string What)> Seen = [];
        internal NetWorn Worn;
        internal bool Torn;
        private void Say(string what) => Seen.Add((Now, what));

        /// <summary>Something of what moves has failed.</summary>
        internal bool Broke;
        public bool Can => Works && !Broke;
        public bool Lost => Broke;
        public void Stays(HuntNet net) => Say("stays " + net);
        public void Comes() => Say("comes");
        public bool Ready => Can && There;
        public bool Fits => Even;
        public bool Dresses => true;
        public void Net(string state) => Say(state);
        public void Posts(string state) => Say("posts " + state);
        public void NetIsGone() => Say("net gone");
        public void PostsAreGone() => Say("posts gone");
        public void NetLies() => Say("net lies");
        public bool Wears(NetWorn look)
        {
            if (Late) return false;
            Worn = look;
            Say("wears " + look);
            return true;
        }
        public bool Frays()
        {
            if (Late) return false;
            Torn = true;
            Say("frays");
            return true;
        }
        public void Flings(string? look, float how = 0, float gone = 0) => Say(look is null ? "flings nothing" : FormattableString.Invariant($"flings {look} {how} {gone}"));

        /// <summary>Since that second: what was said, without the seconds.</summary>
        internal string[] Since(double at) => [.. Seen.Where(s => s.At >= at - Step / 2).Select(s => s.What)];
        internal double When(string what) => Seen.Last(s => s.What == what).At;
    }

    private readonly Stage _stage = new();
    private readonly TrapPlay _play;
    public TrapPlayTests() => _play = new(_stage);

    private void For(double seconds)
    {
        for (var end = _stage.Now + seconds; _stage.Now < end - Step / 2;)
        {
            _stage.Now += Step;
            _play.Step(Step);
        }
    }

    /// <summary>It stands, she is under it and it can move.</summary>
    private void Stands()
    {
        _play.Comes();
        _stage.There = true;
        For(1);
    }

    [Fact]
    public void WhatMovesTakesThePlaceOfTheStillThingsBeforeTheyGo()
    {
        For(1);
        Assert.Empty(_stage.Seen);
        Stands();
        Assert.Equal(["comes", "posts trap_waits", "trap_hangs", "posts gone", "net gone"], _stage.Since(0));
        Assert.InRange(_stage.When("net gone") - _stage.When("trap_hangs"), TrapPlay.Overlaps - Step, TrapPlay.Overlaps + Step);
    }

    [Fact]
    public void OnUnevenGroundTheStillNetHangsUntilItFalls()
    {
        _stage.Even = false;
        Stands();
        Assert.DoesNotContain("net gone", _stage.Since(0));
        var falls = _stage.Now;
        Assert.True(_play.Does(HuntNet.Falls));
        For(0.5);
        Assert.InRange(_stage.When("net gone") - falls, TrapPlay.LetsGo - Step, TrapPlay.LetsGo + 2 * Step);
    }

    [Fact]
    public void ItFallsIsWornGivesAndBursts()
    {
        Stands();
        var t = _stage.Now;
        Assert.True(_play.Does(HuntNet.Falls));
        For(5);
        Assert.Equal(["trap_falls", "posts trap_whips", $"flings {NetLooks.Falls} 0 0", "net gone", "posts gone", "wears Whole", "trap_waits", "frays", "posts trap_waits"], _stage.Since(t));
        // She has it on before the one that fell goes into the ground, 3.0 s into its clip.
        Assert.InRange(_stage.When("wears Whole") - t, TrapPlay.WornAt - Step, TrapPlay.WornAt + 2 * Step);
        Assert.True(_play.Does(HuntNet.OnHer));

        t = _stage.Now;
        Assert.True(_play.Does(HuntNet.Half));
        For(6);
        Assert.Equal(["posts trap_waits", "net gone", "posts gone", "trap_gives", $"flings {NetLooks.Gives} 0 0", "wears Half", "trap_lies_gives"], _stage.Since(t));

        t = _stage.Now;
        Assert.True(_play.Does(HuntNet.Tears));
        For(TrapPlay.BareAt - 0.1);
        Assert.Equal(NetWorn.Half, _stage.Worn);
        For(0.2);
        Assert.Equal(NetWorn.None, _stage.Worn);
        Assert.True(_play.Does(HuntNet.Burst));
        For(6);
        Assert.Equal(["posts trap_waits", "net gone", "posts gone", "trap_bursts", $"flings {NetLooks.Tears} 0 0", "wears None", "trap_lies_bursts"], _stage.Since(t));
        Assert.True(_play.Rests);
    }

    /// <summary>Beaten under the net it comes off her at once, whether all of it was there or half; and what it was throwing up just then is over.</summary>
    [Theory]
    [InlineData(false, 5.0), InlineData(true, 5.0), InlineData(false, 0.3)]
    public void BeatenItSlipsOffHer(bool half, double after)
    {
        Stands();
        _play.Does(HuntNet.Falls);
        For(after);
        if (half) _play.Does(HuntNet.Half);
        For(0.5);
        var t = _stage.Now;
        Assert.True(_play.Does(HuntNet.Slips));
        For(6);
        var seen = _stage.Since(t);
        Assert.Contains(half ? "trap_beaten_half" : "trap_beaten", seen);
        Assert.Contains("flings nothing", seen);
        Assert.Contains(FormattableString.Invariant($"flings {NetLooks.Tears} {(half ? 1 : 2)} {NetLooks.Beaten}"), seen);
        Assert.Equal(half ? "trap_lies_beaten_half" : "trap_lies_beaten", seen.Last(s => s.StartsWith("trap_", StringComparison.Ordinal)));
        Assert.Equal(NetWorn.None, _stage.Worn);
        Assert.True(_stage.Torn);
        Assert.DoesNotContain("wears Whole", seen);
    }

    /// <summary>Beaten while she tears loose. As long as the half of the net is on her it slips off; from then on the rags go on flying as they were, and no whole net comes back.</summary>
    [Theory]
    [InlineData(0.5, true), InlineData(1.8, true), InlineData(2.0, false), InlineData(2.8, false)]
    public void BeatenWhileTheRopesTear(double after, bool slips)
    {
        Stands();
        _play.Does(HuntNet.Falls);
        For(5);
        _play.Does(HuntNet.Half);
        For(6);
        _play.Does(HuntNet.Tears);
        For(after);
        var t = _stage.Now;
        Assert.True(_play.Does(HuntNet.Slips));
        For(8);
        var seen = _stage.Since(t + Step);
        Assert.DoesNotContain("trap_beaten", _stage.Since(0));
        Assert.Equal(slips, _stage.Since(0).Contains("trap_beaten_half"));
        Assert.Equal(slips, _stage.Since(0).Contains("flings nothing"));
        Assert.Equal([slips ? "trap_lies_beaten_half" : "trap_lies_bursts"], seen.Where(s => s.StartsWith("trap_", StringComparison.Ordinal)));
        Assert.Equal(NetWorn.None, _stage.Worn);
        Assert.True(_play.Rests);
    }

    [Fact]
    public void WithoutHerItFallsAlone()
    {
        Stands();
        var t = _stage.Now;
        Assert.True(_play.Does(HuntNet.OnTheGround));
        For(6);
        Assert.Equal(["trap_alone", "posts trap_whips", $"flings {NetLooks.Falls} 1 0", "net gone", "posts gone", "trap_lies_alone", "posts trap_waits"], _stage.Since(t));
        Assert.Equal(NetWorn.None, _stage.Worn);
        Assert.False(_stage.Torn);
    }

    /// <summary>Nobody came before it was let go: it is loaded only now.</summary>
    [Theory]
    [InlineData(1.0, "trap_alone"), InlineData(60.0, "net lies")]
    public void LetGoBeforeAnyDragonCameItFallsAsSoonAsItCan(double loads, string then)
    {
        Assert.True(_play.Does(HuntNet.OnTheGround));
        for (var s = 0.0; s < 5; s += 0.1)
        {
            _stage.There = s >= loads;
            For(0.1);
        }
        Assert.Equal("comes", _stage.Seen[0].What);
        Assert.Contains(then, _stage.Since(0));
        Assert.Single(_stage.Seen, s => s.What is "trap_alone" or "net lies");
        Assert.InRange(_stage.When(then), 0.9, TrapPlay.WaitsFor + 0.2);
    }

    [Fact]
    public void WhereNothingCanMoveTheStillThingsShowIt()
    {
        _stage.Works = false;
        _play.Comes();
        For(1);
        Assert.False(_play.Does(HuntNet.Falls));
        Assert.False(_play.Does(HuntNet.OnHer));
        // There is no still thing for these.
        Assert.True(_play.Does(HuntNet.Half));
        Assert.True(_play.Does(HuntNet.Tears));
        Assert.False(_play.Does(HuntNet.Burst));
        For(3);
        Assert.Equal(["comes"], _stage.Since(0));
        Assert.True(_play.Rests);
    }

    [Fact]
    public void ALookThatCouldntBeGivenIsGivenLater()
    {
        Stands();
        _play.Does(HuntNet.Falls);
        _stage.Late = true;
        For(5);
        Assert.Equal(NetWorn.None, _stage.Worn);
        _stage.Late = false;
        For(0.5);
        Assert.Equal((NetWorn.Whole, true), (_stage.Worn, _stage.Torn));
        // The trap is taken away in the middle: she gets her own look back, however long that takes.
        _stage.Late = true;
        _play.Ends();
        For(1);
        Assert.False(_play.Rests);
        _stage.Late = false;
        For(0.5);
        Assert.Equal(NetWorn.None, _stage.Worn);
        Assert.True(_play.Rests);
    }

    /// <summary>What the code asks for is there, and is cooked from what art/trap makes.</summary>
    [Fact]
    public void ItsStatesAndLooksAreMade()
    {
        static JsonElement Read(params string[] path) => JsonDocument.Parse(File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path]))).RootElement;
        var moves = Read("blocks", "trap-moves.animations.json").GetProperty("animations");
        var states = moves.GetProperty("trap-net-moves").GetProperty("states").EnumerateObject().Select(s => s.Name).ToHashSet();
        Assert.Superset(new HashSet<string>(["trap_waits", "trap_hangs", "trap_falls", "trap_alone", "trap_gives", "trap_bursts", "trap_beaten", "trap_beaten_half", "trap_lies_alone", "trap_lies_gives", "trap_lies_bursts", "trap_lies_beaten", "trap_lies_beaten_half"]), states);
        foreach (var post in TrapParts.Posts) Assert.True(moves.GetProperty(post["kiln-warhorse.".Length..] + "-moves").GetProperty("states").TryGetProperty("trap_whips", out _));
        var creatures = Read("blocks", "trap-moves.creatures.json").GetProperty("creatures");
        Assert.All(TrapParts.Posts.Select(TrapMoves.PostOf).Append(TrapMoves.Net), name => Assert.True(creatures.TryGetProperty(name, out _), name));
        var steps = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Where(s => s.TryGetProperty("name", out _)).ToLookup(s => s.GetProperty("name").GetString()!);
        foreach (var model in TrapMoves.Worn.SelectMany(w => new[] { w.Whole, w.Half }).Append(TrapMoves.Rags))
            Assert.All([steps[model].Single().GetProperty("gltf").GetString()!, .. steps[model].Single().GetProperty("lods").EnumerateArray().Select(l => l.GetString()!)], f => Assert.StartsWith("../models/", f, StringComparison.Ordinal));
        // The torn one is another look of the same creature, so it has to have its joints.
        Assert.Equal("trap_net", steps[TrapMoves.Rags].Single().GetProperty("skeleton").GetString());
    }

    /// <summary>
    /// Kiln keeps creatures and things in one list of names and leaves out whichever comes second: in the lab the still net and posts were creatures
    /// that walked about and stayed, because the moving ones had their names.
    /// </summary>
    [Fact]
    public void NoCreatureHasTheNameOfAThing()
    {
        static IEnumerable<JsonElement> All(string folder) => Directory.EnumerateFiles(Path.Combine(AssetAndProjectTests.RepoRoot, folder), "*.json", SearchOption.AllDirectories)
            .Select(f => JsonDocument.Parse(File.ReadAllText(f), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }).RootElement).Where(e => e.ValueKind == JsonValueKind.Object);
        var creatures = All("blocks").Where(e => e.TryGetProperty("creatures", out _)).SelectMany(e => e.GetProperty("creatures").EnumerateObject()).Select(c => $"{HorseKinds.ModId}.{c.Name}").ToArray();
        var things = All("content").Where(e => e.TryGetProperty("templates", out var t) && t.TryGetProperty("add", out _)).SelectMany(e => e.GetProperty("templates").GetProperty("add").EnumerateArray()).Select(t => t.GetProperty("name").GetString()!).ToArray();
        Assert.Superset(new HashSet<string>(TrapParts.All), things.ToHashSet());
        Assert.Contains($"{HorseKinds.ModId}.{TrapMoves.Net}", creatures);
        Assert.Empty(creatures.Concat(things).GroupBy(name => name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key));
    }
}
