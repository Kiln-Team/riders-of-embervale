// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>One gait into the next in step: it goes on where the last one is in its stride (<c>made.in_step</c>). And the gaits that may not follow each other right away (<c>next</c>).</summary>
public sealed class InStepTests
{
    private const double Dt = 1 / 60.0;
    private const string Key = "pacer", Step = """, "made": {"in_step": {"strides": 4}}""", Straight = "'canter': {'other_lead': false}, 'gallop': {'other_lead': false}";

    private static string Text(string gaits, string made) => $$$$"""
        {"format": 1, "key": "pacer", "like": "horse", "order": 60, "words": "any", "coats": [{"key": "dapple", "model": "models/pacer"}], "parts": {"armour": false, "herds": false}, "gaits": {{{{{gaits.Replace('\'', '"')}}}}}{{{{made}}}}}
        """;

    private sealed class Pacer : IDisposable
    {
        private readonly IDisposable _lives;
        private readonly HorseLegs _legs;
        internal readonly Mount Mount;
        internal double Time;
        internal readonly List<(double At, Legs Shows, double Share, bool Anew, uint State, int? Number, bool On)> Way = [];

        internal Pacer(string gaits = Straight, string made = Step)
        {
            _lives = Mounts.With(Key, Text(gaits, made));
            Mount = Mounts.Find(Key) ?? throw new InvalidOperationException(string.Join("; ", Mounts.Faults));
            _legs = new(Mount);
        }

        internal void At(double pace, double seconds, double bend = 0, bool mixes = true, double water = 0)
        {
            for (var end = Time + seconds - 1e-9; Time < end; Time += Dt)
            {
                var shows = _legs.Step(new LegsStep(Dt, pace, 0, JumpWatch.Moment.None, false, 0, bend, water, Mixes: mixes));
                Way.Add((Time, shows, _legs.StrideAfter(0)?.Share ?? 0, _legs.Anew, _legs.State, _legs.Number, _legs.On));
            }
        }

        internal string Shown => string.Join(' ', Way.Where((one, i) => i == 0 || one.Shows != Way[i - 1].Shows).Select(one => one.Shows));
        internal int First(Legs legs) => Way.FindIndex(one => one.Shows == legs);
        public void Dispose() => _lives.Dispose();
    }

    /// <summary>Seconds of a stride while the number stands between two gaits, worked out here once more.</summary>
    private static double Between(Mount mount, double number)
    {
        (double At, double Stride)[] gaits = [.. new[] { Legs.Walk, Legs.Trot, Legs.Canter, Legs.Gallop }.Select((legs, nth) => (30.0 * nth, mount.Clips.StrideOf(legs)!.Value))];
        var from = gaits.Last(gait => gait.At <= number);
        var to = gaits.First(gait => gait.At >= number);
        return from.At == to.At ? from.Stride : from.Stride + (to.Stride - from.Stride) * (number - from.At) / (to.At - from.At);
    }

    /// <summary>Each stride begins in one step, the one that is nearest to it, and the gait itself in its first.</summary>
    [Fact]
    public void EachStrideBeginsInOneStep()
    {
        using var lives = Mounts.With(Key, Text(Straight, Step));
        var legs = new HorseLegs(Mounts.Find(Key)!);
        foreach (var dt in new[] { 1 / 60.0, 1 / 30.0, 0.05, 0.043 })
        {
            legs.Reset();
            List<(Beat Beat, double Share)> way = [];
            for (var at = 0.0; at < 20; at += dt)
            {
                legs.Step(new LegsStep(dt, 12, 0, JumpWatch.Moment.None, false, 0));
                way.Add((legs.Beat, legs.StrideAfter(0)?.Share ?? 0));
            }
            Assert.Equal(Beat.Gait, way[0].Beat);
            var (stride, on) = (legs.StrideAfter(0)!.Value.Seconds, way.Skip((int)(2 / dt)).ToArray());
            Assert.InRange(on.Count(one => one.Beat == Beat.Stride), on.Length * dt / stride - 1.01, on.Length * dt / stride + 1.01);
            Assert.DoesNotContain(on, one => one.Beat == Beat.Gait);
            Assert.All(on.Where(one => one.Beat == Beat.Stride), one => Assert.InRange(Math.Abs(Math.IEEERemainder(one.Share, 1)), 0, dt / 2 / stride + 1e-9));
            Assert.DoesNotContain(on.Zip(on.Skip(1)), two => two.First.Beat == Beat.Stride && two.Second.Beat == Beat.Stride);
        }
    }

