// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A trap from the action bar: where it can stand, what is said when it can't, when the server is asked, and what is drawn.</summary>
public sealed class TrapPlacingTests
{
    private static readonly EntityId Ada = new(1);
    private static readonly WorldPosition Feet = new(2000, 100, -500);
    private static readonly TrapPose Pose = new(new(2000, 101, -487), 180);

    private sealed class Land : ITrapDeskHost
    {
        internal Func<double, double, double?> High { get; init; } = (_, _) => 100;
        internal Func<WorldPosition, WorldPosition, bool?> Sees { get; init; } = (_, _) => true;
        internal bool Base { get; init; }
        internal List<HuntSolid> Stand { get; init; } = [];
        internal bool Has { get; set; } = true;
        internal TrapVerdict? No { get; set; }
        internal WorldPosition? Ada { get; set; } = Feet;
        internal int Looks { get; private set; }
        internal List<(TrapAsk Ask, TrapVerdict Verdict)> Said { get; } = [];
        internal List<(TrapAsk Ask, HuntTrap Trap)> Laid { get; } = [];

        public double? Ground(WorldPosition place) => High(place.X, place.Z);
        public bool? Clear(WorldPosition from, WorldPosition to) => Sees(from, to);
        public WorldPosition? Struck(WorldPosition from, WorldPosition to) => new WorldPosition((from.X + to.X) / 2, (from.Y + to.Y) / 2, (from.Z + to.Z) / 2);
        internal Func<WorldPosition, bool?> Kills { get; init; } = _ => false;
        public bool? Deadly(WorldPosition feet) => Kills(feet);
        public bool NearBase(WorldPosition place) => Base;
        public IHuntLook Around(WorldPosition min, WorldPosition max)
        {
            Looks++;
            return new Look(Stand.ToArray());
        }

        private sealed class Look(HuntSolid[] found) : IHuntLook
        {
            private int _bites;
            public IReadOnlyList<HuntSolid>? Next() => ++_bites < 3 ? null : found;
        }

        public void Blocks(in HuntSolid by) { }
        public WorldPosition? FeetOf(EntityId player) => Ada;
        public bool Holds(EntityId player) => Has;
        public TrapVerdict? Refuses(EntityId player, WorldPosition bait) => No;
        public void Answers(EntityId player, TrapAsk ask, TrapVerdict verdict) => Said.Add((ask, verdict));
        public void Lays(EntityId player, TrapAsk ask, HuntTrap trap) => Laid.Add((ask, trap));
    }

    private static TrapVerdict Judge(Land land, TrapPose? pose = null)
    {
        var at = pose ?? Pose;
        TrapJudge judge = new(land, land.Stand, at.Bait, at.Ahead);
        for (var i = 0; i < 50; i++)
            if (judge.Step() is { } verdict) return verdict;
        throw new InvalidOperationException("it never ends");
    }

    private static HuntSolid Box(string name, double x, double z, double wide, double high) => new(name, new(x - wide / 2, 99.7, z - wide / 2), new(x + wide / 2, 100 + high, z + wide / 2));

    /// <summary>Whoever holds it sees the net behind the bait, square to their view, and it stands exactly there: nothing moves it aside.</summary>
    [Fact]
    public void ItStandsExactlyWhereItsGhostDoes()
    {
        var pose = new TrapHand(static _ => { }).Aim(Feet, new(0, -0.3f, 1), new(2000, 101, -487));
        Assert.True(pose.IsNear(Pose, 0.01, 0.1), $"{pose}");
        var verdict = Judge(new(), pose);
        Assert.Equal(TrapNo.None, verdict.No);
        Assert.Equal(new WorldPosition(2000, 100, -487), verdict.Trap!.Bait);
        Assert.All(verdict.Trap.Posts, p => Assert.Equal(-487 + HuntNumbers.PostsBehind, p.Z, 2));
        Assert.Equal(HuntNumbers.PostsApart, Math.Abs(verdict.Trap.Posts[0].X - verdict.Trap.Posts[1].X), 2);
        // What the world keeps of it is the same trap again, whichever post has the knot.
        foreach (var trap in new[] { verdict.Trap, verdict.Trap with { Posts = [verdict.Trap.Posts[1], verdict.Trap.Posts[0]] } })
        {
            var again = TrapRecord.Of("ada", trap, 60).Trap();
            for (var i = 0; i < 2; i++) Assert.True(again.Posts[i].DistanceTo(trap.Posts[i]) < 0.01, $"{again.Posts[i]} {trap.Posts[i]}");
            Assert.True(again.Bait.DistanceTo(trap.Bait) + again.Net.DistanceTo(trap.Net) + (again.Ahead - trap.Ahead).Length() < 0.01);
        }
    }

