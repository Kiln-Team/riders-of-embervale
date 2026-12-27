// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The camera of the scene in which a dragon is finished (<see cref="FinishShots"/>): the same picture on flat ground, never in the earth on any other, and none where there is no room.</summary>
public sealed class FinishShotsTests
{
    private static readonly WorldPosition Root = new(1000, 60, 1000);

    /// <summary>Where a view is taken from in the world, for one whose nose points that way.</summary>
    private static WorldPosition Eye(in RideView view, float nose, float size = 1)
    {
        var on = Vector3.Transform(FinishShots.From(view) * size, Quaternion.CreateFromAxisAngle(Vector3.UnitY, nose));
        return new(Root.X + on.X, Root.Y + on.Y, Root.Z + on.Z);
    }

    private static void Same(Vector3 wanted, Vector3 is_) => Assert.True(Vector3.Distance(wanted, is_) < 0.002f, $"{wanted} {is_}");

    [Fact]
    public void TheTableIsWhatItSays()
    {
        Same(new(-2.3f, 0.92f, 7.62f), FinishShots.From(FinishShots.Views[0]));
        Same(new(-6.5f, 1.8f, 7.1f), FinishShots.From(FinishShots.Views[^1]));
        // As Kiln takes it: the camera is so far behind what it looks at, by the way it looks.
        foreach (var view in FinishShots.Views)
        {
            var profile = DragonShots.Profile(view, new(7), EntityId.None);
            Same(FinishShots.From(view), view.Round - view.Away * Vector3.Transform(Vector3.UnitZ, profile.Rotation!.Value));
        }
        Assert.True(FinishShots.Views[0].At <= 0);
        Assert.All(FinishShots.Views.Zip(FinishShots.Views.Skip(1)), pair => Assert.True(pair.First.At < pair.Second.At));
        Assert.True(FinishShots.Views[^1].At + FinishShots.Views[^1].Blend <= FinishTimes.Ends + 0.05);
        // Three pictures: two cuts after the first.
        Assert.Equal(3, FinishShots.Views.Count(v => v.Blend == 0));
    }

    [Theory, InlineData(0f), InlineData(1.9f)]
    public void OnFlatGroundItIsTheTable(float nose)
    {
        foreach (var ground in (Func<WorldPosition, double?>[])[static _ => null, static _ => Root.Y])
        {
            var fits = FinishShots.For(Root, nose, 1, ground);
            Assert.NotNull(fits);
            Assert.All(fits.Zip(FinishShots.Views), pair => Same(FinishShots.From(pair.Second), FinishShots.From(pair.First)));
            Assert.All(fits.Zip(FinishShots.Views), pair => Assert.Equal((pair.Second.At, pair.Second.Blend, pair.Second.Opens), (pair.First.At, pair.First.Blend, pair.First.Opens)));
        }
    }

    public static TheoryData<string, double> Lands => new() { { "slope", 0.15 }, { "slope", -0.15 }, { "across", 0.2 }, { "across", -0.2 }, { "crater", 1.2 }, { "crater", 1.8 }, { "clods", 0.5 } };

    /// <summary>Metres over her root.</summary>
    private static double Land(string what, double much, double x, double z) => what switch
    {
        "slope" => much * z, "across" => much * x,
        // She lies in a bowl whose rim is nine metres off.
        "crater" => much * Math.Min(1, (x * x + z * z) / 81),
        _ => much * (0.5 + 0.5 * Math.Sin(2.1 * x) * Math.Cos(1.7 * z)),
    };

    [Theory, MemberData(nameof(Lands))]
    public void OnNoGroundItIsInTheEarthNorBehindIt(string what, double much)
    {
        foreach (var nose in (float[])[0, 2.4f])
        {
            double Ground(WorldPosition at) => Root.Y + Land(what, much, at.X - Root.X, at.Z - Root.Z);
            var fits = FinishShots.For(Root, nose, 1, at => Ground(at));
            Assert.NotNull(fits);
            foreach (var (view, table) in fits.Zip(FinishShots.Views))
            {
                var eye = Eye(view, nose);
                Assert.True(eye.Y - Ground(eye) >= FinishShots.Clear - 0.02, $"{what} {much}: {eye.Y - Ground(eye):0.00} m over the ground at {view.At:0.0} s");
                Same(table.Round, view.Round);
                // It is lifted and never lowered.
                Assert.True(eye.Y >= Eye(table, nose).Y - 0.002);
            }
            // Nor on the way from one to the next: Kiln goes there straight.
            foreach (var (from, to) in fits.Zip(fits.Skip(1)).Where(p => p.Second.Blend > 0))
                for (var u = 0f; u <= 1; u += 0.1f)
                {
                    var (a, b) = (Eye(from, nose), Eye(to, nose));
                    WorldPosition at = new(a.X + (b.X - a.X) * u, a.Y + (b.Y - a.Y) * u, a.Z + (b.Z - a.Z) * u);
                    Assert.True(at.Y - Ground(at) > 0, $"{what} {much}: in the earth on the way to {to.At:0.0} s");
                }
        }
    }

