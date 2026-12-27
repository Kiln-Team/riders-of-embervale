// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Whoever comes near an animal that somebody else tames is told so, and not again and again (src/Wild/Play/Bystanders.cs).</summary>
public sealed class BystandersTests
{
    private const double Look = 0.25;
    private static readonly WildVisitor Ann = new(new EntityId(16), 16, new(1, 0, 0));
    private WildVisitor _ben = new(new EntityId(17), 17, new(0, 0, 30));
    private readonly Bystanders _others = new();
    private readonly List<EntityId> _told = [];

    private void Looks(uint keeper, double seconds = Look)
    {
        for (var t = 0.0; t < seconds; t += Look) _others.Look(Look, keeper, default, [Ann, _ben], _told.Add);
    }

    private void Stands(double z, double y = 0) => _ben = _ben with { At = new(0, y, z) };

    [Fact]
    public void WhoeverComesNearIsToldOnce()
    {
        Looks(16, 10);
        Assert.Empty(_told);
        Stands(5, y: 20);
        Looks(16);
        Assert.Empty(_told);
        Stands(5);
        Looks(16, 60);
        Assert.Equal([_ben.Entity], _told);
        // Away and back again: not a second time so soon.
        Stands(30);
        Looks(16);
        Stands(5);
        Looks(16, 30);
        Assert.Single(_told);
        Looks(16, Bystanders.Again);
        Assert.Equal(2, _told.Count);
    }

    [Fact]
    public void NobodyIsToldOfAnAnimalThatIsAnybodys()
    {
        Stands(2);
        Looks(0, 10);
        Assert.Empty(_told);
        // For a moment it is nobody's, and then the same one's again: that is nothing new. Somebody else's is.
        Looks(16);
        Looks(0);
        Looks(16, 10);
        Assert.Equal([_ben.Entity], _told);
        Looks(17);
        Assert.Equal([_ben.Entity, Ann.Entity], _told);
    }

    [Fact]
    public void WhoeverStrikesItIsToldFromFarOffTooButNotWithEveryBlow()
    {
        for (var i = 0; i < 8; i++)
        {
            _others.Struck(17);
            Looks(16);
        }
        Assert.Equal([_ben.Entity], _told);
        Looks(16, Bystanders.AfterBlow);
        _others.Struck(17);
        Looks(16);
        Assert.Equal(2, _told.Count);
        // One that struck it while it was anybody's isn't told later.
        _others.Struck(17);
        Looks(0);
        Looks(16, Bystanders.AfterBlow * 2);
        Assert.Equal(2, _told.Count);
    }

    [Fact]
    public void WhoIsDeadOrOnAMountIsNotTold()
    {
        Stands(2);
        _ben = _ben with { Up = false };
        Looks(16);
        _ben = _ben with { Up = true, Away = true };
        Looks(16);
        Assert.Empty(_told);
    }
}
