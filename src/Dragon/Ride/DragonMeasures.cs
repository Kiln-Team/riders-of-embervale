// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>Her measures as a rider needs them, all in one place: another body changes these and nothing else (models/dragon-measures.json, the file's X the other way round).
/// Real metres (the file's are those of the size she is modelled in) from her feet while she rests, X right, Y up, Z ahead.</summary>
internal static class DragonMeasures
{
    /// <summary>The joint that carries a rider, at the root of her neck, and the slot of her body that is on it. The rider moves and turns with it.</summary>
    internal const string SeatJoint = "neck_005", SeatSlot = "Generic00";
    /// <summary>Where that joint is and how it is turned while she rests.</summary>
    internal static readonly Vector3 Joint = new Vector3(0, 4.9305f, 3.7295f) * DragonNumbers.MadeAt;
    internal static readonly Quaternion JointTurn = Quaternion.Normalize(new(-0.17705f, 0.68458f, -0.17705f, 0.68458f));
    /// <summary>Where a rider's hips are.</summary>
    internal static readonly Vector3 Seat = new Vector3(0, 5.8009f, 3.3309f) * DragonNumbers.MadeAt;
    internal static readonly Vector3 Head = new Vector3(0, 6.038f, 7.134f) * DragonNumbers.MadeAt;
    /// <summary>Where a rider's own origin is, half a metre under the hips, and how they are turned: everything of theirs is made in the frame of that joint. Her neck goes up ahead, so they lean
    /// back with it, and in a roll they hang upside down with her. The two spikes they hold on to hang on the next joint, and between the two her neck never bends. (The joint's X points back in the game.) Where
    /// they sit goes with her size, and that half metre is a person's, whatever size she has.</summary>
    internal static readonly Vector3 Rider = Joint + Vector3.Transform(new Vector3(-0.0734f, 0.9545f, 0) * DragonNumbers.MadeAt + new Vector3(-0.0349f, -0.5008f, 0), JointTurn);
    internal static readonly Quaternion RiderTurn = Quaternion.Normalize(JointTurn * Quaternion.CreateFromAxisAngle(Vector3.UnitY, -MathF.PI / 2) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -3.99f * MathF.PI / 180));
}
