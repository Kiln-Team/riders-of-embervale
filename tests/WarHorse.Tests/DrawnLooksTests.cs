// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What one player's screen draws the horses in: that, and not what the server says, is what an armour's light and effects go by.</summary>
public sealed class DrawnLooksTests : ILookHost
{
    private static readonly EntityId Horse = new(2048), Second = new(2049);
    private static readonly HorseModels Models = new([new(new() { ["bay"] = "models/warhorse", ["black"] = "models/warhorse_black" }, ["t1", "l1"])]);
    private static readonly Guid Bay = HorseModels.IdOf("models/warhorse"), T1 = Models.ModelOn("bay", "bay", "t1")!.Value, L1 = Models.ModelOn("bay", "bay", "l1")!.Value;

    private readonly Dictionary<EntityId, DrawnLook> _drawn = [];
    private readonly List<(EntityId Horse, string? Armor)> _said = [];
    private readonly Dictionary<EntityId, int> _asked = [];
    private readonly DrawnLooks _looks;
    private Action<EntityId>? _kilnSays;
    private bool _ready = true;

    public DrawnLooksTests()
    {
        _looks = new DrawnLooks(this, Models);
        _looks.Changed += (horse, armor) => _said.Add((horse, armor));
    }

    bool ILookHost.Ready => _ready;
    IEnumerable<EntityId> ILookHost.Horses => _ready ? _drawn.Keys : throw new InvalidOperationException("an older Kiln was asked");
    DrawnLook? ILookHost.Read(EntityId horse)
    {
        _asked[horse] = _asked.GetValueOrDefault(horse) + 1;
        return _drawn.TryGetValue(horse, out var look) ? look : null;
    }
    void ILookHost.Listen(Action<EntityId> drawn)
    {
        Assert.Null(_kilnSays);
        _kilnSays = drawn;
    }

    private void Later() => Goes(_looks, DrawnLooks.LooksEvery);

    /// <summary>A round of the screen, a step of the tick thread that answers it, and the round after that.</summary>
    internal static void Goes(DrawnLooks looks, double seconds)
    {
        looks.Step(seconds);
        looks.Reads();
        looks.Step(0);
    }

    /// <summary>The pegasus' armour never came on, and no log said a word of it.</summary>
    [Fact]
    public void ALookThatStaysAwayHasItsLineInTheLogOnce()
    {
        List<string> log = [];
        var looks = new DrawnLooks(this, Models, log.Add);
        void For(double seconds) { for (var t = 0.0; t < seconds; t += DrawnLooks.LooksEvery) Goes(looks, DrawnLooks.LooksEvery); }
        _drawn[Horse] = new(Bay, T1, LookState.Comes);
        For(8);
        Assert.Empty(log);
        For(4);
        Assert.Contains("bay in t1", Assert.Single(log), StringComparison.Ordinal);
        // The same look on another horse, and longer on this one: nothing new to say.
        _drawn[Second] = _drawn[Horse];
        For(30);
        Assert.Single(log);
        // One after the other within ten seconds each: they come, only slowly.
        for (var i = 0; i < 6; i++)
        {
            _drawn[Horse] = _drawn[Second] = new(Bay, i % 2 == 0 ? L1 : Guid.Empty, LookState.Comes);
            For(6);
        }
        Assert.Single(log);
        _drawn[Horse] = new(Bay, L1, LookState.Refused, "its textures are too big");
        For(1);
        Assert.Equal(2, log.Count);
        Assert.Contains("its textures are too big", log[1], StringComparison.Ordinal);
        // What isn't ours is nobody's business here.
        _drawn[Horse] = new(Guid.NewGuid(), Guid.NewGuid(), LookState.Refused);
        _drawn.Remove(Second);
        For(20);
        Assert.Equal(2, log.Count);
    }

    [Fact]
    public void AnArmourIsOnWhenItIsDrawnAndNotWhenItIsChosen()
    {
        _drawn[Horse] = new(Bay, Guid.Empty, LookState.There);
        Later();
        _drawn[Horse] = new(Bay, L1, LookState.Comes);
        Later();
        Assert.Empty(_said);

        // Kiln says it in the step in which the new one is there: nobody waits for the next look.
        _drawn[Horse] = new(L1, L1, LookState.There);
        _kilnSays!(Horse);
        _looks.Step(0);
        Assert.Equal([(Horse, "l1")], _said);
        Assert.Equal("l1", _looks.ArmorOn(Horse));

        // Until the next one is loaded the old one is still on it.
        _drawn[Horse] = new(L1, T1, LookState.Comes);
        Later();
        Assert.Equal("l1", _looks.ArmorOn(Horse));
        _drawn[Horse] = new(T1, T1, LookState.There);
        Later();
        _drawn[Horse] = new(Bay, Guid.Empty, LookState.There);
        Later();
        Assert.Equal([(Horse, "l1"), (Horse, "t1"), (Horse, null)], _said);
    }

