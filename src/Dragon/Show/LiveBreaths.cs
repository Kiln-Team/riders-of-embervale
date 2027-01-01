// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// A dragon's breath through Kiln.Vfx, on this screen alone. There are two: one has the camera and is the game's main thread's, for what goes through the view and for the films; the other draws all the rest, in the round of
/// this screen (<see cref="ScreenRound"/>). What each has said and seen is its own.
/// </summary>
/// <param name="eyes">The one with the camera. Null: it is this one.</param>
internal sealed class LiveBreaths(Logger log, LiveBreaths? eyes = null) : IFireScreen, IFeltScreen, IChargeScreen, ICloudScreen, INightScreen, IBurntScreen, IGroundLightScreen, IHarpoonScreen
{
    private static readonly string[] s_numbers = ["number0", "number1", "number2", "number3", "number4", "number5", "number6", "number7"];

    // What the game's own dragon breath takes. It has names for four of them; the others are known by the number of theirs.
    private const string Flame = "#154e3481", Core = "#144e32ee", Edge = "#124e2fc8", Red = "#ff44800d", Splash = "#a189f3cd", Metres = "distance", To = "targetPosition";
    private static readonly Color s_flame = new(0xff, 0x6a, 0x1c), s_core = new(0xff, 0xa8, 0x46), s_edge = new(0xff, 0x46, 0x10);

    private readonly HashSet<string> _said = [];
    private readonly DragonCamera? _camera = eyes is null ? new(new LiveOwnCamera(), log.Info) : null;
    private readonly CameraRoom _room = new();

    /// <summary>Not World.Position: that answers on the server's tick alone, and in a game that is the server as well this side is another thread.</summary>
    public WorldPosition? Here()
    {
        if (Client.HasLocalPlayer && Vfx.ScreenSlotOf(Client.LocalPlayer, Slot.Head, out _) is { } drawn) return _here = drawn.Position;
        // The player can move while the film is up. If they are out of view, never mistake the camera high above them for their position.
        if (Films) return Client.HasLocalPlayer ? _here ?? eyes?._filmed?.At : null;
        return _here = Seen();
    }

    private WorldPosition? _here;
    private sealed record Stood(WorldPosition At);
    /// <summary>Where the player stood as the film began, and whether there is one: the other one asks for that on its own thread.</summary>
    private volatile Stood? _filmed;
    private volatile bool _filming;

    private void Filming()
    {
        var films = _camera is { Films: true };
        if (films && !_filming) _filmed = _here is { } at ? new(at) : null;
        _filming = films;
    }

    /// <summary>The picture that was drawn last.</summary>
    internal static CameraVisualSnapshot? Picture() => Capabilities.Is("camera.rendered_snapshot") && Camera.GetVisual() is { Ok: true, Snapshot: { } picture } ? picture : null;
    private static WorldPosition? Seen() => Picture()?.Pose.Position;

    public WorldPosition? Eye() => Seen() ?? Here();
    public void Turns(VfxHandle look, int number, float to) => Vfx.Set(look, s_numbers[number], to);
    public void Shines(VfxHandle light, float much) => Vfx.Set(light, "brightness", much);
    public IWindPlayer Winds { get; } = new LiveWind(log);
    public double Volume => HorseSounds.Volume();
    public StormFelt? Pushed => StormWinds.Felt;

    public void Sounds(string cue, EntityId from, double loud)
    {
        try
        {
            var volume = (float)loud * HorseSounds.Volume();
            if (Sound.Available && volume > 0) Sound.PlayOn(SoundId.Named(HorseKinds.ModId, cue), from, volume);
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (_said.Add(cue)) log.Info($"The dragon's '{cue}' is not played: {e.Message}");
        }
    }

    public (WorldPosition At, Vector3 Goes)? Flying(EntityId body, Slot slot)
    {
        if (Vfx.ScreenSlotOf(body, slot, out _) is not { } drawn) return null;
        // The picture it comes from is a few milliseconds old, and she goes 60 metres a second.
        var on = drawn.Velocity * (float)Math.Clamp(drawn.Age.TotalSeconds, 0, 0.05);
        return (new(drawn.Position.X + on.X, drawn.Position.Y + on.Y, drawn.Position.Z + on.Z), drawn.Velocity);
    }

    public Quaternion? Turned(EntityId body, Slot slot) => Vfx.ScreenSlotOf(body, slot, out _)?.Rotation;

