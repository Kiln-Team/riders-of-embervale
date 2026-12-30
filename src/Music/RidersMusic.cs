// SPDX-License-Identifier: MIT
// Both ends of the music in the running game: the server says where the fight or a ride is, and each player's game plays to it.
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>The music on this player's screen, and the server's words for everybody's. A channel of its own, and nobody needs it: a game without it is no worse a guest, it hears its own music.</summary>
internal static class RidersMusic
{
    private const string ChannelName = "kiln-warhorse:music";
    private static readonly ConcurrentQueue<(TuneWord? Word, TuneTryWord Try, double At, double RoundTrip)> s_heard = new();
    /// <summary>Held by whoever calls the mind: its steps, and the end of the world or the mod.</summary>
    private static readonly Lock s_gate = new();
    private static NetChannel? _channel;
    private static TuneMind? _mind;
    private static LiveTunes? _player;
    private static TuneSays? _says;
    private static Logger? _log;
    /// <summary>A step of the music on this screen. After a fault nothing of ours plays on, and the game has its own music back.</summary>
    private static readonly Alone s_plays = new("The music of the dragon fight and the pegasus", static () => _log, static () => _mind?.Leaves(AirRush.Now));

    /// <summary>The table; null: it can't be read, and there is no music.</summary>
    internal static Score? Score { get; private set; }

    internal static void Attach(Logger log)
    {
        _log = log;
        try { Score = Score.Load(); }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            log.Error(e, "There is no music for the dragon fight and the pegasus: its table can't be read.");
            return;
        }
        _channel = Network.Channel(ChannelName, version: "2", required: false)
            .Register<TuneWord>(static (word, context) => s_heard.Enqueue((word, default, AirRush.Now, context.Sender.RoundTrip?.TotalSeconds ?? 0)), NetDirection.ToClient)
            .Register<TuneTryWord>(static (word, _) => s_heard.Enqueue((null, word, AirRush.Now, 0)), NetDirection.ToClient);
        _mind = new(Score, _player = new(log));
        Network.Disconnected += Left;
        // Never raised on a dedicated server.
        Client.Tick += OnStep;
    }

    /// <summary>A world begins on this server.</summary>
    internal static void Begins(LiveWorld world, Func<Hunts?> hunts, Func<DragonRides?> rides, Func<WildHerds?> wild)
    {
        Ends();
        if (Score is { } score) _says = new(new LiveTuneHost(world, hunts, rides, wild, score, Tell, _log), score);
    }

    /// <summary>One step of the server.</summary>
    internal static void Tick(double seconds) => _says?.Step(seconds);

    /// <summary>The world of this server ends.</summary>
    internal static void Ends()
    {
        var says = _says;
        _says = null;
        try { says?.Ends(); }
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException) { /* nobody is there any more, and their games end it by themselves */ }
        finally { Leaves(); }
    }

    private static void Tell(EntityId player, TuneWord word)
    {
        try { _channel?.SendTo(player, word with { Sent = AirRush.Now }); }
        catch (InvalidOperationException) { /* they have just left */ }
    }

    /// <summary>An admin wants to hear a piece.</summary>
    /// <returns>False: their game can't be told.</returns>
    internal static bool Try(EntityId player, TuneTryWord word)
    {
        try { return _channel?.SendTo(player, word) ?? false; }
        catch (InvalidOperationException) { return false; }
    }

    // At each step of the world on this screen, on the game's main thread.
    private static void OnStep(in TickInfo tick)
    {
        lock (s_gate) s_plays.Does(Plays);
    }

    private static void Plays()
    {
        if (_mind is not { } mind) return;
        while (s_heard.TryDequeue(out var heard))
        {
            if (heard.Word is { } word) mind.Hear(word, heard.At, heard.RoundTrip);
            else mind.Tries(heard.Try.Piece, heard.Try.Layers);
        }
        if (mind.Any) mind.Step(AirRush.Now, Settings.Player.RidersMusic);
    }

    // Music goes on into the menu, where no step comes: so it is ended here. Any thread.
    private static void Left(NetPeer server) => Leaves();

    private static void Leaves()
    {
        lock (s_gate)
        {
            s_heard.Clear();
            _mind?.Leaves(AirRush.Now);
        }
    }

    internal static void Detach()
    {
        Client.Tick -= OnStep;
        Network.Disconnected -= Left;
        Leaves();
        _player?.End();
        (_channel, _mind, _player, _says, _log, Score) = (null, null, null, null, null, null);
    }
}

