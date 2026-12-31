// SPDX-License-Identifier: MIT
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// Feet and a tail that hang in the air of an animal whose gaits lie in one state: its graph has the engine's twelve numbers and four of ours, and in the air the two late ones stand on loan in the places of two that only the
/// ground reads (<see cref="HindHang.Lent"/>). And the layers that art/gryphon/hang.py makes for them.
/// </summary>
public sealed class HangingTests : IDisposable
{
    private readonly IDisposable _both = TwoMounts.Load();
    public void Dispose() => _both.Dispose();

    private static AirLooks Looks => Mounts.Of("gryphon-gold").Air!.Looks;
    private static JsonObject Read(params string[] path) => JsonNode.Parse(File.ReadAllText(Path.Combine([AssetAndProjectTests.RepoRoot, .. path])))!.AsObject();
    private static uint[] Names(GraphNumbers numbers)
    {
        List<uint> names = [];
        foreach (ref readonly var number in (ReadOnlySpan<GraphNumbers.Number>)numbers.Numbers) names.Add(number.Name);
        return [.. names];
    }

    private static readonly uint[] OnTheGround = [HorseTurns.Turn, Goes.GaitId, AirLooks.Climb, HorseSprings.Slope], InTheAir = [HorseTurns.Turn, HindLegs.TurnName, AirLooks.Climb, HindLegs.ClimbName];

    [Fact]
    public void InTheAirTheyStandInThePlacesOfTheGround()
    {
        var numbers = new GraphNumbers();
        for (uint i = 1; i <= 12; i++) Assert.True(numbers.Set(1000 + i, i));
        for (var flight = 0; flight < 3; flight++)
        {
            HorseTurns.Write(ref numbers, new(.2f, null, Gait: 60));
            Assert.Equal(60, numbers.Get(Goes.GaitId));
            // Up, and what it showed on the ground still fades: that goes on as it was.
            HorseTurns.Write(ref numbers, new(.2f, .5f, Lent: true));
            Assert.Equal(60, numbers.Get(Goes.GaitId));
            Assert.Null(numbers.Get(HindLegs.TurnName));
            for (var i = 0; i < 3; i++) HorseTurns.Write(ref numbers, new(.2f, .5f, (.3f, -.4f), Lent: true));
            Assert.Equal((.2f, .5f, .3f, -.4f), (numbers.Get(HorseTurns.Turn), numbers.Get(AirLooks.Climb), numbers.Get(HindLegs.TurnName), numbers.Get(HindLegs.ClimbName)));
            Assert.Equal(InTheAir.Order(), Names(numbers)[12..].Order());
            // Down again. The last one is the screen's, for the slope of the ground.
            HorseTurns.Write(ref numbers, new(0, null, Gait: 30));
            Assert.Equal((30, null, null), (numbers.Get(Goes.GaitId), numbers.Get(HindLegs.TurnName), numbers.Get(HindLegs.ClimbName)));
            Assert.True(numbers.Set(HorseSprings.Slope, .3f));
            Assert.Equal(OnTheGround.Order(), Names(numbers)[12..].Order());
            HorseTurns.Write(ref numbers, new(0, null, Lands: HorseTurns.FlyersHop, Gait: 30));
            Assert.True(HorseTurns.Hops(numbers));
            HorseTurns.Write(ref numbers, new(0, null, Gait: 30));
        }
    }

    /// <summary>The engine looks for a number from the first place on and stops at one that is empty: whatever stands behind that it would never find.</summary>
    [Theory]
    [InlineData(false), InlineData(true)]
    public void NoPlaceInBetweenIsEverEmpty(bool screen)
    {
        var numbers = new GraphNumbers();
        for (uint i = 1; i <= 12; i++) numbers.Set(1000 + i, i);
        HorseTurns.Told[] flight = [new(.1f, null, Gait: 90), new(.1f, .2f, Lent: true), new(.1f, .2f, (.1f, .1f), Lent: true), new(.1f, .2f, (0, 0), Lent: true), new(0, null, Gait: 0), new(.1f, .2f, (.1f, .1f), Lent: true), new(float.NaN, null, Gait: 0)];
        foreach (var told in flight)
        {
            HorseTurns.Write(ref numbers, told);
            if (screen && told.Climb is null) numbers.Set(HorseSprings.Slope, .1f);
            var names = Names(numbers);
            Assert.DoesNotContain(0u, names[..names.Count(name => name != 0)]);
            Assert.Equal(names.Count(name => name != 0), names.Where(name => name != 0).Distinct().Count());
        }
        // It was let go in the air: nothing hangs any more.
        Assert.Null(numbers.Get(HindLegs.TurnName) ?? numbers.Get(HindLegs.ClimbName));
    }

