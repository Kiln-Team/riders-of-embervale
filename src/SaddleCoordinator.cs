// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal interface IGaitDriverHandle
{
    uint? RequestedState { get; }
    double? MeasuredSpeed { get; }
    string? Reason { get; }
    void Stop();
}

internal interface IPlayerInputReader
{
    PlayerInputSample Read();
}

internal interface ISaddleHost
{
    bool IsTickThread { get; }
    HorseRules Rules { get; }
    /// <summary>Whether players can ride on this server; <paramref name="why"/> is for the log.</summary>
    bool RidingAvailable(out string why);
    /// <summary>What a seat needs and did not start with this game or server, for the log; null: nothing (<see cref="SeatParts"/>).</summary>
    string? MissingForSeats();
    AttachmentEntity? CaptureEndpoint(EntityId id);
    /// <summary>The prompt on the horse: our own word, or with <paramref name="text"/> null the game's own "Sit".</summary>
    /// <param name="within">From how far it is offered (<see cref="Prompts.RangeFor"/>).</param>
    bool TryAddOffer(EntityId horse, string? text, Action<OfferAccepted> accept, double within, out string? reason);
    void RemoveOffer(EntityId horse);
    /// <summary>The prompt's word. A prompt has one text for all who see it, so it is in the owner's language.</summary>
    string PromptFor(CharacterKey owner, string key);
    /// <summary>Which animal the next prompt is on, what it is for and for whom: so it is known from where somebody has it (<see cref="Hand"/>), and what a press from too far is told is in its words.</summary>
    /// <param name="key">The line of the prompt, before the animal's own words.</param>
    /// <param name="reader">The only one who has it; none: whoever is near enough.</param>
    /// <param name="plays">As in <see cref="IWildHost.Offer"/>.</param>
    void Speaks(EntityId horse, Mount mount, string key, EntityId reader, bool plays = false) { }
    CharacterKey? PlayerCharacterOf(EntityId player);
    EntityId PlayerOf(CharacterKey character);
    bool IsHorseDead(EntityId horse);
    EntityTransform? TransformOf(EntityId entity);
    RideSnapshot Board(RideSeat seat, EntityId player);
    RideSnapshot InspectRide(RideSessionId id);
    RideSnapshot EndRide(RideSessionId id);
    /// <summary>Ends a ride in the air, now: the rider falls without harm and can glide.</summary>
    RideSnapshot LetGo(RideSessionId id);
    /// <summary>Flying; null where Kiln can't let players fly on a creature.</summary>
    IFlightHost? Air { get; }
    /// <summary>Diving; null where Kiln can't fly a ridden creature.</summary>
    IDiveHost? Depths => null;
    /// <summary>Spray on the water, for everybody near.</summary>
    void Spray(AirEffect effect, WorldPosition at, double yawDegrees, double size, double count) { }
    IPlayerInputReader? CaptureInput(EntityId rider);
    bool CanReadMovement(EntityId rider);
    bool DodgeHeld(EntityId rider);
    /// <summary>Keeps the rider's own roll from starting; null when this server can't.</summary>
    IDisposable? HoldDodge(EntityId rider);
    bool JumpAvailable { get; }
    IGaitDriverHandle? StartGaits(RideSnapshot ride, string creature);
    /// <param name="ride">The ride.</param>
    /// <param name="climb">The clip that takes the rider into the saddle, or null when they sit already.</param>
    /// <param name="seconds">How long that takes.</param>
    /// <param name="cameraBlocked">Another ride of this player still has the camera.</param>
    ISaddleView CreateView(RideSnapshot ride, Mount mount, string? climb, double seconds, bool cameraBlocked, bool bare = false);