    [Fact]
    public void ItSaysWhatIsWrongAndWhere()
    {
        Assert.Equal(TrapNo.AtBase, Judge(new() { Base = true }).No);
        Assert.Equal(TrapNo.NotReady, Judge(new() { High = (_, _) => null }).No);
        Assert.Equal(TrapNo.NoSky, Judge(new() { Sees = (a, b) => a.X != b.X || a.Z != b.Z }).No);
        // Under the posts and behind her it goes down; the worst place of them all is named.
        var uneven = Judge(new() { High = (x, z) => z > -474 ? 100 - (x - 1980) * 0.25 : 100 });
        Assert.Equal((TrapNo.Uneven, true), (uneven.No, uneven.Much < -HuntNumbers.Uneven));
        Assert.InRange(uneven.Where!.Value.X, 2000 + HuntNumbers.PostsApart / 2 - 0.5, 2000 + HuntNumbers.PostsApart / 2 + 2.5);
        var hill = Judge(new() { Sees = (a, b) => a.X == b.X && a.Z == b.Z });
        Assert.Equal(TrapNo.Land, hill.No);
        Assert.NotNull(hill.Where);
        var deadly = Judge(new() { Kills = at => at.Z > -480 });
        Assert.Equal((TrapNo.Shroud, true), (deadly.No, deadly.Where!.Value.Z > -480));
        // In the middle of it that is what counts, and not the tree there.
        Assert.Equal(TrapNo.Shroud, Judge(new() { Kills = _ => true, Stand = { Box("Rock_Big", 2000.5, -486, 2, 3) } }).No);

        var blocked = Judge(new() { Stand = { Box("Scatter_Loot_DeepForest_Above_Tree_01_d", 2002, -478, 1, 20), Box("far away", 2060, -487, 2, 20), Box("Rock_Big", 2000.5, -486, 2, 3), Box("a pebble", 2001, -480, 1, 0.6) } });
        Assert.Equal(TrapNo.InTheWay, blocked.No);
        Assert.Equal(["Rock_Big", "Scatter_Loot_DeepForest_Above_Tree_01_d"], blocked.Things!.Select(t => t.Name));
    }

    [Theory]
    [InlineData("Scatter_Loot_DeepForest_Above_Tree_01_c", "Tree")]
    [InlineData("Scatter_Loot_Grassland_Above_Tree_Stump_01_c", "Tree")]
    [InlineData("Scatter_Loot_Wetland_Above_Coconutpalm_01_d_bent1", "Tree")]
    [InlineData("Scatter_Loot_DeepWoods_Wormfern_a", "Bush")]
    [InlineData("Scatter_Loot_Grassland_Above_Bush_04_g", "Bush")]
    [InlineData("Scatter_Rock_Steppe_02", "Rock")]
    [InlineData("Prop_Castle_Barrel_01", "Something")]
    public void AThingInTheWayHasAName(string template, string kind) => Assert.Equal(kind, TrapThings.Of(template).ToString());

    private static TrapDesk Runs(TrapDesk desk, int steps)
    {
        for (var i = 0; i < steps; i++) desk.Tick(1 / 30.0);
        return desk;
    }

