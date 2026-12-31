// SPDX-License-Identifier: MIT
// What runs on a player's game: the window and its key, the horse's HUD panel, the riding-tips line, and the key learner that names the player's own keys.
#pragma warning disable KILNX033  // HudLine and the widgets' input snapshot
using Kiln;

namespace WarHorse;

/// <summary>The names of the riding keys as this player would press them.</summary>
internal static class RideKeyNames
{
    /// <summary>One of them, for a picture of the key. The one the game comes with as long as the player hasn't pressed their own often enough. Null with a controller, and for an action
    /// that is only ever named.</summary>
    internal static string? Of(KeyLearner keys, RideAction action) =>
        UiWidgets.Input.Device != UiInputDevice.Gamepad && (keys.KeyFor(action) ?? KeyLearner.Usual(action)) is { } code ? NameOf(code) : null;

    /// <summary>What a player calls the key. Kiln's names are for its settings file, and some of the rarer ones are long.</summary>
    internal static string NameOf(uint code) => code switch
    {
        0x21 => "Page Up",
        0x22 => "Page Down",
        0x5D => "Menu",
        0x5B or 0x5C => "Win",
        0x6A => "Num *",
        0x6B => "Num +",
        0x6D => "Num -",
        0x6E => "Num .",
        0x6F => "Num /",
        >= 0x60 and <= 0x69 => $"Num {code - 0x60}",
        0x14 => "Caps",
        0x08 => "Back",
        0x2D => "Ins",
        0x2E => "Del",
        _ => new KeyChord(code, KeyMods.None).ToString(),
    };

    /// <summary>Gallop, jump, rear, kick and get off, in that order (the {0}..{4} of the riding texts).</summary>
    internal static object[] Now(KeyLearner keys)
    {
        // a controller's buttons are not keyboard keys: name the actions then
        var pad = UiWidgets.Input.Device == UiInputDevice.Gamepad;
        string? Named(RideAction action) => !pad && keys.KeyFor(action) is { } code ? NameOf(code) : null;
        return Compose(Named(RideAction.Sprint), Named(RideAction.Jump), Named(RideAction.Dodge), Named(RideAction.Sneak),
            k => Texts.Local(k), (k, a) => Texts.Local(k, a));
    }

    /// <summary>For the dragon: faster, up and land (the {0}..{2} of her help).</summary>
    internal static object[] Flying(KeyLearner keys) =>
        [Of(keys, RideAction.Sprint) ?? Texts.Local("key/sprint"), Of(keys, RideAction.Jump) ?? Texts.Local("key/jump"), Of(keys, RideAction.Sneak) ?? Texts.Local("key/sneak-only")];

    /// <summary>The riding tips line for <paramref name="mount"/> on the player's screen.</summary>
    internal static string Tips(KeyLearner keys, Mount mount) =>
        Format(mount, Now(keys), forWindow: false, static (k, a) => Texts.Local(k, a));

    /// <summary>
    /// Formats the stable window's riding help or the in-world riding tips for <paramref name="mount"/>, mentioning only the actions
    /// it can perform. Mounts with gallop, front blow and rear blow keep the existing lines unchanged.
    /// </summary>
    internal static string Format(Mount mount, object[] args, bool forWindow, Func<string, object[], string> text)
    {
        var gallop = mount.Gaits.Has(HorseGait.Gallop);
        var rear = mount.Fights.Front is not null;
        var kick = mount.Fights.Behind is not null;
        if (gallop && rear && kick && mount.Clings is null && mount.Perches is null) return text(forWindow ? "window/ride-help" : "ride/tips", args);

        List<string> parts = new(5);
        if (gallop) parts.Add(text("ride/tip-gallop", [args[0]]));
        else if (mount.Reins.Swimmer is { } swim && swim.Sprint > mount.Reins.Swim) parts.Add(text("ride/tip-swim-fast", [args[0]]));
        parts.Add(text("ride/tip-jump", [args[1]]));
        if (mount.Clings is not null) parts.Add(text("ride/tip-wall", []));
        if (mount.Perches is not null) parts.Add(text("ride/tip-perch", []));
        if (rear) parts.Add(text("ride/tip-rear", [args[2]]));
        if (kick) parts.Add(text("ride/tip-kick", [args[3]]));
        parts.Add(text("ride/tip-off", [args[4]]));
        var joined = string.Join(forWindow ? " · " : "  ·  ", parts);
        return forWindow ? $"{text("window/ride-move", [])} {joined}" : joined;
    }

    /// <remarks>In the saddle the dodge key rears, and with "back" held kicks (src/HorseBlows.cs).</remarks>
    internal static object[] Compose(string? sprint, string? jump, string? dodge, string? sneak, Func<string, string> text,
        Func<string, object, string> fill) =>
    [
        sprint ?? text("key/sprint"),
        jump ?? text("key/jump"),
        dodge ?? text("key/dodge"),
        fill("key/back-and", dodge ?? text("key/dodge")),
        sneak is null ? text("key/sneak") : fill("key/or-dismount", sneak),
    ];
}

