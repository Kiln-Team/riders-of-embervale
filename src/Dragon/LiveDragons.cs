// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The running game, for the wild dragons.</summary>
/// <param name="show">Who shows their clips, where a body may come over from others (<see cref="Give"/>); null: its own.</param>
internal sealed class LiveDragons(LiveWorld world, Logger log, HorseShow? show = null) : IDragonsHost
{
    private const long AsksAgainMs = 1000, SaysWhyMs = 60_000, SettledMs = 1000, StartsMs = 10_000;
    /// <summary>Seconds between two looks into the sky over a player, and between two at which of the shroud's creatures are near.</summary>
    private const double SkyEvery = 0.2;
    /// <summary>Seconds a look into the sky over a creature is good for, and the most of them in one step.</summary>
    private const double SkyLasts = 5;
    private const int SkiesPerStep = 8;
    /// <summary>A level needs a few steps until the game has made health out of it; then it has to stay the same for so many.</summary>
    private const int LevelTakes = 10, LevelStays = 5;

    private sealed class Body(EntityRef entity) : OurBody(entity)
    {
        internal IDisposable? Hits;
        internal ControlLeaseId? Lease;
        /// <summary>Somebody else's right to steer it, which counts instead of ours.</summary>
        internal ControlLeaseId? Rider;
        /// <summary>That right came with a seat, and ours is back by itself as soon as it is over.</summary>
        internal bool Lent;
        /// <summary>Whoever has that seat is on their way out of it. Until they are, it stays as it lies.</summary>
        internal bool Still;
        /// <summary>How it lay as that began, how it lies for the one step before they are let go, and in which step it was told so (<see cref="LeansFor"/>).</summary>
        internal Quaternion Lay;
        internal Quaternion? Leans;
        internal long? Leant;
        internal long AsksAt;
        /// <summary>As of the last <see cref="Look"/>.</summary>
        internal ControlLeaseSnapshot? Now;
        internal FlightReading Flight;
        internal WorldPosition Feet;
        internal Quaternion Attitude = Quaternion.Identity;
        internal bool Flew, Down;
        internal int LevelFor, SameFor, Natural;
        /// <summary>The numbers of its graph (<see cref="DragonKinds.Numbers"/>), and when one that was refused is asked for again.</summary>
        internal readonly AnimationLease?[] Numbers = new AnimationLease?[DragonKinds.Numbers.Count];
        internal readonly double[] AsksFor = new double[DragonKinds.Numbers.Count];
        internal double Shown;
        /// <summary>The clip it shows, when that began, and up to which second of it its feet have been heard.</summary>
        internal DragonClip? Clip;
        internal double ClipSince, ClipHeard;
        /// <summary>Whether somebody sits on it, 0 or 1; null: it was never ridden.</summary>
        internal double? Sat;
        internal bool Beaten, Shielded, Died;
        /// <summary>Times the size it is made in: what is wanted, and what the game has been told.</summary>
        internal float Size = 1, Told = 1;
        /// <summary>What one can hit of it besides its trunk. Null: nobody may hit it now.</summary>
        internal HungTargets? Targets;
        // What she does in the air, for what she stirs up below.
        internal readonly WildMoments Moments = new();
        internal double MovedAt = double.NaN, WetAt = double.NegativeInfinity, Wet;
    }

    private sealed class Near
    {
        internal readonly DragonAround Around = new();
        internal double SkyAt;
    }

    private readonly Dictionary<EntityId, Body> _bodies = [];
    private readonly Dictionary<EntityId, Near> _near = [];
    /// <summary>What dead ones left and lies about now.</summary>
    private readonly Dictionary<EntityId, EntityRef> _things = [];
    private readonly HorseShow _show = show ?? new(log, "A dragon");
    internal HorseShow Clips => _show;
    private readonly List<(double At, WorldPosition Place, float Yaw)> _flames = [];
    private readonly Dictionary<EntityId, (bool Free, double Until)> _skies = [];
    private readonly HashSet<string> _said = [];
    /// <summary>Whose character it was that hit one: who leaves the game and comes back is another entity then.</summary>
    private readonly Dictionary<EntityId, CharacterKey> _fighters = [];
    private IReadOnlyList<(EntityId Entity, WorldPosition Ear, Vector3 Looks)> _ears = [];
    private IReadOnlyList<(EntityId Entity, bool Boss)> _foes = [];
    private readonly Around _around = new(new("The search for creatures round a wild dragon", () => log), CreaturesNear);
    private IReadOnlyList<PlayerBase> _bases = [];
    private readonly List<WorldPosition> _starts = [];
    private DragonBook? _book;
    /// <summary>One more with each <see cref="Forget"/>: a body that was asked for before that is nobody's.</summary>
    private int _era;
    /// <summary>Who breathes fire now, or draws breath for it.</summary>
    private EntityId _jetOf;
    private float _jetBurns;
    private (Vector3 Mouth, float Below) _jetAim;
    private SoundHandle _breath = SoundHandle.None, _fire = SoundHandle.None;
    private double _clock, _foesAt = -1;
    /// <summary>The server's Kiln would set her upright in the step in which somebody is let out of the seat (<see cref="LetGoLean"/>).</summary>
    private readonly bool _levels = Levels(log);
    /// <summary>Which step this is.</summary>
    private long _step;
    /// <summary>Whose jet it is, and when the loop of its voice begins: once its lighting is over.</summary>
    private (EntityId Body, double At)? _breathes;
    private long _missingSince, _basesAt, _startsAt;

    /// <summary>What of a hit may reach one (<see cref="WildDragons.Hit"/>).</summary>
    internal Func<EntityId, EntityId, double, WorldPosition?, double?, bool, double?> Hit { get; set; } = static (_, _, _, _, _, _) => null;

    /// <summary>What is seen and felt of all this besides its body.</summary>
    internal IDragonShow Shows { get; set; } = new NoDragonShow();

    /// <summary>Who fells the trees that wild ones fly into and burn. Null: they stand.</summary>
    internal OwnTrees? Fells { get; set; }

    public DragonRules Rules => Settings.Rules.Dragons;
    public ulong Seed() => (ulong)Random.Shared.NextInt64();
    public void Say(string line) => log.Info(line);

    /// <summary>Tells the show. A mistake there costs what is seen, never the dragon.</summary>
    private void Seen(Action<IDragonShow> tells)
    {
        try { tells(Shows); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Error(e, "The effects of the dragons are off until the server starts again.");
            var show = Shows;
            Shows = new NoDragonShow();
            try { show.Stop(); }
            catch (Exception again) when (again is not OutOfMemoryException) { log.Warn($"Some effect of a dragon may stay: {again.Message}"); }
        }
    }

    internal void Does(DragonSign sign) => Seen(show => show.Does(sign));
    internal void Landed(DragonLanded blow) => Seen(show => show.Landed(blow));
    internal void Clouds(DragonCloud cloud) => Seen(show => show.Cloud(cloud));
    internal void CloudEnds(EntityId body) => Seen(show => show.CloudEnds(body));
    internal void Finishes(EntityId body, double? at) => Seen(show => show.Finishes(body, at));

    // ----------------------------------------------------------------------------------------------------------- the record

