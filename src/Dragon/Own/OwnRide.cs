// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The parts of a flight on one's own dragon.</summary>
internal enum OwnPhase
{
    /// <summary>Her body is being made, and flies by itself for a moment; then her rider is put on it.</summary>
    Comes, Boards,
    Flies,
    /// <summary>With her rider down to the ground, up to where she stands.</summary>
    Lands,
    /// <summary>Diving straight into the ground with her rider: fireball, crater, and climb-out (or whole-ground strike / hard landing).</summary>
    Dives,
    /// <summary>She comes to her owner by herself, and waits beside them.</summary>
    Arrives, Waits,
    /// <summary>Her owner gets on where she lies, she stands or walks with them, and they get off.</summary>
    Climbs, Stands, GetsOff,
    /// <summary>Nobody is on her any more: she flies off.</summary>
    Goes,
    Over,
}

internal enum OwnEnd
{
    None, NeverCame, NeverSat,
    /// <summary>The rider let go up here, or sent her away.</summary>
    LetGo, Sent,
    /// <summary>Nobody was near her for a while; and nowhere about them was there room for her.</summary>
    Alone, NoRoom,
    /// <summary>The rider died or left, or her body went.</summary>
    Broken,
}

/// <summary>Her breath in one step.</summary>
/// <param name="Burns">Fire leaves her mouth; else she draws breath for it.</param>
/// <param name="Mouth">Where it leaves it.</param>
/// <param name="Way">Where it goes, one metre long.</param>
/// <param name="Meets">Metres to the first thing in its way; null: nothing within its reach.</param>
/// <param name="Reach">Metres it can get from there.</param>
internal readonly record struct OwnBreath(bool Burns, WorldPosition Mouth, Vector3 Way, float? Meets, float Reach);

/// <summary>What the flight on one's own dragon asks the running game.</summary>
internal interface IOwnRideHost
{
    // ---- her body
    /// <summary>Nobody (<see cref="EntityId.IsNone"/>): she didn't come.</summary>
    Task<EntityId> Make(string looks, WorldPosition feet, double yawDegrees);
    /// <summary>No blow reaches her, and she is on the players' side.</summary>
    void Tames(EntityId dragon);
    /// <summary>She is so big from now on, times what she is made as; and so is all that hangs on her: her rider's seat and view, and the jet in her mouth.</summary>
    void Sizes(EntityId dragon, float size, RideSessionId? seat);
    /// <summary>Null: she is gone.</summary>
    DragonBody? Look(EntityId dragon);
    bool Fly(EntityId dragon, in DragonOrder order);
    void Show(EntityId dragon, in DragonStep step);
    /// <summary>The right to steer her that came with the seat; null: hers again.</summary>
    void Steers(EntityId dragon, ControlLeaseId? rider);
    void Remove(EntityId dragon);
    /// <summary>The dragons this player has; null: their character isn't known (yet).</summary>
    DragonStall? StallOf(EntityId player);
    /// <summary>Draws her body with that armour on for everybody, or bare (null). False: not now, ask again.</summary>
    bool Dresses(EntityId dragon, string looks, string? armor);
    /// <summary>The game's clock says night, from dusk to dawn.</summary>
    bool IsNight { get; }
    /// <summary>Puts the status of her armour's power on her rider, or gives the one that is there so many seconds again.</summary>
    void Shines(EntityId rider, double seconds);
    /// <summary>The stars of her armour can be shown: her looks in it are in this build, and Kiln draws them.</summary>
    bool ShowsStars { get; }
    /// <summary>Tells everybody near there what their game is to show of her armour's stars.</summary>
    void Stars(WorldPosition near, DragonNightWord word);
    /// <summary>They are up on her in it after dark for the first time. True once, and remembered.</summary>
    bool FirstNightRide(EntityId rider);

    // ---- her rider
    /// <summary>Their view and their pose begin, and end.</summary>
    void Begins(EntityId rider, EntityId dragon);
    void Ended(EntityId rider);
    /// <summary>They have got on her, and it is one of their first flights. Each call counts one.</summary>
    bool Learns(EntityId rider);
    /// <summary>Whether they get onto her from where they stand, while she lies there for them.</summary>
    bool Reaches(EntityId dragon, EntityId rider) => true;
    /// <summary>How they get onto her from where they stand now: asked just before their view and their pose begin, and <see cref="Board"/> seats them at the beginning of that way. No: there is none.
    /// Later: they still walk, or the land isn't known yet; it is asked again in the next step.</summary>
    Probe Climbs(EntityId dragon, EntityId rider, out DragonClimb climb)
    {
        climb = DragonClimb.Beside;
        return Probe.Yes;
    }
    /// <summary>Null: they aren't near enough yet, ask again.</summary>
    RideSnapshot? Board(EntityId dragon, EntityId rider, Vector3 velocity);
    RideSnapshot Inspect(RideSessionId ride);
    /// <summary>They are off her: where they sit or, on their way down, on their feet where that leads.</summary>
    void LetGo(RideSessionId ride);
    void Put(EntityId player, WorldPosition at);
    /// <summary>They climb down from her where she lies, from now on, and stand beside her after <see cref="ClimbsOffWay.ClipLasts"/> until they are let go. False: there is no way down, and nobody leads them.</summary>
    /// <param name="stands">Something stands at that place that is no part of the land.</param>
    bool ClimbsOff(EntityId dragon, EntityId rider, RideSessionId ride, Func<WorldPosition, bool> stands) => false;
    /// <summary>Why this player can't get on a dragon now; null: they can.</summary>
    StableReply? Refuses(EntityId player);
    /// <summary>Where they stand and the way they look, in degrees; null: they aren't in the game.</summary>
    (WorldPosition At, double Yaw)? PlaceOf(EntityId player);
    /// <summary>The prompt on her, in her owner's words; null: none.</summary>
    void Offers(EntityId dragon, EntityId owner, Action<EntityId>? taken);
    /// <summary>The same where one gets on her, beside her neck, while she lies there and doesn't move; null: none.</summary>
    void OffersAtNeck(EntityId dragon, EntityId owner, Action<EntityId>? taken) { }
    PlayerInputSample Keys(EntityId rider);
    /// <summary>They hold the game's Dodge Roll.</summary>
    bool Dodges(EntityId rider);
    /// <summary>A push goes through their view, so many seconds from now: as much of it as they want, and this share of that.</summary>
    void Pushes(EntityId rider, AirPush push, double after, double share);
    /// <summary>Their view hangs behind her so until it hears of it again: said every <see cref="OwnCamera.HangsEvery"/> seconds while there is any of it.</summary>
    void Hangs(EntityId rider, in AirHung at);
    /// <summary>The air knocks against her, and their view feels it: so much of a whole knock to the right and up, -1 to 1.</summary>
    void Knocks(EntityId rider, double side, double up);
    /// <param name="again">The same one as before, from its beginning.</param>
    void Pose(EntityId rider, RidePose pose, bool again);
    /// <summary>They aim, shoot, strike or use something: another pose would end it.</summary>
    bool Armed(EntityId rider);
    void Tell(EntityId rider, OwnDragonView view);
    void Answer(EntityId rider, StableReply line);

