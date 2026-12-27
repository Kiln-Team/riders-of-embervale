// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>Where she is there may be no way for what comes next, and a second later there is one. So she doesn't give it up at the first look: she flies a round over the clearing, and looks again and again on it.</summary>
internal sealed partial class HuntMind
{
    /// <summary>Why nothing goes from where she is: so many ways she has thought of, and what is wrong with them.</summary>
    private struct HuntShut
    {
        internal int Ways, Stands, Ground, Falls, Digs, Hard;
        internal bool Nobody;

        public override readonly string ToString()
        {
            if (Nobody) return "nobody in sight";
            if (Ways == 0) return "not here";
            List<string> all = [$"{Ways} ways"];
            foreach (var (many, what) in ((int, string)[])[(Stands, "something in the way"), (Ground, "no ground for it"), (Falls, "no room to fall"), (Digs, "she can't dig there"), (Hard, "too hard a turn")])
                if (many > 0) all.Add($"{many} {what}");
            return string.Join(", ", all);
        }
    }

    private HuntShut _shut;
    /// <summary>What she has begun her round for. Null: she looks for nothing on it, or flies none.</summary>
    private HuntAct? _seeks;
    /// <summary>How often she has looked for the next piece in vain, when for the first time, and when she looks again: seconds of her time in the air, for while the server stands still she doesn't get any farther either.</summary>
    private int _looked;
    private double _lookedFrom, _looksAt;

    private void SeeksNothing() => (_seeks, _looked, _stripTries) = (null, 0, 0);

    /// <summary>She flies her round and looks for them: then nobody gets out of her sight only because it swings so far out.</summary>
    private bool LooksForThem => _seeks is not null && _up == HuntUp.Turns;

    /// <summary>On her round it is time for another look. Not while she still comes out of hanging there, for until then she can't be led anywhere.</summary>
    private bool LooksNow => LooksForThem && !_beaten && _acts.Count > 0 && _in >= _looksAt && _way is { } way && !(way.LetsGo && way.In < HuntWay.HangsIn);

    /// <summary>So many looks for a strip come one step after the other. If no other strip comes after this one only the first at each of them does: then there is time to wait for a better place.</summary>
    private int InARow => _seeks is not null ? 0 : Math.Min(Counted().Count, HuntNumbers.StripsFor) * (_acts.Count(a => a == HuntAct.Strip) > 1 ? HuntNumbers.StripsThrough.Length : 1);

    private static string Told(Vector3 at) => FormattableString.Invariant($"({at.X:0.0} {at.Y:0.0} {at.Z:0.0})");
    private static string Named(HuntAct act) => act.ToString().ToLowerInvariant();

    /// <summary>There is a way: if not at the first look, the log says after how long.</summary>
    private void Found(HuntAct act)
    {
        if (_looked > 0) _host.Say(FormattableString.Invariant($"up there: a way for the {Named(act)} at look {(act == HuntAct.Strip ? _stripTries : _looked) + 1}, {_in - _lookedFrom:0.0} s after the first"));
        (_seeks, _looked) = (null, 0);
    }

