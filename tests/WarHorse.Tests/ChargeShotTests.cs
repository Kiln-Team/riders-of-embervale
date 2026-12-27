// SPDX-License-Identifier: MIT
#pragma warning disable KILNX033
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The film shot of how she springs (<see cref="ChargeShot"/>), as one player's game gets it: where the eye goes, that it keeps clear of players and of the ground, and that it goes by what is seen of her.</summary>
public sealed class ChargeShotTests
{
    private const double Blow = 30, Step = 1 / 60.0;
    private static readonly EntityId She = new(7), Me = new(8);
    private static readonly WorldPosition Place = new(1000, 60, 1000);
    /// <summary>She looks this way: not along an axis, or a sign that is wrong isn't seen.</summary>
    private static readonly Vector3 Ahead = Vector3.Normalize(new(3, 0, 4)), Right = new(Ahead.Z, 0, -Ahead.X);

    private static WorldPosition On(Vector3 hers) => new(Place.X + Right.X * hers.X + Ahead.X * hers.Z, Place.Y + hers.Y, Place.Z + Right.Z * hers.X + Ahead.Z * hers.Z);
    private static Vector3 Hers(WorldPosition at)
    {
        var off = new Vector3((float)(at.X - Place.X), 0, (float)(at.Z - Place.Z));
        return new(Vector3.Dot(off, Right), (float)(at.Y - Place.Y), Vector3.Dot(off, Ahead));
    }

    /// <summary>One player's game, with Kiln's camera as it is: a way goes straight from key to key, and a new one is gone over into softly.</summary>
    private sealed class Mine : IDiveScreen
    {
        internal double Clock, Late;
        internal bool Blind;
        /// <summary>Metres up for each metre ahead of her.</summary>
        internal Func<Vector3, double> Lies = static _ => 0;
        internal Dictionary<EntityId, Vector3> Feet = new() { [Me] = new(0.5f, 0, 17) };
        internal Vector3 Eye = new(0.8f, 2.1f, 21);
        internal readonly List<(double At, CameraOverride View)> Views = [];
        internal readonly List<(double At, ScreenEffect Effect)> Lit = [];
        internal readonly List<string> Said = [];
        internal bool Barred;

        public WorldPosition? Here() => On(Feet[Me] + new Vector3(0, 1.7f, 0));
        public CinemaShots Shots => CinemaShots.All;
        public bool Flashes => true;
        public string? NeedsOwnView() => null;
        public int Presses => 0;
        public bool Films { get; private set; }
        public void Film(CameraOverride view)
        {
            Films = true;
            Views.Add((Clock, view));
        }
        public void FilmEnds() => Films = false;
        public void Bars(bool there) => Barred = there;
        public ScreenHandle Screen(ScreenEffect effect)
        {
            Lit.Add((Clock, effect));
            return new((uint)Lit.Count);
        }
        public void Stop(ScreenHandle effect, bool atOnce) { }
        public void Hear(string cue, double volume) { }
        public void Says(string line) => Said.Add(line);

        public ChargeShot.Own? Own() => Blind ? null : new(On(Eye), CameraPose.LookAt(On(Eye), On(new(0, 3, 0)), Vector3.UnitY).Rotation, 60);
        public double? Ground(WorldPosition at) => Place.Y + Lies(Hers(at));
        public (WorldPosition At, Quaternion Turn)? Drawn(EntityId body) => body != She ? null
            : (On(new(0, RageCourse.Up((float)(RageCourse.Springs - (Blow - Clock + Late))), 0)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(Ahead.X, Ahead.Z)));
        public IReadOnlyList<(WorldPosition Feet, bool Own)> Stand(IReadOnlyList<EntityId> players) => [.. Feet.Where(f => f.Key == Me || players.Contains(f.Key)).Select(f => (On(f.Value), f.Key == Me))];
    }

    private sealed class Game
    {
        internal readonly Mine Screen = new();
        internal readonly DiveShow Show;
        /// <summary>Seconds before her blow, and where the eye is and which way it looks: only as long as it goes its own way.</summary>
        internal readonly List<(double Left, Vector3 Eye, Vector3 Looks, float Opens)> Drawn = [];
        internal double First = double.NaN, Last;
        internal Action<Mine, double> Goes = static (_, _) => { };
        private Vector3 _from;

        internal Game() => Show = new(Screen);

