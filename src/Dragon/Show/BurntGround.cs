// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One burnt mark on the ground, as every player's game draws it.</summary>
/// <param name="At">Its middle, on the ground.</param>
/// <param name="Yaw">The way it is long, radians: 0 along Z.</param>
/// <param name="Long">Metres from its middle to where it ends along that way, and to its sides: as far as the ground is black. Its rays go farther.</param>
/// <param name="Black">Burnt earth. Not so: only cracks that glow, a sign of what is to come.</param>
/// <param name="Glows">Seconds that cracks glow in it from now on; none: 0; until something else is said: negative.</param>
/// <param name="Star">One large star whose rays are meant to be seen: her blow out of the sky. Else its end is singed grass.</param>
/// <param name="Lies">How the ground lies there. Not known yet as long as it grows.</param>
/// <param name="Line">A piece of one of her lines of fire in a hunt: a trench runs along it, and that is to be black from rim to rim.</param>
internal readonly record struct BurntMark(int Number, WorldPosition At, float Yaw, float Long, float Wide, bool Black = true, float Glows = 0, bool Star = false, BurntLies Lies = default, bool Line = false)
{
    internal bool Sound => double.IsFinite(At.X) && double.IsFinite(At.Y) && double.IsFinite(At.Z) && float.IsFinite(Yaw) && Long is >= 0.2f and <= 60 && Wide is >= 0.2f and <= 60 && float.IsFinite(Glows);
}

/// <summary>
/// How the ground lies in a mark: at its middle, and at seven spots on each of three rings round it, how much higher than its place that is. A byte each, in steps of a sixteenth of a metre, up to 8 m.
/// Nothing (<see cref="Known"/>): nobody has looked yet.
/// </summary>
internal readonly record struct BurntLies(ulong First, ulong Second, ulong Third)
{
    internal const int Spots = 7;
    /// <summary>How far out the rings are; 1: where the ground stops being black.</summary>
    internal static ReadOnlySpan<float> Rings => [0.55f, 1, 1.3f];
    private const float Step = 1 / 16f;

    /// <param name="spots">The seven of the first ring, of the second and of the third.</param>
    internal static BurntLies Of(float middle, ReadOnlySpan<float> spots)
    {
        Span<ulong> all = [Byte(middle), 0, 0];
        for (var i = 0; i < spots.Length; i++) all[(i + 1) / 8] |= Byte(spots[i]) << (8 * ((i + 1) % 8));
        return new(all[0], all[1], all[2]);
        // Never 0, also on level ground.
        static ulong Byte(float metres) => (ulong)(Math.Clamp((int)MathF.Round(metres / Step), -127, 127) + 128);
    }

    internal bool Known => First != 0;
    /// <summary>Its ground has been dug away from under it, metres deep: nothing can lie on it any more.</summary>
    internal bool Hole => Known && Middle < -6;
    internal float Middle => Metres(0);
    internal float Spot(int ring, int i) => Metres(1 + ring * Spots + i);
    /// <summary>Metres that natural ground is higher or lower so far away, at most. More is another floor, a wall, a hole.</summary>
    internal static double Steepest(double metres) => 1 + 0.9 * metres;
    private float Metres(int at) => ((int)(((at < 8 ? First : at < 16 ? Second : Third) >> (8 * (at % 8))) & 255) - 128) * Step;

    /// <summary>Where such a spot is on the second ring, of what the mark is wide and long: to its side, along it.</summary>
    internal static (float Aside, float Along) At(int i) => MathF.SinCos(2 * MathF.PI * i / Spots);
}

/// <summary>The server to everybody: these places are burnt, or look otherwise now; and these go.</summary>
/// <param name="Anew">This is all there is: whoever knows of others forgets them. Said to one who joins.</param>
internal sealed record DragonBurntWord(bool Anew, IReadOnlyList<BurntMark> Marks, IReadOnlyList<int> Gone) : INetMessage<DragonBurntWord>
{
    /// <summary>So many fit into one word.</summary>
    internal const int Most = 24, MostGone = 100;

    public void Encode(NetWriter w)
    {
        w.Bool(Anew).Byte((byte)Marks.Count).Byte((byte)Gone.Count);
        foreach (var m in Marks) w.Int32(m.Number).Position(m.At).Single(m.Yaw).Single(m.Long).Single(m.Wide).Bool(m.Black).Single(m.Glows).Bool(m.Star).UInt64(m.Lies.First).UInt64(m.Lies.Second).UInt64(m.Lies.Third).Bool(m.Line);
        foreach (var number in Gone) w.Int32(number);
    }

