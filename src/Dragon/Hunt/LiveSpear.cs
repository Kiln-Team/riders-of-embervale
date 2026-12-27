// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The spear in her neck. Like the chains across her it hangs on her root, always at zero, with its point
/// already in her while she lies dazed. The one in their hand is a main-hand visual on the player (LiveFinish).</summary>
internal sealed class LiveSpear(LiveWorld world, EntityId dragon, Logger log)
{
    internal const string Kind = "finish-spear", Hand = "finish-spear-hand";
    internal const string Waits = "finish_spear_waits", Acts = "finish_spear", Sticks = "finish_spear_sticks";
    internal static readonly ItemId InHand = new(BlockIds.Fnv(BlockIds.Derive(HorseKinds.ModId, "item", Hand)));
    internal static readonly AttachmentOffset Root = new(Vector3.Zero, Quaternion.Identity);
    private readonly HungBody _neck = new(Kind, Root, new HorseShow(log, "The spear for a dragon"), log);
    private EntityRef _hers;
    private double _since;

    internal EntityId Id => _neck.Id;
    internal bool Over { get; private set; }
    internal bool Ready => !Over && _neck.Ready;
    internal bool Struck { get; private set; }

    internal static bool Can => HungBody.Can && HungBody.Knows(Kind) && Visuals.Available
        && Blocks.Find(Hand, HorseKinds.ModId)?.Id == InHand.Value;

    /// <summary>Also after the hunt, until her body goes. A new body after an unload has no blow to play again.</summary>
    internal void Step(double seconds)
    {
        if (Over) return;
        if (!_hers.HasSerial) _hers = EntityRef.Of(dragon);
        if (_hers.HasSerial && !_hers.IsAlive || world.PositionOf(dragon) is not { } at || _neck.GivenUp)
        {
            Ends();
            return;
        }
        if (!Struck) _neck.Shows(Waits);
        else if ((_since += seconds) >= FinishTimes.Ends - FinishTimes.Blow || !_neck.IsThere) _neck.Shows(Sticks);
        _neck.Step(seconds, _hers, at, 0, may: true);
    }

    /// <summary>Frame zero is already full size, under both fists. No run-up for a spectator coming late.</summary>
    internal void Strikes()
    {
        Struck = true;
        _neck.Shows(Acts);
    }

    internal void Ends()
    {
        Over = true;
        _neck.Ends();
    }
}