    public DragonBook? Book
    {
        get
        {
            // Once it is there it stays: a visit doesn't end because Kiln has something to look up again.
            if (_book is { } book) return book;
            if (!world.Ready) return null;
            var now = Environment.TickCount64;
            if (_missingSince == 0) _missingSince = now;
            if (Missing() is { } why)
            {
                // Some of it is only there a little after the world is.
                if (now - _missingSince > SaysWhyMs) Once("missing", $"No wild dragons here: {why}.");
                return null;
            }
            try { return _book = new DragonBook(WorldData.Get<WildDragonsRecord>("dragons"), Seed()); }
            catch (Exception e) when (e is InvalidDataException or InvalidOperationException or KilnUnavailableException)
            {
                Once("record", $"No wild dragons here, what the world has saved of them can't be read: {e.Message}");
                return null;
            }
        }
    }

    private static string? Missing()
    {
        foreach (var name in DragonBook.Names)
            if (Blocks.Find(DragonKinds.CreatureOf(name), HorseKinds.ModId) is not CreatureHandle) return $"their body {name} is missing";
        if (!Capabilities.Is("kiln.creatures") || !Kiln.Creatures.Available || !Spawn.Available) return "Kiln can't make creatures";
        if (!CreatureControl.Available || !Capabilities.Is("creature_control") || !Capabilities.Is("creature_control.flight")) return "Kiln can't fly creatures";
        if (!Capabilities.Is("queries.ground") || !Capabilities.Is("queries.voxel_ray") || !Capabilities.Is("queries.shroud")) return "Kiln can't look at the land";
        if (!Capabilities.Is("kiln.combat") || !Combat.Available) return "Kiln can't deal damage";
        return PlayerStates.Available ? null : "Kiln doesn't know what players do";
    }

    private bool? _sentFar;
    /// <summary>
    /// The server sends her to players up to 200 m away, not only up to 100 m. The creature she is made from gets that before the game starts (blocks/dragon-far.json), and her own template has it only if that was so when Kiln made her out
    /// of it: then the game has noted it for her too. Nothing of ours says it on her own template, where it would come too late.
    /// </summary>
    internal bool IsSentFar => _sentFar ??= AreSentFar();

    private bool AreSentFar()
    {
        foreach (var name in DragonBook.Names)
        {
            var why = "it isn't there";
            try
            {
                if (Blocks.Find(DragonKinds.CreatureOf(name), HorseKinds.ModId) is CreatureHandle { Guid: var id } && Content.Templates.Get(id) is { } made && made.Get("farCulling").Bool) continue;
                why = "it doesn't say so";
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException or NotSupportedException) { why = e.Message; }
            log.Warn($"The dragon {name} is sent to players up to 100 m away only ({why}): in a hunt she flies smaller rounds, so that nobody loses sight of her.");
            return false;
        }
        return true;
    }

    /// <summary>The world ends: nothing here is true in the next one.</summary>
    internal void Forget()
    {
        _sentFar = null;
        _era++;
        foreach (var body in _bodies.Keys.ToArray()) Remove(body);
        StopJet();
        BurntOut();
        Seen(static show => show.Stop());
        Wash?.Forget();
        _fighters.Clear();
        _near.Clear();
        _skies.Clear();
        _things.Clear();
        _starts.Clear();
        _said.Clear();
        (_book, _ears, _foes, _bases, _foesAt, _missingSince, _basesAt, _startsAt) = (null, [], [], [], -1, 0, 0, 0);
        _around.Forget();
    }

    internal void Tick(double seconds)
    {
        _clock += seconds;
        _step++;
        foreach (var mine in _bodies.Values) mine.Targets?.Step(seconds, mine.Ref);
        if (_breathes is { } jet && jet.At <= _clock)
        {
            _breathes = null;
            _breath = Loop(DragonKinds.Breath, id => BodySounds.Fire(id, jet.Body));
        }
        for (var i = _flames.Count - 1; i >= 0; i--)
        {
            if (_flames[i].At > _clock) continue;
            var (_, place, yaw) = _flames[i];
            Does(new(DragonDoes.GroundBurns, DragonPhase.Now, EntityId.None, place, new(MathF.Sin(yaw), 0, MathF.Cos(yaw)), (float)DragonNumbers.StripWide, Seconds: (float)DragonNumbers.StripBurns));
            _flames.RemoveAt(i);
        }
        if (_bodies.Count > 0) Seen(show => show.Step(seconds));
        Wash?.Tick(seconds);
        if (Fells is { } fells && _jetBurns > 0 && _bodies.ContainsKey(_jetOf)) fells.Breathes(_jetOf, Burning(_jetOf));
    }

    /// <summary>Her fire as it is in this step, for the trees in it.</summary>
    private OwnBreath Burning(EntityId body)
    {
        var (mouth, way) = JetOf(body, _jetAim.Mouth, _jetAim.Below);
        var end = HuntTrap.At(mouth, way * DragonNumbers.JetReaches);
        return new(true, mouth, way, world.Look(mouth, end) is { Ok: true, Hit: { } hit } ? Off(mouth, hit.Position).Length() : null, DragonNumbers.JetReaches);
    }

    // ------------------------------------------------------------------------------------------------------------- players

    public IReadOnlyList<DragonWatcher> Watchers()
    {
        List<DragonWatcher> all = [];
        foreach (var player in world.InGame)
        {
            if (world.CharacterOf(player) is not { IsNone: false } character || world.PositionOf(player) is not { } at) continue;
            var here = Flat.Of(at);
            var around = NearOf(player).Around;
            LookUp(player, at);
            if (!around.NearShroud(here)) LookForShroud(around, here, at.Y);
            all.Add(new(character.Text, here, DragonDue.IsCountry(IsOpen(player, around), around.NearShroud(here) ? 0 : double.MaxValue, FromBase(here))));
        }
        foreach (var gone in _near.Keys.Where(k => !world.InGame.Contains(k)).ToArray()) _near.Remove(gone);
        return all;
    }

    private Near NearOf(EntityId player) => _near.TryGetValue(player, out var near) ? near : _near[player] = new();

    private static bool IsOpen(EntityId player, DragonAround around) => around.Open > 0 && PlayerStates.Read(player) is { } now && !now.Is(PlayerStateId.Sheltered);

    /// <summary>One look into the sky over somebody.</summary>
    private void LookUp(EntityId player, WorldPosition feet)
    {
        var near = NearOf(player);
        if (near.SkyAt > _clock || Sky(feet, near.Around.NextSky) is not { } free) return;
        near.SkyAt = _clock + SkyEvery;
        near.Around.Sky(free);
    }

    private bool? Sky(WorldPosition feet, Vector3 way)
    {
        var eye = feet with { Y = feet.Y + 1.9 };
        return Clear(eye, new(eye.X + way.X * 80, eye.Y + way.Y * 80, eye.Z + way.Z * 80));
    }

    private void LookForShroud(DragonAround around, Flat here, double height)
    {
        try
        {
            // The shroud lies in the valleys: at the ground there, not as high as they stand here.
            var place = around.Next(here);
            if (world.GroundFar(new(place.X, height + 60, place.Z), 260) is not { } ground) return;
            if (Queries.ShroudAt(new(place.X, ground + 1, place.Z)) is { Ok: true, InShroud: true }) around.Found(place);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("shroud", $"Where the shroud is can't be read here, no dragon comes by itself: {e.Message}"); }
    }