    // ---- the world, and what her fire does in it
    HorseRules Rules { get; }
    bool IsStayResting(EntityId body) => false;
    (bool Wants, double? WaterYaw) LowDrinkOf(EntityId body) => default;
    double? Ground(WorldPosition place);
    bool? Clear(WorldPosition from, WorldPosition to);
    bool AtBase(WorldPosition place);
    /// <summary>Metres of water over that place; 0: none, or nobody knows.</summary>
    double WaterOver(WorldPosition place);
    /// <summary>Deep water there.</summary>
    bool Wet(WorldPosition place);
    /// <summary>Shroud that kills whoever stands there. Null: nobody can tell now.</summary>
    bool? Deadly(WorldPosition place);
    IHuntLook Around(WorldPosition min, WorldPosition max);
    /// <summary>Everybody within so many metres whom her fire may burn: never a player, an animal of theirs, a villager, or a dragon.</summary>
    IReadOnlyList<(EntityId Entity, WorldPosition At, OwnFoeKind Kind)> Foes(EntityId dragon, WorldPosition middle, double within);
    bool CanDefend(EntityId player) => true;
    void BurnAlone(EntityId rider, in DragonBurn burn, bool retaliates) => Burn(rider, burn);
    void StrikeAlone(EntityId rider, in OwnBlowHit hit, bool retaliates) => Strike(rider, hit);
    GuardTarget TargetOf(EntityId entity) => GuardTarget.Hostile;
    /// <summary>Where an entity stands right now; null if gone.</summary>
    WorldPosition? PositionOf(EntityId entity) => PlaceOf(entity)?.At;
    /// <summary>Rank of a foe for blow damage and knockback.</summary>
    OwnFoeKind FoeKindOf(EntityId entity) => OwnFoeKind.Ordinary;
    /// <summary>Whether the owner is currently sneaking.</summary>
    bool IsSneaking(EntityId player) => false;
    /// <summary>Where all players stand this step. Null if any position is unknown.</summary>
    IReadOnlyList<WorldPosition>? Bystanders() => [];
    void Burn(EntityId rider, in DragonBurn burn);
    /// <summary>The rider is still here and able to give a blow or a dive strike.</summary>
    bool CanStrike(EntityId rider, WorldPosition feet, float size) => PlaceOf(rider) is not null;
    /// <summary>Deals a melee or gust blow in the rider's name.</summary>
    void Strike(EntityId rider, in OwnBlowHit hit) { }
    /// <summary>The rider's level, for scaling her blows.</summary>
    int LevelOf(EntityId rider) => 1;
    /// <summary>A moment of hers for everyone near to see and feel (dust, ring, wind, shake): her blows, and her dive with its climb.</summary>
    void Does(in DragonSign sign) { }
    /// <summary>Tells the rider's screen how long a mount move key waits.</summary>
    void TellWait(EntityId rider, int slot, double seconds) { }
    /// <summary>A piece of ground burns.</summary>
    void Lights(EntityId dragon, WorldPosition place, float yaw);
    /// <summary>Her breath in this step; null: she has none.</summary>
    void Breathes(EntityId dragon, OwnBreath? breath);
    /// <summary>Her breath while fighting alone beside her owner: visual and sound, never burning trees.</summary>
    void BreathesAlone(EntityId dragon, OwnBreath? breath) => Breathes(dragon, breath);
    /// <summary>Her fire is held back: the sign that it is, said when it begins and every so often; now, she lets it go; over, it was broken off.</summary>
    /// <param name="held">Seconds for which it has been held.</param>
    void Holds(EntityId dragon, DragonPhase phase, double held);
    /// <summary>The fire strikes something: said in every step in which it does, for as long as it burns. Nobody's base and no wall is spared here: that is for whoever listens.</summary>
    void Strikes(EntityId dragon, EntityId rider, in OwnStrike strike);
    /// <summary>There it comes down, or would if they lit it now; as far away as it reaches when nothing is in its way. Said in every step in which it is held back or burns.</summary>
    void Expects(EntityId rider, WorldPosition at) { }
    /// <summary>The first ground or wall between two places, or none; not known: nobody can tell.</summary>
    (bool Known, WorldPosition? At) Meets(WorldPosition from, WorldPosition to);
    /// <summary>Their view is for her fire from now on, or for her way again.</summary>
    void Aims(EntityId rider, bool aims);
    /// <summary>Their view pulls back for a dive strike and crater, or returns behind her on the rim.</summary>
    void Dives(EntityId rider, bool dives) { }
    // A first query can ask Kiln to load the cell. No answer yet is different from a refusal.
    string? DiveFailure => null;
    double? DiveWater(WorldPosition at) => WaterOver(at);
    Probe DiveTar(WorldPosition at) => Wet(at) ? Probe.Yes : Probe.No;
    (bool Known, WorldPosition? At) DiveLine(WorldPosition from, WorldPosition to) => Meets(from, to);
    Probe DiveRider(EntityId rider, WorldPosition feet, float size) => CanStrike(rider, feet, size) ? Probe.Yes : Probe.No;
    bool? DiveDeadly(WorldPosition at) => Deadly(at);
    void EndDiveSite(EntityId dragon) { }
    void SaveRider(EntityId rider, WorldPosition near, WorldPosition rim) { }
    /// <summary>Deals dive fire harm and throws the foe away from the dragon, attributed to the rider.</summary>
    void DiveStrike(EntityId dragon, EntityId rider, EntityId foe, double share, bool heavy) { }
    /// <summary>Pre-warms terrain and base checks around a predicted dive strike spot during the warning window.</summary>
    void PrepareDive(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way) { }
    /// <summary>Checks whether a crater may be dug at <paramref name="spot"/> by this rider, and how deep.</summary>
    DiveHole CheckDiveHole(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way) => new(0, false, "not available");
    /// <summary>Digs the dive crater (or breaks its front lip when <paramref name="edge"/> is true).</summary>
    void DigDive(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way, bool edge) { }
    /// <summary>Current ground height under her while settling into a dug crater.</summary>
    double? DiveGround(EntityId dragon, WorldPosition at) => Ground(at);
    /// <summary>Seconds from here to this player's game and back; null: nobody knows.</summary>
    double? Late(EntityId rider) => null;
    void Sounds(EntityId dragon, DragonCue cue);
    /// <summary>A step of her flight, for what lies below it (<see cref="OwnWash"/>).</summary>
    void Sweeps(EntityId dragon, in OwnOver now) { }
    void Say(string line);
}

