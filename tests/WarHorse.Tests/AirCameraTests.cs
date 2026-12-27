// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The numbers of the view in the air, on the flights they are for. The camera here is a small one of the tests' own, which follows them as Kiln is asked to.</summary>
public sealed class AirCameraTests
{
    private static readonly Wings Wings = Mounts.Find("pegasus")!.Air!.Wings;
    private static readonly AirMarks Marks = Mounts.Find("pegasus")!.Air!.Marks;
    private static readonly AirCamera Full = Marks.Camera(FlightFeel.Full)!, Calm = Marks.Camera(FlightFeel.Calm)!;
    private readonly record struct Seen(double T, double Speed, double Back, double Opens, double Lead, double Aside, double Trembles);

    /// <summary>Two easings, one after the other, that together take so long.</summary>
    internal sealed class Eased(double seconds)
    {
        private double? _first, _value;

        internal double Step(double wanted, double dt)
        {
            var share = 1 - Math.Exp(-dt / Math.Max(1e-3, seconds / 4));
            _first = (_first ?? wanted) + (wanted - (_first ?? wanted)) * share;
            _value = (_value ?? wanted) + (_first.Value - (_value ?? wanted)) * share;
            return _value.Value;
        }
    }

    private static List<Seen> Watch(AirCamera camera, Air air)
    {
        var (back, opens, x, y, z) = (new Eased(camera.Eases), new Eased(camera.Eases), new Eased(camera.Leads.Ease), new Eased(camera.Leads.Ease), new Eased(camera.Leads.Ease));
        return [.. air.Rows.Select(r =>
        {
            var speed = r.Velocity.Length();
            var view = camera.At(speed);
            var ahead = r.Velocity * (float)camera.Leads.Seconds;
            if (ahead.Length() > camera.Leads.Most) ahead *= (float)camera.Leads.Most / ahead.Length();
            var lead = new Vector3((float)x.Step(ahead.X, air.Dt), (float)y.Step(ahead.Y, air.Dt), (float)z.Step(ahead.Z, air.Dt));
            return new Seen(r.T, speed, back.Step(view.Back, air.Dt), opens.Step(view.Opens, air.Dt), lead.Length(), (lead - ahead).Length(), view.Trembles);
        })];
    }

    /// <summary>All there is in one flight: along, full power, a full dive, out of it, up, beats, a tight turn, to a stand.</summary>
    private static Air Ride()
    {
        var air = new Air(14) { Rules = WindRules.Of(new HorseRules { HorsesTire = false }) };
        air.Fly(2);
        air.Fly(4, 1, sprint: true);
        air.Pitch = -90;
        air.Fly(4);
        air.Pitch = Wings.LevelLook;
        air.Fly(3);
        air.Pitch = 60;
        air.Fly(2.5);
        air.Pitch = Wings.LevelLook;
        air.Fly(3, beating: true);
        air.Fly(2, side: 1);
        return air.Fly(4, -1, sprint: true);
    }

    private static double Quickest(List<Seen> seen, Func<Seen, double> of) => seen.Zip(seen.Skip(1), (a, b) => Math.Abs(of(b) - of(a)) / (b.T - a.T)).Max();

    /// <summary>At the pace of a glide it is the view of the ground, to the metre; a boost opens it, a dive still more, a hover brings it near.</summary>
    [Fact]
    public void FullIsFeltAndNeverJumps()
    {
        for (var speed = 14.0; speed <= 17; speed++) Assert.Equal((0, 0, 0), (Full.At(speed).Back, Full.At(speed).Opens, Full.At(speed).Trembles));
        var seen = Watch(Full, Ride());
        Assert.InRange(seen.Max(s => s.Speed), 42, 45.1);
        Assert.InRange(seen.Max(s => s.Opens), 14.5, 17);
        Assert.InRange(seen.Max(s => s.Back), 3, 3.6);
        Assert.InRange(seen[^1].Back, -1, -0.9);
        Assert.InRange(seen[^1].Opens, 0, 0.01);
        Assert.InRange(seen[^1].Lead, 0, 0.05);
        Assert.True(Quickest(seen, s => s.Opens) < 14, $"opens {Quickest(seen, s => s.Opens):0.0} degrees a second");
        Assert.True(Quickest(seen, s => s.Back) < 3, $"moves {Quickest(seen, s => s.Back):0.0} m/s");
        Assert.True(Quickest(seen, s => s.Lead) < 6, $"leads {Quickest(seen, s => s.Lead):0.0} m/s");
        // Fast is where it begins, and it is never more than a tremble.
        Assert.All(seen, s => Assert.True(s.Trembles == 0 || s.Speed > 29));
        Assert.InRange(seen.Max(s => s.Trembles), 0.015, 0.022);
    }

