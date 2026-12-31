// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal interface ISpotHost
{
    double Likes(Flat at, WildLife life);
    /// <summary>Which part of the world that is; null where nobody knows.</summary>
    Biome? BiomeAt(Flat at) => null;
    /// <summary>A player's base, a village, a camp: they keep away from there.</summary>
    bool Taken(Flat at, WildLife life);
    /// <summary>The first ground at a place under this height, so many metres down at the most. Where nobody was yet the game loads the world for it, one piece of 8 m each time
    /// it is asked, from the top down (lab 23); until the ground is reached the answer is <see cref="Probe.Later"/>. So a short way down is a quick answer.
    /// Whoever asks from inside the ground hears <see cref="Probe.No"/> too, but with the place they asked from; where there is only air there is no place.</summary>
    /// <param name="makesDo">What this animal makes do with there counts as earth as well.</param>
    (Probe Found, WorldPosition At, bool Earth) Top(Flat at, double from, double down, WildLife life, MakesDo? makesDo = null);
    /// <summary>On a voxel map verify the same grip as in flight before keeping a shelf.</summary>
    WallSense? NestWall() => null;
    bool Water(WorldPosition at);
    /// <summary>Metres of water over the ground, 0 where it is dry. Null: nobody can say in this step.</summary>
    double? Depth(WorldPosition ground);
    /// <summary>Whether the ground that the last look met there is the tar that this animal is at home in.</summary>
    bool Tar(WorldPosition ground, WildLife life) => false;
    /// <summary>Whether this ground lies in the shroud. Later as long as the game loads it; no where nobody can tell.</summary>
    Probe Shroud(WorldPosition ground) => Probe.No;
    /// <summary>Whether nothing solid lies between two places in the air. Later as long as the game loads it.</summary>
    Probe Free(WorldPosition from, WorldPosition to) => Probe.Yes;
}

/// <summary>Looks for the spot of one herd, a few looks at the ground in each step. The cheap questions come first. The ground has to be asked often until it answers
/// (<see cref="ISpotHost.Top"/>), so everything about a spot is asked side by side, in every step. For one that makes do (<see cref="WildLife.MakesDo"/>) all spots have a second turn after the last, by its own rule.</summary>
internal sealed class SpotSearch(HerdPlan plan, double chance, int from = 0)
{
    private static readonly (Probe, WorldPosition, bool) s_open = (Probe.Later, default, false);

    private Flat[] _spots = [.. plan.Spots()];
    /// <summary>The numbers of the spots it hasn't decided about, in the order it looks at them. From as many on as there are spots it is their second turn.</summary>
    private readonly List<int> _left = [.. Enumerable.Range(0, HerdPlan.SpotsOf(plan.Square)).Skip(from)];
    /// <summary>For one that lives on the heights: whether any of its spots is in a land it likes.</summary>
    private bool? _liked;
    /// <summary>How high each spot is comes before all else then, and they are looked at from the highest down. Null once that is known, and for all others.</summary>
    private HeightLook? _heights = plan.Life.Heights is null ? null : new([.. plan.Spots()]);

    // ---- of the spot it looks at
    /// <summary>How high its middle is nobody knows: it is looked for in pieces, from the top of the world down.</summary>
    private readonly (Probe Found, WorldPosition At, bool Earth)[] _sky = [.. Enumerable.Repeat(s_open, WildNumbers.SkyPieces)];
    private WorldPosition?[] _seen = [];
    /// <summary>The looks at its ground, so many each way, and the number of the one in the middle.</summary>
    private int _across;
    private int Middle => _across * _across / 2;
    /// <summary>How steep it may be there, and how much of it may be steeper.</summary>
    private double _slope, _maySlope;
    /// <summary>What it makes do with there; null: it has to be as it likes it best.</summary>
    private MakesDo? _makesDo;
    /// <summary>For one that lives on the heights: whether the ground right about the middle is even (<see cref="Heights.About"/>), four ways. They are asked with the others.</summary>
    private readonly bool[] _about = new bool[plan.Life.Heights is null ? 0 : 4];
    private double _top = WildNumbers.SkyTop;
    private int _next, _answers, _bare, _sloped, _rounds;
    private bool _begun, _heard;
    /// <summary>For one that lives at the water: it goes on from the first ground of the spot.</summary>
    private ShoreWalk? _shore;
    private NestSearch? _nest;
    private DenSurvey? _den;

