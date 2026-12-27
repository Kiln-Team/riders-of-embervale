// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The fire of a tamed dragon: how far it comes, what burns, and whom it hurts how much.</summary>
public sealed class OwnFireTests
{
    private const double Step = 1 / 30.0;
    private static readonly EntityId Wolf = new(20), Other = new(21);

    private sealed class Land : IOwnFireWorld
    {
        internal Func<Vector3, double?> High = _ => 0;
        internal Func<Vector3, Vector3, bool?> Sees = (_, _) => true;
        internal Func<Vector3, bool> Base = _ => false;
        internal int Looks;
        public double? Ground(Vector3 place) => High(place);
        public bool? Clear(Vector3 from, Vector3 to)
        {
            Looks++;
            return Sees(from, to);
        }

        public bool AtBase(Vector3 place) => Base(place);

        /// <summary>Whether anything is known of the way, and a wall across it at this Z.</summary>
        internal bool Known = true;
        internal float Wall = float.MaxValue;
        public (bool Known, Vector3? At) Meets(Vector3 from, Vector3 to)
        {
            if (!Known) return default;
            for (var i = 0; i <= 2000; i++)
            {
                var at = Vector3.Lerp(from, to, i / 2000f);
                if (High(at) is { } land && at.Y <= land || at.Z >= Wall) return (true, at);
            }
            return (true, null);
        }
    }

    /// <summary>A jet from so high over level ground, straight on or moving.</summary>
    private sealed class Jet(Land land, float high = 20, float below = 45, float speed = 0)
    {
        internal readonly OwnFire Fire = new(land);
        internal readonly Dictionary<EntityId, double> Took = [];
        internal readonly List<(double At, DragonBurn Burn)> Bites = [];
        internal readonly List<OwnPatch> Lit = [];
        internal double Clock;
        internal EntityId Marked;
        internal Vector3 Mouth = new(0, high, 0);
        internal Vector3 Way => new(0, -MathF.Sin(below * MathF.PI / 180), MathF.Cos(below * MathF.PI / 180));

        internal Jet Burns(double seconds, bool burns, params OwnFoe[] foes)
        {
            for (var end = Clock + seconds; Clock < end - 1e-9; Clock += Step)
            {
                foreach (var burn in Fire.Step(Step, burns, Mouth, Way, foes, Marked))
                {
                    Took[burn.Entity] = Took.GetValueOrDefault(burn.Entity) + burn.Share;
                    Bites.Add((Clock, burn));
                }
                Lit.AddRange(Fire.Lit);
                Mouth.Z += speed * (float)Step;
            }
            return this;
        }
    }

    private static OwnFoe Foe(float z, OwnFoeKind kind = OwnFoeKind.Ordinary, float x = 0, float y = 0, EntityId? who = null) => new(who ?? Wolf, new(x, y, z), kind);

    [Fact]
    public void TheJetTakesItsTimeAndComesDownBeforeHer()
    {
        var jet = new Jet(new()).Burns(Step, true);
        Assert.Null(jet.Fire.Lands);
        Assert.Equal(OwnNumbers.JetSpeed * Step, jet.Fire.Reaches, 0.1);
        Assert.Empty(jet.Lit);
        jet.Burns(0.4, true);
        Assert.InRange(jet.Fire.Lands!.Value.Z, 19.5, 20.5);
        Assert.InRange(jet.Fire.Lands!.Value.Y, -0.1, 0.1);
        var patch = Assert.Single(jet.Lit);
        Assert.InRange(patch.At.Z, 19.5, 20.5);
        Assert.Equal(0, patch.Yaw, 3);
        // From too high it doesn't reach the ground at all, and nothing burns there.
        var high = new Jet(new(), high: 130).Burns(2, true);
        Assert.Null(high.Fire.Lands);
        Assert.Equal(OwnNumbers.ReachLeast, high.Fire.Reaches, 1);
        Assert.Empty(high.Lit);
        // The key is up: no jet, and the ground burns on for a while.
        jet.Burns(0.1, false);
        Assert.Equal((null, 0.0, 1, false), (jet.Fire.Lands, jet.Fire.Reaches, jet.Fire.Patches, jet.Fire.Out));
        jet.Burns(DragonNumbers.StripBurns, false);
        Assert.True(jet.Fire.Out);
    }

