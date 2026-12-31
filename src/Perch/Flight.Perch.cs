// SPDX-License-Identifier: MIT
using Kiln;
using System.Numerics;
using static WarHorse.WallSense;

namespace WarHorse;

internal sealed partial class Flight
{
    private enum GripStage { Free, Catch, Rest, Spring, Climb, StepOff, Release, Miss }

    private sealed class Perching(Perches how, WallSense sense)
    {
        internal readonly PerchSearch Search = new(how, sense);
        internal GripStage Stage;
        internal PerchGrip Grip;
        internal PerchPath Path;
        internal Quaternion Lean;
        internal double Since, Held, Heading, Check, Unknown, Wait;
        /// <summary>When its talons last shut on nothing, on the clock of the flight.</summary>
        internal double Missed = double.NegativeInfinity;
        internal bool Off, Forward, Again, Circles;
        /// <summary>So many of its feet have taken hold.</summary>
        internal int Holds;
        internal WorldPosition Stand;
        internal AttachmentOffset? Seat;

        internal void Start(GripStage stage) => (Stage, Since, Check, Unknown) = (stage, 0, 0, 0);
    }

    private Perching? _perch;
    internal WallSense? PerchSense { private get; set; }
    internal bool Catching => Up && _perch is { Stage: not GripStage.Free };
    internal bool Perched => Up && _perch is { Stage: GripStage.Rest };
    internal WorldPosition? LipMark => Up && _perch is { Stage: GripStage.Catch } p ? p.Grip.Lip : null;
    internal WorldPosition? CaughtLip => Perched ? _perch!.Grip.Lip : null;

    /// <summary>The rider stands on a shelf too narrow for the animal, and the seat can let go.</summary>
    internal bool OffOnShelf { get; private set; }

    /// <summary>They wanted off, and it has climbed onto the shelf with them: there they get off as anywhere else on the ground.</summary>
    internal bool OffAsOnGround { get; private set; }

    internal bool OffPerch()
    {
        if (!Catching) return false;
        _perch!.Off = true;
        return true;
    }

