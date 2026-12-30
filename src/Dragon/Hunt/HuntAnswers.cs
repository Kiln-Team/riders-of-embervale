// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Whom a blow of her plan is for.</summary>
internal enum HuntWhom : byte
{
    /// <summary>Whoever does her the most harm.</summary>
    Threat,
    /// <summary>Somebody else, by chance.</summary>
    Other,
    /// <summary>Whoever is farthest away; whoever is beside her, and behind her.</summary>
    Far, Beside, Behind,
}

/// <summary>What she does and to whom: a plan for each part of the fight that goes round and round, quick blows between its pieces, and answers to whoever stands where they think she can't get at them.</summary>
internal sealed partial class HuntMind
{
    /// <summary>What she knows of one of them.</summary>
    private sealed class Senses
    {
        /// <summary>Seconds beside or behind her, at a hind leg, under her, and on one spot far away.</summary>
        internal double Beside, AtLeg, Under, Stays;
        /// <summary>Seconds on something she would have to climb.</summary>
        internal double High;
        /// <summary>Seconds since a blow was meant for them or hit them.</summary>
        internal double Spared;
        /// <summary>Seconds on their feet since a blow really hit them, or her fire under her burnt them: what misses them again and again is no attention.</summary>
        internal double Unhurt;
        internal Vector3 Spot;
        internal int Spits;
        /// <summary>When they hurt her last, from wherever.</summary>
        internal double HurtAt = double.MinValue;
        /// <summary>When they hit her from there.</summary>
        internal readonly Queue<double> Hits = [];
    }

    private readonly Dictionary<EntityId, Senses> _senses = [];
    private readonly Dictionary<EntityId, double> _threat = [];
    /// <summary>From when on she may give each blow again.</summary>
    private readonly Dictionary<HuntBlow, double> _again = [];
    /// <summary>When she last began each.</summary>
    private readonly Dictionary<HuntBlow, double> _given = [];
    private readonly Queue<(HuntBlow Blow, HuntWhom Whom)> _plan = [];
    private readonly List<HuntPool> _pools = [];
    private EntityId _goal;
    /// <summary>Which piece of the plan is next, for which part of the fight, how many quick ones come before it, answers in a row, and how often she has got angrier.</summary>
    private int _piece, _planOf = -1, _fills, _answered, _angry;
    /// <summary>How long she has been trying to give the next one, and seconds since her last.</summary>
    private double _trying, _ready;
    /// <summary>Until when she stays as she stands.</summary>
    private double _still;
    /// <summary>She is in the middle of a piece; she is turning to somebody; and she has yet to spring off.</summary>
    private bool _within, _turns, _springs;

    /// <summary>Ground that burns under whoever stands on it.</summary>
    private sealed class HuntPool { internal Vector3 At; internal double Left, Next; internal float Wide; internal HuntBlow By; }

    /// <summary>The parts of the fight, by what is left of her: whole, angry, raging.</summary>
    internal int Part => _steed.Health > HuntNumbers.UpAt[0] ? 0 : _steed.Health > HuntNumbers.UpAt[1] ? 1 : 2;
    /// <summary>How often she has got angrier for the time it takes.</summary>
    internal int Angry => _angry;

    // Swipes, lashes and kicks are written with one side: she takes the one that gets there.
    private static readonly (HuntBlow Blow, HuntWhom Whom)[][][] s_plans =
    [
        [
            [(HuntBlow.Bite, HuntWhom.Threat), (HuntBlow.Bite, HuntWhom.Threat), (HuntBlow.Lunge, HuntWhom.Threat)],
            [(HuntBlow.SwipeLeft, HuntWhom.Beside)],
            [(HuntBlow.Fire, HuntWhom.Other)],
            [(HuntBlow.Leap, HuntWhom.Other)],
            [(HuntBlow.Slam, HuntWhom.Threat)],
            [(HuntBlow.LashRight, HuntWhom.Behind)],
        ],
        [
            [(HuntBlow.Line, HuntWhom.Other)],
            [(HuntBlow.SwipeLeft, HuntWhom.Beside), (HuntBlow.SwipeLeft, HuntWhom.Beside)],
            [(HuntBlow.Leap, HuntWhom.Far), (HuntBlow.Leap, HuntWhom.Other)],
            [(HuntBlow.Slam, HuntWhom.Threat)],
            [(HuntBlow.Line, HuntWhom.Far)],
            [(HuntBlow.Belly, HuntWhom.Beside)],
            [(HuntBlow.Spit, HuntWhom.Far), (HuntBlow.Spit, HuntWhom.Other), (HuntBlow.Spit, HuntWhom.Other)],
            [(HuntBlow.LashRight, HuntWhom.Behind), (HuntBlow.Fire, HuntWhom.Other)],
        ],
        [
            // Before each round of these she stalks somebody and bites (HuntMind.Preys).
            // One that meets an older trench of hers sets that alight too: a cross of fire (HuntMind.RunsInto).
            [(HuntBlow.Line, HuntWhom.Other), (HuntBlow.Line, HuntWhom.Other)],
            [(HuntBlow.Leap, HuntWhom.Far), (HuntBlow.Slam, HuntWhom.Threat), (HuntBlow.LashRight, HuntWhom.Behind)],
            // She fights on while it comes down.
            [(HuntBlow.Rains, HuntWhom.Far), (HuntBlow.Bite, HuntWhom.Threat)],
            [(HuntBlow.SwipeBoth, HuntWhom.Beside), (HuntBlow.Line, HuntWhom.Other)],
        ],
    ];

    private static readonly HuntBlow[][] s_known = [[HuntBlow.Slam, HuntBlow.Fire, HuntBlow.Lunge], [HuntBlow.Line, HuntBlow.Slam, HuntBlow.Rains, HuntBlow.Fire], [HuntBlow.Line, HuntBlow.SwipeBoth, HuntBlow.Rains]];
    /// <summary>Her jaws and hands, for whoever stands at her shoulder or under her neck. Straight before her there are enough of them.</summary>
    private static readonly HuntBlow[] s_front = [HuntBlow.ClawLeft, HuntBlow.BiteLeft, HuntBlow.Snaps, HuntBlow.ClawRight, HuntBlow.BiteRight];
    private static readonly HuntBlow[]
        s_under = [HuntBlow.Belly, HuntBlow.Drops, HuntBlow.KickLeft, HuntBlow.KickRight, HuntBlow.LashRight, HuntBlow.LashLeft, HuntBlow.Leap],
        s_beside = [HuntBlow.SwipeLeft, HuntBlow.SwipeRight, HuntBlow.KickLeft, HuntBlow.KickRight, HuntBlow.LashRight, HuntBlow.LashLeft, HuntBlow.ClawLeft, HuntBlow.ClawRight, HuntBlow.WingLeft, HuntBlow.WingRight, HuntBlow.Drops],
        // Whoever goes round with her tail is out of a wing's way before it gets there.
        s_behind = [HuntBlow.LashRight, HuntBlow.LashLeft, HuntBlow.TailSlap, HuntBlow.SwipeLeft, HuntBlow.SwipeRight, HuntBlow.KickLeft, HuntBlow.KickRight],
        s_leg = [HuntBlow.KickLeft, HuntBlow.KickRight, HuntBlow.SwipeLeft, HuntBlow.SwipeRight, HuntBlow.LashRight, HuntBlow.LashLeft],
        // Whoever goes along with her doesn't get out of these.
        s_round = [HuntBlow.LashRight, HuntBlow.LashLeft, HuntBlow.Belly, HuntBlow.Slam, HuntBlow.SwipeBoth, HuntBlow.Gust, HuntBlow.KickLeft, HuntBlow.KickRight, HuntBlow.Drops],
        s_close = [HuntBlow.SwipeBoth, HuntBlow.LashRight, HuntBlow.LashLeft, HuntBlow.Gust, HuntBlow.Slam],
        s_bites = [HuntBlow.Bite, HuntBlow.BiteLeft, HuntBlow.BiteRight, HuntBlow.ClawLeft, HuntBlow.ClawRight],
        // For whoever stands on something: what gets to them up there and strikes it from under them. A gob, too, and all of her.
        s_high = [HuntBlow.LashRight, HuntBlow.LashLeft, HuntBlow.SwipeLeft, HuntBlow.SwipeRight, HuntBlow.Spit, HuntBlow.Leap],
        s_quick = [HuntBlow.Bite, HuntBlow.BiteLeft, HuntBlow.BiteRight, HuntBlow.ClawLeft, HuntBlow.ClawRight, HuntBlow.Snaps, HuntBlow.WingLeft, HuntBlow.WingRight, HuntBlow.Drops, HuntBlow.KickLeft, HuntBlow.KickRight, HuntBlow.TailSlap];
    /// <summary>All she can begin with: a second lash only comes out of the first.</summary>
    internal static readonly HuntBlow[] All = [.. Enum.GetValues<HuntBlow>().Where(b => b != HuntBlow.None && !HuntStroke.Follows(b))];
    /// <summary>What she can't do under the net: it lies over her wings, holds her feet and is staked to the ground beside her tail.</summary>
    private static bool NeedsRoom(HuntBlow blow) => HuntStroke.IsSwipe(blow) || HuntStroke.IsLash(blow) || blow is HuntBlow.Leap or HuntBlow.Lunge or HuntBlow.Spit or HuntBlow.Slam or HuntBlow.Belly or HuntBlow.Rains or HuntBlow.Line or HuntBlow.SwipeBoth or HuntBlow.Gust or HuntBlow.SnapUp
        // The net lies over both wings and her left arm; her right one is free.
        or HuntBlow.WingLeft or HuntBlow.WingRight or HuntBlow.ClawLeft;

