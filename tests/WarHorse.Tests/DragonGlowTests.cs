// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Her rage glows out of her: when, how much of it, and that her calm look is never touched.</summary>
public sealed class DragonGlowTests
{
    private static readonly EntityId She = new(5);

    private sealed class Host : IGlowHost
    {
        internal bool Can = true, Looks;
        /// <summary>So many times her own look can't be given back.</summary>
        internal int Fails;
        internal int Calmed;
        internal float Share = 1;
        internal readonly List<(double At, float Share, double Fade, bool Beats)> Told = [];
        internal double Now;
        public bool Kindles(EntityId body, float share)
        {
            if (Can) (Looks, Share) = (true, share);
            return Can;
        }
        public void Glows(EntityId body, float share, double fade, bool beats)
        {
            Assert.True(Looks);
            Share = share;
            Told.Add((Now, share, fade, beats));
        }
        public bool Calms(EntityId body)
        {
            if (Fails-- > 0) return false;
            (Looks, Calmed) = (false, Calmed + 1);
            return true;
        }
    }

    private static DragonSign Sign(DragonDoes what, DragonPhase phase = DragonPhase.Now, float hard = 1, float seconds = 0) => new(what, phase, She, default, Hard: hard, Seconds: seconds);

    private static void Goes(DragonGlow glow, Host host, double seconds)
    {
        for (var t = 0.0; t < seconds; t += 0.05, host.Now += 0.05) glow.Step(0.05);
    }

    private static (DragonGlow Glow, Host Host) Raging(double since)
    {
        var host = new Host();
        var glow = new DragonGlow(host);
        glow.Does(Sign(DragonDoes.Enrages));
        glow.Does(Sign(DragonDoes.Roars));
        Goes(glow, host, since);
        return (glow, host);
    }

    [Fact]
    public void ItRisesAsHerRageBeginsAndSettles()
    {
        var host = new Host();
        var glow = new DragonGlow(host);
        // Half of her anger is no rage.
        glow.Does(Sign(DragonDoes.Enrages, hard: 0.5f));
        glow.Does(Sign(DragonDoes.Breath, DragonPhase.Sign, seconds: 1));
        Goes(glow, host, 1);
        Assert.False(host.Looks);
        Assert.Empty(host.Told);

        glow.Does(Sign(DragonDoes.Enrages));
        glow.Does(Sign(DragonDoes.Roars));
        Assert.True(host.Looks);
        // The look comes with nearly nothing of it: no game shows it at once at its brightest.
        Assert.Equal(DragonGlow.Least, host.Share);
        var began = host.Now;
        Goes(glow, host, 6);
        Assert.Equal([DragonGlow.Flares, DragonGlow.Rests], host.Told.Select(t => t.Share));
        Assert.InRange(host.Told[0].At - began, DragonGlow.Loads - 0.06, DragonGlow.Loads + 0.06);
        Assert.Equal(1.5, host.Told[0].Fade);
        Assert.InRange(host.Told[1].At - host.Told[0].At, 1.4, 1.6);
        // Then it needs no more words, however long she rages.
        Assert.Equal([false, true], host.Told.Select(t => t.Beats));
        Goes(glow, host, 60);
        Assert.Equal(2, host.Told.Count);
    }

    [Fact]
    public void ItIsBrightestAsSheDrawsBreathAndFallsAfterHerFire()
    {
        var (glow, host) = Raging(6);
        host.Told.Clear();
        glow.Does(Sign(DragonDoes.Breath, DragonPhase.Sign, seconds: 1.1f));
        Goes(glow, host, 1.1);
        glow.Does(Sign(DragonDoes.Breath, DragonPhase.Now, seconds: 3));
        Goes(glow, host, 3);
        glow.Does(Sign(DragonDoes.Breath, DragonPhase.Over));
        Assert.Equal([(DragonGlow.Breath, 1.1), (DragonGlow.Rests, DragonGlow.Falls)], host.Told.Select(t => (t.Share, Math.Round(t.Fade, 3))));
        // One that nobody ends falls by itself.
        host.Told.Clear();
        glow.Does(Sign(DragonDoes.Breath, DragonPhase.Now));
        Goes(glow, host, 15);
        Assert.Equal([DragonGlow.Breath, DragonGlow.Rests], host.Told.Select(t => t.Share));
        // Angrier still: it flares up once more.
        host.Told.Clear();
        glow.Does(Sign(DragonDoes.Enrages));
        Goes(glow, host, 3);
        Assert.Equal([DragonGlow.Flares, DragonGlow.Rests], host.Told.Select(t => t.Share));
    }

