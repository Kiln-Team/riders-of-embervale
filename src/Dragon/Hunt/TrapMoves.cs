// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a dragon wears of a net.</summary>
internal enum NetWorn : byte { None, Whole, Half }

/// <summary>What <see cref="TrapPlay"/> needs of the running game. Tests put their own in its place.</summary>
internal interface ITrapStage
{
    /// <summary>This game can have a net that moves, and nothing about it has failed.</summary>
    bool Can { get; }
    /// <summary>It was asked for, and something about it has failed since: all that moved has been taken away.</summary>
    bool Lost { get; }
    /// <summary>What moves is asked for. Nothing, if it is there already or can't be.</summary>
    void Comes();
    /// <summary>It is there and in its place, and every game has had the time to load it.</summary>
    bool Ready { get; }
    /// <summary>The net that moves hangs where the still one does: posts that stand at different heights hold that one askew.</summary>
    bool Fits { get; }
    /// <summary>A dragon can be given another look here.</summary>
    bool Dresses { get; }
    void Net(string state);
    void Posts(string state);
    /// <summary>The still ones are taken away, or the net lies there as one of them.</summary>
    void NetIsGone();
    void PostsAreGone();
    void NetLies();
    /// <summary>What moved is gone: where a still thing had made way for it that one is there again, the posts as they stood and the net as it would be by now. On her there is no still one: she wears it.</summary>
    void Stays(HuntNet net);
    /// <returns>False: it couldn't be done now, and has to be tried again.</returns>
    bool Wears(NetWorn look);
    /// <summary>From now on the net that moves looks as it does once it is torn: what carries nothing hangs in bows, and its ends fray.</summary>
    /// <returns>False: as above.</returns>
    bool Frays();
    /// <summary>What it throws up from now on, where she stands (<see cref="NetLooks"/>). Null: what was begun last is over at once.</summary>
    void Flings(string? look, float how = 0, float gone = 0);
}

/// <summary>
/// How a trap goes off. While she comes, a net and two posts that can move are put where the still ones stand, and take their place while nobody looks at them; so nothing has to be loaded, and nothing blinks, when the net is let go.
/// It falls over her on joints of its own (art/trap/fall.py), she gets a look with the net on her while that one still lies exactly there, and then that one is gone. So it goes on: wherever a piece of it comes off her, the net
/// that moves is there first and looks the same. The seconds are those of her clips and of its own.
/// </summary>
internal sealed class TrapPlay(ITrapStage stage)
{
    /// <summary>Seconds the still ones stay beside those that have taken their place: every game has drawn these by then. And as the net is let go, if it had to be put off until then.</summary>
    internal const double Overlaps = 0.6, LetsGo = 0.07;
    /// <summary>Seconds after the net was let go: it lies still on her, and the look with the net on her is loaded; the one that fell has gone into the ground (its clip does that at 3.0).</summary>
    internal const double WornAt = 1.7, FellFor = 3.6;
    /// <summary>Seconds into her tearing loose: the rags lie exactly where her look has them, from 1.8 on.</summary>
    internal const double BareAt = 1.9;
    /// <summary>How long each clip goes on. After it the same is shown as a picture: whoever comes by later doesn't see it all happen.</summary>
    internal const double WhipsFor = 4.1, AloneFor = 3.6, GivesFor = 5, BurstsFor = 6.9, SlipsFor = 4.6;
    /// <summary>Somebody let it go before any dragon came: so long it goes on hanging there until it can fall, at the most.</summary>
    internal const double WaitsFor = 3;
    private const double Again = 0.25;

    private readonly List<(double At, Action Does)> _then = [];
    private double _clock, _again;
    /// <summary>What moves stands in for the still ones; the net has been let go; and it was one that moves.</summary>
    private bool _stands, _fell, _moves;
    private double _waits = double.NaN;
    private NetWorn _wants, _wears;
    private bool _tears, _frays;
    /// <summary>The net that moves fell over her, and she wears it, whatever becomes of that one. Bare: nothing of it is on her any more, the one that moves is all there is of it. Alone: she wasn't under it.</summary>
    private bool _on, _bare, _alone;
    /// <summary>What moved has failed, and the still things have taken its place again.</summary>
    private bool _lost;

