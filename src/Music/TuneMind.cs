// SPDX-License-Identifier: MIT
// What plays on one player's screen, and when the next piece begins: on a bar, at once, or so that it ends on her blow. Nothing here knows the running game: that is behind ITunePlayer.
using Kiln;

namespace WarHorse;

/// <summary>The server to one player: where the fight, or their ride, is. On every change, and again about every second.</summary>
/// <param name="In">Seconds since this stage began.</param>
/// <param name="Blow">Seconds until her dive strikes; less than 0: nobody knows of one.</param>
internal readonly record struct TuneWord(TuneStage Stage, float In = 0, float Blow = -1, float Health = 1, byte Anger = 0, byte Right = 0, TuneIs Is = TuneIs.None) : INetMessage<TuneWord>
{
    internal double Sent { get; init; }
    public void Encode(NetWriter w) => w.Byte((byte)Stage).Single(In).Single(Blow).Single(Health).Byte(Anger).Byte(Right).Byte((byte)Is).Double(Sent);
    public static TuneWord Decode(ref NetReader r) => new((TuneStage)r.Byte(), r.Single(), r.Single(), r.Single(), r.Byte(), r.Byte(), (TuneIs)r.Byte()) { Sent = r.Double() };

    internal bool Sound => double.IsFinite(Sent) && Sent >= 0 && Stage <= TuneStage.Rage && In is >= 0 and < 1e6f && Blow is >= -1 and < 1e3f && Health is >= 0 and <= 1;
    internal TuneMood Mood => new(Health, Anger, Right, Is);
}

/// <summary>The server to an admin who wants to hear a piece.</summary>
/// <param name="Piece">Its name; empty: no more of it.</param>
/// <param name="Layers">A bit for each layer that is to be heard, the first for <see cref="TuneLayer.Beat"/>; 0: all of them.</param>
internal readonly record struct TuneTryWord(string Piece, byte Layers) : INetMessage<TuneTryWord>
{
    public void Encode(NetWriter w) => w.String(Piece).Byte(Layers);
    public static TuneTryWord Decode(ref NetReader r) => new(r.String(64), r.Byte());
}

/// <summary>What the music asks the running game.</summary>
internal interface ITunePlayer
{
    /// <summary>The mod has this sound.</summary>
    bool Has(string cue);
    /// <summary>It begins with the next picture.</summary>
    /// <returns>0: it can't.</returns>
    long Starts(string cue, double loud);
    void Turns(long sound, double loud, double seconds);
    void Stops(long sound, double seconds);
    bool Plays(long sound);
    /// <summary>The game's own music is silent as long as this is said.</summary>
    void Hushes(bool game);
}

/// <summary>The music of one player. Called at every step of the world on their screen; <see cref="Hear"/> with each word of the server.</summary>
internal sealed class TuneMind(Score score, ITunePlayer player)
{
    /// <summary>Of the game's own eight voices for music so many at most are ours, and its own tracks need the rest, silent or not.</summary>
    internal const int Voices = 6;
    /// <summary>Seconds until a voice that is cut off has made room for another one; and from when on a beginning isn't on its bar any more, and the piece counts from when it really began.</summary>
    private const double MakesRoom = 0.05, Slack = 0.1;
    /// <summary>Longer than this no step takes.</summary>
    private const double StoodStill = 1;
    /// <summary>In so many seconds a voice is cut off; and a loop that can't begin is tried again after that.</summary>
    private const double Off = 0.02, TriesAgain = 5;

    /// <summary>One layer that plays.</summary>
    private sealed class Voice(TuneLayer layer, long sound, double loud)
    {
        internal TuneLayer Layer => layer;
        internal long Sound => sound;
        internal double Loud = loud;
    }

    private sealed class Playing(TunePiece piece, double from, List<Voice> voices)
    {
        internal TunePiece Piece => piece;
        /// <summary>When its first beat was.</summary>
        internal double From => from;
        internal List<Voice> Voices => voices;
        /// <summary>Nothing of it is heard any more. It stays known: what doesn't loop doesn't begin again at the same stage.</summary>
        internal bool Over => voices.Count == 0;
    }

