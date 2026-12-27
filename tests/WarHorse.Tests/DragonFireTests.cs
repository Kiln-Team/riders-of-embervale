// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Whom a dragon chooses, whom it leaves alone, and what its fire does.</summary>
public sealed class DragonFireTests
{
    private const double Dt = 1 / 30.0, Jet = 1.4;
    private static readonly DragonRules Rules = new();
    private static readonly IReadOnlyDictionary<EntityId, double> Nobody = new Dictionary<EntityId, double>();
    private static readonly IReadOnlySet<EntityId> None = new HashSet<EntityId>();

    private static DragonVisitor Player(uint id, float x = 0, float z = 0) => new(new EntityId(id), "p" + id, new(x, 0, z));
    private static DragonCreature Creature(uint id, float x = 0, float z = 0) => new(new EntityId(id), new(x, 0, z));

    // ------------------------------------------------------------------------------------------------------------- prey

    [Theory]
    [InlineData("low level")]
    [InlineData("first spawn")]
    [InlineData("hurt")]
    [InlineData("down")]
    [InlineData("roof")]
    [InlineData("base")]
    [InlineData("flies")]
    [InlineData("peace")]
    [InlineData("far")]
    public void ItNeverHunts(string why)
    {
        var player = Player(1, 10);
        Assert.NotNull(Hunts(player));
        Assert.Null(why switch
        {
            "low level" => Hunts(player with { Level = 9 }),
            "first spawn" => Hunts(player with { FromFirstSpawn = 299 }),
            "hurt" => Hunts(player with { Health = 0.59 }),
            "down" => Hunts(player with { Up = false }),
            "roof" => Hunts(player with { Open = 0 }),
            "base" => Hunts(player with { AtBase = true }),
            "flies" => Hunts(player with { Flies = true }),
            "peace" => Hunts(player, peace: true),
            _ => Hunts(player with { At = new(71, 0, 0) }),
        });

        static DragonTarget? Hunts(DragonVisitor player, bool peace = false) => DragonPrey.Among([player], default, Rules, Nobody, false, None, _ => peace);
    }

    [Fact]
    public void ItTakesTheOneMostInTheOpenButRatherWhoeverHurtIt()
    {
        DragonVisitor[] players = [Player(1) with { Open = 0.4 }, Player(2) with { Open = 0.9 }, Player(3) with { Open = 0.2 }];
        Assert.Equal(2u, Pick(Nobody, false)?.Entity.Value);
        Dictionary<EntityId, double> hurt = new() { [new(1)] = 0.1, [new(3)] = 0.2 };
        Assert.Equal(3u, Pick(hurt, false)?.Entity.Value);
        // Not twice on one visit, and when it is angry nobody who did nothing to it.
        Assert.Equal(1u, Pick(hurt, true, 3)?.Entity.Value);
        Assert.Null(Pick(hurt, true, 3, 1));

        DragonTarget? Pick(IReadOnlyDictionary<EntityId, double> did, bool angry, params uint[] had) =>
            DragonPrey.Among(players, default, Rules, did, angry, had.Select(h => new EntityId(h)).ToHashSet(), _ => false);
    }

    /// <summary>Whoever shoots at it has no hour of peace, but new players stay out of it even then.</summary>
    [Fact]
    public void WhoHurtsItGivesUpTheirPeaceAndNothingElse()
    {
        Dictionary<EntityId, double> hurt = new() { [new(1)] = 0.1 };
        Assert.NotNull(DragonPrey.Among([Player(1)], default, Rules, hurt, true, None, _ => true));
        Assert.Null(DragonPrey.Among([Player(1) with { Level = 5 }], default, Rules, hurt, true, None, _ => true));
    }

    [Fact]
    public void WhoIsNewIsOneNumberEach()
    {
        var player = Player(1) with { Level = 12, FromFirstSpawn = 350 };
        Assert.False(DragonPrey.Spared(player, Rules));
        Assert.True(DragonPrey.Spared(player, Rules with { FromLevel = 13 }));
        Assert.True(DragonPrey.Spared(player, Rules with { FromFirstSpawn = 351 }));
        Assert.True(DragonPrey.Spared(player, Rules with { Hunt = DragonsHuntPlayers.No }));
    }