    public VfxHandle Begins(string look, WorldPosition at, Quaternion turn, float size, ReadOnlySpan<float> numbers, float shines)
    {
        var first = new VfxParams().Set("brightness", shines);
        for (var i = 0; i < numbers.Length; i++) first.Set(s_numbers[i], numbers[i]);
        return Play(look, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, look), at, turn, size, first, Vfx.UntilStopped));
    }

    public void Tells(VfxHandle look, ReadOnlySpan<float> numbers) => Tell(look, numbers);

    public void Sounds(DragonCue cue, WorldPosition from, double loud) => Heard(cue.Cue, volume => Sound.PlayAt(cue.Id, from, volume, (float)cue.Reach), loud);
    public SoundHandle Starts(DragonCue cue, WorldPosition from, double loud) => Heard(cue.Cue, volume => Sound.PlayAt(cue.Id, from, volume, (float)cue.Reach), loud);
    public SoundHandle Loops(DragonCue cue, EntityId on, double loud) => Heard(cue.Cue, volume => Sound.PlayLoopOn(cue.Id, on, volume, (float)cue.Reach), loud);
    public SoundHandle Plays(DragonCue cue, WorldPosition from, double loud) => Heard(cue.Cue, volume => Sound.PlayAt(cue.Id, from, volume, (float)cue.Reach), loud);
    public void Stops(SoundHandle sound, double fades) => Sound.Stop(sound, TimeSpan.FromSeconds(fades));
    public (WorldPosition At, Quaternion Turn, Vector3 Goes)? Her(EntityId dragon) => HarpoonsSeen.Her(dragon);

    /// <summary>Metres down to which the ground under a chain is looked for: she hangs in it higher than <see cref="GroundDown"/>.</summary>
    private const double ChainsDown = 60;

    public float Over(WorldPosition at)
    {
        try { return Queries.GroundHeight(WorldKind.Client, at with { Y = at.Y + 1 }, ChainsDown) is { Ok: true, Found: true } ground ? (float)Math.Max(at.Y - ground.Height, 0.02) : 0; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return 0; }
    }

    public VfxHandle Shows(string look, WorldPosition at, Vector3 way, in HarpoonLine line, double? lasts)
    {
        // They have no part that could be left out: each piece knows its place along the chain. So with fewer effects two of them aren't shown at all.
        if (Amount != EffectsAmount.Full && look is HarpoonShow.Drum or HarpoonShow.Snaps) return VfxHandle.None;
        var numbers = new VfxParams().Set("number0", line.Long).Set("number1", line.Goes).Set("number2", line.Falls).Set("number6", line.FarHigh).Set("number7", line.High);
        if (!Flashes) numbers.Set("brightness", DragonFeels.Softer);
        return Play(look, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, look), at, DiveSeen.Along(way), 1, numbers, Keeps(lasts)));
    }

    public void Louder(SoundHandle loop, double loud) => Sound.SetVolume(loop, (float)loud * HorseSounds.Volume(), TimeSpan.FromSeconds(0.1));
    public void Quiet(SoundHandle loop) => Sound.Stop(loop, TimeSpan.FromSeconds(0.25));

    private SoundHandle Heard(string cue, Func<float, SoundHandle> play, double loud)
    {
        try
        {
            var volume = (float)loud * HorseSounds.Volume();
            return Sound.Available && volume > 0 ? play(volume) : SoundHandle.None;
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (_said.Add(cue)) log.Info($"The dragon's '{cue}' is not played: {e.Message}");
            return SoundHandle.None;
        }
    }

    public FlightFeel Wanted => Settings.Player.FlightFeel;
    public bool Flashes => Settings.Player.BrightFlashes;
    public float Day => ClientTime.TryGetState(out var now) ? DiveSeen.Day(now.Hours, now.DayStart, now.NightStart) : 0.5f;

    /// <summary>Metres over a place from which its ground is looked for, and how far down.</summary>
    private const double GroundFrom = 3, GroundDown = 9;

    public double? Ground(WorldPosition at) => Ground(at, GroundFrom, GroundDown);

    internal double? Ground(WorldPosition at, double above, double down)
    {
        try { return Queries.GroundHeight(WorldKind.Client, at with { Y = at.Y + above }, down) is { Ok: true, Found: true } ground ? ground.Height : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (_said.Add("ground")) log.Info($"What lies on the ground lies flat: this game can't say how high it is: {e.Message}");
            return null;
        }
    }

    // Only the one with the camera moves the view: the other one's feelings are the same, and are felt there already.
    public void Shake(double now, double metres, double hertz, double down) => _camera?.Shake(now, metres, hertz, down);
    public void Knock(double now, Vector3 way, double metres, bool thrown) => _camera?.Knock(now, way, metres, thrown);

    /// <summary>A film shot (<see cref="DiveShow"/>) shares the one camera with all of this.</summary>
    internal void Film(CameraOverride view)
    {
        _camera?.Film(view);
        Filming();
    }
    internal void FilmEnds()
    {
        _camera?.FilmEnds();
        Filming();
    }
    internal void FilmKicks(Vector3 metres, double rises, double falls) => _camera?.FilmKicks(metres, rises, falls);
    internal bool Films => _camera?.Films ?? eyes is { _filming: true };
    /// <summary>And so does the view of whoever stands at a harpoon.</summary>
    internal void Sees(CameraOverride? view) => _camera?.Sees(view);
    internal void Kicks(Vector3 metres, double rises, double falls) => _camera?.Kicks(metres, rises, falls);
    internal void Widens(double degrees) => _camera?.Widens(degrees);

    /// <summary>The camera has something to do: <see cref="Look"/> is wanted at the next step.</summary>
    public bool Looking => _room.Any || _camera is { Busy: true };

    /// <summary>The view as it is to be now: the shake of her blows, and the room the camera gives her while she fights close by.</summary>
    public void Look(double now, bool near, bool saddled)
    {
        if (_camera is not { } camera) return;
        camera.Stands(near || _room.Any ? _room.Step(now, near, saddled || NeedsOwnView(), GameCamera()) : null);
        camera.Step(now);
        Filming();
    }

    public void StopLooking()
    {
        _camera?.Stop();
        Filming();
    }

    /// <summary>In a menu or dead there is nothing to see of her; and an arrow goes where the game's own camera looks.</summary>
    private static bool NeedsOwnView()
    {
        if (!Settings.Player.DragonFightCamera || !Client.HasLocalPlayer || HarpoonsSeen.Own is not null) return true;
        if (Ui.Screens.Current.Kind is not (ScreenKind.None or ScreenKind.InGame or ScreenKind.Chat)) return true;
        return PlayerStates.Available && PlayerStates.Read(Client.LocalPlayer) is { } now && (now.Is(PlayerStateId.Dead) || now.Is(PlayerStateId.InputRangedCombatArm) ||
            now.Is(PlayerStateId.RangedAim) || now.Is(PlayerStateId.RangedAimAndCharge) || now.Is(PlayerStateId.RangedFire) || now.Is(PlayerStateId.RangedFireEaseOut) || now.Is(PlayerStateId.Casting));
    }

    /// <summary>The game's own camera, which what the mod draws doesn't move. Null while it is not behind a character.</summary>
    private static (double Distance, double Height)? GameCamera()
    {
        if (!Client.HasLocalPlayer || !Render.CameraAvailable) return null;
        var camera = Render.Camera;
        if (!camera.Valid || camera.Distance is not (> 0.5f and < 25)) return null;
        // What it looks at is about the character's head; a camera of the mod's is put over their feet.
        var feet = Vfx.ScreenSlotOf(Client.LocalPlayer, Slot.Root, out _)?.Position.Y;
        return (camera.Distance, feet is { } y ? Math.Clamp(camera.Pivot.Y - y, 0.5, 3) : 1.6);
    }

    public JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way)
    {
        (mouth, way) = (default, Vector3.UnitZ);
        var fire = Vfx.ScreenSlotOf(body, DragonKinds.MouthSlot, out var state);
        var head = Vfx.ScreenSlotOf(body, Slot.Head, out var other);
        if (fire is not { } at || head is not { } from)
            return (fire is null ? state : other) switch { ScreenSlotState.Waiting => JawsSeen.NotYet, ScreenSlotState.NotOnScreen => JawsSeen.Nowhere, _ => JawsSeen.Unknown };
        // From the joint of her head to the place in her mouth: that is the way the fire goes, within a degree, in every clip she breathes in (out/dragon/fx).
        var along = new Vector3((float)(at.Position.X - from.Position.X), (float)(at.Position.Y - from.Position.Y), (float)(at.Position.Z - from.Position.Z));
        if (along.LengthSquared() < 0.01f) return JawsSeen.Unknown;
        (mouth, way) = (at.Position, Vector3.Normalize(along));
        return JawsSeen.Drawn;
    }

    public (WorldPosition At, Quaternion Turn)? Neck(EntityId body) => Vfx.ScreenSlotOf(body, DragonKinds.NeckSlot, out _) is { } neck ? (neck.Position, neck.Rotation) : null;

    public WorldPosition? Throat(EntityId body) => Vfx.ScreenSlotOf(body, DragonKinds.MouthSlot, out _, DragonKinds.Throat)?.Position;

    public VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told)
    {
        var first = new VfxParams().Set("number0", told.Far).Set("number1", told.Down).Set("brightness", told.Bright);
        return Play(look, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, Now(look)), at, turn, size, first, Vfx.UntilStopped));
    }

    public void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told)
    {
        Vfx.Move(look, at, turn);
        Vfx.Set(look, "number0", told.Far);
        Vfx.Set(look, "number1", told.Down);
        Vfx.Set(look, "brightness", told.Bright);
    }

    public void Once(string look, WorldPosition at, Quaternion turn, float size) => Once(look, at, turn, size, 1);

    public void Once(string look, WorldPosition at, Quaternion turn, float size, float share) =>
        Play(look, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, Now(look)), at, turn, size, share < 1 ? new VfxParams().Set("count", share) : null));

    public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts) => Show(look, at, turn, size, number0, number7, lasts, 1);

    public VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts, float share)
    {
        var numbers = new VfxParams();
        if (!float.IsNaN(number0)) numbers.Set("number0", number0);
        if (!float.IsNaN(number7)) numbers.Set("number7", number7);
        if (share < 1) numbers.Set("count", share);
        return Play(look, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, Now(look)), at, turn, size, numbers, Keeps(lasts)));
    }

    public VfxHandle Lies(string look, WorldPosition at, float size, float number0, IReadOnlyList<float> ground, double? lasts, float share)
    {
        var numbers = new VfxParams();
        if (!float.IsNaN(number0)) numbers.Set("number0", number0);
        for (var i = 0; i < ground.Count; i++) numbers.Set($"number{i + 1}", ground[i]);
        if (share < 1) numbers.Set("count", share);
        return Play(look, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, Now(look)), at, Quaternion.Identity, size, numbers, Keeps(lasts)));
    }

    public void Lies(string look, WorldPosition at, float seconds, IReadOnlyList<float> ground) => Lies(look, at, 1, seconds, ground, null, 1);

    private static TimeSpan? Keeps(double? lasts) => lasts is not { } seconds ? null : double.IsInfinity(seconds) ? Vfx.UntilStopped : TimeSpan.FromSeconds(seconds);

    public VfxHandle Throws(string look, WorldPosition from, in RockFlight flight, float size)
    {
        var (leaves, turn, lasts) = (flight.Leaves, flight.Turn, TimeSpan.FromSeconds(flight.Seconds + IFeltScreen.RockLasts));
        var numbers = new VfxParams().Set("number0", flight.Seconds).Set("number1", leaves.X).Set("number2", leaves.Y).Set("number3", leaves.Z).Set("speed", flight.Speed(size));
        return Play(look, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, look), from, turn, size, numbers, lasts));
    }

    // Its solid body flies on whatever the numbers say: only the end of the whole effect takes it away.
    public void Gone(VfxHandle look) => Vfx.Stop(look, true);

    public VfxHandle Wear(string look, EntityId body, Slot slot) =>
        Play(look, () => Vfx.PlayOn(VfxId.Named(HorseKinds.ModId, look), body, slot, parameters: new VfxParams().Set("number0", 1f), lifetime: Vfx.UntilStopped));

    public RageSeen Rage(EntityId body) => RagesSeen.Live.Of(body);
    public void Calm(EntityId body) => RagesSeen.Live.Forgets(body);

    // Stopping alone leaves what is in the air: -1 takes it all (LOOKS.md).
    public void CallsOff(VfxHandle look) => Vfx.Set(look, "number0", -1f);
    public void Moves(VfxHandle look, WorldPosition at, Quaternion turn) => Vfx.Move(look, at, turn);
    public void Stops(VfxHandle look) => Vfx.Stop(look);

    public VfxHandle Fire(WorldPosition mouth, WorldPosition to, float metres, bool splashes)
    {
        var first = new VfxParams().Set(Flame, s_flame).Set(Core, s_core).Set(Edge, s_edge).Set(Red, 0.5f).Set("radius", 0f).Set(Metres, metres).Set(To, Place(to)).Set(Splash, splashes ? 1f : 0f);
        return Play("fire", () => Vfx.PlayAt(DragonKinds.Fire, mouth, null, 1, first, Vfx.UntilStopped));
    }

    public void Aim(VfxHandle fire, WorldPosition mouth, WorldPosition to, float metres, bool splashes)
    {
        Vfx.Move(fire, mouth);
        Vfx.Set(fire, To, Place(to));
        Vfx.Set(fire, Metres, metres);
        Vfx.Set(fire, Splash, splashes ? 1f : 0f);
    }

    public VfxHandle Cloud(WorldPosition at, Quaternion turn, float size, IReadOnlyList<float> ground, bool less)
    {
        var first = new VfxParams().Set("number0", less ? 1f : 0);
        for (var i = 0; i < ground.Count; i++) first.Set($"number{i + 1}", ground[i]);
        return Play(DragonKinds.Belly, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, Now(DragonKinds.Belly)), at, turn, size, first));
    }

    public void BreaksOff(VfxHandle cloud)
    {
        Vfx.Set(cloud, "number0", -1f);
        // And its light with it, which goes out by itself.
        Vfx.Stop(cloud);
    }

    public void End(VfxHandle look, bool atOnce) => Vfx.Stop(look, atOnce);

    public VfxHandle Burnt(bool cracks, WorldPosition at, Quaternion turn, Vector3 metres) =>
        Play("burnt ground", () => Vfx.PlayAt(cracks ? DragonKinds.BurntCracks : DragonKinds.BurntGround, at, turn, 1, new VfxParams().Set("decal_scale", metres), Vfx.UntilStopped));

    public void Lies(VfxHandle mark, WorldPosition at, Quaternion turn, Vector3 metres)
    {
        Vfx.Move(mark, at, turn);
        Vfx.Set(mark, "decal_scale", metres);
    }

    public VfxHandle LiesOnIt(WorldPosition at, Quaternion turn, float wide, ReadOnlySpan<float> numbers)
    {
        var first = new VfxParams();
        for (var i = 0; i < numbers.Length; i++) first.Set(s_numbers[i], numbers[i]);
        return Play(DragonKinds.BurntEdge, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, DragonKinds.BurntEdge), at, turn, wide, first, Vfx.UntilStopped));
    }

    public EffectsAmount Amount => HorseEffects.Amount();
    public bool Lives(VfxHandle mark) => Vfx.IsPlaying(mark);

    /// <summary>The lights of what burns on the ground: all fires say it there.</summary>
    internal GroundLights? Lights { get; set; }

    /// <summary>By the clock this game itself goes by; the server's says nothing here. Without one it is taken for day: those flames can be seen before any sky.</summary>
    public bool Bright => !ClientTime.TryGetState(out var now) || Daylight.Bright(now.Hours, now.DayStart, now.NightStart);
    /// <summary>The look of a fire as it is now: by day some have another (<see cref="DragonKinds.ByDay"/>). Asked once, as it begins.</summary>
    private string Now(string look) => DragonKinds.ByDay.Contains(look) && Bright ? DragonKinds.Day(look) : look;
    public void Burns(WorldPosition at, double seconds, float metres) => Lights?.Burns(at, seconds, metres);
    public void Douses(WorldPosition at) => Lights?.Douses(at);
    public bool Burns(in BurntMark place) => Lights?.Burns(place) == true;
    public VfxHandle Light(WorldPosition at, float metres) =>
        Play(DragonKinds.GroundLight, () => Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, DragonKinds.GroundLight), at, null, metres / 10, new VfxParams().Set("brightness", 0f), Vfx.UntilStopped));
    public void Brightens(VfxHandle light, float share) => Vfx.Set(light, "brightness", share);

    public (WorldPosition At, Quaternion Turn)? Drawn(EntityId body, Slot slot) => Vfx.ScreenSlotOf(body, slot, out _) is { } drawn ? (drawn.Position, drawn.Rotation) : null;

    public VfxHandle Begin(string look, EntityId body, Slot on, Vector3 offset, float size, float count, ReadOnlySpan<float> numbers, double? lasts)
    {
        // An effect on a body takes no size of its own: it is told as a number. All with the play, or the first picture shows the stars somewhere else.
        var first = new VfxParams().Set("size", size);
        if (count < 1) first.Set("count", count);
        for (var i = 0; i < numbers.Length; i++)
            if (!float.IsNaN(numbers[i])) first.Set(s_numbers[i], numbers[i]);
        return Play(look, () => Vfx.PlayOn(VfxId.Named(HorseKinds.ModId, look), body, on, new Offset(offset), first, lasts is { } seconds ? TimeSpan.FromSeconds(seconds) : Vfx.UntilStopped));
    }

    public void Tell(VfxHandle look, ReadOnlySpan<float> numbers)
    {
        for (var i = 0; i < numbers.Length; i++)
            if (!float.IsNaN(numbers[i])) Vfx.Set(look, s_numbers[i], numbers[i]);
    }

    public void Thins(VfxHandle look, float share) => Vfx.Set(look, "count", share);
    public void Fades(VfxHandle look, float left) => Vfx.Set(look, "color", new Color(255, 255, 255, (byte)MathF.Round(255 * Math.Clamp(left, 0, 1))));

    private static Vector3 Place(WorldPosition at) => new((float)at.X, (float)at.Y, (float)at.Z);

    private VfxHandle Play(string what, Func<VfxHandle> play)
    {
        try { return Vfx.Available ? play() : VfxHandle.None; }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (_said.Add(what)) log.Warn($"An effect of the dragon ({what}) isn't shown here: {e.Message}");
            return VfxHandle.None;
        }
    }
}

