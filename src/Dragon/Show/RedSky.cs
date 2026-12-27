// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the red sky is told in every picture (shaders/finale.hlsl, number0 to number5).</summary>
/// <param name="Red">How much of it has grown, 0 to 1 and evenly in time: first a dull red, then veils of cloud that thicken where they are, last their burning edges and the hole overhead.</param>
/// <param name="Seconds">Since it began. While they stand still nobody holds it any more, and it goes.</param>
/// <param name="Back">On the map, one metre long: from there the meteors come.</param>
/// <param name="Flashes">How much of its flashing one sees, 0 to 1.</param>
/// <param name="Day">How light it is outside, 0 at night to 1 at noon.</param>
internal readonly record struct SkyTold(float Red, float Seconds, Vector2 Back, float Flashes, float Day)
{
    /// <summary>How much lighter the clouds are straight above, 0 to 1: as she falls out of there everybody looks up, and she has to be seen before something.</summary>
    internal float Above { get; init; }
}

/// <summary>What <see cref="RedSky"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface ISkyScreen
{
    /// <summary>Where the picture is taken from, and which way it looks. Null: there is none.</summary>
    (WorldPosition At, Vector3 Ahead)? Eye();
    /// <summary>Where this screen draws her; null if it doesn't.</summary>
    WorldPosition? Body(EntityId body);
    /// <summary>How light it is outside by this game's own clock, 0 at night to 1 at noon.</summary>
    float Daylight();
    /// <summary>Bright flashes are all right for them.</summary>
    bool Flashes { get; }

    /// <summary>One that is held until <see cref="End(VfxHandle)"/>.</summary>
    /// <param name="bright">Of a light: so many times as bright as it is made.</param>
    /// <param name="count">So much of its pieces.</param>
    VfxHandle Hangs(string look, WorldPosition at, in SkyTold told, float bright, float count);
    void Tell(VfxHandle look, WorldPosition at, in SkyTold told, float bright);
    /// <summary>At once.</summary>
    void End(VfxHandle look);
    /// <summary>A meteor that is only there to be seen.</summary>
    VfxHandle Throws(string look, WorldPosition from, in RockFlight flight, double lasts);
    /// <summary>It doesn't strike any more: what burns on it goes out.</summary>
    void CallsOff(VfxHandle look, in RockFlight flight);
    void Once(string look, WorldPosition at);

    /// <summary>What lies over the whole picture, at that strength.</summary>
    ScreenHandle Dims(ScreenEffect look);
    void Dims(ScreenHandle look, float strength);
    void Clears(ScreenHandle look, bool atOnce);

    /// <param name="at">Null: in the player's ears.</param>
    SoundHandle Sounds(DragonCue cue, WorldPosition? at, float loud);
    void Sounds(SoundHandle sound, WorldPosition? at, float loud);
    void Silences(SoundHandle sound, double fades);
}

/// <summary>
/// The last act of her fight on one player's screen (out/dragon/fight2/FINALE.md): the sky turns red, the land lies in its light, and meteors come down. The server says that it is red, every second, and of each meteor
/// that strikes near them when and where; how it looks, and all that falls far off and hurts nobody, each game makes up for itself. Nothing of the server's is touched, neither its weather nor its clock, and whatever ends
/// it, a word, silence or an error, takes all of it away. The meteors' looks themselves are in <see cref="DragonFeel"/>'s table like every blow of hers; here is what one hears of them.
/// </summary>
internal sealed class RedSky(ISkyScreen screen, Random by)
{
    /// <summary>From so much of its reach on it gets less, and at the end of it nothing is left.</summary>
    internal const double FadesFrom = 0.7;
    /// <summary>Seconds in which it comes for somebody who gets there in the middle of it, and goes when no word of it comes any more.</summary>
    internal const double ForLate = 4, Forgotten = 4;
    /// <summary>Seconds without a step after which it is begun anew: the game stood still, and what it held may be gone.</summary>
    internal const double StoodStill = 0.8;
    /// <summary>With the roar that begins her last charge the clouds break open: from and to so many seconds after it has begun, and so much of it. The rest comes evenly, and what it does to the land takes all of its time.</summary>
    internal const double OpensAt = 0.55, OpenAt = 1.9, OpensBy = 0.78;
    /// <summary>Never more of it than that in a second, whatever is said.</summary>
    internal const double OpensMost = 1;
    /// <summary>The game ends what lies over the picture after so many seconds, whatever happens to us; as long as it is wanted it is begun again before that.</summary>
    internal const double DimsFor = 3, DimsAgain = 2;
    /// <summary>Seconds until something is tried again that the game had no room for: it writes a line in its log each time.</summary>
    internal const double TriesAgain = 0.5;
    /// <summary>It is made anew when the light outside has changed by so much.</summary>
    private const float DayMoves = 0.05f;
    /// <summary>Metres a second.</summary>
    internal const double Sound = 340;

