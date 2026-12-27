// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a legendary armour does for whoever is in the saddle.</summary>
public sealed class ArmorPowersTests
{
    private sealed class Game : IPowersHost
    {
        public HorseRules Rules { get; } = new();
        public double Now;
        public List<(double At, EntityId Rider, string Armor, double Seconds)> Shown { get; } = [];
        public Dictionary<EntityId, Health> Healths { get; } = [];
        public List<Watcher> Around { get; } = [];
        /// <summary>Until when a creature overlooks somebody.</summary>
        public Dictionary<(EntityId Foe, EntityId Whom), double> Overlooked { get; } = [];
        public Action<EntityId>? Blow { get; private set; }

        public void Show(EntityId rider, string armor, double seconds) => Shown.Add((Now, rider, armor, seconds));
        public bool TryGetHealth(EntityId entity, out Health health) => Healths.TryGetValue(entity, out health);
        public void Heal(EntityId entity, int amount) => Healths[entity] = Healths[entity] with { Current = Math.Min(Healths[entity].Max, Healths[entity].Current + amount), Dead = false };
        public IEnumerable<Watcher> Watchers(EntityId rider, double within) => Around.Where(w => w.Distance <= within);
        public void Overlook(EntityId foe, EntityId whom, double seconds) => Overlooked[(foe, whom)] = Now + seconds;
        public void Notice(EntityId foe, EntityId whom) => Overlooked.Remove((foe, whom));
        public IDisposable ListenForBlows(Action<EntityId> by)
        {
            Assert.Null(Blow);
            Blow = by;
            return new FakeSub(() => Blow = null);
        }

        public bool Overlooks(EntityId foe, EntityId whom) => Overlooked.TryGetValue((foe, whom), out var until) && until > Now;
    }

    private static readonly EntityId Ada = new(1), Bo = new(2), Comet = new(11), Star = new(12), Wolf = new(21);

    private readonly Game _game = new();
    private readonly ArmorPowers _powers;

    public ArmorPowersTests() => _powers = new ArmorPowers(_game);

    private static Mounted On(string? armor) => new(Ada, Comet, armor);

    private void Ride(double seconds, params Mounted[] mounted)
    {
        for (var steps = (int)Math.Round(seconds * 20); steps > 0; steps--)
        {
            _game.Now += 0.05;
            _powers.Tick(mounted, 0.05);
        }
    }

    [Theory]
    [InlineData("l1")]
    [InlineData("l2")]
    [InlineData("l3")]
    [InlineData("l4")]
    public void TheStatusIsThereFromTheFirstStepWithoutAGapAndEndsSoonAfterGettingOff(string armor)
    {
        Ride(20, On(armor));
        Assert.All(_game.Shown, s => Assert.Equal((Ada, armor), (s.Rider, s.Armor)));
        Assert.Equal(0.05, _game.Shown[0].At, 0.001);
        for (var i = 1; i < _game.Shown.Count; i++) Assert.True(_game.Shown[i].At < _game.Shown[i - 1].At + _game.Shown[i - 1].Seconds - 1);
        var (count, off) = (_game.Shown.Count, _game.Now);
        Ride(20);
        Assert.Equal(count, _game.Shown.Count);
        // Some seconds are left, so that a jump down in the Shroud kills nobody.
        Assert.InRange(_game.Shown[^1].At + _game.Shown[^1].Seconds - off, 4, 10);
    }

    [Fact]
    public void OnlyLegendaryArmourDoesSomething()
    {
        _game.Healths[Ada] = new Health(100, 1000, false, true, false);
        _game.Around.Add(new(Wolf, 16, 18, EntityId.None));
        foreach (var armor in (string?[])[null, "t1", "t4-violet", "t7", "barding", "from-a-newer-version"]) Ride(5, On(armor));
        Assert.Empty(_game.Shown);
        Assert.Empty(_game.Overlooked);
        Assert.Equal(100, _game.Healths[Ada].Current);
    }

    [Fact]
    public void TheServerCanSwitchThemOffAtOnce()
    {
        _game.Around.Add(new(Wolf, 16, 18, EntityId.None));
        Ride(1, On("l3"));
        Assert.True(_game.Overlooks(Wolf, Ada));
        _game.Rules.ArmorPowers = false;
        var shown = _game.Shown.Count;
        Ride(0.05, On("l3"));
        Assert.False(_game.Overlooks(Wolf, Ada));
        Assert.Null(_game.Blow);
        Ride(10, On("l3"));
        Assert.Equal(shown, _game.Shown.Count);
    }

