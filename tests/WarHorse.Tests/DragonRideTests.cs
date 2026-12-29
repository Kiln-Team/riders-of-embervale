// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A dragon that flies as she is told, one step late as in the game, and a rider at her neck who presses what they are asked for.</summary>
internal sealed class FakeDragonRide : IDragonRideHost, IDragonSteed
{
    internal static readonly WorldPosition Middle = new(1000, 200, -500);
    private readonly RideSessionId _id = new();
    private readonly PriorityQueue<Action, double> _line = new();
    private readonly double _step;
    /// <summary>The game moves a body for no longer than this in a step, however long the step was.</summary>
    private readonly float _moves;
    private Vector3 _at, _velocity;
    private Quaternion _attitude;
    private ulong _count;
    private RideKey _presses;
    private double _pressedAt;
    private bool _holding;
    private int _shown;

    internal FakeDragonRide(DragonRideRow row, ulong seed, double step = 1 / 30.0, DragonRideEase? ease = null, float hill = 0, DragonRideClips? clips = null, bool ground = false, int breaks = 0, bool answered = false)
    {
        (_step, _moves, Hill) = (step, (float)Math.Min(step, DragonNumbers.MovesMost), hill);
        // As the wild one flies when the ride takes her over: on her circle, leaning.
        var way = new DragonWay(DragonNumbers.Height, DragonNumbers.Radius);
        _at = way.Start(1.1f, DragonNumbers.Radius, DragonNumbers.Height);
        for (var i = 0; i < 90; i++) (_at, _attitude) = (_at + (_velocity = way.Step(_moves, _at, null).Velocity) * _moves, way.Step(_moves, _at, null).Attitude);
        if (ground)
        {
            // A hunt has brought her down: she stands at the bait.
            Stands = new HuntWay(Vector3.UnitZ, 0, _velocity, _attitude);
            while (Stands.Part != HuntPart.Stands)
            {
                Stands.TryStrike(_at, 45);
                var order = Stands.Step(_moves, _at, null);
                (_velocity, _attitude) = (order.Velocity, order.Attitude);
                _at += _velocity * _moves;
            }
        }
        Ride = new DragonRide(this, this, new EntityId(7), row, ease ?? DragonRideEase.Of(WildDifficulty.Normal, false), seed, Middle, clips, Stands, breaks, answered: answered);
    }

    internal HuntWay? Stands { get; }
    /// <summary>How high the place she turns about was when each phase began.</summary>
    internal List<float> High { get; } = [];

    internal DragonRide Ride { get; }
    /// <summary>Who hears the rider's game and is called in each step, where that isn't <see cref="Ride"/> itself.</summary>
    internal (Action<DragonRideWord> Hears, Action<double> Steps)? Instead { get; set; }
    internal float Hill { get; }
    /// <summary>How many times longer everything takes on this server than it should.</summary>
    internal double Slower => _step / _moves;
    /// <summary>The game carries out an order in the step after it, and says where she is before that.</summary>
    internal bool Behind { get; init; }
    private (Vector3 Velocity, Quaternion Attitude)? _ordered;
    internal double Clock { get; private set; }
    internal RideStatus Seat { get; set; } = RideStatus.Boarding;
    internal RideReason Reason { get; set; }
    internal bool Lends { get; set; } = true;
    internal bool NoBody { get; set; }
    /// <summary>Seconds from the prompt on the screen to the key; null: they never press. And one way along the line.</summary>
    internal double? Reacts { get; set; } = 0.45;
    /// <summary>The same for each prompt by itself.</summary>
    internal Func<int, double>? ReactsTo { get; init; }
    internal double Line { get; init; }
    internal Func<int, RideKey, RideKey> Means { get; init; } = static (_, key) => key;
    internal List<(double At, DragonRidePhase Phase)> Phases { get; } = [];
    internal List<DragonRideView> Views { get; } = [];
    internal List<RideShot> Shots { get; } = [];
    internal List<(double At, RidePose Pose)> Posed { get; } = [];
    internal List<DragonClip> Clips { get; } = [];
    internal List<RideFigure> Figures { get; } = [];
    /// <summary>When each figure began and how long it took, and when each clip began.</summary>
    internal List<(RideFigure Figure, double At, double Lasts)> Flown { get; } = [];
    internal List<(DragonClip Clip, double At)> Played { get; } = [];
    internal List<(double At, DragonRidePhase Phase, double Looks, double Jerks, DragonClip Clip)> Looks { get; } = [];
    /// <summary>When each prompt came, and when it was over.</summary>
    internal Dictionary<int, (double From, double To)> Prompts { get; } = [];
    /// <summary>When those came whose figure hadn't begun yet.</summary>
    internal List<double> Chained { get; } = [];
    internal int GivenBack { get; private set; }
    internal bool Fell { get; private set; }
    internal double Farthest { get; private set; }
    internal string Where { get; private set; } = "";
    internal float Lowest { get; private set; } = float.MaxValue;
    internal float Highest { get; private set; }
    /// <summary>The most she turned about herself, degrees a second, and the most her way changed, metres a second in a second.</summary>
    internal double Turns { get; private set; }
    internal double Jolts { get; private set; }

    internal FakeDragonRide Fly(double seconds = 400)
    {
        for (var end = Clock + seconds; Clock < end && !Ride.Over;) Step();
        return this;
    }

    internal void Step()
    {
        Clock += _step;
        _count++;
        while (_line.TryPeek(out var does, out var at) && at <= Clock) { _line.Dequeue(); does(); }
        var figure = Ride.Figure;
        if (Instead is { } other) other.Steps(_step);
        else Ride.Tick(_step);
        if (Phases.Count == 0 || Phases[^1].Phase != Ride.Phase)
        {
            Phases.Add((Clock, Ride.Phase));
            High.Add(_at.Y);
        }
        if (Ride.Figure != figure && figure != RideFigure.None && Flown is [.., var was]) Flown[^1] = was with { Lasts = Clock - was.At };
        if (Ride.Figure != figure && Ride.Figure != RideFigure.None)
        {
            Figures.Add(Ride.Figure);
            Flown.Add((Ride.Figure, Clock - _step, 0));
        }
        if (Ride.Phase == DragonRidePhase.Rides && Ride.Game.Prompt is { } prompt && !Prompts.ContainsKey(prompt.Id) && Ride.Chaining) Chained.Add(Clock);
        if (Ride.Phase == DragonRidePhase.Rides && Ride.Game.Prompt is { } prompt2) Prompts[prompt2.Id] = (Prompts.TryGetValue(prompt2.Id, out var known) ? known.From : Clock, Clock);
        _at += _velocity * _moves;
        if (_ordered is { } next) (_velocity, _attitude, _ordered) = (next.Velocity, next.Attitude, null);
        if (!Ride.Over && DragonPrey.Flat(_at) > Farthest) Where = $"{Ride.Figure} in {Ride.Part} after {Clock:0} s, {_velocity.Length():0} m/s, {_at.Y:0} m high";
        if (!Ride.Over) (Farthest, Lowest, Highest) = (Math.Max(Farthest, DragonPrey.Flat(_at)), MathF.Min(Lowest, _at.Y), MathF.Max(Highest, _at.Y));
    }

    // ---- the steed
    public EntityId Body => new(3);
    public DragonBody? Now => NoBody ? null : new(Feet, _attitude, _at.Y - Vector3.Transform(DragonNumbers.Turns, _attitude).Y - Hill, 0.8, true);
    public bool Over => !Lends;
    public ControlLeaseId? Rider { get; set; }
    private WorldPosition Feet => _at - Vector3.Transform(DragonNumbers.Turns, _attitude) is var f ? new(Middle.X + f.X, Middle.Y + f.Y, Middle.Z + f.Z) : default;