    /// <summary>The far ones: seconds between two, how far from the player and at least from the fight, how long and how far they fall, and how far under the fight's own ground they strike: the hills hide the end of most of them.</summary>
    internal static readonly (double From, double To) FarEvery = (0.7, 1.6), FarOff = (130, 230), FarFalls = (2.2, 2.8), FarSteep = (38, 56);
    internal const float FarFromFight = 75, FarWay = 150, FarAside = 30, FarUnder = 6;
    /// <summary>Seconds the game keeps one after it struck.</summary>
    internal const double FarLasts = 3;

    /// <summary>A meteor on its way to somewhere near, as one hears it.</summary>
    private readonly record struct Falling(WorldPosition From, RockFlight Flight, double Began, SoundHandle Roars);

    private readonly ConcurrentQueue<DragonFeltWord> _heard = new();
    private readonly Dictionary<(int, int), Falling> _falling = [];
    /// <summary>When one hears it, from where, and when that happens which makes it.</summary>
    private readonly List<(double At, WorldPosition From, float Loud, double Of)> _thunder = [];
    /// <summary>Those far off, since when.</summary>
    private readonly List<(VfxHandle Look, WorldPosition From, RockFlight Flight, double Began)> _far = [];
    /// <summary>The last word about it.</summary>
    private DragonFeltWord? _word;
    private double _heardAt, _stepped = double.NegativeInfinity;
    private float _red, _goal;
    /// <summary>So much of the sky itself is open (<see cref="Opens"/>).</summary>
    private float _open;
    /// <summary>They have been there from its beginning: it breaks open with her roar.</summary>
    private bool _breaks;
    /// <summary>She has struck: they fall.</summary>
    private bool _struck;
    /// <summary>So much more of it each second.</summary>
    private double _rises;
    /// <summary>When she strikes, as the words of her last charge say it.</summary>
    private double _blow = double.NaN;
    private EntityId _charging;

    // What is held as long as one sees anything of it.
    private bool _held;
    private double _began, _dimmed, _farAt;
    /// <summary>How red it was in the last picture, and in the one before this one began; and since when anything of it is seen.</summary>
    private float _shown, _from;
    private double _since;
    /// <summary>The game had no room for something of it, and when that is tried again.</summary>
    private bool _refused;
    private double _triesAt = double.NegativeInfinity;
    private VfxHandle _sky, _air, _front, _back, _edge;
    private ScreenHandle _dims;
    private float _dimsBy;
    private SoundHandle _hum;

    /// <summary>How red it is where the fight is, 0 to 1.</summary>
    internal float Red => _red;
    internal bool Any => !_heard.IsEmpty || _word is not null || _held || !_hum.IsNone || _falling.Count > 0 || _thunder.Count > 0;

    /// <summary>Any thread.</summary>
    internal void Hear(DragonFeltWord word)
    {
        if (word.What is DragonDoes.RedSky or DragonDoes.Meteor or DragonDoes.Charges && word.Sound) _heard.Enqueue(word);
    }

