// SPDX-License-Identifier: MIT
// What passes between a player's window and the server. The client only asks; the server, which takes the player from the connection,
// answers with the horses as they are and a line in that player's language.
using Kiln;

namespace WarHorse;

internal enum KitAsk : byte { Look, Call, SendHome, Follow, Stay, Revive, Rename, Livery, Free, Armor, Feel, DragonArmor, DragonCall, DragonMount, DragonHome, DragonName, DragonFree, AssignPlace, UnassignPlace, MarkRunaway, SetWander }

/// <summary>Client to server. <see cref="Text"/> is the new name, the chosen livery's key, the key of the armour to put on (empty: take it off),
/// or how much of a flight or ride they want to feel (<see cref="FlightFeel"/>, <see cref="RideFeel"/>).
/// <see cref="Horse"/> says which one of the player's horses is called, named, dressed or set free, or which dragon is meant; everything else goes to the horse that is out.</summary>
internal sealed record HorseRequest(KitAsk Ask, string Text = "", Guid Horse = default) : INetMessage<HorseRequest>
{
    /// <summary>A name or a livery key is far shorter; anything longer is not from this mod's window.</summary>
    private const int MaxText = 128;

    public void Encode(NetWriter w) => w.Byte((byte)Ask).String(Text).Guid(Horse);

    public static HorseRequest Decode(ref NetReader r) => new((KitAsk)r.Byte(), r.String(MaxText), r.Guid());
}

/// <summary>One horse of the player, as the window draws it.</summary>
internal sealed record HorseCard
{
    public Guid Id { get; init; }
    /// <summary>The one that was called last: the window opens on it, unless that is the dragon (<see cref="DragonCard.Calls"/>).</summary>
    public bool Chosen { get; init; }
    public HorseWhereabouts Where { get; init; }
    public HorseOrder Order { get; init; }
    public string NeedsPack { get; init; } = "";
    public string Name { get; init; } = "";
    public string Livery { get; init; } = Liveries.Default;
    /// <summary>What it wears (<see cref="HorseArmors"/>); empty for nothing.</summary>
    public string Armor { get; init; } = "";
    /// <summary>... and it can't come off on this server.</summary>
    public bool ArmorStays { get; init; }
    public int Health { get; init; }
    public int HealthMax { get; init; }
    /// <summary>Metres, or -1 when the horse has no body near.</summary>
    public float Distance { get; init; } = -1;
    public float RestSeconds { get; init; }
    /// <summary>This player sits on their own horse (false while a friend does).</summary>
    public bool RiddenByYou { get; init; }
    public HorseRarity Rarity { get; init; }
    /// <summary>Speed, stamina, jump, turning, health, strength and flight, 0 to 255 (<see cref="HorseGift"/>).</summary>
    public ulong Gifts { get; init; }

    /// <summary>It goes for its owner's foes only once it has been home (<see cref="HorseState.FightsLater"/>).</summary>
    public bool FightsLater { get; init; }
    /// <summary>Food, Water and Rest shares packed 0..250 (<see cref="HorseHudMessage.Full"/>).</summary>
    public byte Food { get; init; } = HorseHudMessage.Full;
    public byte Water { get; init; } = HorseHudMessage.Full;
    public byte Rest { get; init; } = HorseHudMessage.Full;
    /// <summary>Assigned place id, or empty when none.</summary>
    public Guid HomePlace { get; init; }
    /// <summary>Formatted place description ("Stall in Home"), or empty when none.</summary>
    public string PlaceText { get; init; } = "";
    /// <summary>True while this mount has run away and waits to be won back.</summary>
    public bool RanAway { get; init; }
    /// <summary>True when this mount is set to stroll around its place by day.</summary>
    public bool Wanders { get; init; }

    /// <summary>One gift, 0 to 1.</summary>
    internal float Gift(HorseGift which) => (byte)(Gifts >> 8 * (int)which) / 255f;

    /// <summary>Only a later version of the mod knows it (<see cref="TamedHorse.IsAway"/>), or it can't be read.</summary>
    internal bool IsAway => NeedsPack.Length > 0 || Liveries.Find(Livery) is null;

