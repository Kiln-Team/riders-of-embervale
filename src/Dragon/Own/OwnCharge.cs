// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// The fire a rider holds back. They hold one key: their look is for the fire, and it gathers in her throat, the longer the hotter and the farther. Letting go of that key fires nothing: what gathered
/// sinks back. They hold the other one as well: it comes, and burns for as long as both are down and she has breath for it. What sets it off and what ends it is said here and nowhere else.
/// </summary>
internal sealed class OwnCharge
{
    /// <summary>The key they aim with is down; and they have let go of it since the last step, however short that was.</summary>
    private bool _down, _let;
    /// <summary>They have pressed the other one while the first was down, and that hasn't lit it yet; and it is still down since then.</summary>
    private bool _shoots, _keeps;
    /// <summary>Seconds it has burnt; and those until her jaws have shut after it.</summary>
    private double _burnt, _shuts;

    /// <summary>Seconds for which it has been held back; once it comes, for how long it was.</summary>
    internal double Held { get; private set; }
    /// <summary>It gathers.</summary>
    internal bool Charges { get; private set; }
    /// <summary>It comes, for as long as both keys are down.</summary>
    internal bool Fires { get; private set; }
    /// <summary>Their look is for the fire: from the key on, while it burns, and in between when they hold on to the key for the next one.</summary>
    internal bool Aims { get; private set; }
    /// <summary>Already held, even before the flight step that begins aiming.</summary>
    internal bool WantsAim => _down;

    /// <summary>How much of it there is, 0 to 1: nothing more than the least until she can fire at all.</summary>
    internal double Share => Of(Held);
    internal double Reaches => double.Lerp(OwnNumbers.ReachLeast, OwnNumbers.ReachMost, Share);
    internal double Hot => double.Lerp(1, OwnNumbers.HotMost, Share);

    internal static double Of(double held) => Math.Clamp((held - DragonCharge.Ready) / (DragonCharge.Full - DragonCharge.Ready), 0, 1);

    /// <summary>What the rider's game says of their keys.</summary>
    internal void Hear(OwnWord word)
    {
        switch (word)
        {
            case OwnWord.Aims:
                _down = true;
                break;
            case OwnWord.Rests:
                (_let, _down, _shoots, _keeps) = (_down || _let, false, false, false);
                break;
            case OwnWord.Fires:
                // A little too early is not too late: as long as they hold on it comes as soon as she can.
                _shoots = _keeps = _down;
                break;
            case OwnWord.Stops:
                // However short they pressed it, she could have: then it comes, as short as it gets.
                (_keeps, _shoots) = (false, _shoots && Charges && Held >= DragonCharge.Ready);
                break;
            case OwnWord.Breaks:
                (Charges, _down, _let, _shoots, _keeps) = (false, false, false, false, false);
                break;
        }
    }

    /// <param name="seconds">Of the rider's own time: they count along.</param>
    /// <param name="can">She flies with them, has breath for it and does nothing else with her head.</param>
    /// <param name="stands">On the ground: and she has come to a stand. Until then they aim already, and it doesn't gather yet.</param>
    /// <param name="strikes">She can't only because of a blow, and that is over soon: both keys still down then are for her fire. Whoever holds Attack for a bite and the other one after it doesn't press it again.</param>
    internal void Step(double seconds, bool can, bool stands = true, bool strikes = false)
    {
        var let = _let || !_down;
        _let = false;
        _shuts = Math.Max(0, _shuts - seconds);
        // Keys that are down when she can't light nothing by themselves later: or she would spit at every bit of breath that comes back.
        if (!can && !strikes) (_shoots, _keeps) = (false, false);
        if (Fires && (!can || (_burnt += seconds) >= OwnNumbers.FireLeast && !_keeps)) (Fires, _shuts) = (false, OwnNumbers.ShutsJaws);
        if (Charges)
        {
            Held += seconds;
            if (!can || let) Charges = false;
            else if (_shoots && Held >= DragonCharge.Ready) (Charges, Fires, _shoots, _burnt) = (false, true, false, 0);
        }
        else if (_down && can && stands && !Fires && _shuts <= 0) (Charges, Held) = (true, 0);
        Aims = Fires || _down && can;
    }

    /// <summary>Broken off, whatever it was: nobody flies her now. The key may still be down.</summary>
    internal void Ends() => (Charges, Fires, Aims, _shoots, _keeps, _burnt, _shuts) = (false, false, false, false, false, 0, 0);

    /// <summary>And whoever held the key is gone.</summary>
    internal void Forgets()
    {
        Ends();
        (_down, _let) = (false, false);
    }
}
