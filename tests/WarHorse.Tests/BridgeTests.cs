// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The clips that take an animal over from one thing its legs do into another (<see cref="Bridge"/>), with the pace its rider really gets out of it.</summary>
public sealed class BridgeTests
{
    private const double Dt = 1 / 60.0;
    internal const string Fore = """
        "stand_to_trot": {"from": "idle", "to": "trot", "until": 0.48},
        "walk_to_trot": {"from": "walk", "to": "trot", "begins": 0.1, "until": 0.5}, "walk_to_trot_2": {"from": "walk", "to": "trot", "begins": 0.35, "until": 0.5},
        "walk_to_trot_3": {"from": "walk", "to": "trot", "begins": 0.6, "until": 0.5}, "walk_to_trot_4": {"from": "walk", "to": "trot", "begins": 0.85, "until": 0.5},
        "trot_to_walk": {"from": "trot", "to": "walk", "begins": 0.2, "until": 0.6}, "trot_to_walk_2": {"from": "trot", "to": "walk", "begins": 0.7, "until": 0.6},
        "trot_to_stand": {"from": "trot", "to": "idle", "begins": 0.05, "until": 0.5}, "trot_to_stand_2": {"from": "trot", "to": "idle", "begins": 0.55, "until": 0.5}
        """;
    private const string Half = """
        "walk_to_trot": {"from": "walk", "to": "trot", "begins": 0.1, "until": 0.5}, "walk_to_trot_2": {"from": "walk", "to": "trot", "begins": 0.6, "until": 0.5}
        """;

    // The gaits of the snow leopard, on the horse's back.
    private static string Text(string bridges) => """
        {"format": 1, "key": "pacer", "like": "horse", "order": 60, "words": "any", "coats": [{"key": "dapple", "model": "models/pacer"}], "parts": {"armour": false, "herds": false},
         "gaits": {"trot": {"from": 3.6, "until": 2.8}, "canter": {"from": 5.2, "until": 4.6, "other_lead": false}, "gallop": {"other_lead": false}}, "made": {"in_step": {"strides": 4}, "bridges": {ALL}}}
        """.Replace("ALL", bridges, StringComparison.Ordinal);

    private sealed class Rides : IDisposable
    {
        private readonly IDisposable? _lives;
        internal readonly Mount Mount;
        internal readonly Handling Reins;
        internal readonly HorseLegs Legs;
        internal bool Tells = true;
        internal double Time;
        internal readonly List<(double At, string Shows, double Pace, double Since, bool On)> Way = [];
        private ulong _step;

        internal Rides(string bridges = Fore)
        {
            _lives = Mounts.With("pacer", Text(bridges));
            Mount = Mounts.Find("pacer") ?? throw new InvalidOperationException(string.Join("; ", Mounts.Faults));
            (Reins, Legs) = (new Handling(Mount.Reins), new HorseLegs(Mount));
            Reins.Take(0, 0, 0);
        }

        /// <summary>One of the mod's own animals, with the clips it really has.</summary>
        internal Rides(Mount real)
        {
            (Mount, Reins, Legs) = (real, new Handling(real.Reins), new HorseLegs(real));
            Reins.Take(0, 0, 0);
        }

        internal string Go(double seconds, double push, bool sprint = false, JumpWatch.Moment air = JumpWatch.Moment.None)
        {
            var from = Way.Count;
            for (var end = Time + seconds - 1e-9; Time < end; Time += Dt)
            {
                var keys = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Synthetic, PlayerInputFields.Move | PlayerInputFields.Sprint | PlayerInputFields.Jump, ++_step, _step,
                    new Vector2(0, (float)push), Vector3.UnitZ, sprint ? PlayerInputButtons.Sprint : 0, 0, 0);
                Reins.Step(new HandlingStep(Dt, keys, RiderStance.None, Reins.Pace, Reins.Heading, false, false));
                Legs.Step(new LegsStep(Dt, Reins.Pace, 0, air, false, Reins.HardStop, 0, 0, false, Tells ? Reins.Wants : null));
                air = JumpWatch.Moment.None;
                var name = Mount.Clips.Bridges.FirstOrDefault(one => one.State == Legs.State)?.Name ?? HorseClips.NameOf(Legs.Shows);
                Assert.Equal(Legs.Crossing, name.Contains("_to_", StringComparison.Ordinal));
                Way.Add((Time, name, Reins.Pace, Legs.Since, Legs.On));
            }
            return Shown(from);
        }

