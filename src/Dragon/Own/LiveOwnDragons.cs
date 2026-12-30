// SPDX-License-Identifier: MIT
#pragma warning disable KILNX038  // as for the ride on a wild one (LiveDragonRides)
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The tamed dragons in the running game. Their bodies are made and flown as those of the wild ones are, by a <see cref="LiveDragons"/> of their own: the wild ones' knows one jet, one fire and
/// one fight at a time.
/// </summary>
internal sealed class LiveOwnDragons : IOwnDragonsHost, IFireSounds
{
    /// <summary>Seconds between two looks at who is near.</summary>
    private const double FoesEvery = 0.2;
    /// <summary>Seconds from one burst of flames that is heard to the next: the ground catches fire faster than that.</summary>
    private const double BurstEvery = 1.4;
    /// <summary>And from one word about her breath to the next: before the show looks at the ground again by itself.</summary>
    private const double TellsEvery = DragonShow.LooksAgain * 0.9;

    /// <summary>What is seen and heard of one that breathes fire.</summary>
    private sealed class Breath(IFireSounds sounds)
    {
        internal readonly FireHeard Heard = new(sounds);
        /// <summary>What was said of it last.</summary>
        internal DragonPhase Phase = DragonPhase.Over;
        internal SoundHandle Voice = SoundHandle.None;
        internal OwnBreath Last;
        internal double TellsAt;
        internal readonly FireMeets Meets = new();
        internal bool Burns;
        /// <summary>When the loop of its voice takes over from its lighting.</summary>
        internal double? VoiceAt;
        internal double BurstAt = double.NegativeInfinity;
        internal IReadOnlyList<(EntityId Entity, OwnFoeKind Kind)> Foes = [];
        internal double FoesAt = double.NegativeInfinity, Radius;
        internal WorldPosition Center;
    }

    private readonly LiveWorld _world;
    private readonly OwnTargets _targets;
    private readonly LiveDragons _wild, _nest;
    /// <summary>None of these ever rages: it only sees to it that nobody keeps the look of a rage she was tamed in.</summary>
    private readonly DragonGlow _calm;
    /// <summary>For the status of her armour's power, shown to her rider as a horse's is.</summary>
    private readonly LivePowers _shine;
    private readonly Func<EntityId, bool> _sits;
    private readonly Logger _log;
    private readonly DragonSeats _seats;
    private readonly LiveOwnTrench _trench;
    private readonly LiveOwnTrees _trees;
    private readonly LiveOwnWash _wash;
    private readonly HashSet<string> _said = [];
    /// <summary>Those that no shield keeps blows from yet.</summary>
    private readonly HashSet<EntityId> _bare = [];
    private readonly OwnViews _riders;
    private readonly Dictionary<EntityId, Breath> _breaths = [];
    private readonly Dictionary<EntityId, (DragonClip Clip, double Started, double LastClock)> _roostClips = [];
    private readonly Dictionary<EntityId, double?> _lowDrinks = [];
    /// <summary>Active dive crater sites being prepared or dug by tamed dragons.</summary>
    private sealed class DiveSite(WorldPosition center, LiveHuntGround live, HuntGround ground)
    {
        internal WorldPosition Center => center;
        internal LiveHuntGround Live => live;
        internal HuntGround Ground => ground;
        internal double KeepUntil;
    }
    private readonly Dictionary<EntityId, DiveSite> _dives = [];
    private readonly OwnDiveSites _holes = new();
    private readonly Dictionary<EntityId, HuntShelter> _sheltered = [];
    /// <summary>The game gives a rider the size of what carries them, and nobody gives them back their own: how big they were before, and who is looked after until when.</summary>
    private readonly Dictionary<EntityId, Vector3> _own = [];
    private readonly Dictionary<EntityId, (Vector3 Own, double Until, double Next)> _off = [];
    private const double OffFor = 6, OffEvery = 0.25;
    private double _clock;
    private readonly Notes<DragonStall> _stalls;
    private readonly HashSet<CharacterKey> _reconciledStalls = [];
    internal event Action<CharacterKey, DragonStall>? StallLoaded;
    internal Func<EntityId, EntityId, bool>? TryFeedOnSneak { get; set; }
    internal Func<EntityId, bool>? Resting { get; set; }
    internal Func<EntityId, bool>? DragonServes { get; set; }
    public bool IsStayResting(EntityId body) => Resting?.Invoke(body) == true;

    internal void SetLowDrink(EntityId body, bool active, double? waterYaw)
    {
        if (active) _lowDrinks[body] = waterYaw;
        else _lowDrinks.Remove(body);
    }

    public (bool Wants, double? WaterYaw) LowDrinkOf(EntityId body) =>
        _lowDrinks.TryGetValue(body, out var yaw) ? (true, yaw) : default;

    /// <param name="wild">Knows whether dragons can live on this server at all.</param>
    /// <param name="sits">Whether somebody sits on something else.</param>
    internal LiveOwnDragons(LiveWorld world, LiveDragons wild, Func<EntityId, bool> sits, Logger log)
    {
        _stalls = new("The note about the dragon", static c => CharacterData.Get<DragonStall>(c, DragonStall.Key) is { IsWhole: true } whole ? whole : throw new InvalidDataException("the list of them is broken"),
            DragonStall.Unreadable, log.Warn);
        (_world, _wild, _sits, _log, _riders, _seats, _wash) = (world, wild, sits, log, new OwnViews(new LiveSaddlePresentationHost(log)), new DragonSeats(world, log) { Moves = Moves }, new LiveOwnWash(log, world.InTar));
        // The one that knows who is being tamed, and reads the rules of taming once a step for all.
        _targets = world.GuardTargets;
        _calm = new DragonGlow(new LiveGlow(log));
        _shine = new LivePowers(world, log);
        // Whatever gets past her shield takes nothing: a tamed one can't be hurt yet.
        _nest = new LiveDragons(world, log, wild.Clips) { Hit = static (_, _, _, _, _, _) => OwnRules.CanDie ? null : 0, Shows = new DragonShow(new LiveDragonShow(world, log, sizes: body => _nest?.SizeOf(body) ?? 1, ridden: true), _calm) };
        _trench = new LiveOwnTrench(world, _nest, log);
        _trees = new LiveOwnTrees(_trench, Looks, Ground, log);
    }

    /// <summary>For the wild ones: their trees fall by the same rules.</summary>
    internal OwnTrees WildFell => _trees.Trees;

    /// <summary>The wild ones and the horses leave this player's view alone as long as it is ours.</summary>
    internal bool HoldsCamera(EntityId rider) => _riders.Holds(rider);

