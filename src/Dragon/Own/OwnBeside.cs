// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// A tamed dragon fighting beside her owner on the ground (<see cref="OwnPhase.Waits"/>). She stands up when someone hurts her owner or is hit by
/// them within <see cref="Balance.GuardRange"/> (45 m), walks and turns toward them while keeping off her owner, strikes with <see cref="OwnBlows"/>
/// (bite, wing swipe, tail lash, slam) and a short breath about every 12 s when her owner and other players are clear. Against an enemy up on a rock
/// or in a building where she cannot walk, she breathes if she sees it, else stays. By herself she digs nothing, burns no trees and breaks no buildings.
/// When the fight ends she walks back near her owner and lies down again.
/// </summary>
internal sealed class OwnBeside
{
    /// <summary>Seconds between autonomous short breaths, brief telegraph charge, and burst duration.</summary>
    internal const double BreathWait = 12, BreathCharge = 0.45, BreathBurn = 1.4;
    /// <summary>Clearance kept around her owner so she never tramples through them (metres at size 1).</summary>
    internal const float OwnerKeepOff = 5.5f, OwnerCorridor = 4.2f;
    /// <summary>Safety margin around any player for autonomous fire (metres).</summary>
    internal const float PlayerSplashMargin = 2.5f;
    /// <summary>Distance from her owner at which she stops walking back so she lies down neatly beside them.</summary>
    internal const float ReturnStop = 9.5f;
    /// <summary>Height limits beyond which an enemy is considered unreachable on foot (metres at size 1).</summary>
    internal const float HighLimit = 3.5f, LowLimit = -5.0f;
    /// <summary>Distance at which she stops walking to let her stand and strike in melee (metres at size 1).</summary>
    internal const float ApproachStop = 7.5f;
    /// <summary>Maximum distance at which she opens with a slam instead of walking closer first (metres at size 1).</summary>
    internal const float SlamApproachMax = 11f;
    /// <summary>Distance from which she will consider a short breath at an enemy on level ground (metres at size 1).</summary>
    internal const float BreathRangeMax = 52f;
    /// <summary>Seconds blocked or making no progress before treating a target spot as unreachable.</summary>
    private const double StuckTime = 2.5;
    /// <summary>Seconds without progress before calling off a return walk so she never walks into a wall forever.</summary>
    private const double ReturnStuck = 3.0;

    internal const double Harm = 0.5, Heat = 0.15;
    private readonly HashSet<EntityId> _others = [];
    private double _idleFor, _returnFor, _nextBlow, _lookAt;
    private bool _roofed;
    private OwnBlowKind? _lastBlow;
    private double _nextBreath = double.NegativeInfinity;
    private double _breathAt;
    private bool _breathing;
    private Vector3 _breathTarget;

    private bool _unreachable;
    private Vector3? _startedAt;
    private double _stuckFor, _retryAt, _returnStuck;
    private Vector3 _progressAt;

    /// <summary>Current enemy she is fighting beside her owner; none when peaceful.</summary>
    internal EntityId Foe { get; private set; }
    /// <summary>True if <see cref="Foe"/> attacked the owner first (allows retaliating against a tamable animal).</summary>
    internal bool Retaliates { get; private set; }
    /// <summary>Ordered to stay: she stays out of fights until told to follow or mounted.</summary>
    internal bool Stays { get; set; }
    /// <summary>Walking back toward her owner after a fight before lying down.</summary>
    internal bool Returning { get; private set; }

    internal bool IsFighting => !Foe.IsNone;
    internal bool IsBreathing => _breathing;
    internal bool BreathHolds => _breathing && _breathAt < BreathCharge;
    internal bool BreathBurns => _breathing && _breathAt >= BreathCharge && _breathAt < BreathCharge + BreathBurn;
    internal double BreathHeld => BreathHolds ? _breathAt : 0;
    internal Vector3 BreathTarget => _breathTarget;
    internal bool IsUnreachable => _unreachable;
    internal bool IsActive => IsFighting || Returning || _breathing;

