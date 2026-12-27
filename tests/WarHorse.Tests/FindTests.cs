// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>/horse find: where the nearest wild one of an animal lives.</summary>
public sealed class FindTests
{
    private static readonly Mount Pegasus = Mounts.Winged, Fox = Mounts.Of("fox-red");
    private static readonly EntityId Ada = new(1), Bob = new(2);
    private static readonly WorldPosition Start = new(5000, 0, 5000);

    private readonly FakeWild _wild = new();
    private readonly WildHerds _herds;
    /// <summary>The squares whose land this animal likes; all other land nobody likes.</summary>
    private readonly HashSet<HerdSquare> _liked = [];
    /// <summary>The hills, and how high each is; all other ground lies at 800.</summary>
    private readonly List<(Flat At, double Height)> _hills = [];
    private int _step;

    public FindTests()
    {
        _herds = new(_wild, _wild.World, null!);
        _wild.LikedBy = (at, life) => _liked.Contains(HerdSquare.Of(at, life.Map)) ? 1 : 0;
        _wild.Land = at => (Probe.Yes, new(at.X, Height(at), at.Z), true);
        Joins(Ada, Start);
    }

    private double Height(Flat at) => _hills.Find(one => one.At.To(at) < 20) is { Height: > 0 } hill ? hill.Height : 800;

    private void Joins(EntityId player, WorldPosition at) => _wild.Players[player] = new WildVisitor(player, (uint)player.Value, at);

    private void Run(int steps, double seconds = 1.0 / 30)
    {
        for (var i = 0; i < steps; i++) _herds.Tick(new SaddleTick((ulong)++_step, seconds));
    }

    private IReadOnlyList<StableReply> Answer(Task<IReadOnlyList<StableReply>> answer)
    {
        for (var i = 0; i < 6000 && !answer.IsCompleted; i++) Run(1);
        Assert.True(answer.IsCompleted, "no answer");
        return answer.Result;
    }

    private IReadOnlyList<StableReply> Ask(Mount kind, EntityId player = default)
    {
        var who = player.IsNone ? Ada : player;
        return Answer(_herds.Seek(who, _wild.Players[who].At, kind).Then);
    }

    private static IEnumerable<string> Keys(IReadOnlyList<StableReply> lines) => lines.Select(line => line.Key);

    private double Chance(Mount kind) => Math.Min(1, _wild.Rules.WildHerds * kind.Wild!.Chance);

    private HerdPlan Plan(HerdSquare square) => HerdPlan.Of(_wild.Notes.World, square);

    /// <summary>Squares a kilometre or more from the start that can have one of these here, or can't, the nearest first; no two side by side.</summary>
    private HerdSquare[] Squares(Mount kind, bool lucky = true)
    {
        List<HerdSquare> found = [];
        var all = from x in Enumerable.Range(0, 27) from z in Enumerable.Range(0, 27) select new HerdSquare(x, z, kind.Wild!.Map);
        foreach (var square in all.Where(s => (Plan(s).Luck < Chance(kind)) == lucky && Far(s) > 1000).OrderBy(Far))
            if (found.TrueForAll(other => Math.Abs(other.X - square.X) > 1 || Math.Abs(other.Z - square.Z) > 1) && found.TrueForAll(other => Far(square) - Far(other) > 400)) found.Add(square);
        return [.. found];

        double Far(HerdSquare square) => Plan(square).Middle.To(Flat.Of(Start));
    }

    private WorldPosition Known(HerdSquare square)
    {
        var middle = Plan(square).Middle;
        var at = new WorldPosition(middle.X, 900, middle.Z);
        _wild.Notes.Found(square, at, 1, 1);
        return at;
    }

    [Fact]
    public void TheNearestOfTheKnownHomesIsNamedAndMarked()
    {
        var squares = Squares(Pegasus);
        Known(squares[2]);
        var nearest = Known(squares[0]);
        Known(squares[1]);

        var (now, then) = _herds.Seek(Ada, Start, Pegasus);
        // Nothing has to be looked through, so there is nothing to say before the answer.
        Assert.Empty(now);
        var lines = Answer(then);

        Assert.Equal(["admin/find-far", "admin/find-height", "admin/find-on-map"], Keys(lines));
        var far = Flat.Of(Start).To(Flat.Of(nearest));
        var tenths = (int)Math.Round(far / 100);
        Assert.Equal(new object?[] { new TextKey("coat/pegasus"), tenths / 10, tenths % 10, new TextKey(TrapWords.Compass(nearest, Start)) }, lines[0].Args);
        Assert.Equal(new object?[] { 900 }, lines[1].Args);
        Assert.Equal((nearest, "Pegasus: wild home"), _wild.Pins[Ada]);
        Assert.Equal(0, _wild.Looked);
    }

