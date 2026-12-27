// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>The clips only a tamed one shows when she comes down by herself: standing in the air.</summary>
internal static class OwnClips
{
    // The loop comes first: the clip that leads to it names it.
    internal static readonly DragonClip Hover = Of("hover"), HoverIn = Of("hover_in", Hover);

    internal static readonly IReadOnlyList<DragonClip> All = [Hover, HoverIn];

    private static DragonClip Of(string name, DragonClip? ends = null) => DragonTables.Of(name) is { } row
        ? new(name, row.Seconds, row.Loops, row.Seam) { Pushes = row.Pushes, Ends = ends }
        : throw new InvalidOperationException($"{DragonTables.File} has no clip {name}");
}

/// <summary>
/// Which clip a tamed dragon shows. A wild one plans its figures and waits for the right moment of a beat (<see cref="DragonLooks"/>); this one goes by a rider's keys, so what they ask for
/// begins at once, and only what nobody asked for waits for the end of a clip.
/// </summary>
internal sealed partial class OwnLooks(OwnClipSet? clips = null)
{
    private readonly OwnClipSet _clips = clips ?? OwnClipSet.Made;
    internal OwnClipSet Set => _clips;
    private OwnLook? _look;
    private OwnShow? _show;
    /// <summary>Seconds her wings are held out by now, and for how long this time; and those since she last leaned so far that they stay like that.</summary>
    private double _rested, _rests = OwnNumbers.RestsLeast, _level = OwnNumbers.BanksFor;
    /// <summary>So many times she rested between her strokes.</summary>
    private int _soared;
    /// <summary>A key asked for this, and her wings aren't open for it yet; and the seconds in which that still counts.</summary>
    private (OwnLook Look, double Left)? _due;
    private bool _braked;
    private double _whips, _scale, _points, _aimed, _step, _leaves;
    /// <summary>The graph's two numbers as they were shown last.</summary>
    private (double Turn, double Climb) _numbers;
    /// <summary>Seconds since her way isn't that of a plunge any more, while her wings are still shut.</summary>
    private double _shutFor;
    /// <summary>Seconds in which her jaws still shut after the last flame.</summary>
    private double _shuts;
    /// <summary>The next clip goes on as far through as this one is.</summary>
    private bool _goesOn;
    /// <summary>Seconds since her rider lit her fire: a moment later it burns. Null: she has none in her mouth.</summary>
    private double? _breath;
    /// <summary>She holds it back in this clip.</summary>
    private bool _held;
    /// <summary>An active hover gust clip sequence (storm_in then storm_out), finished cleanly before returning to hover.</summary>
    private (DragonClip First, DragonClip? Follow, bool InFollow)? _gust;

    /// <summary>She is beating her wings for a hovering gust.</summary>
    internal bool Gusting => _gust is not null;

    internal void StopGust(bool hovering)
    {
        if (_gust is null) return;
        // Still there: restart the hover loop. Moving away: tip forward as she always does out of hover.
        _gust = null;
        _look = hovering ? null : OwnLook.Hover;
        _show = null;
    }

    /// <summary>Begins a hovering gust clip sequence out of hover.</summary>
    internal bool StartHoverGust()
    {
        if (_gust is not null || _look != OwnLook.Hover || Aims) return false;
        var spec = OwnBlows.Of(OwnBlow.HoverGust);
        _gust = (spec.Clip, spec.Out, false);
        return true;
    }

    internal DragonClip Clip { get; private set; } = DragonClips.Glide;
    /// <summary>Seconds since it began.</summary>
    internal double At { get; private set; }
    /// <summary>Her wings push down hardest in this step.</summary>
    internal bool Pushes { get; private set; }

    /// <summary>Her head is where the fire goes: she burns, or holds it back.</summary>
    internal bool Aims => OwnClipSet.IsFire(Clip);
    /// <summary>Fire leaves her mouth in this picture.</summary>
    internal bool Burns => Aims && _breath >= OwnNumbers.DrawsFor;
    /// <summary>It does, or will in a moment.</summary>
    internal bool Lights => Aims && _breath is not null;
    /// <summary>It gathers in her throat, and her jaws open slowly.</summary>
    internal bool Holds => Aims && _held;

