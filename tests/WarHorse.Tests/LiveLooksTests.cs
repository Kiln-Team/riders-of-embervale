// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A horse's armour through Kiln's own code: its test kit stands for a server that also draws (KilnHarness.CreatureModels, 0.2.0-dev.33.28).</summary>
public sealed class LiveLooksTests : IDisposable
{
    public sealed class LooksMod : Mod;

    private const string Wild = "Animal_Horse";
    private static readonly HorseModels Models = new([new(new() { ["bay"] = "models/warhorse" }, ["t1", "l1"])]);
    private static readonly Guid T1 = Models.ModelOn("bay", "bay", "t1")!.Value, L1 = Models.ModelOn("bay", "bay", "l1")!.Value;

    private readonly KilnHarness _kiln = new();
    private readonly ModHandle _mod;
    private readonly List<EntityId> _inSight = [];
    private readonly List<(EntityId Horse, string? Armor)> _said = [];
    private readonly DrawnLooks _looks;

    public LiveLooksTests()
    {
        _mod = _kiln.Load<LooksMod>(new ModManifest(HorseKinds.ModId));
        _kiln.Boot();
        _kiln.Spawned.AddTemplate(Wild);
        _looks = new DrawnLooks(new LiveLooks(() => _inSight), Models);
        _looks.Changed += (horse, armor) => _said.Add((horse, armor));
        Steps();
    }

    public void Dispose() => _kiln.Dispose();

    private void Steps(int count = 3)
    {
        for (var i = 0; i < count; i++)
        {
            _kiln.Step();
            _kiln.As(_mod, () => DrawnLooksTests.Goes(_looks, DrawnLooks.LooksEvery));
        }
    }

    private EntityId Body()
    {
        var horse = _kiln.As(_mod, () => Spawn.TryEntity(Wild, new WorldPosition(1, 2, 3), options: new SpawnOptions { Tag = "kiln.pets" })).Entity.Id;
        _inSight.Add(horse);
        return horse;
    }

    private bool Set(EntityId horse, Guid? look) => _kiln.As(_mod, () => LiveLooks.Set(horse, look, _mod.Context.Log));
    private string[] Warnings => [.. _kiln.LogsOf(_mod).Where(line => line.Level >= LogLevel.Warn).Select(line => line.ToString())];

    [Fact]
    public void ABodyDressedInTheStepItIsMadeInIsNeverDrawnBare()
    {
        // As WarHorseMod does it: Kiln.Pets makes a body, and this is the only moment before others see it.
        _kiln.As(_mod, () => Events.On<EntitySpawnedEvent>(e =>
        {
            if (e.Tag == "kiln.pets") Assert.True(LiveLooks.Set(e.Entity, T1, _mod.Context.Log));
        }));
        var horse = Body();
        _kiln.Step();
        Assert.Equal(GameModelRef.Model(T1), _kiln.CreatureModels.Drawn(horse));
        // Kiln sends no event for one that comes with its look: we find it by asking.
        Steps();
        Assert.Equal([(horse, "t1")], _said);
        Assert.Empty(Warnings);
    }

    [Fact]
    public void OneThatIsStillLoadingHasNoArmourOnForThisScreen()
    {
        var horse = Body();
        _kiln.CreatureModels.Hold(horse);
        Assert.True(Set(horse, T1));
        Steps();
        Assert.Empty(_said);
        _kiln.CreatureModels.Draw(horse);
        Steps();
        Assert.Equal([(horse, "t1")], _said);
    }

    [Fact]
    public void AnArmourGoesOnAndOffALivingHorseWhenItIsDrawn()
    {
        var horse = Body();
        Steps();
        _kiln.CreatureModels.Hold(horse);
        Assert.True(Set(horse, T1));
        Steps();
        Assert.Empty(_said);
        _kiln.CreatureModels.Draw(horse);
        // Kiln's event alone, without a look of ours in between.
        _kiln.Step(3);
        _looks.Step(0);
        Assert.Equal([(horse, "t1")], _said);
        // While the next one loads it still has the first one on.
        _kiln.CreatureModels.Hold(horse);
        Assert.True(Set(horse, L1));
        Steps();
        Assert.Equal("t1", _looks.ArmorOn(horse));
        _kiln.CreatureModels.Draw(horse);
        Steps();
        Assert.True(Set(horse, null));
        Steps();
        Assert.Equal([(horse, "t1"), (horse, "l1"), (horse, null)], _said);
    }

    [Fact]
    public void ALookThisGameRefusesIsSaidOnceAndTheHorseStaysAsItIs()
    {
        var horse = Body();
        Steps();
        _kiln.CreatureModels.Refuse(GameModelRef.Model(L1), FakeCreatureModelRefusal.Skeleton);
        Assert.False(Set(horse, L1));
        Assert.False(Set(horse, L1));
        Assert.Single(Warnings, w => w.Contains("keeps the look it has", StringComparison.Ordinal));
        // One it can't load says so later, and the window has a line for that.
        _kiln.CreatureModels.Refuse(GameModelRef.Model(T1), FakeCreatureModelRefusal.NotLoaded);
        Assert.False(_looks.CantDraw("bay", "t1"));
        Assert.True(Set(horse, T1));
        Steps();
        Assert.True(_looks.CantDraw("bay", "t1"));
        Assert.Empty(_said);
    }

    [Fact]
    public void WhereKilnCannotChangeAModelNothingIsAskedAndNothingIsSaid()
    {
        var horse = Body();
        Assert.True(Set(horse, T1));
        Steps();
        _said.Clear();
        _kiln.Capabilities.Override("visuals.creature_model", false);
        Assert.False(_kiln.As(_mod, () => LiveLooks.Can));
        Assert.False(Set(horse, L1));
        for (var i = 0; i < 50; i++) Steps(1);
        // No light of an armour stays on a horse that nobody can say anything about.
        Assert.Equal([(horse, null)], _said);
        Assert.Empty(Warnings);
    }

    [Fact]
    public void AHorseThatIsGoneIsNoError()
    {
        var horse = Body();
        Steps();
        _kiln.As(_mod, () => Spawn.DestroyIfAlive(EntityRef.Of(horse)));
        Steps();
        Assert.False(Set(horse, T1));
        Assert.Empty(Warnings);
    }
}
