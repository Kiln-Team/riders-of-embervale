// SPDX-License-Identifier: MIT
// The stable window, a screen in the game's look (mouse, keyboard and controller; Esc or B closes it). It draws what WindowModel says
// about the server's last answer (StablePainter) and only ever asks; while it is open it asks again every second, which is how health and
// distance move. Draw runs on the render thread; answers arrive on the main thread and are swapped in as whole objects.
#pragma warning disable KILNX033  // the game-look widget set (mod API 0.2.35)
using Kiln;

namespace WarHorse;

internal sealed class StableWindow(NetChannel channel, KeyLearner keys, Action opened)
{
    private const long AskEveryMs = 1000;
    private const long LineMs = 6000;
    /// <summary>Room for the longest name the server keeps (<see cref="HorseKeeper.LongestName"/> letters) in any script.</summary>
    private const int NameBytes = HorseKeeper.LongestName * 4;
    /// <summary>The name's box: wide enough for a name of <see cref="HorseKeeper.LongestName"/> letters.</summary>
    private const float NameUnits = 420;

    /// <summary>Whether this player's game can't draw an armour on a coat (<see cref="DrawnLooks"/>).</summary>
    internal static Func<string, string, bool>? CantDraw { get; set; }

    private sealed record Said(string Line, bool Ok, long At);
    private sealed record Seen(HorseView View, long At);
    private sealed record OpenPlaceRequest(Guid PlaceId);

    private readonly UiLetterBoard _board = new(NameBytes);
    private readonly UiKit _kit = new();
    private readonly SecondPress _freeing = new();
    private readonly StablePainter _painter = new((key, args) => Texts.Local(key, args));
    private StablePen? _pen;
    private UiScreen? _screen;
    private KeyBinding? _key;
    private volatile Seen? _seen;
    private volatile Said? _said;
    private volatile OpenPlaceRequest? _pendingPlace;
    private long _askedAt;
    /// <summary>The horse the player clicked; none until they do.</summary>
    private Guid _picked;
    /// <summary>The horse that is being named, and the name so far.</summary>
    private Guid _naming;
    /// <summary>The horse whose armours to choose from are there.</summary>
    private Guid _dressing;
    /// <summary>True while viewing the Places page.</summary>
    private bool _onPlaces;
    /// <summary>The selected place on the Places page.</summary>
    private Guid _pickedPlace;
    /// <summary>They came or went in the last frame.</summary>
    private bool _refocus;
    private string _draft = "";
    /// <summary>The name's box was not drawn yet: it takes the keyboard then.</summary>
    private bool _namingFresh;
    /// <summary>The name is spelled on the letter board (a controller).</summary>
    private volatile bool _typing;
    /// <summary>"Get on" was pressed: the window closes once the server says that the player sits.</summary>
    private volatile bool _mounting;
    /// <summary>This time the window was open with a server behind it.</summary>
    private volatile bool _reached;
    private readonly FirstFocus _first = new();
    private ScreenSize? _size;

    internal void Attach()
    {
        _pen = new StablePen(_kit);
        // As it is for somebody with a few horses. It gets its size once the server has said how many there are, and then stays in the middle.
        _size = new ScreenSize(StableLayout.WindowFor(1, 8, wings: false, looks: false, grow: 1), (width, height) =>
        {
            _screen?.Resize(width, height);
            _screen?.MoveTo(0.5f, 0.5f);
        });
        _screen = Ui.Screen(Texts.Ui("stable/title"), Draw,
            new UiScreenOptions { Width = _size.Opens.Width, Height = _size.Opens.Height, PlacementId = "horse", ClassicLook = false, TitleBar = false });
        _screen.Opened += OnOpened;
        _screen.Closed += _board.Close;  // closed under an open board (F10): Esc is the next window's again
        NameKey();
        Ui.Screens.Changed += OnGameScreen;
        channel.Ready += OnServer;
    }

    internal void Detach()
    {
        Ui.Screens.Changed -= OnGameScreen;
        channel.Ready -= OnServer;
    }

    /// <summary>The key with its words on Kiln's Keys page. The game says its language only once its menu has been drawn, and a player
    /// can change it, so this runs again after a screen change.</summary>
    private void NameKey()
    {
        var says = Texts.Local("window/key");
        if (_key?.Description == says) return;
        _key?.Dispose();
        _key = KeyBindings.Register("kiln-warhorse.window", "F10", Toggle, says, Texts.Local("window/title"));
    }

