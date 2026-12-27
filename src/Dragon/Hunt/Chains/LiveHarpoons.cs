// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The two harpoon throwers of one trap in the running game. They come with the trap and stand there folded; while she is up in the air the fight (<see cref="HuntMind"/>, HuntMind.Chains.cs) says what each of them does, and this
/// shows it: thrower and chain as creatures on a hard side of their own, the prompt, whoever stands there, the post that leans, and a word to every player near by which their own game puts the chain's ends where they belong.
/// </summary>
/// <param name="posts">The post that moves, by the name of the still one, leans so. Nothing, where none moves.</param>
internal sealed class LiveHarpoons(LiveWorld world, TrapParts parts, HuntTrap trap, EntityId by, Func<WorldPosition, double?> ground, Action<string, Quaternion> posts)
{
    /// <summary>Metres from the bait: somebody has to be so near for them to be there, and so far it is told how they are.</summary>
    private const double Near = 130, Tells = 180;
    /// <summary>Seconds from one word to the next: while somebody turns it or she pulls at it, and at the most. And from one look at the prompt, and at who is near, to the next.</summary>
    private const double TurnsEvery = 0.1, SaysEvery = 1, OffersEvery = 0.25, LooksEvery = 1;
    /// <summary>Kiln tells everybody of a colour some four times a second, and each game goes over to it: so fast, and from so much on.</summary>
    private const float LightsIn = 0.25f, LightsBy = 0.02f;
    /// <summary>However it ends, the chain goes slack and is gone after so long.</summary>
    private const double GoesIn = HarpoonPlay.DropsFor;
    /// <summary>The game's prompt is lit up to so near, metres, and more by what Kiln takes off it: how near they are is looked at once more when they take it.</summary>
    private const byte OffersWithin = 5;

    private static readonly OfferOptions s_offer = new() { RangeMeters = OffersWithin, Sequence = SaddlePolicy.QuickInteractSequence };

    /// <summary>One of them.</summary>
    private sealed class One(int index, WorldPosition at, HungBody top, HungBody chain, HungBody? glow)
    {
        internal readonly int Index = index;
        internal readonly WorldPosition At = at;
        internal readonly HungBody Top = top, Chain = chain;
        internal readonly HungBody? Glow = glow;
        internal EntityId Solid;
        internal LiveHarpooner? Stands;
        /// <summary>Whom a blow has thrown off it: the fight hears of that a step later.</summary>
        internal EntityId Off;
        /// <summary>Send the release even when a portal has taken the gunner out of range.</summary>
        internal EntityId Told;
        internal bool Offered;
        internal double Offers;
        internal HarpoonView? Said;
        internal double SaidFor = SaysEvery;
        internal int Changes = -1;
        /// <summary>How bright the light of its chain is, and on which body that was said.</summary>
        internal (EntityId On, float Light) Lit;
        internal IEnumerable<HungBody> Bodies => Glow is null ? [Top, Chain] : [Top, Chain, Glow];
    }

    private readonly HorseShow _show = new(parts.Log, "A harpoon thrower");
    private readonly LiveSaddlePresentationHost _poses = new(parts.Log);
    private readonly List<One> _all = [];
    /// <summary>Who has let go, until nothing holds them any more.</summary>
    private readonly List<LiveHarpooner> _leave = [];
    private readonly Quaternion _turned = TrapParts.Looks(trap.Ahead);
    private IReadOnlyList<Vector3> _feet = [];
    private IDisposable? _hits;
    /// <summary>What lies across her, and its glow.</summary>
    private readonly HarpoonBonds _bonds = new();
    private HungBody? _across, _glows;
    private (EntityId On, float Light) _lit;
    private HuntMind? _mind;
    private EntityId _dragon;
    private bool _put, _none, _over, _near, _ready;
    private double _looks, _clock, _goes = double.NaN;
    private readonly ThrowersCome _come = new();

    /// <summary>What the fight goes by: where they stand, in metres from the bait. None as long as they aren't there, or can't be.</summary>
    internal IReadOnlyList<Vector3> Feet => _ready && !_over ? _feet : [];
    /// <summary>All of it is gone, and nobody is held by any of it.</summary>
    internal bool Rests => _over && _leave.Count == 0 && _all.Count == 0;
    /// <summary>They stand at one of them, or haven't got quite off it yet.</summary>
    internal bool Holds(EntityId player) => _all.Exists(one => one.Stands?.Player == player) || _leave.Exists(one => one.Player == player);

