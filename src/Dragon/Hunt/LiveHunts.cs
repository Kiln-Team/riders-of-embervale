// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The hunts in the running game.</summary>
internal sealed class LiveHunts(LiveWorld world, LiveDragons sky, WildDragons dragons, Func<EntityId, bool> sits, Logger log) : IHuntsHost
{
    private readonly TrapParts _parts = new(log);
    /// <summary>Whether that belongs to a trap that stands, or did a moment ago.</summary>
    internal bool Keeps(EntityId thing) => _parts.Ours(thing);
    private readonly HashSet<string> _said = [];
    private readonly Queue<EntityId> _cut = [];

    /// <summary>Somebody has hit the knot.</summary>
    internal Action<EntityId> KnotHit { get; set; } = static _ => { };
    /// <summary>Somebody waits for a dragon to ride on it, or does already: that one is theirs.</summary>
    internal Func<bool> Ridden { get; init; } = static () => false;
    /// <summary>The dragon of their own that carries somebody now, whether she is in the air with them, and whether she goes as they steer her there. Null: none does.</summary>
    internal Func<EntityId, (EntityId Dragon, bool Up, bool Drifts)?> OnDragon { get; init; } = static _ => null;

    /// <summary>Every trap that stands somewhere, and those that were taken away while a dragon still wore the net.</summary>
    private readonly List<TrapInTheWorld> _stand = [];
    /// <summary>Whoever finishes one of them, or has just done it.</summary>
    private readonly List<LiveFinish> _finish = [];
    internal bool Finishing(EntityId player) => _finish.Exists(one => one.Holds(player));
    /// <summary>The spears for those that lie dazed, and those that are in a dead one, until her body goes.</summary>
    private readonly List<LiveSpear> _spears = [];

    /// <summary>Before the hunts' own step: what was hit in the game's, and what moves of the traps.</summary>
    internal void Tick(double seconds)
    {
        while (_cut.TryDequeue(out var by)) KnotHit(by);
        foreach (var one in _finish) one.Step(seconds);
        _finish.RemoveAll(static one => one.Rests);
        foreach (var one in _spears) one.Step(seconds);
        _spears.RemoveAll(static one => one.Over);
        for (var i = _stand.Count - 1; i >= 0; i--)
        {
            _stand[i].Step(seconds);
            if (_stand[i].Rests) _stand.RemoveAt(i);
        }
    }

    /// <summary>Nobody asks for a step any more: a spear in a dead dragon would stay in the air when her body goes, and whoever finishes her in the seat.</summary>
    internal void Forget()
    {
        foreach (var one in _finish) one.Forget();
        _finish.Clear();
        foreach (var one in _spears) one.Ends();
        _spears.Clear();
        foreach (var trap in _stand) trap.Harpoons?.Ends(now: true);
    }

    /// <summary>The word of somebody who stands at a harpoon.</summary>
    internal void Hears(EntityId player, HarpoonWord word)
    {
        foreach (var trap in _stand)
            if (trap.Harpoons?.Hears(player, word) == true) return;
        if (word.Looks is not null) HarpoonWords.Answer(player, new(HarpoonCame.TooLate));
    }
    /// <summary>They stand at a harpoon, and it holds them.</summary>
    internal bool AtHarpoon(EntityId player) => _stand.Exists(trap => trap.Harpoons?.Holds(player) == true);

    // ---------------------------------------------------------------------------------------------------------- a place

    public double? Ground(WorldPosition place) => sky.Ground(place);
    public bool? Clear(WorldPosition from, WorldPosition to) => sky.Clear(from, to);
    public WorldPosition? Struck(WorldPosition from, WorldPosition to) => sky.Struck(from, to);
    public bool? Deadly(WorldPosition feet) => sky.Deadly(feet);
    public bool NearBase(WorldPosition place) => sky.FromBase(Flat.Of(place)) < HuntNumbers.FromBase;
    public bool Taken(WorldPosition feet) => sky.FromBase(Flat.Of(feet)) < HuntNumbers.AgainFromBase || _stand.Any(t => t.Stands(feet, HuntNumbers.AgainFromTrap));

