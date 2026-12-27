// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal sealed partial class OwnRide
{
    private enum DiveRisk { Clear, Unknown, Water, Tar, Shroud }

    private double _diveLookAt, _diveMissAt, _diveRiderWait;
    private double? _diveFloor;
    private bool _diveLevel, _divePrepared;

    private DiveRisk RiskAt(WorldPosition spot, out double depth)
    {
        // Ask all of them even when the first is still loading. A definite danger always wins.
        var water = host.DiveWater(spot);
        var tar = host.DiveTar(spot);
        var deadly = host.DiveDeadly(spot) | host.DiveDeadly(spot with { Y = spot.Y + 2 });
        depth = water ?? 0;
        if (depth > OwnDive.WaterDepth) return DiveRisk.Water;
        if (tar == Probe.Yes) return DiveRisk.Tar;
        if (deadly == true) return DiveRisk.Shroud;
        return water is >= 0 && tar == Probe.No && deadly == false ? DiveRisk.Clear : DiveRisk.Unknown;
    }

    private DiveRisk RiskOnWay(Vector3 spot, WorldPosition feet, out double air)
    {
        var place = World(spot);
        var risk = RiskAt(place, out var depth);
        air = Math.Max(0, feet.Y - place.Y);
        if (risk == DiveRisk.Water)
        {
            air = Math.Max(0, air - Math.Max(depth, host.WaterOver(place)));
            return risk;
        }
        if (host.WaterOver(feet) > OwnDive.WaterDepth) return DiveRisk.Water;
        var here = host.DiveDeadly(feet);
        if (here == true) return DiveRisk.Shroud;
        return here is null && risk == DiveRisk.Clear ? DiveRisk.Unknown : risk;
    }

    private string? DangerSinceCommit(Vector3 spot, WorldPosition feet)
    {
        var risk = RiskOnWay(spot, feet, out _);
        if (risk is DiveRisk.Water or DiveRisk.Tar or DiveRisk.Shroud) return risk.ToString();
        return ((IOwnLand)this).Ground(spot + Vector3.UnitY * 4) is { } ground && Math.Abs(ground - spot.Y) > 1
            ? "ground changed" : null;
    }

    private Vector3 _diveForecast, _diveAhead, _diveTarget;
    private int _diveSample;

    // A straight projection while she is still tipping over can miss by a hundred metres.
    // Follow the bend on a copy. Load one area each step, giving the impact and rim priority.
    private void LookAheadForDive(in AirWish wish, Vector3 at, double passes, double floor)
    {
        if (_diveWarn is not null) return;
        var way = _way!;
        if (_clock >= _diveLookAt)
        {
            _diveLookAt = _clock + 0.3;
            var to = way.DiveAhead(wish, !_wind.Spent, at + _ordered * (float)Math.Min(passes, DragonNumbers.MovesMost), (float)floor);
            _diveSample = 0;
            if (to.Y > floor + 5) return;
            _diveAhead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level((float)way.Heading));
            _diveForecast = to with { Y = (float)floor };
            var land = ((IOwnLand)this).Ground(_diveForecast + Vector3.UnitY * 12);
            if (land is { } y)
            {
                _diveForecast.Y = (float)y;
                _diveFloor ??= y;
            }
            host.DiveLine(World(at), World(_diveForecast - Vector3.UnitY));
            RiskAt(World(_diveForecast), out _);
            if (land.HasValue && _wind.Share >= OwnDive.BreathCost && _diveLimits.CooldownLeft(DiveNow) <= 0)
                PrepareDive(_diveForecast, _diveAhead);
            _diveSample = 1;
            return;
        }
        if (_diveSample == 0 || _diveSample > 6) return;
        var side = new Vector3(_diveAhead.Z, 0, -_diveAhead.X);
        var sample = _diveSample++;
        switch (sample)
        {
            case 1:
            case 2:
                // The last straight ray can fall just beyond the projected bend, across a cell boundary.
                var near = _diveForecast + (sample == 1 ? 0 : 4) * _diveAhead;
                HasClimbRoom(near, (float)way.Heading, out _);
                if (_diveFloor is null)
                {
                    // No engine height yet. Also ask about the next two cells of a longer descent.
                    var farther = _diveForecast + sample * 8 * _diveAhead;
                    host.DiveLine(World(at), World(farther - Vector3.UnitY));
                    _diveFloor = ((IOwnLand)this).Ground(farther + Vector3.UnitY * 12);
                }
                break;
            case 3: RiskAt(World(_diveForecast - _diveAhead * 5), out _); break;
            case 4: RiskAt(World(_diveForecast - _diveAhead * 12), out _); break;
            case 5: RiskAt(World(_diveForecast + side * 3), out _); break;
            case 6: RiskAt(World(_diveForecast - side * 3), out _); break;
        }
    }

    private void PrepareDive(Vector3 spot, Vector3 ahead)
    {
        _divePrepared = true;
        host.PrepareDive(_body, Rider, World(spot), ahead);
    }

    private void MissedDive(string why)
    {
        if (_clock < _diveMissAt) return;
        _diveMissAt = _clock + 5;
        if (why.StartsWith("unknown ground", StringComparison.Ordinal) && host.DiveFailure is { } reason) why += $", {reason}";
        host.Say($"her dive: no strike at {World(_diveTarget)} ({why}), {_way!.Speed:0.0} m/s, path {_way.Path:0.0} degrees");
    }

    private bool WaitForLand(double air, double tti, string why)
    {
        CancelDiveWarn(keepSite: true);
        // Until the last decision the next question can still succeed. Never invent a warning at commit.
        if (tti <= OwnDive.CommitBefore || air <= -_ordered.Y * OwnDive.CommitBefore)
            PullOutOfDive(Math.Min(air, -_ordered.Y * tti), why);
        return false;
    }

    private void PullOutOfDive(double air, string why)
    {
        CancelDiveWarn();
        MissedDive(why);
        _way!.BreakDive(air);
        (_divePullOut, _divePullHeight, _diveFrom) = (1.6, air, null);
    }

    // Ask the whole route in one pass so a cold first ray does not postpone the next one.
    private Probe HasClimbRoom(Vector3 spot, float yaw, out float rimGround)
    {
        var ahead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
        var rim = spot + ahead * OwnDive.RimAhead(_size);
        var high = OwnDive.ClimbRoomHigh * _size;
        var sky = host.Clear(World(spot + Vector3.UnitY * 2), World(spot + Vector3.UnitY * high));
        var above = host.Clear(World(rim + Vector3.UnitY * 2), World(rim + Vector3.UnitY * high));
        var across = host.Clear(World(spot + Vector3.UnitY * (3 * _size)), World(rim + Vector3.UnitY * (3 * _size)));
        var g = ((IOwnLand)this).Ground(rim + Vector3.UnitY * 6);
        rimGround = (float)(g ?? spot.Y);
        var risk = RiskAt(World(rim with { Y = rimGround }), out _);
        if (sky == false || above == false || across == false || MathF.Abs(rimGround - spot.Y) > OwnDive.MaxRimStep * _size
            || risk is DiveRisk.Water or DiveRisk.Tar or DiveRisk.Shroud) return Probe.No;
        return sky == true && above == true && across == true && g.HasValue && risk == DiveRisk.Clear ? Probe.Yes : Probe.Later;
    }
}
