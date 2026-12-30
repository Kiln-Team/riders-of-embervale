// SPDX-License-Identifier: MIT
// What a tamed dragon's fire breaks and digs: the blasts alone, over flat land whose bases and protected places the test says; and on a flight, over the game's stand-in (OwnRideTests).
using System.Numerics;
using System.Reflection;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

internal sealed partial class FakeOwn
{
    internal readonly List<OwnBlast> Dug = [];
    private OwnDigs? _digs;

    partial void Digs(EntityId dragon, EntityId rider, in OwnStrike strike)
    {
        Assert.Equal(Ann, rider);
        _digs ??= new(new OwnTrenchTests.Land { High = (x, z) => High(x, z) });
        _digs.Strikes(dragon, rider, strike);
        Dug.AddRange(_digs.Step(strike.Seconds, Rule.FireDestroys).Select(b => b.Blast));
    }
}

public sealed class OwnTrenchTests
{
    private const double Step = 1 / 30.0, Ground = 100;
    private static readonly EntityId Dragon = new(1), Ann = new(7);
    private static readonly Vector3 Down = Vector3.Normalize(new(0, -0.5f, 1));

    internal sealed class Land : IOwnDigWorld
    {
        internal Func<double, double, double?> High = (_, _) => OwnTrenchTests.Ground;
        internal Func<WorldPosition, OwnLand> Holds = _ => OwnLand.Wild;
        public double? Ground(WorldPosition place) => High(place.X, place.Z);
        public OwnLand Whose(EntityId rider, WorldPosition at, float radius) => Holds(at);
        internal readonly List<OwnBreathDug> Breaths = [];
        public void Breathed(EntityId rider, in OwnBreathDug came) => Breaths.Add(came);
    }

    /// <summary>Lets so many steps pass with the jet on the place each step says; null: on nothing.</summary>
    private static List<OwnBlast> Burn(OwnDigs digs, int steps, Func<int, WorldPosition?> at, FireDestroys destroys = FireDestroys.WildAndRuins, OwnStruck what = OwnStruck.Ground, Vector3? way = null)
    {
        List<OwnBlast> all = [];
        for (var i = 0; i < steps; i++)
        {
            if (at(i) is { } place) digs.Strikes(Dragon, Ann, new(place, way ?? Down, 30, what, Step));
            all.AddRange(digs.Step(Step, destroys).Select(b => b.Blast));
        }
        return all;
    }

    private static WorldPosition At(double z, double y = Ground, double x = 0) => new(x, y, z);
    private static void Passes(OwnDigs digs, double seconds) => Burn(digs, (int)(seconds / Step), _ => null);

    /// <summary>A wild animal of the game keeps no ground from her, whether it is her fire, a hole or the place beside her head: nobody loses anything by it. Whoever may be somebody's does: a villager, a tame animal, a companion on the players' side,
    /// and one of which nobody knows whose it is.</summary>
    [Fact]
    public void OnlyAnAnimalThatIsNobodysKeepsNoGround()
    {
        Assert.True(LiveOwnTrench.IsNobodys(wildlife: true, tame: false, villager: false, Faction.Wildlife));
        Assert.True(LiveOwnTrench.IsNobodys(wildlife: true, tame: false, villager: false, Faction.WildBeast));
        foreach (var side in Enum.GetValues<Faction>().Select(static one => (Faction?)one).Append(null))
        {
            Assert.False(LiveOwnTrench.IsNobodys(wildlife: true, tame: true, villager: false, side));
            Assert.False(LiveOwnTrench.IsNobodys(wildlife: true, tame: false, villager: true, side));
            Assert.False(LiveOwnTrench.IsNobodys(wildlife: false, tame: false, villager: false, side));
            if (side is not (Faction.Wildlife or Faction.WildBeast)) Assert.False(LiveOwnTrench.IsNobodys(wildlife: true, tame: false, villager: false, side));
        }
    }

