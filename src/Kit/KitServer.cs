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
        if (player.IsNone) return;
        var now = Environment.TickCount64;
        if (request.Ask == KitAsk.Call && Settings.Rules.MountsLiveAtTheirPlace)
        {
            var call = _pace.BeginCall(player, now, out var busy);
            if (call is not null || busy) _ = Handle(player, request, call, busy);
        }
        else if (_pace.Allows(player, request.Ask == KitAsk.Look, now)) _ = Handle(player, request);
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

    /// <summary>Shows the window on the Places page with <paramref name="placeId"/> chosen.</summary>
    internal bool OpenPlace(EntityId player, Guid placeId) => Send(player, default, open: true, openPlaceId: placeId);

    private async Task Handle(EntityId player, HorseRequest request, object? call = null, bool busy = false)
    {
        try
        {
            StableReply reply;
            var current = true;
            try { reply = busy ? StableReply.No("any:horse/busy") : await Ask(player, request, own()); }
            finally { if (call is not null) current = _pace.FinishCall(player, call); }
            if (!current) return;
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
        KitAsk.AssignPlace when TryParseMountTarget(request.Text, out var mountId, out var isDragon) => Stable.AssignPlace(player, request.Horse, mountId, isDragon),
        KitAsk.UnassignPlace => Stable.UnassignPlace(player, request.Horse),
        KitAsk.MarkRunaway => Stable.MarkRunaway(player, request.Horse),
        KitAsk.SetWander when TryParseWanderTarget(request.Text, out var wanderMountId, out var wanderDragon, out var wanders) => Stable.SetWanders(player, wanderMountId, wanderDragon, wanders),
        _ => default,
    };

    internal static bool TryParseMountTarget(string text, out Guid mountId, out bool isDragon)
    {
        (mountId, isDragon) = (Guid.Empty, false);
        var sep = text.IndexOf(':');
        if (sep <= 0 || sep + 2 != text.Length) return false;
        var kind = text[sep + 1];
        if (kind is not ('0' or '1')) return false;
        if (!Guid.TryParse(text.AsSpan(0, sep), out mountId) || mountId == Guid.Empty) return false;
        isDragon = kind == '1';
        return true;
    }

    internal static bool TryParseWanderTarget(string text, out Guid mountId, out bool isDragon, out bool wanders)
    {
        (mountId, isDragon, wanders) = (Guid.Empty, false, false);
        var sep = text.IndexOf(':');
        if (sep <= 0 || sep + 4 != text.Length || text[sep + 2] != ':') return false;
        var kind = text[sep + 1];
        var mode = text[sep + 3];
        if (kind is not ('0' or '1') || mode is not ('0' or '1')) return false;
        if (!Guid.TryParse(text.AsSpan(0, sep), out mountId) || mountId == Guid.Empty) return false;
        isDragon = kind == '1';
        wanders = mode == '1';
        return true;
    }

    private void OnChanged(EntityId player)
    {
        if (_pace.IsWatching(player, Environment.TickCount64)) Send(player, default, open: false);
    }

    private bool Send(EntityId player, StableReply reply, bool open, bool close = false, Guid openPlaceId = default)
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
        if (view.Ready && view.ShowPlaceLine)
        {
            var places = Stable.PlacesOf(player);
            view = view with
            {
                Horses = [.. view.Horses.Select(h =>
                {
                    if (h.IsUnread || h.IsAway) return h;
                    var p = Stable.PlaceOf(player, h.Id, isDragon: false);
                    return h with { PlaceText = FormatPlace(player, p), Wanders = p?.WandersAtHome ?? false };
                })],
                Dragon = view.Dragon is { IsUnread: false } d
                    ? Stable.PlaceOf(player, d.Id, isDragon: true) is var dp
                        ? d with { PlaceText = FormatPlace(player, dp), Wanders = dp?.WandersAtHome ?? false }
                        : d
                    : view.Dragon,
                MessageLimit = channel.MaxMessageBytes,
                Places = [.. places.Select(p => new PlaceCard
                {
                    Id = p.Id,
                    Kind = p.Kind,
                    BaseName = p.BaseName,
                    Sheltered = p.Sheltered,
                    MountId = p.MountId,
                    IsDragon = p.IsDragon,
                    MountName = p.Record.MountName ?? "",
                    MountCoat = p.Record.MountCoat ?? "",
                    MountArmor = p.Record.MountArmor ?? "",
                    Wanders = p.WandersAtHome,
                })],
            };
        }
        if (view.Ready && reply.Key is { Length: > 0 }) view = view with { Line = reply.For(player), LineOk = reply.Ok };
        return channel.SendTo(player, view with { Open = open, Close = close, OpenPlaceId = openPlaceId });
    }

    private static string FormatPlace(EntityId player, PlaceEntry? place)
    {
        if (place is null) return "";
        var piece = Texts.For(player, PlaceBook.PlaceTitleKey(place.Kind).Key);
        return string.IsNullOrWhiteSpace(place.BaseName) ? piece : Texts.For(player, "place/in-base", piece, place.BaseName);
    }
}
