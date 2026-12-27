// SPDX-License-Identifier: MIT
// The horse on a player's HUD: who sees which horse, the one word for what it does, what is sent and how often, and what the panel shows
// from frame to frame. How it looks is in pictures drawn by Kiln's own drawing code, not here.
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class HorseHudServerTests
{
    private static readonly EntityId Owner = new(1), Friend = new(2), Horse = new(100);

    private sealed class Host : IHorseHudHost
    {
        public List<EntityId> Here = [Owner, Friend];
        public Dictionary<EntityId, HorseState> States = [];
        public Dictionary<EntityId, EntityId> Mounts = [];
        public HorseWind? Wind = new(WarHorse.Mounts.Default.Gaits);
        public string? Clip;
        public bool Fighting, Coming, Outside, Heard = true;
        public List<(EntityId To, HorseHudMessage Said)> Sent = [];

        public bool Tires { get; set; } = true;
        public IEnumerable<EntityId> Players => Here;
        public HorseState StateOf(EntityId player) => States.GetValueOrDefault(player) ?? HorseState.None;
        public EntityId MountOwnerOf(EntityId player) => Mounts.GetValueOrDefault(player);
        public HorseWind? WindOf(EntityId horse) => horse == Horse ? Wind : null;
        public string? ClipOf(EntityId horse) => Clip;
        public bool Fights(EntityId horse) => Fighting;
        public bool Comes(EntityId horse) => Coming;
        public bool WaitsOutside(EntityId horse) => Outside;
        public Dictionary<EntityId, (string Coat, double Share, HorseWind Wind)> Won = [];
        public (string Coat, double Share, HorseWind Wind)? JustWon(EntityId player) => Won.TryGetValue(player, out var won) ? won : null;

        public bool Send(EntityId player, HorseHudMessage message)
        {
            if (Heard) Sent.Add((player, message));
            return Heard;
        }
    }

    private static HorseState Out(double metres = 5) => new()
    {
        Where = HorseWhereabouts.Out, Horse = Horse, Health = 480, HealthMax = 480, Distance = metres, Livery = "grey",
    };

    private static HorseState Ridden(EntityId by, double metres = 0) => Out(metres) with { Where = HorseWhereabouts.Ridden, Rider = by };

    private readonly Host _host = new();
    private HorseHudServer Server => new(_host);
    private HorseHudMessage Seen(HorseState state, EntityId? by = null, bool shown = false)
    {
        _host.States[Owner] = state;
        return Server.Of(by ?? Owner, shown);
    }

    private static void Run(HorseHudServer server, double seconds)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += 0.04) server.Tick(0.04);
    }

    private static void Tire(HorseWind wind, double seconds) => wind.Step(seconds, WindEffort.Strains, new WindRules(true, 25, 12));

    [Fact]
    public void WhoRidesSeesTheRidingPanelAndNobodyElseDoes()
    {
        _host.Mounts[Owner] = Owner;
        var own = Seen(Ridden(Owner));
        Assert.Equal((HorseHudMode.Riding, "grey"), (own.Mode, own.Livery));

        _host.Mounts[Owner] = EntityId.None;
        _host.Mounts[Friend] = Owner;
        _host.States[Owner] = Ridden(Friend, 12) with { Name = "Comet" };
        var friend = Server.Of(Friend);
        Assert.Equal((HorseHudMode.Riding, "Comet"), (friend.Mode, friend.Name));
        var owner = Server.Of(Owner);
        Assert.Equal((HorseHudMode.Near, HorseDoing.WithFriend), (owner.Mode, owner.Doing));
    }

    /// <summary>Won in the air and not down yet: it is under them and in their stable, but no body of theirs. They see how it is and how much breath it has, as with every one they ride, and nobody else does.</summary>
    [Fact]
    public void OneJustWonUpThereIsAlreadyOnTheirPanel()
    {
        var wind = new HorseWind(WarHorse.Mounts.Default.Gaits);
        Tire(wind, 2);
        _host.Won[Owner] = ("pearl", 0.5, wind);
        _host.States[Owner] = Out(20) with { Livery = "black" };
        var (own, other) = (Server.Of(Owner), Server.Of(Friend));
        Assert.Equal((HorseHudMode.Riding, "pearl", HorseHudMessage.Pack(0.5), HorseHudMessage.Pack(wind.Share), true), (own.Mode, own.Livery, own.Health, own.Wind, own.Tires));
        Assert.True(own.Wind < HorseHudMessage.Pack(1));
        Assert.Equal(HorseHudMode.None, other.Mode);
        _host.Won.Clear();
        Assert.Equal((HorseHudMode.Near, "black"), (Server.Of(Owner).Mode, Server.Of(Owner).Livery));
    }

    /// <summary>A friend in the saddle of a horse they don't own, who has one of their own at their side: the one they sit on.</summary>
    [Fact]
    public void TheHorseUnderAPlayerComesBeforeTheirOwn()
    {
        _host.States[Friend] = Out() with { Livery = "black" };
        _host.States[Owner] = Ridden(Friend, 30);
        _host.Mounts[Friend] = Owner;
        Assert.Equal((HorseHudMode.Riding, "grey"), (Server.Of(Friend).Mode, Server.Of(Friend).Livery));
    }

    /// <summary>It falls or is sent home under them. The word and the way to it are for its owner; they have a horse of their own or none.</summary>
    [Fact]
    public void AFriendsHorseThatFellIsNotTheirs()
    {
        _host.Mounts[Friend] = Owner;
        foreach (var where in new[] { HorseWhereabouts.Downed, HorseWhereabouts.Changing })
        {
            _host.States[Owner] = Out(3) with { Where = where };
            _host.States.Remove(Friend);
            Assert.Equal(HorseHudMode.None, Server.Of(Friend).Mode);
            _host.States[Friend] = Out() with { Livery = "black" };
            Assert.Equal((HorseHudMode.Near, "black"), (Server.Of(Friend).Mode, Server.Of(Friend).Livery));
        }
    }

    [Fact]
    public void AHorseShowsWhileItIsNearAndNotAtHome()
    {
        Assert.Equal(HorseHudMode.Near, Seen(Out(HorseHudServer.NearMetres - 1)).Mode);
        Assert.Equal(HorseHudMode.None, Seen(Out(HorseHudServer.NearMetres + 1)).Mode);
        Assert.Equal(HorseHudMode.Near, Seen(Out(HorseHudServer.NearMetres + 1), shown: true).Mode);
        Assert.Equal(HorseHudMode.None, Seen(Out(HorseHudServer.FarMetres + 1), shown: true).Mode);
        Assert.Equal(HorseHudMode.None, Seen(HorseState.None).Mode);
        Assert.Equal(HorseHudMode.None, Seen(Out() with { Where = HorseWhereabouts.Home, Horse = EntityId.None, Distance = null }).Mode);
        // Fallen, its owner has to find it; resting at home there is nothing to find.
        var down = Out(70) with { Where = HorseWhereabouts.Downed, Horse = EntityId.None, Health = 200 };
        Assert.Equal((HorseHudMode.Near, HorseDoing.Down, (byte)0), (Seen(down).Mode, Seen(down).Doing, Seen(down).Health));
        Assert.Equal(HorseHudMode.None, Seen(down with { Distance = null }).Mode);
    }

    [Fact]
    public void OneWordSaysWhatItDoes()
    {
        Assert.Equal(HorseDoing.Follows, Seen(Out()).Doing);
        Assert.Equal(HorseDoing.Waits, Seen(Out() with { Order = HorseOrder.Stay }).Doing);
        Assert.Equal(HorseDoing.Fights, Seen(Out() with { Order = HorseOrder.Defend }).Doing);
        Assert.Equal(HorseDoing.GoesHome, Seen(Out() with { Where = HorseWhereabouts.Changing, GoesHome = true }).Doing);
        Assert.Equal(HorseDoing.Hurt, Seen(Out() with { Health = 100 }).Doing);

        _host.Outside = true;
        Assert.Equal(HorseDoing.Waits, Seen(Out()).Doing);
        _host.Clip = HorseClips.Graze;
        Assert.Equal(HorseDoing.Grazes, Seen(Out()).Doing);
        _host.Clip = HorseClips.Winded;
        Assert.Equal(HorseDoing.Rests, Seen(Out()).Doing);
        _host.Coming = true;
        Assert.Equal(HorseDoing.Comes, Seen(Out() with { Health = 100 }).Doing);
        _host.Fighting = true;
        Assert.Equal(HorseDoing.Fights, Seen(Out() with { Health = 100 }).Doing);
        _host.Clip = HorseClips.Rise;
        Assert.Equal(HorseDoing.GetsUp, Seen(Out()).Doing);
    }

    [Fact]
    public void TheBreathIsSentAsItIsAndNotAtAllWhereHorsesDontTire()
    {
        _host.Mounts[Owner] = Owner;
        Tire(_host.Wind!, 10);
        var tired = Seen(Ridden(Owner));
        Assert.True(tired is { Tires: true, Spent: false });
        Assert.Equal(0.6, HorseHudMessage.Unpack(tired.Wind), 0.01);
        Tire(_host.Wind!, 20);
        Assert.True(Seen(Ridden(Owner)) is { Wind: 0, Spent: true });
        // Where the mark is: on the ground and, by the server's choice, up in the air.
        Assert.Equal(HorseWind.BackAt, HorseHudMessage.Unpack(Seen(Ridden(Owner)).Back), 0.01);
        _host.Wind!.Fly(0.1, default, new WindRules(true, 25, 12), 0.1);
        Assert.Equal(0.1, HorseHudMessage.Unpack(Seen(Ridden(Owner)).Back), 0.01);
        _host.Tires = false;
        Assert.True(Seen(Ridden(Owner)) is { Tires: false, Spent: false, Wind: HorseHudMessage.Full });
    }

    [Fact]
    public void ABarIsOnlyFullOrEmptyWhenTheHorseIs()
    {
        Assert.Equal(0, HorseHudMessage.Pack(0));
        Assert.Equal(1, HorseHudMessage.Pack(0.0001));
        Assert.Equal(HorseHudMessage.Full - 1, HorseHudMessage.Pack(0.9999));
        Assert.Equal(HorseHudMessage.Full, HorseHudMessage.Pack(1.2));
        Assert.Equal(0, HorseHudMessage.Pack(double.NaN));
    }

    [Fact]
    public void NothingIsSentWhileNothingChangesButASignOfLife()
    {
        _host.States[Owner] = Out();
        var server = Server;
        Run(server, 10);
        Assert.All(_host.Sent, s => Assert.Equal(Owner, s.To));
        Assert.InRange(_host.Sent.Count, 4, 7);

        _host.Sent.Clear();
        _host.States[Owner] = Out() with { Health = 300 };
        Run(server, 0.4);
        Assert.Single(_host.Sent);

        _host.Sent.Clear();
        _host.States[Owner] = HorseState.None;
        Run(server, 5);
        Assert.Equal(HorseHudMode.None, Assert.Single(_host.Sent).Said.Mode);
        Assert.Equal(0, server.Showing);
    }

    [Fact]
    public void AMomentThatMattersIsSeenAtOnce()
    {
        (_host.States[Owner], _host.Mounts[Owner]) = (Ridden(Owner), Owner);
        var server = Server;
        server.Look(Owner);
        server.Look(EntityId.None);
        Assert.Equal(HorseHudMode.Riding, Assert.Single(_host.Sent).Said.Mode);
    }

    [Fact]
    public void WhoLeavesOrHasNoWarHorseIsForgotten()
    {
        _host.States[Owner] = Out();
        var server = Server;
        Run(server, 2);
        Assert.Equal(1, server.Showing);
        _host.Here.Remove(Owner);
        Run(server, 2);
        Assert.Equal(0, server.Showing);

        _host.Here.Add(Owner);
        _host.Heard = false;
        Run(server, 2);
        Assert.Equal(0, server.Showing);
        _host.Heard = true;
        Run(server, 2);
        Assert.Equal(1, server.Showing);
        server.Reset();
        Assert.Equal(0, server.Showing);
    }
}