    public static DragonBurntWord Decode(ref NetReader r)
    {
        var (anew, marks, gone) = (r.Bool(), new BurntMark[r.Byte()], new int[r.Byte()]);
        for (var i = 0; i < marks.Length; i++) marks[i] = new(r.Int32(), r.Position3(), r.Single(), r.Single(), r.Single(), r.Bool(), r.Single(), r.Bool(), new(r.UInt64(), r.UInt64(), r.UInt64()), r.Bool());
        for (var i = 0; i < gone.Length; i++) gone[i] = r.Int32();
        return new(anew, marks, gone);
    }
}

/// <summary>What <see cref="BurntGround"/> needs of the running game. Tests put their own in its place.</summary>
internal interface IBurntHost
{
    /// <summary>To everybody on the server, however far away: they may come nearer.</summary>
    void Tell(DragonBurntWord word);
    /// <summary>Metres to the nearest base; 0 in one.</summary>
    double FromBase(WorldPosition at);
    double? Ground(WorldPosition from, double down);
    /// <summary>What lies there can burn black: it isn't under water, and it is no tar.</summary>
    bool Earth(WorldPosition ground);
    IReadOnlyList<WorldPosition> Players();
}

/// <summary>
/// Where dragons have burnt the ground: black earth without grass. It is only a picture that every player's game paints on the ground (<see cref="BurntSeen"/>); nothing of it is saved, and nothing in the world changes.
/// Kept by the server, or whoever comes later would see none of it. Places that lie close together become one mark, along a strip of fire an oblong one.
/// </summary>
/// <remarks>What burns in a hunt stays until the hunt is over, whatever becomes of her. What burns elsewhere stays two minutes. Then the game lets it fade and the grass comes back.</remarks>
internal sealed class BurntGround(IBurntHost host)
{
    /// <summary>So many marks at once, all dragons together. The game holds 1,024 of all its marks in one picture and 4,096 that take grass away, and it plays 1,024 effects at once: each mark is one.</summary>
    internal const int Most = 200;
    /// <summary>Seconds that a mark stays outside a hunt; how long after a hunt the last of them begins to go; and how long one glows that is meant to.</summary>
    internal const double Stays = 120, GoesOver = 3, StarGlows = 15;
    /// <summary>Metres from the bait within which what burns belongs to the hunt; and seconds without a word of the hunt after which it is over.</summary>
    internal const double OfHunt = 260, HuntSaid = 1;
    /// <summary>A mark gets no longer than so many times its width: the picture would be stretched.</summary>
    internal const float Longest = 2.4f;
    /// <summary>A sign that nobody takes back goes after so many seconds.</summary>
    internal const double SignStays = 30;
    /// <summary>A star is black as far as this share of its metres; its rays make up the rest.</summary>
    internal const float StarBlack = 0.73f;
    /// <summary>The rays of the game's mark go so many times as far as it is black.</summary>
    internal const float Rays = 1.4f;
    /// <summary>Seconds between two words, and metres in which marks count as equally far away when some have to go.</summary>
    internal const double SaysEvery = 0.1, AsFar = 25;
    /// <summary>Seconds after which a mark that no fire has made longer is done: then somebody looks how the ground lies in it, at one mark in a step.</summary>
    internal const double Settles = 0.6;
    /// <summary>The ground is dug there later, or somebody builds: seconds between two more looks, at one mark each, and metres from a player within which one is looked at again. Farther away nothing lies on it (<see cref="BurntSeen.EdgeLeaves"/>).</summary>
    internal const double LooksEvery = 0.1, LooksWithin = 100;
    /// <summary>Seconds after which the same one is looked at again at the earliest.</summary>
    internal const double LooksAgain = 1;
    /// <summary>Most of it is dug right after the fire: one that has burnt so many seconds ago at most is looked at as if its last look were so much longer ago.</summary>
    internal const double DugWithin = 8;
    /// <summary>Metres down in which the ground is looked for.</summary>
    internal const double Deep = 24;

