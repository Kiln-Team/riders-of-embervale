// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

// What the horses are drawn with. The fake world has models of t1 and t6 on five coats, and of l1 on the pegasus too.
public sealed partial class HorseKeeperTests
{
    private static Guid? Look(string name) => HorseModels.IdOf("models/looks/" + name);
    private Guid? LookOf(EntityId body) => _world.LooksOn.GetValueOrDefault(body);
    private StableReply TryLook(string words) => _kiln.As(_mod, () => _keeper.TryLook(_ada.Entity.Id, words));

    private EntityId Out(string coat, string? armor)
    {
        Give(coat);
        MyStable.Horses[0].Armor = armor;
        Assert.True(Call().Ok);
        return Body;
    }

    [Theory]
    [InlineData("black", "t1", "black-t1")]
    [InlineData("pegasus", "l1", "pegasus-l1")]
    [InlineData("black", null, null)]
    [InlineData("black", "t7", null)]           // there is no model of it yet: it is worn all the same
    [InlineData("pegasus", "t1", null)]
    [InlineData("black", "t4-violet", "../warhorse_black")]     // the armour of the first horses has a model on their own coat only
    [InlineData("bay", "t4-crimson", "../warhorse")]
    [InlineData("bay", "t4-violet", null)]
    public void AHorseComesInWhatItWears(string coat, string? armor, string? look)
    {
        var body = Out(coat, armor);
        Assert.Equal(look is null ? null : look.StartsWith("../", StringComparison.Ordinal) ? HorseModels.IdOf("models/" + look[3..]) : Look(look), LookOf(body));
        // Its creature has the right coat already: nothing is asked of the game that it doesn't need.
        Assert.Equal(look is not null, _world.LooksOn.ContainsKey(body));
    }

    /// <summary>Whoever rides it sits on what is drawn: on the bare back of a pegasus without an armour, in the saddle of any other, and of one in an armour that somebody only tries out on it.</summary>
    [Fact]
    public void ItsRiderIsToldWhetherThereIsASaddle()
    {
        var body = Out("pegasus", null);
        bool Bare() => _kiln.As(_mod, () => _keeper.IsBare(body));
        Assert.True(Bare());
        Assert.False(_world.LooksOn.ContainsKey(body));                 // its creature's own look: also what one from an older save comes back in
        Assert.True(TryLook("l1").Ok);
        Assert.False(Bare());
        Assert.True(TryLook("").Ok);
        Assert.True(Bare());
        _world.ChangesLooks = false;                                    // a game that can't draw it so: it stays as it is
        Assert.False(TryLook("l1").Ok);
        Assert.True(Bare());
        _world.ChangesLooks = true;
        Bag.Add("l1");
        Assert.True(Dress(MyStable.Horses[0].Id, "l1").Ok);
        Assert.Equal((false, Look("pegasus-l1")), (Bare(), LookOf(body)));
        Assert.True(Dress(MyStable.Horses[0].Id, null).Ok);
        Assert.Equal((true, null), (Bare(), LookOf(body)));
    }

    [Fact]
    public void AHorseInTackIsNotBare()
    {
        var body = Out("black", null);
        Assert.False(_kiln.As(_mod, () => _keeper.IsBare(body)));
    }

    private void Made(EntityId body, string coat, EntityId player, WorldPosition at = default) => _kiln.As(_mod, () => { _keeper.Made(body, coat, player, at); return 0; });

    /// <summary>Kiln.Pets says only a few steps after a body is made that it is there, and others see it from the first one on.</summary>
    [Fact]
    public void ABodyIsDressedInTheStepItIsMadeIn()
    {
        Out("black", "t1");
        EntityId made = new(9001), other = new(9002);
        Made(made, "black", _ada.Entity.Id);
        Assert.Equal(Look("black-t1"), LookOf(made));
        // Nobody waits for it, or it is another horse: what it wears is said when Kiln.Pets has told whose it is.
        Made(other, "black", EntityId.None);
        Made(other, "bay", _ada.Entity.Id);
        Assert.False(_world.LooksOn.ContainsKey(other));
    }

