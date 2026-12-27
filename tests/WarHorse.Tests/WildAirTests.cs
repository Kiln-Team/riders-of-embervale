// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The air round a dragon nobody rides: the same marks, out of her own clips and her own way.</summary>
public sealed class WildAirTests
{
    private const double Dt = 1 / 30.0;

    /// <summary>A whole visit to somebody who stands still, over flat land at height 0.</summary>
    private sealed class Visit : IDragonHost
    {
        internal readonly DragonMind Mind;
        internal readonly WildMoments Moments = new();
        internal Vector3 At;
        internal DragonStep Now;
        internal OwnOver? Flies;
        private readonly DragonVisitor[] _players = [new(new EntityId(1), "p1", default)];

        internal Visit()
        {
            // The first dice that are meant for a player (as in DragonMindTests).
            ulong seed = 1;
            while (new WildDice(seed).Share() >= DragonNumbers.HuntsPlayers) seed++;
            var rules = new DragonRules();
            Mind = new(new DragonBook(new(), 5), () => rules, this, 1, seed);
            At = Mind.Start(0, _players);
        }

        public IReadOnlyList<DragonCreature> Creatures(Vector3 middle, double within) => [];
        public float? Ground(Vector3 place) => 0;
        public bool? Clear(Vector3 from, Vector3 to) => true;

        internal void Step()
        {
            float Feet(Quaternion attitude) => At.Y - Vector3.Transform(DragonNumbers.Turns, attitude).Y;
            Now = Mind.Step(Dt, At, Feet(Now.Clip is null ? Quaternion.Identity : Now.Order.Attitude), 1, _players);
            var feet = At - Vector3.Transform(DragonNumbers.Turns, Now.Order.Attitude);
            Flies = Moments.Step(Dt, Now, new(feet.X, feet.Y, feet.Z), feet.Y, 1);
            At += Now.Order.Velocity * (float)Dt;
        }
    }