    /// <summary>The ground under her own feet: the jet goes over it and nothing is taken, and the trench begins where that ends.</summary>
    [Fact]
    public void WhatSheStandsOnIsLeft()
    {
        Land land = new();
        OwnDigs digs = new(land);
        List<OwnBlast> all = [];
        for (var i = 0; i < 61; i++)
        {
            digs.Strikes(Dragon, Ann, new(At(i * 0.5), Down, 30, OwnStruck.Ground, Step) { Spares = i * 0.5 is > 9 and < 16 });
            all.AddRange(digs.Step(Step, FireDestroys.WildAndRuins).Select(b => b.Blast));
        }
        Assert.DoesNotContain(all, b => b.At.Z is > 9.5 and < 15.5);
        Assert.Equal((5, 8), (all.Count(b => b.At.Z < 10), all.Count(b => b.At.Z > 15)));
        // Nor does it break a wall there.
        digs.Strikes(Dragon, Ann, new(At(40, 101), Vector3.UnitZ, 3, OwnStruck.Wall, Step) { Spares = true });
        Assert.Empty(Burn(digs, 30, _ => null));
        Passes(digs, 2);
        Assert.Equal(14, Assert.Single(land.Breaths).UnderHer);
    }

    [Fact]
    public void ASweptJetDigsATrench()
    {
        var blasts = Burn(new(new Land()), 61, i => At(i * 0.5));
        Assert.InRange(blasts.Count, 16, 18);
        Assert.All(blasts, b =>
        {
            Assert.InRange(b.Radius, OwnNumbers.BlastSmall, OwnNumbers.BlastBig);
            // The middle over the ground, so that the whole ball takes 1.5 to 2 m and some 4 m across.
            Assert.InRange(b.At.Y - Ground, 0.4, 0.8);
            Assert.InRange(b.Radius - (b.At.Y - Ground), 1.4, 2.1);
            Assert.InRange(2 * Math.Sqrt(b.Radius * b.Radius - Math.Pow(b.At.Y - Ground, 2)), 4, 5);
            Assert.InRange(b.At.X, -0.31, 0.31);
        });
        var gaps = blasts.Zip(blasts.Skip(1), (a, b) => b.At.Z - a.At.Z).ToArray();
        Assert.All(gaps, g => Assert.InRange(g, 1.1, 2.5));
        // Not a row of balls all alike.
        Assert.True(blasts.Select(b => Math.Round(b.Radius, 2)).Distinct().Count() > 5);
        // The same places give the same blasts: by the place, never by chance.
        Assert.Equal(blasts, Burn(new(new Land()), 61, i => At(i * 0.5)));
    }

    [Fact]
    public void EveryBreathThatMetSomethingIsToldOnceWithWhatCameOfIt()
    {
        var land = new Land { Holds = at => at.Z < 10 ? OwnLand.Spared : OwnLand.Wild };
        var digs = new OwnDigs(land);
        var blasts = Burn(digs, 40, i => At(i * 0.8)).Count;
        Assert.Empty(land.Breaths);
        Passes(digs, 5);
        var came = Assert.Single(land.Breaths);
        Assert.Equal((40, 0, blasts), (came.OnGround, came.OnWalls, came.Blasts));
        Assert.True(came.LeftWhole > 0 && blasts > 0, $"{came}");
        Passes(digs, 5);
        Assert.Single(land.Breaths);
    }

    [Fact]
    public void OneBreathDigsAPlaceOnce()
    {
        OwnDigs digs = new(new Land());
        var there = Burn(digs, 21, i => At(i * 0.5));
        var back = Burn(digs, 21, i => At(10 - i * 0.5));
        Assert.True(there.Count > 4);
        Assert.Empty(back);
        // A short tap of the key is the same breath; after a while it is a new one.
        Passes(digs, 0.5);
        Assert.Empty(Burn(digs, 3, _ => At(0)));
        Passes(digs, 2);
        Assert.Single(Burn(digs, 3, _ => At(0)));
    }

    [Fact]
    public void HeldOnOneSpotItDigsNoDeeperThanFourMetres()
    {
        var floor = Ground;
        Land land = new() { High = (_, _) => floor };
        OwnDigs digs = new(land);
        for (var breath = 0; breath < 10; breath++)
        {
            foreach (var blast in Burn(digs, 10, _ => At(0, floor))) floor = Math.Min(floor, blast.At.Y - blast.Radius);
            Passes(digs, 2);
        }
        Assert.InRange(floor, Ground - OwnNumbers.DigsAtMost - 0.001, Ground - 3);
    }

