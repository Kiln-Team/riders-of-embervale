// SPDX-License-Identifier: MIT
using System.Diagnostics;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// The harpoon throwers on a player's own game: what the server says of each goes into its <see cref="ChainPicture"/>, and in every picture the graphs of the thrower, of its chain and of the glow on that take their numbers out of
/// it (<see cref="RiderLeans"/> sees every creature that is drawn), and whoever stands there is put where the thrower has them. Any thread.
/// </summary>
internal static class HarpoonsSeen
{
    private const int Kinds = 3;
    /// <summary>Seconds of her way that a picture of her may be old and still be reckoned on.</summary>
    private const double Old = 0.05;

    private static readonly ChainPicture[] s_all = [new(OnHer), new(OnHer)];
    /// <summary>Thrower, chain and glow of the one, then of the other. 0: none.</summary>
    private static readonly uint[] s_ids = new uint[2 * Kinds];
    private static volatile bool s_any;
    /// <summary>For whoever writes them: the server's words come on the main thread, that all are asleep is found out in the round of this screen, and a world may end on any other.</summary>
    private static readonly Lock s_writes = new();
    private static readonly Lazy<(uint Turn, uint Tilt, uint Long, uint Slack, uint Coil, uint Heat)> s_names = new(static () =>
        (Id(HarpoonPlay.Turn), Id(HarpoonPlay.Tilt), Id(HarpoonPlay.Long), Id(HarpoonPlay.Slack), Id(HarpoonPlay.Coil), Id(HarpoonPlay.Heat)));
    private static uint Id(string name) => ActorAnimations.GraphInputId($"{HorseKinds.ModId}:{name}");

    internal static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>There is one on this player's game that isn't asleep.</summary>
    internal static bool Any => s_any;
    internal static IReadOnlyList<ChainPicture> All => s_all;

    internal static void Hear(HarpoonView view)
    {
        if (view.Index >= s_all.Length) return;
        uint[] ids = view.Over ? [0, 0, 0] : [view.Top.Value, view.Chain.Value, view.Glow.Value];
        lock (s_writes)
        {
            s_all[view.Index].Hears(view, Now);
            for (var i = 0; i < Kinds; i++) Volatile.Write(ref s_ids[view.Index * Kinds + i], ids[i]);
            s_any = s_all.Any(static one => one.Now(Now) is not null);
        }
    }

    /// <summary>Another server, or none.</summary>
    internal static void Forgets()
    {
        lock (s_writes)
        {
            s_any = false;
            Volatile.Write(ref s_fastened, double.NegativeInfinity);
            Array.Clear(s_ids);
            foreach (var one in s_all) one.Forgets();
        }
    }

    /// <summary>In the round of this screen.</summary>
    internal static void Step()
    {
        if (!s_any) return;
        lock (s_writes)
            if (s_all.All(static one => one.Now(Now) is null)) Forgets();
    }

    /// <summary>The thrower this player stands at. Null: none.</summary>
    internal static ChainPicture? Own => s_any ? s_all.FirstOrDefault(static one => one.Now(Now) is { Taken: true, Own: true }) : null;

    private static int Of(uint body)
    {
        if (!s_any || body == 0) return -1;
        for (var i = 0; i < s_ids.Length; i++)
            if (Volatile.Read(ref s_ids[i]) == body) return i;
        return -1;
    }

    private static double s_fastened = double.NegativeInfinity;
    /// <summary>This player's own body has just been put where the thrower has it, for the picture that is drawn now (<see cref="RiderLeans"/>).</summary>
    internal static void Fastened(uint top)
    {
        Volatile.Write(ref s_top, top);
        Volatile.Write(ref s_fastened, Now);
    }
    private static uint s_top;
    /// <summary>It is there in every picture: a view that hangs on it is over their shoulder. Before that it would be wherever they happen to stand.</summary>
    internal static bool IsFastened(EntityId top) => Now - Volatile.Read(ref s_fastened) < Stays && Volatile.Read(ref s_top) == top.Value;
    private const double Stays = 0.25;

    /// <summary>The way this player looks in the picture that is on their screen. Null: nobody can tell.</summary>
    internal static Func<Vector3?>? Eyes { get; set; }

    /// <summary>It is one of these: <see cref="Goes"/> has numbers for it.</summary>
    internal static bool Has(EntityId body) => Of(body.Value) >= 0;

