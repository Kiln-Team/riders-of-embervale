// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// Her swing between two strips, as something so heavy flies it (out/dragon/rage/PASSES.md): straight on out, up, round in one wide circle, and down again onto the line of the next strip, on which she comes in straight and level. A turn
/// is a piece of a circle with a piece before it and one after it in which she rolls into it and out of it: that begins and ends softly, and so does everything else. It is reckoned from above first, and then flown once in thought
/// (<see cref="HuntRound"/>). Places as in <see cref="HuntWay"/>; here X is to the right of Z, and a turn to the right counts as more.
/// </summary>
internal sealed class HuntSwing
{
    /// <summary>One circle she may fly: so wide, metres; she leans no farther in it, turns no faster and rolls no faster, degrees and degrees a second, and before it loses her way no faster, metres a second in a second. A way on it has to be so many seconds quicker to be taken for a wide one.</summary>
    internal readonly record struct Circle(float Wide, float Leans, float Turns, float Rolls, float Slows = HuntNumbers.SwingSlows, float Costs = 0);

    /// <summary>A piece of it: so long, and how far she leans where it begins and where it ends, right wing down, degrees.</summary>
    internal readonly record struct Piece(float Long, float From, float To);

    /// <summary>One way there, and how long that is.</summary>
    internal readonly record struct Way(Piece[] Pieces, float Long);

    /// <summary>She rolls from one lean to another: so far it turns her, radians, and so far it brings her, to the right and ahead.</summary>
    private readonly record struct Roll(float Long, float Turned, Vector2 By);

    private const float Rad = MathF.PI / 180;
    private readonly Circle _circle;
    /// <summary>Where she is, seen from above, which way she flies, how fast and how high, how fast she climbs, and how far she leans.</summary>
    private readonly Vector2 _at;
    private readonly float _yaw, _goes, _high, _climbs, _bank;
    /// <summary>How far she leans in that circle. And a whole roll out of it: the circle's middle is so much farther from the line she comes out on than it is wide, and the roll ends so far on.</summary>
    private readonly float _leans, _aside, _on;
    /// <summary>So many seconds she takes until she is as fast as in the circle; and if she is too fast now, so far she flies straight on first.</summary>
    private readonly float _gathers, _slows;
    private readonly Roll _whole;

    /// <param name="goes">How she flies now; and <paramref name="bank"/> how far she leans already, <paramref name="yaw"/> the way she looks: for when she hardly moves yet.</param>
    internal HuntSwing(Vector3 at, Vector3 goes, float yaw, float bank, in Circle circle)
    {
        _goes = (goes with { Y = 0 }).Length();
        (_circle, _at, _high, _climbs) = (circle, new(at.X, at.Z), at.Y, goes.Y);
        _yaw = (_goes > 3 ? HuntWay.YawOf(goes) : yaw) * Rad;
        // As fast as her wings hold her in it.
        Speed = MathF.Min(HuntNumbers.StripSpeed, MathF.Min(MathF.Sqrt(circle.Wide * DragonFlight.Gravity * MathF.Tan(circle.Leans * Rad)), circle.Turns * Rad * circle.Wide));
        _leans = MathF.Atan(Speed * Speed / (circle.Wide * DragonFlight.Gravity)) / Rad;
        // The circle she is on already, as she would lean on it when she is as fast as in this one.
        _bank = _goes < 3 || MathF.Abs(bank) < 1 ? 0 : Math.Clamp(MathF.Atan(MathF.Tan(bank * Rad) * Speed * Speed / (_goes * _goes)) / Rad, -_leans, _leans);
        _whole = Rolls(0, _leans);
        // Too fast for it she loses way first, and leans only then: at twice the speed one leans four times as far on the same circle.
        _gathers = _goes < 12 ? 1.5f * (Speed - _goes) / HuntNumbers.SwingGathers : MathF.Max(MathF.Abs(Speed - _goes) / circle.Slows, 1);
        _slows = _goes > Speed + 0.5f ? MathF.Max((_goes + Speed) / 2 * _gathers - 0.35f * _whole.Long, 0) : 0;
        (_aside, _on) = (_whole.By.X + circle.Wide * MathF.Cos(_whole.Turned), _whole.By.Y - circle.Wide * MathF.Sin(_whole.Turned));
    }

    /// <summary>Metres a second in the circle.</summary>
    internal float Speed { get; }

    private static Vector2 Ahead(float yaw) => new(MathF.Sin(yaw), MathF.Cos(yaw));
    private static Vector2 Right(float yaw) => new(MathF.Cos(yaw), -MathF.Sin(yaw));
    /// <summary>What begins softly and ends softly.</summary>
    private static float Eases(float share) => Math.Clamp(share, 0, 1) is var s ? s * s * (3 - 2 * s) : 0;
    /// <summary>Once round to that side, from nothing on.</summary>
    private static float Once(float by) => (by %= MathF.Tau) < 0 ? by + MathF.Tau : by;