    /// <summary>The game's main thread, at every step of the world on this screen.</summary>
    internal void Step(double now)
    {
        var passed = now - _stepped;
        _stepped = now;
        // Nobody has looked after it for as long as it takes to be forgotten and to go: this is another world, or might be.
        if (passed > HuntFinale.SkyForgets + Forgotten && _word is not null) End();
        if (passed > StoodStill)
        {
            // After a hitch it is as red as before it; only after a longer time it comes up again.
            Drop(passed <= ForLate);
            for (var i = _thunder.Count - 1; i >= 0; i--)
                if (_thunder[i].At < now - StoodStill) _thunder.RemoveAt(i);
            passed = 0;
        }
        var eye = screen.Eye();
        while (_heard.TryDequeue(out var word))
            if (word.What == DragonDoes.Charges)
            {
                if (_word is { } skyHere && _goal > 0 && skyHere.Body != word.Body) continue;
                var blow = now + word.Seconds;
                if (word.Phase == DragonPhase.Over) _blow = double.NaN;
                else if (_charging != word.Body || double.IsNaN(_blow) || _blow < now || blow < _blow) _blow = blow;
                _charging = word.Body;
            }
            else if (word.What == DragonDoes.Meteor) Falls(word, now);
            else Turns(word, now, eye?.At);
        Roar(now);
        if (_word is null)
        {
            Drop();
            return;
        }
        if (now - _heardAt > HuntFinale.SkyForgets && _goal > 0) (_goal, _rises, _breaks) = (0, _red / Forgotten, false);
        var step = (float)(_rises * passed);
        var was = _red;
        _red = _red < _goal ? Math.Min(_red + step, _goal) : Math.Max(_red - step, _goal);
        // It closes as the red goes from the land; and what is open doesn't close while it is still getting more.
        if (_goal <= 0) _open = was > 0 ? _open * _red / was : 0;
        else _open = Math.Max(_open, Math.Min(_breaks ? Opens(_red) : _red, _open + (float)(OpensMost * passed)));
        if (_red <= 0 && _goal <= 0) _word = null;
        // Nowhere to look from: a game that is still loading, or none at all.
        var seen = eye is { } from && _word is { } of ? _red * Near(from.At, of) : 0;
        if (seen <= 0.002f || _word is not { } sky || eye is not { } at) Drop();
        else Shows(sky, seen, at.At, at.Ahead, now);
    }

    /// <summary>How far the sky is open when so much of the red is there.</summary>
    internal static float Opens(float red)
    {
        var since = red * HuntFinale.SkyIn;
        return (float)(OpensBy * AirBurst.Smooth(since, OpensAt, OpenAt) + (1 - OpensBy) * Math.Clamp((since - OpenAt) / (HuntFinale.SkyIn - OpenAt), 0, 1));
    }

    /// <summary>How much lighter it is straight above, so many seconds before she strikes: from when they have their own view back until she is down.</summary>
    internal static float Above(double left) => double.IsNaN(left) ? 0 : (float)((1 - AirBurst.Smooth(left, RageCourse.Back + 0.1, RageCourse.Top)) * AirBurst.Smooth(left, -1.5, -0.2));

    /// <summary>How far the light before her has gone out of the way of her wings, 0 to 1: from her second pull on they stand straight up, and it would shine on nothing else.</summary>
    internal static float Aloft(double left) => double.IsNaN(left) ? 0 : (float)((1 - AirBurst.Smooth(left, 14.4, 15.6)) * AirBurst.Smooth(left, 10.6, 11.4));

    /// <summary>How much of the sky's hum there is: none in the moment of silence before she springs.</summary>
    internal static float Hums(double left) => double.IsNaN(left) ? 1 : (float)(AirBurst.Smooth(left, ChargeSeen.Hush, ChargeSeen.Hush + 0.3) + 1 - AirBurst.Smooth(left, RageCourse.Springs - 0.1, RageCourse.Springs));

    private static float Near(WorldPosition from, DragonFeltWord word)
    {
        var (x, z) = (from.X - word.At.X, from.Z - word.At.Z);
        return (float)(1 - AirBurst.Smooth(Math.Sqrt(x * x + z * z), FadesFrom * word.Reach, word.Reach));
    }

