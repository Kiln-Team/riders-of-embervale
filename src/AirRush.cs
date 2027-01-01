// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>How fast one flying animal and the tips of its wings go through the air, as this screen draws them.</summary>
internal sealed class AirMotion
{
    /// <summary>What it was after one picture, all of it from the same one: the round of this screen reads it while the next is being drawn.</summary>
    internal sealed record Picture(WorldPosition At, double Speed, double Tips, double Path, AirLook? Look);

    /// <summary>Metres between two frames that are no flight: it was moved.</summary>
    private const double Jump = 8;
    /// <summary>Seconds over which the speeds are taken: from one frame to the next a drawn place is a little early or late.</summary>
    private const double Calm = 0.12, CalmTips = 0.05, CalmLoad = 0.15;
    private const double Gravity = 9.81;

    private double _x, _y, _z, _when = double.NaN, _flown = double.NegativeInfinity;
    private Vector3 _left, _right, _way, _bends;

    /// <summary>Metres per second: of the body, and of the faster of the two tips.</summary>
    internal double Speed { get; private set; }
    internal double Tips { get; private set; }
    /// <summary>Degrees its way goes up.</summary>
    internal double Path { get; private set; }
    /// <summary>What its wings hold, in g: 1 as it goes straight on, more the harder its way bends.</summary>
    internal double Load { get; private set; } = 1;
    /// <summary>The look it flies in; null once it is on the ground.</summary>
    internal AirLook? Look { get; private set; }
    /// <summary>When it was drawn last, and when it last flew.</summary>
    internal double Seen => Volatile.Read(ref _when);
    internal double Flown => Volatile.Read(ref _flown);
    /// <summary>The newest picture. Any thread; everything else but those two is for the thread that draws.</summary>
    internal Picture Last => _last;
    private volatile Picture _last = new(default, 0, 0, 0, null);

    /// <summary>One frame: where the body is, and the tips seen from there.</summary>
    internal void Step(double x, double y, double z, Vector3 left, Vector3 right, AirLook? look, double now)
    {
        Goes(x, y, z, left, right, look is not null, now);
        Look = look;
        Shows();
    }

    /// <param name="flies">Whether it is in the air, for one whose looks are its own.</param>
    internal void Step(double x, double y, double z, Vector3 left, Vector3 right, bool flies, double now)
    {
        Goes(x, y, z, left, right, flies, now);
        Shows();
    }

    private void Shows() => _last = new(new(_x, _y, _z), Speed, Tips, Path, Look);

    private void Goes(double x, double y, double z, Vector3 left, Vector3 right, bool flies, double now)
    {
        var passed = now - _when;
        var (mx, my, mz) = (x - _x, y - _y, z - _z);
        var far = Math.Sqrt(mx * mx + my * my + mz * mz);
        if (!(passed is > 0 and < 0.25) || far > Jump)
        {
            // Two frames at one time say nothing; anything else begins anew.
            if (passed == 0) return;
            (Speed, Tips, Path, Load, _way, _bends) = (0, 0, 0, 1, default, default);
        }
        else
        {
            var body = new Vector3((float)mx, (float)my, (float)mz);
            var tips = Math.Max((body + left - _left).Length(), (body + right - _right).Length());
            Speed += (far / passed - Speed) * (1 - Math.Exp(-passed / Calm));
            Tips += (tips / passed - Tips) * (1 - Math.Exp(-passed / CalmTips));
            Bends(body / (float)passed, passed);
        }
        (_x, _y, _z, _left, _right) = (x, y, z, left, right);
        if (flies) Volatile.Write(ref _flown, now);
        Volatile.Write(ref _when, now);
    }

    /// <summary>Which way it goes, and how hard that bends. The way alone says it: how far it is from one picture to the next comes out a little too long or too short.</summary>
    private void Bends(Vector3 fast, double passed)
    {
        var was = _way;
        _way = was == default ? fast : Vector3.Lerp(was, fast, (float)(1 - Math.Exp(-passed / Calm)));
        var speed = _way.Length();
        if (speed < 0.5f)
        {
            (Path, Load, _bends) = (0, 1, default);
            return;
        }
        var ahead = _way / speed;
        Path = Math.Asin(Math.Clamp(ahead.Y, -1, 1)) * 180 / Math.PI;
        if (was.Length() < 0.5f) return;
        _bends = Vector3.Lerp(_bends, (ahead - Vector3.Normalize(was)) / (float)passed, (float)(1 - Math.Exp(-passed / CalmLoad)));
        var holds = _bends * speed + Vector3.UnitY * (float)Gravity;
        Load = (holds - ahead * Vector3.Dot(holds, ahead)).Length() / Gravity;
    }
}

