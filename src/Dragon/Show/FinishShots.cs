// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The camera of the scene in which somebody finishes a dragon (out/dragon/finish/SCENE.md), for them alone. The look: close to her eye as it opens, then back over the ground before her jaw, and they come up to her head. The blow: from below, past her
/// neck, slowly round to where the spear will go in, and a little nearer with it. The end: all of her and them from a little above as her wings fall, and then slowly nearer, until they stand before her head and the spear in it, seen from behind, where
/// their own view is about to be.
/// </summary>
internal static class FinishShots
{
    /// <summary>All the ways of the camera in the seconds of the scene, on flat ground: what is in the middle of the picture and where it is taken from are metres to her right, up, and ahead of her root, at the size of the fight. None of them goes through
    /// her: out/dragon/finish/looks/tools/clear.py.</summary>
    internal static readonly IReadOnlyList<RideView> Views =
    [
        Sees(-60, 0, looks: new(-0.8f, 1.03f, 6.06f), from: new(-2.3f, 0.92f, 7.62f), 31), Sees(0.05, 0.6, looks: new(-0.82f, 1.03f, 6.04f), from: new(-2.36f, 0.9f, 7.69f), 31),
        Sees(FinishSeen.Breathes - 1, 0.88, looks: new(-1.75f, 1.38f, 5.6f), from: new(-3.45f, 0.46f, 9.35f), 52), Sees(FinishSeen.Breathes + 0.13, 0.95, looks: new(-1.75f, 1.3f, 5.6f), from: new(-3.6f, 0.42f, 9.45f), 52),
        Sees(Cuts, 0, looks: new(-1.1f, 1.85f, 5.4f), from: new(-4.9f, 0.45f, 6.6f), 57), Sees(Cuts + 0.05, 1.4, looks: new(-1.1f, 2.3f, 5.2f), from: new(-5, 0.45f, 3.5f), 57),
        Sees(Blow - 0.27, 0.6, looks: new(-1.15f, 1.95f, 5.05f), from: new(-4.2f, 0.5f, 3.75f), 52),
        Sees(FinishSeen.Wide, 0, looks: new(-0.1f, 1.1f, 2.8f), from: new(-8, 3.6f, 10.8f), 50), Sees(FinishSeen.Wide + 0.05, 1.2, looks: new(-0.2f, 1.05f, 3), from: new(-7.8f, 3.5f, 10.6f), 49),
        Sees(FinishSeen.Left + 0.04, 1.8, looks: new(-1.3f, 1.1f, 5.45f), from: new(-6.5f, 1.8f, 7.1f), 48),
    ];
    private static double Blow => FinishSeen.Blow;
    /// <summary>The cut to the blow, on even ground.</summary>
    internal static double Cuts => Blow - 1.73;

    /// <summary>Metres the picture is taken from over the ground at the least, and over what lies <see cref="Beside"/> it. So far a camera is lifted before another place is looked for, and so far at the most: she often lies in the hole of her
    /// own dive, three metres deep.</summary>
    internal const double Clear = 0.3, ClearBeside = 0.12, Little = 1.5, Lifts = 4.5;
    private const float Beside = 0.3f;
    /// <summary>Where they stand the ground is so much higher or lower than under her: then their feet, whose way is made for flat ground, aren't in the picture as they step up onto her, and it cuts to the blow so much sooner.</summary>
    private const float Uneven = 0.3f;
    private const double Sooner = 0.42;
    /// <summary>Every so many metres between the camera and what it looks at the ground is asked for, and only so far on the way: at the end is her own head, and that lies on it. And every so many metres on the way of a camera from one view to
    /// the next.</summary>
    private const double Every = 0.5, OnTheWay = 0.4, Until = 0.75;
    private const int Tries = 5;

    /// <summary>Where a shot has no room, or would be lifted too far, all of it is taken from somewhere else: turned round what it looks at by so many degrees, from her left on to before her nose, and so much nearer, 1 is as in the table.
    /// What that is worth, in metres of lifting: the least of both together is taken. From every one of these places, however far it is lifted, the camera is clear of her and sees whoever finishes her; on the other side it would be in her neck
    /// (out/dragon/finish/looks/cam/ways.py).</summary>
    private static readonly (float Turns, float Near, float Worth)[] s_asides =
    [
        (0, 1, 0), (0, 0.8f, 0.5f), (0, 0.62f, 1.1f), (40, 1, 1.5f), (40, 0.8f, 1.9f), (70, 1, 2.3f), (70, 0.8f, 2.7f), (100, 1, 3.1f), (100, 0.8f, 3.4f),
    ];
    /// <summary>The joint of her head as the clip begins, in the same metres; and so far from there it may be on this screen: she lies on a slope.</summary>
    private static readonly Vector3 s_head = new(-0.89f, 0.79f, 5.41f);
    private const float Leans = 1.5f;