    [Fact]
    public void TheKnownHomeIsNamedAtOnceAndANearerOneMovesTheMark()
    {
        var squares = Squares(Pegasus);
        var known = Known(squares[2]);
        _liked.Add(squares[0]);
        var hill = Plan(squares[0]).Spots().First();
        _hills.Add((hill, 900));

        var (now, then) = _herds.Seek(Ada, Start, Pegasus);
        Assert.Equal(["admin/find-known-far", "admin/find-height", "admin/find-on-map", "admin/find-still"], Keys(now));
        Assert.Equal(known, _wild.Pins[Ada].At);
        Assert.False(then.IsCompleted);

        var lines = Answer(then);
        Assert.Equal(["admin/find-far", "admin/find-height", "admin/find-on-map"], Keys(lines));
        Assert.Equal(hill, Flat.Of(_wild.Pins[Ada].At));
        // It is in the book as any home is.
        Assert.Equal(_wild.Pins[Ada].At, _wild.Notes.Home(Plan(squares[0]), Chance(Pegasus)));
    }

    [Fact]
    public void WhereNoNearerOneTurnsUpOneLineClosesIt()
    {
        var squares = Squares(Pegasus);
        var known = Known(squares[1]);
        // It could have one, and its ground has no hill.
        _liked.Add(squares[0]);

        var (now, then) = _herds.Seek(Ada, Start, Pegasus);
        Assert.Equal("admin/find-still", now[^1].Key);
        Assert.Equal(["admin/find-stays"], Keys(Answer(then)));
        Assert.Equal(known, Assert.Single(_wild.Pins).Value.At);
        Assert.NotNull(_wild.Notes.Find(squares[0]));

        // Whoever got there in the meantime has no mark, and gets none again.
        _wild.Notes.Record.Herds.Remove(HerdBook.Key(squares[0]));
        then = _herds.Seek(Ada, Start, Pegasus).Then;
        Joins(Ada, known);
        Run(2, 1);
        Assert.Empty(_wild.Pins);
        Answer(then);
        Assert.Empty(_wild.Pins);
    }

    [Fact]
    public void WhileSomebodyWaitsMoreIsLookedAtInAStep()
    {
        foreach (var square in Squares(Pegasus)[..3]) _liked.Add(square);
        _wild.Loads = _ => true;
        int Looked(double seconds = 1.0 / 30)
        {
            var before = _wild.Looked;
            Run(1, seconds);
            return _wild.Looked - before;
        }

        _herds.Seek(Ada, Start, Pegasus);
        Run(5);
        var steps = Enumerable.Range(0, 10).Select(_ => Looked()).ToArray();
        Assert.Equal(WildNumbers.LooksWhileAsked, steps.Max());
        Assert.All(steps, looks => Assert.InRange(looks, WildNumbers.LooksPerStep + 1, WildNumbers.LooksWhileAsked));
        // A step of the server that was long as it is.
        Assert.Equal(WildNumbers.LooksPerStep, Looked(WildNumbers.LongestStep * 2));
        // Nobody waits any more.
        _herds.Forgets(Ada);
        Assert.Equal(WildNumbers.LooksPerStep, Looked());
    }

    [Fact]
    public void WhereTheSquareOrTheLandAllowNoneNothingIsLookedAt()
    {
        var squares = Squares(Pegasus);
        var known = Known(squares[1]);
        // Nearer: one whose number gives none, and one that nobody likes. Farther: one that could have one.
        var unlucky = Squares(Pegasus, lucky: false)[0];
        _liked.Add(unlucky);
        _liked.Add(squares[3]);
        _hills.Add((Plan(squares[3]).Spots().First(), 900));

        var lines = Ask(Pegasus);

        Assert.Equal(known, _wild.Pins[Ada].At);
        Assert.Equal("admin/find-far", lines[0].Key);
        Assert.Equal(0, _wild.Looked);
        foreach (var square in new[] { unlucky, squares[0], squares[3] }) Assert.Null(_wild.Notes.Find(square));
    }