    private sealed class Place(int number)
    {
        internal readonly int Number = number;
        internal WorldPosition At;
        internal float Yaw, Long, Wide;
        internal bool Black = true, OfHunt, Said, Alone, Line;
        internal double Burnt, Until, GlowsUntil, Grown, Looked;
        internal BurntLies Lies;
        /// <summary>Metres along it and to its side.</summary>
        internal (double Along, double Aside) On(WorldPosition at)
        {
            var (x, z) = (at.X - At.X, at.Z - At.Z);
            var (sin, cos) = Math.SinCos(Yaw);
            return (x * sin + z * cos, x * cos - z * sin);
        }
        internal BurntMark Mark(double now) => new(Number, At, Yaw, Long, Wide, Black, double.IsPositiveInfinity(GlowsUntil) ? -1 : (float)Math.Max(0, GlowsUntil - now), Black && Alone, Lies, Line);
    }

    /// <summary>A ring of fire that runs in: from which second of this clock, and how many of its bands are burnt by now.</summary>
    private sealed class Running(WorldPosition middle, StormCourse course, double since)
    {
        internal readonly WorldPosition Middle = middle;
        internal readonly StormCourse Course = course;
        internal readonly double Since = since;
        /// <summary>All it runs over, to under the wall where that comes to rest, in bands: so many, and so far to each side of their middle.</summary>
        internal readonly int Bands = (int)Math.Ceiling((course.From - Inner) / (2 * WidestBand));
        internal int Burnt;
        internal float Wide => (Course.From - Inner) / (2 * Bands);
        internal float Next => Course.From - Wide * (2 * Burnt + 1);
    }

    /// <summary>Of her storm: the ground is burnt from outside to here, in bands that are so wide at most to each side.</summary>
    internal const float Inner = StormCourse.Ring - 1, WidestBand = 7;

    private readonly List<Running> _running = [];
    private readonly List<Place> _places = [];
    private readonly List<int> _gone = [];
    private readonly ConcurrentQueue<Action<DragonBurntWord>> _joined = new();
    private double _clock, _saidAt, _lookedAt, _huntSaid = double.NegativeInfinity;
    private WorldPosition _hunt;
    private bool _hunts, _huntGoesOn;
    private int _numbers;

    internal int Count => _places.Count;
    internal IEnumerable<BurntMark> Marks => _places.Select(p => p.Mark(_clock));

    /// <summary>Said in every step of a hunt: what burns around here stays. When it isn't said any more the hunt is over, however it ended.</summary>
    internal void Hunts(WorldPosition bait) => (_hunt, _huntSaid, _huntGoesOn) = (bait, _clock, true);

    /// <summary>What a dragon does, as it is said for everything that is seen of her.</summary>
    internal void Does(in DragonSign sign)
    {
        if (sign is { What: DragonDoes.Storm, Phase: DragonPhase.Over })
        {
            // Struck down before it was closed: the ring goes no farther.
            var middle = sign.At;
            _running.RemoveAll(r => r.Middle.DistanceTo(middle) < 1);
        }
        Dives(sign);
        if (sign.Phase != DragonPhase.Now) return;
        switch (sign.What)
        {
            // A gob that met somebody up in the air (DragonFeels): no ground is burnt by it.
            case DragonDoes.Spit when sign.Seconds <= 0:
                break;
            case DragonDoes.GroundBurns when !sign.Body.IsNone:
                Follows(sign.Body, sign.At, sign.Reach);
                break;
            // Her jet out of the air, and each piece of the line she tears standing.
            case DragonDoes.GroundBurns or DragonDoes.Erupts when sign.Digs && Lines(sign.At, sign.Way, (sign.What == DragonDoes.Erupts ? HuntNumbers.SeamEvery : HuntNumbers.PieceEvery) / 2):
                break;
            case DragonDoes.GroundBurns or DragonDoes.Erupts or DragonDoes.Spit or DragonDoes.Rock:
                Burns(sign.At, sign.Reach);
                break;
            case DragonDoes.Storm:
                if (sign.Reach > StormCourse.Ring + 2) _running.Add(new(sign.At, new(sign.Reach), _clock));
                break;
        }
    }

    /// <summary>Metres from the middle to the tips of the star's rays under her dive.</summary>
    internal const float DiveWide = 15;
    /// <summary>The place at which one falls out of the sky glows beforehand, and is burnt afterwards. If she doesn't come it is as it was.</summary>
    private readonly Dictionary<EntityId, int> _warned = [];