    /// <summary>Her wings are held out.</summary>
    internal bool Rests => _look == OwnLook.Glide;

    /// <summary>Seconds until her wings are open for a stroke that begins now.</summary>
    internal double Opens => _look switch
    {
        OwnLook.Plunge or OwnLook.Fold => OwnNumbers.BurstOpens,
        OwnLook.Dive => OwnNumbers.UnfoldOpens,
        OwnLook.Tuck => At < OwnNumbers.TuckedFrom ? 0 : OwnNumbers.UnfoldOpens,
        OwnLook.Unfold => Math.Max(0, OwnNumbers.UnfoldOpens - At),
        OwnLook.Burst => Math.Max(0, OwnNumbers.BurstOpens - At),
        _ => 0,
    };

    /// <summary>Her fire is over at once: something else than her flight has her now.</summary>
    internal void Shuts() => (_breath, _held, _gust) = (null, false, null);

    /// <summary>And as many more until that stroke presses, because they are at the bottom of a beat in the next step and have to come up first.</summary>
    internal double Late => Opens <= 0 && _show?.IsLow(At + _step) == true ? _clips.LowLate : 0;

    private bool Ended => !Clip.Loops && At >= Clip.Seconds;

    /// <summary>She shows this already, so long since it began.</summary>
    internal void GoesOn(DragonClip clip, double at) => (Clip, At, _look, _show, _due, _breath, _held, _shuts, _gust) = (clip, at, null, null, null, null, false, 0, null);

    /// <param name="held">Seconds for which her rider has held her fire back so far (<see cref="OwnCharge"/>); null: they don't.</param>
    /// <param name="fires">They have lit it, and it isn't over.</param>
    /// <returns>Whether another clip begins in this step.</returns>
    internal bool Step(double seconds, OwnWay way, double? held, bool fires)
    {
        (At, _step, _goesOn) = (At + seconds, seconds, false);
        (_whips, _shuts) = (Math.Max(0, _whips - seconds), Math.Max(0, _shuts - seconds));
        _rested = Rests ? _rested + seconds : 0;
        _level = Math.Abs(way.Leans) > OwnNumbers.BanksFrom ? 0 : _level + seconds;
        Pushes = Clip.Pushes.Any(push => (Clip.Loops ? (At - push) % Clip.Seconds : At - push) is var since && since >= 0 && since < seconds);
        _due = _due is { } due && due.Left > seconds ? due with { Left = due.Left - seconds } : null;
        if (Next(way, held, fires, seconds) is not { } next || next == Clip) return false;
        var through = !_goesOn ? 0 : Clip.Loops ? At % Clip.Seconds / Clip.Seconds : Math.Min(1, At / Clip.Seconds);
        (Clip, At) = (next, through * next.Seconds);
        return true;
    }

    /// <summary>The graph's two numbers for how she turns and climbs. The clips for a rider's hand count them otherwise than a wild one's; between the two they go over as the pictures do.</summary>
    /// <param name="shown">How much of a turn her rider's hand shows (<see cref="OwnLean.Turn"/>).</param>
    /// <param name="aims">While she burns the second one says where her head points the fire (<see cref="OwnHead"/>). Null: she doesn't.</param>
    internal (double Turn, double Climb) Numbers(double seconds, in DragonOrder order, OwnWay way, double shown, double? aims = null)
    {
        _scale = Handling.Toward(_scale, OwnClipSet.IsRidden(Clip) ? 1 : 0, seconds / OwnNumbers.ScalesIn);
        _points = Handling.Toward(_points, aims is null ? 0 : 1, seconds / OwnNumbers.ScalesIn);
        _aimed = aims ?? _aimed;
        var (turn, climb) = (Math.Clamp(order.Bank / DragonClips.FullTurn, -1, 1), Math.Clamp(order.Pitch / DragonClips.FullClimb, -1, 1));
        _leaves = 1;
        if (_scale <= 0) return _numbers = (turn, climb);
        var stands = 1 - Wings.Smooth(way.Speed / OwnNumbers.Stands);
        var steep = double.Lerp(Math.Clamp(way.LiesUp / OwnNumbers.RideClimbAt1, -2, 1), Math.Clamp(way.Lift / OwnNumbers.RideRiseAt1, -1, 1), stands);
        return _numbers = (double.Lerp(turn, shown, _scale), double.Lerp(double.Lerp(climb, steep, _scale), _aimed, Wings.Smooth(_points)));
    }