    /// <summary>Sprint and forward out of a glide: within a second one sees it, and it is all there soon after the speed is.</summary>
    [Fact]
    public void ABoostOpensThePicture()
    {
        var seen = Watch(Full, new Air(14).Fly(4, 1, sprint: true));
        double At(double t) => seen.First(s => s.T >= t).Opens;
        Assert.InRange(At(1), 2, 8);
        Assert.InRange(At(2), 8, 11);
        Assert.InRange(At(3.5), 10.5, 11.1);
        Assert.InRange(Full.At(24).Opens, 5.5, 6.5);
        Assert.InRange(Full.At(31).Opens, 10.5, 11.5);
        Assert.InRange(Full.At(45).Opens, 16, 18);
        Assert.InRange(Full.At(31).Trembles, 0.001, 0.006);
    }

    /// <summary>Whoever gets sick needs less of everything, and nothing that shakes or tilts.</summary>
    [Fact]
    public void CalmIsHalfOfItAtMost()
    {
        var (full, calm) = (Full, Calm);
        for (var speed = 0.0; speed <= Wings.Fastest; speed += 0.5)
        {
            var (a, b) = (full.At(speed), calm.At(speed));
            Assert.True(b.Opens <= a.Opens / 2 + 1e-9 && Math.Abs(b.Back) <= Math.Abs(a.Back) + 1e-9, $"{speed} m/s");
            Assert.Equal(0, b.Trembles);
        }
        Assert.Equal(default, calm.Tilts);
        Assert.All(Enum.GetValues<AirPush>(), push => Assert.Equal(default, calm.Of(push)));
        var (ride, seen) = (Watch(full, Ride()), Watch(calm, Ride()));
        Assert.True(Quickest(seen, s => s.Opens) < 0.4 * Quickest(ride, s => s.Opens));
        Assert.True(Quickest(seen, s => s.Back) < 0.6 * Quickest(ride, s => s.Back));
        Assert.True(Quickest(seen, s => s.Lead) < 0.6 * Quickest(ride, s => s.Lead));
    }

    /// <summary>In a sharp turn the view comes a little after the animal, on a straight way it doesn't.</summary>
    [Fact]
    public void ItTrailsInATurnAndNotOnAStraightWay()
    {
        var straight = Watch(Full, new Air(24).Fly(4, 1, sprint: true));
        Assert.InRange(straight[^1].Aside, 0, 0.1);
        Assert.InRange(straight[^1].Lead, 4.4, 4.8);
        var turn = Watch(Full, new Air(24).Fly(4, 1, 1, sprint: true));
        Assert.InRange(turn[^1].Aside, 0.6, 2.6);
    }

    /// <summary>In Kiln's words it is the same view, and Kiln takes no more than sixteen rows of rising speeds. Equal flights get the very same list, or each step would ask anew.</summary>
    [Fact]
    public void KilnIsToldTheSame()
    {
        var air = SaddlePolicy.InFlight(SaddlePolicy.Steady(BodyFraming.Orbit(new EntityId(2048), Mounts.Default.CameraBounds, 1f, viewAngleDegrees: 55)), 1, Mounts.Find("pegasus")!.Air!.Looks.Pivot.Y);
        foreach (var camera in new[] { Full, Calm })
        {
            var told = LiveAirCamera.Of(air, camera);
            Assert.Equal((air.Distance, air.OffsetLocal, air.OffsetWorldY), (told.Distance, told.OffsetLocal, told.OffsetWorldY));
            var rows = Assert.IsAssignableFrom<IReadOnlyList<CameraSpeedRow>>(told.BySpeed);
            Assert.InRange(rows.Count, 2, 16);
            Assert.Equal(camera.BySpeed.Select(v => (v.Speed, v.Back, v.Opens, v.Trembles)),
                rows.Select(r => (Math.Round((double)r.MetresPerSecond, 3), Math.Round((double)r.AddMetres, 3), Math.Round((double)r.AddDegrees, 3), Math.Round((double)r.TrembleMetres, 4))));
            Assert.All(rows.Zip(rows.Skip(1)), p => Assert.True(p.First.MetresPerSecond < p.Second.MetresPerSecond));
            Assert.Same(rows, LiveAirCamera.Of(air, camera).BySpeed);
            Assert.Equal(told, LiveAirCamera.Of(air, camera));
            Assert.Equal(camera.Eases, told.SpeedEase.TotalSeconds, 0.001);
            Assert.Equal((camera.Leads.Seconds, camera.Leads.Most), (Math.Round((double)told.Lead!.Seconds, 3), Math.Round((double)told.Lead.MostMetres, 3)));
        }
        var tilt = LiveAirCamera.Of(air, Full).Tilt!;
        Assert.Equal((6.5, 8), (Math.Round(90.0 * tilt.DegreesPerTurnRate, 3), tilt.MostDegrees));
        Assert.Null(LiveAirCamera.Of(air, Calm).Tilt);
        // The view goes back as the animal pulls away in a boost, up with a beat, and on towards it at a hit.
        Assert.True(LiveAirCamera.Way(Full.Boost).Z < -0.3f && LiveAirCamera.Way(Full.Hit).Z > 0.2f);
        Assert.True(LiveAirCamera.Way(Full.TakeOff).Y > 0.1f && LiveAirCamera.Way(Full.Landing).Y < -0.1f);
    }

    [Fact]
    public void OffIsTheViewOfTheGround() => Assert.Null(Marks.Camera(FlightFeel.Off));

