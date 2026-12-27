// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What plays on a horse in armour on one player's screen, and how strong (<see cref="ArmorShow"/>, with the real rows).</summary>
public sealed partial class ArmorShowTests : IShowPlayer
{
    private static readonly EntityId Horse = new(2048), Second = new(2049);
    private const double Frame = 1.0 / 30;

    private sealed class Playing(EntityId on, ArmorRow row)
    {
        internal readonly EntityId On = on;
        internal readonly ArmorRow Row = row;
        internal ShowWord Word;
        internal int Told;
        internal readonly List<(int Count, double At)> Alive = [];
    }

    private readonly Dictionary<uint, Playing> _playing = [];
    private readonly Dictionary<EntityId, double> _speeds = new() { [Horse] = 0, [Second] = 0 };
    private readonly Dictionary<EntityId, double> _places = [];
    private readonly Dictionary<EntityId, HorseBearing?> _bears = [];
    private readonly ArmorShow _show;
    private EffectsAmount _amount = EffectsAmount.Full;
    private bool _mute;
    private int _asked;
    private uint _next;
    private double _now = 100;

    public ArmorShowTests() => _show = new ArmorShow(this, ArmorRows.Made, () => _amount);

    EntityTransform? IShowPlayer.Where(EntityId horse) =>
        _speeds.ContainsKey(horse) ? new EntityTransform(new(1000, 50, _places.GetValueOrDefault(horse)), Quaternion.Identity, Vector3.One) : null;
    HorseBearing? IShowPlayer.Bears(EntityId horse) => _bears.GetValueOrDefault(horse, HorseBearing.Ground);
    double IShowPlayer.Metres(EntityId horse) => 0;
    void IShowPlayer.Once(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word) { }
    void IShowPlayer.Post(Action step) => _show.Step(_now);
    VfxHandle IShowPlayer.Begin(EntityId horse, ArmorRow row, ShowWord word)
    {
        _asked++;
        if (_mute) return VfxHandle.None;
        _playing[++_next] = new(horse, row) { Word = word };
        return new(_next);
    }
    bool IShowPlayer.Plays(VfxHandle effect) => _playing.ContainsKey(effect.Value);
    void IShowPlayer.Tell(VfxHandle effect, ShowWord word)
    {
        if (!_playing.TryGetValue(effect.Value, out var it)) return;
        (it.Word, it.Told) = (word, it.Told + 1);
    }
    void IShowPlayer.Alive(VfxHandle effect, int count)
    {
        if (_playing.TryGetValue(effect.Value, out var it)) it.Alive.Add((count, _now));
    }
    void IShowPlayer.End(VfxHandle effect) => Assert.True(_playing.Remove(effect.Value), "ended twice");

    private void Run(double seconds, Action? each = null)
    {
        for (var i = 0; i < Math.Round(seconds / Frame); i++)
        {
            _now += Frame;
            foreach (var (horse, speed) in _speeds) _places[horse] = _places.GetValueOrDefault(horse) + speed * Frame;
            _show.Tick(Frame);
            each?.Invoke();
        }
    }

    private string[] Looks(EntityId horse) => [.. _playing.Values.Where(p => p.On == horse).Select(p => p.Row.Look).Order()];
    private Playing The(string look) => Assert.Single(_playing.Values, p => p.Row.Look == look);
    private static double Rate(string look) => ArmorRowsTests.RateOf(look);

    [Fact]
    public void ItGoesByWhatIsDrawnAndByNothingElse()
    {
        Run(1);
        Assert.Empty(_playing);
        _show.Wears(Horse, "t5", false);
        _show.Wears(Second, "t7", false);
        Run(Frame);
        Assert.Equal(["armor-glow-near", "armor-mist"], Looks(Horse));
        Assert.Equal(["armor-embers", "armor-glow-wide"], Looks(Second));

        // Another armour: the old one's are gone in the same step.
        _show.Wears(Horse, "t6", false);
        Run(Frame);
        Assert.Equal(["armor-feathers"], Looks(Horse));
        _show.Wears(Horse, null, false);
        Run(Frame);
        Assert.Empty(Looks(Horse));
        Assert.Equal(2, _playing.Count);
        _show.End();
        Assert.Empty(_playing);
    }