    /// <summary>The server tells a player's game nothing about which animal it is. Its model does, with armour and without.</summary>
    [Fact]
    public void TheModelSaysWhichAnimalItIs()
    {
        using var lives = Strider.Lives();
        var models = new HorseModels([new(new() { ["bay"] = "models/warhorse" }, ["t1"]), new(new() { [Strider.Coat] = "models/strider" }, ["t1"])]);
        var looks = new DrawnLooks(this, models);
        Assert.Null(looks.MountOf(Horse));
        (_drawn[Horse], _drawn[Second]) = (new(HorseModels.IdOf("models/warhorse"), Guid.Empty, LookState.There), new(HorseModels.IdOf("models/strider"), Guid.Empty, LookState.There));
        Goes(looks, 1);
        Assert.Equal(("horse", Strider.Key), (looks.MountOf(Horse)!.Key, looks.MountOf(Second)!.Key));

        var armed = models.ModelOn(Strider.Coat, Strider.Coat, "t1")!.Value;
        _drawn[Second] = new(armed, armed, LookState.There);
        Goes(looks, 1);
        Assert.Equal(Strider.Key, looks.MountOf(Second)!.Key);

        // Another creature got that number, and the horse is gone.
        _drawn[Second] = new(Guid.NewGuid(), Guid.Empty, LookState.There);
        _drawn.Remove(Horse);
        Goes(looks, 1);
        Assert.Null(looks.MountOf(Second));
        Assert.Null(looks.MountOf(Horse));
    }

    /// <summary>What the horse sounds like goes by it, from the step on in which it is drawn.</summary>
    [Fact]
    public void AHorseIsInTackAsLongAsItIsDrawnSo()
    {
        var models = new HorseModels([new(new() { ["bay"] = "models/tack_bay" }, ["t1"], new() { ["bay"] = "models/warhorse" })]);
        var (tack, t1) = (HorseModels.IdOf("models/tack_bay"), models.ModelOn("bay", "bay", "t1")!.Value);
        var looks = new DrawnLooks(this, models);
        void Then(bool first, bool second) => Assert.Equal((first, second, first || second), (looks.InTack(Horse), looks.InTack(Second), looks.AnyWithoutArmor));

        Then(false, false);
        (_drawn[Horse], _drawn[Second]) = (new(tack, Guid.Empty, LookState.There), new(HorseModels.IdOf("models/wild_bay"), Guid.Empty, LookState.There));
        Goes(looks, DrawnLooks.LooksEvery);
        Then(true, false);
        // A wild one is tamed, and the other gets an armour, which this screen has to load first.
        (_drawn[Horse], _drawn[Second]) = (new(tack, t1, LookState.Comes), new(tack, tack, LookState.There));
        _kilnSays!(Second);
        looks.Step(0);
        Then(true, true);
        _drawn[Horse] = new(t1, t1, LookState.There);
        _kilnSays!(Horse);
        looks.Step(0);
        Then(false, true);
        // One that goes out of sight, and a game that can't say any more.
        _drawn[Horse] = new(tack, Guid.Empty, LookState.There);
        _drawn.Remove(Second);
        Goes(looks, DrawnLooks.LooksEvery);
        Then(true, false);
        _ready = false;
        Goes(looks, DrawnLooks.LooksEvery);
        Then(false, false);
    }

    [Fact]
    public void AHorseThatComesIntoSightWearsNothingUntilThereIsSomethingToSee()
    {
        _drawn[Horse] = new(L1, L1, LookState.Comes);
        Later();
        Assert.Empty(_said);
        _drawn[Horse] = new(L1, L1, LookState.There);
        Goes(_looks, DrawnLooks.LooksEvery / 2);
        Assert.Empty(_said);                            // Kiln doesn't say it for one that only comes into sight
        Goes(_looks, DrawnLooks.LooksEvery / 2);
        Assert.Equal([(Horse, "l1")], _said);
    }

    [Fact]
    public void WhatIsOutOfSightWearsNothingHere()
    {
        _drawn[Horse] = new(L1, L1, LookState.There);
        _drawn[Second] = new(T1, T1, LookState.There);
        Later();
        _drawn.Remove(Horse);
        Later();
        Assert.Equal((Horse, null), _said[^1]);
        Assert.Equal("t1", _looks.ArmorOn(Second));
        _ready = false;                                 // the world ended
        Later();
        Assert.Equal((Second, null), _said[^1]);
    }