/// <summary>Both ends of what a dragon shows: the server says it to everybody near, their games draw it.</summary>
internal static class DragonShows
{
    private const string ChannelName = "kiln-warhorse:dragon-show";
    /// <summary>Metres from which a dive is still seen.</summary>
    internal const double Near = 420;
    /// <summary>And from which one sees dust and earth, or that somebody hits her.</summary>
    private const double Dust = 240, Hits = 110;
    /// <summary>A tree that falls is seen from as far as those who fly fight.</summary>
    private const double Trees = 300;

    private static NetChannel? _channel;
    private static RageSays _says = new();
    private static RageHeard _heard = new();
    private static readonly ConcurrentQueue<(RageWord Word, double At, double RoundTrip)> s_rage = new();
    // Drawn in the round of this screen (Shown): all of it is the round's.
    private static LiveBreaths? _screen;
    private static DragonBreaths? _breaths;
    private static FireRoom? _room;
    private static DragonFeels? _feels;
    private static DragonCharges? _charges;
    private static NightShow? _night;
    private static RedSky? _sky;
    private static TreesSeen? _trees;
    private static DragonClouds? _clouds;
    private static DragonGrass? _grass;
    private static BurntSeen? _burntSeen;
    private static GroundLights? _lights;
    private static WildStrips? _strips;
    private static HarpoonShow? _harpoons;
    // The game's main thread's (Parts): the camera, what goes through the view, and the films, which are cut to the picture.
    private static LiveBreaths? _eyes;
    /// <summary>What of her fire and of her weight goes through this player's view, worked out by itself: from the same words and the same picture as what the round draws, so that it is in the camera in the step it is told in.</summary>
    private static DragonBreaths? _burns;
    private static DragonFeels? _felt;
    private static DiveShow? _dive;
    private static FinishShow? _finish;
    /// <summary>The world has been left since the last step of the main thread, and since the last round.</summary>
    private static volatile bool _left, _leftShown;
    private static volatile bool _holds;
    /// <summary>Whether this player holds interact down. Any thread.</summary>
    internal static void Holds(bool interact) => _holds = interact;
    /// <summary>Somebody finishes a dragon near them, says the server.</summary>
    internal static void Hear(FinishView view) => _finish?.Hear(view);
    /// <summary>They want no more of that scene.</summary>
    internal static Action SkipsFinish { get; set; } = static () => { };
    private static bool _near, _saddled;
    /// <summary>When this step of the main thread is.</summary>
    private static double _now;

