// SPDX-License-Identifier: MIT
using System.Diagnostics;
using Kiln;

namespace WarHorse;

/// <summary>The mod: stages the poses and clips at boot, defines the horse, and hands the server's steps and events to the <see cref="Herd"/>.</summary>
public sealed class WarHorseMod : Mod
{
    private LiveWorld? _world;
    private Herd? _herd;
    private LiveWild? _country;
    private WildHerds? _wild;
    private WildDragons? _dragons;
    private DragonRides? _rides;
    private LiveDragonRides? _back;
    private LiveDragons? _sky;
    private Hunts? _hunts;
    private LiveHunts? _traps;
    private OwnDragons? _own;
    private LiveOwnDragons? _nest;
    private LiveTraps? _laid;
    private LivePlaces? _places;
    private LiveCare? _care;
    private LiveFeedTroughFills? _troughFills;
    private LiveHomeLife? _home;
    private LiveHomeReturn? _homeReturn;
    private LiveRunaways? _runaways;
    private Prompts? _prompts;
    private LivePromptReach? _reach;
    private ArmorPowers? _powers;
    private HorseKinds.Watch? _rules;
    private HorsesInSight? _sight;
    private RiderLeans? _leans;
    private HorseSprings? _springs;
    private HorseSplash? _splash;
    private SwimWater? _water;
    private AirRush? _air;
    private DrawnLooks? _looks;
    private PromptPlaces? _promptPlaces;
    private ArmorShow? _show;
    private ArmorEars? _ears;
    private TackSounds? _tack;
    /// <summary>Where the player at this screen stands, for what isn't on the tick thread.</summary>
    private PlayerPlace? _place;
    private ScreenRound? _round;

    private IDisposable? _packs;

    private IDisposable ReadPacks()
    {
        return Mounts.Install(Context.Dependents.Select(p => new PackFiles(p.Id, p.Name, p.Version, p.Files.Exists, p.Files.ReadAllBytes)), line => Log.Warn(line));
    }

    public override void OnBoot(BootContext boot)
    {
        using var packs = ReadPacks();
        RiderPose.Define(boot, Log);
        WildPoses.Define(boot, Log);
        RiderRoom.Define(boot, Log);
        SaddleAim.Define(boot, Log);
        HarpoonPoses.Define(boot, Log);
        HuntFalls.Define(Log);
        HorseClips.Define(boot, Log);
        HorseHudColors.Learn(boot, Log);
    }

