// SPDX-License-Identifier: MIT
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Armour on an animal that is no horse: its own file says what there is a model of (parts.armour.made), and only that fits it.</summary>
public sealed class MountArmorTests : ILookHost
{
    private static string Text(string armour) => Strider.Text.Replace("\"armour\": false", $"\"armour\": {armour}");
    private static IDisposable Wears(params string[] made) => Mounts.With(Strider.Key, Text($$"""{"made": [{{string.Join(", ", made.Select(key => $"\"{key}\""))}}]}"""));
    private static string[] FitsOn(string coat) => [.. HorseArmors.All.Where(armor => HorseArmors.Fits(armor, coat)).Select(armor => armor.Key)];

    [Fact]
    public void OnlyWhatThereIsAModelOfFitsIt()
    {
        var (horse, winged) = (FitsOn("bay"), FitsOn("pegasus"));
        using (Wears("t1", "t4", "l2"))
        {
            Assert.Empty(Mounts.Faults);
            foreach (var coat in new[] { "reed", "dusk" }) Assert.Equal(["t1", "t4", "l2"], FitsOn(coat));
            // The others wear what they always did.
            Assert.Equal(horse, FitsOn("bay"));
            Assert.Equal(winged, FitsOn("pegasus"));
        }
        // One with a place for armour that none is made for yet.
        using (Mounts.With(Strider.Key, Text("""{"made": []}"""))) Assert.Empty(FitsOn("reed"));
        using (Strider.Lives()) Assert.Empty(FitsOn("reed"));
    }

    [Fact]
    public void ItIsDrawnInTheModelOfItsCoatWithThatOn()
    {
        using var lives = Wears("t1", "t4", "l2");
        var models = HorseModels.Made;
        var steel = HorseModels.IdOf("models/looks/dusk-t4");
        Assert.Equal(("models/looks/dusk-t4", "models/strider_dusk"), (models.NameOf("dusk", "t4"), models.NameOf("dusk", null)));
        Assert.Equal((steel, null), (models.ModelOn("dusk", "dusk", "t4"), models.ModelOn("dusk", "dusk", "t5")));
        Assert.Equal((("dusk", "t4"), "dusk", true), (models.LookOf(steel), models.CoatOf(steel), models.Knows(steel)));
        Assert.Equal(["t1", "t4", "l2"], models.ArmorsOn("reed"));
        Assert.Equal(("dusk", "t4"), models.Find("dusk t4", "reed"));
        // The horse's own looks are where they were.
        Assert.Equal("models/looks/bay-t4", models.NameOf("bay", "t4"));
    }

    [Fact]
    public void ItProtectsItAndWithNothingOnItIsAsStrongAsEver()
    {
        using var lives = Wears("t1", "t7", "l2");
        var rules = new FakeWorld().Rules;
        double Through(string? armor) => HorseArmors.HitsThrough(armor, "dusk", rules);
        Assert.Equal(1, Through(null), 1e-9);
        Assert.True(Through("t1") < 1 && Through("t7") < Through("t1") && Through("l2") < Through("t7"), $"{Through("t1")}, {Through("t7")}, {Through("l2")}");
        // The same share as from a horse that puts it on.
        Assert.Equal(HorseArmors.HitsThrough("t7", "bay", rules) / HorseArmors.HitsThrough(null, "bay", rules), Through("t7"), 1e-9);
    }

    [Theory]
    [InlineData("""{"made": ["t9"]}""", "names no armor: t9")]
    [InlineData("""{"made": ["t1", "t1"]}""", "names one twice")]
    [InlineData("""{"made": "t1"}""", "has to be a list of words")]
    public void AWrongListIsSaid(string armour, string why)
    {
        using var broken = Mounts.With(Strider.Key, Text(armour));
        Assert.Contains(why, Assert.Single(Mounts.Faults));
    }

    // The effects of an armour are measured on the horse's body: they would hang in the air around another one.

    private static readonly EntityId Body = new(7);
    private DrawnLook _drawn;
    bool ILookHost.Ready => true;
    IEnumerable<EntityId> ILookHost.Horses => [Body];
    DrawnLook? ILookHost.Read(EntityId horse) => _drawn;
    void ILookHost.Listen(Action<EntityId> drawn) { }

    [Fact]
    public void TheHorsesEffectsStayOnHorses()
    {
        using var lives = Wears("l1");
        var looks = new DrawnLooks(this, HorseModels.Made);
        List<(string? Armor, bool Horse)> said = [];
        looks.Changed += (horse, armor) => said.Add((armor, looks.IsHorse(horse)));
        foreach (var coat in new[] { "bay", "dusk", "pegasus" })
        {
            var model = HorseModels.IdOf(HorseModels.Made.NameOf(coat, "l1"));
            _drawn = new(model, model, LookState.There);
            DrawnLooksTests.Goes(looks, DrawnLooks.LooksEvery);
        }
        Assert.Equal([("l1", true), ("l1", false), ("l1", true)], said);
    }
}