/// <summary>
/// One player and their own dragon, from the moment they ask for her until she has flown off. Called in every step of the server; everything of the game is behind <see cref="IOwnRideHost"/>.
/// Here is how she flies with them; what she does by herself and on the ground is in OwnRide.Ground.cs.
/// </summary>
/// <param name="home">Where they stood when they asked. All places here are metres from there.</param>
/// <param name="called">She comes down to them, and they get on there. Otherwise they are put on her back in the air.</param>
internal sealed partial class OwnRide : IOwnFireWorld, IOwnLand
{
    private readonly IOwnRideHost host;
    private readonly EntityId rider;
    private readonly string looks;
    private readonly WorldPosition home;
    private readonly double yawDegrees;
    private readonly OwnClipSet? clips;
    private readonly bool called;
    private readonly Func<CareFactors>? _care;
    private readonly Func<CareSnapshot>? _careSnap;

    internal OwnRide(IOwnRideHost host, EntityId rider, string looks, WorldPosition home, double yawDegrees, OwnClipSet? clips = null, bool called = false, OwnDiveLimits? diveLimits = null, Func<double>? diveClock = null, Func<CareFactors>? care = null, Func<CareSnapshot>? careSnap = null)
    {
        (this.host, this.rider, this.looks, this.home, this.yawDegrees, this.clips, this.called) = (host, rider, looks, home, yawDegrees, clips, called);
        _care = care;
        _careSnap = careSnap;
        _looks = new(clips);
        _diveLimits = diveLimits ?? new();
        _diveClock = diveClock ?? (() => _clock);
        Rider = rider;
    }

    internal CareFactors CareNow => _care?.Invoke() ?? CareFactors.Neutral;

    /// <summary>Said again this often though nothing changed: the rider's game takes away what it hears nothing more about.</summary>
    internal const double AgainEvery = 1;
    /// <summary>Seconds without a body that can be steered until it is over.</summary>
    internal const double AsleepMost = 4;

    private static readonly AirWish s_glides = new(0, 0, false, false, false, 0, null, 0), s_leaves = s_glides with { Forward = 1, Pitch = OwnNumbers.LeavesUp };

    private readonly AirReins _reins = new();
    private readonly OneButton _button = new();
    private readonly HorseWind _wind = new(Mounts.Winged.Gaits);
    private readonly OwnLooks _looks;
    private OwnFire? _fire;
    private OwnAiming? _aiming;
    private readonly OwnPlaces _been = new();
    private readonly OwnDelay _late = new();
    private readonly OwnLean _lean = new();
    private OwnWay? _way;
    private Task<EntityId>? _making;
    private EntityId _body;
    private RideSnapshot _seat;
    private readonly OwnCharge _charge = new();
    private bool _asked, _given, _jet, _bye, _aims;
    /// <summary>Her fire is seen to be held back, for so many seconds when that was said last, and since when; and she has growled that it is enough.</summary>
    private (double Held, double At, bool Ready)? _gathers;
    private double _clock, _in, _flew, _asleep, _saidAt = double.NegativeInfinity;
    private double _should, _did, _since;
    private Vector3? _last;
    private Vector3 _ordered;
    private readonly OwnTouch _touch = new();
    private Quaternion _attitude = Quaternion.Identity;
    private OwnDragonView _said = OwnDragonView.Nothing;
    private readonly OwnSeat _sits = new();
    private (RidePose Pose, bool Again)? _pose;
    /// <summary>What she wears, as last asked, and what her body is drawn with: every body starts bare.</summary>
    private string? _armor, _drawn;
    private double _armorIn, _shinesIn;
    private bool _starlit;

    /// <summary>Seconds between two looks at what she wears.</summary>
    internal const double LooksAtArmor = 0.25;

    internal EntityId Rider { get; }
    /// <summary>An admin's, to try her out: nothing of the ride is saved.</summary>
    internal bool Borrowed { get; init; }
    /// <summary>Optional override for wired home care clips (defaults to <see cref="DragonHome.Wired"/>).</summary>
    internal IReadOnlySet<string>? HomeClipsWired { get; set; }
    internal EntityId Body => _body;
    internal OwnPhase Phase { get; private set; } = OwnPhase.Comes;
    internal OwnEnd End { get; private set; }
    internal RideReason Reason { get; private set; }
    internal bool Over => Phase == OwnPhase.Over;
    /// <summary>They are on her, or about to be.</summary>
    internal bool Carries => Phase is OwnPhase.Boards or OwnPhase.Flies or OwnPhase.Lands or OwnPhase.Dives or OwnPhase.Climbs or OwnPhase.Stands or OwnPhase.GetsOff || Phase == OwnPhase.Comes && !called;
    /// <summary>She is in the air with them, from her leap until she stands again.</summary>
    internal bool IsAloft => Phase is OwnPhase.Boards or OwnPhase.Flies or OwnPhase.Lands or OwnPhase.Dives || Phase == OwnPhase.Stands && _feet is { Part: OwnPart.Rises };
    /// <summary>She goes as they steer her. On her way down to a place wind would carry her off it.</summary>
    internal bool Drifts => Phase == OwnPhase.Flies;
    /// <summary>She is out for them, and not on her way home.</summary>
    internal bool Serves => Phase < OwnPhase.Goes;
    internal OwnWay? Way => _way;
    internal OwnLooks Looks => _looks;
    internal HorseWind Wind => _wind;
    internal OwnFire? Fire => _besideFire ?? _fire;
    internal OwnAiming? Aiming => _aiming;
    internal OwnCharge Charge => _charge;
    internal OwnBeside Beside { get; } = new();