    [Fact]
    public void ThePaladinsHealsAHundredthEveryTwoSeconds()
    {
        _game.Healths[Ada] = new Health(500, 1000, false, true, false);
        _game.Healths[Bo] = new Health(500, 1000, false, true, false);
        Ride(1.9, On("l1"), new(Bo, Star, "l2"));
        Assert.Equal(500, _game.Healths[Ada].Current);
        Ride(8.2, On("l1"), new(Bo, Star, "l2"));
        Assert.Equal(550, _game.Healths[Ada].Current);
        Assert.Equal(500, _game.Healths[Bo].Current);
        // A little health is still something, and nobody gets more than all of it.
        _game.Healths[Ada] = new Health(29, 30, false, true, false);
        Ride(10, On("l1"));
        Assert.Equal(30, _game.Healths[Ada].Current);
    }

    [Fact]
    public void ThePaladinsWakesNobodyWhoIsDownAndGettingOnAndOffHealsNobody()
    {
        _game.Healths[Ada] = new Health(0, 1000, true, true, false);
        Ride(10, On("l1"));
        Assert.Equal(0, _game.Healths[Ada].Current);
        _game.Healths[Ada] = new Health(10, 1000, false, true, false);
        for (var i = 0; i < 20; i++)
        {
            Ride(1, On("l1"));
            Ride(0.1);
        }
        Assert.Equal(10, _game.Healths[Ada].Current);
    }

    [Theory]
    [InlineData(11.5, false)] // it sees 18 m far: within two thirds of that it notices them
    [InlineData(12.5, true)]
    [InlineData(17.5, true)]
    [InlineData(27, true)] // before it could see them, or a gallop would carry them past the edge between two looks
    [InlineData(30, false)]
    public void TheRoguesIsNoticedFromTwoThirdsOfTheWay(double distance, bool overlooked)
    {
        _game.Around.Add(new(Wolf, distance, 18, EntityId.None));
        Ride(10, On("l3"));
        Assert.Equal(overlooked, _game.Overlooks(Wolf, Ada));
        Assert.Equal(overlooked, _game.Overlooks(Wolf, Comet));
        Assert.False(_game.Overlooks(Wolf, Bo));
    }

    [Fact]
    public void WhoComesNearIsNoticedAtOnceAndWhoGetsOffSoon()
    {
        _game.Around.Add(new(Wolf, 14, 18, EntityId.None));
        Ride(5, On("l3"));
        Assert.True(_game.Overlooks(Wolf, Ada));
        _game.Around[0] = new(Wolf, 11, 18, EntityId.None);
        // The next look around, and one step for what is left over when steps are added up.
        Ride(ArmorPowers.LooksEvery + 0.05, On("l3"));
        Assert.False(_game.Overlooks(Wolf, Ada));
        Assert.False(_game.Overlooks(Wolf, Comet));
        _game.Around[0] = new(Wolf, 14, 18, EntityId.None);
        Ride(1, On("l3"));
        Assert.True(_game.Overlooks(Wolf, Ada));
        Ride(0.05);
        Assert.Empty(_game.Overlooked);
    }

    [Fact]
    public void WhoHasNoticedThemDoesNotForgetThem()
    {
        _game.Around.Add(new(Wolf, 16, 18, Ada));
        _game.Around.Add(new(new(22), 16, 18, Comet));
        _game.Around.Add(new(new(23), 16, 18, Bo));
        Ride(5, On("l3"));
        // Only the one that is busy with somebody else overlooks them.
        Assert.Equal([new EntityId(23)], _game.Overlooked.Keys.Select(k => k.Foe).Distinct());
    }

    [Theory]
    [InlineData(1u)] // the rider
    [InlineData(11u)] // the horse
    public void ARogueWhoStrikesIsSeen(uint by)
    {
        _game.Around.Add(new(Wolf, 16, 18, EntityId.None));
        Ride(1, On("l3"));
        _game.Blow!(Bo);
        _game.Blow(EntityId.None);
        Ride(1, On("l3"));
        Assert.True(_game.Overlooks(Wolf, Ada));
        _game.Blow(new(by));
        Ride(0.05, On("l3"));
        Assert.Empty(_game.Overlooked);
        Ride(9, On("l3"));
        Assert.Empty(_game.Overlooked);
        Ride(2, On("l3"));
        Assert.True(_game.Overlooks(Wolf, Ada));
    }

    [Fact]
    public void BlowsAreOnlyListenedForWhileSomebodyHides()
    {
        Ride(1, On("l1"));
        Assert.Null(_game.Blow);
        Ride(1, On("l3"));
        Assert.NotNull(_game.Blow);
        Ride(1);
        Assert.Null(_game.Blow);
        _game.Around.Add(new(Wolf, 16, 18, EntityId.None));
        Ride(1, On("l3"));
        _powers.Reset();
        Assert.Null(_game.Blow);
        Assert.Empty(_game.Overlooked);
    }

    // ------------------------------------------------------------------------------------------------------------ lying low

    private static Mounted Low(string? armor = null) => new(Ada, Comet, armor, 6);

