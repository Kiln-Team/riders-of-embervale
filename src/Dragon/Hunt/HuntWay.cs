// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What a dragon of the hunt is doing with her body.</summary>
internal enum HuntPart
{
    Circles,
    /// <summary>Down from her circle to the net, and from there onto the bait.</summary>
    Falls, Flares,
    Stands,
    /// <summary>Her own feet carry her: a step, a walk, a lunge.</summary>
    Goes,
    /// <summary>One beat of her wings and she comes down somewhere else.</summary>
    Leaps,
    Crouches, Rises,
    /// <summary>In the middle of a fight, from one place in the air to the next; and out of there, hit, down to the ground.</summary>
    Flies, Drops,
    /// <summary>In her rage: straight up out of the ground, as high as she goes.</summary>
    Soars,
    /// <summary>She hangs in the air on her wings; she tips over and falls on somebody; and she strikes, lies in the crater and bursts out of it.</summary>
    Hovers, Tips, Bombs,
    /// <summary>One chain of the players holds her in the air; two tear her down and through the ground; and she lies there, bound (HuntWay.Chains.cs).</summary>
    Leashed, Torn, Bound,
    /// <summary>She is up in the air again and nothing here steers her any more.</summary>
    Away,
}

/// <summary>
/// The way of a dragon that is lured down: round the bait, over the net behind it onto the ground, turning on her feet there, and up again. Places as in <see cref="DragonWay"/>: metres from the
/// bait, X right, Y up, Z ahead, of the point she turns about; on the ground it is her feet that stay where they are. Plain numbers, nothing of the game.
/// </summary>
internal sealed partial class HuntWay
{
    private readonly DragonWay _circle = new(HuntNumbers.Height, HuntNumbers.Radius);
    private readonly Vector3 _ahead;
    private readonly float _ground;
    private readonly HuntFloor? _floor;
    private readonly DragonHold _holds = new();
    private HuntCurve _curve;
    /// <summary>The way she looks when she comes down.</summary>
    private Vector3 _lands;
    private IReadOnlyList<HuntLeg> _legs = [];
    private IReadOnlyList<DragonStride> _walked = [];
    private DragonStride _done;
    /// <summary>How much of a lunge's way she takes; and in a walk that goes on, metres and degrees a second.</summary>
    private float _far = 1, _speed, _rounds;
    private (Vector3 From, Vector3 To, float Yaw, float Turns) _leap;
    private Vector3 _velocity, _feet;
    /// <summary>The velocity her body was sent with in the step before. The game moves a body for <see cref="DragonNumbers.MovesMost"/> in a step at most: where a step is longer she is sent so much faster that she still comes as far.</summary>
    private Vector3 _sent;
    private Quaternion _attitude;
    private float _bank, _nose, _turns;
    /// <summary>How she leans with ground that has been dug under her: nose up and right wing down, degrees. So far at most, and so fast.</summary>
    private float _tips, _rolls;
    private const float LeansMost = 14, LeansAt = 30, LeansOut = 8;
    private double _in;

    /// <param name="ahead">The way she looks when she stands at the bait: away from the net.</param>
    /// <param name="ground">The height of the ground where her feet will stand, from the bait.</param>
    /// <param name="velocity">How she flies now, and <paramref name="attitude"/> how she hangs in the air.</param>
    /// <param name="floor">Where she can go there. Null: nobody has looked, and she stays where she comes down.</param>
    internal HuntWay(Vector3 ahead, float ground, Vector3 velocity, Quaternion attitude, HuntFloor? floor = null)
    {
        (_ahead, _ground, _velocity, _attitude, _floor) = (Vector3.Normalize(ahead with { Y = 0 }), ground, velocity, attitude, floor);
        (_lands, _sent) = (_ahead, velocity);
        _circle.Takes(velocity, attitude);
        _feet = -_ahead * HuntNumbers.StandsBehind + Vector3.UnitY * ground;
        Yaw = YawOf(_ahead);
    }

    internal HuntPart Part { get; private set; } = HuntPart.Circles;
    /// <summary>Seconds since this part began.</summary>
    internal double In => _in;
    internal Vector3 Velocity => _velocity;
    /// <summary>How far she leans now, right wing down, degrees.</summary>
    internal float Bank => _bank;
    /// <summary>The way her nose points on the ground, degrees: 0 is along Z, 90 along X.</summary>
    internal float Yaw { get; private set; }
    /// <summary>Degrees a second she turns on her feet, to the right.</summary>
    internal float Turning => _turns;
    /// <summary>Where her feet stand.</summary>
    internal Vector3 Feet => _feet;
    /// <summary>What she wants to look at while she stands; null: she stays as she is.</summary>
    internal float? Wanted { get; set; }
    /// <summary>Nothing holds her: she turns as fast as her steps go. And she swings into a blow: quicker.</summary>
    internal bool Free { get; set; } = true;
    internal bool Swings { get; set; }
    /// <summary>What her strike asks of her at most, metres a second in a second.</summary>
    internal float Pulls { get; private set; }

