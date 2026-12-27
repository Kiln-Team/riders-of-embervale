// SPDX-License-Identifier: MIT
// She lies there, beaten: whoever wants to ride her climbs on at her shoulders, whoever wants what she carries finishes her at her head. No shot and no blow decides that any more. Both places have a prompt and
// a sign that is seen from afar, and a line on the screen says how long there is. Whoever has a dragon already can't climb on: their screen says so, and nothing at her shoulders asks them to.
using System.Numerics;
using System.Text;
using Kiln;

namespace WarHorse;

/// <summary>What one can do with her now, and where, in metres from the bait.</summary>
/// <param name="Finishes">Null: dragons can't be killed in this world.</param>
/// <param name="Head">About where her head lies; the running game may know better.</param>
/// <param name="Full">Whether somebody has as many dragons as they can. It changes the moment they set theirs free.</param>
internal sealed record HuntOffer(Action<EntityId> Climbs, Action<EntityId>? Finishes, Vector3 Seat, Vector3 Head, Func<EntityId, bool> Full)
{
    /// <summary>Seconds it is there in all.</summary>
    internal double Of { get; init; } = HuntNumbers.MayActFor;
    /// <summary>She has thrown somebody off already, and lies there for the last time.</summary>
    internal bool Last { get; init; }
}

/// <summary>Server to a hunter: she is down, for how long, and what they can do with her.</summary>
/// <param name="Dies">They can finish her.</param>
/// <param name="Full">They have a dragon already, and can't climb on.</param>
/// <param name="Last">She lies there once more, and for the last time.</param>
/// <param name="Head">Where that is: their game puts a sign there (<see cref="DownSigns"/>). Null: nobody can finish her there.</param>
/// <param name="Seat">And where one climbs on.</param>
internal readonly record struct HuntDownView(double Left, double Of, bool Dies, bool Full = false, bool Last = false, WorldPosition? Head = null, WorldPosition? Seat = null) : INetMessage<HuntDownView>
{
    public void Encode(NetWriter w)
    {
        w.Int32(Tenths(Left)).Int32(Tenths(Of)).Byte((byte)((Dies ? 1 : 0) | (Full ? 2 : 0) | (Last ? 4 : 0) | (Head is null ? 0 : 8) | (Seat is null ? 0 : 16)));
        if (Head is { } head) w.Position(head);
        if (Seat is { } seat) w.Position(seat);
    }

    public static HuntDownView Decode(ref NetReader r)
    {
        var (left, of, can) = (Seconds(r.Int32()), Seconds(r.Int32()), r.Byte());
        WorldPosition? head = (can & 8) != 0 ? r.Position3() : null, seat = (can & 16) != 0 ? r.Position3() : null;
        return new(left, of, (can & 1) != 0, (can & 2) != 0, (can & 4) != 0, head, seat);
    }

    private static int Tenths(double seconds) => (int)Math.Round(seconds * 10);
    private static double Seconds(int tenths) => Math.Clamp(tenths, 0, 6000) / 10.0;
}

/// <summary>What the hunters see of it (<see cref="LiveDown"/>).</summary>
internal interface IDownScreens
{
    /// <summary>With it come the signs at her head and at her shoulders.</summary>
    void Tells(EntityId hunter, HuntDownView view);
    /// <summary>The prompts beside her neck. Everybody who stands there sees them.</summary>
    /// <returns>False: it isn't there, and has to be asked for again.</returns>
    bool Prompts(bool on);
}

/// <summary>Who sees what while she lies there. Each hunter by themselves: what one of them has at home changes nothing for the others.</summary>
internal sealed class HuntDownFor(IDownScreens screens)
{
    private const double AgainEvery = 1;
    /// <summary>
    /// Metres from the place where one sits. The prompt is there for as long as somebody is about who may climb on; with nobody but those who can't, there is none. The game shows it up to
    /// <see cref="HuntNumbers.OffersWithin"/> and 6 m more from her middle, so whoever may climb on never sees it come or go.
    /// </summary>
    internal const float PromptsFrom = 22, PromptsUntil = 26;