    [Fact]
    public void AnArmourWithoutEffectsCostsNothing()
    {
        foreach (var armor in new[] { "t1", "t3", "t4-violet", "from-the-future" }) _show.Wears(Horse, armor, false);
        Run(1);
        Assert.Equal(0, _asked);
    }

    /// <summary>The wound of the fifth one: two seconds up and three down, never dark, and the mist gets denser with it.</summary>
    [Fact]
    public void ALightBreathes()
    {
        _show.Wears(Horse, "t5", false);
        var (light, mist) = (new List<double>(), new List<double>());
        Run(20, () => { light.Add(The("armor-glow-near").Word.Brightness); mist.Add(The("armor-mist").Word.Count); });
        Assert.Equal(0.35, light.Min(), 0.01);
        Assert.Equal(1, light.Max(), 0.01);
        Assert.Equal(0.75, mist.Min(), 0.01);
        Assert.Equal(light.IndexOf(light.Max()), (double)mist.IndexOf(mist.Max()), 3.0);
        // No step that anybody could see, and the same again after five seconds.
        Assert.All(light.Zip(light.Skip(1)), pair => Assert.InRange(Math.Abs(pair.First - pair.Second), 0, 0.04));
        Assert.All(light.Zip(light.Skip(150)), pair => Assert.Equal(pair.First, pair.Second, 0.05));
        var (up, down) = (light.Zip(light.Skip(1)).Count(p => p.Second > p.First), light.Zip(light.Skip(1)).Count(p => p.Second < p.First));
        Assert.Equal(2.0 / 3, (double)up / down, 0.1);
        Assert.All(_playing.Values, p => Assert.Equal(p.Row.Drives == Drives.Count ? 1 : p.Word.Count, p.Row.Drives == Drives.Count ? p.Word.Brightness : 1));
    }

    [Fact]
    public void AHeartBeatsFasterAtAGallop()
    {
        _show.Wears(Horse, "t7", false);
        int Tops(double seconds)
        {
            var light = new List<double>();
            Run(seconds, () => light.Add(The("armor-glow-wide").Word.Brightness));
            return Enumerable.Range(1, light.Count - 2).Count(i => light[i] > 0.9 && light[i] >= light[i - 1] && light[i] > light[i + 1]);
        }
        Assert.InRange(Tops(35), 9, 11);            // 3.5 s for one
        _speeds[Horse] = 10;
        Run(4);
        Assert.InRange(Tops(24), 19, 21);           // 1.2 s
    }

    [Fact]
    public void TwoHorsesSideBySideDontBreatheAsOne()
    {
        _show.Wears(Horse, "t7", false);
        _show.Wears(Second, "t7", false);
        Run(Frame);
        var two = _playing.Values.Where(p => p.Row.Look == "armor-glow-wide").Select(p => p.Word.Brightness).ToArray();
        Assert.True(Math.Abs(two[0] - two[1]) > 0.05, $"{two[0]} and {two[1]}");
    }

    [Theory]
    [InlineData("t7", "armor-embers", 0, 8)]
    [InlineData("t7", "armor-embers", 1.8, 8)]
    [InlineData("t7", "armor-embers", 5, 20)]
    [InlineData("t7", "armor-embers", 7.5, 40)]
    [InlineData("t7", "armor-embers", 11, 70)]
    [InlineData("t6", "armor-feathers", 0, 0)]
    [InlineData("t6", "armor-feathers", 1.8, 0.25)]
    [InlineData("t6", "armor-feathers", 5, 1)]
    [InlineData("t6", "armor-feathers", 11, 4)]
    public void HowMuchComesOffGoesByTheGait(string armor, string look, double speed, double aSecond)
    {
        _speeds[Horse] = speed;
        _show.Wears(Horse, armor, false);
        Run(2);
        Assert.Equal(aSecond, The(look).Word.Count * Rate(look), 0.01);
        Assert.Equal(1, The(look).Word.Brightness);
    }