    /// <summary>The place she turns about over the net, and where it is when she stands.</summary>
    internal Vector3 Gate => -_ahead * (HuntNumbers.PostsBehind - HuntNumbers.GateAhead) + Vector3.UnitY * (_ground + HuntNumbers.GateHigh);
    internal Vector3 Stand => _feet + Vector3.Transform(DragonNumbers.Turns, Level(Yaw) * Tipped(_tips, _rolls));
    /// <summary>Which leg of her flight she is on; as many as there are: she is at the end of the last one.</summary>
    internal int Leg { get; private set; }
    /// <summary>Degrees a second she walks round, to the right.</summary>
    internal float Rounds => Part == HuntPart.Goes ? _rounds : 0;
    /// <summary>Where a leap comes down.</summary>
    internal Vector3 LeapsTo => _leap.To;
    /// <summary>The leap she is in, or was in last.</summary>
    internal HuntSpring Spring { get; private set; } = HuntClips.Leap;

    /// <summary>She falls onto the bait if a way from here leads there that asks no more of her than this.</summary>
    internal bool TryStrike(Vector3 at, float pulls)
    {
        if (Part != HuntPart.Circles) return false;
        HuntCurve? best = null;
        var over = _ahead * HuntNumbers.GateOn - Vector3.UnitY * HuntNumbers.GateDown;
        for (var lasts = 4f; lasts <= 9; lasts += 0.5f)
        {
            var curve = new HuntCurve(at, _velocity, Gate, over, lasts);
            if (curve.Pulls() > pulls || best is { } one && one.Pulls() <= curve.Pulls() || curve.Fastest() > HuntNumbers.StrikeFastest || !ComesOver(curve)) continue;
            best = curve;
        }
        if (best is not { } takes) return false;
        (_curve, Pulls) = (takes, takes.Pulls());
        Go(HuntPart.Falls);
        return true;
    }

    /// <summary>In over the posts, from behind the net: not from before it with a hook on the spot at the end.</summary>
    private bool ComesOver(HuntCurve curve)
    {
        const int looks = 24;
        var over = false;
        for (var i = 0; i < looks; i++)
        {
            var (here, next) = (curve.At(i * curve.Lasts / looks), curve.At((i + 1) * curve.Lasts / looks));
            if (((next - here) with { Y = 0 }).Length() * looks / curve.Lasts < HuntNumbers.StrikeSlowest) return false;
            over |= Vector3.Dot(here, _ahead) <= -HuntNumbers.PostsBehind;
        }
        return over;
    }

    /// <summary>She gathers herself and flies up, away from the net.</summary>
    internal void TakeOff()
    {
        // Off the chains straight up: there is nothing that holds her down any more.
        Rights();
        if (Part != HuntPart.Stands) return;
        Wanted = null;
        Go(HuntPart.Crouches);
    }

    // ---------------------------------------------------------------------------------------------- the fight that moves

    /// <summary>She goes as her clip does, once: a step round, the first steps of a walk, a lunge.</summary>
    /// <param name="far">So much of its way: a lunge can be longer or shorter than it was drawn.</param>
    /// <param name="from">Seconds of her clip that are over already.</param>
    internal void Goes(IReadOnlyList<DragonStride> walked, float far = 1, double from = 0)
    {
        if (Part is not (HuntPart.Stands or HuntPart.Goes) || walked.Count < 2) return;
        (_walked, _far, _speed, _rounds, Wanted) = (walked, far, 0, 0, null);
        Go(HuntPart.Goes);
        _in = from;
        _done = On(from);
    }

    /// <summary>She walks on and on, <paramref name="speed"/> metres and <paramref name="rounds"/> degrees a second.</summary>
    internal void Walks(float speed, float rounds)
    {
        if (Part is not (HuntPart.Stands or HuntPart.Goes)) return;
        if (_walked.Count > 0 || Part != HuntPart.Goes) Go(HuntPart.Goes);
        (_walked, _speed, _rounds, Wanted) = ([], speed, rounds, null);
    }

    internal void Halts()
    {
        if (Part == HuntPart.Goes || Part == HuntPart.Leaps && _in <= Spring.LeavesGround) Go(HuntPart.Stands);
    }

