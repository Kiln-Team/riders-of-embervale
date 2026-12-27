// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal partial interface IHuntHost
{
    /// <summary>That place, metres from the bait, is in a base or no farther from one than so.</summary>
    bool NearBase(Vector3 at, float within) => false;
}

/// <summary>
/// The last act of a fight. The sky turns red as she charges herself up for her only dive; from her blow on meteors come out of it, anywhere round her and at them, until she is beaten. Whatever ends the fight ends all of it at
/// once. It stands for itself: she fights on as she does without it.
/// </summary>
internal sealed partial class HuntMind
{
    /// <summary>On their way down: where each strikes, all of its way there, and in how many seconds.</summary>
    private readonly List<(Vector3 At, Vector3 Way, double In)> _meteors = [];
    /// <summary>Where each of them has been standing, since when, and when a meteor was last meant for them; and since when they are up on something, more than any time: they aren't.</summary>
    private readonly Dictionary<EntityId, (Vector3 At, double Since, double Meant, double Up)> _spots = [];
    /// <summary>Dice of its own: what she does herself is the same with it and without it.</summary>
    private WildDice _heavens;
    private bool _red;
    /// <summary>The way all of them go, over the ground; and the place the sky is red over, the same in every word about it, however deep the ground there is dug meanwhile.</summary>
    private Vector3 _slant, _skyOver;
    /// <summary>Until the sky is said again; and seconds since her blow, less than 0: she hasn't struck yet.</summary>
    private double _skyAgain, _sinceBlow;
    /// <summary>When the sky began to turn (<see cref="_clock"/>).</summary>
    private double _redFrom;
    /// <summary>In how many seconds the next one is seen, and for how long.</summary>
    private double _meteorIn, _meteorTakes;
    /// <summary>Which shower this is, from 0 on, and whether it is over and the next hasn't begun.</summary>
    private int _shower;
    private bool _calm;
    private int _pits;
    /// <summary>The how manyth of so many the next one is, and which of them is for somebody.</summary>
    private int _which, _whichMeant;
    /// <summary>For the log: how many were seen coming, how many of them for somebody, how many hits they were, how near the nearest struck to one of them; and how many had to look for another place, for the first was over an edge.</summary>
    private (int All, int Meant, int Hits, float Nearest, int Moved) _rain;

    /// <summary>The sky over the fight is red.</summary>
    internal bool IsRed => _red;
    /// <summary>None comes out of it now: the next shower hasn't begun.</summary>
    internal bool IsCalm => _red && _calm;
    /// <summary>She has been up for the last time: from there on it goes to the end. (An order of an admin's brings a dive at any time.)</summary>
    private bool IsLastAct => _ups >= HuntNumbers.UpAt.Length;

    partial void FinaleNears(double seconds) => Reddens();

    partial void FinaleStrikes(Vector3 at, bool dug) => Breaks();

    /// <summary>The sky begins to turn.</summary>
    private void Reddens()
    {
        if (_red || _beaten) return;
        (_red, _redFrom, _sinceBlow, _shower, _calm, _pits, _which, _rain) = (true, _clock, -1, 0, false, 0, 0, (0, 0, 0, float.PositiveInfinity, 0));
        _slant = Vector3.Transform(Vector3.UnitZ, HuntWay.Level((float)_heavens.Between(0, 360)));
        _skyOver = OnGround(_floor?.Middle ?? default);
        _spots.Clear();
        _host.Say("the last act: the sky turns red");
        SkyIs(DragonPhase.Sign, HuntFinale.SkyIn);
    }

    /// <summary>She has struck, or is down without that: all of the sky burns, and the first one comes soon.</summary>
    private void Breaks()
    {
        if (_beaten) return;
        Reddens();
        var first = Math.Max(HuntFinale.First, HuntFinale.SkyIn * HuntFinale.RedBefore - (_clock - _redFrom));
        (_sinceBlow, _meteorIn, _meteorTakes) = (0, first, _heavens.Between(HuntFinale.Falls.From, HuntFinale.Falls.To));
        SkyIs(DragonPhase.Sign, 0);
    }

    private void SkyIs(DragonPhase phase, double seconds)
    {
        _skyAgain = HuntFinale.SkyAgain;
        _host.Does(new(DragonDoes.RedSky, phase, _skyOver, _slant, HuntFinale.SkyReach, _sinceBlow < 0 ? HuntFinale.SkyAtFirst : 1, (float)seconds));
    }

