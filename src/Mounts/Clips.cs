// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What an animal's clips are like as far as the code has to know it: how long they are, where in a stride another gait can begin, and what it
/// shows in place of a clip it doesn't have. The names of the states are the same for all of them (<see cref="HorseClips"/>).</summary>
internal sealed class Clips
{
    private static readonly Legs[] Each = Enum.GetValues<Legs>();

    private readonly Legs[] _instead = [.. Each];
    private readonly double?[] _strides = new double?[Each.Length];
    private readonly double?[] _begins = new double?[Each.Length * Each.Length];
    private readonly (int At, double Stride)[] _inStep = [];
    private readonly Bridge[] _bridges = [];

    /// <summary>The seconds of the clips that run once.</summary>
    internal double LandSeconds { get; }
    internal double StopSeconds { get; }
    internal double StopShortSeconds { get; }
    /// <summary>The landing in the stride goes over into the gait before its clip ends: as the foot lands with which every gait begins.</summary>
    internal double LandRunningSeconds { get; }

    internal Clips(MountPart mount, Gaits gaits)
    {
        var missing = mount.Find("missing");
        foreach (var legs in Each)
        {
            var (at, next, seen) = (legs, Instead(missing, gaits, legs), 0);
            while (next != at)
            {
                (at, next) = (next, Instead(missing, gaits, next));
                if (++seen > Each.Length) throw mount.Wrong("missing", $"goes round in a circle from {HorseClips.NameOf(legs)}");
            }
            _instead[(int)legs] = at;
        }

        var made = mount["made"];
        var seconds = made["seconds"];
        // It may say more than anybody here wants to know, but no nonsense.
        foreach (var clip in seconds.Names.Where(seconds.Has)) seconds.Number(clip);
        (LandSeconds, StopSeconds, StopShortSeconds) = (seconds.Number("land"), seconds.Number("stop"), seconds.Number("stop_short"));
        LandRunningSeconds = made.Number("land_run_until");

        double Stride(HorseGait gait) => gaits.StrideOf(gait);
        (_strides[(int)Legs.Walk], _strides[(int)Legs.Wade]) = (Stride(HorseGait.Walk), Stride(HorseGait.Walk));
        _strides[(int)Legs.Trot] = Stride(HorseGait.Trot);
        (_strides[(int)Legs.Canter], _strides[(int)Legs.CanterOff]) = (Stride(HorseGait.Canter), Stride(HorseGait.Canter));
        (_strides[(int)Legs.Gallop], _strides[(int)Legs.GallopOff]) = (Stride(HorseGait.Gallop), Stride(HorseGait.Gallop));
        _strides[(int)Legs.Swim] = mount["water"]["swim"].Number("seconds");

        var begins = made["begins"];
        foreach (var from in begins.Names.Where(begins.Has))
            foreach (var to in begins[from].Names.Where(begins[from].Has))
                _begins[(int)Named(begins, from) * Each.Length + (int)Named(begins[from], to)] = begins[from].Number(to);

        // Each clip of a gait holds as many strides as any other: art/kit/game.py writes this only for an animal of which that is true.
        if (made.Find("in_step") is { } step)
        {
            // On the other lead the feet come down the other way round.
            if (gaits.HasLeads(HorseGait.Canter) || gaits.HasLeads(HorseGait.Gallop)) throw made.Wrong("in_step", "is for gaits without another lead");
            step.Whole("strides");
            _inStep = [.. Each.Where(legs => legs != Legs.Wade && Goes.At(legs) is not null && _instead[(int)legs] == legs).Select(legs => (Goes.At(legs)!.Value, StrideOf(legs)!.Value)).OrderBy(gait => gait.Item1)];
        }
        if (made.Find("bridges") is { } bridges) _bridges = [.. bridges.Names.Where(bridges.Has).Select(name => Leads(bridges[name], name))];
        ComesToStand = _bridges.Any(bridge => bridge.To == Legs.Stand);
    }

    private Bridge Leads(MountPart part, string name)
    {
        var (from, to, until) = (Named(part, part.Text("from"), "from"), Named(part, part.Text("to"), "to"), part.Number("until"));
        if (from != Legs.Stand && StrideOf(from) is null || to != Legs.Stand && StrideOf(to) is null || from == to) throw part.Wrong("to", "has to be another gait, or standing");
        // One that begins in the middle of a stride has to say where, or its feet would jump.
        double? begins = from == Legs.Stand ? null : part.Number("begins");
        if (begins is < 0 or > 1) throw part.Wrong("begins", "has to be a share of a stride, from 0 to 1");
        return until is > 0 and <= 2 ? new(name, from, to, begins, until) : throw part.Wrong("until", "has to be seconds, up to 2");
    }

    private static Legs Instead(MountPart? missing, Gaits gaits, Legs legs) =>
        missing?.Text(HorseClips.NameOf(legs), null) is { } name ? Named(missing, name) : legs switch
        {
            Legs.CanterOff when !gaits.HasLeads(HorseGait.Canter) => Legs.Canter,
            Legs.GallopOff when !gaits.HasLeads(HorseGait.Gallop) => Legs.Gallop,
            Legs.LandRunningOff when !gaits.HasLeads(HorseGait.Canter) && !gaits.HasLeads(HorseGait.Gallop) => Legs.LandRunning,
            _ => legs,
        };

    private static Legs Named(MountPart part, string name, string? key = null)
    {
        foreach (var legs in Each)
            if (HorseClips.NameOf(legs) == name) return legs;
        throw part.Wrong(key ?? name, "is no clip of the legs");
    }

    /// <summary>The clips that take it over from one into the other; mostly there are none.</summary>
    internal IReadOnlyList<Bridge> Bridges => _bridges;

    /// <summary>It stands up out of its last steps, and doesn't fade out of them.</summary>
    internal bool ComesToStand { get; }

    /// <summary>What it shows for this: the same, or what its file says it has instead.</summary>
    internal Legs InsteadOf(Legs legs) => _instead[(int)legs];

    /// <summary>Seconds of one stride of a gait; null for what is none.</summary>
    internal double? StrideOf(Legs legs) => _strides[(int)legs];

    /// <summary>Where in the stride of one gait the next one, which begins with its first footfall, slides least with the feet that stand, from 0 to 1. At the
    /// wrong moment they slide five to ten times as far. Null: it makes no difference.</summary>
    internal double? Begins(Legs now, Legs next) => _begins[(int)now * Each.Length + (int)next];

    /// <summary>Whether one gait takes the stride over from the other (<c>made.in_step</c>, <see cref="Goes"/>): it goes on where that one is in its stride, so it can come at any moment. Otherwise it begins at its first
    /// picture, and waits for the moment for that.</summary>
    internal bool InStep(Legs now, Legs next) => GoInStep && Goes.At(now) is not null && Goes.At(next) is not null;

    /// <summary>Its gaits take the stride over from each other.</summary>
    internal bool GoInStep => _inStep.Length > 0;

    /// <summary>Seconds of one stride where the number for its gait stands between two of them: the mix of theirs, as the game does it.</summary>
    internal double StrideAt(double number)
    {
        var next = Array.FindIndex(_inStep, gait => gait.At >= number);
        if (next <= 0) return _inStep[next < 0 ? ^1 : 0].Stride;
        var ((from, one), (to, other)) = (_inStep[next - 1], _inStep[next]);
        return one + (other - one) * (number - from) / (to - from);
    }
}
