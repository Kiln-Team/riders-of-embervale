// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What lies under a low flight, as far as its dust goes.</summary>
internal enum GroundKind { Earth, Grass, Sand, Snow, Stone, Water }

/// <summary>One step of a flight, for the ground below it.</summary>
/// <param name="Height">Metres down to the ground; null while nobody knows.</param>
/// <param name="Water">Metres of water over that ground.</param>
/// <param name="Since">Seconds since the look began.</param>
/// <param name="Marks">Of the animal that flies.</param>
internal readonly record struct AirOverGround(double Seconds, EntityTransform Body, double? Height, double Water, double Speed, AirLook Look, double Since, AirMarks Marks);

/// <summary>What <see cref="AirDust"/> needs of the world. Tests put their own in its place.</summary>
internal interface IAirDustStage
{
    /// <summary>What the ground straight below is, and how high it lies; no height if nothing was met.</summary>
    (GroundKind Kind, double? Y) Below(WorldPosition from, double down);
    void Blow(AirEffect effect, WorldPosition at, double yawDegrees, Color tint, double size, double count);
}

/// <summary>
/// Dust, grass, snow and spray that the wings and the wind of a low flight drive off the ground. On the server, because only there anybody can say how
/// high it flies and over what; Kiln passes each effect on to the players near by. The dust under the hooves is another matter: it is on the clips.
/// How high, how often and what flies up is in the animal's file (<see cref="GroundMarks"/>).
/// </summary>
internal sealed class AirDust(IAirDustStage stage, AirMarks marks, Func<EffectsAmount> amount)
{
    /// <summary>The moments of a flight that stir the ground, each with an effect of its own (<see cref="GroundMarks"/>).</summary>
    private enum Stir { Wash, Blast, Crash, Splash, Drips }

    private double _wait, _beat, _wet, _drip;
    private double? _over;
    private AirLook? _look;
    private bool _blasted;
    private bool? _under;

    internal void Step(in AirOverGround now)
    {
        if (marks.Ground is not { } ground) return;
        var over = now.Height - now.Water;
        var (before, beat) = (_beat, marks.Looks.Of(now.Look).Beat(now.Since));
        if (now.Look != _look) (_look, _blasted, before) = (now.Look, false, beat);
        (_beat, _wait) = (beat, _wait - now.Seconds);
        var last = _over;
        _over = over;
        if (amount() == EffectsAmount.Off) return;
        if (_wet > 0) Drip(ground, now);
        if (over is not { } high || high > ground.Low) return;
        if (now.Water > 0.05 && ThroughTheWatersFace(ground, now, high, last)) return;
        high = Math.Max(0, high);
        var near = 1 - high / ground.Low;
        if (!_blasted && Blasts(ground, now, high))
        {
            _blasted = true;
            // The wash of the same moment would only double it.
            _wait = ground.Seldom;
            var crash = now.Look is AirLook.Crash or AirLook.CrashDown;
            Send(ground, now, high, crash ? Stir.Crash : Stir.Blast, now.Look == AirLook.Landing || now.Look == AirLook.TouchDownRun ? 0.85 : 1, 1);
        }
        else if (now.Look is AirLook.Hover or AirLook.Flap or AirLook.SurgeUp or AirLook.SurgeAgain && now.Speed < ground.BeatBelow && high < ground.BeatUpTo && Passed(before, beat, marks.PressesAt))
            Send(ground, now, high, Stir.Blast, 0.45 + 0.35 * near, 0.25 + 0.35 * near);
        else if (_wait <= 0 && now.Speed >= ground.Stirs && now.Look is not (AirLook.TakeOff or AirLook.Landing))
        {
            _wait = Math.Clamp(ground.Every / now.Speed, ground.Often, ground.Seldom);
            Send(ground, now, high, Stir.Wash, (0.55 + 0.45 * near) * (0.8 + 0.2 * Math.Min(1, now.Speed / ground.Whole)), 0.3 + 0.7 * near);
        }
    }

