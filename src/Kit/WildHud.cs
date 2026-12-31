// SPDX-License-Identifier: MIT
// What a player sees of a wild horse beside them: its bars and its trust, and while it bucks where they have to lean and how well they still
// hold on. The server decides who sees which horse and tells their game when something changes.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Where the rider of a bucking horse has to lean.</summary>
internal enum LeanSign : byte { None, Left, Right, Forward, Back }

/// <summary>Server to one player: the wild horse on their screen. Sent when something of it changes.</summary>
internal sealed record WildHudMessage : INetMessage<WildHudMessage>
{
    internal static readonly WildHudMessage Nothing = new();

    /// <summary>False: there is none.</summary>
    public bool Shows { get; init; }
    public string Coat { get; init; } = Liveries.Default;
    public HorseRarity Rarity { get; init; }
    /// <summary>As in <see cref="HorseCard.Gifts"/>.</summary>
    public ulong Gifts { get; init; }
    internal bool HasWings => (byte)(Gifts >> 8 * (int)HorseGift.Flight) > 0;
    /// <summary>Its trust in this player, as <see cref="HorseHudMessage.Pack"/> packs shares; 0 shows no bar for it.</summary>
    public byte Trust { get; init; }
    /// <summary>This player sits on it and it bucks: the three below count.</summary>
    public bool Bucks { get; init; }
    public LeanSign Sign { get; init; }
    public byte Grip { get; init; } = HorseHudMessage.Full;
    /// <summary>How much of it they have stood.</summary>
    public byte Done { get; init; }
    /// <summary>Their game says it back as soon as this is on the screen (<see cref="WildHudSeen"/>); 0: it needn't.</summary>
    public byte Number { get; init; }
    /// <summary>Goes one on with each throw that is decided, and whether they stood that one.</summary>
    public byte Decided { get; init; }
    public bool Well { get; init; }
    internal WildGuide? Guide { get; init; }

    internal static WildHudMessage Of(WildSight sight) => new()
    {
        Shows = true,
        Guide = sight.Guide,
        Coat = sight.Coat,
        Rarity = sight.Gifts.Rarity,
        Gifts = HorseCard.Pack(sight.Gifts),
        Trust = HorseHudMessage.Pack(sight.Trust),
        Bucks = sight.Rides,
        Sign = sight.Rides ? SignOf(sight.Sign) : LeanSign.None,
        Grip = sight.Rides ? HorseHudMessage.Pack(sight.Grip) : (byte)HorseHudMessage.Full,
        Done = sight.Rides ? HorseHudMessage.Pack(sight.Done) : (byte)0,
        Number = sight.Rides ? sight.Number : (byte)0,
        Decided = sight.Rides ? sight.Decided : (byte)0,
        Well = sight is { Rides: true, Well: true },
    };

    internal static LeanSign SignOf(Vector2? lean) => lean switch
    {
        null => LeanSign.None,
        { X: < 0 } => LeanSign.Left,
        { X: > 0 } => LeanSign.Right,
        { Y: > 0 } => LeanSign.Forward,
        _ => LeanSign.Back,
    };

    /// <summary>Not the same horse as in the other one.</summary>
    internal bool IsAnother(WildHudMessage other) => Gifts != other.Gifts || Coat != other.Coat;

    public void Encode(NetWriter w)
    {
        w.Bool(Shows).String(Coat).Byte((byte)Rarity).UInt64(Gifts).Byte(Trust).Bool(Bucks).Byte((byte)Sign).Byte(Grip).Byte(Done).Byte(Number).Byte(Decided).Bool(Well);
        if (Guide is not { } guide) return;
        w.Byte(1).String(guide.Line).Bool(guide.First is not null).Bool(guide.Second is not null);
        if (guide.First is { } first) w.Position(first);
        if (guide.Second is { } second) w.Position(second);
    }

    private static WildGuide? ReadGuide(ref NetReader r)
    {
        // Up to three zero bytes may follow an older message.
        if (r.Remaining < 4 || r.Byte() != 1) return null;
        var line = r.String(128);
        var first = r.Bool();
        var second = r.Bool();
        return new(line, first ? r.Position3() : null, second ? r.Position3() : null);
    }

    public static WildHudMessage Decode(ref NetReader r) => new()
    {
        Shows = r.Bool(),
        Coat = r.String(64),
        Rarity = (HorseRarity)r.Byte(),
        Gifts = r.UInt64(),
        Trust = r.Byte(),
        Bucks = r.Bool(),
        Sign = (LeanSign)r.Byte(),
        Grip = r.Byte(),
        Done = r.Byte(),
        Number = r.Byte(),
        Decided = r.Byte(),
        Well = r.Bool(),
        Guide = ReadGuide(ref r),
    };
}

