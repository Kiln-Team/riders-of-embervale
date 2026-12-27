// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The one film shot of how she springs, from 13.2 to 6 seconds before her blow (out/dragon/rage/RAGE.md, the film looks/films/run-4.mp4): out of the player's own view the eye glides down before her, low over the ground; as she springs it
/// looks up after her and is torn up with her; through the clouds; and before her as she hangs there and tips over. On the ground it is a way of its own, from there on it goes with her. The numbers are fitted to that film, to a hand's breadth on the
/// ground and a twentieth of the picture's height up there. The only cut lies where the clouds fill the picture.
/// All places are metres in her own axes from where she stands: x to her right, y up, z ahead. All times are seconds before her blow.
/// </summary>
internal static class ChargeShot
{
    /// <summary>So long the eye takes out of the player's own view.</summary>
    internal const double Glides = 1.05;
    /// <summary>From here on it goes with her: she and the eye are equally fast then.</summary>
    internal const double Follows = 10.04;
    /// <summary>Where the clouds fill the picture: there the shot is cut, and nobody sees it.</summary>
    internal const double Clouds = 8.8;
    /// <summary>So near no player's body may come to the eye; and so high over the ground it stays at least.</summary>
    internal const float Clear = 3, Over = 0.5f;
    /// <summary>A player's body: so tall.</summary>
    private const float Tall = 1.8f;

    private readonly record struct Key(double Left, Vector3 Eye, Vector3 Looks, float Opens)
    {
        internal Key(double left, float x, float y, float z, float toX, float toY, float toZ, float opens) : this(left, new(x, y, z), new(toX, toY, toZ), opens) { }
    }

    private static readonly Key[] s_keys =
    [
        new(13.20, -1.05f, 1.70f, 15.00f, 0, 4.20f, 2.16f, 48.98f), new(13.07, -0.93f, 1.68f, 15.04f, 0, 4.22f, 2.13f, 49.06f), new(12.87, 0.27f, 1.51f, 15.42f, 0, 4.47f, 1.90f, 49.85f),
        new(12.57, 3.80f, 0.99f, 16.55f, 0, 5.19f, 1.26f, 52.22f), new(12.47, 4.84f, 0.84f, 16.88f, 0, 5.40f, 1.07f, 52.93f), new(12.30, 5.84f, 0.70f, 17.20f, 0, 5.59f, 0.89f, 53.61f),
        new(12.08, 6.00f, 0.68f, 17.26f, 0, 5.43f, 0.88f, 53.72f), new(11.80, 6.06f, 0.68f, 17.37f, 0, 5.22f, 0.99f, 53.72f), new(11.53, 6.25f, 0.68f, 17.76f, 0, 6.64f, 0.91f, 53.69f),
        new(11.17, 6.59f, 0.68f, 18.39f, 0.05f, 8.78f, 0.30f, 53.33f), new(10.90, 6.82f, 0.68f, 18.51f, 0.04f, 9.79f, 0.41f, 52.92f), new(10.57, 7.07f, 0.68f, 18.01f, -0.07f, 11.01f, 1.02f, 52.23f),
        new(10.40, 7.18f, 0.72f, 17.56f, -0.05f, 13.51f, 1.18f, 51.38f), new(10.30, 7.25f, 1.08f, 17.23f, -0.03f, 16.21f, 1.18f, 50.54f), new(10.23, 7.29f, 1.85f, 17.00f, -0.01f, 18.59f, 1.12f, 49.87f),
        new(10.20, 7.31f, 2.51f, 16.88f, 0, 19.99f, 1.07f, 49.50f), new(10.13, 7.36f, 4.55f, 16.65f, 0.01f, 23.13f, 0.96f, 48.74f), new(10.07, 7.40f, 7.63f, 16.42f, 0.03f, 26.86f, 0.81f, 47.94f),
        new(10.03, 7.43f, 9.47f, 16.32f, 0.04f, 28.87f, 0.72f, 47.54f), new(10.00, 7.45f, 11.57f, 16.23f, 0.05f, 31.07f, 0.64f, 47.15f), new(9.93, 7.50f, 16.29f, 16.06f, 0.07f, 35.81f, 0.47f, 46.34f),
        new(9.90, 7.53f, 18.94f, 16.00f, 0.08f, 38.41f, 0.39f, 45.94f), new(9.83, 7.59f, 24.64f, 15.89f, 0.08f, 43.94f, 0.24f, 45.16f), new(9.80, 7.62f, 27.76f, 15.85f, 0.08f, 46.94f, 0.18f, 44.75f),
    ];

