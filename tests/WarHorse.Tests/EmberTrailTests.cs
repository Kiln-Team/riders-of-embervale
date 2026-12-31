// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

internal sealed class FakeHeat(FakeWorld world) : IHeatHost
{
    internal readonly List<(EntityId Who, int Harm, EntityId By)> Hits = [];
    internal readonly List<(WorldPosition At, Quaternion Turn)> Prints = [];
    internal readonly List<byte?> Lights = [];
    internal readonly List<VfxHandle> Gone = [];
    internal int Columns, Shields;
    public bool Hostile(EntityId foe) => world.TargetOf(foe) == GuardTarget.Hostile;
    public void Scorch(EntityId foe, int harm, EntityId rider) => Hits.Add((foe, harm, rider));
    public bool Colors(EntityId body, byte? bright)
    {
        Lights.Add(bright);
        return true;
    }
    public VfxHandle Print(Heat.Prints trail, WorldPosition at, Quaternion turn)
    {
        Prints.Add((at, turn));
        return new((uint)Prints.Count);
    }
    internal readonly List<(string Cue, WorldPosition At)> Heard = [];
    public void Sizzle(string cue, WorldPosition at) => Heard.Add((cue, at));
    public VfxHandle Shield(EntityId body, Heat.Protection shield) => new((uint)++Shields);
    public void Column(WorldPosition at, Heat.Column draft) => Columns++;
    internal readonly List<(VfxHandle Look, double Left)> Dims = [];
    public void Dim(VfxHandle look, double left) => Dims.Add((look, left));
    public void End(VfxHandle look)
    {
        if (!look.IsNone) Gone.Add(look);
    }

    /// <summary>The prints which glow, and aren't on their way out.</summary>
    internal WorldPosition[] Lit => [.. Prints.Where((_, i) => !Gone.Contains(new((uint)i + 1)) && Dims.All(dim => dim.Look != new VfxHandle((uint)i + 1))).Select(print => print.At)];
}

public sealed class EmberTrailTests : IDisposable
{
    private readonly IDisposable _drafts = TwoMounts.Load();
    public void Dispose() => _drafts.Dispose();
    private static readonly EntityId Body = new(2048), Rider = new(16);
    private static Heat.Prints Trail => Mounts.Find("salamander")!.Heat!.Trail;

