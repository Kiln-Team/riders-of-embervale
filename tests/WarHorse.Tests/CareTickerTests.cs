// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class CareTickerTests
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

    private sealed class FakeCareHost : ICareHost
    {
        public bool Ready { get; set; } = true;
        public HorseRules Rules { get; set; } = new();
        public bool IsNight { get; set; }
        public List<EntityId> Players { get; } = [];
        public Dictionary<EntityId, CharacterKey> Chars { get; } = [];
        public Dictionary<EntityId, List<TrackedMount>> Mounts { get; } = [];
        public PlaceBook Places { get; }
        public HashSet<Guid> LiveHomePlaces { get; } = [];
        public double? TroughFoodWorth { get; set; } = 1.0;
        public TaskCompletionSource<double?>? PendingMeal { get; set; }
        public int BagTakes { get; private set; }
        public double? BagFoodWorth { get; set; } = 1.0;
        public List<(EntityId Body, StayRestPhase Phase)> StayChanges { get; } = [];
        public List<(EntityId Body, bool IsDragon, StayRestPhase Phase)> StayEvents { get; } = [];
        public List<(EntityId Player, StableReply Reply)> Told { get; } = [];
        public List<(EntityId Player, Guid MountId, CareNeedKind Cause)> Runaways { get; } = [];

        public FakeCareHost(PlaceBook places) => Places = places;

        public IEnumerable<EntityId> InGamePlayers => Players;
        public CharacterKey CharacterOf(EntityId player) => Chars.GetValueOrDefault(player, CharacterKey.None);
        public IReadOnlyList<TrackedMount> MountsOf(EntityId player) => Mounts.GetValueOrDefault(player, []);
        public bool HasHomeBody(Guid placeId) => LiveHomePlaces.Contains(placeId);
        public bool CanTakeFeed(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods) => !trough.IsNone && TroughFoodWorth is not null;
        public Task<double?> TakeFeedFromTrough(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods) => PendingMeal?.Task ?? Task.FromResult(TroughFoodWorth);
        public Task<double?> TakeFeedFromPlayer(EntityId player, IReadOnlyList<(uint Item, double Worth)> foods) { BagTakes++; return Task.FromResult(BagFoodWorth); }
        public void SetStayRestPose(EntityId body, Mount? mount, bool isDragon, StayRestPhase phase, double? waterYaw = null)
        {
            StayChanges.Add((body, phase));
            StayEvents.Add((body, isDragon, phase));
        }
        public void PlayFedEffect(EntityId player, EntityId body, Mount? mount, bool isDragon) { }
        public void Tell(EntityId player, StableReply reply) => Told.Add((player, reply));
        public int Changes { get; private set; }
        public void NotifyChanged(EntityId player) => Changes++;
        public void OnRunawayDue(EntityId player, TrackedMount mount, CareNeedKind cause) => Runaways.Add((player, mount.Id, cause));
    }

    [Fact]
    public void CareOffLeavesNeedsUntouchedAndStayPosesProgressByTimeAndNight()
    {
        var ph = new StubPlaceHost();
        var alice = new EntityId(10);
        var aliceKey = new CharacterKey(1, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        ph.Chars[alice] = aliceKey;
        var host = new FakeCareHost(new PlaceBook(ph)) { Rules = new HorseRules { MountsNeedCare = false } };
        host.Players.Add(alice);
        host.Chars[alice] = aliceKey;

        var care = new CareRecord();
        var body = new EntityId(501);
        host.Mounts[alice] =
        [
            new TrackedMount(Guid.NewGuid(), aliceKey, false, WarHorse.Mounts.Default, Liveries.Default, "Star", care, null, body,
                IsDowned: false, IsRidden: false, IsGalloping: false, IsStaying: true, IsInCombat: false,
                new WorldPosition(0, 0, 0), BodyInWater: false, BodyBesideWater: false),
        ];

        var ticker = new CareTicker(host);
        // 60 s -> Resting (needs unchanged because MountsNeedCare is OFF!)
        ticker.Tick(65);
        Assert.Equal(1.0, care.Food);
        Assert.Equal(1.0, care.Water);
        Assert.Equal(1.0, care.Rested);
        Assert.Contains((body, StayRestPhase.Resting), host.StayChanges);

        // 5 minutes total -> Lying during day.
        ticker.Tick(250);
        Assert.Contains((body, StayRestPhase.Lying), host.StayChanges);
        Assert.True(ticker.IsStayResting(body));

        // Night -> Sleeping.
        host.IsNight = true;
        ticker.Tick(2);
        Assert.Contains((body, StayRestPhase.Sleeping), host.StayChanges);
    }

    [Fact]
    public void OutMountDrainsDrinksInWaterRecoversOffscreenAtHomeAndFiresTipsOnce()
    {
        var ph = new StubPlaceHost();
        var alice = new EntityId(10);
        var aliceKey = new CharacterKey(1, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        ph.Chars[alice] = aliceKey;
        var places = new PlaceBook(ph);
        var stall = places.OnPropJoined(new EntityId(101), StablePieceKind.Stall, new WorldPosition(10, 0, 10), 0)!;
        _ = places.OnPropJoined(new EntityId(102), StablePieceKind.FeedTrough, new WorldPosition(14, 0, 10), 0)!;
        _ = places.OnPropJoined(new EntityId(103), StablePieceKind.WaterTrough, new WorldPosition(12, 0, 14), 0)!;

        var outId = Guid.NewGuid();
        var homeId = Guid.NewGuid();
        places.Assign(alice, stall.Id, homeId, WarHorse.Mounts.Default, false, "Stabled", WarHorse.Mounts.Default.Coats[0].Key, null);

        var host = new FakeCareHost(places) { Rules = new HorseRules { MountsNeedCare = true } };
        host.Players.Add(alice);
        host.Chars[alice] = aliceKey;

        var outCare = new CareRecord { Food = 0.51, Water = 0.51, Rested = 0.51 };
        var homeCare = new CareRecord { Food = 0.40, Water = 0.40, Rested = 0.40 };

        host.Mounts[alice] =
        [
            new TrackedMount(outId, aliceKey, false, WarHorse.Mounts.Default, Liveries.Default, "Rider", outCare, null, new EntityId(501),
                false, true, true, false, false, new WorldPosition(500, 0, 500), false, false),
            new TrackedMount(homeId, aliceKey, false, WarHorse.Mounts.Default, Liveries.Default, "Stabled", homeCare, stall.Id, EntityId.None,
                false, false, false, false, false, null, false, false),
        ];

        var ticker = new CareTicker(host);
        // Step 200 seconds -> out mount drops below 50% on all 3 needs -> tips fire ONCE each; off-screen stabled mount recovers Rest, drinks from Water Trough, eats from Feed Trough!
        ticker.Tick(200);
        Assert.True(outCare.Food < 0.50 && outCare.Water < 0.50 && outCare.Rested < 0.50);
        Assert.Equal(1, host.Told.Count(t => t.Reply.Key == "care/tip-food"));
        Assert.Equal(1, host.Told.Count(t => t.Reply.Key == "care/tip-water"));
        Assert.Equal(1, host.Told.Count(t => t.Reply.Key == "care/tip-rest"));

        // Further ticks do NOT spam the tips again!
        ticker.Tick(200);
        Assert.Equal(1, host.Told.Count(t => t.Reply.Key == "care/tip-food"));

        // Off-screen stabled mount recovered Water, Rest upward, and ate from Feed Trough!
        Assert.True(homeCare.Water > 0.95);
        Assert.True(homeCare.Rested > 0.65);
        Assert.True(homeCare.Food > 0.60);

        // Stand in water -> refills out mount's Water!
        host.Mounts[alice][0] = host.Mounts[alice][0] with { BodyInWater = true };
        ticker.Tick(20);
        Assert.Equal(1.0, outCare.Water, 2);
    }

    [Fact]
    public async Task HandFeedingFillsSweetFoodMoreAndHandlesFullEmptyAndDragonMeat()
    {
        var ph = new StubPlaceHost();
        var alice = new EntityId(10);
        var aliceKey = new CharacterKey(1, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        ph.Chars[alice] = aliceKey;
        var host = new FakeCareHost(new PlaceBook(ph)) { Rules = new HorseRules { MountsNeedCare = true } };
        host.Chars[alice] = aliceKey;
        var ticker = new CareTicker(host);

        var horseCare = new CareRecord { Food = 0.40, Water = 1.0, Rested = 1.0 };
        var horse = new TrackedMount(Guid.NewGuid(), aliceKey, false, WarHorse.Mounts.Default, Liveries.Default, "Ember", horseCare, null, new EntityId(501),
            false, false, false, false, false, new WorldPosition(0, 0, 0), false, false);

        // Normal food (worth 1.0) -> +25% -> 65%
        host.BagFoodWorth = 1.0;
        var r1 = await ticker.FeedByHandAsync(alice, horse);
        Assert.True(r1.Ok);
        Assert.Equal("care/fed", r1.Key);
        Assert.Equal(0.65, horseCare.Food, 2);

        // Sweet food (worth 1.5) -> +37.5% -> 57.5%
        horseCare.Food = 0.20;
        host.BagFoodWorth = 1.5;
        var r2 = await ticker.FeedByHandAsync(alice, horse);
        Assert.True(r2.Ok);
        Assert.Equal(0.575, horseCare.Food, 3);

        // Already full -> care/full
        horseCare.Food = 1.0;
        var r3 = await ticker.FeedByHandAsync(alice, horse);
        Assert.Equal("care/full", r3.Key);

        // Dragon with no meat -> care/meat-needed
        var dragonCare = new CareRecord { Food = 0.30, Water = 1.0, Rested = 1.0 };
        var dragon = new TrackedMount(Guid.NewGuid(), aliceKey, true, null, DragonBook.Names[0], "Cinder", dragonCare, null, new EntityId(601),
            false, false, false, false, false, new WorldPosition(0, 0, 0), false, false);
        host.BagFoodWorth = null;
        var r4 = await ticker.FeedByHandAsync(alice, dragon);
        Assert.False(r4.Ok);
        Assert.Equal("care/meat-needed", r4.Key);

        host.BagFoodWorth = 1.0;
        var fed = await ticker.FeedByHandAsync(alice, dragon with { Name = null });
        Assert.Equal("care/fed", fed.Key);
        Assert.Equal(new TextKey("own-dragon/name"), fed.Args[0]);
        Assert.Equal("Your dragon has eaten, 55%.", fed.For(EntityId.None));
        Assert.Equal("Cinder", dragon.DisplayName);
        Assert.Equal(new TextKey("horse/yours"), (horse with { Name = null }).DisplayName);

        // Care off -> care/off
        host.Rules = new HorseRules { MountsNeedCare = false };
        var r5 = await ticker.FeedByHandAsync(alice, dragon);
        Assert.False(r5.Ok);
        Assert.Equal("care/off", r5.Key);
    }

    [Fact]
    public void StayOutsideNapsStandingInDeepArmorAndLiesDownInShallowOrBare()
    {
        var ph = new StubPlaceHost();
        var alice = new EntityId(10);
        var aliceKey = new CharacterKey(1, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        ph.Chars[alice] = aliceKey;
        var host = new FakeCareHost(new PlaceBook(ph));
        host.Players.Add(alice);
        host.Chars[alice] = aliceKey;
        var ticker = new CareTicker(host);

        var heavyBody = new EntityId(801);
        var lightBody = new EntityId(802);
        var heavy = new TrackedMount(Guid.NewGuid(), aliceKey, false, Mounts.Default, "bay", "Heavy", new CareRecord { Rested = 0.2 }, null, heavyBody, false, false, false, IsStaying: true, false, default, false, false, Armor: "l3");
        var light = new TrackedMount(Guid.NewGuid(), aliceKey, false, Mounts.Default, "bay", "Light", new CareRecord { Rested = 0.2 }, null, lightBody, false, false, false, IsStaying: true, false, default, false, false, Armor: "t4");
        host.Mounts[alice] = [heavy, light];

        // After 6 minutes during day: heavy armor stays Resting (standing nap) while shallow armor lies down!
        for (var i = 0; i < 360; i++) ticker.Tick(1.0);
        Assert.Equal(StayRestPhase.Resting, host.StayChanges.Last(s => s.Body == heavyBody).Phase);
        Assert.Equal(StayRestPhase.Lying, host.StayChanges.Last(s => s.Body == lightBody).Phase);
        Assert.True(heavy.Care.Rested > 0.2);

        // At night: heavy armor still naps standing; shallow armor sleeps lying down!
        host.IsNight = true;
        ticker.Tick(2.0);
        Assert.Equal(StayRestPhase.Resting, host.StayChanges.Last(s => s.Body == heavyBody).Phase);
        Assert.Equal(StayRestPhase.Sleeping, host.StayChanges.Last(s => s.Body == lightBody).Phase);
    }

    [Fact]
    public async Task OneMealAtATimeEvenWhenTheOwnerReturnsWhileTheTroughIsPaying()
    {
        var ph = new StubPlaceHost();
        var player = new EntityId(10);
        var owner = ph.Chars[player] = new CharacterKey(1, Guid.NewGuid());
        var host = new FakeCareHost(new PlaceBook(ph)) { PendingMeal = new() };
        host.Chars[player] = owner;
        host.Players.Add(player);
        var stall = host.Places.OnPropJoined(new(101), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        _ = host.Places.OnPropJoined(new(102), StablePieceKind.FeedTrough, new(14, 0, 10), 0);
        var care = new CareRecord { Food = 0.8 };
        var horse = new TrackedMount(Guid.NewGuid(), owner, false, Mounts.Default, Liveries.Default, null, care, stall.Id, EntityId.None,
            false, false, false, false, false, null, false, false);
        Assert.True(host.Places.Assign(player, stall.Id, horse.Id, Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        host.Mounts[player] = [horse];
        var ticker = new CareTicker(host);
        ticker.Tick(1);
        host.LiveHomePlaces.Add(stall.Id);
        var reply = await ticker.FeedByHandAsync(player, horse);
        host.PendingMeal.SetResult(1.0);
        Assert.Equal(0, host.BagTakes);
        Assert.Equal("horse/busy", reply.Key);
        Assert.Equal(1.0, care.Food);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StaleHandFeedDoesNotSpendOnAnotherCharactersOrRunawayMount(bool ranAway)
    {
        var host = new FakeCareHost(new PlaceBook(new StubPlaceHost()));
        var player = new EntityId(10);
        var owner = new CharacterKey(1, Guid.NewGuid());
        host.Chars[player] = ranAway ? owner : new CharacterKey(1, Guid.NewGuid());
        var care = new CareRecord { Food = 0.1, RanAway = ranAway ? new() : null };
        var horse = new TrackedMount(Guid.NewGuid(), owner, false, Mounts.Default, Liveries.Default, null, care, null, new(107),
            false, false, false, false, false, new(0, 0, 0), false, false);
        Assert.False((await new CareTicker(host).FeedByHandAsync(player, horse)).Ok);
        Assert.Equal(0, host.BagTakes);
    }

    [Fact]
    public void NormalHalfSecondStepsRefreshTheCardAndBothSwitchesOffStopStayPoses()
    {
        var host = new FakeCareHost(new PlaceBook(new StubPlaceHost()));
        var player = new EntityId(10);
        var owner = host.Chars[player] = new CharacterKey(1, Guid.NewGuid());
        host.Players.Add(player);
        var care = new CareRecord();
        var horse = new TrackedMount(Guid.NewGuid(), owner, false, Mounts.Default, Liveries.Default, null, care, null, new(501),
            false, false, false, true, false, new(0, 0, 0), false, false);
        host.Mounts[player] = [horse];
        var ticker = new CareTicker(host);
        for (var i = 0; i < 600; i++) ticker.Tick(0.5);
        Assert.True(ticker.IsStayResting(horse.LiveBody));
        Assert.InRange(host.Changes, 1, 20);
        var before = care.ToNeeds().Snapshot;
        host.Rules.MountsNeedCare = false;
        host.Rules.MountsLiveAtTheirPlace = false;
        ticker.Tick(1);
        Assert.False(ticker.IsStayResting(horse.LiveBody));
        Assert.Equal((horse.LiveBody, StayRestPhase.None), host.StayChanges.Last());
        Assert.Equal(before, care.ToNeeds().Snapshot);
    }

    [Fact]
    public void BothSettingsOffFromTheStartGiveNoNewStayPose()
    {
        var host = new FakeCareHost(new PlaceBook(new StubPlaceHost()));
        host.Rules.MountsNeedCare = host.Rules.MountsLiveAtTheirPlace = false;
        var player = new EntityId(10);
        var owner = host.Chars[player] = new CharacterKey(1, Guid.NewGuid());
        host.Players.Add(player);
        host.Mounts[player] = [new(Guid.NewGuid(), owner, false, Mounts.Default, Liveries.Default, null, new(), null, new(501),
            false, false, false, true, false, new(0, 0, 0), false, false)];
        var ticker = new CareTicker(host);
        for (var i = 0; i < 600; i++) ticker.Tick(0.5);
        Assert.Empty(host.StayChanges);
    }

    [Fact]
    public void GroundWaterDrinkingPlaysDrinkLowUnlessArmorClipsDeeply()
    {
        var host = new FakeCareHost(new PlaceBook(new StubPlaceHost()));
        var player = new EntityId(10);
        var owner = host.Chars[player] = new CharacterKey(1, Guid.NewGuid());
        host.Players.Add(player);

        var safeBody = new EntityId(701);
        var deepBody = new EntityId(702);
        var safeCare = new CareRecord { Water = 0.4 };
        var deepCare = new CareRecord { Water = 0.4 };
        host.Mounts[player] =
        [
            new(Guid.NewGuid(), owner, false, Mounts.Default, Liveries.Default, "Safe", safeCare, null, safeBody,
                false, false, false, false, false, new(0, 0, 0), BodyInWater: false, BodyBesideWater: true, Armor: "t1"),
            new(Guid.NewGuid(), owner, false, Mounts.Default, Liveries.Default, "Deep", deepCare, null, deepBody,
                false, false, false, false, false, new(0, 0, 0), BodyInWater: false, BodyBesideWater: true, Armor: "l3"),
        ];

        var ticker = new CareTicker(host);
        ticker.Tick(2.0);
        Assert.Contains((safeBody, StayRestPhase.DrinkingLow), host.StayChanges);
        Assert.DoesNotContain(host.StayChanges, s => s.Body == deepBody && s.Phase == StayRestPhase.DrinkingLow);
        Assert.True(safeCare.Water > 0.4 && deepCare.Water > 0.4);

        // LiveCare.StateIdOf resolves cooked care clips (and sit_watch fallback) and stays null for animals without them.
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("fox")!, "sit_watch"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("leopard")!, "sit_watch"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Default, "bed_sleep"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("pegasus")!, "bed_flat"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("leopard")!, "bed_sleep"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("fox")!, "bed_sleep"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("croc")!, "bed_sleep"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("turtle")!, "bed_sleep"));
        Assert.Null(LiveCare.StateIdOf(Mounts.Find("leopard")!, "nap"));
        Assert.Null(LiveCare.StateIdOf(Mounts.Find("croc")!, "nap"));
        Assert.Null(LiveCare.StateIdOf(Mounts.Find("turtle")!, "nap"));
        Assert.Null(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "nap"));
        Assert.Null(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "bed_drop"));
        Assert.Null(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "bed_wake"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "bed_sleep"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "drink"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "eat_trough"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("leopard")!, "bed_spin"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("leopard")!, "bed_knead"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("leopard")!, "bed_knead_down"));
        Assert.NotNull(LiveCare.StateIdOf(Mounts.Find("leopard")!, "bed_knead_low"));
        Assert.Equal(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "bed_down"), PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", "bed_down")));
        Assert.Equal(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "bed_rest"), PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", "lie")));
        Assert.Equal(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "bed_sleep"), PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", "lie")));
        Assert.Equal(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "bed_up"), PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", "get_up")));
        Assert.Equal(LiveCare.StateIdOf(Mounts.Find("scorpion")!, "bed_up_quick"), PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", "get_up")));
    }

    [Fact]
    public void ArmorDepthListsMatchArtHandoverAcrossAllAnimals()
    {
        var horse = Mounts.Default;
        var pegasus = Mounts.Find("pegasus")!;
        var leopard = Mounts.Find("leopard")!;
        var fox = Mounts.Find("fox")!;
        var croc = Mounts.Find("croc")!;
        var turtle = Mounts.Find("turtle")!;
        var scorpion = Mounts.Find("scorpion")!;

        // Horse: l1, t1, t4 (and colors) shallow; l3 deep_low_drink
        Assert.True(Armour.CanLieDownIn(horse, null) && Armour.CanLieDownIn(horse, "l1") && Armour.CanLieDownIn(horse, "t1") && Armour.CanLieDownIn(horse, "t4") && Armour.CanLieDownIn(horse, "t4-gilded"));
        Assert.False(Armour.CanLieDownIn(horse, "l2") || Armour.CanLieDownIn(horse, "l3") || Armour.CanLieDownIn(horse, "t7"));
        Assert.False(Armour.CanDrinkLowIn(horse, "l3"));
        Assert.True(Armour.CanDrinkLowIn(horse, "t1"));

        // Pegasus: l1, l2, t1 shallow; l3 deep_low_drink
        Assert.True(Armour.CanLieDownIn(pegasus, "l1") && Armour.CanLieDownIn(pegasus, "l2") && Armour.CanLieDownIn(pegasus, "t1"));
        Assert.False(Armour.CanLieDownIn(pegasus, "t4") || Armour.CanLieDownIn(pegasus, "l3"));
        Assert.False(Armour.CanDrinkLowIn(pegasus, "l3"));

        // Leopard & Crocodile: l2, t1, t4 shallow; no deep_low_drink
        foreach (var m in new[] { leopard, croc })
        {
            Assert.True(Armour.CanLieDownIn(m, "l2") && Armour.CanLieDownIn(m, "t1") && Armour.CanLieDownIn(m, "t4"));
            Assert.True(Armour.CanDrinkLowIn(m, "l2") && Armour.CanDrinkLowIn(m, "t1") && Armour.CanDrinkLowIn(m, "t4"));
        }

        // Turtle: l2, t4 shallow; t1 is 12 cm -> not shallow; no deep_low_drink
        Assert.True(Armour.CanLieDownIn(turtle, "l2") && Armour.CanLieDownIn(turtle, "t4") && Armour.CanLieDownIn(turtle, null));
        Assert.False(Armour.CanLieDownIn(turtle, "t1"));
        Assert.True(Armour.CanDrinkLowIn(turtle, "t1"));

        // Fox & Scorpion: no armor shallow (bare/saddle only); no deep_low_drink
        foreach (var m in new[] { fox, scorpion })
        {
            Assert.True(Armour.CanLieDownIn(m, null));
            Assert.False(Armour.CanLieDownIn(m, "l2") || Armour.CanLieDownIn(m, "t1") || Armour.CanLieDownIn(m, "t4"));
            Assert.True(Armour.CanDrinkLowIn(m, "l2") && Armour.CanDrinkLowIn(m, "t1") && Armour.CanDrinkLowIn(m, "t4"));
        }

        // Dragon: night shallow; no deep_low_drink
        Assert.True(DragonArmor.CanLieDownIn(null) && DragonArmor.CanLieDownIn(DragonArmor.Key));
        Assert.False(DragonArmor.CanLieDownIn("other"));
        Assert.True(DragonArmor.CanDrinkLowIn(DragonArmor.Key));
    }

    [Fact]
    public void StayUsesBothConfiguredDelays()
    {
        var host = new FakeCareHost(new PlaceBook(new StubPlaceHost()));
        var player = new EntityId(10);
        var key = new CharacterKey(1, Guid.NewGuid());
        host.Players.Add(player);
        host.Chars[player] = key;
        host.Rules = new HorseRules(new HorseSettings { Care = System.Text.Json.JsonSerializer.Deserialize<CareSettings>(
            """{"StayRestSeconds":20,"StayLieMinutes":2}""")! });
        var body = new EntityId(501);
        host.Mounts[player] = [new TrackedMount(Guid.NewGuid(), key, false, Mounts.Default, Liveries.Default,
            "A", new(), null, body, false, false, false, true, false, default, false, false)];
        var ticker = new CareTicker(host);
        ticker.Tick(20);
        Assert.Contains((body, StayRestPhase.Resting), host.StayChanges);
        ticker.Tick(100);
        Assert.Contains((body, StayRestPhase.Lying), host.StayChanges);
    }

    [Fact]
    public void AReusedBodyDoesNotInheritThePreviousMountsStayTime()
    {
        var host = new FakeCareHost(new PlaceBook(new StubPlaceHost()));
        var player = new EntityId(10);
        var owner = host.Chars[player] = new CharacterKey(1, Guid.NewGuid());
        host.Players.Add(player);
        var body = new EntityId(77);
        var first = new TrackedMount(Guid.NewGuid(), owner, false, Mounts.Default, Liveries.Default, null,
            new(), null, body, false, false, false, true, false, default, false, false);
        host.Mounts[player] = [first];
        var ticker = new CareTicker(host);
        ticker.Tick(301);
        Assert.True(ticker.IsStayResting(body));
        host.Mounts[player] = [first with { Id = Guid.NewGuid(), Care = new() }];
        ticker.Tick(1);
        Assert.False(ticker.IsStayResting(body));
    }

    [Fact]
    public void DragonBesideOpenWaterWithinHerStandDistanceTriggersAndClearsLowDrinking()
    {
        // LiveCare.FindWaterAround finds open water at her game-scaled stand distance (6.55 * MadeAt = 4.9125 m, beyond quadruped 2.5 m reach).
        static double? RiverEast(WorldPosition at) => at.X >= 4.5 ? 0.5 : 0.0;
        Assert.Null(LiveCare.FindWaterAround(new(0, 0, 0), 2.5, RiverEast));
        var found = LiveCare.FindWaterAround(new(0, 0, 0), DragonHome.DrinkLowStand, RiverEast);
        Assert.NotNull(found);
        Assert.True(found!.Value.X >= 4.5);
        Assert.Null(LiveCare.FindWaterAround(new(0, 0, 0), DragonHome.DrinkLowStand, at => at.X >= 6.0 ? 0.5 : 0.0));

        // CareTicker fires SetStayRestPose with isDragon: true when drinking beside water and clears with isDragon: true when full or gone.
        var host = new FakeCareHost(new PlaceBook(new StubPlaceHost()));
        var player = new EntityId(10);
        var owner = host.Chars[player] = new CharacterKey(1, Guid.NewGuid());
        host.Players.Add(player);

        var body = new EntityId(909);
        var care = new CareRecord { Water = 0.4 };
        var dragon = new TrackedMount(Guid.NewGuid(), owner, IsDragon: true, Mount: null, Coat: DragonBook.Names[0], Name: "Ember",
            Care: care, HomePlace: null, LiveBody: body, IsDowned: false, IsRidden: false, IsGalloping: false,
            IsStaying: false, IsInCombat: false, BodyPosition: new(0, 0, 0), BodyInWater: false, BodyBesideWater: true, Armor: DragonArmor.Key);
        host.Mounts[player] = [dragon];

        var ticker = new CareTicker(host);
        ticker.Tick(1.0);
        Assert.Contains((body, true, StayRestPhase.DrinkingLow), host.StayEvents);
        Assert.True(care.Water <= 0.4); // Still getting up or turning. Her muzzle is dry.
        host.Mounts[player][0] = dragon with { DrinkingLow = true };
        ticker.Tick(1.0);
        Assert.True(care.Water > 0.4);
        care.Water = 0.999;
        ticker.Tick(1.0);
        Assert.Equal(1.0, care.Water);

        // Drinking until full clears DrinkingLow cleanly with isDragon: true.
        care.Water = 0.4;
        for (var i = 0; i < 20; i++) ticker.Tick(1.0);
        Assert.Equal(1.0, care.Water, 3);
        Assert.Equal((body, true, StayRestPhase.None), host.StayEvents[^1]);

        // Departing mid-drink also clears with isDragon: true.
        care.Water = 0.3;
        host.Mounts[player][0] = dragon;
        ticker.Tick(1.0);
        Assert.Equal((body, true, StayRestPhase.DrinkingLow), host.StayEvents[^1]);
        host.Mounts[player] = [];
        ticker.Tick(1.0);
        Assert.Equal((body, true, StayRestPhase.None), host.StayEvents[^1]);
    }

    [Theory]
    [InlineData(0.6)]
    [InlineData(1.0)]
    [InlineData(1.2)]
    public void DrinkLowUsesTheInnerShoreAtEverySizeAndNeverThroughAWall(double size)
    {
        var reach = 6.55 * 0.75 * size;
        var calls = 0;
        double? Creek(WorldPosition p)
        {
            calls++;
            return Math.Abs(p.X - 0.45 * reach) < 0.01 && Math.Abs(p.Z) < 0.01 ? 0.3 : 0;
        }
        var wet = LiveCare.FindWaterAround(default, reach, Creek, (_, _) => Probe.Yes, size);
        Assert.NotNull(wet);
        Assert.Equal(0.45 * reach, wet.Value.X, 5);
        Assert.Equal(17, calls);
        calls = 0;
        Assert.Null(LiveCare.FindWaterAround(default, reach, Creek, (_, _) => Probe.No, size));
        Assert.Equal(24, calls);
        Assert.Null(LiveCare.FindWaterAround(default, reach, p => p.X > reach ? 0.3 : 0, (_, _) => Probe.Yes, size));
    }
}