    partial void CatchLip(RideSnapshot ride, in AirKeys keys, in AirNow now, AirMet? met, double dt, ref bool handled)
    {
        if (dt <= 0 || _was is not { } at) return;
        var how = horse.Mount.Perches!;
        var step = SaddleTick.Moved(dt);
        var next = Add(at, now.Ordered * (float)step);
        if (!Catching)
        {
            if (!keys.Wish.Hovers || !world.Rules.Perching || Part != FlightPart.Flies || _wings.Rolls || _wet ||
                now.Place != AirPlace.Air || _over < how.Tolerance && _water > 0 || met is { Alive: true } or { Flat: true } or { Roof: true } ||
                keys.Lands || keys.LetsGo || keys.Wish.Beats || !double.IsNaN(_gets))
            {
                if (_perch is { } idle)
                {
                    idle.Search.Reset();
                    idle.Wait = 0;
                    if (!keys.Wish.Hovers) idle.Again = false;
                }
                return;
            }
            var looking = _perch ??= new(how, PerchSense ?? new());
            if (looking.Again || how.Miss is { } last && _airborne - looking.Missed < last.Seconds || (looking.Wait -= dt) > 0) return;
            var (sin, cos) = Math.SinCos(Flying.Radians(_heading));
            var found = looking.Search.Find(at, new((float)sin, 0, (float)cos), dt, out var grip);
            if (found == Probe.Later) return;
            if (found == Probe.No || Wet(grip) || PerchPath.Brake(how, grip, next, now.Ordered) is not { } path)
            {
                // No cliff ahead: only an occasional feeler while the brake is held.
                looking.Wait = looking.Search.Sees ? 0 : 0.12;
                return;
            }
            looking.Start(GripStage.Catch);
            looking.Holds = 0;
            (looking.Grip, looking.Path, looking.Lean, looking.Heading) = (grip, path, Picture.Lean == default ? Quaternion.Identity : Picture.Lean, _heading);
            (_askew, _sink, _hangs, _slips) = (0, 0, 0, 0);
            _wings.Take(_heading, 0, 0, 0);
            _show.Take(AirLook.Hover, 0, 0);
            Say($"catches a lip {path.Way.Length():0.0} m away, nose up {grip.Pitch:0} degrees");
        }

        var p = _perch!;
        handled = true;
        p.Off |= keys.Lands || keys.LetsGo;
        if (p.Stage == GripStage.Climb && now.Place == AirPlace.Ground)
        {
            OffAsOnGround = p.Off;
            Down(ride, "on the shelf", 0);
            return;
        }
        if (now.Place is AirPlace.Ground or AirPlace.Falls or AirPlace.Lost)
        {
            _perch = null;
            handled = false;
            return;
        }
        if (p.Stage is GripStage.Catch or GripStage.Rest)
        {
            if (!world.Rules.Perching || met is { Alive: true } or { Roof: true } || _untold > Agrees)
                Release(p, now);
            else if (p.Stage == GripStage.Rest && keys.Wish.Beats && !p.Off)
                p.Start(GripStage.Spring);
            else if (p.Stage == GripStage.Rest && (p.Off || keys.Wish.Forward > Reins.BackPull && !p.Forward))
            {
                var room = p.Search.CanStand(out p.Stand);
                if (room == Probe.Yes && host.WaterOver(p.Stand) <= 0) p.Start(GripStage.Climb);
                else if (room == Probe.No && p.Off && world.CanMoveRiders)
                {
                    // It may be enough shelf for the rider alone. Check it next step, on a fresh ray budget.
                    p.Start(GripStage.StepOff);
                    p.Seat = null;
                }
                else if (room != Probe.Later || (p.Unknown += dt) > Agrees)
                {
                    Refuses(ride, "air/no-room", "no room on this shelf");
                    (p.Off, p.Forward, p.Unknown) = (false, true, 0);
                }
            }
            else if ((p.Check -= dt) <= 0 && p.Since > 0)
            {
                var rock = p.Search.StillThere();
                if (rock == Probe.No || Wet(p.Grip)) Misses(p, now);
                else if (rock == Probe.Later && (p.Unknown += dt) > Agrees) Release(p, now);
                else if (rock == Probe.Yes) (p.Check, p.Unknown) = (0.24, 0);
            }
            if (keys.Wish.Forward <= Reins.BackPull) p.Forward = false;
        }

        Tires(dt, p.Stage == GripStage.Rest ? new AirEffort(0, dt, false) : default);
        var time = p.Since;
        p.Since += step;
        var pose = _show.Move(step);
        var held = AirShow.Of((p.Grip.Pitch, 0));
        var lean = held;
        var clip = how.Hold;
        var way = Vector3.Zero;
        switch (p.Stage)
        {
            case GripStage.Catch:
                var path = p.Path;
                var turn = WarHorse.Wings.Smooth(p.Since / path.Seconds);
                _heading = p.Heading + Handling.Off(p.Grip.Heading, p.Heading) * turn;
                var into = p.Since - path.Seconds + how.Touch;
                lean = Quaternion.Slerp(p.Lean, pose.Lean, (float)turn);
                lean = Quaternion.Slerp(lean, held, (float)WarHorse.Wings.Smooth(into / how.Pitched));
                way = PerchPath.Follow(next, path.At(time), path.At(p.Since), step);
                clip = into < 0 ? pose.State : how.Catch;
                Dusts(p, next, into);
                // Its way ended before that. What is still missing then the rock keeps its thick body off, and so near it holds on all the same.
                var there = next.DistanceTo(p.Grip.Feet) <= 0.9 * how.Tolerance;
                if (into >= how.Set && _untold == 0 && (there || into > how.Set + Agrees && at.DistanceTo(p.Grip.Feet) <= how.Snug))
                {
                    // It got no nearer in all that time: from now on this is its grip, and it springs and climbs from here.
                    if (!there) p.Grip = p.Grip with { Feet = at };
                    p.Start(GripStage.Rest);
                    p.Held = into;
                    _wings.Take(_heading, 0, 0, 0);
                }
                else if (into > how.Set + Agrees) Misses(p, now);
                break;
            case GripStage.StepOff:
            case GripStage.Rest:
                p.Held += step;
                clip = p.Held < how.HoldFrom ? how.Catch : p.Held < how.Fold ? how.Hold : how.Look;
                Dusts(p, next, p.Held);
                if (next.DistanceTo(p.Grip.Feet) > how.Tolerance) Release(p, now);
                else way = PerchPath.Follow(next, p.Grip.Feet, p.Grip.Feet, step);
                break;
            case GripStage.Spring:
                clip = how.Spring;
                var t = (p.Since - how.Release) / (how.Flap - how.Release);
                lean = Quaternion.Slerp(held, pose.Lean, (float)WarHorse.Wings.Smooth(t));
                way = Delta(PerchPath.Spring(how, p.Grip, p.Since), PerchPath.Spring(how, p.Grip, time)) / (float)step;
                if (p.Since >= how.Flap) FliesFree(p, how.Up);
                break;
            case GripStage.Climb:
                clip = how.Climb;
                var share = p.Since / how.Over;
                lean = Quaternion.Slerp(held, Quaternion.Identity, (float)WarHorse.Wings.Smooth(share));
                way = PerchPath.Follow(next, PerchPath.Over(how, p.Grip, p.Stand, time / how.Over), PerchPath.Over(how, p.Grip, p.Stand, share), step);
                if (share >= 1)
                {
                    if (now.Place != AirPlace.Lands && next.DistanceTo(p.Stand) <= how.Tolerance && now.Land == LandNo.None &&
                        p.Search.CanStand(out var still) == Probe.Yes && still.DistanceTo(p.Stand) <= how.Tolerance && host.WaterOver(still) <= 0)
                        _ = host.TouchDown(ride, out _);
                    if (now.Place == AirPlace.Lands) way.Y = -(float)_how.LastSink;
                    if (time > how.Over + Agrees)
                    {
                        if (now.Place == AirPlace.Lands) host.KeepFlying(ride);
                        Refuses(ride, "air/no-room", "couldn't land on the shelf");
                        Release(p, now);
                    }
                }
                break;
            case GripStage.Release:
                var back = (float)WarHorse.Wings.Smooth(p.Since / how.Touch);
                lean = Quaternion.Slerp(p.Lean, pose.Lean, back);
                clip = pose.State;
                way = Vector3.Lerp(p.Path.Velocity, Vector3.Zero, back);
                if (back >= 1) FliesFree(p, 0);
                break;
            case GripStage.Miss:
                var miss = how.Miss!;
                clip = miss.Clip;
                lean = Quaternion.Slerp(p.Lean, pose.Lean, (float)WarHorse.Wings.Smooth(p.Since / how.Touch));
                // It may still come in fast as they reach: then it takes as long to stop as its brake does.
                var stops = Math.Max(miss.LetsGo, 1.5 * p.Path.Velocity.Length() / how.Brake);
                way = p.Path.Velocity * (float)(1 - WarHorse.Wings.Smooth(p.Since / stops)) + (miss.Away(p.Grip, p.Since) - miss.Away(p.Grip, time)) / (float)step +
                    Vector3.UnitY * (float)(miss.Up * WarHorse.Wings.Smooth(miss.Share(p.Since)));
                if (p.Since >= miss.Free) FliesFree(p, miss.Up);
                break;
        }
        Order(ride, way, pose with { State = clip, Lean = lean, Aside = default, Seat = horse.Mount.Rider.Through(clip) ?? pose.Seat }, dt);

        bool Wet(PerchGrip grip) => host.WaterOver(grip.Feet) > 0 || host.WaterOver(grip.At(how.Inset, 0.05f)) > 0 ||
            host.WaterOver(Add(grip.HindAt(how), -grip.In * how.Tolerance)) > 0;
    }

