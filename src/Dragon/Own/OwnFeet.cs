// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What a tamed dragon does that isn't flying by a rider's keys.</summary>
internal enum OwnPart
{
    /// <summary>Round a place in the air, until there is a way down.</summary>
    Circles,
    /// <summary>On her way to where her clip begins; straight down to it, over a clearing; and the clip that takes her onto her feet.</summary>
    Nears, Sinks, Lands,
    /// <summary>On her feet, or lying.</summary>
    Ground,
    Crouches, Rises,
    /// <summary>She is up in the air and nothing here steers her any more.</summary>
    Up,
}

/// <summary>
/// A tamed dragon where nobody's keys fly her: round whoever has called her, down onto the ground, on her feet there, and up again. The animator's clips stand still, and how her body has to go with
/// them is in their tables (<see cref="DragonTables"/>): so what she shows and how she moves are one thing here. Places are the metres of her flight; in the air they mean the point she turns about.
/// </summary>
internal sealed class OwnFeet
{
    private readonly IOwnLand _land;
    private readonly DragonWay _circle = new(OwnNumbers.CircleHigh, OwnNumbers.CircleWide);
    private readonly DragonLooks _air = new();
    private readonly OwnWalk _walk;
    private readonly DragonHold _holds = new();
    private HuntCurve _curve;
    private OwnWayIn _way;
    private Vector3 _velocity, _feet;
    private Quaternion _attitude;
    private float _bank, _nose, _yaw, _endsNose;
    /// <summary>Seconds from over the place straight down to where her clip begins.</summary>
    private float _falls;
    /// <summary>What the ground under her asks of her body, degrees up ahead and up to her right; and how she leans by now.</summary>
    private Vector2 _slope, _leans;
    private double _in, _at, _looksAt, _slopeAt;
    private float _turns;
    /// <summary>Where she is in the row of pictures from one turn on the spot over the walk to the other (<see cref="OwnGround.OnTheSpot"/>); and where she was in it as this clip began, if she has to go from there to where
    /// it wants her.</summary>
    private float _row;
    private float? _rowFrom;
    /// <summary>Seconds in which her body takes on the pace that her feet have at once.</summary>
    private const float Paced = 0.3f;
    /// <summary>Seconds since what she shows now began. How she goes along the ground, metres ahead and to her right and degrees round, each a second; and how she went as that began, for it fades in.</summary>
    private double _since;
    private (float Ahead, float Right, float Turned) _goes, _went;
    private bool _up, _blocked, _stood;
    /// <summary>A ground blow currently playing, whether its clip starts on the next step, and when it may be left cleanly (canLeave).</summary>
    private OwnBlow? _blow;
    private bool _blowStarts;
    private double _blowLeaves;
    /// <summary>Degrees beside the way asked for, to go round what stands in it; and steps on the spot since she last walked, looking for one.</summary>
    private float _round;
    private int _tries;
    private float _triedFor;
    private double _goesAt;
    /// <summary>The way that was asked for when she gave up.</summary>
    private float? _gaveUp;

    /// <summary>She is so far off the way she was to come: something holds her back.</summary>
    private const float Lost = 12;
    /// <summary>Degrees her nose goes up for every metre a second in a second that she is caught with, and at most.</summary>
    private const float Flares = 1.6f, FlaresMost = 20;

    /// <summary>In the air, as she flies and looks now.</summary>
    internal OwnFeet(IOwnLand land, Vector3 velocity, Quaternion attitude, DragonClip clip, double at)
    {
        (_land, _walk, _velocity, _attitude) = (land, new(land), velocity, attitude);
        _circle.Takes(velocity, attitude);
        _air.GoesOn(clip, at);
        (Clip, _at) = (clip, at);
        _yaw = HuntWay.YawOf(Vector3.Transform(Vector3.UnitZ, attitude));
    }

    /// <summary>Already standing on her feet on the ground, e.g. on the rim of a crater after a dive strike.</summary>
    internal static OwnFeet Standing(IOwnLand land, Vector3 feet, float yaw, float size = 1)
    {
        var attitude = HuntWay.Level(yaw);
        OwnFeet stood = new(land, Vector3.Zero, attitude, OwnGround.Stand, 0) { Carries = true, Size = size };
        stood._feet = feet;
        stood._yaw = yaw;
        stood.Go(OwnPart.Ground);
        stood.Plays(OwnGround.Stand);
        return stood;
    }

    internal OwnPart Part { get; private set; } = OwnPart.Circles;
    internal double In => _in;
    internal DragonClip Clip { get; private set; }
    internal double At => _at;
    /// <summary>Another clip begins in this step, and in it her wings push down hardest; her feet strike the ground.</summary>
    internal bool Began { get; private set; }
    internal bool Pushes { get; private set; }
    internal bool Strikes { get; private set; }
    internal Vector3 Velocity => _velocity;
    internal Quaternion Attitude => _attitude;
    internal float Bank => _bank;
    /// <summary>Where her feet stand, and the way she looks, in degrees.</summary>
    internal Vector3 Feet => _feet;
    /// <summary>Where she is going to stand, once a way down has been chosen.</summary>
    internal Vector3 Place => _way.Feet;
    internal float Yaw => _yaw;
    /// <summary>The graph's number "turn", on the ground.</summary>
    internal float Turn => _row;
    /// <summary>What stands about there, from the last look for a place, or as she has walked on.</summary>
    internal IReadOnlyList<HuntSolid> Solids
    {
        get => _solids;
        set => (_solids, _boxes) = (value, null);
    }
    private IReadOnlyList<HuntSolid> _solids = [];
    /// <summary>The same in the metres of her flight. Whoever has it already gives it, after <see cref="Solids"/>.</summary>
    internal OwnBoxes? Boxes { init => _boxes = value; }
    private OwnBoxes? _boxes;
    private OwnBoxes Stand => _boxes ??= new(Solids, _land.Off);

    // Voxel rays alone miss props. Reuse the nearby obstacles she already walks around.
    internal bool Blocked(Vector3 from, Vector3 to)
    {
        if (Solids.Count == 0) return false;
        var end = Vector3.Max(from, to);
        var start = Vector3.Min(from, to);
        Stand.Near(start.X, end.X, start.Z, end.Z, _stand);
        var delta = to - from;
        foreach (var (min, max) in _stand)
        {
            if (max.Y < start.Y || min.Y > end.Y) continue;
            float enter = 0, leave = 1;
            for (var axis = 0; axis < 3 && enter <= leave; axis++)
            {
                if (Math.Abs(delta[axis]) < 1e-5f)
                {
                    if (from[axis] < min[axis] || from[axis] > max[axis]) enter = 2;
                    continue;
                }
                var a = (min[axis] - from[axis]) / delta[axis];
                var b = (max[axis] - from[axis]) / delta[axis];
                enter = MathF.Max(enter, MathF.Min(a, b));
                leave = MathF.Min(leave, MathF.Max(a, b));
            }
            if (enter <= leave) return true;
        }
        return false;
    }