    /// <summary>Radians a metre she turns where she leans so far, as fast as she is in the circle.</summary>
    private float Bends(float bank) => DragonFlight.Gravity * MathF.Tan(bank * Rad) / (Speed * Speed);

    private Roll Rolls(float from, float to)
    {
        const int steps = 12;
        // What eases is half as fast again in the middle.
        var far = 1.5f * MathF.Abs(to - from) / _circle.Rolls * Speed;
        var (yaw, by) = (0f, Vector2.Zero);
        for (var i = 0; i < steps; i++)
        {
            var turns = Bends(float.Lerp(from, to, Eases((i + 0.5f) / steps))) * far / steps;
            by += Ahead(yaw + turns / 2) * (far / steps);
            yaw += turns;
        }
        return new(far, yaw, by);
    }

    /// <summary>Every way from here to that place, on which she comes there straight and level, looking so: with one turn, or with two and a piece straight on between them.</summary>
    /// <param name="yaw">Degrees.</param>
    /// <param name="straight">So far straight on after that, at the end of it all.</param>
    /// <param name="before">And so far straight on before she leans at all.</param>
    internal IEnumerable<Way> To(Vector3 place, float yaw, float straight, float before = 0)
    {
        var (to, ends, wide) = (new Vector2(place.X, place.Z), yaw * Rad, _circle.Wide);
        // Out of the turn she is in, and straight on until she is slow enough, or far enough out.
        var (levels, from, begins, bank) = (_bank == 0 ? default : Rolls(_bank, 0), _at, _yaw, _bank);
        before = MathF.Max(before, _slows);
        if (before > 0) (from, begins, bank) = (_at + Turned(levels.By, _yaw) + Ahead(_yaw + levels.Turned) * before, _yaw + levels.Turned, 0);
        Piece[] first = before > 0 ? [new(levels.Long, _bank, 0), new(before, 0, 0)] : [];
        // One turn: on, round and in. Where the two lines cross says how far on.
        if (before > 0) levels = default;
        var (at, heads) = (from + Turned(levels.By, begins), begins + levels.Turned);
        var (one, other, off) = (Ahead(heads), Ahead(ends), to - at);
        var cross = one.X * other.Y - one.Y * other.X;
        if (MathF.Abs(cross) > 0.03f)
        {
            var (on, last) = ((off.X * other.Y - off.Y * other.X) / cross, (one.X * off.Y - one.Y * off.X) / cross);
            foreach (var side in (int[])[1, -1])
            {
                var round = Once(side * (ends - heads));
                var arc = round - 2 * _whole.Turned;
                if (arc < 0) continue;
                var needs = _aside * MathF.Tan(round / 2) + _on;
                if (on - needs >= 0 && last - needs >= 0)
                    yield return Adds([.. first, new(levels.Long, bank, 0), new(on - needs, 0, 0), new(_whole.Long, 0, side * _leans), new(arc * wide, side * _leans, side * _leans), new(_whole.Long, side * _leans, 0), new(last - needs + straight, 0, 0)]);
            }
        }
        // Two of them: from the circle she turns in first to the one that brings her in.
        foreach (var side in (int[])[1, -1])
        {
            var into = Rolls(bank, side * _leans);
            var middle = from + Turned(into.By, begins) + Right(begins + into.Turned) * (side * wide);
            foreach (var then in (int[])[1, -1])
            {
                var next = to - other * _on + Right(ends) * (then * _aside) - middle;
                var far = next.Length();
                // To the other side she has to get over from one circle to the other.
                var over = side == then ? 0 : 2 * _aside;
                if (far <= over + 0.1f) continue;
                var along = MathF.Sqrt(far * far - over * over);
                if (along < 2 * _on) continue;
                var goes = MathF.Atan2(next.X, next.Y) + MathF.Atan2(side * over, along);
                var (arc, last) = (Once(side * (goes - begins - into.Turned) - _whole.Turned), Once(then * (ends - goes)) - 2 * _whole.Turned);
                if (last < 0) continue;
                yield return Adds([.. first, new(into.Long, bank, side * _leans), new(arc * wide, side * _leans, side * _leans), new(_whole.Long, side * _leans, 0), new(along - 2 * _on, 0, 0),
                    new(_whole.Long, 0, then * _leans), new(last * wide, then * _leans, then * _leans), new(_whole.Long, then * _leans, 0), new(straight, 0, 0)]);
            }
        }

        static Way Adds(Piece[] pieces) => new(pieces, pieces.Sum(static p => p.Long));
        static Vector2 Turned(Vector2 by, float yaw) => Right(yaw) * by.X + Ahead(yaw) * by.Y;
    }