/// <summary>The rider's game to the server: what had this number is on the screen. By it the server knows how long this player's line takes (<see cref="LineWatch"/>).</summary>
internal sealed record WildHudSeen(byte Number) : INetMessage<WildHudSeen>
{
    public void Encode(NetWriter w) => w.Byte(Number);
    public static WildHudSeen Decode(ref NetReader r) => new(r.Byte());
}

/// <summary>The rider's game to the server, at the beginning of a ride and when they change it: whether its throws are to be answered for them (<see cref="PlayerSettings.TameWithoutQuickKeys"/>).</summary>
internal sealed record WildHudTaste(bool Answered) : INetMessage<WildHudTaste>
{
    public void Encode(NetWriter w) => w.Bool(Answered);
    public static WildHudTaste Decode(ref NetReader r) => new(r.Bool());
}

internal interface IWildHudHost
{
    IEnumerable<EntityId> Players { get; }
    /// <param name="shown">The horse on their screen now, or none.</param>
    WildSight? SeenBy(EntityId player, EntityId shown);
    /// <summary>False when the player has no War Horse in their game, or left.</summary>
    bool Send(EntityId player, WildHudMessage message);
    /// <summary>What had this number is on the player's screen.</summary>
    void Saw(EntityId player, byte number);
    /// <summary>The throws are to be answered for this player, or not.</summary>
    void Answers(EntityId player, bool forThem);
}

internal sealed class WildHudServer(IWildHudHost host)
{
    /// <summary>Seconds between two looks at a horse that is on somebody's screen, and at a player who sees none. A rider's sign is looked at in
    /// every step: they have half a second to answer it.</summary>
    internal const double LookEvery = 0.2, LookOutEvery = 0.5;
    /// <summary>Said again this often though nothing changed: the client takes a panel away that it hears nothing more about.</summary>
    internal const double AgainEvery = 2;

    private sealed class Seen
    {
        internal WildHudMessage Last = WildHudMessage.Nothing;
        internal EntityId Horse;
        internal double SaidAt;
    }

    private readonly Dictionary<EntityId, Seen> _seen = [];
    private double _now, _nextLook, _nextLookOut;

    /// <summary>How many players have a panel now.</summary>
    internal int Showing => _seen.Count;

    internal void Tick(double seconds)
    {
        _now += seconds;
        if (_now >= _nextLookOut)
        {
            (_nextLookOut, _nextLook) = (_now + LookOutEvery, _now + LookEvery);
            var here = host.Players.ToHashSet();
            foreach (var gone in _seen.Keys.Where(p => !here.Contains(p)).ToArray()) _seen.Remove(gone);
            foreach (var player in here) Tell(player);
            return;
        }
        var all = _now >= _nextLook;
        if (all) _nextLook = _now + LookEvery;
        else if (!SomebodyRides()) return;
        foreach (var (player, seen) in _seen.ToArray())
            if (all || seen.Last.Bucks) Tell(player);
    }

    private bool SomebodyRides()
    {
        foreach (var seen in _seen.Values)
            if (seen.Last.Bucks) return true;
        return false;
    }

    /// <summary>The world ends: entity ids mean nothing in the next one.</summary>
    internal void Reset()
    {
        _seen.Clear();
        (_nextLook, _nextLookOut) = (_now, _now);
    }

    /// <summary>A player's game: that is on the screen.</summary>
    internal void Hear(EntityId player, WildHudSeen word)
    {
        if (_seen.TryGetValue(player, out var seen) && seen.Last.Number != 0) host.Saw(player, word.Number);
    }

    /// <summary>A player's game: how they want this ride.</summary>
    internal void Wants(EntityId player, WildHudTaste word)
    {
        if (_seen.TryGetValue(player, out var seen) && seen.Last.Bucks) host.Answers(player, word.Answered);
    }

    private void Tell(EntityId player)
    {
        var known = _seen.GetValueOrDefault(player);
        if (host.SeenBy(player, known?.Horse ?? EntityId.None) is not { } sight)
        {
            if (known is null) return;
            _seen.Remove(player);
            host.Send(player, WildHudMessage.Nothing);
            return;
        }
        var message = WildHudMessage.Of(sight);
        if (known is not null && message == known.Last && _now - known.SaidAt < AgainEvery) return;
        if (!host.Send(player, message)) _seen.Remove(player);
        else _seen[player] = new Seen { Last = message, Horse = sight.Body, SaidAt = _now };
    }
}

