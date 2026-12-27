// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How somebody on their own feet feeds an animal in the middle of its game (a part "meal" of that game): a clip of theirs among <see cref="RiderClips.OnFoot"/>, and the place before the animal it is made for. The
/// animal's own clip has to begin in the same step (<see cref="IFeeding.Starts"/>).
/// </summary>
internal sealed class MealLife
{
    internal string Clip { get; }
    /// <summary>Where they stand, metres in the animal's own space: to its right, and ahead of it. They face it.</summary>
    internal (double Right, double Ahead) Stands { get; }
    /// <summary>Seconds into the clip the food leaves their hand, and how long all of it lasts. Until it has left their hand they stay where they are; after that whoever walks off has done with it.</summary>
    internal double Gives { get; }
    internal double Lasts { get; }
    /// <summary>They are put into their place from so far at the most: a step. Whoever is farther from it plays the clip where they are.</summary>
    internal double Reaches { get; }
    /// <summary>They are put there also where water stands so deep over the ground, metres: beside one that lies in the water they wade. 0: dry ground only.</summary>
    internal double Wades { get; }

    internal MealLife(MountPart part)
    {
        (Clip, Stands) = (part.Text("clip"), part.Two("stands"));
        (Gives, Lasts, Reaches) = (part.Number("gives"), part.Number("lasts"), part.Number("reaches"));
        Wades = part.Has("wades") ? part.Number("wades") : 0;
        if (Wades < 0) throw part.Wrong("wades", "has to be meters of water, not below 0");
        if (!(Gives > 0 && Lasts > Gives)) throw part.Wrong("gives", "has to be within the clip, and lasts after it");
        if (!(Stands.Ahead > 0 && Reaches >= 0)) throw part.Wrong("stands", "has to be ahead of the animal, and reaches not below 0");
    }

    /// <summary>The place they stand in before an animal that is there and faces that way, and the way they face.</summary>
    internal (Flat At, double Yaw) Before(Flat animal, double yaw) => (animal.Along(yaw, Stands.Ahead).Along(yaw + 90, Stands.Right), Handling.Off(yaw + 180, 0));
}