    private void Dives(in DragonSign sign)
    {
        switch (sign.What, sign.Phase)
        {
            case (DragonDoes.Bomb, DragonPhase.Sign):
                Spared(sign.Body);
                if (Warns(sign.At, DiveWide) is > 0 and var number) _warned[sign.Body] = number;
                break;
            case (DragonDoes.Bomb, DragonPhase.Now):
                Star(sign.At, DiveWide);
                Spared(sign.Body);
                break;
            case (DragonDoes.Bomb or DragonDoes.Tops, DragonPhase.Over) or (DragonDoes.Dazed or DragonDoes.Dies or DragonDoes.Crashes or DragonDoes.Cools, _):
                Spared(sign.Body);
                break;
        }
    }

    /// <summary>What still only glows for her there goes. What is burnt stays.</summary>
    private void Spared(EntityId body)
    {
        if (_warned.Remove(body, out var number)) CallsOff(number);
    }

    /// <summary>A ring of fire has stood here, so many metres from its middle, and burnt the ground so far to either side.</summary>
    internal void Ring(WorldPosition middle, float metres, float wide)
    {
        if (!(metres > wide && metres < 80 && wide >= 1)) return;
        var pieces = (int)MathF.Ceiling(2 * MathF.PI * metres / (wide * 1.5f));
        var high = middle.Y;
        for (var i = 0; i < pieces; i++)
        {
            var (x, z) = Math.SinCos(2 * Math.PI * i / pieces);
            WorldPosition there = new(middle.X + x * metres, middle.Y, middle.Z + z * metres);
            // On a hillside the far side lies much higher or lower: it goes on from the piece beside it.
            high = host.Ground(there with { Y = high + 8 }, 24) ?? host.Ground(there with { Y = middle.Y + 8 + metres * 0.6 }, 24 + metres * 1.2) ?? middle.Y;
            Burns(there with { Y = high }, wide);
        }
    }

    /// <summary>The ground so far round that place has been laid anew: what is burnt there lies on it, and how it lies is looked at again.</summary>
    /// <param name="high">How high the ground is now. Null: as it was.</param>
    internal void Laid(WorldPosition middle, double metres, Func<WorldPosition, double?> high)
    {
        foreach (var place in _places)
        {
            var (x, z) = (place.At.X - middle.X, place.At.Z - middle.Z);
            if (x * x + z * z > metres * metres || Math.Abs(place.At.Y - middle.Y) > 8 || high(place.At) is not { } y) continue;
            place.At = place.At with { Y = y };
            (place.Lies, place.Grown, place.Said) = (default, _clock, false);
        }
    }

    /// <summary>The ground is black so many metres around this place.</summary>
    internal void Burns(WorldPosition at, float metres)
    {
        if (!Can(at, metres) || BurntBefore(at, metres) is not null || !host.Earth(at)) return;
        Anew(at, metres);
    }

    /// <summary>It was black there already: it stays so longer.</summary>
    private Place? BurntBefore(WorldPosition at, float metres)
    {
        foreach (var place in _places)
        {
            var (along, aside) = place.On(at);
            if (!place.Black || Math.Abs(at.Y - place.At.Y) > 2.5 + 0.8 * Math.Abs(along)) continue;
            if (Math.Abs(along) + metres * 0.5 > place.Long || Math.Abs(aside) + metres * 0.5 > place.Wide) continue;
            Again(place);
            return place;
        }
        return null;
    }

    private Place Anew(WorldPosition at, float metres)
    {
        if (_places.FirstOrDefault(p => Reaches(p, at, metres)) is not { } longer) return Add(at, Turns(_numbers) * MathF.Tau, metres, metres);
        (longer.Lies, longer.Grown) = (default, _clock);
        Again(longer);
        return longer;
    }

    // ---- the fire of a dragon somebody rides

    /// <summary>
    /// Her fire catches at one spot after another, as far apart as she flies fast: never nearer than <see cref="OwnNumbers.PatchEvery"/>, a little more than such a place is wide. Each for itself they would be a string of beads with green between them.
    /// So of two that follow each other within so many metres and seconds the ground between them is burnt too.
    /// </summary>
    internal const double RunsOn = 14, RunsFor = 1.5;
    /// <summary>Each begins so many of its widths before the last spot: the pointed ends lie over each other.</summary>
    internal const float RunLaps = 0.2f;