    /// <summary>Everybody who was told, and whether they had one then.</summary>
    private readonly Dictionary<EntityId, bool> _told = [];
    private double _again;
    private bool _prompts;
    private HuntOffer? _offered;

    /// <summary>In every step while she is down.</summary>
    /// <param name="hunters">Each with their place, in metres from the bait as in the offer.</param>
    internal void Step(double left, HuntOffer offer, IEnumerable<(EntityId Who, Vector3 At)> hunters)
    {
        // A replacement offer has taken the old prompts away, even when nobody has moved.
        if (_offered != offer) (_offered, _again, _prompts) = (offer, 0, false);
        var all = _again <= 0 || left <= _again - AgainEvery;
        if (all) _again = left;
        var near = false;
        foreach (var (who, at) in hunters)
        {
            var full = offer.Full(who);
            near |= !full && Vector3.Distance(at, offer.Seat) <= (_prompts ? PromptsUntil : PromptsFrom);
            if (!all && _told.TryGetValue(who, out var was) && was == full) continue;
            _told[who] = full;
            screens.Tells(who, new(left, offer.Of, offer.Finishes is not null, full, offer.Last));
        }
        if (near != _prompts) _prompts = near ? screens.Prompts(true) : !screens.Prompts(false);
    }

    /// <summary>She doesn't lie there any more: it goes from every screen. The prompts go with the offer.</summary>
    internal void Ends()
    {
        foreach (var one in _told.Keys) screens.Tells(one, default);
        _told.Clear();
        (_offered, _again, _prompts) = (null, 0, false);
    }
}

/// <summary>The prompts, the signs and the line in the running game.</summary>
internal sealed class LiveDown : IDownScreens
{
    internal const string FallMark = "dragon-falls";
    /// <summary>Her second prompt needs things of its own, for the game has one prompt for each: they are so small, in her head and on the ground round it, that nobody sees them.</summary>
    internal const string Thing = "kiln-warhorse.finish-prompt";
    internal const float Tiny = 0.02f;

    private readonly LiveDragons _sky;
    private readonly TrapParts _parts;
    private readonly EntityId _by;
    private readonly Action<string, string> _once;
    private readonly Action<string> _says;
    private readonly HuntDownFor _for;
    private readonly NeckPrompts _neck;
    private readonly HashSet<EntityId> _warned = [];
    private WorldPosition? _falls;
    private HuntOffer? _offer;
    private EntityId _dragon;
    private readonly List<EntityId> _heads = [];
    /// <summary>Where they are.</summary>
    private readonly List<WorldPosition> _finishes = [];
    private IDisposable? _whole, _takes, _presses;
    private WorldPosition _seat, _nose;

    /// <param name="by">Whoever laid the trap.</param>
    /// <param name="once">What is wrong here, by what it is about: said once.</param>
    /// <param name="says">What happens.</param>
    internal LiveDown(LiveDragons sky, TrapParts parts, EntityId by, Action<string, string> once, Action<string> says)
    {
        (_sky, _parts, _by, _once, _says) = (sky, parts, by, once, says);
        _for = new(this);
        _neck = new(line => once("neck", line));
    }

    /// <summary>Null: not any more.</summary>
    internal void Offers(EntityId dragon, WorldPosition bait, HuntOffer? offer)
    {
        Ends();
        if ((_offer = offer) is null) return;
        _dragon = dragon;
        _seat = Off(bait, offer.Seat);
        _nose = _sky.PlaceOn(dragon, "head") ?? Off(bait, offer.Head);
        Tries(() => _presses = Events.On<InteractEvent>(e => Takes(e.Guest, e.Host, e.Kind, sent: e.Injected)));
        Tries(() => _takes = Events.On<LootEvent>(e => Takes(e.Guest, e.Host, e.Kind, sent: e.Injected || e.BypassInteraction)));
        if (offer.Finishes is not { } finishes) return;
        WorldPosition[] round = _sky.TransformOf(dragon) is { } her ? [.. FinishPlaces.Of(her, _sky.SizeOf(dragon), _nose, _sky.Ground)] : [];
        foreach (var at in (WorldPosition[])[_nose, .. round])
            if (_parts.Put(Thing, at, Quaternion.Identity, Tiny, _by) is { IsNone: false } thing)
            {
                _heads.Add(thing);
                _finishes.Add(at);
            }
        if (_heads.Count == 0) return;
        // No blow at her takes the prompt away.
        Tries(() => _whole = Events.On<EntityHurtEvent>(static e => e.Cancel(), EventFilter.ForEntities([.. _heads])));
        foreach (var thing in _heads) Prompt(thing, "prompt/finish-it", OfferVerbs.Use, HuntNumbers.FinishWithin, finishes);
    }

