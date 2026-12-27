// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>"Finish it" can be reached from everywhere before a beaten dragon's neck, and nowhere together with "Climb on".</summary>
public sealed class FinishPlacesTests
{
    /// <summary>The middle of her head as she lies there dazed, and how long it is from there to her mouth (`die_dazed` begins like that).</summary>
    private static readonly Vector3 Head = new(-0.89f, 0.79f, 5.41f);
    private const float Skull = 1.75f;

    private static EntityTransform Her(double yaw = 0) => new(new WorldPosition(3000, 80, -1200), Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180)), Vector3.One);

    private static WorldPosition[] All(EntityTransform her, Func<WorldPosition, double?> ground, float size = 1)
    {
        var head = SaddleRoom.InWorld(her, Head * size);
        return [head, .. FinishPlaces.Of(her, size, head, ground)];
    }

    /// <summary>Beside her head, from the back of it on, and before her mouth: where somebody comes up to who sees it lie there. As metres ahead of the middle of her head and to the right of it.</summary>
    private static IEnumerable<Vector2> Round()
    {
        for (var ahead = 0f; ahead < 3; ahead += 0.1f)
            for (var side = -1.3f; side <= 1.3f; side += 0.1f)
                if (new Vector2(ahead - Math.Clamp(ahead, 0, Skull), side).Length() is >= 0.5f and <= 1.2f) yield return new(ahead, side);
    }

    private static double Share(EntityTransform her, WorldPosition[] places, double higher)
    {
        var all = Round().Select(r =>
        {
            var at = new Vector2(Head.X, Head.Z) + FinishPlaces.Muzzle * r.X + new Vector2(FinishPlaces.Muzzle.Y, -FinishPlaces.Muzzle.X) * r.Y;
            var feet = SaddleRoom.InWorld(her, new(at.X, (float)higher, at.Y));
            return places.Any(p => p.DistanceTo(feet) <= FinishPlaces.Shows);
        }).ToList();
        return all.Count(static found => found) / (double)all.Count;
    }

    [Theory, InlineData(0), InlineData(77), InlineData(200)]
    public void WhoeverStandsAtHerHeadIsAsked(double yaw)
    {
        var her = Her(yaw);
        var places = All(her, at => her.Position.Y);
        Assert.Equal(7, places.Length);
        // On a clod, in a hole, and beside where the ground was measured.
        foreach (var higher in new[] { -0.5, -0.25, 0, 0.25, 0.5 }) Assert.True(Share(her, places, higher) >= 0.98, $"{higher}: {Share(her, places, higher):0.00}");
        // With the one in her head alone it was one place in seven, and none in a hole.
        Assert.InRange(Share(her, places[..1], 0), 0, 0.2);
        Assert.Equal(0, Share(her, places[..1], -0.4));
    }

    [Theory, InlineData(1.91), InlineData(2.0)]
    public void EitherSideOfHerHeadCanBeReachedOnTheLowGroundWhereSheDiesAtOnce(double below)
    {
        foreach (var her in new[] { Her(33), Her() with { Rotation = Quaternion.Normalize(new(-0.04795f, 0.89592f, -0.07383f, -0.43541f)) } })
        {
            var up = Vector3.Transform(Vector3.UnitY, her.Rotation);
            double? Ground(WorldPosition at)
            {
                var p = her.Position;
                var plane = p.Y - (up.X * (at.X - p.X) + up.Z * (at.Z - p.Z)) / up.Y;
                return plane - below;
            }
            var places = All(her, Ground);
            var head = places[0];
            var climbs = NeckPrompts.Places(her, 1, Ground, head, places).ToArray();
            foreach (var side in new[] { -1, 1 })
                foreach (var ahead in new[] { 0.5f, 1f, 1.5f })
                {
                    var around = new Vector2(Head.X, Head.Z) + FinishPlaces.Muzzle * ahead + new Vector2(FinishPlaces.Muzzle.Y, -FinishPlaces.Muzzle.X) * (side * 2f);
                    var at = SaddleRoom.InWorld(her, new(around.X, 0, around.Y));
                    var feet = at with { Y = Ground(at)!.Value };
                    Assert.True(places.Any(p => p.DistanceTo(feet) <= FinishPlaces.Shows), $"side {side}, ahead {ahead}: nearest {places.Min(p => p.DistanceTo(feet))}");
                }
            foreach (var finish in places)
                foreach (var climb in climbs) Assert.True(double.Hypot(climb.X - finish.X, climb.Z - finish.Z) >= NeckPrompts.FromHead);
        }
    }

    /// <summary>The game shows both from 1.25 m off. Where "Climb on" stands is <c>NeckPrompts.Places</c>: beside her neck, and so far back along it that it is 2.5 m from the middle of her head.</summary>
    [Fact]
    public void NobodyIsAskedToFinishHerAndToClimbOnAtOnce()
    {
        var her = Her(33);
        var places = All(her, at => her.Position.Y);
        foreach (var side in new[] { MountSide.Left, MountSide.Right })
        {
            var stand = ClimbsOnWay.Stand(side);
            var back = 0f;
            Vector2 at;
            do at = stand + ClimbsOnWay.OnHer(-back * Vector2.UnitY) - ClimbsOnWay.OnHer(default);
            while (Vector2.Distance(at, new(Head.X, Head.Z)) < FinishPlaces.FromClimbs && (back += 0.05f) <= FinishPlaces.ClimbsBack);
            var climbs = SaddleRoom.InWorld(her, new(at.X, 0.6f, at.Y));
            Assert.All(places, p => Assert.True(double.Hypot(p.X - climbs.X, p.Z - climbs.Z) >= FinishPlaces.FromClimbs - 0.001, $"{side}: {double.Hypot(p.X - climbs.X, p.Z - climbs.Z):0.00} m"));
        }
    }

    /// <summary>In her crater the ground is torn. They stand on it as it is; over the edge of a cliff there is none.</summary>
    [Fact]
    public void TheyStandOnTheGroundAsItIs()
    {
        var her = Her();
        var torn = All(her, at => her.Position.Y + Math.Sin(at.X * 3) * 0.9)[1..];
        Assert.Equal(6, torn.Length);
        Assert.All(torn, p => Assert.Equal(her.Position.Y + Math.Sin(p.X * 3) * 0.9 + FinishPlaces.High, p.Y, 3));
        Assert.Equal(4, All(her, at => at.Z > her.Position.Z + 7.2 ? her.Position.Y - 5 : her.Position.Y)[1..].Length);
        // Nobody knows how high it is: as high as she lies.
        Assert.All(All(her, static _ => null)[1..], p => Assert.Equal(her.Position.Y + FinishPlaces.High, p.Y, 3));
    }
}
