// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// Kiln's calls for the model a living creature is drawn with, which it has from 0.2.0-dev.33.28 on. Nobody else in the mod names one of them, and
/// nothing here but <see cref="Can"/> is called where Kiln doesn't say that it can: there a horse keeps the look of its creature.
/// </summary>
/// <param name="inSight">The creatures this screen draws. Which of them are horses of ours says the model.</param>
/// <param name="came">Another number each time one comes into sight.</param>
internal sealed class LiveLooks(Func<IEnumerable<EntityId>> inSight, Func<int>? came = null) : ILookHost
{
    private static readonly HashSet<string> s_said = [];

    internal static bool Can => Capabilities.Is("visuals.creature_model");

    /// <summary>Kiln doesn't change looks now, and the log says why.</summary>
    internal static bool Off(Logger log)
    {
        var why = Capabilities.Why("visuals.creature_model") ?? "Kiln doesn't say why";
        if (s_said.Add(why)) log.Warn($"A horse keeps the look it has: {why}");
        return false;
    }

    /// <summary>For everybody, from the server: the body is drawn with this model for as long as it lives; null gives it its creature's own again.</summary>
    /// <param name="who">What the log calls the one that keeps its look.</param>
    internal static bool Set(EntityId horse, Guid? model, Logger log, string who = "A horse")
    {
        if (!CreatureModels.Available) return false;
        try
        {
            var body = Creatures.Of(horse);
            body.Model = model is { } look ? GameModelRef.Model(look) : GameModelRef.None;
            return true;
        }
        catch (KeyNotFoundException) { return false; }      // it is gone
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (s_said.Add(who + e.Message)) log.Warn($"{who} keeps the look it has: {e.Message}");
            return false;
        }
    }

    // ------------------------------------------------------------------------------------------------ on each player's own game

    public bool Ready => Can;
    public IEnumerable<EntityId> Horses => inSight();
    public int Came => came?.Invoke() ?? 0;

    public DrawnLook? Read(EntityId horse)
    {
        try
        {
            if (!CreatureModels.TryGet(horse, out var look)) return null;
            return new(look.Model.ModelId, look.Chosen.ModelId, look.State switch
            {
                CreatureModelState.Loading => LookState.Comes,
                CreatureModelState.Refused => LookState.Refused,
                _ => LookState.There,
            }, look.Reason);
        }
        catch (KilnUnavailableException) { return null; }
    }

    public void Listen(Action<EntityId> drawn) => Events.On<CreatureModelChangedEvent>(e => drawn(e.Entity));
}
