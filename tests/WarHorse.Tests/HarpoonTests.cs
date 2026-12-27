// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using WarHorse;
using Xunit;

namespace WarHorse.Tests;

/// <summary>The harpoon throwers on a player's own game: what the server says of them, where both ends of a chain are in a picture, the view and the keys of whoever stands there.</summary>
public sealed class HarpoonTests
{
    private static readonly EntityId Top = new(71), Chain = new(72), Dragon = new(73), Glow = new(74);
    private static readonly WorldPosition Pivot = new(1000, 200, -500);

    private static HarpoonView View(string does = "Loaded", string chain = "None", float ahead = 0.7f) => new(1, Top, Chain, Dragon, Pivot, ahead)
    {
        Glow = Glow, Does = Enum.Parse<ThrowerDoes>(does), Chained = Enum.Parse<ChainDoes>(chain), Looks = Way(0.3f, 0.4f), Way = Way(0.3f, 0.4f), Strip = Way(0.3f, 0),
    };

    /// <summary>So far round from +z by way of +x, and so far up, in radians.</summary>
    private static Vector3 Way(float round, float up) => new(MathF.Sin(round) * MathF.Cos(up), MathF.Sin(up), MathF.Cos(round) * MathF.Cos(up));

    private static HarpoonView Again(HarpoonView view)
    {
        var w = new NetWriter();
        view.Encode(w);
        // The way through the game fills it up.
        var r = new NetReader([.. w.ToArray(), 0, 0, 0]);
        return HarpoonView.Decode(ref r);
    }

    [Fact]
    public void WhatIsSaidOfOneComesThereAsItWas()
    {
        var all = View("Holds", "Holds") with
        {
            Taken = true, Own = true, In = 3.25f, ChainIn = 2.5f, ChainLasts = 12, Shot = 65535, Sits = 6, Ended = new(4, -1, 9), Under = -2.5f, Pull = 1, Heat = 0.2f, Left = true,
        };
        var came = Again(all);
        Assert.Equal(all with { Heat = came.Heat }, came);
        Assert.Equal(0.2f, came.Heat, 0.01f);
        Assert.True(came.Sound);
        Assert.True(Again(View() with { Over = true }).Over);
        foreach (var looks in (Vector3?[])[null, Way(1, 0.5f)])
        {
            var w = new NetWriter();
            new HarpoonWord(looks).Encode(w);
            var r = new NetReader([.. w.ToArray(), 0, 0, 0]);
            Assert.Equal(looks, HarpoonWord.Decode(ref r).Looks);
        }
    }

    [Fact]
    public void AClosingMessageCannotIndexAPostThatDoesNotExist()
    {
        HarpoonsSeen.Hear(Again(View() with { Over = true, Index = 2 }));
    }

    [Fact]
    public void TheNextGunnerDoesNotSeeAnUnconfirmedShotFromTheLast()
    {
        var picture = Picture();
        var ours = View() with { Taken = true, Own = true };
        picture.Hears(ours, 0);
        picture.Shoots(Vector3.UnitY, 0.1);
        Assert.True(picture.Waits(0.2));
        // Somebody else took the still-loaded thrower. Our request was never accepted.
        picture.Hears(ours with { Own = false }, 0.3);
        Assert.Null(picture.Flies(0.31));
        Assert.False(picture.Waits(0.31));
    }