    [Fact]
    public void ALandingShakesEightFeathersOff()
    {
        _show.Wears(Horse, "t6", false);
        Run(1);
        foreach (var moment in new[] { ArmorMoment.Land, ArmorMoment.Kick })
        {
            _show.Happens(Horse, moment);
            double thrown = 0;
            Run(1, () => thrown += The("armor-feathers").Word.Count * Rate("armor-feathers") * Frame);
            Assert.InRange(thrown, 6, 10);
        }
        _show.Happens(Horse, ArmorMoment.Snort);
        Run(Frame);
        Assert.Equal(0, The("armor-feathers").Word.Count);
    }

    [Fact]
    public void TheServersAmountOfEffectsCounts()
    {
        _speeds[Horse] = 11;
        _show.Wears(Horse, "t7", false);
        Run(2);
        _amount = EffectsAmount.Reduced;
        Run(8, () => Assert.InRange(The("armor-glow-wide").Word.Brightness, 0.17, 0.5));
        Assert.Equal(35, The("armor-embers").Word.Count * Rate("armor-embers"), 0.01);
        Assert.Equal(0.5, The("armor-embers").Word.Brightness);
        _amount = EffectsAmount.Off;
        Run(1);
        Assert.Empty(_playing);
        _amount = EffectsAmount.Full;
        Run(Frame);
        Assert.Equal(2, _playing.Count);
    }

    [Fact]
    public void AFallenHorseHasNoneUntilItIsUpAgain()
    {
        _show.Wears(Horse, "t5", false);
        Run(1);
        _show.Happens(Horse, ArmorMoment.Fell);
        Run(5);
        Assert.Empty(_playing);
        _show.Happens(Horse, ArmorMoment.Rose);
        Run(Frame);
        Assert.Equal(2, _playing.Count);
        // It is another body that gets up, or one that came from home: nobody has to say that it stands.
        _show.Happens(Horse, ArmorMoment.Fell);
        Run(1);
        _show.Wears(Horse, null, false);
        _show.Wears(Horse, "t5", false);
        Run(Frame);
        Assert.Equal(2, _playing.Count);
    }

    /// <summary>The body that is laid where a horse fell is another one: this screen draws it in the armour and has heard no fall of it. Not for one frame there is a light on it.</summary>
    [Theory]
    [InlineData("t5", false)]
    [InlineData("l1", false)]
    [InlineData("l4", true)]
    public void ABodyThatLiesThereShowsNothingFromTheFirstFrameOn(string armor, bool wings)
    {
        _bears[Horse] = null;                       // it is there, and wasn't drawn yet
        _show.Wears(Horse, armor, wings);
        Run(0.2);
        Assert.Equal(0, _asked);
        _bears[Horse] = HorseBearing.Lies;
        Run(3);
        Assert.Equal(0, _asked);
        _bears[Horse] = HorseBearing.Ground;
        Run(Frame);
        Assert.NotEmpty(_playing);
        _bears[Horse] = HorseBearing.Lies;
        Run(Frame);
        Assert.Empty(_playing);
    }

    /// <summary>
    /// A glow that is held where its effect is would hang in the air as long as its block lets it live once the effect is stopped or its horse is gone: the heart of
    /// the first legendary one an hour. It is there only as long as somebody counts for it (shaders/held.hlsl fades it 0.3 s after the last count).
    /// </summary>
    [Fact]
    public void AHeldGlowIsCountedForAndNothingElseIs()
    {
        _show.Wears(Horse, "l1", false);
        _show.Wears(Second, "l4", false);
        Run(5);
        Assert.Equal(["l1-flank", "l1-flank", "l1-heart", "l4-breath"], _playing.Values.Where(p => p.Row.Held).Select(p => p.Row.Look).Order());
        foreach (var one in _playing.Values)
        {
            if (!one.Row.Held)
            {
                Assert.Empty(one.Alive);
                continue;
            }
            Assert.InRange(one.Alive.Count, 30, 50);
            Assert.Equal(2, one.Alive[0].Count);            // it began with 1
            Assert.All(one.Alive.Zip(one.Alive.Skip(1)), two => Assert.Equal((two.First.Count % 4 + 1, true), (two.Second.Count, two.Second.At - two.First.At is > 0.09 and < 0.2)));
        }
        var heart = The("l1-heart");
        _show.Happens(Horse, ArmorMoment.Fell);
        Run(1);
        var counted = heart.Alive.Count;
        Run(1);
        Assert.Equal(counted, heart.Alive.Count);
        Assert.DoesNotContain(heart, _playing.Values);
    }