    private void Turns(DragonFeltWord word, double now, WorldPosition? here)
    {
        // Two fights at once: the nearer one's.
        if (_word is { } old && old.Body != word.Body && (word.Phase == DragonPhase.Over || _goal > 0 && (here is not { } eye || eye.DistanceTo(old.At) <= eye.DistanceTo(word.At)))) return;
        if (word.Phase == DragonPhase.Over)
        {
            if (_word is null) return;
            (_heardAt, _goal, _rises, _breaks) = (now, 0, _red / Math.Max(word.Seconds, 0.5), false);
            Quiet(now);
            return;
        }
        var first = _word is null;
        if (_charging != word.Body) _blow = double.NaN;
        (_word, _heardAt, _struck) = (word, now, word.Hard >= 1);
        // It is said again and again, and once it grows it goes on as it began. Only when she is down before it is whole, because somebody shot her out of the sky, the rest comes as fast as for somebody who is late:
        // the first of them falls soon.
        if (_struck && _goal >= 1) _rises = Math.Max(_rises, 1 / ForLate);
        if (_goal >= 1) return;
        (_goal, _rises) = (1, 1 / Math.Max(word.Seconds, ForLate));
        if (!first || word.Seconds <= 0) return;
        _breaks = true;
        // Nobody shall be able to say when it began: the first thunder comes with the clouds.
        var (one, other) = (now + 0.4 * word.Seconds, now + 0.75 * word.Seconds);
        _thunder.Add((one, new(word.At.X - word.Way.X * 90, word.At.Y + 60, word.At.Z - word.Way.Z * 90), 0.6f, one));
        _thunder.Add((other, word.At with { Y = word.At.Y + 120 }, 0.9f, other));
    }

    /// <summary>She is beaten or gone, and from that moment on nothing falls any more: what is still up there far off bursts as those near do, and nobody hears what didn't happen.</summary>
    private void Quiet(double now)
    {
        foreach (var (look, from, flight, began) in _far)
        {
            if (now - began >= flight.Seconds) continue;
            screen.CallsOff(look, flight);
            screen.Once(DragonKinds.MeteorOut, Off(from, flight.At((float)(now - began))));
        }
        _far.Clear();
        _thunder.RemoveAll(t => t.Of > now);
    }

    /// <summary>How light it is outside at that hour, 0 at night to 1 at noon: when the day ends there is still a little.</summary>
    internal static float Daylight(double hours, double dayStart, double nightStart)
    {
        var day = nightStart - dayStart;
        if (!(day > 0 && day < 24)) return 0.5f;
        var since = ((hours - dayStart) % 24 + 24) % 24;
        var up = since < day ? Math.Sin(Math.PI * since / day) : -Math.Sin(Math.PI * (since - day) / (24 - day));
        return (float)AirBurst.Smooth(up, -0.25, 0.75);
    }

    // ------------------------------------------------------------------------------------------------------------- what one sees

    private void Shows(DragonFeltWord sky, float red, WorldPosition eye, Vector3 ahead, double now)
    {
        var day = Math.Clamp(screen.Daylight(), 0, 1);
        if (!_held)
        {
            if (_shown <= 0) _since = now;
            (_held, _began, _from, _farAt) = (true, now, _shown, now + 0.5);
        }
        // Whoever comes by sees it come up and not all at once.
        _shown = red = Math.Min(red, _from + (float)((now - _began) / ForLate));
        SkyTold told = new(red, (float)(now - _since) + 1, new(-sky.Way.X, -sky.Way.Z), screen.Flashes ? 1 : 0, day) { Above = Above(_blow - now) };
        // It grows evenly; what it does to the land begins and ends gently, and the lights, which one sees at once, last.
        var lit = (float)AirBurst.Smooth(red, 0, 1);
        Holds(ref _sky, DragonKinds.RedSky, eye, told with { Red = _open * Math.Min(red / _red, 1) }, 1, 1);
        Holds(ref _air, DragonKinds.RedAir, eye, told, 1, sky.Less ? 0.4f : 1);
        Lights(sky, eye, ahead, told, MathF.Pow(lit, LightsLater) * Bright(day), Aloft(_blow - now));
        Dims(lit, day, now);
        var hums = lit * Hums(_blow - now);
        if (!_hum.IsNone) screen.Sounds(_hum, null, hums);
        else if (now >= _triesAt)
        {
            _hum = screen.Sounds(DragonKinds.SkyHums, null, hums);
            _refused |= _hum.IsNone && hums > 0;
        }
        if (_refused) (_refused, _triesAt) = (false, now + TriesAgain);
        if (_struck && _goal > 0 && red > 0.8f && now >= _farAt) Far(sky, eye, ahead, now);
    }