    [Fact]
    public void AGapIsFilledButNoJump()
    {
        var gap = Burn(new(new Land()), 3, i => At(i == 0 ? 0 : 8));
        Assert.Equal(5, gap.Count);
        var jump = Burn(new(new Land()), 3, i => At(i == 0 ? 0 : 50));
        Assert.Equal(2, jump.Count);
        Assert.All(jump, b => Assert.True(Math.Abs(b.At.Z) < 1 || Math.Abs(b.At.Z - 50) < 1));
    }

    [Fact]
    public void AWallTakesSeveralBlastsOneBehindTheOtherAndOnce()
    {
        OwnDigs digs = new(new Land());
        var way = Vector3.UnitZ;
        var at = At(10, Ground + 3);
        List<(int Step, OwnBlast Blast)> made = [];
        for (var i = 0; i < 12; i++)
            foreach (var blast in Burn(digs, 1, _ => at, what: OwnStruck.Wall, way: way)) made.Add((i, blast));
        Assert.Equal(OwnNumbers.BlastsInto, made.Count);
        Assert.InRange((made[^1].Step - made[0].Step) * Step, 0.1, 0.35);
        Assert.Equal([10.6, 11.8, 13.0], made.Select(m => Math.Round(m.Blast.At.Z, 1)));
        Assert.All(made, m => Assert.Equal((at.Y, OwnStruck.Wall), (m.Blast.At.Y, m.Blast.What)));
        // A new breath breaks no further into the same hole.
        Passes(digs, 2);
        Assert.Empty(Burn(digs, 12, _ => At(11, Ground + 3), what: OwnStruck.Wall, way: way));
        // Beside it, it does.
        Assert.NotEmpty(Burn(digs, 12, _ => At(10, Ground + 3, 4), what: OwnStruck.Wall, way: way));
    }

    [Fact]
    public void AWallLeftWholeByTheSettingOrABaseCanStillBeBrokenLater()
    {
        var way = Vector3.UnitZ;

        // Spared by Nothing, then Wild And Ruins on a new breath (and once really broken, still holed).
        OwnDigs byNothing = new(new Land());
        var ruin = At(10, Ground + 3);
        Assert.Empty(Burn(byNothing, 12, _ => ruin, FireDestroys.Nothing, OwnStruck.Wall, way));
        Passes(byNothing, 2);
        Assert.Equal(OwnNumbers.BlastsInto, Burn(byNothing, 12, _ => ruin, FireDestroys.WildAndRuins, OwnStruck.Wall, way).Count);
        Passes(byNothing, 2);
        Assert.Empty(Burn(byNothing, 12, _ => At(11, Ground + 3), FireDestroys.WildAndRuins, OwnStruck.Wall, way));

        // Setting turned back on right away, within the same breath.
        var fresh = At(10, Ground + 3, 10);
        Assert.Empty(Burn(byNothing, 6, _ => fresh, FireDestroys.Nothing, OwnStruck.Wall, way));
        Assert.Equal(OwnNumbers.BlastsInto, Burn(byNothing, 12, _ => fresh, FireDestroys.WildAndRuins, OwnStruck.Wall, way).Count);

        // Spared by a base under Wild And Ruins, then broken once Also Bases is on (new breath and mid-breath).
        OwnDigs inBase = new(new Land { Holds = _ => OwnLand.Theirs });
        Assert.Empty(Burn(inBase, 12, _ => ruin, FireDestroys.WildAndRuins, OwnStruck.Wall, way));
        Passes(inBase, 2);
        Assert.Equal(OwnNumbers.BlastsInto, Burn(inBase, 12, _ => ruin, FireDestroys.AlsoBases, OwnStruck.Wall, way).Count);
        Passes(inBase, 2);
        Assert.Empty(Burn(inBase, 12, _ => At(11, Ground + 3), FireDestroys.AlsoBases, OwnStruck.Wall, way));

        OwnDigs rightAway = new(new Land { Holds = _ => OwnLand.Theirs });
        Assert.Empty(Burn(rightAway, 12, _ => ruin, FireDestroys.WildAndRuins, OwnStruck.Wall, way));
        Assert.Equal(OwnNumbers.BlastsInto, Burn(rightAway, 12, _ => ruin, FireDestroys.AlsoBases, OwnStruck.Wall, way).Count);

        // One rider refused in somebody else's base does not shield the wall from its owner, and does not spam checks in one breath.
        EntityId otherDragon = new(2), ben = new(8);
        var annChecks = 0;
        OwnDigs rights = new(new RiderLand(rider =>
        {
            if (rider == Ann)
            {
                annChecks++;
                return OwnLand.Spared;
            }
            return OwnLand.Theirs;
        }));
        Assert.Empty(Burn(rights, 18, _ => ruin, FireDestroys.AlsoBases, OwnStruck.Wall, way));
        Assert.Equal(OwnNumbers.BlastsInto, annChecks);
        List<OwnBlast> benBlasts = [];
        for (var i = 0; i < 12; i++)
        {
            rights.Strikes(otherDragon, ben, new(ruin, way, 30, OwnStruck.Wall, Step));
            benBlasts.AddRange(rights.Step(Step, FireDestroys.AlsoBases).Select(b => b.Blast));
        }
        Assert.Equal(OwnNumbers.BlastsInto, benBlasts.Count);

        // Each broken wall uses one of the HolesKept slots, and refused walls never evict real holes.
        OwnDigs cap = new(new Land { Holds = at => at.X >= OwnNumbers.HolesKept * 10 ? OwnLand.Theirs : OwnLand.Wild });
        for (var h = 0; h < OwnNumbers.HolesKept; h++)
            Assert.Equal(OwnNumbers.BlastsInto, Burn(cap, 12, _ => At(10, Ground + 3, h * 10), FireDestroys.WildAndRuins, OwnStruck.Wall, way).Count);
        Assert.Empty(Burn(cap, 12, _ => At(10, Ground + 3, OwnNumbers.HolesKept * 10), FireDestroys.Nothing, OwnStruck.Wall, way));
        Assert.Empty(Burn(cap, 12, _ => At(10, Ground + 3, (OwnNumbers.HolesKept + 1) * 10), FireDestroys.WildAndRuins, OwnStruck.Wall, way));
        Passes(cap, 2);
        Assert.Empty(Burn(cap, 12, _ => At(11, Ground + 3, 0), FireDestroys.WildAndRuins, OwnStruck.Wall, way));
    }