    /// <param name="At">Where it caught last, and when.</param>
    /// <param name="Round">The place that is burnt there, as long as it is round and nothing else than this spot.</param>
    private sealed record Run(WorldPosition At, double When, Place? Round);
    private readonly Dictionary<EntityId, Run> _runs = [];

    private void Follows(EntityId dragon, WorldPosition at, float metres)
    {
        _runs.Remove(dragon, out var last);
        if (!Can(at, metres)) return;
        if (BurntBefore(at, metres) is not null) _runs[dragon] = new(at, _clock, null);
        else if (host.Earth(at)) _runs[dragon] = new(at, _clock, last is not null && _clock - last.When < RunsFor && GoesOn(last, at, metres) ? null : Anew(at, metres) is var made && made.At == at ? made : null);
    }

    /// <summary>The ground is burnt from there to here; not where it can't be.</summary>
    private bool GoesOn(Run last, WorldPosition at, float metres)
    {
        var (east, up, north) = (at.X - last.At.X, at.Y - last.At.Y, at.Z - last.At.Z);
        var far = Math.Sqrt(east * east + north * north);
        if (far < 0.5 || far > RunsOn || Math.Abs(up) > 2.5 + 0.8 * far) return false;
        WorldPosition Before(double by) => new(last.At.X - east / far * by, last.At.Y - up / far * by, last.At.Z - north / far * by);
        // The first one is round and becomes long, whichever way the fire goes.
        if (last.Round is { } place && _places.Contains(place) && place.At == last.At && Between(Before(metres), at, metres) is var both && both.Long <= metres * Longest && Free(both.Middle, both.Yaw, both.Long))
        {
            (place.At, place.Yaw, place.Long, place.Lies, place.Grown, place.Said) = (both.Middle, both.Yaw, both.Long, default, _clock, false);
            Again(place);
            return true;
        }
        var next = Between(Before(metres * RunLaps), at, metres);
        if (!Free(next.Middle, next.Yaw, next.Long)) return false;
        Add(next.Middle, next.Yaw, next.Long, metres);
        return true;
    }

    // ---- her lines of fire in a hunt

    /// <summary>
    /// A trench runs along such a line (<see cref="HuntGround.TrenchWide"/>), and no bare earth is to be seen in it beside what is black: so far to each side a piece of it is burnt, and so many metres more than the piece is long at both its ends,
    /// where the marks are pointed and the trench is round. Reckoned in out/dragon/ground/tools/trench3.py.
    /// </summary>
    internal const float LineWide = HuntGround.TrenchWide / 2 + 1, LineEnds = 2.5f;

    /// <summary>One piece of a line in a hunt is burnt: so many metres of it to each side of this spot. Two short ones are one mark.</summary>
    /// <returns>False: this is none, or it can't be burnt so far here. Then it is a place like others.</returns>
    private bool Lines(WorldPosition at, Vector3 way, float half)
    {
        if (way.X * way.X + way.Z * way.Z is not > 0.01f || !Can(at, LineWide)) return false;
        var (yaw, length) = (MathF.Atan2(way.X, way.Z), half + LineEnds);
        if (BurntBefore(at, LineWide) is { Line: true }) return true;
        if (!host.Earth(at)) return true;
        foreach (var place in _places)
        {
            // The piece before it or after it, on the same line and with nothing between them.
            var (along, aside) = place.On(at);
            if (!place.Line || Math.Abs(Math.Sin(place.Yaw - yaw)) > 0.1 || Math.Abs(aside) > 0.6 || Math.Abs(along) > place.Long + length - 2 * LineEnds + 0.5 || Math.Abs(at.Y - place.At.Y) > 2.5 + 0.8 * Math.Abs(along)) continue;
            var (from, to) = (Math.Min(-place.Long, along - length), Math.Max(place.Long, along + length));
            if ((to - from) / 2 > LineWide * Longest) continue;
            var (x, z) = Math.SinCos(place.Yaw);
            var (moved, rise) = ((from + to) / 2, Math.Abs(along) > 0.5 ? Math.Clamp((at.Y - place.At.Y) / along, -0.8, 0.8) : 0);
            WorldPosition middle = new(place.At.X + x * moved, place.At.Y + rise * moved, place.At.Z + z * moved);
            if (!Free(middle, place.Yaw, (float)(to - from) / 2)) continue;
            (place.At, place.Long, place.Lies, place.Grown, place.Said) = (middle, (float)(to - from) / 2, default, _clock, false);
            Again(place);
            return true;
        }
        if (!Free(at, yaw, length)) return false;
        var made = Add(at, yaw, length, LineWide);
        made.Line = true;
        return true;
    }