    // ---------------------------------------------------------------------------------------------- whom she means

    /// <summary>Who hurt her from where, for how long they have been there, and who does the most harm.</summary>
    private void Notices(double seconds)
    {
        if (Stage is not (HuntStage.Fights or HuntStage.Loose) || _way is not { } way) return;
        var fades = Math.Pow(0.5, seconds / HuntNumbers.ThreatHalves);
        foreach (var who in _threat.Keys.ToArray()) _threat[who] *= fades;
        foreach (var gone in _senses.Keys.Where(k => !_hunters.ContainsKey(k)).ToArray()) _senses.Remove(gone);
        foreach (var hunter in _hunters.Values)
        {
            if (!_senses.TryGetValue(hunter.Now.Entity, out var knows)) knows = _senses[hunter.Now.Entity] = new() { Spot = hunter.Now.At };
            var off = Local(hunter.Now.At);
            var (far, here) = (DragonPrey.Flat(off), May(hunter.Now) && Math.Abs(off.Y) < 7);
            knows.Spared = here && far <= (_rages ? HuntRage.FarTo : HuntNumbers.SparedWithin) && !Lies(hunter.Now.Entity) ? knows.Spared + seconds : 0;
            // Under the net she can't get at everybody: it counts from when she is loose.
            if (Stage != HuntStage.Loose || Lies(hunter.Now.Entity) || !May(hunter.Now)) knows.Unhurt = 0;
            else knows.Unhurt += seconds;
            Holds(ref knows.Beside, here && IsBeside(off));
            Holds(ref knows.Under, here && HuntStroke.Reaches(HuntBlow.Drops, off));
            Holds(ref knows.AtLeg, here && (HuntStroke.Reaches(HuntBlow.KickLeft, off) || HuntStroke.Reaches(HuntBlow.KickRight, off)));
            Holds(ref knows.High, May(hunter.Now) && !hunter.Now.Flies && off.Y >= HuntNumbers.HighFrom && far <= HuntNumbers.SeesWithin);
            if (far < HuntNumbers.FarFrom || DragonPrey.Flat(hunter.Now.At - knows.Spot) > HuntNumbers.FarStays) (knows.Spot, knows.Stays, knows.Spits) = (hunter.Now.At, 0, 0);
            else knows.Stays += seconds;
            while (knows.Hits.TryPeek(out var old) && old < _clock - HuntNumbers.BesideIn) knows.Hits.Dequeue();
        }

        // Whoever dances in and out doesn't begin anew each time.
        void Holds(ref double since, bool there) => since = there ? since + seconds : Math.Max(since - 2 * seconds, 0);
    }

    /// <summary>Somebody hit her for so much.</summary>
    private void Notes(EntityId by, double share)
    {
        if (by.IsNone || share <= 0) return;
        _threat[by] = _threat.GetValueOrDefault(by) + share;
        if (_steed.Lingers || _way is null || !_hunters.TryGetValue(by, out var hunter) || !_senses.TryGetValue(by, out var knows)) return;
        knows.HurtAt = _clock;
        if (IsBeside(Local(hunter.Now.At))) knows.Hits.Enqueue(_clock);
    }

    /// <summary>How far somebody is from her. From high up everybody is far away: there it counts how far over the ground.</summary>
    private double Away(Hunter who) => Local(who.Now.At) is var off && Stage == HuntStage.Up ? DragonPrey.Flat(off) : off.Length();

    /// <summary>Everybody whom she may hurt and sees, the one who counts most first.</summary>
    private List<Hunter> Counted()
    {
        var most = _threat.Count == 0 ? 0 : _threat.Values.Max();
        return [.. _hunters.Values.Where(h => May(h.Now) && Away(h) <= Sees(h.Now.Entity))
            .OrderByDescending(Weight).ThenBy(h => Local(h.Now.At).Length())];

        float Sees(EntityId who) => _senses.TryGetValue(who, out var knows) && _clock - knows.HurtAt <= HuntNumbers.RemembersShots || LooksForThem ? HuntNumbers.SeesShooters : HuntNumbers.SeesWithin;

        // Whoever lies there or flies can wait: nothing of hers does them any harm.
        double Weight(Hunter h) => (Lies(h.Now.Entity) || h.Now.Flies ? -2 : 0) + (most > 1e-9 ? _threat.GetValueOrDefault(h.Now.Entity) / most : 0) + (h.Now.Entity == _aim ? HuntNumbers.ThreatKept : 0)
            + HuntNumbers.ThreatNear * Math.Clamp(2 - Local(h.Now.At).Length() / HuntNumbers.ThreatWithin, 0, 1);
    }

    /// <summary>Whom the blow is for that she gives now, or gave last.</summary>
    internal EntityId Meant => _aim;

    /// <summary>Whom she means now. Null: nobody is there whom she may hurt.</summary>
    private Hunter? Aim() => Counted() is { Count: > 0 } all ? _rages ? all.MaxBy(h => IsForgotten(h) ? _senses[h.Now.Entity].Spared : 0) : all[0] : null;

    private Hunter? Goal(HuntWhom whom)
    {
        var all = Counted();
        if (all.Count == 0) return null;
        // Somebody by chance, or far away: best one it gets to as they stand.
        if (whom is HuntWhom.Other or HuntWhom.Far && _plan.TryPeek(out var next) && all.Where(h => Reaches(next.Blow, h) || Reaches(Mirrored(next.Blow), h)).ToList() is { Count: > 0 } those) all = those;
        // Once she has made up her mind she keeps to it as long as they are there.
        if (all.Find(h => h.Now.Entity == _goal) is { } still) return still;
        var one = whom switch
        {
            HuntWhom.Other when all.Count > 1 => all[_dice.Whole(1, all.Count - 1)],
            HuntWhom.Far => all.MaxBy(h => DragonPrey.Flat(Local(h.Now.At)))!,
            // Nobody is there: whoever she means anyway, and then something else comes of it.
            HuntWhom.Beside => all.Where(h => HuntStroke.Gets(HuntBlow.SwipeLeft, Local(h.Now.At)) || HuntStroke.Gets(HuntBlow.SwipeRight, Local(h.Now.At))).DefaultIfEmpty(all[0]).First(),
            HuntWhom.Behind => all.Where(h => HuntStroke.Gets(HuntBlow.LashLeft, Local(h.Now.At)) || HuntStroke.Gets(HuntBlow.LashRight, Local(h.Now.At))).DefaultIfEmpty(all[0]).First(),
            _ => all[0],
        };
        _goal = one.Now.Entity;
        return one;

        bool Reaches(HuntBlow blow, Hunter h) => Can(blow, h);
    }

