// SPDX-License-Identifier: MIT
// A flight on one's own dragon from the command to her flying off, on a game that does what the real one does: a body that takes a moment, a seat that takes a moment, keys that come with a time.
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The game around the tamed dragons. <see cref="Run"/> lets time pass.</summary>
internal sealed partial class FakeOwn : IOwnDragonsHost
{
    internal static readonly WorldPosition Home = new(3000, 200, -900);
    internal static readonly EntityId Ann = new(7), Ben = new(8);

    /// <summary>One body in the air.</summary>
    internal sealed class Body
    {
        internal required string Looks;
        internal Vector3 At, Velocity;
        internal Quaternion Attitude = Quaternion.Identity;
        /// <summary>The last order, and the one before, which is carried out in this step: as Kiln does it.</summary>
        internal (Vector3 Velocity, Quaternion Attitude)? Told, Sent;
        internal ControlLeaseId? Lease;
        internal bool Tame, Gone, Awake = true;
        internal OwnBreath? Breath;
        internal bool Jet => Breath is not null;
        internal bool JetBurns => Breath is { Burns: true };
        /// <summary>What was said of a fire that is held back.</summary>
        internal readonly List<(DragonPhase Phase, double Held)> Gathered = [];
        internal float Jolts, Lowest = float.MaxValue;
        internal int Orders, Touched;
        internal AirMet? Met;
        internal readonly List<string> Clips = [];
        internal DragonStep Step;
        internal readonly HashSet<double> Heads = [], Tails = [];
        internal float Size = 1;
        internal Vector3 Turns => DragonNumbers.Turns * Size;
        internal Vector3 Feet => At - Vector3.Transform(Turns, Attitude);
    }

    internal EntityId RestingBody;
    public bool IsStayResting(EntityId body) => !body.IsNone && body == RestingBody;
    internal (EntityId Body, double? WaterYaw)? LowDrinkTarget;
    public (bool Wants, double? WaterYaw) LowDrinkOf(EntityId body) =>
        LowDrinkTarget is { } d && !body.IsNone && body == d.Body ? (true, d.WaterYaw) : default;

    internal readonly OwnDragons All;
    internal readonly Dictionary<EntityId, Body> Bodies = [];
    internal readonly List<string> Trace = [], Lines = [];
    internal readonly List<(EntityId Rider, DragonBurn Burn)> Burnt = [];
    internal readonly List<(EntityId Rider, OwnBlowHit Hit)> BlowHits = [];
    internal readonly List<(EntityId Rider, int Slot, double Seconds)> MoveWaits = [];
    internal readonly List<DragonCue> Cues = [];
    internal int RiderLevel = 45;
    internal Func<WorldPosition, bool>? InBase;
    internal readonly List<OwnDragonView> Views = [];
    internal readonly List<RidePose> Poses = [];
    internal readonly List<(double At, RidePose Pose, bool Again)> Posed = [];
    /// <summary>They have a bow up.</summary>
    internal bool Aiming;
    internal readonly List<(EntityId Entity, WorldPosition At, OwnFoeKind Kind)> Near = [];
    internal double Clock, Step = 1 / 30.0;
    /// <summary>Seconds a body takes, and a seat; null: there is never one.</summary>
    internal double? BodyTakes = 0.5, SeatTakes = 0.4;
    internal bool Fails, TooFar, Answers = true, Refused;
    internal StableReply? Why;
    internal HorseRules Rule = new() { MountsNeedCare = false };
    internal Func<double, double, double?> High = (_, _) => 200;
    internal bool Walled;
    /// <summary>When their view went over to her fire, and back; and what the fire struck in each step.</summary>
    internal readonly List<(double At, bool Aims)> AimViews = [];
    internal readonly List<(double At, bool Dives)> DiveViews = [];
    internal readonly List<(double At, DragonSign Sign)> Signs = [];
    internal readonly List<(double At, EntityId Rider, EntityId Foe, double Share, bool Heavy)> DiveStrikes = [];
    internal readonly List<(double At, WorldPosition Spot, Vector3 Way, bool Edge)> DiveDigs = [];
    internal int DivePrepares;
    /// <summary>Configurable crater hole check for dive tests; defaults to an open 2.9 m crater with bowl.</summary>
    internal Func<WorldPosition, Vector3, DiveHole>? DiveHoleCheck;
    internal Action<WorldPosition, Vector3>? OnPrepareDive;
    internal Action<DragonSign>? OnSign;
    /// <summary>When false, FakeOwn's collision ground stays flat even when a crater dig is recorded (tests rock holding her up).</summary>
    internal bool CraterLowersGround = true;
    internal readonly List<OwnStrike> Struck = [];
    internal int Beats, Flames, Asked;

    // The rider's keys.
    internal Vector2 Stick;
    internal PlayerInputButtons Held;
    internal double Pitch = Wings.LevelLook, Yaw;
    private PlayerInputButtons _was;
    private ulong _step;
    private bool _aims, _again;
    private double _letsGo = double.PositiveInfinity;

    private readonly Dictionary<RideSessionId, (EntityId Dragon, EntityId Rider, double At, RideStatus Status, RideReason Reason)> _seats = [];
    private readonly List<(double At, TaskCompletionSource<EntityId> Made, string Looks, WorldPosition Feet, double Yaw)> _making = [];
    private long _ids = 100;

    internal FakeOwn() => All = new(this);

    internal OwnRide Ride => All.RideOf(Ann)!;
    internal Body Dragon => Bodies.Values.Last(b => !b.Gone);
    internal bool There => Bodies.Values.Any(b => !b.Gone);

