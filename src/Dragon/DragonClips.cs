// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>One of the dragon's clips.</summary>
/// <param name="Seconds">How long a loop is, or after how many seconds a clip that is played once is left.</param>
/// <param name="Seam">Seconds from one moment to the next at which a loop can be left; 0: at any time.</param>
internal sealed record DragonClip(string Name, double Seconds, bool Loops = false, double Seam = 0)
{
    /// <summary>The seconds at which its wings push down hardest.</summary>
    internal IReadOnlyList<double> Pushes { get; init; } = [];
    /// <summary>From when to when fire leaves its mouth.</summary>
    internal (double From, double To)? Flame { get; init; }
    /// <summary>So long after it began fire leaves its mouth in this picture, or has yet to.</summary>
    internal bool Flames(double at) => Flame is { } flame && (Loops || at < flame.To);
    /// <summary>The state of the graph that is shown for it: another one as long as the clip isn't made.</summary>
    internal string Shown { get; init; } = Name;
    internal bool Made { get; init; } = true;
    /// <summary>The loop it ends in, for one that isn't in <see cref="DragonClips.After"/>.</summary>
    internal DragonClip? Ends { get; init; }
    /// <summary>So many times faster than it was made it plays, and that is in all seconds here. A table of its moments is asked for the seconds it was made with: these, times this.</summary>
    internal float Fast { get; init; } = 1;
    /// <summary>Seconds in which the graph fades into it, by the curve SmoothStep.</summary>
    internal float Fades { get; init; }
    /// <summary>It goes on in the stride, and its pictures lie in one row with those before it: in <see cref="Fades"/> seconds the number "turn" goes over to it, and the graph itself fades it in only for so long. A fade of
    /// one that goes on in the stride ("sync") holds both clips still while it lasts. Null: an ordinary one.</summary>
    internal float? Joins { get; init; }
    /// <summary>It can't wait for the end of another clip (<see cref="DragonClips.AtOnce"/>).</summary>
    internal bool Now { get; init; }
}

/// <summary>How one dies that lies on the ground already, for whoever has it in hand (<see cref="DragonLoan.Dies"/>): a clip and the loop it ends in, and the seconds of its last call and of what strikes the ground.</summary>
internal sealed record DragonDeath(DragonClip Clip, DragonClip Dead, double Calls, IReadOnlyList<double> Strikes)
{
    /// <summary>The clip has been on for so many seconds already, and goes on.</summary>
    internal double From { get; init; }
}

/// <summary>The dragon's clips by the names of art/dragon/CLIPS.md. Their numbers are in <see cref="DragonTables"/>; those here are for the clips that aren't made yet, and count no more once they are.
/// It always circles to the right, so of the two ways to tip over it needs one.</summary>
internal static class DragonClips
{
    internal static readonly DragonClip
        Glide = Of("glide"), Beat = Of("beat"), Launch = Of("launch"),
        BeatIn = Of("beat_in"), BeatOut = Of("beat_out"), Harder = Of("harder"), Easier = Of("easier"),
        DiveIn = Of("dive_in_right"), Dive = Of("dive"),
        DiveFireIn = Of("dive_fire_in"), DiveFire = Of("dive_fire"), DiveFireOut = Of("dive_fire_out"),
        PullOut = Of("pull_out"), PullOutFire = Of("pull_out_fire"),
        // The same dive with its wings shut, for a long steep one: number for number the same way through the air, only the names are others (a test holds them to that).
        PlungeIn = Of("plunge_in_right"), Plunge = Of("plunge"),
        PlungeFireIn = Of("plunge_fire_in"), PlungeFire = Of("plunge_fire"), PlungeFireOut = Of("plunge_fire_out"),
        PlungeOut = Of("plunge_out"), PlungeOutFire = Of("plunge_out_fire"),
        Roar = Of("roar_air"), Hit = Of("hit_air"),
        FallIn = Of("fall_in"), Fall = Of("fall"), Crash = Of("crash"), Dead = Of("dead"),
        // Killed low and fast, before it is limp to the end.
        CrashLow = Of("crash_low"), DeadLow = Of("dead_low");

    /// <summary>Seconds of <see cref="PullOutFire"/> in which its mouth is still open.</summary>
    internal static readonly double PullOutBurns = PullOutFire.Flame!.Value.To;
    /// <summary>What the graph's numbers "turn" and "climb" are 1 at, in degrees of bank and of nose; and the seconds in which "look" goes from 0 to 1.</summary>
    internal static readonly double FullTurn = DragonTables.BankAtTurn1;
    internal const double FullClimb = 30, LooksIn = 1.5;

    internal static readonly IReadOnlyList<DragonClip> All =
        [Glide, Beat, Launch, BeatIn, BeatOut, Harder, Easier, DiveIn, Dive, DiveFireIn, DiveFire, DiveFireOut, PullOut, PullOutFire, PlungeIn, Plunge, PlungeFireIn, PlungeFire, PlungeFireOut, PlungeOut, PlungeOutFire, Roar, Hit, FallIn, Fall, Crash, Dead, CrashLow, DeadLow];