internal sealed class KitClient
{
    private const string TipsLine = "kiln-warhorse.ride-tips";
    private const long TipsMs = 20_000;
    /// <summary>After so long a ride without it the stick can't be read here.</summary>
    private const long NoStickMs = 2_000;

    private sealed record TipsShown(long Until, Mount? Mount);

    private readonly KeyLearner _keys = new();
    private readonly FeelTeller<FlightFeel> _feel;
    private readonly FeelTeller<RideFeel> _rideFeel;
    private StableWindow? _window;
    private HorseHudPanel? _horse;
    private WildHudPanel? _wild;
    private KeyListener? _listener;
    private IDisposable? _samples;
    private volatile TipsShown? _tips;
    private readonly bool[] _held = new bool[5];
    private bool _pressSaid;
    /// <summary>What of a taming's keys is down in this step, for the two rides that ask for them.</summary>
    private PressedKey _pressed;
    private long _wishes;
    private MoveKeys? _sides;
    private readonly (Alone Alone, GameInputHandler Does)[] _sampled;
    private readonly (Alone Alone, Action Does)[] _steps;
    private readonly Alone _learnsNames, _learnsMoves;
    private DragonRidePanel? _dragon;
    private HuntDownPanel? _down;
    private OwnDragonPanel? _own;
    private MountMovePanel? _moves;
    private ChargePanel? _charge;
    private TrapHandPanel? _trap;
    private DragonBossPanel? _boss;
    private HarpoonPanel? _harpoon;

    internal KitClient(NetChannel channel, ModContext context)
    {
        (_channel, _context) = (channel, context);
        _feel = new(() => Settings.Player.FlightFeel, feel => Tell(feel.ToString()));
        _rideFeel = new(() => Settings.Player.RideFeel, feel => Tell(FlightFeels.Word(feel)));
        bool Tell(string word)
        {
            try { return channel?.SendToServer(new HorseRequest(KitAsk.Feel, word)) == true; }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
        }
        Alone One(string what) => new(what, () => _context?.Log);
        (_learnsNames, _learnsMoves) = (One("The names of a player's keys"), One("Which keys a player moves with"));
        // Each by itself: what goes wrong with one of them takes no key away from the others.
        _sampled =
        [
            (One("The keys of riding, as they are pressed"), Edges),
            (One("Which keys a player moves with, in this world"), (ref GameInputSample _) => _sides?.Step()),
            (One("The mount keys"), (ref GameInputSample _) => _moves?.Sampled()),
            (One("The keys of a taming, as they are pressed"), Presses),
            (One("The keys on the back of a wild dragon"), (ref GameInputSample _) => _dragon?.Step(_pressed)),
            (One("Skipping a scene"), static (ref GameInputSample sample) => DragonShows.Holds(sample.IsHeld(GameAction.Interact))),
            (One("The keys on the back of a wild horse or pegasus"), (ref GameInputSample _) => _wild?.Step(_pressed)),
            (One("The fire of one's own dragon"), Fires),
            (One("The keys of the trap"), (ref GameInputSample sample) => _trap?.Step(ref sample)),
            // The last: what it takes from the game all others have seen.
            (One("The keys at a harpoon"), (ref GameInputSample sample) => _harpoon?.Keys(ref sample)),
        ];
        _steps =
        [
            (One("The end of one's own dragon's fire while a window is open"), () => _own?.Waits(Environment.TickCount64)),
            (One("The wild mount under this player"), () => _wild?.Step()),
            (One("The dragon's bar"), () => _boss?.Step()),
            (One("The bars of a film"), FilmBars.Step),
            (One("The view behind a harpoon"), () => _harpoon?.Step()),
            (One("Whose view the dragon's scenes may take"), Rides),
        ];
    }

    private readonly NetChannel _channel;
    private readonly ModContext _context;

    internal void OnView(HorseView view) => _window?.Receive(view);

    internal static Mount? MountFrom(RideTipsMessage message) =>
        message.Mount.Length > 0 ? Mounts.Find(message.Mount) : null;

    internal static Mount TipsMount(Mount? named, Mount? riding) => named ?? riding ?? Mounts.Default;

    internal void OnTips(RideTipsMessage message)
    {
        if (!message.Show || !Settings.Player.ShowRidingTips)
        {
            _tips = null;
            Hud.Remove(TipsLine);
            return;
        }
        _tips = new(Environment.TickCount64 + TipsMs, MountFrom(message));
        var line = Hud.Show(TipsLine, () => _tips is { } tips && Environment.TickCount64 < tips.Until && Settings.Player.ShowRidingTips
            ? RideKeyNames.Tips(_keys, TipsMount(tips.Mount, _horse?.RidingMount)) : "",
            HudAnchor.BottomCenter);
        line.PlayHudOnly = true;
    }

