// SPDX-License-Identifier: MIT
// What a rider feels of her flight: pushes through their view, where it hangs, and what her body does on top of her clips. On the same game as the flights (OwnRideTests.cs).
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnFeelTests(ITestOutputHelper output)
{
    private const double Tick = 1 / 30.0;
    private static readonly AirCamera Full = OwnCamera.Full;
    /// <summary>All of hers: only a wild pegasus falls away from under whoever sits on it.</summary>
    private static readonly AirPush[] All = [.. Enum.GetValues<AirPush>().Except([AirPush.None, AirPush.Stays, AirPush.Falls])];

    // ------------------------------------------------------------------------------------------------- the numbers of the view

    /// <summary>The faster, the farther back and the wider; and in a dive it comes in close behind her, whatever her speed, and opens wider still. It trembles only near her fastest.</summary>
    [Fact]
    public void TheViewFallsBackWithHerSpeedAndComesInCloseInADive()
    {
        var flies = Full.BySpeed.Where(v => v.Speed <= OwnNumbers.Boosts).ToList();
        var falls = Full.BySpeed.SkipWhile(v => v.Speed < OwnNumbers.Boosts).ToList();
        Assert.True(flies.Count + falls.Count - 1 == Full.BySpeed.Length && Full.BySpeed.Length is >= 2 and <= 16);
        Assert.All(Full.BySpeed.Zip(Full.BySpeed.Skip(1)), pair => Assert.True(pair.First.Speed < pair.Second.Speed && pair.First.Opens < pair.Second.Opens && pair.First.Trembles <= pair.Second.Trembles));
        Assert.All(flies.Zip(flies.Skip(1)), pair => Assert.True(pair.First.Back < pair.Second.Back));
        Assert.All(Full.BySpeed, v => Assert.True(v.Back + Full.Hangs.Dive.Back < Full.At(OwnNumbers.Glides).Back - 1, $"{v.Speed}"));
        Assert.Equal(OwnNumbers.Fastest, Full.BySpeed[^1].Speed);
        // She races at her boost for minutes, so that alone doesn't make it tremble: only a dive does, and in full from 65 on.
        Assert.Equal(0, Full.At(OwnNumbers.Boosts).Trembles);
        Assert.InRange(Full.At(OwnNumbers.Boosts + 4).Trembles, 0.005, 0.03);
        Assert.True(Full.At(65).Trembles > 0.7 * Full.BySpeed[^1].Trembles);
        // Farther than the wild ride's as she flies, and nearer in the dive: but never so near that she fills the picture.
        for (var speed = 20.0; speed <= OwnNumbers.Boosts; speed++) Assert.True(Full.At(speed).Back > DragonShots.Air.At(speed).Back && Full.At(speed).Opens > DragonShots.Air.At(speed).Opens, $"{speed} m/s");
        Assert.InRange(DragonShots.Steers.Away + Full.At(OwnNumbers.Glides).Back + Full.Hangs.Dive.Back, 8, 12);
        Assert.InRange(DragonShots.Steers.Opens + Full.BySpeed[^1].Opens, 80, 95);
    }

    /// <summary>Twenty tons: everything she does goes through it, takes its time and fades slower than it comes. A blow is the only quick one, and her feet on the ground.</summary>
    [Fact]
    public void EveryPushIsHeavyAndSlow()
    {
        foreach (var push in All)
        {
            var kick = Full.Of(push);
            Assert.InRange(new Vector2((float)kick.Up, (float)kick.Back).Length(), 0.8f, 4);
            Assert.True(kick.Falls > 1.5 * kick.Rises, $"{push}");
            Assert.True(push is AirPush.Hits or AirPush.Lands ? kick.Rises < 0.2 : kick.Rises >= 0.35, $"{push}");
        }
        // The pull-out is the big one, and a stroke is over before the next one comes.
        Assert.Equal(Full.Opening.Up, All.Min(p => Full.Of(p).Up));
        Assert.True(Full.Beat.Rises + Full.Beat.Falls < 1.75);
    }

    /// <summary>Whoever wants it calm, or not at all, gets none of it, and the wild ride has the view it had.</summary>
    [Fact]
    public void CalmAndOffHaveNoneOfIt()
    {
        Assert.Null(OwnCamera.Of(FlightFeel.Off));
        foreach (var view in new[] { OwnCamera.Of(FlightFeel.Calm)!, DragonShots.Air })
        {
            Assert.Equal((default, default), (view.Hangs, view.Knock));
            Assert.All([AirPush.Beats, AirPush.TakesOff, AirPush.Lands, AirPush.Opens, AirPush.Tops, AirPush.Brakes, AirPush.Stays], push => Assert.Equal(default, view.Of(push)));
        }
        Assert.All(All, push => Assert.Equal(default, OwnCamera.Calm.Of(push)));
    }

    /// <summary>A push every so often that rises and falls in as long is one steady place, come to and left softly.</summary>
    [Fact]
    public void WhereItHangsIsASmoothCurve()
    {
        var kick = Full.Hangs.Of(new(1));
        Assert.Equal((OwnCamera.HangsEvery, OwnCamera.HangsEvery), (kick.Rises, kick.Falls));
        // Leaned to the right it stands to the left, outside of the turn; and the other way round.
        Assert.True(kick.Side < 0 && Full.Hangs.Of(new(-1)).Side == -kick.Side && kick is { Up: 0, Back: 0 });
        Assert.Equal(new Vector3((float)kick.Side, 0, 0), LiveAirCamera.Way(kick));
        // Up a climb it hangs back and low, so that they look up past her; in a dive above her back.
        Assert.True(Full.Hangs.Of(new(0, Climb: 1)) is { Up: < -1, Back: > 1 } && Full.Hangs.Of(new(0, Dive: 1)) is { Up: > 1, Back: < -1 });
        // And close over the ground it goes down to it.
        Assert.True(Full.Hangs.Of(new(0, Low: 1)) is { Up: < -1, Back: 0, Side: 0 });
        double At(double t) => Enumerable.Range(0, 5).Sum(k => Part(t - k * kick.Rises, kick));
        var (was, quickest) = (0.0, 0.0);
        for (var t = 0.0; t < 7; t += Tick)
        {
            if (t >= kick.Rises && t <= 5 * kick.Rises) Assert.Equal(1, At(t), 6);
            (was, quickest) = (At(t), Math.Max(quickest, Math.Abs(At(t) - was) / Tick));
        }
        Assert.Equal(0, was, 6);
        Assert.True(quickest < 1.6 / kick.Rises);
    }

    /// <summary>How much of a push is there, as Kiln gives it to a view: up and down on the same soft curve.</summary>
    private static double Part(double t, in AirKick kick)
    {
        if (t < 0 || t >= kick.Rises + kick.Falls) return 0;
        var x = t < kick.Rises ? t / kick.Rises : 1 - (t - kick.Rises) / kick.Falls;
        return x * x * (3 - 2 * x);
    }

    // ------------------------------------------------------------------------------------------------------------ when they come

    /// <summary>One push for each stroke, and it is there as her wings press hardest.</summary>
    [Theory]
    [InlineData("ride_beat"), InlineData("ride_drive"), InlineData("ride_race"), InlineData("ride_hover")]
    public void EachStrokeOnce(string name)
    {
        var (clip, feel, came) = (OwnAirClips.Of(name)!, new OwnFeel(), new List<double>());
        for (var at = 0.0; at < 4 * clip.Seconds; at += Tick)
        {
            feel.Step(Tick, new(clip, at, 40, 0, 0, 1), at == 0);
            foreach (var (push, share) in feel.Pushes)
            {
                Assert.Equal((AirPush.Beats, clip.Hard), (push, share));
                came.Add(at + Full.Beat.Rises);
            }
        }
        var strokes = Enumerable.Range(0, 5).SelectMany(k => clip.Pushes.Select(p => p + k * clip.Seconds)).Where(t => t < 4 * clip.Seconds + Full.Beat.Rises - Tick).ToList();
        Assert.Equal(strokes.Count, came.Count);
        Assert.All(strokes.Zip(came), pair => Assert.InRange(pair.Second - pair.First, -1e-6, Tick + 1e-6));
    }

    private static FakeOwn Flown(params (double For, float Forward, PlayerInputButtons Keys, double Yaw, double Pitch, double Mouse)[] plan) => Flown(_ => { }, plan);

    private static FakeOwn Flown(Action<FakeOwn> each, (double For, float Forward, PlayerInputButtons Keys, double Yaw, double Pitch, double Mouse)[] plan)
    {
        var game = FakeOwn.Flying();
        game.High = (_, _) => -5000;
        game.Run(3);
        game.Pushed.Clear();
        game.Hung.Clear();
        game.Knocked.Clear();
        game.Dragon.Clips.Clear();
        var (yaw, pitch) = (game.Yaw, game.Pitch);
        foreach (var p in plan)
        {
            game.Hold(p.Forward, 0, p.Keys);
            for (var at = 0.0; at < p.For; at += game.Step)
            {
                var u = Wings.Smooth(at / p.Mouse);
                (game.Yaw, game.Pitch) = (yaw + (p.Yaw - yaw) * u, pitch + (p.Pitch - pitch) * u);
                game.Run(game.Step);
                each(game);
            }
            (yaw, pitch) = (p.Yaw, p.Pitch);
        }
        return game;
    }

    private const double Level = Wings.LevelLook;
    private const PlayerInputButtons Boost = PlayerInputButtons.Sprint;

    /// <summary>Down, and up again as a hand does it: she is out of a plunge in a moment, and from shut her wings slam open. They stay bent as long as they hold her, and her rider's view sinks under it once.</summary>
    [Theory]
    [InlineData(0.15), InlineData(0.35), InlineData(0.6), InlineData(1)]
    public void OutOfAPlungeHerWingsSlamOpen(double mouse)
    {
        var game = Flown((3, 0, 0, 0, Level, 1), (6, 0, 0, 0, -65, 0.6), (4, 0, 0, 0, 12, mouse));
        output.WriteLine(string.Join(" ", game.Dragon.Clips));
        var from = game.Dragon.Clips.IndexOf("ride_plunge");
        Assert.True(from > 0);
        Assert.Equal("ride_burst", game.Dragon.Clips[from + 1]);
        Assert.DoesNotContain("ride_unfold", game.Dragon.Clips);
        var opens = Assert.Single(game.Pushed, p => p.Push == AirPush.Opens);
        Assert.InRange(opens.Share, 0.6, 1);
        // The view goes down after her with the dive, not only when it is fast, and is back behind her soon after it.
        Assert.InRange(game.Hung.First(h => h.How.Dive > 0.6).At - game.Hung.First(h => h.How.Dive > 0).At, 0, 2.1);
        Assert.True(game.Hung.Count(h => h.How.Dive > 0.9) >= 3);
        Assert.DoesNotContain(game.Hung, h => h.How.Dive > 0.1 && h.At > opens.At + 0.1);
    }

    /// <summary>Where their eye is as she flies, by the view's own numbers and the point ahead of her that it turns about; only what comes by her speed is here at once and not eased.</summary>
    private sealed class Eyes
    {
        private readonly List<(double At, Vector3 F, Vector3 Up, Quaternion Attitude, double Speed, Vector3 Ahead)> _steps = [];
        private Vector3 _ahead, _moves;

        internal void Step(FakeOwn g)
        {
            var (yaw, pitch) = (g.Yaw * Math.PI / 180, g.Pitch * Math.PI / 180);
            Vector3 f = new((float)(Math.Sin(yaw) * Math.Cos(pitch)), (float)Math.Sin(pitch), (float)(Math.Cos(yaw) * Math.Cos(pitch))), right = new((float)Math.Cos(yaw), 0, -(float)Math.Sin(yaw));
            // As Kiln eases it: a spring that is there without going past it.
            var flies = g.Dragon.Told!.Value.Velocity;
            var (stiff, to) = ((float)(4.744 / Full.Leads.Ease), flies * (float)Math.Min(Full.Leads.Seconds, Full.Leads.Most / Math.Max(flies.Length(), 1e-6)));
            _moves += ((to - _ahead) * stiff * stiff - 2 * stiff * _moves) * (float)g.Step;
            _ahead += _moves * (float)g.Step;
            _steps.Add((g.Clock, f, Vector3.Cross(f, right), g.Dragon.Told!.Value.Attitude, g.Ride.Way!.Speed, _ahead));
        }

        /// <summary>Degrees it is over the plane of her back, and where she is in the picture: -1 is its lower edge.</summary>
        internal IEnumerable<(double At, double Over, double Place)> Seen(FakeOwn game, double from, Func<AirPush, bool> without, bool bare = false)
        {
            List<(double At, AirKick Kick)> kicks = bare ? [] : [.. game.Pushed.Where(p => !without(p.Push)).Select(p => (p.At + p.After, Full.Of(p.Push).Of(p.Share))), .. game.Hung.Select(h => (h.At, Full.Hangs.Of(h.How)))];
            foreach (var s in _steps.Where(s => s.At >= from))
            {
                var (up, back) = (kicks.Sum(k => k.Kick.Up * Part(s.At - k.At, k.Kick)), kicks.Sum(k => k.Kick.Back * Part(s.At - k.At, k.Kick)));
                var off = new Vector3(0, DragonShots.Steers.Up, 0) + s.Ahead - s.F * (float)(DragonShots.Steers.Away + Full.At(s.Speed).Back + back) + s.Up * (float)up;
                yield return (s.At, Math.Asin(Vector3.Dot(Vector3.Normalize(off), Vector3.Transform(Vector3.UnitY, s.Attitude))) * 180 / Math.PI,
                    Math.Atan2(-Vector3.Dot(off, s.Up), -Vector3.Dot(off, s.F)) * 180 / Math.PI / ((DragonShots.Steers.Opens + Full.At(s.Speed).Opens) / 2));
            }
        }
    }

    /// <summary>
    /// She flies close over the land or a lake and brakes until she stands in the air, while a hand on the mouse keeps her at that height; or they only look up. The view hangs low there, and it lets go of that before her nose
    /// falls: they look onto her back all the way, and never at her belly and her tail from below.
    /// </summary>
    [Theory]
    [InlineData(false, "brakes"), InlineData(true, "brakes"), InlineData(false, "looks up"), InlineData(false, "lets go"), InlineData(true, "lands"), InlineData(false, "pulls out"), InlineData(true, "pulls out")]
    public void CloseOverTheGroundTheyNeverSeeHerFromBelow(bool lake, string does)
    {
        const double High = 4;
        var (game, eyes) = (FakeOwn.Flying(), new Eyes());
        if (lake && does != "lands") (game.Lake, game.High) = (30, static (_, _) => FakeOwn.Home.Y + 10);
        double Over() => game.Dragon.At.Y - DragonNumbers.Turns.Y - (game.Lake > 0 ? 30 : 0);
        void Fly(double seconds, Func<double> looks, double mouse)
        {
            var was = game.Pitch;
            for (var at = 0.0; at < seconds && game.Ride.Phase == OwnPhase.Flies; at += game.Step)
            {
                game.Pitch = double.Lerp(was, looks(), Wings.Smooth(at / mouse));
                game.Run(game.Step);
                eyes.Step(game);
            }
        }
        double Keeps() => Level + Math.Clamp(1.2 * (High - Over()) - 1.5 * game.Dragon.Told!.Value.Velocity.Y, -18, 26);
        game.Hold(1);
        Fly(12, () => Over() > 9 ? -21 : Keeps(), 0.5);
        Fly(5, Keeps, 0.3);
        Assert.InRange(Over(), 1.5, 8);
        Assert.True(game.Ride.Way!.Speed > 28, $"{game.Ride.Way.Speed}");
        // Level flight there is as it was: the view hangs low, all of it.
        var steady = game.Clock - 3;
        Assert.True(game.Hung[^1].How.Low > 0.8, $"{game.Hung[^1].How}");
        if (does == "pulls out")
        {
            Fly(9, () => 25, 0.5);
            Fly(8, () => Over() > 45 ? -50 : Level, 0.4);
        }
        var from = game.Clock;
        switch (does)
        {
            case "brakes" or "pulls out": game.Hold(-1); Fly(7, Keeps, 0.8); break;
            case "looks up": Fly(3, () => 25, 0.3); break;
            case "lets go": game.Hold(0); Fly(5, () => Level + 8, 0.5); break;
            default: game.Hold(0, 0, PlayerInputButtons.Sneak); Fly(8, () => Level, 0.5); break;
        }
        // Below the plane of her back, and how long; with nothing that pushes the view it is only their own look.
        (double Worst, double Under) Seen(Func<AirPush, bool> without, bool bare = false) => (eyes.Seen(game, from, without, bare).Min(s => s.Over), eyes.Seen(game, from, without, bare).Count(s => s.Over < 0) * game.Step);
        var (now, before, alone) = (Seen(_ => false), Seen(p => p == AirPush.Stays), Seen(_ => false, bare: true));
        output.WriteLine($"{does}: {now.Worst:0.0} degrees over her back at the least, below it {now.Under:0.00} s; without this {before.Worst:0.0}, {before.Under:0.00} s; with no push at all {alone.Worst:0.0}, {alone.Under:0.00} s. "
            + string.Join(" ", game.Dragon.Clips.TakeLast(6)) + " " + string.Join(" ", game.Hung.Where(h => h.At > from - 2).Select(h => $"{h.At - from:0.0}:{h.How.Low:0.00}")) + " " + game.Pushed.Count(p => p.Push == AirPush.Stays && p.At > from));
        Assert.DoesNotContain(game.Pushed, p => p.Push == AirPush.Stays && p.At > steady && p.At < steady + 3);
        // A look thrown up is quicker than she is: then it is their own look that goes under her, and not much longer than it would by itself.
        if (does == "looks up") Assert.InRange(now.Under, 0, alone.Under + 0.25);
        else Assert.True(now.Under == 0, $"{now}");
    }

    /// <summary>
    /// The biggest moment of the ride: her wings slam open, and they look onto her back and not at her belly. Their look is level long before her nose is; so the place of the view comes round with her, however quick the hand.
    /// The numbers are the view's own, and so is the point ahead of her that it turns about; only what comes by her speed is here at once and not eased.
    /// </summary>
    [Theory]
    [InlineData(0.2), InlineData(0.5), InlineData(0.8), InlineData(1.2)]
    public void OutOfADiveTheyLookOntoHerBack(double mouse)
    {
        var eyes = new Eyes();
        var game = Flown(eyes.Step, [(3, 0, 0, 0, Level, 1), (6, 0, 0, 0, -65, 0.6), (4, 0, 0, 0, 8, mouse)]);
        var from = game.Clock - 4;
        (double Under, double Worst, double Low) Seen(Func<AirPush, bool> without)
        {
            var (under, worst, low) = (0.0, 90.0, 0.0);
            foreach (var (_, over, place) in eyes.Seen(game, from, without)) (under, worst, low) = (under + (over < -5 ? game.Step : 0), Math.Min(worst, over), Math.Min(low, place));
            return (under, worst, low);
        }
        var (seen, was) = (Seen(_ => false), Seen(p => p == AirPush.Stays));
        output.WriteLine($"{mouse} s: under her for {seen.Under:0.00} s, at worst {seen.Worst:0}, at the lowest {seen.Low:0.00} of the way down; without it {was.Under:0.00} s, {was.Worst:0}, {was.Low:0.00}");
        Assert.InRange(seen.Under, 0, mouse < 0.4 ? 0.7 : 0.45);
        Assert.InRange(seen.Worst, mouse < 0.4 ? -45 : -20, 90);
        // And she doesn't fall out of the picture for it, whose edge is at one. (With all of the view eased, as in the game, it is .84 at the most.)
        Assert.InRange(seen.Low, -0.95, 0);
        Assert.True(was.Under > seen.Under + 0.4 && was.Worst < seen.Worst - 15, $"{was}");
        // She sinks into it once she has come round, and not long after.
        var (opens, stays) = (Assert.Single(game.Pushed, p => p.Push == AirPush.Opens), game.Pushed.Where(p => p.Push == AirPush.Stays && p.At >= from).ToList());
        Assert.True(stays.Count is > 2 and < 12 && stays[^1].At <= opens.At + 0.01 && opens.At < stays[^1].At + 0.3);
    }

    /// <summary>Who goes on down, only less steeply, opens them half after a moment, as before.</summary>
    [Fact]
    public void AndOpenHalfWhereTheDiveGoesOn()
    {
        var game = Flown((3, 0, 0, 0, Level, 1), (6, 0, 0, 0, -65, 0.6), (3, 0, 0, 0, -26, 0.4));
        var from = game.Dragon.Clips.IndexOf("ride_plunge");
        Assert.True(from > 0);
        Assert.Equal("ride_dive", game.Dragon.Clips[from + 1]);
        Assert.DoesNotContain(game.Pushed, p => p.Push == AirPush.Opens);
    }

    /// <summary>The air knocks at her as she gets faster than her own strokes make her, and lets her be once she is: nobody is shaken for as long as she races.</summary>
    [Fact]
    public void ABoostShakesThemOnlyUntilSheHasItsSpeed()
    {
        var game = Flown((5, 1, 0, 0, Level, 1));
        Assert.Empty(game.Knocked);
        var from = game.Clock;
        game.Hold(1, 0, Boost).Run(60);
        var knocks = game.Knocked.Select(k => (At: k.At - from, Hard: Math.Max(Math.Abs(k.Side), Math.Abs(k.Up)))).ToList();
        output.WriteLine(string.Join(" ", knocks.Select(k => $"{k.At:0.0}:{k.Hard:0.00}")));
        Assert.InRange(knocks.Count, 3, 20);
        // A quarter of the hardest, and gone within some four seconds of her full speed.
        Assert.InRange(knocks.Max(k => k.Hard), 0.15, 0.4);
        Assert.InRange(knocks[^1].At, 2, 7);
    }

    /// <summary>Fast and close over the ground: the view goes down to it, the air under her wings knocks back, and they duck. As soon as she is up again, none of it.</summary>
    [Fact]
    public void LowOverTheGroundTheyFeelIt()
    {
        var clip = OwnAirClips.Of("ride_race")!;
        (List<AirHung> Hung, List<(double Side, double Up)> Knocks) Flies(double high, double speed)
        {
            var (feel, hung, knocks) = (new OwnFeel(), new List<AirHung>(), new List<(double, double)>());
            for (var at = 0.0; at < 20; at += Tick)
            {
                // Level flight: they look a little down along her back, and her nose is a little up.
                feel.Step(Tick, new(clip, at, speed, 0, 0, 1, high), at == 0, Level - 2);
                if (at < 8) continue;
                if (feel.Hangs is { } h) hung.Add(h);
                if (feel.Knock is { } k) knocks.Add(k);
            }
            return (hung, knocks);
        }
        var (low, knocked) = Flies(4, 50);
        Assert.InRange(low.Count, 11, 13);
        Assert.All(low, h => Assert.Equal(new AirHung(0, Low: 1), h with { Low = Math.Round(h.Low, 2) }));
        Assert.InRange(knocked.Count, 35, 45);
        Assert.All(knocked, k => Assert.InRange(Math.Max(Math.Abs(k.Side), Math.Abs(k.Up)), 0.1, OwnFeel.KnocksLow));
        Assert.True(knocked.Any(k => k.Side > 0) && knocked.Any(k => k.Side < 0) && knocked.Any(k => k.Up > 0) && knocked.Any(k => k.Up < 0));
        // High over it, or slow, there is none of it.
        foreach (var (high, speed) in new[] { (30.0, 50.0), (double.PositiveInfinity, 50), (4, 8) }) Assert.Equal((0, 0), Flies(high, speed) is var (hung, knocks) ? (hung.Count, knocks.Count) : default);
    }

    /// <summary>She throws herself back, and they run up on her: harder the faster she was, and not at all where she hardly moved.</summary>
    [Fact]
    public void AsSheBrakesTheyRunUpOnHer()
    {
        var game = Flown((6, 1, 0, 0, Level, 1), (4, -1, 0, 0, Level, 1));
        Assert.InRange(Assert.Single(game.Pushed, p => p.Push == AirPush.Brakes).Share, 0.8, 1);
        Assert.True(Full.Brake.Back < -1);
        var feel = new OwnFeel();
        feel.Step(Tick, new(OwnAirClips.Of("ride_brake"), 0, 10, 0, 0, 1), true);
        Assert.DoesNotContain(feel.Pushes, p => p.Push == AirPush.Brakes);
    }

    /// <summary>Up a steep way each stroke is work, and lifts them more than the same one on a level way.</summary>
    [Fact]
    public void AClimbIsWork()
    {
        double Strokes(double up)
        {
            var (clip, feel, last) = (OwnAirClips.Of("ride_drive")!, new OwnFeel(), 0.0);
            for (var at = 0.0; at < 12; at += Tick)
            {
                feel.Step(Tick, new(clip, at, 34, up, 0, 1), at == 0);
                if (feel.Pushes.Count > 0) last = feel.Pushes[0].Share;
            }
            return last;
        }
        var level = Strokes(0);
        Assert.Equal(OwnAirClips.Of("ride_drive")!.Hard, level, 6);
        Assert.InRange(Strokes(45) / level, 1.25, 1 + OwnFeel.ClimbsAdd + 1e-6);
    }

    /// <summary>Low behind her up a climb, but not once she has lost her speed: her nose sinks under where they still look, and from low behind her they would see her belly.</summary>
    [Fact]
    public void TheClimbLetsGoAsHerNoseSinks()
    {
        double Hangs(double lag)
        {
            var (clip, feel, last) = (OwnAirClips.Of("ride_drive")!, new OwnFeel(), 0.0);
            for (var at = 0.0; at < 12; at += Tick)
            {
                feel.Step(Tick, new(clip, at, 40, 45, 0, 1), at == 0, at < 6 ? -5 : lag);
                if (at > 8) last = Math.Max(last, feel.Hangs?.Climb ?? 0);
            }
            return last;
        }
        Assert.InRange(Hangs(-5), 0.95, 1);
        Assert.InRange(Hangs(OwnFeel.ClimbsUntil.From), 0.95, 1);
        Assert.InRange(Hangs(7), 0.3, 0.7);
        Assert.Equal(0, Hangs(OwnFeel.ClimbsUntil.None));
    }

    /// <summary>Everything at once, for a minute: never more than Kiln takes (16 at a time, 10 in a second), and by itself each of them comes seldom.</summary>
    [Fact]
    public void AWholeFlightIsNeverTooMuch()
    {
        var game = Flown((4, 0, 0, 0, Level, 1), (5, 1, 0, 0, Level, 1), (6, 1, Boost, 0, Level, 1), (5, 1, Boost, 120, Level, 4), (5, 1, Boost, -30, Level, 4), (6, 1, Boost, -30, 45, 0.8), (4, 0, 0, -30, 50, 0.8), (7, 0, 0, -30, -65, 0.8), (3, 1, Boost, -30, 12, 0.5), (5, 1, Boost, 60, Level, 2), (5, -1, 0, 60, Level, 1));
        List<(double At, AirKick Kick)> kicks = [.. game.Pushed.Select(p => (p.At + p.After, Full.Of(p.Push).Of(p.Share))), .. game.Hung.Select(h => (h.At, Full.Hangs.Of(h.How))), .. game.Knocked.Select(k => (k.At, Full.Knock with { Up = Full.Knock.Up * k.Up, Side = Full.Knock.Up * k.Side }))];
        output.WriteLine(string.Join(" ", game.Pushed.GroupBy(p => p.Push).Select(g => $"{g.Key} {g.Count()}")) + $", hangs {game.Hung.Count}, knocks {game.Knocked.Count}");
        foreach (var (at, _) in kicks)
        {
            Assert.InRange(kicks.Count(k => k.At <= at && at < k.At + k.Kick.Rises + k.Kick.Falls), 1, 8);
            Assert.InRange(kicks.Count(k => k.At <= at && at < k.At + 1), 1, 8);
        }
        Assert.Single(game.Pushed, p => p.Push == AirPush.Opens);
        Assert.Single(game.Pushed, p => p.Push == AirPush.Tops);
        // To the outside of both turns, and back and low up the climb.
        Assert.True(game.Hung.Max(h => h.How.Bank) > 0.8 && game.Hung.Min(h => h.How.Bank) < -0.8 && game.Hung.Max(h => h.How.Climb) > 0.8);
        // All of it together: she stays in the picture, and never fills it. How the view stays over her out of a dive has its own test.
        kicks.RemoveAll(k => k.Kick.Rises == OwnCamera.StaysEvery);
        for (var at = kicks.Min(k => k.At); at < kicks.Max(k => k.At) + 3; at += Tick)
        {
            var (up, back, side) = (kicks.Sum(k => k.Kick.Up * Part(at - k.At, k.Kick)), kicks.Sum(k => k.Kick.Back * Part(at - k.At, k.Kick)), kicks.Sum(k => k.Kick.Side * Part(at - k.At, k.Kick)));
            Assert.True(Math.Abs(up) < 4.5 && back < 6 && DragonShots.Steers.Away + Full.At(OwnNumbers.Glides).Back + back > 8 && Math.Abs(side) < 2.2, $"{at:0.0} s: {up:0.0} up, {back:0.0} back, {side:0.0} aside");
        }
    }

    /// <summary>What they aim at is in the middle of their picture and stays there.</summary>
    [Fact]
    public void WhileTheyAimHerFireNothingMovesTheirView()
    {
        var game = FakeOwn.Flying();
        game.High = (_, _) => -5000;
        game.Hold(1, 0, Boost).Run(4);
        game.Fires(true).Run(1);
        var (pushed, hung, knocked) = (game.Pushed.Count, game.Hung.Count, game.Knocked.Count);
        game.Yaw = 80;
        game.Run(3);
        Assert.Equal((pushed, hung, knocked), (game.Pushed.Count, game.Hung.Count, game.Knocked.Count));
        game.Fires(false).Run(6);
        Assert.True(game.Pushed.Count > pushed);
    }

    /// <summary>
    /// What was sent before they aim still goes through the view for up to three seconds, metres beside the line her fire goes by (low over the ground 4.5 m under it: on flat land that is some 25 m of ground). So it is taken
    /// out of the view as they begin, in whatever moment that is: when the first flame can come a quarter is left of it, and soon nothing.
    /// </summary>
    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(0, 0, 1)]
    [InlineData(0.6, 0.6, 0.6)]
    public void AsTheyBeginToAimTheirViewComesToRest(double bank, double dive, double low)
    {
        var worst = new double[4];
        for (var phase = 0; phase < 20; phase++)
        {
            DragonRideCameraTests.Host host = new();
            DragonRideCamera camera = new(host, new(7), new(9), CinemaShots.All);
            List<(double At, AirKick Kick)> all = [];
            camera.Shoot(RideShot.Steers);
            Runs(1, false);
            Runs(3.5 + phase * 0.05, true);
            var (sent, began) = (all.Count, host.Clock);
            camera.Aims(true);
            Heard();
            Assert.InRange(all.Count - sent, 1, 8);
            foreach (var (i, after) in new[] { 0, 0.3, 0.5, 1.2 }.Index()) worst[i] = Math.Max(worst[i], Beside(began + after));

            void Runs(double seconds, bool hangs)
            {
                for (var step = 0; step < (int)Math.Round(seconds / Tick); step++)
                {
                    host.Clock += Tick;
                    if (hangs && step % 30 == 0) camera.Hangs(new(bank, 0, dive, low));
                    if (hangs && step == 100) camera.Push(AirPush.Opens);
                    camera.Tick();
                    Heard();
                }
            }

            void Heard()
            {
                foreach (var kick in host.Kicks.Skip(all.Count).ToList()) all.Add((host.Clock, kick));
            }

            double Beside(double now) => new Vector3((float)all.Sum(k => k.Kick.Side * k.Kick.At(now - k.At)), (float)all.Sum(k => k.Kick.Up * k.Kick.At(now - k.At)), (float)all.Sum(k => k.Kick.Back * k.Kick.At(now - k.At))).Length();
        }
        output.WriteLine($"metres beside at once {worst[0]:0.0}, after .3 s {worst[1]:0.0}, .5 s {worst[2]:0.0}, 1.2 s {worst[3]:0.00}");
        Assert.True(worst[0] > 1.5, "nothing was in the view");
        Assert.True(worst[1] < 0.42 * worst[0] && worst[2] < 0.25 * worst[0] && worst[3] < 0.6, $"{worst[0]:0.0} {worst[1]:0.0} {worst[2]:0.0} {worst[3]:0.0}");
    }

    /// <summary>One push alone, whenever another one is sent against it: the two are together smaller than the one was, and at the end nothing is left.</summary>
    [Fact]
    public void APushIsTakenOutAgain()
    {
        foreach (var push in Enum.GetValues<AirPush>().Except([AirPush.None]))
        {
            var kick = Full.Of(push);
            for (var passed = 0.02; passed < kick.Rises + kick.Falls; passed += 0.05)
            {
                var against = kick.Against(passed, OwnCamera.Aims.Blend);
                Assert.True(against is { Rises: >= 0, Falls: >= 0 } && against.Far <= kick.Far + 1e-9);
                Assert.Equal(kick.Rises + kick.Falls, passed + against.Rises + against.Falls, 1e-6);
                double Left(double after) => Math.Abs(kick.At(passed + after) * kick.Far - against.At(after) * against.Far);
                for (var after = Math.Max(against.Rises, 0.35); after < 4; after += 0.05) Assert.True(Left(after) < 0.16 * kick.Far, $"{push} at {passed:0.00} s: {Left(after):0.00} m after {after:0.00} s");
            }
        }
    }

    /// <summary>Her feet on the ground, and off it again, once each.</summary>
    [Fact]
    public void TheyFeelTheGround()
    {
        var game = FakeOwn.Flying();
        var ground = game.Dragon.Feet.Y - 60;
        game.High = (_, _) => FakeOwn.Home.Y + ground;
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(60, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.Single(game.Pushed, p => p.Push == AirPush.Lands);
        Assert.DoesNotContain(game.Pushed, p => p.Push == AirPush.TakesOff);
        game.Run(4);
        game.Pushed.Clear();
        game.Hold(1, 0, PlayerInputButtons.Jump).Run(0.1);
        game.Hold(1).Run(10, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Single(game.Pushed, p => p.Push == AirPush.TakesOff);
        Assert.DoesNotContain(game.Pushed, p => p.Push == AirPush.Lands);
    }

    // ------------------------------------------------------------------------------------------------------------- her body

    /// <summary>The layer that lets her wings stay bent and her tail come late: under each of its clips, however the graph calls it, as fast and as often as that; and nothing of her neck and head, which stay as they are.</summary>
    [Fact]
    public void ALayerOfItsOwnAddsWhatIsHeavy()
    {
        var graph = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.animations.json"))).RootElement.GetProperty("animations").GetProperty("dragon-moves");
        var layers = graph.GetProperty("layers").EnumerateArray().ToList();
        var feel = layers.Single(l => l.GetProperty("name").GetString() == "feel");
        Assert.Equal(("additive", "look_ahead"), (feel.GetProperty("mode").GetString(), feel.GetProperty("reference").GetString()));
        Assert.All(feel.GetProperty("bones").EnumerateArray(), bone => Assert.Matches("^(wing|tail)_", bone.GetString()!));
        var states = feel.GetProperty("states");
        foreach (var look in new[] { OwnLook.Burst, OwnLook.Unfold, OwnLook.Surge, OwnLook.Fold, OwnLook.Plunge })
        {
            var show = OwnClipSet.Made.Of(look)!;
            foreach (var state in new[] { show.Clip.Shown, show.Out, show.Again }.OfType<string>())
            {
                Assert.True(states.TryGetProperty(state, out var adds), state);
                var body = graph.GetProperty("states").GetProperty(state);
                Assert.Equal((state, "feel_" + show.Clip.Name["ride_".Length..], body.GetProperty("loop").GetBoolean()), (state, adds.GetProperty("clip").GetString(), adds.GetProperty("loop").GetBoolean()));
            }
        }
        Assert.DoesNotContain(states.EnumerateObject(), s => s.Name.StartsWith("burn_", StringComparison.Ordinal) || s.Name.StartsWith("hold_", StringComparison.Ordinal));
    }
}
