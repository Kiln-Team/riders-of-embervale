// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// One creature without a mind that hangs on another body and shows what it is told, as the net of a trap and the finishing spear do (<see cref="LiveTrapMoves"/>, <see cref="LiveSpear"/>): in no save, nothing hurts it, and it
/// goes when it is told to. If the game has taken it away meanwhile, because nobody was near, it is made again.
/// </summary>
/// <param name="kind">Its name in blocks/*.creatures.json.</param>
/// <param name="off">Where it hangs, in the axes of what it hangs on.</param>
/// <param name="wears">It wears another look than its kind's: this puts it on, and says whether it has. Until then it shows <paramref name="bare"/>, whatever it is told.</param>
internal sealed class HungBody(string kind, AttachmentOffset off, HorseShow show, Logger log, Func<EntityId, bool>? wears = null, string bare = "")
{
    /// <summary>Seconds every player's game gets to load it, how long it is fastened again before it is given up, how often it is looked at while all is well, and until it is made once more.</summary>
    internal const double Loads = 1.5, TriesFor = 6, LooksEvery = 0.25, Again = 2;
    /// <summary>It is given up after so many of them have come to nothing one after the other.</summary>
    internal const int Most = 3;

    private EntityId _id;
    private EntityRef _body;
    private Guid _template;
    private AttachmentHandle? _holds;
    private string _state = "", _why = "";
    private double _age, _loose, _looks, _waits;
    private bool _asked, _made, _safe, _worn, _over;
    private int _failed;

    internal string Kind => kind;
    /// <summary>None: it isn't there.</summary>
    internal EntityId Id => _made ? _id : EntityId.None;
    internal EntityRef Body => _made ? _body : default;
    internal bool IsThere => _made && !_over;
    /// <summary>It looks as it shall.</summary>
    internal bool IsWorn => IsThere && _worn;
    /// <summary>It hangs where it belongs, and every game has had the time to load it.</summary>
    internal bool Ready => IsThere && _age >= Loads && _holds?.Current.Status == AttachmentStatus.Active;
    /// <summary>It can't be had here.</summary>
    internal bool GivenUp { get; private set; }
    /// <summary>What it still waits for until it is <see cref="Ready"/>, for the log. Null: nothing.</summary>
    internal string? Lacks =>
        !_made && _failed > 0 ? $"it didn't come: {_why}"
        : !_asked ? NotAsked
        : !_made ? "it was asked for and isn't there yet"
        : _age < Loads ? "it has only just come"
        : _holds?.Current.Status is not AttachmentStatus.Active ? $"it isn't fastened: {Fastened}" : null;
    internal const string NotAsked = "nobody has asked for it";
    private string Fastened => _holds?.Current.Status.ToString() ?? "nobody knows it";

    /// <summary>This package has one.</summary>
    internal static bool Knows(string kind) => Blocks.Find(kind, HorseKinds.ModId) is CreatureHandle;
    /// <summary>And this game can show such a thing.</summary>
    internal static bool Can => Capabilities.Is("kiln.spawn") && Capabilities.Is("spawn.destroy") && Capabilities.Is("anim.nonplayer_identity") && Attachments.RootAvailable;

    /// <summary>In every step of the game.</summary>
    /// <param name="on">What it hangs on.</param>
    /// <param name="at">Where it is made; it comes to its place as soon as it is fastened.</param>
    /// <param name="may">Somebody is near enough for the game to keep it.</param>
    internal void Step(double seconds, EntityRef on, WorldPosition at, float yaw, bool may)
    {
        if (_over || GivenUp) return;
        _waits -= seconds;
        if (!_asked)
        {
            if (!may || _waits > 0) return;
            _asked = true;
            _ = Make(at, yaw);
            return;
        }
        if (!_made) return;
        _age += seconds;
        if ((_looks += seconds) < LooksEvery && Ready) return;
        var since = _looks;
        _looks = 0;
        try
        {
            if (!_body.HasSerial) _body = EntityRef.Of(_id);
            else if (!_body.IsAlive)
            {
                // Nobody was near, and the game put it away. That is no fault of its.
                Gone();
                return;
            }
            Protects();
            if (!_worn) _worn = wears?.Invoke(_id) ?? true;
            Show();
            Hangs(on, since);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException) { Fails(e.Message); }
    }