    internal WildLife Life => plan.Life;
    /// <summary>It still finds out how high all its spots lie, which takes many looks (<see cref="HeightLook"/>).</summary>
    internal bool Measures => _heights is not null || _nest is not null;
    /// <summary>The number of the spot it looks at now.</summary>
    internal int At => _left.Count > 0 ? _left[0] : HerdPlan.SpotsOf(plan.Square);
    private Flat Spot => _spots[At % _spots.Length];
    internal bool Over { get; private set; }
    /// <summary>The spot, once there is one.</summary>
    internal WorldPosition? Found { get; private set; }
    internal double Likes { get; private set; }
    /// <summary>The ground of the last spot didn't come at all, or there is none all the way down: it is asked again after the others. Only ground that was seen is struck off.</summary>
    internal bool InVain { get; private set; }

    /// <summary>The spot it looks at now. Null at the end.</summary>
    internal Flat? Next(ISpotHost host)
    {
        if (_heights is not null && !Over)
        {
            // Where none of them is in a land it likes so much nothing has to be known of their ground.
            if (_liked ??= Array.Exists(_spots, spot => plan.Luck < chance * host.Likes(spot, plan.Life))) return plan.Middle;
            (_heights, Over) = (null, true);
        }
        while (!Over && !_begun)
        {
            if (_left.Count == 0)
            {
                Over = true;
                break;
            }
            Likes = host.Likes(Spot, plan.Life);
            _makesDo = At < _spots.Length ? null : plan.Life.MakesDo;
            if (plan.Luck < chance * Likes && _makesDo?.In(host.BiomeAt(Spot)) != false && !host.Taken(Spot, plan.Life))
            {
                var heights = plan.Life.Heights;
                (_begun, _across) = (true, _makesDo?.Across ?? heights?.Across ?? WildNumbers.LooksAcross);
                (_slope, _maySlope) = (_makesDo?.Slope ?? heights?.Slope ?? WildNumbers.Slope, _makesDo?.MaySlope ?? heights?.MaySlope ?? WildNumbers.MaySlope);
                _seen = new WorldPosition?[_across * _across];
            }
            else _left.RemoveAt(0);
        }
        return Over ? null : Spot;
    }