    private LiveSolids? _solids;
    internal LiveSolids Solids => _solids ??= new(_parts.Ours, line => Once("solids", line));
    public IHuntLook Around(WorldPosition min, WorldPosition max) => Solids.Begin(min, max);

    public void Blocks(in HuntSolid by) => log.Info(string.Create(CultureInfo.InvariantCulture, $"The hunt: no trap here, {by.Name} is in the way at {by.Min.X:0} {by.Min.Y:0} {by.Min.Z:0}, {by.Max.Y - by.Min.Y:0.0} m high"));

    public (WorldPosition At, Vector3 Looks)? Stance(EntityId player)
    {
        if (world.PositionOf(player) is not { } at) return null;
        foreach (var one in sky.Players(at))
            if (one.Entity == player) return (at, one.Looks);
        return null;
    }

    public StableReply? Refuses(EntityId player) =>
        sits(player) ? StableReply.No("horse/get-down-first")
        : world.TryGetHealth(player, out var health) && (health.Dead || health.Current <= 0) ? StableReply.No("ride/not-now")
        : !Builds ? StableReply.No("dragon-hunt/cant-build")
        // Asked before anything is built: a trap that no dragon can come to is nothing but a bait lost.
        : NoneComes;

    /// <summary>What a trap is made of can be put up here.</summary>
    internal bool Builds => Capabilities.Is("kiln.build") && Kiln.Build.PropScaleAvailable && Capabilities.Is("kiln.spawn");
    internal bool Sits(EntityId player) => sits(player);
    public StableReply? NoneComes => Ridden() ? StableReply.No("admin/dragon-ridden") : dragons.CantCall(DragonVisit.Look);

    // ------------------------------------------------------------------------------------------------------- the dragon

    public StableReply Call(EntityId player) => dragons.Call(player, new(DragonVisit.Look, Height: (int)HuntNumbers.Height));
    public bool Comes => dragons.Lives;
    public IHuntSteed? Lend(string why) => dragons.Lend(why) is { } loan ? new LentDragon(loan, cue => SoundOn(loan.Body, cue), moment => sky.Signs(loan.Body, moment)) : null;

    public IHuntScene Build(HuntTrap trap, EntityId by) => SceneAt(NewTrap(trap, by, _cut.Enqueue), trap, by);
    /// <summary>The pieces of a trap, not yet there.</summary>
    internal TrapInTheWorld NewTrap(HuntTrap trap, EntityId by, Action<EntityId> cut, bool fallen = false)
    {
        TrapInTheWorld made = new(_parts, trap, by, Ground, cut, fallen);
        made.Harpoons = new(world, _parts, trap, by, Ground, made.Leans);
        _stand.Add(made);
        return made;
    }
    /// <summary>A hunt at these pieces, whether they stand already or not.</summary>
    internal IHuntScene SceneAt(TrapInTheWorld pieces, HuntTrap trap, EntityId by) => new LiveScene(this, pieces, trap, by);
    public void Answer(EntityId player, StableReply line) => world.Tell(player, line);
    public ulong Seed() => (ulong)Random.Shared.NextInt64();

    private void SoundOn(EntityId body, DragonCue cue) => BodySounds.Play(body, cue, line => Once(cue.Cue, line));

    private void Once(string about, string line)
    {
        if (_said.Add(about)) log.Warn(line);
    }

    // The filter matches attackers and sources as well as targets. Only a hit ON them is spared.
    internal static IDisposable Kept(IReadOnlyList<EntityId> who, Func<bool> still)
    {
        var filter = EventFilter.ForEntities([.. who]);
        var hits = Events.On<EntityHurtEvent>(e =>
        {
            if (still() && who.Contains(e.Target)) e.Cancel();
        }, filter);
        try
        {
            var falls = Events.On<EntityFallEvent>(e => { if (still()) e.Cancel(); }, filter);
            return new Protection(hits, falls);
        }
        catch
        {
            hits.Dispose();
            throw;
        }
    }

    private sealed class Protection(IDisposable hits, IDisposable falls) : IDisposable
    {
        public void Dispose()
        {
            try { hits.Dispose(); }
            finally { falls.Dispose(); }
        }
    }

