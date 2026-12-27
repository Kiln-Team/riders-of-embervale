// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her name and health at the top of the screen: who gets them (<see cref="DragonBossBar"/>) and what they make of them (<see cref="DragonBossModel"/>).</summary>
public sealed class DragonBossTests
{
    private static readonly EntityId She = new(500), Near = new(7), Far = new(8);

    private sealed class Game : IBossHost
    {
        internal readonly Dictionary<EntityId, WorldPosition> Places = new() { [She] = new(1000, 100, 2000), [Near] = new(1000, 100, 2040), [Far] = new(1000, 100, 2095) };
        internal float? Health = 1;
        internal readonly List<(EntityId Player, DragonBossView View)> Told = [];
        public IEnumerable<(EntityId Player, WorldPosition At)> Players() => new[] { Near, Far }.Where(Places.ContainsKey).Select(p => (p, Places[p]));
        public WorldPosition? Where(EntityId body) => Places.TryGetValue(body, out var at) ? at : null;
        public float? Share(EntityId body) => Health;
        public void Tell(EntityId player, DragonBossView view) => Told.Add((player, view));
    }

    [Theory]
    [InlineData((int)HuntStage.Circles, false, false), InlineData((int)HuntStage.Eats, false, false), InlineData((int)HuntStage.Netted, true, false), InlineData((int)HuntStage.Fights, true, true)]
    [InlineData((int)HuntStage.Loose, true, true), InlineData((int)HuntStage.Up, true, true), InlineData((int)HuntStage.Dazed, true, false), InlineData((int)HuntStage.Leaves, false, false)]
    public void TheBarIsThereFromTheNetOnUntilShesDoneWith(int stage, bool shows, bool fights)
    {
        var game = new Game();
        new DragonBossBar(game).Step(She, (HuntStage)stage, 0.1);
        Assert.Equal(shows, game.Told.Count == 1);
        if (shows) Assert.Equal((Near, true, fights), (game.Told[0].Player, game.Told[0].View.Shows, game.Told[0].View.Room));
    }

    [Fact]
    public void WhoeverComesNearGetsItAndKeepsItALittleFartherOut()
    {
        var game = new Game();
        var bar = new DragonBossBar(game);
        bar.Step(She, HuntStage.Loose, 0.1);
        Assert.Equal([Near], game.Told.Select(t => t.Player));
        // The far one comes near, and goes back a little: 95 m away it is kept, though it wouldn't appear there.
        game.Places[Far] = new(1000, 100, 2080);
        bar.Step(She, HuntStage.Loose, 0.1);
        game.Places[Far] = new(1000, 100, 2105);
        game.Told.Clear();
        bar.Step(She, HuntStage.Loose, 1.1);
        Assert.Equal([Near, Far], game.Told.Select(t => t.Player));
        Assert.All(game.Told, t => Assert.True(t.View.Shows));
        // Gone too far: told once that it goes.
        game.Places[Far] = new(1000, 100, 2115);
        game.Told.Clear();
        bar.Step(She, HuntStage.Loose, 0.1);
        bar.Step(She, HuntStage.Loose, 0.1);
        Assert.Equal((Far, false), (Assert.Single(game.Told).Player, game.Told[0].View.Shows));
    }

    [Fact]
    public void TheCameraGivesHerRoomOnlyForWhoStandsNear()
    {
        var game = new Game();
        var bar = new DragonBossBar(game);
        DragonBossView At(double away)
        {
            game.Places[Near] = new(1000, 100, 2000 + away);
            bar.Step(She, HuntStage.Loose, 1.1);
            return game.Told.Last(t => t.Player == Near).View;
        }
        Assert.False(At(60).Room);
        Assert.True(At(39).Room);
        // Kept a little farther out than where it begins, so that it doesn't go to and fro.
        Assert.True(At(43).Room);
        Assert.False(At(45).Room);
        Assert.False(At(43).Room);
        // Dazed, she isn't fighting.
        At(20);
        bar.Step(She, HuntStage.Dazed, 1.1);
        Assert.False(game.Told[^1].View.Room);
    }