    /// <summary>Nothing of it is left: what is still in the air is gone, and the sky clears.</summary>
    private void FinaleEnds()
    {
        if (!_red) return;
        foreach (var (at, way, _) in _meteors) _host.Does(new(DragonDoes.Meteor, DragonPhase.Over, at, way, HuntFinale.Rim));
        _meteors.Clear();
        SkyIs(DragonPhase.Over, HuntFinale.SkyOut);
        _red = false;
        var near = float.IsFinite(_rain.Nearest) ? FormattableString.Invariant($"the nearest struck {_rain.Nearest:0.0} m from somebody") : "none struck near anybody";
        _host.Say(FormattableString.Invariant($"the last act is over, {Math.Max(_sinceBlow, 0):0} s after her blow: {_rain.All} meteors, {_rain.Meant} of them for somebody; {near}, {_rain.Hits} hits; {_rain.Moved} were looked another place for, over an edge nobody sees them"));
    }

    /// <summary>One step of it.</summary>
    private void Finale(double seconds)
    {
        // It turns while she charges herself up. Has she come to it without that, then now.
        if (IsLastAct && !_beaten && Stage == HuntStage.Loose) Reddens();
        if (!_red) return;
        if (_beaten || !IsLastAct && _sinceBlow >= HuntFinale.Clears + HuntFinale.Heavy)
        {
            FinaleEnds();
            return;
        }
        if (_sinceBlow < 0 && Stage == HuntStage.Loose) Breaks();
        else if ((_skyAgain -= seconds) <= 0) SkyIs(DragonPhase.Sign, 0);
        Stays(seconds);
        for (var i = _meteors.Count - 1; i >= 0; i--)
        {
            var one = _meteors[i];
            if ((one.In -= seconds) > 0)
            {
                _meteors[i] = one;
                continue;
            }
            _meteors.RemoveAt(i);
            MeteorStrikes(one.At, one.Way);
        }
        if (_sinceBlow < 0) return;
        _sinceBlow += seconds;
        var into = Showers();
        // Some of them look at her through a camera that isn't theirs; and where nobody is, none comes.
        if ((_meteorIn -= seconds) > 0 || _calm || Sheltered || _alone > 0) return;
        if (MeteorTo(_meteorTakes) is { } to) MeteorComes(to, _meteorTakes);
        var (from, until) = into < HuntFinale.Heavy ? HuntFinale.Heavily : HuntFinale.Later;
        var (every, takes) = (_heavens.Between(from, until) / (More() * Math.Min(Math.Pow(HuntFinale.Thicker, _shower), HuntFinale.Thickest)), _heavens.Between(HuntFinale.Falls.From, HuntFinale.Falls.To));
        // It is their blows that are so far apart, not when one first sees them.
        (_meteorIn, _meteorTakes) = (Math.Max(every + _meteorTakes - takes, 0), takes);
    }

    /// <summary>Which shower this is and whether it is over; how many seconds into it, or into the calm after it.</summary>
    private double Showers()
    {
        var since = _sinceBlow - HuntFinale.Clears;
        var (which, calm) = (Math.Max((int)(since / (HuntFinale.Shower + HuntFinale.Calm)), 0), since % (HuntFinale.Shower + HuntFinale.Calm) >= HuntFinale.Shower);
        if (which != _shower || calm != _calm)
        {
            (_shower, _calm) = (which, calm);
            _host.Say($"the last act: {(calm ? $"shower {which + 1} is over" : $"shower {which + 1} begins")}, {_rain.All} meteors so far");
            // Now they have only her: she goes after one of them as soon as she can.
            if (calm) _hungryFrom = Math.Min(_hungryFrom, _clock);
        }
        return since - which * (HuntFinale.Shower + HuntFinale.Calm);
    }

    /// <summary>So many times as often as for one alone.</summary>
    private double More() => 1 + HuntFinale.ForFour * (Math.Clamp(_hunters.Values.Count(h => May(h.Now) && IsUnderIt(h.Now.At)), 1, 4) - 1) / 3;

    /// <summary>They are in the fight: near her, or anywhere in the clearing, wherever she is in it.</summary>
    private bool IsUnderIt(Vector3 at) => Math.Min(DragonPrey.Flat(at - _way!.Feet), DragonPrey.Flat(at - _skyOver)) <= HuntFinale.Around + HuntFinale.Rim;

