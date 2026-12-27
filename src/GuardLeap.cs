// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Clips and arc for a leap without a rider. A body slam uses the ordinary jump and landing states.</summary>
internal sealed record GuardJump(KeyMove Move, double Ahead, double Low, double High, double Gather, LeapClip? Gathers,
    LeapClip? Springs, LeapClip? Flies, LeapClip? LandsSoft, LeapClip? LandsHard, double HardFrom, bool BodySlam)
{
    internal static GuardJump From(Leaps l, KeyMove move) => new(move, l.Ahead, l.Low, l.High, 0.18, l.Gathers,
        l.Springs, l.Flies, l.LandsSoft, l.LandsHard, l.HardFrom, false);

    internal static GuardJump Slam(MountPart part, MountPart file)
    {
        double Positive(string name) => part.Number(name) is > 0 and var n ? n : throw part.Wrong(name, "must be positive");
        var up = LeapClip.Read(part, "up", file);
        var down = LeapClip.Read(part, "down", file);
        var push = part.Whole("push");
        if (push is < 0 or > 255) throw part.Wrong("push", "must be 0 to 255");
        var height = Positive("height");
        var gather = Positive("gather");
        if (gather >= up.Seconds) throw part.Wrong("gather", "must end before takeoff");
        var blow = new Blow(HorseBlow.Move, new("", 0), 0, 0, Positive("radius"), Positive("again"),
            Positive("strength"), HitReaction.Heavy, (byte)push, double.PositiveInfinity);
        return new(new("slam", 0, blow, 1.6, 0), Positive("ahead"), height, height, gather, up, up, null, down, down, 0, true);
    }
}

/// <summary>
/// A great leap (<see cref="Leaps"/>) at an enemy for an animal that fights beside its owner without a rider, ending with its <see cref="Mount.LeapMove"/>.
/// It gathers itself while turning to the enemy, springs along an arc that tracks a moving enemy in the air, and reports how far it came down on touchdown.
/// Nothing here knows the game.
/// </summary>
internal sealed class GuardLeap(GuardJump how, double jumpGift = 1)
{
    private const double GatherMax = 0.45, FaceWithin = 18;
    private const double WaitAir = Reins.HopWaits + JumpWatch.TakeOffSeconds, Late = 0.5;
    private const double GatherTurns = 360, AirTurns = 300, Settled = 0.08, Quickest = 15, LandHold = 0.25;

    private enum Part { None, Gather, Off, Air, Land }
    private Part _part;
    private double _since, _went, _takes, _up, _speed, _yaw, _top;
    private WorldPosition _spot;
    private Vector2 _runs;
    private LeapClip? _landClip;

    internal bool Busy => _part != Part.None;

    /// <summary>What the animal's body shows during this leap; 0 for none.</summary>
    internal uint Look => _part switch
    {
        Part.Gather or Part.Off => how.Gathers?.State ?? 0,
        Part.Air => how.Springs is { } up && _since < up.Seconds - (how.BodySlam ? how.Gather : 0) ? up.State : how.Flies?.State ?? HorseClips.IdOf(Legs.Fall),
        Part.Land => _landClip?.State ?? 0,
        _ => 0,
    };

    /// <summary>What the body is told in this step.</summary>
    internal HandlingOrder Order { get; private set; }

    internal void Begin(in RideStep step, WorldPosition target)
    {
        (_part, _since, _went, _yaw, _spot, _runs, _top, _landClip) = (Part.Gather, 0, 0, step.YawDegrees, target, default, step.At.Y, null);
        Faces(step, _spot, GatherTurns);
        Tells(jump: false, standing: true);
    }