    /// <summary>As soon as she can half round to that side: as much room as she needs to turn back at all.</summary>
    internal Way Back(int side) => new([new(_slows, 0, 0), new(_whole.Long, 0, side * _leans), new((MathF.PI - _whole.Turned) * _circle.Wide, side * _leans, side * _leans)], _slows + _whole.Long + (MathF.PI - _whole.Turned) * _circle.Wide);

    /// <summary>How far she is on that way from whichever of those places is the farthest from her then, seen from above. Out there it is a few centimetres less than on the way as she flies it.</summary>
    /// <param name="most">Farther than that it needn't be known: it stops there.</param>
    internal float Farthest(in Way way, ReadOnlySpan<Vector2> from, float most = float.MaxValue)
    {
        const float every = 9;
        var (at, yaw, far) = (_at, _yaw, 0f);
        most = most < 1e6f ? most * most : float.MaxValue;
        foreach (var piece in way.Pieces)
        {
            if (piece.Long <= 0) continue;
            // Straight on she is farthest at one of its ends.
            var steps = piece is { From: 0, To: 0 } ? 1 : (int)MathF.Ceiling(piece.Long / every);
            var goes = piece.Long / steps;
            for (var i = 0; i < steps; i++)
            {
                var turns = piece is { From: 0, To: 0 } ? 0 : Bends(piece.From == piece.To ? piece.From : float.Lerp(piece.From, piece.To, Eases((i + 0.5f) / steps))) * goes;
                at += Ahead(yaw + turns / 2) * (goes * (1 - turns * turns / 24));
                yaw += turns;
                foreach (var place in from) far = MathF.Max(far, Vector2.DistanceSquared(at, place));
                if (far > most) return MathF.Sqrt(far);
            }
        }
        return MathF.Sqrt(far);
    }

    /// <summary>It is flown once in thought. Null: she can't get so high and down again in that time that nothing out there is near to her.</summary>
    /// <param name="to">Where she comes to in the end, how high; and <paramref name="comes"/> how she flies there.</param>
    /// <param name="level">So many seconds before that she is as high as she will be there.</param>
    /// <param name="over">So high she flies the round, if there is time for it.</param>
    /// <param name="land">The land there: she keeps higher over it than that. Null: nobody can tell.</param>
    /// <param name="spare">So much higher, if there is time for it.</param>
    /// <param name="lifted">It is the land out there that takes her higher than she would fly the round.</param>
    internal HuntRound? Flown(in Way way, Vector3 to, Vector3 comes, float level, float over, Func<Vector3, float?> land, float spare, out bool lifted) => Flown(Goes(way, comes), to, comes, level, over, land, spare, out lifted);

    /// <summary>That way from above, step by step: it is the same however high she flies it.</summary>
    internal readonly record struct Track(float Step, List<(Vector2 At, float Yaw, float Goes, float Bends)> Rows);

    /// <param name="comes">How she flies at the end of it.</param>
    internal Track Goes(in Way way, Vector3 comes)
    {
        const float every = 0.1f;
        var fast = (comes with { Y = 0 }).Length();
        // How long it takes in all needs no such small steps.
        var lasts = Runs(way, 2 * every, fast);
        var steps = Math.Max((int)MathF.Ceiling(lasts / every), 2);
        List<(Vector2 At, float Yaw, float Goes, float Bends)> rows = new(steps + 1);
        Runs(way, lasts / steps, fast, rows, steps);
        return new(lasts / steps, rows);
    }

