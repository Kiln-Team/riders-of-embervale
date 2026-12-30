// SPDX-License-Identifier: MIT
// The wild horse on a player's screen: who is told what and when, how the panel moves, and both pictures drawn by a pen that writes down
// every box and word. With WARHORSE_PAGES set to a file the pictures are written there as JSON.
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class WildHudTests
{
    private static readonly EntityId Ann = new(1), Ben = new(2), Mare = new(100), Foal = new(101);
    private static readonly HorseGifts Good = new(.78, .55, .66, .4, .6, .83), Plain = HorseGifts.Average;

    private sealed class Host : IWildHudHost
    {
        public List<EntityId> Here = [Ann, Ben];
        public Dictionary<EntityId, WildSight> Sights = [];
        public List<(EntityId To, WildHudMessage Said)> Sent = [];
        public EntityId Shown;
        public bool Heard = true;

        public IEnumerable<EntityId> Players => Here;

        public WildSight? SeenBy(EntityId player, EntityId shown)
        {
            if (player == Ann) Shown = shown;
            return Sights.TryGetValue(player, out var sight) ? sight : null;
        }

        public bool Send(EntityId player, WildHudMessage message)
        {
            if (Heard) Sent.Add((player, message));
            return Heard;
        }

        public List<(EntityId Who, byte Number)> Numbers = [];
        public void Saw(EntityId player, byte number) => Numbers.Add((player, number));
        public List<(EntityId Who, bool ForThem)> Tastes = [];
        public void Answers(EntityId player, bool forThem) => Tastes.Add((player, forThem));
    }

    private static WildSight Sight(double trust = 0, bool rides = false, Vector2? sign = null, double grip = 1, double done = 0, HorseGifts? gifts = null, string coat = "grey") =>
        new(Mare, coat, gifts ?? Good, trust, false, rides, sign, grip, done);

    private static void Run(WildHudServer server, double seconds)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += 0.05) server.Tick(0.05);
    }

    // --------------------------------------------------------------------------------------------------------- the server

    [Fact]
    public void WhoIsBesideAWildHorseIsToldAndNobodyElse()
    {
        var host = new Host();
        var server = new WildHudServer(host);
        Run(server, 3);
        Assert.Empty(host.Sent);
        host.Sights[Ann] = Sight();
        Run(server, 0.6);
        var (to, said) = Assert.Single(host.Sent);
        Assert.Equal((Ann, true, "grey", Good.Rarity, (byte)0, false), (to, said.Shows, said.Coat, said.Rarity, said.Trust, said.Bucks));
        Assert.Equal(Mare, host.Shown);
        // Nothing changes: again now and then, and once more when it is gone.
        Run(server, 6);
        Assert.InRange(host.Sent.Count, 3, 5);
        host.Sights.Clear();
        host.Sent.Clear();
        Run(server, 6);
        Assert.Equal((Ann, WildHudMessage.Nothing), Assert.Single(host.Sent));
        Assert.Equal(0, server.Showing);
    }

    [Fact]
    public void TheSignOfAThrowIsSentInTheStepItShows()
    {
        var host = new Host { Sights = { [Ann] = Sight(1, rides: true) } };
        var server = new WildHudServer(host);
        Run(server, 1);
        host.Sent.Clear();
        server.Tick(0.05);
        Assert.Empty(host.Sent);
        host.Sights[Ann] = Sight(1, rides: true, sign: -Vector2.UnitX, grip: 0.6, done: 0.25);
        server.Tick(0.01);
        var said = Assert.Single(host.Sent).Said;
        Assert.Equal((LeanSign.Left, true), (said.Sign, said.Bucks));
        Assert.Equal((0.6, 0.25), (Math.Round(HorseHudMessage.Unpack(said.Grip), 2), Math.Round(HorseHudMessage.Unpack(said.Done), 2)));
    }

    [Fact]
    public void EveryThrowHasItsSign()
    {
        Assert.Equal(LeanSign.None, WildHudMessage.SignOf(null));
        // Thrown to the left they lean right, and thrown over its neck they lean back.
        Assert.Equal(LeanSign.Right, WildHudMessage.SignOf(Bucking.Against(BuckThrow.Left)));
        Assert.Equal(LeanSign.Left, WildHudMessage.SignOf(Bucking.Against(BuckThrow.Right)));
        Assert.Equal(LeanSign.Back, WildHudMessage.SignOf(Bucking.Against(BuckThrow.Forward)));
        Assert.Equal(LeanSign.Forward, WildHudMessage.SignOf(Bucking.Against(BuckThrow.Back)));
        Assert.Equal(LeanSign.None, WildHudMessage.SignOf(Bucking.Against(BuckThrow.Hop)));
    }

    [Fact]
    public void WhoLeavesOrHasNoModIsForgotten()
    {
        var host = new Host { Sights = { [Ann] = Sight(), [Ben] = Sight() }, Heard = false };
        var server = new WildHudServer(host);
        Run(server, 1);
        Assert.Equal(0, server.Showing);
        host.Heard = true;
        Run(server, 1);
        Assert.Equal(2, server.Showing);
        host.Here.Remove(Ann);
        Run(server, 1);
        Assert.Equal(1, server.Showing);
        server.Reset();
        Assert.Equal(0, server.Showing);
    }

    [Fact]
    public void TheMessageSurvivesTheWire()
    {
        var said = WildHudMessage.Of(Sight(0.45, true, Vector2.UnitY, 0.7, 0.4) with { Decided = 200, Well = true });
        Assert.Equal(((byte)200, true), (said.Decided, said.Well));
        var writer = new NetWriter();
        said.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        Assert.Equal(said, WildHudMessage.Decode(ref reader));
        Assert.Equal(LeanSign.Forward, said.Sign);
        writer = new NetWriter();
        new WildHudSeen(200).Encode(writer);
        reader = new NetReader(writer.ToArray());
        Assert.Equal(new WildHudSeen(200), WildHudSeen.Decode(ref reader));
    }

    /// <summary>Where a rider has to be quick each sign has a number, and their game says it back.</summary>
    [Fact]
    public void OnlyWhoHasANumberOnTheirScreenIsHeardAboutIt()
    {
        var host = new Host();
        var server = new WildHudServer(host);
        host.Sights[Ann] = Sight(rides: true) with { Number = 7 };
        host.Sights[Ben] = Sight(rides: true);
        server.Hear(Ann, new(7));
        Run(server, 0.6);
        Assert.Equal((byte)7, host.Sent.Last(sent => sent.To == Ann).Said.Number);
        server.Hear(Ann, new(7));
        server.Hear(Ben, new(0));
        Assert.Equal((Ann, (byte)7), Assert.Single(host.Numbers));
        // Nobody is asked who doesn't ride.
        host.Sights[Ann] = Sight() with { Number = 8 };
        Run(server, 0.6);
        Assert.Equal((byte)0, host.Sent.Last(sent => sent.To == Ann).Said.Number);
    }

    /// <summary>"Tame without quick keys" counts for whoever sits on one, from the first word of their game, and goes off again when they turn it off.</summary>
    [Fact]
    public void WhoWantsTheThrowsAnsweredIsHeardWhileTheyRide()
    {
        var writer = new NetWriter();
        new WildHudTaste(true).Encode(writer);
        var reader = new NetReader(writer.ToArray());
        Assert.Equal(new WildHudTaste(true), WildHudTaste.Decode(ref reader));
        Assert.False(new PlayerSettings().TameWithoutQuickKeys);

        var host = new Host();
        var server = new WildHudServer(host);
        host.Sights[Ann] = Sight(rides: true);
        host.Sights[Ben] = Sight();
        server.Wants(Ann, new WildHudTaste(true));
        Run(server, 0.6);
        server.Wants(Ann, new WildHudTaste(true));
        server.Wants(Ben, new WildHudTaste(true));
        server.Wants(Ann, new WildHudTaste(false));
        Assert.Equal([(Ann, true), (Ann, false)], host.Tastes);
    }

    /// <summary>Opening chat or a menu pauses gameplay input samples, and a ride can end between samples: the server still hears of automatic answers on mount-up, on setting changes, and on the next ride.</summary>
    [Fact]
    public void AutomaticAnswersReachTheServerWhileGameplayInputIsGated()
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
        var now = 10_000L;
        var (answered, canSend) = (true, true);
        List<bool> tastes = [];
        List<byte> seen = [];
        var panel = new WildHudPanel(null!, new KeyLearner(), word => seen.Add(word.Number), word => { tastes.Add(word.Answered); return canSend; }, () => answered, () => now);
        var kit = new KitClient(null!, null!);
        typeof(KitClient).GetField("_wild", any)!.SetValue(kit, panel);
        var tick = typeof(KitClient).GetMethod("OnTick", any)!;
        void Tick() => tick.Invoke(kit, [default(TickInfo)]);

        // Mount-up while chat is open: no GameInput.OnSample runs, yet the first bucking message tells the server.
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: false)));
        Tick();
        Assert.Empty(tastes);
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: true)));
        Assert.Equal([true], tastes);
        now += 200;
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: true, sign: Vector2.UnitX)));
        Tick();
        Assert.Single(tastes);

        // Changing the setting while a menu stays open still reaches the server on Client.Tick.
        answered = false;
        Tick();
        Assert.Equal([true, false], tastes);
        answered = true;
        Tick();
        Assert.Equal([true, false, true], tastes);

        // A ride ends and another begins without any input sample or tick in between: the new ride still hears of it.
        panel.Step(PressedKey.None);
        tastes.Clear();
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: false)));
        Assert.Empty(tastes);
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: true)));
        panel.Step(PressedKey.None);
        Assert.Equal([true], tastes);

        // Silence timeout or server switch between rides also clears what the previous ride knew.
        tastes.Clear();
        now += HorseHudPanel.SilenceMs;
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: true)));
        Assert.Equal([true], tastes);

        tastes.Clear();
        panel.Forget();
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: true)));
        Assert.Equal([true], tastes);

        // Another horse directly, without a non-bucking message in between, is a new ride.
        tastes.Clear();
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: true, gifts: Plain, coat: "bay")));
        Assert.Equal([true], tastes);

        // Starting a ride with the option off sends nothing; a failed send retries on the next tick.
        tastes.Clear();
        kit.OnWild(WildHudMessage.Nothing);
        answered = false;
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: true)));
        Tick();
        Assert.Empty(tastes);

        canSend = false;
        answered = true;
        Tick();
        Assert.Equal([true], tastes);
        canSend = true;
        Tick();
        Tick();
        Assert.Equal([true, true], tastes);

        // A drawn sign number also reaches the server without gameplay input samples.
        kit.OnWild(WildHudMessage.Of(Sight(1, rides: true) with { Number = 3 }));
        typeof(WildHudPanel).GetField("_drawn", any)!.SetValue(panel, (byte)3);
        Tick();
        Tick();
        Assert.Equal([(byte)3], seen);

        panel.Forget();
        Tick();
    }

    /// <summary>End-to-end with the server: two consecutive wild rides while gameplay input is gated both tell the server to answer throws.</summary>
    [Fact]
    public void WildHudServerReceivesAutomaticAnswersAcrossRidesWithoutInputSamples()
    {
        var now = 10_000L;
        var host = new Host();
        var server = new WildHudServer(host);
        var panel = new WildHudPanel(null!, new KeyLearner(), word => server.Hear(Ann, word), word => { server.Wants(Ann, word); return true; }, () => true, () => now);
        var forwarded = 0;
        void Deliver()
        {
            while (forwarded < host.Sent.Count)
            {
                var (to, said) = host.Sent[forwarded++];
                if (to == Ann) panel.Receive(said);
            }
        }

        host.Sights[Ann] = Sight(1, rides: true);
        Run(server, 0.6);
        Deliver();
        Assert.Equal([(Ann, true)], host.Tastes);

        host.Sights[Ann] = Sight(1, rides: false);
        Run(server, 0.25);
        Deliver();
        host.Sights[Ann] = Sight(1, rides: true);
        Run(server, 0.25);
        Deliver();
        Assert.Equal([(Ann, true), (Ann, true)], host.Tastes);
    }

    // ---------------------------------------------------------------------------------------------------------- the model

    /// <summary>And on their screen the right key goes down by itself.</summary>
    [Fact]
    public void AnsweredForThemTheRightKeyLightsUp()
    {
        foreach (var sign in WildHudModel.Signs)
        {
            var model = new WildHudModel();
            var said = new WildHudMessage { Shows = true, Bucks = true, Sign = sign };
            Assert.Equal(PressedKey.None, WildHudModel.Answer(said with { Bucks = false }));
            Assert.Equal(PressedKey.None, WildHudModel.Answer(said with { Sign = LeanSign.None }));
            for (var i = 0; i < 20; i++) model.Step(said, 1 / 60.0, WildHudModel.Answer(said));
            Assert.Equal(KeySays.Right, model.Key(sign).Says);
            Assert.All(WildHudModel.Signs.Where(other => other != sign), other => Assert.Equal(KeySays.Nothing, model.Key(other).Says));
        }
    }

    private static WildHudModel Shows(params WildSight[] sights)
    {
        var model = new WildHudModel();
        foreach (var sight in sights)
            for (var i = 0; i < 40; i++) model.Step(WildHudMessage.Of(sight), 1 / 60.0);
        return model;
    }

    [Fact]
    public void ItComesAndGoesSoftlyAndKeepsTheHorseWhileItGoes()
    {
        var model = new WildHudModel();
        var before = 0.0;
        for (var i = 0; i < 30; i++)
        {
            model.Step(WildHudMessage.Of(Sight(0.4)), 1 / 60.0);
            Assert.InRange(model.Alpha - before, 0, 0.1);
            before = model.Alpha;
        }
        Assert.Equal((1, 1, 0), (model.Alpha, model.TrustRow, model.BuckAlpha));
        for (var i = 0; i < 60; i++)
        {
            model.Step(WildHudMessage.Nothing, 1 / 60.0);
            Assert.InRange(before - model.Alpha, 0, 0.1);
            Assert.Equal("grey", model.Now.Coat);
            before = model.Alpha;
        }
        Assert.False(model.Showing);
    }

    [Fact]
    public void AnotherHorseNeverMovesTheBarsOfTheLastOne()
    {
        var model = Shows(Sight(0.4));
        var other = WildHudMessage.Of(Sight(gifts: Plain, coat: "bay"));
        var gone = false;
        for (var i = 0; i < 60; i++)
        {
            model.Step(other, 1 / 60.0);
            Assert.Equal(gone ? "bay" : "grey", model.Now.Coat);
            gone |= model.Alpha <= 0;
        }
        Assert.Equal((true, 1, 0), (gone, model.Alpha, model.TrustRow));
    }

    [Fact]
    public void AnArrowIsBrightWithinAFewFramesAndTheNextOneAtOnce()
    {
        var model = Shows(Sight(1, true));
        Assert.Equal(1, model.BuckAlpha);
        for (var i = 0; i < 4; i++) model.Step(WildHudMessage.Of(Sight(1, true, Vector2.UnitX)), 1 / 60.0);
        Assert.Equal((LeanSign.Right, 1), (model.Sign, model.Lit));
        model.Step(WildHudMessage.Of(Sight(1, true, -Vector2.UnitY)), 1 / 60.0);
        Assert.Equal(LeanSign.Back, model.Sign);
        Assert.InRange(model.Lit, 0.2, 0.5);
        // It fades where it is when the throw is over.
        for (var i = 0; i < 3; i++) model.Step(WildHudMessage.Of(Sight(1, true)), 1 / 60.0);
        Assert.Equal(LeanSign.Back, model.Sign);
        for (var i = 0; i < 30; i++) model.Step(WildHudMessage.Of(Sight(0.5)), 1 / 60.0);
        Assert.Equal((false, 0, true), (model.Bucking, model.Lit, model.Showing));
    }

    // --------------------------------------------------------------------------------------- what the keys say back to the player

    private static readonly WildSight Asks = Sight(1, true, Vector2.UnitX, 0.8, 0.3), Rests = Sight(1, true, null, 0.8, 0.3);
    /// <summary>One press is a lean on it.</summary>
    private static readonly string Stabs = Mounts.All.Where(m => m.Wild?.Throws is { Presses: true }).Select(m => m.Coats[0].Key).First();

    private static WildHudModel Then(WildHudModel model, WildSight sight, PressedKey pressed, double seconds = 0.2)
    {
        for (var i = 0; i < (int)Math.Round(seconds * 60); i++) model.Step(WildHudMessage.Of(sight), 1 / 60.0, pressed);
        return model;
    }

    /// <summary>Owner, 25 December: "I pressed the quicktime keys but they didnt register", "oh they registered, there is just no visual feedback". Whichever of the four they press goes down within two frames, with no word of
    /// the server in between, stays down as long as they hold it, and comes up again.</summary>
    [Fact]
    public void EachKeyGoesDownAsItIsPressed()
    {
        foreach (var sign in WildHudModel.Signs)
            foreach (var sight in new[] { Rests, Asks })
            {
                var model = Shows(sight);
                var pressed = PressedKeys.Of(WildHudPainter.ActionOf(sign));
                Then(model, sight, pressed, 2 / 60.0);
                Assert.Equal(1, model.Key(sign).Down);
                Assert.All(WildHudModel.Signs.Where(s => s != sign), s => Assert.Equal(0, model.Key(s).Down));
                foreach (var named in new Func<RideAction, string?>[] { Usual, _ => null })
                {
                    // It is smaller, and what isn't asked for can be told from those that aren't pressed.
                    var (up, down) = (Arrows(Shows(sight), named), Arrows(model, named));
                    Drawn Of(List<Drawn> all) => all.Single(d => d.Words == (named(WildHudPainter.ActionOf(sign)) ?? WildHudPainter.ArrowOf(sign)));
                    Assert.True((Of(down).Size, Of(down).At.Height).CompareTo((Of(up).Size, Of(up).At.Height)) < 0, $"{sign}: {Of(down)}, was {Of(up)}");
                    Assert.True(Of(down).Alpha > 0.7, $"{sign}: {Of(down)}");
                }
                Then(model, sight, pressed, 3);
                Assert.Equal(1, model.Key(sign).Down);
                Then(model, sight, PressedKey.None, 0.1);
                Assert.Equal(0, model.Key(sign).Down);
            }
    }

    /// <summary>The one that is asked for turns green with a ring as they press it, and stays so while it is held: that is what counts. Let go too early it is asked for again.</summary>
    [Fact]
    public void TheRightKeyIsGreenAsLongAsItIsHeld()
    {
        var model = Then(Shows(Asks), Asks, PressedKey.Right, 1 / 60.0);
        var key = model.Key(LeanSign.Right);
        Assert.Equal((KeySays.Right, 1.0, 1.0), (key.Says, key.Tint, key.Pop));
        Then(model, Asks, PressedKey.Right, 1);
        Assert.Equal((1.0, 0.0, 1.0), (key.Tint, key.Pop, model.Lit));
        Then(model, Asks, PressedKey.None, KeyPress.Fades + 0.02);
        Assert.Equal((0.0, 1.0), (key.Tint, model.Lit));
        // Again, with a ring of its own; and together with another key, for that counts too.
        Then(model, Asks, PressedKey.Right | PressedKey.Forward, 1 / 60.0);
        Assert.Equal((KeySays.Right, 1.0, 0.0), (key.Says, key.Pop, model.Key(LeanSign.Forward).Tint));
    }

    /// <summary>Another one is red, shakes and is crossed out, for a moment at least. Without a sign no key is wrong.</summary>
    [Fact]
    public void AWrongKeyIsRedAndCrossedOut()
    {
        var model = Then(Shows(Asks), Asks, PressedKey.Left, 1 / 60.0);
        var (wrong, right) = (model.Key(LeanSign.Left), model.Key(LeanSign.Right));
        Assert.Equal((KeySays.Wrong, 1.0, 1.0, KeySays.Nothing), (wrong.Says, wrong.Tint, wrong.Shake, right.Says));
        var most = 0f;
        for (var i = 0; i < 6; i++) most = Math.Max(most, Math.Abs(Then(model, Asks, PressedKey.None, 1 / 60.0).Key(LeanSign.Left).Aside));
        Assert.InRange(most, 1.5f, 4.5f);
        Assert.Equal(1, wrong.Tint);
        Then(model, Asks, PressedKey.None, 0.6);
        Assert.Equal((0.0, 0f), (wrong.Tint, wrong.Aside));
        Then(model, Rests, PressedKey.None, 0.5);
        foreach (var pressed in new[] { PressedKey.Left, PressedKey.Back, PressedKey.Right }) Then(model, Rests, pressed);
        Assert.All(WildHudModel.Signs, s => Assert.Equal(0, model.Key(s).Tint));
    }

    /// <summary>The scorpion's stabs: one press is a lean, so its key stays green after they let go, and the last one in time counts. Nothing says "Hold" there.</summary>
    [Fact]
    public void WhereOnePressIsALeanItStaysGreen()
    {
        var (asks, rests) = (Asks with { Coat = Stabs }, Rests with { Coat = Stabs });
        var model = Then(Shows(asks), asks, PressedKey.Left, 0.05);
        Assert.True(model.Taps);
        Assert.Equal(KeySays.Wrong, model.Key(LeanSign.Left).Says);
        Then(model, asks, PressedKey.Right, 0.05);
        Then(model, asks, PressedKey.None, 0.6);
        Assert.Equal((KeySays.Right, 1.0, 0.0), (model.Key(LeanSign.Right).Says, model.Key(LeanSign.Right).Tint, model.Key(LeanSign.Left).Tint));
        // Ahead and back are no lean there.
        Then(model, asks, PressedKey.Forward);
        Assert.Equal((KeySays.Right, 1.0, 0.0), (model.Key(LeanSign.Right).Says, model.Key(LeanSign.Right).Tint, model.Key(LeanSign.Forward).Tint));
        Assert.DoesNotContain(Arrows(model, Usual), d => d.Words == Texts.Get("en", "wild/hold"));
        // The next stab asks anew.
        Then(model, rests, PressedKey.None, 0.5);
        Then(model, asks, PressedKey.None, 0.3);
        Assert.Equal(0, model.Key(LeanSign.Right).Tint);
    }

    [Fact]
    public void WhenTwoSignsComeInOneFrameTheOldAnswerIsForTheOldArrow()
    {
        var first = Asks with { Number = 1 };
        var next = first with { Sign = -Vector2.UnitX, Number = 2, Decided = 1, Well = true };
        var model = Then(Shows(first), next, PressedKey.None, 1 / 60.0);
        Assert.Equal(LeanSign.Left, model.Sign);
        Assert.Equal(0, model.Key(LeanSign.Left).Pop);
        Assert.Equal(1, model.Key(LeanSign.Right).Pop);
        Assert.Equal(1, model.Held.Pop);
    }

    /// <summary>One sign goes straight over into the next: whoever still holds the last key, which was right until then, is given the time to change over before it is a wrong one. Pressed anew it is one at once.</summary>
    [Fact]
    public void TheKeyOfTheSignBeforeIsNoWrongOneAtOnce()
    {
        var first = Asks with { Number = 1 };
        var next = first with { Sign = -Vector2.UnitX, Decided = 1, Well = true };
        var right = Then(Shows(first), first, PressedKey.Right, 0.4);
        Then(right, next, PressedKey.Right, WildHudModel.ChangesIn - 0.05);
        Assert.Equal(KeySays.Right, right.Key(LeanSign.Right).Says);
        Then(right, next, PressedKey.Right, 0.1);
        Assert.Equal((KeySays.Wrong, 1.0), (right.Key(LeanSign.Right).Says, right.Key(LeanSign.Right).Tint));

        var anew = Then(Then(Shows(first), first, PressedKey.Right, 0.4), next, PressedKey.Right, 0.1);
        Then(anew, next, PressedKey.None, 1 / 60.0);
        Then(anew, next, PressedKey.Right, 1 / 60.0);
        Assert.Equal(KeySays.Wrong, anew.Key(LeanSign.Right).Says);
    }

    /// <summary>For a slow line the next sign is there before the last throw is decided. What came of that one is said on its own key, and the next answer on the next key.</summary>
    [Fact]
    public void WhatCameOfTheSignBeforeIsSaidOnItsOwnKey()
    {
        var first = Asks with { Number = 1 };
        var next = first with { Sign = -Vector2.UnitX };
        var model = Then(Then(Shows(first), first, PressedKey.Right, 0.6), next, PressedKey.Right, 0.1);
        Then(model, next with { Decided = 1, Well = true }, PressedKey.Right, 1 / 60.0);
        Assert.Equal((1.0, 0.0), (model.Key(LeanSign.Right).Pop, model.Key(LeanSign.Left).Pop));
        Then(model, next with { Decided = 1, Well = true }, PressedKey.Left, 0.6);
        Assert.Equal(0, model.Key(LeanSign.Left).Pop);
        Then(model, next with { Sign = null, Decided = 2, Well = true }, PressedKey.Left, 1 / 60.0);
        Assert.Equal((0.0, 1.0), (model.Key(LeanSign.Right).Pop, model.Key(LeanSign.Left).Pop));
    }

    [Fact]
    public void AStabAsksForItsOwnPressEvenIfTheFrameBetweenIsMissing()
    {
        var first = Asks with { Coat = Stabs, Number = 1 };
        var model = Then(Shows(first), first, PressedKey.Right, 0.1);
        var next = first with { Number = 2, Decided = 1, Well = true };
        Then(model, next, PressedKey.None, 1 / 60.0);
        Assert.Equal(0, model.Key(LeanSign.Right).Tint);
        Assert.Equal(1, model.Held.Pop);
        Then(model, next, PressedKey.None, 0.8);
        Assert.Equal(0, model.Key(LeanSign.Right).Tint);
        Then(model, next, PressedKey.Right, 1 / 60.0);
        Assert.Equal(1, model.Key(LeanSign.Right).Pop);
    }

    /// <summary>What the server made of a throw: the key and the grip light up green, or the grip red. Once for each, and not for what was before they looked.</summary>
    [Fact]
    public void WhatCameOfAThrowIsSeenOnce()
    {
        var model = Shows(Asks with { Decided = 255 });
        Assert.Equal(KeySays.Nothing, model.Held.Says);
        Then(model, Asks with { Decided = 255 }, PressedKey.Right, 0.6);
        var stood = Rests with { Decided = 0, Well = true };
        Then(model, stood, PressedKey.None, 1 / 60.0);
        Assert.Equal((KeySays.Right, 1.0, KeySays.Right, 1.0, 1.0), (model.Held.Says, model.Held.Pop, model.Key(LeanSign.Right).Says, model.Key(LeanSign.Right).Pop, model.Lit));
        Then(model, stood, PressedKey.None, 1);
        Assert.Equal((0.0, 0.0, 0.0), (model.Held.Tint, model.Key(LeanSign.Right).Tint, model.Lit));
        Then(model, stood with { Decided = 1, Well = false, Grip = 0.5 }, PressedKey.None, 1 / 60.0);
        Assert.Equal((KeySays.Wrong, 1.0, 0.0), (model.Held.Says, model.Held.Shake, model.Key(LeanSign.Right).Tint));
        Then(model, stood with { Decided = 1, Well = false, Grip = 0.5 }, PressedKey.None, 1);
        Assert.Equal((0.0, 0f), (model.Held.Tint, model.Held.Aside));
    }

    /// <summary>A tap that is shorter than a frame is drawn all the same, and only what is down stays down.</summary>
    [Fact]
    public void ATapBetweenTwoFramesIsNotLost()
    {
        var keys = new PressedKeys();
        Assert.Equal(PressedKey.None, keys.Take());
        keys.Step(PressedKeys.Of(new(-0.7f, 0.7f), false, true, false));
        keys.Step(PressedKeys.Of(new(0.2f, 0.7f), false, false, true));
        Assert.Equal(PressedKey.Left | PressedKey.Forward | PressedKey.Jump | PressedKey.Interact, keys.Take());
        Assert.Equal(PressedKey.Forward | PressedKey.Interact, keys.Take());
        keys.Step(PressedKey.None);
        Assert.Equal(PressedKey.None, keys.Take());
        // The stick has to go as far as the server wants it to.
        Assert.Equal(StabKeys.Pressed, PressedKeys.Pushed);
        Assert.True(PressedKeys.Pushed / WildNumbers.LeanEnough > WildNumbers.StoodFrom);
    }

    private static Dictionary<string, WildHudModel> States()
    {
        WildSight stood = Rests with { Decided = 1, Well = true }, lost = Rests with { Decided = 1, Grip = 0.45 };
        return new()
        {
            ["asked"] = Shows(Asks),
            ["another key, nothing asked"] = Then(Shows(Rests), Rests, PressedKey.Forward),
            ["pressed right, first moment"] = Then(Shows(Asks), Asks, PressedKey.Right, 0.1),
            ["pressed right and held"] = Then(Shows(Asks), Asks, PressedKey.Right, 0.6),
            ["let go too early"] = Then(Then(Shows(Asks), Asks, PressedKey.Right, 0.4), Asks, PressedKey.None, 0.3),
            ["pressed wrong"] = Then(Shows(Asks), Asks, PressedKey.Left, 0.12),
            ["stood"] = Then(Then(Shows(Asks), Asks, PressedKey.Right, 0.5), stood, PressedKey.None, 0.1),
            ["grip lost"] = Then(Shows(Asks), lost, PressedKey.None, 0.12),
            ["one press is enough (scorpion)"] = Then(Then(Shows(Asks with { Coat = Stabs }), Asks with { Coat = Stabs }, PressedKey.Right, 0.1), Asks with { Coat = Stabs }, PressedKey.None, 0.4),
        };
    }

    /// <summary>Nothing of all that leaves the panel, and the word that says to hold the key stands free between the keys, in every language.</summary>
    [Fact]
    public void EveryAnswerHasRoomOnThePanel()
    {
        Func<RideAction, string?>[] boards = [Usual, _ => null, a => a switch { RideAction.Left => "NumpadMultiply", RideAction.Right => "NumpadSubtract", RideAction.Forward => "PageUp", _ => "PageDown" }];
        foreach (var named in boards)
        {
            foreach (var (name, model) in States())
                Assert.All(Arrows(model, named), d => Assert.True(d.At is { X: >= -0.01f, Y: >= -0.01f, Right: <= WildHudPainter.BuckWidth + 0.01f, Bottom: <= WildHudPainter.BuckHeight + 0.01f }, $"{name}: {d}"));
            foreach (var sign in WildHudModel.Signs)
            {
                var sight = Asks with { Sign = sign switch { LeanSign.Left => -Vector2.UnitX, LeanSign.Right => Vector2.UnitX, LeanSign.Forward => Vector2.UnitY, _ => -Vector2.UnitY } };
                // The ring of the one that grows farthest.
                Inside(Arrows(Then(Shows(sight), sight, PressedKeys.Of(WildHudPainter.ActionOf(sign)), 0.2), named), WildHudPainter.BuckWidth, WildHudPainter.BuckHeight);
                foreach (var language in new[] { "en", "de", "fr" })
                {
                    var all = Arrows(Shows(sight), named, language);
                    var word = all.FirstOrDefault(d => d.Words == Texts.Get(language, "wild/hold"));
                    // Only the longest names leave no room for it.
                    Assert.True(word is not null || named == boards[2], $"{language} {sign}");
                    if (word is null) continue;
                    Assert.InRange(word.Size, 12, 16);
                    var keys = named(RideAction.Left) is null ? all.Where(d => d.Kind == "picture" && d.Words.Contains("lean-")) : all.Where((d, i) => i + 2 < all.Count && all[i + 2].Kind == "words" && d.Kind == "fill" && all[i + 2] != word);
                    Assert.All(keys, k => Assert.True(k.At.Right < word.At.X || k.At.X > word.At.Right || k.At.Bottom < word.At.Y + 1 || k.At.Y > word.At.Bottom - 1, $"{language} {sign}: {word} on {k}"));
                }
            }
        }
    }

    // ------------------------------------------------------------------------------------------------------- the pictures

    private static readonly Dictionary<string, Dictionary<string, float>> Widths =
        Environment.GetEnvironmentVariable("WARHORSE_LETTERS") is { Length: > 0 } file
            ? JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, float>>>(File.ReadAllText(file))! : [];

    internal sealed record Drawn(string Kind, Box At, double Alpha, uint Color, string Words = "", float Size = 0, bool Bold = false, float Round = 0);

    internal sealed class Pen : IWildPen
    {
        internal readonly List<Drawn> All = [];
        public double Alpha { get; set; } = 1;
        private static uint Of(Color c) => (uint)(c.R << 24 | c.G << 16 | c.B << 8 | c.A);

        public void Torn(Box at) => All.Add(new("torn", at, Alpha, 0x26241fe6));
        public void Fill(Box at, Color color, float round = 0) => All.Add(new("fill", at, Alpha, Of(color), Round: round));
        public void Picture(string path, Box at, Color? tint = null) => All.Add(new("picture", at, Alpha, Of(tint ?? Color.White), path));
        public void Say(string words, float x, float y, float size, bool bold, Color ink) =>
            All.Add(new("words", new(x, y, WidthOf(words, size, bold), size * 1.2f), Alpha, Of(ink), words, size, bold));

        public float WidthOf(string words, float size, bool bold) => Widths.TryGetValue(bold ? "bold" : "regular", out var letters)
            ? words.Sum(c => letters.TryGetValue(c.ToString(), out var w) ? w : 0.5f) * size : words.Length * size * 0.5f;
    }

    private static List<Drawn> Bars(WildHudModel model, string language = "en")
    {
        var pen = new Pen();
        new WildHudPainter(k => Texts.Get(language, k)).Horse(pen, model);
        return pen.All;
    }

    private static List<Drawn> Arrows(WildHudModel model, Func<RideAction, string?>? named = null, string language = "en")
    {
        var pen = new Pen();
        new WildHudPainter(k => Texts.Get(language, k)).Bucking(pen, model, named ?? (_ => null));
        return pen.All;
    }

    private static string? Usual(RideAction action) => KeyLearner.Usual(action) is { } code ? new KeyChord(code, KeyMods.None).ToString() : null;

    private static void Inside(List<Drawn> all, float width, float height) => Assert.All(all, d =>
    {
        Assert.InRange(d.At.X, -0.01f, width + 0.01f);
        Assert.InRange(d.At.Y, -0.01f, height + 0.01f);
        Assert.InRange(d.At.Right, -0.01f, width + 0.01f);
        Assert.InRange(d.At.Bottom, -0.01f, height + 0.01f);
    });

    [Fact]
    public void SixBarsAreAsLongAsTheGiftsAndTrustHasItsOwn()
    {
        var model = Shows(Sight(0.45));
        var all = Bars(model);
        Inside(all, WildHudPainter.Width, WildHudPainter.Height);
        // The first strip of each bar is as long as the bar is full.
        var grooves = all.Where(d => d.Kind == "fill" && d.Color == 0x14130fcc).ToArray();
        Assert.Equal(7, grooves.Length);
        double[] wanted = [Good.Speed, Good.Stamina, Good.Jump, Good.Turning, Good.Health, Good.Strength, 0.45];
        for (var i = 0; i < grooves.Length; i++)
            Assert.Equal(wanted[i], all[all.IndexOf(grooves[i]) + 1].At.Width / grooves[i].At.Width, 0.01);
        Assert.Contains(all, d => d.Words == "Wild horse");
        Assert.Contains(all, d => d.Words == Texts.Get("en", StablePainter.RarityKeys[(int)Good.Rarity]));
        // Without trust the strip ends under the gifts.
        var plain = Bars(Shows(Sight()));
        Assert.Equal(6, plain.Count(d => d.Color == 0x14130fcc));
        Assert.Equal(WildHudPainter.TrustHeight, all[0].At.Height - plain[0].At.Height, 0.01);
        Inside(plain, WildHudPainter.Width, WildHudPainter.Height - WildHudPainter.TrustHeight);
    }

    /// <summary>All of it is a row higher then, and nothing that a horse's panel shows stands anywhere else.</summary>
    [Fact]
    public void OneWithWingsHasABarForThem()
    {
        List<Drawn> Of(double flight, double trust) => Bars(Shows(Sight(trust, gifts: Good with { Flight = flight }, coat: flight > 0 ? "pegasus" : "grey")));
        List<Drawn> with = Of(0.7, 0.45), without = Of(0, 0.45);
        var row = WildHudPainter.WingsRow(WildHudMessage.Of(Sight(gifts: Good with { Flight = 0.7 })));
        Assert.Equal((28f, 0f), (row, WildHudPainter.WingsRow(WildHudMessage.Of(Sight()))));
        Inside(with, WildHudPainter.Width, WildHudPainter.Height + row);
        Inside(Of(0.7, 0), WildHudPainter.Width, WildHudPainter.Height + row - WildHudPainter.TrustHeight);
        Drawn[] Grooves(List<Drawn> all) => [.. all.Where(d => d.Kind == "fill" && d.Color == 0x14130fcc)];
        var (bars, usual) = (Grooves(with), Grooves(without));
        Assert.Equal((8, 7), (bars.Length, usual.Length));
        Assert.Equal(usual[..6].Select(b => b.At), bars[..6].Select(b => b.At));
        Assert.Equal(0.7, with[with.IndexOf(bars[6]) + 1].At.Width / bars[6].At.Width, 0.01);
        Assert.Equal(usual[6].At.Y + row, bars[7].At.Y, 0.01);
        Assert.Single(with, d => d.Words == StablePainter.IconOf(HorseGift.Flight, small: true));
        Assert.DoesNotContain(without, d => d.Words.Contains("flight", StringComparison.Ordinal));
        // The poorest there is still has wings, and its bar.
        Assert.Equal(8, Grooves(Of(0.01, 0.45)).Length);
    }

    [Fact]
    public void NameAndRarityFitInEveryLanguage()
    {
        HorseGifts[] each = [new(.4, .4, .4, .4, .4, .4), new(.55, .55, .55, .55, .55, .55), new(.65, .65, .65, .65, .65, .65), new(.72, .72, .72, .72, .72, .72), new(.9, .9, .9, .9, .9, .9)];
        foreach (var language in new[] { "en", "fr", "de" })
            foreach (var gifts in each)
            {
                var words = Bars(Shows(Sight(gifts: gifts)), language).Where(d => d.Kind == "words").ToArray();
                Assert.Equal(2, words.Length);
                Assert.True(words[0].At.Right < words[1].At.X, language);
                Assert.True(words[1].At.Right <= WildHudPainter.Width - 20, $"{language}: {words[1].Words} ends at {words[1].At.Right}");
            }
    }

    [Theory]
    [InlineData(-1, 0, "icons/wild/lean-left.png")]
    [InlineData(1, 0, "icons/wild/lean-right.png")]
    [InlineData(0, 1, "icons/wild/lean-forward.png")]
    [InlineData(0, -1, "icons/wild/lean-back.png")]
    public void TheLitArrowIsTheLargestAndTheBrightest(int x, int y, string arrow)
    {
        var all = Arrows(Shows(Sight(1, true, new Vector2(x, y), 0.7, 0.4)));
        Inside(all, WildHudPainter.BuckWidth, WildHudPainter.BuckHeight);
        var arrows = all.Where(d => d.Words.Contains("lean-")).ToArray();
        Assert.Equal(4, arrows.Length);
        var lit = arrows.MaxBy(d => d.At.Width)!;
        Assert.Equal((arrow, 1.0), (lit.Words, lit.Alpha));
        Assert.All(arrows.Where(d => d != lit), d => Assert.InRange(d.Alpha, 0.2, 0.5));
        Assert.All(arrows.Where(d => d != lit), d => Assert.False(d.At.X < lit.At.Right - 6 && lit.At.X + 6 < d.At.Right && d.At.Y < lit.At.Bottom - 6 && lit.At.Y + 6 < d.At.Bottom, "two arrows on one another"));
    }

    [Theory]
    [InlineData(-1, 0, "A")]
    [InlineData(1, 0, "D")]
    [InlineData(0, 1, "W")]
    [InlineData(0, -1, "S")]
    public void OnAKeyboardThePlayersOwnKeyLightsUp(int x, int y, string key)
    {
        var model = Shows(Sight(1, true, new Vector2(x, y), 0.7, 0.4));
        var all = Arrows(model, Usual);
        Inside(all, WildHudPainter.BuckWidth, WildHudPainter.BuckHeight);
        Assert.DoesNotContain(all, d => d.Words.Contains("lean-"));
        var keys = all.Where(d => d.Kind == "words" && d.Words != Texts.Get("en", "wild/hold")).ToArray();
        Assert.Equal(["A", "D", "S", "W"], keys.Select(d => d.Words).Order());
        var lit = keys.MaxBy(d => d.Size)!;
        Assert.Equal((key, 1.0), (lit.Words, lit.Alpha));
        Assert.All(keys.Where(d => d != lit), d => Assert.InRange(d.Alpha, 0.2, 0.5));

        // Long names stay on their keys, and no key lies on another.
        var odd = Arrows(model, a => a switch { RideAction.Left => "NumpadMultiply", RideAction.Right => "NumpadSubtract", RideAction.Forward => "PageUp", _ => "PageDown" });
        Inside(odd, WildHudPainter.BuckWidth, WildHudPainter.BuckHeight);
        var caps = odd.Select((d, i) => (d, i)).Where(p => p.d.Kind == "words" && p.d.Words != Texts.Get("en", "wild/hold")).Select(p => (Name: p.d, Cap: odd[p.i - 2])).ToArray();
        Assert.Equal(4, caps.Length);
        Assert.All(caps, c => Assert.True(c.Name.At.X >= c.Cap.At.X && c.Name.At.Right <= c.Cap.At.Right, $"{c}"));
        foreach (var a in caps)
            Assert.DoesNotContain(caps, b => a != b && a.Cap.At.X < b.Cap.At.Right - 6 && b.Cap.At.X < a.Cap.At.Right - 6 && a.Cap.At.Y < b.Cap.At.Bottom - 6 && b.Cap.At.Y < a.Cap.At.Bottom - 6);
    }

    [Fact]
    public void EveryPictureIsInTheMod()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "WarHorse.csproj"))) root = Path.GetDirectoryName(root)!;
        var drawn = Bars(Shows(Sight(0.4))).Concat(Arrows(Shows(Sight(1, true)))).Where(d => d.Kind == "picture").Select(d => d.Words).ToHashSet();
        Assert.Equal(13, drawn.Count);
        Assert.All(drawn, path =>
        {
            Assert.True(File.Exists(Path.Combine(root, path)), path);
            Assert.True(File.Exists(Path.Combine(root, path.EndsWith("-small.png") ? path : path[..^4] + "-small.png")), path);
        });
    }

    /// <summary>The line that says a dragon is down: it fits in every language, and its bar runs out with the seconds.</summary>
    [Fact]
    public void TheLineOfADragonThatIsDownFits()
    {
        foreach (var language in new[] { "en", "de", "fr" })
            foreach (var dies in new[] { true, false })
            {
                var all = Down(language, 27, dies);
                Inside(all, HuntDownPainter.Width, HuntDownPainter.Height);
                var words = all.Where(d => d.Kind == "words").ToArray();
                Assert.Equal(3, words.Length);
                Assert.True(words[0].At.Right < words[1].At.X, language);
                Assert.Equal("27 s", words[1].Words);
                Assert.DoesNotContain(words, w => w.Words.StartsWith("dragon-hunt/", StringComparison.Ordinal));
            }
        // With one line it is as tall as it always was.
        Assert.Equal(HuntDownPainter.Short, Down("en", 27, true).Single(d => d.Kind == "torn").At.Height);
        var model = HuntDownPanel.SampleModel();
        var said = model.Now;
        for (var i = 0; i < 10; i++) model.Step(said, false, 0.1);
        Assert.Equal(26, model.Left, 6);
        model.Step(default, true, 0.2);
        Assert.InRange(model.Alpha, 0.1, 0.9);
        model.Step(default, false, 0.2);
        Assert.Equal(0, model.Alpha);
    }

    /// <summary>Whoever has a dragon already reads another line, and a second one where dragons can be killed. Neither gets so small that nobody can read it at 1280x720.</summary>
    [Theory, InlineData("en"), InlineData("de"), InlineData("fr")]
    public void WhoeverHasADragonReadsWhatTheyCanDoWithThisOne(string language)
    {
        foreach (var dies in new[] { true, false })
        {
            var all = Down(language, 27, dies, full: true);
            Inside(all, HuntDownPainter.Width, HuntDownPainter.Height);
            var words = all.Where(d => d.Kind == "words").ToArray();
            string[] says = dies ? ["dragon-hunt/down-full", "dragon-hunt/down-finish"] : ["dragon-hunt/down-full"];
            Assert.Equal(says.Select(k => Texts.Get(language, k)), words[2..].Select(w => w.Words));
            // 16 here are 10.7 there. The letters of the game are narrower than the ones this pen counts with.
            Assert.All(words, w => Assert.InRange(w.Size, 16, 28));
            // One below the other, and the bar below both.
            Drawn[] rows = [.. words[2..], all.First(d => d.Kind == "fill")];
            foreach (var (above, below) in rows.Zip(rows.Skip(1))) Assert.True(above.At.Bottom <= below.At.Y + 0.01f, $"{language}: {above.Words} runs into what is below it");
            Assert.Equal(dies ? HuntDownPainter.Height : HuntDownPainter.Short, all.Single(d => d.Kind == "torn").At.Height);
        }
        // The last time another title says so, and it is as easy to read.
        foreach (var full in new[] { false, true })
        {
            var all = Down(language, 58, true, full, last: true);
            Inside(all, HuntDownPainter.Width, HuntDownPainter.Height);
            var (title, clock) = (all.First(d => d.Kind == "words"), all.Where(d => d.Kind == "words").Skip(1).First());
            Assert.Equal((Texts.Get(language, "dragon-hunt/down-last"), "58 s"), (title.Words, clock.Words));
            Assert.True(title.At.Right < clock.At.X && title.Size >= 22, $"{language}: {title}");
        }
        // None of it is about climbing on for them, and nobody else reads it.
        Assert.Equal(["dragon-hunt/down-both"], HuntDownPainter.Says(new(27, 30, true)));
        Assert.Equal(["dragon-hunt/down-climb"], HuntDownPainter.Says(new(27, 30, false)));
        Assert.NotEqual("dragon-hunt/have-one", Texts.Get(language, "dragon-hunt/have-one"));
    }

    private static List<Drawn> Down(string language, double left, bool dies, bool full = false, bool last = false)
    {
        var pen = new Pen();
        new HuntDownPainter(k => Texts.Get(language, k)).Draw(pen, HuntDownPanel.SampleModel(left, dies, full, last));
        return pen.All;
    }

    [Fact]
    public void WritesThePicturesWhenAsked()
    {
        if (Environment.GetEnvironmentVariable("WARHORSE_PAGES") is not { Length: > 0 } file) return;
        var pages = new Dictionary<string, List<Drawn>>
        {
            ["bars, rare"] = Bars(Shows(Sight(gifts: new(.78, .55, .66, .6, .6, .73)))),
            ["bars, trust"] = Bars(Shows(Sight(0.45, gifts: new(.78, .55, .66, .6, .6, .73)))),
            ["bars, German"] = Bars(Shows(Sight(0.8, gifts: new(.6, .52, .56, .48, .61, .57), coat: "black")), "de"),
            ["bars, French"] = Bars(Shows(Sight(0.2, gifts: new(.9, .82, .75, .7, .88, .79), coat: "cream")), "fr"),
            ["bars, wings"] = Bars(Shows(Sight(0.45, gifts: new(.78, .55, .66, .6, .6, .73, .7), coat: "pegasus"))),
            ["arrows, right"] = Arrows(Shows(Sight(1, true, Vector2.UnitX, 0.8, 0.3))),
            ["arrows, back"] = Arrows(Shows(Sight(1, true, -Vector2.UnitY, 0.3, 0.6))),
            ["down, en"] = Down("en", 27, true),
            ["down, de"] = Down("de", 6, true),
            ["down, fr"] = Down("fr", 40, true),
            ["down, one at home, en"] = Down("en", 27, true, full: true),
            ["down, one at home, de"] = Down("de", 27, true, full: true),
            ["down, one at home, fr"] = Down("fr", 27, true, full: true),
            ["down, last, en"] = Down("en", 58, true, last: true),
            ["down, last, de"] = Down("de", 58, true, last: true),
            ["down, last, fr"] = Down("fr", 58, true, last: true),
            ["keys, right"] = Arrows(Shows(Sight(1, true, Vector2.UnitX, 0.8, 0.3)), Usual),
            ["keys, back"] = Arrows(Shows(Sight(1, true, -Vector2.UnitY, 0.3, 0.6)), Usual),
            ["arrows, none"] = Arrows(Shows(Sight(1, true, null, 1, 0))),
        };
        foreach (var (name, model) in States())
        {
            pages[$"state, {name}"] = Arrows(model, Usual);
            pages[$"state on a controller, {name}"] = Arrows(model);
        }
        File.WriteAllText(file, JsonSerializer.Serialize(pages));
    }
}
