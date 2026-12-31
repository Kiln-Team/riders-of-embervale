// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Kiln.TestKit;
using Xunit;

// HorseEvents is one for the whole mod, and so are its listeners: two tests at once would hear each other's horses.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace WarHorse.Tests;

internal sealed class FakeSub(Action? disposed = null) : IClip
{
    public ClipState State { get; set; } = ClipState.Runs;
    public bool Disposed { get; private set; }
    public void Dispose()
    {
        if (!Disposed) disposed?.Invoke();
        Disposed = true;
    }
}

internal sealed class FakeGaits : IGaitDriverHandle
{
    public uint? RequestedState { get; set; }
    public double? MeasuredSpeed => null;
    public string? Reason { get; set; }
    public bool Stopped { get; private set; }
    public void Stop() => Stopped = true;
}

internal sealed class FakeInput : IPlayerInputReader
{
    public PlayerInputSample Current { get; set; }
    public PlayerInputSample Read() => Current;
}

internal sealed class FakeView(EntityId rider, bool cameraBlocked) : ISaddleView
{
    public EntityId Rider { get; } = rider;
    public bool CameraBlockedAtStart { get; } = cameraBlocked;
    public bool CameraBlocked { get; private set; }
    public bool Stopped { get; private set; }
    /// <summary>The player's game hasn't given the camera back yet.</summary>
    public bool CameraStillOut { get; set; }
    public bool Drained => Stopped && !CameraStillOut;
    public bool CameraActiveOrPending => !Drained;
    public List<(HorseGait Gait, RiderAct Act)> Shown { get; } = [];
    /// <summary>The clips up and down, in order; null where the rider sits.</summary>
    public List<string?> Moves { get; } = [];
    public bool CameraGoesBack { get; private set; }
    public void Move(string? clip) => Moves.Add(clip);
    /// <summary>The poses in the air, each once until it changed; null where it is on the ground again.</summary>
    public List<string?> Flown { get; } = [];
    /// <summary>What only this animal does, by the rider's pose for it, each once until it changed; null where it goes as any other.</summary>
    public List<string?> Through { get; } = [];
    void ISaddleView.Through(string? pose)
    {
        if (Through.Count == 0 ? pose is not null : Through[^1] != pose) Through.Add(pose);
    }
    /// <summary>There is no saddle under them, as far as it was told.</summary>
    public bool Bare { get; set; }
    public void Unsaddled(bool bare) => Bare = bare;
    /// <summary>They have clips made on the bare back in the air, as in the game, unless they aim there.</summary>
    public bool Aims { get; set; }
    public bool OnBareBack => Bare && !Aims && Flown.Count > 0 && Flown[^1] is not null;
    /// <summary>What began in the back in the last step.</summary>
    public Beat Beat { get; private set; }
    public void Beats(Beat beat) => Beat = beat;
    public void Fly(string? pose)
    {
        if (Flown.Count == 0 ? pose is not null : Flown[^1] != pose) Flown.Add(pose);
    }
    /// <summary>What they did on a horse that bucks, step by step; null on any other.</summary>
    public List<BarePose?> Swayed { get; } = [];
    public void Sway(BarePose? pose) => Swayed.Add(pose);
    public List<double> Jolts { get; } = [];
    public List<double> JoltsAfter { get; } = [];
    public void Jolt(double hard, double after)
    {
        Jolts.Add(hard);
        JoltsAfter.Add(after);
    }
    public List<double> Met { get; } = [];
    public void Meets(double heavy) => Met.Add(heavy);
    public List<(AirPush Push, double After)> Pushes { get; } = [];
    public void Push(AirPush push, double after) => Pushes.Add((push, after));
    public void GiveCameraBack() => CameraGoesBack = true;
    /// <summary>Something that goes wrong as it is asked: "tick" or "stop".</summary>
    internal Action<string>? Trips { get; set; }
    public RideMotion? Ground { get; private set; }
    public void Tick(SaddleTick tick, HorseGait gait, RiderAct act, bool cameraBlocked, RideMotion? ground = null)
    {
        Trips?.Invoke("tick");
        Ground = ground;
        Shown.Add((gait, act));
        CameraBlocked = cameraBlocked;
    }
    public void Stop()
    {
        Trips?.Invoke("stop");
        Stopped = true;
    }
}

/// <summary>The bags of the players, and the disk: what a save writes is the test's to look at (<see cref="Saving"/>).</summary>
internal sealed class FakeArmors(Func<EntityRef, bool>? isAlive = null) : IArmorHost
{
    private bool Alive(EntityRef player) => isAlive?.Invoke(player) ?? !player.IsNone;
    /// <summary>The armours that this version of the mod has as items.</summary>
    public HashSet<string> Items { get; } = [.. HorseArmors.All.Select(a => a.Key), DragonArmor.Key];
    public Dictionary<EntityId, List<string>> Bags { get; } = [];
    public List<string> BagOf(EntityId player) => Bags.TryGetValue(player, out var bag) ? bag : Bags[player] = [];
    /// <summary>How many more armours fit into a bag.</summary>
    public int Room { get; set; } = 99;
    public int Saves { get; private set; }
    public bool SavesWork { get; set; } = true;
    /// <summary>What each call waits for before it does anything, and after it: a task that never ends is a crash right there.</summary>
    public Func<string, Task> At { get; set; } = _ => Task.CompletedTask;
    public Action Saving { get; set; } = () => { };
    /// <summary>The next payment ends without a word of whether the item is gone.</summary>
    public bool LosesReceipts { get; set; }
    public HashSet<Guid> Paid { get; } = [];

    public bool IsItem(string armor) => Items.Contains(armor);
    /// <summary>Off: the bags aren't there yet, as in the moment somebody joins.</summary>
    public bool BagsKnown { get; set; } = true;
    public IReadOnlyList<string>? Carried(EntityRef player) => BagsKnown && Alive(player) ? [.. BagOf(player.Id)] : null;

    public async Task<bool?> Take(EntityRef player, string armor, Guid request)
    {
        await At("before the item is taken");
        if (!Alive(player)) return false;
        if (!Paid.Contains(request))
        {
            if (!BagOf(player.Id).Remove(armor)) return false;
            Paid.Add(request);
        }
        await At("after the item is taken");
        return LosesReceipts ? null : true;
    }

    public async Task<bool> Give(EntityRef player, string armor)
    {
        await At("before the item is given");
        if (!Alive(player)) return false;
        if (Room <= 0) return false;
        Room--;
        BagOf(player.Id).Add(armor);
        await At("after the item is given");
        return true;
    }

    public async Task<bool> Save()
    {
        await At("before the save");
        Saves++;
        if (SavesWork) Saving();
        await At("after the save");
        return SavesWork;
    }
}

/// <summary>The game as the parts of the herd see it: players, horses and foes in a flat empty world, a seat that seats at once, and a
/// note of everything the mod asked for.</summary>
internal sealed partial class FakeWorld : IStableHost, ISaddleHost, ISaddleCombatHost, IBlowHost, IHorseGuardHost, IShelterHost, IArrivalHost, IMannersHost
{
    /// <summary>With a herd, riders and orders are the herd's own. Without one the test says who rides.</summary>
    public Herd? Herd { get; set; }
    public IHeatHost? Fire { get; set; }
    public Func<WorldPosition, double, GroundHeightReading?>? FloorUnder { get; set; }
    public bool CanSenseGround => FloorUnder is not null;
    public GroundHeightReading? GroundUnder(WorldPosition from, double down) => FloorUnder?.Invoke(from, down);

