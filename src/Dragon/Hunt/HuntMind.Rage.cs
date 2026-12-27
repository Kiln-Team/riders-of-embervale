// SPDX-License-Identifier: MIT
// The last part of the fight: one roar, and from then on she gives nobody any rest. Her light blows come sooner, she doesn't stand and wait, and again and again she picks one of them, sinks, stalks them and bites.
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The numbers of her rage. Metres, seconds, degrees, shares from 0 to 1.</summary>
internal static class HuntRage
{
    /// <summary>Between two blows she rests so long at most; and standing still, with nothing that gets to anybody, she waits no longer than that until she goes at them.</summary>
    internal const double RestMost = 0.35, StandsMost = 0.35;
    /// <summary>And whoever is so near to her and hasn't been meant by a blow for so many seconds comes next: archers too.</summary>
    internal const double SparedFor = 4, TurnsFor = 6;
    internal const float SparedWithin = 24;
    /// <summary>Who goes faster than that, and evenly for so many seconds, runs: a blow has to be where they will be.</summary>
    internal const float Runs = 4.4f;
    internal const double RunsFor = 1;
    /// <summary>Nor is far off a place to stand: whoever is as far away as a gob goes and has been left alone for so long gets one or a line of fire, whatever else is due; and sooner before she goes after somebody, for that takes her up to nine seconds.</summary>
    internal const double FarFor = 6, FarBefore = 3;
    /// <summary>For so long at most somebody's waiting counts for more and more.</summary>
    internal const double WaitedMost = 12;
    /// <summary>And the stalk waits so long for a blow at whoever clings to her or has waited for long.</summary>
    internal const double StalkWaits = 4;
    /// <summary>A leap and the stalk after it take her some eleven seconds, and only one gets anything of them. Whoever else has waited for so long comes before it; but it waits no longer for them than that much more.</summary>
    internal const double StalkLeaves = 11, StalkLast = 10;
    internal const float FarTo = 40;

    // ---- the bite, as it was measured in its clip (out/dragon/fight2/CLIPS.md)
    /// <summary>Ahead of where her feet were as it began her jaws tear from there to there, and by then her feet have gone so far after them.</summary>
    internal const float JawsFrom = 8.6f, JawsTo = 9.5f, Middle = (JawsFrom + JawsTo) / 2, Goes = 1.98f;
    /// <summary>So near to that line they get somebody, and so near all of it; farther out they only tear at them, and it is so much less.</summary>
    internal const float Wide = 1.9f, Full = 1.25f;
    internal const double Torn = 0.45;
    /// <summary>All of her goes with them, with her neck low over the ground: whoever has run in under it is run over, from so far ahead of her feet on, and so far to each side. That takes as much as being torn at.</summary>
    internal const float UnderFrom = 1, Under = 1.4f;

    // ---- the stalk
    /// <summary>She stalks whoever her jaws will get when they shut, wherever they are now: at so many metres off them it is good enough to begin or to leap for it. And if she is that far off in it she takes somebody else.</summary>
    internal const float Good = 0.8f, Lost = 4;
    /// <summary>One step more has to bring her nearer to them by so much. And whoever is under her neck is worth as much as somebody so far off.</summary>
    internal const float Rather = 0.3f, Over = 1.6f;
    /// <summary>And they have to be on their feet for so long: nobody knows sooner where they are going.</summary>
    internal const double UpFor = 0.7;
    /// <summary>The ground has to bear her so far.</summary>
    internal const float Leads = 6;
    /// <summary>For whoever goes faster than that she leaps to where they are going, and looks at them from there; for whoever stands about to where she needn't pass them. And the place may be so far from the one she wanted.</summary>
    internal const float Meets = 2, Beside = 3;
    /// <summary>She rather takes somebody who is no more degrees than that off her nose or so far away: whoever clings to her flank is past her jaws again before she is down, and gets wings and tail for it.</summary>
    internal const float Before = 60, Off = 9, Side = 10;
    /// <summary>So long after one bite the next stalk is due, and for that she leaps again so long after her last leap; so long at most she turns to somebody first. The leap and the stalk take six to eight seconds more: against four of them there is a bite every 24 s or so, every other time within 22.</summary>
    internal const double Every = 12, LeapsAgain = 12, TurnsMost = 2;
    /// <summary>And then it is somebody else's turn. But if nobody else could be stalked until so long after it the same one is meant again: with one more at her thigh or in the air there would be no stalk after the first any more.</summary>
    internal const double AgainAfter = 2 * Every;
    /// <summary>Once she is down in it she goes on for so many steps at most to get them before her jaws.</summary>
    internal const int StepsMost = 2;
    /// <summary>The stalk is for somebody, not for a place: down from her leap, or from where she stands if they are no farther than that, she turns after them for so long at most until they are before her, within so many degrees; and whoever is no farther than the last of these she stalks though they may well get out of the way.</summary>
    internal const double AfterMost = 2.5;
    internal const float AfterTo = 14, AfterSide = 12, AfterFar = 18;
    /// <summary>So long before her jaws shut she turns no more, and before that so many degrees a second more or less in a second.</summary>
    internal const double SetsBefore = 1.2;
    internal const float Slews = 40;

    // ---- whom not
    /// <summary>Whoever stands beside her again at the same place to so many metres, though that is so far from where they stood before, keeps it: they come back to it from wherever she leaps, and by the time her jaws shut they are there. If they stand somewhere else beside her for so many seconds she forgets it, and if they haven't been back for <see cref="Leaves"/>: from where a leap takes her they are back in less.</summary>
    internal const float SamePlace = 1.5f, Follows = 3;
    internal const double Forgets = 3, Leaves = 6;
    /// <summary>Beside her is so near to her feet, and standing is slower than that. Whoever is farther off she leaps to, and then she is near them.</summary>
    internal const float ByHer = 9.5f, Rests = 1;
    /// <summary>But if she has bitten nobody for so long, or not since her roar, she stalks one of them all the same: there is no place at which one is safe from it for good, and with the leap and the stalk there is a bite every 45 to 60 s at the latest.</summary>
    internal const double KeptEvery = 3 * Every;
    /// <summary>Her jaws get nobody who stands three metres higher or lower than her feet, on a slope or on a rock, so she stalks nobody who will.</summary>
    internal const float High = 2.6f;
    /// <summary>Whoever is no farther to the side than that under her neck is surely run over.</summary>
    internal const float SurelyUnder = 1;