    /// <summary>A piece that waits for its files, or for room.</summary>
    /// <param name="From">When its first beat was to be.</param>
    /// <param name="Out">Seconds in which the old one goes out; null: that is the same piece, and has its own end.</param>
    private sealed record Waits(TunePiece Piece, double From, double? Out, double Until);

    private TuneWord _word;
    private readonly MessageClock _clock = new();
    private double _sent;
    private double _heard = double.NegativeInfinity;
    private Playing? _now;
    private Waits? _next;
    /// <summary>What goes out or rings on, and until when at the latest.</summary>
    private readonly List<(long Sound, double Until)> _old = [];
    /// <summary>When each file was begun last; and those that are begun unheard now, and until when.</summary>
    private readonly Dictionary<string, double> _warm = new(StringComparer.Ordinal);
    private readonly List<long> _warming = [];
    private double _warmsUntil, _roomAt = double.NegativeInfinity, _last = double.NaN, _step = 1 / 60.0;
    private bool _hushes;
    /// <summary>What an admin wants to hear, and with which layers.</summary>
    private (TunePiece Piece, int Layers)? _wish;

    /// <summary>The piece that is heard now, and seconds since its first beat.</summary>
    internal (string Name, double In)? Now => _now is { Over: false } it ? (it.Piece.Name, _last - it.From) : null;
    /// <summary>There is something to do.</summary>
    internal bool Any => _now is not null || _next is not null || _wish is not null || _old.Count + _warming.Count > 0 || _word.Stage != TuneStage.None;

    internal void Hear(TuneWord word, double now, double roundTrip = 0)
    {
        if (!word.Sound || _sent > 0 && word.Sent <= _sent) return;
        _sent = word.Sent;
        (_word, _heard) = (word, _sent == 0 ? now : now - _clock.Age(_sent, now, roundTrip));
    }

    /// <summary>An admin wants to hear this piece, whatever else there is; empty: no more of it. The one that plays already goes on where it is, and only its layers change.</summary>
    /// <returns>False: there is no such piece.</returns>
    internal bool Tries(string name, int layers)
    {
        var piece = score.Find(name);
        if (piece is null && name.Length > 0) return false;
        _wish = piece is null ? null : (piece, layers);
        if (_now is { Over: true }) _now = null;
        return true;
    }

    /// <param name="on">False: this player wants no music.</param>
    internal void Step(double now, bool on)
    {
        var before = _last + _step / 2;
        if (double.IsFinite(_last)) _step += (Math.Clamp(now - _last, 0, 0.1) - _step) * 0.1;
        // The game stood still, and in one's own world the server with it: that is no silence of the server's.
        if (now - _last > StoodStill && _heard <= _last) _heard = Math.Min(_heard + (now - _last), now);
        // What begins now is heard with the next picture, so it is asked for half a step sooner.
        var soon = now + _step / 2;
        _last = now;
        if (now - _heard > score.Silence) _word = default;
        Tidies(now);
        if (!on) Ends(now);
        else
        {
            var (wants, cuts) = Wants(now, soon);
            if (_next is { } next && next.Piece != wants) _next = null;
            if (_next is { } waits)
            {
                // What was begun unheard makes room for the same files, heard.
                if (now >= waits.Until - MakesRoom) Cools();
                if (now >= waits.Until) Begins(waits.Piece, waits.From, waits.Out, now);
            }
            else if (wants is null)
            {
                Finishes(now);
                // What comes next comes on the beat, even if nothing is heard until then.
                if (_now is null && score.Of(_word.Stage).Before is { } later) Warm(Files(later).Select(later.Cue), now);
            }
            else if (_now is null || _now.Over && _now.Piece != wants || _now.Over && wants.Loops && now > _now.From + TriesAgain)
            {
                // Nothing plays: its files come first, so that all of its layers begin together.
                var files = Files(wants);
                if (!HasRoom(files.Count, now)) _next = null;
                else if (Warm(files.Select(wants.Cue), now)) _next = new(wants, _warmsUntil, score.Cuts, _warmsUntil);
                else Begins(wants, now, score.Cuts, now);
            }
            else if (_now.Piece != wants)
            {
                // The last bar line up to now: was it crossed with this step?
                var line = _now.From + _now.Piece.Bar * Math.Floor((soon - _now.From) / _now.Piece.Bar);
                if (cuts) Begins(wants, now, score.Goes(_now.Piece, wants, cuts), now);
                else if (line > before) Begins(wants, line, score.Goes(_now.Piece, wants, cuts), now);
            }
            else if (wants.Loops && !_now.Over && soon >= _now.From + wants.Length) Begins(wants, _now.From + wants.Length, null, now);
            Mixes();
            Warms(now);
        }
        Hushes(_now is { Over: false } || _old.Count > 0);
    }