    /// <summary>Something stands there that somebody on foot would be in: not so low that they step onto it, nor over their head.</summary>
    internal bool IsTaken(Vector3 at)
    {
        const float round = 0.35f, low = 0.4f, high = 1.8f;
        Stand.Near(at.X - round, at.X + round, at.Z - round, at.Z + round, _stand);
        return _stand.Exists(box => box.Max.Y > at.Y + low && box.Min.Y < at.Y + high);
    }

    /// <summary>Hers: the clips' metres are those of 1.</summary>
    internal float Size
    {
        get => _size;
        set
        {
            _holds.Moves(Vector3.Transform(DragonNumbers.Turns * (value - _size), _attitude));
            _size = value;
        }
    }

    private float _size = 1;

    /// <summary>Her wings may brush through something on the way down (<see cref="OwnDown.Squeezes"/>).</summary>
    internal bool Squeezes { get; init; }

    /// <summary>What she circles round, on the ground.</summary>
    internal Vector3 Middle { set => _circle.Middle = value; }

    // ---- what is wanted of her on the ground
    /// <summary>She shall lie, for somebody to get on or off.</summary>
    internal bool Lies { get; set; }
    /// <summary>The way she shall look; null: she stays as she is. In a walk she goes there.</summary>
    internal float? Faces { get; set; }
    internal bool Walks { get; set; }
    /// <summary>And faster than usual. Only with somebody on her back.</summary>
    internal bool Hurries { get; set; }
    /// <summary>She is asked to walk, has looked all round, and found no way.</summary>
    internal bool NoWay => Walks && !_up && _gaveUp is not null;
    /// <summary>Somebody sits on her: then she stands and doesn't look as if she waited.</summary>
    internal bool Carries { get; set; }
    /// <summary>She fights beside her owner without a rider: brisk paces without claiming a seat.</summary>
    internal bool Fights { get; set; }
    internal IReadOnlyList<Vector3> Bystanders { get; set; } = [];

    /// <summary>Her fire has her: she walks on if she is asked to, but doesn't hurry, and on the spot she turns by steps only. All else there is no fire for.</summary>
    internal bool Burns { get; set; }
    /// <summary>She is in the middle of a ground blow clip and finishes it cleanly before moving on.</summary>
    internal bool IsStriking => _blow is not null;
    /// <summary>She stands on her four feet or walks, and nothing else is asked of them: her fire may begin. In a walk that is the picture that goes on under it, so it has to be there whole.</summary>
    internal bool IsReady => Keeps && !IsStriking && (Clip == OwnGround.Stand || Clip.Fast == OwnNumbers.RiddenWalks && (OwnGround.Walks(Clip) || OwnGround.Sets(Clip)) && _since >= Clip.Fades);
    /// <summary>She is on her feet and stays there.</summary>
    internal bool Keeps => Part == OwnPart.Ground && !_up && !Lies;

    /// <summary>Begins a ground blow clip. Turning away, lying down or taking off waits until its canLeave moment.</summary>
    internal bool StartBlow(OwnBlow blow)
    {
        var spec = OwnBlows.Of(blow);
        if (!spec.Ground || !Keeps || Burns || IsStriking || IsLying || Clip == OwnGround.LieIn || OwnGround.GetsUp(Clip)) return false;
        (_blow, _blowLeaves, _blowStarts) = (blow, spec.Leaves + HuntClips.TailIsHome(spec.As), true);
        return true;
    }

    /// <summary>She lies still, as somebody has to find her who climbs on; or stands and nothing else.</summary>
    internal bool IsLying => Clip == OwnGround.Lie;
    /// <summary>She lies, or is on her way down to it, which takes her four seconds: from there on she stays where she is.</summary>
    internal bool GoesToLie => IsLying || Clip == OwnGround.LieIn;
    /// <summary>How somebody on her back sits to what she does. Each of these clips of theirs is made for the one of hers, and begins with it: with her first moment of lying down and of the crouch, and as she gets
    /// up a little later (<see cref="OwnNumbers.GetsUpFrom"/>).</summary>
    internal RidePose Seats =>
        Clip == OwnGround.Land ? RidePose.Lands
        : Clip == OwnGround.LandBeat ? RidePose.LandsFast
        : Part is OwnPart.Crouches or OwnPart.Rises ? RidePose.TakesOff
        // On her way down through the air they sit as ever.
        : Part != OwnPart.Ground ? RidePose.Sits
        : IsLying ? At < OwnNumbers.LiesFrom ? RidePose.LiesDown : RidePose.Lies
        : Clip == OwnGround.LieIn ? RidePose.LiesDown
        : !OwnGround.GetsUp(Clip) ? RidePose.Rides
        : At < OwnNumbers.GetsUpFrom ? RidePose.Lies : RidePose.GetsUp;
    /// <summary>She goes along, or comes to a stand out of that.</summary>
    internal bool IsWalking => Part == OwnPart.Ground && (OwnGround.Walks(Clip) || OwnGround.Sets(Clip) || OwnGround.Stops(Clip) && _at < Clip.Seconds && !OwnGround.Settles(Clip, _at, Carries));
    internal bool IsStanding => Part == OwnPart.Ground && (Clip == OwnGround.Stand || Clip == OwnGround.Waits);

    /// <summary>As soon as she is on her feet she flies up.</summary>
    internal void TakeOff() => _up = true;
    /// <summary>Not yet begun, it is taken back.</summary>
    internal void Stays() => _up = false;

    // ------------------------------------------------------------------------------------------------------------- the way down

    /// <summary>Metres of air her feet have on the way there.</summary>
    private const float KeepsOver = 6;