    public override void OnLoad()
    {
        Beside.World.Begins(Context);
        Beside.Screen.Begins(Context);
        _packs = ReadPacks();
        PackJoin.Attach();
        // First: it reads the settings file, and everything below asks for the server's rules.
        Kit.Attach(this, () => _herd, () => _wild, () => _dragons, () => _rides, () => _hunts, () => _own, () => _laid);
        _springs = new HorseSprings(Log);
        RiderWays.Attach(Log, _springs);
        DragonShows.Attach(Log);
        HarpoonWords.Attach((player, word) => _traps?.Hears(player, word), HarpoonsSeen.Hear);
        WatersUnder.Attach();
        RidersMusic.Attach(Log);
        var sight = _sight = new HorsesInSight();
        _leans = new RiderLeans(Log, sight, new DragonPictures(), new DragonsAloft());
        var water = _water = new SwimWater(new LiveSwims(Log), horse => _looks?.MountOf(horse), sight.Shown, line => Log.Info(line), presses: new LiveWaterPresses(Log, LiveWaterPresses.Swimmers), near: static at => AirRush.Near(at, SwimRipples.Reach));
        _splash = new HorseSplash(Log, _springs, _leans, water);
        _air = new AirRush(Log, _leans) { Feel = static () => Settings.Player.FlightFeel };
        _looks = new DrawnLooks(new LiveLooks(() => sight.All, () => sight.Came), HorseModels.Made, line => Log.Warn(line));
        _springs.MountOf = _leans.MountOf = _looks.MountOf;
        _springs.RiddenMount = _leans.CurrentRide;
        _springs.HasRider = _leans.HasRider;
        _promptPlaces = new PromptPlaces(Log, _looks.MountOf, animal => _leans?.Dragons?.Is(animal) == true, animal => _reach?.PartOf(animal));
        _springs.VisibleMounts = _promptPlaces.VisibleAnimals = () => _looks.KnownMounts;
        StableWindow.CantDraw = _looks.CantDraw;
        var place = _place = new PlayerPlace();
        var (looks, show) = (_looks, _show = new ArmorShow(new LiveShow(Log, sight.Bearing, place), ArmorRows.Made, static () => Settings.Rules.EffectsAmount,
            once: ArmorRows.Heard, hum: new ArmorHum(new LiveWind(Log), ArmorRows.Loops, static () => HorseSounds.Volume())));
        var ears = _ears = new ArmorEars(Log, cue => SoundId.Named(Mounts.SoundOwner(cue), cue), show, static () => LiveLooks.Can && Client.IsClient, static heard => LiveEars.Listen(heard), here: () => place.At);
        looks.Changed += (horse, armor) =>
        {
            show.Wears(horse, looks.IsHorse(horse) ? armor : null, looks.HasWings(horse));
            ears.Wears(horse, armor);
        };
        _tack = new TackSounds(cue => SoundId.Named(Mounts.SoundOwner(cue), cue), _looks.InTack, _looks.WearsNothing, static () => LiveLooks.Can && Client.IsClient, static heard => LiveEars.Listen(heard),
            (sound, horse) => TackSounds.PlayHere(sound, horse, Log), line => Log.Warn(line));
        HorseSounds.Volume = static () => Settings.Rules.SoundVolume / 100f;
        HorseSounds.Attach(this);
        HorseEffects.Amount = static () => Settings.Rules.EffectsAmount;
        HorseEffects.Attach(this);
        try
        {
            HorseKinds.Define(Settings.Rules);
            WildKinds.Define(Log);
            if (Mounts.Packs.Count != 0) Content.OnReady(_ => HorseKinds.PacksReady(Settings.Rules, Log));
            _rules = new HorseKinds.Watch(Settings.Rules, () => Settings.Rules, HorseKinds.Refresh);
        }
        catch (KilnUnavailableException e)
        {
            // The horn, the window and the commands still answer: that horses are not ready here.
            Log.Warn($"No horses on this server: {e.Message}");
        }
        RiderStates.Report(Log);
        RiderPose.Report(Log);
        WildPoses.Report(Log);
        DragonPoses.Report(Log);
        SaddleAim.Attach(Log);
        StormWinds.Attach(Log);
        RiderReach.Attach(Log);
        WarmUp.Begin(Log);
        var world = _world = new LiveWorld(this, Log);
        var reach = _reach = new LivePromptReach(Log, world, Sits, animal => _looks?.MountOf(animal));
        reach.Attach();
        var saddle = new LiveSaddle(this, world, Log);
        saddle.Listen();
        world.Saddle = saddle;
        _prompts = saddle.Prompts;
        var herd = _herd = world.Herd = new Herd(world, saddle, saddle, world, world, world, world, Log);
        (HorseSounds.WindOf, HorseSounds.MountOf, HorseSounds.IsBare) = (herd.Winds.Heard, herd.Keeper.MountOf, herd.Keeper.IsBare);
        HorseEffects.ArmorOn = herd.Keeper.ArmorOn;
        herd.Keeper.Listen();
        Stable.Open(herd.Keeper);
        Kit.ShowHorses(world);
        // Kiln.Pets makes a body and says so later. This is the step it is made in.
        Events.On<EntitySpawnedEvent>(e =>
        {
            if (e.Tag == "kiln.pets" && HorseKinds.LiveryOfBody(e.TemplateName, e.Template, BodyOf) is { } livery)
                herd.Keeper.Made(e.Entity, livery, herd.Arrival.Made(e.Entity, livery, e.Position), e.Position);
        });
        var country = _country = new LiveWild(world, saddle, Log);
        var wild = _wild = new WildHerds(country, saddle, Log) { SaddleHoldsCamera = herd.Saddle.HoldsCamera };
        var targets = world.GuardTargets;
        targets.IsBeingTamed = wild.IsBeingTamed;
        targets.Step = () => _now.Step;
        Events.On<TamingStartedEvent>(e => targets.TamingBegan(e.After.Target.Id, e.After.Id));
        void Ended(TamingChangedEvent e) => targets.TamingEnded(e.After.Target.Id, e.After.Id);
        Events.On<TamingCompletedEvent>(Ended);
        Events.On<TamedEvent>(Ended);
        Events.On<TamingCanceledEvent>(Ended);
        Events.On<TamingFailedEvent>(Ended);
        Events.On<TamingExpiredEvent>(Ended);
        (country.Counts, country.MostOf) = (wild.Counts, wild.MostOf);
        herd.Saddle.OthersHoldCamera = wild.HoldsCamera;
        herd.Saddle.SitsElsewhere = herd.Keeper.SitsElsewhere = wild.Carries;
        herd.Saddle.OnWildOnes = wild.OnBacks;
        herd.Keeper.LivesInTheWild = wild.HasRoomFor;
        herd.Keeper.IsUpWithOne = wild.HasUpThere;
        Stable.SetFree += wild.Release;
        Kit.ShowWild(wild);
        var sky = _sky = new LiveDragons(world, Log) { Shows = new DragonShow(new LiveDragonShow(world, Log, () => herd.Saddle.Rides, body => _sky?.SizeOf(body) ?? 1), new DragonGlow(new LiveGlow(Log))), Wash = new LiveOwnWash(Log, world.InTar, bares: false) };
        DragonShows.Begins(new BurntGround(new LiveBurnt(world, sky)));
        var dragons = _dragons = new WildDragons(sky);
        sky.Hit = dragons.Hit;
        var back = _back = new LiveDragonRides(world, dragons, p => herd.Saddle.Rides.Any(r => r.Rider == p) || wild.Carries(p) || _own?.Carries(p) == true || AtHarpoon(p), Log) { Seen = sky.Signs };
        var rides = _rides = new DragonRides(back);
        var traps = _traps = new LiveHunts(world, sky, dragons, p => herd.Saddle.Rides.Any(r => r.Rider == p) || wild.Carries(p) || rides.Carries(p) || _own?.Carries(p) == true, Log) { Ridden = () => rides.Busy, OnDragon = p => _own?.RideOf(p) is { Carries: true } ride ? (ride.Body, ride.IsAloft, ride.Drifts) : null };
        country.OthersKeep = traps.Keeps;
        var hunts = _hunts = new Hunts(traps);
        traps.KnotHit = hunts.KnotHit;
        world.DragonFight = at => hunts.Mind is not null && hunts.Trap is { } trap && at.DistanceTo(trap.Bait) <= HuntNumbers.SeesWithin;
        void BeginMusic() => RidersMusic.Begins(world, () => _hunts, () => _rides, () => _wild);
        BeginMusic();
        Events.On<ServerStartedEvent>(_ => BeginMusic());
        var laid = _laid = new LiveTraps(world, traps, hunts, static (player, says) => Kit.TellTrapper(player, says), Log);
        Kit.TeachTraps(world, dragons, () => laid.Book, Log);
        var nest = _nest = new LiveOwnDragons(world, sky, p => herd.Saddle.Rides.Any(r => r.Rider == p) || wild.Carries(p) || rides.Carries(p) || AtHarpoon(p), Log)
        {
            LightsPrompt = reach.Lights,
            DarkPrompt = reach.Dark,
        };
        sky.Fells = nest.WildFell;
        Kit.TeachDragonArmor(nest.StallOf, Log);
        var own = _own = new OwnDragons(nest);
        var places = _places = new LivePlaces(world, saddle.Prompts, Log) { DragonStallOf = nest.StallOf, OpenPlacesUi = Kit.OpenPlaces };
        herd.Keeper.Places = places.Book;
        Stable.PlacesOfPlayer = places.Book.PlacesForPlayer;
        Stable.PlaceOfMount = (p, id, isDragon) => world.CharacterOf(p) is { IsNone: false } key ? places.Book.PlaceOf(key, id, isDragon) : null;
        Stable.AssignPlaceToMount = places.Assign;
        Stable.UnassignPlaceById = places.Unassign;
        Stable.SetMountWandersAtHome = places.SetWanders;
        own.Freed += (p, id) => { if (world.CharacterOf(p) is { IsNone: false } key) places.Book.ReleaseMount(key, id, isDragon: true); };
        own.Renamed += (p, d) => { if (world.CharacterOf(p) is { IsNone: false } key) places.Book.SyncMount(key, d.Id, isDragon: true, d.Name, d.Color, d.Armor); };
        nest.StallLoaded += places.ReconcileDragon;
        places.Listen();
        var care = _care = new LiveCare(world, saddle, places, own, nest, Log);
        var troughFills = _troughFills = new LiveFeedTroughFills(world, places, care, Log);
        troughFills.Listen();
        var home = _home = new LiveHomeLife(world, saddle, places, care, own, nest, Log);
        reach.YieldsTo = home.Life.PlaceYieldsTo;
        var homeReturn = _homeReturn = new LiveHomeReturn(world, own, nest, Log);
        var runaways = _runaways = new LiveRunaways(world, saddle, places, care, own, nest, Log);
        care.AttachHome(home.Life);
        runaways.AttachHome(home.Life);
        home.HasActiveRunaway = runaways.Life.HoldsMount;
        care.Ticker.PausesDrain = homeReturn.IsReturning;
        care.RunawayAlertHandler = runaways.HandleAlert;
        care.RunawayHandler = runaways.HandleDue;
        herd.Keeper.VacateHomeBody = (owner, id, pos) => home.Life.VacateForCall(owner, id, isDragon: false, pos);
        herd.Keeper.WaitVacateHomeBody = (owner, id, pos) => home.Life.VacateForCallAsync(owner, id, isDragon: false, pos);
        herd.Keeper.FreedMount += (p, owner, id) => runaways.Life.OnMountFreed(p, owner, id, isDragon: false);
        own.HorseCallPending = herd.Keeper.IsBusy;
        nest.DragonServes = p => own.RideOf(p) is { Serves: true };
        own.BeforeCall = (p, id) => { if (world.CharacterOf(p) is { IsNone: false } key) home.Life.VacateForCall(key, id, isDragon: true, world.PositionOf(p)); };
        own.Freed += (p, id) => { if (world.CharacterOf(p) is { IsNone: false } key) runaways.Life.OnMountFreed(p, key, id, isDragon: true); };
        herd.Saddle.TryFeedOnSneak = care.TryFeedHorseOnSneak;
        nest.TryFeedOnSneak = care.TryFeedDragonOnSneak;
        herd.Manners.Resting = care.IsStayResting;
        nest.Resting = care.IsStayResting;
        Stable.FeedNearest = care.FeedNearestAsync;
        Stable.MarkRunawayArea = runaways.MarkOnMap;
        Events.On<PlayerLeftEvent>(e =>
        {
            care.ForgetPlayer(e.Player.Entity);
            homeReturn.OnPlayerLeft(e.Player.Entity);
        });
        back.Keeper = (p, looks, her, camera, pose) => _own is { } theirs && theirs.Takes(p, looks, her, () => nest.Receives(p, her.Body, camera, pose));
        hunts.NoRoom = p => _own?.MayTame(p);
        hunts.Climbs = p => _own?.MayTame(p) ?? (_rides is { } now ? now.Climb(p, hunts.Lies, () => hunts.Climb(p)) : StableReply.No("ride/not-now"));
        WatchHorseSwitch(CallsHorse);
        herd.Saddle.OthersHoldCamera = p => wild.HoldsCamera(p) || back.HoldsCamera(p) || nest.HoldsCamera(p);
        wild.OthersCarry = p => rides.Carries(p) || own.Carries(p) || AtHarpoon(p);
        herd.Saddle.SitsElsewhere = herd.Keeper.SitsElsewhere = p => wild.Carries(p) || wild.OthersCarry(p);
        var powers = _powers = new ArmorPowers(new LivePowers(world, Log));
        Events.On<EntityDamagedEvent>(Meets);
        Events.On<DayStartedEvent>(_ => country.Book?.Morning());
        Events.On<ServerStoppingEvent>(_ => StopEach(Log.Warn, "World stop",
            ("thinking beside the world", Beside.World.Rests),
            ("what this screen shows", () => _round?.Leaves(() => _springs?.FlushRide())),
            ("music", RidersMusic.Ends),
            ("armor powers", powers.Reset),
            ("tamed dragons", () => EndOwn(own, nest)),
            ("dragon traps", () => EndHunts(hunts, rides, laid, traps)),
            ("wild dragons", () => EndDragons(dragons, sky)),
            ("burnt ground", () => DragonShows.Burnt?.Reset()),
            ("wild refunds stop", country.Stopping),
            ("wild herds", wild.Reset),
            ("wild country", country.Forget),
            ("runaways", runaways.Reset),
            ("home returns", homeReturn.Reset),
            ("home life", home.Reset),
            ("feed trough fills", troughFills.Reset),
            ("mount care", care.Reset),
            ("stable places", places.Reset),
            ("prompts", saddle.Prompts.Forget),
            ("herd", herd.Reset),
            ("world", world.Forget)));
        Context.Tick.Pre += Tick;
        _round = Round();
        // Never raised on a dedicated server. After all that this mod does there itself: a round goes by what this step has come to.
        Client.Tick += Shows;
        Network.Disconnected += LeavesWorld;
    }