    /// <summary>
    /// The same two once she goes down by herself: they count as a wild one's from then on, while the clip she was in still plays to its end. They go over from what was shown last, or her neck and tail would jerk.
    /// </summary>
    internal (double Turn, double Climb) Leaves(double seconds, double turn, double climb)
    {
        (_scale, _points, _leaves) = (0, 0, Handling.Toward(_leaves, 0, seconds / OwnNumbers.ScalesIn));
        return (double.Lerp(turn, _numbers.Turn, _leaves), double.Lerp(climb, _numbers.Climb, _leaves));
    }

    /// <summary>She throws herself into a hard turn, and isn't in it yet.</summary>
    internal bool Whipping => _look is OwnLook.WhipLeft or OwnLook.WhipRight && At < (_show?.LoopFrom ?? 0);

    /// <summary>What it is of the clips for a rider's hand, burning or not; null: another one.</summary>
    internal OwnLook? Look => _look;

    /// <summary>So many seconds later than usual this answer to a key comes: at the bottom of a beat her wings have to come up first.</summary>
    internal double Later => _look is { } look && _show?.Presses is { } now && _clips.Of(look)?.Presses is { } own ? Math.Max(0, now.From - own.From) : 0;

    // ------------------------------------------------------------------------------------------------- what comes after this one