    /// <summary>Metres to the nearest base; 0 in one.</summary>
    internal double FromBase(Flat at)
    {
        var now = Environment.TickCount64;
        if (_basesAt == 0 || now - _basesAt > SettledMs) (_bases, _basesAt) = (Capabilities.Is("kiln.build") && Build.Available ? Build.Bases : [], now);
        var nearest = double.MaxValue;
        foreach (var one in _bases)
        {
            if (one.Abandoned) continue;
            var (x, z) = (Math.Max(0, Math.Abs(at.X - one.Center.X) - one.Half.X), Math.Max(0, Math.Abs(at.Z - one.Center.Z) - one.Half.Z));
            nearest = Math.Min(nearest, Math.Sqrt(x * x + z * z));
        }
        return nearest;
    }

    /// <summary>Metres to the nearest place where new characters begin, of those the game has loaded since the world began.</summary>
    private double FromFirstSpawn(Flat at)
    {
        var now = Environment.TickCount64;
        if (_startsAt == 0 || now - _startsAt > StartsMs)
        {
            _startsAt = now;
            try
            {
                if (GameTypes.Find("PlayerSpawnType")?.EnumValues.FirstOrDefault(v => v.Name == "StartLocation") is { Name: not null } start)
                    foreach (var point in World.Find("PlayerSpawnPoint"))
                        if (World.TryRead<byte>(point, "PlayerSpawnPoint", out var kind) && kind == start.Value && World.Position(point) is { } there && !_starts.Exists(s => s.DistanceTo(there) < 1))
                            _starts.Add(there);
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Once("starts", $"Where new characters begin can't be read here, dragons spare them by their level alone: {e.Message}"); }
        }
        return _starts.Count == 0 ? double.MaxValue : _starts.Min(s => at.To(Flat.Of(s)));
    }

    public (EntityId Entity, WorldPosition At)? Find(string character) =>
        CharacterKey.TryParse(character, out var key) && world.PlayerOf(key) is { IsNone: false } player && world.PositionOf(player) is { } at ? (player, at) : null;

    public IReadOnlyList<DragonVisitor> Players(WorldPosition from)
    {
        List<DragonVisitor> all = [];
        List<(EntityId, WorldPosition, Vector3)> ears = [];
        foreach (var player in world.InGame)
        {
            if (world.CharacterOf(player) is not { IsNone: false } character || world.TransformOf(player) is not { } body) continue;
            var at = body.Position;
            LookUp(player, at);
            var looks = LooksOf(player, body.Rotation);
            ears.Add((player, at, looks));
            // Somebody the game doesn't tell about is spared: they count as a beginner.
            var now = PlayerStates.Read(player);
            var ride = world.Herd.Saddle.Rides.FirstOrDefault(r => r.Rider == player);
            var around = NearOf(player).Around;
            all.Add(new(player, character.Text, Off(from, at))
            {
                Looks = looks,
                Yaw = (float)body.YawDegrees,
                Level = now?.Level ?? 0,
                Health = world.TryGetHealth(player, out var health) ? Math.Clamp(health.Fraction, 0, 1) : 0,
                // Whoever has just come into the world or back to life doesn't stand in it yet.
                Up = now is not null && !now.Is(PlayerStateId.Dead) && !now.Is(PlayerStateId.Spawning),
                Open = IsOpen(player, around) ? around.Open : 0,
                AtBase = now?.Is(PlayerStateId.InBase) == true || FromBase(Flat.Of(at)) <= 0,
                FromFirstSpawn = FromFirstSpawn(Flat.Of(at)),
                Flies = ride is { Up: true } || now is not null && (now.Is(PlayerStateId.Gliding) || now.Is(PlayerStateId.LocomotionFlying) || now.Is(PlayerStateId.LocomotionBuildingFlying)),
                Helps = now?.Is(PlayerStateId.ReviveReviving) == true ? HelpedBy(player) : EntityId.None,
                Holds = now is not null && s_holds.Any(state => now.Is(state)),
                Shield = now?.Is(PlayerStateId.Blocking) == true,
                Rolls = now?.Is(PlayerStateId.Dodging) == true,
                Horse = ride?.Horse.Horse ?? EntityId.None,
            });
        }
        _ears = ears;
        return all;
    }

    /// <summary>What holds them while the game says one of these: a wall, a ladder, the rope of a hook.</summary>
    private static readonly PlayerStateId[] s_holds = [PlayerStateId.Climbing, PlayerStateId.LocomotionClimbingWall, PlayerStateId.LocomotionClimbingLadder, PlayerStateId.LocomotionHookPulling, PlayerStateId.LocomotionHookSwinging];

    /// <summary>Whom they hold out their hand to.</summary>
    private EntityId HelpedBy(EntityId player)
    {
        try { return Capabilities.Is("kiln.players") ? Kiln.Players.ReviveTargetOf(player) : EntityId.None; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("helps", $"Who helps whom up can't be read here, a dragon doesn't see it: {e.Message}"); }
        return EntityId.None;
    }

    /// <summary>The way a player's camera looks: the server gets it from every client, up and down as well.</summary>
    private Vector3 LooksOf(EntityId player, Quaternion body)
    {
        try
        {
            if (PlayerStates.AimOf(player) is { } aim && aim.Direction.LengthSquared() > 0.5f) return Vector3.Normalize(aim.Direction);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("aim", $"The way players look can't be read here, dragons go by the way their bodies stand: {e.Message}"); }
        return Vector3.Transform(Vector3.UnitZ, body);
    }

    public string NameOf(EntityId entity)
    {
        if (entity.IsNone) return "nobody";
        try
        {
            if (PlayerName(entity) is { } name) return name;
            if (Capabilities.Is("kiln.creatures") && Kiln.Creatures.Of(entity).Inspect() is { } creature) return $"{creature.DisplayName} {entity}";
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }
        return entity.ToString();
        static string? PlayerName(EntityId entity) => Capabilities.Is("kiln.players") ? Kiln.Players.Find(entity)?.Name : null;
    }

    // ----------------------------------------------------------------------------------------------------------- creatures

    public IReadOnlyList<DragonCreature> Creatures(WorldPosition from, WorldPosition middle, double within)
    {
        if (_foesAt < 0 || _clock - _foesAt >= SkyEvery)
        {
            _around.Looks(middle, within);
            _foesAt = _clock;
        }
        if (_around.Takes() is { } near) _foes = FoesOf(near);
        List<DragonCreature> all = [];
        if (_skies.Count > 500) _skies.Clear();
        var looks = SkiesPerStep;
        foreach (var (entity, boss) in _foes)
        {
            if (world.PositionOf(entity) is not { } at) continue;
            // What was seen last counts until somebody could look again.
            bool? open = _skies.TryGetValue(entity, out var known) ? known.Free : null;
            if ((open is null || known.Until <= _clock) && looks-- > 0 && Sky(at, Vector3.UnitY) is { } free)
            {
                open = free;
                _skies[entity] = (free, _clock + SkyLasts);
            }
            all.Add(new(entity, Off(from, at)) { Up = world.TryGetHealth(entity, out var health) && health is { Dead: false, Current: > 0 }, Boss = boss, OpenSky = open, Seen = IsSeen(at) });
        }
        return all;
    }

    private static IReadOnlyList<EntityId> CreaturesNear(WorldPosition middle, double within)
    {
        try { return [.. Kiln.Creatures.Near(middle, within)]; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return []; }
    }

    private static IReadOnlyList<(EntityId, bool)> FoesOf(IReadOnlyList<EntityId> near)
    {
        try
        {
            List<(EntityId, bool)> all = [];
            foreach (var one in near)
                if (Kiln.Creatures.Of(one).Inspect() is { HasAi: true, Dead: false, Faction: Faction.Fogger } creature) all.Add((one, Kiln.Creatures.Template(creature.Template)?.IsBoss == true));
            return all;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return []; }
    }

