// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using System.Text;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The horse whose ride was accepted on 2026-12-22, before horses had gifts, in numbers: written down by the code of that day
/// (todays-horse.txt, commit 1bffe75). A horse with nothing but average gifts goes, tires and hits exactly so.</summary>
public sealed class TodaysHorseTests
{
    private static Blow Rear => Mounts.Default.Fights.Front!;
    private static Blow Kick => Mounts.Default.Fights.Behind!;

    private const double Dt = 1 / 30.0;

    [Fact]
    public void AnAverageHorseIsTheHorseOfThatDay()
    {
        var now = Numbers();
        var file = Path.Combine(AssetAndProjectTests.RepoRoot, "tests", "WarHorse.Tests", "todays-horse.txt");
        var then = File.ReadAllLines(file);
        Assert.Equal(then.Length, now.Count);
        for (var i = 0; i < then.Length; i++)
        {
            string[] a = then[i].Split(' '), b = now[i].Split(' ');
            Assert.Equal(a[0], b[0]);
            for (var n = 1; n < a.Length; n++)
                Assert.True(Math.Abs(double.Parse(a[n], CultureInfo.InvariantCulture) - double.Parse(b[n], CultureInfo.InvariantCulture)) < 1e-6, $"{then[i]} is now {now[i]}");
        }
    }

    private static List<string> Numbers()
    {
        List<string> lines = [];
        void Note(string what, params double[] values) => lines.Add(what + string.Concat(values.Select(v => " " + v.ToString("0.0000000", CultureInfo.InvariantCulture))));

        // One long ride: all gaits, turns, a hard stop, a jump, out of breath at the end.
        var horse = new Handling(Mounts.Default.Reins);
        var wind = new HorseWind(Mounts.Default.Gaits);
        var rules = WindRules.Of(new HorseRules());
        horse.Take(0, 0, 10);
        ulong step = 10;
        double speed = 0, yaw = 0;
        void Ride(string what, double seconds, Vector2 stick, bool sprint = false, bool air = false, RiderStance stance = RiderStance.None)
        {
            for (var i = 1; i <= (int)Math.Round(seconds / Dt); i++)
            {
                step++;
                var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump,
                    step, step, stick, Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
                var order = horse.Step(new HandlingStep(Dt, keys, stance, speed, yaw, air, false, Winded: wind.Spent));
                wind.Carry(Dt, horse.Pace, rules);
                (speed, yaw) = (order.Move == Vector2.Zero ? 0 : order.Speed, horse.Heading);
                if (i % 6 == 0) Note(what, horse.Pace, horse.Turn, horse.Heading, horse.Bend, horse.HardStop, order.Speed, wind.Share);
            }
        }
        Ride("walk", 1.2, new(0, 0.3f));
        Ride("trot", 1.6, new(0.2f, 0.6f));
        Ride("canter", 2, Vector2.UnitY);
        Ride("canter-right", 1.6, Vector2.Normalize(new(1, 1)));
        Ride("gallop", 2.4, Vector2.UnitY, sprint: true);
        Ride("gallop-left", 2, Vector2.Normalize(new(-1, 1)), sprint: true);
        Ride("air", 0.8, new(1, 0), sprint: true, air: true);
        Ride("stop", 1.6, -Vector2.UnitY);
        Ride("on-the-spot", 1, Vector2.UnitX);
        Ride("back", 1, -Vector2.UnitY);
        Ride("aside", 1, Vector2.UnitX, stance: RiderStance.Guards);
        Ride("long-gallop", 32, Vector2.UnitY, sprint: true);
        Ride("runs-out", 3, Vector2.Zero);

        foreach (var level in (int[])[1, 5, 12, 25, 40])
        {
            Note("rear", level, Balance.Damage(Rear, level, 1));
            Note("kick", level, Balance.Damage(Kick, level, 1));
            foreach (var pace in (double[])[5.4, 7.5, 9, 12, 13]) Note("trample", level, pace, Balance.TrampleDamage(Mounts.Default, pace, level, 1));
            Note("alone", level, Balance.AloneFactor(level, 1));
        }
        foreach (var amount in (int[])[1, 7, 50, 333]) Note("hit", amount, HorseGuard.Softened(amount, 1), HorseGuard.Softened(amount, 1.5));
        return lines;
    }
}