    /// <summary>How the horse on this player's screen is.</summary>
    internal void OnHorse(HorseHudMessage message)
    {
        _horse?.Receive(message);
        _moves?.Hears(message);
        _charge?.Hears(message);
        _feel.Hears(message.Mode);
        _rideFeel.Hears(message.Mode);
    }

    /// <summary>A move of one of the mount keys is there again in so many seconds.</summary>
    internal void OnMoveWait(MountMoveWait wait) => _moves?.Hears(wait);
    /// <summary>Their animal gathers itself for a leap, or that is over.</summary>
    internal void OnCharge(MountCharge charge) => _charge?.Hears(charge);

    /// <summary>The wild horse beside this player, or under them.</summary>
    internal void OnWild(WildHudMessage message)
    {
        _wild?.Receive(message);
        _feel.Hears(message);
    }

    /// <summary>The ride on a wild dragon this player is on.</summary>
    internal void OnRide(DragonRideView view)
    {
        _feel.Hears(view);
        _dragon?.Receive(view);
    }

    /// <summary>A dragon that fights near this player.</summary>
    internal void OnBoss(DragonBossView view) => _boss?.Receive(view);
    /// <summary>A dragon that lies dazed in front of this player.</summary>
    internal void OnDown(HuntDownView view) => _down?.Receive(view);
    /// <summary>The flight on their own dragon.</summary>
    internal void OnOwnDragon(OwnDragonView view)
    {
        _feel.Hears(view);
        _own?.Receive(view);
        _moves?.HearsExtra(view.Shows, OwnDragonPainter.Slots(view.Moves));
    }
    /// <summary>What the server says about the place where they would set up a trap.</summary>
    internal void OnTrap(TrapSays says) => _trap?.Receive(says);

    internal void Attach()
    {
        if (!Ui.Available) return;  // a dedicated server: nothing to draw
        _window = new StableWindow(_channel, _keys, () => { _own?.LostClick(); _moves?.WindowOpened(); });
        _window.Attach();
        _horse = new HorseHudPanel { Keys = _keys };
        _horse.Attach();
        _own = new OwnDragonPanel(word => _channel.SendToServer(word), _keys);
        _own.Attach();
        // After both bars: it stands on what whichever bar is up drew in this frame.
        _moves = new MountMovePanel(_horse, word => _channel.SendToServer(word), word => _channel.SendToServer(word), () => _context.Log, () => _own?.MoveAnchor);
        _moves.Attach();
        _charge = new ChargePanel();
        _charge.Attach();
        _wild = new WildHudPanel(_horse, _keys, word => _channel.SendToServer(word), word => _channel.SendToServer(word));
        _wild.Attach();
        _dragon = new DragonRidePanel(word => _channel.SendToServer(word), _keys);
        _dragon.Attach();
        _down = new HuntDownPanel();
        _down.Attach();
        _boss = new DragonBossPanel();
        _boss.Attach();
        _trap = new TrapHandPanel(ask => _channel.SendToServer(ask), _context.Log);
        _trap.Attach();
        _harpoon = new HarpoonPanel(_keys, line => _context.Log.Info(line));
        _harpoon.Attach();
        FilmBars.Attach(action => RideKeyNames.Of(_keys, action));
        DragonShows.SkipsFinish = () => _channel.SendToServer(new FinishWord());
        _channel.Ready += OnServer;
        Network.Disconnected += OnDisconnected;
        Client.Tick += OnTick;
        LearnKeys();
    }

    private void OnTick(in TickInfo tick)
    {
        foreach (var (alone, does) in _steps) alone.Does(does);
    }

    private void Rides()
    {
        var saddled = _horse?.Rides == true || _dragon?.Rides == true || _own?.Rides == true;
        LiveDiveScreen.Rides(saddled || _wild?.Rides == true);
        DragonShows.Fight(_boss?.GivesRoom == true, saddled);
    }

    internal void Detach()
    {
        _listener?.Dispose();
        _samples?.Dispose();
        _sides?.Ends();
        _sides = null;
        _window?.Detach();
        if (_horse is not null)
        {
            _channel.Ready -= OnServer;
            Network.Disconnected -= OnDisconnected;
            Client.Tick -= OnTick;
            FilmBars.Detach();
        }
        ForgetFeel();
        _moves?.Detach();
        _charge?.Detach();
        _horse?.Detach();
        _wild?.Detach();
        _dragon?.Detach();
        _down?.Detach();
        _boss?.Detach();
        _own?.Detach();
        _trap?.Detach();
        _harpoon?.Detach();
        DragonShows.Fight(false, false);
        _listener = null;
        _samples = null;
        _tips = null;
        _window = null;
        _moves = null;
        _charge = null;
        _horse = null;
        _wild = null;
        _dragon = null;
        _down = null;
        _boss = null;
        _own = null;
        _trap = null;
        _harpoon = null;
    }