    // Drowning and the Shroud bypass both events. Kiln also expires this on its own, even if the hunt stops ticking.
    internal static IDisposable SafeFor(EntityId player, TimeSpan time) =>
        Kiln.Rules.Apply(player, new PlayerRules { Invulnerable = true, FreezeShroudTimer = true }, time);

    /// <summary>One trap, and everybody around it.</summary>
    private sealed class LiveScene(LiveHunts all, TrapInTheWorld pieces, HuntTrap trap, EntityId by) : IHuntScene
    {
        /// <summary>Whoever is so near to the bait reads what happens, and whoever built it.</summary>
        private const double Reads = 120;

        private readonly TrapInTheWorld _trap = pieces;
        private EntityId _dragon;

        public EntityId Dragon { set => _trap.Dragon = _dragon = value; }
        private readonly LiveDown _down = new(all.Sky, all._parts, by, all.Once, all.Say);
        public void Offers(HuntOffer? offer) => _down.Offers(_dragon, trap.Bait, offer);
        public IFinishStage? Finisher(EntityId player)
        {
            // Without a seat that a mod steers there is no scene, and none for somebody who sits on something already.
            var why = !Capabilities.Is("attachments.player") || !Capabilities.Is("creature_control.flight.ridden") ? "this game can't lead them"
                : all.Sits(player) ? "they sit on something"
                // With the clip there is a spear, and nobody strikes with empty hands.
                : HuntClips.Slain is not null && _spear is null or { Over: true } ? "there is no spear" : null;
            if (why is not null)
            {
                all.Log.Info($"The hunt: {all.Sky.NameOf(player)} finishes her: no scene, {why}");
                return null;
            }
            LiveFinish made = new(all.TheWorld, all.Sky, _dragon, player, _spear, all.Log, line => all.Once("finish", line));
            all._finish.Add(made);
            return made;
        }
        public void Lies(double left) => _down.Lies(left, Around().Select(p => (p.Entity, p.At)));
        public IReadOnlyList<Vector3> Throwers => _trap.Harpoons?.Feet ?? [];
        public bool Sits(EntityId player) => all.Sits(player);
        public void AnswerShot(EntityId player, HarpoonReply reply) => HarpoonWords.Answer(player, reply);
        public void Harpoons(HuntMind? mind, double seconds) => _trap.Harpoons?.Goes(mind, _dragon, seconds);
        public void ComesDownTo(Vector3? feet) => _down.ComesDownTo(feet is { } there ? At(there) : null, feet is null ? [] : Near());
        /// <summary>Whoever is in it once more; nobody the first time.</summary>
        private IReadOnlyCollection<EntityId> _again = [];
        public void Again(IReadOnlyCollection<EntityId> who) => _again = who;
        public bool? Builds() => _trap.Builds();
        public void Remove()
        {
            _shelter.Ends();
            _bar.Ends();
            _trap.Remove();
            _earth?.Ends();
            _earth = null;
        }

        private LiveHuntGround? _earth;
        public IHuntGroundWorld? Earth => _earth ??= new(all.TheWorld, all.Sky, (min, max) => all.Solids.Begin(min, max, apart: true), trap.Bait, _dragon, all.Log);
        public void Shows(HuntStage stage, double seconds, bool rages, HuntHigh high)
        {
            if (stage == HuntStage.Over) _shelter.Ends();
            else _shelter.Step();
            _bar.Step(_dragon, stage, seconds, rages, high);
            Spears(stage);
            // What she burns here stays as long as this is said.
            if (stage != HuntStage.Over) DragonShows.Burnt?.Hunts(trap.Bait);
        }
        private LiveSpear? _spear;
        /// <summary>It is there, unseen, as long as she can be finished. Once it is in her it goes with her body, whatever becomes of the hunt.</summary>
        private void Spears(HuntStage stage)
        {
            if (stage == HuntStage.Dazed && _spear is null && HuntClips.Slain is not null && Rules.CanBeBeaten && LiveSpear.Can) all._spears.Add(_spear = new(all.TheWorld, _dragon, all.Log));
            else if (_spear is { Struck: false } spear && (stage is not (HuntStage.Dazed or HuntStage.Finishes) || !Rules.CanBeBeaten))
            {
                spear.Ends();
                _spear = null;
            }
        }
        private readonly HuntShelter _shelter = new(static () => Environment.TickCount64 / 1000.0, Kept, line => all.Once("shelter", line), SafeFor);
        public bool CatchUp(EntityId who, double left) => DragonShows.CatchUp(_dragon, who, left);
        public void Shelters(IReadOnlyList<EntityId> who, double seconds, double after) => _shelter.For(who, seconds, after);
        // One for each hunt: whoever is far from this dragon may stand near another.
        private readonly DragonBossBar _bar = new(new LiveBossHost(all.TheWorld));
        public void Net(HuntNet net) => _trap.Net(net);
        public void BaitIsEaten() => _trap.BaitIsEaten();

