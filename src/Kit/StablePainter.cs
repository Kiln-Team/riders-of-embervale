// SPDX-License-Identifier: MIT
// The stable window's page: the cards of all horses, and under them everything about the picked one. It says what was clicked and does
// nothing itself. It draws with a pen that knows only boxes, words, pictures and buttons, so a test can draw the page without a game.
#pragma warning disable KILNX033  // text styles, button kinds and colour tokens of the game look
using Kiln;

namespace WarHorse;

/// <summary>What the page is made with. Everything is in units from the page's upper left corner.</summary>
internal interface IStablePen
{
    void Fill(Box at, Color color);
    void Fill(Box at, UiToken token);
    /// <summary>One colour on the left that turns into the other on the right.</summary>
    void Blend(Box at, Color from, Color to);
    void Line(Box around, Color color, float thickness);
    void Picture(string path, Box at, Color? tint = null);
    /// <summary>The mod has this picture.</summary>
    bool Has(string path);
    /// <summary>The picture of an armour's item (<see cref="HorseArmors.ItemOf"/>).</summary>
    void Armor(string armor, Box at);
    void Say(string words, float x, float y, GameTextStyle style, float size, Color? ink = null, TextAlign align = TextAlign.Left);
    float WidthOf(string words, GameTextStyle style, float size);
    /// <summary>The words, or their start and "…" where they don't fit.</summary>
    string Fit(string words, GameTextStyle style, float size, float width);
    /// <summary>At most two lines.</summary>
    void Lines(string words, Box at, float size, Color ink);
    /// <summary>A part of the page that can be clicked, and what the pointer or the focus does there.</summary>
    (bool Clicked, bool Hovered) Hit(string id, Box at, bool focus = false, bool disabled = false);
    /// <summary>The keyboard or a controller stands on the last <see cref="Hit"/>.</summary>
    bool Focused { get; }
    /// <summary>The outline of what the keyboard or a controller stands on, if it stands on the last <see cref="Hit"/>.</summary>
    void FocusRing(Box at);
    float ButtonWidth(string label, bool compact);
    bool Button(string id, string label, Box at, UiButtonKind kind, bool disabled = false, bool compact = false, bool focus = false);
    /// <summary>The key that closes the window, on the left; true when it was clicked.</summary>
    bool Hints(Box at, bool canPick);
    /// <summary>From here to <see cref="EndScroll"/> all is drawn from the upper left corner of a part that scrolls when its contents are higher.</summary>
    void BeginScroll(Box at, float contents);
    /// <summary>Right after a <see cref="Hit"/> in there: it scrolls just so far that this one is in sight.</summary>
    void Shows();
    void EndScroll();
}

internal enum StableClick { None, Pick, Call, First, Order, SendHome, HelpUp, Name, Free, Look, Armor, Wear, Close, MarkArea, TabMounts, TabPlaces, PickPlace, AssignPlace, ClearPlace, SetWander }

/// <summary>What was clicked, on which horse, and which look or armour (<see cref="StableClick.Wear"/> without one: take off what it wears).</summary>
internal readonly record struct StableClicked(StableClick What, Guid Horse = default, string Key = "");

/// <summary>What the page shows beside the horses themselves.</summary>
/// <param name="Line">What the server said last, while it is worth showing.</param>
/// <param name="Keys">The riding keys, for the line that is free otherwise.</param>
/// <param name="AsksToFree">"Set free" was pressed once.</param>
/// <param name="Naming">The name is being written where the buttons are otherwise: the window draws that itself.</param>
/// <param name="Dressing">The armours to choose from are there, where the gifts and the buttons are otherwise.</param>
/// <param name="Refocus">They have just come or gone: the focus goes to the first of them, or back to what the horse wears.</param>
/// <param name="Fresh">The window has just opened (<see cref="FirstFocus"/>): the focus gets its place.</param>
/// <param name="OnPlaces">True while the player is viewing the Places page.</param>
/// <param name="PickedPlace">Selected place on the Places page, or empty for the first place.</param>
internal readonly record struct StableSays(string Line = "", bool LineOk = true, string Keys = "", bool AsksToFree = false, bool Naming = false, bool Fresh = false,
    bool Dressing = false, bool Refocus = false, bool OnPlaces = false, Guid PickedPlace = default);

internal sealed class StablePainter(Func<string, object[], string> text)
{
    internal static readonly IReadOnlyList<Color> Rarities =
        [Color.FromRgba(0xb9b6a8_ff), Color.FromRgba(0x7fbf5f_ff), Color.FromRgba(0x5fa0e0_ff), Color.FromRgba(0xb684ea_ff), Color.FromRgba(0xf2a144_ff)];

    /// <summary>The colour of a legendary horse, and of armour that is as rare.</summary>
    internal static readonly Color Legendary = Rarities[(int)HorseRarity.Legendary];

    internal static readonly Color Ink = Color.FromRgba(0xfffbec_ff), Quiet = Color.FromRgba(0xc0cdd5_ff), Faint = Color.FromRgba(0xa8b2c2_ff), Off = Color.FromRgba(0xa8b2c2_58),
        Good = Color.FromRgba(0xa2f09b_ff), Busy = Color.FromRgba(0x9fd0ee_ff), Bad = Color.FromRgba(0xf0b870_ff), Icon = Color.FromRgba(0xe9dfc2_ff);
    /// <summary>The bar for the gift for flying.</summary>
    internal static readonly Color WingFrom = Color.FromRgba(0x7fa8c8_ff), WingTo = Color.FromRgba(0xd4ecff_ff);
    private static readonly Color Groove = Color.FromRgba(0x0f1219_ff), GiftFrom = Color.FromRgba(0xb98f4c_ff), GiftTo = Color.FromRgba(0xf3d692_ff), Middle = Color.FromRgba(0xfffbec_99);

    private static readonly HorseGift[] Gifts = Enum.GetValues<HorseGift>();
    /// <summary>In the order of <see cref="HorseGift"/> and of <see cref="HorseRarity"/>.</summary>
    internal static readonly string[] GiftKeys = ["gift/speed", "gift/stamina", "gift/jump", "gift/turning", "gift/health", "gift/strength", "gift/flight"],
        // What each does in the air, for one with wings.
        AirGiftKeys = ["air-gift/speed", "air-gift/stamina", "air-gift/jump", "air-gift/turning", "air-gift/health", "air-gift/strength", "air-gift/flight"],
        RarityKeys = ["rarity/common", "rarity/uncommon", "rarity/rare", "rarity/epic", "rarity/legendary"];
    private readonly List<(string Id, string Label, StableClick Click, UiButtonKind Kind, bool On, bool Focus)> _buttons = [];

    private IStablePen _pen = null!;
    private StableLayout _at = null!;

    private string T(string key, params object[] args) => text(key, args);
    /// <summary>A line about this one, in its animal's words.</summary>
    private string T(HorseCard about, string key, params object[] args) => text(about.NeedsPack.Length > 0 ? key : Mounts.Of(about.Livery).Words[key], args);

    /// <summary>The count of the stalls, in the words that all in them share; of more than one kind they are neutral ones.</summary>
    private static string CountKey(HorseView view)
    {
        string? key = null;
        foreach (var one in view.Horses)
        {
            if (one.NeedsPack.Length > 0) return WarHorse.Words.Any + "stable/count";
            var its = Mounts.Of(one.Livery).Words["stable/count"];
            if (key is not null && its != key) return WarHorse.Words.Any + "stable/count";
            key = its;
        }
        return key ?? "stable/count";
    }

    private (Mount? Of, IReadOnlyList<Livery> Coats) _looks;

    /// <summary>The coats this one can change into (<see cref="Liveries.Changes"/>). Kept: it is asked for every frame.</summary>
    private IReadOnlyList<Livery> LooksOf(Mount mount)
    {
        if (_looks.Of != mount) _looks = (mount, [.. Liveries.All.Where(l => Liveries.Changes(mount, Mounts.Of(l.Key)))]);
        return _looks.Coats;
    }

    /// <summary>What an unnamed horse is called: by its coat, which tells it from the others.</summary>
    internal static string NameOf(HorseCard horse, Func<string, object[], string> text) => horse.Name.Length > 0 ? horse.Name : text(CoatOf(horse), []);

    private static string CoatOf(HorseCard horse) => horse.NeedsPack.Length > 0 ? "any:horse/kind" : horse.Livery == Unread.All ? "stable/yours" : Liveries.CoatKeyOf(horse.Livery);

