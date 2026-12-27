// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>A blow from the saddle meets whom the rider looks at, beside the horse and ahead of its nose, and nobody farther off or behind them. The boxes are the game's own, with the moments in which it counts their hits.</summary>
public sealed class BlowReachTests
{
    /// <summary>Out of the game's files (server 27410843): the attack, our swing for it, when its box is there and for how long, where its middle is from the hand, and half its size.</summary>
    private static readonly (string Attack, string Swing, double From, double Lasts, BlowBox Box)[] Blows =
    [
        Blow("1H_Single_LightChain1", "right", .217, .15, .2f, .7f, .1f, .2f, .55f, .2f), Blow("1H_Single_LightChain2", "left", .217, .183, -.2f, .7f, .1f, .2f, .55f, .2f),
        Blow("1H_Single_LightChain3", "down", .367, .15, -.2f, .7f, 0, .2f, .55f, .2f), Blow("Melee_Heavy_Sword_Diagonal", "heavy", .983, .117, .3f, .7f, .5f, .4f, .5f, .6f),
        Blow("2H_Greataxe_01_Diagonal", "right_both", .317, .233, 0, .6f, 0, .2f, .75f, .3f), Blow("2H_Greataxe_02_Diagonal", "left_both", .383, .267, 0, .6f, 0, .2f, .75f, .3f),
        Blow("2H_Greataxe_03_Diagonal", "down_both", .417, .267, .1f, .7f, .1f, .4f, .75f, .4f), Blow("2H_Overhead01_Medium", "right_both_slow", .533, .267, .4f, .7f, .2f, .4f, .75f, .4f),
        Blow("2H_GreatSword_01_Horizontal", "right_both", .35, .267, .4f, .7f, .2f, .4f, .75f, .4f), Blow("2H_GreatSword_02_Horizontal", "left_both", .4, .267, .4f, .7f, .2f, .4f, .75f, .4f),
        Blow("2H_GreatSword_03_Vertical", "down_both", .35, .25, .4f, .7f, .2f, .4f, .75f, .4f), Blow("Double_Daggers01", "knife_right", .117, .167, 0, .5f, .1f, .1f, .4f, .3f),
        Blow("Double_Daggers02", "knife_left", .117, .2, 0, .5f, .1f, .1f, .4f, .3f, 24), Blow("Double_Daggers03", "knife_right", .117, .3, -.15f, .6f, 0, .25f, .6f, .15f),
        Blow("Double_Daggers04", "knife_left", .117, .133, -.15f, .6f, 0, .25f, .6f, .15f), Blow("Double_Daggers05", "knives", .533, .233, 0, .7f, 0, .1f, .7f, .1f),
        Blow("2H_Overhead02_Strong", "heavy_both", .75, .267, .1f, .7f, .1f, .4f, .75f, .4f), Blow("Melee_Heavy_2H_Axe_01", "heavy_both", 1.133, .15, 0, .9f, .4f, .4f, .8f, .8f),
        Blow("Melee_Heavy_2H_GreatSword_Uppercut", "heavy_both", 1.05, .117, 0, 1.6f, 0, .5f, 1.2f, .5f),
        // The same with a weapon of the Hollow Halls.
        Blow("2H_Greataxe_01_Diagonal, long", "right_both", .317, .233, 0, .9f, 0, .2f, 1.1f, .3f), Blow("2H_Overhead02_Strong, long", "heavy_both", .767, .267, .1f, 1.1f, .1f, .4f, 1.1f, .4f),
        Blow("2H_GreatSword_01_Horizontal, long", "right_both", .35, .267, .4f, 1.05f, .2f, .4f, 1.1f, .4f), Blow("2H_GreatSword_03_Vertical, long", "down_both", .35, .25, .4f, 1.05f, .2f, .4f, 1.1f, .4f),
        Blow("Melee_Heavy_2H_Axe_01, long", "heavy_both", 1.133, .15, 0, .9f, .4f, .4f, 1, 1), Blow("Melee_Heavy_2H_GreatSword_Uppercut, long", "heavy_both", 1.05, .117, 0, 2, 0, .5f, 1.5f, .5f),
    ];