    /// <summary>The same ways on the ground there really is. A camera that would be in it, or behind a hump of it, stands so much higher, or somewhere else (<see cref="s_asides"/>); and so does one that would go through it on the way
    /// from one view to the next. Nothing else keeps it out of the ground: Kiln's own way of doing that (<see cref="CameraCollisionPolicy.Closer"/>) begins at her feet, and where the ground rises before those it takes the camera into her.</summary>
    /// <param name="at">Where her root stands; and <paramref name="nose"/>: which way her nose points, radians about the world's up, 0 towards +z.</param>
    /// <param name="size">Hers: 1 is that of the fight.</param>
    /// <param name="ground">How high the ground is under a place; null: nobody knows.</param>
    /// <param name="head">Where her head is on this screen as the scene begins, if she is drawn: all of it goes by that and not by where she stands.</param>
    /// <param name="uneven">How much higher the ground is where they stand than she lies, metres.</param>
    /// <param name="leans">How she leans with the ground (<see cref="FinishView.Leans"/>): all of it leans with her, only the pictures stay upright.</param>
    /// <returns>In the order of <see cref="Views"/>, and in the metres of that table as well. Null: there is no room for it anywhere.</returns>
    internal static IReadOnlyList<RideView>? For(WorldPosition at, float nose, float size, Func<WorldPosition, double?> ground, WorldPosition? head = null, float uneven = 0, Quaternion? leans = null)
    {
        var (turn, lies) = (Quaternion.CreateFromAxisAngle(Vector3.UnitY, nose), leans ?? Quaternion.Identity);
        var off = Vector3.Zero;
        if (head is { } there)
        {
            off = Vector3.Transform(new Vector3((float)(there.X - at.X), (float)(there.Y - at.Y), (float)(there.Z - at.Z)), Quaternion.Inverse(turn)) / size - Vector3.Transform(s_head, lies);
            if (!(off.Length() <= Leans)) off = Vector3.Zero;
        }
        var fits = new List<RideView>(Views.Count);
        while (fits.Count < Views.Count)
        {
            // From one cut to the next: all of a shot stands somewhere else, or none of it.
            var shot = Views.Skip(fits.Count).TakeWhile((view, i) => i == 0 || view.Blend > 0).ToArray();
            Vector3[] looks = [.. shot.Select(view => Vector3.Transform(view.Round, lies) + off)];
            Vector3[]? best = null;
            var worth = double.PositiveInfinity;
            foreach (var aside in s_asides)
            {
                if (aside.Worth >= worth) break;
                var round = Quaternion.CreateFromAxisAngle(Vector3.UnitY, aside.Turns * MathF.PI / 180);
                Vector3[] from = [.. shot.Select(view => Vector3.Transform(view.Round + Vector3.Transform(From(view) - view.Round, round) * aside.Near, lies) + off)];
                if (Lifted(from, looks) is not { } lift || aside.Worth + lift >= worth) continue;
                (best, worth) = (from, aside.Worth + lift);
                if (aside.Worth == 0 && lift <= Little) break;
            }
            if (best is null) return null;
            for (var i = 0; i < shot.Length; i++)
            {
                // The cut, and the way that begins with it.
                var sooner = Math.Abs(uneven) > Uneven && shot[i].At - Cuts is > -0.01 and < 0.1 ? Sooner : 0;
                fits.Add(Sees(shot[i].At - sooner, shot[i].Blend, looks[i], best[i], shot[i].Opens));
            }
        }
        return fits;

        // Lifts the cameras of a shot out of the ground, and says how far the highest. Null: too far.
        double? Lifted(Vector3[] from, Vector3[] looks)
        {
            var lifts = new double[from.Length];
            for (var tries = 0; tries < Tries; tries++)
            {
                var free = true;
                for (var i = 0; i < from.Length; i++)
                {
                    Lift(Short(from[i], looks[i]), i, i);
                    // Kiln goes from one to the next straight.
                    var places = i == 0 ? 0 : (int)Math.Ceiling(Vector3.Distance(from[i - 1], from[i]) * size / OnTheWay);
                    for (var k = 1; k < places; k++) Lift(Short(Vector3.Lerp(from[i - 1], from[i], k / (float)places), Vector3.Lerp(looks[i - 1], looks[i], k / (float)places)), i - 1, i);
                }
                if (free) return lifts.Max();
                if (lifts.Max() > Lifts) return null;

                void Lift(double by, int first, int last)
                {
                    if (by <= 0.001) return;
                    free = false;
                    for (var i = first; i <= last; i++) (lifts[i], from[i]) = (lifts[i] + by, from[i] + new Vector3(0, (float)by, 0));
                }
            }
            return null;
        }

        // How much higher a camera there has to be, in the metres of the table, to be out of the ground and to see over it.
        double Short(Vector3 from, Vector3 looks)
        {
            var most = 0.0;
            var places = Math.Max(1, (int)Math.Ceiling(Vector3.Distance(from, looks) * size * Until / Every));
            for (var i = 0; i <= places; i++)
            {
                var share = Until * i / places;
                // What lifts the camera lifts the way of the light only by the share that is left of it.
                if (Over(Vector3.Lerp(from, looks, (float)share)) is { } over) most = Math.Max(most, (Clear * (1 - share) - over) / (1 - share));
            }
            foreach (var side in (Vector3[])[new(Beside, 0, 0), new(-Beside, 0, 0), new(0, 0, Beside), new(0, 0, -Beside)])
                if (Over(from + side / size) is { } over) most = Math.Max(most, ClearBeside - over);
            return most / size;
        }

        // Metres over the ground.
        double? Over(Vector3 place)
        {
            var on = Vector3.Transform(place * size, turn);
            WorldPosition there = new(at.X + on.X, at.Y + on.Y, at.Z + on.Z);
            return there.Y - ground(there);
        }
    }

    /// <summary>Where a view is taken from, in the metres of the table.</summary>
    internal static Vector3 From(in RideView view)
    {
        var (side, down) = (view.Side * MathF.PI / 180, view.Down * MathF.PI / 180);
        return view.Round - view.Away * new Vector3(MathF.Sin(side) * MathF.Cos(down), -MathF.Sin(down), MathF.Cos(side) * MathF.Cos(down));
    }

    private static RideView Sees(double at, double blend, Vector3 looks, Vector3 from, float opens)
    {
        var way = looks - from;
        return new(at, blend, looks, 0, way.Length(), MathF.Atan2(way.X, way.Z) * 180 / MathF.PI, MathF.Asin(Math.Clamp(-way.Y / way.Length(), -1, 1)) * 180 / MathF.PI, opens);
    }
}