    /// <summary>Null: it stays as it is.</summary>
    private DragonClip? Next(OwnWay way, double? held, bool fires, double step)
    {
        if (way.Beat) _due = (OwnLook.Flap, way.Opens + 0.3);
        if (way.BoostBegan) _due = (OwnLook.Surge, way.Opens + 0.3);
        if (!way.Brakes && !way.Hovers) _braked = false;
        if (way.Rolls != 0)
        {
            (_due, _breath, _held, _shuts, _gust) = (null, null, false, 0, null);
            if (!way.RollBegan) return null;
            var look = way.Rolls > 0 ? OwnLook.RollRight : OwnLook.RollLeft;
            if (_clips.Of(look) is not null) return Goes(look);
            (_look, _show) = (null, null);
            return _clips.Roll(way.Rolls).Clip;
        }
        if (_gust is { } gust)
        {
            if (!gust.InFollow)
            {
                if (Clip != gust.First) return gust.First;
                if (At < gust.First.Seconds) return null;
                if (gust.Follow is { } follow)
                {
                    _gust = gust with { InFollow = true };
                    return follow;
                }
                _gust = null;
                return way.Hovers ? Goes(OwnLook.Hover) : Goes(OwnLook.Tip);
            }
            else
            {
                if (At < gust.Follow!.Seconds) return null;
                _gust = null;
                return way.Hovers ? Goes(OwnLook.Hover) : Goes(OwnLook.Tip);
            }
        }
        if (Burning(way, held, fires, step) is { } fire) return fire.Next;
        if (way.Plunges) _shutFor = 0;
        if (way.Dives)
        {
            if (_look is not (OwnLook.Tuck or OwnLook.Dive or OwnLook.Fold or OwnLook.Plunge)) return Goes(OwnLook.Tuck);
            return _look switch
            {
                OwnLook.Tuck => Ended ? Goes(OwnLook.Dive) : null,
                OwnLook.Dive => way.Plunges && _clips.Of(OwnLook.Plunge) is not null ? Goes(OwnLook.Fold, OwnLook.Plunge) : null,
                OwnLook.Fold => Ended ? Goes(OwnLook.Plunge) : null,
                // Who looks up out of it goes past every way in between, and within a moment she is out of the dive altogether: then her wings slam open from where they are, shut.
                _ => way.Plunges || (_shutFor += step) < OwnNumbers.ShutLasts ? null : Goes(OwnLook.Dive),
            };
        }
        if (_look is OwnLook.Plunge or OwnLook.Fold) return Goes(OwnLook.Burst, OwnLook.Unfold);
        if (_look is OwnLook.Dive || _look is OwnLook.Tuck && At >= OwnNumbers.TuckedFrom) return Goes(OwnLook.Unfold);
        if (Opens > 0) return null;
        if (way.Struck > 0 && _clips.Of(OwnLook.Bump) is not null) return Goes(OwnLook.Bump);
        if (way.Hovers) return _look == OwnLook.Hover ? null : _look == OwnLook.Brake ? Ended ? Goes(OwnLook.Hover) : null : Goes(way.Speed < OwnNumbers.Stands / 2 ? OwnLook.Hover : OwnLook.Brake);
        if (_due is { } due)
        {
            _due = null;
            return due.Look == OwnLook.Surge ? Goes(_look is OwnLook.Hover or OwnLook.Brake ? OwnLook.Tip : OwnLook.Surge) : Flap();
        }
        if (way.Brakes && !_braked)
        {
            _braked = true;
            return Goes(OwnLook.Brake);
        }
        // Only slower, and not to a stand: it ends in a slow glide.
        if (_look == OwnLook.Brake && way.Brakes && !Ended) return null;
        var wants = Loops(way);
        // Whatever comes after it, she tips forward first: she hangs too steeply in it to fly on from there.
        if (_look == OwnLook.Hover) return Goes(OwnLook.Tip);
        if (_look is OwnLook.Glide or OwnLook.Beat or OwnLook.Drive or OwnLook.Race && _whips <= 0 && Whips(way) && (way.TurnAsked > 0 ? OwnLook.WhipRight : OwnLook.WhipLeft) is var whip && _clips.Of(whip) is not null)
        {
            _whips = OwnNumbers.WhipWait;
            return Goes(whip);
        }
        if (_look == wants) return null;
        // Into a loop only when her wings are where every loop begins; and with the key held the next beat follows this one, a step later at most.
        if (!Clip.Loops) return At >= (_show?.LoopFrom ?? Clip.Seconds) && !(_look == OwnLook.Flap && way.Beating) && (Ended || !Loaded(way)) ? Goes(wants) : null;
        if (Clip.Seam > 0 && At % Clip.Seam >= step) return null;
        var rests = wants == OwnLook.Glide && way.Works && _level >= OwnNumbers.BanksFor;
        return rests ? Goes(wants) with { Shown = Soars() } : Goes(wants);
    }

    /// <summary>Her wings have slammed open and hold all of her: they stay bent up for as long as they do, and nothing but a key takes her out of that before its end.</summary>
    private bool Loaded(OwnWay way) => _look is OwnLook.Burst or OwnLook.Unfold && way.Holds > OwnNumbers.Loaded;

    /// <summary>Between her strokes she looks about: down to one side, straight on, down to the other, straight on.</summary>
    private string Soars()
    {
        var plain = _clips.Of(OwnLook.Glide)!.Clip.Shown;
        return _clips.Soars.Count > 0 && _soared++ % 2 == 0 ? _clips.Soars[_soared / 2 % _clips.Soars.Count] : plain;
    }

