// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How the animal is in one step.</summary>
/// <param name="Asks">The move whose key its rider holds down; null: none.</param>
/// <param name="Free">Nothing else has it: no blow, no leap, nobody who is getting off.</param>
/// <param name="Legs">What its legs do.</param>
/// <param name="Anew">They began that just now, from the first picture.</param>
/// <param name="Speed">Metres per second.</param>
/// <param name="Breath">The share of its breath there is.</param>
internal readonly record struct CoverStep(double Seconds, KeyMove? Asks, bool Free, Legs Legs, bool Anew, double Speed, bool Swims, double Breath = 1);

/// <summary>One animal behind its claws, in its shell or flat on the ground, for as long as a key is held (<see cref="Cover"/>). It only says what to show and what gets through; who asks does the rest.</summary>
/// <param name="ready">Whether the wait of a move is over.</param>
/// <param name="starts">It was given up: its wait begins.</param>
internal sealed class Covering(Func<KeyMove, bool> ready, Action<KeyMove> starts)
{
    private enum Part { None, In, Stays, Struck, Out }

    /// <summary>It is slower than its most by so much before it lies down as it goes.</summary>
    private const double Near = 0.4;

    private Part _part;
    private KeyMove? _move;
    private Cover.Way? _way;
    private LeapClip? _look;
    private double _since, _for, _gone;
    private bool _struck, _swims, _asked;

    private Cover? Now => _move?.Held;

    /// <summary>The state its body shows for it; 0: what its legs do.</summary>
    internal uint Shows => _look?.State ?? 0;
    /// <summary>The key is held and it does what it can for it, even if it has to slow down first.</summary>
    internal bool Asked => _asked;
    /// <summary>Its rider can't make it go or turn.</summary>
    internal bool Halts => Now is { Speed: 0.0 } cover && !_swims && (_asked || _part == Part.Out && _gone < cover.Holds)
        || Now is { Swims: 0.0 } afloat && _swims && (_asked || _part == Part.Out && _gone < afloat.Holds);
    /// <summary>Metres per second it goes at most; null: as fast as ever.</summary>
    internal double? Most => _asked && Now is { } cover ? _swims ? cover.Swims : cover.Speed : null;
    /// <summary>No other move comes out of it now.</summary>
    internal bool Shuts => Now is { Shuts: true } && (_asked || _part != Part.None);
    /// <summary>It has the cover it wants.</summary>
    internal bool Covers => Now is { } cover && (_part is Part.In or Part.Stays or Part.Struck ? _for >= cover.From : _part == Part.Out && _for >= cover.From && _gone < cover.Until);
    /// <summary>It keeps off what comes at it; one that only lies flat doesn't.</summary>
    internal bool Guards => Covers && Now is { Lets: < 1 };
    /// <summary>How near an enemy has to be to notice it; null: it isn't hidden.</summary>
    internal double? Hides => Covers && Now is { Hides: { } metres } ? metres : null;

    /// <summary>What gets through of a blow from so many degrees beside its nose, 0 to 1; one that is kept off is seen, and costs breath.</summary>
    /// <param name="costs">The share of its breath it takes.</param>
    internal double Lets(double aside, out double costs)
    {
        costs = 0;
        if (!Covers || Now is not { Lets: < 1 } cover || Math.Abs(aside) > cover.Angle) return 1;
        (_struck, costs) = (true, cover.Stamina);
        return cover.Lets;
    }

    internal void Step(in CoverStep step)
    {
        (_since, _for, _gone, _swims) = (_since + step.Seconds, _for + step.Seconds, _gone + step.Seconds, step.Swims);
        var struck = _struck;
        _struck = false;
        // Another key is held: this one is let go first.
        _asked = step.Free && step.Asks is { Held: { } wanted } asks && (_part is not (Part.None or Part.Out) && asks == _move || (_part is Part.None or Part.Out) && ready(asks)) && wanted.Stamina <= step.Breath;
        if (!_asked)
        {
            LetsGo(step);
            return;
        }
        if (_part is Part.None or Part.Out) _move = step.Asks;
        var cover = Now!;
        var most = step.Swims ? cover.Swims : cover.Speed;
        if (cover.On(step.Legs) is not { } way || most is { } limit && _part is Part.None or Part.Out && Math.Abs(step.Speed) > limit + Near)
        {
            // It has to slow down first, or is in the air: what its legs do is what one sees.
            Show(Part.None, null, null);
            return;
        }
        if (_part is Part.None or Part.Out)
        {
            // From one gait's own look back into it, before it is over: still in step.
            if (_part == Part.None || _gone >= cover.Until) _for = 0;
            if (way.In is { } comes) Show(Part.In, way, comes);
            else Show(Part.Stays, way, step.Anew ? way.Begins ?? way.Stays : way.Stays);
            return;
        }
        if (way != _way || step.Anew && way.Begins is not null)
        {
            // The legs do something else. A gait that begins again shows it from the first picture, unless that is what it shows already.
            Show(Part.Stays, way, step.Anew && way.Begins is { } begins && begins != _look ? begins : way.Stays);
            return;
        }
        if (struck && way.Struck is { } hit && _part is Part.Stays) Show(Part.Struck, way, hit);
        else if (_part is Part.In or Part.Struck && _since >= _look!.Seconds) Show(Part.Stays, way, way.Stays);
    }

    /// <summary>The ride is over, or something else has the body.</summary>
    internal void Drop()
    {
        if (_part is not (Part.None or Part.Out) && _move is { } move) starts(move);
        Show(Part.None, null, null);
        (_move, _asked, _struck) = (null, false, false);
    }

    private void LetsGo(in CoverStep step)
    {
        if (_part is Part.None)
        {
            _move = null;
            return;
        }
        if (!step.Free)
        {
            Drop();
            return;
        }
        if (_part is not Part.Out)
        {
            _gone = 0;
            starts(_move!);
            var way = Now!.On(step.Legs);
            // Legs that begin something just now show it themselves, from the first picture.
            if (way?.Out is { } goes && !(step.Anew && double.IsInfinity(goes.Seconds))) Show(Part.Out, way, goes);
            else (_look, _way, _part) = (null, null, Part.None);
        }
        else if (step.Anew || Now!.On(step.Legs) != _way || _since >= _look!.Seconds) Show(Part.None, null, null);
        if (_part is Part.None) _move = null;
    }

    private void Show(Part part, Cover.Way? way, LeapClip? look) => (_part, _way, _look, _since) = (part, way, look, 0);
}