    // Getting on and off.
    /// <summary>Whether a rider's place on the horse can be moved here. Without it they get straight into the saddle.</summary>
    bool CanMoveRiders { get; }
    MoveAnswer MoveRider(RideSnapshot ride, AttachmentOffset to);
    /// <summary>Tells the players near which way this rider goes from now on: their own games draw it.</summary>
    void ShowWay(RideSnapshot ride, IPlaceWay way);
    /// <summary>The ridden horse stands for this step, whatever its rider's keys say. False when it goes on.</summary>
    bool HoldStill(EntityId horse);
    /// <summary>The ridden horse goes by this order for this step. False when it goes on as Kiln's seat steers it.</summary>
    bool Drive(in HorseBody horse, in HandlingOrder order);
    /// <summary>What a fight of its own has left on its body is taken off (<see cref="FightsHold"/>). True when there was something.</summary>
    bool Loosens(EntityId horse) => false;
    /// <summary>What the game says of its body right now, for the log.</summary>
    string Says(EntityId horse) => "";
    /// <summary>Nobody steers it any more: its body is as it was before.</summary>
    void FreeReins(EntityId horse);
    /// <summary>It floats and nobody rides it: from now on, until <see cref="FreeReins"/>, it goes no faster than a horse swims.</summary>
    void SwimsAlone(in HorseBody horse);
    RiderStance StanceOf(EntityId rider);
    /// <summary>What the ridden horse's body shows from now on, until <see cref="FreeReins"/>. False when it keeps to the gaits of <see cref="StartGaits"/>.</summary>
    bool Show(EntityId horse, Legs legs);
    /// <summary>The same for a look that isn't one of its legs, by its state's own id: a stroke of an animal that is at home in the water, a part of a great leap.</summary>
    bool Show(EntityId horse, uint state);
    /// <summary>A fall that <paramref name="harmless"/> says yes to, by who fell and how many metres, does no harm from now on, until the answer is
    /// disposed of. Null where this server can't.</summary>
    IDisposable? HushFalls(Func<EntityId, double, bool> harmless) => null;
    /// <summary>A move of one of the mount keys is there again in so many seconds: for the rider's own screen.</summary>
    void TellWait(EntityId rider, int slot, double seconds) { }
    /// <summary>It gathers itself for a leap, or that is over (<paramref name="seconds"/> 0): for the rider's own screen (<see cref="MountCharge"/>).</summary>
    void TellCharge(EntityId rider, double share, double most, double seconds) { }
    /// <summary>What everybody near it hears of the animal's body now.</summary>
    void Heard(Call call, EntityId horse) { }
    /// <summary>How the ridden horse leans and bends into its turn: -1 as far to the left as it can at its speed, 1 to the right.</summary>
    /// <param name="brakes">Metres per second that it brakes from out of its leaps, and whether it gathers itself for one (<see cref="Leaping.Lands"/>); of one that stores heat, how the pose lies that is laid over
    /// what it shows (<see cref="HeatPoses"/>); null for one that does none of it.</param>
    /// <param name="gait">The number for its gait (<see cref="Goes"/>); null for one without.</param>
    void Bend(EntityId horse, double bend, double? brakes = null, double? gait = null, double? slope = null);
    /// <summary>The same for one that crawls: how much its toes hold it, 0 to 1, and how its body lies on the rock.</summary>
    void Crawls(EntityId horse, double bend, double lies, double? gait, double grip, in CrawlBends bends) => Bend(horse, bend, lies, gait, grip);
    /// <summary>Nobody bends it any more: it stands straight, with its tail so far up the rock behind it (<see cref="WallTails"/>).</summary>
    void Straightens(EntityId horse, double tail);
    WallTails Tails { get; }
    /// <summary>Its graph gets the numbers it is told with <see cref="Bend"/>.</summary>
    bool Mixes { get; }
    /// <summary>Whether nothing carries the horse right now, as the game itself sees it. Null when it doesn't say.</summary>
    bool? InAir(EntityId horse);
    /// <summary>Whether the horse floats: no hoof reaches the ground.</summary>
    bool Swims(EntityId horse);
    /// <summary>Metres of water over a place, 0 where it is dry; null when the world can't say it right now.</summary>
    double? Depth(WorldPosition feet);
    /// <summary>Whether fast cached voxel cell ground queries are available on this host.</summary>
    bool CanSenseGround => false;
    /// <summary>Ground height from loaded voxel cells (zero ray budget); null when unavailable.</summary>
    GroundHeightReading? GroundUnder(WorldPosition from, double down) => null;
    /// <summary>Last step upright collider sweep contact (catches props unseen by voxel cells); null when unavailable.</summary>
    (bool Hit, Vector3 Normal)? SpheroidHit(EntityId horse) => null;
    /// <summary>Whether it has tar under its feet.</summary>
    bool OnTar(EntityId horse, TarBath bath) => false;
    /// <summary>Whether this ground is tar.</summary>
    bool InTar(WorldPosition ground) => false;
    /// <summary>The same for a question that a wrong "no" spoils: what the game is still loading is Later.</summary>
    Probe AwaitsTar(WorldPosition ground) => InTar(ground) ? Probe.Yes : Probe.No;
    /// <summary>The share of its pace that the ground it goes on leaves it (<see cref="HandlingStep.Leaves"/>).</summary>
    double PaceLeft(EntityId horse) => 1;
    /// <summary>Deep snow or mud currently on this body together with the game's live speed share from the same step; share is null when unreadable.</summary>
    (SoftGround Ground, double? Share) SoftGroundOf(EntityId horse) => default;
    /// <summary>What the wind of a dragon's storm adds to its speed where it is, if it goes like that by itself. Zero: none blows.</summary>
    Vector3 Blown(EntityId horse, Vector3 goes) => default;
    /// <summary>How deep the game has sunk it into the ground it stands on, in metres.</summary>
    double SunkBy(EntityId horse) => 0;
    /// <summary>So deep it lies in the tar in this step.</summary>
    void LiesIn(EntityId horse, double depth) { }
    /// <summary>What the tar does to whoever is in it doesn't come to them, until it is disposed of and so many seconds more. Null: it can't be kept off them now.</summary>
    IDisposable? KeepsTarOff(EntityId rider, TarBath bath, double after) => null;
    /// <summary>Tar is water to this animal until it is disposed of: nothing in it hurts it or holds it back. Null: not now.</summary>
    IDisposable? SwimsInTar(EntityId animal, TarBath bath) => null;
    /// <summary>It turns in the tar as fast as on land until it is disposed of, and nothing else changes for it. Null: somebody sees to it already.</summary>
    IDisposable? TurnsInTar(EntityId animal, TarBath bath) => null;
    /// <summary>Another step of the server.</summary>
    void Passes() { }
    /// <summary>Whether riders' bodies can show this clip.</summary>
    bool CanShow(string clip);
    /// <summary>Whether the player's keys move them right now.</summary>
    bool Walks(EntityId player);
    /// <summary>Keeps the player where they are; null when this server can't.</summary>
    IDisposable? HoldWalk(EntityId player);
    (Probe Found, WorldPosition At) Ground(WorldPosition from, double down);
    /// <inheritdoc cref="IWildHost.Awaits"/>
    (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => Ground(from, down);
    Probe Clear(WorldPosition from, WorldPosition to);
    /// <summary>The same for who can wait: what Kiln still loads is Later, not "something in the way".</summary>
    Probe AwaitsClear(WorldPosition from, WorldPosition to) => Clear(from, to);
    /// <inheritdoc cref="IWildHost.FromAbove"/>
    (Probe Found, WorldPosition At) FromAbove(WorldPosition from, double down) => Ground(from, down);
    /// <inheritdoc cref="IWildHost.ClearAbove"/>
    Probe ClearAbove(WorldPosition from, WorldPosition to) => Clear(from, to);
    bool DeepWater(WorldPosition at);
    /// <summary>Whether a player's body has the place to itself: No where something of the world stands on it.</summary>
    /// <param name="from">Where their feet come down.</param>
    /// <param name="to">Where they stand in the end.</param>
    /// <param name="horse">Their horse: that one is no obstacle.</param>
    /// <param name="rider">Nor are they themselves.</param>
    Probe NothingStands(WorldPosition from, WorldPosition to, EntityId horse, EntityId rider);
    /// <summary>What reaches into that box and can be bumped into, each shape for itself, over some steps: trees, rocks and houses, which no look from one place to another sees.</summary>
    IHuntLook Around(WorldPosition min, WorldPosition max);
    IBlowHost Blows { get; }
    IHeatHost? Fire => null;
    /// <summary>This share of its whole health is gone, in the tar, in a crash or by a dragon, and that is nobody's hit.</summary>
    void Loses(EntityId body, double share);
    /// <summary>Something great shoves a mount that nobody rides: it takes orders for that until it is thrown away. Null: not here.</summary>
    IShovedBody? Shoved(EntityId horse) => null;
    void Tell(EntityId player, StableReply line);
    void Info(string message);
    void Warn(string message);
}

/// <summary>
/// Every horse's saddle: the prompt, who may sit up, and the rides. Kiln's ride seat drives the horse and carries the player; a ride here
/// is what the mod adds to it (<see cref="Ride"/>). Whatever ends a ride, a call, the crouch key, a fall, a disconnect, the end of the
/// world, all of it goes with it in the same step.
/// </summary>
internal sealed partial class SaddleCoordinator
{
    private readonly ISaddleHost _host;
    private readonly SaddleCombatEngine _combat;
    private readonly Logger _log;
    private readonly Dictionary<RideSessionId, Ride> _rides = [];
    private readonly List<ISaddleView> _draining = [];
    private readonly List<SaddleRequest> _asking = [];
    private readonly List<(EntityId Player, EntityId Horse, Func<bool> IsCurrent)> _onceMore = [];
    /// <summary>Seats of rides that broke off while Kiln could not detach them yet (for instance during a move of the rider): ended again until Kiln says they are over.</summary>
    private readonly List<(RideSessionId Id, bool InPlace)> _leaving = [];
    private readonly Dictionary<EntityId, HorseBody> _horses = [];
    private readonly HashSet<EntityId> _prompts = [];
    /// <summary>Steps between two looks at which horses float.</summary>
    internal const int FloatsEvery = 8;
    /// <summary>So many looks in a row a horse has to stand until it is out of the water: at the edge of the deep the game says one thing and the other by turns.</summary>
    internal const int StandsAfter = 4;
    /// <summary>The horses that float, each with the looks since the game last said so. Nobody climbs one from there, so they have no prompt, but for one that is at home in the water.</summary>
    private readonly Dictionary<EntityId, int> _afloat = [];
    private bool _saidWhy;
    /// <summary>Whatever keeps the falls of animals that leap from hurting.</summary>
    private IDisposable? _falls;
    /// <summary>Riders whose ride ended high up on a leap: their one fall counts as their animal's. And who lost one with wings under them (null): theirs does no harm.</summary>
    private readonly Dictionary<EntityId, (Leaps? Leaps, double Until)> _dropped = [];
    private double _clock;
    /// <summary>The waits of each animal's key moves.</summary>
    private readonly Dictionary<EntityId, MoveWaits> _waits = [];
    /// <summary>What mounts' moves left on enemies: held, poisoned.</summary>
    private Ails? _ails;
    private EmberTrail? _embers;
    /// <summary>Seconds a rider who came off on a leap may still be falling.</summary>
    private const double FallsFor = 8;
    /// <summary>So long Kiln keeps the fall of a rider from hurting after their seat let go on the ground. While they sit it counts none for them.</summary>
    private const double KeptFor = 5;

