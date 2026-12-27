// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>On each screen, distinguish the winning equipment override from a drawn joint. Neither proves a pixel was visible.</summary>
internal sealed class SpearSeen(EntityId player)
{
    // Centre of the closed fist relative to HandR, as in art/dragon/spear.py.
    internal static readonly Vector3 Grip = new(-0.00585f, 0.03165f, -0.01901f);
    internal EntityId Body;
    private EntityId _known;
    private bool? _held, _drawn, _full;
    private double _next = double.NegativeInfinity;
    private int _lines;

    internal void Look(double t, bool over, Action<string> log)
    {
        if (player.IsNone || Body.IsNone || _lines >= 24) return;
        try
        {
            var hand = Visuals.Effective(player, VisualSlot.MainHand);
            var held = hand?.Item == LiveSpear.InHand;
            var fist = Vfx.ScreenSlotOf(player, Slot.HandR, out var handState, Grip);
            var tip = Vfx.ScreenSlotOf(Body, Slot.Chest, out var state);
            var end = Vfx.ScreenSlotOf(Body, Slot.Head, out var other);
            var drawn = tip.HasValue && end.HasValue;
            var length = tip?.Position.DistanceTo(end?.Position ?? default);
            var full = drawn && length > 1;
            if (_known == Body && _held == held && _drawn == drawn && _full == full && t < _next && !over) return;
            var camera = LiveBreaths.Picture()?.Pose.Position;
            WorldPosition? grip = tip is { Position: var a } && end is { Position: var b }
                ? new WorldPosition((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2) : null;
            var what = held ? "shown" : _held == true ? "removed" : hand?.Hidden == true ? "hidden" : "absent";
            var made = Body != _known ? "created on server, " : "";
            log(string.Create(CultureInfo.InvariantCulture,
                $"Finish spear {t:0.00}s player {player} hand override {what} ({handState}), neck {Body} {made}tip {state} end {other}, length {Metres(drawn ? length : null)}, grip to hand {Distance(grip, fist?.Position)}, grip to camera {Distance(grip, camera)}, hand to camera {Distance(fist?.Position, camera)}"));
            (_known, _held, _drawn, _full, _next) = (Body, held, drawn, full, t + 1);
            _lines = over ? 24 : _lines + 1;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _lines = 24;
            log($"Finish spear {Body} could not be read on this screen ({e.Message})");
        }
    }

    private static string Metres(double? d) => d?.ToString("0.000' m'", CultureInfo.InvariantCulture) ?? "unknown";
    private static string Distance(WorldPosition? a, WorldPosition? b) => Metres(b is { } to ? a?.DistanceTo(to) : null);
}