    private WorldPosition At(Vector3 off) => new(trap.Bait.X + off.X, trap.Bait.Y + off.Y, trap.Bait.Z + off.Z);

    // ---------------------------------------------------------------------------------------------- they come, and stay

    /// <summary>In every step from when the trap stands until all of it <see cref="Rests"/>.</summary>
    internal void Step(double seconds)
    {
        _clock += seconds;
        Leave(seconds);
        if (_over)
        {
            // What somebody still hangs on goes last.
            if (_leave.Count == 0) TakenAway();
            return;
        }
        if (_none) return;
        if ((_looks -= seconds) <= 0)
        {
            _looks = LooksEvery;
            _near = world.InGame.Any(player => world.PositionOf(player) is { } at && at.DistanceTo(trap.Bait) <= Near);
            if (!_put && _near) Comes();
        }
        if (_none) return;
        if (!_put)
        {
            Reports(seconds);
            return;
        }
        var yaw = HuntWay.YawOf(trap.Ahead);
        foreach (var one in _all) Carries(one.Solid, one.Bodies, seconds, one.At, yaw, _near);
        if (_across is not null && !_dragon.IsNone && world.PositionOf(_dragon) is { } her)
            foreach (var body in (HungBody?[])[_across, _glows]) body?.Step(seconds, EntityRef.Of(_dragon), her, yaw, true);
        if (_all.Exists(one => one.Top.GivenUp || one.Chain.GivenUp))
        {
            // Whoever stands at one of them is let go before it is taken away.
            Ends();
            return;
        }
        // Once they are there they count as there, unless the game has taken one away: a fight doesn't lose them because one is being fastened anew.
        _ready = _ready ? _all.TrueForAll(static one => one.Top.IsThere && one.Chain.IsThere) : _all.TrueForAll(static one => one.Top.Ready && one.Chain.Ready);
        Reports(seconds);
        if (!double.IsNaN(_goes) && (_goes -= seconds) <= 0) Quiet();
    }

    /// <summary>One step of all that hangs on a thing we have put there. Kiln has no serial for such a thing, only for what was spawned: whoever asks for one waits for ever, and nothing of it comes.</summary>
    /// <param name="near">Somebody is near enough for the game to keep it.</param>
    internal static void Carries(EntityId solid, IEnumerable<HungBody> bodies, double seconds, WorldPosition at, float yaw, bool near)
    {
        var on = EntityRef.Of(solid);
        foreach (var body in bodies) body.Step(seconds, on, at, yaw, near && !on.IsNone);
    }

    /// <summary>One line in the log when they are ready, and one if that takes too long.</summary>
    private void Reports(double seconds)
    {
        if (_come.Step(seconds, _near, _ready, Lacks) is not { } line) return;
        line = $"The hunt: the harpoon throwers at the trap at {trap.Bait.X:0}, {trap.Bait.Y:0}, {trap.Bait.Z:0} {line}";
        if (_ready) parts.Log.Info(line);
        else parts.Log.Warn(line);
    }

    /// <summary>What each of them still waits for.</summary>
    private string Lacks() => !_put ? "the ground under them isn't known yet" : string.Join("; ", _all.SelectMany(static one => EntityRef.Of(one.Solid).IsNone
        ? [$"what number {one.Index + 1} stands on is gone"]
        : ((HungBody[])[one.Top, one.Chain]).Where(static body => body.Lacks is not null).Select(body => $"{body.Kind} of number {one.Index + 1}: {body.Lacks}")));