    /// <summary>The piece for now, and whether it is cut in.</summary>
    private (TunePiece? Piece, bool Cuts) Wants(double now, double soon)
    {
        if (_wish is { } wish)
        {
            // What doesn't loop is heard once.
            if (_now is not { Over: true } || _now.Piece != wish.Piece || wish.Piece.Loops) return (wish.Piece, true);
            _wish = null;
        }
        var cue = score.Of(_word.Stage);
        if (cue.Plays is not { } piece) return (null, false);
        var plays = _now?.Piece;
        // She is dead of the great blow in the one that plays.
        if (cue.After is { Hit: { } hit } first && plays == first && now - _now!.From >= hit - 0.5) return (first, false);
        if (cue.Before is { } dive && _word.Blow >= 0)
        {
            var blow = _heard + _word.Blow;
            if (plays == dive || soon >= blow - dive.Length && blow - now >= score.DiveLeast) return (dive, true);
        }
        // Whoever comes when it is long over hears nothing of it.
        if (!piece.Loops && plays != piece && _next?.Piece != piece && _word.In + (now - _heard) > score.Late) return (null, false);
        return (piece, cue.Cuts);
    }

    /// <summary>What a piece is played from: its layers, or the one file that has all of it. Empty: the mod has neither.</summary>
    private IReadOnlyList<TuneLayer> Files(TunePiece piece) => piece.Layers.All(l => player.Has(piece.Cue(l))) ? piece.Layers : player.Has(piece.Cue(TuneLayer.Full)) ? [TuneLayer.Full] : [];

    /// <summary>There is room for so many voices more. If not, what goes out is cut off, and there is a moment later. One file that is begun unheard is let be: the game has a place for that one.</summary>
    private bool HasRoom(int voices, double now)
    {
        if (_old.Count + (_now?.Voices.Count ?? 0) + (_warming.Count > 1 ? _warming.Count : 0) + voices <= Voices) return now >= _roomAt;
        foreach (var (sound, _) in _old) player.Stops(sound, Off);
        _old.Clear();
        Cools();
        _roomAt = now + MakesRoom;
        return false;
    }

    private void Begins(TunePiece piece, double from, double? goesOut, double now)
    {
        var files = Files(piece);
        if (!HasRoom(files.Count, now))
        {
            _next = new(piece, from, goesOut, _roomAt);
            return;
        }
        // Whatever is begun unheard gives its place up.
        Cools();
        _next = null;
        if (now - from > Slack) from = now;
        List<Voice> voices = [];
        foreach (var layer in files)
        {
            var (loud, _) = Loud(piece, layer);
            var cue = piece.Cue(layer);
            _warm[cue] = now;
            if (player.Starts(cue, loud) is var sound and not 0) voices.Add(new(layer, sound, loud));
        }
        GoesOut(goesOut, now);
        _now = new(piece, from, voices);
    }

    /// <summary>Victory and defeat can ring out. The pieces leading up to a blow end with the fight.</summary>
    private void Finishes(double now)
    {
        if (_now is not { } it) return;
        var course = score.Of(TuneStage.Rage);
        var beforeBlow = it.Piece == course.Plays || it.Piece == course.Before;
        if (!it.Over && !it.Piece.Loops && !beforeBlow) return;
        GoesOut(beforeBlow ? score.Stops : score.Ends, now);
        _now = null;
    }