    /// <summary>One that has just been tamed, with her rider on her back: from how she flies now they go on together.</summary>
    internal static OwnRide GoesOn(IOwnRideHost host, EntityId rider, string looks, WorldPosition home, in DragonHandover her, OwnClipSet? clips = null, OwnDiveLimits? diveLimits = null, Func<double>? diveClock = null, Func<CareFactors>? care = null, Func<CareSnapshot>? careSnap = null)
    {
        OwnRide ride = new(host, rider, looks, home, 0, clips, diveLimits: diveLimits, diveClock: diveClock, care: care, careSnap: careSnap)
        {
            _body = her.Body, _seat = her.Seat, _asked = true, _given = true, Phase = OwnPhase.Flies, _ordered = her.Order.Velocity, _attitude = her.Order.Attitude, _called = true,
            _way = new OwnWay(her.Order.Velocity, her.Order.Attitude, clips, her.Order.Bank),
        };
        ride._looks.GoesOn(her.Clip, her.ClipAt);
        ride._reins.Take(ride.Keys(), host.Dodges(rider));
        host.Tames(her.Body);
        host.Steers(her.Body, her.Seat.Lease is { Value: not 0 } lease ? lease : null);
        return ride;
    }

    /// <summary>Takes over a tamed dragon's living roost body right where she stands, puts her armor on, and seats her owner straight on her back (ready to walk or take off from the nest).</summary>
    internal static OwnRide FromRoost(IOwnRideHost host, EntityId rider, string looks, EntityId body, WorldPosition feet, double yawDegrees, float size, string? shownArmor,
        OwnClipSet? clips = null, OwnDiveLimits? diveLimits = null, Func<double>? diveClock = null, Func<CareFactors>? care = null, Func<CareSnapshot>? careSnap = null)
    {
        OwnRide ride = new(host, rider, looks, feet, yawDegrees, clips, called: true, diveLimits: diveLimits, diveClock: diveClock, care: care, careSnap: careSnap)
        {
            _body = body,
            _called = true,
            _size = size,
            _drawn = shownArmor,
            _armor = shownArmor,
            _climb = DragonClimb.AtOnce,
            Phase = OwnPhase.Climbs,
        };
        ride._feet = OwnFeet.Standing(ride, Vector3.Zero, (float)yawDegrees, size);
        ride._feet.Lies = false;
        ride.NeedSolids(ride._feet);
        ride.Dresses(0);
        return ride;
    }

    /// <summary>One of the keys for her fire or her bite.</summary>
    internal void Hear(OwnWord word)
    {
        if (word == OwnWord.Bites) AsksBite();
        else
        {
            if (word == OwnWord.Breaks) (_askedMove, _askedBite) = (0, false);
            _charge.Hear(word);
        }
    }

    /// <summary>A hit involving her owner was seen: if waiting on the ground, she may stand up and defend them.</summary>
    internal void HeardHit(EntityId foe, bool hurtOwner)
    {
        if (Phase != OwnPhase.Waits || _feet is not { Part: OwnPart.Ground } feet || _climbs) return;
        if (!host.CanDefend(Rider) || host.PlaceOf(Rider) is not { } owner || host.PositionOf(foe) is not { } foePos || host.AtBase(foePos)) return;
        var ownerLocal = Off(owner.At);
        var foeLocal = Off(foePos);
        Beside.Heard(foe, hurtOwner, host.IsSneaking(Rider), host.Rules.HorseDefendsOwner, host.TargetOf(foe),
            Vector3.Distance(foeLocal, ownerLocal), Vector3.Distance(feet.Feet, ownerLocal));
    }

    /// <summary>Orders a waiting dragon to stay out of fights or defend again.</summary>
    internal void OrderBeside(bool stay)
    {
        Beside.Stays = stay;
        if (stay)
        {
            StopBeside();
            StopBlow();
        }
    }

    /// <summary>Sent away: she flies off without her rider. Again: she is gone at once.</summary>
    internal void Stop()
    {
        _lowDrink.Reset();
        StopBeside();
        StopBlow();
        if (Serves) Ends(_asked || !Carries ? OwnEnd.Sent : OwnEnd.NeverSat);
        else Finish();
    }

    /// <summary>The server stops, or the mod goes: nothing of her stays. (A body that is still being made is nobody's then: <see cref="LiveDragons.Forget"/>.)</summary>
    internal void Reset()
    {
        if (Serves) Ends(OwnEnd.Sent);
        Finish();
    }