    // ------------------------------------------------------------------------------------------- where she really lies
    /// <summary>A piece of a ball, so wide and so deep, whose middle is there.</summary>
    private static double Bowl(double x, double z, double cx, double cz, double half, double deep)
    {
        var (r, far) = ((half * half + deep * deep) / (2 * deep), (x - cx) * (x - cx) + (z - cz) * (z - cz));
        return far < half * half ? r - deep - Math.Sqrt(r * r - far) : 0;
    }
    /// <summary>The crater of her dive (<see cref="HuntGround"/>): the hole and the bowl round it. She lies there with her nose turned so far from how she struck, and so far ahead of there.</summary>
    private static double Dive(double x, double z, double ahead, double turned)
    {
        z += ahead;
        var (u, w) = (Math.Cos(turned) * x - Math.Sin(turned) * z, Math.Sin(turned) * x + Math.Cos(turned) * z);
        return Math.Min(Bowl(u, w, 0, -1.5, HuntGround.DiveWide / 2, HuntGround.DiveDeep), Bowl(u, w, 0, -HuntGround.BowlBehind, HuntGround.BowlWide / 2, HuntGround.BowlDeep));
    }
    private static double Torn(double x, double z, double much, double other) =>
        much * (0.5 + 0.5 * Math.Sin(2.1 * x + other) * Math.Cos(1.7 * z - 0.6 * other)) * (0.6 + 0.4 * Math.Sin(0.83 * x - 1.3 * z + 2 * other));
    private static double Hump(double x, double z, double cx, double cz, double half, double high) => high * Math.Exp(-2.2 * ((x - cx) * (x - cx) + (z - cz) * (z - cz)) / (half * half));

    private static readonly Dictionary<string, Func<double, double, double>> s_holes = new()
    {
        ["torn"] = static (x, z) => Torn(x, z, 0.9, 1), ["down the slope"] = static (_, z) => -0.25 * z, ["up the slope"] = static (_, z) => 0.25 * z, ["across it"] = static (x, _) => 0.25 * x, ["across it, the other way"] = static (x, _) => -0.25 * x,
        ["her hole"] = static (x, z) => Dive(x, z, 0, 0) + Torn(x, z, 0.35, 2), ["half out of it"] = static (x, z) => Dive(x, z, 3, 0) + Torn(x, z, 0.35, 2),
        ["across her hole"] = static (x, z) => Dive(x, z, -2.5, 1.6) + Torn(x, z, 0.35, 3), ["the wrong way in her hole"] = static (x, z) => Dive(x, z, 0, Math.PI) + Torn(x, z, 0.35, 5),
        ["a pit"] = static (x, z) => 3 / (1 + Math.Exp(-(Math.Sqrt(x * x + (z - 2.5) * (z - 2.5)) - 8.2) / 0.35)), ["a narrow pit"] = static (x, z) => 3 / (1 + Math.Exp(-(Math.Sqrt(x * x + (z - 2.5) * (z - 2.5)) - 6) / 0.3)),
        // Between her root and her head: that is what took Kiln's camera into her.
        ["a hump under her neck"] = static (x, z) => Hump(x, z, -0.4, 2.8, 1.1, 0.55), ["a hump beside her"] = static (x, z) => Hump(x, z, -3.4, 6.2, 1.2, 1.5),
        ["a wall"] = static (x, _) => x < -6 ? 8 : 0, ["a near wall"] = static (x, _) => x < -4 ? 8 : 0,
    };
    public static TheoryData<string> Holes => [.. s_holes.Keys];