    private void Stays(double seconds)
    {
        foreach (var (who, hunter) in _hunters)
        {
            if (!_spots.TryGetValue(who, out var spot)) _spots[who] = spot = (hunter.Now.At, _clock, double.MinValue, double.MaxValue);
            // In a jump or a fall one is up there too, for a moment.
            var up = !IsOnTop(hunter) ? double.MaxValue : Math.Min(spot.Up, _clock);
            if (up != spot.Up) _spots[who] = spot = spot with { Up = up };
            // Being thrown is no going away. How long they lie there isn't held against them.
            if (Lies(who)) _spots[who] = spot with { At = hunter.Now.At, Since = spot.Since + seconds };
            else if (!May(hunter.Now) || DragonPrey.Flat(hunter.Now.At - spot.At) > HuntFinale.Stands) _spots[who] = spot with { At = hunter.Now.At, Since = _clock };
        }
    }

    /// <summary>They stand on a rock, a wall or a roof, or swim over deep ground: what strikes the ground under them may not reach them. On the back of their own dragon they stand on nothing: a sign would hang in the air there.</summary>
    private bool IsOnTop(Hunter who) => who.Now is { Flies: false, OnDragon: false } && who.Now.At.Y - OnGround(who.Now.At).Y > HuntNumbers.PoolHigh;

    /// <summary>From now on one sees where it strikes.</summary>
    private void MeteorComes(Vector3 to, double takes)
    {
        var steep = (float)_heavens.Between(HuntFinale.Steep.From, HuntFinale.Steep.To) * MathF.PI / 180;
        var goes = Vector3.Transform(_slant, HuntWay.Level((float)_heavens.Between(-HuntFinale.Aside, HuntFinale.Aside))) * MathF.Cos(steep) - Vector3.UnitY * MathF.Sin(steep);
        var way = goes * (float)_heavens.Between(HuntFinale.High / MathF.Sin(steep), HuntFinale.Longest);
        _meteors.Add((to, way, takes));
        _rain.All++;
        _host.Does(new(DragonDoes.Meteor, DragonPhase.Sign, to, way, HuntFinale.Rim, Seconds: (float)takes));
    }

    // ------------------------------------------------------------------------------------------------------------- where

    /// <summary>Where the next one strikes in so many seconds. Null: there is no place for it now that leaves everybody a way out.</summary>
    private Vector3? MeteorTo(double takes)
    {
        // One of three, by lot which; and whoever stands about is meant out of turn.
        if (_which == 0) _whichMeant = _heavens.Whole(0, HuntFinale.OneOf - 1);
        var meant = Standing(takes) ?? (_which == _whichMeant ? InTurn(takes) : null);
        _which = (_which + 1) % HuntFinale.OneOf;
        // Up on a rock, a wall or a roof nobody shall be safe from it: theirs strikes what they stand on, right where they stand, for a step beside them there may be nothing but air. One jump gets them out of it.
        var up = meant is not null && _clock - _spots[meant.Now.Entity].Up >= HuntFinale.UpFor;
        // Beside a chest or an altar nobody shall be safe either: theirs strikes so far from them that it stays whole and the edge still gets them.
        var aside = false;
        var moved = false;
        for (var tries = 0; tries < 12; tries++)
        {
            Vector3 to;
            // As often close to them as at the edge of it; the others as many on each square metre near the middle as far out.
            if (meant is not null && tries < 8) to = aside ? Off(meant.Now.At, float.Lerp(HuntFinale.FromPrecious, HuntFinale.Rim - 0.25f, (float)_heavens.Share())) : up ? meant.Now.At : Off(Will(meant, takes), HuntFinale.Beside * Nearer(meant) * (float)_heavens.Share());
            else to = Off(_way!.Feet, HuntFinale.Around * MathF.Sqrt((float)_heavens.Share()));
            if (GroundAt(to) is not { } ground) continue;
            if (IsOverAnEdge(_scars?.First(to) ?? ground))
            {
                moved = true;
                continue;
            }
            to.Y = up && !aside && tries < 8 ? meant!.Now.At.Y : ground;
            if (!IsPlace(to, takes)) continue;
            // The world is asked last: that takes longest.
            if (_host.Earth?.Precious(to, HuntFinale.FromPrecious) == true)
            {
                aside = true;
                continue;
            }
            if (meant is not null && tries < 8)
            {
                _spots[meant.Now.Entity] = _spots[meant.Now.Entity] with { Meant = _clock };
                _rain.Meant++;
            }
            if (moved) _rain.Moved++;
            return to;
        }
        return null;

        Vector3 Off(Vector3 at, float far) => at + Vector3.Transform(Vector3.UnitZ * far, HuntWay.Level((float)_heavens.Between(0, 360)));
    }