    [Fact]
    public void ItGoesOutAsSheIsDazedAndThenSheHasHerOwnLookAgain()
    {
        var (glow, host) = Raging(6);
        host.Told.Clear();
        glow.Does(Sign(DragonDoes.Dazed, DragonPhase.Sign, seconds: 2));
        glow.Does(Sign(DragonDoes.Dazed, seconds: 20));
        // What she still does then lights nothing any more.
        glow.Does(Sign(DragonDoes.Breath, DragonPhase.Over));
        Assert.Equal((0f, DragonGlow.GoesOut), (Assert.Single(host.Told).Share, host.Told[0].Fade));
        Goes(glow, host, DragonGlow.GoesOut);
        // Not before it is out: the change isn't seen.
        Assert.True(host.Looks);
        Goes(glow, host, 0.5);
        Assert.Equal((false, 1), (host.Looks, host.Calmed));
        glow.Does(Sign(DragonDoes.Dazed, DragonPhase.Over));
        glow.Gone(She);
        Assert.Equal(1, host.Calmed);
    }

    /// <summary>The look changes while her head is up and her jaws are open: for half a second her eyes are dark.</summary>
    [Fact]
    public void ItComesUnderHerNextRoar()
    {
        var host = new Host();
        var glow = new DragonGlow(host);
        // A roar before it is none of her rage.
        glow.Does(Sign(DragonDoes.Roars));
        glow.Does(Sign(DragonDoes.Enrages));
        // Angrier still, and her fire, on the way there: she waits for the roar all the same.
        glow.Does(Sign(DragonDoes.Enrages));
        glow.Does(Sign(DragonDoes.Breath));
        glow.Does(Sign(DragonDoes.Breath, DragonPhase.Over));
        Goes(glow, host, 5);
        Assert.False(host.Looks);
        Assert.Empty(host.Told);
        glow.Does(Sign(DragonDoes.Roars));
        Assert.True(host.Looks);
        Goes(glow, host, 1);
        glow.Does(Sign(DragonDoes.Roars));
        Assert.Equal(DragonGlow.Flares, Assert.Single(host.Told).Share);
        // Her eyes are half as bright as ever again before either of her roars is over.
        var half = DragonGlow.Loads + (DragonGlow.Rests / 2 - DragonGlow.Least) / (DragonGlow.Flares - DragonGlow.Least) * DragonGlow.Rises;
        foreach (var roar in (string[])["roar_ground", "roar_hard"])
        {
            var screams = Read("models", "dragon-flight.json").GetProperty("moments").GetProperty(roar).GetProperty("screams")[0];
            Assert.InRange(half, 0, screams[1].GetDouble() - screams[0].GetDouble());
        }

        // None comes: her fire does, without it.
        host = new Host();
        glow = new DragonGlow(host);
        glow.Does(Sign(DragonDoes.Enrages));
        Goes(glow, host, DragonGlow.RoarsWithin - 0.2);
        Assert.False(host.Looks);
        Goes(glow, host, 0.5);
        Assert.True(host.Looks);

        // It is over before it came: nothing of her is touched.
        foreach (var ends in (Action<DragonGlow>[])[g => g.Does(Sign(DragonDoes.Dazed)), g => g.Does(Sign(DragonDoes.Dies)), g => g.Does(Sign(DragonDoes.Cools)), g => g.Gone(She), g => g.Stop()])
        {
            host = new Host();
            glow = new DragonGlow(host);
            glow.Does(Sign(DragonDoes.Enrages));
            ends(glow);
            glow.Does(Sign(DragonDoes.Roars));
            Goes(glow, host, 20);
            Assert.Equal((false, 0, 0), (host.Looks, host.Told.Count, host.Calmed));
        }
    }

