// SPDX-License-Identifier: MIT
// Whoever is in the air near her, on a glider, a pegasus or a dragon of their own, is no safer there than on the ground: on her feet she snaps up at them or beats them down with both wings, and in the air she flies through them.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The numbers of what she does about flyers. Metres, seconds, degrees, shares from 0 to 1.</summary>
internal static class HuntFlyers
{
    /// <summary>After one answer the next comes no sooner than so many seconds later.</summary>
    internal const double Rests = 8;
    /// <summary>For that she gives the same blow again so long after she has given it to somebody else, and turns so long at most, beside a quarter of a circle in one go, until they are so near to straight before her.</summary>
    internal const double Again = 5, TurnsFor = 3;
    internal const float Before = 35;
    /// <summary>Somebody who stays up there near her for so long, no more degrees a second round her than that: she turns to them. Whoever flies round her comes before her by themselves.</summary>
    internal const double HangsFor = 1.5;
    internal const float Rounds = 20, Near = 30;
    /// <summary>So high over the ground they are still thrown down, for they come to little harm; from higher up they would fall to their death, and there it only shakes them.</summary>
    internal const float DownFrom = 10;

    /// <summary>Where her jaws shut over her when she snaps upwards, from her feet (measured in the clip, out/dragon/fight2/CLIPS.md), and how near to that is between them.</summary>
    internal const float JawsAhead = 3.5f, JawsUp = 7.6f, Jaws = 2;
    /// <summary>The middle of somebody who flies, over their feet.</summary>
    internal const float Middle = 0.9f;
    /// <summary>The wind of both wings gets so high: that is where they come down from.</summary>
    internal const float WindHigh = 14;

    // ---- on a dragon of their own
    /// <summary>Such a one flies so fast at the most (<see cref="OwnNumbers.Fastest"/>, and what a gust or a push adds).</summary>
    internal const float DragonsAtMost = 90;
    /// <summary>Their fire gets very far. Her gobs go to them so far, up into the air as well: as far as she sees whoever shoots at her.</summary>
    internal const float DragonsTo = HuntNumbers.SeesShooters;
    /// <summary>Whoever burns her from beyond that for so many seconds in one go is told to come closer, and not again for so long. (On the way to her they are within it sooner.)</summary>
    internal const double VainFor = 2.5, VainAgain = 20, VainGap = 1;
    /// <summary>The highest anybody sits on a dragon that stands on the ground, and some more.</summary>
    internal const float SitsMost = 8;
    /// <summary>The trunk that carries them, under their feet: whoever flies into that strikes them too.</summary>
    internal const float Carrier = 2;
    /// <summary>So much of the storm's wind carries her aside: she is far heavier than anybody else in it. One feels it, and still steers her. On the ground it does nothing to her: she would slide with her feet planted. (What the rider's own dragon is ordered to do is never touched, see <see cref="StormWinds"/>.)</summary>
    internal const float WindOnThem = 1 / 3f;

    // ---- in the air
    /// <summary>From the middle of her: so far out go her wings where they are broad enough to strike somebody, so far ahead and behind that, and so far up and down; and the trunk between them with neck and hips.</summary>
    internal const float WingOut = 10, WingLong = 2.2f, WingHigh = 1.8f, TrunkWide = 1.6f, TrunkAhead = 7, TrunkBehind = 6, TrunkHigh = 2;
    internal const double RamTakes = 0.35;
    /// <summary>Whom she has flown through isn't struck again for so long.</summary>
    internal const double RamsAgain = 3;
}

internal sealed partial class HuntMind
{
    private static readonly HuntBlow[] s_upwards = [HuntBlow.SnapUp, HuntBlow.Gust, HuntBlow.Spit];
    /// <summary>From when on a flyer is worth an answer again.</summary>
    private double _flyFrom;
    /// <summary>How long she has been turning on her feet to one since then.</summary>
    private double _flyTurns;

    /// <summary>Where somebody will be in so many seconds if they go on as they do.</summary>
    private static Vector3 Later(Hunter who, double seconds) => who.Now.At + (who.Now.Flies ? who.Soars : who.Goes) * (float)seconds;