    /// <summary>A horse for the horn, as before horses had to be tamed or cared for: what most tests are about needs one, and not where it came from.</summary>
    public HorseRules Rules => _rules ??= new(Settings) { HorsesMustBeTamed = false, MountsNeedCare = false };
    public HorseSettings Settings { get; } = new();
    private HorseRules? _rules;
    public bool Ready { get; set; } = true;
    public DateTime UtcNow { get; set; } = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);
    public bool IsTickThread => true;
    public List<string> Warnings { get; } = [];
    public List<string> Notes { get; } = [];
    public void Info(string message) => Notes.Add(message);
    public void Warn(string message)
    {
        // What a test finds wrong in here is an error like any other to the mod, which ends one ride for it and goes on.
        Assert.True(!message.Contains("Xunit.Sdk", StringComparison.Ordinal), message);
        Warnings.Add(message);
    }

    // ---------------------------------------------------------------------------------------------------------- players
    public Dictionary<EntityId, CharacterKey> Characters { get; } = [];
    public Dictionary<CharacterKey, HorseRecord> Records { get; } = [];
    public List<(EntityId Player, StableReply Line)> Told { get; } = [];
    public IEnumerable<string> KeysTold(EntityId player) => Told.Where(t => t.Player == player).Select(t => t.Line.Key);
    public CharacterKey CharacterOf(EntityId player) => Characters.GetValueOrDefault(player, CharacterKey.None);
    CharacterKey? ISaddleHost.PlayerCharacterOf(EntityId player) => Characters.TryGetValue(player, out var key) ? key : null;
    public PlayerRef RefOf(EntityId player) => new(Characters[player].Account, Characters[player].Id, new EntityRef(player, Session));
    /// <summary>The game counts it up when somebody comes back.</summary>
    public uint Session { get; set; } = 1;
    public IEnumerable<EntityId> InGame => Characters.Keys;
    public EntityId PlayerOf(CharacterKey character) => Characters.FirstOrDefault(c => c.Value == character).Key;
    public HorseRecord RecordOf(CharacterKey character) => Records.TryGetValue(character, out var r) ? r : (Records[character] = new HorseRecord());
    public Dictionary<CharacterKey, StableRecord> Stables { get; } = [];
    public StableRecord StableOf(CharacterKey character) => Stables.TryGetValue(character, out var s) ? s : (Stables[character] = new StableRecord());
    public void Tell(EntityId player, StableReply line) => Told.Add((player, line));
    public FakeArmors Armors { get; }
    IArmorHost IStableHost.Armors => Armors;
    public FakeWorld() => Armors = new(player => !player.IsNone && Characters.ContainsKey(player.Id) && RefOf(player.Id).Entity == player);

    // ----------------------------------------------------------------------------------------------------------- places
    public Dictionary<EntityId, WorldPosition> Places { get; } = [];
    public Dictionary<EntityId, double> Yaws { get; } = [];
    public HashSet<EntityId> Gone { get; } = [];
    public WorldPosition? PositionOf(EntityId entity) => !Gone.Contains(entity) && Places.TryGetValue(entity, out var at) ? at : null;
    // A body lies as much lower as it is deep in the ground.
    public EntityTransform? TransformOf(EntityId entity) => PositionOf(entity) is { } at
        ? new EntityTransform(at with { Y = at.Y - (Sits(entity) ? 0 : Deeps.GetValueOrDefault(entity)) }, Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(Yaws.GetValueOrDefault(entity) * Math.PI / 180)), Vector3.One)
        : null;
    public Func<WorldPosition, (Probe, WorldPosition)> GroundAt { get; set; } = above => (Probe.Yes, above with { Y = 0 });
    public Func<WorldPosition, WorldPosition, Probe> Sight { get; set; } = (_, _) => Probe.Yes;
    public Func<WorldPosition, bool> Water { get; set; } = _ => false;
    public (Probe Found, WorldPosition At) Ground(WorldPosition from, double down)
    {
        if (Loads || RaysEnd && down > 8) return (Probe.No, default);
        var (found, at) = GroundAt(from);
        return found == Probe.Yes && at.Y < from.Y - down ? (Probe.No, default) : (found, at);
    }
    /// <summary>What Kiln still loads: whoever asks once hears that there is no ground, whoever waits hears Later.</summary>
    internal bool Loads { get; set; }
    public (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => Loads ? (Probe.Later, default) : Ground(from, down);
    public Probe AwaitsClear(WorldPosition from, WorldPosition to) => Loads ? Probe.Later : Clear(from, to);
    public Probe Clear(WorldPosition from, WorldPosition to) => RaysEnd && from.DistanceTo(to) > 8 ? Probe.No : Sight(from, to);
    /// <summary>As on a real server: a ray loads 8 m of the air on its way with each question, and until it is through there is no ground, and something in the way.</summary>
    internal bool RaysEnd { get; set; }
    public (Probe Found, WorldPosition At) FromAbove(WorldPosition from, double down)
    {
        var (found, at) = GroundAt(from);
        return found == Probe.Yes && at.Y < from.Y - down ? (Probe.No, default) : (found, at);
    }
    public Probe ClearAbove(WorldPosition from, WorldPosition to) => Sight(from, to);
    public bool DeepWater(WorldPosition at) => Water(at);
    internal Func<WorldPosition, Probe> Standing { get; set; } = _ => Probe.Yes;
    /// <summary>As Kiln does: one such question in a step.</summary>
    internal bool AsksOnce { get; set; }
    internal bool Asked { get; set; }
    public Probe NothingStands(WorldPosition from, WorldPosition to, EntityId horse, EntityId rider)
    {
        if (horse.IsNone || rider.IsNone) return Probe.No;      // on a server these two are in each other's way, unless they are left out
        if (AsksOnce && Asked) return Probe.Later;
        Asked = true;
        return Standing(from) == Probe.Yes ? Standing(to) : Standing(from);
    }
    /// <summary>What stands there and no look from one place to another sees: trees, houses of the game's.</summary>
    internal List<HuntSolid> Solids { get; } = [];
    /// <summary>So many steps a look over them takes.</summary>
    internal int SolidsTake { get; set; }
    internal int SolidsAsked { get; private set; }
    public IHuntLook Around(WorldPosition min, WorldPosition max)
    {
        SolidsAsked++;
        return new SolidsLook([.. Solids.Where(s => s.Max.X >= min.X && s.Min.X <= max.X && s.Max.Z >= min.Z && s.Min.Z <= max.Z && s.Max.Y >= min.Y && s.Min.Y <= max.Y)], SolidsTake);
    }
    private sealed class SolidsLook(IReadOnlyList<HuntSolid> all, int takes) : IHuntLook
    {
        private int _left = takes;
        public IReadOnlyList<HuntSolid>? Next() => _left-- > 0 ? null : all;
    }
    public int StepsWaited { get; private set; }
    /// <summary>With it a step is over when the test says so.</summary>
    public Func<Task>? Step { get; set; }
    public Task NextStep()
    {
        StepsWaited++;
        return Step?.Invoke() ?? Task.CompletedTask;
    }
    public List<(EntityId Horse, WorldPosition At, double Yaw)> Moves { get; } = [];
    public void Move(EntityId horse, WorldPosition at, double yawDegrees)
    {
        Moves.Add((horse, at, yawDegrees));
        Places[horse] = at;
    }
    public List<FakeSub> Hurries { get; } = [];
    public IDisposable? Hurry(EntityId horse) => Keep(Hurries);
    public bool? Roof { get; set; } = false;
    /// <summary>How much air each of them asked for.</summary>
    public List<double> Headrooms { get; } = [];
    public bool? UnderLowRoof(EntityId player, Mount mount)
    {
        Headrooms.Add(mount.Headroom);
        return Roof;
    }
    public OwnerAir? Air { get; set; } = OwnerAir.No;
    public OwnerAir? AirOf(EntityId player) => Air;
    public bool RoomFor(EntityId player, string coat) => UnderLowRoof(player, WarHorse.Mounts.Of(coat)) != true;
    /// <summary>Off: they swim, or lie dead.</summary>
    public bool OnFeet { get; set; } = true;
    public bool OnTheirFeet(EntityId player) => OnFeet;

    // ----------------------------------------------------------------------------------------------------------- horses
    public Dictionary<EntityId, EntityId> Riders { get; } = [];
    public EntityId RiderOf(EntityId horse) => Herd?.Saddle.RiderOf(horse) ?? Riders.GetValueOrDefault(horse);
    public List<(EntityId Player, EntityId Horse)> Mounts { get; } = [];
    public StableReply Mount(EntityId player, EntityId horse)
    {
        Mounts.Add((player, horse));
        return Herd?.Saddle.Mount(player, horse) ?? StableReply.Done("");
    }
    public List<EntityId> EndedRides { get; } = [];
    public void EndRide(EntityId horse, StableReply why)
    {
        EndedRides.Add(horse);
        if (Herd is { } herd) herd.Saddle.EndRide(horse, why);
        else if (Riders.Remove(horse, out var rider)) Tell(rider, why);
    }
    /// <summary>The horses that the game has put to sleep, with nobody near them. Off: it doesn't say.</summary>
    public HashSet<EntityId> Asleep { get; } = [];
    public bool SaysWhoSleeps { get; set; } = true;
    public bool? IsAwake(EntityId horse) => SaysWhoSleeps ? !Asleep.Contains(horse) : null;
    public HashSet<PetId> Outside { get; } = [];
    public bool WaitsOutside(PetId pet) => Herd?.Shelter.WaitsOutside(pet) ?? Outside.Contains(pet);
    public void OwnerOrdered(PetId pet)
    {
        Outside.Remove(pet);
        Herd?.Shelter.Forget(pet);
    }
    private static readonly string[] s_coats = ["bay", "black", "grey", "chestnut", "cream"];
    /// <summary>There are models of three armours, whatever the mod has by now, and each coat's own in the armour of 1.0.0-beta.1.</summary>
    public HorseModels Looks { get; } = new(
    [
        new(s_coats.ToDictionary(c => c, c => "models/tack_" + c), ["t1", "t6", "l1"], s_coats.ToDictionary(c => c, c => c == "bay" ? "models/warhorse" : "models/warhorse_" + c)),
        new(new() { ["pegasus"] = "models/wild_pegasus" }, ["l1"]),
    ]);
    public Dictionary<EntityId, Guid?> LooksOn { get; } = [];
    public bool ChangesLooks { get; set; } = true;
    public bool SetLook(EntityId horse, Guid? model)
    {
        if (ChangesLooks) LooksOn[horse] = model;
        return ChangesLooks;
    }
    /// <summary>On: a Kiln that makes a creature's body a pet's.</summary>
    public bool TakesBodies { get; set; }
    public List<(PetId Pet, EntityId Body)> BodiesTaken { get; } = [];
    public List<bool> KeepHealths { get; } = [];
    /// <summary>What Kiln does before it answers: it throws, waits, or says why it doesn't take it; null: it takes it.</summary>
    public Func<EntityId, Task<string?>> Taking { get; set; } = _ => Task.FromResult<string?>(null);
    /// <summary>The kit has no creatures that it could take. It makes a body, and a test gives the wild one the number of that beforehand.</summary>
    public static readonly EntityId FirstOfTheKit = new(0x7000_0000);
    public async Task<PetResult> TakeBody(PlayerRef owner, PetId pet, EntityId body, bool keepHealth = true)
    {
        Assert.True(TakesBodies);
        BodiesTaken.Add((pet, body));
        KeepHealths.Add(keepHealth);
        if (await Taking(body) is { } why) return new PetResult(false, why, PetDesk.Get(pet), Guid.Empty, []);
        return await PetDesk.Summon(owner, pet);
    }
    public List<(EntityId Horse, double Share)> Shares { get; } = [];
    public void SetHealthShare(EntityId horse, double share) => Shares.Add((horse, share));
    public List<(EntityId Player, string Livery, WorldPosition? At)> Expected { get; } = [];
    /// <summary>With this, looking for a place takes as long as the test wants.</summary>
    public Queue<Task<bool>> Searches { get; } = [];
    /// <summary>There is open ground around the player for a horse to gallop in.</summary>
    public bool OpenGround { get; set; } = true;
    public List<double> Facing { get; } = [];
    public Task<bool> ExpectBody(EntityId player, string livery, WorldPosition? at, double? yaw = null)
    {
        Expected.Add((player, livery, at));
        if (yaw is { } facing) Facing.Add(facing);
        if (Searches.TryDequeue(out var search)) return search;
        return Herd?.Arrival.Expect(player, livery, at, yaw) ?? Task.FromResult(at is not null || OpenGround);
    }
    public void ForgetExpected(EntityId player) => Herd?.Arrival.Forget(player);
    public void BodyArrived(EntityId player, EntityId horse, string livery) => Herd?.Arrival.Arrived(player, horse, livery);
    public bool OnlyBodyOf(EntityId owner, string livery, WorldPosition made) => Herd?.Keeper.OnlyBodyOf(owner, livery, made) ?? true;
    public PetOrder? CurrentOrder { get; set; } = PetOrder.Follow;
    /// <summary>As when a request of the owner is still running: the mod's own order is skipped.</summary>
    public bool OrdersGetLost { get; set; }
    public PetOrder? OrderOf(HorseBody horse) => Herd is null ? CurrentOrder : PetDesk.Get(horse.Pet)?.RequestedOrder;
    public List<(EntityId Horse, PetOrder Order)> Orders { get; } = [];
    public void Order(HorseBody horse, PetOrder order)
    {
        Orders.Add((horse.Horse, order));
        if (OrdersGetLost) return;
        CurrentOrder = order;
        if (Herd is { } herd) _ = herd.Keeper.Send(horse, order);
    }
    public List<(EntityId Horse, EntityId Foe)> Sent { get; } = [];
    public void Send(HorseBody horse, EntityId foe)
    {
        Sent.Add((horse.Horse, foe));
        if (Herd is { } herd) _ = foe.IsNone ? herd.Keeper.CallOff(horse) : herd.Keeper.Send(horse, PetOrder.Attack, foe);
    }

    // ----------------------------------------------------------------------------------------------------- health, hits
    public Dictionary<EntityId, Health> Healths { get; } = [];
    public void SetHealth(EntityId entity, int now, int max = 100, bool invulnerable = false) =>
        Healths[entity] = new Health(now, max, now <= 0, true, invulnerable);
    public bool TryGetHealth(EntityId entity, out Health health) => Healths.TryGetValue(entity, out health);
    public void Heal(EntityId entity, int amount) => SetHealth(entity, Healths[entity].Current + amount, Healths[entity].Max);
    public bool IsHorseDead(EntityId horse) => TryGetHealth(horse, out var h) && (h.Dead || h.Current <= 0);
    public List<(EntityId Body, double Share)> Lost { get; } = [];
    public void Loses(EntityId body, double share)
    {
        Lost.Add((body, share));
        if (Healths.TryGetValue(body, out var health)) SetHealth(body, Math.Max(0, health.Current - (int)Math.Round(health.Max * share)), health.Max);
    }
    public List<FakeShoved> Shoves { get; } = [];
    public bool CanJump { get; set; } = true;
    public IShovedBody? Shoved(EntityId horse)
    {
        FakeShoved body = new(horse, CanJump);
        Shoves.Add(body);
        return body;
    }
    public void Passes() => Shoves.ForEach(s => s.Passes(1 / 30.0));
    public bool CombatReady { get; set; } = true;
    public bool CombatCapabilityAvailable => CombatReady;
    public bool HitsAvailable => CombatReady;
    public HashSet<EntityId> Enemies { get; } = [];
    public Dictionary<EntityId, GuardTarget> Targets { get; } = [];
    public HashSet<EntityId> Sneaking { get; } = [];
    public bool IsFoe(EntityId entity) => Enemies.Contains(entity);
    public GuardTarget TargetOf(EntityId entity) => Targets.TryGetValue(entity, out var kind) ? kind : Enemies.Contains(entity) ? GuardTarget.Hostile : GuardTarget.Spared;
    public bool IsSneaking(EntityId player) => Sneaking.Contains(player);
    public bool Stays(HorseBody horse) => OrderOf(horse) == PetOrder.Stay;
    public bool CanHurtHorse(EntityId attacker) => Enemies.Contains(attacker);
    public int ClearedShows { get; private set; }
    public void ClearShow(EntityId horse) => ClearedShows++;
    public HashSet<EntityId> Sleeping { get; } = [];
    public bool CanDefend(EntityId player) => Characters.ContainsKey(player) && !Sleeping.Contains(player);
    public Func<WorldPosition, bool> Deadly { get; set; } = _ => false;
    public bool Danger(WorldPosition at, bool swimming = false) => !swimming && DeepWater(at) || Tar(at) || Deadly(at);
    public List<WorldPosition> Dust { get; } = [];
    public void SlamDust(WorldPosition at, double radius) => Dust.Add(at);
    public bool CanGuardSteer { get; set; } = true;
    public bool GuardSteerRefused { get; set; }
    public List<FakeGuardSteer> GuardSteers { get; } = [];
    public IGuardSteer? Steer(HorseBody horse)
    {
        if (!CanGuardSteer) return null;
        var steer = new FakeGuardSteer(this, horse, GuardSteerRefused);
        GuardSteers.Add(steer);
        return steer;
    }
    public List<(EntityId Target, int Amount, EntityId Attacker, DamageOptions Options)> Forwarded { get; } = [];
    public Func<EntityId, int, Task<HitResult>>? DamageAnswer { get; set; }
    // As the engine does it: the hit is queued, and its task ends at a later step.
    public Task<HitResult> Damage(EntityId target, int amount, EntityId attacker, DamageOptions options)
    {
        Forwarded.Add((target, amount, attacker, options));
        return DamageAnswer?.Invoke(target, amount) ?? new TaskCompletionSource<HitResult>().Task;
    }
    public bool RefuseHurtEvents { get; set; }
    public List<(FakeSub Sub, IReadOnlyList<EntityId> Entities)> HurtSubs { get; } = [];
    public IEnumerable<IReadOnlyList<EntityId>> Listening => HurtSubs.Where(s => !s.Sub.Disposed).Select(s => s.Entities);
    public IDisposable SubscribeHurt(IReadOnlyList<EntityId> entities, Action<EntityHurtEvent> handler)
    {
        if (RefuseHurtEvents) throw new KilnUnavailableException("kiln.combat");
        var sub = new FakeSub();
        HurtSubs.Add((sub, entities));
        return sub;
    }

    // ------------------------------------------------------------------------------------------------------------ blows
    public int Level { get; set; } = 12;
    public int LevelOf(EntityId horse) => Level;
    int? IHorseGuardHost.LevelOf(EntityId horse) => Level > 0 ? Level : null;
    public List<(EntityId Horse, double Factor)> BlowFactors { get; } = [];
    public bool RefuseBlows { get; set; }
    public bool SetBlows(EntityId horse, double factor)
    {
        if (!RefuseBlows) BlowFactors.Add((horse, factor));
        return !RefuseBlows;
    }
    /// <summary>Each of these goes through every creature of the world.</summary>
    public int Searched { get; private set; }
    public IReadOnlyList<EntityId> FoesNear(WorldPosition at, double radius)
    {
        Searched++;
        return [.. Enemies.Where(e => PositionOf(e) is { } p && Math.Sqrt(Math.Pow(p.X - at.X, 2) + Math.Pow(p.Z - at.Z, 2)) <= radius)];
    }
    public List<(EntityId Target, int Amount, EntityId Attacker, HitReaction Reaction, byte Push)> Strikes { get; } = [];
    /// <summary>Who can't be held fast.</summary>
    public HashSet<EntityId> Unholdable { get; } = [];
    public bool MayHold(EntityId foe) => !Unholdable.Contains(foe);
    /// <summary>Who stands like a tree in the jaws.</summary>
    public HashSet<EntityId> Unthrowable { get; } = [];
    public bool MayThrow(EntityId foe) => !Unthrowable.Contains(foe);
    public bool CanCarry { get; set; } = true;
    public List<FakeHung> Hung { get; } = [];
    public ICarried? Carry(EntityId foe, EntityId by)
    {
        if (!CanCarry || PositionOf(foe) is not { } it || PositionOf(by) is not { } body) return null;
        var yaw = (float)(-Yaws.GetValueOrDefault(by) * Math.PI / 180);
        var way = System.Numerics.Vector3.Transform(new((float)(it.X - body.X), (float)(it.Y - body.Y), (float)(it.Z - body.Z)), System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, yaw));
        FakeHung hung = new(foe, by, new(way, System.Numerics.Quaternion.Identity));
        Hung.Add(hung);
        return hung;
    }
    public List<(EntityId Target, double Seconds, EntityId By)> Holds { get; } = [];
    public void Hold(EntityId foe, double seconds, EntityId by) => Holds.Add((foe, seconds, by));
    public List<(EntityId Target, double Seconds)> Sickened { get; } = [];
    public void ShowPoisoned(EntityId foe, double seconds, EntityId by) => Sickened.Add((foe, seconds));
    public List<(EntityId Target, int Amount, EntityId By)> Poisons { get; } = [];
    public void Poison(EntityId foe, int amount, EntityId by) => Poisons.Add((foe, amount, by));
    public void Strike(EntityId target, int amount, EntityId attacker, HitReaction reaction, byte pushBack) =>
        Strikes.Add((target, amount, attacker, reaction, pushBack));
    public double? HealthOf(EntityId foe) => TryGetHealth(foe, out var health) ? health.Dead ? 0 : health.Current : null;
    public bool ClipsWork { get; set; } = true;
    public List<(string Name, FakeSub Clip)> Clips { get; } = [];
    public ClipState ClipsStart { get; set; } = ClipState.Runs;
    public IClip? Play(EntityId horse, string sequence)
    {
        if (!ClipsWork) return null;
        var clip = new FakeSub { State = ClipsStart };
        Clips.Add((sequence, clip));
        return clip;
    }
    /// <summary>Kiln can start a horse and its rider in the same picture.</summary>
    public bool KeepsTime { get; set; } = true;
    /// <summary>How far before its beginning each clip on the clock was asked for.</summary>
    public List<(string Name, double In)> Starts { get; } = [];
    public IClip? PlayFrom(EntityId horse, string sequence, double startsIn)
    {
        Assert.True(KeepsTime);
        Assert.Contains(HorseClips.Timed.Concat(HorseClips.TimedOfOthers), c => c.Name == sequence);
        Starts.Add((sequence, startsIn));
        return Play(horse, sequence);
    }

    // ---------------------------------------------------------------------------------------------- what it does of itself
    public bool Fighting { get; set; }
    public bool Fights(HorseBody horse) => Herd?.Guard.Fights(horse.Pet) ?? Fighting;
    public List<(string Name, int Priority, FakeSub Clip)> Manners { get; } = [];
    public IDisposable? Play(EntityId horse, string clip, int priority)
    {
        if (!ClipsWork) return null;
        Manners.Add((clip, priority, new FakeSub()));
        return Manners[^1].Clip;
    }

    // -------------------------------------------------------------------------------------------------------- the seat
    public string? NoRiding { get; set; }
    public bool RidingAvailable(out string why) => (why = NoRiding ?? "").Length == 0;
    public string? NoSeats { get; set; }
    public string? MissingForSeats() => NoSeats;
    /// <summary>They stand there, and Kiln can't say which body they are.</summary>
    public HashSet<EntityId> Nameless { get; } = [];
    public AttachmentEntity? CaptureEndpoint(EntityId id) => Gone.Contains(id) || Nameless.Contains(id) ? null : default(AttachmentEntity);
    public Dictionary<EntityId, (string? Text, Action<OfferAccepted> Accept)> Prompts { get; } = [];
    public bool RefuseOwnWords { get; set; }
    public Dictionary<EntityId, double> OfferedWithin { get; } = [];
    public bool TryAddOffer(EntityId horse, string? text, Action<OfferAccepted> accept, double within, out string? reason)
    {
        OfferedWithin[horse] = within;
        reason = "custom text is off";
        if (RefuseOwnWords && text is not null) return false;
        Prompts[horse] = (text, accept);
        return true;
    }
    public void RemoveOffer(EntityId horse) => Prompts.Remove(horse);
    public string PromptFor(CharacterKey owner, string key) => key;
    public void Press(EntityId player, EntityId horse) => Prompts[horse].Accept(new OfferAccepted(player, horse));

    public Dictionary<RideSessionId, RideSnapshot> Seats { get; } = [];
    public List<RideSeat> Boarded { get; } = [];
    public RideReason RefuseBoarding { get; set; }
    /// <summary>Which body the next <see cref="Board"/> is on: the captured end is empty in tests.</summary>
    public EntityId SeatBody { get; set; }
    /// <summary>The same for several players at once: whose seat is on which body.</summary>
    internal Func<EntityId, EntityId>? BodyOf { get; set; }
    /// <summary>What the seat answers to an end; by default the rider is off at once.</summary>
    public (RideStatus Status, RideReason Reason) EndAnswer { get; set; } = (RideStatus.Ended, RideReason.Voluntary);
    public int EndCalls { get; private set; }
    private ulong _seats;
    /// <summary>The seat fails in the middle of its work.</summary>
    public bool BoardThrows { get; set; }
    public RideSnapshot Board(RideSeat seat, EntityId player)
    {
        if (BoardThrows) throw new InvalidOperationException("no lease");
        var body = BodyOf?.Invoke(player) ?? SeatBody;
        var id = new RideSessionId(1, body, 1, ++_seats);
        if (RefuseBoarding == RideReason.None)
            foreach (var current in Seats.Values)
                if (current.Id.Body == body && current.Status is RideStatus.Boarding or RideStatus.Active)
                    return current.Rider == player ? current : new RideSnapshot(id, player, SaddlePolicy.ModId, RideStatus.Refused, RideReason.SeatBusy);
        if (RefuseBoarding != RideReason.None) return new RideSnapshot(id, player, SaddlePolicy.ModId, RideStatus.Refused, RefuseBoarding);
        Boarded.Add(seat);
        return Seats[id] = new RideSnapshot(id, player, SaddlePolicy.ModId, RideStatus.Boarding, RideReason.None);
    }
    /// <summary>A seat takes the player, and gives up before they sit.</summary>
    public RideReason GivesUpBoarding { get; set; }
    public void SeatAll()
    {
        foreach (var (id, seat) in Seats.ToArray())
            if (seat.Status == RideStatus.Boarding)
                Seats[id] = GivesUpBoarding == RideReason.None ? seat with { Status = RideStatus.Active } : seat with { Status = RideStatus.Ended, Reason = GivesUpBoarding };
    }
    public void SetSeat(RideStatus status, RideReason reason = RideReason.None)
    {
        var last = Seats.Values.Last();
        Seats[last.Id] = last with { Status = status, Reason = reason };
    }
    // A ride Kiln doesn't know any more: its answer names no ride either.
    public RideSnapshot InspectRide(RideSessionId id) =>
        Seats.TryGetValue(id, out var seat) ? seat : new RideSnapshot(default, default, "", RideStatus.Refused, RideReason.Stale);
    public RideSnapshot EndRide(RideSessionId id)
    {
        EndCalls++;
        var seat = InspectRide(id);
        if (seat.Status is RideStatus.Boarding or RideStatus.Active && !_moves.ContainsKey(seat.Rider)) Seats[id] = seat = seat with { Status = EndAnswer.Status, Reason = EndAnswer.Reason };
        return seat;
    }
    RideStatus ISaddleCombatHost.InspectRide(RideSessionId session) => InspectRide(session).Status;
    /// <summary>Flying; null as on a Kiln that can't.</summary>
    public IFlightHost? Sky { get; set; }
    IFlightHost? ISaddleHost.Air => Sky;
    /// <summary>Diving; null as on a Kiln that can't.</summary>
    public IDiveHost? Depths { get; set; }
    public List<(string Look, WorldPosition At, double Size)> Sprays { get; } = [];
    public void Spray(AirEffect effect, WorldPosition at, double yawDegrees, double size, double count) => Sprays.Add((effect.Look, at, size));
    public int LetGoCalls { get; private set; }
    public RideSnapshot LetGo(RideSessionId id)
    {
        LetGoCalls++;
        return EndRide(id);
    }

    public FakeInput Input { get; } = new();
    public bool MissingMovement { get; set; }
    public bool CanReadMovement(EntityId rider) => !MissingMovement;
    /// <summary>Somebody's own keys, for a test with more than one.</summary>
    internal Func<EntityId, FakeInput>? KeysOf { get; set; }
    public IPlayerInputReader? CaptureInput(EntityId rider) => KeysOf?.Invoke(rider) ?? Input;
    public List<(EntityId Rider, int Slot, double Seconds)> Waits { get; } = [];
    public void TellWait(EntityId rider, int slot, double seconds) => Waits.Add((rider, slot, seconds));
    public List<(EntityId Rider, double Share, double Most, double Seconds)> Charges { get; } = [];
    public void TellCharge(EntityId rider, double share, double most, double seconds) => Charges.Add((rider, share, most, seconds));
    public bool Dodge { get; set; }
    public bool DodgeHeld(EntityId rider) => Dodge;
    public List<FakeSub> DodgeHolds { get; } = [];
    internal Action? TakingDodge { get; set; }
    public IDisposable? HoldDodge(EntityId rider)
    {
        TakingDodge?.Invoke();
        return Keep(DodgeHolds);
    }
    public bool JumpAvailable { get; set; } = true;
    public List<FakeGaits> Gaits { get; } = [];
    public List<string> GaitsOf { get; } = [];
    public IGaitDriverHandle? StartGaits(RideSnapshot ride, string creature)
    {
        GaitsOf.Add(creature);
        Gaits.Add(new FakeGaits());
        return Gaits[^1];
    }
    public bool CamerasLinger { get; set; }
    public List<FakeView> Views { get; } = [];
    public ISaddleView CreateView(RideSnapshot ride, Mount mount, string? climb, double seconds, bool cameraBlocked, bool bare = false)
    {
        Views.Add(new FakeView(ride.Rider, cameraBlocked) { CameraStillOut = CamerasLinger, Bare = bare });
        Views[^1].Move(climb);
        return Views[^1];
    }

    // -------------------------------------------------------------------------------------------------- getting on and off
    /// <summary>As on a server that can't move a rider, unless a test says otherwise: into the saddle at once, and off it on the spot.</summary>
    public bool CanMoveRiders { get; set; }
    /// <summary>Where each rider is on the horse, as the last move that arrived left them.</summary>
    public Dictionary<EntityId, AttachmentOffset> Riding { get; } = [];
    public List<AttachmentOffset> Way { get; } = [];
    /// <summary>Steps a move takes to arrive; until then the seat takes no other and doesn't let go.</summary>
    public int MoveTakes { get; set; } = 1;
    public MoveAnswer? MoveRefusal { get; set; }
    private readonly Dictionary<EntityId, (AttachmentOffset To, int Left)> _moves = [];
    public bool MoveOnItsWay => _moves.Count > 0;
    public void StepMoves()
    {
        foreach (var (rider, move) in _moves.ToArray())
            if (move.Left > 1) _moves[rider] = move with { Left = move.Left - 1 };
            else
            {
                Way.Add(Riding[rider] = move.To);
                _moves.Remove(rider);
            }
    }
    public List<(EntityId Rider, WayNote Note)> Shown { get; } = [];
    public void ShowWay(RideSnapshot ride, IPlaceWay way) => Shown.Add((ride.Rider, way.Note));
    public MoveAnswer MoveRider(RideSnapshot ride, AttachmentOffset to)
    {
        if (MoveRefusal is { } no) return no;
        if (_moves.ContainsKey(ride.Rider)) return MoveAnswer.Busy;
        if (Riding.TryGetValue(ride.Rider, out var now) && now == to) return MoveAnswer.There;
        _moves[ride.Rider] = (to, MoveTakes);
        return MoveAnswer.Sent;
    }
    public bool CanHoldStill { get; set; } = true;
    public int HeldStill { get; private set; }
    // Off: the horse goes on as Kiln's seat steers it, and its place is what the test says. On: Obey takes it where it was told to go.
    public bool CanDrive { get; set; }
    public List<HandlingOrder> Driven { get; } = [];
    /// <summary>What its body showed, each once until it changed. Off: it keeps to the gaits of Kiln's own driver.</summary>
    public bool CanShowLegs { get; set; } = true;
    public List<Legs> Shows { get; } = [];
    /// <summary>The state it shows now.</summary>
    public uint Showing { get; private set; }
    /// <summary>How far the horse leaned into its turn, step by step.</summary>
    public List<double> Bends { get; } = [];
    /// <summary>What its graph was told last of the pace it brakes from out of a leap.</summary>
    public double? Brakes { get; private set; }
    /// <summary>Something that goes wrong with a body as it shows what it does.</summary>
    internal Action<EntityId>? Trips { get; set; }
    /// <summary>The number for its gait, as its graph was told it last.</summary>
    public double? Goes { get; private set; }
    /// <summary>Off: its graph gets no numbers.</summary>
    public bool Mixes { get; set; } = true;
    /// <summary>And how far the rock that it climbs leans back.</summary>
    public double? Leans { get; private set; }
    public void Bend(EntityId horse, double bend, double? brakes = null, double? gait = null, double? slope = null)
    {
        Trips?.Invoke(horse);
        Bends.Add(bend);
        (Brakes, Goes, Leans, _bent) = (brakes, gait, slope, true);
    }
    /// <summary>Somebody bends it. As their hold on it ends its tail goes straight (<see cref="HorseTurns.Free"/>).</summary>
    private bool _bent;
    public void Straightens(EntityId horse, double tail) => (Brakes, _bent) = (tail, false);
    public WallTails Tails => _tails ??= new(this);
    private WallTails? _tails;
    /// <summary>What was heard of its body.</summary>
    public List<Call> Heards { get; } = [];
    public void Heard(Call call, EntityId horse) => Heards.Add(call);
    public bool Show(EntityId horse, Legs legs)
    {
        if (CanShowLegs && (Shows.Count == 0 || Shows[^1] != legs)) Shows.Add(legs);
        if (CanShowLegs) Showing = HorseClips.IdOf(legs);
        return CanShowLegs;
    }
    /// <summary>The game says itself whether a body's feet are down. Off: it says nothing.</summary>
    public bool KnowsFeet { get; set; }
    public bool? InAir(EntityId horse) => KnowsFeet && Places.TryGetValue(horse, out var at) ? _up || at.Y > Floor(at) : null;
    /// <summary>How high the ground is.</summary>
    internal Func<WorldPosition, double> Floor { get; set; } = static _ => 0;
    private Vector3 _flight;
    private bool _up;
    /// <summary>Metres of water over the bed at a place; land and surface are both at height 0. From <see cref="FloatsFrom"/> on a body floats.</summary>
    public Func<WorldPosition, double> Lake { get; set; } = _ => 0;
    /// <summary>As minSwimWaterDepth in blocks/creatures.json.</summary>
    public static double FloatsFrom => WarHorse.Mounts.Default.Reins.FloatsFrom;
    /// <summary>The same for the body this world is about.</summary>
    public double FloatsAt { get; set; } = FloatsFrom;
    /// <summary>Horses that float whatever the lake says.</summary>
    public HashSet<EntityId> Afloat { get; } = [];
    public bool Swims(EntityId horse) => Afloat.Contains(horse) || !_up && Sky is not FakeSky { Has: true } && Places.TryGetValue(horse, out var at) && at.Y <= 0 && Lake(at) >= FloatsAt;
    /// <summary>Where the ground is tar.</summary>
    internal Func<WorldPosition, bool> Tar { get; set; } = static _ => false;
    /// <summary>How deep a body was told to lie in it, step by step.</summary>
    internal List<double> Lain { get; } = [];
    /// <summary>As deep the game has each of them.</summary>
    internal Dictionary<EntityId, double> Deeps { get; } = [];
    public double SunkBy(EntityId horse) => Deeps.GetValueOrDefault(horse);
    public bool InTar(WorldPosition ground) => Fetched(ground) && Tar(ground);
    public Probe AwaitsTar(WorldPosition ground) => !Fetched(ground) ? Probe.Later : Tar(ground) ? Probe.Yes : Probe.No;
    /// <summary>As on a real server: the first question about a piece of the world only fetches it, and until then nobody says that this is tar. Null: all of it is there.</summary>
    internal HashSet<(int, int)>? Pieces { get; set; }
    private bool Fetched(WorldPosition at) => Pieces is not { } all || !all.Add(((int)Math.Floor(at.X / 8), (int)Math.Floor(at.Z / 8)));
    /// <summary>Whom the tar's own effects don't come to.</summary>
    internal List<EntityId> Clean { get; } = [];
    /// <summary>As deep a player was told to be, step by step.</summary>
    internal List<(EntityId Who, double Depth)> OnTop { get; } = [];
    /// <summary>The game asks what is under the animal for whoever sits on it, too.</summary>
    public bool OnTar(EntityId horse, TarBath bath) => !_up && Places.TryGetValue(Sits(horse) ? SeatBody : horse, out var at) && Tar(at);
    public void LiesIn(EntityId horse, double depth)
    {
        Deeps[horse] = depth;
        if (Sits(horse)) OnTop.Add((horse, depth));
        else Lain.Add(depth);
    }
    private bool Sits(EntityId who) => Characters.ContainsKey(who);
    /// <summary>For how many seconds more they are kept off somebody.</summary>
    internal List<(EntityId Who, double Seconds)> Spared { get; } = [];
    /// <summary>So many times more the server can't keep them off.</summary>
    internal int TarBusy;
    public IDisposable? KeepsTarOff(EntityId rider, TarBath bath, double after)
    {
        if (TarBusy > 0)
        {
            TarBusy--;
            return null;
        }
        Clean.Add(rider);
        return new Undone(() =>
        {
            Clean.Remove(rider);
            Spared.Add((rider, after));
        });
    }
    public IDisposable? SwimsInTar(EntityId animal, TarBath bath)
    {
        Clean.Add(animal);
        return new Undone(() => Clean.Remove(animal));
    }
    /// <summary>Who turns in tar as on land.</summary>
    internal List<EntityId> Turns { get; } = [];
    public IDisposable? TurnsInTar(EntityId animal, TarBath bath)
    {
        Turns.Add(animal);
        return new Undone(() => Turns.Remove(animal));
    }
    /// <summary>What the game leaves a body of its pace in tar, and for a moment after it.</summary>
    internal const double TarLeaves = 0.2, TarLasts = 0.8;
    private double _tarred;
    public double PaceLeft(EntityId horse) => _tarred > 0 && !Clean.Contains(horse) ? TarLeaves : 1;
    /// <summary>Active buffs on the ridden body for tests of snow, mud and enemy slows.</summary>
    internal List<EntityBuff> Buffs { get; } = [];
    /// <summary>Game Movement_Mod share returned to <see cref="SoftGroundOf"/> (null simulates an unreadable share); when unset, uses <see cref="GroundPhysicsShare"/> or <see cref="PaceLeft"/>.</summary>
    internal Func<EntityId, double?>? ReadShare { get; set; }
    /// <summary>Game Movement_Mod share applied to ground movement in <see cref="Obey"/> when unset falls back to <see cref="PaceLeft"/>.</summary>
    internal Func<EntityId, double>? GroundPhysicsShare { get; set; }
    public (SoftGround Ground, double? Share) SoftGroundOf(EntityId horse) =>
        (GroundGoing.FromBuffs(Buffs), ReadShare is { } read ? read(horse) : GroundPhysicsShare?.Invoke(horse) ?? PaceLeft(horse));
    private sealed class Undone(Action does) : IDisposable
    {
        public void Dispose() => does();
    }
    /// <summary>Off: the world can't say right now how deep the water is.</summary>
    public bool SaysDepth { get; set; } = true;
    public double? Depth(WorldPosition feet) => !SaysDepth ? null : Lake(feet) > 0 ? Math.Max(0, -feet.Y) : 0;
    /// <summary>How high a body can get at a place before something is over it.</summary>
    internal Func<WorldPosition, double> Ceiling { get; set; } = static _ => double.PositiveInfinity;
    /// <summary>The game lets nothing fall faster than this.</summary>
    private const float FastestFall = 20;
    /// <summary>What a storm adds to a body's own speed, by where it is and how it goes.</summary>
    internal Func<WorldPosition, Vector3, Vector3>? Gale { get; set; }
    public Vector3 Blown(EntityId horse, Vector3 goes) => Gale?.Invoke(Places[horse], goes) ?? default;
    /// <summary>What stands in a body's way on the ground: where it comes to that wants to go there.</summary>
    internal Func<WorldPosition, WorldPosition>? Keeps { get; set; }
    /// <summary>One step of the game's body on flat ground or in the lake: it goes as it was told in the step before, and its jump is the game's own, 9.6 m/s
    /// up, 25 m/s² down, and what it had along the ground cut to 5.</summary>
    public void Obey(EntityId horse, double seconds)
    {
        var at = Places[horse];
        var order = Driven.Count > 0 && HeldStill == _heldBefore ? Driven[^1] : default;
        _heldBefore = HeldStill;
        var up = _up || at.Y > Floor(at);
        var jumps = order.Jump && !up;
        if (jumps) _flight = new Vector3(0, 10, 0) + new Vector3(order.Move.X, 0, order.Move.Y) * (float)Math.Min(order.Speed, 5.18);
        if (jumps || up)
        {
            if (order.Flies) _flight = new Vector3(order.Move.X * (float)order.Speed, _flight.Y, order.Move.Y * (float)order.Speed);
            if (order.Rise is { } rise && !jumps) _flight.Y = (float)rise;
            _flight.Y = Math.Max(_flight.Y - (float)(25 * seconds), -FastestFall);
        }
        else _flight = new Vector3(order.Move.X, 0, order.Move.Y) * (float)(order.Speed * (GroundPhysicsShare is { } share ? share(horse) : PaceLeft(horse)));
        _tarred = Tar(at) && !up ? TarLasts : _tarred - seconds;
        var goes = _flight + (Gale?.Invoke(at, _flight) ?? default);
        var to = new WorldPosition(at.X + goes.X * seconds, at.Y + goes.Y * seconds, at.Z + goes.Z * seconds);
        to = Keeps?.Invoke(to) ?? to;
        if (to.Y > Ceiling(to))
        {
            to = to with { Y = Ceiling(to) };
            _flight.Y = Math.Min(_flight.Y, 0);
        }
        if (Lake(at) <= 0 && Lake(to) <= 0) (_up, Places[horse]) = (false, to with { Y = Math.Max(Floor(at), to.Y) });
        else
        {
            var bed = Floor(to) - Math.Min(Lake(to), FloatsAt);
            _up = (jumps || up) && to.Y > bed;
            Places[horse] = _up ? to : to with { Y = bed };
        }
        if (order.Look != default && !Bound.Contains(horse)) Yaws[horse] = Math.Atan2(order.Look.X, order.Look.Y) * 180 / Math.PI;
    }
    /// <summary>Bodies that a fight of their own has left unable to turn: they go where they are told and look on where they looked.</summary>
    public HashSet<EntityId> Bound { get; } = [];
    /// <summary>Off: nothing frees them, whatever it is that holds them.</summary>
    public bool CanLoosen { get; set; } = true;
    public bool Loosens(EntityId horse) => CanLoosen && Bound.Remove(horse);
    public string Says(EntityId horse) => Bound.Contains(horse) ? "may turn: no" : "may turn: yes";
    private int _heldBefore;
    public List<EntityId> Freed { get; } = [];
    /// <summary>What the body showed by its state's own id, a stroke or a part of a great leap, each once until it changed.</summary>
    public List<uint> States { get; } = [];
    public bool Show(EntityId horse, uint state)
    {
        if (CanShowLegs && (States.Count == 0 || States[^1] != state)) States.Add(state);
        if (CanShowLegs) Showing = state;
        return CanShowLegs;
    }
    /// <summary>What the mod was asked about each fall, once it asked for that.</summary>
    public Func<EntityId, double, bool>? Falls { get; private set; }
    public IDisposable? HushFalls(Func<EntityId, double, bool> harmless)
    {
        Falls = harmless;
        return new FakeSub(() => Falls = null);
    }
    public RiderStance Stance { get; set; }
    /// <summary>The last order of each body, for a test with more than one.</summary>
    internal Dictionary<EntityId, HandlingOrder> LastOrder { get; } = [];
    public bool Drive(in HorseBody horse, in HandlingOrder order)
    {
        Driven.Add(order);
        LastOrder[horse.Horse] = order;
        return CanDrive;
    }
    public void FreeReins(EntityId horse)
    {
        Freed.Add(horse);
        Slowed.Remove(horse);
        if (_bent && Brakes is > HorseTurns.ShortHop and <= 1) Brakes = 0;
        _bent = false;
    }
    /// <summary>Horses that go no faster than they swim, with nobody on them.</summary>
    public HashSet<EntityId> Slowed { get; } = [];
    public void SwimsAlone(in HorseBody horse) => Slowed.Add(horse.Horse);
    public RiderStance StanceOf(EntityId rider) => Stance;
    public bool HoldStill(EntityId horse)
    {
        if (CanHoldStill) HeldStill++;
        return CanHoldStill;
    }
    public HashSet<string> NoClip { get; } = [];
    public bool CanShow(string clip) => !NoClip.Contains(clip);
    public HashSet<EntityId> Walking { get; } = [];
    public bool Walks(EntityId player) => Walking.Contains(player);
    public List<FakeSub> WalkHolds { get; } = [];
    /// <summary>Something that goes wrong as somebody gets their feet back.</summary>
    internal Action? WalkTrips { get; set; }
    public IDisposable? HoldWalk(EntityId player)
    {
        WalkHolds.Add(new FakeSub(() => WalkTrips?.Invoke()));
        return WalkHolds[^1];
    }
    public IBlowHost Blows => this;

    /// <summary>Everything a ride can hold of a player or a horse, that is still held.</summary>
    public int Held => DodgeHolds.Count(h => !h.Disposed) + Gaits.Count(g => !g.Stopped) + WalkHolds.Count(h => !h.Disposed) + Views.Count(v => !v.Stopped) + Clips.Count(c => !c.Clip.Disposed);

    private static FakeSub Keep(List<FakeSub> list)
    {
        list.Add(new FakeSub());
        return list[^1];
    }

    // ----------------------------------------------------------------------------------------------------------- input
    internal static PlayerInputSample Keys(ulong step, PlayerInputButtons pressed = PlayerInputButtons.None, float forward = 0) => new(
        PlayerInputStatus.Fresh, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Sneak | PlayerInputFields.Jump, step, step,
        new Vector2(0, forward), Vector3.UnitZ, pressed, pressed, PlayerInputButtons.None);
}

