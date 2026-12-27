// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse.Tests;

/// <summary>What somebody does whom she hunts (the last: stands, and runs off a third of a second after she begins her sign), at the speeds of the game's players: they jog at 5 metres a second, sprint at 8, and a roll takes them some 4 metres in half a second.</summary>
internal enum Plays { Stands, SprintsOff, SprintsAcross, JogsOff, JogsAcross, Zigzags, SprintsAtHer }

/// <summary>What they do shortly before the blow.</summary>
internal enum Tries { Nothing, RollsAside, RollsOn, TurnsAside, Stops, StepsAside }

/// <summary>One hunt up to the end of the first leap, on a flat meadow at 60 steps a second.</summary>
internal sealed class HunterChase
{
    internal const double Dt = 1.0 / 60;
    private const double Jogs = 5, Sprints = 8, Rolls = 7.5, RollsFor = 0.55, NoBlowFor = 0.45, Quick = 50;

    private readonly FakeProwl _game = new() { Moves = Dt };
    private readonly HunterMind _cat;
    private readonly Plays _plays;
    private readonly Tries _tries;
    private readonly double _triesAt, _turn, _side;
    private WildVisitor _who = new(new EntityId(500), 5, default, Looks: Vector3.UnitZ);
    private Vector2 _speed;
    private double _way, _t, _saw = double.NaN;

    /// <summary>Seconds from the beginning to her blow, and to her order to leap. Not a number: there was none.</summary>
    internal double Blow { get; private set; } = double.NaN;
    internal double Leapt { get; private set; } = double.NaN;
    internal double Far { get; private set; }
    internal bool Hit => _cat.Strikes > 0;
    internal bool Missed => _cat.Misses > 0;
    internal bool Signs { get; private set; }
    internal IReadOnlyList<string> Notes => _game.Noted;
    /// <summary>What she showed in the air and as she came down.</summary>
    internal IEnumerable<uint> Shown => _game.Orders.Select(order => order.Shows).Distinct();

    private HunterChase(Plays plays, Tries tries, double triesAt, Random dice)
    {
        (_plays, _tries, _triesAt) = (plays, tries, triesAt);
        var mind = new WildMind(new WildHorseDeal(0, 0, 77, HorseGifts.Average, WildCat.Coat));
        var walk = new WildWalk(mind.Mount);
        var life = WildCat.Life.Hunts!;
        _cat = new HunterMind(life, mind, () => walk, _game);
        var (least, most) = plays is Plays.SprintsOff or Plays.SprintsAcross or Plays.Zigzags ? life.BehindRunner : life.Behind;
        _game.At = new(0, 0, -(least + (most - least) * dice.NextDouble()));
        _turn = (dice.NextDouble() - 0.5) * 2;
        _side = dice.Next(2) == 0 ? -1 : 1;
        // Who runs off does it within 25 degrees of straight away from her; who crosses her way within 25 of square.
        _way = plays is Plays.SprintsAcross or Plays.JogsAcross ? _side * (90 + 25 * _turn) : 25 * _turn;
        _t = -dice.NextDouble() * Dt;
        _cat.Begins(5);
    }

    internal static HunterChase Runs(Plays plays, Tries tries, double before, int seed)
    {
        var clean = new HunterChase(plays, Tries.Nothing, double.PositiveInfinity, new(seed));
        clean.Goes();
        if (tries == Tries.Nothing || double.IsNaN(clean.Blow)) return clean;
        var one = new HunterChase(plays, tries, clean.Blow - before, new(seed));
        one.Goes();
        return one;
    }

    private void Goes()
    {
        var (harm, over) = (WildCat.Life.Hunts!.HarmAfter, 0.0);
        for (var i = 0; i < 60 * 60 && over < 0.25; i++)
        {
            Moves();
            var step = _cat.Step(Dt, _game.At, _game.Yaw, [_who]);
            _t += Dt;
            // A little longer, until one sees how it ends.
            if (Hit || Missed) over += Dt;
            if (step is { } on)
            {
                var to = Flat.Of(_game.At).Along(on.Way, on.Speed * Dt);
                (_game.At, _game.Yaw) = (new(to.X, 0, to.Z), on.Yaw);
            }
            Signs |= _cat.Does == Prowl.Gathers;
            if (_cat.Does == Prowl.Gathers && double.IsNaN(_saw)) _saw = _t;
            if (_cat.Does == Prowl.Leaps && double.IsNaN(Leapt)) Leapt = _t;
            if (_cat.Does == Prowl.Lands && double.IsNaN(Blow)) Blow = _t + harm;
        }
        Far = Flat.Of(_game.At).To(Flat.Of(_who.At));
    }

    private void Moves()
    {
        var (way, speed) = _plays switch
        {
            Plays.Stands => (_way, 0),
            Plays.SprintsAtHer => (_way, _t >= _saw + 0.33 ? Sprints : 0),
            Plays.JogsOff or Plays.JogsAcross => (_way, Jogs),
            Plays.Zigzags => (_way + (Math.Floor((_t + 10 + _turn) / 0.8) % 2 == 0 ? 45 : -45), Sprints),
            _ => (_way, Sprints),
        };
        var (since, dodges, quick) = (_t - _triesAt, false, Quick);
        var hers = Flat.Of(_game.At).Toward(Flat.Of(_who.At));
        if (since >= 0)
            switch (_tries)
            {
                case Tries.RollsAside or Tries.RollsOn when since < RollsFor:
                    (way, speed, dodges, quick) = ((_plays == Plays.Stands ? hers : way) + (_tries == Tries.RollsAside ? 90 * _side : 0), Rolls, since < NoBlowFor, 200);
                    break;
                case Tries.TurnsAside:
                    way += 90 * _side;
                    break;
                case Tries.Stops:
                    speed = 0;
                    break;
                case Tries.StepsAside:
                    (way, speed) = (90 * _side, Sprints);
                    break;
            }
        var (sin, cos) = Math.SinCos(way * Math.PI / 180);
        var wants = new Vector2((float)(sin * speed), (float)(cos * speed));
        var off = wants - _speed;
        _speed = off.Length() <= quick * Dt ? wants : _speed + Vector2.Normalize(off) * (float)(quick * Dt);
        _who = _who with { At = new(_who.At.X + _speed.X * Dt, 0, _who.At.Z + _speed.Y * Dt), Dodges = dodges };
        if (_speed.Length() > 1) _who = _who with { Looks = Vector3.Normalize(new(_speed.X, 0, _speed.Y)), Faces = Math.Atan2(_speed.X, _speed.Y) * 180 / Math.PI };
    }
}