    /// <summary>A fall of an animal that leaps, or of somebody on it, that does no harm; and any fall of one with wings: the game goes on counting from where it last lost the ground, right through a flight, and
    /// a soft landing far below that killed it. What a hard one costs it is said by <see cref="HorseRules.CrashHarm"/>.</summary>
    private bool Harmless(EntityId who, double metres)
    {
        if (_horses.TryGetValue(who, out var body))
        {
            if (body.Mount.Air is not null || body.Mount.Leaps?.Spares(metres) == true) return true;
            if (body.Mount.Clings is null) return false;
        }
        foreach (var ride in _rides.Values)
        {
            if (ride.Rider == who) return ride.FromWall || ride.Horse.Mount.Leaps?.Spares(metres) == true;
            if (ride.Horse.Horse == who) return ride.FromWall;
        }
        return _dropped.Remove(who, out var drop) && _clock <= drop.Until && drop.Leaps?.Spares(metres) != false;
    }

    internal SaddleCoordinator(ISaddleHost host, SaddleCombatEngine combat, Logger log) => (_host, _combat, _log) = (host, combat, log);

    /// <summary>A horse that is still getting to its feet carries nobody.</summary>
    internal Func<EntityId, bool> GetsUp { get; set; } = static _ => false;
    /// <summary>The breath of a horse, which outlives each ride on it.</summary>
    internal Func<EntityId, HorseWind?> WindOf { get; set; } = static _ => null;
    /// <summary>Sneak + E beside an out mount feeds it by hand instead of mounting when care is enabled.</summary>
    internal Func<EntityId, HorseBody, bool>? TryFeedOnSneak { get; set; }

    internal int RideCount => _rides.Count;
    internal int ViewCount => _rides.Values.Count(r => r.View is not null) + _draining.Count;
    internal IReadOnlyCollection<Ride> Rides => _rides.Values;
    /// <summary>They sit on one of these horses, or are about to.</summary>
    internal bool Carries(EntityId player) => _rides.Values.Any(r => r.Rider == player) || _asking.Exists(a => a.Player == player);
    /// <summary>The same of any other horse (<see cref="WildHerds"/>).</summary>
    internal Func<EntityId, bool> SitsElsewhere { get; set; } = static _ => false;
    /// <summary>Who sits on a wild one, and on which.</summary>
    internal Func<IEnumerable<(EntityId Rider, EntityId Body)>> OnWildOnes { get; set; } = static () => [];

    /// <summary>A player pressed one of the mount keys. It does something for who rides an animal with a move there, and for nobody else.</summary>
    internal void AsksMove(EntityId player, int slot)
    {
        foreach (var ride in _rides.Values)
            if (ride.Rider == player) ride.WantsMove(slot);
    }

    /// <summary>A player holds one of the mount keys down, or let it go (0).</summary>
    internal void HoldsMove(EntityId player, int slot)
    {
        foreach (var ride in _rides.Values)
            if (ride.Rider == player) ride.HoldsMove(slot);
    }