    /// <summary>What is saved of it can't be read: all there is to show is that, and its name where that much could be read.</summary>
    internal bool IsUnread => Unread.Is(Livery);

    internal bool HasWings => (byte)(Gifts >> 8 * (int)HorseGift.Flight) > 0;

    internal static ulong Pack(HorseGifts gifts)
    {
        var all = One(gifts.Flight);
        for (var i = HorseGifts.Each.Count - 1; i >= 0; i--) all = all << 8 | One(HorseGifts.Each[i](gifts));
        return all;

        static ulong One(double gift) => (ulong)Math.Round(HorseGifts.Sound(gift) * 255);
    }

    internal static HorseCard Of(HorseState s, EntityId player) => new()
    {
        Id = s.Id,
        Chosen = s.Chosen,
        Where = s.Where,
        Order = s.Order,
        NeedsPack = s.NeedsPack ?? "",
        Name = s.Name ?? "",
        Livery = s.Livery,
        Armor = s.Armor ?? "",
        ArmorStays = s.ArmorStays,
        Health = s.Health,
        HealthMax = s.HealthMax,
        Distance = s.Distance is { } d ? (float)d : -1,
        RestSeconds = (float)Math.Max(0, s.RestsFor.TotalSeconds),
        RiddenByYou = s.Where == HorseWhereabouts.Ridden && s.Rider == player,
        Rarity = s.Gifts.Rarity,
        Gifts = Pack(s.Gifts),
        FightsLater = s.FightsLater,
        Food = HorseHudMessage.Pack(s.Care.Food),
        Water = HorseHudMessage.Pack(s.Care.Water),
        Rest = HorseHudMessage.Pack(s.Care.Rest),
        HomePlace = s.HomePlace ?? Guid.Empty,
        RanAway = s.RanAway,
    };

    internal void Encode(NetWriter w) => w.Guid(Id).Bool(Chosen).Byte((byte)Where).Byte((byte)Order).String(Name).String(Livery).String(Armor).Bool(ArmorStays)
        .Int32(Health).Int32(HealthMax).Single(Distance).Single(RestSeconds).Bool(RiddenByYou).Byte((byte)Rarity).UInt64(Gifts).Bool(FightsLater);

    internal void EncodeCare(NetWriter w) => w.Byte(Food).Byte(Water).Byte(Rest).Guid(HomePlace).String(PlaceText).Bool(RanAway).Bool(Wanders);

    internal static HorseCard Decode(ref NetReader r) => new()
    {
        Id = r.Guid(),
        Chosen = r.Bool(),
        Where = (HorseWhereabouts)r.Byte(),
        Order = (HorseOrder)r.Byte(),
        Name = r.String(256),
        Livery = r.String(64),
        Armor = r.String(64),
        ArmorStays = r.Bool(),
        Health = r.Int32(),
        HealthMax = r.Int32(),
        Distance = r.Single(),
        RestSeconds = r.Single(),
        RiddenByYou = r.Bool(),
        Rarity = (HorseRarity)r.Byte(),
        Gifts = r.UInt64(),
        FightsLater = r.Bool(),
    };

    internal HorseCard WithCare(ref NetReader r, bool withWander) => this with
    {
        Food = r.Byte(),
        Water = r.Byte(),
        Rest = r.Byte(),
        HomePlace = r.Guid(),
        PlaceText = r.String(1024),
        RanAway = r.Bool(),
        Wanders = withWander && r.Bool(),
    };
}

/// <summary>One stable place (bed, wide bed, stall or roost) shown on the F10 Places page.</summary>
internal sealed record PlaceCard
{
    public Guid Id { get; init; }
    public StablePieceKind Kind { get; init; }
    public string BaseName { get; init; } = "";
    public bool Sheltered { get; init; }
    public Guid MountId { get; init; }
    public bool IsDragon { get; init; }
    public string MountName { get; init; } = "";
    public string MountCoat { get; init; } = "";
    public string MountArmor { get; init; } = "";
    public bool Wanders { get; init; }

