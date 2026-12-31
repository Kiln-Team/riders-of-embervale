// SPDX-License-Identifier: MIT
// What the stable window shows for the horses the server last described: which page, the cards, and for the picked horse the line about it
// and which buttons work. No drawing here, so every state is testable.
namespace WarHorse;

internal enum WindowPage
{
    /// <summary>The server does not have War Horse (or this game has not connected to it yet).</summary>
    NoMod,
    /// <summary>Waiting for the first answer.</summary>
    Loading,
    /// <summary>The server cannot keep horses now; its line says why.</summary>
    NotReady,
    /// <summary>The player has no horse.</summary>
    Empty,
    Stable,
}

/// <summary>What the keyboard or controller stands on when the window opens: the first thing of use there.</summary>
internal enum WindowFocus { None, HelpUp, Call, Order, Card }

/// <summary>How a horse is, in a word: at home, near its owner, in the hands of somebody, or not well.</summary>
internal enum CardTone { Quiet, Good, Busy, Bad }

/// <summary>What a horse is doing, short enough for its card.</summary>
internal readonly record struct CardStatus(string Key, CardTone Tone, int? Minutes = null)
{
    internal object[] Args => Minutes is { } m ? [m] : [];

    internal static CardStatus Of(HorseCard horse, double rest) => horse.Where switch
    {
        // One that is out can still be sent home, so that is what its card says.
        HorseWhereabouts.Home when horse.IsUnread => new("window/unread", CardTone.Bad),
        _ when !horse.IsAway && horse.RanAway => new("window/ran-away", CardTone.Bad),
        HorseWhereabouts.Changing => new("window/changing", CardTone.Busy),
        HorseWhereabouts.Ridden => new(horse.RiddenByYou ? "window/riding" : "window/friend-riding", CardTone.Busy),
        HorseWhereabouts.Downed when horse.Distance >= 0 => new("window/downed", CardTone.Bad),
        HorseWhereabouts.Downed when rest > 0 => new("window/resting", CardTone.Bad, (int)Math.Ceiling(rest / 60)),
        HorseWhereabouts.Downed => new("window/rested", CardTone.Bad),
        HorseWhereabouts.Out => new(horse.Order switch
        {
            HorseOrder.Stay => "window/stay",
            HorseOrder.Defend => "window/defend",
            _ => "window/follow",
        }, CardTone.Good),
        _ => new("window/home", CardTone.Quiet),
    };
}

/// <summary>One picture in the row of armours: what the horse can change into.</summary>
/// <param name="Armor">Empty: nothing, so it takes off what it wears.</param>
/// <param name="Protection">0 to 1: nothing on, and the best there is.</param>
/// <param name="Less">So many percent less does a hit hurt than with nothing on.</param>
/// <param name="PowerKey">The line about what it does for the rider; null when that is nothing, or nothing on this server.</param>
internal readonly record struct ArmorOffer(string Armor, int Count, bool Waits, bool Fits, float Protection, int Less, bool Legendary = false, string? PowerKey = null)
{
    internal static ArmorOffer Of(string armor, int count, bool waits, string coat, HorseView view)
    {
        var hits = view.Hits;
        float Through(int tier) => tier < hits.Count ? hits[tier] : 1;
        var bare = Through(0);
        var known = HorseArmors.Find(armor);
        var hit = known is null ? armor.Length > 0 ? 1 : bare : Through(known.Tier);
        var most = bare - hits.DefaultIfEmpty(bare).Min();
        return new(armor, count, waits, known is null || HorseArmors.Fits(known, coat), most > 0 ? Math.Clamp((bare - hit) / most, 0, 1) : 0,
            bare > 0 ? (int)Math.Round(Math.Clamp(1 - hit / bare, 0, 1) * 100) : 0, known is { Legendary: true }, view.Powers ? known?.PowerKey : null);
    }

    /// <summary>One for the dragon: there is one of hers, and it takes nothing off a hit, for nothing can hurt her yet.</summary>
    internal static ArmorOffer OfDragon(string armor, int count, bool waits, HorseView view) =>
        new(armor, count, waits, true, 0, 0, armor == DragonArmor.Key, armor == DragonArmor.Key && view.Powers ? DragonArmor.PowerKey : null);
}

