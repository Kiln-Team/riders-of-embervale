// SPDX-License-Identifier: MIT
// She has thrown off whoever climbed on after the fight, and is worn out herself: once she comes down again, where the trap was or as near to it as there is room, and lies there for the last time. She hurts nobody by it.
using System.Numerics;
using Kiln;

namespace WarHorse;

internal sealed partial class HuntMind
{
    /// <summary>So many places are tried in a step.</summary>
    private const int PlacesPerStep = 3;
    /// <summary>Steeper than that, in metres down for each metre she flies, she falls with her wings half shut; and flatter than that she doesn't any more.</summary>
    private const float FallsFromHere = 0.42f, FallsTo = 0.15f;

    private IReadOnlyList<Vector3>? _places;
    /// <summary>The next of them, and how often she has gone through all of them: each time she asks for less.</summary>
    private int _placed, _pass;
    /// <summary>So often she has flown on to another place, because somebody was under her.</summary>
    private int _elsewhere;
    private bool _falls, _isDown;
    private (Vector3 Feet, Vector3 Looks)? _to;

    /// <summary>She has thrown somebody off already: this is the last time she lies there.</summary>
    internal bool Last { get; private set; }
    /// <summary>Where her feet come down, from the bait. Null: she doesn't come down again, or hasn't found a place yet.</summary>
    internal Vector3? ComesDownTo => Stage == HuntStage.Returns ? _to?.Feet : null;

    /// <summary>Whoever climbed on after this fight has been thrown off.</summary>
    /// <returns>False: she doesn't lie down a second time.</returns>
    internal bool FallsAgain()
    {
        if (Last || End != HuntEnd.Climbed || _steed.Over || _floor is not { Known: true } floor) return false;
        floor.LooksOnceMore();
        (Last, End, _way, _looks, _alone, _asleep, _headFell) = (true, HuntEnd.None, null, new(), 0, 0, false);
        _host.Say("the dragon has thrown off whoever climbed on, and comes down once more");
        Go(HuntStage.Returns);
        return true;
    }

    private void Returns(Vector3 at)
    {
        var way = _way!;
        switch (way.Part)
        {
            case HuntPart.Circles:
                if (_in >= HuntNumbers.AgainAfter && _floor is { Known: true, Waiting: 0 } && Plans(at, Theirs())) break;
                // Nothing there bears her any more, or all of it belongs to somebody.
                if (_in >= HuntNumbers.AgainMost || _places is { Count: 0 }) FindsNone();
                break;
            case HuntPart.Flies when _to is { } to:
                var down = -way.Velocity.Y / Math.Max(way.Velocity.Length(), 1);
                if (!_falls && down > FallsFromHere) _moments.Add(DragonMoment.TipsOver);
                _falls = down > (_falls ? FallsTo : FallsFromHere);
                // Everybody runs to where she comes down, so she keeps to it: only whoever is right under her at the last sends her to another place, and not for ever.
                // Then she comes down all the same, as when she is beaten in the air. Nobody is hurt by it, and nobody loses her for having stood there.
                if (way.Left <= HuntNumbers.AgainLooks && _elsewhere < HuntNumbers.AgainElsewhere && Theirs() is var theirs && !IsRoom(to.Feet, HuntNumbers.AgainUnder, theirs) && Plans(at, theirs))
                {
                    _elsewhere++;
                    break;
                }
                if (way.IsThere) way.Lands(to.Feet, to.Looks, at);
                break;
            case HuntPart.Stands:
                if (!_isDown) _moments.Add(DragonMoment.HitsGround);
                _isDown = true;
                // Her landing goes on when she stands: all of it, and then she sinks.
                if (way.In < 0.3 || (_looks.Clip != HuntClips.Flares || _looks.At < HuntNumbers.Once(HuntClips.Flares)) && way.In < 4) break;
                _host.Say(FormattableString.Invariant($"the dragon lies there once more, {DragonPrey.Flat(way.Feet - _floor!.Middle):0} m from where it lay, for {HuntNumbers.AgainFor:0} s"));
                IsDazed();
                break;
        }
    }

