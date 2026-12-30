// SPDX-License-Identifier: MIT
// The riding keys for a character's first few rides: the server counts them (they stay with the character in this world) and tells
// the rider's game when to show and hide the line.
using Kiln;

namespace WarHorse;

/// <summary>What a character has been shown (saved with the world).</summary>
public sealed class RideRecord
{
    public int RidesWithTips { get; set; }
}

internal sealed class RideTips(NetChannel channel, Logger log, Func<EntityId, Mount?>? mountOf = null)
{
    internal const int Rides = 3;
    private const string Key = "riding-tips";
    /// <summary>The same for flights on one's own dragon.</summary>
    internal const string DragonKey = "dragon-riding-tips";

    internal void Attach()
    {
        HorseEvents.Mounted += OnMounted;
        HorseEvents.Dismounted += OnDismounted;
    }

    internal void Detach()
    {
        HorseEvents.Mounted -= OnMounted;
        HorseEvents.Dismounted -= OnDismounted;
    }

    /// <summary>Counts this ride and says whether it still gets the tips.</summary>
    internal static bool Count(RideRecord record)
    {
        if (record.RidesWithTips >= Rides) return false;
        record.RidesWithTips++;
        return true;
    }

    /// <summary>The message sent to a rider who just mounted <paramref name="mount"/>.</summary>
    internal static RideTipsMessage ShowFor(Mount? mount) => new(true, mount?.Key ?? "");

    /// <summary>Counts this ride and returns the tips message for <paramref name="horse"/>, or null once enough rides were shown.</summary>
    internal RideTipsMessage? OnMountedMessage(RideRecord record, EntityId horse) =>
        Count(record) ? ShowFor(mountOf?.Invoke(horse)) : null;

    private void OnMounted(HorseMoment moment)
    {
        if (moment.Rider.IsNone) return;
        try
        {
            if (OnMountedMessage(CharacterData.Get<RideRecord>(moment.Rider, Key), moment.Horse) is { } message)
                channel.SendTo(moment.Rider, message);
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidDataException)
        {
            log.Warn($"War Horse riding tips: {e.Message}");
        }
    }

    private void OnDismounted(HorseMoment moment)
    {
        if (!moment.Rider.IsNone) channel.SendTo(moment.Rider, new RideTipsMessage(false));
    }
}
