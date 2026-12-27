// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>
/// Her round over the clearing, when nothing goes from where she is: a heavy turn back to it, and on over its middle. She rolls into the turn and out of it as slowly as tons do, leans no farther than her wings hold her, and
/// never loses her way; so it swings far out. It is flown once in thought, step by step, and then as it was thought. Places as in <see cref="HuntWay"/>.
/// </summary>
internal sealed class HuntRound
{
    private const float Every = 0.05f;
    private readonly float _every = Every;
    private readonly List<(Vector3 At, Vector3 Goes, Vector3 Pulls)> _rows = [];

    /// <summary>One that has been flown in thought already, a row every so many seconds: her swing into the next strip (<see cref="HuntSwing"/>).</summary>
    internal HuntRound(float every, List<(Vector3 At, Vector3 Goes, Vector3 Pulls)> rows) => (_every, _rows) = (every, rows);

    /// <param name="goes">How she flies now, and <paramref name="bank"/> how far she leans already, right wing down.</param>
    /// <param name="yaw">The way she looks: for when she hardly moves yet.</param>
    /// <param name="over">The place she flies over in the end, so high.</param>
    /// <param name="side">The side on which she turns: 1 is to the right.</param>
    /// <param name="fast">So fast she flies in the turn, metres a second.</param>
    internal HuntRound(Vector3 at, Vector3 goes, float yaw, float bank, Vector3 over, int side, float fast = HuntNumbers.TurnSpeed)
    {
        const float most = HuntNumbers.TurnLeans;
        var rolls = 0f;
        var speed = (goes with { Y = 0 }).Length();
        if (speed > 3) yaw = HuntWay.YawOf(goes);
        else goes = Vector3.Transform(new Vector3(0, goes.Y, speed), HuntWay.Level(yaw));
        var climbs = goes.Y;
        var back = false;
        for (var t = 0f; ; t += Every)
        {
            var ahead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
            var (to, right) = ((over - at) with { Y = 0 }, new Vector3(ahead.Z, 0, -ahead.X));
            var passes = back && Vector3.Dot(to, ahead) <= 0;
            // Over the middle too soon: that was no round yet.
            if (passes && t < HuntNumbers.TurnLeast) back = passes = false;
            var off = to.Length() > 1 ? HuntWay.Off(yaw, HuntWay.YawOf(to)) : 0;
            // On the side on which she has begun, even if it is the longer one.
            if (!back && side * off < 0 && MathF.Abs(off) > TurnsBack) off += 360 * side;
            var turns = Turns(bank, speed);
            back |= MathF.Abs(off) < TurnsBack;
            // So far she still turns while she rolls out of it. And close to the middle she doesn't look for it any more.
            var levels = MathF.Abs(bank) / HuntNumbers.TurnRolls + 0.6f;
            var rest = off * turns > 0 ? off - turns * levels * 0.55f : off;
            var wants = speed < HuntNumbers.TurnFrom || back && to.Length() < 30 || t >= HuntNumbers.TurnMost - levels ? 0 : Math.Clamp(rest * 2.2f, -most, most);
            // What she has to work for, and whether she is high enough yet.
            var (faster, higher) = (Math.Clamp((back ? HuntNumbers.StripSpeed : fast) - speed, speed < HuntNumbers.TurnFrom ? 0 : -3 * Every, (speed < HuntNumbers.TurnFrom ? 5 : 3) * Every),
                Math.Clamp(Math.Clamp((over.Y - at.Y) * 0.6f, -6, 6) - climbs, -4 * Every, 4 * Every));
            _rows.Add((at, goes, right * (speed * turns * MathF.PI / 180) + ahead * (faster / Every) + Vector3.UnitY * (higher / Every)));
            if (passes || t >= HuntNumbers.TurnMost - Every / 2) break;
            // She begins to roll softly, and stops softly.
            rolls += Math.Clamp(Math.Clamp((wants - bank) * RollsTo, -HuntNumbers.TurnRolls, HuntNumbers.TurnRolls) - rolls, -HuntNumbers.TurnRollsIn * Every, HuntNumbers.TurnRollsIn * Every);
            bank += rolls * Every;
            speed += faster;
            climbs += higher;
            yaw += (turns + Turns(bank, speed)) / 2 * Every;
            var next = Vector3.Transform(new Vector3(0, climbs, speed), HuntWay.Level(yaw));
            at += (goes + next) / 2 * Every;
            goes = next;
        }
    }

    /// <summary>What is still missing of a lean she makes up for at this rate a second.</summary>
    private const float RollsTo = 1.6f;
    /// <summary>From there on the middle lies ahead of her.</summary>
    private const float TurnsBack = 25;

    /// <summary>Degrees a second she turns when she leans so far: her wings hold her up and pull her round, and nothing else does.</summary>
    private static float Turns(float bank, float speed) => DragonFlight.Gravity * MathF.Tan(bank * MathF.PI / 180) / MathF.Max(speed, 5) * 180 / MathF.PI;

    internal float Lasts => (_rows.Count - 1) * _every;
    /// <summary>Where she is at the end of it, and how she flies there.</summary>
    internal Vector3 To => _rows[^1].At;
    internal Vector3 Goes => _rows[^1].Goes;

    internal Vector3 At(float t)
    {
        if (t >= Lasts) return To + Goes * (t - Lasts);
        var (a, b, on) = Rows(t);
        return new HuntCurve(a.At, a.Goes, b.At, b.Goes, _every).At(on * _every);
    }

    internal Vector3 Pull(float t)
    {
        if (t >= Lasts) return Vector3.Zero;
        var (a, b, on) = Rows(t);
        return Vector3.Lerp(a.Pulls, b.Pulls, on);
    }

    private ((Vector3 At, Vector3 Goes, Vector3 Pulls) A, (Vector3 At, Vector3 Goes, Vector3 Pulls) B, float On) Rows(float t)
    {
        var i = Math.Clamp((int)(t / _every), 0, _rows.Count - 2);
        return (_rows[i], _rows[i + 1], Math.Clamp(t / _every - i, 0, 1));
    }
}
