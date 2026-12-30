// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Animals, people, walls and hills for the pick of whose prompt somebody has.</summary>
internal sealed class FakeReach : IReachHost
{
    internal readonly Dictionary<EntityId, EntityTransform> Places = [];
    internal readonly Dictionary<EntityId, (WorldPosition At, Vector3 Looks)> People = [];
    internal readonly Dictionary<EntityId, LitPrompt> Lit = [];
    internal readonly Dictionary<EntityId, Reached?> Given = [];
    internal readonly Dictionary<EntityId, EntityId> Others = [];
    internal readonly HashSet<EntityId> Busy = [], Unlit = [], PlaceProps = [];
    internal Func<Vector2, double> Height = _ => 0;
    /// <summary>Whether a line from the one place to the other goes through something. Null: nobody can look just now.</summary>
    internal Func<WorldPosition, WorldPosition, bool?> Wall = (_, _) => false;
    internal int Looked, Told, Offers;
    internal Exception? Failure;
    public void Failed(Exception error) => Failure = error;
    internal readonly PromptReach Picks;

    public FakeReach() => Picks = new(this);

    public EntityTransform? TransformOf(EntityId entity) => Places.TryGetValue(entity, out var at) ? at : null;
    public IEnumerable<(EntityId Who, WorldPosition At, Vector3 Looks)> Players => People.Select(one => (one.Key, one.Value.At, one.Value.Looks));
    public bool MayReach(EntityId player) => !Busy.Contains(player);
    public uint OfferOn(EntityId body)
    {
        Offers++;
        return Unlit.Contains(body) ? 0 : body.Value + 1000;
    }
    public Probe Clear(WorldPosition from, WorldPosition to) => ++Looked > 0 && Wall(from, to) is { } shut ? shut ? Probe.No : Probe.Yes : Probe.Later;
    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down) =>
        Height(new((float)from.X, (float)from.Z)) is var y && y <= from.Y && y >= from.Y - down ? (Probe.Yes, @from with { Y = y }) : (Probe.No, default);
    public EntityId OtherThing(EntityId player) => Others.GetValueOrDefault(player);
    public bool YieldsTo(EntityId other, EntityId animal) => PlaceProps.Contains(other);
    public void Gives(EntityId player, Reached? what) => (Given[player], Told) = (what, Told + 1);

    internal void Steps(int count = 1)
    {
        for (var i = 0; i < count; i++) Picks.Step(Lit);
    }

    /// <summary>Whether the mod would give this player that prompt where they stand, on open ground.</summary>
    internal static bool Has(Mount mount, string key, EntityId reader, bool plays, EntityTransform animal, WorldPosition at)
    {
        EntityId body = new(500), who = reader.IsNone ? new(501) : reader;
        var one = new FakeReach { Places = { [body] = animal }, People = { [who] = (at, default) }, Lit = { [body] = new(mount, key, reader) { Plays = plays } } };
        one.Height = _ => (animal.Position.Y + at.Y) / 2;
        one.Steps();
        return one.Picks.Of(who)?.Body == body;
    }
}

