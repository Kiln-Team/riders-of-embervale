// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The wind around a flying pegasus on a player's screen: <see cref="AirMotion"/>, <see cref="WindMarks"/>, <see cref="AirWind"/>.</summary>
public sealed class AirRushTests
{
    private static readonly AirLooks AirLooks = Mounts.Find("pegasus")!.Air!.Looks;
    private static readonly WindMarks Wind = Mounts.Find("pegasus")!.Air!.Marks.Wind!;
    private const double Frame = 1 / 60.0;
    private static readonly Vector3 Left = new(-3.3f, 1.9f, 0), Right = new(3.3f, 1.9f, 0);

    private sealed class Player : IWindPlayer
    {
        internal readonly Dictionary<uint, (string Cue, float Volume)> Loops = [];
        internal readonly List<string> Begun = [];
        internal bool Mute;
        private uint _next;

        public SoundHandle Begin(string cue, float volume)
        {
            Begun.Add(cue);
            if (Mute) return SoundHandle.None;
            Loops[++_next] = (cue, volume);
            return new(_next);
        }
        public bool Plays(SoundHandle loop) => Loops.ContainsKey(loop.Value);
        public void Turn(SoundHandle loop, float volume, TimeSpan within) => Loops[loop.Value] = (Loops[loop.Value].Cue, volume);
        public void End(SoundHandle loop, TimeSpan within) => Loops.Remove(loop.Value);
        internal float Of(string cue) => Loops.Values.Where(l => l.Cue == cue).Select(l => l.Volume).DefaultIfEmpty(0).Single();
    }

    private static void Pass(AirWind wind, double seconds, ref double now, double speed, double volume = 1, double tips = 0)
    {
        for (var end = now + seconds; now < end; now += 1 / 30.0) wind.Step(1 / 30.0, now, Wind.Of(speed, tips), volume);
    }

    [Fact]
    public void TheSpeedIsWhatTheScreenDraws()
    {
        var motion = new AirMotion();
        // Frames come a little early and late, and one is asked for twice.
        for (var i = 0; i < 120; i++)
        {
            var t = i * Frame + 0.002 * Math.Sin(i * 2.4);
            motion.Step(8000 + 30 * t, 300 - 10 * t, -4000, Left, Right, AirLook.Glide, 50 + t);
            motion.Step(8000 + 30 * t, 300 - 10 * t, -4000, Left, Right, AirLook.Glide, 50 + t);
        }
        Assert.InRange(motion.Speed, 31, 32.3);          // 31.6: 30 ahead and 10 down
        Assert.InRange(motion.Tips, 31, 32.3);
    }

    [Fact]
    public void AWingThatBeatsOrRollsIsFasterThanTheBody()
    {
        var motion = new AirMotion();
        var fastest = 0.0;
        for (var i = 0; i < 90; i++)
        {
            var t = i * Frame;
            var up = (float)Math.Sin(t * 2 * Math.PI / 0.6) * 1.6f;
            motion.Step(0, 0, 14 * t, Left + new Vector3(0, up, 0), Right + new Vector3(0, up, 0), AirLook.Flap, t);
            if (i > 40) fastest = Math.Max(fastest, motion.Tips);
        }
        Assert.InRange(motion.Speed, 13.8, 14.2);
        Assert.InRange(fastest, 17, 22);
    }

    [Fact]
    public void WhereItWasMovedToItBeginsAnew()
    {
        var motion = new AirMotion();
        for (var i = 0; i < 60; i++) motion.Step(0, 0, 20 * i * Frame, Left, Right, AirLook.Glide, i * Frame);
        motion.Step(500, 0, 0, Left, Right, AirLook.Glide, 1);
        Assert.Equal(0, motion.Speed);
        for (var i = 61; i < 120; i++) motion.Step(500, 0, 20 * i * Frame, Left, Right, AirLook.Glide, i * Frame);
        motion.Step(500, 0, 41, Left, Right, AirLook.Glide, 5);         // it was out of sight
        Assert.Equal(0, motion.Speed);
    }

    [Fact]
    public void TheWindGrowsWithTheSpeed()
    {
        Assert.Equal(new WindLevels(0, 0), Wind.Of(0, 12));       // hovering: the wings alone make none
        Assert.Equal(new WindLevels(1, 1), Wind.Of(45, 45));
        Assert.Equal(new WindLevels(1, 1), Wind.Of(70, 90));
        var last = new WindLevels(0, 0);
        for (var v = 1.0; v <= 45; v++)
        {
            var now = Wind.Of(v, v);
            Assert.True(now.Rush >= last.Rush && now.Roar >= last.Roar && now.Rush - last.Rush < 0.05 && now.Roar - last.Roar < 0.06, $"{v} m/s");
            last = now;
        }
        // The bright one is for the dive: in a calm glide there is only the deep one.
        Assert.Equal(0, Wind.Of(14, 14).Roar);
        Assert.InRange(Wind.Of(14, 14).Rush, 0.2, 0.35);
        // A hard beat at 20 m/s has tips of 41 m/s: a gust, and less than the dive.
        Assert.InRange(Wind.Of(20, 41).Roar, 0.15, 0.4);
        Assert.Equal(1, Wind.Closeness(12));
        Assert.Equal(0, Wind.Closeness(60));
    }

