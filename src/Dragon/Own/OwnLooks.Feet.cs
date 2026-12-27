// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>Her fire as she stands or walks: the same as in the air, over the clip her feet are in (<see cref="OwnFeet"/>), which goes on under it.</summary>
internal sealed partial class OwnLooks
{
    /// <summary>What her fire lies over, from the key on until her feet go on to another clip after it. Null: she shows what her feet do.</summary>
    private OwnShow? _over;
    /// <summary>It is lit already, and she shows it as soon as her feet have gone over into their clip.</summary>
    private bool _late;

    /// <summary>Her jaws are still shutting after it.</summary>
    internal bool Shutting => _shuts > 0;

    /// <summary>What she shows in this step, and whether it begins in it.</summary>
    /// <param name="feet">The clip her feet are in, and <paramref name="began"/>: since this step.</param>
    /// <param name="held">Seconds for which her rider has held her fire back so far; null: they don't. And <paramref name="fires"/>: they have lit it, and it isn't over.</param>
    internal (DragonClip Clip, bool Began) OnFeet(double seconds, DragonClip feet, bool began, double? held, bool fires)
    {
        (At, _step, Pushes, _shuts) = (began ? 0 : At + seconds, seconds, false, Math.Max(0, _shuts - seconds));
        if (_clips.OnFeet(feet) is not { } show)
        {
            Shuts();
            return Own();
        }
        // What goes on in the middle of a clip has no fade of its own, and would cut off the one her feet are still in: it waits for that.
        var waits = !began && Aims && At < Clip.Fades;
        if (held is { } since)
        {
            (_breath, _late) = (null, false);
            // Her feet have gone on to another clip: that one shows her jaws open at once.
            if (_held && Aims) return began ? Shows(OwnClipSet.HeldBack(show.Clip.Shown)) : since >= DragonCharge.Full && Clip.Shown == OwnClipSet.HeldBack(show.On!) ? Shows(OwnClipSet.HeldFull(show.On!)) : (Clip, false);
            if (waits) return (Clip, false);
            _held = true;
            // In the very step in which she sets off or walks on there is nothing yet that could go on.
            return Shows(OwnClipSet.HeldBack(began && feet != OwnGround.Stand ? show.Clip.Shown : show.On!));
        }
        if (fires) _breath ??= -seconds;
        if (_breath is { } burns)
        {
            _breath = burns += seconds;
            if (fires || burns >= OwnNumbers.DrawsFor && burns < OwnNumbers.DrawsFor + OwnNumbers.BurnsLeast)
            {
                var (lets, anew) = (_held || _late || !Aims, burns > OwnNumbers.BreathesAnew && Clip.Shown == OwnClipSet.LetGo(show.On!) && Clip.Loops);
                (_held, _late) = (false, waits && lets);
                if (waits) return (Clip, false);
                return began ? Shows(show.Clip.Shown) : lets ? Shows(OwnClipSet.LetGo(show.On!)) : anew ? Shows(OwnClipSet.Anew(show.On!)) : (Clip, false);
            }
            _breath = null;
        }
        if (Aims)
        {
            if (waits) return (Clip, false);
            (_shuts, var broken, _held, _late) = (OwnNumbers.ShutsJaws, _held, false, false);
            // The next step has begun already: it can't go on in one that is over.
            if (began && feet != OwnGround.Stand) return Own();
            var rests = OwnClipSet.Rests(show.On!);
            return Shows(broken ? OwnClipSet.BrokenOff(rests) : rests);
        }
        return _over is null || began ? Own() : (Clip, false);

        (DragonClip, bool) Shows(string state)
        {
            _over = show;
            Clip = show.Clip with { Name = OwnClipSet.IsRest(state) ? OwnClipSet.Rests(show.Clip.Name) : show.Clip.Name, Shown = state };
            return (Clip, true);
        }
        (DragonClip, bool) Own()
        {
            // Out of the fire without its end: she goes up, or lies down.
            var anew = _over is not null;
            (_over, Clip) = (null, feet);
            return (feet, began || anew);
        }
    }

    /// <summary>The graph's two numbers while her feet have her, from what they say themselves.</summary>
    /// <param name="aims">Where her head points the fire; null: she has none.</param>
    internal (double Turn, double Climb) OnFeet(double seconds, double turn, double climb, double? aims)
    {
        // An aim begins with her head as it is, so it counts in full at once; only the way back takes its time.
        var points = aims is null ? Handling.Toward(_points, 0, seconds / OwnNumbers.ScalesIn) : 1;
        _aimed = aims ?? _aimed;
        (turn, climb) = Leaves(seconds, turn, climb);
        _points = points;
        return (turn, double.Lerp(climb, _aimed, Wings.Smooth(points)));
    }
}