    internal void Tick(double seconds)
    {
        _clock += seconds;
        _nest.Tick(seconds);
        _seats.Tick(seconds);
        _riders.Tick(seconds);
        _wash.Tick(seconds);
        GivesBack();
        _trench.Tick(seconds, Rules.FireDestroys);
        _trees.Trees.Step(seconds, Rules.FireDestroys);
        GivesWay();
        foreach (var (dragon, site) in _dives.ToArray())
        {
            Vector3[] players = [.. _world.InGame.Select(_world.PositionOf).OfType<WorldPosition>().Select(p => DiveOff(site.Center, p))];
            site.Ground.Step(seconds, players);
            if (_clock > site.KeepUntil) EndDiveSite(dragon);
        }
        foreach (var (body, breath) in _breaths)
        {
            breath.Heard.Step(_clock);
            if (breath is not { VoiceAt: { } at, Burns: true } || at > _clock) continue;
            breath.VoiceAt = null;
            breath.Voice = Heard(DragonKinds.Breath, id => BodySounds.Fire(id, body));
        }
    }

    /// <summary>The world ends: none of their bodies stays.</summary>
    internal void Forget()
    {
        foreach (var body in _breaths.Keys.ToArray()) Breathes(body, null);
        foreach (var breath in _breaths.Values) breath.Heard.Stop();
        _breaths.Clear();
        _roostClips.Clear();
        _lowDrinks.Clear();
        foreach (var neck in _necks.Values) neck.Goes();
        _necks.Clear();
        _riders.Forget();
        _climbs.Clear();
        _seats.Forget();
        _wash.Forget();
        _own.Clear();
        _off.Clear();
        _nest.Forget();
        foreach (var site in _dives.Values) site.Live.Ends();
        _dives.Clear();
        _holes.Reset();
        foreach (var shelter in _sheltered.Values) shelter.Ends();
        _sheltered.Clear();
        _trench.Reset();
        _trees.Trees.Reset();
        _said.Clear();
        _bare.Clear();
        _reconciledStalls.Clear();
        _stalls.Forget();
    }

    /// <summary>One that has just been tamed comes over from the wild ones as she flies, with her rider's view and pose.</summary>
    internal bool Receives(EntityId rider, EntityId dragon, DragonRideCamera camera, RiderPose pose)
    {
        if (!_wild.Give(dragon, _nest)) return false;
        _riders.Takes(rider, camera, pose);
        _trees.Trees.Begins(dragon, rider);
        return true;
    }

    // -------------------------------------------------------------------------------------------------------------- her body

    public async Task<EntityId> Make(string looks, WorldPosition feet, double yawDegrees) => await _nest.Make(looks, feet, yawDegrees);

    public bool Dresses(EntityId dragon, string looks, string? armor)
    {
        // Without her looks in this build, or on a Kiln that changes none, she keeps the one she has.
        if (!DragonArmor.Cooked || !LiveLooks.Can) return true;
        return !_calm.Owes(dragon) && LiveLooks.Set(dragon, DragonArmor.LookOf(looks, armor), _log, "A dragon");
    }

    public bool IsNight => Capabilities.Is("kiln.time") && Kiln.Time.TryGetState(out var now) && !now.IsDay;

    public void Shines(EntityId rider, double seconds) => _shine.Show(rider, DragonArmor.Key, seconds);

    // Without her looks there are no stars on her wings to light.
    public bool ShowsStars => DragonArmor.Cooked && LiveLooks.Can;

    public void Stars(WorldPosition near, DragonNightWord word) => DragonShows.Tell(near, word);

    public bool FirstNightRide(EntityId rider)
    {
        if (StallOf(rider) is not { NightFlown: false } stall) return false;
        return stall.NightFlown = true;
    }

    public void Tames(EntityId dragon)
    {
        if (!OwnRules.CanDie) _bare.Add(dragon);
        _nest.Sits(dragon, false);
        _calm.Tamed(dragon);
        try
        {
            var her = Kiln.Creatures.Of(dragon);
            her.Faction = Faction.PlayerAlly;
            her.Loot.Disabled = true;
            her.XpFactor = 0;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or KeyNotFoundException or NotSupportedException) { Once("side", $"A tamed dragon still counts as a creature to fight here: {e.Message}"); }
    }

    public void KeepsSize(int percent) => Settings.KeepsDragonSize(percent);

    public void Sizes(EntityId dragon, float size, RideSessionId? seat)
    {
        _nest.Sizes(dragon, size);
        _riders.Sizes(dragon, size);
        if (seat is { } ride) _seats.Resize(ride, size);
        // Her mouth is in another place now.
        if (_breaths.TryGetValue(dragon, out var breath) && breath.Phase != DragonPhase.Over) Tells(dragon, breath);
    }

    public DragonBody? Look(EntityId dragon)
    {
        var body = _nest.Look(dragon);
        if (body is { } seen) _trees.Trees.Sees(dragon, seen);
        return body;
    }

    public bool Fly(EntityId dragon, in DragonOrder order)
    {
        _trees.Trees.Flies(dragon, _nest.SizeOf(dragon), order.Velocity);
        return _nest.Fly(dragon, order);
    }

    public void Show(EntityId dragon, in DragonStep step)
    {
        // One that has just come has no health for a moment, and until then there is nothing to keep blows from.
        if (_bare.Contains(dragon) && _world.TryGetHealth(dragon, out var health) && health.Max > 0 && _bare.Remove(dragon)) _nest.Shield(dragon, true);
        _nest.Show(dragon, step);
    }

    public void Steers(EntityId dragon, ControlLeaseId? rider)
    {
        _nest.Steers(dragon, rider);
        // The spikes in the rider's lap lie down.
        _nest.Sits(dragon, rider is not null);
    }

    public void Remove(EntityId dragon)
    {
        Breathes(dragon, null);
        if (_breaths.Remove(dragon, out var breath)) breath.Heard.Stop();
        _roostClips.Remove(dragon);
        _lowDrinks.Remove(dragon);
        _bare.Remove(dragon);
        _trench.Forget(dragon);
        _trees.Trees.Ends(dragon);
        EndDiveSite(dragon);
        _nest.Remove(dragon);
    }

    // ------------------------------------------------------------------------------------------------------------- her rider

