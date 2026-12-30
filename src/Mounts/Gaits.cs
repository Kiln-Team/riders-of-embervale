// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>The gaits an animal has, and at which speeds each begins and ends: at a border speed it doesn't flicker between two. blocks/ and the clips have the same numbers.
/// One that lacks a gait goes in another instead (<c>missing</c>).</summary>
internal sealed class Gaits
{
    /// <summary>All there are, from the slowest to the fastest, as the files call them.</summary>
    private static readonly (HorseGait Gait, string Name)[] Known = [(HorseGait.Walk, "walk"), (HorseGait.Trot, "trot"), (HorseGait.Canter, "canter"), (HorseGait.Gallop, "gallop")];

    /// <param name="Turns">The speeds its turning clips are made for: slower and faster it leans like the first and the last.</param>
    /// <param name="Leads">It has two sides, and changes them in a turn.</param>
    /// <param name="Fade">Seconds the body takes to go over into it, for one with <c>next</c>.</param>
    /// <param name="Next">The gaits that may come right after it (<c>next</c>); null: any.</param>
    private readonly record struct Row(HorseGait Gait, double Speed, double From, double Until, double Stride, double Starts, (double Least, double Most) Turns, bool Leads, double Fade, HorseGait[]? Next);

    private readonly Row[] _rows;
    private readonly Row[] _by = new Row[Known.Length];

    internal Gaits(MountPart mount)
    {
        var gaits = mount["gaits"];
        foreach (var name in gaits.Names)
            if (!Known.Any(k => k.Name == name)) throw gaits.Wrong(name, "is no gait: there are walk, trot, canter and gallop");
        _rows = [.. Known.Where(k => gaits.Find(k.Name) is not null).Select(k => Read(k.Gait, gaits[k.Name]))];
        if (_rows.Length == 0 || _rows[0].Gait != HorseGait.Walk) throw mount.Wrong("gaits", "has no walk");
        for (var i = 0; i < _rows.Length; i++)
        {
            var row = _rows[i];
            if (!(row.Until < row.From && row.From < row.Speed) || i > 0 && !(row.From > _rows[i - 1].From && row.Until > _rows[i - 1].Until && row.Speed > _rows[i - 1].Speed))
                throw mount.Wrong("gaits", $"doesn't go up from one to the next: {row.Gait} ends below {row.Until}, begins at {row.From} and goes {row.Speed}");
        }
        foreach (var row in _rows)
            if (row.Next is { } next && (next.Length == 0 || next.Any(gait => gait == row.Gait || !_rows.Any(r => r.Gait == gait))))
                throw mount.Wrong("gaits", $"has something after its {row.Gait} that is no other gait of its own");
        var missing = mount.Find("missing");
        for (var i = 0; i < Known.Length; i++)
        {
            var (gait, seen) = (Known[i], 0);
            while (!_rows.Any(r => r.Gait == gait.Gait))
            {
                if (missing?.Text(gait.Name, null) is not { } instead) throw mount.Wrong("missing", $"has to say how it goes instead of its {gait.Name}");
                gait = Known.FirstOrDefault(k => k.Name == instead);
                if (gait.Name is null || ++seen > Known.Length) throw mount.Wrong("missing", $"leads from {Known[i].Name} to no gait it has");
            }
            _by[i] = _rows.First(r => r.Gait == gait.Gait);
        }
    }

    private static Row Read(HorseGait gait, MountPart part)
    {
        var speed = part.Number("speed");
        double At(string clip) => clip.Length == 0 ? speed : part["also"][clip].Number("speed");
        var turns = part.Has("turns_at") ? part.Words("turns_at") : ["", ""];
        HorseGait[]? next = part.Has("next") ? [.. part.Words("next").Select(name => Known.FirstOrDefault(k => k.Name == name) is { Name: not null } known ? known.Gait : throw part.Wrong("next", $"has {name}, and that is no gait"))] : null;
        var frames = part.Number("frames");
        // The clip maker starts on the nearest whole frame (art/kit/gait.py).
        var starts = Math.Round(part.Number("starts", 0) * frames) / frames;
        return new(gait, speed, part.Number("from"), part.Number("until"), frames / 60, starts, (At(turns[0]), At(turns[^1])), part.Has("other_lead"), next is null ? 0 : part.Number("fade"), next);
    }

    private Row By(HorseGait gait) => _by[gait - HorseGait.Walk];

    /// <summary>Metres per second it goes in this gait, or in the one it has instead.</summary>
    internal double SpeedOf(HorseGait gait) => By(gait).Speed;
    /// <summary>Seconds of one stride, the same way.</summary>
    internal double StrideOf(HorseGait gait) => By(gait).Stride;
    /// <summary>Where in the stride the first frame of the clip lies. Add to the clip phase to meet the feet.</summary>
    internal double StartsAt(HorseGait gait) => By(gait).Starts;
    internal (double Least, double Most) TurnsOf(HorseGait gait) => By(gait).Turns;
    internal bool Has(HorseGait gait) => By(gait).Gait == gait;
    internal bool HasLeads(HorseGait gait) => Has(gait) && By(gait).Leads;
    internal HorseGait InsteadOf(HorseGait gait) => By(gait).Gait;

    /// <summary>On its way from one gait to another: that one, or the one it has to go through first. From a walk right into a gallop, legs that are far apart shrink half way.</summary>
    internal HorseGait Towards(HorseGait now, HorseGait wanted) =>
        now == wanted || By(now).Next is not { } next || next.Contains(wanted) ? wanted : next.MinBy(gait => Math.Abs(gait - wanted));

    /// <summary>Seconds it goes in this gait before the next one may begin: where not every gait may follow, the way into it has to be over first.</summary>
    internal double Settles(HorseGait gait) => By(gait) is { Next: not null, Fade: var fade } ? fade : 0;

    /// <summary>Metres per second from which on it goes in this gait or a faster one; one that has none so fast never does.</summary>
    internal double From(HorseGait gait)
    {
        foreach (var row in _rows)
            if (row.Gait >= gait) return row.From;
        return double.PositiveInfinity;
    }

    /// <summary>And below which it doesn't any more.</summary>
    internal double Until(HorseGait gait)
    {
        foreach (var row in _rows)
            if (row.Gait >= gait) return row.Until;
        return double.PositiveInfinity;
    }

    /// <summary>Which of its gaits a speed belongs to, coming from another one: 0 for standing, then one after the other.</summary>
    internal int Band(double speed, int from)
    {
        while (from < _rows.Length && speed >= _rows[from].From) from++;
        while (from > 0 && speed < _rows[from - 1].Until) from--;
        return from;
    }

    internal HorseGait GaitOf(int band) => band == 0 ? HorseGait.Standing : _rows[band - 1].Gait;
    internal int BandOf(HorseGait gait) => 1 + Array.FindIndex(_rows, r => r.Gait == gait);
}