    /// <summary>It is all over, and she has her own look.</summary>
    internal bool Rests => _then.Count == 0 && _wants == _wears && double.IsNaN(_waits);
    internal NetWorn Wears => _wants;

    /// <summary>She is on her way: whatever will move has to be there before anybody shoots.</summary>
    internal void Comes()
    {
        if (!_fell) stage.Comes();
    }

    /// <returns>False: the still things have to show it.</returns>
    internal bool Does(HuntNet net)
    {
        switch (net)
        {
            case HuntNet.Falls:
                if (_fell || !stage.Ready || !stage.Dresses) break;
                Falls("trap_falls");
                _on = true;
                In(WornAt, () => _wants = NetWorn.Whole);
                In(FellFor, () =>
                {
                    stage.Net("trap_waits");
                    // Nobody sees it now, and whatever comes next is torn.
                    _tears = true;
                });
                stage.Flings(NetLooks.Falls);
                return true;
            case HuntNet.OnTheGround when !_fell && stage.Can:
                if (stage.Ready) Alone();
                else
                {
                    stage.Comes();
                    _waits = _clock + WaitsFor;
                }
                return true;
            case HuntNet.Half when _on:
                if (_moves) Begins("trap_gives", "trap_lies_gives", GivesFor);
                stage.Flings(NetLooks.Gives);
                _wants = NetWorn.Half;
                return true;
            case HuntNet.Tears when _moves:
                Begins("trap_bursts", "trap_lies_bursts", BurstsFor);
                stage.Flings(NetLooks.Tears);
                In(BareAt, () =>
                {
                    if (_moves) Bares();
                });
                return true;
            // Beaten while the ropes tear: they go on tearing. The other clips begin with a net that is still on her.
            case HuntNet.Slips when _moves && _bare:
            case HuntNet.Slips or HuntNet.Burst when _lost && _bare:
                return true;
            case HuntNet.Slips when _moves:
                // Beaten in the moment in which it falls: it has to be on her first.
                var half = _wants == NetWorn.Half ? "_half" : "";
                stage.Flings(null);
                stage.Flings(NetLooks.Tears, _wants == NetWorn.Half ? 1 : 2, NetLooks.Beaten);
                Begins($"trap_beaten{half}", $"trap_lies_beaten{half}", SlipsFor);
                Bares();
                return true;
            case HuntNet.OnHer or HuntNet.Burst when _moves:
            case HuntNet.OnHer when _on:
                return true;
            // It can't move any more, but she wears it: it comes off her as the still pieces come to lie there.
            case HuntNet.Slips or HuntNet.Burst when _on:
                _then.Clear();
                Bares();
                return false;
            // What is only seen of a net that moves.
            case HuntNet.Half or HuntNet.Tears:
                return true;
        }
        _fell |= net != HuntNet.Hangs;
        return false;
    }

    private void Bares() => (_wants, _on, _bare) = (NetWorn.None, false, true);

    private void Falls(string how)
    {
        (_fell, _moves) = (true, true);
        _then.Clear();
        stage.Net(how);
        stage.Posts("trap_whips");
        // The still ones that haven't been relieved yet: for a moment both are there, rather than none.
        In(LetsGo, stage.NetIsGone);
        In(LetsGo, stage.PostsAreGone);
        In(WhipsFor, () => stage.Posts("trap_waits"));
    }

    private void Alone()
    {
        (_waits, _alone) = (double.NaN, true);
        Falls("trap_alone");
        In(AloneFor, () => stage.Net("trap_lies_alone"));
        stage.Flings(NetLooks.Falls, 1);
    }

    private void Begins(string clip, string then, double seconds)
    {
        _then.Clear();
        _tears = true;
        stage.Posts("trap_waits");
        stage.NetIsGone();
        stage.PostsAreGone();
        stage.Net(clip);
        In(seconds, () => stage.Net(then));
    }

    private void In(double seconds, Action does) => _then.Add((_clock + seconds, does));