/// <summary>The running game, for <see cref="TuneMind"/>. Every call of Kiln's here may come from any thread.</summary>
internal sealed class LiveTunes(Logger log) : ITunePlayer
{
    private readonly Dictionary<string, bool> _has = new(StringComparer.Ordinal);
    private readonly Dictionary<long, SoundHandle> _sounds = [];
    private readonly HashSet<string> _said = [];
    private long _last;
    private IDisposable? _ears;
    private volatile bool _hushes;

    private static SoundId Id(string cue) => SoundId.Named(HorseKinds.ModId, cue);

    public bool Has(string cue)
    {
        if (!_has.TryGetValue(cue, out var has)) _has[cue] = has = Quietly(cue, () => Sound.Describe(Id(cue)) is not null);
        return has;
    }

    public long Starts(string cue, double loud)
    {
        var sound = Quietly(cue, () => Sound.Available ? Sound.Play2D(Id(cue), (float)loud, SoundScene.Music) : SoundHandle.None);
        if (sound.IsNone) return 0;
        _sounds[++_last] = sound;
        return _last;
    }

    public void Turns(long sound, double loud, double seconds)
    {
        if (_sounds.TryGetValue(sound, out var it)) Quietly("volume", () => { Sound.SetVolume(it, (float)loud, TimeSpan.FromSeconds(seconds)); return true; });
    }

    public void Stops(long sound, double seconds)
    {
        if (_sounds.Remove(sound, out var it)) Quietly("stop", () => { Sound.Stop(it, TimeSpan.FromSeconds(seconds)); return true; });
    }

    public bool Plays(long sound)
    {
        if (!_sounds.TryGetValue(sound, out var it)) return false;
        if (Quietly("state", () => Sound.IsPlaying(it))) return true;
        _sounds.Remove(sound);
        return false;
    }

    public void Hushes(bool game)
    {
        _hushes = game;
        // Once is enough: what it does then hangs on that word alone.
        if (game && _ears is null) _ears = Quietly("game music", Listens);
    }

    // The game starts a sound, on its own thread and in the middle of its own call: nothing is asked here, and only what is known already counts.
    private IDisposable? Listens() => Audio.GameSoundsAvailable ? Audio.OnGameSound(e =>
    {
        if (_hushes && e.Scene == SoundScene.Music) e.Volume = 0;
    }) : null;

    private T? Quietly<T>(string what, Func<T> does)
    {
        try { return does(); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or FileNotFoundException)
        {
            if (_said.Add(what)) log.Warn($"The music of the dragon fight and the pegasus isn't as it should be ({what}): {e.Message}");
            return default;
        }
    }

    internal void End()
    {
        _hushes = false;
        _ears?.Dispose();
        _ears = null;
        _sounds.Clear();
    }
}

/// <summary>The running game, for <see cref="TuneSays"/>.</summary>
internal sealed class LiveTuneHost(LiveWorld world, Func<Hunts?> hunts, Func<DragonRides?> rides, Func<WildHerds?> wild, Score score, Action<EntityId, TuneWord> tell, Logger? log) : ITuneHost
{
    public IEnumerable<(EntityId Player, WorldPosition At, bool Up)> Players()
    {
        foreach (var player in world.InGame)
            if (world.PositionOf(player) is { } at) yield return (player, at, !world.TryGetHealth(player, out var health) || !health.Dead && health.Current > 0);
    }

    public (TuneNow Now, WorldPosition Bait)? Fight() => hunts()?.Tune;
    public TuneNow? Own(EntityId player) => rides()?.Tune(player) ?? wild()?.Tune(player, score.Call);
    public void Tell(EntityId player, TuneWord word) => tell(player, word);
    public void Notes(TuneStage stage, int hear) => log?.Info($"The music of the dragon fight: {stage}, for {hear} near it.");
}
