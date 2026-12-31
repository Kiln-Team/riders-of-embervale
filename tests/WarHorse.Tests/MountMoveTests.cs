// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Moves on keys of their own: what a press does in the saddle, and what it does not.</summary>
public sealed class MountMoveTests : IDisposable
{
    private const double Dt = 1 / 60.0;
    private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
    private static readonly EntityId Rider = new(16), Stranger = new(17), Body = new(2048), Foe = new(3000), Foe2 = new(3001), Foe3 = new(3002);

    private readonly IDisposable _lives = Fighter.Lives();
    private readonly Moments _moments = new();

    [Fact]
    public void DragonKeysFollowThePlayersDeviceAndRebinding()
    {
        var key = KeyChord.Parse("Ctrl+J");
        var pad = KeyChord.Parse("Pad:LB+A");
        Assert.Equal("Ctrl+J", MountMovePanel.Legend(key, pad, controller: false));
        Assert.Equal("LB+A", MountMovePanel.Legend(key, pad, controller: true));
        Assert.Equal("LB+A", MountMovePanel.Legend(KeyChord.None, pad, controller: false));
        Assert.Null(MountMovePanel.Legend(KeyChord.None, KeyChord.None, controller: true));
    }

    public void Dispose()
    {
        _moments.Dispose();
        _lives.Dispose();
    }

    private sealed class Outing
    {
        internal readonly FakeWorld World = new() { SeatBody = Body, CanDrive = true, KnowsFeet = true };
        internal readonly SaddleCoordinator Saddle;
        private ulong _step;
        private PlayerInputButtons _down;

        internal Outing(string coat = Fighter.Coat, HorseWind? wind = null)
        {
            World.Characters[Rider] = Owner;
            World.Places[Body] = new(0, 0, 0);
            World.SetHealth(Body, 500, 500);
            Saddle = new SaddleCoordinator(World, new SaddleCombatEngine(World), null!) { WindOf = _ => wind };
            Saddle.Offer(new HorseBody(Body, Owner, default, coat));
            Mounts_();
        }

        internal void Mounts_()
        {
            World.Press(Rider, Body);
            World.SeatAll();
            Go(0.5);
        }

        internal double Speed => World.Driven[^1].Speed;
        internal IEnumerable<string> Clips => World.Clips.Select(c => c.Name);

        /// <summary>So far ahead of the animal as it stands now, and so high.</summary>
        internal void Put(EntityId foe, double ahead, double up = 0, double aside = 0)
        {
            var at = World.Places[Body];
            World.Places[foe] = new(at.X + aside, at.Y + up, at.Z + ahead);
            World.Enemies.Add(foe);
        }

        internal void Key(int slot) => Saddle.AsksMove(Rider, slot);