    private void OnGameScreen(GameScreen before, GameScreen now) => NameKey();

    /// <summary>Another server: what the last one said of the horses is not true here.</summary>
    private void OnServer(NetPeer server)
    {
        _seen = null;
        _size?.Forget();
    }

    /// <summary>The key: opens or closes the window, in a world only.</summary>
    private void Toggle()
    {
        if (_screen is not { } screen) return;
        if (screen.IsOpen) screen.Close();
        else if (Client.InGame) screen.Open();
    }

    /// <summary>An answer from the server (main thread).</summary>
    internal void Receive(HorseView view)
    {
        var now = Environment.TickCount64;
        _seen = new Seen(view, now);
        if (view.Ready && view.Line.Length > 0) _said = new Said(view.Line, view.LineOk, now);
        if (view.Open && view.OpenPlaceId != Guid.Empty) _pendingPlace = new(view.OpenPlaceId);
        if (view.Open) _screen?.Open();
        if (view.Close || _mounting && WindowModel.Sits(view))
        {
            _mounting = false;
            _screen?.Close();
        }
        else if (!view.LineOk) _mounting = false;
    }

    private void OnOpened()
    {
        opened();
        _askedAt = 0;
        _picked = _naming = _dressing = Guid.Empty;
        _onPlaces = false;
        _pickedPlace = Guid.Empty;
        _refocus = false;
        _typing = false;
        _mounting = false;
        _reached = false;
        _first.Opened(Environment.TickCount64);
        _said = Mounts.NeedsUpdate is { } pack ? new Said(Texts.Local("pack/update", pack), false, Environment.TickCount64) : null;
        _freeing.Forget();
        _size?.Opened();
    }

    private void Ask(HorseRequest request)
    {
        _askedAt = Environment.TickCount64;
        channel.SendToServer(request);
    }

    private void Draw(UiDraw ui)
    {
        var now = Environment.TickCount64;
        var reaches = channel.ReachesServer;
        if (reaches)
        {
            _reached = true;
            if (now - _askedAt >= AskEveryMs) Ask(new(KitAsk.Look));
        }
        else
        {
            _seen = null;
            // the server went, or the player left it: the window goes too
            if (_reached)
            {
                _screen?.Close();
                return;
            }
        }
        _ = _kit.Begin(ui);
        var seen = _seen;
        var age = seen is null ? 0 : (now - seen.At) / 1000.0;
        var model = WindowModel.Of(reaches, seen?.View, age, _picked, CantDraw, HorseArmors.AnyHere, !DragonArmor.ItemId.IsNone);

        if (_naming != Guid.Empty && !WindowModel.IsThere(seen?.View, _naming)) StopNaming();  // it went meanwhile
        if (_typing)
        {
            DrawNameBoard(ui);  // it has its own hints
            return;
        }
        if (model.Page is WindowPage.Empty or WindowPage.Stable)
        {
            DrawStable(ui, seen!, model, age, now);
            return;
        }
        _size?.Forget();
        ui.TextWrapped(model.Page switch
        {
            WindowPage.NoMod => Texts.Local("window/no-mod"),
            WindowPage.Loading => Texts.Local("window/loading"),
            _ => seen!.View.Line,
        });
        ui.Spacing();
        if (ui.HintBar([new UiHint(UiHintAction.Back, Texts.Local("window/close"))]) == 0) _screen?.Close();
    }

