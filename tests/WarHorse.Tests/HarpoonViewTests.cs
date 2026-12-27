// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// The view of whoever stands at a harpoon thrower, picture by picture, with the camera behaving as Kiln's does (native/services/camera/render_tx.cpp): every request begins its way into the view anew, from the picture that is on the screen,
/// and what a mod hears of the picture is the last one.
/// </summary>
public sealed class HarpoonViewTests
{
    private static readonly WorldPosition Pivot = new(1000, 200, -500);
    private const float Ahead = 0.7f;

    /// <summary>So far round from +z by way of +x, and so far up, in degrees.</summary>
    private static Quaternion Turned(double round, double up) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(round * Math.PI / 180)) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-up * Math.PI / 180));
    private static Vector3 Way(double round, double up) => Vector3.Transform(Vector3.UnitZ, Turned(round, up));
    private static double Between(Quaternion a, Quaternion b) => 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(a, b)), 0, 1)) * 180 / Math.PI;
    private static double Between(Vector3 a, Vector3 b) => Math.Acos(Math.Clamp(Vector3.Dot(a, b), -1, 1)) * 180 / Math.PI;

    /// <summary>Kiln 33.36 and 33.37 in clear space. Stock rotation is an input. No collision, shake displacement or engine input processing is simulated.</summary>
    private sealed class Screen : IOwnCamera
    {
        private (Vector3 At, Quaternion Turn) _last, _from;
        private bool _shows, _new, _ends;
        private CameraOverride? _view;
        private TaskCompletionSource<CameraResult>? _answer;
        private CameraLease _lease;
        private Vector3 _body;
        private double _began;
        internal int Asked { get; private set; }

        /// <summary>From the place the thrower turns about.</summary>
        internal (Vector3 At, Quaternion Turn) Drawn => _last;

        /// <summary>One picture.</summary>
        /// <param name="mouse">The game's own view just now: this player's mouse turns it, whatever is shown.</param>
        internal void Draws(double now, (Vector3 At, Quaternion Turn) mouse, (Vector3 At, Quaternion Turn) body)
        {
            static float Share(double at, TimeSpan of) => of <= TimeSpan.Zero ? 1 : (float)Math.Clamp(at / of.TotalSeconds, 0, 1) is var x ? x * x * (3 - 2 * x) : 0;
            if (_view is not { Profile: { } profile } view)
            {
                (_last, _shows) = (mouse, false);
                return;
            }
            // render_tx.cpp carries the blend origin by target translation only.
            if (_new) (_new, _began, _from) = (false, now, _shows ? _last : mouse);
            if (_shows) _from.At += body.At - _body;
            _body = body.At;
            Assert.Equal(CameraInputPolicy.VisualOnly, view.InputPolicy);
            Assert.Equal(EntityId.None, profile.Follow);
            Assert.Equal(CameraRotationMode.FreeOrbit, profile.RotationMode);
            var point = body.At + Vector3.Transform(profile.OffsetLocal, body.Turn) + Vector3.UnitY * profile.OffsetWorldY;
            var there = (At: point - Vector3.Transform(Vector3.UnitZ, mouse.Turn) * profile.Distance, mouse.Turn);
            var way = view.Blend ?? new(TimeSpan.Zero, TimeSpan.Zero);
            var share = Share(now - _began, _ends ? way.Out : way.In);
            var to = _ends ? mouse : there;
            _last = (Vector3.Lerp(_from.At, to.At, share), Quaternion.Slerp(_from.Turn, to.Turn, share));
            _shows = true;
            if (_ends && share < 1) return;
            if (_ends) (_view, _ends, _shows) = (null, false, false);
            _answer?.SetResult(new CameraResult(true, null, CameraReason.None, _lease, 1, CameraCommitScope.ClientFrame));
            _answer = null;
        }

        private Task<CameraResult> AfterDraw(CameraLease lease)
        {
            Assert.Null(_answer);
            _lease = lease;
            _answer = new();
            return _answer.Task;
        }

        private Task<CameraResult> Takes(CameraOverride view, CameraLease lease)
        {
            (_view, _new, _ends) = (view, true, false);
            Asked++;
            return AfterDraw(lease);
        }

        public Task<CameraResult> Set(CameraOverride view) => Takes(view, new(1, CameraEndpoint.Local, new EntityId(1), 1));
        public Task<CameraResult> Update(CameraLease lease, CameraOverride view, CameraUpdateTiming timing) => Takes(view, lease);
        public Task<CameraResult> End(CameraLease lease)
        {
            (_new, _ends) = (true, true);
            return AfterDraw(lease);
        }
        public void Kick(CameraLease lease, Vector3 metres, TimeSpan rises, TimeSpan falls) { }
        public Quaternion? Looks() => _last.Turn;
        public bool Follows => true;
    }

    /// <summary>Somebody at a thrower: their mouse, their game's step, the thrower that goes round with them, and the picture.</summary>
    private sealed class Gunner
    {
        internal readonly Screen Screen = new();
        internal readonly DragonCamera Camera;
        private readonly ChainPicture _thrower = new(static (_, _) => null);
        private readonly double _frame, _step;
        private double _next = 100;
        internal double Now { get; private set; } = 100;
        internal double Round = 40, Up;
        internal Quaternion Mouse => Turned(Round, Up);
        internal bool Stands = true;
        internal double Shakes;
        /// <summary>How the thrower is turned in the last picture, radians.</summary>
        internal (float Round, float Tilt) Aims { get; private set; }

        internal Gunner(double pictures, double? ticks = null)
        {
            _frame = 1 / pictures;
            _step = 1 / (ticks ?? pictures);
            _next += _step;
            Camera = new(Screen, line => Assert.Fail(line));
        }

        private HarpoonView View => new(0, new(71), new(72), new(73), Pivot, Ahead) { Does = ThrowerDoes.Loaded, Taken = Stands, Own = Stands, Looks = Way(Round, Up) };

        /// <summary>One picture after the other, while the mouse turns so many degrees a second.</summary>
        internal void For(double seconds, double round = 0, double up = 0, Action? each = null)
        {
            for (var i = 0; i < (int)Math.Round(seconds / _frame); i++)
            {
                Now += _frame;
                (Round, Up) = (Round + round * _frame, Math.Clamp(Up + up * _frame, -89, 89));
                // What the step of the game knows of it is the picture before.
                Vector3 seen = Vector3.Transform(Vector3.UnitZ, Screen.Drawn.Turn);
                for (; _next <= Now + 1e-8; _next += _step)
                {
                    _thrower.Hears(View, _next);
                    if (Stands) _thrower.Looks(seen);
                    Camera.Shake(_next, Shakes * (1 + 0.5 * Math.Sin(_next * 9)), 8, 0);
                    Camera.Sees(Stands ? HarpoonsSeen.Sees : null);
                    if (Camera.Busy) Camera.Step(_next);
                }
                if (Screen.Asked == 0) continue;
                // The thrower goes round with that picture, and they with the thrower.
                var (turn, tilt) = _thrower.Of(Now, () => seen)!.Value.Aims;
                Aims = (Ahead + turn * MathF.PI / 180, tilt * MathF.PI / 180);
                var ahead = Quaternion.CreateFromAxisAngle(Vector3.UnitY, Ahead);
                var (at, turned) = ChainPicture.Stands(turn);
                var body = (At: Vector3.Transform(at, ahead) - Vector3.UnitY * ChainNumbers.PivotHigh, Turn: ahead * turned);
                // The game's own camera: behind them and to the right.
                Screen.Draws(Now, (body.At + new Vector3(0, 1.7f, 0) - Vector3.Transform(new(-0.5f, 0, 3.5f), Mouse), Mouse), body);
                each?.Invoke();
            }
        }
    }

    /// <summary>
    /// What the players' hands feel. From half a second after they have taken hold of it on every picture is turned exactly as their mouse has turned them, whichever way and however fast, and while her blows shake the view as well.
    /// </summary>
    [Theory]
    [InlineData(30, 30, 0)]
    [InlineData(30, 200, 0)]
    [InlineData(100, 200, 0)]
    [InlineData(30, -500, 0)]
    [InlineData(100, -500, 0)]
    [InlineData(30, 90, 60)]
    [InlineData(100, 90, 60)]
    [InlineData(144, 40, 60)]
    public void TheViewTurnsAsFarAsTheMouse(double pictures, double round, double up)
    {
        foreach (var shakes in new[] { 0, 0.3 })
        {
            var one = new Gunner(pictures) { Up = up > 0 ? -15 : 10, Shakes = shakes };
            // The mouse moves from the first moment on.
            one.For(0.5, round / 3);
            var (began, mouse, turned, most) = (one.Screen.Drawn.Turn, one.Mouse, 0.0, 0.0);
            var was = began;
            one.For(1, round, up, () =>
            {
                turned += Between(was, one.Screen.Drawn.Turn);
                was = one.Screen.Drawn.Turn;
                most = Math.Max(most, Between(was, one.Mouse));
            });
            Assert.True(most < 0.1, $"{pictures} pictures, {round} and {up} degrees a second: the picture is up to {most:0.0} degrees behind the mouse");
            Assert.InRange(turned, 0.95 * Math.Abs(round) * Math.Cos(Math.Max(Math.Abs(one.Up), 45) * Math.PI / 180), 1.01 * (Math.Abs(round) + up));
            Assert.InRange(Between(began, one.Screen.Drawn.Turn) - Between(mouse, one.Mouse), -0.1, 0.1);
        }
    }

    [Theory]
    [InlineData(30, 60)]
    [InlineData(144, 30)]
    public void ThePictureFollowsStockBetweenTicksAndReleasesOnDraw(int pictures, int ticks)
    {
        var one = new Gunner(pictures, ticks);
        one.For(0.6);
        // A slow turn followed by a reversal. The stock view can itself be held for many frames.
        foreach (var rate in new[] { 1, 0, -180 })
            one.For(0.5, rate, rate / 4.0, () => Assert.InRange(Between(one.Screen.Drawn.Turn, one.Mouse), 0, 0.1));
        Assert.Equal(1, one.Screen.Asked);
        one.Stands = false;
        one.For(0.15, 30);
        Assert.True(one.Camera.Busy);
        one.For(0.3, 30);
        Assert.False(one.Camera.Busy);
        Assert.InRange(Between(one.Screen.Drawn.Turn, one.Mouse), 0, 0.1);
    }

    [Fact]
    public void DistanceOfTheFallingBoltFromTheActualSightLine()
    {
        foreach (var up in new[] { -10, 0, 35, 60, 78 })
        {
            var one = new Gunner(60) { Up = up };
            one.For(0.6);
            var (eye, turn) = one.Screen.Drawn;
            var ray = Vector3.Transform(Vector3.UnitZ, turn);
            Assert.InRange(Vector3.Distance(eye, ChainBolt.Eye(ray)), 0, 0.01f);
            var bolt = ChainBolt.Shot(Vector3.Zero, ray);
            foreach (var distance in new[] { 8, 15, 24, 35, 47 })
            {
                var point = bolt.At((distance - ChainBolt.Leaves) / ChainNumbers.BoltFast);
                var off = Vector3.Cross(point - eye, ray).Length();
                Assert.InRange(off, 0, distance == 24 ? 0.25f : 2.1f);
            }
        }
    }

    /// <summary>All the way up and round, and nothing is asked of the camera for it but the view itself.</summary>
    [Fact]
    public void OneRequestIsEnoughHoweverTheyTurn()
    {
        var one = new Gunner(60);
        one.For(1);
        one.For(2, 180, 0);
        one.For(1.5, 0, 60);
        one.For(3, -240, -35);
        Assert.Equal(1, one.Screen.Asked);
        // They let go: it is the game's own view again, and so it stays.
        one.Stands = false;
        one.For(0.6, 50);
        Assert.InRange(Between(one.Screen.Drawn.Turn, one.Mouse), 0, 0.01);
        Assert.False(one.Camera.Busy);
        Assert.Equal(1, one.Screen.Asked);
    }

    // --------------------------------------------------------------------------------------------- what stands around the eye

    /// <summary>
    /// The thrower and whoever stands at it, as boxes that hold all of their outline, and a hand's breadth more here and there: measured on models/harpoon and on the clips of the gunner, from the place the thrower turns about, as it is turned. The first go up and down with the bolt.
    /// </summary>
    private static readonly (Vector3 From, Vector3 To)[] s_tilts =
    [
        (new(-0.08f, 0, -1.1f), new(0.08f, 0.17f, -1.05f)), (new(-0.23f, -0.13f, -1.05f), new(0.23f, 0.30f, -0.7f)), (new(-0.26f, -0.14f, -0.7f), new(0.26f, 0.31f, 0)), (new(-0.26f, -0.14f, 0), new(0.26f, 0.32f, 0.7f)),
        (new(-1.32f, 0.06f, 0.55f), new(-1.24f, 0.12f, 0.69f)), (new(1.24f, 0.06f, 0.55f), new(1.32f, 0.12f, 0.69f)), (new(-1.2f, -0.2f, 0.7f), new(1.2f, 0.1f, 1.05f)), (new(-0.88f, -0.27f, 1.05f), new(0.88f, 0.34f, 1.42f)),
    ],
    s_stands =
    [
        (new(-1.01f, -1.4f, -1.16f), new(1.01f, -1.05f, 1.16f)), (new(-0.84f, -1.06f, -0.51f), new(0.84f, -0.82f, 0.51f)), (new(-0.4f, -1.06f, -0.94f), new(0.4f, -0.69f, 0.94f)), (new(-0.42f, -0.7f, -0.99f), new(0.42f, -0.35f, 0.95f)), (new(-0.54f, -0.35f, -1.05f), new(0.54f, 0, 0.88f)),
        (new(-0.45f, 0, -1), new(0.41f, 0.26f, 0.15f)), (new(-0.47f, 0.4f, -0.36f), new(-0.43f, 0.68f, -0.3f)), (new(-0.54f, 0.8f, -0.3f), new(-0.34f, 1.21f, 0.18f)),
        // Whoever stands there, from the boots to the top of their head, however steep they aim.
        (new(-0.33f, -1.46f, -1.92f), new(0.31f, -0.8f, -0.87f)), (new(-0.42f, -0.8f, -1.68f), new(0.24f, -0.4f, -0.93f)), (new(-0.53f, -0.4f, -1.7f), new(0.48f, 0, -0.93f)), (new(-0.42f, 0, -1.71f), new(0.42f, 0.4f, -1.07f)), (new(-0.21f, 0.4f, -1.46f), new(0.02f, 0.51f, -1.08f)),
    ];

    /// <summary>From a place to the nearest of them; and from the line that goes out from it that way.</summary>
    private static (float Eye, float Line) Off(Vector3 eye, Vector3 looks, float round, float tilt)
    {
        var back = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -round);
        var (from, way) = (Vector3.Transform(eye, back), Vector3.Transform(looks, back));
        var down = Quaternion.CreateFromAxisAngle(Vector3.UnitX, tilt);
        var (near, line) = (float.MaxValue, float.MaxValue);
        foreach (var (boxes, turn) in new[] { (s_tilts, down), (s_stands, Quaternion.Identity) })
        {
            var (at, goes) = (Vector3.Transform(from, turn), Vector3.Transform(way, turn));
            foreach (var (low, high) in boxes)
                for (var on = 0f; on < 6; on += 0.02f)
                {
                    var place = at + goes * on;
                    var off = (place - Vector3.Clamp(place, low, high)).Length();
                    if (on == 0) near = MathF.Min(near, off);
                    line = MathF.Min(line, off);
                }
        }
        return (near, line);
    }

    /// <summary>Once the view is there the eye is never in the thrower or in whoever stands at it, nor so near that a shake (<see cref="ChainNumbers.SeesShakes"/>) would bring it there; and what they aim at is behind neither of them. From -15 to 85 degrees, all the way round.</summary>
    [Theory]
    [InlineData(30)]
    [InlineData(100)]
    public void TheEyeIsNeverInTheThrowerAndSeesPastIt(double pictures)
    {
        var one = new Gunner(pictures) { Up = -15 };
        one.For(0.5);
        var (told, eyes, lines) = (new List<string>(), float.MaxValue, float.MaxValue);
        void Looks()
        {
            var (at, turn) = one.Screen.Drawn;
            var looks = Vector3.Transform(Vector3.UnitZ, turn);
            var (eye, line) = Off(at, looks, one.Aims.Round, one.Aims.Tilt);
            (eyes, lines) = (Math.Min(eyes, eye), Math.Min(lines, line));
            if (eye < 0.2f || line < 0.05f || at.Y < 0.5f - ChainNumbers.PivotHigh) told.Add($"{one.Up:0} up: {eye:0.00} m from it, its line {line:0.00} m, {at.Y + ChainNumbers.PivotHigh:0.00} m high");
        }
        for (var i = 0; i < 4; i++) one.For(1.25, 70, i % 2 == 0 ? 80 : -80, Looks);
        TestContext.Current.TestOutputHelper?.WriteLine($"the eye is {eyes:0.00} m from it or more, its line {lines:0.00} m");
        Assert.True(told.Count == 0, string.Join('\n', told));
    }

    /// <summary>The bolt goes to what is in the middle of the picture, and a look can be worked out from the way of a bolt as well.</summary>
    [Fact]
    public void WhatIsInTheMiddleIsWhereTheBoltGoes()
    {
        foreach (var round in new[] { 0, 77, 180, -120 })
            for (var up = -14; up <= 81; up += 5)
            {
                var looks = Way(round, up);
                var points = ChainBolt.Points(looks);
                // The two lines meet at 24 metres.
                var meets = ChainBolt.Eye(looks) + looks * (ChainBolt.Meets + ChainNumbers.SeesFrom);
                Assert.InRange(Between(Vector3.Normalize(meets), points), 0, 0.05);
                Assert.InRange(Between(ChainBolt.LooksFor(points), looks), 0, 0.05);
                Assert.InRange(Between(looks, points), 0, 3.5);
            }
        // Straight up nothing turns over.
        for (var up = 81; up <= 90; up++) Assert.InRange(MathF.Asin(ChainBolt.Points(Way(30, up)).Y) * 180 / MathF.PI, 80, ChainNumbers.TiltsMost + 0.1);
    }
}
