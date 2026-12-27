// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// How an animal stands, turns and goes while it is at a game of its own (<see cref="IWildPlay"/>), for one mind to say in every step what its body does. It knows where it wants to go and what it shows; what is in
/// the way, and how a body gets faster, is that of every wild animal (<see cref="WildWalk"/>).
/// </summary>
/// <param name="walk">How it walks; another one after each time somebody was on it.</param>
/// <param name="height">Metres over the ground of its middle: at that height nothing may stand in its way.</param>
internal sealed class PlayWalk(WildMind mind, Func<WildWalk> walk, IPlayGround host, double height)
{
    /// <summary>How far it looks ahead while it goes with a clip of its own.</summary>
    internal const double Ahead = 2;
    private static readonly double[] s_detours = [0, 35, -35, 70, -70, 110, -110, 150, -150], s_onOneSide = [0, 35, 70, 110, 150, -35, -70, -110, -150];

    /// <summary>Seconds it goes on as it went while the game can't say what is ahead: it has seen farther than that.</summary>
    private const double GoesOnFor = 0.25;

    private double _from, _wentFor;
    private WildAct? _goes;
    /// <summary>The way it goes with a clip of its own, aside from the straight one, and the seconds since the game last said it is free.</summary>
    private (double Aside, double Since)? _creeps;

    /// <summary>Trees and stones it only feels: the game's look ahead goes through them. A way on which something holds it is shut to it, and whatever lies within so many degrees of that, until it is so many metres from there. And after so many seconds it feels that it doesn't get on.</summary>
    private const double Shuts = 75, ShutsWithin = 1.5, FeelsFor = 0.6;
    private readonly List<double> _shut = [];
    private Flat _shutAt;
    /// <summary>Where it was as it was last looked at whether it gets on, and the seconds it was told to since.</summary>
    private (Flat At, double For)? _gets;
    /// <summary>The way it was told to go in the step before, in degrees; null: it stood.</summary>
    private double? _told;
    /// <summary>The side on which it goes round what is in its way, 1 for its right; 0: none yet. It keeps to that one, and didn't get anywhere while it took the nearer one anew in every step.</summary>
    private int _side;
    private Flat _sideAt;

    /// <summary>The way it faces, in degrees: to be told first in every step.</summary>
    internal double Yaw { get; private set; }
    /// <summary>There was no way to where it was told to go last, or it is there.</summary>
    internal bool Lost => mind.Goal is null;
    /// <summary>It is on its way round something, with a clip of its own.</summary>
    internal bool Rounds => _creeps is { Aside: not 0 };
    /// <summary>It moves or turns.</summary>
    internal bool Busy => walk().Busy;

    internal void Begins(double yaw) => (Yaw, mind.Yaw) = (yaw, yaw);

    /// <summary>It stands and shows this.</summary>
    internal WildStep Still(WildAct act)
    {
        Rests();
        return new(Yaw, Yaw, 0, act.Id, 0);
    }

    /// <summary>It turns to a place where it stands, and shows this.</summary>
    internal WildStep Turned(double seconds, WorldPosition at, Flat to, WildAct act)
    {
        Rests();
        var yaw = Turn(seconds, Flat.Of(at).Toward(to));
        return new(yaw, yaw, 0, act.Id, 0);
    }

    /// <summary>The way it faces after this step if it turns to there.</summary>
    internal double Turn(double seconds, double to) => Handling.Off(Yaw + Handling.Toward(0, Handling.Off(to, Yaw), mind.Life.Turns * seconds), 0);

