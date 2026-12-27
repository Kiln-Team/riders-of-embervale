// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// What an animal does that runs with somebody who sits on its bare back (<see cref="RunLife"/>): it goes its round (<see cref="RunWay"/>), throws and leaps as the row of the <see cref="Bucking"/> says, and stops once
/// that is decided. All it shows are states of its graph, like a ridden one's gaits: a body that is told to play a clip stands still. <see cref="WildRide"/> has the rest: up, the grip, and down again.
/// </summary>
internal sealed class RunRide(ISaddleHost host, HorseBody horse, EntityId rider, RunLife run, Bucking bucking) : IUnderRider
{
    /// <summary>Whatever keeps a fall of it or its rider from hurting, while they are on its way.</summary>
    private IDisposable? _falls;
    private readonly HorseLegs _legs = new(horse.Mount);
    private readonly JumpWatch _jump = new();
    private RunWay? _way;
    private RunStep _now;
    /// <summary>Seconds that the body wasn't steered as told.</summary>
    private double _refused;
    private bool _ordered;
    /// <summary>The throws of the row whose leap has been looked at, and set off for.</summary>
    private int _looked = -1, _leapt = -1;
    /// <summary>A leap that is under way: seconds since its take off or since it was told to, whether it is off the ground, how high it goes, how fast along the ground, and seconds in the air.</summary>
    private readonly record struct RunLeap(double Since, bool Off, double High, double Speed, double Seconds);
    private RunLeap? _leap;
    /// <summary>The round over cliffs it was given, and the throw of the row that has become the leap over the next one.</summary>
    private CliffRound? _round;
    private int _cliff = -1;
    private int _climbed;
    /// <summary>The throw it shows, and by which state: it keeps to that one to its end.</summary>
    private (int At, uint State, bool Turning)? _throws;
    /// <summary>Seconds since its gallop began with its first picture; below 0: it does something else. And the throw that has been brought into step with it.</summary>
    private double _gallops = -1;
    private int _inStep = -1;
    /// <summary>What the rider's body does with its gait, and the side it leans to in it.</summary>
    private Legs _gait;
    private int _side;
    /// <summary>Which of what it does when it has given up, and since when.</summary>
    private int _act;
    private double _acted;

    /// <summary>It has set off.</summary>
    public bool Rides { get; private set; }
    public double Speed => _now.Speed;
    public HorseGait Gait => _legs.Gait;
    internal bool Leaps => _leap is not null;
    /// <summary>It found no way to run, or can't be steered here.</summary>
    public bool Lost => _way is { Lost: true } || _refused >= RunNumbers.Refused;
    /// <summary>It has given up, stands, and has got its breath.</summary>
    public bool Rested { get; private set; }
    /// <summary>How its rider sits through what it shows.</summary>
    public BarePose? Pose { get; private set; }

    /// <summary>It goes this round over cliffs. To be said before it sets off, and where it stands on it.</summary>
    internal void Takes(CliffRound round) => _round = round;
    /// <summary>It goes over cliffs: how far it still is to the next one.</summary>
    internal double? ToCliff => _way?.Cliff?.Metres;

    public void Starts()
    {
        Rides = true;
        _falls = host.HushFalls((who, _) => who == horse.Horse || who == rider);
    }

    /// <summary>It is nobody's to steer any more.</summary>
    public void Ends()
    {
        if (!Rides) return;
        Rides = false;
        if (_round is not null) host.Info($"The wild {horse.Mount.Key} {horse.Horse} leapt {_climbed} times at a cliff with {rider}{(_way?.Left is { } left ? $", and left its round: {left}" : "")}.");
        if (_falls is { } falls) SaddleCoordinator.Quietly(falls.Dispose);
        _falls = null;
        host.Bend(horse.Horse, 0);
        host.FreeReins(horse.Horse);
    }

    public void Step(double seconds, RunPart part)
    {
        if (seconds <= 0 || host.TransformOf(horse.Horse) is not { } body) return;
        var (at, y) = (Flat.Of(body.Position), body.Position.Y);
        if (_way is null)
        {
            _way = new RunWay(run, horse.Mount.Reins, body.YawDegrees, Ground);
            if (_round is { } round && host.JumpAvailable) _way.Takes(round);
        }
        var air = _jump.Observe(y, seconds, _ordered, host.InAir(horse.Horse));
        if (part == RunPart.Runs)
        {
            Climbs();
            Gathers(at, y);
            FallsIn(seconds);
        }
        var rise = Flies(seconds, air);
        _now = _leap is { Off: true }
            ? _way.Flies(seconds, _leap.Value.Speed, at)
            : _way.Step(seconds, at, y, part switch { RunPart.GivesUp => run.Brakes, RunPart.Stops => WildNumbers.BrakesAtOnce, _ => null }, _leap is not null && part == RunPart.Runs);
        Tells(seconds, rise);
        Shows(seconds, part, air);
    }