/// <summary>What <see cref="HorseEvents"/> raised, in order.</summary>
internal sealed class Moments : IDisposable
{
    public List<string> Names { get; } = [];
    public List<(string Name, MountSide Side)> Sides { get; } = [];
    public double SecondsToStirrup { get; private set; }
    public List<(HorseBlow Blow, EntityId Target, float Speed)> Blows { get; } = [];
    public List<float> Crashes { get; } = [];
    public HorseMoment Last { get; private set; }

    internal Moments()
    {
        HorseEvents.Reset();
        HorseEvents.Called += m => Note("Called", m);
        HorseEvents.Arrived += m => Note("Arrived", m);
        HorseEvents.Leaving += m => Note("Leaving", m);
        HorseEvents.Climbing += (m, side, seconds) =>
        {
            Note("Climbing", m);
            Sides.Add(("Climbing", side));
            SecondsToStirrup = seconds;
        };
        HorseEvents.Stepped += m => Note("Stepped", m);
        HorseEvents.InStirrup += (m, side) =>
        {
            Note("InStirrup", m);
            Sides.Add(("InStirrup", side));
        };
        HorseEvents.LeavingSeat += (m, side) =>
        {
            Note("LeavingSeat", m);
            Sides.Add(("LeavingSeat", side));
        };
        HorseEvents.FeetDown += m => Note("FeetDown", m);
        HorseEvents.Mounted += m => Note("Mounted", m);
        HorseEvents.Dismounted += m => Note("Dismounted", m);
        HorseEvents.GaitChanged += (m, _, to) => Note(to.ToString(), m);
        HorseEvents.Jumped += m => Note("Jumped", m);
        HorseEvents.Landed += m => Note("Landed", m);
        HorseEvents.Crashed += (m, speed, _) =>
        {
            Note("Crashed", m);
            Crashes.Add(speed);
        };
        HorseEvents.Downed += m => Note("Downed", m);
        HorseEvents.Revived += m => Note("Revived", m);
        HorseEvents.BlowLanded += (m, blow, target, speed) =>
        {
            Note($"{blow} hits", m);
            Blows.Add((blow, target, speed));
        };
    }