    /// <summary>What the panels of this player's screen know for the camera: a dragon fights close by; they sit in a saddle. Said at every step (src/Kit/KitClient.cs).</summary>
    internal static void Fight(bool near, bool saddled) => (_near, _saddled) = (near, saddled);

    /// <summary>The server's own book of the ground that dragons have burnt; null where no world is run.</summary>
    internal static BurntGround? Burnt { get; private set; }

    /// <summary>A world begins here; null: it ends.</summary>
    internal static void Begins(BurntGround? ground)
    {
        Burnt?.Reset();
        Burnt = ground;
        _says = new();
        // Whoever plays alone or has others with them leaves it without a word from any server.
        if (ground is null) Leaves();
    }

    internal static void Attach(Logger log)
    {
        _eyes = new(log);
        var view = new ViewAlone(_eyes);
        (_burns, _felt) = (new DragonBreaths(view), new DragonFeels(view, viewAlone: true));
        _screen = new(log, _eyes);
        _burntSeen = new(_screen);
        _screen.Lights = _lights = new(_screen);
        _strips = new(_screen);
        _room = new(_screen);
        _clouds = new(_screen);
        _grass = new(new LiveGrassPresses(log), new LiveGrassScreen(log));
        (_breaths, _feels, _charges, _trees) = (new DragonBreaths(_room), new DragonFeels(_screen), new DragonCharges(_screen), new TreesSeen(_room));
        _parts = Parts(log);
        _night = new(_screen, Random.Shared);
        _sky = new(new LiveSky(log, _screen), Random.Shared);
        _harpoons = new HarpoonShow(_screen);
        _dive = new(new LiveDiveScreen(_eyes, log));
        _finish = new(new LiveDiveScreen(_eyes, log), _eyes, _eyes.Ground, static () => SkipsFinish(), log.Info);
        _channel = Network.Channel(ChannelName, version: "17")
            .Register<DragonBreathWord>((word, _) => { _burns?.Hear(word); _breaths?.Hear(word); }, NetDirection.ToClient)
            .Register<DragonAimWord>((word, _) => { _burns?.Hear(word); _breaths?.Hear(word); }, NetDirection.ToClient)
            .Register<DragonChargeWord>((word, _) => { _charges?.Hear(word); _night?.Hear(word); }, NetDirection.ToClient)
            .Register<DragonNightWord>((word, _) => _night?.Hear(word), NetDirection.ToClient)
            .Register<DragonFeltWord>((word, _) => Hear(word, ridden: word.What == DragonDoes.Bomb), NetDirection.ToClient)
            .Register<DragonStruckWord>((word, _) => _feels?.Hear(word), NetDirection.ToClient)
            .Register<DragonLandedWord>((word, _) => { _felt?.Hear(word); _feels?.Hear(word); }, NetDirection.ToClient)
            .Register<DragonFellsWord>((word, _) => _trees?.Hear(word), NetDirection.ToClient)
            .Register<DragonCloudWord>((word, _) => _clouds?.Hear(word), NetDirection.ToClient)
            .Register<DragonBurntWord>((word, _) => _burntSeen?.Hear(word), NetDirection.ToClient)
            .Register<DragonBurnsWord>((word, _) => _strips?.Hear(word), NetDirection.ToClient)
            .Register<RageWord>((word, context) => s_rage.Enqueue((word, AirRush.Now, context.Sender.RoundTrip?.TotalSeconds ?? 0)), NetDirection.ToClient);
        _channel.Ready += Joined;
        Network.Disconnected += Left;
        // Never raised on a dedicated server.
        Client.Tick += OnStep;
    }