        internal Game Runs(double from = 15, double to = 5)
        {
            var said = double.MaxValue;
            for (Screen.Clock = Blow - from; Screen.Clock < Blow - to; Screen.Clock += Step)
            {
                var (now, left) = (Screen.Clock, Blow - Screen.Clock);
                Goes(Screen, left);
                if (left > RageCourse.Springs ? said - left >= 1 || said > 100 : said > RageCourse.Springs)
                {
                    said = left;
                    IReadOnlyList<EntityId> players = [.. Screen.Feet.Keys];
                    Show.Hear(new(DragonDoes.Charges, left > RageCourse.Springs ? DragonPhase.Sign : DragonPhase.Now, She, Place, Ahead, 1, DragonNumbers.MadeAt) { Seconds = (float)left, Players = players });
                    if (left <= RageCourse.Springs) Show.Hear(new(DragonDoes.Tops, DragonPhase.Sign, She, Place, Ahead, 1, DragonNumbers.MadeAt) { Seconds = (float)(left - RageCourse.Top) });
                }
                var before = Screen.Views.Count;
                Show.Step(now, 0);
                if (Screen.Views.Count > before) _from = Drawn.Count > 0 ? Drawn[^1].Eye : Screen.Eye;
                if (!Show.Runs) continue;
                if (double.IsNaN(First)) First = left;
                Last = left;
                var (at, view) = Screen.Views[^1];
                if (view.Path is not { } path) continue;
                var keys = path.Keys;
                var since = TimeSpan.FromSeconds(now - at);
                var next = Math.Clamp(keys.Count(k => k.At <= since), 1, keys.Count - 1);
                var (a, b) = (keys[next - 1], keys[next]);
                var t = (float)Math.Clamp((since - a.At) / (b.At - a.At), 0, 1);
                var eye = Vector3.Lerp(Hers(a.Pose.Position), Hers(b.Pose.Position), t);
                if (view.Blend!.In > TimeSpan.Zero) eye = Vector3.Lerp(_from, eye, ChargeShot.Soft(since / view.Blend.In));
                var turned = Vector3.Transform(Vector3.UnitZ, Quaternion.Slerp(a.Pose.Rotation, b.Pose.Rotation, t));
                Drawn.Add((left, eye, new(Vector3.Dot(turned, Right), turned.Y, Vector3.Dot(turned, Ahead)), float.Lerp(a.FieldOfViewDegrees!.Value, b.FieldOfViewDegrees!.Value, t)));
            }
            return this;
        }

        internal float Nearest(EntityId player, double from = 13.2, double to = 10.1) =>
            Drawn.Where(d => d.Left <= from && d.Left >= to).Min(d => ChargeShot.Course.To(d.Eye, Screen.Feet[player]));
    }

    [Fact]
    public void OneShotFromTheirOwnViewToTheirOwnViewAndItsOnlyCutIsInTheClouds()
    {
        var game = new Game().Runs();
        Assert.InRange(game.First, RageCourse.Films - 0.03, RageCourse.Films);
        Assert.InRange(game.Last, RageCourse.Back, RageCourse.Back + 0.03);
        Assert.False(game.Screen.Films || game.Screen.Barred);
        // Out of their own view without a jump.
        Assert.InRange(Vector3.Distance(game.Drawn[0].Eye, game.Screen.Eye), 0, 0.1f);
        Assert.InRange(game.Drawn[0].Opens, 59.5f, 60);
        var views = game.Screen.Views;
        var cut = Assert.Single(views.Skip(1), v => v.View.Blend!.In == TimeSpan.Zero);
        Assert.InRange(Blow - cut.At, ChargeShot.Clouds - 0.03, ChargeShot.Clouds);
        var clouds = Assert.Single(game.Screen.Lit, l => l.Effect.Order == 11);
        // It is full as the picture changes.
        var comes = (double)(clouds.Effect.FadeIn ?? 0);
        Assert.InRange(cut.At - clouds.At, comes, comes + (clouds.Effect.Seconds ?? 0));
        Assert.InRange(clouds.Effect.Fill!.Amount, 0.6f, 0.82f);
        Assert.All(views, v =>
        {
            Assert.Equal((TimeSpan.Zero, CameraInputPolicy.VisualOnly), (v.View.Blend!.Out, v.View.InputPolicy));
            Assert.True(v.View.Blend.In <= v.View.Duration);
            Assert.InRange(v.View.Duration.TotalSeconds, Blow - RageCourse.Back + 0.2 - v.At, Math.Max(Blow - RageCourse.Back + 0.4 - v.At, v.View.Blend.In.TotalSeconds));
        });
        Assert.All(views.Where(v => v.View.Profile is not null), v => Assert.Equal((She, CameraRotationMode.FixedWorld), (v.View.Profile!.Follow, v.View.Profile.RotationMode)));
    }

