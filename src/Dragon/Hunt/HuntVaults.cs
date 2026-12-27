// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a hole at one of the game's vaults would meet: nothing; nobody can tell yet; a hollow so near under it that it would be a way in; or the vault's own walls.</summary>
internal enum VaultSays : byte { Digs, NotYet, Hollow, Walls }

/// <summary>
/// The land of a vault, a dungeon, a tomb or a hollow hall reaches a long way beyond its door, and most of it is meadow: a trap stands there as anywhere else, and her blows dig there (on 12-25 she found no place for
/// a dive in two fights). What has to stay whole is the vault itself, and nobody may get in from above. So the ground is looked through, cell by cell: how far under a hole the first hollow is, and where
/// something is built. By the map's own data that is better than any distance from the door: of the good places a third lies within 40 m of it, and beyond that every ninth has a hollow close under it.
/// Looked at in squares, one in each step, and kept: only she digs there. All places are in metres from the corner of the game's grid.
/// </summary>
/// <param name="read">What the cells of a box are made of.</param>
internal sealed class HuntVaults(HuntVaults.Reads read)
{
    /// <summary>So many cells each way and so many up, from that one on: 0 is air, from 128 on it is built; x goes fastest, then y, then z. False: they aren't there yet, and have been asked for.</summary>
    internal delegate bool Reads(int x, int y, int z, int side, int high, Span<byte> into);

    /// <summary>The places it is about. All others with a story or a use are left whole altogether.</summary>
    internal static readonly HashSet<string> Kinds = ["ancient-vault", "dungeon", "hollow-halls", "tomb"];
    /// <summary>So much ground stays over a hollow; so far a great hole stays from a wall, reckoned from its middle, and a small one from its edge.</summary>
    internal const float Roof = 6, Walls = 12, Beside = 1.5f;
    /// <summary>A hole is a great one from this radius of its ball on: her dive's (7.7 m) and the bowl round it. The ball of a flat hole is much wider than the hole: her fall's, the widest of the others, has 5.8 m.</summary>
    internal const float Great = 6;
    internal const float Cell = 0.5f;
    internal const int Side = 16;
    /// <summary>A hollow is as high as this at least: lower ones are only gaps between two cells.</summary>
    private const int Hollow = 2;
    /// <summary>What is read is so high, in metres: enough for holes on a slope too, so far under the first of them and over it.</summary>
    private const int High = 40, Slope = 11;
    /// <summary>So far over its deepest point something is still beside a hole.</summary>
    private const float Over = 11;

    private sealed class Square
    {
        internal int Low = int.MaxValue, Top = int.MinValue;
        /// <summary>For each column, in metres: how high its ground or what stands on it goes, how high the ceiling of the uppermost hollow in it is, and how high something built goes.</summary>
        internal readonly float[] Highest = new float[Side * Side], Ceiling = new float[Side * Side], Built = new float[Side * Side];
    }

    private readonly Dictionary<(int, int), Square> _known = [];
    private readonly Queue<(int X, int Z, int Low)> _asked = [];
    private readonly HashSet<(int, int)> _waits = [];
    private readonly byte[] _cells = new byte[Side * Side * (int)(High / Cell)];

    internal int Known => _known.Count;
    internal int Waiting => _asked.Count;

    /// <summary>Looks at one more square that somebody has asked about.</summary>
    internal void Step()
    {
        if (!_asked.TryDequeue(out var next)) return;
        // First of all: where reading it goes wrong, whoever wants to know asks for it again.
        _waits.Remove((next.X, next.Z));
        if (!Look(next.X, next.Z, next.Low) && _waits.Add((next.X, next.Z))) _asked.Enqueue(next);
    }

    private bool Look(int x, int z, int low)
    {
        const int high = (int)(High / Cell);
        if (!read(x * Side, (int)(low / Cell), z * Side, Side, high, _cells)) return false;
        if (!_known.TryGetValue((x, z), out var square)) _known[(x, z)] = square = new();
        (square.Low, square.Top) = (low, low + High);
        for (var k = 0; k < Side; k++)
            for (var i = 0; i < Side; i++)
            {
                var (highest, ceiling, built, air) = (float.MinValue, float.MinValue, float.MinValue, 0);
                for (var j = 0; j < high; j++)
                {
                    var of = _cells[(k * high + j) * Side + i];
                    if (of == 0)
                    {
                        air++;
                        continue;
                    }
                    if (air >= Hollow) ceiling = low + j * Cell;
                    air = 0;
                    highest = low + (j + 1) * Cell;
                    if (of >= 128) built = highest;
                }
                (square.Highest[k * Side + i], square.Ceiling[k * Side + i], square.Built[k * Side + i]) = (highest, ceiling, built);
            }
        return true;
    }

    /// <summary>What a ball of that radius would meet there. What isn't known yet is looked at in the next steps.</summary>
    internal VaultSays Says(double x, double y, double z, float radius, HuntDig? place = null)
    {
        // For the place, its floor is in metres from the grid's origin. Only the circular cut reaches the walls, even though its columns need a much taller protection sphere.
        if (place is { } cut) radius = cut.Radius;
        var bottom = place is { } level ? level.At.Y - radius * level.Low.Length() : (float)y - radius;
        var walls = radius >= Great ? Walls : radius + Beside;
        var reach = Math.Max(walls, radius);
        var says = VaultSays.Digs;
        var low = (int)Math.Floor(bottom - Roof - Hollow * Cell) - Slope;
        var (left, right, front, back) = (In(x - reach), In(x + reach), In(z - reach), In(z + reach));
        for (var b = front; b <= back; b++)
            for (var a = left; a <= right; a++)
            {
                if (!_known.TryGetValue((a, b), out var square) || square.Low > bottom - Roof - Hollow * Cell || square.Top < bottom + Over)
                {
                    if (_waits.Add((a, b))) _asked.Enqueue((a, b, low));
                    says = says == VaultSays.Digs ? VaultSays.NotYet : says;
                    continue;
                }
                for (var k = 0; k < Side; k++)
                    for (var i = 0; i < Side; i++)
                    {
                        var (dx, dz) = ((a * Side + i + 0.5) * Cell - x, (b * Side + k + 0.5) * Cell - z);
                        var off = dx * dx + dz * dz;
                        var one = k * Side + i;
                        if (off <= walls * walls && square.Built[one] > bottom) return VaultSays.Walls;
                        if (off >= radius * radius) continue;
                        var under = place is { } p
                            ? HuntGround.PlaceFloor(new((float)dx, 0, (float)dz), new(0, p.At.Y, 0), radius, p.Level, p.Low) ?? float.MaxValue
                            : (float)(y - Math.Sqrt(radius * radius - off));
                        // Only where it takes any ground at all.
                        if (square.Highest[one] > under && square.Ceiling[one] > under - Roof) says = VaultSays.Hollow;
                    }
            }
        return says;
    }

    private static int In(double metres) => (int)Math.Floor(metres / (Side * Cell));
}
