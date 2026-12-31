// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One visitor at a time. The only thing spent is the water, when the game confirms a pour.
/// A flare, getting off and a failed descent all leave the stone cool.</summary>
internal sealed class CoolMind : IWildPlay
{
    private enum Mood { Watch, Pouring, Steam, Return, Again, Back, Settle, Approach, Flare, Lower, Ready, Won }
    private readonly WildMind _mind;
    private readonly CoolLife _life;
    private readonly ICoolHost _host;
    private readonly Den _den;
    private readonly HeatStore _heat = new();
    private readonly DenSigns _signs;
    private Mood _mood;
    private Task<bool>? _pour;
    private bool _splash, _warned, _came, _clung;
    private double _since, _yaw;
    private WorldPosition _at;
    private Flat? _last;

    internal CoolMind(WildMind mind, ICoolHost host, CoolLife life)
    {
        (_mind, _life, _host, _den) = (mind, life, host, host.Den);
        _signs = new(host, life);
        Heat(1);
    }

    public bool Plays => _mood != Mood.Won;
    public bool Gone => false;
    public bool GoneToday => false;
    public bool TamedByOne => true;
    public uint Keeps { get; private set; }
    public double? Trust(uint who) => Keeps != 0 && Keeps != who ? null : _mood switch
    {
        Mood.Settle => _since / _life.Settles / 3,
        Mood.Approach or Mood.Flare => 1.0 / 3,
        // Thrown off the wall, they still have what they had before the climb.
        Mood.Lower or Mood.Ready or Mood.Again => 0.5,
        Mood.Won => 1,
        _ => 0,
    };

    public WildGuide? Guide(uint who) => Trust(who) is null ? null : _mood switch
    {
        Mood.Watch => new("cool/stone", _den.Stone),
        Mood.Pouring => new("cool/pouring", _den.Stone),
        Mood.Steam or Mood.Return => new("cool/steam"),
        Mood.Again => new("cool/safe"),
        Mood.Back => new("cool/back"),
        Mood.Settle => new("cool/settle"),
        Mood.Flare => new("cool/still"),
        Mood.Approach => new("cool/side", Beside),
        Mood.Lower => new("cool/belly"),
        Mood.Ready => new("cool/up", Beside),
        _ => null,
    };

    private void Heat(double share)
    {
        _heat.Warm(share - _heat.Share, "stone");
        _heat.Glow(_host.Body, _host.Fire);
    }

    private void Change(Mood next)
    {
        (_mood, _since) = (next, 0);
        if (next is Mood.Flare or Mood.Watch) Heat(1);
        if (next == Mood.Watch) (Keeps, _last, _warned, _came) = (0, null, false, false);
        if (next == Mood.Flare) _warned = true;
    }

    private WorldPosition Beside => WallSense.Add(_den.Stone, _den.Site.Normal * (float)_life.Beside);
    private double Yaw => _den.Site.Yaw - _den.Site.Side * 90;
    private bool Side(WildVisitor who)
    {
        var local = Hand.On(_at, _yaw, who.At);
        return Math.Abs(local.X) >= local.Length() * _life.Side && who.Sneaks;
    }

    private string? Prompt(WildVisitor who)
    {
        if (!who.Up || who.Away || who.InShroud || Keeps != 0 && Keeps != who.Id || Math.Abs(who.At.Y - _at.Y) > Hand.Step) return null;
        if (_mood == Mood.Ready && Side(who) && Hand.Reaches(_mind.Mount, "prompt/get-on", _at, _yaw, who.At)) return "prompt/get-on";
        if (_mood != Mood.Watch) return null;
        var stone = who.At.DistanceTo(_den.Stone);
        var body = who.At.DistanceTo(_at);
        if (stone <= _life.Reach && stone <= body) return "cool/pour";
        return body <= _life.Reach ? "cool/splash" : null;
    }

    public (string Key, EntityId Reader)? Offer(IReadOnlyList<WildVisitor> players)
    {
        (string, EntityId)? best = null;
        var near = double.MaxValue;
        foreach (var who in players)
        {
            if (Prompt(who) is not { } key) continue;
            var target = key == "cool/pour" ? _den.Stone : _at;
            var far = who.At.DistanceTo(target);
            if (far >= near || _host.AwaitsClear(who.At with { Y = who.At.Y + 1 }, target with { Y = target.Y + 1 }) != Probe.Yes) continue;
            (best, near) = ((key, who.Entity), far);
        }
        return best;
    }

    public void Accepts(WildVisitor who)
    {
        if (Prompt(who) is not { } key) return;
        if (_mood == Mood.Ready) { _host.GetsOn(who); return; }
        _splash = key == "cool/splash";
        Keeps = who.Id;
        Change(Mood.Pouring);
        _pour = _host.Pour(who.Entity);
    }