    /// <summary>Her feet are on the ground, or as good as.</summary>
    internal bool IsOnHerFeet => Part is HuntPart.Stands or HuntPart.Goes || Part == HuntPart.Leaps && _in <= Spring.LeavesGround;
    /// <summary>Seconds until she is at the end of the way through the air she is on.</summary>
    internal double Left => Math.Max(_curve.Lasts - _in, 0);
    /// <summary>And of all that comes after it.</summary>
    internal double LeftOfAll => Left + (Part == HuntPart.Flies ? _legs.Skip(Leg + 1).Sum(static leg => (double)leg.Lasts) : 0);

    /// <summary>She leaps: crouches, and comes down there, looking that way. Again before her feet have left the ground: she has thought better of it.</summary>
    /// <param name="spring">How she goes up. It stays as it is while she only thinks better of it.</param>
    internal void Leaps(Vector3 to, float yaw, HuntSpring? spring = null)
    {
        if (Part is HuntPart.Stands or HuntPart.Goes) Spring = spring ?? HuntClips.Leap;
        else if (Part != HuntPart.Leaps || _in > Spring.LeavesGround) return;
        if (Part != HuntPart.Leaps) Go(HuntPart.Leaps);
        (_leap, Wanted) = ((_feet, to, Yaw, Off(Yaw, yaw)), null);
    }

    /// <summary>From where she is through these places. After the last one she comes down if <see cref="Lands"/> says where, else she flies straight on.</summary>
    internal void Flies(IReadOnlyList<HuntLeg> legs, Vector3 at)
    {
        if (legs.Count == 0 || Part is not (HuntPart.Circles or HuntPart.Rises or HuntPart.Flies or HuntPart.Away or HuntPart.Hovers or HuntPart.Leashed)) return;
        _hung = Part == HuntPart.Hovers;
        _began = (Yaw, _bank, _nose);
        (_legs, Leg, _curve) = (legs, 0, legs[0].From(at, _velocity));
        Go(HuntPart.Flies);
    }

    /// <summary>She is at the end of the last leg.</summary>
    internal bool IsThere => Part == HuntPart.Flies && Leg >= _legs.Count;
    /// <summary>The round she is on. Null: on none, or at its end.</summary>
    private HuntRound? Round => Part == HuntPart.Flies && Leg < _legs.Count ? _legs[Leg].Round : null;
    internal bool IsOnARound => Round is not null;
    /// <summary>She is in the middle of a way through the air: what goes on from here has to begin with <see cref="Pull"/>.</summary>
    internal bool IsOnHerWay => Part == HuntPart.Flies && Leg < _legs.Count;
    /// <summary>What her wings ask of her just now, metres a second in a second. Straight on it is nothing.</summary>
    internal Vector3 Pull => !IsOnHerWay ? Vector3.Zero : Round?.Pull((float)_in) ?? _curve.Pull((float)Math.Min(_in, _curve.Lasts));
    /// <summary>How far that makes her lean, right wing down, degrees.</summary>
    internal float LeansBy => Part == HuntPart.Hovers || (_velocity with { Y = 0 }).Length() < 3 ? 0 : BankOf(Pull, Vector3.Normalize(_velocity with { Y = 0 }));
    /// <summary>Nothing steers her any more: straight on, and away.</summary>
    internal void FliesOn()
    {
        if (Part is HuntPart.Flies or HuntPart.Soars or HuntPart.Leashed) Go(HuntPart.Away);
        if (Part != HuntPart.Hovers) return;
        _curve = Up(_hangs);
        Go(HuntPart.Rises);
    }

    /// <summary>Out of the air onto the ground as when she fell on the bait: open wings, and down on her feet.</summary>
    /// <param name="slopes">Down the slope into her charge (HuntWay.Slope.cs): she has to be where that begins.</param>
    internal void Lands(Vector3 feet, Vector3 looks, Vector3 at, bool slopes = false)
    {
        (_feet, _lands, _hung, _began) = (feet, looks, Part == HuntPart.Hovers, (Yaw, _bank, _nose));
        _curve = slopes ? new(at, _velocity, Down(looks), Vector3.Zero, SlopesIn) : Down(feet, looks, at, _velocity);
        Go(HuntPart.Flares);
        Slopes = slopes;
    }

    /// <summary>The last metres of that: from there, so fast, down to where she stands.</summary>
    internal static HuntCurve Down(Vector3 feet, Vector3 looks, Vector3 at, Vector3 goes) =>
        new(at, goes, feet + Vector3.Transform(DragonNumbers.Turns, Level(YawOf(looks))), looks * 0.5f - Vector3.UnitY * HuntNumbers.LandsDown, HuntNumbers.LandsIn);