    [Theory]
    [InlineData((int)DragonDoes.Dies), InlineData((int)DragonDoes.Cools)]
    public void KilledOrFlyingOffSheHasHerOwnLookAgainToo(int ends)
    {
        var (glow, host) = Raging(6);
        glow.Does(Sign((DragonDoes)ends));
        Goes(glow, host, DragonGlow.GoesOut);
        Assert.Equal((true, 0f, 0), (host.Looks, host.Share, host.Calmed));
        Goes(glow, host, 0.5);
        Assert.Equal((false, 1), (host.Looks, host.Calmed));
    }

    /// <summary>At the top of her dive it kindles without a roar; she comes down with all of it, and in her crater she cools.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void SheComesDownWithAllOfItAndCoolsInHerCrater(bool rages)
    {
        var (glow, host) = rages ? Raging(6) : (null!, new Host());
        glow ??= new(host);
        host.Told.Clear();
        glow.Does(Sign(DragonDoes.Tops, seconds: 6.2f));
        Assert.True(host.Looks);
        Goes(glow, host, 2);
        glow.Does(Sign(DragonDoes.Bomb, DragonPhase.Sign, seconds: 4.2f));
        // What she does on the way down changes nothing about it.
        glow.Does(Sign(DragonDoes.Breath));
        Goes(glow, host, 4.2);
        Assert.Equal((DragonGlow.Breath, DragonGlow.Heats), (Assert.Single(host.Told).Share, host.Told[0].Fade));
        glow.Does(Sign(DragonDoes.Bomb));
        Assert.Equal((rages ? DragonGlow.Rests : 0, DragonGlow.Cools), (host.Told[^1].Share, host.Told[^1].Fade));
        Goes(glow, host, DragonGlow.Cools);
        Assert.True(host.Looks);
        Goes(glow, host, 1);
        // One that rages goes on with it, one that doesn't has her own look again.
        Assert.Equal((rages, rages ? 0 : 1, 2), (host.Looks, host.Calmed, host.Told.Count));
    }

    [Fact]
    public void AClimbCalledOffBeforeTheTopStopsTheGlowOfTheCharge()
    {
        var host = new Host();
        var glow = new DragonGlow(host);
        glow.Does(Sign(DragonDoes.Charges, DragonPhase.Sign, seconds: 14));
        Goes(glow, host, 2);
        glow.Does(Sign(DragonDoes.Charges, seconds: 12));
        Goes(glow, host, 1);
        Assert.True(host.Looks);
        glow.Does(Sign(DragonDoes.Tops, DragonPhase.Over));
        Goes(glow, host, DragonGlow.GoesOut + 0.5);
        Assert.False(host.Looks);
    }

    [Fact]
    public void ADiveThatDoesNotComeAndARageThatBeginsInTheCrater()
    {
        // Broken off up there: it goes out as it always does.
        var host = new Host();
        var glow = new DragonGlow(host);
        glow.Does(Sign(DragonDoes.Tops));
        Goes(glow, host, 1);
        glow.Does(Sign(DragonDoes.Tops, DragonPhase.Over));
        Assert.Equal((0f, DragonGlow.GoesOut), (host.Told[^1].Share, host.Told[^1].Fade));
        Goes(glow, host, DragonGlow.GoesOut + 0.5);
        Assert.Equal((false, 1), (host.Looks, host.Calmed));

        // Even before the look was there; and nobody says it.
        foreach (var said in (bool[])[true, false])
        {
            host = new();
            glow = new(host);
            glow.Does(Sign(DragonDoes.Bomb, DragonPhase.Sign, seconds: 4.2f));
            Goes(glow, host, 0.2);
            if (said) glow.Does(Sign(DragonDoes.Bomb, DragonPhase.Over));
            Goes(glow, host, 20);
            Assert.Equal((false, 1), (host.Looks, host.Calmed));
        }

        // She lies in her crater, cools, and gets angry: it flares up without waiting for a roar, and stays.
        host = new();
        glow = new(host);
        glow.Does(Sign(DragonDoes.Tops));
        Goes(glow, host, 6.2);
        glow.Does(Sign(DragonDoes.Bomb));
        Goes(glow, host, 3);
        glow.Does(Sign(DragonDoes.Enrages));
        Assert.Equal(DragonGlow.Flares, host.Told[^1].Share);
        Goes(glow, host, 30);
        Assert.Equal((true, DragonGlow.Rests), (host.Looks, host.Share));

        // Struck down there she doesn't glow on for nine seconds.
        host = new();
        glow = new(host);
        glow.Does(Sign(DragonDoes.Tops));
        Goes(glow, host, 6.2);
        glow.Does(Sign(DragonDoes.Bomb));
        Goes(glow, host, 1);
        glow.Does(Sign(DragonDoes.Dazed, DragonPhase.Sign));
        glow.Does(Sign(DragonDoes.Dazed));
        Assert.Equal(DragonGlow.GoesOut, host.Told[^1].Fade);
        Assert.Equal(3, host.Told.Count);
        Goes(glow, host, DragonGlow.GoesOut + 0.5);
        Assert.False(host.Looks);
    }

