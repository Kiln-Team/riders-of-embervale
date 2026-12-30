// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Where a hunt is.</summary>
internal enum HuntStage : byte
{
    /// <summary>She has smelled the bait and circles; then she falls on it.</summary>
    Circles, Strikes,
    /// <summary>She eats and listens. Whoever she heard gets fire.</summary>
    Eats, Snaps,
    /// <summary>The net falls over her, and she rages under it; then she fights.</summary>
    Netted, Fights,
    /// <summary>The ropes burst, and the fight goes over the whole clearing; once she takes to the air in it.</summary>
    Tears, Loose, Up,
    /// <summary>Beaten: she only breathes. One may climb on or finish her.</summary>
    Dazed,
    /// <summary>Somebody finishes her, in a scene of some seconds (<see cref="FinishScene"/>).</summary>
    Finishes,
    /// <summary>Whoever climbed on has been thrown off: she comes down for the last time, and is dazed again (<see cref="HuntMind.FallsAgain"/>).</summary>
    Returns,
    Leaves, Over,
}

/// <summary>How a hunt ended.</summary>
internal enum HuntEnd : byte
{
    None,
    /// <summary>The bait is eaten, or she heard them twice.</summary>
    Ate, Heard,
    /// <summary>The net burst, and in the end she had enough of them; or she came to again before anybody did anything.</summary>
    TorLoose, CameTo,
    Killed, Climbed,
    /// <summary>Nobody was there any more, it took too long, or the net fell without her.</summary>
    Alone, TooLong, Missed,
    Broken,
    /// <summary>She has thrown somebody off, and there was no room for her to come down once more.</summary>
    NoPlace,
}

/// <summary>What there is to see of the trap.</summary>
/// <remarks>It hangs, falls, lies on her; its left side comes off; she begins to tear loose; it bursts. Slips: she is beaten or flies off while it still holds, and it comes off her without that. OnTheGround: it fell without her.</remarks>
internal enum HuntNet : byte { Hangs, Falls, OnHer, Half, Tears, Burst, Slips, OnTheGround }

/// <summary>What all of the hunters are told in words.</summary>
internal enum HuntNews : byte { Comes, Listens, HeardYou, NetHolds, Dazed, TornLoose, CameTo, Flew, CantBeKilled, FellEarly,
    /// <summary>To one of them alone: it is you she is after.</summary>
    Hunts,
    /// <summary>She has thrown somebody off and comes down once more; and lies there for the last time.</summary>
    ComesDown, DownAgain,
    /// <summary>To a rider of a dragon alone: from where they are nothing gets to her, for she couldn't answer it.</summary>
    TooFar }

/// <summary>What one should see and feel of it (<see cref="DragonSign"/>), with its place in metres from the bait.</summary>
internal readonly record struct HuntSign(DragonDoes What, DragonPhase Phase, Vector3 At, Vector3 Way = default, float Reach = 0, float Hard = 1, float Seconds = 0);

/// <summary>A dragon that is lent to a hunt.</summary>
internal interface IHuntSteed : IDragonSteed
{
    double Health { get; set; }
    Vector3 Velocity { get; }
    /// <summary>Asked about every hit on her: who, how much of her full health, and where. The answer is what of it reaches her. Null: nobody can hurt her.</summary>
    Func<EntityId, double, WorldPosition?, double>? Takes { set; }
    /// <summary>The hit it is asked about is no new blow, but a fire or a poison from an earlier one.</summary>
    bool Lingers { get; }
    /// <summary>For how many hunters her health was made as she came; 0: nobody knows.</summary>
    int MadeFor => 0;
    /// <summary>False: dragons can't be beaten in this world.</summary>
    bool Dies(IReadOnlyCollection<EntityId> by);
    /// <param name="how">What it looks like.</param>
    bool Dies(IReadOnlyCollection<EntityId> by, DragonDeath how) => Dies(by);
    /// <summary>No order can reach her now, and she isn't forgotten: the hunt waits for whoever comes back.</summary>
    void Waits();
}

/// <summary>What an admin's jump to the next part of the fight brings (<see cref="HuntMind.Next"/>).</summary>
internal enum HuntNext : byte { NotNow, NetFalls, NetBursts, TakesOff, Beaten }

/// <summary>What a hunt asks the running game.</summary>
internal partial interface IHuntHost
{
    DragonRules Rules { get; }
    /// <summary>Everybody in the game, their places in metres from the bait.</summary>
    IReadOnlyList<DragonVisitor> Players();
    bool Sneaks(EntityId player);
    /// <summary>Nothing solid between two places, in metres from the bait. Null: nobody can tell in this step.</summary>
    bool? Clear(Vector3 from, Vector3 to);
    /// <summary>A blow of hers lands on somebody: it hurts, and throws them.</summary>
    /// <param name="became">Told a few steps later, when the game has answered: what it did to their body. Nothing, if they sat in a saddle or it never reached them; less, if a guard held.</param>
    void Lands(in HuntHit hit, Action<HuntThrow> became);
    /// <summary>The same, with a check of the throw at the moment it plays: in the steps before that the player may have turned or stepped aside.</summary>
    void Lands(in HuntHit hit, Action<HuntThrow> became, Func<Vector3, HuntThrow, float, (HuntThrow How, Vector3 Way)> flies) => Lands(hit, became);
    /// <summary>The same blow for whoever makes it seen and felt.</summary>
    void Landed(in HuntHit hit, DragonDoes what) { }
    void Sounds(DragonCue cue);
    void Net(HuntNet net);
    void Does(in HuntSign sign);
    /// <summary>The bait is gone, and its stake too.</summary>
    void BaitIsEaten();
    void Tell(HuntNews news, EntityId who);
    /// <summary>A line in the log.</summary>
    void Say(string line);
    /// <summary>The server sends her to players up to 200 m away along the ground, not only up to 100 m as every other creature. Asked once, as the hunt begins.</summary>
    bool IsSentFar => true;
}

/// <summary>
/// One dragon that is lured into a trap: she smells the bait and circles, falls on it, eats and listens, is caught under the net, fights there, and lies dazed or tears loose. Called in every step
/// of the server; everything of the game is behind <see cref="IHuntHost"/>.
/// </summary>
internal sealed partial class HuntMind
{
    /// <summary>Seconds without a body that can be steered until the hunt is over; and until she can be steered again once somebody is back where the game had put her to sleep.</summary>
    private const double AsleepMost = 4, WakesMost = 15;

