// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class RunawayTests
{
    private sealed class StubPlaceHost : IPlaceHost
    {
        public bool Ready => true;
        public bool BasesReady => true;
        public HorseRules Rules { get; set; } = new();
        public StablePlacesRecord Record { get; } = new();
        public Dictionary<EntityId, CharacterKey> Chars { get; } = [];
        public StablePlacesRecord? Load() => Record;
        public bool MayUseBase(EntityId player, WorldPosition at) => true;
        public (Guid BaseId, string Name)? BaseAt(WorldPosition at) => (Guid.Parse("11111111-1111-1111-1111-111111111111"), "Home");
        public bool? HasRoofOver(WorldPosition at) => true;
        public IReadOnlyList<ObservedProp>? PropsIn(WorldPosition min, WorldPosition max) => [];
        public IReadOnlyList<(Guid BaseId, string Name, WorldPosition Min, WorldPosition Max)> AllBases() => [];
        public IReadOnlyList<WorldPosition> PlayerPositions() => [];
        public CharacterKey CharacterOf(EntityId player) => Chars.GetValueOrDefault(player, CharacterKey.None);
        public EntityId PlayerOf(CharacterKey character) => Chars.FirstOrDefault(kv => kv.Value == character).Key;
        public void ClearHorsePlace(CharacterKey owner, Guid mountId, bool isDragon) { }
        public void SetHorsePlace(CharacterKey owner, Guid mountId, bool isDragon, Guid? placeId) { }
        public void UpdatePlacePrompt(PlaceEntry place) { }
        public void RemovePlacePrompt(EntityId entity) { }
        public void OpenPlacesFor(EntityId player, Guid placeId) { }
        public void Tell(EntityId player, StableReply reply) { }
        public void NotifyChanged(CharacterKey owner) { }
        public void Warn(string message) { }
    }

    private sealed class FakeRunawayHost : IRunawayHost
    {
        public bool Ready { get; set; } = true;
        public HorseRules Rules { get; set; } = new();
        public DateTime UtcNow { get; set; } = new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);
        public List<EntityId> Players { get; } = [];
        public Dictionary<EntityId, CharacterKey> Chars { get; } = [];
        public Dictionary<EntityId, WorldPosition> Positions { get; } = [];
        public Dictionary<EntityId, List<TrackedMount>> Mounts { get; } = [];
        public PlaceBook Places { get; }
        public Func<double, double, double, WorldPosition?> GroundSampler { get; set; } = static (x, z, _) => new WorldPosition(x, 10, z);
        public double? BagFoodWorth { get; set; } = 1.0;
        public TaskCompletionSource<double?>? PendingFeed { get; set; }
        public TaskCompletionSource<EntityId>? PendingSpawn { get; set; }
        public TaskCompletionSource<bool>? PendingDismiss { get; set; }
        public bool DismissResult { get; set; } = true;
        public (WorldPosition At, double Yaw)? VacatedSpot { get; set; }
        public Marked MarkResult { get; set; } = Marked.Map;

        public List<Guid> Vacated { get; } = [];
        public List<Guid> ArmorReturned { get; } = [];
        public List<Guid> Dismissed { get; } = [];
        public int BagTakes { get; private set; }
        public Dictionary<EntityId, (WorldPosition At, double Yaw, Action<EntityId>? Feed)> Bodies { get; } = [];
        public List<(EntityId Player, string Key, WorldPosition At, string Label)> MarksSent { get; } = [];
        public List<(EntityId Player, string Key)> MarksCleared { get; } = [];
        public List<(EntityId Player, StableReply Reply)> Told { get; } = [];
        public List<EntityId> Changed { get; } = [];
        private uint _nextId = 9000;

        public FakeRunawayHost(PlaceBook places) => Places = places;

        public IEnumerable<EntityId> InGamePlayers => Players;
        public CharacterKey CharacterOf(EntityId player) => Chars.GetValueOrDefault(player, CharacterKey.None);
        public WorldPosition? PositionOf(EntityId entity) => Positions.TryGetValue(entity, out var p) ? p : null;
        public IReadOnlyList<TrackedMount> RunawayMountsOf(EntityId player) =>
            [.. Mounts.GetValueOrDefault(player, []).Where(m => m.Care.HasRunAway)];
        public TrackedMount? CurrentMount(EntityId player, TrackedMount mount) =>
            Mounts.GetValueOrDefault(player, []).FirstOrDefault(m => m.Id == mount.Id && m.IsDragon == mount.IsDragon);
        public int LaterCount { get; set; }
        public Dictionary<(double X, double Z), int> Questions { get; } = [];
        public (Probe Found, WorldPosition At) SampleSafeGround(double x, double z, double fromY, bool arriving = false)
        {
            var n = Questions[(x, z)] = Questions.GetValueOrDefault((x, z)) + 1;
            if (n <= LaterCount) return (Probe.Later, default);
            return GroundSampler(x, z, fromY) is { } at ? (Probe.Yes, at) : (Probe.No, default);
        }
        public (WorldPosition At, double Yaw)? VacateHomeBody(CharacterKey owner, Guid mountId, bool isDragon)
        {
            Vacated.Add(mountId);
            return VacatedSpot;
        }
        public bool TakesArmor { get; set; } = true;
        public bool ReturnWornArmor(EntityId player, TrackedMount mount)
        {
            if (!TakesArmor) return false;
            ArmorReturned.Add(mount.Id);
            return true;
        }
        public Task<bool> DismissOutMountAsync(EntityId player, TrackedMount mount)
        {
            Dismissed.Add(mount.Id);
            return PendingDismiss?.Task ?? Task.FromResult(DismissResult);
        }

        public Task<EntityId> SpawnRunawayBody(string coat, bool isDragon, WorldPosition at, double yaw)
        {
            var id = new EntityId(++_nextId);
            Bodies[id] = (at, yaw, null);
            return PendingSpawn?.Task ?? Task.FromResult(id);
        }

        public bool ThrowOnDespawn { get; set; }
        public bool ThrowOnClearOffer { get; set; }
        public void DespawnRunawayBody(EntityId body, bool isDragon)
        {
            Bodies.Remove(body);
            if (ThrowOnDespawn) throw new KilnUnavailableException("identity.entities is not available: the server world is not running yet");
        }

        public EntityTransform? TransformOf(EntityId body) =>
            Bodies.TryGetValue(body, out var b) ? new EntityTransform(b.At, System.Numerics.Quaternion.Identity, System.Numerics.Vector3.One) : null;

        public bool Steer(EntityId body, in WildStep step, bool isDragon, bool fleeing) => Bodies.ContainsKey(body);
        public bool IsExact(EntityId body) => true;
        public Probe StepClear(WorldPosition origin, double yaw, double distance, Mount mount) => Probe.Yes;

        public int OfferAttempts { get; private set; }
        public int Rejections { get; set; }
        public List<string> Warnings { get; } = [];
        public bool OfferWinBack(EntityId body, TrackedMount mount, Action<EntityId> onFeed, out string? reason)
        {
            reason = "not ready";
            if (++OfferAttempts <= Rejections || !Bodies.TryGetValue(body, out var cur)) return false;
            Bodies[body] = (cur.At, cur.Yaw, onFeed);
            reason = null;
            return true;
        }

        public bool HasOffer(EntityId body) => Bodies.TryGetValue(body, out var cur) && cur.Feed is not null;
        public void ClearOffer(EntityId body)
        {
            if (ThrowOnClearOffer) throw new KilnUnavailableException("The world has closed");
            if (Bodies.TryGetValue(body, out var cur)) Bodies[body] = (cur.At, cur.Yaw, null);
        }

        public Task<double?> TakeFeedFromPlayer(EntityId player, IReadOnlyList<(uint Item, double Worth)> foods)
        {
            BagTakes++;
            return PendingFeed?.Task ?? Task.FromResult(BagFoodWorth);
        }

        public Marked SendMapMark(EntityId player, string key, WorldPosition at, string label)
        {
            MarksSent.Add((player, key, at, label));
            return MarkResult;
        }

        public void ClearMapMark(EntityId player, string key) => MarksCleared.Add((player, key));
        public void Tell(EntityId player, StableReply reply) => Told.Add((player, reply));
        public void NotifyChanged(EntityId player) => Changed.Add(player);
        public void Warn(string message) => Warnings.Add(message);
    }

    private static (PlaceBook Places, FakeRunawayHost Host, RunawayLife Life, EntityId Alice, CharacterKey AliceKey, EntityId Bob, CharacterKey BobKey) MakeWorld(bool canRunAway = true)
    {
        var ph = new StubPlaceHost();
        var alice = new EntityId(10);
        var bob = new EntityId(11);
        var aliceKey = new CharacterKey(1, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        var bobKey = new CharacterKey(2, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));
        ph.Chars[alice] = aliceKey;
        ph.Chars[bob] = bobKey;
        var places = new PlaceBook(ph);
        var host = new FakeRunawayHost(places) { Rules = new HorseRules { MountsNeedCare = true, MountsCanRunAway = canRunAway } };
        host.Players.Add(alice);
        host.Players.Add(bob);
        host.Chars[alice] = aliceKey;
        host.Chars[bob] = bobKey;
        host.Positions[alice] = new WorldPosition(0, 10, 0);
        host.Positions[bob] = new WorldPosition(0, 10, 0);
        return (places, host, new RunawayLife(host), alice, aliceKey, bob, bobKey);
    }

    [Fact]
    public async Task OffByDefaultDoesNothingAndNeverRunsUnderRiderOrInCombat()
    {
        var (_, host, life, alice, aliceKey, _, _) = MakeWorld(canRunAway: false);
        var care = new CareRecord { ZeroSeconds = 3600, Food = 0, Water = 1, Rested = 1 };
        var mount = new TrackedMount(Guid.NewGuid(), aliceKey, false, Mounts.Default, Liveries.Default, "Ember", care, null, new EntityId(501),
            false, false, false, false, false, new WorldPosition(2, 10, 0), false, false);

        host.Mounts[alice] = [mount];
        life.OnAlert(alice, mount, CareRunawayAlert.AtZero, CareNeedKind.Food);
        await Finish(life, life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food));
        Assert.False(care.HasRunAway);
        Assert.Empty(host.Told);

        // Turn ON, but ridden or in combat -> still refuses!
        host.Rules = new HorseRules { MountsNeedCare = true, MountsCanRunAway = true };
        await Finish(life, life.TriggerRunawayAsync(alice, mount with { IsRidden = true }, CareNeedKind.Food));
        await Finish(life, life.TriggerRunawayAsync(alice, mount with { IsInCombat = true }, CareNeedKind.Food));
        Assert.False(care.HasRunAway);
    }

    [Fact]
    public async Task RunawayReturnsArmorPicks300To600mSpotMarksMapAndWinsBackOnlyByOwner()
    {
        var (_, host, life, alice, aliceKey, bob, _) = MakeWorld(canRunAway: true);
        var care = new CareRecord { ZeroSeconds = 3600, Food = 0, Water = 0.2, Rested = 0.3 };
        var mountId = Guid.NewGuid();
        var mount = new TrackedMount(mountId, aliceKey, false, Mounts.Default, "black", "Ember", care, null, new EntityId(501),
            false, false, false, false, false, new WorldPosition(5, 10, 0), false, false);
        host.Mounts[alice] = [mount];

        // Trigger runaway!
        await Finish(life, life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food));
        Assert.True(care.HasRunAway);
        Assert.Contains(mountId, host.ArmorReturned);
        Assert.Contains(mountId, host.Dismissed);
        Assert.Equal(1, life.FleeingCount);
        Assert.Contains(host.Told, t => t.Player == alice && t.Reply.Key == "care/ran-away");

        var spot = new WorldPosition(care.RanAway!.X, care.RanAway.Y, care.RanAway.Z);
        var dist = Flat.Of(new WorldPosition(5, 10, 0)).To(Flat.Of(spot));
        Assert.InRange(dist, CareNumbers.RunAwayMinDistance - 1, CareNumbers.RunAwayMaxDistance + 1);

        // Fleeing body disappears after FleeDurationSeconds.
        for (var i = 0; i < 10; i++) life.Tick(1.0);
        Assert.Equal(0, life.FleeingCount);

        // Map mark places circle center within 150 m of true spot!
        var markReply = life.MarkOnMap(alice, mountId);
        Assert.True(markReply.Ok);
        Assert.Equal("care/marked-map", markReply.Key);
        var markedPos = host.MarksSent.Single().At;
        Assert.True(Flat.Of(markedPos).To(Flat.Of(spot)) <= CareNumbers.RunAwayMapCircleRadius);

        // Simulate restart: new RunawayLife reading the same persisted CareRecord!
        var afterRestart = new RunawayLife(host);
        host.Positions[alice] = spot with { X = spot.X + 20 }; // Owner walks within 100 m!
        afterRestart.Tick(RunawayLife.ScanEvery + 0.1);
        Assert.Equal(1, afterRestart.WaitingCount);

        var waitingEntry = host.Bodies.Single();
        Assert.NotNull(waitingEntry.Value.Feed);

        // Stranger (Bob) cannot win Alice's runaway mount back!
        waitingEntry.Value.Feed!(bob);
        Assert.Contains(host.Told, t => t.Player == bob && t.Reply.Key == "care/not-your-runaway");
        Assert.True(care.HasRunAway);

        // Owner feeds normal food (1/3), then sweet food (+2 -> 3/3) -> WON BACK!
        host.BagFoodWorth = 1.0;
        waitingEntry.Value.Feed!(alice);
        Assert.True(care.HasRunAway);
        Assert.Equal(1, care.RanAway!.MealsGiven);
        Assert.Contains(host.Told, t => t.Player == alice && t.Reply.Key == "care/win-back-progress");

        host.BagFoodWorth = 1.5;
        waitingEntry.Value.Feed!(alice);
        Assert.False(care.HasRunAway);
        Assert.Equal(0, afterRestart.WaitingCount);
        Assert.True(care.Food >= 0.40 && care.Water >= 0.40 && care.Rested >= 0.40);
        Assert.Contains(host.MarksCleared, m => m.Player == alice && m.Key == RunawayLife.MarkerKeyOf(mountId));
        Assert.Contains(host.Told, t => t.Player == alice && t.Reply.Key == "care/won-back");
    }

    [Fact]
    public async Task DragonPicksHighGroundAndFallbackUsesStableWhenNoGroundFound()
    {
        var (places, host, life, alice, aliceKey, _, _) = MakeWorld(canRunAway: true);
        // Make north-east highest (y = 250) so dragon picks it!
        host.GroundSampler = (x, z, _) => new WorldPosition(x, x > 0 && z > 0 ? 250 : 20, z);
        var dCare = new CareRecord { ZeroSeconds = 3600, Food = 0 };
        var dragon = new TrackedMount(Guid.NewGuid(), aliceKey, true, null, DragonBook.Names[0], "Cinder", dCare, null, new EntityId(601),
            false, false, false, false, false, new WorldPosition(0, 10, 0), false, false);

        host.Mounts[alice] = [dragon];
        await Finish(life, life.TriggerRunawayAsync(alice, dragon, CareNeedKind.Food));
        Assert.True(dCare.HasRunAway);
        Assert.Equal(250, dCare.RanAway!.Y);

        // Now test fallback when ALL 300..600 m ground probes fail: falls back near owner's stable!
        var stall = places.OnPropJoined(new EntityId(701), StablePieceKind.Stall, new WorldPosition(1000, 50, 1000), 0)!;
        var hId = Guid.NewGuid();
        places.Assign(alice, stall.Id, hId, Mounts.Default, false, "Star", Liveries.Default, null);
        host.GroundSampler = static (x, z, _) => x > 800 && z > 800 ? new(x, 20, z) : null;
        host.LaterCount = 1;

        var hCare = new CareRecord { ZeroSeconds = 3600, Rested = 0 };
        var horse = new TrackedMount(hId, aliceKey, false, Mounts.Default, Liveries.Default, "Star", hCare, stall.Id, new EntityId(501),
            false, false, false, false, false, new WorldPosition(0, 10, 0), false, false);

        host.Mounts[alice].Add(horse);
        await Finish(life, life.TriggerRunawayAsync(alice, horse, CareNeedKind.Rest));
        Assert.True(hCare.HasRunAway);
        var fallbackDistToStable = Flat.Of(new WorldPosition(hCare.RanAway!.X, hCare.RanAway.Y, hCare.RanAway.Z)).To(Flat.Of(stall.Position));
        Assert.InRange(fallbackDistToStable, 39.99, 120.01);
        Assert.Equal(20, hCare.RanAway.Y);
    }

    [Fact]
    public async Task StabledMountVacatesHomeBodyFleesFromStableAndNeverDismissesAnotherOutMount()
    {
        var (places, host, life, alice, aliceKey, _, _) = MakeWorld(canRunAway: true);
        var stall = places.OnPropJoined(new EntityId(701), StablePieceKind.Stall, new WorldPosition(800, 10, 800), 45)!;
        var stabledId = Guid.NewGuid();
        places.Assign(alice, stall.Id, stabledId, Mounts.Default, false, "HomeHorse", Liveries.Default, null);
        host.Positions[alice] = new WorldPosition(0, 10, 0); // Owner is 800 m away!
        host.VacatedSpot = (new WorldPosition(802, 10, 801), 45);

        var care = new CareRecord { ZeroSeconds = 3600, Food = 0 };
        // LiveBody is EntityId.None (stabled, NOT out!)
        var stabled = new TrackedMount(stabledId, aliceKey, false, Mounts.Default, Liveries.Default, "HomeHorse", care, stall.Id, EntityId.None,
            false, false, false, false, false, null, false, false);
        host.Mounts[alice] = [stabled];

        await Finish(life, life.TriggerRunawayAsync(alice, stabled, CareNeedKind.Food));
        Assert.True(care.HasRunAway);
        Assert.Contains(stabledId, host.Vacated);
        Assert.Empty(host.Dismissed); // Must NEVER call DismissOutMountAsync on a stabled horse!
        Assert.True(life.HoldsMount(aliceKey, stabledId, false));

        // Fleeing body spawned at the vacated home spot, NOT at Alice's position (0, 10, 0)!
        var fleeingPos = host.Bodies.Single().Value.At;
        Assert.True(Flat.Of(fleeingPos).To(Flat.Of(new WorldPosition(802, 10, 801))) < 1.0);
        // Waiting spot is 300..600 m from the stable, NOT from Alice!
        var spot = new WorldPosition(care.RanAway!.X, care.RanAway.Y, care.RanAway.Z);
        Assert.InRange(Flat.Of(new WorldPosition(802, 10, 801)).To(Flat.Of(spot)), CareNumbers.RunAwayMinDistance - 1, CareNumbers.RunAwayMaxDistance + 1);
    }

    [Fact]
    public async Task FailedDismissalAbortsRunawayWithoutLosingArmorOrLeavingTwoBodies()
    {
        var (_, host, life, alice, aliceKey, _, _) = MakeWorld(canRunAway: true);
        var mountId = Guid.NewGuid();
        var care = new CareRecord { ZeroSeconds = 3600, Food = 0 };
        var mount = new TrackedMount(mountId, aliceKey, false, Mounts.Default, Liveries.Default, "Ember", care, null, new EntityId(501),
            false, false, false, false, false, new WorldPosition(5, 10, 0), false, false);
        host.Mounts[alice] = [mount];
        host.PendingDismiss = new TaskCompletionSource<bool>();

        var task = life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food);
        life.Tick(.05);
        // While dismissal is in flight, HoldsMount blocks HomeLife from spawning a home body!
        Assert.True(life.HoldsMount(aliceKey, mountId, false));
        host.PendingDismiss.SetResult(false);
        await task;

        Assert.False(life.HoldsMount(aliceKey, mountId, false));
        Assert.False(care.HasRunAway);
        Assert.Empty(host.ArmorReturned);
        Assert.Empty(host.Bodies);
    }

    [Fact]
    public void WinBackSharesTakingMealLockAndRetiresLostWaitingBody()
    {
        var (_, host, life, alice, aliceKey, _, _) = MakeWorld(canRunAway: true);
        var mountId = Guid.NewGuid();
        var spot = new WorldPosition(400, 10, 0);
        var care = new CareRecord { Food = 0.1, RanAway = new RunawayRecord { X = spot.X, Y = spot.Y, Z = spot.Z, Why = "food", At = host.UtcNow } };
        var mount = new TrackedMount(mountId, aliceKey, false, Mounts.Default, Liveries.Default, "Ember", care, null, EntityId.None,
            false, false, false, false, false, null, false, false);
        host.Mounts[alice] = [mount];
        host.Positions[alice] = new WorldPosition(390, 10, 0);

        life.Tick(RunawayLife.ScanEvery + 0.1);
        Assert.Equal(1, life.WaitingCount);
        Assert.True(life.HoldsMount(aliceKey, mountId, false));
        var first = host.Bodies.Single();

        // Shared CareRecord.TakingMeal lock prevents double-feeding!
        care.TakingMeal = true;
        first.Value.Feed!(alice);
        Assert.Equal(0, host.BagTakes);
        Assert.Contains(host.Told, t => t.Player == alice && t.Reply.Key == "horse/busy");
        care.TakingMeal = false;

        // If the transient waiting body disappears from the world, RunawayLife retires it and respawns a fresh one!
        host.Bodies.Clear();
        for (var i = 0; i < 12; i++) life.Tick(0.25);
        Assert.Single(host.Bodies);
        Assert.NotEqual(first.Key, host.Bodies.Single().Key);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TurningOffRunawaysOrCareBringsEverySavedMountHome(bool keepCare)
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        var horse = new TrackedMount(Guid.NewGuid(), key, false, Mounts.Default, Liveries.Default, "A",
            new CareRecord { Food = 0, RanAway = new() }, null, EntityId.None, false, false, false, false, false, null, false, false);
        var dragon = horse with { Id = Guid.NewGuid(), IsDragon = true, Mount = null,
            Care = new CareRecord { Food = 0, RanAway = new() { X = 400 } } };
        host.Mounts[alice] = [horse, dragon];
        life.Tick(1);
        Assert.Single(host.Bodies);
        host.Rules.MountsCanRunAway = !keepCare;
        host.Rules.MountsNeedCare = keepCare;
        life.Tick(1);
        Assert.Empty(host.Bodies);
        Assert.All(host.Mounts[alice], m =>
        {
            Assert.False(m.Care.HasRunAway);
            Assert.Equal(keepCare ? 0.4 : 0, m.Care.Food);
            Assert.Equal(1, m.Care.Water);
            Assert.Contains((alice, RunawayLife.MarkerKeyOf(m.Id)), host.MarksCleared);
        });
        Assert.Contains(alice, host.Changed);
        Assert.Empty(host.Told);
    }

    [Fact]
    public async Task DisablingRunawaysDuringDismissalLeavesArmorAndMountAtHome()
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        var horse = new TrackedMount(Guid.NewGuid(), key, false, Mounts.Default, Liveries.Default, "A",
            new CareRecord { ZeroSeconds = 3600, Food = 0 }, null, new EntityId(12), false, false, false, false, false, default, false, false);
        host.Mounts[alice] = [horse];
        host.PendingDismiss = new();
        var pending = life.TriggerRunawayAsync(alice, horse, CareNeedKind.Food);
        life.Tick(.05);
        host.Rules.MountsCanRunAway = false;
        host.PendingDismiss.SetResult(true);
        await pending;
        Assert.False(horse.Care.HasRunAway);
        Assert.Empty(host.ArmorReturned);
        Assert.Empty(host.Bodies);
    }

    [Fact]
    public async Task FailedGroundProbesNeverSendAnOwnerToAnInventedHeight()
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        var start = new WorldPosition(5, 10, 0);
        host.GroundSampler = (_, _, _) => null;
        var mount = new TrackedMount(Guid.NewGuid(), key, false, Mounts.Default, Liveries.Default, "A",
            new CareRecord { ZeroSeconds = 3600, Food = 0 }, null, new EntityId(501), false, false, false, false, false, start, false, false);
        host.Mounts[alice] = [mount];
        await Finish(life, life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food));
        Assert.Empty(host.Dismissed);
        Assert.Empty(host.ArmorReturned);
        Assert.False(mount.Care.HasRunAway);
    }

    [Fact]
    public void AnOldFeedPromptCannotChargeForAReplacedOrDespawnedMount()
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        var old = new TrackedMount(Guid.NewGuid(), key, false, Mounts.Default, Liveries.Default, "A",
            new CareRecord { RanAway = new() }, null, EntityId.None, false, false, false, false, false, null, false, false);
        host.Mounts[alice] = [old];
        life.Tick(1);
        var stale = host.Bodies.Single();
        var fresh = old with { Care = new CareRecord { RanAway = new() } };
        host.Mounts[alice] = [fresh];
        life.Tick(1);
        stale.Value.Feed!(alice);
        Assert.Equal(0, host.BagTakes);
        life.Tick(1);
        var current = host.Bodies.Single();
        Assert.NotEqual(stale.Key, current.Key);
        current.Value.Feed!(alice);
        Assert.Equal(1, fresh.Care.RanAway!.MealsGiven);
        life.OnMountFreed(alice, key, old.Id, false);
        current.Value.Feed!(alice);
        Assert.Equal(1, host.BagTakes);
    }

    [Fact]
    public async Task ARunawayDragonHasTheSameNameOnTheMapAndInTheStable()
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        var game = new FakeOwn();
        Assert.True(game.All.Give(alice, "b").Ok);
        var dragon = game.StallOf(alice)!.Chosen!;
        dragon.Care = new CareRecord { RanAway = new RunawayRecord { X = 150, Y = 10, Z = 50, Why = "food", At = host.UtcNow } };
        var mount = new TrackedMount(dragon.Id, key, true, null, dragon.Color, dragon.Name, dragon.Care, null, EntityId.None,
            false, false, false, false, false, null, false, false);
        host.Mounts[alice] = [mount];
        var mark = life.MarkOnMap(alice, mount.Id);
        Assert.Equal("Your dragon (search area)", Assert.Single(host.MarksSent).Label);
        Assert.Equal(new TextKey("own-dragon/name"), mark.Args[0]);
        StableReply[] refused = [game.All.WhyNot(alice)!.Value, game.All.Call(alice),
            game.All.CanMountFromRoost(alice, dragon.Id, EntityId.None)!.Value, await game.All.Dress(alice, dragon.Id, null)];
        Assert.All(refused, reply =>
        {
            Assert.Equal("care/is-ran-away", reply.Key);
            Assert.Equal(new TextKey("own-dragon/name"), Assert.Single(reply.Args));
        });
        dragon.Name = "Cinder";
        Assert.Equal("Cinder", Assert.Single(game.All.Call(alice).Args));
    }

    [Fact]
    public async Task SearchAndWaitingDistancesFollowTheServerSettings()
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        host.Rules = new HorseRules(new HorseSettings { Care = System.Text.Json.JsonSerializer.Deserialize<CareSettings>(
            """{"MountsCanRunAway":true,"RunawayMinMeters":150,"RunawayMaxMeters":200,"SearchAreaMeters":75}""")! });
        var mount = new TrackedMount(Guid.NewGuid(), key, false, Mounts.Default, Liveries.Default, "A",
            new CareRecord { ZeroSeconds = 3600, Food = 0 }, null, new EntityId(12), false, false, false, false, false, new WorldPosition(0, 10, 0), false, false);
        host.Mounts[alice] = [mount];
        await Finish(life, life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food));
        var rec = mount.Care.RanAway!;
        var spot = new WorldPosition(rec.X, rec.Y, rec.Z);
        Assert.InRange(spot.DistanceTo(host.Positions[alice]), 150, 200);
        var reply = life.MarkOnMap(alice, mount.Id);
        Assert.Equal(75, reply.Args[1]);
        Assert.InRange(host.MarksSent.Single().At.DistanceTo(spot), 0, 75);
    }

    [Fact]
    public async Task FreeingWhileTheFleeingBodySpawnsLeavesNoExtraBodyOrWarning()
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        var mount = new TrackedMount(Guid.NewGuid(), key, false, Mounts.Default, Liveries.Default, "A",
            new CareRecord { ZeroSeconds = 3600, Food = 0 }, null, new EntityId(12), false, false, false, false, false, default, false, false);
        host.Mounts[alice] = [mount];
        host.PendingSpawn = new();
        var task = life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food);
        life.Tick(.05);
        host.Mounts[alice].Clear();
        life.OnMountFreed(alice, key, mount.Id, false);
        host.PendingSpawn.SetResult(host.Bodies.Single().Key);
        await task;
        Assert.Empty(host.Bodies);
        Assert.Empty(host.Told);
        Assert.False(life.HoldsMount(key, mount.Id, false));
    }

    [Fact]
    public async Task WaitsForTheMealAlreadyComingFromTheOwnersBag()
    {
        var (_, host, life, alice, owner, _, _) = MakeWorld();
        var care = new CareRecord { ZeroSeconds = 3600, Food = 0, TakingMeal = true };
        var mount = new TrackedMount(Guid.NewGuid(), owner, false, Mounts.Default, "black", "Ember", care, null, new EntityId(501),
            false, false, false, false, false, new WorldPosition(5, 10, 0), false, false);
        host.Mounts[alice] = [mount];
        await Finish(life, life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food));
        Assert.Empty(host.Dismissed);
        Assert.False(care.HasRunAway);

        care.TakingMeal = false; // The bag was empty. Still due next tick.
        await Finish(life, life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food));
        Assert.True(care.HasRunAway);
    }

    [Fact]
    public async Task ADragonCannotLeaveHerArmorOnTheRunWhenItsReturnIsBusy()
    {
        var (_, host, life, alice, owner, _, _) = MakeWorld();
        var care = new CareRecord { ZeroSeconds = 3600, Food = 0 };
        var dragon = new TrackedMount(Guid.NewGuid(), owner, true, null, DragonBook.Names[0], "Cinder", care, null, new EntityId(601),
            false, false, false, false, false, new WorldPosition(0, 10, 0), false, false, DragonArmor.Key);
        host.Mounts[alice] = [dragon];
        host.TakesArmor = false;
        await Finish(life, life.TriggerRunawayAsync(alice, dragon, CareNeedKind.Food));
        Assert.False(care.HasRunAway);
        Assert.Empty(host.Bodies);
        Assert.Empty(host.Told);
        Assert.Empty(host.ArmorReturned);
    }

    private static TrackedMount Due(FakeRunawayHost host, EntityId player, bool dragon = false)
    {
        var mount = new TrackedMount(Guid.NewGuid(), host.CharacterOf(player), dragon, dragon ? null : Mounts.Default,
            dragon ? DragonBook.Names[0] : Liveries.Default, "A", new CareRecord { Food = 0, ZeroSeconds = 3600 },
            null, new EntityId(12), false, false, false, false, false, new(0, 10, 0), false, false);
        host.Mounts[player] = [mount];
        return mount;
    }

    private static Task Finish(RunawayLife life, Task task)
    {
        for (var i = 0; !task.IsCompleted && i < 400; i++) life.Tick(.05);
        Assert.True(task.IsCompleted);
        return task;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SameGroundIsAskedAgainAcrossTicksWithoutDisturbingTheMount(bool dragon)
    {
        var (_, host, life, alice, _, _, _) = MakeWorld();
        var mount = Due(host, alice, dragon);
        host.LaterCount = 2;
        var answers = 0;
        host.GroundSampler = (x, z, _) => new(x, ++answers, z);
        var pending = life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food);
        Assert.Empty(host.Questions);
        await life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food); // another care pulse while the first search waits
        for (var step = 0; step < 200 && !pending.IsCompleted; step++)
        {
            Assert.Empty(host.Vacated);
            Assert.Empty(host.ArmorReturned);
            Assert.Empty(host.Dismissed);
            Assert.False(mount.Care.HasRunAway);
            var before = host.Questions.Values.Sum();
            life.Tick(.05);
            Assert.InRange(host.Questions.Values.Sum() - before, 0, 2);
        }
        Assert.True(pending.IsCompleted);
        await pending;
        Assert.Equal(dragon ? 16 : 1, mount.Care.RanAway!.Y);
        Assert.Equal(3, host.Questions.Values.Max());
        Assert.Single(host.Dismissed);
        Assert.Single(host.Bodies);
    }

    [Theory]
    [InlineData("fed")]
    [InlineData("timer")]
    [InlineData("leaves")]
    [InlineData("combat")]
    [InlineData("ridden")]
    [InlineData("off")]
    [InlineData("reset")]
    [InlineData("freed")]
    [InlineData("replaced")]
    [InlineData("meal")]
    public async Task StaleSearchNeverDismissesOrTakesArmor(string reason)
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        var mount = Due(host, alice);
        host.LaterCount = 1;
        var pending = life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food);
        life.Tick(.05);
        Assert.False(pending.IsCompleted);
        switch (reason)
        {
            case "fed": mount.Care.Food = .25; break;
            case "timer": mount.Care.ZeroSeconds = 0; break;
            case "leaves": host.Players.Remove(alice); break;
            case "combat": host.Mounts[alice][0] = mount with { IsInCombat = true }; break;
            case "ridden": host.Mounts[alice][0] = mount with { IsRidden = true }; break;
            case "off": host.Rules.MountsCanRunAway = false; break;
            case "reset": life.Reset(); break;
            case "freed": life.OnMountFreed(alice, key, mount.Id, false); break;
            case "replaced": host.Mounts[alice][0] = mount with { LiveBody = new EntityId(44) }; break;
            case "meal": mount.Care.TakingMeal = true; break;
        }
        await Finish(life, pending);
        Assert.Empty(host.Vacated);
        Assert.Empty(host.Dismissed);
        Assert.Empty(host.ArmorReturned);
        Assert.Empty(host.Bodies);
        Assert.False(mount.Care.HasRunAway);
    }

    [Fact]
    public async Task AStableWithNoSafeGroundNeverBecomesTheDestination()
    {
        var (places, host, life, alice, _, _, _) = MakeWorld();
        var mount = Due(host, alice);
        var stall = places.OnPropJoined(new EntityId(701), StablePieceKind.Stall, new(0, 10, 0), 0)!;
        places.Assign(alice, stall.Id, mount.Id, Mounts.Default, false, "Star", Liveries.Default, null);
        host.LaterCount = int.MaxValue;
        await Finish(life, life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food));
        Assert.False(mount.Care.HasRunAway);
        Assert.Empty(host.Vacated);
        Assert.Empty(host.ArmorReturned);
        Assert.Empty(host.Dismissed);
        Assert.Empty(host.Bodies);
        host.LaterCount = 0;
        life.Tick(16);
        await Finish(life, life.TriggerRunawayAsync(alice, mount, CareNeedKind.Food));
        Assert.True(mount.Care.HasRunAway);
    }

    [Fact]
    public void ArrivalWaitsForFreshGroundAndUsesItsHeight()
    {
        var (_, host, life, alice, _, _, _) = MakeWorld();
        var mount = Due(host, alice);
        mount.Care.RanAway = new() { X = 101, Y = 88, Z = 3 };
        host.LaterCount = 2;
        life.Tick(1);
        Assert.Empty(host.Questions);
        host.Positions[alice] = new(95, 10, 3);
        life.Tick(1);
        life.Tick(1);
        Assert.Empty(host.Bodies);
        life.Tick(1);
        Assert.Equal(new WorldPosition(101, 10, 3), Assert.Single(host.Bodies).Value.At);
        Assert.Equal(3, host.Questions[(101, 3)]);
    }

    [Fact]
    public void RefusedWinBackOfferWarnsOnceAndRetriesUntilAccepted()
    {
        var (_, host, life, alice, _, _, _) = MakeWorld();
        var mount = Due(host, alice);
        mount.Care.RanAway = new() { X = 3, Y = 10, Z = 3 };
        host.Rejections = 2;
        for (var i = 0; i < 6; i++) life.Tick(1);
        Assert.Equal(3, host.OfferAttempts);
        Assert.Contains("not ready", Assert.Single(host.Warnings));
        Assert.Single(host.Bodies).Value.Feed!(alice);
        Assert.Equal(1, mount.Care.RanAway.MealsGiven);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResetWhenTheWorldIsGoneStillClearsAllRunawayBodiesAndStartsClean(bool failsRemovingOffer)
    {
        var (_, host, life, alice, key, _, _) = MakeWorld();
        var mount = Due(host, alice);
        mount.Care.RanAway = new() { X = 3, Y = 10, Z = 3 };
        life.Tick(1);
        Assert.Single(host.Bodies);
        Assert.True(life.HoldsMount(key, mount.Id, false));

        host.ThrowOnClearOffer = failsRemovingOffer;
        host.ThrowOnDespawn = !failsRemovingOffer;
        life.Reset();
        Assert.False(life.HoldsMount(key, mount.Id, false));
        Assert.Empty(host.Bodies);
        Assert.Single(host.Warnings);

        // Next world starts clean and spawns the waiting runaway fresh.
        host.ThrowOnDespawn = false;
        host.ThrowOnClearOffer = false;
        life.Tick(1);
        Assert.Single(host.Bodies);
        Assert.True(life.HoldsMount(key, mount.Id, false));
    }
}