    private sealed class RiderLand(Func<EntityId, OwnLand> whose) : IOwnDigWorld
    {
        public double? Ground(WorldPosition place) => OwnTrenchTests.Ground;
        public OwnLand Whose(EntityId rider, WorldPosition at, float radius) => whose(rider);
    }

    [Fact]
    public void TheSideOfATrenchIsNoWall()
    {
        OwnDigs digs = new(new Land());
        Assert.Single(Burn(digs, 2, _ => At(0)));
        Passes(digs, 2);
        var side = Burn(digs, 12, _ => At(1.5, Ground - 1), what: OwnStruck.Wall, way: Vector3.UnitZ);
        Assert.All(side, b => Assert.Equal(OwnStruck.Ground, b.What));
    }

    [Fact]
    public void AStepHasNoMoreThanItCanBearAndNothingIsSavedUp()
    {
        OwnDigs digs = new(new Land());
        var most = 0;
        for (var i = 1; i <= 30; i++)
        {
            for (uint d = 1; d <= OwnRules.MostOut; d++) digs.Strikes(new(d), Ann, new(At(i * 6, x: d * 20), Down, 30, OwnStruck.Ground, Step));
            var blasts = digs.Step(Step, FireDestroys.WildAndRuins);
            most = Math.Max(most, blasts.Count);
            Assert.InRange(blasts.Count, 0, OwnNumbers.BlastsPerStep);
            Assert.All(blasts.GroupBy(b => b.Blast.At.X > 0 ? (int)Math.Round(b.Blast.At.X / 20) : 0), one => Assert.InRange(one.Count(), 1, OwnNumbers.BlastsPerDragon));
        }
        Assert.Equal(OwnNumbers.BlastsPerStep, most);
        // What could not come is gone: after a moment nothing follows.
        Passes(digs, OwnNumbers.BlastLate);
        Assert.Empty(Burn(digs, 30, _ => null));
    }