    private sealed class Hunter
    {
        internal DragonVisitor Now;
        internal double Speed, Seen;
        internal bool HeardCharge;
        /// <summary>Metres a second over the ground, and where to: no faster than anybody runs.</summary>
        internal Vector3 Goes;
        /// <summary>And in the air, up and down as well; for how long they have hung near her; and until when she doesn't fly through them again.</summary>
        internal Vector3 Soars;
        internal double Hangs, Rammed = double.MinValue;
        /// <summary>Since when they have burned her for nothing, for they are too far away; when they did last; and when they were told.</summary>
        internal double VainFrom, Vain = double.MinValue, VainTold = double.MinValue;
        /// <summary>For how long they have been helping somebody up, and until when nothing hurts them because they have just been helped up themselves.</summary>
        internal double Helps, SparedTill = double.MinValue;
        /// <summary>Seconds in which she could have done something to them and nothing was meant for them or got them.</summary>
        internal double Waits;
        /// <summary>And for how many seconds they have gone on so, and how that was.</summary>
        internal double Evenly;
        internal HuntTrack Track;
        /// <summary>By how much they turned a moment ago.</summary>
        internal float Turned;
        internal float Fast => Math.Min(Track.Fast, HuntNumbers.RunsAtMost);
        internal float Rounds => Math.Clamp(Track.Rounds, -HuntRage.RoundsMost, HuntRage.RoundsMost);
        /// <summary>For how many seconds they have gone round her, and which way.</summary>
        internal double Aside;
        internal bool Right;
        /// <summary>Until when a gob is on its way to them.</summary>
        internal double GobTill = double.MinValue;
        /// <summary>After letting go, ignore a returning prompt on either post for a moment.</summary>
        internal double MayTakeAt;
        /// <summary>For how long they have stood where it doesn't blow in her storm, under her or before an edge; and whether something solid is between them and where its wind comes from.</summary>
        internal double InTheEye;
        internal bool IsBehind;
        /// <summary>How fast they are, as her storm has to know it. Null: nobody has asked yet.</summary>
        internal StormPace? Pace;
        /// <summary>They stood at her when she threw them last.</summary>
        internal bool WasNear;
        /// <summary>Where they stood last beside her, as she sees it and on the ground; how often they have come back to that place after she had moved; for how long they have stood somewhere else beside her since; and for how long they have been away from it on their feet.</summary>
        internal Vector3 Place, PlacedAt;
        internal int Kept;
        internal double Strays, Away;
        /// <summary>When she last missed them with what was meant for them.</summary>
        internal readonly Dictionary<HuntBlow, (double At, int Times)> Missed = [];
    }

    private readonly IHuntHost _host;
    private readonly IHuntSteed _steed;
    private readonly WorldPosition _bait;
    private readonly Vector3 _ahead;
    private readonly float _ground;
    private readonly HuntFloor? _floor;
    /// <summary>How far from anybody she flies in her swings.</summary>
    private readonly HuntReach _reach;
    private WildDice _dice;
    private DragonLooks _looks = new();
    private readonly List<DragonMoment> _moments = [];
    private readonly Dictionary<EntityId, Hunter> _hunters = [];
    private readonly Dictionary<EntityId, double> _hurt = [];
    /// <summary>When somebody hurt her last, and when nobody was near any more, the last time that was so.</summary>
    private double _hurtAt = double.MinValue, _leftAt = double.MinValue;
    private readonly HashSet<EntityId> _struck = [];
    private HuntWay? _way;
    private double _in, _clock, _alone, _asleep, _eats, _rest, _blowIn;
    /// <summary>How long the server's steps are lately, and by how much later her blows come than they are drawn because of it.</summary>
    private double _steps, _late;
    /// <summary>Seconds of this step.</summary>
    private double _passes;
    /// <summary>Her body is where it was sent two steps later, and is seen no sooner. On a server that keeps up nobody notices; on a slow one a blow waits for her body, and never comes ahead of it.</summary>
    private double Late => Math.Max(0, 2 * (_steps - DragonNumbers.MovesMost));
    /// <summary>How far her clip and her feet are in the blow that is under way.</summary>
    private double Drawn => _blowIn + _late;
    private bool _growled, _netSpent, _netOn, _burns, _snaps, _left;
    private int _tornSaid;
    /// <summary>The place she turns about, now.</summary>
    private Vector3 _at;
    /// <summary>What the show has heard last of the blow that is under way, and of her lying dazed. Over: nothing is under way.</summary>
    private DragonPhase _blowSaid = DragonPhase.Over, _dazedSaid = DragonPhase.Over;
    /// <summary>So many seconds into her rise the ground is told of it; for ever: it has been.</summary>
    private double _pushes;
    /// <summary>How many hunters her health was made for, and the most who were there since the net fell.</summary>
    private int _madeFor, _against;
    /// <summary>The way she looked as the blow began.</summary>
    private float _blowFrom;
    private EntityId _heardWho, _aim;
    private HuntBlow _blow, _last;
    private float _blowYaw;
    private HuntEnd _why;

    /// <param name="bait">Where the bait lies; <paramref name="ahead"/>: the way from the net to it; <paramref name="ground"/>: how high the ground is where her feet will stand, from the bait; <paramref name="floor"/>: where she can go once the net has burst. Null: she stays where she is.</param>
    internal HuntMind(IHuntHost host, IHuntSteed steed, WorldPosition bait, Vector3 ahead, float ground, ulong seed, HuntFloor? floor = null)
    {
        (_host, _steed, _bait, _ahead, _ground, _dice, _floor) = (host, steed, bait, Vector3.Normalize(ahead with { Y = 0 }), ground, new WildDice(seed), floor);
        _reach = HuntReach.For(host.IsSentFar);
        _scars = floor is not null && host.Earth is { } earth ? new(earth, floor, seed) : null;
        _heavens = new(WildDice.Mix(seed, WildDice.Of("meteors")));
        host.Tell(HuntNews.Comes, default);
    }

    internal HuntStage Stage { get; private set; }
    internal HuntEnd End { get; private set; }
    internal bool Over => Stage == HuntStage.Over;
    internal HuntWay? Way => _way;
    /// <summary>How well the net still holds, 0 to 1.</summary>
    internal double Hold { get; private set; } = 1;
    /// <summary>How much she has heard, 0 to 1.</summary>
    internal double Heard { get; private set; }
    /// <summary>How often she has caught somebody.</summary>
    internal int Caught { get; private set; }
    internal HuntBlow Blow => _blow;
    /// <summary>Seconds she lies dazed in all, from when she sinks until she is up again; and so many of them one can do something with her.</summary>
    private double DazedFor => Last ? HuntNumbers.AgainFor + HuntNumbers.DazedFor - HuntNumbers.MayActFor : HuntNumbers.DazedFor;
    internal double MayActOf => Last ? HuntNumbers.AgainFor : HuntNumbers.MayActFor;
    /// <summary>Seconds she still lies dazed.</summary>
    internal double DazedLeft => Stage == HuntStage.Dazed ? Math.Max(DazedFor - _in, 0) : 0;
    /// <summary>Who hurt her, and how much of her full health that was.</summary>
    internal IReadOnlyDictionary<EntityId, double> Hurt => _hurt;

    // ---------------------------------------------------------------------------------------------- what comes from outside

