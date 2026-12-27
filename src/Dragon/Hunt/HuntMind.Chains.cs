// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What the chains ask the running game.</summary>
internal partial interface IHuntHost
{
    /// <summary>Where the harpoon throwers stand, metres from the bait: the one at the post with the core first. None: there are none, and her time in the air goes as if there never had been.</summary>
    IReadOnlyList<Vector3> Throwers => [];
    /// <summary>All saddles, including a wild mount being tamed.</summary>
    bool Sits(EntityId player) => false;
    /// <summary>Only the shooter gets the result, even if somebody else has the thrower now.</summary>
    void AnswerShot(EntityId player, HarpoonReply reply) { }
}

/// <summary>What the players' chains do with her.</summary>
internal enum HuntTied : byte
{
    None,
    /// <summary>One holds her in the air.</summary>
    One,
    /// <summary>Both: she hangs between them for one held breath.</summary>
    Taut,
    /// <summary>They tear her down, and through the ground.</summary>
    Falls,
    /// <summary>She lies bound; and gets out of it.</summary>
    Lies, Frees,
    /// <summary>Her rage begins where she lies: the glow in her runs into the chains, and with her roar they burst (HuntMind.Charge.cs).</summary>
    Burns,
}

/// <summary>
/// The harpoon throwers at the trap's posts (out/dragon/chains/CHAINS.md). While she is up in the air anybody can load one and shoot at her: one chain holds her for a while, two of them bring her down, and what was left of
/// her time in the air falls away.
/// </summary>
internal sealed partial class HuntMind
{
    private readonly HuntThrower[] _throwers = [new(0), new(1)];
    private HuntTied _tied;
    private double _tiedIn, _tiedFor;
    /// <summary>The one whose chain has held her first; and how often it has pulled at her by now.</summary>
    private int _first, _pulled;
    /// <summary>Two chains have brought her down in this time in the air: that happens once in each.</summary>
    private bool _broughtDown;
    /// <summary>Her rage has begun where she lay bound, on her left side or on her right: she gets up out of that. Null: it hasn't.</summary>
    private bool? _chargesBound;
    /// <summary>For which time in the air the throwers have been made ready.</summary>
    private int _readyFor;
    /// <summary>What she was at as the chain took her and hadn't done yet: that comes as soon as it has burst.</summary>
    private HuntAct? _cutShort;
    /// <summary>Whom at a thrower one of her strips goes for in this time in the air; and whether that is settled.</summary>
    private (bool Settled, EntityId Who) _goesFor;
    /// <summary>Where she strikes the ground and where she comes to rest. Null: nothing around here is free enough for it.</summary>
    private (Vector3 Strikes, Vector3 Rests)? _furrow;
    /// <summary>So long both of them hold her before she is torn down.</summary>
    private double _breath;
    /// <summary>How she was lately: whoever shoots at her sees her a little later than she is.</summary>
    private readonly List<(double At, Vector3 Place, Quaternion Turn)> _was = [];
    private readonly HashSet<EntityId> _whipped = [], _ploughed = [];

    /// <summary>For whoever shows them. Empty: there are none in this fight.</summary>
    internal IReadOnlyList<HuntThrower> Throwers => HasThrowers ? _throwers : [];
    private bool HasThrowers { get; set; }
    internal HuntTied IsTied => _tied;
    /// <summary>Seconds of that.</summary>
    internal double TiedFor => _tiedIn;
    /// <summary>One of them, or both, hold her down on the ground: what hits her counts more, and nothing of hers gets at anybody.</summary>
    internal bool IsBound => _tied is HuntTied.Lies or HuntTied.Frees or HuntTied.Burns;
    /// <summary>How hard she pulls at the chains, and how much the first one glows before it bursts: 0 to 1.</summary>
    internal float ChainPull => _tied switch { HuntTied.One => _way?.Leash?.Pull ?? 0, HuntTied.None => 0, HuntTied.Lies => Heaves(HuntClips.BoundHeaves), HuntTied.Frees => Heaves(HuntClips.FreeHeaves), HuntTied.Burns => MathF.Max(Heaves([HuntClips.ChargeHeaves]), 0.4f + 0.6f * ChainHeat), _ => 1 };
    internal float ChainHeat => _tied switch
    {
        HuntTied.One => (float)Math.Clamp(1 - (_tiedFor - _tiedIn) / ChainNumbers.GetsHot, 0, 1),
        HuntTied.Burns => (float)Math.Clamp((_charged - ChainNumbers.GlowsAt) / (HuntClips.ChainsBurst[^1] - ChainNumbers.GlowsAt), 0, 1),
        _ => 0,
    };
    /// <summary>Seconds since she struck the ground, torn down; below 0: she hasn't. And the point she turns about, metres from the bait.</summary>
    internal double Struck => _way?.Struck ?? -1;
    internal Vector3 Her => _was.Count == 0 ? _at : _was[^1].Place;
    /// <summary>On which side of her the first chain pulls: her clips are made for either.</summary>
    internal bool TiedLeft { get; private set; }

    /// <summary>How she looks on the chains.</summary>
    private DragonClip InChains(HuntWay way) => way.Part switch
    {
        HuntPart.Leashed when _tied == HuntTied.Taut => HuntClips.Between(TiedLeft),
        HuntPart.Leashed => way.In < HuntClips.Jerked(TiedLeft).Seconds ? HuntClips.Jerked(TiedLeft) : HuntClips.PullsAt(TiedLeft),
        HuntPart.Torn when way.Struck < 0 => HuntClips.TornDown(TiedLeft),
        _ when way.Struck < HuntClips.Strikes(TiedLeft).Seconds && _tied != HuntTied.Frees => HuntClips.Strikes(TiedLeft),
        _ => _tied == HuntTied.Frees ? HuntClips.Frees(TiedLeft) : HuntClips.Bound(TiedLeft),
    };

    private float Heaves(IReadOnlyList<double> moments) => moments.Max(m => (float)Math.Clamp(1 - Math.Abs((_tied == HuntTied.Lies && _tiedIn >= ChainNumbers.Settles ? (_tiedIn - ChainNumbers.Settles) % ChainNumbers.LiesOnce : _tied == HuntTied.Lies ? -1 : _tiedIn) - m - 0.15) / 0.45, 0.25, 1));

    // ----------------------------------------------------------------------------------------------- what the players do

    /// <summary>The player asked to leave. A delayed offer from the same press must not put them back.</summary>
    internal void LetsGoOfThrower(EntityId player)
    {
        if (At(player) is null) return;
        if (_hunters.TryGetValue(player, out var hunter)) hunter.MayTakeAt = _clock + 0.5;
        LeavesThrower(player, "by themselves");
    }

