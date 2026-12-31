// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class HorseBlows
{
    internal EntityId Body => who.Horse;

    /// <summary>The two feet strike together. Only a hit on the marked enemy can catch its neighbours.</summary>
    internal bool Rake(DivingStrike how, StrikeRoom room, EntityId mark, WorldPosition at, double yaw, double speed)
    {
        var blow = how.Move.Blow;
        var (sin, cos) = Math.SinCos(Flying.Radians(yaw));
        WorldPosition claws = new(at.X + sin * blow.Ahead, at.Y, at.Z + cos * blow.Ahead);
        if (mark.IsNone || host.PositionOf(mark) is not { } centre || Pouncing.Flat(claws, centre) > blow.Radius ||
            !InReach(mark, centre) || !host.IsFoe(mark)) return false;
        var amount = Balance.Damage(blow with { Strength = how.Strength(speed) }, host.LevelOf(who.Horse), host.Rules.DamageFactor * Strength);
        if (amount <= 0) return false;
        Rakes(mark);
        foreach (var foe in host.FoesNear(centre, blow.Radius))
            if (foe != mark && host.PositionOf(foe) is { } also && centre.DistanceTo(also) <= blow.Radius && InReach(foe, also)) Rakes(foe);
        return true;

        bool InReach(EntityId foe, WorldPosition there) => foe != who.Horse && foe != who.Rider &&
            Math.Abs(at.Y - there.Y) <= how.Move.Height && host.HealthOf(foe) is not <= 0 && room.Reaches(at, there);

        void Rakes(EntityId foe)
        {
            var throws = host.MayThrow(foe);
            Hit(foe, HorseBlow.Move, amount, throws ? HitReaction.ThrowIntoAir : blow.Reaction, throws ? blow.PushBack : (byte)0, (float)speed);
        }
    }
}