    private void Comes()
    {
        if (!HungBody.Can || !HungBody.Knows(HarpoonPlay.Chain) || !HarpoonPlay.Tops.All(HungBody.Knows))
        {
            _none = true;
            parts.Once("harpoons", "there are no harpoon throwers at the traps here: this game can't show them");
            return;
        }
        if (HuntThrowers.Feet(trap, world.FromAbove) is not { } feet) return;
        _put = true;
        for (var index = 0; index < feet.Count; index++)
        {
            var at = At(feet[index]);
            AttachmentOffset here = new(Vector3.Zero, Quaternion.Identity), pivot = new(Vector3.UnitY * ChainNumbers.PivotHigh, Quaternion.Identity);
            HungBody Hangs(string kind, AttachmentOffset off) => new(kind, off, _show, parts.Log);
            One one = new(index, at, Hangs(HarpoonPlay.Tops[index], here), Hangs(HarpoonPlay.Chain, pivot), HungBody.Knows(HarpoonPlay.Glow) ? new(HarpoonPlay.Glow, pivot, _show, parts.Log, body => WearsGlow(body, HarpoonPlay.GlowLooks), HarpoonPlay.ChainWaits) : null);
            one.Solid = parts.Put(HarpoonPlay.Solid, at, _turned, null, by);
            one.Top.Shows(HarpoonPlay.Top(ThrowerDoes.Sleeps, 0, false));
            foreach (var body in one.Bodies.Skip(1)) body.Shows(HarpoonPlay.ChainWaits);
            _all.Add(one);
        }
        _feet = feet;
        if (_all.Exists(static one => one.Solid.IsNone))
        {
            _none = true;
            parts.Warn("there are no harpoon throwers at this trap: what they stand on couldn't be put there");
            TakenAway();
            return;
        }
        // As with the posts: nothing fells them as long as the trap stands.
        _hits = Events.On<EntityHurtEvent>(e =>
        {
            if (!parts.IsAnothers(e.Target)) e.Cancel();
        }, EventFilter.ForEntities([.. _all.Select(static one => one.Solid)]));
    }

    // ------------------------------------------------------------------------------------------------------- the fight

    /// <summary>In each step of the fight, after its rules. Null: there is none any more, and nothing of it stays.</summary>
    internal void Goes(HuntMind? mind, EntityId dragon, double seconds)
    {
        if (_over || _none || _all.Count == 0) return;
        if (mind is null || mind.Throwers.Count < _all.Count)
        {
            Folds();
            return;
        }
        (_mind, _dragon, _goes) = (mind, dragon, double.NaN);
        Bonds(mind, seconds);
        foreach (var one in _all)
        {
            var thrower = mind.Throwers[one.Index];
            one.Top.Shows(HarpoonPlay.Top(thrower.Does, thrower.In, !thrower.Who.IsNone));
            var chain = HarpoonPlay.ChainOf(thrower.Does, thrower.In, !thrower.Who.IsNone, thrower.Chain, thrower.ChainIn, thrower.ChainLasts);
            foreach (var body in one.Bodies.Skip(1)) body.Shows(chain);
            Lights(one.Glow, ref one.Lit, HarpoonPlay.LightOf(thrower, mind.ChainHeat));
            Stands(one, thrower, seconds);
            Prompts(one, thrower, seconds);
            Leans(one, thrower, mind);
            Tell(one, thrower, mind, seconds);
        }
    }

    /// <summary>The fight is over, or has none of them any more: they fold, whatever hung in her falls, and a moment later it is all quiet.</summary>
    private void Folds()
    {
        if (_mind is null) return;
        _mind = null;
        _goes = GoesIn;
        EndsBonds();
        foreach (var one in _all)
        {
            var hung = one.Said is { Chained: not (ChainDoes.None or ChainDoes.Drops) };
            one.Top.Shows(HarpoonPlay.Top(ThrowerDoes.Folds, 0, false));
            // One that falls already goes on with that.
            if (one.Said is not { Chained: ChainDoes.Drops })
                foreach (var body in one.Bodies.Skip(1)) body.Shows(hung ? "chain_falls" : HarpoonPlay.ChainWaits);
            LetsGo(one);
            NoPrompt(one);
            posts(TrapParts.Posts[one.Index], Quaternion.Identity);
            if (one.Said is { } said) Says(one, said with { Does = ThrowerDoes.Folds, In = 0, Taken = false, Own = false, Chained = hung ? ChainDoes.Drops : said.Chained, ChainIn = hung ? 0 : said.ChainIn, ChainLasts = (float)GoesIn, Heat = 0 });
            Lights(one.Glow, ref one.Lit, 0);
        }
    }

