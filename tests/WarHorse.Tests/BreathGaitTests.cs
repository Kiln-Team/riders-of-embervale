// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What costs an animal its breath on the ground: a sprint its rider asks for, and nothing else. Seen on a horse with the best gifts
/// (seen in the game): its canter was faster than the speed at which an average horse still counts as galloping, so it went on spending its breath
/// after its first sprint.</summary>
public sealed class BreathGaitTests
{
    private const double Dt = 1 / 60.0;

    public static TheoryData<string, string> Animals
    {
        get
        {
            var all = new TheoryData<string, string>();
            foreach (var mount in Mounts.All)
                foreach (var who in new[] { "best", "average", "worst" }) all.Add(mount.Key, who);
            return all;
        }
    }

    /// <summary>One animal under a rider who holds forward, with its breath as <see cref="Ride"/> counts it.</summary>
    private sealed class Run
    {
        private readonly Handling _handling;
        private readonly WindRules _rules;
        private readonly double _slope;
        private double _speed;
        private ulong _step;

        internal Run(string animal, string who, double slope = 0)
        {
            var mount = Mounts.All.Single(m => m.Key == animal);
            var gift = who switch { "best" => 1.0, "worst" => 0.0, _ => 0.5 };
            var needs = who switch { "best" => new CareNeeds(1, 1, 1), "worst" => new CareNeeds(0, 0, 0), _ => new CareNeeds(0.7, 0.7, 0.7) };
            Own = HorseNumbers.Of(new HorseGifts(gift, gift, gift, gift, gift, gift), mount).WithCare(needs.Factors(CareRules.Default));
            (_rules, _slope, Gallops) = (WindRules.Of(new HorseRules(), Own), slope * Math.PI / 180, mount.Gaits.InsteadOf(HorseGait.Gallop) == HorseGait.Gallop);
            _handling = new(mount.Reins, Own, mount.Hills);
            Wind = new(mount.Gaits);
        }

        internal HorseNumbers Own { get; }
        internal HorseWind Wind { get; }
        internal WindRules Rules => _rules;
        /// <summary>It has a gallop at all: the turtle doesn't, and never tires.</summary>
        internal bool Gallops { get; }
        internal double Pace => _handling.Pace;

        /// <summary>Seconds until <paramref name="done"/>, or <paramref name="most"/>.</summary>
        internal double Goes(double most, bool sprint, Func<bool>? done = null, Action? each = null)
        {
            for (var t = 0.0; t < most; t += Dt)
            {
                if (done?.Invoke() == true) return t;
                var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint, ++_step, _step,
                    Vector2.UnitY, Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
                _speed = _handling.Step(new HandlingStep(Dt, keys, RiderStance.None, _speed, 0, false, false, Winded: Wind.Spent, Slope: _slope)).Speed;
                Wind.Carry(Dt, _handling.EffortPace, _rules, _handling.UphillStrain);
                each?.Invoke();
            }
            return most;
        }
    }

    [Theory]
    [MemberData(nameof(Animals))]
    public void WithoutTheSprintKeyItNeverSpendsItsBreath(string animal, string who)
    {
        foreach (var slope in new[] { 0.0, -8, -16, -24, 12 })
        {
            var run = new Run(animal, who, slope);
            run.Goes(20, sprint: false, each: () => Assert.False(run.Wind.Straining, $"fresh, {slope} degrees, {run.Pace:0.00} m/s"));
            Assert.Equal(1, run.Wind.Share);

            // Out of a sprint: the moment the key is up it costs nothing any more.
            run.Goes(5, sprint: true);
            run.Goes(20, sprint: false, each: () => Assert.False(run.Wind.Straining, $"after a sprint, {slope} degrees, {run.Pace:0.00} m/s"));
        }
    }

    [Theory]
    [MemberData(nameof(Animals))]
    public void ASprintCostsEveryOneOfThemAndLastsAsLongAsItsStaminaSays(string animal, string who)
    {
        var run = new Run(animal, who);
        if (!run.Gallops)
        {
            run.Goes(60, sprint: true);
            Assert.Equal(1, run.Wind.Share);
            return;
        }
        var spent = run.Goes(200, sprint: true, () => run.Wind.Spent);
        // It takes a few seconds until it gallops: those are free.
        Assert.InRange(spent, run.Rules.Lasts, run.Rules.Lasts + 6);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OutOfBreathItGetsItBackAtACanterWithTheKeyHeldOrNot(bool held)
    {
        foreach (var mount in Mounts.All)
            foreach (var who in new[] { "best", "average", "worst" })
                foreach (var slope in new[] { 0.0, -12 })
                {
                    var run = new Run(mount.Key, who, slope);
                    if (!run.Gallops) continue;
                    run.Goes(200, sprint: true, () => run.Wind.Spent);
                    Assert.True(run.Wind.Spent, $"{mount.Key} {who}");
                    var most = HorseWind.BackAt * run.Rules.Returns / HorseWind.AtCanter + HorseWind.WaitsFor + 4;
                    var back = run.Goes(most, held, () => !run.Wind.Spent);
                    Assert.True(back < most, $"{mount.Key} {who}, {slope} degrees: still {run.Wind.Share:0.00} after {back:0} s at {run.Pace:0.00} m/s");
                }
    }

    [Fact]
    public void AnAverageHorseGallopsAsLongAsBefore()
    {
        var (horse, own) = (Mounts.Default, HorseNumbers.Average);
        var handling = new Handling(horse.Reins, own, horse.Hills);
        handling.Take(0, horse.Reins.Gallop, 0);
        var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint, 1, 1, Vector2.UnitY, Vector3.UnitZ, PlayerInputButtons.Sprint, 0, 0);
        handling.Step(new HandlingStep(Dt, keys, RiderStance.None, horse.Reins.Gallop, 0, false, false));
        Assert.Equal(handling.Pace, handling.EffortPace);
    }
}
