// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A horse in saddle and bridle alone: leather where the clips have plates, and only there.</summary>
public sealed class TackSoundsTests
{
    private static readonly EntityId Bare = new(2048), Armoured = new(2049);

    private readonly HashSet<EntityId> _tack = [Bare], _nothing = [];
    private readonly List<(SoundId, EntityId)> _played = [];
    private readonly List<string> _warned = [];
    private readonly TackSounds _sounds;
    private Func<SoundId, EntityId, WorldPosition?, float>? _game;
    private Func<string, SoundId> _cue = Id;
    private bool _can = true, _found = true;
    private int _asked, _ended;

    public TackSoundsTests() => _sounds = new(name => _cue(name), _tack.Contains, _nothing.Contains, () => _can, heard =>
    {
        _asked++;
        if (!_found) return null;
        _game = heard;
        return new Ends(() => _ended++);
    }, (sound, horse) => _played.Add((sound, horse)), _warned.Add);

    private sealed class Ends(Action end) : IDisposable
    {
        public void Dispose() => end();
    }

    private static SoundId Id(string cue) => new(BlockIds.Derive(HorseKinds.ModId, "cue", cue));

    [Fact]
    public void PlatesAreLeatherOnAHorseInTackAndPlatesOnOneInArmour()
    {
        _sounds.Tick(0.05, true);
        foreach (var (plates, leather) in HorseSounds.InPlainTack)
        {
            Assert.Equal(1, _game!(Id(plates), Armoured, null));
            Assert.Equal(0, _game(Id(plates), Bare, null));
            _sounds.Tick(0.05, true);
            Assert.Equal((Id(leather), Bare), Assert.Single(_played));
            _played.Clear();
        }
        // The walk is leather as it is, and nothing else of it changes.
        foreach (var other in new[] { "tack-walk", "tack-shift", "hoof-trot", "snort", "leather-trot" }) Assert.Equal(1, _game!(Id(other), Bare, null));

        // An armour goes on the same body: from then on it rattles.
        _tack.Remove(Bare);
        Assert.Equal(1, _game!(Id("tack-trot"), Bare, null));
        _sounds.Tick(0.05, false);
        Assert.Empty(_played);
        _sounds.End();
        Assert.Equal(1, _ended);
    }

    /// <summary>A pegasus without an armour, or a wild one: its clips are those of the others, with everything that creaks and rattles in them.</summary>
    [Fact]
    public void NothingCreaksOnOneThatWearsNothing()
    {
        _tack.Clear();
        _nothing.Add(Bare);
        _sounds.Tick(0.05, true);
        foreach (var cue in HorseSounds.OfTack)
        {
            Assert.Equal(0, _game!(Id(cue), Bare, null));
            Assert.Equal(1, _game(Id(cue), Armoured, null));
        }
        foreach (var other in new[] { "hoof-trot", "snort", "wing-beat", "mount" }) Assert.Equal(1, _game!(Id(other), Bare, null));
        _sounds.Tick(0.05, true);
        Assert.Empty(_played);                                          // and no leather in its place
        _nothing.Clear();
        Assert.Equal(1, _game!(Id("tack-gallop"), Bare, null));
    }

    /// <summary>Whatever the clips of horse and pegasus have of a saddle is on that list.</summary>
    [Fact]
    public void AllThatSoundsLikeASaddleIsKnown()
    {
        using var cook = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json")));
        var cues = cook.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "cue").Select(s => s.GetProperty("name").GetString()!);
        Assert.Equal(cues.Where(name => name.StartsWith("tack-", StringComparison.Ordinal)).Order(StringComparer.Ordinal), HorseSounds.OfTack.Order(StringComparer.Ordinal));
        Assert.Subset(HorseSounds.OfTack.ToHashSet(), HorseSounds.InPlainTack.Keys.ToHashSet());
    }

    [Fact]
    public void NobodyListensBeforeTheFirstOneOrWhereKilnHasNoEar()
    {
        for (var i = 0; i < 20; i++) _sounds.Tick(1, false);
        _can = false;
        for (var i = 0; i < 20; i++) _sounds.Tick(1, true);
        Assert.Equal(0, _asked);

        // Kiln finds the game's calls a while after the start.
        (_can, _found) = (true, false);
        for (var i = 0; i < 20; i++) _sounds.Tick(1, true);
        Assert.InRange(_asked, 3, 5);
        _found = true;
        for (var i = 0; i < 20; i++) _sounds.Tick(1, true);
        Assert.NotNull(_game);
        Assert.InRange(_asked, 4, 6);
        Assert.Empty(_warned);
    }

    [Fact]
    public void WithoutTheLeatherThePlatesGoOnAndTheLogSaysItOnce()
    {
        _cue = name => name.StartsWith("leather", StringComparison.Ordinal) ? throw new InvalidOperationException("no such cue") : Id(name);
        for (var i = 0; i < 20; i++) _sounds.Tick(1, true);
        Assert.Null(_game);
        Assert.Single(_warned);
    }

    [Fact]
    public void EachOfThemIsCooked()
    {
        using var cook = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json")));
        var cues = cook.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "cue").Select(s => s.GetProperty("name").GetString()).ToHashSet();
        Assert.All(HorseSounds.InPlainTack, one => Assert.Subset(cues, new HashSet<string?> { one.Key, one.Value }));
    }
}
