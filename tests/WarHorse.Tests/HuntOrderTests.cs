using System.Text.Json;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>An admin asks her for one blow or one piece in the air (<c>/horse dragon do</c>).</summary>
public sealed class HuntOrderTests
{
    /// <summary>Out of the net, on ground that can be dug, with one before her.</summary>
    private static FakeHunt Loose()
    {
        var hunt = new FakeHunt(seed: 3, clearing: true, land: new FakeEarth());
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats).Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Loose);
        hunt.Hunters.Clear();
        hunt.Put(FakeHunt.Ada, hunt.Beside(4, 12));
        return hunt;
    }

    [Fact]
    public void EverythingThatCanBeAskedForHasAWordAndANameInEveryLanguage()
    {
        Assert.Equal(HuntOrder.All.Count, HuntOrder.All.Select(o => o.Word).Distinct().Count());
        Assert.Equal(HuntMind.All.Count() + Enum.GetValues<HuntAct>().Length, HuntOrder.All.Count);
        foreach (var language in (string[])["en", "de", "fr"])
        {
            using var words = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "i18n", language + ".json")));
            Assert.All(HuntOrder.All, o => Assert.NotNull(o.Key));
            var keys = HuntOrder.All.Select(o => o.Key!).Concat(Enum.GetValues<HuntDo>().Select(d => d.Line())).Append("dragon-hunt/do-list").Append("dragon-hunt/do-it");
            foreach (var key in keys) Assert.True(words.RootElement.TryGetProperty(key, out _), $"{language}: {key}");
        }
    }

    [Theory]
    [InlineData("wingleft", (int)HuntBlow.WingLeft)]
    [InlineData("Wing_Left", (int)HuntBlow.WingLeft)]
    [InlineData("swipe-both", (int)HuntBlow.SwipeBoth)]
    public void ABlowIsKnownByItsWordHoweverItIsTyped(string typed, int blow) => Assert.Equal(new HuntOrder((HuntBlow)blow, null), HuntOrder.Of(typed));

    [Fact]
    public void APieceInTheAirHasItsOwnWordAndWhatIsNoneOfHersIsUnknown()
    {
        Assert.Equal(new HuntOrder(HuntBlow.None, HuntAct.Dive), HuntOrder.Of("airdive"));
        Assert.Equal(HuntBlow.Rains, HuntOrder.Of("rains")!.Value.Blow);
        Assert.Equal(HuntAct.Rains, HuntOrder.Of("air_rains")!.Value.Act);
        Assert.Null(HuntOrder.Of(""));
        Assert.Null(HuntOrder.Of("treads"));
        Assert.Null(HuntOrder.Of("slamagain"));
    }

    [Fact]
    public void EveryBlowSheGivesCanBeAskedForAndComes()
    {
        foreach (var blow in HuntMind.All)
        {
            var hunt = Loose();
            var did = hunt.Mind.Order(new(blow, null), FakeHunt.Ada);
            if (blow == HuntBlow.TailSlap)
            {
                // That one she has only under the net.
                Assert.Equal(HuntDo.OnlyNet, did);
                hunt = HuntTests.Fighting(1, true, (FakeHunt.Ada, 0.5f, -7));
                did = hunt.Mind.Order(new(blow, null), FakeHunt.Ada);
            }
            Assert.True(did is HuntDo.Begins or HuntDo.Next, $"{blow}: {did}");
            hunt.Until(h => h.Mind.Blow == blow, 10);
        }
    }

    [Theory]
    [InlineData((int)HuntAct.Strip, (int)HuntUp.Burns)]
    [InlineData((int)HuntAct.Rains, (int)HuntUp.Hangs)]
    [InlineData((int)HuntAct.Storm, (int)HuntUp.Hangs)]
    [InlineData((int)HuntAct.Dive, (int)HuntUp.Dives)]
    public void APieceInTheAirTakesHerOffAndSheComesDownAgain(int piece, int passes)
    {
        var (act, seen, hunt) = ((HuntAct)piece, (HuntUp)passes, Loose());
        Assert.Equal(HuntDo.TakesOff, hunt.Mind.Order(new(HuntBlow.None, act), FakeHunt.Ada));
        Assert.Equal(HuntStage.Up, hunt.Mind.Stage);
        Assert.Equal(HuntDo.InAir, hunt.Mind.Order(new(HuntBlow.Bite, null), FakeHunt.Ada));
        hunt.Until(h => h.Mind.InTheAir == seen, 60);
        hunt.Until(HuntStage.Loose, 120);
    }

    [Fact]
    public void WhileSheIsAtSomethingItComesAfterThat()
    {
        var hunt = Loose();
        Assert.Equal(HuntDo.Begins, hunt.Mind.Order(new(HuntBlow.Bite, null), FakeHunt.Ada));
        Assert.Equal(HuntDo.Next, hunt.Mind.Order(new(HuntBlow.Gust, null), FakeHunt.Ada));
        hunt.Until(h => h.Mind.Blow == HuntBlow.Gust, 12);
        Assert.Null(hunt.Mind.Refused);
    }

    [Fact]
    public void BeforeTheFightAndUnderTheNetItSaysWhyNot()
    {
        var hunt = new FakeHunt(clearing: true);
        hunt.Put(FakeHunt.Ada, hunt.At(34, 5));
        hunt.Until(HuntStage.Eats);
        Assert.Equal(HuntDo.NotYet, hunt.Mind.Order(new(HuntBlow.Bite, null), FakeHunt.Ada));
        Assert.Equal(HuntDo.NotYet, hunt.Mind.Order(new(HuntBlow.None, HuntAct.Dive), FakeHunt.Ada));
        hunt.Mind.KnotHit(FakeHunt.Ada);
        hunt.Until(HuntStage.Fights);
        Assert.Equal(HuntDo.UnderNet, hunt.Mind.Order(new(HuntBlow.Slam, null), FakeHunt.Ada));
        Assert.Equal(HuntDo.UnderNet, hunt.Mind.Order(new(HuntBlow.None, HuntAct.Strip), FakeHunt.Ada));
        Assert.True(hunt.Mind.Order(new(HuntBlow.Bite, null), FakeHunt.Ada) is HuntDo.Begins or HuntDo.Next);
        hunt.Until(h => h.Mind.Blow == HuntBlow.Bite, 10);
    }
}