    /// <summary>At any moment of a stride, and at once. From there on the clip goes by the mix of both for as long as both are seen, as the game does it: its legs never stop, and no picture is skipped.</summary>
    [Theory]
    [InlineData(0.31, 5)]
    [InlineData(0.5, 5)]
    [InlineData(0.77, 5)]
    [InlineData(0.5, 12)]
    public void AGaitGoesOnWhereTheLastOneIsInItsStrideAtAnyMoment(double after, double pace)
    {
        using var pacer = new Pacer();
        pacer.At(2.4, after);
        pacer.At(pace, 1.5);
        var next = pacer.Way.FindIndex(one => one.Shows is Legs.Trot or Legs.Gallop);
        Assert.Equal(after, pacer.Way[next].At, Dt + 1e-6);
        Assert.Equal((true, true, Goes.StateId, Goes.At(pacer.Way[next].Shows)), (pacer.Way[next].Anew, pacer.Way[next].On, pacer.Way[next].State, pacer.Way[next].Number));
        var (to, number) = ((double)Goes.At(pacer.Way[next].Shows)!.Value, 0.0);
        var share = pacer.Way[next - 1].Share + Dt / pacer.Mount.Clips.StrideOf(Legs.Walk)!.Value;
        for (var i = next; i < pacer.Way.Count; i++)
        {
            Assert.Equal(0, Math.IEEERemainder(pacer.Way[i].Share - share, 1), 1e-4);
            var before = number;
            number = to + (number - to) * Math.Exp(-Dt / Goes.Glides);
            share += Dt / Between(pacer.Mount, (before + number) / 2);
        }
        Assert.Equal(to, number, 0.1);
    }

    /// <summary>All its gaits are in one state; whatever else it does is in another, and its gait begins at its first picture after that. Until that state is gone the number stays, or it would trot into its stand.</summary>
    [Fact]
    public void TheNumberSaysWhichGaitAndStaysUntilTheNextOne()
    {
        using var pacer = new Pacer();
        pacer.At(0, 0.5);
        pacer.At(5, 1);
        pacer.At(0, 0.5);
        pacer.At(8, 1);
        pacer.At(12, 1);
        Assert.Equal("Stand Trot Stand Canter Gallop", pacer.Shown);
        Assert.Equal([0, 30, 30, 60, 90], pacer.Way.Where((one, i) => i == 0 || one.Shows != pacer.Way[i - 1].Shows).Select(one => one.Number!.Value));
        Assert.All(pacer.Way, one => Assert.Equal(one.Shows == Legs.Stand ? HorseClips.IdOf(Legs.Stand) : Goes.StateId, one.State));
        Assert.Equal((0.0, false), (pacer.Way[pacer.First(Legs.Trot)].Share, pacer.Way[pacer.First(Legs.Trot)].On));
        Assert.Equal((0.0, false), (pacer.Way[pacer.First(Legs.Canter)].Share, pacer.Way[pacer.First(Legs.Canter)].On));
        Assert.True(pacer.Way[pacer.First(Legs.Gallop)].On);
        Assert.All(Mounts.All.Where(mount => !mount.Clips.GoInStep), mount => Assert.Null(new HorseLegs(mount).Number));
    }

    /// <summary>Backwards it goes in the state that has the clips for that, and with a game that takes no number each gait is a state of its own: what goes over into another state begins there.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BackwardsAndWithoutTheNumberEachGaitIsAStateOfItsOwn(bool back)
    {
        using var pacer = new Pacer();
        pacer.At(2.4, 1.13);
        var from = pacer.Way.Count;
        pacer.At(back ? -2.4 : 2.4, 1.13, mixes: back);
        var again = pacer.Way.Count;
        pacer.At(2.4, 0.5);
        Assert.Equal("Walk", pacer.Shown);
        Assert.All(pacer.Way[from..again], one => Assert.Equal(HorseClips.IdOf(Legs.Walk), one.State));
        Assert.All(pacer.Way[again..].Concat(pacer.Way[..from]), one => Assert.Equal(Goes.StateId, one.State));
        Assert.Equal((0.0, 0.0), (pacer.Way[from].Share, pacer.Way[again].Share));
        if (back) return;
        // And one gait after the other begins at its first picture, as an animal does that takes no stride over.
        pacer.At(2.4, 0.5, mixes: false);
        pacer.At(5, 0.5, mixes: false);
        var trot = pacer.First(Legs.Trot);
        Assert.Equal((0.0, false, HorseClips.IdOf(Legs.Trot)), (pacer.Way[trot].Share, pacer.Way[trot].On, pacer.Way[trot].State));
    }

    /// <summary>Through a ford: it is the walk there too, and out of it goes on in its stride. A state of its own for that would begin anew, and the rider's trot not.</summary>
    [Fact]
    public void IntoShallowWaterAndOutOfItNothingBeginsAnew()
    {
        using var pacer = new Pacer();
        pacer.At(5, 1);
        pacer.At(5, 1, water: 1.4);
        pacer.At(5, 1);
        Assert.Equal("Trot Wade Trot", pacer.Shown);
        Assert.All(pacer.Way, one => Assert.Equal((Goes.StateId, one.Shows == Legs.Wade ? 0 : 30), (one.State, one.Number)));
        Assert.All(pacer.Way.Skip(1).Where(one => one.Anew), one => Assert.True(one.On));
    }