    internal bool IsAssigned => MountId != Guid.Empty;

    internal void Encode(NetWriter w) =>
        w.Guid(Id).Byte((byte)Kind).String(BaseName).Bool(Sheltered).Guid(MountId).Bool(IsDragon).String(MountName).String(MountCoat).String(MountArmor).Bool(Wanders);

    internal static PlaceCard Decode(ref NetReader r, bool withWander = true) => new()
    {
        Id = r.Guid(),
        Kind = (StablePieceKind)r.Byte(),
        BaseName = r.String(512),
        Sheltered = r.Bool(),
        MountId = r.Guid(),
        IsDragon = r.Bool(),
        MountName = r.String(128),
        MountCoat = r.String(64),
        MountArmor = r.String(64),
        Wanders = withWander && r.Bool(),
    };
}

/// <summary>The player's tamed dragon, for the stable window: how she is, what she wears, and what they have to give her.</summary>
internal sealed record DragonCard
{
    public Guid Id { get; init; }
    /// <summary>One of <see cref="DragonBook.Names"/>.</summary>
    public string Color { get; init; } = DragonBook.Names[0];
    /// <summary>What is saved of her can't be read: there is nothing to ask of her, and <see cref="WhyNot"/> says it.</summary>
    internal bool IsUnread => Unread.Is(Color);
    /// <summary>She was called last, and none of the horses: the window opens on her.</summary>
    public bool Calls { get; init; }
    /// <summary>The name her owner gave her; empty for none.</summary>
    public string Name { get; init; } = "";
    /// <summary>At home, out in the world, or with her owner on her back.</summary>
    public HorseWhereabouts Where { get; init; }
    /// <summary>She waits right beside them: there is nothing to call, they can get on.</summary>
    public bool Beside { get; init; }
    /// <summary>Metres, or -1 when she isn't out or somebody is on her.</summary>
    public float Distance { get; init; } = -1;
    /// <summary>Why she can't be called now, or why they can't get on when she waits beside them, in this player's language; empty: they can.</summary>
    public string WhyNot { get; init; } = "";
    /// <summary>What she wears (<see cref="DragonArmor.Key"/>); empty for nothing.</summary>
    public string Armor { get; init; } = "";
    /// <summary>This version has no item for what she wears: it can't go into a bag.</summary>
    public bool ArmorStays { get; init; }
    /// <summary>Her armour in the player's bag, and waiting for room there.</summary>
    public IReadOnlyList<ArmorChoice> Armors { get; init; } = [];
    public byte Food { get; init; } = HorseHudMessage.Full;
    public byte Water { get; init; } = HorseHudMessage.Full;
    public byte Rest { get; init; } = HorseHudMessage.Full;
    public Guid HomePlace { get; init; }
    public string PlaceText { get; init; } = "";
    public bool RanAway { get; init; }
    public bool Wanders { get; init; }

    internal void Encode(NetWriter w)
    {
        w.Guid(Id).String(Color).Bool(Calls).String(Name).Byte((byte)Where).Bool(Beside).Single(Distance).String(WhyNot).String(Armor).Bool(ArmorStays).Byte((byte)Armors.Count);
        foreach (var one in Armors) w.String(one.Armor).Int32(one.Count).Bool(one.Waits);
    }

    internal void EncodeCare(NetWriter w) => w.Byte(Food).Byte(Water).Byte(Rest).Guid(HomePlace).String(PlaceText).Bool(RanAway).Bool(Wanders);

    internal static DragonCard Decode(ref NetReader r)
    {
        var card = new DragonCard
        {
            Id = r.Guid(), Color = r.String(64), Calls = r.Bool(), Name = r.String(256), Where = (HorseWhereabouts)r.Byte(), Beside = r.Bool(), Distance = r.Single(), WhyNot = r.String(1024),
            Armor = r.String(64), ArmorStays = r.Bool(),
        };
        var armors = new ArmorChoice[Math.Min((int)r.Byte(), 8)];
        for (var i = 0; i < armors.Length; i++) armors[i] = new(r.String(64), r.Int32(), r.Bool());
        return card with { Armors = armors };
    }