    /// <summary>A pebble or a fern of the game's lies where one of her prompts is, and has the key: whoever takes it up there has pressed for her too. That moment isn't lost to a pebble. Their key is one event and the thing taken up
    /// is another, half a second later if at all: the first of the two counts.</summary>
    private void Takes(EntityId who, EntityId what, InteractionKinds kind, bool sent)
    {
        if (_offer is not { } offer || !who.IsPlayer || !IsSmall(what, kind, sent, global::Kiln.Offers.List().Select(static one => one.Entity)) || _sky.TransformOf(who) is not { } they || WouldFinish(they.Position, _finishes, _neck.At) is not { } finish) return;
        if (_taken.TryGetValue(who, out var before) && Environment.TickCount64 - before < TakesOnce) return;
        _taken[who] = Environment.TickCount64;
        _says($"{_sky.NameOf(who)} takes up something small that lies there, and it counts as \"{(finish ? "Finish it" : "Climb on")}\" too");
        if (finish) offer.Finishes?.Invoke(who);
        else if (!offer.Full(who)) offer.Climbs(who);
    }

    /// <summary>Milliseconds.</summary>
    private const long TakesOnce = 2000;
    private readonly Dictionary<EntityId, long> _taken = [];

    /// <summary>What just lies there or grows there. A chest, a body, a villager or an animal keeps its key alone.</summary>
    /// <param name="sent">By a mod that gathers for them, as Kiln Auto Loot does with either event: they have pressed nothing.</param>
    /// <param name="prompted">What has a prompt of a mod's. To Kiln the thing under it is as small as a pebble, hers too, and that prompt gives its own answer a step later. So hers would count twice, and whoever takes something else of a
    /// mod's beside her head would finish her.</param>
    internal static bool IsSmall(EntityId thing, InteractionKinds kind, bool sent, IEnumerable<EntityId> prompted) => kind == InteractionKinds.Other && !sent && !prompted.Contains(thing);

    /// <summary>Which of her prompts they would have if nothing else were there. Where both are, climbing gives way, as in the game's own choice (<see cref="Options"/>).</summary>
    /// <returns>Null: neither.</returns>
    internal static bool? WouldFinish(WorldPosition feet, IEnumerable<WorldPosition> finishes, IEnumerable<WorldPosition> climbs)
    {
        return finishes.Any(Near) ? true : climbs.Any(Near) ? false : null;

        bool Near(WorldPosition at) => at.DistanceTo(feet) <= Reach;
    }

    /// <summary>So near to their feet the game gives somebody a prompt.</summary>
    internal const double Reach = 1.25;

    /// <summary>In every step while she is down, and once more when she isn't.</summary>
    internal void Lies(double left, IEnumerable<(EntityId Who, Vector3 At)> hunters)
    {
        if (left > 0 && _offer is { } offer) _for.Step(left, offer, hunters);
        else _for.Ends();
    }

    /// <summary>In every step: she comes down there once more. So whoever was thrown off sees where to fly, and whoever stands there goes away. Null: she doesn't.</summary>
    internal void ComesDownTo(WorldPosition? feet, IEnumerable<EntityId> hunters)
    {
        if (feet != _falls)
        {
            Tries(() =>
            {
                foreach (var one in _warned) _ = Markers.Unsend(one, FallMark);
            });
            _warned.Clear();
            _falls = feet;
        }
        if (feet is not { } at) return;
        foreach (var one in hunters)
            if (_warned.Add(one)) Mark(one, FallMark, "dragon-hunt/falls-here", at, 2, 0xffb45aff, HuntNumbers.AgainReads);
    }