    /// <param name="passes">Seconds since the last step.</param>
    internal void Tick(double passes)
    {
        if (Over) return;
        // On a busy server she comes less far in a step than the time that passes, and all that hangs on her way goes with her. Only the keys go by the rider's own time.
        var seconds = Math.Min(passes, DragonNumbers.MovesMost);
        (_clock, _in) = (_clock + passes, _in + passes);
        if (_body.IsNone && !IsThere()) return;
        Dresses(passes);
        if (_asked && Carries)
        {
            _seat = host.Inspect(_seat.Id);
            if (_seat.Status is RideStatus.Ended or RideStatus.Refused)
            {
                Reason = _seat.Reason;
                if (Phase is OwnPhase.Climbs or OwnPhase.Stands or OwnPhase.GetsOff) IsAlone(Phase == OwnPhase.Climbs);
                else Ends(Phase == OwnPhase.Boards ? OwnEnd.NeverSat : OwnEnd.Broken);
            }
        }
        IsOff();
        if (host.Look(_body) is not { } body)
        {
            if (Serves) Ends(Without);
            Finish();
            return;
        }
        if (!body.Awake)
        {
            StopBeside();
            StopBlow();
            if (DiveWarning) CancelDiveWarn();
            if (_dive is { Struck: false }) Ends(Without);
            // The right to steer her changes hands when somebody sits down or gets off: that takes a few steps. A new body needs a moment too.
            if ((_asleep += passes) <= (Phase == OwnPhase.Comes ? OwnNumbers.ComesMost : AsleepMost)) return;
            if (Serves) Ends(Without);
            Finish();
            return;
        }
        _asleep = 0;
        _seenAt = body.Feet;
        var at = Off(body.Feet) + Vector3.Transform(Turns, body.Attitude);
        _way ??= new OwnWay(Vector3.Normalize(Vector3.Transform(Vector3.UnitZ, body.Attitude) with { Y = 0 } + new Vector3(0, 0, 1e-6f)) * (float)OwnNumbers.Glides, body.Attitude, clips);
        _fire ??= new OwnFire(this);
        _aiming ??= new OwnAiming(this);
        LooksForWalls(at, seconds);
        Shines(passes);
        Stars(passes, body.Feet);

        if (Phase == OwnPhase.Comes && (_flew += seconds) >= OwnNumbers.FliesFirst)
        {
            if (called) Circles(body.Attitude);
            else Go(OwnPhase.Boards);
        }
        if (Phase == OwnPhase.Boards) Boards();
        if (Phase == OwnPhase.Dives)
        {
            InTheDive(passes, seconds, at, body);
            return;
        }
        if (_feet is not null)
        {
            ByHerself(passes, seconds, at, body);
            return;
        }
        if (Phase == OwnPhase.Goes && _in >= OwnNumbers.LeavesFor)
        {
            Finish();
            return;
        }

        var (wish, can) = (s_glides, false);
        var high = Phase == OwnPhase.Flies ? Under(body, at) : null;
        if (Phase == OwnPhase.Flies)
        {
            _way.FlightFactor = CareNow.Flight;
            var input = Keys();
            var keys = _reins.Read(input, passes, host.Dodges(Rider), AirReins.KeysFor(host.Rules.BarrelRoll));
            if (keys.LetsGo) Ends(OwnEnd.LetGo);
            else
            {
                // On the way down already it asks for the same once more, and never for the opposite: that is what Jump and Shift+W are for.
                var land = keys.Lands || _getsOff;
                if (land && _down is not { Asked: true }) WantsDown(keys.Wish, high);
                else if (_down is not { Asked: true } goes) IsFlownDown(keys.Wish, passes, at, high);
                else if (!_reins.IsLate && goes.TakesBack(keys.Wish) is { } key) FliesOn(key);
                if (WatchesDive(keys.Wish, input, land, passes, at, high, body))
                {
                    InTheDive(passes, seconds, at, body, readKeys: false);
                    return;
                }
                _turnsOff = _down is { Asked: true } && OwnDown.Steers(keys.Wish);
                var sets = _down is { Asked: true };
                wish = sets ? _down!.Goes(keys.Wish, high, _way.Speed) : AutoPullingOut ? keys.Wish with { Pitch = Math.Max(keys.Wish.Pitch, OwnNumbers.Air.LookFor(_diveLevel ? 0 : 35)) } : keys.Wish;
                if (_charge.Aims || _looks.Lights) _flownAt = Math.Max(_flownAt, _clock + OwnNumbers.FlownAfterFire);
                // On her way to the ground none at all, nor while she rolls or gusts: then her head or wings are needed for that.
                can = !sets && _way.Rolls == 0 && !_looks.Gusting && HasFire;
            }
        }
        if (Phase == OwnPhase.Goes) wish = s_leaves;
        _charge.Step(passes, can);
        _aiming.Reaches = _charge.Reaches;
        var look = wish;
        wish = _aiming.Flies(seconds, wish, _charge.Aims, _way);
        Views();

        var rules = host.Rules;
        (_way.Toll, _way.Bar, _way.Opens, _way.Late, _way.Still) = (OwnNumbers.TollOf(rules.FlightStamina), _wind.Share, _looks.Opens, _looks.Late, _looks.Rests);
        // By herself she keeps off the ground. Her rider flies her wherever they want, and into it; but not while they only hold forward low over it.
        var theirs = Phase == OwnPhase.Flies && !_aiming.On && _down is not { Asked: true } && !AutoPullingOut;
        double? over = theirs ? null : OverGround(body, at, AutoPullingOut ? (_divePullHeight ?? high) : null);
        _way.Skims = theirs ? Skims(look, high, body, at) : null;
        if (Phase != OwnPhase.Flies) _way.FlightFactor = 1;
        var order = _way.Step(seconds, wish, Phase == OwnPhase.Goes || !_wind.Spent, over, out var effort, Touches(body, seconds));
        (_ordered, _attitude) = (order.Velocity, order.Attitude);
        host.Fly(_body, order);
        // Check this step's hover after steering. A key cannot follow her out of the hover.
        if (Phase == OwnPhase.Flies) AsksInAir(Off(body.Feet), (float)_way.Heading);
        if (_looks.Gusting && !CanHoverGustState) StopBlow();
        var began = _looks.Step(_looks.Gusting ? passes : seconds, _way, _charge.Charges ? _charge.Held : null, _charge.Fires);
        Gathers();
        if (Phase == OwnPhase.Flies) Pushes(seconds, began, order, body.Feet, high, look);
        StepBlows(passes, Off(body.Feet), (float)_way.Heading);
        Burns(seconds, at, order.Attitude, look);
        if (_looks.Burns) effort += new AirEffort(seconds * rules.GallopSeconds / OwnNumbers.FireLasts, 0, false);
        _wind.Fly(seconds, effort, Breathing(rules), _way.Toll.Back);

        if (_looks.Pushes) host.Sounds(_body, DragonKinds.Beat);
        (double Head, double Climb)? points = _looks.Aims ? OwnHead.Numbers(_poses.Side, _poses.Height) : null;
        _lean.Step(seconds, _way.LeanAsked, order.Bank, _way.LeanRolls, points?.Head, _looks.Whipping);
        _head = _lean.Head;
        // Before she burns, and after it, her head is wherever the turn she flies has it.
        if (points is null) _poses = (OwnHead.SideMost * _head, OwnHead.Rests);
        var (turn, climb) = _looks.Numbers(seconds, order, _way, _lean.Turn, points?.Climb);
        host.Show(_body, new(order, _looks.Clip, began, turn, climb, Serves ? DragonStep.Tail(_lean.Tail) : 0, [], []) { Jerks = DragonStep.Turned(_head) });
        if (_down is not null) LooksForRoom(passes, at, order.Attitude, high);
        _hint = Hints(high);
        if (_hint != OwnLanding.None || _down is not null) Things.Step(_clock, at, (float)_way.Heading);
        if (Phase == OwnPhase.Flies) Sits(_sits.Step(seconds, _looks, _way, began, order.Bank, host.Armed(Rider), _feel.Moments.Low));
        Tell();
    }

    // ---------------------------------------------------------------------------------------------------- the way on and off