    /// <summary>Somebody who is near enough looks about there.</summary>
    private bool IsSeen(WorldPosition at)
    {
        foreach (var (_, ear, looks) in _ears)
            if (Off(ear, at) is var way && way.Length() is > 0 and < 60 && Vector3.Dot(Vector3.Normalize(way), looks) > 0.5f) return true;
        return false;
    }

    // ------------------------------------------------------------------------------------------------------------ the land

    public double? Ground(WorldPosition place) => world.GroundFar(place, 400);

    public string Between { get; private set; } = "";

    /// <summary>What such a look ended at.</summary>
    internal WorldPosition? Struck(WorldPosition from, WorldPosition to) => world.Look(from, to) is { Ok: true, Hit: { } hit } ? hit.Position : null;

    /// <summary>Whether a player whose feet are there dies of the Shroud in seconds. Ordinary Shroud isn't deadly, and neither is what a Flame has cleared. Null: nobody can tell now.</summary>
    internal bool? Deadly(WorldPosition feet)
    {
        if (!Capabilities.Is("queries.shroud"))
        {
            Once("deadly", "Where the Shroud is deadly can't be read here, so nobody is kept out of it.");
            return false;
        }
        try { return Queries.ShroudAt(feet with { Y = feet.Y + 1 }) is { Ok: true } known ? known.Deadly : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException)
        {
            Once("deadly", $"Where the Shroud is deadly can't be read here, so nobody is kept out of it: {e.Message}");
            return false;
        }
    }

    /// <summary>One look. Where the land isn't loaded nobody can tell, and that is no wall.</summary>
    public bool? Clear(WorldPosition from, WorldPosition to)
    {
        if (!Capabilities.Is("queries.voxel_ray") && !Capabilities.Is("queries.cells"))
        {
            Between = "nobody can look here";
            return false;
        }
        var answer = world.Look(from, to);
        if (!answer.Ok)
        {
            Between = $"nobody could look: {answer.Reason}";
            return null;
        }
        if (answer.Hit is not { } hit) return true;
        Between = string.Create(CultureInfo.InvariantCulture, $"at {hit.Position.X:0.0} {hit.Position.Y:0.0} {hit.Position.Z:0.0}, {Off(hit.Position, to).Length():0} m from it");
        return false;
    }

    private static Vector3 Off(WorldPosition from, WorldPosition at) => new((float)(at.X - from.X), (float)(at.Y - from.Y), (float)(at.Z - from.Z));

    // ---------------------------------------------------------------------------------------------------------- its body

    public async Task<EntityId> Make(string name, WorldPosition feet, double yawDegrees)
    {
        if (Blocks.Find(DragonKinds.CreatureOf(name), HorseKinds.ModId) is not CreatureHandle kind) return EntityId.None;
        var era = _era;
        _fighters.Clear();
        try
        {
            // Never in a save: the record says how each dragon is, and a server without the mod has none.
            var body = await kind.Spawn(feet, (float)yawDegrees, new CreatureSpawnOptions { Tag = DragonKinds.Tag, Flags = SpawnFlags.Transient, DespawnOnUnload = true });
            if (body.IsNone) return body;
            if (era != _era)
            {
                // The dragons have stopped meanwhile, and nobody would ever take it away.
                if (Capabilities.Is("spawn.destroy")) Spawn.DestroyIfAlive(EntityRef.Of(body));
                return EntityId.None;
            }
            _bodies[body] = new Body(EntityRef.Of(body)) { Feet = feet, Hits = Events.On<EntityHurtEvent>(OnHurt, EventFilter.ForEntities([body])), Targets = Hung(body) };
            Fells?.Comes(body);
            return body;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Warn($"A dragon didn't come: {e.Message}");
            return EntityId.None;
        }
    }

    private HungTargets Hung(EntityId body) => new(world, body, line => Once("targets", line));

    public void Remove(EntityId body)
    {
        if (Release(body) is not { } mine) return;
        try
        {
            if ((mine.Beaten || mine.Shielded) && mine.Ref.IsAlive) Untouchable(body, false);
            // By its serial: an entity's number can belong to somebody else by now.
            if (Capabilities.Is("spawn.destroy")) Spawn.DestroyIfAlive(mine.Ref);
        }
        catch (KilnUnavailableException) when (WorldIsGone) { log.Info("A dragon goes with the world that is being closed."); }
    }

    /// <summary>As a game or a server is closed, its world goes before the mod does, and with it every body and all that lay there. Nothing can be asked about them then, and nothing has to be done.</summary>
    private static bool WorldIsGone => Lifecycle.Phase is ServerPhase.Stopping or ServerPhase.Idle;

    public void LetGo(EntityId body) => Release(body);

    /// <summary>One changes hands in the air: the right to steer it, its clip and its numbers go along, and nobody sees anything of it.</summary>
    /// <param name="to">Shows clips by <see cref="Clips"/> too.</param>
    /// <returns>False: there is no such one here.</returns>
    internal bool Give(EntityId body, LiveDragons to)
    {
        if (!_bodies.Remove(body, out var mine)) return false;
        if (_jetOf == body) StopJet();
        Fells?.Ends(body);
        Seen(show => show.Gone(body));
        Seen(show => show.Handed(body));
        mine.Hits?.Dispose();
        mine.Hits = Events.On<EntityHurtEvent>(to.OnHurt, EventFilter.ForEntities([body]));
        // Those were times by this one's clock.
        mine.Shown = 0;
        Array.Clear(mine.AsksFor);
        to._bodies[body] = mine;
        return true;
    }

    /// <summary>Nothing of ours holds on to it any more.</summary>
    private Body? Release(EntityId body)
    {
        if (!_bodies.Remove(body, out var mine)) return null;
        mine.Hits?.Dispose();
        mine.Targets?.TakeOff();
        Seen(show => show.Gone(body));
        if (_jetOf == body) StopJet();
        Fells?.Ends(body);
        _show.Free(body);
        foreach (var number in mine.Numbers)
            if (number is not null) ActorAnimations.Release(number);
        if (mine.Lease is { } lease && Capabilities.Is("kiln.creature_control")) _ = CreatureControl.Release(lease);
        return mine;
    }

    public void Shield(EntityId body, bool on)
    {
        if (!_bodies.TryGetValue(body, out var mine)) return;
        mine.Shielded = on;
        Untouchable(body, on);
        // Nothing of what flies stops at one that can't be hurt: whoever rides it shoots past its head.
        if (on) mine.Targets?.TakeOff();
        mine.Targets = on ? null : mine.Targets ?? Hung(body);
    }

    public void Heal(EntityId body, double share)
    {
        try { if (world.TryGetHealth(body, out var health) && health.Max > 0) Combat.SetHealth(body, Math.Clamp((int)Math.Round(health.Max * share), 1, health.Max)); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("heal", $"A dragon keeps the health it had: {e.Message}"); }
    }

    public void Steers(EntityId body, ControlLeaseId? lease)
    {
        if (_bodies.TryGetValue(body, out var mine)) (mine.Rider, mine.AsksAt, mine.Lent, mine.Still) = (lease, 0, false, false);
    }