/// <summary>How loud the two layers of the wind are, from 0 to 1.</summary>
/// <param name="Rush">The deep one: the wind the game plays for its own glider.</param>
/// <param name="Roar">The bright one on top of it, at high speed.</param>
internal readonly record struct WindLevels(double Rush, double Roar)
{
    /// <summary>Metres from the camera within which what hums on a horse is heard in full, and at which it is not heard any more. A wind has the animal's own (<see cref="WindMarks"/>).</summary>
    internal const double Near = 18, Far = 45;

    /// <summary>How much of a sound is left <paramref name="metres"/> away from it.</summary>
    internal static double Closeness(double metres, double near = Near, double far = Far) => Math.Clamp((far - metres) / (far - near), 0, 1);
}

/// <summary>What <see cref="AirWind"/> needs of the game's sounds. Tests put their own in its place.</summary>
internal interface IWindPlayer
{
    /// <summary>Begins a loop; none, if it can't be played now.</summary>
    SoundHandle Begin(string cue, float volume);
    bool Plays(SoundHandle loop);
    void Turn(SoundHandle loop, float volume, TimeSpan within);
    void End(SoundHandle loop, TimeSpan within);
}

/// <summary>The wind in the ears of who flies: two loops that are turned up and down with the speed. One wind of each kind for this screen, whoever makes it.</summary>
/// <param name="rush">The cue of the deep layer, null for none; <paramref name="roar"/> of the bright one.</param>
/// <param name="settles">Seconds in which it dies down.</param>
internal sealed class AirWind(IWindPlayer player, string? rush, string? roar, double settles = AirWind.Settles)
{
    /// <summary>Seconds in which it swells, and in which it dies down.</summary>
    internal const double Swells = 0.18, Settles = 0.45;
    /// <summary>Quieter than this is not played; below half of it a loop that plays ends.</summary>
    internal const double Heard = 0.02;
    /// <summary>Seconds until a loop that couldn't begin, or ended by itself, is tried again.</summary>
    private const double Again = 2;

    private struct Layer { internal SoundHandle Loop; internal double Level, Said, TryAt, LookAt; }
    private Layer _rush, _roar;

    internal (double Rush, double Roar) Levels => (_rush.Level, _roar.Level);
    /// <summary>Nothing plays and nothing is on its way.</summary>
    internal bool Silent => _rush is { Loop.IsNone: true, Level: < Heard / 2 } && _roar is { Loop.IsNone: true, Level: < Heard / 2 };

    /// <summary>Lets <paramref name="seconds"/> pass. <paramref name="volume"/>: the server's, from 0 to 1.</summary>
    internal void Step(double seconds, double now, WindLevels wanted, double volume)
    {
        Step(ref _rush, rush, wanted.Rush * volume, seconds, now);
        Step(ref _roar, roar, wanted.Roar * volume, seconds, now);
    }

    private void Step(ref Layer layer, string? cue, double wanted, double seconds, double now)
    {
        if (cue is null) return;
        layer.Level += (wanted - layer.Level) * (1 - Math.Exp(-Math.Max(0, seconds) / (wanted > layer.Level ? Swells : settles)));
        if (layer.Loop.IsNone)
        {
            if (layer.Level < Heard || now < layer.TryAt) return;
            layer.Loop = player.Begin(cue, (float)layer.Level);
            (layer.Said, layer.TryAt, layer.LookAt) = (layer.Level, now + Again, now + Again);
            return;
        }
        if (now >= layer.LookAt)
        {
            layer.LookAt = now + Again;
            if (!player.Plays(layer.Loop))
            {
                layer.Loop = SoundHandle.None;                       // the world ended under it, or the game took its voice away
                return;
            }
        }
        if (layer.Level < Heard / 2 && wanted < Heard / 2)
        {
            player.End(layer.Loop, TimeSpan.FromSeconds(0.25));
            (layer.Loop, layer.Level) = (SoundHandle.None, 0);
        }
        else if (Math.Abs(layer.Level - layer.Said) > 0.004)
        {
            // The next step comes within the fade: so it is one line and no stairs.
            player.Turn(layer.Loop, (float)layer.Level, TimeSpan.FromSeconds(0.06));
            layer.Said = layer.Level;
        }
    }

    internal void End()
    {
        foreach (var loop in new[] { _rush.Loop, _roar.Loop })
            if (!loop.IsNone) player.End(loop, TimeSpan.FromSeconds(0.1));
        (_rush, _roar) = (default, default);
    }
}