    private async Task Make(WorldPosition at, float yaw)
    {
        try
        {
            if (Blocks.Find(kind, HorseKinds.ModId) is not CreatureHandle made)
            {
                Fails("nobody knows it here");
                return;
            }
            var body = await made.Spawn(at, yaw, new CreatureSpawnOptions { Tag = TrapMoves.Tag, Flags = SpawnFlags.Transient, DespawnOnUnload = true });
            if (body.IsNone)
            {
                Fails("it didn't come");
                return;
            }
            (_id, _body, _template, _made, _safe, _worn, _age, _loose, _looks) = (body, EntityRef.Of(body), made.Guid, true, false, false, 0, 0, LooksEvery);
            // All of it was taken away meanwhile, and nobody else would ever take this one.
            if (_over) Destroys();
        }
        catch (Exception e) when (e is not OutOfMemoryException) { Fails(e.Message); }
    }

    /// <summary>Blows do nothing to it. On a real server it has no health for some steps after it was made, and is asked again until then.</summary>
    private void Protects()
    {
        if (_safe || !Capabilities.Is("kiln.combat") || !Combat.TryGetHealth(_id, out var health) || health.Max <= 0) return;
        Combat.SetInvulnerable(_id, true);
        _safe = true;
    }

    private void Hangs(EntityRef on, double seconds)
    {
        switch (_holds?.Current.Status)
        {
            case AttachmentStatus.Active:
                (_loose, _failed) = (0, 0);
                return;
            case AttachmentStatus.Pending or AttachmentStatus.Ending: return;
        }
        if ((_loose += seconds) > TriesFor) Fails($"it can't be fastened: {Fastened}");
        else if (Attachments.Capture(_body) is { } child && Attachments.Capture(on) is { } parent)
            _holds = Attachments.Attach(new AttachmentRelation(parent, child, AttachmentTarget.Root, off, InheritScale: true)).Handle;
    }

    /// <summary>What it shows from now on, in this very step.</summary>
    internal void Shows(string state)
    {
        if (state == _state) return;
        _state = state;
        if (IsThere) Show();
    }

    private void Show()
    {
        var state = _worn || wears is null ? _state : bare;
        if (state.Length > 0) show.Show(_id, PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(HorseKinds.ModId, state)));
    }

    /// <summary>It hangs a little elsewhere from now on. False: not yet, the last word about it is still on its way.</summary>
    internal bool Moves(AttachmentOffset to)
    {
        if (_holds is not { Current.Status: AttachmentStatus.Active } holds) return false;
        try { return holds.Update(to).Status != AttachmentStatus.Refused; }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            Fails(e.Message);
            return false;
        }
    }

    private void Gone()
    {
        Frees();
        (_asked, _made, _holds, _waits) = (false, false, null, Again);
    }

    private void Fails(string why)
    {
        if (_over || GivenUp) return;
        if (_made) Destroys();
        (_asked, _made, _holds, _waits, _why) = (false, false, null, Again, why);
        if (++_failed < Most) return;
        GivenUp = true;
        log.Warn($"The hunt: {kind} can't be shown here: {why}");
    }

    private void Frees()
    {
        try { show.Free(_id); }
        catch (Exception e) when (e is not OutOfMemoryException) { log.Warn($"The hunt: couldn't stop the clip of {kind}: {e.Message}"); }
    }

    private void Destroys()
    {
        Frees();
        _made = false;
        try
        {
            // By its serial: its number can be somebody else's by now. One that never had any is known by its kind.
            if (_body.HasSerial || Spawn.Inspect(_id)?.Template == _template) Spawn.DestroyIfAlive(_body.HasSerial ? _body : EntityRef.Of(_id));
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { log.Warn($"The hunt: {kind} is still there: {e.Message}"); }
    }

    /// <summary>It is taken away, for good.</summary>
    internal void Ends()
    {
        if (_over) return;
        _over = true;
        if (_made) Destroys();
    }
}