    [Fact]
    public void ItSaysSoOftenOnlyWhileSomethingChanges()
    {
        var game = new Game();
        var bar = new DragonBossBar(game);
        for (var i = 0; i < 40; i++) bar.Step(She, HuntStage.Loose, 0.05);
        // Two seconds with nothing new.
        Assert.InRange(game.Told.Count, 2, 3);
        game.Told.Clear();
        for (var i = 0; i < 40; i++)
        {
            game.Health -= 0.01f;
            bar.Step(She, HuntStage.Loose, 0.05);
        }
        Assert.InRange(game.Told.Count, 6, 9);
        Assert.InRange(game.Told[^1].View.Share, 0.55f, 0.66f);
    }

    [Fact]
    public void WhenSheIsGoneSoIsTheBar()
    {
        var game = new Game();
        var bar = new DragonBossBar(game);
        bar.Step(She, HuntStage.Loose, 0.1);
        game.Places.Remove(She);
        bar.Step(She, HuntStage.Loose, 0.1);
        Assert.False(game.Told[^1].View.Shows);
        var told = game.Told.Count;
        bar.Ends();
        Assert.Equal(told, game.Told.Count);
    }

    [Theory]
    [InlineData((int)HuntStage.Netted, false, "netted"), InlineData((int)HuntStage.Fights, false, "netted"), InlineData((int)HuntStage.Tears, false, "netted"), InlineData((int)HuntStage.Loose, false, "loose")]
    [InlineData((int)HuntStage.Loose, true, "rage"), InlineData((int)HuntStage.Up, false, "loose"), InlineData((int)HuntStage.Up, true, "rage"), InlineData((int)HuntStage.Dazed, true, "dazed")]
    public void UnderTheBarStandsWhatSheIsAt(int stage, bool rages, string says)
    {
        var game = new Game();
        new DragonBossBar(game).Step(She, (HuntStage)stage, 0.1, rages);
        Assert.Equal("dragon-boss/" + says, DragonBossPainter.Line(game.Told[0].View.Says));
    }

    [Fact]
    public void WhatSheIsAtIsSaidAtOnceAndInEveryLanguage()
    {
        var game = new Game();
        var bar = new DragonBossBar(game);
        bar.Step(She, HuntStage.Loose, 0.1);
        game.Told.Clear();
        // In the very step, and once.
        foreach (var (high, says) in new[] { (HuntHigh.InTheAir, DragonBossSays.InTheAir), (HuntHigh.Struck, DragonBossSays.Down), (HuntHigh.OnHerFeet, DragonBossSays.Loose) })
        {
            game.Told.Clear();
            for (var i = 0; i < 4; i++) bar.Step(She, HuntStage.Up, 1 / 30.0, high: high);
            Assert.Equal(says, Assert.Single(game.Told).View.Says);
        }
        foreach (var language in (string[])["en", "de", "fr"])
        {
            using var words = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "i18n", language + ".json")));
            foreach (var one in Enum.GetValues<DragonBossSays>().Skip(1)) Assert.True(words.RootElement.TryGetProperty(DragonBossPainter.Line(one)!, out _), $"{language}: {one}");
        }
    }

    [Fact]
    public void TheWordArrivesAsItWasSaid()
    {
        var view = new DragonBossView(0.4f, true, false, DragonBossSays.Rage);
        var w = new NetWriter();
        view.Encode(w);
        var reader = new NetReader(w.ToArray());
        Assert.Equal(view, DragonBossView.Decode(ref reader));
        Assert.True(view.Sound);
        Assert.False((view with { Share = float.NaN }).Sound || (view with { Share = 2 }).Sound);
    }

    [Fact]
    public void TheBarFadesInShowsWhatWasTakenAndGoes()
    {
        var model = new DragonBossModel();
        model.Step(new(1, true, true), 0.1);
        Assert.InRange(model.Alpha, 0.1, 0.5);
        for (var i = 0; i < 10; i++) model.Step(new(1, true, true), 0.1);
        model.Step(new(0.6f, true, true), 0.05);
        Assert.Equal(0.6f, model.Share);
        // What was just taken stands pale beside what is left, and draws in.
        Assert.InRange(model.Before, 0.9f, 1f);
        for (var i = 0; i < 30; i++) model.Step(new(0.6f, true, true), 0.1);
        Assert.Equal(0.6f, model.Before, 3);
        for (var i = 0; i < 10; i++) model.Step(null, 0.1);
        Assert.Equal(0, model.Alpha);
        Assert.Equal([0.25f, 0.55f, 0.78f], DragonBossPainter.Marks);
    }
}
