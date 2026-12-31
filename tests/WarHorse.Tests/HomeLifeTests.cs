// SPDX-License-Identifier: MIT
using System.Text.RegularExpressions;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class HomeLifeTests
{
    [Fact]
    public void StandingAtHomeSheBreathesWithHerRibsAndNeverCatchesUpOldBreaths()
    {
        Assert.Null(DragonHome.StandingBreath(0, 1.9));
        Assert.Equal(DragonKinds.RoostNose, DragonHome.StandingBreath(1.9, 2.0));
        Assert.Null(DragonHome.StandingBreath(2.0, 2.1));
        Assert.Equal(DragonKinds.RoostNose, DragonHome.StandingBreath(5.6, 6.1));
        Assert.Equal(DragonKinds.RoostMurmur, DragonHome.StandingBreath(9.7, 9.8));
        Assert.Null(DragonHome.StandingBreath(0, 14.5));
        Assert.Equal(DragonKinds.RoostNose, DragonHome.StandingBreath(0, 17.7));
        var breaths = Enumerable.Range(1, 156).Select(i => DragonHome.StandingBreath((i - 1) / 10.0, i / 10.0)).OfType<DragonCue>().ToArray();
        Assert.Equal(4, breaths.Length);
        Assert.Single(breaths, b => b == DragonKinds.RoostMurmur);
    }

    [Fact]
    public void SheSniffsTwiceAndBreathesOutBeforeRaisingHerHead()
    {
        Assert.Null(DragonHome.SniffBreath(0, 2.39));
        Assert.Equal(DragonKinds.RoostNose, DragonHome.SniffBreath(2.39, 2.4));
        Assert.Null(DragonHome.SniffBreath(2.4, 2.5));
        Assert.Equal(DragonKinds.RoostNose, DragonHome.SniffBreath(3.4, 3.65));
        Assert.Equal(DragonKinds.RoostMurmur, DragonHome.SniffBreath(4.6, 4.9));
        Assert.Null(DragonHome.SniffBreath(0, 5.4));
        Assert.Null(DragonHome.SniffBreath(5.4, 7.6));
    }

    private sealed class MiniPlaceHost : IPlaceHost
    {
        public bool Ready => true;
        public bool BasesReady => true;
        public HorseRules Rules { get; set; } = new();
        public StablePlacesRecord Record { get; } = new();
        public List<WorldPosition> Players { get; } = [];
        public Dictionary<EntityId, CharacterKey> Chars { get; } = [];

        public StablePlacesRecord? Load() => Record;
        public bool MayUseBase(EntityId player, WorldPosition at) => true;
        public (Guid BaseId, string Name)? BaseAt(WorldPosition at) => (Guid.Parse("11111111-1111-1111-1111-111111111111"), "Base");
        public bool? HasRoofOver(WorldPosition at) => true;
        public IReadOnlyList<ObservedProp>? PropsIn(WorldPosition min, WorldPosition max) => [];
        public IReadOnlyList<(Guid BaseId, string Name, WorldPosition Min, WorldPosition Max)> AllBases() => [];
        public IReadOnlyList<WorldPosition> PlayerPositions() => Players;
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

    private sealed class FakeHomeHost : IHomeLifeHost
    {
        public bool Ready { get; set; } = true;
        public HorseRules Rules { get; set; } = new();
        public bool IsNight { get; set; }
        public List<WorldPosition> Players { get; } = [];
        public HashSet<(CharacterKey, Guid, bool)> OutMounts { get; } = [];
        public Dictionary<(CharacterKey, Guid, bool), CareRecord?> Cares { get; } = [];
        public Dictionary<EntityId, (WorldPosition At, double Yaw)> Bodies { get; } = [];
        public Func<WorldPosition, double, double, Mount, Probe> ClearCheck { get; set; } = static (_, _, _, _) => Probe.Yes;
        public double? FeedWorth { get; set; } = 1.0;
        public HashSet<EntityId> Empty { get; } = [];
        public Action? DuringSpawn { get; set; }
        public Guid? CannotSpawn { get; set; }
        public int SpawnCount { get; private set; }
        public int DespawnCount { get; private set; }
        public int TroughTakes { get; private set; }
        public bool SimulateMovement { get; set; } = true;
        public List<(EntityId Body, bool WearArmor)> ArmorSyncs { get; } = [];
        public Dictionary<EntityId, HomeBodyPose> LastPose { get; } = [];
        public Dictionary<EntityId, uint> LastClip { get; } = [];
        public Dictionary<string, uint> FakeStates { get; } = [];
        public Func<WorldPosition, double, double, EntityId, Probe> DragonRoomCheck { get; set; } = static (_, _, _, _) => Probe.Yes;
        public Func<WorldPosition, double, double, double, EntityId, Probe>? DragonStepCheck { get; set; }
        public List<WorldPosition> ExtraMounts { get; } = [];
        public Dictionary<EntityId, string?> LastDragonClip { get; } = [];
        public Dictionary<EntityId, double> LastDragonSpeed { get; } = [];
        public List<string> DragonClipsSeen { get; } = [];
        public double StepSeconds { get; set; } = 0.25;
        public Dictionary<CharacterKey, EntityId> OwnerPlayers { get; } = [];
        public Dictionary<EntityId, WorldPosition> EntityPositions { get; } = [];
        public Dictionary<EntityId, (EntityId Owner, bool WithNeck, Action<EntityId> OnMount)> RideOffers { get; } = [];
        public Func<EntityId, PlaceEntry, EntityId, StableReply?>? MountCheck { get; set; }
        public List<(EntityId Player, Guid MountId, bool IsDragon, EntityId Body, WorldPosition At, double Yaw, string? ShownArmor)> Handovers { get; } = [];
        public List<(EntityId Player, StableReply Reply)> ToldReplies { get; } = [];
        public List<string> Warnings { get; } = [];
        public bool FailNextHandover { get; set; }
        public Action<Func<bool>, Action>? HoldHandover { get; set; }
        public bool ThrowOnDespawn { get; set; }
        public bool ThrowOnClearOffer { get; set; }
        public Func<WorldPosition, double, double, Mount, EntityId, EntityId, Probe>? YardClearCheck { get; set; }
        public Func<Guid, WorldPosition, bool> InsideBaseCheck { get; set; } = static (_, _) => true;
        public bool Raining { get; set; }
        public int WeatherChecks { get; private set; }
        public int YardProbeCount { get; set; }

        private uint _nextId = 8000;

        public IReadOnlyList<WorldPosition> PlayerPositions() => Players;
        public bool IsMountOut(CharacterKey owner, Guid mountId, bool isDragon) => OutMounts.Contains((owner, mountId, isDragon));
        public bool IsOwnerOnline(CharacterKey owner) => OwnerPlayers.ContainsKey(owner) || Cares.Keys.Any(k => k.Item1 == owner);
        public EntityId OwnerPlayerOf(CharacterKey owner) => OwnerPlayers.GetValueOrDefault(owner);
        public WorldPosition? PositionOf(EntityId entity) =>
            EntityPositions.TryGetValue(entity, out var p) ? p : Bodies.TryGetValue(entity, out var b) ? b.At : null;
        public CareRecord? CareOf(CharacterKey owner, Guid mountId, bool isDragon) => Cares.GetValueOrDefault((owner, mountId, isDragon));

        public Task<EntityId> SpawnBody(PlaceEntry place, WorldPosition at, double yaw)
        {
            SpawnCount++;
            if (place.Id == CannotSpawn) return Task.FromResult(EntityId.None);
            var id = new EntityId(++_nextId);
            Bodies[id] = (at, yaw);
            DuringSpawn?.Invoke();
            return Task.FromResult(id);
        }

        public void DespawnBody(EntityId body, bool isDragon)
        {
            DespawnCount++;
            Bodies.Remove(body);
            if (ThrowOnDespawn) throw new KilnUnavailableException("identity.entities is not available: the server world is not running yet");
        }

        public void SyncBodyArmor(EntityId body, PlaceEntry place, bool wearArmor) => ArmorSyncs.Add((body, wearArmor));

        public EntityTransform? TransformOf(EntityId body) =>
            Bodies.TryGetValue(body, out var s) ? new EntityTransform(s.At, System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, (float)(s.Yaw * Math.PI / 180)), System.Numerics.Vector3.One) : null;

        public bool Steer(EntityId body, in WildStep step, bool isDragon, HomeBodyPose pose)
        {
            if (!Bodies.TryGetValue(body, out var cur)) return false;
            LastPose[body] = pose;
            LastClip[body] = step.Shows;
            if (SimulateMovement && step.Speed > 0.01)
            {
                var nextFlat = Flat.Of(cur.At).Along(step.Way, step.Speed * StepSeconds);
                cur = (new WorldPosition(nextFlat.X, cur.At.Y, nextFlat.Z), step.Yaw);
            }
            else
            {
                cur = (cur.At, step.Yaw);
            }
            Bodies[body] = cur;
            return true;
        }

        public bool IsExact(EntityId body) => true;
        public Probe StepClear(WorldPosition from, double yaw, double distance, Mount mount) => ClearCheck(from, yaw, distance, mount);
        public Probe YardStepClear(WorldPosition from, double yaw, double distance, Mount mount, EntityId self, EntityId placeProp)
        {
            YardProbeCount++;
            return YardClearCheck is not null ? YardClearCheck(from, yaw, distance, mount, self, placeProp) : ClearCheck(from, yaw, distance, mount);
        }
        public bool IsInsideBase(Guid baseId, WorldPosition at) => InsideBaseCheck(baseId, at);
        public bool IsRainingAt(WorldPosition at)
        {
            WeatherChecks++;
            return Raining;
        }
        internal bool HasTurningRoom = true;
        public Probe DragonTurnClear(WorldPosition at, double yaw, double size) => HasTurningRoom ? Probe.Yes : Probe.No;
        public Probe DragonHasRoom(WorldPosition at, double yaw, double size, EntityId self) => DragonRoomCheck(at, yaw, size, self);
        public Probe DragonStepClear(WorldPosition from, double yaw, double distance, double size, EntityId self) =>
            DragonStepCheck is not null ? DragonStepCheck(from, yaw, distance, size, self) : ClearCheck(from, yaw, distance, Mounts.Default);
        public IReadOnlyList<WorldPosition> OtherMountPositions(EntityId except) => ExtraMounts;

        public void ShowDragon(EntityId body, double yaw, HomeBodyPose pose, HomePosture posture, string? clipName) =>
            MoveDragon(body, yaw, 0, 0, pose, posture, clipName);

        public void MoveDragon(EntityId body, double yaw, double speed, double turn, HomeBodyPose pose, HomePosture posture, string? clipName)
        {
            if (!Bodies.TryGetValue(body, out var cur)) return;
            LastPose[body] = pose;
            LastDragonClip[body] = clipName;
            LastDragonSpeed[body] = speed;
            if (clipName is not null && (DragonClipsSeen.Count == 0 || DragonClipsSeen[^1] != clipName))
                DragonClipsSeen.Add(clipName);
            if (SimulateMovement && speed > 0.01)
            {
                var nextFlat = Flat.Of(cur.At).Along(yaw, speed * StepSeconds);
                cur = (new WorldPosition(nextFlat.X, cur.At.Y, nextFlat.Z), yaw);
            }
            else
            {
                cur = (cur.At, yaw);
            }
            Bodies[body] = cur;
        }

        public uint? StateIdOf(Mount mount, string clipName) => FakeStates.TryGetValue(clipName, out var id) ? id : null;
        public bool CanTakeFeed(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods) => !trough.IsNone && !Empty.Contains(trough) && FeedWorth is not null;

        public Task<double?> TakeFeedFromTrough(EntityId trough, IReadOnlyList<(uint Item, double Worth)> foods)
        {
            if (Empty.Contains(trough)) return Task.FromResult<double?>(null);
            if (FeedWorth is not { } w) return Task.FromResult<double?>(null);
            TroughTakes++;
            return Task.FromResult<double?>(w);
        }

        public int RejectedOffers { get; set; }
        public int OfferAttempts { get; private set; }
        public bool OfferRide(EntityId body, PlaceEntry place, EntityId ownerPlayer, bool withNeck, Action<EntityId> onMount)
        {
            if (++OfferAttempts <= RejectedOffers) return false;
            RideOffers[body] = (ownerPlayer, withNeck, onMount);
            return true;
        }
        public void ClearRideOffer(EntityId body, bool isDragon)
        {
            RideOffers.Remove(body);
            if (ThrowOnClearOffer) throw new KilnUnavailableException("identity.entities is not available: the server world is not running yet");
        }
        public StableReply? CanMountFromHome(EntityId player, PlaceEntry place, EntityId body) => MountCheck?.Invoke(player, place, body);
        public void BeginMountFromHome(EntityId player, PlaceEntry place, EntityId body, WorldPosition at, double yaw, string? shownArmor, Func<bool> detach, Action failed)
        {
            if (HoldHandover is { } hold)
            {
                hold(detach, failed);
                return;
            }
            if (FailNextHandover)
            {
                FailNextHandover = false;
                failed();
                return;
            }
            Assert.True(detach());
            Handovers.Add((player, place.MountId, place.IsDragon, body, at, yaw, shownArmor));
            OutMounts.Add((place.Owner, place.MountId, place.IsDragon));
        }
        public void Tell(EntityId player, StableReply reply) => ToldReplies.Add((player, reply));
        public void NotifyChanged(CharacterKey owner) { }
        public void Warn(string message) => Warnings.Add(message);
    }

    private static (MiniPlaceHost PlaceHost, PlaceBook Book, FakeHomeHost HomeHost, HomeLife Home, EntityId Alice, CharacterKey AliceKey) MakeWorld()
    {
        var ph = new MiniPlaceHost();
        var alice = new EntityId(10);
        var aliceKey = new CharacterKey(1, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"));
        ph.Chars[alice] = aliceKey;
        var book = new PlaceBook(ph);
        var hh = new FakeHomeHost();
        var home = new HomeLife(book, hh);
        return (ph, book, hh, home, alice, aliceKey);
    }

    [Fact]
    public void OffSettingSpawnsZeroBodiesAndTogglingOffDespawnsExisting()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        var bed = book.OnPropJoined(new EntityId(101), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, null);
        hh.Players.Add(new WorldPosition(12, 0, 10));

        // Both care & live-at-place OFF -> exact beta.6 behavior (zero bodies).
        hh.Rules = new HorseRules { MountsNeedCare = false, MountsLiveAtTheirPlace = false };
        home.Tick(2.0);
        Assert.Equal(0, home.ActiveCount);
        Assert.Equal(0, hh.SpawnCount);

        // Turn ON -> spawns!
        hh.Rules = new HorseRules { MountsNeedCare = false, MountsLiveAtTheirPlace = true };
        home.Tick(2.0);
        Assert.Equal(1, home.ActiveCount);

        // Turn OFF again -> immediately despawns!
        hh.Rules = new HorseRules { MountsNeedCare = false, MountsLiveAtTheirPlace = false };
        home.Tick(0.1);
        Assert.Equal(0, home.ActiveCount);
        Assert.Equal(1, hh.DespawnCount);
    }

    [Fact]
    public void LoadUnloadHysteresisAndHardCapKeepClosestMounts()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        hh.Rules = new HorseRules { MountsLiveAtTheirPlace = true, MountsAtHomeCap = 5 };

        // Place 12 assigned stalls at distances 10 m .. 65 m from origin.
        List<PlaceEntry> stalls = [];
        for (var i = 0; i < 12; i++)
        {
            var s = book.OnPropJoined(new EntityId((uint)(200 + i)), StablePieceKind.Stall, new WorldPosition(10 + i * 5, 0, 0), 0)!;
            book.Assign(alice, s.Id, Guid.NewGuid(), Mounts.Default, false, $"H{i}", Mounts.Default.Coats[0].Key, null);
            stalls.Add(s);
        }

        hh.Players.Add(new WorldPosition(0, 0, 0));
        // One spawn per scan -> tick 10 scans to hit cap cleanly.
        for (var i = 0; i < 10; i++) home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.Equal(5, home.ActiveCount);
        for (var i = 0; i < 5; i++) Assert.True(home.HasBodyAt(stalls[i].Id));
        for (var i = 5; i < 12; i++) Assert.False(home.HasBodyAt(stalls[i].Id));

        // Move player to 110 m (inside hysteresis 90..130 m) -> closest ones stay loaded!
        hh.Players[0] = new WorldPosition(-95, 0, 0);
        home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.True(home.HasBodyAt(stalls[0].Id));

        // Move player beyond 130 m -> all despawn!
        hh.Players[0] = new WorldPosition(-200, 0, 0);
        home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.Equal(0, home.ActiveCount);
    }

    [Fact]
    public void NeverTwoBodiesOfOneMountAndVacateForCallReturnsSpotWhenNear()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var stall = book.OnPropJoined(new EntityId(101), StablePieceKind.Stall, new WorldPosition(20, 0, 20), 90)!;
        var horseId = Guid.NewGuid();
        book.Assign(alice, stall.Id, horseId, Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, null);
        hh.Players.Add(new WorldPosition(25, 0, 20));

        // If mount is already out, NEVER spawn home body!
        hh.OutMounts.Add((aliceKey, horseId, false));
        home.Tick(2.0);
        Assert.Equal(0, home.ActiveCount);

        // Mount comes home -> home body spawns.
        hh.OutMounts.Remove((aliceKey, horseId, false));
        home.Tick(2.0);
        Assert.Equal(1, home.ActiveCount);

        // VacateForCall when player is 5 m away -> despawns immediately AND returns bed spot/yaw!
        var nearSpot = home.VacateForCall(aliceKey, horseId, false, new WorldPosition(25, 0, 20));
        Assert.NotNull(nearSpot);
        Assert.Equal(0, home.ActiveCount);
        Assert.Equal(20, nearSpot!.Value.At.X, 1);

        // Respawn at home, then call from 200 m away -> despawns immediately and returns null (gallops up as usual).
        home.Tick(2.0);
        Assert.Equal(1, home.ActiveCount);
        var farSpot = home.VacateForCall(aliceKey, horseId, false, new WorldPosition(220, 0, 20));
        Assert.Null(farSpot);
        Assert.Equal(0, home.ActiveCount);
    }

    [Fact]
    public void HomeMountWalksToTroughOrEatsAtPlaceWhenBlocked()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var bed = book.OnPropJoined(new EntityId(101), StablePieceKind.Stall, new WorldPosition(10, 0, 10), 0)!;
        var feed = book.OnPropJoined(new EntityId(102), StablePieceKind.FeedTrough, new WorldPosition(16, 0, 10), 0)!;
        var water = book.OnPropJoined(new EntityId(103), StablePieceKind.WaterTrough, new WorldPosition(10, 0, 16), 0)!;
        var horseId = Guid.NewGuid();
        book.Assign(alice, bed.Id, horseId, Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, null);

        var care = new CareRecord { Food = 0.50, Water = 0.50, Rested = 0.80 };
        hh.Cares[(aliceKey, horseId, false)] = care;
        hh.Players.Add(new WorldPosition(10, 0, 4));

        // Spawn body.
        home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.Equal(1, home.ActiveCount);

        // Open ground -> walks to Feed Trough and eats!
        for (var i = 0; i < 80; i++) home.Tick(0.25);
        Assert.True(care.Food > 0.70, $"Expected Food > 0.70 after trough visit, got {care.Food}");
        Assert.True(hh.TroughTakes >= 1);

        // Wait out trough cooldown, then block ALL paths (wall between bed and water trough!) -> drinks at place instead of walking through wall!
        hh.ClearCheck = static (_, _, _, _) => Probe.No;
        care.Food = 1.0;
        care.Water = 0.40;
        for (var i = 0; i < 120; i++) home.Tick(0.25);
        Assert.True(care.Water >= 0.79, $"Expected Water >= 0.79 after blocked drink-at-place, got {care.Water}");
    }

    [Fact]
    public void NightSleepIsStaggeredAndWakesWhenPlayerApproaches()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        var bed1 = book.OnPropJoined(new EntityId(101), StablePieceKind.Stall, new WorldPosition(10, 0, 10), 0)!;
        var bed2 = book.OnPropJoined(new EntityId(102), StablePieceKind.Stall, new WorldPosition(15, 0, 10), 0)!;
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        book.Assign(alice, bed1.Id, id1, Mounts.Default, false, "A", Mounts.Default.Coats[0].Key, null);
        book.Assign(alice, bed2.Id, id2, Mounts.Default, false, "B", Mounts.Default.Coats[0].Key, null);

        hh.Players.Add(new WorldPosition(10, 0, 30)); // 20 m away (outside wake distance 4.5 m)
        home.Tick(HomeLife.ScanEvery + 0.1);
        home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.Equal(2, home.ActiveCount);

        // Adjacent mounts must have different night delays (no lockstep synchronization).
        var live1 = home.Active.First(b => b.MountId == id1);
        var live2 = home.Active.First(b => b.MountId == id2);
        Assert.NotEqual(live1.NightDelay, live2.NightDelay);

        // Night falls -> after max delay both sleep.
        hh.IsNight = true;
        for (var i = 0; i < 25; i++) home.Tick(1.0);
        Assert.Equal(HomeRoutine.Sleeping, live1.Routine);
        Assert.Equal(HomeRoutine.Sleeping, live2.Routine);

        // Player walks right up to bed1 (< 4.5 m) -> live1 wakes up, live2 (still > 4.5 m away) keeps sleeping!
        hh.Players[0] = new WorldPosition(10, 0, 12);
        home.Tick(0.5);
        Assert.NotEqual(HomeRoutine.Sleeping, live1.Routine);
        Assert.Equal(HomeRoutine.Sleeping, live2.Routine);
    }

    [Fact]
    public void ArmorAtHomeDefaultsBareAndDeepArmorNapsStandingWhenSettingIsOn()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        hh.FakeStates["bed_sleep"] = 1001;
        hh.FakeStates["bed_rest"] = 1002;
        hh.FakeStates["nap"] = 1003;

        var deepBed = book.OnPropJoined(new EntityId(101), StablePieceKind.Stall, new WorldPosition(10, 0, 10), 0)!;
        var shallowBed = book.OnPropJoined(new EntityId(102), StablePieceKind.Stall, new WorldPosition(16, 0, 10), 0)!;
        var deepId = Guid.NewGuid();
        var shallowId = Guid.NewGuid();
        // t7 is deep (42-65 cm clip), l1 is shallow (3-10 cm) per ART-HANDOVER.md.
        book.Assign(alice, deepBed.Id, deepId, Mounts.Default, false, "Heavy", Mounts.Default.Coats[0].Key, "t7");
        book.Assign(alice, shallowBed.Id, shallowId, Mounts.Default, false, "Light", Mounts.Default.Coats[0].Key, "l1");
        Assert.False(Armour.CanLieDownIn(Mounts.Default, "t7"));
        Assert.True(Armour.CanLieDownIn(Mounts.Default, "l1"));
        Assert.True(Armour.CanLieDownIn(Mounts.Default, "t1"));
        Assert.True(Armour.CanLieDownIn(Mounts.Default, "t4"));
        Assert.True(Armour.CanLieDownIn(Mounts.Default, null));
        Assert.False(Armour.CanLieDownIn(Mounts.Default, "l2"));
        Assert.False(Armour.CanLieDownIn(Mounts.Default, "t2"));

        hh.Players.Add(new WorldPosition(10, 0, 30));
        hh.IsNight = true;

        // Default setting: MountsWearArmorAtHome is OFF -> both stand bare at home (records keep armor!), so BOTH lie down and sleep cleanly!
        Assert.False(hh.Rules.MountsWearArmorAtHome);
        home.Tick(HomeLife.ScanEvery + 0.1);
        home.Tick(HomeLife.ScanEvery + 0.1);
        for (var i = 0; i < 25; i++) home.Tick(1.0);
        var deepLive = home.Active.First(b => b.MountId == deepId);
        var shallowLive = home.Active.First(b => b.MountId == shallowId);
        Assert.Equal("t7", deepBed.Record.MountArmor);
        Assert.Null(deepLive.ShownArmor);
        Assert.Equal(HomeRoutine.Sleeping, deepLive.Routine);
        Assert.Equal(1001u, hh.LastClip[deepLive.Body]);
        Assert.Equal(HomeRoutine.Sleeping, shallowLive.Routine);

        // Turn MountsWearArmorAtHome ON -> live armor sync runs, deep-armored horse stands up and naps ("nap"), shallow-armored horse keeps sleeping ("bed_sleep")!
        hh.Rules.MountsWearArmorAtHome = true;
        home.Tick(1.0);
        Assert.Contains(hh.ArmorSyncs, s => s.Body == deepLive.Body && s.WearArmor);
        Assert.Equal("t7", deepLive.ShownArmor);
        Assert.Equal(HomeRoutine.Napping, deepLive.Routine);
        Assert.Equal(HomeBodyPose.Nap, hh.LastPose[deepLive.Body]);
        Assert.Equal(1003u, hh.LastClip[deepLive.Body]);
        Assert.Equal(HomeRoutine.Sleeping, shallowLive.Routine);
        Assert.Equal(1001u, hh.LastClip[shallowLive.Body]);
    }

    [Theory]
    [InlineData("hand-fed")]
    [InlineData("disabled")]
    [InlineData("removed")]
    [InlineData("shorter-reach")]
    public void WalkDoesNotSpendFeedWhenTheMealIsNoLongerValid(string change)
    {
        var (_, book, hh, home, alice, owner) = MakeWorld();
        var stall = book.OnPropJoined(new(101), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var feed = book.OnPropJoined(new(102), StablePieceKind.FeedTrough, new(21, 0, 10), 0)!;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, id, Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        var care = hh.Cares[(owner, id, false)] = new CareRecord { Food = 0.8 };
        hh.Players.Add(stall.Position);
        home.Tick(1);
        Assert.Equal(HomeRoutine.WalkToFeed, Assert.Single(home.Active).Routine);
        if (change == "hand-fed") care.Food = 1;
        if (change == "disabled") hh.Rules.MountsNeedFood = false;
        if (change == "removed") book.OnPropLeft(feed.LiveEntity);
        if (change == "shorter-reach") hh.Rules.CareTroughReachMeters = 4;
        for (var i = 0; i < 120; i++) home.Tick(0.25);
        Assert.Equal(0, hh.TroughTakes);
        Assert.Equal(change == "hand-fed" ? 1 : 0.8, care.Food);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmptyFeedTroughDoesNotHideGoodFoodOrPreventDrinking(bool moreFood)
    {
        var (_, book, hh, home, alice, owner) = MakeWorld();
        var stall = book.OnPropJoined(new(101), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        hh.Empty.Add(book.OnPropJoined(new(102), StablePieceKind.FeedTrough, new(12, 0, 10), 0)!.LiveEntity);
        _ = book.OnPropJoined(new(103), moreFood ? StablePieceKind.FeedTrough : StablePieceKind.WaterTrough, new(15, 0, 10), 0);
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, id, Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        var care = hh.Cares[(owner, id, false)] = new CareRecord { Food = 0.6, Water = 0.2 };
        hh.Players.Add(stall.Position);
        for (var i = 0; i < 240; i++) home.Tick(0.25);
        if (moreFood) Assert.Equal(0.85, care.Food, 2);
        else Assert.True(care.Water > 0.2);
    }

    [Theory]
    [InlineData("gone")]
    [InlineData("armor")]
    [InlineData("unloaded")]
    public void OnlyACurrentLiveBodyAtALoadedPlaceMayHoldASlot(string change)
    {
        var (_, book, hh, home, alice, owner) = MakeWorld();
        var stall = book.OnPropJoined(new(101), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var id = Guid.NewGuid();
        var coat = Mounts.Default.Coats[0].Key;
        Assert.True(book.Assign(alice, stall.Id, id, Mounts.Default, false, null, coat, null).Ok);
        hh.Players.Add(stall.Position);
        home.Tick(1);
        var before = Assert.Single(hh.Bodies).Key;
        if (change == "gone") hh.Bodies.Clear();
        if (change == "armor") book.SyncMount(owner, id, false, null, coat, "t2");
        if (change == "unloaded") book.OnPropLeft(stall.LiveEntity);
        for (var i = 0; i < 16; i++) home.Tick(0.25);
        Assert.DoesNotContain(before, hh.Bodies.Keys);
        if (change == "unloaded")
        {
            Assert.Empty(hh.Bodies);
            book.OnPropJoined(new(104), stall.Kind, stall.Position, 0);
            home.Tick(2);
        }
        var body = Assert.Single(hh.Bodies).Key;
        Assert.NotEqual(before, body);
        Assert.Equal(body, home.BodyOf(owner, id, false)?.Body);
    }

    [Fact]
    public void DistantPlayersEachSeeTheirOwnNearestMounts()
    {
        var (ph, book, hh, home, alice, _) = MakeWorld();
        var bob = new EntityId(11);
        ph.Chars[bob] = new CharacterKey(2, Guid.NewGuid());
        hh.Rules.MountsAtHomeCap = 1;
        foreach (var (player, start) in new[] { (alice, 0), (bob, 1000) })
        {
            hh.Players.Add(new(start, 0, 0));
            for (var i = 1; i <= 3; i++)
            {
                var stall = book.OnPropJoined(new((uint)(100 + start + i)), StablePieceKind.Stall, new(start + i * 5, 0, 0), 0)!;
                Assert.True(book.Assign(player, stall.Id, Guid.NewGuid(), Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
            }
        }
        for (var i = 0; i < 6; i++) home.Tick(1);
        Assert.Equal(new double[] { 5, 1005 }, home.Active.Select(a => a.Place.Position.X).Order().ToArray());
        hh.Players[1] = new(8, 0, 0);
        home.Tick(1);
        Assert.Single(home.Active);
    }

    [Fact]
    public void CountTheAnimalInTheYardEvenIfItsBedIsOutOfSight()
    {
        var (_, book, host, home, alice, _) = MakeWorld();
        host.Rules.MountsAtHomeCap = 1;
        var bed = book.OnPropJoined(new(481), StablePieceKind.StrawBed, new(135, 0, 0), 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, null, Liveries.Default, null, wanders: true).Ok);
        host.Players.Add(new(120, 0, 0));
        home.Tick(1);
        var live = Assert.Single(home.Active);
        host.Bodies[live.Body] = (new(125, 0, 0), 0);
        live.WasWandering = true;
        live.Timer = 10;
        home.Tick(.05);
        host.Players[0] = default;
        var near = book.OnPropJoined(new(482), StablePieceKind.StrawBed, new(8, 0, 0), 0)!;
        Assert.True(book.Assign(alice, near.Id, Guid.NewGuid(), Mounts.Default, false, null, Liveries.Default, null).Ok);
        home.Tick(HomeLife.ScanEvery + .1);
        Assert.Equal(near.Id, Assert.Single(home.Active).Place.Id);
    }

    [Fact]
    public void OneUnspawnableBedCannotStarveEveryOtherMount()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        hh.Rules.MountsAtHomeCap = 1;
        hh.Players.Add(new(0, 0, 0));
        var bad = book.OnPropJoined(new(501), StablePieceKind.Stall, new(2, 0, 0), 0)!;
        var good = book.OnPropJoined(new(502), StablePieceKind.Stall, new(8, 0, 0), 0)!;
        foreach (var place in new[] { bad, good })
            Assert.True(book.Assign(alice, place.Id, Guid.NewGuid(), Mounts.Default, false, null, Mounts.Default.Coats[0].Key, null).Ok);
        hh.CannotSpawn = bad.Id;
        for (var i = 0; i < 4; i++) home.Tick(1);
        Assert.True(home.HasBodyAt(good.Id));
        hh.CannotSpawn = null;
        for (var i = 0; i < 70; i++) home.Tick(1);
        Assert.True(home.HasBodyAt(bad.Id));
        Assert.Single(hh.Bodies);
    }

    [Fact]
    public void CareClipsFollowAnimalDataBareOnlyFlatQuickWakeAndBedTroughOffsets()
    {
        // Verify per-animal shallow armor, low-drink armor and home geometry from mounts/*.json (ART-HANDOVER.md).
        var horse = Mounts.Find("horse")!;
        var pegasus = Mounts.Find("pegasus")!;
        var leopard = Mounts.Find("leopard")!;
        var fox = Mounts.Find("fox")!;

        Assert.True(Armour.CanLieDownIn(pegasus, "l1") && Armour.CanLieDownIn(pegasus, "l2") && Armour.CanLieDownIn(pegasus, "t1"));
        Assert.False(Armour.CanLieDownIn(pegasus, "t4"));
        Assert.False(Armour.CanDrinkLowIn(horse, "l3"));
        Assert.False(Armour.CanDrinkLowIn(pegasus, "l3"));
        Assert.True(Armour.CanDrinkLowIn(horse, "t1"));

        Assert.True(Armour.CanLieDownIn(leopard, "t1") && Armour.CanLieDownIn(leopard, "t4") && Armour.CanLieDownIn(leopard, "l2"));
        Assert.False(Armour.CanLieDownIn(fox, "t1") || Armour.CanLieDownIn(fox, "t4") || Armour.CanLieDownIn(fox, "l2"));
        Assert.True(Armour.CanLieDownIn(fox, null));

        Assert.Equal(22, horse.Home!.Clips.Count);
        Assert.Equal(22, pegasus.Home!.Clips.Count);
        Assert.Equal(20, leopard.Home!.Clips.Count);
        Assert.Equal(16, fox.Home!.Clips.Count);
        Assert.False(fox.Home.HasClip("nap"));
        Assert.False(fox.Home.HasClip("bed_flat"));
        Assert.Equal("sit_watch", fox.Home.DeepRestFallback);
        Assert.Equal("sit_watch", leopard.Home.DeepRestFallback);

        // Verify bed-back offset on Straw Bed (0.5 m horse/pegasus, 0.25 m leopard/fox) and trough stand distances.
        var (ph, book, hh, home, alice, aliceKey) = MakeWorld();
        var strawBed = book.OnPropJoined(new(601), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var waterTrough = book.OnPropJoined(new(602), StablePieceKind.WaterTrough, new(20, 0, 10), 0)!;
        var feedTrough = book.OnPropJoined(new(603), StablePieceKind.FeedTrough, new(20, 0, 14), 0)!;
        Assert.Equal(9.5, HomeLife.BedRestPoint(strawBed, horse).Z, 3);
        Assert.Equal(9.75, HomeLife.BedRestPoint(strawBed, fox).Z, 3);
        Assert.Equal(1.86, Math.Abs(HomeLife.StandPointBesideTrough(waterTrough, new(20, 0, 20), 1, horse.Home.DrinkStand).Z - 10), 3);
        Assert.Equal(1.81, Math.Abs(HomeLife.StandPointBesideTrough(waterTrough, new(20, 0, 20), 1, leopard.Home.DrinkStand).Z - 10), 3);
        Assert.Equal(1.82, Math.Abs(HomeLife.StandPointBesideTrough(feedTrough, new(20, 0, 20), 1, leopard.Home.EatStand).Z - 14), 3);
        Assert.Equal(1.88, Math.Abs(HomeLife.StandPointBesideTrough(waterTrough, new(20, 0, 20), 1, fox.Home.DrinkStand).Z - 10), 3);

        // Register all 22 care clip states + sit_watch in FakeStates to verify the full transition sequences.
        uint id = 2000;
        foreach (var clip in horse.Home.Clips.Keys.Append("sit_watch")) hh.FakeStates[clip] = ++id;

        var bareId = Guid.NewGuid();
        var shallowId = Guid.NewGuid();
        var foxId = Guid.NewGuid();
        var bed2 = book.OnPropJoined(new(604), StablePieceKind.Stall, new(16, 0, 10), 0)!;
        var bed3 = book.OnPropJoined(new(605), StablePieceKind.StrawBed, new(22, 0, 10), 0)!;
        Assert.True(book.Assign(alice, strawBed.Id, bareId, horse, false, "Bare", horse.Coats[0].Key, null).Ok);
        Assert.True(book.Assign(alice, bed2.Id, shallowId, horse, false, "Light", horse.Coats[0].Key, "l1").Ok);
        Assert.True(book.Assign(alice, bed3.Id, foxId, fox, false, "Vix", fox.Coats[0].Key, "t1").Ok);

        hh.Rules.MountsWearArmorAtHome = true; // Light wears l1 (shallow), Vix wears t1 (deep for fox), Bare is bare!
        hh.Players.Add(new(10, 0, 35));
        hh.IsNight = true;

        // Spawn all three bodies.
        for (var i = 0; i < 4; i++) home.Tick(HomeLife.ScanEvery + 0.1);
        var bareLive = home.Active.First(b => b.MountId == bareId);
        var shallowLive = home.Active.First(b => b.MountId == shallowId);
        var foxLive = home.Active.First(b => b.MountId == foxId);

        // Record clips played by Bare as night falls -> bed_down -> bed_drop -> bed_sleep -> bed_flat_in -> bed_flat.
        List<uint> bareClips = [];
        List<uint> shallowClips = [];
        List<uint> foxClips = [];
        for (var i = 0; i < 90; i++)
        {
            home.Tick(1.0);
            bareClips.Add(hh.LastClip[bareLive.Body]);
            shallowClips.Add(hh.LastClip[shallowLive.Body]);
            foxClips.Add(hh.LastClip[foxLive.Body]);
        }

        Assert.Contains(hh.FakeStates["bed_down"], bareClips);
        Assert.Contains(hh.FakeStates["bed_drop"], bareClips);
        Assert.Contains(hh.FakeStates["bed_sleep"], bareClips);
        Assert.Contains(hh.FakeStates["bed_flat_in"], bareClips);
        Assert.Equal(hh.FakeStates["bed_flat"], hh.LastClip[bareLive.Body]);

        // Shallow-armored horse sleeps in bed_sleep and NEVER plays bed_flat* (bare-only rule!).
        Assert.Contains(hh.FakeStates["bed_sleep"], shallowClips);
        Assert.DoesNotContain(hh.FakeStates["bed_flat_in"], shallowClips);
        Assert.DoesNotContain(hh.FakeStates["bed_flat"], shallowClips);

        // Armored fox (no nap*, deep armor) falls back to sit_watch and NEVER plays bed_sleep or nap!
        Assert.Contains(hh.FakeStates["sit_watch"], foxClips);
        Assert.DoesNotContain(hh.FakeStates["nap"], foxClips);
        Assert.DoesNotContain(hh.FakeStates["bed_sleep"], foxClips);

        // Player walks right up to Bare -> quick wake plays bed_flat_out -> bed_up_quick -> Standing!
        hh.Players[0] = new(10, 0, 11);
        List<uint> wakeClips = [];
        for (var i = 0; i < 12; i++)
        {
            home.Tick(0.5);
            wakeClips.Add(hh.LastClip[bareLive.Body]);
        }
        Assert.Contains(hh.FakeStates["bed_flat_out"], wakeClips);
        Assert.Contains(hh.FakeStates["bed_up_quick"], wakeClips);
        Assert.Equal(HomePosture.Standing, bareLive.Posture);
        Assert.False(bareLive.IsTransitioning);

        // Daytime hungry + thirsty bare mount walks to troughs and plays eat_trough_in -> eat_trough -> eat_trough_out & drink_in -> drink -> drink_out!
        hh.IsNight = false;
        hh.Cares[(aliceKey, bareId, false)] = new CareRecord { Food = 0.5, Water = 0.5, Rested = 1.0 };
        List<uint> troughClips = [];
        for (var i = 0; i < 200; i++)
        {
            home.Tick(0.5);
            troughClips.Add(hh.LastClip[bareLive.Body]);
        }
        Assert.Contains(hh.FakeStates["eat_trough_in"], troughClips);
        Assert.Contains(hh.FakeStates["eat_trough"], troughClips);
        Assert.Contains(hh.FakeStates["eat_trough_out"], troughClips);
        Assert.Contains(hh.FakeStates["drink_in"], troughClips);
        Assert.Contains(hh.FakeStates["drink"], troughClips);
        Assert.Contains(hh.FakeStates["drink_out"], troughClips);
    }

    [Fact]
    public void TheHomeVisibilityDistancesChangeWhileTheServerRuns()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        var bed = book.OnPropJoined(new EntityId(101), StablePieceKind.StrawBed, default, 0)!;
        book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, null);
        hh.Players.Add(new WorldPosition(55, 0, 0));
        hh.Rules = new HorseRules(new HorseSettings { Care = System.Text.Json.JsonSerializer.Deserialize<CareSettings>(
            """{"HomeLoadMeters":50,"HomeUnloadMeters":70}""")! });
        home.Tick(2);
        Assert.Equal(0, home.ActiveCount);
        hh.Players[0] = new(45, 0, 0);
        home.Tick(2);
        Assert.Equal(1, home.ActiveCount);
        hh.Players[0] = new(75, 0, 0);
        home.Tick(2);
        Assert.Equal(0, home.ActiveCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangingArmorWhileTheBodyAppearsUpdatesTheActualLook(bool wear)
    {
        var (_, book, host, home, alice, _) = MakeWorld();
        var bed = book.OnPropJoined(new(101), StablePieceKind.Stall, default, 0)!;
        book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, "t7");
        host.Players.Add(new(10, 0, 10));
        host.Rules.MountsWearArmorAtHome = !wear;
        host.DuringSpawn = () => host.Rules.MountsWearArmorAtHome = wear;
        home.Tick(1);
        home.Tick(1);
        Assert.Contains((home.Active.Single().Body, wear), host.ArmorSyncs);
        Assert.Equal("t7", bed.Record.MountArmor);
    }

    [Fact]
    public void PostureQueueHandlesMidTransitionRetireHeldMealLockAndArmorChangeWhileLying()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var horse = Mounts.Default;
        uint stateId = 3000;
        foreach (var clip in horse.Home!.Clips.Keys) hh.FakeStates[clip] = ++stateId;

        var bed = book.OnPropJoined(new(701), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var feed = book.OnPropJoined(new(702), StablePieceKind.FeedTrough, new(16, 0, 10), 0)!;
        var mountId = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, mountId, horse, false, "Star", horse.Coats[0].Key, "t7").Ok);

        // 1. Mid-transition armor toggle while bed_down is running: cancels bed_down immediately instead of finishing into the ground!
        hh.Players.Add(new(10, 0, 35));
        hh.IsNight = true;
        hh.Rules.MountsWearArmorAtHome = false;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);
        for (var i = 0; i < 25 && live.ActiveClip != "bed_down"; i++) home.Tick(1.0);
        Assert.Equal("bed_down", live.ActiveClip);
        Assert.True(live.Posture is HomePosture.BedRest or HomePosture.BedSleep);

        hh.Rules.MountsWearArmorAtHome = true; // deep t7 armor turns on mid-bed_down!
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.Napping, live.Routine);
        Assert.Equal(HomePosture.Napping, live.Posture);
        Assert.Equal("nap_in", live.ActiveClip); // cancelled bed_down cleanly and moved straight to nap_in!

        // 2. Body retired in the middle of a transition clip clears queue cleanly and respawns fresh in Standing.
        var retiredBody = live.Body;
        home.VacateForCall(aliceKey, mountId, false, new(10, 0, 12));
        Assert.Equal(0, home.ActiveCount);
        Assert.Null(live.ActiveClip);
        Assert.Empty(live.PendingClips);
        Assert.Equal(HomePosture.Standing, live.Posture);
        Assert.DoesNotContain(retiredBody, hh.Bodies.Keys);

        // 3. Meal lock held while walking to Feed Trough: never acquires or clears the lock and never plays eat_trough!
        hh.IsNight = false;
        hh.Rules.MountsWearArmorAtHome = false;
        var care = hh.Cares[(aliceKey, mountId, false)] = new CareRecord { Food = 0.5, Water = 1.0, Rested = 1.0 };
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live2 = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, live2.Routine);

        care.TakingMeal = true; // held by hand-feed or runaway while the animal walks to the trough
        List<uint> lockedClips = [];
        for (var i = 0; i < 80; i++)
        {
            home.Tick(0.25);
            if (hh.LastClip.TryGetValue(live2.Body, out var cid)) lockedClips.Add(cid);
        }
        Assert.True(care.TakingMeal);
        Assert.Equal(0, hh.TroughTakes);
        Assert.DoesNotContain(hh.FakeStates["eat_trough_in"], lockedClips);
        Assert.DoesNotContain(hh.FakeStates["eat_trough"], lockedClips);

        // Once the external lock releases, the next visit walks over and eats normally.
        care.TakingMeal = false;
        for (var i = 0; i < 120; i++) home.Tick(0.25);
        Assert.True(hh.TroughTakes >= 1);
        Assert.True(care.Food > 0.7);
    }

    [Fact]
    public void ScorpionReusesExistingLyingStatesWithoutBedDropOrWakeAndDragonHomeFallsBackWhileUnwired()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var scorpion = Mounts.Find("scorpion")!;
        Assert.NotNull(scorpion.Home);
        foreach (var clip in scorpion.Home!.Clips.Keys)
            if (LiveCare.StateIdOf(scorpion, clip) is { } id) hh.FakeStates[clip] = id;

        // 1. Scorpion on Wide Straw Bed at night: plays its own bed_down, skips absent bed_drop, rests/sleeps in lie, wakes with bed_up_quick (get_up).
        var bed = book.OnPropJoined(new(801), StablePieceKind.WideStrawBed, new(10, 0, 10), 0)!;
        var scorpId = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, scorpId, scorpion, false, "Pinch", scorpion.Coats[0].Key, null).Ok);

        hh.Players.Add(new(10, 0, 35));
        hh.IsNight = true;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var scorp = Assert.Single(home.Active);
        // A random daytime nap can also start bed_down before the night delay expires.
        scorp.NightDelay = 0;
        for (var i = 0; i < 25 && scorp.ActiveClip != "bed_down"; i++) home.Tick(1.0);
        Assert.Equal("bed_down", scorp.ActiveClip);
        Assert.Empty(scorp.PendingClips); // no bed_drop -> goes straight into bed_sleep (lie)

        // Finish bed_down (3.2 s) -> lands cleanly in BedSleep showing existing "lie" state.
        for (var i = 0; i < 15; i++) home.Tick(0.25);
        Assert.Null(scorp.ActiveClip);
        Assert.Equal(HomePosture.BedSleep, scorp.Posture);
        Assert.Equal(LiveCare.StateIdOf(scorpion, "bed_sleep"), hh.LastClip[scorp.Body]);

        // Player walks close -> wakes with bed_up_quick (get_up), no bed_wake needed!
        hh.Players[0] = new(10, 0, 11);
        home.Tick(0.25);
        Assert.Equal("bed_up_quick", scorp.ActiveClip);
        Assert.Equal(LiveCare.StateIdOf(scorpion, "bed_up_quick"), hh.LastClip[scorp.Body]);

        // 2. DragonHome specs (all 16 wired), empty-Wired fallback, heavy moments and short-end trough stand point.
        Assert.Equal(16, DragonHome.Clips.Count);
        Assert.Equal(DragonHome.Clips.Keys.Order(StringComparer.Ordinal), DragonHome.Wired.Order(StringComparer.Ordinal));
        var emptyWired = new HashSet<string>(StringComparer.Ordinal);
        Assert.Equal(OwnGround.Lie, DragonHome.ResolveClip("bed_sleep", HomePosture.BedSleep, emptyWired));
        Assert.Equal(OwnGround.Stand, DragonHome.ResolveClip("drink", HomePosture.Drinking, emptyWired));
        var sleepClip = DragonHome.ResolveClip("bed_sleep", HomePosture.BedSleep);
        Assert.Equal("bed_sleep", sleepClip.Name);
        Assert.True(sleepClip.Loops);
        Assert.Equal(0.4f, sleepClip.Fades);
        Assert.Contains(DragonHome.CrossedMoments("bed_down", 5.20, 5.30), m => m.What == "left_hand" && Math.Abs(m.At - 5.25) < 1e-6);

        var trough = book.OnPropJoined(new(802), StablePieceKind.WaterTrough, new(20, 0, 10), 0)!;
        var stand = DragonHome.StandPointAtTrough(trough, new(30, 0, 10));
        Assert.Equal(20 + DragonHome.TroughStand, stand.X, 4);
        Assert.Equal(10, stand.Z, 4);

        // Roost dragon at night with wired clips: plays bed_down -> bed_drop -> bed_sleep and wakes through bed_wake -> bed_up_quick -> Standing.
        var roost = book.OnPropJoined(new(803), StablePieceKind.Roost, new(40, 0, 10), 0)!;
        var dragId = Guid.NewGuid();
        Assert.True(book.Assign(alice, roost.Id, dragId, null, true, "Ember", DragonBook.Names[0], DragonArmor.Key).Ok);
        hh.Players[0] = new(40, 0, 35);
        hh.IsNight = true;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var drag = home.BodyOf(aliceKey, dragId, true)!;
        for (var i = 0; i < 100 && drag.Routine != HomeRoutine.Sleeping; i++) home.Tick(0.25);
        Assert.Equal(HomeRoutine.Sleeping, drag.Routine);
        Assert.Equal(HomePosture.BedSleep, drag.Posture);
        // During the staggered night delay she can already have lain down for a nap.
        // In that case the transition into sleep picks up at bed_drop.
        Assert.Contains("bed_down", hh.DragonClipsSeen);
        for (var i = 0; i < 80 && drag.IsTransitioning; i++) home.Tick(0.25);
        Assert.Null(drag.ActiveClip);
        Assert.Equal("bed_sleep", hh.LastDragonClip[drag.Body]);
        Assert.True(hh.DragonClipsSeen.IndexOf("bed_drop") > hh.DragonClipsSeen.IndexOf("bed_down"));

        hh.Players[0] = new(40, 0, 12); // owner approaches within WakePlayerDistance -> bed_wake -> bed_up_quick -> Standing
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.Standing, drag.Routine);
        Assert.Equal(HomePosture.Standing, drag.Posture);
        Assert.Equal("bed_wake", drag.ActiveClip);
        for (var i = 0; i < 60 && drag.IsTransitioning; i++) home.Tick(0.25);
        Assert.Null(drag.ActiveClip);

        // With an empty Wired list, the roost dragon still falls back cleanly to Lie/Stand without transition clips stalling her.
        home.VacateForCall(aliceKey, dragId, true, null);
        home.DragonClipsWired = emptyWired;
        hh.Players[0] = new(40, 0, 35);
        home.Tick(HomeLife.ScanEvery + 0.1);
        var unwiredDrag = home.BodyOf(aliceKey, dragId, true)!;
        for (var i = 0; i < 25 && unwiredDrag.Routine != HomeRoutine.Sleeping; i++) home.Tick(1.0);
        Assert.Equal(HomeRoutine.Sleeping, unwiredDrag.Routine);
        Assert.Equal(HomePosture.BedSleep, unwiredDrag.Posture);
        Assert.Null(unwiredDrag.ActiveClip);
        hh.Players[0] = new(40, 0, 12);
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.Standing, unwiredDrag.Routine);
        Assert.Equal(HomePosture.Standing, unwiredDrag.Posture);
        Assert.Null(unwiredDrag.ActiveClip);
    }

    [Fact]
    public void DataDrivenPreLieSpinAndKneadAndOccasionalRestActWorkWithoutNamingAnyAnimal()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var leopard = Mounts.Find("leopard")!;
        Assert.NotNull(leopard.Home);
        Assert.Equal(2, leopard.Home!.BeforeLie.Count);
        Assert.Equal(("bed_spin", 1, 1, true), (leopard.Home.BeforeLie[0].Clip, leopard.Home.BeforeLie[0].MinLoops, leopard.Home.BeforeLie[0].MaxLoops, leopard.Home.BeforeLie[0].NoCut));
        Assert.Equal(("bed_knead", 1, 3, false), (leopard.Home.BeforeLie[1].Clip, leopard.Home.BeforeLie[1].MinLoops, leopard.Home.BeforeLie[1].MaxLoops, leopard.Home.BeforeLie[1].NoCut));
        Assert.Equal("bed_knead_down", leopard.Home.BeforeLieDown);
        Assert.Equal(4.8, leopard.Home.DurationOf("bed_spin"), 6);
        Assert.Equal(4.1, leopard.Home.DurationOf("bed_knead"), 6);
        Assert.Equal(3.6, leopard.Home.DurationOf("bed_knead_down"), 6);
        Assert.Equal(3.6, leopard.Home.DurationOf("bed_knead_low"), 6);
        Assert.Single(leopard.Home.WhileResting);
        Assert.Equal("bed_knead_low", leopard.Home.WhileResting[0].Clip);
        // Cooked and wired for the live leopard:
        Assert.NotNull(LiveCare.StateIdOf(leopard, "bed_spin"));
        Assert.NotNull(LiveCare.StateIdOf(leopard, "bed_knead"));
        Assert.NotNull(LiveCare.StateIdOf(leopard, "bed_knead_down"));
        Assert.NotNull(LiveCare.StateIdOf(leopard, "bed_knead_low"));
        // Animals without the lists stay empty and behave as before:
        Assert.Empty(Mounts.Default.Home!.BeforeLie);
        Assert.Null(Mounts.Default.Home.BeforeLieDown);
        Assert.Empty(Mounts.Default.Home.WhileResting);

        // Register all leopard home clips (including the 4 upcoming ones) in the fake host to verify full queue behavior.
        uint id = 5000;
        foreach (var clip in leopard.Home.Clips.Keys) hh.FakeStates[clip] = ++id;

        var bed = book.OnPropJoined(new(901), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var leoId = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, leoId, leopard, false, "Mochi", leopard.Coats[0].Key, null).Ok);

        hh.Players.Add(new(10, 0, 35));
        hh.IsNight = true;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);

        // 1. Lying down after the ritual plays bed_spin -> bed_knead (1..3 loops) -> bed_knead_down (NOT bed_down) -> bed_drop -> bed_sleep!
        for (var i = 0; i < 25 && live.ActiveClip != "bed_spin"; i++) home.Tick(1.0);
        Assert.Equal("bed_spin", live.ActiveClip);
        Assert.True(live.ActiveNoCut);
        var firstKneads = live.PendingClips.Count(c => c.Clip == "bed_knead");
        Assert.InRange(firstKneads, 1, 3);
        Assert.Contains(live.PendingClips, c => c.Clip == "bed_knead_down");
        Assert.DoesNotContain(live.PendingClips, c => c.Clip == "bed_down");

        // Advance through spin + knead + bed_knead_down + bed_drop -> lands in BedSleep.
        List<string> sequence = ["bed_spin"];
        for (var i = 0; i < 160 && live.IsTransitioning; i++)
        {
            home.Tick(0.25);
            if (live.ActiveClip is { } c && sequence[^1] != c) sequence.Add(c);
        }
        Assert.Equal(["bed_spin", "bed_knead", "bed_knead_down", "bed_drop"], sequence);
        Assert.Equal(HomePosture.BedSleep, live.Posture);

        // 2. Wake up at dawn, then lie down again at night -> knead loop count differs from the first time!
        hh.IsNight = false;
        for (var i = 0; i < 80 && (live.Posture != HomePosture.Standing || live.IsTransitioning); i++) home.Tick(0.25);
        Assert.Equal(HomePosture.Standing, live.Posture);
        Assert.False(live.IsTransitioning);

        hh.IsNight = true;
        for (var i = 0; i < 30 && live.ActiveClip != "bed_spin"; i++) home.Tick(1.0);
        Assert.Equal("bed_spin", live.ActiveClip);
        var secondKneads = live.PendingClips.Count(c => c.Clip == "bed_knead");
        Assert.InRange(secondKneads, 1, 3);
        Assert.NotEqual(firstKneads, secondKneads);

        // 3. Owner walks up in the middle of bed_knead -> finishes the current loop cleanly and blends to idle (Standing, no bed_knead_down / bed_up)!
        for (var i = 0; i < 25 && live.ActiveClip != "bed_knead"; i++) home.Tick(0.25);
        Assert.Equal("bed_knead", live.ActiveClip);
        Assert.False(live.ActiveNoCut);
        hh.Players[0] = new(10, 0, 11); // within WakePlayerDistance!
        home.Tick(0.25);
        Assert.Equal("bed_knead", live.ActiveClip); // still finishing current loop, not cut mid-loop!
        Assert.Empty(live.PendingClips); // remaining kneads and bed_knead_down dropped!
        Assert.Equal(HomePosture.Standing, live.Posture);

        for (var i = 0; i < 25 && live.ActiveClip is not null; i++) home.Tick(0.25);
        Assert.Null(live.ActiveClip);
        Assert.Equal(HomePosture.Standing, live.Posture);

        // 4. Called away in the middle of bed_spin while in view -> NEVER cuts bed_spin! Drops remaining ritual, finishes bed_spin, then vacates!
        hh.Players[0] = new(10, 0, 35);
        for (var i = 0; i < 30 && live.ActiveClip != "bed_spin"; i++) home.Tick(1.0);
        Assert.Equal("bed_spin", live.ActiveClip);
        var callerPos = new WorldPosition(10, 0, 15);
        var waitCall = home.VacateForCallAsync(aliceKey, leoId, false, () => callerPos);
        Assert.False(waitCall.IsCompleted);
        Assert.Equal(1, home.ActiveCount);
        Assert.Equal("bed_spin", live.ActiveClip);
        Assert.Empty(live.PendingClips);

        // Ticking midway through bed_spin keeps driving ONLY bed_spin without despawning or entering bed_knead.
        home.Tick(1.0);
        Assert.False(waitCall.IsCompleted);
        Assert.Equal(1, home.ActiveCount);
        Assert.Equal("bed_spin", live.ActiveClip);
        Assert.Equal(hh.FakeStates["bed_spin"], hh.LastClip[live.Body]);

        // Once bed_spin finishes (4.8 s total), the home body vacates immediately and returns the bed spot for the nearby caller.
        for (var i = 0; i < 25 && !waitCall.IsCompleted; i++) home.Tick(0.25);
        Assert.True(waitCall.IsCompletedSuccessfully);
        Assert.NotNull(waitCall.Result);
        Assert.Equal(0, home.ActiveCount);
        Assert.Empty(hh.Bodies);

        // 5. Called mid-bed_knead (no_cut = false) vacates immediately; called mid-bed_spin with nobody in view also vacates immediately.
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live2 = Assert.Single(home.Active);
        for (var i = 0; i < 30 && live2.ActiveClip != "bed_spin"; i++) home.Tick(1.0);
        for (var i = 0; i < 25 && live2.ActiveClip != "bed_knead"; i++) home.Tick(0.25);
        Assert.Equal("bed_knead", live2.ActiveClip);
        var kneadCall = home.VacateForCallAsync(aliceKey, leoId, false, () => new WorldPosition(10, 0, 15));
        Assert.True(kneadCall.IsCompletedSuccessfully);
        Assert.NotNull(kneadCall.Result);
        Assert.Equal(0, home.ActiveCount);

        // Mid-bed_spin with caller far away (> FarAway) while ANOTHER viewer watches: waits for bed_spin to finish, then returns null (gallop arrival).
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live3 = Assert.Single(home.Active);
        for (var i = 0; i < 30 && live3.ActiveClip != "bed_spin"; i++) home.Tick(1.0);
        var farCall = home.VacateForCallAsync(aliceKey, leoId, false, () => new WorldPosition(200, 0, 200));
        Assert.False(farCall.IsCompleted);
        for (var i = 0; i < 25 && !farCall.IsCompleted; i++) home.Tick(0.25);
        Assert.True(farCall.IsCompletedSuccessfully);
        Assert.Null(farCall.Result);
        Assert.Equal(0, home.ActiveCount);

        // Mid-bed_spin with NO players in view -> vacates immediately without waiting.
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live4 = Assert.Single(home.Active);
        for (var i = 0; i < 30 && live4.ActiveClip != "bed_spin"; i++) home.Tick(1.0);
        hh.Players.Clear();
        var unseenCall = home.VacateForCallAsync(aliceKey, leoId, false, () => new WorldPosition(200, 0, 200));
        Assert.True(unseenCall.IsCompletedSuccessfully);
        Assert.Equal(0, home.ActiveCount);
        hh.Players.Add(new(10, 0, 35));

        // Reset while waiting on a no_cut clip completes the waiter cleanly (never hangs!).
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live5 = Assert.Single(home.Active);
        for (var i = 0; i < 30 && live5.ActiveClip != "bed_spin"; i++) home.Tick(1.0);
        var resetCall = home.VacateForCallAsync(aliceKey, leoId, false, () => new WorldPosition(10, 0, 15));
        Assert.False(resetCall.IsCompleted);
        home.Reset();
        Assert.True(resetCall.IsCanceled);

        // Deepening BedRest -> BedSleep mid-bed_spin keeps bed_knead_down (never swaps back to bed_down) and appends bed_drop.
        hh.IsNight = false;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var deepen = Assert.Single(home.Active);
        for (var i = 0; i < 60 && deepen.ActiveClip != "bed_spin"; i++)
        {
            if (deepen.Routine != HomeRoutine.Napping) deepen.Timer = 0;
            home.Tick(0.25);
        }
        Assert.Equal("bed_spin", deepen.ActiveClip);
        Assert.Equal(HomePosture.BedRest, deepen.Posture);
        hh.IsNight = true;
        deepen.NightDelay = 0;
        home.Tick(0.25);
        Assert.Equal("bed_spin", deepen.ActiveClip);
        Assert.Equal(HomePosture.BedSleep, deepen.Posture);
        Assert.Contains(deepen.PendingClips, c => c.Clip == "bed_knead_down");
        Assert.Contains(deepen.PendingClips, c => c.Clip == "bed_drop");
        Assert.DoesNotContain(deepen.PendingClips, c => c.Clip == "bed_down");
        home.VacateForCall(aliceKey, leoId, false, null);

        // Deepening BedRest -> BedSleep mid-bed_knead_down finishes bed_knead_down smoothly and appends bed_drop.
        hh.IsNight = false;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var deepenDown = Assert.Single(home.Active);
        for (var i = 0; i < 60 && deepenDown.ActiveClip != "bed_spin"; i++)
        {
            if (deepenDown.Routine != HomeRoutine.Napping) deepenDown.Timer = 0;
            home.Tick(0.25);
        }
        for (var i = 0; i < 90 && deepenDown.ActiveClip != "bed_knead_down"; i++) home.Tick(0.25);
        Assert.Equal("bed_knead_down", deepenDown.ActiveClip);
        Assert.Equal(HomePosture.BedRest, deepenDown.Posture);
        hh.IsNight = true;
        deepenDown.NightDelay = 0;
        home.Tick(0.25);
        Assert.Equal("bed_knead_down", deepenDown.ActiveClip);
        Assert.Equal(HomePosture.BedSleep, deepenDown.Posture);
        Assert.Contains(deepenDown.PendingClips, c => c.Clip == "bed_drop");
        home.VacateForCall(aliceKey, leoId, false, null);

        // 6. Without playable ritual clips (from idle), lying down stays bed_down even if bed_knead_down is present!
        hh.FakeStates.Remove("bed_spin");
        hh.FakeStates.Remove("bed_knead");
        home.Tick(HomeLife.ScanEvery + 0.1);
        var noRitual = Assert.Single(home.Active);
        for (var i = 0; i < 30 && noRitual.ActiveClip != "bed_down"; i++) home.Tick(1.0);
        Assert.Equal("bed_down", noRitual.ActiveClip);
        Assert.DoesNotContain(noRitual.PendingClips, c => c.Clip == "bed_knead_down");
        home.VacateForCall(aliceKey, leoId, false, null);

        // Restore ritual clips and verify mid-bed_knead_down wake cancels cleanly without finishing into the ground.
        hh.FakeStates["bed_spin"] = ++id;
        hh.FakeStates["bed_knead"] = ++id;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var cancelDown = Assert.Single(home.Active);
        for (var i = 0; i < 30 && cancelDown.ActiveClip != "bed_spin"; i++) home.Tick(1.0);
        for (var i = 0; i < 90 && cancelDown.ActiveClip != "bed_knead_down"; i++) home.Tick(0.25);
        Assert.Equal("bed_knead_down", cancelDown.ActiveClip);
        hh.Players[0] = new(10, 0, 11);
        home.Tick(0.25);
        Assert.Null(cancelDown.ActiveClip);
        Assert.Equal(HomePosture.Standing, cancelDown.Posture);
        home.VacateForCall(aliceKey, leoId, false, null);

        // 7. While resting awake in BedRest, bed_knead_low plays occasionally (at most once every few minutes).
        hh.Players[0] = new(10, 0, 35);
        hh.IsNight = false;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var rested = Assert.Single(home.Active);
        rested.Routine = HomeRoutine.Napping;
        rested.Posture = HomePosture.BedRest;
        rested.Timer = 600;
        var lowPlays = 0;
        var wasLow = false;
        for (var i = 0; i < 420; i++) // 420 s (7 min) -> should play 1 or 2 times, never every few seconds!
        {
            home.Tick(1.0);
            rested.Timer = 600;
            var nowLow = rested.ActiveClip == "bed_knead_low";
            if (nowLow && !wasLow) lowPlays++;
            wasLow = nowLow;
        }
        Assert.InRange(lowPlays, 1, 2);
    }

    [Theory]
    [InlineData("bed_down", 7.5)]
    [InlineData("bed_rest", 13.0)]
    [InlineData("bed_drop", 5.5)]
    [InlineData("bed_wake", 4.4)]
    public void TheRoostUsesTheRevisedNeckTimingsBeforeBlendingOut(string clip, double seconds)
    {
        var wired = new HashSet<string>(DragonHome.Clips.Keys);
        Assert.Equal(seconds, DragonHome.DurationOf(clip));
        Assert.Equal(seconds, DragonHome.ResolveClip(clip, HomePosture.BedRest, wired).Seconds);
    }

    [Fact]
    public void TheRoostNeverUsesTheDefaultMountsRollOntoItsSide()
    {
        var (_, book, host, home, alice, _) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.Roost, default, 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), null, true, "Ember", DragonBook.Names[0], null).Ok);
        host.FakeStates["bed_flat"] = 1;
        host.Players.Add(new(0, 0, 30));
        host.IsNight = true;
        for (var i = 0; i < 180; i++) home.Tick(0.5);
        Assert.Equal(HomePosture.BedSleep, Assert.Single(home.Active).Posture);
    }

    [Theory]
    [InlineData("leaves")]
    [InlineData("food")]
    public void WakingFinishesGettingUpBeforeTheNextTripOrBedtime(string change)
    {
        var (_, book, host, home, alice, owner) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, id, Mounts.Default, false, null, Liveries.Default, null).Ok);
        foreach (var clip in Mounts.Default.Home!.Clips.Keys) host.FakeStates[clip] = 1;
        host.Players.Add(new(0, 0, 30));
        host.IsNight = true;
        home.Tick(1);
        var live = Assert.Single(home.Active);
        live.NightDelay = 0;
        home.Tick(0.1);
        for (var i = 0; i < 60 && live.IsTransitioning; i++) home.Tick(0.25);
        Assert.Equal(HomePosture.BedSleep, live.Posture);
        host.Players.Add(default);
        home.Tick(0.25);
        Assert.Equal("bed_wake", live.ActiveClip);
        Assert.Contains(live.PendingClips, c => c.Clip == "bed_up_quick");
        if (change == "leaves") host.Players.RemoveAt(1);
        else
        {
            book.OnPropJoined(new(2), StablePieceKind.FeedTrough, new(5, 0, 0), 0);
            host.Cares[(owner, id, false)] = new CareRecord { Food = 0.1 };
        }
        home.Tick(0.25);
        Assert.Equal("bed_up_quick", Assert.Single(live.PendingClips).Clip);
        for (var i = 0; i < 16 && live.ActiveClip == "bed_wake"; i++) home.Tick(0.25);
        Assert.Equal("bed_up_quick", live.ActiveClip);
    }

    [Fact]
    public void ASecondVisitorCannotEatFromAnEmptiedTrough()
    {
        var (_, book, host, home, alice, owner) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        var feed = book.OnPropJoined(new(2), StablePieceKind.FeedTrough, new(8, 0, 0), 0)!;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, id, Mounts.Default, false, null, Liveries.Default, null).Ok);
        var care = host.Cares[(owner, id, false)] = new CareRecord { Food = 0.3 };
        host.Players.Add(default);
        home.Tick(1);
        var live = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, live.Routine);
        host.Empty.Add(feed.LiveEntity);
        host.Bodies[live.Body] = (live.TargetPoint, 0);
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.ReturningToBed, live.Routine);
        Assert.False(care.TakingMeal);
        Assert.Equal(0.3, care.Food);
    }

    [Fact]
    public void LosingTheCallerPositionAtTheEndOfATurnCannotHangTheCall()
    {
        var (_, book, host, home, alice, owner) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, id, Mounts.Default, false, null, Liveries.Default, null).Ok);
        host.Players.Add(default);
        home.Tick(1);
        var live = Assert.Single(home.Active);
        live.ActiveClip = "turn";
        live.ActiveNoCut = true;
        live.ActiveClipLeft = 0.2;
        var call = home.VacateForCallAsync(owner, id, false, () => throw new KilnUnavailableException("kiln.players"));
        Assert.False(call.IsCompleted);
        home.Tick(0.25);
        Assert.True(call.IsCompleted);
        Assert.IsType<KilnUnavailableException>(call.Exception?.InnerException);
        Assert.Empty(host.Bodies);
        Assert.Empty(home.Active);
    }

    [Fact]
    public void StoppingTheWorldCancelsTheCallBeforeTheKeeperIsReset()
    {
        var (_, book, host, home, alice, owner) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, id, Mounts.Default, false, null, Liveries.Default, null).Ok);
        host.Players.Add(default);
        home.Tick(1);
        var live = Assert.Single(home.Active);
        live.ActiveClip = "turn";
        live.ActiveNoCut = true;
        live.ActiveClipLeft = 2;
        var call = home.VacateForCallAsync(owner, id, false, () => default);
        Assert.False(call.IsCompleted);
        home.Reset();
        Assert.True(call.IsCanceled);
        Assert.Empty(host.Bodies);
        home.Tick(1);
        Assert.NotSame(live, Assert.Single(home.Active));
    }

    [Fact]
    public void AnArmoredMountNapsAllNightAndWakesForAVisitor()
    {
        var (_, book, host, home, alice, _) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, null, Liveries.Default, "t7").Ok);
        host.Rules.MountsWearArmorAtHome = true;
        host.Players.Add(new(0, 0, 30));
        host.IsNight = true;
        home.Tick(1);
        var live = Assert.Single(home.Active);
        live.NightDelay = 0;
        for (var i = 0; i < 400; i++)
        {
            home.Tick(0.5);
            Assert.Equal(HomeRoutine.Napping, live.Routine);
        }
        host.Players.Add(default);
        home.Tick(0.5);
        Assert.Equal(HomeRoutine.Standing, live.Routine);
    }

    [Theory]
    [InlineData("bed_spin")]
    [InlineData("bed_knead_down")]
    public void AnIncompleteRitualUsesTheOrdinaryLieDown(string missing)
    {
        var (_, book, host, home, alice, _) = MakeWorld();
        var mount = Mounts.Find("leopard")!;
        foreach (var clip in mount.Home!.Clips.Keys)
            if (clip != missing) host.FakeStates[clip] = 1;
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), mount, false, null, mount.Coats[0].Key, null).Ok);
        host.Players.Add(new(0, 0, 30));
        host.IsNight = true;
        home.Tick(1);
        var live = Assert.Single(home.Active);
        live.NightDelay = 0;
        home.Tick(0.25);
        Assert.Equal("bed_down", live.ActiveClip);
        Assert.Contains(live.PendingClips, c => c.Clip == "bed_drop");
    }

    [Fact]
    public void APlaceHasMoreThanOneDaytimeRoutine()
    {
        var (places, book, host, home, alice, _) = MakeWorld();
        places.Record.Places.Add(new PlaceRecord
        {
            Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            Block = StableBlocks.Of(StablePieceKind.Stall).Block,
        });
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        Assert.Equal(places.Record.Places[0].Id, bed.Id);
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, null, Liveries.Default, null).Ok);
        host.Players.Add(new(0, 0, 30));
        home.Tick(1);
        var live = Assert.Single(home.Active);
        var seen = new HashSet<HomeRoutine>();
        for (var i = 0; i < 40; i++)
        {
            live.Timer = 0;
            home.Tick(0.25);
            seen.Add(live.Routine);
        }
        Assert.Contains(HomeRoutine.Napping, seen);
        Assert.Contains(HomeRoutine.Grazing, seen);
    }

    [Theory]
    [InlineData("gone")]
    [InlineData("unloaded")]
    [InlineData("travel")]
    public void OnlyTheCurrentCallerGetsTheBedSpotEvenWithAnotherPlayerWatching(string change)
    {
        var (_, book, host, home, alice, owner) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, id, Mounts.Default, false, null, Liveries.Default, null).Ok);
        host.Players.Add(default);
        host.Players.Add(new(0, 0, 10));
        home.Tick(1);
        var live = Assert.Single(home.Active);
        live.ActiveClip = "turn";
        live.ActiveNoCut = true;
        live.ActiveClipLeft = 2;
        var call = home.VacateForCallAsync(owner, id, false, () => host.Players[0]);
        Assert.False(call.IsCompleted);
        host.Players[0] = new(500, 0, 500);
        if (change == "gone") book.ReleaseMount(owner, id, false);
        else if (change == "unloaded") book.OnPropLeft(bed.LiveEntity);
        else
        {
            home.Tick(0.5);
            Assert.False(call.IsCompleted);
            home.Tick(1.5);
        }
        home.Tick(0.1);
        Assert.True(call.IsCompletedSuccessfully);
        Assert.Null(call.Result);
        Assert.Empty(host.Bodies);
    }

    [Fact]
    public void DragonWalksToTroughShortEndEatsDrinksReturnsAndLiesDownWhenWayIsFree()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.Rules = new HorseRules { MountsNeedCare = true, MountsLiveAtTheirPlace = true, CareTroughReachMeters = 32 };

        var roost = book.OnPropJoined(new(1101), StablePieceKind.Roost, new(10, 0, 10), 0)!;
        // Feed trough at (35, 0, 10), yaw = 0 -> short ends along X at 35 +/- DragonHome.TroughStand.
        var feed = book.OnPropJoined(new(1102), StablePieceKind.FeedTrough, new(35, 0, 10), 0)!;
        var water = book.OnPropJoined(new(1103), StablePieceKind.WaterTrough, new(35, 0, 22), 0)!;
        var dragId = Guid.NewGuid();
        Assert.True(book.Assign(alice, roost.Id, dragId, null, true, "Ember", DragonBook.Names[0], DragonArmor.Key).Ok);

        // Player watches from far outside bystander clearance so she has an open courtyard.
        hh.Players.Add(new(10, 0, 45));
        var care = hh.Cares[(aliceKey, dragId, true)] = new CareRecord { Food = 1.0, Water = 1.0, Rested = 1.0 };
        hh.IsNight = false;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);
        var roostPos = live.At;

        // Put her down resting on the roost first, then make her hungry -> she must get up (bed_up), walk to the short end, eat, exit, and walk back!
        live.Routine = HomeRoutine.Napping;
        live.Posture = HomePosture.BedRest;
        care.Food = 0.3;
        hh.DragonClipsSeen.Clear();

        home.Tick(0.25);
        Assert.Equal(HomeRoutine.WalkToFeed, live.Routine);
        Assert.Equal("bed_up", live.ActiveClip);
        Assert.Equal(35.0 - DragonHome.TroughStand, live.TargetPoint.X, 3);
        Assert.Equal(10.0, live.TargetPoint.Z, 3);
        // Stays planted at the roost while bed_up runs!
        home.Tick(0.25);
        Assert.Equal(roostPos, hh.Bodies[live.Body].At);

        // Advance until she walks to the trough, eats there, and returns to the roost.
        var sawWalk = false;
        var sawEatAtTrough = false;
        var sawEatClip = false;
        var sawReturn = false;
        for (var i = 0; i < 400; i++)
        {
            home.Tick(0.25);
            Assert.Equal(0.0, hh.Bodies[live.Body].At.Y, 6); // never flies!
            if (live.Routine == HomeRoutine.WalkToFeed && hh.LastDragonClip.GetValueOrDefault(live.Body) == "walk") sawWalk = true;
            if (live.Routine == HomeRoutine.EatingAtTrough)
            {
                sawEatAtTrough = true;
                Assert.True(Flat.Of(live.At).To(Flat.Of(live.TargetPoint)) <= DragonHome.ArriveDistance + 0.1);
                if (hh.LastDragonClip.GetValueOrDefault(live.Body) is "eat_trough_in" or "eat_trough") sawEatClip = true;
            }
            if (live.Routine == HomeRoutine.ReturningToBed) sawReturn = true;
            if (sawReturn && live.Routine == HomeRoutine.Standing && Flat.Of(live.At).To(Flat.Of(roostPos)) <= DragonHome.RoostArriveDistance) break;
        }
        Assert.True(sawWalk);
        Assert.True(sawEatAtTrough);
        Assert.True(sawEatClip);
        Assert.True(sawReturn);
        Assert.True(hh.TroughTakes >= 1);
        Assert.Equal(0.55, care.Food, 3);
        Assert.True(Flat.Of(live.At).To(Flat.Of(roostPos)) <= DragonHome.RoostArriveDistance);
        Assert.Contains("bed_up", hh.DragonClipsSeen);
        Assert.Contains("eat_trough_in", hh.DragonClipsSeen);
        Assert.Contains("eat_trough_out", hh.DragonClipsSeen);

        // Now make her thirsty (with full food) -> walks to Water Trough's short end, drinks with drink_* clips, returns to roost, and at night lies down to sleep!
        care.Food = 1.0;
        care.Water = 0.2;
        live.TroughCooldownUntil = 0;
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.WalkToWater, live.Routine);
        Assert.Equal(water.Id, live.TargetTrough);

        var sawDrinkAtTrough = false;
        hh.IsNight = true;
        live.NightDelay = 0;
        for (var i = 0; i < 500; i++)
        {
            home.Tick(0.25);
            Assert.Equal(0.0, hh.Bodies[live.Body].At.Y, 6);
            if (live.Routine == HomeRoutine.DrinkingAtTrough) sawDrinkAtTrough = true;
            if (sawDrinkAtTrough && live.Routine == HomeRoutine.Sleeping && live.Posture == HomePosture.BedSleep && !live.IsTransitioning) break;
        }
        Assert.True(sawDrinkAtTrough);
        Assert.Equal(0.6, care.Water, 3);
        Assert.Equal(HomeRoutine.Sleeping, live.Routine);
        Assert.Equal(HomePosture.BedSleep, live.Posture);
        Assert.True(Flat.Of(live.At).To(Flat.Of(roostPos)) <= DragonHome.RoostArriveDistance);
        Assert.Contains("drink_in", hh.DragonClipsSeen);
        Assert.Contains("drink_out", hh.DragonClipsSeen);
        Assert.Contains("bed_down", hh.DragonClipsSeen);
        Assert.Contains("bed_drop", hh.DragonClipsSeen);
    }

    [Fact]
    public void DragonStaysOnRoostWhenPathBlockedOrNoRoomAndUsesOppositeEndOrAvoidsBystanders()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.Rules = new HorseRules { MountsNeedCare = true, MountsLiveAtTheirPlace = true, CareTroughReachMeters = 32 };
        var roost = book.OnPropJoined(new(1201), StablePieceKind.Roost, new(10, 0, 10), 0)!;
        _ = book.OnPropJoined(new(1202), StablePieceKind.FeedTrough, new(35, 0, 10), 0)!;
        var dragId = Guid.NewGuid();
        Assert.True(book.Assign(alice, roost.Id, dragId, null, true, "Ember", DragonBook.Names[0], null).Ok);
        hh.Players.Add(new(10, 0, 50));

        // 1. Blocked way (wall in the middle) -> stays on roost and eats at place so she never goes hungry.
        hh.DragonStepCheck = (_, _, _, _, _) => Probe.No;
        var care = hh.Cares[(aliceKey, dragId, true)] = new CareRecord { Food = 0.2, Water = 1.0, Rested = 1.0 };
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.EatingAtPlace, live.Routine);
        Assert.Equal(new WorldPosition(10, 0, 10), live.At);
        Assert.Equal(0.45, care.Food, 3);

        // 2. Clear path, but NO room for her body/wings at either short end -> stays on roost and eats at place!
        home.VacateForCall(aliceKey, dragId, true, null);
        hh.DragonStepCheck = (_, _, _, _, _) => Probe.Yes;
        hh.DragonRoomCheck = (_, _, _, _) => Probe.No;
        care.Food = 0.2;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var tight = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.EatingAtPlace, tight.Routine);
        Assert.Equal(new WorldPosition(10, 0, 10), tight.At);

        // 3. Near short end has no room, opposite short end IS open -> walks to the open far short end!
        home.VacateForCall(aliceKey, dragId, true, null);
        hh.DragonRoomCheck = (at, _, _, _) => at.X > 35 ? Probe.Yes : Probe.No;
        care.Food = 0.2;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var farEnd = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, farEnd.Routine);
        Assert.Equal(35.0 + DragonHome.TroughStand, farEnd.TargetPoint.X, 3);

        // 4. Player or another mount steps in front of her mid-walk -> never pushes within BystanderClearance!
        home.VacateForCall(aliceKey, dragId, true, null);
        hh.DragonRoomCheck = (_, _, _, _) => Probe.Yes;
        care.Food = 0.2;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var walking = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, walking.Routine);
        // Place another mount AND a player wall directly across her path ahead!
        var blocker = new WorldPosition(walking.At.X + 4.5, 0, walking.At.Z);
        hh.ExtraMounts.Add(blocker);
        hh.ExtraMounts.Add(new WorldPosition(walking.At.X + 4.5, 0, walking.At.Z + 3.5));
        hh.ExtraMounts.Add(new WorldPosition(walking.At.X + 4.5, 0, walking.At.Z - 3.5));
        for (var i = 0; i < 16; i++)
        {
            home.Tick(0.25);
            Assert.True(Flat.Of(walking.At).To(Flat.Of(blocker)) >= DragonHome.BystanderClearance - 0.1,
                $"Dragon pushed too close to bystander: {Flat.Of(walking.At).To(Flat.Of(blocker)):0.00} m");
        }
    }

    [Fact]
    public void DragonHandlesEmptyTroughOnArrivalCallAwayWhileWalkingOrDrinkingAndNightFallOnTheWay()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.Rules = new HorseRules { MountsNeedCare = true, MountsLiveAtTheirPlace = true, CareTroughReachMeters = 32 };

        var roost = book.OnPropJoined(new(1301), StablePieceKind.Roost, new(10, 0, 10), 0)!;
        var feed = book.OnPropJoined(new(1302), StablePieceKind.FeedTrough, new(35, 0, 10), 0)!;
        _ = book.OnPropJoined(new(1303), StablePieceKind.WaterTrough, new(35, 0, 22), 0)!;
        var dragId = Guid.NewGuid();
        Assert.True(book.Assign(alice, roost.Id, dragId, null, true, "Ember", DragonBook.Names[0], null).Ok);
        hh.Players.Add(new(10, 0, 50));

        // 1. Trough emptied before she arrives -> does NOT eat, walks straight back to roost!
        var care = hh.Cares[(aliceKey, dragId, true)] = new CareRecord { Food = 0.2, Water = 1.0, Rested = 1.0 };
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, live.Routine);

        // Advance halfway, then empty the trough before arrival.
        for (var i = 0; i < 20; i++) home.Tick(0.25);
        Assert.Equal(HomeRoutine.WalkToFeed, live.Routine);
        hh.Empty.Add(feed.LiveEntity);
        for (var i = 0; i < 120 && live.Routine == HomeRoutine.WalkToFeed; i++) home.Tick(0.25);
        Assert.Equal(HomeRoutine.ReturningToBed, live.Routine);
        Assert.Equal(0, hh.TroughTakes);
        Assert.Equal(0.2, care.Food, 6);

        // 2. Called away while walking -> immediately vacates cleanly (zero duplicate bodies).
        home.VacateForCall(aliceKey, dragId, true, new(10, 0, 15));
        Assert.Equal(0, home.ActiveCount);
        Assert.Empty(hh.Bodies);

        // 3. Called away while drinking at the Water Trough -> vacates cleanly mid-drink!
        hh.Empty.Clear();
        care.Food = 1.0;
        care.Water = 0.2;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var drinker = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToWater, drinker.Routine);
        for (var i = 0; i < 200 && drinker.Routine != HomeRoutine.DrinkingAtTrough; i++) home.Tick(0.25);
        Assert.Equal(HomeRoutine.DrinkingAtTrough, drinker.Routine);
        home.VacateForCall(aliceKey, dragId, true, new(10, 0, 15));
        Assert.Equal(0, home.ActiveCount);
        Assert.Empty(hh.Bodies);

        // 4. Night falls on the way to the Water Trough -> finishes walk, drinks, walks back to roost, then sleeps on roost!
        hh.IsNight = false;
        care.Water = 0.2;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var dusk = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToWater, dusk.Routine);
        for (var i = 0; i < 20; i++) home.Tick(0.25);
        Assert.Equal(HomeRoutine.WalkToWater, dusk.Routine);
        Assert.True(Flat.Of(dusk.At).To(Flat.Of(roost.Position)) > 2.0);

        hh.IsNight = true; // night falls mid-walk!
        dusk.NightDelay = 0;
        var drankAtTrough = false;
        for (var i = 0; i < 500; i++)
        {
            home.Tick(0.25);
            if (dusk.Routine == HomeRoutine.DrinkingAtTrough) drankAtTrough = true;
            // Must never lie down away from the roost!
            if (Flat.Of(dusk.At).To(Flat.Of(roost.Position)) > DragonHome.RoostArriveDistance + 0.5)
                Assert.NotEqual(HomeRoutine.Sleeping, dusk.Routine);
            if (drankAtTrough && dusk.Routine == HomeRoutine.Sleeping && dusk.Posture == HomePosture.BedSleep) break;
        }
        Assert.True(drankAtTrough);
        Assert.Equal(0.6, care.Water, 3);
        Assert.Equal(HomeRoutine.Sleeping, dusk.Routine);
        Assert.Equal(HomePosture.BedSleep, dusk.Posture);
        Assert.True(Flat.Of(dusk.At).To(Flat.Of(roost.Position)) <= DragonHome.RoostArriveDistance);
    }

    private static (PlaceBook Book, FakeHomeHost Host, HomeLife Home, PlaceEntry Bed, PlaceEntry Trough, CareRecord Care) Courtyard(int percent = 100)
    {
        var (_, book, host, home, player, owner) = MakeWorld();
        host.Rules.DragonSize = percent;
        host.Rules.CareTroughReachMeters = 32;
        host.Players.Add(new(0, 0, 40));
        var bed = book.OnPropJoined(new(1), StablePieceKind.Roost, default, 0)!;
        var trough = book.OnPropJoined(new(2), StablePieceKind.FeedTrough, new(22, 0, 0), 0)!;
        var id = Guid.NewGuid();
        Assert.True(book.Assign(player, bed.Id, id, null, true, null, DragonBook.Names[0], null).Ok);
        var care = host.Cares[(owner, id, true)] = new() { Food = 0.7 };
        return (book, host, home, bed, trough, care);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(100)]
    [InlineData(120)]
    public void TheDragonOnlyMovesAlongAClearedHeadingAndReachesHerScaledStand(int percent)
    {
        var (_, host, home, _, trough, _) = Courtyard(percent);
        var size = percent / 100.0;
        host.DragonStepCheck = (_, yaw, _, s, _) =>
            Math.Abs(yaw - 90) < 0.1 && Math.Abs(s - size) < 0.001 ? Probe.Yes : Probe.No;
        host.StepSeconds = 0.1;
        for (var i = 0; i < 500 && host.TroughTakes == 0; i++)
        {
            home.Tick(host.StepSeconds);
            var live = Assert.Single(home.Active);
            if (host.LastDragonSpeed[live.Body] > 0)
            {
                Assert.Equal(90, host.Bodies[live.Body].Yaw, 1);
                Assert.InRange(host.LastDragonSpeed[live.Body], 0, DragonHome.WalkSpeed * size + 0.001);
            }
        }
        Assert.Equal(1, host.TroughTakes);
        var at = Assert.Single(home.Active).At;
        Assert.InRange(Math.Abs(at.DistanceTo(trough.Position) - 6.75 * 0.75 * size), 0, 0.15 * size);
        Assert.Equal(0, at.Z, 2);
    }

    [Fact]
    public void TheDragonResizesHerDestinationDuringAnExistingWalk()
    {
        var (_, host, home, _, trough, _) = Courtyard(60);
        home.Tick(0.25);
        var live = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, live.Routine);
        host.Rules.DragonSize = 120;
        for (var i = 0; i < 300 && host.TroughTakes == 0; i++) home.Tick(0.25);
        Assert.Equal(1, host.TroughTakes);
        Assert.Equal(6.75 * 0.75 * 1.2, live.TargetPoint.DistanceTo(trough.Position), 3);
        Assert.InRange(live.At.DistanceTo(live.TargetPoint), 0, 0.2);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(100)]
    [InlineData(120)]
    public void TheDragonCannotWalkThroughTheTroughToReachTheFarEnd(int percent)
    {
        var (_, host, home, _, trough, _) = Courtyard(percent);
        host.DragonRoomCheck = (at, _, _, _) => at.X > trough.Position.X ? Probe.Yes : Probe.No;
        for (var i = 0; i < 600; i++)
        {
            home.Tick(0.25);
            var live = Assert.Single(home.Active);
            Assert.True(live.At.DistanceTo(trough.Position) > 1.12 + 2.55 * percent / 100.0);
            if (host.TroughTakes == 1 && live.Routine == HomeRoutine.Standing && live.At.DistanceTo(default) < 1) break;
        }
        Assert.Equal(1, host.TroughTakes);
        Assert.InRange(Assert.Single(home.Active).At.DistanceTo(default), 0, 1);
    }

    [Fact]
    public void SheChecksTheShortEndAgainIfSomebodyStepsThereBeforeTheMeal()
    {
        var (_, host, home, _, _, _) = Courtyard();
        home.Tick(0.25);
        var live = Assert.Single(home.Active);
        host.Bodies[live.Body] = (live.TargetPoint, 90);
        host.Players.Add(live.TargetPoint);
        home.Tick(0.25);
        Assert.NotEqual(HomeRoutine.EatingAtTrough, live.Routine);
        Assert.Equal(0, host.TroughTakes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EvenAPermanentlyBlockedReturnCannotStrandHerAtTheTrough(bool night)
    {
        var (_, host, home, bed, _, care) = Courtyard();
        for (var i = 0; i < 200 && host.TroughTakes == 0; i++) home.Tick(0.25);
        Assert.Equal(1, host.TroughTakes);
        host.IsNight = night;
        host.DragonStepCheck = (_, _, _, _, _) => Probe.No;
        for (var i = 0; i < 480; i++)
        {
            home.Tick(0.25);
            Assert.InRange(host.Bodies.Count, 0, 1);
        }
        var live = Assert.Single(home.Active);
        Assert.InRange(live.At.DistanceTo(bed.Position), 0, DragonHome.RoostArriveDistance);
        if (night) Assert.Equal(HomeRoutine.Sleeping, live.Routine);
        Assert.Equal(0.95, care.Food, 3);
        Assert.Equal(1, host.TroughTakes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnloadingOrBreakingTheRoostDuringTheWalkLeavesNoSecondBody(bool broken)
    {
        var (book, host, home, bed, _, care) = Courtyard();
        for (var i = 0; i < 50 && (home.ActiveCount == 0 || home.Active.Single().At.X < 2); i++) home.Tick(0.25);
        var old = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, old.Routine);
        if (broken) book.ReleaseMount(old.Owner, old.MountId, true);
        else book.OnPropLeft(bed.LiveEntity);
        home.Tick(1);
        Assert.Empty(host.Bodies);
        Assert.Equal(0.7, care.Food);
        if (!broken)
        {
            book.OnPropJoined(new(3), StablePieceKind.Roost, bed.Position, 0);
            home.Tick(2);
            Assert.NotSame(old, Assert.Single(home.Active));
            Assert.Single(host.Bodies);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void EightHomeMountsAndFourPlayersBoundTheCostOfWalking(bool blocked, bool sharePlacementBudget)
    {
        var (places, book, host, home, _, _) = MakeWorld();
        host.Rules.CareTroughReachMeters = 32;
        host.StepSeconds = 1.0 / 60;
        for (var i = 0; i < 4; i++)
        {
            var player = new EntityId((uint)(10 + i));
            var key = places.Chars[player] = new CharacterKey((ulong)(i + 1), Guid.NewGuid());
            host.Players.Add(new(0, 0, i * 14 - 32));
            var j = (uint)(100 + 3 * i);
            var roost = book.OnPropJoined(new(j), StablePieceKind.Roost, new(0, 0, i * 14), 90)!;
            var stall = book.OnPropJoined(new(j + 1), StablePieceKind.Stall, new(-10, 0, i * 14), 0)!;
            book.OnPropJoined(new(j + 2), StablePieceKind.FeedTrough, new(28, 0, i * 14), 0);
            var id = Guid.NewGuid();
            Assert.True(book.Assign(player, roost.Id, id, null, true, null, DragonBook.Names[0], null).Ok);
            Assert.True(book.Assign(player, stall.Id, Guid.NewGuid(), Mounts.Default, false, null, Liveries.Default, null).Ok);
            host.Cares[(key, id, true)] = new CareRecord();
        }
        for (var i = 0; i < 8; i++) home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.Equal(8, home.ActiveCount);
        foreach (var care in host.Cares.Values) care!.Food = 0.7;
        int step = 0, rooms = 0, peak = 0, ground = 0, water = 0, rays = 0, props = 0, deferred = 0;
        var terrain = new FakeWorld
        {
            GroundAt = p => { ground++; return (Probe.Yes, p with { Y = 0 }); },
            Water = _ => { water++; return false; },
            Sight = (_, _) => { rays++; return Probe.Yes; },
        };
        var frame = 0;
        var placementUsed = false;
        Probe Placement(WorldPosition a, WorldPosition b)
        {
            props++;
            if (sharePlacementBudget && placementUsed) { deferred++; return Probe.Later; }
            placementUsed = true;
            return blocked && frame > 0 ? Probe.No : Probe.Yes;
        }
        host.DragonRoomCheck = (at, yaw, size, _) =>
        {
            rooms++;
            return LiveHomeLife.StandRoom(terrain, at, yaw, size);
        };
        host.DragonStepCheck = (at, yaw, distance, size, body) =>
        {
            step++;
            return LiveHomeLife.CheckStride(terrain, at, yaw, distance, size, out _, Placement);
        };
        int Probes() => ground + water + rays + props;
        var peakProbes = 0;
        for (; frame < 300; frame++)
        {
            var before = step + rooms;
            var previousProbes = Probes();
            placementUsed = false;
            home.Tick(host.StepSeconds);
            peak = Math.Max(peak, step + rooms - before);
            peakProbes = Math.Max(peakProbes, Probes() - previousProbes);
        }
        var counts = $"5 s at 60 Hz: {step} strides, {rooms} stands, peak {peak}, {ground} ground, {water} water, {rays} rays, {props} placements ({deferred} deferred), peak {peakProbes} probes";
        Assert.True(step > 0 && rooms >= 4 && step <= 150 && peak <= 8 && peakProbes <= 128, counts);
        if (!blocked) Assert.All(home.Active.Where(l => l.IsDragon), live => Assert.True(live.At.X > 4, counts));
        // A placement deferred before the rest of the stride costs one ground,
        // water and placement query, then the same successful stride as usual.
        if (sharePlacementBudget) Assert.True(deferred >= 3 && deferred <= 12, counts);
        Assert.True(Probes() <= (blocked ? 226 : 1660) + 3 * deferred, counts);
    }

    [Theory]
    [InlineData(0.6)]
    [InlineData(1.0)]
    [InlineData(1.2)]
    public void ADragonCannotUseTheRoofAsTheTroughFloorOrCrossAGap(double size)
    {
        var world = new FakeWorld { GroundAt = p => (Probe.Yes, p with { Y = 2 * size }) };
        Assert.Equal(Probe.No, LiveHomeLife.StandRoom(world, default, 0, size));
        world.GroundAt = p => Math.Abs(p.Z - 2 * size) < 0.5 * size ? (Probe.No, default) : (Probe.Yes, p with { Y = 0 });
        Assert.Equal(Probe.No, LiveHomeLife.CheckStride(world, default, 0, 4 * size, size, out _));
        world.GroundAt = p => (Probe.Yes, p with { Y = 0 });
        world.Water = p => Math.Abs(p.Z - 2 * size) < 0.5 * size;
        Assert.Equal(Probe.No, LiveHomeLife.CheckStride(world, default, 0, 4 * size, size, out _));
        world.Water = _ => false;
        world.Sight = (a, b) => a.Z < 2 * size && b.Z >= 2 * size && a.Y < size ? Probe.No : Probe.Yes;
        Assert.Equal(Probe.No, LiveHomeLife.CheckStride(world, default, 0, 4 * size, size, out _));
    }

    [Theory]
    [InlineData(0.6)]
    [InlineData(1.0)]
    [InlineData(1.2)]
    public void WalkableSlopesAndStairsUseTheNextFootholdNotTheFarEnd(double size)
    {
        var world = new FakeWorld { GroundAt = p => (Probe.Yes, p with { Y = p.Z * 0.32 }) };
        Assert.Equal(Probe.Yes, LiveHomeLife.CheckStride(world, default, 0, 4 * size, size, out var floor));
        Assert.Equal(0.32 * size, floor, 5);
        world.GroundAt = p => (Probe.Yes, p with { Y = Math.Floor(p.Z / size + 0.01) * 0.4 * size });
        Assert.Equal(Probe.Yes, LiveHomeLife.CheckStride(world, default, 0, 4 * size, size, out floor));
        Assert.Equal(0.4 * size, floor, 5);
        world.Sight = (a, b) => Math.Abs(a.X) > 4 * size && b.Z > 0 ? Probe.No : Probe.Yes;
        Assert.Equal(Probe.No, LiveHomeLife.CheckStride(world, default, 0, 4 * size, size, out _));
    }

    [Fact]
    public void VisitorDuringAnArmorChangeGetsStraightUpAfterRollingOffTheSide()
    {
        var (_, book, host, home, alice, _) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, null, Liveries.Default, "l1").Ok);
        foreach (var clip in Mounts.Default.Home!.Clips.Keys) host.FakeStates[clip] = 1;
        host.Players.Add(new(0, 0, 30));
        host.IsNight = true;
        home.Tick(1);
        var live = Assert.Single(home.Active);
        live.NightDelay = 0;
        for (var i = 0; i < 300 && (live.Posture != HomePosture.BedFlat || live.IsTransitioning); i++) home.Tick(0.25);
        Assert.Equal(HomePosture.BedFlat, live.Posture);
        host.Rules.MountsWearArmorAtHome = true;
        home.Tick(0.1);
        Assert.Equal("bed_flat_out", live.ActiveClip);
        Assert.Equal("bed_drop", Assert.Single(live.PendingClips).Clip);
        host.Players.Add(default);
        home.Tick(0.1);
        Assert.Equal("bed_flat_out", live.ActiveClip);
        Assert.Equal("bed_up_quick", Assert.Single(live.PendingClips).Clip);
    }

    [Fact]
    public void AWaitForPlacementBudgetDoesNotFeedFromTwentyMetresAway()
    {
        var (_, host, home, _, trough, _) = Courtyard();
        var attempts = 0;
        host.DragonStepCheck = (_, _, _, _, _) => ++attempts < 4 ? Probe.Later : Probe.Yes;
        for (var i = 0; i < 300 && host.TroughTakes == 0; i++) home.Tick(host.StepSeconds);
        var live = Assert.Single(home.Active);
        Assert.Equal(1, host.TroughTakes);
        Assert.Equal(HomeRoutine.EatingAtTrough, live.Routine);
        Assert.InRange(Math.Abs(live.At.DistanceTo(trough.Position) - DragonHome.TroughStand), 0, 0.15);
    }

    [Fact]
    public void ResizingDuringAStrideInvalidatesTheNarrowClearance()
    {
        var (_, host, home, _, _, _) = Courtyard(60);
        host.StepSeconds = 0.05;
        host.DragonStepCheck = (_, _, _, size, _) => size < 1 ? Probe.Yes : Probe.No;
        for (var i = 0; i < 200; i++)
        {
            home.Tick(host.StepSeconds);
            var live = Assert.Single(home.Active);
            if (host.LastDragonSpeed[live.Body] <= 0 || live.NextDragonProbe < (i + 1) * host.StepSeconds + 0.1) continue;
            host.Rules.DragonSize = 120;
            home.Tick(host.StepSeconds);
            Assert.Equal(0, host.LastDragonSpeed[live.Body]);
            return;
        }
        Assert.Fail("The dragon never set off.");
    }

    [Fact]
    public void WallBesideTheRoostStopsTheWingSwingEvenWhenTheDragonEatsInPlace()
    {
        var (_, host, home, _, _, _) = Courtyard();
        host.HasTurningRoom = false;
        for (var i = 0; i < 80 && host.TroughTakes == 0; i++)
        {
            home.Tick(host.StepSeconds);
            var live = Assert.Single(home.Active);
            Assert.Equal(0, host.Bodies[live.Body].Yaw);
            Assert.Equal(0, host.LastDragonSpeed[live.Body]);
        }
        Assert.Equal(1, host.TroughTakes);
    }

    [Fact]
    public void AnEntityFenceCanBlockAnOtherwiseLevelVoxelFloor()
    {
        var world = new FakeWorld();
        Assert.Equal(Probe.No, LiveHomeLife.CheckStride(world, default, 0, 4, 1, out _, (a, b) =>
            a.Z < 0.5 && b.Z >= 0.5 ? Probe.No : Probe.Yes));
        Assert.Equal(Probe.Later, LiveHomeLife.CheckStride(world, default, 0, 4, 1, out _, (_, _) => Probe.Later));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WalkingUnderAnUpperFloorDoesNotPutTheDragonAtTheTroughOrRoost(bool outbound)
    {
        var (_, host, home, bed, _, care) = Courtyard();
        home.Tick(0.25);
        var live = Assert.Single(home.Active);
        if (outbound)
        {
            host.Bodies[live.Body] = (live.TargetPoint with { Y = -6 }, 90);
            home.Tick(0.25);
            Assert.Equal(HomeRoutine.EatingAtPlace, live.Routine);
            Assert.Equal(1, host.TroughTakes);
            Assert.Equal(0.95, care.Food, 3);
        }
        else
        {
            for (var i = 0; i < 250 && (live.Routine != HomeRoutine.ReturningToBed || live.IsTransitioning); i++)
                home.Tick(0.25);
            Assert.Equal(HomeRoutine.ReturningToBed, live.Routine);
            host.Bodies[live.Body] = (bed.Position with { Y = -6 }, -90);
            home.Tick(0.25);
            Assert.Empty(host.Bodies);
            home.Tick(HomeLife.ScanEvery + 0.1);
            Assert.Equal(bed.Position, Assert.Single(home.Active).At);
            Assert.Equal(1, host.TroughTakes);
        }
    }

    [Fact]
    public void OversizedMountInLegacyStallAssignmentIsNeverSpawned()
    {
        var (places, book, host, home, _, aliceKey) = MakeWorld();
        var wide = Mounts.All.First(StableBlocks.IsWide);
        var stall = book.OnPropJoined(new(2001), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        // Simulate a legacy save created before Stall sizing rejected wide mounts.
        stall.Record.Assign(aliceKey, Guid.NewGuid(), isDragon: false, "Heavy", wide.Coats[0].Key, null);
        host.Players.Add(new(10, 0, 15));

        home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.Equal(0, home.ActiveCount);
        Assert.Empty(host.Bodies);
        Assert.NotNull(places);
    }

    [Fact]
    public void StallMountExitsAndEntersThroughOpenFrontWhenTroughIsBehind()
    {
        var (_, book, host, home, alice, aliceKey) = MakeWorld();
        host.Rules = new HorseRules { MountsNeedCare = true, MountsLiveAtTheirPlace = true, CareTroughReachMeters = 24 };
        var stall = book.OnPropJoined(new(2101), StablePieceKind.Stall, new(0, 0, 0), 0f)!;
        _ = book.OnPropJoined(new(2102), StablePieceKind.FeedTrough, new(0, 0, -10), 0f)!;
        var mountId = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, mountId, Mounts.Default, false, "Comet", Liveries.Default, null).Ok);
        var care = host.Cares[(aliceKey, mountId, false)] = new CareRecord { Food = 0.2, Water = 1.0, Rested = 1.0 };
        host.Players.Add(new(0, 0, 20));

        // Verify waypoint path leaves through open front +z, rounds side/back rails, and reverses on return.
        var outWaypoints = HomeLife.StallWaypoints(stall, new Flat(0, 0), new Flat(0, -8.5), slotSide: 1, returning: false);
        Assert.True(outWaypoints.Count >= 3);
        Assert.True(outWaypoints[0].Z > 3.0 && Math.Abs(outWaypoints[0].X) < 0.1); // straight out open +z front
        Assert.True(Math.Abs(outWaypoints[1].X) > 3.0 && outWaypoints[1].Z > 3.0);  // around front corner
        Assert.True(Math.Abs(outWaypoints[2].X) > 3.0 && outWaypoints[2].Z < -3.0); // around back corner

        var backWaypoints = HomeLife.StallWaypoints(stall, new Flat(0, -8.5), new Flat(0, 0), slotSide: 1, returning: true);
        Assert.True(backWaypoints.Count >= 3);
        Assert.True(backWaypoints[^1].Z > 3.0 && Math.Abs(backWaypoints[^1].X) < 0.1); // re-enters through open +z front

        // Live walk starts toward the open +z gate, rounds outside the rails, eats at the trough behind, and returns through +z!
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, live.Routine);
        Assert.NotNull(live.Mind.Goal);
        Assert.True(live.Mind.Goal!.Value.Z > 3.0, $"Expected first Stall exit waypoint through +z front, got {live.Mind.Goal}");

        var sawFrontExit = false;
        var sawEatAtTrough = false;
        var sawReturn = false;
        for (var i = 0; i < 400; i++)
        {
            home.Tick(0.25);
            if (live.At.Z > 2.6 && Math.Abs(live.At.X) < 1.8) sawFrontExit = true;
            if (live.Routine == HomeRoutine.EatingAtTrough) sawEatAtTrough = true;
            if (live.Routine == HomeRoutine.ReturningToBed) sawReturn = true;
            if (sawReturn && live.Routine == HomeRoutine.Standing && Flat.Of(live.At).To(Flat.Of(stall.Position)) <= 1.8) break;
        }
        Assert.True(sawFrontExit);
        Assert.True(sawEatAtTrough);
        Assert.True(sawReturn);
        Assert.Equal(1, host.TroughTakes);
        Assert.Equal(0.45, care.Food, 3);
        Assert.True(Flat.Of(live.At).To(Flat.Of(stall.Position)) <= 1.8);
    }

    [Fact]
    public void DragonRoostRoutesOutOpenFrontAroundStoneRingAndFacesFrontOnReturn()
    {
        var (_, book, host, home, alice, aliceKey) = MakeWorld();
        host.Rules = new HorseRules { MountsNeedCare = true, MountsLiveAtTheirPlace = true, CareTroughReachMeters = 32 };
        var roost = book.OnPropJoined(new(2201), StablePieceKind.Roost, new(0, 0, 0), 0f)!;
        // Feed Trough directly behind the tall -X stones of the Dragon Roost!
        _ = book.OnPropJoined(new(2202), StablePieceKind.FeedTrough, new(-24, 0, 0), 0f)!;
        var dragId = Guid.NewGuid();
        Assert.True(book.Assign(alice, roost.Id, dragId, null, true, "Ember", DragonBook.Names[0], null).Ok);
        var care = host.Cares[(aliceKey, dragId, true)] = new CareRecord { Food = 0.2, Water = 1.0, Rested = 1.0 };
        host.Players.Add(new(0, 0, 40));

        // Straight +X (tail-sweep side) and +Z (front corridor) stay direct; -X crosses the tall stones and routes out front.
        Assert.False(DragonHome.CrossesRoostObstacles(roost, new Flat(0, 0), new Flat(22, 0), 1.0));
        Assert.False(DragonHome.CrossesRoostObstacles(roost, new Flat(0, 0), new Flat(0, 22), 1.0));
        Assert.True(DragonHome.CrossesRoostObstacles(roost, new Flat(0, 0), new Flat(-20, 0), 1.0));

        var sawFrontCorridor = false;
        var sawEatAtTrough = false;
        var sawReturn = false;
        for (var i = 0; i < 800; i++)
        {
            home.Tick(0.25);
            var live = Assert.Single(home.Active);
            // Must never walk through the tall -X stone wall (x in -10.5..-8.5, z in -5..+7)!
            var (lx, lz) = DragonHome.WorldToRoostLocal(roost, Flat.Of(live.At));
            Assert.False(lx is > -10.8 and < -8.4 && lz is > -4.8 and < 6.8,
                $"Dragon walked through roost stone ring at local ({lx:0.00}, {lz:0.00})");
            if (lz > 9.0 && Math.Abs(lx) < 7.0) sawFrontCorridor = true;
            if (live.Routine == HomeRoutine.EatingAtTrough) sawEatAtTrough = true;
            if (live.Routine == HomeRoutine.ReturningToBed) sawReturn = true;
            if (sawReturn && live.Routine == HomeRoutine.Standing) break;
        }

        var done = Assert.Single(home.Active);
        Assert.True(sawFrontCorridor);
        Assert.True(sawEatAtTrough);
        Assert.True(sawReturn);
        Assert.Equal(1, host.TroughTakes);
        Assert.Equal(0.45, care.Food, 3);
        Assert.InRange(Flat.Of(done.At).To(Flat.Of(roost.Position)), 0, DragonHome.RoostArriveDistance);
        // Back on the roost, she turns to face +z (place.Yaw = 0) before settling/lying down!
        var yawOff = Math.Abs(((done.Yaw - roost.Yaw + 540.0) % 360.0) - 180.0);
        Assert.InRange(yawOff, 0, 2.5);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(100)]
    [InlineData(120)]
    public void NeverStandInsideARoostStoneWhenTheTroughIsJustBeyondIt(int percent)
    {
        var (_, book, host, home, player, owner) = MakeWorld();
        host.Rules.DragonSize = percent;
        host.Rules.CareTroughReachMeters = 32;
        host.Players.Add(new(0, 0, 40));
        var bed = book.OnPropJoined(new(1), StablePieceKind.Roost, default, 0)!;
        var size = percent / 100.0;
        book.OnPropJoined(new(2), StablePieceKind.FeedTrough, new(-10 - DragonHome.TroughStand * size, 0, 0), 0);
        var id = Guid.NewGuid();
        Assert.True(book.Assign(player, bed.Id, id, null, true, null, DragonBook.Names[0], null).Ok);
        host.Cares[(owner, id, true)] = new() { Food = 0.7 };
        for (var i = 0; i < 600 && host.TroughTakes == 0; i++)
        {
            home.Tick(0.25);
            var live = Assert.Single(home.Active);
            if (live.Routine == HomeRoutine.WalkToFeed)
            {
                var target = Flat.Of(live.TargetPoint);
                Assert.False(DragonHome.CrossesRoostObstacles(bed, target, target, size), $"Unreachable stand at {live.TargetPoint}");
            }
            var at = Flat.Of(live.At);
            Assert.False(DragonHome.CrossesRoostObstacles(bed, at, at, size), $"Stone at {live.At}");
        }
        Assert.Equal(1, host.TroughTakes);
    }

    [Fact]
    public void ABlockedStallReturnDoesNotPutTheMountToSleepBesideTheTrough()
    {
        var (_, book, host, home, player, owner) = MakeWorld();
        var stall = book.OnPropJoined(new(1), StablePieceKind.Stall, default, 0)!;
        book.OnPropJoined(new(2), StablePieceKind.FeedTrough, new(0, 0, -10), 0);
        var id = Guid.NewGuid();
        Assert.True(book.Assign(player, stall.Id, id, Mounts.Default, false, null, Liveries.Default, null).Ok);
        host.Players.Add(new(0, 0, 30));
        host.Cares[(owner, id, false)] = new() { Food = 0.7 };
        for (var i = 0; i < 300 && host.TroughTakes == 0; i++) home.Tick(0.25);
        Assert.Equal(1, host.TroughTakes);
        host.IsNight = true;
        host.SimulateMovement = false;
        for (var i = 0; i < 480; i++) home.Tick(0.25);
        var live = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.Sleeping, live.Routine);
        Assert.InRange(live.At.DistanceTo(default), 0, 1.8);
        Assert.Equal(1, host.TroughTakes);
    }

    [Fact]
    public void MountingAtHomeHandsOverStandingImmediatelyAndSkipsLongWakeFromSleep()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var horse = Mounts.Default;
        uint stateId = 4000;
        foreach (var clip in horse.Home!.Clips.Keys) hh.FakeStates[clip] = ++stateId;
        hh.OwnerPlayers[aliceKey] = alice;

        // 1. Standing mount on a Straw Bed: owner gets ride prompt; pressing it hands the live body over at once without despawning it.
        var bed = book.OnPropJoined(new(901), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var id1 = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, id1, horse, false, "Star", horse.Coats[0].Key, "t4").Ok);
        hh.Players.Add(new(11, 0, 10));
        hh.EntityPositions[alice] = new(11, 0, 10);
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live1 = Assert.Single(home.Active);
        var body1 = live1.Body;
        Assert.True(hh.RideOffers.TryGetValue(body1, out var offer1));
        Assert.Equal(alice, offer1.Owner);

        // Non-owner pressing is ignored cleanly.
        offer1.OnMount(new EntityId(999));
        Assert.Empty(hh.Handovers);
        Assert.Equal(1, home.ActiveCount);

        // Owner pressing mounts at once with zero despawn!
        var despawnsBefore = hh.DespawnCount;
        offer1.OnMount(alice);
        var hand1 = Assert.Single(hh.Handovers);
        Assert.Equal((alice, id1, false, body1), (hand1.Player, hand1.MountId, hand1.IsDragon, hand1.Body));
        Assert.Equal(despawnsBefore, hh.DespawnCount);
        Assert.Equal(0, home.ActiveCount);

        // 2. Sleeping mount on a Straw Bed: skips bed_wake/bed_flat_out and plays bed_up_quick (<= 2 s), then hands over as it stands.
        var id2 = Guid.NewGuid();
        var bed2 = book.OnPropJoined(new(902), StablePieceKind.StrawBed, new(20, 0, 10), 0)!;
        Assert.True(book.Assign(alice, bed2.Id, id2, horse, false, "Moon", horse.Coats[0].Key, "t4").Ok);
        hh.Players[0] = new(20, 0, 35);
        hh.EntityPositions[alice] = new(20, 0, 35);
        hh.IsNight = true;
        for (var i = 0; i < 4; i++) home.Tick(HomeLife.ScanEvery + 0.1);
        var live2 = Assert.Single(home.Active);
        live2.NightDelay = 0;
        for (var i = 0; i < 80 && (live2.Posture != HomePosture.BedFlat || live2.IsTransitioning); i++) home.Tick(1.0);
        Assert.Equal(HomePosture.BedFlat, live2.Posture);

        // Owner walks up (triggers bed_flat_out on approach) and presses E -> cuts straight to bed_up_quick (<= 2 s)!
        hh.Players[0] = new(21.2, 0, 10);
        hh.EntityPositions[alice] = new(21.2, 0, 10);
        home.Tick(0.25);
        Assert.Equal("bed_flat_out", live2.ActiveClip);
        var body2 = live2.Body;
        hh.RideOffers[body2].OnMount(alice);
        Assert.Equal("bed_up_quick", live2.ActiveClip);
        Assert.InRange(live2.ActiveClipLeft, 0.1, 2.0);
        Assert.Empty(live2.PendingClips);
        Assert.False(hh.RideOffers.ContainsKey(body2));

        // Within 2.25 s it finishes bed_up_quick and completes handover cleanly with zero despawn!
        for (var i = 0; i < 10 && hh.Handovers.Count < 2; i++) home.Tick(0.25);
        Assert.Equal(2, hh.Handovers.Count);
        Assert.Equal(body2, hh.Handovers[1].Body);
        Assert.Equal(despawnsBefore, hh.DespawnCount);
    }

    [Fact]
    public void ARefusedRidePromptRetriesAndOnlyTheAnimalsOwnBedYields()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var horse = Mounts.Default;
        hh.OwnerPlayers[aliceKey] = alice;
        var bed = book.OnPropJoined(new(916), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var free = book.OnPropJoined(new(917), StablePieceKind.StrawBed, new(13, 0, 10), 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), horse, false, "Bay", horse.Coats[0].Key, null).Ok);
        hh.Players.Add(new(11, 0, 10));
        hh.EntityPositions[alice] = hh.Players[0];
        hh.RejectedOffers = 1;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var body = Assert.Single(home.Active).Body;
        Assert.False(home.PlaceYieldsTo(bed.LiveEntity, body));
        home.Tick(0.1);
        Assert.Equal(1, hh.OfferAttempts);
        home.Tick(0.5);
        Assert.Equal(alice, hh.RideOffers[body].Owner);
        Assert.True(home.PlaceYieldsTo(bed.LiveEntity, body));
        Assert.False(home.PlaceYieldsTo(free.LiveEntity, body));
        Assert.False(home.PlaceYieldsTo(bed.LiveEntity, new EntityId(999)));
    }

    [Fact]
    public void AnExpiredRequestCannotTakeTheBodyOrCancelTheNextRequest()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var horse = Mounts.Default;
        hh.OwnerPlayers[aliceKey] = alice;
        var bed = book.OnPropJoined(new(915), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), horse, false, "Bay", horse.Coats[0].Key, null).Ok);
        hh.Players.Add(new(11, 0, 10));
        hh.EntityPositions[alice] = hh.Players[0];
        home.Tick(HomeLife.ScanEvery + 0.1);
        var body = Assert.Single(home.Active).Body;
        var callbacks = new List<(Func<bool> Detach, Action Failed)>();
        hh.HoldHandover = (detach, failed) => callbacks.Add((detach, failed));
        hh.RideOffers[body].OnMount(alice);
        for (var i = 0; i < 34; i++) home.Tick(0.25);
        hh.RideOffers[body].OnMount(alice);
        Assert.Equal(2, callbacks.Count);
        Assert.False(callbacks[0].Detach());
        callbacks[0].Failed();
        Assert.Equal(HomeMountStage.HandingOver, Assert.Single(home.Active).MountRequest?.Stage);
        Assert.True(callbacks[1].Detach());
        Assert.Empty(home.Active);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlockedOrStuckStallExitNeverMountsThroughTheRail(bool initiallyClear)
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var horse = Mounts.Default;
        hh.OwnerPlayers[aliceKey] = alice;
        var stall = book.OnPropJoined(new(914), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        Assert.True(book.Assign(alice, stall.Id, Guid.NewGuid(), horse, false, "Bay", horse.Coats[0].Key, null).Ok);
        hh.Players.Add(new(12.1, 0, 10));
        hh.EntityPositions[alice] = hh.Players[0];
        home.Tick(HomeLife.ScanEvery + 0.1);
        var body = Assert.Single(home.Active).Body;
        hh.SimulateMovement = false;
        hh.ClearCheck = (_, _, _, _) => initiallyClear ? Probe.Yes : Probe.No;
        hh.RideOffers[body].OnMount(alice);
        for (var i = 0; i < 16; i++) home.Tick(0.25);
        Assert.Empty(hh.Handovers);
        Assert.Equal(body, Assert.Single(home.Active).Body);
        Assert.True(hh.RideOffers.ContainsKey(body));
        Assert.Equal("horse/no-room", Assert.Single(hh.ToldReplies).Reply.Key);
    }

    [Fact]
    public void MountingInStallStepsOutOpenFrontWhenPlayerIsOutsideOrInFrontAndMountsImmediatelyInsideFreeSide()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        var horse = Mounts.Default;
        hh.OwnerPlayers[aliceKey] = alice;

        // Stall at (10, 0, 10) facing +z (yaw 0): side rails at x = 10 ± 1.95, open front at z > 12.5.
        var stall = book.OnPropJoined(new(911), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var id1 = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, id1, horse, false, "StallOne", horse.Coats[0].Key, null).Ok);

        // Case 1: Owner standing in front of open stall (local z = 2.7) -> mount steps out the open +z front before handover!
        hh.Players.Add(new(10, 0, 12.7));
        hh.EntityPositions[alice] = new(10, 0, 12.7);
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live1 = Assert.Single(home.Active);
        var body1 = live1.Body;
        hh.RideOffers[body1].OnMount(alice);
        Assert.Empty(hh.Handovers);
        Assert.Equal(HomeMountStage.SteppingOut, live1.MountRequest?.Stage);

        for (var i = 0; i < 20 && hh.Handovers.Count == 0; i++) home.Tick(0.25);
        var hand1 = Assert.Single(hh.Handovers);
        Assert.Equal(body1, hand1.Body);
        var (_, outZ) = HomeLife.WorldToPlaceLocal(stall, Flat.Of(hand1.At));
        Assert.True(outZ >= 2.5, $"Expected mount to step out past stall front posts (+2.5 m), got local z = {outZ:0.00}");

        // Case 2: Owner walked inside the stall right beside a centered horse (local (-1.1, 0.2)) -> mounts immediately in place!
        var stall2 = book.OnPropJoined(new(912), StablePieceKind.Stall, new(25, 0, 10), 0)!;
        var id2 = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall2.Id, id2, horse, false, "StallTwo", horse.Coats[0].Key, null).Ok);
        hh.Players[0] = new(23.9, 0, 10.2);
        hh.EntityPositions[alice] = new(23.9, 0, 10.2);
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live2 = Assert.Single(home.Active);
        var body2 = live2.Body;
        hh.RideOffers[body2].OnMount(alice);
        Assert.Equal(2, hh.Handovers.Count);
        Assert.Equal(body2, hh.Handovers[1].Body);
    }

    [Fact]
    public void MountingRoostDragonWakesWithQuickClipWithin34SecondsAndHandsOverAtNeck()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.OwnerPlayers[aliceKey] = alice;
        var roost = book.OnPropJoined(new(921), StablePieceKind.Roost, new(40, 0, 10), 0)!;
        var dragId = Guid.NewGuid();
        Assert.True(book.Assign(alice, roost.Id, dragId, null, true, "Ember", DragonBook.Names[0], DragonArmor.Key).Ok);
        hh.Players.Add(new(40, 0, 35));
        hh.EntityPositions[alice] = new(40, 0, 35);
        hh.IsNight = true;
        home.Tick(HomeLife.ScanEvery + 0.1);
        var drag = Assert.Single(home.Active);
        Assert.True(hh.RideOffers[drag.Body].WithNeck);

        // Put dragon into BedSleep.
        drag.NightDelay = 0;
        for (var i = 0; i < 80 && (drag.Posture != HomePosture.BedSleep || drag.IsTransitioning); i++) home.Tick(0.25);
        Assert.Equal(HomePosture.BedSleep, drag.Posture);

        // Trying from behind her tail (refused by CanMountFromHome with own-dragon/neck) tells owner without disturbing her.
        hh.MountCheck = (_, _, _) => StableReply.No("own-dragon/neck");
        hh.RideOffers[drag.Body].OnMount(alice);
        Assert.Equal("own-dragon/neck", Assert.Single(hh.ToldReplies).Reply.Key);
        Assert.Equal(HomePosture.BedSleep, drag.Posture);
        Assert.Null(drag.MountRequest);

        // Owner walks up to her neck and presses E -> skips bed_wake, plays bed_up_quick (3.4 s), then hands over without despawning!
        hh.MountCheck = null;
        hh.Players[0] = new(39.5, 0, 13.5);
        hh.EntityPositions[alice] = new(39.5, 0, 13.5);
        var dragBody = drag.Body;
        var despawnsBefore = hh.DespawnCount;
        hh.RideOffers[dragBody].OnMount(alice);
        Assert.Equal("bed_up_quick", drag.ActiveClip);
        Assert.Equal(3.4, drag.ActiveClipLeft, 3);
        Assert.Empty(drag.PendingClips);

        for (var i = 0; i < 16 && hh.Handovers.Count == 0; i++) home.Tick(0.25);
        var hand = Assert.Single(hh.Handovers);
        Assert.Equal((alice, dragId, true, dragBody), (hand.Player, hand.MountId, hand.IsDragon, hand.Body));
        Assert.Equal(despawnsBefore, hh.DespawnCount);
        Assert.Equal(0, home.ActiveCount);
    }

    [Fact]
    public void ResetWhenTheWorldIsGoneStillClearsAllHomeBodiesAndStartsTheNextWorldClean()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.OwnerPlayers[aliceKey] = alice;
        var bed1 = book.OnPropJoined(new(931), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var bed2 = book.OnPropJoined(new(932), StablePieceKind.Stall, new(16, 0, 10), 0)!;
        var id1 = Guid.NewGuid();
        var id2 = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed1.Id, id1, Mounts.Default, false, "First", Mounts.Default.Coats[0].Key, null).Ok);
        Assert.True(book.Assign(alice, bed2.Id, id2, Mounts.Default, false, "Second", Mounts.Default.Coats[0].Key, null).Ok);
        hh.Players.Add(new(12, 0, 10));
        home.Tick(HomeLife.ScanEvery + 0.1);
        home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.Equal(2, home.ActiveCount);

        // Simulate ServerStoppingEvent where Kiln's entity APIs throw because the world is already gone.
        hh.ThrowOnDespawn = true;
        hh.ThrowOnClearOffer = true;
        home.Reset();
        Assert.Equal(0, home.ActiveCount);
        Assert.Null(home.BodyOf(aliceKey, id1, false));
        Assert.Null(home.BodyOf(aliceKey, id2, false));
        Assert.Empty(hh.Bodies);
        Assert.Equal(2, hh.Warnings.Count);

        // Next world starts cleanly with fresh bodies and no stale state.
        hh.ThrowOnDespawn = false;
        hh.ThrowOnClearOffer = false;
        book.Reset();
        var freshBed = book.OnPropJoined(new(933), StablePieceKind.StrawBed, new(20, 0, 20), 0)!;
        Assert.True(book.Assign(alice, freshBed.Id, id1, Mounts.Default, false, "First", Mounts.Default.Coats[0].Key, null).Ok);
        hh.Players[0] = new(21, 0, 20);
        home.Tick(HomeLife.ScanEvery + 0.1);
        var fresh = Assert.Single(home.Active);
        Assert.Equal(id1, fresh.MountId);
        Assert.True(hh.RideOffers.ContainsKey(fresh.Body));
    }

    [Fact]
    public void WorldShutdownRunsEveryRemainingCleanupStepWhenOnePartThrows()
    {
        List<string> ran = [];
        List<string> warnings = [];
        WarHorseMod.StopEach(warnings.Add, "World stop",
            ("first", () => ran.Add("first")),
            ("runaways", () => throw new KilnUnavailableException("markers are not available")),
            ("home returns", () => ran.Add("home returns")),
            ("home life", () => throw new KilnUnavailableException("identity.entities is not available")),
            ("places", () => ran.Add("places")),
            ("herd", () => ran.Add("herd")),
            ("world", () => ran.Add("world")));

        Assert.Equal(["first", "home returns", "places", "herd", "world"], ran);
        Assert.Equal(2, warnings.Count);
        Assert.All(warnings, warn => Assert.Contains("World stop", warn));
        Assert.Contains("runaways", warnings[0]);
        Assert.Contains("home life", warnings[1]);
    }

    [Fact]
    public void WanderingOffByDefaultStaysInPlaceAndTurningItOnStrollsInsideRadiusAndBase()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.SimulateMovement = true;
        hh.Rules.HomeWanderMeters = 12;
        hh.InsideBaseCheck = (_, p) => p.X is >= -6 and <= 24 && p.Z is >= -6 and <= 24;
        var stall = book.OnPropJoined(new(951), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var mountId = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, mountId, Mounts.Default, false, "Bramble", Liveries.Default, null).Ok);
        hh.Players.Add(new(30, 0, 30)); // watching from afar so player yielding doesn't push it
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);

        // Default: WandersAtHome is false -> stays in its stall all day.
        Assert.False(stall.WandersAtHome);
        for (var i = 0; i < 160; i++) home.Tick(0.25);
        Assert.True(Flat.Of(live.At).To(Flat.Of(stall.Position)) <= 1.8);
        Assert.Equal(0, hh.WeatherChecks);

        // Turn wandering on -> leaves the stall through its open front and stays inside both radius (12 m) and base box.
        Assert.True(book.SetWanders(alice, mountId, false, true, Mounts.Default, "Bramble").Ok);
        var leftStall = false;
        var maxDist = 0.0;
        for (var i = 0; i < 320; i++)
        {
            home.Tick(0.25);
            var dist = Flat.Of(live.At).To(Flat.Of(stall.Position));
            if (dist > 3.0) leftStall = true;
            if (dist > maxDist) maxDist = dist;
            Assert.True(dist <= 13.5, $"Wandered beyond radius: {dist:0.00} m");
            Assert.True(live.At.X is >= -7.5 and <= 25.5 && live.At.Z is >= -7.5 and <= 25.5, $"Wandered outside base: {live.At}");
        }
        Assert.True(leftStall, "Wandering mount never left its stall");
        Assert.True(maxDist > 3.0);

        // Switch off mid-walk. An arbitrary 80-second sample can be back at the stall already.
        bool WalkingOutside() => live.Routine == HomeRoutine.Strolling && !live.IsTransitioning &&
            Flat.Of(live.At).To(Flat.Of(stall.Position)) >= 4.0;
        for (var i = 0; i < 320 && !WalkingOutside(); i++) home.Tick(0.25);
        Assert.True(WalkingOutside());
        Assert.True(book.SetWanders(alice, mountId, false, false, Mounts.Default, "Bramble").Ok);
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.ReturningToBed, live.Routine);
        for (var i = 0; i < 240 && live.Routine == HomeRoutine.ReturningToBed; i++) home.Tick(0.25);
        Assert.True(Flat.Of(live.At).To(Flat.Of(stall.Position)) <= 1.8);
    }

    [Fact]
    public void LastingRainAndTiredAndNightReturnWanderingMountHome()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.SimulateMovement = true;
        hh.Rules.HomeWanderMeters = 15;
        var bed = book.OnPropJoined(new(952), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var mountId = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, mountId, Mounts.Default, false, "Sunny", Liveries.Default, null, wanders: true).Ok);
        var care = hh.Cares[(aliceKey, mountId, false)] = new CareRecord { Food = 1.0, Water = 1.0, Rested = 0.9 };
        hh.Players.Add(new(35, 0, 35));
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);
        live.WanderDelay = 0;
        live.Timer = 0;

        // Walk out into the yard.
        for (var i = 0; i < 160 && Flat.Of(live.At).To(Flat.Of(bed.Position)) < 3.5; i++) home.Tick(0.25);
        Assert.True(Flat.Of(live.At).To(Flat.Of(bed.Position)) >= 3.5);

        // Keep it watching from the yard throughout the shower. A random second stroll
        // could otherwise have brought it back to its own bed before the rain lasted.
        live.Routine = HomeRoutine.Looking;
        live.Timer = 30;
        live.Mind.Do(WildMood.Looking, 30);
        live.Walk.Waits();
        // Brief 5 s shower does NOT force return.
        hh.Raining = true;
        for (var i = 0; i < 20; i++) home.Tick(0.25);
        Assert.False(live.LastingRain);
        Assert.NotEqual(HomeRoutine.ReturningToBed, live.Routine);

        // Continuous rain past RainLastsSeconds sends it home.
        for (var i = 0; i < 80 && !live.LastingRain; i++) home.Tick(0.25);
        Assert.True(live.LastingRain);
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.ReturningToBed, live.Routine);

        // Wait until back at bed, then dry out and stroll again.
        for (var i = 0; i < 200 && live.Routine == HomeRoutine.ReturningToBed; i++) home.Tick(0.25);
        hh.Raining = false;
        for (var i = 0; i < 60; i++) home.Tick(0.25);
        Assert.False(live.LastingRain);
        live.WanderDelay = 0;
        live.Timer = 0;
        for (var i = 0; i < 160 && Flat.Of(live.At).To(Flat.Of(bed.Position)) < 3.5; i++) home.Tick(0.25);
        Assert.True(Flat.Of(live.At).To(Flat.Of(bed.Position)) >= 3.5);

        // Tired (Rest < 35%) sends it back home.
        care.Rested = 0.25;
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.ReturningToBed, live.Routine);
    }

    [Fact]
    public void BlockedYardReturnDetoursAndNeverTeleportsInViewOnlyResetsOutOfSight()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.SimulateMovement = true;
        hh.Rules.HomeWanderMeters = 15;
        var stall = book.OnPropJoined(new(953), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var mountId = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, mountId, Mounts.Default, false, "Detour", Liveries.Default, null, wanders: true).Ok);
        hh.Players.Add(new(25, 0, 25)); // well inside view radius!
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);

        // Place mount out in the yard as a wandering mount, then close the gate (every step blocked).
        hh.Bodies[live.Body] = (new WorldPosition(20, 0, 18), 0);
        live.WasWandering = true;
        hh.YardClearCheck = (_, _, _, _, _, _) => Probe.No;
        Assert.True(book.SetWanders(alice, mountId, false, false, Mounts.Default, "Detour").Ok);

        // Runs detours and enters WaitingToReturn — NEVER teleports/despawns while player sees it!
        var sawDetour = false;
        var sawWaiting = false;
        for (var i = 0; i < 400; i++)
        {
            home.Tick(0.25);
            if (live.ReturnDetours > 0) sawDetour = true;
            if (live.Routine == HomeRoutine.WaitingToReturn) { sawWaiting = true; break; }
        }
        Assert.True(sawDetour);
        Assert.True(sawWaiting);
        Assert.Equal(0, hh.DespawnCount);
        Assert.Equal(1, home.ActiveCount);

        // Once no player can see it, it resets cleanly out of sight.
        hh.Players.Clear();
        home.Tick(0.25);
        Assert.Equal(1, hh.DespawnCount);
        Assert.Equal(0, home.ActiveCount);
    }

    [Fact]
    public void WanderingMountStepsAsideForClosePlayerAndGreetsApproachingOwner()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.SimulateMovement = true;
        hh.OwnerPlayers[aliceKey] = alice;
        hh.Rules.HomeWanderMeters = 15;
        var bed = book.OnPropJoined(new(954), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var mountId = Guid.NewGuid();
        Assert.True(book.Assign(alice, bed.Id, mountId, Mounts.Default, false, "Polite", Liveries.Default, null, wanders: true).Ok);
        hh.Players.Add(new(30, 0, 30));
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);

        // Place mount out in the yard and walk a bystander straight into it (< 2 m) -> steps aside!
        hh.Bodies[live.Body] = (new WorldPosition(18, 0, 10), 0);
        live.WasWandering = true;
        live.Timer = 10;
        hh.Players[0] = new(18, 0, 11.2);
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.YieldingToPlayer, live.Routine);
        for (var i = 0; i < 20; i++) home.Tick(0.25);
        Assert.True(Flat.Of(live.At).To(new Flat(18, 11.2)) > 1.5);

        // Owner approaches to ~5 m -> lifts head / greets owner!
        live.Routine = HomeRoutine.Standing;
        live.Timer = 10;
        live.YieldCooldownUntil = 0;
        live.OwnerGreetCooldownUntil = 0;
        hh.Bodies[live.Body] = (new WorldPosition(18, 0, 10), 0);
        var ownerPos = new WorldPosition(18, 0, 15.2);
        hh.Players[0] = ownerPos;
        hh.EntityPositions[alice] = ownerPos;
        home.Tick(0.25);
        Assert.True(live.Routine is HomeRoutine.GreetingOwner or HomeRoutine.Looking);
    }

    [Fact]
    public void ADragonGreetsThePlayerAtHerNoseOnly()
    {
        var (_, book, host, home, alice, key) = MakeWorld();
        var bed = book.OnPropJoined(new(480), StablePieceKind.Roost, default, 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), null, true, null, DragonBook.Names[0], null, wanders: true).Ok);
        host.Players.Add(new(20, 0, 20));
        home.Tick(.1);
        var live = Assert.Single(home.Active);
        live.Timer = 20;
        host.OwnerPlayers[key] = alice;
        var nose = Flat.Of(live.At).Along(live.Yaw, DragonHome.SnoutAhead(DragonHome.ScaleOf(host.Rules)));
        var beside = nose.Along(live.Yaw + 90, 3);
        host.EntityPositions[alice] = host.Players[0] = new(beside.X, live.At.Y, beside.Z);
        home.Tick(.1);
        Assert.NotEqual("sniff_low", host.LastDragonClip[live.Body]);
        host.EntityPositions[alice] = host.Players[0] = new(nose.X, live.At.Y + 5, nose.Z);
        home.Tick(.1);
        Assert.NotEqual("sniff_low", host.LastDragonClip[live.Body]);
        host.EntityPositions[alice] = host.Players[0] = new(nose.X, live.At.Y, nose.Z);
        home.Tick(.1);
        Assert.Equal("sniff_low", host.LastDragonClip[live.Body]);
    }

    [Fact]
    public void AStrollStopsIfAnotherMountEntersThePreviouslyClearPath()
    {
        var (_, book, host, home, alice, _) = MakeWorld();
        var bed = book.OnPropJoined(new(479), StablePieceKind.StrawBed, default, 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, null, Liveries.Default, null, wanders: true).Ok);
        host.Players.Add(new(20, 0, 20));
        host.StepSeconds = .1;
        home.Tick(.1);
        var live = Assert.Single(home.Active);
        live.Routine = HomeRoutine.Strolling;
        live.Timer = 10;
        live.TargetPoint = new(0, 0, 10);
        live.Mind.Do(WildMood.Wandering, 10, goal: Flat.Of(live.TargetPoint), pace: WildPace.Walk);
        home.Tick(.1);
        var at = host.Bodies[live.Body].At;
        Assert.True(at.Z > live.At.Z);
        host.ExtraMounts.Add(at with { Z = at.Z + 2.04 });
        home.Tick(.1);
        Assert.Equal(at, host.Bodies[live.Body].At);
    }

    [Fact]
    public void AVisibleWandererBelowTheRoostCannotResetOrSleepThroughTheFloor()
    {
        var (_, host, home, bed, _, care) = Courtyard();
        care.Food = 1;
        bed.Record.WandersAtHome = true;
        home.Tick(0.25);
        var live = Assert.Single(home.Active);
        host.Bodies[live.Body] = (bed.Position with { Y = -6 }, 0);
        live.WasWandering = true;
        live.Routine = HomeRoutine.ReturningToBed;
        live.ReturnDetours = HomeLife.MaxReturnDetours;
        host.IsNight = true;
        for (var i = 0; i < 8; i++) home.Tick(0.25);
        Assert.Equal(0, host.DespawnCount);
        Assert.Equal(HomeRoutine.WaitingToReturn, live.Routine);
        Assert.Equal(-6, live.At.Y);
    }

    [Fact]
    public void ShrinkingTheYardBringsAnIdleMountBackAndKeepsDetoursInside()
    {
        var (_, book, host, home, player, _) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.StrawBed, default, 0)!;
        Assert.True(book.Assign(player, bed.Id, Guid.NewGuid(), Mounts.Default, false, "Rain", Liveries.Default, null, wanders: true).Ok);
        host.Players.Add(new(0, 0, 23));
        home.Tick(0.25);
        var live = Assert.Single(home.Active);
        live.WasWandering = true;
        live.Timer = 20;
        host.Bodies[live.Body] = (new WorldPosition(0, 0, 12), 180);
        host.Rules.HomeWanderMeters = 5;
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.ReturningToBed, live.Routine);
        Assert.True(host.YardProbeCount > 0);
        host.Bodies[live.Body] = (new WorldPosition(0, 0, 4.7), 180);
        live.Timer = 0;
        home.Tick(0.25);
        Assert.NotNull(live.Waypoints);
        Assert.All(live.Waypoints, goal => Assert.InRange(goal.To(default), 0, 5));
    }

    [Fact]
    public void VisitingATroughWhileWanderingStillChecksForFences()
    {
        var (_, book, host, home, player, owner) = MakeWorld();
        var bed = book.OnPropJoined(new(1), StablePieceKind.StrawBed, default, 0)!;
        book.OnPropJoined(new(2), StablePieceKind.FeedTrough, new(0, 0, 10), 0);
        var id = Guid.NewGuid();
        Assert.True(book.Assign(player, bed.Id, id, Mounts.Default, false, "Rain", Liveries.Default, null, wanders: true).Ok);
        host.Players.Add(new(0, 0, 23));
        host.Cares[(owner, id, false)] = new() { Food = 0.5, Water = 1, Rested = 1 };
        host.YardClearCheck = (_, _, _, _, _, _) => Probe.No;
        home.Tick(0.25);
        var live = Assert.Single(home.Active);
        Assert.Equal(HomeRoutine.WalkToFeed, live.Routine);
        Assert.True(host.YardProbeCount > 0);
        Assert.Equal(HomeLife.BedRestPoint(bed, live.Mount), host.Bodies[live.Body].At);
    }

    [Fact]
    public void YardProbesRespectPerTickBudgetEvenWithManyWanderingMounts()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        hh.Rules.MountsAtHomeCap = 12;
        hh.Rules.HomeWanderMeters = 15;
        hh.Players.Add(new(50, 0, 50));
        for (var i = 0; i < 12; i++)
        {
            var bed = book.OnPropJoined(new((uint)(960 + i)), StablePieceKind.StrawBed, new(i * 4, 0, 0), 0)!;
            Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, $"M{i}", Liveries.Default, null, wanders: true).Ok);
            home.Tick(HomeLife.ScanEvery + 0.1);
        }
        Assert.Equal(12, home.ActiveCount);
        foreach (var live in home.Active)
        {
            live.WanderDelay = 0;
            live.Timer = 0;
        }
        hh.YardProbeCount = 0;
        home.Tick(0.25);
        Assert.InRange(hh.YardProbeCount, 1, HomeLife.YardChecksPerTick);
        hh.YardClearCheck = (_, _, _, _, _, _) => Probe.Later;
        hh.YardProbeCount = 0;
        for (var frame = 0; frame < 60; frame++)
        {
            foreach (var live in home.Active)
            {
                live.Routine = HomeRoutine.Standing;
                live.WanderDelay = live.Timer = 0;
            }
            home.Tick(1.0 / 60);
        }
        // Even if every mount in a busy yard asks every frame, starts and retries share the budget.
        Assert.InRange(hh.YardProbeCount, 1, HomeLife.YardChecksPerSecond + HomeLife.YardChecksPerTick);
    }

    [Fact]
    public void AWanderingMountChecksTheWholeStrideForHolesWaterAndTar()
    {
        var world = new FakeWorld { GroundAt = p => (Probe.Yes, p with { Y = 0 }) };
        Probe Check() => LiveHomeLife.CheckYardStride(world, default, 0, 3, Mounts.Default, out _);
        Assert.Equal(Probe.Yes, Check());
        world.Water = p => p.Z == 2;
        Assert.Equal(Probe.No, Check());
        world.Water = _ => false;
        world.Tar = p => p.Z == 1;
        Assert.Equal(Probe.No, Check());
        world.Tar = _ => false;
        world.GroundAt = p => (Probe.Yes, p with { Y = p.Z == 2 ? -1 : 0 });
        Assert.Equal(Probe.No, Check());
        world.GroundAt = p => (p.Z == 2 ? Probe.Later : Probe.Yes, p with { Y = 0 });
        Assert.Equal(Probe.Later, Check());
    }

    [Fact]
    public void ARollChecksBothSidesInOnePlacement()
    {
        var (_, book, host, home, player, _) = MakeWorld();
        host.FakeStates["roll"] = 9841;
        host.Players.Add(new(0, 0, 25));
        var bed = book.OnPropJoined(new(1), StablePieceKind.StrawBed, default, 0)!;
        Assert.True(book.Assign(player, bed.Id, Guid.NewGuid(), Mounts.Default, false, "Friend", Liveries.Default, null, wanders: true).Ok);
        home.Tick(0.25);
        var live = Assert.Single(home.Active);
        live.WasWandering = true;
        var checks = 0;
        WorldPosition start = default;
        Flat end = default;
        host.YardClearCheck = (at, yaw, distance, _, _, _) =>
        {
            if (checks++ > 0) return Probe.Later;
            start = at;
            end = Flat.Of(at).Along(yaw, distance);
            return Probe.Yes;
        };
        for (var turn = 0; turn < 200 && live.Routine != HomeRoutine.YardSoloAct; turn++)
        {
            host.Bodies[live.Body] = (new(0, 0, 8), 0);
            live.Routine = HomeRoutine.Standing;
            live.Timer = 0;
            checks = 0;
            home.Tick(0.25);
        }
        Assert.Equal("roll", live.ActiveClip);
        Assert.Equal(1, checks);
        Assert.Equal(-1, start.X, 2);
        Assert.Equal(1, end.X, 2);
    }

    [Theory]
    [InlineData("nothing", true)]
    [InlineData("a wall ahead", false)]
    [InlineData("a player ahead", false)]
    [InlineData("a fence at its side", false)]
    public void APounceWithOpenWingsNeedsRoomAheadAndAtBothSides(string inTheWay, bool plays)
    {
        using var both = TwoMounts.Load();
        var (_, book, host, home, player, _) = MakeWorld();
        host.FakeStates["play_pounce"] = 9842;
        host.Players.Add(new(0, 0, 25));
        var mount = Mounts.Find("gryphon")!;
        var bed = book.OnPropJoined(new(1), StablePieceKind.WideStrawBed, default, 0)!;
        Assert.True(book.Assign(player, bed.Id, Guid.NewGuid(), mount, false, null, mount.Coats[0].Key, null, wanders: true).Ok);
        home.Tick(0.25);
        var live = Assert.Single(home.Active);
        live.WasWandering = true;
        if (inTheWay == "a player ahead") host.Players.Add(new(0, 0, 8 + 3.5));
        // Its own steps are short. Only the look ahead is this long.
        host.ClearCheck = (_, _, distance, _) => inTheWay == "a wall ahead" && distance > 3 ? Probe.No : Probe.Yes;
        var (checks, span) = (0, 0.0);
        host.YardClearCheck = (_, _, distance, _, _, _) =>
        {
            if (checks++ > 0) return Probe.Later;
            span = distance;
            return inTheWay == "a fence at its side" && distance > 6 ? Probe.No : Probe.Yes;
        };
        for (var turn = 0; turn < 200 && live.Routine != HomeRoutine.YardSoloAct; turn++)
        {
            host.Bodies[live.Body] = (new(0, 0, 8), 0);
            live.Routine = HomeRoutine.Standing;
            live.Timer = 0;
            checks = 0;
            home.Tick(0.25);
        }
        Assert.Equal(plays, live.Routine == HomeRoutine.YardSoloAct);
        if (!plays) return;
        Assert.Equal("play_pounce", live.ActiveClip);
        Assert.Equal(1, checks);
        Assert.Equal(6.6, span, 2);
    }

    /// <summary>How far its skin reaches to a side, measured in gryphon-yard-clips.glb. Kiln's box is 0.2 m wider than what is asked for.
    /// The pounce's wing tips go out to 3.67 m for a moment, higher than that box.</summary>
    [Theory]
    [InlineData("preen", 2.70)]
    [InlineData("stretch", 2.98)]
    [InlineData("play_pounce", 3.50)]
    public void TheGryphonsWingsHaveTheRoomTheyTakeInTheYard(string clip, double reach)
    {
        using var both = TwoMounts.Load();
        Assert.InRange(Mounts.Find("gryphon")!.Yard!.Solo.Single(s => s.Clip == clip).ClearSide + 0.2, reach - 0.001, reach + 0.1);
    }

    [Fact]
    public void TheGryphonGreetsAndPlaysOnlyWithClipsBothHave()
    {
        using var both = TwoMounts.Load();
        var yard = Mounts.Find("gryphon")!.Yard!;
        Assert.Equal(["greet", "play_pounce", "preen", "stretch"], yard.Clips.Keys.Order());
        Assert.Equal(yard.Clips.Keys.Order(), yard.Wired.Order());
        foreach (var meeting in yard.Meetings)
        {
            var partners = Mounts.All.Where(m => m.Yard is { } own && own.MatchesAnyTag(meeting.WithTags)).ToArray();
            Assert.NotEmpty(partners);
            Assert.All(partners, m => Assert.NotNull(m.Yard!.WiredClipId(meeting.SecondClipName)));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlayChecksSpaceBehindBothActualPartnersWithOnePlacementPerFrame(bool blocked)
    {
        var (_, book, host, home, player, _) = MakeWorld();
        host.StepSeconds = 0.05;
        host.FakeStates["play"] = 9752;
        host.Players.Add(new(0, 0, 25));
        for (var i = 0; i < 2; i++)
        {
            var bed = book.OnPropJoined(new((uint)i + 1), StablePieceKind.StrawBed, new(i * 6.5, 0, 0), i == 0 ? 90 : -90)!;
            Assert.True(book.Assign(player, bed.Id, Guid.NewGuid(), Mounts.Default, false, "Friend", Liveries.Default, null, wanders: true).Ok);
        }
        var checks = 0;
        HashSet<EntityId> checkedBehind = [];
        host.YardClearCheck = (at, yaw, distance, _, self, _) =>
        {
            if (checks++ > 0) return Probe.Later;
            if (Math.Abs(distance - 2.0) > 0.001) return Probe.Yes;
            Assert.Equal(host.Bodies[self].At, at);
            checkedBehind.Add(self);
            return blocked && checkedBehind.Count == 2 ? Probe.No : Probe.Yes;
        };
        for (var frame = 0; frame < 200 && checkedBehind.Count < 2; frame++)
        {
            checks = 0;
            home.Tick(host.StepSeconds);
        }
        Assert.Equal(2, checkedBehind.Count);
        Assert.Equal(!blocked, host.LastClip.Values.Contains(9752u));
    }

    [Fact]
    public void AMeetingClosesTheActualGapAtSixtyHertzAndStopsForNewArmor()
    {
        var (_, book, host, home, player, _) = MakeWorld();
        host.StepSeconds = 1.0 / 60;
        host.FakeStates["greet"] = 9751;
        host.Players.Add(new(0, 0, 25));
        var horse = Mounts.Default;
        for (var i = 0; i < 2; i++)
        {
            var bed = book.OnPropJoined(new((uint)i + 1), StablePieceKind.StrawBed, new(i * 7.5, 0, 0), i == 0 ? 90 : -90)!;
            Assert.True(book.Assign(player, bed.Id, Guid.NewGuid(), horse, false, "Friend", horse.Coats[0].Key, null, wanders: true).Ok);
        }

        var checks = 0;
        host.YardClearCheck = (_, _, _, _, _, _) => checks++ == 0 ? Probe.Yes : Probe.Later;
        YardMeeting? greet = null;
        for (var frame = 0; frame < 900; frame++)
        {
            checks = 0;
            home.Tick(host.StepSeconds);
            if (home.ActiveMeetings.FirstOrDefault() is { Phase: YardMeetingPhase.Acting } m)
            {
                greet = m;
                break;
            }
        }
        Assert.NotNull(greet);
        var a = host.Bodies[greet.First.Body];
        var b = host.Bodies[greet.Second.Body];
        Assert.InRange(a.At.DistanceTo(greet.FirstSpot), 0, 0.05);
        Assert.InRange(b.At.DistanceTo(greet.SecondSpot), 0, 0.05);
        Assert.InRange(a.At.DistanceTo(b.At), 4.82, 5.02);
        Assert.Equal(9751u, host.LastClip[greet.First.Body]);
        Assert.NotEqual(9751u, host.LastClip[greet.Second.Body]);
        host.Rules.MountsWearArmorAtHome = true;
        greet.First.Place.Record.MountArmor = "l3";
        home.Tick(host.StepSeconds);
        Assert.Empty(home.ActiveMeetings);
        Assert.NotEqual(9751u, host.LastClip[greet.First.Body]);
    }

    // Start the pair awake. A long spawn tick can already use up a random idle timer and
    // send one of them for a nap before the first meeting scan.
    private static void SpawnTwoAwake(HomeLife home)
    {
        home.Tick(0.05);
        Assert.Single(home.Active).Timer = 30;
        home.Tick(HomeLife.ScanEvery + 0.1);
        Assert.Equal(2, home.ActiveCount);
        foreach (var live in home.Active) live.Timer = 30;
    }

    [Fact]
    public void HorseAndPegasusMeetWithExactDistanceAngleDelayAndUnwiredClipsStaySilent()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        hh.SimulateMovement = true;
        hh.Rules.HomeWanderMeters = 20;
        var horse = Mounts.Find("horse")!;
        var pegasus = Mounts.Find("pegasus")!;
        var bed1 = book.OnPropJoined(new(981), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var bed2 = book.OnPropJoined(new(982), StablePieceKind.StrawBed, new(16, 0, 10), 0)!;
        Assert.True(book.Assign(alice, bed1.Id, Guid.NewGuid(), horse, false, "Bay", horse.Coats[0].Key, null, wanders: true).Ok);
        Assert.True(book.Assign(alice, bed2.Id, Guid.NewGuid(), pegasus, false, "Skye", pegasus.Coats[0].Key, null, wanders: true).Ok);
        hh.Players.Add(new(40, 0, 40));
        SpawnTwoAwake(home);

        // 1. With NO yard clips wired (FakeStates has no "greet"): never tries to play an unwired clip; only looks calmly!
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        var look = Assert.Single(home.ActiveMeetings);
        Assert.Null(look.Spec);
        Assert.Equal(YardMeetingPhase.Looking, look.Phase);
        for (var i = 0; i < 40 && home.ActiveMeetings.Count > 0; i++) home.Tick(0.25);
        Assert.Empty(home.ActiveMeetings);

        // 2. Wire greet + groom + play clips and pick "greet" -> exact 4.92 m, 180 deg, 0.3 s second delay!
        hh.FakeStates["greet"] = 9101;
        hh.FakeStates["groom_in"] = 9102;
        hh.FakeStates["groom"] = 9103;
        hh.FakeStates["groom_out"] = 9104;
        hh.FakeStates["play"] = 9105;
        foreach (var l in home.Active)
        {
            l.MeetingCooldownUntil = 0;
            l.Routine = HomeRoutine.Standing;
            l.Timer = 10;
        }
        home.MeetingPickerForTests = (_, _, list) => list.ToList().FindIndex(x => x.Spec.Kind == "greet");
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        var greet = Assert.Single(home.ActiveMeetings);
        Assert.Equal("greet", greet.Spec!.Kind);
        Assert.Equal(4.92, Flat.Of(greet.FirstSpot).To(Flat.Of(greet.SecondSpot)), 2);
        var yawDiff = Math.Abs(((greet.SecondYaw - greet.FirstYaw + 540) % 360) - 180);
        Assert.Equal(180.0, yawDiff, 2);

        // Advance through approach into synchronized Acting with 0.3 s delay!
        for (var i = 0; i < 120 && greet.Phase == YardMeetingPhase.Approaching; i++) home.Tick(0.25);
        Assert.Equal(YardMeetingPhase.Acting, greet.Phase);
        home.Tick(0.1); // t = 0.1 -> First started, Second waiting for 0.3 s delay!
        Assert.True(greet.FirstClipStarted);
        Assert.False(greet.SecondClipStarted);
        Assert.Equal(9101u, hh.LastClip[greet.First.Body]);
        home.Tick(0.25); // t = 0.35 -> Second now started!
        Assert.True(greet.SecondClipStarted);
        Assert.Equal(9101u, hh.LastClip[greet.Second.Body]);

        // 3. Armor exclusion: wearing l3 blocks greet, wearing ANY armor blocks groom!
        home.CancelMeeting(greet.First);
        Assert.Empty(home.ActiveMeetings);
        hh.Rules.MountsWearArmorAtHome = true;
        bed1.Record.MountArmor = "l3";
        foreach (var l in home.Active) { l.MeetingCooldownUntil = 0; l.Routine = HomeRoutine.Standing; l.Timer = 10; }
        home.MeetingPickerForTests = (_, _, list) =>
        {
            Assert.DoesNotContain(list, x => x.Spec.Kind is "greet" or "groom");
            return list.ToList().FindIndex(x => x.Spec.Kind == "play");
        };
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        var play = Assert.Single(home.ActiveMeetings);
        Assert.Equal("play", play.Spec!.Kind);
    }

    [Fact]
    public void FoxAndLeopardPlayAtExactHandoverSpecAndChaseAtATrotAndIncompatiblePairOnlyLooks()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        hh.SimulateMovement = true;
        hh.Rules.HomeWanderMeters = 20;
        var fox = Mounts.Find("fox")!;
        var leopard = Mounts.Find("leopard")!;
        var horse = Mounts.Find("horse")!;
        hh.FakeStates["greet"] = 9201;
        hh.FakeStates["play_bow"] = 9202;
        hh.FakeStates["play_swat"] = 9203;

        var bedF = book.OnPropJoined(new(983), StablePieceKind.StrawBed, new(10, 0, 10), 0)!;
        var bedL = book.OnPropJoined(new(984), StablePieceKind.StrawBed, new(15, 0, 10), 0)!;
        Assert.True(book.Assign(alice, bedF.Id, Guid.NewGuid(), fox, false, "Rusty", fox.Coats[0].Key, null, wanders: true).Ok);
        Assert.True(book.Assign(alice, bedL.Id, Guid.NewGuid(), leopard, false, "Snow", leopard.Coats[0].Key, null, wanders: true).Ok);
        hh.Players.Add(new(40, 0, 40));
        SpawnTwoAwake(home);

        // Pick play: Fox initiates play_bow at t=0, Leopard answers play_swat 0.4 s later at 5.0 m, then chase at a trot!
        home.MeetingPickerForTests = (_, _, list) => list.ToList().FindIndex(x => x.Spec.Kind == "play");
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        var m = Assert.Single(home.ActiveMeetings);
        Assert.Equal("fox", m.First.Mount.Key);
        Assert.Equal("leopard", m.Second.Mount.Key);
        Assert.Equal(5.0, Flat.Of(m.FirstSpot).To(Flat.Of(m.SecondSpot)), 2);
        Assert.Equal(0.4, m.SecondDelay, 2);

        var sawTrot = false;
        for (var i = 0; i < 200 && home.ActiveMeetings.Count > 0; i++)
        {
            home.Tick(0.25);
            if (m.Phase == YardMeetingPhase.Trotting) { sawTrot = true; break; }
        }
        Assert.True(sawTrot);

        // Mid-meeting vacate/call cancels cleanly: partner returns to Standing immediately with zero jump!
        var partner = m.Second;
        var partnerPosBefore = partner.At;
        home.VacateForCall(m.First.Owner, m.First.MountId, false, new(40, 0, 40));
        Assert.Empty(home.ActiveMeetings);
        Assert.Null(partner.Meeting);
        Assert.Equal(HomeRoutine.Standing, partner.Routine);
        Assert.Equal(partnerPosBefore, partner.At);

        // Incompatible pair (horse + leopard) only looks at each other, never plays greet!
        book.Unassign(alice, bedF.Id);
        Assert.True(book.Assign(alice, bedF.Id, Guid.NewGuid(), horse, false, "Bay", horse.Coats[0].Key, null, wanders: true).Ok);
        home.MeetingPickerForTests = null;
        home.Tick(HomeLife.ScanEvery + 0.1);
        foreach (var l in home.Active) { l.MeetingCooldownUntil = 0; l.Routine = HomeRoutine.Standing; l.Timer = 10; }
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        var compat = Assert.Single(home.ActiveMeetings);
        Assert.Null(compat.Spec);
        Assert.Equal(YardMeetingPhase.Looking, compat.Phase);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASharedBaskUsesEachPartnersOwnDescentLoopAndRise(bool mountDuringBask)
    {
        var (_, book, host, home, player, key) = MakeWorld();
        host.Players.Add(new(32, 0, 30));
        host.StepSeconds = .1;
        var stages = new[] { "bed_down", "bask_in", "bask", "bask_out", "bed_up", "bed_up_quick" };
        for (var i = 0; i < stages.Length; i++) host.FakeStates[stages[i]] = (uint)(9820 + i);
        foreach (var (name, x) in new[] { ("turtle", 3), ("croc", 10) })
        {
            var mount = Mounts.Find(name)!;
            var bed = book.OnPropJoined(new((uint)(700 + x)), StablePieceKind.WideStrawBed, new(x, 0, 0), 0)!;
            Assert.True(book.Assign(player, bed.Id, Guid.NewGuid(), mount, false, name, mount.Coats[0].Key, null, wanders: true).Ok);
        }
        home.MeetingPickerForTests = (_, _, list) => list.ToList().FindIndex(x => x.First.Mount.Key == "turtle");
        SpawnTwoAwake(home);
        home.Tick(HomeLife.MeetingScanEvery + .1);
        var m = Assert.Single(home.ActiveMeetings);
        Assert.Equal(4.1, m.FirstSpot.DistanceTo(m.SecondSpot), 2);
        Assert.Equal(m.FirstYaw, m.SecondYaw, 2);
        for (var i = 0; i < 180 && m.Phase != YardMeetingPhase.Acting; i++) home.Tick(.1);
        Assert.Equal(YardMeetingPhase.Acting, m.Phase);
        List<uint> first = [], second = [];
        for (var i = 0; i < 320 && home.ActiveMeetings.Count != 0; i++)
        {
            first.Add(host.LastClip[m.First.Body]);
            second.Add(host.LastClip[m.Second.Body]);
            if (mountDuringBask && first[^1] == 9822 && second[^1] == 9822)
            {
                host.OwnerPlayers[key] = player;
                host.EntityPositions[player] = m.First.At;
                home.RequestMount(player, m.First.Place.Id, m.First.Body);
                Assert.Empty(home.ActiveMeetings);
                Assert.Empty(host.Handovers);
                Assert.All(home.Active, l => Assert.Equal("bed_up_quick", l.ActiveClip));
                for (var tick = 0; tick < 21 && host.Handovers.Count == 0; tick++) home.Tick(.1);
                Assert.Equal(m.First.MountId, Assert.Single(host.Handovers).MountId);
                Assert.Equal(HomePosture.Standing, m.Second.Posture);
                return;
            }
            home.Tick(.1);
        }
        Assert.False(mountDuringBask);
        Assert.Empty(home.ActiveMeetings);
        foreach (var clips in new[] { first, second })
        {
            Assert.Equal(new uint[] { 9820, 9821, 9822, 9823, 9824 }, clips.Where(c => c >= 9820 && c <= 9825).Distinct());
            Assert.InRange(clips.Count(c => c == 9822), 119, 121);
        }
        Assert.InRange(first.Count(c => c == 9820), 43, 45);
        Assert.InRange(second.Count(c => c == 9820), 33, 35);
        Assert.InRange(first.Count(c => c == 9824), 35, 37);
        Assert.InRange(second.Count(c => c == 9824), 25, 27);
        Assert.All(home.Active, l => Assert.Equal(HomePosture.Standing, l.Posture));
    }

    [Fact]
    public void ADragonVisitorCanAlsoBaskAloneAndReturnHomeOnItsFeet()
    {
        var (_, book, host, home, player, _) = MakeWorld();
        host.Players.Add(new(25, 0, 25));
        var mount = Mounts.Find("croc")!;
        var bed = book.OnPropJoined(new(714), StablePieceKind.WideStrawBed, default, 0)!;
        Assert.True(book.Assign(player, bed.Id, Guid.NewGuid(), mount, false, null, mount.Coats[0].Key, null, wanders: true).Ok);
        var stages = new[] { "bed_down", "bask_in", "bask", "bask_out", "bed_up" };
        for (var i = 0; i < stages.Length; i++) host.FakeStates[stages[i]] = (uint)(9820 + i);
        home.Tick(.25);
        var live = Assert.Single(home.Active);
        live.WasWandering = true;
        for (var turn = 0; turn < 200 && live.Routine != HomeRoutine.YardSoloAct; turn++)
        {
            host.Bodies[live.Body] = (new(0, 0, 8), 0);
            live.Routine = HomeRoutine.Standing;
            live.Timer = 0;
            home.Tick(.25);
        }
        Assert.Equal("bed_down", live.ActiveClip);
        Assert.Equal(stages.Skip(1), live.PendingClips.Select(c => c.Clip));
        for (var tick = 0; tick < 100 && live.ActiveClip != "bask"; tick++) home.Tick(.25);
        Assert.Equal("bask", live.ActiveClip);
        host.IsNight = true;
        home.Tick(.25);
        Assert.Equal(HomeRoutine.ReturningToBed, live.Routine);
        Assert.Equal("bed_up", live.ActiveClip);
        Assert.Empty(live.PendingClips);
    }

    [Fact]
    public void MeetingsRespectPairCapPerPlayerAndSmallMountCanVisitRoostDragon()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        hh.SimulateMovement = true;
        hh.Rules.MountsAtHomeCap = 12;
        hh.Rules.HomeWanderMeters = 20;
        hh.FakeStates["greet"] = 9301;
        var horse = Mounts.Find("horse")!;
        hh.Players.Add(new(50, 0, 50));

        // 8 wandering horses close together -> at most MaxPairsPerPlayer (3) simultaneous meetings around one player!
        for (var i = 0; i < 8; i++)
        {
            var bed = book.OnPropJoined(new((uint)(990 + i)), StablePieceKind.StrawBed, new(i * 3, 0, 0), 0)!;
            Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), horse, false, $"H{i}", horse.Coats[0].Key, null, wanders: true).Ok);
            home.Tick(HomeLife.ScanEvery + 0.1);
        }
        Assert.Equal(8, home.ActiveCount);
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        Assert.InRange(home.ActiveMeetings.Count, 1, HomeLife.MaxPairsPerPlayer);

        // Fresh yard: small fox approaches calm dragon on her roost -> exact 9.39 m at 100%, 180 deg, 1.2 s delay into greet!
        home.Reset();
        book.Reset();
        var fox = Mounts.Find("fox")!;
        var roost = book.OnPropJoined(new(1010), StablePieceKind.Roost, new(0, 0, 0), 0)!;
        var foxBed = book.OnPropJoined(new(1011), StablePieceKind.StrawBed, new(0, 0, 11.5), 0)!;
        Assert.True(book.Assign(alice, roost.Id, Guid.NewGuid(), null, true, "Ember", DragonBook.Names[0], null, wanders: false).Ok);
        Assert.True(book.Assign(alice, foxBed.Id, Guid.NewGuid(), fox, false, "Kit", fox.Coats[0].Key, null, wanders: true).Ok);
        hh.FakeStates["greet"] = 9302;
        hh.Players[0] = new(35, 0, 35);
        home.DragonYardClipsWired = new HashSet<string>(StringComparer.Ordinal);
        SpawnTwoAwake(home);

        // Unwired dragon sniff_low must NEVER start a roost visit.
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        Assert.Empty(home.ActiveMeetings);

        // Wire sniff_low -> fox walks to exact 9.39 m straight ahead of dragon, turned 180°, starts greet 1.2 s after sniff_low!
        home.DragonYardClipsWired = new HashSet<string>(["sniff_low"], StringComparer.Ordinal);
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        var visit = Assert.Single(home.ActiveMeetings);
        Assert.True(visit.IsRoostVisit);
        Assert.True(visit.First.IsDragon);
        Assert.Equal(9.39, Flat.Of(visit.FirstSpot).To(Flat.Of(visit.SecondSpot)), 2);
        Assert.Equal(180.0, Math.Abs(((visit.SecondYaw - visit.FirstYaw + 540) % 360) - 180), 2);
        Assert.Equal(1.2, visit.SecondDelay, 2);
        for (var i = 0; i < 120 && visit.Phase == YardMeetingPhase.Approaching; i++) home.Tick(0.25);
        Assert.Equal(YardMeetingPhase.Acting, visit.Phase);
        home.Tick(0.25); // t = 0.25 s: dragon sniffing low, fox waiting for 1.2 s delay
        Assert.Equal("sniff_low", hh.LastDragonClip[visit.First.Body]);
        Assert.False(visit.SecondClipStarted);
        for (var i = 0; i < 5; i++) home.Tick(0.25); // t = 1.5 s > 1.2 s: fox now greets!
        Assert.True(visit.SecondClipStarted);
        Assert.Equal(9302u, hh.LastClip[visit.Second.Body]);

        // Horse cannot greet a dragon under 70% (60% -> skipped), but DOES greet at 80% at exact 7.66 m!
        home.Reset();
        book.Reset();
        hh.Rules.DragonSize = 60;
        var roost2 = book.OnPropJoined(new(1012), StablePieceKind.Roost, new(0, 0, 0), 0)!;
        var horseBed = book.OnPropJoined(new(1013), StablePieceKind.StrawBed, new(0, 0, 10), 0)!;
        Assert.True(book.Assign(alice, roost2.Id, Guid.NewGuid(), null, true, "Ember", DragonBook.Names[0], null, wanders: false).Ok);
        Assert.True(book.Assign(alice, horseBed.Id, Guid.NewGuid(), horse, false, "Bay", horse.Coats[0].Key, null, wanders: true).Ok);
        home.DragonYardClipsWired = new HashSet<string>(["sniff_low"], StringComparer.Ordinal);
        SpawnTwoAwake(home);
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        Assert.Empty(home.ActiveMeetings);

        hh.Rules.DragonSize = 80;
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        var horseVisit = Assert.Single(home.ActiveMeetings);
        Assert.True(horseVisit.IsRoostVisit);
        Assert.Equal(7.66, Flat.Of(horseVisit.FirstSpot).To(Flat.Of(horseVisit.SecondSpot)), 2);
        Assert.Equal(1.2, horseVisit.SecondDelay, 2);
    }

    [Fact]
    public void HungryHomeMountStillOffersRideAndGuidesSaySneakInteract()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.OwnerPlayers[aliceKey] = alice;

        var stall = book.OnPropJoined(new(1020), StablePieceKind.Stall, new(10, 0, 10), 0)!;
        var roost = book.OnPropJoined(new(1021), StablePieceKind.Roost, new(30, 0, 10), 0)!;
        var horseId = Guid.NewGuid();
        var dragonId = Guid.NewGuid();
        Assert.True(book.Assign(alice, stall.Id, horseId, Mounts.Default, false, "Star", Mounts.Default.Coats[0].Key, null).Ok);
        Assert.True(book.Assign(alice, roost.Id, dragonId, null, true, "Ember", DragonBook.Names[0], null).Ok);
        hh.Cares[(aliceKey, horseId, false)] = new CareRecord { Food = 0.25 };
        hh.Cares[(aliceKey, dragonId, true)] = new CareRecord { Food = 0.25 };
        hh.Players.Add(new(20, 0, 10));
        hh.EntityPositions[alice] = new(20, 0, 10);

        for (var i = 0; i < 4 && home.ActiveCount < 2; i++) home.Tick(HomeLife.ScanEvery + 0.1);
        home.Tick(0.25);

        Assert.Equal(2, home.ActiveCount);
        var horseBody = home.BodyOf(aliceKey, horseId, false)!.Body;
        var dragonBody = home.BodyOf(aliceKey, dragonId, true)!.Body;
        Assert.True(hh.RideOffers.TryGetValue(horseBody, out var horseOffer) && horseOffer.Owner == alice);
        Assert.True(hh.RideOffers.TryGetValue(dragonBody, out var dragonOffer) && dragonOffer.Owner == alice);

        // Plain Interact keeps one-press Ride at home even when hungry (both horse in stall and dragon on roost).
        hh.EntityPositions[alice] = new(8.9, 0, 10.2);
        horseOffer.OnMount(alice);
        hh.EntityPositions[alice] = new(29.5, 0, 13.5);
        dragonOffer.OnMount(alice);
        Assert.Equal(2, hh.Handovers.Count);
        Assert.Contains(hh.Handovers, h => h.MountId == horseId && !h.IsDragon);
        Assert.Contains(hh.Handovers, h => h.MountId == dragonId && h.IsDragon);

        // Player guides must therefore instruct Sneak + Interact at home as well as out, never plain Interact.
        foreach (var file in (string[])["README.md", "CHANGELOG.md"])
        {
            var line = File.ReadLines(Path.Combine(AssetAndProjectTests.RepoRoot, file))
                .Single(l => l.Contains("/horse feed", StringComparison.Ordinal) && l.Contains("Sneak + Interact", StringComparison.Ordinal));
            var clause = Regex.Match(line, @"\([^)]*`Sneak \+ Interact`[^)]*\)");
            Assert.True(clause.Success, $"{file}: missing hand-feeding clause in \"{line}\"");
            Assert.Contains("at home", clause.Value, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("out", clause.Value, StringComparison.OrdinalIgnoreCase);
            var withoutSneak = clause.Value.Replace("`Sneak + Interact`", "", StringComparison.Ordinal);
            Assert.DoesNotContain("interact", withoutSneak, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void PlayerAboveOrBelowStallDoesNotWakeOrBlockNightSleep()
    {
        var (_, book, hh, home, alice, _) = MakeWorld();
        var stall = book.OnPropJoined(new EntityId(1030), StablePieceKind.Stall, new WorldPosition(10, 0, 10), 0)!;
        book.Assign(alice, stall.Id, Guid.NewGuid(), Mounts.Default, false, "Napper", Mounts.Default.Coats[0].Key, null);

        // Player working or sleeping in a room 8 m directly above the stall keeps it loaded without blocking sleep.
        hh.Players.Add(new WorldPosition(10, 8, 10));
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);

        hh.IsNight = true;
        for (var i = 0; i < 25; i++) home.Tick(1.0);
        Assert.Equal(HomeRoutine.Sleeping, live.Routine);

        // One storey above the 3.4 m stall (4 m) or in a cellar below (-8 m) still leaves the sleeper undisturbed.
        foreach (var y in new[] { 8.0, 4.0, -4.0, -8.0 })
        {
            hh.Players[0] = new WorldPosition(10, y, 10);
            home.Tick(0.5);
            Assert.Equal(HomeRoutine.Sleeping, live.Routine);
        }

        // A nearby player on the same level (even on slight steps) wakes the sleeper.
        hh.Players[0] = new WorldPosition(10, 1.5, 12);
        home.Tick(0.5);
        Assert.NotEqual(HomeRoutine.Sleeping, live.Routine);

        // With one player upstairs and another far away on the ground, the animal settles again, then wakes when the ground player approaches.
        hh.Players[0] = new WorldPosition(10, 8, 10);
        hh.Players.Add(new WorldPosition(10, 0, 30));
        live.NightDelay = 0;
        for (var i = 0; i < 25 && live.Routine != HomeRoutine.Sleeping; i++) home.Tick(0.5);
        Assert.Equal(HomeRoutine.Sleeping, live.Routine);

        hh.Players[1] = new WorldPosition(10, 0, 12);
        home.Tick(0.5);
        Assert.NotEqual(HomeRoutine.Sleeping, live.Routine);
    }

    [Fact]
    public void PlayerAboveOrBelowDoesNotTriggerYardYieldGreetBlockPathOrCancelMeeting()
    {
        var (_, book, hh, home, alice, aliceKey) = MakeWorld();
        hh.SimulateMovement = true;
        hh.OwnerPlayers[aliceKey] = alice;
        hh.Rules.HomeWanderMeters = 15;
        var bed = book.OnPropJoined(new EntityId(1031), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        Assert.True(book.Assign(alice, bed.Id, Guid.NewGuid(), Mounts.Default, false, "Calm", Liveries.Default, null, wanders: true).Ok);
        hh.Players.Add(new WorldPosition(30, 0, 30));
        home.Tick(HomeLife.ScanEvery + 0.1);
        var live = Assert.Single(home.Active);

        // 1. Yielding: players upstairs or downstairs directly over the mount do not make it step aside.
        hh.Bodies[live.Body] = (new WorldPosition(18, 0, 10), 0);
        live.WasWandering = true;
        live.Routine = HomeRoutine.Standing;
        live.Timer = 20;
        foreach (var y in new[] { 8.0, 4.0, -8.0 })
        {
            hh.Players[0] = new WorldPosition(18, y, 10);
            home.Tick(0.25);
            Assert.Equal(HomeRoutine.Standing, live.Routine);
        }
        hh.Players[0] = new WorldPosition(18, 0, 11.2);
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.YieldingToPlayer, live.Routine);

        // 2. Owner greeting: owner upstairs/downstairs inside flat greet radius does not trigger greeting.
        live.Routine = HomeRoutine.Standing;
        live.Timer = 20;
        live.YieldCooldownUntil = 0;
        live.OwnerGreetCooldownUntil = 0;
        hh.Bodies[live.Body] = (new WorldPosition(18, 0, 10), 0);
        foreach (var y in new[] { 8.0, 4.0, -8.0 })
        {
            var upstairs = new WorldPosition(18, y, 14);
            hh.Players[0] = upstairs;
            hh.EntityPositions[alice] = upstairs;
            home.Tick(0.25);
            Assert.Equal(HomeRoutine.Standing, live.Routine);
            Assert.Equal(0, live.OwnerGreetCooldownUntil);
        }
        var onLevel = new WorldPosition(18, 0, 15.2);
        hh.Players[0] = onLevel;
        hh.EntityPositions[alice] = onLevel;
        home.Tick(0.25);
        Assert.True(live.Routine is HomeRoutine.GreetingOwner or HomeRoutine.Looking);

        // Active greeting cancels cleanly if the owner goes upstairs.
        live.Routine = HomeRoutine.GreetingOwner;
        live.TargetPoint = new WorldPosition(18, 0, 12.7);
        live.Timer = 10;
        hh.EntityPositions[alice] = new WorldPosition(18, 8, 15.2);
        hh.Players[0] = hh.EntityPositions[alice];
        home.Tick(0.25);
        Assert.Equal(HomeRoutine.Standing, live.Routine);

        // 3. Strolling path: a player overhead does not freeze a mount walking underneath.
        hh.Bodies[live.Body] = (new WorldPosition(18, 0, 10), 0);
        live.Routine = HomeRoutine.Strolling;
        live.TargetPoint = new WorldPosition(18, 0, 16);
        live.Timer = 10;
        live.Mind.Do(WildMood.Wandering, 10, goal: Flat.Of(live.TargetPoint), pace: WildPace.Walk);
        hh.Players[0] = new WorldPosition(18, 8, 11);
        hh.EntityPositions.Remove(alice);
        home.Tick(0.25);
        Assert.True(hh.Bodies[live.Body].At.Z > 10.0);

        // 4. Pair meeting: a player overhead does not cancel an active meeting, while a same-level player does.
        home.Reset();
        book.Reset();
        var horse = Mounts.Default;
        var b1 = book.OnPropJoined(new EntityId(1032), StablePieceKind.StrawBed, new WorldPosition(10, 0, 10), 0)!;
        var b2 = book.OnPropJoined(new EntityId(1033), StablePieceKind.StrawBed, new WorldPosition(15, 0, 10), 0)!;
        Assert.True(book.Assign(alice, b1.Id, Guid.NewGuid(), horse, false, "A", horse.Coats[0].Key, null, wanders: true).Ok);
        Assert.True(book.Assign(alice, b2.Id, Guid.NewGuid(), horse, false, "B", horse.Coats[0].Key, null, wanders: true).Ok);
        hh.Players[0] = new WorldPosition(40, 0, 40);
        SpawnTwoAwake(home);
        home.Tick(HomeLife.MeetingScanEvery + 0.1);
        Assert.Single(home.ActiveMeetings);

        hh.Players[0] = new WorldPosition(10, 8, 10);
        home.Tick(0.25);
        Assert.Single(home.ActiveMeetings);

        hh.Players[0] = new WorldPosition(10, 0, 10.5);
        home.Tick(0.25);
        Assert.Empty(home.ActiveMeetings);
    }
}
