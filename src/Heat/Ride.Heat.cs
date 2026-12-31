// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal sealed partial class Ride
{
    private EmberSteps? _prints;
    internal EmberTrail? Embers { get; init; }

    partial void WarmUp(SaddleTick tick, PlayerInputSample sample, EntityTransform body)
    {
        var rules = host.Rules;
        if (Heat is not { } store || Horse.Mount.Heat is not { } heat || !rules.StoredHeat || _downAfter) return;
        // On its feet or lying over rock, it is all the same.
        var rests = Crawls && Math.Abs(_crawl!.Speed) < Stands && !_crawl.Airborne;
        var stands = _asked == 3 && !store.Moving && !_swims && !_jump.Airborne && Math.Abs(_handling.Pace) < Stands && host.InAir(Horse.Horse) != true;
        switch (_asked)
        {
            case 1 when rules.EmberTrail:
                store.Toggle(heat.Trail);
                break;
            case 2 when rules.HeatShield:
                if (store.Protect(heat.Shield, Horse.Horse, host.Fire)) host.TellWait(Rider, _asked, heat.Shield.Again);
                break;
            case 3 when rules.RisingAirEnabled:
                if (store.Lift(heat.Draft, body.Position, Horse.Horse, Clings || rests || stands, rules.RisingAir.Add))
                {
                    host.Fire?.Column(body.Position, heat.Draft);
                    host.TellWait(Rider, _asked, heat.Draft.Seconds);
                }
                break;
        }
        if (_asked is >= 1 and <= 3) _asked = 0;

        if (!store.Trail || !rules.EmberTrail || Embers is null)
        {
            _prints?.Pause();
            return;
        }
        _prints ??= new(host, Horse, Rider, Embers);
        if (!Crawls) return;
        if (_crawl!.Airborne || _ownState != 0 || !_legs.Mixed) _prints.Pause();
        else _prints.Step(heat.Plants.GetValueOrDefault(Clings ? "climb" : HorseClips.NameOf(_legs.Shows)), _legs.Since, tick.DeltaSeconds, _crawl.Place, _crawl.Attitude, true);
    }

    // After the gait has changed, including a change which keeps the stride underway.
    private void GroundPrints(double seconds, EntityTransform body, RideMotion? ground)
    {
        if (_prints is null || Heat is not { Trail: true }) return;
        if (ground?.Stride is null || _legs.Gait == HorseGait.Standing || Phase != RidePhase.Seated || host.InAir(Horse.Horse) == true)
        {
            _prints.Pause();
            return;
        }
        var name = _legs.Gait == HorseGait.Backing ? "walk_back" : HorseClips.NameOf(_legs.Shows);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(body.YawDegrees * Math.PI / 180));
        _prints.Step(Horse.Mount.Heat!.Plants.GetValueOrDefault(name), _legs.Since, seconds, body.Position, turn, false);
    }

    private uint HeatPose(Legs legs, uint own)
    {
        if (Heat is not { } store || Horse.Mount.Heat is not { } heat) return own;
        var free = own == 0 && Phase == RidePhase.Seated && !_downAfter && !_jump.Airborne && !_swims && !_legs.Crossing && host.Rules.StoredHeat;
        if (!free || legs != Legs.Stand || store.Moving) return own;
        var state = heat.Poses.Rest(store.ShieldLeft, store.DraftLeft, heat);
        return state != 0 && host.Show(Horse.Horse, state) ? state : 0;
    }

    private void TellHeatWaits()
    {
        if (Heat is not { } heat || !host.Rules.StoredHeat) return;
        if (host.Rules.HeatShield && heat.ShieldWait > 0) host.TellWait(Rider, 2, heat.ShieldWait);
        if (host.Rules.RisingAirEnabled && heat.DraftLeft > 0) host.TellWait(Rider, 3, heat.DraftLeft);
    }

    partial void EndHeat() => Heat?.EndRide(host);
}