    [Fact]
    public void OnASlopeItSoonFindsWhereItComesDown()
    {
        // The land goes up before her, and down.
        foreach (var slope in new[] { 0.3f, -0.3f })
        {
            var jet = new Jet(new() { High = at => at.Z * slope }).Burns(1, true);
            Assert.InRange(jet.Fire.Lands!.Value.Y - jet.Fire.Lands.Value.Z * slope, -0.7, 0.7);
        }
        // Nobody knows the land there: she breathes all the same.
        var unknown = new Jet(new() { High = _ => null, Known = false }).Burns(1, true, Foe(20));
        Assert.Null(unknown.Fire.Lands);
        Assert.True(unknown.Took[Wolf] > 0.3);
    }

    [Theory]
    [InlineData(OwnFoeKind.Ordinary, 1.33)]
    [InlineData(OwnFoeKind.Strong, 4.5)]
    [InlineData(OwnFoeKind.Boss, 100)]
    public void HowLongSomebodyLastsInIt(object kind, double seconds)
    {
        var jet = new Jet(new()).Burns(1, true).Burns(4, true, Foe(20, (OwnFoeKind)kind));
        Assert.InRange(4 / jet.Took[Wolf], seconds * 0.9, seconds * 1.15);
        // It comes in bites, not in every step.
        Assert.InRange(jet.Bites.Count, 14, 17);
    }

    [Fact]
    public void OnlyWhoeverStandsInItBurns()
    {
        var jet = new Jet(new()).Burns(1, true);
        foreach (var beside in new[] { Foe(20, x: 7), Foe(32), Foe(8), Foe(20, y: 9), Foe(20, y: -9) })
            Assert.Empty(new Jet(new()).Burns(2, true, beside).Took);
        // On its way down it burns whoever is high enough: a bird, somebody on a wall.
        Assert.NotEmpty(jet.Burns(1, true, Foe(10, y: 9)).Took);
        // And whoever isn't given can't be hurt.
        Assert.Empty(new Jet(new()).Burns(3, true).Took);
    }

    [Fact]
    public void AWallKeepsItOffAndNoAnswerIsNoYes()
    {
        Assert.InRange(new Jet(new() { Sees = (_, _) => false }).Burns(1, true, Foe(20)).Took[Wolf], 0.05, OwnNumbers.GrassTakes);
        var asked = 0;
        var late = new Jet(new() { Sees = (_, _) => ++asked < 10 ? null : true });
        // For as long as nobody could look only the grass burns them.
        late.Burns(1, true, Foe(20));
        Assert.InRange(late.Took[Wolf], 0.1, 0.7);
        Assert.True(asked >= 10);
        // Then one look is good for a while.
        var land = new Land();
        new Jet(land).Burns(3, true, Foe(20));
        Assert.InRange(land.Looks, 4, 8);
        // And a crowd doesn't cost more in a step than one step has.
        land = new Land();
        var many = Enumerable.Range(0, 30).Select(i => Foe(20, x: i % 5 - 2, who: new(100 + (uint)i))).ToArray();
        var crowd = new Jet(land).Burns(0.6, true);
        for (var i = 0; i < 30; i++)
        {
            var before = land.Looks;
            crowd.Burns(Step, true, many);
            Assert.InRange(land.Looks - before, 0, OwnNumbers.LooksPerStep);
        }
        crowd.Burns(1, true, many);
        Assert.Equal(30, crowd.Took.Count);
    }

    /// <summary>The fire breaks over an edge, and under it stands somebody whom the jet itself doesn't see: it is on their head all the same. Through rock it doesn't go.</summary>
    [Fact]
    public void WhoeverStandsRightUnderAnEdgeItBreaksOverBurnsToo()
    {
        Land Edge(bool open) => new() { High = at => at.Z < 20.5 ? 0 : -3.5, Sees = (from, _) => open && from.Y < 5 };
        Assert.InRange(new Jet(Edge(true)).Burns(1, true).Burns(1, true, Foe(22.9f, y: -3.5f)).Took[Wolf], 0.6, 0.8);
        Assert.Empty(new Jet(Edge(false)).Burns(2, true, Foe(22.9f, y: -3.5f)).Took);
        Assert.Empty(new Jet(Edge(true)).Burns(2, true, Foe(26, y: -3.5f)).Took);
        // Whom her rider has in the mark it needn't meet so exactly.
        Assert.InRange(new Jet(Edge(true)) { Marked = Wolf }.Burns(1, true).Burns(1, true, Foe(26, y: -3.5f)).Took[Wolf], 0.6, 0.8);
        Assert.Empty(new Jet(Edge(false)) { Marked = Wolf }.Burns(2, true, Foe(26, y: -3.5f)).Took);
        Assert.Empty(new Jet(Edge(true)) { Marked = Other }.Burns(2, true, Foe(26, y: -3.5f)).Took);
    }

