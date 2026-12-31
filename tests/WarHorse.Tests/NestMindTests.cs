// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class NestMindTests : IDisposable
{
    private readonly IDisposable _both = TwoMounts.Load();
    private readonly FakeBait _field = new() { Meat = true };
    private readonly RisingAir _air = new();
    private readonly NestMind _mind;
    private readonly NestLife _life;
    private WildVisitor _who = new(new EntityId(10), 10, new(0, 0, 2.6));
    private double _yaw;
    private WorldPosition _at;
    private readonly List<(uint State, double For)> _shown = [];
    private readonly NestLedge _place;

    public NestMindTests()
    {
        var mount = Mounts.Find("gryphon")!;
        var mind = new WildMind(new(0, 0, 5, default, mount.Coats[0].Key));
        var walk = new WildWalk(mount);
        _life = mount.Wild!.Nests!;
        _mind = (NestMind)_life.Begins(mind, () => walk, _field, 0);
        _place = new(default, 0, new(0, 0, _life.Setback));
        _mind.AtHome(_place, _air, new EntityId(1));
        Run(1);
    }

    public void Dispose() => _both.Dispose();

    private void Run(double seconds)
    {
        for (var i = 0; i < seconds * 30; i++)
        {
            _field.Feeding?.Step(1.0 / 30);
            if (_mind.Step(1.0 / 30, _at, _yaw, [_who], true) is not { } step) continue;
            _yaw = step.Yaw;
            var before = _shown.Count > 0 && _shown[^1].State == step.Shows ? _shown[^1].For : -1;
            if (before >= 0) _shown.RemoveAt(_shown.Count - 1);
            _shown.Add((step.Shows, Math.Max(0, before) + 1.0 / 30));
        }
    }

    private static readonly double Step = 1.5 / 30;
    private void Shows(params (WildAct Act, double? For)[] acts)
    {
        Assert.Equal(acts.Select(act => act.Act.Id), _shown.Select(one => one.State));
        foreach (var ((act, lasts), (_, shown)) in acts.Zip(_shown))
            if (lasts is { } seconds) Assert.True(Math.Abs(seconds - shown) <= Step, $"{act.Name} shows for {shown:0.00} s and not {seconds:0.00}");
    }

    /// <summary>Until it holds its shoulder down for whoever fed it.</summary>
    private void Invites()
    {
        Lay();
        _who = _who with { At = new(0, 0, -6) };
        for (var i = 0; i < 30 && _mind.Guide(10)?.Line != "wild/nest-side"; i++) Run(1);
        Assert.Equal("wild/nest-side", _mind.Guide(10)?.Line);
    }

    private void Lay()
    {
        Assert.Equal(("prompt/lay-meat", _who.Entity), _mind.Offer([_who]));
        _mind.Accepts(_who);
        Run(2);
        Assert.Single(_field.There);
        Assert.Equal(_who.Id, _mind.Keeps);
        Assert.Equal(1, _field.Feeding!.Started);
        Assert.Null(_mind.Offer([_who]));
    }

    [Fact]
    public void ItWaitsForRoomAndAnEmptyHandThenOffersOnlyTheLowShoulder()
    {
        Lay();
        Run(9);
        Assert.Equal("wild/nest-back", _mind.Guide(10)?.Line);
        _who = _who with { At = new(0, 0, -6), Armed = true };
        Run(12);
        Assert.Equal("wild/nest-away", _mind.Guide(10)?.Line);
        _who = _who with { Armed = false };
        Run(4);
        Assert.Equal("wild/nest-eat", _mind.Guide(10)?.Line);
        _who = _who with { At = new(0, 0, -3) };
        Run(1);
        Assert.Equal("wild/nest-back", _mind.Guide(10)?.Line);
        _who = _who with { At = new(0, 0, -6) };
        Run(12);
        Assert.Empty(_field.There);
        Assert.InRange(_yaw, -100, -76);
        Assert.Equal("wild/nest-side", _mind.Guide(10)?.Line);
        Assert.Null(_mind.Guide(11));
        _who = _who with { At = new(0, 0, 1.7) };
        Assert.Null(_mind.Offer([_who]));
        _who = _who with { At = new(0, 0, -1.7) };
        var other = _who with { Id = 11, Entity = new(11) };
        Assert.Null(_mind.Offer([other]));
        _mind.Accepts(other);
        Assert.Empty(_field.GotOn);
        Assert.Equal(("prompt/get-on", _who.Entity), _mind.Offer([other, _who]));
        _mind.Accepts(_who);
        Assert.Equal(_who, Assert.Single(_field.GotOn));
        _mind.Rode(WildRideEnd.Never, _who.Id);
        Assert.NotNull(_mind.Offer([_who]));
    }

    [Fact]
    public void EachClipGoesOnFromTheLastPictureOfTheOneBefore()
    {
        _mind.Accepts(_who);
        _shown.Clear();
        Run(6);
        _who = _who with { At = new(0, 0, -6) };
        Run(6.5);
        // Covered as the meat lies there, then all of the folding, one round of eating, and not a moment of lying down between.
        Shows((_life.Covers, _life.Covers.Seconds), (_life.Guards, null), (_life.Folds, _life.Folds.Seconds), (_life.Eating, null));
        Assert.Equal(_life.Eating.Seconds, _life.Chews);
        Assert.True(_life.Meal.Gives >= _life.Covers.Seconds);
        // It holds its shoulder down for whole rounds: it comes up from the picture in which that clip begins.
        Assert.Equal(0, Math.IEEERemainder(_life.Invites, _life.Dips.Seconds), 1e-6);
    }

    [Fact]
    public void AfterAWalkItLiesDownAndDoesNotJustDrop()
    {
        // It has lain there before anybody came.
        Shows((_life.Rests, null));
        _at = new(0, 0, -2);
        Run(0.2);
        _at = default;
        _shown.Clear();
        Run(6);
        Shows((_life.Settles!, _life.Settles!.Seconds), (_life.Rests, null));
        Assert.Equal(4.2, _life.Settles.Seconds);
    }

    [Theory]
    [InlineData("waits too long")]
    [InlineData("walks away")]
    public void NobodyGetsOnAndItRaisesItsShoulderAndStaysThere(string why)
    {
        Invites();
        _shown.Clear();
        if (why == "walks away")
        {
            _who = _who with { At = new(0, 0, -life()) };
            Run(0.1);
            Assert.Equal(0u, _mind.Keeps);
            Assert.Equal(0, _mind.Trust(11));
        }
        else Run(_life.Invites);
        Run(8);
        // It lies there as it came down, and doesn't get up only to turn round.
        Assert.Equal([_life.Raises.Id, _life.Rests.Id], _shown.SkipWhile(one => one.State == _life.Dips.Id).Select(one => one.State));
        Assert.InRange(_shown[^2].For, _life.Raises.Seconds - Step, _life.Raises.Seconds + Step);
        Assert.InRange(_yaw, -100, -76);
        // And somebody may bring it more, before its nose as before.
        var ahead = Flat.Of(_at).Along(_yaw, 2.6);
        _who = _who with { At = new(ahead.X, 0, ahead.Z) };
        Run(1);
        Assert.Equal(("prompt/lay-meat", _who.Entity), _mind.Offer([_who]));

        double life() => _life.Leaves + 2;
    }

    [Fact]
    public void NoMeatNoOfferAndNoColumnOrMealStaysAfterItLeaves()
    {
        _field.Meat = false;
        Assert.Null(_mind.Offer([_who]));
        _field.Meat = true;
        Lay();
        var column = _place.Over(_life.Current);
        Assert.Equal(_life.Strength, _air.LiftAt(column));
        _mind.AtHome(_place, _air, new EntityId(1));
        _mind.Ends();
        _mind.Ends();
        Assert.Empty(_field.There);
        Assert.Equal(0, _air.LiftAt(column));
    }

    [Fact]
    public void LosingTheFeederDuringTheOfferReleasesTheirMeal()
    {
        _mind.Accepts(_who);
        Run(0.5);
        _who = _who with { Up = false };
        Run(1);
        Assert.Equal(0u, _mind.Keeps);
        Assert.False(_field.Feeding!.Gave);
        Assert.Equal(1, _field.Feeding.Ended);
        Assert.Empty(_field.There);
    }
}