        internal string Shown(int from = 0) => string.Join(' ', Way.Skip(from).Where((one, i) => i == 0 || one.Shows != Way[from + i - 1].Shows).Select(one => one.Shows));
        internal int First(string shows, int from = 0) => Way.FindIndex(from, one => one.Shows == shows);
        public void Dispose() => _lives?.Dispose();
    }

    private const double Walk = 0.3, Full = 1;

    [Theory]
    [InlineData(false, "stand_to_trot trot canter")]
    [InlineData(true, "stand_to_trot trot canter gallop")]
    public void OutOfStandingItNeverWalksFirst(bool sprint, string shown)
    {
        using var pacer = new Rides();
        Assert.Equal("idle", pacer.Go(1, 0));
        Assert.Equal(shown, pacer.Go(3, Full, sprint));
        var (off, trot) = (pacer.First("stand_to_trot"), pacer.First("trot"));
        // With the first step it goes, and the trot begins at its first picture just when the clip shows that.
        Assert.Equal(1, pacer.Way[off].At, Dt + 1e-6);
        Assert.Equal(0.48, pacer.Way[trot].At - pacer.Way[off].At, Dt);
        Assert.Equal((0, false), (pacer.Way[trot].Since, pacer.Way[trot].On));
        // It has the pace of a trot by then, and the next gait goes on in its stride.
        Assert.InRange(pacer.Way[trot].Pace, 3.6, 5.2);
        Assert.True(pacer.Way[pacer.First("canter")].On);
    }

    [Fact]
    public void OneThatHasOnlyJustBegunToWalkGoesTheSameWay()
    {
        using var pacer = new Rides();
        pacer.Go(1, 0);
        Assert.Equal("walk", pacer.Go(0.15, Walk));
        Assert.Equal("stand_to_trot trot canter", pacer.Go(2, Full));
    }

    [Fact]
    public void OutOfAWalkItBeginsWithTheNextFootfallAndNobodyWaits()
    {
        for (var walks = 1.0; walks < 2.4; walks += 0.07)
        {
            using var pacer = new Rides();
            pacer.Go(walks, Walk);
            var asked = pacer.Way.Count;
            pacer.Go(2, Full);
            Assert.StartsWith("walk", pacer.Shown(asked - 1), StringComparison.Ordinal);
            var over = pacer.Way.FindIndex(asked, one => one.Shows != "walk");
            Assert.StartsWith("walk_to_trot", pacer.Way[over].Shows, StringComparison.Ordinal);
            Assert.InRange(pacer.Way[over].At - pacer.Way[asked].At, 0, Bridge.Waits + Dt);
            var stride = pacer.Mount.Clips.StrideOf(Legs.Walk)!.Value;
            var bridge = pacer.Mount.Clips.Bridges.First(one => one.Name == pacer.Way[over].Shows);
            Assert.Equal(0, Math.IEEERemainder((pacer.Way[over - 1].Since + Dt) / stride - bridge.Begins!.Value, 1) * stride, Dt / 2 + 1e-6);
            Assert.EndsWith(bridge.Name + " trot canter", pacer.Shown(asked), StringComparison.Ordinal);
        }
    }

    /// <summary>Two moments in a stride of more than a second: often there is none soon enough, and then it goes over as it does without a bridge.</summary>
    [Fact]
    public void IfTheNextMomentIsTooFarOffItDoesntWaitForIt()
    {
        var (over, straight) = (0, 0);
        for (var walks = 1.0; walks < 2.4; walks += 0.07)
        {
            using var pacer = new Rides(Half);
            pacer.Go(walks, Walk);
            var asked = pacer.Way.Count;
            pacer.Go(2, Full);
            var next = pacer.Way.FindIndex(asked, one => one.Shows != "walk");
            if (pacer.Way[next].Shows == "trot")
            {
                straight++;
                // It has that pace after a quarter of a second, and goes on in step.
                Assert.InRange(pacer.Way[next].At - pacer.Way[asked].At, 0, 0.3 + 2 * Dt);
                Assert.True(pacer.Way[next].On);
            }
            else
            {
                over++;
                Assert.InRange(pacer.Way[next].At - pacer.Way[asked].At, 0, Bridge.Waits + Dt);
            }
        }
        Assert.InRange(over, 5, 16);
        Assert.InRange(straight, 4, 16);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhenItsRiderLetsGoItComesToAStandOutOfTheTrot(bool sprint)
    {
        for (var runs = 1.5; runs < 2.6; runs += 0.09)
        {
            using var pacer = new Rides();
            pacer.Go(runs, Full, sprint);
            var let = pacer.Way.Count;
            var shown = pacer.Go(4, 0);
            Assert.Matches("^(gallop )?(canter )?trot trot_to_stand(_2)? idle$", shown);
            // The clip is at its end about when it stands.
            var (stands, idle) = (pacer.Way.FindIndex(let, one => one.Pace == 0), pacer.First("idle", let));
            Assert.InRange(pacer.Way[idle].At - pacer.Way[stands].At, -0.2, 0.36);
        }
    }

    [Fact]
    public void ItSlowsDownToAWalkOverAClipOfItsOwn()
    {
        using var pacer = new Rides();
        pacer.Go(1.0, Full);
        var asked = pacer.Way.Count;
        Assert.Matches("^(canter )?trot trot_to_walk(_2)? walk$", pacer.Go(4, Walk));
        Assert.Equal((0, false), (pacer.Way[pacer.First("walk", asked)].Since, pacer.Way[pacer.First("walk", asked)].On));
    }

    /// <summary>Asked on again on the way down it goes on at once, and doesn't finish anything first.</summary>
    [Theory]
    [InlineData(0.05)]
    [InlineData(0.2)]
    [InlineData(0.4)]
    public void AskedOnAgainItGoesOnAtOnce(double after)
    {
        using var pacer = new Rides();
        pacer.Go(1.0, Full);
        var let = pacer.Way.Count;
        while (!pacer.Legs.Crossing) pacer.Go(Dt, 0);
        pacer.Go(after, 0);
        var asked = pacer.Way.Count;
        Assert.Matches("^(stand_to_trot )?trot canter$", pacer.Go(2, Full));
        Assert.StartsWith("trot_to_stand", pacer.Way[asked - 1].Shows, StringComparison.Ordinal);
        Assert.True(let < asked);
    }

    [Fact]
    public void AJumpALandingAndAHardStopWaitForNoBridge()
    {
        using var pacer = new Rides();
        pacer.Go(0.2, Full);
        Assert.True(pacer.Legs.Crossing);
        Assert.StartsWith("jump", pacer.Go(Dt, Full, air: JumpWatch.Moment.TookOff), StringComparison.Ordinal);
        using var other = new Rides();
        other.Go(0.2, Full);
        Assert.StartsWith("land", other.Go(Dt, Full, air: JumpWatch.Moment.Landed), StringComparison.Ordinal);
    }

    /// <summary>It gathers itself for a leap, or strikes: from then on its legs do what they'd do without any bridge, from the first picture.</summary>
    [Fact]
    public void WithSomethingElseToDoItLeavesTheBridge()
    {
        using var pacer = new Rides();
        pacer.Go(0.2, Full);
        pacer.Tells = false;
        Assert.Equal("trot", pacer.Go(Dt, Full));
        Assert.Equal((0, false), (pacer.Way[^1].Since, pacer.Way[^1].On));
        // And again in the middle of one, after a blow.
        using var other = new Rides();
        other.Go(0.2, Full);
        other.Legs.Again();
        Assert.False(other.Legs.Crossing);
        Assert.Equal("trot", other.Go(Dt, Full));
    }

    /// <summary>Whatever its rider asks for, an animal without a bridge goes as it always has.</summary>
    [Fact]
    public void AnAnimalWithoutAnyIsAsItWas()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            string Goes(bool tells)
            {
                var chance = new Random(seed);
                using var pacer = new Rides("");
                pacer.Tells = tells;
                for (var i = 0; i < 20; i++) pacer.Go(0.2 + chance.NextDouble(), chance.Next(-1, 4) switch { 3 => Full, 2 => Full, 1 => Walk, var no => no }, chance.Next(3) == 0);
                return string.Join('\n', pacer.Way);
            }
            Assert.Equal(Goes(false), Goes(true));
        }
        Assert.All(Mounts.All.Where(mount => mount.Key != "leopard"), mount => Assert.Empty(mount.Clips.Bridges));
    }

    private static Mount Leopard => Mounts.Find("leopard") ?? throw new InvalidOperationException(string.Join("; ", Mounts.Faults));

    /// <summary>The snow leopard's own seventeen: whenever its rider asks, there is one soon enough, and it goes the whole way over it.</summary>
    [Fact]
    public void TheLeopardAlwaysHasOneSoonEnough()
    {
        Assert.Equal(17, Leopard.Clips.Bridges.Count);
        var (longest, names) = (0.0, new HashSet<string>());
        void Over(Rides cat, int asked, string from, string to)
        {
            var begins = cat.Way.FindIndex(asked, one => one.Shows.StartsWith($"{from}_to_{to}", StringComparison.Ordinal));
            Assert.True(begins > 0, $"no {from}_to_{to}: {cat.Shown(asked - 1)}");
            var bridge = Leopard.Clips.Bridges.Single(one => one.Name == cat.Way[begins].Shows);
            names.Add(bridge.Name);
            // It begins at the picture it was made for ...
            if (bridge.Begins is { } share)
            {
                Assert.Equal(from, cat.Way[begins - 1].Shows);
                var stride = Leopard.Clips.StrideOf(from == "walk" ? Legs.Walk : Legs.Trot)!.Value;
                // (While it is still coming out of a canter its trot goes by a little faster than the clock.)
                Assert.Equal(0, Math.IEEERemainder((cat.Way[begins - 1].Since + Dt) / stride - share, 1) * stride, Dt / 2 + (cat.Way[begins - 1].On ? Dt / 10 : 0) + 1e-6);
            }
            // ... and what comes next begins at its first when the clip shows that.
            var ends = cat.Way.FindIndex(begins, one => one.Shows != bridge.Name);
            Assert.True(ends > 0, bridge.Name);
            if (to != "stand") Assert.Equal((to, 0.0, false), (cat.Way[ends].Shows, cat.Way[ends].Since, cat.Way[ends].On));
            Assert.Equal(bridge.Until, cat.Way[ends].At - cat.Way[begins].At, Dt);
        }
        for (var after = 1.5; after < 4; after += 0.05)
        {
            using var up = new Rides(Leopard);
            up.Go(1, 0);
            Assert.Equal("walk", up.Go(after, Walk)[^4..]);
            var asked = up.Way.Count;
            up.Go(2.5, Full);
            Over(up, asked, "walk", "trot");
            longest = Math.Max(longest, up.Way[up.Way.FindIndex(asked, one => one.Shows != "walk")].At - up.Way[asked].At);
            asked = up.Way.Count;
            up.Go(6, Walk);
            Over(up, asked, "trot", "walk");
            using var off = new Rides(Leopard);
            off.Go(1, 0);
            asked = off.Way.Count;
            off.Go(after, Full);
            Over(off, asked, "stand", "trot");
            asked = off.Way.Count;
            Assert.Matches("^(canter )?trot trot_to_stand(_[2-5])? idle$", off.Go(5, 0));
            Over(off, asked, "trot", "stand");
        }
        Assert.InRange(longest, 0.02, Bridge.Waits + Dt);
        // None of them lies there for nothing.
        Assert.Equal(17, names.Count);
    }

    [Theory]
    [InlineData("""{"from": "walk", "to": "trot", "until": 0.5}""", "begins")]
    [InlineData("""{"from": "walk", "to": "trot", "begins": 1.2, "until": 0.5}""", "a share of a stride")]
    [InlineData("""{"from": "walk", "to": "trot", "begins": 0.2, "until": 0}""", "seconds")]
    [InlineData("""{"from": "walk", "to": "walk", "begins": 0.2, "until": 0.5}""", "another gait")]
    [InlineData("""{"from": "walk", "to": "leap", "begins": 0.2, "until": 0.5}""", "another gait")]
    [InlineData("""{"from": "walk", "to": "run", "begins": 0.2, "until": 0.5}""", "no clip of the legs")]
    public void OneThatLeadsNowhereIsSaid(string bridge, string says)
    {
        using var lives = Mounts.With("pacer", Text($"\"walk_to_trot\": {bridge}"));
        Assert.Null(Mounts.Find("pacer"));
        Assert.Contains(says, string.Join("; ", Mounts.Faults), StringComparison.Ordinal);
    }
}
