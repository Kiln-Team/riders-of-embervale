// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// A thing this mod has put into the world. All it has of it later is a number, and that isn't its own for good: somebody can have cut the thing down meanwhile, or the game let go of it, and the number goes to the
/// next thing that is built, a player's chest for one. Taken away by the number alone that would be gone for good, with all that is in it. So it is looked at first.
/// </summary>
/// <param name="Put">Where it was put.</param>
/// <param name="Was">How it stood there right after that; null: the game couldn't say.</param>
internal sealed record OurThing(EntityId Entity, WorldPosition Put, PlacedProp? Was)
{
    internal static OurThing Of(EntityId thing, WorldPosition put)
    {
        PlacedProp? was = null;
        try { was = Build.Prop(thing); }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { }
        return new(thing, put, was);
    }

    /// <summary>Whether what has its number is still our thing: one of the same kind in the same place. Kiln can take away nothing that it can't describe like this too, so none of ours stays for want of an answer.</summary>
    /// <param name="now">What has the number now; null: nothing.</param>
    internal bool Is(PlacedProp? now) =>
        now is not null && (Was is null ? now.Position.DistanceTo(Put) <= 1.5
            : now.Template == Was.Template && Math.Min(now.Position.DistanceTo(Was.Position), now.Position.DistanceTo(Put)) <= 0.5);

    /// <summary>Its number is somebody else's by now, as far as the game can say.</summary>
    internal bool IsAnothers()
    {
        try { return !Is(Build.Prop(Entity)); }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { return false; }
    }

    /// <summary>Takes it out of the world, and nothing else that has its number.</summary>
    internal void Goes()
    {
        if (Is(Build.Prop(Entity))) Build.RemoveProp(Entity, new BuildOptions { Journal = false });
    }

    /// <summary>
    /// Takes away what an earlier run of the server has left there. As a rule that is nothing: the game saves only what stands in a base. But somebody can have built one round a thing of ours, and then it is there again
    /// after a restart, and nobody knows it any more. Go by their kinds: those are this mod's own, and nobody can build them.
    /// </summary>
    /// <param name="ours">Those that were put there since.</param>
    /// <returns>How many there were.</returns>
    internal static int Clears(WorldPosition about, double within, Func<string, bool> kind, Func<EntityId, bool> ours) =>
        Clears(new WorldPosition(about.X - within, about.Y - within, about.Z - within), new WorldPosition(about.X + within, about.Y + within, about.Z + within), kind, ours);

    private static int Clears(WorldPosition from, WorldPosition to, Func<string, bool> kind, Func<EntityId, bool> ours)
    {
        try { return Clears(Build.Props(from, to, PropFilter.All), kind, ours); }
        catch (Exception e) when (e is KilnUnavailableException or BuildException or InvalidOperationException) { return 0; }
    }

    /// <summary>The same of what somebody has found already.</summary>
    internal static int Clears(IReadOnlyList<PlacedProp> there, Func<string, bool> kind, Func<EntityId, bool> ours)
    {
        var left = Left(there, kind, ours);
        foreach (var one in left) Build.RemoveProp(one, new BuildOptions { Journal = false });
        return left.Count;
    }

    internal static IReadOnlyList<EntityId> Left(IReadOnlyList<PlacedProp> there, Func<string, bool> kind, Func<EntityId, bool> ours) =>
        [.. there.Where(prop => kind(prop.TemplateName) && !ours(prop.Entity)).Select(prop => prop.Entity)];
}
