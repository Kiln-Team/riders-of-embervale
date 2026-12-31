// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>All rates and costs are shares of one full store. Time in seconds, distance in metres.</summary>
internal sealed class Heat
{
    internal sealed record Prints(double Cost, double Seconds, int Limit, double Radius, double Strength, string Mark, string Embers, string Sound);
    internal sealed record Protection(double Cost, double Seconds, double Again, double Stops, string Effect);
    internal sealed record Column(double Cost, double Seconds, double Height, double Radius, double Strength, string Effect);

    internal double Moves { get; }
    internal double Warms { get; }
    internal double Cools { get; }
    internal double Wet { get; }
    internal double Near { get; }
    internal int Lava { get; }
    internal double Bank { get; }
    internal readonly record struct Foot(double At, double Right, double Ahead);
    internal sealed record Loop(double Seconds, Foot[] Feet);
    internal IReadOnlyDictionary<string, Loop> Plants { get; }
    internal Prints Trail { get; }
    internal Protection Shield { get; }
    internal Column Draft { get; }

    internal HeatPoses Poses { get; }

    internal Heat(MountPart part, MountPart mount)
    {
        Poses = new(mount["made"]["seconds"]);
        Moves = Positive(part, "moving");
        Warms = Positive(part, "vent");
        if (Warms <= Moves) throw part.Wrong("vent", "has to warm faster than moving");
        Cools = Positive(part, "water");
        Wet = Positive(part, "depth");
        Near = Positive(part, "near");
        Lava = part.Whole("lava");
        if (Lava is < 1 or > 127) throw part.Wrong("lava", "has to be a terrain cell");
        Bank = Positive(part, "bank");

        var plants = part["plants"];
        Dictionary<string, Loop> loops = [];
        foreach (var clip in plants.Names.Where(name => name != "comment"))
        {
            var loop = plants[clip];
            var seconds = Positive(loop, "seconds");
            var feet = loop.Rows("feet", 3).Select(row => new Foot(row[0], row[1], row[2])).ToArray();
            if (feet.Length == 0 || feet.Any(foot => foot.At < 0 || foot.At >= seconds)) throw loop.Wrong("feet", "needs landings within the clip");
            loops.Add(clip, new(seconds, feet));
        }
        if (loops.Count == 0) throw part.Wrong("plants", "needs at least one clip");
        Plants = loops;

        var trail = part["trail"];
        Trail = new(Share(trail, "cost"), Positive(trail, "seconds"), trail.Whole("limit"), Positive(trail, "radius"),
            Positive(trail, "strength"), trail.Text("mark"), trail.Text("embers"), trail.Text("sound"));
        if (Trail.Limit is < 1 or > EmberTrail.Most) throw trail.Wrong("limit", $"has to be 1 to {EmberTrail.Most}");
        var shield = part["shield"];
        Shield = new(Share(shield, "cost"), Positive(shield, "seconds"), Positive(shield, "again"), Share(shield, "stops"), shield.Text("effect"));
        if (Shield.Again < Shield.Seconds) throw shield.Wrong("again", "has to last at least as long as the shield");
        var draft = part["updraft"];
        Draft = new(Share(draft, "cost"), Positive(draft, "seconds"), Positive(draft, "height"), Positive(draft, "radius"),
            Positive(draft, "strength"), draft.Text("effect"));
    }

    private static double Positive(MountPart part, string name) => part.Number(name) is > 0 and var value ? value : throw part.Wrong(name, "has to be positive");
    private static double Share(MountPart part, string name) => Positive(part, name) is <= 1 and var value ? value : throw part.Wrong(name, "can't exceed a full store");
}
