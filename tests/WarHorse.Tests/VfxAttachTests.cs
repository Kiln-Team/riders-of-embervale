// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The effects hang on a mod of Kiln's offline server, are told of the horse's moments, and let go. Nobody plays there, so nothing is drawn.</summary>
[Collection(nameof(HorseEvents))]
public sealed class VfxAttachTests : IDisposable
{
    public sealed class EffectsMod : Mod
    {
        public override void OnLoad() => HorseEffects.Attach(this);
        public override void OnUnload() => HorseEffects.Detach();
    }

    public VfxAttachTests() => HorseEvents.Reset();

    public void Dispose()
    {
        HorseEffects.Detach();
        HorseEvents.Reset();
    }

    [Fact]
    public void AModWithTheEffectsLoadsHearsEverythingAndUnloads()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<EffectsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Step();
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
        var rider = kiln.Players.Join("Ada").Entity;
        var moment = new HorseMoment(new EntityId(500), rider, rider);

        HorseEvents.RaiseArriving(rider, default, 0, null!);
        HorseEvents.RaiseArrived(moment, null!);  // a listener that throws would write to this missing log, and throw here
        HorseEvents.RaiseMounted(moment, null!);
        HorseEvents.RaiseGaitChanged(moment, HorseGait.Canter, HorseGait.Gallop, null!);
        HorseEvents.RaiseBlowLanded(moment, HorseBlow.Kick, new EntityId(900), 0, null!);
        kiln.Step(10);
        HorseEvents.RaiseDowned(moment, null!);
        HorseEvents.RaiseDismounted(moment, null!);
        kiln.Step(100);
        HorseEvents.RaiseRevived(moment, null!);
        HorseEvents.RaiseLeaving(moment, null!);
        kiln.Step(10);

        var problems = kiln.LogsOf(mod).Where(line => line.Level >= LogLevel.Warn).Select(line => line.ToString()).ToList();
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void LettingGoTwiceIsFine()
    {
        using var kiln = new KilnHarness();
        var mod = kiln.Load<EffectsMod>(new ModManifest(HorseKinds.ModId));
        kiln.Step();
        HorseEffects.Detach();
        HorseEffects.Detach();
        HorseEvents.RaiseArrived(new(new EntityId(500), EntityId.None, EntityId.None), null!);
        kiln.Step(3);
        Assert.True(mod.IsLoaded, kiln.DumpLogs());
    }
}