    private void DrawStable(UiDraw ui, Seen seen, WindowModel model, double age, long now)
    {
        var view = seen.View;
        if (_pendingPlace is { } pending)
        {
            _pendingPlace = null;
            _onPlaces = true;
            _pickedPlace = pending.PlaceId;
            StopNaming();
            _dressing = Guid.Empty;
        }
        if (!view.ShowPlaceLine && view.Places.Count == 0) _onPlaces = false;
        // Pin even the initial selection. A refresh may remove this bed or reorder the list.
        if (_onPlaces && _pickedPlace == Guid.Empty && view.Places.Count > 0) _pickedPlace = view.Places[0].Id;
        var area = _kit.ContentArea;
        var unit = _kit.Scale;
        var wings = view.Horses.Any(h => h.HasWings);
        // The dragon's card is one more, beside the stalls of the horses.
        var (cards, stalls) = (view.Horses.Count + view.Dragons, view.Stalls + view.Dragons);
        // The window as large as what is in it.
        _size?.Wants(StableLayout.WindowFor(cards, stalls, wings, model.ShowLooks, _kit.TextGrow, view.AnyCareActive, view.ShowPlaceLine));
        var at = new StableLayout(area.Width / unit, area.Height / unit, cards, stalls, wings, model.ShowLooks, _kit.TextGrow, view.AnyCareActive, view.ShowPlaceLine);

        var said = _said is { } s && now - s.At < LineMs ? s : null;
        var horse = model.Picked;
        if (_naming != horse) StopNaming();  // another card was picked
        if (_dressing != horse || !model.CanChangeArmor) _dressing = Guid.Empty;
        var says = new StableSays(said?.Line ?? "", said?.Ok ?? true, RideHelp(model, keys),
            horse != Guid.Empty && _freeing.Armed(horse, now), _naming != Guid.Empty, _first.Now(seen.At),
            _dressing != Guid.Empty, _refocus, _onPlaces, _pickedPlace);
        var clicked = _painter.Draw(_pen!.On(ui, area.X, area.Y), at, view, model, says, age);
        _refocus = false;
        if (!_onPlaces && _naming != Guid.Empty) DrawName(ui, at.Buttons, area.X, area.Y);
        Act(clicked, model, now);
    }

    internal static string RideHelp(WindowModel model, KeyLearner keys) =>
        RideHelp(model, RideKeyNames.Now(keys), RideKeyNames.Flying(keys), static (k, a) => Texts.Local(k, a));

    internal static string RideHelp(WindowModel model, object[] riding, object[] flying, Func<string, object[], string> text) => model switch
    {
        { Dragon: not null } => text("own-dragon/ride-help", flying),
        { Horse: { IsAway: false } horse } => RideKeyNames.Format(Mounts.Of(horse.Livery), riding, forWindow: true, text),
        _ => "",
    };

    private void Act(StableClicked clicked, WindowModel model, long now)
    {
        if (clicked.What != StableClick.None) _first.Pressed();
        if (clicked.What is not (StableClick.None or StableClick.Free)) _freeing.Forget();
        switch (clicked.What)
        {
            case StableClick.Pick:
                _picked = clicked.Horse;
                _said = null;  // it was about the other one
                break;
            case StableClick.TabMounts:
                _onPlaces = false;
                _said = null;
                break;
            case StableClick.TabPlaces:
                StopNaming();
                _dressing = Guid.Empty;
                _onPlaces = true;
                _said = null;
                break;
            case StableClick.PickPlace:
                _pickedPlace = clicked.Horse;
                _said = null;
                break;
            case StableClick.Call:
                // getting on: the window gets out of the way once the player sits (Receive)
                _mounting = model.OffersMount;
                break;
            case StableClick.Armor:
                StopNaming();
                (_dressing, _refocus) = (_dressing == clicked.Horse ? Guid.Empty : clicked.Horse, true);
                break;
            case StableClick.Wear:
                (_dressing, _refocus) = (Guid.Empty, true);
                break;
            case StableClick.Name:
                (_naming, _draft, _namingFresh) = (clicked.Horse, model.Horse?.Name ?? model.Dragon?.Name ?? "", true);
                if (UiWidgets.Input.Device == UiInputDevice.Gamepad)
                {
                    _board.Open(_draft);
                    _typing = true;
                }
                break;
            case StableClick.Free when !_freeing.Press(clicked.Horse, now):
                return;
            case StableClick.Close:
                _screen?.Close();
                break;
        }
        if (model.AsksFor(clicked) is { } request) Ask(request);
    }

    // ------------------------------------------------------------------------------------------------------------- the name

    private void StopNaming()
    {
        _naming = Guid.Empty;
        if (!_typing) return;
        _typing = false;
        _board.Close();
    }