    internal static void StopEach(Action<string> warn, string where, params (string Name, Action Stop)[] steps)
    {
        foreach (var (name, stop) in steps)
        {
            try { stop(); }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                warn($"{where}: {name} failed to stop cleanly: {e.Message}");
            }
        }
    }

    /// <summary>Subscribes <paramref name="onSwitch"/> to every horse event that makes a mount the one out with its owner.</summary>
    internal static Action WatchHorseSwitch(Action<HorseMoment> onSwitch)
    {
        HorseEvents.Called += onSwitch;
        HorseEvents.Arrived += onSwitch;
        HorseEvents.Revived += onSwitch;
        return () =>
        {
            HorseEvents.Called -= onSwitch;
            HorseEvents.Arrived -= onSwitch;
            HorseEvents.Revived -= onSwitch;
        };
    }

    private void CallsHorse(HorseMoment moment) => _own?.HorseCalled(moment.Owner);

    // A blow of a rider's own lands: they feel it. Arrows and spells aren't felt, nor is a miss.
    private void Meets(EntityDamagedEvent hit)
    {
        if (hit.Amount <= 0 || (hit.Flags & HitFlags.Healing) != 0 || !hit.Attacks.HasFlag(AttackCategories.Melee) || RiderReach.Weight(hit.OwnerPlayer) is not { } heavy) return;
        if (_herd?.Saddle.Rides.FirstOrDefault(r => r.Rider == hit.OwnerPlayer) is { } ride && hit.Target != ride.Horse.Horse) ride.View?.Meets(heavy);
    }

    public override void OnUnload()
    {
        StopEach(Log.Warn, "Unload",
            ("tick hook", () => Context.Tick.Pre -= Tick),
            ("thinking beside the world", Beside.World.Ends),
            ("screen tick", () => Client.Tick -= Shows),
            ("end of a connection", () => Network.Disconnected -= LeavesWorld),
            ("what this screen shows", () => _round?.Leaves(EndsShown)),
            ("work for the screen", Beside.Screen.Ends),
            ("warm up", WarmUp.End),
            ("window draw hook", () => StableWindow.CantDraw = null),
            ("horse sounds", HorseSounds.Detach),
            ("horse effects", HorseEffects.Detach),
            ("kit", Kit.Detach),
            ("rider ways", RiderWays.Detach),
            ("dragon view", () => DragonShows.Begins(null)),
            ("dragon shows", DragonShows.Detach),
            ("harpoon words", HarpoonWords.Detach),
            ("music", RidersMusic.Ends),
            ("music hook", RidersMusic.Detach),
            ("waters under", WatersUnder.Detach),
            ("saddle aim", SaddleAim.Detach),
            ("storm winds", StormWinds.Detach),
            ("rider reach", RiderReach.Detach),
            ("prompt reach", () => _reach?.Detach()),
            ("armor powers", () => _powers?.Reset()),
            ("tamed dragons", () => EndOwn(_own, _nest)),
            ("dragon traps", () => EndHunts(_hunts, _rides, _laid, _traps)),
            ("wild dragons", () => EndDragons(_dragons, _sky)),
            ("wild refunds stop", () => _country?.Stopping()),
            ("wild herds", () => _wild?.Reset()),
            ("wild country", () => _country?.Forget()),
            ("runaways", () => _runaways?.Reset()),
            ("home returns", () => _homeReturn?.Reset()),
            ("home life", () => _home?.Reset()),
            ("feed trough fills", () => _troughFills?.Reset()),
            ("mount care", () => _care?.Reset()),
            ("stable places", () => _places?.Reset()),
            ("herd", () => _herd?.Reset()),
            ("mount packs", () => _packs?.Dispose()),
            ("stable", Stable.Reset),
            ("horse events", HorseEvents.Reset));

        // Release the old world's references even when a component threw during its last reset.
        (_parts, _reach, _powers, _own, _nest) = (null, null, null, null, null);
        (_dragons, _sky, _rides, _back, _hunts, _traps, _laid) = (null, null, null, null, null, null, null);
        (_wild, _country, _runaways, _homeReturn, _home, _troughFills, _care) = (null, null, null, null, null, null, null);
        (_places, _prompts, _herd, _world) = (null, null, null, null);
        _round = null;
    }

    /// <summary>Milliseconds this mod's last step took. The lab writes it down for every step (lab/README.md).</summary>
    internal static double StepMs { get; private set; }

    private TickInfo _now;
    private double _seconds;
    private (Alone Alone, Action Does)[]? _parts;
    private double _spoke, _longest, _closely;

    private void Tick(in TickInfo tick)
    {
        var began = Stopwatch.GetTimestamp();
        (_now, _seconds) = (tick, tick.ClockDeltaTime.TotalSeconds);
        OneStep.Begins();
        try
        {
            foreach (var (alone, does) in _parts ??= Parts()) alone.Does(does);
        }
        finally { OneStep.Ends(); }
        StepMs = Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        _longest = Math.Max(_longest, StepMs);
        if (StepMs >= JobTimes.LongStep) (_closely, JobTimes.Closely) = (JobTimes.LooksCloser, true);
        else if (_closely > 0 && (_closely -= _seconds) <= 0) JobTimes.Closely = false;
        if ((_spoke += _seconds) >= JobTimes.Every) SaysWhereItsTimeGoes();
    }

    private void SaysWhereItsTimeGoes()
    {
        var jobs = JobTimes.Take();
        foreach (var side in Enum.GetValues<Side>())
            if (JobTimes.Line([.. jobs.Where(j => j.Side == side)], _spoke / 60, side == Side.World ? _longest : null) is { } line) Log.Info(line);
        (_spoke, _longest) = (0, 0);
    }

    /// <summary>One after the other in each step, and each by itself: Kiln switches the whole mod off after five faults in a minute, so a sound that can't be played would take the horses away. The animals
    /// themselves end by their own rules below, and never come this far.</summary>
    private (Alone, Action)[] Parts()
    {
        Alone One(string what) => new(what, () => Log) { Side = Side.World };
        return
        [
            (One("The wind of a dragon's storm"), () => StormWinds.Tick(_now)),
            (One("The horses"), () => Horses(SaddleTick.From(_now))),
            (One("What a horse's armor does"), () => { if (_herd is { } herd) _powers?.Tick(ArmorPowers.Sitting(herd.Saddle.Rides), SaddleTick.From(_now).DeltaSeconds); }),
            (One("The wild animals"), () => Wild(SaddleTick.From(_now))),
            (One("Owed food of the wild animals"), () => _country?.Tick(_seconds)),
            (One("The wild dragons"), () => Dragons(_seconds)),
            (One("The ride on a wild dragon"), () => Rides(_seconds)),
            (One("The traps"), () => Traps(_seconds)),
            (One("The tamed dragons"), () => OwnOnes(_seconds)),
            (One("The places of the mounts"), () => _places?.Tick(_seconds)),
            (One("The fillings of the feed troughs"), () => _troughFills?.Tick(_seconds)),
            (One("The mounts returning home"), () => _homeReturn?.Tick(_seconds)),
            (One("The care of the mounts"), () => _care?.Tick(_seconds)),
            (One("The mounts at home"), () => _home?.Tick(_seconds)),
            (One("Mounts that ran away"), () => _runaways?.Tick(_seconds)),
            (One("The music of the dragon fight and the pegasus"), () => RidersMusic.Tick(_seconds)),
            (One("Freshly raised ground"), () => _world?.WatchFills(_seconds, Held)),
            (One("Burnt ground"), () => Burnt(_seconds)),
            (One("What an animal offers to whoever stands before it"), () => _prompts?.Step()),
            (One("How far one reaches an animal from"), () => { if (_prompts is { } prompts) _reach?.Tick(prompts.Lit); }),
            // Of what only this screen shows, the few questions that Kiln answers on this thread alone, and the stages of the picture that are put in from here. All the rest is in the round (Round).
            (One("Where the player at this screen stands"), () => { if (HasScreen) _place?.Reads(); }),
            (One("How a rider sits"), RiderWays.Tick),
            (One("Aiming from the saddle"), SaddleAim.Tick),
            (One("Striking from the saddle"), RiderReach.Tick),
            (One("How riders and animals lean"), () => _leans?.Tick()),
            (One("How an animal's armor swings"), () => _springs?.Tick()),
            (One("The splashes of an animal in water"), () => _splash?.Tick()),
            (One("The air round a flyer"), () => _air?.Tick()),
            (One("Where the prompts of an animal stand"), () => _promptPlaces?.Tick()),
            (One("What the animals wear"), () => { if (HasScreen) _looks?.Reads(); }),
            (One("The rage of an animal, as it is seen"), () => RagesSeen.Live.Step()),
            (One("The effects of an animal's armor"), () => { if (HasScreen) _show?.Tick(_seconds); }),
            (One("A change in the server's settings"), () => _rules?.Tick(_seconds)),
        ];
    }

    private static bool HasScreen => !Client.IsDedicatedServer;

    /// <summary>What only this screen shows, one after the other in each round (<see cref="ScreenRound"/>). First what the game's own threads touch as well while they draw: it is free again before they get
    /// there, most of the time.</summary>
    private ScreenRound Round()
    {
        Logger? log() => Log;
        double seconds() => _round?.Seconds ?? 0;
        return new(Beside.Screen, log,
        [
            ScreenRound.Job("How an animal swims, as it is seen", log, () => _water?.Step()),
            ScreenRound.Job("The air round a flyer", log, () => _air?.Round()),
            ScreenRound.Job("Which horses are in sight", log, () => _sight?.Round()),
            ScreenRound.Job("How riders and animals lean", log, () => _leans?.Round()),
            ScreenRound.Job("How an animal's armor swings", log, () => _springs?.Round()),
            ScreenRound.Job("The splashes of an animal in water", log, () => _splash?.Round()),
            ScreenRound.Job("How a rider sits", log, RiderWays.Round),
            ScreenRound.Job("Where the prompts of an animal stand", log, () => _promptPlaces?.Round()),
            ScreenRound.Job("What the animals wear", log, () => _looks?.Step(seconds())),
            ScreenRound.Job("The sounds of an animal's armor", log, () => _ears?.Tick(seconds())),
            ScreenRound.Job("The effects of an animal's armor", log, () => _show?.Step(ArmorShow.Now)),
            ScreenRound.Job("The sounds of saddle and bridle", log, () => _tack?.Tick(seconds(), _looks is { AnyWithoutArmor: true })),
            RidersMusic.Played(log),
            .. DragonShows.Shown(log),
        ]);
    }

    private void Shows(in TickInfo tick) => _round?.Step(tick.ClockDeltaTime.TotalSeconds);

    // The player goes back to the menu, where no step comes any more. This is the game's main thread.
    private void LeavesWorld(NetPeer server) => _round?.Leaves(DragonShows.LeftShown);

    /// <summary>The mod goes: all that the round has begun. For whoever owns it (<see cref="ScreenRound.Leaves"/>).</summary>
    private void EndsShown() => StopEach(Log.Warn, "Unload",
        ("ride log", () => _springs?.FlushRide()),
        ("air rush", () => _air?.End()),
        ("swim water", () => _water?.End()),
        ("armor ears", () => _ears?.End()),
        ("armor show", () => _show?.End()),
        ("tack sounds", () => _tack?.End()),
        ("dragon shows", DragonShows.EndShown));

    private int _horseFaults;
    /// <summary>So many bad steps in a row, as many as Kiln allows a mod.</summary>
    private const int MostHorseFaults = 5;

    /// <summary>One's own animals. One bad step is only that; when it doesn't end, whoever sits on one has to get off, and everything else goes on.</summary>
    private void Horses(SaddleTick tick)
    {
        try
        {
            _herd?.Tick(tick);
            _horseFaults = 0;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            if (++_horseFaults == 1) Log.Error(e, "The animals of the players missed a step.");
            if (_horseFaults < MostHorseFaults) return;
            Log.Error(e, "Nobody can call or ride their own animal until the server starts again. Everything else goes on.");
            var herd = _herd;
            _herd = null;
            try { herd?.Reset(); }
            catch (Exception again) when (again is not OutOfMemoryException) { Log.Error(again, "One of the players' animals may be there until the server starts again."); }
        }
    }

    private bool Held(EntityId player) => Sits(player) || AtHarpoon(player) || _traps?.Finishing(player) == true;

    /// <summary>From the accepted prompt until the attachment has come off.</summary>
    private bool AtHarpoon(EntityId player) => _hunts?.Mind?.At(player) is not null || _traps?.AtHarpoon(player) == true;

    /// <summary>They are on one of our animals, or on a dragon, or are getting on or off.</summary>
    private bool Sits(EntityId player) =>
        _herd?.Saddle.Rides.Any(r => r.Rider == player) == true || _wild?.Carries(player) == true || _rides?.Carries(player) == true || _own?.Carries(player) == true;

    /// <summary>The wild animals on the ground, as the dragons below. What goes wrong with one of them only takes that one away (<see cref="WildHerds"/>); this is for all the rest.</summary>
    private void Wild(SaddleTick tick)
    {
        try { _wild?.Tick(tick); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.Error(e, "The wild animals have gone until the server starts again. Everything else goes on.");
            var wild = _wild;
            _wild = null;
            try { wild?.Reset(); }
            catch (Exception again) when (again is not OutOfMemoryException) { Log.Error(again, "One of the wild animals may be there until the server starts again."); }
        }
    }

    /// <summary>The wild dragons, by themselves. Kiln switches a mod off after five errors in a minute, and a mistake of theirs would take the horses and every command along
    /// (a lab, 23 December). So the first one ends the dragons until the server starts again, and says so.</summary>
    private void Dragons(double seconds)
    {
        try
        {
            _sky?.Tick(seconds);
            _dragons?.Tick(seconds);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.Error(e, "The wild dragons have stopped until the server starts again. The horses go on.");
            var (dragons, sky, rides, hunts, laid, traps) = (_dragons, _sky, _rides, _hunts, _laid, _traps);
            // What gives the riders their own view back goes on.
            (_dragons, _sky, _rides, _hunts, _traps, _laid) = (null, null, null, null, null, null);
            EndHunts(hunts, rides, laid, traps);
            EndDragons(dragons, sky);
        }
    }

    /// <summary>A trap stands: the code of the fight is made ready, a little of it in each step.</summary>
    private void Readies()
    {
        if (HuntAhead.Done) return;
        HuntAhead.Step();
        if (HuntAhead.Done) Log.Info(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"The hunt: {HuntAhead.Ready} pieces of its code are ready; the slowest took {HuntAhead.Slowest.Took:0.0} ms ({HuntAhead.Slowest.What})"));
    }

    /// <summary>First whoever has a dragon in hand lets go of it, each for itself: what goes wrong with a trap leaves nobody in the saddle, and neither keeps a dragon's body in the sky.</summary>
    private void EndHunts(Hunts? hunts, DragonRides? rides, LiveTraps? laid = null, LiveHunts? traps = null)
    {
        try { hunts?.Reset(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Log.Error(e, "What is left of a trap is gone when the server starts again."); }
        try { traps?.Forget(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Log.Error(e, "A spear may be there until the server starts again."); }
        // After the hunts: the trap one of them was at is put up again as new.
        try { laid?.Reset(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Log.Error(e, "What is left of the traps players have set up is gone when the server starts again. They get them back then."); }
        try { rides?.Reset(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Log.Error(e, "The rider of a dragon may have to use /horse dragon end or leave the game once."); }
    }

    /// <summary>The wild dragons go. Whatever goes wrong with the record, the body is taken away: else it would hang in the sky until the server starts again.</summary>
    private void EndDragons(WildDragons? dragons, LiveDragons? sky)
    {
        try { dragons?.Reset(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Log.Error(e, "Not everything about the wild dragons got into the world's record."); }
        try { sky?.Forget(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Log.Error(e, "Something of a dragon may be there until the server starts again."); }
    }

    /// <summary>Who sits on one of them. A mistake there ends the rides until the server starts again, and nothing else: a dragon without orders is wild again by itself.</summary>
    private void Rides(double seconds)
    {
        try { _rides?.Tick(seconds); }
        catch (Exception e) when (e is not OutOfMemoryException) { NoMoreRides(e); }
        // By itself, after a mistake too: whoever rode still has to get their own view back.
        try { _back?.Tick(seconds); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            NoMoreRides(e);
            var back = _back;
            _back = null;
            try { back?.Reset(); }
            catch (Exception again) when (again is not OutOfMemoryException) { Log.Error(again, "The view of a dragon's rider comes back by itself, in two minutes at the latest."); }
        }
    }

    private void NoMoreRides(Exception why)
    {
        Log.Error(why, "Nobody can ride a wild dragon until the server starts again. Everything else goes on.");
        var rides = _rides;
        _rides = null;
        EndHunts(null, rides);
    }

    /// <summary>Who lures one into a trap: as with the rides.</summary>
    private void Traps(double seconds)
    {
        try
        {
            _traps?.Tick(seconds);
            _hunts?.Tick(seconds);
            if (_hunts is { Busy: true } or { Looks: true } || _laid is { Any: true }) Readies();
            _laid?.Tick(seconds);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.Error(e, "Nobody can lure a dragon into a trap until the server starts again. Everything else goes on.");
            var (hunts, laid, traps) = (_hunts, _laid, _traps);
            (_hunts, _traps, _laid) = (null, null, null);
            EndHunts(hunts, null, laid, traps);
        }
    }

    /// <summary>The ground they have burnt, all of them together. It is only a picture: a mistake there ends it, and nothing else.</summary>
    private void Burnt(double seconds)
    {
        try { DragonShows.Burnt?.Step(seconds); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.Error(e, "Ground that dragons burn doesn't stay black until the server starts again. Everything else goes on.");
            try { DragonShows.Begins(null); }
            catch (Exception again) when (again is not OutOfMemoryException) { Log.Error(again, "Burnt ground that is there now stays until the players leave the world."); }
        }
    }

    /// <summary>Who flies their own: as with the rides.</summary>
    private void OwnOnes(double seconds)
    {
        try
        {
            _own?.Tick(seconds);
            _nest?.Tick(seconds);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.Error(e, "Nobody can fly their own dragon until the server starts again. Everything else goes on.");
            var (own, nest) = (_own, _nest);
            (_own, _nest) = (null, null);
            EndOwn(own, nest);
        }
    }

    /// <summary>First the riders are off, then their bodies go: neither may keep the other.</summary>
    private void EndOwn(OwnDragons? own, LiveOwnDragons? nest)
    {
        try { own?.Reset(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Log.Error(e, "The rider of a tamed dragon may have to leave the game once."); }
        try { nest?.Forget(); }
        catch (Exception e) when (e is not OutOfMemoryException) { Log.Error(e, "Something of a tamed dragon may be there until the server starts again."); }
    }

    private static (string, Guid)? BodyOf(string creature) =>
        Blocks.Find(creature, Mounts.CreatureOwner(creature)) is CreatureHandle horse ? (horse.Template, horse.Guid) : null;

    [Command("dismount", Description = "Get down from your mount.")]
    private void Dismount(CommandContext c)
    {
        if (c.Source.Player.IsNone) throw new CommandException(Texts.For(EntityId.None, "cmd/players-only"));
        if (_herd is not { } herd) throw new CommandException(Texts.For(c.Source.Player, "horse/not-ready"));
        // Off a wild one they go by letting go, and read there what came of it.
        if (_wild?.LetsGo(c.Source.Player) == true) return;
        if (_own?.RideOf(c.Source.Player) is { Carries: true } dragon)
        {
            if (!dragon.RequestDismount()) c.Reply(Texts.For(c.Source.Player, DragonArmor.Busy));
            return;
        }
        c.Reply(herd.Saddle.Dismount(c.Source.Player).For(c.Source.Player));
    }
}