    [Fact]
    public void OfTheShroudsCreaturesItTakesOneThatIsSeenAndNeverOneBesideAPlayer()
    {
        DragonVisitor[] players = [Player(1)];
        DragonCreature[] creatures = [Creature(10, 5), Creature(11, 20) with { Seen = false }, Creature(12, 40), Creature(13, 30) with { Boss = true }, Creature(14, 25) with { OpenSky = false },
            Creature(15, 22) with { Up = false }, Creature(16, 55)];
        Assert.Equal(12u, DragonPrey.Among(creatures, players, default)?.Entity.Value);
        Assert.Equal(11u, DragonPrey.Among([creatures[0], creatures[1]], players, default)?.Entity.Value);
        Assert.Null(DragonPrey.Among([creatures[0]], players, default));
        // Nobody has looked over it yet: a dragon doesn't choose it, but may come for it.
        var unknown = Creature(18, 40) with { OpenSky = null };
        Assert.Null(DragonPrey.Among([unknown], players, default));
        Assert.Equal(18u, DragonPrey.Among([unknown], players, default, perhaps: true)?.Entity.Value);
        Assert.Null(DragonPrey.Among([unknown with { OpenSky = false }], players, default, perhaps: true));
        Assert.Null(DragonPrey.Among([Creature(17, 71)], players, default));
    }

    // ------------------------------------------------------------------------------------------------------------- fire

    /// <summary>Burns a strip along Z and adds up what each has lost.</summary>
    private static Dictionary<uint, double> Burn(IReadOnlyList<DragonVisitor> players, IReadOnlyList<DragonCreature>? creatures = null, DragonRules? rules = null, Func<Vector3, bool?>? wall = null,
        Func<double, DragonVisitor, DragonVisitor>? moves = null)
    {
        var fire = new DragonFire(default, new(0, 0, (float)DragonNumbers.StripLong), Jet, rules ?? Rules);
        Dictionary<uint, double> lost = [];
        for (var t = 0.0; !fire.Out; t += Dt)
            foreach (var burn in fire.Step(Dt, moves is null ? players : [.. players.Select(p => moves(t, p))], creatures ?? [], wall ?? (_ => false)))
                lost[burn.Entity.Value] = lost.GetValueOrDefault(burn.Entity.Value) + burn.Share;
        return lost;
    }

    [Fact]
    public void WhoeverStandsInItIsHurtBadlyButNoDiveKillsAHealthyPlayer()
    {
        var lost = Burn([Player(1, 0, 22), Player(2, 3, 5), Player(3, 6, 22), Player(4, 0, -4), Player(5, 0, 50)]);
        Assert.Equal([1u, 2u], lost.Keys.Order());
        Assert.All(lost.Values, l => Assert.InRange(l, DragonNumbers.JetTakes + 7 * DragonNumbers.GroundTakes - 1e-9, DragonNumbers.TakesMost + 1e-9));
    }

    /// <summary>Whether there is a wall can't always be told at once. As long as the jet is there it is asked again; a wall stays a wall.</summary>
    [Fact]
    public void AnAnswerThatComesLateIsAnAnswer()
    {
        int free = 0, wall = 0;
        Assert.InRange(Burn([Player(1, 0, 22)], wall: _ => ++free < 3 ? null : false)[1], DragonNumbers.JetTakes + 6 * DragonNumbers.GroundTakes, DragonNumbers.TakesMost + 1e-9);
        Assert.Equal(3, free);
        Assert.InRange(Burn([Player(1, 0, 22)], wall: _ => ++wall < 3 ? null : true)[1], 0, 9 * DragonNumbers.GroundTakes);
        Assert.Equal(3, wall);
        Assert.InRange(Burn([Player(1, 0, 22)], wall: _ => null)[1], 0, 9 * DragonNumbers.GroundTakes);
        Assert.Empty(Burn([], [Creature(10, 0, 20)], wall: _ => null));
        Assert.Single(Burn([], [Creature(10, 0, 20)], wall: _ => --free > 0 ? null : false));
    }

    /// <summary>Somebody who runs along with it, in it all the time.</summary>
    [Fact]
    public void OneDiveNeverTakesMoreThanItsShare()
    {
        var lost = Burn([Player(1, 0, 1)], moves: (t, p) => p with { At = new(0, 0, (float)Math.Min(44, 1 + 10 * t)) });
        Assert.Equal(DragonNumbers.TakesMost, lost[1], 6);
        // A player it may hunt has more than that.
        Assert.True(DragonNumbers.TakesMost <= DragonNumbers.HealthyFrom);
    }

    [Fact]
    public void WhoStepsOutOfTheFireLosesOnlyWhatTheJetTook()
    {
        // The jet is there after half its time; half a second later they are out.
        var lost = Burn([Player(1, 0, 22.5f)], moves: (t, p) => t > Jet / 2 + 0.45 ? p with { At = new(9, 0, 22) } : p);
        Assert.Equal(DragonNumbers.JetTakes, lost[1], 6);
    }

    [Fact]
    public void WhoRunsIntoTheBurningGrassLaterIsOnlySinged()
    {
        var lost = Burn([Player(1, 9, 22)], moves: (t, p) => t > 2.5 ? p with { At = new(0, 0, 22) } : p);
        Assert.InRange(lost[1], 2 * DragonNumbers.GroundTakes, 6 * DragonNumbers.GroundTakes + 1e-9);
    }