    /// <summary>How she leans there, as the hunt has it: by what is under her ends and her sides, and no more than 14 degrees.</summary>
    private static Quaternion Leans(Func<double, double, double> land)
    {
        static float Slope(double rise, double over) => (float)Math.Clamp(Math.Atan2(rise, over), -14 * Math.PI / 180, 14 * Math.PI / 180);
        return Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitX, -Slope(land(0, 3.5) - land(0, -3.5), 7)) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -Slope(land(-3, 0) - land(3, 0), 6)));
    }

    /// <summary>Where there is anything of her at any time of the scene, in blocks of half a metre: x from -9 on, 24 of them, then y from 0 on, 12, then z from -2 on, 28; from her own skin in her own clip (out/dragon/finish/looks/cam/blocks.py).</summary>
    private static readonly byte[] s_her = Convert.FromBase64String(
        "ADx/APw/APz/APzvAPiHAPABAMABAAABAAAAAAAAAAAAAAAAAJz/APw/APz/APz/APjHAPAHAOAAAAAAAAAAAAAAAAAAAAAAAN7/AP4/AP7/APz/APjPAPgHAHAAAAAAAAAAAAAAAAAAAAAAAN4nAP4fAP7/AP7/APzPAPgPAHgGADAAAAAAAAAAAAAAAAAAAJ8HAD8PAP//AP7/AP7/APz/AHgOAAAA" +
        "AAAAAAAAAAAAAAAAAA8PAL8fAP//AP/5AP//AP7/APgfAAAAAAAAAAAAAAAAAAAAAIcfAL8fAP//AP/5AP/3AP//AIA/AAAAAAAAAAAAAAAAAAAAAIMPAOO/APP/gP/9gP/5gOf/AIA/AAAAAAAAAAAAAAAAAAAAAAAPAICfAMD/gMH/gMD/gIC/AAAfAAAAAAAAAAAAAAAAAAAAAIAHAIAPAIAPAIAP" +
        "AIAPAIAPAAAPAAACAAAAAAAAAAAAAAAAAIAHAIAPAIAPAIAPAIAPAAAPAAAHAAACAAAAAAAAAAAAAAAAAMAHAMAHAMAHAMAHAIAHAAAHAAADAAAAAAAAAAAAAAAAAAAAAMADAMADAMADAIADAIADAAACAAAAAAAAAAAAAAAAAAAAAAAAAMADAMADAMADAIADAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AMADAMADAMADAIABAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAMADAMADAMADAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAOADAOADAIABAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAOABAOABAIABAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAMABAMABAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
        "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA");

    private static bool InHer(Vector3 at)
    {
        var (x, y, z) = ((int)MathF.Floor((at.X + 9) * 2), (int)MathF.Floor(at.Y * 2), (int)MathF.Floor((at.Z + 2) * 2));
        return x is >= 0 and < 24 && y is >= 0 and < 12 && z is >= 0 and < 28 && ((z * 12 + y) * 24 + x) is var bit && (s_her[bit / 8] >> bit % 8 & 1) != 0;
    }

    /// <summary>Where the camera is at any second, in metres from her root, in the axes of her heading: from view to view as Kiln goes.</summary>
    private static Vector3 At(IReadOnlyList<RideView> fits, double t)
    {
        Vector3? at = null;
        for (var i = 0; i < fits.Count && fits[i].At <= t; i++)
        {
            var (to, till) = (FinishShots.From(fits[i]), i + 1 < fits.Count ? Math.Min(t, fits[i + 1].At) : t);
            at = fits[i].Blend == 0 || at is not { } was ? to : Vector3.Lerp(was, to, DragonFlight.Soft((float)Math.Clamp((till - fits[i].At) / fits[i].Blend, 0, 1)));
        }
        return at!.Value;
    }

    [Fact]
    public void HerBlocksAreHer()
    {
        // Her head, her breast; and nothing where the cameras stand on flat ground.
        Assert.True(InHer(new(-0.89f, 0.79f, 5.41f)) && InHer(new(0, 1, 2)));
        Assert.All(FinishShots.Views, view => Assert.False(InHer(FinishShots.From(view))));
    }

    /// <summary>Wherever she lies, in every tenth of a second: never in the ground, never in her.</summary>
    [Theory, MemberData(nameof(Holes))]
    public void WhereverSheLiesTheCameraIsNeitherInTheGroundNorInHer(string where)
    {
        var land = s_holes[where];
        var (leans, high) = (Leans(land), land(0, 0));
        foreach (var (nose, uneven) in ((float, float)[])[(0, 0), (2.4f, 0.5f)])
        {
            var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, nose);
            // The ground is the same one in the axes of her heading.
            double? Ground(WorldPosition at)
            {
                var on = Vector3.Transform(new Vector3((float)(at.X - Root.X), 0, (float)(at.Z - Root.Z)), Quaternion.Inverse(turn));
                var over = at.Y - Root.Y - (land(on.X, on.Z) - high);
                // As on the screen: it is looked for from three metres over the place, and no farther than nine down.
                return over < -3 ? at.Y + 3 : over > 6 ? null : at.Y - over;
            }
            var head = Vector3.Transform(Vector3.Transform(new(-0.89f, 0.79f, 5.41f), leans), turn);
            var fits = FinishShots.For(Root, nose, 1, Ground, new(Root.X + head.X, Root.Y + head.Y, Root.Z + head.Z), uneven, new FinishView(new(7), 1, Root, nose, 0, true, Player: new(2), Spear: new(84317)).Lies(turn * leans).Leans);
            Assert.NotNull(fits);
            Assert.Equal(FinishShots.Views.Count, fits.Count);
            for (var t = 0.0; t < FinishTimes.Ends; t += 0.1)
            {
                var eye = At(fits, t);
                var over = eye.Y - (land(eye.X, eye.Z) - high);
                Assert.True(over > 0.12, $"{where}: {over:0.00} m over the ground at {t:0.0} s");
                Assert.False(InHer(Vector3.Transform(eye, Quaternion.Inverse(leans))), $"{where}: in her at {t:0.0} s, {eye}");
            }
        }
    }

    [Theory, InlineData(0f, 0f, 0f), InlineData(1.1f, 14f, 0f), InlineData(-2.5f, -14f, 14f), InlineData(3f, 5f, -9f)]
    public void HowSheLeansGoesOverTheLineAsItIs(float nose, float up, float right)
    {
        Quaternion heading = Quaternion.CreateFromAxisAngle(Vector3.UnitY, nose),
            leans = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -up * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -right * MathF.PI / 180);
        var view = new FinishView(new(7), 1, Root, nose, 0, true).Lies(heading * leans);
        Assert.True(view.Sound);
        var line = new NetWriter();
        view.Encode(line);
        var read = new NetReader(line.ToArray());
        Assert.Equal(view, FinishView.Decode(ref read));
        // The head is the farthest that the film goes by: a hand's breadth at most, and that is made up for by where it is seen.
        Vector3 head = new(-0.89f, 0.79f, 5.41f);
        Assert.InRange(Vector3.Distance(Vector3.Transform(head, leans), Vector3.Transform(head, view.Leans)), 0, 0.2f);
    }

    [Theory, InlineData(0f, 0), InlineData(0.3f, 0), InlineData(-0.25f, 0), InlineData(0.45f, 0.42), InlineData(-0.9f, 0.42)]
    public void WhereTheyStandHigherOrLowerThanSheItCutsSoonerToTheBlow(float uneven, double sooner)
    {
        var fits = FinishShots.For(Root, 0, 1, static _ => null, null, uneven)!;
        Assert.All(fits.Zip(FinishShots.Views), pair =>
        {
            Assert.Equal(pair.Second.At - (Math.Abs(pair.Second.At - FinishShots.Cuts) < 0.1 ? sooner : 0), pair.First.At, 6);
            Same(FinishShots.From(pair.Second), FinishShots.From(pair.First));
        });
        Assert.All(fits.Zip(fits.Skip(1)), pair => Assert.True(pair.First.At < pair.Second.At));
    }

    /// <summary>Only the shot that has no room there stands somewhere else, and it still looks at the same place. Shut in on all sides there is no film.</summary>
    [Fact]
    public void AtAWallItStandsNearer()
    {
        var fits = FinishShots.For(Root, 0, 1, static at => at.X - Root.X < -6 ? Math.Min(Root.Y + 8, at.Y + 3) : Root.Y)!;
        Assert.All(fits.Zip(FinishShots.Views), pair => Same(pair.Second.Round, pair.First.Round));
        Assert.All(fits.Zip(FinishShots.Views).Where(p => p.Second.At < FinishSeen.Wide), pair => Same(FinishShots.From(pair.Second), FinishShots.From(pair.First)));
        Assert.All(fits.Where(v => v.At >= FinishSeen.Wide), view => Assert.True(FinishShots.From(view).X > -5.7f));
        Assert.Null(FinishShots.For(Root, 0, 1, static at => at.Y + 3));
    }

    [Fact]
    public void ItGoesByHerHeadWhereSheLiesOnASlope()
    {
        const float nose = 0.8f;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, nose);
        IReadOnlyList<RideView> With(Vector3 head)
        {
            var on = Vector3.Transform(head, turn);
            return FinishShots.For(Root, nose, 1, static _ => null, new(Root.X + on.X, Root.Y + on.Y, Root.Z + on.Z))!;
        }
        Vector3 lies = new(-0.89f, 0.79f, 5.41f), off = new(0.1f, 0.6f, -0.2f);
        Assert.All(With(lies).Zip(FinishShots.Views), pair => Same(pair.Second.Round, pair.First.Round));
        Assert.All(With(lies + off).Zip(FinishShots.Views), pair => { Same(pair.Second.Round + off, pair.First.Round); Same(FinishShots.From(pair.Second) + off, FinishShots.From(pair.First)); });
        // That can't be her head: she isn't drawn there yet.
        Assert.All(With(new(0, 6, 0)).Zip(FinishShots.Views), pair => Same(pair.Second.Round, pair.First.Round));
    }
}