public sealed class HorseHudModelTests
{
    private static HorseHudMessage Ride(double health = 1, double wind = 1, bool spent = false, bool tires = true) => new()
    {
        Mode = HorseHudMode.Riding, Health = HorseHudMessage.Pack(health), Wind = HorseHudMessage.Pack(wind), Spent = spent, Tires = tires,
    };

    private static HorseHudMessage Near(HorseDoing doing = HorseDoing.Follows, double health = 1, double wind = 1, bool spent = false) =>
        Ride(health, wind, spent) with { Mode = HorseHudMode.Near, Doing = doing };

    private static HorseHudModel Play(HorseHudModel model, HorseHudMessage said, double seconds, Action? each = null)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += 0.01)
        {
            model.Step(said, 0.01);
            each?.Invoke();
        }
        return model;
    }

    private static HorseHudModel After(HorseHudMessage said, double seconds = 1) => Play(new(), said, seconds);

    [Fact]
    public void InTheSaddleItIsLargeWithBothBarsAndNoWordUntilItIsOutOfBreath()
    {
        var m = After(Ride(0.8, 0.5));
        Assert.Equal((1.0, 1.0, 1.0, 0.0), (m.Alpha, m.Size, m.WindRow, m.Dull));
        Assert.Null(m.Word);
        Assert.Equal(0.8, m.Health.Fill, 0.01);
        Assert.Equal(0.5, m.Wind.Fill, 0.01);

        Play(m, Ride(0.8, 0, spent: true), 1);
        Assert.Equal(("hud/spent", true, 1.0, 1.0), (m.Word, m.Warns, m.WordAlpha, m.Dull));
        Play(m, Ride(0.8, 0.31), 1);
        Assert.Equal((null, 0.0), (m.Word, m.Dull));
    }

    [Fact]
    public void NearbyItIsSmallAndShowsItsBreathOnlyWhileSomeIsMissing()
    {
        var m = After(Near());
        Assert.Equal((0.0, 0.0, "hud/follows", false), (m.Size, m.WindRow, m.Word, m.Warns));
        Play(m, Near(HorseDoing.Rests, wind: 0.4), 1);
        Assert.Equal((1.0, "hud/rests"), (m.WindRow, m.Word));
        Play(m, Near(HorseDoing.Rests, wind: 0.1, spent: true), 1);
        Assert.Equal(("hud/spent", true), (m.Word, m.Warns));
        Play(m, Near(), 1);
        Assert.Equal((0.0, "hud/follows"), (m.WindRow, m.Word));
    }

    [Fact]
    public void WhereHorsesDontTireThereIsNoBarForTheBreath()
    {
        Assert.Equal(0, After(Ride(tires: false)).WindRow);
        Assert.Equal(0, After(Near() with { Tires = false, Wind = 10 }).WindRow);
    }

    [Fact]
    public void EveryThingItCanDoHasAWordOfItsOwn()
    {
        var words = Enum.GetValues<HorseDoing>().Select(d => HorseHudModel.WordOf(Near(d)).Key).ToList();
        Assert.Equal(words.Count, words.Distinct().Count());
        foreach (var language in new[] { "en", "fr", "de" })
            Assert.All(words, w => Assert.InRange(Texts.Get(language, w!).Length, 2, 20));
    }

    /// <summary>Fading, growing, a word that changes, a bar that moves: nothing jumps in a single frame.</summary>
    [Fact]
    public void NothingPops()
    {
        var m = new HorseHudModel();
        double alpha = 0, size = 0, row = 0;
        var first = true;
        void Smooth()
        {
            Assert.InRange(Math.Abs(m.Alpha - alpha), 0, 0.12);
            if (!first)
            {
                Assert.InRange(Math.Abs(m.Size - size), 0, 0.12);
                Assert.InRange(Math.Abs(m.WindRow - row), 0, 0.12);
            }
            (alpha, size, row, first) = (m.Alpha, m.Size, m.WindRow, false);
        }

        Play(m, Near(), 0.5, Smooth);
        Play(m, Ride(wind: 0.9), 0.5, Smooth);
        Play(m, Near(HorseDoing.Grazes, wind: 0.9), 0.5, Smooth);
        Play(m, HorseHudMessage.Nothing, 0.2, Smooth);
        Assert.True(m.Showing);
        Assert.Equal("hud/grazes", m.Word);  // it fades as it was
        Play(m, Near(), 0.3, Smooth);
        Play(m, HorseHudMessage.Nothing, 1, Smooth);
        Assert.False(m.Showing);
    }

    [Fact]
    public void APanelThatComesUpShowsThingsAsTheyAre()
    {
        var m = After(Ride(1, 1));
        Play(m, HorseHudMessage.Nothing, 1);
        m.Step(Near(HorseDoing.Hurt, 0.2), 0.01);
        Assert.Equal((0.2, 0.2, 0.0, "hud/hurt"), (Math.Round(m.Health.Fill, 2), Math.Round(m.Health.Lost, 2), m.Size, m.Word));
    }

    /// <summary>From one's own horse into the saddle of a friend's: the panel grows as always, and nobody seems to have been hit or healed.</summary>
    [Theory]
    [InlineData("black", "Comet")]
    [InlineData("black", "")]
    [InlineData(Liveries.Default, "Comet")]
    public void AnotherHorseInAPanelThatIsUpBringsItsOwnBars(string livery, string name)
    {
        var m = After(Near(HorseDoing.Waits, 0.9));
        var other = Ride(0.3, 0.5) with { Livery = livery, Name = name };
        m.Step(other, 0.01);
        Assert.Equal((0.3, 0.3, 0.3), (Math.Round(m.Health.Fill, 2), Math.Round(m.Health.Lost, 2), Math.Round(m.Health.Coming, 2)));
        Assert.Equal(0.5, m.Wind.Fill, 0.01);
        Assert.InRange(m.Size, 0, 0.05);
        Assert.InRange(m.WindRow, 0, 0.05);
        Assert.Equal("hud/waits", m.Word);
        Play(m, other, 1);
        Assert.Equal((1.0, 1.0, null), (m.Size, m.WindRow, m.Word));
        // Back beside one's own.
        m.Step(Near(HorseDoing.Waits, 0.9), 0.01);
        Assert.Equal((0.9, 0.9), (Math.Round(m.Health.Fill, 2), Math.Round(m.Health.Coming, 2)));
        Assert.InRange(m.Size, 0.95, 1);
    }

    [Fact]
    public void ALostPieceStaysForAMomentAndThenGoes()
    {
        var bar = new HudMeter();
        bar.Aim(0.6);
        for (var t = 0; t < 12; t++) bar.Step(0.01);
        Assert.Equal((0.6, 1.0), (bar.Fill, bar.Lost));
        for (var t = 0; t < 30; t++) bar.Step(0.01);
        Assert.Equal(1.0, bar.Lost);
        bar.Aim(0.4);  // hit again: the piece grows and stays longer
        for (var t = 0; t < 50; t++) bar.Step(0.01);
        Assert.Equal((0.4, 1.0), (bar.Fill, bar.Lost));
        for (var t = 0; t < 300; t++) bar.Step(0.01);
        Assert.Equal((0.4, 0.4, 0.4), (bar.Fill, bar.Lost, bar.Coming));
    }

    [Fact]
    public void AGainLightsUpFirstAndThenFills()
    {
        var bar = new HudMeter();
        bar.Jump(0.3);
        bar.Aim(0.7);
        bar.Step(0.01);
        Assert.Equal((0.3, 0.7), (bar.Fill, bar.Coming));
        // Wounds close on top of it: that must not start the wait again.
        for (var t = 0; t < 100; t++)
        {
            if (t % 20 == 0) bar.Aim(bar.Target + 0.004);
            bar.Step(0.01);
        }
        Assert.Equal(bar.Target, bar.Fill, 0.005);
        Assert.Equal(bar.Fill, bar.Coming, 0.005);
    }

    /// <summary>A gallop: five words a second, and between them the bar runs down evenly, with no lost piece behind it.</summary>
    [Fact]
    public void TheBreathRunsDownWithoutSteps()
    {
        var bar = new HudMeter(flows: true);
        double share = 1, before = 1, most = 0;
        for (var t = 0; t < 1000; t++)
        {
            if (t % 20 == 0) bar.Aim(HorseHudMessage.Unpack(HorseHudMessage.Pack(share -= 0.2 / 25)));
            bar.Step(0.01);
            most = Math.Max(most, before - bar.Fill);
            before = bar.Fill;
            Assert.Equal(bar.Fill, bar.Lost);
        }
        Assert.InRange(most, 0.0002, 0.001);  // the gallop itself takes 0.0004 of it in a hundredth of a second
        Assert.Equal(share, bar.Fill, 0.02);
    }

    /// <summary>With the shortest times a server can set, each word of the server is a large step. Neither a blow nor a potion: it keeps pace.</summary>
    [Theory]
    [InlineData(5, false)]
    [InlineData(3, true)]
    public void TheBreathKeepsPaceAlsoWhereItComesAndGoesFast(double seconds, bool back)
    {
        var m = After(Ride(wind: back ? 0 : 1));
        double share = back ? 0 : 1, before = share, most = 0;
        for (var t = 0; t < seconds * 100; t++)
        {
            if (t % 20 == 0) share = Math.Clamp(share + (back ? 0.2 : -0.2) / seconds, 0, 1);
            m.Step(Ride(wind: share), 0.01);
            Assert.Equal(m.Wind.Fill, m.Wind.Lost);
            Assert.Equal(m.Wind.Fill, m.Wind.Coming);
            Assert.Equal(share, m.Wind.Fill, 0.2 / seconds + 0.02);
            most = Math.Max(most, Math.Abs(m.Wind.Fill - before));
            before = m.Wind.Fill;
        }
        Assert.InRange(most, 0.001, 0.02);
        Play(m, Ride(wind: share), 0.5);
        Assert.Equal(share, m.Wind.Fill, 0.005);
    }

    [Fact]
    public void ItStandsClearOfWhatTheGameShowsInItsCorner()
    {
        var at = new UiRect(34, 706, 340, 62);
        Assert.Equal(0, HorseHudPanel.LiftOver(at, [], 10, 160));
        Assert.Equal(0, HorseHudPanel.LiftOver(at, [new(717, 813, 650, 250), new(20, 20, 341, 188), new(20, 780, 500, 200)], 10, 160));
        Assert.Equal(706 - (740 - 10 - 62), HorseHudPanel.LiftOver(at, [new(20, 740, 500, 300)], 10, 160));
        // One above the other: over both.
        Assert.Equal(706 - (660 - 10 - 62), HorseHudPanel.LiftOver(at, [new(20, 660, 300, 40), new(20, 740, 500, 300)], 10, 160));
        // Something that fills the whole side: it stays in its corner.
        Assert.Equal(0, HorseHudPanel.LiftOver(at, [new(0, 300, 500, 700)], 10, 160));
    }

    [Fact]
    public void ItStepsAsideForTheChatForMenusAndWhenTheGameHidesItsHud()
    {
        static GameScreen On(HudScreen hud, ScreenKind kind) => GameScreen.None with { Hud = hud, Kind = kind };
        Assert.True(HorseHudPanel.StepsAside(On(HudScreen.TextChat, ScreenKind.Chat)));
        Assert.True(HorseHudPanel.StepsAside(On(HudScreen.NoUi, ScreenKind.InGame)));
        Assert.True(HorseHudPanel.StepsAside(On(HudScreen.InGame, ScreenKind.Map)));  // it fades in again when the map closes
        Assert.True(HorseHudPanel.StepsAside(On(HudScreen.InGame, ScreenKind.Inventory)));
        Assert.False(HorseHudPanel.StepsAside(On(HudScreen.InGame, ScreenKind.InGame)));
        Assert.False(HorseHudPanel.StepsAside(GameScreen.None));  // not known: better there than gone
    }

    /// <summary>At every shape of screen, with the player's largest size, it ends before the hotbar's key hint and above Kiln's lines.</summary>
    [Fact]
    public void ItsPlaceIsClearOfTheHotbarAtEveryResolution()
    {
        foreach (var (w, h) in new[] { (1280, 720), (1280, 800), (1920, 1080), (1920, 1200), (2560, 1440), (3440, 1440), (3840, 2160), (2033, 1397) })
        {
            var unit = h / 1080f;
            float right = (HorseHudPanel.FromLeft + HorseHudPainter.Width) * unit, bottom = h - HorseHudPanel.FromBottom * unit;
            float hotbarTop = 813 * unit, petBars = 0.72f * h;
            Assert.True(bottom < petBars && bottom < hotbarTop, $"{w}x{h}");
            Assert.True(right < w * 0.35f, $"{w}x{h}");
        }
    }
}

