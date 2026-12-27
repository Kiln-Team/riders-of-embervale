// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="GroundLights"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface IGroundLightScreen
{
    WorldPosition? Here();
    /// <summary>A light over burning ground that reaches so many metres, dark at first. It stays until it is ended.</summary>
    VfxHandle Light(WorldPosition at, float metres);
    /// <summary>1: as bright as it can be, 0: dark.</summary>
    void Brightens(VfxHandle light, float share);
    void End(VfxHandle look, bool atOnce);
}

/// <summary>
/// The light of all ground that burns under a dragon's fire, on one player's screen: the trail of a jet, a strip, a burning place, where a rock came down. Only the nearest fires have one, so there are never more than
/// <see cref="Most"/> at the same time, however much burns. The flames of the others burn on without.
/// </summary>
/// <remarks>What shines for itself isn't counted: the jet, a strike, her storm, her crater.</remarks>
internal sealed class GroundLights(IGroundLightScreen screen)
{
    internal const int Most = 14;
    /// <summary>So many of them wherever they are, for the more there are the more every point of the picture asks for; the others only where fire is all round the viewer, within so many metres: there the ground at one's feet would go dark
    /// (out/dragon/ground/tools/lights.py).</summary>
    internal const int Anywhere = 8;
    internal const double Round = 22;
    /// <summary>Metres beyond which a fire has none.</summary>
    internal const double Far = 260;
    /// <summary>Seconds in which one comes, and in which it goes when its fire is over or others are nearer.</summary>
    internal const double Comes = 0.5, Goes = 1.2;
    /// <summary>One that shines keeps its place until another fire is nearer by so many metres, or they would change with each step. Fires closer together than <see cref="Same"/> share one.</summary>
    internal const double Nearer = 6, Same = 2.5;
    private const double LooksEvery = 0.25;
    /// <summary>So many fires are kept in mind, the nearest: also of one without a light it is asked whether it still burns (<see cref="Burns(in BurntMark)"/>).</summary>
    internal const int Kept = 128;

    private sealed class Fire(WorldPosition at, float metres, double until)
    {
        internal readonly WorldPosition At = at;
        internal readonly float Metres = metres;
        internal double Until = until;
        internal VfxHandle Light;
        internal bool Wanted;
        /// <summary>There was no effect left for its light: when it is tried again.</summary>
        internal double TriesAt = double.NegativeInfinity;
        internal double Bright;
        internal float Told;
    }

    private readonly ConcurrentQueue<(WorldPosition At, double Seconds, float Metres)> _heard = new();
    private readonly List<Fire> _fires = [];
    private double _looked = double.NegativeInfinity, _now = double.NaN;

    /// <summary>The ground burns here from now on, for so many seconds; then its light is out. Any thread.</summary>
    /// <param name="metres">As far as its light reaches.</param>
    internal void Burns(WorldPosition at, double seconds, float metres)
    {
        if (double.IsFinite(at.X) && double.IsFinite(at.Y) && double.IsFinite(at.Z) && seconds is > 0 and < 60 && metres is > 0 and <= 40) _heard.Enqueue((at, seconds, metres));
    }

    /// <summary>The fire at that place is blown out: its light is out now. Any thread.</summary>
    internal void Douses(WorldPosition at) => _heard.Enqueue((at, -1, 0));

    internal bool Any => !_heard.IsEmpty || _fires.Count > 0;
    internal int Shining => _fires.Count(static f => !f.Light.IsNone);

    /// <summary>The game's main thread.</summary>
    internal void Step(double now)
    {
        var passed = double.IsNaN(_now) ? 0 : Math.Clamp(now - _now, 0, 0.25);
        _now = now;
        while (_heard.TryDequeue(out var told))
        {
            _looked = double.NegativeInfinity;
            var known = _fires.Find(f => f.At.DistanceTo(told.At) < Same);
            if (told.Seconds < 0)
            {
                if (known is not null) known.Until = now;
            }
            else if (known is not null) known.Until = Math.Max(known.Until, now + told.Seconds);
            else _fires.Add(new(told.At, told.Metres, now + told.Seconds));
        }
        for (var i = _fires.Count - 1; i >= 0; i--)
        {
            if (now < _fires[i].Until) continue;
            if (!_fires[i].Light.IsNone) screen.End(_fires[i].Light, true);
            _fires.RemoveAt(i);
        }
        if (_fires.Count == 0) return;
        if (now - _looked >= LooksEvery)
        {
            _looked = now;
            Look();
        }
        // Who goes makes room before somebody comes.
        foreach (var fire in _fires)
            if (!Shines(fire)) Turns(fire, fire.Bright - passed / Goes);
        var room = Most - Shining;
        foreach (var fire in _fires)
        {
            if (!Shines(fire)) continue;
            if (fire.Light.IsNone)
            {
                if (room <= 0 || now < fire.TriesAt) continue;
                if ((fire.Light = screen.Light(fire.At, fire.Metres)).IsNone)
                {
                    fire.TriesAt = now + LooksEvery;
                    continue;
                }
                (fire.Bright, fire.Told) = (0, 0);
                room--;
            }
            Turns(fire, fire.Bright + passed / Comes);
        }
    }

    /// <summary>Flames stand on this burnt place now.</summary>
    internal bool Burns(in BurntMark place)
    {
        var (sin, cos) = Math.SinCos(place.Yaw);
        foreach (var fire in _fires)
        {
            var (x, y, z) = (fire.At.X - place.At.X, fire.At.Y - place.At.Y, fire.At.Z - place.At.Z);
            var (u, v) = ((x * cos - z * sin) / (place.Wide + Beside), (x * sin + z * cos) / (place.Long + Beside));
            if (u * u + v * v < 1 && Math.Abs(y) < 3 + 0.8 * place.Long && _now < fire.Until - Dies) return true;
        }
        return false;
    }
    /// <summary>Metres beside a burnt place at which a fire still stands on it; and seconds before its light is out in which its flames are low.</summary>
    private const double Beside = 1.5, Dies = 0.8;