/// <summary>The running game, for the wild horse on a player's screen.</summary>
internal sealed class LiveWildHud(WildHerds herds, NetChannel channel) : IWildHudHost
{
    public IEnumerable<EntityId> Players => Capabilities.Is("kiln.players") ? Kiln.Players.All.Where(p => p.InGame).Select(p => p.Entity) : [];
    public WildSight? SeenBy(EntityId player, EntityId shown) => herds.SeenBy(player, shown);
    public void Saw(EntityId player, byte number) => herds.Saw(player, number);
    public void Answers(EntityId player, bool forThem) => herds.Answers(player, forThem);

    public bool Send(EntityId player, WildHudMessage message)
    {
        try { return channel.SendTo(player, message); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }
}

/// <summary>The panel at this moment: the server says how things are, and here they move there. Nothing in it draws.</summary>
internal sealed class WildHudModel
{
    internal const double FadeIn = 0.18, FadeOut = 0.45, Swaps = 0.12, GrowsIn = 0.28, LightsUp = 0.05, GoesOut = 0.14;
    /// <summary>Seconds a hand takes from one key to the next once the sign for that is there.</summary>
    internal const double ChangesIn = 0.45;
    /// <summary>Of a ring that goes out: until then its key stays lit.</summary>
    private const double StaysLit = 0.35;

    private double _row;
    private byte _decided;
    /// <summary>Where one press is a lean: the side they pressed last against the throw that is there.</summary>
    private LeanSign _leans;
    /// <summary>What was asked for in the last frame. Where another sign took the place of one at once: that one as long as nothing has been decided about it; and its key, with how much longer it is no wrong one for whoever
    /// still holds it.</summary>
    private LeanSign _asks, _open, _leaves;
    private double _changes;
    private readonly KeyPress[] _keys = [new(), new(), new(), new(), new()];

    /// <summary>The horse that is drawn. It stays while the panel fades.</summary>
    internal WildHudMessage Now { get; private set; } = WildHudMessage.Nothing;
    /// <summary>0 is gone, 1 is there. The second is that of the arrows and the grip.</summary>
    internal double Alpha { get; private set; }
    internal double BuckAlpha { get; private set; }
    /// <summary>How much of the trust's row is there.</summary>
    internal double TrustRow => _row * _row * (3 - 2 * _row);
    internal HudMeter Trust { get; } = new();
    internal HudMeter Grip { get; } = new();
    internal HudMeter Done { get; } = new(flows: true);
    /// <summary>The arrow that is lit, or was last, and how bright it is.</summary>
    internal LeanSign Sign { get; private set; }
    internal double Lit { get; private set; }
    /// <summary>How each of the four answers the player.</summary>
    internal KeyPress Key(LeanSign sign) => _keys[(int)sign];
    /// <summary>What came of the last throw, on the grip.</summary>
    internal KeyPress Held { get; } = new();
    /// <summary>One press is a lean on this one until its throw is over (<see cref="IThrowRow.Presses"/>). On all others the key has to stay down.</summary>
    internal bool Taps { get; private set; }

    internal bool Showing => Alpha > 0;
    internal bool Bucking => BuckAlpha > 0;