    [Fact]
    public void TheLoopsBeginOnceFollowTheSpeedAndEnd()
    {
        var (player, now) = (new Player(), 10.0);
        var wind = new AirWind(player, Wind.Rush, Wind.Roar);
        Assert.True(wind.Silent);
        Pass(wind, 1, ref now, 3);
        Assert.Empty(player.Begun);

        Pass(wind, 3, ref now, 14, tips: 14);
        Assert.Equal([Wind.Rush!], player.Begun);
        var calm = player.Of(Wind.Rush!);
        Assert.InRange(calm, 0.2, 0.35);

        Pass(wind, 3, ref now, 45, tips: 45);
        Assert.Equal([Wind.Rush!, Wind.Roar!], player.Begun);
        Assert.InRange(player.Of(Wind.Rush!), 0.97, 1);
        Assert.InRange(player.Of(Wind.Roar!), 0.97, 1);

        Pass(wind, 3, ref now, 14, tips: 14);
        Assert.InRange(player.Of(Wind.Rush!), calm - 0.02, calm + 0.02);
        Assert.Equal(0, player.Of(Wind.Roar!));

        Pass(wind, 4, ref now, 0);
        Assert.Empty(player.Loops);
        Assert.True(wind.Silent);
        Assert.Equal(2, player.Begun.Count);
    }

    [Fact]
    public void ItSwellsWithinAMomentAndNeverJumps()
    {
        var (player, now, last) = (new Player(), 0.0, 0f);
        var wind = new AirWind(player, Wind.Rush, Wind.Roar);
        Pass(wind, 2, ref now, 10);
        last = player.Of(Wind.Rush!);
        for (var i = 0; i < 24; i++)
        {
            Pass(wind, 0.03, ref now, 45);
            Assert.InRange(player.Of(Wind.Rush!), last, last + 0.18f);
            last = player.Of(Wind.Rush!);
        }
        Assert.True(last > 0.9);
    }

    [Fact]
    public void ALoopThatEndedByItselfBeginsAgainAndOneThatCannotIsNotAskedForAllTheTime()
    {
        var (player, now) = (new Player(), 0.0);
        var wind = new AirWind(player, Wind.Rush, Wind.Roar);
        Pass(wind, 2, ref now, 14);
        player.Loops.Clear();                             // the world ended, and there is another
        Pass(wind, 5, ref now, 14);
        Assert.Equal(2, player.Begun.Count);
        Assert.Single(player.Loops);

        var deaf = new Player { Mute = true };
        wind = new AirWind(deaf, Wind.Rush, Wind.Roar);
        Pass(wind, 10, ref now, 14);
        Assert.InRange(deaf.Begun.Count, 2, 6);
    }

    [Fact]
    public void TheServersVolumeCountsAndOffIsSilent()
    {
        var (player, now) = (new Player(), 0.0);
        var wind = new AirWind(player, Wind.Rush, Wind.Roar);
        Pass(wind, 3, ref now, 45, volume: 0.5, tips: 45);
        Assert.InRange(player.Of(Wind.Rush!), 0.48, 0.5);
        Pass(wind, 4, ref now, 45, volume: 0, tips: 45);
        Assert.Empty(player.Loops);
        Pass(wind, 1, ref now, 45);
        Assert.NotEmpty(player.Loops);
        wind.End();
        Assert.Empty(player.Loops);
    }

    [Fact]
    public void OnlyALookOfTheFlightIsOne()
    {
        Assert.All(AirLooks.All, look => Assert.Equal(look, AirLooks.Shown(AirLooks.Of(look).Id)));
        Assert.Null(AirLooks.Shown(HorseClips.IdOf(Legs.Leap)));
        Assert.Null(AirLooks.Shown(0));
    }

    [Fact]
    public void ARiddenHorseIsKnownToFlyByItsLook()
    {
        var horse = new RiderLeans.Horse();
        horse.Take(0.5, 12, AirLooks.Of(AirLook.Stoop).Id, 3);
        Assert.Equal(AirLook.Stoop, AirLooks.Shown(horse.State));
        horse.Take(0.5, 12, HorseClips.IdOf(Legs.Leap), 3.1);
        Assert.Null(AirLooks.Shown(horse.State));
    }
}