    [Fact]
    public void EveryClipSheFliesInIsKnownByItsState()
    {
        DragonClip[] falls = [DragonClips.FallIn, DragonClips.Fall, DragonClips.Crash, DragonClips.Dead, DragonClips.CrashLow, DragonClips.DeadLow];
        foreach (var clip in DragonClips.All)
        {
            var shown = OwnAirClips.Shown(PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, clip.Shown)));
            if (falls.Contains(clip)) Assert.Null(shown);
            else Assert.Equal((clip.Name, true, false), (shown!.Value.Clip.Name, shown.Value.Clip.Wild, shown.Value.GoesOn));
        }
        // While she is tamed, out of the steep beat too.
        foreach (var act in new[] { "roll_left", "roll_right", "stop", "surge", "rise" })
            Assert.All(new[] { act, act + "_hard" }, name => Assert.Equal(act, OwnAirClips.Shown(PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, name)))?.Clip.Name));
        // Those under a rider's hand are what they were.
        Assert.All(OwnAirClips.All.Where(c => c.Name.StartsWith("ride_", StringComparison.Ordinal) || c.Name.StartsWith("burn_", StringComparison.Ordinal)), c => Assert.False(c.Wild));
    }

    [Fact]
    public void HerWingsComeInOnTheWayIntoADiveAndCatchHerOnTheWayOut()
    {
        foreach (var (into, dive, outOf, shuts) in new[] { ("dive_in_right", "dive_fire", "pull_out_fire", 0), ("plunge_in_right", "plunge_fire", "plunge_out_fire", 1) })
        {
            var (moments, tucks, shut, opens) = (new OwnMoments(), 0, 0, new List<(double At, double Hard)>());
            Fly("glide", 2, 28, 0);
            Fly(into, 4.9, 46, -35);
            Assert.InRange(moments.Cone, 0, 0.1);
            Fly(dive, 2, 62, -40);
            Assert.InRange(moments.Cone, 0.7, 1);                                                      // all of it with her fire too: nobody aims there
            Assert.Empty(opens);
            Fly(outOf, 6.7, 55, 15);
            Assert.Equal((1, shuts), (tucks, shut));
            var (at, hard) = Assert.Single(opens);
            Assert.InRange(at - OwnAirClips.Of(outOf)!.Opens, 0, 0.05);
            Assert.InRange(hard, 0.8, 1);
            Assert.Equal(1, moments.Clear);

            void Fly(string name, double seconds, double speed, double path)
            {
                for (var at = 0.0; at < seconds; at += Dt)
                {
                    moments.Step(Dt, new(OwnAirClips.Of(name), at, speed, path, 0, 1));
                    (tucks, shut) = (tucks + (moments.Tucks ? 1 : 0), shut + (moments.Shuts ? 1 : 0));
                    if (moments.Opens > 0) opens.Add((at, moments.Opens));
                }
            }
        }
    }

    [Fact]
    public void AVisitTearsTheGroundWhereSheDivesAndNowhereElse()
    {
        var visit = new Visit();
        List<(DragonMood Mood, double Feet)> stirred = [];
        var (opens, lowest) = (0, double.MaxValue);
        for (var t = 0.0; t < 400 && visit.Mind.End is null; t += Dt)
        {
            visit.Step();
            if (visit.Flies is not { } now) continue;
            lowest = Math.Min(lowest, now.Height!.Value);
            if (now.Moments.Low >= OwnWash.Least) stirred.Add((visit.Mind.Mood, now.Height!.Value));
            if (now.Moments.Opens > 0) opens++;
        }
        Assert.NotNull(visit.Mind.End);
        Assert.NotEmpty(stirred);
        Assert.All(stirred, s => Assert.True(s.Mood is DragonMood.Dives or DragonMood.Climbs, $"{s.Mood} at {s.Feet:0} m"));
        Assert.InRange(lowest, 5, 12);
        Assert.Equal(1, opens);
    }

    /// <summary>Whoever she dives at sees the ground that burns: from her fire on until it is out there is little dust, and all of it where she only flies low.</summary>
    [Fact]
    public void WhereItBurnsHerDustIsThin()
    {
        var visit = new Visit();
        var (fire, until, low) = (false, double.NegativeInfinity, 0);
        for (var t = 0.0; t < 400 && visit.Mind.End is null; t += Dt)
        {
            visit.Step();
            fire = visit.Now.Moments.Contains(DragonMoment.Breathes) || fire && !visit.Now.Moments.Contains(DragonMoment.StopsBreathing);
            if (fire) until = t + DragonNumbers.StripBurns - 0.5;
            if (visit.Flies is not { } now || now.Moments.Low < OwnWash.Least || t > until) continue;
            low++;
            Assert.InRange(now.Leaves, 0, 0.4);
        }
        Assert.True(low > 20, $"{low} steps");
        var moments = new WildMoments();
        for (var t = 0.0; t < 2; t += Dt) Assert.Equal(1, moments.Step(Dt, new(new(new(0, 0, 40), Quaternion.Identity, 0, 0), DragonClips.Glide, false, 0, 0, 0, [], []), default, 8, 1)!.Value.Leaves);
    }

    [Fact]
    public void OnItsFeetAndAsItFallsNothingOfItIsInTheAir()
    {
        var moments = new WildMoments();
        DragonStep Shows(DragonClip clip) => new(new(new(0, 0, 40), Quaternion.Identity, 0, 0), clip, false, 0, 0, 0, [], []);
        for (var t = 0.0; t < 2; t += Dt) Assert.NotNull(moments.Step(Dt, Shows(DragonClips.Glide), default, 8, 1));
        Assert.Null(moments.Step(Dt, Shows(DragonClips.Fall), default, 8, 1));
        Assert.Null(moments.Step(Dt, Shows(DragonClips.Dead), default, 0, 1));
        // In the trap, under the net and as she lies dazed.
        Assert.All(new[] { HuntClips.Flares, HuntClips.Stands, HuntClips.Eats, HuntClips.Listens, HuntClips.Struggles, HuntClips.Tears, HuntClips.DazedIn, HuntClips.Dazed, HuntClips.DazedOut, HuntClips.RoarsThere, HuntClips.Leap.Off, HuntClips.Pounce.Off, HuntClips.LeapLand },
            clip => Assert.Null(moments.Step(Dt, Shows(clip), default, 0, 1)));
    }
}
