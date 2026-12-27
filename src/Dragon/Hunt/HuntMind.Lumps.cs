// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Something that flies through the air and bursts where it comes down.</summary>
/// <param name="Wide">Whoever is so near to where it bursts is hurt; and thrown, all of it, within <paramref name="Near"/>.</param>
/// <param name="Takes">Of a hunter's full health, in the best armor (<see cref="HuntHarm"/>): near it, and at its rim.</param>
/// <param name="Pool">What it leaves burns so wide, and for so many seconds.</param>
internal sealed record HuntLump(HuntBlow By, DragonDoes Shows, float Wide, float Near, (double Near, double Rim) Takes, float Pool, double Burns)
{
    internal static readonly HuntLump
        Gob = new(HuntBlow.Spit, DragonDoes.Spit, 3.2f, 1.3f, (0.35, 0.21), 2.6f, 8),
        // One of many: less of the ground burns, and not for so long.
        Rains = new(HuntBlow.Rains, DragonDoes.Spit, 3.2f, 1.3f, (0.35, 0.21), 2.2f, 5),
        // Out of the crater of her dive: up out of sight and down again; and small, flat over the ground, as she bursts out of it.
        Rock = new(HuntBlow.Rocks, DragonDoes.Rock, 2.5f, 1.2f, (0.45, 0.3), 2, 4) { Digs = 3 },
        Chip = new(HuntBlow.Rocks, DragonDoes.Rock, 1.6f, 0.8f, (0.22, 0.15), 1.3f, 4) { Digs = 2, Hard = 0.6f },
        // A glowing link of the chains, as she tears herself free.
        Link = new(HuntBlow.Chains, DragonDoes.Links, 1.5f, 0.7f, (ChainNumbers.PieceTakes, 0.07), 0, 0) { Hard = 0.3f };

    /// <summary>For the show: a small one is less than 1.</summary>
    internal float Hard { get; private init; } = 1;
    /// <summary>The width of the hole it makes; 0: as a gob does.</summary>
    internal float Digs { get; private init; }
}

/// <summary>What comes down a while after the blow: gobs of pitch, one alone and many at once; and the trench her breath has torn open, which bursts.</summary>
internal sealed partial class HuntMind
{
    private readonly List<(HuntLump What, Vector3 At, double In)> _lumps = [];
    /// <summary>Pieces of the trench that will burst.</summary>
    private readonly List<(Vector3 At, Vector3 Way, double In)> _seams = [];
    /// <summary>So many pieces her jet has torn open so far.</summary>
    private int _ripped;

    /// <summary>It is thrown: from now on one sees where it will burst.</summary>
    private void Throws(HuntLump what, Vector3 from, Vector3 to, double takes)
    {
        // The step it is thrown in is over already for what burns and flies.
        _lumps.Add((what, to, takes + _passes));
        // Its way is all of it: from her mouth to where it comes down.
        _host.Does(new(what.Shows, DragonPhase.Sign, to, to - from, what.Wide, what.Hard, (float)takes));
    }

    /// <summary>One gob at whoever it is meant for.</summary>
    private void Spits()
    {
        if (!_hunters.TryGetValue(_aim, out var meant)) return;
        var far = meant.Now.Flies ? (meant.Now.At - Mouth).Length() : DragonPrey.Flat(meant.Now.At - Mouth);
        var takes = Alone(Meets(meant, Mouth, Math.Max(far / HuntNumbers.GobFlies, HuntNumbers.GobAtLeast), HuntNumbers.GobAtLeast));
        if (_senses.TryGetValue(_aim, out var knows)) knows.Spits++;
        // Half of the way they run meanwhile: it bursts wide enough for whoever runs on and for whoever stops.
        var (what, to) = meant.Now.Flies ? Catches(HuntLump.Gob, meant, takes) : (HuntLump.Gob, meant.Now.At + meant.Goes * (float)(takes / 2));
        Throws(what, FromHerJaws(HuntClips.Of(HuntBlow.Spit), HuntStroke.Of(HuntBlow.Spit).Sign), to, takes);
        meant.GobTill = _clock + takes + HuntNumbers.GobLands;
    }

    /// <summary>For whoever flies: where they will be if they fly on. High up it bursts in the air, and nothing of it burns on the ground.</summary>
    private (HuntLump What, Vector3 To) Catches(HuntLump what, Hunter meant, double takes)
    {
        var to = meant.Now.At + meant.Soars * (float)takes;
        var ground = GroundAt(to) ?? _ground;
        return to.Y - ground > HuntNumbers.PoolHigh ? (what with { Pool = 0, Burns = 0 }, to) : (what, to with { Y = ground });
    }

