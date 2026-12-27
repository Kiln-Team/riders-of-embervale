// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One move on a mount key (or an attack button hint when <see cref="Slot"/> is 0), for a mount that draws its own HUD.</summary>
internal readonly record struct MountSlot(int Slot, string NameKey, string? KeyNameKey = null);

/// <summary>The mount keys as this player's game has them: which of them do something on what they ride, and how long each still waits.
/// Nothing of the game in it. The server alone decides what a press does; this only says what is worth asking.</summary>
internal sealed class MountMoveModel
{
    private const long ExtraSilenceMs = 3500;
    private sealed record Heard(HorseHudMessage Said, long At);
    private sealed record HeardExtra(bool Rides, IReadOnlyList<MountSlot> Slots, long At);

    private volatile Heard _heard = new(HorseHudMessage.Nothing, 0);
    private volatile HeardExtra _extra = new(false, [], 0);
    private readonly long[] _ready = new long[KeyMove.Slots];
    private ulong _step;
    private int _holds;
    private long _said;

    /// <summary>How the animal on this player's screen is, as the server says.</summary>
    internal void Hears(HorseHudMessage said, long now)
    {
        // Out of its saddle: the waits were that animal's.
        if (_heard.Said.Mode == HorseHudMode.Riding && said.Mode != HorseHudMode.Riding) Array.Clear(_ready);
        if (said.Mode == HorseHudMode.Riding && _extra.Rides) HearsExtra(false, [], now);
        _heard = new(said, now);
    }

    /// <summary>Moves of a mount with its own HUD, as the server says.</summary>
    internal void HearsExtra(bool rides, IReadOnlyList<MountSlot> slots, long now)
    {
        if (rides && _heard.Said.Mode == HorseHudMode.Riding) Hears(HorseHudMessage.Nothing, now);
        if (_extra.Rides && !rides) Array.Clear(_ready);
        _extra = new(rides, rides ? slots : [], now);
    }

    /// <summary>Another server: nothing the one before said is true any more.</summary>
    internal void Forget()
    {
        Array.Clear(_ready);
        _holds = 0;
        _heard = new(HorseHudMessage.Nothing, 0);
        _extra = new(false, [], 0);
    }

    internal void Hears(MountMoveWait wait, long now)
    {
        if (wait.Slot is < 1 or > KeyMove.Slots) return;
        _ready[wait.Slot - 1] = float.IsFinite(wait.Seconds) && wait.Seconds > 0 ? now + (long)(Math.Min(wait.Seconds, 3600) * 1000) : 0;
    }

    /// <summary>The moves of what they ride right now; none while they ride nothing.</summary>
    internal IReadOnlyList<KeyMove> Moves(long now) => _heard is { Said.Mode: HorseHudMode.Riding } heard && now - heard.At < HorseHudPanel.SilenceMs
        ? Mounts.Of(heard.Said.Livery).KeyMoves : [];

    /// <summary>Moves of a mount with its own HUD, when active and fresh.</summary>
    internal IReadOnlyList<MountSlot> Extra(long now) => _extra is { Rides: true } extra && now - extra.At < ExtraSilenceMs ? extra.Slots : [];

    /// <summary>Seconds until the move of this key is there again.</summary>
    internal double Left(int slot, long now) => slot is >= 1 and <= KeyMove.Slots ? Math.Max(0, _ready[slot - 1] - now) / 1000.0 : 0;

    /// <summary>The key of <paramref name="slot"/> was pressed: what to tell the server, or nothing where no move is.</summary>
    internal MountMoveWord? Press(int slot, long now)
    {
        if (slot is < 1 or > KeyMove.Slots) return null;
        if (Extra(now).Any(extra => extra.Slot == slot)) return new((byte)slot, ++_step) { Dragon = true };
        return Moves(now).Any(move => move.Slot == slot && move.Held is null) ? new((byte)slot, ++_step) : null;
    }

    /// <summary>What to tell the server about a key that is held, now that a frame has passed: that it is, again and again, and once that it was let go; null: nothing.</summary>
    /// <param name="down">Whether the key of a slot is down.</param>
    internal MountHoldWord? Hold(Func<int, bool> down, long now)
    {
        var held = Moves(now).FirstOrDefault(move => move.Held is not null && down(move.Slot))?.Slot ?? 0;
        if (held == _holds && (held == 0 || now - _said < MountHoldWord.Every)) return null;
        (_holds, _said) = (held, now);
        return new((byte)held, ++_step);
    }
}