    /// <summary>The same with that way from above.</summary>
    internal HuntRound? Flown(in Track track, Vector3 to, Vector3 comes, float level, float over, Func<Vector3, float?> land, float spare, out bool lifted)
    {
        var (step, rows, steps, lasts) = (track.Step, track.Rows, track.Rows.Count - 1, track.Step * (track.Rows.Count - 1));
        lifted = false;
        // How high: over the land on the far side of it too. And only as high as she gets.
        foreach (var share in (float[])[0.3f, 0.45f, 0.6f, 0.75f])
        {
            var there = rows[(int)(share * steps)].At;
            if (land(new(there.X, over, there.Y)) is not { } ground) return null;
            lifted |= ground + spare + DragonNumbers.Turns.Y > over;
            over = MathF.Max(over, ground + spare + DragonNumbers.Turns.Y);
        }
        var time = lasts - level;
        // What begins and ends as softly as that is nearly twice as fast in between.
        const float most = HuntNumbers.SwingClimbs / 1.875f, sinks = HuntNumbers.SwingSinks / 1.875f;
        // Where she has to sink already in the end she begins so much higher and takes the time for it, or she would nod.
        var nods = MathF.Max(-comes.Y, 0);
        over = MathF.Max(MathF.Min(over, (time + _high / most + to.Y / sinks) / (1 / most + 1 / sinks)), MathF.Max(_high, to.Y + nods));
        var (up, down) = (Takes(over - _high, most), MathF.Max(Takes(over - to.Y, sinks), nods / 2));
        if (up + down > time) (up, down) = (time * up / (up + down), time * down / (up + down));

        // What the steps have added up to is centimetres beside it.
        var off = new Vector2(to.X, to.Z) - rows[steps].At;
        List<(Vector3 At, Vector3 Goes, Vector3 Pulls)> all = new(steps + 1);
        for (var i = 0; i <= steps; i++)
        {
            var (at, yaw, goes, bends) = rows[i];
            var (high, climbs, lifts) = High(i * step);
            var (ahead, right) = (Ahead(yaw), Right(yaw));
            at += off * DragonFlight.Soft((float)i / steps);
            var gains = (rows[Math.Min(i + 1, steps)].Goes - rows[Math.Max(i - 1, 0)].Goes) / (step * (i == 0 || i == steps ? 1 : 2));
            var pull = right * (goes * goes * bends) + ahead * gains;
            all.Add((new(at.X, high, at.Y), new(ahead.X * goes, climbs, ahead.Y * goes), new(pull.X, lifts, pull.Y)));
        }
        return new(step, all);

        // A short way up or down takes its time too, or it would be a jerk.
        static float Takes(float far, float most) => MathF.Max(MathF.Abs(far) / most, MathF.Cbrt(8 * MathF.Abs(far)) + 1);
        (float High, float Climbs, float Lifts) High(float t)
        {
            if (t < up) return Between(_high, _climbs, over, 0, up, t);
            return t < time - down ? (over, 0, 0) : Between(over, 0, to.Y, comes.Y, down, MathF.Min(t - time + down, down));
        }
    }

    /// <summary>From one height to another, so fast at the beginning and at the end, and nothing pulls her at either.</summary>
    private static (float High, float Climbs, float Lifts) Between(float from, float goes, float to, float comes, float lasts, float t)
    {
        var s = t / lasts;
        var (s2, s3) = (s * s, s * s * s);
        return (from + goes * lasts * (s - s3 * (6 - 8 * s + 3 * s2)) + (to - from) * s3 * (10 - 15 * s + 6 * s2) + comes * lasts * s3 * (-4 + 7 * s - 3 * s2),
            goes * (1 - s2 * (18 - 32 * s + 15 * s2)) + (to - from) / lasts * 30 * s2 * (1 - s) * (1 - s) + comes * s2 * (-12 + 28 * s - 15 * s2),
            (goes * s * (-36 + 96 * s - 60 * s2) + (to - from) / lasts * 60 * s * (1 - s) * (1 - 2 * s) + comes * s * (-24 + 84 * s - 60 * s2)) / lasts);
    }

    /// <summary>Along it step by step. As she is, and slower or faster until she is as fast as the circle wants her; and on the last piece as fast as she has to be in the end.</summary>
    /// <param name="rows">So many steps are written down. Null: until she is there.</param>
    /// <returns>How long it takes.</returns>
    private float Runs(in Way way, float every, float fast, List<(Vector2 At, float Yaw, float Goes, float Bends)>? rows = null, int steps = 1200)
    {
        var gathers = _gathers;
        // Out of a narrow one she gathers way as she rolls out of it, but never while she still leans as far as she may.
        var last = MathF.Min(MathF.Max((fast * fast - Speed * Speed) / (2 * HuntNumbers.SwingSlows), 40), way.Pieces[^1].Long + way.Pieces[^2].Long * 0.8f);
        var (at, yaw, on, goes) = (_at, _yaw, 0f, _goes);
        for (var i = 0; i <= steps; i++)
        {
            rows?.Add((at, yaw, goes, BendsAt(way, on)));
            var next = Goes((i + 1) * every, on + goes * every, way.Long);
            var far = (goes + next) / 2 * every;
            if (rows is null && on + far >= way.Long) return (i + (way.Long - on) / far) * every;
            var turns = BendsAt(way, on + far / 2) * far;
            at += Ahead(yaw + turns / 2) * far;
            (yaw, on, goes) = (yaw + turns, on + far, next);
        }
        return steps * every;

        float Goes(float t, float along, float whole)
        {
            var now = float.Lerp(_goes, Speed, Eases(t / gathers));
            return MathF.Sqrt(float.Lerp(now * now, fast * fast, Eases(1 - (whole - along) / last)));
        }
    }

    private float BendsAt(in Way way, float on)
    {
        foreach (var piece in way.Pieces)
        {
            if (on <= piece.Long && piece.Long > 0) return piece.From == piece.To ? Bends(piece.From) : Bends(float.Lerp(piece.From, piece.To, Eases(on / piece.Long)));
            on -= piece.Long;
        }
        return 0;
    }
}