    internal void Step(double seconds)
    {
        _clock += seconds;
        if (stage.Lost && !_lost)
        {
            (_lost, _moves) = (true, false);
            // Before anything of it moved the still things had made way for it, or were about to: they are all it needs.
            if (!_fell) stage.Stays(HuntNet.Hangs);
            else stage.Stays(_alone ? HuntNet.OnTheGround : _bare ? HuntNet.Burst : HuntNet.OnHer);
            // It was still falling: she wears it a little early rather than none at all.
            if (_on && _wants == NetWorn.None) _wants = NetWorn.Whole;
        }
        if (!_stands && !_fell && stage.Ready)
        {
            _stands = true;
            stage.Posts("trap_waits");
            In(Overlaps, stage.PostsAreGone);
            if (stage.Fits)
            {
                stage.Net("trap_hangs");
                In(Overlaps, stage.NetIsGone);
            }
        }
        if (_waits <= _clock || !double.IsNaN(_waits) && stage.Ready)
        {
            if (stage.Ready) Alone();
            else
            {
                (_waits, _fell) = (double.NaN, true);
                stage.NetLies();
            }
        }
        for (var i = 0; i < _then.Count;)
        {
            if (_then[i].At > _clock)
            {
                i++;
                continue;
            }
            var does = _then[i].Does;
            _then.RemoveAt(i);
            does();
        }
        if (_wants == _wears && _tears == _frays || _clock < _again) return;
        if (_tears && !_frays) _frays = stage.Frays();
        if (_wants != _wears && stage.Wears(_wants)) _wears = _wants;
        if (_wants != _wears || _tears != _frays) _again = _clock + Again;
    }

    /// <summary>The trap is taken away. She may still have to be given her own look: <see cref="Step"/> goes on until <see cref="Rests"/>.</summary>
    internal void Ends()
    {
        _then.Clear();
        (_fell, _moves, _on, _bare, _stands, _lost, _waits, _wants, _again) = (true, false, false, false, true, true, double.NaN, NetWorn.None, 0);
        _tears = _frays;
        stage.Flings(null);
        Step(0);
    }
}

/// <summary>The names of what moves. What there is of it says art/trap/moves.py.</summary>
internal static partial class TrapMoves
{
    /// <summary>Not the dragons': whoever looks for one of those doesn't find a net.</summary>
    internal const string Tag = "kiln-warhorse.trap";
    /// <summary>None may have the name of a still thing (TrapParts): Kiln knows both by one list of names, and the second of them isn't there at all.</summary>
    internal const string Net = "trap-net-moving";
    /// <summary>The same net once it is torn, on the same joints.</summary>
    internal static readonly Guid Torn = HorseModels.IdOf(Rags);
    /// <summary>The creature that is this post, and the thing with nothing but its hard sides.</summary>
    internal static string PostOf(string thing) => thing["kiln-warhorse.".Length..] + "-moving";
    internal static string SolidOf(string thing) => thing + "-solid";

    /// <summary>By the names of her colours (<see cref="DragonBook.Names"/>).</summary>
    internal static readonly IReadOnlyDictionary<string, (Guid Whole, Guid Half)> Looks = Worn.ToDictionary(look => look.Name, look => (HorseModels.IdOf(look.Whole), HorseModels.IdOf(look.Half)));
    internal static bool IsNetted(Guid model) => Looks.Values.Any(look => look.Whole == model || look.Half == model);
}

/// <summary>
/// The moving net and posts of one trap in the running game. They are creatures, because the game moves nothing else on joints: without a mind, never in a save, nobody's foe, and all of them that could be struck or aimed at lies deep in the ground.
/// Each hangs on the hard sides of a post, so that it stands where that stands and nothing pushes it.
/// </summary>
/// <param name="stays">What moves has failed: the still things have to be there again.</param>
internal sealed class LiveTrapMoves(TrapParts parts, HuntTrap trap, EntityId by, Func<WorldPosition, double?> ground, Action netGoes, Action postsGo, Action<HuntNet> stays, Action netLies) : ITrapStage
{
    /// <summary>Seconds every player's game gets to load them, and for how long one that is loose is fastened again before all of it is given up.</summary>
    private const double Loads = 1.5, TriesFor = 6;
    /// <summary>As long as each hangs where it should and shows what it was told, it is only looked at so often, in seconds.</summary>
    private const double LooksEvery = 0.25;
    /// <summary>Metres by which the posts may stand higher or lower than her, so that the net that moves hangs where the still one does.</summary>
    private const float Askew = 0.25f;
    /// <summary>So far away its dust is seen, metres; and of its pieces so many where a server shows less of its effects.</summary>
    private const float Seen = 220, Fewer = 0.6f;

