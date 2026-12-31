// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>One hit that is about to land, and what becomes of it.</summary>
internal struct SaddleHurtContext
{
    public EntityId Target;
    public EntityId Attacker;
    public EntityId OwnerPlayer;
    public EntityId Source;
    public int Amount, Fire;
    public HitFlags Flags;
    public HitReaction Reaction;
    /// <summary>The game's number of the blow (one bite, swing or arrow), the same on everybody it meets; 0: it has none.</summary>
    public uint Blow;
    public bool Canceled;

    internal readonly bool IsBy(EntityId entity) => Attacker == entity || OwnerPlayer == entity || Source == entity;
}

internal interface ISaddleCombatHost
{
    bool CombatCapabilityAvailable { get; }
    bool HitsAvailable { get; }
    bool TryGetHealth(EntityId entity, out Health health);
    Task<HitResult> Damage(EntityId target, int amount, EntityId attacker, DamageOptions options);
    RideStatus InspectRide(RideSessionId session);
    IDisposable? SubscribeHurt(IReadOnlyList<EntityId> entities, Action<EntityHurtEvent> handler);
    /// <summary>Kiln.Pets lets only creatures of a hostile side hurt a pet.</summary>
    bool CanHurtHorse(EntityId attacker);
    HorseRules Rules { get; }
    void Warn(string message);
}

/// <summary>
/// Hits while somebody rides: the rider can't hurt their own mount, and what hits the rider lands on the horse first. What the horse
/// doesn't take, for whatever reason, stays the rider's: nobody sheds a hit by sitting up. One blow costs the horse once what it does,
/// also when it meets both of them.
/// </summary>
internal sealed class SaddleCombatEngine(ISaddleCombatHost host)
{
    private readonly record struct Pair(RideSessionId Ride, EntityId Rider, EntityId Horse, Func<bool> IsCurrent, Func<double>? Health, Func<EntityId, double>? Lets, HeatStore? Heat);

    private readonly List<Pair> _pairs = [];
    /// <summary>Kiln hands over all hits of a step at once, before any of them counts: what they take of a horse's health together.</summary>
    private readonly Dictionary<EntityId, int> _spokenFor = [];

    /// <summary>One blow at a horse and its rider.</summary>
    private sealed class Blow
    {
        /// <summary>What the horse has lost to it directly (<see cref="OnHorse"/>) and in its rider's stead (<see cref="ForRider"/>), and the raw rider damage absorbed (<see cref="FromRider"/>).</summary>
        internal int OnHorse, ForRider, FromRider;
        /// <summary>What claws or a shell let through of it; null before it has been asked.</summary>
        internal double? Lets;
        /// <summary>Steps since it was last there.</summary>
        internal int Age;
    }

    /// <summary>
    /// The game remembers whom a blow has hit, but not a hit that was canceled: a wolf's bite came again in each of the four or five steps
    /// it lasts, and took 13 from the scorpion each time (lab 75). So what comes step after step is one and the same. What comes again
    /// after a rest, as fire on the ground does, counts anew.
    /// </summary>
    private readonly Dictionary<(uint Blow, EntityId Horse), Blow> _blows = [];
    private const int BlowRests = 6;

    private IDisposable? _hurt;
    private bool _listenAgain, _forwarding;

    internal int TrackedCount => _pairs.Count;
    internal bool HasActiveSubscriptions => _hurt is not null;

    internal void Reset()
    {
        _pairs.Clear();
        _spokenFor.Clear();
        _blows.Clear();
        Listen();
    }

    /// <param name="health">The horse's own (<see cref="HorseBody.Toughness"/>).</param>
    /// <param name="lets">The share of a blow by this enemy that gets through to the two (<see cref="Covering"/>); null: all of it.</param>
    internal void Track(RideSnapshot ride, Func<bool> isCurrent, Func<double>? health = null, Func<EntityId, double>? lets = null, HeatStore? heat = null)
    {
        _pairs.Add(new(ride.Id, ride.Rider, ride.Id.Body, isCurrent, health, lets, heat));
        Listen();
    }

