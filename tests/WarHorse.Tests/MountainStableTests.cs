// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

public sealed class MountainStableTests
{
    [Theory]
    [InlineData("salamander-ember", null)]
    [InlineData("salamander-ember", "t1")]
    [InlineData("salamander-ash", "t4")]
    [InlineData("salamander-ash", "l2")]
    [InlineData("gryphon-gold", null)]
    [InlineData("gryphon-storm", null)]
    [InlineData("gryphon-gold", "t1")]
    [InlineData("gryphon-storm", "t4")]
    [InlineData("gryphon-storm", "l2")]
    public void LabComparesTheDrawnModelToThePackThatOwnsTheCoat(string coat, string? armor)
    {
        using var both = TwoMounts.Load();
        var (name, id) = WarHorseLab.Reach.Look(HorseModels.Made, coat, armor);
        Assert.Equal(BlockIds.Derive(TwoMounts.Id, "model", name), id);
        Assert.NotEqual(HorseModels.IdOf(name), id);
    }

    [Theory]
    [InlineData("salamander", "salamander-ember", false)]
    [InlineData("gryphon", "gryphon-gold", true)]
    public void CommandsRecogniseTheCoatAndLocalNames(string species, string key, bool flies)
    {
        _ = AnimalNames.Find("horse");
        using var both = TwoMounts.Load();
        var coat = Assert.IsType<Livery>(Liveries.Find(key));
        foreach (var name in new[] { species, key, Texts.Get("en", coat.CoatKey), Texts.Get("de", coat.CoatKey), Texts.Get("fr", coat.CoatKey) })
        {
            Assert.Equal(coat, AnimalNames.Find(name));
            Assert.Equal(coat, AnimalNames.Find(name, static m => m.Wild is not null));
            var wish = HorseWish.Read(name + " 72", () => 1)!.Value;
            Assert.Equal(key, wish.Coat);
            Assert.Equal(flies ? 0.72 : 0, wish.Gifts.Flight);
            Assert.Equal((key, (string?)null), HorseModels.Made.Find(name, key));
            Assert.Null(HorseModels.Made.Find(name, "bay"));
        }
        Assert.Null(HorseWish.Read(species + "xx", () => 1));
        foreach (var armor in new[] { "t1", "t4", "l2" })
            Assert.Equal((key, armor), HorseModels.Made.Find(armor, key));
    }

    [Theory]
    [InlineData("salamander-ember")]
    [InlineData("gryphon-gold")]
    public void BedAndTroughsLeaveRoomForTheAnimal(string key)
    {
        using var both = TwoMounts.Load();
        var mount = Mounts.Of(key);
        Assert.True(StableBlocks.Fits(StablePieceKind.WideStrawBed, mount));
        Assert.False(StableBlocks.Fits(StablePieceKind.StrawBed, mount));
        Assert.False(StableBlocks.Fits(StablePieceKind.Stall, mount));
        var home = Assert.IsType<HomeSpecs>(mount.Home);
        var bed = Piece(StablePieceKind.WideStrawBed);
        Assert.Equal(-home.BedBack, HomeLife.BedRestPoint(bed, mount).Z, 3);
        foreach (var (kind, stand) in new[] { (StablePieceKind.FeedTrough, home.EatStand), (StablePieceKind.WaterTrough, home.DrinkStand) })
        {
            Assert.True(stand > 1);
            var trough = Piece(kind);
            var at = HomeLife.StandPointBesideTrough(trough, new(0, 0, -5), 1, stand);
            Assert.Equal(-stand, at.Z, 3);
        }
        static PlaceEntry Piece(StablePieceKind kind) => new(new(), StableBlocks.Of(kind));
    }
}

public sealed partial class HorseKeeperTests
{
    [Theory]
    [InlineData("salamander-ember")]
    [InlineData("salamander-ash")]
    [InlineData("gryphon-gold")]
    [InlineData("gryphon-storm")]
    public void EachMountainLookUsesOneSharedPieceOfBarding(string coat)
    {
        using var both = TwoMounts.Load();
        _kiln.As(_mod, () => Stand.Define(_world.Rules));
        Assert.True(Ask(p => _keeper.ToTry(p, coat)).Ok);
        Assert.Equal(coat, State.Livery);
        var body = Body;
        foreach (var armor in new[] { "t1", "t4", "l2" })
        {
            Bag.Add(armor);
            Assert.True(Dress(State.Id, armor).Ok);
            Assert.Empty(Bag);
            Assert.Equal(BlockIds.Derive(TwoMounts.Id, "model", $"models/looks/{coat}-{armor}"), LookOf(body));
            Assert.True(Dress(State.Id, null).Ok);
            Assert.Equal(armor, Assert.Single(Bag));
            Assert.Null(LookOf(body));
            Bag.Clear();
        }
    }

    [Theory]
    [InlineData("Fire Salamander", "salamander-ember")]
    [InlineData("Gryphon", "gryphon-gold")]
    public void MountainMountAtHomeAndOnTheWire(string name, string key)
    {
        using var both = TwoMounts.Load();
        _world.Rules.MountsNeedCare = true;
        _kiln.As(_mod, () => Stand.Define(_world.Rules));
        var look = AnimalNames.Find(name)!;
        Assert.True(Ask(p => _keeper.ToTry(p, look.Key)).Ok);
        Assert.Equal(key, Assert.Single(_keeper.Bodies).Livery);
        Assert.True(TryLook(name).Ok);
        Assert.True(TryLook("").Ok);
        string[] made = ["t1", "t4", "l2"];
        Assert.Equal(made, HorseArmors.All.Where(armor => HorseArmors.Fits(armor, key)).Select(armor => armor.Key));
        Assert.True(TryLook("t1").Ok);
        Assert.True(TryLook("").Ok);
        Assert.False(Mounts.Of(key).Words.AsTheHorse);
        Assert.Equal(name, Texts.Get("en", Mounts.Of(key).Words["horse/kind"]));
        static string English(string line, object[] _) => Texts.Get("en", line);
        var blank = new HorseCard { Livery = key };
        Assert.Equal(name, StablePainter.NameOf(blank, English));
        var portrait = $"icons/portraits/{look.Portrait}.png";
        Assert.Equal(portrait, StablePainter.PortraitOf(blank, file => file == portrait));
        Assert.StartsWith($"icons/hud/{look.Portrait}", WildHudPainter.HeadOf(key));
        Assert.True(_keeper.Rename(_ada.Entity.Id, "Pip").Ok);
        MyStable.TheChosen!.Care = new() { Food = 0.1, Water = 0.3, Rested = 0.8 };
        var card = HorseCard.Of(State, _ada.Entity.Id);
        Assert.Equal("Pip", StablePainter.NameOf(card, English));
        Assert.Equal((25, 75, 200), ((int)card.Food, (int)card.Water, (int)card.Rest));
        var writer = new NetWriter();
        card.Encode(writer);
        card.EncodeCare(writer);
        var reader = new NetReader(writer.ToArray());
        Assert.Equal(card, HorseCard.Decode(ref reader).WithCare(ref reader, withWander: true));
        Assert.True(Ask(_keeper.SendHome).Ok);
        Assert.Equal(key, State.Livery);
        Assert.Equal("Pip", State.Name);
        Assert.Equal(new CareSnapshot(0.4, 0.4, 0.8), State.Care);
    }
}
