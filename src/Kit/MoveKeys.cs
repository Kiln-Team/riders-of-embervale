// SPDX-License-Identifier: MIT
// Which keys a player moves with. Kiln's input sample has no movement in it, but the game keeps it in this player's own world as a stick, whatever the keys are. So: a key goes down, and if the
// stick goes over to one side right after it, that is the side of this key.
using System.Numerics;
using Kiln;

namespace WarHorse;

internal sealed class MoveKeys(KeyLearner keys, ModContext context)
{
    /// <summary>The game reads its keys once a step; two of them and a little more are enough.</summary>
    private const int LooksFor = 90, LooksEvery = 6;
    /// <summary>Of a stick that is pushed all the way. Two keys at once give 0.7 each.</summary>
    private const float Pushed = 0.5f;

    private readonly SemaphoreSlim _pressed = new(0, 1);
    private uint _code, _world;
    private KilnTask? _looks;
    private int _said;
    /// <summary>The stick in this step of their own game: the server hears of it from there. The handler that asks may not read it itself.</summary>
    private readonly WishedStick _stick = new(LiveStick.Opens, reads => context.Tasks.Run("ride-stick", ctx => reads(ctx.Cancellation)), static () => Client.ClientWorldSession);

    /// <summary>The side the stick has gone over to between two looks. Null: none, or more than one.</summary>
    internal static RideAction? Began(Vector2 before, Vector2 now)
    {
        RideAction? began = null;
        foreach (var (side, was, goes) in ((RideAction, float, float)[])
            [(RideAction.Forward, before.Y, now.Y), (RideAction.Back, -before.Y, -now.Y), (RideAction.Right, before.X, now.X), (RideAction.Left, -before.X, -now.X)])
        {
            if (was >= Pushed || goes < Pushed) continue;
            if (began is not null) return null;
            began = side;
        }
        return began;
    }

    /// <summary>A keyboard key went down (window thread).</summary>
    internal void KeyDown(uint code)
    {
        Volatile.Write(ref _code, code);
        if (_pressed.CurrentCount > 0) return;
        try { _pressed.Release(); }
        catch (SemaphoreFullException) { }  // two keys at the same moment: the later one is looked at
    }

    /// <summary>In each of the game's steps: the looking belongs to one world, and begins anew in the next (main thread).</summary>
    internal void Step()
    {
        if (_world == Client.ClientWorldSession && _looks is not null || !Client.InGame || !WorldConcurrent.IsAvailable) return;
        _world = Client.ClientWorldSession;
        _looks?.Cancel();
        _looks = context.Tasks.Run("ride-keys", Looks, new KilnTaskOptions(LongRunning: true));
    }

    /// <summary>How far they push the stick, or the keys for it (main thread). Null: nobody can tell, or not yet.</summary>
    internal Vector2? Now() => Client.InGame && WorldConcurrent.IsAvailable ? _stick.Now() : null;

    /// <summary>Whether <see cref="Now"/> has ever had one to tell.</summary>
    internal bool Known => _stick.Known;

    /// <summary>The mod goes.</summary>
    internal void Ends()
    {
        _looks?.Cancel();
        _stick.Ends();
    }

    private async Task Looks(KilnTaskContext ctx)
    {
        if (LiveStick.Opens() is not { } stick) return;
        while (true)
        {
            await _pressed.WaitAsync(ctx.Cancellation);
            var code = Volatile.Read(ref _code);
            if (stick.Read() is not { } before) continue;
            for (var waited = 0; waited < LooksFor; waited += LooksEvery)
            {
                await Task.Delay(LooksEvery, ctx.Cancellation);
                // Another key meanwhile: nobody can tell which of them it was.
                if (Volatile.Read(ref _code) != code || stick.Read() is not { } now) break;
                if (Began(before, now) is not { } side) continue;
                keys.Does(side, code);
                Says();
                break;
            }
        }
    }

    /// <summary>Once, so that a log tells whether it works on a player's machine.</summary>
    private void Says()
    {
        RideAction[] sides = [RideAction.Forward, RideAction.Left, RideAction.Back, RideAction.Right];
        if (sides.Any(s => keys.KeyFor(s) is null) || Interlocked.Exchange(ref _said, 1) != 0) return;
        context.Log.Info($"The keys this player moves with: {string.Join(' ', sides.Select(s => new KeyChord(keys.KeyFor(s)!.Value, KeyMods.None)))}");
    }
}

/// <summary>The running game's, for one task: it reads into the same bytes each time.</summary>
internal sealed class LiveStick : IMoveStick
{
    private const string Input = "ClientPlayerInput";

    private readonly byte[] _bytes = new byte[4096];
    private readonly int _at;

    private LiveStick(int at) => _at = at;

    /// <summary>Null: the game has none that we know.</summary>
    internal static LiveStick? Opens() =>
        GameTypes.Find("keen::ecs::ClientPlayerInput")?.Field("data") is { } data && GameTypes.Find("keen::ecs::ClientPlayerInputData")?.Field("movementStick") is { } stick ? new(data.Offset + stick.Offset) : null;

    public Vector2? Read()
    {
        if (WorldConcurrent.Open(Client.LocalPlayer, WorldKind.Client) is not { Status: ReadStatus.Ok } player) return null;
        var read = WorldConcurrent.ReadBytes(player.Value, Input, _bytes);
        if (read.Status != ReadStatus.Ok || read.Written < _at + 8) return null;
        Vector2 stick = new(BitConverter.ToSingle(_bytes, _at), BitConverter.ToSingle(_bytes, _at + 4));
        return float.IsFinite(stick.X) && float.IsFinite(stick.Y) ? stick : null;
    }
}
