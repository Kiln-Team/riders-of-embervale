// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>It leads the banks above the valley. Coming back it keeps the pace, the rider steers across
/// the wind and calls the flare. Only the talons at this nest end the ride. No throw or key deadline.</summary>
internal sealed class NestRide(NestLife life, NestLedge ledge, ISaddleHost host, Func<WorldPosition, Probe>? deadly = null)
{
    private enum Part { Out, Banks, Round, Through, Home, Grip }
    private Part _part;
    private double _since, _matched, _entered, _lookIn, _rests, _hangs;
    private int _banks, _failed;
    private bool _brakes, _ready, _inLift, _caught;
    private Vector3? _velocity;
    private Vector3 _last;
    private string _line = "wild/nest-out";

    /// <summary>It waits for its rider like this.</summary>
    internal WildAct Low => life.Dips;
    internal WildGuide Guide => new(_line, ledge.Over(life.Current), ledge.Lip);
    internal double Done => (_banks + (_part is Part.Home or Part.Grip ? 1 : 0)) / (life.Banks + 2.0);
    internal bool Won(bool held, WorldPosition? lip) => _part == Part.Grip && _ready &&
        (host.Rules.Perching ? held && lip is { } at && at.DistanceTo(ledge.Lip) <= life.Placed : _since >= life.Perch.Touch);

    /// <summary>It can't get back there with them, and that isn't their doing: it has tried again, and that came to nothing too.</summary>
    internal bool Lost => _failed >= WildNumbers.NestFails;

    private void Next(Part part) => (_part, _since, _matched, _ready, _caught, _rests, _hangs) = (part, 0, 0, false, false, 0, 0);
    private double Inward => ledge.Out + 180;

    internal AirWish Steer(double dt, in SkySight now, in PlayerInputSample keys, bool helps, SkyWay way, bool catching)
    {
        (_velocity, _inLift) = (null, false);
        _since += _part == Part.Banks ? dt : SaddleTick.Moved(dt);
        var fresh = keys.Status == PlayerInputStatus.Fresh && keys.Fields.HasFlag(PlayerInputFields.Move);
        var move = fresh && float.IsFinite(keys.Move.X) && float.IsFinite(keys.Move.Y) ? keys.Move : default;
        var hard = host.Rules.WildHard;
        var local = Hand.On(ledge.Lip, ledge.Out, now.At);
        if (_part == Part.Out && local.Y >= life.Out - life.Wide) Next(Part.Banks);
        if (_part is Part.Out or Part.Banks) return Banks(dt, now, way, move.X, helps, hard);
        if (_part == Part.Round) return Round(dt, now, way);
        if (_part != Part.Through && Hangs(dt)) return Again(now);
        var follows = helps || _part != Part.Through || _line switch { "wild/nest-right" => move.X > 0, "wild/nest-left" => move.X < 0, _ => true };

        var pace = life.Glide * (helps ? Math.Min(hard, 1) : hard);
        var brake = move.Y < -Reins.BackPull && keys.Fields.HasFlag(PlayerInputFields.Sprint) && keys.Held.HasFlag(PlayerInputButtons.Sprint);
        var wish = _part == Part.Through ? Through(now, local, pace, move.X, helps, hard)
            : Home(now, local.Y, pace, helps || brake, catching);

        // Something may have been built across a measured approach. The last few metres belong to
        // PerchSearch. Until then look ahead by the actual line of flight, including a rider's turn.
        if (_part is Part.Through or Part.Home && _velocity is { } v && (_lookIn -= dt) <= 0)
        {
            _lookIn = SkyNumbers.WatchesEvery;
            var seconds = Math.Min(SkyNumbers.WatchesFor, Math.Max(0, local.Y - life.Grip) / pace);
            var ahead = WallSense.Add(now.At, v * (float)seconds);
            if (deadly?.Invoke(ahead) == Probe.Yes || SkyWay.Free(host.ClearAbove, now.At, ahead) == Probe.No)
            {
                // Where nobody told them to steer they may well meet a rock.
                if (follows) _failed++;
                return Again(now);
            }
        }
        return wish;
    }

    // It gets nowhere: nothing the rider does could change that.
    private bool Hangs(double dt)
    {
        if ((_hangs += SaddleTick.Moved(dt)) < 2 * life.Retry) return false;
        _hangs = 0;
        _failed++;
        return true;
    }

    private AirWish Banks(double dt, in SkySight now, SkyWay way, float side, bool helps, double hard)
    {
        var at = Flat.Of(now.At);
        var middle = Flat.Of(ledge.Over(life.Out));
        var sign = _banks % 2 == 0 ? -1 : 1;
        var yaw = _part == Part.Out ? at.Toward(middle) : SkyWay.Round(at, middle, life.Wide, sign);
        var wish = way.Step(dt, now, new(yaw, ledge.Lip.Y + life.Over, life.Rise));
        if (_part == Part.Out || way.Bend != 0) Hangs(dt);
        if (_part == Part.Out) return wish;

        _line = sign < 0 ? "wild/nest-bank-left" : "wild/nest-bank-right";
        // A long bank, as many turns as they need. Their weight tightens the turn.
        if (way.Bend == 0 && now.Wings!.Turn * sign > 0)
        {
            var lean = helps ? 1 : Math.Clamp(sign * side, 0, 1);
            _matched += dt * lean;
            wish = wish with { Side = sign * lean * life.Lean };
        }
        if (_matched >= life.Hold * hard && _since >= life.Turn)
        {
            _banks++;
            Next(_banks < life.Banks ? Part.Banks : Part.Round);
        }
        return wish;
    }