    /// <summary>A hit involving her owner was seen while she waits on the ground.</summary>
    internal bool Heard(EntityId foe, bool hurtOwner, bool ownerSneaks, bool defendsOwner, GuardTarget kind, double ownerToFoe, double ownerToDragon)
    {
        if (!defendsOwner || Stays || foe.IsNone || foe == Foe) return false;
        if (Foe.IsNone && ownerSneaks) return false;
        if (!Valid(kind, hurtOwner)) return false;
        if (ownerToFoe > Balance.GuardRange || ownerToDragon > Balance.StrayRange) return false;
        // Stays with her current foe until it dies or leaves range.
        if (!Foe.IsNone)
        {
            if (kind == GuardTarget.Hostile && _others.Count < 16) _others.Add(foe);
            return false;
        }
        (_idleFor, _lookAt, _lastBlow, _startedAt, _retryAt) = (0, 0, null, null, 0);
        (Foe, Retaliates, Returning, _unreachable, _stuckFor) = (foe, hurtOwner, false, false, 0);
        return true;
    }

    internal static bool Valid(GuardTarget kind, bool retaliates) => kind switch
    {
        GuardTarget.Hostile => true,
        GuardTarget.Tamable => retaliates,
        _ => false,
    };

    /// <summary>Ends fighting, returning and autonomous breathing cleanly (mounting, calling again, flying home, stay order, setting off).</summary>
    internal void Stop()
    {
        _others.Clear();
        (Foe, Retaliates, Returning, _breathing, _breathAt, _unreachable, _stuckFor, _returnStuck) = (EntityId.None, false, false, false, 0, false, 0, 0);
    }

    internal HashSet<EntityId> Others => _others;

    internal static bool Reaches(Vector3 feet, Vector3 foe, float size, Func<Vector3, Vector3, bool?> clear) =>
        Math.Abs(foe.Y - feet.Y) <= 2.2f * size &&
        clear(feet + Vector3.UnitY * size, foe + Vector3.UnitY) == true &&
        clear(feet + Vector3.UnitY * 0.4f, foe + Vector3.UnitY * 0.4f) == true;

    internal readonly record struct Context(
        double Seconds,
        double Clock,
        OwnFeet Feet,
        float Size,
        Vector3 Owner,
        Vector3? FoeAt,
        GuardTarget FoeKind,
        IReadOnlyList<Vector3> Players,
        bool HasFire,
        bool DefendsOwner,
        Func<Vector3, Vector3, bool?> Clear,
        Func<OwnBlowKind, bool> BlowReady,
        Func<OwnBlow, Vector3, bool> TryBlow,
        OwnBlow ActiveBlow,
        bool HasWave,
        Action StopBlow);