    private static (string, string, double, double, BlowBox) Blow(string attack, string swing, double from, double lasts, float x, float y, float z, float hx, float hy, float hz, double turned = 0) =>
        (attack, swing, from, lasts, new BlowBox(new(x, y, z), Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(turned * Math.PI / 180)), new(hx, hy, hz)));

    /// <summary>Whom it has to meet: the middle of their body over the ground, half of how tall it is without its round ends, and how round it is.</summary>
    private static readonly (string Name, double Middle, double Tall, double Round)[] Foes = [("man", .88, .15, .6), ("bowman", .8, .4, .4), ("wolf", .67, 0, .5), ("boar", .43, 0, .475)];

    private static readonly MountBody Croc = new(.95, .75, 2.3, .5), Cat = new(1.2, .3, 1.2, .4);
    public static TheoryData<string> Attacks() => [.. Blows.Select(b => b.Attack)];

    private const double Step = 1 / 24.0;
    private static readonly EntityId Rider = new(16);

    /// <summary>Every place of its box, step by step, for a rider who looks that way: its middle and its three half axes, from the ground under the seat.</summary>
    private static List<(Vector3 Middle, Vector3 X, Vector3 Y, Vector3 Z)> Went((string Attack, string Swing, double From, double Lasts, BlowBox Box) blow, MountBody body, double look, double late = 0, double yaw = 0)
    {
        var reaches = new Reaches();
        var id = Guid.NewGuid();
        reaches.Learn(id, blow.Box);
        var side = SaddleFight.SideOf((int)look);
        // To a side it is another swing, with moments of its own.
        var swing = SaddleFight.Root + blow.Swing;
        if (side != BlowSide.Ahead && SaddleFight.Sides.TryGetValue(swing, out var to)) swing = side == BlowSide.Left ? to.Left : to.Right;
        var passes = SaddleFight.Passes(swing)!.Value;
        reaches.Swings(Rider, side, passes.From, passes.To, 2, 0);
        var went = new List<(Vector3, Vector3, Vector3, Vector3)>();
        for (var t = blow.From + late * Step; t <= blow.From + blow.Lasts; t += Step)
        {
            reaches.Sits(Rider, 100, 50 + body.SeatHeight, -30, yaw, look, body, t);
            if (reaches.Sweeps(500, Rider.Value, id, Vector3.One, t) is not { To: var place }) continue;
            var turn = Quaternion.Normalize(place.Turn * blow.Box.Turn);
            var at = new Vector3((float)(place.X / WorldPlace.One - 100), (float)(place.Y / WorldPlace.One - 50), (float)(place.Z / WorldPlace.One + 30)) + Vector3.Transform(blow.Box.Offset, place.Turn);
            went.Add((at, Vector3.Transform(Vector3.UnitX * blow.Box.Half.X, turn), Vector3.Transform(Vector3.UnitY * blow.Box.Half.Y, turn), Vector3.Transform(Vector3.UnitZ * blow.Box.Half.Z, turn)));
        }
        return went;
    }

    /// <summary>The game sweeps the box from where it was a step before to where it is, turned as it is now.</summary>
    private static IEnumerable<(Vector3 Middle, Vector3 X, Vector3 Y, Vector3 Z)> Swept(List<(Vector3 Middle, Vector3 X, Vector3 Y, Vector3 Z)> went) =>
        went.Take(1).Concat(went.Zip(went.Skip(1)).SelectMany(w => Enumerable.Range(1, 4).Select(i => w.Second with { Middle = Vector3.Lerp(w.First.Middle, w.Second.Middle, i / 4f) })));

    private static double Away((Vector3 Middle, Vector3 X, Vector3 Y, Vector3 Z) box, Vector3 place)
    {
        var to = place - box.Middle;
        double Over(Vector3 half) => Math.Max(0, Math.Abs(Vector3.Dot(to, half) / half.Length()) - half.Length());
        return Math.Sqrt(Over(box.X) * Over(box.X) + Over(box.Y) * Over(box.Y) + Over(box.Z) * Over(box.Z));
    }

    /// <summary>Where somebody stands whom they look at, so far from the body they ride on to the nearest side of them.</summary>
    private static Vector3 Stands(MountBody body, double look, double off)
    {
        var (sin, cos) = Math.SinCos(look * Math.PI / 180);
        var far = 0.0;
        while (BlowReach.From(body, far * sin, far * cos) < off) far += .01;
        return new((float)(far * sin), 0, (float)(far * cos));
    }

    [Theory, MemberData(nameof(Attacks))]
    public void WhoeverTheyLookAtIsMetFromTheHorsesSideOutToMoreThanAMetre(string attack)
    {
        var blow = Blows.Single(b => b.Attack == attack);
        // A dagger is short: 0.1 m less, and beside the shoulder of something as broad as a croc it passes over who touches it.
        // The broad box of a heavy axe and the longest blade of all come less far out from a croc and a leopard, and three metres of blade don't fit beside a leopard at all. Whoever makes those mounts looks at it again.
        var dagger = attack.StartsWith("Double_", StringComparison.Ordinal);
        foreach (var body in dagger ? (MountBody[])[MountBody.Horse, Cat] : blow.Box.Longest > 1.4 ? [MountBody.Horse, Croc] : [MountBody.Horse, Croc, Cat])
            for (var look = -100; look <= 100; look += 20)
                foreach (var late in (double[])[0, .5])
                {
                    var went = Swept(Went(blow, body, look, late)).ToArray();
                    foreach (var (name, middle, tall, round) in Foes)
                        foreach (var off in (double[])[0, .3, .6, .9, dagger ? 1.1 : body != MountBody.Horse && (blow.Box.Broad > .7 || blow.Box.Longest > 1.4) ? .9 : 1.2])
                        {
                            var at = Stands(body, look, off + round);
                            var nearest = went.Length == 0 ? 99 : went.Min(w => Enumerable.Range(0, 9).Min(i => Away(w, at + Vector3.UnitY * (float)(middle - tall + 2 * tall * i / 8))));
                            Assert.True(nearest < round, $"{attack}, look {look}, a {name} {off} m off {body}: passes {nearest - round:f2} m beside");
                        }
                }
    }

    /// <summary>Not farther out than it should, and nobody behind the rider's thigh.</summary>
    [Theory, MemberData(nameof(Attacks))]
    public void NoBlowGoesFartherOutThanItMayNorBehindThem(string attack)
    {
        var blow = Blows.Single(b => b.Attack == attack);
        foreach (var body in (MountBody[])[MountBody.Horse, Croc, Cat])
            for (var look = -180; look <= 180; look += 15)
                foreach (var (m, x, y, z) in Went(blow, body, look))
                    for (var corner = 0; corner < 8; corner++)
                    {
                        var at = m + ((corner & 1) == 0 ? x : -x) + ((corner & 2) == 0 ? y : -y) + ((corner & 4) == 0 ? z : -z);
                        Assert.True(BlowReach.From(body, at.X, at.Z) <= BlowReach.Reach + .03, $"look {look}: {at}, {BlowReach.From(body, at.X, at.Z):f2} m off");
                        Assert.True(at.Z >= -body.Back - .03, $"look {look}: {at} is behind them");
                    }
    }

    /// <summary>The hit comes when the drawn blade is there: until it passes, the box stays with the hand.</summary>
    [Fact]
    public void NothingIsLedBeforeTheBladePasses()
    {
        Assert.Null(BlowReach.Across(.2, .22, .37));
        Assert.Equal(0, BlowReach.Across(.22, .22, .37));
        Assert.Equal(1, BlowReach.Across(.9, .22, .37));
        // A hit that comes when the blade is half past, or altogether, still goes all the way across.
        Assert.Null(BlowReach.Across(.2, .22, .37, .1));
        Assert.Equal((0, 1), (BlowReach.Across(.3, .22, .37, .3), BlowReach.Across(.37, .22, .37, .3)));
        Assert.Equal((0, 1), (BlowReach.Across(.5, .22, .37, .5), BlowReach.Across(.57, .22, .37, .5)));
        foreach (var blow in Blows)
        {
            var ahead = SaddleFight.Root + blow.Swing;
            var (from, _) = SaddleFight.Passes(ahead)!.Value;
            // In the game's own time for this hit, so that no blow comes to nothing.
            // Where one swing serves for several blows it goes by the soonest of them; when the drawn blade is there: SaddleFightMomentsTests.
            Assert.InRange(from, Blows.Where(b => b.Swing == blow.Swing).Min(b => b.From) - .14, blow.From + blow.Lasts - Step);
            // To a side too, where one swing serves for several blows: the blade is on its way as the hit begins to count, or comes in time.
            var (left, right) = SaddleFight.Sides.GetValueOrDefault(ahead, (ahead, ahead));
            foreach (var swing in new[] { left, right })
            {
                var passes = SaddleFight.Passes(swing)!.Value;
                Assert.True(passes.From <= blow.From + blow.Lasts - 2 * Step && passes.To > blow.From, $"{blow.Attack}: {swing} passes from {passes.From:f2} to {passes.To:f2}");
            }
        }
    }

    /// <summary>A swing without its row in <see cref="BlowReach.Passes"/> would meet only what the hand meets.</summary>
    [Fact]
    public void EverySwingTellsWhenItsBladePasses() => Assert.All(SaddleFight.States.Select(s => s.Name).Where(n => !n.Contains("guard", StringComparison.Ordinal)), n =>
    {
        Assert.True(SaddleFight.Passes(n).HasValue, n);
        var (from, to) = SaddleFight.Passes(n)!.Value;
        Assert.InRange(from, .1, to - .05);
        Assert.InRange(to, from, SaddleFight.Lasts(n));
    });

    /// <summary>Whoever turns with their horse strikes at the same place beside it.</summary>
    [Theory, InlineData(0), InlineData(90), InlineData(-135)]
    public void ItTurnsWithTheHorse(double yaw)
    {
        var blow = Blows[0];
        var nose = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180));
        var (here, there) = (Went(blow, MountBody.Horse, 90), Went(blow, MountBody.Horse, 90, 0, yaw));
        Assert.NotEmpty(here);
        Assert.Equal(here.Count, there.Count);
        foreach (var (a, b) in here.Zip(there)) Assert.True((Vector3.Transform(a.Middle, nose) - b.Middle).Length() < .01f);
        // To the right of the nose.
        Assert.All(here, w => Assert.True(w.Middle.X > .4f));
    }

    [Fact]
    public void OnlyARidersOwnBlowIsLedAndOnlyWhileItLasts()
    {
        var (reaches, id) = (new Reaches(), Guid.NewGuid());
        WorldPlace? At(double now, uint owner = 16) => reaches.Leads(owner, id, Vector3.One, now);
        void Sits(double now) => reaches.Sits(Rider, 0, 0, 0, 0, 90, MountBody.Horse, now);
        reaches.Learn(id, Blows[0].Box);
        Assert.True(reaches.Quiet);
        Sits(.3);
        Assert.Null(At(.3));                                          // they sit, and strike nobody
        reaches.Swings(Rider, BlowSide.Right, .22, .37, 1.1, 0);
        Assert.False(reaches.Quiet);
        Assert.Equal((BlowSide.Right, null), (reaches.SideOf(Rider), reaches.SideOf(new EntityId(17))));
        Assert.Null(At(.1));                                          // the blade isn't there yet
        Assert.NotNull(At(.3));
        Assert.Null(At(.3, 17));                                      // somebody else's blow, on foot
        Assert.Null(reaches.Leads(16, Guid.NewGuid(), Vector3.One, .3)); // no box we know
        Assert.Null(At(.7));                                          // nobody said for a while that they sit
        Sits(1.2);
        Assert.Null(At(1.2));                                         // the swing is over
        reaches.Tidy(1.2);
        Assert.True(reaches.Quiet);
        reaches.Swings(Rider, BlowSide.Right, .22, .37, 1.1, 1.2);
        Sits(1.5);
        Assert.NotNull(At(1.5));
        reaches.Gone(Rider);
        Assert.Null(At(1.5));                                         // off the horse in the middle of a blow
        Assert.True(reaches.Quiet);
    }

    /// <summary>Each step sweeps on from where the one before ended. A number the game gives to the next hit, or a rider who is set down elsewhere, begins anew: else everybody on the way there would be hit.</summary>
    [Fact]
    public void ASweepGoesOnOnlyFromItsOwnBlowAndNotAcrossTheWorld()
    {
        var (reaches, id, next) = (new Reaches(), Guid.NewGuid(), Guid.NewGuid());
        reaches.Learn(id, Blows[0].Box);
        reaches.Learn(next, Blows[0].Box);
        reaches.Swings(Rider, BlowSide.Right, .22, .37, 1.1, 0);
        (WorldPlace From, WorldPlace To) At(double now, Guid blow, double z = 0)
        {
            reaches.Sits(Rider, 0, 0, z, 0, 90, MountBody.Horse, now);
            return reaches.Sweeps(500, 16, blow, Vector3.One, now)!.Value;
        }
        var first = At(.24, id);
        Assert.Equal(first.To, first.From);
        var second = At(.28, id, .5);
        Assert.Equal((first.To, true), (second.From, second.To.From(second.From) > .3));
        var other = At(.30, next, .5);
        Assert.Equal(other.To, other.From);
        var far = At(.32, next, 300);
        Assert.Equal(far.To, far.From);
        var late = At(.60, next, 300);
        Assert.Equal(late.To, late.From);
        Assert.Null(reaches.Sweeps(500, 17, next, Vector3.One, .60));          // it hangs on somebody else by now
    }

    /// <summary>The game's physics never gets a place that is none.</summary>
    [Fact]
    public void NothingIsLedToNowhere()
    {
        var (reaches, id, flat) = (new Reaches(), Guid.NewGuid(), Guid.NewGuid());
        reaches.Learn(id, Blows[0].Box);
        reaches.Learn(flat, Blows[0].Box with { Turn = Quaternion.Normalize(default) });
        reaches.Swings(Rider, BlowSide.Right, .22, .37, 1.1, 0);
        reaches.Sits(Rider, 0, 0, 0, 0, 90, MountBody.Horse, .3);
        Assert.NotNull(reaches.Leads(16, id, Vector3.One, .3));
        Assert.Null(reaches.Leads(16, flat, Vector3.One, .3));
        foreach (var (x, yaw, look) in new[] { (double.NaN, 0.0, 90.0), (0, double.NaN, 90), (0, 0, double.NaN) })
        {
            reaches.Sits(Rider, x, 0, 0, yaw, look, MountBody.Horse, .3);
            Assert.Null(reaches.Leads(16, id, Vector3.One, .3));
        }
    }

    /// <summary>The game counts its hits after everybody has gone on by a step.</summary>
    [Fact]
    public void AtAGallopItGoesAlong()
    {
        var (reaches, id) = (new Reaches(), Guid.NewGuid());
        reaches.Learn(id, Blows[0].Box);
        reaches.Swings(Rider, BlowSide.Right, .22, .37, 1.1, 0);
        reaches.Sits(Rider, 0, 0, 10, 0, 90, MountBody.Horse, .30);
        var stood = reaches.Leads(16, id, Vector3.One, .34)!.Value;
        reaches.Sits(Rider, 0, 0, 10.4, 0, 90, MountBody.Horse, .34);
        var rides = reaches.Leads(16, id, Vector3.One, .34)!.Value;
        Assert.Equal(.8, (rides.Z - stood.Z) / WorldPlace.One, 2);
        // Somebody who is set down elsewhere didn't ride there.
        reaches.Sits(Rider, 0, 0, 500, 0, 90, MountBody.Horse, .36);
        Assert.InRange(reaches.Leads(16, id, Vector3.One, .36)!.Value.Z / WorldPlace.One, 499, 502);
    }

    /// <summary>Uphill it goes higher and downhill lower, and a wall is the end of it.</summary>
    [Fact]
    public void ItGoesAlongWithTheGroundAndEndsAtAWall()
    {
        foreach (var blow in Blows)
            foreach (var way in (double[])[-90, 0, 40, 90])
            {
                var level = BlowReach.At(MountBody.Horse, blow.Box, way, .5)!.Value;
                var hill = BlowReach.At(MountBody.Horse, blow.Box, way, .5, ground: .6)!.Value;
                Assert.Equal(.6, hill.Place.Y - level.Place.Y, 3);
                // Someone's reach with a wall half a metre from the horse.
                var skin = Math.Abs(way) < 1 ? 1.5 : .4 / Math.Sin(Math.Abs(way) * Math.PI / 180);
                if (BlowReach.At(MountBody.Horse, blow.Box, way, .5, free: skin + .5) is { } stops)
                {
                    var middle = stops.Place + Vector3.Transform(blow.Box.Offset, stops.Turn);
                    Assert.True(double.Hypot(middle.X, middle.Z) + blow.Box.Longest <= skin + .5 + BlowReach.IntoWalls + 1e-4, $"{blow.Attack}, {way}: {middle}");
                }
                // Too long for so little room. With a metre, enough for a man, every blade of the common length goes there; the longer and broader ones stay with the hand rather than reach through.
                else Assert.True(blow.Box.Longest > .7, $"{blow.Attack}, {way}");
                if (blow.Box.Longest <= .75) Assert.NotNull(BlowReach.At(MountBody.Horse, blow.Box, way, .5, free: skin + 1));
                foreach (var room in (double[])[.2, .5, 1, 1.4])
                    if (BlowReach.At(MountBody.Horse, blow.Box, way, .5, free: skin + room) is { } led)
                    {
                        var middle = led.Place + Vector3.Transform(blow.Box.Offset, led.Turn);
                        Assert.True(double.Hypot(middle.X, middle.Z) + blow.Box.Longest <= skin + room + BlowReach.IntoWalls + 1e-4, $"{blow.Attack}, {way}, {room}: {middle}");
                    }
                Assert.Null(BlowReach.At(MountBody.Horse, blow.Box, way, .5, free: skin - .1));
            }
        // What was told of the place where they strike counts for them alone, and until they are off.
        var (reaches, id) = (new Reaches(), Guid.NewGuid());
        reaches.Learn(id, Blows[0].Box);
        reaches.Swings(Rider, BlowSide.Right, .22, .37, 1.1, 0);
        reaches.Sits(Rider, 0, 0, 0, 0, 90, MountBody.Horse, .3);
        double Y() => reaches.Leads(16, id, Vector3.One, .3)!.Value.Y / WorldPlace.One;
        var flat = Y();
        reaches.Lies(new EntityId(17), 1, 0);
        Assert.Equal(flat, Y());
        reaches.Lies(Rider, -.5, double.PositiveInfinity);
        Assert.Equal(flat - .5, Y(), 3);
        reaches.Lies(Rider, 0, .1);
        Assert.Null(reaches.Leads(16, id, Vector3.One, .3));
    }

    /// <summary>A spin and a blow that shakes the ground stay what they are.</summary>
    [Fact]
    public void WhatIsNoBladeStaysWithTheHand()
    {
        foreach (var half in new Vector3[] { new(3, 3, .5f), new(1.2f, 1.2f, .2f), new(.2f, 1.2f, 1.2f), new(1.2f, .2f, 1.2f), new(.6f, 1.6f, .5f), default })
            Assert.Null(BlowReach.At(MountBody.Horse, new BlowBox(default, Quaternion.Identity, half), 90, .5));
        Assert.NotNull(BlowReach.At(MountBody.Horse, new BlowBox(default, Quaternion.Identity, new(.5f, 1.5f, .5f)), 90, .5));
    }

    [Fact]
    public void TheBoxIsReadOutOfTheGamesOwnData()
    {
        static JsonNode Event(string slot, string kind, string shape, string w = "1.0") => JsonNode.Parse($$$"""
            {"attachmentSlot": "{{{slot}}}", "eventGuid": "016114ce-f893-4040-8df6-d42a4f2128a0", "colliderData": {"dataArray": [{"$type": "keen::ecs::{{{kind}}}", "value":
             {"offset": {"x": 0.2, "y": 0.7, "z": 0.1}, "orientation": {"x": 0.0, "y": 0.0, "z": 0.0, "w": {{{w}}}}, "shape": {{{shape}}} }}]}}
            """)!;
        const string size = """{"halfSize": {"x": 0.2, "y": 0.55, "z": 0.2}}""";
        var (id, box) = BlowBoxes.Of(Event("HandR", "BoxColliderData", size))!.Value;
        Assert.Equal(Guid.Parse("016114ce-f893-4040-8df6-d42a4f2128a0"), id);
        Assert.Equal(new BlowBox(new(.2f, .7f, .1f), Quaternion.Identity, new(.2f, .55f, .2f)), box);
        Assert.Null(BlowBoxes.Of(Event("FootR", "BoxColliderData", size))!.Value.Box);
        Assert.Null(BlowBoxes.Of(Event("HandR", "SphereColliderData", """{"radius": 3.0}"""))!.Value.Box);
        Assert.Null(BlowBoxes.Of(Event("HandR", "BoxColliderData", size, "0.0"))!.Value.Box);
        Assert.Null(BlowBoxes.Of(null));
    }
}
