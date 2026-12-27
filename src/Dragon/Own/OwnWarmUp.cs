// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// Landings on land that is made up, with nobody on her, while the mod loads: her search for a place goes through code that .NET only compiles as it runs, and the first rider who came down would wait
/// for that in the middle of it (<see cref="WarmUp"/>). Nothing of the game is asked.
/// </summary>
internal static class OwnWarmUp
{
    /// <summary>Hills, some thousand trees and walls, and Shroud that kills to one side.</summary>
    private sealed class Land : IOwnLand
    {
        private readonly OwnThings _things;

        internal Land()
        {
            var random = new Random(1);
            HuntSolid[] all = [.. Enumerable.Range(0, 6000).Select(i =>
            {
                var (x, z, wide) = (random.NextDouble() * 800 - 400, random.NextDouble() * 800 - 400, i % 50 == 0 ? 20 : 0.4 + random.NextDouble() * 2);
                return new HuntSolid("", new(x, High(x, z) - 1, z), new(x + wide, High(x, z) + 2 + random.NextDouble() * 12, z + wide));
            })];
            _things = new((_, _) => new Look(all));
        }

        internal static double High(double x, double z) => 5 * Math.Sin(x / 45) + 4 * Math.Cos(z / 60);
        internal void Looks(double now, Vector3 at, float heading) => _things.Step(now, at, heading);

        public double? Ground(Vector3 place) => High(place.X, place.Z);
        public bool? Clear(Vector3 from, Vector3 to) => true;
        public bool Wet(Vector3 ground) => false;
        public bool? Deadly(Vector3 ground) => ground.X > 60;
        public IHuntLook Around(Vector3 min, Vector3 max) => _things.Around(min, max, Off);
        public Vector3 Off(WorldPosition at) => new((float)at.X, (float)at.Y, (float)at.Z);
    }

    private sealed class Look(IReadOnlyList<HuntSolid> all) : IHuntLook
    {
        public IReadOnlyList<HuntSolid>? Next() => all;
    }

    /// <summary>By hand and with Sneak in turn, each time from elsewhere.</summary>
    /// <param name="stops">The mod goes.</param>
    /// <returns>How often she found her way down.</returns>
    internal static int Fly(Func<bool> stops)
    {
        const float step = 0.05f, size = 1;
        var (land, lands) = (new Land(), 0);
        for (var flight = 0; flight < 10; flight++)
        {
            var heading = flight * 36f;
            var velocity = Vector3.Transform(new Vector3(0, -3, 19), HuntWay.Level(heading));
            var at = new Vector3(flight * 12 - 80, (float)Land.High(flight * 12 - 80, 0) + 26, 0);
            var down = new OwnDown(flight % 2 == 1, new(1, 0, false, false, false, 0, null, 0), 26, velocity.Length(), false);
            land.Looks(flight * 100, at, heading);
            land.Looks(flight * 100 + 1, at, heading);
            OwnRoom? room = null;
            IReadOnlyList<OwnWayIn> ways = [];
            for (var i = 0; i < 120 && !stops(); i++, at += velocity * step)
            {
                var over = at.Y - (float)Land.High(at.X, at.Z);
                if (over < 1) velocity.Y = 0;
                down.Passes(step, true, over < OwnNumbers.FlownThere);
                room ??= new(land, down.Places(at, velocity, heading, over, size), false, size) { Ridden = true, Squeezes = down.Squeezes, TakesAny = down.TakesAny, More = OwnNumbers.RoomMore, Rough = down.Rough, FlownFrom = at };
                if (room.Step() is not { } found) continue;
                if (found) ways = room.Ways;
                else down.Again();
                var feet = new OwnFeet(land, velocity, HuntWay.Level(heading), DragonClips.Glide, 0) { Solids = room.Solids!, Boxes = room.Boxes, Carries = true, Size = size, Squeezes = down.Squeezes };
                room = null;
                if (ways.Count == 0 || !feet.TryLand(at, ways, OwnNumbers.RiddenPulls, OwnNumbers.RiddenKeeps, OwnNumbers.NearFastest)) continue;
                lands++;
                break;
            }
        }
        return lands;
    }
}
