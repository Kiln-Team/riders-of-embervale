// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="HorseEffectDirector"/> needs of the game. Tests put their own in its place.</summary>
internal interface IEffectStage
{
    EntityTransform? TransformOf(EntityId entity);
    /// <summary>Where this player's fallen horse lies; null once it is up, rests at home, or the player left.</summary>
    WorldPosition? LiesAt(EntityId owner);
    /// <summary>The body of this player's horse while it is out, or none.</summary>
    EntityId HorseOf(EntityId owner);
    bool IsArmoured(EntityId entity);
    /// <summary>Every effect gets a <paramref name="lifetime"/>: should its stop never arrive, it still ends.</summary>
    VfxHandle PlayAt(string look, WorldPosition at, double yawDegrees, float count, TimeSpan lifetime);
    VfxHandle PlayOn(string look, EntityId entity, float count, TimeSpan lifetime);
    void Stop(VfxHandle handle);
}

/// <summary>
/// Which effect plays at which moment, and when it ends. It knows nothing of the game but the moments it is told and the seconds that pass.
/// Everything runs on the server's tick thread.
/// </summary>
internal sealed class HorseEffectDirector(IEffectStage stage, Func<EffectsAmount> amount)
{
    /// <summary>An announced horse that takes longer than this is not the one that was announced.</summary>
    internal const double AnnouncedFor = 4;
    /// <summary>The trail hangs on the horse's body. Kiln.Pets makes that beside its owner, it is moved to its place some steps later, and the
    /// players' games follow a moment after the server. Until then the flames hide it.</summary>
    internal const double TrailAfter = 0.3;
    /// <summary>A horse this near the place that was announced has come.</summary>
    internal const double AtItsPlace = 12;
    /// <summary>The fall and its dust come first.</summary>
    internal const double EmbersAfterFall = 2;
    /// <summary>The embers over a fallen horse are played anew this often: who comes later sees them too, and none can stay behind.</summary>
    internal const double EmbersAgain = 12, EmbersOverlap = 1.5;
    /// <summary>How often it is asked whether a fallen horse still lies there.</summary>
    internal const double LookAgain = 0.5;
    /// <summary>Where a horse was is known this long after its body went.</summary>
    internal const double Remembered = 5;
    /// <summary>One body shows a blow at most this often.</summary>
    internal const double StruckAgain = 0.25;
    /// <summary>Blows shown at once, of all horses together. More would only be more dust in the same place.</summary>
    internal const int MostBlows = 16;
    /// <summary>What <see cref="EffectsAmount.Reduced"/> leaves.</summary>
    internal const float ReducedCount = 0.5f;