    /// <summary>A place from its beginning to so many metres beyond this spot.</summary>
    private static (WorldPosition Middle, float Yaw, float Long) Between(WorldPosition from, WorldPosition at, float metres)
    {
        var (east, north) = (at.X - from.X, at.Z - from.Z);
        var far = Math.Sqrt(east * east + north * north);
        var (length, rise) = ((far + metres) / 2, Math.Clamp((at.Y - from.Y) / far, -0.8, 0.8));
        return (new(from.X + east / far * length, from.Y + rise * length, from.Z + north / far * length), MathF.Atan2((float)east, (float)north), (float)length);
    }

    /// <summary>Neither its middle nor the rays at its ends come into a base.</summary>
    private bool Free(WorldPosition middle, float yaw, float length)
    {
        var (x, z) = Math.SinCos(yaw);
        for (var i = -2; i <= 2; i++)
            if (host.FromBase(new(middle.X + x * length * Rays * i / 2, middle.Y, middle.Z + z * length * Rays * i / 2)) <= 0) return false;
        return true;
    }

    /// <summary>A large round star with rays, black and without grass, in which cracks glow for a while: her blow out of the sky. So many metres from its middle to the tips of its rays.</summary>
    internal void Star(WorldPosition at, float metres)
    {
        if (!Can(at, metres * StarBlack) || !host.Earth(at)) return;
        var black = metres * StarBlack;
        // The sign that stood here becomes it.
        if (_places.FirstOrDefault(p => !p.Black && Flat.Of(p.At).To(Flat.Of(at)) < metres * 0.5) is not { } star) star = Add(at, Turns(_numbers) * MathF.Tau, black, black);
        (star.At, star.Long, star.Wide, star.Black, star.Alone, star.Said, star.GlowsUntil) = (at, black, black, true, true, false, _clock + StarGlows);
        Again(star);
    }

    /// <summary>The ground cracks and glows here, and the grass is gone at once: something will strike this place.</summary>
    /// <returns>By this it is called off (<see cref="CallsOff"/>). <see cref="Star"/> at the same place turns it into burnt ground. 0: here is none.</returns>
    internal int Warns(WorldPosition at, float metres)
    {
        if (!Can(at, metres * StarBlack)) return 0;
        var sign = Add(at, Turns(_numbers) * MathF.Tau, metres * StarBlack, metres * StarBlack);
        (sign.Black, sign.Alone, sign.OfHunt, sign.Until, sign.GlowsUntil) = (false, true, false, _clock + SignStays, double.PositiveInfinity);
        // Seconds count here: it doesn't wait for the next word.
        Says();
        return sign.Number;
    }

    internal void CallsOff(int sign)
    {
        if (_places.FirstOrDefault(p => p.Number == sign && !p.Black) is { } place) Goes(place);
    }

    /// <summary>Somebody has come who knows nothing yet. Any thread.</summary>
    internal void Joins(Action<DragonBurntWord> tell) => _joined.Enqueue(tell);

    internal void Step(double seconds)
    {
        _clock += seconds;
        // A step can be longer than the hunt may be silent, when the server saves or hangs: what was said since the last one is said now.
        if (_huntGoesOn) (_huntSaid, _huntGoesOn) = (_clock, false);
        var hunts = _clock - _huntSaid < HuntSaid;
        for (var i = _running.Count - 1; i >= 0; i--)
        {
            var ring = _running[i];
            if (ring.Course.RingAt(_clock - ring.Since) > ring.Next) continue;
            Ring(ring.Middle, ring.Next, ring.Wide);
            if (++ring.Burnt == ring.Bands) _running.RemoveAt(i);
        }
        if (_hunts && !hunts)
            foreach (var place in _places.Where(p => p.OfHunt)) (place.OfHunt, place.Until) = (false, _clock + GoesOver * Turns(place.Number + 7));
        _hunts = hunts;
        for (var i = _places.Count - 1; i >= 0; i--)
            if (!_places[i].OfHunt && _places[i].Until <= _clock) Goes(_places[i]);
        Looks();
        while (_joined.TryDequeue(out var tell))
        {
            var all = Marks.Chunk(DragonBurntWord.Most).ToArray();
            tell(new(true, all.FirstOrDefault() ?? [], []));
            foreach (var more in all.Skip(1)) tell(new(false, more, []));
        }
        if (_clock - _saidAt >= SaysEvery) Says();
    }

