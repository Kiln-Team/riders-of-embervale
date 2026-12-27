// SPDX-License-Identifier: MIT
// The server's side of the window: each thing asked goes to the Stable for the player who asked, and the horse as it then is goes
// back. While a window is open it asks every second, so a change the Stable reports is also pushed to whoever asked lately.
using Kiln;

namespace WarHorse;

internal sealed class KitServer(NetChannel channel, Logger log, Func<OwnDragons?> own)
{
    private readonly AskPace _pace = new();
    internal MovePace Moves { get; } = new();

    internal void OnRequest(HorseRequest request, NetContext context)
    {
        // The player is the one the connection belongs to, whatever the message says; none before their character is in the world.
        var player = context.Player;
        if (request.Ask == KitAsk.Feel)
        {
            // Nothing is asked of the horse, and nothing goes back.
            if (!player.IsNone) FlightFeels.Hear(player, request.Text);
            return;
        }
        if (!player.IsNone && _pace.Allows(player, request.Ask == KitAsk.Look, Environment.TickCount64)) _ = Handle(player, request);
    }

    internal void Attach()
    {
        Stable.Changed += OnChanged;
        Events.On<PlayerLeftEvent>(e =>
        {
            _pace.Forget(e.Player.Entity);
            Moves.Forget(e.Player.Entity);
            FlightFeels.Forget(e.Player.Entity);
        });
        Events.On<ServerStoppingEvent>(_ =>
        {
            _pace.Clear();
            Moves.Clear();
            FlightFeels.Clear();
        });
    }

    internal void Detach()
    {
        Stable.Changed -= OnChanged;
        _pace.Clear();
        Moves.Clear();
        FlightFeels.Clear();
    }

    /// <summary>Shows the window on a player's game. False when their game has no window (no War Horse on it).</summary>
    internal bool Open(EntityId player) => Send(player, default, open: true);

    private async Task Handle(EntityId player, HorseRequest request)
    {
        try
        {
            var reply = await Ask(player, request, own());
            var comes = Comes(request, reply);
            Send(player, reply, open: false, close: comes);
            // The window is gone by the time this could be read in it.
            if (comes) Tell(player, reply);
        }
        catch (KilnUnavailableException e)
        {
            log.Warn($"War Horse window: {e.Message}");
        }
        catch (Exception e)
        {
            log.Error($"War Horse window request {request.Ask} failed: {e}");
        }
    }

    /// <summary>A call that worked: whoever asked has nothing more to do in the window, and wants to see it come. Getting on is no such thing: that window closes once they sit.</summary>
    internal static bool Comes(HorseRequest request, StableReply reply) => request.Ask is KitAsk.Call or KitAsk.DragonCall && reply is { Ok: true, Key.Length: > 0 };

    /// <summary>A line on the player's screen, outside the window.</summary>
    internal void Tell(EntityId player, StableReply reply)
    {
        var shown = Notices.Show(player, reply.For(player), reply.Ok ? ToastKind.Info : ToastKind.Warning);
        if (!shown.Ok) log.Info($"The line {reply.Key} could not be shown ({shown.Reason}).");
    }

    /// <summary>What one request does. A livery key that is not one of ours, or a request this version does not know, does nothing.</summary>
    internal static async Task<StableReply> Ask(EntityId player, HorseRequest request, OwnDragons? dragons = null) => request.Ask switch
    {
        KitAsk.Call when request.Horse != Guid.Empty => await Stable.Call(player, request.Horse),
        KitAsk.Call => await Stable.Call(player),
        KitAsk.SendHome => await Stable.SendHome(player),
        KitAsk.Follow => await Stable.Follow(player),
        KitAsk.Stay => await Stable.Stay(player),
        KitAsk.Revive => await Stable.Revive(player),
        KitAsk.Rename when request.Horse != Guid.Empty => Stable.Rename(player, request.Text, request.Horse),
        KitAsk.Rename => Stable.Rename(player, request.Text),
        KitAsk.Free => await Stable.Free(player, request.Horse),
        KitAsk.Armor => await Stable.Dress(player, request.Horse, request.Text.Length > 0 ? request.Text : null),
        KitAsk.DragonArmor when dragons is not null => await dragons.Dress(player, request.Horse, request.Text.Length > 0 ? request.Text : null),
        KitAsk.DragonCall or KitAsk.DragonMount or KitAsk.DragonHome or KitAsk.DragonName or KitAsk.DragonFree when dragons is not null =>
            dragons.Asked(player, request.Horse, request.Ask, request.Text),
        KitAsk.Livery when Liveries.Find(request.Text) is { } livery => await Stable.SetLivery(player, livery.Key),
        _ => default,
    };

    private void OnChanged(EntityId player)
    {
        if (_pace.IsWatching(player, Environment.TickCount64)) Send(player, default, open: false);
    }

    private bool Send(EntityId player, StableReply reply, bool open, bool close = false)
    {
        var view = Stable.Ready(out var why)
            ? HorseView.Of(Stable.HorsesOf(player), player, Settings.Rules, Stable.ArmorsOf(player))
            : new HorseView { Ready = false, Line = why.For(player), LineOk = false };
        if (view.Ready && own() is { } dragons && dragons.CardOf(player) is { } dragon)
            view = view with
            {
                Dragon = dragon with
                {
                    WhyNot = dragons.WhyNot(player)?.For(player) ?? "",
                    ArmorStays = dragon.Armor.Length > 0 && DragonArmor.ItemId.IsNone,
                    Armors = Stable.DragonArmorsOf(player),
                },
            };
        if (view.Ready && reply.Key is { Length: > 0 }) view = view with { Line = reply.For(player), LineOk = reply.Ok };
        return channel.SendTo(player, view with { Open = open, Close = close });
    }
}