    /// <summary>Somebody takes hold of a thrower. False: they can't now.</summary>
    internal bool TakesThrower(EntityId player, int index)
    {
        if (!HasThrowers || index < 0 || index >= _throwers.Length || !_throwers[index].MayBeTaken || At(player) is not null) return false;
        var thrower = _throwers[index];
        if (!_hunters.TryGetValue(player, out var hunter) || _clock < hunter.MayTakeAt || !MayStand(Here(player), thrower, ChainNumbers.Takes)) return false;
        thrower.Takes(player, _clock);
        _host.Say(FormattableString.Invariant($"thrower {index}: player {player.Value} takes hold of it, she is {FarFrom(thrower):0} m from it, {_in:0.0} s into her time in the air"));
        if (thrower.Does == ThrowerDoes.Stands) thrower.Goes(ThrowerDoes.Winds);
        return true;
    }

    /// <summary>The thrower somebody stands at.</summary>
    internal HuntThrower? At(EntityId player) => player.IsNone ? null : _throwers.FirstOrDefault(t => t.Who == player);

    // A prompt or a shot can come after the player has died, moved or left, before the next step sees it.
    private DragonVisitor Here(EntityId player) => _host.Players().FirstOrDefault(who => who.Entity == player);

    private bool MayStand(in DragonVisitor who, HuntThrower thrower, double within) =>
        !who.Entity.IsNone && who.Up && who.Health > 0 && !who.Flies && !who.OnDragon && !who.AtBase && !who.Holds && who.Helps.IsNone && who.Horse.IsNone && !_host.Sits(who.Entity) && !Lies(who.Entity)
        && DragonPrey.Flat(who.At - thrower.Foot) <= within && Math.Abs(who.At.Y - thrower.Foot.Y) <= 2.5;

    private bool StaysAt(HuntThrower thrower, in DragonVisitor who) =>
        MayStand(who, thrower, ChainNumbers.Takes + 1.5) && _clock - thrower.Since <= ChainNumbers.StandsMost;

    /// <summary>For the log: why somebody can't stay there.</summary>
    private string WhyNot(HuntThrower thrower, in DragonVisitor who) => who.Entity.IsNone ? "they are gone" : !who.Up || who.Health <= 0 ? "they are down" : _clock - thrower.Since > ChainNumbers.StandsMost ? "they stood there too long"
        : DragonPrey.Flat(who.At - thrower.Foot) > ChainNumbers.Takes + 1.5 ? "they are away from it" : "they can't stand there now";

    /// <summary>How far she is from a thrower, by the place on her that is nearest to it.</summary>
    private float FarFrom(HuntThrower thrower)
    {
        if (_was.Count == 0) return (_at - thrower.Pivot).Length();
        var (her, least) = (_was[^1], float.PositiveInfinity);
        for (var i = 0; i < ChainHold.All.Count; i++) least = MathF.Min(least, ChainHold.Far(i, her.Place - thrower.Pivot, her.Turn));
        return least;
    }

    // Even when her body is asleep and the fight itself cannot go on.
    private void CheckGunners()
    {
        foreach (var thrower in _throwers)
            if (!thrower.Who.IsNone && (!_hunters.TryGetValue(thrower.Who, out var who) || !StaysAt(thrower, who.Now))) LeavesThrower(thrower.Who, WhyNot(thrower, who?.Now ?? default));
    }

    /// <summary>They let go of it: it stays as it is, and one that isn't wound yet goes slack.</summary>
    /// <param name="why">For the log.</param>
    internal void LeavesThrower(EntityId player, string why)
    {
        if (At(player) is not { } thrower) return;
        var stood = _clock - thrower.Since;
        thrower.Leaves();
        _host.Say(FormattableString.Invariant($"thrower {thrower.Index}: player {player.Value} leaves it after {stood:0.0} s and {thrower.Shots} shots, {why}; they turned {thrower.Turned:0} degrees with it, {thrower.Fastest:0} a second at the most"));
        if (thrower.Does == ThrowerDoes.Winds) thrower.Goes(ThrowerDoes.Stands);
    }

    /// <summary>The last shot that didn't count, for the log: whatever a player's game sends, it isn't filled with them.</summary>
    private double _refused = double.NegativeInfinity;