    internal MoveWaits WaitsOf(EntityId horse) => _waits.TryGetValue(horse, out var waits) ? waits : _waits[horse] = new(() => _clock);
    internal Ails SharedAils => _ails ??= new(_host.Blows);

    internal EntityId RiderOf(EntityId horse)
    {
        foreach (var ride in _rides.Values)
            if (ride.Horse.Horse == horse && ride.Snapshot.Status is RideStatus.Boarding or RideStatus.Active or RideStatus.Exiting) return ride.Rider;
        return _asking.Find(a => a.Horse.Horse == horse)?.Player ?? EntityId.None;
    }

    // -------------------------------------------------------------------------------------------------------- the prompt

    /// <summary>A horse is there: its saddle can be used from now on. False when nobody can ride here.</summary>
    internal bool Offer(HorseBody horse)
    {
        if (!_host.RidingAvailable(out var why))
        {
            if (!_saidWhy) _host.Warn($"Nobody can ride a War Horse here: {why}. Horses still follow and fight.");
            _saidWhy = true;
            if (_host.PlayerOf(horse.Owner) is { IsNone: false } owner)
                _host.Tell(owner, (SeatParts.Refuses(_host, owner, horse.Horse) ?? StableReply.No("ride/off")).On(horse.Mount));
            return false;
        }
        _horses[horse.Horse] = horse;
        if (horse.Mount.Leaps is not null || horse.Mount.Air is not null || horse.Mount.Clings is not null) _falls ??= _host.HushFalls(Harmless);
        if (horse.Mount.Reins.Swimmer?.Tar is { } bath && !_tars.ContainsKey(horse.Horse)) _tars[horse.Horse] = new(_host, horse, bath);
        Sinks(horse.Horse, horse.Mount);
        ShowPrompt(horse);
        return true;
    }

    private void ShowPrompt(HorseBody horse)
    {
        _prompts.Add(horse.Horse);
        _host.Speaks(horse.Horse, horse.Mount, "prompt/ride", EntityId.None);
        if (_host.TryAddOffer(horse.Horse, _host.PromptFor(horse.Owner, horse.Mount.Words["prompt/ride"]), Accept, horse.Mount.Times.Reach, out var reason) ||
            _host.TryAddOffer(horse.Horse, null, Accept, horse.Mount.Times.Reach, out reason)) return;
        _host.Warn($"No prompt on War Horse {horse.Horse}: {reason}. The stable window still mounts it.");

        void Accept(OfferAccepted accepted)
        {
            if (accepted.Entity != horse.Horse) return;
            if (TryFeedOnSneak?.Invoke(accepted.Player, horse) == true) return;
            var answer = Mount(accepted.Player, horse.Horse);
            if (!answer.Ok) _host.Tell(accepted.Player, answer);
        }
    }

    /// <summary>Somebody gets on, so nobody else can. Not in the prompt's own call: this takes the prompt away.</summary>
    private void HidePrompt(EntityId horse)
    {
        if (_prompts.Remove(horse)) _host.RemoveOffer(horse);
    }

    /// <summary>The saddle is free again.</summary>
    private void FreePrompt(EntityId horse)
    {
        if (!_prompts.Contains(horse) && _horses.TryGetValue(horse, out var body) && (AtHome(body) || !_afloat.ContainsKey(horse)) && !_host.IsHorseDead(horse)) ShowPrompt(body);
    }

    /// <summary>The prompt on a fallen horse. It goes with the body that lies there.</summary>
    /// <param name="animal">Which one lies there; null: the horse's words.</param>
    internal void OfferHelp(EntityId lying, CharacterKey owner, Func<EntityId, Task<StableReply>> help, Mount? animal = null)
    {
        _host.Speaks(lying, animal ?? Mounts.Default, "prompt/help-up", EntityId.None);
        void Take(OfferAccepted a) => _ = Accept(a.Player);
        if (_host.TryAddOffer(lying, _host.PromptFor(owner, animal?.Words["prompt/help-up"] ?? "prompt/help-up"), Take, Prompts.Reach, out var reason) ||
            _host.TryAddOffer(lying, null, Take, Prompts.Reach, out reason)) return;
        _host.Warn($"No prompt on the fallen War Horse {lying}: {reason}. The stable window helps it up.");

        async Task Accept(EntityId player)
        {
            if (_host.PlayerCharacterOf(player) != owner) _host.Tell(player, StableReply.No("ride/not-yours").On(animal));
            else if (await help(player) is { Key.Length: > 0 } answer) _host.Tell(player, answer);
        }
    }

    /// <summary>The horse's body goes: no prompt, and no ride on it.</summary>
    internal void Withdraw(EntityId horse)
    {
        _waits.Remove(horse);
        _dropped.Remove(horse);
        if (!_horses.Remove(horse, out var gone)) return;
        gone.Heat?.ClearGlow(horse, _host.Fire);
        if (_afloat.Remove(horse)) _host.FreeReins(horse);
        if (_tars.Remove(horse, out var tar)) tar.Ends();
        _prompts.Remove(horse);
        _host.RemoveOffer(horse);
        CancelBoarding(horse);
        foreach (var ride in On(horse))
        {
            // A move may still be on its way. Keep asking for the end in Goes, and never try to board it again.
            ride.EndsFor ??= StableReply.No("ride/ended-for-you").On(ride.Horse.Mount);
            End(ride);
        }
        SinksNoMore(horse);
    }

    // --------------------------------------------------------------------------------------------------------- mounting

    /// <summary>Puts a player into the saddle, or says in words why not. The seat itself settles a race: one of two gets it.</summary>
    internal StableReply Mount(EntityId player, EntityId horse) => Mount(player, horse, straight: false);

    private StableReply Mount(EntityId player, EntityId horse, bool straight)
    {
        var animal = _horses.TryGetValue(horse, out var there) ? there.Mount : null;
        return Seat(player, horse, straight).On(animal);
    }