    /// <param name="seconds">For a clip that may still be missing.</param>
    private static DragonClip Of(string name, double seconds = 0, bool loops = false) =>
        DragonTables.Of(name) is { } row ? new(name, row.Seconds, row.Loops, row.Seam) { Pushes = row.Pushes, Flame = row.Flame, Shown = Listed(name) }
        : seconds > 0 ? new(name, seconds, loops) { Shown = "glide", Made = false }
        : throw new InvalidOperationException($"{DragonTables.File} has no clip {name}");

    /// <summary>What the graph calls it: Kiln refuses a whole graph that has a state named like one of the game's own (art/dragon/game.py, OURS).</summary>
    internal static string Listed(string name) => name switch { "fall" => "falling", "dead" => "lying_dead", "walk" => "walking", _ => name };

    /// <summary>The loop a clip that is played once ends in.</summary>
    internal static DragonClip After(DragonClip clip) => clip switch
    {
        { Loops: true } => clip,
        _ when clip == BeatIn || clip == Easier => Beat,
        _ when clip == Harder || clip == PullOut || clip == PullOutFire || clip == PlungeOut || clip == PlungeOutFire => Launch,
        _ when clip == DiveIn || clip == DiveFireOut => Dive,
        _ when clip == DiveFireIn => DiveFire,
        _ when clip == PlungeIn || clip == PlungeFireOut => Plunge,
        _ when clip == PlungeFireIn => PlungeFire,
        _ when clip == FallIn => Fall,
        _ when clip == Crash => Dead,
        _ when clip == CrashLow => DeadLow,
        _ => clip.Ends ?? Glide,
    };

    /// <summary>What comes next on the way from one loop to another: the clip between them, or the other one where there is none.</summary>
    internal static DragonClip Next(DragonClip from, DragonClip to) =>
        from == Glide && (to == Beat || to == Launch) ? BeatIn
        : from == Beat && to == Launch ? Harder
        : from == Beat && (to == Glide || to == Roar) ? BeatOut
        : from == Launch && (to == Glide || to == Beat || to == Roar) ? Easier
        : from == Dive && to == DiveFire ? DiveFireIn
        : from == DiveFire && to == Dive ? DiveFireOut
        : from == Plunge && to == PlungeFire ? PlungeFireIn
        : from == PlungeFire && to == Plunge ? PlungeFireOut
        : to;

    /// <summary>Whether it shuts its wings for a dive: decided once, when it tips over.</summary>
    /// <param name="falls">Degrees down.</param>
    /// <param name="down">Metres from there to its lowest point. Out of its circle that is always enough; one that begins lower down keeps them open.</param>
    internal static bool Shuts(double falls, double down) => falls >= DragonNumbers.ShutsAt && down >= DragonNumbers.ShutsFrom;

    /// <summary>What can't wait for the end of another clip: its body does it already.</summary>
    internal static bool AtOnce(DragonClip clip) => clip.Now || clip == DiveIn || clip == PullOut || clip == PullOutFire || clip == PlungeIn || clip == PlungeOut || clip == PlungeOutFire || clip == FallIn || clip == Crash || clip == CrashLow;
}

/// <summary>Which clip a dragon shows. What it should look like goes in, and every clip in between is played on the way there.</summary>
internal sealed class DragonLooks
{
    internal DragonClip Clip { get; private set; } = DragonClips.Glide;
    /// <summary>Seconds since it began.</summary>
    internal double At { get; private set; }
    /// <summary>Its wings push down hardest in this step.</summary>
    internal bool Pushes { get; private set; }

    /// <summary>Fire leaves its mouth in this picture, or has yet to.</summary>
    internal bool Flames => Clip.Flames(At);

    /// <summary>It shows this already, so long since it began.</summary>
    internal void GoesOn(DragonClip clip, double at) => (Clip, At) = (clip, at);

    /// <summary>It lies on the ground as after its fall.</summary>
    internal void Lie() => (Clip, At) = (DragonClips.Crash, DragonClips.Crash.Seconds);

    /// <returns>Whether another clip begins in this step.</returns>
    internal bool Step(double seconds, DragonClip wants)
    {
        At += seconds;
        Pushes = Clip.Pushes.Any(push => (Clip.Loops ? (At - push) % Clip.Seconds : At - push) is var since && since >= 0 && since < seconds);
        if (Clip == wants) return false;
        if (!DragonClips.AtOnce(wants))
        {
            if (!Clip.Loops && At < Clip.Seconds) return false;
            if (Clip.Seam > 0 && At % Clip.Seam >= seconds) return false;
        }
        var from = DragonClips.After(Clip);
        // The end of a clip that is played once is the first picture of its loop: from there straight on.
        Clip = DragonClips.AtOnce(wants) || from == wants ? wants : DragonClips.Next(from, wants);
        At = 0;
        return true;
    }
}