    // ---- where they will be
    /// <summary>Who goes on evenly, faster than that and turning less than that in a second, goes on so as she sees it: for as many seconds as they have done it, less the first few tenths, times that. She has an eye for no more seconds than those.</summary>
    internal const double GoesOn = 4, EvenFrom = 0.4, EvenMost = 2.25;
    internal const float GoesLeast = 0.4f, EvenTurns = 150, RoundsMost = 75;
    /// <summary>Whoever is so many metres farther on from one step to the next was put there and didn't go.</summary>
    internal const float Put = 3;
    /// <summary>If they turn by so many degrees a second more or less than half a second ago she waits with it: whoever goes round her does so when she has leapt, for their circle has another middle then.</summary>
    internal const float Steady = 6;
    internal const double Settled = 0.5;
    /// <summary>Who has gone sideways for so long as she sees it, by so much of their way, goes round her, and goes on with it wherever she is.</summary>
    internal const double AsideFrom = 2, AsideMost = 4;
    internal const float Sideways = 0.88f, RoundMost = 2;
    /// <summary>Nor does she reckon on where a circle takes somebody farther round than so many degrees while she stalks them: a little more or less of a turn is metres by then. A leap before it doesn't count, for down from it she looks again.</summary>
    internal const float TurnsRound = 150;
    /// <summary>Whoever comes straight at her stops so far before her feet.</summary>
    internal const float StopsAt = 4.5f;
    /// <summary>The mark goes with them: again so often at most, and only if they have gone so far.</summary>
    internal const double GlowsEvery = 0.5;
    internal const float Moved = 1;
}

internal sealed partial class HuntMind
{
    /// <summary>She has roared: from here on it is her rage. And the blow that is under way began in it.</summary>
    private bool _rages, _hastes;
    /// <summary>Seconds since her roar began, and at which of them one hears it, and it is over. Less than 0: she doesn't.</summary>
    private double _roarsFor = -1, _roarsAt, _roarsTo;
    /// <summary>When it is time for the next stalk, and for how long she has turned to somebody for it.</summary>
    private double _hungryFrom, _turnsFor;
    /// <summary>Whom she stalks; whom she leaps away from to stalk them; and whom she bit last.</summary>
    private EntityId _prey, _springsFor, _preyLast;
    /// <summary>Whom she turns after to stalk them, and for how long already.</summary>
    private EntityId _after;
    private double _afterFor;
    /// <summary>Which of her steps in the stalk this is, 0: she sinks into it; and after which of them she means to bite.</summary>
    private int _prowled, _prowls;
    /// <summary>Seconds until her jaws shut, when the mark was said last, and until when no place for a stalk is looked for, and none better.</summary>
    private double _bitesIn, _markedAt, _prowlsNot, _aimsFrom;
    /// <summary>When she bit last after a stalk, or began to rage.</summary>
    private double _bitAt = double.MinValue;
    private Vector3 _marked;

    internal bool Rages => _rages;
    /// <summary>The blow that is under way is one of her rage.</summary>
    internal bool Hastes => _hastes;
    /// <summary>Whom she stalks now.</summary>
    internal EntityId Prey => _prey;
    /// <summary>She reels, roars or gets her breath back: nothing else comes from her meanwhile.</summary>
    internal bool IsReeling => _reels > 0;

    /// <summary>A blow of hers as she gives it now.</summary>
    private HuntStroke Stroke(HuntBlow blow) => HuntStroke.Of(blow, blow == _blow ? _hastes : _rages);

    // ----------------------------------------------------------------------------------------------- how it begins

    /// <summary>The last part begins with one roar, a step in it, and from then on she glows: as soon as she stands on her feet and has nothing else to do.</summary>
    private bool GoesWild()
    {
        if (_rages || Part < 2 || _rest > 0) return false;
        (_rages, _bitAt) = (true, _clock);
        Halts();
        // Where there is no room for the step she roars as she stands.
        var steps = Leads(1.5f);
        (_roarsFor, _roarsAt, _roarsTo) = steps ? (0, HuntClips.RoarsHardAt, HuntClips.RoarHardEnds) : (0, HuntClips.Roars, HuntClips.RoarEnds);
        Reels(steps ? HuntClips.RoarsHard : HuntClips.RoarsThere, _roarsTo);
        if (steps) _way!.Goes(HuntClips.RoarHardWay);
        _host.Does(new(DragonDoes.Enrages, DragonPhase.Now, _way!.Feet, Ahead, 12));
        return true;
    }

    private void RoarsOn(double seconds)
    {
        if (_roarsFor < 0) return;
        var before = _roarsFor;
        _roarsFor += seconds;
        if (before < _roarsAt && _roarsFor >= _roarsAt) _moments.Add(DragonMoment.Roars);
        if (_roarsFor < _roarsTo) return;
        _roarsFor = -1;
        _way?.Halts();
    }

    /// <summary>Nothing of hers gets to anybody, and she has stood there long enough.</summary>
    private bool Hurries => _rages && _ready >= HuntRage.StandsMost && Math.Abs(_way!.Turning) <= 5;

    /// <summary>In her rage she gives what gets the most of those she has left alone, for as long as it takes. And if nothing gets to somebody who has been left alone for far too long she turns to them first.</summary>
    private bool RemembersAll()
    {
        var all = Counted();
        var left = all.Where(h => IsForgotten(h) && DragonPrey.Flat(Local(h.Now.At)) <= HuntRage.SparedWithin).OrderByDescending(Spared).ToList();
        if (left.Count == 0) return false;
        if (Spared(left[0]) >= HuntRage.TurnsFor && _clock >= _still && _ready < HuntRage.TurnsMost && Math.Abs(HuntStroke.Side(Local(left[0].Now.At))) > HuntRage.Side && Anything(left[0]) == HuntBlow.None)
        {
            Faces(left[0]);
            return true;
        }
        return Gives(left, all);
    }

    /// <summary>Whoever runs round and round her is past most of her blows: as soon as one will get them they come first, before she goes after anybody else. But if it is they whom she can stalk now she does that.</summary>
    private bool RemembersRunners()
    {
        var all = Counted();
        return Gives([.. all.Where(h => IsRunning(h) && Neglected(h) >= HuntRage.SparedFor && Spared(h) >= HuntNumbers.UnhurtRests && DragonPrey.Flat(Local(h.Now.At)) <= HuntRage.SparedWithin && !IsNext(h))], all);
    }