    /// <summary>For somebody in the air: jaws if they will be between them as they shut, else the wind of her wings, and farther away a gob.</summary>
    private (HuntBlow Blow, Hunter Who)? AnswersFlyer(List<Hunter> all)
    {
        if (_clock < _flyFrom || Stage != HuntStage.Loose) return null;
        foreach (var hunter in all)
            foreach (var blow in s_upwards)
            {
                if (!hunter.Now.Flies || _clock - _given.GetValueOrDefault(blow, double.MinValue) < HuntFlyers.Again || IsOn(blow) || !GetsLater(blow, hunter)) continue;
                (_flyFrom, _flyTurns) = (_clock + HuntFlyers.Rests, 0);
                return (blow, hunter);
            }
        return null;
    }

    /// <summary>It gets to where they will be as it falls, whether they fly straight on or round her.</summary>
    private bool GetsLater(HuntBlow blow, Hunter who)
    {
        var stroke = Stroke(blow);
        var takes = (float)(Late + stroke.Sign + stroke.Falls / 2);
        var off = who.Now.At - _way!.Feet;
        var round = Vector3.Transform(off, Quaternion.CreateFromAxisAngle(Vector3.UnitY, Rounds(off, who.Soars) * takes)) + Vector3.UnitY * who.Soars.Y * takes;
        return Gets(Later(who, takes)) || Gets(_way.Feet + round);

        bool Gets(Vector3 at) => Local(at) is var then && (HuntStroke.Gets(blow, then) && HuntStroke.IsUpTo(blow, then) || blow == HuntBlow.Spit && who.Now.OnDragon && SpitsSoFar(then));
    }

    /// <summary>For somebody on their own dragon a gob goes farther and higher than for anybody else.</summary>
    private static bool SpitsSoFar(Vector3 off) => HuntStroke.Turned(off, HuntStroke.Turn(HuntBlow.Spit, off)) is var there && off.Length() <= HuntFlyers.DragonsTo && off.Y >= 0 && DragonPrey.Flat(off) >= HuntNumbers.GobUpFrom && Math.Abs(HuntStroke.Side(there)) <= HuntStroke.SpitsAside;

    /// <summary>Their fire gets more than twice as far as anything of hers. So from beyond the place to which she can answer it does nothing to her: else that would be the one safe place to shoot her dead from. What she still burns with
    /// from an earlier hit counts, wherever they are by now.</summary>
    private bool IsInVain(EntityId by)
    {
        if (_steed.Lingers || !_hunters.TryGetValue(by, out var who) || !who.Now.OnDragon || Away(who) <= HuntFlyers.DragonsTo) return false;
        if (_clock - who.Vain > HuntFlyers.VainGap) who.VainFrom = _clock;
        who.Vain = _clock;
        if (_clock - who.VainFrom >= HuntFlyers.VainFor && _clock - who.VainTold >= HuntFlyers.VainAgain)
        {
            who.VainTold = _clock;
            _host.Tell(HuntNews.TooFar, by);
        }
        return true;
    }

    /// <summary>Whoever sits on their own dragon while she stands on the ground is where she stands, as a rider is where their horse stands (<see cref="Mounted"/>): high as they sit, what burns and bursts down there gets to them.</summary>
    private DragonVisitor OnHerFeet(DragonVisitor who) =>
        who is { OnDragon: true, Flies: false } && GroundAt(who.At) is { } ground && who.At.Y - ground is > 0 and < HuntFlyers.SitsMost ? who with { At = who.At with { Y = ground } } : who;

    /// <summary>Seconds until her gob is where they are then. Whoever flies their own dragon is faster than it: reckoned from where they are now, it would come down far behind her when they fly at her. So for those it is
    /// the moment in which the two meet; where they get away from it, it goes as for anybody else.</summary>
    private static double Meets(Hunter meant, Vector3 from, double takes, double least)
    {
        if (meant.Now is not { Flies: true, OnDragon: true }) return takes;
        var (off, goes) = (meant.Now.At - from, meant.Soars);
        double a = goes.LengthSquared() - HuntNumbers.GobFlies * HuntNumbers.GobFlies, b = 2 * Vector3.Dot(off, goes), c = off.LengthSquared();
        var under = b * b - 4 * a * c;
        return under >= 0 && Math.Sqrt(under) - b is > 1e-3 and var over ? Math.Clamp(2 * c / over, Math.Min(least, takes), takes) : takes;
    }

    /// <summary>How fast somebody flies round her, to the right: radians a second.</summary>
    private static float Rounds(Vector3 off, Vector3 goes) => (off.Z * goes.X - off.X * goes.Z) / Math.Max(off.X * off.X + off.Z * off.Z, 1);