    public bool Fly(in DragonOrder order)
    {
        Assert.InRange(order.Attitude.Length(), 0.999f, 1.001f);
        if (_count > 1)
        {
            Turns = Math.Max(Turns, 2 * Math.Acos(Math.Clamp(Math.Abs(Quaternion.Dot(_attitude, order.Attitude)), 0, 1)) * 180 / Math.PI / _step);
            Jolts = Math.Max(Jolts, (order.Velocity - _velocity).Length() / _step);
        }
        if (Behind) _ordered = (order.Velocity, order.Attitude);
        else (_velocity, _attitude) = (order.Velocity, order.Attitude);
        return true;
    }

    public void Show(in DragonStep step)
    {
        if (step.Began)
        {
            Clips.Add(step.Clip);
            Played.Add((step.Clip, Clock));
        }
        Assert.InRange(step.Turn, -1, 1);
        Assert.InRange(step.Climb, -1, 1);
        Assert.InRange(step.Looks, -1, 0);
        Assert.InRange(step.Jerks, 0, DragonRideNumbers.Jerk);
        Looks.Add((Clock, Ride.Phase, step.Looks, step.Jerks, step.Clip));
    }

    public void GiveBack() => GivenBack++;
    /// <summary>Who keeps a tamed one; null: nobody does.</summary>
    internal Func<DragonHandover, bool>? Keeper { get; set; }
    public bool Keeps(EntityId rider, in DragonHandover her) => Keeper?.Invoke(her) == true;
    /// <summary>They press Sneak in every step.</summary>
    internal bool Sneaks { get; set; }

    // ---- the game
    public RideSnapshot? Board(EntityId dragon, EntityId rider) => Clock < 0.3 ? null : Inspect(_id);
    public RideSnapshot Inspect(RideSessionId ride)
    {
        if (Seat == RideStatus.Boarding && Clock > 0.6) Seat = RideStatus.Active;
        return new(_id, new EntityId(7), SaddlePolicy.ModId, Seat, Reason);
    }

    public void LetGo(RideSessionId ride) => Fell = true;
    public double? Ground(WorldPosition place) => Middle.Y + (place.X > Middle.X + 40 ? Hill : 0);

    public PlayerInputSample Keys(EntityId rider)
    {
        var down = _presses != RideKey.None && Clock >= _pressedAt + Line && Clock < _pressedAt + Line + 0.15;
        var first = down && Clock - _step < _pressedAt + Line;
        var keys = DragonRideTests.Sample(_count, down ? _presses : RideKey.None, first);
        return Sneaks ? keys with { Held = keys.Held | PlayerInputButtons.Sneak, Pressed = keys.Pressed | PlayerInputButtons.Sneak } : keys;
    }

    public void Tell(EntityId rider, DragonRideView view)
    {
        Views.Add(view);
        _line.Enqueue(() => Hears(view), Clock + Line);
    }

    /// <summary>The rider's own game.</summary>
    private void Hears(DragonRideView view)
    {
        if (_holding && view.Prompt != 0 && view.Prompt != _shown) Says(new(RideWord.LetsGo), _holding = false);
        if (view.Prompt == 0 || view.Prompt == _shown) return;
        _shown = view.Prompt;
        Says(new(RideWord.Seen, view.Prompt));
        if ((ReactsTo?.Invoke(view.Prompt) ?? Reacts) is not { } reacts || Means(view.Prompt, view.Key) is not (not RideKey.None and var key)) return;
        if (key == RideKey.Hold) _line.Enqueue(() => Says(new(RideWord.Holds), _holding = true), Clock + reacts);
        else (_presses, _pressedAt) = (key, Clock + reacts);

        void Says(DragonRideWord word, bool _ = false) => _line.Enqueue(() => (Instead?.Hears ?? Ride.Hear)(word), Clock + Line);
    }

    public void Shoot(EntityId rider, RideShot shot) => Shots.Add(shot);
    public void Pose(EntityId rider, RidePose pose) => Posed.Add((Clock, pose));
    public void Feels(EntityId rider, RideAnswer answer) { }
    public void Sounds(DragonCue cue)
    {
        if (cue == DragonKinds.Tips) Growls.Add(Clock);
    }
    internal List<double> Growls { get; } = [];
    public void Say(string line) { }
}

public sealed class DragonRideTests
{
    internal static PlayerInputSample Sample(ulong step, RideKey key, bool first, Vector2 stick = default, bool sprint = false)
    {
        var held = (sprint || key is RideKey.Rein or RideKey.Spur ? PlayerInputButtons.Sprint : 0) | (key == RideKey.Beat ? PlayerInputButtons.Jump : 0);
        stick += key switch { RideKey.RollLeft => -Vector2.UnitX, RideKey.RollRight => Vector2.UnitX, RideKey.Rein => -Vector2.UnitY, RideKey.Spur => Vector2.UnitY, _ => default };
        return new(PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Jump | PlayerInputFields.Sprint | PlayerInputFields.Sneak, step, step, stick, Vector3.UnitZ,
            held, first ? held : 0, 0);
    }

    // ------------------------------------------------------------------------------------------------------- the script

    [Fact]
    public void OneSeedIsOneRideAndEveryRideIsMixed()
    {
        HashSet<string> rides = [];
        for (ulong seed = 1; seed <= 200; seed++)
        {
            DragonRideScript one = new(seed), same = new(seed);
            var row = Enumerable.Range(0, 30).Select(i => one[i]).ToList();
            // Asked for in any order.
            Assert.Equal(row[17], same[17]);
            Assert.Equal(row, Enumerable.Range(0, 30).Select(i => same[i]));
            Assert.Contains(row[0], new[] { RideFigure.RollLeft, RideFigure.RollRight, RideFigure.Surge });
            for (var i = 1; i < row.Count; i++) Assert.NotEqual(row[i - 1], row[i]);
            for (var hand = 0; hand < 6; hand++)
            {
                var five = row.GetRange(hand * 5, 5);
                Assert.Single(five, f => f is RideFigure.RollLeft or RideFigure.RollRight);
                Assert.Equal(5, five.Distinct().Count());
                Assert.Equal(7, five.Sum(f => DragonRideScript.Asks(f).Count));
            }
            rides.Add(string.Join(' ', row));
        }
        Assert.True(rides.Count > 190);
    }

    // --------------------------------------------------------------------------------------------------------- the keys

    [Theory]
    [InlineData("RollLeft")]
    [InlineData("RollRight")]
    [InlineData("Rein")]
    [InlineData("Spur")]
    [InlineData("Beat")]
    public void EachKeyCountsOnceWhenItGoesDown(string which)
    {
        var key = Enum.Parse<RideKey>(which);
        var keys = new DragonRideKeys();
        Assert.Equal(RideKey.None, keys.Read(Sample(1, RideKey.None, false), false));
        Assert.Equal(key, keys.Read(Sample(2, key, true), false));
        Assert.Equal(RideKey.None, keys.Read(Sample(3, key, false), false));
        Assert.Equal(RideKey.None, keys.Read(Sample(4, RideKey.None, false), false));
        Assert.Equal(key, keys.Read(Sample(5, key, true), false));
        // What is held already when the ride begins is no key.
        Assert.Equal(RideKey.None, new DragonRideKeys().Read(Sample(9, key, true), false));
    }

    [Fact]
    public void WhoeverFliesWithForwardHeldCanStillAnswerASide()
    {
        var keys = new DragonRideKeys();
        keys.Read(Sample(1, RideKey.None, false, Vector2.UnitY), false);
        // Two keys at once: the game shortens the stick to one length.
        Assert.Equal(RideKey.RollLeft, keys.Read(Sample(2, RideKey.None, false, new(-0.707f, 0.707f)), false));
        Assert.Equal(RideKey.None, keys.Read(Sample(3, RideKey.None, false, Vector2.UnitY), false));
        // Sprint comes on top of a stick that is held, and the other way round.
        Assert.Equal(RideKey.Spur, keys.Read(Sample(4, RideKey.None, false, Vector2.UnitY, sprint: true), false));
        Assert.Equal(RideKey.None, keys.Read(Sample(5, RideKey.None, false, default, sprint: true), false));
        Assert.Equal(RideKey.Rein, keys.Read(Sample(6, RideKey.None, false, -Vector2.UnitY, sprint: true), false));
    }

