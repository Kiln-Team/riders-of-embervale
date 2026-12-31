// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>One animal's heat. Only its share goes home with it. It never takes a shield or a burning trail into the next ride.</summary>
internal sealed class HeatStore
{
    private TamedHorse? _mine;
    private double _stops;
    private WorldPosition? _last;
    private double _look;
    private byte? _shown;
    private VfxHandle _shield;

    internal double Share { get; private set; }
    internal bool NearVent { get; private set; }
    internal bool Wet { get; private set; }
    internal bool Moving { get; private set; }
    internal bool Trail { get; private set; }
    internal double ShieldWait { get; private set; }
    internal double ShieldLeft { get; private set; }
    internal double Stops => ShieldLeft > 0 ? _stops : 0;
    internal double DraftLeft { get; private set; }

    internal void Keep(TamedHorse mine)
    {
        _mine = mine;
        Share = mine.Heat is >= 0 and <= 1 and var kept ? kept : 0;
    }

    internal void Warm(double amount, string why)
    {
        if (!double.IsFinite(amount) || amount == 0) return;
        Share = Math.Clamp(Share + amount, 0, 1);
        if (_mine is not null) _mine.Heat = Share;
    }

    internal bool Spend(double amount)
    {
        if (!(amount > 0 && amount <= Share)) return false;
        Warm(-amount, "spent");
        return true;
    }

    internal void Step(Heat heat, double seconds, bool moving, bool wet, bool vent)
    {
        Moving = moving;
        Wet = wet;
        NearVent = !wet && vent;
        if (wet) Trail = false;
        Warm(seconds * (wet ? -heat.Cools : vent ? heat.Warms : moving ? heat.Moves : 0), wet ? "water" : vent ? "vent" : "moving");
    }

    /// <summary>On foot as well as under a rider. Sample movement, water and loaded cells together, even on a slow server.</summary>
    internal void Tick(ISaddleHost host, HorseBody horse, double seconds)
    {
        var heat = horse.Mount.Heat!;
        var rules = host.Rules;
        ShieldWait = Math.Max(0, ShieldWait - seconds);
        DraftLeft = Math.Max(0, DraftLeft - seconds);
        ShieldLeft = Math.Max(0, ShieldLeft - seconds);
        if (!rules.StoredHeat || !rules.HeatShield || ShieldLeft <= 0) DropShield(host);
        if (!rules.StoredHeat || !rules.EmberTrail) Trail = false;
        if (!rules.StoredHeat)
        {
            NearVent = false;
            _last = null;
            ClearGlow(horse.Horse, host.Fire);
            return;
        }
        _look += seconds;
        if (_last is not null && _look < Ride.SoundsEvery) return;
        var dt = _look;
        _look = 0;
        if (host.TransformOf(horse.Horse) is not { Position: var at } || host.IsHorseDead(horse.Horse))
        {
            _last = null;
            return;
        }
        var wet = host.Swims(horse.Horse) || host.Depth(at) >= heat.Wet;
        var near = rules.Vents.Near(at, heat.Near) || host.CanSenseGround && Vents.ByLava(at, heat.Lava, heat.Bank, host.GroundUnder);
        Step(heat, dt, _last is { } from && from.DistanceTo(at) >= Ride.Stands * dt, wet, near);
        _last = at;
        if (host.Fire is { } fire) Glow(horse.Horse, fire);
    }

    internal bool Toggle(Heat.Prints prints) => Trail = !Trail && !Wet && Share >= prints.Cost;

    internal bool Print(Heat.Prints prints)
    {
        if (!Trail || !Spend(prints.Cost)) return Trail = false;
        if (Share < prints.Cost) Trail = false;
        return true;
    }

    internal bool Protect(Heat.Protection shield, EntityId body, IHeatHost? fire)
    {
        if (ShieldWait > 0 || !Spend(shield.Cost)) return false;
        (ShieldWait, ShieldLeft, _stops) = (shield.Again, shield.Seconds, shield.Stops);
        _shield = fire?.Shield(body, shield) ?? default;
        return true;
    }

    internal bool Lift(Heat.Column draft, WorldPosition at, EntityId body, bool planted, Func<AirColumn, int> add)
    {
        if (!planted || !NearVent || DraftLeft > 0 || Share < draft.Cost) return false;
        // The first two metres of a column ease into the lift. Reach full strength at the ledge.
        if (add(new(at with { Y = at.Y - 2 }, at with { Y = at.Y + draft.Height }, draft.Radius, draft.Strength, draft.Seconds, body)) <= 0) return false;
        Spend(draft.Cost);
        DraftLeft = draft.Seconds;
        return true;
    }

    internal void EndRide(ISaddleHost host)
    {
        Trail = false;
        DropShield(host);
    }

    private void DropShield(ISaddleHost host)
    {
        ShieldLeft = 0;
        if (!_shield.IsNone) host.Fire?.End(_shield);
        _shield = default;
    }

    /// <summary>Nobody sees a smaller change of 255 than this, and each one is a message to every player.</summary>
    private const int Told = 4;

    /// <summary>The model's glow map contains only the spots. Kiln sends the multiplier to every player, including late arrivals.</summary>
    internal void Glow(EntityId body, IHeatHost? fire = null)
    {
        var bright = (byte)Math.Round(Share * 255);
        if (_shown is { } shown && (shown == bright || Math.Abs(shown - bright) < Told && bright is > 0 and < 255)) return;
        if (fire?.Colors(body, bright) ?? LiveHeat.Glow(body, bright)) _shown = bright;
    }

    internal void ClearGlow(EntityId body, IHeatHost? fire = null)
    {
        if (_shown is not null && (fire?.Colors(body, null) ?? LiveHeat.Glow(body, null))) _shown = null;
    }
}