    /// <summary>One of them.</summary>
    private sealed class One(string kind, WorldPosition at, AttachmentOffset off)
    {
        internal readonly string Kind = kind;
        internal readonly WorldPosition At = at;
        internal readonly AttachmentOffset Off = off;
        /// <summary>Its number, and with its serial: that it may not have in the step it is made in.</summary>
        internal EntityId Id;
        internal EntityRef Body;
        internal AttachmentHandle? Holds;
        internal string State = "trap_waits";
        internal Guid Template;
        internal bool Made, Fails, Safe;
        internal double Age, Loose;
        internal Quaternion Leans = Quaternion.Identity;
        internal bool Stands => Made && !Fails && Holds?.Current.Status == AttachmentStatus.Active;
    }

    private readonly HorseShow _show = new(parts.Log, "The trap for a dragon");
    private readonly List<EntityId> _solids = [];
    private readonly List<One> _all = [];
    private IDisposable? _hits;
    private EntityId _dragon;
    private VfxHandle _flings;
    private bool _over, _busy;
    private double _since;

    /// <summary>She that wears the net.</summary>
    internal EntityId Dragon { set => _dragon = value.IsNone ? _dragon : value; }

    public bool Lost => _all.Exists(one => one.Fails);
    public bool Can => !_over && !Lost && TrapMoves.Cooked && LiveLooks.Can && Capabilities.Is("kiln.spawn") && Capabilities.Is("spawn.destroy") && Capabilities.Is("anim.nonplayer_identity") && Attachments.RootAvailable;

    public bool Dresses => LiveLooks.Can;
    public bool Ready => _all.Count > 0 && _all.TrueForAll(one => one.Stands && one.Age >= Loads);
    public bool Fits => trap.Posts.All(post => Math.Abs(post.Y - Root.Y) <= Askew);
    /// <summary>Where she stands: there the net has its own middle.</summary>
    private WorldPosition Root => new(trap.Bait.X - trap.Ahead.X * HuntNumbers.StandsBehind, trap.Bait.Y + trap.Ground, trap.Bait.Z - trap.Ahead.Z * HuntNumbers.StandsBehind);

    public void Comes()
    {
        if (_all.Count > 0 || !Can) return;
        TrapParts.Piece[] posts = [TrapParts.PostAt(trap.Posts[0], trap.Posts[1], trap.Ahead), TrapParts.PostAt(trap.Posts[1], trap.Posts[0], trap.Ahead)];
        foreach (var post in posts)
        {
            _solids.Add(parts.Put(TrapMoves.SolidOf(post.Name), post.At, post.Turned, null, by));
            _all.Add(new(TrapMoves.PostOf(post.Name), post.At, new(Vector3.Zero, Quaternion.Identity)));
        }
        // It looks the way the posts do, so only the way there has to be turned.
        var (first, root) = (posts[0], Root);
        Vector3 way = new((float)(root.X - first.At.X), (float)(root.Y - first.At.Y), (float)(root.Z - first.At.Z));
        _all.Add(new(TrapMoves.Net, root, new(Vector3.Transform(way, Quaternion.Conjugate(first.Turned)), Quaternion.Identity)));
        if (_solids.Exists(s => s.IsNone))
        {
            Fails("its posts can't be put there");
            return;
        }
        // As with the posts that were built: nothing fells them as long as the trap stands.
        _hits = Events.On<EntityHurtEvent>(e =>
        {
            if (!parts.IsAnothers(e.Target)) e.Cancel();
        }, EventFilter.ForEntities([.. _solids]));
        _busy = true;
        foreach (var one in _all)
            if (!one.Fails) _ = Make(one);
    }

    private async Task Make(One one)
    {
        try
        {
            if (Blocks.Find(one.Kind, HorseKinds.ModId) is not CreatureHandle kind)
            {
                Fails($"{one.Kind} isn't known here");
                return;
            }
            var body = await kind.Spawn(one.At, HuntWay.YawOf(trap.Ahead), new CreatureSpawnOptions { Tag = TrapMoves.Tag, Flags = SpawnFlags.Transient, DespawnOnUnload = true });
            if (body.IsNone)
            {
                Fails($"{one.Kind} didn't come");
                return;
            }
            // From here on it is there, whatever else fails.
            (one.Id, one.Body, one.Template, one.Made) = (body, EntityRef.Of(body), kind.Guid, true);
            // The trap was taken away meanwhile, or another of them has failed, and nobody else would ever take this away.
            if (_over || one.Fails) Goes(one);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Fails($"{one.Kind}: {e.Message}"); }
    }