    [Fact]
    public void AShieldTakesHalfOfTheJetAndARollAllOfIt()
    {
        // Out of the grass at once, so that only the jet counts.
        double Lost(DragonVisitor player, DragonRules? rules = null) =>
            Burn([player], rules: rules, moves: (t, p) => t > Jet / 2 + 0.3 ? p with { At = new(9, 0, 22) } : p).GetValueOrDefault(player.Entity.Value);
        var stands = Player(1, 0, 22.5f);
        Assert.Equal(DragonNumbers.JetTakes, Lost(stands), 6);
        Assert.Equal(DragonNumbers.JetTakes / 2, Lost(stands with { Shield = true }), 6);
        Assert.Equal(0, Lost(stands with { Rolls = true }), 6);
        // Each is one number.
        Assert.Equal(DragonNumbers.JetTakes, Lost(stands with { Shield = true }, Rules with { ThroughShield = 1 }), 6);
        Assert.Equal(DragonNumbers.JetTakes, Lost(stands with { Rolls = true }, Rules with { ThroughRoll = 1 }), 6);
    }

    [Fact]
    public void AWallKeepsTheJetOff()
    {
        var lost = Burn([Player(1, 0, 22), Player(2, 0, 30)], [Creature(10, 1, 22)], wall: place => place.Z < 25);
        Assert.False(lost.ContainsKey(10));
        Assert.True(lost[1] < DragonNumbers.JetTakes);
        Assert.True(lost[2] >= DragonNumbers.JetTakes);
    }

    [Fact]
    public void TheRiderBurnsAndTheHorseDoesNot()
    {
        var rider = Player(1, 0, 22) with { Horse = new(50) };
        Assert.Equal([1u], Burn([rider]).Keys);
        Assert.Equal([1u, 50u], Burn([rider], rules: Rules with { HorsesBurn = true }).Keys.Order());
    }

    [Fact]
    public void NothingIsLeftOfTheShroudsCreaturesButABossDoesNotCare()
    {
        var fire = new DragonFire(default, new(0, 0, 45), Jet, Rules);
        List<DragonBurn> burns = [];
        while (!fire.Out) burns.AddRange(fire.Step(Dt, [], [Creature(10, 1, 20), Creature(11, 1, 21) with { Boss = true }, Creature(12, 1, 22) with { Up = false }], _ => false));
        Assert.Equal(new DragonBurn(new(10), 1, true), Assert.Single(burns));
    }

    [Fact]
    public void NewPlayersThoseAtTheirBaseAndThoseInTheAirDoNotBurn()
    {
        Assert.Empty(Burn([Player(1, 0, 22) with { Level = 9 }, Player(2, 0, 22) with { FromFirstSpawn = 100 }, Player(3, 0, 22) with { Flies = true }, Player(4, 0, 22) with { Up = false },
            Player(5, 0, 22) with { AtBase = true }]));
        Assert.Empty(Burn([Player(1, 0, 22)], rules: Rules with { Hunt = DragonsHuntPlayers.No }));
        // On a rock above it, or in a ditch.
        Assert.Empty(Burn([Player(1) with { At = new(0, 7, 22) }, Player(2) with { At = new(0, -7, 22) }]));
    }

    /// <summary>However the server's steps fall, the jet meets everybody on the strip once.</summary>
    [Theory]
    [InlineData(1 / 60.0)]
    [InlineData(1 / 30.0)]
    [InlineData(0.1)]
    public void TheJetMissesNobodyAndMeetsNobodyTwice(double step)
    {
        var fire = new DragonFire(default, new(0, 0, 45), Jet, Rules);
        var creatures = Enumerable.Range(0, 46).Select(i => Creature((uint)(100 + i), 0, i)).ToList();
        List<uint> met = [];
        while (!fire.Out) met.AddRange(fire.Step(step, [], creatures, _ => false).Select(b => b.Entity.Value));
        Assert.Equal(creatures.Select(c => c.Entity.Value), met.Order());
    }

    [Theory]
    [InlineData(0, 20, 12)]
    [InlineData(20, 23, 12)]
    [InlineData(60, 45, 12)]
    public void ItIsAsStrongAsThePlayersWhoAreThere(int best, int level, double health)
    {
        Assert.Equal((level, health), DragonNumbers.Strength([best], Rules));
        Assert.Equal(health * 2.2, DragonNumbers.Strength([best, 1, 1], Rules).Health, 6);
        Assert.Equal((level, health * 1.5), DragonNumbers.Strength([best], new() { Health = WildDifficulty.Hard }));
    }
}