    /// <summary>Nothing of them is on any screen but the throwers themselves, folded.</summary>
    private void Quiet()
    {
        _goes = double.NaN;
        foreach (var one in _all)
        {
            foreach (var body in one.Bodies.Skip(1)) body.Shows(HarpoonPlay.ChainWaits);
            if (one.Said is { } said) Says(one, said with { Over = true });
            (one.Said, one.Changes) = (null, -1);
        }
    }

    // ------------------------------------------------------------------------------------------------ who stands there

    private void Stands(One one, HuntThrower thrower, double seconds)
    {
        if (one.Off != thrower.Who) one.Off = EntityId.None;
        var who = one.Off.IsNone ? thrower.Who : EntityId.None;
        if (one.Stands is { } last && last.Player != who) LetsGo(one);
        if (who.IsNone) return;
        // As they look, by the game's own word for it: only how it is turned goes by that, a shot brings its own.
        if (PlayerStates.Available && PlayerStates.InputSessionOf(who) is { } session && PlayerStates.InputOf(session) is { Status: PlayerInputStatus.Fresh } keys && keys.Look.LengthSquared() is > 0.5f and < 1.5f) thrower.Looks = Vector3.Normalize(keys.Look);
        one.Stands ??= new(who, _poses, parts.Once);
        one.Stands.Step(seconds, thrower, one.Top.Body, ChainPicture.Angles(ChainBolt.Points(thrower.Looks), MathF.Atan2(trap.Ahead.X, trap.Ahead.Z)), turn => High(one, turn));
    }

    /// <summary>The ground under whoever stands at it, from its foot.</summary>
    private float High(One one, float turn)
    {
        var off = Vector3.Transform(ChainPicture.Stands(turn).At, _turned);
        var at = new WorldPosition(one.At.X + off.X, one.At.Y + 1.2, one.At.Z + off.Z);
        return ground(at) is { } high ? (float)Math.Clamp(high - one.At.Y, -LiveHarpooner.Slope, LiveHarpooner.Slope) : 0;
    }

    private void LetsGo(One one)
    {
        if (one.Stands is not { } who) return;
        one.Stands = null;
        who.Ends();
        if (!who.Rests) _leave.Add(who);
    }

    private void Leave(double seconds)
    {
        foreach (var one in _leave) one.Step(seconds, Nobody, default, default, static _ => 0);
        _leave.RemoveAll(static one => one.Rests);
    }
    private static readonly HuntThrower Nobody = new(0);

    /// <summary>A blow is about to throw them: nothing may hold them then. The fight itself lets go of them in its next step.</summary>
    /// <returns>They stood there.</returns>
    internal bool Throws(EntityId player)
    {
        if (_all.Find(one => one.Stands?.Player == player) is not { } one) return Holds(player);
        one.Off = player;
        LetsGo(one);
        return true;
    }

    // ----------------------------------------------------------------------------------------------------- the prompt