    [Theory]
    [InlineData(1 / 60.0), InlineData(1 / 30.0), InlineData(1 / 20.0)]
    public void TheyComeOnceTheGroundIsGoneAndGoBeforeItComes(double dt)
    {
        var own = Looks.Hind!;
        HindLegs legs = new(own), free = new(own with { Lent = null });
        var (glide, landing) = (Looks.Of(AirLook.Glide).Id, Looks.Of(AirLook.Landing).Id);
        float was = 0;
        for (var t = 0.0; t < 4; t += dt)
        {
            legs.Step(.8, -.5, dt, glide);
            free.Step(.8, -.5, dt);
            if (legs.May) Assert.InRange(t, HindLegs.Waits - 2 * dt, 4);
            else Assert.Equal((0, 0), (legs.Turn, legs.Climb));
            Assert.InRange(legs.Turn - was, -.02f, (float)(4 * dt));
            was = legs.Turn;
        }
        Assert.Equal((free.Turn, free.Climb), (legs.Turn, legs.Climb));
        // It comes down, or holds on to a ledge, which is no look at all: they are gone before that is all there.
        foreach (var state in new[] { landing, PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(SaddlePolicy.ModId, "perch_in")) })
        {
            for (var t = 0.0; t < 2; t += dt) legs.Step(.8, -.5, dt, glide);
            Assert.True(legs.Turn > .7);
            for (var t = 0.0; t < HindLegs.Goes + dt; t += dt) legs.Step(.8, -.5, dt, state);
            Assert.Equal((0, 0), (legs.Turn, legs.Climb));
        }
        Assert.True(HindLegs.Goes < Looks.Of(AirLook.Landing).BlendIn);
    }

    [Fact]
    public void NoPoseOfTheGroundCanFadeLongerThanTheyWait()
    {
        Assert.All(Looks.All, look => Assert.True(Looks.Of(look).BlendIn < HindLegs.Waits, look.ToString()));
        Assert.All((AirLook[])[AirLook.TakeOff, AirLook.TakeOffRun, AirLook.LeapFly, AirLook.WaterOff, AirLook.Landing, AirLook.TouchDownRun, AirLook.WaterIn, AirLook.Crash, AirLook.CrashDown], look => Assert.DoesNotContain(Looks.Of(look).Id, Looks.Hind!.Lent!));
    }

    /// <summary>Its graph is the same before and after it was tamed, and nothing else needs those places: so one that was wild is told as well.</summary>
    [Fact]
    public void OneThatWasWildIsToldToo()
    {
        foreach (var (looks, told) in new[] { (Looks, true), (Mounts.Of("pegasus").Air!.Looks, false) })
        {
            AirShow show = new(looks, wild: true);
            show.Take(AirLook.Glide, 0, 0);
            Assert.Equal(told, show.Move(1 / 30.0).Hind is not null);
        }
        Assert.Null(Mounts.Of("pegasus").Air!.Looks.Hind!.Lent);
    }

    // ------------------------------------------------------------------------------------------------- the layers
    private static IEnumerable<(string Input, double[] At)> Blends(JsonNode? item) => item?["blend"] is { } blend
        ? blend["clips"]!.AsObject().SelectMany(p => p.Value is JsonObject ? Blends(p.Value) : []).Append((blend["input"]!.GetValue<string>().Split(':')[^1], [.. blend["clips"]!.AsObject().Select(p => double.Parse(p.Key, CultureInfo.InvariantCulture))])) : [];
    private static JsonObject Graph => Read("packs", "heights", "blocks", "gryphon.animations.json")["animations"]!["gryphon-moves"]!.AsObject();
    private static JsonObject[] Layers => [.. Graph["layers"]!.AsArray().Select(layer => layer!.AsObject())];
    private static string[] Bones(JsonObject layer) => [.. layer["bones"]!.AsArray().Select(bone => bone!.GetValue<string>())];

    [Fact]
    public void WhatHangsReachesAsFarAsTheCodeGoesAndOnlyThatReadsIt()
    {
        var always = Layers.Where(layer => layer["states"] is null).ToArray();
        Assert.Equal(4, always.Length);
        foreach (var layer in always)
        {
            var rows = Blends(layer).ToArray();
            Assert.Equal(["legs_climb", "legs_turn"], rows.Select(row => row.Input).Distinct().Order());
            Assert.All(rows, row => Assert.Equal((-Looks.Hind!.Far, Looks.Hind.Far, true), (row.At.Min(), row.At.Max(), row.At.Contains(0))));
        }
        // No joint is in two of them, and the end of the tail comes last.
        var all = always.SelectMany(Bones).ToArray();
        Assert.Equal(all.Length, all.Distinct().Count());
        var late = always.SelectMany(layer => Bones(layer).Select(bone => (Bone: bone, Late: layer["blend"]!["smoothing"]!.GetValue<double>()))).Where(x => x.Bone.StartsWith("tail_", StringComparison.Ordinal)).OrderBy(x => x.Bone, StringComparer.Ordinal).Select(x => x.Late).ToArray();
        Assert.Equal(late.Order(), late);
        Assert.True(late[^1] > late[0] + .2);
        // The feet are left alone but for turns: all four, down to their toes.
        Assert.All((string[])["upper_arm_L", "upper_arm_R", "f_toe_L", "f_toe_R", "talon_mid_3_L", "talon_mid_3_R", "thigh_L", "thigh_R", "r_toe_L", "r_toe_R"], bone => Assert.Contains(bone, all));
        // Places on loan: no state that shows in the air may read what stood there, and no state at all what stands there now.
        foreach (var (name, state) in Graph["states"]!.AsObject())
        {
            var inputs = Blends(state).Select(row => row.Input).ToArray();
            Assert.DoesNotContain(inputs, input => input.StartsWith("legs_", StringComparison.Ordinal));
            if (Looks.Hind!.Lent!.Contains(PlayerAnimStates.IdOf(PlayerAnimStates.GuidOf(SaddlePolicy.ModId, name.Split(':')[^1])))) Assert.DoesNotContain(inputs, input => input is "gait" or "slope");
        }
    }

    [Fact]
    public void EveryLookInTheAirHasAMovementOfItsOwnAsLongAsItself()
    {
        var made = Read("packs", "heights", "models", "mounts", "gryphon", "gryphon-hang.made.json")["seconds"]!.AsObject();
        var stirs = Assert.Single(Layers, layer => layer["states"] is not null);
        var states = stirs["states"]!.AsObject().ToDictionary(state => state.Key.Split(':')[^1], state => state.Value!);
        var looks = Looks.All.Where(AirLooks.Hanging).Select(Looks.Of).ToDictionary(state => state.Name);
        Assert.Equal(looks.Keys.Order(), states.Keys.Order());
        foreach (var (name, state) in states)
        {
            var (look, seconds) = (looks[name], made[state["clip"]!.GetValue<string>()]!.GetValue<double>());
            Assert.Equal((name, look.Loops), (name, state["loop"]!.GetValue<bool>()));
            // Loops go round with the beats, several to one, so that no two are alike.
            if (look.Loops) Assert.True(Math.Abs(seconds / look.Seconds - Math.Round(seconds / look.Seconds)) < 1e-3 && seconds > 1.9 * look.Seconds, $"{name}: {seconds} s over {look.Seconds} s");
            else Assert.Equal(look.Seconds, seconds, .02);
        }
        Assert.All(Layers, layer => Assert.Equal(("additive", "hang_still"), (layer["mode"]!.GetValue<string>(), layer["reference"]!.GetValue<string>())));
    }
}