        public DragonRules Rules => all.Rules;
        public bool IsSentFar => all.Sky.IsSentFar;
        public IReadOnlyList<DragonVisitor> Players() => all.Players(trap.Bait);
        public bool Sneaks(EntityId player) => PlayerStates.Read(player) is { } now && (now.Is(PlayerStateId.InSneakMode) || now.Is(PlayerStateId.Sneaking));
        public bool? Clear(Vector3 from, Vector3 to) => all.Clear(At(from), At(to));
        public void Lands(in HuntHit hit, Action<HuntThrow> became) => all.Lands(_dragon, hit, At(hit.From), became);
        public void Lands(in HuntHit hit, Action<HuntThrow> became, Func<Vector3, HuntThrow, float, (HuntThrow How, Vector3 Way)> flies) =>
            all.Lands(_dragon, hit, At(hit.From), became, (at, how, looks) => flies(Off(at), how, looks));
        public bool NearBase(Vector3 at, float within) => all.Sky.FromBase(Flat.Of(At(at))) < within;
        public IReadOnlyList<HuntMount> Mounts() => all.Mounts(trap.Bait);
        public void Lands(in HuntKnock knock) => all.Lands(_dragon, knock);
        public long Clock => StormWinds.Ago(0);
        public void Blows(EntityId who, StormBlown? blown) => StormWinds.Blows(who, blown);
        public void Laid(Vector3 middle, float radius, Func<Vector3, float?> high) =>
            DragonShows.Burnt?.Laid(At(middle), radius, at => high(new((float)(at.X - trap.Bait.X), (float)(at.Y - trap.Bait.Y), (float)(at.Z - trap.Bait.Z))) is { } up ? trap.Bait.Y + up : null);
        public StormPace Pace(EntityId player) => PaceOf(player);
        public void Landed(in HuntHit hit, DragonDoes what) => all.Sky.Landed(new(_dragon, hit.Who, what, hit.Way, (float)hit.Share, hit.Throws >= HuntThrow.Down));
        public void Sounds(DragonCue cue) => all.SoundOn(_dragon, cue);
        public void Say(string line) => all.Say(line);

        public void Does(in HuntSign sign)
        {
            if (sign.What == DragonDoes.Breath) all.Sky.Breathes(_dragon, sign.Phase, sign.Seconds, sign.Way.Y switch { < -0.9f => (HuntNumbers.BellyMouth, HuntNumbers.BellyDown), < -0.5f => (HuntNumbers.FireMouth, HuntNumbers.FireDown), _ => null });
            // What burns there stays there when she goes on.
            else all.Sky.Does(new(sign.What, sign.Phase, sign.What == DragonDoes.GroundBurns ? EntityId.None : _dragon, At(sign.At), sign.Way, sign.Reach, sign.Hard, sign.Seconds, sign.What is DragonDoes.GroundBurns or DragonDoes.Erupts));
        }

        public void Cloud(FireCloud fire) => all.Sky.Clouds(new(_dragon, At(fire.Root), fire));
        public void CloudEnds() => all.Sky.CloudEnds(_dragon);