    [Theory]
    [InlineData(5.5, false)]
    [InlineData(7, true)]
    [InlineData(30, false)] // too far to see them anyway
    public void FromFartherThanItSaysNobodyNoticesOneThatLiesLow(double distance, bool overlooked)
    {
        _game.Around.Add(new(Wolf, distance, 18, EntityId.None));
        Ride(3, Low());
        Assert.Equal(overlooked, _game.Overlooks(Wolf, Ada));
        Assert.Equal(overlooked, _game.Overlooks(Wolf, Comet));
        // No armour, no status.
        Assert.Empty(_game.Shown);
    }

    [Fact]
    public void WhoGoesForThemLosesThemAfterAMomentAndSeesThemOnceTheyAreUp()
    {
        _game.Around.Add(new(Wolf, 40, 18, Ada));
        _game.Around.Add(new(new(22), 4, 18, Comet));
        Ride(ArmorPowers.LosesAfter - 0.2, Low());
        Assert.Empty(_game.Overlooked);
        Ride(1, Low());
        Assert.True(_game.Overlooks(Wolf, Ada));
        Assert.DoesNotContain(_game.Overlooked.Keys, k => k.Foe == new EntityId(22));
        Ride(0.05, On(null));
        Assert.Empty(_game.Overlooked);
        Assert.Null(_game.Blow);
    }

    [Fact]
    public void OneThatStrikesOutOfItsHidingIsNoticedAtOnce()
    {
        _game.Around.Add(new(Wolf, 14, 18, EntityId.None));
        Ride(3, Low());
        Assert.True(_game.Overlooks(Wolf, Ada));
        _game.Blow!(Comet);
        Ride(0.05, Low());
        Assert.Empty(_game.Overlooked);
        Ride(ArmorPowers.SeenAfterABlow + 1, Low());
        Assert.True(_game.Overlooks(Wolf, Ada));
    }

    [Fact]
    public void ItHidesThemWhereTheServerHasTheArmoursSwitchedOff()
    {
        _game.Rules.ArmorPowers = false;
        _game.Around.Add(new(Wolf, 14, 18, EntityId.None));
        Ride(3, Low("l1"));
        Assert.True(_game.Overlooks(Wolf, Ada));
        Assert.Empty(_game.Shown);
        Ride(1, On("l1"));
        Assert.Empty(_game.Overlooked);
    }

    // ---------------------------------------------------------------------------------------------------- blocks/powers.json

    private static JsonObject Statuses => (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "powers.json")))!["statuses"]!;

    [Fact]
    public void EveryLegendaryArmourHasItsStatusWithTheWordsOfTheWindow()
    {
        var legends = HorseArmors.All.Where(a => a.Legendary).ToArray();
        Assert.All(HorseArmors.All, a => Assert.Equal(a.Legendary, a.PowerKey is not null));
        // The horses' legendary ones, and the tamed dragon's: hers has a name of its own, "Under the night sky".
        Assert.Equal([.. legends.Select(a => ArmorPowers.StatusOf(a.Key)), ArmorPowers.StatusOf(DragonArmor.Key)], Statuses.Select(s => s.Key));
        foreach (var (key, name, line) in legends.Select(a => (a.Key, (string?)a.NameKey, a.PowerKey!)).Append((DragonArmor.Key, null, DragonArmor.PowerKey)))
        {
            var status = (JsonObject)Statuses[ArmorPowers.StatusOf(key)]!;
            void Says(string language, JsonNode texts)
            {
                if (name is not null) Assert.Equal(Texts.Get(language, name), (string)texts["name"]!);
                Assert.Equal(Texts.Get(language, line), (string)texts["description"]!);
            }
            Says("en", status);
            Says("fr", status["texts"]!["fr"]!);
            Says("de", status["texts"]!["de"]!);
            // Without this it would be a harmful one: that is what Kiln takes a status for.
            Assert.Equal("buff", (string)status["kind"]!);
            Assert.Equal(ArmorPowers.Lasts, (double)status["seconds"]!);
            Assert.True((bool)status["tweak"]!["hideDurationInUi"]!);
            Assert.True(File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, (string)status["icon"]!)));
        }
    }

    [Fact]
    public void TheNumbersAreThoseTheLinesPromise()
    {
        Assert.Equal("""{"mana-regen":6}""", Statuses["armor-power-l2"]!["modifies"]!.ToJsonString());
        Assert.Equal("""{"shroud-time":120}""", Statuses["armor-power-l4"]!["modifies"]!.ToJsonString());
        foreach (var language in (string[])["en", "fr", "de"]) Assert.Contains("2 minute", Texts.Get(language, "armor/l4-power"), StringComparison.OrdinalIgnoreCase);
        Assert.Null(Statuses["armor-power-l1"]!["modifies"]);
        Assert.Null(Statuses["armor-power-l3"]!["modifies"]);
    }
}