    /// <summary>They shoot.</summary>
    /// <param name="looks">The way they look, one metre long.</param>
    /// <param name="late">Seconds by which what they saw was late.</param>
    internal bool Shoots(EntityId player, Vector3 looks, double late)
    {
        if (At(player) is not { Does: ThrowerDoes.Loaded } thrower || !(looks.LengthSquared() is > 0.9f and < 1.1f))
        {
            // Every trap hears of every shot: only the one they stand at, or stood at last, has anything to say to it.
            if (_clock - _refused >= 0.5 && _throwers.FirstOrDefault(t => t.Who == player || t.Who.IsNone && t.Last == player) is { } its)
            {
                _refused = _clock;
                _host.Say(FormattableString.Invariant($"thrower {its.Index}: a shot of player {player.Value} doesn't count, {(its.Who.IsNone ? "they have just left it" : $"it isn't loaded: {its.Does}")}"));
            }
            return false;
        }
        if (Here(player) is var here && !StaysAt(thrower, here))
        {
            LeavesThrower(player, WhyNot(thrower, here));
            return false;
        }
        thrower.Looks = looks;
        thrower.Shoots(ChainBolt.Shot(thrower.Pivot, Vector3.Normalize(looks)), Math.Clamp(late, 0, ChainNumbers.LateMost));
        _host.Does(new(DragonDoes.Harpoon, DragonPhase.Now, thrower.Pivot, thrower.Bolt!.Value.Way, Reach: 6));
        return true;
    }

    // ------------------------------------------------------------------------------------------------------- each step

    /// <summary>In every step in which she can be steered, whatever she is at.</summary>
    private void Chains(double seconds, Vector3 at, Quaternion turn)
    {
        var feet = _host.Throwers;
        if (feet.Count < _throwers.Length)
        {
            if (HasThrowers) AreGone(at);
            HasThrowers = false;
            return;
        }
        HasThrowers = true;
        _was.Add((_clock, at, turn));
        while (_was.Count > 2 && _was[1].At < _clock - ChainNumbers.LateMost - 0.1) _was.RemoveAt(0);
        // A new time in the air: whatever was broken in the last one has been set right again.
        if (Stage == HuntStage.Up && _readyFor != _ups)
        {
            (_readyFor, _broughtDown, _goesFor) = (_ups, false, default);
            foreach (var thrower in _throwers)
                if (thrower.Does is ThrowerDoes.Breaks or ThrowerDoes.Broken) thrower.Goes(ThrowerDoes.Sleeps);
        }
        for (var i = 0; i < _throwers.Length; i++)
        {
            var thrower = _throwers[i];
            thrower.Foot = feet[i];
            (thrower.In, thrower.ChainIn) = (thrower.In + seconds, thrower.ChainIn + seconds);
            thrower.Watches(seconds);
            Tends(thrower);
            if (thrower.Bolt is not null) Flies(thrower, seconds);
            Chained(thrower, seconds);
        }
    }

    /// <summary>The throwers are gone in the middle of it, posts and all. Up there she is free at once; on the ground she gets onto her feet first.</summary>
    private void AreGone(Vector3 at)
    {
        var was = _tied;
        // Then ChainsEnd leaves her as she is.
        _tied = HuntTied.None;
        ChainsEnd();
        switch (was)
        {
            case HuntTied.One or HuntTied.Taut:
                GoesOn(at);
                break;
            case HuntTied.Falls or HuntTied.Frees:
                // The way she is on goes on, whatever holds her.
                _tied = was;
                break;
            case HuntTied.Lies:
                (_tied, _tiedIn) = (HuntTied.Frees, 0);
                break;
        }
    }

    /// <summary>Whether there is anything to do for them now, or will be soon.</summary>
    private bool ThrowersWake => Stage == HuntStage.Up && !_beaten && !_broughtDown && !_plunges && (_up is >= HuntUp.Rises and < HuntUp.Soars || _tied is HuntTied.One or HuntTied.Taut)
        && _in >= (_ups <= 1 ? HuntClips.RoarEnds + HuntNumbers.Crouches + ChainNumbers.FreeFirst : ChainNumbers.FreeAgain);

    private void Tends(HuntThrower thrower)
    {
        var wake = ThrowersWake;
        switch (thrower.Does)
        {
            case ThrowerDoes.Sleeps when wake:
                thrower.Goes(ThrowerDoes.Wakes);
                thrower.Looks = _ahead;
                _host.Does(new(DragonDoes.Harpoon, DragonPhase.Sign, thrower.Foot, _ahead, Reach: 4, Seconds: (float)ChainNumbers.Wakes));
                break;
            // A chain that holds her or flies has its own end.
            case ThrowerDoes.Wakes or ThrowerDoes.Stands or ThrowerDoes.Winds or ThrowerDoes.Loaded or ThrowerDoes.Rewinds when !wake:
                LeavesThrower(thrower.Who, "it folds up");
                if (thrower.Chain == ChainDoes.Falls) thrower.Goes(ChainDoes.Drops, HarpoonPlay.DropsFor);
                thrower.Goes(ThrowerDoes.Folds);
                break;
            case ThrowerDoes.Wakes when thrower.In >= ChainNumbers.Wakes:
                thrower.Goes(ThrowerDoes.Stands);
                break;
            case ThrowerDoes.Winds when thrower.In >= ChainNumbers.Winds:
                thrower.Goes(ThrowerDoes.Loaded);
                break;
            case ThrowerDoes.Shoots when thrower.Bolt is null && thrower.Chain is ChainDoes.Falls or ChainDoes.Drops && thrower.In >= ChainNumbers.Shoots:
                thrower.Goes(ThrowerDoes.Rewinds);
                break;
            // It is wound by whoever stands at it; with nobody there it takes as long, and then waits for one with its bow slack.
            case ThrowerDoes.Rewinds when thrower.In >= ChainNumbers.Rewinds - ChainNumbers.Shoots:
                thrower.Goes(thrower.Who.IsNone ? ThrowerDoes.Stands : ThrowerDoes.Loaded);
                break;
            case ThrowerDoes.Holds when !thrower.Who.IsNone && thrower.In >= ChainNumbers.GoesOn:
                LeavesThrower(thrower.Who, "its chain holds her");
                break;
            // Its chain has torn or melted off, or fallen: there is nothing left for it to hold.
            case ThrowerDoes.Holds when thrower.Chain == ChainDoes.None:
                LeavesThrower(thrower.Who, "it folds up");
                thrower.Goes(ThrowerDoes.Folds);
                break;
            case ThrowerDoes.Breaks when thrower.In >= ChainNumbers.Breaks:
                thrower.Goes(ThrowerDoes.Broken);
                break;
            case ThrowerDoes.Broken when wake && _clock >= thrower.ReadyAt - ChainNumbers.Wakes:
                thrower.Goes(ThrowerDoes.Wakes);
                thrower.In = _clock - (thrower.ReadyAt - ChainNumbers.Wakes);
                thrower.Looks = _ahead;
                _host.Does(new(DragonDoes.Harpoon, DragonPhase.Sign, thrower.Foot, _ahead, Reach: 4, Seconds: (float)ChainNumbers.Wakes));
                break;
            case ThrowerDoes.Broken when Stage != HuntStage.Up:
                thrower.Goes(ThrowerDoes.Folds);
                break;
            case ThrowerDoes.Folds when thrower.In >= ChainNumbers.Folds:
                thrower.Goes(ThrowerDoes.Sleeps);
                break;
        }
        // The jet may have knocked them off earlier in this same step. Since belongs to the thrower.
        if (thrower.CanBurn(_clock) && IsBurnt(thrower.Foot))
            Breaks(thrower, burnt: true);
    }

    /// <summary>The jet of her strip goes over it just now.</summary>
    private bool IsBurnt(Vector3 foot)
    {
        if (_fire is not { } fire || _fireSaid != DragonPhase.Now) return false;
        var off = foot - _strip.From;
        var along = Vector3.Dot(off, _strip.Way);
        return along >= -1 && along <= fire.Front && along >= fire.Front - 6 && (off - _strip.Way * along) is var aside && DragonPrey.Flat(aside) <= DragonNumbers.StripWide + 1;
    }

    private void Breaks(HuntThrower thrower, bool burnt = false)
    {
        thrower.ReadyAt = burnt ? _clock + ChainNumbers.BurntFor : double.PositiveInfinity;
        LeavesThrower(thrower.Who, "it breaks");
        thrower.Goes(ThrowerDoes.Breaks);
        _host.Does(new(DragonDoes.Harpoon, DragonPhase.Over, thrower.Foot, _ahead, Reach: 5));
    }

    /// <summary>A bolt on its way. It is looked at against where she was as whoever shot it saw her: so it runs ahead of the clock by what their picture is late.</summary>
    private void Flies(HuntThrower thrower, double seconds)
    {
        var (bolt, late) = (thrower.Bolt!.Value, thrower.Late);
        // The first look begins at its first moment, whenever the word of it came.
        var (from, to) = (thrower.Age, thrower.Age == 0 ? late + seconds : thrower.Age + seconds);
        thrower.Age = to;
        var steps = Math.Max(1, (int)Math.Ceiling((to - from) / 0.02));
        for (var i = 1; i <= steps; i++)
        {
            var (before, age) = (double.Lerp(from, to, (i - 1.0) / steps), double.Lerp(from, to, (double)i / steps));
            var ends = bolt.Ends(thrower.Pivot, before, ref age);
            var (was, now) = (bolt.At(before), bolt.At(age));
            // Even the piece that reaches her must be clear. The ground query may still be waiting for a cell.
            if (GroundAt(now) is { } ground && now.Y < ground)
            {
                Misses(thrower, now with { Y = ground }, "goes into the ground");
                return;
            }
            var clear = _host.Clear(was, now);
            if (clear is not true)
            {
                if (clear is false) Misses(thrower, was, "has something in its way", HarpoonCame.Blocked);
                else Misses(thrower, was, "has no clear path yet");
                return;
            }
            // In this step it is as old as `to`, and she is where she is now.
            var (place, turn) = Was(_clock - (to - age));
            var (first, last) = (Vector3.Transform(was - place, Quaternion.Conjugate(turn)), Vector3.Transform(now - place, Quaternion.Conjugate(turn)));
            var near = Vector3.Lerp(first, last, Nearest(first, last));
            var (off, sits) = (ChainHold.Off(near), ChainHold.Nearest(near));
            var far = ChainHold.Far(sits, place - thrower.Pivot, turn);
            if (off < thrower.Past.Off) thrower.Past = (off, far);
            if (off <= ChainNumbers.HoldsWithin && far <= ChainNumbers.BoltFar && (ends || Goes(first, last, near) || i == steps && ChainHold.Off(last) <= ChainNumbers.HoldsWithin / 2))
            {
                if (IsHeldBy(thrower, sits)) return;
                Misses(thrower, now, FormattableString.Invariant($"goes into her and doesn't hold, for nothing can hold her now ({Stage}, {_up}, {_way?.Part})"), HarpoonCame.Glanced);
                return;
            }
            if (!ends) continue;
            if (thrower.Past.Far > ChainNumbers.BoltFar) Misses(thrower, now, "is too far: its chain is at its end", HarpoonCame.TooFar, thrower.Past.Far);
            else Misses(thrower, now, "goes past her", HarpoonCame.Missed, thrower.Past.Off);
            return;
        }

        // Where on this piece of its way it is nearest to her.
        static float Nearest(Vector3 first, Vector3 last)
        {
            var (best, least) = (1f, float.MaxValue);
            for (var s = 0; s <= 4; s++)
                if (ChainHold.Off(Vector3.Lerp(first, last, s / 4f)) is var off && off < least) (best, least) = (s / 4f, off);
            return best;
        }
        // It comes no nearer any more: this is where it holds.
        static bool Goes(Vector3 first, Vector3 last, Vector3 near) => ChainHold.Off(last + (last - first) * 0.25f) >= ChainHold.Off(near) - 0.05f;
    }

    private void Misses(HuntThrower thrower, Vector3 at, string why, HarpoonCame came = HarpoonCame.Missed, float metres = 0)
    {
        thrower.Misses(at);
        _host.AnswerShot(thrower.By, new(came, metres));
        var past = float.IsFinite(thrower.Past.Off) ? FormattableString.Invariant($"at the nearest it was {thrower.Past.Off:0.0} m off her, and she {thrower.Past.Far:0} m from it") : FormattableString.Invariant($"she is {FarFrom(thrower):0} m from it");
        _host.Say(FormattableString.Invariant($"thrower {thrower.Index}, shot {thrower.Shot} of player {thrower.By.Value}: no hit, it {why}, {(at - thrower.Pivot).Length():0} m from it; {past}; their picture was {thrower.Late:0.00} s late"));
    }

    /// <summary>Where she was then.</summary>
    private (Vector3 Place, Quaternion Turn) Was(double when)
    {
        for (var i = _was.Count - 1; i > 0; i--)
            if (_was[i - 1].At <= when)
            {
                var (a, b) = (_was[i - 1], _was[i]);
                var share = (float)Math.Clamp((when - a.At) / Math.Max(b.At - a.At, 1e-6), 0, 1);
                return (Vector3.Lerp(a.Place, b.Place, share), Quaternion.Slerp(a.Turn, b.Turn, share));
            }
        return (_was[0].Place, _was[0].Turn);
    }

    // ----------------------------------------------------------------------------------------------- the chain holds her

    /// <summary>She is up there, and nothing says that she can't be held.</summary>
    private bool MayBeHeld => Stage == HuntStage.Up && !_beaten && !_broughtDown && !_plunges
        && (_tied == HuntTied.One || _tied == HuntTied.None && _up is >= HuntUp.Rises and < HuntUp.Soars && _way is { Part: HuntPart.Rises or HuntPart.Flies or HuntPart.Away or HuntPart.Hovers });

    /// <summary>A bolt is home. False: it glances off her, for she lies there already, or she is past being held.</summary>
    private bool IsHeldBy(HuntThrower thrower, int sits)
    {
        if (!MayBeHeld) return false;
        thrower.Hits(sits);
        _host.AnswerShot(thrower.By, new(HarpoonCame.Hit));
        _host.Say(FormattableString.Invariant($"thrower {thrower.Index}, shot {thrower.Shot} of player {thrower.By.Value}: hit, {thrower.Past.Off:0.0} m off her and {thrower.Past.Far:0} m from it; their picture was {thrower.Late:0.00} s late"));
        var hold = OnHer(sits);
        _host.Does(new(DragonDoes.Chained, DragonPhase.Now, hold, Vector3.Normalize(thrower.Pivot - hold), Reach: 8));
        if (_tied == HuntTied.One) TakesBoth(thrower);
        else TakesOne(thrower);
        return true;
    }

    /// <summary>Where that place on her is now.</summary>
    private Vector3 OnHer(int sits) => _was.Count == 0 ? _at : _was[^1].Place + Vector3.Transform(ChainHold.All[sits].Body, _was[^1].Turn);

    private void TakesOne(HuntThrower thrower)
    {
        var way = _way!;
        _cutShort = _up switch { HuntUp.ComesRound or HuntUp.Burns => HuntAct.Strip, HuntUp.Nears when !_stormSaid => _hangsFor, _ => null };
        FireBreaksOff();
        StormEnds();
        SeeksNothing();
        _tosses = null;
        var alone = _hunters.Values.Count(h => h.Now.Up && DragonPrey.Flat(h.Now.At) <= HuntNumbers.SeesWithin) <= 1;
        (_tied, _tiedIn, _tiedFor, _first, _pulled, _up) = (HuntTied.One, 0, alone ? ChainNumbers.HoldsForOne : ChainNumbers.HoldsFor, thrower.Index, 1, HuntUp.Tied);
        TiedLeft = Vector3.Dot(thrower.Pivot - _at, Vector3.Transform(Vector3.UnitX, HuntWay.Level(way.Yaw))) < 0;
        var pulls = HuntClips.ChainPulls(_tiedFor);
        way.Leashes(new(thrower.Pivot, Swings(thrower, pulls.Count), pulls));
        _moments.Add(DragonMoment.BreaksOff);
        // It hurts. Her roar comes when it bursts, or when she tears free.
        _host.Sounds(DragonKinds.Pain);
        _host.Say(FormattableString.Invariant($"up there: the chain of thrower {thrower.Index} holds her at {Told(_at)}, {(_at - thrower.Pivot).Length():0} m from it, for {_tiedFor:0} s, {_in:0.0} s into her time in the air"));
    }

    /// <summary>The posts of the trap, each beside its thrower.</summary>
    private Vector3 Post(int index) => new Vector3(_ahead.Z, 0, -_ahead.X) * (index == 0 ? HuntNumbers.PostsApart / 2 : -HuntNumbers.PostsApart / 2) - _ahead * HuntNumbers.PostsBehind;

    /// <summary>The places she beats to round the thrower: from where she is round to the clearing before the posts, for there she will come down, and then from one side of it to the other. Never past the post beside
    /// the thrower, for the chain would run through it.</summary>
    private List<Vector3> Swings(HuntThrower thrower, int many)
    {
        var pivot = thrower.Pivot;
        // Degrees from straight ahead, outwards: away from the other post.
        var (ahead, outwards) = (HuntWay.YawOf(_ahead), thrower.Index == 0 ? 1 : -1);
        float Round(Vector3 at) => outwards * HuntWay.Off(ahead, HuntWay.YawOf((at - pivot) with { Y = 0 }));
        var post = Round(Post(thrower.Index));
        var now = Round(_at) is var is_ && is_ < post ? is_ + 360 : is_;
        now = Math.Clamp(now, post + ChainNumbers.PassesPost, post + 360 - ChainNumbers.PassesPost);
        var side = now > -ChainNumbers.SwingsInside ? -1 : 1;
        List<Vector3> all = [];
        while (all.Count < many)
        {
            var way = -ChainNumbers.SwingsInside - now;
            if (Math.Abs(way) <= ChainNumbers.SwingsBy)
            {
                way += side * ChainNumbers.SwingsBy / 2;
                side = -side;
            }
            way = Math.Clamp(way, -ChainNumbers.ComesRound, ChainNumbers.ComesRound);
            var from = all.Count > 0 ? all[^1] : _at;
            Vector3? next = null;
            // Where something stands in her way she comes less far, or first of all stays about where she is.
            foreach (var share in (float[])[1, 0.7f, 0.4f, 0])
                if (There(now + way * share) is { } place && IsFree(from, place))
                {
                    (next, now) = (place, now + way * share);
                    break;
                }
            if (next is null && all.Count == 0)
                foreach (var turn in (int[])[15, -15, 30, -30, 45, -45, 60, -60, 80, -80, 100, -100, 125, -125, 150, -150])
                    if (now + turn is var to && to >= post + ChainNumbers.PassesPost && to <= post + 360 - ChainNumbers.PassesPost && There(to) is { } place && IsFree(from, place))
                    {
                        (next, now) = (place, to);
                        break;
                    }
            // Trees everywhere: she stays where she is.
            all.Add(next ?? from);
        }
        return all;

        Vector3? There(float round)
        {
            var place = pivot + Vector3.Transform(Vector3.UnitZ, HuntWay.Level(ahead + outwards * round)) * ChainNumbers.HangsOff;
            place.Y = (GroundAt(place) ?? _ground) + ChainNumbers.HangsHigh;
            return IsFree(place, place) ? place : null;
        }
        bool IsFree(Vector3 from, Vector3 to)
        {
            for (var share = from == to ? 1 : 0.34f; share <= 1.01f; share += 0.33f)
                if (Vector3.Lerp(from, to, share) - Vector3.UnitY * DragonNumbers.Turns.Y is var feet && (_floor is not { } floor || !floor.IsAir(feet, HuntNumbers.BodyWide) || floor.IsOverLand(feet) is false)) return false;
            return true;
        }
    }

    private void TakesBoth(HuntThrower second)
    {
        (_tied, _tiedIn, _broughtDown) = (HuntTied.Taut, 0, true);
        _furrow = Furrow();
        _breath = ChainNumbers.HeldBreath;
        if (_way!.Leash is { } leash)
        {
            leash.Holds = true;
            if (_furrow is { } down && TornFrom(down) is var there && DragonPrey.Flat(_at - there) is var far && far > ChainNumbers.FallsAcross)
            {
                // Too far off for that, or behind the posts: first they haul her to where it can be, for whole loops of her clip, and she fights them all the way.
                leash.Hauls = Vector3.Dot(_at, _ahead) < 5 - HuntNumbers.PostsBehind ? there + Vector3.UnitY * ChainNumbers.OverPosts : there;
                _breath += HuntClips.Between(TiedLeft).Seconds * Math.Clamp(Math.Ceiling((far - ChainNumbers.FallsAcross) / ChainNumbers.HaulsEach), 1, ChainNumbers.HaulsMost);
            }
        }
        foreach (var thrower in _throwers) thrower.Goes(ChainDoes.Taut, _breath);
        // What is left of her time up there falls away.
        _acts.Clear();
        _host.Does(new(DragonDoes.TornDown, DragonPhase.Sign, _furrow?.Strikes ?? OnGround(_at), _furrow is { } goes ? Vector3.Normalize((goes.Rests - goes.Strikes) with { Y = 0 }) : Ahead, ChainNumbers.Slides, Seconds: (float)_breath));
        _host.Say(FormattableString.Invariant($"up there: thrower {second.Index} has her too, {_in:0.0} s into her time in the air: down {(_furrow is { } to ? $"at {Told(to.Strikes)} and on to {Told(to.Rests)}" : "where she can")}"));
    }

    /// <summary>Before the posts, towards the middle between them: of all the ways on which the ground bears her and nothing stands, and at whose end she has room, the one that begins nearest to where she hangs.</summary>
    private (Vector3 Strikes, Vector3 Rests)? Furrow()
    {
        if (_floor is not { Known: true } floor) return null;
        var middle = (_throwers[0].Foot + _throwers[1].Foot) / 2 - _ahead * ChainNumbers.Ahead;
        var yaw = HuntWay.YawOf(_ahead);
        (Vector3 Strikes, Vector3 Rests)? beside = null;
        foreach (var (room, most) in ((float, int)[])[(ChainNumbers.KeepsOff, 40), (ChainNumbers.KeepsOffLeast, 64)])
        {
            List<(double Far, Vector3 Strikes, Vector3 Rests)> all = [];
            for (var rests = ChainNumbers.RestsAt; rests <= ChainNumbers.RestsAt + 9; rests += 3)
                for (var turn = -most; turn <= most; turn += 8)
                {
                    var from = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw + turn));
                    var (start, end) = (middle + from * (rests + ChainNumbers.Slides), middle + from * rests);
                    if (Enumerable.Range(0, 2).Any(i => DragonPrey.Flat(end - _throwers[i].Foot) < room || DragonPrey.Flat(end - Post(i)) < room)) continue;
                    // As near to the posts and as straight as may be, if that is no way farther.
                    all.Add((DragonPrey.Flat(_at - TornFrom((start, end))) + 0.3f * (rests - ChainNumbers.RestsAt) + 0.05f * Math.Abs(turn), start, end));
                }
            foreach (var (_, start, end) in all.OrderBy(static w => w.Far))
            {
                if (floor.Height(end) is not { } low || floor.Height(start) is not { } high) continue;
                // The floor goes by whole squares: something may still stand close beside her. The second time she springs from there, so rather where nothing does.
                var free = SpringsFree(end with { Y = low });
                if (!free && beside is not null || !floor.Bears(start) || !floor.Leads(start, end) || !Dry(start, end)) continue;
                if (free) return (start with { Y = high }, end with { Y = low });
                beside = (start with { Y = high }, end with { Y = low });
            }
        }
        return beside;

        // The floor can bear her under a lake, too. Check the whole slide, at the spacing of HuntFloor.Leads.
        bool Dry(Vector3 start, Vector3 end)
        {
            if (_host.Earth is not { } earth) return true;
            var steps = (int)Math.Ceiling(DragonPrey.Flat(start - end) / 2);
            for (var i = 0; i <= steps; i++)
            {
                var place = Vector3.Lerp(end, start, (float)i / steps);
                if (floor.Height(place) is not { } height || earth.Water(place with { Y = height + 0.1f }) is not false) return false;
            }
            return true;
        }
    }