    /// <summary>
    /// Kiln.Pets makes a pet's body in the step in which it says that the pet comes, and tells its mods of both later. This is that step: the kit has no
    /// creatures of its own, so nothing says there that one was made.
    /// </summary>
    private void WhenOneComes(Action<PetSnapshot> now)
    {
        const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var roster = typeof(Pets).Assembly.GetType("Kiln.PetsRuntime", throwOnError: true)!.GetProperty("Roster", hidden)!.GetValue(null)!;
        var changes = roster.GetType().GetEvent("Changes", hidden)!;
        Action<object> changed = _ =>
        {
            foreach (var pet in new[] { Ada, Ben }.SelectMany(Pets.Of).Where(p => p is { Transition: PetTransition.Spawning, Body.IsNone: true }).ToArray()) now(pet);
        };
        changes.GetAddMethod(nonPublic: true)!.Invoke(roster, [Delegate.CreateDelegate(changes.EventHandlerType!, changed.Target, changed.Method)]);
    }

    /// <summary>The horse of beta.1 would stand there without its armour for a moment, each time its owner starts the game.</summary>
    [Fact]
    public void AHorseThatComesByItselfWithItsOwnerIsDressedInThatStepToo()
    {
        _world.Rules.MountsGoHomeByThemselves = false;
        Out("bay", "t4-crimson");
        Leave(Ada);
        EntityId made = new(9001), far = new(9002), other = new(9003);
        var times = 0;
        WhenOneComes(_ =>
        {
            times++;
            _keeper.Made(made, "bay", EntityId.None, new(3, 0, 0));
            // Another mod's, or somebody else's.
            _keeper.Made(far, "bay", EntityId.None, new(300, 0, 0));
            _keeper.Made(other, "black", EntityId.None, new(3, 0, 0));
        });
        Join(Ada);
        _kiln.Step(10);
        Assert.Equal((1, HorseWhereabouts.Out), (times, State.Where));
        Assert.Equal(HorseModels.IdOf("models/warhorse"), LookOf(made));
        Assert.Equal(HorseModels.IdOf("models/warhorse"), LookOf(Body));
        Assert.False(_world.LooksOn.ContainsKey(far));
        Assert.False(_world.LooksOn.ContainsKey(other));
    }

    [Fact]
    public void AHorseThatGetsUpIsDressedInThatStepToo()
    {
        Out("bay", "t4-crimson");
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        var up = _kiln.As(_mod, () => _keeper.Revive(_ada.Entity.Id));
        _kiln.StepUntil(() => TheHorse().Transition == PetTransition.Reviving, maxSteps: 60);
        var lies = Assert.IsType<WorldPosition>(TheHorse().RecoveryAnchor);
        EntityId made = new(9001), far = new(9002);
        Made(made, "bay", EntityId.None, lies with { X = lies.X + 1 });
        Made(far, "bay", EntityId.None, lies with { X = lies.X + 30 });
        Assert.Equal(HorseModels.IdOf("models/warhorse"), LookOf(made));
        Assert.False(_world.LooksOn.ContainsKey(far));

        // Somebody else's horse of the same coat comes to the same place: which of the two this is nobody can tell yet.
        var ben = Join(Ben);
        _world.Places[ben.Entity.Id] = lies;
        Assert.True(Ask(p => _keeper.Give(p, "bay", null), ben).Ok);
        EntityId either = new(9003);
        WhenOneComes(pet => { if (pet.Owner == Ben) _keeper.Made(either, "bay", EntityId.None, lies); });
        var call = _kiln.As(_mod, () => _keeper.Call(ben.Entity.Id));
        _kiln.Step(3);
        Assert.Equal(PetTransition.Reviving, TheHorse().Transition);
        Assert.False(_world.LooksOn.ContainsKey(either));
        _kiln.StepUntil(() => up.IsCompleted && call.IsCompleted, maxSteps: 600);
        Assert.True(up.Result.Ok && call.Result.Ok);
    }

