// SPDX-License-Identifier: MIT
// The mod's face: the War Horn and who can make one, the horse window, /horse, the horse on the HUD, the riding tips, the settings.
// WarHorseMod calls Attach once on load and Detach on unload; everything Kiln registers (channel, commands, keys, screens) is removed
// with the mod by Kiln.
using Kiln;

namespace WarHorse;

internal static class Kit
{
    private const string ChannelName = "kiln-warhorse:kit";

    private static KitServer? _server;
    private static RideTips? _tips;
    private static KitClient? _client;
    private static HorseHudServer? _hud;
    private static LiveHorseHud? _live;
    private static WildHudServer? _wild;
    private static HornRecipe? _recipe;
    private static LiveHornRecipe? _horn;
    private static TrapRecipe? _trapRecipe;
    private static DragonArmorRecipe? _armorRecipe;
    private static Mod? _mod;
    private static NetChannel? _channel;

    /// <remarks>The horses come after this, or not at all: the commands ask for them when somebody types one.</remarks>
    internal static void Attach(Mod mod, Func<Herd?> herd, Func<WildHerds?> wild, Func<WildDragons?> dragons, Func<DragonRides?> rides, Func<Hunts?> hunts, Func<OwnDragons?> own, Func<LiveTraps?> traps)
    {
        var log = mod.Context.Log;
        Settings.Register();

        // Kiln only connects equal versions. Keep beta.6's channel and message numbers.
        // Care additions live after the complete v23 payload (HorseView, HorseHudMessage, OwnDragonView).
        var channel = Network.Channel(ChannelName, version: "23");
        _server = new KitServer(channel, log, own);
        _client = new KitClient(channel, mod.Context);
        channel.Register<HorseRequest>((m, c) => _server?.OnRequest(m, c), NetDirection.ToServer)
            .Register<HorseView>((m, _) => _client?.OnView(m), NetDirection.ToClient)
            .Register<RideTipsMessage>((m, _) => _client?.OnTips(m), NetDirection.ToClient)
            .Register<HorseHudMessage>((m, _) => _client?.OnHorse(m), NetDirection.ToClient)
            .Register<WildHudMessage>((m, _) => _client?.OnWild(m), NetDirection.ToClient)
            .Register<DragonRideView>((m, _) => _client?.OnRide(m), NetDirection.ToClient)
            .Register<DragonRideWord>((m, c) => { if (!c.Player.IsNone) rides()?.Hear(c.Player, m); }, NetDirection.ToServer)
            .Register<OwnDragonView>((m, _) => _client?.OnOwnDragon(m), NetDirection.ToClient)
            .Register<OwnDragonWord>((m, c) => { if (!c.Player.IsNone) own()?.Hear(c.Player, m); }, NetDirection.ToServer)
            // They are numbered in this order, and the labs' bots know them by number: a new one goes to the end.
            .Register<HuntDownView>((m, _) => _client?.OnDown(m), NetDirection.ToClient)
            .Register<TrapAsk>((m, c) => { if (!c.Player.IsNone) traps()?.Hear(c.Player, m); }, NetDirection.ToServer)
            .Register<TrapSays>((m, _) => _client?.OnTrap(m), NetDirection.ToClient)
            .Register<MountMoveWord>((m, c) =>
            {
                if (c.Player.IsNone || m.Dragon != (own()?.Carries(c.Player) == true)
                    || _server?.Moves.Allows(c.Player, m, Environment.TickCount64) != true) return;
                if (m.Dragon) own()?.AsksMove(c.Player, m.Slot);
                else herd()?.Saddle.AsksMove(c.Player, m.Slot);
            }, NetDirection.ToServer)
            .Register<MountMoveWait>((m, _) => _client?.OnMoveWait(m), NetDirection.ToClient)
            .Register<MountHoldWord>((m, c) => { if (!c.Player.IsNone && _server?.Moves.Allows(c.Player, m) == true) herd()?.Saddle.HoldsMove(c.Player, m.Slot); }, NetDirection.ToServer)
            .Register<MountCharge>((m, _) => _client?.OnCharge(m), NetDirection.ToClient)
            .Register<WildHudSeen>((m, c) => { if (!c.Player.IsNone) _wild?.Hear(c.Player, m); }, NetDirection.ToServer)
            .Register<DragonBossView>((m, _) => _client?.OnBoss(m), NetDirection.ToClient)
            .Register<FinishView>((m, _) => DragonShows.Hear(m), NetDirection.ToClient)
            .Register<FinishWord>((_, c) => { if (!c.Player.IsNone) hunts()?.Skips(c.Player); }, NetDirection.ToServer)
            .Register<WildHudTaste>((m, c) => { if (!c.Player.IsNone) _wild?.Wants(c.Player, m); }, NetDirection.ToServer);
        Events.On<AbilityCastedEvent>(e => { if (e.Cast.Ability.Id == TrapItem.Ability) traps()?.Cast(e.Cast.Caster); });
        Events.On<ServerStoppingEvent>(_ => _client?.ForgetFeel());

        _server.Attach();
        new Horn(_server, log).Attach();
        _tips = new RideTips(channel, log, horse => MountOf(herd(), horse));
        _tips.Attach();
        (_mod, _channel) = (mod, channel);
        var commands = Commands.RegisterAll(new KitCommands(_server, herd, wild, dragons, rides, hunts, own));
        if (commands.Count > 0 && Commands.Find("horse") is not null) log.Info($"In chat: {string.Join(", ", commands.Select(c => $"/{c.Info.Name}"))}.");
        else log.Error($"/horse isn't there: Kiln took {commands.Count} commands. Nobody can call a horse or a dragon in chat.");
        _client.Attach();
    }