    /// <summary>Upright and away from the wall, however the foot that does it is turned.</summary>
    private void Dusts(Perching p, WorldPosition at, double time)
    {
        var how = horse.Mount.Perches!;
        if (how.Dust is not var (effect, feet) || world is not IStrikeWorld sky || at.DistanceTo(p.Grip.Feet) > how.Snug) return;
        for (; p.Holds < feet.Length && time >= feet[p.Holds]; p.Holds++)
        {
            var side = p.Holds % 2 == 0 ? -1 : 1;
            var rock = p.Holds < 2 ? p.Grip.At(0, 0, side * how.Fore.X) : Add(p.Grip.HindAt(how), p.Grip.Side * (side * how.Hind.X));
            sky.Burst(effect, rock, p.Grip.Heading + 180);
        }
    }

    private void Release(Perching p, in AirNow now)
    {
        p.Start(GripStage.Release);
        (p.Lean, p.Path) = (Picture.Lean, p.Path with { Velocity = now.Ordered });
    }

    /// <summary>There is nothing to hold. If its talons already reached for it, they shut on air and it throws itself back.</summary>
    private void Misses(Perching p, in AirNow now)
    {
        var how = horse.Mount.Perches!;
        var reached = p.Stage == GripStage.Catch && p.Since >= p.Path.Seconds - how.Touch;
        Release(p, now);
        if (!reached || how.Miss is null) return;
        p.Start(GripStage.Miss);
        (p.Missed, p.Circles) = (_airborne, true);
        Say("its talons shut on nothing");
    }

    /// <summary>The rest of that clip, while its rider steers again. A beat or a roll they ask for comes at once, as out of any look.</summary>
    private AirPicture? Circles(double dt)
    {
        if (_perch is not { Circles: true } p || horse.Mount.Perches?.Miss is not { } miss) return null;
        if (Part == FlightPart.Flies && !_wings.Beat && !_wings.BoostBegan && !_wings.Rolls && _airborne - p.Missed < miss.GoesOver)
        {
            var pose = _show.Move(dt);
            return pose with { State = miss.Clip, Seat = horse.Mount.Rider.Through(miss.Clip) ?? pose.Seat };
        }
        p.Circles = false;
        _show.Anew();
        return null;
    }

    private void FliesFree(Perching p, double up)
    {
        p.Start(GripStage.Free);
        (p.Off, p.Forward, p.Again) = (false, false, true);
        _wings.Take(_heading, 0, up, 0);
        _contact.Reset();
        _show.Go(AirLook.Flap);
    }
}