    /// <summary>Two friends call their bays at the same moment, side by side: the body of one can be taken for the other's until Kiln.Pets says whose it is.</summary>
    [Fact]
    public void AHorseTakenForAnothersDoesntKeepTheArmourOfThatOne()
    {
        var before = Out("bay", null);
        Assert.True(Ask(_keeper.SendHome).Ok);
        var ben = Join(Ben);
        Assert.True(Ask(p => _keeper.Give(p, "bay", null), ben).Ok);
        Assert.Equal("t4-crimson", _world.StableOf(Ben).Horses[0].Armor);
        EntityId next = new(before.Value + 1);
        Made(next, "bay", ben.Entity.Id);
        Assert.Equal(HorseModels.IdOf("models/warhorse"), LookOf(next));
        Assert.True(Call().Ok);
        Assert.Equal((next, null), (Body, LookOf(Body)));
    }

    /// <summary>Where a horse can be given another coat, one from before comes in the armour of its new one, as it always did.</summary>
    [Fact]
    public void AnotherCoatBringsItsOwnArmour()
    {
        Out("bay", "t4-crimson");
        foreach (var coat in new[] { "black", "cream", "bay" })
        {
            PlaceBody(5);
            Assert.True(Ask(p => _keeper.SetLivery(p, coat)).Ok);
            Assert.Equal(HorseModels.IdOf(coat == "bay" ? "models/warhorse" : "models/warhorse_" + coat), LookOf(Body));
        }
        PlaceBody(5);
        Assert.True(Ask(p => _keeper.SetLivery(p, "pegasus")).Ok);
        Assert.False(_world.LooksOn.ContainsKey(Body));
    }

    [Fact]
    public void WhatIsPutOnAHorseOrTakenOffShowsOnTheLivingBody()
    {
        var body = Out("grey", null);
        Bag.Add("t6");
        Assert.True(Dress(State.Id, "t6").Ok);
        Assert.Equal((body, Look("grey-t6")), (Body, LookOf(body)));
        Assert.True(Dress(State.Id, null).Ok);
        Assert.Equal((body, null), (Body, LookOf(body)));
    }

    /// <summary>A model lasts as long as its body.</summary>
    [Fact]
    public void ItIsPutOnAgainAfterEveryWayABodyCanBeAnotherOne()
    {
        var first = Out("bay", "t1");
        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.True(Call().Ok);
        var second = Body;
        Assert.NotEqual(first, second);
        Assert.Equal(Look("bay-t1"), LookOf(second));

        // The kit takes the body that lies there away again a step later.
        EntityId lies = default;
        _keeper.LiesDown += (fallen, _) => lies = fallen;
        _kiln.Pets.Down(TheHorse().Id);
        _kiln.Step(5);
        Assert.False(lies.IsNone);
        Assert.Equal(Look("bay-t1"), LookOf(lies));
        Assert.Equal("horse/helped-up", Ask(_keeper.Revive).Key);
        Assert.Equal(Look("bay-t1"), LookOf(Body));
    }

    [Fact]
    public void ALookIsTriedOutBesideTheHorseAndOnlyDrawn()
    {
        Assert.Equal("admin/look-none-out", TryLook("t6").Key);
        Give("black");
        Assert.Equal("admin/look-none-out", TryLook("t6").Key);
        MyStable.Horses[0].Armor = "t1";
        Assert.True(Call().Ok);
        foreach (var (words, look) in new (string, Guid?)[]
                 {
                     ("t6", Look("black-t6")), ("Grey T1", Look("grey-t1")), ("cream-t6", Look("cream-t6")), ("grey", HorseModels.IdOf("models/tack_grey")), ("grey t4-azure", HorseModels.IdOf("models/warhorse_grey")),
                     ("black", null), ("", Look("black-t1")),
                 })
        {
            Assert.True(TryLook(words).Ok, words);
            Assert.Equal(look, LookOf(Body));
        }
        Assert.Equal(("black", "t1"), (State.Livery, State.Armor));
    }