    [Fact]
    public void AHomeWhoseAnimalIsGoneIsPassedOver()
    {
        var squares = Squares(Pegasus);
        var near = Known(squares[0]);
        var far = Known(squares[1]);
        void Takes(HerdSquare square) => _wild.Notes.Lose(Plan(square), Plan(square).Horse(0, 0, ["pegasus"]));

        Takes(squares[0]);
        Ask(Pegasus);
        Assert.Equal(far, _wild.Pins[Ada].At);

        Takes(squares[1]);
        var lines = Ask(Pegasus);
        Assert.Equal(["admin/find-back"], Keys(lines));
        Assert.Equal(new object?[] { new TextKey("coat/pegasus"), Pegasus.Wild!.DaysUntilNext }, lines[0].Args);
        // What the mark pointed at isn't there.
        Assert.Empty(_wild.Pins);

        for (var day = 1; day < Pegasus.Wild!.DaysUntilNext; day++) _wild.Notes.Morning();
        Assert.Equal(["admin/find-back-tomorrow"], Keys(Ask(Pegasus)));
        _wild.Notes.Morning();
        Ask(Pegasus);
        Assert.Equal(near, _wild.Pins[Ada].At);
    }

    [Fact]
    public void OneThatWasFrightenedAwayIsBackTomorrow()
    {
        var squares = Squares(Fox);
        Known(squares[0]);
        _wild.Notes.Flees(squares[0]);

        Assert.Equal(["admin/find-back-tomorrow"], Keys(Ask(Fox)));
        _wild.Notes.Morning();
        Assert.Equal("admin/find-far", Ask(Fox)[0].Key);
    }

    [Fact]
    public void AWorldWithoutOneSaysSo() => Assert.Equal(["admin/find-nowhere"], Keys(Ask(Pegasus)));

    [Fact]
    public void ItIsTheHomeThatTheOrdinarySearchFinds()
    {
        var square = Squares(Pegasus)[0];
        Flat[] spots = [.. Plan(square).Spots()];
        var first = spots[0];
        var second = spots.First(spot => spot.To(first) > 80);
        // The highest has the shroud on it: it is given up, as whoever walks there would see it given up.
        Flat? By(bool asks)
        {
            var test = new FindTests();
            test._liked.Add(square);
            test._hills.AddRange([(first, 950), (second, 900)]);
            test._wild.Fog = at => at.To(first) < 40 ? Probe.Yes : Probe.No;
            if (asks) test.Ask(Pegasus);
            else
            {
                var middle = test.Plan(square).Middle;
                test.Joins(Ada, new(middle.X, 0, middle.Z));
                for (var i = 0; i < 6000 && test._wild.Notes.Home(test.Plan(square), test.Chance(Pegasus)) is null; i++) test.Run(1);
            }
            return test._wild.Notes.Home(test.Plan(square), test.Chance(Pegasus)) is { } home ? Flat.Of(home) : null;
        }

        Assert.Equal(second, By(asks: false));
        Assert.Equal(second, By(asks: true));
    }

    [Fact]
    public void AHomeThatABaseWasBuiltAtIsGivenUp()
    {
        var squares = Squares(Pegasus);
        var near = Known(squares[0]);
        var far = Known(squares[1]);
        _wild.Base = at => at.To(Flat.Of(near)) < 60;

        Ask(Pegasus);

        Assert.Equal(far, _wild.Pins[Ada].At);
        Assert.False(HerdBook.Stands(_wild.Notes.Find(squares[0])));
    }

    [Fact]
    public void TheMarkIsForWhoAskedAndGoesAgain()
    {
        Joins(Bob, Start);
        var squares = Squares(Pegasus);
        var far = Known(squares[1]);
        Ask(Pegasus);
        Assert.Equal([Ada], _wild.Pins.Keys);
        Assert.Equal(far, _wild.Pins[Ada].At);

        // Asked again, it moves.
        var near = Known(squares[0]);
        Ask(Pegasus);
        Assert.Equal(near, Assert.Single(_wild.Pins).Value.At);

        // Off.
        _herds.Forgets(Ada);
        Assert.Empty(_wild.Pins);

        // There.
        Ask(Pegasus);
        Joins(Ada, near with { X = near.X + WildNumbers.MarkNear + 5 });
        Run(3, 1);
        Assert.Single(_wild.Pins);
        Joins(Ada, near with { X = near.X + WildNumbers.MarkNear - 5 });
        Run(3, 1);
        Assert.Empty(_wild.Pins);

        // Gone.
        Joins(Ada, Start);
        Ask(Pegasus);
        _wild.Players.Remove(Ada);
        Run((int)WildNumbers.AwayAtMost + 3, 1);
        Assert.Empty(_wild.Pins);

        // Half an hour.
        Joins(Ada, Start);
        Ask(Pegasus);
        Run((int)WildNumbers.MarkLasts - 5, 1);
        Assert.Single(_wild.Pins);
        Run(8, 1);
        Assert.Empty(_wild.Pins);
    }