    /// <summary>Whoever comes later sees what burnt before.</summary>
    private static void Joined(NetPeer peer)
    {
        if (!peer.IsServer) Burnt?.Joins(word => _channel?.SendTo(peer, word));
    }

    // The next world has none of these places, no red sky, and no dive that began in this one. What its server tells of it comes after this, and stays.
    private static void Left(NetPeer server)
    {
        Leaves();
        // Its colours and the film would lie over the menu too, and no step comes there. This is the game's main thread.
        try { _dive?.End(); }
        finally
        {
            try { _finish?.End(); }
            finally
            {
                _felt?.End();
                _eyes?.StopLooking();
            }
        }
    }

    /// <summary>The same for what the round draws. For whoever owns that (<see cref="ScreenRound.Leaves"/>).</summary>
    internal static void LeftShown()
    {
        try { _sky?.End(); }
        finally
        {
            try { _feels?.End(); }
            finally { _harpoons?.End(); }
        }
    }

    // Any thread.
    private static void Leaves()
    {
        _sky?.Leaves();
        _dive?.Leaves();
        _finish?.Leaves();
        _felt?.WorldLeft();
        _feels?.WorldLeft();
        s_rage.Clear();
        _heard = new();
        _burntSeen?.WorldLeft();
        _strips?.Left();
        HarpoonsSeen.Forgets();
        (_left, _leftShown) = (true, true);
    }

