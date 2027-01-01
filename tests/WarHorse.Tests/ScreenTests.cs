// SPDX-License-Identifier: MIT
using System.Collections;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a player's own game does with horses and riders in moments that one player alone hardly sees: something comes into sight, the connection ends, a friend joins.
/// By the very code that runs there, on Kiln's offline server: it has no player's world, so the programs are wrapped in the server's.</summary>
public sealed class ScreenTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static object? Field(object of, string name) => of.GetType().GetField(name, Any)!.GetValue(of);
    private static EntityViewHandler Handler(object of, string name) => of.GetType().GetMethod(name, Any)!.CreateDelegate<EntityViewHandler>(of);

    private static ProgramWrap Wrap(KilnHarness kiln, ModHandle mod, string program, string component, EntityViewHandler? before = null, EntityViewHandler? after = null, Action<FakeProgramSlice>? game = null)
    {
        kiln.Programs.Add(program, new() { Write = [component] }, game);
        return kiln.As(mod, () =>
        {
            var wrap = Systems.Wrap(program).Wrap!;
            if (before is not null) wrap.BeforeEach(before);
            if (after is not null) wrap.AfterEach(after);
            return wrap;
        });
    }

    private static EntityId Put<T>(KilnHarness kiln, string component, T value) where T : unmanaged
    {
        var it = kiln.Entities.Create(new WorldPosition(7, 40, -3));
        kiln.Entities.SetBytes(it, component, MemoryMarshal.AsBytes([value]));
        return it;
    }

    // ----------------------------------------------------------------------------------------------- comes into sight

    [Fact]
    public void AHorseThatWasNeverDrawnIsNowhereYet() => Assert.Null(new HorseSprings.Body().Undone());

    /// <summary>In the first frame of a horse the game places its rider after the mod has seen the horse and before it has drawn it once.</summary>
    [Fact]
    public void WhoGetsOnAHorseThatJustCameIntoSightIsDrawnWhereTheServerHasThem()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var springs = kiln.As(mod, () => new HorseSprings(mod.Context.Log));
        var glides = kiln.As(mod, () => new RiderGlides(mod.Context.Log, springs));

        var mark = new byte[8];
        MemoryMarshal.Write(mark, Mounts.Default.Footing.Solver);
        var horse = kiln.Entities.Create(new WorldPosition(7, 40, -3));
        kiln.Entities.SetBytes(horse, HorseSprings.Mark, mark).SetBytes(horse, RiderLeans.Input, new byte[Unsafe.SizeOf<GraphState>()]);
        var way = ClimbWay.Plan(Mounts.Default, MountSide.Left, new(-1.6f, 0.03f, 0.35f), ClimbWay.Turn(-90), -0.02f)!;
        Assert.Equal(1, way.OnFoot(0));
        var sent = new RiderPlace { Horse = horse.Value, At = way.At(0).Position, Turn = way.At(0).Orientation };
        var rider = Put(kiln, RiderGlides.Component, sent);
        RiderPlace Place() => MemoryMarshal.Read<RiderPlace>(kiln.Entities.GetBytes(rider, RiderGlides.Component)!);

        kiln.Programs.Add(HorseSprings.Graphs, new() { Read = [HorseSprings.Mark], Write = [RiderLeans.Input] });
        kiln.As(mod, () => Systems.Wrap(HorseSprings.Graphs).Wrap!.BeforeEach(Handler(springs, "See")));
        List<RiderPlace> drawn = [];
        var watches = true;
        var wrap = Wrap(kiln, mod, RiderGlides.Program, RiderGlides.Component, Handler(glides, "Before"), Handler(glides, "After"), _ => { if (watches) drawn.Add(Place()); });
        typeof(RiderGlides).GetField("_wrap", Any)!.SetValue(glides, wrap);
        glides.OnWay(new RiderWayMessage(rider, way.Note));
        kiln.Step(5);
        watches = false;

        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.True(((ICollection)Field(springs, "_bodies")!).Count == 1 && drawn.Count > 2, "the horse wasn't seen, or nobody was drawn");
        Assert.All(drawn, p => Assert.True(p.Sound, $"the game would draw them at {p.At}, turned {p.Turn}"));
        Assert.Equal(sent, Place());
    }

    [Fact]
    public void NoPlaceGoesToTheGameThatCannotBeTakenBack()
    {
        var way = ClimbWay.Plan(Mounts.Default, MountSide.Left, new(-1.6f, 0.03f, 0.35f), ClimbWay.Turn(-90), -0.02f)!;
        var rider = new RiderGlides.Rider(new Glide(way), WayKind.Up, 0);
        var sent = new RiderPlace { Horse = 7, At = way.At(0).Position, Turn = way.At(0).Orientation };
        foreach (var odd in new AttachmentOffset[] { new(default, new(float.NaN, 0, 0, 1)), new(new(float.NaN, 0, 0), Quaternion.Identity), new(new(0, 1e9f, 0), Quaternion.Identity) })
        {
            var place = sent;
            RiderGlides.Draw(rider, ref place, 0, odd);
            Assert.True(place.Sound, $"{place.At}, {place.Turn}");
            RiderGlides.PutBack(rider, ref place);
            Assert.Equal(sent, place);
        }
    }

    // ------------------------------------------------------------------------------------------- the connection ends

    private static readonly Assembly Net = typeof(NetPeer).Assembly;
    private static NetPeer Peer(uint id)
    {
        var peer = (NetPeer)Activator.CreateInstance(typeof(NetPeer), Any, null, [id], null)!;
        typeof(NetPeer).GetProperty("State")!.SetValue(peer, NetPeerState.Ready);
        return peer;
    }

    private static NetPeer Server => Peer(uint.MaxValue);

    // As Kiln does it when the connection to a server is gone, and when a channel reaches the other side.
    private static void Disconnects()
    {
        var handlers = Net.GetType("Kiln.NetEngine", throwOnError: true)!.GetField("DisconnectedHandlers", Any)!.GetValue(null)!;
        handlers.GetType().GetMethod("Raise")!.Invoke(handlers, [(Action<Action<NetPeer>>)(h => h(Server)), "Network.Disconnected"]);
    }

    private static void Reaches(NetPeer peer, NetChannel channel) =>
        Net.GetType("Kiln.NetChannelReady", throwOnError: true)!.GetMethod("Raise", Any)!.Invoke(null, [peer, new List<NetChannel> { channel }]);

    /// <summary>A player leaves the game out of the saddle, and joins again under the same number, on foot: nothing told them that they got off.</summary>
    [Fact]
    public void WhatWasToldOfARiderGoesWithTheConnection()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var me = new EntityId(1);
        kiln.As(mod, () => SaddleAim.Attach(mod.Context.Log));
        try
        {
            object Of(string name) => typeof(SaddleAim).GetField(name, Any)!.GetValue(null)!;
            var aim = Of("_here");
            var riders = (IDictionary)Field(aim, "_riders")!;
            void Rides() => typeof(SaddleAim).GetMethod("Take", Any)!.Invoke(aim, [Field(aim, "_own"), me, new AimTold(5, 0, 0)]);

            Rides();
            Assert.Single(riders);
            // A pose that begins once more gets through in both worlds, for on a player who hosts the second one hears nothing new.
            SeatRuns[] runs = [.. new[] { "_server", "_own" }.Select(world => (SeatRuns)Field(Field(aim, world)!, "<Runs>k__BackingField")!)];
            Assert.All(runs, one => one.Step(me, 1, 1, 0, false, false));
            Rides();
            Assert.All(runs, one => Assert.Equal(0, one.Since(me)));
            typeof(SaddleAim).GetMethod("Take", Any)!.Invoke(aim, [Field(aim, "_server"), me, new AimTold(5, 0, 0, Again: 1)]);
            Assert.All(runs, one => Assert.Null(one.Since(me)));
            Reaches(Peer(3), (NetChannel)Of("_channel"));           // a friend joins the world this player hosts
            Assert.Single(riders);
            Disconnects();
            Assert.Empty(riders);
            Assert.Equal(0, Field(aim, "_count"));

            Rides();                                                // and if that end went unnoticed, the next server
            Reaches(Server, (NetChannel)Of("_channel"));
            Assert.Empty(riders);
        }
        finally { kiln.As(mod, SaddleAim.Detach); }
        Disconnects();                                              // nobody listens any more
    }

    /// <summary>On a player who hosts, their own horse's panel stays as a friend joins.</summary>
    [Fact]
    public void ThePanelGoesWithTheServerAndNotAsAFriendJoins()
    {
        var (kit, panel) = (new KitClient(null!, null!), new HorseHudPanel());
        typeof(KitClient).GetField("_horse", Any)!.SetValue(kit, panel);
        void Reached(NetPeer peer) => typeof(KitClient).GetMethod("OnServer", Any)!.Invoke(kit, [peer]);
        var said = new HorseHudMessage();
        object? Said() => Field(Field(panel, "_heard")!, "<Said>k__BackingField");
        panel.Receive(said);
        Reached(Peer(3));
        Assert.Same(said, Said());
        Reached(Server);
        Assert.NotSame(said, Said());
    }

    // ------------------------------------------------------------------------------------------------------- the pegasus

    /// <summary>It has no foot solver, and before its first ride no number of ours: its armour, its bells and its lights go by what is drawn all the same, and for all the time it is
    /// drawn. What it wears is known by the model (<see cref="DrawnLooks"/>).</summary>
    [Fact]
    public void APegasusThatNobodyEverRodeIsInSight()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var sight = new HorsesInSight();
        var leans = kiln.As(mod, () => new RiderLeans(mod.Context.Log, sight));
        var graph = new byte[Unsafe.SizeOf<GraphState>()];
        MemoryMarshal.AsRef<GraphState>(graph.AsSpan()).State = HorseClips.IdleId;
        var animal = kiln.Entities.Create(new WorldPosition(7, 40, -3));
        kiln.Entities.SetBytes(animal, RiderLeans.Input, graph);
        Assert.Null(sight.Bearing(animal));
        Wrap(kiln, mod, RiderLeans.Graphs, RiderLeans.Input, before: Handler(leans, "See"));
        kiln.Step(5);
        Assert.False(leans.Has(animal));
        Assert.Contains(animal, sight.All);
        Assert.Equal(HorseBearing.Ground, sight.Bearing(animal));
    }

    [Fact]
    public void WhatAHorseIsSeenDoingComesFromItsGraph()
    {
        var now = 50.0;
        var sight = new HorsesInSight(() => now);
        EntityId horse = new(2048), other = new(2049);
        void Is(HorseBearing what, uint state)
        {
            sight.See(horse, state);
            Assert.Equal(what, sight.Bearing(horse));
        }
        foreach (var legs in Enum.GetValues<Legs>()) Is(legs is Legs.Swim or Legs.Tread ? HorseBearing.Water : HorseBearing.Ground, HorseClips.IdOf(legs));
        foreach (var look in AirLooksTests.Pegasus.All) Is(HorseBearing.Air, AirLooksTests.Pegasus.Of(look).Id);
        Is(HorseBearing.Lies, HorsesInSight.DeadId);

        sight.See(other, HorseClips.IdleId);
        now += HorsesInSight.Forgets / 2;
        sight.See(other, HorseClips.IdleId);
        now += HorsesInSight.Forgets / 2 + 0.01;
        sight.Round();
        Assert.Equal([other], sight.All);
        now += HorsesInSight.Drops;
        sight.Round();
        Assert.Null(sight.Bearing(horse));
    }

    /// <summary>A rider splashes with no step of the horse, and with none of the one with wings either, which has no foot solver to be known by.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]           // somebody carried by a creature that is not ours is the game's business
    public void ARiderOfThePegasusIsKnownToo(bool ours, bool known)
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var springs = kiln.As(mod, () => new HorseSprings(mod.Context.Log));
        var leans = kiln.As(mod, () => new RiderLeans(mod.Context.Log));
        var splash = kiln.As(mod, () => new HorseSplash(mod.Context.Log, springs, leans));

        var graph = new byte[Unsafe.SizeOf<GraphState>()];
        if (ours) MemoryMarshal.AsRef<GraphNumbers>(graph.AsSpan()).Set(HorseTurns.Turn, 0);
        var animal = kiln.Entities.Create(new WorldPosition(7, 40, -3));
        kiln.Entities.SetBytes(animal, RiderLeans.Input, graph);
        var rider = Put(kiln, RiderLeans.Component, new RiderLeans.Place { Horse = animal.Value, At = SaddlePolicy.SaddleOffset.Position, Turn = Quaternion.Identity });
        Wrap(kiln, mod, RiderLeans.Graphs, RiderLeans.Input, before: Handler(leans, "See"));
        Wrap(kiln, mod, RiderLeans.Riders, RiderLeans.Component, before: Handler(splash, "Sit"));
        kiln.Step(5);

        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.Equal(known, ((IDictionary)Field(splash, "_riders")!).Contains(rider));
    }
}