    /// <summary>Hit in the air she falls onto that place.</summary>
    internal void Drops(Vector3 feet, float lasts, Vector3 at)
    {
        var flat = _velocity with { Y = 0 };
        (_feet, _lands) = (feet, flat.Length() > 1 ? Vector3.Normalize(flat) : Vector3.Transform(Vector3.UnitZ, Level(Yaw)));
        _curve = new HuntCurve(at, _velocity, Down(_lands), _lands * 2 - Vector3.UnitY * 9, lasts);
        Go(HuntPart.Drops);
    }

    /// <summary>The place she turns about when she stands there and looks that way.</summary>
    private Vector3 Down(Vector3 looks) => _feet + Vector3.Transform(DragonNumbers.Turns, Level(YawOf(looks)));

    /// <summary>One step of <paramref name="seconds"/>.</summary>
    internal DragonOrder Step(float seconds, Vector3 at, float? overGround)
    {
        seconds = Math.Clamp(seconds, 0.001f, (float)(Part is HuntPart.Soars or HuntPart.Tips or HuntPart.Bombs ? RageCourse.Step : HuntNumbers.StepsMost));
        var order = Steps(seconds, at, overGround);
        _sent = order.Velocity * MathF.Max(1, seconds / (float)DragonNumbers.MovesMost);
        return order with { Velocity = _sent };
    }

    private DragonOrder Steps(float seconds, Vector3 at, float? overGround)
    {
        _in += seconds;
        switch (Part)
        {
            case HuntPart.Circles:
            {
                var order = _circle.Step(seconds, at, overGround);
                (_velocity, _attitude, _bank, _nose) = (order.Velocity, order.Attitude, order.Bank, order.Pitch);
                return order;
            }
            case HuntPart.Falls when _in >= _curve.Lasts:
                _curve = new HuntCurve(at, _velocity, Stand, _ahead * 0.5f - Vector3.UnitY * HuntNumbers.LandsDown, HuntNumbers.LandsIn);
                Go(HuntPart.Flares);
                break;
            case HuntPart.Flares or HuntPart.Drops when _in >= _curve.Lasts:
                Go(HuntPart.Stands);
                break;
            case HuntPart.Flies when Leg < _legs.Count && _in >= _curve.Lasts:
                // From where she really is: what she has drifted off is gone with each leg.
                if (++Leg == _legs.Count)
                {
                    if (_legs[^1].Hangs) Hangs(_legs[^1].To);
                    break;
                }
                _curve = _legs[Leg].From(at, _velocity);
                Go(HuntPart.Flies);
                // This step already goes with it.
                _in = seconds;
                break;
            case HuntPart.Crouches when _in >= HuntNumbers.Crouches:
            {
                _curve = Up(at);
                Go(HuntPart.Rises);
                break;
            }
            case HuntPart.Rises when _in >= _curve.Lasts:
                Go(HuntPart.Away);
                break;
            case HuntPart.Soars when _in >= RageCourse.Rises:
            {
                var over = _in - RageCourse.Rises;
                Hangs(Soaring(RageCourse.Rises));
                _in = over;
                break;
            }
            case HuntPart.Tips when _in >= TipsIn:
            {
                var over = _in - TipsIn;
                Go(HuntPart.Bombs);
                _in = over;
                break;
            }
        }
        if (Part is not (HuntPart.Stands or HuntPart.Goes or HuntPart.Leaps or HuntPart.Crouches or HuntPart.Hovers or HuntPart.Bombs or HuntPart.Torn or HuntPart.Bound))
        {
            _holds.Ends();
            (_tips, _rolls) = (0, 0);
        }
        return Part switch
        {
            HuntPart.Flares when Slopes => DownTheSlope(seconds, at),
            HuntPart.Falls or HuntPart.Flares or HuntPart.Rises or HuntPart.Drops => Along(seconds, at),
            HuntPart.Flies when Leg < _legs.Count => Along(seconds, at),
            HuntPart.Away or HuntPart.Flies => new(_velocity, _attitude, _bank, _nose),
            HuntPart.Goes => Carried(seconds, at),
            HuntPart.Leaps => InALeap(seconds, at),
            HuntPart.Hovers => Hovers(seconds, at),
            HuntPart.Soars => Soars(seconds, at),
            HuntPart.Tips => Tips(seconds, at),
            HuntPart.Bombs => Bombs(seconds, at),
            HuntPart.Leashed => Leashed(seconds, at),
            HuntPart.Torn => Falls(seconds, at),
            HuntPart.Bound => LiesBound(seconds, at),
            _ => Stands(seconds, at),
        };
    }