    /// <summary>One view that goes with her: Kiln goes over into it out of the one before.</summary>
    /// <param name="Final">Turned by how she looks at the top, not by how she sprang.</param>
    /// <param name="Over">Metres over the point she turns about.</param>
    /// <param name="Side">Which way it looks, degrees from the way she looks; and <paramref name="Up"/>: how far up.</param>
    internal readonly record struct View(double Left, double Blend, bool Final, float Over, float Away, float Side, float Up, float Opens)
    {
        internal CameraProfile Of(EntityId body, float size, float yaw) => new(body, Away * size, DragonNumbers.Turns * size, Over * size, CameraRotationMode.FixedWorld,
            Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw + Side * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -Up * MathF.PI / 180)));
    }

    /// <summary>The first goes on for longer than it is seen: the clouds come before it is there.</summary>
    internal static readonly IReadOnlyList<View> Views =
    [
        new(Follows, 2.99, false, 12.07f, 22.23f, 206.7f, -26.8f, 21.9f),
        new(Clouds, 0, true, 0.20f, 20.54f, 199.9f, 9, 39.9f), new(Clouds - 0.01, 0.84, true, 1.73f, 24.52f, 183, 1.5f, 39.7f),
        new(7.95, 0.95, true, -1.72f, 25.17f, 179.6f, 3.3f, 39.4f), new(7, 1.7, true, -1.97f, 26.35f, 180.6f, -18.8f, 38.8f),
    ];

    /// <summary>Where the eye is, what it looks at, and how many degrees high the picture is, as long as it doesn't go with her.</summary>
    internal static (Vector3 Eye, Vector3 Looks, float Opens) At(double left)
    {
        left = Math.Clamp(left, s_keys[^1].Left, s_keys[0].Left);
        var next = 1;
        while (next < s_keys.Length - 1 && s_keys[next].Left > left) next++;
        var (from, to) = (s_keys[next - 1], s_keys[next]);
        var lasts = (float)(from.Left - to.Left);
        var t = (float)(from.Left - left) / lasts;
        var (a, b) = ((1 + 2 * t) * (1 - t) * (1 - t), t * (1 - t) * (1 - t) * lasts);
        var (c, d) = (t * t * (3 - 2 * t), t * t * (t - 1) * lasts);
        var (goes, comes) = (Goes(next - 1), Goes(next));
        // It is a little narrower where it begins to go with her: the way from there on through the clouds is nearer to the film so.
        return (from.Eye * a + goes.Eye * b + to.Eye * c + comes.Eye * d, from.Looks * a + goes.Looks * b + to.Looks * c + comes.Looks * d,
            from.Opens * a + goes.Opens * b + to.Opens * c + comes.Opens * d - 2.1f * Soft((10.25 - left) / (10.25 - Follows)));
    }

    /// <summary>How fast it goes at one of the keys.</summary>
    private static (Vector3 Eye, Vector3 Looks, float Opens) Goes(int key)
    {
        var (before, after) = (s_keys[Math.Max(key - 1, 0)], s_keys[Math.Min(key + 1, s_keys.Length - 1)]);
        var by = 1 / (float)(before.Left - after.Left);
        return ((after.Eye - before.Eye) * by, (after.Looks - before.Looks) * by, (after.Opens - before.Opens) * by);
    }

    /// <summary>How far the picture is shaken, metres across and up: the eye, and what it looks at. Once as the ground bursts under her, and once with the stroke of fire.</summary>
    internal static (Vector2 Eye, Vector2 Looks) Shakes(double left)
    {
        var much = left <= 11.88 ? Math.Exp((left - 11.88) / 0.35) : 0;
        if (left <= 10.5) much += 0.7 * Math.Exp((left - 10.5) / 0.35);
        if (much < 0.02) return default;
        float Goes(double hertz, double from, double metres) => (float)(much * metres * Math.Sin(2 * Math.PI * hertz * left + from));
        return (new(Goes(13, 0, 0.075), Goes(17, 1, 0.05)), new(Goes(11, 2, 0.12), Goes(15, 0.5, 0.09)));
    }

    /// <summary>So high the point she turns about has risen since she sprang, <paramref name="rise"/> metres: so many seconds after it that is. It is asked on her first way up only, where she is never slower than walking.</summary>
    internal static double Since(double rise)
    {
        var (from, to) = (0f, 1.2f);
        for (var i = 0; i < 20; i++)
            if ((from + to) / 2 is var half && RageCourse.Up(half) < rise) from = half;
            else to = half;
        return from;
    }

    internal static float Soft(double t) => Math.Clamp((float)t, 0, 1) is var s ? s * s * (3 - 2 * s) : 0;

    /// <summary>The view it glides out of.</summary>
    internal readonly record struct Own(WorldPosition Eye, Quaternion Looks, double Opens);
    /// <summary>How it goes round whoever stands in its way: so far beside its own course all along; and so far out in a bow while it glides, most in the middle of that.</summary>
    internal readonly record struct Round(Vector3 Beside, Vector3 Bow);

    /// <summary>One charge on one screen: where she stands and which way she looks.</summary>
    /// <param name="ground">How high the ground lies under a place; null: nobody knows, and it is taken to be level.</param>
    internal sealed class Course(WorldPosition at, Vector3 ahead, Func<WorldPosition, double?> ground)
    {
        /// <summary>Metres between two places at which the ground is asked for.</summary>
        private const float Cell = 0.75f;
        private const double Looks = 0.1;
        /// <summary>A little more than it has to be: they move.</summary>
        private const float Spare = 0.3f;
        private static readonly Vector3[] s_beside = Tries([0, -1.5f, 1.5f, -3, 3, -4.5f, 4.5f, -6, 6, -8, 8], [0, 1, 2, 3, 4.5f, 6, 7.5f, 9], [0, 2, 4]);
        private static readonly Vector3[] s_bows = Tries([0, -2, 2, -3.5f, 3.5f, -5, 5, -7, 7], [0, 1.5f, 3, 4.5f, 6], [0]);

        private readonly Dictionary<(int, int), float> _ground = [];
        private readonly HashSet<(int, int)> _waiting = [];

        private static Vector3[] Tries(float[] aside, float[] up, float[] back) => [.. (from x in aside from y in up from z in back select new Vector3(x, y, z)).OrderBy(Asks)];
        private static float Asks(Vector3 way) => MathF.Abs(way.X) + 1.2f * way.Y + way.Z;

        private Vector3 Right => new(ahead.Z, 0, -ahead.X);
        internal WorldPosition On(Vector3 place)
        {
            var off = Right * place.X + ahead * place.Z;
            return new(at.X + off.X, at.Y + place.Y, at.Z + off.Z);
        }
        internal Vector3 Hers(WorldPosition place)
        {
            var off = new Vector3((float)(place.X - at.X), 0, (float)(place.Z - at.Z));
            return new(Vector3.Dot(off, Right), (float)(place.Y - at.Y), Vector3.Dot(off, ahead));
        }

        private float Ground(Vector3 place)
        {
            var cell = ((int)MathF.Round(place.X / Cell), (int)MathF.Round(place.Z / Cell));
            if (_ground.TryGetValue(cell, out var high)) return high;
            if (!_waiting.Add(cell)) return 0;
            if (ground(On(new(cell.Item1 * Cell, 0, cell.Item2 * Cell))) is not { } y || !double.IsFinite(y)) return 0;
            return _ground[cell] = (float)(y - at.Y);
        }

        // The first look can still be waiting for the ground. Keep only answers, and ask about the rest again on the next look.
        internal void Warm() => Wrong(RageCourse.Films, Follows, default, null, RageCourse.Films, []);

        /// <summary>Where the eye is, <paramref name="left"/> seconds before the blow, if its glide began at <paramref name="began"/> out of <paramref name="own"/>.</summary>
        internal Vector3 Eye(double left, in Round round, Vector3? own, double began)
        {
            var there = At(left).Eye + round.Beside;
            if (own is not { } from) return there;
            var gone = Soft((began - left) / Glides);
            return Vector3.Lerp(from, there, gone) + round.Bow * (4 * gone * (1 - gone));
        }

        /// <summary>Metres from an eye to a body that stands there.</summary>
        internal static float To(Vector3 eye, Vector3 feet) => Vector3.Distance(eye, feet with { Y = Math.Clamp(eye.Y, feet.Y, feet.Y + Tall) });

        /// <summary>The round that asks least of its course and keeps clear of everybody and of the ground, from <paramref name="left"/> on. Where there is none, the one that comes nearest to it.</summary>
        /// <param name="bodies">Where the players' feet are, in her axes, and which of them is the one who looks: out of whose own view the eye comes, and that may be nearer to them.</param>
        internal Round Goes(double left, Own? own, IReadOnlyList<(Vector3 Feet, bool Own)> bodies)
        {
            _waiting.Clear();
            var from = own is { } view ? Hers(view.Eye) : (Vector3?)null;
            var glides = own is null ? left : Math.Max(left - Glides, Follows);
            var beside = Best(s_beside, way => Check(glides, Follows, new(way, default), null, left, bodies, Spare));
            return new(beside, own is null ? default : Best(s_bows, way => Check(left, glides, new(beside, way), from, left, bodies, Spare)));
        }

        private static Vector3 Best(Vector3[] ways, Func<Vector3, float> wrong)
        {
            var (best, least) = (default(Vector3), float.MaxValue);
            foreach (var way in ways)
            {
                var asks = Asks(way);
                // They are in order: no later one can be better than this.
                if (asks >= least) break;
                if (asks + 100 * wrong(way) is var all && all < least) (best, least) = (way, all);
            }
            return best;
        }

        /// <summary>How many metres too near it comes to bodies and to the ground, all together; 0: never.</summary>
        internal float Wrong(double from, double to, in Round round, Vector3? own, double began, IReadOnlyList<(Vector3 Feet, bool Own)> bodies, float spare = Spare)
        {
            _waiting.Clear();
            return Check(from, to, round, own, began, bodies, spare);
        }

        private float Check(double from, double to, in Round round, Vector3? own, double began, IReadOnlyList<(Vector3 Feet, bool Own)> bodies, float spare)
        {
            var wrong = 0f;
            for (var left = from; left >= to; left -= Looks)
            {
                var eye = Eye(left, round, own, began);
                for (var i = 0; i < bodies.Count; i++)
                {
                    var (feet, theirs) = bodies[i];
                    var needs = Clear + spare;
                    if (theirs && own is { } first) needs = Math.Min(needs, To(first, feet) - 0.05f);
                    wrong += Math.Max(0, needs - To(eye, feet));
                }
                // Up there is no ground.
                if (eye.Y > 12) continue;
                wrong += Math.Max(0, Ground(eye) + Over - eye.Y);
                // Nor may a hump hide her.
                if (own is null) for (var part = 0.25f; part < 0.9f; part += 0.25f)
                    if (Vector3.Lerp(eye, At(left).Looks, part) is var sees) wrong += Math.Max(0, Ground(sees) + 0.2f - sees.Y);
            }
            return wrong;
        }

        /// <summary>All of the way that is left, for Kiln.</summary>
        /// <param name="late">So many seconds later than the server says it her body is drawn on this screen: the eye keeps to what is seen.</param>
        /// <param name="feels">How much of the shaking they want, 0 to 1.</param>
        internal CameraPath Path(double left, double late, double feels, in Round round, Own? own)
        {
            List<CameraKey> keys = [];
            var from = own is { } view ? Hers(view.Eye) : (Vector3?)null;
            for (var i = 0; i < 250; i++)
            {
                var after = Math.Round(1000 * i / 60.0);
                var now = left - after / 1000 + late;
                // A little farther than it is needed: the next view may take a moment.
                if (i > 0 && now < Follows - 0.24) break;
                var (_, looks, opens) = At(now);
                var eye = Eye(now, round, from, left + late);
                var (shakes, sees) = Shakes(now);
                var to = looks - eye;
                var sideways = new Vector3(to.Z, 0, -to.X);
                var across = (sideways.LengthSquared() > 1e-8f ? Vector3.Normalize(sideways) : Vector3.UnitX) * (float)feels;
                eye += across * shakes.X + Vector3.UnitY * (shakes.Y * (float)feels);
                looks += across * sees.X + Vector3.UnitY * (sees.Y * (float)feels);
                // The player's eye can be right above the point the film looks at, or even there itself.
                to = looks - eye;
                var pose = to.LengthSquared() < 1e-6f ? new CameraPose(On(eye), keys.Count > 0 ? keys[^1].Pose.Rotation : own?.Looks ?? Quaternion.Identity)
                    : CameraPose.LookAt(On(eye), On(looks), to.Y * to.Y > 0.9997f * to.LengthSquared() ? ahead : Vector3.UnitY);
                if (own is { } first && Soft((left + late - now) / Glides) is < 1 and var gone)
                    (pose, opens) = (new(pose.Position, Quaternion.Normalize(Quaternion.Slerp(first.Looks, pose.Rotation, gone))), float.Lerp((float)first.Opens, opens, gone));
                keys.Add(new(TimeSpan.FromMilliseconds(after), pose, opens));
            }
            return new(keys);
        }
    }
}
