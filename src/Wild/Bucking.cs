// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>Where a throw sends the rider.</summary>
internal enum BuckThrow
{
    /// <summary>The hind legs go up.</summary>
    Forward,
    Left, Right,
    /// <summary>It rears: the rider slides back.</summary>
    Back,
    /// <summary>A tired hop on the spot. Nobody falls off of it.</summary>
    Hop,
    /// <summary>One that runs leaps: the rider is left behind it.</summary>
    Leap,
}

internal enum BuckPhase { In, Gathered, Throwing, Won, Fell }

/// <summary>One throw of the row.</summary>
/// <param name="Pause">Seconds the horse gathers itself before it; one that runs gallops on for so long.</param>
/// <param name="Seconds">How long the throw lasts.</param>
/// <param name="Figure">Which of its own ways to throw them so, for one that has several (<see cref="SkyFigure"/>).</param>
/// <param name="Joined">It comes right on the heels of the one before: its sign is there as that one stops counting, which it does with its <paramref name="Seconds"/>, and nothing waits between the two.</param>
internal readonly record struct BuckMove(BuckThrow Kind, double Pause, double Seconds, int Figure = 0, bool Joined = false);

/// <summary>
/// Staying on a wild horse that bucks. It throws to one side after the other, each throw has a sign, and the rider leans against it. While a throw
/// counts, a wrong lean or none takes from the grip and the right one gives a little back. Without grip the rider falls; after the last throw the
/// horse has given up. The row comes from a seed. An animal may have a row of its own (<see cref="IThrowRow"/>), one that runs with its rider for example. Nothing here knows the game.
/// </summary>
internal sealed class Bucking
{
    // The clips' own lengths (art, the look lane): changed together with them.
    internal const double SecondsIn = 43 / 60.0, SecondsWon = 4.2;
    internal static double SecondsOf(BuckThrow kind) => kind switch
    {
        BuckThrow.Forward => 1.00,
        BuckThrow.Back => 1.10,
        BuckThrow.Hop => 0.80,
        _ => 1.05,
    };
    /// <summary>In a throw's own time: the horse's back hits the rider up. Nobody comes off it sooner.</summary>
    internal static double KicksAt(BuckThrow kind) => kind == BuckThrow.Back ? 0.67 : 0.58;

    private readonly WildNumbers.Kind _kind;
    private readonly double _hard;
    private readonly IThrowRow? _own;
    private readonly List<BuckMove> _row;
    private WildDice _more;
    /// <summary>How many of the row they have stood, and how many not, where one press is a lean.</summary>
    private int _stood, _missed;
    /// <summary>In a throw's own time: from when to when the lean counts.</summary>
    private readonly double _from, _until;
    private int _at = -1;
    /// <summary>The throw whose sign they have seen: it stays until that throw is over, also when it comes later than it was to.</summary>
    private int _signed = -1;
    private Vector2 _sways;

    internal IReadOnlyList<BuckMove> Row => _row;
    /// <summary>The animal's own way of throwing them; null for one that bucks on its place.</summary>
    internal IThrowRow? Own => _own;
    internal BuckPhase Phase { get; private set; } = BuckPhase.In;
    /// <summary>1: sits firm. 0: falls.</summary>
    internal double Grip { get; private set; } = 1;
    /// <summary>The throw that comes or is there.</summary>
    internal BuckMove? Now => _at >= 0 && _at < Row.Count && Phase is BuckPhase.Gathered or BuckPhase.Throwing ? Row[_at] : null;
    /// <summary>Seconds its rider has from a sign until their lean counts.</summary>
    internal double Answer => _kind.Answer;
    /// <summary>The number of that throw in the row.</summary>
    internal int At => _at;
    /// <summary>Seconds since this phase began, and until the next one.</summary>
    internal double Into { get; private set; }
    internal double Left { get; private set; }
    /// <summary>The throw that comes or is there can be the last one for this rider.</summary>
    internal bool Loose => Now is { Kind: not BuckThrow.Hop } now && Grip <= Costs(now) * (Presses is null ? 1 + WildNumbers.WrongWay : 1) + 1e-9;
    /// <summary>The throw that the rider fell off of.</summary>
    internal BuckThrow? Fallen { get; private set; }
    /// <summary>Where the rider has to lean now: X to the right, Y ahead. Null while there is no sign.</summary>
    internal Vector2? Sign { get; private set; }
    /// <summary>How the rider leans, as their body follows the keys. Each from -1 to 1.</summary>
    internal Vector2 Lean { get; private set; }
    /// <summary>How well they lean at this moment, -1 to 1; null while it doesn't count.</summary>
    internal double? Holds { get; private set; }
    /// <summary>Where each throw is looked at once (<see cref="IThrowRow.Once"/>): whether they have stood the one that is there. Null until then.</summary>
    internal bool? Stood { get; private set; }
    /// <summary>So many throws are decided, and whether they stood the last of those: their screen says it. Where the lean counts for a while, one that took more from the grip than it gave wasn't stood.</summary>
    internal int Decided { get; private set; }
    internal bool Well { get; private set; }
    /// <summary>So many of them they stood.</summary>
    internal int Rights { get; private set; }
    /// <summary>What this throw has done to the grip, and the last one that is decided.</summary>
    private double _change;
    private int _told = -1;
    /// <summary>The share of the row that is over.</summary>
    internal double Done => Phase == BuckPhase.Won ? 1 : Presses is null ? (double)Math.Max(0, _at) / Row.Count : (double)_stood / (Row.Count - _missed);
    /// <summary>Their keys, where one press is a lean (<see cref="IThrowRow.Presses"/>); null: they lean for as long as they press.</summary>
    internal StabKeys? Presses { get; }
    /// <summary>Seconds by which their signs come sooner, so that a slow line takes nothing from the time they have to answer (<see cref="LineWatch"/>).</summary>
    internal double Line { get; set; }
    /// <summary>Each throw is answered for them, and what they press counts for nothing (<see cref="PlayerSettings.TameWithoutQuickKeys"/>).</summary>
    internal bool Answered { get; set; }

