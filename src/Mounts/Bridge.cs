// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// A clip that takes an animal over from what its legs do into something else (<c>made.bridges</c> in its file): out of standing into a trot without a walk between them, or out of one gait into another whose
/// feet come down in another order, where no moment of the stride would do and going on in step wouldn't either. It plays once, and the gait it leads into begins at its first picture while the clip shows
/// just that one too.
/// </summary>
/// <param name="Name">Of the clip and of its state in the graph.</param>
/// <param name="Begins">Where in the stride of the gait it leads out of it begins, 0 to 1; null: anywhere.</param>
/// <param name="Until">Seconds from its beginning at which what it leads into begins.</param>
internal sealed record Bridge(string Name, Legs From, Legs To, double? Begins, double Until)
{
    internal uint State { get; } = PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", Name));

    /// <summary>Nobody notices that it waits so many seconds for the moment at which one begins; if none does by then, it goes over as it would without any.</summary>
    internal const double Waits = 0.3;
}
