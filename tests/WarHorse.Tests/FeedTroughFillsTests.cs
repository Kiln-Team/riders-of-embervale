// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class FeedTroughFillsTests
{
    private sealed class FakePlaceHost : IPlaceHost
    {
        public bool Ready => true;
        public bool BasesReady => true;
        public HorseRules Rules { get; } = new();
        public StablePlacesRecord Record { get; } = new();
        public StablePlacesRecord? Load() => Record;
        public bool MayUseBase(EntityId player, WorldPosition at) => true;
        public (Guid BaseId, string Name)? BaseAt(WorldPosition at) => (Guid.Parse("11111111-1111-1111-1111-111111111111"), "Home");
        public bool? HasRoofOver(WorldPosition at) => true;
        public IReadOnlyList<ObservedProp>? PropsIn(WorldPosition min, WorldPosition max) => [];
        public IReadOnlyList<(Guid BaseId, string Name, WorldPosition Min, WorldPosition Max)> AllBases() => [];
        public IReadOnlyList<WorldPosition> PlayerPositions() => [];
        public CharacterKey CharacterOf(EntityId player) => CharacterKey.None;
        public EntityId PlayerOf(CharacterKey character) => EntityId.None;
        public void ClearHorsePlace(CharacterKey owner, Guid mountId, bool isDragon) { }
        public void SetHorsePlace(CharacterKey owner, Guid mountId, bool isDragon, Guid? placeId) { }
        public void UpdatePlacePrompt(PlaceEntry place) { }
        public void RemovePlacePrompt(EntityId entity) { }
        public void OpenPlacesFor(EntityId player, Guid placeId) { }
        public void Tell(EntityId player, StableReply reply) { }
        public void NotifyChanged(CharacterKey owner) { }
        public void Warn(string message) { }
    }

    private sealed class FakeFillHost : IFeedTroughFillHost
    {
        private uint _nextFillId = 8000;
        public bool Ready { get; set; } = true;
        public bool CanEditProps { get; set; } = true;
        public bool Loaded { get; set; } = true;
        public bool RefusePlace { get; set; }
        public bool RefuseRemove { get; set; }
        public int Reads { get; set; }
        public List<WorldPosition> Players { get; } = [];
        public Dictionary<EntityId, (WorldPosition Pos, Quaternion Rot, bool? HasFood)> Troughs { get; } = [];
        public Dictionary<EntityId, (WorldPosition Pos, Quaternion Rot)> Fills { get; } = [];
        public List<string> Warnings { get; } = [];
        public int PlaceCalls { get; private set; }
        public int RemoveCalls { get; private set; }

        public IReadOnlyList<WorldPosition> PlayerPositions() => Players;

        public bool? HasMountFood(EntityId trough)
        {
            Reads++;
            return Troughs.TryGetValue(trough, out var t) ? t.HasFood : null;
        }

        public (WorldPosition Position, Quaternion Rotation)? TransformOf(EntityId entity)
        {
            if (Troughs.TryGetValue(entity, out var t)) return (t.Pos, t.Rot);
            if (Fills.TryGetValue(entity, out var f)) return (f.Pos, f.Rot);
            return null;
        }

        public int Searches { get; private set; }

        public ObservedFill? Fill(EntityId fill) => Fills.TryGetValue(fill, out var f) ? new(fill, f.Pos, f.Rot) : null;

        public IReadOnlyList<ObservedFill>? FillsNear(WorldPosition at, double radius)
        {
            Searches++;
            if (!Loaded) return null;
            // Kiln gives a non-dropping filling ItemId 0 and only the Saved flag.
            // A Placed-only query hides every one of these from the next scan.
            if (LiveFeedTroughFills.FillFilter.HasFlag(PropFilter.Placed)) return [];
            return [.. Fills
                .Where(kv => kv.Value.Pos.DistanceTo(at) <= radius)
                .Select(kv => new ObservedFill(kv.Key, kv.Value.Pos, kv.Value.Rot))];
        }

        public bool? HasTroughNear(WorldPosition at, double radius)
        {
            if (!Loaded) return null;
            return Troughs.Values.Any(t => t.Pos.DistanceTo(at) <= radius);
        }

        public EntityId PlaceFill(WorldPosition position, Quaternion rotation)
        {
            PlaceCalls++;
            if (RefusePlace) return EntityId.None;
            var id = new EntityId(++_nextFillId);
            Fills[id] = (position, rotation);
            return id;
        }

        public bool RemoveFill(EntityId fill)
        {
            RemoveCalls++;
            if (RefuseRemove) return false;
            Fills.Remove(fill);
            return true;
        }

        public void Warn(string message) => Warnings.Add(message);
    }

    private static (PlaceBook Book, FakeFillHost Host, FeedTroughFills Fills) Make()
    {
        var book = new PlaceBook(new FakePlaceHost());
        var host = new FakeFillHost();
        var fills = new FeedTroughFills(book, host);
        return (book, host, fills);
    }

    [Fact]
    public void MountFoodSetIncludesEveryMountAndDragonFood()
    {
        var foods = FeedTroughFills.AllMountFoods;
        Assert.NotEmpty(foods);
        foreach (var mount in Mounts.All)
            foreach (var (item, _) in mount.Wild?.Food ?? [])
                Assert.True(foods.Contains(item));
        foreach (var (item, _) in DragonFoods.All)
            Assert.True(foods.Contains(item));
        Assert.False(FeedTroughFills.IsMountFood(0xDEAD_BEEFu));
    }

    [Fact]
    public void TroughKeepsOneEntityForItsWholeLifeWhileFillingAppearsAndDisappears()
    {
        var (book, host, fills) = Make();
        var pos = new WorldPosition(20, 4, 30);
        var rot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.7f);
        var troughId = new EntityId(100);
        host.Troughs[troughId] = (pos, rot, HasFood: false);
        var place = book.OnPropJoined(troughId, StablePieceKind.FeedTrough, pos, 40f)!;

        // Empty trough -> no filling placed.
        fills.Tick(FeedTroughFills.JoinCheckDelay + 0.1);
        Assert.Empty(host.Fills);
        Assert.Equal(troughId, place.LiveEntity);

        // Mount food added -> one filling placed at exact trough position & rotation; trough entity id unchanged!
        host.Troughs[troughId] = (pos, rot, HasFood: true);
        fills.OnTroughChanged(troughId);
        fills.Tick(FeedTroughFills.ChangeCheckDelay + 0.1);

        Assert.Equal(troughId, place.LiveEntity);
        var fill = Assert.Single(host.Fills);
        Assert.Equal(pos, fill.Value.Pos);
        Assert.Equal(rot, fill.Value.Rot);
        Assert.Equal(fill.Key, fills.FillOf(place.Id));

        // Repeated live scans must see the itemless filling, even across inventory changes.
        for (int i = 0; i < 3; i++)
        {
            fills.OnTroughChanged(troughId);
            fills.Tick(FeedTroughFills.ScanEvery + 0.1);
            Assert.Equal(fill.Key, Assert.Single(host.Fills).Key);
        }
        Assert.Equal(1, host.PlaceCalls);

        // Mount eats last food -> filling removed; trough entity id still unchanged!
        host.Troughs[troughId] = (pos, rot, HasFood: false);
        fills.OnTroughChanged(troughId);
        fills.Tick(FeedTroughFills.ChangeCheckDelay + 0.1);

        Assert.Empty(host.Fills);
        Assert.Equal(EntityId.None, fills.FillOf(place.Id));
        Assert.Equal(troughId, place.LiveEntity);
    }

    /// <summary>A search goes over all there is in the world. At home every trough is looked at every two seconds, and nearly always nothing has changed.</summary>
    [Theory]
    [InlineData(true, false), InlineData(false, false), InlineData(true, true)]
    public void WhereNothingHasChangedNobodySearches(bool hasFood, bool refuses)
    {
        var (book, host, fills) = Make();
        WorldPosition pos = new(20, 4, 30);
        EntityId trough = new(100);
        host.RefusePlace = refuses;
        host.Players.Add(pos);
        host.Troughs[trough] = (pos, Quaternion.Identity, hasFood);
        book.OnPropJoined(trough, StablePieceKind.FeedTrough, pos, 0f);
        fills.Tick(FeedTroughFills.JoinCheckDelay + 0.1);
        fills.Tick(FeedTroughFills.JoinCheckDelay + 0.1);
        var (searches, reads, stood) = (host.Searches, host.Reads, host.Fills.Keys.ToArray());
        Assert.Equal(hasFood && !refuses ? 1 : 0, stood.Length);
        for (var i = 0; i < 5; i++) fills.Tick(FeedTroughFills.ScanEvery + 0.1);
        Assert.Equal(searches, host.Searches);
        Assert.Equal(reads + 5, host.Reads);
        Assert.Equal(stood, host.Fills.Keys);
    }

    /// <summary>What nobody told of is still seen two seconds later: food that is gone or there, a filling that is gone, a second one, a trough that was moved.</summary>
    [Fact]
    public void WhatHasChangedWithoutAWordIsSetRight()
    {
        var (book, host, fills) = Make();
        WorldPosition pos = new(20, 4, 30);
        EntityId trough = new(100);
        host.Players.Add(pos);
        host.Troughs[trough] = (pos, Quaternion.Identity, true);
        var place = book.OnPropJoined(trough, StablePieceKind.FeedTrough, pos, 0f)!;
        fills.Tick(FeedTroughFills.JoinCheckDelay + 0.1);
        Assert.Single(host.Fills);

        host.Fills.Clear();
        Looks();
        Assert.Equal(fills.FillOf(place.Id), Assert.Single(host.Fills).Key);

        host.Troughs[trough] = (pos, Quaternion.Identity, false);
        Looks();
        Assert.Empty(host.Fills);
        host.Troughs[trough] = (pos, Quaternion.Identity, true);
        Looks();
        Assert.Single(host.Fills);

        EntityId second = new(500);
        host.Fills[second] = (pos, Quaternion.Identity);
        fills.OnFillJoined(second, pos, Quaternion.Identity);
        Looks();
        Assert.Single(host.Fills);

        var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1);
        host.Troughs[trough] = (pos, turned, true);
        Looks();
        Assert.Equal(turned, Assert.Single(host.Fills).Value.Rot);

        void Looks()
        {
            fills.Tick(FeedTroughFills.ScanEvery + 0.1);
            fills.Tick(0.1);
        }
    }

    /// <summary>It is time to look again, and in the same moment food is put in: that look is a whole one.</summary>
    [Fact]
    public void AWordOfAChangeCountsForMoreThanTheClock()
    {
        var (book, host, fills) = Make();
        // More than are looked at in one step.
        for (var i = 0u; i < 20; i++)
        {
            WorldPosition pos = new(20 + 2 * i, 4, 30);
            host.Troughs[new(100 + i)] = (pos, Quaternion.Identity, false);
            book.OnPropJoined(new(100 + i), StablePieceKind.FeedTrough, pos, 0f);
        }
        host.Players.Add(new(30, 4, 30));
        for (var i = 0; i < 10; i++) fills.Tick(0.2);
        fills.Tick(FeedTroughFills.ScanEvery);
        var searches = host.Searches;
        for (var i = 0u; i < 20; i++) fills.OnTroughChanged(new(100 + i));
        for (var i = 0; i < 5; i++) fills.Tick(0.1);
        Assert.InRange(host.Searches - searches, 20, 20 + 1);
    }

    [Fact]
    public void DismantlingOrMovingTroughRemovesOrMovesFillingAtOnceWhileChunkUnloadKeepsIt()
    {
        var (book, host, fills) = Make();
        var pos = new WorldPosition(10, 0, 10);
        var rot = Quaternion.Identity;
        var troughId = new EntityId(200);
        host.Troughs[troughId] = (pos, rot, HasFood: true);
        host.Players.Add(pos);
        var place = book.OnPropJoined(troughId, StablePieceKind.FeedTrough, pos, 0f)!;
        fills.Tick(FeedTroughFills.JoinCheckDelay + 0.1);
        var fillId = Assert.Single(host.Fills).Key;

        // Chunk unload: both trough and fill leave in the same tick -> fill is NOT removed from the saved world!
        var removesBefore = host.RemoveCalls;
        book.OnPropLeft(troughId);
        fills.OnEntityLeft(troughId);
        fills.OnEntityLeft(fillId);
        fills.Tick(0.1);
        Assert.Equal(removesBefore, host.RemoveCalls);
        Assert.Contains(fillId, host.Fills.Keys);

        // Stream back in -> adopts existing filling without creating a second one!
        var placesBefore = host.PlaceCalls;
        book.OnPropJoined(troughId, StablePieceKind.FeedTrough, pos, 0f);
        fills.OnFillJoined(fillId, pos, rot);
        fills.Tick(FeedTroughFills.JoinCheckDelay + 0.1);
        Assert.Equal(placesBefore, host.PlaceCalls);
        Assert.Single(host.Fills);

        // Trough moved in place -> old filling removed and new filling placed at the new transform!
        var newPos = new WorldPosition(12, 0, 14);
        var newRot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.2f);
        host.Troughs[troughId] = (newPos, newRot, HasFood: true);
        fills.Tick(FeedTroughFills.ScanEvery + 0.1);
        var movedFill = Assert.Single(host.Fills);
        Assert.NotEqual(fillId, movedFill.Key);
        Assert.Equal(newPos, movedFill.Value.Pos);
        Assert.Equal(newRot, movedFill.Value.Rot);

        // Trough dismantled -> removed from world, EntityLeaveLevelEvent fires for trough alone -> filling removed on the very next tick!
        host.Troughs.Remove(troughId);
        book.OnPropLeft(troughId);
        fills.OnEntityLeft(troughId);
        fills.Tick(0.05);
        Assert.Empty(host.Fills);
    }

    [Fact]
    public void RestartCrashDuplicatesAndOrphanFillingsAreCleanedUpAutomatically()
    {
        var (book, host, fills) = Make();
        var pos = new WorldPosition(5, 0, 5);
        var rot = Quaternion.Identity;

        // 1. After a crash: two fillings sit on one filled trough -> keeps exactly one, removes the duplicate!
        var troughId = new EntityId(300);
        var dup1 = new EntityId(301);
        var dup2 = new EntityId(302);
        host.Troughs[troughId] = (pos, rot, HasFood: true);
        host.Fills[dup1] = (pos, rot);
        host.Fills[dup2] = (pos, rot);

        book.OnPropJoined(troughId, StablePieceKind.FeedTrough, pos, 0f);
        fills.OnFillJoined(dup1, pos, rot);
        fills.OnFillJoined(dup2, pos, rot);
        fills.Tick(FeedTroughFills.JoinCheckDelay + 0.1);

        Assert.Single(host.Fills);
        Assert.Equal(0, host.PlaceCalls);

        // 2. Stray orphan filling lying alone with no trough anywhere -> removed once OrphanCheckDelay elapses!
        var orphanPos = new WorldPosition(40, 0, 40);
        var orphan = new EntityId(399);
        host.Fills[orphan] = (orphanPos, rot);
        fills.OnFillJoined(orphan, orphanPos, rot);
        fills.Tick(FeedTroughFills.OrphanCheckDelay + 0.1);
        Assert.DoesNotContain(orphan, host.Fills.Keys);
        Assert.Single(host.Fills); // trough's own filling stayed intact

        // 3. Orphan in an UNLOADED tile is never blindly removed!
        var unloadedPos = new WorldPosition(80, 0, 80);
        var unloadedOrphan = new EntityId(400);
        host.Fills[unloadedOrphan] = (unloadedPos, rot);
        host.Loaded = false;
        fills.OnFillJoined(unloadedOrphan, unloadedPos, rot);
        fills.Tick(FeedTroughFills.OrphanCheckDelay + 0.1);
        Assert.Contains(unloadedOrphan, host.Fills.Keys);
    }

    [Fact]
    public void PlacementRefusalLogsOnceAndDoesNotRetryEndlesslyUntilEmptiedAndRefilled()
    {
        var (book, host, fills) = Make();
        var pos = new WorldPosition(15, 0, 15);
        var rot = Quaternion.Identity;
        var troughId = new EntityId(500);
        host.Players.Add(pos);
        host.Troughs[troughId] = (pos, rot, HasFood: true);
        host.RefusePlace = true;

        var place = book.OnPropJoined(troughId, StablePieceKind.FeedTrough, pos, 0f)!;
        fills.Tick(FeedTroughFills.JoinCheckDelay + 0.1);

        Assert.Empty(host.Fills);
        Assert.Equal(1, host.PlaceCalls);
        Assert.Single(host.Warnings);
        Assert.Equal(troughId, place.LiveEntity);

        // Many ticks and periodic scans later: ZERO extra retries, ZERO extra warning lines!
        for (var i = 0; i < 10; i++) fills.Tick(FeedTroughFills.ScanEvery + 0.1);
        Assert.Equal(1, host.PlaceCalls);
        Assert.Single(host.Warnings);

        // Once the trough empties and is later refilled (and server allows placement), it succeeds cleanly!
        host.Troughs[troughId] = (pos, rot, HasFood: false);
        fills.OnTroughChanged(troughId);
        fills.Tick(FeedTroughFills.ChangeCheckDelay + 0.1);

        host.RefusePlace = false;
        host.Troughs[troughId] = (pos, rot, HasFood: true);
        fills.OnTroughChanged(troughId);
        fills.Tick(FeedTroughFills.ChangeCheckDelay + 0.1);

        Assert.Single(host.Fills);
        Assert.Equal(2, host.PlaceCalls);
        Assert.Single(host.Warnings);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OrphansSurviveAnIncompleteReadAndRetryAfterTheTileIsReady(bool unloading)
    {
        var (_, host, fills) = Make();
        EntityId id = new(44);
        host.Fills[id] = (default, Quaternion.Identity);
        fills.OnFillJoined(id, default, Quaternion.Identity);
        host.Loaded = !unloading;
        host.RefuseRemove = !unloading;
        fills.Tick(1.1);
        Assert.Single(host.Fills);
        host.Loaded = true;
        host.RefuseRemove = false;
        fills.Tick(2.1);
        Assert.Empty(host.Fills);
    }

    [Fact]
    public void NeverMistakeAReusedFillIdForTheTroughThatNowOwnsIt()
    {
        var (book, host, fills) = Make();
        var trough = new EntityId(100);
        host.Troughs[trough] = (default, Quaternion.Identity, true);
        var a = book.OnPropJoined(trough, StablePieceKind.FeedTrough, default, 0)!;
        fills.Tick(1);
        var reused = fills.FillOf(a.Id);
        Assert.False(reused.IsNone);
        host.Fills.Remove(reused);
        var other = new WorldPosition(8, 0, 0);
        host.Troughs[reused] = (other, Quaternion.Identity, true);
        book.OnPropJoined(reused, StablePieceKind.FeedTrough, other, 0);
        host.Troughs[trough] = (default, Quaternion.Identity, false);
        fills.OnTroughChanged(trough);
        fills.Tick(1);
        Assert.Equal(0, host.RemoveCalls);
        Assert.True(host.Troughs[reused].HasFood);
    }

    [Fact]
    public void CloseNeighboursAndRepeatedScansLeaveEachOthersHayAlone()
    {
        var (book, host, fills) = Make();
        for (uint i = 1; i <= 2; i++)
        {
            var pos = new WorldPosition(0, 0.5 * i, 0);
            host.Troughs[new(i)] = (pos, Quaternion.Identity, true);
            book.OnPropJoined(new(i), StablePieceKind.FeedTrough, pos, 0);
        }
        host.Players.Add(default);
        fills.Tick(1);
        fills.Tick(3);
        Assert.Equal(2, host.Fills.Count);
        Assert.Equal(2, host.PlaceCalls);
        Assert.Equal(0, host.RemoveCalls);
        host.Troughs[new(2)] = (new(0, 1, 0), Quaternion.Identity, false);
        fills.OnTroughChanged(new(2));
        fills.Tick(0.25);
        Assert.Equal(0.5, Assert.Single(host.Fills).Value.Pos.Y);
    }

    [Fact]
    public void TheJoinAndPlayerScansShareOneReadAndSpreadALargeBaseOverSeveralTicks()
    {
        var (book, host, fills) = Make();
        host.Players.Add(default);
        for (uint i = 1; i <= 40; i++)
        {
            var pos = new WorldPosition(i * 2, 0, 0);
            host.Troughs[new(i)] = (pos, Quaternion.Identity, true);
            book.OnPropJoined(new(i), StablePieceKind.FeedTrough, pos, 0);
        }
        fills.Tick(0.6);
        Assert.InRange(host.Reads, 1, 8);
        for (var i = 0; i < 12; i++) fills.Tick(0.05);
        Assert.Equal(40, host.Reads);
        Assert.Equal(40, host.Fills.Count);
    }
}