    void IDownScreens.Tells(EntityId hunter, HuntDownView view) => _ = Kit.TellHunter(hunter, view.Left > 0 ? view with { Head = _heads.Count == 0 ? null : _nose, Seat = _seat } : view);

    bool IDownScreens.Prompts(bool on)
    {
        _neck.Goes();
        if (on)
        {
            if (_offer is not { } offer) return false;
            // The one on herself shows under her wings, 3 to 4 m behind her neck, and from most places there nobody gets on her. So she has it only where nothing beside her neck has one.
            var beside = global::Kiln.Offers.Available && _sky.TransformOf(_dragon) is { } her
                && _neck.Put(her, _sky.SizeOf(_dragon), _sky.Ground, _by, "prompt/climb-on", offer.Climbs, _heads.Count == 0 ? null : _nose, _finishes);
            if (!beside) return Prompt(_dragon, "prompt/climb-on", OfferVerbs.Sit, HuntNumbers.OffersWithin, offer.Climbs);
        }
        Tries(() => _ = global::Kiln.Offers.Available && global::Kiln.Offers.Remove(_dragon));
        return true;
    }

    private void Ends()
    {
        if (_offer is null) return;
        _offer = null;
        Tries(() => _presses?.Dispose());
        Tries(() => _takes?.Dispose());
        _presses = _takes = null;
        Tries(_neck.Goes);
        Tries(() => _ = global::Kiln.Offers.Available && global::Kiln.Offers.Remove(_dragon));
        foreach (var thing in _heads) Tries(() => _ = global::Kiln.Offers.Available && global::Kiln.Offers.Remove(thing));
        Tries(() => _whole?.Dispose());
        _whole = null;
        foreach (var thing in _heads) Tries(() => _parts.Remove(thing));
        _heads.Clear();
        _finishes.Clear();
    }

    private void Mark(EntityId player, string id, string key, WorldPosition at, float high, uint colour, float from) => Tries(() =>
    {
        if (Capabilities.Is("markers.send"))
            _ = Markers.Send(player, new(id, at, Texts.For(player, key), MarkerIcon.None, MarkerSurface.World, Height: high, MaxDistance: from, Priority: 20, Rgba: colour) { ShowDistance = true });
    });

    /// <summary>In the words of whoever laid the trap: a thing has one prompt for everybody.</summary>
    /// <returns>False: there is none.</returns>
    private bool Prompt(EntityId on, string key, uint verb, byte within, Action<EntityId> taken)
    {
        var there = false;
        Tries(() =>
        {
            if (!global::Kiln.Offers.Available)
            {
                _once("prompt", "Nobody can climb on a dragon here: this server has no prompts.");
                return;
            }
            var how = Options(verb, within, _heads.Count > 0);
            var text = Texts.For(_by, key);
            if (Encoding.UTF8.GetByteCount(text) is 0 or > 63) text = null;
            // The game's own word rather than none. One that is still being taken off makes room for this one.
            there = global::Kiln.Offers.TryReplace(on, text, verb, a => taken(a.Player), out var why, how) || text is not null && global::Kiln.Offers.TryReplace(on, null, verb, a => taken(a.Player), out why, how);
            if (!there) _once(key, $"The hunt: a dragon that lies there has no prompt \"{key}\": {why}");
        });
        return there;
    }

    internal static OfferOptions Options(uint verb, byte within, bool canFinish) => new()
    {
        RangeMeters = within,
        Sequence = SaddlePolicy.QuickInteractSequence,
        LowPriority = canFinish && verb == OfferVerbs.Sit,
    };

    private void Tries(Action does)
    {
        try { does(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { _once("prompt", $"A prompt or a mark on a dragon that lies there is missing: {e.Message}"); }
    }

    private static WorldPosition Off(WorldPosition from, Vector3 off) => new(from.X + off.X, from.Y + off.Y, from.Z + off.Z);
}