internal sealed record WindowModel
{
    public WindowPage Page { get; init; }
    /// <summary>The horse the lower part is about: the one the player picked, else the one that was called last. Null when there is none.</summary>
    public HorseCard? Horse { get; init; }
    /// <summary>Her card is the picked one: the lower part is about the dragon, and <see cref="Horse"/> is null.</summary>
    public DragonCard? Dragon { get; init; }
    /// <summary>Whose card is picked, of a horse or the dragon.</summary>
    internal Guid Picked => Horse?.Id ?? Dragon?.Id ?? Guid.Empty;
    /// <summary>A sentence that says what to do about a fallen horse, why the player sees no armour on it, or that it doesn't fight yet; or "".</summary>
    public string NoteKey { get; init; } = "";
    public object[] NoteArgs { get; init; } = [];
    /// <summary>The same as the server put it, in this player's language: why the dragon can't be called or got on now; or "".</summary>
    public string Note { get; init; } = "";
    public int? Metres { get; init; }
    public bool CanCall { get; init; }
    /// <summary>The saddle is in reach: a call there puts the owner in it, so the button says "Get on". The dragon's says so as soon as she waits beside them.</summary>
    public bool OffersMount { get; init; }
    /// <summary>Seconds until the next call, rounded up; 0 when they can call.</summary>
    public int CallWait { get; init; }
    /// <summary>Beside the dragon's own call: the first call gives a horse here, and this player has none yet.</summary>
    public bool ShowFirst { get; init; }
    public bool CanCallFirst { get; init; }
    /// <summary>It has a body in the world, so there is something to order about or to send home.</summary>
    public bool ShowOrders { get; init; }
    /// <summary>The dragon only comes and goes: she takes no orders.</summary>
    internal bool TakesOrders => ShowOrders && Dragon is null;
    /// <summary>True: the order button says "Wait here"; false: "Follow me".</summary>
    public bool OffersStay { get; init; } = true;
    public bool CanOrder { get; init; }
    public bool CanSendHome { get; init; }
    /// <summary>The horse has fallen: "Help it up" takes the place of the orders it cannot follow.</summary>
    public bool ShowHelpUp { get; init; }
    /// <summary>... and its owner stands close enough to do it, or it rests at home: then it is helped up beside them.</summary>
    public bool CanHelpUp { get; init; }
    /// <summary>This mount ran away and waits to be found and fed back.</summary>
    public bool IsRanAway { get; init; }
    /// <summary>"Mark area" takes the place of Call while the mount has run away.</summary>
    public bool CanMarkArea { get; init; }
    public bool CanRename { get; init; }
    public bool CanSetFree { get; init; }
    /// <summary>The looks are there to click: only where horses needn't be tamed, and for the horse whose turn it is.</summary>
    public bool ShowLooks { get; init; }
    public bool CanChangeLook { get; init; }
    /// <summary>There is armour to have in this version, for this animal. Else nothing of it is shown, not even on a horse that has always had some on.</summary>
    public bool ShowArmor { get; init; } = true;
    /// <summary>What the horse wears; null when that is nothing.</summary>
    public ArmorOffer? Worn { get; init; }
    public bool CanChangeArmor { get; init; }
    /// <summary>What it can change into: nothing first, then what the player has.</summary>
    public IReadOnlyList<ArmorOffer> Armors { get; init; } = [];
    /// <summary>What to say beside that row while no picture is pointed at.</summary>
    public string ArmorNoteKey { get; init; } = "";

    /// <summary>On Call wherever that makes sense, so that one press is enough. One that has rested at home could be helped up as well: it is called.</summary>
    internal WindowFocus Focus =>
        CanHelpUp && !(CanCall && Metres is null) ? WindowFocus.HelpUp : CanCall || CanMarkArea ? WindowFocus.Call : CanOrder ? WindowFocus.Order : Picked != Guid.Empty ? WindowFocus.Card : WindowFocus.None;