    /// <param name="hard">The server's factor on what a mistake costs.</param>
    internal Bucking(ulong seed, HorseRarity rarity, double hard, WildLife? life = null) : this(seed, (life ?? Mounts.Default.Wild!).Of(rarity), hard, (life ?? Mounts.Default.Wild!).Throws) { }

    internal Bucking(ulong seed, WildNumbers.Kind kind, double hard, IThrowRow? own)
    {
        (_kind, _hard, _own) = (kind, hard, own);
        (_from, _until) = _own?.Counts ?? (WildNumbers.CountsFrom, WildNumbers.CountsUntil);
        _row = [.. _own?.Row(new WildDice(seed), _kind) ?? Bucks(new WildDice(seed))];
        (_more, Presses) = (new WildDice(WildDice.Mix(seed, 1)), _own is { Once: true, Presses: true } ? new() : null);
        Left = WildNumbers.Ahead + (_own?.SecondsIn ?? SecondsIn);
    }

    /// <summary>The row of one that bucks on its place: throws of four kinds, and its tired hops.</summary>
    private BuckMove[] Bucks(WildDice dice)
    {
        var row = new BuckMove[_kind.Throws + WildNumbers.TiredHops];
        for (var i = 0; i < row.Length; i++)
        {
            var kind = BuckThrow.Hop;
            if (i < _kind.Throws)
                do kind = (BuckThrow)dice.Whole(0, 3);
                // The same one twice is fine, three times is dull.
                while (i > 1 && row[i - 1].Kind == kind && row[i - 2].Kind == kind);
            row[i] = new(kind, dice.Between(_kind.PauseLeast, _kind.PauseMost), SecondsOf(kind));
        }
        return row;
    }

    /// <summary>It can't leap where it is: it throws instead, to the side it didn't throw to last. Only while it hasn't begun.</summary>
    internal void Instead()
    {
        if (Phase != BuckPhase.Gathered || _own is null || _row[_at].Kind != BuckThrow.Leap) return;
        var kind = _at > 0 && _row[_at - 1].Kind == BuckThrow.Left ? BuckThrow.Right : BuckThrow.Left;
        _row[_at] = _row[_at] with { Kind = kind, Seconds = _own.SecondsOf(kind) };
        ShowSign();
    }

    /// <summary>The throw that is to come is a leap, for a cliff comes in its way: in so many seconds, and it lasts so long.</summary>
    internal void Leaps(double until, double lasts)
    {
        if (Phase != BuckPhase.Gathered || _own is null) return;
        _row[_at] = _row[_at] with { Kind = BuckThrow.Leap, Seconds = lasts };
        Left = Math.Max(until, 1e-6);
        ShowSign();
    }

    /// <summary>The throw that is to come is another one, for which there is room. False: they have seen its sign, or it is there, and it stays what it is.</summary>
    /// <param name="then">And the one after it, where the two come together or don't any more.</param>
    internal bool Becomes(BuckMove move, BuckMove? then = null)
    {
        if (Phase != BuckPhase.Gathered || _own is null || _signed == _at || Sign is not null) return false;
        _row[_at] = move with { Pause = _row[_at].Pause };
        if (then is { } next && _at + 1 < _row.Count) _row[_at + 1] = next;
        return true;
    }