    /// <summary>She goes down by one of these ways, if one leads there from here that asks no more of her than this.</summary>
    /// <param name="keeps">One that is nearly on the ground already can't have more air under her than she has.</param>
    /// <param name="fastest">Nor flies any faster; who is flown down there comes in at that speed.</param>
    internal bool TryLand(Vector3 at, IReadOnlyList<OwnWayIn> ways, float pulls, float keeps = KeepsOver, float fastest = OwnNumbers.NearFastest)
    {
        if (Part != OwnPart.Circles) return false;
        // With somebody on her back she hovers in clips of her own.
        var hovers = _velocity.Length() < OwnNumbers.Stands / 2 && (Carries || Clip == OwnClips.Hover || Clip == OwnClips.HoverIn);
        // A rider doesn't want to wait.
        var waits = Carries ? OwnNumbers.RiddenHurries : 0.8f;
        List<(HuntCurve Curve, OwnWayIn Way, float Costs)> all = [];
        foreach (var way in ways)
        {
            if (hovers && way.Clip == OwnGround.Land)
            {
                if (Meets(new(at, _velocity, way.Gate, Begins(way), Falls(way, at, _velocity)))) continue;
                (_way, _endsNose) = (way, OwnNumbers.StandsNose);
                Sinks(at);
                return true;
            }
            // With somebody on her back she comes in as low as what stands on the way lets her.
            foreach (var over in Carries && way.Clip == OwnGround.Land ? OwnNumbers.RiddenSinksFrom : [way.Sinks])
            {
                var goesBy = way with { Sinks = over };
                var (to, goes) = (Gate(goesBy), Goes(goesBy));
                var then = Carries ? (float)OwnGround.Touches(way.Clip) + (over > 0 ? Falls(goesBy, to, goes) : 0) : 0;
                // A curve that takes much longer than the way is long flies past the place and comes back.
                var longest = Carries ? 1 + 1.4f * 2 * (to - at).Length() / (_velocity.Length() + goes.Length()) : 11;
                (HuntCurve Curve, float Costs)? best = null;
                for (var lasts = 2.5f; lasts <= MathF.Min(longest, 11); lasts += 0.25f)
                {
                    // Even if it asked for no pull at all: from here on none is better any more.
                    if (waits * (lasts + then) + OwnNumbers.RiddenPoor * way.Poor >= best?.Costs) break;
                    var curve = new HuntCurve(at, _velocity, to, goes, lasts);
                    var asks = curve.Pulls();
                    if (asks > pulls || asks + waits * (lasts + then) + OwnNumbers.RiddenPoor * way.Poor is var costs && costs >= best?.Costs || curve.Fastest() > fastest) continue;
                    best = (curve, costs);
                }
                if (best is { } one) all.Add((one.Curve, goesBy, one.Costs));
            }
        }
        // The best of them that stays over the land.
        foreach (var (curve, way, _) in all.OrderBy(c => c.Costs).DistinctBy(c => (c.Way.Yaw, c.Way.Feet, c.Way.Sinks)).Take(Carries ? 24 : 3))
        {
            if (Meets(curve) || !IsFree(curve, keeps)) continue;
            _falls = way.Clip != OwnGround.Land || Carries && way.Sinks == 0 ? 0 : Carries ? MathF.Min(Falls(way, Gate(way), Goes(way)), (float)OwnClips.HoverIn.Seconds) : (float)OwnClips.HoverIn.Seconds / 2;
            (_curve, _way, _endsNose) = (curve, way, way.Clip == OwnGround.Land ? OwnNumbers.StandsNose : DragonTables.Of(way.Clip.Name)!.Way[0].Nose);
            Go(OwnPart.Nears);
            return true;
        }
        return false;
    }

    /// <summary>Before her clip has begun: she flies on.</summary>
    internal bool BreaksOff()
    {
        if (Part is not (OwnPart.Circles or OwnPart.Nears or OwnPart.Sinks)) return false;
        Go(OwnPart.Up);
        return true;
    }

    /// <summary>Where the way through the air ends: where her clip begins, or high over that where she comes straight down.</summary>
    private static Vector3 Gate(OwnWayIn way) => way.Clip == OwnGround.Land && way.Sinks > 0 ? way.Gate + Vector3.UnitY * way.Sinks - way.Ahead * 3 : way.Gate;
    private Vector3 Goes(OwnWayIn way)
    {
        // With a rider she is on her way down already as she comes over the place: only the last metres are slow.
        if (way.Clip == OwnGround.Land && way.Sinks == 0) return Begins(way);
        if (way.Clip == OwnGround.Land) return way.Ahead * OwnNumbers.StraightAt - Vector3.UnitY * (Carries ? OwnNumbers.StraightFalls : 2);
        var first = DragonTables.Of(way.Clip.Name)!.Way[0];
        var (sin, cos) = MathF.SinCos(first.Up * MathF.PI / 180);
        return (way.Ahead * cos + Vector3.UnitY * sin) * first.Speed * way.Size;
    }

    private readonly List<(Vector3 Min, Vector3 Max)> _stand = [];

    /// <summary>With somebody on her back: something on that way would go through her.</summary>
    private bool Meets(HuntCurve curve)
    {
        if (!Carries || Solids.Count == 0) return false;
        // No farther from one look to the next than she is long.
        var parts = Math.Clamp((int)MathF.Ceiling((curve.At(curve.Lasts) - curve.At(0)).Length() / (OwnNumbers.TrunkLong * Size)), 4, 40);
        var round = OwnNumbers.TrunkLong * 1.3f * Size;
        Span<(Vector3 Feet, float Yaw)> places = stackalloc (Vector3, float)[parts];
        var (low, high, before) = (new Vector3(float.MaxValue), new Vector3(float.MinValue), curve.At(0));
        for (var i = 1; i <= parts; i++)
        {
            var at = curve.At(curve.Lasts * i / parts);
            var feet = at - Vector3.UnitY * (DragonNumbers.Turns.Y * Size);
            (places[i - 1], low, high, before) = ((feet, HuntWay.YawOf(at - before)), Vector3.Min(low, feet), Vector3.Max(high, feet), at);
        }
        Stand.Near(low.X - round, high.X + round, low.Z - round, high.Z + round, _stand);
        foreach (var (feet, yaw) in places)
            foreach (var (min, max) in _stand)
                if (min.X < feet.X + round && max.X > feet.X - round && min.Z < feet.Z + round && max.Z > feet.Z - round && OwnBox.Of(min, max, feet, yaw).Strikes(Size, Squeezes)) return true;
        return false;
    }

