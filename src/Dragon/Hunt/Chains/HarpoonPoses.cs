// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>What the body of whoever stands at a harpoon thrower does. The first two are numbers on the graph.</summary>
internal enum HarpoonerDoes : byte { Kicks, Cranks, Aims }

/// <summary>
/// The two states of whoever stands at a harpoon thrower on the player's graph (art/harpoon/gunner.py). In one of them both hands lie on the grips, for as long as they are asked to; in the other one lie the two that are played once,
/// the crank and the kick of a shot, and a number says which. Aiming and the kick are mixed by how steep the thrower points.
/// <para>What goes out goes out with the numbers of what comes after it, and with 0 where they let go. So the kick is number 0, for whoever has hit her with it lets go in the middle of it; and aiming, which has no use for that number,
/// takes it all the same: else the crank would turn into a kick on its way out.</para>
/// </summary>
internal static class HarpoonPoses
{
    /// <summary>The number that says which: <see cref="HarpoonerDoes"/>.</summary>
    internal const string Which = "harpoonDoes";
    /// <summary>Seconds after the shot the hands are quiet on the grips again; and the crank and the kick, and aiming, come in over so many.</summary>
    internal const double KicksFor = 0.6;
    private const float Once = 0.06f, Calm = 0.2f;
    /// <summary>The number is there at once; how steep it is glides a little, for the other screens get it in steps.</summary>
    private const double AtOnce = -1, Glides = 0.1;
    /// <summary>Degrees up. Each has a clip of aiming and one of the kick.</summary>
    internal static readonly IReadOnlyList<int> Heights = [-15, 0, 15, 30, 45, 60, 75, 90];

    private static readonly (string Name, string State)[] s_states = [(HarpoonPlay.Cranks, "hwind"), (HarpoonPlay.Aims, "haim")];
    internal static IEnumerable<string> All => s_states.Select(static s => s.Name);
    /// <summary>The state of one of them; null: none of these.</summary>
    internal static string? StateOf(string name) => s_states.FirstOrDefault(s => s.Name == name).State;
    /// <summary>Played once, on the server's clock.</summary>
    internal static bool IsTimed(string name) => name == HarpoonPlay.Cranks;
    internal static string Of(HarpoonerDoes does) => does == HarpoonerDoes.Aims ? HarpoonPlay.Aims : HarpoonPlay.Cranks;

    /// <summary>What they do at it, and for how long already.</summary>
    /// <param name="shot">Seconds since they shot.</param>
    internal static (HarpoonerDoes Does, double For) At(HuntThrower thrower, double shot)
    {
        var cranks = thrower.Does == ThrowerDoes.Winds ? thrower.In : thrower.Does == ThrowerDoes.Rewinds ? thrower.In - HarpoonPlay.WoundIn : -1;
        return cranks >= 0 ? (HarpoonerDoes.Cranks, cranks) : shot < KicksFor ? (HarpoonerDoes.Kicks, shot) : (HarpoonerDoes.Aims, 0);
    }

    /// <summary>What the graph is told of it. Aiming says what was there before it.</summary>
    internal static float Number(HarpoonerDoes does, HarpoonerDoes? before) => (float)(does == HarpoonerDoes.Aims ? before is HarpoonerDoes.Cranks ? HarpoonerDoes.Cranks : HarpoonerDoes.Kicks : does);

    internal static PlayerAnimPose Pose(string name)
    {
        var (timed, crank) = (IsTimed(name), Number(HarpoonerDoes.Cranks));
        var blend = new PlayerAnimBlend { Input = Which, Smoothing = AtOnce };
        blend.Nested[Number(HarpoonerDoes.Kicks)] = Steep(timed ? "harpoon_kicks" : name);
        if (timed) blend.Clips[crank] = SaddleAim.ClipOf(name);
        else blend.Nested[crank] = Steep(name);
        return new(StateOf(name)!) { BlendIn = timed ? Once : Calm, Loop = !timed, Timed = timed, Blend = blend };

        static string Number(HarpoonerDoes does) => ((int)does).ToString(CultureInfo.InvariantCulture);
        static PlayerAnimBlend Steep(string of) => new()
        {
            Input = HarpoonPlay.Tilt, Smoothing = Glides,
            Clips = Heights.ToDictionary(static up => up.ToString(CultureInfo.InvariantCulture), up => SaddleAim.ClipOf(up < 0 ? $"{of}_low{-up}" : $"{of}_{up}")),
        };
    }

    internal static void Define(BootContext boot, Logger log)
    {
        try { Stage(boot, log); }
        catch (Exception e) when (e is MissingMethodException or TypeLoadException) { log.Info("This Kiln knows no poses with numbers, so whoever stands at a harpoon stands there as they are."); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Stage(BootContext boot, Logger log)
    {
        foreach (var name in All)
        {
            var result = PlayerAnimStates.DefinePlayerPose(boot, Pose(name));
            if (result.Status != PlayerAnimStateStatus.Pending && !result.Ok) log.Warn($"The pose '{name}' at a harpoon could not be staged: {result.Reason}");
        }
    }
}
