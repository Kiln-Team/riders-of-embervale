// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// What an animal does that stabs over its own back at somebody who sits on it (<see cref="StabLife"/>): it stands on its place, holds still while they climb up, pulls its sting out, and stabs as the row of the
/// <see cref="Bucking"/> says. A stab and what its rider does in it begin at one moment of the server's clock, for a tenth of a second decides there; all between two stabs are states of its graph.
/// <see cref="WildRide"/> has the rest: up, the grip, and down again.
/// </summary>
internal sealed class StabRide(ISaddleHost host, HorseBody horse, StabLife life, Bucking bucking) : IUnderRider
{
    /// <summary>Their clips for leaning out of its way, and seconds of one: they are out of it from 0.15 s on, and back in the seat at its end.</summary>
    internal const string LeansLeft = "lean_left", LeansRight = "lean_right";
    internal const double LeanSeconds = 1.0;
    /// <summary>How they sit on it where there is no clip for what it does.</summary>
    internal const string Idles = "idle";

    private bool _holds, _refused;
    /// <summary>The stab it is at, by its number in the row, and what is left of its clip.</summary>
    private IClip? _stab;
    private int _at = -1;
    private double _left;
    /// <summary>For which stab they lean and which way, and seconds since that began; below 0: until it does.</summary>
    private (int At, int Side, double Since)? _leans;
    /// <summary>Which of what it does when it has given up, and since when.</summary>
    private int _act;
    private double _acted;

    public bool Rides { get; private set; }
    public bool Stays => true;
    public double Speed => 0;
    public HorseGait Gait => HorseGait.Standing;
    public BarePose? Pose { get; private set; }
    /// <summary>What can't be seen can't be answered.</summary>
    public bool Lost => _refused || !host.Blows.KeepsTime;
    public bool Rested { get; private set; }
    public double Quiet { get; private set; }

    public void Climbs()
    {
        _holds = true;
        host.Show(horse.Horse, life.Holds.Id);
    }

    public void Starts() => (Rides, _holds) = (true, true);

    public void Ends()
    {
        Rides = false;
        Drops();
        if (_holds) host.FreeReins(horse.Horse);
        _holds = false;
    }

    public void Step(double seconds, RunPart part)
    {
        if (seconds <= 0) return;
        host.HoldStill(horse.Horse);
        _left -= seconds;
        if (_leans is { } leans) _leans = leans with { Since = leans.Since + seconds };
        if (part == RunPart.Runs) Fights();
        else if (part == RunPart.GivesUp) Breathes(seconds);
        // Whoever is struck is off while its tail is still down: it finishes that first.
        else
        {
            // And whoever gets off sits down quietly first.
            Pose = bucking.Phase == BuckPhase.Fell ? null : new(WildPoses.Prefix + Idles, 0, default);
            if (_left <= 0) Stands(life.Waits);
        }
        Quiet = Pose is { Name: WildPoses.Prefix + Idles } ? Quiet + seconds : 0;
    }

    private void Fights()
    {
        if (bucking.Phase == BuckPhase.In)
        {
            var pulls = bucking.Into < life.Pulls.Seconds;
            Stands(pulls ? life.Pulls : life.TearsLoose);
            Pose = Sits(pulls ? life.Pulls : life.TearsLoose, pulls ? -bucking.Into : life.Pulls.Seconds - bucking.Into);
            return;
        }
        if (bucking.Now is not { } stab) return;
        // Its own time: below 0 as long as it is still to come.
        var clock = bucking.Phase == BuckPhase.Throwing ? bucking.Into : -bucking.Left;
        var comes = clock >= -WildNumbers.Ahead;
        if (!comes) Stands(life.Waits);
        else if (_at != bucking.At) Stabs(bucking.At, stab.Kind, clock);
        // The lean of the last one ends in the seat.
        if (_leans is { } old && old.At != bucking.At && (comes || old.Since >= LeanSeconds)) _leans = null;
        // Who presses before it begins leans as it does, or they would be back in the seat too soon.
        if (bucking.Presses is { Side: not 0 and var side } && !(_leans is { } its && its.At == bucking.At && its.Side == side)) _leans = (bucking.At, side, Math.Min(0, clock));
        // The sting has them: whichever way they lean.
        if (bucking.Stood == false) _leans = (bucking.At, bucking.Presses?.Side ?? 0, double.NegativeInfinity);
        var leans = _leans is { Since: >= -WildNumbers.Ahead } lean ? WildPoses.Prefix + (lean.Side < 0 ? LeansLeft : LeansRight) : null;
        Pose = leans is not null && Has(leans) ? new BarePose(leans, -_leans!.Value.Since, default)
            : comes ? Sits(life.Of(stab.Kind), -clock) : Sits(life.Waits, 0);
    }

    private void Stabs(int at, BuckThrow kind, double clock)
    {
        Drops();
        var clip = life.Of(kind);
        (_at, _left) = (at, clip.Seconds - clock);
        _stab = host.Blows.PlayFrom(horse.Horse, clip.Name, -clock);
        if (_stab is not null) return;
        _refused = true;
        host.Warn($"The {horse.Mount.Key} {horse.Horse} can't be seen to stab here, so nobody has to answer it.");
    }

    /// <summary>It does what it does when it has given up, one thing after the other.</summary>
    private void Breathes(double seconds)
    {
        if (_act < life.GivesUp.Count && _acted >= life.GivesUp[_act].Seconds) (_act, _acted) = (_act + 1, 0);
        Rested = _act >= life.GivesUp.Count;
        var act = Rested ? null : life.GivesUp[_act];
        if (act is not null)
        {
            Stands(act);
            Pose = Sits(act, 0);
        }
        _acted += seconds;
    }

    private void Stands(WildAct act)
    {
        Drops();
        host.Show(horse.Horse, act.Id);
    }

    /// <summary>How they sit through it: in the clip of its name, and where there is none quietly.</summary>
    private BarePose Sits(WildAct act, double startsIn)
    {
        var pose = WildPoses.Prefix + act.Name;
        return Has(pose) ? new(pose, startsIn, default) : new(WildPoses.Prefix + Idles, 0, default);
    }

    /// <summary>There is such a clip.</summary>
    private bool Has(string pose) => horse.Mount.Rider.Bare.Contains(pose);

    private void Drops()
    {
        if (_stab is { } clip) SaddleCoordinator.Quietly(clip.Dispose);
        _stab = null;
    }
}