    /// <summary>Her body, asked for once.</summary>
    private bool IsThere()
    {
        if (_making is null)
        {
            var (spot, looksTo) = called ? OutOfSight() : (home, yawDegrees);
            var high = called ? OwnNumbers.CallsHigh : OwnNumbers.ComesAt;
            var ground = host.Ground(spot with { Y = home.Y + high }) is { } land ? Math.Max(land, home.Y) : home.Y;
            _making = host.Make(looks, spot with { Y = ground + high }, looksTo);
        }
        if (!_making.IsCompleted)
        {
            // One that comes too late is taken away as soon as it is there.
            if (Serves && _in > OwnNumbers.ComesMost) Ends(OwnEnd.NeverCame);
            return false;
        }
        _body = _making.IsCompletedSuccessfully ? _making.Result : EntityId.None;
        if (_body.IsNone || !Serves)
        {
            if (Serves) Ends(OwnEnd.NeverCame);
            Finish();
            return false;
        }
        host.Tames(_body);
        if (_size != 1) host.Sizes(_body, _size, null);
        _in = 0;
        return true;
    }

    /// <summary>Her armour is what her owner's character says, also for a body that was just made, after a restart, and when it is changed while she is out. (Who joins later is told by Kiln.)
    /// There is one, on the dragon that is theirs. A borrowed one (an admin's, to try her out) wears the same, of whichever colour she is: bare, she would look as if it were lost.</summary>
    private void Dresses(double passes)
    {
        if ((_armorIn -= passes) > 0) return;
        _armorIn = LooksAtArmor;
        if (host.StallOf(Rider) is { } stall) _armor = stall.Chosen?.Armor;
        if (_armor != _drawn && host.Dresses(_body, looks, _armor)) _drawn = _armor;
    }

    /// <summary>
    /// "Under the night sky": with her armour on, from dusk to dawn (<see cref="Breathing"/>). Her rider is shown it as a horse's is shown the power
    /// of its armour (<see cref="ArmorPowers"/>): a short status, renewed while they sit and it holds, that ends by itself some seconds after.
    /// </summary>
    private void Shines(double passes)
    {
        // What she wears was looked at just now (Dresses); the server's setting for armour powers counts for hers too.
        _starlit = _armor == DragonArmor.Key && host.Rules.ArmorPowers && host.IsNight;
        if (!_starlit || !_asked || !Carries || _seat.Status != RideStatus.Active) _shinesIn = 0;
        else if ((_shinesIn -= passes) <= 0)
        {
            _shinesIn = ArmorPowers.Renews;
            host.Shines(Rider, ArmorPowers.Lasts);
        }
    }

    /// <summary>What the server lets her do: under the night sky her breath comes back quicker, in the air and on the ground.</summary>
    private WindRules Breathing(HorseRules rules)
    {
        var usual = WindRules.Of(rules);
        var care = CareNow;
        if (!care.IsNeutral) usual = usual with { Lasts = usual.Lasts * care.Stamina, Returns = usual.Returns / care.Recovery };
        return _starlit ? usual with { Returns = usual.Returns / DragonArmor.Quicker } : usual;
    }

    private void Boards()
    {
        if (!_given)
        {
            (_given, _learns) = (true, null);
            host.Begins(Rider, _body);
        }
        if (!_asked)
        {
            if (host.Board(_body, Rider, _ordered) is not { } seat)
            {
                if (_in > OwnNumbers.BoardsMost) NoSeat();
                return;
            }
            (_seat, _asked, _in) = (seat, true, 0);
            if (seat.Status is not (RideStatus.Boarding or RideStatus.Active))
            {
                Reason = seat.Reason;
                NoSeat();
                return;
            }
        }
        if (_seat.Lease is { Value: not 0 } lease) host.Steers(_body, lease);
        if (_seat.Status == RideStatus.Active)
        {
            _reins.Take(Keys(), host.Dodges(Rider));
            Go(Phase == OwnPhase.Climbs ? OwnPhase.Stands : OwnPhase.Flies);
            TellWaits();
        }
        else if (_in > OwnNumbers.BoardsMost) NoSeat();
    }

    private PlayerInputSample Keys() => _button.Of(host.Keys(Rider));

    /// <summary>They didn't get on her: from the ground they try again, up there she goes.</summary>
    private void NoSeat()
    {
        if (Phase == OwnPhase.Climbs) IsAlone(true);
        else Ends(OwnEnd.NeverSat);
    }

    /// <summary>How it ends when her body is lost now.</summary>
    private OwnEnd Without => Phase switch { OwnPhase.Comes => OwnEnd.NeverCame, OwnPhase.Boards => OwnEnd.NeverSat, _ => OwnEnd.Broken };

    private void Go(OwnPhase phase) => (Phase, _in) = (phase, 0);

    /// <summary>Her rider is off, and she goes by herself.</summary>
    private void Ends(OwnEnd how)
    {
        _lowDrink.Reset();
        StopBeside();
        StopBlow();
        var rescue = _dive is { Kind: OwnDiveKind.Crater, Struck: true } hole ? hole : null;
        CancelDive();
        Offers(false);
        Gives($"{how}");
        if (_asked && _seat.Status is RideStatus.Boarding or RideStatus.Active) LetsGo();
        if (rescue is not null && Reason is not (RideReason.Disconnected or RideReason.OwnerUnloaded))
            SaveFromHole(rescue);
        // They were taken up for nothing.
        if (how == OwnEnd.NeverSat && _given) host.Put(Rider, home);
        (End, _asked) = (how, false);
        _charge.Forgets();
        if (!_body.IsNone) host.Steers(_body, null);
        if (_given) host.Ended(Rider);
        _given = false;
        Go(OwnPhase.Goes);
        Tell();
        host.Say($"a flight on one's own dragon: {how}{(Reason == RideReason.None ? "" : $" ({Reason})")} after {_clock:0} s, {_wind.Share:0.00} of her breath left");
    }

    private void Finish()
    {
        if (Over) return;
        _lowDrink.Reset();
        StopBeside();
        StopBlow();
        CancelDive();
        Offers(false);
        IsOff(true);
        if (_jet) host.Breathes(_body, null);
        _jet = false;
        _looks.Shuts();
        Gathers(0);
        Unsays();
        if (!_body.IsNone) host.Remove(_body);
        Phase = OwnPhase.Over;
    }

    // ------------------------------------------------------------------------------------------------------- her way and fire

