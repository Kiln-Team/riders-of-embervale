// SPDX-License-Identifier: MIT
// Only the server can say where there is water and how high it lies; the water is moved at every picture, on each player's own screen (OwnRipples). So the server says of each dragon who flies low how high the water under her
// lies: a few words, for a lake is as high everywhere.
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>The server to everybody near: the water under this dragon lies so high.</summary>
/// <param name="Height">Null: there is none any more.</param>
/// <param name="Size">1: she is as big as she is made for the game.</param>
internal readonly record struct LakeWord(EntityId Body, double? Height, float Size) : INetMessage<LakeWord>
{
    public void Encode(NetWriter w) => w.Entity(Body).Bool(Height is not null).Double(Height ?? 0).Single(Size);
    public static LakeWord Decode(ref NetReader r)
    {
        var (body, there, height, size) = (r.Entity(), r.Bool(), r.Double(), r.Single());
        return new(body, there ? height : null, size);
    }

    internal bool Sound => Math.Abs(Height ?? 0) < 1e5 && Size is > 0.2f and < 5;
}

/// <summary>The server's side for one dragon: when it is said again.</summary>
/// <param name="lake">How high the water lies straight below a place, no further down than so many metres; null: there is none, or no more than a puddle (<see cref="Deep"/>).</param>
/// <param name="tells">To everybody near; null: there is none under her.</param>
internal sealed class WaterUnder(Func<WorldPosition, double, double?> lake, Action<double?> tells)
{
    /// <summary>Seconds from one look to the next, and until it is said again though nothing has changed: for who has just come near.</summary>
    internal const double Every = 0.2, Again = 1;
    /// <summary>Metres over it from which it is looked for: a little before it feels her.</summary>
    internal const double From = 32;
    /// <summary>One looks where she will be in so many seconds: until it is known there she is.</summary>
    internal const double Leads = 0.4;
    /// <summary>It has to be so deep: she presses it down by half a metre, and out of a puddle no waves come that are higher than it is deep.</summary>
    internal const double Deep = 0.6;
    /// <summary>Metres that count as another height: over a river that falls it isn't said at every look.</summary>
    private const double Differs = 0.25;
    private const double LooksFrom = 5;

    private double _wait, _since;
    private double? _told;

    internal void Step(in OwnOver now)
    {
        _since += now.Seconds;
        if ((_wait -= now.Seconds) > 0) return;
        _wait = Every;
        double? water = null;
        if (now.Height is { } high && high < From * now.Size)
        {
            var under = now.Feet with { Y = now.Feet.Y + LooksFrom };
            var down = LooksFrom + Math.Max(0, high) + From;
            water = lake(under with { X = under.X + now.Velocity.X * Leads, Z = under.Z + now.Velocity.Z * Leads }, down) ?? lake(under, down);
        }
        if (water is null ? _told is null : _told is { } told && Math.Abs(told - water.Value) < Differs && _since < Again) return;
        Says(water);
    }

    private void Says(double? water)
    {
        (_told, _since) = (water, 0);
        tells(water);
    }

    /// <summary>She is gone, or on the ground.</summary>
    internal void Ends()
    {
        if (_told is not null) Says(null);
    }
}

/// <summary>Both ends of it: the server says it to everybody near, and each of their games keeps it.</summary>
internal static class WatersUnder
{
    private const string ChannelName = "kiln-warhorse:waters";
    /// <summary>Metres within which it is said: nobody sees that water move from further away.</summary>
    private const double Near = 160;
    /// <summary>Seconds without a word after which there is none.</summary>
    internal const double Forgets = 2.5;

    private static readonly ConcurrentDictionary<EntityId, (LakeWord Word, double At)> s_all = new();
    private static NetChannel? _channel;

    // Not required: a game without it is no worse a guest, its water lies still.
    internal static void Attach() => _channel = Network.Channel(ChannelName, version: "1", required: false).Register<LakeWord>((word, _) => Hear(word, AirRush.Now), NetDirection.ToClient);

    internal static void Detach()
    {
        _channel = null;
        s_all.Clear();
    }

    internal static void Tell(WorldPosition at, LakeWord word) => _channel?.SendNear(at, Near, word);

    internal static void Hear(LakeWord word, double now)
    {
        foreach (var (body, (_, at)) in s_all)
            if (now - at > Forgets) s_all.TryRemove(body, out _);
        if (word is { Sound: true, Height: not null }) s_all[word.Body] = (word, now);
        else s_all.TryRemove(word.Body, out _);
    }

    /// <summary>Any thread, at every picture.</summary>
    internal static LakeWord? Of(EntityId body, double now) => s_all.TryGetValue(body, out var it) && now - it.At <= Forgets ? it.Word : null;
}