    /// <summary>Goes on looking. Returns how many looks at the ground it took: fewer than it may once everything open was asked in this step.</summary>
    internal int Step(ISpotHost host, int looks)
    {
        var taken = 0;
        InVain = false;
        while (taken < looks && Next(host) is { } spot)
        {
            if (Life.Cools is { } cool)
            {
                var survey = _den ??= new(cool.At(spot)!, Life);
                var left = Math.Min(looks - taken, WildNumbers.LooksPerStep / 2);
                taken += left;
                var result = survey.Step(host, ref left);
                taken -= left;
                if (result == Probe.Yes) (Found, Over) = (survey.Found!.Stone, true);
                else if (result == Probe.No) Another();
                else if (++_rounds >= WildNumbers.AsksInVain) Later();
                return taken;
            }
            if (_heights is { } heights)
            {
                taken += heights.Step(host, plan.Life, looks - taken);
                InVain = heights.InVain;
                if (!heights.Over) return taken;
                _heights = null;
                _spots = [.. heights.Highest(plan.Life.Heights!.Over)];
                _left.Clear();
                _left.AddRange(Enumerable.Range(0, _spots.Length * plan.Life.SearchedTimes).Skip(from));
                continue;
            }
            if (_nest is { } nest)
            {
                var left = looks - taken;
                var result = nest.Step(host, ref left);
                taken = looks - left;
                if (result == Probe.Yes) (Found, Over) = (nest.Found!.Value.Home, true);
                else if (nest.InVain) Later();
                else if (result == Probe.No) Another();
                if (result != Probe.No || InVain) return taken;
                continue;
            }
            if (_shore is { } shore)
            {
                var left = looks - taken;
                var home = shore.Step(host, ref left);
                taken = looks - left;
                if (home == Probe.Yes) (Found, Over) = (shore.Found!.Home, true);
                else if (home == Probe.No && shore.InVain) Later();
                else if (home == Probe.No) Another();
                if (home != Probe.No || InVain) return taken;
                continue;
            }
            if (_next == (_seen[Middle] is null ? _sky.Length : _seen.Length + _about.Length))
            {
                Round();
                return taken;
            }
            var i = _next++;
            if (_seen[Middle] is not { } middle)
            {
                if (_sky[i].Found != Probe.Later) continue;
                taken++;
                _sky[i] = host.Top(spot, _top - i * WildNumbers.SkyPiece, WildNumbers.SkyPiece + 1, plan.Life, _makesDo);
                if (_sky[i].Found == Probe.Later) continue;
                _heard = true;
                if (i == 0 && _top < WildNumbers.SkyHighest && _sky[0] is { Found: Probe.No } inside && inside.At != default)
                {
                    // It is a mountain, and higher than that.
                    _top = WildNumbers.SkyHighest;
                    Array.Fill(_sky, s_open);
                    _next = 0;
                    continue;
                }
                if (Array.TrueForAll(_sky, static piece => piece.Found == Probe.No))
                {
                    Later();
                    return taken;
                }
                // The highest ground counts, and what is over it has to be known for that.
                var top = Array.Find(_sky, static piece => piece.Found != Probe.No);
                if (top.Found == Probe.Yes && plan.Life.Waters is not null) _shore = new(top.At, plan.Life);
                else if (top.Found == Probe.Yes && plan.Life.Nests is not null) _nest = new(top.At, plan.Life);
                else if (top.Found == Probe.Yes && !Fits(host, Middle, top.At, top.Earth)) Another();
                else if (_seen[Middle] is not null) _next = 0;
            }
            else if (i < _seen.Length ? _seen[i] is null : !_about[i - _seen.Length])
            {
                taken++;
                var place = i < _seen.Length ? new Flat(spot.X + (i % _across - _across / 2) * WildNumbers.LookApart, spot.Z + (i / _across - _across / 2) * WildNumbers.LookApart)
                    : spot.Along(90 * (i - _seen.Length) + 45, plan.Life.Heights!.About);
                var (found, top, earth) = host.Top(place, middle.Y + WildNumbers.SkyOver, WildNumbers.SkyDown, plan.Life, _makesDo);
                if (found == Probe.Later) continue;
                _heard = true;
                // None so far up or down is a wall or a drop, and no meadow.
                if (found == Probe.No || !(i < _seen.Length ? Fits(host, i, top, earth) : Even(host, i - _seen.Length, top, middle))) Another();
                else if (_answers == _seen.Length + _about.Length)
                {
                    (Found, Over) = (middle, true);
                    return taken;
                }
            }
        }
        return taken;
    }

    private bool Even(ISpotHost host, int way, WorldPosition top, WorldPosition middle)
    {
        _about[way] = true;
        _answers++;
        return Math.Abs(top.Y - middle.Y) <= plan.Life.Heights!.Even && !host.Water(top);
    }

    /// <summary>Whether the ground can still be a meadow with this look at it.</summary>
    private bool Fits(ISpotHost host, int i, WorldPosition top, bool earth)
    {
        if (host.Water(top)) return false;
        _seen[i] = top;
        _answers++;
        if (!earth && ++_bare > _seen.Length * (1 - WildNumbers.MustBeEarth)) return false;
        var ways = 2 * _across * (_across - 1);
        var (x, z) = (i % _across, i / _across);
        return (x == 0 || Level(i - 1)) && (x == _across - 1 || Level(i + 1)) && (z == 0 || Level(i - _across)) && (z == _across - 1 || Level(i + _across));

        bool Level(int beside)
        {
            if (_seen[beside] is not { } other) return true;
            var slope = Math.Abs(top.Y - other.Y) / WildNumbers.LookApart;
            return slope <= WildNumbers.Wall && (slope <= _slope || ++_sloped <= ways * _maySlope);
        }
    }

    /// <summary>Everything that is open was asked once.</summary>
    private void Round()
    {
        _next = 0;
        if (_heard) _rounds = 0;
        // Its ground doesn't come: the others first.
        else if (++_rounds >= WildNumbers.AsksInVain) Later();
        _heard = false;
    }

    private void Later()
    {
        var last = _left[0];
        Another();
        _left.Add(last);
        InVain = true;
    }

    private void Another()
    {
        _left.RemoveAt(0);
        _den = null;
        Array.Fill(_sky, s_open);
        Array.Clear(_about);
        (_top, _next, _answers, _bare, _sloped, _rounds) = (WildNumbers.SkyTop, 0, 0, 0, 0, 0);
        (_begun, _heard, _shore, _nest) = (false, false, null, null);
    }
}