    internal static void Tell(DragonBurntWord word) => _channel?.SendToAll(word);
    internal static void Tell(DragonBurnsWord word) => _channel?.SendNear(word.At, Dust, word);
    internal static void Tell(DragonBreathWord word) => _channel?.SendNear(word.Mouth, Near, word);
    internal static void Tell(WorldPosition mouth, DragonAimWord word) => _channel?.SendNear(mouth, Near, word);
    internal static void Tell(WorldPosition at, DragonChargeWord word) => _channel?.SendNear(at, Near, word);
    internal static void Tell(WorldPosition at, DragonNightWord word) => _channel?.SendNear(at, Near, word);
    // Her steps are many and felt only near her; grass bends only near who looks on; and her dive, the red sky and what falls out of it are seen as far as she is.
    internal static void Tell(DragonFeltWord word, bool ridden = false)
    {
        // Only the wild fight has a single clock, warning to catch up on, and film. Ridden blows can overlap it.
        if (ridden && word.What == DragonDoes.Bomb) _channel?.SendNear(word.At, Near, word);
        else if (RageWord.Times(word.What)) _channel?.SendNear(word.At, Near, _says.Says(word, AirRush.Now));
        else _channel?.SendNear(word.At, word.What switch { DragonDoes.Steps or DragonDoes.Winds => Hits, DragonDoes.Meteor or DragonDoes.Douses => Near, _ => Dust }, word);
    }

