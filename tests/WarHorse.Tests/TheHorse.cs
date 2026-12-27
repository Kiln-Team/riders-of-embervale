// SPDX-License-Identifier: MIT
global using static WarHorse.Tests.TheHorse;

namespace WarHorse.Tests;

/// <summary>The first animal, which most tests are about.</summary>
internal static class TheHorse
{
    internal static WildLife TheWild => Mounts.Default.Wild!;
}

/// <summary>What it does by itself, each by a name.</summary>
internal static class HorseActs
{
    private static WildActs Acts => TheWild.Acts;
    internal static IReadOnlyList<WildAct> All => Acts.All;
    internal static IReadOnlyList<WildAct> Grazing => Acts.Grazing;
    internal static WildAct Graze => Acts.Grazing[0];
    internal static WildAct GrazeWide => Acts.Grazing[1];
    internal static WildAct GrazeLift => Acts.Grazing[2];
    internal static WildAct WalkLow => Acts.WalkLow!;
    internal static WildAct Rest => Acts.Rest!;
    internal static WildAct Look => Acts.Look!;
    internal static WildAct Winded => Acts.Winded!;
    internal static WildAct Uneasy => Acts.Uneasy!;
    internal static WildAct UneasyLeft => Acts.UneasyLeft!;
    internal static WildAct UneasyRight => Acts.UneasyRight!;
    internal static WildAct Startle => Acts.Startle!;
    internal static WildAct StartleLow => Acts.StartleLow!;
    internal static WildAct Shake => Acts.Shake!;
    internal static WildAct EatHand => Acts.EatHand;
}
