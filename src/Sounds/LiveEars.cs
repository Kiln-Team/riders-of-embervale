// SPDX-License-Identifier: MIT
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>
/// Kiln's report of the sounds the game starts, which it has from 0.2.0-dev.33.28 on. Nobody else in the mod names it, and this is only asked where Kiln
/// can change a horse's model, which came with the same version: an older one is never asked.
/// </summary>
internal static class LiveEars
{
    /// <summary>Null as long as Kiln hasn't found the game's sound calls: a while after the start, or for good.</summary>
    /// <param name="heard">Gets each sound before it starts, and says how much of it is to be heard: 1 for all of it.</param>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static IDisposable? Listen(Func<SoundId, EntityId, WorldPosition?, float> heard) => Audio.GameSoundsAvailable ? Audio.OnGameSound(e =>
    {
        var loud = heard(e.Sound, e.Entity, e.Position);
        if (loud < 1) e.Volume *= loud;
    }) : null;
}