    private StableReply Seat(EntityId player, EntityId horse, bool straight)
    {
        if (!_horses.TryGetValue(horse, out var body) || GetsUp(horse)) return StableReply.No("ride/not-now");
        var character = _host.PlayerCharacterOf(player);
        if (SaddlePolicy.Refuse(character, body.Owner, _host.Rules.FriendsMayRide, _host.IsHorseDead(horse)) is { } refused) return refused;
        if (SitsElsewhere(player)) return StableReply.No("horse/get-down-first");
        if (SeatParts.Refuses(_host, player, horse) is { } missing) return missing;
        if (_host.CaptureEndpoint(horse) is not { } parent || _host.CaptureEndpoint(player) is not { } rider)
        {
            _host.Info(SaddlePolicy.NoSeat(player, horse, _host.CaptureEndpoint(horse) is null ? "Kiln can't name the animal's body" : "Kiln can't name the player's body"));
            return StableReply.No("ride/unconfirmed");
        }

        if (RiderOf(horse) is { IsNone: false } sits) return sits == player ? StableReply.Done("") : StableReply.No("ride/taken");
        if (_host.Swims(horse) && !AtHome(body) || _pulls.TryGetValue(horse, out var pull) && pull.Deep) return StableReply.No("ride/not-now");

        // The seat's own answer is a moment old when we read it: an entity's id can belong to someone else by then.
        bool IsCurrent() => _host.PlayerCharacterOf(player) == character &&
            _host.CaptureEndpoint(player) is { } p && p.Equals(rider) && _host.CaptureEndpoint(horse) is { } h && h.Equals(parent);

        Boarding?.Invoke(horse);
        var request = new SaddleRequest(_host, player, body, character!.Value, parent, IsCurrent, straight);
        if (Board(request, 0) is { } answer) return answer;
        _asking.Add(request);
        return StableReply.Done("");
    }

    /// <summary>Asks the seat, once the player can get on. Null: not yet.</summary>
    private StableReply? Board(SaddleRequest request, double seconds)
    {
        var player = request.Player;
        RideSnapshot result;
        try
        {
            var ready = _pulls.TryGetValue(request.Horse.Horse, out var pull) && pull.Deep ? Probe.No : request.Ready(seconds);
            if (ready == Probe.Later) return null;
            if (ready == Probe.No)
            {
                request.Done();
                _host.Info(SaddlePolicy.NoSeat(player, request.Horse.Horse, "it floats in water or tar"));
                return StableReply.No("ride/not-now").On(request.Horse.Mount);
            }
            result = _host.Board(request.Seat, player);
        }
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException)
        {
            // Asked again in every step it would go on failing, with the player held where they stand.
            request.Done();
            _host.Warn($"The saddle of War Horse {request.Horse.Horse} failed: {e.Message}");
            return StableReply.No("ride/not-now").On(request.Horse.Mount);
        }
        request.Done();
        if (result.Status is not (RideStatus.Boarding or RideStatus.Active)) return request.Refused(result.Reason).On(request.Horse.Mount);
        foreach (var earlier in _rides.Values.Where(r => r.Rider == player && r.Id != result.Id).ToArray()) Drop(earlier);
        _leaving.RemoveAll(s => s.Id == result.Id);
        if (!_rides.ContainsKey(result.Id))
        {
            var ride = _rides[result.Id] = new Ride(_host, request.Horse, request.Character, result, request.Way, request.IsCurrent, _log)
            {
                Wind = WindOf(request.Horse.Horse),
                Pull = _pulls.GetValueOrDefault(request.Horse.Horse),
                Waits = WaitsOf(request.Horse.Horse),
                Ails = _ails ??= new(_host.Blows),
                Embers = request.Horse.Heat is not null && _host.Fire is { } fire ? _embers ??= new(_host.Blows, fire) : null,
            };
            _combat.Track(result, request.IsCurrent, () => request.Horse.Toughness(_host.Rules), by => CoverFor(ride, by), ride.Heat);
        }
        return StableReply.Done("");
    }

    /// <summary>The players who asked and still have to come to a stand.</summary>
    private void Ask(SaddleTick tick)
    {
        foreach (var (player, horse, current) in _onceMore.ToArray())
        {
            if (current())
            {
                var answer = Mount(player, horse, straight: true);
                if (answer.Ok) continue;
                _host.Tell(player, answer);
            }
            if (RiderOf(horse).IsNone) FreePrompt(horse);
        }
        _onceMore.Clear();
        foreach (var request in _asking.ToArray())
        {
            HidePrompt(request.Horse.Horse);
            if (!request.IsCurrent() || !_horses.ContainsKey(request.Horse.Horse) || _host.IsHorseDead(request.Horse.Horse))
            {
                request.Done();
                _asking.Remove(request);
                FreePrompt(request.Horse.Horse);
            }
            else if (Board(request, tick.DeltaSeconds) is { } answer)
            {
                _asking.Remove(request);
                if (answer.Ok) continue;
                _host.Tell(request.Player, answer);
                FreePrompt(request.Horse.Horse);
            }
        }
    }

    internal StableReply Dismount(EntityId player)
    {
        foreach (var ride in _rides.Values.ToArray())
        {
            if (ride.Rider != player || !ride.IsCurrent()) continue;
            if (ride.Begun && (_host.CanMoveRiders || ride.Flight is { Catching: true }))
            {
                ride.WantsDown();
                return StableReply.Done("ride/down").On(ride.Horse.Mount);
            }
            return (End(ride) || ride.StandsUp ? StableReply.Done("ride/down") : StableReply.No("horse/try-again")).On(ride.Horse.Mount);
        }
        return StableReply.No("ride/on-foot");
    }

    /// <summary>For admins, to compare the two in one flight: the pegasus this player rides leans at once on their screen, or no longer. Until they get off.</summary>
    internal StableReply SwitchLead(EntityId player)
    {
        Mount? walks = null;
        foreach (var ride in _rides.Values)
        {
            if (ride.Rider != player || !ride.IsCurrent()) continue;
            if (ride.Flight is not { } flight)
            {
                walks = ride.Horse.Mount;
                continue;
            }
            var on = !flight.Leads;
            return (flight.Lead(ride.Snapshot, on) is not null ? StableReply.No("admin/lean-cant") : StableReply.Done(on ? "admin/lean-on" : "admin/lean-off")).On(ride.Horse.Mount);
        }
        return StableReply.No("admin/lean-none").On(walks);
    }