    // A connection can be ready before the player has a body, or the other way round.
    internal static bool CatchUp(EntityId body, EntityId player, double left)
    {
        if (_channel is not { } channel || !Network.Available || !player.IsPlayer) return true;
        try
        {
            if (Network.PeerOf(player) is not { State: NetPeerState.Ready } peer) return false;
            foreach (var word in _says.Joins(body, left, AirRush.Now))
                if (!channel.SendTo(peer, word)) return false;
            return true;
        }
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException) { return false; }
    }

    private static void Hear(DragonFeltWord word, bool ridden = false)
    {
        _felt?.Hear(word, ridden);
        _feels?.Hear(word, ridden);
        _grass?.Hear(word, AirRush.Now);
        if (ridden) _dive?.Ridden(word);
        else
        {
            _dive?.Hear(word);
            _sky?.Hear(word);
        }
    }

    internal static void Tell(EntityId player, DragonLandedWord word) => _channel?.SendTo(player, word);
    internal static void Tell(DragonCloudWord word) => _channel?.SendNear(word.At, Near, word);
    internal static void Tell(DragonFellsWord word) => _channel?.SendNear(word.At, Trees, word);
    internal static void Tell(DragonStruckWord word) => _channel?.SendNear(word.At, Hits, word);

    /// <summary>The view of whoever stands at a harpoon, at every step; null: they don't.</summary>
    internal static void Sees(CameraOverride? view) => _eyes?.Sees(view);
    /// <summary>And it kicks (<see cref="DragonCamera.Kicks"/>): so far, for whoever wants all of what they feel of her.</summary>
    internal static void Kicks(Vector3 metres, double rises, double falls)
    {
        if (DragonFeel.Share(_eyes?.Wanted ?? default) is > 0 and var wanted) _eyes?.Kicks(metres * (float)wanted, rises, falls);
    }

    // At each step of the world on this screen, on the game's main thread. Kiln takes a camera from nowhere else, and a shake or a cut that came with the round would be one picture late.
    private static void OnStep(in TickInfo tick)
    {
        while (s_rage.TryDequeue(out var item))
            if (_heard.Read(item.Word, item.At, item.RoundTrip, AirRush.Now) is { } sign) Hear(sign);
        if (_eyes is not { } eyes || _burns is not { Any: true } && _felt is not { Any: true } && _dive is not { Any: true } && _finish is not { Any: true } && !_left && !_near && !eyes.Looking) return;
        _now = AirRush.Now;
        foreach (var (alone, does) in _parts) alone.Does(does);
    }

    private static (Alone Alone, Action Does)[] _parts = [];

    /// <summary>What stays on the game's main thread, one after the other in each step, and each by itself: one that goes wrong ends what it has begun, rests, and begins anew, and the others go on. It is only the picture of a fight, and
    /// the fight itself is the server's.</summary>
    private static (Alone, Action)[] Parts(Logger log)
    {
        Alone One(string what, Action? ends = null) => new(what, () => log, ends);
        return
        [
            (One("The view that is left of the world before"), Clears),
            (One("How a dragon's weight and fire shake the view", static () =>
            {
                try { _burns?.End(); }
                finally { _felt?.End(); }
            }), Shakes),
            (One("The scene of a dragon's dive", static () => _dive?.End()), static () => { if (_dive is { Any: true } dive) dive.Step(_now, DragonFeel.Share(_eyes?.Wanted ?? default)); }),
            (One("The scene of a dragon's end", static () => _finish?.End()), static () => { if (_finish is { Any: true } finish) finish.Step(_now, _holds, DragonFeel.Share(_eyes?.Wanted ?? default)); }),
            (One("The wider view of a dive"), static () => _eyes?.Widens(_dive?.Wider(_now) ?? 0)),
            (One("The view beside a dragon", static () => _eyes?.StopLooking()), static () => _eyes?.Look(_now, _near, _saddled)),
        ];
    }

    /// <summary>What is drawn and heard of her on this screen, in the round beside the game (<see cref="ScreenRound"/>). An effect that begins there is this player's alone, also in a game that is the server as well.</summary>
    internal static (Alone, Action)[] Shown(Func<Logger?> log) =>
    [
        ScreenRound.Job("What is left on the screen of the world before", log, ClearsShown),
        ScreenRound.Job("The fire of dragons", log, Fires, static () =>
        {
            try { _breaths?.End(); }
            finally
            {
                try { _trees?.End(); }
                finally { _room?.Stop(); }
            }
        }),
        ScreenRound.Job("The weight of a dragon, as it is felt", log, static () => _feels?.Step(AirRush.Now), static () => _feels?.End()),
        ScreenRound.Job("The sign before a dragon's fire", log, static () => { if (_charges is { Any: true } charges) charges.Step(AirRush.Now); }, static () => _charges?.End()),
        ScreenRound.Job("The night of a dragon", log, static () => { if (_night is { Any: true } night) night.Step(AirRush.Now); }, static () => _night?.End()),
        ScreenRound.Job("The red sky", log, static () => { if (_sky is { Any: true } sky) sky.Step(AirRush.Now); }, static () => _sky?.End()),
        ScreenRound.Job("The dust and earth of a dragon", log, static () => { if (_clouds is { Any: true } clouds) clouds.Step(AirRush.Now); }, static () => _clouds?.End()),
        ScreenRound.Job("The grass under a dragon", log, static () => { if (_grass is { Any: true } grass) grass.Step(AirRush.Now); }, static () => _grass?.End()),
        ScreenRound.Job("Ground that dragons have burnt", log, static () => { if (_burntSeen is { Any: true } burnt) burnt.Step(AirRush.Now); }),
        ScreenRound.Job("Ground that burns", log, static () => { if (_strips is { Any: true } strips) strips.Step(); }),
        ScreenRound.Job("The light of burning ground", log, static () => { if (_lights is { Any: true } lights) lights.Step(AirRush.Now); }, static () => _lights?.End()),
        ScreenRound.Job("The harpoons of a dragon's trap", log, HarpoonsSeen.Step, HarpoonsSeen.Forgets),
        ScreenRound.Job("What is heard of the harpoons, and flies at them", log, static () => { if (HarpoonsSeen.Any || _harpoons is { Any: true }) _harpoons?.Step(HarpoonsSeen.All, HarpoonsSeen.Now, HarpoonsSeen.Eyes); }, static () => _harpoons?.End()),
    ];

    private static void Clears()
    {
        if (!_left) return;
        _left = false;
        try
        {
            _eyes?.StopLooking();
            _dive?.End();
            _finish?.End();
        }
        catch
        {
            _left = true;   // the rest of it is still to do
            throw;
        }
    }

    private static void ClearsShown()
    {
        if (!_leftShown) return;
        _leftShown = false;
        try
        {
            _harpoons?.End();
            _lights?.End();
            _sky?.End(keepWords: true);
        }
        catch
        {
            _leftShown = true;
            throw;
        }
    }

    /// <summary>What the camera is told of her in this step.</summary>
    private static void Shakes()
    {
        if (_burns is not { } burns || _felt is not { } felt) return;
        var trembles = 0.0;
        if (burns.Any)
        {
            burns.Step(_now);
            if (_eyes?.Here() is { } here && burns.Near(here) is { } fire)
            {
                if (fire.Bursts) felt.BurstsOut(fire.Away, _now);
                trembles = felt.Trembles(fire.Away);
            }
        }
        felt.Step(_now, trembles);
    }

    private static void Fires()
    {
        if (_breaths is not { } breaths || _room is not { } room || _trees is not { } trees || !breaths.Any && !room.Any && !trees.Any) return;
        var now = AirRush.Now;
        room.Begins(now, _screen?.Here(), breaths.WildBurns);
        breaths.Step(now);
        trees.Step(now);
        room.Fits();
    }

    /// <summary>The mod goes: all that the round has begun. For whoever owns it (<see cref="ScreenRound.Leaves"/>).</summary>
    internal static void EndShown()
    {
        _burntSeen?.End();
        _lights?.End();
        _breaths?.End();
        _trees?.End();
        _room?.Stop();
        _feels?.End();
        _charges?.End();
        _night?.End();
        _sky?.End();
        _clouds?.End();
        _grass?.End();
        _harpoons?.End();
    }

    internal static void Detach()
    {
        Client.Tick -= OnStep;
        Network.Disconnected -= Left;
        if (_channel is { } channel) channel.Ready -= Joined;
        // The round has ended it by now; and where there was none, this does.
        EndShown();
        (_burntSeen, _lights, _strips, _harpoons) = (null, null, null, null);
        _dive?.End();
        _finish?.End();
        _burns?.End();
        _felt?.End();
        (_dive, _finish, _burns, _felt) = (null, null, null, null);
        _eyes?.StopLooking();
        _eyes = null;
        (_near, _saddled) = (false, false);
        (_clouds, _grass, _night, _sky) = (null, null, null, null);
        (_channel, _breaths, _room, _feels, _charges, _trees, _screen) = (null, null, null, null, null, null, null);
        _parts = [];
    }
}

