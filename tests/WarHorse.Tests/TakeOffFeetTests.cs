// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// Her hind feet as she goes up: the clips say how her legs go, and the mod how her body does. Only both together say when a foot leaves the ground, and whether it stands on it until then. So each clip is read from its file here
/// and put on the way she really takes, as it is on somebody's screen.
/// </summary>
public sealed class TakeOffFeetTests(ITestOutputHelper output)
{
    /// <summary>A foot is off the ground once the lowest claw of it is so many metres higher than it stood, and stays so.</summary>
    private const float Off = 0.04f;

    /// <summary>One moment of it: seconds since she began to crouch, the feet of her body and how it is turned, and what she plays.</summary>
    private readonly record struct Seen(double At, Vector3 Feet, Quaternion Attitude, string Clip, double In);

    /// <summary>What her two hind feet do. Seconds since she began to crouch, and metres.</summary>
    /// <param name="Sinks">So far the lowest claw goes below where it stood.</param>
    /// <param name="Slides">So far one that stands goes over the ground.</param>
    internal readonly record struct Feet(double Left, double Right, float Sinks, double SinksAt, float Slides, double SlidesAt)
    {
        internal double First => Math.Min(Left, Right);
        public override string ToString() => FormattableString.Invariant($"left foot off at {Left:0.000}, right at {Right:0.000}; sinks {Sinks * 100:0.0} cm at {SinksAt:0.00}, slides {Slides * 100:0.0} cm at {SlidesAt:0.00}");
    }

    private static readonly Dictionary<string, DragonFilesTests.Skeleton> s_files = [];
    private static DragonFilesTests.Skeleton File(string name)
    {
        lock (s_files) return s_files.TryGetValue(name, out var file) ? file : s_files[name] = new(Path.Combine(AssetAndProjectTests.RepoRoot, "models", "sized", $"dragon-{name}-clips.glb"));
    }

    private static Feet Reads(string file, IReadOnlyList<Seen> way)
    {
        var claws = new Dictionary<char, List<Vector3[]>> { ['L'] = [], ['R'] = [] };
        foreach (var seen in way)
        {
            var places = File(file).Places(seen.Clip, seen.In + 1e-4);
            foreach (var (side, all) in claws)
                // The game's X is the file's the other way round.
                all.Add([.. from toe in (int[])[1, 2, 3, 4] from part in (int[])[1, 3] select seen.Feet + Vector3.Transform(places[$"toe{toe}_{part}_{side}"] * new Vector3(-1, 1, 1), seen.Attitude)]);
        }
        var (left, sinks, sinksAt, slides, slidesAt) = (new Dictionary<char, double>(), 0f, 0.0, 0f, 0.0);
        foreach (var (side, all) in claws)
        {
            float High(int i) => all[i].Min(static c => c.Y) - all[0].Min(static c => c.Y);
            var last = Enumerable.Range(0, all.Count).Last(i => High(i) < Off);
            left[side] = last + 1 < all.Count ? way[last + 1].At : double.PositiveInfinity;
            for (var i = 0; i < all.Count; i++)
            {
                if (-High(i) > sinks) (sinks, sinksAt) = (-High(i), way[i].At);
                // The ball of the middle toe, for the claws may turn on it.
                if (i <= last && (all[i][2] - all[0][2]) with { Y = 0 } is var goes && goes.Length() > slides) (slides, slidesAt) = (goes.Length(), way[i].At);
            }
        }
        return new(left['L'], left['R'], sinks, sinksAt, slides, slidesAt);
    }

    // Finer than a server's steps, for in a leap she goes up eight metres a second and one of those would be a quarter of a metre; but not so fine that she turns faster than she may (HuntWay.Hangs goes a fiftieth of the way in each step at least).
    private const float Fine = 1 / 120f;
    private const int Of = 2;