    /// <summary>The horse in what it wears, where there is such a picture ("bay-t2", "bay-bare"), else the one of its coat: that shows it in the
    /// armour that horses of this coat wore before armour was a thing of its own.</summary>
    internal static string PortraitOf(HorseCard horse, Func<string, bool> has)
    {
        var coat = Liveries.Find(horse.Livery)?.Portrait ?? Liveries.Default;
        var dressed = $"icons/portraits/{coat}-{(horse.Armor.Length > 0 ? horse.Armor : "bare")}.png";
        return has(dressed) ? dressed : PortraitOf(coat, has);
    }

    /// <summary>The picture of a coat. One that has none shows as its animal's first coat does, where that one has a picture: never as another animal.</summary>
    private static string PortraitOf(string coat, Func<string, bool> has)
    {
        var own = $"icons/portraits/{Liveries.Find(coat)?.Portrait ?? coat}.png";
        if (has(own)) return own;
        var first = $"icons/portraits/{Mounts.Of(coat).Coats[0].Key}.png";
        return has(first) ? first : own;
    }

    /// <summary>The picture of a coat to choose from. A pegasus is shown as it comes to whoever picks it: with nothing on.</summary>
    internal static string PictureOf(string coat, Func<string, bool> has) =>
        $"icons/portraits/{coat}-bare.png" is var bare && HorseModels.Made.IsBare(coat, null) && has(bare) ? bare : PortraitOf(coat, has);

    internal static string IconOf(HorseGift gift, bool small) => $"icons/gifts/{gift.ToString().ToLowerInvariant()}{(small ? "-small" : "")}.png";

    /// <summary>The picture of a need: an apple, a drop, a moon. White, and tinted where it is drawn.</summary>
    internal static string IconOf(CareNeedKind need, bool small) => $"icons/needs/{CareNeeds.KeyOf(need)}{(small ? "-small" : "")}.png";

    /// <param name="secondsSinceView">How old the server's word is.</param>
    internal StableClicked Draw(IStablePen pen, StableLayout at, HorseView view, WindowModel model, StableSays says, double secondsSinceView)
    {
        (_pen, _at) = (pen, at);
        var clicked = default(StableClicked);
        if (Head(view, says) is { } tab && tab != StableClick.None) clicked = new(tab);
        if (says.OnPlaces && (view.ShowPlaceLine || view.Places.Count > 0))
        {
            if (DrawPlaces(view, says) is { What: not StableClick.None } placed) clicked = placed;
            if (pen.Hints(at.Hints, view.Places.Count > 0)) clicked = new(StableClick.Close);
            return clicked;
        }
        var cardWander = default(StableClicked);
        string? wanderHover = null;
        if (Cards(view, model, says, secondsSinceView, ref cardWander, ref wanderHover) is { } picked) clicked = new(StableClick.Pick, picked);
        if (cardWander.What != StableClick.None) clicked = cardWander;
        pen.Fill(new(0, at.Lower, at.Width, 1), UiToken.Rule);
        var about = model.Picked != Guid.Empty;
        var place = about && model.ShowArmor ? ArmorPlace(model, says) : default;
        if (place.Clicked) clicked = new(StableClick.Armor, model.Picked);
        ArmorOffer? shown = null;
        HorseGift? gift = null;
        if (says.Dressing)
        {
            if (about && ArmorRows(model, says, out shown) is { What: not StableClick.None } chosen) clicked = chosen;
        }
        else if (model.Horse is { } horse)
        {
            gift = Words(horse);
            if (model.ShowLooks && Looks(horse, model) is { } look) clicked = new(StableClick.Look, horse.Id, look);
        }
        About(view, model, says, place.Pointed, shown, gift, wanderHover);
        if (says.Dressing && about) ArmorLine(model, shown);
        if (!says.Naming && !says.Dressing && Buttons(model, says) is var pressed && pressed != StableClick.None) clicked = new(pressed, model.Picked);
        if (pen.Hints(at.Hints, view.Horses.Count + view.Dragons > 1)) clicked = new(StableClick.Close);
        return clicked;
    }

    private StableClick Head(HorseView view, StableSays says)
    {
        _pen.Picture("icons/war-horn.png", new(0, 0, StableLayout.HeadHeight, StableLayout.HeadHeight));
        var title = T("stable/title");
        _pen.Say(title, StableLayout.HeadHeight + 16, 2, GameTextStyle.UiWindowTitle, 40);
        var tabClick = StableClick.None;
        if (view.ShowPlaceLine || view.Places.Count > 0)
        {
            var x = StableLayout.HeadHeight + 16 + _pen.WidthOf(title, GameTextStyle.UiWindowTitle, 40) + 28;
            if (Tab("##tab-mounts", T("window/tab-mounts"), ref x, !says.OnPlaces)) tabClick = StableClick.TabMounts;
            x += 10;
            if (Tab("##tab-places", T("window/tab-places"), ref x, says.OnPlaces)) tabClick = StableClick.TabPlaces;
        }
        if (says.OnPlaces)
        {
            if (view.Places.Count > 0)
            {
                var label = view.Places.Count == 1 ? T("place/count-one") : T("place/count", view.Places.Count);
                _pen.Say(label, _at.Width, 14, GameTextStyle.UiControl, 22, Quiet, TextAlign.Right);
            }
        }
        else if (view.Stalls > 1)
        {
            // One stall holds no count worth reading.
            _pen.Say(T(CountKey(view), view.Horses.Count, Math.Max(view.Stalls, view.Horses.Count)), _at.Width, 14, GameTextStyle.UiControl, 22, Quiet, TextAlign.Right);
        }
        return tabClick;

        bool Tab(string id, string label, ref float x, bool active)
        {
            var w = _pen.WidthOf(label, GameTextStyle.UiControl, 20) + 28;
            var box = new Box(x, 8, w, 34);
            var (hit, hovered) = _pen.Hit(id, box);
            _pen.Fill(box, active ? UiToken.Selected : hovered ? UiToken.Hover : UiToken.PanelDark);
            _pen.Line(box, active ? Color.FromRgba(0xf5c558_ff) : Color.FromRgba(0x5c5d6a_ff), active ? 2 : 1);
            _pen.Say(label, box.X + box.Width / 2, box.Y + 5, GameTextStyle.UiControl, 20, active ? Ink : Quiet, TextAlign.Center);
            _pen.FocusRing(box);
            x += w;
            return hit;
        }
    }

    // ------------------------------------------------------------------------------------------------------------- the cards

    private Guid? Cards(HorseView view, WindowModel model, StableSays says, double seconds, ref StableClicked wanderClick, ref string? wanderHover)
    {
        Guid? picked = null;
        _pen.BeginScroll(_at.Cards, _at.CardsHeight);
        for (var i = 0; i < _at.Cells; i++)
        {
            var at = _at.Card(i);
            // The dragon's card stands after the horses', in the place of an empty stall where one would be.
            if (i == view.Horses.Count && view.Dragon is { } dragon)
            {
                if (DragonPlace(at, dragon, model.Dragon is not null, says.Fresh, model.Focus == WindowFocus.Card, view, ref wanderClick, ref wanderHover)) picked = dragon.Id;
                continue;
            }
            if (i >= view.Horses.Count)
            {
                _pen.Fill(at, Color.FromRgba(0x202431_55));
                _pen.Line(at, Color.FromRgba(0x5c5d6a_88), 1);
                _pen.Say(T("stable/empty"), at.X + at.Width / 2, at.Y + at.Height / 2 - 13, GameTextStyle.UiControl, 21, Faint, TextAlign.Center);
                continue;
            }
            var horse = view.Horses[i];
            var mine = horse.Id == model.Horse?.Id;
            if (Card(at, horse, mine, says.Fresh, model.Focus == WindowFocus.Card, seconds, view, ref wanderClick, ref wanderHover)) picked = horse.Id;
        }
        _pen.EndScroll();
        return picked;
    }