    /// <summary>Nothing goes from here. She begins her round, or goes on with it, and looks again. False: it is over, or there is no time for one, or nobody to do it to, or it would be no use.</summary>
    private bool SeeksOn(HuntAct act, Vector3 at)
    {
        if (_floor is not { Known: true }) return false;
        if (_looked++ == 0) _lookedFrom = _in;
        // What comes after the last strip needs its time too. And as long as there is more to come than that she doesn't look for long.
        var strips = _acts.Count(a => a == HuntAct.Strip);
        if (act == HuntAct.Strip && strips == 1 && _in + HuntNumbers.StripLasts + HuntNumbers.DiveLasts > HuntNumbers.AirLongest || act != HuntAct.Dive && (act != HuntAct.Strip || strips > 1) && _in - _lookedFrom > HuntNumbers.LooksShort) return false;
        if (LooksForThem && !_way!.IsThere)
        {
            _looksAt = _in + HuntNumbers.LooksUp;
            return true;
        }
        // One round for each. The end of one she has begun for the strip is only worth another one if there is time for it.
        if (_seeks == act || _seeks is not null && _in + HuntNumbers.RoundLasts + HuntNumbers.DiveLasts > HuntNumbers.AirLongest || !_hunters.Values.Any(h => May(h.Now) && DragonPrey.Flat(Local(h.Now.At)) <= HuntNumbers.SeesShooters)) return false;
        _host.Say($"up there: no {Named(act)} yet: {_shut}; she is at {Told(at)}, flies a round and looks again");
        // The round is something of its own: what they have done to her while she hung there or burnt doesn't bring her down on it.
        (_seeks, _looksAt, _whole) = (act, _in + HuntNumbers.LooksUp, _steed.Health);
        FliesRound(at);
        return true;
    }

    /// <summary>She goes on without it.</summary>
    /// <returns>Whether it was what comes before her dive: then she comes down wherever she can.</returns>
    private bool GivesUp(HuntAct act)
    {
        var looks = act == HuntAct.Strip ? _stripTries : Math.Max(_looked, 1);
        _host.Say(FormattableString.Invariant($"up there: no {Named(act)}: {_shut}; she is at {Told(_at)}, that was look {looks}, {(_looked > 0 ? _in - _lookedFrom : 0):0.0} s after the first, and she goes on without it"));
        if (act == HuntAct.Dive) _host.Say($"up there: where she could dig: {_holes?.Told(Below()?.Now.At ?? _floor?.Middle ?? default) ?? "nobody has looked"}");
        _looked = 0;
        // What comes next she looks for at once, and on the same round if she is still on it.
        _looksAt = _in;
        return act == HuntAct.Dive;
    }

    /// <summary>Back over the clearing in a wide turn, on the side on which nothing stands; the shorter one if there is a choice. Something stands everywhere: where the least of it does, and to the right if that is all the same.</summary>
    private void FliesRound(Vector3 at)
    {
        var (way, floor, watch) = (_way!, _floor!, Watchers());
        (HuntRound? best, var least) = (null, float.MaxValue);
        foreach (var high in (float[])[HuntNumbers.TurnHigh, HuntNumbers.TurnHigh + 15])
        {
            foreach (var side in (int[])[1, -1])
            {
                var round = new HuntRound(at, way.Velocity, way.Yaw, way.LeansBy, floor.Middle with { Y = _ground + high }, side, _reach.Turns);
                // One on which nothing stands is always better than one on which something does, and one on which everybody sees her better than one on which somebody doesn't.
                var costs = (Stands(round) is > 0 and var shut ? 1000 + shut : round.Lasts) + Beyond(round);
                if (costs < least) (best, least) = (round, costs);
            }
            if (least < 1000) break;
        }
        _up = HuntUp.Turns;
        way.Flies([new(best!.To, best.Goes, best.Lasts, Round: best)], at);

        // How much too far from somebody she is on it.
        float Beyond(HuntRound round)
        {
            var far = 0f;
            for (var t = 0f; t < round.Lasts; t += 0.5f)
                if (round.At(t) is var there) far = Math.Max(far, watch.Max(w => Vector2.Distance(w, new(there.X, there.Z))));
            return far > _reach.Metres ? 100 + far - _reach.Metres : 0;
        }

        // How much is in the way of it. What only comes near her wings counts least, land most.
        float Stands(HuntRound round)
        {
            var shut = 0f;
            for (var t = HuntNumbers.AsGoodAsFlown; t < round.Lasts; t += 0.25f)
                if (round.At(t) - Vector3.UnitY * DragonNumbers.Turns.Y is var feet && !floor.IsAir(feet)) shut += floor.IsAir(feet, HuntNumbers.BodyWide) ? 0.25f : 5;
            // Beyond the clearing only the land counts, and somebody has to look.
            foreach (var share in (float[])[0.25f, 0.5f, 0.75f])
                if (floor.IsOverLand(round.At(share * round.Lasts) - Vector3.UnitY * DragonNumbers.Turns.Y) is false) shut += 100;
            return shut;
        }
    }

