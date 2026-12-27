// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The targets of one dragon in the running game (<see cref="DragonTargets"/>). They come a few in a step and hang on her joints until they are taken off or she goes; what hits one
/// of them hits her.</summary>
internal sealed class HungTargets(LiveWorld world, EntityId body, Action<string> says)
{
    /// <summary>New ones in a step, and seconds after which one that can't be hung is given up.</summary>
    private const int ComeInStep = 6;
    private const double TriesFor = 15, LooksEvery = 1;

    private static byte[]? s_slots;
    private readonly (EntityRef Ref, AttachmentHandle? Handle)[] _all = new (EntityRef, AttachmentHandle?)[DragonTargets.All.Length];
    private int _made, _looked;
    private double _for, _looksAt;
    private bool _done, _gaveUp;

    internal int Hanging { get; private set; }

    /// <param name="hers">Her body, with its serial.</param>
    internal void Step(double seconds, EntityRef hers)
    {
        if (_gaveUp) return;
        _for += seconds;
        try
        {
            if (!hers.HasSerial || Attachments.Capture(hers) is not { } parent) return;
            s_slots ??= Slots();
            for (var n = 0; n < ComeInStep && _made < _all.Length; n++) _all[_made] = (Make(_made++), null);
            if (_done) Look(parent);
            else Hang(parent);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException or KeyNotFoundException)
        {
            GiveUp(e.Message);
        }
    }

    private static byte[] Slots()
    {
        var known = (GameTypes.Find("keen::AttachmentSlot") ?? throw new KeyNotFoundException("the game's attachment slots aren't known here")).EnumValues.ToDictionary(v => v.Name, v => (byte)v.Value);
        return [.. DragonTargets.All.Select(t => known[t.Slot])];
    }

    /// <summary>With what the game itself gives the child of a creature: a hit on it is hers, it is on her side, and it goes when she goes.</summary>
    private EntityRef Make(int which)
    {
        var id = body.Value;
        List<SpawnComponent> with = [SpawnComponent.Of("ImpactHierarchy", Words(id, id, 0, id)), SpawnComponent.Of("DespawnLink", Words(id, 1)), SpawnComponent.Of("OwnerRelationship", Words(id))];
        if (World.ReadBytes(body, "Faction") is { } side) with.Add(SpawnComponent.Of("Faction", side));
        var made = Spawn.TryEntity(DragonTargets.All[which].Template, world.PositionOf(body) ?? default, 0, new SpawnOptions { Tag = DragonKinds.Tag, Flags = SpawnFlags.Transient, Components = with });
        return made.Ok ? made.Entity : throw new InvalidOperationException(made.Reason);

        static byte[] Words(params uint[] words) => [.. words.SelectMany(BitConverter.GetBytes)];
    }

    private void Hang(AttachmentEntity parent)
    {
        Hanging = 0;
        for (var i = 0; i < _made; i++) if (Hold(i, parent)) Hanging++;
        if (Hanging == _all.Length) _done = true;
        else if (_for > TriesFor)
        {
            _done = true;
            says($"{_all.Length - Hanging} of {_all.Length} places on a dragon can't be hit: {string.Join(", ", DragonTargets.All.Where((_, i) => _all[i].Handle?.Current.Status != AttachmentStatus.Active).Select(t => t.Joint).Take(5))}: {_all.Select(a => a.Handle?.Current).FirstOrDefault(c => c is { Status: not AttachmentStatus.Active })?.Reason}");
        }
    }

    /// <summary>Whether one hangs; one that doesn't is hung.</summary>
    private bool Hold(int which, AttachmentEntity parent)
    {
        var (target, handle) = _all[which];
        if (handle?.Current.Status is AttachmentStatus.Active) return true;
        if (handle?.Current.Status is AttachmentStatus.Pending or AttachmentStatus.Ending) return false;
        // An entity may not have its serial in the step it is made in.
        if (!target.HasSerial) _all[which].Ref = target = EntityRef.Of(target.Id);
        if (Attachments.Capture(target) is not { } child) return false;
        _all[which].Handle = Attachments.Attach(new AttachmentRelation(parent, child, AttachmentTarget.Point(s_slots![which]), new AttachmentOffset(Vector3.Zero, Quaternion.Identity), InheritScale: false)).Handle;
        return false;
    }

    /// <summary>Once they all hang only one of them is looked at now and then.</summary>
    private void Look(AttachmentEntity parent)
    {
        if (_for < _looksAt) return;
        _looksAt = _for + LooksEvery / _all.Length;
        _looked = (_looked + 1) % _all.Length;
        if (_all[_looked].Ref.IsAlive) Hold(_looked, parent);
    }

    private void GiveUp(string why)
    {
        _gaveUp = true;
        TakeOff();
        says($"Only the trunk of a dragon can be hit here: {why}");
    }

    /// <summary>Where one of her joints is now. Null: no target hangs there.</summary>
    internal WorldPosition? PlaceOf(string joint) => Array.FindIndex(DragonTargets.All, t => t.Joint == joint) is >= 0 and var i && _all[i] is { Handle.Current.Status: AttachmentStatus.Active } one ? world.PositionOf(one.Ref.Id) : null;

    /// <summary>What a hit at a place struck. Null: her trunk, or nobody can tell.</summary>
    internal LimbTarget? Struck(WorldPosition at) => DragonTargets.Struck([.. _all.Select(a =>
        !a.Ref.Id.IsNone && world.TransformOf(a.Ref.Id) is { } t ? ((Vector3, Quaternion)?)(new((float)(t.Position.X - at.X), (float)(t.Position.Y - at.Y), (float)(t.Position.Z - at.Z)), t.Rotation) : null)]);

    internal void TakeOff()
    {
        for (var i = 0; i < _made; i++)
            try { if (Capabilities.Is("spawn.destroy")) Spawn.DestroyIfAlive(_all[i].Ref); }
            catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { }  // it goes with her, and never was in a save
        Array.Clear(_all);
        (_made, Hanging, _done) = (0, 0, false);
    }
}