    /// <summary>Into the water, and out of it again. True while it is in it: there is nothing to blow away then.</summary>
    private bool ThroughTheWatersFace(GroundMarks ground, in AirOverGround now, double high, double? last)
    {
        if (high < -ground.In)
        {
            if (_under == false && last is { } from)
            {
                // The harder it goes in, the higher it goes up.
                var falls = Math.Max(0, (from - high) / Math.Max(now.Seconds, 1e-3));
                var hard = Math.Clamp((falls + ground.OfSpeed * now.Speed) / ground.Hardest, 0, 1);
                Send(ground, now, high, Stir.Splash, 0.6 + 0.8 * hard, 0.4 + 0.6 * hard);
            }
            else if (now.Look is AirLook.LeapFly or AirLook.WaterOff && !_blasted && now.Since >= marks.PressedInALeap)
            {
                // The first beat still strikes the water.
                _blasted = true;
                Send(ground, now, high, Stir.Splash, 0.9, 0.7);
            }
            (_under, _wet) = (true, 0);
            return true;
        }
        if (_under == true && high > ground.Out)
        {
            Send(ground, now, high, Stir.Splash, 0.7, 0.45);
            (_wet, _drip, _wait) = (ground.Wet, 0, ground.Seldom);
        }
        if (high > ground.Out || _under is null) _under = false;
        return _under == true;
    }

    /// <summary>What it brought up with it runs off, less and less.</summary>
    private void Drip(GroundMarks ground, in AirOverGround now)
    {
        (_wet, _drip) = (_wet - now.Seconds, _drip - now.Seconds);
        if (_drip > 0) return;
        _drip = ground.DripsEvery;
        Send(ground, now, -ground.Belly, Stir.Drips, 1, 0.25 + 0.75 * Math.Clamp(_wet / ground.Wet, 0, 1));
    }

    /// <summary>The moments that shake the ground: the wings lift it off, catch it above the landing, its feet touch at a run, or it goes into it.</summary>
    private bool Blasts(GroundMarks ground, in AirOverGround now, double high) => now.Look switch
    {
        AirLook.TakeOff => now.Since >= marks.Looks.HoovesLeave - 0.1,
        AirLook.Landing => high < ground.LandsUnder,
        AirLook.LeapFly => now.Since >= marks.PressedInALeap,
        AirLook.TouchDownRun => high < ground.TouchesUnder,
        AirLook.Crash or AirLook.CrashDown => now.Since >= marks.Looks.CrashHits - 0.05,
        _ => false,
    };

    /// <summary>Whether a beat went over this place in it.</summary>
    internal static bool Passed(double from, double to, double at) => to >= from ? from < at && at <= to : from < at || at <= to;

    private void Send(GroundMarks ground, in AirOverGround now, double high, Stir stir, double size, double count)
    {
        var body = now.Body.Position;
        var ahead = Vector3.Transform(Vector3.UnitZ, now.Body.Rotation);
        var at = body with { Y = body.Y - high };
        GroundKind? there = now.Water > 0.05 || stir is Stir.Splash or Stir.Drips ? GroundKind.Water : null;
        if (stir == Stir.Wash && new Vector2(ahead.X, ahead.Z) is var level && level.Length() > 0.2f)
        {
            // The rider sees the ground only from a little ahead of the animal on: it flies through what it raises.
            level *= (float)(ground.Lead(now.Speed) / level.Length());
            var on = body with { X = body.X + level.X, Z = body.Z + level.Y };
            if (there is not null) at = on with { Y = at.Y };
            // Not where the ground rises before it, or falls away.
            else if (stage.Below(on with { Y = body.Y + 0.3 }, high + ground.Low) is ({ } met, { } y)) (there, at) = (met, on with { Y = y });
        }
        var kind = there ?? stage.Below(body with { Y = body.Y + 0.3 }, high + 1.5).Kind;
        var spray = kind == GroundKind.Water && stir is not (Stir.Splash or Stir.Drips);
        var effect = spray ? ground.Spray : stir switch { Stir.Wash => ground.Wash, Stir.Blast => ground.Blast, Stir.Crash => ground.Crash, Stir.Splash => ground.Splash, _ => ground.Drips };
        var yaw = Math.Atan2(ahead.X, ahead.Z) * 180 / Math.PI;
        count *= amount() == EffectsAmount.Reduced ? AirTrail.Reduced : 1;
        if (effect is not null) stage.Blow(effect, at, yaw, Tint(kind), size, count);
        if (stir == Stir.Crash && kind == GroundKind.Grass && ground.Turf is { } turf) stage.Blow(turf, at, yaw, new(0xFF, 0xFF, 0xFF, 0xFF), size, count);
    }

    /// <summary>The colour of what flies up: the effects themselves are white. Earth is the grey with a breath of warmth of the dust under the hooves.</summary>
    internal static Color Tint(GroundKind kind) => kind switch
    {
        GroundKind.Grass => new(0xAE, 0xB0, 0x92, 0xFF),
        GroundKind.Sand => new(0xE6, 0xD5, 0xB4, 0xFF),
        GroundKind.Snow => new(0xF4, 0xF8, 0xFD, 0xFF),
        GroundKind.Stone => new(0xA9, 0xA5, 0x9E, 0xFF),
        GroundKind.Water => new(0xFF, 0xFF, 0xFF, 0xFF),
        _ => new(0xB2, 0xAA, 0x9D, 0xFF),
    };

