// SPDX-License-Identifier: MIT
// What a chain between a harpoon thrower and a dragon does. The rules are the server's (src/Dragon/Hunt/HuntMind.Chains.cs); where its two ends are in a picture each player's own game works out (ChainPicture.cs).

namespace WarHorse;

/// <summary>What one chain does at this moment. The numbers go over the network: a new one goes to the end.</summary>
internal enum ChainDoes : byte
{
    /// <summary>It lies on its drum.</summary>
    None,
    /// <summary>It runs out behind the bolt.</summary>
    Flies,
    /// <summary>The bolt has missed: it falls to the ground in a wave, lies there and is drawn in again.</summary>
    Falls,
    /// <summary>The bolt is in her, and it goes tight.</summary>
    Snaps,
    /// <summary>One chain holds her, and she pulls at it (<see cref="HarpoonView.Pull"/>); it gets hot before it bursts (<see cref="HarpoonView.Heat"/>).</summary>
    Holds,
    /// <summary>It has burst at the post. Sign first, then it whips over the strip (<see cref="HarpoonView.Strip"/>), and lies there for a moment.</summary>
    Whips,
    /// <summary>Both hold her: the held breath before the winches pull.</summary>
    Taut,
    /// <summary>The winches draw both in: she falls, and ploughs through the ground towards the posts.</summary>
    Pulls,
    /// <summary>She lies bound.</summary>
    Binds,
    /// <summary>Her rage gets into the chains (<see cref="HarpoonView.Heat"/>), and as she screams they burst in molten iron.</summary>
    Glows, Melts,
    /// <summary>She tears herself free.</summary>
    Tears,
    /// <summary>However else it ends: it goes slack where it is and is gone. This can follow on anything.</summary>
    Drops,
}