/// <summary>
/// The part on a player's own game that sees to the air around a flying animal. It goes by what this screen draws, frame by frame, and by nothing
/// the server would have to say: how fast the body and the tips of the wings really are. What there is to see and hear of one is its file's
/// (<see cref="AirMarks"/>). Where this can't be, it flies in silence and leaves no line.
/// </summary>
internal sealed class AirRush(Logger log, RiderLeans ridden)
{
    private const double TriesAgain = 1, Forgets = 0.3;
    /// <summary>Seconds after it came down for which it is still watched: until its lines have ended.</summary>
    private const double Watched = 3;

    private readonly ConcurrentDictionary<EntityId, AirFlyer> _flying = new();
    /// <summary>One for each pair of cues that some flyer has had.</summary>
    private readonly ConcurrentDictionary<(string? Rush, string? Roar), AirWind> _winds = new();
    private readonly LiveTrails _lines = new(log);
    private readonly LiveBursts _bursts = new(log);
    private readonly LiveWaterPresses _presses = new(log, LiveWaterPresses.Dragons);
    private readonly LiveWind _windPlayer = new(log);
    private readonly BoostEdge _edge = new(new LiveEdge(log));
    private readonly DrawnEye _eye = new();
    private ProgramWrap? _slots;
    private IDisposable? _beats;
    private double _triesAt, _steppedAt = double.NaN;
    private volatile bool _off, _flies;

    /// <summary>What the player at this screen wants to feel of a flight. Asked at every picture and from the game's own threads: it must be quick, and safe there. The wind is no part of it, it has its own sliders.</summary>
    internal Func<FlightFeel> Feel { get; init; } = static () => FlightFeel.Full;

    internal static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private bool Silent
    {
        get
        {
            foreach (var (_, wind) in _winds)
                if (!wind.Silent) return false;
            return true;
        }
    }

    /// <summary>The tick thread, every step: only there a program of the game's can be wrapped.</summary>
    internal void Tick()
    {
        if (!_flies || _slots is not null || _off) return;
        var now = Now;
        if (now >= _triesAt) Begin(now);
    }

    /// <summary>In the round of this screen (<see cref="ScreenRound"/>).</summary>
    internal void Round()
    {
        var now = Now;
        _flies = ridden.AnyFlies || AnyWatched(now);
        foreach (var (id, flyer) in _flying)
            if (now - flyer.Motion.Flown > 5 && !flyer.Runs) _flying.TryRemove(new(id, flyer));
        if (!_flying.IsEmpty || !Silent) Step(now);
    }

    private bool AnyWatched(double now)
    {
        foreach (var (_, flyer) in _flying)
            if (now - flyer.Motion.Flown < Watched) return true;
        return false;
    }

    /// <summary>Whoever owns what the round does (<see cref="ScreenRound.Leaves"/>).</summary>
    internal void End()
    {
        _off = true;
        _beats?.Dispose();
        foreach (var (_, wind) in _winds) wind.End();
        _edge.End();
        foreach (var flyer in _flying.Values) flyer.End();
    }

    private void Begin(double now)
    {
        _triesAt = now + TriesAgain;
        if (!Capabilities.Is(HorseSprings.Capability)) return;
        try
        {
            if (Systems.Wrap(HorseSprings.Slots, new WrapOptions { World = WorldKind.Client }) is not { Ok: true, Wrap: { } slots }) return;
            _slots = slots;
            slots.Disabled += e => Off($"{HorseSprings.Slots}, {e.Stage}: {e.Reason}");
            // This program runs for all that is drawn. While nobody flies it is passed over at once.
            slots.When(_ => _flies && !_off).AfterEach((ref EntityView e) => See(ref e));
            _beats = LiveBeats.Listen(log, (animal, sound) => _flies && !_off && _flying.TryGetValue(animal, out var flyer) && flyer.Hushes(sound, Now));
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Off(e.Message); }
    }

    private void Off(string why)
    {
        if (_off) return;
        _off = true;
        log.Warn($"No wind and no lines in the air here: {why}");
    }

    // On the game's own threads, one creature at a time, once it is drawn where it is and its joints are.
    private void See(ref EntityView e)
    {
        var now = Now;
        _flying.TryGetValue(e.Entity, out var flyer);
        if (!ridden.Flies(e.Entity) && !(flyer is not null && now - flyer.Motion.Flown < Watched)) return;
        if (!e.Has(HorseSprings.Drawn) || !e.Has(HorseSprings.Joints)) return;
        if ((flyer ?? Found(e.Entity)) is not { } it) return;
        ref readonly var body = ref e.Read<HorseSprings.Stance>(HorseSprings.Drawn);
        ref readonly var slots = ref e.Read<HorseSprings.Slotted>(HorseSprings.Joints);
        if ((slots.Ready & it.Slots) != it.Slots) return;
        it.Drawn(body, slots, now);
        // Only now: the round forgets one that has never flown.
        if (flyer is null) _flying[e.Entity] = it;
        if (it.Runs && Look(e.Entity, it) is { } view) it.Tell(view);
    }

