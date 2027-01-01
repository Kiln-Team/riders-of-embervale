// SPDX-License-Identifier: MIT
// The mod on Kiln's offline server: it loads, makes its two config files, and the commands answer a player, the console and somebody
// who is not an admin. The horn's block does not compile there (the offline server cannot register item resources), so
// KitTextsTests reads the block file instead and `kiln lint` checks it.
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The mod as its build lays it out, put together from the test output (the DLL, its kiln.mod.json and its data). It is nearly a gigabyte, so all tests of a class share one:
/// whoever wants to change a file in it makes a copy of that for itself. A server's own files, its settings among them, are elsewhere (<see cref="KilnHarness.ConfigDirectory"/>).</summary>
public sealed class BuiltMod : IDisposable
{
    public string Folder { get; } = Directory.CreateTempSubdirectory("warhorse-kit-").FullName;

    public BuiltMod()
    {
        var built = AppContext.BaseDirectory;
        File.Copy(Path.Combine(built, "WarHorse.dll"), Path.Combine(Folder, "WarHorse.dll"));
        // The offline server is the Kiln this was built with, and what a player needs may be a newer one (AssetAndProjectTests): it would take the mod for one it is too old for.
        var manifest = JsonNode.Parse(File.ReadAllText(Path.Combine(built, "WarHorse.kiln.mod.json")))!;
        manifest["dependencies"]!["kiln"] = $">={((string)manifest["kilnBuild"]!["version"]!).Split('+')[0]}";
        File.WriteAllText(Path.Combine(Folder, "kiln.mod.json"), manifest.ToJsonString());
        var data = Path.Combine(built, "WarHorse.mod");
        foreach (var file in Directory.EnumerateFiles(data, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(Folder, Path.GetRelativePath(data, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    public void Dispose() => Directory.Delete(Folder, recursive: true);
}

public sealed class KitModTests(BuiltMod built) : IClassFixture<BuiltMod>
{

    /// <summary>A server start: the boot phase (the rider pose is staged there), then the mod.</summary>
    private ModHandle Start(KilnHarness kiln)
    {
        var boot = kiln.BootPhase.Run(built.Folder);
        Assert.True(boot.Reason is null, boot.Reason);
        var mod = kiln.LoadFolder(built.Folder);
        kiln.Step();
        return mod;
    }

    [Fact]
    public void TheModLoadsAndMakesItsSettingsFiles()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);

        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        var problems = kiln.LogsOf(mod).Where(line => line.Level == LogLevel.Error).Select(line => line.ToString()).ToList();
        Assert.True(problems.Count == 0, string.Join("\n", problems));
        foreach (var file in new[] { "kiln-warhorse-server.json", "kiln-warhorse-client.json" })
            Assert.True(File.Exists(Path.Combine(kiln.ConfigDirectory, file)),
                $"{file} missing; there: {string.Join(", ", Directory.EnumerateFiles(kiln.ConfigDirectory).Select(Path.GetFileName))}");
    }

    /// <summary>A static member of the mod as the server loaded it: its own copy of the DLL, not the one this test is linked to.</summary>
    private static MemberInfo Live(ModHandle mod, string type, string member) =>
        mod.Instance.GetType().Assembly.GetType($"WarHorse.{type}", throwOnError: true)!
            .GetMember(member, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Single();

    [Fact]
    public void TheHorsesEffectsListenWhileTheModIsLoaded()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        Assert.Equal(["Arrived", "Arriving", "BlowLanded", "Crashed", "Downed", "Leaving", "Revived"], MomentsTheEffectsHear(mod));
        Unloads(kiln, mod);
    }

    /// <summary>The mod goes, and Kiln's check finds anything of it that is still held. What only the test kit holds is let go before: the threads beside the game end first, as they do in the mod's own
    /// unloading, so that the kit's workers are free to forget them.</summary>
    private static void Unloads(KilnHarness kiln, ModHandle mod)
    {
        TheThreadsBesideEnd(kiln, mod);
        TheKitsWorkersForgetTheMod(kiln);
        TheKitForgetsTheMod();
        kiln.Unload(mod);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TheThreadsBesideEnd(KilnHarness kiln, ModHandle mod)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var beside = mod.Instance.GetType().Assembly.GetType("WarHorse.Beside", throwOnError: true)!;
        foreach (var name in new[] { "World", "Screen" })
        {
            var one = beside.GetField(name, any)!.GetValue(null)!;
            kiln.As(mod, () => beside.GetMethod("Ends", any)!.Invoke(one, null));
            // The last loop is out when its turn is free again.
            var turn = (SemaphoreSlim)beside.GetField("_turn", any)!.GetValue(one)!;
            Assert.True(SpinWait.SpinUntil(() => turn.CurrentCount == 1, TimeSpan.FromSeconds(10)), $"{name} is still at work");
        }
    }

    /// <summary>Kiln's test kit notes who asked for a service it has no stand-in for, for as long as the tests run. Now and then it takes the
    /// mod for the one who asked (RiderPose, for the poses). Then the kit itself keeps the mod in memory, and its check blames the mod. Only
    /// that list is cleared: whatever War Horse leaves behind anywhere else is still found.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TheKitForgetsTheMod() =>
        (typeof(KilnHarness).Assembly.GetType("Kiln.TestKit.MissCaches")?.GetField("Askers", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as HashSet<Type>)
            ?.RemoveWhere(asked => asked.IsCollectible);

    [Fact]
    public void TheHorsesEffectsFollowTheServersSetting()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var rules = ((PropertyInfo)Live(mod, "Settings", "Rules")).GetValue(null)!;
        var setting = rules.GetType().GetProperty("EffectsAmount")!;
        var amount = (Delegate)((PropertyInfo)Live(mod, "HorseEffects", "Amount")).GetValue(null)!;
        foreach (var choice in new[] { "Full", "Reduced", "Off" })
        {
            setting.SetValue(rules, Enum.Parse(setting.PropertyType, choice));
            Assert.Equal(choice, amount.DynamicInvoke()!.ToString());
        }
    }

    /// <summary>The offline server has no kiln.playeranim and no kiln.types, as a server where Kiln has them off: no poses, no aim, and everything else as ever.</summary>
    [Fact]
    public void WithoutKilnsPlayerStatesARideStillGoesOnAndOff()
    {
        using var kiln = new KilnHarness();
        Assert.False(kiln.Capabilities.Is("anim.player_states"));
        var mod = Start(kiln);
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        var rider = kiln.Players.Join("Ada", position: new WorldPosition(4, 0, 0)).Entity;
        var horse = kiln.Entities.Create(new WorldPosition(4, 0, 0));
        kiln.Step();
        kiln.As(mod, () => ARide(mod, rider, horse, () => kiln.Step(2)));
        kiln.Step(2);

        var said = kiln.LogsOf(mod).Where(line => line.Level is LogLevel.Warn or LogLevel.Error && line.ToString().Contains("for aiming", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.True(said.Count == 1 && said[0].ToString().Contains("no pose for aiming here", StringComparison.Ordinal), string.Join("\n", said));
        // Its own: Kiln's blocks find no game data here and say so in the mod's name.
        Assert.DoesNotContain(kiln.LogsOf(mod), line => line.Level == LogLevel.Error && line.ToString().Contains("[mod:kiln-warhorse]", StringComparison.Ordinal));
        Unloads(kiln, mod);
    }

    // The mod's own view of a ride, over the services as they are here: up, a while in the saddle, an aim as if there were one, and off.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ARide(ModHandle mod, EntityId rider, EntityId horse, Action steps)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type Of(string name) => mod.Instance.GetType().Assembly.GetType($"WarHorse.{name}", throwOnError: true)!;
        object? Aim(string member, params object[] with) => ((MethodInfo)Live(mod, "SaddleAim", member)).Invoke(null, with);
        object Shown(params object?[] names) => Activator.CreateInstance(Of("AimShown"), [.. names, (byte)0])!;
        var host = Activator.CreateInstance(Of("LiveSaddlePresentationHost"), any, null, [mod.Context.Log], null)!;
        var ride = new RideSnapshot(new RideSessionId(1, horse, 7, 100), rider, "kiln-warhorse", RideStatus.Active, RideReason.None);
        var view = Activator.CreateInstance(Of("SaddlePresentation"), any, null, [ride, Of("Mounts").GetProperty("Default", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(null), host, "saddle_up_l1", 1.5, false, false], null)!;
        object? View(string member, params object?[] with) => view.GetType().GetMethod(member, any)!.Invoke(view, with);
        void Rides(string gait) => View("Tick", Activator.CreateInstance(Of("SaddleTick"), 1ul, 0.05), Enum.Parse(Of("HorseGait"), gait),
            Enum.Parse(Of("RiderAct"), "None"), false, gait == "Standing" ? null : Activator.CreateInstance(Of("RideMotion"), 8.0, null, false));

        Rides("Standing");
        View("Move", [null]);
        foreach (var gait in new[] { "Standing", "Canter", "Gallop" }) Rides(gait);
        steps();
        Assert.Equal("None", Aim("ArmsOf", rider)!.ToString());
        Assert.Equal(true, Aim("HasRoom", rider));
        Aim("Tell", rider, Shown("saddle", "saddle_aim_0", "saddle_aim_bow_0_0", null, Enum.Parse(Of("AimArms"), "Wand")));
        steps();
        Aim("Tell", rider, Shown(null, null, null, null, Enum.Parse(Of("AimArms"), "None")));
        View("Move", "saddle_down_l");
        View("GiveCameraBack");
        Rides("Standing");
        View("Stop");
        steps();
    }

    /// <summary>Lab 2: asked in the lab's name, War Horse read the lab's empty notes and had no horse to name.</summary>
    [Fact]
    public void TheLabAsksInWarHorsesName()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var before = WarHorseLab.Reach.Find;
        WarHorseLab.Reach.Find = () => mod.Instance.GetType().Assembly;
        try { Assert.Equal("kiln-warhorse", ((ModEntry)WarHorseLab.Reach.Call(typeof(Mods), "get_Current")!).Id); }
        finally { WarHorseLab.Reach.Find = before; }
        Assert.Null(Mods.Current);
    }

    // On its own: a test that still knows a type of the mod keeps it from unloading.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string[] MomentsTheEffectsHear(ModHandle mod) => mod.Instance.GetType().Assembly.GetType("WarHorse.HorseEvents", throwOnError: true)!
        .GetFields(BindingFlags.Static | BindingFlags.NonPublic)
        .Where(moment => moment.GetValue(null) is Delegate heard && heard.GetInvocationList().Any(l => l.Target?.GetType().Name == "HorseEffectDirector"))
        .Select(moment => moment.Name).Order().ToArray();

    [Fact]
    public void TheHorsesSoundsAreOnWithTheModAndFollowTheServersVolume()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var horse = kiln.Entities.Create(new WorldPosition(4, 0, 0));
        var rules = ((PropertyInfo)Live(mod, "Settings", "Rules")).GetValue(null)!;
        var volume = (Func<float>)((PropertyInfo)Live(mod, "HorseSounds", "Volume")).GetValue(null)!;
        void Set(int percent) => rules.GetType().GetProperty("SoundVolume")!.SetValue(rules, percent);
        Assert.Equal(1f, volume());
        Set(40);
        Assert.Equal(0.4f, volume(), 0.001f);

        var mounted = (MethodInfo)Live(mod, "HorseEvents", "RaiseMounted");
        var moment = Activator.CreateInstance(mounted.GetParameters()[0].ParameterType, horse, EntityId.None, EntityId.None);
        kiln.As(mod, () => mounted.Invoke(null, [moment, mod.Context.Log]));
        Assert.True(Sent(kiln, Mount) == 1, kiln.DumpLogs());
        Set(0);
        kiln.As(mod, () => mounted.Invoke(null, [moment, mod.Context.Log]));
        Assert.Equal(1, Sent(kiln, Mount));
    }

    /// <summary>What a player picks on the settings page counts at once, also where their game draws: that is another thread.</summary>
    [Fact]
    public void AChangedFlightFeelIsThereAtOnceOnAnyThread()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var player = (PropertyInfo)Live(mod, "Settings", "Player");
        string Feel()
        {
            var mine = player.GetValue(null)!;
            return mine.GetType().GetProperty(nameof(PlayerSettings.FlightFeel))!.GetValue(mine)!.ToString()!;
        }
        Assert.Equal(nameof(FlightFeel.Full), Feel());
        foreach (var feel in new[] { nameof(FlightFeel.Calm), nameof(FlightFeel.Off), nameof(FlightFeel.Full) })
        {
            kiln.As(mod, () => Config.All.Single(f => f.ModId == "kiln-warhorse" && f.Kind == ConfigKind.Client).Set("flightFeel", feel));
            Assert.Equal(feel, Feel());
            var there = "";
            var draws = new Thread(() => there = Feel());
            draws.Start();
            draws.Join();
            Assert.Equal(feel, there);
        }
    }

    private static void IgnoreWord<T>(T _) { }

    [Fact]
    public void TurningOffShowRidingTipsReachesTheDragonHudPanel()
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var asm = mod.Instance.GetType().Assembly;
        var wordType = asm.GetType("WarHorse.OwnDragonWord", throwOnError: true)!;
        var says = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(wordType),
            typeof(KitModTests).GetMethod(nameof(IgnoreWord), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(wordType));
        var keys = Activator.CreateInstance(asm.GetType("WarHorse.KeyLearner", throwOnError: true)!, nonPublic: true)!;
        var panelType = asm.GetType("WarHorse.OwnDragonPanel", throwOnError: true)!;
        var panel = Activator.CreateInstance(panelType, any, null, [says, keys, null, null, null], null)!;
        var viewType = asm.GetType("WarHorse.OwnDragonView", throwOnError: true)!;
        var showsType = asm.GetType("WarHorse.OwnDragonShows", throwOnError: true)!;
        var view = Activator.CreateInstance(viewType)!;
        viewType.GetProperty("Phase")!.SetValue(view, Enum.Parse(showsType, "Flies"));
        viewType.GetProperty("Stamina")!.SetValue(view, (byte)255);
        viewType.GetProperty("Learns")!.SetValue(view, true);
        viewType.GetProperty("Charges")!.SetValue(view, true);
        var receive = panelType.GetMethod("Receive", any)!;
        var stepHud = panelType.GetMethod("StepHud", any)!;

        void SetTips(bool on) => kiln.As(mod, () => Config.All.Single(f => f.ModId == "kiln-warhorse" && f.Kind == ConfigKind.Client).Set("showRidingTips", on));
        (double Alpha, double Keys, double Landing, double Charge) Run(double seconds)
        {
            receive.Invoke(panel, [view]);
            object? model = null;
            for (var t = 0.0; t < seconds - 1e-9; t += 0.05) model = stepHud.Invoke(panel, [0.05, false]);
            var mt = model!.GetType();
            return ((double)mt.GetProperty("Alpha", any)!.GetValue(model)!, (double)mt.GetProperty("Keys", any)!.GetValue(model)!,
                (double)mt.GetProperty("Landing", any)!.GetValue(model)!, (double)mt.GetProperty("Charge", any)!.GetValue(model)!);
        }

        SetTips(false);
        Assert.Equal((1.0, 0.0, 0.0, 1.0), Run(4));
        SetTips(true);
        Assert.Equal((1.0, 1.0, 1.0, 1.0), Run(2));
        SetTips(false);
        Assert.Equal((1.0, 0.0, 0.0, 1.0), Run(2));
    }

    [Fact]
    public void AServersBarrelRollChoiceReachesTheDragonHudPanelOnAnyThread()
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var asm = mod.Instance.GetType().Assembly;
        var wordType = asm.GetType("WarHorse.OwnDragonWord", throwOnError: true)!;
        var says = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(wordType),
            typeof(KitModTests).GetMethod(nameof(IgnoreWord), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(wordType));
        var keys = Activator.CreateInstance(asm.GetType("WarHorse.KeyLearner", throwOnError: true)!, nonPublic: true)!;
        var panelType = asm.GetType("WarHorse.OwnDragonPanel", throwOnError: true)!;
        var panel = Activator.CreateInstance(panelType, any, null, [says, keys, null, null, null], null)!;
        var keysShown = panelType.GetMethod("KeysShown", any)!;
        var serverConfig = Config.All.Single(f => f.ModId == "kiln-warhorse" && f.Kind == ConfigKind.Server);

        string[] ReadOnRenderThread()
        {
            string[]? lines = null;
            Exception? error = null;
            var draws = new Thread(() =>
            {
                try
                {
                    var rows = (System.Collections.IEnumerable)keysShown.Invoke(panel, [null])!;
                    lines = [.. rows.Cast<object>().Select(r => (string)r.GetType().GetProperty("Does", any)!.GetValue(r)!)];
                }
                catch (Exception e) { error = e; }
            });
            draws.Start();
            draws.Join();
            Assert.Null(error);
            return lines!;
        }

        var twice = Texts.Get("en", "own-dragon/roll");
        var dodge = Texts.Get("en", "own-dragon/roll-dodge");

        kiln.As(mod, () => serverConfig.Set("riding.barrelRoll", nameof(BarrelRoll.DodgeRoll)));
        var dodgeRows = ReadOnRenderThread();
        Assert.Contains(dodge, dodgeRows);
        Assert.DoesNotContain(twice, dodgeRows);

        kiln.As(mod, () => serverConfig.Set("riding.barrelRoll", nameof(BarrelRoll.Off)));
        var offRows = ReadOnRenderThread();
        Assert.DoesNotContain(twice, offRows);
        Assert.DoesNotContain(dodge, offRows);

        kiln.As(mod, () => serverConfig.Set("riding.barrelRoll", nameof(BarrelRoll.DoubleTap)));
        var tapRows = ReadOnRenderThread();
        Assert.Contains(twice, tapRows);
        Assert.DoesNotContain(dodge, tapRows);

        kiln.As(mod, () => serverConfig.Set("riding.barrelRoll", nameof(BarrelRoll.Both)));
        Assert.Contains(twice, ReadOnRenderThread());
    }