    private void Prompts(One one, HuntThrower thrower, double seconds)
    {
        if (thrower.MayBeTaken == one.Offered || (one.Offers -= seconds) > 0) return;
        one.Offers = OffersEvery;
        if (!thrower.MayBeTaken)
        {
            NoPrompt(one);
            return;
        }
        try
        {
            if (!Offers.Available) return;
            var text = Texts.For(by, "prompt/harpoon");
            if (System.Text.Encoding.UTF8.GetByteCount(text) is 0 or > 63) text = null;
            void Takes(OfferAccepted a) => Taken(a.Player, one.Index);
            one.Offered = Offers.TryReplace(one.Solid, text, OfferVerbs.Use, Takes, out var why, s_offer) || text is not null && Offers.TryReplace(one.Solid, null, OfferVerbs.Use, Takes, out why, s_offer);
            if (!one.Offered) parts.Once("harpoon-prompt", $"a harpoon has no prompt yet: {why}");
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { parts.Once("harpoon-prompt", $"a harpoon has no prompt: {e.Message}"); }
    }

    private void NoPrompt(One one)
    {
        (one.Offered, one.Offers) = (false, 0);
        try { if (Offers.Available) _ = Offers.Remove(one.Solid); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { parts.Once("harpoon-prompt-off", $"the prompt of a harpoon stays for a moment: {e.Message}"); }
    }

    private void Taken(EntityId player, int index) => _ = _mind?.TakesThrower(player, index);

    /// <summary>The word of somebody's own game: they shoot, or let go.</summary>
    internal bool Hears(EntityId player, HarpoonWord word)
    {
        if (_mind is not { } mind) return false;
        if (word.Looks is { } looks) return mind.Shoots(player, looks, Late(player));
        if (mind.At(player) is null) return false;
        mind.LetsGoOfThrower(player);
        return true;
    }

    /// <summary>What they saw as they shot was so old: the way there and back, and what their game needs to draw it.</summary>
    private static double Late(EntityId player) => Math.Min((Network.PeerOf(player)?.RoundTrip?.TotalSeconds ?? 0) + ChainNumbers.LateDrawn, ChainNumbers.LateMost);

    // ---------------------------------------------------------------------------------------- what is seen of it besides

    /// <summary>What lies across her: it comes, unseen, as soon as somebody could shoot at her, so that every game has it by the time she lies there.</summary>
    private void Bonds(HuntMind mind, double seconds)
    {
        if (mind.Stage != HuntStage.Up && mind.IsTied == HuntTied.None)
        {
            EndsBonds();
            return;
        }
        AttachmentOffset here = new(Vector3.Zero, Quaternion.Identity);
        if (_across is null && HungBody.Knows(HarpoonBonds.Kind)) _across = new(HarpoonBonds.Kind, here, _show, parts.Log);
        if (_glows is null && _across is not null && HungBody.Knows(HarpoonBonds.Glow)) _glows = new(HarpoonBonds.Glow, here, _show, parts.Log, body => WearsGlow(body, HarpoonBonds.GlowLooks), HarpoonBonds.Waits);
        _bonds.Step(mind.IsTied, mind.Struck, HuntClips.Strikes(mind.TiedLeft).Seconds, mind.TiedLeft, mind.ChainHeat, seconds);
        foreach (var body in (HungBody?[])[_across, _glows]) body?.Shows(_bonds.Shows);
        Lights(_glows, ref _lit, _bonds.Light);
    }

    /// <summary>Dark first, then the look: never the other way round. Where one of the two can't be had there is no glow.</summary>
    private bool WearsGlow(EntityId glow, Guid looks)
    {
        if (!LiveLooks.Can || !Sheds(glow, 0, 0)) return false;
        return LiveLooks.Set(glow, looks, parts.Log, "The glow of a chain");
    }

    private void Lights(HungBody? body, ref (EntityId On, float Light) lit, float light)
    {
        if (body is not { IsWorn: true, Id: var glow } || lit.On == glow && (light == lit.Light || light is > 0 and < 1 && Math.Abs(light - lit.Light) < LightsBy)) return;
        // As fast as it is said, and dark at once.
        if (Sheds(glow, light, light > 0 ? LightsIn : 0)) lit = (glow, light);
    }

    private bool Sheds(EntityId glow, float light, float seconds)
    {
        if (!Capabilities.Is(Visuals.ModelColorsCapability)) return false;
        try
        {
            Visuals.SetModelColors(glow, new() { Glow = ChainLooks.Heat(light), FadeSeconds = seconds });
            return true;
        }
        catch (KeyNotFoundException) { return false; }      // it is gone
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            parts.Once("harpoon-glow", $"a chain doesn't glow here: {e.Message}");
            return false;
        }
    }

    private void EndsBonds()
    {
        _across?.Ends();
        _glows?.Ends();
        (_across, _glows, _lit) = (null, null, default);
        _bonds.Step(HuntTied.None, -1, 0, false, 0, HarpoonBonds.BurnsFor);
    }

    private void Leans(One one, HuntThrower thrower, HuntMind mind)
    {
        // Towards her; and after its chain has burst, the way that one whips.
        Vector3 to = thrower.Does is ThrowerDoes.Breaks or ThrowerDoes.Broken ? thrower.Strip.Way : mind.Her - thrower.Pivot;
        to = Vector3.Transform(to with { Y = 0 }, Quaternion.Conjugate(_turned));
        posts(TrapParts.Posts[one.Index], HarpoonPlay.Leans(thrower, mind.ChainPull, to.LengthSquared() > 0.01f ? Vector3.Normalize(to) : Vector3.Zero, _clock));
    }

    private void Tell(One one, HuntThrower thrower, HuntMind mind, double seconds)
    {
        one.SaidFor += seconds;
        if (thrower is { Does: ThrowerDoes.Sleeps, Chain: ChainDoes.None })
        {
            if (one.Said is not { } last) return;
            Says(one, last with { Over = true });
            (one.Said, one.Changes) = (null, -1);
            return;
        }
        var now = HarpoonPlay.View(thrower, mind, one.Top.Id, one.Chain.Id, _dragon, At, ground, trap.Ahead, one.Glow?.Id ?? EntityId.None);
        var changes = thrower.Changes != one.Changes || one.Said is not { } said || said.Top != now.Top || said.Chain != now.Chain;
        if (!changes && one.SaidFor < SaysEvery && (one.SaidFor < TurnsEvery || Vector3.Dot(one.Said!.Value.Looks, now.Looks) > 0.99995f && Math.Abs(one.Said.Value.Pull - now.Pull) < 0.05f && Math.Abs(one.Said.Value.Heat - now.Heat) < 0.02f)) return;
        one.Changes = thrower.Changes;
        Says(one, now);
    }

    private void Says(One one, HarpoonView view)
    {
        (one.Said, one.SaidFor) = (view, 0);
        var gunner = view.Taken && !view.Over ? one.Stands?.Player ?? default : default;
        foreach (var player in world.InGame)
            if (player == one.Told || player == gunner || world.PositionOf(player) is { } at && at.DistanceTo(trap.Bait) <= Tells)
                HarpoonWords.Tell(player, view with { Own = player == gunner });
        one.Told = gunner;
    }

    // --------------------------------------------------------------------------------------------------------- the end

    /// <summary>The trap goes. Whoever stands at one of them is let go first; <see cref="Step"/> goes on until it <see cref="Rests"/>.</summary>
    /// <param name="now">There is no next step.</param>
    internal void Ends(bool now = false)
    {
        if (!_over)
        {
            Folds();
            Quiet();
            foreach (var one in _all) LetsGo(one);
            _over = true;
        }
        if (now || _leave.Count == 0) TakenAway();
        if (now) _leave.Clear();
    }

    private void TakenAway()
    {
        _ready = false;
        _hits?.Dispose();
        _hits = null;
        EndsBonds();
        foreach (var one in _all)
        {
            NoPrompt(one);
            foreach (var body in one.Bodies) body.Ends();
            parts.Remove(one.Solid);
        }
        _all.Clear();
    }
}

/// <summary>What the server says about the harpoon throwers to the players' own games, and hears from whoever stands at one.</summary>
internal static class HarpoonWords
{
    private const string ChannelName = "kiln-warhorse:harpoons";
    private static NetChannel? _channel;