    /// <summary>How long each look lasts, its last particle included (blocks/vfx.json; VfxBlockTests holds them together).</summary>
    internal static readonly IReadOnlyDictionary<string, double> Lasts = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        [HorseLooks.ArriveGather] = 2.2, [HorseLooks.ArriveBurst] = 1.7, [HorseLooks.ArriveTrail] = 3.0, [HorseLooks.LeaveScatter] = 1.5,
        [HorseLooks.DownedEmbers] = EmbersAgain + EmbersOverlap, [HorseLooks.ReviveRise] = 3.1, [HorseLooks.TrampleHit] = 1.4, [HorseLooks.BlowHit] = 1.0, [HorseLooks.SteelSparks] = 0.6,
        [HorseLooks.CrashDust] = 2.8,
    };

    /// <param name="Of">Whose it is: it ends with this horse, or, over a fallen one, when this owner's horse is up.</param>
    private readonly record struct Running(VfxHandle Handle, EntityId Of, double Until, bool Blow);
    private readonly record struct Coming(EntityId Horse, double Due, bool Announced, double Trail);
    private readonly record struct Fallen(EntityId Owner, double YawDegrees, double Look, double Again);

    private readonly List<Running> _running = [];
    private readonly List<Coming> _coming = [];
    private readonly List<Fallen> _fallen = [];
    private readonly Dictionary<EntityId, (WorldPosition At, double When)> _announced = [];  // by owner
    private readonly Dictionary<EntityId, double> _struck = [];     // what was hit -> when
    private readonly Dictionary<EntityId, (EntityTransform At, double When)> _seen = [];  // a horse -> where it was last
    private double _now;

    /// <summary>Effects that were started and have not ended yet.</summary>
    internal int Alive => _running.Count;
    /// <summary>A horse came, goes, fell or was helped up, there: what it wears may have something of its own to show (<see cref="ArmorMoments"/>).</summary>
    internal Action<EntityId, ArmorMoment, EntityTransform?> Tells { get; init; } = static (_, _, _) => { };

    internal void Listen()
    {
        HorseEvents.Arriving += Arriving;
        HorseEvents.Arrived += Arrived;
        HorseEvents.Leaving += Leaving;
        HorseEvents.BlowLanded += BlowLanded;
        HorseEvents.Crashed += Crashed;
        HorseEvents.Downed += Downed;
        HorseEvents.Revived += Revived;
    }

    internal void Stop()
    {
        HorseEvents.Arriving -= Arriving;
        HorseEvents.Arrived -= Arrived;
        HorseEvents.Leaving -= Leaving;
        HorseEvents.BlowLanded -= BlowLanded;
        HorseEvents.Crashed -= Crashed;
        HorseEvents.Downed -= Downed;
        HorseEvents.Revived -= Revived;
        Forget();
    }

    /// <summary>A world ended, or the mod unloads: every effect that still runs ends, and the entity ids mean nothing any more.</summary>
    internal void Forget()
    {
        StopAll();
        _coming.Clear();
        _announced.Clear();
        _struck.Clear();
        _seen.Clear();
        _fallen.Clear();
    }

    /// <summary>Lets <paramref name="seconds"/> pass, plays what is due and ends what is over.</summary>
    internal void Advance(double seconds)
    {
        _now += seconds;
        _running.RemoveAll(r => r.Until <= _now);
        if (amount() == EffectsAmount.Off && Alive > 0) StopAll();
        foreach (var (horse, seen) in _seen.ToArray())
        {
            if (stage.TransformOf(horse) is { } at) _seen[horse] = (at, _now);
            else if (_now - seen.When > Remembered) _seen.Remove(horse);
        }
        for (var i = _coming.Count - 1; i >= 0; i--) Come(i);
        for (var i = _fallen.Count - 1; i >= 0; i--) Lie(i);
        foreach (var (owner, said) in _announced.ToArray()) Fetch(owner, said.At, said.When);
        Forgive(_struck, StruckAgain);
    }

    // ------------------------------------------------------------------------------------------------- coming and going

    /// <summary>Embers run together where the horse will stand in <see cref="HorseEvents.ArrivalLead"/> seconds.</summary>
    private void Arriving(EntityId owner, WorldPosition at, double yawDegrees)
    {
        if (!Play(HorseLooks.ArriveGather, at, yawDegrees, EntityId.None).IsNone) _announced[owner] = (at, _now);
    }

    /// <summary>A horse that was out but far off is moved to the announced place: no body is made, so nobody says Arrived.</summary>
    private void Fetch(EntityId owner, WorldPosition at, double when)
    {
        if (_now - when > AnnouncedFor) _announced.Remove(owner);
        else if (_now - when >= HorseEvents.ArrivalLead + TrailAfter && stage.HorseOf(owner) is { IsNone: false } horse &&
            stage.TransformOf(horse) is { } body && body.Position.DistanceTo(at) <= AtItsPlace)
        {
            _announced.Remove(owner);
            Trail(horse);
        }
    }

    private void Arrived(HorseMoment m)
    {
        GetUp(m.Owner);
        if (stage.TransformOf(m.Horse) is { } at) _seen[m.Horse] = (at, _now);
        // Not yet: a horse that is helped up says Arrived first and Revived right after, and has a look of its own.
        _coming.RemoveAll(c => c.Horse == m.Horse);
        if (m.OnTheSpot) return;
        _coming.Add(new(m.Horse, _now, _announced.Remove(m.Owner), _now + TrailAfter));
    }

    private void Come(int i)
    {
        var horse = _coming[i];
        if (stage.TransformOf(horse.Horse) is not { } at)
        {
            if (_now - horse.Due > 1) _coming.RemoveAt(i);
            return;
        }
        if (!horse.Announced)
        {
            Play(HorseLooks.ArriveBurst, at.Position, at.YawDegrees, horse.Horse);
            horse = _coming[i] = horse with { Announced = true };
        }
        if (_now < horse.Trail) return;
        _coming.RemoveAt(i);
        Trail(horse.Horse);
    }

    private void Trail(EntityId horse)
    {
        Tells(horse, ArmorMoment.Arrive, stage.TransformOf(horse));
        if (Count is { } count) Keep(stage.PlayOn(HorseLooks.ArriveTrail, horse, count, Seconds(HorseLooks.ArriveTrail)), HorseLooks.ArriveTrail, horse);
    }

    private void Leaving(HorseMoment m)
    {
        var at = stage.TransformOf(m.Horse) ?? Last(m.Horse);
        if (at is not null && !m.OnTheSpot) Tells(m.Horse, ArmorMoment.Leave, at);
        Gone(m.Horse);
        GetUp(m.Owner);
        if (at is { } there && !m.OnTheSpot) Play(HorseLooks.LeaveScatter, there.Position, there.YawDegrees, EntityId.None);
    }

    /// <summary>The horse's body is no more: what hangs on it ends with it.</summary>
    private void Gone(EntityId horse)
    {
        _seen.Remove(horse);
        _coming.RemoveAll(c => c.Horse == horse);
        End(horse);
    }

    // ------------------------------------------------------------------------------------------------- falling and rising

    private void Downed(HorseMoment m)
    {
        var at = stage.TransformOf(m.Horse) ?? Last(m.Horse);
        var yaw = at?.YawDegrees ?? 0;
        if (at is not null) Tells(m.Horse, ArmorMoment.Down, at);
        Gone(m.Horse);
        GetUp(m.Owner);
        var due = _now + EmbersAfterFall;
        if (!m.Owner.IsNone) _fallen.Add(new(m.Owner, yaw, due, due));
    }

    private void Lie(int i)
    {
        var horse = _fallen[i];
        if (_now < horse.Look) return;
        if (stage.LiesAt(horse.Owner) is not { } at)
        {
            GetUp(horse.Owner);
            return;
        }
        horse = horse with { Look = _now + LookAgain };
        // Not played (switched off, nobody near): asked again at the next look.
        if (_now >= horse.Again && !Play(HorseLooks.DownedEmbers, at, horse.YawDegrees, horse.Owner).IsNone)
            horse = horse with { Again = _now + EmbersAgain };
        _fallen[i] = horse;
    }

    /// <summary>The owner's horse lies there no more.</summary>
    private void GetUp(EntityId owner)
    {
        if (_fallen.RemoveAll(f => f.Owner == owner) > 0) End(owner);
    }

    private void Revived(HorseMoment m)
    {
        GetUp(m.Owner);
        _coming.RemoveAll(c => c.Horse == m.Horse);
        if (stage.TransformOf(m.Horse) is not { } at) return;
        Play(HorseLooks.ReviveRise, at.Position, at.YawDegrees, m.Horse);
        Tells(m.Horse, ArmorMoment.Up, at);
    }

    // ------------------------------------------------------------------------------------------------- blows

    /// <summary>Kiln has no word for armour; the game puts it in a creature's name (Enemy_Vukah_Melee_Elite_Armored).</summary>
    internal static bool NamesArmour(string? template) =>
        template is not null && template.Contains("Armored", StringComparison.OrdinalIgnoreCase) &&
        !template.Contains("Unarmored", StringComparison.OrdinalIgnoreCase);

    private void BlowLanded(HorseMoment m, HorseBlow blow, EntityId target, float speed)
    {
        if (_struck.TryGetValue(target, out var at) && _now - at < StruckAgain || _running.Count(r => r.Blow) >= MostBlows) return;
        var horse = stage.TransformOf(m.Horse);
        // What was struck may be gone by now (a killed creature): then it stood where the blow went.
        var place = stage.TransformOf(target)?.Position ?? (horse is { } h ? Ahead(h, blow == HorseBlow.Kick ? -2.3 : 1.6) : null);
        if (place is not { } there) return;
        _struck[target] = _now;
        var yaw = horse?.YawDegrees ?? 0;
        if (blow == HorseBlow.Trample)
        {
            Play(HorseLooks.TrampleHit, there, yaw, EntityId.None, Math.Clamp(speed / 12f, 0.5f, 1f));
            return;
        }
        // On the side of the body that the hooves hit, not inside it.
        if (horse is { } body) there = Towards(there, body.Position, 0.35);
        there = there with { Y = there.Y + 1.1 };
        Play(HorseLooks.BlowHit, there, yaw, EntityId.None);
        if (stage.IsArmoured(target)) Play(HorseLooks.SteelSparks, there, yaw, EntityId.None);
    }

    /// <summary>A pegasus flew into something: the dust of it, and the dirt its hooves tear up.</summary>
    private void Crashed(HorseMoment m, float speed, bool shows)
    {
        if (shows || stage.TransformOf(m.Horse) is not { } body) return;
        Play(HorseLooks.CrashDust, body.Position, body.YawDegrees, EntityId.None);
        Play(HorseLooks.TrampleHit, Ahead(body, 1.2) ?? body.Position, body.YawDegrees, EntityId.None, Math.Clamp(speed / 30f, 0.5f, 1f));
    }

    private static WorldPosition? Ahead(EntityTransform from, double metres)
    {
        var yaw = from.YawDegrees * Math.PI / 180;
        var p = from.Position;
        return new WorldPosition(p.X + Math.Sin(yaw) * metres, p.Y, p.Z + Math.Cos(yaw) * metres);
    }

    private static WorldPosition Towards(WorldPosition from, WorldPosition to, double metres)
    {
        double x = to.X - from.X, z = to.Z - from.Z, far = Math.Sqrt(x * x + z * z);
        return far <= metres ? from : new WorldPosition(from.X + x / far * metres, from.Y, from.Z + z / far * metres);
    }

    // ------------------------------------------------------------------------------------------------- playing

    /// <summary>How many of an effect's particles are wanted; null for none at all.</summary>
    private float? Count => amount() switch { EffectsAmount.Off => null, EffectsAmount.Reduced => ReducedCount, _ => 1f };

    private static TimeSpan Seconds(string look) => TimeSpan.FromSeconds(Lasts[look]);

    private VfxHandle Play(string look, WorldPosition at, double yawDegrees, EntityId of, float share = 1f)
    {
        if (Count is not { } count) return VfxHandle.None;
        return Keep(stage.PlayAt(look, at, yawDegrees, count * share, Seconds(look)), look, of);
    }

    private VfxHandle Keep(VfxHandle handle, string look, EntityId of)
    {
        if (!handle.IsNone)
            _running.Add(new(handle, of, _now + Lasts[look], look is HorseLooks.TrampleHit or HorseLooks.BlowHit or HorseLooks.SteelSparks));
        return handle;
    }

    private void End(EntityId of)
    {
        if (of.IsNone) return;
        for (var i = _running.Count - 1; i >= 0; i--)
        {
            if (_running[i].Of != of) continue;
            stage.Stop(_running[i].Handle);
            _running.RemoveAt(i);
        }
    }

    private void StopAll()
    {
        foreach (var running in _running) stage.Stop(running.Handle);
        _running.Clear();
        for (var i = 0; i < _fallen.Count; i++) _fallen[i] = _fallen[i] with { Again = _now };  // should they be wanted again
    }

    private EntityTransform? Last(EntityId horse) => _seen.TryGetValue(horse, out var seen) ? seen.At : null;

    private void Forgive(Dictionary<EntityId, double> since, double after)
    {
        if (since.Count == 0) return;
        foreach (var (who, at) in since.ToArray())
            if (_now - at > after) since.Remove(who);
    }
}
