// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class RageWordTests
{
    private static readonly EntityId She = new(17);
    private static DragonFeltWord Says(DragonDoes what, DragonPhase phase, float left) =>
        new(what, phase, She, new(100, 2, 50), Vector3.UnitX, 1) { Seconds = left };

    [Fact]
    public void TheSenderAndTheScreenCanHaveDifferentClocks()
    {
        var server = new RageSays();
        var screen = new RageHeard();
        var early = server.Says(Says(DragonDoes.Charges, DragonPhase.Sign, 26), 1000);
        var later = server.Says(Says(DragonDoes.Charges, DragonPhase.Sign, 25), 1001);
        Assert.Equal(25.9f, screen.Read(early, 50.1, 0.2, 50.1)!.Seconds, 3);
        // It spent another half second on the way, then a tenth of a second waiting to be drawn.
        Assert.Equal(24.3f, screen.Read(later, 51.6, 0.2, 51.7)!.Seconds, 3);
        Assert.Null(screen.Read(later, 51.8, 0.2, 51.9));
        Assert.Null(screen.Read(early, 52, 0.2, 52));
        var over = server.Says(Says(DragonDoes.Charges, DragonPhase.Over, 0), 1002);
        Assert.NotNull(screen.Read(over, 52.1, 0.2, 52.1));
        Assert.Null(screen.Read(later, 52.2, 0.2, 52.2));
    }

    [Fact]
    public void TheClimbAndLaunchCanArriveInEitherOrderButNeverAfterTheirEnd()
    {
        var server = new RageSays();
        var screen = new RageHeard();
        var launch = server.Says(Says(DragonDoes.Charges, DragonPhase.Now, 12), 10);
        var climb = server.Says(Says(DragonDoes.Tops, DragonPhase.Sign, 4.9f), 10);
        Assert.NotNull(screen.Read(climb, 20, 0, 20));
        Assert.Equal(11.9f, screen.Read(launch, 20.1, 0, 20.1)!.Seconds, 3);
        Assert.Null(screen.Read(launch, 20.2, 0, 20.2));

        var stopped = new RageHeard();
        var over = server.Says(Says(DragonDoes.Tops, DragonPhase.Over, 0), 10.1);
        Assert.NotNull(stopped.Read(over, 20.1, 0, 20.1));
        Assert.Null(stopped.Read(launch, 20.2, 0, 20.2));
        Assert.Null(stopped.Read(climb, 20.3, 0, 20.3));
    }

    [Fact]
    public void NeitherTheSkyNorAnOldWarningCanReplaceTheBlow()
    {
        var server = new RageSays();
        var screen = new RageHeard();
        var warning = server.Says(Says(DragonDoes.Bomb, DragonPhase.Sign, 7), 10);
        var blow = server.Says(Says(DragonDoes.Bomb, DragonPhase.Now, 0), 17);
        var sky = server.Says(Says(DragonDoes.RedSky, DragonPhase.Sign, 0), 17);
        Assert.NotNull(screen.Read(sky, 20, 0, 20));
        Assert.NotNull(screen.Read(blow, 20, 0, 20));
        Assert.Null(screen.Read(warning, 20, 0, 20));
        Assert.Null(screen.Read(blow, 20, 0, 20));
    }

    [Fact]
    public void LateArrivalsGetTheCentreThenOnlyCurrentWarningsEvenAfterSleep()
    {
        var server = new RageSays();
        server.Says(Says(DragonDoes.Charges, DragonPhase.Sign, 26), 10);
        server.Says(Says(DragonDoes.RedSky, DragonPhase.Sign, 4), 16);
        server.Says(Says(DragonDoes.Charges, DragonPhase.Now, 12), 24);
        server.Says(Says(DragonDoes.Tops, DragonPhase.Sign, 4.9f), 24);
        Assert.Empty(server.Joins(new(18), 10, 50));
        var climb = server.Joins(She, 10, 50).Select(w => w.Sign).ToList();
        Assert.Equal([DragonDoes.RedSky, DragonDoes.Charges, DragonDoes.Tops], climb.Select(w => w.What));
        Assert.All(climb, w => Assert.Equal(DragonPhase.Sign, w.Phase));
        Assert.Equal(10, climb[1].Seconds);
        Assert.Equal(2.9f, climb[2].Seconds, 3);

        server.Says(Says(DragonDoes.Tops, DragonPhase.Now, 7.1f), 52.9);
        server.Says(Says(DragonDoes.Bomb, DragonPhase.Sign, 7) with { Ground = [1, 2, 3, 4, 5, 6, 7] }, 53);
        var fall = server.Joins(She, 3, 57).ToArray();
        Assert.Equal([DragonDoes.RedSky, DragonDoes.Tops, DragonDoes.Bomb], fall.Select(w => w.Sign.What));
        var writer = new NetWriter();
        foreach (var word in fall) word.Encode(writer);
        var reader = new NetReader(writer.ToArray());
        var screen = new RageHeard();
        var shown = new List<DragonFeltWord>();
        foreach (var _ in fall)
            if (screen.Read(RageWord.Decode(ref reader), 7, 0, 7.25) is { } sign) shown.Add(sign);
        Assert.Equal(3, shown.Count);
        Assert.Equal(2.75f, shown[2].Seconds);
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], shown[2].Ground);
        server.Says(Says(DragonDoes.Bomb, DragonPhase.Now, 0), 60);
        Assert.Empty(server.Joins(She, 3, 61));
    }
}