    /// <param name="opens">The window has just been opened: the card it opens with is in sight, however many there are.</param>
    /// <param name="focus">And that card has the focus.</param>
    private bool Card(Box at, HorseCard horse, bool picked, bool opens, bool focus, double seconds, HorseView view, ref StableClicked wanderClick, ref string? wanderHover)
    {
        var showSwitch = view.ShowPlaceLine && view.CanWander && !horse.IsUnread && !horse.IsAway && !horse.RanAway && horse.HomePlace != Guid.Empty;
        var cardHit = showSwitch ? at with { Height = _at.PlaceRowY - 3 } : at;
        var (clicked, hovered) = _pen.Hit($"##horse-{horse.Id:N}", cardHit, opens && picked && focus);
        if (opens && picked) _pen.Shows();
        _pen.Fill(at, picked ? UiToken.Selected : hovered ? UiToken.Hover : UiToken.PanelDark);
        _pen.Line(at, Color.FromRgba(0x5c5d6a_ff), 1);
        _pen.Fill(at with { Width = 5 }, RarityOf(horse));
        if (picked) _pen.Line(at, Color.FromRgba(0xf5c558_ff), 3);
        _pen.FocusRing(new(at.X + 3, at.Y + 3, at.Width - 6, at.Height - 6));
        if (picked && hovered && AsksForFood(view, horse)) wanderHover = Eats.KeyOf(Mounts.Of(horse.Livery), false);

        // There is no picture of one that this version doesn't know, and that of a horse would be wrong.
        if (!horse.IsAway) _pen.Picture(PortraitOf(horse, _pen.Has), new(at.X + 18, at.Y + 14, StableLayout.Portrait, StableLayout.Portrait));
        float x = at.X + 18 + StableLayout.Portrait + 12, right = at.Right - 14;
        var two = CardName(NameOf(horse, text), horse.Name.Length == 0, x, at.Y, right - x);
        var status = CardStatus.Of(horse, WindowModel.Rest(horse, seconds));
        _pen.Say(_pen.Fit(T(horse, status.Key, status.Args), GameTextStyle.UiControl, 20, right - x), x, at.Y + (two ? 58 : 48), GameTextStyle.UiControl, 20, InkOf(status.Tone));
        if (WindowModel.HealthOf(horse) is { } health)
        {
            var c = HorseHudColors.Now.Health;
            Meter(new(x, at.Y + (two ? 90 : 83), right - x, 13), health, c.Empty, c.Fill, c.End);
        }
        // Of one that can't be read nobody knows what it was born with.
        foreach (var gift in Gifts)
        {
            if (horse.IsUnread || gift == HorseGift.Flight && !horse.HasWings) continue;
            var place = _at.CardGift((int)gift);
            Gift(gift, new(at.X + place.X, at.Y + place.Y, place.Width, place.Height), 35, 12, horse.Gift(gift));
        }
        if (!horse.IsUnread && !horse.IsAway)
            CardCareAndPlace(at, horse.Id, isDragon: false, horse.HomePlace, horse.RanAway, horse.Wanders, horse.Food, horse.Water, horse.Rest, horse.PlaceText, view, ref wanderClick, ref wanderHover);
        return clicked;
    }

    /// <summary>The size of a card's name, and the smallest it gets before it is cut.</summary>
    private const float NameSize = 25, SmallestName = 20;

    /// <summary>The name at the head of a card, <paramref name="width"/> wide at most: smaller first, and only then cut. What one without a
    /// name of its own is called is never cut: where it is too long even so, it takes two lines.</summary>
    /// <returns>It took two lines.</returns>
    private bool CardName(string name, bool unnamed, float x, float top, float width)
    {
        const GameTextStyle Style = GameTextStyle.UiListName;
        var wide = _pen.WidthOf(name, Style, NameSize);
        var size = wide <= width ? NameSize : Math.Max(SmallestName, MathF.Floor(NameSize * width / wide));
        if (unnamed && _pen.WidthOf(name, Style, size) > width)
        {
            var space = name.LastIndexOf(' ');
            while (space > 0 && _pen.WidthOf(name[..space], Style, size) > width) space = name.LastIndexOf(' ', space - 1);
            if (space > 0)
            {
                _pen.Say(name[..space], x, top + 10, Style, size);
                _pen.Say(_pen.Fit(name[(space + 1)..], Style, size, width), x, top + 34, Style, size);
                return true;
            }
        }
        // A smaller one stands in the middle of the line.
        _pen.Say(_pen.Fit(name, Style, size, width), x, top + 17 + (NameSize - size) / 2, Style, size);
        return false;
    }

    /// <summary>Her card, laid out as a horse's: her portrait, her name, where she is, and what she wears.</summary>
    private bool DragonPlace(Box at, DragonCard dragon, bool picked, bool opens, bool focus, HorseView view, ref StableClicked wanderClick, ref string? wanderHover)
    {
        var showSwitch = view.ShowPlaceLine && view.CanWander && !dragon.IsUnread && !dragon.RanAway && dragon.HomePlace != Guid.Empty;
        var cardHit = showSwitch ? at with { Height = _at.PlaceRowY - 3 } : at;
        var (clicked, hovered) = _pen.Hit($"##dragon-{dragon.Id:N}", cardHit, opens && picked && focus);
        if (opens && picked) _pen.Shows();
        _pen.Fill(at, picked ? UiToken.Selected : hovered ? UiToken.Hover : UiToken.PanelDark);
        _pen.Line(at, Color.FromRgba(0x5c5d6a_ff), 1);
        _pen.Fill(at with { Width = 5 }, Legendary);
        if (picked) _pen.Line(at, Color.FromRgba(0xf5c558_ff), 3);
        _pen.FocusRing(new(at.X + 3, at.Y + 3, at.Width - 6, at.Height - 6));
        if (picked && hovered && view.AnyCareActive && view.CareFood && !dragon.IsUnread && !dragon.RanAway) wanderHover = Eats.Meat;

        var portrait = new Box(at.X + 18, at.Y + 14, StableLayout.Portrait, StableLayout.Portrait);
        if (PortraitOf(dragon, _pen.Has) is { } picture) _pen.Picture(picture, portrait);
        else ArmorPicture(dragon.Armor, true, portrait);
        float x = portrait.Right + 12, right = at.Right - 14;
        var two = CardName(DragonName(dragon), dragon.Name.Length == 0, x, at.Y, right - x);
        var (where, ink) = dragon.Where switch
        {
            _ when dragon.IsUnread => (T("window/unread"), Bad),
            _ when dragon.RanAway => (T("window/ran-away"), Bad),
            HorseWhereabouts.Ridden => (T("own-dragon/riding"), Busy),
            HorseWhereabouts.Out => (T(DragonArmor.SheIsOut), Good),
            _ => (T("window/home"), Quiet),
        };
        _pen.Say(_pen.Fit(where, GameTextStyle.UiControl, 20, right - x), x, at.Y + (two ? 58 : 48), GameTextStyle.UiControl, 20, ink);
        if (dragon.IsUnread) return clicked;
        var first = _at.CardGift(0);
        var wears = dragon.Armor.Length == 0 ? T("own-dragon/bare") : T(dragon.Armor == DragonArmor.Key ? DragonArmor.NameKey : "armor/unknown");
        _pen.Say(_pen.Fit(wears, GameTextStyle.UiControl, 21, at.Width - 32), at.X + first.X, at.Y + first.Y, GameTextStyle.UiControl, 21, dragon.Armor.Length > 0 ? Legendary : Faint);
        CardCareAndPlace(at, dragon.Id, isDragon: true, dragon.HomePlace, dragon.RanAway, dragon.Wanders, dragon.Food, dragon.Water, dragon.Rest, dragon.PlaceText, view, ref wanderClick, ref wanderHover);
        return clicked;
    }

    private const float CompactSwitchWidth = 56, CompactSwitchHeight = 22;

    private static readonly Color CareWarnFrom = Color.FromRgba(0xc97b2e_ff), CareWarnTo = Color.FromRgba(0xf5b858_ff),
        CareCritFrom = Color.FromRgba(0xb53c32_ff), CareCritTo = Color.FromRgba(0xf07264_ff),
        FoodFrom = Color.FromRgba(0xb8863c_ff), FoodTo = Color.FromRgba(0xf0c96a_ff),
        WaterFrom = Color.FromRgba(0x3e7fb5_ff), WaterTo = Color.FromRgba(0x7fd0ff_ff),
        RestFrom = Color.FromRgba(0x7c6cb8_ff), RestTo = Color.FromRgba(0xc4b5f5_ff);