        public void Tell(HuntNews news, EntityId who)
        {
            var line = StableReply.Done(news switch
            {
                HuntNews.Comes => "dragon-hunt/comes",
                HuntNews.Listens => "dragon-hunt/listens",
                HuntNews.HeardYou => "dragon-hunt/heard-you",
                HuntNews.NetHolds => "dragon-hunt/net-holds",
                HuntNews.Hunts => "dragon-hunt/hunts",
                HuntNews.Dazed => "dragon-hunt/dazed",
                HuntNews.TornLoose => "dragon-hunt/torn-loose",
                HuntNews.CameTo => "dragon-hunt/came-to",
                HuntNews.CantBeKilled => "dragon-hunt/cant-be-killed",
                HuntNews.FellEarly => "dragon-hunt/fell-early",
                HuntNews.ComesDown => "dragon-hunt/comes-down",
                HuntNews.DownAgain => "dragon-hunt/down-again",
                HuntNews.TooFar => "dragon-hunt/too-far",
                _ => "dragon-hunt/flew",
            });
            if (!who.IsNone) all.Answer(who, line);
            else
                foreach (var one in Near()) all.Answer(one, line);
        }

        private IEnumerable<EntityId> Near() => Around().Select(p => p.Entity);
        private IEnumerable<DragonVisitor> Around() => Players().Where(p => p.Entity == by || p.At.Length() < (_again.Contains(p.Entity) ? HuntNumbers.AgainReads : Reads));

        private WorldPosition At(Vector3 off) => new(trap.Bait.X + off.X, trap.Bait.Y + off.Y, trap.Bait.Z + off.Z);
        private Vector3 Off(WorldPosition at) => new((float)(at.X - trap.Bait.X), (float)(at.Y - trap.Bait.Y), (float)(at.Z - trap.Bait.Z));
    }

    private LiveWorld TheWorld => world;
    private LiveDragons Sky => sky;
    private Logger Log => log;
    private DragonRules Rules => sky.Rules;
    private IReadOnlyList<DragonVisitor> Players(WorldPosition from) => [.. sky.Players(from).Select(p => OnDragon(p.Entity) is { } on ? p with { Dragon = on.Dragon, Flies = on.Up, Drifts = on.Drifts } : p)
        // Whoever hangs on a harpoon isn't on the ground for the game, and yet they stand there.
        .Select(p => AtHarpoon(p.Entity) ? p with { Flies = false, Holds = false } : p)];
    private void Say(string line) => log.Info($"The hunt: {line}");
    public void SayOfRide(string line) => log.Info($"The dragon: {line}");