    /// <summary>One more throw, after all the others: for one that couldn't come when it was to.</summary>
    internal void MakesUp(BuckMove move)
    {
        if (Phase == BuckPhase.Gathered && _own is not null) _row.Add(move);
    }

    /// <summary>The throw that is to come comes so many seconds later.</summary>
    internal void Waits(double seconds)
    {
        if (Phase == BuckPhase.Gathered && seconds > 0) Left += seconds;
    }

    /// <summary>So much of the grip is gone, however they lean: under water it is their air. With nothing left they are off, though not in the middle of a throw: after it.</summary>
    internal void Drains(double share)
    {
        if (Phase is BuckPhase.Won or BuckPhase.Fell) return;
        Grip = Math.Max(Phase == BuckPhase.Throwing || _at < 0 ? 1e-6 : 0, Grip - share);
        if (Grip <= 0) Falls();
    }

    /// <summary>A mistake takes its share of the grip at once, by the server's factor too.</summary>
    internal void Misses(double share) => Drains(share * _hard);

    /// <summary>It is theirs before the row is over: between two throws.</summary>
    internal void Wins()
    {
        if (Phase is not (BuckPhase.In or BuckPhase.Gathered)) return;
        (Phase, Holds, Stood, Left, Sign) = (BuckPhase.Won, null, null, 0, null);
    }

    /// <summary>This throw is decided. Whoever takes the grip by rules of its own says so itself (<see cref="BaitRider"/>).</summary>
    internal void Decides(bool well)
    {
        if (_told == _at) return;
        (_told, Decided, Well) = (_at, Decided + 1, well);
        if (well) Rights++;
    }

    /// <summary>In a throw's own time: when the back under them hits the rider up. One that is over sooner, for the next one is on its heels, does so at its end.</summary>
    private double Kicks(in BuckMove move) => Math.Min(_own?.Kick ?? KicksAt(move.Kind), move.Seconds);
    /// <summary>And so long the lean counts.</summary>
    private double Until(in BuckMove move) => Math.Min(_until, move.Seconds);
    /// <summary>What a mistake takes from the grip. Whoever is caught out by two on each other's heels isn't off for that alone: the second one takes less.</summary>
    private double Costs(in BuckMove move) => _kind.Costs * _hard * (move.Joined ? WildNumbers.JoinedCosts : 1);

    /// <summary>The lean that holds against a throw.</summary>
    internal static Vector2? Against(BuckThrow kind) => kind switch
    {
        BuckThrow.Forward => -Vector2.UnitY,
        BuckThrow.Back or BuckThrow.Leap => Vector2.UnitY,
        BuckThrow.Left => Vector2.UnitX,
        BuckThrow.Right => -Vector2.UnitX,
        _ => null,
    };

    /// <summary>The right lean, from the moment the sign of a throw is there until that throw is over. It goes by the throw and not by <see cref="Sign"/>: that may show the next one already while this one still counts.</summary>
    private Vector2 Answers => Phase == BuckPhase.Throwing || Phase == BuckPhase.Gathered && Sign is not null ? Against(Row[_at].Kind) ?? default : default;

    /// <summary>One step on.</summary>
    /// <param name="seconds">The step.</param>
    /// <param name="keys">The player's walk keys or stick: X to the right, Y ahead.</param>
    internal void Tick(double seconds, Vector2 keys, bool? arrived = null)
    {
        if (arrived is { } there)
        {
            if (there) Phase = BuckPhase.Won;
            return;
        }
        if (Phase is BuckPhase.Won or BuckPhase.Fell) return;
        if (!float.IsFinite(keys.X) || !float.IsFinite(keys.Y)) keys = default;
        if (keys.Length() > 1) keys = Vector2.Normalize(keys);
        if (Answered) keys = Answers;
        if (Presses is not null) keys = Presses.Step(keys, _at, Sign is not null, Phase == BuckPhase.Throwing && Into > _from + 1e-9);
        // They hold on with both hands until it has gathered itself for the first time.
        Follows(seconds, Phase == BuckPhase.In ? default : keys);
        // A long step is cut where something begins: the row is the same at every frame rate.
        while (seconds > 1e-9 && Phase is not (BuckPhase.Won or BuckPhase.Fell))
        {
            var part = Math.Min(seconds, Math.Max(Left, 1e-6));
            if (Phase == BuckPhase.Throwing)
            {
                if (Kicks(Row[_at]) - Into is > 1e-9 and var kick) part = Math.Min(part, kick);
                Count(part, keys);
            }
            seconds -= part;
            Left -= part;
            Into += part;
            if (Phase != BuckPhase.Fell && Left <= 1e-9) Next();
        }
        ShowSign();
    }

