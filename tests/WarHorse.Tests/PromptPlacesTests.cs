// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>"Press E" is where one gets on: at the saddle, on the side the player stands, and beside a dragon's neck.</summary>
public sealed class PromptPlacesTests
{
    public static TheoryData<string> Animals => [.. Mounts.All.Select(mount => mount.Key)];

    private static readonly Quaternion[] s_turns =
    [
        Quaternion.Identity, Quaternion.CreateFromAxisAngle(Vector3.UnitY, 2.2f), Quaternion.CreateFromYawPitchRoll(-1.1f, 0.35f, 0), Quaternion.CreateFromYawPitchRoll(3, -0.3f, 0.12f),
    ];

    private static float Along(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>Kiln places it: 80 bytes, the prompt behind the health bar.</summary>
    [Fact]
    public void TheNotesOfTheGameAreReadAsTheyLie()
    {
        Assert.Equal((80, 40, 52), (Unsafe.SizeOf<PromptPlaces.Offsets>(), (int)Marshal.OffsetOf<PromptPlaces.Offsets>("OnIt"), (int)Marshal.OffsetOf<PromptPlaces.Offsets>("InWorld")));
        Assert.Equal((52, 40), (Unsafe.SizeOf<PromptPlaces.Picture>(), (int)Marshal.OffsetOf<PromptPlaces.Picture>("Scale")));
        PromptPlaces.Picture drawn = new() { Stance = new() { X = (long)(1000.5 * HorseSprings.Stance.One), Y = 0, Z = -(long)(2000.25 * HorseSprings.Stance.One), Turn = Quaternion.Identity }, Scale = Vector3.One };
        Assert.True(drawn.Sound);
        Assert.True(Vector3.Distance(new(1.5f, 2, -1), drawn.From(new(1002, 2, -2001.25))) < 0.001f);
        Assert.False((drawn with { Scale = default }).Sound);
    }

    [Theory, MemberData(nameof(Animals))]
    public void ItIsAtTheSaddleOnTheSideThePlayerStands(string animal)
    {
        var mount = Mounts.All.Single(one => one.Key == animal);
        var (seat, spots) = (mount.Times.Seat.Position, PromptSpots.Of(mount));
        foreach (var turn in s_turns)
            foreach (var size in (float[])[1, 0.8f, 1.25f])
                foreach (var ahead in (float[])[-1.5f, 0, 1.5f])
                    foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
                    {
                        Vector3 stands = new(Sides.Out(side) * 1.4f, 0, ahead);
                        var at = Vector3.Transform(spots.For(turn, new(size), Vector3.Transform(stands, turn), default), Quaternion.Inverse(turn)) / size;
                        // As high as the saddle and as far ahead, however the animal stands; and on the side the server lets them get on from.
                        Assert.InRange(Vector3.Distance(at, seat), 0.2f, 0.5f);
                        Assert.Equal((seat.Y, seat.Z), (at.Y, at.Z), new Near());
                        Assert.Equal(side, Sides.Of(stands));
                        Assert.Equal(Sides.Out(side), Math.Sign(at.X));
                    }
        // Nobody knows where the player is: the near side.
        Assert.True(spots.For(Quaternion.Identity, Vector3.One, null, default).X < 0);
    }

    /// <summary>Its back is 43 cm lower while it holds its shoulder down (nest clips, joint saddle), and that is where one gets on then.</summary>
    [Fact]
    public void WhereItHoldsItsShoulderDownThePromptGoesDownWithIt()
    {
        using var both = TwoMounts.Load();
        var mount = Mounts.Find("gryphon")!;
        EntityId ann = new(16), body = new(200);
        var reach = new FakeReach
        {
            Places = { [body] = new(default, Quaternion.Identity, Vector3.One) }, People = { [ann] = (new(-1.7, 0, 0), default) },
            Lit = { [body] = new(mount, "prompt/get-on", ann) { Plays = true } },
        };
        reach.Steps();
        var part = reach.Picks.Of(ann)!.Value.Part;
        var spots = PromptSpots.Of(mount, part);
        foreach (var at in new[] { spots.Left, spots.Right })
        {
            Assert.Equal(0.77f, at.Y, 2);
            Assert.InRange(Vector3.Distance(at, new(0.058f, 0.771f, 0.115f)), 0.2f, 0.5f);
        }
        Assert.True(spots.Left.X < 0 && spots.Right.X > 0);
        // Nobody else's get-on goes down: a tame one stands.
        reach.Lit[body] = new(mount, "prompt/ride", default);
        reach.Steps(PromptReach.LooksEvery + 1);
        Assert.Equal(PromptPart.Saddle, reach.Picks.Of(ann)!.Value.Part);
        foreach (var other in Mounts.All.Where(one => one != mount)) Assert.Equal(PromptSpots.Of(other), PromptSpots.Of(other, PromptPart.Low));
    }

    private sealed class Near : IEqualityComparer<(float, float)>
    {
        public bool Equals((float, float) a, (float, float) b) => Math.Abs(a.Item1 - b.Item1) < 0.001f && Math.Abs(a.Item2 - b.Item2) < 0.001f;
        public int GetHashCode((float, float) one) => 0;
    }

    /// <summary>Whoever stands in front of it and shifts their feet doesn't see it jump; whoever walks round it sees it change sides once.</summary>
    [Fact]
    public void ItChangesSidesOnceAsOneWalksRound()
    {
        var spots = PromptSpots.Of(Mounts.Default);
        Vector3 at = default;
        var changes = 0;
        void Stands(float x, float z)
        {
            var next = spots.For(Quaternion.Identity, Vector3.One, new(x, 0, z), at);
            if (at != default && next != at) changes++;
            at = next;
        }

        for (var i = 0; i < 200; i++) Stands(i % 2 == 0 ? -0.1f : 0.1f, 1.8f);
        Assert.Equal(0, changes);
        for (var i = 0; i <= 180; i++) Stands(1.8f * MathF.Sin((i - 90) * MathF.PI / 180), 1.8f * MathF.Cos((i - 90) * MathF.PI / 180));
        Assert.Equal((1, 1), (changes, Math.Sign(at.X)));
    }

    /// <summary>An animal that stands still is written once and then left alone; one that turns is written anew.</summary>
    [Fact]
    public void ItIsWrittenOnlyWhereItChanges()
    {
        PromptPlaces.Offsets there = new() { BarOnIt = new(0, 1.8f, 0), OnIt = new(0, 0.81f, 0), Turn = Quaternion.Identity };
        Assert.True(there.Puts(new(-0.35f, 1.56f, 0.23f)));
        Assert.Equal((default, new(-0.35f, 1.56f, 0.23f), new(0, 1.8f, 0), Quaternion.Identity), (there.OnIt, there.InWorld, there.BarOnIt, there.Turn));
        Assert.False(there.Puts(new(-0.35f, 1.561f, 0.23f)));
        Assert.True(there.Puts(new(0.35f, 1.56f, 0.23f)));
    }

    /// <summary>On the dragon it is beside her neck, from wherever one sees it: where the walk to her ends, on the side that is nearer. Hers is 3 to 4 m ahead of her middle.</summary>
    [Theory, InlineData(1), InlineData(0.6f), InlineData(1.4f)]
    public void OnTheDragonItIsBesideHerNeck(float size)
    {
        foreach (var turn in s_turns)
        {
            Vector3 See(Vector3 from) => Vector3.Transform(PromptSpots.Dragon.For(turn, new(size), Vector3.Transform(from * size, turn), default), Quaternion.Inverse(turn)) / size;
            foreach (var side in (MountSide[])[MountSide.Left, MountSide.Right])
            {
                var stand = ClimbsOnWay.Stand(side);
                var at = See(new(stand.X + Sides.Out(side) * 0.3f, 0, stand.Y));
                Assert.InRange(Along(at, new(stand.X, 0, stand.Y)), 0, 0.01f);
                Assert.InRange(at.Y, 0.8f, 1.5f);
            }
            // At her flank and behind her: it is ahead, at her neck, and not where they stand.
            Assert.All((Vector3[])[new(-3, 0, 0), new(3, 0, 0), new(0, 0, -4)], from => Assert.True(See(from).Z > 2.5f));
        }
    }

    // ---------------------------------------------------------------------------------------------------- the two things beside her neck

    /// <summary>From the game (27410447): it shows somebody a prompt from so near, measured from their feet to the body that carries it.</summary>
    private const double GameShowsFrom = 1.25;

    private static EntityTransform Her(Quaternion turn) => new(new(1000, 50, 2000), turn, Vector3.One);

    /// <summary>Whoever stands where one gets on her sees it, half a step off as well, and gets on from there without a walk round her.</summary>
    [Theory, InlineData(1), InlineData(0.6f), InlineData(1.4f)]
    public void WhoeverStandsBesideHerNeckSeesItAndGetsOnThere(float size)
    {
        foreach (var yaw in (float[])[0, 1.3f, -2.4f])
        {
            var her = Her(Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
            var places = NeckPrompts.Places(her, size, static _ => 50).ToArray();
            Assert.Equal(2, places.Length);
            foreach (var (at, side) in places.Zip((MountSide[])[MountSide.Left, MountSide.Right]))
            {
                var stand = ClimbsOnWay.Stand(side, size);
                foreach (var off in (Vector2[])[default, new(Sides.Out(side) * 0.6f, 0), new(Sides.Out(side) * 0.5f, 0.6f), new(Sides.Out(side) * 0.5f, -0.6f)])
                {
                    Vector3 feet = new(stand.X + off.X, 0, stand.Y + off.Y);
                    Assert.True(SaddleRoom.InWorld(her, feet).DistanceTo(at) < GameShowsFrom, $"{side} {off}");
                    // The wild ones, that lie dazed, are all of one size. A server chooses how large the players' own are.
                    foreach (var lies in size == 1 ? (bool[])[true, false] : [true])
                        Assert.True(ClimbsOnWay.Reaches(lies, feet, size), $"{side} {off} {lies}");
                }
                // Her own prompt doesn't reach that far: the post it is measured to is under her wings.
                if (size >= 1) Assert.True(stand.Length() - LiveDragonPost * size > GameShowsFrom);
            }
        }
    }

    /// <summary>Where the joint of her head is while she lies dazed, from her feet (<see cref="DragonFilesTests"/> has it from her clip): "Finish it" is there.</summary>
    internal static readonly Vector3 DazedHead = new(-0.89f, 0.79f, 5.41f);

    /// <summary>Beaten she can be climbed or finished: two prompts, and nobody gets both at the same spot. From where the one to climb is they get on her all the same.</summary>
    [Fact]
    public void NobodyIsOfferedToClimbAndToFinishHerAtTheSameSpot()
    {
        foreach (var yaw in (float[])[0, 1.3f, -2.4f])
        {
            var her = Her(Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
            var head = SaddleRoom.InWorld(her, DazedHead);
            var (places, without) = (NeckPrompts.Places(her, 1, static _ => 50, head).ToArray(), NeckPrompts.Places(her, 1, static _ => 50).ToArray());
            Assert.Equal(2, places.Length);
            foreach (var (at, side) in places.Zip((MountSide[])[MountSide.Left, MountSide.Right]))
            {
                var apart = double.Hypot(at.X - head.X, at.Z - head.Z);
                Assert.InRange(apart, NeckPrompts.FromHead, NeckPrompts.FromHead + 0.1);
                // No farther from where one climbs than it has to be.
                Assert.InRange(at.DistanceTo(without[(int)side]), 0, NeckPrompts.BackMost + 0.001);
                for (var (x, any) = (-5f, false); x < 5 || !any; x += 0.1f)
                {
                    Assert.True(x < 5, $"{side}: nobody gets to it");
                    for (var z = 0f; z < 9; z += 0.1f)
                    {
                        Vector3 feet = new(x, 0, z);
                        if (SaddleRoom.InWorld(her, feet).DistanceTo(at) >= GameShowsFrom) continue;
                        any = true;
                        Assert.True(SaddleRoom.InWorld(her, feet).DistanceTo(head) > GameShowsFrom, $"{side}: both at {feet}");
                    }
                }
                foreach (var off in (Vector3[])[default, new(Sides.Out(side) * 0.6f, 0, 0), new(Sides.Out(side) * 0.5f, 0, 0.6f)])
                    Assert.True(ClimbsOnWay.Reaches(false, SaddleRoom.OnHorse(her, at) with { Y = 0 } + off), $"{side} {off}");
            }
        }
    }

    /// <summary>Her neck with the head on it, dazed, as <see cref="ClimbsOnWay"/> has it, and the room her body and wings take.</summary>
    private static readonly Vector2[] s_neck = [new(-1.84f, 6.98f), new(-0.77f, 7.36f), new(0.94f, 2.55f), new(-1.06f, 2.55f), new(-1.56f, 4.36f)];
    private static readonly Vector2[] s_body = [new(-1.4f, 2.3f), new(0.8f, 2.6f), new(9.48f, 2.55f), new(13.2f, 2.36f), new(11.3f, -3.5f), new(-2.98f, -3.5f), new(-4.85f, 1.6f)];

    /// <summary>Metres from a place to the edge of such a room; 0 in it.</summary>
    private static float To(Vector2[] room, Vector2 at)
    {
        var (near, inside) = (float.MaxValue, true);
        for (var i = 0; i < room.Length; i++)
        {
            var (a, along) = (room[i], room[(i + 1) % room.Length] - room[i]);
            near = Math.Min(near, Vector2.Distance(at, a + along * Math.Clamp(Vector2.Dot(at - a, along) / along.LengthSquared(), 0, 1)));
            inside &= along.X * (at.Y - a.Y) - along.Y * (at.X - a.X) <= 0;
        }
        return inside ? 0 : near;
    }

    /// <summary>Which prompts whoever stands beside her neck or her head has, up to 1.5 m from her skin: how many of those places have the one to climb, the one to finish her, both, and none; and from how many of the first they get on her.</summary>
    internal static (int Climb, int Finish, int Both, int None, int Works) Has(EntityTransform her, Func<WorldPosition, double?> ground, bool wide = true)
    {
        var head = SaddleRoom.InWorld(her, DazedHead);
        WorldPosition[] finishes = [head, .. FinishPlaces.Of(her, 1, head, ground)], climbs = [.. NeckPrompts.Places(her, 1, ground, head, wide ? finishes : null)];
        var (climb, finish, both, none, works) = (0, 0, 0, 0, 0);
        for (var x = -6f; x <= 5; x += 0.2f)
            for (var z = 1f; z <= 9.5f; z += 0.2f)
            {
                Vector2 at = new(x, z);
                if (To(s_neck, at) is < 0.3f or > 1.5f || To(s_body, at) < 0.3f) continue;
                var feet = SaddleRoom.InWorld(her, new(x, 0, z));
                feet = feet with { Y = ground(feet with { Y = feet.Y + 2 }) ?? feet.Y };
                var (up, ends) = (climbs.Any(c => feet.DistanceTo(c) < GameShowsFrom), finishes.Any(f => feet.DistanceTo(f) < GameShowsFrom));
                if (up && ends) both++;
                else if (up) climb++;
                else if (ends) finish++;
                else none++;
                if (up && ClimbsOnWay.Reaches(lies: false, SaddleRoom.OnHorse(her, feet))) works++;
            }
        return (climb, finish, both, none, works);
    }

    /// <summary>
    /// Whoever walks up to her neck or her head has the right prompt from a metre and a half off, without looking for it (12-25: getting on her was tricky, one had to stand right at her neck). Only between the two is a strip with
    /// neither, for nobody ever has both.
    /// </summary>
    [Fact]
    public void WhoeverWalksUpToABeatenOneHasAPromptFromAMetreAndAHalf()
    {
        foreach (var yaw in (float[])[0, 1.3f, -2.4f])
        {
            var her = Her(Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw));
            var (climb, finish, both, none, works) = Has(her, static _ => 50);
            var all = climb + finish + none;
            Assert.Equal((0, climb), (both, works));
            Assert.True(none * 8 <= all, $"{none} of {all} have none; {climb} to climb, {finish} to finish her");
            var before = Has(her, static _ => 50, wide: false);
            Assert.True(climb * 2 >= before.Climb * 3, $"{climb} of {all} to climb, {before.Climb} without the places farther out");
        }
    }

    [Theory, InlineData(1.5), InlineData(2)]
    public void ThePromptsOnTheRightAreAboveTheBankWhenSheLiesInAHole(double bank)
    {
        var her = Her(Quaternion.Identity);
        var head = SaddleRoom.InWorld(her, DazedHead);
        double? Ground(WorldPosition from)
        {
            var high = her.Position.Y + (from.X > her.Position.X ? bank : 0);
            return from.Y >= high ? high : null;
        }
        WorldPosition[] finishes = [head, .. FinishPlaces.Of(her, 1, head, Ground)];
        var climbs = NeckPrompts.Places(her, 1, Ground, head, finishes).ToArray();
        Assert.Contains(finishes, at => at.X > her.Position.X && at.Y > her.Position.Y + bank);
        Assert.Contains(climbs, at => at.X > her.Position.X + 1.5 && at.Y > her.Position.Y + bank);
        Assert.DoesNotContain(climbs, at => at.X > her.Position.X && at.Y < her.Position.Y + bank);
        foreach (var at in climbs)
            Assert.DoesNotContain(finishes, f => double.Hypot(at.X - f.X, at.Z - f.Z) < NeckPrompts.FromHead);
    }

    [Fact]
    public void EveryNeckPromptKeepsClearOfEveryHeadPromptOnSlopes()
    {
        foreach (var nose in (float[])[-0.24f, 0, 0.24f])
            foreach (var roll in (float[])[-0.24f, 0, 0.24f])
            {
                var her = Her(Quaternion.CreateFromYawPitchRoll(1.3f, nose, roll));
                var head = SaddleRoom.InWorld(her, DazedHead);
                WorldPosition[] finishes = [head, .. FinishPlaces.Of(her, 1, head, static _ => null)];
                var climbs = NeckPrompts.Places(her, 1, static _ => null, head, finishes).ToArray();
                Assert.NotEmpty(climbs);
                foreach (var climb in climbs)
                    foreach (var finish in finishes)
                        Assert.True(double.Hypot(climb.X - finish.X, climb.Z - finish.Z) >= NeckPrompts.FromHead, $"nose {nose}, roll {roll}: {climb} and {finish}");
            }
    }

    /// <summary>On a slope and on torn ground too nobody has both, and the ones farther out are there where the ground at her neck is too uneven for hers.</summary>
    [Fact]
    public void OnTornGroundNobodyHasBothPromptsEither()
    {
        foreach (var (nose, roll) in ((float, float)[])[(0, 0), (0.2f, 0), (-0.15f, 0.12f)])
        {
            var her = Her(Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.7f) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, nose) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll));
            double High(WorldPosition at) => SaddleRoom.InWorld(her, SaddleRoom.OnHorse(her, at) with { Y = 0 }).Y + 0.5 * Math.Sin(at.X * 2) * Math.Cos(at.Z * 2);
            var (climb, finish, both, none, works) = Has(her, at => High(at));
            Assert.Equal((0, climb), (both, works));
            Assert.True(climb > 0 && none * 5 <= climb + finish + none, $"{climb} to climb, {finish} to finish her, {none} neither");
        }
        // To her left the ground is a metre lower where one climbs up.
        var level = Her(Quaternion.Identity);
        Assert.Equal(5, NeckPrompts.Places(level, 1, static at => at.X < 999.2 ? 49 : 50, null, []).Count());
    }

    /// <summary>
    /// The game measures the prompt on a beaten one herself to the post under the middle of her wings (Kiln 33.37 warns of it, 12-26). From three in four of the places where it shows nobody gets on her: they pressed and were told to go up
    /// to her shoulders. So she has it only where nothing beside her neck can carry one (LiveDown), and wherever one of those shows, on a slope and on torn ground too, they get on her.
    /// </summary>
    [Theory, InlineData(0, 0), InlineData(0.2f, 0), InlineData(-0.15f, 0.12f)]
    public void WhereverABeatenOneAsksSomebodyToClimbOnTheyGetOn(float nose, float roll)
    {
        // The fight reckons from her feet, and as if she lay level (HuntMind.CanClimb).
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.7f);
        EntityTransform level = Her(turn), her = Her(turn * Quaternion.CreateFromAxisAngle(Vector3.UnitX, nose) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll));
        var head = SaddleRoom.InWorld(her, DazedHead);
        foreach (var torn in (double[])[0, 0.5])
        {
            double High(WorldPosition at) => SaddleRoom.InWorld(her, SaddleRoom.OnHorse(her, at) with { Y = 0 }).Y + torn * Math.Sin(at.X * 2) * Math.Cos(at.Z * 2);
            WorldPosition[] finishes = [head, .. FinishPlaces.Of(her, 1, head, at => High(at))], climbs = [.. NeckPrompts.Places(her, 1, at => High(at), head, finishes)];
            var (asked, under, inVain, lost) = (0, 0, 0, 0);
            for (var x = -8f; x <= 8; x += 0.1f)
                for (var z = -5f; z <= 10; z += 0.1f)
                {
                    var feet = SaddleRoom.InWorld(level, new(x, 0, z));
                    feet = feet with { Y = High(feet) };
                    var (on, beside) = (HuntMind.ClimbsFrom(SaddleRoom.OnHorse(level, feet)), climbs.Any(c => feet.DistanceTo(c) < GameShowsFrom));
                    if (beside)
                    {
                        asked++;
                        Assert.True(on, $"torn {torn}: asked at {x:0.0} {z:0.0}, and doesn't get on");
                    }
                    // Where hers would show. Nobody stands inside the post.
                    if (new Vector2(x, z).Length() is < LiveDragonPost + 0.3f or > LiveDragonPost + (float)GameShowsFrom) continue;
                    under++;
                    if (!on) inVain++;
                    else if (!beside) lost++;
                }
            var says = $"torn {torn}: asked at {asked} places beside her neck; under her wings at {under}, {inVain} of them in vain, and {lost} that worked have none now";
            // What has none now lies under her breast and her shoulders: 1.3 to 1.5 m2, on torn ground up to 1.9. Nearer to it no prompt can stand, or it would show where nobody gets on, and that matters more.
            Assert.True(asked > under && inVain * 4 >= under * 3 && lost * 6 <= under, says);
        }
    }

    /// <summary>Your own one as she lies for you, her wings folded, as <see cref="ClimbsOnWay"/> has her: her neck with the head, her body, and the claws of her wings.</summary>
    private static readonly Vector2[][] s_lies =
    [
        [new(-1.12f, 7.16f), new(-0.8f, 7.24f), new(0.91f, 2.55f), new(-1.02f, 2.55f), new(-1.88f, 4.27f)],
        [new(-3.9f, 2.75f), new(-1.2f, 2.55f), new(3.9f, 2.55f), new(4.3f, -1.5f), new(0.17f, -3.7f), new(-4.3f, -1.1f)],
        [new(-3.95f, 3.95f), new(-3.5f, 3.95f), new(-2.7f, 3.1f), new(-2.2f, 2.5f), new(-4.2f, 2.5f)],
        [new(2.5f, 2.6f), new(3.3f, 3.45f), new(3.7f, 3.45f), new(4.1f, 2.6f)],
    ];

    /// <summary>All places up to 1.5 m from her skin, wherever that is on her, from which one walks to her neck: how many there are, how many of them have the prompt, and how many have it although nobody gets on from there.</summary>
    private static (int All, int Have, int Idle) HasOwn(EntityTransform her, float size, Func<WorldPosition, double?> ground, bool wide)
    {
        WorldPosition[] climbs = [.. NeckPrompts.Places(her, size, ground, own: wide)];
        var (all, have, nothing) = (0, 0, 0);
        for (var x = -7f; x <= 7; x += 0.25f)
            for (var z = -6f; z <= 9.5f; z += 0.25f)
            {
                var near = s_lies.Min(part => To([.. part.Select(corner => corner * size)], new(x, z)));
                if (near is < 0.3f or > 1.5f) continue;
                var feet = SaddleRoom.InWorld(her, new(x, 0, z));
                feet = feet with { Y = ground(feet with { Y = feet.Y + 2 }) ?? feet.Y };
                var (has, works) = (climbs.Any(c => feet.DistanceTo(c) < GameShowsFrom), ClimbsOnWay.Reaches(lies: true, SaddleRoom.OnHorse(her, feet), size));
                if (works) all++;
                if (works && has) have++;
                if (!works && has) nothing++;
            }
        return (all, have, nothing);
    }

    /// <summary>
    /// One had to stand right beside her neck to get on. Whoever walks up to their own one, to her neck, her head or her shoulders, has it from a metre and a half off, from
    /// nearly everywhere where they would walk to her neck by themselves; and nearly nowhere else.
    /// </summary>
    [Theory, InlineData(1), InlineData(0.6f), InlineData(1.2f)]
    public void WhoeverWalksUpToTheirOwnOneHasIt(float size)
    {
        foreach (var turn in (Quaternion[])[Quaternion.Identity, Quaternion.CreateFromYawPitchRoll(1.3f, 0.2f, 0), Quaternion.CreateFromYawPitchRoll(-2.4f, -0.15f, 0.12f)])
        {
            var her = Her(turn);
            double Slope(WorldPosition at) => SaddleRoom.InWorld(her, SaddleRoom.OnHorse(her, at) with { Y = 0 }).Y;
            var (before, now) = (HasOwn(her, size, at => Slope(at), wide: false), HasOwn(her, size, at => Slope(at), wide: true));
            var says = $"{now.Have} of {now.All} have it and {now.Idle} for nothing, before {before.Have} and {before.Idle}";
            Assert.True(now.Have * 100 >= now.All * (size == 1 ? 90 : 75) && now.Idle * 6 <= now.Have, says);
            Assert.True(before.Have * 5 <= before.All, says);
        }
        // The wild one keeps hers, and so does her neck.
        var level = Her(Quaternion.Identity);
        Assert.Equal(NeckPrompts.Places(level, size, static _ => 50), NeckPrompts.Places(level, size, static _ => 50, own: true).Take(2));
        // One of them over a cliff or in a rock isn't there.
        Assert.Equal(9, NeckPrompts.Places(level, 1, static at => at.X > 1004 ? 47 : 50, own: true).Count());
    }

    /// <summary>How thick the body is that one bumps into (blocks/bodies.json).</summary>
    private const float LiveDragonPost = 1.275f;

    /// <summary>On a slope they stand on their own ground. Over the edge of a cliff there is none, and where nobody knows the ground it is hers.</summary>
    [Fact]
    public void TheyStandOnTheGroundAndNotOverACliff()
    {
        var her = Her(Quaternion.Identity);
        Assert.All(NeckPrompts.Places(her, 1, static _ => 50.4), at => Assert.Equal(50.4 + NeckPrompts.High, at.Y, 3));
        Assert.All(NeckPrompts.Places(her, 1, static _ => null), at => Assert.Equal(50 + NeckPrompts.High, at.Y, 3));
        var right = ClimbsOnWay.Stand(MountSide.Right);
        var only = Assert.Single(NeckPrompts.Places(her, 1, at => Math.Abs(at.X - 1000 - right.X) < 0.5 ? 30 : 50));
        Assert.True(only.X < 1000 + right.X - 0.5);
        Assert.Empty(NeckPrompts.Places(her, 1, static _ => 47));
        // It is looked for from under a roof over her.
        Assert.All(NeckPrompts.Places(her, 1, static from => from.Y < 53 ? 50 : 55), at => Assert.Equal(50 + NeckPrompts.High, at.Y, 3));
    }
}
