// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class PlaceBookTests
{
    private sealed class FakePlaceHost : IPlaceHost
    {
        public bool Ready { get; set; } = true;
        public bool BasesReady { get; set; } = true;
        public HorseRules Rules { get; set; } = new();
        public StablePlacesRecord Record { get; set; } = new();
        public Func<EntityId, WorldPosition, bool> CanBuild { get; set; } = static (_, _) => true;
        public Func<WorldPosition, (Guid BaseId, string Name)?> BaseLookup { get; set; } = static _ => (s_base1, "Home");
        public Func<WorldPosition, bool?> RoofLookup { get; set; } = static _ => false;
        public Func<WorldPosition, WorldPosition, IReadOnlyList<ObservedProp>?> PropScan { get; set; } = static (_, _) => [];
        public List<(Guid BaseId, string Name, WorldPosition Min, WorldPosition Max)> Bases { get; } = [];
        public List<WorldPosition> Players { get; } = [];
        public Dictionary<EntityId, CharacterKey> Characters { get; } = [];
        public Dictionary<(CharacterKey Owner, Guid MountId, bool IsDragon), Guid?> MountPlaces { get; } = [];
        public List<(EntityId Player, StableReply Reply)> Told { get; } = [];
        public List<(EntityId Player, Guid PlaceId)> OpenedUi { get; } = [];
        public List<EntityId> PromptsUpdated { get; } = [];
        public List<EntityId> PromptsRemoved { get; } = [];
        public List<CharacterKey> ChangedOwners { get; } = [];
        public int RoofQueries { get; private set; }

        public static readonly Guid s_base1 = Guid.Parse("11111111-1111-1111-1111-111111111111");
        public static readonly Guid s_base2 = Guid.Parse("22222222-2222-2222-2222-222222222222");

        public StablePlacesRecord? Load() => Record;
        public bool MayUseBase(EntityId player, WorldPosition at) => CanBuild(player, at);
        public (Guid BaseId, string Name)? BaseAt(WorldPosition at) => BaseLookup(at);
        public bool? HasRoofOver(WorldPosition at) { RoofQueries++; return RoofLookup(at); }
        public IReadOnlyList<ObservedProp>? PropsIn(WorldPosition min, WorldPosition max) => PropScan(min, max);
        /// <summary>So many steps a large box takes; 0: it is answered at once.</summary>
        public int LooksFor { get; set; }
        public List<(WorldPosition Min, WorldPosition Max)> LookedThrough { get; } = [];
        public bool Looks { get; private set; }
        private int _left = -1;
        public IReadOnlyList<ObservedProp>? PropsRound(WorldPosition min, WorldPosition max)
        {
            if (_left < 0 || LookedThrough[^1] != (min, max))
            {
                LookedThrough.Add((min, max));
                _left = LooksFor;
            }
            Looks = _left-- > 0;
            return Looks ? null : PropScan(min, max);
        }
        public IReadOnlyList<(Guid BaseId, string Name, WorldPosition Min, WorldPosition Max)> AllBases() => Bases;
        public IReadOnlyList<WorldPosition> PlayerPositions() => Players;
        public CharacterKey CharacterOf(EntityId player) => Characters.GetValueOrDefault(player, CharacterKey.None);
        public EntityId PlayerOf(CharacterKey character) => Characters.FirstOrDefault(kv => kv.Value == character).Key;
        public void ClearHorsePlace(CharacterKey owner, Guid mountId, bool isDragon) => MountPlaces[(owner, mountId, isDragon)] = null;
        public void SetHorsePlace(CharacterKey owner, Guid mountId, bool isDragon, Guid? placeId) => MountPlaces[(owner, mountId, isDragon)] = placeId;
        public void UpdatePlacePrompt(PlaceEntry place) => PromptsUpdated.Add(place.LiveEntity);
        public void RemovePlacePrompt(EntityId entity) => PromptsRemoved.Add(entity);
        public void OpenPlacesFor(EntityId player, Guid placeId) => OpenedUi.Add((player, placeId));
        public void Tell(EntityId player, StableReply reply) => Told.Add((player, reply));
        public void NotifyChanged(CharacterKey owner) => ChangedOwners.Add(owner);
        public void Warn(string message) { }
        public Func<CharacterKey, Guid, StableReply?> Away { get; set; } = static (_, _) => null;
        public StableReply? WhyAway(CharacterKey owner, Guid mountId) => Away(owner, mountId);
    }

    private static (FakePlaceHost Host, PlaceBook Book, EntityId Alice, CharacterKey AliceKey, EntityId Bob, CharacterKey BobKey) MakeWorld()
    {
        var host = new FakePlaceHost();
        var alice = new EntityId(101);
        var bob = new EntityId(102);
        var aliceKey = new CharacterKey(1, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        var bobKey = new CharacterKey(2, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"));
        host.Characters[alice] = aliceKey;
        host.Characters[bob] = bobKey;
        return (host, new PlaceBook(host), alice, aliceKey, bob, bobKey);
    }

    [Fact]
    public void PropJoinCreatesAndReloadMatchesSavedPlace()
    {
        var (host, book, _, _, _, _) = MakeWorld();
        var pos = new WorldPosition(100, 10, 200);
        var first = book.OnPropJoined(new EntityId(501), StablePieceKind.StrawBed, pos, 45f)!;
        Assert.NotNull(first);
        Assert.Single(host.Record.Places);
        Assert.Equal(first.Id, host.Record.Places[0].Id);

        // Simulate server restart: new PlaceBook reading the same saved WorldData.
        var reloaded = new PlaceBook(host);
        var second = reloaded.OnPropJoined(new EntityId(901), StablePieceKind.StrawBed, new WorldPosition(100.1, 10, 200.1), 45f)!;
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(new EntityId(901), second.LiveEntity);
        Assert.Single(host.Record.Places);
    }

    /// <summary>A base is looked through beside the step: the book asks for the same one until the answer is there, then for the next, and never for two at once.</summary>
    [Fact]
    public void BasesAreLookedThroughOneAfterTheOtherWhileTheStepsGoOn()
    {
        var (host, book, _, _, _, _) = MakeWorld();
        WorldPosition bed = new(10, 0, 10), stall = new(110, 0, 10);
        host.Bases.Add((FakePlaceHost.s_base1, "Home", new(0, -20, 0), new(40, 20, 40)));
        host.Bases.Add((FakePlaceHost.s_base2, "Camp", new(90, -20, 0), new(130, 20, 40)));
        host.Players.Add(new(65, 0, 20));
        host.LooksFor = 3;
        host.PropScan = (min, max) =>
        [
            .. new ObservedProp[] { new(new(501), StablePieceKind.StrawBed, bed, 0), new(new(502), StablePieceKind.Stall, stall, 0) }
                .Where(p => StableProps.Holds(min, max, p.Position)),
        ];
        for (var i = 0; i < 3; i++)
        {
            book.Tick(0.02);
            Assert.Null(book.FindByEntity(new(501)));
        }
        book.Tick(0.02);
        Assert.NotNull(book.FindByEntity(new(501)));
        Assert.Equal(2, host.LookedThrough.Count);  // the next one was asked for in the same step
        for (var i = 0; i < 3; i++) book.Tick(0.02);
        Assert.NotNull(book.FindByEntity(new(502)));
        Assert.Equal([(host.Bases[0].Min, host.Bases[0].Max), (host.Bases[1].Min, host.Bases[1].Max)], host.LookedThrough);
    }

    /// <summary>The surroundings of a player stay the box they were when the search began, wherever they have gone since.</summary>
    [Fact]
    public void TheSurroundingsOfAPlayerAreAskedForAsTheyWereWhenTheSearchBegan()
    {
        var (host, book, _, _, _, _) = MakeWorld();
        host.Bases.Add((FakePlaceHost.s_base1, "Home", new(0, -20, 0), new(40, 20, 40)));
        host.Players.Add(new(20, 0, 20));
        book.Tick(0.02);
        host.LooksFor = 2;
        host.LookedThrough.Clear();
        WorldPosition late = new(25, 0, 25);
        host.PropScan = (_, _) => [new(new(601), StablePieceKind.FeedTrough, late, 0)];
        book.Tick(PlaceBook.BaseScanEvery);
        host.Players[0] = new(500, 0, 500);
        book.Tick(0.02);
        Assert.Null(book.FindByEntity(new(601)));
        book.Tick(0.02);
        Assert.NotNull(book.FindByEntity(new(601)));
        Assert.Equal((new WorldPosition(2, -18, 2), new WorldPosition(38, 18, 38)), Assert.Single(host.LookedThrough));
    }

    /// <summary>A base that changes while it is looked through is looked through again as it is now.</summary>
    [Fact]
    public void ABaseThatChangesMeanwhileIsLookedThroughAnew()
    {
        var (host, book, _, _, _, _) = MakeWorld();
        host.Bases.Add((FakePlaceHost.s_base1, "Home", new(0, -20, 0), new(40, 20, 40)));
        host.Players.Add(new(20, 0, 20));
        host.LooksFor = 5;
        book.Tick(0.02);
        host.Bases[0] = (FakePlaceHost.s_base1, "Home", new(0, -20, 0), new(80, 20, 40));
        book.OnBasesChanged();
        book.Tick(PlaceBook.BaseScanEvery);
        Assert.Equal((new WorldPosition(0, -20, 0), new WorldPosition(80, 20, 40)), host.LookedThrough[^1]);
    }

    [Fact]
    public void RoostAssignmentWanderingAndRemovalNameTheDragon()
    {
        var (host, book, alice, _, _, _) = MakeWorld();
        var roost = book.OnPropJoined(new(504), StablePieceKind.Roost, new(20, 0, 10), 0)!;
        var id = Guid.NewGuid();
        var given = book.Assign(alice, roost.Id, id, null, true, null, DragonBook.Names[0], null);
        Assert.Equal("place/given", given.Key);
        Assert.Equal(new TextKey("own-dragon/name"), given.Args[0]);
        Assert.Equal(new TextKey("own-dragon/name"), book.SetWanders(alice, id, true, true).Args[0]);
        host.Players.Add(roost.Position);
        book.OnPropLeft(roost.LiveEntity);
        book.Tick(PlaceBook.TeardownVerifySeconds + 0.1);
        var lost = Assert.Single(host.Told, t => t.Reply.Key == "place/lost");
        Assert.Equal(new TextKey("own-dragon/name"), Assert.Single(lost.Reply.Args));
    }

    /// <summary>Its pack isn't there: the bed stays its own, its owner reads why, and of one without a name that it is a mount, not a horse.</summary>
    [Fact]
    public void TheBedOfARestingMountStaysItsOwnAndSaysWhy()
    {
        using var folders = new ContentPackTests(TestContext.Current.TestOutputHelper!);
        var pack = folders.Make("dusk", 6);
        var (host, book, alice, aliceKey, _, _) = MakeWorld();
        var bed = book.OnPropJoined(new(501), StablePieceKind.WideStrawBed, new(10, 0, 10), 0)!;
        var id = Guid.NewGuid();
        using (Mounts.Install([pack], Assert.Fail))
            Assert.True(book.Assign(alice, bed.Id, id, Mounts.Find("dusk"), false, null, "dusk-red", null).Ok);
        host.Away = (owner, mount) => (owner, mount) == (aliceKey, id) ? StableReply.No("stable/pack", pack.Name) : null;
        Assert.Equal("stable/pack", book.Unassign(alice, bed.Id).Key);
        Assert.Equal("stable/pack", book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, null).Key);
        Assert.Equal(id, bed.MountId);

        host.Players.Add(bed.Position);
        book.OnPropLeft(bed.LiveEntity);
        book.Tick(PlaceBook.TeardownVerifySeconds + 0.1);
        var lost = Assert.Single(host.Told, t => t.Reply.Key == "place/lost");
        Assert.Equal(new TextKey("any:horse/yours"), Assert.Single(lost.Reply.Args));
    }

    [Fact]
    public void AssignEnforcesMountSizeRoostPermissionsAndOneToOne()
    {
        var (host, book, alice, aliceKey, bob, _) = MakeWorld();
        var smallBed = book.OnPropJoined(new EntityId(501), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        var wideBed = book.OnPropJoined(new EntityId(502), StablePieceKind.WideStrawBed, new WorldPosition(15, 0, 10), 0)!;
        var stall = book.OnPropJoined(new EntityId(503), StablePieceKind.Stall, new WorldPosition(20, 0, 10), 0)!;
        var roost = book.OnPropJoined(new EntityId(504), StablePieceKind.Roost, new WorldPosition(30, 0, 10), 0)!;

        var horse = Mounts.All.First(m => !StableBlocks.IsWide(m));
        var wide = Mounts.All.First(StableBlocks.IsWide);
        var horse1 = Guid.NewGuid();
        var horse2 = Guid.NewGuid();
        var wideId = Guid.NewGuid();
        var dragonId = Guid.NewGuid();

        // Wide mount cannot use narrow straw bed OR stall (3.6 x 4.8 m free inside); fits wide straw bed.
        var tooSmall = book.Assign(alice, smallBed.Id, wideId, wide, isDragon: false, "Snapper", wide.Coats[0].Key, null);
        Assert.False(tooSmall.Ok);
        Assert.Equal("place/too-small", tooSmall.Key);
        var tooSmallStall = book.Assign(alice, stall.Id, wideId, wide, isDragon: false, "Snapper", wide.Coats[0].Key, null);
        Assert.False(tooSmallStall.Ok);
        Assert.Equal("place/too-small", tooSmallStall.Key);

        Assert.True(book.Assign(alice, wideBed.Id, wideId, wide, isDragon: false, "Snapper", wide.Coats[0].Key, null).Ok);
        Assert.Equal(wideBed.Id, host.MountPlaces[(aliceKey, wideId, false)]);

        // Dragon only fits roost; regular mount refused on roost.
        Assert.Equal("place/needs-roost", book.Assign(alice, stall.Id, dragonId, null, isDragon: true, "Ember", "red", null).Key);
        Assert.Equal("place/roost-only", book.Assign(alice, roost.Id, horse1, horse, isDragon: false, "Star", horse.Coats[0].Key, null).Key);
        Assert.True(book.Assign(alice, roost.Id, dragonId, null, isDragon: true, "Ember", "red", null).Ok);

        // Regular mount on small bed, then moved to stall -> small bed is vacated (strict 1-to-1).
        Assert.True(book.Assign(alice, smallBed.Id, horse1, horse, isDragon: false, "Star", horse.Coats[0].Key, null).Ok);
        Assert.True(smallBed.IsAssigned);
        Assert.True(book.Assign(alice, stall.Id, horse1, horse, isDragon: false, "Star", horse.Coats[0].Key, null).Ok);
        Assert.False(smallBed.IsAssigned);
        Assert.Equal(horse1, stall.MountId);

        // Assigning second mount of same owner to stall clears horse1's link.
        Assert.True(book.Assign(alice, stall.Id, horse2, horse, isDragon: false, "Comet", horse.Coats[0].Key, null).Ok);
        Assert.Null(host.MountPlaces[(aliceKey, horse1, false)]);
        Assert.Equal(stall.Id, host.MountPlaces[(aliceKey, horse2, false)]);

        // Bob cannot steal Alice's stall, nor unassign it.
        var stolen = book.Assign(bob, stall.Id, Guid.NewGuid(), horse, isDragon: false, "Thief", horse.Coats[0].Key, null);
        Assert.False(stolen.Ok);
        Assert.Equal("place/taken", stolen.Key);
        Assert.Equal("place/taken", book.Unassign(bob, stall.Id).Key);

        // Permission check blocks player who cannot build in base.
        host.CanBuild = (p, _) => p != bob;
        Assert.Equal("place/no-permission", book.Assign(bob, smallBed.Id, Guid.NewGuid(), horse, isDragon: false, "Guest", horse.Coats[0].Key, null).Key);

        // Owner unassigns stall -> empty and horse link cleared.
        Assert.True(book.Unassign(alice, stall.Id).Ok);
        Assert.False(stall.IsAssigned);
        Assert.Null(host.MountPlaces[(aliceKey, horse2, false)]);
    }

    [Fact]
    public void ReleaseMountAndSyncMountKeepPlaceConsistent()
    {
        var (host, book, alice, aliceKey, _, _) = MakeWorld();
        var bed = book.OnPropJoined(new EntityId(501), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        var horse = Mounts.Default;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, id, horse, false, "Dawn", horse.Coats[0].Key, null).Ok);

        book.SyncMount(aliceKey, id, false, "Dusk", horse.Coats[0].Key, "t2");
        Assert.Equal("Dusk", bed.Record.MountName);
        Assert.Equal("t2", bed.Record.MountArmor);

        book.ReleaseMount(aliceKey, id, false);
        Assert.False(bed.IsAssigned);
        Assert.Null(book.PlaceOf(aliceKey, id, false));
    }

    [Fact]
    public void ChunkUnloadPreservesPlaceWhileNearbyTeardownRemovesAndNotifies()
    {
        var (host, book, alice, aliceKey, _, _) = MakeWorld();
        var bed = book.OnPropJoined(new EntityId(501), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, id, Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, null).Ok);

        // No player nearby -> chunk unload, place survives!
        host.Players.Clear();
        book.OnPropLeft(new EntityId(501));
        book.Tick(5.0);
        Assert.NotNull(book.Find(bed.Id));

        // Re-streams in.
        book.OnPropJoined(new EntityId(502), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0);

        // Player nearby, but Build.Props unavailable (returns null) -> does NOT falsely delete!
        host.Players.Add(new WorldPosition(12, 0, 12));
        host.PropScan = static (_, _) => null;
        book.OnPropLeft(new EntityId(502));
        book.Tick(PlaceBook.TeardownVerifySeconds + 0.1);
        Assert.NotNull(book.Find(bed.Id));

        // Re-streams, then genuinely torn down with player nearby -> removed, horse unlinked, owner told.
        book.OnPropJoined(new EntityId(503), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0);
        host.PropScan = static (_, _) => [];
        PlaceEntry? lost = null;
        book.PlaceLost += p => lost = p;
        book.OnPropLeft(new EntityId(503));
        book.Tick(PlaceBook.TeardownVerifySeconds + 0.1);
        Assert.Null(book.Find(bed.Id));
        Assert.NotNull(lost);
        Assert.Null(host.MountPlaces[(aliceKey, id, false)]);
        Assert.Contains(host.Told, t => t.Player == alice && t.Reply.Key == "place/lost");
    }

    [Fact]
    public void BaseRemovedMergedAndSplitHandlePlacesWithoutLossOrCrash()
    {
        var (host, book, alice, aliceKey, _, _) = MakeWorld();
        var bed1 = book.OnPropJoined(new EntityId(501), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        var bed2 = book.OnPropJoined(new EntityId(502), StablePieceKind.Stall, new WorldPosition(50, 0, 50), 0)!;
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed1.Id, id1, Mounts.Default, false, "A", Mounts.Default.Coats[0].Key, null).Ok);
        Assert.True(book.Assign(alice, bed2.Id, id2, Mounts.Default, false, "B", Mounts.Default.Coats[0].Key, null).Ok);

        // Base split: same OldId maps to two NewIds -> must NOT throw, and each bed re-anchors via BaseAt!
        var splitA = Guid.NewGuid();
        var splitB = Guid.NewGuid();
        host.BaseLookup = pos => pos.X < 30 ? (splitA, "West") : (splitB, "East");
        book.OnBasesChanged();
        Assert.Equal(splitA, bed1.BaseId);
        Assert.Equal("West", bed1.BaseName);
        Assert.Equal(splitB, bed2.BaseId);
        Assert.Equal("East", bed2.BaseName);

        // Removing splitA when no other base covers bed1 removes bed1, leaves bed2 intact.
        host.BaseLookup = pos => pos.X < 30 ? null : (splitB, "East");
        book.OnBasesChanged();
        Assert.Null(book.Find(bed1.Id));
        Assert.Null(host.MountPlaces[(aliceKey, id1, false)]);
        Assert.NotNull(book.Find(bed2.Id));
    }

    [Fact]
    public void ReconcileBaseHandlesBackupRestoreAndMissingProps()
    {
        var (host, book, alice, aliceKey, _, _) = MakeWorld();
        var kept = book.OnPropJoined(new EntityId(501), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        var gone = book.OnPropJoined(new EntityId(502), StablePieceKind.StrawBed, new WorldPosition(12, 0, 10), 0)!;
        var horseGone = Guid.NewGuid();
        Assert.True(book.Assign(alice, gone.Id, horseGone, Mounts.Default, false, "Old", Mounts.Default.Coats[0].Key, null).Ok);

        // Base loaded after backup restore: kept still exists, gone disappeared, a new stall appeared.
        host.Players.Add(gone.Position);
        book.ReconcileBase(FakePlaceHost.s_base1, "Home", new WorldPosition(0, -10, 0), new WorldPosition(40, 40, 40),
        [
            new ObservedProp(new EntityId(601), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0),
            new ObservedProp(new EntityId(602), StablePieceKind.Stall, new WorldPosition(18, 0, 10), 90),
        ]);

        book.Tick(PlaceBook.TeardownVerifySeconds);
        Assert.NotNull(book.Find(kept.Id));
        Assert.Null(book.Find(gone.Id));
        Assert.Null(host.MountPlaces[(aliceKey, horseGone, false)]);
        Assert.Equal(2, book.Count);
    }

    [Fact]
    public void ReconcileOwnerHealsCrashBetweenWorldSaveAndCharacterSave()
    {
        var (host, book, alice, aliceKey, _, _) = MakeWorld();
        var bed1 = book.OnPropJoined(new EntityId(501), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        var bed2 = book.OnPropJoined(new EntityId(502), StablePieceKind.Stall, new WorldPosition(15, 0, 10), 0)!;
        var h1 = Guid.NewGuid();
        var h2 = Guid.NewGuid();
        var hFreed = Guid.NewGuid();

        Assert.True(book.Assign(alice, bed1.Id, h1, Mounts.Default, false, "One", Mounts.Default.Coats[0].Key, null).Ok);
        Assert.True(book.Assign(alice, bed2.Id, hFreed, Mounts.Default, false, "Gone", Mounts.Default.Coats[0].Key, null).Ok);

        // Character save says:
        // - h1 has HomePlace = null (character save lagged behind world save) -> should be restored to bed1.Id
        // - h2 has HomePlace = nonexistent Guid (bed was torn down while offline) -> should be cleared to null
        // - hFreed is no longer in character's horses -> bed2 should be vacated!
        book.ReconcileHorses(aliceKey,
        [
            (h1, null, "OneRenamed", Mounts.Default.Coats[0].Key, "t1"),
            (h2, Guid.NewGuid(), "Two", Mounts.Default.Coats[0].Key, null),
        ]);

        Assert.Equal(bed1.Id, host.MountPlaces[(aliceKey, h1, false)]);
        Assert.Equal("OneRenamed", bed1.Record.MountName);
        Assert.Equal("t1", bed1.Record.MountArmor);
        Assert.Null(host.MountPlaces[(aliceKey, h2, false)]);
        Assert.False(bed2.IsAssigned);
    }

    [Fact]
    public void PromptPermissionsAndRoofChecksAndSpatialScaling()
    {
        var (host, book, alice, _, bob, _) = MakeWorld();
        host.RoofLookup = pos => pos.X < 50;

        // Place 300 beds scattered across 30 km, plus 2 beds and 2 troughs near origin.
        var nearBed = book.OnPropJoined(new EntityId(1001), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        var nearStall = book.OnPropJoined(new EntityId(1002), StablePieceKind.Stall, new WorldPosition(14, 0, 10), 0)!;
        var nearFeed = book.OnPropJoined(new EntityId(1003), StablePieceKind.FeedTrough, new WorldPosition(18, 0, 10), 0)!;
        var nearWater = book.OnPropJoined(new EntityId(1004), StablePieceKind.WaterTrough, new WorldPosition(12, 0, 16), 0)!;
        _ = book.OnPropJoined(new EntityId(1005), StablePieceKind.FeedTrough, new WorldPosition(40, 0, 10), 0)!;

        for (var i = 0; i < 300; i++)
            book.OnPropJoined(new EntityId((uint)(2000 + i)), StablePieceKind.StrawBed, new WorldPosition(500 + i * 100, 0, 500), 0);

        Assert.True(nearBed.Sheltered);
        Assert.True(nearStall.Sheltered);
        var (feeds, waters) = book.TroughsNear(nearBed, CareNumbers.DefaultTroughReachMeters);
        Assert.Single(feeds);
        Assert.Equal(nearFeed.Id, feeds[0].Id);
        Assert.Single(waters);
        Assert.Equal(nearWater.Id, waters[0].Id);

        // Prompt checks: Alice can open empty bed, then claims it; Bob gets refused.
        book.OnPromptPressed(alice, nearBed.LiveEntity);
        Assert.Contains((alice, nearBed.Id), host.OpenedUi);
        Assert.True(book.Assign(alice, nearBed.Id, Guid.NewGuid(), Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, null).Ok);
        book.OnPromptPressed(bob, nearBed.LiveEntity);
        Assert.Contains(host.Told, t => t.Player == bob && t.Reply.Key == "place/taken");

        // Tick with one player near origin: roof recheck must ONLY inspect the 1 nearby unsheltered-capable bed, NOT the 300 distant beds!
        host.Players.Add(new WorldPosition(10, 0, 10));
        var queriesBefore = host.RoofQueries;
        book.Tick(PlaceBook.RoofRecheckSeconds + 1.0);
        Assert.Equal(1, host.RoofQueries - queriesBefore);
    }

    [Fact]
    public void OlderCharacterLinksFollowCurrentWorldAssignmentsInOneLogin()
    {
        var (host, book, alice, owner, _, _) = MakeWorld();
        var stall = book.OnPropJoined(new(501), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var roost = book.OnPropJoined(new(502), StablePieceKind.Roost, new(15, 0, 10), 0)!;
        var horse = Guid.NewGuid();
        var dragon = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, horse, Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        Assert.True(book.Assign(alice, roost.Id, dragon, null, true, null, "red", null).Ok);
        host.MountPlaces.Clear();
        var restored = new PlaceBook(host);
        restored.ReconcileHorses(owner, [(horse, Guid.NewGuid(), null, Mounts.Default.Coats[0].Key, null)]);
        restored.ReconcileDragon(owner, (dragon, Guid.NewGuid(), null, "red", null));
        Assert.Equal(stall.Id, host.MountPlaces[(owner, horse, false)]);
        Assert.Equal(roost.Id, host.MountPlaces[(owner, dragon, true)]);
    }

    [Fact]
    public void TeardownWaitsForTheChunkAndRetriesAfterThePlayerReturns()
    {
        var (host, book, alice, owner, _, _) = MakeWorld();
        var stall = book.OnPropJoined(new(501), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var horse = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, horse, Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        host.Players.Add(stall.Position);
        book.Tick(1);
        book.OnPropLeft(new(501));
        host.PropScan = (_, _) => null;
        book.Tick(1);
        host.Players.Clear();
        book.Tick(3);
        Assert.Same(stall, book.PlaceOf(owner, horse, false));
        host.Players.Add(stall.Position);
        host.PropScan = (_, _) => [];
        book.Tick(3);
        book.Tick(3);
        Assert.Null(book.PlaceOf(owner, horse, false));
        Assert.Null(host.MountPlaces[(owner, horse, false)]);
    }

    [Fact]
    public void LoadingOneSideOfABaseCannotEraseTheUnloadedSide()
    {
        var (host, book, _, _, _, _) = MakeWorld();
        var bed = book.OnPropJoined(new(501), StablePieceKind.StrawBed, new(118, 0, 10), 0)!;
        host.Bases.Add((bed.BaseId, "Home", new(0, -5, 0), new(120, 5, 20)));
        var restarted = new PlaceBook(host);
        host.Players.Add(new(2, 0, 10));
        host.PropScan = (min, max) => max.X - min.X > 5 ? [] : null;
        restarted.Tick(2);
        restarted.Tick(4);
        Assert.NotNull(restarted.Find(bed.Id));
        host.Players[0] = bed.Position;
        host.PropScan = (_, _) => [new(new(901), bed.Kind, bed.Position, 0)];
        restarted.Tick(3);
        restarted.Tick(3);
        Assert.Equal(bed.Id, restarted.FindByEntity(new(901))?.Id);
    }

    [Fact]
    public void ABaseThatMovedOrShrankCannotKeepOrStealAnUncoveredBed()
    {
        var (host, book, _, _, _, _) = MakeWorld();
        var bed = book.OnPropJoined(new(501), StablePieceKind.Stall, new(30, 0, 0), 0)!;
        var reanchored = book.OnPropJoined(new(502), StablePieceKind.Stall, new(50, 0, 0), 0)!;
        host.BaseLookup = pos => pos.X > 40 ? (FakePlaceHost.s_base2, "Neighbour") : null;
        var restarted = new PlaceBook(host);
        host.Players.Add(new(2, 0, 0));
        restarted.Tick(3);
        Assert.Null(restarted.Find(bed.Id));
        Assert.Equal(FakePlaceHost.s_base2, restarted.Find(reanchored.Id)?.BaseId);
        host.BaseLookup = _ => null;
        restarted.OnBasesChanged();
        Assert.Null(restarted.Find(reanchored.Id));
    }

    [Fact]
    public void CloseButSeparateLivePropsKeepSeparateAssignmentsOnRescan()
    {
        var (host, book, alice, owner, bob, other) = MakeWorld();
        var first = book.OnPropJoined(new(501), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var second = book.OnPropJoined(new(502), StablePieceKind.Stall, new(10.5, 0, 10), 0)!;
        Assert.NotEqual(first.Id, second.Id);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        Assert.True(book.Assign(alice, first.Id, a, Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        Assert.True(book.Assign(bob, second.Id, b, Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        book.OnPropLeft(new(501));
        host.Players.Add(first.Position);
        host.PropScan = (_, _) => [new(new(502), second.Kind, second.Position, 0)];
        book.Tick(3);
        book.Tick(3);
        Assert.Null(book.PlaceOf(owner, a, false));
        Assert.Same(second, book.PlaceOf(other, b, false));
    }

    [Fact]
    public void AnAltarRebuildCanChangeCoverageWithoutChangingAnyBaseId()
    {
        var (host, book, alice, owner, _, _) = MakeWorld();
        var kept = book.OnPropJoined(new(501), StablePieceKind.Stall, new(4, 0, 0), 0)!;
        var lost = book.OnPropJoined(new(502), StablePieceKind.Stall, new(30, 0, 0), 0)!;
        var horse = Guid.NewGuid();
        Assert.True(book.Assign(alice, lost.Id, horse, Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        host.Players.Add(kept.Position);
        book.Tick(1);
        host.BaseLookup = at => at.X < 20 ? (FakePlaceHost.s_base1, "New name") : null;
        book.OnBasesChanged();
        Assert.Null(book.PlaceOf(owner, horse, false));
        Assert.Equal("New name", kept.BaseName);
        Assert.Null(host.MountPlaces[(owner, horse, false)]);
    }

    [Fact]
    public void APropInAGapBetweenOverlappingAltarsDoesNotBecomeAPlace()
    {
        var (host, book, _, _, _, _) = MakeWorld();
        host.BaseLookup = at => at.X < 20 ? (FakePlaceHost.s_base1, "Home") : null;
        host.Players.Add(new(10, 0, 0));
        host.Bases.Add((FakePlaceHost.s_base1, "Home", new(0, -20, -20), new(60, 20, 20)));
        host.PropScan = (_, _) =>
        [
            new(new(501), StablePieceKind.Stall, new(10, 0, 0), 0),
            new(new(502), StablePieceKind.FeedTrough, new(21, 0, 0), 0),
        ];
        book.Tick(1);
        Assert.NotNull(book.FindByEntity(new(501)));
        Assert.Null(book.FindByEntity(new(502)));
    }

    [Fact]
    public void LaterPlacementAndTeardownAreFoundEvenWhenKilnSendsNoJoinOrLeave()
    {
        var (host, book, _, _, _, _) = MakeWorld();
        var at = new WorldPosition(10, 3, 12);
        host.Bases.Add((FakePlaceHost.s_base1, "Home", new(-80, -20, -80), new(90, 20, 90)));
        host.Players.Add(at);
        host.Players.Add(at);
        book.Tick(PlaceBook.BaseScanEvery);
        Assert.Empty(book.All);

        // The base was already visited before the player built a trough.
        int scans = 0;
        host.PropScan = (min, max) =>
        {
            scans++;
            Assert.InRange(max.X - min.X, 1, 40);
            return [new(new(907), StablePieceKind.FeedTrough, at, 0)];
        };
        book.Tick(PlaceBook.BaseScanEvery);
        Assert.Equal(new EntityId(907), Assert.Single(book.All).LiveEntity);
        Assert.Equal(1, scans);

        host.PropScan = (_, _) => null; // still streaming
        book.Tick(PlaceBook.BaseScanEvery);
        Assert.Equal(new EntityId(907), Assert.Single(book.All).LiveEntity);
        host.PropScan = (_, _) => [];
        book.Tick(PlaceBook.BaseScanEvery);
        Assert.Single(book.All); // missing props still require local confirmation
        book.Tick(PlaceBook.TeardownVerifySeconds + 0.1);
        Assert.Empty(book.All);
    }

    [Fact]
    public void MountWanderChoiceDefaultsOffTogglesWithoutRebuildingPlaceAndRespectsServerRule()
    {
        var (host, book, alice, aliceKey, _, _) = MakeWorld();
        var stall = book.OnPropJoined(new EntityId(701), StablePieceKind.Stall, new WorldPosition(10, 0, 10), 0)!;
        var horseId = Guid.NewGuid();
        var horse = Mounts.Default;
        Assert.True(book.Assign(alice, stall.Id, horseId, horse, isDragon: false, "Comet", horse.Coats[0].Key, null).Ok);
        // A mount that was never asked stays in.
        Assert.False(stall.WandersAtHome);

        var placeChangedCalls = 0;
        book.PlaceChanged += _ => placeChangedCalls++;
        var on = book.SetWanders(alice, horseId, isDragon: false, wanders: true, horse, "Comet");
        Assert.True(on.Ok);
        Assert.Equal("place/wander-on", on.Key);
        Assert.True(stall.WandersAtHome);
        Assert.Equal(0, placeChangedCalls); // toggling wander never forces a live home body respawn

        var off = book.SetWanders(alice, horseId, isDragon: false, wanders: false, horse, "Comet");
        Assert.True(off.Ok);
        Assert.Equal("place/wander-off", off.Key);
        Assert.False(stall.WandersAtHome);

        // Server disables wandering: refused cleanly and value stays off.
        host.Rules.MountsMayWanderAtHome = false;
        var refused = book.SetWanders(alice, horseId, isDragon: false, wanders: true, horse, "Comet");
        Assert.False(refused.Ok);
        Assert.Equal("place/wander-off-server", refused.Key);
        Assert.False(stall.WandersAtHome);
    }
}
