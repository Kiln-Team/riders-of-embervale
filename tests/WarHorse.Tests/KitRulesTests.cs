// SPDX-License-Identifier: MIT
// What the window shows for each state of a horse, the key learner, the riding tips and what passes over the wire.
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class KitRulesTests
{
    private static readonly Guid Hers = new("11111111-1111-1111-1111-111111111111"), Other = new("22222222-2222-2222-2222-222222222222");

    /// <summary>The horse whose turn it is.</summary>
    private static HorseCard Card(HorseWhereabouts where, float distance = -1, HorseOrder order = HorseOrder.Follow) =>
        new() { Id = Hers, Chosen = true, Where = where, Order = order, Distance = distance, Health = 300, HealthMax = 400 };

    private static HorseView View(params HorseCard[] horses) => new() { Horses = horses, Stalls = 8 };

    private static WindowModel Window(HorseCard horse, double age = 0) => WindowModel.Of(true, View(horse), age);

    private static string StatusOf(HorseCard horse, double age = 0) => CardStatus.Of(horse, WindowModel.Rest(horse, age)).Key;

    [Fact]
    public void WithoutTheModOnTheServerOrAnAnswerThereIsNoHorsePage()
    {
        Assert.Equal(WindowPage.NoMod, WindowModel.Of(false, View(Card(HorseWhereabouts.Home)), 0).Page);
        Assert.Equal(WindowPage.Loading, WindowModel.Of(true, null, 0).Page);
        Assert.Equal(WindowPage.NotReady, WindowModel.Of(true, new HorseView { Ready = false }, 0).Page);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutAHorseACallBringsOneOnlyWhereTheyNeedNotBeTamed(bool tamed)
    {
        var model = WindowModel.Of(true, new HorseView { Tamed = tamed }, 0);
        Assert.Equal((WindowPage.Empty, !tamed), (model.Page, model.CanCall));
        Assert.Equal(tamed ? WindowFocus.None : WindowFocus.Call, model.Focus);
        Assert.Null(model.Horse);
        Assert.False(model.CanRename || model.CanSetFree || model.ShowLooks || model.ShowOrders);
    }

    [Fact]
    public void AHorseAtHomeCanBeCalledNamedAndSetFree()
    {
        var model = Window(Card(HorseWhereabouts.Home));
        Assert.Equal("window/home", StatusOf(Card(HorseWhereabouts.Home)));
        Assert.True(model.CanCall && model.CanRename && model.CanSetFree);
        Assert.False(model.ShowOrders || model.CanOrder || model.CanSendHome);
        Assert.Null(model.Metres);
    }

    [Theory]
    [InlineData((int)HorseOrder.Follow, "window/follow", true)]
    [InlineData((int)HorseOrder.Stay, "window/stay", false)]
    [InlineData((int)HorseOrder.Defend, "window/defend", true)]
    public void AHorseThatIsOutSaysWhatItDoesAndTakesOrders(int order, string status, bool offersStay)
    {
        var horse = Card(HorseWhereabouts.Out, 12.4f, (HorseOrder)order);
        var model = Window(horse);
        Assert.Equal(status, StatusOf(horse));
        Assert.Equal(offersStay, model.OffersStay);
        Assert.True(model.ShowOrders && model.CanOrder && model.CanSendHome && model.CanSetFree);
        Assert.Equal(12, model.Metres);
        Assert.Equal(0.75f, WindowModel.HealthOf(horse));
        Assert.Null(WindowModel.HealthOf(horse with { HealthMax = 0 }));
    }

    [Fact]
    public void BesideItsOwnerTheCallButtonOffersTheSaddle()
    {
        Assert.True(Window(Card(HorseWhereabouts.Out, 3)).OffersMount);
        Assert.True(Window(Card(HorseWhereabouts.Out, (float)HorseKeeper.MountRange)).OffersMount);
        Assert.False(Window(Card(HorseWhereabouts.Out, (float)HorseKeeper.MountRange + 0.1f)).OffersMount);  // a call there does not mount
        Assert.False(Window(Card(HorseWhereabouts.Out)).OffersMount);
        Assert.False(Window(Card(HorseWhereabouts.Ridden, 0)).OffersMount);
        Assert.False(Window(Card(HorseWhereabouts.Downed, 1)).OffersMount);
    }

    [Theory]
    [InlineData(true, "window/riding")]
    [InlineData(false, "window/friend-riding")]
    public void ARiddenHorseIsNotOrderedAbout(bool mine, string status)
    {
        var horse = Card(HorseWhereabouts.Ridden, 0) with { RiddenByYou = mine };
        var model = Window(horse);
        Assert.Equal(status, StatusOf(horse));
        Assert.False(model.CanCall || model.CanOrder || model.CanSendHome || model.CanSetFree);
        Assert.True(model.CanRename);
        Assert.Equal(WindowFocus.Card, model.Focus);
    }

    /// <summary>Its armour protects it and stands in the window, but this player's game couldn't load the model.</summary>
    [Fact]
    public void ItSaysWhyAPlayerSeesNoArmourOnAHorse()
    {
        static string Note(HorseCard horse) => WindowModel.Of(true, View(horse), 0, default, static (coat, armor) => (coat, armor) == ("black", "t1")).NoteKey;
        var horse = Card(HorseWhereabouts.Out, 5) with { Livery = "black", Armor = "t1" };
        Assert.Equal("armor/not-drawn", Note(horse));
        Assert.Equal("", Note(horse with { Armor = "t6" }));
        Assert.Equal("", Note(horse with { Armor = "" }));
        Assert.Equal("", Window(horse).NoteKey);
        // What to do about a fallen one is more important.
        Assert.Equal("window/downed-note", Note(horse with { Where = HorseWhereabouts.Downed, RestSeconds = 245 }));
    }

    [Fact]
    public void AFallenHorseNearbyCanBeHelpedUpAndSaysHowLongUntilItCanBeCalled()
    {
        var horse = Card(HorseWhereabouts.Downed, 3) with { RestSeconds = 245 };
        var model = Window(horse);
        Assert.Equal(("window/downed", "window/downed-note"), (StatusOf(horse), model.NoteKey));
        Assert.Equal("4:05", Assert.Single(model.NoteArgs));
        Assert.True(model.ShowHelpUp && model.CanHelpUp && model.CanSendHome);
        Assert.Equal(WindowFocus.HelpUp, model.Focus);
        Assert.False(model.CanCall || model.CanOrder || model.CanSetFree);

        var later = Window(horse, age: 246);
        Assert.Equal("window/downed-rested-note", later.NoteKey);
        Assert.Empty(later.NoteArgs);
        Assert.True(later.CanCall);
    }

    [Fact]
    public void AFallenHorseFarAwaySaysHowFarAndCanOnlyBeHelpedUpBesideIt()
    {
        var model = Window(Card(HorseWhereabouts.Downed, 60) with { RestSeconds = 245 });
        Assert.Equal(60, model.Metres);
        Assert.True(model.ShowHelpUp);
        Assert.False(model.CanHelpUp);
        Assert.True(model.CanSendHome);
        Assert.True(Window(Card(HorseWhereabouts.Downed, (float)HorseKinds.ReviveRange)).CanHelpUp);
        Assert.False(Window(Card(HorseWhereabouts.Downed, (float)HorseKinds.ReviveRange + 0.1f)).CanHelpUp);
    }

    [Fact]
    public void AFallenHorseThatRestsAtHomeCountsDownAndThenAnswers()
    {
        var horse = Card(HorseWhereabouts.Downed) with { RestSeconds = 90 };
        var resting = Window(horse);
        Assert.Equal(("window/resting", "window/resting-note"), (StatusOf(horse), resting.NoteKey));
        Assert.Equal(2, Assert.Single(CardStatus.Of(horse, 90).Args));  // whole minutes on its card
        Assert.Equal("1:30", Assert.Single(resting.NoteArgs));
        Assert.False(resting.CanCall);
        // It comes to its owner to be helped up: on open ground, where it fell among stones.
        Assert.True(resting.ShowHelpUp && resting.CanHelpUp);
        Assert.Equal(WindowFocus.HelpUp, resting.Focus);
        Assert.False(resting.CanSendHome || resting.ShowOrders);

        var later = Window(horse, age: 91);
        Assert.Equal(("window/rested", "window/rested-note"), (StatusOf(horse, 91), later.NoteKey));
        Assert.True(later.CanCall);
    }

    [Fact]
    public void TheHornsWaitRunsOutWhileTheWindowIsOpen()
    {
        var view = View(Card(HorseWhereabouts.Home)) with { CallWaitSeconds = 3 };
        var now = WindowModel.Of(true, view, 0.5);
        Assert.Equal(3, now.CallWait);
        Assert.False(now.CanCall);
        var later = WindowModel.Of(true, view, 5);
        Assert.Equal(0, later.CallWait);
        Assert.True(later.CanCall);
    }

    [Fact]
    public void ThePageIsAboutTheHorseThatWasClickedAndElseAboutTheOneCalledLast()
    {
        var view = View(new HorseCard { Id = Other, Where = HorseWhereabouts.Home }, Card(HorseWhereabouts.Out, 20));
        Assert.Equal(Hers, WindowModel.Of(true, view, 0).Horse!.Id);
        var other = WindowModel.Of(true, view, 0, Other);
        Assert.Equal(Other, other.Horse!.Id);
        Assert.True(other.CanCall && other.CanRename && other.CanSetFree);
        Assert.False(other.ShowOrders);  // it stands at home, whatever the other one does
        // Set free meanwhile, the page is about the usual one again.
        Assert.Equal(Hers, WindowModel.Of(true, View(Card(HorseWhereabouts.Out, 20)), 0, Other).Horse!.Id);
    }

    [Fact]
    public void AnotherHorseThatFellCanBeCalledOnceItHasRestedButNotBeHelpedUp()
    {
        var fallen = new HorseCard { Id = Other, Where = HorseWhereabouts.Downed, RestSeconds = 60 };
        var view = View(Card(HorseWhereabouts.Out, 2), fallen);
        var model = WindowModel.Of(true, view, 0, Other);
        Assert.Equal("window/resting-other-note", model.NoteKey);
        Assert.False(model.ShowHelpUp || model.CanCall || model.CanSetFree);
        var later = WindowModel.Of(true, view, 61, Other);
        Assert.Equal("window/rested-other-note", later.NoteKey);
        Assert.True(later.CanCall);
    }

    [Fact]
    public void AHorsesCoatIsItsOwnWhereHorsesAreTamed()
    {
        var view = View(Card(HorseWhereabouts.Home), new HorseCard { Id = Other, Where = HorseWhereabouts.Home });
        Assert.False(WindowModel.Of(true, view, 0).ShowLooks);
        var old = view with { Tamed = false };
        var model = WindowModel.Of(true, old, 0);
        Assert.True(model.ShowLooks && model.CanChangeLook);
        Assert.False(WindowModel.Of(true, old, 0, Other).ShowLooks);  // only the one whose turn it is
        var ridden = WindowModel.Of(true, View(Card(HorseWhereabouts.Ridden, 0)) with { Tamed = false }, 0);
        Assert.True(ridden.ShowLooks);
        Assert.False(ridden.CanChangeLook);  // the server would refuse it
    }

    /// <summary>One press is enough to call the one that was called last: the window opens on it, with the focus on Call. Where there is nothing to call it is on what there is to do.</summary>
    [Theory]
    [InlineData((int)HorseWhereabouts.Home, -1f, 0f, (int)WindowFocus.Call)]
    [InlineData((int)HorseWhereabouts.Out, 60f, 0f, (int)WindowFocus.Call)]
    [InlineData((int)HorseWhereabouts.Out, 2f, 0f, (int)WindowFocus.Call)]       // "Get on"
    [InlineData((int)HorseWhereabouts.Downed, -1f, 0f, (int)WindowFocus.Call)]   // it has rested at home, where it could be helped up as well
    [InlineData((int)HorseWhereabouts.Downed, -1f, 60f, (int)WindowFocus.HelpUp)]
    [InlineData((int)HorseWhereabouts.Downed, 60f, 0f, (int)WindowFocus.Call)]
    [InlineData((int)HorseWhereabouts.Downed, 2f, 0f, (int)WindowFocus.HelpUp)]  // it lies right there
    [InlineData((int)HorseWhereabouts.Downed, 2f, 60f, (int)WindowFocus.HelpUp)]
    [InlineData((int)HorseWhereabouts.Downed, 60f, 60f, (int)WindowFocus.Card)]
    [InlineData((int)HorseWhereabouts.Ridden, 0f, 0f, (int)WindowFocus.Card)]
    public void OnePressCallsTheOneThatWasCalledLast(int where, float distance, float rests, int focus)
    {
        var view = View(new HorseCard { Id = Other, Where = HorseWhereabouts.Home }, Card((HorseWhereabouts)where, distance) with { RestSeconds = rests });
        var model = WindowModel.Of(true, view, 0);
        Assert.Equal((Hers, (WindowFocus)focus), (model.Picked, model.Focus));
        if (model.Focus == WindowFocus.Call) Assert.Equal(new HorseRequest(KitAsk.Call, Horse: Hers), model.AsksFor(new(StableClick.Call, model.Picked)));
    }

    [Fact]
    public void TheFocusGetsItsPlaceOnceMoreWithTheFirstNewWordAfterTheKey()
    {
        var first = new FirstFocus();
        // The horn or /horse: the word that opened the window is new.
        first.Opened(50_000);
        Assert.True(first.Now(49_990));
        Assert.False(first.Now(49_990));
        Assert.False(first.Now(50_100));
        // The key: at first there is only what was said before a long ride.
        first.Opened(90_000);
        Assert.True(first.Now(50_100));
        Assert.False(first.Now(50_100));
        Assert.True(first.Now(90_080));
        Assert.False(first.Now(90_080));
        Assert.False(first.Now(91_080));
        // Whoever has pressed something by then keeps the focus where it is.
        first.Opened(120_000);
        Assert.True(first.Now(91_080));
        first.Pressed();
        Assert.False(first.Now(120_080));
        // Nothing was known yet: the first page is the first answer.
        first.Opened(150_000);
        Assert.True(first.Now(150_080));
        Assert.False(first.Now(151_080));
    }

    /// <summary>Only a call that brings somebody closes the window. One that was refused leaves it open with the reason, and getting on has an end of its own (<see cref="WindowModel.Sits"/>).</summary>
    [Fact]
    public void ACallThatWorkedClosesTheWindowAndNothingElseDoes()
    {
        HorseRequest call = new(KitAsk.Call, Horse: Hers), hers = new(KitAsk.DragonCall, Horse: Hers);
        Assert.All((string[])["horse/coming", "horse/first", "horse/rested"], key => Assert.True(KitServer.Comes(call, StableReply.Done(key, "Bella", 1))));
        Assert.True(KitServer.Comes(hers, StableReply.Done("own-dragon/coming")));
        Assert.False(KitServer.Comes(call, StableReply.No("horse/no-room")));
        Assert.False(KitServer.Comes(hers, StableReply.No("own-dragon/no-sky")));
        Assert.False(KitServer.Comes(call, StableReply.Done("")));  // they climb on
        Assert.False(KitServer.Comes(call, default));
        Assert.All(Enum.GetValues<KitAsk>().Except([KitAsk.Call, KitAsk.DragonCall]), ask => Assert.False(KitServer.Comes(new(ask, Horse: Hers), StableReply.Done("horse/coming", "Bella"))));
        foreach (var (open, close) in new[] { (true, false), (false, true), (false, false) })
        {
            var writer = new NetWriter();
            new HorseView { Open = open, Close = close, Ready = true, Line = "Bella" }.Encode(writer);
            var reader = new NetReader(writer.ToArray());
            var read = HorseView.Decode(ref reader);
            Assert.Equal((open, close, true, "Bella"), (read.Open, read.Close, read.Ready, read.Line));
        }
    }

    [Fact]
    public void AHorseIsSetFreeByASecondPressAndNotByADoubleClick()
    {
        var press = new SecondPress();
        Assert.False(press.Armed(Hers, 1000));
        Assert.False(press.Press(Hers, 1000));
        Assert.True(press.Armed(Hers, 1000));
        Assert.False(press.Press(Hers, 1000 + SecondPress.TooSoonMs - 1));  // the other half of a double click
        Assert.False(press.Armed(Other, 2000));
        Assert.False(press.Press(Other, 2000));  // another horse is asked about anew
        Assert.False(press.Press(Hers, 3000));
        Assert.True(press.Press(Hers, 4000));
        Assert.False(press.Armed(Hers, 4000));  // it is done, or the server said no: the next one begins anew
        Assert.False(press.Press(Hers, 5000));
        Assert.False(press.Press(Hers, 5000 + SecondPress.ArmedMs));  // too late
        press.Forget();
        Assert.False(press.Armed(Hers, 5001 + SecondPress.ArmedMs));
    }

    [Fact]
    public void AWindowAsksAsOftenAsItNeedsAndNoGameAsksFaster()
    {
        var pace = new AskPace();
        EntityId ada = new(1), ben = new(2);
        Assert.True(pace.Allows(ada, look: true, 1000));
        Assert.True(pace.Allows(ada, look: false, 1010));  // a click right after a look
        Assert.True(pace.Allows(ben, look: false, 1010));  // somebody else's
        var through = 0;
        for (var ms = 1011; ms < 2010; ms++)
            if (pace.Allows(ada, look: false, ms)) through++;
        Assert.InRange(through, 1, 5);

        // the window's own rhythm: a look every second, a click whenever a person can
        for (var ms = 3000; ms < 9000; ms += 1000) Assert.True(pace.Allows(ada, look: true, ms));
        for (var ms = 3000; ms < 9000; ms += 250) Assert.True(pace.Allows(ada, look: false, ms));
    }

    [Fact]
    public void AChangeGoesOnlyToAWindowThatIsOpen()
    {
        var pace = new AskPace();
        EntityId ada = new(1);
        Assert.False(pace.IsWatching(ada, 1000));
        Assert.True(pace.Allows(ada, look: true, 1000));
        Assert.True(pace.IsWatching(ada, 2400));
        Assert.False(pace.IsWatching(ada, 1000 + AskPace.Watches));
        Assert.True(pace.Allows(ada, look: true, 5000));
        pace.Forget(ada);  // left: the next player may get the same number
        Assert.False(pace.IsWatching(ada, 5001));
        Assert.False(pace.IsWatching(new EntityId(2), 5001));
    }

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(0.2, "0:01")]
    [InlineData(65, "1:05")]
    [InlineData(3599.5, "60:00")]
    public void TheClockRoundsUpSoItNeverSaysNothingIsLeftWhenSomethingIs(double seconds, string text) =>
        Assert.Equal(text, WindowModel.Clock(seconds));

    [Fact]
    public void AKeyIsNamedAfterTwoPressesThatMatchAnAction()
    {
        var keys = new KeyLearner();
        Assert.Null(keys.KeyFor(RideAction.Jump));
        keys.KeyDown(32, 1000);
        keys.Pressed(RideAction.Jump, 1030);
        Assert.Null(keys.KeyFor(RideAction.Jump));
        keys.KeyDown(32, 2000);
        keys.Pressed(RideAction.Jump, 2030);
        Assert.Equal(32u, keys.KeyFor(RideAction.Jump));
        Assert.Null(keys.KeyFor(RideAction.Sprint));
    }

    [Fact]
    public void AKeyPressedLongBeforeOrAlreadyUsedIsNoEvidence()
    {
        var keys = new KeyLearner();
        keys.KeyDown(65, 0);
        keys.Pressed(RideAction.Sprint, 500);  // too long after the key
        keys.KeyDown(16, 1000);
        keys.Pressed(RideAction.Sprint, 1010);
        keys.Pressed(RideAction.Sprint, 1020);  // the same press again
        Assert.Null(keys.KeyFor(RideAction.Sprint));
    }

    [Fact]
    public void AMovementKeyIsTheOneTheStickWentOverWith()
    {
        System.Numerics.Vector2 still = default, forward = new(0, 1), both = new(0.7f, 0.7f);
        Assert.Equal(RideAction.Forward, MoveKeys.Began(still, forward));
        Assert.Equal(RideAction.Back, MoveKeys.Began(still, -forward));
        Assert.Equal(RideAction.Right, MoveKeys.Began(still, new(1, 0)));
        Assert.Equal(RideAction.Left, MoveKeys.Began(still, new(-1, 0)));
        Assert.Equal(RideAction.Right, MoveKeys.Began(forward, both));  // forward was down already
        Assert.Null(MoveKeys.Began(still, both));  // two at once: nobody can tell which is which
        Assert.Null(MoveKeys.Began(both, forward));  // a key let go
        Assert.Null(MoveKeys.Began(forward, forward));

        var keys = new KeyLearner();
        Assert.Equal((uint)'W', KeyLearner.Usual(RideAction.Forward));
        keys.Does(RideAction.Forward, 'Z');
        Assert.Null(keys.KeyFor(RideAction.Forward));
        keys.Does(RideAction.Forward, 'Z');
        Assert.Equal((uint)'Z', keys.KeyFor(RideAction.Forward));
        Assert.Equal(["W", "Shift", "Space", "Num *", "Num 7", "Page Down", "Up"], new uint[] { 'W', 0x10, 0x20, 0x6A, 0x67, 0x22, 0x26 }.Select(RideKeyNames.NameOf));
        // Those that have a key in a picture have one from the first ride on.
        foreach (var key in Enum.GetValues<RideKey>()) Assert.All(DragonRidePainter.ActionsOf(key), a => Assert.NotNull(KeyLearner.Usual(a)));
        foreach (var sign in Enum.GetValues<LeanSign>()) Assert.NotNull(KeyLearner.Usual(WildHudPainter.ActionOf(sign)));
    }

    [Fact]
    public void AKeyNeedsAClearLead()
    {
        var keys = new KeyLearner();
        var now = 0L;
        void Press(uint key)
        {
            now += 1000;
            keys.KeyDown(key, now);
            keys.Pressed(RideAction.Sneak, now + 10);
        }
        Press(67);
        Press(67);
        Press(87);
        Assert.Equal(67u, keys.KeyFor(RideAction.Sneak));  // two to one
        Press(87);
        Press(67);
        Assert.Null(keys.KeyFor(RideAction.Sneak));  // three to two
    }

    [Fact]
    public void TheRidingTextNamesActionsUntilTheKeysAreKnown()
    {
        static string Text(string key) => $"[{key}]";
        static string With(string key, object arg) => $"[{key} {arg}]";

        // gallop, jump, rear (dodge), kick (back and dodge), get off
        Assert.Equal(new object[] { "[key/sprint]", "[key/jump]", "[key/dodge]", "[key/back-and [key/dodge]]", "[key/sneak]" },
            RideKeyNames.Compose(null, null, null, null, Text, With));
        Assert.Equal(new object[] { "Shift", "Space", "Alt", "[key/back-and Alt]", "[key/or-dismount C]" },
            RideKeyNames.Compose("Shift", "Space", "Alt", "C", Text, With));
    }

    [Fact]
    public void TheRidingTipsStopAfterAFewRides()
    {
        var record = new RideRecord();
        for (var ride = 0; ride < RideTips.Rides; ride++) Assert.True(RideTips.Count(record));
        Assert.False(RideTips.Count(record));
        Assert.False(RideTips.Count(record));
        Assert.Equal(RideTips.Rides, record.RidesWithTips);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void TheRidingGuideMatchesEachMountsCapabilities(string language)
    {
        string Text(string key, object[] args) => Texts.Get(language, key, args);
        object[] Known() => RideKeyNames.Compose("Shift", "Space", "Ctrl", "C", k => Texts.Get(language, k), (k, a) => Texts.Get(language, k, a));
        object[] Unknown() => RideKeyNames.Compose(null, null, null, null, k => Texts.Get(language, k), (k, a) => Texts.Get(language, k, a));
        var files = Mounts.Files();
        Mount Custom(string baseKey, string over) =>
            Mount.Read("custom", k => k == "custom" ? $$"""{"format": 1, "key": "custom", "like": "{{baseKey}}", {{over}}}""" : files.GetValueOrDefault(k));

        foreach (var args in new[] { Known(), Unknown() })
        {
            var gallop = Texts.Get(language, "ride/tip-gallop", args[0]);
            var swimFast = Texts.Get(language, "ride/tip-swim-fast", args[0]);
            var jump = Texts.Get(language, "ride/tip-jump", args[1]);
            var rear = Texts.Get(language, "ride/tip-rear", args[2]);
            var kick = Texts.Get(language, "ride/tip-kick", args[3]);
            var off = Texts.Get(language, "ride/tip-off", args[4]);
            var move = Texts.Get(language, "window/ride-move");

            foreach (var key in new[] { "horse", "pegasus" })
            {
                var mount = Mounts.Find(key)!;
                Assert.Equal(Texts.Get(language, "window/ride-help", args), RideKeyNames.Format(mount, args, forWindow: true, Text));
                Assert.Equal(Texts.Get(language, "ride/tips", args), RideKeyNames.Format(mount, args, forWindow: false, Text));
            }

            foreach (var key in new[] { "fox", "leopard", "croc", "scorpion" })
            {
                var mount = Mounts.Find(key)!;
                var card = RideKeyNames.Format(mount, args, forWindow: true, Text);
                var tips = RideKeyNames.Format(mount, args, forWindow: false, Text);
                Assert.Equal($"{move} {gallop} · {jump} · {off}", card);
                Assert.Equal($"{gallop}  ·  {jump}  ·  {off}", tips);
                Assert.DoesNotContain(rear, card);
                Assert.DoesNotContain(kick, card);
                Assert.DoesNotContain((string)args[2], card);
                Assert.DoesNotContain(rear, tips);
                Assert.DoesNotContain(kick, tips);
                Assert.DoesNotContain((string)args[2], tips);
            }

            var turtle = Mounts.Find("turtle")!;
            Assert.Equal($"{move} {swimFast} · {jump} · {off}", RideKeyNames.Format(turtle, args, forWindow: true, Text));
            Assert.Equal($"{swimFast}  ·  {jump}  ·  {off}", RideKeyNames.Format(turtle, args, forWindow: false, Text));
            Assert.DoesNotContain(gallop, RideKeyNames.Format(turtle, args, forWindow: false, Text));

            var frontOnly = Custom("horse", """ "fights": {"behind": false} """);
            Assert.Equal($"{move} {gallop} · {jump} · {rear} · {off}", RideKeyNames.Format(frontOnly, args, forWindow: true, Text));
            Assert.Equal($"{gallop}  ·  {jump}  ·  {rear}  ·  {off}", RideKeyNames.Format(frontOnly, args, forWindow: false, Text));

            var behindOnly = Custom("horse", """ "fights": {"front": false} """);
            Assert.Equal($"{move} {gallop} · {jump} · {kick} · {off}", RideKeyNames.Format(behindOnly, args, forWindow: true, Text));
            Assert.Equal($"{gallop}  ·  {jump}  ·  {kick}  ·  {off}", RideKeyNames.Format(behindOnly, args, forWindow: false, Text));

            var walkerOnly = Custom("turtle", """ "parts": {"swims": false} """);
            Assert.Equal($"{move} {jump} · {off}", RideKeyNames.Format(walkerOnly, args, forWindow: true, Text));
            Assert.Equal($"{jump}  ·  {off}", RideKeyNames.Format(walkerOnly, args, forWindow: false, Text));
        }
    }

    [Fact]
    public void RideTipsMessageCarriesTheMountAndSurvivesV23Frames()
    {
        var fox = Mounts.Find("fox")!;
        var horse = Mounts.Find("horse")!;
        var turtle = Mounts.Find("turtle")!;
        EntityId foxId = new(11), horseId = new(12), turtleId = new(13), unknownId = new(14);
        var tips = new RideTips(null!, null!, id => id == foxId ? fox : id == horseId ? horse : id == turtleId ? turtle : null);
        var record = new RideRecord();

        Assert.Equal(new RideTipsMessage(true, "fox"), tips.OnMountedMessage(record, foxId));
        Assert.Equal(new RideTipsMessage(true, "horse"), tips.OnMountedMessage(record, horseId));
        Assert.Equal(new RideTipsMessage(true, "turtle"), tips.OnMountedMessage(record, turtleId));
        Assert.Null(tips.OnMountedMessage(record, foxId));
        Assert.Equal(new RideTipsMessage(true, ""), tips.OnMountedMessage(new RideRecord(), unknownId));

        // Mount key round-trips; empty mount stays one byte like v23.
        Assert.Equal(new RideTipsMessage(true, "fox"), RoundTrip(new RideTipsMessage(true, "fox"), RideTipsMessage.Decode));
        Assert.Equal(new RideTipsMessage(false, ""), RoundTrip(new RideTipsMessage(false), RideTipsMessage.Decode));
        var plain = new NetWriter();
        new RideTipsMessage(true).Encode(plain);
        Assert.Equal(1, plain.Length);

        // Old v23 frames, including up to three zero bytes of game padding, decode cleanly.
        for (var pad = 0; pad <= 3; pad++)
        {
            var raw = new byte[1 + pad];
            raw[0] = 1;
            var reader = new NetReader(raw);
            Assert.Equal(new RideTipsMessage(true, ""), RideTipsMessage.Decode(ref reader));
        }

        // Named mount wins over a stale HUD mount; an empty v23 message falls back to the HUD mount, then default.
        Assert.Same(fox, KitClient.TipsMount(KitClient.MountFrom(new RideTipsMessage(true, "fox")), horse));
        Assert.Same(fox, KitClient.TipsMount(KitClient.MountFrom(new RideTipsMessage(true)), fox));
        Assert.Same(Mounts.Default, KitClient.TipsMount(KitClient.MountFrom(new RideTipsMessage(true)), null));
    }

    private delegate T Decoder<out T>(ref NetReader reader);

    private static T RoundTrip<T>(T message, Decoder<T> decode) where T : INetMessage<T>
    {
        var writer = new NetWriter();
        message.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        return decode(ref reader);
    }

    [Fact]
    public void MessagesSurviveTheWire()
    {
        var request = new HorseRequest(KitAsk.Rename, "Bramble Ö", Other);
        Assert.Equal(request, RoundTrip<HorseRequest>(request, HorseRequest.Decode));

        HorseCard[] horses =
        [
            new()
            {
                Id = Hers, Chosen = true, Where = HorseWhereabouts.Downed, Order = HorseOrder.Stay, Name = "Bramble", Livery = "grey", Armor = "t5", ArmorStays = true,
                Health = 12, HealthMax = 480, Distance = 3.5f, RestSeconds = 250, RiddenByYou = true, Rarity = HorseRarity.Epic,
                Gifts = HorseCard.Pack(new HorseGifts(0, 0.2, 0.4, 0.6, 0.8, 1, 0.5)),
            },
            new() { Id = Other },
        ];
        var view = new HorseView { Open = true, Ready = true, Tamed = false, Stalls = 8, Horses = horses, CallWaitSeconds = 1.5f, Line = "Bientôt.", LineOk = false,
            Armors = [new("t4-violet", 3, false), new("t7", 1, true)], Hits = [1.5f, 0.5f], Powers = false };
        var got = RoundTrip<HorseView>(view, HorseView.Decode);
        Assert.Equal(horses, got.Horses);
        Assert.Equal(view.Armors, got.Armors);
        Assert.Equal(view.Hits, got.Hits);
        Assert.Equal(view, got with { Horses = horses, Armors = view.Armors, Hits = view.Hits });
        Assert.Equal([0, 0.2, 0.4, 0.6, 0.8, 1, 0.5], Enum.GetValues<HorseGift>().Select(g => Math.Round(got.Horses[0].Gift(g), 1)));
        Assert.True(got.Horses[0].HasWings);
        Assert.False(got.Horses[1].HasWings);
        Assert.Equal(new RideTipsMessage(true), RoundTrip<RideTipsMessage>(new RideTipsMessage(true), RideTipsMessage.Decode));
        var hud = new HorseHudMessage
        {
            Mode = HorseHudMode.Near, Doing = HorseDoing.WithFriend, Name = "Bramble Ö", Livery = "grey", Health = 117, Tires = true, Wind = 3, Spent = true, Back = 25,
        };
        Assert.Equal(hud, RoundTrip<HorseHudMessage>(hud, HorseHudMessage.Decode));
    }

    /// <summary>It was tamed a moment ago, and looks and answers like any other horse.</summary>
    [Fact]
    public void ItSaysThatAHorseDoesNotFightYet()
    {
        var horse = Card(HorseWhereabouts.Out, 5);
        Assert.Equal("", Window(horse).NoteKey);
        Assert.Equal("window/fights-later", Window(horse with { FightsLater = true }).NoteKey);
        Assert.Equal("window/fights-later", Window(horse with { Where = HorseWhereabouts.Ridden, FightsLater = true }).NoteKey);
        Assert.Equal("window/downed-note", Window(horse with { Where = HorseWhereabouts.Downed, RestSeconds = 9, FightsLater = true }).NoteKey);
        // It gets there on its way to the player's game, and what comes after it too.
        var writer = new NetWriter();
        new HorseView { Horses = [horse with { FightsLater = true }, horse], Hits = [2, 1] }.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        var read = HorseView.Decode(ref reader);
        Assert.Equal([true, false], read.Horses.Select(h => h.FightsLater));
        Assert.Equal([2f, 1f], read.Hits);
    }

    [Fact]
    public void TheViewCarriesTheHorseAsTheOwnerSeesIt()
    {
        var owner = new EntityId(3);
        var state = new HorseState
        {
            Where = HorseWhereabouts.Ridden, Rider = owner, Health = 10, HealthMax = 20, CallReadyIn = TimeSpan.FromSeconds(-2),
        };
        var second = new HorseState { Id = Other, Where = HorseWhereabouts.Home, Gifts = new(1, 1, 1, 1, 1, 1), Armor = "t2", CallReadyIn = TimeSpan.FromSeconds(4), FightsLater = true };
        var rules = new HorseRules(new HorseSettings { Health = { HitsThroughHorseArmor = [2, 1] } });
        var view = HorseView.Of([state, second with { ArmorStays = true }], owner, rules, [new("t5", 2, true)]);
        Assert.Equal((true, 8, 4f), (view.Tamed, view.Stalls, view.CallWaitSeconds));
        Assert.Equal([new ArmorChoice("t5", 2, true)], view.Armors);
        Assert.Equal([2f, 1f, 1.12f, 1.06f, 1f, 0.92f, 0.85f, 0.78f, 0.72f], view.Hits);
        Assert.True(view.Powers);
        rules.ArmorPowers = false;
        Assert.False(HorseView.Of([state], owner, rules, []).Powers);
        Assert.Equal([false, true], view.Horses.Select(h => h.ArmorStays));
        Assert.Equal([false, true], view.Horses.Select(h => h.FightsLater));
        var horse = view.Horses[0];
        Assert.True(horse.RiddenByYou);
        Assert.Equal(("", ""), (horse.Name, horse.Armor));
        Assert.Equal(-1, horse.Distance);
        Assert.Equal((Other, "t2", HorseRarity.Legendary), (view.Horses[1].Id, view.Horses[1].Armor, view.Horses[1].Rarity));
        Assert.False(HorseView.Of([state with { Rider = new EntityId(4) }], owner, rules, []).Horses[0].RiddenByYou);
        Assert.Equal(0, HorseView.Of([], owner, rules, []).CallWaitSeconds);
    }

    [Fact]
    public async Task ALookOrARequestWeDoNotKnowSaysNothingAndChangesNothing()
    {
        var player = new EntityId(1);
        Assert.Equal(default, await KitServer.Ask(player, new HorseRequest(KitAsk.Look)));
        Assert.Equal(default, await KitServer.Ask(player, new HorseRequest(KitAsk.Livery, "purple")));
        Assert.Equal(default, await KitServer.Ask(player, new HorseRequest((KitAsk)200)));
    }

    [Fact]
    public void ASecondCallInTheSameStepGetsOneBusyAnswerWhileTheFirstIsWaiting()
    {
        var pace = new AskPace();
        EntityId ada = new(1);
        var first = pace.BeginCall(ada, 1000, out _);
        Assert.NotNull(first);
        Assert.Null(pace.BeginCall(ada, 1000, out var busy));
        Assert.True(busy);
        Assert.Null(pace.BeginCall(ada, 1000, out busy));
        Assert.False(busy);
        Assert.Null(pace.BeginCall(ada, 1300, out busy));
        Assert.True(busy);
        Assert.True(pace.FinishCall(ada, first));
        Assert.NotNull(pace.BeginCall(ada, 1600, out _));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReplyCannotCloseAnotherPlayersWindowAfterReusingTheSlot(bool stopped)
    {
        var pace = new AskPace();
        EntityId slot = new(1);
        var old = pace.BeginCall(slot, 1000, out _);
        Assert.NotNull(old);
        if (stopped) pace.Clear();
        else pace.Forget(slot);
        var next = pace.BeginCall(slot, 1001, out _);
        Assert.NotNull(next);
        Assert.False(pace.FinishCall(slot, old));
        Assert.True(pace.FinishCall(slot, next));
    }
}