    private void CardCareAndPlace(Box at, Guid mountId, bool isDragon, Guid homePlace, bool ranAway, bool wanders, byte food, byte water, byte rest, string placeText, HorseView view, ref StableClicked wanderClick, ref string? wanderHover)
    {
        if (view.AnyCareActive)
        {
            const float gap = 8;
            var width = at.Width - 32;
            var count = (view.CareFood ? 1 : 0) + (view.CareWater ? 1 : 0) + (view.CareRest ? 1 : 0);
            var slotW = (width - (count - 1) * gap) / count;
            var x = at.X + 18;
            var y = at.Y + _at.CareRowY;
            if (view.CareFood)
            {
                CareNeedBar(view, CareNeedKind.Food, (float)HorseHudMessage.Unpack(food), x, y, slotW, FoodFrom, FoodTo);
                x += slotW + gap;
            }
            if (view.CareWater)
            {
                CareNeedBar(view, CareNeedKind.Water, (float)HorseHudMessage.Unpack(water), x, y, slotW, WaterFrom, WaterTo);
                x += slotW + gap;
            }
            if (view.CareRest)
                CareNeedBar(view, CareNeedKind.Rest, (float)HorseHudMessage.Unpack(rest), x, y, slotW, RestFrom, RestTo);
        }
        if (view.ShowPlaceLine)
        {
            var showSwitch = view.CanWander && homePlace != Guid.Empty && !ranAway;
            var labelWidth = showSwitch ? at.Width - 32 - CompactSwitchWidth - 8 : at.Width - 32;
            var label = placeText.Length > 0 ? placeText : T("place/none-yet");
            _pen.Say(_pen.Fit(label, GameTextStyle.UiControl, 17, Math.Max(30, labelWidth)), at.X + 18, at.Y + _at.PlaceRowY, GameTextStyle.UiControl, 17, placeText.Length > 0 ? Quiet : Faint);
            if (showSwitch)
            {
                var sw = new Box(at.Right - 14 - CompactSwitchWidth, at.Y + _at.PlaceRowY - 1, CompactSwitchWidth, CompactSwitchHeight);
                DrawCompactWanderSwitch("##wander", sw, mountId, isDragon, wanders, ref wanderClick, ref wanderHover);
            }
        }
    }

    /// <summary>Compact two-picture switch: left = Stays in its place (stall/roof), right = Out and about (yard path & sun).</summary>
    private void DrawCompactWanderSwitch(string prefix, Box at, Guid mountId, bool isDragon, bool wanders, ref StableClicked clicked, ref string? hoverKey)
    {
        var halfW = at.Width / 2;
        var stayBox = new Box(at.X, at.Y, halfW, at.Height);
        var roamBox = new Box(at.X + halfW, at.Y, at.Width - halfW, at.Height);

        var (stayHit, stayHov) = _pen.Hit($"{prefix}-stay-{mountId:N}", stayBox);
        var stayFocus = _pen.Focused;
        _pen.Fill(stayBox, !wanders ? UiToken.Selected : stayHov ? UiToken.Hover : UiToken.PanelDark);
        _pen.Line(stayBox, !wanders ? Color.FromRgba(0xf5c558_ff) : Color.FromRgba(0x5c5d6a_cc), !wanders ? 2 : 1);
        DrawStayGlyph(stayBox, !wanders ? Ink : Faint);
        _pen.FocusRing(stayBox);

        var (roamHit, roamHov) = _pen.Hit($"{prefix}-roam-{mountId:N}", roamBox);
        var roamFocus = _pen.Focused;
        _pen.Fill(roamBox, wanders ? UiToken.Selected : roamHov ? UiToken.Hover : UiToken.PanelDark);
        _pen.Line(roamBox, wanders ? Color.FromRgba(0xf5c558_ff) : Color.FromRgba(0x5c5d6a_cc), wanders ? 2 : 1);
        DrawRoamGlyph(roamBox, wanders ? Good : Faint);
        _pen.FocusRing(roamBox);

        if (stayHov || stayFocus) hoverKey = "place/stays-in";
        else if (roamHov || roamFocus) hoverKey = "place/out-and-about";

        if (stayHit) clicked = new(StableClick.SetWander, mountId, $"{mountId:N}:{(isDragon ? 1 : 0)}:0");
        else if (roamHit) clicked = new(StableClick.SetWander, mountId, $"{mountId:N}:{(isDragon ? 1 : 0)}:1");
    }

    /// <summary>Labeled two-picture switch shown in the Places detail panel.</summary>
    private float DrawLabeledWanderSwitch(Box about, float g, Guid mountId, bool isDragon, bool wanders, ref StableClicked clicked)
    {
        var fontSize = 16 * g;
        var stayLabel = T("place/stays-in");
        var roamLabel = T("place/out-and-about");
        var glyphW = 20 * g;
        var pad = 10 * g;
        var stayW = pad + glyphW + 6 * g + _pen.WidthOf(stayLabel, GameTextStyle.UiControl, fontSize) + pad;
        var roamW = pad + glyphW + 6 * g + _pen.WidthOf(roamLabel, GameTextStyle.UiControl, fontSize) + pad;
        var totalW = stayW + roamW;
        var h = 34 * g;
        var y = about.Y + 40 * g;
        var x = about.Right - totalW;

        var stayBox = new Box(x, y, stayW, h);
        var roamBox = new Box(x + stayW, y, roamW, h);

        var (stayHit, stayHov) = _pen.Hit($"##picked-wander-stay-{mountId:N}", stayBox);
        _pen.Fill(stayBox, !wanders ? UiToken.Selected : stayHov ? UiToken.Hover : UiToken.PanelDark);
        _pen.Line(stayBox, !wanders ? Color.FromRgba(0xf5c558_ff) : Color.FromRgba(0x5c5d6a_cc), !wanders ? 2 : 1);
        DrawStayGlyph(new(stayBox.X + pad - 2, stayBox.Y + (h - 18 * g) / 2, glyphW, 18 * g), !wanders ? Ink : Faint);
        _pen.Say(stayLabel, stayBox.X + pad + glyphW + 6 * g, stayBox.Y + (h - fontSize * 1.2f) / 2, GameTextStyle.UiControl, fontSize, !wanders ? Ink : Quiet);
        _pen.FocusRing(stayBox);

        var (roamHit, roamHov) = _pen.Hit($"##picked-wander-roam-{mountId:N}", roamBox);
        _pen.Fill(roamBox, wanders ? UiToken.Selected : roamHov ? UiToken.Hover : UiToken.PanelDark);
        _pen.Line(roamBox, wanders ? Color.FromRgba(0xf5c558_ff) : Color.FromRgba(0x5c5d6a_cc), wanders ? 2 : 1);
        DrawRoamGlyph(new(roamBox.X + pad - 2, roamBox.Y + (h - 18 * g) / 2, glyphW, 18 * g), wanders ? Good : Faint);
        _pen.Say(roamLabel, roamBox.X + pad + glyphW + 6 * g, roamBox.Y + (h - fontSize * 1.2f) / 2, GameTextStyle.UiControl, fontSize, wanders ? Ink : Quiet);
        _pen.FocusRing(roamBox);

        if (stayHit) clicked = new(StableClick.SetWander, mountId, $"{mountId:N}:{(isDragon ? 1 : 0)}:0");
        else if (roamHit) clicked = new(StableClick.SetWander, mountId, $"{mountId:N}:{(isDragon ? 1 : 0)}:1");
        return totalW;
    }

    /// <summary>Stall/roof pictogram: pitched roof, upright posts, straw inside.</summary>
    private void DrawStayGlyph(Box at, Color color)
    {
        var cx = at.X + at.Width / 2;
        var cy = at.Y + at.Height / 2;
        _pen.Fill(new(cx - 4, cy - 6, 8, 2), color);
        _pen.Fill(new(cx - 7, cy - 4, 14, 2), color);
        _pen.Fill(new(cx - 6, cy - 2, 2, 8), color);
        _pen.Fill(new(cx + 4, cy - 2, 2, 8), color);
        _pen.Fill(new(cx - 3, cy + 3, 6, 3), Color.FromRgba(0xd9b15f_ff));
    }

    /// <summary>Open yard pictogram: sun dot above, stepping trail and meadow strip below.</summary>
    private void DrawRoamGlyph(Box at, Color color)
    {
        var cx = at.X + at.Width / 2;
        var cy = at.Y + at.Height / 2;
        _pen.Fill(new(cx + 3, cy - 6, 4, 4), Color.FromRgba(0xf3d692_ff));
        _pen.Fill(new(cx - 7, cy + 4, 14, 2), color);
        _pen.Fill(new(cx - 6, cy + 1, 3, 2), color);
        _pen.Fill(new(cx - 2, cy - 1, 3, 2), color);
        _pen.Fill(new(cx + 2, cy + 1, 3, 2), color);
    }

    private void CareNeedBar(HorseView view, CareNeedKind kind, float value, float x, float y, float width, Color from, Color to)
    {
        var (cFrom, cTo) = value < view.UrgentPercent / 100f ? (CareCritFrom, CareCritTo)
            : value < view.LowPercent / 100f ? (CareWarnFrom, CareWarnTo) : (from, to);
        _pen.Picture(IconOf(kind, small: true), new(x, y, 18, 18), cTo);
        Meter(new(x + 23, y + 4, Math.Max(8, width - 23), 10), value, Groove, cFrom, cTo);
    }

