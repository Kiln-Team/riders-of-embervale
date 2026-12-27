// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="ArmorMoments"/> needs of the running game. Tests put their own in its place.</summary>
internal interface IMomentStage
{
    /// <summary>The armour a horse is seen in; null: none, or no horse of anybody's.</summary>
    string? ArmorOn(EntityId horse);
    EntityTransform? Where(EntityId horse);
    /// <summary>How high the ground is below a place, null if nobody can say.</summary>
    double? Ground(WorldPosition below);
    /// <summary>On the horse, or where <paramref name="ground"/> says, for everybody near by.</summary>
    void Show(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word);
    void Sound(string cue, EntityId horse);
}

/// <summary>
/// What an armour shows and sounds at the moments only the server knows: its horse comes, goes, is mounted, lands, pulls up from a gallop, falls and
/// is helped up. Everything runs on the server's tick thread.
/// </summary>
internal sealed class ArmorMoments(IMomentStage stage, IReadOnlyList<ArmorOnce> rows, IReadOnlyList<ArmorSound> sounds, IReadOnlyList<ArmorInstead> instead, Func<EffectsAmount> amount)
{
    /// <summary>It has pulled up if it stands within so many seconds after it galloped.</summary>
    internal const double StopsWithin = 3;
    /// <summary>What lies on the ground is as steep as that is so many metres around the horse, and flat where that is more than so much higher or lower.</summary>
    internal const double Around = 1.2, Steepest = 1.2;

    private readonly Dictionary<EntityId, double> _galloped = [];
    private double _now;

    internal void Listen()
    {
        HorseEvents.Mounted += Mounted;
        HorseEvents.Landed += Landed;
        HorseEvents.GaitChanged += GaitChanged;
    }

    internal void Stop()
    {
        HorseEvents.Mounted -= Mounted;
        HorseEvents.Landed -= Landed;
        HorseEvents.GaitChanged -= GaitChanged;
        Forget();
    }

    /// <summary>The world ends: the next one gives the same numbers to other bodies.</summary>
    internal void Forget() => _galloped.Clear();

    internal void Advance(double seconds) => _now += seconds;

    /// <summary>What sounds in place of a sound of this horse's; null: that itself.</summary>
    internal string[]? InsteadOf(string cue, EntityId horse)
    {
        if (horse.IsNone || !instead.Any(i => i.Of == cue) || stage.ArmorOn(horse) is not { } armor) return null;
        string[] own = [.. instead.Where(i => i.Armor == armor && i.Of == cue).Select(i => i.Cue)];
        return own.Length > 0 ? own : null;
    }

    /// <param name="at">Where it is, or was last; null: where it is now.</param>
    internal void Happens(EntityId horse, ArmorMoment moment, EntityTransform? at = null)
    {
        if (moment is ArmorMoment.Leave or ArmorMoment.Down) _galloped.Remove(horse);
        if (horse.IsNone || stage.ArmorOn(horse) is not { } armor) return;
        var much = amount() switch { EffectsAmount.Full => 1, EffectsAmount.Reduced => ArmorShow.Reduced, _ => 0 };
        if (much > 0)
            foreach (var row in rows.Where(r => r.Armor == armor && r.When == moment))
            {
                (WorldPosition, Quaternion)? ground = null;
                if (row.At is null)
                {
                    if ((at ?? stage.Where(horse)) is not { } body) continue;
                    ground = Lies(row, body);
                }
                stage.Show(horse, row, ground, new(much, much, row.Size));
            }
        foreach (var sound in sounds.Where(s => s.Armor == armor && s.When == moment)) stage.Sound(sound.Cue, horse);
    }

    /// <summary>On the ground by the horse: a circle of some metres lies on a hillside, not in it.</summary>
    private (WorldPosition, Quaternion) Lies(ArmorOnce row, EntityTransform body)
    {
        var (at, turn) = (body.Position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(body.YawDegrees * Math.PI / 180)));
        var (ahead, right) = (Vector3.Transform(Vector3.UnitZ, turn), Vector3.Transform(Vector3.UnitX, turn));
        if (High(ahead) is { } front && High(-ahead) is { } back && High(right) is { } to && High(-right) is { } from)
        {
            const float wide = 2 * (float)Around;
            var up = Vector3.Normalize(Vector3.Cross(ahead * wide + Vector3.UnitY * (float)(front - back), right * wide + Vector3.UnitY * (float)(to - from)));
            turn = Quaternion.Normalize(new(Vector3.Cross(Vector3.UnitY, up), 1 + Vector3.Dot(Vector3.UnitY, up))) * turn;
        }
        var place = Vector3.Transform(row.Place, turn);
        return (new(at.X + place.X, at.Y + place.Y, at.Z + place.Z), turn * row.Turn);

        double? High(Vector3 way) =>
            stage.Ground(new(at.X + way.X * Around, at.Y + Steepest, at.Z + way.Z * Around)) is { } y && Math.Abs(y - at.Y) < Steepest ? y - at.Y : null;
    }

    private void Mounted(HorseMoment m) => Happens(m.Horse, ArmorMoment.Mount);
    private void Landed(HorseMoment m) => Happens(m.Horse, ArmorMoment.Land);

    private void GaitChanged(HorseMoment m, HorseGait from, HorseGait to)
    {
        if (m.Horse.IsNone) return;
        if (from == HorseGait.Gallop) _galloped[m.Horse] = _now;
        if (to == HorseGait.Gallop) _galloped.Remove(m.Horse);
        if (to == HorseGait.Standing && _galloped.Remove(m.Horse, out var at) && _now - at <= StopsWithin) Happens(m.Horse, ArmorMoment.Stop);
    }
}

/// <summary>Shows them through Kiln.Vfx and Kiln.Audio, from the server.</summary>
internal sealed class LiveMoments(Logger log, Func<EntityId, string?> armorOn) : IMomentStage
{
    private readonly HashSet<string> _said = [];

    public string? ArmorOn(EntityId horse) => armorOn(horse);

    public EntityTransform? Where(EntityId horse)
    {
        try { return World.Transform(horse); }
        catch (KilnUnavailableException) { return null; }
    }

    public double? Ground(WorldPosition below)
    {
        try { return Capabilities.Is("queries.ground") && Queries.GroundBelow(below, 2 * ArmorMoments.Steepest) is { Ok: true, Hit: { Distance: > 0.01 } hit } ? hit.Position.Y : null; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return null; }
    }

    public void Show(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word)
    {
        try
        {
            if (Vfx.Available) LiveShow.Play(horse, row, ground, word);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (_said.Add(row.Look)) log.Info($"The armor's effect '{row.Look}' is not played: {e.Message}");
        }
    }

    public void Sound(string cue, EntityId horse) => HorseSounds.Say(horse, cue);
}