    /// <summary>The server's steps, for whoever listens to a few of them only. Null: the mod isn't there.</summary>
    internal static TickEvents? Ticks => _mod?.Context.Tick;

    /// <summary>The horse on its owner's and its rider's screen, once the server has horses.</summary>
    internal static void ShowHorses(LiveWorld world)
    {
        if (_mod is not { } mod || _channel is not { } channel) return;
        _hud = new HorseHudServer(_live = new LiveHorseHud(world, channel));
        _recipe = new HornRecipe(_horn = new LiveHornRecipe(mod.Context.Log));
        mod.Context.Tick.Pre += OnTick;
        Events.On<ServerStoppingEvent>(_ =>
        {
            _hud?.Reset();
            _wild?.Reset();
        });
        Stable.Changed += _hud.Look;
        HorseEvents.Climbing += OnClimbing;
        HorseEvents.Mounted += OnRide;
        HorseEvents.Dismounted += OnRide;
    }

    /// <summary>The wild horses on the screens of the players beside them; after <see cref="ShowHorses"/>.</summary>
    internal static void ShowWild(WildHerds herds)
    {
        if (_channel is { } channel) _wild = new WildHudServer(new LiveWildHud(herds, channel));
        if (_live is { } live) live.Wild = herds;
    }

    /// <summary>Who learns to make a trap; after <see cref="ShowHorses"/>.</summary>
    internal static void TeachTraps(LiveWorld world, WildDragons dragons, Func<TrapsRecord?> book, Logger log) => _trapRecipe = new TrapRecipe(new LiveTrapRecipe(world, dragons, book, log));

    /// <summary>Who learns to make the dragon's armour, and that a dragon alone brings the horn too; after <see cref="ShowHorses"/>.</summary>
    internal static void TeachDragonArmor(Func<EntityId, DragonStall?> stallOf, Logger log)
    {
        var armor = new LiveDragonArmorRecipe(stallOf, log);
        _armorRecipe = new DragonArmorRecipe(armor);
        if (_horn is { } horn) horn.HasDragon = armor.HasDragon;
    }

    /// <summary>Opens the F10 stable window directly on the Places page with <paramref name="placeId"/> chosen.</summary>
    internal static void OpenPlaces(EntityId player, Guid placeId) => _server?.OpenPlace(player, placeId);