    /// <summary>The way up from where she stands: as near to the way she looks as there is air.</summary>
    private HuntCurve Up(Vector3 at)
    {
        // Never back through the posts.
        var off = Math.Clamp(Off(Yaw, YawOf(_ahead)), -110, 110);
        HuntCurve Way(float yaw)
        {
            var way = Vector3.Transform(Vector3.UnitZ, Level(yaw));
            return new(at, Vector3.Zero, at + way * HuntNumbers.RisesOn + Vector3.UnitY * HuntNumbers.RisesHigh, way * HuntNumbers.RisesAt + Vector3.UnitY * 7, (float)HuntNumbers.RisesIn);
        }
        var first = Way(YawOf(_ahead) - off);
        if (_floor is not { Known: true } floor || (_feet - floor.Middle).Length() < 1 || floor.Clears(first, 1.4f)) return first;
        for (var turn = 20; turn <= 180; turn += 20)
            foreach (var side in (int[])[turn, -turn])
                if (Way(Yaw + side) is var other && floor.Clears(other, 1.4f)) return other;
        return first;
    }

    /// <summary>On her feet, exactly as far as the clip shows.</summary>
    private DragonOrder Carried(float seconds, Vector3 at)
    {
        var (ahead, right, turned) = (_speed * seconds, 0f, _rounds * seconds);
        if (_walked.Count > 0)
        {
            var now = On(_in);
            (ahead, right, turned, _done) = ((now.Ahead - _done.Ahead) * _far, now.Right - _done.Right, now.Turned - _done.Turned, now);
        }
        _feet += Vector3.Transform(new Vector3(right, 0, ahead), Level(Yaw + turned / 2));
        Yaw += turned;
        Sinks(seconds);
        Leans(seconds);
        if (_walked.Count > 0 && _in >= _walked[^1].At) Go(HuntPart.Stands);
        return To(seconds, at);
    }

    private DragonStride On(double seconds)
    {
        var (a, b, share) = DragonTables.Between(_walked, static w => w.At, seconds);
        return new((float)seconds, float.Lerp(a.Ahead, b.Ahead, share), float.Lerp(a.Right, b.Right, share), float.Lerp(a.Turned, b.Turned, share));
    }

    /// <summary>Her feet stay on the ground, whatever that does; into a hole she has dug she comes faster.</summary>
    private void Sinks(float seconds)
    {
        var most = (_floor is { IsDug: true } ? 6 : 3) * seconds;
        if (_floor?.Height(_feet) is { } ground) _feet.Y += Math.Clamp(ground - _feet.Y, -most, most);
    }

    /// <summary>She lies on the ground with all of her, and with her neck and head stretched out on it: as it slopes, so does she, also where nobody has dug.</summary>
    internal bool Sprawls { get; set; }

    /// <summary>She leans with the ground where it has been torn up, and wherever she lies on it: by what is under her ends and her sides.</summary>
    /// <param name="level">Off the ground she hangs level.</param>
    private void Leans(float seconds, bool level = false)
    {
        var (nose, bank) = (0f, 0f);
        if (!level && _floor is { } floor && (Sprawls || floor.IsDug))
        {
            var turn = Level(Yaw);
            float? Under(float right, float ahead) => floor.Height(_feet + Vector3.Transform(new Vector3(right, 0, ahead), turn));
            static float Slope(float rise, float over) => Math.Clamp(MathF.Atan2(rise, over) * 180 / MathF.PI, -LeansMost, LeansMost);
            if (Under(0, 3.5f) is { } front && Under(0, -3.5f) is { } back) nose = Slope(front - back, 7);
            if (Under(-3, 0) is { } left && Under(3, 0) is { } right) bank = Slope(left - right, 6);
        }
        _tips += By(nose - _tips);
        _rolls += By(bank - _rolls);

        // The last few degrees ever slower: stopping dead in it is a jerk of half a metre in the clip of a body three metres high.
        float By(float left) => Math.Clamp(left * MathF.Min(1, LeansOut * seconds), -LeansAt * seconds, LeansAt * seconds);
    }

    private DragonOrder InALeap(float seconds, Vector3 at)
    {
        var (share, up) = Spring.Hop(_in);
        _feet = Vector3.Lerp(_leap.From, _leap.To, share) + Vector3.UnitY * up;
        // She turns in the air, where no foot can slide.
        Yaw = _leap.Yaw + _leap.Turns * DragonFlight.Soft((float)((_in - Spring.LeavesGround) / (Spring.ComesDown - Spring.LeavesGround) / 0.85));
        if (_in >= Spring.ComesDown)
        {
            _feet = _leap.To;
            Go(HuntPart.Stands);
        }
        Leans(seconds, level: true);
        return To(seconds, at);
    }