    /// <summary>The way from here to there. In the middle of her round she leans already, and what would throw her about isn't a way: null.</summary>
    /// <param name="hangs">There she stays, on her wings.</param>
    private HuntLeg? Into(Vector3 at, Vector3 to, Vector3 comes, float least, float most, bool hangs = false) => _way!.IsOnHerWay
        ? HuntCurve.Eased(at, _way.Velocity, _way.Pull, to, comes, least, most, HuntNumbers.RoundFastest, hangs)
        : HuntCurve.Quickest(at, _way.Velocity, to, comes, least, most, HuntNumbers.RoundFastest, HuntNumbers.RoundPulls) with { Hangs = hangs };

    // ------------------------------------------------------------------------------------------------- how she has flown

    /// <summary>What she has done from strip to strip in this time in the air: the narrowest and the widest circle, how far she has leant, turned and rolled at most, degrees and degrees a second, and how long each pass took.</summary>
    private sealed class HuntWide
    {
        internal float Least = float.MaxValue, Most, Leans, Turns, Rolls;
        internal readonly List<double> Lasts = [];
        internal double Since;
        /// <summary>Over the last quarter of a second: a single step says little.</summary>
        internal readonly Queue<(double At, float Yaw, float Bank)> Last = [];
    }

    private HuntWide _wide = new();

    private void Watches(HuntWay way, double seconds)
    {
        const double over = 0.25;
        var wide = _wide;
        if (_up is HuntUp.Burns && wide.Since > 0) wide.Lasts.Add(wide.Since);
        if (_up is not (HuntUp.ComesRound or HuntUp.Turns))
        {
            wide.Since = 0;
            wide.Last.Clear();
            return;
        }
        wide.Since += seconds;
        var (goes, bank) = (way.Velocity with { Y = 0 }, way.Bank);
        wide.Last.Enqueue((_in, HuntWay.YawOf(goes), bank));
        if (_in - wide.Last.Peek().At < over || goes.Length() < 10) return;
        var (at, yaw, leant) = wide.Last.Dequeue();
        while (wide.Last.TryPeek(out var next) && _in - next.At > over) wide.Last.Dequeue();
        var turns = (float)(MathF.Abs(HuntWay.Off(yaw, HuntWay.YawOf(goes))) / (_in - at));
        (wide.Leans, wide.Turns, wide.Rolls) = (MathF.Max(wide.Leans, MathF.Abs(bank)), MathF.Max(wide.Turns, turns), MathF.Max(wide.Rolls, (float)(MathF.Abs(bank - leant) / (_in - at))));
        // Only where she is in the middle of a turn: rolling into it she is on every circle there is.
        if (turns < 5 || MathF.Abs(bank - leant) > 0.5f) return;
        var circle = goes.Length() / (turns * MathF.PI / 180);
        (wide.Least, wide.Most) = (MathF.Min(wide.Least, circle), MathF.Max(wide.Most, circle));
    }

    /// <summary>One line for each time in the air: whether there was room for her to fly wide.</summary>
    private void SaysHow()
    {
        var wide = _wide;
        if (wide.Most > 0) _host.Say(FormattableString.Invariant($"up there: she flew circles of {wide.Least:0} to {wide.Most:0} m, leant {wide.Leans:0} degrees at most, turned {wide.Turns:0} and rolled {wide.Rolls:0} degrees a second at most; from strip to strip {string.Join(", ", wide.Lasts.Select(static s => s.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)))} s"));
        _wide = new();
    }
}