    /// <summary>One step of the leap. Sets <paramref name="landed"/> to metres fallen on the step it touches down.</summary>
    /// <returns>Whether the leap is still running.</returns>
    internal bool Tick(in RideStep step, WorldPosition? target, out double? landed)
    {
        landed = null;
        if (!Busy) return false;
        var moves = SaddleTick.Moved(step.Seconds);
        (_since, _went) = (_since + step.Seconds, _went + moves);
        Sees(moves, target);
        if (step.Gait == HorseGait.Swimming) return Drop();
        var airborne = step.Gait == HorseGait.Airborne;
        switch (_part)
        {
            case Part.Gather:
                if (airborne) return Drop();
                var off = Faces(step, _spot, GatherTurns);
                if (_since >= how.Gather && (Math.Abs(off) <= FaceWithin || _since >= GatherMax))
                {
                    Aims(step);
                    (_part, _since, _went) = (Part.Off, 0, 0);
                    Tells(jump: true);
                    return true;
                }
                Tells(jump: false, standing: true);
                return true;
            case Part.Off:
                if (airborne)
                {
                    (_part, _since, _went, _top) = (Part.Air, 0, 0, step.At.Y);
                    Aims(step);
                    Tells(jump: false, moves, airborne: true);
                    return true;
                }
                if (_went > WaitAir) return Drop();
                Tells(jump: false, standing: true);
                return true;
            case Part.Air:
                _top = Math.Max(_top, step.At.Y);
                if (!airborne)
                {
                    var fallen = Math.Max(0, _top - step.At.Y);
                    landed = fallen;
                    _landClip = fallen >= how.HardFrom ? how.LandsHard ?? how.LandsSoft : how.LandsSoft ?? how.LandsHard;
                    (_part, _since, _went) = (Part.Land, 0, 0);
                    Tells(jump: false, standing: true);
                    return true;
                }
                if (_went > _takes + Late) return Drop();
                Chases(step);
                Tells(jump: false, moves, airborne: true);
                return true;
            case Part.Land:
                if (airborne || _since >= (how.BodySlam ? _landClip!.Seconds : Math.Min(LandHold, _landClip?.Seconds ?? LandHold))) return Drop();
                Tells(jump: false, standing: true);
                return true;
            default:
                return Drop();
        }
    }

    internal bool Drop()
    {
        (_part, _landClip, Order) = (Part.None, null, default);
        return false;
    }

    private void Sees(double seconds, WorldPosition? target)
    {
        if (target is not { } at || seconds <= 0) return;
        Vector2 went = new((float)((at.X - _spot.X) / seconds), (float)((at.Z - _spot.Z) / seconds));
        (_runs, _spot) = (went.Length() <= Quickest ? went : default, at);
    }

    private WorldPosition In(double seconds) => _spot with { X = _spot.X + _runs.X * seconds, Z = _spot.Z + _runs.Y * seconds };

    private void Aims(in RideStep step)
    {
        var flat = Pouncing.Flat(step.At, _spot);
        var share = how.Ahead > 0 ? Math.Clamp(flat / how.Ahead, 0, 1) : 0;
        var height = Math.Clamp((how.Low + (how.High - how.Low) * share * 0.45) * Math.Clamp(jumpGift, 0.8, 1.3), how.Low, how.High);
        _up = Math.Sqrt(2 * Leaping.Gravity * height);
        var dy = Math.Clamp(_spot.Y - step.At.Y, -Pouncing.Steepest, Pouncing.Steepest);
        var disc = Math.Max(0, _up * _up - 2 * Leaping.Gravity * dy);
        _takes = Math.Clamp((_up + Math.Sqrt(disc)) / Leaping.Gravity, 0.4, 1.3);
        var there = In(_takes);
        _speed = Math.Min(Way(step.At, there) / _takes, how.Ahead);
        Faces(step, there, AirTurns);
    }

    private void Chases(in RideStep step)
    {
        var left = _takes - _went;
        var there = In(Math.Max(0, left));
        Faces(step, there, AirTurns);
        if (left > Settled) _speed = Math.Min(Way(step.At, there) / left, how.Ahead);
    }

    private double Way(WorldPosition from, WorldPosition to) => Math.Max(0, Pouncing.Flat(from, to) - how.Move.Blow.Ahead);

    private double Faces(in RideStep step, WorldPosition at, double rate)
    {
        if (Pouncing.Flat(step.At, at) < 0.25) return 0;
        var off = Math.IEEERemainder(Math.Atan2(at.X - step.At.X, at.Z - step.At.Z) * 180 / Math.PI - _yaw, 360);
        _yaw += Math.Clamp(off, -rate * step.Seconds, rate * step.Seconds);
        return off;
    }

    private void Tells(bool jump, double seconds = 0, bool airborne = false, bool standing = false)
    {
        var yaw = _yaw * Math.PI / 180;
        Vector2 ahead = new((float)Math.Sin(yaw), (float)Math.Cos(yaw));
        var speed = standing ? 0 : _speed;
        var up = _up - Leaping.Gravity * _went + Leaping.Gravity * seconds / 2;
        Order = new HandlingOrder(speed > 0 ? ahead : default, ahead, speed, jump, airborne, Rise: airborne && _part == Part.Air && up > 0 ? up : null);
    }
}
