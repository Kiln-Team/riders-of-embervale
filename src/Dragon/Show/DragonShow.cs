// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="DragonShow"/> needs of the running game. Tests put their own in its place.</summary>
internal interface IDragonShowHost
{
    /// <summary>The height of the ground under a place, looked for so many metres down; null if nobody knows.</summary>
    double? Ground(WorldPosition from, double down);
    /// <summary>Where a dragon's feet are and how it is turned; null once it is gone.</summary>
    (WorldPosition Feet, Quaternion Turn)? Where(EntityId body);
    /// <summary>How big one is, times what she is in the game (<see cref="LiveDragons.SizeOf"/>).</summary>
    float Size(EntityId body);
    /// <summary>The players no farther than that from a place, the nearest first.</summary>
    IReadOnlyList<EntityId> Near(WorldPosition at, double metres) => [];
    bool Ridden => false;
    void Tell(DragonBreathWord word);
    void Tell(DragonFeltWord word);
    void Tell(DragonStruckWord word);
    void Tell(DragonCloudWord word);
    /// <summary>How much this server shows of its effects.</summary>
    EffectsAmount Amount { get; }
    /// <summary>To the one player it says it of.</summary>
    void Tell(EntityId on, DragonLandedWord word);
    /// <summary>The same shake for whoever sits in a saddle: their view is the server's, and their own game can't shake it.</summary>
    void Jolts(WorldPosition at, in FeltShake shake, double hard);
    /// <summary>And the knock of a blow that struck them there, so many metres.</summary>
    void Jolts(EntityId rider, double metres);
    /// <summary>What may leave burnt ground behind (<see cref="BurntGround"/>).</summary>
    void Burns(in DragonSign sign) { }
    /// <summary>A whole place is burnt, so many metres around it.</summary>
    void Burns(WorldPosition at, float metres) { }
    void Tell(DragonBurnsWord word);
}

/// <summary>
/// What is seen and felt of the dragons, from the server's side. Her breath is not played here: a server knows neither where her jaws are in this picture nor when each
/// player's game draws it. So it says when the breath begins and how the ground lies, and each game does the rest (<see cref="DragonBreaths"/>).
/// </summary>
/// <param name="glow">Her rage; null: these never rage.</param>
internal sealed class DragonShow(IDragonShowHost host, DragonGlow? glow = null) : IDragonShow
{
    /// <summary>Seconds after which the ground before one that flies is looked at again, and how far she has to have come in that time.</summary>
    internal const double LooksAgain = 0.25, Moved = 2;
    /// <summary>Metres to each side of the fire's middle in which the ground counts, and over her mouth from where it is looked for: up a slope it may be higher than she is.</summary>
    private const double Wide = 15, Over = 6;

    private sealed class Breath(DragonBreathWord word, WorldPosition feet, Quaternion turn, double looks)
    {
        /// <summary>How she was as it began: everything after is worked out from that.</summary>
        internal readonly DragonBreathWord Word = word;
        internal readonly WorldPosition Feet = feet;
        internal readonly Quaternion Turn = turn;
        internal double LooksAt = looks;
    }

    private readonly Dictionary<EntityId, Breath> _breaths = [];
    /// <summary>The fire clouds that are there, and until when.</summary>
    private readonly Dictionary<EntityId, (DragonCloudWord Word, double Until)> _clouds = [];
    private double _clock;

    /// <summary>Her size as the looks count it: 1 is the size she is modelled in, for which all of them are made.</summary>
    private float Size(EntityId body) => DragonFeel.Size(DragonNumbers.MadeAt * host.Size(body));