    /// <summary>By Kiln's name for a ground material: "TerrainSnow", "TerrainDirtDesertFineSand", "TerrainGrasslandFertileHighgrass". What has no name is earth.</summary>
    internal static GroundKind KindOf(string? name, bool built)
    {
        if (built) return GroundKind.Stone;
        if (name is null || name.StartsWith("Cell", StringComparison.Ordinal)) return GroundKind.Earth;
        if (Has("Snow") || name.EndsWith("Ice", StringComparison.Ordinal)) return GroundKind.Snow;
        if (Has("Sandstone") || Has("Rubble")) return GroundKind.Stone;
        if (Has("Sand")) return GroundKind.Sand;
        if (Has("Highgrass") || Has("Ancientgrass") || Has("Fertile")) return GroundKind.Grass;
        return Has("Dirt") || Has("Mud") || Has("Soil") ? GroundKind.Earth : GroundKind.Stone;

        bool Has(string part) => name.Contains(part, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Plays the dust from the server, for every animal that flies.</summary>
internal sealed class LiveDust(Logger log) : IAirDustStage
{
    /// <summary>From this number on a voxel is a wall or a floor somebody built.</summary>
    private const int FirstBuilt = 128;

    /// <summary>After so many milliseconds without a step it is another flight, and what the last one ended in doesn't count.</summary>
    private const long AnotherFlight = 700;

    private readonly Dictionary<EntityId, (AirDust Dust, long At)> _of = [];
    private readonly HashSet<string> _said = [];
    private long _step;

    internal void Step(EntityId horse, in AirOverGround now)
    {
        if (now.Marks.Ground is null) return;
        var clock = Environment.TickCount64;
        // Who hasn't flown for a while is forgotten.
        if (++_step % 1024 == 0)
            foreach (var (id, last) in _of.Select(p => (p.Key, p.Value.At)).ToArray())
                if (clock - last > 60_000) _of.Remove(id);
        var goesOn = _of.TryGetValue(horse, out var known) && clock - known.At < AnotherFlight;
        // Kiln reads the materials once, a moment long: they are there by the first dust.
        if (!goesOn) _ = NameOf(0);
        var dust = goesOn ? known.Dust : new AirDust(this, now.Marks, () => HorseEffects.Amount());
        _of[horse] = (dust, clock);
        dust.Step(now);
    }

    public (GroundKind Kind, double? Y) Below(WorldPosition from, double down)
    {
        try
        {
            if (!Capabilities.Is("queries.ground") || Queries.GroundBelow(from, down) is not { Ok: true, Hit: { } hit }) return (GroundKind.Earth, null);
            // The materials are kept under the voxel's low byte. The hit's own Material is another number, far beyond 255.
            var cell = hit.Voxel & 0xFF;
            return (AirDust.KindOf(NameOf(cell), cell >= FirstBuilt), hit.Distance > 0.01 ? hit.Position.Y : (double?)null);          // a ray that starts inside rock ends where it starts
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Say($"The dust under a low flight doesn't know its ground: {e.Message}");
            return (GroundKind.Earth, null);
        }
    }

    /// <summary>Kiln's name for a material, null for one it doesn't know and as long as it reads them.</summary>
    private string? NameOf(int cell)
    {
        try
        {
            if (Content.TryGetVoxelMaterials() is not { } all) return null;
            if (!all.Available) Say($"The dust under a low flight has the color of earth everywhere: {all.Reason}");
            return all.Get(cell)?.Name;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Say($"The dust under a low flight has the color of earth everywhere: {e.Message}");
            return null;
        }
    }

    private void Say(string what)
    {
        if (_said.Count < 8 && _said.Add(what)) log.Info(what);
    }

    public void Blow(AirEffect effect, WorldPosition at, double yawDegrees, Color tint, double size, double count)
    {
        try
        {
            if (!Vfx.Available) return;
            var numbers = new VfxParams().Set("color", tint).Set("size", (float)size).Set("count", (float)count);
            _ = Vfx.PlayAt(HorseLooks.Id(effect.Look), at, Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yawDegrees * Math.PI / 180)), parameters: numbers,
                lifetime: TimeSpan.FromSeconds(effect.Lasts));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Say($"The dust under a low flight is not shown: {e.Message}");
        }
    }
}
