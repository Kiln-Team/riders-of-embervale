// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The water around an animal that swims, on a player's screen: <see cref="SwimWater"/>.</summary>
public sealed class SwimWaterTests : IDisposable
{
    private const double Frame = 1 / 60.0;
    private static readonly string[] Swimmers = ["horse", "pegasus", "leopard", "fox", "croc", "turtle", "scorpion"];

    public void Dispose() => HorseEffects.Amount = static () => EffectsAmount.Full;

    private sealed class Player : ISwimPlayer
    {
        internal bool Can = true, Lives = true, Breaks;
        internal readonly List<SwimShape> Begun = [];
        internal readonly List<WaterWord> Words = [];
        internal int Ended;
        internal bool Runs => Begun.Count > Ended;
        internal WaterWord Last => Words[^1];

        public VfxHandle Begin(SwimShape shape, in WaterWord word)
        {
            if (Breaks) throw new NotSupportedException("no such effect");
            if (!Can) return VfxHandle.None;
            Begun.Add(shape);
            Words.Add(word);
            return new((uint)Begun.Count);
        }
        public bool Plays(VfxHandle water) => Lives;
        public void Tell(VfxHandle water, in WaterWord word) => Words.Add(word);
        public void End(VfxHandle water) => Ended++;
    }

    /// <summary>A lake whose face is at 0, and one animal in it.</summary>
    private sealed class Lake
    {
        internal static readonly EntityId Animal = new(2048);
        internal readonly Player Player = new();
        internal readonly SwimWater Water;
        internal readonly Mount Mount;
        internal readonly List<string> Said = [];
        internal double Now = 100, X = 50, Y, Z = -20, Yaw;
        private uint _state;
        private double _since;

        internal Lake(string animal, bool known = true)
        {
            Mount = Mounts.Find(animal)!;
            Y = -Mount.Reins.FloatsFrom;
            Shows(HorseClips.IdOf(Legs.Swim));
            Water = new(Player, _ => known ? Mount : null, _ => (_state, Now - _since), Said.Add, () => Now);
        }

        internal void Shows(uint state) => (_state, _since) = (state, Now);