    internal FakeOwn Run(double seconds, Func<bool>? until = null)
    {
        for (var end = Clock + seconds; Clock < end - 1e-9 && until?.Invoke() != true; Clock += Step)
        {
            _step++;
            foreach (var one in _making.Where(m => Clock >= m.At).ToArray())
            {
                _making.Remove(one);
                if (Fails) one.Made.SetException(new InvalidOperationException("no body"));
                else
                {
                    EntityId id = new((uint)++_ids);
                    var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(one.Yaw * Math.PI / 180));
                    Bodies[id] = new() { Looks = one.Looks, Attitude = turned, At = Off(one.Feet) + Vector3.Transform(DragonNumbers.Turns, turned) };
                    one.Made.SetResult(id);
                }
            }
            if (_again && All.RideOf(Ann)?.Charge is { Charges: true, Held: >= DragonCharge.Full }) Burns();
            if (Clock >= _letsGo - 1e-9) LetsGo();
            All.Tick(Step);
            if (Camera is not null) Camera.Clock += Step;
            Eyes?.Tick(Step);
            _was = Held;
            foreach (var body in Bodies.Values.Where(b => !b.Gone))
            {
                if (body.Sent is { } sent) (body.Velocity, body.Attitude) = sent;
                body.Sent = body.Told;
                if (!Walled) body.At += (body.Velocity + (Gale?.Invoke(Clock) ?? default)) * (float)Step;
                Touches(body);
                body.Lowest = MathF.Min(body.Lowest, body.At.Y - body.Turns.Y);
            }
        }
        return this;
    }

    /// <summary>A wind that carries every body in it, and that nobody is told of: as the storm's does it (StormWinds).</summary>
    internal Func<double, Vector3>? Gale;

    /// <summary>As the engine does it: a body stops at the ground, or at a wall across her way at this Z, and hears of it one step later.</summary>
    internal double? WallAt, LiesAt;
    private void Touches(Body body)
    {
        var feet = body.Feet;
        double? Land(double x, double z)
        {
            if (High(Home.X + x, Home.Z + z) is not { } h) return null;
            var local = h - Home.Y;
            if (CraterLowersGround && DiveDigs.Exists(d => !d.Edge && Math.Pow(Home.X + x - d.Spot.X, 2) + Math.Pow(Home.Z + z - d.Spot.Z, 2) <= (HuntGround.DiveWide / 2) * (HuntGround.DiveWide / 2)))
                local -= HuntWay.Lies;
            return local;
        }
        if (Land(feet.X, feet.Z) is { } land && feet.Y < land)
        {
            var normal = Vector3.Normalize(new((float)((Land(feet.X - 1, feet.Z) - Land(feet.X + 1, feet.Z)) / 2 ?? 0), 1, (float)((Land(feet.X, feet.Z - 1) - Land(feet.X, feet.Z + 1)) / 2 ?? 0)));
            body.At.Y += (float)land - feet.Y;
            Met(body, normal);
        }
        // Something she lies on that no look down finds.
        if (LiesAt is { } lies && feet.Y < lies)
        {
            body.At.Y += (float)lies - feet.Y;
            Met(body, Vector3.UnitY);
        }
        if (WallAt is { } wall && body.At.Z + 6 > wall)
        {
            body.At.Z = (float)wall - 6;
            Met(body, -Vector3.UnitZ);
        }

        void Met(Body it, Vector3 normal) => (it.Touched, it.Met) = (it.Touched + 1, new AirMet(normal, Math.Max(0, -Vector3.Dot(it.Velocity, normal)), Step: _step));
    }

    /// <summary>On her back, flying.</summary>
    internal static FakeOwn Flying(string looks = "")
    {
        var game = new FakeOwn();
        Assert.True(game.All.Begin(Ann, looks).Ok);
        game.Run(5, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        return game;
    }

    /// <summary>The key that aims and holds back goes down, or up: that alone never fires. And one press of the other, which they may keep down.</summary>
    internal FakeOwn Aims(bool aims)
    {
        if (_aims != aims) All.Hear(Ann, new((_aims = aims) ? OwnWord.Aims : OwnWord.Rests));
        return this;
    }

    internal FakeOwn Shoots(bool keeps = false)
    {
        All.Hear(Ann, new(OwnWord.Fires));
        if (!keeps) All.Hear(Ann, new(OwnWord.Stops));
        return this;
    }

    /// <summary>Seconds for which whoever plays here keeps both down.</summary>
    internal const double Burst = 3.2;

    /// <summary>They press the other key as well, hold both for so long and let go.</summary>
    internal FakeOwn Burns(double seconds = Burst)
    {
        _letsGo = Clock + seconds;
        return Shoots(keeps: true);
    }

    private void LetsGo()
    {
        _letsGo = double.PositiveInfinity;
        All.Hear(Ann, new(OwnWord.Stops));
        if (!_again) Aims(false);
    }

    /// <summary>They hold it back until all of it is there and burn with the other key: when this is back it burns. And they hold on to the first, and burn again each time all of it is there. False: they let go of both.</summary>
    internal FakeOwn Fires(bool fires)
    {
        _again = fires;
        if (!fires)
        {
            LetsGo();
            return this;
        }
        Aims(true);
        return Run(4, () => Dragon.JetBurns);
    }

    internal FakeOwn Hold(float forward = 0, float side = 0, PlayerInputButtons keys = 0)
    {
        (Stick, Held) = (new(side, forward), keys);
        return this;
    }

    internal static Vector3 Off(WorldPosition at) => new((float)(at.X - Home.X), (float)(at.Y - Home.Y), (float)(at.Z - Home.Z));
    internal static WorldPosition World(Vector3 at) => new(Home.X + at.X, Home.Y + at.Y, Home.Z + at.Z);

    /// <summary>One comes over from the wild ones as she is tamed, with Ann on her back.</summary>
    internal bool Receives(in DragonHandover her, Vector3 at)
    {
        Bodies[her.Body] = new() { Looks = "wild", At = at, Velocity = her.Order.Velocity, Attitude = her.Order.Attitude, Orders = 1 };
        _seats[her.Seat.Id] = (her.Body, Ann, Clock, RideStatus.Active, RideReason.None);
        Trace.Add("received");
        return true;
    }

    // ---- who may, and what they have
    /// <summary>Where Ann stands and looks as long as nothing carries her.</summary>
    internal Vector3 AnnAt;
    internal double AnnLooks;
    internal readonly Dictionary<EntityId, DragonStall> Stalls = [];
    internal bool Roof;
    internal int HorsesHome;
    internal Action<EntityId>? Prompt;
    internal (Vector3 At, double Yaw)? Down;
    internal readonly List<HuntSolid> Things = [];
    internal Func<Vector3, bool> Water = _ => false;
    /// <summary>Whether something stands between two places.</summary>
    internal Func<Vector3, Vector3, bool>? Hidden;
    public StableReply? Refuses(EntityId player) => Why;
    internal bool Dodging;
    internal double Lake = double.NegativeInfinity;
    internal readonly List<(double At, AirPush Push, double After, double Share)> Pushed = [];
    public bool Dodges(EntityId rider) => Dodging;
    public void Pushes(EntityId rider, AirPush push, double after, double share) => Pushed.Add((Clock, push, after, share));
    internal readonly List<(double At, AirHung How)> Hung = [];
    public void Hangs(EntityId rider, in AirHung at) => Hung.Add((Clock, at));
    internal readonly List<(double At, double Side, double Up)> Knocked = [];
    public void Knocks(EntityId rider, double side, double up) => Knocked.Add((Clock, side, up));
    /// <summary>A lake as high as this over Home, over whatever ground there is. One look of Kiln's gets no farther up than it is told to, and says so.</summary>
    public double WaterOver(WorldPosition place) => Waters.Over(place, at => WatersTests.Look(at, Home.Y + Lake));
    public (WorldPosition At, double Yaw)? PlaceOf(EntityId player) => TooFar ? null : (World(AnnAt), AnnLooks);
    public DragonStall? StallOf(EntityId player) => Stalls.TryGetValue(player, out var stall) ? stall : Stalls[player] = new();
    internal Action<EntityId>? OnSendsHorseHome;
    public void SendsHorseHome(EntityId player)
    {
        HorsesHome++;
        OnSendsHorseHome?.Invoke(player);
    }
    /// <summary>Each time a body was drawn anew: which, and with what; and whether the game can do it just now.</summary>
    internal readonly List<(EntityId Body, string Looks, string? Armor)> Drawn = [];
    internal bool Draws = true;
    public bool Dresses(EntityId dragon, string looks, string? armor)
    {
        // Only ever one that is somebody's: a wild one is never drawn in armour.
        Assert.True(Bodies[dragon].Tame);
        if (!Draws) return false;
        Drawn.Add((dragon, looks, armor));
        return true;
    }
    /// <summary>The game's clock says night; and each time the power of her armour was shown to a rider.</summary>
    internal bool Night;
    internal readonly List<(double At, EntityId Rider, double Seconds)> Shone = [];
    public bool IsNight => Night;
    public void Shines(EntityId rider, double seconds) => Shone.Add((Clock, rider, seconds));
    /// <summary>Whether her looks can be shown, what was said of the stars on her, and who has had their first night.</summary>
    internal bool Drawable = true;
    internal readonly List<(double At, DragonNightWord Word)> Told = [];
    internal readonly List<EntityId> Nights = [];
    public bool ShowsStars => Drawable;
    public void Stars(WorldPosition near, DragonNightWord word) => Told.Add((Clock, word));
    public bool FirstNightRide(EntityId rider)
    {
        if (Nights.Contains(rider)) return false;
        Nights.Add(rider);
        return true;
    }
    /// <summary>What was asked of the bags: her armour on or off, and what came back to a player.</summary>
    internal readonly List<(EntityId Player, string? Armor)> Dressed = [];
    internal readonly List<(EntityId Player, string Armor)> Returned = [];
    public Task<StableReply> Dress(EntityId player, TamedDragon hers, string? armor)
    {
        hers.Armor = armor;
        Dressed.Add((player, armor));
        return Task.FromResult(StableReply.Done("armor/on"));
    }
    /// <summary>Off: nobody can take her armour back just now.</summary>
    internal bool TakesBack = true;
    /// <summary>What they read then.</summary>
    internal string NotBack = DragonArmor.Busy;
    public StableReply? Returns(EntityId player, string armor)
    {
        if (!TakesBack) return StableReply.No(NotBack);
        Returned.Add((player, armor));
        return null;
    }
    public bool UnderRoof(EntityId player) => Roof;
    public DateTime Now => new(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc);
    public ulong Seed() => 7;
    public void Offers(EntityId dragon, EntityId owner, Action<EntityId>? taken) => Prompt = taken;
    /// <summary>The one beside her neck, and on whom.</summary>
    internal Action<EntityId>? AtNeck;
    internal readonly List<(EntityId Dragon, bool On)> AtNecks = [];
    public void OffersAtNeck(EntityId dragon, EntityId owner, Action<EntityId>? taken)
    {
        AtNeck = taken;
        AtNecks.Add((dragon, taken is not null));
    }
    /// <summary>The way down that was asked for, as it is on her; and whether anybody can lead them there.</summary>
    internal ClimbsOffWay? WayOff;
    internal bool LeadsOff = true;
    private RideSessionId? _climbsOff;
    private DragonAskers? _askers;
    /// <summary>The land as the real one asks for it on the way down.</summary>
    private sealed class Land(FakeOwn game) : IAskerHost
    {
        public EntityTransform? TransformOf(EntityId entity) => game.Her(entity);
        // A look that begins in the rock finds none.
        public double? Ground(WorldPosition from, double down) => game.Ground(from) is { } high && high >= from.Y - down ? high : null;
        public bool Wet(WorldPosition ground) => game.Wet(ground);
        public Probe Clear(WorldPosition from, WorldPosition to) => game.Hidden?.Invoke(Off(from), Off(to)) == true ? Probe.No : Probe.Yes;
        public IDisposable? HoldWalk(EntityId player) => null;
    }
    private EntityTransform Her(EntityId dragon) => new(World(Bodies[dragon].Feet), Bodies[dragon].Attitude, Vector3.One);
    private AttachmentOffset SeatOn(EntityId dragon) => new(DragonMeasures.Rider * Bodies[dragon].Size, DragonMeasures.RiderTurn);
    public bool ClimbsOff(EntityId dragon, EntityId rider, RideSessionId ride, Func<WorldPosition, bool> stands)
    {
        WayOff = LeadsOff ? (_askers ??= new(new Land(this))).Down(Her(dragon), SeatOn(dragon), Bodies[dragon].Size, stands) : null;
        _climbsOff = WayOff is null ? null : ride;
        Trace.Add(WayOff is null ? "no way off" : "climbs off");
        return WayOff is not null;
    }

    public bool Wet(WorldPosition place) => Water(Off(place)) || WaterOver(place) > 2;
    /// <summary>Shroud that kills.</summary>
    internal Func<Vector3, bool> Shroud = _ => false;
    /// <summary>Whether anybody can tell: it isn't loaded far off, and a mod may ask only so much in a step.</summary>
    internal Func<Vector3, bool> ShroudKnown = _ => true;
    public bool? Deadly(WorldPosition place) => ShroudKnown(Off(place)) ? Shroud(Off(place)) : null;
    /// <summary>Steps until such a look has gone over all that is loaded: on a server 29 on average, and up to 121.</summary>
    internal int LookTakes = 8;
    internal int LooksAround;
    public IHuntLook Around(WorldPosition min, WorldPosition max)
    {
        LooksAround++;
        return new Bites([.. Things.Where(t => t.Max.X >= min.X && t.Min.X <= max.X && t.Max.Y >= min.Y && t.Min.Y <= max.Y && t.Max.Z >= min.Z && t.Min.Z <= max.Z)], LookTakes);
    }
    private sealed class Bites(IReadOnlyList<HuntSolid> things, int takes) : IHuntLook
    {
        private int _bites;
        public IReadOnlyList<HuntSolid>? Next() => ++_bites < takes ? null : things;
    }

    // ---- her body
    public Task<EntityId> Make(string looks, WorldPosition feet, double yawDegrees)
    {
        TaskCompletionSource<EntityId> made = new();
        _making.Add((BodyTakes is { } takes ? Clock + takes : double.PositiveInfinity, made, looks, feet, yawDegrees));
        return made.Task;
    }

    /// <summary>A body that was asked for comes after all.</summary>
    internal void ComesNow() => _making[0] = _making[0] with { At = Clock };

    public void Tames(EntityId dragon) => Bodies[dragon].Tame = true;
    public void KeepsSize(int percent) => Rule.DragonSize = percent;
    /// <summary>Her feet stay where they are.</summary>
    public void Sizes(EntityId dragon, float size, RideSessionId? seat)
    {
        var body = Bodies[dragon];
        var feet = body.Feet;
        body.Size = size;
        body.At = feet + Vector3.Transform(body.Turns, body.Attitude);
        Trace.Add(seat is null ? $"sized {size:0.0#}" : $"sized {size:0.0#} with the seat");
        Eyes?.Sizes(dragon, size);
    }

    public DragonBody? Look(EntityId dragon)
    {
        var body = Bodies[dragon];
        if (body.Gone) return null;
        var feet = World(body.Feet);
        return new(feet, body.Attitude, !NoBodyHeight && High(feet.X, feet.Z) is { } ground ? (float)(feet.Y - ground) : null, 1, body.Awake) { Met = body.Met };
    }

    public bool Fly(EntityId dragon, in DragonOrder order)
    {
        var body = Bodies[dragon];
        Assert.False(body.Gone);
        if (body.Orders++ > 0) body.Jolts = MathF.Max(body.Jolts, (order.Velocity - (body.Told?.Velocity ?? body.Velocity)).Length() / (float)Step);
        body.Told = (order.Velocity, order.Attitude);
        return true;
    }

    public void Show(EntityId dragon, in DragonStep step)
    {
        // On her feet with a rider the row of pictures goes on from the bends of a walk to the turns on the spot.
        var most = Bodies[dragon].Clips.Append(step.Clip.Name).Any(c => c.StartsWith("turn_", StringComparison.Ordinal)) ? OwnGround.OnTheSpot : 1;
        Assert.InRange(step.Turn, -most, most);
        // The clips for a rider's hand count twice as far down, and out of one of them the number goes over into the others' in its own time.
        // While she burns it says how high the fire goes, and there is a little more of that.
        Assert.InRange(step.Climb, Bodies[dragon].Clips.Append(step.Clip.Name).Any(c => c.StartsWith("ride_", StringComparison.Ordinal) || c.StartsWith("burn_", StringComparison.Ordinal)) ? -2 : -1, Bodies[dragon].Clips.Any(c => c.StartsWith("burn_", StringComparison.Ordinal)) ? 1.12 : 1);
        if (step.Began) Bodies[dragon].Clips.Add(step.Clip.Name);
        Bodies[dragon].Step = step;
        Bodies[dragon].Heads.Add(step.Jerks);
        Bodies[dragon].Tails.Add(step.Looks);
    }

    public void Steers(EntityId dragon, ControlLeaseId? rider) => Bodies[dragon].Lease = rider;
    public void Remove(EntityId dragon)
    {
        Bodies[dragon].Gone = true;
        Trace.Add("removed");
    }

    // ---- her rider
    /// <summary>The views as the real host has them, on a camera of the tests; null: nobody asks for one.</summary>
    internal OwnViews? Eyes;
    internal DragonRideCameraTests.Host? Camera;
    internal FakeOwn Seen()
    {
        Eyes = new(Camera = new() { Poseless = true });
        return this;
    }

    public void Begins(EntityId rider, EntityId dragon)
    {
        Trace.Add("begins");
        Eyes?.Begins(rider, dragon, Bodies[dragon].Size);
    }

    /// <summary>So many flights they had, and in which of them they still learn.</summary>
    internal int Flights, LearnsFor = 3;
    public bool Learns(EntityId rider) => ++Flights <= LearnsFor;

    public void Ended(EntityId rider)
    {
        Trace.Add("ended");
        Eyes?.Ended(rider);
    }
    /// <summary>How they get onto her from the ground; null: not from where they stand.</summary>
    internal DragonClimb? Climb = DragonClimb.Beside;
    /// <summary>So many steps they still walk after the prompt, or nobody knows the land yet.</summary>
    internal int Walks;
    public Probe Climbs(EntityId dragon, EntityId rider, out DragonClimb climb)
    {
        climb = Climb ?? default;
        return Walks-- > 0 ? Probe.Later : Climb is null ? Probe.No : Probe.Yes;
    }
    public bool Reaches(EntityId dragon, EntityId rider) => Climb is not null;

    public RideSnapshot? Board(EntityId dragon, EntityId rider, Vector3 velocity)
    {
        Asked++;
        if (SeatTakes is not { } takes) return null;
        if (!Refused)
            foreach (var (existing, seat) in _seats)
                if (seat.Dragon == dragon && seat.Rider == rider && seat.Status is RideStatus.Boarding or RideStatus.Active)
                {
                    Trace.Add("board");
                    return Inspect(existing);
                }
        RideSessionId id = new(1, dragon, 1, (ulong)++_ids);
        _seats[id] = (dragon, rider, Clock + takes, Refused ? RideStatus.Refused : RideStatus.Boarding, Refused ? RideReason.SeatBusy : RideReason.None);
        Trace.Add("board");
        return Inspect(id);
    }

    internal bool HasActiveSeat => _seats.Values.Any(s => s.Status is RideStatus.Boarding or RideStatus.Active);

    internal EntityId? SittingInstead;
    internal bool CheckRadius;

    public RideSnapshot Inspect(RideSessionId ride)
    {
        var seat = _seats[ride];
        if (seat.Status == RideStatus.Boarding && Clock >= seat.At) _seats[ride] = seat = seat with { Status = RideStatus.Active };
        return new RideSnapshot(ride, SittingInstead ?? seat.Rider, SaddlePolicy.ModId, seat.Status, seat.Reason) { Lease = seat.Status == RideStatus.Active ? new(55) : default };
    }

    /// <summary>The game takes them off her: they died, they left.</summary>
    internal void Throws(RideReason why)
    {
        foreach (var id in _seats.Keys.ToArray()) _seats[id] = _seats[id] with { Status = RideStatus.Ended, Reason = why };
    }

    /// <summary>So many times the game doesn't move whoever is to be put on their feet.</summary>
    internal int Stays;
    public void LetGo(RideSessionId ride)
    {
        if (_climbsOff == ride)
        {
            _climbsOff = null;
            var dragon = _seats[ride].Dragon;
            var (at, looks) = _askers!.Foot(Her(dragon), SeatOn(dragon), Bodies[dragon].Size, WayOff!);
            Trace.Add("put down");
            if (Stays-- > 0) return;
            Down = (AnnAt = Off(SaddleRoom.InWorld(Her(dragon), at)), ClimbWay.Yaw(Bodies[dragon].Attitude) + looks);
        }
        else
        {
            Trace.Add("let go");
            if (Stays-- > 0) return;
        }
        _seats[ride] = _seats[ride] with { Status = RideStatus.Ended, Reason = RideReason.Voluntary };
    }

    public void Put(EntityId player, WorldPosition at)
    {
        Assert.Equal(Home, at);
        Trace.Add("back");
    }

    /// <summary>Whether anything comes from Ann's game.</summary>
    internal PlayerInputStatus Line = PlayerInputStatus.Fresh;
    public PlayerInputSample Keys(EntityId rider)
    {
        var (pitch, yaw) = (Pitch * Math.PI / 180, Yaw * Math.PI / 180);
        return new(Line, PlayerInputSource.Replicated, PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, Stick,
            new((float)(Math.Sin(yaw) * Math.Cos(pitch)), (float)Math.Sin(pitch), (float)(Math.Cos(yaw) * Math.Cos(pitch))), Held, Held & ~_was, 0);
    }

    public void Pose(EntityId rider, RidePose pose, bool again)
    {
        Poses.Add(pose);
        Posed.Add((Clock, pose, again));
    }
    public bool Armed(EntityId rider) => Aiming;
    public void Tell(EntityId rider, OwnDragonView view)
    {
        if (rider == Ann) Views.Add(view);
        if (view.Phase == OwnDragonShows.Asks && Answers) All.Hear(rider, new(OwnWord.Ready));
    }

    public void Answer(EntityId rider, StableReply line) => Lines.Add(line.Key);

    // ---- the world
    public HorseRules Rules => Rule;
    /// <summary>As the game answers: under a place in the rock there is no ground.</summary>
    public double? Ground(WorldPosition place) => LandReady?.Invoke(Off(place)) != false && High(place.X, place.Z) is { } high && high <= place.Y ? high : null;
    public bool? Clear(WorldPosition from, WorldPosition to) => AirReady?.Invoke(Off(to)) == false ? null : Hidden?.Invoke(Off(from), Off(to)) != true;
    public bool AtBase(WorldPosition place) => InBase?.Invoke(place) == true;
    public IReadOnlyList<(EntityId Entity, WorldPosition At, OwnFoeKind Kind)> Foes(EntityId dragon, WorldPosition middle, double within) =>
        CheckRadius ? [.. Near.Where(foe => foe.At.DistanceTo(middle) <= within)] : Near;
    public void Burn(EntityId rider, in DragonBurn burn) => Burnt.Add((rider, burn));
    public void Strike(EntityId rider, in OwnBlowHit hit) => BlowHits.Add((rider, hit));
    public int LevelOf(EntityId rider) => RiderLevel;
    public void TellWait(EntityId rider, int slot, double seconds) => MoveWaits.Add((rider, slot, seconds));
    public void Lights(EntityId dragon, WorldPosition place, float yaw) => Flames++;
    public void Breathes(EntityId dragon, OwnBreath? breath) => Bodies[dragon].Breath = breath;
    public void Holds(EntityId dragon, DragonPhase phase, double held) => Bodies[dragon].Gathered.Add((phase, held));
    public void Aims(EntityId rider, bool aims) => AimViews.Add((Clock, aims));
    public void Dives(EntityId rider, bool dives)
    {
        DiveViews.Add((Clock, dives));
        if (Eyes is { } eyes && eyes.TryGetValue(rider, out var one)) one.Camera.Dives(dives);
    }
    public void Does(in DragonSign sign)
    {
        Signs.Add((Clock, sign));
        OnSign?.Invoke(sign);
    }
    public void DiveStrike(EntityId dragon, EntityId rider, EntityId foe, double share, bool heavy) => DiveStrikes.Add((Clock, rider, foe, share, heavy));
    public void PrepareDive(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way)
    {
        DivePrepares++;
        OnPrepareDive?.Invoke(spot, way);
    }
    public DiveHole CheckDiveHole(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way) => DiveHoleCheck?.Invoke(spot, way) ?? new(HuntGround.DiveDeep, true);
    public void DigDive(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way, bool edge) => DiveDigs.Add((Clock, spot, way, edge));
    public double? DiveGround(EntityId dragon, WorldPosition at) => CraterLowersGround && DiveDigs.Exists(d => !d.Edge && d.Spot.DistanceTo(at) < HuntGround.DiveWide) && High(at.X, at.Z) is { } h ? h - HuntWay.Lies : Ground(at);
    /// <summary>How slow their connection is, where the game knows it.</summary>
    internal double? Slow;
    public double? Late(EntityId rider) => Slow;
    public void Strikes(EntityId dragon, EntityId rider, in OwnStrike strike) { Struck.Add(strike); Digs(dragon, rider, strike); }
    /// <summary>What the fire makes of it (OwnTrenchTests).</summary>
    partial void Digs(EntityId dragon, EntityId rider, in OwnStrike strike);
    public (bool Known, WorldPosition? At) Meets(WorldPosition from, WorldPosition to) => Meets(Off(from), Off(to)) is { } at ? (true, World(at)) : (true, null);
    /// <summary>Rock from this height on; only what is asked by a line knows of it.</summary>
    internal double RoofAt = double.MaxValue;
    /// <summary>And whatever else is rock there.</summary>
    internal Func<Vector3, bool>? Rock;
    /// <summary>Land and the wall, looked for every hand's breadth.</summary>
    internal Vector3? Meets(Vector3 from, Vector3 to)
    {
        var parts = (int)Math.Ceiling((to - from).Length() / 0.1);
        for (var i = 0; i <= parts; i++)
        {
            var at = Vector3.Lerp(from, to, i / (float)Math.Max(1, parts));
            if (High(Home.X + at.X, Home.Z + at.Z) is { } land && at.Y <= land - Home.Y || WallAt is { } wall && at.Z >= wall || at.Y >= RoofAt || Rock?.Invoke(at) == true) return at;
        }
        return null;
    }
    public void Sounds(EntityId dragon, DragonCue cue)
    {
        Beats++;
        Cues.Add(cue);
    }
    public void Say(string line) => Trace.Add(line);
}