    /// <summary>Somebody hangs in the air beside or behind her, where nothing of hers gets to: she turns to them, a quarter of a circle in four steps and then on until they are before her. Nobody on the ground stops her in that.</summary>
    private bool TurnsToFlyer()
    {
        if (_clock < _flyFrom || Stage != HuntStage.Loose || _clock < _still) return false;
        if (_hunters.Values.Where(h => h.Hangs >= HuntFlyers.HangsFor && May(h.Now)).MaxBy(h => h.Hangs) is not { } hunter || HuntStroke.Side(Local(hunter.Now.At)) is var side && Math.Abs(side) <= HuntFlyers.Before) return false;
        if (_move is HuntMove.WheelsLeft or HuntMove.WheelsRight) return false;
        if ((_flyTurns += _passes) > HuntFlyers.TurnsFor)
        {
            (_flyFrom, _flyTurns) = (_clock + HuntFlyers.Rests, 0);
            return false;
        }
        Halts();
        if (_wheeled || Math.Abs(side) <= HuntNumbers.WheelsFor) (_turns, _way!.Wanted) = (true, _way.Yaw + side);
        else Moves(side < 0 ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
        return true;
    }

    /// <summary>In the middle of the great turn to a flyer: nobody else gets an answer.</summary>
    private bool WheelsToFlyer => _flyTurns > 0 && _move is (HuntMove.WheelsLeft or HuntMove.WheelsRight);

    /// <summary>How somebody flies, and how long they have hung near her.</summary>
    private void Watches(Hunter hunter, DragonVisitor now, double seconds)
    {
        if (seconds <= 0) return;
        var goes = (now.At - hunter.Now.At) / (float)seconds;
        if (goes.Length() <= (now.OnDragon ? HuntFlyers.DragonsAtMost : HuntNumbers.FliesAtMost)) hunter.Soars += (goes - hunter.Soars) * (float)Math.Min(seconds * 6, 1);
        if (_way is not { IsOnHerFeet: true } way) return;
        var off = now.At - way.Feet;
        var near = now.OnDragon ? off.Length() <= HuntFlyers.DragonsTo : DragonPrey.Flat(off) <= HuntFlyers.Near && off.Y <= HuntNumbers.GobHigh;
        hunter.Hangs = now.Flies && near && Math.Abs(Rounds(off, hunter.Soars)) * 180 / MathF.PI <= HuntFlyers.Rounds ? hunter.Hangs + seconds : 0;
    }

    /// <summary>What a blow does to somebody in the air: down with them, if that is not too far. Off the back of their own dragon nothing throws them, in the air or on the ground: it hurts.</summary>
    private HuntThrow Drops(in DragonVisitor who, HuntThrow how) =>
        how <= HuntThrow.Shoves ? how : who.OnDragon ? HuntThrow.Shoves : !who.Flies ? how : who.At.Y - (GroundAt(who.At) ?? _ground) is var high && high > HuntFlyers.DownFrom ? HuntThrow.Shoves : high > HuntThrows.FallsFree - HuntThrows.NearUp ? HuntThrow.Down : how;

    /// <summary>In the air herself she turns aside for nobody: whoever is in the way of her wings or her body is struck down.</summary>
    private void Rams()
    {
        if (_steed.Now is not { } body) return;
        var (middle, back) = (Off(body.Feet) + Vector3.Transform(DragonNumbers.Turns, body.Attitude), Quaternion.Conjugate(body.Attitude));
        foreach (var hunter in Reached)
        {
            if (!hunter.Now.Flies || hunter.Rammed > _clock || Lies(hunter.Now.Entity) || !May(hunter.Now) || Through(hunter)) continue;
            var (at, carrier) = (hunter.Now.At + Vector3.UnitY * HuntFlyers.Middle, hunter.Now.At - Vector3.UnitY * HuntFlyers.Carrier);
            if (!HuntStroke.IsRammed(Vector3.Transform(at - middle, back)) && !(hunter.Now.OnDragon && HuntStroke.IsRammed(Vector3.Transform(carrier - middle, back)))) continue;
            hunter.Rammed = _clock + HuntFlyers.RamsAgain;
            Lands(new(hunter.Now.Entity, HuntBlow.Rams, HuntFlyers.RamTakes) { Throws = HuntThrow.Down, Way = _way!.Velocity is var goes && DragonPrey.Flat(goes) > 1 ? Vector3.Normalize(goes with { Y = 0 }) : Ahead, From = middle });
        }
    }
}