    // --------------------------------------------------------------------------------------------------------- the Places page

    private StableClicked DrawPlaces(HorseView view, StableSays says)
    {
        var clicked = default(StableClicked);
        var places = view.Places;
        var picked = says.PickedPlace == Guid.Empty ? places.FirstOrDefault() : places.FirstOrDefault(p => p.Id == says.PickedPlace);

        string? placeWanderHover = null;
        _pen.BeginScroll(_at.Cards, _at.PlacesHeight(places.Count));
        if (places.Count == 0)
        {
            var empty = _at.PlaceCard(0);
            _pen.Fill(empty, Color.FromRgba(0x202431_55));
            _pen.Line(empty, Color.FromRgba(0x5c5d6a_88), 1);
            _pen.Say(T("place/empty"), empty.X + empty.Width / 2, empty.Y + empty.Height / 2 - 12, GameTextStyle.UiControl, 20, Faint, TextAlign.Center);
        }
        else
        {
            for (var i = 0; i < places.Count; i++)
            {
                var p = places[i];
                var isPicked = p.Id == picked?.Id;
                if (DrawPlaceCard(_at.PlaceCard(i), p, isPicked, says.Fresh, view.CanWander, ref clicked, ref placeWanderHover)) clicked = new(StableClick.PickPlace, p.Id);
            }
        }
        _pen.EndScroll();

        _pen.Fill(new(0, _at.Lower, _at.Width, 1), UiToken.Rule);
        var about = _at.About;
        var g = _at.Grow;
        if (picked is null)
        {
            _pen.Say(T("place/none-yet"), about.X, about.Y, GameTextStyle.UiSubsection, 30 * g);
            var help = says.PickedPlace == Guid.Empty ? "place/none-built" : "place/not-found";
            _pen.Lines(says.Line.Length > 0 ? says.Line : T(help), about with { Y = about.Y + 40 * g, Height = about.Height - 40 * g }, 19 * g,
                says is { Line.Length: > 0, LineOk: false } ? Bad : Quiet);
            return clicked;
        }

        var pieceTitle = T(PlaceBook.PlaceTitleKey(picked.Kind).Key);
        var heading = string.IsNullOrWhiteSpace(picked.BaseName) ? pieceTitle : T("place/in-base", pieceTitle, picked.BaseName);
        var shelter = T(picked.Sheltered ? "place/sheltered" : "place/open-sky");
        var shelterWide = _pen.WidthOf(shelter, GameTextStyle.UiControl, 20 * g) + 24;
        _pen.Say(shelter, about.Right, about.Y + 10 * g, GameTextStyle.UiControl, 20 * g, picked.Sheltered ? Good : Bad, TextAlign.Right);
        _pen.Say(_pen.Fit(heading, GameTextStyle.UiSubsection, 30 * g, about.Width - shelterWide), about.X, about.Y, GameTextStyle.UiSubsection, 30 * g);
        var switchReserved = 0f;
        if (view.CanWander && picked.IsAssigned)
            switchReserved = DrawLabeledWanderSwitch(about, g, picked.MountId, picked.IsDragon, picked.Wanders, ref clicked) + 16;
        var infoLine = says.Line.Length > 0 ? says.Line : placeWanderHover is not null ? T(placeWanderHover) : T("place/pick-mount");
        var infoInk = says.Line.Length > 0 ? says.LineOk ? Busy : Bad : placeWanderHover is not null ? Ink : Quiet;
        _pen.Lines(infoLine, about with { Y = about.Y + 40 * g, Width = Math.Max(80, about.Width - switchReserved), Height = about.Height - 40 * g }, 19 * g, infoInk);

        var clearLabel = T("place/clear");
        var clearW = _pen.ButtonWidth(clearLabel, false);

        // Visual mount picker: portraits of all known mounts; incompatible ones are dimmed and disabled.
        List<(Guid Id, bool IsDragon, string Name, string Coat, string Armor, string? Portrait, bool Fits)> choices = [];
        foreach (var h in view.Horses)
        {
            if (h.IsUnread || h.IsAway) continue;
            choices.Add((h.Id, false, NameOf(h, text), h.Livery, h.Armor, PortraitOf(h, _pen.Has), StableBlocks.Fits(picked.Kind, Mounts.Of(h.Livery))));
        }
        if (view.Dragon is { IsUnread: false } d)
            choices.Add((d.Id, true, DragonName(d), d.Color, d.Armor, PortraitOf(d, _pen.Has), StableBlocks.FitsRoost(picked.Kind)));

        if (choices.Count > 0)
        {
            const float gap = 10;
            var pickerH = Math.Max(48, _at.Buttons.Bottom - _at.Words.Y);
            var labelSize = 15 * g;
            var labelH = labelSize * 1.25f;
            var maxSide = Math.Clamp(pickerH - labelH - 4, 32, 96);
            var side = Math.Clamp((_at.Width - clearW - 2 * gap - (choices.Count - 1) * gap) / choices.Count, 32, maxSide);
            for (var i = 0; i < choices.Count; i++)
            {
                var c = choices[i];
                var current = picked.IsAssigned && picked.MountId == c.Id && picked.IsDragon == c.IsDragon;
                var tile = new Box(i * (side + gap), _at.Words.Y, side, side);
                var (hit, hovered) = _pen.Hit($"##assign-{c.Id:N}", tile, disabled: !c.Fits);
                _pen.Fill(tile, hovered ? UiToken.Hover : UiToken.PanelDark);
                if (c.Portrait is { } picture) _pen.Picture(picture, tile, c.Fits || current ? null : Color.FromRgba(0xffffff_70));
                else ArmorPicture(c.Armor, c.IsDragon, tile, c.Fits ? Faint : Off);
                if (!c.Fits) _pen.Fill(tile, Color.FromRgba(0x202431_b0));
                _pen.Line(tile, current ? Color.FromRgba(0xf5c558_ff) : Color.FromRgba(0x5c5d6a_ff), current ? 3 : 1);
                _pen.FocusRing(tile);
                var fitName = _pen.Fit(c.Name, GameTextStyle.UiSecondary, labelSize, side + gap - 4);
                _pen.Say(fitName, tile.X + tile.Width / 2, tile.Bottom + 3, GameTextStyle.UiSecondary, labelSize, current ? Ink : c.Fits ? Quiet : Faint, TextAlign.Center);
                if (hit && !current) clicked = new(StableClick.AssignPlace, picked.Id, $"{c.Id:N}:{(c.IsDragon ? 1 : 0)}");
            }
        }

        var btn = _at.Buttons;
        if (_pen.Button("###stable-clear-place", clearLabel, new(btn.Right - clearW, btn.Y, clearW, btn.Height), UiButtonKind.Secondary, disabled: !picked.IsAssigned))
            clicked = new(StableClick.ClearPlace, picked.Id);
        return clicked;
    }