    // ------------------------------------------------------------------------------------------------- her answers

    /// <summary>From when on somebody who stands on something is worth an answer again.</summary>
    private double _highFrom;

    /// <summary>What somebody does to her calls for this at once.</summary>
    private (HuntBlow Blow, Hunter Who)? Answer()
    {
        var all = Counted();
        if (AnswersFlyer(all) is { } flyer) return flyer;
        if (_answered >= HuntNumbers.AnswersMost) return null;
        foreach (var hunter in all)
        {
            if (!_senses.TryGetValue(hunter.Now.Entity, out var knows)) continue;
            // Under her it is fire first, and while she has none whatever gets there.
            var blow = knows.Under < HuntNumbers.UnderHerFor ? HuntBlow.None : Gets(HuntBlow.Belly, hunter) ? HuntBlow.Belly : AnyOf(s_under, hunter);
            var from = Math.Abs(HuntStroke.Side(Local(hunter.Now.At))) > HuntNumbers.BehindFrom ? s_behind : s_beside;
            // Whoever hits her from there gets the heaviest she has; whoever only stands there, any of them.
            if (blow == HuntBlow.None && knows.Hits.Count >= HuntNumbers.BesideHits) blow = First(from, hunter);
            if (blow == HuntBlow.None && knows.Beside >= HuntNumbers.BesideFor) blow = AnyOf(from, hunter);
            if (blow == HuntBlow.None && knows.AtLeg >= HuntNumbers.AtHerLegFor) blow = First(s_leg, hunter);
            if (blow == HuntBlow.None && knows.High >= HuntNumbers.HighFor && _clock >= _highFrom && (blow = First(s_high, hunter)) != HuntBlow.None) _highFrom = _clock + HuntNumbers.HighRests;
            if (blow != HuntBlow.None) return (blow, hunter);
        }
        if (all.Count(h => DragonPrey.Flat(Local(h.Now.At)) <= HuntNumbers.CloseWithin) >= HuntNumbers.CloseMany && First(s_close, all[0]) is var round && round != HuntBlow.None) return (round, all[0]);
        foreach (var hunter in all)
        {
            if (!_senses.TryGetValue(hunter.Now.Entity, out var knows) || knows.Stays < HuntNumbers.FarFor) continue;
            var blow = First(knows.Spits >= HuntNumbers.FarSpits ? [HuntBlow.Leap, HuntBlow.Spit] : [HuntBlow.Spit], hunter);
            if (blow != HuntBlow.None) return (blow, hunter);
        }
        return null;
    }

    /// <summary>One of them or of the quick ones that gets there now.</summary>
    private HuntBlow AnyOf(HuntBlow[] of, Hunter hunter)
    {
        var any = of.Union(s_quick).Where(b => Gets(b, hunter)).ToArray();
        if (any.Where(b => IsSure(b, hunter)).ToArray() is { Length: > 0 } sure) any = sure;
        return any.Length > 0 ? Seldom(any) : HuntBlow.None;
    }

    /// <summary>The first of them that gets there now: one that surely does before one they would be past, and none that has only just missed them.</summary>
    private HuntBlow First(HuntBlow[] of, Hunter hunter) => of.FirstOrDefault(b => Gets(b, hunter) && IsSteady(b, hunter)) is var steady && steady != HuntBlow.None ? steady
        : of.FirstOrDefault(b => Gets(b, hunter) && (HuntStroke.IsAside(b) || HuntStroke.IsSwipe(b) || b == HuntBlow.SwipeBoth ? IsSure(b, hunter) : !HasMissed(b, hunter)));
    private bool HasMissed(HuntBlow blow, Hunter who) => who.Missed.TryGetValue(blow, out var missed) && _clock - missed.At <= HuntNumbers.MissedFor * missed.Times;
    private bool Gets(HuntBlow blow, Hunter hunter) => Rested(blow) && Can(blow, hunter) && !KeepsWaiting(blow);

    /// <summary>What takes all her time for long isn't begun while somebody whom it doesn't get has waited already: three slams and her breath after them would be ten seconds more. Only what has been away for very long comes all the same.</summary>
    private bool KeepsWaiting(HuntBlow blow) => Stage == HuntStage.Loose && Takes(blow) >= HuntNumbers.LongFrom
        && Wait(blow, Takes(blow), _clock - _given.GetValueOrDefault(blow, _clock - _loose) < HuntNumbers.LongAfter ? HuntNumbers.LongWaits : HuntNumbers.LongMost);
    /// <summary>Whether somebody whom it doesn't get would have waited for longer than that by the end of it.</summary>
    private bool Wait(HuntBlow blow, double takes, double most) => Counted().Any(h => !h.Now.Flies && Unhurt(h) + takes > most && !(HuntStroke.Gets(blow, Local(h.Now.At)) && (h.Goes.Length() < HuntNumbers.SteadyBelow || HuntStroke.Gets(blow, Local(Later(h, HuntStroke.Of(blow).Comes))))));
    /// <summary>Seconds until she is ready for another one.</summary>
    private double Takes(HuntBlow blow) => HuntStroke.IsSlam(blow) && Part > 0 ? HuntNumbers.SlamsTake : HuntStroke.Of(blow).Lasts;
    // Flames take long until they get anywhere, and go over whoever stands right before her. Whoever she has thrown from there runs back to her as they get up, and would be in under them: she waits until she sees whether they do.
    private bool Can(HuntBlow blow, Hunter hunter) => !(HuntStroke.IsFire(blow) && hunter.WasNear && _stands.GetValueOrDefault(hunter.Now.Entity, double.MinValue) + HuntNumbers.FiresAfter > _clock) && Can(blow, Local(hunter.Now.At), hunter.Now.At) && (!hunter.Now.Flies || HuntStroke.IsUpTo(blow, Local(hunter.Now.At)));

    private bool Rested(HuntBlow blow) => _again.GetValueOrDefault(blow, double.MinValue) <= _clock;

    // A clip that is still on the screen doesn't begin again: the same blow once more would come with nothing to see.
    private bool Can(HuntBlow blow, Vector3 off, Vector3 at) => (Stage == HuntStage.Fights ? !NeedsRoom(blow) && HuntStroke.Reaches(blow, off) : blow != HuntBlow.TailSlap) && !IsWalled(blow, off) && !IsOn(blow) && Part >= HuntNumbers.ComesIn(blow) && (off.Y < HuntNumbers.HighFrom || HuntStroke.IsHigh(blow, off)) && blow switch
    {
        HuntBlow.Lunge => HuntStroke.Gets(blow, off) && Leads(HuntNumbers.LungeAll * Longer(off)),
        // From whoever stands too near she springs away, and what throws them over is how she springs off.
        HuntBlow.Leap => (DragonPrey.Flat(off) <= HuntNumbers.SpringsOff || DragonPrey.Flat(off) >= HuntNumbers.LeapLeast + HuntNumbers.LeapBefore) && LeapFor(at) is not null,
        // Three of them keep her where she is for long: not where she has been for a while.
        HuntBlow.Slam => DragonPrey.Flat(off) <= HuntNumbers.SlamFor && HuntStroke.Gets(blow, off) && (_blowsHere == 0 || _clock - _spotSince < HuntNumbers.StaysFor)
            // Its wave goes by under whoever stands on something.
            && (!IsOver(at, _way!.Feet.Y) || HuntStroke.Hits(blow, off, 0)),
        // The jet comes over them from the side they are not on: so they see it coming.
        HuntBlow.Fire => off.X >= 0 && HuntStroke.Gets(blow, off),
        HuntBlow.FireBack => off.X < 0 && HuntStroke.Gets(blow, off),
        // Past her jaws and before her wings only a gob gets to them.
        HuntBlow.Spit => HuntStroke.Gets(blow, off) || IsPastHerJaws(off),
        _ => HuntStroke.Gets(blow, off),
    };

    private static bool IsPastHerJaws(Vector3 off) => DragonPrey.Flat(off) is >= HuntNumbers.GobAside and <= HuntNumbers.GobAsideTo && Math.Abs(HuntStroke.Side(off)) is > HuntNumbers.StraightOn and < 50;

