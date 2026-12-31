// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One meal, then a quiet wait. Whoever left it has the invitation, even with others close by.</summary>
internal sealed class NestMind(NestLife life, WildMind mind, Func<WildWalk> walk, IPlayHost host) : IWildPlay
{
    private enum Part { Watches, Lays, Shields, Eats, Turns, Lowers, Dips, Raises, Ridden, Won }
    private readonly PlayWalk _goes = new(mind, walk, host, Feeding.High);
    private Part _part;
    private double _time, _quiet, _settled;
    /// <summary>It lies in the hollow, whichever way it faces. It has a body where nobody sees it lie down.</summary>
    private bool _lies = true;
    private bool _ready, _armed;
    private WorldPosition _at, _meat;
    private double _yaw;
    private EntityId _player;
    private IFeeding? _meal;
    private IDisposable? _food, _hollow, _loose, _rise;
    private RisingAir? _air;
    private int _column;
    private IReadOnlyList<WildVisitor>? _looked;
    private HashSet<uint> _seen = [];

    internal NestLedge Ledge { get; private set; }
    internal bool Circles => _part == Part.Watches;
    public bool Plays => _part != Part.Won;
    public bool Gone => false;
    public bool GoneToday => false;
    public bool TamedByOne => true;
    public uint Keeps { get; private set; }
    public double? Trust(uint who) => !Plays || Keeps != 0 && Keeps != who ? null : Keeps == 0 ? 0 : _part switch
    {
        Part.Shields => 0.25, Part.Eats => 0.5, Part.Turns or Part.Lowers or Part.Dips or Part.Raises or Part.Ridden => 1, _ => 0
    };

    internal void AtHome(NestLedge ledge, RisingAir air, EntityId body)
    {
        if (_air is not null) return;
        (Ledge, _air) = (ledge, air);
        var foot = ledge.Over(life.Current, up: life.Ends.Foot);
        var top = foot with { Y = ledge.Lip.Y + life.Ends.Top };
        _column = air.Add(new(foot, top, life.Radius, life.Strength, double.PositiveInfinity, body));
    }

    // Kiln sends a loop to the people nearby when it starts. Like tracks, show it again for a
    // newcomer. Reach from the column all the way back to somebody approaching from inland.
    internal void Shows(IReadOnlyList<WildVisitor> players)
    {
        if (ReferenceEquals(_looked, players)) return;
        _looked = players;
        HashSet<uint> here = [];
        foreach (var who in players)
            if (who.At.DistanceTo(Ledge.Home) <= WildNumbers.ComeWithin) here.Add(who.Id);
        var newEyes = !here.IsSubsetOf(_seen);
        _seen = here;
        if (!newEyes) return;
        var foot = Ledge.Over(life.Current, up: life.Ends.Foot);
        Show(ref _rise, life.Feathers, foot);
        Show(ref _loose, life.Feathers, Ledge.Lip);
        Show(ref _hollow, life.Hollow, Ledge.Home with { Y = Ledge.Home.Y + 0.05 });
    }

    private void Show(ref IDisposable? before, string effect, WorldPosition at)
    {
        var within = WildNumbers.ComeWithin + at.DistanceTo(Ledge.Home);
        if (host.Lays(effect, at, Quaternion.Identity, within) is not { } fresh) return;
        if (before is not null) SaddleCoordinator.Quietly(before.Dispose);
        before = fresh;
    }

    private void Now(Part part) => (_part, _time, _quiet) = (part, 0, 0);

    private void Clear()
    {
        Frees();
        Now(Part.Watches);
    }

    private void Frees()
    {
        _meal?.Ends();
        _food?.Dispose();
        (_meal, _food, _player, Keeps, _armed, _ready) = (null, null, default, 0, false, false);
    }

    private void Stands() => (_lies, _settled) = (false, 0);