public sealed class OwnRideTests
{
    private static readonly EntityId Ann = FakeOwn.Ann, Ben = FakeOwn.Ben;

    [Fact]
    public void FromTheCommandToHerFlyingOff()
    {
        var game = new FakeOwn();
        var reply = game.All.Begin(Ann, " B ");
        Assert.Equal((true, "own-dragon/comes"), (reply.Ok, reply.Key));
        Assert.True(game.All.Carries(Ann) && !game.All.Carries(Ben));
        game.Run(5, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
        // She comes high over whoever asked, flies a moment by herself, and only then they are put on her.
        Assert.True(game.Clock < 2.5, $"{game.Clock}");
        Assert.Equal(("b", true), (game.Dragon.Looks, game.Dragon.Tame));
        Assert.InRange(game.Dragon.At.Y, 60, 80);
        Assert.InRange(game.Dragon.Velocity.Length(), 24, 30);
        Assert.Equal(["begins", "board"], game.Trace);
        Assert.NotNull(game.Dragon.Lease);

        game.Hold(1).Run(10);
        Assert.InRange(game.Dragon.Velocity.Length(), 31, 36);
        Assert.InRange(game.Dragon.At.Z, 250, 400);
        // Until she has her speed; then she rests between them.
        Assert.InRange(game.Beats, 2, 4);
        Assert.Equal(OwnDragonShows.Flies, game.Views[^1].Phase);
        Assert.InRange(game.Ride.Wind.Share, 0.93, 0.98);

        // Sneak with Jump lets go: from there their glider carries them, and she flies off upwards.
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold(0, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.1);
        Assert.Equal((OwnPhase.Goes, OwnEnd.LetGo, false), (game.Ride.Phase, game.Ride.End, game.All.Carries(Ann)));
        Assert.Equal(["begins", "board", "let go", "ended"], game.Trace.Take(4));
        Assert.Null(game.Dragon.Lease);
        Assert.Equal(OwnDragonView.Nothing, game.Views[^1]);
        var (high, dragon) = (game.Dragon.At.Y, game.Dragon);
        game.Hold().Run(OwnNumbers.LeavesFor - 0.5);
        Assert.True(!dragon.Gone && dragon.At.Y > high + 40, $"{dragon.At.Y - high}");
        game.Run(1);
        Assert.True(dragon.Gone);
        Assert.Equal(0, game.All.Out);
        Assert.Empty(game.Lines);
        Assert.True(dragon.Jolts < 75, $"{dragon.Jolts}");
        // And she comes again.
        Assert.True(game.All.Begin(Ann, "").Ok);
    }

    [Fact]
    public void WhoCantHaveOneHearsWhy()
    {
        var game = new FakeOwn();
        Assert.Equal("own-dragon/which", game.All.Begin(Ann, "c").Key);
        game.Why = StableReply.No("horse/get-down-first");
        Assert.Equal("horse/get-down-first", game.All.Begin(Ann, "").Key);
        (game.Why, game.TooFar) = (null, true);
        Assert.Equal("horse/not-ready", game.All.Begin(Ann, "").Key);
        game.TooFar = false;
        Assert.Equal(0, game.All.Out);
        Assert.Null(game.All.Stop(Ann));

        // One for each, and so many on a server.
        Assert.True(game.All.Begin(Ann, "").Ok);
        Assert.Equal("own-dragon/out", game.All.Begin(Ann, "").Key);
        for (var i = 1; i < OwnRules.MostOut; i++) Assert.True(game.All.Begin(new(30 + (uint)i), "").Ok);
        Assert.Equal("own-dragon/sky-full", game.All.Begin(Ben, "").Key);
        game.Run(3);
        Assert.Equal(OwnRules.MostOut, game.Bodies.Count);
        game.All.Reset();
        Assert.True(!game.There && game.All.Out == 0);
    }

    [Fact]
    public void AGameWithoutTheModAndADragonThatDoesntCome()
    {
        // Their game doesn't answer: nobody is taken up who couldn't steer her fire.
        var game = new FakeOwn { Answers = false };
        Assert.True(game.All.Begin(Ann, "").Ok);
        game.Run(OwnDragons.AnswersIn + 0.5);
        Assert.Equal((0, "dragon-ride/needs-mod", 0), (game.All.Out, Assert.Single(game.Lines), game.Bodies.Count));

        // No body, or it fails: nobody was moved.
        foreach (var fails in new[] { true, false })
        {
            game = new FakeOwn { Fails = fails, BodyTakes = fails ? 0.5 : null };
            game.All.Begin(Ann, "");
            game.Run(OwnNumbers.ComesMost + 1);
            Assert.Equal((false, "dragon-ride/none-came"), (game.All.Carries(Ann), Assert.Single(game.Lines)));
            Assert.DoesNotContain("back", game.Trace);
            Assert.DoesNotContain("begins", game.Trace);
            if (fails) continue;
            // It comes after all: it goes at once.
            game.ComesNow();
            game.Run(1);
            Assert.Equal((0, false), (game.All.Out, game.There));
        }

        // A body that nobody can steer.
        game = new FakeOwn();
        game.All.Begin(Ann, "");
        game.Run(5, () => game.Bodies.Count > 0);
        game.Dragon.Awake = false;
        game.Run(OwnNumbers.ComesMost + 1);
        Assert.Equal((0, false, "dragon-ride/none-came"), (game.All.Out, game.There, Assert.Single(game.Lines)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithoutASeatTheyAreBackWhereTheyStood(bool refused)
    {
        var game = new FakeOwn { Refused = refused, SeatTakes = refused ? 0.4 : null };
        game.All.Begin(Ann, "");
        game.Run(OwnNumbers.BoardsMost + 3, () => !game.All.Carries(Ann));
        Assert.Equal(OwnEnd.NeverSat, game.Ride.End);
        Assert.Equal("dragon-ride/no-seat", Assert.Single(game.Lines));
        Assert.Equal(["back", "ended"], game.Trace.Where(t => t is "back" or "ended"));
        game.Run(OwnNumbers.LeavesFor + 1);
        Assert.Equal((0, false), (game.All.Out, game.There));
    }

    [Fact]
    public void HeldFireBurnsWhoeverIsInItInTheRidersName()
    {
        var game = FakeOwn.Flying();
        game.Hold(1).Fires(true).Run(2);
        Assert.True(game.Dragon.Jet && game.Dragon.JetBurns);
        Assert.True(game.Views[^1].Burns);
        // She is some 75 m up and they look ahead: her fire meets nothing. Down, and over a camp.
        Assert.Equal(0, game.Flames);
        Assert.Empty(game.Struck);
        game.Fires(false);
        game.Pitch = -30;
        game.Run(30, () => game.Dragon.At.Y < 30);
        game.Pitch = -40;
        game.Fires(true).Run(2);
        var ahead = game.Dragon.At.Z + 60;
        game.Near.Add((new(50), FakeOwn.World(new(0, 0, ahead)), OwnFoeKind.Ordinary));
        game.Run(4);
        Assert.True(game.Flames > 3);
        Assert.NotEmpty(game.Burnt);
        Assert.All(game.Burnt, b => Assert.Equal((Ann, new EntityId(50)), (b.Rider, b.Burn.Entity)));
        Assert.InRange(game.Burnt.Sum(b => b.Burn.Share), 0.2, 2.6);
        // They let go: it ends, and her breath comes back.
        game.Pitch = Wings.LevelLook;
        game.Fires(false).Hold().Run(1);
        Assert.False(game.Dragon.Jet);
        var share = game.Ride.Wind.Share;
        Assert.InRange(share, 0, 0.85);
        game.Run(6);
        Assert.True(game.Ride.Wind.Share > share);
    }

    [Fact]
    public void HerFireLastsAsLongAsHerBreath()
    {
        var game = FakeOwn.Flying();
        game.Hold().Fires(true);
        double burnt = 0, since = 0, least = double.MaxValue;
        var was = true;
        List<double> bursts = [];
        for (var end = game.Clock + 60; game.Clock < end; )
        {
            game.Run(game.Step);
            if (game.Dragon.JetBurns) (burnt, since) = (burnt + game.Step, since + game.Step);
            else if (was) { bursts.Add(since); since = 0; }
            was = game.Dragon.JetBurns;
            least = Math.Min(least, game.Ride.Wind.Share);
        }
        var told = $"{burnt:0.0} s of fire in a minute, {least:0.00} of her breath left at the least: {string.Join(" ", bursts.Select(b => $"{b:0.0}"))}";
        // As long as she has the breath for it each is as long as the first; and none is over at once.
        Assert.InRange(bursts[0], FakeOwn.Burst - 0.15, FakeOwn.Burst + 0.15);
        Assert.InRange(bursts[1], FakeOwn.Burst - 0.15, FakeOwn.Burst + 0.15);
        Assert.True(bursts.Min() > OwnNumbers.BurnsLeast && least < 0.4 && burnt > OwnNumbers.FireLasts, told);
    }

    [Fact]
    public void WhereHorsesDontTireShesNeverOutOfBreath()
    {
        var game = FakeOwn.Flying();
        game.Rule.HorsesTire = false;
        game.Hold(1, 0, PlayerInputButtons.Sprint).Fires(true).Run(40);
        Assert.False(game.Ride.Wind.Spent);
        Assert.True(game.Run(4, () => game.Dragon.JetBurns).Dragon.JetBurns);
    }

    [Fact]
    public void WhereThereIsNoRoomSheDoesntLandAndSaysSo()
    {
        var game = FakeOwn.Flying();
        // Water as far as she sees.
        game.Water = _ => true;
        game.Hold(0, 0, PlayerInputButtons.Sneak).Run(0.1);
        game.Hold().Run(OwnNumbers.LandsMost + 0.5);
        Assert.Equal("own-dragon/cant-land", Assert.Single(game.Lines));
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void WhenTheRiderOrSheIsLostNothingStays(int how)
    {
        var game = FakeOwn.Flying();
        game.Fires(true).Run(2);
        if (how == 0) game.Throws(RideReason.Forced);
        else if (how == 1) game.Dragon.Gone = true;
        else game.Dragon.Awake = false;
        var dragon = game.Bodies.Values.Single();
        game.Run(0.2);
        if (how < 2) Assert.False(game.All.Carries(Ann));
        game.Run(OwnNumbers.LeavesFor + 5);
        Assert.Equal((0, true), (game.All.Out, dragon.Gone));
        Assert.Single(game.Trace, t => t == "ended");
        Assert.DoesNotContain("back", game.Trace);
        Assert.Equal(OwnDragonView.Nothing, game.Views[^1]);
        if (how == 0) Assert.False(dragon.Jet);
    }

    [Fact]
    public void SheIsSentAwayAndSentAgainSheIsGone()
    {
        var game = FakeOwn.Flying();
        Assert.Equal("own-dragon/leaves", game.All.Stop(Ann)!.Value.Key);
        Assert.Equal((OwnEnd.Sent, true), (game.Ride.End, game.There));
        Assert.Contains("let go", game.Trace);
        game.Run(1);
        game.All.Stop(Ann);
        game.Run(0.1);
        Assert.Equal((0, false), (game.All.Out, game.There));

        // A new one while the last still flies off.
        game = FakeOwn.Flying();
        game.All.Stop(Ann);
        Assert.True(game.All.Begin(Ann, "a").Ok);
        Assert.False(game.There);
        game.Run(5, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
        Assert.Equal("a", game.Dragon.Looks);

        // Before she is even there: nobody was moved, and what comes is taken away.
        game = new FakeOwn { BodyTakes = 2 };
        game.All.Begin(Ann, "");
        game.Run(0.5);
        game.All.Stop(Ann);
        game.Run(3);
        Assert.Equal((0, false), (game.All.Out, game.There));
        Assert.DoesNotContain("back", game.Trace);

        // The server stops in the middle of it.
        game = FakeOwn.Flying();
        game.All.Reset();
        Assert.Equal((0, false), (game.All.Out, game.There));
        Assert.Contains("ended", game.Trace);
        game.Run(1);
    }

    [Fact]
    public void HeldDownOntoAMountainSheFliesOverItAlongTheGround()
    {
        double High(double x, double z) => 200 + 180 * Math.Exp(-Math.Pow((z - FakeOwn.Home.Z - 500) / 160, 2));
        var game = new FakeOwn { High = (x, z) => High(x, z) };
        game.All.Begin(Ann, "");
        game.Run(5, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
        var where = "";
        (game.Pitch, var least) = (-20, double.MaxValue);
        // At her easy pace that would be a landing.
        game.Hold(1, 0, PlayerInputButtons.Sprint);
        for (var t = 0; t < 1000; t++)
        {
            game.Run(1 / 30.0);
            var over = game.Look(game.Bodies.Keys.Single())!.Value.OverGround!.Value;
            if (over < least) (least, where) = (over, $"{over:0.0} m over the ground after {t / 30.0:0.0} s, at {game.Dragon.At}, {game.Dragon.Velocity}, {game.Ride.Way!.Path:0}° up");
        }
        // No cushion: she touches it. And it neither stops her nor throws her about.
        Assert.True(least < 1.5, where);
        Assert.True(game.Dragon.At.Z > 700, $"{game.Dragon.At.Z}");
        Assert.InRange(game.Pushed.Count(p => p.Push == AirPush.Hits), 1, 12);
    }

    [Fact]
    public void AWallStopsHerAndTheViewFeelsIt()
    {
        var game = FakeOwn.Flying();
        game.Hold(1).Run(3);
        game.WallAt = game.Dragon.At.Z + 40;
        game.Pushed.Clear();
        game.Run(2);
        Assert.True(game.Dragon.Touched > 0 && game.Dragon.Velocity.Length() < 12, $"{game.Dragon.Velocity}");
        Assert.Equal(AirPush.Hits, Assert.Single(game.Pushed, p => p.Push == AirPush.Hits && p.Share > 0.3).Push);
        // Nobody takes her up over it: her rider turns her away.
        Assert.InRange(game.Dragon.Velocity.Y, -3, 3);
        game.Yaw = 180;
        game.Run(8);
        Assert.InRange(game.Dragon.Velocity.Length(), 25, 36);
        Assert.True(game.Dragon.Velocity.Z < -20);
    }

    /// <summary>With nobody on her she still sees to herself: over what is in her way.</summary>
    [Fact]
    public void WithoutARiderSheKeepsOffTheLand()
    {
        var game = FakeOwn.Flying();
        game.High = (_, z) => 200 + Math.Max(0, (z - FakeOwn.Home.Z) * 0.5);
        game.All.Stop(Ann);
        var over = double.MaxValue;
        for (var t = 0; t < 150 && game.There; t++)
        {
            game.Run(1 / 30.0);
            if (game.There) over = Math.Min(over, game.Look(game.Bodies.Keys.Single())!.Value.OverGround!.Value);
        }
        Assert.True(over > 1.5, $"{over}");
    }

    [Fact]
    public void WaterBearsHerUp()
    {
        var game = FakeOwn.Flying();
        (game.Lake, game.High, game.Pitch) = (30, (_, _) => 180, -20);
        var least = double.MaxValue;
        for (var t = 0; t < 300; t++)
        {
            // With forward alone she keeps off it by herself (OwnLandingTests).
            game.Hold(1, 0, PlayerInputButtons.Sprint).Run(1 / 30.0);
            least = Math.Min(least, game.Dragon.At.Y - DragonNumbers.Turns.Y);
        }
        // Down to her belly, and a little deeper as she goes in, one step more of it because an order is carried out in the next one; the bed is 50 m farther down.
        Assert.InRange(least, 30 - OwnNumbers.BellyOver - 4.5, 30);
        Assert.True(game.Ride.Way!.Speed > 24);
    }

    [Fact]
    public void DodgeRollWithASideRollsTooIfTheServerSaysSo()
    {
        foreach (var (rule, dodgeRolls, tapRolls) in new[] { (BarrelRoll.Both, 1, 1), (BarrelRoll.DoubleTap, 0, 1), (BarrelRoll.DodgeRoll, 1, 0), (BarrelRoll.Off, 0, 0) })
        {
            var game = FakeOwn.Flying();
            game.Rule = new HorseRules { BarrelRoll = rule };
            game.Hold(1).Run(1);
            game.Dodging = true;
            game.Hold(1, 1).Run(0.1);
            Assert.Equal(dodgeRolls, game.Ride.Way!.Rolls);

            game = FakeOwn.Flying();
            game.Rule = new HorseRules { BarrelRoll = rule };
            game.Hold(1).Run(1);
            game.Hold(1, 1).Run(0.08);
            game.Hold(1, 0).Run(0.08);
            game.Hold(1, 1).Run(0.08);
            Assert.Equal(tapRolls, game.Ride.Way!.Rolls);
        }
    }

    /// <summary>What a key does to the view comes as her wings press, not as the key goes down.</summary>
    [Fact]
    public void ABeatAndABoostPushTheView()
    {
        var game = FakeOwn.Flying();
        game.Run(1);
        game.Pushed.Clear();
        var began = game.Clock;
        game.Hold(keys: PlayerInputButtons.Jump).Run(0.1);
        game.Hold().Run(2);
        var boosted = game.Clock;
        game.Hold(1, keys: PlayerInputButtons.Sprint).Run(1);
        // A stroke is felt with her wings at their hardest, so it begins before; a boost throws them back from the moment it presses.
        Assert.Equal([AirPush.Beats, AirPush.Boosts], game.Pushed.Select(p => p.Push));
        var flap = OwnAirClips.Of(OwnClipSet.NameOf(OwnLook.Flap))!;
        Assert.Equal(began + flap.Pushes[0] - OwnFeel.Ahead, game.Pushed[0].At, 1.5 * game.Step);
        Assert.Equal((flap.Hard, 1.0), (game.Pushed[0].Share, game.Pushed[1].Share));
        Assert.Equal(boosted + OwnClipSet.Made.SurgePresses.From, game.Pushed[1].At, 2.5 * game.Step);
    }

    /// <summary>The server's step takes 0.12 s: she flies slower then, but as smoothly, and the keys count as ever.</summary>
    [Fact]
    public void OnABusyServerSheFliesOn()
    {
        var game = new FakeOwn { Step = 0.12 };
        game.All.Begin(Ann, "");
        game.Run(6, () => game.All.RideOf(Ann)?.Phase == OwnPhase.Flies);
        game.Hold(1).Fires(true).Run(10);
        Assert.True(game.Run(4, () => game.Dragon.JetBurns).Dragon.JetBurns);
        Assert.InRange(game.Dragon.Velocity.Length(), 26, 36);
        game.Fires(false).Hold(0, 0, PlayerInputButtons.Sneak).Run(0.24);
        game.Hold(0, 0, PlayerInputButtons.Sneak | PlayerInputButtons.Jump).Run(0.24);
        Assert.Equal(OwnEnd.LetGo, game.Ride.End);
    }

    [Fact]
    public void TheRiderMovesWithHer()
    {
        var game = FakeOwn.Flying();
        game.Hold(1).Run(3);
        Assert.Equal(RidePose.Sits, game.Poses[^1]);
        game.Hold(1, 1).Run(0.1);
        game.Hold(1).Run(0.1);
        game.Hold(1, 1).Run(0.2);
        Assert.Equal((RidePose.GoesOverRight, "ride_roll_right"), (game.Poses[^1], game.Dragon.Clips[^1]));
        game.Hold(1).Run(6);
        Assert.Equal(RidePose.Sits, game.Poses[^1]);
        // A dive needs height.
        game.High = (_, _) => -400;
        game.Pitch = -60;
        game.Run(2.5);
        Assert.Equal(RidePose.Low, game.Poses[^1]);
    }

    [Fact]
    public void TheirScreenHearsWhatChangesAndAWordEachSecond()
    {
        var game = FakeOwn.Flying();
        game.Run(0.5);
        var said = game.Views.Count;
        game.Run(5);
        Assert.InRange(game.Views.Count - said, 4, 6);
        game.All.Stop(Ann);
        said = game.Views.Count;
        game.Run(5);
        // Nothing more once it is over.
        Assert.Equal((0, OwnDragonView.Nothing), (game.Views.Count - said, game.Views[^1]));
    }

    /// <summary>Mounting a dragon right at her roost takes over her live body, puts her armor on, sends any out horse home, and lets her take off straight from the nest.</summary>
    [Fact]
    public void MountingFromRoostTakesOverTheLiveBodyDressesArmorAndTakesOffStraightFromTheNest()
    {
        var game = new FakeOwn { SeatTakes = 0.05 };
        Assert.True(game.All.Give(Ann, "b").Ok);
        var stall = game.StallOf(Ann)!;
        var dragon = stall.Chosen!;
        dragon.Armor = DragonArmor.Key;
        dragon.HomePlace = Guid.NewGuid();

        var roostBody = new EntityId(777);
        var roostPos = FakeOwn.Home;
        game.Bodies[roostBody] = new()
        {
            Looks = dragon.Color,
            At = Vector3.Transform(DragonNumbers.Turns, Quaternion.Identity),
            Attitude = Quaternion.Identity,
            Tame = true,
        };

        var detached = false;
        var reply = game.All.MountFromRoost(Ann, dragon.Id, roostBody, roostPos, 0, shownArmor: null, () => detached = true);
        Assert.True(reply.Ok);
        Assert.True(detached);
        Assert.True(stall.Calls);
        Assert.Equal(1, game.HorsesHome);
        Assert.Equal(roostBody, game.Ride.Body);
        Assert.False(game.Bodies[roostBody].Gone);
        Assert.Contains((roostBody, dragon.Color, DragonArmor.Key), game.Drawn);

        // Boards directly into Stands without lying back down!
        game.Run(1, () => game.Ride.Phase == OwnPhase.Stands);
        Assert.Equal(OwnPhase.Stands, game.Ride.Phase);
        Assert.False(game.Ride.Feet!.Lies);
        Assert.Single(game.Bodies);

        // Pressing Jump takes off straight from the nest into flight!
        game.Hold(keys: PlayerInputButtons.Jump).Run(0.1);
        game.Hold().Run(10, () => game.Ride.Phase == OwnPhase.Flies);
        Assert.Equal(OwnPhase.Flies, game.Ride.Phase);
        Assert.Equal(roostBody, game.Ride.Body);
    }
}