    private static bool IsRunning(Hunter who) => who.Fast >= HuntRage.Runs && who.Evenly >= HuntRage.RunsFor;

    /// <summary>Whether they are the first she would stalk, and she could at once.</summary>
    private bool IsNext(Hunter who) => IsHungry && _clock >= _prowlsNot && Quarry() is [var first, ..] && first == who
        && (CanStalk(who) || _turnsFor < HuntRage.TurnsMost && Leads(HuntRage.Leads) && Crosses(who) is not null || HasLegs && StalkPlace(who) is not null);

    /// <summary>What gets the most of them, for as long as it takes, to one of those.</summary>
    private bool Gives(List<Hunter> left, List<Hunter> all)
    {
        var (best, most, who) = (HuntBlow.None, 0.0, EntityId.None);
        foreach (var hunter in left)
            foreach (var blow in All.Where(b => Rested(b) && !IsLast(b) && !KeepsWaiting(b) && WillGet(b, hunter)))
                if (all.Sum(h => h == hunter || (IsRunning(h) ? WillGet(blow, h) : HuntStroke.Gets(blow, Local(h.Now.At))) ? Neglected(h) * Neglected(h) : 0) / Stroke(blow).Lasts is var worth && worth > most) (best, most, who) = (blow, worth, hunter.Now.Entity);
        if (best == HuntBlow.None) return false;
        Halts();
        Begins(best, who);
        return true;
    }

    /// <summary>Whether it gets them, and whoever runs if they go on as they do until it falls. Whoever sprints round her is never there any more when a blow comes that would get them where they are now, and runs right into another. Whoever turns
    /// round or leaps aside as they see it coming gets out of its way.</summary>
    private bool WillGet(HuntBlow blow, Hunter who)
    {
        // A gob is spat at where they will be, and a wave runs out to all sides.
        if (!IsRunning(who) || blow is HuntBlow.Spit or HuntBlow.Lunge or HuntBlow.Belly || HuntStroke.IsSlam(blow)) return Can(blow, who) && IsSure(blow, who);
        // Neither of these has ever got a runner.
        if (blow is HuntBlow.Rains or HuntBlow.Leap) return false;
        if (who.Missed.TryGetValue(blow, out var missed) && _clock - missed.At <= HuntNumbers.MissedFor * missed.Times) return false;
        var (stroke, feet) = (Stroke(blow), _way!.Feet);
        var first = WillBe(who, stroke.Sign + Late, feet);
        if (!Can(blow, Local(first), first)) return false;
        var turn = HuntStroke.Turn(blow, Local(first));
        if (Math.Abs(turn) > (HuntStroke.IsAside(blow) ? 0 : HuntNumbers.StraightOn)) return false;
        for (var done = 0f; done <= 1; done += 0.25f)
            if (HuntStroke.Hits(blow, HuntStroke.Turned(Local(WillBe(who, stroke.Sign + Late + done * stroke.Falls, feet)), turn), done)) return true;
        return false;
    }

    /// <summary>What misses them doesn't count, so whoever goes along with her behind her hips has waited longer than the others; but for so long at most, or she would do nothing else.</summary>
    private double Neglected(Hunter who) => Math.Max(Spared(who), DragonPrey.Flat(Local(who.Now.At)) <= HuntNumbers.SparedWithin ? Math.Min(Unhurt(who), HuntRage.WaitedMost) : 0);

    /// <summary>Before she looks for anybody far off or for prey: whoever clings to her and whom nothing has hit for long gets what goes all around her.</summary>
    private bool GetsWhoClings()
    {
        // Nor does she stay for that where she has been for long; and the stalk waits for it for a moment only.
        if (Stage != HuntStage.Loose || _within || !_rages && _blowsHere > 0 && _clock - _spotSince >= HuntNumbers.StaysLast || StalksFirst) return false;
        foreach (var hunter in Counted().Where(h => IsMissed(h)).OrderByDescending(Neglected).ToList())
        {
            if (Round(hunter) is not (var blow and not HuntBlow.None)) continue;
            Halts();
            Begins(blow, hunter.Now.Entity);
            return true;
        }
        return false;
    }

    private double Spared(Hunter who) => _senses.TryGetValue(who.Now.Entity, out var knows) ? knows.Spared : 0;