    /// <summary>The server cleared what it knew of players' choices, or the connection ended.</summary>
    internal void ForgetFeel()
    {
        _feel.Forget();
        _rideFeel.Forget();
    }

    private void OnDisconnected(NetPeer peer)
    {
        if (peer.IsServer) ForgetFeel();
    }

    // On a player who hosts, it is raised for each friend who joins too: their own panel stays.
    private void OnServer(NetPeer peer)
    {
        if (!peer.IsServer) return;
        _tips = null;
        ForgetFeel();
        _horse?.Forget();
        _moves?.Forget();
        _charge?.Forget();
        _wild?.Forget();
        _dragon?.Forget();
        _down?.Forget();
        _boss?.Forget();
        _own?.Forget();
        _trap?.Forget();
        _harpoon?.Forget();
        FilmBars.Shows(false);
        FilmBars.Skips = false;
    }

    private void LearnKeys()
    {
        var moves = _sides = new(_keys, _context);
        try
        {
            _listener = KeyInput.Listen(press =>
            {
                if (press is { Down: true, Repeat: false, TextInput: false, Captured: false, IsMouse: false, IsPad: false })
                {
                    _learnsNames.Does(() => _keys.KeyDown(press.Code, Environment.TickCount64));
                    _learnsMoves.Does(() => moves.KeyDown(press.Code));
                }
                return false;  // only watching: the game gets every key
            }, KeyListenFlags.None);
            _samples = GameInput.OnSample(OnSample);
        }
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException)
        {
            _context.Log.Info($"War Horse names actions, not keys, in its riding text: {e.Message}");
        }
    }

    /// <summary>One step of the player's game, on its main thread. Kiln allows no reading of a world there (<see cref="WishedStick"/>).</summary>
    internal void OnSample(ref GameInputSample sample)
    {
        foreach (var (alone, does) in _sampled) alone.Does(ref sample, does);
    }

    private void Edges(ref GameInputSample sample)
    {
        Edge(sample.IsHeld(GameAction.Sprint), RideAction.Sprint);
        Edge(sample.IsHeld(GameAction.Jump), RideAction.Jump);
        Edge(sample.IsHeld(GameAction.Dodge), RideAction.Dodge);
        Edge(sample.IsHeld(GameAction.Sneak), RideAction.Sneak);
        Edge(sample.IsHeld(GameAction.Interact), RideAction.Interact);
    }

    /// <summary>On their own dragon these are for her fire: the game's own would be a blow into the air, or a shield before their face. With a bow or a staff in hand the second is what aims it.</summary>
    private void Fires(ref GameInputSample sample)
    {
        if (_own?.Step(sample.IsHeld(GameAction.Block) || sample.IsHeld(GameAction.SecondaryAttack), sample.IsHeld(GameAction.PrimaryAttack)) != true) return;
        sample.Release(GameAction.PrimaryAttack);
        sample.Release(GameAction.SecondaryAttack);
        sample.Release(GameAction.Block);
    }

    /// <summary>What they hold down of the keys that a ride on a wild one asks for. It is on their screen before the server knows of it.</summary>
    private void Presses(ref GameInputSample sample)
    {
        // Whatever goes wrong below, no key stays lit.
        _pressed = PressedKey.None;
        if (_sides is not { } moves || _wild?.Rides != true && _dragon?.Rides != true)
        {
            _wishes = 0;
            return;
        }
        var stick = moves.Now();
        _pressed = PressedKeys.Of(stick ?? default, sample.IsHeld(GameAction.Sprint), sample.IsHeld(GameAction.Jump), sample.IsHeld(GameAction.Interact));
        // Once, so that a log tells whether it works on a player's machine. The stick is read a moment after the first wish for it.
        if (_pressSaid) return;
        var now = Environment.TickCount64;
        if (_wishes == 0) _wishes = now;
        if (stick is not null ? _pressed == PressedKey.None : moves.Known || now - _wishes < NoStickMs) return;
        _pressSaid = true;
        _context.Log.Info(stick is null ? "A key of a taming doesn't show here that it is pressed, only what came of it: this game's stick can't be read." : $"The first key of a taming that was seen to be pressed here: {_pressed}.");
    }

    private void Edge(bool held, RideAction action)
    {
        if (held && !_held[(int)action])
        {
            _keys.Pressed(action, Environment.TickCount64);
            if (action is RideAction.Jump or RideAction.Dodge) LiveDiveScreen.Pressed();
        }
        _held[(int)action] = held;
    }
}
