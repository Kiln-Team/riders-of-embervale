// SPDX-License-Identifier: MIT
// The stable window drawn without a game: a pen that writes down every box and word. What it wrote is checked for things that stand on
// each other or outside the window, at the sizes players have. With WARHORSE_PAGES set to a file the pages are written there as JSON.
#pragma warning disable KILNX033
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class StableWindowTests
{
    private static readonly Dictionary<string, Dictionary<string, float>> Widths =
        Environment.GetEnvironmentVariable("WARHORSE_LETTERS") is { Length: > 0 } file
            ? JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, float>>>(File.ReadAllText(file))! : [];

    private sealed record Drawn(string Kind, Box At, string Words = "", string Style = "", float Size = 0, uint Color = 0, string Align = "", string Id = "", bool Off = false, bool Scrolls = false);

    private sealed class Pen : IStablePen
    {
        internal readonly List<Drawn> All = [];
        internal string? Presses { get; init; }
        /// <summary>What the pointer is over, and what the keyboard stands on.</summary>
        internal string? PointsAt { get; init; }
        internal string? StandsOn { get; init; }
        internal List<string> TookFocus { get; } = [];
        public bool Focused { get; private set; }
        private float _x, _y;
        private bool _scrolls;
        internal Box Part { get; private set; }
        internal float Contents { get; private set; }

        private void Add(Drawn one) => All.Add(one with { At = one.At with { X = one.At.X + _x, Y = one.At.Y + _y }, Scrolls = _scrolls });

        private static uint Of(Color c) => (uint)(c.R << 24 | c.G << 16 | c.B << 8 | c.A);

        public void Fill(Box at, Color color) => Add(new("fill", at, Color: Of(color)));
        public void Fill(Box at, UiToken token) => Add(new("token", at, token.ToString()));
        public void Blend(Box at, Color from, Color to) => Add(new("blend", at, Of(to).ToString(System.Globalization.CultureInfo.InvariantCulture), Color: Of(from)));
        public void Line(Box around, Color color, float thickness) => Add(new("line", around, Size: thickness, Color: Of(color)));
        public void Picture(string path, Box at, Color? tint = null) => Add(new("picture", at, path, Color: Of(tint ?? Color.White)));

        public bool Has(string path) => Pictures.Contains(path);
        internal HashSet<string> Pictures { get; init; } = [];
        public void Armor(string armor, Box at) => Add(new("armor", at, armor));

        public void Say(string words, float x, float y, GameTextStyle style, float size, Color? ink = null, TextAlign align = TextAlign.Left)
        {
            var wide = WidthOf(words, style, size);
            var left = align switch { TextAlign.Right => x - wide, TextAlign.Center => x - wide / 2, _ => x };
            Add(new("words", new(left, y, wide, size * 1.2f), words, style.ToString(), size, Of(ink ?? StablePainter.Ink), align.ToString()));
        }

        public float WidthOf(string words, GameTextStyle style, float size)
        {
            var bold = style is GameTextStyle.UiListName or GameTextStyle.UiSubsection or GameTextStyle.UiWindowTitle or GameTextStyle.UiButton;
            if (!Widths.TryGetValue(bold ? "bold" : "regular", out var letters)) return words.Length * size * 0.5f;
            return words.Sum(c => letters.TryGetValue(c.ToString(), out var w) ? w : 0.5f) * size;
        }

        public string Fit(string words, GameTextStyle style, float size, float width)
        {
            if (WidthOf(words, style, size) <= width) return words;
            var keep = words.Length;
            while (keep > 0 && WidthOf(words[..keep] + "…", style, size) > width) keep--;
            return words[..keep].TrimEnd() + "…";
        }

        public void Lines(string words, Box at, float size, Color ink) => Add(new("lines", at, words, nameof(GameTextStyle.UiControl), size, Of(ink)));

        public (bool Clicked, bool Hovered) Hit(string id, Box at, bool focus = false, bool disabled = false)
        {
            Add(new("hit", at, Id: id, Off: disabled));
            if (focus) TookFocus.Add(id);
            Focused = id == StandsOn;
            return (id == Presses && !disabled, id == PointsAt && !disabled);
        }

        public void FocusRing(Box at) { }
        public float ButtonWidth(string label, bool compact) => Math.Max(compact ? 120 : 170, WidthOf(label, GameTextStyle.UiButton, 21) + 38);

        public bool Button(string id, string label, Box at, UiButtonKind kind, bool disabled = false, bool compact = false, bool focus = false)
        {
            Add(new("button", compact ? at with { Height = 40 } : at, label, kind.ToString(), Id: id, Off: disabled));
            if (focus) TookFocus.Add(id);
            return id == Presses && !disabled;
        }

        public bool Hints(Box at, bool canPick)
        {
            Add(new("hints", at, canPick ? "pick" : ""));
            return Presses == "close";
        }

        public void BeginScroll(Box at, float contents) => (_x, _y, _scrolls, Part, Contents) = (at.X, at.Y, true, at, contents);
        public void EndScroll() => (_x, _y, _scrolls) = (0, 0, false);
        /// <summary>How far the cards are scrolled, as the game does it: until the lower edge of this one is in sight.</summary>
        internal float Scrolled { get; private set; }
        internal List<string> Shown { get; } = [];
        public void Shows()
        {
            var one = All[^1];
            Assert.Equal(("hit", true), (one.Kind, one.Scrolls));
            Shown.Add(one.Id);
            Scrolled = Math.Clamp(one.At.Bottom - Part.Bottom, 0, Math.Max(0, Contents - Part.Height));
        }
    }

    private static HorseCard Horse(int n, string name = "", string coat = "bay", HorseGifts? gifts = null) => new()
    {
        Id = new Guid(n, 0, 0, new byte[8]), Name = name, Livery = coat, Where = HorseWhereabouts.Home, Health = 400, HealthMax = 480,
        Rarity = (gifts ?? HorseGifts.Average).Rarity, Gifts = HorseCard.Pack(gifts ?? HorseGifts.Average),
    };

    private static readonly HorseCard Comet = Horse(1, "Comet", "grey", new(.86, .6, .55, .7, .42, .5)) with
    {
        Chosen = true, Where = HorseWhereabouts.Out, Distance = 3, Health = 440, HealthMax = 440,
    };

    private static readonly HorseCard[] Five =
    [
        Comet,
        Horse(2),
        Horse(3, "Nightmare", "black", new(.74, .68, .6, .52, .81, .93)) with { Health = 200, HealthMax = 600 },
        Horse(4, "Donnerhall von der Aue", "chestnut", new(.31, .72, .44, .26, .62, .54)),
        Horse(5, "Biscuit", "cream", new(.45, .5, .92, .66, .35, .4)) with { Where = HorseWhereabouts.Downed, Health = 0, RestSeconds = 350 },
    ];

    private static HorseView View(params HorseCard[] horses) => new() { Stalls = 8, Horses = horses };

    private static (Pen Pen, StableLayout At, StableClicked Clicked) Draw(HorseView view, string language = "en", Guid picked = default, StableSays says = default, float? width = null, float? height = null,
        float grow = 1, string? presses = null, double age = 0, string? pointsAt = null, string? standsOn = null, HashSet<string>? pictures = null, bool armorHere = true)
    {
        // The server says why she can't be called in the reader's language, and the window names the keys in it: the pages have the key of both.
        if (view.Dragon is { WhyNot.Length: > 0 } hers) view = view with { Dragon = hers with { WhyNot = Texts.Get(language, hers.WhyNot) } };
        if (Texts.EnglishLines.ContainsKey(says.Keys ?? "")) says = says with { Keys = Texts.Get(language, says.Keys!, "Shift", "Space", "Ctrl", "S + Ctrl", "C") };
        var model = WindowModel.Of(true, view, age, picked, armorHere: armorHere);
        var wings = view.Horses.Any(h => h.HasWings);
        // As the window lays it out: the dragon's card is one more.
        var (cards, stalls) = (view.Horses.Count + view.Dragons, view.Stalls + view.Dragons);
        var full = StableLayout.WindowFor(cards, stalls, wings, model.ShowLooks, grow);
        var at = new StableLayout((width ?? full.Width) - 2 * StableLayout.Frame, (height ?? full.Height) - 2 * StableLayout.Frame, cards, stalls, wings, model.ShowLooks, grow);
        var pen = new Pen { Presses = presses, PointsAt = pointsAt, StandsOn = standsOn, Pictures = pictures ?? [] };
        if (says == default) says = new(Keys: StableWindow.RideHelp(model, ["Shift", "Space", "Ctrl", "S + Ctrl", "C"], ["Shift", "Space", "Ctrl"], (k, a) => Texts.Get(language, k, a)));
        var clicked = new StablePainter((key, args) => Texts.Get(language, key, args)).Draw(pen, at, view, model, says, age);
        return (pen, at, clicked);
    }

    /// <summary>One that only a later version of the mod knows (<see cref="TamedHorse.IsAway"/>) has its card, but no horse's picture on it, says why it doesn't come, and there is nothing to ask of it.</summary>
    [Theory]
    [InlineData("en", "Unknown animal")]
    [InlineData("de", "Unbekanntes Tier")]
    [InlineData("fr", "Animal inconnu")]
    public void AnAnimalOfALaterVersionIsShownAsWhatItIs(string language, string called)
    {
        var strange = Horse(6, "", "dusk") with { Chosen = true, Armor = "t3" };
        var view = View(strange, Comet with { Chosen = false });
        var (pen, _, _) = Draw(view, language);
        Assert.Contains(pen.All, d => d.Words == called);
        Assert.DoesNotContain(pen.All, d => d.Words == Texts.Get(language, "coat/bay"));
        Assert.Contains(pen.All, d => d.Kind == "lines" && d.Words == Texts.Get(language, "window/away"));
        Assert.Contains("grey", Assert.Single(pen.All, d => d.Kind == "picture" && d.Words.StartsWith("icons/portraits/", StringComparison.Ordinal)).Words);
        var model = WindowModel.Of(true, view, 0, armorHere: true);
        Assert.Equal((false, false, false, false), (model.CanCall, model.CanSetFree, model.CanChangeLook, model.CanChangeArmor));
        Assert.Empty(model.Armors);
        Assert.True(WindowModel.Of(true, view, 0, Comet.Id, armorHere: true).CanCall);
    }

    [Fact]
    public void EveryHorseHasACardAndTheOtherStallsAreEmpty()
    {
        var (pen, at, _) = Draw(View(Five));
        Assert.Equal((4, 2, 8), (at.Columns, at.Rows, at.Cells));
        Assert.Equal(5, pen.All.Count(d => d.Kind == "hit" && d.Scrolls));
        Assert.Equal(3, pen.All.Count(d => d.Words == "Empty stall"));
        Assert.Contains(pen.All, d => d.Words == "5 of 8 horses");
        // One row is enough for up to four.
        Assert.Equal(1, Draw(View(Comet)).At.Rows);
        Assert.Equal(1, Draw(View(Five[..4])).At.Rows);
        Assert.Equal(2, new StableLayout(1194, 800, 2, 2).Cells);  // no empty stall where there is none
        Assert.Equal(9, new StableLayout(1194, 800, 9, 2).Cells);  // and no horse is left out because the server has fewer stalls now
        Assert.Equal(1, new StableLayout(1194, 800, 0, 1).Cells);
    }

    /// <summary>An animal that is no horse: its own coats to choose from, no place for armour, no gift for flight, and not a word of a horse anywhere.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void AnotherAnimalIsShownInItsOwnWords(string language)
    {
        using var lives = Strider.Lives();
        var reed = Horse(1, coat: "reed") with { Chosen = true, Where = HorseWhereabouts.Downed, RestSeconds = 60, Health = 0, Distance = 4 };
        var (pen, _, _) = Draw(View(reed) with { Tamed = false }, language);
        Assert.Equal(["##look-reed", "##look-dusk"], pen.All.Where(d => d.Id.StartsWith("##look", StringComparison.Ordinal)).Select(d => d.Id));
        Assert.DoesNotContain(pen.All, d => d.Id == "##armor-place");
        Assert.DoesNotContain(pen.All, d => d.Words.Contains("flight", StringComparison.Ordinal));
        Assert.All(pen.All.Where(d => d.Kind is "words" or "button" or "lines"), d => Assert.False(WordsTests.NamesAHorse(d.Words), d.Words));
        Assert.Contains(pen.All, d => d.Words == Texts.Get(language, "any:stable/count", 1, 8));
        Assert.Contains(pen.All, d => d.Words == Texts.Get(language, "any:window/downed-note", "1:00"));
    }

    [Fact]
    public void TheStallsAreCountedAsHorsesUntilAnotherAnimalStandsInOne()
    {
        using var lives = Strider.Lives();
        var pegasus = Horse(6, "Skye", "pegasus");
        Assert.Contains(Draw(View(Horse(2), pegasus)).Pen.All, d => d.Words == "2 of 8 horses");
        Assert.Contains(Draw(View(Horse(2), Horse(3, coat: "reed"))).Pen.All, d => d.Words == "2 of 8 mounts");
        // A horse can still be any horse, with wings or without, and no other animal.
        var looks = Draw(View(Comet) with { Tamed = false }).Pen.All.Where(d => d.Id.StartsWith("##look", StringComparison.Ordinal)).Select(d => d.Id[7..]);
        Assert.Equal(["bay", "black", "grey", "chestnut", "cream", "pegasus"], looks);
    }

    [Fact]
    public void ALongNameStandsInFullUnderTheCards()
    {
        var (pen, _, _) = Draw(View(Five), picked: Five[3].Id);
        Assert.Contains(pen.All, d => d is { Kind: "words", Scrolls: false, Words: "Donnerhall von der Aue" });
        Assert.Contains(pen.All, d => d is { Kind: "words", Scrolls: true } && d.Words.StartsWith("Donner", StringComparison.Ordinal) && d.Words.EndsWith('…'));
    }

    [Fact]
    public void AHorseWithoutANameIsCalledByItsCoatOnce()
    {
        var (pen, _, _) = Draw(View(Horse(2, coat: "black") with { Chosen = true }));
        Assert.Equal(1, pen.All.Count(d => d is { Kind: "words", Scrolls: true, Words: "Black" }));
        Assert.Equal(1, pen.All.Count(d => d is { Kind: "words", Scrolls: false, Words: "Black" }));
    }

    [Fact]
    public void OnlyAHorseWithWingsShowsAGiftForFlight()
    {
        var pegasus = Horse(6, "Skye", "pegasus", HorseGifts.Average with { Flight = .7 }) with { Chosen = true };
        var (with, at, _) = Draw(View(pegasus, Horse(2)));
        Assert.True(at.Wings);
        Assert.Equal(2, with.All.Count(d => d.Kind == "picture" && d.Words.Contains("flight", StringComparison.Ordinal)));  // its card and the part under it
        Assert.DoesNotContain(Draw(View(Five)).Pen.All, d => d.Words.Contains("flight", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>What each gift does in the air is said where the armour's effect is, as long as the pointer or the focus is on that gift.</summary>
    [Theory, InlineData("en"), InlineData("de"), InlineData("fr")]
    public void AGiftOfOneWithWingsSaysWhatItDoesInTheAir(string language)
    {
        var pegasus = Horse(6, "Skye", "pegasus", HorseGifts.Average with { Flight = .7 }) with { Chosen = true };
        string Line(string? pointsAt, string? standsOn = null, StableSays says = default) => Assert.Single(Draw(View(pegasus), language, says: says, pointsAt: pointsAt, standsOn: standsOn).Pen.All, d => d.Kind == "lines").Words;
        HashSet<string> all = [];
        foreach (var gift in Enum.GetValues<HorseGift>())
        {
            var line = Line($"##gift-{gift}");
            Assert.Equal(Texts.Get(language, StablePainter.AirGiftKeys[(int)gift]), line);
            Assert.StartsWith(Texts.Get(language, StablePainter.GiftKeys[(int)gift]), line, StringComparison.Ordinal);
            Assert.Equal(line, Line(null, $"##gift-{gift}"));
            Assert.True(all.Add(line));
        }
        // That setting it free is for good comes before it.
        Assert.Equal(Texts.Get(language, "stable/free-note"), Line("##gift-Speed", says: new(AsksToFree: true)));
        // A horse has nothing to point at there.
        Assert.DoesNotContain(Draw(View(Five), language).Pen.All, d => d.Id.StartsWith("##gift-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("###stable-call", (int)StableClick.Call)]
    [InlineData("###stable-order", (int)StableClick.Order)]
    [InlineData("###stable-home", (int)StableClick.SendHome)]
    [InlineData("###stable-name", (int)StableClick.Name)]
    [InlineData("###stable-free", (int)StableClick.Free)]
    [InlineData("close", (int)StableClick.Close)]
    [InlineData("nothing", (int)StableClick.None)]
    public void AClickSaysWhatAndOnWhichHorse(string presses, int click)
    {
        var clicked = Draw(View(Five), presses: presses).Clicked;
        Assert.Equal((StableClick)click, clicked.What);
        if ((StableClick)click is not (StableClick.None or StableClick.Close)) Assert.Equal(Comet.Id, clicked.Horse);
    }

    [Fact]
    public void ACardPicksItsHorse()
    {
        Assert.Equal(new StableClicked(StableClick.Pick, Five[2].Id), Draw(View(Five), presses: $"##horse-{Five[2].Id:N}").Clicked);
        Assert.Equal(new StableClicked(StableClick.Call, Five[2].Id), Draw(View(Five), picked: Five[2].Id, presses: "###stable-call").Clicked);
        var fallen = Comet with { Where = HorseWhereabouts.Downed, RestSeconds = 60 };
        Assert.Equal(StableClick.HelpUp, Draw(View(fallen), presses: "###stable-help").Clicked.What);
    }

    [Fact]
    public void TheLooksAreOnlyThereWhereAHorseCanChangeThem()
    {
        Assert.DoesNotContain(Draw(View(Five)).Pen.All, d => d.Id.StartsWith("##look", StringComparison.Ordinal));
        var old = View(Comet) with { Tamed = false };
        Assert.Equal(new StableClicked(StableClick.Look, Comet.Id, "cream"), Draw(old, presses: "##look-cream").Clicked);
        Assert.Equal(StableClick.None, Draw(old, presses: "##look-grey").Clicked.What);  // it looks like that
    }

    /// <summary>What a player reads about the picked horse: the question before it is set free, then what the server said, then what to do.</summary>
    [Fact]
    public void TheOneLineSaysWhatMattersMost()
    {
        string Line(StableSays says, HorseCard horse) => Draw(View(horse), says: says).Pen.All.Single(d => d.Kind == "lines").Words;
        var fallen = Comet with { Where = HorseWhereabouts.Downed, RestSeconds = 60 };
        var said = new StableSays("Comet follows you.", Keys: "keys");
        Assert.Equal(Texts.Get("en", "stable/free-note"), Line(said with { AsksToFree = true }, Comet));
        Assert.Equal("Comet follows you.", Line(said, fallen));
        Assert.Equal(Texts.Get("en", "window/downed-note", "1:00"), Line(said with { Line = "" }, fallen));
        Assert.Equal("keys", Line(said with { Line = "" }, Comet));
    }

    // -------------------------------------------------------------------------------------------------------- what it wears

    private static readonly StableSays Dressing = new(Keys: "keys", Dressing: true);
    private static HorseView With(HorseCard horse, params ArmorChoice[] armors) => View(horse) with { Armors = armors };
    private static string[] Offers(Pen pen) => [.. pen.All.Where(d => d.Kind == "hit" && d.Id.StartsWith("##armor-", StringComparison.Ordinal) && d.Id != "##armor-place").Select(d => d.Id[8..])];
    private static string LastLine(Pen pen) => pen.All.Last(d => d.Kind == "words").Words;

    [Fact]
    public void ThePictureOfWhatItWearsOpensTheRowOfArmours()
    {
        var view = With(Comet with { Armor = "t2" }, new ArmorChoice("t5", 1, false));
        var (pen, at, clicked) = Draw(view, presses: "##armor-place");
        Assert.Equal(new StableClicked(StableClick.Armor, Comet.Id), clicked);
        Assert.Equal("t2", pen.All.Single(d => d.Kind == "armor").Words);
        Assert.Empty(Offers(pen));
        // Nothing on: an empty outline in the same place.
        var bare = Draw(With(Comet)).Pen.All;
        Assert.DoesNotContain(bare, d => d.Kind == "armor");
        Assert.Single(bare, d => d.Words == "icons/armor-none.png");

        // The row takes the place of the gifts' words and of the buttons, and the cards stay as they were.
        var (row, _, _) = Draw(view, says: Dressing);
        Assert.Equal(["t5", "off"], Offers(row));
        Assert.Equal(["Cancel"], row.All.Where(d => d.Kind == "button").Select(d => d.Words));
        Assert.DoesNotContain(row.All, d => d is { Scrolls: false, Words: "Speed" });
        Assert.Equal(pen.All.Where(d => d.Scrolls), row.All.Where(d => d.Scrolls));
        Assert.Equal(new StableClicked(StableClick.Armor, Comet.Id), Draw(view, says: Dressing, presses: "###stable-armor-cancel").Clicked);
    }

    /// <summary>A build without the armours has no empty place for them, also for the horse from before that has always had some on.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("t4-crimson")]
    public void WhereThereIsNoArmourToHaveNothingSpeaksOfIt(string worn)
    {
        var view = With(Comet with { Armor = worn, ArmorStays = worn.Length > 0 });
        var (pen, at, _) = Draw(view, armorHere: false);
        Assert.DoesNotContain(pen.All, d => d.Kind == "armor" || d.Id.StartsWith("##armor", StringComparison.Ordinal) || d.Words.Contains("armor-none", StringComparison.Ordinal));
        Assert.Equal(at.About.X, pen.All.Single(d => d is { Kind: "words", Scrolls: false, Words: "Comet" }).At.X, 0.01);
        Assert.Equal(StableClick.None, Draw(view, presses: "##armor-place", armorHere: false).Clicked.What);
        var free = Draw(view, says: new(Keys: "keys", AsksToFree: true), armorHere: false).Pen.All.Single(d => d.Kind == "lines").Words;
        Assert.Equal(Texts.Get("en", "stable/free-note"), free);
    }

    [Fact]
    public void APictureInTheRowPutsThatArmourOnAndTheOutlineTakesItOff()
    {
        var view = With(Comet with { Armor = "t2" }, new ArmorChoice("t5", 1, false), new ArmorChoice("t4-violet", 1, true));
        Assert.Equal(new StableClicked(StableClick.Wear, Comet.Id, "t5"), Draw(view, says: Dressing, presses: "##armor-t5").Clicked);
        Assert.Equal(new StableClicked(StableClick.Wear, Comet.Id, "t4-violet"), Draw(view, says: Dressing, presses: "##armor-t4-violet").Clicked);
        Assert.Equal(new StableClicked(StableClick.Wear, Comet.Id, ""), Draw(view, says: Dressing, presses: "##armor-off").Clicked);
    }

    /// <summary>There are no names under the pictures: the one that is pointed at, or that the keyboard stands on, says what it is and does.</summary>
    [Fact]
    public void TheRowSaysWhatIsPointedAt()
    {
        var view = With(Comet with { Armor = "t2" }, new ArmorChoice("t7", 2, false), new ArmorChoice("t3", 1, true));
        Assert.Equal("Choose an armor from your bag.", LastLine(Draw(view, says: Dressing).Pen));
        Assert.Equal("Emberflight Barding: hits hurt it 38 % less than without armor.", LastLine(Draw(view, says: Dressing, pointsAt: "##armor-t7").Pen));
        Assert.Equal("Bronze Barding: hits hurt it 15 % less than without armor. Waits for room in your bag.", LastLine(Draw(view, says: Dressing, standsOn: "##armor-t3").Pen));
        Assert.Equal("Take off its armor", LastLine(Draw(view, says: Dressing, pointsAt: "##armor-off", standsOn: "##armor-t3").Pen));
        Assert.Contains(Draw(view, says: Dressing).Pen.All, d => d is { Kind: "words", Words: "2", Scrolls: false });
        // The place itself says it too.
        string About(HorseCard horse) => Draw(With(horse), pointsAt: "##armor-place").Pen.All.Single(d => d.Kind == "lines").Words;
        Assert.Equal("Copper Barding: hits hurt it 10 % less than without armor.", About(Comet with { Armor = "t2" }));
        Assert.Equal("It wears no armor.", About(Comet));
        Assert.Equal("Armor from a newer version: hits hurt it 20 % less than without armor.", About(Comet with { Armor = "t9" }));
    }

    /// <summary>The legendary armours stand first in the row, in the colour of what is legendary, and say what they do for the rider. The owner didn't find them
    /// in a row of their own at the other end of the window, and took the horse's armour off instead: that stands last now.</summary>
    [Fact]
    public void TheLegendaryArmoursStandFirstAndTakingItOffLast()
    {
        var view = With(Comet with { Armor = "t2" }, new("t5", 1, false), new("l1", 1, false), new("l4", 2, true));
        var (pen, at, clicked) = Draw(view, says: Dressing, presses: "##armor-l1");
        Assert.Equal(new StableClicked(StableClick.Wear, Comet.Id, "l1"), clicked);
        Assert.Equal(["l1", "l4", "t5", "off"], Offers(pen));
        Box Of(string armor) => pen.All.Single(d => d.Id == "##armor-" + armor).At;
        Assert.Equal(0, Of("l1").X);
        Assert.Equal(Of("l1").Y, Of("t5").Y);
        Assert.True(Of("l4").Right < Of("t5").X);
        Assert.Contains(pen.All, d => d.Kind == "line" && d.At == Of("l1") && d.Color == 0xf2a144_ff);
        Assert.DoesNotContain(pen.All, d => d.Kind == "line" && d.At == Of("t5") && d.Color == 0xf2a144_ff);
        // With every armour there is they still lie side by side, short of the button that closes the row.
        var all = Draw(With(Comet with { Armor = "t2" }, [.. HorseArmors.All.Select(a => new ArmorChoice(a.Key, 1, false))]), says: Dressing).Pen;
        var row = all.All.Where(d => d.Kind == "hit" && d.Id.StartsWith("##armor-", StringComparison.Ordinal) && d.Id != "##armor-place").Select(d => d.At).ToArray();
        Assert.Equal(HorseArmors.All.Count, row.Length);
        Assert.All(row.Zip(row.Skip(1)), two => Assert.True(two.First.Right < two.Second.X));
        Assert.True(row[^1].Right < at.Width - 60);
        Assert.Contains(pen.All, d => d is { Kind: "words", Scrolls: false, Words: "Comet" });

        (string, string) Says(HorseView from, string pointsAt) => Draw(from, says: Dressing, pointsAt: pointsAt).Pen is var one
            ? (LastLine(one), one.All.Single(d => d.Kind == "lines").Words) : default;
        Assert.Equal(("Oathlight Barding: hits hurt it 42 % less than without armor.", "In the saddle you slowly heal, in a fight too."), Says(view, "##armor-l1"));
        Assert.Equal(("Shroudgrown Barding: hits hurt it 42 % less than without armor. Waits for room in your bag.", "In the saddle you last 2 minutes longer in the Shroud."),
            Says(view, "##armor-l4"));
        Assert.Equal("Frostfang Barding: hits hurt it 26 % less than without armor.", Says(view, "##armor-t5").Item1);
        // A server without the powers promises none.
        Assert.DoesNotContain("In the saddle", Says(view with { Powers = false }, "##armor-l1").Item2);
        // With no other armour there the keyboard goes to them.
        Assert.Equal(["##armor-l2"], Draw(With(Comet, new ArmorChoice("l2", 1, false)), says: Dressing with { Refocus = true }).Pen.TookFocus);
    }

    [Fact]
    public void AHorseInLegendaryArmourSaysWhatItDoesForItsRider()
    {
        var view = With(Comet with { Livery = "pegasus", Armor = "l3" });
        string About(HorseView from) => Draw(from, pointsAt: "##armor-place").Pen.All.Single(d => d.Kind == "lines").Words;
        Assert.Equal("Hushblade Barding: hits hurt it 42 % less than without armor. In the saddle enemies notice you later.", About(view));
        Assert.Equal("Hushblade Barding: hits hurt it 42 % less than without armor.", About(view with { Powers = false }));
        // They fit a horse with wings, and it can choose among them where nothing else does.
        var winged = With(Comet with { Livery = "pegasus" }, new("t4-violet", 1, false), new("l1", 1, false));
        Assert.Equal("Choose an armor from your bag.", LastLine(Draw(winged, says: Dressing).Pen));
        Assert.Equal(StableClick.Wear, Draw(winged, says: Dressing, presses: "##armor-l1").Clicked.What);
        Assert.Equal(StableClick.None, Draw(winged, says: Dressing, presses: "##armor-t4-violet").Clicked.What);
    }

    [Fact]
    public void WhereNothingCanBeChosenTheRowSaysWhy()
    {
        (string, string) Row(HorseView view) => (string.Join(" ", Offers(Draw(view, says: Dressing).Pen)), LastLine(Draw(view, says: Dressing).Pen));
        Assert.Equal(("", "You have no horse armor with you."), Row(With(Comet)));
        // Another piece of what it wears already is no change.
        Assert.Equal(("off", "You have no other horse armor with you."), Row(With(Comet with { Armor = "t2" }, new ArmorChoice("t2", 1, false))));
        Assert.Equal(("", "Comet can't take off what it wears on this server."), Row(With(Comet with { Armor = "t2", ArmorStays = true }, new ArmorChoice("t5", 1, false))));
        var winged = With(Comet with { Livery = "pegasus" }, new ArmorChoice("t4-violet", 1, false));
        Assert.Equal(("t4-violet", "The armor you have with you doesn't fit Comet."), Row(winged));
        Assert.Equal(StableClick.None, Draw(winged, says: Dressing, presses: "##armor-t4-violet").Clicked.What);
    }

    [Fact]
    public void TheKeyboardGoesToTheRowAndBack()
    {
        var view = With(Comet with { Armor = "t2" }, new ArmorChoice("t5", 1, false));
        Assert.Equal(["##armor-t5"], Draw(view, says: Dressing with { Refocus = true }).Pen.TookFocus);
        Assert.Equal(["##armor-place"], Draw(view, says: new(Refocus: true)).Pen.TookFocus);
        Assert.Equal(["###stable-armor-cancel"], Draw(With(Comet), says: Dressing with { Refocus = true }).Pen.TookFocus);
        Assert.Empty(Draw(view, says: Dressing).Pen.TookFocus);
    }

    [Theory]
    [InlineData((int)HorseWhereabouts.Home, -1, true)]
    [InlineData((int)HorseWhereabouts.Out, 3, true)]
    [InlineData((int)HorseWhereabouts.Ridden, 0, false)]
    [InlineData((int)HorseWhereabouts.Changing, 3, false)]
    [InlineData((int)HorseWhereabouts.Downed, 3, false)]
    [InlineData((int)HorseWhereabouts.Downed, -1, true)]
    public void OnlyAHorseThatStandsOrRestsAtHomeChangesItsArmour(int where, float distance, bool can)
    {
        var horse = Comet with { Where = (HorseWhereabouts)where, Distance = distance };
        Assert.Equal(can ? StableClick.Armor : StableClick.None, Draw(With(horse), presses: "##armor-place").Clicked.What);
    }

    [Fact]
    public void ThePortraitShowsWhatTheHorseWearsWhereThereIsSuchAPicture()
    {
        HashSet<string> drawn = ["icons/portraits/grey-t2.png", "icons/portraits/grey-bare.png"];
        string Portrait(HorseCard horse, HashSet<string>? has) => Draw(View(horse), pictures: has).Pen.All.Single(d => d.Words.StartsWith("icons/portraits/", StringComparison.Ordinal)).Words;
        Assert.Equal("icons/portraits/grey-t2.png", Portrait(Comet with { Armor = "t2" }, drawn));
        Assert.Equal("icons/portraits/grey-bare.png", Portrait(Comet, drawn));
        Assert.Equal("icons/portraits/grey.png", Portrait(Comet with { Armor = "t5" }, drawn));
        Assert.Equal("icons/portraits/grey.png", Portrait(Comet, null));
    }

    /// <summary>A horse to choose has saddle and bridle always, and is shown in its first armour; a pegasus comes with nothing on, and looks like that in the list and in the wild too.</summary>
    [Fact]
    public void APegasusToChooseIsShownBare()
    {
        HashSet<string> drawn = [.. Liveries.All.SelectMany(l => new[] { $"icons/portraits/{l.Key}.png", $"icons/portraits/{l.Key}-bare.png" })];
        Assert.Equal("icons/portraits/pegasus-bare.png", StablePainter.PictureOf("pegasus", drawn.Contains));
        Assert.Equal("icons/portraits/grey.png", StablePainter.PictureOf("grey", drawn.Contains));
        Assert.Equal("icons/portraits/pegasus.png", StablePainter.PictureOf("pegasus", static name => !name.Contains("bare", StringComparison.Ordinal)));
        Assert.Equal(("icons/hud/pegasus-bare.png", "icons/hud/grey.png"), (WildHudPainter.HeadOf("pegasus"), WildHudPainter.HeadOf("grey")));
    }

    [Fact]
    public void WhereTheNameIsWrittenThereAreNoButtons() =>
        Assert.DoesNotContain(Draw(View(Five), says: new(Naming: true)).Pen.All, d => d.Kind == "button");

    /// <summary>The name at the head of a card: its one line or two.</summary>
    private static List<Drawn> CardName(Pen pen) => [.. pen.All.Where(d => d is { Kind: "words", Scrolls: true, Style: nameof(GameTextStyle.UiListName) })];

    /// <summary>What each of our animals is called, in every language, stands on its card in full: smaller where it has to be, and on two lines
    /// only where that is not enough. The one that was called last has as much room as the others.</summary>
    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void EveryAnimalsNameStandsInFullOnItsCard(string language)
    {
        var coats = Texts.EnglishLines.Keys.Where(k => k.StartsWith("coat/", StringComparison.Ordinal)).Select(k => k[5..]).ToList();
        Assert.Contains("leopard-snow", coats);
        foreach (var (width, height, chosen) in new[] { (0f, 0f, false), (0f, 0f, true), (1280f, 720f, true), (Narrowest.Width, Narrowest.Height, true) })
            foreach (var coat in coats)
            {
                var (pen, at, _) = Draw(View(Horse(1, coat: coat) with { Chosen = chosen }), language, width: width > 0 ? width : null, height: height > 0 ? height : null);
                var lines = CardName(pen);
                var card = at.Card(0);
                Assert.Equal(Texts.Get(language, Liveries.CoatKeyOf(coat)), string.Join(' ', lines.Select(d => d.Words)));
                Assert.All(lines, d => Assert.InRange(d.Size, 20, 25));
                Assert.All(lines, d => Assert.True(d.At.Right <= card.Right - 14 + 0.5f, $"{d} is past the card"));
                Assert.InRange(lines.Count, 1, 2);
            }
    }

    /// <summary>A name the player gave gets smaller first, down to four fifths, and only then is cut.</summary>
    [Fact]
    public void AGivenNameGetsSmallerBeforeItIsCut()
    {
        var card = (string name) => Assert.Single(CardName(Draw(View(Horse(1, name))).Pen));
        var full = card("Comet");
        Assert.Equal(("Comet", 25f), (full.Words, full.Size));
        var wide = new Pen().WidthOf("m", GameTextStyle.UiListName, 1);
        var room = Draw(View(Horse(1))).At.Card(0).Width - 18 - StableLayout.Portrait - 12 - 14;
        // A little longer than its line: smaller, and all of it. Much longer: as small as it gets, and cut.
        var some = card(new string('m', (int)(room / wide / 22)));
        Assert.True(some.Size is < 25 and >= 20 && !some.Words.EndsWith('…'), $"{some}");
        var long_ = card(new string('m', (int)(room / wide / 14)));
        Assert.True(long_.Size == 20 && long_.Words.EndsWith('…'), $"{long_}");
    }

    /// <summary>A screen as Kiln has it: at every opening the size of its options, and a size asked for once (<c>UiPlacer.PlanScreen</c>).</summary>
    private sealed class Screen
    {
        private (float Width, float Height)? _asked;
        private bool _appearing;
        internal (float Width, float Height) Shown { get; private set; }
        internal ScreenSize Size { get; }

        internal Screen() => Size = new(StableLayout.WindowFor(1, 8, wings: false, looks: false, grow: 1), (width, height) => _asked = (width, height));

        internal void Open() { _appearing = true; Size.Opened(); }

        /// <summary>One frame, with the size its contents want; none while it only says that it waits.</summary>
        internal (float Width, float Height) Frame((float Width, float Height)? wants)
        {
            if (_appearing) Shown = Size.Opens;
            if (_asked is { } size) Shown = size;
            (_asked, _appearing) = (null, false);
            if (wants is { } it) Size.Wants(it);
            else Size.Forget();
            return Shown;
        }
    }

    [Fact]
    public void OpenedAgainTheWindowHasTheSameSize()
    {
        var full = StableLayout.WindowFor(8, 9, wings: true, looks: false, grow: 1);
        var screen = new Screen();
        screen.Open();
        screen.Frame(null);           // the server has not answered
        screen.Frame(full);
        Assert.Equal(full, screen.Frame(full));
        for (var again = 0; again < 2; again++)
        {
            screen.Open();
            // The last answer is still there: the first frame has the size already.
            Assert.Equal(full, screen.Frame(full));
            Assert.Equal(full, screen.Frame(full));
        }
        // Another server: it starts as it did the first time, and grows again.
        screen.Size.Forget();
        screen.Open();
        Assert.Equal(screen.Size.Opens, screen.Frame(null));
        screen.Frame(full);
        Assert.Equal(full, screen.Frame(full));
    }

    /// <summary>Narrower than any screen is with a size from Kiln's settings page: at 150 % each of them, 4:3 too, is at least 1280 units wide (<c>ui_scale.h</c>). Only a larger size written into kiln.json gets there.</summary>
    private static readonly (float Width, float Height) Narrowest = (1024, 720);

    /// <summary>Four cards in a row, and three only there: four are so narrow then that "Schneeleopard" is cut.</summary>
    [Theory]
    [InlineData(1024, 3)]
    [InlineData(1280, 4)]
    [InlineData(1920, 4)]
    public void OnlyTheNarrowestWindowHasThreeCardsInARow(float width, int columns)
    {
        var at = new StableLayout(Math.Min(width, StableLayout.WindowFor(9, 9, true, false, 1).Width) - 2 * StableLayout.Frame, 672, 9, 9, Wings: true);
        Assert.Equal(columns, at.Columns);
        Assert.InRange(at.Card(0).Width, 234, 330);
    }

    public static TheoryData<string, string, float, float, float> Sizes()
    {
        var all = new TheoryData<string, string, float, float, float>();
        foreach (var language in new[] { "en", "de", "fr" })
            foreach (var page in Pages().Keys)
            {
                all.Add(language, page, 0, 0, 1);         // its own size: 1920x1080 and all the other screens at Kiln's usual size
                all.Add(language, page, 0, 0, 1.4f);      // the largest text
                all.Add(language, page, 1280, 720, 1);    // Kiln's largest size: the screen has only so many units then
                all.Add(language, page, Narrowest.Width, Narrowest.Height, 1);
            }
        return all;
    }

    private static Dictionary<string, (HorseView View, Guid Picked, StableSays Says)> Pages()
    {
        HorseCard[] full = [.. Five, Horse(7, "Ötzi", "bay"), Horse(8), Horse(9, "Skye", "pegasus", new HorseGifts(.9, .8, .7, .8, .6, .9, .8))];
        StableSays keys = new(Keys: "window/ride-help"), flies = new(Keys: "own-dragon/ride-help");
        var night = Ember with { Color = "b", Armor = DragonArmor.Key, Armors = [], Calls = true, Where = HorseWhereabouts.Out };
        return new()
        {
            ["five"] = (View(Five), default, keys),
            ["set free"] = (View(Five), Five[3].Id, keys with { AsksToFree = true }),
            ["fallen"] = (View([Comet with { Where = HorseWhereabouts.Downed, RestSeconds = 245, Health = 0, Distance = 42 }, .. Five[1..]]), default, keys),
            ["full, wings"] = (View(full), full[7].Id, keys),
            ["armour"] = (View([Comet with { Armor = "t2" }, .. Five[1..]]) with { Armors = [new("t3", 1, false), new("t4-violet", 1, false), new("t5", 2, false), new("t7", 1, true)] },
                default, keys with { Dressing = true }),
            ["armour, all"] = (View(full) with { Armors = [.. HorseArmors.All.Select(a => new ArmorChoice(a.Key, 1, false))] }, full[2].Id, keys with { Dressing = true }),
            ["armour, wings"] = (View(full) with { Armors = [.. HorseArmors.All.Select(a => new ArmorChoice(a.Key, 1, false))] }, full[7].Id, keys with { Dressing = true }),
            ["armour, legends"] = (View([Five[3] with { Chosen = true, Armor = "l2" }, .. Five[..3]]) with { Armors = [new("l1", 1, false), new("l3", 2, false), new("l4", 1, true)] },
                default, keys with { Dressing = true }),
            ["armour, none"] = (View(Comet) with { Tamed = false }, default, keys with { Dressing = true }),
            ["one"] = (View(Comet), default, keys),
            ["none"] = (View(), default, keys),
            ["looks"] = (View(Comet) with { Tamed = false, CallWaitSeconds = 3 }, default, keys),
            ["looks, many"] = (View(Five) with { Tamed = false }, default, keys),
            ["her card"] = (View(Five) with { Dragon = Ember }, default, keys),
            ["her, at home"] = (View(Five) with { Dragon = Ember with { Calls = true } }, default, flies),
            ["her, no sky"] = (View(Five) with { Dragon = Ember with { Calls = true, WhyNot = "own-dragon/no-sky" } }, default, flies),
            ["her, wearing"] = (View(full) with { Dragon = night with { Distance = 64 } }, Ember.Id, flies with { Fresh = true }),
            ["her, beside"] = (View(Five) with { Dragon = night with { Beside = true, Distance = 5 } }, Ember.Id, flies),
            ["her, too far"] = (View(Five) with { Dragon = night with { Beside = true, Distance = 17, WhyNot = "own-dragon/closer" } }, Ember.Id, flies),
            ["her, ridden"] = (View(Five) with { Dragon = night with { Where = HorseWhereabouts.Ridden, WhyNot = "own-dragon/get-off-first" } }, Ember.Id, flies),
            ["her, set free"] = (View(Five) with { Dragon = night with { Distance = 64 } }, Ember.Id, flies with { AsksToFree = true }),
            ["her, choosing"] = (View(Comet) with { Dragon = Ember with { Armor = DragonArmor.Key, Armors = [new(DragonArmor.Key, 2, true)] } }, Ember.Id, flies with { Dressing = true }),
            ["only her"] = (View() with { Dragon = Ember with { Name = "", Calls = true }, Tamed = false, CallWaitSeconds = 3 }, default, flies),
            ["seven and her"] = (View([Horse(1, coat: "pegasus") with { Chosen = true }, Horse(2), Horse(3, coat: "leopard-snow"), Horse(4, coat: "scorpion-desert"), Horse(5, coat: "croc-swamp"),
                    Horse(6, coat: "turtle-moss"), Horse(7, coat: "fox-arctic")]) with { Dragon = Ember with { Name = "", Armor = DragonArmor.Key, Armors = [] } },
                default, keys),
            // Some that can't be read, one that this version doesn't know, and the dragon can't be read either.
            ["unread"] = (View([Horse(1, "Clack", Unread.One) with { Chosen = true, HealthMax = 0 }, Horse(2, "", Unread.One) with { HealthMax = 0 }, Horse(3, coat: "dusk"), Horse(4, coat: "leopard-snow"),
                    Horse(5, coat: "turtle-moss"), Horse(6, coat: "fox-arctic")]) with { Dragon = Lost }, default, keys),
            ["unread, set free?"] = (View([Horse(2, "", Unread.One) with { HealthMax = 0 }, .. Five]), Horse(2).Id, keys),
            ["her, unread"] = (View(Five) with { Dragon = Lost }, Lost.Id, flies),
            ["all unread"] = (View(Horse(1, "", Unread.All) with { Chosen = true, HealthMax = 0 }) with { Stalls = 1, Dragon = Ember }, default, keys),
            ["her, all unread"] = (View(Horse(1, "", Unread.All) with { Chosen = true, HealthMax = 0 }) with { Stalls = 1, Dragon = Ember with { Armor = DragonArmor.Key } }, Ember.Id, flies),
            // One of every kind, unnamed, and the dragon in her armour.
            ["all kinds"] = (View([Horse(1, coat: "pegasus") with { Chosen = true }, Horse(2), Horse(3, coat: "leopard-snow"), Horse(4, coat: "scorpion-desert"), Horse(5, coat: "croc-swamp"),
                    Horse(6, coat: "turtle-moss"), Horse(7, coat: "fox-arctic"), Horse(8, coat: "fox-red")]) with { Dragon = Ember with { Name = "", Armor = DragonArmor.Key, Armors = [] } },
                default, keys),
            ["fox"] = (View(Horse(1, "Vixen", "fox-red") with { Chosen = true }), default, default),
            ["turtle"] = (View(Horse(1, "Moss", "turtle-moss") with { Chosen = true }), default, default),
        };
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void NothingStandsOnAnythingElseOrOutsideTheWindow(string language, string page, float width, float height, float grow)
    {
        var (view, picked, says) = Pages()[page];
        var (pen, at, _) = Draw(view, language, picked, says, width > 0 ? width : null, height > 0 ? height : null, grow, pictures: HerPortraits);
        var window = new Box(0, 0, at.Width, at.Height);
        var part = pen.Part;
        // The part with the cards ends above the line over the lower part, and shows at least most of a row.
        Assert.True(part.Bottom < at.Lower, $"cards to {part.Bottom}, the lower part from {at.Lower}");
        Assert.True(part.Height >= 100, $"only {part.Height} for the cards");
        // At its own size all of them are there at once; a full stable and the dragon are one more than two rows hold, and scroll.
        if (width == 0 && at.Rows <= 2) Assert.True(part.Height >= pen.Contents - 0.5f, $"{pen.Contents} of cards in {part.Height}");
        foreach (var one in pen.All.Where(d => d.Kind != "token"))
        {
            Assert.True(one.At.X >= -0.5f && one.At.Right <= window.Right + 0.5f, $"{one} is outside");
            if (!one.Scrolls) Assert.True(one.At.Y >= -0.5f && one.At.Bottom <= window.Bottom + 0.5f, $"{one} is outside");
            else Assert.True(one.At.Bottom <= part.Y + pen.Contents + 0.5f, $"{one} is under the cards");
        }

        // Words, pictures, buttons and lines never touch each other. The horn stands beside the name, the bars beside their words.
        var solid = pen.All.Where(d => d.Kind is "words" or "button" or "lines" or "hints" or "armor" || d.Kind == "picture" && !d.Id.Contains("look", StringComparison.Ordinal)).ToList();
        for (var i = 0; i < solid.Count; i++)
            for (var j = i + 1; j < solid.Count; j++)
            {
                if (solid[i].Scrolls != solid[j].Scrolls) continue;
                // How many there are of an armour stands on its picture.
                if (solid[i].Kind == "armor" && int.TryParse(solid[j].Words, out _)) continue;
                // The horn stands on the corner of its animal's picture.
                if (solid[j].Words == "icons/war-horn.png" && solid[i].Words.StartsWith("icons/portraits/", StringComparison.Ordinal)) continue;
                Box a = solid[i].At, b = solid[j].At;
                Assert.False(a.X < b.Right - 0.5f && b.X < a.Right - 0.5f && a.Y < b.Bottom - 0.5f && b.Y < a.Bottom - 0.5f, $"{solid[i]} stands on {solid[j]}");
            }
    }

    /// <summary>The dragon's pictures, as they are in the package.</summary>
    private static readonly HashSet<string> HerPortraits = [.. new[] { "dragon-a", "dragon-b", "dragon-a-night", "dragon-b-night" }.Select(name => $"icons/portraits/{name}.png")];

    private static readonly DragonCard Ember = new() { Id = new Guid(99, 0, 0, new byte[8]), Name = "Ember", Where = HorseWhereabouts.Home, Armors = [new(DragonArmor.Key, 1, false)] };

    [Fact]
    public void TheDragonHasACardAfterTheHorsesAndHerArmourWhereTheirsIs()
    {
        var view = View(Comet) with { Dragon = Ember };
        var (pen, at, clicked) = Draw(view, presses: $"##dragon-{Ember.Id:N}");
        Assert.Equal(new StableClicked(StableClick.Pick, Ember.Id), clicked);
        Assert.Equal(1, Draw(View(Comet)).At.Rows);
        Assert.Equal(1, at.Rows);                                                   // it takes the place of an empty stall
        Assert.Equal(2, pen.All.Count(d => d.Words == "Empty stall"));
        Assert.Contains(pen.All, d => d.Words == "1 of 8 horses");                  // she is no horse of theirs

        // Picked, the lower part is about her: the place for armour, her name, and what can be asked of her. Her gifts do nothing yet, so there is no word of them.
        var (hers, _, open) = Draw(view, picked: Ember.Id, presses: "##armor-place");
        Assert.Equal(new StableClicked(StableClick.Armor, Ember.Id), open);
        Assert.Equal(["Call", "Name", "Set free"], Buttons(hers));
        Assert.DoesNotContain(hers.All, d => StablePainter.GiftKeys.Any(key => d is { Scrolls: false } && d.Words == Texts.Get("en", key)));
        Assert.DoesNotContain(hers.All, d => d.Kind == "picture" && !d.Scrolls && d.Words.Contains("gifts", StringComparison.Ordinal));
        Assert.Contains(hers.All, d => d is { Scrolls: false, Words: "Ember" });
        // With nothing on her the place shows the outline of a dragon's head, and nowhere a horse's.
        Assert.Contains(hers.All, d => d is { Scrolls: false, Words: "icons/dragon-armor-none.png" });
        Assert.DoesNotContain(hers.All, d => d is { Scrolls: false, Words: "icons/armor-none.png" });

        var (row, _, on) = Draw(view, picked: Ember.Id, says: Dressing, presses: $"##armor-{DragonArmor.Key}");
        Assert.Equal(new StableClicked(StableClick.Wear, Ember.Id, DragonArmor.Key), on);
        Assert.Equal([DragonArmor.Key], Offers(row));
        var wearing = view with { Dragon = Ember with { Armor = DragonArmor.Key, Armors = [] } };
        var off = Draw(wearing, picked: Ember.Id, says: Dressing, presses: "##armor-off");
        Assert.Equal(new StableClicked(StableClick.Wear, Ember.Id, ""), off.Clicked);
        Assert.Equal(["icons/dragon-armor-none.png"], off.Pen.All.Where(d => d.Words.Contains("armor-none", StringComparison.Ordinal)).Select(d => d.Words));
        Assert.Contains(Draw(wearing, picked: Ember.Id).Pen.All, d => d.Kind == "lines" && d.Words == Texts.Get("en", "armor/night-power"));
        // While they ride her it can't be changed, and a server can switch powers off.
        Assert.False(WindowModel.Of(true, view with { Dragon = Ember with { Where = HorseWhereabouts.Ridden } }, 0, Ember.Id).CanChangeArmor);
        Assert.Null(WindowModel.Of(true, wearing with { Powers = false }, 0, Ember.Id).Worn!.Value.PowerKey);
        // A build without her item shows her and no place for it.
        Assert.False(WindowModel.Of(true, view, 0, Ember.Id, dragonArmorHere: false).ShowArmor);
    }

    [Fact]
    public void WithAFullStableTheDragonsCardIsThereToo()
    {
        var full = View([.. Enumerable.Range(1, 8).Select(n => Horse(n))]) with { Dragon = Ember };
        var (pen, at, _) = Draw(full);
        Assert.Equal((9, 3), (at.Cells, at.Rows));
        Assert.Contains(pen.All, d => d is { Kind: "words", Scrolls: true, Words: "Ember" });
    }

    /// <summary>The window opens with the one that was called last, and its card is in sight, also where the cards are more than there is room for.</summary>
    [Fact]
    public void TheCardItOpensWithIsInSight()
    {
        HorseCard[] eight = [.. Enumerable.Range(1, 8).Select(n => Horse(n))];
        StableSays opens = new(Fresh: true);
        var her = View(eight) with { Dragon = Ember with { Calls = true } };
        var (pen, at, _) = Draw(her, says: opens);
        Assert.Equal([$"##dragon-{Ember.Id:N}"], pen.Shown);
        var card = at.Card(8);
        Assert.True(card.Y - pen.Scrolled >= 0 && card.Bottom - pen.Scrolled <= pen.Part.Height + 0.5f, $"{card} is out of sight at {pen.Scrolled} of {pen.Part}");
        // Only as it opens: afterwards the player scrolls.
        Assert.Empty(Draw(her).Pen.Shown);
        // A horse too: in the first row nothing moves, and in a small window the second one comes up.
        var (first, _, _) = Draw(View([eight[0] with { Chosen = true }, .. eight[1..]]) with { Dragon = Ember }, says: opens);
        Assert.Equal([$"##horse-{eight[0].Id:N}"], first.Shown);
        Assert.Equal(0, first.Scrolled);
        var (small, low, _) = Draw(View([.. eight[..7], eight[7] with { Chosen = true }]), says: opens, height: 620);
        var last = low.Card(7);
        Assert.True(small.Scrolled > 0 && last.Bottom - small.Scrolled <= small.Part.Height + 0.5f, $"{last} is out of sight at {small.Scrolled} of {small.Part}");
    }

    [Fact]
    public void WithNoHorseTheWindowShowsHerPageAndTheCallWhereItGivesOne()
    {
        var view = View() with { Dragon = Ember };
        var model = WindowModel.Of(true, view, 0);
        Assert.Equal((WindowPage.Stable, Ember.Id, true, false), (model.Page, model.Picked, model.CanCall, model.ShowFirst));
        var (pen, _, _) = Draw(view);
        Assert.DoesNotContain(pen.All, d => d.Words == Texts.Get("en", "window/no-horse"));
        Assert.Equal(["Call", "Name", "Set free"], Buttons(pen));
        // Two calls then: hers, and the one that brings the first horse. The horn rests between two of a horse's only.
        var given = view with { Tamed = false };
        Assert.Equal(["Call", "Call a horse", "Name", "Set free"], Buttons(Draw(given).Pen));
        Assert.Equal(new StableClicked(StableClick.First, Ember.Id), Draw(given, presses: "###stable-first").Clicked);
        Assert.Equal(new StableClicked(StableClick.Call, Ember.Id), Draw(given, presses: "###stable-call").Clicked);
        var (rests, _, _) = Draw(given with { CallWaitSeconds = 3 });
        Assert.Equal(["Call", "Call a horse (3 s)", "Name", "Set free"], Buttons(rests));
        Assert.Equal(["###stable-first"], rests.All.Where(d => d is { Kind: "button", Off: true }).Select(d => d.Id));
    }

    private static IEnumerable<string> Buttons(Pen pen) => pen.All.Where(d => d.Kind == "button").Select(d => d.Words);

    /// <summary>Her page was built for her armour only.</summary>
    [Theory]
    [InlineData((byte)HorseWhereabouts.Home, false, "", "Call Name Set free", "")]
    [InlineData((byte)HorseWhereabouts.Home, false, "own-dragon/no-sky", "Call Name Set free", "call")]
    [InlineData((byte)HorseWhereabouts.Out, false, "", "Call Send home Name Set free", "")]
    [InlineData((byte)HorseWhereabouts.Out, true, "", "Get on Send home Name Set free", "")]
    [InlineData((byte)HorseWhereabouts.Out, true, "own-dragon/closer", "Get on Send home Name Set free", "call")]
    [InlineData((byte)HorseWhereabouts.Ridden, false, "own-dragon/get-off-first", "Call Send home Name Set free", "call home free")]
    public void EveryButtonOfHersWorksOrIsGreyAndTheLineSaysWhy(byte whereabouts, bool beside, string why, string buttons, string grey)
    {
        var where = (HorseWhereabouts)whereabouts;
        var view = View(Comet) with { Dragon = Ember with { Where = where, Beside = beside, WhyNot = why, Distance = where == HorseWhereabouts.Out ? 12.4f : -1 } };
        StableSays flies = new(Keys: "own-dragon/ride-help");
        var (pen, _, _) = Draw(view, picked: Ember.Id, says: flies);
        Assert.Equal(buttons, string.Join(" ", Buttons(pen)));
        Assert.Equal(grey.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(id => "###stable-" + id), pen.All.Where(d => d is { Kind: "button", Off: true }).Select(d => d.Id));
        var line = Assert.Single(pen.All, d => d.Kind == "lines").Words;
        Assert.Equal(why.Length > 0 ? Texts.Get("en", why) : Texts.Get("en", "own-dragon/ride-help", "Shift", "Space", "Ctrl"), line);
        Assert.Equal(where == HorseWhereabouts.Out, pen.All.Any(d => d.Words == "12 m away"));
        // Every one that isn't grey asks for something of hers.
        var model = WindowModel.Of(true, view, 0, Ember.Id);
        foreach (var button in pen.All.Where(d => d.Kind == "button"))
        {
            var clicked = Draw(view, picked: Ember.Id, presses: button.Id).Clicked;
            if (button.Off) Assert.Equal(default, clicked);
            else
            {
                Assert.Equal(Ember.Id, clicked.Horse);
                Assert.True(clicked.What == StableClick.Name || model.AsksFor(clicked)!.Ask >= KitAsk.DragonCall, $"{clicked}");
            }
        }
        // The keyboard and a controller start at the first button, or at her card where that one is grey.
        var focus = Draw(view, picked: Ember.Id, says: flies with { Fresh = true }).Pen.TookFocus;
        Assert.Equal([why.Length > 0 ? $"##dragon-{Ember.Id:N}" : "###stable-call"], focus);
    }

    private static readonly DragonCard Lost = new() { Id = new Guid(98, 0, 0, new byte[8]), Color = Unread.One, Where = HorseWhereabouts.Home, WhyNot = "own-dragon/unread" };

    /// <summary>One that can't be read, a mount, all of them or the dragon: the card and the line say so in the reader's words, every button is grey, and nothing is made up about it.</summary>
    [Theory]
    [InlineData("en", Unread.One, "Unknown animal", "stable/unread")]
    [InlineData("de", Unread.One, "Unbekanntes Tier", "stable/unread")]
    [InlineData("en", Unread.All, "Your mounts", "stable/unread-all")]
    [InlineData("fr", Unread.All, "Vos montures", "stable/unread-all")]
    [InlineData("en", null, "Your dragon", "own-dragon/unread")]
    [InlineData("de", null, "Dein Drache", "own-dragon/unread")]
    public void WhatCantBeReadSaysSoAndOffersNothing(string language, string? coat, string called, string line)
    {
        var view = coat is null ? View(Comet) with { Dragon = Lost } : View(Horse(6, coat: coat) with { Chosen = true, HealthMax = 0 });
        var picked = coat is null ? Lost.Id : Horse(6).Id;
        var (pen, at, _) = Draw(view, language, picked, pictures: HerPortraits);
        var card = at.Card(coat is null ? 1 : 0);
        // On the card: who, and that it can't be read. No gifts, no health, no portrait of somebody else.
        bool On(Drawn d) => d.Scrolls && d.At.X >= card.X && d.At.X < card.Right && d.At.Y - pen.Part.Y >= card.Y && d.At.Y - pen.Part.Y < card.Bottom;
        Assert.Equal($"{called} {Texts.Get(language, "window/unread")}", string.Join(' ', pen.All.Where(d => d.Kind == "words" && On(d)).Select(d => d.Words)));   // the name may take two lines
        Assert.DoesNotContain(pen.All, d => d.Kind == "picture" && On(d) && (d.Words.StartsWith("icons/portraits/", StringComparison.Ordinal) || d.Words.StartsWith("icons/gifts/", StringComparison.Ordinal)));
        Assert.DoesNotContain(pen.All, d => d.Kind == "picture" && !d.Scrolls && d.Words.StartsWith("icons/gifts/", StringComparison.Ordinal));
        Assert.DoesNotContain(pen.All, d => d.Words == Texts.Get(language, "rarity/common"));
        Assert.Equal(Texts.Get(language, line), Assert.Single(pen.All, d => d.Kind == "lines").Words);
        // Also while the focus is on the place of its armour, where nobody knows whether there is any.
        Assert.Equal(Texts.Get(language, line), Assert.Single(Draw(view, language, picked, standsOn: "##armor-place").Pen.All, d => d.Kind == "lines").Words);
        Assert.Equal(["###stable-call", "###stable-name", "###stable-free"], pen.All.Where(d => d is { Kind: "button", Off: true }).Select(d => d.Id));
        Assert.DoesNotContain(pen.All, d => d is { Kind: "button", Off: false });
        // The place of its armour is as grey as they are.
        uint Outline(Pen on) => Assert.Single(on.All, d => d is { Kind: "picture", Scrolls: false } && d.Words is "icons/armor-none.png" or "icons/dragon-armor-none.png").Color;
        var well = coat is null ? View(Comet) with { Dragon = Lost with { Color = "a" } } : View(Horse(6) with { Chosen = true });
        Assert.True((Outline(pen) & 0xff) < (Outline(Draw(well, language, picked).Pen) & 0xff) / 2);
    }

    /// <summary>The mounts can't be read, the dragon can: what would move her armour is as grey as they are, and the same line says why. All else on her page works.</summary>
    [Theory]
    [InlineData("", "###stable-call ###stable-name ###stable-free", "")]
    [InlineData(DragonArmor.Key, "###stable-call ###stable-name", "###stable-free")]
    public void WhileTheMountsCantBeReadHerArmourStaysWhereItIs(string armor, string works, string grey)
    {
        var view = View(Horse(1, "", Unread.All) with { Chosen = true, HealthMax = 0 }) with { Stalls = 1, Dragon = Ember with { Armor = armor } };
        StableSays flies = new(Keys: "own-dragon/ride-help");
        string Line(HorseView of, string? standsOn = null) => Assert.Single(Draw(of, picked: Ember.Id, says: flies, standsOn: standsOn).Pen.All, d => d.Kind == "lines").Words;
        var why = Texts.Get("en", "stable/unread-all");
        Assert.Equal((why, why), (Line(view), Line(view, "##armor-place")));
        // Why she can't come goes before that, but not where her armour is.
        var inside = view with { Dragon = view.Dragon! with { WhyNot = "own-dragon/no-sky" } };
        Assert.Equal((Texts.Get("en", "own-dragon/no-sky"), why), (Line(inside), Line(inside, "##armor-place")));

        var (pen, _, clicked) = Draw(view, picked: Ember.Id, says: flies, presses: "##armor-place");
        Assert.Equal(default, clicked);
        string Buttons(bool off) => string.Join(' ', pen.All.Where(d => d.Kind == "button" && d.Off == off).Select(d => d.Id));
        Assert.Equal((works, grey), (Buttons(false), Buttons(true)));
    }

    [Fact]
    public void SettingHerFreeAsksASecondTimeAndSaysWhatBecomesOfHerArmour()
    {
        foreach (var (armor, key) in new[] { ("", "own-dragon/free-note"), (DragonArmor.Key, "own-dragon/free-note-armor") })
        {
            var (pen, _, _) = Draw(View(Comet) with { Dragon = Ember with { Armor = armor } }, picked: Ember.Id, says: new(AsksToFree: true, Line: "something else"));
            Assert.Equal(Texts.Get("en", key), Assert.Single(pen.All, d => d.Kind == "lines").Words);
            Assert.Contains(pen.All, d => d is { Kind: "button", Words: "Really set free?", Style: nameof(UiButtonKind.Destructive) });
        }
    }

    [Theory]
    [InlineData("a", "", "dragon-a dragon-a-night", "dragon-a")]
    [InlineData("b", "night", "dragon-b dragon-b-night", "dragon-b-night")]
    [InlineData("b", "night", "dragon-b", "dragon-b")]
    [InlineData("a", "later", "dragon-a dragon-a-night", "dragon-a")]
    [InlineData("a", "", "", null)]
    [InlineData("../x", "", "dragon-../x", null)]
    public void HerCardHasHerPortraitAsSoonAsThereIsOne(string color, string armor, string there, string? shown)
    {
        HashSet<string> pictures = [.. there.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(name => $"icons/portraits/{name}.png")];
        var dragon = Ember with { Color = color, Armor = armor };
        Assert.Equal(shown is null ? null : $"icons/portraits/{shown}.png", StablePainter.PortraitOf(dragon, pictures.Contains));
        var (pen, _, _) = Draw(View(Comet) with { Dragon = dragon }, pictures: pictures);
        // Without one it is what she wears, as before.
        Assert.Equal(shown is not null, pen.All.Any(d => d is { Scrolls: true, Kind: "picture" } && d.Words == $"icons/portraits/{shown}.png"));
        Assert.Equal(shown is null, pen.All.Any(d => d.Scrolls && (d.Kind == "armor" || d.Words == "icons/dragon-armor-none.png")));
    }

    /// <summary>A blow of the horn opens this window for all of them, so no card says that the horn is for it. The one picture of it is at the head.</summary>
    [Fact]
    public void NoCardHasTheHorn()
    {
        foreach (var calls in new[] { true, false })
        {
            var (pen, _, _) = Draw(View(Five) with { Dragon = Ember with { Calls = calls } });
            Assert.False(Assert.Single(pen.All, d => d.Words == "icons/war-horn.png").Scrolls);
        }
    }

    [Theory]
    [InlineData("en")]
    [InlineData("de")]
    [InlineData("fr")]
    public void TheStableCardShowsOnlyWhatThePickedMountCanDo(string language)
    {
        object[] riding = ["Shift", "Space", "Ctrl", "S + Ctrl", "C"];
        object[] flying = ["Shift", "Space", "Ctrl"];
        var move = Texts.Get(language, "window/ride-move");
        var gallop = Texts.Get(language, "ride/tip-gallop", "Shift");
        var swimFast = Texts.Get(language, "ride/tip-swim-fast", "Shift");
        var jump = Texts.Get(language, "ride/tip-jump", "Space");
        var rear = Texts.Get(language, "ride/tip-rear", "Ctrl");
        var kick = Texts.Get(language, "ride/tip-kick", "S + Ctrl");
        var off = Texts.Get(language, "ride/tip-off", "C");

        string DrawnLine(HorseView view, Guid picked = default) =>
            Assert.Single(Draw(view, language, picked, pictures: HerPortraits).Pen.All, d => d.Kind == "lines").Words;

        foreach (var coat in new[] { "bay", "pegasus" })
            Assert.Equal(Texts.Get(language, "window/ride-help", riding), DrawnLine(View(Horse(1, coat: coat) with { Chosen = true })));

        foreach (var coat in new[] { "fox-red", "leopard-snow", "croc-swamp", "scorpion-desert" })
        {
            var line = DrawnLine(View(Horse(1, coat: coat) with { Chosen = true }));
            Assert.Equal($"{move} {gallop} · {jump} · {off}", line);
            Assert.DoesNotContain(rear, line);
            Assert.DoesNotContain(kick, line);
            Assert.DoesNotContain("Ctrl", line);
        }

        var turtleLine = DrawnLine(View(Horse(1, coat: "turtle-moss") with { Chosen = true }));
        Assert.Equal($"{move} {swimFast} · {jump} · {off}", turtleLine);
        Assert.DoesNotContain(gallop, turtleLine);
        Assert.DoesNotContain(rear, turtleLine);
        Assert.DoesNotContain(kick, turtleLine);

        var dragonModel = WindowModel.Of(true, View(Comet) with { Dragon = Ember }, 0, Ember.Id);
        Assert.Equal(Texts.Get(language, "own-dragon/ride-help", flying), StableWindow.RideHelp(dragonModel, riding, flying, (k, a) => Texts.Get(language, k, a)));

        var awayModel = WindowModel.Of(true, View(Horse(1, coat: "dusk") with { Chosen = true }), 0);
        Assert.Equal("", StableWindow.RideHelp(awayModel, riding, flying, (k, a) => Texts.Get(language, k, a)));
    }

    [Fact]
    public void ThePagesCanBeLookedAt()
    {
        if (Environment.GetEnvironmentVariable("WARHORSE_PAGES") is not { Length: > 0 } file) return;
        var pages = new Dictionary<string, object>();
        foreach (var language in new[] { "en", "de", "fr" })
            foreach (var (name, (view, picked, says)) in Pages())
                foreach (var (size, width, height, grow) in new[] { ("own", 0f, 0f, 1f), ("large text", 0f, 0f, 1.4f), ("1280x720 units", 1280f, 720f, 1f), ("narrowest", Narrowest.Width, Narrowest.Height, 1f) })
                {
                    var (pen, at, _) = Draw(view, language, picked, says, width > 0 ? width : null, height > 0 ? height : null, grow, pictures: HerPortraits);
                    pages[$"{language}, {name}, {size}"] = new { at.Width, at.Height, pen.Part, pen.Contents, pen.Scrolled, pen.All };
                }
        File.WriteAllText(file, JsonSerializer.Serialize(pages));
    }
}