    /// <summary>What the order before is worth in this step, in metres a second of it.</summary>
    private Vector3 OnItsWay(float seconds) => _sent * MathF.Min(1, (float)DragonNumbers.MovesMost / seconds);

    /// <summary>To where her feet belong now, however fast that is.</summary>
    private DragonOrder To(float seconds, Vector3 at)
    {
        _velocity = _holds.Step(Stand, at, OnItsWay(seconds), seconds, 45);
        return Hangs(seconds, _rolls, _tips);
    }

    /// <summary>Along the curve; what she has drifted off it is made up for within a third of a second.</summary>
    private DragonOrder Along(float seconds, Vector3 at)
    {
        var t = (float)_in;
        var round = Round;
        Vector3 There(float when) => round?.At(when) ?? _curve.At(when);
        var pull = round?.Pull(t) ?? _curve.Pull(t);
        // In the middle of a fight one leg follows another: what is on its way already counts as done there, or each of them would begin with a jerk.
        var misses = There(t) - at - (Part == HuntPart.Flies ? OnItsWay(seconds) * seconds : Vector3.Zero);
        _velocity = (There(t + seconds) - There(t)) / seconds + misses * MathF.Min(3, DragonHold.PullsMost / seconds);
        var flat = _velocity with { Y = 0 };
        var ahead = flat.Length() > 3 ? Vector3.Normalize(flat) : Vector3.Transform(Vector3.UnitZ, Level(Yaw));
        var steep = MathF.Atan2(_velocity.Y, flat.Length()) * 180 / MathF.PI;
        // The wings pull her round, and hold her up.
        var (bank, nose) = (BankOf(pull, ahead), Math.Clamp(steep, -78, 40));
        if (Part == HuntPart.Flares)
        {
            // She throws herself back against the air, and comes down level.
            var share = t / _curve.Lasts;
            // Straight down from where she hung there is no way her nose could go by.
            if (_hung) nose = HangsNose;
            nose = float.Lerp(nose, HuntNumbers.FlareNose, DragonFlight.Soft(share / 0.4f)) * (1 - DragonFlight.Soft((share - 0.6f) / 0.4f));
            bank *= 1 - DragonFlight.Soft(share / 0.4f);
            // And nothing to look along either: she goes round evenly from how she looked there.
            ahead = _hung ? Vector3.Transform(Vector3.UnitZ, Level(_began.Yaw + Off(_began.Yaw, YawOf(_lands)) * DragonFlight.Soft(share / 0.7f))) : Vector3.Normalize(Vector3.Lerp(ahead, _lands, DragonFlight.Soft(share / 0.7f)));
        }
        else if (Part == HuntPart.Drops)
        {
            // Nothing holds her: she falls as she hangs there, and only her feet come under her at last.
            var level = 1 - DragonFlight.Soft(t / _curve.Lasts);
            (nose, bank, ahead) = (Math.Clamp(nose, -30, 20) * level, bank * level, _lands);
        }
        else if (LetsGo || Part == HuntPart.Rises && _hung)
        {
            // Out of the place she hung at: her nose comes down as she gathers way, and she turns no faster than she did there.
            var share = DragonFlight.Soft(t / HangsIn);
            (nose, bank) = (float.Lerp(HangsNose, nose, share), bank * share);
            if (t < HangsIn) ahead = Vector3.Transform(Vector3.UnitZ, Level(Yaw + Math.Clamp(Off(Yaw, YawOf(ahead)), -90 * seconds, 90 * seconds)));
        }
        if (Part == HuntPart.Flies && Leg < _legs.Count && _legs[Leg].Hangs && Left < HangsIn)
        {
            var share = DragonFlight.Soft(1 - (float)Left / HangsIn);
            (nose, bank) = (float.Lerp(nose, HangsNose, share), bank * (1 - share));
        }
        Yaw = YawOf(ahead);
        return Hangs(seconds, bank, nose);
    }

    /// <summary>On her feet, and round on them.</summary>
    private DragonOrder Stands(float seconds, Vector3 at)
    {
        var off = Wanted is { } wanted ? Off(Yaw, wanted) : 0;
        // As fast as she still can stop.
        var (most, up) = Swings ? (HuntNumbers.TurnsInto, 6 * HuntNumbers.TurnsInto) : Free ? (HuntNumbers.TurnsFree, 4 * HuntNumbers.TurnsFree) : (HuntNumbers.TurnsAt, HuntNumbers.TurnsUp);
        var want = Math.Clamp((Swings ? 8 : 3) * off, -most, most);
        _turns += Math.Clamp(want - _turns, -up * seconds, up * seconds);
        Yaw += _turns * seconds;
        // The ground may be taken from under her feet while she stands.
        if (Sprawls || _floor is { IsDug: true })
        {
            Sinks(seconds);
            Leans(seconds);
        }
        _velocity = _holds.Step(Stand, at, OnItsWay(seconds), seconds, 6);
        return Hangs(seconds, _rolls, _tips);
    }

