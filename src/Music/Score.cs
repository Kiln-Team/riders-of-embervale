// SPDX-License-Identifier: MIT
// The one table of the music (score.json): pieces, what plays when, and how loud each layer is.
using System.Text.Json;

namespace WarHorse;

/// <summary>Where it is, as the music has to know it: the fight at a trap, the ride on a wild dragon, the taming of a pegasus. What plays then stands in score.json under the same names.</summary>
internal enum TuneStage : byte
{
    None,
    /// <summary>She circles, falls on the bait, eats and listens; from the net on, on the ground; up there; on the ground after that.</summary>
    Lure, Ground, Air, Again,
    /// <summary>She has sprung for her dive; from her blow on, or as she lands without one.</summary>
    Red, Finale,
    /// <summary>Beaten; the scene in which somebody finishes her; dead; and gone.</summary>
    Held, Finish, Killed, Leaves,
    /// <summary>On her back, until she is tamed or has thrown them off. The rider's alone.</summary>
    Ride, Tamed, Thrown,
    /// <summary>A pegasus on the ground begins to trust them; it is up there with them; won; lost. Theirs alone.</summary>
    SkyCall, SkyRide, SkyWon, SkyLost,
    /// <summary>She charges herself up on the ground, before <see cref="Red"/>.</summary>
    Rage,
}

/// <summary>What else counts for how loud a layer is.</summary>
[Flags]
internal enum TuneIs : byte
{
    None = 0,
    /// <summary>She stalks somebody, or nobody is near her; she burns a strip, or beats against a chain; the ride has a break; this player is dead or down; two chains hold her, for one breath, before they tear her down.</summary>
    Calm = 1, Strips = 2, Breaks = 4, Down = 8, Breath = 16,
}

/// <summary>The files a piece is made of. Full: one file has all of it.</summary>
internal enum TuneLayer : byte { Beat, Grand, Metal, Full }

/// <summary>One piece of music.</summary>
/// <param name="Bar">Seconds of one bar, and <paramref name="Bars"/>: so many it has.</param>
/// <param name="Hit">Seconds until its great blow; null: it has none.</param>
/// <param name="With">Its files are begun unheard together with those of the others of this name.</param>
internal sealed record TunePiece(string Name, double Bar, int Bars, bool Loops, double Gain, double? Hit, string With, IReadOnlyList<TuneLayer> Layers)
{
    internal double Length => Bar * Bars;
    // Asked for at every step.
    private readonly string[] _cues = [.. Enum.GetValues<TuneLayer>().Select(l => l == TuneLayer.Full ? $"music-{Name}" : $"music-{Name}-{l.ToString().ToLowerInvariant()}")];
    /// <summary>Under this name art/sound/cues.py has the file cooked.</summary>
    internal string Cue(TuneLayer layer) => _cues[(int)layer];
}

/// <summary>What plays at a stage.</summary>
/// <param name="Cuts">At once, and not on the next bar.</param>
/// <param name="Before">The piece that ends on her blow.</param>
/// <param name="After">Where this one plays and has had its hit already, it plays on.</param>
internal sealed record TuneCue(TunePiece? Plays, bool Cuts, TunePiece? Before, TunePiece? After);

/// <summary>What a layer's loudness depends on.</summary>
internal readonly record struct TuneMood(double Health = 1, int Anger = 0, int Right = 0, TuneIs Is = TuneIs.None);

/// <summary>The table as it is in the mod's dll.</summary>
internal sealed class Score
{
    private const string File = "music.json";
    private static readonly string[] s_moods = ["calm", "strips", "breaks", "down", "breath"];

    private sealed record Row(IReadOnlySet<string>? Plays, double Health, int Anger, int Right, TuneIs Is, IReadOnlyDictionary<TuneLayer, double> Gains, double By, double Fade);

    private readonly Dictionary<string, TunePiece> _pieces = new(StringComparer.Ordinal);
    private readonly Dictionary<TuneStage, TuneCue> _stages = [];
    private readonly List<Row> _rows = [];
    private readonly Dictionary<(TunePiece From, TunePiece To), double> _joins = [];

    /// <summary>Seconds in which the old piece goes out where a new one begins on a bar, where it is cut in, where nothing follows, and where the music is switched off.</summary>
    internal double Crosses { get; }
    internal double Cuts { get; }
    internal double Ends { get; }
    internal double Stops { get; }
    /// <summary>So long without a word of the server, and it is over.</summary>
    internal double Silence { get; }
    /// <summary>What doesn't loop only begins if its stage is no older.</summary>
    internal double Late { get; }
    /// <summary>What a loop has after its last bar.</summary>
    internal double Seam { get; }
    /// <summary>With less than this until her blow the piece before it isn't begun any more.</summary>
    internal double DiveLeast { get; }
    /// <summary>So long after its bars a piece that doesn't loop may ring on.</summary>
    internal double RingsOut { get; }
    /// <summary>So long a file is begun unheard, and after how long once more.</summary>
    internal double Warms { get; }
    internal double WarmsAgain { get; }
    /// <summary>As loud as this is what isn't to be heard.</summary>
    internal double Unheard { get; }
    /// <summary>Metres from the bait within which one begins to hear it, and beyond which one doesn't any more.</summary>
    internal double Near { get; }
    internal double Far { get; }
    /// <summary>And from an animal with wings that begins to trust somebody.</summary>
    internal double Call { get; }

    internal IReadOnlyCollection<TunePiece> Pieces => _pieces.Values;
    internal TunePiece? Find(string name) => _pieces.GetValueOrDefault(name);
    internal TuneCue Of(TuneStage stage) => _stages[stage];