    private bool DrawPlaceCard(Box at, PlaceCard p, bool picked, bool opens, bool canWander, ref StableClicked wanderClick, ref string? wanderHover)
    {
        var showSwitch = canWander && p.IsAssigned;
        var cardHit = showSwitch ? at with { Height = 86 } : at;
        var (clicked, hovered) = _pen.Hit($"##place-{p.Id:N}", cardHit, opens && picked);
        if (opens && picked) _pen.Shows();
        _pen.Fill(at, picked ? UiToken.Selected : hovered ? UiToken.Hover : UiToken.PanelDark);
        _pen.Line(at, Color.FromRgba(0x5c5d6a_ff), 1);
        _pen.Fill(at with { Width = 5 }, p.Sheltered ? Good : Bad);
        if (picked) _pen.Line(at, Color.FromRgba(0xf5c558_ff), 3);
        _pen.FocusRing(new(at.X + 3, at.Y + 3, at.Width - 6, at.Height - 6));

        var iconBox = new Box(at.X + 14, at.Y + 14, 62, 62);
        var iconPath = StableBlocks.Of(p.Kind).Icon;
        if (_pen.Has(iconPath)) _pen.Picture(iconPath, iconBox);
        else DrawPieceBadge(p.Kind, iconBox);

        var tx = iconBox.Right + 10;
        var tw = Math.Max(40, at.Right - 12 - tx);
        _pen.Say(_pen.Fit(T(PlaceBook.PlaceTitleKey(p.Kind).Key), GameTextStyle.UiListName, 20, tw), tx, at.Y + 12, GameTextStyle.UiListName, 20);
        if (p.BaseName.Length > 0) _pen.Say(_pen.Fit(p.BaseName, GameTextStyle.UiControl, 17, tw), tx, at.Y + 38, GameTextStyle.UiControl, 17, Quiet);
        _pen.Say(_pen.Fit(T(p.Sheltered ? "place/sheltered" : "place/open-sky"), GameTextStyle.UiControl, 16, tw), tx, at.Y + 60, GameTextStyle.UiControl, 16, p.Sheltered ? Good : Bad);

        _pen.Fill(new(at.X + 14, at.Y + 84, at.Width - 28, 1), UiToken.Rule);
        if (p.IsAssigned)
        {
            var mini = new Box(at.X + 14, at.Y + 92, 42, 42);
            if (p.IsDragon)
            {
                var dCard = new DragonCard { Color = p.MountCoat, Armor = p.MountArmor };
                if (PortraitOf(dCard, _pen.Has) is { } dp) _pen.Picture(dp, mini);
                else ArmorPicture(p.MountArmor, true, mini);
            }
            else if (Liveries.Find(p.MountCoat) is not null)
            {
                _pen.Picture(PortraitOf(new HorseCard { Livery = p.MountCoat, Armor = p.MountArmor }, _pen.Has), mini);
            }
            var who = p.MountName.Length > 0 ? p.MountName : p.IsDragon ? T(DragonArmor.HerName) : T(Liveries.CoatKeyOf(p.MountCoat));
            var nameRight = showSwitch ? at.Right - 12 - CompactSwitchWidth - 8 : at.Right - 12;
            _pen.Say(_pen.Fit(who, GameTextStyle.UiControl, 19, Math.Max(30, nameRight - (mini.Right + 10))), mini.Right + 10, at.Y + 102, GameTextStyle.UiControl, 19, Ink);
            if (showSwitch)
            {
                var sw = new Box(at.Right - 12 - CompactSwitchWidth, at.Y + 101, CompactSwitchWidth, CompactSwitchHeight);
                DrawCompactWanderSwitch("##place-wander", sw, p.MountId, p.IsDragon, p.Wanders, ref wanderClick, ref wanderHover);
            }
        }
        else
        {
            _pen.Say(_pen.Fit(T("place/empty"), GameTextStyle.UiControl, 19, at.Width - 28), at.X + 14, at.Y + 102, GameTextStyle.UiControl, 19, Faint);
        }
        return clicked;
    }

    private void DrawPieceBadge(StablePieceKind kind, Box at)
    {
        _pen.Fill(at, Color.FromRgba(0x161923_ff));
        _pen.Line(at, Color.FromRgba(0x5c5d6a_cc), 1);
        var straw = Color.FromRgba(0xd9b15f_ff);
        var wood = Color.FromRgba(0x9a6d43_ff);
        var stone = Color.FromRgba(0x9ea7b3_ff);
        switch (kind)
        {
            case StablePieceKind.StrawBed:
                _pen.Fill(new(at.X + 12, at.Y + 34, at.Width - 24, 16), straw);
                break;
            case StablePieceKind.WideStrawBed:
                _pen.Fill(new(at.X + 6, at.Y + 30, at.Width - 12, 22), straw);
                break;
            case StablePieceKind.Stall:
                _pen.Fill(new(at.X + 8, at.Y + 12, at.Width - 16, 8), wood);
                _pen.Fill(new(at.X + 10, at.Y + 20, 6, 30), wood);
                _pen.Fill(new(at.Right - 16, at.Y + 20, 6, 30), wood);
                _pen.Fill(new(at.X + 16, at.Y + 38, at.Width - 32, 12), straw);
                break;
            default:
                _pen.Fill(new(at.X + 10, at.Y + 18, at.Width - 20, 26), stone);
                _pen.Fill(new(at.X + 18, at.Y + 26, at.Width - 36, 10), Color.FromRgba(0xd46a3a_ff));
                break;
        }
    }

    /// <summary>She in her colour, in the Stolen Night where she wears it. Null: this build has no picture of her.</summary>
    internal static string? PortraitOf(DragonCard dragon, Func<string, bool> has)
    {
        if (!DragonBook.Names.Contains(dragon.Color)) return null;
        string bare = $"icons/portraits/dragon-{dragon.Color}.png", night = $"icons/portraits/dragon-{dragon.Color}-{DragonArmor.Key}.png";
        return dragon.Armor == DragonArmor.Key && has(night) ? night : has(bare) ? bare : null;
    }

    private string DragonName(DragonCard dragon) => dragon.Name.Length > 0 ? dragon.Name : T(DragonArmor.HerName);

    internal static Color RarityOf(HorseCard horse) => Rarities[RarityAt(horse)];
    private static int RarityAt(HorseCard horse) => Math.Clamp((int)horse.Rarity, 0, Rarities.Count - 1);

    private static Color InkOf(CardTone tone) => tone switch { CardTone.Good => Good, CardTone.Busy => Busy, CardTone.Bad => Bad, _ => Quiet };

    /// <summary>A gift's picture and its bar, which begins <paramref name="from"/> units into the box. A mark in the middle is the usual horse.</summary>
    private void Gift(HorseGift gift, Box at, float from, float high, float value)
    {
        _pen.Picture(IconOf(gift, small: true), new(at.X, at.Y + (at.Height - 26) / 2, 26, 26), Icon);
        var wings = gift == HorseGift.Flight;
        var bar = new Box(at.X + from, at.Y + (at.Height - high) / 2, at.Width - from, high);
        Meter(bar, value, Groove, wings ? WingFrom : GiftFrom, wings ? WingTo : GiftTo);
        _pen.Fill(new(bar.X + bar.Width / 2 - 1, bar.Y - 3, 2, high + 6), Middle);
    }

    private void Meter(Box at, float value, Color empty, Color from, Color to)
    {
        _pen.Fill(at, empty);
        var full = at.Width * Math.Clamp(value, 0, 1);
        if (full > 0.5f) _pen.Blend(at with { Width = full }, from, to);
    }

    // --------------------------------------------------------------------------------------------------------- the picked one

    /// <param name="pointed">The pointer or the focus is on what the horse wears.</param>
    /// <param name="shown">The armour in the rows that it is on.</param>
    /// <param name="gift">The gift that it is on, of one with wings.</param>
    private void About(HorseView view, WindowModel model, StableSays says, bool pointed, ArmorOffer? shown, HorseGift? gift, string? wanderHover = null)
    {
        var at = _at.About;
        var g = _at.Grow;
        if (model.Dragon is { } dragon)
        {
            DragonAbout(dragon, model, says, pointed, shown, wanderHover);
            return;
        }
        if (model.Horse is not { } horse)
        {
            _pen.Say(T("window/no-horse"), at.X, at.Y, GameTextStyle.UiSubsection, 32 * g);
            var note = says.Line.Length > 0 ? says.Line : T(view.Tamed ? "stable/no-horse-note" : "window/no-horse-note");
            _pen.Lines(note, at with { Y = at.Y + 42 * g, Height = at.Height - 42 * g }, 20 * g, says is { Line.Length: > 0, LineOk: false } ? Bad : Quiet);
            return;
        }

        if (model.ShowArmor) at = at with { X = _at.ArmorSlot.Right + 16, Width = at.Right - _at.ArmorSlot.Right - 16 };
        NameLine(horse, model, at);

        // One line for whatever matters most. It keeps its room, or everything under it would move beneath the pointer.
        var (line, ink) = says switch
        {
            _ when horse.NeedsPack.Length > 0 => (T("window/pack", horse.NeedsPack), Quiet),
            { AsksToFree: true } => (T(horse, model.Worn is not null ? "stable/free-note-armor" : "stable/free-note"), Bad),
            _ when shown is { PowerKey: { } power } => (T(horse, power), Legendary),
            _ when wanderHover is not null => (T(horse, wanderHover), Ink),
            _ when pointed && !horse.IsUnread => (model.Worn is { } worn ? Effect(horse, worn) + (worn.PowerKey is { } does ? " " + T(horse, does) : "") : T(horse, "armor/bare"), Quiet),
            _ when gift is { } its => (T(horse, AirGiftKeys[(int)its]), Quiet),
            { Line.Length: > 0 } => (says.Line, says.LineOk ? Busy : Bad),
            _ when model.NoteKey.Length > 0 => (T(horse, model.NoteKey, model.NoteArgs), Quiet),
            _ when AsksForFood(view, horse) && IsHungry(view, horse.Food) => (T(horse, Eats.KeyOf(Mounts.Of(horse.Livery), false)), Quiet),
            _ => (says.Keys, Faint),
        };
        _pen.Lines(line, at with { Y = at.Y + 40 * g, Height = at.Height - 40 * g }, 19 * g, ink);
    }