    /// <summary>For whoever hangs on a wall or a rope: right where they are now, so that letting go and climbing on both get them out of it. The ground that is known there may be the top of that wall.</summary>
    private (HuntLump What, Vector3 To) Hangs(HuntLump what, Vector3 at) =>
        GroundAt(at) is { } ground && Math.Abs(at.Y - ground) <= HuntNumbers.PoolHigh ? (what, at with { Y = ground }) : (what with { Pool = 0, Burns = 0 }, at);

    /// <summary>Whom her gobs go to, one after the other.</summary>
    private List<EntityId> _rainsOn = [];

    /// <summary>High into the air, one for everybody; and where fewer are there than she spits, the others come down beside them, where they would run to.</summary>
    private void Rains(double before)
    {
        // Always in the same order, or somebody would get two of them: whom nothing has hit for longest as she begins gets the first.
        if (before < HuntClips.Spits[0]) _rainsOn = [.. _hunters.Values.OrderByDescending(Unhurt).ThenBy(h => h.Now.Entity.Value).Select(h => h.Now.Entity)];
        var all = _hunters.Values.Where(h => May(h.Now) && Local(h.Now.At).Length() <= HuntNumbers.SeesWithin).OrderBy(h => _rainsOn.IndexOf(h.Now.Entity) is >= 0 and var at ? at : _rainsOn.Count).ThenBy(h => h.Now.Entity.Value).ToList();
        if (all.Count == 0) return;
        for (var i = 0; i < HuntClips.Spits.Count; i++)
        {
            if (before >= HuntClips.Spits[i] || _blowIn < HuntClips.Spits[i]) continue;
            for (var n = i; n < Math.Max(all.Count, HuntClips.Spits.Count); n += HuntClips.Spits.Count)
            {
                var takes = Alone(HuntNumbers.RainFalls);
                var (what, to) = all[n % all.Count] is { Now.Flies: true } flies ? Catches(HuntLump.Rains, flies, takes) : (HuntLump.Rains, all[n % all.Count].Now.At);
                if (n >= all.Count) to += Vector3.Transform(Vector3.UnitZ * (float)_dice.Between(HuntNumbers.RainsBeside.From, HuntNumbers.RainsBeside.To), HuntWay.Level((float)_dice.Between(0, 360)));
                else
                {
                    Means(all[n]);
                    all[n].GobTill = _clock + takes + HuntNumbers.GobLands;
                }
                Throws(what, FromHerJaws(HuntClips.Of(HuntBlow.Rains), HuntClips.Spits[i]), to, takes);
            }
        }
    }

    /// <summary>In so many seconds, or a little later: never two at the same moment.</summary>
    private double Alone(double takes)
    {
        while (_lumps.Any(l => Math.Abs(l.In - _passes - takes) < HuntNumbers.RainEvery)) takes += 0.05;
        return takes;
    }

    /// <summary>What flies comes down.</summary>
    private void Bursts(double seconds)
    {
        for (var i = _lumps.Count - 1; i >= 0; i--)
        {
            var (what, at, left) = _lumps[i];
            if ((left -= seconds) > 0)
            {
                _lumps[i] = (what, at, left);
                continue;
            }
            _lumps.RemoveAt(i);
            _host.Does(new(what.Shows, DragonPhase.Now, at, Reach: what.Wide, Hard: what.Hard, Seconds: (float)what.Burns));
            // In the air nothing is left of it.
            if (what.Burns > 0)
            {
                Kindles(at, what.Burns, what.Pool, what.By);
                Scratches(HuntScar.Spit, at, size: what.Digs);
            }
            foreach (var hunter in Reached)
            {
                var off = hunter.Now.At - at;
                if (!May(hunter.Now) || Through(hunter) || Math.Abs(off.Y) > HuntNumbers.PoolHigh + 1 || DragonPrey.Flat(off) is var far && far > what.Wide) continue;
                var near = far <= what.Near;
                var (how, way) = Flies(hunter.Now.At, near ? HuntThrow.Near : HuntThrow.Shoves, From(at, off));
                Lands(new(hunter.Now.Entity, what.By, near ? what.Takes.Near : what.Takes.Rim) { Throws = how, Way = way, Blocks = true, Burns = true, From = at });
            }
        }
    }

    /// <summary>Away from a place; right on it, away from her.</summary>
    private Vector3 From(Vector3 at, Vector3 off)
    {
        var away = off with { Y = 0 };
        return Vector3.Normalize(away.Length() > 0.2f ? away : DragonPrey.Flat(at - _way!.Feet) > 0.2f ? (at - _way.Feet) with { Y = 0 } : Ahead);
    }

    // ------------------------------------------------------------------------------------------ the trench that bursts