    private void Note(string name, HorseMoment moment)
    {
        Names.Add(name);
        Last = moment;
    }

    public void Dispose() => HorseEvents.Reset();
}

/// <summary>An empty mod with War Horse's id on Kiln's offline server: the horse's code runs as this mod, on Kiln.Pets' real records.</summary>
public sealed class StandMod : Mod;

internal static class Stand
{
    internal static ModHandle Start(KilnHarness kiln)
    {
        var mod = kiln.Load<StandMod>(new ModManifest(HorseKinds.ModId));
        kiln.Step();
        _ = kiln.Pets;
        kiln.Step();
        return mod;
    }

    /// <summary>The five kinds. Offline there are no creature blocks, so each takes a made-up creature of the game for its body.</summary>
    internal static void Define(HorseRules rules)
    {
        foreach (var livery in Liveries.All)
        {
            var made = Pets.Define(HorseKinds.Definition(livery.Key, rules) with
            {
                Creature = $"game:{HorseKinds.CreatureOf(livery.Key)}", AlsoTakes = [.. HorseKinds.TakesOver(livery.Key).Select(wild => $"game:{wild}")],
            });
            Assert.True(made.Ok, made.Reason);
        }
    }
}

internal sealed class FakeGuardSteer(FakeWorld world, HorseBody body, bool refused) : IGuardSteer
{
    private int _polls;
    public bool Disposed { get; private set; }
    public bool Lost { get; set; }
    public List<HandlingOrder> Orders { get; } = [];
    public List<uint> Shown { get; } = [];

    public bool? Obeys
    {
        get
        {
            if (Disposed || refused || Lost) return null;
            return ++_polls >= 2;
        }
    }

    public bool Drive(in HandlingOrder order)
    {
        if (Disposed || Lost) return false;
        Orders.Add(order);
        return world.Drive(body, order);
    }

    public bool Show(uint state)
    {
        if (Disposed || Lost) return false;
        Shown.Add(state);
        return world.Show(body.Horse, state);
    }

    public void Dispose()
    {
        if (Disposed) return;
        Disposed = true;
        world.FreeReins(body.Horse);
    }
}

/// <summary>An enemy that hangs on an animal, and everywhere it was told to be.</summary>
internal sealed class FakeHung(EntityId foe, EntityId by, AttachmentOffset from) : ICarried
{
    internal EntityId Foe => foe;
    internal EntityId By => by;
    internal bool LetGo { get; private set; }
    internal List<(int Step, AttachmentOffset Place)> Places { get; } = [];
    public AttachmentOffset From => from;
    public void To(in AttachmentOffset place) => Places.Add((Places.Count, place));
    public void Dispose() => LetGo = true;
}