    /// <summary>What it eats is worth saying: food counts on this server, and it is here to be fed.</summary>
    private static bool AsksForFood(HorseView view, HorseCard horse) => view.AnyCareActive && view.CareFood && !horse.IsUnread && !horse.IsAway && !horse.RanAway;
    private static bool IsHungry(HorseView view, byte food) => HorseHudMessage.Unpack(food) < view.LowPercent / 100f;

    /// <summary>Her name, how far off she is, and one line for whatever matters most: that setting her free is for good, what the armour pointed at does, what the server said, why a button is grey,
    /// what she wears does, or how she is flown.</summary>
    private void DragonAbout(DragonCard dragon, WindowModel model, StableSays says, bool pointed, ArmorOffer? shown, string? wanderHover = null)
    {
        var at = _at.About;
        var g = _at.Grow;
        if (model.ShowArmor) at = at with { X = _at.ArmorSlot.Right + 16, Width = at.Right - _at.ArmorSlot.Right - 16 };
        var off = model.Metres is { } m ? T("window/distance", m) : "";
        if (off.Length > 0) _pen.Say(off, at.Right, at.Y + 10 * g, GameTextStyle.UiControl, 20 * g, Quiet, TextAlign.Right);
        var room = at.Width - (off.Length > 0 ? _pen.WidthOf(off, GameTextStyle.UiControl, 20 * g) + 24 : 0);
        _pen.Say(_pen.Fit(DragonName(dragon), GameTextStyle.UiSubsection, 32 * g, room), at.X, at.Y, GameTextStyle.UiSubsection, 32 * g);
        var worn = model.Worn is not { } one ? T("own-dragon/bare") : one.PowerKey is { } does ? T(does) : T(one.Armor == DragonArmor.Key ? DragonArmor.NameKey : "armor/unknown");
        var (line, ink) = says switch
        {
            { AsksToFree: true } => (T(dragon.Armor.Length > 0 ? "own-dragon/free-note-armor" : "own-dragon/free-note"), Bad),
            _ when shown is { PowerKey: { } power } => (T(power), Legendary),
            _ when wanderHover is not null => (T(wanderHover), Ink),
            _ when pointed && !dragon.IsUnread && model.NoteKey.Length == 0 => (worn, Quiet),
            { Line.Length: > 0 } => (says.Line, says.LineOk ? Busy : Bad),
            // At the place of her armour the reason is the one why that is grey.
            _ when model.Note.Length > 0 && !(pointed && model.NoteKey.Length > 0) => (model.Note, Quiet),
            _ when model.NoteKey.Length > 0 => (T(model.NoteKey), Quiet),
            _ when model.Worn is null && says.Keys.Length > 0 => (says.Keys, Faint),
            _ => (worn, Quiet),
        };
        _pen.Lines(line, at with { Y = at.Y + 40 * g, Height = at.Height - 40 * g }, 19 * g, ink);
    }

    /// <summary>Name, coat and rarity from the left, health and distance from the right. A long name has the whole line here.</summary>
    private void NameLine(HorseCard horse, WindowModel model, Box at)
    {
        var g = _at.Grow;
        var right = model.Metres is { } m ? T(horse, "window/distance", m) : "";
        if (horse.HealthMax > 0) right = T(horse, "window/health", horse.Health, horse.HealthMax) + (right.Length > 0 ? "  ·  " + right : "");
        var rightWide = right.Length > 0 ? _pen.WidthOf(right, GameTextStyle.UiControl, 20 * g) + 24 : 0;
        if (right.Length > 0) _pen.Say(right, at.Right, at.Y + 10 * g, GameTextStyle.UiControl, 20 * g, Quiet, TextAlign.Right);

        var x = at.X;
        string name = NameOf(horse, text), coat = horse.Name.Length > 0 && !horse.IsUnread ? T(CoatOf(horse)) : "", rarity = horse.IsUnread ? "" : T(horse, RarityKeys[RarityAt(horse)]);
        var after = (coat.Length > 0 ? _pen.WidthOf(coat, GameTextStyle.UiControl, 22 * g) + 14 : 0) + _pen.WidthOf(rarity, GameTextStyle.UiControl, 22 * g) + 14;
        name = _pen.Fit(name, GameTextStyle.UiSubsection, 32 * g, at.Width - rightWide - after);
        _pen.Say(name, x, at.Y, GameTextStyle.UiSubsection, 32 * g);
        x += _pen.WidthOf(name, GameTextStyle.UiSubsection, 32 * g) + 14;
        if (coat.Length > 0)
        {
            _pen.Say(coat, x, at.Y + 9 * g, GameTextStyle.UiControl, 22 * g, Quiet);
            x += _pen.WidthOf(coat, GameTextStyle.UiControl, 22 * g) + 14;
        }
        if (rarity.Length > 0) _pen.Say(rarity, x, at.Y + 9 * g, GameTextStyle.UiControl, 22 * g, RarityOf(horse));
    }

    // ---------------------------------------------------------------------------------------------------------- what it wears

    /// <summary>An armour's name, and what it is good for.</summary>
    private string Effect(HorseCard horse, ArmorOffer armor) =>
        T(horse, armor.Waits ? "armor/effect-waits" : "armor/effect", T(HorseArmors.Find(armor.Armor)?.NameKey ?? "armor/unknown"), armor.Less);

    /// <summary>The picture of what the horse wears, or an outline where there is nothing.</summary>
    private (bool Clicked, bool Pointed) ArmorPlace(WindowModel model, StableSays says)
    {
        var at = _at.ArmorSlot;
        var (clicked, hovered) = _pen.Hit("##armor-place", at, says is { Refocus: true, Dressing: false }, !model.CanChangeArmor);
        var pointed = hovered || _pen.Focused;
        _pen.Fill(at, hovered ? UiToken.Hover : UiToken.PanelDark);
        ArmorPicture(model.Worn?.Armor ?? "", model.Dragon is not null, at, model is { Horse.IsUnread: true } or { Dragon.IsUnread: true } ? Off : Faint);
        _pen.Line(at, says.Dressing ? Color.FromRgba(0xf5c558_ff) : FrameOf(model.Worn is { Legendary: true }), says.Dressing ? 3 : model.Worn is { Legendary: true } ? 2 : 1);
        _pen.FocusRing(at);
        return (clicked, pointed);
    }

    private static Color FrameOf(bool legendary) => legendary ? Legendary : Color.FromRgba(0x5c5d6a_ff);

    /// <param name="dragon">Without armour it is the outline of her head, else of a horse's.</param>
    /// <param name="outline">The outline's colour; null: as on every place that can be used.</param>
    private void ArmorPicture(string armor, bool dragon, Box at, Color? outline = null)
    {
        var inside = new Box(at.X + at.Width * 0.08f, at.Y + at.Height * 0.08f, at.Width * 0.84f, at.Height * 0.84f);
        if (armor.Length == 0) _pen.Picture(dragon ? "icons/dragon-armor-none.png" : "icons/armor-none.png", inside, outline ?? Faint);
        else _pen.Armor(armor, inside);
    }