    /// <summary>The place from which she is torn down onto that way: behind its beginning, as high as she hangs.</summary>
    private Vector3 TornFrom((Vector3 Strikes, Vector3 Rests) down)
    {
        var place = down.Strikes + Vector3.Normalize((down.Strikes - down.Rests) with { Y = 0 }) * ChainNumbers.FallsBefore;
        return place with { Y = (GroundAt(place) ?? _ground) + ChainNumbers.HangsHigh };
    }

    /// <summary>What a chain does by itself: from when it goes tight to when it holds, from its burst to when it is gone.</summary>
    private void Chained(HuntThrower thrower, double seconds)
    {
        if (thrower.Chain == ChainDoes.Whips) Whips(thrower, seconds);
        if (thrower.ChainLasts <= 0 || thrower.ChainIn < thrower.ChainLasts) return;
        switch (thrower.Chain)
        {
            case ChainDoes.Snaps when _tied == HuntTied.One:
                thrower.Goes(ChainDoes.Holds, _tiedFor - ChainNumbers.Snaps);
                break;
            case ChainDoes.Falls or ChainDoes.Whips or ChainDoes.Drops or ChainDoes.Tears or ChainDoes.Melts:
                thrower.Goes(ChainDoes.None);
                break;
        }
    }

    // ------------------------------------------------------------------------------------------------- what becomes of it

