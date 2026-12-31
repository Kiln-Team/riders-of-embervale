// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal sealed partial class Flight
{
    private StrikePass? _strike;
    /// <summary>What the rider asked for in a dive. The wings open at once, and it happens as soon as they carry again.</summary>
    private (bool Lands, bool LetsGo) _after;
    internal bool Striking => _strike is not null;
    internal bool PullOut => _strike?.PullOut == true;
    internal bool HoldsStrike { private get; set; }

    internal bool Fold(DivingStrike how, HorseBlows blows, HorseMoment who, WorldPosition at, in PlayerInputSample sample)
    {
        if (Part != FlightPart.Flies || _wings.Rolls || Striking || Catching || Own is not null || _wet || _drops ||
            !double.IsNaN(_gets) || world is not IStrikeWorld sky) return false;
        var look = (sample.Fields & PlayerInputFields.Look) != 0 ? sample.Look : default;
        var sight = sky.SightOf(who.Rider, new(at with { Y = at.Y + horse.Mount.Headroom }, look));
        var mark = sight.Pick(world.Blows, who, at, how.Reach, how.Angle);
        _strike = new(how, world, blows, who.Rider, mark, at);
        return true;
    }

    partial void TryStrike(RideSnapshot ride, in AirKeys keys, in AirNow now, AirMet? met, double dt, ref bool handled)
    {
        if (_strike is not { } pass) return;
        if (Part != FlightPart.Flies || Own is not null || _drops || now.Place != AirPlace.Air || !double.IsNaN(_gets) || !world.Rules.DivingStrike)
        {
            _strike = null;
            return;
        }

        _after = (_after.Lands || keys.Lands, _after.LetsGo || keys.LetsGo);
        var at = _was!.Value;
        var previous = now.Ordered + world.Blown(horse.Horse, now.Ordered);
        var velocity = pass.Step(_wings, keys.Wish, at, previous, HoldsStrike && _after == default, met is { Alive: false } || _untold > 0,
            _water > 0 ? _over : now.Height, dt);
        (_heading, _askew, _sink) = (_wings.Heading, 0, 0);
        Tires(dt);
        if (pass.Hits) Pushes = (AirPush.Hits, 0);
        var (look, clip) = pass.Shows(_looks);
        _show.Go(look);
        var picture = _show.Move(dt, pass.Nose);
        if (clip is not null)
            picture = picture with { State = clip.State, Seat = horse.Mount.Rider.Through(clip.State) ?? picture.Seat };
        // Movement is the way we swept. No extra translation to follow the picture's leaning pivot.
        Order(ride, velocity, picture with { Aside = default }, dt);
        if (pass.Over) _strike = null;
        handled = true;
    }
}