    /// <summary>A way down to a free place. A few are tried in each step: first those with room for her wings on the last metres too. When there is none far enough from everybody one will do where nobody is under her,
    /// and in the end any that bears her: by the time she is there they have read that she comes.</summary>
    /// <returns>Whether she is on a new way now.</returns>
    private bool Plans(Vector3 at, IReadOnlyList<Vector3> theirs)
    {
        // All of them once more: by now somebody may have gone away, and from here another way may be free.
        if (_places is null || _placed >= _places.Count) (_pass, _places, _placed) = (_places is null ? 0 : _pass + 1, _floor!.Places(), 0);
        var room = (_pass / 2) switch { 0 => HuntNumbers.AgainRoom, 1 => HuntNumbers.AgainUnder, _ => 0 };
        if (room == 0 && _to is not null)
        {
            // Where somebody is she comes down already.
            _places = null;
            return false;
        }
        for (var tried = 0; tried < PlacesPerStep && _placed < _places.Count; _placed++)
        {
            var feet = _places[_placed];
            if (!IsRoom(feet, room, theirs) || _floor!.IsTaken(feet)) continue;
            tried++;
            if (WayTo(feet, at) is not var (looks, leg)) continue;
            var first = _to is null;
            (_to, _places) = ((feet, looks), null);
            _way!.Flies([leg], at);
            if (first) _host.Tell(HuntNews.ComesDown, default);
            return true;
        }
        return false;
    }

    private (Vector3 Looks, HuntLeg Leg)? WayTo(Vector3 feet, Vector3 at)
    {
        var (floor, goes) = (_floor!, _way!.Velocity);
        var yaw = HuntWay.YawOf(feet - at);
        foreach (var turn in (int[])[0, 40, -40, 80, -80, 120, -120, 160, -160])
        {
            var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw + turn));
            var gate = feet - looks * (HuntNumbers.PostsBehind - HuntNumbers.GateAhead) + Vector3.UnitY * HuntNumbers.GateHigh;
            var leg = HuntCurve.Quickest(at, goes, gate, looks * HuntNumbers.GateOn - Vector3.UnitY * HuntNumbers.GateDown, HuntNumbers.AgainLeast, HuntNumbers.AgainLasts, HuntNumbers.AgainFastest, HuntNumbers.StrikePulls);
            if (_pass % 2 == 0 && !floor.Clears(HuntWay.Down(feet, looks, leg.To, leg.Comes), 0, HuntNumbers.LandsIn * 0.6f)) continue;
            if (IsClear(at, goes, [leg], sure: false)) return (looks, leg);
        }
        return null;
    }

    /// <summary>Where the hunters are, where they will be when she comes down, and where their mounts stand. Asked once in a step: there are hundreds of places.</summary>
    private List<Vector3> Theirs()
    {
        List<Vector3> all = [.. _host.Mounts().Where(m => !m.Flies).Select(m => m.At)];
        foreach (var hunter in _hunters.Values) all.AddRange([hunter.Now.At, hunter.Now.At + hunter.Goes * HuntNumbers.LandsIn]);
        return all;
    }

    /// <summary>None of them is so near to where she would come down. Whoever is high over it isn't under her.</summary>
    private static bool IsRoom(Vector3 feet, float room, IReadOnlyList<Vector3> theirs)
    {
        foreach (var at in theirs)
            if (at.Y - feet.Y is > -10 and < 25 && DragonPrey.Flat(at - feet) < room) return false;
        return true;
    }

    /// <summary>There is no place for her: she is gone, as if she weren't worn out.</summary>
    private void FindsNone()
    {
        _host.Say("the dragon finds no place to come down on");
        _host.Tell(HuntNews.Flew, default);
        _steed.GiveBack();
        Finish(HuntEnd.NoPlace);
    }

    private DragonClip Returning() => _way!.Part switch
    {
        HuntPart.Flares or HuntPart.Stands => HuntClips.Flares,
        HuntPart.Flies when _falls => HuntClips.Falls,
        _ => DragonClips.Glide,
    };
}
