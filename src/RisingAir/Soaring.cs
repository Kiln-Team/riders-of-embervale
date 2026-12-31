// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How much rising air open wings catch (parts.flies.soars_in_air).</summary>
internal sealed class Soaring
{
    internal double Straight { get; }
    internal double Bank { get; }
    internal double Steady { get; }
    internal double Ease { get; }
    internal (double From, double To) Dives { get; }
    internal (double From, double To) Feels { get; }
    internal Ridge Ridge { get; }

    internal Soaring(MountPart air)
    {
        Straight = air.Number("straight");
        Bank = air.Number("bank");
        if (Straight is < 0 or >= 1) throw air.Wrong("straight", "has to be between 0 and 1, below 1");
        if (Bank is <= 0 or > 1) throw air.Wrong("bank", "has to be above 0 and at most 1");
        Steady = Positive(air, "steady");
        Ease = Positive(air, "ease");
        Dives = air.Two("dives");
        if (Dives.From < 0 || Dives.To <= Dives.From || Dives.To > 90) throw air.Wrong("dives", "needs two rising angles from 0 to 90");
        Feels = air.Two("feels");
        if (Feels.From <= 0 || Feels.From >= Feels.To) throw air.Wrong("feels", "needs two rising positive speeds");
        var ridge = air["ridge"];
        Ridge = new(Positive(ridge, "span"), Positive(ridge, "rise"), Positive(ridge, "above"),
            Positive(ridge, "radius"), Positive(ridge, "strength"), Positive(ridge, "seconds"),
            new(ridge.Text("effect"), Positive(ridge, "lasts")), Positive(ridge, "every"));
        if (Ridge.Rise + Ridge.Above > Kiln.Queries.MaxRayLength - 1) throw ridge.Wrong("above", "puts the crest beyond a single look");
    }

    private static double Positive(MountPart part, string name) =>
        part.Number(name) is > 0 and var value ? value : throw part.Wrong(name, "has to be more than 0");
}

internal sealed record Ridge(double Span, double Rise, double Above, double Radius, double Strength, double Seconds, AirEffect Mark, double Every);
