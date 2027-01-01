// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The tones that some armours have while their horse goes: loops in the ears of whoever is near, turned up and down with the speed as the wind of a
/// flight is (<see cref="AirWind"/>). One of each for this screen, whoever makes it. In the round of this screen (<see cref="ScreenRound"/>).
/// </summary>
/// <param name="volume">The server's, from 0 to 1.</param>
internal sealed class ArmorHum(IWindPlayer player, IReadOnlyList<ArmorLoop> loops, Func<double> volume)
{
    /// <summary>Seconds until a loop that couldn't begin, or ended by itself, is tried again.</summary>
    internal const double Again = 2;

    private sealed class Tone(ArmorLoop of)
    {
        internal readonly ArmorLoop Of = of;
        internal SoundHandle Loop;
        internal double Level, Said, TryAt, LookAt;
    }

    private readonly Tone[] _tones = [.. loops.Select(l => new Tone(l))];

    /// <summary>Nothing plays and nothing is on its way.</summary>
    internal bool Silent { get; private set; } = true;

    internal bool Knows(string armor) => loops.Any(l => l.Armor == armor);

    /// <param name="wanted">How loud each is to be, from 0 to 1.</param>
    internal void Step(double seconds, double now, Func<ArmorLoop, double> wanted)
    {
        var (silent, loud) = (true, Math.Clamp(volume(), 0, 1));
        foreach (var tone in _tones)
        {
            Step(tone, wanted(tone.Of) * loud, seconds, now);
            silent &= tone.Loop.IsNone && tone.Level < AirWind.Heard / 2;
        }
        Silent = silent;
    }

    private void Step(Tone tone, double wanted, double seconds, double now)
    {
        tone.Level += (wanted - tone.Level) * (1 - Math.Exp(-Math.Max(0, seconds) / (wanted > tone.Level ? AirWind.Swells : AirWind.Settles)));
        if (tone.Loop.IsNone)
        {
            if (tone.Level < AirWind.Heard || now < tone.TryAt) return;
            tone.Loop = player.Begin(tone.Of.Cue, (float)tone.Level);
            (tone.Said, tone.TryAt, tone.LookAt) = (tone.Level, now + Again, now + Again);
        }
        else if (now >= tone.LookAt && !player.Plays(tone.Loop)) tone.Loop = SoundHandle.None;     // the world ended under it, or the game took its voice away
        else if (tone.Level < AirWind.Heard / 2 && wanted < AirWind.Heard / 2)
        {
            player.End(tone.Loop, TimeSpan.FromSeconds(0.25));
            (tone.Loop, tone.Level) = (SoundHandle.None, 0);
        }
        else
        {
            if (now >= tone.LookAt) tone.LookAt = now + Again;
            if (Math.Abs(tone.Level - tone.Said) <= 0.004) return;
            // The next step comes within the fade: so it is one line and no stairs.
            player.Turn(tone.Loop, (float)tone.Level, TimeSpan.FromSeconds(0.06));
            tone.Said = tone.Level;
        }
    }

    internal void End()
    {
        foreach (var tone in _tones)
        {
            if (!tone.Loop.IsNone) player.End(tone.Loop, TimeSpan.FromSeconds(0.1));
            (tone.Loop, tone.Level) = (SoundHandle.None, 0);
        }
        Silent = true;
    }
}