    /// <param name="said">The server's last word.</param>
    /// <param name="seconds">Since the last frame.</param>
    /// <param name="pressed">What the player holds down in this frame.</param>
    internal void Step(WildHudMessage said, double seconds, PressedKey pressed = PressedKey.None)
    {
        seconds = Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, 0.25);
        // Another horse: this one's panel goes first, or its bars would seem to change.
        var swaps = said.Shows && Alpha > 0 && said.IsAnother(Now);
        var answered = Sign;
        if (said.Shows && !swaps)
        {
            if (Alpha <= 0)
            {
                Trust.Jump(HorseHudMessage.Unpack(said.Trust));
                _row = said.Trust > 0 ? 1 : 0;
            }
            else Trust.Aim(HorseHudMessage.Unpack(said.Trust));
            if (said.Bucks && BuckAlpha <= 0)
            {
                Grip.Jump(HorseHudMessage.Unpack(said.Grip));
                Done.Jump(HorseHudMessage.Unpack(said.Done));
                Lit = 0;
                // What was decided before is no news.
                (_decided, _leans) = (said.Decided, LeanSign.None);
                foreach (var key in _keys) key.Clear();
                Held.Clear();
            }
            else if (said.Bucks)
            {
                Grip.Aim(HorseHudMessage.Unpack(said.Grip));
                Done.Aim(HorseHudMessage.Unpack(said.Done));
            }
            // A whole pause may pass between frames, even between two throws to the same side.
            if (said.Bucks && said.Sign != LeanSign.None && (said.Number != Now.Number || said.Sign != Now.Sign))
            {
                _leans = LeanSign.None;
                Key(said.Sign).ClearAnswer();
                // On the same side only the grip tells them how the last throw went.
                if (answered == said.Sign) answered = LeanSign.None;
            }
            Now = said;
        }
        Alpha = Toward(Alpha, said.Shows && !swaps ? 1 : 0, seconds / (swaps ? Swaps : said.Shows ? FadeIn : FadeOut));
        BuckAlpha = Toward(BuckAlpha, said is { Shows: true, Bucks: true } && !swaps ? 1 : 0, seconds / (said.Bucks ? FadeIn : FadeOut));
        _row = Toward(_row, Now.Trust > 0 ? 1 : 0, seconds / GrowsIn);
        var sign = said.Bucks ? said.Sign : LeanSign.None;
        if (sign != _asks)
        {
            _open = _leaves = sign != LeanSign.None ? _asks : LeanSign.None;
            (_asks, _changes) = (sign, ChangesIn);
        }
        // A decision belongs to the arrow they saw, even if the next one has arrived in the same frame.
        Answers(said, sign, answered, pressed, seconds);
        if (sign != LeanSign.None && sign != Sign) (Sign, Lit) = (sign, 0);
        // One they have stood says so before it goes out.
        if (sign != LeanSign.None || Key(Sign).Pop <= StaysLit) Lit = Toward(Lit, sign != LeanSign.None ? 1 : 0, seconds / (sign != LeanSign.None ? LightsUp : GoesOut));
        Trust.Step(seconds);
        Grip.Step(seconds);
        Done.Step(seconds);
    }

    /// <summary>The keys answer the player at once, and the throw as soon as the server has decided it.</summary>
    private void Answers(WildHudMessage said, LeanSign asked, LeanSign answered, PressedKey pressed, double seconds)
    {
        if (said.Bucks) Taps = Mounts.Of(said.Coat).Wild?.Throws is { Presses: true };
        var side = (pressed & PressedKey.Left) != 0 ? LeanSign.Left : (pressed & PressedKey.Right) != 0 ? LeanSign.Right : LeanSign.None;
        if (asked == LeanSign.None) _leans = LeanSign.None;
        else if (Taps && side != LeanSign.None) _leans = side;
        var held = asked != LeanSign.None && (Taps ? _leans == asked : Presses(asked));
        // Let go and pressed again it is a wrong one.
        if (_leaves != LeanSign.None && (!Presses(_leaves) || (_changes -= seconds) <= 0)) _leaves = LeanSign.None;
        foreach (var sign in Signs)
        {
            var wrong = Taps ? _leans == sign : Presses(sign) && sign != _leaves;
            // Two keys at once, and one of them is the right one: that counts.
            Key(sign).Step(Presses(sign), asked == LeanSign.None ? KeySays.Nothing : sign == asked ? held ? KeySays.Right : KeySays.Nothing : wrong && !held ? KeySays.Wrong : KeySays.Nothing, seconds);
        }
        Held.Step(false, KeySays.Nothing, seconds);
        if (!said.Bucks || said.Decided == _decided) return;
        _decided = said.Decided;
        // For a slow line the next sign is there before the last one is decided.
        if (_open != LeanSign.None) (answered, _open) = (_open, LeanSign.None);
        Held.Tells(said.Well ? KeySays.Right : KeySays.Wrong);
        if (said.Well && answered != LeanSign.None) Key(answered).Tells(KeySays.Right);

        bool Presses(LeanSign sign) => (pressed & PressedKeys.Of(WildHudPainter.ActionOf(sign))) != 0;
    }

    /// <summary>The key that answers what is asked for now.</summary>
    internal static PressedKey Answer(WildHudMessage said) => said is { Bucks: true, Sign: not LeanSign.None } ? PressedKeys.Of(WildHudPainter.ActionOf(said.Sign)) : PressedKey.None;

    internal static readonly LeanSign[] Signs = [LeanSign.Forward, LeanSign.Left, LeanSign.Right, LeanSign.Back];

    private static double Toward(double from, double to, double by) => from < to ? Math.Min(to, from + by) : Math.Max(to, from - by);
}
