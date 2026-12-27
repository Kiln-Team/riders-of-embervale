// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Somebody in the saddle, and what the animal under them wears.</summary>
/// <param name="Lies">The animal lies low: from farther than so many metres nobody notices the two (<see cref="Cover.Hides"/>); null: it doesn't.</param>
internal readonly record struct Mounted(EntityId Rider, EntityId Horse, string? Armor, double? Lies = null);

/// <summary>A creature that fights players, seen from a rider.</summary>
/// <param name="Distance">Metres to the rider.</param>
/// <param name="Sees">Metres from which it notices a player now, by day or by night.</param>
/// <param name="Target">Whom it goes for; none when it has nobody.</param>
internal readonly record struct Watcher(EntityId Foe, double Distance, double Sees, EntityId Target);

/// <summary>What <see cref="ArmorPowers"/> needs of the game.</summary>
internal interface IPowersHost
{
    HorseRules Rules { get; }
    /// <summary>Puts the status of this armour on the rider, or gives the one that is there so many seconds again.</summary>
    void Show(EntityId rider, string armor, double seconds);
    bool TryGetHealth(EntityId entity, out Health health);
    void Heal(EntityId entity, int amount);
    IEnumerable<Watcher> Watchers(EntityId rider, double within);
    /// <summary>For so many seconds this creature doesn't take that player or horse for an enemy.</summary>
    void Overlook(EntityId foe, EntityId whom, double seconds);
    /// <summary>It is as the game has it again.</summary>
    void Notice(EntityId foe, EntityId whom);
    /// <summary>Tells who dealt a blow, player or horse, until it is disposed.</summary>
    IDisposable ListenForBlows(Action<EntityId> by);
}

/// <summary>
/// What a legendary armour does for whoever is in the saddle of the animal that wears it: the paladin's heals, the arch-mage's brings mana back
/// faster, the rogue's lets foes notice the rider later, the shroud's gives time in the Shroud. Each is a short status that is renewed while the
/// rider sits (<c>blocks/powers.json</c>), so it ends by itself a few seconds after they got off, left or fell, and nothing has to be taken away.
/// Mana and Shroud time are the status's own numbers. The other two are done here, and with the rogue's the same looking away for an animal that
/// lies low, whatever it wears.
/// </summary>
internal sealed class ArmorPowers(IPowersHost host)
{
    private const string Paladin = "l1", Rogue = "l3";

    /// <summary>Seconds a status lasts, and after how many it is renewed.</summary>
    internal const double Lasts = 8, Renews = 3;
    /// <summary>The paladin's gives back this share of the rider's health, every so many seconds. The game's own attribute for it can't do that: it is
    /// a number of points whatever health somebody has, and it stops after each hit.</summary>
    internal const double HealShare = 0.01, HealsEvery = 2;
    /// <summary>From this share of its usual distance on a creature notices the rogue's rider.</summary>
    internal const double NoticedFrom = 2 / 3.0;
    /// <summary>Seconds in which everybody sees a rogue who has struck.</summary>
    internal const double SeenAfterABlow = 10;
    /// <summary>How often the rogue's looks around, how long a creature then overlooks the rider, and from how many metres before it could see
    /// them: a gallop covers seven between two looks.</summary>
    internal const double LooksEvery = 0.5, OverlooksFor = 2, Before = 10;
    /// <summary>The game looks for enemies no farther than this.</summary>
    internal const double Farthest = 64;
    /// <summary>Seconds an animal lies low before those who go for the two have lost them.</summary>
    internal const double LosesAfter = 1.5;

    private sealed class Rider(EntityId horse, string? armor)
    {
        internal EntityId Horse { get; } = horse;
        internal string? Armor { get; } = armor;
        internal double Shows, Looks, Seen;
        /// <summary>How near one has to be while their animal lies low, and for how long it has.</summary>
        internal double? Lies;
        internal double Low;
        internal double Heals = HealsEvery;
        /// <summary>Who overlooks them, and until when.</summary>
        internal readonly Dictionary<EntityId, double> OverlookedBy = [];
    }

    private readonly Dictionary<EntityId, Rider> _riders = [];
    private IDisposable? _blows;
    private double _now;

    /// <summary>The block of the status in <c>blocks/powers.json</c>.</summary>
    internal static string StatusOf(string armor) => "armor-power-" + armor;

    /// <summary>Those who sit in the saddle now: not who still climbs up, and not who is getting off.</summary>
    internal static IEnumerable<Mounted> Sitting(IEnumerable<Ride> rides) =>
        rides.Where(r => r is { Sat: true, Fallen: false, Phase: RidePhase.Seated or RidePhase.Stopping, Snapshot.Status: RideStatus.Active } && r.IsCurrent())
            .Select(r => new Mounted(r.Rider, r.Horse.Horse, r.Horse.Worn?.Armor, r.LiesLow));