    [Fact]
    public void TheHorsesSoundsStopWithTheMod()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var listening = (FieldInfo)Live(mod, "HorseSounds", "_director");
        Assert.NotNull(listening.GetValue(null));
        kiln.As(mod, mod.Instance.OnUnload);
        Assert.Null(listening.GetValue(null));
    }

    /// <summary>The mod as it is built, on both kinds of a player's game: with each step of their screen a round runs beside it, also in the next world, and with the mod the thread goes.</summary>
    [Theory]
    [InlineData(HarnessSide.HostingClient)]
    [InlineData(HarnessSide.JoinedClient)]
    public void WhatAScreenShowsRunsBesideTheGameAndGoesWithTheMod(HarnessSide side)
    {
        using var kiln = new KilnHarness(new KilnHarnessOptions { Side = side });
        var mod = Start(kiln);
        CheckTheRoundOfTheScreen(kiln, mod);
        Assert.DoesNotContain(kiln.LogsOf(mod), line => line.Level == LogLevel.Error && line.ToString().Contains("[mod:kiln-warhorse]", StringComparison.Ordinal));
        Unloads(kiln, mod);
    }

    /// <summary>A worker of the test kit's keeps the task it did last on its stack until it gets another one (KitTaskPool.WorkerLoop), and with it the mod: so each of the two gets one of somebody else's.</summary>
    private static void TheKitsWorkersForgetTheMod(KilnHarness kiln)
    {
        var other = kiln.Load<StandMod>(new ModManifest("somebody-else"));
        using Barrier both = new(2);
        KilnTask[] tasks = [.. Enumerable.Range(0, 2).Select(i => kiln.As(other, () => other.Context.Tasks.Run($"task-{i}", _ => { both.SignalAndWait(TimeSpan.FromSeconds(10)); return Task.CompletedTask; })))];
        Assert.True(SpinWait.SpinUntil(() => tasks.All(t => t.State == KilnTaskState.Completed), TimeSpan.FromSeconds(10)));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckTheRoundOfTheScreen(KilnHarness kiln, ModHandle mod)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var type = mod.Instance.GetType();
        var beside = type.Assembly.GetType("WarHorse.Beside", throwOnError: true)!;
        var screen = beside.GetField("Screen", any)!.GetValue(null)!;
        var round = type.GetField("_round", any)!.GetValue(mod.Instance)!;
        var errand = round.GetType().GetField("_errand", any)!.GetValue(round)!;
        bool Is(string what) => (bool)errand.GetType().GetProperty(what, any)!.GetValue(errand)!;
        bool Runs() => (bool)beside.GetProperty("Runs", any)!.GetValue(screen)!;
        void Shows() => kiln.OnMainThread(() => type.GetMethod("Shows", any)!.Invoke(mod.Instance, [default(TickInfo)]));

        for (var world = 0; world < 2; world++)
        {
            for (var i = 0; i < 5; i++)
            {
                Shows();
                Assert.True(Runs());        // it has a thread of its own
                Assert.True(SpinWait.SpinUntil(() => Is("Done"), TimeSpan.FromSeconds(10)), kiln.DumpLogs());
            }
            kiln.OnMainThread(() => type.GetMethod("LeavesWorld", any)!.Invoke(mod.Instance, [null]));
            Assert.False(Runs());
            Assert.True(Is("Free"));
            kiln.LeaveWorld();
            kiln.EnterWorld();
        }
    }

    /// <summary>A host leaves one world for the menu and hosts another: the mod stays loaded, the first world's playback and listeners are cleared, and the next world gets a fresh music sender.</summary>
    [Fact]
    public void TheMusicStartsFreshInTheSecondHostedWorld()
    {
        using var kiln = new KilnHarness(new KilnHarnessOptions { Side = HarnessSide.HostingClient });
        var mod = Start(kiln);
        var ada = kiln.Players.Join("Ada", position: new WorldPosition(100, 10, 100));
        var bo = kiln.Players.Join("Bo", position: new WorldPosition(108, 10, 100));
        kiln.Step();
        CheckMusicAcrossHostedWorlds(kiln, mod, ada.Entity, bo.Entity);
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.DoesNotContain(kiln.LogsOf(mod), line => line.Level == LogLevel.Error && line.ToString().Contains("[mod:kiln-warhorse]", StringComparison.Ordinal));
        Unloads(kiln, mod);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void CheckMusicAcrossHostedWorlds(KilnHarness kiln, ModHandle mod, EntityId host, EntityId friend)
    {
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        var asm = mod.Instance.GetType().Assembly;
        Type Of(string name) => asm.GetType($"WarHorse.{name}", throwOnError: true)!;
        var music = Of("RidersMusic");
        var saysField = music.GetField("_says", any)!;
        var mindField = music.GetField("_mind", any)!;
        var heardField = music.GetField("s_heard", any)!;
        var tuneSays = Of("TuneSays");
        var toldField = tuneSays.GetField("_told", any)!;
        var clockField = tuneSays.GetField("_clock", any)!;
        var hostField = tuneSays.GetFields(any).Single(f => f.FieldType.Name == "ITuneHost");
        var tuneWord = Of("TuneWord");
        var tuneStage = Of("TuneStage");
        var tuneIs = Of("TuneIs");
        var toldType = tuneSays.GetNestedType("Told", any)!;
        var tuneTryWord = Of("TuneTryWord");

        object Word(string stage) => Activator.CreateInstance(tuneWord, Enum.Parse(tuneStage, stage), 0f, -1f, 1f, (byte)0, (byte)0, Enum.Parse(tuneIs, "None"))!;
        IDictionary Told(object says) => (IDictionary)toldField.GetValue(says)!;
        double Clock(object says) => (double)clockField.GetValue(says)!;
        EntityId[] SeenPlayers(object says) => kiln.As(mod, () =>
        {
            var tuneHost = hostField.GetValue(says)!;
            return ((IEnumerable<(EntityId Player, WorldPosition At, bool Up)>)tuneHost.GetType().GetMethod("Players", any)!.Invoke(tuneHost, null)!)
                .Select(p => p.Player).OrderBy(p => p.Value).ToArray();
        });
        bool MindAny() => (bool)mindField.GetValue(null)!.GetType().GetProperty("Any", any)!.GetValue(mindField.GetValue(null))!;
        int HeardCount() => ((ICollection)heardField.GetValue(null)!).Count;
        void SeedActive(object says, string stage)
        {
            var word = Word(stage);
            var told = Activator.CreateInstance(toldType, word, 0.0, 0.0)!;
            Told(says)[host] = told;
            Told(says)[friend] = told;
            var mind = mindField.GetValue(null)!;
            mind.GetType().GetMethod("Hear", any)!.Invoke(mind, [word, 10.0, 0.0]);
            var heard = heardField.GetValue(null)!;
            var itemType = heard.GetType().GetGenericArguments()[0];
            var item = Activator.CreateInstance(itemType, word, Activator.CreateInstance(tuneTryWord, "", (byte)0), 10.0, 0.0)!;
            heard.GetType().GetMethod("Enqueue")!.Invoke(heard, [item]);
        }
        static void Post<T>(KilnHarness k, ServerPhase phase, params object[] args) where T : KilnEvent
        {
            k.Run(() =>
            {
                typeof(Lifecycle).GetProperty(nameof(Lifecycle.Phase))!.SetValue(null, phase);
                var ev = (T)typeof(T).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)[0].Invoke(args);
                Events.Post(ev);
            });
        }

        var expectedPlayers = new[] { host, friend }.OrderBy(p => p.Value).ToArray();

        // World 1: sender is live and sees both host and friend.
        var says1 = saysField.GetValue(null);
        Assert.True(says1 is not null);
        Assert.Equal(expectedPlayers, SeenPlayers(says1!));
        SeedActive(says1!, "Lure");
        Assert.Equal(2, Told(says1!).Count);
        Assert.True(MindAny());
        Assert.Equal(1, HeardCount());

        // Host leaves World 1 for the menu: listeners and playback are cleared and the sender stops, while the mod stays loaded.
        Post<ServerStoppingEvent>(kiln, ServerPhase.Stopping, kiln.CurrentStep, "world-stopping");
        kiln.Run(() => typeof(Lifecycle).GetProperty(nameof(Lifecycle.Phase))!.SetValue(null, ServerPhase.Idle));
        Assert.Equal(0, Told(says1!).Count);
        Assert.False(MindAny());
        Assert.Equal(0, HeardCount());
        Assert.True(saysField.GetValue(null) is null);

        // Host starts World 2: a fresh music sender begins and ticks for both host and friend.
        Post<ServerStartingEvent>(kiln, ServerPhase.Starting, kiln.CurrentStep);
        Post<ServerStartedEvent>(kiln, ServerPhase.Running, kiln.CurrentStep, "world-started");
        var says2 = saysField.GetValue(null);
        Assert.True(says2 is not null, "the second hosted world did not get a music sender");
        Assert.False(ReferenceEquals(says1, says2));
        Assert.Equal(0, Told(says2!).Count);
        Assert.Equal(0, Clock(says2!));
        Assert.Equal(expectedPlayers, SeenPlayers(says2!));
        kiln.Step(5);
        Assert.True(Clock(says2!) > 0, "the second world's music sender did not advance on server ticks");

        // Starting another world even without a stop event still clears the old world's listeners and playback.
        SeedActive(says2!, "Ground");
        Assert.Equal(2, Told(says2!).Count);
        Assert.True(MindAny());
        Post<ServerStartingEvent>(kiln, ServerPhase.Starting, kiln.CurrentStep);
        Post<ServerStartedEvent>(kiln, ServerPhase.Running, kiln.CurrentStep, "world-started");
        var says3 = saysField.GetValue(null);
        Assert.True(says3 is not null, "the third hosted world did not get a music sender");
        Assert.False(ReferenceEquals(says2, says3));
        Assert.Equal(0, Told(says2!).Count);
        Assert.False(MindAny());
        Assert.Equal(0, HeardCount());
        Assert.Equal(0, Clock(says3!));
        kiln.Step(5);
        Assert.True(Clock(says3!) > 0);
    }

    /// <summary>
    /// The game's use of the horn ends in a cast of its ability (Kiln's "charges": 0, which leaves the item where it is). The offline
    /// server compiles no item, so the ability is registered here under the name the block gives it and cast as the item casts it.
    /// </summary>
    [Fact]
    public void ABlowOfTheHornSoundsOnceAndCallsNobody()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var ada = kiln.Players.Join("Ada", position: new WorldPosition(4, 0, 0));
        kiln.Step();
        kiln.As(mod, () => Abilities.Register(new AbilityDefinition { Id = "kiln-warhorse:war-horn", OnCast = _ => Task.CompletedTask }));
        kiln.As(mod, () => Abilities.Register(new AbilityDefinition { Id = "kiln-warhorse:other", OnCast = _ => Task.CompletedTask }));

        kiln.As(mod, () => Assert.Null(Abilities.Cast(ada.Entity, "kiln-warhorse:other").Reason));
        Assert.Equal(0, Sent(kiln, WarHorn));  // somebody else's ability is no horn
        kiln.As(mod, () => Assert.Null(Abilities.Cast(ada.Entity, "kiln-warhorse:war-horn").Reason));
        kiln.Step(5);
        Assert.True(Sent(kiln, WarHorn) == 1, kiln.DumpLogs());
        // Her game has no window here: one line says so, to her alone, in chat because no notice can be shown. No call comes in its place.
        var answer = Assert.Single(kiln.Chat.Sent, line => line.To?.Name == "Ada");
        Assert.Contains(Texts.Get("en", "cmd/no-window"), answer.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void OneBlowOfTheHornIsOneBlast()
    {
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var player = kiln.Entities.Create(new WorldPosition(4, 0, 0));
        // The offline server has no horn item to use up, so this starts where the use ends.
        var director = ((FieldInfo)Live(mod, "HorseSounds", "_director")).GetValue(null)!;
        kiln.As(mod, () => director.GetType().GetMethod("Blown", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(director, [player]));
        Assert.Equal(1, Sent(kiln, WarHorn));
        kiln.Step(240);
        Assert.True(Sent(kiln, WarHorn) == 1, kiln.DumpLogs());
    }

    // The cooked cues' GUIDs (uuid5 of the names in assets/cook.json): what the code names has to be what is cooked.
    private const string Mount = "6c476855-8e9c-5b8a-881b-26f937d6f759", WarHorn = "a53c42e3-198c-52fe-9b24-cf63f72dff18";

    /// <summary>How often the server sent a cue out, by Kiln.Audio's own log.</summary>
    private static int Sent(KilnHarness kiln, string cue) => Regex.Count(kiln.DumpLogs(), $"audio: relay on {cue} ");

    [Fact]
    public void HorseAnswersAPlayerUnderBothNames()
    {
        using var kiln = new KilnHarness();
        Start(kiln);
        var ada = kiln.Players.Join("Ada");
        kiln.Step();

        foreach (var line in new[] { "horse", "warhorse" })
        {
            var result = kiln.RunCommand(ada, line);
            Assert.True(result.Ok, $"{line}: {result.Error}");
            // no kiln.net offline, so there is no window to open: the player is told so
            Assert.Contains(Texts.Get("en", "cmd/no-window"), string.Join("\n", result.Output));
        }
        foreach (var line in new[] { "horse call", "horse home", "horse follow", "horse stay" })
        {
            var result = kiln.RunCommand(ada, line);
            Assert.True(result.Ok, $"{line}: {result.Error}");
            Assert.NotEmpty(result.Output);
        }
    }

    /// <summary>Every command of the mod, as the code has it.</summary>
    private static (Type In, CommandAttribute Command)[] Declared() =>
        [.. typeof(KitCommands).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .SelectMany(method => method.GetCustomAttributes<CommandAttribute>().Select(command => (method.DeclaringType!, command)))];

    /// <summary>
    /// What an admin types in chat, through the mod's own start and Kiln's own chat, as in the game. /horse lean and /horse herd were in the code and in the
    /// README, and whoever typed them read "too many arguments: 'lean'".
    /// </summary>
    [Fact]
    public void EveryCommandTypedInChatGivesItsOwnAnswer()
    {
        // No horse can be made on the offline server, so some say only that. HorseKeeperTests has those where there are horses.
        (string Command, string Typed, string Answer)[] all =
        [
            ("horse", "/horse", "cmd/no-window"), ("horse", "/warhorse", "cmd/no-window"),
            ("horse call", "/horse call", "horse/not-ready"), ("horse home", "/horse home", "horse/not-ready"),
            ("horse follow", "/horse follow", "horse/not-ready"), ("horse stay", "/horse stay", "horse/not-ready"),
            ("horse feed", "/horse feed", "care/no-mount-near"), ("horse mark", "/horse mark", "care/not-runaway"),
            ("horse give", "/horse give Ada purple", "admin/horse-words"), ("horse mount", "/horse mount", "admin/mount-words"), ("horse mount", "/horse mount horse", "horse/not-ready"), ("horse mount", "/horse mount all", "horse/not-ready"), ("horse list", "/horse list Ada", "admin/no-horse"),
            ("horse look", "/horse look", "horse/not-ready"), ("horse remove", "/horse remove Ada", "horse/not-ready"),
            ("horse herd", "/horse herd", "horse/not-ready"), ("horse find", "/horse find", "horse/not-ready"), ("horse find", "/horse find off", "admin/find-off"), ("horse find", "/horse find dragon", "admin/find-dragon"), ("horse lean", "/horse lean", "admin/lean-none"),
            ("horse dragon shroud", "/horse dragon shroud", "admin/dragon-none"), ("horse dragon me", "/horse dragon me", "admin/dragon-none"),
            ("horse dragon stand", "/horse dragon stand", "admin/dragon-none"), ("horse dragon stand", "/horse dragon stand 260", "admin/dragon-none"),
            ("horse dragon ride", "/horse dragon ride", "dragon-ride/needs-kiln"), ("horse dragon ride", "/horse dragon ride weak", "dragon-ride/needs-kiln"),
            ("horse dragon trap", "/horse dragon trap", "dragon-hunt/cant-build"), ("horse dragon next", "/horse dragon next", "dragon-hunt/next-none"),
            ("horse dragon do", "/horse dragon do", "dragon-hunt/do-list"), ("horse dragon do", "/horse dragon do slam", "dragon-hunt/next-none"),
            ("horse dragon mine", "/horse dragon mine", "dragon-ride/needs-kiln"), ("horse dragon mine", "/horse dragon mine z", "own-dragon/which"),
            // They get one, can't sit on it with a Kiln like this one, and set it free.
            ("horse dragon give", "/horse dragon give", "own-dragon/given"), ("horse dragon give", "/horse dragon give z", "own-dragon/which"), ("horse dragon call", "/horse dragon call", "dragon-ride/needs-kiln"),
            ("horse dragon home", "/horse dragon home", "own-dragon/not-out"), ("horse dragon free", "/horse dragon free", "own-dragon/free"),
            ("horse dragon size", "/horse dragon size", "own-dragon/size"), ("horse dragon size", "/horse dragon size 80", "own-dragon/size"), ("horse dragon size", "/horse dragon size 300", "own-dragon/sizes"),
            ("horse dragon end", "/horse dragon end", "admin/dragon-not-there"), ("horse dragon kill", "/horse dragon kill", "admin/dragon-not-there"), ("horse dragon where", "/horse dragon where", "admin/dragon-none"),
            ("horse music", "/horse music", "music/list"), ("horse music", "/horse music z", "music/list"), ("horse music", "/horse music ground1 beat", "music/cant"), ("horse music", "/horse music off", "music/cant"),
            ("dismount", "/dismount", "ride/on-foot"),
        ];
        Assert.Equal(Declared().Select(d => d.Command.Path).Order(StringComparer.Ordinal), all.Select(a => a.Command).Distinct().Order(StringComparer.Ordinal));

        using var kiln = new KilnHarness();
        var started = Start(kiln);
        Assert.Contains(kiln.LogsOf(started), line => line.ToString().Contains("In chat: /horse.", StringComparison.Ordinal));
        var ada = kiln.Players.Join("Ada", rights: PlayerPermissions.KickBan, position: new WorldPosition(4, 0, 0));
        kiln.Step();
        var wrong = new List<string>();
        foreach (var (_, typed, answer) in all)
        {
            var before = ada.Chat.Count;
            ada.Say(typed);
            kiln.Step(5);
            var read = string.Join(" | ", ada.Chat.Skip(before).Select(line => line.Text));
            // Up to the first thing that is filled in.
            if (!read.Contains(Texts.Get("en", answer).Split('{')[0], StringComparison.Ordinal)) wrong.Add($"{typed}: {read}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    /// <summary>Kiln switches a mod off after five errors in a minute, with its horses and all its commands. In a lab a mistake in the dragons did that as soon as somebody
    /// joined, and nobody knew why /horse was unknown.</summary>
    [Fact]
    public void AMistakeInTheDragonsLeavesTheHorsesAlone()
    {
        const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        using var kiln = new KilnHarness();
        var mod = Start(kiln);
        var ada = kiln.Players.Join("Ada", rights: PlayerPermissions.KickBan, position: new WorldPosition(4, 0, 0));
        kiln.Step();
        var sky = mod.Instance.GetType().GetField("_sky", hidden)!.GetValue(mod.Instance)!;
        sky.GetType().GetField("_flames", hidden)!.SetValue(sky, null);
        kiln.Step(40);

        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        Assert.Single(kiln.LogsOf(mod), line => line.Level == LogLevel.Error && line.ToString().Contains("The wild dragons have stopped", StringComparison.Ordinal));
        foreach (var (typed, answer) in new[] { ("/horse", "cmd/no-window"), ("/horse dragon me", "admin/dragon-none"), ("/horse dragon where", "admin/dragon-none") })
        {
            var before = ada.Chat.Count;
            ada.Say(typed);
            kiln.Step(5);
            Assert.Contains(ada.Chat.Skip(before), line => line.Text.Contains(Texts.Get("en", answer).Split('{')[0], StringComparison.Ordinal));
        }
    }

    /// <summary>Kiln takes the commands class by class, and the later class with a name replaces all that the earlier one had under it.</summary>
    [Fact]
    public void ACommandIsInOneClassWithAllThatBelongsToIt()
    {
        var names = Declared().SelectMany(d =>
        {
            var words = d.Command.Path.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // Another name for a subcommand is one beside it, not one for all of the command.
            return (words.Length == 1 ? d.Command.Aliases.Prepend(words[0]) : [words[0]]).Select(name => (Name: name.ToLowerInvariant(), d.In));
        }).Distinct().ToArray();
        Assert.Contains(("horse", typeof(KitCommands)), names);
        Assert.Contains(("warhorse", typeof(KitCommands)), names);
        Assert.All(names.GroupBy(n => n.Name), same => Assert.True(same.Count() == 1, $"/{same.Key} is in {string.Join(" and in ", same.Select(n => n.In.Name))}"));
    }

    [Fact]
    public void TheConsoleIsToldHorsesAreForPlayersAndOnlyAdminsGiveThem()
    {
        using var kiln = new KilnHarness();
        Start(kiln);
        var ada = kiln.Players.Join("Ada");
        kiln.Step();

        var console = kiln.RunCommand("horse call");
        Assert.Contains(Texts.Get("en", "cmd/players-only"), console.Error + string.Join("\n", console.Output));
        foreach (var line in new[] { "horse give Ada", "horse give Ada black legendary", "horse mount", "horse mount horse", "horse list Ada", "horse remove Ada", "horse remove Ada 2", "horse look", "horse look t1", "horse herd", "horse find", "horse find off", "horse lean", "horse dragon shroud", "horse dragon me", "horse dragon stand 200", "horse dragon ride", "horse dragon trap", "horse dragon mine", "horse dragon give", "horse dragon call", "horse dragon home", "horse dragon free", "horse dragon end", "horse dragon kill", "horse dragon where" })
            Assert.True(kiln.RunCommand(ada, line).Denied, line);
    }

    [Theory]
    [InlineData("", "bay", 0.5)]
    [InlineData("black", "black", 0.5)]
    [InlineData("80", "bay", 0.8)]
    [InlineData("Cream 0", "cream", 0)]
    [InlineData("grey", "grey", 0.5)]
    [InlineData("Gray 80", "grey", 0.8)]
    [InlineData("12.5, chestnut", "chestnut", 0.125)]
    public void AHorseIsDescribedInWords(string words, string coat, double each)
    {
        var wish = HorseWish.Read(words, () => 1)!.Value;
        Assert.Equal((coat, new HorseGifts(each, each, each, each, each, each)), (wish.Coat, wish.Gifts));
    }

    /// <summary>One with wings has a seventh gift. None at all would be no wings, and the average one's was given for it: a poor one flew as well as any.</summary>
    [Theory]
    [InlineData("pegasus 0", 0, 0.01)]
    [InlineData("pegasus 80", 0.8, 0.8)]
    [InlineData("50 50 50 50 50 50 0 pegasus", 0.5, 0.01)]
    [InlineData("pegasus 50 50 50 50 50 50 0.1", 0.5, 0.01)]
    [InlineData("pegasus 50 50 50 50 50 50 100", 0.5, 1)]
    [InlineData("pegasus 50 50 50 50 50 50", 0.5, 0.5)]
    [InlineData("pegasus", 0.5, 0.5)]
    [InlineData("grey 80 80 80 80 80 80 80", 0.8, 0)]
    public void OneWithWingsHasASeventhNumber(string words, double each, double flight)
    {
        var wish = HorseWish.Read(words, () => 1)!.Value;
        Assert.Equal(new HorseGifts(each, each, each, each, each, each, flight), wish.Gifts.For(wish.Coat));
        Assert.Equal(flight > 0, new HorseCard { Gifts = HorseCard.Pack(wish.Gifts.For(wish.Coat)) }.HasWings);
    }

    [Fact]
    public void SixNumbersAreTheSixGiftsAndARarityIsDealt()
    {
        ulong seed = 0;
        Assert.Equal(new HorseGifts(.9, .1, .2, .3, .4, 1), HorseWish.Read("90,10,20,30,40,100", () => seed++)!.Value.Gifts);
        Assert.Equal(0.7, HorseWish.Read("90 10 20 30 40 100 70", () => seed++)!.Value.Gifts.Flight);
        foreach (var rarity in Enum.GetValues<HorseRarity>()) Assert.Equal(rarity, HorseWish.Read($"grey {rarity}", () => seed++)!.Value.Gifts.Rarity);
        Assert.NotEqual(HorseWish.Read("random", () => seed++), HorseWish.Read("random", () => seed++));
        foreach (var wrong in new[] { "purple", "90 10", "101", "-5", "bay black", "rare epic", "rare 50", "rare random", "3 rare", "1 2 3 4 5 6 7 8" })
            Assert.Null(HorseWish.Read(wrong, () => seed++));
    }
}