    internal DragonCard WithCare(ref NetReader r, bool withWander) => this with
    {
        Food = r.Byte(),
        Water = r.Byte(),
        Rest = r.Byte(),
        HomePlace = r.Guid(),
        PlaceText = r.String(1024),
        RanAway = r.Bool(),
        Wanders = withWander && r.Bool(),
    };
}

/// <summary>Server to client: the player's horses as they are now, what was just said about one, and whether to open the window.</summary>
internal sealed record HorseView : INetMessage<HorseView>
{
    /// <summary>More than a stable can have (the setting <c>HorsesPerPlayer</c>).</summary>
    internal const int MostHorses = 64;
    private const int MostArmors = 64;
    internal int MessageLimit { get; init; } = int.MaxValue;
    private const byte CareVersionV1 = 24;
    private const byte CareVersionV2 = 25;
    private const byte CareVersion = 26;
    private const byte WithMissingPacks = 27;
    private const byte NeedFoodBit = 1 << 0, NeedWaterBit = 1 << 1, NeedRestBit = 1 << 2,
        AllNeedsBits = NeedFoodBit | NeedWaterBit | NeedRestBit;

    public bool Open { get; init; }
    /// <summary>The call that was asked for worked (<see cref="KitServer.Comes"/>): the window closes, so that the player sees who comes.</summary>
    public bool Close { get; init; }
    public bool Ready { get; init; } = true;
    /// <summary>Horses live in the wild here, and each keeps its coat. False: the first call gives one, and the window changes its look.</summary>
    public bool Tamed { get; init; } = true;
    /// <summary>How many horses a player can have here.</summary>
    public int Stalls { get; init; } = 1;
    /// <summary>In the order they came.</summary>
    public IReadOnlyList<HorseCard> Horses { get; init; } = [];
    public float CallWaitSeconds { get; init; }
    /// <summary>The armours the player has with them, and those that wait for room in the bag.</summary>
    public IReadOnlyList<ArmorChoice> Armors { get; init; } = [];
    /// <summary>How much of a hit gets through here with nothing on and with each tier of armour, as <see cref="HorseArmors.Hits"/>.</summary>
    public IReadOnlyList<float> Hits { get; init; } = [.. HorseArmors.Hits.Select(h => (float)h)];
    /// <summary>The legendary armours do something for their rider here (the setting <c>ArmourPowers</c>).</summary>
    public bool Powers { get; init; } = true;
    /// <summary>Their tamed dragon, after the horses; null for none.</summary>
    public DragonCard? Dragon { get; init; }
    /// <summary>The cards beside those of the horses.</summary>
    internal int Dragons => Dragon is null ? 0 : 1;
    /// <summary>The answer to the last thing asked, already in this player's language; empty for none.</summary>
    public string Line { get; init; } = "";
    public bool LineOk { get; init; } = true;
    /// <summary>Whether mount care needs are enabled on this server (shows active Food/Water/Rest bars on cards).</summary>
    public bool CareEnabled { get; init; }
    /// <summary>Whether Food, Water and Rest are individually active on this server.</summary>
    public bool CareFood { get; init; } = true;
    public bool CareWater { get; init; } = true;
    public bool CareRest { get; init; } = true;
    internal bool AnyCareActive => CareEnabled && (CareFood || CareWater || CareRest);
    public byte LowPercent { get; init; } = (byte)(CareNumbers.WarnBelow * 100);
    public byte UrgentPercent { get; init; } = (byte)(CareNumbers.PulseBelow * 100);
    /// <summary>Whether the Places page and place labels should be shown in F10.</summary>
    public bool ShowPlaceLine { get; init; }
    /// <summary>Whether the per-mount home wandering switch should be shown in F10.</summary>
    public bool CanWander { get; init; }
    /// <summary>When opened from a bed prompt in the world, opens directly on the Places page with this place chosen.</summary>
    public Guid OpenPlaceId { get; init; }
    /// <summary>Stable places visible to this player (their own assigned places + empty places they can build at).</summary>
    public IReadOnlyList<PlaceCard> Places { get; init; } = [];