    /// <param name="picked">The horse the player clicked; it may be gone.</param>
    /// <param name="cantDraw">Whether this player's game can't draw an armour on a coat.</param>
    /// <param name="armorHere"><see cref="HorseArmors.AnyHere"/>.</param>
    /// <param name="dragonArmorHere">The dragon's armour is an item here.</param>
    internal static WindowModel Of(bool reachesServer, HorseView? view, double secondsSinceView, Guid picked = default, Func<string, string, bool>? cantDraw = null,
        bool armorHere = true, bool dragonArmorHere = true)
    {
        if (!reachesServer) return new WindowModel { Page = WindowPage.NoMod };
        if (view is null) return new WindowModel { Page = WindowPage.Loading };
        if (!view.Ready) return new WindowModel { Page = WindowPage.NotReady };

        var wait = (int)Math.Ceiling(Math.Max(0, view.CallWaitSeconds - secondsSinceView));
        var found = view.Dragon?.Id == picked ? null : view.Horses.FirstOrDefault(h => h.Id == picked);
        // Nobody has picked one: the one that was called last, a horse or the dragon.
        if (found is null && view.Dragon is not { Calls: true } && view.Dragon?.Id != picked) found = view.Horses.FirstOrDefault(h => h.Chosen) ?? view.Horses.FirstOrDefault();
        if (found is not { } horse)
        {
            // In the wild there is nothing to call. Somebody with a dragon and no horse can still call their first one from here.
            var (call, waits) = (!view.Tamed && view.Horses.Count == 0 && wait == 0, view.Tamed || view.Horses.Count > 0 ? 0 : wait);
            return view.Dragon is { } dragon ? OfDragon(view, dragon, dragonArmorHere) with { ShowFirst = !view.Tamed && view.Horses.Count == 0, CanCallFirst = call, CallWait = waits }
                : new WindowModel { Page = WindowPage.Empty, CanCall = call, CallWait = waits };
        }

        var rest = Rest(horse, secondsSinceView);
        // An animal that nothing fits has no place for armour.
        armorHere = armorHere && horse.NeedsPack.Length == 0 && Mounts.Of(horse.Livery).Armour is not null;
        var body = horse.Distance >= 0;
        var downed = horse.Where == HorseWhereabouts.Downed;
        var out_ = horse.Where == HorseWhereabouts.Out;
        var known = !horse.IsAway;
        var ranAway = known && horse.RanAway;
        var away = horse.Livery switch { Unread.One => "stable/unread", Unread.All => "stable/unread-all", _ => "window/away" };
        var armors = horse.ArmorStays || !known ? [] : view.Armors.Where(a => a.Armor != horse.Armor).GroupBy(a => a.Armor)
            .Select(a => ArmorOffer.Of(a.Key, a.Sum(one => one.Count), a.Any(one => one.Waits), horse.Livery, view)).ToList();
        var armorNote = !known ? away : horse.ArmorStays ? "armor/stays" : armors.Count == 0 ? horse.Armor.Length > 0 ? "armor/none-other" : "armor/none-here" : armors.Exists(a => a.Fits) ? "armor/pick" : "armor/no-fit";
        if (known && horse is { Armor.Length: > 0, ArmorStays: false }) armors.Add(ArmorOffer.Of("", 0, false, horse.Livery, view));
        return new WindowModel
        {
            Page = WindowPage.Stable,
            Horse = horse,
            NoteKey = horse.NeedsPack.Length > 0 ? "window/pack" : !known ? away : ranAway ? "window/ran-away-note" : !downed ? horse.FightsLater ? "window/fights-later" : horse.Armor.Length > 0 && cantDraw?.Invoke(horse.Livery, horse.Armor) == true ? "armor/not-drawn" : view.ShowPlaceLine && horse.HomePlace == Guid.Empty ? "place/no-stable-note" : "" : (body, rest > 0) switch
            {
                (true, true) => "window/downed-note",
                (true, false) => "window/downed-rested-note",
                // Only the horse whose turn it is can be helped up. Another one has to be called first.
                (false, true) => horse.Chosen ? "window/resting-note" : "window/resting-other-note",
                (false, false) => horse.Chosen ? "window/rested-note" : "window/rested-other-note",
            },
            NoteArgs = horse.NeedsPack.Length > 0 ? [horse.NeedsPack] : !ranAway && downed && rest > 0 ? [Clock(rest)] : [],
            Metres = !ranAway && body && (out_ || downed) ? (int)Math.Round(horse.Distance) : null,
            IsRanAway = ranAway,
            CanMarkArea = ranAway,
            CanCall = known && !ranAway && wait == 0 && horse.Where switch
            {
                HorseWhereabouts.Home or HorseWhereabouts.Out => true,
                HorseWhereabouts.Downed => rest <= 0,
                _ => false,
            },
            CallWait = wait,
            OffersMount = !ranAway && out_ && body && horse.Distance <= HorseKeeper.MountRange,
            ShowOrders = !ranAway && (out_ || horse.Where is HorseWhereabouts.Ridden or HorseWhereabouts.Changing || downed && body),
            OffersStay = horse.Order != HorseOrder.Stay,
            CanOrder = !ranAway && out_,
            // also one that lies where it can't get up: at home its owner can help it up anywhere
            CanSendHome = !ranAway && (out_ || downed && body),
            ShowHelpUp = !ranAway && downed && horse.Chosen,
            CanHelpUp = !ranAway && downed && horse.Chosen && horse.Distance <= HorseKinds.ReviveRange,
            // the server keeps a name for one that it can read (HorseKeeper.Rename)
            CanRename = !horse.IsUnread && horse.NeedsPack.Length == 0,
            // the server refuses it for a horse that lies, rests or is ridden (HorseKeeper.Free); a runaway mount can still be set free
            CanSetFree = known && (ranAway || horse.Where is HorseWhereabouts.Home or HorseWhereabouts.Out),
            ShowLooks = horse.NeedsPack.Length == 0 && !view.Tamed && horse.Chosen,
            // the server refuses it for a horse that lies or is ridden (HorseKeeper.SetLivery)
            CanChangeLook = known && !ranAway && !view.Tamed && horse.Chosen && horse.Where is HorseWhereabouts.Home or HorseWhereabouts.Out,
            ShowArmor = armorHere,
            Worn = armorHere && horse.Armor.Length > 0 ? ArmorOffer.Of(horse.Armor, 1, false, horse.Livery, view) : null,
            // the server refuses it for a horse that is ridden or lies in the world (HorseKeeper.Dress)
            CanChangeArmor = known && !ranAway && armorHere && (horse.Where is HorseWhereabouts.Home or HorseWhereabouts.Out || downed && !body),
            // The rarest first, where one looks first. Nothing at all stands last: a quick click on the first picture never undresses a horse.
            Armors = [.. armors.OrderByDescending(a => a.Legendary)],
            ArmorNoteKey = armorNote,
        };
    }