        /// <param name="turns">Degrees each second to the right.</param>
        /// <param name="sways">Degrees its trunk goes to and fro, with every stroke of a tail.</param>
        internal void Go(double seconds, double speed = 0, double turns = 0, double rises = 0, bool swims = true, double sways = 0)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Frame); i++)
            {
                Now += Frame;
                Yaw += turns * Frame;
                var (sin, cos) = Math.SinCos(Yaw * Math.PI / 180);
                (X, Y, Z) = (X + sin * speed * Frame, Y + rises * Frame, Z + cos * speed * Frame);
                var (east, north) = Math.SinCos((Yaw + sways * Math.Sin(Now * 2 * Math.PI)) * Math.PI / 180);
                if (swims) Water.Swims(Animal, X, Y, Z, new((float)east * 1.2f, 0.1f, (float)north * 1.2f), 7);
                Water.Step();
            }
        }
    }

    [Fact]
    public void NothingRunsUntilItSwimsAndNothingOnceItIsAshore()
    {
        var lake = new Lake("croc");
        lake.Go(2, 6, swims: false);
        Assert.Empty(lake.Player.Begun);
        lake.Go(2, 3.5);
        Assert.Same(lake.Mount.Reins.Wake, Assert.Single(lake.Player.Begun));
        Assert.True(lake.Player.Runs);
        lake.Go(SwimWater.Forgets + Frame * 2, 3.5, swims: false);
        Assert.Equal((0, 0), (lake.Player.Last.Share, lake.Player.Last.Speed));             // at once nothing more is laid
        lake.Go(SwimWater.Rests, 3.5, swims: false);
        Assert.Equal((1, 1), (lake.Player.Begun.Count, lake.Player.Ended));
        lake.Go(5, swims: false);
        Assert.Equal((1, 1), (lake.Player.Begun.Count, lake.Player.Ended));
    }

    [Fact]
    public void TheWaterLiesOnItsFaceAndGoesWithTheAnimal()
    {
        foreach (var animal in Swimmers)
        {
            var lake = new Lake(animal) { Yaw = 70 };
            lake.Go(2, 3);
            var (word, ahead) = (lake.Player.Last, Vector3.Transform(Vector3.UnitZ, lake.Player.Last.Turn));
            Assert.Equal((lake.X, 0.0, lake.Z), (word.At.X, Math.Round(word.At.Y, 6), word.At.Z));
            Assert.Equal(70, Math.Atan2(ahead.X, ahead.Z) * 180 / Math.PI, 0.1);
            Assert.InRange(word.Speed, 2.9, 3.1);
            Assert.Equal((1.0, 0.0), (word.Share, Math.Round(word.Turns, 3)));
        }
    }

    /// <summary>The game's own table of a drawn creature's joints: where it is, and from there its hips and its chest, turned as the world is.</summary>
    [Fact]
    public void WhereItIsAndLooksComesFromItsDrawnJoints()
    {
        var (lake, slots) = (new Lake("croc"), new HorseSprings.Slotted { Ready = 1UL << (int)Slot.Pelvis | 1UL << (int)Slot.Chest, X = 7L << 32, Y = 40L << 32, Z = -3L << 32 });
        (slots.All[(int)Slot.Pelvis].At, slots.All[(int)Slot.Chest].At) = (new(-0.5f, 0.7f, 0), new(0.6f, 0.8f, 0));
        void Go()
        {
            for (var i = 0; i < 30; i++, lake.Now += Frame, lake.Water.Step()) lake.Water.Swims(Lake.Animal, slots, 0);
        }
        Go();
        var word = lake.Player.Last;
        Assert.Equal((7.0, 40 + lake.Mount.Reins.FloatsFrom, -3.0), (word.At.X, Math.Round(word.At.Y, 6), word.At.Z));
        Assert.Equal(1, Vector3.Transform(Vector3.UnitZ, word.Turn).X, 0.001);
        slots.Ready = 0;                                                                    // not drawn yet: they say nothing
        lake.Now += 5;
        lake.Water.Step();
        lake.Player.Words.Clear();
        Go();
        Assert.All(lake.Player.Words, told => Assert.Equal(0, told.Share));
    }

    [Fact]
    public void ItKnowsAtEveryPictureHowFastItGoesAndWhichWayItTurns()
    {
        var lake = new Lake("croc");
        lake.Go(1);
        Assert.Equal(0, lake.Player.Last.Speed, 0.01);
        lake.Go(2, 13);
        Assert.InRange(lake.Player.Last.Speed, 12.8, 13.1);
        var told = lake.Player.Words.Count;
        lake.Go(1, 13);
        Assert.InRange(lake.Player.Words.Count - told, 60, 62);
        lake.Go(1.5, 9, turns: 45);
        Assert.InRange(lake.Player.Last.Turns, 0.8, 1);
        lake.Go(1.5, 9, turns: -25);
        Assert.InRange(lake.Player.Last.Turns, -0.6, -0.4);
        // The trunk sways with each stroke of the tail: that is no turn.
        lake.Go(1.5, 3.5, sways: 6);
        lake.Player.Words.Clear();
        lake.Go(2, 3.5, sways: 6);
        Assert.All(lake.Player.Words, word => Assert.InRange(word.Turns, -0.02, 0.02));
        lake.Go(1.5, -1.5);
        Assert.Equal(0, lake.Player.Last.Speed);                                             // backwards: no wave at the chest
    }

    [Theory]
    [InlineData(true)]              // its graph shows the dive
    [InlineData(false)]             // it doesn't, or not yet: then the depth tells
    public void NothingLiesOnTheWaterOverOneThatDives(bool shown)
    {
        var lake = new Lake("croc");
        lake.Go(3, 6);
        Assert.True(lake.Player.Runs);
        if (shown) lake.Shows(lake.Mount.Reins.Swimmer!.Dive!.Clip!.Value);
        lake.Go(1, 6, rises: -3);
        Assert.Equal(0, lake.Player.Last.Share);
        lake.Player.Words.Clear();
        lake.Go(6, 6);                                                                      // level, 3 m down
        Assert.False(lake.Player.Runs);
        Assert.All(lake.Player.Words, word => Assert.Equal(0, word.Share));
        lake.Go(1, 6, rises: 3);
        lake.Shows(HorseClips.IdOf(Legs.Swim));
        lake.Go(1, 6);
        Assert.True(lake.Player.Runs);
        Assert.Equal((1.0, 0.0), (lake.Player.Last.Share, Math.Round(lake.Player.Last.At.Y, 6)));
    }

    [Fact]
    public void OneThatJumpsInHasItsWaterAsSoonAsItLiesOnIt()
    {
        var lake = new Lake("horse");
        lake.Y += 1.2;
        lake.Go(0.25, 3, rises: -8);
        lake.Go(0.4, 3, rises: 2);
        Assert.False(lake.Player.Runs);
        lake.Go(0.8, 3);
        Assert.Equal(1, lake.Player.Last.Share);
    }

    [Fact]
    public void OneThatIsMovedAwayDoesNotRaceOverTheWater()
    {
        var lake = new Lake("turtle");
        lake.Go(2, 3);
        lake.X += 300;
        lake.Player.Words.Clear();
        lake.Go(1);
        Assert.All(lake.Player.Words, word => Assert.InRange(word.Speed, 0, 0.1));
        Assert.Single(lake.Player.Begun);
    }

    [Fact]
    public void WhatTheServerShowsGoesForTheWaterToo()
    {
        var lake = new Lake("fox");
        HorseEffects.Amount = static () => EffectsAmount.Reduced;
        lake.Go(1, 3);
        Assert.Equal(SwimWater.Reduced, lake.Player.Last.Share);
        HorseEffects.Amount = static () => EffectsAmount.Off;
        lake.Go(1, 3);
        Assert.False(lake.Player.Runs);
        lake.Go(5, 3);
        Assert.Single(lake.Player.Begun);
    }

    [Fact]
    public void WhereItCannotBeShownItIsTriedAgainNowAndThen()
    {
        var lake = new Lake("croc") { Player = { Can = false } };
        lake.Go(5, 3);
        Assert.Empty(lake.Player.Begun);
        lake.Player.Can = true;
        lake.Go(2.1, 3);
        Assert.Single(lake.Player.Begun);
        lake.Player.Lives = false;                                                          // another world: it ended by itself
        lake.Go(2.1, 3);
        Assert.InRange(lake.Player.Begun.Count, 2, 3);
        Assert.Contains("the game's own loop is 00000007", Assert.Single(lake.Said), StringComparison.Ordinal);

        var stranger = new Lake("croc", known: false);
        stranger.Go(2, 3);
        Assert.Empty(stranger.Player.Begun);
    }

    /// <summary>It wades out and is in again a second after its water began: that is no water that couldn't be shown.</summary>
    [Fact]
    public void OneThatIsInAgainHasItsWaterAtOnce()
    {
        var lake = new Lake("fox");
        lake.Go(0.5, 2);
        lake.Go(SwimWater.Forgets + SwimWater.Rests + 0.1, 2, swims: false);
        Assert.Equal((1, 1), (lake.Player.Begun.Count, lake.Player.Ended));
        lake.Go(0.4, 2);
        Assert.Equal(2, lake.Player.Begun.Count);
        Assert.True(lake.Player.Runs);
    }

    [Fact]
    public void AnErrorInItEndsTheWaterAndNothingElse()
    {
        var lake = new Lake("croc") { Player = { Breaks = true } };
        lake.Go(5, 3);
        Assert.Contains("no such effect", Assert.Single(lake.Said), StringComparison.Ordinal);
        lake.Player.Breaks = false;
        lake.Go(5, 3);
        Assert.Empty(lake.Player.Begun);
    }

    [Fact]
    public void WhenTheModEndsSoDoesTheWater()
    {
        var lake = new Lake("croc");
        lake.Go(1, 13);
        lake.Water.End();
        Assert.Equal((0, 0), (lake.Player.Last.Share, lake.Player.Last.Speed));
        lake.Go(2, 13);
        Assert.Equal((1, 1), (lake.Player.Begun.Count, lake.Player.Ended));
    }

    /// <summary>The water is stirred in the very moments in which the animal gets faster, by the left and the right in turn.</summary>
    [Theory]
    [InlineData("croc")]
    [InlineData("turtle")]
    [InlineData("leopard")]
    [InlineData("fox")]
    [InlineData("horse")]
    public void EveryPushOfItsClipStirsTheWaterOnce(string animal)
    {
        var lake = new Lake(animal);
        var (strokes, swim) = (lake.Mount.Reins.Strokes!, HorseClips.IdOf(Legs.Swim));
        var seconds = lake.Mount.Reins.Strokes is not null ? HorseClipSeconds(lake.Mount) : 0;
        lake.Go(1, 3);
        lake.Shows(swim);
        lake.Player.Words.Clear();
        lake.Go(seconds, 3);
        List<double> pushes = [];
        var before = 0.0;
        foreach (var word in lake.Player.Words)
        {
            if (word.Push != 0 && before == 0) pushes.Add(0);
            if (Math.Abs(word.Push) > Math.Abs(pushes.LastOrDefault())) pushes[^1] = word.Push;
            before = word.Push;
        }
        Assert.Equal(8, pushes.Count);
        Assert.All(pushes, push => Assert.InRange(Math.Abs(push), 0.9, 1));
        Assert.All(pushes.Zip(pushes.Skip(1)), two => Assert.True(two.First * two.Second < 0));
        Assert.True(pushes[0] < 0);
        for (var t = 0.0; t < seconds; t += 0.01)
            if (strokes.Push(swim, t) != 0) Assert.True(strokes.At(swim, t + 0.005) >= strokes.At(swim, t - 0.005) - 1e-9, $"{animal} {t}");
        Assert.Equal((0, 0), (strokes.Push(1, 0.5), strokes.Push(swim, double.NaN)));
    }

    private static double HorseClipSeconds(Mount mount)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "mounts", mount.Key + ".json")), new() { CommentHandling = JsonCommentHandling.Skip });
        return file.RootElement.GetProperty("made").GetProperty("seconds").GetProperty("swim").GetDouble();
    }

    [Fact]
    public void EveryAnimalThatSwimsHasItsWater()
    {
        Assert.Equal(Swimmers.Order(), Mounts.All.Select(mount => mount.Key).Order());
        Assert.All(Mounts.All, mount => Assert.NotNull(mount.Reins.Wake));
        Assert.All(["croc", "turtle"], key => Assert.True(Mounts.Find(key)!.Reins.Wake!.Half >= 0.7));
        Assert.Equal(-Mounts.Find("croc")!.Reins.Wake!.Rump, Mounts.Find("croc")!.Reins.Wake!.Push);                  // the tail
    }

    [Theory]
    [InlineData("""{"half": 0, "chest": 1, "rump": 1}""", "handling.water.wake needs a half width")]
    [InlineData("""{"half": 0.4, "chest": 1, "rump": 1, "push": -2}""", "handling.water.wake.push isn't between its rump and its chest")]
    public void AFileWithoutSenseIsTurnedDown(string wake, string why)
    {
        using var lives = Mounts.With("otter", """{"format": 1, "key": "otter", "like": "horse", "order": 60, "words": "any", "coats": [{"key": "brown", "model": "models/otter"}], "handling": {"water": {"wake": """ + wake + "}}}");
        Assert.Null(Mounts.Find("otter"));
        Assert.Contains(why, string.Join("; ", Mounts.Faults), StringComparison.Ordinal);
    }

    /// <summary>The effect is there, says what the code asks for, and keeps room for every particle.</summary>
    [Fact]
    public void TheEffectIsWhole()
    {
        var root = AssetAndProjectTests.RepoRoot;
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "blocks", "water.vfx.json")));
        var effect = Assert.Single(file.RootElement.GetProperty("vfx").EnumerateObject());
        Assert.Equal(SwimWater.Look, effect.Name);
        var parts = effect.Value.GetProperty("particles").EnumerateArray().ToArray();
        Assert.Equal(Enumerable.Range(0, 7), parts.Select(part => (int)part.GetProperty("shader").GetProperty("constants")[0].GetDouble()));
        Assert.All(parts, part =>
        {
            Assert.True(part.GetProperty("lit").GetBoolean());
            Assert.True(File.Exists(Path.Combine(root, part.GetProperty("texture").GetString()!)));
            Assert.True(File.Exists(Path.Combine(root, part.GetProperty("shader").GetProperty("file").GetString()!)));
            var life = part.GetProperty("lifetime") is { ValueKind: JsonValueKind.Array } both ? both[1].GetDouble() : part.GetProperty("lifetime").GetDouble();
            Assert.InRange(part.GetProperty("maxCount").GetDouble(), part.GetProperty("rate").GetDouble() * life, part.GetProperty("rate").GetDouble() * life + 4);
        });
        Assert.InRange(parts.Sum(part => part.GetProperty("maxCount").GetInt32()), 200, 300);
        var shader = File.ReadAllText(Path.Combine(root, "shaders", "wake.hlsl"));
        Assert.All(Enumerable.Range(0, 8), i => Assert.Contains($"number{i}  ", shader, StringComparison.Ordinal));
    }
}