    /// <summary>Somebody else ends the ride on a horse. Its rider reads why.</summary>
    internal void EndRide(EntityId horse, StableReply why)
    {
        CancelBoarding(horse, why);
        foreach (var ride in On(horse))
        {
            // While a move of the rider is on its way the seat doesn't let go: again in the next step.
            var line = why.On(ride.Horse.Mount);
            ride.EndsFor = line;
            if (End(ride)) _host.Tell(ride.Rider, line);
        }
    }

    /// <summary>Somebody can be on the way up even before Kiln has a seat for them.</summary>
    private void CancelBoarding(EntityId horse, StableReply? why = null)
    {
        var again = _onceMore.RemoveAll(one => one.Horse == horse);
        var request = _asking.Find(one => one.Horse.Horse == horse);
        if (request is null && again == 0) return;
        if (request is not null)
        {
            _asking.Remove(request);
            request.Done();
            if (why is { } line && request.IsCurrent()) _host.Tell(request.Player, line.On(request.Horse.Mount));
        }
        FreePrompt(horse);
    }

    /// <summary>The horse takes its last hit. Kiln.Pets keeps the body for the two steps in which its rider gets off.</summary>
    internal void HorseFell(EntityId horse)
    {
        foreach (var ride in On(horse))
        {
            ride.Fallen = true;
            End(ride);
        }
    }

    private Ride[] On(EntityId horse) => [.. _rides.Values.Where(r => r.Horse.Horse == horse)];

    /// <summary>False when the rider still sits: another mod can refuse an end that is only asked for.</summary>
    private bool End(Ride ride)
    {
        // On its side or on its head nobody is let go: it stands up first, and this is asked again in the next step.
        if (ride.Rights()) return false;
        ride.LetsUp();
        // Up in the air the seat would want to land first, and out of the tar it finds no place to put them. Whoever ends a ride there gets off there.
        Take(ride, ride.InPlace ? _host.LetGo(ride.Id) : _host.EndRide(ride.Id));
        return ride.Snapshot.Status is not (RideStatus.Boarding or RideStatus.Active);
    }

    // --------------------------------------------------------------------------------------------------------- each step

    internal void Tick(SaddleTick tick)
    {
        _clock += tick.DeltaSeconds;
        _ails?.Tick(tick.DeltaSeconds);
        _combat.Tick();
        _embers?.Tick(tick.DeltaSeconds);
        foreach (var horse in _horses.Values) horse.Heat?.Tick(_host, horse, tick.DeltaSeconds);
        AgeGuarded();
        if (tick.Step % FloatsEvery == 0) Float();
        Quietly(_host.Passes);
        Quietly(_host.Tails.Step);
        Leave();
        Ask(tick);
        foreach (var ride in _rides.Values.ToArray())
        {
            try { Goes(ride, tick); }
            catch (Exception e) when (e is not OutOfMemoryException) { Breaks(ride, e); }
        }
        Shoves(tick.DeltaSeconds);
        Tars(tick.DeltaSeconds);
        for (var i = _draining.Count - 1; i >= 0; i--)
        {
            try
            {
                _draining[i].Tick(tick, HorseGait.Standing, RiderAct.None, cameraBlocked: false);
                if (_draining[i].Drained) _draining.RemoveAt(i);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                // Their view comes back by itself when nobody asks for it any more.
                _host.Warn($"The view of {_draining[i].Rider} after a ride: {e}");
                _draining.RemoveAt(i);
            }
        }
    }

    // -------------------------------------------------------------------------------------------------------------- tar

    /// <summary>Those at home in tar.</summary>
    private readonly Dictionary<EntityId, TarHome> _tars = [];
    /// <summary>All the others: it holds them and drowns them.</summary>
    private readonly Dictionary<EntityId, TarPull> _pulls = [];
    /// <summary>What tar is, to those.</summary>
    private TarBath? _tarry;
    /// <summary>Whoever has just come off one that was sunk: they are as deep as their feet really are.</summary>
    private readonly Dictionary<EntityId, (double Top, double Until)> _fromUnder = [];
    /// <summary>Seconds that whoever came off it is seen to.</summary>
    private const double SeesTo = 2;

    /// <summary>From now on tar is to this animal what it is to everybody, whoever's it is; one that is at home in it isn't touched.</summary>
    internal void Sinks(EntityId body, Mount mount)
    {
        if (mount.Reins.Swimmer?.Tar is not null || _pulls.ContainsKey(body) || (_tarry ??= TarBath.Known) is not { } bath) return;
        _pulls[body] = new TarPull(_host, body, mount, bath);
    }

    internal void SinksNoMore(EntityId body)
    {
        if (_pulls.Remove(body, out var pull)) pull.Ends();
    }

    /// <summary>The tar closes over it: nobody gets to where it lies.</summary>
    internal bool Swallowed(EntityId body) => _pulls.TryGetValue(body, out var pull) ? pull.Swallows : _tars.TryGetValue(body, out var home) && home.Out;

    private void Tars(double seconds)
    {
        foreach (var (horse, tar) in _tars) Quietly(() => tar.Step(seconds, RiderOf(horse).IsNone));
        foreach (var (body, pull) in _pulls.ToArray())
        {
            var ride = _rides.Values.FirstOrDefault(ride => ride.Horse.Horse == body);
            Quietly(() =>
            {
                if (pull.Step(seconds, ride is { Up: true } || _host.InAir(body) == true, ride is not null)) _host.Tell(ride!.Rider, StableReply.No("ride/sinking").On(ride.Horse.Mount));
            });
        }
        if ((_tarry ??= TarBath.Known) is not { } bath) return;
        // The game sinks whoever sits over tar as if they stood in it, however high they sit, and has them choke there with their head metres above it: they go down with what carries them.
        foreach (var ride in _rides.Values)
            if (ride.Snapshot.Status == RideStatus.Active && _host.OnTar(ride.Rider, bath)) Quietly(() => _host.LiesIn(ride.Rider, ride.Pull?.Rider ?? 0));
        foreach (var (rider, body) in OnWildOnes())
            if (_pulls.TryGetValue(body, out var pull) && _host.OnTar(rider, bath)) Quietly(() => _host.LiesIn(rider, pull.Rider));
        foreach (var (rider, (top, until)) in _fromUnder.ToArray())
        {
            if (until < _clock) _fromUnder.Remove(rider);
            // The game looks for the ground from as deep as it thinks they are: any less and they fall through the world.
            else if (_host.OnTar(rider, bath) && _host.TransformOf(rider) is { } at && top - at.Position.Y is > 0.1 and < 4 and var deep && deep > _host.SunkBy(rider) + 0.05)
                Quietly(() => _host.LiesIn(rider, deep));
        }
    }