    /// <summary>Where the buttons are otherwise: the name's box, and what to do with it.</summary>
    private void DrawName(UiDraw ui, Box row, float left, float top)
    {
        float x = left + _kit.U(row.X), y = top + _kit.U(row.Y), high = _kit.U(row.Height), wide = Math.Min(_kit.U(NameUnits), _kit.U(row.Width) * 0.4f);
        // Kiln draws the hint past the end of its box when it is longer, over the button beside it.
        var hint = _kit.Fit(Texts.Local("window/name-placeholder", HorseKeeper.LongestName), GameTextStyle.UiPlaceholder, 0, wide - _kit.U(24));
        ui.PlaceNextWidget(x, y, x + wide, y + high);
        if (_namingFresh) ui.FocusKeyboardHere();
        _namingFresh = false;
        _ = ui.TextBox("##name", ref _draft, hint, NameBytes);
        var (entered, dropped) = (ui.LastWidget.Submitted, ui.LastWidget.Cancelled);
        x += wide + _kit.U(12);
        var save = Texts.Local("window/save-name");
        var saved = _kit.ButtonAt(x, y, save + "###save-name", UiButtonKind.Primary);
        x += _kit.LastButton.Width + _kit.U(12);
        if (_kit.ButtonAt(x, y, Texts.Local("window/keep-name") + "###keep-name", UiButtonKind.Secondary) || dropped) StopNaming();
        else if (saved || entered)
        {
            Ask(WindowModel.Names(_seen?.View, _naming, _draft));
            StopNaming();
        }
    }

    private void DrawNameBoard(UiDraw ui)
    {
        switch (_board.Draw(ui, Texts.Local("window/use-name")))
        {
            case UiLetterBoardResult.Submitted:
                Ask(WindowModel.Names(_seen?.View, _naming, _board.Text));
                (_typing, _naming) = (false, Guid.Empty);
                break;
            case UiLetterBoardResult.Cancelled:
                (_typing, _naming) = (false, Guid.Empty);
                break;
        }
    }
}

/// <summary>The page's pen in the game: Kiln's drawing kit.</summary>
internal sealed class StablePen(UiKit kit) : IStablePen
{
    private static readonly UiNineSliceOptions Stretched = new() { Stretch = true };

    private readonly Dictionary<string, UiImage?> _pictures = [];
    private readonly UiTokenOverride _ink = new();
    private UiDraw _ui = null!;
    private float _x, _y, _pageX, _pageY;
    private bool _focused;

    /// <summary>For this frame, with the page's upper left corner in pixels.</summary>
    internal StablePen On(UiDraw ui, float x, float y)
    {
        (_ui, _x, _y) = (ui, x, y);
        return this;
    }

    private float X(float units) => MathF.Round(_x + kit.U(units));
    private float Y(float units) => MathF.Round(_y + kit.U(units));

    public void Fill(Box at, Color color) => kit.Rect(X(at.X), Y(at.Y), Math.Max(X(at.X) + 1, X(at.Right)), Math.Max(Y(at.Y) + 1, Y(at.Bottom)), color);
    public void Fill(Box at, UiToken token) => Fill(at, kit.TokenColor(token));