    /// <summary>The air below her feet: here, or where she will be in a moment, whichever is less.</summary>
    /// <param name="level">Metres of air over the ground or the water below her: then it is told as if she sank no farther until then. Null: as she goes, and over the bed of a lake.</param>
    private double? OverGround(in DragonBody body, Vector3 at, double? level = null)
    {
        var here = level ?? body.OverGround;
        // One that climbs slowly over a mountain looks as far as one that glides.
        var goes = level is not null && _ordered.Y < 0 ? _ordered with { Y = 0 } : _ordered;
        var ahead = at + goes * (float)(OwnNumbers.LooksAhead * Math.Max(1, OwnNumbers.Glides / Math.Max(_ordered.Length(), OwnNumbers.Stands)));
        // From above: a hillside before her is higher than she is. Under a roof of rock that would be the top of the mountain.
        var from = ahead with { Y = ahead.Y + (float)OwnNumbers.LooksFrom };
        if (Phase == OwnPhase.Flies && ((IOwnFireWorld)this).Meets(at, from) is { At: not null }) from.Y = ahead.Y + (float)OwnNumbers.AimLooksFrom;
        if (((IOwnFireWorld)this).Ground(from) is not { } ground)
        {
            _way!.LandRises = 0;
            return here;
        }
        // A lake is level, whatever its bed does under it.
        if (level is not null && _level is { } lake) ground = Math.Max(ground, lake);
        var there = ahead.Y - Turns.Y - ground;
        _way!.LandRises = here is { } air ? Math.Atan2(ground - (at.Y - Turns.Y - air), Math.Max(1, DragonPrey.Flat(ahead - at))) * 180 / Math.PI : 0;
        return here is { } now ? Math.Min(now, there) : there;
    }

    /// <summary>What she touched since the last step. Water bears her up as the ground does, and takes a blow more softly.</summary>
    private AirMet? Touches(in DragonBody body, double seconds)
    {
        _touch.Passes(seconds);
        if (_touch.Hears(body.Met) is { } met) return met;
        // Only when there is a bed near enough below her that water over it could reach her.
        if (_ordered.Y > 1 || body.OverGround > OwnNumbers.DeepestWater) return null;
        return host.WaterOver(body.Feet) > OwnNumbers.BellyOver * _size ? new AirMet(Vector3.UnitY, Math.Max(0, -_ordered.Y) * OwnNumbers.WaterSoftens, false, "Water") : null;
    }

    /// <summary>What of her flight her rider feels: their view and they themselves go by it.</summary>
    private readonly OwnFeel _feel = new();

    /// <summary>What goes through her rider's view in this step, and what she stirs up below her.</summary>
    /// <param name="over">Metres of air under her feet, down to the land or to the lake over it.</param>
    private void Pushes(double seconds, bool began, in DragonOrder order, WorldPosition feet, double? over, in AirWish look)
    {
        var way = _way!;
        _feel.Step(seconds, new(OwnAirClips.Of(_looks.Clip.Name), _looks.At, way.Speed, way.LiesUp, order.Bank, way.Holds, over ?? double.PositiveInfinity), began,
            look.Yaw is null ? 0 : look.Pitch - Math.Asin(Math.Clamp(Vector3.Transform(Vector3.UnitZ, order.Attitude).Y, -1, 1)) * 180 / Math.PI);
        // The moment her boost is felt is the one in which its star shoots.
        _boosted |= _feel.Moments.Boost;
        host.Sweeps(_body, new(seconds, feet, order.Attitude, order.Velocity, over, _size, _feel.Moments, _feel.Moments.Clear));
        Feels();
        if (_aiming!.On) return;
        if (way.Brushes > 0) host.Pushes(Rider, AirPush.Hits, 0, 0.25 * way.Brushes / OwnNumbers.StrikesFrom);
        if (way.Struck > 0) host.Pushes(Rider, AirPush.Hits, 0, 0.35 + 0.65 * Math.Clamp((way.Struck - OwnNumbers.StrikesFrom) / (OwnNumbers.StrikesFull - OwnNumbers.StrikesFrom), 0, 1));
    }

    /// <summary>Their view stands still while they aim her fire: what they aim at is in the middle of it.</summary>
    private void Feels()
    {
        if (_aiming!.On)
        {
            _feel.Unsaid();
            return;
        }
        foreach (var (push, share) in _feel.Pushes) host.Pushes(Rider, push, 0, share);
        if (_feel.Hangs is { } hangs) host.Hangs(Rider, hangs);
        if (_feel.Knock is var (side, up)) host.Knocks(Rider, side, up);
    }

    /// <summary>Something she can't fly through: she was told to go and didn't get far.</summary>
    private void LooksForWalls(Vector3 at, double seconds)
    {
        if (_last is { } before) (_should, _did, _since) = (_should + _ordered.Length() * seconds, _did + (at - before).Length(), _since + seconds);
        _last = at;
        if (_since < OwnNumbers.StuckFor) return;
        // One that somebody flies hears what she touches (<see cref="OwnWay"/>), and goes on along it.
        if (Phase == OwnPhase.Goes && _should > 0.1 * OwnNumbers.Glides && _did < OwnNumbers.StuckShare * _should) _way!.Bumps(_did / _since);
        (_should, _did, _since) = (0, 0, 0);
    }

    private OwnMark _mark;

    /// <summary>Their view goes over to the fire, and back.</summary>
    private void Views()
    {
        if (!_aiming!.On) _mark = OwnMark.None;
        if (_aiming.On == _aims || !_given) return;
        host.Aims(Rider, _aims = _aiming.On);
    }

    /// <summary>What everybody sees of a fire that is held back: that it gathers, and how it ends.</summary>
    private void Gathers(double? heldOverride = null)
    {
        var held = heldOverride ?? _charge.Held;
        if (!_looks.Holds)
        {
            if (_gathers is not null) host.Holds(_body, _looks.Lights ? DragonPhase.Now : DragonPhase.Over, held);
            _gathers = null;
            return;
        }
        var ready = held >= DragonCharge.Ready;
        // They hear from her what they see: that is enough, light it whenever you like.
        if (ready && _gathers is not { Ready: true }) host.Sounds(_body, DragonKinds.Growl);
        if (_gathers is not { } last || _clock - last.At >= AgainEvery)
        {
            host.Holds(_body, DragonPhase.Sign, held);
            _gathers = (held, _clock, ready);
        }
        else _gathers = last with { Ready = ready };
    }

    /// <summary>Where her head points her fire, or would now, in her own axes.</summary>
    private (double Side, double Height) _poses = (0, OwnHead.Rests);

