// SPDX-License-Identifier: MIT
// What passes between a player's window and the server. The client only asks; the server, which takes the player from the connection,
// answers with the horses as they are and a line in that player's language.
using Kiln;

namespace WarHorse;

internal enum KitAsk : byte { Look, Call, SendHome, Follow, Stay, Revive, Rename, Livery, Free, Armor, Feel, DragonArmor, DragonCall, DragonMount, DragonHome, DragonName, DragonFree }

/// <summary>Client to server. <see cref="Text"/> is the new name, the chosen livery's key, the key of the armour to put on (empty: take it off),
/// or how much of a flight they want to feel (<see cref="FlightFeel"/>).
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

    /// <summary>One gift, 0 to 1.</summary>
    internal float Gift(HorseGift which) => (byte)(Gifts >> 8 * (int)which) / 255f;

    /// <summary>Only a later version of the mod knows it (<see cref="TamedHorse.IsAway"/>), or it can't be read.</summary>
    internal bool IsAway => Liveries.Find(Livery) is null;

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
    };

    internal void Encode(NetWriter w) => w.Guid(Id).Bool(Chosen).Byte((byte)Where).Byte((byte)Order).String(Name).String(Livery).String(Armor).Bool(ArmorStays)
        .Int32(Health).Int32(HealthMax).Single(Distance).Single(RestSeconds).Bool(RiddenByYou).Byte((byte)Rarity).UInt64(Gifts).Bool(FightsLater);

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

    internal void Encode(NetWriter w)
    {
        w.Guid(Id).String(Color).Bool(Calls).String(Name).Byte((byte)Where).Bool(Beside).Single(Distance).String(WhyNot).String(Armor).Bool(ArmorStays).Byte((byte)Armors.Count);
        foreach (var one in Armors) w.String(one.Armor).Int32(one.Count).Bool(one.Waits);
    }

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
}

/// <summary>Server to client: the player's horses as they are now, what was just said about one, and whether to open the window.</summary>
internal sealed record HorseView : INetMessage<HorseView>
{
    /// <summary>More than a stable can have (the setting <c>HorsesPerPlayer</c>).</summary>
    internal const int MostHorses = 64;
    private const int MostArmors = 64;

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

    internal static HorseView Of(IReadOnlyList<HorseState> horses, EntityId player, HorseRules rules, IReadOnlyList<ArmorChoice> armors) => new()
    {
        Tamed = rules.HorsesMustBeTamed,
        // One card for all of them is no count of anything.
        Stalls = horses is [{ Livery: Unread.All }] ? 1 : rules.HorsesPerPlayer,
        Armors = [.. armors.Take(MostArmors)],
        Hits = [.. HorseArmors.Hits.Select((_, tier) => (float)rules.HitsThroughArmor(tier))],
        Powers = rules.ArmorPowers,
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
        return view with { Horses = horses, Armors = armors, Hits = hits, Dragon = dragon };
    }
}

/// <summary>Server to the rider: show the riding keys, or take them away.</summary>
internal sealed record RideTipsMessage(bool Show) : INetMessage<RideTipsMessage>
{
    public void Encode(NetWriter w) => w.Bool(Show);

    public static RideTipsMessage Decode(ref NetReader r) => new(r.Bool());
}