    [Fact]
    public void InteractComesWithTheRidersOwnGameEvenWhenItsInputIsLate()
    {
        var keys = new DragonRideKeys();
        Assert.Equal(RideKey.Hold, keys.Read(default, true));
        Assert.Equal(RideKey.None, keys.Read(default, true));
        Assert.Equal(RideKey.None, keys.Read(default, false));
        Assert.Equal(RideKey.Hold, keys.Read(default, true));
    }

    /// <summary>"Tame without quick keys": every key is answered for the rider, whatever they press or don't, the whole way with its breaks and its end.</summary>
    [Theory]
    [InlineData(true, false), InlineData(true, true), InlineData(false, false), InlineData(false, true)]
    public void AnsweredForThemSheIsTamedWithoutASlip(bool air, bool wrong)
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var one = new FakeDragonRide(air ? DragonRideRow.Air : DragonRideRow.Ground, seed, ground: !air, answered: true)
            {
                Reacts = wrong ? 0.1 : null,
                Line = 0.05,
                Means = static (_, key) => key == RideKey.RollLeft ? RideKey.RollRight : RideKey.RollLeft,
            }.Fly();
            Assert.Equal((RideEnd.Tamed, 0), (one.Ride.End, one.Ride.Game.Slips));
            // Each key was there to be seen first.
            Assert.All(one.Prompts.Values, prompt => Assert.InRange(prompt.To - prompt.From, 0.2, 3));
        }
    }

    // ------------------------------------------------------------------------------------------------------- the contest

    private static readonly DragonRideEase Plain = DragonRideEase.Of(WildDifficulty.Normal, false);

    private static RideAnswer Answers(DragonRideGame game, RideKey key, double after)
    {
        var prompt = game.Ask(key == RideKey.None ? RideKey.Beat : key);
        game.Seen(prompt.Id);
        for (var t = 0.0; ; t += 0.05)
            if (game.Step(0.05, t >= after && key != RideKey.None ? key : RideKey.None, true) is not RideAnswer.None and var answer) return answer;
    }

    [Theory]
    [InlineData(true, 22, 23)]
    [InlineData(false, 12, 13)]
    public void SheIsTamedAfterAsManyRightKeysAsPlanned(bool air, int least, int most)
    {
        foreach (var share in new[] { 0.1, 0.5, 0.95 })
        {
            var game = new DragonRideGame(air ? DragonRideRow.Air : DragonRideRow.Ground, Plain);
            var rested = 0;
            while (!game.Tamed)
            {
                Assert.Equal(RideAnswer.Right, Answers(game, RideKey.Spur, game.Window * share));
                if (!game.BreakIsDue) continue;
                game.Rests();
                rested++;
            }
            // Quick hands save a few of them, late ones need more.
            Assert.InRange(game.Rights, least * 0.88, most * 1.16);
            if (share == 0.5) Assert.InRange(game.Rights, least, most);
            Assert.Equal((2, 0, 3), (rested, game.Slips, game.Grips));
        }
    }

    [Fact]
    public void TheTimeForAKeyGetsShorter()
    {
        var game = new DragonRideGame(DragonRideRow.Air, Plain);
        Assert.Equal(1.25, game.Window, 6);
        var before = game.Window;
        while (!game.Tamed)
        {
            Answers(game, RideKey.Beat, 0.3);
            Assert.True(game.Window < before);
            before = game.Window;
        }
        Assert.Equal(0.8, game.Window, 6);
        Assert.Equal(1.25 * 1.6, First(WildDifficulty.Normal, true), 6);
        Assert.True(First(WildDifficulty.Easy, false) > 1.6);
        Assert.True(First(WildDifficulty.Hard, false) < 1.25);

        static double First(WildDifficulty hard, bool longer) => new DragonRideGame(DragonRideRow.Air, DragonRideEase.Of(hard, longer)).Window;
    }

    /// <summary>Whoever gets on her a second time goes on at the last break they reached: with all their grips, her strength and the time for a key as they were there.</summary>
    [Theory, InlineData(0, 0.36, 2), InlineData(1, 0.25, 1), InlineData(2, 0.142, 0), InlineData(9, 0.142, 0)]
    public void ASecondRideGoesOnAtTheLastBreak(int reached, double stamina, int breaks)
    {
        var row = DragonRideRow.Ground;
        var game = new DragonRideGame(row, Plain, reached);
        Assert.Equal((stamina, 3, false, Math.Min(reached, 2)), (game.Stamina, game.Grips, game.BreakIsDue, game.Reached));
        Assert.Equal(double.Lerp(row.WindowFirst, row.WindowLast, 1 - stamina / 0.36), game.Window, 9);
        Answers(game, RideKey.None, 0);
        Assert.Equal((stamina, 2), (game.Stamina, game.Grips));
        var rested = 0;
        while (!game.Tamed)
        {
            Assert.Equal(RideAnswer.Right, Answers(game, RideKey.Beat, 0.4));
            if (!game.BreakIsDue) continue;
            // A break that is due as they fall counts as reached.
            Assert.Equal(Math.Min(reached, 2) + ++rested, game.Reached);
            game.Rests();
        }
        Assert.Equal(breaks, rested);
        Assert.InRange(game.Rights, Math.Floor(stamina * 12.5 / 0.36 * 0.85), Math.Ceiling(stamina * 12.5 / 0.36) + 1);

        for (ulong seed = 1; seed <= 6; seed++)
        {
            var ride = new FakeDragonRide(row, seed, ground: true, breaks: reached).Fly();
            Assert.Equal((RideEnd.Tamed, breaks, 1), (ride.Ride.End, ride.Phases.Count(p => p.Phase == DragonRidePhase.Breaks), ride.GivenBack));
            Assert.Contains(DragonRidePhase.Opens, ride.Phases.Select(p => p.Phase));
        }
    }

    /// <summary>Nobody finds one of six keys in less, whatever the numbers say.</summary>
    [Fact]
    public void NoWindowIsShorterThanHandsAre()
    {
        foreach (var row in new[] { DragonRideRow.Air, DragonRideRow.Ground })
            foreach (var ease in new[] { DragonRideEase.Of(WildDifficulty.Hard, false), Plain, Plain with { Windows = 0.4 } })
            {
                var game = new DragonRideGame(row, ease);
                while (!game.Tamed)
                {
                    Assert.True(game.Window >= 0.55);
                    // A normal player's hands find it in that, and nobody loses a grip for a step of the server.
                    Assert.Equal(RideAnswer.Right, Answers(game, RideKey.Rein, 0.55 + 0.1));
                    if (game.BreakIsDue) game.Rests();
                }
            }
    }

    [Fact]
    public void ASlipGivesHerAWholeKeyBackAndOnTheGroundABreakGivesNoGrip()
    {
        var game = new DragonRideGame(DragonRideRow.Ground, Plain);
        Answers(game, RideKey.Beat, 0.3);
        Answers(game, RideKey.Beat, 0.3);
        var left = game.Left;
        Answers(game, RideKey.None, 0);
        Assert.Equal(left + 1, game.Left, 9);
        Assert.Equal(2, game.Grips);
        while (!game.BreakIsDue) Answers(game, RideKey.Beat, 0.3);
        game.Rests();
        Assert.Equal(2, game.Grips);
        // Whoever has it easier loses half a key, and may slip once more.
        foreach (var ease in new[] { DragonRideEase.Of(WildDifficulty.Easy, false), DragonRideEase.Of(WildDifficulty.Normal, true), DragonRideEase.Of(WildDifficulty.Hard, true) })
        {
            game = new(DragonRideRow.Ground, ease);
            Answers(game, RideKey.Beat, 0.3);
            Answers(game, RideKey.Beat, 0.3);
            left = game.Left;
            Answers(game, RideKey.None, 0);
            Assert.Equal(left + 0.5, game.Left, 9);
            Assert.Equal(3, game.Grips);
        }
    }

    [Fact]
    public void ThreeSlipsThrowTheRiderAndABreakGivesOneBack()
    {
        var game = new DragonRideGame(DragonRideRow.Air, Plain);
        Assert.Equal(RideAnswer.Late, Answers(game, RideKey.None, 0));
        // Never more than she began with.
        Assert.Equal((2, 1.0), (game.Grips, game.Stamina));
        while (!game.BreakIsDue) Answers(game, RideKey.Beat, 0.2);
        game.Rests();
        Assert.Equal(3, game.Grips);
        Assert.False(game.BreakIsDue);
        for (var i = 0; i < 3; i++)
        {
            var prompt = game.Ask(RideKey.RollLeft);
            game.Seen(prompt.Id);
            Assert.Equal(RideAnswer.Wrong, game.Step(0.05, RideKey.RollRight, false));
            Assert.True(game.Stamina <= 2 / 3.0 + 1e-9);
        }
        Assert.True(game.Thrown);
        Assert.False(game.BreakIsDue);
    }

    [Fact]
    public void TheTimeBeginsWhenThePromptIsOnTheScreen()
    {
        var game = new DragonRideGame(DragonRideRow.Air, Plain);
        var prompt = game.Ask(RideKey.Beat);
        // Another key before anybody can have read it was meant for something else.
        for (var t = 0.0; t < 0.6; t += 0.05) Assert.Equal(RideAnswer.None, game.Step(0.05, RideKey.RollLeft, false));
        game.Seen(prompt.Id + 1);
        game.Seen(prompt.Id);
        for (var t = 0.0; t < 1.2; t += 0.05) Assert.Equal(RideAnswer.None, game.Step(0.05, RideKey.None, false));
        Assert.Equal(RideAnswer.Right, game.Step(0.05, RideKey.Beat, false));
        // No word at all: it opens by itself.
        game.Ask(RideKey.Beat);
        var takes = 0.0;
        while (game.Step(0.05, RideKey.None, false) == RideAnswer.None) takes += 0.05;
        Assert.InRange(takes, 2.2, 2.45);
    }

    [Fact]
    public void WhoeverHasToHoldOnSlipsWhenTheyLetGo()
    {
        var game = new DragonRideGame(DragonRideRow.Air, Plain);
        Assert.Equal(RideAnswer.Right, Answers(game, RideKey.Hold, 0.3));
        Assert.True(game.MustHold);
        for (var i = 0; i < 40; i++) Assert.Equal(RideAnswer.None, game.Step(0.05, RideKey.None, i % 6 != 0));
        for (var i = 0; i < 7; i++) Assert.Equal(RideAnswer.None, game.Step(0.05, RideKey.None, false));
        Assert.Equal(RideAnswer.LetGo, game.Step(0.05, RideKey.None, false));
        Assert.Equal((2, false), (game.Grips, game.MustHold));
        // The next prompt sets the hand free.
        Answers(game, RideKey.Hold, 0.3);
        game.Ask(RideKey.Rein);
        Assert.Equal((false, RideAnswer.None), (game.MustHold, game.Step(0.5, RideKey.None, false)));
    }

    /// <summary>The key that takes the last of her strength may be the one to hold on with. Nobody holds it any longer then, and she stays tamed.</summary>
    [Fact]
    public void WhoeverLetsGoOfATamedDragonKeepsHer()
    {
        var game = new DragonRideGame(DragonRideRow.Air, Plain);
        while (!game.Tamed) Assert.Equal(RideAnswer.Right, Answers(game, RideKey.Hold, 0.3));
        Assert.False(game.MustHold);
        for (var i = 0; i < 20; i++) Assert.Equal(RideAnswer.None, game.Step(0.05, RideKey.None, false));
        Assert.Equal((true, 0, 3), (game.Tamed, game.Slips, game.Grips));
    }

    // --------------------------------------------------------------------------------------------------- the whole ride

    /// <summary>Her figures as the animator first planned them, so that this doesn't wait for the clips and doesn't change with them.</summary>
    internal static readonly DragonRideClips Planned = new(static name => name switch
    {
        "roll_left" or "roll_right" => Row("beat", 4.3, 0.55, [(0, 0), (0.62f, 3), (2.1f, -4), (3.4f, 5), (4.3f, 0)], [(0, 0), (0.55f, -7), (3.62f, 360)], [(0, 0), (0.7f, 0.8f), (2.4f, -3.5f), (4.3f, -2)], []),
        "stop" => Row("launch", 4.9, 0.65, [(0, 0), (0.65f, 5), (1.8f, 34), (2.7f, 31), (4.6f, 0)], [(0, 0)], [(0, 0), (2, 4), (3.1f, 1.5f), (4.9f, 2.5f)], [(0.6f, 1), (2, 0.35f), (3, 0.38f), (4.9f, 1.15f)]),
        "surge" => Row("beat", 4.3, 0.64, [(0, 0), (0.64f, -6), (1.4f, 2), (3, 2), (4.2f, 0)], [(0, 0)], [(0, 0), (0.7f, -1), (2.4f, 1), (4.3f, 0)], [(0.6f, 1), (2.6f, 1.46f), (4.3f, 1.04f)]),
        "roar_short" => Row("beat", 2.6, 0.88, [(0, 0), (0.4f, 8), (1, -3), (2.5f, 0)], [(0, 0)], [(0, 0), (0.6f, 0.8f), (2.4f, 0)], []),
        "rise" => Row("glide", 5.7, null, [(0, 0), (1.9f, 52), (3.3f, 52), (5.6f, 0)], [(0, 0)], [(0, 0)], [(0, 1), (1.2f, 1.08f), (4, 0.62f), (5.7f, 0.96f)]),
        _ => null,
    });

    private static DragonClipRow Row(string to, double seconds, double? acts, (float, float)[] nose, (float, float)[] inwards, (float, float)[] up, (float, float)[] speed)
    {
        var tenths = Enumerable.Range(0, (int)Math.Round(seconds * 10) + 1).Select(i => i / 10f).ToList();
        return new(false, seconds, 0, [], null, [], null)
        {
            To = to, Acts = acts, Added = [.. tenths.Select(t => new DragonLean(t, Keys(nose, t), Keys(inwards, t), Keys(up, t)))], Speed = speed.Length == 0 ? [] : [.. tenths.Select(t => (t, Keys(speed, t)))],
        };

        // At rest at every key, as the animator's.
        static float Keys((float At, float Is)[] keys, float t)
        {
            var i = Array.FindIndex(keys, k => k.At > t);
            if (i <= 0) return keys[i < 0 ? ^1 : 0].Is;
            var share = (t - keys[i - 1].At) / (keys[i].At - keys[i - 1].At);
            return float.Lerp(keys[i - 1].Is, keys[i].Is, share * share * (3 - 2 * share));
        }
    }

    [Theory]
    [InlineData(1 / 60.0, false)]
    [InlineData(1 / 30.0, false)]
    [InlineData(1 / 20.0, false)]
    [InlineData(1 / 30.0, true)]
    [InlineData(1 / 20.0, true)]
    [InlineData(1 / 15.0, true)]
    public void EveryRideStaysInSightAndSmooth(double step, bool planned)
    {
        System.Collections.Concurrent.ConcurrentBag<string> bad = [];
        // Rides know nothing of each other, and together they take a minute.
        Parallel.For(1, 61, n =>
        {
            var seed = (ulong)n;
            var ride = new FakeDragonRide(DragonRideRow.Air, seed, step, clips: planned ? Planned : null).Fly();
            var told = $"seed {seed}: {ride.Clock:0} s, {ride.Farthest:0} m away ({ride.Where}), {ride.Lowest:0} to {ride.Highest:0} m high, {ride.Turns:0}°/s, {ride.Jolts:0} m/s², {string.Join(' ', ride.Figures)}";
            Assert.True(ride.Ride.End == RideEnd.Tamed, told);
            if (ride.Farthest > DragonNumbers.Sight) bad.Add(told);
            Assert.True(ride.Lowest >= DragonRideNumbers.DiveClear - 2, told);
            Assert.True(ride.Highest > 260 && ride.Highest < DragonNumbers.Height + DragonRideNumbers.ClimbsOver + 10, told);
            // Her own clips lean her; the figures without them only stand in for a clip that is missing.
            Assert.True(ride.Turns <= (planned ? 300 : 330), told);
            Assert.False(ride.Figures.Zip(ride.Figures.SkipLast(1).Skip(1)).Any(pair => DragonRideScript.Alike(pair.First, pair.Second)), told);
            Assert.True(ride.Jolts <= 75, told);
            Assert.InRange(ride.Clock / ride.Slower, 110, 230);
            Assert.InRange(ride.Ride.Game.Rights, 20, 24);
            Assert.Contains(RideFigure.Dive, ride.Figures);
        });
        Assert.True(bad.IsEmpty, string.Join('\n', bad));
    }

    /// <summary>Climbed on where she lay dazed: she goes up with them first, and there it is a ride as every other, only a shorter one.</summary>
    [Theory]
    [InlineData(1 / 60.0, true)]
    [InlineData(1 / 30.0, false)]
    [InlineData(1 / 30.0, true)]
    [InlineData(1 / 20.0, true)]
    [InlineData(1 / 15.0, true)]
    public void FromTheGroundSheCarriesThemUpFirst(double step, bool planned) => Parallel.For(1, 41, n =>
    {
        var ride = new FakeDragonRide(DragonRideRow.Ground, (ulong)n, step, clips: planned ? Planned : null, ground: true).Fly();
        var told = $"seed {n}: {ride.Ride.End}, {ride.Clock:0} s, {ride.Farthest:0} m away ({ride.Where}), {ride.Lowest:0} to {ride.Highest:0} m high, {ride.Turns:0}°/s, {ride.Jolts:0} m/s², {string.Join(' ', ride.Figures)}, {string.Join(' ', ride.Phases.Zip(ride.High, (p, h) => $"{p.Phase} {p.At:0.0} s {h:0} m"))}";
        Assert.True(ride.Phases.Select(p => p.Phase).SequenceEqual([DragonRidePhase.Boards, DragonRidePhase.LiftsOff, DragonRidePhase.Opens, DragonRidePhase.Rides, DragonRidePhase.Breaks, DragonRidePhase.Rides,
            DragonRidePhase.Breaks, DragonRidePhase.Rides, DragonRidePhase.Ends, DragonRidePhase.Glides, DragonRidePhase.Over]), told);
        Assert.True(ride.Ride.End == RideEnd.Tamed, told);
        // Never into the ground she stood on, never out of sight, and high enough for whoever is thrown off at the first key.
        Assert.True(ride.Lowest > DragonNumbers.Turns.Y - 0.3f, $"{ride.Lowest - DragonNumbers.Turns.Y} {told}");
        Assert.True(ride.Farthest <= DragonNumbers.Sight && ride.High[3] > 60, told);
        Assert.True(ride.Turns <= 330 && ride.Jolts <= 75, told);
        Assert.InRange(ride.Clock / ride.Slower, 80, 170);
        // One shot of it all, and the rider climbs on before anything else.
        Assert.Equal((1, 0), (ride.Shots.Count(s => s == RideShot.Climbs), ride.Shots.Count(s => s == RideShot.Opening)));
        Assert.Equal([RidePose.ClimbsOn, RidePose.Wakes, RidePose.Low], ride.Posed.Take(3).Select(p => p.Pose));
        // She lies still until they sit: the climb is made for that. As they sit she notices them.
        var climb = DragonClimb.Beside;
        Assert.InRange((ride.Posed[1].At - ride.Posed[0].At) / ride.Slower, climb.Sits - 0.01, climb.Sits + 0.1);
        Assert.InRange((ride.Played.First(p => p.Clip == HuntClips.DazedOut).At - ride.Posed[0].At) / ride.Slower, climb.Sits - 0.01, climb.Sits + 0.1);
        Assert.Contains(HuntClips.Crouches, ride.Clips);
        // They sit up while she comes to, and are flat on her neck from the moment she gathers herself.
        Assert.Equal(ride.Played.First(p => p.Clip == HuntClips.Crouches).At, ride.Posed[2].At, step / 2);
        Assert.True(ride.Views.TrueForAll(v => v.Prompt == 0 || v.Phase == DragonRidePhase.Rides), told);
    });

    /// <summary>The real game carries an order out a step after it was given, and the rides above are told at once. That makes her dive one to two and a half metres deeper, and her way a little wider.</summary>
    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 30.0)]
    [InlineData(1 / 20.0)]
    [InlineData(1 / 15.0)]
    public void OrdersThatComeAStepLateBringHerNeitherDownNorAway(double step) => Parallel.For(1, 61, n =>
    {
        var ride = new FakeDragonRide(DragonRideRow.Air, (ulong)n, step, clips: Planned) { Behind = true }.Fly();
        var told = $"seed {n}: {ride.Ride.End}, {ride.Farthest:0.0} m away ({ride.Where}), {ride.Lowest:0.0} to {ride.Highest:0} m high";
        Assert.True(ride.Ride.End == RideEnd.Tamed, told);
        Assert.True(ride.Farthest <= DragonNumbers.Sight, told);
        Assert.True(ride.Lowest >= DragonRideNumbers.DiveClear - 5, told);
    });

    /// <summary>
    /// She goes up straight away from where she stood, which is the middle of her circle: a millimetre to the left of that line, and the way to the left was the shorter one. Then she climbed against her circle all the
    /// way up, turned about at the top, and was 104 m out. In the pretend game that was a server of 20 steps a second; in the real one no place is that exact, and it was every other time.
    /// </summary>
    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 30.0)]
    [InlineData(1 / 20.0)]
    [InlineData(1 / 15.0)]
    [InlineData(1 / 10.0)]
    public void FromTheGroundSheTurnsTheWaySheCircles(double step)
    {
        List<string> bad = [];
        foreach (var beside in new[] { -3f, -0.5f, -0.001f, 0, 0.001f, 0.5f, 3 })
            foreach (var turned in new[] { -20f, -5, -0.01f, 0, 0.01f, 5, 20 })
            {
                var way = new DragonWay(DragonNumbers.Height, DragonRideNumbers.Radius);
                var yaw = turned * MathF.PI / 180;
                // As the hunt's way leaves her: 36 m out already, and that high.
                var (at, velocity) = (new Vector3(beside, 36, 36), new Vector3(MathF.Sin(yaw) * 21, 8, MathF.Cos(yaw) * 21));
                way.Rises(velocity, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
                double far = 0, against = 0;
                for (var t = 0.0; t < 40; t += step)
                {
                    velocity = way.Step((float)step, at, null).Velocity;
                    at += velocity * (float)step;
                    var flat = at with { Y = 0 };
                    far = Math.Max(far, flat.Length());
                    // To the right about the middle, seen from above: that is how she circles.
                    if (Vector3.Cross(flat, velocity).Y < 0) against += step;
                }
                if (far > DragonNumbers.Sight - 4 || against > 3 || way.Part != DragonPart.Circle) bad.Add($"{beside} m beside, {turned} degrees: {far:0} m out, {against:0.0} s against her circle, {way.Part}");
            }
        Assert.True(bad.Count == 0, string.Join('\n', bad));
    }

    /// <summary>Her body and her way have to begin together, and the key comes when one can see what she does.</summary>
    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 30.0)]
    [InlineData(1 / 20.0)]
    public void AFigureBeginsWithItsClipWhereABeatEnds(double step)
    {
        HashSet<string> seen = [];
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var ride = new FakeDragonRide(DragonRideRow.Air, seed, step, clips: Planned).Fly();
            Assert.Equal(RideEnd.Tamed, ride.Ride.End);
            foreach (var (figure, at, lasts) in ride.Flown)
            {
                if (Planned.Of(figure) is not { } made) continue;
                seen.Add(made.Clip.Name);
                var i = ride.Played.FindIndex(p => p.Clip == made.Clip && Math.Abs(p.At - at) < 1.5 * step);
                Assert.True(i > 0, $"seed {seed}: {figure} at {at:0.00} s without its clip");
                Assert.InRange(lasts, made.Clip.Seconds - 1.5 * step, made.Clip.Seconds + 1.5 * step);
                // Its end is where the next one begins.
                if (i + 1 < ride.Played.Count) Assert.InRange(ride.Played[i + 1].At - ride.Played[i].At, made.Clip.Seconds - step / 2, made.Clip.Seconds + 2.5 * step);
                // Out of a beat at its end, or out of a clip that ends in one.
                var (before, since) = ride.Played[i - 1];
                Assert.True(DragonClips.After(before) is { Seam: > 0 }, $"{made.Clip.Name} out of {before.Name}");
                var over = before.Loops ? (ride.Played[i].At - since) % before.Seam : ride.Played[i].At - since - before.Seconds;
                Assert.True(over < 1.5 * step || before.Loops && before.Seam - over < step / 2, $"{made.Clip.Name} {over:0.00} s into {before.Name}");
            }
            // The key of a chained figure comes before it, all others at the end of its sign, and that is never gone.
            foreach (var prompt in ride.Prompts.Values.Where(p => !ride.Chained.Contains(p.From)))
                if (ride.Flown.FindLast(f => f.At < prompt.From) is var now && Planned.Of(now.Figure) is { } its) Assert.InRange(prompt.From - now.At, its.Acts * DragonRideNumbers.SignLast, its.Acts + 3.5 * step);
        }
        Assert.Equal(["rise", "roar_short", "roll_left", "roll_right", "stop", "surge"], seen.Append("roar_short").Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AtTheEndSheRisesAndThenLooksBackAtHerRider()
    {
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var ride = new FakeDragonRide(DragonRideRow.Air, seed, clips: Planned).Fly();
            var ends = ride.Looks.Where(l => l.Phase == DragonRidePhase.Ends).ToList();
            Assert.Equal(Planned.Of(RideFigure.Rise)!.Clip.Name, ends[1].Clip.Name);
            var looks = ends.Where(l => l.Looks < 0).ToList();
            // Only when she glides, all the way round for two seconds, and ahead again before the rider has her.
            Assert.All(looks, l => Assert.Equal(DragonClips.Glide, l.Clip));
            Assert.InRange(looks.Count(l => l.Looks < -0.999) / 30.0, 2, 3);
            Assert.InRange(looks[0].At - ends[0].At, 5.7, 6.4);
            Assert.True(looks[^1].Looks > -0.05);
            Assert.All(ride.Looks.Where(l => l.Phase != DragonRidePhase.Ends), l => Assert.Equal(0, l.Looks));
        }
    }

    [Fact]
    public void AWrongKeyJerksHerNeckOnce()
    {
        var ride = new FakeDragonRide(DragonRideRow.Air, 9) { Means = static (id, key) => id == 3 ? key == RideKey.Beat ? RideKey.RollLeft : RideKey.Beat : key }.Fly();
        var jerks = ride.Looks.Where(l => l.Jerks > 0).ToList();
        Assert.InRange(jerks.Count / 30.0, 0.8, 0.95);
        Assert.InRange(jerks[^1].At - jerks[0].At, 0.8, 0.95);
        Assert.True(jerks.Zip(jerks.Skip(1)).All(j => j.Second.Jerks > j.First.Jerks));
        Assert.True(jerks[0].Jerks < 0.07);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BetweenTwoKeysThereIsAlwaysABreath(bool planned)
    {
        var least = double.MaxValue;
        foreach (var ease in new[] { DragonRideEase.Of(WildDifficulty.Hard, false), DragonRideEase.Of(WildDifficulty.Normal, false), DragonRideEase.Of(WildDifficulty.Easy, true) })
            foreach (var reacts in new[] { 0.3, 0.75, 1.3 })
                for (ulong seed = 1; seed <= 6; seed++)
                {
                    var ride = new FakeDragonRide(DragonRideRow.Air, seed, ease: ease, clips: planned ? Planned : null) { Reacts = reacts }.Fly();
                    var prompts = ride.Prompts.OrderBy(p => p.Key).Select(p => p.Value).ToList();
                    foreach (var (one, next) in prompts.Zip(prompts.Skip(1))) least = Math.Min(least, next.From - one.To);
                }
        Assert.True(least >= DragonRideNumbers.Breath - 0.05, $"{least:0.00} s");
    }

    /// <summary>After the last break the next key comes while she still swings out of the figure before: two of them, and three at the very end. Her body knows nothing of it.</summary>
    [Theory]
    [InlineData(1 / 60.0, true, false)]
    [InlineData(1 / 30.0, true, false)]
    [InlineData(1 / 15.0, true, false)]
    [InlineData(1 / 30.0, false, false)]
    [InlineData(1 / 30.0, true, true)]
    [InlineData(1 / 20.0, false, true)]
    public void AtTheEndHerFiguresRunIntoEachOther(double step, bool ground, bool planned)
    {
        System.Collections.Concurrent.ConcurrentBag<string> bad = [];
        var (threes, runs) = (0, 0);
        Parallel.For(1, 31, n =>
        {
            var ride = new FakeDragonRide(ground ? DragonRideRow.Ground : DragonRideRow.Air, (ulong)n, step, clips: planned ? Planned : null, ground: ground) { Reacts = 0.5 }.Fly();
            var told = $"seed {n}: {ride.Ride.End}, keys at {string.Join(' ', ride.Prompts.Values.Select(p => $"{p.From:0.0}{(ride.Chained.Contains(p.From) ? "+" : "")}"))}, {string.Join(' ', ride.Flown.Select(f => $"{f.Figure} {f.At:0.0}"))}";
            var last = ride.Phases.FindLast(p => p.Phase == DragonRidePhase.Breaks).At;
            if (ride.Ride.End != RideEnd.Tamed || ride.Chained.Count < 2 || ride.Chained.Exists(c => c < last)) bad.Add(told);
            foreach (var at in ride.Chained)
            {
                // She growled for it, it comes before its figure, and that begins as the other one ends.
                var (now, next) = (ride.Flown.FindLast(f => f.At < at), ride.Flown.Find(f => f.At >= at));
                if (!ride.Growls.Exists(g => at - g >= DragonRideNumbers.ChainGrowls - 2.5 * step && at - g < 1)) bad.Add($"no growl before {at:0.0}: {told}");
                if (next.Figure is RideFigure.None or RideFigure.Dive || now.Figure == RideFigure.Dive || next.At - at > (DragonRideNumbers.ChainAsks + 0.05) * ride.Slower + 2 * step) bad.Add($"{now.Figure} into {next.Figure} at {at:0.0}: {told}");
                if (next.At - now.At - now.Lasts > (now.Figure == RideFigure.Climb ? 2.1 * ride.Slower : 3 * step)) bad.Add($"{next.At - now.At - now.Lasts:0.00} s between at {at:0.0}: {told}");
            }
            if (ride.Chained.Count > 0 && ride.Chained[^1] >= ride.Prompts.Values.Max(p => p.From)) Interlocked.Increment(ref runs);
            if (ride.Chained.Zip(ride.Chained.Skip(1)).Any(c => c.Second - c.First < 7 * ride.Slower)) Interlocked.Increment(ref threes);
        });
        Assert.True(bad.IsEmpty, string.Join('\n', bad.Take(12)));
        Assert.True(threes >= 24, $"{threes} of 30 rides with three in a row");
        Assert.True(runs >= 26, $"in {runs} of 30 rides she is tamed in the middle of a chain");
    }

    [Theory]
    [InlineData("Easy", false)]
    [InlineData("Easy", true)]
    [InlineData("Normal", true)]
    [InlineData("Hard", true)]
    public void WhoeverHasItEasierIsAskedForOneKeyAtATimeAndSeesAllOfHerSign(string hard, bool longer)
    {
        var ease = DragonRideEase.Of(Enum.Parse<WildDifficulty>(hard), longer);
        for (ulong seed = 1; seed <= 10; seed++)
        {
            var ride = new FakeDragonRide(DragonRideRow.Ground, seed, ease: ease, clips: Planned, ground: true) { Reacts = 1.1 }.Fly();
            Assert.Equal((RideEnd.Tamed, 0, 4), (ride.Ride.End, ride.Ride.Game.Slips, ride.Ride.Game.Grips));
            Assert.Empty(ride.Chained);
            foreach (var prompt in ride.Prompts.Values)
                if (ride.Flown.FindLast(f => f.At < prompt.From) is var now && Planned.Of(now.Figure) is { } its) Assert.InRange(prompt.From - now.At, its.Acts, its.Acts + 3.5 / 30);
        }
    }

    /// <summary>Whoever slips gets the next key only after its figure has shown itself, and what they slipped on comes all the same.</summary>
    [Fact]
    public void ASlipBreaksTheChain()
    {
        var slipped = 0;
        for (ulong seed = 1; seed <= 12; seed++)
        {
            FakeDragonRide? ride = null;
            ride = new(DragonRideRow.Ground, seed, clips: Planned, ground: true) { ReactsTo = id => ride!.Chained.Count == 1 && ride.Prompts[id].From == ride.Chained[0] ? 3 : 0.5 };
            ride.Fly();
            Assert.Equal((RideEnd.Tamed, 1), (ride.Ride.End, ride.Ride.Game.Slips));
            var first = ride.Chained[0];
            var (own, after) = (ride.Flown.Find(f => f.At >= first), ride.Flown.Find(f => f.At > ride.Flown.Find(f => f.At >= first).At));
            Assert.NotEqual(RideFigure.None, own.Figure);
            // The key after the slip is that of a figure one has seen begin.
            var next = ride.Prompts.Values.First(p => p.From > first);
            Assert.True(next.From > after.At, $"seed {seed}: {next.From:0.0} before {after.At:0.0}");
            // They have let go with one hand, so they don't begin the figure's own movement in its middle.
            Assert.DoesNotContain(ride.Posed, p => p.At > own.At + 0.2 && p.At < own.At + own.Lasts - 0.2 && p.Pose is RidePose.LeansLeft or RidePose.LeansRight or RidePose.Braces or RidePose.Surges);
            slipped++;
        }
        Assert.Equal(12, slipped);
    }

    [Fact]
    public void ARollGoesOnceRoundOverItsSideAndWhoeverIsThrownLeavesHerInIt()
    {
        foreach (var clips in new[] { DragonRideClips.Made, Planned })
            foreach (var figure in new[] { RideFigure.RollLeft, RideFigure.RollRight })
            {
                var out_ = new Vector3(0, (float)DragonNumbers.Height, (float)DragonRideNumbers.Radius);
                var way = new DragonRideWay(default, out_, Quaternion.Identity, clips);
                for (var i = 0; i < 60; i++) out_ += way.Step(1 / 30f, out_, null).Velocity / 30;
                way.Begin(figure);
                var (upside, side, last) = (false, 0f, 0f);
                while (way.Figure != RideFigure.None)
                {
                    var order = way.Step(1 / 30f, out_, null);
                    out_ += order.Velocity / 30;
                    if (way.Rolled > 60 && side == 0) side = Vector3.Transform(Vector3.UnitY, Quaternion.Conjugate(Level(order)) * order.Attitude).X;
                    upside |= Vector3.Transform(Vector3.UnitY, order.Attitude).Y < -0.6f;
                    last = way.Rolled;
                }
                Assert.True(upside);
                // Her back goes over to that side: to the right the right wing goes down.
                Assert.Equal(figure == RideFigure.RollRight ? 1 : -1, Math.Sign(side));
                Assert.InRange(last, 355, 361);
            }

        static Quaternion Level(DragonOrder order) => Vector3.Transform(Vector3.UnitZ, order.Attitude) is var ahead ? Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(ahead.X, ahead.Z)) : default;
    }

    /// <summary>What the file has today can be shown: its graph knows each of these clips, and it ends in a loop.</summary>
    [Fact]
    public void WhatIsMadeOfHerFiguresIsInTheGraph()
    {
        using var graph = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks", "dragon.animations.json")));
        var text = graph.RootElement.GetRawText();
        Assert.All(DragonRideClips.Made.All, made =>
        {
            Assert.Contains($"\"{made.Clip.Name}\"", text);
            Assert.NotNull(made.Clip.Ends);
            Assert.NotEmpty(made.Added);
            Assert.InRange(made.Acts, 0.3, 1.2);
        });
    }

    [Fact]
    public void TheRideInTheAirHasItsPartsInOrder()
    {
        var ride = new FakeDragonRide(DragonRideRow.Air, 11).Fly();
        Assert.Equal([DragonRidePhase.Boards, DragonRidePhase.Opens, DragonRidePhase.Rides, DragonRidePhase.Breaks, DragonRidePhase.Rides, DragonRidePhase.Breaks, DragonRidePhase.Rides, DragonRidePhase.Ends, DragonRidePhase.Glides, DragonRidePhase.Over], ride.Phases.Select(p => p.Phase));
        Assert.Equal([RideShot.Opening, RideShot.Follows, RideShot.Break, RideShot.Follows, RideShot.Break, RideShot.Follows, RideShot.End, RideShot.Follows, RideShot.Follows], ride.Shots);
        Assert.Equal((RideEnd.Tamed, 1, true), (ride.Ride.End, ride.GivenBack, ride.Fell));
        Assert.Equal((DragonRidePhase.Over, false), (ride.Views[^1].Phase, ride.Views[^1].Shows));
        // No key is asked for in a cinema shot.
        Assert.All(ride.Views.Where(v => v.Cinema), v => Assert.Equal((0, false), (v.Prompt, v.Holds)));
        Assert.Equal([RideKey.Hold, RideKey.Rein, RideKey.Beat], ride.Views.Where(v => v.Prompt > 0).DistinctBy(v => v.Prompt).Select(v => v.Key).SkipWhile(k => k != RideKey.Hold).Take(3));
        // From up here a dive is a long one: she shuts her wings.
        Assert.Contains(DragonClips.PlungeIn, ride.Clips);
        Assert.Contains(DragonClips.PlungeOut, ride.Clips);
        Assert.Equal(DragonClips.Glide, ride.Clips[^1]);
    }

    [Fact]
    public void FromTheGroundItIsShorter()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var ride = new FakeDragonRide(DragonRideRow.Ground, seed).Fly();
            Assert.Equal(RideEnd.Tamed, ride.Ride.End);
            Assert.Equal(2, ride.Phases.Count(p => p.Phase == DragonRidePhase.Breaks));
            Assert.InRange(ride.Ride.Game.Rights, 11, 14);
            Assert.InRange(ride.Clock, 75, 150);
        }
    }

    [Fact]
    public void WhoeverPressesNothingIsThrownAndSheFliesOff()
    {
        var ride = new FakeDragonRide(DragonRideRow.Air, 5) { Reacts = null }.Fly();
        Assert.Equal((RideEnd.Thrown, 1, true, 3), (ride.Ride.End, ride.GivenBack, ride.Fell, ride.Ride.Game.Slips));
        Assert.Equal(RideShot.Falls, ride.Shots[^1]);
        Assert.InRange(ride.Clock, 15, 60);
        Assert.Null(ride.Rider);
    }

    /// <summary>What the rider does is made for what she does: it begins with that, and never again in the middle of it.</summary>
    [Theory]
    [InlineData(0.45)]
    [InlineData(null)]
    [InlineData(1.55)]
    public void TheRidersPosesGoWithHerFigures(double? reacts)
    {
        const double step = 1 / 30.0;
        var made = new Dictionary<RidePose, RideFigure> { [RidePose.LeansLeft] = RideFigure.RollLeft, [RidePose.LeansRight] = RideFigure.RollRight, [RidePose.Braces] = RideFigure.Stop, [RidePose.Surges] = RideFigure.Surge };
        for (ulong seed = 1; seed <= 8; seed++)
        {
            var ride = new FakeDragonRide(DragonRideRow.Air, seed, step, clips: Planned) { Reacts = reacts }.Fly();
            var told = $"seed {seed}, {ride.Ride.End}: {string.Join(' ', ride.Posed.Select(p => $"{p.Pose} {p.At:0.0}"))}";
            Assert.True(ride.Posed[0].Pose == RidePose.HopsOn && ride.Posed[1].Pose == RidePose.Sits && Math.Abs(ride.Posed[1].At - ride.Posed[0].At - DragonRideNumbers.HopsOn) < 2 * step, told);
            foreach (var (at, pose) in ride.Posed)
                if (made.TryGetValue(pose, out var figure)) Assert.True(ride.Flown.Exists(f => f.Figure == figure && Math.Abs(f.At - at) < 2.5 * step), $"{pose} at {at:0.00}; {told}");
            for (var i = 0; i < ride.Posed.Count - 1; i++)
                if (ride.Posed[i].Pose == RidePose.Slips) Assert.True(ride.Posed[i + 1].Pose == RidePose.Thrown || ride.Posed[i + 1].At - ride.Posed[i].At > DragonRideNumbers.SlipShows - 2 * step, told);
            if (ride.Ride.End == RideEnd.Thrown)
            {
                Assert.True(ride.Posed[^1].Pose == RidePose.Thrown, told);
                Assert.InRange(ride.Clock - ride.Posed[^1].At, DragonRideNumbers.ThrownShows - 2 * step, DragonRideNumbers.ThrownShows + 2 * step);
                continue;
            }
            // The hand goes to her neck as she looks round, and stays there until its clip is over.
            var hand = ride.Posed.FindIndex(p => p.Pose == RidePose.LaysHand);
            Assert.InRange(ride.Posed[hand].At - ride.Looks.First(l => l.Looks < 0).At, -2 * step, 2 * step);
            Assert.True(ride.Posed[hand + 1].Pose == RidePose.Sits && Math.Abs(ride.Posed[hand + 1].At - ride.Posed[hand].At - DragonRideNumbers.LaysHand) < 3 * step, told);
        }
    }

    [Fact]
    public void ALateLineTakesNothingOffTheTime()
    {
        // Each way as long as it takes round half the world, and a rider who needs 0.65 s: the last windows are 0.8 s.
        var ride = new FakeDragonRide(DragonRideRow.Air, 8) { Line = 0.3, Reacts = 0.65 }.Fly();
        Assert.Equal((RideEnd.Tamed, 0), (ride.Ride.End, ride.Ride.Game.Slips));
        Assert.Equal(RideEnd.Thrown, new FakeDragonRide(DragonRideRow.Air, 8) { Line = 0.3, Reacts = 1.9 }.Fly().Ride.End);
    }

    [Fact]
    public void AFewMistakesAreForgiven()
    {
        var ride = new FakeDragonRide(DragonRideRow.Air, 9) { Means = static (id, key) => id is 3 or 9 ? key == RideKey.Beat ? RideKey.RollLeft : RideKey.Beat : key }.Fly();
        Assert.Equal((RideEnd.Tamed, 2), (ride.Ride.End, ride.Ride.Game.Slips));
        Assert.Contains(ride.Views, v => v is { Answer: RideAnswer.Wrong, Answered: 3, Grips: 2 });
    }

    [Fact]
    public void WhateverEndsTheSeatEndsTheRideAndSheIsFree()
    {
        var ride = new FakeDragonRide(DragonRideRow.Air, 5).Fly(20);
        (ride.Seat, ride.Reason) = (RideStatus.Ended, RideReason.Disconnected);
        ride.Fly(1);
        Assert.Equal((RideEnd.Broken, RideReason.Disconnected, 1, false), (ride.Ride.End, ride.Ride.Reason, ride.GivenBack, ride.Fell));

        var lost = new FakeDragonRide(DragonRideRow.Air, 5).Fly(20);
        lost.Lends = false;
        lost.Fly(1);
        // The loan is over already: nothing is left to give back, but the rider must not stay in the air.
        Assert.Equal((RideEnd.Broken, 0, true), (lost.Ride.End, lost.GivenBack, lost.Fell));

        var gone = new FakeDragonRide(DragonRideRow.Air, 5).Fly(20);
        gone.NoBody = true;
        gone.Fly(3);
        Assert.False(gone.Ride.Over);
        gone.Fly(3);
        Assert.Equal((RideEnd.Broken, true), (gone.Ride.End, gone.Fell));
    }

    [Fact]
    public void WhoeverCantSitDownIsToldWhy()
    {
        var ride = new FakeDragonRide(DragonRideRow.Air, 5) { Seat = RideStatus.Refused, Reason = RideReason.OutOfRange }.Fly(5);
        Assert.Equal((RideEnd.NeverSat, RideReason.OutOfRange, 1, false), (ride.Ride.End, ride.Ride.Reason, ride.GivenBack, ride.Fell));
        // Their game waits for her since the command, so it hears that it is over, once and nothing else.
        Assert.Equal([DragonRidePhase.Over], ride.Views.Select(v => v.Phase));
        Assert.Empty(ride.Shots);
    }

    [Fact]
    public void OverAHighHillSheClimbsInsteadOfDiving()
    {
        var hill = new FakeDragonRide(DragonRideRow.Air, 4, hill: 100).Fly();
        Assert.Equal(RideEnd.Tamed, hill.Ride.End);
        Assert.DoesNotContain(RideFigure.Dive, hill.Figures);
        var lower = new FakeDragonRide(DragonRideRow.Air, 4, hill: 40).Fly();
        Assert.Contains(RideFigure.Dive, lower.Figures);
        Assert.True(lower.Lowest >= 40 + DragonRideNumbers.DiveClear - 2, $"{lower.Lowest:0} m");
        // A shorter one, on open wings.
        Assert.Contains(DragonClips.DiveIn, lower.Clips);
        Assert.DoesNotContain(DragonClips.Plunge, lower.Clips);
    }

    [Fact]
    public void TheMessagesComeBackAsTheyWent()
    {
        DragonRideView view = new()
        {
            Phase = DragonRidePhase.Rides, Stamina = 120, Full = 200, Grips = 2, MostGrips = 3, Prompt = 70000, Key = RideKey.Rein, WindowMs = 1600, Holds = true, Answer = RideAnswer.LetGo, Answered = 69999, Cinema = true,
        };
        Assert.Equal(view, Again(view, DragonRideView.Decode));
        Assert.Equal(new DragonRideWord(RideWord.Seen, 70000), Again(new DragonRideWord(RideWord.Seen, 70000), DragonRideWord.Decode));
    }

    private delegate T Decodes<T>(ref NetReader reader);

    private static T Again<T>(T message, Decodes<T> decode) where T : INetMessage<T>
    {
        var writer = new NetWriter();
        message.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        return decode(ref reader);
    }
}