    [Fact]
    public void ASlowStepCrossesLandingsOnBothSidesOfTheLoopAndOnlyChargesOncePerFoot()
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        HorseBody body = new(Body, default, default, "salamander-ember");
        EmberSteps steps = new(world, body, Rider, new(world, fire));
        var heat = body.Heat!;
        heat.Warm(1, "test");
        heat.Toggle(Trail);
        Heat.Loop walk = new(0.8667, [new(0, -0.84, -0.475), new(0.0667, 0.78, 1.635)]);
        steps.Step(walk, 0.80, 0.01, default, Quaternion.Identity, false);
        steps.Step(walk, 1.10, 0.30, new(0, 0, 3), Quaternion.Identity, false);
        steps.Step(walk, 1.10, 0.01, new(0, 0, 3), Quaternion.Identity, false);
        Assert.Equal(2, fire.Prints.Count);
        Assert.Equal(-0.84, fire.Prints[0].At.X, 4);
        Assert.Equal(0.192, fire.Prints[0].At.Z, 3);
        Assert.Equal(0.78, fire.Prints[1].At.X, 4);
        Assert.Equal(2.969, fire.Prints[1].At.Z, 3);
        Assert.Equal(1 - 2 * Trail.Cost, heat.Share, 6);
    }

    /// <summary>All four feet burn, one is heard: eight sizzles a second at a gallop are one long noise.</summary>
    [Fact]
    public void OneFootOfAStrideIsHeardWhereItsPrintLies()
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        HorseBody body = new(Body, default, default, "salamander-ember");
        EmberSteps steps = new(world, body, Rider, new(world, fire));
        body.Heat!.Warm(1, "test");
        body.Heat.Toggle(Trail);
        Heat.Loop loop = new(0.5, [new(0, -0.8, 1.2), new(0.1, 0.8, -0.9), new(0.25, 0.8, 1.2), new(0.35, -0.8, -0.9)]);
        for (var i = 1; i <= 20; i++) steps.Step(loop, i * 0.1, 0.1, new(0, 0, i), Quaternion.Identity, false);
        Assert.InRange(fire.Prints.Count, 16, 17);
        Assert.InRange(fire.Heard.Count, 4, 5);
        Assert.All(fire.Heard, heard => Assert.Equal(Trail.Sound, heard.Cue));
        Assert.Equal(fire.Prints.Where((_, i) => i % 4 == 0).Select(p => p.At), fire.Heard.Select(h => h.At));
    }

    [Fact]
    public void EachSoleTakesItsOwnHeightAndAnUnloadedEdgeCostsNothing()
    {
        FakeWorld world = new()
        {
            FloorUnder = (at, _) => at.X < 0 ? new(true, null, true, 12.25) : new(false, "NotLoaded", false, 0),
        };
        FakeHeat fire = new(world);
        HorseBody body = new(Body, default, default, "salamander-ember");
        EmberSteps steps = new(world, body, Rider, new(world, fire));
        body.Heat!.Warm(1, "test");
        body.Heat.Toggle(Trail);
        Heat.Loop loop = new(1, [new(0, -0.8, 1.2), new(0, 0.8, -0.9)]);
        steps.Step(loop, 0, 0.05, new(0, 12, 0), Quaternion.Identity, false);
        var print = Assert.Single(fire.Prints);
        Assert.Equal(-0.8, print.At.X, 4);
        Assert.Equal(1.2, print.At.Z, 4);
        Assert.Equal(12.25, print.At.Y);
        Assert.Equal(1 - Trail.Cost, body.Heat.Share, 6);
    }

    [Fact]
    public void FeetAreOnTheWallAndPointDownDuringTheDescent()
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        HorseBody body = new(Body, default, default, "salamander-ember");
        EmberSteps steps = new(world, body, Rider, new(world, fire));
        var heat = body.Heat!;
        heat.Warm(Trail.Cost * 2, "test");
        heat.Toggle(Trail);
        var turn = ChargeSeen.Turns(-Vector3.UnitY, Vector3.UnitZ);
        Heat.Loop climb = new(0.8, [new(0, -0.58, -0.54), new(0, 0.58, 1.26), new(0.4, 0.58, -0.54), new(0.4, -0.58, 1.26)]);
        steps.Step(climb, 0, 0.02, new(5, 10, 15), turn, true);
        Assert.Equal(2, fire.Prints.Count);
        steps.Step(climb, 0.46, 0.46, new(5, 9, 15), turn, true);
        Assert.Equal(2, fire.Prints.Count);
        foreach (var (at, way) in fire.Prints)
        {
            Assert.Equal(15, at.Z, 4);
            Assert.True(Vector3.Dot(Vector3.Transform(Vector3.UnitY, way), Vector3.UnitZ) > 0.999);
            Assert.True(Vector3.Dot(Vector3.Transform(Vector3.UnitZ, way), -Vector3.UnitY) > 0.999);
        }
        Assert.True(fire.Prints[0].At.X < 5 && fire.Prints[1].At.X > 5);
        Assert.False(heat.Trail);
        Assert.Equal(0, heat.Share);
    }

    [Fact]
    public void AWholeTrailLooksOnceAndHurtsOnlyHostilesWhoStepOnIt()
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        EmberTrail trail = new(world, fire);
        EntityId foe = new(3001), pet = new(3002), above = new(3003), tamable = new(3004), friend = new(17);
        foreach (var entity in new[] { foe, pet, above, tamable, friend, Rider, Body })
        {
            world.Places[entity] = new(2, 0, 0);
            world.Enemies.Add(entity);
        }
        world.Places[above] = new(2, 2, 0);
        world.Targets[pet] = GuardTarget.Spared;
        world.Targets[tamable] = GuardTarget.Tamable;
        for (var i = 0; i < 10; i++) trail.Lay(Trail, Body, Rider, new(i, 0, 0), Quaternion.Identity, 1);
        trail.Tick(0.1);
        Assert.Equal(1, world.Searched);
        var struck = Assert.Single(fire.Hits);
        Assert.Equal((foe, (int)Math.Round(Balance.Strike(world.Level) * Trail.Strength), Rider), struck);
        trail.Lay(Trail, new(2080), friend, new(2, 0, 0), Quaternion.Identity, 1);
        world.Enemies.Remove(Body);
        trail.Tick(0.5);
        Assert.Single(fire.Hits);
        trail.Tick(0.51);
        Assert.Equal(2, fire.Hits.Count);
        world.Targets[foe] = GuardTarget.Spared;
        trail.Tick(1);
        Assert.Equal(2, fire.Hits.Count);
        trail.Tick(8);
        Assert.Equal(0, trail.Count);
        Assert.Equal(11, fire.Gone.Count);
    }

    [Fact]
    public void OldestLightsAndDamageGoTogetherWhenEitherLimitIsReached()
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        EmberTrail trail = new(world, fire);
        for (var i = 0; i <= Trail.Limit; i++) trail.Lay(Trail, Body, Rider, new(2 * i, 0, 0), Quaternion.Identity, 1);
        Assert.Equal(Trail.Limit, trail.Count);
        Assert.Empty(fire.Gone);
        trail.Tick(EmberTrail.Fades + 0.01);
        Assert.Equal(new VfxHandle(1), Assert.Single(fire.Gone));
        for (var i = 0; i < EmberTrail.Most; i++) trail.Lay(Trail, new((uint)(3000 + i)), Rider, default, Quaternion.Identity, 1);
        trail.Tick(EmberTrail.Fades + 0.01);
        Assert.Equal(EmberTrail.Most, trail.Count);
        Assert.Equal(fire.Prints.Count - trail.Count, fire.Gone.Count);
        world.Rules.EmberTrail = false;
        trail.Tick(0.01);
        Assert.Equal(0, trail.Count);
        Assert.Equal(fire.Prints.Count, fire.Gone.Count);
    }

    /// <summary>In the film each fingertip had two outlines: a hind foot lands about 0.15 m beside the print of its own hand.</summary>
    [Theory]
    [InlineData("walk", 1.8, false)]
    [InlineData("climb", 1.8, true)]
    public void AHindFootOnTheHandsPrintLeavesOneAndTheTrailKeepsItsLength(string gait, double speed, bool wall)
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        EmberTrail trail = new(world, fire);
        HorseBody body = new(Body, default, default, "salamander-ember");
        EmberSteps steps = new(world, body, Rider, trail);
        body.Heat!.Toggle(Trail);
        var loop = Mounts.Find("salamander")!.Heat!.Plants[gait];
        const double dt = 1 / 30.0;
        for (var t = dt; t < 14; t += dt)
        {
            body.Heat.Warm(1, "test");
            if (!body.Heat.Trail) body.Heat.Toggle(Trail);
            steps.Step(loop, t, dt, new(0, 0, speed * t), Quaternion.Identity, wall);
            trail.Tick(dt);
        }
        var lit = fire.Lit;
        Assert.All(lit, (print, i) => Assert.All(lit[..i], other => Assert.True(print.DistanceTo(other) > EmberTrail.Palm(Trail), $"{print} lies on {other}")));
        // Eight seconds of way, less the last strides whose hind feet are still to come.
        Assert.InRange(lit.Max(p => p.Z) - lit.Min(p => p.Z), speed * (Trail.Seconds - loop.Seconds), speed * (Trail.Seconds + 2 * loop.Seconds));
        // One which went out early always has a newer one glowing in its place.
        foreach (var gone in fire.Dims.Select(dim => (int)dim.Look.Value - 1).Distinct())
            Assert.Contains(fire.Prints.Skip(gone + 1), print => print.At.DistanceTo(fire.Prints[gone].At) <= EmberTrail.Palm(Trail));
    }

    [Fact]
    public void AnOlderPrintFadesUnderTheNewOneAndIsNeverCutOff()
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        EmberTrail trail = new(world, fire);
        trail.Lay(Trail, Body, Rider, default, Quaternion.Identity, 1);
        trail.Tick(1);
        trail.Lay(Trail, Body, Rider, new(0.15, 0, 0), Quaternion.Identity, 1);
        Assert.Equal(2, fire.Prints.Count);
        for (var i = 0; i < 2; i++) trail.Tick(EmberTrail.Fades / 3);
        Assert.Empty(fire.Gone);
        Assert.Equal([2 / 3.0, 1 / 3.0], fire.Dims.Select(dim => Math.Round(dim.Left, 6)), (a, b) => Math.Abs(a - b) < 1e-5);
        trail.Tick(EmberTrail.Fades / 3 + 0.01);
        Assert.Equal(new VfxHandle(1), Assert.Single(fire.Gone));
        trail.Tick(6);
        Assert.All(fire.Dims, dim => Assert.Equal(new VfxHandle(1), dim.Look));
        Assert.Single(fire.Gone);
    }

    /// <summary>The same steps by two animals leave both prints lying: that is what the spot has to burn like.</summary>
    [Fact]
    public void ASpotBurnsAsIfBothPrintsStillLayThere()
    {
        List<(EntityId Who, int Harm, int Step)> Burns(EntityId second)
        {
            FakeWorld world = new();
            FakeHeat fire = new(world);
            EmberTrail trail = new(world, fire);
            // Within both, on the older one's edge alone, on the newer one's edge alone.
            foreach (var (id, x) in new[] { (3001u, 0.1), (3002u, -0.8), (3003u, 1.0) })
            {
                world.Places[new(id)] = new(x, 0, 0);
                world.Enemies.Add(new(id));
            }
            List<(EntityId, int, int)> burns = [];
            for (var step = 0; step < 140; step++)
            {
                if (step == 0) trail.Lay(Trail, Body, Rider, default, Quaternion.Identity, 1);
                if (step == 40) trail.Lay(Trail, second, Rider, new(0.25, 0, 0), Quaternion.Identity, 1);
                trail.Tick(0.1);
                burns.AddRange(fire.Hits.Select(hit => (hit.Who, hit.Harm, step)));
                fire.Hits.Clear();
            }
            return burns;
        }
        var burns = Burns(Body);
        Assert.Equal(Burns(new(2080)).OrderBy(burn => (burn.Step, burn.Who.Value)), burns.OrderBy(burn => (burn.Step, burn.Who.Value)));
        foreach (var foe in burns.GroupBy(burn => burn.Who)) Assert.All(foe.Zip(foe.Skip(1)), pair => Assert.InRange(pair.Second.Step - pair.First.Step, 10, 12));
        Assert.InRange(burns.Last(burn => burn.Who == new EntityId(3001)).Step, 107, 120);
        Assert.InRange(burns.Last(burn => burn.Who == new EntityId(3002)).Step, 67, 80);
    }

    /// <summary>Each step at a creep lands on the last. If it always put that one out, there would be no trail behind it.</summary>
    [Fact]
    public void ACreepLeavesATrailAndSteppingOnTheSpotLeavesOnePrint()
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        EmberTrail trail = new(world, fire);
        for (var i = 0; i < 16; i++)
        {
            trail.Lay(Trail, Body, Rider, new(0.1 * i, 0, 0), Quaternion.Identity, 1);
            trail.Tick(0.45);
        }
        Assert.All(fire.Prints, print => Assert.Contains(fire.Lit, lit => lit.DistanceTo(print.At) <= EmberTrail.Palm(Trail)));
        Assert.InRange(fire.Lit.Length, 4, 9);

        fire = new(world);
        trail = new(world, fire);
        for (var i = 0; i < 16; i++)
        {
            trail.Lay(Trail, Body, Rider, new(0.05 * (i % 3), 0, 0), Quaternion.Identity, 1);
            Assert.Equal(fire.Prints[^1].At, fire.Lit[^1]);
            trail.Tick(0.45);
            Assert.Equal(fire.Prints[^1].At, Assert.Single(fire.Lit));
        }
    }

    [Fact]
    public void OnlyPrintsWhichShowCountAgainstTheLimit()
    {
        FakeWorld world = new();
        FakeHeat fire = new(world);
        EmberTrail trail = new(world, fire);
        var spots = Trail.Limit * 3 / 4;
        for (var i = 0; i < spots; i++)
            foreach (var beside in new[] { 0, 0.15 })
                trail.Lay(Trail, Body, Rider, new(2 * i + beside, 0, 0), Quaternion.Identity, 1);
        trail.Tick(EmberTrail.Fades + 0.01);
        Assert.Equal(Enumerable.Range(0, spots).Select(i => 2 * i + 0.15), fire.Lit.Select(print => print.X));
        for (var i = spots; i <= Trail.Limit; i++) trail.Lay(Trail, Body, Rider, new(2 * i, 0, 0), Quaternion.Identity, 1);
        trail.Tick(EmberTrail.Fades + 0.01);
        Assert.Equal(Trail.Limit, fire.Lit.Length);
        // Nothing burns behind the oldest light, not even what lay under it.
        world.Places[new(3001)] = default;
        world.Enemies.Add(new(3001));
        trail.Tick(0.3);
        Assert.Empty(fire.Hits);
    }
}