    private bool IsLast(HuntBlow blow) => blow == _last || HuntStroke.IsFire(blow) && HuntStroke.IsFire(_last);

    /// <summary>The same blow to the other side.</summary>
    private static HuntBlow Mirrored(HuntBlow blow) => blow switch
    {
        HuntBlow.SwipeLeft => HuntBlow.SwipeRight, HuntBlow.SwipeRight => HuntBlow.SwipeLeft,
        HuntBlow.LashLeft => HuntBlow.LashRight, HuntBlow.LashRight => HuntBlow.LashLeft,
        HuntBlow.KickLeft => HuntBlow.KickRight, HuntBlow.KickRight => HuntBlow.KickLeft,
        HuntBlow.WingLeft => HuntBlow.WingRight, HuntBlow.WingRight => HuntBlow.WingLeft,
        HuntBlow.BiteLeft => HuntBlow.BiteRight, HuntBlow.BiteRight => HuntBlow.BiteLeft,
        HuntBlow.ClawLeft => HuntBlow.ClawRight, HuntBlow.ClawRight => HuntBlow.ClawLeft,
        HuntBlow.Fire => HuntBlow.FireBack, HuntBlow.FireBack => HuntBlow.Fire,
        _ => blow,
    };

    // ---------------------------------------------------------------------------------------------------- her plan

    /// <summary>She is ready for the next one.</summary>
    /// <param name="rested">She has had her rest: until then only an answer comes.</param>
    private void Acts(double seconds, bool rested)
    {
        _ready += seconds;
        if (SeesToHelper(rested) || SeesToStarved(rested, seconds) || rested && GetsWhoClings() || Preys(rested) || TurnsToFlyer() || LeavesSpot(rested) || Answers() || rested && (SeesTo(seconds) || Overdue() || Remembers())) return;
        if (Aim() is not { } aim)
        {
            _way!.Wanted = null;
            return;
        }
        if (!rested)
        {
            Faces(aim);
            return;
        }
        _trying += seconds;
        if (Stage == HuntStage.Fights)
        {
            // She can't turn under the net. Whoever she gets at from where she lies, whoever counts most first; else one that nearly gets to somebody, for they may come nearer.
            var all = Counted();
            var (any, whom) = all.Select(h => (Blow: Anything(h), Who: h)).FirstOrDefault(o => o.Blow != HuntBlow.None);
            if (any == HuntBlow.None) (any, whom) = all.Select(h => (Blow: s_quick.FirstOrDefault(b => !NeedsRoom(b) && !IsOn(b) && HuntStroke.Reaches(b, Local(h.Now.At), 1)), Who: h)).FirstOrDefault(o => o.Blow != HuntBlow.None);
            _answered = 0;
            if (any != HuntBlow.None) Begins(any, whom.Now.Entity);
            return;
        }
        if (_fills > 0)
        {
            // Of all that would get at anybody the one she hasn't given for longest: not whatever gets at the nearest again and again.
            var quick = Counted().OrderBy(h => DragonPrey.Flat(Local(h.Now.At))).SelectMany(h => Quick(h).Select(b => (Blow: b, Who: h))).ToList();
            if (quick.Count > 0)
            {
                var blow = Seldom([.. quick.Select(q => q.Blow).Distinct()]);
                _fills--;
                Begins(blow, quick.First(q => q.Blow == blow).Who.Now.Entity);
                return;
            }
            if (_trying < HuntNumbers.FillWaits && !Hurries)
            {
                Faces(aim);
                return;
            }
            (_fills, _trying) = (0, 0);
        }
        if (Plans(out var meant)) return;
        var goal = Goal(meant) ?? aim;
        var off = Local(goal.Now.At);
        var there = meant is HuntWhom.Beside or HuntWhom.Behind;
        // She has turned once and they are out of the way again: she doesn't turn after them, whoever she gets at now gets it.
        if (_wheeled && Whoever()) return;
        // One that isn't ready yet, or doesn't get there however she turns: whoever is there gets something else, and the plan goes on. She doesn't wait for somebody at her side to come before her.
        if (_trying < (there || IsBeside(off) ? HuntNumbers.SideWaits : HuntNumbers.PlanWaits) && !Hurries)
        {
            Faces(there ? aim : goal);
            return;
        }
        Done();
        if (Anything(goal) is var some && some != HuntBlow.None) Begins(some, goal.Now.Entity);
        else if (Anything(aim) is var other && other != HuntBlow.None) Begins(other, aim.Now.Entity);
        else if (Math.Abs(HuntStroke.Side(off)) <= 25 && DragonPrey.Flat(off) > HuntNumbers.WalksFrom && CanWalk(HuntNumbers.WalkLeast)) Moves(HuntMove.WalksIn);
        else if (!GoesAt(goal)) Faces(goal);
    }

    /// <summary>The spot she has given her last blows from, how many, and since when; and after whom she leaves it.</summary>
    private Vector3 _spot;
    private int _blowsHere;
    private double _spotSince;
    private EntityId _goesTo;
    /// <summary>How often she has set off from there.</summary>
    private int _setsOff;
    /// <summary>A place to leap to was looked for in vain: not again before that.</summary>
    private double _shiftsFrom;

