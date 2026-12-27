// SPDX-License-Identifier: MIT
// Made by art/dragon/finisher.py: change it there.
namespace WarHorse;

internal sealed partial class FinishWay
{
    /// <summary>The place their clip is written against, from the clip's first second on: metres to her right and ahead of her root, on flat ground, and which way they look, in degrees to the right of hers.</summary>
    private static readonly (float X, float Z, float Looks)[] s_made =
    [
        (-3.619f, 5.081f, 63.0f), (-3.606f, 5.087f, 63.2f), (-3.565f, 5.110f, 63.9f), (-3.482f, 5.155f, 65.2f), (-3.375f, 5.213f, 67.0f), (-3.248f, 5.282f, 69.0f),
        (-3.110f, 5.357f, 71.2f), (-2.967f, 5.435f, 73.5f), (-2.835f, 5.507f, 75.6f), (-2.709f, 5.575f, 77.7f), (-2.578f, 5.646f, 79.8f), (-2.447f, 5.718f, 81.9f),
        (-2.338f, 5.777f, 83.6f), (-2.255f, 5.822f, 85.0f), (-2.199f, 5.853f, 85.9f), (-2.172f, 5.867f, 86.3f), (-2.155f, 5.877f, 86.6f), (-2.142f, 5.884f, 86.8f),
        (-2.134f, 5.888f, 86.9f), (-2.130f, 5.890f, 87.0f), (-2.130f, 5.890f, 87.0f), (-2.130f, 5.890f, 87.0f),
    ];
    /// <summary>Seconds from one of them to the next.</summary>
    internal const double MadeEvery = 0.1;
}
