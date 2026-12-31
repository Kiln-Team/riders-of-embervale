// SPDX-License-Identifier: MIT
// Which lines the mod says about which animal: the plain ones speak of a horse and are the horse's, every other animal says neutral ones.
using System.Text.RegularExpressions;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed partial class WordsTests
{
    [GeneratedRegex("horse|pferd|streitross|cheval|chevaux|destrier|pegas|pégas", RegexOptions.IgnoreCase)]
    private static partial Regex Horse();

    /// <summary>"/horse look" is what a command is typed as, and no horse.</summary>
    internal static bool NamesAHorse(string line) => Horse().IsMatch(line.Replace("/horse", "", StringComparison.Ordinal));

    private static bool SpeaksOfOne(string key) => new[] { "en", "de", "fr" }.Any(language => NamesAHorse(Texts.Get(language, key)));

    /// <summary>Lines that keep the horse: the horn gives one to whoever has no animal, and the pegasus has its own name. A line about no animal in particular says mount.</summary>
    private static readonly Dictionary<string, string> Stays = new()
    {
        ["window/no-horse-note"] = "the player has no animal, and the first call brings the horse",
        ["window/first-horse"] = "the player has a dragon and no mount, and the button brings the horse",
        ["horse/none"] = "the player has no animal, and the first call gives the horse",
        ["livery/pegasus"] = "the pegasus's own name",
        ["coat/pegasus"] = "the pegasus's own name",
        ["admin/find-horse"] = "the horse's own name",
    };

    [Fact]
    public void EveryLineThatSpeaksOfAHorseHasANeutralOne()
    {
        var keys = Texts.EnglishLines.Keys;
        var without = keys.Where(key => !key.Contains(':') && SpeaksOfOne(key) && !Stays.ContainsKey(key) && !Texts.EnglishLines.ContainsKey(Words.Any + key)).ToArray();
        Assert.True(without.Length == 0, "these speak of a horse and have no any: line: " + string.Join(", ", without));
        Assert.All(keys.Where(key => key.StartsWith(Words.Any, StringComparison.Ordinal)), key => Assert.False(SpeaksOfOne(key), key));
        // The list stays honest.
        Assert.All(Stays.Keys, key => Assert.True(SpeaksOfOne(key) && !Texts.EnglishLines.ContainsKey(Words.Any + key), key));
    }

    [Fact]
    public void ALineForAnimalsStandsInForOneThatIsThere()
    {
        using var drafts = TwoMounts.Load(); // They have their lines before they have a finished model.
        Assert.All(Texts.EnglishLines.Keys.Where(key => key.Contains(':')), key =>
        {
            var at = key.IndexOf(':');
            Assert.Contains(key[(at + 1)..], Texts.EnglishLines.Keys);
            Assert.True(key[..(at + 1)] == Words.Any || Mounts.Find(key[..at]) is not null, key);
        });
    }

    /// <summary>Whoever adds an animal sees here whether it speaks as a horse.</summary>
    [Fact]
    public void OnlyTheHorseAndThePegasusSpeakAsAHorse()
    {
        Assert.Equal(["horse", "pegasus"], Mounts.All.Where(m => m.Words.AsTheHorse).Select(m => m.Key));
        Assert.True(Mounts.Default.Words.Plain);
        // The pegasus speaks as the horse does, but its signs name it.
        Assert.Equal(["pegasus:horse/kind", "pegasus:wild/horse"], Texts.EnglishLines.Keys.Where(key => key.StartsWith("pegasus:", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        // So nothing is different about an answer on a horse, not even to what compares two.
        var answer = StableReply.No("horse/busy");
        Assert.Equal(answer, answer.On(Mounts.Default));
    }

    [Theory]
    [InlineData("any", "any:ride/down")]
    [InlineData("horse", "ride/down")]
    public void AnAnimalsOwnLineWins(string speaks, string down)
    {
        var file = MountPart.File("strider", _ => $$"""{"key": "strider", "words": "{{speaks}}"}""");
        var words = new Words(file, "strider", ["ride/down", "any:ride/down", "prompt/ride", "any:prompt/ride", "strider:prompt/ride", "ride/off"]);
        Assert.Equal(("strider:prompt/ride", down, "ride/off"), (words["prompt/ride"], words["ride/down"], words["ride/off"]));
    }

    [Fact]
    public void AnAnimalThatSaysNothingAboutItSpeaksNeutrally()
    {
        var words = new Words(MountPart.File("strider", _ => """{"key": "strider"}"""), "strider");
        Assert.False(words.AsTheHorse);
        Assert.Equal("any:horse/yours", words["horse/yours"]);
    }

    [Fact]
    public void TheSaddleAndTheWildPanelSayAnotherAnimalsWords()
    {
        using var lives = Strider.Lives();
        var (owner, other, body) = (new CharacterKey(5, new Guid("11111111-1111-1111-1111-111111111111")), new EntityId(17), new EntityId(2048));
        var world = new FakeWorld { SeatBody = body, CanDrive = true };
        world.Characters[other] = new CharacterKey(5, new Guid("22222222-2222-2222-2222-222222222222"));
        world.Places[body] = new(0, 0, 0);
        world.SetHealth(body, 500, 500);
        var saddle = new SaddleCoordinator(world, new SaddleCombatEngine(world), null!);
        saddle.Offer(new HorseBody(body, owner, default, Strider.Coat));
        Assert.Equal("This mount belongs to someone else.", saddle.Mount(other, body).For(other));

        var model = new WildHudModel();
        var said = WildHudMessage.Of(new(default, Strider.Coat, new(.5, .5, .5, .5, .5, .5), 0.45, false, true, System.Numerics.Vector2.UnitX, 0.7, 0.4));
        for (var i = 0; i < 4; i++) model.Step(said, 0.2);
        var pen = new WildWords();
        new WildHudPainter(key => Texts.Get("de", key)).Horse(pen, model);
        Assert.Contains("Wildes Reittier", pen.Said);
    }

    private sealed class WildWords : IWildPen
    {
        internal readonly List<string> Said = [];
        public double Alpha { set { } }
        public void Torn(Box at) { }
        public void Fill(Box at, Color color, float round = 0) { }
        public void Picture(string path, Box at, Color? tint = null) { }
        public void Say(string words, float x, float y, float size, bool bold, Color ink) => Said.Add(words);
        public float WidthOf(string words, float size, bool bold) => words.Length * size * 0.5f;
    }
}