    /// <summary>
    /// Blows do nothing to it. On a real server a creature that was just made has no health for some steps, and Kiln refuses it until then:
    /// so it is asked again at each look, and the net never fails over it.
    /// </summary>
    private static void Protects(One one)
    {
        try
        {
            if (!Capabilities.Is("kiln.combat") || !Combat.TryGetHealth(one.Id, out var health) || health.Max <= 0) return;
            Combat.SetInvulnerable(one.Id, true);
            one.Safe = true;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }
    }

    /// <summary>All of it goes, and the still things show what they can: a net without its posts, or the other way round, would be worse.</summary>
    private void Fails(string why)
    {
        if (Lost) return;
        foreach (var one in _all) one.Fails = true;
        TakenAway();
        parts.Warn($"the net of a trap doesn't move: {why}");
    }

    /// <summary>Each step of the game: they are fastened, and show what they are told.</summary>
    internal void Step(double seconds)
    {
        if (_over || _all.Count == 0 || Lost || (_since += seconds) < LooksEvery && !_busy) return;
        (seconds, _since, _busy) = (_since, 0, false);
        try
        {
            for (var i = 0; i < _all.Count; i++)
            {
                var one = _all[i];
                if (!one.Made)
                {
                    _busy = true;
                    continue;
                }
                _busy |= (one.Age += seconds) < Loads;
                if (!one.Body.HasSerial) one.Body = EntityRef.Of(one.Id);
                else if (!one.Body.IsAlive)
                {
                    Fails($"{one.Kind} is gone");
                    return;
                }
                if (!one.Safe) Protects(one);
                _show.Show(one.Id, PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, one.State)));
                var holds = one.Holds?.Current.Status;
                if (holds == AttachmentStatus.Active)
                {
                    one.Loose = 0;
                    continue;
                }
                _busy = true;
                if (holds is AttachmentStatus.Pending or AttachmentStatus.Ending) continue;
                if ((one.Loose += seconds) > TriesFor)
                {
                    Fails($"{one.Kind} can't be fastened: {holds?.ToString() ?? "nobody knows it"}");
                    return;
                }
                if (Attachments.Capture(one.Body) is not { } child || Attachments.Capture(EntityRef.Of(_solids[i < _solids.Count ? i : 0])) is not { } parent) continue;
                one.Holds = Attachments.Attach(new AttachmentRelation(parent, child, AttachmentTarget.Root, one.Off, InheritScale: true)).Handle;
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { Fails(e.Message); }
    }

    public void Net(string state) => Shows(_all.Count - 1, state);
    public void Posts(string state)
    {
        for (var i = 0; i < _all.Count - 1; i++) Shows(i, state);
    }

    private void Shows(int which, string state)
    {
        _all[which].State = state;
        _busy = true;
    }