    /// <summary>The world or the mod goes: nothing of it may be left.</summary>
    internal void Reset()
    {
        _huntGoesOn = false;
        // Also when the last of them has just gone and nobody has heard of it yet.
        if (_places.Count > 0 || _gone.Count > 0) host.Tell(new(true, [], []));
        _places.Clear();
        _gone.Clear();
        _joined.Clear();
        _running.Clear();
        _warned.Clear();
        _runs.Clear();
        (_hunts, _huntSaid) = (false, double.NegativeInfinity);
    }

    private void Says()
    {
        _saidAt = _clock;
        while (_gone.Count > 0 || _places.Any(p => !p.Said))
        {
            Place[] news = [.. _places.Where(p => !p.Said).Take(DragonBurntWord.Most)];
            var gone = _gone.Take(DragonBurntWord.MostGone).ToArray();
            _gone.RemoveRange(0, gone.Length);
            foreach (var place in news) place.Said = true;
            host.Tell(new(false, [.. news.Select(p => p.Mark(_clock))], gone));
        }
    }

    /// <summary>One mark in a step: first those that have just done growing, then again those near somebody, the longest ago first.</summary>
    private void Looks()
    {
        if (_places.Find(p => !p.Lies.Known && p.Black && !p.Alone && _clock - p.Grown >= Settles) is { } done)
        {
            (done.Lies, done.Said, done.Looked) = (Lies(done, out _), false, _clock);
            return;
        }
        if (_places.Count == 0 || _clock - _lookedAt < LooksEvery) return;
        _lookedAt = _clock;
        var players = host.Players();
        if (_places.Where(p => p.Black && (p.Alone || p.Lies.Known) && _clock - p.Looked >= LooksAgain && players.Any(at => at.DistanceTo(p.At) < LooksWithin)).MinBy(p => p.Looked - (_clock - p.Burnt < DugWithin ? DugWithin : 0)) is not { } place) return;
        place.Looked = _clock;
        if (host.FromBase(place.At) <= place.Wide)
        {
            // Somebody has made it their base since.
            Goes(place);
            return;
        }
        if (place.Alone) return;
        var lies = Lies(place, out var known);
        if (known && lies != place.Lies) (place.Lies, place.Said) = (lies, false);
    }

    /// <summary>What nobody knows, and what lies higher than the same ground can (a roof, a rock's top), counts as level. What lies lower is told as it is, for nothing may hang in the air over it (<see cref="BurntSeen"/>).</summary>
    /// <param name="known">Somebody knows the ground in its middle.</param>
    private BurntLies Lies(Place place, out bool known)
    {
        var reach = BurntLies.Rings[^1] * Math.Max(place.Long, place.Wide);
        var over = 2.0 + 0.9 * reach;
        float? Up(double x, double z, double most) =>
            host.Ground(new(place.At.X + x, place.At.Y + over, place.At.Z + z), over + Deep) is { } y && y - place.At.Y <= most ? (float)(y - place.At.Y) : null;
        var there = Up(0, 0, 2);
        known = there is not null;
        // Looked at again where nobody can tell now: it is as it was, and the other twenty-one questions aren't asked.
        if (!known && place.Lies.Known) return place.Lies;
        var middle = there ?? 0;
        // At the bottom of a hole its walls are what is too high.
        var hole = Math.Min(0, middle + 1);
        var (sin, cos) = Math.SinCos(place.Yaw);
        Span<float> spots = stackalloc float[BurntLies.Rings.Length * BurntLies.Spots];
        for (var i = 0; i < spots.Length; i++)
        {
            var (aside, along) = BurntLies.At(i % BurntLies.Spots);
            var ring = BurntLies.Rings[i / BurntLies.Spots];
            var (u, v) = (ring * aside * place.Wide, ring * along * place.Long);
            spots[i] = Up(u * cos + v * sin, v * cos - u * sin, hole + BurntLies.Steepest(Math.Sqrt(u * u + v * v))) ?? middle;
        }
        return BurntLies.Of(middle, spots);
    }