    /// <summary>Whoever is far off and has had the longest rest gets a gob, or a line of fire: before she stalks somebody else, for that takes her long.</summary>
    private bool RemembersFar()
    {
        if (Counted().Where(h => Spared(h) >= (IsHungry ? HuntRage.FarBefore : HuntRage.FarFor) && DragonPrey.Flat(Local(h.Now.At)) >= HuntNumbers.GobFrom).MaxBy(Spared) is not { } far) return false;
        foreach (var blow in s_far.Where(b => Rested(b) && !IsLast(b) && !KeepsWaiting(b) && WillGet(b, far)))
        {
            Halts();
            Begins(blow, far.Now.Entity);
            return true;
        }
        // Round to them first, if one of the two is ready; but not after them again and again.
        var side = HuntStroke.Side(Local(far.Now.At));
        if (_clock < _still || _ready >= HuntRage.TurnsMost || Math.Abs(side) <= HuntRage.Side || !s_far.Any(b => Rested(b) && !IsLast(b))) return false;
        if (Math.Abs(side) <= HuntNumbers.WheelsFor) _way!.Wanted = _way.Yaw + side;
        else if (_wheeled) return false;
        else Moves(side < 0 ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
        return true;
    }

    private static readonly HuntBlow[] s_far = [HuntBlow.Line, HuntBlow.Spit];

    /// <summary>In her rage she doesn't stand and wait for them: she goes at them, or round to them.</summary>
    private bool GoesAt(Hunter who)
    {
        if (!Hurries) return false;
        var side = HuntStroke.Side(Local(who.Now.At));
        Moves(Math.Abs(side) <= HuntNumbers.WheelsFor && Leads(HuntNumbers.WalkLeast) ? HuntMove.WalksIn : side < 0 ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
        return true;
    }

    // ------------------------------------------------------------------------------------------- whom, and from where

    /// <summary>Whom she could stalk now, first of all those before her, and of them whoever nothing has hit for long, then whoever has hurt her most lately; and nobody who lies there, flies, is about to be hit by a gob, or keeps beside her where her jaws get nobody. The same one twice in a row only if for long nobody else could be: the others fly, or cling to her where no stalk gets them, or there are none.</summary>
    private List<Hunter> Quarry()
    {
        if (!IsHungry) return [];
        var (all, again) = (Counted(), _preyLast.IsNone || _clock >= _bitAt + HuntRage.AgainAfter);
        // Whoever always goes back to beside her neck, her wings or her hips is past her jaws again before they shut: they get claws, wings and tail, and she stalks those she can get.
        if (!TakesAnybody) all.RemoveAll(KeepsAway);
        // Nobody else is on the ground where she can get them: until then there is nothing to wait for, and everything else goes on.
        if (!again && all.Count > 0 && all.TrueForAll(h => h.Now.Entity == _preyLast || !IsLow(h)))
        {
            _hungryFrom = _bitAt + HuntRage.AgainAfter;
            return [];
        }
        return [.. all.Where(h => (again || h.Now.Entity != _preyLast) && IsUp(h) && !IsRainedOn(h)).OrderBy(h => h.Now.Entity == _preyLast).ThenBy(KeepsAway).ThenByDescending(IsBefore).ThenByDescending(h => Unhurt(h) >= HuntNumbers.StarvesFor ? Unhurt(h) : 0).ThenByDescending(h => _threat.GetValueOrDefault(h.Now.Entity))];

        bool IsBefore(Hunter h) => Local(h.Now.At) is var off && (Math.Abs(HuntStroke.Side(off)) <= HuntRage.Before || DragonPrey.Flat(off) >= HuntRage.Off);
    }

    /// <summary>One of her own gobs is about to come down on them: they would lie there as she bites, and she would snap at nothing.</summary>
    private bool IsRainedOn(Hunter who) => _lumps.Any(l => DragonPrey.Flat(l.At - WillBe(who, l.In, _way!.Feet)) <= l.What.Wide);
    private bool IsUp(Hunter who) => May(who.Now) && _stands.GetValueOrDefault(who.Now.Entity, double.MinValue) + HuntRage.UpFor <= _clock && IsLow(who);
    /// <summary>On the ground, or not far above it: high up her jaws get nobody.</summary>
    private bool IsLow(Hunter who) => Math.Abs(Local(who.Now.At).Y) < 4;

    /// <summary>In her rage: whoever runs round her or is far off and has been left alone first; else she stalks somebody from where she stands, or leaps to where she can.</summary>
    /// <param name="rested">Else only the stalk, if it is due, and before it whoever runs round her: what she answers and gives on her way comes before she has had her rest, and with four of them at her there is always something.</param>
    private bool Preys(bool rested)
    {
        if (!_rages || Stage != HuntStage.Loose) return false;
        var soon = IsHungry && _ready >= HuntNumbers.RestAnswer;
        if ((rested || soon) && RemembersRunners() || rested && RemembersFar()) return true;
        if (!soon || _clock < _prowlsNot || _clock < _still) return false;
        var all = Quarry();
        // Nobody but those who keep beside her: what goes all around her doesn't wait for a stalk that doesn't come.
        if (all.Count == 0 && AllKeepAway) _hungryFrom = _clock + HuntRage.StalkWaits;
        // Down from any leap of hers they aren't back at her yet. Alone with her somebody is looked at only once as she lands, and may be on their feet a moment later.
        if (all.Find(h => CanStalk(h, _last == HuntBlow.Leap)) is { } there)
        {
            Halts();
            Stalks(there);
            return true;
        }
        if (_turnsFor < HuntRage.TurnsMost && Leads(HuntRage.Leads))
            foreach (var aside in all)
            {
                if (Crosses(aside) is not { } wanted) continue;
                _turnsFor += _passes;
                _way!.Wanted = wanted;
                return true;
            }
        // Neither under her neck nor too far off: she turns to them, sinks and bites, and needn't leap for it. Whoever is nearer she leaps for: from here her neck would only run them over. And for whoever goes on she has turned already, if there is a way.
        if (AtHer && Leads(HuntRage.Leads) && all.Find(h => !GoesOff(h) && Tells(h) && Local(h.Now.At) is var off && Math.Abs(HuntStroke.Side(off)) <= HuntNumbers.WheelsFor && DragonPrey.Flat(off) is >= HuntRage.Off and <= HuntRage.AfterTo) is { } near)
        {
            Halts();
            (_after, _afterFor) = (near.Now.Entity, 0);
            return true;
        }
        if (!HasLegs) return false;
        foreach (var hunter in all)
        {
            if (LeavesOut(hunter.Now.Entity) || StalkPlace(hunter) is null) continue;
            Halts();
            _springsFor = hunter.Now.Entity;
            Begins(HuntBlow.Leap, hunter.Now.Entity);
            return true;
        }
        _prowlsNot = _clock + HuntNumbers.LooksAgain;
        return false;
    }

    /// <summary>The next stalk is due: at once, or as soon as somebody is where she can. The rest of her plan doesn't wait for that.</summary>
    private bool IsHungry => _rages && _clock >= _hungryFrom;
    /// <summary>For it she leaps sooner again than else.</summary>
    private bool HasLegs => _given.GetValueOrDefault(HuntBlow.Leap, double.MinValue) + HuntRage.LeapsAgain <= _clock;
    /// <summary>It has waited for the others long enough, and she can leap for it.</summary>
    private bool StalksFirst => IsHungry && HasLegs && _clock >= _hungryFrom + HuntRage.StalkWaits && !LeavesOut(EntityId.None);
    /// <summary>Somebody else would have waited for far too long once she has leapt and bitten.</summary>
    private bool LeavesOut(EntityId prey) => _clock < _hungryFrom + HuntRage.StalkWaits + HuntRage.StalkLast && Counted().Any(h => h.Now.Entity != prey && !h.Now.Flies && Unhurt(h) >= HuntRage.StalkLeaves);
    /// <summary>In her rage her leaps are for the stalk: hardly anybody near her is where her jaws get them without one. Another leap only if she has her legs back by the time it is due, or has looked for a place for it in vain for as long as it waits for the others.</summary>
    private bool SavesLegs => _rages && !AllKeepAway && (IsHungry ? !(StalksFirst && _clock < _prowlsNot) : _clock + HuntRage.LeapsAgain > _hungryFrom);

    /// <summary>How she has to look to bite somebody who isn't before her, or won't be: she turns to where their way and hers meet, if she is round before they are there.</summary>
    private float? Crosses(Hunter who)
    {
        if (!IsUp(who)) return null;
        var (feet, yaw) = (_way!.Feet, _way.Yaw);
        for (var later = 0.2; later <= HuntRage.TurnsMost; later += 0.1)
            if (HuntWay.YawOf(WillBe(who, later + s_stalks, feet) - feet) is var wanted && Math.Abs(HuntWay.Off(yaw, wanted)) / HuntNumbers.TurnsFree is var takes && takes <= later - 0.05 && takes >= later - 0.2 && Reckons(who, feet, wanted, later).Off <= HuntRage.Good) return wanted;
        return null;
    }

    /// <summary>If she sinks now her jaws will get them.</summary>
    /// <param name="down">She has just leapt away: whoever comes after her and will be under her neck by then is good enough, too.</param>
    private bool CanStalk(Hunter who, bool down = false) => IsUp(who) && Leads(HuntRage.Leads) && Reckons(who, _way!.Feet, _way.Yaw) is var plan && (plan.Off <= HuntRage.Good || down && plan.Under && DragonPrey.Flat(WillBe(who, s_stalks, _way.Feet) - WillBe(who, s_stalks - 0.5, _way.Feet)) <= HuntRage.GoesLeast);

    /// <summary>More than one is at her. Whoever is alone with her and keeps at her neck or her tail gets what is for there, and no bite at the air.</summary>
    private bool AtHer => Counted().Count > 1;

    /// <summary>A place to stalk somebody from: they will be before her jaws there when they shut, and the ground bears her until then. Whoever goes somewhere she looks in the face from there; from whoever stands about she leaps straight away, or round them.</summary>
    private (Vector3 To, float Yaw)? StalkPlace(Hunter who)
    {
        if (_floor is not { Known: true } floor || _way is not { } way) return null;
        var later = _blow == HuntBlow.Leap ? HuntClips.Spring(_hastes).Over - _blowIn : HuntClips.Pounce.Over + Late;
        if (GoesRoundHer(who)) return RoundPlace();
        for (var steps = 0; steps <= HuntRage.StepsMost; steps++)
        {
            var (more, reach) = (steps * HuntClips.Stalks.Seam, s_stalkGoes + steps * (float)HuntClips.Stalks.Seam * HuntClips.StalkPace.Speed + HuntRage.Middle);
            var (before, at) = (WillBe(who, later + s_stalks + more - 0.25), WillBe(who, later + s_stalks + more));
            var back = who.Goes.Length() >= HuntRage.Meets && DragonPrey.Flat(at - before) > 0.1 ? at - before : way.Feet - at;
            back = back with { Y = 0 };
            back = back.Length() < 0.1f ? -Ahead : Vector3.Normalize(back);
            foreach (var turn in s_rounds)
                if (floor.Near(at + Vector3.Transform(back, HuntWay.Level(turn)) * reach, HuntRage.Beside, Fits) is { } lands) return (lands, HuntWay.YawOf(at - lands));

            bool Fits(Vector3 feet) => Bears(feet, at) && Math.Abs(DragonPrey.Flat(at - feet) - reach) <= HuntRage.Beside / 2 && Reckons(who, feet, HuntWay.YawOf(at - feet), later).Off <= HuntRage.Good;
        }
        return null;

        bool Bears(Vector3 feet, Vector3 at) => DragonPrey.Flat(feet - way.Feet) is >= HuntNumbers.LeapLeast and <= HuntNumbers.LeapMost && floor.Jumps(way.Feet, feet) && floor.Leads(feet, feet + Vector3.Normalize((at - feet) with { Y = 0 }) * HuntRage.Leads);

        // Whoever goes round her will go round her there, too, so where they are then depends on where she lands; and if they don't, and only go on, the better if she gets them all the same.
        (Vector3 To, float Yaw)? RoundPlace()
        {
            ((Vector3, float)? best, var least) = (null, float.MaxValue);
            foreach (var far in s_rings)
                for (var turn = 0; turn < 360; turn += 30)
                {
                    if (floor.Near(who.Now.At + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(turn)) * far, HuntRage.Beside / 2, feet => Bears(feet, who.Now.At)) is not { } feet) continue;
                    var yaw = HuntWay.YawOf(WillBe(who, later + s_stalks, feet, HuntWay.YawOf(who.Now.At - feet), later) - feet);
                    yaw = HuntWay.YawOf(WillBe(who, later + s_stalks, feet, yaw, later) - feet);
                    var off = Reckons(who, feet, yaw, later).Off;
                    if (off > HuntRage.Good) continue;
                    var worth = off + Math.Min(Reckons(who, feet, yaw, 0, later + HuntClips.StalksIn.Seconds, s_stalkGoes, 0, later, false).Off, HuntRage.Lost) / 2;
                    if (worth < least) (best, least) = ((feet, yaw), worth);
                }
            return best;
        }
    }

    private static readonly float[] s_rounds = [0, 30, -30, 60, -60, 90, -90, 120, -120], s_rings = [9, 11, 13];

    // ------------------------------------------------------------------------------------------- where they will be

    /// <summary>Whether they go on evenly: straight on or always round, however fast. Then one can tell where they will be.</summary>
    private void Evens(Hunter who, Vector3 went, Vector3 moved, double seconds)
    {
        if (seconds <= 0) return;
        if (_way is { } way)
        {
            Sides(who, who.Now.At - way.Feet, way.Part == HuntPart.Leaps, seconds);
            Settles(who, way, seconds);
        }
        if (went.Length() < HuntRage.GoesLeast || who.Goes.Length() < HuntRage.GoesLeast || DragonPrey.Flat(moved) > HuntRage.Put)
        {
            (who.Evenly, who.Track, who.Turned) = (0, default, 0);
            return;
        }
        who.Track.Goes(moved, seconds);
        var by = HuntWay.Off(HuntWay.YawOf(went), HuntWay.YawOf(who.Goes)) / (float)seconds;
        if (Math.Abs(by) > HuntRage.EvenTurns)
        {
            // They have turned round or gone aside: it begins anew.
            (who.Evenly, who.Track) = (Math.Max(who.Evenly - 8 * seconds, 0), default);
            return;
        }
        who.Evenly = Math.Min(who.Evenly + seconds, HuntRage.EvenMost);
        who.Turned += (who.Rounds - who.Turned) * (float)Math.Min(seconds / HuntRage.Settled, 1);
    }

    /// <summary>Whether they go round her: always sideways as she sees them, with their eyes on her, wherever she goes.</summary>
    private static void Sides(Hunter who, Vector3 off, bool leaps, double seconds)
    {
        var (fast, far) = (who.Fast, (float)DragonPrey.Flat(off));
        var side = who.Evenly <= 0 || fast < HuntRage.GoesLeast || far < 2 ? 0 : MathF.Sin(HuntWay.Off(HuntWay.YawOf(off), who.Track.Yaw) * MathF.PI / 180);
        var round = side * fast / far * 180 / MathF.PI;
        // Straight on past her looks the same for a while, but for that it doesn't go round.
        var does = Math.Abs(side) >= HuntRage.Sideways && (leaps || Math.Abs(who.Rounds - round) <= Math.Max(0.4f * Math.Abs(round), 4));
        who.Aside = does ? Math.Min(who.Aside + seconds, HuntRage.AsideMost) : Math.Max(who.Aside - 2 * seconds, 0);
        who.Right = side > 0;
    }

    /// <summary>Where they stand beside her while she stands too, and whether that is where they stood before she turned, went or leapt.</summary>
    private void Settles(Hunter who, HuntWay way, double seconds)
    {
        var off = Local(who.Now.At) with { Y = 0 };
        if (!who.Now.Up || Lies(who.Now.Entity)) return;
        // Whoever goes off to shoot from afar or runs about has left it, though they stand nowhere else beside her.
        who.Away = (off - who.Place).Length() <= HuntRage.SamePlace ? 0 : who.Away + seconds;
        if (who.Away >= HuntRage.Leaves) (who.Kept, who.Strays, who.Place) = (0, 0, default);
        if (who.Goes.Length() > HuntRage.Rests || off.Length() > HuntRage.ByHer) return;
        if (way.Part == HuntPart.Leaps || way.Velocity.Length() > HuntRage.Rests || Math.Abs(way.Turning) > 5) return;
        if ((off - who.Place).Length() <= HuntRage.SamePlace)
        {
            who.Strays = 0;
            if (DragonPrey.Flat(who.Now.At - who.PlacedAt) >= HuntRage.Follows) (who.Kept, who.Place, who.PlacedAt) = (who.Kept + 1, (who.Place + off) / 2, who.Now.At);
            return;
        }
        who.Strays += seconds;
        if (who.Place == default || who.Strays >= HuntRage.Forgets) (who.Kept, who.Strays, who.Place, who.PlacedAt) = (0, 0, off, who.Now.At);
    }

    /// <summary>They keep a place beside her where her jaws don't get them, nor does she run them over.</summary>
    private static bool KeepsAway(Hunter who) => who.Kept > 0 && !(Math.Abs(who.Place.X) <= HuntRage.SurelyUnder && who.Place.Z >= HuntRage.UnderFrom)
        && HuntStroke.FromJaws(who.Place with { Z = who.Place.Z + HuntRage.Goes }, HuntRage.JawsFrom, HuntRage.JawsTo) > HuntRage.Wide;

    /// <summary>She has bitten nobody for so long that she stalks whoever there is.</summary>
    private bool TakesAnybody => _clock >= _bitAt + HuntRage.KeptEvery;

    /// <summary>Everybody does, and it is too soon to stalk one of them all the same. Then she needs no legs for it either.</summary>
    private bool AllKeepAway => !TakesAnybody && Counted() is { Count: > 0 } all && all.TrueForAll(KeepsAway);

    private static bool GoesRoundHer(Hunter who) => who.Aside >= HuntRage.AsideFrom && who.Goes.Length() >= HuntRage.GoesLeast;

    /// <summary>Where they are in so many seconds if they go on as they do. That is what she bites at: whoever only walks on doesn't get away from her. It takes a leap aside, or turning round, once her head is back.</summary>
    /// <param name="her">Where she stands: whoever comes at her stops before her, and whoever goes round her goes round there.</param>
    /// <param name="yaw">How she looks there and stalks on from so many seconds on, <paramref name="later"/>.</param>
    /// <param name="round">Whether they go round her. Null: as it looks.</param>
    private static Vector3 WillBe(Hunter who, double seconds, Vector3? her = null, float? yaw = null, double later = 0, bool? round = null)
    {
        var (at, fast) = (who.Now.At, who.Fast);
        if (who.Goes.Length() < HuntRage.GoesLeast) return at;
        if (her is { } from && (round ?? GoesRoundHer(who)))
        {
            var stalks = yaw is { } looks ? Vector3.Transform(Vector3.UnitZ, HuntWay.Level(looks)) * s_stalksOn : Vector3.Zero;
            for (var t = 0.0; t < seconds; t += 0.25)
            {
                var step = (float)Math.Min(seconds - t, 0.25);
                var off = (at - from - stalks * (float)Math.Max(t - later, 0)) with { Y = 0 };
                if (off.Length() < 1) break;
                at += Vector3.Transform(off, HuntWay.Level((who.Right ? 1 : -1) * fast * step / off.Length() * 180 / MathF.PI)) - off;
            }
            return at;
        }
        var left = Math.Min(seconds, (who.Evenly - HuntRage.EvenFrom) * HuntRage.GoesOn);
        var goes = who.Track.Yaw;
        while (left > 0)
        {
            var step = (float)Math.Min(left, 0.25);
            var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(goes + who.Rounds * step / 2));
            if (her is { } feet && (feet - at) with { Y = 0 } is var to && to.Length() <= HuntRage.StopsAt && Vector3.Dot(to, way) >= 0.8f * to.Length()) break;
            at += way * fast * step;
            (goes, left) = (goes + who.Rounds * step, left - step);
        }
        return at;
    }