    /// <summary>A chain pulls at that post: it leans so from now on.</summary>
    internal void Leans(string post, Quaternion turn)
    {
        if (_over || Lost || _all.Find(one => one.Kind == TrapMoves.PostOf(post)) is not { Stands: true } one || Math.Abs(Quaternion.Dot(one.Leans, turn)) > Same) return;
        try
        {
            // While the last word is still on its way there is no next one: then in the next step.
            if (one.Holds!.Update(one.Off with { Orientation = turn }).Status != AttachmentStatus.Refused) one.Leans = turn;
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { parts.Once("leans", $"the post of a trap doesn't lean: {e.Message}"); }
    }
    /// <summary>The cosine of half of a twentieth of a degree: less than that nobody sees.</summary>
    private const float Same = 0.9999999f;

    // Once what moved is gone the still ones have come back, and stay.
    public void NetIsGone()
    {
        if (!Lost) netGoes();
    }
    public void PostsAreGone()
    {
        if (!Lost) postsGo();
    }
    public void NetLies() => netLies();
    public void Stays(HuntNet net) => stays(net);

    public bool Wears(NetWorn look)
    {
        // Nobody has worn one.
        if (_dragon.IsNone || !LiveLooks.Can) return true;
        try
        {
            if (look == NetWorn.None)
            {
                var her = Creatures.Of(_dragon);
                if (!TrapMoves.IsNetted(her.Model.ModelId)) return true;
                her.Model = GameModelRef.None;
                return !TrapMoves.IsNetted(her.Model.ModelId);
            }
            // By her creature, as her rage does (LiveGlow): a server's list of models is the game's own.
            var kind = Spawn.Inspect(_dragon)?.Template;
            if (DragonBook.Names.FirstOrDefault(name => Blocks.Find(DragonKinds.CreatureOf(name), HorseKinds.ModId) is CreatureHandle her && her.Guid == kind) is not { } colour) return false;
            var (whole, half) = TrapMoves.Looks[colour];
            return LiveLooks.Set(_dragon, look == NetWorn.Whole ? whole : half, parts.Log);
        }
        catch (KeyNotFoundException) { return true; }      // she is gone
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            parts.Once("wears", $"a dragon's look with the net on her: {e.Message}");
            return false;
        }
    }

    public bool Frays()
    {
        if (_all.Count == 0 || _all[^1] is { Fails: true } or { Made: false } || !LiveLooks.Can) return true;
        return LiveLooks.Set(_all[^1].Id, TrapMoves.Torn, parts.Log);
    }

    public void Flings(string? look, float how = 0, float gone = 0)
    {
        if (look is not null)
        {
            var (root, numbers) = (Root, new VfxParams().Set("number0", how).Set("number1", gone));
            // The ground under it, at three places round her: it is turned as she is and stands upright, so its dust has to be told where that rises.
            for (var i = 0; i < NetLooks.Ground.Count; i++)
            {
                var off = TrapParts.Side(trap.Ahead) * NetLooks.Ground[i].Right + trap.Ahead * NetLooks.Ground[i].Ahead;
                var high = ground(new(root.X + off.X, root.Y + 8, root.Z + off.Z));
                numbers = numbers.Set($"number{i + 2}", NetLooks.Rises((float)((high ?? double.NaN) - root.Y), 0));
            }
            _flings = Plays(look, root, numbers);
        }
        else if (_flings != VfxHandle.None)
        {
            try { Vfx.Stop(_flings, immediate: true); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }      // it ends by itself
            _flings = VfxHandle.None;
        }
    }

    /// <summary>An arrow has broken a core.</summary>
    internal void Bursts(WorldPosition core) => Plays(NetLooks.Core, core, new());

    /// <summary>For everybody: it begins in the same step as the clip it belongs to.</summary>
    private VfxHandle Plays(string look, WorldPosition at, VfxParams numbers)
    {
        var amount = HorseEffects.Amount();
        if (amount == EffectsAmount.Off) return VfxHandle.None;
        if (amount == EffectsAmount.Reduced) numbers = numbers.Set("count", Fewer);
        try { return Vfx.Available ? Vfx.PlayAt(VfxId.Named(HorseKinds.ModId, look), at, TrapParts.Looks(trap.Ahead), parameters: numbers, radius: Seen) : VfxHandle.None; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            parts.Once(look, $"the effect '{look}' isn't shown: {e.Message}");
            return VfxHandle.None;
        }
    }

    /// <summary>All of it is taken away.</summary>
    internal void Ends()
    {
        if (_over) return;
        _over = true;
        TakenAway();
        _all.Clear();
    }

    private void TakenAway()
    {
        _hits?.Dispose();
        _hits = null;
        foreach (var one in _all) Goes(one);
        foreach (var solid in _solids) parts.Remove(solid);
        _solids.Clear();
    }

    private void Goes(One one)
    {
        if (!one.Made) return;
        one.Made = false;
        try
        {
            _show.Free(one.Id);
            // By its serial: its number can be somebody else's by now. One that never had any is known by its kind.
            if (Capabilities.Is("spawn.destroy") && (one.Body.HasSerial || Spawn.Inspect(one.Id)?.Template == one.Template)) Spawn.DestroyIfAlive(one.Body.HasSerial ? one.Body : EntityRef.Of(one.Id));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { parts.Warn($"a piece of a trap is still there: {e.Message}"); }
    }
}