    /// <summary>What her blow does to somebody. As a hit of its kind, so that armor and shields count as against any other foe; how hard it has to be for that is worked back from the armor they wear (<see cref="HuntHarm"/>).</summary>
    private void Lands(EntityId body, HuntHit hit, WorldPosition from, Action<HuntThrow> became, Func<WorldPosition, HuntThrow, float, (HuntThrow How, Vector3 Way)>? flies = null)
    {
        _ = Strike();

        async Task Strike()
        {
            // Whatever becomes of it, she is told: somebody whom it didn't throw is nobody she has to spare.
            var did = HuntThrow.None;
            try
            {
                // Whoever stands at a harpoon and is thrown is let go first: nothing can throw them while it holds them.
                if (hit.Throws >= HuntThrow.Shoves) await LeavesHarpoon(hit.Who);
                var seated = Sits(hit.Who);
                // One that throws takes them out of the saddle first, and lands on them as on anybody on foot.
                ThrownOff? off = seated && HuntUnseats.First(hit, Guards(hit.Who)) ? world.Herd.Saddle.ThrowsOff(hit.Who, body) : null;
                if (off is not null && await LetsGo(hit.Who)) seated = false;
                if (!world.TryGetHealth(hit.Who, out var health) || health.Dead || health.Max <= 0) return;
                var kind = hit.Burns ? DamageType.Fire : hit.Blow is HuntBlow.Bite or HuntBlow.BiteLeft or HuntBlow.BiteRight or HuntBlow.Snaps or HuntBlow.Lunge or HuntBlow.RageLeft or HuntBlow.RageRight ? DamageType.Pierce : DamageType.Blunt;
                var points = Armor(hit.Who, kind);
                var wants = health.Max * HuntHarm.Takes(hit.Share, points, hit.Burns, Rules.Hurts) * (seated ? 1 : off?.Lets ?? 1);
                var falls = !seated && off is { Up: true };
                // Knocked over where they stand: a fall of our own. In the air and in water the game's own answer has to do.
                var topples = hit.Throws == HuntThrow.Down && !seated && !falls && PlayerStates.Read(hit.Who) is { } now && now.Is(PlayerStateId.Grounded) && !Wet(now);
                var landed = await Combat.DamageOfKind(hit.Who, HuntHarm.Raw(wants, points), kind, body, new DamageOptions
                {
                    Blockable = hit.Blocks, BlockFrom = hit.Blocks ? from : null,
                    Reaction = seated || falls || topples ? HitReaction.None : hit.Throws switch { HuntThrow.Nudges => HitReaction.Light, HuntThrow.Shoves => HitReaction.Medium, HuntThrow.Down => HitReaction.Heavy, _ => HitReaction.None },
                });
                // Burning ground asks twice a second, for everybody in it: of that there is no line.
                if (!hit.Lingers)
                    log.Info(landed.Ok ? string.Create(CultureInfo.InvariantCulture, $"The hunt: her {hit.Blow} hit {sky.NameOf(hit.Who)}{(landed.Blocked ? " behind a guard" : "")}, who had {landed.HealthBefore} of {health.Max} health and has {landed.HealthAfter} ({wants:0} wanted through {points:0} points of armor), {hit.Throws}{(off is null ? "" : seated ? ", and the saddle didn't let go of them" : falls ? ", out of the saddle in the air" : ", out of the saddle")}")
                        : $"The hunt: her {hit.Blow} did nothing to {sky.NameOf(hit.Who)}: {landed.Reason}");
                if (!landed.Ok) return;
                var (how, way, left) = (hit.Throws, hit.Way, landed.HealthAfter);
                if (landed.Blocked)
                {
                    // The guard held, and cost them strength; but all of her behind it still hurts and drives them back.
                    (how, way) = hit.Guarded;
                    if ((int)Math.Round(wants * HuntHarm.PastShield) is > 0 and var past
                        && await Combat.Damage(hit.Who, past, body, new DamageOptions { Reaction = seated || falls || how != HuntThrow.Shoves ? HitReaction.None : HitReaction.Medium }) is { Ok: true } more) left = more.HealthAfter;
                }
                // Whoever died of it lies as the game lays them down.
                if (left <= 0) return;
                if (seated)
                {
                    // They held a guard up and it didn't hold. Whoever would only be knocked over stands beside their mount then.
                    if (!HuntUnseats.After(how, landed.Blocked) || off is not null || (off = world.Herd.Saddle.ThrowsOff(hit.Who)) is null || !await LetsGo(hit.Who) || how == HuntThrow.Down) return;
                    falls = off is { Up: true };
                }
                // Up there nothing more has to throw them: they fall, and can open their glider.
                did = falls ? HuntThrow.Down : how is HuntThrow.Near or HuntThrow.Far || how == HuntThrow.Down && topples ? Throws(hit.Who, how, way, landed.Blocked, flies) : how;
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException or NotSupportedException) { Once("harm", $"A dragon's blow does nothing here: {e.Message}"); }
            finally { became(did); }
        }
    }

    private static bool Guards(EntityId who) => PlayerStates.Read(who) is { } now && (now.Is(PlayerStateId.InputBlock) || now.Is(PlayerStateId.Blocking));

    /// <summary>Waits until the seat has let go of somebody. False: it doesn't.</summary>
    private async Task<bool> LetsGo(EntityId who)
    {
        for (var until = Environment.TickCount64 + (long)(HuntUnseats.Most * 1000); Sits(who);)
        {
            if (Environment.TickCount64 > until) return false;
            await world.NextStep();
        }
        return true;
    }

    /// <summary>Waits until no harpoon holds them any more: that takes a step or two.</summary>
    private async Task LeavesHarpoon(EntityId who)
    {
        for (var until = Environment.TickCount64 + 500; _stand.Exists(trap => trap.Harpoons?.Throws(who) == true) && Environment.TickCount64 < until;) await world.NextStep();
    }

    /// <summary>So far from the bait she and what she does can come.</summary>
    private const double MountsWithin = 150;

    /// <summary>The players' own mounts around a place. A wild one that somebody tames isn't theirs yet, and the dragons that somebody rides are left out of it.</summary>
    private IReadOnlyList<HuntMount> Mounts(WorldPosition from)
    {
        var saddle = world.Herd.Saddle;
        List<HuntMount> all = [];
        foreach (var body in saddle.Bodies)
        {
            if (world.PositionOf(body.Horse) is not { } at || at.DistanceTo(from) > MountsWithin) continue;
            var ride = saddle.Rides.FirstOrDefault(r => r.Horse.Horse == body.Horse);
            all.Add(new(body.Horse, new((float)(at.X - from.X), (float)(at.Y - from.Y), (float)(at.Z - from.Z)))
            {
                Owner = world.PlayerOf(body.Owner),
                Rider = ride?.Rider ?? EntityId.None,
                Up = world.TryGetHealth(body.Horse, out var health) && health is { Dead: false, Current: > 0 },
                AtBase = sky.FromBase(Flat.Of(at)) <= 0,
                Flies = ride is { Up: true },
                Guards = ride is { Guards: true },
                Pace = new((float)(body.Mount.Reins.Canter * body.Numbers.Speed), (float)(body.Mount.Reins.Gallop * body.Numbers.Speed)),
            });
        }
        return all;
    }

    /// <summary>What her blow does to a mount.</summary>
    private void Lands(EntityId dragon, in HuntKnock knock)
    {
        try
        {
            var (blow, share, hurts) = (knock.Blow, knock.Share, Rules.Hurts);
            var gone = world.Herd.Saddle.Struck(knock.Mount, dragon, through => HuntHarm.OnMount(share, hurts, through), knock.Way, !knock.Lingers, knock.Burns);
            if (!knock.Lingers) log.Info(string.Create(CultureInfo.InvariantCulture, $"The hunt: her {blow} hit the mount {knock.Mount}, {gone:0.00} of its health{(knock.Way == default || gone <= 0 ? "" : ", and shoves it as soon as nobody sits on it")}"));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("mounts", $"A dragon's blow does nothing to a mount here: {e.Message}"); }
    }

    /// <summary>What their armor takes off a blow, in points: what is worn against all of its sort, and what against this kind alone.</summary>
    private double Armor(EntityId who, DamageType kind)
    {
        if (!Capabilities.Is("kiln.players") || Kiln.Players.Find(who) is not { InGame: true } player) return 0;
        double Points(AttributeId id) => player.Attribute(id)?.Value ?? 0;
        return kind == DamageType.Fire ? Points(GameAttributes.ArmorPoints_Magical) + Points(GameAttributes.ArmorPoints_Fire)
            : Points(GameAttributes.ArmorPoints_Physical) + Points(kind == DamageType.Pierce ? GameAttributes.ArmorPoints_Pierce : GameAttributes.ArmorPoints_Blunt);
    }

    /// <summary>The game's own two speeds of a player, with all that they wear, have eaten and have learnt in them.</summary>
    private static StormPace PaceOf(EntityId who)
    {
        if (!Capabilities.Is("kiln.players") || Kiln.Players.Find(who) is not { InGame: true } player) return StormPace.Player;
        float Is(AttributeId speed, float usual) => player.Attribute(speed)?.Value is >= 2 and <= 40 and var fast ? (float)fast : usual;
        var runs = Is(GameAttributes.Movement_Run, StormPace.Player.Runs);
        return new(runs, Math.Max(runs + 0.5f, Is(GameAttributes.Movement_Sprint, StormPace.Player.Sprints)));
    }

    private static bool Wet(PlayerSnapshot now) => now.Is(PlayerStateId.FloatingOnWater) || now.Is(PlayerStateId.UnderWater);

    private HuntThrow Throws(EntityId who, HuntThrow how, Vector3 way, bool blocked, Func<WorldPosition, HuntThrow, float, (HuntThrow How, Vector3 Way)>? flies)
    {
        if (World.Transform(who) is not { } stands) return HuntThrow.None;
        var now = PlayerStates.Read(who);
        var (swims, grounded) = (now is not null && Wet(now), now is not null && now.Is(PlayerStateId.Grounded));
        var looks = (float)stands.YawDegrees;
        var picked = HuntThrows.Pick(how, way, looks, blocked, swims, grounded, throws => flies is not null ? flies(stands.Position, throws, looks) : (throws, way));
        if (picked is not { } play) return blocked ? HuntThrow.Shoves : HuntThrow.None;
        var played = Abilities.TryPlaySequence(who, play.Sequence, SequenceOptions.Default);
        if (played != SequencePlayResult.Started) Once($"throw {played}", $"Her blow throws nobody here: {played}");
        else if (!swims && play.How >= HuntThrow.Near) _ = Watches(who);
        return played == SequencePlayResult.Started ? play.How : HuntThrow.None;
    }

    private readonly Dictionary<EntityId, HuntAirborne> _flights = [];

    /// <summary>Goes with somebody through the air: the sequence waits for the ground however long that takes, and over an edge or in water nobody shall lie on their back.</summary>
    private async Task Watches(EntityId who)
    {
        if (_flights.TryGetValue(who, out var flies))
        {
            flies.Again();
            return;
        }
        flies = _flights[who] = new();
        try
        {
            for (var last = Environment.TickCount64; ;)
            {
                await world.NextStep();
                var (took, runs) = ((Environment.TickCount64 - last) / 1000.0, Abilities.SequenceOf(who));
                last = Environment.TickCount64;
                if (PlayerStates.Read(who) is not { } now || now.Is(PlayerStateId.Dead)) return;
                var goes = flies.Step(took, runs is { } one && HuntThrows.IsFlight(one.Sequence) ? one.TriggerTime : null, now.Is(PlayerStateId.Grounded), Wet(now));
                if (flies.ComesDown) SoundOn(who, DragonKinds.ComesDown);
                switch (goes)
                {
                    // Just after the landing the sequence lets nothing take its place, and the game doesn't say so: then again in the next step.
                    case HuntFlight.Breaks: Abilities.TryPlaySequence(who, HuntThrows.Falls, SequenceOptions.Default); break;
                    case HuntFlight.Over:
                        if (flies.Breaks is { } breaks)
                            log.Info(string.Create(CultureInfo.InvariantCulture, $"The hunt: {sky.NameOf(who)} {(breaks.Wet ? "came into water" : breaks.Stood ? "slipped off the ground" : "found no ground")} {breaks.Since:0.00} s after the blow, and falls {flies.Since:0.00} s after it"));
                        return;
                }
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException or NotSupportedException or OperationCanceledException) { Once("watch", $"Nobody watches over whoever is thrown: {e.Message}"); }
        finally { _flights.Remove(who); }
    }
}

/// <summary>A sound of hers from her body, so that it goes with her.</summary>
internal static class BodySounds
{
    /// <summary>The voice of her fire, that comes up under its lighting (<see cref="DragonKinds.TakesOver"/>).</summary>
    internal static SoundHandle Fire(SoundId id, EntityId body)
    {
        var loud = Math.Clamp(HorseSounds.Volume(), 0f, 1f);
        var voice = Sound.PlayLoopOn(id, body, loud * 0.02f, (float)DragonKinds.Breath.Reach);
        Sound.SetVolume(voice, loud, TimeSpan.FromSeconds(DragonKinds.TakesOver));
        return voice;
    }

    internal static void Play(EntityId body, DragonCue cue, Action<string> fails)
    {
        var volume = Math.Clamp(HorseSounds.Volume(), 0f, 1f);
        if (volume <= 0) return;
        try { if (Sound.Available) Sound.PlayOn(cue.Id, body, volume); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { fails($"A sound of the dragon isn't played ({cue.Cue}): {e.Message}"); }
    }
}