    /// <summary>Her time in the air, while chains hold her.</summary>
    /// <returns>Whether they do: then nothing else of hers goes on.</returns>
    private bool Tied(double seconds, Vector3 at)
    {
        if (_tied == HuntTied.None) return false;
        _tiedIn += seconds;
        if (_tied == HuntTied.Burns)
        {
            BurnsOff(seconds);
            return false;
        }
        var way = _way!;
        // Beaten up there she falls, chains and all; on the ground she gives in where she lies.
        if (_beaten && _tied is HuntTied.One or HuntTied.Taut && FallsFrom(at))
        {
            // From here the fall runs on its own. Staying tied would start it anew in every step.
            ChainsEnd();
            return true;
        }
        if (_beaten && way.Part == HuntPart.Bound)
        {
            way.Rights();
            IsDazed();
            return true;
        }
        switch (_tied)
        {
            case HuntTied.One:
                Pulls(way);
                if (_tiedIn >= _tiedFor) Bursts(at);
                break;
            case HuntTied.Taut when _tiedIn >= _breath:
                TearsDown(at);
                break;
            case HuntTied.Falls:
                Ploughs(way, seconds);
                break;
            case HuntTied.Lies:
                foreach (var heaves in HuntClips.BoundHeaves)
                    if (Passes(ChainNumbers.Settles + heaves, ChainNumbers.LiesOnce, seconds)) Heaves();
                if (_toCharge && _tiedIn >= ChainNumbers.LiesBefore)
                {
                    // The second time her rage comes, and it comes where she lies.
                    way.Rights();
                    (_tied, _tiedIn) = (HuntTied.Burns, 0);
                    // They hold until the glow gets to them. That they won't hold for ever is what every player's game has to know: nothing groans over the music of her rage (HarpoonShow).
                    foreach (var thrower in _throwers) thrower.Goes(ChainDoes.Binds, ChainNumbers.GlowsAt);
                    Charges(0);
                }
                else if (_tiedIn >= ChainNumbers.LiesFor) (_tied, _tiedIn) = (HuntTied.Frees, 0);
                break;
            case HuntTied.Frees:
                foreach (var heaves in HuntClips.FreeHeaves)
                    if (Passes(heaves, 0, seconds)) Heaves();
                TearsFree(seconds);
                if (_tiedIn >= ChainNumbers.FreesFor) IsFree();
                break;
        }
        return true;
    }