    /// <summary>Advances one tick of beside-owner combat, returning true while she controls her own feet.</summary>
    internal bool Step(in Context ctx)
    {
        var feet = ctx.Feet;
        var size = MathF.Max(ctx.Size, 0.1f);

        if (!ctx.DefendsOwner || Stays)
        {
            if (IsActive || ctx.ActiveBlow != OwnBlow.None)
            {
                Stop();
                ctx.StopBlow();
            }
            return false;
        }

        // Validate current foe.
        if (IsFighting)
        {
            var ownerToDragon = Vector3.Distance(ctx.Owner, feet.Feet);
            // The idle timeout may expire between the sign and the impact.
            // Finish that attack, but keep checking the foe and owner meanwhile.
            var timedOut = (_idleFor += ctx.Seconds) >= 16 && ctx.ActiveBlow == OwnBlow.None && !ctx.HasWave;
            var valid = ctx.FoeAt is { } pos && Valid(ctx.FoeKind, Retaliates)
                && Vector3.Distance(pos, ctx.Owner) <= Balance.GuardRange
                && ownerToDragon <= Balance.StrayRange && !timedOut;
            if (!valid)
            {
                Stop();
                ctx.StopBlow();
                Returning = ownerToDragon >= OwnNumbers.LiesFor && ownerToDragon <= Balance.StrayRange + 5;
                (_returnStuck, _returnFor, _progressAt) = (0, 0, feet.Feet);
                // A failed stride toward the foe says nothing about the way home.
                // Let OwnFeet clear that route before the turn, which can outlast ReturnStuck.
                if (Returning && feet.Walks)
                {
                    (feet.Walks, feet.Hurries, feet.Faces) = (false, false, HuntWay.YawOf(ctx.Owner - feet.Feet));
                    return true;
                }
            }
        }

        // While a ground blow clip is running, keep her feet planted until canLeave.
        if (ctx.ActiveBlow != OwnBlow.None || feet.IsStriking)
        {
            feet.Fights = true;
            feet.Lies = false;
            feet.Walks = false;
            feet.Hurries = false;
            feet.Faces = null;
            return true;
        }

        // If currently breathing autonomously, keep verifying player safety and duration.
        if (_breathing)
        {
            if (!IsFighting || ctx.FoeAt is not { } targetNow || !ctx.HasFire)
            {
                EndBreath(ctx.Clock);
            }
            else
            {
                _breathTarget = targetNow + Vector3.UnitY * (float)OwnNumbers.FoeHigh;
                var mouth = MouthEstimate(feet, size);
                if (IsPlayerInFire(mouth, _breathTarget, ctx.Players) || ctx.Clear(mouth, _breathTarget) != true)
                {
                    EndBreath(ctx.Clock);
                }
                else
                {
                    _breathAt += ctx.Seconds;
                    if (_breathAt >= BreathCharge + BreathBurn) EndBreath(ctx.Clock);
                    else
                    {
                        feet.Fights = true;
                        feet.Lies = false;
                        feet.Walks = false;
                        feet.Hurries = false;
                        var to = HuntWay.YawOf(targetNow - feet.Feet);
                        var off = MathF.Abs(HuntWay.Off(feet.Yaw, to));
                        feet.Faces = off > OwnNumbers.NeckSide * 0.85f ? to : null;
                        return true;
                    }
                }
            }
        }

        // Active fight against Foe.
        if (IsFighting && ctx.FoeAt is { } foeAt)
        {
            feet.Fights = true;
            feet.Lies = false;
            var toFoe = foeAt - feet.Feet;
            var flat = (float)DragonPrey.Flat(toFoe);
            var wantYaw = HuntWay.YawOf(toFoe);
            var local = OwnBlows.Local(foeAt, feet.Feet, feet.Yaw, size);

            // Wait until she has stood up from lying before walking or striking.
            if (feet.IsLying || feet.GoesToLie || OwnGround.GetsUp(feet.Clip))
            {
                (feet.Walks, feet.Hurries, feet.Faces) = (false, false, null);
                return true;
            }

            // Close to bite on an open road. If she walked out but has no
            // room for another stride, the ground wave can cross a clear gap.
            _startedAt ??= feet.Feet;
            UpdateReachability(ctx, foeAt, size);
            // The walk can already be braking for an obstacle several
            // seconds before the pathfinder exhausts alternative headings.
            var blocked = !_roofed && (feet.NoWay || _unreachable || feet.Walks && OwnGround.Stops(feet.Clip));
            var wave = blocked && MathF.Abs(HuntWay.Off(feet.Yaw, wantYaw)) <= OwnNumbers.StepsFrom &&
                DragonPrey.Flat(feet.Feet - _startedAt.Value) >= 4 * size && OwnBlows.Reaches(OwnBlow.Slam, local);
            var blow = OwnBlow.None;
            if (!feet.Burns && ctx.Clock >= _nextBlow && (flat <= SlamApproachMax * size || wave) &&
                Reaches(feet.Feet, foeAt, size, ctx.Clear))
            {
                var ready = ctx.BlowReady;
                var slam = blocked || flat <= ApproachStop * size || _lastBlow is not null;
                bool Can(OwnBlowKind k) => k != OwnBlowKind.Gust && (k != OwnBlowKind.Slam || slam) && ready(k);
                blow = OwnBlows.PickGround(local, k => k != _lastBlow && Can(k));
                if (blow == OwnBlow.None && _lastBlow is not null)
                    blow = OwnBlows.PickGround(local, Can);
            }
            if (blow != OwnBlow.None)
            {
                if (ctx.TryBlow(blow, foeAt))
                {
                    (_nextBlow, _lastBlow) = (ctx.Clock + 2.5, OwnBlows.Of(blow).Kind);
                    (feet.Walks, feet.Hurries, feet.Faces) = (false, false, null);
                    return true;
                }
                // If only the path from her hands is blocked, keep looking for a way forward.
                if (flat <= SlamApproachMax * size)
                {
                    (feet.Walks, feet.Hurries, feet.Faces) = (false, false, null);
                    return true;
                }
            }

            // A short breath in front of her, if everyone is clear.
            if (ctx.Clock >= _nextBreath && ctx.HasFire && feet.IsReady && flat >= 8 * size && flat <= BreathRangeMax * size)
            {
                var offYaw = MathF.Abs(HuntWay.Off(feet.Yaw, wantYaw));
                if (offYaw <= OwnNumbers.NeckSide)
                {
                    var mouth = MouthEstimate(feet, size);
                    var target = foeAt + Vector3.UnitY * (float)OwnNumbers.FoeHigh;
                    if (ctx.Clear(mouth, target) == true && !IsPlayerInFire(mouth, target, ctx.Players))
                    {
                        (_breathing, _breathAt, _breathTarget) = (true, 0, target);
                        _nextBreath = ctx.Clock + BreathWait;
                        (feet.Walks, feet.Hurries, feet.Faces) = (false, false, null);
                        return true;
                    }
                }
            }

            // If unreachable (rock/building/wall): turn to face it (so she can breathe once clear/ready), else stay put.
            if (_unreachable)
            {
                var offYaw = MathF.Abs(HuntWay.Off(feet.Yaw, wantYaw));
                (feet.Walks, feet.Hurries, feet.Faces) = (false, false, offYaw > OwnNumbers.StepsFrom ? wantYaw : null);
                return true;
            }

            // Walk & turn toward foe, never trampling through her owner.
            if (flat <= ApproachStop * size)
            {
                // Close enough to strike once facing or once blow cooldown finishes: turn to face foe without crowding.
                var offYaw = MathF.Abs(HuntWay.Off(feet.Yaw, wantYaw));
                (feet.Walks, feet.Hurries, feet.Faces) = (false, false, offYaw > OwnNumbers.StepsFrom ? wantYaw : null);
            }
            else
            {
                AvoidOwner(feet.Feet, feet.Yaw, ctx.Owner, foeAt, size, out var walks, out var faces);
                feet.Walks = walks;
                feet.Hurries = walks && flat > 14f * size;
                feet.Faces = faces;
            }
            return true;
        }

        // Returning to her owner after a fight so she can lie down beside them.
        if (Returning)
        {
            var dOwner = (float)DragonPrey.Flat(ctx.Owner - feet.Feet);
            if (dOwner <= ReturnStop || dOwner > Balance.StrayRange + 5 || (_returnFor += ctx.Seconds) > 18)
            {
                Returning = false;
                feet.Fights = false;
                (feet.Walks, feet.Hurries, feet.Faces) = (false, false, null);
                return false;
            }
            if (feet.NoWay || feet.IsWalking && DragonPrey.Flat(feet.Feet - _progressAt) < 0.4)
            {
                _returnStuck += ctx.Seconds;
                if (_returnStuck >= ReturnStuck)
                {
                    Returning = false;
                    feet.Fights = false;
                    (feet.Walks, feet.Hurries, feet.Faces) = (false, false, null);
                    return false;
                }
            }
            else (_returnStuck, _progressAt) = (0, feet.Feet);

            feet.Fights = true;
            feet.Lies = false;
            var wantYaw = HuntWay.YawOf(ctx.Owner - feet.Feet);
            // Stop well before trampling her owner.
            if (dOwner <= OwnerKeepOff * size)
            {
                Returning = false;
                feet.Fights = false;
                (feet.Walks, feet.Hurries, feet.Faces) = (false, false, null);
                return false;
            }
            feet.Walks = true;
            feet.Hurries = dOwner > 18f * size;
            feet.Faces = wantYaw;
            return true;
        }

        feet.Fights = false;
        return false;
    }