    /// <summary>
    /// A cliff on its way: the place says when it leaps, not the row. So the throw that would still be going on then becomes that leap, early enough for its rider to answer the sign; and a leap that is to come anyway
    /// waits for a cliff that is near.
    /// </summary>
    private void Climbs()
    {
        if (_way!.Cliff is not { } cliff)
        {
            // It has left that round: the leap that was to go over the cliff is an ordinary one again.
            if (_cliff != bucking.At || bucking.Phase != BuckPhase.Gathered) return;
            (_cliff, _looked) = (-1, -1);
            bucking.Leaps(bucking.Left, run.LeapSeconds);
            return;
        }
        var comes = cliff.Seconds - RunNumbers.LeapsOff;
        if (_leap is null && cliff.Metres <= _way.Speed * RunNumbers.LeapsOff && _way.Speed >= horse.Mount.Reins.Walk)
        {
            _leap = new(0, false, cliff.Leap.High, cliff.Leap.Speed, cliff.Leap.Seconds);
            _climbed++;
            return;
        }
        if (_leap is not null || bucking is not { Phase: BuckPhase.Gathered, Now: { } next }) return;
        var (leaps, late) = (next.Kind == BuckThrow.Leap, bucking.Left + next.Seconds);
        if (_cliff == bucking.At || comes <= late + (bucking.Sign is null ? bucking.Answer : 0) || leaps && comes <= bucking.Left + CliffNumbers.WaitsFor)
        {
            _cliff = bucking.At;
            bucking.Leaps(comes, RunNumbers.LeapsOff + cliff.Leap.Seconds);
        }
    }

    /// <summary>It looks whether it can leap when a leap comes, and throws instead where it can't; and sets off once the leap begins.</summary>
    private void Gathers(Flat at, double y)
    {
        if (bucking.Now is not { Kind: BuckThrow.Leap } || _cliff == bucking.At) return;
        if (bucking.Phase == BuckPhase.Gathered && _looked != bucking.At)
        {
            _looked = bucking.At;
            if (!CanLeap(at, y, bucking.Left)) bucking.Instead();
        }
        else if (bucking.Phase == BuckPhase.Throwing && _leapt != bucking.At)
        {
            _leapt = bucking.At;
            // Something may have come in its way meanwhile: it runs on then.
            if (CanLeap(at, y, 0)) _leap = Own;
        }
    }

    /// <summary>A throw begins in the picture its gallop begins with: after a leap, or as it has only just come up to its pace, it goes on to the end of the stride first.</summary>
    private void FallsIn(double seconds)
    {
        if (_inStep == bucking.At || bucking is not { Phase: BuckPhase.Gathered, Now.Kind: BuckThrow.Left or BuckThrow.Right } || _gallops < 0 || _now.Speed < run.Speed * RunNumbers.AtItsPace) return;
        _inStep = bucking.At;
        var strides = (_gallops + seconds + bucking.Left) / run.Stride;
        // What is off by less than a step of the server is in step.
        if (Math.Abs(strides - Math.Round(strides)) * run.Stride > seconds) bucking.Waits((Math.Ceiling(strides) - strides) * run.Stride);
    }

    /// <summary>The leap it makes on even ground.</summary>
    private RunLeap Own => 2 * Math.Sqrt(2 * run.High / Leaping.Gravity) is var seconds ? new(0, false, run.High, run.Far / seconds, seconds) : default;

    /// <param name="until">Seconds until the leap begins; it runs on for that long.</param>
    private bool CanLeap(Flat at, double y, double until) =>
        host.JumpAvailable && _way!.Speed >= horse.Mount.Reins.Walk && _way.Leaps(at, y, _way.Speed * (until + RunNumbers.LeapsOff), run.Far);

    /// <summary>Its leap: told to jump until it is off the ground, then carried up as high as its own leap goes.</summary>
    /// <returns>Metres a second up for this step; null: as the game lets it.</returns>
    private double? Flies(double seconds, JumpWatch.Moment air)
    {
        if (_leap is not { } leap) return null;
        if (!leap.Off)
        {
            if (_jump.Airborne) leap = leap with { Since = 0, Off = true };
            else if (leap.Since > Reins.HopWaits + JumpWatch.TakeOffSeconds)
            {
                // It doesn't get off the ground here: no way for it over cliffs.
                _leap = null;
                _way!.Leaves("it didn't get off the ground");
                return null;
            }
        }
        else if (air == JumpWatch.Moment.Landed || leap.Since > leap.Seconds + JumpWatch.TakeOffSeconds)
        {
            _leap = null;
            return null;
        }
        var up = Math.Sqrt(2 * Leaping.Gravity * leap.High) - Leaping.Gravity * leap.Since + Leaping.Gravity * seconds / 2;
        _leap = leap with { Since = leap.Since + seconds };
        return leap.Off && up > 0 ? up : null;
    }

