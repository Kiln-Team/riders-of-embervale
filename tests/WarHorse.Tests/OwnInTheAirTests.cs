// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a dragon's flight does to the air on a player's screen: <see cref="DragonsAloft"/>, <see cref="OwnAirMarks"/>, <see cref="OwnInTheAir"/>, and what <see cref="AirMotion"/> makes of her way.</summary>
public sealed class OwnInTheAirTests
{
    private const double Picture = 1 / 60.0;
    private static readonly EntityId Her = new(91);
    private static OwnAirMarks Marks => OwnAirMarks.Made;
    private static uint State(string name) => PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, name));

    private sealed class Screen : ITrailPlayer, IOwnBursts, IWindPlayer, IPresses
    {
        internal readonly HashSet<uint> Presses = [];
        /// <summary>How strong those of her wake were begun.</summary>
        internal readonly List<double> Wakes = [];
        int IPresses.Free => 100 - Presses.Count;
        void IPresses.Loads() { }
        VfxHandle IPresses.Begin(WorldPosition at, float radius, float strength, float fades)
        {
            Assert.Equal(195, at.Y, 3);
            if (radius is > 3 and < 5) Wakes.Add(Math.Abs(strength));
            Presses.Add(_next);
            return new(_next++);
        }
        bool IPresses.Move(VfxHandle press, WorldPosition to) => Presses.Contains(press.Value);
        void IPresses.End(VfxHandle press, bool atOnce) => Presses.Remove(press.Value);

        internal readonly Dictionary<uint, (string Look, TrailWord Word)> Running = [];
        internal readonly List<(string Look, double Count, AirNumbers Numbers)> Bursts = [];
        internal readonly List<(string Cue, double Volume)> Cues = [];
        internal readonly HashSet<string> Began = [];
        private uint _next = 1;

        internal double Strong(AirEffect effect) => Running.Values.Where(one => one.Look == effect.Look).Select(one => one.Word.Look.A / 255.0).DefaultIfEmpty(0).Max();
        public VfxHandle Begin(string look, EntityId animal, Slot at, TrailWord word)
        {
            Assert.Equal((Her, Slot.Root), (animal, at));
            Began.Add(look);
            Running[_next] = (look, word);
            return new(_next++);
        }
        public bool Plays(VfxHandle line) => Running.ContainsKey(line.Value);
        public void Tell(VfxHandle line, TrailWord word) => Running[line.Value] = (Running[line.Value].Look, word);
        public void End(VfxHandle line) => Running.Remove(line.Value);
        public void Burst(AirEffect effect, EntityId dragon, double count, in AirNumbers numbers) => Bursts.Add((effect.Look, count, numbers));
        public void Heard(IReadOnlyList<string> cues, EntityId dragon, double volume) => Cues.AddRange(cues.Select(cue => (cue, volume)));
        SoundHandle IWindPlayer.Begin(string cue, float volume) => new(_next++);
        bool IWindPlayer.Plays(SoundHandle loop) => true;
        void IWindPlayer.Turn(SoundHandle loop, float volume, TimeSpan within) { }
        void IWindPlayer.End(SoundHandle loop, TimeSpan within) { }
    }

    /// <summary>One flight on one screen: she goes where she is told to, at 60 pictures and 30 steps a second.</summary>
    private sealed class Flight
    {
        internal readonly Screen Screen = new();
        internal readonly OwnInTheAir Air;
        internal readonly AirWind Wind, Skin;
        internal double Clock = 50, Speed = 26, Path, Bank, Yaw, Metres = 15;
        internal bool? Own = true;
        internal FlightFeel Feel = FlightFeel.Full;
        /// <summary>How high the water under her lies.</summary>
        internal double? Lake;
        internal EffectsAmount Amount = EffectsAmount.Full;
        /// <summary>Metres to each side of her, for the last joint of a wing and the one before it.</summary>
        internal float Last = 13.7f, Before = 10.2f;
        private (OwnAirClip Clip, double Began)? _clip;
        private Vector3 _at = new(1000, 200, 1000);
        private int _pictures;

        internal Flight()
        {
            (Wind, Skin) = (new(Screen, Marks.Wind.Rush, Marks.Wind.Roar), new(Screen, Marks.Skin, null));
            Air = new(Screen, Screen, Her, Marks, Wind, Skin, () => _clip is { } it ? (it.Clip, Clock - it.Began) : null, Screen, () => new(Her, Lake, 1));
        }

        internal void Shows(string? clip) => _clip = clip is null ? null : (OwnAirClips.Of(clip)!, Clock);
        internal AirScreen View => new(new(_at.X, _at.Y + 4, _at.Z - Metres), Vector3.UnitZ, Metres, Own, Amount, Feel);

        /// <param name="turns">Degrees a second her way goes round to the right; <paramref name="rises"/>: and upwards.</param>
        internal void Fly(double seconds, double turns = 0, double rises = 0, Action? each = null)
        {
            for (var end = Clock + seconds; Clock < end - 1e-9;)
            {
                Clock += Picture;
                (Yaw, Path) = (Yaw + turns * Picture, Path + rises * Picture);
                var (yaw, up) = (Yaw * Math.PI / 180, Path * Math.PI / 180);
                _at += new Vector3((float)(Math.Sin(yaw) * Math.Cos(up)), (float)Math.Sin(up), (float)(Math.Cos(yaw) * Math.Cos(up))) * (float)(Speed * Picture);
                const double one = HorseSprings.Stance.One;
                var body = new HorseSprings.Stance { X = (long)(_at.X * one), Y = (long)(_at.Y * one), Z = (long)(_at.Z * one), Turn = Quaternion.CreateFromYawPitchRoll((float)yaw, (float)-up, (float)(-Bank * Math.PI / 180)) };
                var slots = new HorseSprings.Slotted { Ready = Air.Slots, X = body.X, Y = body.Y, Z = body.Z };
                foreach (var (slot, side) in new[] { (Marks.Left.Last, -Last), (Marks.Left.Before, -Before), (Marks.Right.Last, Last), (Marks.Right.Before, Before) })
                    slots.All[(int)slot].At = Vector3.Transform(new Vector3(side, 4, 1), body.Turn);
                Air.Drawn(body, slots, Clock);
                if (Air.Runs) Air.Tell(View);
                if (_pictures++ % 2 == 0) Air.Step(Clock, View, true);
                each?.Invoke();
            }
        }
        internal double Strong(AirEffect effect) => Screen.Strong(effect);
        internal int Bursts(AirEffect effect) => Screen.Bursts.Count(one => one.Look == effect.Look);
    }

    // ------------------------------------------------------------------------------------------------- her file

    [Fact]
    public void EveryEffectAndCueInHerFileIsOneOfTheMods()
    {
        string At(string folder, string file) => File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, folder, file));
        using var vfx = JsonDocument.Parse(At("blocks", "dragon-air.vfx.json"), new() { CommentHandling = JsonCommentHandling.Skip });
        var effects = vfx.RootElement.GetProperty("vfx").EnumerateObject().Select(e => e.Name).Order();
        using var recipe = JsonDocument.Parse(At("assets", "cook.json"));
        var cues = recipe.RootElement.GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "cue").Select(s => s.GetProperty("name").GetString()!).ToHashSet();
        Assert.Equal(effects, Marks.Effects.Select(e => e.Look).Order());                            // and none is there for nothing
        Assert.All(Marks.Cues, cue => Assert.Contains(cue, cues));
        // What comes once is over before Kiln takes it away.
        foreach (var once in new[] { Marks.Press, Marks.Thrown, Marks.Opens })
            Assert.All(vfx.RootElement.GetProperty("vfx").GetProperty(once.Look).GetProperty("particles").EnumerateArray(), part =>
                Assert.InRange(Most(part, "lifetime") + Most(part, "duration") + Most(part, "delay"), 0.1, once.Lasts + 0.001));

        static double Most(JsonElement part, string name) => !part.TryGetProperty(name, out var it) ? 0 : it.ValueKind == JsonValueKind.Array ? it.EnumerateArray().Max(one => one.GetDouble()) : it.GetDouble();
    }

    [Fact]
    public void TheMarksOfAnAnimalAreNotHers() => Assert.DoesNotContain(Mounts.Files().Keys, key => key.Contains("dragon", StringComparison.Ordinal));

    [Fact]
    public void TheLakeUnderHerMovesOnEveryScreenNearByUnlessItIsToShowNoEffects()
    {
        Flight her = new() { Own = false, Lake = 195, Speed = 30, Feel = FlightFeel.Calm };
        her.Shows("dragon-own-glide");
        her.Fly(1);
        Assert.InRange(her.Screen.Presses.Count, 20, OwnRipples.Most);
        foreach (var (off, on) in new (Action, Action)[] { (() => her.Amount = EffectsAmount.Off, () => her.Amount = EffectsAmount.Reduced), (() => her.Metres = 90, () => her.Metres = 20), (() => her.Lake = null, () => her.Lake = 195) })
        {
            off();
            her.Fly(0.2);
            Assert.Empty(her.Screen.Presses);
            on();
            her.Fly(1);
            Assert.NotEmpty(her.Screen.Presses);
        }
        her.Shows(null);
        her.Fly(0.2);
        Assert.Empty(her.Screen.Presses);
    }

    [Fact]
    public void InASteepDiveTheWakeIsThatOfHerWayOverTheWaterAlone()
    {
        Flight her = new() { Lake = 195, Speed = 40, Path = 80 };
        her.Shows("dragon-own-glide");
        her.Fly(0.5);
        her.Screen.Wakes.Clear();
        (her.Speed, her.Path) = (60, -70);
        her.Fly(0.36);
        // 20 m/s over it, and not 60.
        Assert.NotEmpty(her.Screen.Wakes);
        Assert.InRange(her.Screen.Wakes.Max(), 0, 1.3 * WaterPress.Drawn(OwnRipples.Furrow, 4.6, 20.5, 60));
    }

    // ------------------------------------------------------------------------------------------------- what she flies in

    [Fact]
    public void AScreenSeesWhichClipSheFliesInAndSinceWhen()
    {
        var now = 10.0;
        var all = new DragonsAloft(() => now);
        Assert.False(all.Is(Her) || all.AnyFlies);
        void Shows(string state, double seconds)
        {
            for (var end = now + seconds; now < end - 1e-9; now += Picture) all.See(Her, State(state));
            now -= Picture;
        }
        Shows("ride_glide", 1);
        Assert.Equal("ride_glide", all.Of(Her)!.Value.Clip.Name);
        Assert.InRange(all.Of(Her)!.Value.At, 0.97, 1.0);
        // She holds her fire back: the same flight goes on in another clip, as far through.
        var (glide, held) = (OwnAirClips.Of("ride_glide")!, OwnAirClips.Shown(State("hold_glide"))!.Value);
        Assert.True(held.GoesOn);
        now += Picture;
        Shows("hold_glide", 0.5);
        Assert.InRange(all.Of(Her)!.Value.At, 1.5 / glide.Seconds * held.Clip.Seconds - 0.06, 1.5 / glide.Seconds * held.Clip.Seconds + 0.06);
        // A stand is no flight, and she is a dragon all the same.
        now += Picture;
        Shows("ride_stand_on", 0.2);
        Assert.True(all.Of(Her) is null && all.Is(Her) && !all.AnyFlies);
        now += 1;
        Assert.False(all.Is(Her));
        now += 5;
        all.Drop();
        all.See(Her, State("ride_glide"));
        Assert.InRange(all.Of(Her)!.Value.At, 0, 0.001);
    }

    // ------------------------------------------------------------------------------------------------- her way

    [Fact]
    public void WhatHerWingsHoldComesOutOfHowHerWayBends()
    {
        var flight = new Flight { Speed = 35 };
        flight.Shows("ride_drive");
        flight.Fly(2);
        Assert.InRange(flight.Air.Motion.Load, 0.98, 1.02);
        Assert.InRange(flight.Air.Motion.Path, -0.5, 0.5);
        // 4 g to the side at 35 m/s are 64 degrees a second: with what holds her up that is a little more.
        var turns = 4 * 9.81 / 35 * 180 / Math.PI;
        flight.Fly(2, turns);
        Assert.InRange(flight.Air.Motion.Load, 3.95, 4.3);
        flight.Fly(1.5);
        Assert.InRange(flight.Air.Motion.Load, 0.95, 1.1);
        // Up into a climb.
        flight.Fly(1, rises: 40);
        Assert.InRange(flight.Air.Motion.Path, 32, 41);
        Assert.InRange(flight.Air.Motion.Load, 2.8, 3.6);
    }

    // ------------------------------------------------------------------------------------------------- what is seen of it

    [Fact]
    public void AGlideIsABreathOfMistAndASharpTurnPoursItOffHerWings()
    {
        var flight = new Flight();
        flight.Shows("ride_glide");
        flight.Fly(3);
        Assert.InRange(flight.Strong(Marks.Pour), 0.05, Marks.Breath + 0.01);
        Assert.Equal((0, 0), (flight.Strong(Marks.Rush), flight.Strong(Marks.Cone)));
        flight.Shows("ride_race");
        flight.Speed = 56;
        flight.Fly(4);
        Assert.InRange(flight.Strong(Marks.Rush), 0.8, 1);
        Assert.InRange(flight.Strong(Marks.Tips), 0.25, Marks.Fine + 0.01);
        Assert.InRange(flight.Strong(Marks.Pour), 0.05, Marks.Breath + 0.01);
        flight.Fly(2.5, turns: 45);                                                   // 4.6 g
        Assert.InRange(flight.Strong(Marks.Pour), 0.8, 1);
        Assert.InRange(flight.Strong(Marks.Tips), 0.8, 1);
        // Nothing ends at once.
        flight.Fly(0.5);
        Assert.InRange(flight.Strong(Marks.Pour), 0.3, 0.95);
        flight.Shows(null);
        flight.Speed = 0;
        flight.Fly(9);
        Assert.False(flight.Air.Runs);
    }

    [Fact]
    public void HerWingsSlamOpenOutOfADiveAndEverybodySeesIt()
    {
        foreach (var own in new[] { true, false })
        {
            var flight = new Flight { Speed = 60, Path = -65, Own = own, Metres = own ? 15 : 200 };
            flight.Shows("ride_dive");
            flight.Fly(4);
            Assert.Equal(own ? 1.0 : 0.0, Math.Round(flight.Strong(Marks.Rush)));        // the air rushes past her rider alone
            Assert.InRange(flight.Strong(Marks.Cone), 0.4, 1);
            Assert.Empty(flight.Screen.Bursts);
            flight.Shows("ride_unfold");
            flight.Fly(1.2, rises: 55);
            var ring = Assert.Single(flight.Screen.Bursts, one => one.Look == Marks.Opens.Look);
            Assert.Equal(own ? 1 : 0.5, ring.Count);
            Assert.InRange(ring.Numbers.Hard, 0.7f, 1);
            Assert.InRange(ring.Numbers.Speed, 55, 65);
            Assert.InRange(flight.Screen.Cues.Single(one => one.Cue == Marks.Boom[0]).Volume, 0.7, 1);
            Assert.InRange(flight.Strong(Marks.Pour), 0.5, 1);
        }
    }

    [Fact]
    public void ABoostThrowsTheAirBackOnceAndEachStrokePressesIt()
    {
        var flight = new Flight { Speed = 35 };
        flight.Shows("ride_glide");
        flight.Fly(3);
        flight.Shows("ride_surge");
        var surge = OwnAirClips.Of("ride_surge")!;
        double least = 1;
        flight.Fly(surge.Opens - 0.05, each: () => least = Math.Min(least, flight.Air.Loud(flight.Wind, 5).Rush / Math.Max(flight.Air.Moments.Wind, 0.01)));
        Assert.InRange(least, Marks.Gasps, 0.45);                                       // the wind is sucked away first
        Assert.Equal((0, 0), (flight.Bursts(Marks.Thrown), flight.Bursts(Marks.Press)));
        flight.Fly(surge.Seconds - surge.Opens);
        Assert.Equal((1, surge.Pushes.Count), (flight.Bursts(Marks.Thrown), flight.Bursts(Marks.Press)));
        Assert.Single(flight.Screen.Cues, one => one.Cue == Marks.Surge[0]);
        Assert.Equal(1, flight.Air.Edges(flight.View, true));
        flight.Own = false;
        Assert.Equal(0, flight.Air.Edges(flight.View, true));
    }

    /// <summary>On a screen without a horse nobody can say whose dragon it is. The wind in the rider's face and the edges of their picture are not for somebody she flies past, however close.</summary>
    [Theory, InlineData(30), InlineData(58)]
    public void WhoSheFliesPastHasNothingOfHerRiders(double speed)
    {
        var flight = new Flight { Speed = speed, Own = null, Metres = 120 };
        flight.Shows("ride_race");
        double began = flight.Clock, most = 0, nearest = 120, edges = 0;
        flight.Fly(240 / speed, each: () =>
        {
            flight.Metres = Math.Max(Math.Abs((flight.Clock - began) * speed - 120), 5);
            (most, nearest) = (Math.Max(most, flight.Air.Moments.Rush), Math.Min(nearest, flight.Metres));
            edges = Math.Max(edges, flight.Air.Edges(flight.View, true));
        });
        Assert.True(most > 0 && nearest < Marks.Own);
        Assert.DoesNotContain(Marks.Rush.Look, flight.Screen.Began);
        Assert.Equal(0, edges);
    }

    [Fact]
    public void WhoSheStaysCloseToIsHerRider()
    {
        var flight = new Flight { Speed = 58, Own = null };
        flight.Shows("ride_race");
        flight.Fly(OwnInTheAir.Stays + 3);
        Assert.InRange(flight.Strong(Marks.Rush), 0.5, 1);
        Assert.Equal(1, flight.Air.Edges(flight.View, true));
    }

    [Fact]
    public void TheTipsAreWhereHerWingsEnd()
    {
        var flight = new Flight { Bank = 60, Yaw = 130 };
        flight.Shows("ride_glide");
        flight.Fly(3);
        var said = flight.Screen.Running.Values.First().Word.More!.Value;
        Assert.InRange(said.Left.X, -18.8f, -18.4f);
        Assert.InRange(said.Right.X, 18.4f, 18.8f);
        Assert.InRange(said.Left.Y, 3.9f, 4.1f);
        Assert.InRange(said.Right.Z, 0.9f, 1.1f);
        Assert.Equal(said.Right.Y, said[6]);
    }

    /// <summary>What she aims her fire through stays clear.</summary>
    [Fact]
    public void HerFireLeavesAThirdOfIt()
    {
        var flight = new Flight { Speed = 58 };
        flight.Shows("ride_race");
        flight.Fly(5);
        var before = flight.Strong(Marks.Rush);
        flight.Shows("burn_drive");
        flight.Fly(4);
        Assert.InRange(flight.Strong(Marks.Rush) / before, 0.3, 0.4);
    }

    [Fact]
    public void WhoWantsLessSeesLessAndHearsAll()
    {
        (Flight, double Rush, double Pour) Dives(FlightFeel feel, EffectsAmount amount)
        {
            var flight = new Flight { Speed = 60, Path = -65, Feel = feel, Amount = amount };
            flight.Shows("ride_dive");
            flight.Fly(4);
            var rush = flight.Strong(Marks.Rush);
            flight.Shows("ride_unfold");
            flight.Fly(1.4, rises: 55);
            return (flight, rush, flight.Strong(Marks.Pour));
        }
        var (full, rush, pour) = Dives(FlightFeel.Full, EffectsAmount.Full);
        var (half, halfRush, _) = Dives(FlightFeel.Full, EffectsAmount.Reduced);
        Assert.InRange(halfRush / rush, 0.48, 0.52);
        Assert.Equal(full.Screen.Bursts[0].Count / 2, half.Screen.Bursts[0].Count);
        var (calm, calmRush, calmPour) = Dives(FlightFeel.Calm, EffectsAmount.Full);
        Assert.InRange(calmRush / rush, 0.38, 0.42);
        Assert.InRange(calmPour / pour, 0.38, 0.42);
        Assert.DoesNotContain(calm.Screen.Bursts, one => one.Look == Marks.Opens.Look);
        Assert.DoesNotContain(Marks.Cone.Look, calm.Screen.Began);
        var (off, _, _) = Dives(FlightFeel.Off, EffectsAmount.Full);
        Assert.Empty(off.Screen.Began);
        Assert.Empty(off.Screen.Bursts);
        foreach (var one in new[] { half, calm, off }) Assert.Equal(full.Screen.Cues.Select(cue => cue.Cue), one.Screen.Cues.Select(cue => cue.Cue));
    }

    [Fact]
    public void FarAwayNothingOfItRuns()
    {
        var flight = new Flight { Speed = 60, Path = -65, Own = false, Metres = Marks.Far + 5 };
        flight.Shows("ride_dive");
        flight.Fly(4);
        flight.Shows("ride_unfold");
        flight.Fly(1.4, rises: 55);
        Assert.Empty(flight.Screen.Began);
        Assert.Empty(flight.Screen.Bursts);
        Assert.Equal(default, flight.Air.Loud(flight.Wind, Marks.Far));
    }

    /// <summary>A screen that is asked by the game as it draws and by the round beside it, both at once, as Kiln's own may be.</summary>
    private sealed class Shared : ITrailPlayer, IOwnBursts, IWindPlayer, IPresses
    {
        internal readonly System.Collections.Concurrent.ConcurrentDictionary<uint, string> Runs = new();
        internal int Told, Moved, Bursts, Odd;
        private int _next;
        private uint Next(string what)
        {
            var id = (uint)Interlocked.Increment(ref _next);
            Runs[id] = what;
            return id;
        }
        private void Ends(uint id) { if (!Runs.TryRemove(id, out _)) Interlocked.Increment(ref Odd); }
        public VfxHandle Begin(string look, EntityId animal, Slot at, TrailWord word) => new(Next(look));
        public bool Plays(VfxHandle line) => Runs.ContainsKey(line.Value);
        public void Tell(VfxHandle line, TrailWord word)
        {
            Interlocked.Increment(ref Told);
            // Her wings are thirteen metres long, always.
            if (word.More is { } numbers && numbers.Left != default && (Math.Abs(numbers.Left.Length() - numbers.Right.Length()) > 0.1f || !float.IsFinite(numbers.Speed))) Interlocked.Increment(ref Odd);
        }
        public void End(VfxHandle line) => Ends(line.Value);
        public void Burst(AirEffect effect, EntityId dragon, double count, in AirNumbers numbers) => Interlocked.Increment(ref Bursts);
        public void Heard(IReadOnlyList<string> cues, EntityId dragon, double volume) { }
        SoundHandle IWindPlayer.Begin(string cue, float volume) => new(Next(cue));
        bool IWindPlayer.Plays(SoundHandle loop) => Runs.ContainsKey((uint)loop.Value);
        void IWindPlayer.Turn(SoundHandle loop, float volume, TimeSpan within) { }
        void IWindPlayer.End(SoundHandle loop, TimeSpan within) => Ends((uint)loop.Value);
        void IPresses.Loads() { }
        int IPresses.Free => 1000;
        VfxHandle IPresses.Begin(WorldPosition at, float radius, float strength, float fades) => new(Next("press"));
        bool IPresses.Move(VfxHandle press, WorldPosition to)
        {
            Interlocked.Increment(ref Moved);
            return Runs.ContainsKey(press.Value);
        }
        void IPresses.End(VfxHandle press, bool atOnce) => Ends(press.Value);
    }

    /// <summary>The round of the screen has no turn with the picture: she is drawn while it works out what her last picture meant, over water too, in everything she can do.</summary>
    [Fact]
    public void SheIsDrawnWhileTheRoundIsAtHer()
    {
        Shared screen = new();
        var clips = OwnAirClips.All.ToArray();
        OwnAirClip? clip = null;
        var (clock, began, over) = (50.0, 50.0, false);
        AirWind wind = new(screen, Marks.Wind.Rush, Marks.Wind.Roar), skin = new(screen, Marks.Skin, null);
        OwnInTheAir air = new(screen, screen, Her, Marks, wind, skin, () => clip is { } it ? (it, clock - began) : null, screen, () => new(Her, 195, 1));
        AirScreen view = new(new(1000, 204, 985), Vector3.UnitZ, 15, true, EffectsAmount.Full, FlightFeel.Full);
        Exception? wrong = null;
        var rounds = 0;
        Thread round = new(() =>
        {
            try
            {
                // It ends as it does with the mod: by whoever owns the round, while she may still be drawn.
                for (; !Volatile.Read(ref over); rounds++)
                {
                    var now = Volatile.Read(ref clock);
                    air.Step(now, view, true);
                    foreach (var one in (AirWind[])[wind, skin]) one.Step(1 / 60.0, now, air.Loud(one, 15), 1);
                    if (air.Edges(view, true) is not (>= 0 and <= 1)) throw new InvalidOperationException("no edges");
                }
            }
            catch (Exception e) { wrong = e; }
        });
        round.Start();
        const double one = HorseSprings.Stance.One;
        var goes = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; goes.Elapsed.TotalSeconds < 1.5 && wrong is null; i++)
        {
            if (i % 40 == 0) (clip, began) = (clips[i / 40 % clips.Length], clock);
            Volatile.Write(ref clock, clock + 1 / 60.0);
            var body = new HorseSprings.Stance { X = (long)(1000 * one), Y = (long)(197 * one), Z = (long)((1000 + i * 0.5) * one), Turn = Quaternion.Identity };
            var slots = new HorseSprings.Slotted { Ready = air.Slots, X = body.X, Y = body.Y, Z = body.Z };
            foreach (var (slot, side) in new[] { (Marks.Left.Last, -13.7f), (Marks.Left.Before, -10.2f), (Marks.Right.Last, 13.7f), (Marks.Right.Before, 10.2f) }) slots.All[(int)slot].At = new(side, 4, 1);
            air.Drawn(body, slots, clock);
            if (air.Runs) air.Tell(view);
            if (i % 50 == 0) Thread.Sleep(1);
        }
        Volatile.Write(ref over, true);
        Assert.True(round.Join(TimeSpan.FromSeconds(10)));
        Assert.Null(wrong);
        Assert.True(rounds > 100 && screen.Told > 100 && screen.Moved > 100 && screen.Bursts > 0, $"{rounds} {screen.Told} {screen.Moved} {screen.Bursts}");
        air.End();
        wind.End();
        skin.End();
        Assert.Empty(screen.Runs);
        Assert.Equal(0, screen.Odd);        // nothing was ended twice, and no picture was half of one and half of another
    }
}