    /// <summary>What the horse or the dragon can change into: the pictures of the armours, the legendary ones first and in their colour, each over a bar for how much it
    /// protects, and last "nothing" as the outline.</summary>
    /// <param name="shown">The one the pointer or the focus is on.</param>
    private StableClicked ArmorRows(WindowModel model, StableSays says, out ArmorOffer? shown)
    {
        var cancel = T("window/keep-name");
        var wide = _pen.ButtonWidth(cancel, false);
        var width = ArmorRowWidth;
        var clicked = default(StableClicked);
        ArmorOffer? found = null;
        var none = model.Armors.Count == 0;
        for (var i = 0; i < model.Armors.Count; i++) Offer(model.Armors[i], _at.Armor(i, model.Armors.Count, width), i == 0);

        shown = found;
        var button = _at.Buttons;
        if (_pen.Button("###stable-armor-cancel", cancel, new(button.Right - wide, button.Y, wide, button.Height), UiButtonKind.Secondary,
            focus: says.Refocus && none))
            clicked = new(StableClick.Armor, model.Picked);
        return clicked;

        void Offer(ArmorOffer offer, Box at, bool first)
        {
            var (hit, hovered) = _pen.Hit($"##armor-{(offer.Armor.Length > 0 ? offer.Armor : "off")}", at, says.Refocus && first, !offer.Fits);
            if (hovered || found is null && _pen.Focused) found = offer;
            if (hit) clicked = new(StableClick.Wear, model.Picked, offer.Armor);
            _pen.Fill(at, hovered ? UiToken.Hover : UiToken.PanelDark);
            ArmorPicture(offer.Armor, model.Dragon is not null, at);
            if (!offer.Fits) _pen.Fill(at, Color.FromRgba(0x202431_b0));
            // One that has no room in the bag yet looks like a thing on its way.
            _pen.Line(at, offer.Waits ? Busy : FrameOf(offer.Legendary), offer.Waits || offer.Legendary ? 2 : 1);
            if (offer.Count > 1) _pen.Say($"{offer.Count}", at.Right - 6, at.Bottom - 26, GameTextStyle.UiListName, 20, Ink, TextAlign.Right);
            _pen.FocusRing(at);
            Meter(new(at.X, at.Bottom + 6, at.Width, StableLayout.ArmorBar), offer.Protection, Groove, GiftFrom, GiftTo);
        }
    }

    private float ArmorRowWidth => _at.ArmorRow.Width - _pen.ButtonWidth(T("window/keep-name"), false) - 24;

    /// <summary>What the armour pointed at does. It stands under the pictures, or where they would be.</summary>
    private void ArmorLine(WindowModel model, ArmorOffer? shown)
    {
        var row = _at.ArmorRow;
        var size = 19 * _at.Grow;
        var line = model.Horse is { } horse
            ? shown is not { } its ? T(horse, model.ArmorNoteKey, NameOf(horse, text)) : its.Armor.Length == 0 ? T(horse, "armor/take-off") : Effect(horse, its)
            : shown is not { } one ? T(model.ArmorNoteKey, model.Dragon is { } dragon ? DragonName(dragon) : "") : one.Armor.Length == 0 ? T("armor/take-off") : T(one.PowerKey ?? (one.Armor == DragonArmor.Key ? DragonArmor.NameKey : "armor/unknown"));
        _pen.Say(_pen.Fit(line, GameTextStyle.UiControl, size, ArmorRowWidth), row.X, model.Armors.Count == 0 ? row.Y : row.Bottom - size * 1.25f, GameTextStyle.UiControl, size,
            shown switch { null => Quiet, { Legendary: true } => Legendary, _ => Ink });
    }

    /// <summary>The gifts once more, with their words.</summary>
    /// <returns>The one the pointer or the focus is on, where there is more to say about it: what it does in the air.</returns>
    private HorseGift? Words(HorseCard horse)
    {
        HorseGift? on = null;
        var size = 21 * _at.Grow;
        var from = Gifts.Max(g => _pen.WidthOf(T(horse, GiftKeys[(int)g]), GameTextStyle.UiControl, size)) + 26 + 10 + 14;
        foreach (var gift in Gifts)
        {
            if (horse.IsUnread || gift == HorseGift.Flight && !horse.HasWings) continue;
            var at = _at.Word((int)gift);
            if (horse.HasWings)
            {
                if (_pen.Hit($"##gift-{gift}", at).Hovered || _pen.Focused) on = gift;
                _pen.FocusRing(at);
            }
            _pen.Say(T(horse, GiftKeys[(int)gift]), at.X + 36, at.Y + (at.Height - size * 1.2f) / 2, GameTextStyle.UiControl, size, Ink);
            Gift(gift, at, Math.Min(from, at.Width * 0.7f), 13, horse.Gift(gift));
        }
        return on;
    }

    /// <summary>The looks as portraits to click, each over its name.</summary>
    private string? Looks(HorseCard horse, WindowModel model)
    {
        string? chosen = null;
        var row = _at.LooksRow;
        var looks = LooksOf(Mounts.Of(horse.Livery));
        var column = row.Width / looks.Count;
        for (var i = 0; i < looks.Count; i++)
        {
            var look = looks[i];
            var worn = look.Key == horse.Livery;
            var at = new Box(row.X + (i + 0.5f) * column - StableLayout.LookSide / 2, row.Y, StableLayout.LookSide, StableLayout.LookSide);
            var (clicked, hovered) = _pen.Hit($"##look-{look.Key}", at, disabled: !model.CanChangeLook);
            _pen.Fill(at, hovered ? UiToken.Hover : UiToken.PanelDark);
            _pen.Picture(PictureOf(look.Key, _pen.Has), at, model.CanChangeLook || worn ? null : Color.FromRgba(0xffffff_70));
            _pen.Line(at, worn ? Color.FromRgba(0xf5c558_ff) : Color.FromRgba(0x5c5d6a_ff), worn ? 3 : 1);
            _pen.FocusRing(at);
            _pen.Say(_pen.Fit(T(horse, look.NameKey), GameTextStyle.UiSecondary, 18 * _at.Grow, column - 4), at.X + at.Width / 2, at.Bottom + 4, GameTextStyle.UiSecondary, 18 * _at.Grow,
                worn ? Ink : Quiet, TextAlign.Center);
            if (clicked && !worn) chosen = look.Key;
        }
        return chosen;
    }

    private StableClick Buttons(WindowModel model, StableSays says)
    {
        _buttons.Clear();
        string L(string key) => model.Horse is { } its ? T(its, key) : T(key);
        if (model.ShowHelpUp) Add("help", L("window/help-up"), StableClick.HelpUp, UiButtonKind.Primary, model.CanHelpUp, model.Focus == WindowFocus.HelpUp);
        if (model.CanMarkArea)
            Add("mark", L("window/mark-area"), StableClick.MarkArea, UiButtonKind.Primary, true, model.Focus == WindowFocus.Call);
        else if (model.Picked != Guid.Empty || model.CanCall || model.CallWait > 0)
        {
            var call = L(model.OffersMount ? "window/mount-button" : "window/call");
            // There is a wait between two calls of a horse, not of the dragon.
            if (model.CallWait > 0 && model.Dragon is null) call = model.Horse is { } waits ? T(waits, "window/call-wait", call, model.CallWait) : T("window/call-wait", call, model.CallWait);
            Add("call", call, StableClick.Call, model.ShowHelpUp ? UiButtonKind.Secondary : UiButtonKind.Primary, model.CanCall, model.Focus == WindowFocus.Call);
        }
        if (model.ShowFirst)
        {
            var first = T("window/first-horse");
            Add("first", model.CallWait > 0 ? T("window/call-wait", first, model.CallWait) : first, StableClick.First, UiButtonKind.Secondary, model.CanCallFirst, false);
        }
        // A horse that lies there takes no orders.
        if (model.TakesOrders && !model.ShowHelpUp)
            Add("order", L(model.OffersStay ? "window/stay-button" : "window/follow-button"), StableClick.Order, UiButtonKind.Secondary, model.CanOrder, model.Focus == WindowFocus.Order);
        if (model.ShowOrders) Add("home", L("window/home-button"), StableClick.SendHome, UiButtonKind.Secondary, model.CanSendHome, false);
        if (model.Picked != Guid.Empty) Add("name", L("window/name-button"), StableClick.Name, UiButtonKind.Secondary, model.CanRename, false);
        // Never beside the others: it is the one that can't be undone.
        if (model.Picked != Guid.Empty)
            Add("free", L(says.AsksToFree ? "stable/free-sure" : "stable/free"), StableClick.Free, says.AsksToFree ? UiButtonKind.Destructive : UiButtonKind.DestructivePlain, model.CanSetFree, false);

        const float Gap = 12;
        var row = _at.Buttons;
        // Some languages and a small window need the smaller buttons.
        var compact = _buttons.Sum(b => _pen.ButtonWidth(b.Label, false) + Gap) + Gap > row.Width;
        var pressed = StableClick.None;
        var x = row.X;
        foreach (var b in _buttons)
        {
            var wide = _pen.ButtonWidth(b.Label, compact);
            var at = new Box(b.Click == StableClick.Free ? row.Right - wide : x, row.Y, wide, row.Height);
            if (_pen.Button("###stable-" + b.Id, b.Label, at, b.Kind, !b.On, compact, says.Fresh && b.Focus)) pressed = b.Click;
            x += wide + Gap;
        }
        return pressed;

        void Add(string id, string label, StableClick click, UiButtonKind kind, bool on, bool focus) => _buttons.Add((id, label, click, kind, on, focus));
    }
}