    private const float LightsLater = 1.7f;

    private void Holds(ref VfxHandle look, string name, WorldPosition at, in SkyTold told, float bright, float count)
    {
        if (!look.IsNone) screen.Tell(look, at, told, bright);
        else if (_stepped >= _triesAt)
        {
            look = screen.Hangs(name, at, told, bright, count);
            _refused |= look.IsNone;
        }
    }

    /// <summary>
    /// Three lights in the colour of the sky, moved in every picture: one before her, so that she is no black shape against it, one behind the camera, which shines on the players, and one behind her, which gives her wings
    /// an edge. Out of sight of her there is only the one behind the camera.
    /// </summary>
    private void Lights(DragonFeltWord sky, WorldPosition eye, Vector3 ahead, in SkyTold told, float bright, float aloft)
    {
        var fore = Level(ahead, -sky.Way);
        var away = double.PositiveInfinity;
        if (screen.Body(sky.Body) is { } her && (away = eye.DistanceTo(her)) < SeesHer)
        {
            var from = Level(new((float)(eye.X - her.X), 0, (float)(eye.Z - her.Z)), fore);
            var (near, aside) = ((float)Math.Min(10, away / 2), new Vector3(-from.Z, 0, from.X));
            Holds(ref _front, DragonKinds.RedLight, Off(her, from * (near + 5 * aloft) + aside * 6 + Vector3.UnitY * (11 + 8 * aloft)), told, bright, 1);
            Holds(ref _edge, DragonKinds.RedEdge, Off(her, from * -9 + Vector3.UnitY * 15), told, bright, 1);
        }
        else
        {
            End(ref _front);
            End(ref _edge);
        }
        // Where she is near both shine on the same grass.
        var share = 1.6f * (float)double.Lerp(0.55, 1, AirBurst.Smooth(away, 15, 40));
        Holds(ref _back, DragonKinds.RedLight, Off(eye, fore * -9 + Vector3.UnitY * 6), told, bright * share, 1);
    }

    /// <summary>Farther away than that a light on her does nothing for the picture.</summary>
    internal const double SeesHer = 160;

    private static Vector3 Level(Vector3 way, Vector3 otherwise)
    {
        way.Y = 0;
        return way.LengthSquared() > 1e-4f ? Vector3.Normalize(way) : otherwise with { Y = 0 } is var other && other.LengthSquared() > 1e-4f ? Vector3.Normalize(other) : Vector3.UnitZ;
    }

    private static WorldPosition Off(WorldPosition at, Vector3 off) => new(at.X + off.X, at.Y + off.Y, at.Z + off.Z);

    /// <summary>The red lights stand against the day's own, and they never get weaker than at night: what stands near is red from them.</summary>
    internal static float Bright(float day) => 1.2f + 0.9f * day;

    private void Dims(float lit, float day, double now)
    {
        if (!_dims.IsNone) screen.Dims(_dims, lit);
        if (now < _triesAt || !_dims.IsNone && now - _dimmed < DimsAgain && Math.Abs(day - _dimsBy) < DayMoves) return;
        var anew = screen.Dims(Dusk(day) with { Strength = lit });
        if (anew.IsNone)
        {
            _refused = true;
            return;
        }
        // The new one is there in the same picture in which the old one goes: nothing is seen of the change.
        if (!_dims.IsNone) screen.Clears(_dims, true);
        (_dims, _dimmed, _dimsBy) = (anew, now, day);
    }