    /// <param name="server">On the server: the word of a player.</param>
    /// <param name="client">On a player's own game: how one of them is.</param>
    internal static void Attach(Action<EntityId, HarpoonWord> server, Action<HarpoonView> client) =>
        _channel = Network.Channel(ChannelName, version: "1")
            .Register<HarpoonView>((view, _) => { if (view.Over || view.Sound) client(view); }, NetDirection.ToClient)
            .Register<HarpoonWord>((word, c) => { if (!c.Player.IsNone) server(c.Player, word); }, NetDirection.ToServer)
            .Register<HarpoonReply>((reply, _) =>
            {
                if (Enum.IsDefined(reply.Came) && float.IsFinite(reply.Metres) && reply.Metres >= 0) Answered?.Invoke(reply);
            }, NetDirection.ToClient);

    internal static event Action<HarpoonReply>? Answered;

    internal static void Answer(EntityId player, HarpoonReply reply)
    {
        try { _ = _channel?.SendTo(player, reply); }
        catch (InvalidOperationException) { }      // they have just left
    }

    internal static void Detach() => _channel = null;

    internal static void Tell(EntityId player, HarpoonView view)
    {
        try { _ = _channel?.SendTo(player, view); }
        catch (InvalidOperationException) { }      // they have just left
    }

    /// <summary>From a player's own game.</summary>
    internal static void Say(HarpoonWord word)
    {
        try { _ = _channel?.SendToServer(word); }
        catch (InvalidOperationException) { }      // the server has just gone
    }
}