    // Never in a base, nor into one.
    private bool Can(WorldPosition at, float metres) =>
        double.IsFinite(at.X) && double.IsFinite(at.Y) && double.IsFinite(at.Z) && metres is >= 0.4f and <= 30 && host.FromBase(at) > metres * Rays;

    private Place Add(WorldPosition at, float yaw, float length, float wide)
    {
        Place made = new(++_numbers) { At = at, Yaw = yaw, Long = length, Wide = wide, Grown = _clock };
        Again(made);
        _places.Add(made);
        if (_places.Count > Most) Goes(TooMany(made));
        return made;
    }

    private void Again(Place place)
    {
        place.Burnt = _clock;
        place.OfHunt |= _clock - _huntSaid < HuntSaid && place.At.DistanceTo(_hunt) < OfHunt;
        place.Until = _clock + Stays;
    }

    private void Goes(Place place)
    {
        _places.Remove(place);
        _gone.Add(place.Number);
    }

    /// <summary>Who has to go: the one farthest from everybody, in steps, and of those as far away the oldest.</summary>
    private Place TooMany(Place made)
    {
        var players = host.Players();
        return _places.Where(p => p != made && p.Black).OrderByDescending(p => players.Count == 0 ? 0 : Math.Floor(players.Min(at => at.DistanceTo(p.At)) / AsFar)).ThenBy(p => p.Burnt).FirstOrDefault() ?? _places[0];
    }

    /// <summary>A mark grows by a place that lies on from one of its ends: along a strip of fire one follows the other.</summary>
    private bool Reaches(Place place, WorldPosition at, float metres)
    {
        if (!place.Black || place.Alone || metres < place.Wide * 0.65f || metres > place.Wide * 1.4f) return false;
        var yaw = place.Yaw;
        var (along, aside) = place.On(at);
        if (place.Long < place.Wide * 1.1f)
        {
            // Still round: it can become long whichever way the fire goes on.
            yaw = MathF.Atan2((float)(at.X - place.At.X), (float)(at.Z - place.At.Z));
            (along, aside) = (Math.Sqrt(along * along + aside * aside), 0);
        }
        var (from, to) = (Math.Min(-place.Long, along - metres), Math.Max(place.Long, along + metres));
        // Over it or under it is another floor.
        if (Math.Abs(at.Y - place.At.Y) > 2.5 + 0.8 * Math.Abs(along)) return false;
        if (Math.Abs(aside) > place.Wide * 0.4 || Math.Abs(along) - metres > place.Long + 0.5 || (to - from) / 2 > place.Wide * Longest) return false;
        var rise = Math.Abs(along) > 0.5 ? Math.Clamp((at.Y - place.At.Y) / along, -0.8, 0.8) : 0;
        var moved = (from + to) / 2;
        WorldPosition middle = new(place.At.X + Math.Sin(yaw) * moved, place.At.Y + rise * moved, place.At.Z + Math.Cos(yaw) * moved);
        // The longer it is the farther the rays go at both its ends: not into a base either.
        var tip = (to - from) / 2 * Rays;
        if (InBase(tip) || InBase(-tip)) return false;
        place.At = middle;
        (place.Yaw, place.Long, place.Said) = (yaw, (float)(to - from) / 2, false);
        return true;

        bool InBase(double on) => host.FromBase(new(middle.X + Math.Sin(yaw) * on, middle.Y, middle.Z + Math.Cos(yaw) * on)) <= 0;
    }

    /// <summary>0 to 1, another for each number: no two marks lie the same way.</summary>
    private static float Turns(int number) => (float)(number * 0.6180339887 % 1);
}

/// <summary>The running game, for <see cref="BurntGround"/>.</summary>
internal sealed class LiveBurnt(LiveWorld world, LiveDragons sky) : IBurntHost
{
    public void Tell(DragonBurntWord word) => DragonShows.Tell(word);
    public double FromBase(WorldPosition at) => sky.FromBase(Flat.Of(at));
    public double? Ground(WorldPosition from, double down) => world.GroundFar(from, down);
    public bool Earth(WorldPosition ground) => !(world.Depth(ground) > LiveOwnDragons.SteamsFrom) && !world.InTar(ground);
    public IReadOnlyList<WorldPosition> Players() => [.. world.InGame.Select(world.PositionOf).OfType<WorldPosition>()];
}