    /// <summary>Seconds in which the old piece goes out where this one begins; 0: it is cut off.</summary>
    /// <param name="cuts">The new one is cut in at once, and not on a bar.</param>
    internal double Goes(TunePiece? from, TunePiece to, bool cuts) => from is not null && _joins.TryGetValue((from, to), out var fade) ? fade : cuts ? Cuts : Crosses;

    /// <summary>As it is in the mod's dll.</summary>
    internal static Score Load()
    {
        using var stream = typeof(Score).Assembly.GetManifestResourceStream(File) ?? throw new InvalidOperationException($"{File} is not in the mod's dll");
        using var text = new StreamReader(stream);
        return new(text.ReadToEnd());
    }

    internal Score(string json)
    {
        using var doc = JsonDocument.Parse(json, new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var all = doc.RootElement;
        var times = all.GetProperty("times");
        double Time(string name) => Least(times.GetProperty(name).GetDouble(), 0, name);
        (Crosses, Cuts, Ends, Stops) = (Time("crosses"), Time("cuts"), Time("ends"), Time("stops"));
        (Silence, Late, Seam, DiveLeast) = (Time("silence"), Time("late"), Time("seam"), Time("diveLeast"));
        (RingsOut, Warms, WarmsAgain, Unheard) = (Time("ringsOut"), Time("warms"), Time("warmsAgain"), Time("unheard"));
        double Metres(string name) => all.GetProperty("reach").GetProperty(name).GetDouble();
        (Near, Far, Call) = (Metres("near"), Metres("far"), Metres("call"));
        if (Far < Near) throw new InvalidDataException("reach: far is nearer than near");
        foreach (var one in all.GetProperty("pieces").EnumerateObject())
        {
            var it = one.Value;
            _pieces[one.Name] = new(one.Name, Least(it.GetProperty("bar").GetDouble(), 0.1, one.Name), (int)Least(it.GetProperty("bars").GetInt32(), 1, one.Name), Says(it, "loops"), it.GetProperty("gain").GetDouble(),
                Number(it, "hit"), it.GetProperty("with").GetString()!, it.TryGetProperty("layers", out var layers) ? [.. layers.EnumerateArray().Select(l => Layer(l.GetString()!)).Order()] : [TuneLayer.Full]);
        }
        foreach (var one in all.GetProperty("stages").EnumerateObject())
            _stages[Enum.Parse<TuneStage>(one.Name)] = new(Piece(one.Value, "plays"), Says(one.Value, "cuts"), Piece(one.Value, "before"), Piece(one.Value, "after"));
        foreach (var stage in Enum.GetValues<TuneStage>())
            if (!_stages.ContainsKey(stage)) throw new InvalidDataException($"stages: {stage} is missing");
        foreach (var it in all.GetProperty("joins").EnumerateArray())
            if (!_joins.TryAdd((Known(it.GetProperty("from").GetString()!), Known(it.GetProperty("to").GetString()!)), Least(it.GetProperty("fade").GetDouble(), 0, "joins")))
                throw new InvalidDataException("joins: two pieces are there twice");
        foreach (var it in all.GetProperty("mix").EnumerateArray())
        {
            HashSet<string>? plays = it.TryGetProperty("plays", out var names) ? [.. names.EnumerateArray().Select(n => Known(n.GetString()!).Name)] : null;
            var moods = TuneIs.None;
            foreach (var name in s_moods)
                if (Says(it, name)) moods |= Enum.Parse<TuneIs>(name, ignoreCase: true);
            var gains = Enum.GetValues<TuneLayer>().Select(l => (Layer: l, Gain: Number(it, l.ToString().ToLowerInvariant()))).Where(l => l.Gain is not null).ToDictionary(l => l.Layer, l => l.Gain!.Value);
            _rows.Add(new(plays, Number(it, "health") ?? double.PositiveInfinity, (int)(Number(it, "anger") ?? 0), (int)(Number(it, "right") ?? 0), moods, gains, Number(it, "by") ?? 1, it.GetProperty("fade").GetDouble()));
        }

        TunePiece? Piece(JsonElement of, string name) => of.TryGetProperty(name, out var it) ? Known(it.GetString()!) : null;
        TunePiece Known(string name) => Find(name) ?? throw new InvalidDataException($"there is no piece {name}");
    }

    private static bool Says(JsonElement of, string name) => of.TryGetProperty(name, out var it) && it.GetBoolean();
    private static double? Number(JsonElement of, string name) => of.TryGetProperty(name, out var it) ? it.GetDouble() : null;
    private static TuneLayer Layer(string name) => Enum.Parse<TuneLayer>(name, ignoreCase: true);
    private static double Least(double value, double least, string what) => value >= least ? value : throw new InvalidDataException($"{what}: {value} is less than {least}");

    /// <summary>How loud this layer of a piece is now, and in how many seconds it gets there.</summary>
    internal (double Gain, double Fade) Mix(TunePiece piece, TuneLayer layer, in TuneMood mood)
    {
        var (gain, by, fade) = (1.0, 1.0, Crosses);
        foreach (var row in _rows)
        {
            if (row.Plays?.Contains(piece.Name) == false || mood.Health > row.Health || mood.Anger < row.Anger || mood.Right < row.Right || (mood.Is & row.Is) != row.Is) continue;
            if (row.Gains.TryGetValue(layer, out var says)) (gain, fade) = (says, row.Fade);
            if (row.By == 1) continue;
            (by, fade) = (by * row.By, row.Fade);
        }
        return (Math.Clamp(Math.Max(gain * by * piece.Gain, Unheard), 0, 1), fade);
    }
}