    private void Goes(Ride ride, SaddleTick tick)
    {
        var now = _host.InspectRide(ride.Id);
        if (!ride.IsCurrent())
        {
            // Pose, camera and holds go this step. Only the ride that began here may be ended, never what took its place.
            ride.LetsUp();
            if (now.Status is RideStatus.Boarding or RideStatus.Active) _ = ride.InPlace ? _host.LetGo(ride.Id) : _host.EndRide(ride.Id);
            Drop(ride);
            return;
        }
        Take(ride, now);
        ride.Flight?.Counts();
        if (_clock > ride.ThrownTill) ride.Thrown = false;
        // The seat didn't let go when the horse fell, or when they were thrown: once more.
        if ((ride.Fallen || ride.Thrown) && ride.Snapshot.Status is RideStatus.Boarding or RideStatus.Active) End(ride);
        if (ride.EndsFor is { } why && ride.Snapshot.Status is RideStatus.Boarding or RideStatus.Active && End(ride)) _host.Tell(ride.Rider, why);
        if (ride.Snapshot.Status is RideStatus.Boarding or RideStatus.Active) HidePrompt(ride.Horse.Horse);
        if (ride.Snapshot.Status != RideStatus.Active) return;
        if (!ride.Begun) ride.Begin(tick, CameraBusy(ride));
        if (ride.Tick(tick, CameraBusy(ride)) && !End(ride) && ride.Refused()) _host.Tell(ride.Rider, StableReply.No("horse/try-again").On(ride.Horse.Mount));
    }