    /// <summary>Whatever goes wrong on the way: a tamed one never keeps the look of her rage.</summary>
    [Fact]
    public void ATamedOneIsGivenHerOwnLookUntilSheHasIt()
    {
        // Taken in the middle of it, and the game can't change her look just then.
        var (wild, host) = Raging(6);
        host.Fails = 3;
        wild.Gone(She);
        Assert.True(host.Looks);
        // Among those who are somebody's no rage is known, and she is looked after all the same.
        var tamed = new DragonGlow(host);
        tamed.Tamed(She);
        Assert.True(host.Looks);
        Goes(tamed, host, 2 * DragonGlow.Again + 0.2);
        Assert.Equal((false, 1), (host.Looks, host.Calmed));
        // Once is enough.
        Goes(tamed, host, 30);
        Assert.Equal(1, host.Calmed);
        // One that is made anew, after a restart too, has her own.
        tamed.Tamed(new(6));
        Goes(tamed, host, 3);
        Assert.False(host.Looks);

        // A wild one that couldn't be calmed is tried again as well.
        (wild, host) = Raging(6);
        host.Fails = 2;
        wild.Does(Sign(DragonDoes.Dazed));
        Goes(wild, host, DragonGlow.GoesOut + 0.5);
        Assert.True(host.Looks);
        Goes(wild, host, 2 * DragonGlow.Again + 0.2);
        Assert.False(host.Looks);
    }

    /// <summary>Her body stays the same as she goes over to her rider, and there it may be drawn in her armour: the sky she left must not calm her once more, which would take that off.</summary>
    [Fact]
    public void TheSkySheLeftNeverTouchesHerAgain()
    {
        var (wild, host) = Raging(6);
        host.Fails = 1;
        wild.Gone(She);
        wild.Forgets(She);
        Goes(wild, host, 30);
        Assert.Equal((true, 0), (host.Looks, host.Calmed));
        // Whoever keeps her now does it, and owes it until it is done.
        var tamed = new DragonGlow(host);
        tamed.Tamed(She);
        Assert.Equal((false, 1), (host.Looks, host.Calmed));
    }

    /// <summary>Calm is calm only without the fire and without a net: a tamed one may keep neither, and a wild one's are not hers.</summary>
    [Fact]
    public void WithTheFireOrANetOnHerSheHasNotHerOwnLook()
    {
        Assert.All(DragonGlow.Looks.Values, look => Assert.False(DragonGlow.IsOwn(look)));
        Assert.All(TrapMoves.Looks.Values, look => Assert.Equal((false, false), (DragonGlow.IsOwn(look.Whole), DragonGlow.IsOwn(look.Half))));
        Assert.True(DragonGlow.IsOwn(Guid.Empty));
    }

    [Fact]
    public void WhoeverTakesHerGetsHerCalm()
    {
        foreach (var ends in (Action<DragonGlow>[])[g => g.Gone(She), g => g.Stop()])
        {
            var (glow, host) = Raging(0.1);
            ends(glow);
            ends(glow);
            Assert.Equal((false, 1), (host.Looks, host.Calmed));
            Goes(glow, host, 5);
            Assert.Empty(host.Told);
        }
    }

