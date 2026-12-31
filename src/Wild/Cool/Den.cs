// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A candidate in the baked terrain. Foot lies against the cliff. Yaw points out from it.
/// Side is +1 to the right of somebody looking into the wall. Height is only a hint for finding the lip.</summary>
internal sealed record DenSite(WorldPosition Foot, double Yaw, int Side, double Height, uint Place, bool Old)
{
    internal WorldPosition At(double outwards, double up = 0, double across = 0)
    {
        var p = Flat.Of(Foot).Along(Yaw, outwards).Along(Yaw - 90, across * Side);
        return new(p.X, Foot.Y + up, p.Z);
    }

    internal Vector3 Normal => new((float)Math.Sin(Yaw * Math.PI / 180), 0, (float)Math.Cos(Yaw * Math.PI / 180));
    internal Vector3 Right => Vector3.Cross(Normal, Vector3.UnitY);
    internal double Out(WorldPosition at) => (at.X - Foot.X) * Normal.X + (at.Z - Foot.Z) * Normal.Z;
    internal double Across(WorldPosition at) => ((at.X - Foot.X) * Right.X + (at.Z - Foot.Z) * Right.Z) * Side;
}

/// <summary>The den as it is in this world. Re-read when a body is born, even at a remembered home.
/// Depths are measured out from the wall on two vertical lines, the climb and the seam.</summary>
internal sealed record Den(DenSite Site, WorldPosition Stone, WorldPosition Pool, WorldPosition Shelf, double Width, double[,] Depths)
{
    internal WorldPosition Vent { get; init; }
    /// <summary>Where the drops fall: on the real ground under the stain. The rider still gets off at the pool.</summary>
    internal WorldPosition Puddle { get; init; }
    internal double Height => Shelf.Y - Stone.Y;
    internal WorldPosition Seam => Wall(Width, Height / 2);
    /// <summary>The wet stain on the wall, from the seam down. A wall may come forward below its seam: on the seam's own depth the lower end would lie inside the rock.</summary>
    internal WorldPosition Stain => Seeps(0, Height / 2);
    internal WorldPosition Seeps(double clear, double up)
    {
        var face = Site.Out(Seam);
        for (var row = 0; row + 1 < (Depths.GetLength(0) + 1) / 2.0; row++) face = Math.Max(face, Depths[row, 1]);
        return Site.At(face + clear, Stone.Y - Site.Foot.Y + up, Width);
    }
    internal WorldPosition Wall(double across, double up, double clear = 0)
    {
        var row = Math.Clamp(up / Height * (Depths.GetLength(0) + 1) - 1, 0, Depths.GetLength(0) - 1);
        var i = (int)row;
        var blend = Math.Clamp(across / Width, 0, 1);
        double Depth(int j) => Depths[j, 0] * (1 - blend) + Depths[j, 1] * blend;
        var depth = Depth(i) + (Depth(Math.Min(i + 1, Depths.GetLength(0) - 1)) - Depth(i)) * (row - i);
        return Site.At(depth + clear, Stone.Y - Site.Foot.Y + up, across);
    }
}

internal interface IDenGround
{
    bool NearPlace(uint tag, WorldPosition at, double range);
    /// <summary>The first surface and what it gives when mined. Zero also counts as a hit, but never as rock.</summary>
    (Probe Found, WorldPosition At, uint Item) Rock(WorldPosition from, WorldPosition to);
}

/// <summary>Part of SpotSearch. One question at a time, including underground, where searching down
/// from the sky would find a roof. A refused ray never strikes a place from the book.</summary>
internal sealed class DenSurvey(DenSite site, WildLife wild, bool visiting = false)
{
    private readonly CoolLife life = wild.Cools!;
    private readonly double[,] _depths = new double[wild.Cools!.Rows, 2];
    private int _look;
    private WorldPosition _stone, _vent, _pool, _shelf;
    internal DenSite Site => site;
    internal Den? Found { get; private set; }

    internal Probe Step(ISpotHost host, ref int left)
    {
        if (host is not IDenGround world || !visiting && !world.NearPlace(site.Place, site.Foot, life.Region)) return Probe.No;
        while (left > 0)
        {
            left--;
            var result = Look(host, world);
            if (result != Probe.Yes) return result;
            _look++;
            if (Found is not null) return Probe.Yes;
        }
        return Probe.Later;
    }

    private Probe Look(ISpotHost host, IDenGround world)
    {
        // A flat stone, the vent to one side, room to back away and to get on, and dry footing at the edge of the pool.
        if (_look < 5)
        {
            var p = _look switch
            {
                1 => site.At(life.Out, 0, -life.Vent),
                2 => site.At(life.Out + life.Back),
                3 => site.At(life.Out, 0, life.Width),
                4 => site.At(life.Out - life.Bank),
                _ => site.At(life.Out),
            };
            var (answer, ground, _) = host.Top(Flat.Of(p), p.Y + life.Room, life.Room * 2, wild);
            if (answer != Probe.Yes) return answer;
            if (Math.Abs(ground.Y - (_look == 0 ? p.Y : _stone.Y)) > life.Even || host.Water(ground)) return Probe.No;
            if (_look == 0) _stone = ground;
            if (_look == 1) _vent = ground;
            if (_look == 3)
            {
                // Let the droplets meet the surface of a shallow pool if there is one. On dry stone
                // it is the damp patch left by the vent itself, a little below or level with the bank.
                var wet = host.Depth(ground) ?? 0;
                if (wet > WildNumbers.Wades || wet <= 0 && ground.Y > _stone.Y + life.Even / 2) return Probe.No;
                _pool = ground with { Y = ground.Y + wet };
            }
            return Probe.Yes;
        }
        if (_look == 5)
        {
            var lip = site.At(-life.Bank, site.Height);
            var (answer, surface, _) = host.Top(Flat.Of(lip), lip.Y + life.Room, life.Room * 2, wild);
            if (answer != Probe.Yes) return answer;
            _shelf = surface;
            return surface.Y - _stone.Y >= life.High && !host.Water(surface) ? Probe.Yes : Probe.No;
        }
        if (_look == 6 + _depths.Length)
        {
            // From the lowest row down there is air before the wall. No ground there spoils no den: the drops fall at the pool then.
            var den = new Den(site, _stone, _pool, _shelf, life.Width, _depths) { Vent = _vent };
            var low = den.Height / (life.Rows + 1);
            var from = den.Seeps(life.Drip, low);
            var (answer, ground, _) = host.Top(Flat.Of(from), from.Y, low + life.Even, wild);
            if (answer == Probe.Later) return answer;
            Found = den with { Puddle = answer == Probe.Yes ? ground with { Y = ground.Y + (host.Depth(ground) ?? 0) } : _pool };
            return Probe.Yes;
        }
        var (row, col) = ((_look - 6) / 2, (_look - 6) % 2);
        var up = _stone.Y - site.Foot.Y + (_shelf.Y - _stone.Y) * (row + 1) / (life.Rows + 1);
        var (found, wall, rock) = world.Rock(site.At(life.Out, up, col * life.Width), site.At(-life.Out, up, col * life.Width));
        if (found != Probe.Yes) return found;
        if (!(visiting ? life.Rocks.Contains(rock) : rock == (site.Old ? life.Basalt : life.Limestone))) return Probe.No;
        var depth = _depths[row, col] = site.Out(wall);
        if (Math.Abs(depth) > life.Rough || row > 0 && Math.Abs(depth - _depths[row - 1, col]) > life.Rough ||
            col > 0 && Math.Abs(depth - _depths[row, 0]) > life.Rough) return Probe.No;
        return Probe.Yes;
    }
}