    /// <summary>Every order goes by this right for as long as it holds, and in the first step after it by ours again. Nobody has to say when: a step without an order sets a body upright by 3 degrees, and whoever is still tied to
    /// it goes along.</summary>
    /// <param name="still">They are to be let go, which takes a few steps: until then it stays as it lies, whatever it is told. One that is free again after an admin's word flies off in the next step, and would take them along.</param>
    internal void SteersWhile(EntityId body, ControlLeaseId lease, bool still = false)
    {
        if (_bodies.TryGetValue(body, out var mine)) (mine.Rider, mine.AsksAt, mine.Lent, mine.Still, mine.Lay, mine.Leans, mine.Leant) = (lease, 0, true, still, mine.Attitude, null, null);
    }

    private static bool Levels(Logger log)
    {
        string? kiln = null;
        try { kiln = Game.KilnVersion; }
        catch (InvalidOperationException) { }  // nobody can tell: as with an older one
        catch (KilnUnavailableException) { }
        var levels = LetGoLean.Needed(kiln);
        log.Info($"The hunt: Kiln {kiln ?? "of an unknown version"} {(levels ? "sets a dragon upright as somebody is let off her: she leans against it for one step" : "leaves a dragon as she lies while somebody is let off her: she doesn't lean against it")}.");
        return levels;
    }

    /// <summary>The step in which they are let out of the seat is nobody's, and takes them into the ground (<see cref="LetGoLean"/>). So it lies that much more tilted for the one step before, and that step only brings it back to where it lay.</summary>
    /// <param name="seconds">How long a step is.</param>
    /// <returns>It lies like that, or nobody can tell it to: they can be let go now.</returns>
    internal bool LeansFor(EntityId body, double seconds)
    {
        if (!_levels || !_bodies.TryGetValue(body, out var mine) || !mine.Still) return true;
        mine.Leans ??= LetGoLean.Over(mine.Lay, seconds);
        return mine.Leant < _step;
    }

    public void Sits(EntityId body, bool on)
    {
        if (_bodies.TryGetValue(body, out var mine)) mine.Sat = on ? 1 : 0;
    }

    internal EntityTransform? TransformOf(EntityId body) => world.TransformOf(body);
    internal float SizeOf(EntityId body) => _bodies.TryGetValue(body, out var mine) ? mine.Size : 1;

    /// <summary>One creature becomes bigger or smaller, not its kind. The shape it flies with follows at its next take-off.</summary>
    internal void Sizes(EntityId body, float size)
    {
        if (!_bodies.TryGetValue(body, out var mine)) return;
        mine.Size = size;
        Resizes(body, mine);
    }

    /// <summary>One that has just been made may not have it yet: then it is told again.</summary>
    private void Resizes(EntityId body, Body mine)
    {
        try
        {
            Kiln.Creatures.Of(body).Scale = mine.Size;
            mine.Told = mine.Size;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or KeyNotFoundException or NotSupportedException) { Once("size", $"A dragon keeps its size for now: {e.Message}"); }
    }

    /// <summary>Where one of her joints is now, if a target hangs there.</summary>
    internal WorldPosition? PlaceOn(EntityId body, string joint) => _bodies.GetValueOrDefault(body)?.Targets?.PlaceOf(joint);

    public DragonBody? Look(EntityId body)
    {
        if (!_bodies.TryGetValue(body, out var mine) || !mine.IsAlive) return null;
        // In the step a body is made the world may not know its place yet.
        if (world.TransformOf(body) is { } at) (mine.Feet, mine.Attitude) = (at.Position, at.Rotation);
        if (mine.Told != mine.Size) Resizes(body, mine);
        try { mine.Now = Hold(mine); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { mine.Now = null; }
        var known = world.TryGetHealth(body, out var health) && health.Max > 0;
        DragonBody seen = new(mine.Feet, mine.Attitude, mine.Now is null ? null : mine.Flight.Height, known ? Math.Clamp(health.Fraction, 0, 1) : 1, mine.Now is not null)
        {
            Dead = known && (health.Dead || health.Current <= 0),
            Met = mine.Now is not null && mine.Flight.Contact is { } hit
                ? new AirMet(hit.Normal, hit.ImpactSpeed, hit.Kind is FlightContactKind.Creature or FlightContactKind.Player, hit.Kind.ToString(), hit.Step, hit.Position) : null,
            Against = mine.Now is not null && mine.Flight.Contact is { Kind: FlightContactKind.Prop, Entity: { } thing } ? thing : default,
        };
        Fells?.Sees(body, seen);
        return seen;
    }

    /// <summary>The right to steer it, asked for as long as it takes.</summary>
    private static ControlLeaseSnapshot? Hold(Body mine)
    {
        if (mine.Rider is { } rider)
        {
            var rides = CreatureControl.Inspect(rider);
            if (rides is { IsTerminal: false, CanDrive: true })
            {
                mine.Flight = CreatureControl.ReadFlight(rides);
                return rides;
            }
            if (!mine.Lent || rides is { IsTerminal: false }) return null;
            (mine.Rider, mine.Lent, mine.Still) = (null, false, false);
        }
        if (mine.Lease is not { } lease)
        {
            var now = Environment.TickCount64;
            if (now < mine.AsksAt) return null;
            mine.AsksAt = now + AsksAgainMs;
            if (CreatureControl.Acquire(mine.Ref, ControlRole.PetFollow, CreatureControl.NewRequestId()) is { Ok: true } got) mine.Lease = got.Lease;
            return null;
        }
        if (CreatureControl.Inspect(lease) is not { IsTerminal: false } state)
        {
            mine.Lease = null;
            return null;
        }
        if (!state.CanDrive) return null;
        mine.Flight = CreatureControl.ReadFlight(state);
        if (mine.Flight.Phase != FlightPhase.LostAuthority) return state;
        _ = CreatureControl.Release(lease);
        mine.Lease = null;
        return null;
    }

    public int? Strengthen(EntityId body, int level, double vukahs, double share)
    {
        if (!_bodies.TryGetValue(body, out var mine)) return null;
        try
        {
            if (mine.LevelFor++ == 0)
            {
                var dragon = Kiln.Creatures.Of(body);
                dragon.Level = level;
                // What it leaves and what beating it is worth is ours to say: the game never gets to kill it.
                dragon.Loot.Disabled = true;
                dragon.XpFactor = 0;
                return null;
            }
            if (!world.TryGetHealth(body, out var now) || now.Max <= 0) return null;
            mine.SameFor = now.Max == mine.Natural ? mine.SameFor + 1 : 0;
            mine.Natural = now.Max;
            if (mine.LevelFor < LevelTakes || mine.SameFor < LevelStays) return null;
            var full = (int)Math.Round(now.Max * vukahs);
            var set = Combat.SetMaxHealth(body, full);
            if (!set.Ok) log.Warn($"The dragon keeps the {now.Max} health of a Vukah: {set.Reason}");
            full = set.Ok ? set.Max : now.Max;
            Combat.SetHealth(body, Math.Clamp((int)Math.Round(full * share), 1, full));
            return full;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or KeyNotFoundException or NotSupportedException)
        {
            Once("strength", $"A dragon couldn't be made as strong as it should be: {e.Message}");
            return null;
        }
    }

    public bool Fly(EntityId body, in DragonOrder told)
    {
        if (!_bodies.TryGetValue(body, out var mine) || mine.Now is not { } now) return false;
        var leans = mine is { Still: true, Leans: not null, Leant: null };
        var order = mine.Still && !told.Lies ? new DragonOrder(default, leans ? mine.Leans!.Value : mine.Lay, 0, 0) { Rests = true } : told;
        if (!order.Lies) Fells?.Flies(body, mine.Size, order.Velocity);
        try
        {
            if (order.Lies)
            {
                // The end of the flight right where it is: nothing holds it in the air, and the game puts it on the ground.
                if (!mine.Down && mine.Flight.Phase != FlightPhase.Grounded) CreatureControl.Land(now, new FlightLanding { Style = LandingStyle.Drop });
                mine.Down |= mine.Flight.Phase == FlightPhase.Grounded;
                return true;
            }
            // Somebody else has the right to steer it since the last order, a rider or we again after one: the flight goes on in the air, but it belongs to nobody until it is taken over.
            var nobodys = mine.Flew && mine.Flight is { Phase: FlightPhase.Airborne or FlightPhase.Suspended, Result: FlightResult.NotStarted };
            if (!mine.Flew || nobodys || mine.Flight.Phase == FlightPhase.Grounded)
            {
                // What is beaten stays where it touched the ground.
                if (mine.Beaten && !order.Rests) return true;
                // It has touched the ground on its way down: the next order that leads up takes it off again.
                if (mine.Flew && !nobodys && order.Velocity.Y <= 0) return true;
                if (mine.Flight.TakeOff != FlightResult.Accepted && mine.Flight.Phase is not (FlightPhase.Airborne or FlightPhase.Suspended)) return false;
                var up = CreatureControl.TakeOff(now, new FlightTakeOff { Style = TakeOffStyle.Running, Body = new FlightBody(new Vector3(0, 5.6f, -3) * (DragonNumbers.MadeAt * mine.Size), new Vector3(0, 6, 5) * (DragonNumbers.MadeAt * mine.Size), 1.4f * DragonNumbers.MadeAt * mine.Size) });
                if (up.Result != FlightResult.Accepted) return false;
                mine.Flew = true;
            }
            // One that lies there was set upright about its feet while nobody had it, and gets its lean back the same way: about any other point its feet would come to lie somewhere else.
            Vector3? about = (nobodys || mine.Still) && order.Rests ? null : DragonNumbers.Turns * mine.Size;
            var goes = CreatureControl.DriveFlightVelocity(now, new FlightVelocity(order.Velocity, order.Faces) { Attitude = order.Attitude, Pivot = about }) == FlightResult.Accepted;
            if (goes && leans && !order.Lies) mine.Leant = _step;
            return goes;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Once("fly", $"A dragon takes no orders: {e.Message}");
            return false;
        }
    }

    // ------------------------------------------------------------------------------------------- what is seen and heard

    public void Show(EntityId body, in DragonStep step)
    {
        if (!_bodies.TryGetValue(body, out var mine)) return;
        if (mine.Shown == 0) mine.Shown = _clock;
        _show.Show(body, PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, step.Clip.Shown)));
        Holds(mine, 0, step.Turn);
        Holds(mine, 1, step.Climb);
        Holds(mine, 2, step.Looks);
        // One number for both, for a graph has room for four: from 1 on it is the seconds of the jerk under a rider.
        if (mine.Sat is { } sat) Holds(mine, 3, sat > 0 ? sat + step.Jerks : sat);
        // In the air with its fall, and one that is killed on the ground where it lies.
        if (step.Began && !mine.Died && (step.Clip == DragonClips.FallIn || step.Clip == DragonClips.Dead))
        {
            mine.Died = true;
            Sounds(DragonKinds.Dies, mine.Feet);
            Does(new(DragonDoes.Dies, DragonPhase.Now, body, mine.Feet));
        }
        if (step.Began && step.Clip == DragonClips.Hit) Sounds(DragonKinds.Pain, mine.Feet);
        Stirs(body, mine, step);
        Treads(body, mine, step);
    }