    private DragonOrder Hangs(float seconds, float bank, float nose)
    {
        var want = Level(Yaw) * Tipped(nose, bank);
        var far = Between(_attitude, want);
        var most = HuntNumbers.TurnsMost * seconds;
        _attitude = far <= most ? want : Quaternion.Normalize(Quaternion.Slerp(_attitude, want, MathF.Max(most / far, 0.02f)));
        (_bank, _nose) = (bank, nose);
        return new(_velocity, _attitude, bank, nose);
    }

    private static float BankOf(Vector3 pull, Vector3 ahead) => Math.Clamp(MathF.Atan2(Vector3.Dot(pull, new Vector3(ahead.Z, 0, -ahead.X)), DragonFlight.Gravity) * 180 / MathF.PI, -65, 65);

    // What began on that slope goes on out of it, as long as she stands there.
    private void Go(HuntPart part) => (Part, _in, _turns, Slopes) = (part, 0, 0, Slopes && part == HuntPart.Stands);

    internal static Quaternion Level(float yaw) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * MathF.PI / 180);
    /// <summary>Nose up and right wing down, degrees.</summary>
    internal static Quaternion Tipped(float nose, float bank) => Quaternion.CreateFromAxisAngle(-Vector3.UnitX, nose * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(-Vector3.UnitZ, bank * MathF.PI / 180);
    internal static float YawOf(Vector3 ahead) => MathF.Atan2(ahead.X, ahead.Z) * 180 / MathF.PI;
    /// <summary>Degrees between two attitudes. Not by the cosine: near nought that knows only steps of a few hundredths of a degree, and three metres from where she turns that is a jerk of millimetres.</summary>
    internal static float Between(Quaternion one, Quaternion other) => (other * Quaternion.Conjugate(one)) is var by ? 2 * MathF.Atan2(new Vector3(by.X, by.Y, by.Z).Length(), MathF.Abs(by.W)) * 180 / MathF.PI : 0;
    /// <summary>Degrees from one way to another, to the right, the shorter way round.</summary>
    internal static float Off(float from, float to) => (to - from) % 360 is var off && off > 180 ? off - 360 : off < -180 ? off + 360 : off;
}

/// <summary>One leg of a flight: where it ends, how fast she is there, and how long it takes.</summary>
/// <param name="Hangs">She stays there, on her wings.</param>
/// <param name="Pulls">What already pulls her round as it begins: it goes on from that, and she comes out of it level. Null: it begins as it likes, from straight on.</param>
/// <param name="Round">She doesn't go there straight, but as this goes.</param>
internal readonly record struct HuntLeg(Vector3 To, Vector3 Comes, float Lasts, bool Hangs = false, Vector3? Pulls = null, HuntRound? Round = null)
{
    internal HuntCurve From(Vector3 at, Vector3 goes) => new(at, goes, To, Comes, Lasts, Pulls);
}