    /// <summary>
    /// What the red sky does to the whole picture, by how light it is outside: a red dusk in which one always sees the ground, oneself and her. It is measured on a fight in the game at 7 PM (12-25), where the old colours
    /// had left 3 to 7 of 255 of the ground's 52 to 65: now about 30, and at night it is as light as any night. The cold balance under the red takes from the sky, which is nothing but red, more than from the ground, so that
    /// its dark clouds stay dark; what that and the fog lift all the same, its pictures make up for (shaders/finale.hlsl, painted()). Whoever changes one has to change the other: out/dragon/red2/dark/rule.py.
    /// </summary>
    internal static ScreenEffect Dusk(float day)
    {
        var (dusk, noon) = ((float)AirBurst.Smooth(day, 0, 0.45), (float)AirBurst.Smooth(day, 0.65, 1));
        float Mix(float night, float later) => night + (later - night) * dusk;
        return new()
        {
            Exposure = Mix(0.44f, 1.30f) - 0.66f * noon, Gamma = Mix(1, 0.72f), Saturation = Mix(1, 0.92f), Temperature = Mix(0.10f, -0.80f) + 0.50f * noon,
            Tint = new(Hex(1, 0.40f, 0.18f), Mix(0.42f, 0.82f) + 0.08f * noon),
            Vignette = new() { Amount = 0.30f + 0.08f * day, Color = Hex(0.10f, 0.008f, 0.006f), Radius = 0.55f, Softness = 0.6f },
            FadeIn = 0, Seconds = (float)DimsFor, FadeOut = 0.6f,
        };
    }

    private static string Hex(float r, float g, float b) => $"#{Byte(r):x2}{Byte(g):x2}{Byte(b):x2}";
    private static int Byte(float x) => (int)MathF.Round(255 * Math.Clamp(x, 0, 1));

    /// <summary>One that comes down along the horizon. Two of three where the player looks.</summary>
    private void Far(DragonFeltWord sky, WorldPosition eye, Vector3 ahead, double now)
    {
        double Between((double From, double To) of) => of.From + (of.To - of.From) * by.NextDouble();
        _farAt = now + Between(FarEvery) * (sky.Less ? 2 : 1);
        var looks = Level(ahead, -sky.Way);
        for (var tries = 0; tries < 4; tries++)
        {
            var wide = by.Next(3) > 0 ? 50 : 180;
            var (at, off) = (MathF.Atan2(looks.X, looks.Z) + (2 * by.NextSingle() - 1) * wide * MathF.PI / 180, Between(FarOff));
            WorldPosition to = new(eye.X + Math.Sin(at) * off, sky.At.Y - FarUnder, eye.Z + Math.Cos(at) * off);
            // Not where one would take it for one of those that hurt.
            if (Flat(to, sky.At) < FarFromFight) continue;
            var (steep, aside, seconds) = ((float)Between(FarSteep) * MathF.PI / 180, (2 * by.NextSingle() - 1) * FarAside * MathF.PI / 180, (float)Between(FarFalls));
            var goes = Vector3.Transform(Level(sky.Way, looks), Quaternion.CreateFromAxisAngle(Vector3.UnitY, aside)) * MathF.Cos(steep) - Vector3.UnitY * MathF.Sin(steep);
            var (from, flight) = (Off(to, goes * -FarWay), RockFlight.Straight(goes * FarWay, seconds));
            _far.RemoveAll(f => now - f.Began >= f.Flight.Seconds);
            _far.Add((screen.Throws(DragonKinds.MeteorFar, from, flight, seconds + FarLasts), from, flight, now));
            _thunder.Add((now + seconds + off / Sound, to, (float)double.Lerp(1, 0.6, (off - FarOff.From) / (FarOff.To - FarOff.From)), now + seconds));
            return;
        }
    }