    internal void Hit() => _idleFor = 0;

    internal void EndBreath(double clock)
    {
        (_breathing, _breathAt, _nextBreath) = (false, 0, clock + BreathWait);
    }

    private void UpdateReachability(in Context ctx, Vector3 foeAt, float size)
    {
        var feet = ctx.Feet;
        // An unready roof query or a blocked stride is not a permanent
        // property of the enemy. In particular it may stand still throughout.
        if (ctx.Clock >= _lookAt)
        {
            _lookAt = ctx.Clock + 0.3;
            _roofed = ctx.Clear(foeAt + Vector3.UnitY * 1.5f, foeAt + Vector3.UnitY * (OwnNumbers.WalksOver * size + 1.5f)) != true;
        }
        var dy = foeAt.Y - feet.Feet.Y;
        _unreachable = _roofed || dy > HighLimit * size || dy < LowLimit * size || ctx.Clock < _retryAt;
        if (_unreachable || !feet.NoWay && (!feet.IsWalking || DragonPrey.Flat(feet.Feet - _progressAt) >= 0.5))
        {
            (_stuckFor, _progressAt) = (0, feet.Feet);
            return;
        }
        if ((_stuckFor += ctx.Seconds) >= StuckTime)
        {
            // One pause clears the failed heading in OwnFeet.Looks. The
            // normal no-hit timeout still ends an impossible approach.
            (_unreachable, _retryAt, _stuckFor) = (true, ctx.Clock + 1, 0);
        }
    }

