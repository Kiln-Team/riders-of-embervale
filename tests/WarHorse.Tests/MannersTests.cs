// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What the horse does of itself, and that it stops at once when it is needed.</summary>
public sealed class MannersTests
{
    private static readonly EntityId Horse = new(2048), Player = new(16);
    private const double Step = 1 / 30.0;

    private readonly FakeWorld _world = new();
    private HorseManners _manners;
    private readonly HorseBody _body = new(Horse, new CharacterKey(5, Guid.NewGuid()), new PetId(Guid.NewGuid()), "bay");
    private ulong _step;
    private double _z;

    public MannersTests()
    {
        _world.Places[Horse] = new(0, 0, 0);
        _manners = new HorseManners(_world, new Random(7));
        _manners.Add(_body);
    }

    private IEnumerable<string> Done => _world.Manners.Select(m => m.Name);
    private bool Doing => _world.Manners is [.., var last] && !last.Clip.Disposed;

    private void Go(double seconds, double speed = 0)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += Step)
        {
            _world.Places[Horse] = new(0, 0, _z += speed * Step);
            _manners.Tick(new SaddleTick(++_step, Step));
        }
    }

    /// <summary>A clip on the body takes its legs: one that stops out of a run only runs out.</summary>
    [Fact]
    public void OutOfARunItJustStands()
    {
        Go(2, 7.5);
        Go(1);
        Assert.Empty(_world.Manners);
    }

    [Fact]
    public void AfterALongGallopItBlowsHardUntilItMoves()
    {
        Go(HorseManners.WindedAfter + 1, 12);
        Go(2);
        Assert.Equal(["idle_winded"], Done);
        Assert.True(Doing);
        Go(0.5, 2.4);
        Assert.False(Doing);
        // It has its breath back.
        Go(3);
        Assert.Single(_world.Manners);
    }

    /// <summary>Kiln lets no body jump while a clip runs on it, and this one lasts eight seconds: the jump key would do nothing.</summary>
    [Fact]
    public void ItBlowsHardOnceItsRiderIsOff()
    {
        _world.Riders[Horse] = Player;
        Go(HorseManners.WindedAfter + 1, 12);
        Go(3);
        Assert.Empty(Done);
        Assert.False(Doing);
        _world.Riders.Remove(Horse);
        Go(HorseManners.ListensFor + 0.1);
        Assert.Equal(["idle_winded"], Done);
        Assert.True(Doing);
        _world.Riders[Horse] = Player;
        Go(Step);
        Assert.False(Doing);
    }

    [Fact]
    public void LeftAloneItLooksAboutAndGrazes()
    {
        Go(HorseManners.IdleLeast - 1);
        Assert.Empty(_world.Manners);
        Go(300);
        Assert.InRange(_world.Manners.Count, 300 / (HorseManners.IdleMost + 11), 300 / HorseManners.IdleLeast);
        Assert.Equal(["idle_graze", "idle_look"], Done.Distinct().Order());
        Assert.All(_world.Manners, m => Assert.Equal(HorseClips.OfItself, m.Priority));
    }

    [Theory]
    [InlineData("ridden")]
    [InlineData("fight")]
    [InlineData("walks")]
    [InlineData("gone")]
    [InlineData("home")]
    [InlineData("reset")]
    public void WhateverComesUpEndsIt(string what)
    {
        for (var i = 0; i < 4000 && !Doing; i++) Go(Step);
        Assert.True(Doing);
        if (what == "ridden") _world.Riders[Horse] = Player;
        if (what == "fight") _world.Fighting = true;
        if (what == "gone") _world.Gone.Add(Horse);
        if (what == "home") _manners.Remove(_body);
        if (what == "reset") _manners.Reset();
        Go(0.3, what == "walks" ? 2.4 : 0);
        Assert.False(Doing);
        Go(60, what == "walks" ? 2.4 : 0);
        Assert.Single(_world.Manners);
    }

    /// <summary>Kiln hands a body over (to an order, to a rider) only once its action has ended, and after five seconds of waiting gives
    /// up and replaces the body. It grazes for ten.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AskedForSomethingItStopsAtOnceAndWaitsForIt(bool byThisMod)
    {
        for (var i = 0; i < 4000 && !Doing; i++) Go(Step);
        Assert.True(Doing);
        if (byThisMod) _manners.Attend(Horse);
        else _world.CurrentOrder = PetOrder.Stay;  // Kiln's own commands, or another mod
        if (!byThisMod) Go(Step);
        Assert.False(Doing);
        Go(60);
        Assert.True(_world.Manners.Count > 1);
    }

    [Fact]
    public void ItBlowsHardOnlyWhenNobodyWaitsForItsBody()
    {
        _world.Riders[Horse] = Player;
        Go(HorseManners.WindedAfter + 1, 12);
        Go(2);
        _world.Riders.Remove(Horse);
        _manners.Attend(Horse);
        Go(HorseManners.ListensFor - 0.1);
        Assert.Empty(Done);
        Go(0.2);
        Assert.Equal(["idle_winded"], Done);
    }

    /// <summary>Its rider gallops up to a wolf and jumps off: the game's AI can't strike while the eight seconds of blowing run on the body.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutOfBreathItStillFights(bool blowsAlready)
    {
        Go(HorseManners.WindedAfter + 1, 12);
        if (blowsAlready) Go(1);
        Assert.Equal(blowsAlready, Done.Contains("idle_winded"));
        _world.Fighting = true;
        Go(Step);
        Assert.False(Doing && Done.Last() == "idle_winded");
        Go(3);
        Assert.Equal(blowsAlready ? 1 : 0, _world.Manners.Count);
    }

    /// <summary>The foe is dead, the horse is still in the middle of its blow, and Kiln waits for the end of that to have it follow again.</summary>
    [Theory]
    [InlineData(40, 0)]
    [InlineData(0, 12)]
    public void AfterAFightItsLastBlowEndsBeforeItDoesAnythingOfItself(double stood, double ran)
    {
        if (ran > 0) Go(HorseManners.WindedAfter + 1, ran);
        _world.Fighting = true;
        Go(1.5 + stood);
        var before = _world.Manners.Count;
        _world.Fighting = false;
        Go(HorseClips.Seconds(HorseClips.Rear) + 0.5);
        Assert.Equal(before, _world.Manners.Count);
        Go(60);
        Assert.True(_world.Manners.Count > before);
    }

    /// <summary>A rider who never got to sit still had the body for a moment.</summary>
    [Fact]
    public void WhateverEndsARideKilnGetsTheBodyBackFirst()
    {
        Go(HorseManners.WindedAfter + 1, 12);
        _world.Riders[Horse] = Player;
        Go(3);
        _world.Riders.Remove(Horse);
        Go(HorseManners.ListensFor - 0.1);
        Assert.Empty(Done);
        Go(0.2);
        Assert.Equal(["idle_winded"], Done);
    }

    [Fact]
    public void AnOrderStartsItsLeisureAnew()
    {
        for (var i = 0; i < 4000 && !Doing; i++) Go(Step);
        var first = _step * Step;
        SetUpAnother();
        Go(first - 0.5);
        _manners.Attend(Horse);
        Go(HorseManners.IdleLeast - 1);
        Assert.Empty(_world.Manners);

        void SetUpAnother()
        {
            _world.Manners.Clear();
            _manners.Reset();
            _manners = new HorseManners(_world, new Random(7));
            _manners.Add(_body);
        }
    }

    [Fact]
    public void GettingUpIsNotCutShort()
    {
        _manners.Rise(_body);
        Go(0.5);
        _manners.Attend(Horse);
        Assert.True(Doing && _manners.IsRising(Horse));
    }

    [Fact]
    public void GettingUpWaitsForItsBodyAndNeverForAClipThatIsMissing()
    {
        _world.ClipsWork = false;
        _manners.Rise(_body);
        Go(0.5);
        Assert.True(_manners.IsRising(Horse));
        _world.ClipsWork = true;
        Go(HorseClips.Seconds(HorseClips.Rise) - 0.1);
        Assert.Equal(["rise"], Done);
        Assert.True(Doing);
        Go(0.2);
        Assert.False(_manners.IsRising(Horse) || Doing);

        _world.ClipsWork = false;
        _manners.Rise(_body);
        Go(1.2);
        Assert.False(_manners.IsRising(Horse));
        Assert.Single(_world.Manners);
    }
}
