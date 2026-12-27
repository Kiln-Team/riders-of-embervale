// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How the view follows a flying animal at one speed.</summary>
/// <param name="Speed">Metres per second along its way.</param>
/// <param name="Back">Metres the view is farther away than on the ground; below 0 it is nearer.</param>
/// <param name="Opens">Degrees the picture is wider.</param>
/// <param name="Trembles">Metres it trembles.</param>
internal readonly record struct AirView(double Speed, double Back, double Opens, double Trembles = 0);

/// <summary>A short push through the view that is over by itself.</summary>
/// <param name="Up">Metres up.</param>
/// <param name="Back">Metres away from the animal; below 0 towards it.</param>
/// <param name="Rises">Seconds until it is there.</param>
/// <param name="Falls">Seconds until it is gone again.</param>
/// <param name="Side">Metres to the right.</param>
internal readonly record struct AirKick(double Up, double Back, double Rises, double Falls, double Side = 0)
{
    /// <summary>A part of it, as long as all of it.</summary>
    internal AirKick Of(double share) => this with { Up = Up * share, Back = Back * share, Side = Side * share };

    /// <summary>Metres, all ways together.</summary>
    internal double Far => Math.Sqrt(Up * Up + Back * Back + Side * Side);

    /// <summary>How much of it is in the view so long after it began, 0 to 1: the curve Kiln draws it with (Camera.Kick).</summary>
    internal double At(double passed) => passed < 0 || passed >= Rises + Falls ? 0 : passed < Rises ? AirBurst.Smooth(passed, 0, Rises) : 1 - AirBurst.Smooth(passed, Rises, Rises + Falls);

    /// <summary>
    /// One that is on its way can't be called back, but another one can take it out again: this one has caught up with it within so many seconds, and from then on goes down with it. A tenth of it may be left meanwhile.
    /// </summary>
    /// <param name="passed">Seconds since it began.</param>
    internal AirKick Against(double passed, double within)
    {
        var left = Math.Max(0, Rises + Falls - passed);
        // While it still rises the two are up at one time and fall together, to the last centimetre.
        var up = Math.Min(Math.Max(within, Rises - passed), left / 2);
        return Of(-At(passed + up)) with { Rises = up, Falls = left - up };
    }
}

/// <summary>What pushes the view in the air for a moment. The four after the landing only a dragon has: her wings slam open out of a dive, she is over the top of a climb, she throws herself back to stop,
/// and the view stays over her back out of a dive until she has come round. The very last: a wild one falls away from under whoever sits on it.</summary>
internal enum AirPush { None, TakesOff, Beats, Boosts, Hits, Lands, Opens, Tops, Brakes, Stays, Falls }

/// <summary>How she flies, for where the view hangs (<see cref="AirHang"/>).</summary>
/// <param name="Bank">-1 to 1: how far she leans to the right.</param>
/// <param name="Climb">0 to 1, and so is <paramref name="Dive"/>.</param>
/// <param name="Low">0 to 1: fast and close over the ground.</param>
internal readonly record struct AirHung(double Bank, double Climb = 0, double Dive = 0, double Low = 0)
{
    /// <summary>How much of anything there is.</summary>
    internal double Most => Math.Max(Math.Max(Math.Abs(Bank), Low), Math.Max(Climb, Dive));
}

/// <summary>
/// Where the view hangs while something goes on, in metres. Kiln has no camera for that, but pushes add up: one every <paramref name="Every"/> seconds that rises and falls in as many is a smooth curve through what each of them was
/// sent with, that much later. So it is as slow as whatever it hangs on, and nothing is ever switched.
/// </summary>
/// <param name="Bank">Metres to the outside of a turn, leaned over as far as she goes.</param>
/// <param name="Climb">In a steep climb, and <paramref name="Dive"/> in a steep dive: up and back.</param>
/// <param name="Low">Metres up, close over the ground: below 0, and the ground rushes by right under it.</param>
internal readonly record struct AirHang(double Every, double Bank, (double Up, double Back) Climb, (double Up, double Back) Dive, double Low)
{
    internal AirKick Of(in AirHung at) => new(Climb.Up * at.Climb + Dive.Up * at.Dive + Low * at.Low, Climb.Back * at.Climb + Dive.Back * at.Dive, Every, Every, -Bank * at.Bank);
}