    /// <summary>Approximate mouth position when standing/aiming, for safety and line-of-sight checks.</summary>
    internal static Vector3 MouthEstimate(OwnFeet feet, float size)
    {
        var level = HuntWay.Level(feet.Yaw);
        return feet.Feet + Vector3.Transform(new Vector3(0, 4.2f, 5.5f) * size, level);
    }

    /// <summary>
    /// True if any player (her owner or another player) stands inside or dangerously close to the breath jet or its splash zone.
    /// </summary>
    internal static bool IsPlayerInFire(Vector3 mouth, Vector3 target, IReadOnlyList<Vector3> players)
    {
        if (!float.IsFinite(target.Y + mouth.Y)) return true;
        // A jet passing over somebody's head is unsafe too. Project onto the ground.
        var seg = (target - mouth) with { Y = 0 };
        var length = seg.LengthSquared();
        if (!(length > 0.25f)) return true;
        var radius = (float)(OwnNumbers.SplashWide + PlayerSplashMargin);
        for (var i = 0; i < players.Count; i++)
        {
            var off = (players[i] - mouth) with { Y = 0 };
            var on = Math.Clamp(Vector3.Dot(off, seg) / length, 0, 1);
            if ((off - seg * on).LengthSquared() <= radius * radius) return true;
        }
        return false;
    }

    internal static bool CanStep(Vector3 start, Vector3 end, float size, IReadOnlyList<Vector3> players)
    {
        var radius = OwnerKeepOff * size;
        for (var i = 0; i < players.Count; i++)
        {
            var at = players[i];
            var distance = DragonPrey.Flat(end - at);
            if (distance < radius && distance < DragonPrey.Flat(start - at)) return false;
        }
        return true;
    }

    /// <summary>
    /// Decides whether she may walk toward <paramref name="goal"/> without trampling through <paramref name="owner"/>.
    /// Steers cleanly around the owner if there is room, or stops and waits if the owner stands right in front of her feet.
    /// </summary>
    internal static void AvoidOwner(Vector3 feet, float yaw, Vector3 owner, Vector3 goal, float size, out bool walks, out float faces)
    {
        var s = MathF.Max(size, 0.1f);
        var toGoal = goal - feet;
        var dGoal = (float)DragonPrey.Flat(toGoal);
        var wantYaw = HuntWay.YawOf(toGoal);
        var flatOwner = new Vector3(owner.X - feet.X, 0, owner.Z - feet.Z);
        var dOwner = flatOwner.Length();

        var keepOff = OwnerKeepOff * s;
        var corridor = OwnerCorridor * s;
        var ahead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(wantYaw));
        var right = Vector3.Transform(Vector3.UnitX, HuntWay.Level(wantYaw));
        var along = Vector3.Dot(flatOwner, ahead);
        var side = Vector3.Dot(flatOwner, right);

        var blocked = (along > -1.0f * s && along < MathF.Min(dGoal, 14f * s) + keepOff && MathF.Abs(side) < corridor)
            || (dOwner < keepOff && along > 0);
        if (!blocked)
        {
            (walks, faces) = (true, wantYaw);
            return;
        }
        // Owner stands right in front of her feet: stop and wait instead of pushing through them.
        if (dOwner < keepOff && along > 0)
        {
            (walks, faces) = (false, wantYaw);
            return;
        }
        // Try steering wide around the owner on the clearer side.
        var away = side >= 0 ? -1f : 1f;
        foreach (var angle in (ReadOnlySpan<float>)[50f, 70f])
        {
            var steer = wantYaw + away * angle;
            var dir = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(steer));
            var steerRight = Vector3.Transform(Vector3.UnitX, HuntWay.Level(steer));
            var sAlong = Vector3.Dot(flatOwner, dir);
            var sAside = MathF.Abs(Vector3.Dot(flatOwner, steerRight));
            if (sAlong <= 0 || sAside >= corridor)
            {
                (walks, faces) = (true, steer);
                return;
            }
        }
        (walks, faces) = (false, wantYaw);
    }
}