    /// <summary>Where nobody is in its way it is the film's: these are places of it, read off the film.</summary>
    [Theory]
    [InlineData(12.0833, 6.00, 0.68, 17.26), InlineData(11.5333, 6.25, 0.68, 17.76), InlineData(10.5667, 7.07, 0.68, 18.01), InlineData(10.2, 7.31, 2.51, 16.88)]
    public void WithNobodyInItsWayItIsTheFilms(double left, double x, double y, double z)
    {
        var game = new Game();
        game.Screen.Feet[Me] = new(0, 0, 22);
        game.Screen.Eye = new(0.3f, 2.2f, 26);
        game.Runs();
        var there = game.Drawn.MinBy(d => Math.Abs(d.Left - left));
        Assert.InRange(Vector3.Distance(there.Eye, new((float)x, (float)y, (float)z)), 0, 0.35f);
        var (_, looks, _) = ChargeShot.At(there.Left);
        Assert.InRange(Vector3.Dot(there.Looks, Vector3.Normalize(looks - there.Eye)), 0.9998f, 1.0001f);
    }

    /// <summary>It moves softly: nothing in it jumps from one picture to the next.</summary>
    [Fact]
    public void ItNeverJumps()
    {
        var game = new Game();
        game.Screen.Late = 0.12;
        game.Runs();
        var before = float.NaN;
        foreach (var (one, next) in game.Drawn.Where(d => d.Left > 10.1).Zip(game.Drawn.Where(d => d.Left > 10.1).Skip(1)))
        {
            var goes = Vector3.Distance(one.Eye, next.Eye);
            if (!float.IsNaN(before)) Assert.True(Math.Abs(goes - before) < 0.16f, $"{next.Left:0.00} s before the blow the eye goes {goes:0.000} m in one picture, and {before:0.000} in the one before");
            Assert.True(Vector3.Dot(one.Looks, next.Looks) > 0.997f, $"{next.Left:0.00}: {one.Looks} {next.Looks}");
            before = goes;
        }
    }

    /// <summary>However they stand there, the eye keeps three metres from every body; and from their own it is never nearer than their own view was.</summary>
    [Theory]
    [InlineData(6, 17.3, 5, 14, 8, 20), InlineData(4, 16, 7, 18, 1, 15), InlineData(-1, 15, 3, 16, 6, 19), InlineData(6, 18, 6, 16, 6, 21), InlineData(2, 19, 4, 17, 9, 17)]
    public void ItKeepsThreeMetresFromEverybody(double ax, double az, double bx, double bz, double cx, double cz)
    {
        var game = new Game();
        EntityId[] others = [new(11), new(12), new(13)];
        foreach (var (who, x, z) in others.Zip([(ax, az), (bx, bz), (cx, cz)], static (who, at) => (who, at.Item1, at.Item2))) game.Screen.Feet[who] = new((float)x, 0, (float)z);
        var own = ChargeShot.Course.To(game.Screen.Eye, game.Screen.Feet[Me]);
        game.Runs();
        Assert.True(game.Nearest(Me) >= Math.Min(own, ChargeShot.Clear) - 0.1f, $"their own body is {game.Nearest(Me):0.00} m away, {string.Join(' ', game.Screen.Said)}");
        // Who stands near their own view as it begins is as near as they were.
        foreach (var who in others) Assert.True(game.Nearest(who, 13) >= Math.Min(ChargeShot.Clear, ChargeShot.Course.To(game.Screen.Eye, game.Screen.Feet[who])) - 0.05f, $"{who} is {game.Nearest(who, 13):0.00} m away, {string.Join(' ', game.Screen.Said)}");
    }

    [Fact]
    public void WhoWalksIntoItsWayIsGoneRound()
    {
        var game = new Game { Goes = static (screen, left) => screen.Feet[new(11)] = new(6, 0, 26 - 4 * (float)Math.Clamp(13 - left, 0, 2)) };
        game.Runs();
        // They run at it, and it takes a third of a second to get out of their way.
        Assert.True(game.Nearest(new(11), 11) >= 2.5f, $"{game.Nearest(new(11), 11):0.00} m");
        Assert.True(game.Nearest(new(11), 10.6) >= ChargeShot.Clear - 0.1f, $"{game.Nearest(new(11), 10.6):0.00} m");
    }

    [Theory]
    [InlineData(0.35, 0), InlineData(-0.35, 0), InlineData(0, 0.35), InlineData(0, -0.35), InlineData(0.25, 0.25)]
    public void OnASlopeItIsNeverUnderTheGround(double ahead, double aside)
    {
        var game = new Game();
        game.Screen.Lies = at => at.Z * ahead + at.X * aside;
        game.Screen.Feet[Me] += new Vector3(0, (float)game.Screen.Lies(game.Screen.Feet[Me]), 0);
        game.Screen.Eye += new Vector3(0, (float)game.Screen.Lies(game.Screen.Eye), 0);
        game.Runs();
        foreach (var (left, eye, _, _) in game.Drawn) Assert.True(eye.Y > game.Screen.Lies(eye) + 0.2, $"{left:0.00} s before the blow the eye is {eye.Y - game.Screen.Lies(eye):0.00} m over the ground, {string.Join(' ', game.Screen.Said)}");
    }