    /// <summary>
    /// The dragon: called, sent home, named, dressed and set free as a horse is. She takes no orders, never falls, and rests between no two calls. What her gifts would be shown as is left out as
    /// long as they do nothing.
    /// </summary>
    private static WindowModel OfDragon(HorseView view, DragonCard dragon, bool armorHere)
    {
        var known = !dragon.IsUnread;
        var ranAway = known && dragon.RanAway;
        // Whatever goes between her owner's bag and her is noted with the mounts. While that can't be read, she keeps on what she wears (HorseKeeper.Returns, HorseKeeper.DressDragon).
        var keeps = view.Horses is [{ Livery: Unread.All }];
        var armors = dragon.ArmorStays ? [] : dragon.Armors.Where(a => a.Armor != dragon.Armor).GroupBy(a => a.Armor)
            .Select(a => ArmorOffer.OfDragon(a.Key, a.Sum(one => one.Count), a.Any(one => one.Waits), view)).ToList();
        var note = dragon.ArmorStays ? "own-dragon/armor-stays" : armors.Count == 0 ? DragonArmor.NoneToPick : "armor/pick";
        if (dragon is { Armor.Length: > 0, ArmorStays: false }) armors.Add(ArmorOffer.OfDragon("", 0, false, view));
        return new WindowModel
        {
            Page = WindowPage.Stable,
            Dragon = dragon,
            Note = ranAway ? "" : dragon.WhyNot,
            NoteKey = known && keeps ? "stable/unread-all" : ranAway ? "window/ran-away-note" : known && view.ShowPlaceLine && dragon.HomePlace == Guid.Empty ? "place/no-roost-note" : "",
            Metres = !ranAway && dragon is { Where: HorseWhereabouts.Out, Distance: >= 0 } ? (int)Math.Round(dragon.Distance) : null,
            IsRanAway = ranAway,
            CanMarkArea = ranAway,
            CanCall = known && !ranAway && dragon.WhyNot.Length == 0,
            OffersMount = !ranAway && dragon.Beside,
            ShowOrders = !ranAway && dragon.Where != HorseWhereabouts.Home,
            // the server refuses both while her owner is on her (OwnDragons.Home, OwnDragons.Free)
            CanSendHome = !ranAway && dragon.Where == HorseWhereabouts.Out,
            CanSetFree = known && (ranAway || dragon.Where != HorseWhereabouts.Ridden) && !(keeps && dragon.Armor.Length > 0),
            CanRename = known,
            ShowArmor = armorHere,
            Worn = armorHere && dragon.Armor.Length > 0 ? ArmorOffer.OfDragon(dragon.Armor, 1, false, view) : null,
            // the server refuses it while her owner is on her (OwnDragons.Dress)
            CanChangeArmor = known && !ranAway && !keeps && armorHere && dragon.Where != HorseWhereabouts.Ridden,
            Armors = armors,
            ArmorNoteKey = note,
        };
    }