    [Fact]
    public void TheServerAnswersTheLastQuestionAndLaysOnlyWhatFits()
    {
        Land land = new();
        TrapDesk desk = new(land);
        desk.Hear(Ada, new(1, Pose, false));
        Runs(desk, 1);
        for (uint i = 2; i < 9; i++) desk.Hear(Ada, new(i, Pose, false));
        Runs(desk, 40);
        // The one that was begun and the newest of the others. What stands around was looked up once.
        Assert.Equal([1u, 8u], land.Said.Select(s => s.Ask.Number));
        Assert.All(land.Said, s => Assert.Equal(TrapNo.None, s.Verdict.No));
        Assert.Equal((1, 0), (land.Looks, land.Laid.Count));

        // The key counts, though their view has moved on before the server got to it.
        desk.Hear(Ada, new(9, Pose, true));
        desk.Hear(Ada, new(10, Pose with { Yaw = 90 }, false));
        Runs(desk, 40);
        Assert.Equal(9u, Assert.Single(land.Laid).Ask.Number);

        land.Stand.Add(Box("a tree", 2000, -480, 1, 15));
        Runs(desk, (int)(TrapNumbers.LooksAgain * 30) + 40);
        desk.Hear(Ada, new(11, Pose, true));
        Runs(desk, 40);
        desk.Hear(Ada, new(12, Pose, true));
        Runs(desk, 40);
        // First by the look it had, and with the new one it is seen that a tree stands there now.
        Assert.Equal((TrapNo.InTheWay, 12u), (land.Said[^1].Verdict.No, land.Said[^1].Ask.Number));
    }

    [Fact]
    public void WhoHoldsNoneOrIsFarAwayLaysNone()
    {
        Land land = new() { Has = false };
        TrapDesk desk = new(land);
        desk.Hear(Ada, new(1, Pose, true));
        Runs(desk, 40);
        Assert.Empty(land.Said);
        land.Has = true;
        desk.Hear(Ada, new(2, Pose with { Bait = Pose.Bait with { X = 2100 } }, true));
        Runs(desk, 40);
        Assert.Equal(TrapNo.TooFar, land.Said[^1].Verdict.No);
        land.No = new(TrapNo.NearTrap, Much: 12);
        desk.Hear(Ada, new(3, Pose, true));
        desk.Hear(Ada, new(4, new(new(double.NaN, 0, 0), 0), true));
        Runs(desk, 40);
        Assert.Equal((TrapNo.NearTrap, 3u), (land.Said[^1].Verdict.No, land.Said[^1].Ask.Number));
        Assert.Empty(land.Laid);
    }

    // ------------------------------------------------------------------------------------------------------------ the hand

    [Fact]
    public void TheClientAsksWhenSomethingMovedAndTurnsWithTheBlockKey()
    {
        List<TrapAsk> asked = [];
        TrapHand hand = new(asked.Add);
        var now = 1000L;
        void Steps(int n, bool sets = false, bool turns = false, double aside = 0)
        {
            for (var i = 0; i < n; i++) hand.Step(hand.Aim(Feet, Vector3.UnitZ, new(2000 + aside, 100, -487)), sets, turns, now += 16);
        }

        // The click that took it into the hand lays nothing.
        Steps(3, sets: true);
        Assert.False(Assert.Single(asked).Sets);
        Steps(30);
        Assert.Single(asked);
        Assert.Null(hand.Shown!.Says);
        hand.Receive(new() { Number = 1, Pose = asked[0].Pose }, now);
        Steps(1);
        Assert.Equal(TrapNo.None, hand.Shown!.Says!.No);

        Steps(1, turns: true);
        Steps(20);
        Assert.Equal(2, asked.Count);
        Assert.Equal(TrapNumbers.TurnsBy, Math.Abs(MathF.IEEERemainder(asked[1].Pose.Yaw - asked[0].Pose.Yaw, 360)), 0.01f);
        // Turned so far, the old answer says nothing any more.
        Assert.Null(hand.Shown!.Says);
        Steps(20, sets: true);
        Assert.True(Assert.Single(asked, a => a.Sets).Number == asked.Count);

        // Put away: nothing is shown, an answer that comes late is nobody's, and the next one isn't turned.
        hand.Step(null, false, false, now);
        hand.Receive(new() { Number = 3 }, now);
        Assert.Equal((null, null), (hand.Shown, hand.Said));
        Steps(1);
        Assert.True(asked[^1].Pose.IsNear(asked[0].Pose, 0.01, 0.01));
    }