public sealed class HorseHudColorsTests
{
    [Fact]
    public void TheBarsTakeTheirColoursFromTheGame()
    {
        // Made-up numbers in the game's layout: red is the lowest byte.
        static string Bar(uint fill) =>
            """{"rangeColor":{"value":4278387459,"intensity":1},"fillColor":{"value":FILL,"intensity":1},"fillEndColor":{"value":4294967295},"damageColor":{"value":0}}"""
                .Replace("FILL", fill.ToString());
        using var bundle = JsonDocument.Parse(
            """{"hud":{"playerStatus":{"healthColors":HEALTH,"staminaColors":STAMINA}}}"""
                .Replace("HEALTH", Bar(0xFF302010)).Replace("STAMINA", Bar(0xFF605040)));
        var colors = HorseHudColors.From(bundle.RootElement);
        Assert.Equal(new Color(0x10, 0x20, 0x30), colors.Health.Fill);
        Assert.Equal(new Color(255, 255, 255), colors.Health.End);
        Assert.Equal(HorseHudColors.First.Health.Lost, colors.Health.Lost);  // a field nobody filled in
        Assert.Equal(HorseHudColors.First.Health.Coming, colors.Health.Coming);
        // The breath begins further up the run from what is missing to its end.
        Assert.True(colors.Wind.Fill.R > 90 && colors.Wind.End == new Color(255, 255, 255));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("""{"hud":{"playerStatus":7}}""")]
    [InlineData("""{"hud":{"playerStatus":{"healthColors":{"fillColor":{"value":"red"}}}}}""")]
    public void ADifferentGameKeepsTheirFirstColours(string bundle)
    {
        using var json = JsonDocument.Parse(bundle);
        Assert.Equal(HorseHudColors.First, HorseHudColors.From(json.RootElement));
    }
}
