// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The game's own enemies that have come for one animal at its game (<see cref="IslandMind"/>). All of them are gone at once when this is disposed of.</summary>
internal interface IRaid : IDisposable
{
    /// <summary>One more of them there: it goes for the animal until a player strikes it, and for that player then.</summary>
    /// <param name="kind">The game's own name of the creature.</param>
    /// <param name="reach">From so many metres it strikes the animal.</param>
    void Comes(string kind, WorldPosition at, double reach);
    /// <summary>How many of them are alive, those still on their way into the world among them, and how many of them are after the animal and have it within their reach. One that gets no nearer for long has given up: it
    /// runs off and is none of them any more.</summary>
    (int Alive, int Near) Count();
    /// <summary>It is over. Those that are left run off, and each is gone as soon as nobody sees it.</summary>
    void BreaksOff();
}