    internal static HorseView Of(IReadOnlyList<HorseState> horses, EntityId player, HorseRules rules, IReadOnlyList<ArmorChoice> armors) => new()
    {
        Tamed = rules.HorsesMustBeTamed,
        // One card for all of them is no count of anything.
        Stalls = horses is [{ Livery: Unread.All }] ? 1 : rules.HorsesPerPlayer,
        Armors = [.. armors.Take(MostArmors)],
        Hits = [.. HorseArmors.Hits.Select((_, tier) => (float)rules.HitsThroughArmor(tier))],
        Powers = rules.ArmorPowers,
        CareEnabled = rules.Care.AnyNeedActive,
        CareFood = rules.Care.IsActive(CareNeedKind.Food),
        CareWater = rules.Care.IsActive(CareNeedKind.Water),
        CareRest = rules.Care.IsActive(CareNeedKind.Rest),
        LowPercent = (byte)Math.Clamp(rules.CareSection.StatsFallBelow, 25, 75),
        UrgentPercent = (byte)Math.Clamp(rules.CareSection.UrgentBelow, 5, 25),
        ShowPlaceLine = rules.Care.AnyNeedActive || rules.MountsLiveAtTheirPlace,
        CanWander = rules.MountsLiveAtTheirPlace && rules.MountsMayWanderAtHome,
        Horses = [.. horses.Take(MostHorses).Select(h => HorseCard.Of(h, player))],
        // One wait for all of them.
        CallWaitSeconds = (float)horses.Select(h => Math.Max(0, h.CallReadyIn.TotalSeconds)).DefaultIfEmpty().Max(),
    };

    public void Encode(NetWriter w)
    {
        w.Bool(Open).Bool(Close).Bool(Ready).Bool(Tamed).Bool(Powers).Int32(Stalls).Single(CallWaitSeconds).String(Line).Bool(LineOk).Byte((byte)Horses.Count);
        foreach (var horse in Horses) horse.Encode(w);
        w.Byte((byte)Armors.Count);
        foreach (var one in Armors) w.String(one.Armor).Int32(one.Count).Bool(one.Waits);
        w.Byte((byte)Hits.Count);
        foreach (var hit in Hits) w.Single(hit);
        w.Bool(Dragon is not null);
        Dragon?.Encode(w);
        // Old clients stop here. Keep their entire view intact, even with several horses and a dragon.
        // Keep the existing wire format when no pack is missing, including for a full stable.
        var missing = Horses.Any(h => h.NeedsPack.Length > 0);
        w.Byte(missing ? WithMissingPacks : CareVersion);
        foreach (var horse in Horses)
        {
            horse.EncodeCare(w);
            if (missing) w.String(horse.NeedsPack);
        }
        Dragon?.EncodeCare(w);
        var activeNeeds = (byte)((CareFood ? NeedFoodBit : 0) | (CareWater ? NeedWaterBit : 0) | (CareRest ? NeedRestBit : 0));
        w.Bool(CareEnabled).Byte(activeNeeds).Byte(LowPercent).Byte(UrgentPercent).Bool(ShowPlaceLine).Bool(CanWander).Guid(OpenPlaceId);
        // Places have no stable-size limit. Keep the clicked bed in even a very large base.
        var cards = new NetWriter();
        var count = 0;
        var length = 0;
        var budget = MessageLimit - w.Length - sizeof(ushort);
        // Reserve room for the clicked bed without moving it between opening and the next refresh.
        NetWriter? reserved = null;
        if (OpenPlaceId != Guid.Empty && Places.FirstOrDefault(p => p.Id == OpenPlaceId) is { } opened)
        {
            reserved = new NetWriter();
            opened.Encode(reserved);
            if (reserved.Length > budget) reserved = null;
        }
        foreach (var place in Places)
        {
            if (place.Id == OpenPlaceId) reserved = null;
            place.Encode(cards);
            if (count >= ushort.MaxValue - (reserved is null ? 0 : 1) || cards.Length + (reserved?.Length ?? 0) > budget) break;
            length = cards.Length;
            count++;
        }
        w.UInt16((ushort)(count + (reserved is null ? 0 : 1))).Raw(cards.WrittenSpan[..length]);
        if (reserved is not null) w.Raw(reserved.WrittenSpan);
    }