    public void Does(in DragonSign sign)
    {
        if (!host.Ridden || sign.What != DragonDoes.Bomb) glow?.Does(sign);
        host.Burns(sign);
        switch (sign.What)
        {
            case DragonDoes.Breath:
                Breathes(sign);
                break;
            // A tamed one's jet leaves its flames behind itself, wherever its rider leads it (DragonKinds.Trail).
            // In a hunt a trench is dug there in the same moment: her jet's own flames burn until one knows how deep it is.
            case DragonDoes.GroundBurns when sign is { Phase: DragonPhase.Now, Body.IsNone: true, Digs: true }:
                _digs.Add((_clock + DugAfter, sign));
                break;
            case DragonDoes.GroundBurns when sign.Phase == DragonPhase.Now && sign.Body.IsNone:
                host.Tell(new DragonBurnsWord(sign.At, Lies(sign.At) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(sign.Way.X, sign.Way.Z)), (float)DragonNumbers.StripBurns));
                break;
            case not DragonDoes.GroundBurns:
                Weighs(sign);
                break;
        }
    }

    /// <summary>Pieces of a trench that are being dug, and when their flames are told of.</summary>
    private readonly List<(double At, DragonSign Sign)> _digs = [];
    /// <summary>Seconds from the word that digs until the ground surely is as it stays, and a moment.</summary>
    internal const double DugAfter = 0.4;
    /// <summary>
    /// So much of the way down into a trench its flames sink. All of it, and its rim hides them from whoever stands twenty metres away; nothing, and their feet hang a metre over its floor (seen in out/dragon/ground/look/p-sunk.jpg).
    /// </summary>
    internal const float Sinks = 0.55f;

    /// <summary>What was dug long enough ago, or all of it.</summary>
    private void Dug(bool all = false)
    {
        for (var i = 0; i < _digs.Count; i++)
        {
            if (!all && _digs[i].At > _clock) continue;
            var sign = _digs[i].Sign;
            _digs.RemoveAt(i--);
            var (at, ground) = Stands(sign.At, sign.Way, WildStrips.Wide);
            host.Tell(new DragonBurnsWord(at, Quaternion.Identity, (float)(DragonNumbers.StripBurns - DugAfter)) { Ground = ground });
        }
    }

    /// <summary>How flames stand in a trench that runs along <paramref name="way"/>: a part of the way down to its floor, and on the ground beside it.</summary>
    /// <param name="at">On the ground as it was before.</param>
    private (WorldPosition At, float[] Ground) Stands(WorldPosition at, Vector3 way, float far)
    {
        var hangs = 0f;
        if (host.Ground(at with { Y = at.Y + 1 }, 6) is { } floor)
        {
            hangs = (float)Math.Clamp(at.Y - floor, 0, 2) * (1 - Sinks);
            at = at with { Y = floor + hangs };
        }
        var ground = Round(at, far);
        var level = MathF.Sqrt(way.X * way.X + way.Z * way.Z);
        for (var i = 0; i < ground.Length && hangs > 0 && level > 0.1f; i++)
        {
            // As deep as the trench is there: it is round, and ends at its rim.
            var (x, z) = MathF.SinCos(2 * MathF.PI * i / ground.Length);
            var aside = (x * way.Z - z * way.X) / level * far / (HuntGround.TrenchWide / 2);
            ground[i] += hangs * Math.Max(0, 1 - aside * aside);
        }
        return (at, ground);
    }

    /// <summary>As the ground lies there: its flames stand on it, downhill and uphill of the place too.</summary>
    private Quaternion Lies(WorldPosition at)
    {
        double? Up(double x, double z) => host.Ground(new(at.X + x, at.Y + Around, at.Z + z), 2 * Around);
        if (Up(Beside, 0) is not { } right || Up(-Beside, 0) is not { } left || Up(0, Beside) is not { } ahead || Up(0, -Beside) is not { } back) return Quaternion.Identity;
        return DragonBreaths.Up(Vector3.Normalize(new((float)(left - right), (float)(2 * Beside), (float)(back - ahead))));
    }
    /// <summary>Metres to both sides of a burning place at which the ground is looked for, and so far over and under it.</summary>
    private const double Beside = 2, Around = 3;

    /// <summary>Everything that isn't fire: each player's own game shows it and shakes its own view by how near they are.</summary>
    private void Weighs(in DragonSign sign)
    {
        var reach = float.IsFinite(sign.Reach) ? Math.Clamp(sign.Reach, 0, 200) : 0;
        if (DragonFeel.Told(sign.What, sign.Phase, reach) is not { } felt) return;
        var (at, hard) = (sign.At, Math.Clamp(sign.Hard, 0, 1));
        if (at == default || DragonFeel.AtHerFeet(sign.What, sign.Phase))
        {
            if (host.Where(sign.Body) is { } now) at = now.Feet;
            else if (at == default) return;
        }
        if (sign.What == DragonDoes.Beats)
        {
            // High up nothing of it reaches the ground.
            if (host.Ground(at with { Y = at.Y + 1 }, DragonFeel.WindReaches + 1) is not { } ground) return;
            hard *= (float)Math.Clamp(1.15 - (at.Y - ground) / DragonFeel.WindReaches, 0, 1);
            at = at with { Y = ground };
        }
        if (hard <= 0) return;
        // It bursts out of the trench as that is now.
        float[]? stands = null;
        if (sign is { What: DragonDoes.Erupts, Phase: DragonPhase.Now }) (at, stands) = Stands(at, sign.Way, BurnsWide * Size(sign.Body));
        var way = sign.Way.LengthSquared() > 0.01f ? Vector3.Normalize(sign.Way) : Vector3.Zero;
        var size = Size(sign.Body);
        // Where she stands and how she is turned: what stands in her own frame goes by it on every screen.
        var (nose, feet) = (0f, Vector3.Zero);
        // These are fixed places on the ground. At the top her feet are 240 m away, outside the range of a blow in her own frame.
        if (sign.What is not (DragonDoes.Tops or DragonDoes.Bomb or DragonDoes.RedSky or DragonDoes.Meteor or DragonDoes.Rock) && host.Where(sign.Body) is { } she)
        {
            var ahead = Vector3.Transform(Vector3.UnitZ, she.Turn);
            (nose, feet) = (MathF.Atan2(ahead.X, ahead.Z), new((float)(she.Feet.X - at.X), (float)(she.Feet.Y - at.Y), (float)(she.Feet.Z - at.Z)));
        }
        // All three harpoon effects are at the post. She may be outside the range of a body offset.
        if (sign.What == DragonDoes.Harpoon) feet = default;
        host.Tell(new DragonFeltWord(sign.What, sign.Phase, sign.Body, at, way, hard, size) { Seconds = Math.Max(0, sign.Seconds), Nose = nose, Feet = feet, Far = sign.Way.Length(), Less = host.Amount != EffectsAmount.Full, Lean = sign is { What: DragonDoes.Rock or DragonDoes.Meteor, Phase: DragonPhase.Sign } ? Lean(at, sign.What == DragonDoes.Meteor ? reach : 0) : default,
            Reach = reach, Ground = stands ?? (DragonFeltWord.Lies(sign.What, sign.Phase) ? Round(at, sign.What == DragonDoes.Bomb ? DiveSeen.Wide : sign.Phase == DragonPhase.Now ? StormCourse.Ring : reach) : []),
            Players = DragonFeltWord.Names(sign.What, sign.Phase) ? [.. host.Near(at, DragonFeltWord.Films).Take(DragonFeltWord.Most)] : [] });
        // Of a blow a rider it doesn't strike feels as much as anybody who stands by; whom it strikes gets theirs in Landed.
        var by = DragonFeel.IsBlow(sign.What, sign.Phase) ? DragonFeel.Bystander : 1;
        foreach (var shake in felt.Shakes) host.Jolts(at, shake, hard * by * DragonFeel.Weight(size));
    }

    /// <summary>Metres to the outermost flames where a trench has burst (dragon-burns in blocks/dragon.vfx.json, as large as <see cref="DragonFeel"/> shows it).</summary>
    private const float BurnsWide = 2.9f * 0.8f;

    /// <summary>How high the ground lies so far away on seven sides: for the sign of her storm where its ring lights up, for the storm where that comes to rest, for her dive where its sign lies. Where nobody knows it, as beside that place; if nobody knows any of it, level.</summary>
    private float[] Round(WorldPosition at, float far)
    {
        const double Up = 12, Down = 30;
        var found = new float?[DragonFeltWord.Bearings];
        for (var i = 0; i < found.Length; i++)
        {
            var (x, z) = Math.SinCos(2 * Math.PI * i / found.Length);
            if (host.Ground(new(at.X + x * far, at.Y + Up, at.Z + z * far), Up + Down) is { } y) found[i] = (float)Math.Clamp(y - at.Y, -DragonFeltWord.Steepest, DragonFeltWord.Steepest);
        }
        float? Next(int i, int way) => Enumerable.Range(1, found.Length - 1).Select(k => found[(i + way * k + found.Length * k) % found.Length]).FirstOrDefault(f => f is not null);
        return [.. found.Select((f, i) => f ?? ((Next(i, 1) ?? 0) + (Next(i, -1) ?? 0)) / 2)];
    }

    /// <summary>How the ground lies where a rock will come down: looked at a step and a half away on four sides. A place nobody knows is level.
    /// What is much wider than a rock's sign is looked at farther out and on eight: beside the hole of the last meteor its sign would else stand on edge. And what is steeper than one can stand on is a step, not a slope: a sign at the edge of a roof lies as the roof does.</summary>
    private Vector2 Lean(WorldPosition at, float wide)
    {
        const double Down = 8;
        var (aside, sides, up, step) = wide > 3 ? (0.7 * wide, 8, 0.7 * wide, 0.7 * wide) : (1.5, 4, 3, Down);
        List<Vector3> found = [];
        foreach (var (x, z) in Enumerable.Range(0, sides).Select(i => Math.SinCos(2 * Math.PI * i / sides)).Select(way => (way.Sin * aside, way.Cos * aside)))
            if (host.Ground(new(at.X + x, at.Y + up, at.Z + z), Down) is { } y && Math.Abs(y - at.Y) <= step) found.Add(new((float)x, (float)(y - at.Y), (float)z));
        return GroundPlane.Through(found) is { } lies ? new(lies.RiseX, lies.RiseZ) : default;
    }

    public void Landed(in DragonLanded blow)
    {
        if (blow.On.IsNone) return;
        var way = blow.Way.LengthSquared() > 0.01f ? Vector3.Normalize(blow.Way) : Vector3.Zero;
        var share = float.IsFinite(blow.Share) ? Math.Clamp(blow.Share, 0, 1) : 0;
        host.Tell(blow.On, new DragonLandedWord(blow.Body, blow.What, way, share, blow.Thrown));
        var all = DragonFeel.Of(blow.What, DragonFeel.Strikes(blow.What)) is { } felt ? felt.Shakes.Max(s => s.Metres) * DragonFeel.Weight(Size(blow.Body)) : 0;
        host.Jolts(blow.On, Math.Max(all, DragonFeel.Knocks(share, blow.Thrown)));
    }

    public void Cloud(in DragonCloud cloud)
    {
        // It hurts, so it is seen on every server: one that shows no effects at all shows as much of it as one that shows less.
        DragonCloudWord word = new(cloud.Body, cloud.At, cloud.Fire.Yaw, DragonFeel.Size(cloud.Fire.Size), cloud.Fire.Words, host.Amount != EffectsAmount.Full);
        _clouds[cloud.Body] = (word, _clock + DragonClouds.Stays);
        // The flames that are left of it burn as far as this.
        host.Burns(cloud.At, FireCloud.Full * 0.65f * DragonFeel.Size(cloud.Fire.Size));
        host.Tell(word);
    }

    public void CloudEnds(EntityId body)
    {
        if (_clouds.Remove(body, out var cloud) && _clock < cloud.Until) host.Tell(cloud.Word with { Ground = [] });
    }

    private void Breathes(in DragonSign sign)
    {
        if (sign.Phase == DragonPhase.Over)
        {
            Ends(sign.Body);
            return;
        }
        var way = sign.Way.LengthSquared() > 0.01f ? Vector3.Normalize(sign.Way) : Vector3.UnitZ;
        var (feet, turn) = host.Where(sign.Body) ?? (sign.At, Quaternion.Identity);
        DragonBreathWord word = new(sign.Body, sign.Phase, Math.Max(0, sign.Seconds), sign.Reach, sign.At, way, Before(sign.At, way, sign.Reach), Size(sign.Body));
        _breaths[sign.Body] = new(word, feet, turn, _clock + LooksAgain);
        host.Tell(word);
    }

    private void Ends(EntityId body)
    {
        if (_breaths.Remove(body, out var breath)) host.Tell(breath.Word with { Phase = DragonPhase.Over, Seconds = 0, Ground = null });
    }

    /// <summary>How the ground lies where the fire comes down: a few looks at it, around the middle and as far to the sides as she can swing it.</summary>
    private GroundPlane? Before(WorldPosition mouth, Vector3 way, float reach)
    {
        List<Vector3> found = [];
        double? Look(double x, double z, double down)
        {
            if (host.Ground(new(mouth.X + x, mouth.Y + Over, mouth.Z + z), down + Over) is not { } y) return null;
            found.Add(new((float)x, (float)(y - mouth.Y), (float)z));
            return mouth.Y - y;
        }

        var under = Look(0, 0, reach + Wide);
        var flat = Math.Max(0.05, Math.Sqrt(way.X * way.X + way.Z * way.Z));
        // Where it would meet level ground; a jet that goes ahead or up is looked at where it is most of the time.
        var ahead = way.Y < -0.05f && under is { } high ? Math.Clamp(high * flat / -way.Y, 4, Math.Max(reach, 5)) : reach * 0.7;
        var (yaw, wide, deep) = (Math.Atan2(way.X, way.Z), Math.Asin(Math.Min(1, Wide / ahead)), (under ?? reach) + Wide);
        foreach (var (turn, far) in ((double, double)[])[(0, ahead), (-wide / 2, ahead), (wide / 2, ahead), (-wide, ahead), (wide, ahead), (0, ahead * 0.6), (0, ahead * 1.3)])
            Look(Math.Sin(yaw + turn) * far, Math.Cos(yaw + turn) * far, deep);
        return GroundPlane.Through(found);
    }

    /// <summary>Her middle, from her hips to her breast, in the metres of her full size: splinters fly away from it.</summary>
    private static readonly Vector3 s_hips = new(0, 2.6f, -3), s_breast = new(0, 2.8f, 4);

    public void Struck(in DragonStruck hit)
    {
        var away = Vector3.UnitY;
        if (host.Where(hit.Body) is { } now)
        {
            var at = Vector3.Transform(new((float)(hit.At.X - now.Feet.X), (float)(hit.At.Y - now.Feet.Y), (float)(hit.At.Z - now.Feet.Z)), Quaternion.Inverse(now.Turn));
            at /= Size(hit.Body);
            var middle = Vector3.Lerp(s_hips, s_breast, Math.Clamp((at.Z - s_hips.Z) / (s_breast.Z - s_hips.Z), 0, 1));
            // A little up in any case: what flies down is gone at once.
            var off = at - middle;
            if (off.LengthSquared() > 0.04f) away = Vector3.Normalize(Vector3.Normalize(Vector3.Transform(off, now.Turn)) + new Vector3(0, 0.35f, 0));
        }
        host.Tell(new DragonStruckWord(hit.At, away, DragonFeel.HitSize(hit.Share, hit.With), hit.Counts));
    }

    public void Step(double seconds)
    {
        _clock += seconds;
        glow?.Step(seconds);
        Dug();
        foreach (var (body, breath) in _breaths)
        {
            if (breath.LooksAt > _clock) continue;
            breath.LooksAt = _clock + LooksAgain;
            // One that stands swings only her head: every game sees that by itself, and the ground stays where it is.
            if (host.Where(body) is not { } now || breath.Feet.DistanceTo(now.Feet) < Moved) continue;
            var turned = now.Turn * Quaternion.Inverse(breath.Turn);
            var (old, way) = (breath.Word, Vector3.Normalize(Vector3.Transform(breath.Word.Way, turned)));
            var off = Vector3.Transform(new((float)(old.Mouth.X - breath.Feet.X), (float)(old.Mouth.Y - breath.Feet.Y), (float)(old.Mouth.Z - breath.Feet.Z)), turned);
            WorldPosition mouth = new(now.Feet.X + off.X, now.Feet.Y + off.Y, now.Feet.Z + off.Z);
            // 0 seconds: this one says nothing new about how long.
            host.Tell(old with { Seconds = 0, Mouth = mouth, Way = way, Ground = Before(mouth, way, old.Reach) });
        }
    }

    public void Gone(EntityId body)
    {
        Dug(true);
        Ends(body);
        CloudEnds(body);
        glow?.Gone(body);
    }

    public void Finishes(EntityId body, double? at) => glow?.Finishes(body, at);

    public void Handed(EntityId body) => glow?.Forgets(body);

    public void Stop()
    {
        foreach (var body in _breaths.Keys.ToArray()) Ends(body);
        foreach (var body in _clouds.Keys.ToArray()) CloudEnds(body);
        glow?.Stop();
    }
}