    /// <summary>A hump between them: it looks over it.</summary>
    [Fact]
    public void AHumpDoesNotHideHer()
    {
        var game = new Game();
        game.Screen.Lies = static at => 2.5 * Math.Exp(-Math.Pow((at.Z - 10) / 2, 2));
        game.Runs();
        foreach (var (left, eye, looks, _) in game.Drawn.Where(d => d.Left is < 12.1 and > 10.5))
            for (var on = 1f; on < 14; on += 0.5f) Assert.True((eye + looks * on).Y > game.Screen.Lies(eye + looks * on) - 0.1, $"{left:0.00} s before the blow the hump is in the way {on} m from the eye");
    }

    [Theory]
    [InlineData(0), InlineData(0.05), InlineData(0.12), InlineData(0.2)]
    public void ItGoesByWhatIsSeenOfHer(double late)
    {
        var game = new Game();
        game.Screen.Late = late;
        game.Runs();
        // The first view that goes with her comes when she is drawn as high as it needs.
        var goes = Blow - game.Screen.Views.First(v => v.View.Profile is not null).At + late;
        Assert.InRange(goes, ChargeShot.Follows - 0.05, ChargeShot.Follows + 0.03);
        Assert.InRange(game.Last, RageCourse.Back, RageCourse.Back + 0.03);
    }

    /// <summary>A game that can't say how its picture was drawn goes over into the film all the same.</summary>
    [Fact]
    public void WithoutTheirOwnPictureKilnMakesTheGlide()
    {
        var game = new Game();
        game.Screen.Blind = true;
        game.Runs();
        Assert.Equal(ChargeShot.Glides, game.Screen.Views[0].View.Blend!.In.TotalSeconds, 3);
        Assert.InRange(game.First, RageCourse.Films - 0.03, RageCourse.Films);
    }

    [Fact]
    public void AShoulderOfGroundThatHasNotLoadedYetCanStillRaiseTheEye()
    {
        bool loaded = false;
        ChargeShot.Course course = new(Place, Ahead, _ => loaded ? Place.Y + 2 : null);
        course.Goes(13.2, null, []);
        loaded = true;
        var round = course.Goes(12, null, []);
        Assert.True(course.Eye(11.5, round, null, 12).Y >= 2 + ChargeShot.Over);
    }

    [Fact]
    public void LookingStraightDownFromAboveTheFirstTargetStillGivesAFiniteView()
    {
        var course = new ChargeShot.Course(Place, Vector3.UnitZ, _ => Place.Y);
        var target = ChargeShot.At(RageCourse.Films).Looks;
        var eye = course.On(target + Vector3.UnitY);
        var path = course.Path(RageCourse.Films, 0, 1, default, new(eye, Quaternion.Identity, 60));
        Assert.Equal(eye, path.Keys[0].Pose.Position);
        Assert.All(path.Keys, k => Assert.InRange(k.Pose.Rotation.Length(), 0.999f, 1.001f));
    }

    [Fact]
    public void TheWordNamesWhoIsNearAndNoOther()
    {
        var all = Enumerable.Range(1, 20).Select(static i => new EntityId((uint)i)).ToArray();
        foreach (var (what, phase, names) in new[] { (DragonDoes.Charges, DragonPhase.Sign, 16), (DragonDoes.Charges, DragonPhase.Now, 16), (DragonDoes.Tops, DragonPhase.Sign, 0) })
        {
            var writer = new NetWriter();
            new DragonFeltWord(what, phase, She, Place, Ahead, 1, DragonNumbers.MadeAt) { Seconds = 3, Players = all }.Encode(writer);
            var reader = new NetReader(writer.ToArray());
            var word = DragonFeltWord.Decode(ref reader);
            Assert.True(word.Sound);
            Assert.Equal(all.Take(names), word.Players);
        }
    }

    [Fact]
    public void ItGrowsDarkerWithEachPullAndIsLightAgainAsSheSprings()
    {
        var game = new Game().Runs(20);
        var pulls = game.Screen.Lit.Where(l => l.Effect.Vignette is not null).ToArray();
        Assert.Equal([17, 15.5, 14], pulls.Select(p => Math.Round(Blow - p.At, 1)));
        Assert.All(pulls, p => Assert.InRange(Blow - p.At - (p.Effect.FadeIn ?? 0) - (p.Effect.Seconds ?? 0), RageCourse.Springs, RageCourse.Springs + 0.05));
    }
}