    /// <summary>The ground there lies so much lower or higher than all of the fight that nobody sees what strikes it.</summary>
    /// <param name="ground">As it was before anything was dug: her crater is no cliff.</param>
    private bool IsOverAnEdge(float ground)
    {
        return Far(_skyOver.Y) && Far(Undug(_way!.Feet).Y) && _hunters.Values.All(h => !May(h.Now) || h.Now.Flies || !IsUnderIt(h.Now.At) || Far(OnGround(h.Now.At).Y));

        bool Far(float level) => Math.Abs(ground - level) > HuntFinale.Beyond;
    }

    /// <summary>Ahead of where they run.</summary>
    private static Vector3 Will(Hunter who, double takes) => who.Now.At + who.Goes * (float)takes;

    /// <summary>One can be meant for them: on the ground, and by the time it strikes they have stood for a while.</summary>
    private bool MayBeMeant(Hunter who, double takes) => May(who.Now) && !who.Now.Flies && IsUnderIt(who.Now.At) && StandsFree(who.Now.Entity) <= _clock + takes - HuntFinale.WalksFor;

    /// <summary>From then on a meteor hurts them again.</summary>
    private double StandsFree(EntityId who) => Math.Max(_stands.GetValueOrDefault(who, double.MinValue) + HuntFinale.Spares, _hunters.TryGetValue(who, out var hunter) ? hunter.SparedTill : double.MinValue);

    /// <summary>Whoever has stood on one spot for longest, if that is too long.</summary>
    private Hunter? Standing(double takes) => _hunters.Values.Where(h => MayBeMeant(h, takes) && _clock - _spots[h.Now.Entity].Since >= HuntFinale.StandsFor && _clock - _spots[h.Now.Entity].Meant >= HuntFinale.StandsAgain)
        .MinBy(h => _spots[h.Now.Entity].Since);

    /// <summary>Whoever none has been meant for for longest.</summary>
    private Hunter? InTurn(double takes) => _hunters.Values.Where(h => MayBeMeant(h, takes)).MinBy(h => _spots[h.Now.Entity].Meant);

    /// <summary>The longer they stay the nearer it comes to them: so much of the most.</summary>
    private float Nearer(Hunter who) => (float)double.Lerp(1, HuntFinale.Nearest, Math.Clamp((_clock - _spots[who.Now.Entity].Since - HuntFinale.StandsFor) / (HuntFinale.StandsLong - HuntFinale.StandsFor), 0, 1));

    private bool IsPlace(Vector3 to, double takes)
    {
        if (IsUnderHer(to) || _host.NearBase(to, HuntFinale.FromBase) || _meteors.Any(m => DragonPrey.Flat(m.At - to) < HuntFinale.Direct)) return false;
        foreach (var hunter in _hunters.Values)
        {
            if (!May(hunter.Now) || hunter.Now.Flies) continue;
            // Whoever lies there or has only just got up can't get away from it yet.
            if (StandsFree(hunter.Now.Entity) > _clock + takes - HuntFinale.WalksFor)
            {
                if (DragonPrey.Flat(hunter.Now.At - to) <= HuntFinale.Rim) return false;
                continue;
            }
            // From where they are, and from where they will be if they don't look up before that. Whoever stands on something walks on up there, or jumps down.
            var (up, later) = (IsOnTop(hunter), hunter.Now.At + hunter.Goes * (float)(takes - HuntFinale.WalksFor));
            if (!GetsOut(up ? hunter.Now.At : OnGround(hunter.Now.At), to, takes, up) || !GetsOut(up ? later : OnGround(later), to, takes, up)) return false;
        }
        return true;
    }

    private bool IsUnderHer(Vector3 at)
    {
        var off = Local(at);
        return new Vector2(off.X, off.Z - Math.Clamp(off.Z, -HuntFinale.Behind, HuntNumbers.HeadAhead)).Length() < HuntFinale.UnderHer;
    }