    private static double Flat(WorldPosition a, WorldPosition b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    // ------------------------------------------------------------------------------------------------------------- what one hears

    private static (int, int) Which(DragonFeltWord word) => ((int)Math.Round(word.At.X * 4), (int)Math.Round(word.At.Z * 4));

    /// <summary>One comes down near them: it roars louder and louder from its beginning to where it strikes.</summary>
    private void Falls(DragonFeltWord word, double now)
    {
        var key = Which(word);
        if (_falling.Remove(key, out var old)) screen.Silences(old.Roars, 0.12);
        switch (word.Phase)
        {
            case DragonPhase.Sign when word.Far > 0 && word.Seconds > 0:
                var from = Off(word.At, word.Way * -word.Far);
                _falling[key] = new(from, RockFlight.Straight(word.Way * word.Far, word.Seconds), now, screen.Sounds(DragonKinds.MeteorRoars, from, Loud(0)));
                break;
            case DragonPhase.Now:
                screen.Sounds(DragonKinds.MeteorBlow, word.At, 1);
                screen.Sounds(DragonKinds.MeteorStones, word.At, 1);
                break;
            // She is beaten while it is still up there: it bursts in the air, and embers are all that comes down.
            case DragonPhase.Over when old.Flight.Seconds > 0 && now - old.Began < old.Flight.Seconds:
                var at = Off(old.From, old.Flight.At((float)(now - old.Began)));
                screen.Once(DragonKinds.MeteorOut, at);
                screen.Sounds(DragonKinds.MeteorBlow, at, 0.6f);
                break;
        }
    }

    /// <summary>It begins far off and quietly, by how much of its way it has come.</summary>
    private static float Loud(double done) => (float)(0.25 + 0.75 * done * done);

    private void Roar(double now)
    {
        foreach (var (key, one) in _falling)
        {
            var done = (now - one.Began) / one.Flight.Seconds;
            // No word that it struck, or that it didn't: it is over all the same.
            if (done > 1.3)
            {
                screen.Silences(one.Roars, 0.12);
                _falling.Remove(key);
            }
            else if (done <= 1) screen.Sounds(one.Roars, Off(one.From, one.Flight.At((float)(now - one.Began))), Loud(done));
        }
        for (var i = _thunder.Count - 1; i >= 0; i--)
        {
            if (_thunder[i].At > now) continue;
            screen.Sounds(DragonKinds.Thunder, _thunder[i].From, _thunder[i].Loud);
            _thunder.RemoveAt(i);
        }
    }

    // ------------------------------------------------------------------------------------------------------------- its end

    private void End(ref VfxHandle look)
    {
        if (!look.IsNone) screen.End(look);
        look = VfxHandle.None;
    }

    /// <summary>All that is held for this screen goes, at once.</summary>
    /// <param name="goesOn">It is begun anew in the same picture, as red as it is.</param>
    private void Drop(bool goesOn = false)
    {
        _held = false;
        End(ref _sky);
        End(ref _air);
        if (!_dims.IsNone) screen.Clears(_dims, goesOn);
        _dims = ScreenHandle.None;
        // Its lights and its hum know nothing of a hitch; and a light that begins takes four seconds to come up.
        if (goesOn) return;
        _shown = 0;
        End(ref _front);
        End(ref _back);
        End(ref _edge);
        if (!_hum.IsNone) screen.Silences(_hum, 0.6);
        _hum = SoundHandle.None;
    }

    /// <summary>Any thread. Only messages received after this belong to the next world.</summary>
    internal void Leaves() => _heard.Clear();

    /// <summary>The mod or the world goes, or something went wrong. The game's main thread.</summary>
    internal void End(bool keepWords = false)
    {
        if (!keepWords) Leaves();
        Drop();
        foreach (var (look, _, flight, _) in _far) screen.CallsOff(look, flight);
        _far.Clear();
        foreach (var one in _falling.Values) screen.Silences(one.Roars, 0.1);
        _falling.Clear();
        _thunder.Clear();
        (_word, _red, _goal, _open, _breaks, _struck, _blow) = (null, 0, 0, 0, false, false, double.NaN);
        (_charging, _triesAt, _refused) = (EntityId.None, double.NegativeInfinity, false);
    }
}