    /// <param name="seconds">Null: it ends by itself.</param>
    private void GoesOut(double? seconds, double now)
    {
        if (_now is not { } it) return;
        foreach (var voice in it.Voices)
        {
            if (seconds is { } fade) player.Turns(voice.Sound, 0, fade);
            _old.Add((voice.Sound, now + (seconds ?? score.Seam + Slack)));
        }
        it.Voices.Clear();
    }

    private void Tidies(double now)
    {
        _old.RemoveAll(old =>
        {
            if (now < old.Until && player.Plays(old.Sound)) return false;
            player.Stops(old.Sound, Off);
            return true;
        });
        if (_now is not { Over: false } it) return;
        // A voice that the game refused, or that has ended: the others go on without it.
        it.Voices.RemoveAll(v => !player.Plays(v.Sound));
        if (!it.Piece.Loops && now > it.From + it.Piece.Length + score.RingsOut) GoesOut(score.Crosses, now);
    }

    private (double Loud, double Fade) Loud(TunePiece piece, TuneLayer layer)
    {
        if (_wish is not { } wish || wish.Piece != piece) return score.Mix(piece, layer, _word.Mood);
        return (layer == TuneLayer.Full || wish.Layers == 0 || (wish.Layers & 1 << (int)layer) != 0 ? piece.Gain : score.Unheard, score.Crosses);
    }

    /// <summary>Each layer as loud as it has to be now.</summary>
    private void Mixes()
    {
        // While nothing is said any more it plays on as it was.
        if (_now is not { } it || _wish is null && _word.Stage == TuneStage.None) return;
        foreach (var voice in it.Voices)
        {
            var (loud, fade) = Loud(it.Piece, voice.Layer);
            if (loud == voice.Loud) continue;
            voice.Loud = loud;
            player.Turns(voice.Sound, loud, fade);
        }
    }

    // ------------------------------------------------------------------------------------------------- the files are in memory before their first beat is due

    /// <summary>These are begun unheard now, if they haven't been begun lately.</summary>
    /// <returns>Whether one of them was.</returns>
    private bool Warm(IEnumerable<string> cues, double now)
    {
        var any = false;
        foreach (var cue in cues)
        {
            if (_warm.TryGetValue(cue, out var at) && now - at < score.WarmsAgain) continue;
            _warm[cue] = now;
            if (player.Starts(cue, score.Unheard) is not (var sound and not 0)) continue;
            _warming.Add(sound);
            _warmsUntil = now + score.Warms;
            any = true;
        }
        return any;
    }

    private void Cools()
    {
        foreach (var sound in _warming) player.Stops(sound, Off);
        _warming.Clear();
    }

    /// <summary>All that may come, one after the other, while something plays and nothing else begins or goes out.</summary>
    private void Warms(double now)
    {
        if (_warming.Count > 0)
        {
            if (now >= _warmsUntil && _next is null) Cools();
            return;
        }
        if (_now is not { Over: false } it || _old.Count > 0 || _next is not null || it.Piece.Loops && it.From + it.Piece.Length - now < score.Warms + score.Seam) return;
        foreach (var piece in score.Pieces)
        {
            if (piece.With != it.Piece.With) continue;
            foreach (var layer in Files(piece))
                if (Warm([piece.Cue(layer)], now)) return;
        }
    }

    // ------------------------------------------------------------------------------------------------- the end

    private void Hushes(bool game)
    {
        if (_hushes != game) player.Hushes(_hushes = game);
    }

    /// <summary>All of it goes out by the game's own fade: no step has to come after this.</summary>
    private void Ends(double now)
    {
        Cools();
        foreach (var (sound, _) in _old) player.Stops(sound, Off);
        _old.Clear();
        foreach (var voice in _now?.Voices ?? []) player.Stops(voice.Sound, score.Stops);
        (_now, _next, _wish) = (null, null, null);
    }

    /// <summary>The world is left, or the mod goes.</summary>
    internal void Leaves(double now)
    {
        Ends(now);
        _clock.Reset();
        (_word, _heard, _last, _sent) = (default, double.NegativeInfinity, double.NaN, 0);
        Hushes(false);
    }
}
