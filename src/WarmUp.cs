// SPDX-License-Identifier: MIT
using System.Reflection;
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>
/// .NET compiles a method when it runs for the first time. The first rider to get on needs hundreds of them at once, ours and Kiln's, and the
/// server stood still for that step. This has them compiled beforehand, when the mod loads, on a thread of its own that takes only the time
/// nobody else wants.
/// </summary>
internal static class WarmUp
{
    /// <summary>What of Kiln getting on and off goes through: the assemblies of these, and in them the types whose names begin like this. A name
    /// Kiln has no longer is only work not done beforehand.</summary>
    private static readonly Type[] Kilns = [typeof(Queries), typeof(Attachments), typeof(RideSeats), typeof(WorldConcurrent), typeof(Systems), typeof(CreatureControl), typeof(PlayerActionHold), typeof(ActorAnimations), typeof(Offers),
        typeof(CreatureGaitDriver), typeof(CameraProfile), typeof(TickInfo), typeof(Spawn), typeof(Kiln.Creatures), typeof(Combat), typeof(Vfx), typeof(Sound)];
    private static readonly string[] Names =
    [
        "Queries", "BodyPlacement", "Attachment", "Ride", "AdmittedRider", "PlayerInput", "PlayerAction", "PlayerAnim", "PlayerStates", "PlayerSnapshot", "Player.", "CreatureControl", "ControlBody", "ControlLease",
        "Ground", "CreatureGait", "Locomotion", "ActorAnimations", "Offer", "WrapOptions", "ProgramWrap", "ManagedStage", "Systems", "SystemInfo", "FirstSlice",
        "WorldConcurrent", "Concurrent", "SpeedGait", "GaitProfile", "BodyFraming", "Camera", "WrapWrites", "WrapResult", "Animation", "EventSubscription", "TickEvents", "Interact",
        // What the first dragon of a server needs.
        "Spawn", "Creature", "Combat", "Damage", "Vfx", "Sound",
    ];
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private static Thread? _thread;
    private static volatile bool _stop;

    internal static void Begin(Logger log)
    {
        _stop = false;
        // The clips' tables are made when somebody asks for the first of them: with everything .NET needs for that, that was the longest part of the first ride.
        RuntimeHelpers.RunClassConstructor(typeof(HorseClips).TypeHandle);
        _thread = new Thread(() => Run(log)) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "War Horse: warm-up" };
        _thread.Start();
    }

    /// <summary>The mod goes: nothing of it may still run.</summary>
    internal static void End()
    {
        _stop = true;
        _thread?.Join();
        _thread = null;
    }

    private static void Run(Logger log)
    {
        // An exception nobody catches on a thread of our own would end the game.
        try { CompileAll(log); }
        catch (Exception e) when (e is not OutOfMemoryException) { log.Info($"Not everything was compiled beforehand: {e.Message}"); }
    }

    private static void CompileAll(Logger log)
    {
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        var methods = 0;
        // First what a server was seen to need, then what it may need.
        var times = FirstTimes.OfTheGame();
        foreach (var line in FirstTimes.Lines())
            foreach (var method in times.Methods(line)) methods += Compile(method, OfType(method.DeclaringType!)) ? 1 : 0;
        var kilns = Kilns.Select(k => k.Assembly).Distinct().SelectMany(TypesOf).Where(t => t.FullName is { } name && name.StartsWith("Kiln.", StringComparison.Ordinal)
            && Names.Any(n => string.Compare(name, 5, n, 0, n.Length, StringComparison.Ordinal) == 0));
        // Collections of a type of ours are code of their own.
        HashSet<Type> collections = [];
        foreach (var type in kilns.Concat(TypesOf(typeof(WarmUp).Assembly)))
        {
            if (type.ContainsGenericParameters || type.IsInterface) continue;
            methods += Compile(type, collections);
        }
        foreach (var type in collections) methods += Compile(type, null);
        Walk();
        if (!_stop) log.Info(FormattableString.Invariant($"Compiled beforehand: {methods} methods in {System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds:0} ms"));
    }

    private static Type[] TypesOf(Assembly assembly)
    {
        try { return assembly.GetTypes(); }
        catch (ReflectionTypeLoadException e) { return [.. e.Types.OfType<Type>()]; }
    }

    internal static int Compile(Type type, HashSet<Type>? collections)
    {
        var methods = 0;
        RuntimeTypeHandle[]? of;
        MethodBase[] all;
        try
        {
            of = OfType(type);
            if (collections is not null)
                foreach (var field in type.GetFields(All)) Note(field.FieldType);
            all = [.. type.GetMethods(All), .. type.GetConstructors(All)];
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return 0; }        // it names something that isn't there
        foreach (var method in all)
        {
            if (_stop) return methods;
            if (method.IsAbstract || method.IsGenericMethodDefinition) continue;
            if (collections is not null)
                try { foreach (var local in method.GetMethodBody()?.LocalVariables ?? []) Note(local.LocalType); }
                catch (Exception e) when (e is not OutOfMemoryException) { }
            if (Compile(method, of)) methods++;
        }
        return methods;

        void Note(Type seen)
        {
            if (seen is { IsGenericType: true, ContainsGenericParameters: false, IsInterface: false } && seen.Namespace?.StartsWith("System", StringComparison.Ordinal) == true && seen.GetGenericArguments().Any(a => a.IsValueType))
                collections!.Add(seen);
        }
    }

    private static RuntimeTypeHandle[]? OfType(Type type) => type.IsGenericType ? [.. type.GetGenericArguments().Select(a => a.TypeHandle)] : null;

    /// <summary>False when it can't be: then it is compiled when it is needed, as ever.</summary>
    private static bool Compile(MethodBase method, RuntimeTypeHandle[]? of)
    {
        if (_stop) return false;
        try
        {
            // PrepareMethod passes over one that can be overridden or belongs to an interface, as long as nobody has asked for its address.
            if (method.IsVirtual) _ = method.MethodHandle.GetFunctionPointer();
            RuntimeHelpers.PrepareMethod(method.MethodHandle, of);
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return false; }
    }

    /// <summary>Every kind of way once, with nobody on it: that also compiles what no list of methods names.</summary>
    private static void Walk()
    {
        // The tables of the dragon's flight are read with the first of them.
        RuntimeHelpers.RunClassConstructor(typeof(DragonTables).TypeHandle);
        var mount = Mounts.Default;
        IPlaceWay?[] ways =
        [
            ClimbWay.Plan(mount, MountSide.Left, new(-3, 0, 2), System.Numerics.Quaternion.Identity, 0), ClimbWay.Plan(mount, MountSide.Right, new(-1, 0, -3), System.Numerics.Quaternion.Identity, 0),
            new DownWay(mount, MountSide.Left, 0, 0, mount.Times.StandsAfter(MountSide.Left)), new BehindWay(mount, 0, (float)mount.Times.BehindZ),
            new HurryWay(mount, new(new(-1, 0, 0), System.Numerics.Quaternion.Identity)),
        ];
        foreach (var way in ways)
        {
            if (way is null || way.Note.Way() is not { } same) continue;
            var glide = new Glide(same);
            for (var t = 0.0; t < way.Seconds && !_stop; t += 0.1) glide.Frame(way.At(t), t);
        }
        // Again and again: what runs often is compiled a second time, a moment later and in part right where it runs.
        for (var i = 0; i < 12 && !_stop; i++)
        {
            OwnWarmUp.Fly(static () => _stop);
            Thread.Sleep(150);
        }
    }
}
