// SPDX-License-Identifier: MIT
using System.Reflection;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What a player wants to feel of a flight, on its way from their own game to the server.</summary>
public sealed class FlightFeelTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private FlightFeel _mine = FlightFeel.Full;
    private bool _hears = true;
    private readonly List<FlightFeel> _told = [];

    private FeelTeller<FlightFeel> Teller(Action<FlightFeel>? onHear = null) => new(() => _mine, feel =>
    {
        _told.Add(feel);
        if (_hears) onHear?.Invoke(feel);
        return _hears;
    });

    private KitClient Client(Action<FlightFeel>? onHear = null)
    {
        var kit = new KitClient(null!, null!);
        typeof(KitClient).GetField("_feel", Any)!.SetValue(kit, Teller(onHear));
        return kit;
    }

    private static NetPeer Peer(uint id)
    {
        var peer = (NetPeer)Activator.CreateInstance(typeof(NetPeer), Any, null, [id], null)!;
        typeof(NetPeer).GetProperty("State")!.SetValue(peer, NetPeerState.Ready);
        return peer;
    }

    private static NetPeer Server => Peer(uint.MaxValue);

    [Fact]
    public void APlayersRideChoiceFollowsThemToANewServerIndependentlyOfFlight()
    {
        var (one, other) = (new EntityId(920001), new EntityId(920002));
        var wanted = RideFeel.Soft;
        var words = new List<string>();
        var kit = Client();
        typeof(KitClient).GetField("_rideFeel", Any)!.SetValue(kit, new FeelTeller<RideFeel>(() => wanted, feel =>
        {
            words.Add(FlightFeels.Word(feel));
            FlightFeels.Hear(one, words[^1]);
            return true;
        }));
        var ride = new HorseHudMessage { Mode = HorseHudMode.Riding };
        try
        {
            FlightFeels.Hear(one, "Calm");
            kit.OnHorse(ride);
            kit.OnHorse(ride);
            Assert.Equal(RideFeel.Soft, FlightFeels.RideOf(one));
            wanted = RideFeel.Off;
            kit.OnHorse(ride);
            FlightFeels.Hear(one, "Ride.0");
            FlightFeels.Hear(one, "Ride.Full, Soft");
            Assert.Equal((RideFeel.Off, FlightFeel.Calm, RideFeel.Full), (FlightFeels.RideOf(one), FlightFeels.Of(one), FlightFeels.RideOf(other)));
            FlightFeels.Forget(one);
            Assert.Equal(RideFeel.Full, FlightFeels.RideOf(one));
            Reached(kit, Server);
            kit.OnHorse(ride);
            Assert.Equal(["Ride.Soft", "Ride.Off", "Ride.Off"], words);
            Assert.Equal(RideFeel.Off, FlightFeels.RideOf(one));
        }
        finally { FlightFeels.Forget(one); }
    }

    private static void Reached(KitClient kit, NetPeer peer) =>
        typeof(KitClient).GetMethod("OnServer", Any)!.Invoke(kit, [peer]);

    private sealed class CameraHost : ISaddlePresentationHost
    {
        internal double Clock;
        internal List<AirCamera?> Followed { get; } = [];
        internal List<AirKick> Kicks { get; } = [];

        public bool CanAcquireRemoteCamera(EntityId rider) => true;
        public bool CanManageCamera() => true;
        public CameraProfile OutOfRock(CameraProfile view) => view;
        public Task<CameraResult> SetCamera(EntityId rider, CameraOverride view) =>
            Task.FromResult(new CameraResult(true, null, CameraReason.None, new(1, CameraEndpoint.Remote, rider, 1), 1, CameraCommitScope.ClientFrame));
        public Task<CameraResult> UpdateCamera(CameraLease lease, CameraOverride view) =>
            Task.FromResult(new CameraResult(true, null, CameraReason.None, lease, 1, CameraCommitScope.ClientFrame));
        public Task<CameraResult> EndCamera(CameraLease lease) =>
            Task.FromResult(new CameraResult(true, null, CameraReason.None, lease, 1, CameraCommitScope.ClientFrame));
        public FlightFeel FlightFeelOf(EntityId rider) => FlightFeels.Of(rider);
        public CameraProfile Follows(CameraProfile air, AirCamera? view) { Followed.Add(view); return air; }
        public void PushCamera(CameraLease lease, in AirKick kick) => Kicks.Add(kick);
        public double NowSeconds() => Clock;
        public void Info(string message) { }
        public void Warn(string message) { }
        public EntityTransform? BodyTransform(EntityId body) => throw new NotSupportedException();
        public bool IsPoseLive(string name) => throw new NotSupportedException();
        public (IPoseHandle? Lease, string? Reason) RequestPose(EntityId rider, string name, double startsIn) => throw new NotSupportedException();
        public void SetPoseInput(IPoseHandle lease, string input, float value) => throw new NotSupportedException();
        public void ReleasePose(IPoseHandle lease) => throw new NotSupportedException();
        public AimNow AimOf(EntityId rider, EntityId horse, in MountBody body) => throw new NotSupportedException();
        public bool HasRoom(EntityId rider) => throw new NotSupportedException();
        public bool Swings(EntityId rider) => throw new NotSupportedException();
        public double? SitsSince(EntityId rider) => throw new NotSupportedException();
        public void Shows(EntityId rider, in AimShown shown) => throw new NotSupportedException();
    }

    [Fact]
    public void ItIsToldOnceARideAndAgainWhenItIsChanged()
    {
        var teller = Teller();
        teller.Hears(HorseHudMode.None);
        teller.Hears(HorseHudMode.Near);
        Assert.Empty(_told);
        for (var i = 0; i < 5; i++) teller.Hears(HorseHudMode.Riding);
        Assert.Equal([FlightFeel.Full], _told);
        _mine = FlightFeel.Calm;
        for (var i = 0; i < 5; i++) teller.Hears(HorseHudMode.Riding);
        Assert.Equal([FlightFeel.Full, FlightFeel.Calm], _told);
    }

    /// <summary>It may be another server by then, or another body of theirs after they died: neither knows anything.</summary>
    [Fact]
    public void EachRideTellsItAnew()
    {
        _mine = FlightFeel.Off;
        var teller = Teller();
        foreach (var mode in new[] { HorseHudMode.Riding, HorseHudMode.Riding, HorseHudMode.Near, HorseHudMode.Riding, HorseHudMode.None, HorseHudMode.Riding }) teller.Hears(mode);
        Assert.Equal([FlightFeel.Off, FlightFeel.Off, FlightFeel.Off], _told);
    }

    [Fact]
    public void WhatDidNotGoOutIsToldAgain()
    {
        _hears = false;
        var teller = Teller();
        teller.Hears(HorseHudMode.Riding);
        teller.Hears(HorseHudMode.Riding);
        _hears = true;
        teller.Hears(HorseHudMode.Riding);
        teller.Hears(HorseHudMode.Riding);
        Assert.Equal(3, _told.Count);
    }

    [Fact]
    public void TheServerKeepsItForEachPlayerAndTakesNothingElse()
    {
        var (one, other) = (new EntityId(910_001), new EntityId(910_002));
        try
        {
            Assert.Equal(FlightFeel.Full, FlightFeels.Of(one));
            FlightFeels.Hear(one, nameof(FlightFeel.Calm));
            foreach (var nonsense in new[] { "", "7", "-1", "calm down", "Full, Off, 9" }) FlightFeels.Hear(one, nonsense);
            Assert.Equal((FlightFeel.Calm, FlightFeel.Full), (FlightFeels.Of(one), FlightFeels.Of(other)));
            FlightFeels.Forget(one);
            Assert.Equal(FlightFeel.Full, FlightFeels.Of(one));
        }
        finally { FlightFeels.Forget(one); }
    }

    [Fact]
    public void EveryChoiceComesThroughAsItWasSent()
    {
        var player = new EntityId(910_003);
        try
        {
            foreach (var feel in Enum.GetValues<FlightFeel>())
            {
                FlightFeels.Hear(player, feel.ToString());
                Assert.Equal(feel, FlightFeels.Of(player));
            }
        }
        finally { FlightFeels.Forget(player); }
    }

    /// <summary>Flying one's own dragon without first riding a horse tells the server the player's Flight feel, and follows changes on dragonback.</summary>
    [Fact]
    public void OwnDragonRideTellsTheServerAndFollowsChanges()
    {
        var (rider, dragon) = (new EntityId(910_004), new EntityId(910_104));
        try
        {
            _mine = FlightFeel.Off;
            var host = new CameraHost();
            var camera = new DragonRideCamera(host, rider, dragon, CinemaShots.None);
            var kit = Client(feel => FlightFeels.Hear(rider, feel.ToString()));
            List<string> order = [];
            typeof(KitClient).GetField("_own", Any)!.SetValue(kit, new OwnDragonPanel(word => order.Add($"own:{word.Word}"), new KeyLearner()));
            typeof(KitClient).GetField("_feel", Any)!.SetValue(kit, Teller(feel =>
            {
                order.Add($"feel:{feel}");
                FlightFeels.Hear(rider, feel.ToString());
            }));

            // Handshake tells the server before Ready, so the initial camera already sees Off.
            kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Asks });
            Assert.Equal(["feel:Off", "own:Ready"], order);
            Assert.Equal(FlightFeel.Off, FlightFeels.Of(rider));
            camera.Shoot(RideShot.Steers);
            host.Clock += 0.1;
            camera.Tick();
            Assert.Equal([null], host.Followed);
            camera.Push(AirPush.Beats);
            host.Clock += 0.1;
            camera.Tick();
            Assert.Empty(host.Kicks);

            // Entering the flight sends at ride start, then stays quiet while unchanged even with a horse nearby.
            _told.Clear();
            var flies = new OwnDragonView { Phase = OwnDragonShows.Flies };
            for (var i = 0; i < 4; i++) kit.OnOwnDragon(flies);
            kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Near });
            kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Stands });
            Assert.Equal([FlightFeel.Off], _told);

            // Changing the setting on dragonback reaches the server and updates the live camera.
            _mine = FlightFeel.Calm;
            kit.OnOwnDragon(flies);
            kit.OnOwnDragon(flies);
            Assert.Equal([FlightFeel.Off, FlightFeel.Calm], _told);
            Assert.Equal(FlightFeel.Calm, FlightFeels.Of(rider));
            host.Clock += 0.1;
            camera.Tick();
            Assert.Equal([null, OwnCamera.Calm], host.Followed);

            // Dismounting and climbing back onto a waiting dragon (without Asks) tells the server anew.
            _told.Clear();
            kit.OnOwnDragon(OwnDragonView.Nothing);
            kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Stands });
            Assert.Equal([FlightFeel.Calm], _told);
        }
        finally { FlightFeels.Forget(rider); }
    }

    /// <summary>Riding a wild dragon tells the server before Ready, stays quiet while unchanged, follows changes mid-ride, and hands over cleanly.</summary>
    [Fact]
    public void WildDragonRideTellsTheServerAndFollowsChanges()
    {
        var (rider, dragon) = (new EntityId(910_005), new EntityId(910_105));
        try
        {
            _mine = FlightFeel.Calm;
            var host = new CameraHost();
            var camera = new DragonRideCamera(host, rider, dragon, CinemaShots.None);
            var kit = Client();
            List<string> order = [];
            typeof(KitClient).GetField("_dragon", Any)!.SetValue(kit, new DragonRidePanel(word => order.Add($"ride:{word.Word}"), new KeyLearner()));
            typeof(KitClient).GetField("_feel", Any)!.SetValue(kit, Teller(feel =>
            {
                order.Add($"feel:{feel}");
                FlightFeels.Hear(rider, feel.ToString());
            }));

            kit.OnRide(new DragonRideView { Phase = DragonRidePhase.Boards });
            Assert.Equal(["feel:Calm", "ride:Ready"], order);
            Assert.Equal(FlightFeel.Calm, FlightFeels.Of(rider));
            camera.Shoot(RideShot.Opening);
            host.Clock += 0.1;
            camera.Tick();
            Assert.Equal([DragonShots.Calm], host.Followed);

            _told.Clear();
            var rides = new DragonRideView { Phase = DragonRidePhase.Rides };
            kit.OnRide(new DragonRideView { Phase = DragonRidePhase.LiftsOff });
            kit.OnRide(rides);
            kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Near });
            kit.OnRide(rides);
            Assert.Equal([FlightFeel.Calm], _told);

            _mine = FlightFeel.Off;
            kit.OnRide(rides);
            kit.OnRide(rides);
            Assert.Equal([FlightFeel.Calm, FlightFeel.Off], _told);
            host.Clock += 0.1;
            camera.Tick();
            Assert.Equal([DragonShots.Calm, null], host.Followed);

            // Handing over from a wild dragon to one's own dragon keeps the choice and does not spam when Over arrives after Flies.
            _told.Clear();
            kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Flies });
            kit.OnRide(DragonRideView.Nothing);
            kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Flies });
            Assert.Equal([FlightFeel.Off], _told);
        }
        finally { FlightFeels.Forget(rider); }
    }

    /// <summary>Taming an untamed mount also tells the server while riding, while passing one on a horse does not reset the saddle ride.</summary>
    [Fact]
    public void WildMountRideTellsTheServerAndDoesNotDisturbSaddleRides()
    {
        _mine = FlightFeel.Off;
        var kit = Client();
        kit.OnWild(new WildHudMessage { Shows = true, Bucks = false });
        Assert.Empty(_told);

        kit.OnWild(new WildHudMessage { Shows = true, Bucks = true });
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Near });
        kit.OnWild(new WildHudMessage { Shows = true, Bucks = true });
        Assert.Equal([FlightFeel.Off], _told);

        _mine = FlightFeel.Calm;
        kit.OnWild(new WildHudMessage { Shows = true, Bucks = true });
        Assert.Equal([FlightFeel.Off, FlightFeel.Calm], _told);

        _told.Clear();
        kit.OnWild(WildHudMessage.Nothing);
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Riding });
        kit.OnWild(new WildHudMessage { Shows = true, Bucks = false });
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Riding });
        Assert.Equal([FlightFeel.Calm], _told);
    }

    /// <summary>Between worlds or on a fresh connection, the client forgets the last ride so the new server learns the player's choice at once.</summary>
    [Fact]
    public void AFreshServerConnectionForgetsThePreviousRide()
    {
        _mine = FlightFeel.Off;
        var kit = Client();

        // Still on dragonback when the previous world ends (no Nothing message arrived).
        kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Flies });
        Assert.Equal([FlightFeel.Off], _told);

        // A friend joining a hosted world does not disturb the host's own state.
        Reached(kit, Peer(3));
        kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Flies });
        Assert.Single(_told);

        // Connecting to a new server forgets the previous ride so even an immediate flight or horse ride tells anew.
        Reached(kit, Server);
        kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Flies });
        Assert.Equal([FlightFeel.Off, FlightFeel.Off], _told);

        // Same when the previous world ended on horseback.
        _told.Clear();
        kit.OnOwnDragon(OwnDragonView.Nothing);
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Riding });
        Assert.Equal([FlightFeel.Off], _told);
        Reached(kit, Server);
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Riding });
        Assert.Equal([FlightFeel.Off, FlightFeel.Off], _told);

        // Detach, disconnect and server stop also clear remembered ride state; a friend disconnecting does not.
        var disconnected = typeof(KitClient).GetMethod("OnDisconnected", Any)!;
        _told.Clear();
        disconnected.Invoke(kit, [Peer(3)]);
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Riding });
        Assert.Empty(_told);

        disconnected.Invoke(kit, [Server]);
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Riding });
        Assert.Equal([FlightFeel.Off], _told);

        _told.Clear();
        kit.ForgetFeel();
        kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Flies });
        Assert.Equal([FlightFeel.Off], _told);

        _told.Clear();
        kit.Detach();
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Riding });
        Assert.Equal([FlightFeel.Off], _told);
    }

    [Fact]
    public void WithoutAChannelRideMessagesDoNotThrow()
    {
        var kit = new KitClient(null!, null!);
        kit.OnHorse(new HorseHudMessage { Mode = HorseHudMode.Riding });
        kit.OnWild(new WildHudMessage { Shows = true, Bucks = true });
        kit.OnRide(new DragonRideView { Phase = DragonRidePhase.Boards });
        kit.OnRide(new DragonRideView { Phase = DragonRidePhase.Rides });
        kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Asks });
        kit.OnOwnDragon(new OwnDragonView { Phase = OwnDragonShows.Flies });
    }
}