    /// <summary>She has been here long enough: in a leap at whoever is farthest away, or away from them; and if she has just done that, striding after somebody.</summary>
    private bool LeavesSpot(bool rested)
    {
        // Whoever nothing has hit for long is seen to first, and that is looked at a moment after her last blow.
        if (Stage != HuntStage.Loose || _blowsHere == 0 || _ready < HuntNumbers.RestAnswer) return false;
        // Her tail still lies there. If it is high time to go she begins nothing else before.
        if (_clock < _still) return rested && !_rages && _clock - _spotSince >= HuntNumbers.StaysLast;
        if (DragonPrey.Flat(_way!.Feet - _spot) > HuntNumbers.SpotWide)
        {
            // Another one begins with her first blow there.
            (_blowsHere, _setsOff) = (0, 0);
            return false;
        }
        var here = _clock - _spotSince;
        if (here < (rested ? HuntNumbers.StaysFor : HuntNumbers.StaysOn) && !(rested && _blowsHere >= HuntNumbers.SpotMost)) return false;
        var all = Counted().OrderByDescending(h => DragonPrey.Flat(Local(h.Now.At))).ToList();
        if (all.Count == 0) return false;
        // She has turned: first whoever clung to her on the way round.
        if (rested && _wheeled && here < HuntNumbers.StaysLast && Whoever()) return true;
        // Whoever has waited for one goes before a place: up there they would wait on.
        if (here < HuntNumbers.StaysLast && Remembers()) return true;
        if ((Rested(HuntBlow.Leap) || here >= HuntNumbers.StaysLast) && !SavesLegs && _clock >= _shiftsFrom && Leaps()) return true;
        // She keeps to the one she goes after, best one before her: else round to them once, and then after them, or right through whoever stands there.
        var to = all.Find(h => h.Now.Entity == _goesTo) ?? all.Find(h => Local(h.Now.At) is var there && Math.Abs(HuntStroke.Side(there)) <= HuntNumbers.WheelsFor && DragonPrey.Flat(there) >= HuntNumbers.StridesTo) ?? all[0];
        _goesTo = to.Now.Entity;
        var off = Local(to.Now.At);
        var side = HuntStroke.Side(off);
        var left = side < 0;
        var mayTurn = _setsOff == 0 && !_wheeled;
        if (mayTurn && Math.Abs(side) > HuntNumbers.WheelsFor && DragonPrey.Flat(off) >= HuntNumbers.StridesTo) Moves(left ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
        else if (CanWalk(HuntNumbers.WalkLeast)) Moves(HuntMove.WalksIn);
        // A hole ahead and no leap. Turn once toward the nearer way around it, if there is one.
        else if (mayTurn && Leads(HuntNumbers.WalkLeast))
        {
            if (!CanTurn(left))
            {
                left = !left;
                if (!CanTurn(left)) return false;
            }
            Moves(left ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
        }
        else return false;
        // The first time answers may still stop her on the way; after that only her feet get at whoever is under them.
        _answered = _setsOff++ == 0 && here < HuntNumbers.StaysLast ? 0 : HuntNumbers.AnswersMost;
        return true;

        bool CanTurn(bool toLeft) => _floor!.CanWalk(_way.Feet, Facing(_way.Yaw + HuntClips.WheelWay(toLeft)[^1].Turned), HuntNumbers.WalkLeast);

        bool Leaps()
        {
            // Best one whom nothing has hit for long: they are near where she comes down, or before her then.
            foreach (var hunter in all.OrderByDescending(h => Unhurt(h) >= HuntNumbers.UnhurtFor ? Unhurt(h) : 0))
            {
                if (LeapFor(hunter.Now.At) is null) continue;
                Halts();
                Begins(HuntBlow.Leap, hunter.Now.Entity);
                return true;
            }
            _shiftsFrom = _clock + HuntNumbers.LooksAgain;
            return false;
        }
    }

    /// <summary>What a part of the fight is known by comes again and again, however busy they keep her: as soon as it has been away for long and gets at anybody.</summary>
    private bool Overdue()
    {
        if (Stage != HuntStage.Loose || _within) return false;
        foreach (var blow in s_known[Part].Concat(s_front))
        {
            // Her jaws and hands on each side for themselves: whoever keeps at one shoulder doesn't see the others.
            var front = Array.IndexOf(s_front, blow) >= 0;
            if (_clock - (front ? Given(blow) : Math.Max(Given(blow), Given(Mirrored(blow)))) < (front ? HuntNumbers.FrontEvery : HuntNumbers.KnownEvery)) continue;
            foreach (var hunter in Counted())
                foreach (var side in front ? (HuntBlow[])[blow] : [blow, Mirrored(blow)])
                {
                    if (!Gets(side, hunter) || !IsSure(side, hunter)) continue;
                    Halts();
                    Begins(side, hunter.Now.Entity);
                    return true;
                }
        }
        return false;

        // One she hasn't given yet is as old as her being loose, so that not all of them come at once.
        double Given(HuntBlow blow) => _given.GetValueOrDefault(blow, _clock - _loose);
    }

    /// <summary>How long she has been turning to whoever nothing has hit for longest.</summary>
    private double _starved;
    /// <summary>Whom she steps round to for that. Until she is round nobody else who has waited is seen to.</summary>
    private EntityId _wheelsTo;

    /// <summary>However busy those at her keep her: whom nothing has hit for long comes next, whether they keep at her neck, behind her or far off with a bow. Of what surely gets there the one that gets the most of the others who have waited, too; and if nothing does she turns to them.</summary>
    private bool SeesToStarved(bool rested, double seconds)
    {
        // The stalk waits for it for a moment only.
        if (Stage != HuntStage.Loose || _ready < HuntNumbers.RestAnswer || StalksFirst) return false;
        // Nor does she stay for that where she has been for long, or only for whoever would have waited for too long once she has leapt: the longer she has been there the more so.
        var stays = _rages || _blowsHere == 0 ? 0 : _clock - _spotSince - HuntNumbers.StaysLast;
        // Whoever runs about gets past one after the other: then she goes to them.
        if (stays >= HuntNumbers.StaysForThem.Ends && _clock >= _shiftsFrom) return false;
        var least = stays >= HuntNumbers.StaysForThem.Most ? HuntNumbers.LongMost : stays >= HuntNumbers.StaysForThem.Least || _within || !rested ? HuntNumbers.StarvesWithin : HuntNumbers.StarvesFor;
        var all = Counted().Where(h => !h.Now.Flies && Unhurt(h) >= 1).OrderByDescending(Unhurt).ToList();
        // At whoever helps somebody up she roars first.
        var starved = all.Where(h => Unhurt(h) >= least && !(h.Helps > 0 && _clock >= _helpFrom)).ToList();
        if (!_wheelsTo.IsNone) starved.RemoveAll(h => h.Now.Entity != _wheelsTo);
        if (starved.Count == 0)
        {
            (_starved, _wheelsTo) = (0, EntityId.None);
            return false;
        }
        foreach (var first in starved)
        {
            var (best, most) = (HuntBlow.None, 0.0);
            foreach (var blow in All)
            {
                // To whoever is far off a gob may follow the one before: often it is all that gets there.
                if (!Rested(blow) || KeepsWaiting(blow) || IsLast(blow) && !(blow == HuntBlow.Spit && Unhurt(first) >= HuntNumbers.StarvesTurns) || !IsSteady(blow, first)) continue;
                var worth = all.Sum(h => Chance(blow, h) * Math.Pow(Math.Min(Unhurt(h), HuntNumbers.StarvesMost), 2)) / Stroke(blow).Lasts
                    // Rather one that one sees coming, and rather one she hasn't given for a while.
                    * (HuntStroke.IsLight(blow) ? 0.6 : 1) * (blow == HuntBlow.Spit ? 1 : Math.Clamp((_clock - _given.GetValueOrDefault(blow, double.MinValue)) / 20, 0.3, 1));
                if (worth > most) (best, most) = (blow, worth);
            }
            if (best == HuntBlow.None)
            {
                // Else those at her would keep her back turned to an archer for as long as they like: nor does she answer them first.
                if (Unhurt(first) >= HuntNumbers.StarvesTurns && TurnsTo(first)) return true;
                continue;
            }
            Halts();
            Begins(best, first.Now.Entity);
            return true;
        }
        return rested && starved.Find(h => DragonPrey.Flat(Local(h.Now.At)) >= HuntNumbers.GobFrom) is { } far && TurnsTo(far);

        // Whoever is near goes round with her: that is no use.
        bool TurnsTo(Hunter who)
        {
            var off = Local(who.Now.At);
            // Her feet are at something already.
            if (_move != HuntMove.None || DragonPrey.Flat(off) < HuntNumbers.GobFrom || (_starved += seconds) > HuntNumbers.StarvesTurnsFor) return false;
            // Her tail still lies there for a moment: she waits for it, and doesn't lash again.
            if (_clock < _still) return true;
            var side = HuntStroke.Side(off);
            // She looks at them already: what gets there isn't ready yet, and meanwhile the others get theirs.
            if (Math.Abs(side) <= HuntNumbers.StarvesSide) return false;
            if (_wheeled || Math.Abs(side) <= HuntNumbers.WheelsFor) (_turns, _way!.Wanted) = (true, _way.Yaw + side);
            else
            {
                Moves(side < 0 ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
                (_starved, _wheelsTo) = (_starved + HuntClips.Wheels.Leaves, who.Now.Entity);
            }
            return true;
        }
    }

    /// <summary>Seconds they have been on their feet and nothing has hit them. While a gob is on its way to them they have theirs: nothing else is meant for them before it has come down.</summary>
    private double Unhurt(Hunter who) => _clock >= who.GobTill && _senses.TryGetValue(who.Now.Entity, out var knows) ? knows.Unhurt : 0;

    /// <summary>It gets them though they go along with her as she turns for it: what she would have to turn for goes past them, and her leaps come down where they were.</summary>
    private bool IsSteady(HuntBlow blow, Hunter who) => Chance(blow, who) >= HuntNumbers.SteadyFrom;

    /// <summary>How likely a blow is to get them, 0 to 1. Whoever runs is somewhere else by the time it falls: some of the way there, there, or past it.</summary>
    private double Chance(HuntBlow blow, Hunter who)
    {
        // Round and round her: whether they run right into it.
        if (IsRunning(who)) return WillGet(blow, who) ? 0.8 : 0;
        var runs = who.Goes.Length() >= HuntNumbers.SteadyBelow;
        if (!Can(blow, who)) return 0;
        if (blow == HuntBlow.Spit) return 1;
        if (blow == HuntBlow.Leap || Math.Abs(HuntStroke.Turn(blow, Local(who.Now.At))) > HuntNumbers.AsideOn || !IsSure(blow, who)) return 0;
        if (!runs) return 1;
        if (blow is HuntBlow.Rains or HuntBlow.Line) return 0.4;
        var stroke = Stroke(blow);
        var falls = stroke.Warns + stroke.Comes;
        return (Then(0.6 * falls) + Then(falls) + Then(falls + 0.7 * stroke.Falls)) / 3;

        double Then(double seconds) => HuntStroke.Gets(blow, Local(Later(who, seconds))) ? 1 : 0;
    }

    private bool IsForgotten(Hunter who) => _senses.TryGetValue(who.Now.Entity, out var knows) && (knows.Spared >= (_rages ? HuntRage.SparedFor : HuntNumbers.SparedFor) || !_rages && IsMissed(who));

    /// <summary>She has meant them, more than once maybe, and nothing has hit them for long: whoever goes along with her behind her hips.</summary>
    private bool IsMissed(Hunter who) => _senses.TryGetValue(who.Now.Entity, out var knows) && Unhurt(who) >= HuntNumbers.UnhurtFor && knows.Spared >= HuntNumbers.UnhurtRests && DragonPrey.Flat(Local(who.Now.At)) <= HuntNumbers.SparedWithin;

    /// <summary>Whoever stands at her and has been left alone for a while comes next.</summary>
    private bool Remembers()
    {
        if (Stage != HuntStage.Loose) return false;
        if (_rages) return RemembersAll();
        foreach (var hunter in Counted().Where(IsForgotten).OrderByDescending(h => _senses[h.Now.Entity].Unhurt).ToList())
        {
            if ((IsMissed(hunter) ? Surest(hunter) : Anything(hunter)) is not (var blow and not HuntBlow.None)) continue;
            Halts();
            Begins(blow, hunter.Now.Entity);
            return true;
        }
        return false;
    }

    /// <summary>How long she has been turning to somebody who waits.</summary>
    private double _seesTo;

    /// <summary>Whoever keeps out of the way or stays up in the air has had nothing for long: something of hers gets there too, or she turns to them for it.</summary>
    private bool SeesTo(double seconds)
    {
        if (Stage != HuntStage.Loose || _within) return false;
        var waiting = Counted().Where(h => h.Waits >= HuntNumbers.WaitsMost).OrderByDescending(h => h.Waits).ToList();
        foreach (var hunter in waiting)
        {
            if (Anything(hunter) is not (var blow and not HuntBlow.None)) continue;
            Halts();
            Begins(blow, hunter.Now.Entity);
            return true;
        }
        // Before her a gob gets to them; if it doesn't even then, or she has turned for long enough, her plan goes on.
        if (waiting.Find(h => HuntStroke.Reaches(HuntBlow.Rains, Local(h.Now.At))) is not { } first || (_seesTo += seconds) > HuntNumbers.TurnsForThem) return false;
        var side = HuntStroke.Side(Local(first.Now.At));
        if (_wheeled || Math.Abs(side) <= HuntNumbers.WheelsFor) (_turns, _way!.Wanted) = (true, _way.Yaw + side);
        else Moves(side < 0 ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
        return true;
    }

    /// <summary>Something of hers is for them.</summary>
    private void Means(Hunter hunter)
    {
        hunter.Waits = 0;
        if (_senses.TryGetValue(hunter.Now.Entity, out var knows)) knows.Spared = 0;
    }

    private void HasHit(EntityId who)
    {
        if (_senses.TryGetValue(who, out var knows)) knows.Unhurt = 0;
    }

    /// <summary>What somebody does calls for it, and she does it, whatever her feet are at.</summary>
    private bool Answers()
    {
        if (_ready < HuntNumbers.RestAnswer || WheelsToFlyer) return false;
        if (TurnsToFlyer()) return true;
        if (Answer() is not { } answer) return false;
        _answered++;
        Halts();
        Begins(answer.Blow, answer.Who.Now.Entity);
        return true;
    }

    /// <summary>The next blow of her plan, if it gets there now, to the one side or the other.</summary>
    private bool Plans(out HuntWhom whom)
    {
        if (_planOf != Part || _plan.Count == 0) Piece();
        (var next, whom) = _plan.Peek();
        if (Goal(whom) is not { } goal) return false;
        // A bite is any of the three, or a claw: the one she hasn't given for longest.
        foreach (var side in next == HuntBlow.Bite ? s_bites.OrderBy(b => _given.GetValueOrDefault(b, double.MinValue)) : (IEnumerable<HuntBlow>)[next, Mirrored(next)])
        {
            // Twice in a row where her plan says so.
            if (!Rested(side) && !(_within && IsLast(side)) || !Can(side, goal) || !IsSure(side, goal)) continue;
            Done();
            Halts();
            Begins(side, goal.Now.Entity);
            return true;
        }
        return false;
    }

    /// <summary>Anything at anybody, the nearest first.</summary>
    private bool Whoever()
    {
        if (Anybody() is not var (blow, hunter)) return false;
        Halts();
        Begins(blow, hunter.Now.Entity);
        return true;
    }

    private (HuntBlow Blow, Hunter Who)? Anybody()
    {
        foreach (var hunter in Counted().OrderBy(h => DragonPrey.Flat(Local(h.Now.At))).ToList())
            if (Anything(hunter) is var blow && blow != HuntBlow.None) return (blow, hunter);
        return null;
    }

    /// <summary>That one is behind her, given or not.</summary>
    private void Done()
    {
        _plan.Dequeue();
        (_goal, _trying, _answered, _within) = (EntityId.None, 0, 0, _plan.Count > 0);
        // In the middle of a piece one follows the other at once; after it come quick ones.
        if (_plan.Count == 0) _fills = _dice.Whole(HuntNumbers.FillsLeast, HuntNumbers.FillsMost);
    }

    /// <summary>The next piece of the plan for this part of the fight.</summary>
    private void Piece()
    {
        if (_planOf != Part) (_planOf, _piece) = (Part, 0);
        _plan.Clear();
        (_goal, _trying, _within) = (EntityId.None, 0, false);
        var plan = s_plans[_planOf];
        foreach (var one in plan[_piece % plan.Length]) _plan.Enqueue(one);
        _piece++;
    }

    private static bool IsBeside(Vector3 off) => DragonPrey.Flat(off) < HuntNumbers.BesideWithin && Math.Abs(HuntStroke.Side(off)) > HuntNumbers.BesideFrom;

    /// <summary>She turns to somebody, step by step, and not for every metre they move.</summary>
    private void Faces(Hunter who)
    {
        var (way, side) = (_way!, HuntStroke.Side(Local(who.Now.At)));
        if (Stage == HuntStage.Fights) return;
        // Her tail still lies beside her.
        if (_clock < _still) return;
        // After whom she gets from where she stands she does not turn.
        if (Stage == HuntStage.Loose && s_quick.Any(b => Rested(b) && HuntStroke.Reaches(b, Local(who.Now.At))))
        {
            way.Wanted = null;
            return;
        }
        if (Stage == HuntStage.Loose && Math.Abs(side) > HuntNumbers.WheelsFor && _rest < 0.5 && _ready >= 0)
        {
            // Whoever is in reach gets it first: she turns her back on nobody she can hit.
            if (Anybody() is var (blow, there))
            {
                if (_rest <= 0) Begins(blow, there.Now.Entity);
                return;
            }
            // Once between two blows; after that she goes on in a bend, if there is room for it.
            Moves(_wheeled && CanWalk(HuntNumbers.WalkLeast) ? HuntMove.WalksIn : side < 0 ? HuntMove.WheelsLeft : HuntMove.WheelsRight);
            return;
        }
        _turns = Math.Abs(side) > (_turns ? HuntNumbers.TurnsTo : HuntNumbers.TurnsFor);
        way.Wanted = _turns ? way.Yaw + side : null;
    }

    /// <summary>The quick ones that get there now.</summary>
    private HuntBlow[] Quick(Hunter who)
    {
        HuntBlow[] may = [.. s_quick.Where(b => Gets(b, who) && IsSure(b, who)), .. IsPastHerJaws(Local(who.Now.At)) && Gets(HuntBlow.Spit, who) ? (HuntBlow[])[HuntBlow.Spit] : []];
        return may.Length > 1 ? [.. may.Where(b => !IsLast(b))] : may;
    }

    /// <summary>It gets there as she stands, still does where they will be as it falls, and hasn't just missed them. Whoever goes along with her is past what she has to turn for. A gob and a leap go to where they are.</summary>
    private bool IsSure(HuntBlow blow, Hunter who) => blow is HuntBlow.Spit or HuntBlow.Rains or HuntBlow.Leap || !HasMissed(blow, who) && Math.Abs(HuntStroke.Turn(blow, Local(who.Now.At))) <= (HuntStroke.Follows(blow) || blow is HuntBlow.Bite or HuntBlow.Snaps or HuntBlow.SnapUp or HuntBlow.Lunge or HuntBlow.Line ? HuntNumbers.StraightOn : HuntNumbers.AsideOn)
        && HuntStroke.GetsAlong(blow, Local(who.Now.At)) && HuntStroke.Gets(blow, Local(Later(who, Math.Min(Stroke(blow).Sign + Stroke(blow).Warns, HuntNumbers.SeesAhead))));

    /// <summary>Whatever gets there: another one than the last if there is any.</summary>
    private HuntBlow Anything(Hunter who)
    {
        // One to her side that would have to turn first goes past them.
        var may = All.Where(b => Can(b, who) && (!HuntStroke.IsAside(b) || IsSure(b, who))).ToList();
        foreach (var of in (Func<HuntBlow, bool>[])[b => Rested(b) && !IsLast(b) && IsSure(b, who), b => Rested(b) && !IsLast(b), Rested])
            if (may.Where(of).ToArray() is { Length: > 0 } some) return Seldom(some);
        return HuntBlow.None;
    }

    /// <summary>For whoever everything has missed: what goes all around her or through all that is behind her, and only then whatever gets there.</summary>
    private HuntBlow Surest(Hunter who) => Round(who) is var blow && blow != HuntBlow.None ? blow : Anything(who);
    private HuntBlow Round(Hunter who) => s_round.Where(b => Gets(b, who) && !IsLast(b) && IsSure(b, who)).ToArray() is { Length: > 0 } some ? Seldom(some) : HuntBlow.None;

    /// <summary>One of the two she hasn't given for longest: so all of hers are seen.</summary>
    private HuntBlow Seldom(HuntBlow[] of)
    {
        var old = of.Select(b => (Blow: b, At: _given.GetValueOrDefault(b, double.MinValue), By: _dice.Whole(0, 1000))).OrderBy(b => b.At).ThenBy(b => b.By).Take(2).ToArray();
        return old[_dice.Whole(0, old.Length - 1)].Blow;
    }

    /// <summary>The longer it takes the angrier she gets.</summary>
    private void Angers()
    {
        if (_angry >= HuntNumbers.AngerMost || _loose < (_angry + 1) * HuntNumbers.AngerEvery) return;
        _angry++;
        _host.Does(new(DragonDoes.Enrages, DragonPhase.Now, _way!.Feet, Ahead, 12, Part == 2 ? 1 : 0.5f));
        _host.Say($"she gets angrier, {_angry} of {HuntNumbers.AngerMost}");
    }

    /// <summary>Nothing of her rage stays on her when she leaves or belongs to somebody.</summary>
    private void Cools()
    {
        if (!_rages) return;
        BreaksOffStalk();
        (_rages, _hastes, _roarsFor) = (false, false, -1);
        _host.Does(new(DragonDoes.Cools, DragonPhase.Now, _way is { } way ? way.Feet : new(0, _ground, 0)));
    }

    private double Rest => _within ? HuntNumbers.RestAnswer : double.Lerp(HuntNumbers.RestLeast, HuntNumbers.RestMost, Math.Clamp((_steed.Health - HuntNumbers.WeakAt) / (1 - HuntNumbers.WeakAt), 0, 1)) * (1 - HuntNumbers.AngerRests * _angry);

    // -------------------------------------------------------------------------------------------------- how it lands

    /// <param name="off">Where they are in her axes as the blow is reckoned in them; <paramref name="yaw"/>: how those lie.</param>
    private void Hurts(Hunter hunter, HuntBlow blow, Vector3 off, float yaw, double part = 1, HuntThrow? throws = null)
    {
        // Whoever rolls through it is through.
        if (hunter.Now.Rolls && _host.Rules.ThroughRoll <= 0) return;
        var stroke = HuntStroke.Of(blow);
        var how = throws ?? HuntStroke.ThrowAt(blow, off);
        var way = Vector3.Transform(HuntStroke.Thrown(blow, off), HuntWay.Level(yaw));
        Lands(new(hunter.Now.Entity, blow, stroke.Takes * HuntStroke.Part(blow, off) * part) { Throws = how, Way = way, Blocks = stroke.Blocks, Burns = HuntStroke.IsFire(blow), From = _way!.Feet });
    }

    /// <summary>When whoever she threw stands on their feet again.</summary>
    private readonly Dictionary<EntityId, double> _stands = [];
    private bool Lies(EntityId who) => _stands.GetValueOrDefault(who, double.MinValue) > _clock;

    /// <summary>What got somebody within the last second: when, what it would have taken by itself, and what it did take.</summary>
    private readonly Dictionary<EntityId, List<(double At, double Share, double Took)>> _got = [];
    /// <summary>When the last of her quick ones got somebody.</summary>
    private readonly Dictionary<EntityId, double> _light = [];
    /// <summary>Until then nothing but fire that burns on hurts anybody: the server stood still.</summary>
    private double _harmless = double.MinValue;

    internal void Lands(in HuntHit hit)
    {
        // She is beaten: only her own body, that is already coming down on them, still does them any harm. And once she lies there nothing does.
        if (Stage is HuntStage.Dazed or HuntStage.Finishes || _beaten && hit.Blow is not (HuntBlow.Bombs or HuntBlow.Leap)) return;
        if (Sheltered || !hit.Lingers && _clock < _harmless || _hunters.TryGetValue(hit.Who, out var meets) && _clock < meets.SparedTill) return;
        var down = Lies(hit.Who);
        // One blow at a time: in the air and on their back only fire gets at them, and once they stand they have a moment to get away before anything throws them again.
        if (down && !hit.Lingers) return;
        // Two at the same moment are one: a rock that comes with a bite doesn't kill whoever could get out of the way of only one of them.
        // Each looks back over its own second: counted from the first of them, a rock right after that second came whole on top of the blow before it.
        if (!_got.TryGetValue(hit.Who, out var before)) _got[hit.Who] = before = [];
        before.RemoveAll(b => _clock - b.At >= HuntNumbers.OneBlow);
        var had = hit.Lingers ? (Share: 0, Took: 0) : (Share: before.Select(static b => b.Share).DefaultIfEmpty().Max(), Took: before.Sum(static b => b.Took));
        // Her bite in the rage takes as much as it does, however angry she is, and all that came with it is in that: whoever was whole, in the best armor, lives through it.
        var bites = HuntStroke.IsRage(hit.Blow);
        // Nor do her dive and what falls out of the sky take more than they say.
        var angers = !bites && (hit.Blow != HuntBlow.Meteors || hit.Lingers) && !(hit.Blow == HuntBlow.Bombs && _plunges);
        // And whatever her anger adds nothing to counts what it did add to the blow before.
        var gunner = HasThrowers && At(hit.Who) is not null;
        var fire = hit.Lingers || hit.Blow is HuntBlow.Rains or HuntBlow.Spit or HuntBlow.Line;
        var strength = gunner && fire ? hit.Share * 0.5 : hit.Share;
        var share = strength - (angers ? had.Share : Math.Max(had.Share, had.Took));
        var lands = hit with { Share = share * (angers ? 1 + HuntNumbers.AngerTakes * _angry : 1) * (down && !IsAlone(hit.Who) ? HuntNumbers.WhileDown : 1) };
        if (lands.Share <= 0) return;
        if (HuntStroke.IsLight(hit.Blow) || hit.Throws == HuntThrow.Nudges)
        {
            // However angry she is; and two of them in a row never take the last third of somebody.
            lands = lands with { Share = Math.Min(lands.Share, _light.TryGetValue(hit.Who, out var one) && _clock - one < HuntNumbers.LightIn ? HuntNumbers.LightAgain : HuntNumbers.LightTakes) };
            _light[hit.Who] = _clock;
        }
        if (!hit.Lingers) before.Add((_clock, strength, lands.Share));
        if (gunner)
        {
            // The live damage handler also detaches before a shove. Suppress the reaction itself.
            if (!hit.Lingers && (hit.Blow is HuntBlow.Fire or HuntBlow.Lunge or HuntBlow.Rams || HuntStroke.IsSlam(hit.Blow) || hit.Blow == HuntBlow.Gust && _up == HuntUp.Charges))
                LeavesThrower(hit.Who, $"thrown off it by {hit.Blow}");
            else lands = lands with { Throws = HuntThrow.None };
        }
        var intended = lands.Way;
        if (lands.Throws is HuntThrow.Near or HuntThrow.Far && (meets ?? _mounts.GetValueOrDefault(hit.Who)) is { } target && Flies(target.Now.At, lands.Throws, intended, target.Now.Yaw) is var (throws, goes))
            lands = lands with { Throws = throws, Way = goes };
        if (Knocks(lands)) return;
        // For the log of the last act: one that struck together with a blow of hers that took more is no hit of its own.
        if (hit is { Blow: HuntBlow.Meteors, Lingers: false }) _rain.Hits++;
        if (meets is not null) lands = lands with { Throws = Drops(meets.Now, lands.Throws) };
        if (_stands.GetValueOrDefault(hit.Who, double.MinValue) + HuntThrows.Free > _clock && lands.Throws > HuntThrow.Shoves) lands = lands with { Throws = HuntThrow.Shoves };
        var guarded = HuntHarm.Behind(lands.Throws);
        // It lies nearer than the place that was looked at for the throw, and there may be something else.
        lands = lands with { Guarded = guarded == HuntThrow.Near && meets is not null && Flies(meets.Now.At, guarded, intended, meets.Now.Yaw) is var (less, aside) ? (less == HuntThrow.Down ? HuntThrow.Shoves : less, aside) : (guarded, lands.Way) };
        var (whom, up) = (hit.Who, HuntThrows.Up(lands.Throws));
        if (up > 0) _stands[whom] = _clock + up;
        if (up > 0 && meets is not null) meets.WasNear = DragonPrey.Flat(Local(meets.Now.At)) < HuntStroke.FanFrom + 2;
        var mount = Under(whom);
        SparesToo(mount, whom);
        // Only the game knows whether a guard held (they may look the other way, or have no strength left), and whether a saddle let go of them: until its word comes they count as thrown.
        _host.Lands(lands, became =>
        {
            if (up <= 0) return;
            if (HuntThrows.Up(became) is > 0 and var lies) _stands[whom] = _clock + lies;
            else _stands.Remove(whom);
            SparesToo(mount, whom);
        }, (at, how, looks) => Flies(at, how, intended, looks));
        if (!hit.Lingers && _hunters.TryGetValue(hit.Who, out var got)) Means(got);
        if (!hit.Lingers) HasHit(hit.Who);
        // What only burns on is no blow.
        if (!hit.Lingers) _host.Landed(lands, HuntStroke.Seen(hit.Blow).What);
    }

    /// <summary>Where a throw takes them: never into deadly Shroud, off a cliff or through something that stands there. Then less far, a little aside, or they go down where they are.</summary>
    internal (HuntThrow How, Vector3 Way) Flies(Vector3 at, HuntThrow how, Vector3 way, float? looks = null)
    {
        if (how is not (HuntThrow.Near or HuntThrow.Far) || _floor is not { } floor) return (how, way);
        // Nobody knows what is there.
        if (!floor.Known || looks is { } known && !float.IsFinite(known)) return (HuntThrow.Down, way);
        var wanted = HuntWay.YawOf(way);
        if (looks is { } facing)
        {
            // Only the eight ways round from how their body stands can actually be played: check those, closest first, no farther aside than 70 degrees.
            var step = 360f / HuntThrows.Ways;
            Span<(float Yaw, float Off)> ways = stackalloc (float, float)[HuntThrows.Ways];
            var count = 0;
            for (var i = 0; i < HuntThrows.Ways; i++)
            {
                var yaw = facing + i * step;
                var off = HuntWay.Off(wanted, yaw);
                if (MathF.Abs(off) <= 70.01f) ways[count++] = (yaw, off);
            }
            ways[..count].Sort(static (a, b) =>
            {
                var by = MathF.Abs(a.Off).CompareTo(MathF.Abs(b.Off));
                return by != 0 ? by : b.Off.CompareTo(a.Off);
            });
            foreach (var strong in how == HuntThrow.Far ? (HuntThrow[])[HuntThrow.Far, HuntThrow.Near] : [HuntThrow.Near])
                for (var i = 0; i < count; i++)
                {
                    var goes = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(ways[i].Yaw));
                    if (CanFly(goes, strong)) return (strong, goes);
                }
            return (HuntThrow.Down, way);
        }
        foreach (var strong in how == HuntThrow.Far ? (HuntThrow[])[HuntThrow.Far, HuntThrow.Near] : [HuntThrow.Near])
            foreach (var turn in (int[])[0, 35, -35, 70, -70])
            {
                var goes = Vector3.Transform(way, HuntWay.Level(turn));
                if (CanFly(goes, strong)) return (strong, goes);
            }
        return (HuntThrow.Down, way);

        bool CanFly(Vector3 goes, HuntThrow strong)
        {
            var (far, high) = strong == HuntThrow.Far ? (HuntThrows.Far, HuntThrows.FarUp) : (HuntThrows.Near, HuntThrows.NearUp);
            var to = at + goes * far;
            // A little farther than they should come, too: they slide on, and there may be an edge.
            if (Bears(to, high) is not { } ground || Bears(to + 2.5f * goes, high) is null) return false;
            if (!floor.IsDeadly(at))
                for (var on = HuntFloor.Every; on < far; on += HuntFloor.Every)
                    if (floor.IsDeadly(at + goes * on)) return false;
            return _host.Clear(at + 1.5f * Vector3.UnitY, to with { Y = ground + 1.5f }) != false;
        }

        float? Bears(Vector3 to, float high) => floor.Lives(to) is { } ground && ground - at.Y is var up && up < HuntNumbers.ThrownUp && high - up <= HuntThrows.FallsFree ? ground : null;
    }

    // ------------------------------------------------------------------------------------------- what burns on

    /// <summary>From when on burning ground hurts somebody again: however many patches lie one over the other, it is one fire.</summary>
    private readonly Dictionary<EntityId, double> _burnt = [];

    private void Scalds(EntityId who, HuntBlow by, Vector3 from)
    {
        if (_burnt.GetValueOrDefault(who, double.MinValue) > _clock) return;
        // Two patches are never lit in the same step: a step more or less doesn't matter.
        _burnt[who] = _clock + HuntNumbers.PoolEvery - _passes;
        Lands(new(who, by, HuntNumbers.PoolTakes) { Burns = true, From = from, Lingers = true });
    }

    /// <summary>From now on the ground burns under whoever stands so near that place, for so many seconds.</summary>
    internal void Kindles(Vector3 at, double seconds, float wide, HuntBlow by) => _pools.Add(new() { At = at, Left = seconds, Next = HuntNumbers.PoolEvery, Wide = wide, By = by });

    /// <summary>The pools of fire on the ground just now: for tests.</summary>
    internal IEnumerable<Vector3> PoolsAt => _pools.Select(p => p.At);

    /// <summary>What has come down burns on.</summary>
    private void Pools(double seconds)
    {
        for (var i = _pools.Count - 1; i >= 0; i--)
        {
            var pool = _pools[i];
            if ((pool.Next -= seconds) <= 0)
            {
                pool.Next += HuntNumbers.PoolEvery;
                foreach (var hunter in Reached)
                    if (May(hunter.Now) && Math.Abs(hunter.Now.At.Y - pool.At.Y) <= HuntNumbers.PoolHigh && DragonPrey.Flat(hunter.Now.At - pool.At) <= pool.Wide)
                        Scalds(hunter.Now.Entity, pool.By, pool.At);
            }
            if ((pool.Left -= seconds) <= 0) _pools.RemoveAt(i);
        }
    }
}