    // It comes round to one side of the column. Wait for both the body and the heading before
    // asking the rider to take over.
    private AirWish Round(double dt, in SkySight now, SkyWay way)
    {
        if (_line != "wild/nest-again" || _since >= life.Wait) _line = "wild/nest-round";
        var at = Flat.Of(now.At);
        var start = ledge.Over(life.Out, life.Wide, life.Rise);
        var to = at.To(Flat.Of(start));
        var faces = to < life.Radius ? Inward : at.Toward(Flat.Of(start));
        var wish = way.Step(dt, now, new(faces, start.Y, life.Rise, Far: to));
        Hangs(dt);
        if (_since <= _rests) wish = wish with { Beats = false, Beating = false };
        if (way.Bend != 0 || way.Over > start.Y) return wish;
        if (now.At.DistanceTo(start) < life.Placed && Math.Abs(Handling.Off(Inward, now.Heading)) < life.Align)
        {
            (_entered, _brakes, _lookIn) = (double.NaN, false, 0);
            Next(Part.Through);
        }
        return Toward(now.At, start, life.Pace, wish);
    }

    private AirWish Through(in SkySight now, Vector2 local, double pace, float side, bool helps, double hard)
    {
        var (across, far, high) = (local.X, local.Y, now.At.Y - ledge.Lip.Y);
        if (far < life.Current - life.Radius || Math.Abs(across) > life.Wide + life.Radius ||
            _since >= life.Retry + (life.Out - life.Current) / pace) return Again(now);

        var at = Flat.Of(now.At);
        var distance = at.To(Flat.Of(ledge.Over(life.Current)));
        var wind = host.Rules.RisingAirEnabled;
        var inside = distance < life.Radius && (!wind || host.Rules.RisingAir.LiftAt(now.At) > 0);
        if (inside && double.IsNaN(_entered)) _entered = high;
        if (inside && high >= _entered + life.Rise)
        {
            Next(Part.Home);
            _line = "wild/nest-home";
            return Home(now, far, pace, helps, false);
        }

        // Level off before the feathers. With currents off a wingbeat lifts it in that same place.
        _inLift = inside && wind;
        var centre = Math.Abs(across) <= life.Placed / hard;
        _line = !centre ? across > 0 ? "wild/nest-right" : "wild/nest-left" : inside ? "wild/nest-rise" : "wild/nest-straight";
        var steer = helps ? Math.Clamp(across / life.Glide, -1, 1) : Math.Clamp(side, -1, 1);
        var up = inside ? wind ? 0 : life.Strength * life.Lift : Math.Clamp(-high, -life.Glide, life.Glide);
        var to = ledge.Over(far - pace, across - steer * life.Glide, high + up);
        return Toward(now.At, to, life.Pace, new(0, 0, false, false, inside && !wind, 0, at.Toward(Flat.Of(to)), Wings.LevelLook));
    }

    private AirWish Home(in SkySight now, double far, double pace, bool brake, bool catching)
    {
        var grip = ledge.Over(life.Grip);
        if (_part == Part.Home)
        {
            if (far <= life.Flare)
            {
                _brakes |= brake;
                _line = _brakes ? "wild/nest-catch" : "wild/nest-flare";
            }
            if (far <= life.Grip + life.Placed)
            {
                if (!_brakes) return Again(now);
                Next(Part.Grip);
            }
        }
        if (_part == Part.Grip)
        {
            if (_caught && !catching)
            {
                // The ledge didn't hold it. It is on its way back from there already: first it ends the beats of that.
                _last = now.Wings!.Velocity;
                var again = Again(now) with { Beats = false };
                _rests = life.Perch.Miss is { } miss ? miss.GoesOver - miss.Free : 0;
                _failed++;
                return again;
            }
            _caught = catching;
            if (!catching && _since >= life.Wait)
            {
                _failed++;
                return Again(now);
            }
            // While the catch clip plays it moves the feet itself. Keep asking until the talons hold.
            _ready |= now.At.DistanceTo(grip) < life.Perch.Shelf && Math.Abs(Handling.Off(Inward, now.Heading)) < life.Align;
        }
        return Toward(now.At, grip, _brakes ? pace / 2 : pace, new(_brakes ? -1 : 0, 0, _ready, false, false, 0, Inward, Wings.LevelLook));
    }

    private AirWish Again(in SkySight now)
    {
        _line = "wild/nest-again";
        Next(Part.Round);
        _velocity = Vector3.UnitY * (float)life.Glide;
        return new(0, 0, false, true, false, 0, now.Heading, Wings.LevelLook);
    }

    private AirWish Toward(WorldPosition at, WorldPosition to, double speed, AirWish wish)
    {
        var delta = WallSense.Delta(to, at);
        _velocity = delta * (float)Math.Min(1, speed / Math.Max(delta.Length(), double.Epsilon));
        return wish;
    }

    // Only the approach has a fixed pace. Keep Flight's real bank lift and ease into each new order.
    // Flight itself still owns collision, stall recovery, poses, seat and fall protection.
    internal Vector3 Velocity(Vector3 flies, double rise, double dt)
    {
        if (_velocity is not { } aim) return _last = flies;
        if (_inLift) aim.Y += (float)rise;
        return _last = Vector3.Lerp(_last, aim, (float)(1 - Math.Exp(-dt / life.Ease)));
    }
}
