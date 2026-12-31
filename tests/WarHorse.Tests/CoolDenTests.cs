// SPDX-License-Identifier: MIT
using Kiln;
using Kiln.TestKit;
using Xunit;

namespace WarHorse.Tests;

public sealed class CoolDenTests
{
    [Fact]
    public void LiveRockUsesTheCellAndTheMinedItemAndRejectsBuildingMaterials()
    {
        using var kiln = new KilnHarness();
        var mod = Stand.Start(kiln);
        var host = new LiveWild(new LiveWorld(null!, mod.Context.Log), null!, mod.Context.Log);
        kiln.VoxelMaterials.Add(42, "TerrainStoneSteppesLimestone", new ItemId(3445636557))
            .Add(109, "TerrainAncientLandStoneBasalt", new ItemId(2851443310))
            .Add(129, "WoodRough", new ItemId(3445636557));
        uint Read(ushort voxel)
        {
            kiln.Queries.Voxels = _ => FakeVoxelAnswer.Hit(new(5371, 902, 2591.5), 0x2f2607aa, voxel);
            (Probe Found, WorldPosition At, uint Item) answer = default;
            Assert.True(SpinWait.SpinUntil(() =>
            {
                kiln.Step();
                answer = kiln.As(mod, () => host.Rock(new(5371, 902, 2595), new(5371, 902, 2588)));
                return answer.Found != Probe.Later;
            }, 10000), kiln.DumpLogs());
            Assert.Equal(Probe.Yes, answer.Found);
            return answer.Item;
        }
        Assert.Equal(3445636557u, Read(0xfa2a));
        Assert.Equal(2851443310u, Read(0x896d));
        Assert.Equal(0u, Read(0xff81));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-90, -1)]
    [InlineData(180, -1)]
    public void MarkersFollowTheRockOnEitherHand(double yaw, int side)
    {
        var site = new DenSite(new(5310, 920, 2590), yaw, side, 12, 0, false);
        var den = new Den(site, site.At(3), site.At(3, 0, 3), site.At(-1, 12), 3, new double[,] { { 0, 1 }, { 1, 2 }, { 2, 3 } });
        Assert.Equal(3, site.Across(den.Seam), 6);
        Assert.Equal(2, site.Out(den.Seam), 6);
        Assert.Equal(926, den.Seam.Y);
        Assert.Equal(1, site.Out(den.Wall(1.5, 4.5)), 6);
    }

    [Fact]
    public void AHomeIsKnownAgainByThePlaceWhereTheRayMetTheGround()
    {
        using var both = TwoMounts.Load();
        var life = Mounts.Find("salamander")!.Wild!.Cools!;
        foreach (var site in life.Sites)
        {
            var home = life.Home(site);
            Assert.Same(site, life.At(new(home.X + 0.01, home.Z)));
            Assert.Null(life.At(new(home.X + 2, home.Z)));
        }
    }

    /// <summary>Read in the game's terrain: the limestone dens lie in the Steppes, the basalt ones in the Ancient Land.</summary>
    [Fact]
    public void EachDenHasOneCoatForGood()
    {
        using var both = TwoMounts.Load();
        var wild = Mounts.Find("salamander")!.Wild!;
        string[] coats = ["salamander-ember", "salamander-ash"];
        Assert.Equal(coats, Mounts.Find("salamander")!.WildCoats);
        foreach (var site in wild.Cools!.Sites)
        {
            var home = site.Old ? Biome.AncientLand : Biome.Steppes;
            Assert.True(wild.Likes(home) > 0);
            var plan = HerdPlan.Of(22, HerdSquare.Of(wild.Cools.Home(site), wild.Map));
            for (var turn = 0; turn < 12; turn++) Assert.Equal(coats[site.Old ? 1 : 0], plan.Horse(0, turn, wild.CoatsIn(home, coats)).Coat);
        }
    }

    /// <summary>A crack under the seam: the den stays, and the drops fall where they used to.</summary>
    [Fact]
    public void NoGroundUnderTheSeamSpoilsNoDen()
    {
        using var both = TwoMounts.Load();
        var wild = Mounts.Find("salamander")!.Wild!;
        foreach (var crack in new[] { false, true })
        {
            var site = wild.Cools!.Sites[0];
            var survey = new DenSurvey(site, wild);
            var left = 40;
            Assert.Equal(Probe.Yes, survey.Step(new Cliff(site, wild.Cools) { Loaded = true, Crack = crack }, ref left));
            Assert.Equal(crack ? survey.Found!.Pool : site.At(wild.Cools.Drip, 0, wild.Cools.Width), survey.Found!.Puddle);
        }
    }

    private sealed class Cliff(DenSite site, CoolLife life) : ISpotHost, IDenGround
    {
        internal bool Loaded, Dug, Built, Base, Crack;
        internal int Rays;
        public bool NearPlace(uint tag, WorldPosition at, double range) => tag == site.Place;
        public double Likes(Flat at, WildLife who) => life.Home(site) == at ? 1 : 0;
        public bool Taken(Flat at, WildLife who) => Base;
        public bool Water(WorldPosition at) => false;
        public double? Depth(WorldPosition at) => 0;
        public (Probe, WorldPosition, bool) Top(Flat at, double from, double down, WildLife who, MakesDo? makesDo = null)
        {
            Rays++;
            if (Crack && site.Out(new(at.X, 0, at.Z)) is > 0 and < 1) return (Probe.No, default, false);
            var y = site.Foot.Y + (from > site.Foot.Y + life.High ? site.Height : 0);
            if (Dug && at.To(life.Home(site)) > 1) y -= 3;
            return (Probe.Yes, new(at.X, y, at.Z), true);
        }
        public (Probe, WorldPosition, uint) Rock(WorldPosition from, WorldPosition to)
        {
            Rays++;
            return (Loaded ? Probe.Yes : Probe.Later, site.Foot with { Y = from.Y }, Built ? 0u : site.Old ? life.Basalt : life.Limestone);
        }
    }

    [Fact]
    public void TheSearchWaitsForTheRockChecksTheShelfAndRemembersTheRealStone()
    {
        using var both = TwoMounts.Load();
        var wild = Mounts.Find("salamander")!.Wild!;
        var life = wild.Cools!;
        foreach (var site in life.Sites)
        {
            var host = new Cliff(site, life);
            var square = HerdSquare.Of(life.Home(site), wild.Map);
            var plan = HerdPlan.Of(22, square);
            var look = new SpotSearch(plan, 1);
            for (var i = 0; i < 15 && !look.Over; i++)
            {
                host.Rays = 0;
                if (i == 5) { Assert.False(look.Over); host.Loaded = true; }
                Assert.Equal(look.Step(host, 3), host.Rays);
                Assert.InRange(host.Rays, 0, 3);
            }
            Assert.True(look.Over);
            Assert.Equal(site.At(life.Out), look.Found);
            var book = new HerdBook(new WildRecord { World = 22 });
            book.Found(square, look.Found!.Value, look.Likes, look.At + 1);
            Assert.Equal(look.Found, book.Home(plan, 1));
            Assert.StartsWith(wild.Map + ":", Assert.Single(book.Record.Herds).Key);
            var deal = plan.Horse(0, 0, ["salamander-ember"]);
            Assert.Equal(HorseGifts.Deal(deal.Seed, wild.LeadBetter + (site.Old ? life.Better : 0)), deal.Gifts);
            foreach (var bad in new[] { new Cliff(site, life) { Base = true }, new Cliff(site, life) { Loaded = true, Built = true }, new Cliff(site, life) { Dug = true } })
            {
                var miss = new SpotSearch(plan, 1);
                for (int i = 0; i < 10 && !miss.Over; i++) miss.Step(bad, 5);
                Assert.True(miss.Over);
                Assert.Null(miss.Found);
            }
        }
    }
}
