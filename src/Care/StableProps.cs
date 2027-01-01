// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// The stable pieces and trough fillings in a box, looked for by their own templates. <c>Build.Props</c> reads all there is to know about every object near the box before anybody can ask which of them are
/// ours: 24 to 39 ms with a thousand objects near, 43 to 64 with two thousand (a lab, 31 December). By its template Kiln finds a thing in one walk over the entity list, and only what is ours is read: 2 to
/// 7 ms for all of them. What is asked again and again in a base is looked for beside the step altogether (<see cref="PropSearch"/>).
/// </summary>
internal static class StableProps
{
    private const int Most = 4096;
    private static readonly Dictionary<string, Guid> s_ids = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>All of <paramref name="templates"/> whose position is in the box, one template after the other, the nearest to its middle first.</summary>
    /// <param name="filter">Placed or Saved, as for <c>Build.Props</c>.</param>
    internal static IReadOnlyList<PlacedProp> In(WorldPosition min, WorldPosition max, IReadOnlyList<string> templates, PropFilter filter)
    {
        if (!Capabilities.Is("spawn.entities") || Ids(templates) is not { } ids)
            return [.. Build.Props(min, max, filter).Where(p => templates.Contains(p.TemplateName, StringComparer.OrdinalIgnoreCase))];
        var (middle, reach) = Round(min, max);
        var needs = Needs(filter);
        List<PlacedProp> found = [];
        foreach (var id in ids)
            foreach (var entity in Spawn.Find(id, middle, reach, Most))
                if (Build.Prop(entity) is { } prop && (prop.Flags & needs) == needs && Holds(min, max, prop.Position))
                    found.Add(prop);
        return found;
    }

    /// <summary>The same of entities that somebody else has found (<see cref="PropSearch"/>): as each of them is in this step, and each once.</summary>
    internal static List<PlacedProp> Of(IEnumerable<EntityId> entities, WorldPosition min, WorldPosition max, IReadOnlyList<string> templates, PropFilter filter)
    {
        var needs = Needs(filter);
        List<PlacedProp> found = [];
        HashSet<EntityId> read = [];
        foreach (var entity in entities)
            if (read.Add(entity) && Build.Prop(entity) is { } prop && (prop.Flags & needs) == needs && Holds(min, max, prop.Position) &&
                templates.Contains(prop.TemplateName, StringComparer.OrdinalIgnoreCase))
                found.Add(prop);
        return found;
    }

    /// <summary>The ball round a box.</summary>
    internal static (WorldPosition Middle, double Reach) Round(WorldPosition min, WorldPosition max)
    {
        var middle = new WorldPosition((min.X + max.X) / 2, (min.Y + max.Y) / 2, (min.Z + max.Z) / 2);
        return (middle, middle.DistanceTo(max) + 0.01);
    }

    internal static bool Holds(WorldPosition min, WorldPosition max, WorldPosition at) =>
        at.X >= min.X && at.X <= max.X && at.Y >= min.Y && at.Y <= max.Y && at.Z >= min.Z && at.Z <= max.Z;

    internal static PropFlags Needs(PropFilter filter) =>
        (filter.HasFlag(PropFilter.Placed) ? PropFlags.Placed : 0) | (filter.HasFlag(PropFilter.Saved) ? PropFlags.Saved : 0);

    /// <summary>Null while Kiln doesn't know one of them yet.</summary>
    internal static Guid[]? Ids(IReadOnlyList<string> templates)
    {
        var ids = new Guid[templates.Count];
        for (var i = 0; i < ids.Length; i++)
        {
            if (!s_ids.TryGetValue(templates[i], out ids[i]))
            {
                if (Spawn.Lookup(templates[i]) is not { } known || !string.Equals(known.Name, templates[i], StringComparison.OrdinalIgnoreCase)) return null;
                s_ids[templates[i]] = ids[i] = known.Id;
            }
        }
        return ids;
    }
}
