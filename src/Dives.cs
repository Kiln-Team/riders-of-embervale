// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The game as a dive sees it: Kiln's controlled flight, which also works under water.</summary>
internal interface IDiveHost
{
    AirNow Read(RideSnapshot ride);
    /// <summary>Goes over into flight where it swims, and from here on only our orders move it. Null: it does. Else why not.</summary>
    /// <param name="later">It isn't decided yet: ask again in the next step.</param>
    string? TakeOff(RideSnapshot ride, out bool later);
    /// <summary>So long is the step that the next order is for.</summary>
    void Passes(double seconds) { }
    bool Fly(RideSnapshot ride, in AirOrder order);
    /// <summary>It stops flying where it is, and the game's own swimming takes it up. False: not yet.</summary>
    bool Drop(RideSnapshot ride);
    /// <summary>The seat steers it as before.</summary>
    void Landed(RideSnapshot ride);
    double WaterOver(WorldPosition ground);
    /// <summary>It is out of it, on ground that carries it.</summary>
    bool Aground => false;
    /// <summary>The animal itself doesn't drown: its own air is filled up.</summary>
    void Breathe(EntityId horse);
}

/// <summary>
/// The dives of one ride, from the crouch key to the surface. Afloat, Crouch held takes it down and a tap gets off, as everywhere. Under water Kiln flies it
/// by <see cref="Diving"/>'s orders; the moment that stops, the game's own swimming lifts it. So it comes up whatever happens.
/// </summary>
internal sealed class Dives(IDiveHost host, ISaddleHost world, EntityId horse, Diving diving, uint? clip, double floats, Strokes? strokes = null)
{
    private enum Part { Afloat, Asks, Under, Leaves }

    /// <summary>Seconds Crouch is held until it is no tap.</summary>
    private const double HeldFor = 0.3;
    private const double AsksFor = 1, LeavesAfter = 1, BreathesEvery = 1;
    /// <summary>Metres of water under it that it takes to go down at all.</summary>
    private const double Shallow = 1;

    private Part _part;
    private double _crouched = -1, _since, _breath, _late;
    private DiveKeys _keys;

    internal Diving Diving => diving;
    /// <summary>Kiln flies it: nothing else moves it.</summary>
    internal bool Under => _part is Part.Under or Part.Leaves;
    internal bool Busy => _part != Part.Afloat;

    /// <summary>Crouch went down while it swims.</summary>
    internal void Crouched() => _crouched = 0;

    /// <summary>Each step. True: that press was a tap, so they get off. Held, it takes the animal down.</summary>
    internal bool Tapped(in PlayerInputSample keys, double seconds)
    {
        if (_crouched < 0) return false;
        if (keys.Status == PlayerInputStatus.Fresh && (keys.Fields & PlayerInputFields.Sneak) != 0 && (keys.Held & PlayerInputButtons.Sneak) == 0)
        {
            _crouched = -1;
            return true;
        }
        if ((_crouched += seconds) < HeldFor) return false;
        _crouched = -1;
        if (_part == Part.Afloat && diving.Ready) (_part, _since) = (Part.Asks, 0);
        return false;
    }

    /// <summary>One step of a dive. True while it is under.</summary>
    internal bool Step(RideSnapshot ride, in PlayerInputSample sample, double seconds, in EntityTransform body, double speed, bool winded = false)
    {
        Reads(sample, seconds);
        _since += seconds;
        if (_part == Part.Asks)
        {
            if (host.Read(ride).Height is { } room && room < Shallow)
            {
                _part = Part.Afloat;
                return false;
            }
            if (host.TakeOff(ride, out var later) is { } why)
            {
                if (later && _since < AsksFor) return false;
                world.Info($"War Horse {horse} doesn't dive: {why}.");
                _part = Part.Afloat;
                return false;
            }
            diving.Begin(speed, body.YawDegrees);
            (_part, _since, _breath) = (Part.Under, 0, BreathesEvery);
        }
        if (_part == Part.Leaves) return Leaves(ride);
        if (_part != Part.Under) return false;
        var now = host.Read(ride);
        // It never got away from the water's hold.
        if (_since > LeavesAfter && now.Place == AirPlace.Ground) return Ends(ride);
        var way = diving.Step(new DiveStep(seconds, _keys, Math.Max(0, host.WaterOver(body.Position) - floats), now.Height,
            strokes?.At(clip ?? HorseClips.IdOf(Legs.Swim), _since) ?? 0, winded));
        if (diving.Up) return Ends(ride);
        var heading = (float)(diving.Heading * Math.PI / 180);
        var attitude = Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)(-diving.Nose * Math.PI / 180));
        host.Fly(ride, new AirOrder(way, new(MathF.Sin(heading), 0, MathF.Cos(heading)), Quaternion.Normalize(attitude)));
        world.Show(horse, clip ?? HorseClips.IdOf(Legs.Swim));
        world.Bend(horse, 0);
        if ((_breath += seconds) >= BreathesEvery)
        {
            _breath = 0;
            host.Breathe(horse);
        }
        return true;
    }

    /// <summary>Told to get off, or out of air: it comes up.</summary>
    internal void ComesUp()
    {
        _crouched = -1;
        if (_part == Part.Asks) _part = Part.Afloat;
        else diving.ComesUp();
    }

    /// <summary>The ride ends while it is under: it stops flying, and the water has it. False: it still flies.</summary>
    internal bool LetsUp(RideSnapshot ride)
    {
        _crouched = -1;
        if (Under)
        {
            if (!host.Drop(ride)) return false;
            host.Landed(ride);
        }
        _part = Part.Afloat;
        return true;
    }

    private bool Ends(RideSnapshot ride)
    {
        (_part, _since) = (Part.Leaves, 0);
        return Leaves(ride);
    }

    /// <summary>The stop goes to the game in the next step, and one step later it is out of flight.</summary>
    private bool Leaves(RideSnapshot ride)
    {
        if (host.Read(ride).Place != AirPlace.Ground && _since < LeavesAfter)
        {
            host.Drop(ride);
            return true;
        }
        host.Landed(ride);
        _part = Part.Afloat;
        return false;
    }

    private void Reads(in PlayerInputSample sample, double seconds)
    {
        if (sample.Status != PlayerInputStatus.Fresh || (sample.Fields & PlayerInputFields.Move) == 0)
        {
            if ((_late += seconds) > Reins.LateFor) _keys = default;
            return;
        }
        _late = 0;
        var (yaw, pitch) = (_keys.Yaw, _keys.Pitch);
        if ((sample.Fields & PlayerInputFields.Look) != 0 && sample.Look.LengthSquared() > 0.5f)
        {
            yaw = Math.Atan2(sample.Look.X, sample.Look.Z) * 180 / Math.PI;
            pitch = Math.Asin(Math.Clamp(sample.Look.Y / sample.Look.Length(), -1, 1)) * 180 / Math.PI;
        }
        _keys = new(float.IsFinite(sample.Move.X) && float.IsFinite(sample.Move.Y) ? sample.Move : default, yaw, pitch,
            Held(sample, PlayerInputFields.Jump, PlayerInputButtons.Jump), Held(sample, PlayerInputFields.Sneak, PlayerInputButtons.Sneak),
            Held(sample, PlayerInputFields.Sprint, PlayerInputButtons.Sprint));
    }

    private static bool Held(in PlayerInputSample sample, PlayerInputFields field, PlayerInputButtons key) => (sample.Fields & field) != 0 && (sample.Held & key) != 0;
}