    /// <summary>It does what takes it somewhere: its place goes as the clip's does (<see cref="PlaceWay"/>). Without such a way it stands.</summary>
    /// <param name="since">Seconds since it began with it, this step among them.</param>
    /// <param name="skips">It is only the end of the longer clip of that name, from so many seconds on.</param>
    internal WildStep Goes(double seconds, WildAct act, double since, (string Clip, double From) skips = default)
    {
        if (!mind.Mount.Ways.TryGetValue(skips.Clip ?? act.Name, out var way)) return Still(act);
        walk().Waits();
        if (_goes != act || since < _wentFor) _from = Yaw;
        (_goes, _wentFor) = (act, since);
        var ((right0, ahead0, _), (right, ahead, turned)) = (way.At(skips.From + since - seconds), way.At(skips.From + since));
        (right, ahead) = (right - right0, ahead - ahead0);
        var yaw = Handling.Off(_from + turned, 0);
        var length = Math.Sqrt(right * right + ahead * ahead);
        return new(yaw, length > 1e-9 ? Handling.Off(_from + Math.Atan2(right, ahead) * 180 / Math.PI, 0) : yaw, seconds > 0 ? length / seconds : 0, act.Id, 0);
    }

    /// <summary>What it did last ended at a run (<see cref="PlaceWay.Leaves"/>): it goes on at that.</summary>
    internal void RunsOn()
    {
        if (_goes is { } act && mind.Mount.Ways.TryGetValue(act.Name, out var way)) walk().Leaves(way.Leaves);
    }

    private double _awayYaw;
    private Flat? _awayTo;

    /// <summary>It is to run off this way from now on (<see cref="RunsOff"/>).</summary>
    internal void Leaves(double yaw) => (_awayYaw, _awayTo) = (yaw, null);

    /// <summary>It runs off at a gallop: the way it was told to, along what is in that way, and where there is no way on another one.</summary>
    /// <param name="far">Metres it looks for its way at a time.</param>
    internal WildStep RunsOff(double seconds, WorldPosition at, double far, bool fine)
    {
        var here = Flat.Of(at);
        if (_awayTo is not { } goal || here.To(goal) <= WildNumbers.ArrivedWithin * 4) goal = here.Along(_awayYaw, far);
        var step = Walks(seconds, at, goal, WildPace.Gallop, fine, away: true);
        if (mind.Goal is not { } to) (_awayYaw, _awayTo) = (_awayYaw + 90, null);
        else (_awayYaw, _awayTo) = (to == goal ? _awayYaw : here.Toward(to), to);
        return step;
    }

    /// <summary>At one of its gaits, as any wild animal goes.</summary>
    /// <param name="away">It wants to get away, not to that place.</param>
    /// <param name="rushes">Flat out: metres a second it gallops where its way is straight.</param>
    internal WildStep Walks(double seconds, WorldPosition at, Flat goal, WildPace pace, bool fine, bool away = false, double? rushes = null)
    {
        (_goes, _creeps) = (null, null);
        mind.Do(WildMood.Held, 0, goal, pace);
        (mind.Away, mind.Rushes) = (away, rushes);
        // It goes for them, not round them.
        (mind.Bends, mind.Yields) = (0, false);
        var far = WildNumbers.Stride + Math.Max(0, walk().Pace - mind.Mount.Reins.Walk) * WildNumbers.LooksOn;
        return walk().Next(seconds, Flat.Of(at), Yaw, mind, yaw => Free(at, yaw, far), fine);
    }

    /// <summary>Metres a second it goes by at one of its gaits.</summary>
    internal double Pace => walk().Pace;
    /// <inheritdoc cref="WildWalk.Springs"/>
    internal (RunningLeap.Spring Spring, double In)? Springs(double seconds, IReadOnlyList<RunningLeap.Spring> from) => walk().Springs(seconds, from);

    /// <summary>It comes out of a run (<see cref="WildWalk.Stops"/>). Null: it is out of it.</summary>
    internal WildStep? Stops(double seconds) => walk().Stops(seconds);

    /// <summary>It turns to a place on its feet, with the steps of a turn.</summary>
    /// <param name="from">Only once it is so many degrees aside; then until it has it before it. Whoever waits for it to stand straighter than that says so, or waits for ever.</param>
    internal WildStep Faces(double seconds, WorldPosition at, Flat to, bool fine, double from = WildNumbers.LooksAside)
    {
        (_goes, _creeps) = (null, null);
        mind.Do(WildMood.Held, 0, faces: to, from: from);
        (mind.Bends, mind.Yields) = (0, false);
        return walk().Next(seconds, Flat.Of(at), Yaw, mind, static _ => Probe.Yes, fine);
    }