    public static HorseView Decode(ref NetReader r)
    {
        var view = new HorseView
        {
            Open = r.Bool(),
            Close = r.Bool(),
            Ready = r.Bool(),
            Tamed = r.Bool(),
            Powers = r.Bool(),
            Stalls = r.Int32(),
            CallWaitSeconds = r.Single(),
            Line = r.String(1024),
            LineOk = r.Bool(),
        };
        var horses = new HorseCard[Math.Min((int)r.Byte(), MostHorses)];
        for (var i = 0; i < horses.Length; i++) horses[i] = HorseCard.Decode(ref r);
        var armors = new ArmorChoice[Math.Min((int)r.Byte(), MostArmors)];
        for (var i = 0; i < armors.Length; i++) armors[i] = new(r.String(64), r.Int32(), r.Bool());
        var hits = new float[Math.Min((int)r.Byte(), MostArmors)];
        for (var i = 0; i < hits.Length; i++) hits[i] = r.Single();
        var dragon = r.Bool() ? DragonCard.Decode(ref r) : null;
        // The game may add up to three zero bytes to a v23 message.
        if (r.Remaining <= 3)
            return view with { Horses = horses, Armors = armors, Hits = hits, Dragon = dragon };
        var careVer = r.Byte();
        if (careVer is not (CareVersionV1 or CareVersionV2 or CareVersion or WithMissingPacks))
            return view with { Horses = horses, Armors = armors, Hits = hits, Dragon = dragon };
        var withWander = careVer >= CareVersionV2;
        var withNeedMask = careVer >= CareVersion;
        for (var i = 0; i < horses.Length; i++)
        {
            horses[i] = horses[i].WithCare(ref r, withWander);
            if (careVer >= WithMissingPacks) horses[i] = horses[i] with { NeedsPack = r.String(1024) };
        }
        if (dragon is not null) dragon = dragon.WithCare(ref r, withWander);
        var careEnabled = r.Bool();
        var activeNeeds = withNeedMask ? r.Byte() : AllNeedsBits;
        var low = r.Byte();
        var urgent = r.Byte();
        var showPlaceLine = r.Bool();
        var canWander = withWander && r.Bool();
        var openPlaceId = r.Guid();
        var count = r.UInt16();
        var places = count == 0 ? Array.Empty<PlaceCard>() : new PlaceCard[count];
        for (var i = 0; i < places.Length; i++) places[i] = PlaceCard.Decode(ref r, withWander);
        return view with
        {
            Horses = horses, Armors = armors, Hits = hits, Dragon = dragon,
            CareEnabled = careEnabled,
            CareFood = (activeNeeds & NeedFoodBit) != 0,
            CareWater = (activeNeeds & NeedWaterBit) != 0,
            CareRest = (activeNeeds & NeedRestBit) != 0,
            LowPercent = low, UrgentPercent = urgent,
            ShowPlaceLine = showPlaceLine, CanWander = canWander, OpenPlaceId = openPlaceId, Places = places,
        };
    }
}

/// <summary>Server to the rider: show the riding keys for this mount, or take them away.</summary>
internal sealed record RideTipsMessage(bool Show, string Mount = "") : INetMessage<RideTipsMessage>
{
    private const byte WithMount = 1;

    public void Encode(NetWriter w)
    {
        w.Bool(Show);
        if (Mount is { Length: > 0 }) w.Byte(WithMount).String(Mount);
    }

    public static RideTipsMessage Decode(ref NetReader r)
    {
        var show = r.Bool();
        // A v23 message is one bool, possibly padded by the game with up to three zero bytes.
        var mount = r.Remaining > 1 && r.Byte() == WithMount ? r.String(64) : "";
        return new(show, mount);
    }
}