    /// <summary>From when she begins to sink until her jaws shut, without another step; and how far her feet go until she draws back her head.</summary>
    private static readonly double s_stalks = HuntClips.StalksIn.Seconds + HuntStroke.Of(HuntBlow.RageLeft).Sign;
    private static readonly float s_stalkGoes = HuntClips.StalkInWay[^1].Ahead, s_stalksOn = (s_stalkGoes + HuntRage.Goes) / (float)s_stalks;

    /// <summary>After which step of a stalk that begins there her jaws get them best, and how far they are off then.</summary>
    private (int Steps, float Off, bool Under) Reckons(Hunter who, Vector3 feet, float yaw, double later = 0) => later < HuntClips.Pounce.LeavesGround && Math.Abs(who.Rounds - who.Turned) > HuntRage.Steady ? (0, float.MaxValue, false) : Reckons(who, feet, yaw, 0, later + HuntClips.StalksIn.Seconds, s_stalkGoes, 0, later);

    /// <param name="step">In which step she is.</param>
    /// <param name="left">Seconds until its end, and <paramref name="goes"/>: how far her feet go until then.</param>
    /// <param name="rather">What she means to do: anything else has to be better by a good deal.</param>
    private (int Steps, float Off, bool Under) Reckons(Hunter who, Vector3 feet, float yaw, int step, double left, float goes, int rather, double later = 0, bool? round = null)
    {
        var (best, least, off, run) = (step, float.MaxValue, float.MaxValue, false);
        // Half round her at a run until then: nobody can tell to a metre where that is.
        var circles = round ?? GoesRoundHer(who);
        if (circles && who.Fast * (left - later) > HuntRage.RoundMost * DragonPrey.Flat(who.Now.At - feet)) return (Math.Max(rather, step), HuntRage.Lost, false);
        for (var to = step; to <= HuntRage.StepsMost; to++)
        {
            var more = (to - step) * HuntClips.Stalks.Seam;
            // Not a step less than she meant to if she has only just turned: they have seen that the bite takes longer.
            if (to < rather && left + more + HuntStroke.Of(HuntBlow.RageLeft).Sign < HuntRage.SetsBefore) continue;
            if (!circles && Math.Abs(who.Rounds) * (left - later + more + HuntStroke.Of(HuntBlow.RageLeft).Sign) > HuntRage.TurnsRound) break;
            var place = WillBe(who, left + more + HuntStroke.Of(HuntBlow.RageLeft).Sign + Late, feet, yaw, later, round);
            var there = Vector3.Transform(place - feet, Quaternion.Conjugate(HuntWay.Level(yaw)));
            // As she sinks she goes straight on; from the first step on she goes round after them, and has to be straight again in time.
            var turns = (float)Math.Max((step > 0 ? left : 0) + more - (HuntRage.SetsBefore - HuntStroke.Of(HuntBlow.RageLeft).Sign) - 0.3, 0) * HuntClips.StalkPace.Turns;
            var ahead = goes + (float)more * HuntClips.StalkPace.Speed;
            // The ground there against the ground she will stand on.
            if (_floor is { } floor && floor.Height(place) is { } high && floor.Height(feet + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw)) * (ahead + HuntRage.Goes)) is { } hers && Math.Abs(high - hers) > HuntRage.High) continue;
            var side = HuntStroke.Side(there with { Z = there.Z - ahead });
            there = Vector3.Transform(there with { Z = there.Z - ahead }, Quaternion.Conjugate(HuntWay.Level(Math.Clamp(side, -turns, turns))));
            var away = HuntStroke.FromJaws(there, HuntRage.JawsFrom, HuntRage.JawsTo);
            // Her feet go on after them until her jaws shut: whoever is right before her feet as she begins is behind them by then.
            var under = Math.Abs(there.X) <= HuntRage.Under && there.Z >= HuntRage.UnderFrom + HuntRage.Goes && there.Z <= HuntRage.JawsFrom;
            if (under) away = Math.Min(away, HuntRage.Over);
            if (away + (to == rather ? 0 : HuntRage.Rather) is var worth && worth < least) (best, least, off, run) = (to, worth, away, under);
        }
        // Nothing gets them as it looks now: then she goes on as she meant to, and doesn't bite at nothing the sooner for it.
        return off > HuntRage.Lost ? (Math.Max(rather, step), off, false) : (best, off, run);
    }

    // ----------------------------------------------------------------------------------------------------- the stalk

    /// <summary>She sinks, and has eyes for nobody else. Out of it leads only the bite.</summary>
    private void Stalks(Hunter who)
    {
        (_prey, _prowled, _prowls, _on, _rounds, _ready, _turnsFor) = (who.Now.Entity, 0, Reckons(who, _way!.Feet, _way.Yaw).Steps, 0, 0, 0, 0);
        _way.Goes(HuntClips.StalkInWay);
        _bitesIn = Bites();
        _host.Sounds(DragonKinds.Growl);
        _host.Tell(HuntNews.Hunts, _prey);
        _host.Say($"she stalks {_prey}");
        Glows(who.Now.At, true);
    }

    /// <summary>Seconds until the step she is in ends; and until her jaws shut if she does what she means to.</summary>
    private double StepLeft => (_prowled == 0 ? HuntClips.StalksIn.Seconds : HuntClips.Stalks.Seam) - _on;
    private double Bites() => StepLeft + (_prowls - _prowled) * HuntClips.Stalks.Seam + HuntStroke.Of(HuntBlow.RageLeft).Sign + Late;

    /// <summary>How she gets them best from where she is in it now.</summary>
    private (int Steps, float Off, bool Under) Reckons(Hunter who)
    {
        var left = Math.Max(StepLeft, 0);
        var goes = _prowled > 0 ? (float)left * HuntClips.StalkPace.Speed : s_stalkGoes - (DragonTables.Between(HuntClips.StalkInWay, static w => w.At, _on) is var (a, b, share) ? float.Lerp(a.Ahead, b.Ahead, share) : 0);
        return Reckons(who, _way!.Feet, _way.Yaw, _prowled, left, goes, _prowls);
    }

    /// <returns>Whether she is at it.</returns>
    private bool Prowls(double seconds)
    {
        if (!_springsFor.IsNone)
        {
            // Down again: on after them. Alone with her they have to be before her jaws already.
            (_after, _afterFor, _springsFor) = (_springsFor, AtHer ? 0 : HuntRage.AfterMost, EntityId.None);
        }
        if (!_after.IsNone) return GoesAfter(seconds);
        if (_prey.IsNone) return false;
        Treads(_on, _on += seconds);
        _bitesIn -= seconds;
        var prey = _hunters.GetValueOrDefault(_prey) is { } meant && IsUp(meant) ? meant : null;
        var plan = prey is null ? (Steps: _prowled, Off: float.MaxValue, Under: false) : Reckons(prey);
        // They lie there, are gone or out of her way: whoever comes before her jaws instead.
        if (plan.Off > HuntRage.Lost && Quarry().Find(h => h != prey && Reckons(h).Off <= HuntRage.Good) is { } other)
        {
            (prey, _prey, plan) = (other, other.Now.Entity, Reckons(other));
            _host.Tell(HuntNews.Hunts, _prey);
            Glows(prey.Now.At, true);
        }
        // Another step only for whoever isn't before her jaws sooner.
        if (plan.Steps != _prowls && (plan.Steps == _prowled || Leads(HuntRage.Leads - 2)))
        {
            (_prowls, _bitesIn) = (plan.Steps, 0);
            _bitesIn = Bites();
            Glows(prey?.Now.At ?? _marked, true);
        }
        if (StepLeft > 0)
        {
            if (_prowled > 0) Bends(prey, seconds);
            if (prey is not null) Glows(prey.Now.At);
            return true;
        }
        if (_prowls > _prowled)
        {
            _on = _prowled++ == 0 ? 0 : _on - HuntClips.Stalks.Seam;
            _bitesIn = Bites();
            Bends(prey, seconds);
            Glows(prey?.Now.At ?? _marked, true);
            return true;
        }
        var (who, blow) = (_prey, _prowled == 1 ? HuntBlow.RageRight : HuntBlow.RageLeft);
        (_prey, _preyLast, _bitAt, _hungryFrom) = (EntityId.None, who, _clock, _clock + HuntRage.Every);
        Begins(blow, who);
        // From here on it goes where it goes.
        _bitesIn = Stroke(blow).Sign + _late;
        Glows(_way!.Feet + Ahead * HuntRage.Middle);
        return true;
    }

    /// <summary>The stalk is for somebody, not for a place: she turns after whoever she means until they are before her, and stalks them, or whoever comes before her jaws meanwhile.</summary>
    private bool GoesAfter(double seconds)
    {
        var all = Quarry();
        var them = all.Find(h => h.Now.Entity == _after);
        _afterFor += seconds;
        var there = them is not null && CanStalk(them, true) ? them : all.Find(h => CanStalk(h, true));
        if (there is null && AtHer)
        {
            var side = them is null ? 0 : HuntStroke.Side(Local(WillBe(them, 0.5, _way!.Feet)));
            // Their circle has another middle since she leapt. Give her time to turn and see where they will be.
            var turns = them is not null && (Math.Abs(side) > HuntRage.AfterSide || !Tells(them)) && _afterFor < HuntRage.AfterMost;
            var yaw = _way!.Yaw + side;
            // Late in the chase, take somebody else before turning away from the last clear way forward.
            if (Leads(HuntRage.Leads) && (!turns || TakesAnybody && !_floor!.Leads(_way.Feet, _way.Feet + Facing(yaw) * HuntRage.Leads)))
                there = them is not null && IsNear(them, 2 * HuntRage.AfterSide) && Tells(them) ? them
                    : all.Where(h => IsNear(h, HuntRage.Before) && Tells(h)).MinBy(h => Reckons(h, _way!.Feet, _way.Yaw).Off)
                    // They are all back beside her. If it has been too long already she doesn't leap for them again and again: she stalks whoever is the least to the side, and they see her do it.
                    ?? (TakesAnybody ? all.Where(h => !GoesOff(h) && DragonPrey.Flat(Local(h.Now.At)) <= HuntRage.AfterFar).MinBy(h => Math.Abs(HuntStroke.Side(Local(h.Now.At)))) : null);
            if (turns && there is null)
            {
                _way.Wanted = yaw;
                return true;
            }
        }
        _after = EntityId.None;
        if (there is null) return false;
        Stalks(there);
        return true;

        bool IsNear(Hunter h, float within) => Local(h.Now.At) is var off && Math.Abs(HuntStroke.Side(off)) <= within && DragonPrey.Flat(off) is >= 4 and <= HuntRage.AfterFar;
    }

    /// <summary>They are on their way somewhere, and not only back to their place beside her.</summary>
    private static bool GoesOff(Hunter who) => who.Goes.Length() >= HuntRage.GoesLeast && !KeepsAway(who);

    /// <summary>Whether it is worth going after them though they may well get out of the way. Too high for her jaws, on a way of which nobody can tell where it leads, or on one that takes them past her jaws: that would be a bite at nothing. Whoever stands there or is back beside her may still come before them.</summary>
    private bool Tells(Hunter who) => Reckons(who, _way!.Feet, _way.Yaw).Off is var off && off < float.MaxValue && (off <= HuntRage.Full || !GoesOff(who));

    /// <summary>After them, step by step: her feet set her straight before she bites, and then she turns no more.</summary>
    private void Bends(Hunter? prey, double seconds)
    {
        var (speed, turns) = HuntClips.StalkPace;
        // To where they will be, from where her feet are by then.
        var off = prey is null ? Vector3.UnitZ : Local(WillBe(prey, _bitesIn, _way!.Feet, _way.Yaw));
        var side = HuntStroke.Side(off with { Z = Math.Max(off.Z - speed * (float)Math.Max(_bitesIn - HuntStroke.Of(HuntBlow.RageLeft).Sign, 0), 1) });
        // As fast as she still can stop until then.
        var left = _bitesIn - Late - HuntRage.SetsBefore - seconds;
        var most = Math.Min(turns, (float)Math.Max(left, 0) * HuntRage.Slews);
        var by = HuntRage.Slews * (float)seconds;
        _rounds = Math.Clamp(_rounds + Math.Clamp(3 * side - _rounds, -by, by), -most, most);
        _way!.Walks(speed, _rounds);
    }

    /// <summary>The ground glows at their feet until she bites, and that goes with them.</summary>
    private void Glows(Vector3 at, bool anew = false)
    {
        if (!anew && (_clock - _markedAt < HuntRage.GlowsEvery && !HuntStroke.IsRage(_blow) || DragonPrey.Flat(at - _marked) < HuntRage.Moved)) return;
        if (_markedAt > 0) _host.Does(new(DragonDoes.RageBite, DragonPhase.Over, _marked, Ahead, HuntRage.Wide));
        (_marked, _markedAt) = (at with { Y = _floor?.Height(at) ?? at.Y }, _clock);
        _host.Does(new(DragonDoes.RageBite, DragonPhase.Sign, _marked, Ahead, HuntRage.Wide, Seconds: (float)Math.Max(_bitesIn, 0)));
    }

    /// <summary>She was struck out of it, or it is over with her.</summary>
    private void BreaksOffStalk()
    {
        _springsFor = _after = EntityId.None;
        if (_prey.IsNone) return;
        _prey = EntityId.None;
        _host.Does(new(DragonDoes.RageBite, DragonPhase.Over, _marked, Ahead, HuntRage.Wide));
        _markedAt = 0;
    }
}