    /// <summary>A game that stood still for a moment goes on with the same glow; after longer the shader has put it out for good, and it needs a new one.</summary>
    [Fact]
    public void AfterALongHaltAHeldGlowIsBegunAnew()
    {
        _show.Wears(Horse, "l1", false);
        Run(1);
        var heart = The("l1-heart");
        _now += ArmorShow.Lost - 0.5;
        Run(0.2);
        Assert.Same(heart, The("l1-heart"));
        _now += ArmorShow.Lost + 0.5;
        Run(Frame);
        Assert.NotSame(heart, The("l1-heart"));
        Assert.Single(_playing.Values, p => p.Row.Look == "l1-motes");
    }

    /// <summary>The mod goes in the moment in which a horse has changed: what the old one had on ends too.</summary>
    [Fact]
    public void TheEndTakesWhatWasJustTakenOff()
    {
        _show.Wears(Horse, "l1", false);
        Run(1);
        _show.Wears(Horse, "t5", false);
        _show.End();
        Assert.Empty(_playing);
    }

    /// <summary>An effect the game took away is begun again; one that it can't play isn't asked for at every step.</summary>
    [Fact]
    public void WhatTheGameTakesAwayComesBackAndWhatItCantPlayIsSeldomAskedFor()
    {
        _show.Wears(Horse, "t6", false);
        Run(1);
        _playing.Clear();
        Run(2 * ArmorShow.Again);
        Assert.Single(_playing);

        _show.Wears(Horse, null, false);
        Run(1);
        (_mute, _asked) = (true, 0);
        _show.Wears(Horse, "t6", false);
        Run(10);
        Assert.InRange(_asked, 4, 6);
        _mute = false;
        Run(ArmorShow.Again + Frame);
        Assert.Single(_playing);
    }

    [Fact]
    public void WhatDoesntChangeIsntTold()
    {
        _show.Wears(Horse, "t6", false);
        Run(10);
        Assert.Equal(0, The("armor-feathers").Told);
        _speeds[Horse] = 11;
        Run(5);
        Assert.InRange(The("armor-feathers").Told, 1, 4);           // it goes through the gaits in between
    }

    [Fact]
    public void TheHorseWithWingsHasItsOwnPlaces()
    {
        foreach (var armor in new[] { "t5", "t6", "t7" })
        {
            _show.Wears(Horse, armor, true);
            Run(Frame);
            Assert.NotEmpty(_playing);
            Assert.All(_playing.Values, p => Assert.NotEqual(false, p.Row.Wings));
            _show.Wears(Horse, armor, false);
            Run(Frame);
            Assert.All(_playing.Values, p => Assert.NotEqual(true, p.Row.Wings));
        }
        // The embers of the seventh come off its croup there, for its own wings are where the horse's burn.
        _show.Wears(Horse, "t7", true);
        Run(Frame);
        Assert.Equal(["armor-embers-croup", "armor-glow-wide"], Looks(Horse));
    }

    /// <summary>For the legendary ones: something that comes with the speed.</summary>
    [Fact]
    public void ARowCanGrowWithTheSpeed()
    {
        var show = new ArmorShow(this, [new("l2", "l2-wake", Slot.Pelvis, default, Quaternion.Identity) { Speed = (4, 9), Drives = Drives.Count }], () => _amount);
        show.Wears(Horse, "l2", false);
        double At(double speed)
        {
            _speeds[Horse] = speed;
            for (var i = 0; i < 30; i++)
            {
                _now += Frame;
                _places[Horse] = _places.GetValueOrDefault(Horse) + speed * Frame;
                show.Tick(Frame);
                show.Step(_now);
            }
            return The("l2-wake").Word.Count;
        }
        Assert.Equal(0, At(3), 0.01);
        Assert.Equal(0.5, At(6.5), 0.05);
        Assert.Equal(1, At(12), 0.01);
    }
}
