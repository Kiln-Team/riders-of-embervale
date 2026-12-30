// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>How hard a body works during one step.</summary>
internal enum WindEffort
{
    /// <summary>It stands, walks or is carried by the air: it gets its breath back fastest.</summary>
    Rests,
    Trots,
    Canters,
    /// <summary>Only this costs breath.</summary>
    Strains,
}

/// <summary>What the server lets a body do.</summary>
/// <param name="Limits">It can run out. Without it a body always has all of its breath.</param>
/// <param name="Lasts">Seconds of straining from full to empty.</param>
/// <param name="Returns">Seconds of rest from empty to full.</param>
internal readonly record struct WindRules(bool Limits, double Lasts, double Returns)
{
    internal static WindRules Of(HorseRules rules) => new(rules.HorsesTire, rules.GallopSeconds, rules.RecoverSeconds);
    /// <summary>The same for one horse.</summary>
    internal static WindRules Of(HorseRules rules, HorseNumbers own) => new(rules.HorsesTire, rules.GallopSeconds * own.Stamina, rules.RecoverSeconds / own.Recovery);
}

/// <summary>
/// The breath of one body, from 1 for rested to 0 for empty. Straining takes it, everything easier gives it back after a short wait. Once
/// empty it stays <see cref="Spent"/> until a good part is back, so that nobody gallops one stride at a time. It knows nothing of gaits,
/// riders or the ground: whatever a body does counts as one of four efforts.
/// </summary>
internal sealed class HorseWind(Gaits gaits)
{
    /// <summary>A spent body can strain again from this share on.</summary>
    internal const double BackAt = 0.3;
    /// <summary>Seconds after the last effort until the breath begins to come back.</summary>
    internal const double WaitsFor = 1;
    /// <summary>Below this it blows when it pulls up: with the first settings that is a gallop of four seconds.</summary>
    internal const double BlowsBelow = 0.85;
    /// <summary>Below this it is heard while it still gallops: with the first settings the last six seconds.</summary>
    internal const double LabouredBelow = 0.25;
    /// <summary>How much slower the breath returns at a trot and at a canter than at rest.</summary>
    internal const double AtTrot = 0.7, AtCanter = 0.48;

    private double _waits;
    private int _band;
    private bool _worked;

    /// <summary>What is left: 1 is rested, 0 is empty.</summary>
    internal double Share { get; private set; } = 1;
    /// <summary>Out of breath: it ran empty and hasn't got <see cref="BackAt"/> back.</summary>
    internal bool Spent { get; private set; }
    /// <summary>The share at which it isn't any more: up in the air it may be another one.</summary>
    internal double Back { get; private set; } = BackAt;
    /// <summary>It has run enough to blow once it stands.</summary>
    internal bool Winded => Share < BlowsBelow;
    /// <summary>It strains now, and not for much longer.</summary>
    internal bool Laboured { get; private set; }

    /// <summary>Current effort for rest needs, independent of the stamina limit or a past gallop.</summary>
    internal bool Straining { get; private set; }

    /// <summary>One step under a rider at <paramref name="pace"/> metres per second. <paramref name="uphillStrain"/>: extra breath drain share when sprinting uphill (0 on flat/downhill).</summary>
    internal void Carry(double seconds, double pace, WindRules rules, double uphillStrain = 0)
    {
        _band = gaits.Band(Math.Abs(pace), _band);
        if (uphillStrain > 0 && gaits.InsteadOf(HorseGait.Gallop) == HorseGait.Gallop)
        {
            Step(seconds, WindEffort.Strains, rules with { Lasts = rules.Lasts / (1 + uphillStrain) });
            return;
        }
        Step(seconds, gaits.GaitOf(_band) switch
        {
            HorseGait.Gallop => WindEffort.Strains,
            HorseGait.Canter => WindEffort.Canters,
            HorseGait.Trot => WindEffort.Trots,
            _ => WindEffort.Rests,
        }, rules);
    }

    /// <summary>One step afloat of an animal that is at home there (<see cref="Swimmer"/>): what it costs as a share of a gallop. Nothing, and it rests.</summary>
    internal void Swim(double seconds, double cost, WindRules rules) =>
        Step(seconds, cost > 0 ? WindEffort.Strains : WindEffort.Rests, cost > 0 ? rules with { Lasts = rules.Lasts / cost } : rules);