    /// <summary>Somebody hit the knot: the net falls.</summary>
    internal void KnotHit(EntityId by)
    {
        if (_netSpent || Over) return;
        _netSpent = true;
        if (Stage is HuntStage.Eats or HuntStage.Snaps && _way is { Part: HuntPart.Stands } way)
        {
            StopsBlow();
            (way.Free, way.Wanted) = (false, null);
            Net(HuntNet.Falls);
            _moments.Add(DragonMoment.Roars);
            _host.Say($"the net falls over the dragon, cut by {by}{(_host.Rules.CanBeBeaten ? "" : "; dragons can't be killed here")}");
            Go(HuntStage.Netted);
            return;
        }
        Net(HuntNet.OnTheGround);
        _host.Say($"the net falls to the ground, cut by {by} before the dragon stood under it ({Stage})");
        if (Stage is HuntStage.Circles or HuntStage.Strikes) _host.Tell(HuntNews.FellEarly, default);
        // Up there she sees it and goes. On her way down she can't, and there is still the bait.
        if (Stage == HuntStage.Circles) Leaves(HuntEnd.Missed);
    }

    /// <summary>She lies there: her head is down, and she doesn't get up yet. Now a hunter may climb on or finish her. No shot decides that: the ones that were still in the air when she gave in used to kill her.</summary>
    internal bool MayBeClimbed => Stage == HuntStage.Dazed && !_stays && _in >= HuntNumbers.Once(HuntClips.DazedIn) && _in < DazedFor - HuntNumbers.Once(HuntClips.DazedOut);
    /// <summary>Seconds that is still so.</summary>
    internal double MayActFor => MayBeClimbed ? DazedFor - HuntNumbers.Once(HuntClips.DazedOut) - _in : 0;

    /// <summary>What one can do with her now, from the bait: at her shoulders, and about at her head.</summary>
    internal (Vector3 Seat, Vector3 Head) Places => _way is not { } way ? default
        : (way.Feet + Vector3.Transform(DragonMeasures.Seat, HuntWay.Level(way.Yaw)), way.Feet + Vector3.Transform(new Vector3(0, 0.6f * DragonNumbers.MadeAt, DragonNumbers.Mouth.Z - DragonNumbers.MadeAt), HuntWay.Level(way.Yaw)));

    /// <summary>Somebody climbs on: from here on she belongs to the ride.</summary>
    internal bool Climb(EntityId player)
    {
        if (!MayBeClimbed && !(_stays && _awaits.Who == player) || !_hunters.TryGetValue(player, out var who) || !CanClimb(who.Now)) return false;
        _steed.Takes = null;
        // Whatever still holds her comes off as she gets up.
        if (_netOn) Net(HuntNet.Slips);
        Finish(HuntEnd.Climbed);
        return true;
    }

    /// <summary>Whether somebody who is there could climb on from where they stand.</summary>
    internal bool IsBeside(EntityId player) => _hunters.TryGetValue(player, out var who) && CanClimb(who.Now);

    /// <summary>Whether somebody stands near enough to the place where the rider sits, and where there is a way to it: not in the middle of her wing.</summary>
    internal bool CanClimb(in DragonVisitor who) => Stage == HuntStage.Dazed && who.Up && _way is { } way
        && ClimbsFrom(Vector3.Transform(who.At - way.Feet, Quaternion.Inverse(HuntWay.Level(way.Yaw))));

    /// <summary>The same for a place on her. Wherever the prompt shows this has to hold (<see cref="NeckPrompts"/>).</summary>
    internal static bool ClimbsFrom(Vector3 place) => DragonPrey.Flat(place - DragonMeasures.Seat) <= HuntNumbers.ClimbWithin && ClimbsOnWay.Reaches(lies: false, place);

    /// <summary>
    /// Somebody has taken the prompt in time. Their game has to answer and they have to come to a stand first, so she stays down that long for them, once: whoever began in time gets on her. For everybody
    /// else it is over when it always is.
    /// </summary>
    internal void Awaits(EntityId player)
    {
        if (MayBeClimbed) _awaits = (player, _clock + HuntNumbers.AwaitsFor);
    }
    private (EntityId Who, double Until) _awaits;
    /// <summary>Somebody else took the prompt just now: for whoever comes after them it makes no difference where they stand.</summary>
    internal bool AwaitsAnother(EntityId player) => !_awaits.Who.IsNone && _awaits.Who != player && _clock < _awaits.Until;
    /// <summary>Her time is over, and she only still lies there for that one.</summary>
    private bool _stays;

    private void Stays()
    {
        var over = Stage == HuntStage.Dazed ? _in - (DazedFor - HuntNumbers.Once(HuntClips.DazedOut)) : -1;
        // A second time there is none: from here on nobody can take the prompt any more.
        _stays = over >= 0 && _clock < _awaits.Until;
        if (_stays) _in -= over + 1e-6;
    }

    /// <summary>It is over at once: an admin's command, or the mod stops.</summary>
    internal void Stop()
    {
        if (Over) return;
        if (!_steed.Over) _steed.GiveBack();
        Finish(HuntEnd.Broken);
    }

    /// <summary>To the next part of the fight at once, to try it out: the net falls, it bursts, she takes to the air, once more, she is beaten. Whoever asks has fought her as far as her hoard goes.</summary>
    internal HuntNext Next(EntityId by)
    {
        var (from, had) = (Stage, _steed.Health);
        var next = Jumps(by);
        if (next != HuntNext.NotNow) _host.Say(FormattableString.Invariant($"{by} jumps to the next part of the fight by command: {next}, from {from} with {had:0.00} of her health"));
        return next;
    }

    private HuntNext Jumps(EntityId by)
    {
        if (_beaten) return HuntNext.NotNow;
        switch (Stage)
        {
            case HuntStage.Eats or HuntStage.Snaps when !_netSpent:
                KnotHit(by);
                return HuntNext.NetFalls;
            case HuntStage.Netted or HuntStage.Fights:
                Hold = 0;
                return HuntNext.NetBursts;
            case HuntStage.Loose:
                var next = HuntNumbers.UpAt.FirstOrDefault(at => _steed.Health > at);
                // More than she has: it brings her as low as a hit can.
                // Nobody's hit: whoever asks may stand in their base.
                var takes = next > 0 ? _steed.Health - next : Hit(EntityId.None, 100, null);
                Counts(by, takes);
                _steed.Health = next > 0 ? next : _steed.Health - takes;
                return next > 0 ? HuntNext.TakesOff : HuntNext.Beaten;
            default:
                return HuntNext.NotNow;
        }
    }

    /// <summary>What of a hit reaches her.</summary>
    /// <summary>For what is counted in shares of her full health (<see cref="HuntNumbers.AsMuch"/>).</summary>
    internal double AsMuch => HuntNumbers.AsMuch(Math.Max(_madeFor, _against));

    private double Hit(EntityId by, double share, WorldPosition? at)
    {
        if (Stage is HuntStage.Dazed or HuntStage.Finishes || _beaten || IsInVain(by)) return 0;
        // Her health was made for those who were there when she came. For more of them she is as strong as if they all had been.
        share *= HuntNumbers.For(_madeFor) / HuntNumbers.For(Math.Max(_madeFor, _against));
        var spare = Math.Max(_steed.Health - HuntNumbers.WeakAt, 0);
        // However hard one blow is, it skips no part of her fight: it ends just under the next step at which she takes to the air. The next blow counts in full again, so she never stands there and can't be hurt.
        var most = HuntNumbers.UpAt.FirstOrDefault(at => _steed.Health > at) is > 0 and var step ? _steed.Health - step + HuntNumbers.UnderStep * AsMuch : double.MaxValue;
        // And nobody beats her out of her rage before it has begun.
        if (_toCharge) most = Math.Min(most, Math.Max(_steed.Health - RageCourse.Keeps, 0));
        switch (Stage)
        {
            case HuntStage.Eats or HuntStage.Snaps:
                // She knows now where they are. A few arrows out of the bushes don't beat her. What bites her or still burns tells her nothing of them.
                if (!by.IsNone && !_steed.Lingers) (Heard, _heardWho) = (1, by);
                share = Math.Min(Math.Min(share, most), Math.Max(spare - 0.01, 0));
                break;
            case HuntStage.Netted or HuntStage.Fights or HuntStage.Tears or HuntStage.Loose or HuntStage.Up:
                // Nothing of hers reaches into a base, so nothing out of one reaches her: else that would be the one safe place to shoot her dead from.
                if (_hunters.TryGetValue(by, out var who) && who.Now.AtBase) return 0;
                if (IsStuck) share *= HuntNumbers.StuckTakes;
                if (IsBound) share *= ChainNumbers.BoundTakes;
                share = Math.Min(share, most);
                if (share >= spare)
                {
                    share = spare;
                    Counts(by, share);
                    // In the air she has to come down first.
                    _beaten = true;
                    if (_way is { IsOnHerFeet: true }) IsDazed();
                    return share;
                }
                Notes(by, share);
                Feels(by, share, at);
                break;
            default:
                return 0;
        }
        Counts(by, share);
        return share;
    }

    private void Counts(EntityId by, double share)
    {
        if (by.IsNone) return;
        _hurt[by] = _hurt.GetValueOrDefault(by) + share;
        if (share > 0) _hurtAt = _clock;
    }

    // ------------------------------------------------------------------------------------------------------------ each step

    /// <param name="passes">Seconds since the last step.</param>
    internal void Tick(double passes)
    {
        if (Over) return;
        // On a player's screen her clips, her signs and her fire run by the clock of the wall, on a busy server too: so do her blows, and her body is sent as far as belongs to the whole step (HuntWay).
        var step = Math.Min(passes, HuntNumbers.StepsMost);
        var seconds = OnCourse || _up is HuntUp.Stuck or HuntUp.BreaksOut ? Math.Min(passes, RageCourse.Step) : step;
        (_passes, _steps) = (seconds, _steps + (step - _steps) * Math.Min(1, 2 * step));
        (_clock, _in) = (_clock + passes, _in + seconds);
        Stays();
        if (passes - seconds > HuntNumbers.StoodStill) _harmless = _clock + HuntNumbers.StillHarmless;
        if (_steed.Over)
        {
            Finish(HuntEnd.Broken);
            return;
        }
        // The blow has fallen, whether anybody can steer her in this step or not.
        if (Stage == HuntStage.Finishes) Finishes();
        if (Over) return;
        if (_steed.Now is not { Awake: true } body)
        {
            WaitsForBody(passes);
            Sleeps(passes);
            return;
        }
        if (passes > seconds) WaitsForBody(passes - seconds);
        if (_left && OnCourse)
            foreach (var hunter in _hunters.Values) hunter.HeardCharge = false;
        (_asleep, _left) = (0, false);
        var at = Off(body.Feet) + Vector3.Transform(DragonNumbers.Turns, body.Attitude);
        _at = at;
        _way ??= new HuntWay(_ahead, _ground, _steed.Velocity, body.Attitude, _floor);
        _floor?.Look();
        See(passes);
        if (OnCourse)
            foreach (var hunter in _hunters.Values)
                if (!hunter.HeardCharge && (hunter.Now.At - (_floor?.Middle ?? _sprang)).Length() <= DragonShows.Near)
                    hunter.HeardCharge = _host.CatchUp(hunter.Now.Entity, _strikesAt - _clock);
        if (_clock < SparesTill) Shelters();
        Notices(seconds);
        if (Stage < HuntStage.Dazed && _way.Part is not (HuntPart.Tips or HuntPart.Bombs) && (_alone > HuntNumbers.AloneFor || _clock > HuntNumbers.LongestHunt)) Leaves(_alone > HuntNumbers.AloneFor ? HuntEnd.Alone : HuntEnd.TooLong);
        // Beaten in a leap or up there: as soon as all of her is down.
        if (_beaten && Stage is HuntStage.Tears or HuntStage.Loose && _way.Part == HuntPart.Stands && (_blow != HuntBlow.Leap || _blowIn > _way.Spring.AllOfHer + 0.2)) IsDazed();

        switch (Stage)
        {
            case HuntStage.Circles when _in >= HuntNumbers.SmellsFor && _way.TryStrike(at, HuntNumbers.StrikePulls + HuntNumbers.StrikePullsMore * (float)(_in - HuntNumbers.SmellsFor)):
                _moments.Add(DragonMoment.TipsOver);
                Go(HuntStage.Strikes);
                break;
            case HuntStage.Strikes when _way.Part == HuntPart.Stands:
                _moments.Add(DragonMoment.HitsGround);
                _steed.Takes = Hit;
                _host.Tell(HuntNews.Listens, default);
                Go(HuntStage.Eats);
                break;
            case HuntStage.Eats:
                Eats(seconds);
                break;
            case HuntStage.Snaps:
                Snaps(seconds);
                break;
            case HuntStage.Netted:
                if (_in >= HuntClips.NetStrikes && _in - seconds < HuntClips.NetStrikes)
                {
                    Net(HuntNet.OnHer);
                    _host.Tell(HuntNews.NetHolds, default);
                }
                Heaves(HuntClips.Struggles, _in - HuntClips.NetFalls.Seconds, seconds);
                if (_in < HuntClips.NetFalls.Seconds + HuntClips.Struggles.Seconds) break;
                _rest = 0.6;
                Go(HuntStage.Fights);
                break;
            case HuntStage.Fights:
                Fights(seconds);
                break;
            case HuntStage.Tears:
                Tears(seconds);
                break;
            case HuntStage.Loose:
                Loose(seconds);
                break;
            case HuntStage.Up:
                // Whoever only has a sword can't hurt her up there: that is no reason to leave them once she is down again.
                _hurtAt = Math.Min(_hurtAt + seconds, _clock);
                Up(seconds, at);
                break;
            case HuntStage.Returns:
                Returns(at);
                break;
            case HuntStage.Dazed when _in >= DazedFor:
                _host.Tell(HuntNews.CameTo, default);
                _moments.Add(DragonMoment.Roars);
                Leaves(HuntEnd.CameTo);
                break;
            case HuntStage.Leaves when _way.Part == HuntPart.Away || _way.Part == HuntPart.Circles:
                _steed.GiveBack();
                Finish(_why);
                return;
            // It was decided on her way down: up again as soon as she stands.
            case HuntStage.Leaves:
                _way.TakeOff();
                _way.FliesOn();
                break;
        }
        if (Over) return;
        // The second time the fight is over, and the ground stays as she left it: only her head still falls on it.
        if (!Last) Smoulders(seconds);
        if (!Last || _headFell) Grounds(seconds);
        // Her wind drops by itself, whatever has become of her.
        Storms(seconds);
        Chains(seconds, at, body.Attitude);

        _way.Sprawls = Stage is HuntStage.Dazed or HuntStage.Finishes || _way.Part == HuntPart.Bound;
        var order = _way.Step((float)seconds, at, body.OverGround) with { Rests = _way.Sprawls && _way.Part is HuntPart.Stands or HuntPart.Bound };
        HeadFalls(Off(body.Feet), body.Attitude);
        // Off the ground it comes when her legs are all but stretched, out of the air at once.
        if (_way.Part != HuntPart.Rises) _pushes = _way.Part == HuntPart.Crouches ? HuntNumbers.PushesOff : 0;
        else if (_way.In >= _pushes)
        {
            _host.Does(new(DragonDoes.TakesOff, DragonPhase.Now, _way.Feet, Ahead, 14, 0.7f));
            _pushes = double.PositiveInfinity;
        }
        if (_dazedSaid == DragonPhase.Sign && _in >= HuntNumbers.Once(HuntClips.DazedIn)) IsDazed(DragonPhase.Now, DazedFor - HuntNumbers.Once(HuntClips.DazedIn));
        _steed.Fly(order);
        var began = _looks.Step(seconds, Wants());
        if (_looks.Pushes) _moments.Add(DragonMoment.Beats);
        // In the air by how she leans; on her feet by how she turns.
        var turn = _way.Part == HuntPart.Stands ? _way.Turning / HuntNumbers.TurnsInto : _way.Part == HuntPart.Goes ? _way.Rounds / (_prey.IsNone ? HuntClips.Pace : HuntClips.StalkPace).Turns : order.Bank / DragonClips.FullTurn;
        var looks = Stage == HuntStage.Circles ? DragonFlight.Soft((float)(_in / DragonClips.LooksIn)) : 0;
        _steed.Show(new(order, _looks.Clip, began, Math.Clamp(turn, -1, 1), Math.Clamp(order.Pitch / DragonClips.FullClimb, -1, 1), looks, [.. _moments], []) { Fights = Stage is not (HuntStage.Circles or HuntStage.Leaves or HuntStage.Over) });
        _moments.Clear();
    }

    /// <summary>Nobody can steer her in this step. That happens for a moment; but where no player is near the game puts her to sleep, and then she waits for them as long as she does awake.</summary>
    private void Sleeps(double passes)
    {
        _asleep += passes;
        if (Stage < HuntStage.Leaves)
        {
            See(passes);
            if (_alone > 0) (_asleep, _left) = (0, true);
            if (_alone > HuntNumbers.AloneFor)
            {
                _host.Tell(HuntNews.Flew, default);
                _steed.GiveBack();
                Finish(HuntEnd.Alone);
                return;
            }
        }
        if (_asleep > (_left ? WakesMost : AsleepMost)) Stop();
        else if (_left) _steed.Waits();
    }

    /// <summary>Who is there, and how fast they go.</summary>
    private void See(double seconds)
    {
        var near = false;
        foreach (var one in Mounted(_host.Players()))
        {
            var player = OnHerFeet(one);
            if (!_hunters.TryGetValue(player.Entity, out var known)) known = _hunters[player.Entity] = new() { Now = player };
            // Whoever was put somewhere else didn't run there. In a step without any time nobody goes anywhere, and nothing divided by nothing would be their speed for good.
            if (seconds > 0) known.Speed += (Math.Min(DragonPrey.Flat(player.At - known.Now.At) / seconds, 12) - known.Speed) * Math.Min(seconds * 6, 1);
            if (seconds > 0)
            {
                var goes = (player.At - known.Now.At) with { Y = 0 } / (float)seconds;
                if (goes.Length() is var fast && fast > HuntNumbers.RunsAtMost) goes *= HuntNumbers.RunsAtMost / fast;
                var went = known.Goes;
                known.Goes += (goes - known.Goes) * (float)Math.Min(seconds * 6, 1);
                Evens(known, went, player.At - known.Now.At, seconds);
            }
            Watches(known, player, seconds);
            Helps(known, player, seconds);
            (known.Now, known.Seen) = (player, _clock);
            if (!May(player)) known.Waits = 0;
            else if (Stage is HuntStage.Loose or HuntStage.Up && !Lies(player.Entity)) known.Waits += seconds;
            near |= player.Up && DragonPrey.Flat(player.At) <= HuntNumbers.AloneWithin;
        }
        foreach (var gone in _hunters.Where(h => h.Value.Seen < _clock).Select(h => h.Key).ToArray()) _hunters.Remove(gone);
        if (HasThrowers) CheckGunners();
        // Whoever fell can't hurt her: they have all of that time to come back, wherever they wake, and then as long as anybody for the next hit.
        if (!near) (_hurtAt, _leftAt) = (_clock, _alone > 0 ? _leftAt : _clock);
        _alone = near ? 0 : _alone + seconds;
        var together = _hunters.Values.Count(h => h.Now.Up && DragonPrey.Flat(h.Now.At) <= DragonNumbers.Together);
        // The one count both go by: made anew here, half a minute later and from another place, it made her two or three times too tough or too weak for one who had walked off or come back since.
        if (_madeFor == 0) _madeFor = _steed.MadeFor > 0 ? _steed.MadeFor : Math.Max(together, 1);
        // Whoever comes later counts too, and whoever fell or ran away since still does: otherwise she would get weaker with each of them she beats.
        if (Stage is >= HuntStage.Netted and < HuntStage.Dazed) _against = Math.Max(_against, together);
    }

    private void Eats(double seconds)
    {
        _way!.Wanted = HuntWay.YawOf(_ahead);
        _eats += seconds;
        if (_eats >= HuntNumbers.EatsFor)
        {
            _host.BaitIsEaten();
            Leaves(HuntEnd.Ate);
            return;
        }
        // A hit told her everything already.
        if (Heard < 1) Listens(seconds);
        if (Heard >= HuntNumbers.Growls && !_growled)
        {
            _growled = true;
            _host.Sounds(DragonKinds.Growl);
        }
        if (Heard < HuntNumbers.Growls / 2) _growled = false;
        if (Heard < 1) return;
        Caught++;
        _host.Tell(HuntNews.HeardYou, _heardWho);
        _moments.Add(DragonMoment.Roars);
        if (Caught >= HuntNumbers.CaughtMost)
        {
            Leaves(HuntEnd.Heard);
            return;
        }
        _snaps = false;
        Go(HuntStage.Snaps);
    }

    private void Listens(double seconds)
    {
        var most = 0.0;
        foreach (var (who, hunter) in _hunters)
        {
            if (!hunter.Now.Up || hunter.Now.Flies || hunter.Speed < HuntNumbers.Walks || _host.Sneaks(who)) continue;
            var far = DragonPrey.Flat(hunter.Now.At) / (hunter.Speed >= HuntNumbers.Runs ? HuntNumbers.RunHeard : HuntNumbers.WalkHeard);
            if (far >= 1 || double.Lerp(1, 1 / 3.0, far) is var loud && loud <= most) continue;
            (most, _heardWho) = (loud, who);
        }
        Heard = Math.Clamp(Heard + (most > 0 ? most * seconds / HuntNumbers.HearsIn : -seconds / HuntNumbers.Forgets), 0, 1);
    }

    private void Snaps(double seconds)
    {
        if (!_snaps)
        {
            // Round to where she heard them first: while the fire comes she has to stand still.
            var side = _hunters.TryGetValue(_heardWho, out var who) ? HuntStroke.Side(Local(who.Now.At)) : 0;
            (_way!.Wanted, _way.Swings) = (_way.Yaw + side, true);
            if (Math.Abs(side) > HuntNumbers.SnapsFrom && _in < HuntNumbers.SnapsIn) return;
            _snaps = true;
            Begins(side >= 0 ? HuntBlow.Fire : HuntBlow.FireBack, _heardWho);
            return;
        }
        if (Strikes(seconds)) return;
        (Heard, _growled) = (0, false);
        Go(HuntStage.Eats);
    }

    private void Fights(double seconds)
    {
        Hold = Math.Max(Hold - seconds / HuntNumbers.NetHolds, 0);
        if (_ropeIn >= 0) Heaves(_reel, _ropeIn += seconds, seconds);
        if (Strikes(seconds) || Reels(seconds)) return;
        _ropeIn = -1;
        if (RopeGives() || Ordered()) return;
        if (Hold <= 0)
        {
            _way!.Wanted = null;
            Net(HuntNet.Tears);
            Go(HuntStage.Tears);
            return;
        }
        _rest -= seconds;
        Acts(seconds, _rest <= 0);
    }

    // -------------------------------------------------------------------------------------------------------------- blows

    private void Begins(HuntBlow blow, EntityId aim)
    {
        var way = _way!;
        // Where a lunge has carried her to is another place, or one more step from there would seem to be one and she would stay twice as long.
        var wide = _last == HuntBlow.Lunge ? HuntNumbers.SpotLunged : HuntNumbers.SpotWide;
        (_blow, _last, _late, _aim, _blowYaw, _blowFrom) = (blow, blow, Late, aim, way.Yaw, way.Yaw);
        // Under the net she gives none that would need it.
        var warns = Stage == HuntStage.Loose ? HuntStroke.Of(blow).Warns : 0;
        _blowIn = -_late - warns;
        (_ready, _springs, _wheeled, way.Swings, way.Wanted, _hastes, _starved) = (0, blow == HuntBlow.Leap, false, true, null, _rages, 0);
        if (_blowsHere == 0 || DragonPrey.Flat(way.Feet - _spot) > wide) (_spot, _blowsHere, _spotSince, _goesTo, _setsOff) = (way.Feet, 0, _clock, EntityId.None, 0);
        // She leaps from where she stands: down again a few metres past her old place she would leap away from it once more.
        else if (blow == HuntBlow.Leap) _spot = way.Feet;
        if (blow == HuntBlow.Slam) _slams = 0;
        _blowsHere++;
        _given[blow] = _clock;
        var stroke = Stroke(blow);
        if (HuntStroke.IsRage(blow)) way.Goes(HuntClips.RageWay);
        // From its end on she rests from this one; from both ways of her fire at once.
        foreach (var one in blow is HuntBlow.Fire or HuntBlow.FireBack ? (HuntBlow[])[HuntBlow.Fire, HuntBlow.FireBack] : HuntStroke.IsSlam(blow) ? [HuntBlow.Slam] : [blow]) _again[one] = _clock + stroke.Lasts + stroke.Rests;
        _struck.Clear();
        if (_hunters.TryGetValue(aim, out var meant))
        {
            _far = Longer(Local(meant.Now.At));
            if (blow == HuntBlow.Leap && LeapFor(meant.Now.At) is { } place)
            {
                _leapAt = meant.Now.At;
                way.Leaps(place.To, place.Yaw, HuntClips.Spring(_hastes));
            }
            else if (stroke.Turns > 0 && warns <= 0) Swings(meant);
        }
        // Under whoever is high up she only leaps to where she gets at them.
        if (meant is not null && !(blow == HuntBlow.Leap && Local(meant.Now.At).Y > HuntNumbers.HighOver)) Means(meant);
        (_ripped, _seesTo) = (0, 0);
        // One can hear it coming, and what it will be.
        if (Stage != HuntStage.Snaps && Says(blow) is { } says) _host.Sounds(says);
        Shows(DragonPhase.Sign, stroke.Comes + _late + warns);
        // Light in her throat, as before any fire of hers.
        if (blow == HuntBlow.Belly) _host.Does(new(DragonDoes.Breath, DragonPhase.Sign, Mouth, HuntNumbers.BellyWay(Ahead), FireCloud.Full, Seconds: (float)(stroke.Comes + _late)));
    }

    /// <summary>What she lets one hear as she begins a blow. Nothing, where her clip says it: a wing on its way grows louder until it is there, and what she spits is heard as it leaves her throat.
    /// And nothing under the red sky: between her roars and what falls out of it that would only be more noise.</summary>
    private DragonCue? Says(HuntBlow blow) =>
        IsLastAct || HuntStroke.IsSwipe(blow) || blow is HuntBlow.SwipeBoth or HuntBlow.Spit or HuntBlow.Rains ? null
        : HuntStroke.IsSlam(blow) || HuntStroke.IsFire(blow) || HuntStroke.IsLash(blow) || blow is HuntBlow.Leap or HuntBlow.Lunge or HuntBlow.Gust or HuntBlow.Belly or HuntBlow.Drops ? DragonKinds.DrawsUp : DragonKinds.Snarls;

    /// <summary>Into the blow: no farther than it lets her from how she looked as it began, however they run.</summary>
    /// <remarks>At where they will be, as anything that hunts does: somebody who ran round and round her was past her jaws each time they shut. Whoever stops, turns back or rolls gets out of it.</remarks>
    private void Swings(Hunter meant) => _way!.Wanted = Stage == HuntStage.Fights ? null : _blowFrom + HuntStroke.Turn(_blow, Local(Later(meant, Math.Clamp(Stroke(_blow).Sign + 0.1 - _blowIn, 0, meant.Now.Flies ? 1 : HuntNumbers.LeadsBy)), _blowFrom));

    /// <returns>Whether she is still at it.</returns>
    private bool Strikes(double seconds)
    {
        if (_blow == HuntBlow.None) return false;
        var stroke = Stroke(_blow);
        var before = _blowIn;
        _blowIn += seconds;
        if (before + _late < 0)
        {
            // She still draws herself up for it. Her clip begins in the step that is nearest to its moment, and all the rest is counted from there.
            if (Drawn < -seconds / 2) return true;
            _blowIn = -_late;
            if (stroke.Turns > 0 && _hunters.TryGetValue(_aim, out var meant)) Swings(meant);
            return true;
        }
        if (Drawn < stroke.Sign) Follows(stroke, before + _late, Drawn);
        if (before < stroke.Sign && _blowIn >= stroke.Sign)
        {
            // The wing is reckoned from how she looked before her body went round with it.
            if (!HuntStroke.IsSwipe(_blow)) (_blowYaw, _way!.Wanted) = (_way.Yaw, null);
            if (Stage == HuntStage.Fights) Hold = Math.Max(Hold - HuntNumbers.BlowTears, 0);
            Marks(_blow);
            if (_blow == HuntBlow.Spit) Spits();
            if (HuntStroke.IsSlam(_blow)) Rings();
        }
        if (before < stroke.Comes && _blowIn >= stroke.Comes) Shows(DragonPhase.Now, stroke.Sign - stroke.Comes + (_blow == HuntBlow.Leap ? 0 : stroke.Falls));
        if (_springs && _blowIn >= HuntClips.Spring(_hastes).LeavesGround) SpringsOff();
        if (_blow == HuntBlow.Belly) Bellies(before);
        if (_blow == HuntBlow.Rains) Rains(before);
        if (_blow == HuntBlow.Line && _blowIn >= stroke.Sign) Rips();
        if (_blowIn < stroke.Sign) return true;
        // A leap ends with it: she comes down.
        if (_blow == HuntBlow.Leap) Shows(DragonPhase.Over);
        var done = (float)((_blowIn - stroke.Sign) / stroke.Falls);
        if (HuntStroke.IsFire(_blow) && done < 1 && !_burns)
        {
            _moments.Add(DragonMoment.Breathes);
            _burns = true;
        }
        // A step may be longer than a quick blow: its last moment is looked at in any case.
        if (done <= 1 || before < stroke.Sign + stroke.Falls)
        {
            var was = (float)Math.Clamp((before - stroke.Sign) / stroke.Falls, 0, 1);
            foreach (var hunter in Reached)
            {
                var off = Local(hunter.Now.At, _blowYaw);
                if (_struck.Contains(hunter.Now.Entity) || !May(hunter.Now) || !Meets(off, was, Math.Min(done, 1), out var when) || hunter.Now.Flies && !HuntStroke.IsUpTo(_blow, off)) continue;
                // Fire doesn't go through walls. Nobody gets burnt because nobody could look: that is asked again in the next step.
                if (HuntStroke.IsFire(_blow) && _host.Clear(_way!.Feet + Vector3.Transform(HuntStroke.Jet(_blow, when).From, HuntWay.Level(_blowYaw)), hunter.Now.At + Vector3.UnitY * (1 + Sunk(hunter.Now.At))) != true) continue;
                _struck.Add(hunter.Now.Entity);
                hunter.Missed.Remove(_blow);
                if (HuntStroke.OnlyPushes(_blow, off, when)) Hurts(hunter, _blow, off, _blowYaw, HuntNumbers.LightTakes / stroke.Takes, HuntThrow.Nudges);
                else Hurts(hunter, _blow, off, _blowYaw);
            }
            if (done <= 1) return true;
        }
        Shows(DragonPhase.Over);
        if (_burns)
        {
            _burns = false;
            _moments.Add(DragonMoment.StopsBreathing);
            _way!.Wanted = null;
        }
        if (LashesAgain()) return true;
        if (Drawn < stroke.Lasts || SlamsAgain()) return true;
        var (home, spent) = (HuntClips.TailIsHome(_blow), _blow == HuntBlow.SlamLast);
        // The more often in a row it has missed them the longer she does without it. The fire under her burns whoever her breast doesn't get.
        // Nor has it missed whoever something else of hers has thrown out of its way meanwhile.
        if (_hunters.TryGetValue(_aim, out var missed) && !_struck.Contains(_aim) && !(_blow == HuntBlow.Belly && _scorched.ContainsKey(_aim)) && !(_senses.TryGetValue(_aim, out var had) && had.Unhurt < _blowIn)) missed.Missed[_blow] = (_clock, Math.Min(missed.Missed.GetValueOrDefault(_blow).Times + 1, HuntNumbers.MissedMost));
        StopsBlow();
        if (spent) Reels(HuntClips.Tired, HuntClips.Rested);
        (_rest, _still) = (_rages ? Math.Min(Math.Max(Rest, home), HuntRage.RestMost) : Math.Max(Rest, home), _clock + home);
        return false;
    }

    /// <summary>Whoever is still behind her when her tail lies on the other side gets it a second time, the way back: once she is angry, and before that if there are several.</summary>
    private bool LashesAgain()
    {
        if (HuntStroke.Again(_blow) is var again && again == HuntBlow.None || Drawn < HuntClips.LashesBack) return false;
        var there = _hunters.Values.Where(h => May(h.Now) && HuntStroke.Reaches(again, Local(h.Now.At))).ToList();
        if (there.Count < (Part > 0 ? 1 : 2)) return false;
        Begins(again, there[0].Now.Entity);
        return true;
    }

    /// <summary>Whether it came by a place since the last step. A wing goes round so quickly that on a busy server it is behind them before anybody looks again.</summary>
    private bool Meets(Vector3 off, float from, float to, out float when)
    {
        var looks = Math.Max(1, (int)MathF.Ceiling((to - from) / 0.12f));
        for (var i = 1; i <= looks; i++)
            if (HuntStroke.Hits(_blow, off, when = float.Lerp(from, to, (float)i / looks))) return true;
        when = to;
        return false;
    }

    /// <summary>All of her weight goes through her legs as she leaves the ground: whoever is under her or at her side is struck, lightly, for it comes after a second.</summary>
    private void SpringsOff()
    {
        _springs = false;
        foreach (var hunter in Reached)
            // Whoever she wants to stalk she leaps away from, not through.
            if (May(hunter.Now) && Whose(hunter.Now.Entity) != _springsFor && Local(hunter.Now.At) is var off && Math.Abs(off.Y) < 5 && DragonPrey.Flat(off) <= HuntNumbers.SpringsOff)
                Hurts(hunter, HuntBlow.Leap, off with { Z = off.Z + HuntNumbers.ShockAhead }, _way!.Yaw, HuntNumbers.LightTakes / HuntStroke.Of(HuntBlow.Leap).Takes, HuntThrow.Nudges);
    }

    /// <summary>Until just before it comes a blow goes after whoever it is meant for: then they can get out of its way.</summary>
    /// <param name="before">How far her clip was in the step before, and is <paramref name="now"/>.</param>
    private void Follows(HuntStroke stroke, double before, double now)
    {
        var way = _way!;
        var meant = _hunters.GetValueOrDefault(_aim);
        switch (_blow)
        {
            case HuntBlow.Lunge when now < HuntNumbers.LungeSets:
                if (meant is null) break;
                _far = Longer(Local(meant.Now.At));
                Swings(meant);
                break;
            case HuntBlow.Lunge when before < HuntNumbers.LungeSets:
                way.Goes(HuntClips.LungeWay, _far, now);
                break;
            case HuntBlow.Leap when now <= HuntClips.Spring(_hastes).LeavesGround:
                AimsLeap();
                break;
            case HuntBlow.SwipeLeft or HuntBlow.SwipeRight:
                // From where her steps begin it is they that turn her.
                if (HuntClips.WayOf(_blow) is { Count: > 1 } walked && HuntClips.StepsFrom(walked) is var from && now >= from && before < from)
                {
                    _blowYaw = way.Yaw;
                    way.Goes(walked, 1, now);
                }
                break;
            default:
                if (meant is not null && stroke.Turns > 0 && now < stroke.Sign - HuntNumbers.SetsAt) Swings(meant);
                break;
        }
    }

    private void StopsBlow()
    {
        if (_blow == HuntBlow.Belly && _blowIn < HuntClips.BellyBurns.To)
        {
            CloudBreaks();
            Burning(false);
        }
        if (HuntStroke.IsFire(_blow) && _burns) _scars?.BreaksOff();
        Shows(DragonPhase.Over);
        // Off the ground she comes down where she leapt to all the same.
        if (_blow is HuntBlow.Lunge or HuntBlow.Leap || HuntStroke.IsSwipe(_blow) || HuntStroke.IsRage(_blow)) _way?.Halts();
        if (_burns) _moments.Add(DragonMoment.StopsBreathing);
        (_blow, _burns, _springs) = (HuntBlow.None, false, false);
        if (_way is { } way) (way.Wanted, way.Swings) = (null, false);
    }

    /// <summary>What there is to see of the blow, in each of its three moments once.</summary>
    private void Shows(DragonPhase phase, double seconds = 0)
    {
        if (_blow == HuntBlow.None || phase == _blowSaid || _way is not { } way) return;
        _blowSaid = phase;
        // The gob says itself when it is thrown and where it bursts (Spits); before that it is only her head that draws back.
        if (_blow is HuntBlow.Spit or HuntBlow.Rains) return;
        // It has been said while she stalked (Glows).
        if (HuntStroke.IsRage(_blow) && phase == DragonPhase.Sign) return;
        if (HuntStroke.IsRage(_blow)) _markedAt = 0;
        if (_blow == HuntBlow.SwipeBoth)
        {
            foreach (var (does, there, goes, far) in (ReadOnlySpan<(DragonDoes, Vector3, Vector3, float)>)[HuntStroke.Seen(HuntBlow.SwipeLeft), HuntStroke.Seen(HuntBlow.SwipeRight)])
                _host.Does(new(does, phase, way.Feet + Vector3.Transform(there, HuntWay.Level(way.Yaw)), Vector3.Transform(goes, HuntWay.Level(way.Yaw)), far, Seconds: (float)seconds));
            return;
        }
        var (what, at, sweeps, reach) = HuntStroke.Seen(_blow);
        var turn = HuntWay.Level(phase == DragonPhase.Sign || Stroke(_blow) is { } stroke && stroke.Comes < stroke.Sign ? way.Yaw : _blowYaw);
        // Her feet have yet to carry her there.
        if (_blow == HuntBlow.Lunge && phase == DragonPhase.Sign) at += Vector3.UnitZ * HuntNumbers.LungeGoes * _far;
        var place = what == DragonDoes.Breath ? Mouth : what == DragonDoes.Leap && way.Part == HuntPart.Leaps ? way.LeapsTo : way.Feet + Vector3.Transform(at, turn);
        _host.Does(new(what, phase, place, Vector3.Transform(sweeps, turn), reach, Seconds: (float)seconds));
    }

    private void IsDazed(DragonPhase phase, double seconds = 0)
    {
        if (phase == _dazedSaid || _way is not { } way) return;
        _dazedSaid = phase;
        _host.Does(new(DragonDoes.Dazed, phase, way.Feet, Ahead, 10, Seconds: (float)seconds));
        if (phase == DragonPhase.Now && _scars?.NoPlace is { } why) _host.Say($"the ground beside her head stays as it is, and may keep them from finishing her with the scene: {why}");
    }

    private void Net(HuntNet net)
    {
        _host.Net(net);
        _netOn = net is HuntNet.Falls or HuntNet.OnHer or HuntNet.Half or HuntNet.Tears;
        if (_scars is not null) _scars.NetHangs = net == HuntNet.Hangs || _netOn;
        DragonDoes? does = net switch { HuntNet.Falls or HuntNet.OnTheGround => DragonDoes.NetFalls, HuntNet.OnHer => DragonDoes.NetOnHer, HuntNet.Burst or HuntNet.Slips => DragonDoes.NetBursts, _ => null };
        if (does is { } what) _host.Does(new(what, DragonPhase.Now, net is HuntNet.OnHer or HuntNet.Burst or HuntNet.Slips && _way is { } way ? way.Feet : new(0, _ground, 0), Reach: 8, Hard: net == HuntNet.Slips ? HuntNumbers.SlipsHard : 1));
    }

    private bool May(in DragonVisitor who) => who.Up && !who.AtBase && !DragonPrey.Spared(who, _host.Rules);

    // ---------------------------------------------------------------------------------------------------- how it goes on

    private void IsDazed()
    {
        StopsBlow();
        Halts();
        (_beaten, _reels, _up) = (false, 0, HuntUp.None);
        ChainsEnd();
        FinaleEnds();
        // What hasn't flown up yet doesn't any more; what is in the air comes down and does nothing (Lands).
        _rocks.Clear();
        _chips.Clear();
        // And her fire runs no farther in an old trench: it would glow at the feet of whoever comes to climb on her, for nothing.
        _glows.Clear();
        _moments.Add(DragonMoment.LiesStill);
        _host.Tell(Last ? HuntNews.DownAgain : HuntNews.Dazed, default);
        // Beaten under the net: it comes off her as she sinks.
        if (_netOn) Net(HuntNet.Slips);
        Go(HuntStage.Dazed);
        // One without a clip in which she sinks lies there at once.
        IsDazed(DragonPhase.Sign, HuntNumbers.Once(HuntClips.DazedIn));
    }

    private void Leaves(HuntEnd why)
    {
        StopsBlow();
        Halts();
        FireBreaksOff();
        StormEnds();
        ChainsEnd();
        FinaleEnds();
        DiveEnds();
        Cools();
        (_reels, _up, _toCharge) = (0, HuntUp.None, false);
        _steed.Takes = null;
        if (why != HuntEnd.CameTo) _host.Tell(HuntNews.Flew, default);
        // Whatever still holds her comes off.
        if (_netOn) Net(HuntNet.Slips);
        _why = why;
        Go(HuntStage.Leaves);
        if (_way is not { } way) return;
        way.Free = true;
        way.TakeOff();
        way.FliesOn();
    }

    private void Finish(HuntEnd how)
    {
        // However it ends: whoever has her next doesn't get her with a net on.
        if (_netOn) Net(HuntNet.Slips);
        Shows(DragonPhase.Over);
        FireIs(DragonPhase.Over);
        StormEnds();
        ChainsEnd();
        FinaleEnds();
        DiveEnds();
        WindStops();
        Cools();
        End = how;
        Go(HuntStage.Over);
        _host.Say($"a hunt for a dragon: {how} after {_clock:0} s, she has {_steed.Health:0.00} of her health, the net held to {Hold:0.00}, she heard them {Caught} times, {_hurt.Count} hurt her, {_blowsDug} of {_blowsAll} of her everyday blows tore up the ground");
    }

    private void Go(HuntStage stage)
    {
        (Stage, _in, _awaits, _stays) = (stage, 0, default, false);
        if (stage is not (HuntStage.Dazed or HuntStage.Finishes)) IsDazed(DragonPhase.Over);
    }

    // -------------------------------------------------------------------------------------------------- what is seen of it

    private DragonClip Wants() => Under(Does());
    /// <summary>As she does it now: under the net otherwise than without it.</summary>
    private DragonClip Under(DragonClip clip) => Stage == HuntStage.Fights ? HuntClips.Held(clip) : clip;
    private bool IsOn(HuntBlow blow) => Under(HuntClips.Of(blow, _rages)).Shown == _looks.Clip.Shown;

    private DragonClip Does() => Stage switch
    {
        HuntStage.Circles => DragonClips.Glide,
        HuntStage.Dazed => _in < HuntClips.DazedIn.Seconds ? HuntClips.DazedIn : _in >= DazedFor - HuntClips.DazedOut.Seconds ? HuntClips.DazedOut : _looks.Clip == HuntClips.Slain || _looks.Clip == HuntClips.DazedAgain ? HuntClips.DazedAgain : HuntClips.Dazed,
        HuntStage.Finishes => FinishLooks,
        HuntStage.Returns => Returning(),
        HuntStage.Netted => _in < HuntClips.NetFalls.Seconds ? HuntClips.NetFalls : HuntClips.Struggles,
        HuntStage.Tears => HuntClips.Tears,
        _ => _way!.Part switch
        {
            HuntPart.Falls => HuntClips.Falls,
            // On a slow server her feet are there before her blow is: until then that goes on.
            HuntPart.Flares or HuntPart.Stands when _up == HuntUp.Lands && _way.Slopes => HuntClips.Slopes,
            HuntPart.Flares => Stage == HuntStage.Up ? HuntClips.FlaresAtOnce : HuntClips.Flares,
            HuntPart.Crouches => HuntClips.Crouches,
            HuntPart.Rises => _way.LetsGo ? HuntClips.HoverOut : HuntClips.Rises,
            HuntPart.Away when _up == HuntUp.None => _way.LetsGo ? DragonClips.Launch : HuntClips.Rises,
            HuntPart.Circles => DragonClips.Glide,
            // Her landing goes on when she stands: her weight sinks into her legs, and her head goes down to the bait.
            _ when Stage == HuntStage.Eats && _looks.Clip == HuntClips.Flares && !HuntClips.Flares.Loops && _looks.At < HuntClips.Flares.Seconds => HuntClips.Flares,
            _ => Stage != HuntStage.Eats ? InAFight() : _growled ? HuntClips.Listens : HuntClips.Eats,
        },
    };

    private Vector3 Ahead => Vector3.Transform(Vector3.UnitZ, HuntWay.Level(_way!.Yaw));
    /// <summary>Before her as she stands and looks ahead. How long a gob flies is reckoned from here; where it leaves her is <see cref="FromHerJaws"/>.</summary>
    private Vector3 Mouth => _way!.Feet + Vector3.Transform(DragonNumbers.Turns + DragonNumbers.Mouth, HuntWay.Level(_way.Yaw));
    /// <summary>Where her jaws are at a second of a clip in which she spits, as her body is now: on the ground, and as she hangs in the air with her nose up.</summary>
    private Vector3 FromHerJaws(DragonClip clip, double at) => OfHer(HuntStroke.JetAt(clip, at).From);
    /// <summary>A place of her body, as that is now: metres from her feet to her right, up and ahead.</summary>
    private Vector3 OfHer(Vector3 place) => _steed.Now is { } body ? Off(body.Feet) + Vector3.Transform(place, body.Attitude) : Mouth;
    /// <summary>A place in her own axes from her feet: X right, Z ahead.</summary>
    private Vector3 Local(Vector3 at) => Local(at, _way!.Yaw);
    private Vector3 Local(Vector3 at, float yaw) => Vector3.Transform(Undug(at) - Undug(_way!.Feet), Quaternion.Conjugate(HuntWay.Level(yaw)));
    private Vector3 Off(WorldPosition at) => new((float)(at.X - _bait.X), (float)(at.Y - _bait.Y), (float)(at.Z - _bait.Z));
}
