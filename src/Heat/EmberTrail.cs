// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The prints in one world. They outlast their riders, but never the world.</summary>
internal sealed class EmberTrail(IBlowHost host, IHeatHost fire)
{
    // Leave room in the game's 1,024 effects for other players, combat and scenery.
    internal const int Most = 96;
    /// <summary>Seconds in which a print goes out before its time. Kiln only cuts a look off or lets it glow to its end.</summary>
    internal const double Fades = 0.3;
    private const double LookEvery = 0.2;
    /// <param name="Spot">Where the first print lay whose place this one has taken.</param>
    /// <param name="Shows">False once a newer print glows in its place. It burns on to its end, as if both still lay there.</param>
    private readonly record struct Print(EntityId Body, EntityId Rider, WorldPosition At, double Radius, int Harm, double Until, VfxHandle Look, WorldPosition Spot, bool Shows = true);
    private readonly List<Print> _prints = [];
    private readonly List<(VfxHandle Look, double Until)> _fading = [];
    private readonly Dictionary<EntityId, double> _burnt = [];
    /// <summary>Who is near the trail of each.</summary>
    private readonly Dictionary<EntityId, Around> _around = [];
    private readonly HashSet<EntityId> _seen = [];
    private double _clock, _next, _looked;

    internal int Count => _prints.Count;

    /// <summary>How near another print's middle has to be to lie on it: a palm, a third of the print's radius.</summary>
    internal static double Palm(Heat.Prints trail) => trail.Radius / 3;

    internal void Lay(Heat.Prints trail, EntityId body, EntityId rider, WorldPosition at, Quaternion turn, double strength, bool heard = false)
    {
        var spot = TakePlaces(body, at, Palm(trail));
        MakeRoom(trail.Limit, body);
        MakeRoom(Most);
        var harm = Balance.Scorch(trail, host.LevelOf(body), host.Rules.DamageFactor * strength);
        _prints.Add(new(body, rider, at, trail.Radius, harm, _clock + trail.Seconds, fire.Print(trail, at, turn), spot));
        if (heard) fire.Sizzle(trail.Sound, at);
    }

    // The hind foot steps where the hand stood: one print glows there, not two outlines. The new one also has to cover the spot the
    // older one stood for, or at a creep each step would put out the last and leave no trail.
    private WorldPosition TakePlaces(EntityId body, WorldPosition at, double palm)
    {
        var spot = at;
        for (var i = 0; i < _prints.Count; i++)
        {
            var old = _prints[i];
            if (!old.Shows || old.Body != body || at.DistanceTo(old.At) > palm || at.DistanceTo(old.Spot) > palm) continue;
            if (at.DistanceTo(old.Spot) > at.DistanceTo(spot)) spot = old.Spot;
            Fade(old.Look);
            _prints[i] = old with { Look = default, Shows = false };
        }
        return spot;
    }

    // Only prints which show count. Nothing burns behind the oldest of them.
    private void MakeRoom(int most, EntityId? body = null)
    {
        var shown = 0;
        for (var i = _prints.Count - 1; i >= 0; i--)
        {
            if (body is { } own && _prints[i].Body != own) continue;
            if (_prints[i].Shows) shown++;
            if (shown < most) continue;
            Fade(_prints[i].Look);
            _prints.RemoveAt(i);
        }
    }

    private void Fade(VfxHandle look)
    {
        if (!look.IsNone) _fading.Add((look, _clock + Fades));
    }

    internal void Tick(double seconds)
    {
        _clock += seconds;
        if (_prints.Count == 0 && _burnt.Count == 0 && _fading.Count == 0) return;
        if (!host.Rules.StoredHeat || !host.Rules.EmberTrail)
        {
            Clear();
            return;
        }
        for (var i = _fading.Count - 1; i >= 0; i--)
        {
            var (look, until) = _fading[i];
            if (until > _clock)
            {
                fire.Dim(look, (until - _clock) / Fades);
                continue;
            }
            fire.End(look);
            _fading.RemoveAt(i);
        }
        for (var i = _prints.Count - 1; i >= 0; i--)
            if (_prints[i].Until <= _clock)
            {
                fire.End(_prints[i].Look);
                _prints.RemoveAt(i);
            }
        if (_clock >= _next) Looks();
        foreach (var (body, around) in _around)
            if (around.Takes() is { } foes) Burns(body, foes);
    }

    private void Looks()
    {
        (_looked, _next) = (_clock, _clock + LookEvery);
        foreach (var (foe, until) in _burnt)
            if (until <= _clock) _burnt.Remove(foe);

        // One creature search per trail, not per foot. Test the actual places in 3D so a cave roof separates two routes.
        _seen.Clear();
        foreach (var first in _prints)
        {
            if (!_seen.Add(first.Body)) continue;
            var radius = first.Radius;
            foreach (var print in _prints)
                if (print.Body == first.Body) radius = Math.Max(radius, first.At.DistanceTo(print.At) + print.Radius);
            if (!_around.TryGetValue(first.Body, out var around)) _around[first.Body] = around = host.Around();
            around.Looks(first.At, radius);
        }
        foreach (var body in _around.Keys)
            if (!_seen.Contains(body)) _around.Remove(body);
    }

    private void Burns(EntityId body, IReadOnlyList<EntityId> foes)
    {
        foreach (var foe in foes)
        {
            if (foe.IsPlayer || _burnt.ContainsKey(foe) || host.PositionOf(foe) is not { } feet) continue;
            foreach (var print in _prints)
            {
                if (print.Body != body || print.Harm <= 0 || print.At.DistanceTo(feet) > print.Radius) continue;
                if (foe != print.Body && foe != print.Rider && fire.Hostile(foe))
                {
                    // One pulse per second across all overlapping trails, even those of several riders. It counts from the look: the answer may have come a step later.
                    _burnt[foe] = _looked + 1;
                    fire.Scorch(foe, print.Harm, print.Rider);
                }
                break;
            }
        }
    }

    internal void Clear()
    {
        foreach (var print in _prints) fire.End(print.Look);
        foreach (var (look, _) in _fading) fire.End(look);
        _prints.Clear();
        _fading.Clear();
        _burnt.Clear();
        _around.Clear();
    }
}