    [Fact]
    public void WhereItCantBeDoneNothingIsTouched()
    {
        var host = new Host { Can = false };
        var glow = new DragonGlow(host);
        foreach (var what in (DragonDoes[])[DragonDoes.Enrages, DragonDoes.Roars, DragonDoes.Breath, DragonDoes.Dazed, DragonDoes.Dies]) glow.Does(Sign(what));
        Goes(glow, host, 5);
        glow.Gone(She);
        glow.Stop();
        Assert.Equal((0, 0), (host.Told.Count, host.Calmed));
    }

    [Fact]
    public void TheShowPassesOnWhatItNeeds()
    {
        var host = new Host();
        var show = new DragonShow(new DragonFeelTests.Server(), new DragonGlow(host));
        show.Does(Sign(DragonDoes.Enrages));
        show.Does(Sign(DragonDoes.Roars));
        for (var i = 0; i < 100; i++) show.Step(0.05);
        Assert.Equal([DragonGlow.Flares, DragonGlow.Rests], host.Told.Select(t => t.Share));
        show.Gone(She);
        Assert.False(host.Looks);
    }

    [Fact]
    public void AScreenHearsInTheNextStepWhatItHasAsked()
    {
        var (seen, asked) = (RageSeen.Comes, 0);
        var rages = new RagesSeen(_ =>
        {
            asked++;
            return seen;
        });
        rages.Step();
        Assert.Equal((RageSeen.NotYet, 0), (rages.Of(She), asked));
        rages.Step();
        rages.Step();
        Assert.Equal(1, asked);
        Assert.Equal(RageSeen.Comes, rages.Of(She));
        seen = RageSeen.There;
        rages.Step();
        Assert.Equal(RageSeen.There, rages.Of(She));
        rages.Forgets(She);
        Assert.Equal(RageSeen.NotYet, rages.Of(She));
    }

    // ---------------------------------------------------------------------------------------------------------- her files