    /// <summary>
    /// What her wings do by themselves. As hard as they can with the boost and up a steep way; stroke after stroke as long as that gains her speed or height; and once she has her speed, a few strokes and then
    /// held out for a while, in turn. A heavy bird doesn't row through the air, and one that leans into a turn doesn't stroke in it.
    /// </summary>
    private OwnLook Loops(OwnWay way)
    {
        if (!way.Works) return OwnLook.Glide;
        if (way.Boosts) return OwnLook.Race;
        if (way.Path > OwnNumbers.ClimbsAt) return OwnLook.Drive;
        if (way.Strives) return OwnLook.Beat;
        if (_level < OwnNumbers.BanksFor) return OwnLook.Glide;
        return _look switch
        {
            // It ends with the last of them: every so many seconds of the loop one is over.
            OwnLook.Beat or OwnLook.Drive or OwnLook.Race => At >= OwnNumbers.StrokesInTurn * Clip.Seam ? OwnLook.Glide : OwnLook.Beat,
            OwnLook.Glide when _rested >= _rests => OwnLook.Beat,
            _ => OwnLook.Glide,
        };
    }

    /// <summary>One is asked for that is a good deal harder than the one she is in.</summary>
    private static bool Whips(OwnWay way)
    {
        var most = Wings.At(OwnNumbers.Turns, way.Speed);
        return way.Rounds > OwnNumbers.WhipsOver && Math.Abs(way.TurnAsked) > 0.7 * most && Math.Abs(way.TurnAsked - way.Turn) > 0.5 * most;
    }

    /// <summary>Without its own clip it is the hard stroke of a wild one.</summary>
    private DragonClip Flap() => Goes(_clips.Of(OwnLook.Flap) is not null ? OwnLook.Flap : OwnLook.Drive);

    /// <summary>This look, or the other one as long as it isn't made; a loop of a wild one where neither is.</summary>
    private DragonClip Goes(OwnLook look, OwnLook? or = null)
    {
        if (_clips.Of(look) is null && or is { } other) look = other;
        if (_clips.Of(look) is not { } show)
        {
            (_look, _show) = (look, null);
            return look switch { OwnLook.Beat => DragonClips.Beat, OwnLook.Plunge => DragonClips.Plunge, _ => DragonClips.Glide };
        }
        // Held out in a turn her wings are as far from where a throw or a roll begins as anywhere in a beat.
        var held = _look is OwnLook.Glide or OwnLook.Dive or OwnLook.Plunge || Clip == DragonClips.Glide || Clip == DragonClips.Dive;
        var leans = look is OwnLook.WhipLeft or OwnLook.WhipRight or OwnLook.RollLeft or OwnLook.RollRight && Math.Abs(_numbers.Turn) > 0.3;
        // Right after itself; at the bottom of a beat, where her wings have to come up first; out of any other place of one; or out of wings that are held still.
        var next = _look == look && show.Again is { } again && Clip.Shown != again ? show.Clip with { Shown = again }
            : show.Low is { } low && _show?.IsLow(At) == true ? low.Clip
            : show.Out is { } high && (!held || leans) ? show.Clip with { Shown = high }
            : show.Clip;
        // Not every time as long as the last time, or it would tick like a clock.
        if (look == OwnLook.Glide) _rests = OwnNumbers.RestsLeast + (_rests - OwnNumbers.RestsLeast + 0.38) % (OwnNumbers.RestsMost - OwnNumbers.RestsLeast);
        (_look, _show) = (look, next.Name == show.Clip.Name ? show : show.Low);
        return next;
    }

    /// <summary>
    /// Her fire, by one rule however she flies: her wings go on as they were, her jaws open slowly while it is held back, it comes a moment after it is lit, and it burns on whatever she does until
    /// there is no more of it. Null: she has nothing to do with fire now.
    /// </summary>
    private (DragonClip? Next, bool Is)? Burning(OwnWay way, double? held, bool fires, double step)
    {
        if (held is { } since) return (Holding(way, since, step), true);
        if (fires) _breath ??= -step;
        if (_breath is { } burns)
        {
            _breath = burns += step;
            if (fires || burns >= OwnNumbers.DrawsFor && burns < OwnNumbers.DrawsFor + OwnNumbers.BurnsLeast) return (!Aims || _held ? Lit(way) : burns < OwnNumbers.DrawsFor ? Draws() : Burning(way, true, burns > OwnNumbers.BreathesAnew, step), true);
            _breath = null;
        }
        if (Aims && _look is { } look)
        {
            if (look == OwnLook.Drive && way.Boosts) _look = look = OwnLook.Race;
            (_shuts, _show, _goesOn) = (OwnNumbers.ShutsJaws, _clips.Of(look), true);
            // Nothing came of it: then her jaws only sink again, and don't clap shut over the last flames.
            (var broken, _held) = (_held, false);
            return (_show!.Clip with { Shown = broken ? OwnClipSet.BrokenOff(_show.On!) : _show.On! }, true);
        }
        // Her jaws shut before her wings do anything else that wasn't asked for with a key.
        return _shuts > 0 && _due is null && !way.Dives && way.Struck <= 0 ? (null, true) : null;
    }