    private void Next()
    {
        // One that was over before all of its time had counted.
        if (Phase == BuckPhase.Throwing && _change != 0) Decides(_change > 0);
        _change = 0;
        if (Phase == BuckPhase.Gathered) (Phase, Left) = (BuckPhase.Throwing, Row[_at].Seconds);
        else if (++_at < Row.Count) (Phase, Left) = (BuckPhase.Gathered, Row[_at].Pause);
        else (Phase, Left) = (BuckPhase.Won, 0);
        (Holds, Stood, Into) = (null, null, 0);
    }

    /// <summary>The body is a weight on a spring that doesn't swing past.</summary>
    private void Follows(double seconds, Vector2 keys)
    {
        const float w = (float)WildNumbers.LeanFollows;
        var (dt, off) = ((float)seconds, Lean - keys);
        var (rises, fades) = (_sways + w * off, MathF.Exp(-w * dt));
        (Lean, _sways) = (keys + (off + rises * dt) * fades, (_sways - w * rises * dt) * fades);
    }

    private void Count(double seconds, Vector2 keys)
    {
        var (move, to) = (Row[_at], Into + seconds);
        var (until, costs, kicks) = (Until(move), Costs(move), Kicks(move));
        var whole = until - _from;
        var counts = Math.Min(to, until) - Math.Max(Into, _from);
        if (counts <= 0 || Against(move.Kind) is not { } right)
        {
            Holds = null;
            return;
        }
        var holds = Math.Clamp(Vector2.Dot(keys, right) / WildNumbers.LeanEnough, -1, 1);
        Holds = holds;
        if (_own is { Once: true })
        {
            if (Stood is null && to >= kicks - 1e-9) Stands(holds >= WildNumbers.StoodFrom);
            return;
        }
        var change = holds >= 0 ? holds * _kind.Gives - (1 - holds) * costs : -(1 - holds * WildNumbers.WrongWay) * costs;
        Grip = Math.Clamp(Grip + change * counts / whole, 0, 1);
        if (_kind.Costs > 0) _change += change * counts / whole;
        if (to >= until - 1e-9 && _kind.Costs > 0) Decides(_change >= 0);
        if (to < kicks - 1e-9) return;
        // The kick is where it is decided: whoever leans so that they couldn't hold on to the end of this throw goes off with it, not half a second later while the horse comes down again.
        var rest = Into < kicks - 1e-9 ? Math.Min(change, 0) * (until - to) / whole : 0;
        if (Grip + rest > 1e-9 || change > 0) return;
        Decides(false);
        Falls();
    }

    /// <summary>The one look at a throw.</summary>
    private void Stands(bool stood)
    {
        Stood = stood;
        Decides(stood);
        if (Presses is null)
        {
            if (!stood) Falls();
        }
        else if (stood) (_stood, Grip) = (_stood + 1, Math.Min(1, Grip + _kind.Gives));
        else if ((Grip -= _kind.Costs * _hard) <= 1e-9) Falls();
        else if (_own!.Again(_row, ref _more, _kind) is { } more)
        {
            _missed++;
            _row.Add(more);
        }
    }

    private void Falls() => (Grip, Phase, Holds, Fallen, Sign) = (0, BuckPhase.Fell, null, Row[_at].Kind, null);

    /// <summary>The sign comes so long before the lean counts as this horse gives time to answer, and goes when the throw is over.</summary>
    private void ShowSign()
    {
        // For a slow line the sign of one on the heels of this one is on its way while this one still counts: on their screen it isn't there sooner than on any other.
        if (Phase == BuckPhase.Throwing && _at + 1 < Row.Count && Row[_at + 1] is { Joined: true } next && Left + next.Pause + _from <= _kind.Answer + Line)
        {
            (Sign, _signed) = (Against(next.Kind), _at + 1);
            return;
        }
        Sign = Phase switch
        {
            BuckPhase.Gathered when _signed == _at || Left + _from <= _kind.Answer + Line => Against(Row[_at].Kind),
            BuckPhase.Throwing when Into < Until(Row[_at]) && Into >= _from - _kind.Answer => Against(Row[_at].Kind),
            _ => null,
        };
        if (Sign is not null && _own is not null) _signed = _at;
    }
}
