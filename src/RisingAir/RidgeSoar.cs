// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>The wind carries open wings. It adds height to this step, never to speed, paid beats or dive recovery.</summary>
internal struct RidgeSoar
{
    private double _bank;
    internal bool Caught { get; private set; }
    internal double Rise { get; private set; }

    /// <summary>True as the wings take the weight, once per current.</summary>
    internal bool Step(Soaring how, Flying flight, double lift, double seconds)
    {
        // Remember a signed turn, so rocking from side to side doesn't count as holding a bank.
        var turn = flight.Turn / Wings.At(flight.How.TightTurns, flight.Speed);
        _bank += (turn - _bank) * (1 - Math.Exp(-seconds / how.Steady));
        var held = Wings.Smooth(Math.Min(Math.Abs(turn), _bank * Math.Sign(turn)) / how.Bank);
        var share = how.Straight + (1 - how.Straight) * held;
        var dives = Wings.Smooth((-flight.Path - how.Dives.From) / (how.Dives.To - how.Dives.From));
        var open = flight.Hovers || flight.Rolls || flight.Powers ? 0 : Wings.Smooth(flight.Speed / flight.How.Slowest) * (1 - dives);
        Rise += (lift * share * open - Rise) * (1 - Math.Exp(-seconds / how.Ease));
        // Ease changes in wing position, but never keep climbing above the current.
        Rise = Math.Min(Rise, lift);
        if (Rise < how.Feels.From) Caught = false;
        if (Caught || Rise < how.Feels.To) return false;
        Caught = true;
        return true;
    }

    /// <summary>It comes down to land: the wings let the wind go, as gently as they took it.</summary>
    internal void Spills(Soaring how, double seconds) => (Rise, Caught) = (Rise * Math.Exp(-seconds / how.Ease), false);
}

internal sealed partial class Flight
{
    private RidgeSoar _soar;

    partial void Soar(in FlightTick tick, bool lands, ref Vector3 velocity)
    {
        if (!world.Rules.RisingAirEnabled || _wet || _drops || _clear == 0 || !double.IsNaN(_gets))
        {
            _soar = default;
            return;
        }
        var dt = double.IsFinite(tick.Seconds) ? Math.Clamp(tick.Seconds, 0, 0.25) : 0;
        if (lands)
        {
            _soar.Spills(horse.Mount.Air!.Soaring!, dt);
            velocity.Y += (float)_soar.Rise;
            return;
        }
        var air = world.Rules.RisingAir;
        var here = tick.Body.Position;
        air.Near(horse.Horse, here);
        if (_soar.Step(horse.Mount.Air!.Soaring!, _wings, air.LiftAt(here), dt) && Pushes.Push == AirPush.None)
            Pushes = (AirPush.Opens, 0);
        velocity.Y += (float)_soar.Rise;
    }
}
