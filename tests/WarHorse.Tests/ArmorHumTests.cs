// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The tones of the legendary armours on one player's screen (<see cref="ArmorHum"/>), and how loud a horse makes them (<see cref="ArmorShow"/>).</summary>
public sealed class ArmorHumTests : IWindPlayer, IShowPlayer
{
    private static readonly EntityId Horse = new(2048), Second = new(2049);
    private const double Frame = 1.0 / 30;
    private static readonly ArmorLoop Low = new("l2", "l2-hum", 0.5, 7), High = new("l2", "l2-ring", 5.5, 11), Other = new("l4", "l4-wind", 5, 11);

    private readonly Dictionary<uint, (string Cue, float Volume)> _loops = [];
    private readonly Dictionary<EntityId, double> _speeds = [], _ways = [], _far = [];
    private readonly ArmorHum _hum;
    private readonly ArmorShow _show;
    private double _now = 50, _volume = 1;
    private int _begun, _turned;
    private uint _next;
    private bool _mute;

    public ArmorHumTests()
    {
        _hum = new(this, [Low, High, Other], () => _volume);
        _show = new(this, [], () => EffectsAmount.Full, hum: _hum);
    }

    SoundHandle IWindPlayer.Begin(string cue, float volume)
    {
        _begun++;
        if (_mute) return SoundHandle.None;
        _loops[++_next] = (cue, volume);
        return new(_next);
    }
    bool IWindPlayer.Plays(SoundHandle loop) => _loops.ContainsKey(loop.Value);
    void IWindPlayer.Turn(SoundHandle loop, float volume, TimeSpan within)
    {
        _turned++;
        if (_loops.TryGetValue(loop.Value, out var it)) _loops[loop.Value] = (it.Cue, volume);
    }
    void IWindPlayer.End(SoundHandle loop, TimeSpan within) => _loops.Remove(loop.Value);

    EntityTransform? IShowPlayer.Where(EntityId horse) => new EntityTransform(new(0, 50, _ways.GetValueOrDefault(horse)), Quaternion.Identity, Vector3.One);
    HorseBearing? IShowPlayer.Bears(EntityId horse) => HorseBearing.Ground;
    double IShowPlayer.Metres(EntityId horse) => _far.GetValueOrDefault(horse);
    void IShowPlayer.Once(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word) { }
    void IShowPlayer.Post(Action step) => _show.Step(_now);
    VfxHandle IShowPlayer.Begin(EntityId horse, ArmorRow row, ShowWord word) => VfxHandle.None;
    bool IShowPlayer.Plays(VfxHandle effect) => false;
    void IShowPlayer.Tell(VfxHandle effect, ShowWord word) { }
    void IShowPlayer.Alive(VfxHandle effect, int count) { }
    void IShowPlayer.End(VfxHandle effect) { }

    private void Run(double seconds, Action? each = null)
    {
        for (var i = 0; i < Math.Round(seconds / Frame); i++)
        {
            _now += Frame;
            foreach (var (horse, speed) in _speeds) _ways[horse] = _ways.GetValueOrDefault(horse) + speed * Frame;
            _show.Tick(Frame);
            each?.Invoke();
        }
    }

    private float Of(string cue) => _loops.Values.Where(l => l.Cue == cue).Select(l => l.Volume).DefaultIfEmpty(0).Single();

    [Fact]
    public void TheTonesComeWithTheSpeedAndGoWithIt()
    {
        _show.Wears(Horse, "l2", false);
        Run(3);
        Assert.Equal((0, true), (_begun, _hum.Silent));
        _speeds[Horse] = 4;
        Run(4);
        Assert.InRange(Of("l2-hum"), 0.45f, 0.6f);
        Assert.Equal(0, Of("l2-ring"));
        _speeds[Horse] = 11;
        var before = Of("l2-hum");
        Run(4, () =>
        {
            Assert.InRange(Of("l2-hum") - before, -0.02f, 0.2f);         // it swells, with no step in it
            before = Of("l2-hum");
        });
        Assert.InRange(Of("l2-hum"), 0.98f, 1f);
        Assert.InRange(Of("l2-ring"), 0.9f, 1f);
        Assert.Equal(0, Of("l4-wind"));
        _speeds[Horse] = 0;
        Run(8);
        Assert.Empty(_loops);
        Assert.True(_hum.Silent);
        Assert.Equal(2, _begun);
    }

    /// <summary>Two horses in the same armour are one tone, as loud as the louder one; nobody hears one from across the valley.</summary>
    [Fact]
    public void TheNearestAndFastestCounts()
    {
        _show.Wears(Horse, "l2", false);
        _show.Wears(Second, "l2", true);
        (_speeds[Horse], _speeds[Second]) = (11, 11);
        _far[Horse] = 500;
        Run(4);
        Assert.Equal(2, _loops.Count);
        Assert.InRange(Of("l2-hum"), 0.98f, 1f);
        _far[Second] = 500;
        Run(4);
        Assert.Empty(_loops);
    }

    [Fact]
    public void AFallAnotherArmourAndTheEndSilenceIt()
    {
        _show.Wears(Horse, "l2", false);
        _speeds[Horse] = 11;
        Run(3);
        _show.Happens(Horse, ArmorMoment.Fell);
        Run(4);
        Assert.Empty(_loops);
        _show.Happens(Horse, ArmorMoment.Rose);
        Run(3);
        Assert.Equal(2, _loops.Count);
        // Nobody is in armour any more, and still it dies down and doesn't stay.
        _show.Wears(Horse, null, false);
        Run(4);
        Assert.Empty(_loops);
        _show.Wears(Horse, "l4", false);
        Run(3);
        Assert.Equal("l4-wind", Assert.Single(_loops.Values).Cue);
        _show.End();
        Assert.Empty(_loops);
        Assert.True(_hum.Silent);
    }

    [Fact]
    public void TheServersVolumeCountsAndWhatCantBePlayedIsSeldomAskedFor()
    {
        _show.Wears(Horse, "l4", false);
        _speeds[Horse] = 11;
        _volume = 0;
        Run(3);
        Assert.Equal(0, _begun);
        _volume = 0.5;
        Run(3);
        Assert.InRange(Of("l4-wind"), 0.47f, 0.51f);
        // The game took the voice away: it comes back, and no more than every other second is asked.
        _loops.Clear();
        Run(2 * ArmorHum.Again + 0.2);
        Assert.Single(_loops);
        _loops.Clear();
        (_mute, _begun) = (true, 0);
        Run(10);
        Assert.InRange(_begun, 3, 6);
        _mute = false;
        Run(ArmorHum.Again + 0.2);
        Assert.Single(_loops);
        // A tone that stays as loud as it is isn't told so.
        _turned = 0;
        Run(5);
        Assert.InRange(_turned, 0, 3);
    }

    [Fact]
    public void AnArmourWithoutTonesHasNone()
    {
        _show.Wears(Horse, "t7", false);
        _speeds[Horse] = 11;
        Run(3);
        Assert.Equal(0, _begun);
        Assert.All(ArmorRows.Loops, loop => Assert.True(loop.Armor[0] == 'l' && loop.Full > loop.From));
    }
}