    private bool IsFree(HuntCurve curve, float keeps)
    {
        const int parts = 6;
        // With somebody on her back not through Shroud that kills either, unless they are in it: then it leads out.
        var keepsOut = Carries && _land.Deadly(curve.At(0)) != true;
        // Where the land falls away before them her clip begins with less air under her than over even ground: no more than that is asked for on the way there.
        if (Carries && Air(curve.At(curve.Lasts)) is { } ends) keeps = MathF.Min(keeps, MathF.Max(ends - 0.5f, 0.3f));
        for (var i = 1; i <= parts; i++)
        {
            var place = curve.At(curve.Lasts * i / (parts + 1));
            if (keepsOut && _land.Deadly(place) == true) return false;
            if (Air(place) < keeps) return false;
        }
        return _land.Clear(curve.At(0), curve.At(curve.Lasts / 2)) != false && _land.Clear(curve.At(curve.Lasts / 2), curve.At(curve.Lasts)) != false;

        float? Air(Vector3 there) => _land.Ground(there with { Y = there.Y + 10 }) is { } ground ? (float)(there.Y - DragonNumbers.Turns.Y * Size - ground) : null;
    }

    /// <summary>Straight down to where her clip begins, in as many beats as that takes.</summary>
    private void Sinks(Vector3 at)
    {
        // Her wings catch her in the beat that is on already, if that is nearly enough.
        // Come in as low as that she only waits for the end of the beat.
        var there = Carries && _way.Sinks == 0 && (at - _way.Gate).Length() < 3;
        var needs = there ? 0 : Carries ? Falls(_way, at, _velocity) * 0.93f : MathF.Max(1.2f, (at - _way.Gate).Length() / OwnNumbers.SinksAt);
        // It ends where a beat ends.
        var beat = OwnClips.Hover.Seam;
        var first_ = Clip == OwnClips.HoverIn ? Math.Max(0, Clip.Seconds - _at) : there && _at % beat < 0.2 ? 0 : beat - _at % beat;
        var lasts = first_ + Math.Ceiling(Math.Max(0, needs - first_) / beat - 1e-6) * beat;
        if (there && lasts < 0.1)
        {
            Begins();
            return;
        }
        _curve = new HuntCurve(at, _velocity, _way.Gate, Begins(_way), (float)lasts);
        Go(OwnPart.Sinks);
    }

    /// <summary>How her clip for straight down begins.</summary>
    private static Vector3 Begins(OwnWayIn way)
    {
        var first = DragonTables.Of(OwnGround.Land.Name)!.Way[0];
        var (sin, cos) = MathF.SinCos(first.Up * MathF.PI / 180);
        return (way.Ahead * cos + Vector3.UnitY * sin) * first.Speed * way.Size;
    }

    /// <summary>Seconds straight down from there with a rider, caught no harder than they should be.</summary>
    private static float Falls(OwnWayIn way, Vector3 from, Vector3 velocity)
    {
        var lasts = 1.2f;
        while (lasts < 5 && new HuntCurve(from, velocity, way.Gate, Begins(way), lasts).Pulls() > OwnNumbers.RiddenSinks) lasts += 0.1f;
        return lasts;
    }

    // ------------------------------------------------------------------------------------------------------------------ a step

    /// <summary>One step of <paramref name="seconds"/>.</summary>
    /// <param name="passes">What passes in it for whoever looks on: on a busy server she comes less far than that. Once she stands nothing hangs on her way any more, and her rider needn't wait for it.</param>
    internal DragonOrder Step(float seconds, Vector3 at, float? overGround, float passes = 0)
    {
        seconds = Math.Clamp(seconds, 0.001f, 0.1f);
        // The picture on a player's screen runs in real time, even where her travel is capped.
        var goes = IsStriking ? Math.Max(seconds, passes) : Part == OwnPart.Lands && _in >= OwnGround.Touches(_way.Clip) ? Math.Clamp(passes, seconds, 0.25f) : seconds;
        (_in, _at, _since, Began, Strikes) = (_in + goes, _at + goes, _since + goes, false, false);
        switch (Part)
        {
            case OwnPart.Nears when _in >= _curve.Lasts:
                if (_way.Clip == OwnGround.Land) Sinks(at);
                else Begins();
                break;
            case OwnPart.Sinks when _in >= _curve.Lasts:
                Begins();
                break;
            case OwnPart.Lands when OwnGround.Settles(_way.Clip, _in, Carries):
                (_feet, _yaw) = (_way.Feet, _way.Yaw);
                _eases = at - _feet - Vector3.Transform(DragonNumbers.Turns * Size, _attitude);
                (_goes, _went) = (default, default);
                Go(OwnPart.Ground);
                break;
            case OwnPart.Crouches when _in >= Clip.Seconds:
                Rises(at);
                break;
            case OwnPart.Rises when _in >= _curve.Lasts:
                Go(OwnPart.Up);
                break;
        }
        if (Part is not (OwnPart.Ground or OwnPart.Crouches)) _holds.Ends();
        var order = Part switch
        {
            OwnPart.Circles => _circle.Step(seconds, at, overGround),
            OwnPart.Lands => Lands(seconds, at),
            OwnPart.Ground or OwnPart.Crouches => Stands(seconds, at, goes),
            OwnPart.Up => new(_velocity, _attitude, _bank, _nose),
            _ => Along(seconds, at),
        };
        (_velocity, _attitude, _bank, _nose) = (order.Velocity, order.Attitude, order.Bank, order.Pitch);
        if (Part is OwnPart.Circles or OwnPart.Nears or OwnPart.Sinks) Flies(seconds);
        Pushes = Clip.Pushes.Any(push => (Clip.Loops ? (_at - push) % Clip.Seconds : _at - push) is var since && since >= 0 && since < seconds);
        return order;
    }

    private void Begins()
    {
        Go(OwnPart.Lands);
        Plays(_way.Clip);
    }

    private void Plays(DragonClip clip, double at = 0)
    {
        // The number is the same as the state changes, whichever of the two is seen first, and goes over from there. Only where neither the clip before nor this one was made for that it is what it has to be at once.
        var goesOver = OwnGround.Reads(Clip) || clip.Joins is not null;
        var bends = goesOver && OwnGround.Walks(clip) && MathF.Abs(_row) <= 1;
        // Out of one walk, or of the first half of the way into a turn: she goes on with the bend she is in.
        if (bends) _turns = _row;
        _rowFrom = goesOver && !bends ? _row : null;
        (Clip, _at, _since, Began, _went) = (clip, at, 0, true, _goes);
    }
    /// <summary>Into a loop that goes on in the stride she is in: as far through it, by its share, as she is through this one. The graph does the same ("sync").</summary>
    private void GoesOn(DragonClip loop) => Plays(loop, (Clip.Loops ? _at % Clip.Seconds / Clip.Seconds : _at * Clip.Fast / DragonTables.Of(Clip.Name)!.Length) * loop.Seconds);
    private void Go(OwnPart part) => (Part, _in) = (part, 0);