    /// <summary>What a click asks the server for; null: nothing, it is the window's own.</summary>
    internal HorseRequest? AsksFor(StableClicked clicked) => clicked.What switch
    {
        StableClick.Call when Dragon is not null => new(OffersMount ? KitAsk.DragonMount : KitAsk.DragonCall, Horse: clicked.Horse),
        StableClick.Call => new(KitAsk.Call, Horse: clicked.Horse),
        StableClick.First => new(KitAsk.Call),
        StableClick.Order => new(OffersStay ? KitAsk.Stay : KitAsk.Follow),
        StableClick.SendHome => Dragon is null ? new(KitAsk.SendHome) : new(KitAsk.DragonHome, Horse: clicked.Horse),
        StableClick.HelpUp => new(KitAsk.Revive),
        StableClick.Look => new(KitAsk.Livery, clicked.Key),
        StableClick.Wear => new(Dragon is null ? KitAsk.Armor : KitAsk.DragonArmor, clicked.Key, clicked.Horse),
        StableClick.Free => new(Dragon is null ? KitAsk.Free : KitAsk.DragonFree, Horse: clicked.Horse),
        StableClick.MarkArea => new(KitAsk.MarkRunaway, Horse: clicked.Horse),
        StableClick.AssignPlace => new(KitAsk.AssignPlace, clicked.Key, clicked.Horse),
        StableClick.ClearPlace => new(KitAsk.UnassignPlace, Horse: clicked.Horse),
        StableClick.SetWander => new(KitAsk.SetWander, clicked.Key, clicked.Horse),
        _ => null,
    };

    /// <summary>The same for a new name, which may be written when another card is picked already.</summary>
    internal static HorseRequest Names(HorseView? view, Guid which, string name) => new(view?.Dragon?.Id == which ? KitAsk.DragonName : KitAsk.Rename, name, which);

    /// <summary>Whether somebody of this id has a card.</summary>
    internal static bool IsThere(HorseView? view, Guid which) => view is not null && (view.Dragon?.Id == which || view.Horses.Any(h => h.Id == which));

    /// <summary>This player sits on one of theirs: whoever pressed "Get on" needs the window no longer.</summary>
    internal static bool Sits(HorseView view) => view.Dragon is { Where: HorseWhereabouts.Ridden } || view.Horses.Any(h => h is { Where: HorseWhereabouts.Ridden, RiddenByYou: true });

    /// <summary>Seconds a fallen horse still rests.</summary>
    internal static double Rest(HorseCard horse, double secondsSinceView) => Math.Max(0, horse.RestSeconds - secondsSinceView);

    /// <summary>Health as a fraction; null when the server sent no maximum.</summary>
    internal static float? HealthOf(HorseCard horse) => horse.HealthMax > 0 ? Math.Clamp(horse.Health / (float)horse.HealthMax, 0f, 1f) : null;

    /// <summary>Seconds as "4:05", rounded up so it never says 0:00 while time is left.</summary>
    internal static string Clock(double seconds)
    {
        var whole = (int)Math.Ceiling(Math.Max(0, seconds));
        return $"{whole / 60}:{whole % 60:00}";
    }
}

/// <summary>
/// When the focus gets its place on the page: in the first picture of it. Opened by its key, the window first shows what the server said last, and that may be from before a long ride. So the
/// focus gets its place once more with the first word that is new, unless the player has pressed something by then.
/// </summary>
internal sealed class FirstFocus
{
    /// <summary>A word no older than this when the window opens is as good as a new one: the one that opened it (the horn, /horse) is.</summary>
    internal const long NewMs = 1000;

    private long _since;
    private volatile bool _placed, _done;

    internal void Opened(long now)
    {
        _since = now - NewMs;
        (_placed, _done) = (false, false);
    }

    /// <summary>In this picture, of what the server said at that time?</summary>
    internal bool Now(long said)
    {
        if (_done || _placed && said < _since) return false;
        (_placed, _done) = (true, said >= _since);
        return true;
    }

    internal void Pressed() => _done = true;
}

/// <summary>A button that has to be pressed twice, for what can't be undone. The first press arms it for a few seconds and only for that
/// horse. The second one doesn't count when it comes so soon that it is the other half of a double click.</summary>
internal sealed class SecondPress
{
    internal const long ArmedMs = 6000, TooSoonMs = 400;

    private Guid _what;
    private long _at = long.MinValue;

    internal bool Armed(Guid what, long now) => _at != long.MinValue && _what == what && now - _at < ArmedMs;

    /// <summary>True when this press is the one that does it.</summary>
    internal bool Press(Guid what, long now)
    {
        if (!Armed(what, now))
        {
            (_what, _at) = (what, now);
            return false;
        }
        if (now - _at < TooSoonMs) return false;
        Forget();
        return true;
    }

    internal void Forget() => _at = long.MinValue;
}
