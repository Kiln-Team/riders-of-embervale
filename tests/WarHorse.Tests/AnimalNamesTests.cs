// SPDX-License-Identifier: MIT
using Xunit;

namespace WarHorse.Tests;

/// <summary>What an admin may type for an animal. "/horse herd scorpian" was refused.</summary>
public sealed class AnimalNamesTests
{
    [Theory]
    [InlineData("scorpian", "scorpion-desert"), InlineData("Scorpion", "scorpion-desert"), InlineData("skorpion", "scorpion-desert"), InlineData("scropion", "scorpion-desert")]
    [InlineData("crocodile", "croc-swamp"), InlineData("crocadile", "croc-swamp"), InlineData("krokodil", "croc-swamp"), InlineData("crocs", "croc-swamp"), InlineData("alligator", "croc-swamp")]
    [InlineData("snow leopard", "leopard-snow"), InlineData("leopard", "leopard-snow"), InlineData("lepard", "leopard-snow"), InlineData("Snow-Leopart", "leopard-snow"), InlineData("Schneeleopard", "leopard-snow")]
    [InlineData("tortoise", "turtle-moss"), InlineData("turtel", "turtle-moss"), InlineData("Schildkröte", "turtle-moss"), InlineData("schildkroete", "turtle-moss"), InlineData("tortue", "turtle-moss")]
    [InlineData("fox", "fox-red"), InlineData("foxes", "fox-red"), InlineData("Fuchs", "fox-red"), InlineData("arctic fox", "fox-arctic"), InlineData("artic fox", "fox-arctic"), InlineData("fox-arctic", "fox-arctic")]
    [InlineData("horse", "bay"), InlineData("horses", "bay"), InlineData("hrose", "bay"), InlineData("pony", "bay"), InlineData(" Grey ", "grey"), InlineData("pegasis", "pegasus")]
    public void ANameThatIsNearlyRightIsTaken(string typed, string look) => Assert.Equal(look, AnimalNames.Find(typed)?.Key);

    [Theory, InlineData(""), InlineData("  "), InlineData("wolf"), InlineData("f"), InlineData("dragon"), InlineData("bear"), InlineData("12"), InlineData("horse and fox"), InlineData("leopard scorpion")]
    public void WhereItIsntClearNothingIs(string typed) => Assert.Null(AnimalNames.Find(typed));

    /// <summary>Every name by which one goes is its own, and what is only asked for among the wild ones is one of them.</summary>
    [Fact]
    public void EveryAnimalGoesByItsOwnNames()
    {
        foreach (var mount in Mounts.All)
        {
            Assert.Equal(mount.Coats[0], AnimalNames.Find(mount.Key));
            foreach (var coat in mount.Coats) Assert.Equal(coat, AnimalNames.Find(coat.Key));
            Assert.Equal(mount.Wild is not null, AnimalNames.Find(mount.Key, static m => m.Wild is not null) is not null);
            if (mount == Mounts.Default) continue;
            foreach (var language in (string[])["en", "de", "fr"])
                foreach (var coat in mount.Coats) Assert.Equal(coat, AnimalNames.Find(Texts.Get(language, coat.CoatKey)));
        }
    }

    [Theory, InlineData("fox", "fox", 0), InlineData("fox", "fxo", 1), InlineData("fox", "ox", 1), InlineData("fox", "foxy", 1), InlineData("fox", "box", 1), InlineData("", "fox", 3), InlineData("scorpian", "skorpion", 2)]
    public void LettersThatAreOffAreCounted(string a, string b, int off) => Assert.Equal((off, off), (AnimalNames.Off(a, b), AnimalNames.Off(b, a)));
}