    /// <summary>Every one of her four that comes down as she walks is said, so that each screen throws up its dust there and trembles with it.</summary>
    private void Treads(EntityId body, Body mine, in DragonStep step)
    {
        if (step.Began || mine.Clip != step.Clip) (mine.Clip, mine.ClipSince, mine.ClipHeard) = (step.Clip, _clock, 0);
        var (from, to) = (mine.ClipHeard, _clock - mine.ClipSince);
        if (to <= from) return;
        mine.ClipHeard = to;
        var ahead = Vector3.Transform(Vector3.UnitZ, mine.Attitude);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(ahead.X, ahead.Z));
        foreach (var place in DragonFootfalls.Between(step.Clip, from, to))
        {
            var off = Vector3.Transform(place, turn) * (DragonNumbers.MadeAt * mine.Size);
            Does(new(DragonDoes.Steps, DragonPhase.Now, body, new(mine.Feet.X + off.X, mine.Feet.Y + off.Y, mine.Feet.Z + off.Z)));
        }
    }

    /// <summary>One of the numbers its clips are mixed by.</summary>
    private void Holds(Body mine, int which, double value)
    {
        if (mine.Numbers[which] is { } held && ActorAnimations.SetGraphInput(held, (float)value) || mine.AsksFor[which] > _clock) return;
        var name = DragonKinds.Numbers[which];
        var asked = ActorAnimations.HoldGraphInput(mine.Ref.Id, ActorAnimations.GraphInputId($"{HorseKinds.ModId}:{name}"), (float)value);
        (mine.Numbers[which], mine.AsksFor[which]) = (asked.Lease, _clock + 1);
        // A body that is only just there may not have its graph yet.
        if (asked.Lease is null && _clock - mine.Shown > 5) Once(name, $"The dragon's clips aren't mixed by \"{name}\" here: {asked.Reason}");
    }

    public void Happens(EntityId body, DragonMoment what, WorldPosition mouth, DragonStrip? strip)
    {
        Signs(body, what);
        switch (what)
        {
            case DragonMoment.Roars:
                Sounds(DragonKinds.Roar, mouth);
                break;
            case DragonMoment.TipsOver:
                Sounds(DragonKinds.Tips, mouth);
                Does(new(DragonDoes.Roars, DragonPhase.Now, body, mouth, Hard: 0.7f));
                Jet(body, 0);
                break;
            case DragonMoment.Breathes:
                Jet(body, 1);
                Loop(DragonKinds.Lights, id => Sound.PlayOn(id, body, HorseSounds.Volume()));
                _breathes = (body, _clock + DragonKinds.LightsFor);
                break;
            case DragonMoment.Burns when strip is { } burns:
                Burns(burns);
                break;
            case DragonMoment.StopsBreathing:
                StopJet();
                Sounds(DragonKinds.GoesOut, mouth);
                Sounds(DragonKinds.Passes, mouth);
                break;
            case DragonMoment.BreaksOff:
                StopJet();
                Sounds(DragonKinds.Passes, mouth);
                break;
            case DragonMoment.Beats when _bodies.TryGetValue(body, out var beats):
                Sounds(DragonKinds.Beat, beats.Feet);
                // The skin of her wings only where she is, and for whoever is close: what is far off isn't brought nearer for it.
                Loop(DragonKinds.Flexes, id => Sound.PlayAt(id, beats.Feet, HorseSounds.Volume(), (float)DragonKinds.Flexes.Reach));
                break;
            case DragonMoment.Chokes:
                StopJet();
                break;
            case DragonMoment.HitsGround when _bodies.TryGetValue(body, out var mine):
                Sounds(DragonKinds.Lands, mine.Feet);
                break;
            case DragonMoment.Calls when _bodies.TryGetValue(body, out var calls):
                Sounds(DragonKinds.Dies, calls.Feet);
                break;
        }
    }

    /// <summary>What hers stir up as they fly low. Null: whoever flies them says it (<see cref="OwnRide"/>).</summary>
    internal LiveOwnWash? Wash { get; init; }
    /// <summary>Seconds from one look for water to the next.</summary>
    private const double WetEvery = 0.2;

    private void Stirs(EntityId body, Body mine, in DragonStep step)
    {
        if (Wash is not { } wash) return;
        var seconds = double.IsNaN(mine.MovedAt) ? 0 : _clock - mine.MovedAt;
        mine.MovedAt = _clock;
        double? over = mine.Now is null ? null : mine.Flight.Height;
        if (over is { } high)
        {
            // Down to the water, however deep it is.
            if (_clock - mine.WetAt >= WetEvery)
                (mine.WetAt, mine.Wet) = (_clock, high < OwnMoments.Lows.From + LiveOwnWash.Deepest ? Waters.Over(mine.Feet with { Y = mine.Feet.Y - high + 0.05 }) : 0);
            over = Math.Max(0, high - mine.Wet);
        }
        if (mine.Moments.Step(seconds, step, mine.Feet, over, mine.Size) is { } flies) wash.Step(body, flies);
    }

    /// <summary>What a moment is for the show. Her breath and the blows of a hunt are told by themselves: they have a sign before them.</summary>
    internal void Signs(EntityId body, DragonMoment what)
    {
        if (!_bodies.TryGetValue(body, out var mine)) return;
        (DragonDoes What, float Reach, float Hard)? does = what switch
        {
            DragonMoment.Roars => (DragonDoes.Roars, 40, 1),
            DragonMoment.Beats => (DragonDoes.Beats, 14, 0.3f),
            DragonMoment.HitsGround => mine.Beaten ? (DragonDoes.Crashes, 18, 1) : (DragonDoes.Lands, 14, 1),
            DragonMoment.Settles => (DragonDoes.Settles, 8, 0.4f),
            DragonMoment.Calls => (DragonDoes.Dies, 14, 1),
            _ => null,
        };
        if (does is { } it) Does(new(it.What, DragonPhase.Now, body, mine.Feet, Vector3.Transform(Vector3.UnitZ, mine.Attitude), it.Reach, it.Hard));
    }

    /// <summary>The ground burns piece by piece, each one when the jet gets there: exactly the ground that hurts.</summary>
    private void Burns(in DragonStrip strip)
    {
        var way = Off(strip.From, strip.To);
        var yaw = MathF.Atan2(way.X, way.Z);
        for (var i = 0; i < DragonKinds.Pieces; i++)
        {
            var share = (i + 0.5) / DragonKinds.Pieces;
            WorldPosition place = new(strip.From.X + way.X * share, strip.From.Y + way.Y * share, strip.From.Z + way.Z * share);
            if (world.GroundFar(place with { Y = place.Y + DragonNumbers.StripHigh }, DragonNumbers.StripHigh * 2) is { } ground) place = place with { Y = ground };
            _flames.Add((_clock + strip.Lasts * i / DragonKinds.Pieces, place, yaw));
        }
        WorldPosition middle = new(strip.From.X + way.X / 2, strip.From.Y + way.Y / 2 + 1, strip.From.Z + way.Z / 2);
        Sounds(DragonKinds.Burst, middle);
        _fire = Loop(DragonKinds.Grass, id => Sound.PlayAt(id, middle, HorseSounds.Volume(), (float)DragonKinds.Grass.Reach));
    }

    public void BurntOut()
    {
        _flames.Clear();
        Quiet(ref _fire);
    }

    /// <summary>It draws breath (0) or burns (1), for so many seconds if anybody knows. What is seen of it is <see cref="Shows"/>'s business, and where its jaws are each player's own game sees for itself.</summary>
    private void Jet(EntityId body, float burns, double seconds = 0, (Vector3 Mouth, float Below)? aim = null)
    {
        if (_jetOf != body) StopJet();
        else if (burns == _jetBurns) return;
        (_jetOf, _jetBurns, _jetAim) = (body, burns, aim ?? (DragonNumbers.Mouth, DragonNumbers.JetBelow));
        Breath(body, burns > 0 ? DragonPhase.Now : DragonPhase.Sign, aim?.Mouth ?? DragonNumbers.Mouth, aim?.Below ?? DragonNumbers.JetBelow, seconds);
    }

    /// <summary>Whoever leads it on the ground knows how long it draws breath, and that it may break that off.</summary>
    /// <param name="aim">Null: ahead, as in a dive and on her feet.</param>
    internal void Breathes(EntityId body, DragonPhase phase, double seconds, (Vector3 Mouth, float Below)? aim = null)
    {
        if (phase != DragonPhase.Over) Jet(body, phase == DragonPhase.Now ? 1 : 0, seconds, aim);
        else if (_jetOf == body) StopJet();
    }

    /// <summary>One phase of a breath, for the show.</summary>
    /// <param name="mouth">From the point it turns about, in its own axes; <paramref name="below"/>: degrees below its own way ahead.</param>
    internal void Breath(EntityId body, DragonPhase phase, Vector3 mouth, float below, double seconds = 0)
    {
        var (from, way) = JetOf(body, mouth, below);
        Does(new(DragonDoes.Breath, phase, body, from, way, DragonNumbers.JetReaches, Seconds: (float)seconds));
    }

    /// <summary>Where a jet leaves her now, and which way it goes.</summary>
    private (WorldPosition From, Vector3 Way) JetOf(EntityId body, Vector3 mouth, float below)
    {
        var (feet, attitude, size) = _bodies.TryGetValue(body, out var mine) ? (mine.Feet, mine.Attitude, mine.Size) : (default, Quaternion.Identity, 1);
        var (off, down) = ((DragonNumbers.Turns + Vector3.Transform(mouth, attitude)) * size, below * MathF.PI / 180);
        return (new(feet.X + off.X, feet.Y + off.Y, feet.Z + off.Z), Vector3.Transform(new Vector3(0, -MathF.Sin(down), MathF.Cos(down)), attitude));
    }

    private void StopJet()
    {
        if (_jetOf != EntityId.None) Does(new(DragonDoes.Breath, DragonPhase.Over, _jetOf, default));
        Fells?.Breathes(_jetOf, null);
        (_jetOf, _jetBurns, _breathes) = (EntityId.None, 0, null);
        Quiet(ref _breath);
    }

    private static void Quiet(ref SoundHandle sound)
    {
        if (sound != SoundHandle.None)
            try { Sound.Stop(sound, TimeSpan.FromSeconds(0.6)); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }
        sound = SoundHandle.None;
    }

    /// <summary>A sound of hers for whoever is nearest to it, as loud as the server's setting says.</summary>
    private void Sounds(DragonCue cue, WorldPosition from)
    {
        var volume = Math.Clamp(HorseSounds.Volume(), 0f, 1f);
        if (volume <= 0 || _ears.Count == 0) return;
        var ear = _ears.MinBy(e => e.Ear.DistanceTo(from)).Ear;
        try { if (Sound.Available) Sound.PlayAt(cue.Id, DragonKinds.HeardAt(ear, from, cue), volume, (float)cue.Reach); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { Once(cue.Cue, $"A sound of the dragon isn't played ({cue.Cue}): {e.Message}"); }
    }

    private SoundHandle Loop(DragonCue cue, Func<SoundId, SoundHandle> play)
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
        if (_said.Add(about)) log.Warn(line);
    }

    // ------------------------------------------------------------------------------------------------------------- hits

    public void Harm(EntityId body, in DragonBurn burn)
    {
        var (who, share, kills) = burn;
        _ = Burn();

        async Task Burn()
        {
            try
            {
                if (kills)
                {
                    var end = await Combat.Kill(who, body);
                    if (!end.Ok) log.Warn($"Dragon fire: {NameOf(who)} lives on: {end.Reason}");
                    return;
                }
                if (!world.TryGetHealth(who, out var health) || health.Max <= 0) return;
                var hit = await Combat.DamageOfKind(who, Math.Max(1, (int)Math.Round(health.Max * share * Rules.Hurts)), DamageType.Fire, body);
                log.Info(hit.Ok ? $"Dragon fire: {NameOf(who)} had {hit.HealthBefore} of {health.Max} health and has {hit.HealthAfter}" : $"Dragon fire: nothing of it reached {NameOf(who)}: {hit.Reason}");
            }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { Once("harm", $"A dragon's fire does nothing here: {e.Message}"); }
        }
    }

    /// <summary>What a fire or a poison takes comes from the game's own entity for that effect, and only such a one has this.</summary>
    private static bool Lingers(EntityId source)
    {
        try { return World.Has(source, "BuffNetworkData"); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return false; }
    }

    private static DragonWeapon With(EntityHurtEvent e, bool lingers) =>
        lingers ? DragonWeapon.Lingers : (e.Attacks & AttackCategories.Magic) != 0 ? DragonWeapon.Spell : (e.Attacks & AttackCategories.Melee) != 0 ? DragonWeapon.Blade : DragonWeapon.Shot;

    /// <summary>How many times a hit counts there. While her fire comes out of it, her mouth is open.</summary>
    private double Counts(EntityId body, LimbTarget? struck) =>
        (struck?.Counts ?? 1) * (struck?.Part == DragonLimb.Head && _jetOf == body ? DragonNumbers.OpenMouth : 1);

    private void OnHurt(EntityHurtEvent e)
    {
        if (e.HealthMax <= 0) return;
        // Nobody did it: the ground it brushed against.
        if (e.OwnerPlayer.IsNone && e.Attacker.IsNone)
        {
            e.Cancel();
            return;
        }
        WorldPosition? place = e.Position == default ? null : e.Position;
        var (body, lingers) = (_bodies.GetValueOrDefault(e.Target), Lingers(e.Source));
        // Where she burns or is poisoned is no place on her: that counts as it is.
        var struck = !lingers && place is { } on ? body?.Targets?.Struck(on) : null;
        if (Hit(e.Target, e.OwnerPlayer, Counts(e.Target, struck) * e.Amount / e.HealthMax, place, (double)e.HealthBefore / e.HealthMax, lingers) is not { } share) return;
        if ((place ?? body?.Feet) is { } at) Seen(show => show.Struck(new(e.Target, at, e.OwnerPlayer.IsNone ? e.Attacker : e.OwnerPlayer, struck?.Part ?? DragonLimb.Breast, With(e, lingers), (float)share, share > 0)));
        if (!e.OwnerPlayer.IsNone && world.CharacterOf(e.OwnerPlayer) is { IsNone: false } character) _fighters[e.OwnerPlayer] = character;
        // The last of its health it never loses to a hit: the mind lets it fall first.
        var takes = Math.Min((int)Math.Round(share * e.HealthMax), e.HealthBefore - 1);
        if (takes <= 0) e.Cancel();
        else if (takes != e.Amount) e.Amount = takes;
    }

    // --------------------------------------------------------------------------------------------------------- one that is beaten

    /// <summary>The game never kills it: that would play its own death over ours and end the flight in the air. It is on no side any more, full of health and beyond every blow until its body goes.</summary>
    public void Beaten(EntityId body, IReadOnlyCollection<EntityId> by, double vukahs)
    {
        StopJet();
        if (_bodies.TryGetValue(body, out var mine))
        {
            mine.Beaten = true;
            mine.Targets?.TakeOff();
            mine.Targets = null;
        }
        try
        {
            // Nobody fights what is on no side, and a full bar isn't shown.
            var dragon = Kiln.Creatures.Of(body);
            dragon.Faction = Faction.Environment;
            if (world.TryGetHealth(body, out var health) && health.Max > 0) Combat.SetHealth(body, health.Max);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or KeyNotFoundException or NotSupportedException) { Once("beaten", $"A beaten dragon still counts as a creature to fight: {e.Message}"); }
        Untouchable(body, true);
        var worth = (uint)Math.Round(DragonNumbers.ExperiencePerVukah * vukahs);
        foreach (var player in by) _ = Learns(_fighters.TryGetValue(player, out var character) ? world.PlayerOf(character) : player, worth);
        _fighters.Clear();
    }

    private void Untouchable(EntityId body, bool on)
    {
        try { Combat.SetInvulnerable(body, on); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("untouchable", $"Kiln doesn't keep blows from a beaten dragon, the mod does: {e.Message}"); }
    }

    private async Task Learns(EntityId player, uint worth)
    {
        try
        {
            // Whoever isn't in the game when it falls gets nothing.
            if (player.IsNone || !Capabilities.Is("kiln.players") || Kiln.Players.Find(player) is not { } who) return;
            var got = await who.Progression.AddExperience(worth, ExperienceSource.Combat);
            log.Info(got.Ok ? $"{who.Name} gets {worth} experience for the dragon" : $"{who.Name} gets no experience for the dragon: {got.Reason}");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("experience", $"Nobody gets experience for a dragon here: {e.Message}"); }
    }

    public IReadOnlyList<(string Item, int Count)> Loot() =>
        Blocks.Find(DragonKinds.Loot, HorseKinds.ModId) is LootTableHandle table ? [.. table.Roll().Select(s => (s.Item, s.Count))] : [];

    public async Task<EntityId> Drop(string item, int count, WorldPosition at)
    {
        try
        {
            if (Capabilities.Is("kiln.items") && Items.Lookup(item) is { } known)
            {
                var thing = await Spawn.Item(known.Id.Value, Math.Min(count, ushort.MaxValue), at);
                if (thing.IsNone) Once("item " + item, $"What a dragon left ({count} {item}) doesn't come yet: the game gave nothing back.");
                else
                {
                    _things[thing] = EntityRef.Of(thing);
                    log.Info(FormattableString.Invariant($"Dragon loot: {count} {item} on the ground at ({at.X:0}, {at.Y:0}, {at.Z:0})"));
                }
                return thing;
            }
            Once("item " + item, $"The game has no {item}, a dragon left {count} of it. It waits until it has.");
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Once("item " + item, $"What a dragon left ({count} {item}) doesn't come yet: {e.Message}"); }
        return EntityId.None;
    }

    public bool There(EntityId thing)
    {
        if (!_things.TryGetValue(thing, out var mine)) return false;
        try
        {
            if (!mine.HasSerial) _things[thing] = mine = EntityRef.Of(thing);
            if (mine.IsAlive) return true;
        }
        // The world went before the mod did: nobody took it, so it stays owed.
        catch (KilnUnavailableException) { return true; }
        _things.Remove(thing);
        return false;
    }

    public void TakeBack(EntityId thing)
    {
        try { if (_things.Remove(thing, out var mine) && Capabilities.Is("spawn.destroy")) Spawn.DestroyIfAlive(mine); }
        catch (KilnUnavailableException) when (WorldIsGone) { log.Info("What a dragon left goes with the world that is being closed."); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { Once("take back", $"What a dragon left can't be taken away: {e.Message}"); }
    }
}