/// <summary>A way from one place to another that begins and ends with a speed. What it asks for changes evenly from beginning to end, so the most is at one of them.</summary>
/// <param name="pulls">What already pulls her as it begins. Then it goes on from that and ends straight, and asks for more on the way: <see cref="Eases"/>.</param>
internal readonly struct HuntCurve(Vector3 from, Vector3 goes, Vector3 to, Vector3 comes, float lasts, Vector3? pulls = null)
{
    /// <summary>What it takes for that, at the beginning and at the end.</summary>
    private readonly Vector3 _first = pulls is { } now ? (now * (lasts * lasts) - ((to - from) * 6 - goes * (4 * lasts) - comes * (2 * lasts))) / 2 : default;
    private readonly Vector3 _last = pulls is null ? default : ((to - from) * 6 - goes * (2 * lasts) - comes * (4 * lasts)) / 2;

    internal float Lasts => lasts;

    internal Vector3 At(float t)
    {
        var s = t / lasts;
        var (s2, s3) = (s * s, s * s * s);
        var way = from * (2 * s3 - 3 * s2 + 1) + goes * (lasts * (s3 - 2 * s2 + s)) + to * (3 * s2 - 2 * s3) + comes * (lasts * (s3 - s2));
        return pulls is null ? way : way + _first * (s2 * (1 - s) * (1 - s) * (1 - s)) + _last * (s3 * (1 - s) * (1 - s));
    }

    internal Vector3 Goes(float t)
    {
        var s = t / lasts;
        var (s2, u) = (s * s, 1 - s);
        return ((from - to) * (6 * s2 - 6 * s) + goes * (lasts * (3 * s2 - 4 * s + 1)) + comes * (lasts * (3 * s2 - 2 * s)) + _first * (2 * s * u * u * u - 3 * s2 * u * u) + _last * (3 * s2 * u * u - 2 * s2 * s * u)) / lasts;
    }

    internal Vector3 Pull(float t)
    {
        var s = t / lasts;
        var way = ((from - to) * (12 * s - 6) + goes * (lasts * (6 * s - 4)) + comes * (lasts * (6 * s - 2))) / (lasts * lasts);
        if (pulls is null) return way;
        var (s2, u) = (s * s, 1 - s);
        return way + (_first * (2 * u * u * u - 12 * s * u * u + 6 * s2 * u) + _last * (6 * s * u * u - 12 * s2 * u + 2 * s2 * s)) / (lasts * lasts);
    }

    internal float Pulls() => MathF.Max(Pull(0).Length(), Pull(lasts).Length());

    internal float Fastest()
    {
        var most = 0f;
        for (var i = 0; i < 12; i++) most = MathF.Max(most, (At((i + 1) * lasts / 12) - At(i * lasts / 12)).Length() * 12 / lasts);
        return most;
    }

    /// <summary>All along it she flies as tons do: she neither whirls round nor throws herself from one side to the other, leans no farther than her wings hold her, and never stops in the air.</summary>
    /// <param name="hangs">Only at the end of it she stops, and hangs there on her wings.</param>
    internal bool Eases(float fastest, bool hangs = false)
    {
        const int looks = 24;
        var last = 0f;
        for (var i = 0; i <= looks; i++)
        {
            var (now, pull) = (Goes(i * lasts / looks), Pull(i * lasts / looks));
            var flat = MathF.Sqrt(now.X * now.X + now.Z * now.Z);
            if (hangs && flat < HuntNumbers.EasesSlowest && i >= looks / 2) continue;
            if (flat < HuntNumbers.EasesSlowest || now.Length() > fastest) return false;
            var side = (pull.X * now.Z - pull.Z * now.X) / flat;
            var bank = MathF.Atan2(side, DragonFlight.Gravity) * 180 / MathF.PI;
            if (MathF.Abs(side) / flat * 180 / MathF.PI > HuntNumbers.EasesTurns || MathF.Abs(bank) > HuntNumbers.EasesLeans || i > 0 && MathF.Abs(bank - last) > HuntNumbers.EasesRolls * lasts / looks) return false;
            last = bank;
        }
        return true;
    }

    /// <summary>The quickest way there that goes on from what already pulls her and <see cref="Eases"/> all along. Null: there is none.</summary>
    internal static HuntLeg? Eased(Vector3 from, Vector3 goes, Vector3 pulls, Vector3 to, Vector3 comes, float least, float most, float fastest, bool hangs = false)
    {
        for (var lasts = least; lasts <= most + 0.01f; lasts += 0.4f)
            if (new HuntCurve(from, goes, to, comes, lasts, pulls).Eases(fastest, hangs)) return new(to, comes, lasts, hangs, pulls);
        return null;
    }

    /// <summary>The quickest way there that asks no more of her than that. Where every one does: the gentlest.</summary>
    internal static HuntLeg Quickest(Vector3 from, Vector3 goes, Vector3 to, Vector3 comes, float least, float most, float fastest, float pulls)
    {
        for (var lasts = least; lasts <= most + 0.01f; lasts += 0.4f)
            if (new HuntCurve(from, goes, to, comes, lasts) is var curve && curve.Pulls() <= pulls && curve.Fastest() <= fastest) return new(to, comes, lasts);
        return Gentlest(from, goes, to, comes, least, most, fastest);
    }

    /// <summary>The gentlest way there that is no faster than that.</summary>
    internal static HuntLeg Gentlest(Vector3 from, Vector3 goes, Vector3 to, Vector3 comes, float least, float most, float fastest)
    {
        HuntLeg? best = null;
        var pulls = float.MaxValue;
        for (var lasts = least; lasts <= most + 0.01f; lasts += 0.4f)
        {
            var curve = new HuntCurve(from, goes, to, comes, lasts);
            if (curve.Pulls() >= pulls || curve.Fastest() > fastest) continue;
            (best, pulls) = (new(to, comes, lasts), curve.Pulls());
        }
        return best ?? new(to, comes, most);
    }
}