    private AirFlyer? Found(EntityId animal)
    {
        if (ridden.Dragons is { } dragons && dragons.Is(animal))
        {
            var hers = OwnAirMarks.Made;
            return new OwnInTheAir(_lines, _bursts, animal, hers, Wind(hers.Wind.Rush, hers.Wind.Roar), hers.Skin is { } skin ? Wind(skin, null) : null, () => dragons.Of(animal),
                _presses, () => WatersUnder.Of(animal, Now));
        }
        return ridden.FlyerOf(animal)?.Air?.Marks is not { } marks ? null
            : new MountInTheAir(_lines, _bursts, animal, marks, marks.Wind is { } wind ? Wind(wind.Rush, wind.Roar) : null, () => ridden.FlightLook(animal));
    }

    private AirWind Wind(string? rush, string? roar) => _winds.GetOrAdd((rush, roar), static (cues, player) => new AirWind(player, cues.Rush, cues.Roar), _windPlayer);

    /// <summary>What this screen is to a flyer now; null while nobody knows where the camera is.</summary>
    private AirScreen? Look(EntityId animal, AirFlyer flyer)
    {
        if (Camera() is not { } view) return null;
        var eye = _eye.Next(view.Frame, view.Pose.Position);
        return new(eye, Vector3.Transform(Vector3.UnitZ, view.Pose.Rotation), eye.DistanceTo(flyer.Motion.Last.At), ridden.IsOwn(animal), HorseEffects.Amount(), Feel());
    }

    private void Step(double now)
    {
        var passed = Math.Clamp(now - _steppedAt, 0, 0.25);
        _steppedAt = now;
        foreach (var (_, wind) in _winds) wind.Step(double.IsNaN(passed) ? 0 : passed, now, _off ? default : Loudest(wind, now), Math.Clamp(HorseSounds.Volume(), 0f, 1f));
        var edges = 0.0;
        foreach (var (id, flyer) in _flying)
        {
            if (_off)
            {
                flyer.End();
                continue;
            }
            var (drawn, view) = (now - flyer.Motion.Seen < Forgets, Look(id, flyer));
            flyer.Step(now, view, drawn);
            if (view is { } it) edges = Math.Max(edges, flyer.Edges(it, drawn));
        }
        _edge.Step(now, edges);
    }

    /// <summary>The loudest of all that fly near by and have this wind.</summary>
    private WindLevels Loudest(AirWind kind, double now)
    {
        var (loudest, eye) = (default(WindLevels), Camera()?.Pose.Position);
        foreach (var (_, flyer) in _flying)
        {
            if (!flyer.Winds.Contains(kind) || now - flyer.Motion.Seen > Forgets) continue;
            var one = flyer.Loud(kind, eye?.DistanceTo(flyer.Motion.Last.At));
            loudest = new(Math.Max(loudest.Rush, one.Rush), Math.Max(loudest.Roar, one.Roar));
        }
        return loudest;
    }

    /// <summary>The camera is so near to a place, or nobody knows where it is.</summary>
    internal static bool Near(WorldPosition at, double metres) => !(Camera()?.Pose.Position.DistanceTo(at) > metres);

    private static CameraVisualSnapshot? Camera()
    {
        try { return Capabilities.Is("camera.rendered_snapshot") && Kiln.Camera.GetVisual() is { Ok: true, Snapshot: { } view } ? view : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return null; }
    }
}

/// <summary>Plays the wind through Kiln.Audio, on this screen alone. In the scene of the game's own wind and birds: it ends with the world.</summary>
internal sealed class LiveWind(Logger log) : IWindPlayer
{
    private bool _said;

    public SoundHandle Begin(string cue, float volume)
    {
        try { return Sound.Available ? Sound.Play2D(SoundId.Named(Mounts.SoundOwner(cue), cue), volume, SoundScene.Ambience) : SoundHandle.None; }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (!_said) log.Info($"The wind '{cue}' is not played: {e.Message}");
            _said = true;
            return SoundHandle.None;
        }
    }

    public bool Plays(SoundHandle loop) => Sound.IsPlaying(loop);
    public void Turn(SoundHandle loop, float volume, TimeSpan within) => Sound.SetVolume(loop, volume, within);
    public void End(SoundHandle loop, TimeSpan within) => Sound.Stop(loop, within);
}