    /// <remarks>On the ground too: a seat and the flight that holds her there are the same.</remarks>
    public StableReply? Refuses(EntityId player) =>
        _sits(player) ? StableReply.No("horse/get-down-first")
        : _world.TryGetHealth(player, out var health) && (health.Dead || health.Current <= 0) ? StableReply.No("ride/not-now")
        : !Capabilities.Is("creature_control.flight.ridden") || !Capabilities.Is("attachments.player") || !Teleport.Available ? StableReply.No("dragon-ride/needs-kiln")
        : _wild.Book is null ? StableReply.No("admin/dragon-none") : null;

    public (WorldPosition At, double Yaw)? PlaceOf(EntityId player) => _world.TransformOf(player) is { } at ? (at.Position, at.YawDegrees) : null;

    public void Begins(EntityId rider, EntityId dragon)
    {
        if (!_off.Remove(rider, out var last)) _own[rider] = _world.TransformOf(rider)?.Scale ?? Vector3.One;
        else _own[rider] = last.Own;
        _riders.Begins(rider, dragon, _nest.SizeOf(dragon), _climbs.Remove(rider, out var climb) && _clock - climb.At < ClimbsWithin ? climb.How : default);
        _trees.Trees.Begins(dragon, rider);
    }

    public bool Learns(EntityId rider)
    {
        if (!Capabilities.Is("kiln.saves") || _world.CharacterOf(rider) is not { IsNone: false } character) return true;
        try { return RideTips.Count(CharacterData.Get<RideRecord>(character, RideTips.DragonKey)); }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidDataException)
        {
            Once("keys", $"Nobody knows how often they have flown her, so they read the keys: {e.Message}");
            return true;
        }
    }

    /// <summary>Those who are about to climb on, and since when: they begin at once, or not at all.</summary>
    private readonly Dictionary<EntityId, (DragonClimb How, double At)> _climbs = [];
    private const double ClimbsWithin = 1;

    public Probe Climbs(EntityId dragon, EntityId rider, out DragonClimb climb)
    {
        _climbs.Remove(rider);
        var way = _seats.Climbs(dragon, rider, lies: true, _nest.SizeOf(dragon), out climb);
        if (way == Probe.Yes) _climbs[rider] = (climb, _clock);
        return way;
    }

    public bool Reaches(EntityId dragon, EntityId rider) => _seats.Reaches(dragon, rider, lies: true, _nest.SizeOf(dragon));

    private void Moves(EntityId rider, string? clip) => _riders.Moves(rider, clip);

    public void Ended(EntityId rider)
    {
        if (_sheltered.Remove(rider, out var shelter)) shelter.Ends();
        _trench.Ended(rider);
        _trees.Trees.Ended(rider);
        _off[rider] = (_own.Remove(rider, out var own) ? own : Vector3.One, _clock + OffFor, _clock);
        _riders.Ended(rider);
    }

    /// <summary>Whoever got off one that isn't as big as she is made is as big as before again: as soon as nothing carries them any more, so it is looked at more than once.</summary>
    private void GivesBack()
    {
        foreach (var (rider, (own, until, next)) in _off.ToArray())
        {
            if (_clock > until || _world.TransformOf(rider) is not { } now) _off.Remove(rider);
            else if (_clock >= next && Vector3.Distance(now.Scale, own) > 0.001f)
            {
                _off[rider] = (own, until, _clock + OffEvery);
                _ = Gives(rider, own);
            }
        }

        async Task Gives(EntityId rider, Vector3 own)
        {
            try
            {
                var given = await World.SetTransformScale(rider, new Scale3(own.X, own.Y, own.Z));
                if (!given.Ok) Once("own-size", $"A rider keeps their dragon's size until they join again: {given.Reason}");
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Once("own-size", $"A rider keeps their dragon's size until they join again: {e.Message}"); }
        }
    }

    public void Put(EntityId player, WorldPosition at) => _seats.Put(player, at);
    public RideSnapshot? Board(EntityId dragon, EntityId rider, Vector3 velocity) => _riders.ContainsKey(rider) ? _seats.Board(dragon, rider, velocity, _nest.SizeOf(dragon)) : null;

    public RideSnapshot Inspect(RideSessionId ride) => _seats.Inspect(ride);
    public void LetGo(RideSessionId ride) => _seats.LetGo(ride);

    public bool ClimbsOff(EntityId dragon, EntityId rider, RideSessionId ride, Func<WorldPosition, bool> stands) => _seats.ClimbsOff(ride, rider, _nest.SizeOf(dragon), stands);
    /// <summary>Spawns an unhurtable ambient dragon on a Dragon Roost (home life).</summary>
    internal async Task<EntityId> SpawnAmbientDragon(string color, string? armor, WorldPosition at, double yaw)
    {
        if (_wild.Book is null) return EntityId.None;
        var body = await _nest.Make(color, at, yaw);
        if (body.IsNone) return EntityId.None;
        Tames(body);
        var size = Math.Clamp(Rules.DragonSize, OwnNumbers.SizeLeast, OwnNumbers.SizeMost) / 100f;
        _nest.Sizes(body, size);
        if (armor is { Length: > 0 }) Dresses(body, color, armor);
        return body;
    }

    /// <summary>Drives a standing, resting, sleeping or drinking pose on an ambient roost dragon via <see cref="DragonHome"/>.</summary>
    internal void ShowAmbientDragon(EntityId dragon, double yaw, HomePosture posture, string? clipName) =>
        MoveAmbientDragon(dragon, yaw, 0, 0, posture, clipName);

    /// <summary>Moves and animates an ambient roost dragon on the ground (never flying) via <see cref="DragonHome"/> and <see cref="OwnGround"/>.</summary>
    internal void MoveAmbientDragon(EntityId dragon, double yaw, double speed, double turn, HomePosture posture, string? clipName, double? strideFloor = null)
    {
        var rad = (float)(yaw * Math.PI / 180.0);
        var attitude = Quaternion.CreateFromAxisAngle(Vector3.UnitY, rad);
        var size = (float)DragonHome.ScaleOf(Rules);
        if (_nest.SizeOf(dragon) != size) _nest.Sizes(dragon, size);
        var velocity = Vector3.Zero;
        if (speed > 0.01)
        {
            var (sin, cos) = MathF.SinCos(rad);
            var vy = 0f;
            if (strideFloor is { } floor && _world.TransformOf(dragon) is { } tf)
                vy = (float)Math.Clamp((floor - tf.Position.Y) * 6.0, -3.0 * size, 3.0 * size);
            velocity = new Vector3((float)(sin * speed), vy, (float)(cos * speed));
        }
        var order = new DragonOrder(velocity, attitude, 0, 0);
        var clip = DragonHome.ResolveClip(clipName, posture);
        // The care clips carry their own sounds. The shared stand clip also plays far from home.
        var began = !_roostClips.TryGetValue(dragon, out var prev) || prev.Clip != clip;
        _roostClips[dragon] = (clip, began ? _clock : prev.Started, _clock);
        if (!began && posture == HomePosture.Standing && speed <= 0.01 && clipName == clip.Name)
        {
            var from = prev.LastClock - prev.Started;
            var to = _clock - prev.Started;
            var breath = clipName == OwnGround.Stand.Name ? DragonHome.StandingBreath(from, to) :
                clipName == "sniff_low" ? DragonHome.SniffBreath(from, to) : null;
            if (breath is { } cue) Sounds(dragon, cue);
        }
        ShowAmbientStep(this, dragon, new DragonStep(order, clip, began, Math.Clamp(turn, -1, 1), 0, 0, [], []));
    }

    /// <summary>Drives a standing or lying pose on a fleeing/waiting ambient dragon.</summary>
    internal void ShowAmbientDragon(EntityId dragon, double yaw, bool sleeping, bool began) =>
        ShowAmbientDragon(dragon, yaw, sleeping ? HomePosture.BedSleep : HomePosture.Standing, sleeping ? "bed_sleep" : null);

    /// <summary>Flies a fleeing runaway dragon up and away out of sight.</summary>
    internal void FlyAwayAmbientDragon(EntityId dragon, double yaw)
    {
        var rad = (float)(yaw * Math.PI / 180.0);
        var (sin, cos) = MathF.SinCos(rad);
        var velocity = new Vector3(sin * 24f, 10f, cos * 24f);
        var attitude = Quaternion.CreateFromAxisAngle(Vector3.UnitY, rad);
        var order = new DragonOrder(velocity, attitude, 0, 20f);
        ShowAmbientStep(this, dragon, new DragonStep(order, DragonClips.Beat, false, 0, 0.5, 0, [], []));
    }

    internal static void ShowAmbientStep(IOwnRideHost host, EntityId dragon, in DragonStep step)
    {
        // Look obtains the current control lease. Show changes the pose alone,
        // so even a stationary turn needs to send the order to the body.
        if (host.Look(dragon) is null) return;
        _ = host.Fly(dragon, step.Order);
        host.Show(dragon, step);
    }

    /// <summary>Registers a small prompt-carrying entity (e.g. roost dragon neck prompt) with <see cref="LivePromptReach"/>.</summary>
    internal Action<EntityId, string, double, EntityId>? LightsPrompt { get; set; }
    /// <summary>Unregisters a prompt-carrying entity from <see cref="LivePromptReach"/>.</summary>
    internal Action<EntityId>? DarkPrompt { get; set; }

    internal void DespawnAmbientDragon(EntityId dragon)
    {
        ClearRoostDragonOffer(dragon);
        Remove(dragon);
    }

    /// <summary>Detaches a roost dragon body from ambient home bookkeeping without removing her from the world or <see cref="_nest"/>.</summary>
    internal void DetachAmbientDragon(EntityId dragon)
    {
        ClearRoostDragonOffer(dragon);
        _roostClips.Remove(dragon);
    }

    internal bool IsNeckPrompt(EntityId dragon, EntityId prompt) =>
        _necks.TryGetValue(dragon, out var neck) && neck.Entities.Contains(prompt);

    /// <summary>Offers the owner-only mount prompt on a roost dragon's body and (while stationary) around her neck.</summary>
    internal bool OfferRoostDragon(EntityId dragon, EntityId owner, bool withNeck, Action<EntityId> taken)
    {
        if (dragon.IsNone || owner.IsNone) return false;
        var offered = DragonSeats.Offer(dragon, owner, taken, line => Once("prompt", line));
        if (offered) LightsPrompt?.Invoke(dragon, "prompt/get-on", OwnNumbers.GetsOnFrom, owner);
        if (!withNeck || _world.TransformOf(dragon) is not { } her) return offered;
        var neck = _necks[dragon] = new(line => Once("neck", line));
        if (neck.Put(her, _nest.SizeOf(dragon), _nest.Ground, owner, "prompt/get-on", taken, own: true))
        {
            foreach (var thing in neck.Entities)
                LightsPrompt?.Invoke(thing, "prompt/get-on", 1.85, owner);
            return true;
        }
        _necks.Remove(dragon);
        neck.Goes();
        return offered;
    }

    /// <summary>Removes roost mount prompts from a dragon body and her neck props.</summary>
    internal void ClearRoostDragonOffer(EntityId dragon)
    {
        if (dragon.IsNone) return;
        DarkPrompt?.Invoke(dragon);
        if (_necks.Remove(dragon, out var before))
        {
            foreach (var thing in before.Entities) DarkPrompt?.Invoke(thing);
            before.Goes();
        }
        DragonSeats.Offer(dragon, EntityId.None, null, line => Once("prompt", line));
    }

    public void Offers(EntityId dragon, EntityId owner, Action<EntityId>? taken)
    {
        Action<EntityId>? wrapped = taken is null ? null : p =>
        {
            if (TryFeedOnSneak?.Invoke(p, dragon) == true) return;
            taken(p);
        };
        DragonSeats.Offer(dragon, owner, wrapped, line => Once("prompt", line));
    }

    private readonly Dictionary<EntityId, NeckPrompts> _necks = [];
    public void OffersAtNeck(EntityId dragon, EntityId owner, Action<EntityId>? taken)
    {
        if (_necks.Remove(dragon, out var before)) before.Goes();
        if (taken is null || _world.TransformOf(dragon) is not { } her) return;
        var neck = _necks[dragon] = new(line => Once("neck", line));
        _ = neck.Put(her, _nest.SizeOf(dragon), _nest.Ground, owner, "prompt/get-on", p =>
        {
            if (TryFeedOnSneak?.Invoke(p, dragon) == true) return;
            taken(p);
        }, own: true);
    }

    public PlayerInputSample Keys(EntityId rider) => PlayerStates.Available && PlayerStates.InputSessionOf(rider) is { } session ? PlayerStates.InputOf(session) : default;

    public bool Dodges(EntityId rider) => PlayerStates.Available && PlayerStates.Check(rider, PlayerStateId.InputEvade) == true;

    public void Pushes(EntityId rider, AirPush push, double after, double share)
    {
        if (_riders.TryGetValue(rider, out var one)) one.Camera.Push(push, after, share);
    }

    public void Hangs(EntityId rider, in AirHung at)
    {
        if (_riders.TryGetValue(rider, out var one)) one.Camera.Hangs(at);
    }

    public void Knocks(EntityId rider, double side, double up)
    {
        if (_riders.TryGetValue(rider, out var one)) one.Camera.Knocks(side, up);
    }

    public void Pose(EntityId rider, RidePose pose, bool again)
    {
        _riders.Poses(rider, pose, again);
    }

    public bool Armed(EntityId rider) => PlayerStates.Available && PlayerStates.Read(rider) is { } now &&
        (now.Is(PlayerStateId.RangedAim) || now.Is(PlayerStateId.RangedAimAndCharge) || now.Is(PlayerStateId.RangedFire) || now.Is(PlayerStateId.RangedFireEaseOut) || now.Action is { Item.IsNone: false } uses && uses.Played < uses.Length);

    public void Tell(EntityId rider, OwnDragonView view) => Kit.TellOwner(rider, view);
    public void Answer(EntityId rider, StableReply line) => _world.Tell(rider, line);
    public void Say(string line) => _log.Info($"A tamed dragon: {line}");

    // ------------------------------------------------------------------------------------------------- the world and her fire

    public HorseRules Rules => Settings.Rules;
    public double? Ground(WorldPosition place) => _nest.Ground(place);
    public bool? Clear(WorldPosition from, WorldPosition to) => _nest.Clear(from, to);
    public double WaterOver(WorldPosition place) => Waters.Over(place);
    public void Sweeps(EntityId dragon, in OwnOver now) => _wash.Step(dragon, now);
    public bool AtBase(WorldPosition place) => _nest.FromBase(Flat.Of(place)) <= 0;
    /// <summary>Tar is as good as deep water: she never comes down on it, and on her feet she stays out of it.</summary>
    public bool Wet(WorldPosition place) => _world.DeepWater(place) || _world.InTar(place);
    public bool? Deadly(WorldPosition place) => _nest.Deadly(place);

    private LiveSolids? _solids;
    private IHuntLook Looks(WorldPosition min, WorldPosition max) => (_solids ??= new(static _ => false, line => Once("solids", line))).Begin(min, max, apart: true);
    public IHuntLook Around(WorldPosition min, WorldPosition max) => _trees.Hears(min, max, Looks(min, max));

    // ------------------------------------------------------------------------------------------------------- whose she is

    public Task<StableReply> Dress(EntityId player, TamedDragon hers, string? armor) => Stable.DressDragon(player, hers, armor);
    public StableReply? Returns(EntityId player, string armor) => Stable.Returns(player, armor);

    internal TamedDragon? SavedDragon(CharacterKey owner) => _stalls.Of(owner).Chosen;

    public DragonStall? StallOf(EntityId player)
    {
        if (!Capabilities.Is("kiln.saves") || _world.CharacterOf(player) is not { IsNone: false } character) return null;
        var stall = _stalls.Of(character);
        if (stall is { IsUnread: false } && _reconciledStalls.Add(character)) StallLoaded?.Invoke(character, stall);
        return stall;
    }
    public DateTime Now => DateTime.UtcNow;
    public ulong Seed() => (ulong)Random.Shared.NextInt64();

    public bool UnderRoof(EntityId player)
    {
        if (_world.PositionOf(player) is not { } feet) return false;
        return _nest.Clear(feet with { Y = feet.Y + 2 }, feet with { Y = feet.Y + 2 + OwnNumbers.SkyOver }) == false;
    }

    public void SendsHorseHome(EntityId player) => _ = SendsHorseHomeAsync(player, DragonServes, Once);

    internal static async Task SendsHorseHomeAsync(EntityId player, Func<EntityId, bool>? dragonServes, Action<string, string>? once = null)
    {
        if (!Stable.NeedsSendHome(player)) return;
        try
        {
            var reply = await Stable.SendHomeWhenFree(player, dragonServes is null ? null : () => dragonServes(player));
            if (!reply.Ok && reply.Key is not ("horse/at-home" or "horse/not-ready" or "horse/none" or "horse/in-the-wild" or "horse/none-here"))
                once?.Invoke("horse", $"A horse stays out beside its owner's dragon: {reply.Key}");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
        {
            once?.Invoke("horse", $"A horse stays out beside its owner's dragon: {e.Message}");
        }
    }

    public bool CombatReady => _world.CombatReady;
    public IDisposable? SubscribeHurt(IReadOnlyList<EntityId> entities, Action<EntityHurtEvent> handler) =>
        Events.On(handler, EventFilter.ForEntities(entities));

    public GuardTarget TargetOf(EntityId entity) => _world.TargetOf(entity);
    public bool CanDefend(EntityId player) => _world.CanDefend(player);

    public WorldPosition? PositionOf(EntityId entity) => _world.PositionOf(entity);
    public bool IsSneaking(EntityId player) => _world.IsSneaking(player);

    public OwnFoeKind FoeKindOf(EntityId entity)
    {
        try
        {
            if (Capabilities.Is("kiln.creatures") && Creatures.Available && Creatures.Of(entity).Inspect() is { } creature && Creatures.Template(creature.Template) is { } kind)
                return kind.IsBoss ? OwnFoeKind.Boss : kind.IsElite ? OwnFoeKind.Strong : OwnFoeKind.Ordinary;
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException) { }
        return OwnFoeKind.Ordinary;
    }

    private double _lookedAt = double.NegativeInfinity;
    private readonly List<WorldPosition> _nearPlayers = [];
    public IReadOnlyList<WorldPosition>? Bystanders()
    {
        var all = _nearPlayers;
        if (_lookedAt == _clock) return all;
        all.Clear();
        try
        {
            foreach (var player in _world.InGame)
            {
                // Without a position we can't promise a safe route or breath this step.
                if (_world.PositionOf(player) is not { } pos) return null;
                all.Add(pos);
            }
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            return null;
        }
        _lookedAt = _clock;
        return all;
    }

    public IReadOnlyList<(EntityId Entity, WorldPosition At, OwnFoeKind Kind)> Foes(EntityId dragon, WorldPosition middle, double within)
    {
        // Who is there is good for a moment; only where they are is looked up in each step.
        var breath = BreathOf(dragon);
        // A snap must not narrow the search for a patch still burning, or a slam for its moving ring.
        if (_clock - breath.FoesAt >= FoesEvery || breath.Center.DistanceTo(middle) + within > breath.Radius)
        {
            breath.Center = middle;
            breath.Radius = within + 4;
            (breath.Foes, breath.FoesAt) = (FoesNear(middle, breath.Radius), _clock);
        }
        List<(EntityId, WorldPosition, OwnFoeKind)> all = [];
        foreach (var (entity, kind) in breath.Foes)
            if (_world.PositionOf(entity) is { } at && at.DistanceTo(middle) <= within) all.Add((entity, at, kind));
        return all;
    }

    private IReadOnlyList<(EntityId, OwnFoeKind)> FoesNear(WorldPosition middle, double within)
    {
        try
        {
            List<(EntityId, OwnFoeKind)> all = [];
            foreach (var one in Kiln.Creatures.Near(middle, within))
                if (_targets.Kind(one) is { } kind) all.Add((one, kind));
            return all;
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            Once("foes", $"Nobody knows who stands near a tamed dragon's fire, so it burns nobody: {e.Message}");
            return [];
        }
    }

    /// <summary>Those everybody fights. Deer, farm animals, villagers, players and whatever is on their side aren't among them.</summary>
    internal static bool Burns(Faction side) => side is Faction.Fogger or Faction.Vukah or Faction.Scavenger or Faction.WildBeast or Faction.HitAll or Faction.HitOthers;

    /// <summary>In the rider's name: what it is worth and what it leaves is theirs.</summary>
    public void Burn(EntityId rider, in DragonBurn burn) => ApplyBurn(rider, burn, null);
    public void BurnAlone(EntityId rider, in DragonBurn burn, bool retaliates) => ApplyBurn(rider, burn, retaliates);
    private void ApplyBurn(EntityId rider, in DragonBurn burn, bool? retaliates)
    {
        var (who, share, _) = burn;
        _ = Takes();

        async Task Takes()
        {
            try
            {
                if (!_world.TryGetHealth(who, out var health) || health.Max <= 0 || health.Dead || (retaliates is { } answers ? !OwnBeside.Valid(TargetOf(who), answers) : _targets.Kind(who) is null)) return;
                var hit = await Combat.DamageOfKind(who, Math.Max(1, (int)Math.Round(health.Max * share)), DamageType.Fire, rider);
                if (!hit.Ok) Once("burn", $"The fire of a tamed dragon did nothing to {_nest.NameOf(who)}: {hit.Reason}");
            }
            catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException) { Once("burns", $"The fire of a tamed dragon does nothing here: {e.Message}"); }
        }
    }

    public bool CanStrike(EntityId rider, WorldPosition feet, float size) => DiveRider(rider, feet, size) == Probe.Yes;

    public Probe DiveRider(EntityId rider, WorldPosition feet, float size)
    {
        if (!PlayerStates.Available || PlayerStates.Read(rider) is not { } now) return Probe.Later;
        if (now.Is(PlayerStateId.Dead) || now.Is(PlayerStateId.Spawning) || now.Is(PlayerStateId.Sleeping)) return Probe.No;
        if (PlaceOf(rider) is not { } here) return Probe.Later;
        return here.At.DistanceTo(feet) <= (DragonMeasures.Rider.Length() + HuntFlyers.SitsMost) * size ? Probe.Yes : Probe.No;
    }

    public void Strike(EntityId rider, in OwnBlowHit hit) => ApplyStrike(rider, hit, null);
    public void StrikeAlone(EntityId rider, in OwnBlowHit hit, bool retaliates) => ApplyStrike(rider, hit, retaliates);
    private void ApplyStrike(EntityId rider, in OwnBlowHit hit, bool? retaliates)
    {
        if (hit.Amount <= 0) return;
        var (who, _, amount, kind, reaction, pushBack, _) = hit;
        _ = Takes();

        async Task Takes()
        {
            try
            {
                if (!_world.TryGetHealth(who, out var health) || health.Max <= 0 || health.Dead || (retaliates is { } answers ? !OwnBeside.Valid(TargetOf(who), answers) : _targets.Kind(who) is null)) return;
                var struck = await Combat.DamageOfKind(who, amount, kind, rider, new DamageOptions { Reaction = reaction, PushBack = pushBack });
                if (!struck.Ok) Once("blow", $"A tamed dragon's blow did nothing to {_nest.NameOf(who)}: {struck.Reason}");
            }
            catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentException or KeyNotFoundException) { Once("blows", $"A tamed dragon's blow does nothing here: {e.Message}"); }
        }
    }

    public int LevelOf(EntityId rider) => PlayerStates.Available && PlayerStates.Read(rider)?.Level is > 0 and var level ? level : 1;
    public void Does(in DragonSign sign) => _nest.Does(sign);
    public void TellWait(EntityId rider, int slot, double seconds) => Kit.TellWait(rider, new((byte)slot, (float)seconds));

    public void Lights(EntityId dragon, WorldPosition place, float yaw)
    {
        _nest.Does(new(DragonDoes.GroundBurns, DragonPhase.Now, dragon, place, new(MathF.Sin(yaw), 0, MathF.Cos(yaw)), (float)DragonNumbers.StripWide, Seconds: (float)DragonNumbers.StripBurns));
        var breath = BreathOf(dragon);
        breath.Heard.Lit(place, _clock);
        if (_clock - breath.BurstAt < BurstEvery) return;
        breath.BurstAt = _clock;
        Heard(DragonKinds.Burst, id => Sound.PlayAt(id, place, HorseSounds.Volume(), (float)DragonKinds.Burst.Reach));
    }

    /// <summary>Fire that is held back glows between her jaws and in her throat: each player's game draws that at the jaws it shows (<see cref="DragonCharges"/>).</summary>
    public void Holds(EntityId dragon, DragonPhase phase, double held)
    {
        if (_world.TransformOf(dragon) is { } at) DragonShows.Tell(at.Position, new DragonChargeWord(dragon, phase, (float)held, DragonFeel.Size(DragonNumbers.MadeAt * _nest.SizeOf(dragon))));
    }

    /// <summary>What is seen of her breath each player's game draws at the jaws it shows; here it is said when it burns and when it is over, and in every step where it goes.</summary>
    public void Breathes(EntityId dragon, OwnBreath? now) => ShowBreath(dragon, now, burnsTrees: true);

    /// <summary>Her breath while fighting beside her owner: visual and sound, never burning trees.</summary>
    public void BreathesAlone(EntityId dragon, OwnBreath? now) => ShowBreath(dragon, now, burnsTrees: false);

    private void ShowBreath(EntityId dragon, OwnBreath? now, bool burnsTrees)
    {
        if (burnsTrees) _trees.Trees.Breathes(dragon, now);
        if (now is null && !_breaths.ContainsKey(dragon)) return;
        var breath = BreathOf(dragon);
        var burns = now is { Burns: true };
        var changed = burns != breath.Burns;
        breath.Burns = burns;
        if (now is { } is_) breath.Last = is_;
        // There is no sign of it: what gathers in her jaws before is what her rider holds back.
        var phase = burns ? DragonPhase.Now : DragonPhase.Over;
        if (phase != breath.Phase || burns && _clock >= breath.TellsAt)
        {
            breath.Phase = phase;
            Tells(dragon, breath);
        }
        if (now is { } goes && burns) DragonShows.Tell(goes.Mouth, new DragonAimWord(dragon, goes.Way * (goes.Meets ?? goes.Reach), goes.Meets is null ? FireEnds.Air : breath.Meets.Ends(_clock), goes.Meets is null ? 0 : breath.Meets.Deep(_clock)));
        if (!changed) return;
        if (burns)
        {
            breath.Meets.Begins();
            Heard(DragonKinds.Lights, id => Sound.PlayOn(id, dragon, HorseSounds.Volume()));
            breath.VoiceAt = _clock + DragonKinds.LightsFor;
            return;
        }
        breath.VoiceAt = null;
        if (breath.Voice != SoundHandle.None)
            try { Sound.Stop(breath.Voice, TimeSpan.FromSeconds(0.6)); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }
        breath.Voice = SoundHandle.None;
        Sounds(dragon, DragonKinds.GoesOut);
    }

    /// <summary>Said again every now and then: the ground before her is another one by then.</summary>
    private void Tells(EntityId dragon, Breath breath)
    {
        breath.TellsAt = _clock + TellsEvery;
        // Its rider may let it go out before its time: each word is good for a while, and without another one it goes out there by itself.
        _nest.Does(new(DragonDoes.Breath, breath.Phase, dragon, breath.Last.Mouth, breath.Last.Way, breath.Last.Reach, Seconds: breath.Phase == DragonPhase.Now ? (float)(4 * TellsEvery) : 0));
    }

    public void Expects(EntityId rider, WorldPosition at) => _trench.Expects(rider, at);

    public void Strikes(EntityId dragon, EntityId rider, in OwnStrike strike)
    {
        _trench.Strikes(dragon, rider, strike);
        if (!_breaths.TryGetValue(dragon, out var breath)) return;
        var water = _world.Depth(strike.At) > SteamsFrom;
        breath.Heard.Strikes(strike.At, water, _clock);
        breath.Meets.Strikes(strike.At, water ? FireEnds.Water : strike.What == OwnStruck.Wall || AtBase(strike.At) ? FireEnds.Stands : FireEnds.Ground);
    }

    /// <summary>What her fire has really broken and dug is seen to break: each blast goes to the fire that comes down nearest to it.</summary>
    private void GivesWay()
    {
        foreach (var blast in _trench.Struck)
        {
            Breath? nearest = null;
            foreach (var breath in _breaths.Values)
                if (!double.IsPositiveInfinity(breath.Meets.Off(blast.At)) && (nearest is null || breath.Meets.Off(blast.At) < nearest.Meets.Off(blast.At))) nearest = breath;
            nearest?.Meets.GivesWay(blast, _clock);
            if (blast.What == OwnStruck.Wall) nearest?.Heard.Breaks(blast.At, _clock);
        }
    }

    /// <summary>Metres of water over a place from which on fire makes steam there and burns nothing.</summary>
    internal const double SteamsFrom = 0.4;

    public (bool Known, WorldPosition? At) Meets(WorldPosition from, WorldPosition to)
    {
        if (_world.Land.Line(from, to) is { } line) return (true, line.Free ? null : line.At);
        if (_said.Add("meets")) Say("for a step at least nobody could tell where her fire comes down: the land there isn't loaded");
        return default;
    }

    public double? Late(EntityId rider)
    {
        try { return Network.Available ? Network.PeerOf(rider)?.RoundTrip?.TotalSeconds : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
    }

    public void Aims(EntityId rider, bool aims)
    {
        if (_riders.TryGetValue(rider, out var one)) one.Camera.Aims(aims);
    }

    public void Dives(EntityId rider, bool dives)
    {
        if (_sheltered.Remove(rider, out var before)) before.Ends();
        if (dives)
        {
            var shelter = _sheltered[rider] = new(static () => Environment.TickCount64 / 1000.0, LiveHunts.Kept,
                line => Once("dive-shelter", line), LiveHunts.SafeFor);
            // Bound even if the world stops ticking. Normally released as soon as she stands.
            shelter.For([rider], HuntClips.BombLand.Seconds + HuntClips.BombOut.Seconds + OwnRide.AsleepMost + 1);
            shelter.Step();
        }
        if (_riders.TryGetValue(rider, out var one)) one.Camera.Dives(dives);
    }

    // Read synchronously with the dive ray and the questions that follow it, before another ride runs.
    public string? DiveFailure { get; private set; }

    public (bool Known, WorldPosition? At) DiveLine(WorldPosition from, WorldPosition to)
    {
        // Fire only looks at loaded cells. Here we also want to request the missing ones.
        var ray = _world.Look(from, to);
        DiveFailure = ray.Ok ? null : $"ray {ray.Reason} to {to}";
        return (ray.Ok, ray.Hit?.Position);
    }

    public double? DiveWater(WorldPosition at)
    {
        try
        {
            if (Capabilities.Is("queries.water") && Queries.WaterAvailable)
            {
                var water = Queries.WaterDepth(at);
                if (water.Ok) return water.Wet ? water.Depth : 0;
                DiveFailure ??= $"water depth {water.Reason} at {at}";
            }
            else DiveFailure ??= "water unavailable";
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { DiveFailure ??= $"water {e.Message}"; }
        return null;
    }

    // The server already has the material in the same cell as the measured height.
    // Only fall back to a loading ray if that cell couldn't tell us.
    internal static int? DiveMaterial(GroundHeightReading? ground) =>
        ground is { Ok: true, Found: true, Inside: false } cell && (cell.Voxel & 0xff) != 0 ? cell.Voxel & 0xff : null;

    public Probe DiveTar(WorldPosition at)
    {
        try
        {
            if (TarBath.Known is not { } bath) return Probe.No;
            var from = at with { Y = at.Y + 0.5 };
            var material = DiveMaterial(_world.Land.Under(from, 1.5));
            if (material is null)
            {
                var ray = Queries.GroundBelow(from, 1.5);
                if (!ray.Ok || ray.Hit is not { } hit || (hit.Voxel & 0xff) == 0)
                {
                    DiveFailure ??= $"tar {ray.Reason ?? "no material"} at {at}";
                    return Probe.Later;
                }
                material = hit.Voxel & 0xff;
            }
            if (_world.Tar.MaterialsReady) return _world.Tar.Is(material.Value, bath) ? Probe.Yes : Probe.No;
            DiveFailure ??= $"tar materials unavailable at {at}";
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { DiveFailure ??= $"tar {e.Message} at {at}"; }
        return Probe.Later;
    }

    public bool? DiveDeadly(WorldPosition at)
    {
        try
        {
            if (Capabilities.Is("queries.shroud"))
            {
                var shroud = Queries.ShroudAt(at with { Y = at.Y + 1 });
                if (shroud.Ok) return shroud.Deadly;
                DiveFailure ??= $"Shroud {shroud.Reason} at {at}";
            }
            else DiveFailure ??= "Shroud unavailable";
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { DiveFailure ??= $"Shroud {e.Message}"; }
        return null;
    }

    public void SaveRider(EntityId rider, WorldPosition near, WorldPosition rim)
    {
        var who = Players.Find(rider);
        bool StillHere() => who is not null && Players.Find(rider) is { InGame: true } current && current.Handle == who.Handle
            && current.JoinedStep == who.JoinedStep && _world.PositionOf(rider) is { } at && at.DistanceTo(near) <= HuntGround.DiveWide
            && CanStrike(rider, at, 1);
        if (StillHere()) _seats.ToRim(rider, rim, StillHere);
    }

    public void DiveStrike(EntityId dragon, EntityId rider, EntityId foe, double share, bool heavy)
    {
        _ = Strikes();

        async Task Strikes()
        {
            try
            {
                if (_targets.Kind(foe) is null || !_world.TryGetHealth(foe, out var health) || health.Max <= 0 || health.Dead) return;
                var ordinary = Capabilities.Is("kiln.creatures") && Creatures.Available && CreatureRanks.Of(foe) == CreatureRank.Ordinary;
                var (reaction, push) = heavy
                    ? ordinary ? (HitReaction.ThrowIntoAir, (byte)120) : (HitReaction.Heavy, (byte)40)
                    : ordinary ? (HitReaction.Medium, (byte)50) : (HitReaction.Light, (byte)20);
                var hit = await Combat.DamageOfKind(foe, Math.Max(1, (int)Math.Round(health.Max * share)), DamageType.Fire, rider,
                    new DamageOptions { Reaction = reaction, PushBack = push });
                if (!hit.Ok) Once("dive-harm", $"The dive of a tamed dragon did nothing to {_nest.NameOf(foe)}: {hit.Reason}");
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException or NotSupportedException)
            {
                Once("dive-harm", $"The dive of a tamed dragon does nothing here: {e.Message}");
            }
        }
    }

    public void PrepareDive(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way)
    {
        var site = DiveSiteOf(dragon, rider, spot);
        var off = DiveOff(site.Center, spot);
        site.Ground.DivesTo(off, way: way);
        site.KeepUntil = Math.Max(site.KeepUntil, _clock + 6);
    }

    public DiveHole CheckDiveHole(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way)
    {
        var site = DiveSiteOf(dragon, rider, spot);
        var off = DiveOff(site.Center, spot);
        var depth = site.Ground.DivesTo(off, out var why, way: way);
        if (depth is null)
        {
            site.Ground.Step(0, []);
            depth = site.Ground.DivesTo(off, out why, way: way);
        }
        site.KeepUntil = Math.Max(site.KeepUntil, _clock + 8);
        if (depth is not > 0) return new(0, false, depth is null ? "ground not loaded yet" : why);
        if (!_holes.Reserve(dragon, spot, way)) return new(0, false, "too close to another crater");
        return new(depth.Value, site.Ground.BowlMay(off, way));
    }

    public void DigDive(EntityId dragon, EntityId rider, WorldPosition spot, Vector3 way, bool edge)
    {
        if (!_dives.TryGetValue(dragon, out var site) || !edge && !_holes.Strike(dragon)) return;
        site.Ground.Struck(edge ? HuntScar.Edge : HuntScar.Dive, DiveOff(site.Center, spot), way);
        site.KeepUntil = Math.Max(site.KeepUntil, _clock + 15);
    }

    public void EndDiveSite(EntityId dragon)
    {
        _holes.Cancel(dragon);
        if (_dives.Remove(dragon, out var site)) site.Live.Ends();
    }

    public double? DiveGround(EntityId dragon, WorldPosition at) => _nest.Ground(at with { Y = at.Y + 6 });

    private DiveSite DiveSiteOf(EntityId dragon, EntityId rider, WorldPosition spot)
    {
        if (_dives.TryGetValue(dragon, out var existing))
        {
            if (existing.Ground.Queued == 0 && existing.Center.DistanceTo(spot) > 20)
            {
                existing.Live.Ends();
                _dives.Remove(dragon);
            }
            else return existing;
        }
        var live = new LiveHuntGround(_world, _nest, Around, spot, dragon, _log, rider);
        var ground = new HuntGround(live, null, Seed()) { NetHangs = false };
        return _dives[dragon] = new(spot, live, ground) { KeepUntil = _clock + 6 };
    }

    private static Vector3 DiveOff(WorldPosition center, WorldPosition spot) => new((float)(spot.X - center.X), (float)(spot.Y - center.Y), (float)(spot.Z - center.Z));

    public void Sounds(EntityId dragon, DragonCue cue) => BodySounds.Play(dragon, cue, line => Once(cue.Cue, line));

    private Breath BreathOf(EntityId dragon) => _breaths.TryGetValue(dragon, out var breath) ? breath : _breaths[dragon] = new(this);

    void IFireSounds.Once(DragonCue cue, WorldPosition at) => Heard(cue, id => Sound.PlayAt(id, at, HorseSounds.Volume(), (float)cue.Reach));
    SoundHandle IFireSounds.Loops(DragonCue cue, WorldPosition at) => Heard(cue, id => Sound.PlayAt(id, at, HorseSounds.Volume(), (float)cue.Reach));

    void IFireSounds.Ends(SoundHandle loop, TimeSpan fades)
    {
        try { Sound.Stop(loop, fades); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }
    }

    private SoundHandle Heard(DragonCue cue, Func<SoundId, SoundHandle> play)
    {
        try { return Sound.Available && HorseSounds.Volume() > 0 ? play(cue.Id) : SoundHandle.None; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            Once(cue.Cue, $"A sound of the dragon isn't played ({cue.Cue}): {e.Message}");
            return SoundHandle.None;
        }
    }

    private void Once(string about, string line)
    {
        if (_said.Add(about)) _log.Warn(line);
    }
}