    /// <summary>Whether somebody there gets out from under it in time, to a place where nothing else comes down at about the same moment and nothing burns.</summary>
    /// <param name="up">They stand on something, that high.</param>
    private bool GetsOut(Vector3 from, Vector3 to, double takes, bool up)
    {
        // It doesn't reach anybody there, wherever they walk.
        if (DragonPrey.Flat(from - to) > HuntFinale.Rim + HuntFinale.Walks || IsSafe(from)) return true;
        // Straight away from it first, and then farther and farther to both sides. What the ground there is like is asked last: that takes longest.
        var away = HuntWay.YawOf(from - to);
        for (var i = 0; i < 16; i++)
        {
            var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(away + (i + 1) / 2 * ((i & 1) == 0 ? 22.5f : -22.5f)));
            var (half, whole) = (from + way * (HuntFinale.Walks / 2), from + way * HuntFinale.Walks);
            if (IsSafe(half) ? IsGround(from, half, up) : IsSafe(whole) && IsGround(from, half, up) && IsGround(from, whole, up)) return true;
        }
        return false;

        bool IsSafe(Vector3 at) => DragonPrey.Flat(at - to) > HuntFinale.Rim
            && !_meteors.Any(m => Math.Abs(m.In - takes) < HuntFinale.WalksFor && DragonPrey.Flat(m.At - at) <= HuntFinale.Rim)
            && !_lumps.Any(l => Math.Abs(l.In - takes) < HuntFinale.WalksFor && DragonPrey.Flat(l.At - at) <= l.What.Wide)
            && !_seams.Any(s => Math.Abs(s.In - takes) < HuntFinale.WalksFor && DragonPrey.Flat(s.At - at) <= HuntNumbers.SeamWide)
            && !_pools.Any(p => p.Left > takes - HuntFinale.WalksFor && DragonPrey.Flat(p.At - at) <= p.Wide);
    }

    /// <summary>Somebody can walk there, as far as anybody knows.</summary>
    private bool IsGround(Vector3 from, Vector3 to, bool up)
    {
        if (IsUnderHer(to) || GroundAt(to) is not { } ground || (up ? ground - from.Y : Math.Abs(ground - from.Y)) > HuntFinale.Climbs) return false;
        // What is no higher than what they stand on is in nobody's way.
        to.Y = up ? Math.Max(from.Y, ground) : ground;
        return _floor is not { } floor || !floor.IsDeadly(to) && !floor.IsShut(to);
    }

    // --------------------------------------------------------------------------------------------------- what it does

    private void MeteorStrikes(Vector3 at, Vector3 way)
    {
        // On water nothing burns on.
        var burns = _host.Earth?.Water(at) != true;
        _host.Does(new(DragonDoes.Meteor, DragonPhase.Now, at, way, HuntFinale.Rim, Seconds: burns ? (float)HuntFinale.BurnsFor : 0));
        if (burns) Kindles(at, HuntFinale.BurnsFor, HuntFinale.Burns, HuntBlow.Meteors);
        if (_pits < HuntFinale.Holes && _steps <= HuntFinale.KeepsUp)
        {
            _pits++;
            Scars(HuntScar.Spit, at, size: HuntFinale.Hole);
        }
        else Scars(HuntScar.Burnt, at, size: HuntFinale.Burnt);
        // From the ground it reaches whoever stands on something there; from the top of something, nobody who has jumped off it.
        var below = at.Y - OnGround(at).Y > HuntNumbers.PoolHigh ? HuntFinale.ReachesDownFromUp : HuntFinale.ReachesDown;
        foreach (var hunter in _hunters.Values)
            if (May(hunter.Now)) _rain.Nearest = Math.Min(_rain.Nearest, (hunter.Now.At - at).Length());
        foreach (var hunter in Reached)
        {
            var off = hunter.Now.At - at;
            if (!May(hunter.Now) || Through(hunter) || _clock < StandsFree(hunter.Now.Entity) || off.Y < -below || off.Y > (hunter.Now.Flies ? HuntFinale.ReachesFlyers : HuntFinale.ReachesUp) || DragonPrey.Flat(off) is var far && far > HuntFinale.Rim) continue;
            var direct = far <= HuntFinale.Direct;
            var (how, goes) = Flies(hunter.Now.At, direct ? HuntThrow.Far : HuntThrow.Down, From(at, off));
            Lands(new(hunter.Now.Entity, HuntBlow.Meteors, direct ? HuntFinale.DirectTakes : HuntFinale.RimTakes) { Throws = how, Way = goes, Blocks = !direct, From = at });
        }
    }
}