    [Fact]
    public void WhoeverGetsNoMarkIsNotToldOfOne()
    {
        Known(Squares(Pegasus)[0]);
        _wild.Draws = Marked.Compass;
        Assert.Equal("admin/find-on-compass", Ask(Pegasus)[^1].Key);
        _wild.Draws = Marked.Nowhere;
        Assert.Equal("admin/find-height", Ask(Pegasus)[^1].Key);
    }

    [Fact]
    public void OneQuestionAtATimeAndNothingStaysOfIt()
    {
        var square = Squares(Pegasus)[0];
        _liked.Add(square);
        _wild.Loads = _ => true;

        var (now, first) = _herds.Seek(Ada, Start, Pegasus);
        // With no home known there is only that it is looked for.
        Assert.Equal(["admin/find-looking"], Keys(now));
        Run(10);
        Assert.False(first.IsCompleted);
        Assert.Equal(["admin/find-busy"], Keys(_herds.Seek(Ada, Start, Pegasus).Then.Result));

        _herds.Forgets(Ada);
        Assert.Empty(first.Result);

        // Whoever leaves gets no answer, and the next question is a new one.
        var second = _herds.Seek(Ada, Start, Pegasus).Then;
        _wild.Players.Remove(Ada);
        Run((int)WildNumbers.AwayAtMost + 3, 1);
        Assert.True(second.IsCompleted);
        Assert.Empty(second.Result);

        Joins(Ada, Start);
        var third = _herds.Seek(Ada, Start, Pegasus).Then;
        _herds.Reset();
        Assert.True(third.IsCompleted);
        Assert.Empty(third.Result);
        Assert.Empty(_wild.Pins);
    }

    [Fact]
    public void GroundThatNeverComesIsLeftOutAndSaid()
    {
        var squares = Squares(Pegasus);
        var known = Known(squares[1]);
        _liked.Add(squares[0]);
        var middle = Plan(squares[0]).Middle;
        _wild.Loads = at => at.To(middle) < WildNumbers.Square;

        var lines = Ask(Pegasus);

        Assert.Equal(known, _wild.Pins[Ada].At);
        Assert.Equal(["admin/find-stays", "admin/find-gaps"], Keys(lines));
    }

    [Fact]
    public void SomethingThatGoesWrongEndsTheQuestionWithALine()
    {
        var squares = Squares(Pegasus);
        _liked.Add(squares[0]);
        var land = _wild.Land;
        _wild.Land = _ => throw new InvalidOperationException("no ground");
        Assert.Equal(["admin/find-failed"], Keys(Ask(Pegasus)));

        _wild.Land = land;
        Known(squares[1]);
        _liked.Clear();
        _wild.MarkTrips = () => throw new InvalidOperationException("no mark");
        Assert.Equal(["admin/find-failed"], Keys(Ask(Pegasus)));
        // And the same where the mark is set at once.
        _liked.Add(squares[0]);
        var (now, then) = _herds.Seek(Ada, Start, Pegasus);
        Assert.Empty(now);
        Assert.Equal(["admin/find-failed"], Keys(then.Result));
        // Nothing of them stays: the next one is answered.
        _liked.Clear();
        _wild.MarkTrips = null;
        Assert.Equal("admin/find-far", Ask(Pegasus)[0].Key);
    }

    [Theory]
    [InlineData("en", "2.8 km", "Nomad Highlands")]
    [InlineData("de", "2,8 km", "Nomaden-Anhöhen")]
    [InlineData("fr", "2,8 km", "Plateaux nomades")]
    public void TheAnswerIsInEachLanguage(string language, string far, string land)
    {
        Assert.Contains(far, Texts.Get(language, "admin/find-far", "Pegasus", 2, 8, "x"));
        Assert.Contains(land, Texts.Get(language, "admin/find-highlands", 970));
        // Of a dragon: the command that says whether one is there, and no number of hours or metres.
        var dragon = Texts.Get(language, "admin/find-dragon");
        Assert.Contains("/horse dragon where", dragon);
        Assert.DoesNotContain(dragon, char.IsDigit);
        foreach (var key in Texts.EnglishLines.Keys.Where(key => key.StartsWith("admin/find-", StringComparison.Ordinal)))
            Assert.True(language == Texts.En || Texts.Translation(language, key) is not null, key);
    }
}