    [Fact]
    public void ALookThatIsTriedOutStaysUntilItIsTakenBack()
    {
        var first = Out("bay", "t1");
        Assert.True(TryLook("grey-t6").Ok);
        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.True(Call().Ok);
        Assert.NotEqual(first, Body);
        Assert.Equal(Look("grey-t6"), LookOf(Body));
        // In the step the body is made in, too: nobody sees it in its own look first.
        EntityId made = new(9001);
        Made(made, "bay", _ada.Entity.Id);
        Assert.Equal(Look("grey-t6"), LookOf(made));

        Assert.Equal("admin/look-own", TryLook(" ").Key);
        Assert.Equal(Look("bay-t1"), LookOf(Body));
        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.True(Call().Ok);
        Assert.Equal(Look("bay-t1"), LookOf(Body));
    }

    /// <summary>Or its player would buy an armour and see nothing of it.</summary>
    [Fact]
    public void WhatIsPutOnTheHorseEndsTheTrying()
    {
        Out("bay", null);
        Assert.True(TryLook("grey").Ok);
        Bag.Add("t6");
        Assert.True(Dress(State.Id, "t6").Ok);
        Assert.Equal(Look("bay-t6"), LookOf(Body));
    }

    [Fact]
    public void TheHorseUnderThePlayerCountsAndNotTheirOwn()
    {
        var mine = Out("bay", null);
        var bob = _kiln.Players.Join("Bob");
        _kiln.Step();
        _world.Riders[mine] = bob.Entity;
        Assert.True(_kiln.As(_mod, () => _keeper.TryLook(bob.Entity, "t6")).Ok);
        Assert.Equal(Look("bay-t6"), LookOf(mine));
        _world.Riders.Remove(mine);
        Assert.Equal("admin/look-none-out", _kiln.As(_mod, () => _keeper.TryLook(bob.Entity, "")).Key);
    }

    /// <summary>Only what has the same joints: a horse can't be drawn as a pegasus.</summary>
    [Theory]
    [InlineData("none")]
    [InlineData("pegasus")]
    [InlineData("t7")]
    [InlineData("pegasus-l1")]
    public void WhatThisHorseCantBeIsAnsweredWithWhatItCan(string words)
    {
        var body = Out("bay", null);
        var answer = TryLook(words);
        Assert.Equal((false, "admin/looks"), (answer.Ok, answer.Key));
        Assert.Equal(["bay, black, grey, chestnut, cream", "t1, t6, l1, t4-crimson"], answer.Args);
        Assert.False(_world.LooksOn.ContainsKey(body));
        Assert.Null(MyStable.Horses[0].Look);
    }

    [Fact]
    public void AnOlderKilnSaysThatItCant()
    {
        _world.ChangesLooks = false;
        Out("bay", "t1");
        Assert.Equal("admin/look-cant", TryLook("t6").Key);
        Assert.Equal(("t1", null), (State.Armor, MyStable.Horses[0].Look));
    }

    /// <summary>Like every Kiln up to 33.27, and one that doesn't know this game's version: nothing is asked of it, and nothing goes wrong.</summary>
    [Fact]
    public void WhereKilnCantChangeAModelAHorseKeepsItsOwnLook()
    {
        var body = Out("bay", "t1");
        _kiln.Capabilities.Override("visuals.creature_model", false);
        Assert.False(_kiln.As(_mod, () => LiveLooks.Can));
        Assert.False(_kiln.As(_mod, () => LiveLooks.Set(body, Look("bay-t1"), _mod.Context.Log)));
    }
}