/// <summary>
/// The view in the air, as numbers a camera can follow by itself. Speed is felt through it: it opens and falls back, one looks where one flies to, it
/// comes a little after the animal in a turn and leans into it. The mouse stays the player's, and a barrel roll never tilts it. An animal's file has one for
/// whoever wants to feel all of it, and one for whoever gets sick of it (parts.flies.marks.camera).
/// </summary>
/// <param name="BySpeed">By speed, straight lines between them.</param>
/// <param name="Eases">Seconds a change of these takes.</param>
/// <param name="Leads">
/// The view turns about a point so many seconds ahead on its way, at most so many metres, and this eases over so many seconds. So in a sharp turn that point
/// comes after the animal, and on a straight way it doesn't: a lag of its own would take back what it is ahead.
/// </param>
/// <param name="Tilts">Degrees it tilts at 90 degrees of turn a second, at most, and the seconds that takes. By how fast its heading turns, not by its bank.</param>
/// <param name="Beat">With a strong beat, from the moment the wings press on: the animal pulls away from it for as long as they do.</param>
/// <param name="Boost">As a boost begins, with its first stroke: the animal pulls away, and the view comes after it.</param>
/// <param name="TakeOff">As it leaves the ground.</param>
/// <param name="Hit">As it flies into something hard: the animal stops, and the view goes on for a moment.</param>
/// <param name="Landing">As its feet touch.</param>
internal sealed record AirCamera(AirView[] BySpeed, double Eases, (double Seconds, double Most, double Ease) Leads,
    (double Degrees, double Most, double Ease) Tilts, AirKick Beat, AirKick Boost, AirKick TakeOff, AirKick Hit, AirKick Landing)
{
    /// <summary>As her wings slam open out of a dive; as she is over the top of a climb; as she throws herself back; and where it hangs meanwhile. No animal's file has them.</summary>
    internal AirKick Opening { get; init; }
    internal AirKick Top { get; init; }
    internal AirKick Brake { get; init; }
    /// <summary>Over her back, and so for as long as it is said again: one after the other they add up, as <see cref="AirHang"/>.</summary>
    internal AirKick Over { get; init; }
    /// <summary>A knock of the air against her: so many metres up or down, and as many to a side.</summary>
    internal AirKick Knock { get; init; }
    internal AirHang Hangs { get; init; }
    /// <summary>
    /// As a wild one falls away from under them. The view looks at a point ahead on its way (<see cref="Leads"/>), and straight down that point is under it: it would rise in the picture while it falls. So the view stays up
    /// for a moment and then comes after it.
    /// </summary>
    internal AirKick Fall { get; init; }

    internal AirKick Of(AirPush push) => push switch
    {
        AirPush.TakesOff => TakeOff, AirPush.Beats => Beat, AirPush.Boosts => Boost, AirPush.Hits => Hit, AirPush.Lands => Landing, AirPush.Opens => Opening, AirPush.Tops => Top, AirPush.Brakes => Brake, AirPush.Stays => Over, AirPush.Falls => Fall, _ => default,
    };

    /// <summary>What it wants at this speed.</summary>
    internal AirView At(double speed) => new(speed, Row(speed, v => v.Back), Row(speed, v => v.Opens), Row(speed, v => v.Trembles));

    private double Row(double speed, Func<AirView, double> of) => Wings.At([.. BySpeed.Select(v => (v.Speed, of(v)))], speed);

    /// <summary>One view of an animal's file; null where it has none. A kick that isn't there is none, and so are tilts.</summary>
    internal static AirCamera? Read(MountPart? view, Wings wings)
    {
        if (view is null) return null;
        List<AirView> rows = [.. view.Rows("by_speed", 4).Select(r => new AirView(r[0], r[1], r[2], r[3]))];
        // The two that stand at a speed of its wings go with it.
        if (view.Has("boosted")) rows.Add(Stands(wings.Boosted, view.Numbers("boosted", 3)));
        if (view.Has("fastest")) rows.Add(Stands(wings.Fastest, view.Numbers("fastest", 3)));
        AirView[] by = [.. rows.OrderBy(r => r.Speed)];
        // Kiln takes no more, and only rising speeds.
        if (by.Length is < 2 or > 16 || by.Zip(by.Skip(1)).Any(pair => pair.First.Speed >= pair.Second.Speed))
            throw view.Wrong("by_speed", "has to be 2 to 16 rows of speeds that all differ");
        var leads = view.Numbers("leads", 3);
        var tilts = view.Has("tilts") ? view.Numbers("tilts", 3) : [0, 0, 0];
        return new(by, view.Number("eases"), (leads[0], leads[1], leads[2]), (tilts[0], tilts[1], tilts[2]),
            Kick(view, "beat"), Kick(view, "boost"), Kick(view, "takeoff"), Kick(view, "hit"), Kick(view, "landing")) { Fall = Kick(view, "falls") };

        static AirView Stands(double speed, double[] rest) => new(speed, rest[0], rest[1], rest[2]);
    }

    private static AirKick Kick(MountPart view, string name)
    {
        if (!view.Has(name)) return default;
        var kick = view.Numbers(name, 4);
        return new(kick[0], kick[1], kick[2], kick[3]);
    }
}
