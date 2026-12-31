// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Use only poses in the finished graph. A missing pose never takes the legs away from the player.</summary>
internal sealed class HeatPoses(MountPart seconds)
{
    private readonly record struct Clip(uint State, double Seconds);
    private readonly record struct Set(Clip Into, Clip Holds, Clip Out)
    {
        internal uint At(double left, double whole) => left <= 0 ? 0 :
            whole - left < Into.Seconds ? Into.State : left <= Out.Seconds ? Out.State : Holds.State;
    }

    internal static readonly string[] Clips = [.. new[] { "shield", "updraft" }.SelectMany(name => new[] { name + "_in", name, name + "_out" })];
    private readonly Set _shield = Read(seconds, "shield"), _draft = Read(seconds, "updraft");
    internal uint Rest(double shieldLeft, double draftLeft, Heat heat) =>
        shieldLeft > 0 ? _shield.At(shieldLeft, heat.Shield.Seconds) : _draft.At(draftLeft, heat.Draft.Seconds);

    // The graph has room for four numbers of ours, and turn, slope and gait are three of them. Such an animal has no use for the one for landings,
    // so that says how the layer "lies" goes over the state below it: from 0 to 1 how its tail lies round the foot of a wall, and below 0 its ember pose, as soon as the tail is free for that.
    private const double Embers = 0.9, Frees = 0.1;
    internal static double OverClimb(double tail, bool trail) => trail && tail < Frees ? -Embers * (1 - tail / Frees) : tail;

    private static Set Read(MountPart times, string name) =>
        new(ReadClip(times, name + "_in"), ReadClip(times, name), ReadClip(times, name + "_out"));

    private static Clip ReadClip(MountPart times, string name) => times.Has(name) && times.Number(name) is > 0 and var length
        ? new(PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", name)), length) : default;
}