    public WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine)
    {
        (_at, _yaw) = (at, yaw);
        _since += seconds;
        _signs.Step(seconds, players);
        var who = players.FirstOrDefault(p => p.Id == Keeps);
        if (_mood == Mood.Pouring)
        {
            if (_pour is not { IsCompleted: true }) return Idle(_life.Watch);
            if (!_pour.IsCompletedSuccessfully || !_pour.Result)
            {
                if (_pour.Exception is { } error) _host.Notes(error.GetBaseException().Message);
                if (who.Up) _host.Tells(who.Entity, StableReply.No("cool/empty"));
                Change(Mood.Watch);
            }
            else
            {
                var wet = _splash ? at : _den.Stone;
                _host.Bursts(_life.Mist, wet, 1);
                _host.Hiss(_life.Douse, wet, 1);
                Change(_splash ? Mood.Steam : Mood.Back);
            }
            _pour = null;
        }
        if (_mood is Mood.Steam or Mood.Return) return Scurry(seconds);
        var distance = who.At.DistanceTo(_den.Stone);
        if (Keeps != 0 && (!who.Up || who.Away || distance > _life.Leaves)) Change(Mood.Watch);
        if (_mood == Mood.Watch) return Walk(_signs.Vent, seconds, _life.Watch);
        var here = Flat.Of(who.At);
        var moving = _last is { } last && last.To(here) > _life.Still * seconds;
        _last = here;
        switch (_mood)
        {
            case Mood.Again:
                // A walk cannot close the height difference on an uneven bank.
                if (at.DistanceTo(_den.Stone) > _life.Near)
                    return Walk(_den.Stone, seconds, _life.Rest);
                Change(Mood.Ready);
                break;
            case Mood.Back:
                if (distance < _life.Back) return Idle(_life.Watch);
                Change(Mood.Settle);
                goto case Mood.Settle;
            case Mood.Settle:
                if (!_came)
                {
                    if (Flat.Of(at).To(Flat.Of(_den.Stone)) > _life.Approach)
                    {
                        _since = 0;
                        return Walk(_den.Stone, seconds, _life.Rest);
                    }
                    _came = true;
                }
                Heat(Math.Max(_life.Amber, 1 - (1 - _life.Amber) * _since / _life.Settles));
                if (_since >= _life.Settles) { Change(Mood.Approach); return Idle(_life.Rest); }
                return Idle(_since < _life.InFor ? _life.Into : _life.Rest);
            case Mood.Flare:
                if (moving) _since = 0;
                Heat(Math.Max(_life.Amber, 1 - (1 - _life.Amber) * _since / _life.Flares));
                if (_since >= _life.Flares) Change(Mood.Approach);
                else return Idle(_life.Flare);
                break;
            case Mood.Lower:
                if (_since >= _life.Low) Change(Mood.Ready);
                break;
            case Mood.Approach:
                if (distance < _life.Back && (!_warned || moving && !Side(who))) Change(Mood.Flare);
                else if (distance <= _life.Reach && Side(who)) Change(Mood.Lower);
                break;
        }
        return Idle(_mood switch { Mood.Flare when _since < _life.Flares => _life.Flare, Mood.Lower => _life.Belly, _ => _life.Rest });
    }

    private WildStep Idle(string name) => new(Yaw, Yaw, 0, _life.State(name), 0);

    private WildStep Walk(WorldPosition to, double seconds, string idle)
    {
        var from = Flat.Of(_at);
        var goal = Flat.Of(to);
        var far = from.To(goal);
        if (far <= _life.Approach) return Idle(idle);
        var way = from.Toward(goal);
        return new(way, way, Math.Min(_life.Climb, far / seconds), HorseClips.IdOf(Legs.Walk), 0);
    }

    private WildStep? Scurry(double seconds)
    {
        if (_mood == Mood.Steam && _since >= _life.Steam) Change(Mood.Return);
        var up = _mood == Mood.Steam;
        var foot = _den.Wall(0, _life.Clear);
        if (_at.DistanceTo(foot) <= _life.Approach) _clung = up;
        var target = up ? _clung ? _den.Wall(0, _den.Height / 2) : foot : _clung ? foot : _signs.Vent;
        var delta = WallSense.Delta(target, _at);
        var lands = !up && !_clung && delta.Length() < _life.Approach;
        var speed = delta / (float)Math.Max(seconds, delta.Length() / _life.Scurries);
        var pitch = 90 * Math.Clamp((_at.Y - _den.Stone.Y) / _life.Clear, 0, 1);
        var answer = _host.Leap(new(speed, up ? _den.Site.Yaw + 180 : _den.Site.Yaw, up ? pitch : -pitch, lands,
            _life.State(up && _clung && delta.Length() < _life.Approach ? _life.Cling : _life.Scurry)));
        if (answer == LeapAnswer.Refused || !up && (answer == LeapAnswer.Grounded || _since >= _life.Steam))
        {
            _clung = false;
            Change(Mood.Watch);
            return Idle(_life.Watch);
        }
        return null;
    }

    public (WildNumbers.Kind Kind, IThrowRow Row)? Rides(HorseRarity rarity) =>
        (_mind.Life.Of(rarity), new CoolRow(_host, _life, _heat));

    public void Rode(WildRideEnd end, uint who)
    {
        if (end == WildRideEnd.Won) Change(Mood.Won);
        else { Change(Mood.Again); Heat(_life.Amber); }
    }

    public void Ends()
    {
        _signs.Dispose();
        _heat.ClearGlow(_host.Body, _host.Fire);
    }
}