    /// <summary>To the game of whoever holds a trap.</summary>
    internal static void TellTrapper(EntityId player, TrapSays says)
    {
        try { _channel?.SendTo(player, says); }
        catch (InvalidOperationException) { /* they have just left */ }
    }

    /// <summary>To the rider of a wild dragon. False: they have no such game, or left.</summary>
    internal static bool TellRider(EntityId rider, DragonRideView view)
    {
        try { return _channel?.SendTo(rider, view) ?? false; }
        catch (InvalidOperationException) { return false; }
    }

    /// <summary>To a hunter: she is down, and for how long. False: they have no such game, or left.</summary>
    internal static bool TellHunter(EntityId player, HuntDownView view)
    {
        try { return _channel?.SendTo(player, view) ?? false; }
        catch (InvalidOperationException) { return false; }
    }

    /// <summary>To somebody near a dragon that is finished: how far the scene is.</summary>
    internal static void TellFinish(EntityId player, FinishView view)
    {
        try { _ = _channel?.SendTo(player, view); }
        catch (InvalidOperationException) { }  // they have just left
    }

    /// <summary>To a player who is near a dragon that fights: the bar with her name.</summary>
    internal static void TellBoss(EntityId player, DragonBossView view)
    {
        try { _channel?.SendTo(player, view); }
        catch (InvalidOperationException) { /* they have just left */ }
    }

    /// <summary>To the rider of their own dragon. False: they have no such game, or left.</summary>
    internal static bool TellOwner(EntityId rider, OwnDragonView view)
    {
        try { return _channel?.SendTo(rider, view) ?? false; }
        catch (InvalidOperationException) { return false; }
    }

    /// <summary>To a rider: a move of one of the mount keys is there again in so many seconds.</summary>
    internal static void TellWait(EntityId rider, MountMoveWait wait)
    {
        try { _ = _channel?.SendTo(rider, wait); }
        catch (InvalidOperationException) { }
    }

    /// <summary>To a rider: their animal gathers itself for a leap, or that is over.</summary>
    internal static void TellCharge(EntityId rider, MountCharge charge)
    {
        try { _ = _channel?.SendTo(rider, charge); }
        catch (InvalidOperationException) { }
    }

    private static readonly Alone s_tells = new("What the players' screens are told of their animals", static () => _mod?.Context.Log) { Side = Side.World };
    private static double _seconds;

    private static void OnTick(in TickInfo tick)
    {
        _seconds = tick.ClockDeltaTime.TotalSeconds;
        OneStep.Begins();
        s_tells.Does(static () =>
        {
            _hud?.Tick(_seconds);
            _wild?.Tick(_seconds);
            _recipe?.Tick(_seconds);
            _trapRecipe?.Tick(_seconds);
            _armorRecipe?.Tick(_seconds);
        });
        OneStep.Ends();
    }

    private static void OnClimbing(HorseMoment moment, MountSide side, double seconds) => OnRide(moment);

    private static void OnRide(HorseMoment moment)
    {
        _hud?.Look(moment.Rider);
        if (moment.Owner != moment.Rider) _hud?.Look(moment.Owner);
    }

    private static Mount? MountOf(Herd? herd, EntityId horse) =>
        herd?.Keeper.MountOf(horse) ?? herd?.Saddle.Rides.FirstOrDefault(r => r.Horse.Horse == horse)?.Horse.Mount;

    internal static void Detach()
    {
        _server?.Detach();
        _tips?.Detach();
        _client?.Detach();
        if (_hud is not null)
        {
            _mod?.Context.Tick.Pre -= OnTick;
            Stable.Changed -= _hud.Look;
            HorseEvents.Climbing -= OnClimbing;
            HorseEvents.Mounted -= OnRide;
            HorseEvents.Dismounted -= OnRide;
        }
        (_server, _tips, _client, _hud, _live, _wild, _recipe, _trapRecipe, _armorRecipe, _mod, _channel) = (null, null, null, null, null, null, null, null, null, null, null);
        Settings.Reset();
    }
}