    /// <summary>The world is left, the mod goes, or everything begins anew.</summary>
    internal void End()
    {
        _heard.Clear();
        foreach (var fire in _fires)
            if (!fire.Light.IsNone) screen.End(fire.Light, true);
        _fires.Clear();
        _now = double.NaN;
    }

    private bool Shines(Fire fire) => fire.Wanted && _now < fire.Until - Goes;

    private void Look()
    {
        var here = screen.Here();
        double Away(Fire fire) => here is { } at ? at.DistanceTo(fire.At) : 0;
        var left = Most;
        // The longer it still burns the better, among those as far away.
        var nearest = _fires.Select(f => (Fire: f, Metres: Away(f) - (f.Wanted ? Nearer : 0))).OrderBy(f => f.Metres).ThenByDescending(f => f.Fire.Until).ToArray();
        foreach (var (fire, _) in nearest) fire.Wanted = Away(fire) < Far && _now < fire.Until - Goes && left-- > (Away(fire) < Round + (fire.Wanted ? Nearer : 0) ? 0 : Most - Anywhere);
        foreach (var (fire, _) in nearest.Skip(Kept))
            if (!fire.Wanted && fire.Light.IsNone) _fires.Remove(fire);
    }

    private void Turns(Fire fire, double bright)
    {
        if (fire.Light.IsNone) return;
        fire.Bright = Math.Clamp(bright, 0, 1);
        if (fire.Bright <= 0 && !Shines(fire))
        {
            screen.End(fire.Light, true);
            fire.Light = VfxHandle.None;
            return;
        }
        var share = (float)fire.Bright;
        if (share == fire.Told || share is > 0 and < 1 && Math.Abs(share - fire.Told) < 0.02f) return;
        fire.Told = share;
        screen.Brightens(fire.Light, share);
    }
}

/// <summary>The server to those who are near: a piece of a wild one's strip burns here now. Each player's game draws it, as it is by day or by night there, and lights it.</summary>
/// <param name="Turn">As the ground lies, and the way her fire went.</param>
internal sealed record DragonBurnsWord(WorldPosition At, Quaternion Turn, float Seconds) : INetMessage<DragonBurnsWord>
{
    /// <summary>In a trench: so many metres higher than <see cref="At"/> its flames stand at seven bearings, <see cref="WildStrips.Wide"/> metres away. Else none.</summary>
    public IReadOnlyList<float> Ground { get; init; } = [];

    public void Encode(NetWriter w)
    {
        w.Position(At).Single(Turn.X).Single(Turn.Y).Single(Turn.Z).Single(Turn.W).Single(Seconds).Bool(Ground.Count > 0);
        if (Ground.Count > 0) for (var i = 0; i < DragonFeltWord.Bearings; i++) w.Single(i < Ground.Count ? Ground[i] : 0);
    }

    public static DragonBurnsWord Decode(ref NetReader r)
    {
        DragonBurnsWord word = new(r.Position3(), new(r.Single(), r.Single(), r.Single(), r.Single()), r.Single());
        if (!r.Bool()) return word;
        var ground = new float[DragonFeltWord.Bearings];
        for (var i = 0; i < ground.Length; i++) ground[i] = r.Single();
        return word with { Ground = ground };
    }

    /// <summary>Only what can be drawn.</summary>
    internal bool Sound => double.IsFinite(At.X + At.Y + At.Z) && Math.Abs(Turn.LengthSquared() - 1) is < 0.1f && Seconds is > 0 and <= 60 && Ground.All(g => g is >= -DragonFeltWord.Steepest and <= DragonFeltWord.Steepest);
}

/// <summary>What a wild one's fire leaves burning, on one player's screen (<see cref="DragonKinds.Flames"/>). A tamed one's jet leaves its trail (<see cref="DragonBreaths"/>).</summary>
internal sealed class WildStrips(IBreathScreen screen)
{
    private readonly ConcurrentQueue<DragonBurnsWord> _heard = new();
    /// <summary>Metres as far as the light of one piece reaches, and seconds it shines longer than the piece hurts.</summary>
    internal const float Lights = 10;
    internal const double Longer = 0.2;
    /// <summary>Metres from the middle of a piece to its outermost flames (dragon-flames in blocks/dragon.vfx.json).</summary>
    internal const float Wide = 3.1f;

    internal bool Any => !_heard.IsEmpty;
    /// <summary>Any thread.</summary>
    internal void Hear(DragonBurnsWord word) => _heard.Enqueue(word);
    /// <summary>The world is left: what nobody has seen of it yet isn't shown in the next one.</summary>
    internal void Left() => _heard.Clear();

    /// <summary>The game's main thread.</summary>
    internal void Step()
    {
        while (_heard.TryDequeue(out var word))
        {
            if (!word.Sound) continue;
            if (word.Ground.Count > 0) screen.Lies(DragonKinds.Flames, word.At, word.Seconds, word.Ground);
            else screen.Once(DragonKinds.Flames, word.At, word.Turn, 1);
            screen.Burns(word.At, word.Seconds + Longer, Lights);
        }
    }
}

/// <summary>Whether the sky is bright.</summary>
internal static class Daylight
{
    /// <summary>Hours of the game before sunrise and after sunset in which it is still, or already, bright.</summary>
    internal const double Twilight = 0.5;
    internal static bool Bright(double hours, double sunrise, double sunset) => hours >= sunrise - Twilight && hours < sunset + Twilight;
}