    /// <summary>The ride is over.</summary>
    internal void Forget(RideSessionId ride)
    {
        if (_pairs.RemoveAll(p => p.Ride == ride) > 0) Listen();
    }

    /// <summary>The next step: the horses' health is what it says again.</summary>
    internal void Tick()
    {
        _spokenFor.Clear();
        foreach (var (which, blow) in _blows)
            if (++blow.Age > BlowRests) _blows.Remove(which);
        if (_listenAgain) Listen();
    }

    internal void ProcessHurt(ref SaddleHurtContext hit)
    {
        if (_forwarding || hit.Canceled || hit.Amount <= 0 || (hit.Flags & HitFlags.Healing) != 0) return;
        foreach (var pair in _pairs)
        {
            if (hit.Target != pair.Horse && hit.Target != pair.Rider || !pair.IsCurrent()) continue;
            var status = host.InspectRide(pair.Ride);
            // Only the fire in an attack. No protection from the ground itself, lava or other direct losses.
            if (status == RideStatus.Active && hit.Fire > 0 && pair.Heat is { Stops: > 0 } shield && host.Rules.StoredHeat && host.Rules.HeatShield
                && !hit.Attacker.IsNone && !hit.IsBy(pair.Rider) && !hit.IsBy(pair.Horse))
            {
                hit.Amount -= (int)Math.Round(Math.Min(hit.Amount, hit.Fire) * shield.Stops);
                if (hit.Canceled = hit.Amount <= 0) return;
            }
            // Claws or a shell stand between an enemy and both of them. What gets through goes on as any blow does.
            if (status == RideStatus.Active && !hit.Attacker.IsNone && !hit.IsBy(pair.Rider) && !hit.IsBy(pair.Horse) && pair.Lets is not null)
            {
                var share = Of(hit.Blow, pair.Horse) is { } blow ? blow.Lets ??= pair.Lets(hit.Attacker) : pair.Lets(hit.Attacker);
                if (share < 1)
                {
                    hit.Amount = (int)Math.Round(hit.Amount * share);
                    if (hit.Canceled = hit.Amount <= 0) return;
                }
            }
            if (hit.Target == pair.Horse)
            {
                // Melee swings, arrows, spells, summons. Also in the last steps, while the rider still gets off.
                if (status is RideStatus.Active or RideStatus.Exiting && hit.IsBy(pair.Rider)) hit.Canceled = true;
                else Meets(pair.Horse, ref hit);
            }
            else if (status == RideStatus.Active) MoveToHorse(pair, ref hit);
            return;
        }
    }

    /// <summary>A hit on the horse itself. What it has lost to the same blow in its rider's stead is off.</summary>
    private void Meets(EntityId horse, ref SaddleHurtContext hit)
    {
        var blow = Of(hit.Blow, horse);
        hit.Amount -= blow?.ForRider ?? 0;
        hit.Canceled = hit.Amount <= 0;
        if (hit.Canceled) return;
        var absorbed = Math.Min(hit.Amount, Left(horse));
        if (absorbed <= 0) return;
        if (blow is not null) blow.OnHorse += absorbed;
        SpeakFor(horse, absorbed);
    }

    private int Left(EntityId horse) =>
        host.TryGetHealth(horse, out var health) && !health.Dead && !health.Invulnerable
            ? Math.Max(0, health.Current - _spokenFor.GetValueOrDefault(horse))
            : 0;

    private static int Capacity(long health, double factor) =>
        health <= 0 ? 0 : (int)Math.Min(int.MaxValue, Math.Ceiling(health * factor));

    /// <summary>What is known of that blow at that horse, or null for one without a number.</summary>
    private Blow? Of(uint number, EntityId horse)
    {
        if (number == 0) return null;
        if (!_blows.TryGetValue((number, horse), out var blow)) _blows[(number, horse)] = blow = new Blow();
        blow.Age = 0;
        return blow;
    }