    [Theory]
    // Nothing: nowhere. The default: the wild and ruins alone.
    [InlineData(FireDestroys.Nothing, 0, false)]
    [InlineData(FireDestroys.Nothing, 1, false)]
    [InlineData(FireDestroys.Nothing, 2, false)]
    [InlineData(FireDestroys.WildAndRuins, 0, true)]
    [InlineData(FireDestroys.WildAndRuins, 1, false)]
    [InlineData(FireDestroys.WildAndRuins, 2, false)]
    // Also bases: where the rider may build. Somebody else's base and protected places never.
    [InlineData(FireDestroys.AlsoBases, 0, true)]
    [InlineData(FireDestroys.AlsoBases, 1, true)]
    [InlineData(FireDestroys.AlsoBases, 2, false)]
    public void TheSettingAndThePlaceDecide(FireDestroys destroys, int land, bool digs)
    {
        Land world = new() { Holds = _ => (OwnLand)land };
        var ground = Burn(new(world), 5, _ => At(0), destroys);
        var wall = Burn(new(world), 12, _ => At(0, Ground + 3), destroys, OwnStruck.Wall, Vector3.UnitZ);
        Assert.Equal(digs, ground.Count > 0);
        Assert.Equal(digs, wall.Count > 0);
    }

    [Fact]
    public void TheWildAndRuinsAreTheDefault() => Assert.Equal(FireDestroys.WildAndRuins, new HorseRules().FireDestroys);

    /// <summary>Down to where her fire reaches the ground, and holding it.</summary>
    private static FakeOwn BurnsTheGround(HorseRules rules)
    {
        var game = FakeOwn.Flying();
        game.Rule = rules;
        game.Hold(1).Pitch = -30;
        game.Run(30, () => game.Dragon.At.Y < 30);
        game.Pitch = -40;
        game.Fires(true).Run(5);
        return game;
    }

    [Fact]
    public void AFlightWithFireDigs()
    {
        var game = BurnsTheGround(new HorseRules());
        Assert.NotEmpty(game.Struck);
        Assert.All(game.Struck, s =>
        {
            Assert.InRange(s.Way.Length(), 0.99f, 1.01f);
            Assert.Equal(OwnStruck.Ground, s.What);
            Assert.InRange(s.At.Y - FakeOwn.Home.Y, -0.5, 0.5);
        });
        Assert.True(game.Dug.Count > 3);
        // And nothing once her mouth has closed.
        game.Fires(false).Run(5);
        var struck = game.Struck.Count;
        game.Run(2);
        Assert.Equal(struck, game.Struck.Count);
    }

    [Fact]
    public void WithTheSettingOnNothingAFlightDigsNothing()
    {
        var game = BurnsTheGround(new HorseRules(new HorseSettings { Dragons = new() { WhatFireDestroys = FireDestroys.Nothing } }));
        Assert.NotEmpty(game.Struck);
        Assert.Empty(game.Dug);
    }

    /// <summary>The lab's questions (lab/DragonRideLab/TrenchQuestions.cs) reach into the mod by name.</summary>
    [Fact]
    public void TheLabFindsWhatItAsksFor()
    {
        WarHorseLab.Reach.Find = static () => typeof(OwnDigs).Assembly;
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var (type, names) in new (string, string[])[]
        {
            ("Kit", ["_mod"]), ("WarHorseMod", ["_own", "_nest", "StepMs"]), ("LiveOwnDragons", ["_trench", "_trees", "_solids", "Ground", "Look"]), ("LiveOwnTrees", ["Around"]), ("LiveSolids", ["Last"]), ("IHuntLook", ["Next"]), ("LiveOwnTrench", ["Strikes", "Whose", "WhoseTree", "Struck"]),
            ("OwnTrees", ["IsTree"]), ("DragonBody", ["Met", "Against", "OverGround"]), ("AirMet", ["Named", "Hits", "Step"]),
            ("OwnDragons", ["RideOf"]), ("OwnRide", ["Wind", "Looks", "Body", "Way"]), ("OwnLooks", ["Burns"]), ("HorseWind", ["Share", "Spent"]),
            ("Settings", ["Rules"]), ("HorseRules", ["_values", "FireDestroys"]), ("HorseSettings", ["Dragons"]), ("DragonSettings", ["WhatFireDestroys"]),
        })
            foreach (var name in names) Assert.True(WarHorseLab.Reach.Type(type).GetMember(name, any).Length > 0, $"{type}.{name}");
        Assert.NotNull(Activator.CreateInstance(WarHorseLab.Reach.Type("OwnStrike"), FakeOwn.Home, Vector3.UnitY, 20f, Enum.Parse(WarHorseLab.Reach.Type("OwnStruck"), "Wall"), 0.1));
    }
}