    [Fact]
    public void WhereThePlayerStandsComesFromTheirCamera()
    {
        // 6 m behind the head and looking down at it by 30 degrees, turned to the east.
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 6);
        var ahead = Vector3.Transform(Vector3.UnitZ, turn);
        WorldPosition head = new(2000, 101.6, -500);
        RenderCamera camera = new(new(head.X - ahead.X * 6, head.Y - ahead.Y * 6, head.Z - ahead.Z * 6), turn, 1, distance: 6);

        Assert.True(TrapHand.Stands(camera) is { } here && here.Feet.DistanceTo(Feet) < 0.01 && Vector3.Distance(here.Looks, Vector3.UnitX) < 0.001f);
        Assert.Null(TrapHand.Stands(default));
        Assert.Null(TrapHand.Stands(new(head, Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2), 1)));
    }

    [Fact]
    public void ItIsLaidNeitherAtTheirFeetNorOutOfSight()
    {
        TrapHand hand = new(static _ => { });
        Assert.Equal(TrapNumbers.Nearest, hand.Aim(Feet, Vector3.UnitZ, Feet).Bait.Z - Feet.Z, 3);
        Assert.Equal(TrapNumbers.Farthest, hand.Aim(Feet, Vector3.UnitZ, new(2000, 100, -400)).Bait.Z - Feet.Z, 3);
        Assert.Equal(TrapNumbers.Usual, hand.Aim(Feet, Vector3.UnitZ, null).Bait.Z - Feet.Z, 3);
        // The top of a tree is no place for a bait.
        Assert.Equal(100, hand.Aim(Feet, Vector3.UnitZ, new(2000, 115, -480)).Bait.Y);
    }

    [Fact]
    public void WhatTheServerSaysComesOverTheWire()
    {
        var verdict = Judge(new() { High = (x, z) => 100 + (x > 2005 && z > -474 ? 1.5 : 0) });
        var says = TrapSays.Of(new(7, Pose, true), verdict, laid: true) with { Where = new(1, 2, 3), Much = -4.5f, Marks = [new(TrapThing.Rock, new(4, 5, 6), new(1, 2, 3))] };
        Assert.Equal((0f, 1.5f), says.FirstUp > 1 ? (says.OtherUp, says.FirstUp) : (says.FirstUp, says.OtherUp));
        NetWriter w = new();
        says.Encode(w);
        NetReader r = new(w.WrittenSpan);
        var back = TrapSays.Decode(ref r);
        Assert.Equal(says with { Marks = [] }, back with { Marks = [] });
        Assert.Equal(says.Marks, back.Marks);
        w = new();
        new TrapAsk(7, Pose, true).Encode(w);
        r = new(w.WrittenSpan);
        Assert.Equal(new TrapAsk(7, Pose, true), TrapAsk.Decode(ref r));
    }

    // ------------------------------------------------------------------------------------------------------------ the words

    private static string Says(TrapSays? says, string language = Texts.En) => TrapWords.Of(says, Feet, Vector3.UnitZ, (key, args) => Texts.Get(language, key, args));

    [Fact]
    public void TheReasonIsSaidInWords()
    {
        Assert.Equal("The trap can stand here.", Says(new()));
        Assert.Equal("Looking at the ground there…", Says(null));
        TrapMark tree = new(TrapThing.Tree, new(1988, 108, -497), Vector3.One);
        Assert.Equal("A tree is in the way, 12 m to your left.", Says(new() { No = TrapNo.InTheWay, Marks = [tree] }));
        Assert.Equal("A tree is in the way, 12 m to your left. And 2 more.", Says(new() { No = TrapNo.InTheWay, Marks = [tree, tree, tree] }));
        Assert.Equal("Too uneven: the ground is 3 m lower 30 m ahead of you.", Says(new() { No = TrapNo.Uneven, Where = new(2003, 97, -470), Much = -3.2f }));
        Assert.Equal("Zu uneben: Der Boden liegt 30 m vor dir 3 m höher.", Says(new() { No = TrapNo.Uneven, Where = new(2003, 97, -470), Much = 3.2f }, Texts.De));
        Assert.Equal("Your trap still stands, 200 m south-west of here. Take that one down first.", Says(new() { No = TrapNo.YoursStands, Where = new(2000 - 141.4, 100, -500 - 141.4) }));
        Assert.Equal("The Shroud is deadly 30 m ahead of you. Set the trap up farther away from there.", Says(new() { No = TrapNo.Shroud, Where = new(2003, 97, -470) }));
        Assert.Equal("30 m vor dir ist das Miasma tödlich. Stell die Falle weiter weg davon auf.", Says(new() { No = TrapNo.Shroud, Where = new(2003, 97, -470) }, Texts.De));
        Assert.Equal("Another trap stands 25 m from here. Stay 60 m away from it.", Says(new() { No = TrapNo.NearTrap, Much = 25.3f }));
        // Each of them has words, in each language, and none has a hole in it.
        foreach (var no in Enum.GetValues<TrapNo>())
            foreach (var language in (string[])["en", "de", "fr"])
                foreach (var says in new TrapSays[] { new() { No = no }, new() { No = no, Where = new(2010, 100, -520), Much = 3, Marks = [tree, tree] } })
                    Assert.Matches("^[^{}]{8,}$", Says(says, language));
        foreach (var thing in Enum.GetValues<TrapThing>()) Assert.Contains(TrapWords.Names[thing], Texts.EnglishLines.Keys);
        Assert.InRange(new[] { Texts.En, Texts.Fr, Texts.De }.Max(l => System.Text.Encoding.UTF8.GetByteCount(Texts.Get(l, "trap/take-down"))), 1, 63);
    }

    // ------------------------------------------------------------------------------------------------------------ the ghost

    /// <summary>What one sees is where it will stand: posts of the height and distance the trap has, on the ground the server found, and a red box round what is in the way.</summary>
    [Fact]
    public void TheGhostIsAsLargeAsTheTrap()
    {
        TrapSays says = new() { FirstUp = 1, OtherUp = -2 };
        var faces = TrapGhost.Draw(Pose, Pose.Bait, says, TrapGhost.Good);
        Assert.InRange(faces.Count, 100, 400);
        var points = faces.SelectMany(f => new[] { f.Corner, f.Corner + f.EdgeU, f.Corner + f.EdgeV, f.Corner + f.EdgeU + f.EdgeV }).ToArray();
        Assert.All(points, p => Assert.True(float.IsFinite(p.LengthSquared())));
        Assert.InRange(points.Max(p => p.Y), HuntNumbers.PostsHigh + 0.9f, HuntNumbers.PostsHigh + 1.5f);
        Assert.InRange(points.Min(p => p.Y), -2.3f, -1.9f);
        Assert.InRange(points.Max(p => p.Z), HuntNumbers.PostsBehind, HuntNumbers.PostsBehind + 5);
        Assert.DoesNotContain(faces, f => f.Color == TrapGhost.Mark);
        // There is a core on each side of it, as high as it will hang there.
        foreach (var sign in new[] { 1, -1 })
            Assert.Contains(TrapGhost.Draw(Pose, Pose.Bait, new(), TrapGhost.Good), f => f.Color.A > TrapGhost.Good.A && MathF.Abs(f.Corner.X * sign - HuntNumbers.PostsApart / 2 - TrapParts.KnotBeyond) < 0.5f && MathF.Abs(f.Corner.Y - TrapParts.KnotHigh) < 0.5f);

        var marked = TrapGhost.Draw(Pose, Pose.Bait, new() { No = TrapNo.InTheWay, Marks = [new(TrapThing.Tree, new(2000, 110, -480), new(1, 10, 1))] }, TrapGhost.Bad);
        Assert.Equal(6, marked.Count(f => f.Color == TrapGhost.Mark));
    }

    // ------------------------------------------------------------------------------------------------------------- the files

    private static JsonElement File(params string[] path) => JsonDocument.Parse(System.IO.File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path])),
        new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }).RootElement;

    [Fact]
    public void TheItemHasEverythingAPlayerSees()
    {
        var ability = File("blocks", "dragon-trap.json").GetProperty("abilities").GetProperty(TrapItem.Block);
        Assert.Equal("kiln-warhorse:dragon-trap", TrapItem.Ability);
        Assert.Equal(0, ability.GetProperty("cast").GetProperty("charges").GetInt32());
        var item = ability.GetProperty("item");
        Assert.True(System.IO.File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, item.GetProperty("visual").GetProperty("icon").GetString()!)));
        foreach (var language in new[] { "en", "fr", "de" })
        {
            var texts = item.GetProperty("texts").GetProperty(language);
            Assert.False(string.IsNullOrWhiteSpace(texts.GetProperty("primaryAction").GetString()));
            foreach (var word in (string[])["name", "description"]) Assert.False(string.IsNullOrWhiteSpace((language == "en" ? item : texts).GetProperty(word).GetString()));
        }

        // Who may make it, and out of what: the bait that teaches it is in it.
        var known = Assert.Single(File("quests", "dragon-trap.json").GetProperty("knowledge").EnumerateObject());
        Assert.Equal((TrapItem.Knowledge, "player"), (known.Name, known.Value.GetProperty("scope").GetString()));
        var recipe = item.GetProperty("recipe");
        Assert.Equal("knowledge:" + TrapItem.Knowledge, recipe.GetProperty("unlock").GetString());
        Assert.Equal(1, recipe.GetProperty("needs").GetProperty(TrapItem.Bait).GetInt32());
    }

    private sealed class Learners : ITrapRecipeHost
    {
        internal bool Sees, Bait;
        internal bool? Known = false;
        internal int Taught, Said;
        internal bool Noted;
        public IEnumerable<EntityId> Players => [Ada];
        public bool SeesDragon(EntityId player) => Sees;
        public bool HasBait(EntityId player) => Bait;
        public bool? Knows(EntityId player) => Known;
        public bool HasKnown(EntityId player) => Noted;
        public void Note(EntityId player) => Noted = true;
        public void Teach(EntityId player, bool announce)
        {
            Taught++;
            if (announce) Said++;
            Known = true;
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void WhoHasSeenADragonOrHoldsTheBaitLearnsToMakeOne(bool sees, bool bait)
    {
        Learners host = new();
        TrapRecipe recipe = new(host);
        for (var i = 0; i < 300; i++) recipe.Tick(1 / 30.0);
        Assert.Equal(0, host.Taught);
        (host.Sees, host.Bait) = (sees, bait);
        for (var i = 0; i < 300; i++) recipe.Tick(1 / 30.0);
        Assert.Equal((1, 1, true), (host.Taught, host.Said, host.Noted));

        // One start without the mod, and the game has forgotten it. It is given back at once, and nobody is told of a new recipe.
        (host.Sees, host.Bait, host.Known) = (false, false, false);
        for (var i = 0; i < 300; i++) recipe.Tick(1 / 30.0);
        Assert.Equal((2, 1), (host.Taught, host.Said));
    }

    [Fact]
    public void NothingIsNotedWhileItCantBeToldWhoKnowsIt()
    {
        Learners host = new() { Known = null, Sees = true };
        TrapRecipe recipe = new(host);
        for (var i = 0; i < 300; i++) recipe.Tick(1 / 30.0);
        Assert.Equal((0, false), (host.Taught, host.Noted));
    }
}
