// SPDX-License-Identifier: MIT
// Kiln calls the mod on more threads than the server's: with a player's keys, their picture, their sounds, their messages. What may be asked there Kiln says at each of its members, and here nobody noticed
// when something else was asked (KeysAloneTests). So this goes through the mod's own compiled code, from every such place to every call into Kiln that it can lead to.
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class ThreadsTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
    private static readonly Assembly Ours = typeof(WarHorseMod).Assembly;

    /// <summary>Who runs there: a step of a player's game, the drawing of their picture, the game's own call as it starts a sound, one of its programs, a task of Kiln's, the round of their screen beside
    /// the game (a task, too, but one that asks nothing of the server's world), or a thread of the mod's own.</summary>
    private enum On { TheirGame, TheirPicture, InASound, InAProgram, ATask, TheRound, OurOwn }

    /// <summary>Every place where Kiln or the mod itself calls the mod's code off the server's tick: a type, and its methods. "x~" stands for all that is written inside x and handed on.</summary>
    private static readonly Dictionary<string, (On On, (string Type, string[] Methods)[] Starts)> Places = new()
    {
        ["keys"] = (On.TheirGame, [("KitClient", ["OnSample", ".ctor~", "LearnKeys~"]), ("StableWindow", ["Toggle"]), ("MountMovePanel", ["Press"])]),
        ["step"] = (On.TheirGame,
        [
            ("KitClient", ["OnTick", "Attach~"]), ("WarHorseMod", ["Shows", "LeavesWorld"]), ("DragonShows", ["OnStep", "Parts", "Parts~", "Attach~"]),
        ]),
        // Whatever ends there can be ended by the game's main thread as well, and by the server's: Kiln has to allow it to all of them.
        ["round"] = (On.TheRound,
        [
            ("WarHorseMod", ["Round", "Round~", "EndsShown", "EndsShown~"]), ("DragonShows", ["Shown", "Shown~", "LeftShown", "EndShown"]), ("RidersMusic", ["Played", "Plays", "Falters"]),
        ]),
        ["picture"] = (On.TheirPicture,
        [
            ("FilmBars", ["Draw"]), ("OwnDragonPanel", ["Draw", "Sample", "Attach~"]), ("DragonBossPanel", ["Draw", "Attach~"]), ("StableWindow", ["Draw", "OnGameScreen"]),
            ("HuntDownPanel", ["Draw", "Attach~"]), ("DragonRidePanel", ["Draw", "Sample", "Attach~"]), ("ChargePanel", ["Draw", "Sample"]), ("HorseHudPanel", ["Draw", "DrawSample"]),
            ("MountMovePanel", ["Draw", "OnGameScreen"]), ("WildHudPanel", ["Draw", "Sample", "Attach~"]), ("TrapHandPanel", ["Draw"]), ("KitClient", ["OnTips~"]),
        ]),
        ["sounds"] = (On.InASound, [("LiveEars", ["Listen~"]), ("LiveBeats", ["Begin~"]), ("ArmorEars", ["Heard"]), ("TackSounds", ["Heard"]), ("AirFlyer", ["Hushes"]), ("MountInTheAir", ["Hushes"]), ("LiveTunes", ["Listens~"])]),
        ["programs"] = (On.InAProgram,
        [
            ("HorseSplash", ["Sit", "Before"]), ("RiderReach", ["Hangs", "Leads", "GivesBack"]), ("LivePromptReach", ["Puts"]), ("SaddleAim", ["Show", "Free", "Lift"]), ("AirRush", ["See"]),
            ("HorseTurns", ["After"]), ("RiderGlides", ["Before", "After"]), ("StormWinds", ["Steps", "Adds", "TakesOut"]), ("RiderLeans", ["See", "Before", "After"]),
            ("HorseSprings", ["See", "Feel", "Draw"]), ("PromptPlaces", ["Place"]),
        ]),
        ["messages"] = (On.TheirGame,
        [
            ("KitClient", ["OnView", "OnTips", "OnHorse", "OnWild", "OnRide", "OnBoss", "OnDown", "OnOwnDragon", "OnTrap", "OnMoveWait", "OnCharge"]), ("DragonShows", ["Hear", "Left"]),
            ("SaddleAim", ["Attach~"]), ("StormWinds", ["Attach~", "Left"]), ("WatersUnder", ["Hear"]), ("RiderWays", ["Attach~"]), ("LivePromptReach", ["Attach~", "Left"]),
            ("RidersMusic", ["Attach~", "Left"]),
        ]),
        ["task"] = (On.ATask, [("MoveKeys", ["Looks"]), ("LiveStick", ["*"]), ("WishedStick", ["*"]), ("PropSearch", ["Goes"]), ("OverEntities", ["*"]), ("CrowdSearch", ["Goes"]), ("LandLists", ["Goes"]), ("OverCreatures", ["*"])]),
        ["warm-up"] = (On.OurOwn, [("WarmUp", ["Run"])]),
    };

    /// <summary>What may be asked there although Kiln's mark says "the server's tick": a view of this player's own belongs to the thread of their game (Camera.SetLocal: "Client.Tick, Client.Post").</summary>
    private static readonly string[] OfTheirOwn = ["Camera.SetLocal", "Camera.Update", "Camera.Kick", "Camera.End"];

    /// <summary>
    /// Kiln's calls without a mark, each looked up in its source (0.2.0-dev.33.36) and right wherever the mod asks for it off the tick: any thread, or any thread of a player's game for what is only theirs.
    /// The ground's height is that, too, for the player's own world, and nobody asks for the server's here. Whoever adds one here looks it up first.
    /// </summary>
    private static readonly HashSet<string> LookedUp =
    [
        "BlockIds.Derive", "Game.get_Language", "GameTypes.Find", "Hud.Remove", "Hud.Show", "KeyBindings.HintKey", "KeyBindings.Register", "PlayerStates.Read", "PlayerStates.get_Available", "Queries.GroundHeight",
        "Render.get_CameraAvailable", "ScreenEffects.Play", "ScreenEffects.PlayFor", "ScreenEffects.SetStrength", "ScreenEffects.Stop", "ScreenEffects.get_Available", "Sound.Play2D", "Sound.PlayAt", "Sound.PlayLoopOn",
        "Sound.PlayOn", "Sound.Stop", "Sound.get_Available", "Ui.LoadImage", "Vfx.Move", "Vfx.PlayAt", "Vfx.PlayOn", "Vfx.Preload", "Vfx.Set", "Vfx.Stop", "Vfx.get_Available", "Vfx.get_MoveAvailable",
        "WorldConcurrent.get_IsAvailable",
    ];

    public static TheoryData<string> Names() => [.. Places.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public void NothingAsksKilnForWhatItRefusesThere(string place)
    {
        var (on, starts) = Places[place];
        List<MethodBase> first = [];
        foreach (var (type, methods) in starts)
            foreach (var method in methods)
            {
                var found = Named(type, method).ToArray();
                Assert.True(found.Length > 0, $"{type}.{method} isn't there any more: the list above has to say what runs there now.");
                first.AddRange(found);
            }
        var refused = Refused(on, first);
        Assert.True(refused.Length == 0, string.Join("\n", refused));
    }

    /// <summary>The fault itself: the stick, read where a player's keys are handled. And in a task it is right.</summary>
    [Fact]
    public void TheStickReadWithAPlayersKeysIsFound()
    {
        var reads = Named("LiveStick", "Read").ToArray();
        Assert.Contains(Refused(On.TheirGame, reads), one => one.StartsWith("task: WorldConcurrent.Open", StringComparison.Ordinal));
        Assert.Empty(Refused(On.ATask, reads));
    }

    /// <summary>Every call that Kiln refuses there, or of which nobody has looked up whether it does, with the way that leads to it.</summary>
    private static string[] Refused(On on, IReadOnlyList<MethodBase> first)
    {
        // The landing that is flown for practice while the mod loads is over land that is made up: these stand behind the same interfaces in the game.
        Walk walk = new(first, on == On.OurOwn ? ["OwnRide", "LiveSolids", "HuntLook", "LiveOwnTrees"] : []);
        return [.. walk.Asked.Where(a => !May(on, Mark(a.Key), a.Key)).Select(a => $"{Mark(a.Key)}: {Name(a.Key)} < {Way(walk, a.Value)}").Order()];
    }

    private static bool May(On on, string mark, MethodBase to) => mark switch
    {
        "any" => true,
        "render" => on == On.TheirPicture,
        "their game" => on is On.TheirGame or On.TheirPicture,
        "task" => on == On.ATask,
        "TICK" => on == On.TheirGame && OfTheirOwn.Contains(Name(to)),
        // What belongs to a thing one holds already, or is a plain value, isn't asked of the game.
        "-" => !Static(to) || LookedUp.Contains(Name(to)),
        _ => false,
    };

    private static bool Static(MethodBase m) => m is { IsStatic: true, DeclaringType: { IsAbstract: true, IsSealed: true } };

    private static string Way(Walk walk, MethodBase from)
    {
        List<string> way = [];
        for (var at = from; at is not null && way.Count < 8; at = walk.Seen.GetValueOrDefault(at)) way.Add(Name(at));
        return string.Join(" < ", way);
    }

    private static string Name(MethodBase m) => $"{m.DeclaringType?.Name}.{m.Name}".Replace("<>c__DisplayClass", "c", StringComparison.Ordinal);

    private static IEnumerable<MethodBase> Named(string type, string method)
    {
        var inside = method.EndsWith('~');
        var name = inside ? method[..^1] : method;
        foreach (var t in Ours.GetTypes().Where(t => t.Name == type))
            if (!inside)
            {
                foreach (var m in Walk.All(t).Where(m => name == "*" || m.Name == name)) yield return m;
            }
            else
                foreach (var m in t.GetNestedTypes(Any).Append(t).SelectMany(Walk.All).Where(m => m.Name.StartsWith(name == "*" ? "<" : $"<{name}>", StringComparison.Ordinal) && !m.IsConstructor)) yield return m;
    }

    /// <summary>What Kiln has written at a member of its own: on which thread it may be asked.</summary>
    private static string Mark(MethodBase m)
    {
        if (m.DeclaringType?.Name == "WorldConcurrent" && m.Name is not ("get_IsAvailable" or "IsPresent" or "CanWrite" or "OrOnTick")) return "task";
        var name = m.Name;
        List<MemberInfo> places = [m];
        if (m.IsSpecialName && m.DeclaringType is { } type)
        {
            places.AddRange(type.GetProperties(Any).Where(p => p.GetMethod?.Name == name || p.SetMethod?.Name == name));
            places.AddRange(type.GetEvents(Any).Where(e => e.AddMethod?.Name == name || e.RemoveMethod?.Name == name));
        }
        for (var t = m.DeclaringType; t is not null; t = t.DeclaringType) places.Add(t);
        foreach (var place in places)
            foreach (var mark in place.GetCustomAttributesData().Select(a => a.AttributeType.Name))
                switch (mark)
                {
                    case "AnyThreadAttribute": return "any";
                    case "TickThreadOnlyAttribute": return "TICK";
                    case "ClientMainThreadAttribute": return "their game";
                    case "RenderThreadAttribute": return "render";
                    case "BootThreadOnlyAttribute" or "RegistryThreadOnlyAttribute": return "BOOT";
                    case "WorkerThreadAttribute": return "worker";
                }
        return "-";
    }

    /// <summary>All methods of the mod that these lead to, and all of Kiln's that are called on the way.</summary>
    private sealed class Walk
    {
        private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => c.Value);
        private static readonly Type[] Types = Ours.GetTypes();

        /// <summary>Each method, and the one that led to it first.</summary>
        internal readonly Dictionary<MethodBase, MethodBase?> Seen = [];
        internal readonly Dictionary<MethodBase, MethodBase> Asked = [];
        private readonly Queue<MethodBase> _next = [];

        /// <summary>Who only stands in for the same thing elsewhere, and is not what is used here.</summary>
        private readonly string[] _never;

        internal Walk(IEnumerable<MethodBase> first, string[] never)
        {
            _never = never;
            foreach (var m in first) Goes(m, null);
            while (_next.TryDequeue(out var m)) Reads(m);
        }

        internal static IEnumerable<MethodBase> All(Type t) => t.GetMethods(Any).Concat<MethodBase>(t.GetConstructors(Any).Where(c => !c.IsStatic));

        private static MethodBase Plain(MethodBase m)
        {
            if (m.DeclaringType is { IsGenericType: true, IsGenericTypeDefinition: false } t) m = MethodBase.GetMethodFromHandle(m.MethodHandle, t.GetGenericTypeDefinition().TypeHandle)!;
            return m is MethodInfo { IsGenericMethod: true, IsGenericMethodDefinition: false } g ? g.GetGenericMethodDefinition() : m;
        }

        private void Goes(MethodBase to, MethodBase? from)
        {
            to = Plain(to);
            if (to.DeclaringType?.Assembly != Ours)
            {
                if (to.DeclaringType?.Assembly.GetName().Name?.StartsWith("Kiln", StringComparison.Ordinal) == true && from is not null) Asked.TryAdd(to, from);
                return;
            }
            for (var t = to.DeclaringType; t is not null; t = t.DeclaringType)
                if (_never.Contains(t.Name)) return;
            if (!Seen.TryAdd(to, from)) return;
            _next.Enqueue(to);
            if (to is not MethodInfo { IsVirtual: true } open) return;
            foreach (var t in Types)
                if (open.DeclaringType!.IsInterface)
                {
                    if (t is { IsInterface: false, IsGenericTypeDefinition: false } && !open.DeclaringType.IsGenericTypeDefinition && open.DeclaringType.IsAssignableFrom(t))
                    {
                        var map = t.GetInterfaceMap(open.DeclaringType);
                        var at = Array.IndexOf(map.InterfaceMethods, open);
                        if (at >= 0 && map.TargetMethods[at] is { } does) Goes(does, from);
                    }
                }
                else if (t != open.DeclaringType && t.IsSubclassOf(open.DeclaringType))
                    foreach (var over in t.GetMethods(Any).Where(m => m.IsVirtual && m.GetBaseDefinition() == open.GetBaseDefinition())) Goes(over, from);
        }

        /// <summary>Whoever is given a piece of code runs it on a thread of its own choice; those are places of their own in the list above.</summary>
        private static bool Elsewhere(MethodBase to) => (to.DeclaringType?.Name, to.Name) is ("KilnTasks" or "ModTasks", _) or ("Client", "Post") or (_, "Register") || to.DeclaringType == typeof(Thread);

        private void Reads(MethodBase m)
        {
            if (m.GetCustomAttribute<StateMachineAttribute>()?.StateMachineType is { } steps)
                foreach (var step in steps.GetMethods(Any)) Goes(step, m);
            if (m.GetMethodBody()?.GetILAsByteArray() is not { } il) return;
            var ofType = m.DeclaringType is { IsGenericType: true } t ? t.GetGenericArguments() : null;
            var ofMethod = m is MethodInfo { IsGenericMethod: true } ? m.GetGenericArguments() : null;
            List<MethodBase> handed = [];
            for (var i = 0; i < il.Length;)
            {
                short value = il[i++];
                if (value == 0xFE) value = unchecked((short)(0xFE00 | il[i++]));
                var code = Codes[value];
                var at = i;
                i += code.OperandType switch
                {
                    OperandType.InlineNone => 0,
                    OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                    OperandType.InlineVar => 2,
                    OperandType.InlineI8 or OperandType.InlineR => 8,
                    OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, i),
                    _ => 4,
                };
                if (code.OperandType != OperandType.InlineMethod) continue;
                MethodBase to;
                try { to = m.Module.ResolveMethod(BitConverter.ToInt32(il, at), ofType, ofMethod)!; }
                catch (Exception e) when (e is ArgumentException or MissingMemberException or TypeLoadException) { continue; }
                if (code == OpCodes.Ldftn || code == OpCodes.Ldvirtftn) { handed.Add(to); continue; }
                if (typeof(Delegate).IsAssignableFrom(to.DeclaringType) && to.IsConstructor) continue;
                if (to.GetParameters().Any(p => typeof(Delegate).IsAssignableFrom(p.ParameterType)))
                {
                    if (!Elsewhere(to))
                        foreach (var one in handed) Goes(one, m);
                    handed.Clear();
                }
                Goes(to, m);
            }
            // Kept in a field, or handed on in a list: nobody knows who runs it, so it counts as run here.
            foreach (var one in handed) Goes(one, m);
        }
    }
}
