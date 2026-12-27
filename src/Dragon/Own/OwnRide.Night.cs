// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What everybody near is told of the Stolen Night on her: each game draws its stars from that (<see cref="NightShow"/>; out/dragon/armour/fx/NIGHT.md).</summary>
internal sealed partial class OwnRide
{
    /// <summary>Seconds between two words while she wears it, and while the dive with shut wings leaves its stars, which need the way she flies.</summary>
    internal const double StarsAgain = 1, DiveAgain = 0.1;

    private NightSeen _toldWhat;
    private bool _toldMoon, _boosted;
    private double _starsIn, _nightfall = double.NaN;
    private bool? _wasNight;
    private WorldPosition _toldAt;

    private void Stars(double passes, WorldPosition feet)
    {
        var (rules, night) = (host.Rules, host.IsNight);
        // What she is drawn with, not what she should wear: as long as the game can't give her that look there is no wing for them.
        var worn = _drawn == DragonArmor.Key && host.ShowsStars && rules.EffectsAmount != EffectsAmount.Off;
        var ridden = _asked && Carries && _seat.Status == RideStatus.Active;
        // Night falls while somebody is on her: the moon. Who gets on after dark has missed it.
        if (!worn || !ridden || !night) _nightfall = double.NaN;
        else if (_wasNight == false) _nightfall = _clock;
        _wasNight = night;
        var boosted = _boosted;
        _boosted = false;
        _toldAt = feet;
        if (!worn)
        {
            Unsays();
            return;
        }
        var shuts = _feet is null && _way is { Plunges: true };
        var what = NightSeen.Worn | (night ? NightSeen.Night : 0) | (ridden ? NightSeen.Ridden : 0) | (shuts ? NightSeen.Shuts : 0)
            | (_feet is not null && _ordered.LengthSquared() < 0.25f ? NightSeen.Still : 0) | (rules.EffectsAmount == EffectsAmount.Reduced ? NightSeen.Less : 0);
        var moon = _clock - _nightfall < NightShow.MoonLasts ? (float)(_clock - _nightfall) : -1;
        var once = (boosted ? NightSeen.Boosts : 0) | (night && ridden && Phase == OwnPhase.Flies && !Borrowed && host.FirstNightRide(Rider) ? NightSeen.First : 0);
        if ((_starsIn -= passes) > 0 && once == 0 && what == _toldWhat && moon >= 0 == _toldMoon) return;
        _starsIn = shuts ? DiveAgain : StarsAgain;
        (_toldWhat, _toldMoon) = (what, moon >= 0);
        host.Stars(feet, new(_body, what | once, _size, shuts ? _ordered : default, moon));
    }

    /// <summary>It is off her, or she is going: every game ends what it shows of it.</summary>
    private void Unsays()
    {
        if (_toldWhat == NightSeen.Nothing) return;
        _toldWhat = NightSeen.Nothing;
        host.Stars(_toldAt, new(_body, NightSeen.Nothing, 1, default, -1));
    }
}
