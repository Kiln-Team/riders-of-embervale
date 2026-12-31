// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>parts.herds.nests. Distances on the ledge are from the nest. In the air they are from the lip.</summary>
internal sealed class NestLife : IPlayLife
{
    public bool Eats => false;
    public bool Leaps => true;
    public double OffersWithin => Ahead + Reach;
    public IEnumerable<string> Things => [Meat];
    public IWildPlay Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with) => new NestMind(this, mind, walk, host);

    internal Perches Perch { get; }
    internal double Search { get; }
    internal double Setback { get; }
    internal double Bite { get; }
    internal double Face { get; }
    /// <summary>So many metres before the edge the wall has to be <see cref="Face"/> lower.</summary>
    internal double Within { get; }
    internal double Drop { get; }
    internal double Room { get; }
    internal double Even { get; }
    internal double Retreat { get; }
    internal double Current { get; }
    internal double Radius { get; }
    internal double Strength { get; }
    internal (double Foot, double Top) Ends { get; }
    internal string Feathers { get; }
    internal string Hollow { get; }

    internal MealLife Meal { get; }
    internal string Meat { get; }
    internal double Ahead { get; }
    internal double Reach { get; }
    internal double Calms { get; }
    internal double Chews { get; }
    internal double Invites { get; }
    internal double Leaves { get; }
    internal WildAct Rests { get; }
    internal WildAct Guards { get; }
    internal WildAct Eating { get; }
    internal WildAct Dips { get; }
    internal WildAct Covers { get; }
    internal WildAct Folds { get; }
    internal WildAct Lowers { get; }
    internal WildAct Raises { get; }
    /// <summary>From standing into the first picture of <see cref="Rests"/>. Null: it only goes over into that.</summary>
    internal WildAct? Settles { get; }
    /// <summary>The middle of its back while it holds the shoulder down, in metres from its feet.</summary>
    public Vector3? Low { get; }

    internal double Out { get; }
    internal double Over { get; }
    internal double Wide { get; }
    internal int Banks { get; }
    internal double Hold { get; }
    internal double Pace { get; }
    internal double Glide { get; }
    internal double Rise { get; }
    internal double Flare { get; }
    internal double Grip { get; }
    internal double Wait { get; }
    internal double Placed { get; }
    internal double Retry { get; }
    internal double Turn { get; }
    internal double Lean { get; }
    internal double Ease { get; }
    internal double Align { get; }
    internal double Lift { get; }

    internal NestLife(MountPart part, MountPart mount)
    {
        Perch = new(mount["parts"]["perches"]);
        var cliff = part["ledge"];
        (Search, Setback, Bite, Face) = (cliff.Number("search"), cliff.Number("setback"), cliff.Number("bite"), cliff.Number("face"));
        Within = cliff.Number("within");
        (Drop, Room, Even, Retreat) = (cliff.Number("drop"), cliff.Number("room"), cliff.Number("even"), cliff.Number("retreat"));
        if (!(Search > Setback && Setback > Room && Room > Bite && Bite > 0 && Drop > Face && Face > 0 && Within >= Bite && Within < Face && Even > 0 && Retreat >= Room))
            throw cliff.Wrong("room", "needs room for both of them and a drop in front");
        var air = part["air"];
        (Current, Radius, Strength, Ends) = (air.Number("ahead"), air.Number("radius"), air.Number("strength"), air.Two("ends"));
        (Feathers, Hollow) = (air.Text("feathers"), air.Text("hollow"));
        Meal = new(part["meal"]);
        var meat = part["meat"];
        (Meat, Ahead, Reach) = (meat.Text("thing"), meat.Number("ahead"), meat.Number("reach"));
        (Calms, Chews, Invites, Leaves) = (meat.Number("calms"), meat.Number("eats"), meat.Number("invites"), meat.Number("leaves"));
        if (!(Ahead > 0 && Reach > 0 && OffersWithin < Setback && Retreat < Leaves && Calms > 0 && Chews > 0 && Invites > 0))
            throw meat.Wrong("ahead", "they need to stand clear of the edge and have time to back off");
        var clips = part["clips"];
        var lengths = mount["made"]["seconds"];
        WildAct Loop(string key) => WildAct.Read(clips.Text(key), lengths, loops: true);
        (Rests, Guards, Eating, Dips) = (Loop("rests"), Loop("guards"), Loop("eats"), Loop("invites"));
        WildAct Once(string key) => WildAct.Read(clips.Text(key), lengths);
        (Covers, Folds, Lowers, Raises) = (Once("covers"), Once("folds"), Once("lowers"), Once("raises"));
        if (Calms < Folds.Seconds) throw meat.Wrong("calms", $"is shorter than {Folds.Name}, which ends the wait");
        // It lies down as it does at home, and the length of that clip stands there.
        if (clips.Text("settles", null) is { } settles) Settles = WildAct.Read(settles, mount["parts"]["home"]["clips"]);
        if (part.Has("low")) Low = part.Place("low");
        var ride = part["ride"];
        (Out, Over, Wide, Banks) = (ride.Number("out"), ride.Number("over"), ride.Number("wide"), ride.Whole("banks"));
        (Hold, Pace, Glide, Rise) = (ride.Number("hold"), ride.Number("pace"), ride.Number("glide"), ride.Number("rise"));
        (Flare, Grip, Wait, Placed, Retry) = (ride.Number("flare"), ride.Number("grip"), ride.Number("wait"), ride.Number("placed"), ride.Number("retry"));
        (Turn, Lean, Ease, Align, Lift) = (ride.Number("turn"), ride.Number("lean"), ride.Number("ease"), ride.Number("align"), ride.Number("lift"));
        if (!(Turn > Hold && Lean is > 0 and < 1 && Ease > 0 && Align is > 0 and < 90 && Lift is > 0 and <= 1 && Strength > 0 && Radius > 0 && Ends.Foot < 0 && Ends.Top > Rise && Rise > 0 && Current - Radius > Flare && Flare > Grip && Grip > Placed && Placed > 0 &&
            Out > Current + Radius && Over > Rise && Wide > Radius && Banks >= 2 && Hold > 0 && Pace > Glide && Glide > 0 && Wait > 0 && Retry > Wait))
            throw ride.Wrong("out", "leave room and time to bank, rise in the column and brake before the lip");
    }
}