    /// <summary>What her wings do on the way down: she glides, and beats as her landing begins, which is made to follow a beat.</summary>
    private void Flies(float seconds)
    {
        var left = _curve.Lasts - _in;
        var wants = Part == OwnPart.Circles ? _circle.Part == DragonPart.Circle && _velocity.Y > 2 ? DragonClips.Beat : DragonClips.Glide
            : Part == OwnPart.Sinks ? OwnClips.Hover
            : _way.Clip == OwnGround.Land ? left <= OwnClips.HoverIn.Seconds - _falls ? OwnClips.HoverIn : DragonClips.Glide
            : left <= DragonClips.BeatIn.Seconds + 2 * seconds || DragonClips.After(_air.Clip) != DragonClips.Glide && left < DragonClips.BeatIn.Seconds + DragonClips.BeatOut.Seconds ? DragonClips.Beat : DragonClips.Glide;
        // One that stands in the air already goes on beating.
        if (wants == OwnClips.HoverIn && (_air.Clip == OwnClips.Hover || _air.Clip == OwnClips.HoverIn)) wants = OwnClips.Hover;
        // Whoever sits on her doesn't wait for the end of a beat either: her wings go over to standing in the air from wherever they are.
        if (Carries && wants == OwnClips.HoverIn && _air.Clip != wants) _air.GoesOn(wants, 0);
        else _air.Step(seconds, wants);
        Began |= _air.Clip != Clip || _air.At < _at - seconds;
        (Clip, _at) = (_air.Clip, _air.At);
    }

    /// <summary>Along the curve; what she has drifted off it is made up for within a third of a second.</summary>
    private DragonOrder Along(float seconds, Vector3 at)
    {
        var t = (float)_in;
        if (Part != OwnPart.Rises && (_curve.At(t) - at).Length() > Lost)
        {
            Go(OwnPart.Up);
            return new(_velocity, _attitude, _bank, _nose);
        }
        var pull = _curve.Pull(MathF.Min(t, _curve.Lasts));
        var velocity = (_curve.At(t + seconds) - _curve.At(t)) / seconds + (_curve.At(t) - at) * 3;
        var flat = velocity with { Y = 0 };
        var ahead = flat.Length() > 3 ? Vector3.Normalize(flat) : Vector3.Transform(Vector3.UnitZ, HuntWay.Level(_yaw));
        var steep = MathF.Atan2(velocity.Y, flat.Length()) * 180 / MathF.PI;
        var side = Vector3.Dot(pull, new Vector3(ahead.Z, 0, -ahead.X));
        var (bank, nose) = (Math.Clamp(MathF.Atan2(side, DragonFlight.Gravity) * 180 / MathF.PI, -DragonFlight.MostBank, DragonFlight.MostBank), Math.Clamp(steep + DragonFlight.NoseUp, -50, 40));
        if (Part is OwnPart.Nears or OwnPart.Sinks)
        {
            // At the end she hangs in the air as her next clip begins.
            var ends = Part == OwnPart.Sinks ? 1 : DragonFlight.Soft((t / _curve.Lasts - 0.6f) / 0.4f);
            // Her rider has to see at once that she lands: she rears against her own speed, the more the harder she is caught.
            if (Carries) nose += MathF.Min(FlaresMost, MathF.Max(0, -Vector3.Dot(pull, ahead)) * Flares) * DragonFlight.Soft(t / 0.6f);
            (bank, nose) = (bank * (1 - ends), float.Lerp(nose, _endsNose, ends));
            ahead = Vector3.Normalize(Vector3.Lerp(ahead, _way.Ahead, ends) + _way.Ahead * 0.001f);
        }
        _yaw = HuntWay.YawOf(ahead);
        return Hangs(seconds, velocity, bank, nose, 110 * (Part == OwnPart.Rises && Carries ? MathF.Min(1, t / OwnNumbers.RiddenRiseEases) : 1));
    }

    /// <summary>By the table of her clip.</summary>
    private DragonOrder Lands(float seconds, Vector3 at)
    {
        var row = DragonTables.Of(_way.Clip.Name)!;
        var stands = OwnGround.Touches(_way.Clip);
        Strikes = !_stood && _in >= stands;
        _stood = _in >= stands;
        _yaw = _way.Yaw;
        var velocity = (Place(_in + seconds) - Place(_in)) / seconds + (Place(_in) - at) * 3;
        return Hangs(seconds, velocity, 0, DragonTables.At(row.Way, _in).Nose, 110);

        Vector3 Place(double when) => DragonTables.At(row.Way, when) is var now ? _way.Gate + (Vector3.UnitY * now.High + _way.Ahead * now.Ahead) * _way.Size : default;
    }