    internal void Step(double seconds, WindEffort effort, WindRules rules)
    {
        _worked = true;
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        Straining = effort == WindEffort.Strains;
        if (!rules.Limits)
        {
            (Share, Spent, Laboured, _waits) = (1, false, false, 0);
            return;
        }
        var strains = effort == WindEffort.Strains;
        if (strains)
        {
            _waits = WaitsFor;
            Share = Math.Max(0, Share - seconds / Math.Max(0.1, rules.Lasts));
        }
        else
        {
            // The step in which the wait ends already gives something back.
            var gives = seconds - _waits;
            _waits = Math.Max(0, _waits - seconds);
            if (gives > 0) Share = Math.Min(1, Share + gives * How(effort) / Math.Max(0.1, rules.Returns));
        }
        Back = BackAt;
        Spent = Share <= 0 || Spent && Share < Back;
        Laboured = strains && Share < LabouredBelow;
    }

    /// <summary>One effort that takes a share of all its breath at once: a great leap.</summary>
    internal void Spend(double share, WindRules rules)
    {
        _worked = true;
        if (!rules.Limits || !(share > 0)) return;
        _waits = WaitsFor;
        Share = Math.Max(0, Share - share);
        Back = BackAt;
        Spent = Share <= 0 || Spent && Share < Back;
    }

    /// <summary>One step in the air: what it costs is counted in seconds of a gallop and what it gives in seconds of rest, so that a server's
    /// settings and a horse's gifts count up there as on the ground.</summary>
    /// <param name="back">Once empty, it can work again from this share on.</param>
    internal void Fly(double seconds, in AirEffort effort, WindRules rules, double back = BackAt)
    {
        _worked = true;
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        Straining = effort.Works && effort.Strains > 0;
        if (!rules.Limits)
        {
            (Share, Spent, Laboured, _waits) = (1, false, false, 0);
            return;
        }
        _waits = effort.Strains > 0 ? WaitsFor : Math.Max(0, _waits - seconds);
        Share = Math.Clamp(Share - effort.Strains / Math.Max(0.1, rules.Lasts) + effort.Rests / Math.Max(0.1, rules.Returns), 0, 1);
        Back = back;
        Spent = Share <= 0 || Spent && Share < Back;
        Laboured = effort.Works && Share < LabouredBelow;
    }

    /// <summary>Ends a step for everybody: a body that nobody worked in it has rested. One that runs after its owner without a rider
    /// doesn't tire.</summary>
    internal void EndStep(double seconds, WindRules rules)
    {
        if (!_worked)
        {
            _band = 0;
            Step(seconds, WindEffort.Rests, rules);
        }
        _worked = false;
    }

    private static double How(WindEffort effort) => effort switch { WindEffort.Trots => AtTrot, WindEffort.Canters => AtCanter, _ => 1 };
}

/// <summary>The breath of every horse that is out. It belongs to the body: getting off and on again changes nothing, and a horse that was
/// called from home, helped up or has rested comes with a new body and all of its breath. One that was only too far away to walk has what it had
/// (<see cref="HorseRecord.Comes"/>), and it rests on its way.</summary>
internal sealed class HorseWinds(Func<HorseRules> rules)
{
    private readonly Dictionary<EntityId, (HorseWind Wind, Func<HorseNumbers> Own)> _winds = [];
    private readonly Dictionary<(CharacterKey Owner, Guid Horse), (HorseWind Wind, Func<HorseNumbers> Own)> _onTheirWay = [];

    internal int Count => _winds.Count;

    internal void Add(HorseBody body) => _winds[body.Horse] = (_onTheirWay.Remove((body.Owner, body.Id), out var kept) ? kept.Wind : new HorseWind(body.Mount.Gaits), () => body.Numbers);

    /// <param name="comes">It is back in a moment, in another body.</param>
    internal void Remove(HorseBody body, bool comes = false)
    {
        if (_winds.Remove(body.Horse, out var wind) && comes) _onTheirWay[(body.Owner, body.Id)] = wind;
    }

    internal HorseWind? Of(EntityId horse) => _winds.GetValueOrDefault(horse).Wind;

    /// <summary>The breath by which a horse blows and is heard; null where horses don't tire: there the length of its gallop decides, as
    /// for any horse without one.</summary>
    internal HorseWind? Heard(EntityId horse) => rules().HorsesTire ? Of(horse) : null;

    /// <summary>After the rides have had their step.</summary>
    internal void Tick(double seconds)
    {
        if (_winds.Count == 0 && _onTheirWay.Count == 0) return;
        var now = rules();
        foreach (var (wind, own) in _winds.Values) wind.EndStep(seconds, WindRules.Of(now, own()));
        foreach (var (horse, (wind, own)) in _onTheirWay)
        {
            wind.EndStep(seconds, WindRules.Of(now, own()));
            // Rested, it is like any other that comes from home.
            if (wind.Share >= 1) _onTheirWay.Remove(horse);
        }
    }

    internal void Reset()
    {
        _winds.Clear();
        _onTheirWay.Clear();
    }
}
