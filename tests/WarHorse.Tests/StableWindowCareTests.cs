// SPDX-License-Identifier: MIT
// F10 stable window with care bars, place labels, the visual Places picker and runaway mounts: layout, overlap checks, clicks and wire round-trips.
#pragma warning disable KILNX033
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class StableWindowCareTests
{
    private sealed record Drawn(string Kind, Box At, string Words = "", string Style = "", float Size = 0, uint Color = 0, string Id = "", bool Off = false, bool Scrolls = false);

    private sealed class Pen : IStablePen
    {
        internal readonly List<Drawn> All = [];
        internal string? Presses { get; init; }
        internal string? Rests { get; init; }
        internal HashSet<string> Pictures { get; init; } = [];
        public bool Focused => false;
        private float _x, _y;
        private bool _scrolls;
        internal Box Part { get; private set; }
        internal float Contents { get; private set; }

        private void Add(Drawn one) => All.Add(one with { At = one.At with { X = one.At.X + _x, Y = one.At.Y + _y }, Scrolls = _scrolls });
        private static uint Of(Color c) => (uint)(c.R << 24 | c.G << 16 | c.B << 8 | c.A);

        public void Fill(Box at, Color color) => Add(new("fill", at, Color: Of(color)));
        public void Fill(Box at, UiToken token) => Add(new("token", at, token.ToString()));
        public void Blend(Box at, Color from, Color to) => Add(new("blend", at, Color: Of(from)));
        public void Line(Box around, Color color, float thickness) => Add(new("line", around, Size: thickness, Color: Of(color)));
        public void Picture(string path, Box at, Color? tint = null) => Add(new("picture", at, path, Color: Of(tint ?? Color.White)));
        public bool Has(string path) => Pictures.Contains(path);
        public void Armor(string armor, Box at) => Add(new("armor", at, armor));

        public void Say(string words, float x, float y, GameTextStyle style, float size, Color? ink = null, TextAlign align = TextAlign.Left)
        {
            var wide = WidthOf(words, style, size);
            var left = align switch { TextAlign.Right => x - wide, TextAlign.Center => x - wide / 2, _ => x };
            Add(new("words", new(left, y, wide, size * 1.2f), words, style.ToString(), size, Of(ink ?? StablePainter.Ink)));
        }

        public float WidthOf(string words, GameTextStyle style, float size) => words.Length * size * 0.5f;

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
            return (id == Presses && !disabled, id == Rests);
        }

        public void FocusRing(Box at) { }
        public float ButtonWidth(string label, bool compact) => Math.Max(compact ? 120 : 170, WidthOf(label, GameTextStyle.UiButton, 21) + 38);

        public bool Button(string id, string label, Box at, UiButtonKind kind, bool disabled = false, bool compact = false, bool focus = false)
        {
            Add(new("button", compact ? at with { Height = 40 } : at, label, kind.ToString(), Id: id, Off: disabled));
            return id == Presses && !disabled;
        }

        public bool Hints(Box at, bool canPick)
        {
            Add(new("hints", at, canPick ? "pick" : ""));
            return Presses == "close";
        }

        public void BeginScroll(Box at, float contents) => (_x, _y, _scrolls, Part, Contents) = (at.X, at.Y, true, at, contents);
        public void EndScroll() => (_x, _y, _scrolls) = (0, 0, false);
        public void Shows() { }
    }

    private static Guid IdOf(int n) => new(n, 0, 0, new byte[8]);

    private static HorseCard Horse(int n, string name, string coat = "bay", double food = 1, double water = 1, double rest = 1, Guid homePlace = default, string placeText = "", bool ranAway = false) => new()
    {
        Id = IdOf(n),
        Name = name,
        Livery = coat,
        Where = HorseWhereabouts.Home,
        Health = 440,
        HealthMax = 440,
        Rarity = HorseRarity.Rare,
        Gifts = HorseCard.Pack(HorseGifts.Average),
        Food = HorseHudMessage.Pack(food),
        Water = HorseHudMessage.Pack(water),
        Rest = HorseHudMessage.Pack(rest),
        HomePlace = homePlace,
        PlaceText = placeText,
        RanAway = ranAway,
    };

    private static (Pen Pen, StableLayout At, StableClicked Clicked) Draw(HorseView view, string language = "en", Guid picked = default, StableSays says = default, string? presses = null, float? width = null, float? height = null, float grow = 1, IEnumerable<string>? pictures = null)
    {
        var model = WindowModel.Of(true, view, 0, picked);
        var wings = view.Horses.Any(h => h.HasWings);
        var (cards, stalls) = (view.Horses.Count + view.Dragons, view.Stalls + view.Dragons);
        var full = StableLayout.WindowFor(cards, stalls, wings, model.ShowLooks, grow, view.AnyCareActive, view.ShowPlaceLine);
        var at = new StableLayout((width ?? full.Width) - 2 * StableLayout.Frame, (height ?? full.Height) - 2 * StableLayout.Frame, cards, stalls, wings, model.ShowLooks, grow, view.AnyCareActive, view.ShowPlaceLine);
        var pen = new Pen { Presses = presses, Pictures = pictures is null ? [] : [.. pictures] };
        var clicked = new StablePainter((k, a) => Texts.Get(language, k, a)).Draw(pen, at, view, model, says, 0);
        return (pen, at, clicked);
    }

    private static string Says(HorseCard horse, bool points, string language = "en", bool food = true, StableSays says = default)
    {
        var view = new HorseView { Open = true, CareEnabled = true, CareFood = food, Stalls = 8, Horses = [horse] };
        var model = WindowModel.Of(true, view, 0, horse.Id);
        var full = StableLayout.WindowFor(1, 8, horse.HasWings, model.ShowLooks, 1, view.AnyCareActive, view.ShowPlaceLine);
        var at = new StableLayout(full.Width - 2 * StableLayout.Frame, full.Height - 2 * StableLayout.Frame, 1, 8, horse.HasWings, model.ShowLooks, 1, view.AnyCareActive, view.ShowPlaceLine);
        var pen = new Pen { Rests = points ? $"##horse-{horse.Id:N}" : null };
        new StablePainter((k, a) => Texts.Get(language, k, a)).Draw(pen, at, view, model, says, 0);
        return string.Join("\n", pen.All.Where(d => d.Kind == "lines").Select(d => d.Words));
    }

    /// <summary>A player on Nexus asked where the game says what their horse eats: at the card, and unasked once it is hungry.</summary>
    [Fact]
    public void TheWindowSaysWhatAMountEats()
    {
        const string grain = "It eats grain, vegetables, fruit and sugar.";
        Assert.Contains(grain, Says(Horse(1, "Comet"), points: true));
        Assert.DoesNotContain(grain, Says(Horse(1, "Comet"), points: false));
        Assert.Contains(grain, Says(Horse(1, "Comet", food: 0.3), points: false));
        Assert.DoesNotContain(grain, Says(Horse(1, "Comet", food: 0.3), points: true, food: false));
        Assert.DoesNotContain(grain, Says(Horse(1, "Comet", food: 0.3, ranAway: true), points: true));
        Assert.Contains("Busy.", Says(Horse(1, "Comet", food: 0.3), points: false, says: new StableSays { Line = "Busy.", LineOk = false }));
        Assert.Contains("Futter: Getreide", Says(Horse(1, "Comet"), points: true, language: "de"));
        Assert.Contains("It eats raw meat.", Says(Horse(1, "Rime", coat: "fox-red"), points: true));
    }

    [Fact]
    public void HorseViewAndPlaceCardsSurviveTheWire()
    {
        var bedId = IdOf(50);
        var horseId = IdOf(1);
        var dragonId = IdOf(90);
        var original = new HorseView
        {
            Open = true,
            CareEnabled = true,
            ShowPlaceLine = true,
            CanWander = true,
            OpenPlaceId = bedId,
            Stalls = 8,
            Horses = [Horse(1, "Comet", "grey", 0.72, 0.36, 0.12, bedId, "Stall in Home", ranAway: true) with { Wanders = true }],
            Dragon = new DragonCard
            {
                Id = dragonId,
                Color = "b",
                Name = "Ember",
                Where = HorseWhereabouts.Home,
                Food = HorseHudMessage.Pack(0.9),
                Water = HorseHudMessage.Pack(0.45),
                Rest = HorseHudMessage.Pack(0.15),
                HomePlace = IdOf(51),
                PlaceText = "Dragon Roost in Peak",
                RanAway = true,
                Wanders = true,
            },
            Places =
            [
                new PlaceCard { Id = bedId, Kind = StablePieceKind.Stall, BaseName = "Home", Sheltered = true, MountId = horseId, IsDragon = false, MountName = "Comet", MountCoat = "grey", MountArmor = "t2", Wanders = true },
                new PlaceCard { Id = IdOf(51), Kind = StablePieceKind.Roost, BaseName = "Peak", Sheltered = true, MountId = dragonId, IsDragon = true, MountName = "Ember", MountCoat = "b", Wanders = true },
            ],
        };

        var w = new NetWriter();
        original.Encode(w);
        var r = new NetReader(w.ToArray());
        var got = HorseView.Decode(ref r);

        Assert.Equal((true, true, true, bedId), (got.CareEnabled, got.ShowPlaceLine, got.CanWander, got.OpenPlaceId));
        Assert.Equal(original.Horses[0], got.Horses[0]);
        Assert.Equal(original.Dragon!.Food, got.Dragon!.Food);
        Assert.Equal(original.Dragon.Water, got.Dragon.Water);
        Assert.Equal(original.Dragon.Rest, got.Dragon.Rest);
        Assert.Equal(original.Dragon.HomePlace, got.Dragon.HomePlace);
        Assert.Equal(original.Dragon.PlaceText, got.Dragon.PlaceText);
        Assert.Equal(original.Dragon.RanAway, got.Dragon.RanAway);
        Assert.Equal(original.Dragon.Wanders, got.Dragon.Wanders);
        Assert.Equal(original.Places, got.Places);
    }

    [Fact]
    public void CareBarsAndPlaceTextShowOnlyWhenEnabledAndNeverWhenOff()
    {
        var bedId = IdOf(50);
        var comet = Horse(1, "Comet", "grey", 0.85, 0.42, 0.14, bedId, "Stall in Home") with { Chosen = true };
        var homeless = Horse(2, "Biscuit", "cream", 1.0, 0.9, 0.8);

        var on = new HorseView { Stalls = 4, CareEnabled = true, ShowPlaceLine = true, Horses = [comet, homeless] };
        var (penOn, _, _) = Draw(on);
        Assert.Contains(penOn.All, d => d.Id == "##tab-mounts");
        Assert.Contains(penOn.All, d => d.Id == "##tab-places");
        Assert.Contains(penOn.All, d => d.Kind == "words" && d.Words == "Stall in Home");
        Assert.Contains(penOn.All, d => d.Kind == "words" && d.Words == "No place yet");
        // Without a place on a picked mount, the lower note tells them what to build.
        var (penNoPlace, _, _) = Draw(on, picked: homeless.Id);
        Assert.Contains(penNoPlace.All, d => d.Kind == "lines" && d.Words == Texts.Get("en", "place/no-stable-note"));

        // With both off (exact beta.6 mode): no tabs, no place labels, no care bars.
        var off = on with { CareEnabled = false, ShowPlaceLine = false };
        var (penOff, _, _) = Draw(off);
        Assert.DoesNotContain(penOff.All, d => d.Id is "##tab-mounts" or "##tab-places");
        Assert.DoesNotContain(penOff.All, d => d.Words is "Stall in Home" or "No place yet");
    }

    [Fact]
    public void PlacesVisualPickerAssignsFitsAndDisablesIncompatibleMounts()
    {
        var narrowBed = IdOf(60);
        var roost = IdOf(61);
        var stall = IdOf(62);
        var horse = Horse(1, "Comet", "bay") with { Chosen = true };
        var croc = Horse(2, "Snap", "croc-swamp");
        var dragon = new DragonCard { Id = IdOf(90), Color = "a", Name = "Ember", Where = HorseWhereabouts.Home };

        var view = new HorseView
        {
            Stalls = 4,
            CareEnabled = true,
            ShowPlaceLine = true,
            Horses = [horse, croc],
            Dragon = dragon,
            Places =
            [
                new PlaceCard { Id = narrowBed, Kind = StablePieceKind.StrawBed, BaseName = "Meadow", Sheltered = false },
                new PlaceCard { Id = stall, Kind = StablePieceKind.Stall, BaseName = "Barn", Sheltered = true },
                new PlaceCard { Id = roost, Kind = StablePieceKind.Roost, BaseName = "Cliff", Sheltered = true, MountId = dragon.Id, IsDragon = true, MountName = "Ember", MountCoat = "a" },
            ],
        };

        // Clicking Places tab emits TabPlaces.
        Assert.Equal(StableClick.TabPlaces, Draw(view, presses: "##tab-places").Clicked.What);

        // On Straw Bed: horse fits (enabled), wide crocodile and dragon do NOT fit (disabled).
        var onBed = new StableSays(OnPlaces: true, PickedPlace: narrowBed);
        var (bedPen, _, _) = Draw(view, says: onBed, pictures: StableBlocks.All.Select(s => s.Icon));
        Assert.False(bedPen.All.Single(d => d.Id == $"##assign-{horse.Id:N}").Off);
        Assert.True(bedPen.All.Single(d => d.Id == $"##assign-{croc.Id:N}").Off);
        Assert.True(bedPen.All.Single(d => d.Id == $"##assign-{dragon.Id:N}").Off);
        Assert.True(bedPen.All.Single(d => d.Id == "###stable-clear-place").Off);
        Assert.Contains(bedPen.All, d => d.Kind == "picture" && d.Words == StableBlocks.Of(StablePieceKind.StrawBed).Icon);
        Assert.Contains(bedPen.All, d => d.Kind == "picture" && d.Words == StableBlocks.Of(StablePieceKind.Stall).Icon);
        Assert.Contains(bedPen.All, d => d.Kind == "picture" && d.Words == StableBlocks.Of(StablePieceKind.Roost).Icon);

        // On Stall: horse fits (enabled), wide crocodile and dragon do NOT fit (disabled).
        var onStall = new StableSays(OnPlaces: true, PickedPlace: stall);
        var (stallPen, _, _) = Draw(view, says: onStall);
        Assert.False(stallPen.All.Single(d => d.Id == $"##assign-{horse.Id:N}").Off);
        Assert.True(stallPen.All.Single(d => d.Id == $"##assign-{croc.Id:N}").Off);
        Assert.True(stallPen.All.Single(d => d.Id == $"##assign-{dragon.Id:N}").Off);

        // Clicking Comet on the empty Straw Bed sends AssignPlace(place=narrowBed, text="<comet>:0").
        var assign = Draw(view, says: onBed, presses: $"##assign-{horse.Id:N}").Clicked;
        Assert.Equal(new StableClicked(StableClick.AssignPlace, narrowBed, $"{horse.Id:N}:0"), assign);
        var req = WindowModel.Of(true, view, 0).AsksFor(assign)!;
        Assert.Equal(new HorseRequest(KitAsk.AssignPlace, $"{horse.Id:N}:0", narrowBed), req);
        Assert.True(KitServer.TryParseMountTarget(req.Text, out var parsedId, out var parsedDragon));
        Assert.Equal((horse.Id, false), (parsedId, parsedDragon));

        // On Dragon Roost: only the dragon fits; Clear place is enabled because Ember occupies it.
        var onRoost = new StableSays(OnPlaces: true, PickedPlace: roost);
        var (roostPen, _, _) = Draw(view, says: onRoost);
        Assert.True(roostPen.All.Single(d => d.Id == $"##assign-{horse.Id:N}").Off);
        Assert.True(roostPen.All.Single(d => d.Id == $"##assign-{croc.Id:N}").Off);
        Assert.False(roostPen.All.Single(d => d.Id == $"##assign-{dragon.Id:N}").Off);
        Assert.False(roostPen.All.Single(d => d.Id == "###stable-clear-place").Off);

        // Clicking Clear place sends UnassignPlace(roost).
        var cleared = Draw(view, says: onRoost, presses: "###stable-clear-place").Clicked;
        Assert.Equal(new StableClicked(StableClick.ClearPlace, roost), cleared);
        Assert.Equal(new HorseRequest(KitAsk.UnassignPlace, Horse: roost), WindowModel.Of(true, view, 0).AsksFor(cleared));
    }

    [Fact]
    public void RunawayHorseAndDragonShowRanAwayMarkAreaAndSetFree()
    {
        var runawayHorse = Horse(1, "Comet", "grey", food: 0, water: 0.4, rest: 0.5, ranAway: true) with { Chosen = true };
        var runawayDragon = new DragonCard { Id = IdOf(90), Color = "b", Name = "Ember", Where = HorseWhereabouts.Home, Food = 0, RanAway = true };
        var view = new HorseView { Stalls = 4, CareEnabled = true, ShowPlaceLine = true, Horses = [runawayHorse], Dragon = runawayDragon };

        foreach (var (picked, label) in new[] { (runawayHorse.Id, "Comet"), (runawayDragon.Id, "Ember") })
        {
            var model = WindowModel.Of(true, view, 0, picked);
            Assert.True(model.IsRanAway && model.CanMarkArea && model.CanSetFree);
            Assert.False(model.CanCall || model.ShowOrders || model.CanChangeArmor);

            var (pen, _, clicked) = Draw(view, picked: picked, presses: "###stable-mark");
            Assert.Contains(pen.All, d => d.Kind == "words" && d.Words == "Ran away");
            Assert.Contains(pen.All, d => d.Kind == "lines" && d.Words == Texts.Get("en", "window/ran-away-note"));
            Assert.Contains(pen.All, d => d.Id == "###stable-mark" && !d.Off && d.Words == "Mark area");
            Assert.DoesNotContain(pen.All, d => d.Id == "###stable-call");
            Assert.Contains(pen.All, d => d.Id == "###stable-free" && !d.Off);
            Assert.Equal(new StableClicked(StableClick.MarkArea, picked), clicked);
            Assert.Equal(new HorseRequest(KitAsk.MarkRunaway, Horse: picked), model.AsksFor(clicked));
            Assert.False(string.IsNullOrEmpty(label));
        }
    }

    [Theory]
    [InlineData("en", false)]
    [InlineData("de", false)]
    [InlineData("fr", false)]
    [InlineData("en", true)]
    [InlineData("de", true)]
    [InlineData("fr", true)]
    public void CareAndPlacesPagesHaveNoOverlapsOrOutOfBounds(string language, bool onPlaces)
    {
        var stallId = IdOf(50);
        var bedId = IdOf(51);
        var roostId = IdOf(52);
        var view = new HorseView
        {
            Stalls = 8,
            CareEnabled = true,
            ShowPlaceLine = true,
            CanWander = true,
            Horses =
            [
                Horse(1, "Comet", "grey", 0.9, 0.4, 0.15, stallId, "Stall in Home") with { Chosen = true, Wanders = true },
                Horse(2, "Snap", "croc-swamp", 0.2, 0.8, 0.6),
                Horse(3, "Skye", "pegasus", 0.95, 0.95, 0.95) with { Gifts = HorseCard.Pack(HorseGifts.Average with { Flight = 0.8 }) },
                Horse(4, "Biscuit", "cream", 0, 0.3, 0.4, ranAway: true),
            ],
            Dragon = new DragonCard { Id = IdOf(90), Color = "b", Name = "Ember", Where = HorseWhereabouts.Home, Food = HorseHudMessage.Pack(0.6), Water = HorseHudMessage.Pack(0.3), Rest = HorseHudMessage.Pack(0.9), HomePlace = roostId, PlaceText = "Dragon Roost in Peak" },
            Places =
            [
                new PlaceCard { Id = stallId, Kind = StablePieceKind.Stall, BaseName = "Home", Sheltered = true, MountId = IdOf(1), MountName = "Comet", MountCoat = "grey" },
                new PlaceCard { Id = bedId, Kind = StablePieceKind.StrawBed, BaseName = "Outpost", Sheltered = false },
                new PlaceCard { Id = roostId, Kind = StablePieceKind.Roost, BaseName = "Peak", Sheltered = true, MountId = IdOf(90), IsDragon = true, MountName = "Ember", MountCoat = "b" },
            ],
        };

        foreach (var (w, h, grow) in new[] { (0f, 0f, 1f), (0f, 0f, 1.4f), (1280f, 720f, 1f), (1024f, 720f, 1f) })
        {
            var says = new StableSays(Keys: Texts.Get(language, "window/ride-help", "Shift", "Space", "Ctrl", "S + Ctrl", "C"), OnPlaces: onPlaces, PickedPlace: stallId);
            var (pen, at, _) = Draw(view, language, says: says, width: w > 0 ? w : null, height: h > 0 ? h : null, grow: grow);
            var window = new Box(0, 0, at.Width, at.Height);
            foreach (var one in pen.All.Where(d => d.Kind != "token"))
            {
                Assert.True(one.At.X >= -0.5f && one.At.Right <= window.Right + 0.5f, $"{language} onPlaces={onPlaces} {w}x{h} g={grow}: {one} outside X");
                if (!one.Scrolls) Assert.True(one.At.Y >= -0.5f && one.At.Bottom <= window.Bottom + 0.5f, $"{language} onPlaces={onPlaces} {w}x{h} g={grow}: {one} outside Y");
                else Assert.True(one.At.Bottom <= pen.Part.Y + pen.Contents + 0.5f, $"{language} onPlaces={onPlaces} {w}x{h} g={grow}: {one} under scroll");
            }
            var solid = pen.All.Where(d => d.Kind is "words" or "button" or "lines" or "hints" or "armor" or "picture").ToList();
            for (var i = 0; i < solid.Count; i++)
                for (var j = i + 1; j < solid.Count; j++)
                {
                    if (solid[i].Scrolls != solid[j].Scrolls) continue;
                    Box a = solid[i].At, b = solid[j].At;
                    Assert.False(a.X < b.Right - 0.5f && b.X < a.Right - 0.5f && a.Y < b.Bottom - 0.5f && b.Y < a.Bottom - 0.5f,
                        $"{language} onPlaces={onPlaces} {w}x{h} g={grow}: {solid[i]} overlaps {solid[j]}");
                }
        }
    }

    [Fact]
    public void ANewWindowReadsTheBetaSixStableWithOrWithoutTransportPadding()
    {
        var w = new NetWriter();
        w.Bool(true).Bool(false).Bool(true).Bool(true).Bool(true).Int32(8).Single(0).String("").Bool(true).Byte(2);
        foreach (var i in new[] { 1, 2 })
            w.Guid(IdOf(i)).Bool(i == 1).Byte((byte)HorseWhereabouts.Home).Byte(0).String("Name" + i).String("bay").String("").Bool(false)
                .Int32(10).Int32(12).Single(-1).Single(0).Bool(false).Byte(0).UInt64(0).Bool(false);
        w.Byte(0).Byte(1).Single(1).Bool(true)
            .Guid(IdOf(3)).String("b").Bool(false).String("Ember").Byte((byte)HorseWhereabouts.Home).Bool(false).Single(-1).String("").String("").Bool(false).Byte(0);
        foreach (var padding in new[] { 0, 1, 2, 3 })
        {
            var r = new NetReader([.. w.ToArray(), .. new byte[padding]]);
            var view = HorseView.Decode(ref r);
            Assert.False(view.CareEnabled || view.ShowPlaceLine);
            Assert.Equal("Name2", view.Horses[1].Name);
            Assert.Equal("Ember", view.Dragon!.Name);
            Assert.Equal(HorseHudMessage.Full, view.Horses[0].Food);
            Assert.True(WindowModel.Of(true, view, 0).CanCall);
            var newer = new NetWriter();
            (view with { CareEnabled = true, Places = [new PlaceCard { Id = IdOf(6) }] }).Encode(newer);
            Assert.Equal(w.ToArray(), newer.ToArray()[..w.Length]);
        }
    }

    [Fact]
    public void ANewHudReadsBothBetaSixRidingMessages()
    {
        var w = new NetWriter();
        w.Byte((byte)HorseHudMode.Riding).Byte(0).String("A").String("bay").Byte(125).Bool(true).Byte(100).Bool(false).Byte(70).Bool(false);
        var horse = new NetReader(w.ToArray());
        Assert.Equal(0, HorseHudMessage.Decode(ref horse).NeedFlags);
        var dragon = new NetReader(new byte[9]);
        Assert.Equal(0, OwnDragonView.Decode(ref dragon).NeedFlags);
    }

    [Fact]
    public void LosingThePickedBedCannotRedirectAClickToTheFirstBed()
    {
        var view = new HorseView
        {
            ShowPlaceLine = true,
            Horses = [Horse(1, "Comet")],
            Places = [new PlaceCard { Id = IdOf(100), Kind = StablePieceKind.Stall, MountId = IdOf(1) }],
        };
        var says = new StableSays(OnPlaces: true, PickedPlace: IdOf(101));
        var now = Draw(view, says: says, presses: "###stable-clear-place");
        Assert.Equal(StableClick.None, now.Clicked.What);
        Assert.Equal(StableClick.PickPlace, Draw(view, says: says, presses: $"##place-{IdOf(100):N}").Clicked.What);
    }

    [Fact]
    public void ALongBaseNameDoesNotBreakTheWholeWindow()
    {
        var name = new string('山', 42);
        var label = "Dragon Roost in " + name;
        var view = new HorseView
        {
            ShowPlaceLine = true,
            Horses = [Horse(1, "Comet", placeText: label)],
            Dragon = new DragonCard { Id = IdOf(3), PlaceText = label },
            Places = [new PlaceCard { Id = IdOf(2), Kind = StablePieceKind.Roost, BaseName = name }],
        };
        var w = new NetWriter();
        view.Encode(w);
        var r = new NetReader(w.ToArray());
        var got = HorseView.Decode(ref r);
        Assert.Equal(label, got.Horses[0].PlaceText);
        Assert.Equal(label, got.Dragon!.PlaceText);
        Assert.Equal(name, got.Places.Single().BaseName);
    }

    [Fact]
    public void APlacePastTheFirstSixtyFourCanBeOpenedFromItsBed()
    {
        var view = new HorseView
        {
            ShowPlaceLine = true, OpenPlaceId = IdOf(100),
            Places = [.. Enumerable.Range(1, 100).Select(i => new PlaceCard { Id = IdOf(i), Kind = StablePieceKind.Stall })],
        };
        var w = new NetWriter();
        view.Encode(w);
        var r = new NetReader(w.ToArray());
        var got = HorseView.Decode(ref r);
        Assert.Equal(view.Places.Count, got.Places.Count);
        Assert.Contains(got.Places, p => p.Id == view.OpenPlaceId);
    }

    [Fact]
    public void ARefreshDoesNotShuffleTheBedsAfterOpeningOne()
    {
        var view = new HorseView
        {
            ShowPlaceLine = true, OpenPlaceId = IdOf(3),
            Places = [.. Enumerable.Range(1, 3).Select(i => new PlaceCard { Id = IdOf(i), Kind = StablePieceKind.Stall })],
        };
        var w = new NetWriter();
        view.Encode(w);
        var r = new NetReader(w.ToArray());
        Assert.Equal(view.Places.Select(p => p.Id), HorseView.Decode(ref r).Places.Select(p => p.Id));

        var bytes = new NetWriter();
        view.Places[0].Encode(bytes);
        var smaller = view with { MessageLimit = w.Length - bytes.Length };
        var clipped = new NetWriter();
        smaller.Encode(clipped);
        Assert.True(clipped.Length <= smaller.MessageLimit);
        var again = new NetReader(clipped.ToArray());
        Assert.Equal([IdOf(1), IdOf(3)], HorseView.Decode(ref again).Places.Select(p => p.Id));
    }

    [Fact]
    public void WanderSwitchShowsOnCardAndPlacesPageWhenAllowedAndHidesWhenServerDisablesIt()
    {
        var stallId = IdOf(50);
        var roostId = IdOf(51);
        var comet = Horse(1, "Comet", "grey", 1, 1, 1, stallId, "Stall in Home") with { Chosen = true, Wanders = false };
        var homeless = Horse(2, "Biscuit", "cream", 1, 1, 1);
        var ember = new DragonCard { Id = IdOf(90), Color = "b", Name = "Ember", Where = HorseWhereabouts.Home, HomePlace = roostId, PlaceText = "Dragon Roost in Peak", Wanders = true };
        var view = new HorseView
        {
            Stalls = 4,
            CareEnabled = true,
            ShowPlaceLine = true,
            CanWander = true,
            Horses = [comet, homeless],
            Dragon = ember,
            Places =
            [
                new PlaceCard { Id = stallId, Kind = StablePieceKind.Stall, BaseName = "Home", Sheltered = true, MountId = comet.Id, MountName = "Comet", MountCoat = "grey", Wanders = false },
                new PlaceCard { Id = roostId, Kind = StablePieceKind.Roost, BaseName = "Peak", Sheltered = true, MountId = ember.Id, IsDragon = true, MountName = "Ember", MountCoat = "b", Wanders = true },
            ],
        };

        // On mount card: clicking Out and about emits SetWander with mountId:0:1; homeless mount has no switch.
        var (cardPen, _, cardClick) = Draw(view, presses: $"##wander-roam-{comet.Id:N}");
        Assert.Contains(cardPen.All, d => d.Id == $"##wander-stay-{comet.Id:N}");
        Assert.Contains(cardPen.All, d => d.Id == $"##wander-roam-{ember.Id:N}");
        Assert.DoesNotContain(cardPen.All, d => d.Id == $"##wander-roam-{homeless.Id:N}");
        Assert.Equal(new StableClicked(StableClick.SetWander, comet.Id, $"{comet.Id:N}:0:1"), cardClick);
        var req = WindowModel.Of(true, view, 0).AsksFor(cardClick)!;
        Assert.Equal(new HorseRequest(KitAsk.SetWander, $"{comet.Id:N}:0:1", comet.Id), req);
        Assert.True(KitServer.TryParseWanderTarget(req.Text, out var pid, out var pDragon, out var pWanders));
        Assert.Equal((comet.Id, false, true), (pid, pDragon, pWanders));

        // On Places page: both the place card switch and the labeled detail switch work.
        var onPlaces = new StableSays(OnPlaces: true, PickedPlace: roostId);
        var (placePen, _, placeClick) = Draw(view, says: onPlaces, presses: $"##picked-wander-stay-{ember.Id:N}");
        Assert.Contains(placePen.All, d => d.Id == $"##place-wander-roam-{comet.Id:N}");
        Assert.Contains(placePen.All, d => d.Kind == "words" && d.Words == "Stays in its place");
        Assert.Contains(placePen.All, d => d.Kind == "words" && d.Words == "Out and about");
        Assert.Equal(new StableClicked(StableClick.SetWander, ember.Id, $"{ember.Id:N}:1:0"), placeClick);

        // When server disables wandering (CanWander = false): switch disappears everywhere.
        var off = view with { CanWander = false };
        Assert.DoesNotContain(Draw(off).Pen.All, d => d.Id.Contains("wander", StringComparison.Ordinal));
        Assert.DoesNotContain(Draw(off, says: onPlaces).Pen.All, d => d.Id.Contains("wander", StringComparison.Ordinal));
    }

    [Fact]
    public void DisabledCareNeedsStopShowingAsProblemsOnHorseAndDragonCardsWhileKeepingStoredLevels()
    {
        var player = new EntityId(1);
        var state = new HorseState
        {
            Id = IdOf(1),
            Chosen = true,
            Where = HorseWhereabouts.Home,
            Name = "Comet",
            Livery = "grey",
            Health = 440,
            HealthMax = 440,
            Gifts = HorseGifts.Average,
            Care = new CareSnapshot(Food: 0.05, Water: 0.75, Rest: 0.90),
        };
        var dragon = new DragonCard
        {
            Id = IdOf(90),
            Color = "b",
            Name = "Ember",
            Where = HorseWhereabouts.Home,
            Food = HorseHudMessage.Pack(0.05),
            Water = HorseHudMessage.Pack(0.40),
            Rest = HorseHudMessage.Pack(0.90),
        };

        HorseView RoundTrip(HorseRules rules)
        {
            var built = HorseView.Of([state], player, rules, []) with { Dragon = dragon };
            var w = new NetWriter();
            built.Encode(w);
            var r = new NetReader(w.ToArray());
            return HorseView.Decode(ref r);
        }

        string foodIcon = StablePainter.IconOf(CareNeedKind.Food, small: true),
            waterIcon = StablePainter.IconOf(CareNeedKind.Water, small: true),
            restIcon = StablePainter.IconOf(CareNeedKind.Rest, small: true);
        const uint UrgentTint = 0xf07264_ff, UrgentBar = 0xb53c32_ff, WarnTint = 0xf5b858_ff;

        // Turn off food after a hungry journey while water and rest stay on.
        var rules = new HorseRules { MountsNeedCare = true, MountsNeedFood = false, MountsNeedWater = true, MountsNeedRest = true };
        var noFood = RoundTrip(rules);
        var (penNoFood, atNoFood, _) = Draw(noFood);

        Assert.DoesNotContain(penNoFood.All, d => d.Kind == "picture" && d.Words == foodIcon);
        Assert.DoesNotContain(penNoFood.All, d => d.Color is UrgentTint or UrgentBar);
        Assert.Equal(2, penNoFood.All.Count(d => d.Kind == "picture" && d.Words == waterIcon));
        Assert.Equal(2, penNoFood.All.Count(d => d.Kind == "picture" && d.Words == restIcon));
        // Active water still warns on Ember (0.40 < 0.50).
        Assert.Contains(penNoFood.All, d => d.Kind == "picture" && d.Words == waterIcon && d.Color == WarnTint);
        // Stored food levels survive on both cards so turning food back on restores them.
        Assert.Equal(HorseHudMessage.Pack(0.05), noFood.Horses[0].Food);
        Assert.Equal(HorseHudMessage.Pack(0.05), noFood.Dragon!.Food);

        // Bounds and non-overlap with two active needs.
        AssertCareRowClean(penNoFood, atNoFood);

        // Single active need (rest only): food and water disappear, rest spans cleanly.
        var restOnly = RoundTrip(new HorseRules { MountsNeedCare = true, MountsNeedFood = false, MountsNeedWater = false, MountsNeedRest = true });
        var (penRestOnly, atRestOnly, _) = Draw(restOnly);
        Assert.DoesNotContain(penRestOnly.All, d => d.Kind == "picture" && (d.Words == foodIcon || d.Words == waterIcon));
        Assert.Equal(2, penRestOnly.All.Count(d => d.Kind == "picture" && d.Words == restIcon));
        AssertCareRowClean(penRestOnly, atRestOnly);

        // All three individual needs off while master switch stays on: no care bars and no empty care row.
        var allOff = RoundTrip(new HorseRules { MountsNeedCare = true, MountsNeedFood = false, MountsNeedWater = false, MountsNeedRest = false, MountsLiveAtTheirPlace = false });
        Assert.False(allOff.CareEnabled);
        Assert.False(allOff.ShowPlaceLine);
        var (penAllOff, atAllOff, _) = Draw(allOff);
        Assert.DoesNotContain(penAllOff.All, d => d.Kind == "picture" && (d.Words == foodIcon || d.Words == waterIcon || d.Words == restIcon));
        Assert.False(atAllOff.Care);

        // Even a directly constructed view with CareEnabled = true and all three switches false draws no care row.
        var manualOff = allOff with { CareEnabled = true, CareFood = false, CareWater = false, CareRest = false };
        Assert.False(manualOff.AnyCareActive);
        var (penManualOff, atManualOff, _) = Draw(manualOff);
        Assert.DoesNotContain(penManualOff.All, d => d.Kind == "picture" && (d.Words == foodIcon || d.Words == waterIcon || d.Words == restIcon));
        Assert.False(atManualOff.Care);

        // Re-enabling food brings the stored urgent level back on both horse and dragon cards.
        rules.MountsNeedFood = true;
        var backOn = RoundTrip(rules);
        var (penBackOn, _, _) = Draw(backOn);
        Assert.Equal(2, penBackOn.All.Count(d => d.Kind == "picture" && d.Words == foodIcon && d.Color == UrgentTint));

        // Previous v25 wire messages (before the per-need mask byte) still decode with all three needs active.
        var v25 = new NetWriter();
        v25.Bool(true).Bool(false).Bool(true).Bool(true).Bool(true).Int32(4).Single(0).String("").Bool(true).Byte(1);
        Horse(1, "Comet", "grey", 0.2, 0.5, 0.8).Encode(v25);
        v25.Byte(0).Byte(1).Single(1).Bool(false);
        v25.Byte(25);
        Horse(1, "Comet", "grey", 0.2, 0.5, 0.8).EncodeCare(v25);
        v25.Bool(true).Byte(50).Byte(20).Bool(true).Bool(true).Guid(Guid.Empty).UInt16(0);
        var v25Reader = new NetReader(v25.ToArray());
        var v25View = HorseView.Decode(ref v25Reader);
        Assert.True(v25View.CareEnabled && v25View.CareFood && v25View.CareWater && v25View.CareRest && v25View.CanWander);

        static void AssertCareRowClean(Pen pen, StableLayout at)
        {
            var window = new Box(0, 0, at.Width, at.Height);
            foreach (var one in pen.All.Where(d => d.Kind != "token"))
            {
                Assert.True(one.At.X >= -0.5f && one.At.Right <= window.Right + 0.5f, $"{one} outside X");
                if (!one.Scrolls) Assert.True(one.At.Y >= -0.5f && one.At.Bottom <= window.Bottom + 0.5f, $"{one} outside Y");
                else Assert.True(one.At.Bottom <= pen.Part.Y + pen.Contents + 0.5f, $"{one} under scroll");
            }
            var solid = pen.All.Where(d => d.Kind is "words" or "button" or "lines" or "hints" or "armor" or "picture").ToList();
            for (var i = 0; i < solid.Count; i++)
                for (var j = i + 1; j < solid.Count; j++)
                {
                    if (solid[i].Scrolls != solid[j].Scrolls) continue;
                    Box a = solid[i].At, b = solid[j].At;
                    Assert.False(a.X < b.Right - 0.5f && b.X < a.Right - 0.5f && a.Y < b.Bottom - 0.5f && b.Y < a.Bottom - 0.5f, $"{solid[i]} overlaps {solid[j]}");
                }
        }
    }
}