    /// <summary>Whether that second has just come; of a loop so long, each time.</summary>
    private bool Passes(double when, double loop, double seconds)
    {
        var (from, to) = (_tiedIn - seconds, _tiedIn);
        if (loop > 0) when += Math.Floor(Math.Max(to - when, 0) / loop) * loop;
        return from < when && to >= when;
    }

    /// <summary>With each pull the chain jerks at her, and she lets them have it.</summary>
    private void Pulls(HuntWay way)
    {
        if (way.Leash is not { } leash || leash.Pulled <= _pulled) return;
        _pulled = leash.Pulled;
        var holds = _throwers[_first];
        var hold = OnHer(holds.Sits);
        _host.Does(new(DragonDoes.Chained, DragonPhase.Now, hold, Vector3.Normalize(holds.Pivot - hold), Reach: 8, Hard: 0.6f));
        _host.Sounds(DragonKinds.Snarls);
        // The next to last of her gobs has to be down as the chain bursts.
        if (_tiedFor - _tiedIn < ChainNumbers.GobFalls) return;
        // At whoever stands at the other one: they have as long as it flies to shoot and get away. Else where the chain is fastened.
        var other = _throwers[1 - _first];
        var at = _pulled % 2 == 1 && !other.Who.IsNone && _hunters.TryGetValue(other.Who, out var who) && MayGob(other.Who) ? who.Now.At : holds.Foot - _ahead;
        var jaws = OfHer(HuntNumbers.FlyingMouth);
        Throws(HuntLump.Rains, jaws, OnGround(at), Alone(Math.Max(ChainNumbers.GobFalls, DragonPrey.Flat(at - jaws) / HuntNumbers.GobFlies)));
        // And the one who has had nothing for longest gets one too, if there are more of them.
        if (Counted() is not { Count: > 1 } all || all.Where(h => At(h.Now.Entity) is null).MaxBy(h => h.Waits) is not { } meant || DragonPrey.Flat(meant.Now.At - at) < 2 * HuntLump.Rains.Wide) return;
        var takes = Alone(Meets(meant, jaws, Math.Max(ChainNumbers.GobFalls, DragonPrey.Flat(meant.Now.At - jaws) / HuntNumbers.GobFlies), ChainNumbers.GobFalls));
        var (what, to) = meant.Now.Flies ? Catches(HuntLump.Rains, meant, takes) : (HuntLump.Rains, OnGround(meant.Now.At + meant.Goes * (float)(takes / 2)));
        Throws(what, jaws, to, takes);
        Means(meant);
    }