    /// <summary>The wild one on her feet, and then what somebody wants of her, looked at so long.</summary>
    private static Feet OnHerWay(string file, Action<HuntWay> goes, Func<HuntWay, (string Clip, double In)?> shows)
    {
        var way = new HuntWay(Vector3.UnitZ, 0, new(0, 0, 26), Quaternion.Identity);
        var (at, turned, sent) = (new Vector3(0, (float)HuntNumbers.Height, -110), Quaternion.Identity, new DragonOrder(new(0, 0, 26), Quaternion.Identity, 0, 0));
        // As Kiln does it: an order is carried out in the step after the one it is given in.
        void Go(float step)
        {
            var order = way.Step(step, at, null);
            at += sent.Velocity * step;
            (turned, sent) = (sent.Attitude, order);
        }
        for (var pulls = 10f; !way.TryStrike(at, pulls); pulls += 0.5f) { Assert.True(pulls < 60); Go(1 / 60f); }
        while (way.Part != HuntPart.Stands) Go(1 / 60f);
        for (var i = 0; i < 180; i++) Go(1 / 60f);
        goes(way);
        List<Seen> seen = [];
        for (var i = 0; ; i++)
        {
            Go(Fine);
            if (shows(way) is not { } now) break;
            if (i % Of == 0) seen.Add(new(i * (double)Fine, at - Vector3.Transform(DragonNumbers.Turns, turned), turned, now.Clip, now.In));
        }
        return Reads(file, seen);
    }

    private static Feet Wild() => OnHerWay("ground", static way => way.TakeOff(), static way => way.Part == HuntPart.Crouches ? (HuntClips.Crouches.Name, way.In) : way.In < 1.1 ? (HuntClips.Rises.Name, way.In) : null);

    /// <summary>One of her leaps, 14 m ahead.</summary>
    private static Feet Leaps(string file, HuntSpring spring) => OnHerWay(file, way => way.Leaps(way.Feet + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(way.Yaw)) * 14, way.Yaw, spring),
        way => way.Part == HuntPart.Leaps && way.In < spring.Off.Seconds - 0.02 ? (spring.Off.Name, Math.Max(0, way.In - Fine)) : null);

    /// <summary>A dragon of somebody's own, with them on her back.</summary>
    private static Feet Ridden()
    {
        var game = OwnGroundTests.Riding();
        game.Hold(0, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold(1).Run(8, () => game.Ride.Feet!.Clip == OwnGround.RiddenTakesOff);
        game.Step = Fine;
        var (began, i) = (game.Clock - game.Ride.Feet!.At, 0);
        List<Seen> way = [];
        game.Run(1.4, () =>
        {
            if (game.Ride.Phase != OwnPhase.Stands) return true;
            if (i++ % Of == 0) way.Add(new(game.Clock - began, game.Dragon.Feet, game.Dragon.Attitude, game.Ride.Feet!.Clip.Name, game.Ride.Feet.At));
            return false;
        });
        return Reads("ride", way);
    }

    /// <summary>Seconds after her clip has begun to rise at which dust, wind and shake of it come, on a server of such steps.</summary>
    private static double Told(double step)
    {
        var (hunt, _) = HuntAirTests.Up(3, 1, step);
        hunt.Until(h => h.Played.Any(p => p.Clip == HuntClips.Rises), 20);
        var began = hunt.Played[^1].At;
        hunt.For(1.2);
        return hunt.Signs.Last(s => s.Sign.What == DragonDoes.TakesOff).At - began;
    }

    /// <summary>The leaps and the rise on somebody's own dragon were once drawn against a lift a third too fast: the feet let go early and went 12 to 19 cm into the ground.</summary>
    [Theory]
    [InlineData("wild")]
    [InlineData("ridden")]
    [InlineData("leap")]
    [InlineData("pounce")]
    public void SheStandsOnTheGroundUntilAFootLeavesIt(string start)
    {
        var feet = start switch { "wild" => Wild(), "ridden" => Ridden(), "leap" => Leaps("ground", HuntClips.Leap), _ => Leaps("fight", HuntClips.Pounce) };
        output.WriteLine($"{start}: {feet}");
        Assert.True(feet.Sinks < 0.04f, $"{start}: {feet}");
        Assert.True(double.IsFinite(feet.Left) && double.IsFinite(feet.Right), $"{start}: {feet}");
        // One foot after the other, never both in step.
        Assert.True(Math.Abs(feet.Left - feet.Right) > 0.01, $"{start}: {feet}");
    }

    /// <summary>Dust, wind and shake of it come just before the first foot leaves the ground, read from the clip as it is now.</summary>
    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 30.0)]
    [InlineData(0.05)]
    public void TheDustComesAsHerFirstFootLeaves(double step)
    {
        var before = Wild().First - HuntNumbers.Crouches - Told(step);
        output.WriteLine(FormattableString.Invariant($"{before:0.000} s before the first foot, at {1 / step:0} steps a second"));
        Assert.InRange(before, 0.04, 0.12);
    }
}
