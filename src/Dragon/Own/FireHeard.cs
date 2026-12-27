// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What plays the sounds of <see cref="FireHeard"/>. Tests put their own in its place.</summary>
internal interface IFireSounds
{
    void Once(DragonCue cue, WorldPosition at);
    /// <summary>One that goes on until <see cref="Ends"/>; none, if it can't be played.</summary>
    SoundHandle Loops(DragonCue cue, WorldPosition at);
    void Ends(SoundHandle loop, TimeSpan fades);
}

/// <summary>
/// What is heard where the fire of one tamed dragon comes down: the blow as it strikes, walls that give way, and the crackling of what it leaves burning. The server says it to everybody near, at the
/// same moments as each screen shows it (<see cref="DragonBreaths"/>).
/// </summary>
internal sealed class FireHeard(IFireSounds sounds)
{
    /// <summary>Metres of burning ground one crackle stands for, so many of them at a time, and seconds in which it dies away.</summary>
    internal const double Stretch = 18, DiesFor = 1.5;
    internal const int Most = 3;
    /// <summary>Seconds a place crackles after the fire went over it: as long as it hurts, and then its embers.</summary>
    internal const double BurnsFor = DragonNumbers.StripBurns + 1;
    /// <summary>Over an edge and down again within that is one strike.</summary>
    private const double Same = 0.3;

    private sealed class Crackle(WorldPosition at, SoundHandle loop)
    {
        internal readonly WorldPosition At = at;
        internal readonly SoundHandle Loop = loop;
        internal double Until;
    }

    private readonly List<Crackle> _burning = [];
    private double _onIt = double.NegativeInfinity, _blowAt = double.NegativeInfinity, _wallAt = double.NegativeInfinity;

    /// <summary>It comes down here, at every step in which it does. On water it only hisses, and nobody sees a blow there either.</summary>
    internal void Strikes(WorldPosition at, bool water, double now)
    {
        var begins = now - _onIt > Same;
        _onIt = now;
        if (!begins || water || now - _blowAt <= DragonBreaths.BlastsEvery) return;
        _blowAt = now;
        sounds.Once(DragonKinds.Blow, at);
    }

    /// <summary>A wall gives way: as often as splinters are seen to fly.</summary>
    internal void Breaks(WorldPosition at, double now)
    {
        if (now - _wallAt < DragonBreaths.BreaksEvery) return;
        _wallAt = now;
        sounds.Once(DragonKinds.Falls, at);
    }

    /// <summary>The ground has caught fire here.</summary>
    internal void Lit(WorldPosition at, double now)
    {
        if (_burning.Find(b => b.At.DistanceTo(at) < Stretch) is { } near)
        {
            near.Until = now + BurnsFor;
            return;
        }
        // The crackling follows the trench: what has burnt longest falls silent for it.
        if (_burning.Count >= Most) Dies(_burning.MinBy(static b => b.Until)!);
        if (sounds.Loops(DragonKinds.Crackle, at) is { IsNone: false } loop) _burning.Add(new(at, loop) { Until = now + BurnsFor });
    }

    internal void Step(double now)
    {
        for (var i = _burning.Count - 1; i >= 0; i--)
            if (now >= _burning[i].Until) Dies(_burning[i]);
    }

    /// <summary>She is gone, or the world ends.</summary>
    internal void Stop()
    {
        foreach (var one in _burning) sounds.Ends(one.Loop, TimeSpan.Zero);
        _burning.Clear();
    }

    private void Dies(Crackle one)
    {
        sounds.Ends(one.Loop, TimeSpan.FromSeconds(DiesFor));
        _burning.Remove(one);
    }
}