    public void Ends()
    {
        _air?.Remove(_column);
        _air = null;
        _looked = null;
        _seen.Clear();
        Clear();
        foreach (var thing in (IDisposable?[])[_hollow, _loose, _rise])
            if (thing is not null) SaddleCoordinator.Quietly(thing.Dispose);
        (_hollow, _loose, _rise) = (null, null, null);
    }

    public void Rode(WildRideEnd end, uint who)
    {
        if (end == WildRideEnd.Won) Now(Part.Won);
        else if (end == WildRideEnd.Never) Now(Part.Dips);
        else
        {
            Clear();
            Stands();
        }
    }

    public WildGuide? Guide(uint who)
    {
        if (Trust(who) is null) return null;
        var retreat = Ledge.Over(-life.Setback - life.Retreat - life.Even);
        return _part switch
        {
            Part.Watches when _ready => new("wild/nest-meat", _meat),
            Part.Watches => new("wild/nest-wait", retreat),
            Part.Lays => new("wild/nest-lay", _meat),
            Part.Shields when _armed => new("wild/nest-away", retreat),
            Part.Shields => new("wild/nest-back", retreat),
            Part.Eats => new("wild/nest-eat", _meat),
            Part.Turns or Part.Lowers => new("wild/nest-turn"),
            Part.Dips when _armed => new("wild/nest-away"),
            Part.Dips => new("wild/nest-side", Shoulder),
            _ => null
        };
    }

    private WorldPosition Shoulder
    {
        get
        {
            var point = Flat.Of(_at).Along(_yaw - 90, life.Ahead);
            return new(point.X, _at.Y + Feeding.High, point.Z);
        }
    }

    private bool May(in WildVisitor who)
    {
        if (!_ready || !who.Up || who.Away || Math.Abs(who.At.Y - _at.Y) > Hand.Step) return false;
        var point = _part == Part.Dips ? Shoulder : _meat;
        if (Flat.Of(who.At).To(Flat.Of(point)) > life.Reach) return false;
        var local = Hand.On(_at, _yaw, who.At);
        if (_part == Part.Dips)
        {
            if (who.Id != Keeps || who.Entity != _player || who.Armed || local.X >= 0 || Math.Abs(local.Y) > -local.X) return false;
        }
        else if (_part != Part.Watches || local.Y <= 0 || !host.Carries(who.Entity)) return false;
        return host.Clear(who.At with { Y = who.At.Y + Feeding.High }, _at with { Y = _at.Y + Feeding.High }) == Probe.Yes;
    }

    public (string Key, EntityId Reader)? Offer(IReadOnlyList<WildVisitor> players)
    {
        if (_part is not (Part.Watches or Part.Dips)) return null;
        WildVisitor? best = null;
        foreach (var who in players)
            if ((best is null || who.At.DistanceTo(_at) < best.Value.At.DistanceTo(_at)) && May(who)) best = who;
        return best is { } one ? (_part == Part.Dips ? "prompt/get-on" : "prompt/lay-meat", one.Entity) : null;
    }

    public void Accepts(WildVisitor who)
    {
        if (!May(who)) return;
        if (_part == Part.Watches && host.Feeds(who, life.Meal) is { } meal)
        {
            (_meal, Keeps, _player) = (meal, who.Id, who.Entity);
            Now(Part.Lays);
        }
        else if (_part == Part.Dips && host.GetsOn(who)) Now(Part.Ridden);
    }

    internal void Flying()
    {
        _ready = false;
        Stands();
    }