    [Fact]
    public void LookingForTheGlintEveryFrameDoesNotMakeGarbage()
    {
        var bolt = new ChainBolt(ChainBolt.InItsRail(Vector3.UnitZ), Vector3.UnitZ);
        static int Ahead(ChainBolt bolt) => ChainPicture.Meets(bolt, new(0, 0, 39), Quaternion.Identity, default)?.Sits ?? -1;
        Assert.True(Ahead(bolt) >= 0);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++) _ = Ahead(bolt);
        var made = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, made);
    }

    [Fact]
    public void NeitherHarpoonIsPutDownUntilBothHeightsAreKnown()
    {
        var trap = new HuntTrap(Pivot, Vector3.UnitZ, 0, [], default);
        var waiting = true;
        (Probe, WorldPosition) Look(WorldPosition origin, double down)
        {
            if (waiting && origin.X < Pivot.X) return (Probe.Later, default);
            return (Probe.Yes, origin with { Y = Pivot.Y + (origin.X < Pivot.X ? -1 : 1) });
        }

        Assert.Null(HuntThrowers.Feet(trap, Look));
        waiting = false;
        var feet = HuntThrowers.Feet(trap, Look);
        Assert.NotNull(feet);
        Assert.Equal([1f, -1f], feet.Select(f => f.Y));
    }

    [Fact]
    public void OnlyAShotWithARealDirectionCanFire()
    {
        static Vector3? Read(byte what, Vector3 way)
        {
            var w = new NetWriter();
            w.Byte(what).Single(way.X).Single(way.Y).Single(way.Z);
            var r = new NetReader(w.ToArray());
            return HarpoonWord.Decode(ref r).Looks;
        }

        Assert.Equal(Vector3.UnitX, Read(1, Vector3.UnitX));
        foreach (var way in (Vector3[])[default, new(float.NaN, 0, 0), new(1, float.PositiveInfinity, 0), new(0, 0, float.MaxValue)])
            Assert.Null(Read(1, way));
        Assert.Null(Read(2, Vector3.UnitX));
    }

    [Fact]
    public void WhatNoServerCanMeanIsNothing()
    {
        Assert.False((View() with { Index = 2 }).Sound);
        Assert.False((View() with { Sits = 7 }).Sound);
        Assert.False((View() with { Does = (ThrowerDoes)99 }).Sound);
        Assert.False((View() with { Chained = (ChainDoes)99 }).Sound);
        Assert.False((View() with { Looks = new(float.NaN, 0, 1) }).Sound);
        Assert.False((View() with { Way = default }).Sound);
        Assert.False((View() with { In = float.PositiveInfinity }).Sound);
        Assert.False((View() with { Pivot = new(double.NaN, 0, 0) }).Sound);
    }

    [Fact]
    public void EachThingItDoesHasAStateThatThereIs()
    {
        foreach (var does in Enum.GetValues<ThrowerDoes>())
            foreach (var taken in new[] { false, true })
                for (var t = 0.0; t < 5; t += 0.1)
                {
                    Assert.Contains(HarpoonPlay.Top(does, t, taken), HarpoonPlay.TopStates);
                    foreach (var chain in Enum.GetValues<ChainDoes>()) Assert.Contains(HarpoonPlay.ChainOf(does, t, taken, chain, t, 4), HarpoonPlay.ChainStates);
                }
        foreach (var tied in Enum.GetValues<HuntTied>())
            foreach (var left in new[] { false, true })
                for (var t = -1.0; t < 10; t += 0.5) Assert.Contains(HarpoonBonds.Of(tied, t, 2, left), HarpoonBonds.States);
        // Loaded one sees the bolt in its rail, and asleep nothing of the chain.
        Assert.Equal("chain_rests", HarpoonPlay.ChainOf(ThrowerDoes.Loaded, 1, false, ChainDoes.None, 0, 0));
        Assert.Equal(HarpoonPlay.ChainWaits, HarpoonPlay.ChainOf(ThrowerDoes.Sleeps, 1, false, ChainDoes.None, 0, 0));
    }

    /// <summary>What lies across her has the seconds of her own clips and her side. In her rage its links lie there on after the last one has burst, going dark, and then all is quiet; and nothing stays when that is cut short.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhatLiesAcrossHerGoesWithHer(bool left)
    {
        const double step = 1 / 30.0;
        var (bonds, side) = (new HarpoonBonds(), left ? "_left" : "_right");
        void For(double seconds, HuntTied tied, string shows, float heat = 0)
        {
            for (var t = 0.0; t < seconds; t += step)
            {
                bonds.Step(tied, tied == HuntTied.Lies ? 5 : -1, 2.8, left, heat, step);
                Assert.Equal(shows, bonds.Shows);
            }
        }
        For(1, HuntTied.One, HarpoonBonds.Waits);
        bonds.Step(HuntTied.Falls, 0, 2.8, left, 0, step);
        Assert.Equal("bonds_crash" + side, bonds.Shows);
        For(3, HuntTied.Lies, "bonds_lies" + side);
        Assert.Equal(0, bonds.Light);
        For(3.2, HuntTied.Frees, "bonds_free" + side);
        For(1, HuntTied.None, HarpoonBonds.Waits);

        For(HuntClips.ChainsBurst[^1], HuntTied.Burns, "bonds_burns" + side, 1);
        Assert.Equal(1, bonds.Light);
        For(1, HuntTied.None, "bonds_burns" + side);
        Assert.InRange(bonds.Light, 0.35f, 0.45f);
        For(HarpoonBonds.BurnsFor - HuntClips.ChainsBurst[^1] - 1 - 2 * step, HuntTied.None, "bonds_burns" + side);
        bonds.Step(HuntTied.None, -1, 2.8, left, 0, 3 * step);
        For(1, HuntTied.None, HarpoonBonds.Waits);
        Assert.Equal(0, bonds.Light);

        For(3, HuntTied.Burns, "bonds_burns" + side, 0.5f);
        For(1, HuntTied.None, HarpoonBonds.Waits);
        Assert.Equal(0, bonds.Light);
    }

    /// <summary>What the code asks for by name is there by that name in what is made by art/harpoon; and no number goes farther than its clips.</summary>
    [Fact]
    public void ThrowerChainAndGlowKnowWhatTheyAreTold()
    {
        static System.Text.Json.JsonElement Graph(string file, string name) => AssetAndProjectTests.Blocks(file + ".animations").RootElement.GetProperty("animations").GetProperty(name);
        // One number moves several layers, and what falls or flies only waves at the lengths a bolt can have: the widest of them counts.
        static Dictionary<string, (float Least, float Most)> Numbers(System.Text.Json.JsonElement graph)
        {
            Dictionary<string, (float, float)> all = [];
            void Look(System.Text.Json.JsonElement of)
            {
                if (of.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (var one in of.EnumerateArray()) Look(one);
                    return;
                }
                if (of.ValueKind != System.Text.Json.JsonValueKind.Object) return;
                if (of.TryGetProperty("input", out var input))
                {
                    var at = of.GetProperty("clips").EnumerateObject().Select(c => float.Parse(c.Name, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    var (least, most) = all.GetValueOrDefault(input.GetString()!, (at.Min(), at.Max()));
                    all[input.GetString()!] = (Math.Min(least, at.Min()), Math.Max(most, at.Max()));
                }
                foreach (var one in of.EnumerateObject()) Look(one.Value);
            }
            Look(graph.GetProperty("layers"));
            return all;
        }
        var (top, chain, glow) = (Graph("harpoon-thrower", "harpoon-thrower-moves"), Graph("harpoon-chain", "harpoon-chain-moves"), Graph("harpoon-chain", "harpoon-heat-moves"));
        foreach (var (graph, states) in new[] { (top, HarpoonPlay.TopStates), (chain, HarpoonPlay.ChainStates), (glow, HarpoonPlay.ChainStates) })
            Assert.Equal(states.Order(StringComparer.Ordinal), graph.GetProperty("states").EnumerateObject().Select(s => s.Name).Order(StringComparer.Ordinal));
        foreach (var (kind, moves) in new[] { (HarpoonBonds.Kind, "harpoon-bonds-moves"), (HarpoonBonds.Glow, "harpoon-bonds-heat-moves") })
        {
            Assert.Equal(moves, AssetAndProjectTests.Blocks("harpoon-bonds.creatures").RootElement.GetProperty("creatures").GetProperty(kind).GetProperty("animation").GetString());
            Assert.Equal(HarpoonBonds.States.Order(StringComparer.Ordinal), Graph("harpoon-bonds", moves).GetProperty("states").EnumerateObject().Select(s => s.Name).Order(StringComparer.Ordinal));
        }
        foreach (var kind in HarpoonPlay.Tops) Assert.Equal("harpoon-thrower-moves", AssetAndProjectTests.Blocks("harpoon-thrower.creatures").RootElement.GetProperty("creatures").GetProperty(kind).GetProperty("animation").GetString());
        foreach (var (kind, moves) in new[] { (HarpoonPlay.Chain, "harpoon-chain-moves"), (HarpoonPlay.Glow, "harpoon-heat-moves") }) Assert.Equal(moves, AssetAndProjectTests.Blocks("harpoon-chain.creatures").RootElement.GetProperty("creatures").GetProperty(kind).GetProperty("animation").GetString());

        Assert.Equal([HarpoonPlay.Coil, HarpoonPlay.Tilt, HarpoonPlay.Turn], Numbers(top).Keys.Order(StringComparer.Ordinal));
        Assert.Equal([HarpoonPlay.Long, HarpoonPlay.Slack, HarpoonPlay.Tilt, HarpoonPlay.Turn], Numbers(chain).Keys.Order(StringComparer.Ordinal));
        // The glow has no line but the tight one.
        Assert.Equal([HarpoonPlay.Heat, HarpoonPlay.Long, HarpoonPlay.Tilt, HarpoonPlay.Turn], Numbers(glow).Keys.Order(StringComparer.Ordinal));
        Assert.Equal((ChainNumbers.RestsIn, ChainNumbers.ChainLong), Numbers(chain)[HarpoonPlay.Long]);
        Assert.Equal((0, ChainNumbers.HangsMost), Numbers(chain)[HarpoonPlay.Slack]);
        Assert.Equal((0, 1), Numbers(top)[HarpoonPlay.Coil]);
        Assert.Equal((0, 1), Numbers(glow)[HarpoonPlay.Heat]);
        foreach (var graph in new[] { top, chain, glow })
        {
            var (least, most) = Numbers(graph)[HarpoonPlay.Tilt];
            Assert.True(least <= ChainNumbers.TiltsLeast && most >= ChainNumbers.TiltsMost, $"{least} to {most}");
        }
        // And what they are made of is cooked: each step once, a skeleton before what hangs on it.
        using var recipe = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "assets", "cook.json")));
        var steps = recipe.RootElement.GetProperty("steps").EnumerateArray().Select(s => s.GetRawText()).Where(s => s.Contains("models/harpoon/", StringComparison.Ordinal)).ToList();
        Assert.Equal(11, steps.Count);
        foreach (var model in new[] { "chain", "heat", "thrower", "bonds", "bonds_heat" }) Assert.Single(steps, s => s.Contains($"\"models/harpoon/{model}\"", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------------------------------------- where the chain is

    /// <summary>Where the point of the bolt is with these numbers, from the pivot: as the clips have it, the chain runs a hand's breadth over the line and the bolt hangs on its end.</summary>
    private static Vector3 Ends((float Turn, float Tilt) lies, float far, float ahead)
    {
        var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, ahead + lies.Turn * MathF.PI / 180) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, -lies.Tilt * MathF.PI / 180);
        return Vector3.Transform(new Vector3(0, ChainNumbers.RunsHigh, far), turned);
    }

    [Fact]
    public void TheBoltEndsWhereItShall()
    {
        foreach (var ahead in new[] { 0, 1.2f, -2.8f })
            foreach (var bolt in new[] { ChainNumbers.BoltLong, ChainNumbers.BoltLong - ChainNumbers.BoltIn })
                for (var i = 0; i < 40; i++)
                {
                    var end = Way(i * 0.6f, -0.2f + i * 0.035f) * (3 + i * 1.1f);
                    var line = ChainDrawn.Line(end, ahead, bolt);
                    Assert.InRange((Ends((line.Turn, line.Tilt), line.Long + bolt, ahead) - end).Length(), 0, 0.02);
                    Assert.InRange(line.Turn, -180, 180);
                }
    }

    private WorldPosition? _her;
    private ChainPicture Picture() => new((_, _) => _her);
    private static Vector3 Off(WorldPosition at) => new((float)(at.X - Pivot.X), (float)(at.Y - Pivot.Y), (float)(at.Z - Pivot.Z));
    private static WorldPosition At(Vector3 off) => new(Pivot.X + off.X, Pivot.Y + off.Y, Pivot.Z + off.Z);

    private static Vector3 End(ChainDrawn drawn, float ahead, float bolt) => Ends(drawn.Lies, drawn.Long + bolt, ahead);

    [Fact]
    public void OnesOwnShotFliesAtOnceAndGoesOverIntoHer()
    {
        var picture = Picture();
        var view = View() with { Own = true, Taken = true, Shot = 4 };
        picture.Hears(view, 10);
        picture.Looks(view.Looks);
        Assert.Equal(ChainNumbers.RestsIn, picture.Of(10.01)!.Value.Long);
        picture.Shoots(view.Looks, 10.02);
        Assert.True(picture.Waits(10.03));
        // In its first picture it lies where it lay in the rail.
        var (rests, leaves) = (picture.Of(10.01)!.Value, picture.Of(10.0201)!.Value);
        Assert.InRange((End(leaves, view.Ahead, ChainNumbers.BoltLong) - End(rests, view.Ahead, ChainNumbers.BoltLong)).Length(), 0, 0.02);
        // A tenth of a second later, and the server hasn't said a word yet: nine metres out.
        var bolt = ChainBolt.Shot(default, view.Looks);
        Assert.InRange((End(picture.Of(10.12)!.Value, view.Ahead, ChainNumbers.BoltLong) - bolt.At(0.1)).Length(), 0, 0.05);
        // It hears the shot itself, then that it is home. From there on the end is on her, wherever she is drawn.
        picture.Hears(view with { Does = ThrowerDoes.Shoots, Chained = ChainDoes.Flies, Shot = 5, Way = bolt.Way, ChainIn = 0.02f }, 10.15);
        Assert.InRange((End(picture.Of(10.22)!.Value, view.Ahead, ChainNumbers.BoltLong) - bolt.At(0.2)).Length(), 0, 0.05);
        _her = At(bolt.At(0.33) + new Vector3(0.5f, 0.3f, 0));
        picture.Hears(view with { Does = ThrowerDoes.Holds, Chained = ChainDoes.Snaps, Shot = 5, Sits = 3 }, 10.36);
        Assert.False(picture.Waits(10.36));
        var before = End(picture.Of(10.361)!.Value, view.Ahead, ChainNumbers.BoltLong - ChainNumbers.BoltIn);
        for (var t = 10.361; t < 10.5; t += 1 / 60.0) _ = picture.Of(t);
        var home = End(picture.Of(10.5)!.Value, view.Ahead, ChainNumbers.BoltLong - ChainNumbers.BoltIn);
        Assert.InRange((home - Off(_her!.Value)).Length(), 0, 0.05);
        Assert.InRange((before - home).Length(), 0, 14);
        _her = At(Off(_her.Value) + new Vector3(3, 2, 1));
        Assert.InRange((End(picture.Of(10.52)!.Value, view.Ahead, ChainNumbers.BoltLong - ChainNumbers.BoltIn) - Off(_her.Value)).Length(), 0, 0.05);
        // A picture without her: it stays where it was.
        var last = _her.Value;
        _her = null;
        Assert.InRange((End(picture.Of(10.54)!.Value, view.Ahead, ChainNumbers.BoltLong - ChainNumbers.BoltIn) - Off(last)).Length(), 0, 0.05);
    }

    [Fact]
    public void AShotTheServerNeverHeardOfLiesInItsRailAgain()
    {
        var picture = Picture();
        var view = View() with { Own = true, Taken = true };
        picture.Hears(view, 5);
        picture.Shoots(view.Looks, 5);
        Assert.True(picture.Of(5.3)!.Value.Long > 15);
        picture.Hears(view with { In = 1 }, 6);
        Assert.False(picture.Waits(5 + ChainPicture.OwnWaits));
        Assert.Equal(ChainNumbers.RestsIn, picture.Of(5 + ChainPicture.OwnWaits + 0.01)!.Value.Long);
    }

    [Fact]
    public void AMissFallsToTheGroundAndIsDrawnIn()
    {
        var picture = Picture();
        var ended = Way(0.3f, 0.35f) * 44;
        picture.Hears(View("Rewinds", "Falls") with { Ended = ended, Under = -1.8f }, 0);
        Assert.InRange((End(picture.Of(0.01)!.Value, 0.7f, ChainNumbers.BoltLong) - ended).Length(), 0, 0.3);
        // It falls while it comes in: the next bolt has to be in its place soon.
        var down = End(picture.Of(0.3)!.Value, 0.7f, ChainNumbers.BoltLong);
        Assert.InRange((down - ended with { Y = 0 }).Length() - Math.Abs(down.Y), -0.5, 0.5);
        Assert.True(down.Y < ended.Y - 1);
        var longest = picture.Of(0.4)!.Value.Long;
        for (var t = 0.42; t < HarpoonPlay.HomeIn; t += 0.02)
        {
            var now = picture.Of(t)!.Value;
            Assert.True(now.Long <= longest + 0.01f);
            Assert.InRange(now.Slack, 0, 1);
            longest = now.Long;
        }
        Assert.InRange(longest, ChainNumbers.RestsIn, 2);
        // Then it lies the way the thrower points, as any other.
        var rests = picture.Of(HarpoonPlay.HomeIn + 0.02)!.Value;
        Assert.Equal((ChainNumbers.RestsIn, rests.Aims), (rests.Long, rests.Lies));
        Assert.True(Math.Abs(rests.Aims.Turn) > 5);
    }

    [Fact]
    public void ABurstChainStrikesWhereTheServerSaysItDoes()
    {
        var picture = Picture();
        var strip = Way(-1.1f, 0);
        picture.Hears(View("Breaks", "Whips") with { Strip = strip }, 0);
        // First it stands up over the strip.
        var rears = End(picture.Of(ChainNumbers.WhipSign - 0.05)!.Value, 0.7f, ChainNumbers.BoltLong);
        Assert.InRange(rears.Y, 3, 6);
        Assert.True(Vector3.Dot(Vector3.Normalize(rears with { Y = 0 }), strip) > 0.95);
        for (var share = 0.4; share <= 1; share += 0.2)
        {
            // Its end is where the blow is by then (HuntMind.Whips), or not far behind it.
            var end = End(picture.Of(ChainNumbers.WhipSign + ChainNumbers.WhipGoes * share)!.Value, 0.7f, ChainNumbers.BoltLong);
            Assert.InRange(Vector3.Dot(end, strip) - ChainNumbers.WhipLong * share, -3, 3);
        }
        var lies = End(picture.Of(ChainNumbers.WhipSign + ChainNumbers.WhipGoes + 0.2)!.Value, 0.7f, ChainNumbers.BoltLong);
        Assert.InRange((lies - (strip * ChainNumbers.WhipLong - Vector3.UnitY * ChainNumbers.PivotHigh)).Length(), 0, 0.2);
    }

    /// <summary>The drum turns with what goes out and comes in, and never faster than somebody could wind it.</summary>
    [Fact]
    public void TheDrumWindsInWhatIsOut()
    {
        var picture = Picture();
        picture.Hears(View("Loaded") with { Taken = true }, 0);
        Assert.Equal(1, picture.Of(0.01)!.Value.Coil);
        picture.Hears(View("Shoots", "Flies") with { Taken = true, Shot = 1 }, 0.1);
        var out_ = picture.Of(0.5)!.Value;
        Assert.InRange(out_.Coil, 0.1f, 0.35f);
        Assert.Equal(1 - out_.Long / ChainNumbers.ChainLong, out_.Coil, 0.001f);
        // It is torn off: a new one is wound up, turn by turn.
        picture.Hears(View("Folds", "None"), 0.52);
        var was = out_.Coil;
        for (var t = 0.52; t < 1.6; t += 0.02)
        {
            var now = picture.Of(t)!.Value.Coil;
            Assert.InRange(now - was, 0, 0.035f);
            was = now;
        }
        Assert.Equal(1, was);
        // On one that is smashed there is nobody to wind it.
        picture.Hears(View("Shoots", "Flies") with { Shot = 2 }, 2);
        var left = picture.Of(2.4)!.Value.Coil;
        picture.Hears(View("Breaks", "Whips"), 2.41);
        for (var t = 2.42; t < 4; t += 0.05) Assert.InRange(picture.Of(t)!.Value.Coil, 0, left + 0.001f);
    }

    /// <summary>What only falls is drawn in over the ground. What tears or melts keeps the line it had, for the pieces fall by its clip.</summary>
    [Fact]
    public void WhatFallsIsDrawnInAndWhatTearsStaysWhereItWas()
    {
        foreach (var how in new[] { "Drops", "Tears", "Melts" })
        {
            var picture = Picture();
            _her = At(new(6, 0.4f, 14));
            picture.Hears(View("Holds", "Binds") with { Heat = 1, Pull = 1 }, 0);
            var was = picture.Of(0.5)!.Value;
            Assert.InRange((End(was, 0.7f, ChainNumbers.BoltLong - ChainNumbers.BoltIn) - Off(_her.Value)).Length(), 0, 0.05);
            // Hot it is as tight as can be, for the glow on it has no other line.
            Assert.Equal(0, was.Slack);
            picture.Hears(View("Holds", how) with { Heat = how == "Melts" ? 1 : 0 }, 0.51);
            _her = At(new(-9, 12, 3));
            var first = picture.Of(0.52)!.Value;
            Assert.InRange(first.Long - was.Long, -0.1f, 0.1f);
            for (var t = 0.54; t < 0.5 + HarpoonPlay.DropsFor; t += 0.02)
            {
                var now = picture.Of(t)!.Value;
                if (how != "Drops") Assert.Equal((was.Lies, was.Long, 0f), (now.Lies, now.Long, now.Slack));
                else Assert.True(End(now, 0.7f, ChainNumbers.BoltLong - ChainNumbers.BoltIn).Y > -ChainNumbers.PivotHigh - 0.1f && now.Long <= was.Long + 0.1f);
            }
            if (how == "Drops") Assert.InRange(picture.Of(0.5 + HarpoonPlay.DropsFor)!.Value.Long, ChainNumbers.RestsIn, 1.5f);
        }
    }

    /// <summary>Whoever takes it, leaves it or is held by it: the thrower comes round to that and never jumps. Folded it stands as it came.</summary>
    [Fact]
    public void AThrowerNeverJumpsRound()
    {
        var picture = Picture();
        _her = At(new(-14, 9, 6));
        var (clock, was) = (0.0, (Turn: 0f, Tilt: 0f));
        void Goes(HarpoonView view, double seconds)
        {
            picture.Hears(view, clock);
            for (var end = clock + seconds; clock < end;)
            {
                clock += 1 / 60.0;
                var now = picture.Of(clock)!.Value.Aims;
                if (clock > 0.02) Assert.True(Math.Abs(ChainPicture.Round(now.Turn - was.Turn)) < 22 && Math.Abs(now.Tilt - was.Tilt) < 8, $"{clock:0.00}: {was} to {now}, {view.Does}, {view.Chained}");
                was = now;
            }
        }
        Goes(View("Wakes"), 1.6);
        Assert.Equal((0f, 0f), was);
        Goes(View("Stands"), 1);
        Assert.Equal((0f, 0f), was);
        Goes(View("Loaded") with { Taken = true, Looks = Way(2.4f, 0.7f) }, 1.5);
        Assert.InRange(was.Tilt, 30, 50);
        var aimed = was;
        Goes(View("Loaded") with { Looks = Way(2.4f, 0.7f) }, 0.5);
        Assert.Equal(aimed, was);
        Goes(View("Holds", "Holds") with { Taken = true, Looks = Way(2.4f, 0.7f), Shot = 1 }, 2);
        var held = was;
        Goes(View("Holds", "Tears") with { Looks = Way(2.4f, 0.7f), Shot = 1 }, 1);
        Assert.Equal(held, was);
        Goes(View("Folds") with { Looks = Way(2.4f, 0.7f), Shot = 1 }, ChainNumbers.Folds);
        Assert.InRange(Math.Abs(was.Turn) + Math.Abs(was.Tilt), 0, 1);
    }

    [Fact]
    public void WithoutAWordItIsGone()
    {
        var picture = Picture();
        Assert.Null(picture.Of(0));
        picture.Hears(View(), 1);
        Assert.NotNull(picture.Of(1 + ChainPicture.Silence - 0.1));
        Assert.Null(picture.Of(1 + ChainPicture.Silence + 0.1));
        Assert.Null(picture.Stands(1 + ChainPicture.Silence + 0.1));
        picture.Hears(View(), 10);
        picture.Hears(View() with { Over = true }, 11);
        Assert.Null(picture.Now(11));
    }

    [Fact]
    public void SomebodyElsesThrowerTurnsSmoothlyAndOnesOwnAtOnce()
    {
        var picture = Picture();
        var view = View(ahead: 0) with { Looks = Way(0, 0.2f), Taken = true };
        picture.Hears(view, 0);
        var first = picture.Of(0.01)!.Value.Aims.Turn;
        picture.Hears(view with { Looks = Way(0.5f, 0.2f) }, 0.02);
        var (was, most) = (first, 0f);
        for (var t = 0.01 + 1 / 60.0; t < 0.8; t += 1 / 60.0)
        {
            var now = picture.Of(t)!.Value.Aims.Turn;
            most = Math.Max(most, Math.Abs(now - was));
            was = now;
        }
        Assert.InRange(was - first, 26, 31);
        Assert.InRange(most, 0.5, 5);
        // Their own: the picture they look at and the thrower are one.
        picture.Hears(view with { Own = true }, 1);
        picture.Looks(Way(-0.6f, 0.2f));
        var angles = ChainPicture.Angles(ChainBolt.Points(Way(-0.6f, 0.2f)), 0);
        Assert.Equal(angles.Turn, picture.Of(1.02)!.Value.Aims.Turn, 0.01f);
    }

    // ------------------------------------------------------------------------------------------------- the glint, the view

    [Fact]
    public void TheGlintIsThereWhereABoltHolds()
    {
        // She flies across, 25 m away and 12 m up. A look that leads her by the way of the bolt holds, one straight at her tail end doesn't.
        var (her, goes) = (new Vector3(4, 12, 25), new Vector3(24, 0, 0));
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        Vector3 Looks(Vector3 at)
        {
            // The view is beside the thrower and over it.
            return ChainBolt.LooksFor(Vector3.Normalize(at));
        }
        var takes = her.Length() / ChainNumbers.BoltFast;
        Assert.InRange(ChainPicture.Would(Looks(her + goes * takes), her, turn, goes), 0, ChainHold.All.Count - 1);
        Assert.Equal(-1, ChainPicture.Would(Looks(her - goes * 0.35f), her, turn, goes));
        Assert.Equal(-1, ChainPicture.Would(Looks(her + Vector3.UnitY * 9), her, turn, goes));
        // And none for one that is too far away.
        Assert.Equal(-1, ChainPicture.Would(Looks(her * 2.2f), her * 2.2f, turn, Vector3.Zero));
    }

    [Fact]
    public void TheViewHangsOnTheirOwnBodyAndIsWhereTheBoltReckonsWithIt()
    {
        var sees = HarpoonsSeen.Sees;
        var profile = sees.Profile!;
        Assert.Equal(EntityId.None, profile.Follow);
        Assert.True(sees.Duration.TotalSeconds > ChainNumbers.StandsMost && profile.Closer!.LeastMetres < profile.Distance);
        foreach (var ahead in new[] { 0, 0.9f, -2.2f })
            foreach (var looks in new[] { Way(0.4f, 0), Way(-2, 0.6f), Way(3, 1.2f) })
            {
                // As their body stands at the thrower, and as Kiln places the view: round a point in the axes of that body, and back along the look.
                var (at, turn) = ChainPicture.Stands(ChainPicture.Angles(ChainBolt.Points(looks), ahead).Turn);
                var stands = Quaternion.CreateFromAxisAngle(Vector3.UnitY, ahead);
                var eye = Vector3.UnitY * -ChainNumbers.PivotHigh + Vector3.Transform(at, stands) + Vector3.Transform(profile.OffsetLocal, stands * turn) - looks * profile.Distance;
                Assert.InRange((eye - ChainBolt.Eye(looks)).Length(), 0, 0.001);
            }
    }

    [Fact]
    public void TheKeyThatTookItDoesNotLetGoOfIt()
    {
        var keys = new HarpoonKeys();
        Assert.Equal(HarpoonKey.None, keys.Step(false, false, false, true, false));
        // Still down as they stand there.
        Assert.Equal(HarpoonKey.None, keys.Step(true, false, true, true, false));
        Assert.Equal(HarpoonKey.None, keys.Step(true, true, true, true, false));
        Assert.Equal(HarpoonKey.None, keys.Step(true, true, false, false, false));
        Assert.Equal(HarpoonKey.Shoots, keys.Step(true, true, true, false, false));
        // Held down it shoots once; and with no bolt in it not at all.
        Assert.Equal(HarpoonKey.None, keys.Step(true, true, true, false, false));
        Assert.Equal(HarpoonKey.None, keys.Step(true, false, false, false, false));
        Assert.Equal(HarpoonKey.None, keys.Step(true, false, true, false, false));
        Assert.Equal(HarpoonKey.LetsGo, keys.Step(true, false, true, true, false));
        Assert.Equal(HarpoonKey.KeepInteractUp, keys.Step(false, false, true, true, false));
        keys.Step(true, true, false, false, false);
        Assert.Equal(HarpoonKey.LetsGo, keys.Step(true, true, false, false, true));
    }

    [Fact]
    public void HeldInteractCannotReachThePromptAfterLettingGo()
    {
        // 60 input samples a second. The client leaves at the press, the server hears it
        // later and the prompt can return before the player has lifted the button.
        for (int delay = 0; delay <= 15; delay++)
        for (int held = 6; held <= 60; held++)
        {
            var keys = new HarpoonKeys();
            keys.Step(true, false, false, false, false);
            Assert.Equal(HarpoonKey.LetsGo, keys.Step(true, false, false, true, false));
            for (int tick = 1; tick < held; tick++)
            {
                keys.Away(tick < delay);
                var action = keys.Step(false, false, false, true, false);
                Assert.Equal(HarpoonKey.KeepInteractUp, action);
            }
            Assert.Equal(HarpoonKey.None, keys.Step(false, false, false, false, false));
            Assert.Equal(HarpoonKey.None, keys.Step(false, false, false, true, false));
        }
    }

    [Fact]
    public void InteractStaysUpOnAnAutomaticReleaseAndWorksAfterAMenu()
    {
        var keys = new HarpoonKeys();
        // A thrower breaks while the button that took hold is still down.
        keys.Step(true, false, false, true, false);
        keys.Away(false);
        Assert.Equal(HarpoonKey.KeepInteractUp, keys.Step(false, false, false, true, false));
        Assert.Equal(HarpoonKey.None, keys.Step(false, false, false, false, false));
        Assert.Equal(HarpoonKey.None, keys.Step(true, true, false, false, false));
        keys.Away(true);
        // The first new Interact after closing a menu still leaves, even during reload.
        Assert.Equal(HarpoonKey.LetsGo, keys.Step(true, false, false, true, false));
    }

    [Fact]
    public void OnlyAFreeOneHasASign()
    {
        var eye = new WorldPosition(Pivot.X + 30, Pivot.Y, Pivot.Z);
        Assert.Single(HarpoonPanel.Signs([View("Stands"), null, View("Broken"), View("Sleeps"), View() with { Taken = true }], eye));
        Assert.Empty(HarpoonPanel.Signs([View("Stands")], new(Pivot.X + 70, Pivot.Y, Pivot.Z)));
        foreach (var language in new[] { "en", "de", "fr" })
        {
            foreach (var key in new[] { "harpoon/sign", "harpoon/shoot", "prompt/harpoon" }) Assert.NotEqual(key, Texts.Get(language, key));
            Assert.InRange(System.Text.Encoding.UTF8.GetByteCount(Texts.Get(language, "prompt/harpoon")), 1, 63);
        }
    }
}