    /// <summary>Just before its graph takes them, in every picture. The game's own threads, one creature at a time.</summary>
    internal static void Goes(EntityId body, ref GraphNumbers numbers)
    {
        if (Of(body.Value) is not (>= 0 and var which) || s_all[which / Kinds].Drawn(Now, Eyes) is not { } drawn) return;
        var (names, aims) = (s_names.Value, which % Kinds == 0);
        numbers.Set(names.Turn, aims ? drawn.Aims.Turn : drawn.Lies.Turn);
        numbers.Set(names.Tilt, aims ? drawn.Aims.Tilt : drawn.Lies.Tilt);
        if (aims)
        {
            numbers.Set(names.Coil, drawn.Coil);
            return;
        }
        numbers.Set(names.Long, drawn.Long);
        // There it is a share of its length.
        numbers.Set(names.Slack, drawn.Slack * ChainNumbers.HangsMost);
        if (which % Kinds == 2) numbers.Set(names.Heat, drawn.Heat);
    }

    /// <summary>Where somebody who hangs on that body stands, and how they are turned, in its axes. Null: it is no thrower.</summary>
    internal static (Vector3 At, Quaternion Turn)? Stands(uint on) => Of(on) is >= 0 and var which && which % Kinds == 0 ? s_all[which / Kinds].Stands(Now, Eyes) : null;

    /// <summary>Where this screen draws that place on her skin just now. The picture it comes from is a few milliseconds old, and she is fast.</summary>
    private static WorldPosition? OnHer(EntityId dragon, int sits)
    {
        try
        {
            var hold = ChainHold.All[sits];
            if (Vfx.ScreenSlotOf(dragon, Enum.Parse<Slot>(hold.Slot), out _, hold.OnHer) is not { } drawn) return null;
            var on = drawn.Velocity * (float)Math.Clamp(drawn.Age.TotalSeconds, 0, Old);
            return new(drawn.Position.X + on.X, drawn.Position.Y + on.Y, drawn.Position.Z + on.Z);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return null; }
    }

    /// <summary>The point she turns about on this screen, how she is turned and how fast she goes. Null: it doesn't draw her.</summary>
    internal static (WorldPosition At, Quaternion Turn, Vector3 Goes)? Her(EntityId dragon)
    {
        try
        {
            if (Vfx.ScreenSlotOf(dragon, Slot.Root, out _) is not { } drawn) return null;
            var up = Vector3.Transform(DragonNumbers.Turns, drawn.Rotation) + drawn.Velocity * (float)Math.Clamp(drawn.Age.TotalSeconds, 0, Old);
            return (new(drawn.Position.X + up.X, drawn.Position.Y + up.Y, drawn.Position.Z + up.Z), drawn.Rotation, drawn.Velocity);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException) { return null; }
    }

    /// <summary>The same, from the place a thrower turns about.</summary>
    internal static (Vector3 At, Quaternion Turn, Vector3 Goes)? Her(in HarpoonView view) =>
        Her(view.Dragon) is { } her ? (new((float)(her.At.X - view.Pivot.X), (float)(her.At.Y - view.Pivot.Y), (float)(her.At.Z - view.Pivot.Z)), her.Turn, her.Goes) : null;

    /// <summary>Where on this screen a bolt that is shot now would hold her. Null: nowhere.</summary>
    internal static WorldPosition? Glint(in HarpoonView view, Vector3 looks) =>
        view.Does == ThrowerDoes.Loaded && Her(view) is { } her && ChainPicture.Would(looks, her.At, her.Turn, her.Goes) is >= 0 and var sits ? OnHer(view.Dragon, sits) : null;

    /// <summary>
    /// The view of whoever stands at a thrower, the same as long as they do: a place over the right shoulder of their own body, which goes round with the thrower in every picture, and turned by nothing but their own mouse. So nothing
    /// has to be asked for while they aim. That matters: Kiln begins the way into a view anew with every request, and one that was asked for again and again as they turned crawled after their mouse and was never there.
    /// </summary>
    internal static readonly CameraOverride Sees = new(
        Profile: new CameraProfile(EntityId.None, ChainNumbers.SeesFrom, ChainNumbers.SeesAt - ChainNumbers.Stands + Vector3.UnitY * ChainNumbers.PivotHigh, 0, CameraRotationMode.FreeOrbit, Collision: CameraCollisionPolicy.Closer)
        {
            Closer = new() { LeastMetres = ChainNumbers.SeesLeast },
        },
        Lens: new CameraLens(ChainNumbers.SeesOpen), Duration: TimeSpan.FromSeconds(ChainNumbers.StandsMost + 15), Priority: 10, InputPolicy: CameraInputPolicy.VisualOnly,
        Blend: new CameraBlend(TimeSpan.FromSeconds(ChainNumbers.SeesIn), TimeSpan.FromSeconds(ChainNumbers.SeesOut)));
}
