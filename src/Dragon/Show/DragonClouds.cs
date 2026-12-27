// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The fire cloud begins (<see cref="FireCloud"/>).</summary>
/// <param name="At">Where her feet are on the ground: <see cref="FireCloud.Root"/> in the world.</param>
internal readonly record struct DragonCloud(EntityId Body, WorldPosition At, FireCloud Fire);

/// <summary>The server to everybody near: here her fire cloud begins; or it is broken off. Each game draws all of it from this one word, so it comes in the step in which the breath begins.</summary>
/// <param name="Yaw">The way her nose points, degrees.</param>
/// <param name="Size">How big she is, 1 as she is modelled.</param>
/// <param name="Ground">How the ground lies: <see cref="FireCloud.Words"/>. Empty: it was broken off.</param>
/// <param name="Less">This server shows less of its effects.</param>
internal sealed record DragonCloudWord(EntityId Body, WorldPosition At, float Yaw, float Size, IReadOnlyList<float> Ground, bool Less = false) : INetMessage<DragonCloudWord>
{
    internal const int Words = FireCloud.Bearings / 2;

    public void Encode(NetWriter w)
    {
        w.Entity(Body).Position(At).Single(Yaw).Single(Size).Bool(Less).Bool(Ends);
        if (!Ends) foreach (var word in Ground) w.Single(word);
    }

    public static DragonCloudWord Decode(ref NetReader r)
    {
        var (body, at, yaw, size, less, ends) = (r.Entity(), r.Position3(), r.Single(), r.Single(), r.Bool(), r.Bool());
        var ground = new float[ends ? 0 : Words];
        for (var i = 0; i < ground.Length; i++) ground[i] = r.Single();
        return new(body, at, yaw, size, ground, less);
    }

    internal bool Ends => Ground.Count == 0;

    /// <summary>Only what can be drawn.</summary>
    internal bool Sound => !Body.IsNone && double.IsFinite(At.X) && double.IsFinite(At.Y) && double.IsFinite(At.Z) && float.IsFinite(Yaw) && DragonFeel.CanBe(Size)
        && Ground.Count is 0 or Words && Ground.All(g => g is >= 0 and < 1 << 24);
}

/// <summary>What <see cref="DragonClouds"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface ICloudScreen
{
    VfxHandle Cloud(WorldPosition at, Quaternion turn, float size, IReadOnlyList<float> ground, bool less);
    /// <summary>It is broken off: gone within half a second.</summary>
    void BreaksOff(VfxHandle cloud);
    void End(VfxHandle look, bool atOnce);
}

/// <summary>Her fire clouds on one player's screen.</summary>
internal sealed class DragonClouds(ICloudScreen screen)
{
    /// <summary>Seconds after which nothing of one is left: burnt ground is the last of it.</summary>
    internal const double Stays = FireCloud.Cools + 2.6;

    private readonly ConcurrentQueue<DragonCloudWord> _heard = new();
    private readonly Dictionary<EntityId, (VfxHandle Cloud, double Until)> _there = [];

    /// <summary>Any thread.</summary>
    internal void Hear(DragonCloudWord word)
    {
        if (word.Sound) _heard.Enqueue(word);
    }

    /// <summary>One that is there needs nothing more: it runs by itself.</summary>
    internal bool Any => !_heard.IsEmpty;

    /// <summary>The game's main thread.</summary>
    internal void Step(double now)
    {
        while (_heard.TryDequeue(out var word))
        {
            if (_there.Remove(word.Body, out var old) && now < old.Until && word.Ends) screen.BreaksOff(old.Cloud);
            if (word.Ends) continue;
            var cloud = screen.Cloud(word.At, Quaternion.CreateFromAxisAngle(Vector3.UnitY, word.Yaw * MathF.PI / 180), word.Size / DragonNumbers.MadeAt, word.Ground, word.Less);
            if (!cloud.IsNone) _there[word.Body] = (cloud, now + Stays);
        }
    }

    /// <summary>The mod goes, or everything begins anew.</summary>
    internal void End()
    {
        _heard.Clear();
        foreach (var (cloud, _) in _there.Values) screen.End(cloud, true);
        _there.Clear();
    }
}