    /// <summary>It has held her as long as it can. It bursts at the post and comes back over the ground, and she goes at them at once.</summary>
    private void Bursts(Vector3 at)
    {
        var thrower = _throwers[_first];
        var along = (at - thrower.Foot) with { Y = 0 };
        along = along.Length() > 0.5f ? Vector3.Normalize(along) : _ahead;
        Breaks(thrower);
        thrower.Strip = (thrower.Foot, along);
        thrower.Goes(ChainDoes.Whips, ChainNumbers.WhipSign + ChainNumbers.WhipGoes + ChainNumbers.WhipLies);
        _whipped.Clear();
        _host.Does(new(DragonDoes.Whips, DragonPhase.Sign, thrower.Foot, along, ChainNumbers.WhipLong, Seconds: (float)ChainNumbers.WhipSign));
        // All of the strip, as before a strip of her fire: whoever stands on it sees the ground tear under their feet.
        for (var far = ChainNumbers.WhipWide / 2; far < ChainNumbers.WhipLong; far += ChainNumbers.WhipWide)
            _host.Does(new(DragonDoes.Cracks, DragonPhase.Sign, OnGround(thrower.Foot + along * far), along, ChainNumbers.WhipWide / 2, Seconds: (float)ChainNumbers.WhipSign));
        _host.Say(FormattableString.Invariant($"up there: the chain of thrower {_first} bursts after {_tiedIn:0.0} s, and she goes on"));
        Unties();
        _moments.Add(DragonMoment.Roars);
        // Straight at them: with what it has kept her from, if there is time for that, or else with what is next.
        if (_cutShort is { } first && _in + HuntNumbers.StripLasts + HuntNumbers.DiveLasts <= HuntNumbers.AirLongest)
        {
            HuntAct[] rest = [.. _acts];
            _acts.Clear();
            foreach (var act in (IEnumerable<HuntAct>)[first, .. rest]) _acts.Enqueue(act);
        }
        GoesOn(at);
    }

    private void GoesOn(Vector3 at)
    {
        _way!.FliesOn();
        _up = HuntUp.Rises;
        NextAct(at);
    }

    /// <summary>The burst end runs out over its strip, from the thrower on.</summary>
    private void Whips(HuntThrower thrower, double seconds)
    {
        var goes = thrower.ChainIn - ChainNumbers.WhipSign;
        if (goes < 0 || goes - seconds >= ChainNumbers.WhipGoes) return;
        if (goes - seconds < 0) _host.Does(new(DragonDoes.Whips, DragonPhase.Now, thrower.Strip.From, thrower.Strip.Way, ChainNumbers.WhipLong, Seconds: (float)ChainNumbers.WhipGoes));
        var (from, way) = thrower.Strip;
        var front = ChainNumbers.WhipLong * (float)Math.Min(goes / ChainNumbers.WhipGoes, 1);
        foreach (var hunter in Reached)
        {
            var off = hunter.Now.At - from;
            var (along, aside) = (Vector3.Dot(off, way), Vector3.Dot(off, new Vector3(way.Z, 0, -way.X)));
            if (!May(hunter.Now) || Through(hunter) || along < -1 || along > front || Math.Abs(aside) > ChainNumbers.WhipWide / 2 || Math.Abs(off.Y) > 2.5 || !_whipped.Add(hunter.Now.Entity)) continue;
            // It takes them along, and to the side they are on.
            var (how, goesTo) = Flies(hunter.Now.At, HuntThrow.Near, Vector3.Normalize(way + new Vector3(way.Z, 0, -way.X) * (aside < 0 ? -0.6f : 0.6f)));
            Lands(new(hunter.Now.Entity, HuntBlow.Chains, ChainNumbers.WhipTakes) { Throws = how, Way = goesTo, Blocks = true, From = from });
        }
    }

    private void Unties() => (_tied, _tiedIn, _whole, _called) = (HuntTied.None, 0, _steed.Health, false);

    private void TearsDown(Vector3 at)
    {
        var way = _way!;
        // Nowhere here can she be dragged along: she comes down where there is room for that, and is bound there.
        if (_furrow is not { } goes)
        {
            foreach (var thrower in _throwers) thrower.Goes(ChainDoes.Drops, HarpoonPlay.DropsFor);
            Unties();
            _host.Say("up there: no ground to drag her over: she falls as if she had been shot down");
            if (FallsFrom(at)) return;
            ComesDown(at);
            return;
        }
        (_tied, _tiedIn) = (HuntTied.Falls, 0);
        _ploughed.Clear();
        foreach (var thrower in _throwers) thrower.Goes(ChainDoes.Pulls, ChainNumbers.FallsFor + ChainNumbers.SlidesFor);
        way.Torn(goes.Strikes, goes.Rests, at);
        _moments.Add(DragonMoment.TipsOver);
        _host.Does(new(DragonDoes.TornDown, DragonPhase.Now, goes.Strikes, way.TornGoes, ChainNumbers.Slides, Seconds: (float)ChainNumbers.FallsFor));
    }

    /// <summary>She strikes the ground, and all of her goes on through it.</summary>
    private void Ploughs(HuntWay way, double seconds)
    {
        var goes = way.TornGoes;
        if (Strikes(0))
        {
            // All her weight: her body, and the ground under it.
            _host.Sounds(DragonKinds.Lands);
            _host.Sounds(DragonKinds.SpatFar);
            _host.Does(new(DragonDoes.Crashes, DragonPhase.Now, way.Feet, goes, 14));
            _host.Does(new(DragonDoes.TornDown, DragonPhase.Over, way.Feet, goes, ChainNumbers.Slides, Seconds: (float)ChainNumbers.SlidesFor));
            Scars(HuntScar.Fall, way.Feet);
            Scars(HuntScar.Plough, way.Feet, goes, ChainNumbers.Slides, ChainNumbers.SlidesFor);
        }
        // Then her head, and at last the wing that stood up falls over.
        if (Strikes(HuntClips.HeadStrikes)) _host.Does(new(DragonDoes.Settles, DragonPhase.Now, OnGround(way.Feet + goes * ChainNumbers.HeadAhead), goes, 5, Hard: 0.8f));
        if (Strikes(HuntClips.WingStrikes)) _host.Does(new(DragonDoes.Settles, DragonPhase.Now, way.Feet, goes, 9));

        // Nobody holds out against that: whoever stands in her way is thrown aside.
        if (way.Struck is >= 0 and < ChainNumbers.SlidesFor * 0.7)
            foreach (var hunter in Reached)
            {
                var off = hunter.Now.At - way.Feet;
                var (along, aside) = (Vector3.Dot(off, goes), Vector3.Dot(off, new Vector3(goes.Z, 0, -goes.X)));
                if (!May(hunter.Now) || along is < -3 or > 6 || Math.Abs(aside) > ChainNumbers.PloughWide || Math.Abs(off.Y) > 3 || !_ploughed.Add(hunter.Now.Entity)) continue;
                var (how, to) = Flies(hunter.Now.At, HuntThrow.Near, Vector3.Normalize(new Vector3(goes.Z, 0, -goes.X) * (aside < 0 ? -1 : 1) + goes * 0.5f));
                Lands(new(hunter.Now.Entity, HuntBlow.Chains, ChainNumbers.PloughTakes) { Throws = how, Way = to, From = way.Feet });
            }
        if (way.Part != HuntPart.Bound) return;
        (_tied, _tiedIn) = (HasThrowers ? HuntTied.Lies : HuntTied.Frees, 0);
        if (HasThrowers)
            foreach (var thrower in _throwers) thrower.Goes(ChainDoes.Binds);
        _host.Say(FormattableString.Invariant($"down she is, bound, at {Told(way.Feet)}, with {_steed.Health:0.00} of her health"));

        bool Strikes(double at) => way.Struck >= at && way.Struck - seconds < at;
    }