    private void Burns(double seconds, Vector3 at, Quaternion attitude, in AirWish look)
    {
        _been.Goes(_clock, at, OwnCamera.AimsRound(at, attitude, _size));
        if (_late.Asks(_clock)) _late.Told(host.Late(Rider));
        _late.Step(seconds, _aiming!.On);
        if (!_looks.Lights && !_aiming.On && _fire!.Out)
        {
            if (_jet) host.Breathes(_body, null);
            _jet = false;
            return;
        }
        List<OwnFoe> foes = [];
        foreach (var (entity, place, kind) in host.Foes(_body, World(at), OwnNumbers.FoesWithin)) foes.Add(new(entity, Off(place), kind));
        var clip = _looks.Aims ? _looks.Clip : (_feet is null ? null : (_looks.Set.OnFeet(_feet.Clip) ?? _looks.Set.OnFeet(OwnGround.Stand))?.Clip) ?? _looks.Set.Fire(OwnLook.Glide).Clip;
        var mouth = at + Vector3.Transform(OwnHead.Mouth(clip.Name, _feet is null ? _lean.Turn : OwnClipSet.Walks(clip) ? Math.Clamp(_feet.Turn, -1, 1) : 0, _poses.Side, _poses.Height) * _size, attitude);
        // Where nobody knows where they look it goes the way her head has.
        var looks = OwnAiming.Of(look.Yaw ?? _way!.Heading, look.Pitch);
        // What is in the middle of their picture was there when they saw it, and she was somewhere else then.
        var (from, pivot) = _been.Ago(_aiming.On ? _late.Seconds : 0);
        // Under a roof that point is in the rock: their look begins below it.
        if (_aiming.On && ((IOwnFireWorld)this).Meets(from, pivot).At is { } roof) pivot = from + (roof - from) * 0.9f;
        _aiming.Step(seconds, looks, pivot, mouth, attitude, _poses, foes, !_looks.Aims);
        if (_looks.Aims && _aiming.On) _poses = _aiming.Poses;
        var jet = Vector3.Normalize(Vector3.Transform(OwnHead.Way(_poses.Side, _poses.Height), attitude));
        if (_feet is not null && (_looks.Holds || _looks.Burns)) mouth = Before(at, attitude, mouth);
        var strength = CareNow.Strength;
        foreach (var burn in _fire!.Step(seconds, _looks.Burns, mouth, jet, foes, _aiming.Marked, _charge.Reaches, _charge.Hot * strength)) host.Burn(Rider, burn);
        foreach (var lit in _fire.Lit) host.Lights(_body, World(lit.At), lit.Yaw);
        if (_fire.Lands is { } lands) host.Strikes(_body, Rider, new(World(lands), jet, (lands - mouth).Length(), _fire.Struck, seconds) { Spares = IsUnderHer(lands) });
        // While it gathers they see already whether it would get there: her neck may not reach round so far yet, or a hill may be before her mouth that isn't before their eyes.
        var (end, first) = (mouth + jet * (float)_charge.Reaches, (Vector3?)null);
        // While it burns it is where it comes down; until it has got there, it is on its way to the same place.
        if (_looks.Holds || _looks.Burns && _fire.Lands is null) first = ((IOwnFireWorld)this).Meets(mouth, end).At;
        _mark = _looks.Burns ? _aiming.Shows(mouth, _fire.Meets)
            : _looks.Holds ? _aiming.Shows(mouth, first is { } meets ? (meets - mouth).Length() : null)
            : _aiming.Mark;
        if (_looks.Holds || _looks.Burns) host.Expects(Rider, World(first ?? _fire.Lands ?? end));
        if (_looks.Lights || _jet) host.Breathes(_body, _looks.Lights ? new OwnBreath(_looks.Burns, World(mouth), jet, _fire.Meets, (float)_charge.Reaches) : null);
        _jet = _looks.Lights;
    }

    double? IOwnFireWorld.Ground(Vector3 place) => host.Ground(World(place)) is { } ground ? ground - home.Y : null;
    bool? IOwnFireWorld.Clear(Vector3 from, Vector3 to) => host.Clear(World(from), World(to));
    bool IOwnFireWorld.AtBase(Vector3 place) => host.AtBase(World(place));
    (bool Known, Vector3? At) IOwnFireWorld.Meets(Vector3 from, Vector3 to) => host.Meets(World(from), World(to)) is var (known, there) ? (known, there is { } place ? Off(place) : null) : default;

    // ----------------------------------------------------------------------------------------------------- what is seen of it

    private void Sits((RidePose Pose, bool Again) shows)
    {
        if (shows == _pose) return;
        _pose = shows;
        host.Pose(Rider, shows.Pose, shows.Again);
    }

    /// <summary>One of their first flights; null: not asked yet since they got on.</summary>
    private bool? _learns;

    private void Tell()
    {
        var shows = Phase switch { OwnPhase.Flies or OwnPhase.Lands or OwnPhase.Dives => OwnDragonShows.Flies, OwnPhase.Stands or OwnPhase.GetsOff => OwnDragonShows.Stands, _ => OwnDragonShows.Nothing };
        var needs = shows != OwnDragonShows.Nothing && _careSnap is { } snap ? HorseHudMessage.PackNeeds(snap(), host.Rules.Care) : (byte)0;
        var view = shows == OwnDragonShows.Nothing ? OwnDragonView.Nothing
            : new OwnDragonView { Phase = shows, Stamina = HorseHudMessage.Pack(_wind.Share), Spent = _wind.Spent, Burns = _looks.Burns, Charges = _looks.Holds, Mark = _mark, Landing = _hint, Learns = _learns ??= Borrowed || host.Learns(Rider), Moves = AvailableMoves, NeedFlags = needs };
        // Their game waits since the command: once she goes it has to hear, one time, that it waits for nothing.
        var again = view.Shows ? _clock - _saidAt >= AgainEvery : Phase == OwnPhase.Goes && !_bye;
        if (Phase is OwnPhase.Comes or OwnPhase.Boards or OwnPhase.Climbs || view == _said && !again) return;
        _bye = Phase == OwnPhase.Goes;
        (_said, _saidAt) = (view, _clock);
        host.Tell(Rider, view);
    }

    private Vector3 Off(WorldPosition at) => new((float)(at.X - home.X), (float)(at.Y - home.Y), (float)(at.Z - home.Z));
    private WorldPosition World(Vector3 off) => new(home.X + off.X, home.Y + off.Y, home.Z + off.Z);
}

/// <summary>The engine tells what a body touched last until it touches something else: here each touch counts once, and the first moments of a flight, which are the engine's own, for nothing.</summary>
internal sealed class OwnTouch
{
    private const double Settles = 0.5;
    private double _flew;
    private ulong? _step;

    internal void Passes(double seconds) => _flew += seconds;

    internal AirMet? Hears(AirMet? told)
    {
        if (told is not { } met || met.Step == _step) return null;
        _step = met.Step;
        return _flew < Settles ? null : met;
    }
}