    private static JsonElement Read(params string[] path) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path])), new() { CommentHandling = JsonCommentHandling.Skip }).RootElement;

    private static void Finishes(DragonGlow glow, Host host, double from, double to)
    {
        for (var t = from; t < to; t += 0.05, host.Now += 0.05)
        {
            glow.Finishes(She, t < 0 ? null : t);
            glow.Step(0.05);
        }
    }

    /// <summary>As somebody finishes her it glows in her once more, by the seconds of that scene; her death has no say in it, and her look doesn't change in front of everybody.</summary>
    [Fact]
    public void AsSheIsFinishedItGoesByTheScene()
    {
        var host = new Host();
        var glow = new DragonGlow(host);
        Finishes(glow, host, -0.7, FinishTimes.Blow + 0.01);
        Assert.True(host.Looks);
        glow.Does(Sign(DragonDoes.Dies));
        Finishes(glow, host, FinishTimes.Blow + 0.01, FinishTimes.Ends);
        // One word for every row of the table, and each is reached when the table says so.
        Assert.InRange(host.Told.Count, 6, 12);
        Assert.All(host.Told, one => Assert.False(one.Beats));
        var bright = Assert.Single(host.Told, one => one.Share == 1);
        Assert.Equal(FinishTimes.Blow, bright.At - 0.7 + bright.Fade, 1);
        Assert.Equal(0, host.Told[^1].Share);
        Assert.InRange(host.Told[^1].At - 0.7 + host.Told[^1].Fade, FinishTimes.Blow + 1, FinishTimes.Ends - 1);
        var said = host.Told.Count;
        Goes(glow, host, 20);
        Assert.Equal((said, 0, true), (host.Told.Count, host.Calmed, host.Looks));
        glow.Gone(She);
        Assert.Equal((1, false), (host.Calmed, host.Looks));
    }

    /// <summary>Broken off in the middle nobody says anything any more, and it goes out of her all the same.</summary>
    [Fact]
    public void BrokenOffItGoesOutByItself()
    {
        var host = new Host();
        var glow = new DragonGlow(host);
        Finishes(glow, host, -0.7, 3);
        glow.Does(Sign(DragonDoes.Dies));
        Goes(glow, host, DragonGlow.Unsaid + DragonGlow.GoesOut + 0.6);
        Assert.Equal(0, host.Told[^1].Share);
        Assert.Equal((1, false), (host.Calmed, host.Looks));
    }

    /// <summary>Where it can't be shown the scene goes on without it, and it isn't tried in every step; and if she still glows of her rage she doesn't get her look a second time.</summary>
    [Fact]
    public void FinishedWithoutItAndRightAfterHerRage()
    {
        var host = new Host { Can = false };
        var glow = new DragonGlow(host);
        Finishes(glow, host, -0.7, FinishTimes.Ends);
        glow.Gone(She);
        Assert.Equal((0, 0), (host.Told.Count, host.Calmed));

        (glow, host) = Raging(5);
        glow.Does(Sign(DragonDoes.Dazed));
        Goes(glow, host, 1);
        host.Can = false;
        Finishes(glow, host, -0.7, FinishTimes.Ends);
        Assert.Contains(host.Told, one => one.Share == 1 && !one.Beats);
        Assert.Equal((0, true), (host.Calmed, host.Looks));
    }

    /// <summary>The same dragon in everything but the light between her plates: the same mesh, the same pictures, the same box.</summary>
    [Fact]
    public void HerSecondLookIsHerOwnWithAGlowInIt()
    {
        var steps = Read("assets", "cook.json").GetProperty("steps").EnumerateArray().Where(s => s.GetProperty("op").GetString() == "model").ToDictionary(s => s.GetProperty("name").GetString()!);
        var materials = Read("blocks", "dragon.materials.json").GetProperty("materials");
        Assert.Equal(DragonBook.Names, DragonGlow.Raging.Select(look => look.Name));
        foreach (var (name, model) in DragonGlow.Raging)
        {
            var (calm, rages) = (steps[model[..^"_rage".Length]], steps[model]);
            foreach (var same in (string[])["gltf", "lods", "pixelSizes", "skeleton", "bounds"]) Assert.Equal(calm.GetProperty(same).GetRawText(), rages.GetProperty(same).GetRawText());
            foreach (var part in calm.GetProperty("materialMap").EnumerateObject())
            {
                var (own, other) = (part.Value.GetString()!, rages.GetProperty("materialMap").GetProperty(part.Name).GetString()!);
                if (!own.EndsWith(".head", StringComparison.Ordinal) && !own.EndsWith(".body", StringComparison.Ordinal))
                {
                    Assert.Equal(own, other);
                    continue;
                }
                Assert.Equal(own.Replace($".{name}.", $".{name}.rage.", StringComparison.Ordinal), other);
                foreach (var one in materials.GetProperty(own).EnumerateObject().Where(p => p.Name != "emissive")) Assert.Equal(one.Value.GetRawText(), materials.GetProperty(other).GetProperty(one.Name).GetRawText());
                var glow = materials.GetProperty(other).GetProperty("emissive");
                Assert.True(File.Exists(Path.Combine(AssetAndProjectTests.RepoRoot, glow.GetProperty("map").GetString()!)));
                Assert.Equal(4, glow.GetProperty("strength").GetDouble());
            }
        }
        // Two pictures for both colours.
        Assert.Equal(2, DragonGlow.Raging.SelectMany(look => (string[])[$"dragon.{look.Name}.rage.head", $"dragon.{look.Name}.rage.body"]).Select(m => materials.GetProperty(m).GetProperty("emissive").GetProperty("map").GetString()).Distinct().Count());
    }

    /// <summary>After the cook: art/dragon/rage/wire.py once more, and the mod uses it.</summary>
    [Fact]
    public void ItIsUsedOnceItIsCooked()
    {
        var there = Read("assets", "assets.json").GetProperty("entries").EnumerateArray().Where(e => e.TryGetProperty("guid", out _)).Select(e => e.GetProperty("guid").GetString()).ToHashSet();
        Assert.All(DragonGlow.Looks.Values, id => Assert.Equal(DragonGlow.Cooked, there.Contains(id.ToString())));
        Assert.All(DragonGlow.Looks.Values, id => Assert.True(DragonGlow.IsRaging(id)));
        Assert.False(DragonGlow.IsRaging(HorseModels.IdOf("models/dragon")) || DragonGlow.IsRaging(default));
    }
}