    private void Heaves() => _host.Does(new(DragonDoes.Bound, DragonPhase.Now, _way!.Feet, Ahead, 7));

    /// <summary>The links go, one after the other, and pieces of them fly.</summary>
    private void TearsFree(double seconds)
    {
        var (way, tears) = (_way!, HuntClips.ChainsTear);
        // She calls with the last one.
        if (Passes(tears[^1], 0, seconds)) _moments.Add(DragonMoment.Roars);
        if (!HasThrowers) return;
        // The one on her wing holds longer: she tears her neck free first.
        var order = WingFirst().Reverse().ToArray();
        for (var i = 0; i < order.Length; i++)
        {
            if (order[i].Chain != ChainDoes.Binds || _tiedIn < tears[Math.Min(i, tears.Count - 1)]) continue;
            order[i].Goes(ChainDoes.Tears, HarpoonPlay.TearsFor);
            _host.Does(new(DragonDoes.BreaksFree, DragonPhase.Now, way.Feet, Ahead, 10, Hard: i == 0 ? 0.7f : 1));
        }
        if (!Passes(tears[0], 0, seconds)) return;
        var first = (float)_dice.Between(0, 360);
        for (var i = 0; i < ChainNumbers.Pieces; i++)
        {
            var to = way.Feet + Vector3.Transform(Vector3.UnitZ * (float)_dice.Between(ChainNumbers.PieceFrom, ChainNumbers.PieceTo), HuntWay.Level(first + i * 360f / ChainNumbers.Pieces + (float)_dice.Between(-20, 20)));
            Throws(HuntLump.Link, way.Feet + Vector3.UnitY * 1.5f, OnGround(to), ChainNumbers.PieceFlies + i * 0.12);
        }
    }

    /// <summary>What sits in the arm of a wing comes first; else the one that has held her first.</summary>
    private IEnumerable<HuntThrower> WingFirst() => _throwers.OrderByDescending(static t => ChainHold.All[t.Sits].Slot is "ArmL" or "Block").ThenByDescending(t => t.Index == _first);

    /// <summary>The charge runs, and the chains glow with her, red, orange, white. As she rears up the one on her wing bursts, and with her roar the other one.</summary>
    private void BurnsOff(double seconds)
    {
        // Until the glow gets to them she heaves at them once more.
        if (Passes(HuntClips.ChargeHeaves, 0, seconds)) Heaves();
        if (_up == HuntUp.Charges && _charged < ChainNumbers.GlowsAt) return;
        var (bursts, over) = (HuntClips.ChainsBurst, _up != HuntUp.Charges);
        if (HasThrowers)
        {
            // The wing would sweep through the one that sits in it.
            var order = WingFirst().ToArray();
            for (var i = 0; i < order.Length; i++)
            {
                var at = bursts[Math.Min(i, bursts.Count - 1)];
                if (order[i].Chain == ChainDoes.Binds) order[i].Goes(ChainDoes.Glows, Math.Max(at - _charged, 0.01));
                if (order[i].Chain != ChainDoes.Glows || !over && _charged < at) continue;
                order[i].Goes(ChainDoes.Melts, HarpoonPlay.MeltsFor);
                _host.Does(new(DragonDoes.BreaksFree, DragonPhase.Now, _way!.Feet, Ahead, 10, Hard: i == 0 ? 1.5f : 2));
            }
        }
        if (over || _charged >= bursts[^1]) (_tied, _tiedIn) = (HuntTied.None, 0);
    }

    /// <summary>She stands on her feet again, and her time in the air is over with that. The second time she never gets here: her rage comes where she lies.</summary>
    private void IsFree()
    {
        _way!.Rights();
        Unties();
        // Only where the throwers have gone while they held her.
        if (_toCharge) Charges(ChainNumbers.RestsAfter);
        else IsDown(ChainNumbers.RestsAfter);
    }

    private bool MayGob(EntityId player) => At(player) is not { } gun ||
        _clock - gun.Since >= ChainNumbers.GobTargetsAfter && _dice.Between(0, 1) < ChainNumbers.GobsForThem;

    /// <summary>Somebody at a thrower she would rather burn out of it with her next strip: whoever stands there sees her come straight at them, and it is the best shot there is.</summary>
    private Hunter? GoesFor(IEnumerable<Hunter> all)
    {
        // Never with the first strip, and only once in each time in the air: else there would hardly ever be two of them left.
        if (!HasThrowers || _lastStrip == default || !_throwers.All(static t => t.IsAwake)) return null;
        var there = all.Where(h => At(h.Now.Entity) is { Does: ThrowerDoes.Winds or ThrowerDoes.Loaded or ThrowerDoes.Rewinds }).OrderByDescending(static h => h.Waits).ToList();
        if (!_goesFor.Settled && there.Count > 0) _goesFor = (true, _dice.Between(0, 1) < ChainNumbers.GoesForThem ? there[0].Now.Entity : default);
        return _goesFor.Who.IsNone ? null : there.Find(h => h.Now.Entity == _goesFor.Who);
    }

    /// <summary>Whatever ends it, nothing of the chains stays: they fall, nobody stands at a thrower any more, and both fold up.</summary>
    private void ChainsEnd()
    {
        foreach (var thrower in _throwers)
        {
            LeavesThrower(thrower.Who, "the fight goes on without it");
            if (thrower.Bolt is { } bolt) Misses(thrower, bolt.At(thrower.Age), "goes nowhere, for the fight goes on without it");
            if (thrower.Chain is not (ChainDoes.None or ChainDoes.Drops or ChainDoes.Whips)) thrower.Goes(ChainDoes.Drops, HarpoonPlay.DropsFor);
            if (thrower.Does is not (ThrowerDoes.Sleeps or ThrowerDoes.Folds)) thrower.Goes(ThrowerDoes.Folds);
        }
        if (_tied == HuntTied.None) return;
        (_tied, _tiedIn) = (HuntTied.None, 0);
        _way?.Rights();
    }
}