    private void Tells(double seconds, double? rise)
    {
        var radians = _now.Yaw * Math.PI / 180;
        Vector2 ahead = new((float)Math.Sin(radians), (float)Math.Cos(radians));
        var (jump, flies) = (_leap is { Off: false }, _leap is { Off: true });
        _ordered = jump;
        // One that stands, and doesn't turn either, is held: nobody else's keys move it.
        if (_now.Speed <= 0 && Math.Abs(_now.Turn) < 1 && !jump && !flies) host.HoldStill(horse.Horse);
        else if (host.Drive(horse, new HandlingOrder(_now.Speed > 0 ? ahead : default, ahead, _now.Speed, jump, flies, Rise: rise))) _refused = 0;
        else
        {
            // This Kiln would steer it by its rider's keys: it stands instead.
            host.HoldStill(horse.Horse);
            if (_refused < RunNumbers.Refused && (_refused += seconds) >= RunNumbers.Refused)
                host.Warn($"The wild {horse.Mount.Key} {horse.Horse} can't be steered here, so it runs no round with anybody.");
        }
    }

    /// <summary>The state of its graph for this step, and how its rider sits through it.</summary>
    private void Shows(double seconds, RunPart part, JumpWatch.Moment air)
    {
        var legs = _legs.Step(new LegsStep(seconds, _now.Speed, _now.Turn, air, _jump.Airborne, 0, _now.Bend));
        var bends = _now.Bend <= -HorseLegs.LooksFrom ? -1 : _now.Bend >= HorseLegs.LooksFrom ? 1 : 0;
        if (legs != _gait) (_gait, _side) = (legs, bends);
        var gallops = _gallops;
        _gallops = -1;
        host.Bend(horse.Horse, _now.Bend);
        // What their keys lean to shows over the lean into the turn.
        int? keys = Math.Abs(bucking.Lean.X) > RunNumbers.LeansShow ? Math.Sign(bucking.Lean.X) : null;
        var (looks, side, turning) = (RunPoses.Of(legs), keys ?? _side, false);
        if (_leap is { } leap) looks = Springs(leap);
        else if (part == RunPart.Runs && bucking is { Phase: BuckPhase.Throwing, Now: { Kind: BuckThrow.Left or BuckThrow.Right } thrown })
        {
            var left = thrown.Kind == BuckThrow.Left;
            if (_throws?.At != bucking.At)
                _throws = (bucking.At, (bends < 0 ? left ? run.ThrowsLeftTurning : run.ThrowsRightTurning : left ? run.ThrowsLeft : run.ThrowsRight).Id, bends < 0);
            host.Show(horse.Horse, _throws.Value.State);
            (looks, side, turning) = (left ? RunLooks.ThrowsLeft : RunLooks.ThrowsRight, keys ?? 0, _throws.Value.Turning);
        }
        else if (part == RunPart.GivesUp && _now.Speed <= 0) looks = Breathes(seconds);
        else
        {
            host.Show(horse.Horse, legs);
            if (legs is Legs.Gallop or Legs.GallopOff) _gallops = gallops < 0 ? 0 : gallops + seconds;
        }
        Pose = new BarePose(RunPoses.Of(horse.Mount.Rider, looks, side, turning), 0, bucking.Lean);
    }

    /// <summary>The clips of its great leap, where it has some.</summary>
    private RunLooks Springs(RunLeap leap)
    {
        var (springs, flies) = (horse.Mount.Leaps?.Springs, horse.Mount.Leaps?.Flies);
        if (leap.Off && flies is not null && leap.Since >= (springs?.Seconds ?? 0)) host.Show(horse.Horse, flies.State);
        else if (springs is not null)
        {
            host.Show(horse.Horse, springs.State);
            return RunLooks.Springs;
        }
        else host.Show(horse.Horse, Legs.Leap);
        return RunLooks.Flies;
    }

    /// <summary>It does what it does when it has given up, one thing after the other.</summary>
    private RunLooks Breathes(double seconds)
    {
        if (_act < run.GivesUp.Count && _acted >= run.GivesUp[_act].Seconds) (_act, _acted) = (_act + 1, 0);
        if (_act >= run.GivesUp.Count)
        {
            Rested = true;
            host.Show(horse.Horse, Legs.Stand);
        }
        else
        {
            host.Show(horse.Horse, run.GivesUp[_act].Id);
            _acted += seconds;
        }
        return RunLooks.Stands;
    }

    /// <summary>Whether it gets from one place straight on to another: ground not too far up or down, no deep water, nothing solid in between.</summary>
    private Probe Ground(Flat from, double y, Flat to, out double there)
    {
        there = y;
        var up = Math.Max(RunNumbers.Bumps, WildNumbers.StepUp * from.To(to) / WildNumbers.Stride);
        var (found, ground) = host.Ground(new(to.X, y + up, to.Z), 2 * up);
        if (found != Probe.Yes) return found;
        if (ground.Y - y > up) return Probe.No;
        if (host.Depth(ground) is { } deep ? deep > WildNumbers.Wades : host.DeepWater(ground)) return Probe.No;
        there = ground.Y;
        return host.Clear(new(from.X, y + RunNumbers.Chest, from.Z), new(to.X, ground.Y + RunNumbers.Chest, to.Z));
    }
}