    private void Leave()
    {
        for (var i = _leaving.Count - 1; i >= 0; i--)
        {
            var (id, inPlace) = _leaving[i];
            // A remount on the same horse can get the very same seat back from Kiln: never end a live ride.
            if (_rides.ContainsKey(id))
            {
                _leaving.RemoveAt(i);
                continue;
            }
            try
            {
                var status = _host.InspectRide(id).Status;
                if (status is RideStatus.Ended or RideStatus.Refused)
                {
                    _leaving.RemoveAt(i);
                    continue;
                }
                if (status is RideStatus.Boarding or RideStatus.Active &&
                    (inPlace ? _host.LetGo(id) : _host.EndRide(id)).Status is RideStatus.Ended or RideStatus.Refused)
                    _leaving.RemoveAt(i);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { _host.Warn($"Ending a broken ride ({id.Body}): {e.Message}"); }
        }
    }

    /// <summary>Something went wrong in one ride. It would in every step from here on, everybody else's horse would stand still with it, and after five errors in a minute Kiln switches the whole mod off:
    /// this ride ends, and its rider hears that they should try again.</summary>
    private void Breaks(Ride ride, Exception why)
    {
        _host.Warn($"The ride of {ride.Rider} on {ride.Horse.Horse} ({ride.Horse.Mount.Key}) ends, something went wrong in it: {why}");
        void Surely(Action end)
        {
            try { end(); }
            catch (Exception e) when (e is not OutOfMemoryException) { _host.Warn($"And as it ended: {e.Message}"); }
        }
        var ended = false;
        Surely(() => ended = (ride.InPlace ? _host.LetGo(ride.Id) : _host.EndRide(ride.Id)).Status is RideStatus.Ended or RideStatus.Refused);
        if (!ended && !_leaving.Exists(s => s.Id == ride.Id)) _leaving.Add((ride.Id, ride.InPlace));
        Surely(() => Drop(ride));
        // Whatever of that didn't come off: they get their pose and their view back.
        Surely(ride.LetGo);
        Surely(() => ride.View?.Stop());
        if (ride.View is { } view && !_draining.Contains(view)) Surely(() => { if (!view.Drained) _draining.Add(view); });
        // And whoever comes next finds the prompt.
        if (!_onceMore.Exists(o => o.Horse == ride.Horse.Horse)) Surely(() => FreePrompt(ride.Horse.Horse));
        Surely(() => _host.Tell(ride.Rider, StableReply.No("horse/try-again").On(ride.Horse.Mount)));
    }

    /// <summary>Made for the water (<see cref="Swimmer"/>): one gets on it there too, from its back, from the shallows or swimming.</summary>
    private static bool AtHome(HorseBody horse) => horse.Mount.Reins.Swimmer is not null;

    /// <summary>Takes the prompt from a horse that begins to float, and gives it back once it stands. Alone it swims no faster than with a rider.</summary>
    private void Float()
    {
        foreach (var (horse, body) in _horses)
        {
            var alone = RiderOf(horse).IsNone;
            if (_host.Swims(horse))
            {
                _afloat[horse] = 0;
                if (!AtHome(body)) HidePrompt(horse);
                if (!alone) continue;
                Floating?.Invoke(horse);
                // Each time, for a ride that ends out there gives it its own speeds back.
                _host.SwimsAlone(body);
            }
            else if (_afloat.TryGetValue(horse, out var looks))
            {
                if (++looks < StandsAfter)
                {
                    _afloat[horse] = looks;
                    continue;
                }
                _afloat.Remove(horse);
                if (!alone) continue;
                _host.FreeReins(horse);
                FreePrompt(horse);
            }
        }
    }

    /// <summary>Takes a ride's new status in.</summary>
    private void Take(Ride ride, RideSnapshot now)
    {
        ride.Snapshot = now;
        if (now.Status == RideStatus.Exiting) ride.LetGo();
        if (now.Status is not (RideStatus.Ended or RideStatus.Refused)) return;
        var tell = ride.IsCurrent();
        Drop(ride);
        if (!tell) return;
        // The owner hears of the fall from the horse itself (HorseKeeper).
        if (ride.Fallen && ride.Character != ride.Horse.Owner) _host.Tell(ride.Rider, StableReply.No("ride/horse-fell").On(ride.Horse.Mount));
        else if (!ride.Fallen && (ride.Begun ? SaddlePolicy.Ended(now.Reason) : SaddlePolicy.Refused(now.Reason)) is { } line) _host.Tell(ride.Rider, line.On(ride.Horse.Mount));
    }

    /// <summary>Everything of the ride goes, now.</summary>
    private void Drop(Ride ride)
    {
        if (!_rides.Remove(ride.Id)) return;
        _combat.Forget(ride.Id);
        ForgetGuarded(ride.Id);
        // One that was under water and can be let up there is not up any more. A flight forgets that it was as its end is noted.
        ride.LetsUp();
        var up = ride.Up;
        if (ride.Pull is { Depth: > 0 } pull) _fromUnder[ride.Rider] = (pull.Top.Y, _clock + SeesTo);
        if (ride.FromWall)
        {
            _dropped[ride.Rider] = (null, _clock + KeptFor + FallsFor);
            if (_horses.ContainsKey(ride.Horse.Horse)) _dropped[ride.Horse.Horse] = (null, _clock + FallsFor);
        }
        else if (ride.MidLeap && ride.Horse.Mount.Leaps is { } leaps) _dropped[ride.Rider] = (leaps, _clock + FallsFor);
        // One with wings comes down where nobody can stand. When it dies there or is taken from under them, they hang on the wall for as long as Kiln keeps them, and only then they fall.
        else if (ride.Begun && ride.Horse.Mount.Air is not null && (ride.Fallen || ride.EndsFor is not null || ride.Snapshot.Reason != RideReason.Voluntary)) _dropped[ride.Rider] = (null, _clock + KeptFor + FallsFor);
        ride.NotesItsEnd();
        ride.LetGo();
        if (ride.View is { } view)
        {
            view.Stop();
            if (!view.Drained) _draining.Add(view);
        }
        if (ride.Begun)
        {
            if (ride.Sat) HorseEvents.RaiseDismounted(ride.Moment, _log);
            // Nobody flies it now, and Kiln leaves it where it is.
            if (up && !ride.Fallen) LeftInTheAir?.Invoke(ride.Horse);
            else Dismounted?.Invoke(ride.Horse);
        }
        // Only a ride that ended because its rider was stuck: not one that somebody or something else ended meanwhile.
        if (ride is { OnceMore: true, Fallen: false, Thrown: false, EndsFor: null, Snapshot.Reason: RideReason.Voluntary } && ride.IsCurrent()) _onceMore.Add((ride.Rider, ride.Horse.Horse, ride.IsCurrent));
        else FreePrompt(ride.Horse.Horse);
    }

    /// <summary>The saddle is empty again. The horse still has its body unless it just fell.</summary>
    internal event Action<HorseBody>? Dismounted;
    /// <summary>The same up in the air, instead of it.</summary>
    internal event Action<HorseBody>? LeftInTheAir;
    /// <summary>Somebody is about to get on this horse.</summary>
    internal event Action<EntityId>? Boarding;
    /// <summary>This horse floats and has nobody on it. At every look, before it is slowed down (<see cref="ISaddleHost.SwimsAlone"/>).</summary>
    internal event Action<EntityId>? Floating;

    /// <summary>A player has one camera: a new ride waits until the last one gave it back.</summary>
    private bool CameraBusy(Ride self) =>
        OthersHoldCamera(self.Rider) || _draining.Any(v => v.Rider == self.Rider && v.CameraActiveOrPending) ||
        _rides.Values.Any(r => r != self && r.Rider == self.Rider && r.View is { CameraActiveOrPending: true });

    /// <summary>Whether a ride on something else than these horses still has the player's camera (<see cref="WildHerds"/>).</summary>
    internal Func<EntityId, bool> OthersHoldCamera { get; set; } = static _ => false;

    internal bool HoldsCamera(EntityId rider) =>
        _draining.Any(v => v.Rider == rider && v.CameraActiveOrPending) || _rides.Values.Any(r => r.Rider == rider && r.View is { CameraActiveOrPending: true });

    /// <summary>The world ends or the mod unloads.</summary>
    internal void Reset()
    {
        _combat.Reset();
        if (_host.IsTickThread)
        {
            foreach (var horse in _horses.Values) horse.Heat?.ClearGlow(horse.Horse, _host.Fire);
            _embers?.Clear();
            foreach (var ride in _rides.Values.ToArray())
            {
                // Once it has let go of the rock nothing says any more that nobody can get down there.
                var inPlace = ride.InPlace;
                ride.LetGo();
                Quietly(() => ride.View?.Stop());
                Quietly(() => _ = inPlace ? _host.LetGo(ride.Id) : _host.EndRide(ride.Id));
            }
            foreach (var (id, inPlace) in _leaving) Quietly(() => _ = inPlace ? _host.LetGo(id) : _host.EndRide(id));
            foreach (var horse in _afloat.Keys) Quietly(() => _host.FreeReins(horse));
        }
        foreach (var request in _asking) request.Done();
        _asking.Clear();
        _onceMore.Clear();
        _leaving.Clear();
        _rides.Clear();
        _draining.Clear();
        _horses.Clear();
        _prompts.Clear();
        _afloat.Clear();
        _host.Tails.Clear();
        _dropped.Clear();
        _waits.Clear();
        _shoves.Clear();
        _guarded.Clear();
        foreach (var tar in _tars.Values) tar.Ends();
        _tars.Clear();
        foreach (var pull in _pulls.Values) pull.Ends();
        _pulls.Clear();
        _fromUnder.Clear();
        _ails = null;
        _embers = null;
        if (_falls is { } falls) Quietly(falls.Dispose);
        _falls = null;
        _saidWhy = false;
    }

    internal static void Quietly(Action end)
    {
        try { end(); }
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException) { }
    }
}