    /// <summary>On the other lead the feet come down the other way round: half way between the two an animal has eight of them.</summary>
    [Fact]
    public void AnimalsWithTwoLeadsCantGoInStep()
    {
        using var lives = Mounts.With(Key, Text("", Step));
        Assert.Null(Mounts.Find(Key));
        Assert.Contains("is for gaits without another lead", string.Join("; ", Mounts.Faults), StringComparison.Ordinal);
    }

    /// <summary>A rider's own screen sees the state and the number, and leans them as the gait does that is meant.</summary>
    [Theory]
    [InlineData(0, "Walk"), InlineData(30, "Trot"), InlineData(60, "Canter"), InlineData(90, "Gallop"), InlineData(1440, "Walk"), InlineData(1500, "Canter"), InlineData(1530, "Gallop")]
    public void AScreenKnowsWhichGaitItIs(double number, string gait)
    {
        var plain = HorseClips.IdOf(Enum.Parse<Legs>(gait));
        Assert.Equal((plain, HorseClips.IdOf(Legs.Leap)), (Goes.Plain(Goes.StateId, number), Goes.Plain(HorseClips.IdOf(Legs.Leap), number)));
        var leopard = Mounts.Find("leopard")!;
        RiderLeans.Horse Seen(uint state, double? says)
        {
            var horse = new RiderLeans.Horse();
            horse.Is(leopard);
            horse.Take(0.5, 6, state, 0, says);
            return horse;
        }
        Assert.Equal(Seen(plain, null).Like, Seen(Goes.StateId, number).Like);
        Assert.NotEqual(0, Seen(Goes.StateId, number).Like);
    }

    [Fact]
    public void WithoutThatItBeginsAtItsFirstPicture()
    {
        using var pacer = new Pacer(made: "");
        pacer.At(2.4, 0.5);
        pacer.At(5, 0.5);
        Assert.Equal(0, pacer.Way[pacer.First(Legs.Trot)].Share);
        // The horse, the pegasus and the scorpion are as their riders know them.
        string[] asEver = ["horse", "pegasus", "scorpion", Key];
        Assert.All(Mounts.All, mount => Assert.Equal(!asEver.Contains(mount.Key), mount.Clips.GoInStep));
    }

    [Theory]
    [InlineData(Step)]
    [InlineData("")]
    public void FromAWalkToAGallopItGoesOverTheTrotAndIsAllInItFirst(string made)
    {
        const string Gaits = "'canter': {'other_lead': false}, 'walk': {'next': ['trot'], 'fade': 0.35}, 'gallop': {'next': ['trot'], 'fade': 0.3, 'other_lead': false}, 'trot': {'next': ['walk', 'canter', 'gallop'], 'fade': 0.4}";
        using var pacer = new Pacer(Gaits, made);
        pacer.At(2.4, 1);
        pacer.At(12, 2);
        pacer.At(2.4, 2);
        Assert.Equal("Walk Trot Gallop Trot Walk", pacer.Shown);
        var (trot, gallop) = (pacer.First(Legs.Trot), pacer.First(Legs.Gallop));
        Assert.InRange(pacer.Way[gallop].At - pacer.Way[trot].At, 0.4 - 1e-6, 0.4 + HorseLegs.Waits + 2 * Dt);
        using var free = new Pacer(made: made);
        free.At(2.4, 1);
        free.At(12, 2);
        Assert.Equal("Walk Gallop", free.Shown);
    }

    [Theory]
    [InlineData("'walk': {'next': ['amble'], 'fade': 0.3}", "amble")]
    [InlineData("'walk': {'next': [], 'fade': 0.3}", "Walk")]
    [InlineData("'walk': {'next': ['walk'], 'fade': 0.3}", "Walk")]
    public void AGaitThatIsNoneIsSaid(string gaits, string says)
    {
        using var lives = Mounts.With(Key, Text(gaits, ""));
        Assert.Null(Mounts.Find(Key));
        Assert.Contains(says, string.Join("; ", Mounts.Faults), StringComparison.Ordinal);
    }

    /// <summary>Half way from its walk into its gallop a crocodile's thigh is 57 % as long as it is.</summary>
    [Fact]
    public void TheCrocodileNeverGoesFromItsWalkRightIntoItsGallop()
    {
        var gaits = Mounts.Find("croc")!.Gaits;
        Assert.Equal((HorseGait.Trot, HorseGait.Trot), (gaits.Towards(HorseGait.Walk, HorseGait.Gallop), gaits.Towards(HorseGait.Gallop, HorseGait.Walk)));
        Assert.Equal(HorseGait.Gallop, gaits.Towards(HorseGait.Trot, HorseGait.Gallop));
        Assert.Equal(HorseGait.Gallop, Mounts.Default.Gaits.Towards(HorseGait.Walk, HorseGait.Gallop));
    }
}