        internal void Go(double seconds, float forward = 0, bool jump = false, bool sprint = false)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Dt); i++)
            {
                var down = (jump ? PlayerInputButtons.Jump : 0) | (sprint ? PlayerInputButtons.Sprint : 0);
                var (pressed, released) = (down & ~_down, _down & ~down);
                _down = down;
                _step++;
                World.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step,
                    new Vector2(0, forward), Vector3.UnitZ, down, pressed, released);
                World.Obey(Body, Dt);
                Saddle.Tick(new SaddleTick(_step, Dt));
                World.StepMoves();
            }
        }
    }

    // ------------------------------------------------------------------------------------------------------------ a press

    [Fact]
    public void AKeyDoesItsMoveAndHitsWhenTheFileSays()
    {
        var claws = Fighter.Move("claws");
        var game = new Outing();
        game.Put(Foe, 2);
        game.Key(1);
        game.Go(0.35);
        Assert.Equal(["swipe"], game.Clips);
        Assert.Empty(game.World.Strikes);
        game.Go(0.1);
        Assert.Equal((Foe, Balance.Damage(claws.Blow, 12, 1), Rider, HitReaction.Medium, (byte)30), Assert.Single(game.World.Strikes));
        Assert.Equal((HorseBlow.Move, Foe, 0f), Assert.Single(_moments.Blows));
        Assert.Equal((Rider, 1, 2.0), Assert.Single(game.World.Waits));
        game.Go(3);
        Assert.Single(game.World.Strikes);
        Assert.True(game.World.Clips[0].Clip.Disposed);
    }

    [Fact]
    public void OnePressIsOneMoveAndThenItWaits()
    {
        var game = new Outing();
        game.Key(1);
        game.Go(3);
        Assert.Single(game.Clips);
        game.Key(1);
        game.Go(1.2);
        Assert.Equal(2, game.Clips.Count());
        // Over, but its two seconds are not.
        game.Key(1);
        game.Go(0.2);
        Assert.Equal(2, game.Clips.Count());
        game.Go(1);
        game.Key(1);
        game.Go(0.1);
        Assert.Equal(3, game.Clips.Count());
    }

    [Fact]
    public void PressedAllTheTimeItStillComesOnceAWait()
    {
        var game = new Outing();
        for (var i = 0; i < 600; i++)
        {
            game.Key(1);
            game.Go(Dt);
        }
        Assert.InRange(game.Clips.Count(), 5, 6);
    }

    [Fact]
    public void APressThatCannotCountIsNotKeptForLater()
    {
        var game = new Outing();
        game.Key(1);
        game.Go(0.2);
        game.Key(2);
        game.Go(4);
        Assert.Equal(["swipe"], game.Clips);
    }

    [Fact]
    public void SomebodyWhoDoesNotRideGetsNothing()
    {
        var game = new Outing();
        game.Saddle.AsksMove(Stranger, 1);
        game.Go(1);
        game.Saddle.Dismount(Rider);
        game.Go(0.2);
        game.Key(1);
        game.Go(1);
        game.Mounts_();
        Assert.Empty(game.Clips);
    }

    [Fact]
    public void OnAHorseTheKeysDoNothingAndItStillRears()
    {
        var game = new Outing("bay");
        for (var slot = 1; slot <= KeyMove.Slots; slot++)
        {
            game.Key(slot);
            game.Go(0.2);
        }
        Assert.Empty(game.Clips);
        game.World.Dodge = true;
        game.Go(0.2);
        Assert.Equal(["rear"], game.Clips);
        Assert.Empty(game.World.Waits);
    }

    [Fact]
    public void TheWaitIsStillThereAfterGettingOffAndOn()
    {
        var game = new Outing();
        game.Key(2);
        game.Go(2);
        game.Saddle.Dismount(Rider);
        game.Go(0.2);
        game.World.Waits.Clear();
        game.Mounts_();
        var (who, slot, left) = Assert.Single(game.World.Waits);
        Assert.Equal((Rider, 2), (who, slot));
        Assert.InRange(left, 6.5, 8);
        game.Key(2);
        game.Go(0.2);
        Assert.Single(game.Clips);
        game.Go(left);
        game.Key(2);
        game.Go(0.2);
        Assert.Equal(2, game.Clips.Count());
    }

    [Fact]
    public void WithoutBreathForItThereIsNoMove()
    {
        var wind = new HorseWind(Mounts.Find(Fighter.Key)!.Gaits);
        var game = new Outing(wind: wind);
        wind.Spend(0.7, WindRules.Of(game.World.Rules));
        game.Key(2);
        game.Go(0.1);
        Assert.Empty(game.Clips);
        var before = wind.Share;
        game.Key(1);
        game.Go(Dt);
        Assert.Equal(["swipe"], game.Clips);
        Assert.InRange(wind.Share, before - 0.1 - 0.001, before - 0.1 + 0.001);
    }

    // ------------------------------------------------------------------------------------------------- where and how it goes

    [Fact]
    public void AMoveReachesOnlyAsFarAndHighAsItSays()
    {
        var game = new Outing();
        game.Put(Foe, 2, up: 1.8);
        game.Put(Foe2, 2, up: 3);
        game.Put(Foe3, 2, aside: 2);
        game.Key(1);
        game.Go(1);
        Assert.Equal(Foe, Assert.Single(game.World.Strikes).Target);
    }

    [Fact]
    public void NotAtAGallopAndNoFasterWhileItLasts()
    {
        var game = new Outing();
        game.Go(5, forward: 1, sprint: true);
        game.Key(1);
        game.Go(0.2, forward: 1, sprint: true);
        Assert.Empty(game.Clips);

        game.Go(5);
        game.Go(1, forward: 0.3f);
        game.Key(1);
        game.Go(0.9, forward: 1, sprint: true);
        Assert.Equal(["swipe"], game.Clips);
        Assert.InRange(game.Speed, 0, 3.01);
        game.Go(3, forward: 1, sprint: true);
        Assert.InRange(game.Speed, 6, 20);
    }

    // ------------------------------------------------------------------------------------------------------ out of a gait

    private const string OverGaits = "\"speed\": 3, \"over\": {\"walk\": {\"clip\": \"swipe_walk\", \"hits_at\": 0.3, \"ahead\": 1.5}, \"run\": {\"clip\": \"swipe_run\", \"hits_at\": 0.5}}}";

    /// <summary>The same animal, whose claws strike out of a walk and out of a run too.</summary>
    private static string Runner(string moves) => Fighter.Text(moves).Replace("\"swipe\": 1,", "\"swipe\": 1, \"swipe_walk\": 0.8, \"swipe_run\": 0.9,", StringComparison.Ordinal);

    private static string OverMoves()
    {
        var at = Fighter.Moves.IndexOf("\"speed\": 3}", StringComparison.Ordinal);
        return Fighter.Moves[..at] + OverGaits + Fighter.Moves[(at + "\"speed\": 3}".Length)..];
    }

    private static uint StateOf(string clip) => PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", clip));

    /// <summary>Told to play a clip, a body stands still for all of it. Out of a gait it shows the gait's own steps with the blow on top, and nothing holds it.</summary>
    [Theory]
    [InlineData(1, true, "swipe_run", 0.5, 0.9)]
    [InlineData(0.3, false, "swipe_walk", 0.3, 0.8)]
    public void OutOfAGaitItStrikesAndGoesOn(double keys, bool sprint, string clip, double hits, double lasts)
    {
        using var runner = Mounts.With(Fighter.Key, Runner(OverMoves()));
        var game = new Outing();
        game.Go(5, (float)keys, sprint: sprint);
        var (speed, before) = (game.Speed, game.World.Showing);
        game.Key(1);
        game.Go(hits - 0.05, (float)keys, sprint: sprint);
        Assert.Empty(game.Clips);
        Assert.Equal(StateOf(clip), game.World.Showing);
        Assert.Equal(speed, game.Speed, 0.01);
        game.Put(Foe, 2);
        game.Put(Foe2, 6);
        game.Go(0.1, (float)keys, sprint: sprint);
        Assert.Equal(Foe, Assert.Single(game.World.Strikes).Target);
        game.Go(lasts - hits - 0.15, (float)keys, sprint: sprint);
        Assert.Equal(StateOf(clip), game.World.Showing);
        game.Go(0.2, (float)keys, sprint: sprint);
        Assert.Equal(before, game.World.Showing);
        Assert.Equal(speed, game.Speed, 0.01);
        Assert.Single(game.World.Waits);
    }

    [Fact]
    public void StandingItStrikesAsItStands()
    {
        using var runner = Mounts.With(Fighter.Key, Runner(OverMoves()));
        var game = new Outing();
        game.Key(1);
        game.Go(0.1);
        Assert.Equal(["swipe"], game.Clips);
        Assert.NotEqual(StateOf("swipe_run"), game.World.Showing);
    }

    /// <summary>Its legs mustn't run on where it stands: the blow is over as soon as it has landed. Until then it isn't lost.</summary>
    [Fact]
    public void OneThatStopsInTheMiddleOfItStillHitsAndThenHasItsOwnLegsAgain()
    {
        using var runner = Mounts.With(Fighter.Key, Runner(OverMoves()));
        var game = new Outing();
        game.Go(3, 0.3f);
        game.Key(1);
        game.Go(0.05, 0.3f);
        game.Go(0.2);
        Assert.Equal(StateOf("swipe_walk"), game.World.Showing);
        game.Put(Foe, 1.5);
        game.Go(0.15);
        Assert.Single(game.World.Strikes);
        // The clip of the blow would go on for .25 s more; it stands before that.
        game.Go(0.15);
        Assert.Equal(0, game.Speed, 0.35);
        Assert.NotEqual(StateOf("swipe_walk"), game.World.Showing);
    }

    [Fact]
    public void NorDoesItJumpOutOfOneFromAGait()
    {
        using var runner = Mounts.With(Fighter.Key, Runner(OverMoves()));
        var game = new Outing();
        game.Go(3, 1, sprint: true);
        game.Key(1);
        game.Go(0.1, 1, sprint: true);
        game.Go(0.3, 1, jump: true, sprint: true);
        Assert.False(game.World.InAir(Body) == true);
        Assert.Equal(StateOf("swipe_run"), game.World.Showing);
    }

    [Theory]
    [InlineData("\"clip\": \"swipe_run\"", "\"clip\": \"hook\"", "fighter.parts.moves[0].over.run.clip is hook")]
    [InlineData("\"hits_at\": 0.5}", "\"hits_at\": 1}", "fighter.parts.moves[0].over.run.hits_at has to be 0 to the move's end at 0.9 s")]
    [InlineData("\"run\": {\"clip\"", "\"gallop\": {\"clip\"", "nothing reads fighter.parts.moves[0].over.gallop")]
    public void AMistakeInWhatLiesOverAGaitIsRefusedToo(string was, string becomes, string says)
    {
        var (all, first) = (OverMoves(), OverMoves().IndexOf("over", StringComparison.Ordinal));
        var at = all.IndexOf(was, first, StringComparison.Ordinal);
        Assert.True(at >= 0, was);
        Assert.Contains(says, WhyNot(Runner(all[..at] + becomes + all[(at + was.Length)..])));
    }

    [Fact]
    public void NoJumpOutOfAMove()
    {
        var game = new Outing();
        game.Key(1);
        game.Go(0.2);
        game.Go(0.3, jump: true);
        Assert.False(game.World.InAir(Body) == true);
        game.Go(1.5);
        game.Go(0.3, jump: true);
        Assert.True(game.World.InAir(Body) == true);
    }

    [Fact]
    public void AMoveWithoutAClipStillDoesItsBlow()
    {
        var game = new Outing();
        game.Put(Foe, 3);
        game.Key(4);
        game.Go(0.45);
        Assert.Empty(game.World.Strikes);
        game.Go(0.1);
        Assert.Equal(HitReaction.Heavy, Assert.Single(game.World.Strikes).Reaction);
        Assert.Empty(game.Clips);
    }

    // ------------------------------------------------------------------------------------------------------- what it leaves

    /// <summary>A sting at an enemy put where it lands.</summary>
    private static void Stings(Outing game)
    {
        game.Put(Foe, 2.5);
        game.Key(2);
        game.Go(0.8);
    }

    [Fact]
    public void AStingHoldsItsEnemyAndPoisonsItForItsSeconds()
    {
        var sting = Fighter.Move("sting");
        var game = new Outing();
        Stings(game);
        Assert.Equal((Foe, 3.0, Rider), Assert.Single(game.World.Holds));
        Assert.Equal((Foe, 6.0), Assert.Single(game.World.Sickened));
        Assert.Empty(game.World.Poisons);
        game.Go(10);
        Assert.Equal(6, game.World.Poisons.Count);
        Assert.All(game.World.Poisons, p => Assert.Equal((Foe, Balance.Poison(sting.Poisons!, 12, 1), Rider), p));
        // Nothing more is asked of anybody: the hold ends by the time it was given.
        Assert.Single(game.World.Holds);
    }

    [Fact]
    public void TheSameEnemyIsNotHeldForEver()
    {
        var game = new Outing();
        for (var t = 0; t < 60; t++)
        {
            game.Put(Foe, 2.5);
            game.Key(2);
            game.Go(1);
        }
        // Stung every 10 s; held at the first, and again at the first after 25 s are over.
        Assert.Equal(6, game.World.Sickened.Count);
        Assert.Equal(2, game.World.Holds.Count);
    }

    [Fact]
    public void OneThatCannotBeHeldIsStillPoisoned()
    {
        var game = new Outing();
        game.World.Unholdable.Add(Foe);
        Stings(game);
        game.Go(2);
        Assert.Empty(game.World.Holds);
        Assert.NotEmpty(game.World.Poisons);
    }

    [Fact]
    public void WhatWasLeftEndsInItsTimeWhenRiderAndAnimalAreGone()
    {
        var game = new Outing();
        Stings(game);
        game.Saddle.Dismount(Rider);
        game.Saddle.Withdraw(Body);
        game.Go(10);
        Assert.Equal(0, game.Saddle.RideCount);
        Assert.Equal(6, game.World.Poisons.Count);
        Assert.Single(game.World.Holds);
    }

    [Fact]
    public void ADeadEnemyIsPoisonedNoMore()
    {
        var game = new Outing();
        Stings(game);
        game.Go(2);
        var before = game.World.Poisons.Count;
        game.World.Enemies.Remove(Foe);
        game.Go(6);
        Assert.Equal(before, game.World.Poisons.Count);
    }

    [Fact]
    public void WithDamageTurnedOffItStillHoldsAndDoesNoHarm()
    {
        var game = new Outing();
        game.World.Rules.DamageFactor = 0;
        Stings(game);
        game.Go(3);
        Assert.Single(game.World.Holds);
        Assert.Empty(game.World.Poisons);
        Assert.Empty(game.World.Strikes);
    }

    [Fact]
    public void TheTwoStatusesAreThereAsTheHoldAndThePoisonNeedThem()
    {
        var path = Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "moves.json");
        var statuses = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!["statuses"]!;
        var held = statuses["mount-held"]!;
        Assert.Equal(("stun", "boss", "debuff"), ((string)held["controls"]!, (string)held["stunImmune"]!, (string)held["kind"]!));
        Assert.Equal(Ails.LongestHold, (double)held["seconds"]!);
        var poisoned = statuses["mount-poisoned"]!;
        Assert.Equal(("poison", "debuff"), ((string)poisoned["look"]!, (string)poisoned["kind"]!));
        Assert.Equal(Ails.LongestPoison, (double)poisoned["seconds"]!);
    }

    // ------------------------------------------------------------------------------------------------------------ the wire

    private delegate T Decoder<out T>(ref NetReader reader);

    private static byte[] Written<T>(T message) where T : INetMessage<T>
    {
        var writer = new NetWriter();
        message.Encode(writer);
        return writer.ToArray();
    }

    private static T Read<T>(byte[] bytes, Decoder<T> decode)
    {
        var reader = new NetReader(bytes);
        return decode(ref reader);
    }

    [Fact]
    public void TheWordsSurviveTheWireAndACutOneDoesNot()
    {
        var word = new MountMoveWord(3, 1234567890123);
        var wait = new MountMoveWait(2, 7.5f);
        Assert.Equal(word, Read<MountMoveWord>(Written(word), MountMoveWord.Decode));
        Assert.Equal(wait, Read<MountMoveWait>(Written(wait), MountMoveWait.Decode));
        Assert.ThrowsAny<Exception>(() => Read<MountMoveWord>(Written(word)[..4], MountMoveWord.Decode));
        Assert.ThrowsAny<Exception>(() => Read<MountMoveWait>(Written(wait)[..2], MountMoveWait.Decode));
        var charge = new MountCharge(10, 250, 0.72f);
        Assert.Equal(charge, Read<MountCharge>(Written(charge), MountCharge.Decode));
        Assert.ThrowsAny<Exception>(() => Read<MountCharge>(Written(charge)[..3], MountCharge.Decode));
    }

    [Fact]
    public void OnlyAFreshPressOfARealKeyCounts()
    {
        var pace = new MovePace();
        Assert.False(pace.Allows(Rider, new(0, 1), 1000));
        Assert.False(pace.Allows(Rider, new(KeyMove.Slots + 1, 1), 1000));
        Assert.True(pace.Allows(Rider, new(1, 5), 1000));
        Assert.False(pace.Allows(Rider, new(1, 5), 2000));
        Assert.False(pace.Allows(Rider, new(1, 4), 2000));
        Assert.False(pace.Allows(Rider, new(2, 6), 1000 + MovePace.Between - 1));
        Assert.True(pace.Allows(Stranger, new(1, 1), 1001));
        Assert.True(pace.Allows(Rider, new(2, 6), 1000 + MovePace.Between));
        pace.Forget(Rider);
        Assert.True(pace.Allows(Rider, new(1, 1), 1201));
    }

    // ------------------------------------------------------------------------------------------------- the player's screen

    private static HorseHudMessage Saddled(string coat = Fighter.Coat, HorseHudMode mode = HorseHudMode.Riding) => new() { Mode = mode, Livery = coat };

    [Fact]
    public void TheKeysAskOnlyInTheSaddleOfAnAnimalWithSuchAMove()
    {
        var keys = new MountMoveModel();
        Assert.Null(keys.Press(1, 100));
        keys.Hears(Saddled(), 100);
        var (first, second) = (keys.Press(1, 200), keys.Press(1, 300));
        Assert.Equal(1, first!.Slot);
        Assert.True(second!.Step > first.Step);
        Assert.Null(keys.Press(1, 100 + HorseHudPanel.SilenceMs));
        keys.Hears(Saddled("bay"), 400);
        Assert.Null(keys.Press(1, 500));
        keys.Hears(Saddled(mode: HorseHudMode.Near), 600);
        Assert.Null(keys.Press(1, 700));
        Assert.Empty(keys.Moves(700));
    }

    [Fact]
    public void TheNewestSaddleOwnsTheKeysEvenBeforeTheOldBarHides()
    {
        var keys = new MountMoveModel();
        keys.Hears(Saddled(), 100);
        keys.Hears(new MountMoveWait(1, 9), 150);
        keys.HearsExtra(true, OwnDragonPainter.Slots(OwnMoves.Ground), 200);
        Assert.Empty(keys.Moves(250));
        Assert.Equal(0, keys.Left(1, 250));
        var press = keys.Press(1, 250)!;
        Assert.True(press.Dragon);
        Assert.Equal(press, Read<MountMoveWord>(Written(press), MountMoveWord.Decode));
        keys.Hears(new MountMoveWait(4, 10), 300);
        keys.Hears(Saddled("bay"), 400);
        Assert.Empty(keys.Extra(450));
        Assert.Null(keys.Press(4, 450));
        Assert.Equal(0, keys.Left(4, 450));
        keys.Hears(Saddled(), 500);
        Assert.False(keys.Press(1, 550)!.Dragon);
    }

    [Fact]
    public void TheWaitsCountDownAndGoWithTheSaddle()
    {
        var keys = new MountMoveModel();
        keys.Hears(Saddled(), 1000);
        keys.Hears(new MountMoveWait(2, 10), 1000);
        keys.Hears(new MountMoveWait(9, 10), 1000);
        keys.Hears(new MountMoveWait(3, float.NaN), 1000);
        Assert.Equal(6, keys.Left(2, 5000), 3);
        Assert.Equal(0, keys.Left(3, 1000));
        Assert.Equal(0, keys.Left(2, 20000));
        keys.Hears(Saddled(mode: HorseHudMode.None), 2000);
        Assert.Equal(0, keys.Left(2, 2000));
    }

    [Fact]
    public void TheRowShowsEachKeyItsMoveAndTheWait()
    {
        var pen = new WildHudTests.Pen();
        MountMovePanel.Paint(pen, [("G", "Claws", 0), ("T", "Sting", 8.2), (null, "Guard", 0)]);
        var words = pen.All.Where(d => d.Kind == "words").Select(d => d.Words).ToList();
        Assert.Equal(["G", "Claws", "T", "Sting 9", "Guard"], words);
        var strips = pen.All.Where(d => d.Kind == "torn").Select(d => d.At).ToList();
        Assert.Equal(3, strips.Count);
        Assert.True(strips[0].Right < strips[1].X && strips[1].Right < strips[2].X);
        Assert.All(pen.All, d => Assert.InRange(d.At.Y, 0, MountMovePanel.High));
    }

    [Fact]
    public void ExtraSlotsFollowRidingStateAndIgnoreUnboundSlots()
    {
        var keys = new MountMoveModel();
        MountSlot[] ground = [new(0, "own-dragon/bite", "key/attack"), new(1, "own-dragon/swipe"), new(4, "own-dragon/gust")];
        keys.HearsExtra(true, ground, 1000);
        Assert.Equal(3, keys.Extra(1200).Count);
        Assert.Null(keys.Press(0, 1200));
        Assert.Equal((byte)1, keys.Press(1, 1200)!.Slot);
        Assert.Null(keys.Press(2, 1200));
        Assert.Equal((byte)4, keys.Press(4, 1200)!.Slot);

        // Waits count down and survive switching between ground and hover while still mounted.
        keys.Hears(new MountMoveWait(4, 10), 1200);
        keys.HearsExtra(true, [new(4, "own-dragon/gust")], 2200);
        Assert.Equal(9, keys.Left(4, 2200), 3);
        Assert.Null(keys.Press(1, 2200));
        Assert.Equal((byte)4, keys.Press(4, 2200)!.Slot);

        // Dismount clears extra waits and slots.
        keys.HearsExtra(false, [], 3000);
        Assert.Empty(keys.Extra(3000));
        Assert.Equal(0, keys.Left(4, 3000));
        Assert.Null(keys.Press(4, 3000));
    }

    [Fact]
    public void EveryMoveAndEveryKeyHasItsWords()
    {
        string[] languages = ["en", "de", "fr"];
        bool Said(string language, string line) => Texts.Get(language, line) != line;
        // The words for a move that only a pack's animals have come with that pack.
        var own = Mounts.All.SelectMany(mount => mount.KeyMoves).Select(move => $"move/{move.Name}").ToHashSet();
        foreach (var language in languages) Assert.All(own, line => Assert.True(Said(language, line), $"{language}: {line}"));
        using var both = TwoMounts.Load();
        foreach (var language in languages) Assert.All(KeyMove.Lines, line => Assert.True(Said(language, line), $"{language}: {line}"));
        Assert.Equal(["Talons", "Fänge", "Serres"], languages.Select(language => Texts.Get(language, "move/talons")));
        Assert.Equal(KeyMove.Slots, MountMovePanel.DefaultKeys.Distinct().Count());
    }

    // ------------------------------------------------------------------------------------------------------------ mistakes

    private static string WhyNot(string text) =>
        Assert.Throws<MountFileException>(() => Mount.Read(Fighter.Key, name => name == Fighter.Key ? text : Mounts.Files().GetValueOrDefault(name))).Message;

    [Theory]
    [InlineData("\"name\": \"claws\"", "\"name\": \"claw\"", "fighter.parts.moves[0].name is claw, and no move is called that")]
    [InlineData("\"name\": \"sting\"", "\"name\": \"claws\"", "fighter.parts.moves[1].name is claws twice")]
    [InlineData("\"slot\": 2", "\"slot\": 1", "fighter.parts.moves[1].slot is taken")]
    [InlineData("\"slot\": 1", "\"slot\": 5", "fighter.parts.moves[0].slot has to be 1 to 4")]
    [InlineData("\"slot\": 4", "\"after\": \"leap\"", "fighter.parts.moves[3].after has no great leap")]
    [InlineData("\"clip\": \"stab\"", "\"clip\": \"hook\"", "fighter.parts.moves[1].clip is hook")]
    [InlineData("\"clip\": false, \"lasts\": 2,", "\"clip\": false,", "fighter.parts.moves[2].lasts is missing")]
    [InlineData("\"clip\": false, \"lasts\": 2,", "\"lasts\": 2,", "fighter.parts.moves[2].clip is missing")]
    [InlineData("\"hits_at\": 0.4", "\"hits_at\": 1.4", "fighter.parts.moves[0].hits_at is after the move's end")]
    [InlineData("\"reaction\": \"Medium\"", "\"reaction\": \"Ouch\"", "fighter.parts.moves[0].reaction has to be one of")]
    [InlineData("\"stamina\": 0.1", "\"stamina\": 2", "fighter.parts.moves[0].stamina has to be a share")]
    [InlineData("\"radius\": 1.5", "\"radius\": 0", "fighter.parts.moves[0].radius has to be more than 0")]
    [InlineData("\"height\": 1.5", "\"hieght\": 1.5", "fighter.parts.moves[0].height is missing")]
    [InlineData("\"speed\": 3}", "\"speed\": 3, \"sped\": 1}", "nothing reads fighter.parts.moves[0].sped")]
    [InlineData("\"seconds\": 3, \"again\": 25", "\"seconds\": 11, \"again\": 25", "fighter.parts.moves[1].holds.seconds has to be more than 0 and at most 10")]
    [InlineData("\"seconds\": 3, \"again\": 25", "\"seconds\": 3, \"again\": 2", "fighter.parts.moves[1].holds.again has to be at least")]
    [InlineData("\"seconds\": 6, \"strength\": 0.6", "\"seconds\": 0, \"strength\": 0.6", "fighter.parts.moves[1].poisons.seconds has to be 1 to 30")]
    [InlineData("\"seconds\": 6, \"strength\": 0.6", "\"seconds\": 6, \"power\": 0.6", "fighter.parts.moves[1].poisons.strength is missing")]
    public void AMistakeInItIsRefusedWithThePlaceNamed(string was, string becomes, string says)
    {
        var at = Fighter.Moves.IndexOf(was, StringComparison.Ordinal);
        Assert.True(at >= 0, was);
        Assert.Contains(says, WhyNot(Fighter.Text(Fighter.Moves[..at] + becomes + Fighter.Moves[(at + was.Length)..])));
    }
}