    public void Blend(Box at, Color from, Color to)
    {
        Fill(at, to);
        // The game's own fade, which is white and gone at its right end. Kiln may still load it: then the bar has one colour for a moment.
        if (UiGameLook.Art(UiArt.GradientRight) is { State: UiArtState.Ready } fade)
            _ = _ui.NineSlice(fade, X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), from, UiLayer.Window, Stretched);
    }

    public void Line(Box around, Color color, float thickness)
    {
        // Four strips inside the box: an outline of Kiln's stands half outside, and a part that scrolls cuts that off.
        var t = Math.Max(thickness, 1 / Math.Max(kit.Scale, 0.01f));
        Fill(around with { Height = t }, color);
        Fill(around with { Y = around.Bottom - t, Height = t }, color);
        Fill(new(around.X, around.Y + t, t, around.Height - 2 * t), color);
        Fill(new(around.Right - t, around.Y + t, t, around.Height - 2 * t), color);
    }

    public void Picture(string path, Box at, Color? tint = null)
    {
        // A picture shrunk to less than half its size flickers, so there is a small one of each.
        var small = path.EndsWith("-small.png", StringComparison.Ordinal) ? path : path[..^4] + "-small.png";
        var large = small[..^10] + ".png";
        var pixels = kit.U(at.Width);
        if ((pixels <= Load(small)?.Width * 1.25f ? Load(small) : Load(large) ?? Load(small)) is { } picture)
            _ = _ui.NineSliceImage(picture, X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), Stretched, tint);
    }

    public bool Has(string path) => Load(path) is not null;

    public void Armor(string armor, Box at)
    {
        // Until its item is there, or for one of another version: a horse's face plate.
        if ((armor == DragonArmor.Key ? DragonArmor.ItemId : HorseArmors.ItemIdOf(armor)) is not { IsNone: false } item)
        {
            Picture("icons/armor.png", at, StablePainter.Icon);
            return;
        }
        kit.At(X(at.X), Y(at.Y));
        _ui.ItemIconTrimmed(item, X(at.Right) - X(at.X));
    }

    private UiImage? Load(string path) => _pictures.TryGetValue(path, out var known) ? known : _pictures[path] = Mounts.Picture(path);

    public void Say(string words, float x, float y, GameTextStyle style, float size, Color? ink = null, TextAlign align = TextAlign.Left)
    {
        if (words.Length == 0) return;
        using (_ui.TokenOverride(InkOf(style, ink ?? StablePainter.Ink))) _ui.StyledText(X(x), Y(y), words, style, size, align);
    }

    private UiTokenOverride InkOf(GameTextStyle style, Color ink) =>
        _ink.SetType(style, kit.Tokens.TypeOf(style) with { Color = UiToken.Ink, Uppercase = false }).SetColor(UiToken.Ink, ink);

    public float WidthOf(string words, GameTextStyle style, float size) => words.Length == 0 ? 0 : kit.Measure(words, style, size).Width / kit.Scale;
    public string Fit(string words, GameTextStyle style, float size, float width) => kit.Fit(words, style, size, kit.U(Math.Max(0, width)));

    public void Lines(string words, Box at, float size, Color ink)
    {
        if (words.Length == 0) return;
        using (_ui.TokenOverride(InkOf(GameTextStyle.UiControl, ink)))
            _ = kit.Paragraph(X(at.X), Y(at.Y), kit.U(at.Width), words, GameTextStyle.UiControl, size, UiToken.Ink, maxLines: 2, lineGap: 1.2f);
    }

    public (bool Clicked, bool Hovered) Hit(string id, Box at, bool focus = false, bool disabled = false)
    {
        var (clicked, item) = kit.Hit(id, X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom), focus, disabled);
        _focused = item.Focused;
        return (clicked, item.Hovered && !disabled);
    }

    public bool Focused => _focused;

    public void FocusRing(Box at)
    {
        if (_focused) kit.Focus(X(at.X), Y(at.Y), X(at.Right), Y(at.Bottom));
    }

    public float ButtonWidth(string label, bool compact) => kit.ButtonSize(label, compact).Width / kit.Scale;

    public bool Button(string id, string label, Box at, UiButtonKind kind, bool disabled = false, bool compact = false, bool focus = false)
    {
        if (focus) _ui.FocusKeyboardHere();
        return kit.ButtonAt(X(at.X), Y(at.Y), label + id, kind, new() { Disabled = disabled, Compact = compact }, kit.U(at.Width));
    }

    private readonly List<UiHint> _hints = [];

    public bool Hints(Box at, bool canPick)
    {
        _hints.Clear();
        if (canPick) _hints.Add(new(UiHintAction.Confirm, Texts.Local("stable/pick")));
        _hints.Add(new(UiHintAction.Back, Texts.Local("window/close")));
        kit.At(X(at.X), Y(at.Y));
        return _ui.HintBar(_hints) == _hints.Count - 1;
    }

    public void BeginScroll(Box at, float contents)
    {
        var body = kit.BeginBody("##horses", X(at.X), X(at.Right), Y(at.Y), Y(at.Bottom));
        (_pageX, _pageY, _x, _y, _end) = (_x, _y, body.X0, body.Top, body.Top + kit.U(contents));
    }

    private float _end;

    // Its lower edge at the lower edge of what is seen; for one that is seen without that, the game's window stays at the top.
    public void Shows() => _ui.ScrollHere(1);

    public void EndScroll()
    {
        kit.EndBody(_end);
        (_x, _y) = (_pageX, _pageY);
    }
}