    /// <summary>Towards a place with a clip of its own, round what is in its way. Null: it can't go on now.</summary>
    /// <param name="speed">Metres a second that clip is made for.</param>
    internal WildStep? Creeps(double seconds, WorldPosition at, Flat goal, WildAct act, double speed)
    {
        var here = Flat.Of(at);
        var (wants, went) = (here.Toward(goal), _creeps);
        Feels(seconds, here, speed);
        foreach (var one in _side == 0 ? s_detours : s_onOneSide)
        {
            var aside = _side == 0 ? one : _side * one;
            if (_shut.Exists(shut => Math.Abs(Handling.Off(wants + aside, shut)) < Shuts)) continue;
            // Once it goes round something the straight way has to be free a little farther, or it turned to and fro along it.
            var found = Free(at, wants + aside, aside == 0 && went is { Aside: not 0 } ? Ahead * 1.5 : Ahead);
            if (found == Probe.No) continue;
            // Else it stood still for that one step.
            if (found == Probe.Later) return went is { } on && on.Since + seconds <= GoesOnFor ? On(on.Aside, on.Since + seconds) : null;
            return On(aside, 0);
        }
        return null;

        WildStep On(double aside, double since)
        {
            Rests();
            _creeps = (aside, since);
            if (aside != 0) (_side, _sideAt) = (Math.Sign(aside), here);
            else if (_sideAt.To(here) > 2 * WildNumbers.Stride) _side = 0;
            var yaw = Turn(seconds, wants + aside);
            _told = Math.Abs(Handling.Off(wants + aside, yaw)) < 45 ? wants + aside : null;
            return new(yaw, yaw, _told is null ? 0 : speed, act.Id, 0);
        }
    }

    /// <summary>It tries round the other side of what is in its way.</summary>
    internal void Others()
    {
        // It may have tried all around it by now. A new attempt has to be able to move.
        _shut.Clear();
        (_side, _told, _gets) = (-_side, null, null);
    }

    /// <summary>Whether it gets on as it was told. Over a while: something that holds it lets it tremble.</summary>
    private void Feels(double seconds, Flat here, double speed)
    {
        if (_shut.Count > 0 && _shutAt.To(here) > ShutsWithin) _shut.Clear();
        var (from, told) = _gets ?? (here, 0);
        if (_told is not { } way) return;
        (_told, _gets) = (null, (from, told += SaddleTick.Moved(seconds)));
        if (told < FeelsFor) return;
        _gets = null;
        if (from.To(here) >= speed * WildNumbers.StuckBelow * told) return;
        if (_shut.Count == 0) _shutAt = here;
        _shut.Add(way);
    }

    /// <summary>Whether it gets on in this direction for so many metres.</summary>
    internal Probe Free(WorldPosition at, double yaw, double far) => Free(host, at, yaw, far, height, mind.Life.Waters is not null).Found;

    /// <summary>Whether an animal gets on from there in this direction for so many metres, and the ground it comes to.</summary>
    /// <param name="wades">Water doesn't stop it.</param>
    /// <param name="climbs">Metres up or down for every metre on.</param>
    internal static (Probe Found, WorldPosition To) Free(IPlayGround host, WorldPosition at, double yaw, double far, double height, bool wades, double climbs = WildNumbers.StepUp / WildNumbers.Stride)
    {
        var up = climbs * far;
        var to = Flat.Of(at).Along(yaw, far);
        var (found, ground) = host.Ground(new(to.X, at.Y + up, to.Z), 2 * up);
        if (found == Probe.Yes) found = !wades && host.Water(ground) ? Probe.No : host.Clear(at with { Y = at.Y + height }, ground with { Y = ground.Y + height });
        return (found, ground);
    }

    /// <summary>Nothing of a walk is left: it does something else.</summary>
    internal void Rests()
    {
        walk().Waits();
        (_goes, _creeps) = (null, null);
    }
}