    /// <summary>A pegasus of somebody's without an armour, and a wild one: the same model, and nothing on either. In an armour it has a saddle.</summary>
    [Fact]
    public void AHorseWearsNothingAsLongAsItIsDrawnSo()
    {
        var models = HorseModels.Made;
        var (bare, l1, tack) = (HorseModels.IdOf(models.NameOf("pegasus", null)), models.ModelOn("pegasus", "pegasus", "l1")!.Value, HorseModels.IdOf(models.NameOf("bay", null)));
        var looks = new DrawnLooks(this, models);
        void Then(bool first, bool second) => Assert.Equal((first, second), (looks.WearsNothing(Horse), looks.WearsNothing(Second)));
        (_drawn[Horse], _drawn[Second]) = (new(bare, Guid.Empty, LookState.There), new(tack, Guid.Empty, LookState.There));
        Goes(looks, DrawnLooks.LooksEvery);
        Then(true, false);
        Assert.False(looks.InTack(Horse));
        Assert.Equal("pegasus", looks.MountOf(Horse)!.Key);
        // It is bare until its armour is loaded here.
        _drawn[Horse] = new(bare, l1, LookState.Comes);
        _kilnSays!(Horse);
        looks.Step(0);
        Then(true, false);
        _drawn[Horse] = new(l1, l1, LookState.There);
        _kilnSays!(Horse);
        looks.Step(0);
        Then(false, false);
        Assert.Equal("l1", looks.ArmorOn(Horse));
        _drawn[Horse] = new(bare, Guid.Empty, LookState.There);
        _kilnSays!(Horse);
        looks.Step(0);
        Then(true, false);
        Assert.Null(looks.ArmorOn(Horse));
        _drawn.Remove(Horse);
        Goes(looks, DrawnLooks.LooksEvery);
        Then(false, false);
    }

    /// <summary>A number goes from a horse to a pegasus in the same armour: what plays on it is another thing.</summary>
    [Fact]
    public void AnotherKindInTheSameArmourIsAChange()
    {
        var models = new HorseModels([new(new() { ["bay"] = "models/warhorse" }, ["l1"]), new(new() { ["pegasus"] = "models/wild_pegasus" }, ["l1"])]);
        var looks = new DrawnLooks(this, models);
        List<(string?, bool)> said = [];
        looks.Changed += (horse, armor) => said.Add((armor, looks.HasWings(horse)));
        foreach (var coat in new[] { "bay", "pegasus" })
        {
            var model = models.ModelOn(coat, coat, "l1")!.Value;
            _drawn[Horse] = new(model, model, LookState.There);
            Goes(looks, DrawnLooks.LooksEvery);
        }
        Assert.Equal([("l1", false), ("l1", true)], said);
    }

    /// <summary>Everything that is drawn is asked for, the game's own creatures too, for nothing tells a pegasus from them before. Those are asked for seldom, and one that is
    /// drawn as a horse of ours at every look, whatever it wears.</summary>
    [Fact]
    public void TheGamesOwnCreaturesAreAskedForSeldom()
    {
        var foreign = Guid.NewGuid();
        for (var i = 0; i < 10; i++) _drawn[new((uint)(3000 + i))] = new(foreign, Guid.Empty, LookState.There);
        _drawn[Horse] = new(Bay, Guid.Empty, LookState.There);
        for (var i = 0; i < 40; i++) Later();
        Assert.Equal(40, _asked[Horse]);
        Assert.All(_asked.Where(a => a.Key != Horse), a => Assert.InRange(a.Value, 4, 9));

        // One of the numbers is a horse now: it was out of sight in between, or it takes a moment.
        _drawn[new(3000)] = new(L1, L1, LookState.There);
        for (var i = 0; i < 9; i++) Later();
        Assert.Equal((new EntityId(3000), "l1"), Assert.Single(_said));
        _drawn.Remove(new(3001));
        Later();
        _drawn[new(3001)] = new(T1, T1, LookState.There);
        Later();
        Assert.Equal((new EntityId(3001), "t1"), _said[^1]);
    }

    [Fact]
    public void WhatThisGameCantDrawIsRemembered()
    {
        _drawn[Horse] = new(Bay, L1, LookState.Refused);
        Later();
        Assert.Null(_looks.ArmorOn(Horse));
        Assert.True(_looks.CantDraw("bay", "l1"));
        Assert.False(_looks.CantDraw("black", "l1"));
        Assert.False(_looks.CantDraw("bay", "t1"));
        Assert.False(_looks.CantDraw("bay", "from-the-future"));
        _drawn[Horse] = new(L1, L1, LookState.There);
        Later();
        Assert.False(_looks.CantDraw("bay", "l1"));
    }

    [Fact]
    public void AModelOfAnotherModIsNoArmour()
    {
        var foreign = Guid.NewGuid();
        _drawn[Horse] = new(foreign, foreign, LookState.There);
        Later();
        Assert.Empty(_said);
    }

    [Fact]
    public void AnOlderKilnIsNeverAsked()
    {
        _ready = false;
        for (var i = 0; i < 10; i++) Later();
        Assert.Null(_kilnSays);
        Assert.Empty(_said);
    }
}
