// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="DragonCharges"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface IChargeScreen
{
    /// <summary>As <see cref="IBreathScreen.Jaws"/>.</summary>
    JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way);
    /// <summary>The upper end of her throat (<see cref="DragonKinds.NeckSlot"/>) and how it is turned, as this screen draws it now; null if it doesn't know.</summary>
    (WorldPosition At, Quaternion Turn)? Neck(EntityId body);
    VfxHandle Begin(string look, WorldPosition at, Quaternion turn, float size, in BreathTold told);
    void Tell(VfxHandle look, WorldPosition at, Quaternion turn, in BreathTold told);
    void End(VfxHandle look, bool atOnce);
}

/// <summary>
/// The fire that riders hold back, on one player's screen: between her jaws and on her throat (<see cref="DragonCharge"/>). The server says when it begins and how it ends; from there each game counts by
/// itself and puts both to the jaws and the neck it draws, at every step.
/// </summary>
internal sealed class DragonCharges(IChargeScreen screen)
{
    /// <summary>Seconds after which one is over that nobody says anything more about: the server says it again every second (<see cref="OwnRide.AgainEvery"/>).</summary>
    internal const double Silence = 2.5;

    private sealed class Charge(HeldFire fire)
    {
        internal HeldFire Fire => fire;
        internal VfxHandle Jaws, Neck;
    }

    private readonly ConcurrentQueue<DragonChargeWord> _heard = new();
    private readonly Dictionary<EntityId, Charge> _charges = [];

    /// <summary>Any thread.</summary>
    internal void Hear(DragonChargeWord word)
    {
        if (word.Sound) _heard.Enqueue(word);
    }

    internal bool Any => !_heard.IsEmpty || _charges.Count > 0;

    /// <summary>The game's main thread, at every step of the world on this screen.</summary>
    internal void Step(double now)
    {
        while (_heard.TryDequeue(out var word)) Take(word, now);
        foreach (var (body, charge) in _charges)
        {
            charge.Fire.Silence(now);
            if (Step(body, charge, now)) continue;
            Drop(charge);
            _charges.Remove(body);
        }
    }

    private void Take(DragonChargeWord word, double now)
    {
        var last = _charges.GetValueOrDefault(word.Body);
        if (HeldFire.Hears(last?.Fire, word, now) is not { } fire || fire == last?.Fire) return;
        if (last is not null) Drop(last);
        _charges[word.Body] = new(fire);
    }

    /// <returns>False: nothing of it is left.</returns>
    private bool Step(EntityId body, Charge charge, double now)
    {
        var fire = charge.Fire;
        var told = fire.Phase == DragonPhase.Sign ? DragonCharge.Holds(now - fire.Since) : DragonCharge.Ended(fire.Held, now - fire.Ended, fire.Phase == DragonPhase.Now);
        if (told is not { } says) return false;
        switch (screen.Jaws(body, out var mouth, out var way))
        {
            case JawsSeen.Drawn:
                Shows(ref charge.Jaws, DragonKinds.Charge, mouth, DragonBreaths.Up(way), fire.Size, says);
                if (screen.Neck(body) is { } neck) Shows(ref charge.Neck, DragonKinds.Neck, neck.At, neck.Turn, fire.Size, says);
                break;
            // Without her jaws there is nowhere to put it. The answer comes a step after the question, and until then it stays where it was.
            case not JawsSeen.NotYet:
                Drop(charge);
                break;
        }
        return true;
    }

    private void Shows(ref VfxHandle look, string name, WorldPosition at, Quaternion turn, float size, in BreathTold told)
    {
        // What ends already isn't begun: whoever sees her only now sees nothing of it.
        if (!look.IsNone) screen.Tell(look, at, turn, told);
        else if (told.Down == 0) look = screen.Begin(name, at, turn, size, told);
    }

    private void Drop(Charge charge)
    {
        if (!charge.Jaws.IsNone) screen.End(charge.Jaws, true);
        if (!charge.Neck.IsNone) screen.End(charge.Neck, true);
        (charge.Jaws, charge.Neck) = (VfxHandle.None, VfxHandle.None);
    }

    /// <summary>Everything goes out at once.</summary>
    internal void End()
    {
        _heard.Clear();
        foreach (var charge in _charges.Values) Drop(charge);
        _charges.Clear();
    }
}