    /// <summary>There are four looks a step. Whoever gets none in this one gets one in the next, and isn't taken for hidden for half a second, again and again.</summary>
    [Fact]
    public void NobodyIsForgottenBecauseTheLooksAreUsedUp()
    {
        var land = new Land { High = at => at.Z < 20.5 ? 0 : -3.5, Sees = (from, to) => from.Y < 5 || to.Z < 20 };
        var jet = new Jet(land).Burns(1, true).Burns(1, true, Foe(19), Foe(22.9f, y: -3.5f, who: Other), Foe(22.9f, x: 0.5f, y: -3.5f, who: new(22)));
        Assert.All((EntityId[])[Wolf, Other, new(22)], e => Assert.InRange(jet.Took.GetValueOrDefault(e), 0.6, 0.8));
    }

    [Fact]
    public void AWallStopsItAndDoesntCatchFire()
    {
        var land = new Land { Wall = 10 };
        var jet = new Jet(land).Burns(1, true, Foe(20));
        Assert.Equal(OwnStruck.Wall, jet.Fire.Struck);
        Assert.InRange(jet.Fire.Lands!.Value.Z, 9.9, 10.1);
        Assert.Empty(jet.Lit);
        Assert.Empty(jet.Took);
        // It is gone: the fire goes on to what was behind it.
        land.Wall = float.MaxValue;
        jet.Burns(0.4, true, Foe(20));
        Assert.Equal(OwnStruck.Ground, jet.Fire.Struck);
        Assert.Single(jet.Lit);
        Assert.NotEmpty(jet.Took);
    }

    [Fact]
    public void NothingBurnsInABase()
    {
        var jet = new Jet(new() { Base = at => at.Z > 10 }).Burns(3, true, Foe(20));
        Assert.Empty(jet.Took);
        Assert.Empty(jet.Lit);
        // Its edge: whoever stands outside burns, and the ground there.
        jet = new Jet(new() { Base = at => at.Z > 21 }).Burns(2, true, Foe(20), Foe(22, who: Other));
        Assert.Equal([Wolf], jet.Took.Keys);
    }

    [Fact]
    public void InFlightItDrawsALineOfFireOverTheLand()
    {
        var jet = new Jet(new(), speed: 26).Burns(8, true);
        for (var i = 1; i < jet.Lit.Count; i++) Assert.InRange(jet.Lit[i].At.Z - jet.Lit[i - 1].At.Z, OwnNumbers.PatchEvery, OwnNumbers.PatchEvery + 1);
        Assert.InRange(jet.Fire.Patches, 10, OwnNumbers.MostPatches);
        // At her fastest there are no more of them than may be.
        Assert.InRange(new Jet(new(), speed: 48).Burns(8, true).Fire.Patches, 12, OwnNumbers.MostPatches);
        // Somebody she flies over: the jet for a moment, then the grass. An ordinary one is hurt, not dead of one pass.
        var passed = new Jet(new(), speed: 26).Burns(8, true, Foe(60));
        Assert.InRange(passed.Took[Wolf], 0.3, 1.2);
        // Standing in the grass alone, long after she has gone.
        var grass = new Jet(new(), speed: 26).Burns(3, true);
        var at = grass.Lit[^1].At;
        grass.Burns(1, false, Foe(at.Z));
        Assert.InRange(grass.Took[Wolf], 0.12, 0.25);
    }

    [Fact]
    public void WhoeverIsGoneFeelsNothingAndNothingIsKeptOfThem()
    {
        var jet = new Jet(new()).Burns(1, true, Foe(20));
        var took = jet.Took[Wolf];
        jet.Burns(1, true);
        jet.Burns(5, false);
        Assert.Equal(took, jet.Took[Wolf]);
        Assert.True(jet.Fire.Out);
        // The last bite comes though the fire is out.
        jet = new Jet(new()).Burns(1, true).Burns(0.1, true, Foe(20)).Burns(0.6, false, Foe(20, x: 30));
        Assert.True(jet.Took[Wolf] > 0.03);
        Assert.False(jet.Bites.Count > 1);
    }
}