    /// <summary>
    /// While they hold it back. As long as her jaws still open she keeps to the loop she is in, unless a key or her way asks for another one: a new one shows them open at once.
    /// </summary>
    private DragonClip? Holding(OwnWay way, double held, double step)
    {
        _breath = null;
        if (!Holds)
        {
            _held = true;
            return Lit(way);
        }
        if (Burning(way, held >= DragonCharge.Full, false, step) is { } next) return next;
        if (held < DragonCharge.Full || Clip.Shown != OwnClipSet.HeldBack(_show!.On!)) return null;
        // There is no more to come: from here on she trembles.
        _goesOn = true;
        return Clip with { Shown = OwnClipSet.HeldFull(_show.On!) };
    }

    /// <summary>It begins, or comes: the loop she is in goes on, and out of anything else her wings are held out.</summary>
    private DragonClip Lit(OwnWay way)
    {
        var held = Holds;
        if (_breath is not null) _held = false;
        // Out of the same loop held back it is the very clip that is there already.
        if (Aims && _look is { } now)
        {
            var fire = Fire(now, true);
            return held && !_held ? fire with { Shown = OwnClipSet.LetGo(_show!.On!) } : fire;
        }
        return Fire(way.Dives || _look is OwnLook.Dive or OwnLook.Plunge ? OwnLook.Dive : way.Stands || _look == OwnLook.Hover ? OwnLook.Hover : _look is OwnLook.Beat or OwnLook.Drive or OwnLook.Race ? _look.Value : OwnLook.Glide, true);
    }

    /// <summary>The moment until the first flame. What was pressed meanwhile isn't forgotten.</summary>
    private DragonClip? Draws()
    {
        if (_due is { } due) _due = due with { Left = Math.Max(due.Left, OwnNumbers.DrawsFor) };
        return null;
    }

    /// <param name="turns">At the end of a beat another loop may follow that nobody asked for with a key.</param>
    /// <param name="anew">And then the clip in which her fire came out is nearly over: it has to go on from the one that goes round and round.</param>
    private DragonClip? Burning(OwnWay way, bool turns, bool anew, double step)
    {
        var strokes = _due is not null;
        _due = null;
        var wants = way.Dives ? OwnLook.Dive : way.Stands ? OwnLook.Hover : way.Beating && !way.Works ? OwnLook.Beat : OwnClipSet.Burns(Loops(way));
        var seam = Clip.Seam <= 0 || At % Clip.Seam < step;
        if (_look == wants) return anew && seam && Clip.Shown != Clip.Name ? Fire(wants, false) : null;
        // What was asked for with a key, and what her body does already, doesn't wait for the end of a beat, only until her wings aren't at the bottom of one.
        var now = wants == OwnLook.Dive || (strokes || way.Boosts && wants == OwnLook.Drive || wants == OwnLook.Hover || _look == OwnLook.Hover) && _show?.IsLow(At) != true;
        return now || turns && seam ? Fire(wants, false) : null;
    }

    private DragonClip Fire(OwnLook look, bool goesOn)
    {
        (_look, _show, _goesOn) = (OwnClipSet.Burns(look), _clips.Fire(look), goesOn);
        var shown = goesOn ? _show.On! : _show.Clip.Shown;
        return _show.Clip with { Shown = _held ? OwnClipSet.HeldBack(shown) : shown };
    }
}