    /// <summary>A trench her breath has torn open: where its first piece is, which way it runs, and how many there are, one every <see cref="HuntNumbers.SeamEvery"/>.</summary>
    private readonly record struct Trench(Vector3 At, Vector3 Way, int Pieces);
    private readonly List<Trench> _trenches = [];
    /// <summary>The older one her jet is about to run into.</summary>
    private Crossing? _crosses;
    /// <param name="Far">Metres from her feet to where they cross.</param>
    /// <param name="On">Metres along the older one, from its first piece.</param>
    private readonly record struct Crossing(Trench Of, float Far, float On);

    /// <summary>Her jet runs along the ground away from her: what it has passed glows, and bursts a while later.</summary>
    private void Rips()
    {
        var (feet, way) = (_way!.Feet, Vector3.Transform(Vector3.UnitZ, HuntWay.Level(_blowYaw)));
        var far = HuntStroke.MeetsAt(_blowIn);
        if (_ripped == 0) _crosses = _rages ? RunsInto(feet, way) : null;
        for (; _ripped < HuntNumbers.Seams && HuntNumbers.SeamFrom + _ripped * HuntNumbers.SeamEvery <= far; _ripped++)
        {
            Glows(OnGround(feet + way * (HuntNumbers.SeamFrom + _ripped * HuntNumbers.SeamEvery)), way, HuntNumbers.SeamBursts);
            if (_ripped == HuntNumbers.Seams - 1) LeavesOpen(new(feet + way * HuntNumbers.SeamFrom, way, HuntNumbers.Seams));
        }
        if (_crosses is not { } old || far < old.Far) return;
        // It runs into the old one, and on in that to both sides: a cross of fire.
        _crosses = null;
        for (var i = 0; i < old.Of.Pieces; i++)
            _glows.Add((Math.Abs(i * HuntNumbers.SeamEvery - old.On) / HuntNumbers.RunsAlong, OnGround(old.Of.At + old.Of.Way * (i * HuntNumbers.SeamEvery)), old.Of.Way, HuntNumbers.SeamBursts));
        _host.Say($"her line of fire crosses an older one {old.Far:0} m before her");
    }

    private void LeavesOpen(Trench trench)
    {
        if (_trenches.Count >= HuntNumbers.TrenchesMost) _trenches.RemoveAt(0);
        _trenches.Add(trench);
    }

    /// <summary>Which of her older trenches a line of fire from there would run across: the one it meets most squarely. One that it only grazes doesn't count.</summary>
    private Crossing? RunsInto(Vector3 feet, Vector3 way)
    {
        Crossing? best = null;
        var most = HuntNumbers.CrossesFrom;
        foreach (var trench in _trenches)
        {
            // The sine of the angle between them; and how far it is on each of them to where they meet.
            var by = way.X * trench.Way.Z - way.Z * trench.Way.X;
            if (Math.Abs(by) < most) continue;
            var off = trench.At - feet;
            var (far, on) = ((off.X * trench.Way.Z - off.Z * trench.Way.X) / by, (off.X * way.Z - off.Z * way.X) / by);
            if (far < HuntNumbers.SeamFrom || far > HuntStroke.LineTo || on < 0 || on > (trench.Pieces - 1) * HuntNumbers.SeamEvery) continue;
            (best, most) = (new(trench, far, on), Math.Abs(by));
        }
        return best;
    }

    /// <summary>A piece of torn ground glows, and will burst.</summary>
    private void Glows(Vector3 at, Vector3 way, double bursts)
    {
        _seams.Add((at, way, bursts + _passes));
        _host.Does(new(DragonDoes.Erupts, DragonPhase.Sign, at, way, HuntNumbers.SeamWide, Seconds: (float)bursts));
    }

    private void Erupts(double seconds)
    {
        for (var i = _seams.Count - 1; i >= 0; i--)
        {
            var (at, way, left) = _seams[i];
            if ((left -= seconds) > 0)
            {
                _seams[i] = (at, way, left);
                continue;
            }
            _seams.RemoveAt(i);
            _host.Does(new(DragonDoes.Erupts, DragonPhase.Now, at, way, HuntNumbers.SeamWide));
            // On the bottom of an older trench or of her great crater it is as deep under the meadow as whoever is down there.
            var level = Undug(at);
            foreach (var hunter in Reached)
            {
                var off = Undug(hunter.Now.At) - level;
                if (!May(hunter.Now) || Through(hunter) || hunter.Now.Flies || Math.Abs(off.Y) > HuntNumbers.PoolHigh || DragonPrey.Flat(off) > HuntNumbers.SeamWide) continue;
                // To the side they stand on, out of it.
                var side = off - way * Vector3.Dot(off, way);
                var (how, goes) = Flies(hunter.Now.At, HuntThrow.Near, DragonPrey.Flat(side) > 0.2f ? Vector3.Normalize(side with { Y = 0 }) : new(way.Z, 0, -way.X));
                Lands(new(hunter.Now.Entity, HuntBlow.Line, HuntNumbers.SeamTakes) { Throws = how, Way = goes, Burns = true, From = at });
            }
        }
    }
}