    public WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine)
    {
        (_at, _yaw, _time) = (at, yaw, _time + seconds);
        _goes.Begins(yaw);
        WildVisitor? visitor = null;
        if (Keeps != 0)
        {
            foreach (var who in players)
                if (who.Id == Keeps && who.Entity == _player && who.Up && !who.Away && who.At.DistanceTo(at) <= life.Leaves) visitor = who;
            if (visitor is { } here) _armed = here.Armed;
            // Nobody comes any more. It gets its shoulder up again as when it has waited long enough.
            else if (_part is Part.Lowers or Part.Dips or Part.Raises)
            {
                Frees();
                if (_part == Part.Dips) Now(Part.Raises);
            }
            else Clear();
        }

        var ground = Flat.Of(at);
        switch (_part)
        {
            case Part.Watches:
                _ready = false;
                if (ground.To(Flat.Of(Ledge.Home)) > life.Even)
                {
                    Stands();
                    return _goes.Walks(seconds, at, Flat.Of(Ledge.Home), WildPace.Walk, fine);
                }
                if (!_lies)
                {
                    if (Math.Abs(Handling.Off(Ledge.Out, yaw)) > WildNumbers.LooksAside / 2)
                    {
                        Stands();
                        return _goes.Faces(seconds, at, ground.Along(Ledge.Out, life.Ahead), fine, WildNumbers.LooksAside / 2);
                    }
                    if (life.Settles is { } down && (_settled += seconds) < down.Seconds) return _goes.Still(down);
                    _lies = true;
                }
                var ahead = ground.Along(yaw, life.Ahead);
                var (found, on) = host.Awaits(new(ahead.X, at.Y + Hand.Step, ahead.Z), 2 * Hand.Step);
                if (found == Probe.Yes && !host.Water(on)) (_meat, _ready) = (on, true);
                return _goes.Still(life.Rests);
            case Part.Lays:
                if (_meal is { Gave: true })
                {
                    _food = host.Stands(life.Meat, _meat, Quaternion.Identity, 0);
                    host.Notes($"Player {Keeps} laid meat at the nest.");
                    Now(Part.Shields);
                }
                else if (_meal is { Is: Fed.Ready }) _meal.Starts(at, yaw);
                else if (_meal is null or { Is: Fed.Over }) Clear();
                return _goes.Still(_part == Part.Lays && _time < life.Covers.Seconds ? life.Covers : life.Guards);
            case Part.Shields:
            case Part.Eats:
                if (_armed || visitor is not { } feeder || ground.To(Flat.Of(feeder.At)) < life.Retreat)
                {
                    if (_part == Part.Eats || _quiet > 0) Now(Part.Shields);
                    return _goes.Still(life.Guards);
                }
                if (_part == Part.Shields)
                {
                    // It eats from the last picture of the folding on: nothing comes between the two.
                    _quiet += seconds;
                    if (_quiet < life.Calms - life.Folds.Seconds) return _goes.Still(life.Guards);
                    if (_quiet < life.Calms) return _goes.Still(life.Folds);
                    Now(Part.Eats);
                    return _goes.Still(life.Eating);
                }
                if (_time >= life.Chews)
                {
                    _food?.Dispose();
                    _food = null;
                    Now(Part.Turns);
                }
                return _goes.Still(life.Eating);
            case Part.Turns:
                // A quarter turn to its left puts the low shoulder on the inland side.
                Stands();
                var turns = Ledge.Out - 90;
                if (Math.Abs(Handling.Off(turns, yaw)) > WildNumbers.LooksAside / 2)
                    return _goes.Faces(seconds, at, ground.Along(turns, life.Ahead), fine, WildNumbers.LooksAside / 2);
                Now(Part.Lowers);
                return _goes.Still(life.Lowers);
            case Part.Lowers:
                if (_time < life.Lowers.Seconds) return _goes.Still(life.Lowers);
                if (Keeps == 0)
                {
                    Now(Part.Raises);
                    return _goes.Still(life.Raises);
                }
                host.Notes($"It offers its left shoulder to {Keeps}.");
                Now(Part.Dips);
                return _goes.Still(life.Dips);
            case Part.Dips:
                if (_time >= life.Invites) Now(Part.Raises);
                return _goes.Still(life.Dips);
            case Part.Raises:
                if (_time < life.Raises.Seconds) return _goes.Still(life.Raises);
                // That ends lying down, and so it stays, whichever way it faces now.
                Clear();
                _lies = true;
                return _goes.Still(life.Rests);
            default:
                return null;
        }
    }
}