    /// <summary>The view turns about a point ahead of the animal: looked at from the side, which is the worst, it still is well within the picture.</summary>
    [Fact]
    public void TheAnimalStaysInThePicture()
    {
        const double Angle = 55;
        var ground = BodyFraming.Orbit(new EntityId(2048), Mounts.Default.CameraBounds, 1f, viewAngleDegrees: (float)Angle).Distance;
        foreach (var camera in new[] { Full, Calm })
            for (var speed = 0.0; speed <= Wings.Fastest; speed += 0.5)
            {
                var view = camera.At(speed);
                var off = Math.Min(camera.Leads.Most, speed * camera.Leads.Seconds);
                var share = Math.Atan(off / (ground + view.Back)) * 180 / Math.PI / ((Angle + view.Opens) / 2);
                Assert.True(share < 0.8, $"{share:0.00} of the way to the edge at {speed} m/s, {ground:0.0} m away on the ground");
                Assert.True(ground + view.Back > 4, $"{ground + view.Back:0.0} m");
            }
    }

    /// <summary>What passes through it by itself is small, and over before the next one: held Jump doesn't make it swing.</summary>
    [Fact]
    public void PushesAreSmallAndOver()
    {
        foreach (var push in Enum.GetValues<AirPush>().Except([AirPush.None, AirPush.Opens, AirPush.Tops, AirPush.Brakes, AirPush.Stays, AirPush.Falls]))
        {
            var kick = Full.Of(push);
            Assert.InRange(Math.Sqrt(kick.Up * kick.Up + kick.Back * kick.Back), 0.1, push is AirPush.Boosts or AirPush.Hits ? 0.4 : 0.2);
            Assert.True(kick.Rises > 0 && kick.Falls >= kick.Rises);
        }
        // Those only a dragon has.
        Assert.Equal((default, default, default, default, default), (Full.Opening, Full.Top, Full.Brake, Full.Knock, Full.Hangs));
        // A boost pushes it back for longer than anything else, and it comes home easily.
        Assert.Equal(Full.Boost.Back, Enum.GetValues<AirPush>().Max(p => Full.Of(p).Back));
        Assert.True(Full.Boost.Falls > 3 * Full.Boost.Rises);
        Assert.True(Full.Boost.Rises + Full.Boost.Falls < Wings.StrokeWait);
        // It is hardest with the stroke, and gone as the next one presses.
        var beat = Full.Beat;
        Assert.Equal(Wings.PressesFor / 2, beat.Rises, 0.02);
        Assert.True(beat.Rises + beat.Falls < Wings.BeatWait);
    }

    private static CameraResult Said(bool ok, ulong lease) => new(ok, ok ? null : "no", ok ? CameraReason.None : CameraReason.Busy, new CameraLease(lease, CameraEndpoint.Remote, new EntityId(1), 1), 1, CameraCommitScope.None);

    /// <summary>Kiln up to 33.29 refuses a first view that goes by her speed: one's own dragon was flown with the game's near view because of it.</summary>
    [Fact]
    public void AFirstViewIsPlain()
    {
        var still = new CameraProfile(new EntityId(7), 19, new Vector3(0, 3, 1), 5.5f);
        Assert.Null(LiveAirCamera.Plain(new CameraOverride(Profile: still)));
        var whole = new CameraOverride(Profile: LiveAirCamera.Of(still, DragonShots.Air), Lens: new CameraLens(60));
        var plain = LiveAirCamera.Plain(whole);
        Assert.NotNull(plain);
        Assert.Equal((null, null, null), (plain.Profile!.BySpeed, plain.Profile.Lead, plain.Profile.Tilt));
        Assert.Equal(whole with { Profile = null }, plain with { Profile = null });
        Assert.Equal((still.Follow, still.Distance, still.OffsetLocal), (plain.Profile.Follow, plain.Profile.Distance, plain.Profile.OffsetLocal));
    }

    [Fact]
    public async Task TheWholeViewFollowsThePlainOne()
    {
        var asked = new List<ulong>();
        Task<CameraResult> Whole(CameraLease lease, Func<CameraResult> answer) { asked.Add(lease.Value); return Task.FromResult(answer()); }

        var all = Said(true, 5);
        Assert.Same(all, await LiveSaddlePresentationHost.FirstPlain(Task.FromResult(Said(true, 5)), l => Whole(l, () => all)));
        // The plain one is there: whatever becomes of the other, its lease is kept, or nobody could end it.
        var there = Said(true, 6);
        Assert.Same(there, await LiveSaddlePresentationHost.FirstPlain(Task.FromResult(there), l => Whole(l, () => Said(false, 6))));
        Assert.Same(there, await LiveSaddlePresentationHost.FirstPlain(Task.FromResult(there), l => Whole(l, () => throw new InvalidOperationException())));
        Assert.Equal([5ul, 6, 6], asked);
        // And where the plain one doesn't come, nothing follows.
        Assert.False((await LiveSaddlePresentationHost.FirstPlain(Task.FromResult(Said(false, 0)), l => Whole(l, () => all))).Ok);
        Assert.Equal(3, asked.Count);
    }
}