    internal void Tick(IEnumerable<Mounted> mounted, double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return;
        _now += seconds;
        var powers = host.Rules.ArmorPowers;
        bool Does(string? armor) => powers && HorseArmors.Find(armor)?.PowerKey is not null;
        var sit = mounted.Where(m => m.Lies is not null || Does(m.Armor)).ToArray();
        foreach (var (player, rider) in _riders.ToArray())
        {
            if (Array.Exists(sit, m => m.Rider == player && m.Horse == rider.Horse && m.Armor == rider.Armor)) continue;
            NoticeAgain(player, rider);
            _riders.Remove(player);
        }
        foreach (var one in sit)
        {
            if (!_riders.TryGetValue(one.Rider, out var rider)) _riders[one.Rider] = rider = new(one.Horse, one.Armor);
            var does = Does(rider.Armor) ? rider.Armor : null;
            if (does is not null && (rider.Shows -= seconds) <= 0)
            {
                rider.Shows = Renews;
                host.Show(one.Rider, does, Lasts);
            }
            if (does == Paladin) Heals(one.Rider, rider, seconds);
            // Up again: whoever looked past them for that sees them as the game has it.
            if (rider.Lies is not null && one.Lies is null)
            {
                NoticeAgain(one.Rider, rider);
                (rider.Low, rider.Looks) = (0, 0);
            }
            rider.Lies = one.Lies;
            if (one.Lies is not null || does == Rogue) Hides(one.Rider, rider, seconds);
        }
        var hides = _riders.Values.Any(r => r.Lies is not null || r.Armor == Rogue);
        if (hides) _blows ??= host.ListenForBlows(Struck);
        else StopListening();
    }

    internal void Reset()
    {
        foreach (var (player, rider) in _riders) NoticeAgain(player, rider);
        _riders.Clear();
        StopListening();
    }

    private void StopListening()
    {
        _blows?.Dispose();
        _blows = null;
    }

    private void Heals(EntityId player, Rider rider, double seconds)
    {
        // Counted from the moment they sit, so that getting on and off again heals nobody.
        if ((rider.Heals -= seconds) > 0) return;
        rider.Heals += HealsEvery;
        // A heal would bring a player who is down back to their feet.
        if (host.TryGetHealth(player, out var health) && health is { Dead: false, Current: > 0 } && health.Current < health.Max)
            host.Heal(player, Math.Max(1, (int)Math.Round(health.Max * HealShare)));
    }

    /// <summary>Who strikes out of hiding is seen, and so is one whose horse does.</summary>
    private void Struck(EntityId by)
    {
        if (by.IsNone) return;
        foreach (var (player, rider) in _riders)
            if (player == by || rider.Horse == by) rider.Seen = SeenAfterABlow;
    }

    private void Hides(EntityId player, Rider rider, double seconds)
    {
        if (rider.Seen > 0)
        {
            (rider.Seen, rider.Low) = (rider.Seen - seconds, 0);
            NoticeAgain(player, rider);
            return;
        }
        rider.Low += seconds;
        if ((rider.Looks -= seconds) > 0) return;
        rider.Looks = LooksEvery;
        foreach (var (foe, until) in rider.OverlookedBy.ToArray())
            if (until <= _now) rider.OverlookedBy.Remove(foe);
        foreach (var one in host.Watchers(player, Farthest).ToArray())
        {
            // Whoever goes for them already has noticed them. Nobody forgets an enemy for an armour; one that lies low is lost after a moment.
            var noticed = one.Target == player || one.Target == rider.Horse;
            var unseen = rider.Lies is { } near ? one.Distance > near && (noticed ? rider.Low >= LosesAfter : one.Distance < one.Sees + Before)
                : !noticed && one.Distance > one.Sees * NoticedFrom && one.Distance < one.Sees + Before;
            if (unseen)
            {
                rider.OverlookedBy[one.Foe] = _now + OverlooksFor;
                host.Overlook(one.Foe, player, OverlooksFor);
                host.Overlook(one.Foe, rider.Horse, OverlooksFor);
            }
            else if (rider.OverlookedBy.Remove(one.Foe)) NoticeAgain(one.Foe, player, rider);
        }
    }

    private void NoticeAgain(EntityId player, Rider rider)
    {
        foreach (var (foe, until) in rider.OverlookedBy)
            if (until > _now) NoticeAgain(foe, player, rider);
        rider.OverlookedBy.Clear();
    }

    private void NoticeAgain(EntityId foe, EntityId player, Rider rider)
    {
        host.Notice(foe, player);
        host.Notice(foe, rider.Horse);
    }
}