/// <summary>The running game, for <see cref="DragonShow"/>.</summary>
internal sealed class LiveDragonShow(LiveWorld world, Logger log, Func<IReadOnlyCollection<Ride>>? rides = null, Func<EntityId, float>? sizes = null, bool ridden = false) : IDragonShowHost
{
    private readonly HashSet<string> _said = [];

    public double? Ground(WorldPosition from, double down) => world.GroundFar(from, down);

    public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => World.Transform(body) is { } now ? (now.Position, now.Rotation) : null;

    public float Size(EntityId body) => sizes?.Invoke(body) ?? 1;

    public IReadOnlyList<EntityId> Near(WorldPosition at, double metres) =>
        [.. world.InGame.Select(p => (Player: p, Away: world.PositionOf(p)?.DistanceTo(at) ?? double.PositiveInfinity)).Where(p => p.Away <= metres).OrderBy(static p => p.Away).Select(static p => p.Player)];

    public bool Ridden => ridden;
    public void Tell(DragonBreathWord word) => DragonShows.Tell(word);
    public void Tell(DragonFeltWord word) => DragonShows.Tell(word, ridden);
    public void Tell(DragonStruckWord word) => DragonShows.Tell(word);
    public void Tell(DragonCloudWord word) => DragonShows.Tell(word);
    public void Tell(DragonBurnsWord word) => DragonShows.Tell(word);
    public void Burns(in DragonSign sign) => DragonShows.Burnt?.Does(sign);
    public void Burns(WorldPosition at, float metres) => DragonShows.Burnt?.Burns(at, metres);
    public EffectsAmount Amount => HorseEffects.Amount();

    public void Tell(EntityId on, DragonLandedWord word)
    {
        try { DragonShows.Tell(on, word); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (_said.Add("landed")) log.Warn($"Whoever a dragon strikes doesn't feel it more than who stands by: {e.Message}");
        }
    }

    public void Jolts(EntityId rider, double metres)
    {
        if (rides is null) return;
        foreach (var ride in rides())
        {
            if (ride.Rider != rider || ride.View is not { } view) continue;
            var felt = metres * DragonFeel.Share(FlightFeels.Of(rider));
            if (felt >= SaddleCamera.JoltsLeast * 0.7) view.Jolt(Math.Clamp((felt - SaddleCamera.JoltsLeast) / (SaddleCamera.JoltsMost - SaddleCamera.JoltsLeast), 0.01, 1), 0);
        }
    }

    public void Jolts(WorldPosition at, in FeltShake shake, double hard)
    {
        if (rides is null) return;
        foreach (var ride in rides())
        {
            if (ride.View is not { } view || World.Position(ride.Rider) is not { } here) continue;
            var metres = shake.Metres * hard * shake.Share(here.DistanceTo(at)) * DragonFeel.Share(FlightFeels.Of(ride.Rider));
            // The saddle knows no smaller shake than this one.
            if (metres >= SaddleCamera.JoltsLeast * 0.7) view.Jolt(Math.Clamp((metres - SaddleCamera.JoltsLeast) / (SaddleCamera.JoltsMost - SaddleCamera.JoltsLeast), 0.01, 1), shake.After);
        }
    }
}