/// <summary>Whose prompt somebody has: from the skin of the animal, the nearest first, and never through a wall. Before, one had to stand inside the animal to feed it.</summary>
public sealed class PromptReachTests
{
    private static readonly EntityId Ann = new(16), Ben = new(17), Body = new(200), Second = new(201);
    public static TheoryData<string> Animals => [.. Mounts.All.Select(mount => mount.Key)];
    private static Mount Of(string animal) => Mounts.All.Single(one => one.Key == animal);
    private static EntityTransform Stands(double x, double z, float yaw = 0, float size = 1) => new(new(x, 0, z), Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw), new(size));

    private readonly FakeReach _reach = new();

    private void Put(EntityId body, Mount mount, string key, EntityTransform at, EntityId reader = default) => (_reach.Places[body], _reach.Lit[body]) = (at, new(mount, key, reader));

    private EntityId Has(EntityId who, double x, double z, double y = 0, Vector3 looks = default)
    {
        _reach.People[who] = (new(x, y, z), looks);
        _reach.Steps(PromptReach.LooksEvery + 1);
        return _reach.Picks.Of(who)?.Body ?? new(uint.MaxValue);
    }

    // ------------------------------------------------------------------------------------------------- from the skin

    /// <summary>With an arm stretched out before its nose, on either side of it and beside its neck, whatever animal it is, however large and whichever way it stands.</summary>
    [Theory, MemberData(nameof(Animals))]
    public void ItIsFedFromBeforeItsNoseAndFromBesideItsNeck(string animal)
    {
        var mount = Of(animal);
        var outline = mount.Times.Outline;
        foreach (var size in (float[])[1, 0.6f, 1.25f])
            foreach (var yaw in (float[])[0, 1.1f, -2.6f])
            {
                bool Feeds(double right, double ahead)
                {
                    var it = Stands(1000, 2000, yaw, size);
                    return FakeReach.Has(mount, "prompt/feed", default, false, it, SaddleRoom.InWorld(it, new((float)right, 0, (float)ahead)));
                }

                foreach (var before in (double[])[0, 0.5, 1, 1.5])
                    foreach (var aside in (double[])[-0.4, 0, 0.4])
                        Assert.True(Feeds(aside, outline.Front * size + before - 0.01) || before == 1.5 && aside != 0, $"{size} {yaw}: {before} before the nose, {aside} aside");
                var neck = outline.Front * size * 0.7;
                // How wide it is there: a crocodile is a good deal narrower at its neck than at its legs.
                var wide = Enumerable.Range(0, 400).Select(i => i * 0.01).First(x => Hand.Skin(mount, new((float)x, (float)(neck / size)), size) > 0) * size;
                foreach (var side in (int[])[-1, 1])
                    foreach (var off in (double[])[0, 0.7, 1.2]) Assert.True(Feeds(side * (wide + off), neck), $"{size} {yaw}: beside the neck, {side * off}");
                // Not from behind it, and not from across the meadow.
                Assert.False(Feeds(0, outline.Corners.Min(corner => corner.Y) * size - 0.5));
                Assert.False(Feeds(0, outline.Front * size + Hand.ArmTo(mount) + 0.1));
            }
    }

    /// <summary>It is measured from the skin, and nobody has to stand in its chest for any prompt: beside the saddle an arm's length off is enough on each of them, to get on as well.</summary>
    [Theory, MemberData(nameof(Animals))]
    public void WhoeverStandsBesideTheSaddleGetsOnFromAnArmsLength(string animal)
    {
        var mount = Of(animal);
        foreach (var key in (string[])["prompt/ride", "prompt/get-on"])
            foreach (var side in (int[])[-1, 1])
                foreach (var off in (double[])[0, 0.5, 1, 1.4])
                {
                    var it = Stands(0, 0);
                    var skin = mount.Times.Outline.Skin(new(side * 5, mount.Times.Seat.Position.Z));
                    Assert.True(FakeReach.Has(mount, key, default, false, it, new(skin.X + side * off, 0, skin.Y)), $"{key} {side} {off}");
                }
    }

    /// <summary>Wherever somebody has the prompt to get on, they walk to the stirrup: nobody is thrown into the saddle from afar. And Kiln takes the press and the seat takes them from there.</summary>
    [Theory, MemberData(nameof(Animals))]
    public void WhereverOneGetsOnThereIsAWayToTheStirrup(string animal)
    {
        var mount = Of(animal);
        var (seat, found, farthest) = (SaddlePolicy.CreateSeat(default, mount.Times.Seat, mount.Times.Reach).BoardingRange, 0, 0.0);
        for (var x = -8.0; x <= 8; x += 0.2)
            for (var z = -9.0; z <= 8; z += 0.2)
            {
                WorldPosition at = new(x, 0, z);
                if (!Hand.Reaches(mount, "prompt/ride", default, 0, at)) continue;
                found++;
                farthest = Math.Max(farthest, Math.Sqrt(x * x + z * z));
                var side = Sides.Of(new((float)x, 0, (float)z));
                Assert.True(ClimbWay.Plan(mount, side, new((float)x, 0, (float)z), Quaternion.Identity, 0) is not null, $"no way from ({x:0.0}, {z:0.0})");
            }
        Assert.InRange(farthest, 2, seat);
        Assert.True(found > 300, $"only {found} places");
    }

    /// <summary>Nobody reaches a prompt on an animal from farther above or below it than a slope allows.</summary>
    [Theory, MemberData(nameof(Animals))]
    public void HandReachesRejectsPlayersAboveOrBelowSlope(string animal)
    {
        var mount = Of(animal);
        foreach (var key in (string[])["prompt/feed", "prompt/take-along", "prompt/get-on", "prompt/ride", "prompt/help-up"])
            foreach (var up in (double[])[Hand.Slope + 0.1, 5, -(Hand.Slope + 0.1), -5])
                Assert.False(Hand.Reaches(mount, key, default, 0, new(0, up, 0)), $"{animal} {key} at y={up}");
    }

    /// <summary>The most a prompt is taken from is within what Kiln is told, round every animal.</summary>
    [Theory, MemberData(nameof(Animals))]
    public void KilnTakesThePressFromWhereverSomebodyHasIt(string animal)
    {
        var mount = Of(animal);
        var range = Prompts.RangeFor(Math.Max(mount.Wild?.PromptsWithin ?? 0, Hand.Farthest(mount)));
        for (var turn = 0.0; turn < 360; turn += 3)
            for (var far = 0.5; far < 12; far += 0.1)
            {
                WorldPosition at = new(Math.Sin(turn * Math.PI / 180) * far, 0, Math.Cos(turn * Math.PI / 180) * far);
                foreach (var key in (string[])["prompt/feed", "prompt/take-along", "prompt/get-on"])
                    if (Hand.Reaches(mount, key, default, 0, at)) Assert.InRange(far, 0, range);
            }
    }

    // ------------------------------------------------------------------------------- what the games ask for is within reach

    /// <summary>
    /// The fault itself: a crocodile takes its meat from several metres off, and the game gave the prompt within 1.9 m, so never. Wherever one of the games may name somebody, that player has the prompt there.
    /// Its own numbers say how far that is (<see cref="WildLife.PromptsWithin"/>).
    /// </summary>
    [Theory, MemberData(nameof(Animals))]
    public void WhoeverAGameNamesHasItsPromptWhereverTheyStand(string animal)
    {
        if (Of(animal) is not { Wild: { } life } mount) return;
        foreach (var key in (string[])["prompt/feed", "prompt/lay-meat", "prompt/take-back", "prompt/tug-tail", "prompt/get-on", "prompt/jump-on"])
            for (var turn = 0; turn < 360; turn += 15)
                for (var far = 0.0; far <= life.PromptsWithin; far += 0.25)
                    foreach (var up in (double[])[0, 1.9, -1.9])
                    {
                        WorldPosition at = new(Math.Sin(turn * Math.PI / 180) * far, up, Math.Cos(turn * Math.PI / 180) * far);
                        Assert.True(FakeReach.Has(mount, key, Ann, true, Stands(0, 0, 0.7f), at), $"{key} from {far} m at {turn} degrees, {up} m up");
                    }
    }

    /// <summary>Only they have it: whoever stands nearer has nothing.</summary>
    [Fact]
    public void APromptForOneIsForNobodyElse()
    {
        Put(Body, Of("croc"), "prompt/lay-meat", Stands(0, 0), Ann);
        _reach.Lit[Body] = _reach.Lit[Body] with { Plays = true };
        Assert.Equal(EntityId.None, Has(Ben, 0, 4));
        Assert.Equal(Body, Has(Ann, 0, 6));
        // The game itself would give it to Ben, who stands at its side: that is taken off, and so he has "none" and not "whatever the game says".
        Assert.Equal(new Reached(EntityId.None), _reach.Given[Ben]);
    }

    // ------------------------------------------------------------------------------------------------- several of them

    /// <summary>Side by side: the skin counts, and not which middle is nearer.</summary>
    [Fact]
    public void OfTwoAnimalsTheOneWhoseSkinIsNearerHasIt()
    {
        Put(Body, Of("croc"), "prompt/ride", Stands(0, 0));
        Put(Second, Of("horse"), "prompt/ride", Stands(4.6, 0));
        // 1.0 m from the crocodile's flank and 1.2 m from the horse's: the horse's middle is nearer.
        Assert.Equal(Body, Has(Ann, 2.62, 0));
        Assert.Equal(Second, Has(Ann, 3.3, 0));
    }

    /// <summary>Between two it doesn't jump to and fro with every shift of their feet.</summary>
    [Fact]
    public void BetweenTwoItStaysWithTheOneTheyHad()
    {
        var horse = Of("horse");
        Put(Body, horse, "prompt/ride", Stands(-2, 0));
        Put(Second, horse, "prompt/ride", Stands(2, 0));
        Assert.Equal(Body, Has(Ann, -0.3, 0));
        for (var i = 0; i < 20; i++) Assert.Equal(Body, Has(Ann, i % 2 == 0 ? 0.08 : -0.08, 0));
        Assert.Equal(1, _reach.Told);
        Assert.Equal(Second, Has(Ann, 0.4, 0));
    }

    /// <summary>An animal behind the one they stand at has its prompt farther off, and doesn't win though theirs has none.</summary>
    [Fact]
    public void NoneIsTakenThroughTheAnimalInFront()
    {
        Put(Second, Of("horse"), "prompt/ride", Stands(3.4, 0));
        Assert.Equal(EntityId.None, Has(Ann, -1, 0));
    }

    // -------------------------------------------------------------------------------------------- walls, cliffs and hills

    [Fact]
    public void NoneGoesThroughAWall()
    {
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        _reach.Wall = (from, to) => from.X > 1.2 != to.X > 1.2;
        Assert.Equal(EntityId.None, Has(Ann, 1.9, 0));
        Assert.Equal(Body, Has(Ann, -1.9, 0));
        // Two of them, and the nearer one is behind the wall.
        Put(Second, Of("horse"), "prompt/ride", Stands(4.2, 0));
        Assert.Equal(Second, Has(Ann, 1.9, 0));
    }

    /// <summary>A stone before its feet, or a hump of the ground, hides its flank but not its back.</summary>
    [Fact]
    public void AStoneIsNoWall()
    {
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        // 1.25 m high, half a metre before its flank.
        _reach.Wall = (from, to) => from.Y + (to.Y - from.Y) * (from.X - 1.3) / (from.X - to.X) < 1.25;
        Assert.Equal(Body, Has(Ann, 2.2, 0));
        _reach.Wall = (from, to) => from.Y + (to.Y - from.Y) * (from.X - 1.3) / (from.X - to.X) < 3;
        Assert.Equal(EntityId.None, Has(Ann, 2.2, 0));
    }

    /// <summary>On an even slope one stands higher or lower beside it. Over an edge nobody has it, from above and from below.</summary>
    [Theory, InlineData(1), InlineData(-1)]
    public void ASlopeIsNoCliff(int way)
    {
        Put(Body, Of("horse"), "prompt/feed", Stands(0, 0));
        _reach.Height = at => way * 0.45 * at.Y;
        Assert.Equal(Body, Has(Ann, 0, 3.6, way * 0.45 * 3.6));
        _reach.Height = at => at.Y > 2.5 ? way * 1.62 : 0;
        Assert.Equal(EntityId.None, Has(Ben, 0, 3.6, way * 1.62));
        _reach.Height = at => way * 0.8 * at.Y;
        Assert.Equal(EntityId.None, Has(Ben, 0, 3.6, way * 0.8 * 3.6));
        // A step or a stone is neither.
        _reach.Height = at => at.Y > 2.5 ? way * 0.9 : 0;
        Assert.Equal(Body, Has(Ben, 0, 3.6, way * 0.9));
    }

    /// <summary>Kiln answers only so many questions in a step: what was seen before holds, and it is asked again. And it isn't asked in every step.</summary>
    [Fact]
    public void WhatCantBeLookedAtNowIsAskedAgain()
    {
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        _reach.Wall = (_, _) => null;
        Assert.Equal(EntityId.None, Has(Ann, 1.9, 0));
        _reach.Wall = (_, _) => false;
        _reach.Steps();
        Assert.Equal(Body, _reach.Picks.Of(Ann)?.Body);
        _reach.Wall = (_, _) => null;
        _reach.Steps(20);
        Assert.Equal(Body, _reach.Picks.Of(Ann)?.Body);
        (_reach.Wall, _reach.Looked) = ((_, _) => false, 0);
        _reach.Steps(60);
        Assert.InRange(_reach.Looked, 8, 12);
    }

    // ------------------------------------------------------------------------------------------ who may, and other things

    [Fact]
    public void WhoeverIsBusyKeepsWhatTheGameGivesThemAndSoDoesEverybodyFarOff()
    {
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        Assert.Equal(Body, Has(Ann, 1.9, 0));
        _reach.Busy.Add(Ann);
        _reach.Steps();
        Assert.Null(_reach.Given[Ann]);
        _reach.Busy.Clear();
        _reach.Steps();
        Assert.Equal(Body, _reach.Given[Ann]!.Value.Body);
        // Still near enough to be asked for, and then not any more. They leave the world.
        Assert.Equal(EntityId.None, Has(Ann, 9, 0));
        Has(Ann, 40, 0);
        Assert.Null(_reach.Given[Ann]);
        Has(Ann, 1.9, 0);
        _reach.People.Clear();
        _reach.Steps();
        Assert.Null(_reach.Given[Ann]);
        // The prompt goes, with nothing else about.
        Has(Ben, 1.9, 0);
        _reach.Lit.Clear();
        _reach.Steps();
        Assert.Null(_reach.Given[Ben]);
    }

    /// <summary>Kiln takes a step or two to put a prompt on. Until then there is none, and the number it has then is the one that is told.</summary>
    [Fact]
    public void APromptThatIsntOnItYetIsNobodys()
    {
        Put(Body, Of("horse"), "prompt/feed", Stands(0, 0));
        _reach.Unlit.Add(Body);
        Assert.Equal(EntityId.None, Has(Ann, 0.2, 3));
        _reach.Unlit.Clear();
        _reach.Steps();
        Assert.Equal(new Reached(Body, 1200, PromptPart.Muzzle), _reach.Given[Ann]);
        Put(Body, Of("horse"), "prompt/get-on", Stands(0, 0));
        _reach.Steps();
        Assert.Equal(new Reached(Body, 1200), _reach.Given[Ann]);
    }

    /// <summary>A plant at their feet keeps its prompt, as it does today, unless they plainly look at the animal.</summary>
    [Fact]
    public void AnotherThingGivesWayToTheAnimalTheyLookAt()
    {
        EntityId plant = new(300);
        _reach.Places[plant] = Stands(2.4, 1);
        _reach.Others[Ann] = plant;
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        bool Before(Vector3 looks) => Has(Ann, 2, 0, looks: looks) == Body && _reach.Given[Ann]!.Value.Before;
        Assert.False(Before(new(0.4f, -0.5f, 1)));
        Assert.True(Before(new(-1, -0.3f, 0)));
        Assert.False(Before(default));
        // The plant between them and the horse: both are where they look, and the plant is nearer.
        _reach.Places[plant] = Stands(1.6, 0);
        Assert.False(Before(new(-1, -0.3f, 0)));
    }

    [Fact]
    public void AnotherPlayersAnimalCannotPullADistantOfferIntoReach()
    {
        Put(Body, Of("horse"), "prompt/feed", Stands(0, 0), Ben);
        Put(Second, Of("croc"), "prompt/lay-meat", Stands(0, 300), Ann);
        _reach.Lit[Second] = _reach.Lit[Second] with { Plays = true };
        Assert.Equal(EntityId.None, Has(Ann, 2, 0));
        Assert.Equal(0, _reach.Looked);
    }

    [Fact]
    public void WhereThereWasNoWallDoesNotSettleTheOtherSideOfIt()
    {
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        _reach.Wall = (from, to) => from.X > 1.2 != to.X > 1.2;
        Assert.Equal(Body, Has(Ann, -1.9, 0));
        _reach.People[Ann] = (new(1.9, 0, 0), default);
        _reach.Steps();
        Assert.Equal(EntityId.None, _reach.Picks.Of(Ann)?.Body);
    }

    [Fact]
    public void TheSameOfferIsReadOnlyOncePerStepForEverybody()
    {
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        for (uint id = 16; id < 32; id++) _reach.People[new(id)] = (new(2, 0, 0), default);
        _reach.Steps();
        Assert.Equal(16, _reach.Given.Count);
        Assert.Equal(1, _reach.Offers);
        _reach.Unlit.Add(Body);
        _reach.Steps();
        Assert.Equal(2, _reach.Offers);
        Assert.All(_reach.Given.Values, what => Assert.Equal(EntityId.None, what?.Body));
    }

    [Fact]
    public void APlayerNamedAtTheLastLookMayHaveWalkedBehindItSince()
    {
        Put(Body, Of("horse"), "prompt/feed", Stands(0, 0), Ann);
        Assert.Equal(Body, Has(Ann, 0, 3));
        Assert.Equal(EntityId.None, Has(Ann, 0, -2));
    }

    [Fact]
    public void LookingPastAPlantDoesNotGrantPriorityOverEveryOtherThing()
    {
        EntityId plant = new(300), chest = new(301);
        _reach.Places[plant] = Stands(2.4, 1);
        _reach.Places[chest] = Stands(2.4, -1);
        _reach.Others[Ann] = plant;
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        Assert.Equal(Body, Has(Ann, 2, 0, looks: -Vector3.UnitX));
        var overPlant = _reach.Given[Ann]!.Value;
        Assert.True(overPlant.Before);
        _reach.Others[Ann] = chest;
        _reach.Steps();
        var overChest = _reach.Given[Ann]!.Value;
        Assert.True(overChest.Before);
        Assert.Equal(plant, overPlant.Over);
        Assert.Equal(chest, overChest.Over);
    }

    [Fact]
    public void AFailedLookReturnsEveryPlayersPromptToTheGame()
    {
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0));
        Assert.Equal(Body, Has(Ann, 2, 0));
        Assert.Equal(Body, Has(Ben, -2, 0));
        _reach.Wall = (_, _) => throw new InvalidOperationException("the world closed");
        _reach.Steps(PromptReach.LooksEvery);
        Assert.IsType<InvalidOperationException>(_reach.Failure);
        Assert.Null(_reach.Given[Ann]);
        Assert.Null(_reach.Given[Ben]);
        Assert.Null(_reach.Picks.Of(Ann));
    }

    [Fact]
    public void EndingTheLocalWorldClearsItsOwnChoiceWithoutWaitingForTheNetwork()
    {
        LivePromptReach local = new(null!, null!, _ => false, _ => null);
        local.Hears(new(Ann, true, new(Body, 10, PromptPart.Muzzle), 1), 10);
        Assert.Equal(PromptPart.Muzzle, local.PartOf(Body));
        local.Forget();
        Assert.Null(local.PartOf(Body));
    }

    [Fact]
    public void TheClientRecoversFromAMissedChoiceAndAMissedClear()
    {
        List<ReachedMessage> sent = [];
        LivePromptReach server = new(null!, null!, _ => false, _ => null) { Send = sent.Add };
        LivePromptReach client = new(null!, null!, _ => false, _ => null);
        server.Gives(Ann, new(Body, 10, PromptPart.Muzzle, new(300)));
        var missed = Assert.Single(sent);
        sent.Clear();
        server.Refresh(double.MaxValue);
        var again = Assert.Single(sent);
        Assert.Equal(missed, again);
        client.Hears(again, 10);
        Assert.Equal(PromptPart.Muzzle, client.PartOf(Body));
        server.Gives(Ann, null);
        Assert.False(sent[^1].Is);
        client.Refresh(10 + HorseHudPanel.SilenceMs / 1000.0);
        Assert.Null(client.PartOf(Body));
    }

    // ------------------------------------------------------------------------------------------- small things with a prompt

    /// <summary>A dragon's head and neck: the prompt is on a small thing there, and is taken from around it.</summary>
    [Fact]
    public void ASmallThingHasItFromAroundItself()
    {
        _reach.Places[Body] = Stands(0, 5) with { Position = new(0, 0.8, 5) };
        _reach.Lit[Body] = new(null, "prompt/finish-it", EntityId.None, 2.5);
        for (var turn = 0; turn < 360; turn += 30)
            Assert.Equal(Body, Has(Ann, Math.Sin(turn * Math.PI / 180) * 2.4, 5 + Math.Cos(turn * Math.PI / 180) * 2.4));
        Assert.Equal(EntityId.None, Has(Ann, 0, 7.7));
        Assert.Equal(EntityId.None, Has(Ann, 0, 6, 4));
    }

    // --------------------------------------------------------------------------------------------- into the game's notes

    /// <summary>The numbers are the game's own (27410843): sixteen of 136 bytes, and the third is what the key takes up.</summary>
    [Fact]
    public void ItIsNotedWhereTheGameNotesIt()
    {
        Assert.Equal((2184, 8), (Unsafe.SizeOf<LivePromptReach.Targets>(), Unsafe.SizeOf<LivePromptReach.Asked>()));
        Assert.Equal((368, 372, 376, 400, 402), ((int)Marshal.OffsetOf<LivePromptReach.Targets>("Root"), (int)Marshal.OffsetOf<LivePromptReach.Targets>("Entity"),
            (int)Marshal.OffsetOf<LivePromptReach.Targets>("Box"), (int)Marshal.OffsetOf<LivePromptReach.Targets>("Count"), (int)Marshal.OffsetOf<LivePromptReach.Targets>("Flags")));
        LivePromptReach.Targets slots = new() { Root = 5, Entity = 6, Box = 7, Count = 8, Flags = 3 };
        LivePromptReach.Asked asked = new() { Offer = 1, Special = 2 };
        LivePromptReach.Puts(ref slots, ref asked, new(Body, 77), 9);
        Assert.Equal((200u, 200u, 0ul, (ushort)9, (byte)0, 77u, (byte)0), (slots.Root, slots.Entity, slots.Box, slots.Count, slots.Flags, asked.Offer, asked.Special));
        LivePromptReach.Puts(ref slots, ref asked, default, 10);
        Assert.Equal((0u, 0u, 0u), (slots.Root, slots.Entity, asked.Offer));
    }

    [Fact]
    public void WhatThePlayersOwnGameIsToldComesOverWhole()
    {
        foreach (var said in (ReachedMessage[])[new(Ann, true, new(Body, 4711, PromptPart.Tail, new(300)), 65535), new(Ben, false, default, 3)])
        {
            var w = new NetWriter();
            said.Encode(w);
            var r = new NetReader(w.WrittenSpan);
            Assert.Equal(said, ReachedMessage.Decode(ref r));
            Assert.True(r.End);
        }
    }

    /// <summary>With a mount standing on its bed or stall, the mount's ride prompt comes first even when looking straight down at the bed.</summary>
    [Fact]
    public void AHomePlacePromptYieldsToTheMountStandingOnItAndHidesOwnerOnlyDragonNeckPromptsFromOthers()
    {
        EntityId bedProp = new(401), chest = new(402), neckProp = new(403);
        _reach.Places[bedProp] = Stands(0, 0);
        _reach.Places[chest] = Stands(0, 0);
        _reach.PlaceProps.Add(bedProp);
        Put(Body, Of("horse"), "prompt/ride", Stands(0, 0), reader: Ann);

        // Owner standing beside the horse on its bed, looking straight down at the bed -> mount still wins!
        _reach.Others[Ann] = bedProp;
        Assert.Equal(Body, Has(Ann, 1.5, 0, looks: default));
        Assert.Equal(bedProp, _reach.Given[Ann]!.Value.Over);

        // Chest in the same spot does NOT unconditionally yield when looking away.
        _reach.Others[Ann] = chest;
        Assert.Equal(Body, Has(Ann, 1.5, 0, looks: default));
        Assert.Equal(EntityId.None, _reach.Given[Ann]!.Value.Over);

        // Non-owner standing right beside the home mount gets no ride prompt.
        Assert.Equal(EntityId.None, Has(Ben, 1.5, 0));

        // Owner-only neck prompt prop on a roost dragon: owner gets it; non-owner strips it (with Over = neckProp for client prediction).
        _reach.Places[neckProp] = Stands(5, 0);
        _reach.Lit[neckProp] = new(null, "prompt/get-on", Ann, 1.85);
        Assert.Equal(neckProp, Has(Ann, 5.5, 0));
        Assert.Equal(EntityId.None, Has(Ben, 5.5, 0));
        Assert.Equal(neckProp, _reach.Given[Ben]!.Value.Over);
    }
}