    private DragonOrder Hangs(float seconds, Vector3 velocity, float bank, float nose, float most)
    {
        var want = HuntWay.Level(_yaw) * Quaternion.CreateFromAxisAngle(-Vector3.UnitX, nose * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(-Vector3.UnitZ, bank * MathF.PI / 180);
        var far = HuntWay.Between(_attitude, want);
        // Soft at the end of it, so that it never snaps in.
        var share = far < 0.01f ? 1 : MathF.Min(1 - MathF.Exp(-seconds * 6), most * seconds / far);
        return new(velocity, Quaternion.Normalize(Quaternion.Slerp(_attitude, want, share)), bank, nose);
    }

    // ----------------------------------------------------------------------------------------------------------- on her feet

    private DragonOrder Stands(float seconds, Vector3 at, float elapsed)
    {
        if (Part == OwnPart.Ground)
        {
            _walk.Bystanders = Fights ? Bystanders : [];
            Looks(seconds);
            Decides(seconds);
        }
        var stride = IsStriking && !Began ? elapsed : seconds;
        Strides(stride);
        Leans(seconds);
        // As HuntWay does it: her feet stay where they are, and the point she turns about goes there.
        var lies = HuntWay.Level(_yaw) * Quaternion.CreateFromAxisAngle(-Vector3.UnitX, _leans.X * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, _leans.Y * MathF.PI / 180);
        var far = HuntWay.Between(_attitude, lies);
        var attitude = far < 0.01f ? lies : Quaternion.Normalize(Quaternion.Slerp(_attitude, lies, MathF.Min(1 - MathF.Exp(-stride * 10), 60 * stride / far)));
        // Her body comes level a moment after her feet are down: that moves nothing else of her.
        _eases *= MathF.Exp(-seconds * 10);
        return new(_holds.Step(_feet + Vector3.Transform(DragonNumbers.Turns * Size, attitude) + _eases, at, _velocity, seconds, 6), attitude, 0, 0);
    }

    private Vector3 _eases;

    private float Off => Faces is { } faces ? HuntWay.Off(_yaw, faces + _round) : 0;

    private bool Brisk => Carries || Fights;
    private OwnSteps Paces => Brisk ? OwnGround.Ridden : OwnGround.Calm;
    /// <summary>Having stepped to one side to get past something she goes on from there in a bend, and doesn't turn back to it.</summary>
    private float TurnsFrom => Brisk && _tries == 0 ? OwnNumbers.RiddenTurnsFrom : OwnNumbers.TurnsFrom;

    /// <summary>With a rider or in a fight: out of one loop into another in the middle of a stride, without standing in between.</summary>
    private bool GoesOver(float seconds)
    {
        if (!Brisk || _up || Lies || _blow is not null || _since < Clip.Fades) return false;
        var steps = OwnGround.Ridden;
        var side = Off < 0 ? 0 : 1;
        if (OwnGround.Walks(Clip))
        {
            // Far round, or on the spot: not in a bend of eleven metres.
            var round = Faces is { } faces ? HuntWay.Off(_yaw, faces) : 0;
            if (MathF.Abs(round) >= (Walks ? OwnNumbers.RiddenTurnsBack : OwnNumbers.RiddenTurnsFrom)) GoesOn(steps.TurnOn![round < 0 ? 0 : 1]);
            else if (Goes() && (Hurries ? steps.Hurry : steps.WalkOn) is { } pace && pace.Fast != Clip.Fast) GoesOn(pace);
            else return false;
            return true;
        }
        // Not yet on four feet again: what is asked for now goes on from there.
        var ends = OwnGround.Ends(Clip);
        var stops = (OwnGround.Stops(Clip) || ends is not null) && _at * Clip.Fast < OwnGround.GoesOnUntil;
        if (ends == side && stops && !Walks && MathF.Abs(Off) >= TurnsFrom)
        {
            GoesOn(steps.TurnBack![side]);
            return true;
        }
        if (!stops && !(Clip.Loops && OwnGround.SideOf(Clip) is not null) || !CanGo(seconds)) return false;
        GoesOn(Clip.Loops ? steps.WalkOn! : steps.WalkBack!);
        return true;
    }

    /// <summary>What they look at is nearly before her, and there is a way: she can walk on from here.</summary>
    private bool CanGo(float seconds)
    {
        if (!Walks || _up || Lies || (_goesAt -= seconds) > 0 || MathF.Abs(HuntWay.Off(_yaw, Faces ?? _yaw)) >= OwnNumbers.RiddenGoesFrom) return false;
        _goesAt = OwnNumbers.RiddenLooksEvery;
        if (_walk.Looks(new(_feet, _yaw, 0, 0), Faces ?? _yaw, (s_half + s_ends) * Size, Stand, Size) is not { } round) return false;
        (_blocked, _round, _tries, _gaveUp) = (false, round, 0, null);
        return true;
    }

    /// <summary>What she does next, wherever her clip can be left.</summary>
    private void Decides(float seconds)
    {
        if (_blow is { } active)
        {
            if (_blowStarts)
            {
                _blowStarts = false;
                Plays(OwnBlows.Of(active).Clip);
                return;
            }
            if (_at < _blowLeaves) return;
            _blow = null;
            if (_up)
            {
                Go(OwnPart.Crouches);
                Plays(Carries ? OwnGround.RiddenTakesOff : OwnGround.TakesOff);
            }
            else if (Lies) Plays(OwnGround.LieIn);
            // The next step looks for room from her new heading before she sets off.
            else Plays(OwnGround.Stand);
            return;
        }
        if (GoesOver(seconds)) return;
        // Begun to turn or to walk, and it was only a tap: with the first foot down she can end it.
        if (Brisk && !Clip.Loops && (_at - seconds) * Clip.Fast < OwnGround.FirstFoot && _at * Clip.Fast >= OwnGround.FirstFoot)
        {
            if (OwnGround.Sets(Clip) && !Goes())
            {
                Plays(Paces.WalkOut);
                return;
            }
            if (OwnGround.SideOf(Clip) is { } begun && (_up || Lies || (begun == 0 ? -Off : Off) < OwnNumbers.RiddenGoesFrom))
            {
                Plays(CanGo(1) ? OwnGround.Ridden.WalkOff! : Paces.TurnOut[begun]);
                return;
            }
        }
        // One step after the other she stands in between: a clip can't follow itself.
        if (Burns && Clip == OwnGround.Stand && _since < Clip.Fades && !_up && !Lies) return;
        var wakes = Clip == OwnGround.Waits && Fights;
        var wants = _up || Lies || Burns || wakes || Goes() || MathF.Abs(Off) >= OwnNumbers.StepsFrom;
        if (Clip.Loops ? !wakes && Clip.Seam > 0 && _at % Clip.Seam >= seconds : _at < Clip.Seconds && !(wants && OwnGround.Settles(Clip, _at, Brisk))) return;
        var side = Off < 0 ? 0 : 1;
        // Up she goes out of a stride too: waiting until she has stopped takes a rider five seconds.
        if (_up && Clip.Loops && Clip != OwnGround.Lie)
        {
            Go(OwnPart.Crouches);
            Plays(Carries ? OwnGround.RiddenTakesOff : OwnGround.TakesOff);
        }
        else if (Clip == OwnGround.LieIn) Plays(OwnGround.Lie);
        else if (Clip == OwnGround.Lie)
        {
            if (!Lies || _up) Plays(Paces.LieOut);
        }
        else if (OwnGround.Sets(Clip)) Plays(Brisk && !Goes() ? Paces.WalkOut : Paces.Walk);
        else if (OwnGround.Walks(Clip))
        {
            // Her way back onto four feet goes straight on.
            if (!Goes() && MathF.Abs(_turns) < 0.08f) Plays(Paces.WalkOut);
        }
        else if (OwnGround.SideOf(Clip) is { } turned)
        {
            // What the way back onto four feet still turns her.
            var left = turned == 0 ? -Off : Off;
            Plays(Brisk && CanGo(1) ? OwnGround.Ridden.WalkOff! : left > OwnGround.TurnsOut + OwnGround.TurnsHalf / 2 && !_up && !Lies ? Paces.Turn[turned] : Paces.TurnOut[turned]);
        }
        else if (_up)
        {
            Go(OwnPart.Crouches);
            Plays(Carries ? OwnGround.RiddenTakesOff : OwnGround.TakesOff);
        }
        else if (Lies) Plays(OwnGround.LieIn);
        else if (Goes() && MathF.Abs(Off) < TurnsFrom) Plays(Paces.WalkIn);
        else if (Burns && Clip != OwnGround.Stand) Plays(OwnGround.Stand);
        else if (MathF.Abs(Off) >= TurnsFrom && !Burns) Plays(Paces.TurnIn[side]);
        else if (MathF.Abs(Off) >= OwnNumbers.StepsFrom) Plays(Paces.Step[side]);
        else if (Clip != OwnGround.Stand && Clip != OwnGround.Waits || Clip == OwnGround.Waits && Brisk) Plays(OwnGround.Stand);
        else if (Clip == OwnGround.Stand && !Brisk && _at >= OwnNumbers.WaitsAfter) Plays(OwnGround.Waits);
    }

    /// <summary>She walks: it is asked for, and there is a way.</summary>
    private bool Goes() => Walks && !_up && !Lies && !_blocked;

    /// <summary>Metres she goes until she can turn, those of one half of a stride, and those until she stands.</summary>
    private static readonly float s_begins = Ahead(OwnGround.WalkIn), s_walks = DragonTables.Of(OwnGround.Walk.Name)!.Walks.Speed, s_half = s_walks * (float)OwnGround.Walk.Seam, s_ends = Ahead(OwnGround.WalkOut);
    private static float Ahead(DragonClip clip, double? at = null) => DragonTables.At(DragonTables.Of(clip.Name)!.Walked, (at ?? clip.Seconds) * clip.Fast).Ahead;
    /// <summary>And the degrees of one step on the spot.</summary>
    private static readonly float s_step = MathF.Abs(DragonTables.At(DragonTables.Of(OwnGround.Step[1].Name)!.Walked, OwnGround.Step[1].Seconds).Turned);

    /// <summary>Whether she can go where her rider wants to, or round what is in the way there: before her first step, for it takes her seven metres until she stands again, and as she walks.</summary>
    private void Looks(float seconds)
    {
        if (!Walks || _up || Lies || _blow is not null)
        {
            (_blocked, _round, _looksAt, _tries, _gaveUp) = (false, 0, 0, 0, null);
            return;
        }
        var goes = OwnGround.Walks(Clip) || OwnGround.Sets(Clip);
        // A step on the spot, or whatever else she has begun, she ends first.
        if (!goes && !Clip.Loops && _at < Clip.Seconds && !OwnGround.Settles(Clip, _at, Carries) || OwnGround.SideOf(Clip) is not null)
        {
            // And looks as soon as she has: what she has seen before that was from somewhere else, or not looked for at all.
            _looksAt = 0;
            return;
        }
        if ((_looksAt -= seconds) > 0 && (goes || Clip.Loops || _at < Clip.Seconds)) return;
        // After the same metres, however fast she goes.
        _looksAt = OwnNumbers.WalksLooks / Clip.Fast;
        var asked = Faces ?? _yaw;
        if (goes)
        {
            var (straight, left) = OwnGround.Sets(Clip) ? (s_begins - Ahead(Clip, _at), s_half) : (0, s_half * (float)(1 - _at % Clip.Seam / Clip.Seam));
            // She can be stopped only once she goes straight, and has looked by then.
            if (OwnGround.Walks(Clip) && left < s_walks * (OwnNumbers.WalksLooks + 0.1 * Clip.Fast + MathF.Abs(_turns) / 1.6)) left += s_half;
            var found = _walk.Looks(new(_feet, _yaw, _turns, straight * Size), asked, (straight + left + s_ends) * Size, Stand, Size);
            (_blocked, _round, _tries) = (found is null, found ?? _round, 0);
            return;
        }
        // A step to one side was for the way they looked then, not for this one.
        if (_tries > 0 && MathF.Abs(HuntWay.Off(_triedFor, asked)) >= OwnNumbers.StepsFrom) _tries = 0;
        // She turns to it first, by more than a walk can: not if she has just stepped to one side to get past something.
        if (_tries == 0 && MathF.Abs(HuntWay.Off(_yaw, asked)) >= TurnsFrom)
        {
            (_blocked, _round) = (false, 0);
            return;
        }
        // Having given up she stands, and doesn't tread on the spot for ever: until they look somewhere else.
        if (_gaveUp is { } last && MathF.Abs(HuntWay.Off(last, asked)) < OwnNumbers.StepsFrom / 2) return;
        _gaveUp = null;
        var needs = (s_begins + s_half + s_ends) * Size;
        if (_walk.Looks(new(_feet, _yaw, 0, s_begins * Size), asked, needs, Stand, Size, OwnNumbers.WalksFrom) is { } round)
        {
            (_blocked, _round) = (false, round);
            return;
        }
        (_blocked, _round, _triedFor) = (true, 0, asked);
        if (_tries++ < OwnNumbers.WalksTries)
        {
            // A step to one side, or two: what is nearest to the way they look, if she can go straight on from there.
            foreach (var yaw in new[] { _yaw + s_step, _yaw - s_step, _yaw + 2 * s_step, _yaw - 2 * s_step }.OrderBy(yaw => MathF.Abs(HuntWay.Off(asked, yaw))))
            {
                var beside = HuntWay.Off(asked, yaw);
                if (MathF.Abs(beside) > OwnNumbers.WalksBeside || _walk.Looks(new(_feet, yaw, 0, s_begins * Size), yaw, needs, Stand, Size, 0) is null) continue;
                _round = beside;
                return;
            }
            // Or one to where they look: from there it may be another thing.
            if (MathF.Abs(HuntWay.Off(_yaw, asked)) >= OwnNumbers.StepsFrom) return;
        }
        // Nowhere: she stands and looks there.
        (_gaveUp, _tries) = (asked, 0);
    }

    /// <summary>Her feet, by the table of her clip.</summary>
    private void Strides(float seconds)
    {
        var row = DragonTables.Of(Clip.Name);
        _turns = OwnWalk.Bends(_turns, OwnGround.Walks(Clip) && Goes() ? Off : 0, seconds * Clip.Fast);
        Rows();
        (float Ahead, float Right, float Turned) now = default;
        if (Clip.Joins is not null) now = OwnGround.Goes(_row) is var goes ? (goes.Ahead * Clip.Fast, 0, goes.Turned * Clip.Fast) : default;
        else if (row is { Loops: true, Walks: var (speed, turns) } && (speed, turns) != default) now = (speed * Clip.Fast, 0, (OwnGround.Walks(Clip) ? turns * _turns : turns) * Clip.Fast);
        else if (row is { Walked.Count: > 0 })
        {
            // Its way since the last step.
            var (from, to) = (DragonTables.At(row.Walked, Math.Clamp(_at - seconds, 0, Clip.Seconds) * Clip.Fast), DragonTables.At(row.Walked, Math.Min(_at, Clip.Seconds) * Clip.Fast));
            now = ((to.Ahead - from.Ahead) / seconds, (to.Right - from.Right) / seconds, (to.Turned - from.Turned) / seconds);
        }
        // As it fades in on the screen, her feet still go in part as they did before it. So she does, too, and no foot slides.
        var share = Come(Clip.Joins is null ? Clip.Fades : Paced);
        _goes = (float.Lerp(_went.Ahead, now.Ahead, share), float.Lerp(_went.Right, now.Right, share), float.Lerp(_went.Turned, now.Turned, share));
        var level = HuntWay.Level(_yaw + _goes.Turned * seconds / 2);
        _yaw += _goes.Turned * seconds;
        var way = Vector3.Transform(new Vector3(_goes.Right, 0, _goes.Ahead) * Size, level);
        if (Fights && !OwnBeside.CanStep(_feet, _feet + way * seconds, Size, Bystanders)) way = default;
        _feet += way * seconds;
        // The ground a little ahead: following it she would hang behind on a slope, in it on the way up and over it on the way down.
        var there = _feet + way / OwnNumbers.FeetFollow;
        if (_land.Ground(there with { Y = _feet.Y + 3 }) is { } ground && Math.Abs(ground - _feet.Y) < 6) _feet.Y += ((float)ground - _feet.Y) * MathF.Min(1, OwnNumbers.FeetFollow * seconds);
    }

    /// <summary>So much of what she shows now is there, if it takes so many seconds.</summary>
    private float Come(float seconds) => seconds > 0 ? MathF.Min(1, (float)_since / seconds) is var s ? s * s * (3 - 2 * s) : 0 : 1;

    /// <summary>
    /// One step in the row of pictures. A clip that isn't in it leaves the number where it is: the one before may still be fading out. All of a walk's speed lies between the turn on the spot and the walk's own bend to that
    /// side: out of a turn she therefore comes into that bend first, and goes over into another one from there, or she would set off in a third of the time.
    /// </summary>
    private void Rows()
    {
        var side = OwnGround.SideOf(Clip);
        if (!OwnGround.Reads(Clip) && (side is null || Clip.Fast <= 1)) return;
        var to = side is not null ? side == 0 ? -OwnGround.OnTheSpot : OwnGround.OnTheSpot : _rowFrom is { } turned ? MathF.Sign(turned) : _turns;
        if (_rowFrom is { } from)
        {
            var come = Come(Clip.Fades * MathF.Max(1, MathF.Abs(to - from) / OwnGround.OnTheSpot));
            if (side is null) _turns = to;
            if (come >= 1) _rowFrom = null;
            _row = float.Lerp(from, to, come);
        }
        else _row = to;
    }

    /// <summary>With the ground, as far as she can.</summary>
    private void Leans(float seconds)
    {
        if ((_slopeAt -= seconds) <= 0)
        {
            _slopeAt = 0.5;
            var (ahead, side) = (4 * DragonNumbers.MadeAt * Size, 3 * DragonNumbers.MadeAt * Size);
            _slope = new(Rises(new(0, 0, ahead), 2 * ahead), Rises(new(side, 0, 0), 2 * side));
        }
        _leans += (_slope - _leans) * (1 - MathF.Exp(-seconds / OwnNumbers.LeansIn));

        float Rises(Vector3 off, float wide)
        {
            var way = Vector3.Transform(off, HuntWay.Level(_yaw));
            return _land.Ground(_feet + way + Vector3.UnitY * 3) is { } one && _land.Ground(_feet - way + Vector3.UnitY * 3) is { } other
                ? Math.Clamp((float)Math.Atan2(one - other, wide) * 180 / MathF.PI, -OwnNumbers.LeansFar, OwnNumbers.LeansFar) : 0;
        }
    }

    /// <summary>Up, the way she looks or beside that, over whatever stands there; and steeply where there is no such way.</summary>
    private void Rises(Vector3 at)
    {
        var (rises, goesOn, goesUp, fast) = Carries ? (OwnNumbers.RiddenRisesIn, OwnNumbers.RiddenRisesOn, OwnNumbers.RiddenRisesHigh, OwnNumbers.RiddenRisesAt) : (HuntNumbers.RisesIn, HuntNumbers.RisesOn, HuntNumbers.RisesHigh, HuntNumbers.RisesAt);
        foreach (var turned in (ReadOnlySpan<float>)[0, 25, -25, 50, -50, 80, -80, 110, -110])
        {
            var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(_yaw + turned));
            var stands = Solids.Any(s => OwnBox.Of(s, _land.Off, _feet, _yaw + turned) is var box && box.Beside(OwnNumbers.WingsWide * Size - 1) && box.Z + box.Deep > 5 && box.Z - box.Deep < goesOn && box.Top > 1 + 0.75f * MathF.Max(box.Z - box.Deep, 0));
            if (stands || _land.Clear(_feet + Vector3.UnitY * 4 + way * 3, _feet + way * goesOn + Vector3.UnitY * goesUp) == false) continue;
            Flies(way, goesOn, goesUp);
            return;
        }
        Flies(Vector3.Transform(Vector3.UnitZ, HuntWay.Level(_yaw)), OwnNumbers.SteepOn, Carries ? OwnNumbers.RiddenSteepHigh : OwnNumbers.SteepHigh);

        void Flies(Vector3 way, float on, float high)
        {
            _curve = new(at, Vector3.Zero, at + way * on + Vector3.UnitY * high, way * (on < high ? on * 0.55f : fast) + Vector3.UnitY * (on < high ? 11 : 7), (float)rises);
            Go(OwnPart.Rises);
            Plays(Carries ? OwnGround.RiddenRise : OwnGround.Rise);
        }
    }
}
