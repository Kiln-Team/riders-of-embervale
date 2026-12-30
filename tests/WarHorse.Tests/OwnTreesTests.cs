// SPDX-License-Identifier: MIT
// Which trees a tamed dragon brings down: with her body, a moment before she is there, and with her fire. The world is a few trunks that the test puts there; whose the land is it says too.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class OwnTreesTests
{
    private const double Step = 1 / 30.0, Ground = 100;
    private static readonly EntityId Dragon = new(1), Ann = new(7), Bob = new(8);
    /// <summary>Her feet hang so far below the point she turns about.</summary>
    private const double Hangs = DragonNumbers.Hangs;
    private const string Oak = "Scatter_Loot_Grassland_Above_Tree_02_c";

    private sealed class Wood : IOwnTreesWorld
    {
        internal readonly List<HuntSolid> Stand = [];
        internal readonly Dictionary<EntityId, WorldPosition> Places = [];
        internal readonly List<WorldPosition> Checked = [];
        internal readonly List<(EntityId Rider, EntityId Tree, bool Planted, double At)> Fallen = [];
        internal readonly List<OwnFelled> Told = [];
        internal readonly List<(WorldPosition At, Vector3 Way, float Size, double After, double Then)> Seen = [];
        internal readonly HashSet<EntityId> NoTrees = [];
        /// <summary>Whom the game was asked about, and when.</summary>
        internal readonly List<(EntityId Tree, double At)> Asked = [];
        internal Func<WorldPosition, OwnLand> Holds = static _ => OwnLand.Wild;
        internal int Looks, Takes = 3;
        internal double Now;
        internal double? Land;
        /// <summary>Those that leave no wood.</summary>
        internal readonly HashSet<EntityId> Burnt = [];
        double? IOwnTreesWorld.Ground(WorldPosition below) => Land;

        /// <summary>A trunk half a metre thick, and a crown over it.</summary>
        internal EntityId Tree(double x, double z, double high = 9, string name = Oak, double foot = Ground)
        {
            EntityId one = new((uint)(1000 + Stand.Count));
            Places[one] = new(x, foot, z);
            Stand.Add(new(name, new(x - 0.25, foot, z - 0.25), new(x + 0.25, foot + high, z + 0.25), one));
            Stand.Add(new(name, new(x - 1.5, foot + high, z - 1.5), new(x + 1.5, foot + high + 3, z + 1.5), one));
            return one;
        }

        private sealed class Look(Wood wood, WorldPosition min, WorldPosition max) : IHuntLook
        {
            private int _in;
            public IReadOnlyList<HuntSolid>? Next() => ++_in < wood.Takes ? null
                : [.. wood.Stand.Where(s => s.Max.X >= min.X && s.Min.X <= max.X && s.Max.Z >= min.Z && s.Min.Z <= max.Z && s.Max.Y >= min.Y && s.Min.Y <= max.Y)];
        }

        public IHuntLook Around(WorldPosition min, WorldPosition max)
        {
            Looks++;
            return new Look(this, min, max);
        }

        public WorldPosition? Stands(EntityId tree) => Places.TryGetValue(tree, out var at) ? at : null;

        public OwnLand Whose(EntityId rider, WorldPosition foot)
        {
            Checked.Add(foot);
            return Holds(foot);
        }

        public bool Fells(EntityId dragon, EntityId rider, EntityId tree, bool planted, bool burnt)
        {
            Assert.Equal(Dragon, dragon);
            Asked.Add((tree, Now));
            if (NoTrees.Contains(tree)) return false;
            Fallen.Add((rider, tree, planted, Now));
            if (burnt) Burnt.Add(tree);
            Stand.RemoveAll(s => s.One == tree);
            Places.Remove(tree);
            return true;
        }

        public void Shows(WorldPosition at, Vector3 way, float size, double after) => Seen.Add((at, way, size, after, Now));
        public void Felled(EntityId rider, in OwnFelled came) => Told.Add(came);
        internal EntityId[] Down => [.. Fallen.Select(f => f.Tree)];
    }

    /// <summary>One dragon that flies straight on, from where the test puts her.</summary>
    private sealed class Flight
    {
        internal readonly Wood Wood = new();
        internal readonly OwnTrees Trees;
        internal WorldPosition Feet = new(0, Ground + 1, 0);
        internal Vector3 Goes = new(0, 0, 35);
        internal float Size = 1;
        internal float? Over = 1;
        internal FireDestroys Destroys = FireDestroys.WildAndRuins;
        internal OwnBreath? Breath;
        internal (EntityId Thing, double Hits)? Touches;
        /// <summary>Seconds from one step of the server to the next.</summary>
        internal double Every = Step;
        private ulong _step;

        internal Flight(bool ridden = true)
        {
            Trees = new(Wood);
            if (ridden) Trees.Begins(Dragon, Ann);
        }

        internal Flight Run(double seconds, Action? each = null)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Every); i++)
            {
                _step++;
                Wood.Now += Every;
                each?.Invoke();
                Trees.Sees(Dragon, new DragonBody(Feet, Quaternion.Identity, Over, 1, true)
                {
                    Met = Touches is { } t ? new AirMet(-Vector3.UnitZ, t.Hits, false, "Prop", _step, Feet) : null, Against = Touches?.Thing ?? default,
                });
                Trees.Flies(Dragon, Size, Goes);
                Trees.Breathes(Dragon, Breath);
                Trees.Step(Every, Destroys);
                Feet = HuntTrap.At(Feet, Goes * (float)Every);
            }
            return this;
        }

        /// <summary>She hangs in the air there and burns the way she is told.</summary>
        internal Flight Burns(WorldPosition mouth, Vector3 way, float? meets, double seconds, float reach = 80)
        {
            (Goes, Over, Feet) = (default, 60, new(mouth.X, mouth.Y + 20, mouth.Z));
            Breath = new(true, mouth, Vector3.Normalize(way), meets, reach);
            Run(seconds);
            Breath = null;
            return this;
        }
    }

    // ------------------------------------------------------------------------------------------------------------- her body

    [Fact]
    public void ATreeFallsAMomentBeforeSheIsThereAndTheRestStand()
    {
        var game = new Flight();
        var ahead = game.Wood.Tree(0.5, 60);
        game.Wood.Tree(22, 60);
        game.Wood.Tree(-22, 40);
        game.Run(3);
        var fell = Assert.Single(game.Wood.Fallen);
        Assert.Equal((Ann, ahead, false), (fell.Rider, fell.Tree, fell.Planted));
        Assert.Empty(game.Wood.Burnt);
        // Her nose is there after (60 - 6 - 2) / 35 seconds: before that, but not half a second.
        Assert.InRange((60 - 0.25 - DragonNumbers.MadeAt * 8.6) / 35 - fell.At, 0.1, 0.4);
    }

    [Theory]
    [InlineData(35, true)]
    [InlineData(5, false)]
    public void HerWingsTakeWhatTheirArmsReachButNotAsSheComesDown(float speed, bool falls)
    {
        var game = new Flight { Goes = new(0, 0, speed) };
        game.Wood.Tree(8, 40);
        game.Wood.Tree(-8, 40);
        game.Run(60 / speed);
        Assert.Equal(falls ? 2 : 0, game.Wood.Fallen.Count);
    }

    /// <summary>She comes down with spread wings: what stands in them or under her falls, though she hardly goes ahead.</summary>
    [Fact]
    public void WhereSheLandsWhatStandsInHerWayFalls()
    {
        var game = new Flight { Feet = new(0, Ground + 30, 0), Goes = new(0, -6, 0.5f), Over = 30 };
        HashSet<EntityId> under = [game.Wood.Tree(0, 3), game.Wood.Tree(8, 1), game.Wood.Tree(-8, 1)];
        game.Wood.Tree(0, 30);
        game.Run(4.5);
        Assert.Equal(under, game.Wood.Down.ToHashSet());
    }

    /// <summary>No tree falls without a cause one sees: splinters where she strikes it, as she is there; flames on it where her fire did it.</summary>
    [Fact]
    public void EachThatFallsShowsWhy()
    {
        var game = new Flight { Goes = new(0, 0, 35) };
        game.Wood.Tree(0.5, 60);
        game.Wood.NoTrees.Add(game.Wood.Tree(-0.5, 75));
        game.Run(3);
        var crash = Assert.Single(game.Wood.Seen);
        Assert.Equal((0.5, 60, Vector3.UnitZ), (crash.At.X, crash.At.Z, crash.Way));
        // As high as she flies, and as her nose is there.
        Assert.InRange(crash.At.Y, Ground + 1, Ground + 9);
        Assert.InRange(crash.After, 0.05, OwnNumbers.FellsAhead);
        Assert.Equal((60 - 0.25 - DragonNumbers.MadeAt * (8 + 2.4)) / 35, crash.Then + crash.After, 0.12);

        var fire = new Flight();
        for (var i = 0; i < 5; i++) fire.Wood.Tree(0.5, 20 + i * 5, high: 5 + i * 3);
        fire.Burns(new(0, Ground + 5, 0), Vector3.UnitZ, null, 1.2).Run(2);
        Assert.Equal(5, fire.Wood.Fallen.Count);
        Assert.Equal(fire.Wood.Fallen.Select(f => f.At), fire.Wood.Seen.Select(s => s.Then));
        Assert.All(fire.Wood.Seen, s => Assert.True(s is { After: 0, Size: >= 0.6f and <= 1.6f } && s.Way == Vector3.Zero && s.At.Y > Ground + 1 && s.At.Y <= Ground + OwnNumbers.TreeBurnsAt, $"{s}"));
        Assert.True(fire.Wood.Seen.Max(s => s.Size) > fire.Wood.Seen.Min(s => s.Size));

        // Where a tree stays nothing is shown.
        var home = new Flight();
        home.Wood.Holds = static _ => OwnLand.Theirs;
        home.Wood.Tree(0, 40);
        Assert.Empty(home.Run(2).Wood.Seen);
    }

    /// <summary>A first look at a wood takes the server three to four seconds. She dives into it, and flies on through more of it than one look covers: she is never among trees nobody knows.</summary>
    [Theory]
    [InlineData(35)]
    [InlineData(55)]
    public void AsLongAsALookTakesSheIsNeverAmongTreesNobodyKnows(float speed)
    {
        const double looks = 4;
        var game = new Flight { Feet = new(0, Ground + 1 + 150, -400), Goes = Vector3.Normalize(new(0, -150, 400)) * speed, Over = 151 };
        game.Wood.Takes = (int)(looks / Step);
        var trees = Enumerable.Range(0, 60).Select(i => game.Wood.Tree(0.5, 20 + i * 25)).ToArray();
        game.Run(Math.Sqrt(150 * 150 + 400 * 400) / speed, () => game.Over = (float)(game.Feet.Y - Ground));
        (game.Goes, game.Over, game.Feet) = (new(0, 0, speed), 1, new(0, Ground + 1, game.Feet.Z));
        game.Run(1400 / speed);
        Assert.All(trees.Take(55), tree => Assert.Contains(tree, game.Wood.Down));
        // And it isn't looked at all the time.
        Assert.InRange(game.Wood.Looks, 3, (int)(1850 / speed / looks));
    }

    [Fact]
    public void OverTheTopsNothingFalls()
    {
        var game = new Flight { Feet = new(0, Ground + 16, 0), Over = 16 };
        game.Wood.Tree(0, 60, high: 9);
        game.Run(3);
        Assert.Empty(game.Wood.Fallen);
    }

    [Fact]
    public void SheStandsOrLeansAndNothingFalls()
    {
        var game = new Flight { Goes = new(0, 0, 0.5f) };
        game.Wood.Tree(0, 5);
        game.Run(4);
        Assert.Empty(game.Wood.Fallen);
    }

    [Fact]
    public void ABiggerOneBringsDownMore()
    {
        int Fell(float size)
        {
            var game = new Flight { Size = size };
            foreach (var side in new[] { 4, 8, 12, 14 }) game.Wood.Tree(side, 40);
            game.Run(3);
            return game.Wood.Fallen.Count;
        }
        Assert.True(Fell(1.4f) > Fell(1));
    }

    /// <summary>A tree that grew again since the last look isn't in the list: what she is stopped by is asked for by itself, if the world can say where it stands.</summary>
    [Fact]
    public void WhatSheRanIntoFallsThoughNobodyKnewOfIt()
    {
        EntityId unknown = new(77);
        var game = new Flight { Touches = (unknown, 20) };
        game.Wood.Places[unknown] = new(0, Ground, 5);
        Assert.Equal([unknown], game.Run(1).Wood.Down);

        var slow = new Flight { Touches = (unknown, 1) };
        slow.Wood.Places[unknown] = new(0, Ground, 5);
        Assert.Empty(slow.Run(1).Wood.Fallen);

        var unplaced = new Flight { Touches = (unknown, 20) }.Run(1);
        Assert.Empty(unplaced.Wood.Fallen);
        Assert.Empty(unplaced.Wood.Checked);
    }

    /// <summary>Hitting an overhanging tree checks the land where the tree stands, not under the dragon's feet, before and after the look is ready.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void HittingATreeChecksItsOwnLandNotTheDragonsFeet(bool beforeList, bool treeInBase)
    {
        var game = new Flight { Goes = new(0, 0, 4), Feet = new(0, Ground + 1, 0) };
        game.Wood.Takes = beforeList ? 1000 : 1;
        game.Wood.Holds = at => treeInBase == (at.X >= 10) ? OwnLand.Theirs : OwnLand.Wild;
        var tree = game.Wood.Tree(12, 0);
        if (!beforeList)
        {
            game.Trees.Knows(new(-300, Ground - 200, -300), new(300, Ground + 200, 300), game.Wood.Stand);
            game.Run(2);
            game.Feet = new(0, Ground + 1, 0);
        }
        game.Touches = (tree, 20);
        game.Run(1);
        Assert.Equal(treeInBase ? [] : [tree], game.Wood.Down);
        Assert.Equal(12, Assert.Single(game.Wood.Checked).X);
        if (!treeInBase) Assert.Equal(12, Assert.Single(game.Wood.Seen).At.X);
    }

    /// <summary>Both the sweep and direct contact check the tree's root for bases and protected zones, for a wild dragon too.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnOverhangingTreeChecksItsRootOnBothCollisionPaths(bool treeInBase)
    {
        var sweep = new Flight { Goes = new(0, 0, 35), Feet = new(0, Ground + 1, 0) };
        sweep.Wood.Holds = at => treeInBase == (at.X >= 10) ? OwnLand.Theirs : OwnLand.Wild;
        var tree = sweep.Wood.Tree(12, 40);
        // A branch reaching across the base edge into the dragon's path.
        sweep.Wood.Stand.Add(new(Oak, new(-1, Ground + 3, 39), new(12, Ground + 6, 41), tree));
        sweep.Run(2);
        Assert.Equal(treeInBase ? [] : [tree], sweep.Wood.Down);
        Assert.Equal(12, Assert.Single(sweep.Wood.Checked).X);

        // Protected zone on the tree's side spares it even with AlsoBases; wild dragon obeys the same rule.
        var spared = new Flight(ridden: false) { Goes = new(0, 0, 4), Feet = new(0, Ground + 1, 0), Destroys = FireDestroys.AlsoBases };
        spared.Trees.Comes(Dragon);
        spared.Wood.Takes = 1000;
        spared.Wood.Holds = at => at.X >= 10 ? OwnLand.Spared : OwnLand.Wild;
        var root = new EntityId(77);
        spared.Wood.Places[root] = new(12, Ground, 0);
        spared.Touches = (root, 20);
        spared.Run(1);
        Assert.Empty(spared.Wood.Down);
        Assert.Equal(12, Assert.Single(spared.Wood.Checked).X);
    }

    /// <summary>A tree whose location is gone or reused elsewhere before its wait ends is never asked about or felled.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AContactedTreeWhoseLocationVanishesOrMovesIsNotFelled(bool vanishes)
    {
        var game = new Flight { Goes = new(0, 0, 4), Feet = new(0, Ground + 1, 0) };
        game.Wood.Takes = 1000;
        var tree = new EntityId(77);
        game.Wood.Places[tree] = new(12, Ground, 0);
        game.Touches = (tree, 20);
        game.Run(0.1);
        game.Touches = null;
        if (vanishes) game.Wood.Places.Remove(tree);
        else game.Wood.Places[tree] = new(60, Ground, 0);
        game.Run(1);
        Assert.Empty(game.Wood.Down);
        Assert.Empty(game.Wood.Checked);
        Assert.Empty(game.Wood.Asked);
    }

    // ------------------------------------------------------------------------------------------------------- not too young

    /// <summary>Kiln 33.31 reads what a tree is before the game has filled it in, if it is asked in the step after the tree was made, and the server ends. So nobody asks about one before it has been known for half a
    /// second and ten steps, whether she flies into it, burns it or has run into it; and then it falls all the same.</summary>
    [Theory]
    [InlineData("body", Step)]
    [InlineData("fire", Step)]
    [InlineData("touch", Step)]
    [InlineData("body", 0.2)]
    [InlineData("fire", 0.2)]
    [InlineData("touch", 0.2)]
    public void NobodyAsksAboutATreeThatHasOnlyJustBeenMade(string how, double every)
    {
        var game = new Flight { Every = every, Goes = new(0, 0, 4), Feet = new(0, Ground + 1, -30) };
        game.Wood.Takes = 1;
        game.Run(2);
        Assert.Empty(game.Wood.Asked);
        // The land is looked at anew, and there it stands, right before her.
        var born = game.Wood.Now;
        var tree = how == "touch" ? new EntityId(77) : game.Wood.Tree(0, game.Feet.Z + 7);
        if (how == "touch")
        {
            game.Wood.Places[tree] = new(0, Ground, game.Feet.Z + 7);
            game.Touches = (tree, 20);
        }
        else game.Trees.Knows(new(-300, Ground - 200, -300), new(300, Ground + 200, 300), game.Wood.Stand);
        if (how == "fire") game.Burns(new(0, Ground + 5, game.Feet.Z - 10), Vector3.UnitZ, null, 1);
        game.Run(3);
        var asked = Assert.Single(game.Wood.Asked);
        Assert.Equal(tree, asked.Tree);
        Assert.True(asked.At - born >= OwnNumbers.TreeKnown - 1e-6 && asked.At - born >= (OwnNumbers.TreeKnownSteps - 0.5) * every, $"{asked.At - born:0.00} s, {(asked.At - born) / every:0} steps");
        Assert.InRange(asked.At - born, 0, Math.Max(OwnNumbers.TreeFallsLast, OwnNumbers.TreeKnownSteps * every) + 3 * every);
        Assert.Equal([tree], game.Wood.Down);
    }

    /// <summary>A new look at the same land makes no tree young again; but another tree elsewhere that got the number of one that is gone is one.</summary>
    [Fact]
    public void ANewLookKeepsWhatIsKnownForLongAndANumberThatCameBackIsANewTree()
    {
        double Falls(bool elsewhere)
        {
            var game = new Flight { Goes = default };
            WorldPosition min = new(-300, Ground - 200, -300), max = new(300, Ground + 200, 300);
            var tree = game.Wood.Tree(elsewhere ? 60 : 0, 14);
            game.Trees.Knows(min, max, game.Wood.Stand);
            game.Run(2);
            game.Wood.Stand.Clear();
            Assert.Equal(tree, game.Wood.Tree(0, 14));
            game.Trees.Knows(min, max, game.Wood.Stand);
            var since = game.Wood.Now;
            game.Goes = new(0, 0, 35);
            game.Run(0.2);
            game.Goes = new(0, 0, 3);
            game.Run(1);
            Assert.Equal([tree], game.Wood.Down);
            return game.Wood.Fallen[0].At - since;
        }
        Assert.InRange(Falls(elsewhere: false), 0, 0.2);
        Assert.InRange(Falls(elsewhere: true), OwnNumbers.TreeKnown - 1e-6, OwnNumbers.TreeKnown + 0.1);
    }

    [Theory]
    // What she breaks is the rider's wood; what she burns leaves none, but is still their blow, so that the game asks for their rights.
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    // A wild one's is its own, and nobody has anything from it.
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void WhoseBlowItIsAndWhetherItLeavesItsWood(bool ridden, bool burnt, bool wood)
    {
        var blow = LiveOwnTrees.Blow(Dragon, ridden ? Ann : EntityId.None, burnt);
        Assert.Equal((ridden ? Ann : Dragon, wood ? HarvestDrops.Normal : HarvestDrops.None), (blow.By, blow.Drops));
    }

    // ------------------------------------------------------------------------------------------------------------- her fire

    [Fact]
    public void WhatStandsInTheJetCatchesFireAndFallsOneAfterTheOther()
    {
        var game = new Flight();
        var inIt = Enumerable.Range(0, 6).Select(i => game.Wood.Tree(0.5, 20 + i * 5)).ToArray();
        game.Wood.Tree(12, 30);
        game.Wood.Tree(0, 70);
        // It comes down 50 m ahead, from 8 m up.
        game.Burns(new(0, Ground + 8, 0), new(0, -8, 50), 50.6f, 1.2);
        game.Run(2);
        Assert.Equal(inIt.ToHashSet(), game.Wood.Down.ToHashSet());
        Assert.Equal(inIt.Length, game.Wood.Fallen.Count);
        Assert.Equal(inIt.ToHashSet(), game.Wood.Burnt);
        Assert.All(game.Wood.Fallen, f => Assert.True(f.At > OwnNumbers.TreeFallsFirst, $"{f}"));
        // Not all in one step.
        Assert.True(game.Wood.Fallen.Select(f => f.At).Distinct().Count() >= 4);
        game.Trees.Ends(Dragon);
        Assert.Equal(new OwnFelled(0, 6, 0, 0, 0), Assert.Single(game.Wood.Told));
    }

    [Fact]
    public void TheFireDoesntReachATreeBeforeItIsThere()
    {
        var game = new Flight();
        var far = game.Wood.Tree(0, 0.7 * OwnNumbers.JetSpeed);
        game.Burns(new(0, Ground + 5, 0), Vector3.UnitZ, null, 0.5, (float)OwnNumbers.ReachMost);
        game.Run(3);
        Assert.Empty(game.Wood.Fallen);
        game.Burns(new(0, Ground + 5, 0), Vector3.UnitZ, null, 1.2, (float)OwnNumbers.ReachMost).Run(2);
        Assert.Equal([far], game.Wood.Down);
    }

    /// <summary>One she held back for long goes farther, and each no farther than it goes.</summary>
    [Theory]
    [InlineData(OwnNumbers.ReachLeast)]
    [InlineData(OwnNumbers.ReachMost)]
    public void EachFireGoesAsFarAsItsOwn(double reach)
    {
        var game = new Flight();
        var (inIt, past) = (game.Wood.Tree(0, reach - 6), game.Wood.Tree(0, reach + 12));
        game.Burns(new(0, Ground + 5, 0), Vector3.UnitZ, null, 3, (float)reach).Run(2);
        Assert.Equal([inIt], game.Wood.Down);
        Assert.Contains(game.Wood.Stand, s => s.One == past);
    }

    /// <summary>Twelve seconds of fire at its longest, over a dense wood from one side to the other: no step has more than its share, all that caught fire falls in the end, and somebody who flies on through it
    /// still has room for what stands in her way.</summary>
    [Fact]
    public void ALongSweepOverADenseWoodCostsNoStepMoreThanItsShare()
    {
        var game = new Flight();
        for (var x = -200; x <= 200; x += 8)
            for (var z = 20; z <= 220; z += 8) game.Wood.Tree(x, z);
        var turn = 0.0;
        (game.Goes, game.Over, game.Feet) = (default, 60, new(0, Ground + 25, 0));
        game.Run(12, () => game.Breath = new(true, new(0, Ground + 6, 0), Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(Math.Sin(turn += Step * 0.5) * 0.7))), null, (float)OwnNumbers.ReachMost));
        var during = game.Wood.Fallen.Count;
        Assert.InRange(during, 100, 12 * OwnNumbers.TreesASecond + OwnNumbers.TreesAtOnce);
        game.Breath = null;
        game.Run(OwnNumbers.TreeLate);
        Assert.True(game.Wood.Fallen.Count > during + 20, $"{during}, {game.Wood.Fallen.Count}");
        Assert.InRange(game.Wood.Fallen.GroupBy(f => f.At).Max(g => g.Count()), 1, OwnNumbers.TreesAStep);
        game.Trees.Ends(Dragon);
        Assert.Equal((0, 0), Assert.Single(game.Wood.Told) is var told ? (told.Late, told.ByFire - game.Wood.Fallen.Count) : default);
    }

    [Fact]
    public void WhatBurnsLeavesATurnForWhatStandsInHerWay()
    {
        var game = new Flight();
        for (var x = 40; x <= 200; x += 4)
            for (var z = -20; z <= 20; z += 4) game.Wood.Tree(x, z);
        var ahead = Enumerable.Range(1, 6).Select(i => game.Wood.Tree(0, i * 30)).ToArray();
        game.Run(6, () => game.Breath = game.Wood.Now < 3 ? new(true, new(0, Ground + 6, 0), Vector3.UnitX, null, (float)OwnNumbers.ReachMost) : null);
        Assert.All(ahead, one => Assert.Contains(one, game.Wood.Down));
        // Each before she is there.
        Assert.All(ahead.Select((one, i) => (Fell: game.Wood.Fallen.First(f => f.Tree == one).At, There: ((i + 1) * 30 - 0.25 - DragonNumbers.MadeAt * 8.6) / 35)), t => Assert.True(t.Fell < t.There, $"{t}"));
    }

    [Fact]
    public void WhereItComesDownItBurnsAllRound()
    {
        var game = new Flight();
        var (left, right) = (game.Wood.Tree(-4, 30), game.Wood.Tree(4, 30));
        game.Wood.Tree(9, 30);
        game.Burns(new(0, Ground + 30, 20), new(0, -30, 10), 31.6f, 1.5);
        game.Run(2);
        Assert.Equal(new HashSet<EntityId> { left, right }, game.Wood.Down.ToHashSet());
    }

    // --------------------------------------------------------------------------------------------------------- what may stand

    [Theory]
    [InlineData(FireDestroys.WildAndRuins, nameof(OwnLand.Wild), true)]
    [InlineData(FireDestroys.WildAndRuins, nameof(OwnLand.Theirs), false)]
    [InlineData(FireDestroys.WildAndRuins, nameof(OwnLand.Spared), false)]
    [InlineData(FireDestroys.AlsoBases, nameof(OwnLand.Wild), true)]
    [InlineData(FireDestroys.AlsoBases, nameof(OwnLand.Theirs), true)]
    [InlineData(FireDestroys.AlsoBases, nameof(OwnLand.Spared), false)]
    [InlineData(FireDestroys.Nothing, nameof(OwnLand.Wild), false)]
    public void BasesFollowTheServersSetting(FireDestroys destroys, string land, bool falls)
    {
        var whose = Enum.Parse<OwnLand>(land);
        var game = new Flight { Destroys = destroys };
        game.Wood.Holds = _ => whose;
        game.Wood.Tree(0, 40);
        game.Run(2);
        Assert.Equal(falls ? 1 : 0, game.Wood.Fallen.Count);
        // What somebody planted only falls in a base, and there only where it may.
        Assert.All(game.Wood.Fallen, f => Assert.Equal(whose == OwnLand.Theirs, f.Planted));

        var fire = new Flight { Destroys = destroys };
        fire.Wood.Holds = _ => whose;
        fire.Wood.Tree(0, 20);
        fire.Burns(new(0, Ground + 5, 0), Vector3.UnitZ, null, 1).Run(2);
        Assert.Equal(falls ? 1 : 0, fire.Wood.Fallen.Count);
    }

    [Theory]
    [InlineData("Scatter_Loot_Grassland_Above_Tree_02_c", true)]
    [InlineData("Scatter_Loot_Wetland_Above_MangroveTree_02_e", true)]
    [InlineData("Scatter_Loot_Tall_Trees_Above_Tree_01_a", true)]
    [InlineData("Loot_Tall_Trees_Tree_01_Side_Mid_a", true)]
    [InlineData("Scatter_Loot_Desert_Above_Datepalm_01_b", true)]
    [InlineData("Scatter_Loot_Coldheights_Above_Mountainpine_cascade_01_a", true)]
    [InlineData("Scatter_Loot_Desert_Above_Cactus_01_c", true)]
    [InlineData("Scatter_Loot_Greenhillzone_tree_fallen_01_c", true)]
    [InlineData("Scatter_Loot_Wetland_Coffeetree_a_noharvest_DONOTPLACE", true)]
    [InlineData("Loot_Node_Well_Core_Object_SkillPointPlant_02_tralltrees", false)]
    [InlineData("Loot_Node_Well_Core_Object_SkillPointPlant_04_desert", false)]
    [InlineData("Scatter_Loot_Desert_Above_Datepalm_01_e_fruits_harvest_PlayerPlanted_Refill", false)]
    [InlineData("Scatter_Loot_Steppes_Above_Aloe_01_c_harvest", false)]
    [InlineData("Scatter_Loot_DeepForest_Hazelnut_bush_b_noharvest", false)]
    [InlineData("Prop_Fogger_Lightplant_01_Wall_B", false)]
    [InlineData("Prop_Furniture_Tree_Stand", false)]
    [InlineData("Scatter_Loot_Grassland_Rock_01", false)]
    [InlineData("Scatter_Loot_Greenhillzone_tree_01_fallen_branch_01_c", false)]
    public void WhatCountsAsATree(string name, bool tree) => Assert.Equal(tree, OwnTrees.IsTree(name));

    [Fact]
    public void RocksAndRootsInHerWayAreNeverStruck()
    {
        var game = new Flight();
        game.Wood.Tree(0, 40, name: "Scatter_Loot_Grassland_Rock_01");
        game.Wood.Tree(0, 50, name: "Loot_Node_Well_Core_Object_SkillPointPlant_02_tralltrees");
        game.Run(3);
        Assert.Empty(game.Wood.Fallen);
    }

    [Fact]
    public void WithNobodyOnHerNothingFalls()
    {
        var game = new Flight(ridden: false);
        game.Wood.Tree(0, 40);
        game.Run(3);
        Assert.Empty(game.Wood.Fallen);
        Assert.Equal(0, game.Wood.Looks);

        var off = new Flight();
        off.Wood.Tree(0, 60);
        off.Run(0.5);
        off.Trees.Ended(Ann);
        off.Run(3);
        Assert.Empty(off.Wood.Fallen);
        // Somebody else's getting off changes nothing for her.
        var other = new Flight();
        other.Wood.Tree(0, 60);
        other.Run(0.5);
        other.Trees.Ended(Bob);
        Assert.Single(other.Run(3).Wood.Fallen);
    }

    // ---------------------------------------------------------------------------------------------------------- what it costs

    [Theory]
    [InlineData(FireDestroys.Nothing, "Wild", false)]
    [InlineData(FireDestroys.WildAndRuins, "Wild", true)]
    [InlineData(FireDestroys.AlsoBases, "Wild", true)]
    [InlineData(FireDestroys.WildAndRuins, "Theirs", false)]
    [InlineData(FireDestroys.AlsoBases, "Theirs", true)]
    [InlineData(FireDestroys.AlsoBases, "Spared", false)]
    public void AWildOneFellsInItsOwnNameAndInABaseOnlyWhereTheServerSaysSo(FireDestroys destroys, string land, bool falls)
    {
        var game = new Flight(ridden: false) { Destroys = destroys };
        game.Trees.Comes(Dragon);
        var whose = Enum.Parse<OwnLand>(land);
        game.Wood.Holds = _ => whose;
        var inTheWay = game.Wood.Tree(0.5, 60);
        var (near, far) = (game.Wood.Tree(0, 200 + DragonNumbers.JetReaches - 6), game.Wood.Tree(0, 200 + DragonNumbers.JetReaches + 12));
        game.Run(3);
        Assert.Equal(falls ? [(EntityId.None, inTheWay, whose == OwnLand.Theirs)] : [], game.Wood.Fallen.Select(f => (f.Rider, f.Tree, f.Planted)));
        // Its fire too, and only as far as a wild one's goes, which is less than a tamed one's.
        game.Wood.Fallen.Clear();
        WorldPosition mouth = new(0, Ground + 4, 200);
        game.Burns(mouth, Vector3.UnitZ, null, 2).Run(2);
        Assert.Equal(falls ? [near] : [], game.Wood.Down);
        Assert.Contains(game.Wood.Stand, one => one.One == far);
        game.Trees.Ends(Dragon);
        Assert.Equal(destroys == FireDestroys.Nothing ? 0 : 1, game.Wood.Told.Count);
    }

    [Fact]
    public void ThroughADenseWoodSoManyFallAndNoMore()
    {
        var game = new Flight();
        for (var x = -20; x <= 20; x += 2)
            for (var z = 20; z <= 160; z += 2) game.Wood.Tree(x, z);
        game.Run(4);
        var most = game.Wood.Fallen.GroupBy(f => f.At).Max(g => g.Count());
        Assert.InRange(most, 1, OwnNumbers.TreesAStep);
        Assert.InRange(game.Wood.Fallen.Count, 40, 4 * OwnNumbers.TreesASecond + OwnNumbers.TreesAtOnce);
        // Nobody is asked about one twice.
        Assert.Equal(game.Wood.Fallen.Count, game.Wood.Down.Distinct().Count());
    }

    [Fact]
    public void OneThatIsNoTreeAfterAllIsntAskedForInEveryStep()
    {
        var game = new Flight { Goes = new(0, 0, 4) };
        game.Wood.NoTrees.Add(game.Wood.Tree(0, 8));
        game.Run(2);
        game.Trees.Ends(Dragon);
        Assert.Equal(new OwnFelled(0, 0, 0, 1, 0), Assert.Single(game.Wood.Told));
    }

    /// <summary>A look goes over the whole world: one while she flies on over known land, another when that ends, and none for what somebody else has looked at.</summary>
    [Fact]
    public void ItLooksOnlyWhereItHasTo()
    {
        var game = new Flight().Run(4);
        Assert.InRange(game.Wood.Looks, 1, 2);
        Assert.InRange(game.Run(26).Wood.Looks, 3, 10);

        var told = new Flight();
        var tree = told.Wood.Tree(0, 60);
        told.Trees.Knows(new(-440, 0, -300), new(440, 500, 580), told.Wood.Stand);
        told.Run(3);
        Assert.Equal((0, tree), (told.Wood.Looks, Assert.Single(told.Wood.Down)));

        // High up without fire nobody asks at all, and up there it is the land that says how high she is.
        var up = (float)OwnNumbers.ReachMost + 40;
        Assert.Equal(0, new Flight { Over = up }.Run(5).Wood.Looks);
        var unsaid = new Flight { Over = null, Feet = new(0, Ground + up, 0) };
        unsaid.Wood.Land = Ground;
        Assert.Equal(0, unsaid.Run(5).Wood.Looks);
    }

    [Fact]
    public void ATreeAtHerHeadIsSparedEvenIfTheBaseCameAfterTheBlow()
    {
        var wood = new Wood { Takes = 1 };
        OwnTrees trees = new(wood);
        trees.Comes(Dragon);
        wood.Tree(2, 0);
        trees.Looks(new(-45, Ground - 25, -45), new(45, Ground + 25, 45));
        void Run()
        {
            for (var i = 0; i < 2 / Step; i++)
            {
                wood.Now += Step;
                trees.Step(Step, FireDestroys.AlsoBases);
            }
        }
        Run();
        trees.Breaks(Dragon, new(0, Ground, 0), 3, 0, false, wildOnly: true);
        wood.Holds = static _ => OwnLand.Theirs;
        Run();
        Assert.Empty(wood.Down);
    }

    [Fact]
    public void AWildOnesBlowBringsDownWhatItReachesAndNothingElse()
    {
        var wood = new Wood { Takes = 1 };
        OwnTrees trees = new(wood);
        trees.Comes(Dragon);
        var near = wood.Tree(2, 0);
        var far = wood.Tree(9, 0);
        var later = wood.Tree(0, 20);
        trees.Looks(new(-45, Ground - 25, -45), new(45, Ground + 25, 45));
        void Run(double seconds)
        {
            for (var i = 0; i < (int)Math.Round(seconds / Step); i++)
            {
                wood.Now += Step;
                trees.Step(Step, FireDestroys.WildAndRuins);
            }
        }

        Run(2);
        Assert.Empty(wood.Down);
        trees.Breaks(Dragon, new(0, Ground, 0), 3, 0.1, false);
        Run(1);
        Assert.Equal(near, Assert.Single(wood.Down));
        Assert.Empty(wood.Burnt);
        // Away from where the blow came.
        Assert.True(Assert.Single(wood.Seen).Way.X > 0.9f);

        trees.Breaks(Dragon, new(0, Ground, 21), 3, 0.1, true);
        Run(1);
        Assert.Equal([near, later], wood.Down);
        Assert.Equal(later, Assert.Single(wood.Burnt));
        Assert.Equal(Vector3.Zero, wood.Seen[1].Way);
        Assert.DoesNotContain(far, wood.Down);
    }

    [Theory]
    [InlineData("Scatter_Grassland_Rock_03", true)]
    [InlineData("Rocks_Forest_Big_01", true)]
    [InlineData("Boulder_Steppe", true)]
    [InlineData("MiningNode_Stone_02", true)]
    [InlineData("MiningNode_CopperOre", false)]
    [InlineData("Rock_IronVein_01", false)]
    [InlineData("Ore_Stone_Tin", false)]
    [InlineData("Resource_Salt_Rock", false)]
    [InlineData("Prop_Rock_Decoration", false)]
    [InlineData("Prop_Destructible_Resource_Stone_Grassland_01", true)]
    [InlineData("Prop_Destructible_Resource_Stone_Deepforest_01_f", true)]
    [InlineData("LootPickup_Material_Stone_grassland", true)]
    [InlineData("Well_Core", false)]
    [InlineData("Grassland_Tree_02", false)]
    public void ARockThatStandsAboutIsNoVeinOfAnything(string name, bool rock) => Assert.Equal(rock, OwnTrees.IsRock(name));

    [Fact]
    public void HowFarALineIsFromABox()
    {
        Vector3 min = new(-1, 0, 3), max = new(1, 2, 5);
        Assert.Equal(0, OwnTrees.Apart(new(0, 1, 0), new(0, 1, 10), min, max).Off, 2);
        // Over it, beside it, and before it in the end.
        Assert.Equal(3, OwnTrees.Apart(new(0, 5, 0), new(0, 5, 10), min, max).Off, 2);
        Assert.Equal(3, OwnTrees.Apart(new(4, 1, 0), new(4, 1, 10), min, max).Off, 2);
        Assert.Equal((1, 1), OwnTrees.Apart(new(0, 1, 0), new(0, 1, 2), min, max) is var end ? (MathF.Round(end.Off, 2), MathF.Round(end.On, 2)) : default);
        // At a slant: as near as the nearest of two thousand places on it.
        var slant = OwnTrees.Apart(new(-8, 1, -6), new(12, 1, 8), new(-6, 0, 6), new(-4, 2, 8));
        var by = Enumerable.Range(0, 2001).Min(i => { var at = Vector3.Lerp(new(-8, 1, -6), new(12, 1, 8), i / 2000f); return Vector3.Distance(at, Vector3.Clamp(at, new(-6, 0, 6), new(-4, 2, 8))); });
        Assert.Equal(by, slant.Off, 2);
        // And from one place alone.
        Assert.Equal(2, OwnTrees.Apart(new(0, 4, 4), new(0, 4, 4), min, max).Off, 2);
    }
}