    private void MoveToHorse(in Pair pair, ref SaddleHurtContext hit)
    {
        // Their own bomb or splash, and the horse itself.
        if (hit.IsBy(pair.Rider) || hit.IsBy(pair.Horse)) return;
        // A hit Kiln.Pets would refuse on the horse (a fall, a trap, fire, another player): moved, nobody would take it.
        if (!host.Rules.HorseTakesRidersHits || !host.CanHurtHorse(hit.Attacker) || !host.HitsAvailable) return;
        // A tougher horse (HealthFactor) loses less health to the same hit, so it can take more of it (HorseGuard).
        var factor = Math.Max(0.01, host.Rules.HealthFactor * (pair.Health?.Invoke() ?? 1));
        var blow = Of(hit.Blow, pair.Horse);
        var covered = blow is null ? 0L : (long)blow.FromRider + Capacity(blow.OnHorse, factor);
        var rest = hit.Amount - covered;
        if (rest <= 0)
        {
            hit.Canceled = true;
            return;
        }
        hit.Amount = (int)rest;
        var left = Left(pair.Horse);
        if (left <= 0) return;
        var more = Capacity((long)(blow?.OnHorse ?? 0) + (blow?.ForRider ?? 0) + left, factor) - covered;
        if (more <= 0) return;

        var takes = (int)Math.Min(rest, more);
        Task<HitResult> forwarded;
        _forwarding = true;
        try
        {
            forwarded = host.Damage(pair.Horse, takes, hit.Attacker, new DamageOptions { Source = hit.Source, Reaction = hit.Reaction, PushBack = 0, Aggro = 1f });
        }
        catch (Exception e) when (e is InvalidOperationException or KilnUnavailableException)
        {
            host.Warn($"The horse {pair.Horse} can't take its rider's hit: {e.Message}");
            return;
        }
        finally { _forwarding = false; }
        // Kiln queues a hit, and its task ends in a later step. One that is over already was refused: another mod protects the horse.
        if (forwarded.IsCompleted) return;
        var loses = HorseGuard.Softened(takes, factor);
        SpeakFor(pair.Horse, loses);
        if (blow is not null) (blow.ForRider, blow.FromRider) = (blow.ForRider + loses, blow.FromRider + takes);
        hit.Amount = (int)(rest - takes);
        hit.Canceled = hit.Amount <= 0;
    }

    private void SpeakFor(EntityId horse, int amount) =>
        _spokenFor[horse] = (int)Math.Min(int.MaxValue, (long)_spokenFor.GetValueOrDefault(horse) + amount);

    private void OnHurt(EntityHurtEvent e)
    {
        var hit = new SaddleHurtContext
        {
            Target = e.Target,
            Attacker = e.Attacker,
            OwnerPlayer = e.OwnerPlayer,
            Source = e.Source,
            Amount = e.Amount,
            Fire = e.DamageTypes == 1 << (int)DamageType.Fire ? e.Amount : (e.DamageTypes & 1 << (int)DamageType.Fire) != 0 ? e.DamageByType[DamageType.Fire] : 0,
            Flags = e.Flags,
            Reaction = e.Reaction,
            Blow = e.ImpactId,
            Canceled = e.Canceled,
        };
        ProcessHurt(ref hit);
        if (hit.Canceled) e.Cancel();
        else if (hit.Amount != e.Amount) e.Amount = hit.Amount;
    }

    /// <summary>Hears hits on riders and their horses, and no others.</summary>
    private void Listen()
    {
        IDisposable? next = null;
        _listenAgain = _pairs.Count > 0 && !host.CombatCapabilityAvailable;
        if (_pairs.Count > 0 && !_listenAgain)
        {
            // Low priority lets mods that protect or scale damage decide on a hit before it is moved to the horse.
            try { next = host.SubscribeHurt([.. _pairs.SelectMany(p => (EntityId[])[p.Rider, p.Horse])], OnHurt); }
            catch (KilnUnavailableException e)
            {
                // The one there leaves out a pair that just mounted: try again at the next step.
                _listenAgain = true;
                host.Warn($"The horse can't take its rider's hits now: {e.Message}");
                return;
            }
        }
        // The new one is there before the old one goes: no hit falls in between.
        _hurt?.Dispose();
        _hurt = next;
    }
}
