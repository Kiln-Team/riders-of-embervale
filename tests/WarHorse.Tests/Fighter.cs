// SPDX-License-Identifier: MIT
namespace WarHorse.Tests;

/// <summary>An animal made up for the key moves: like the horse in all else, with one move on each mount key.</summary>
internal static class Fighter
{
    internal const string Key = "fighter", Coat = "rust";

    internal const string Moves = """
        [{"name": "claws", "slot": 1, "clip": "swipe", "hits_at": 0.4, "ahead": 2, "radius": 1.5, "height": 1.5, "strength": 1, "reaction": "Medium", "push": 30, "again": 2, "stamina": 0.1, "speed": 3},
         {"name": "sting", "slot": 2, "clip": "stab", "hits_at": 0.6, "ahead": 2.5, "radius": 1.2, "height": 2, "strength": 0.5, "reaction": "Light", "push": 0, "again": 10, "stamina": 0.5, "speed": 3, "holds": {"seconds": 3, "again": 25}, "poisons": {"seconds": 6, "strength": 0.6}},
         {"name": "guard", "slot": 3, "clip": false, "lasts": 2, "hits_at": 0, "ahead": 0, "radius": 1, "height": 1, "strength": 0, "reaction": "Light", "push": 0, "again": 1, "stamina": 0, "speed": 0},
         {"name": "pounce", "slot": 4, "clip": false, "lasts": 1, "hits_at": 0.5, "ahead": 3, "radius": 2, "height": 2, "strength": 2, "reaction": "Heavy", "push": 50, "again": 6, "stamina": 0.2, "speed": 20}]
        """;

    internal static string Text(string moves = Moves) => """
        {"format": 1, "key": "fighter", "like": "horse", "order": 61, "words": "any", "coats": [{"key": "rust", "model": "models/fighter"}],
         "parts": {"armour": false, "herds": false, "moves": MOVES},
         "made": {"seconds": {"swipe": 1, "stab": 1.2}}}
        """.Replace("MOVES", moves);

    /// <summary>It is one of the mod's animals until the answer is disposed of.</summary>
    internal static IDisposable Lives() => Mounts.With(Key, Text());

    internal static KeyMove Move(string name) => Mounts.Find(Key)?.KeyMoves.Single(move => move.Name == name)
        ?? throw new InvalidOperationException($"no fighter: {string.Join("; ", Mounts.Faults)}");
}
