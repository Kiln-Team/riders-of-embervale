// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal partial interface IHuntHost
{
    /// <summary>The fire that comes out from under her, for whoever shows it; and she was struck out of it.</summary>
    void Cloud(FireCloud fire) { }
    void CloudEnds() { }
}

/// <summary>Blows that go on by themselves after she has given them: the waves of a slam, and the fire that comes out from under her.</summary>
internal sealed partial class HuntMind
{
    /// <summary>One wave over the ground, and whoever it can't reach any more.</summary>
    private sealed class HuntRing { internal Vector3 At; internal float Far = HuntNumbers.RingFrom; internal readonly HashSet<EntityId> Past = []; }

    private readonly List<HuntRing> _rings = [];
    /// <summary>Slams in a row so far.</summary>
    private int _slams;

    /// <summary>Both hands are down: from between them it runs out over the ground.</summary>
    private void Rings()
    {
        HuntRing ring = new() { At = _way!.Feet + Vector3.Transform(HuntStroke.Seen(_blow).At, HuntWay.Level(_blowYaw)) };
        // Whoever is under her hands gets those.
        foreach (var hunter in Reached)
            if (HuntStroke.Hits(_blow, Local(hunter.Now.At, _blowYaw), 0)) ring.Past.Add(hunter.Now.Entity);
        _rings.Add(ring);
    }

    private void Runs(double seconds)
    {
        for (var i = _rings.Count - 1; i >= 0; i--)
        {
            var ring = _rings[i];
            ring.Far += HuntNumbers.RingSpeed * (float)seconds;
            foreach (var hunter in Reached)
            {
                var off = Undug(hunter.Now.At) - ring.At;
                var far = DragonPrey.Flat(off);
                if (far > ring.Far || ring.Past.Contains(hunter.Now.Entity)) continue;
                // It is as thick as this: whoever is off the ground or rolls at any moment while it goes by is through.
                if (Through(hunter) || hunter.Now.Flies || IsOver(hunter.Now.At, ring.At.Y)) ring.Past.Add(hunter.Now.Entity);
                else if (far <= ring.Far - HuntNumbers.RingThick)
                {
                    ring.Past.Add(hunter.Now.Entity);
                    if (!May(hunter.Now) || far > HuntNumbers.RingTo) continue;
                    var way = off with { Y = 0 };
                    Lands(new(hunter.Now.Entity, HuntBlow.Slam, far <= HuntNumbers.RingNear ? HuntNumbers.RingTakes : HuntNumbers.RingTakesFar)
                        { Throws = HuntThrow.Down, Way = far > 0.2 ? Vector3.Normalize(way) : Ahead, From = ring.At });
                }
            }
            if (ring.Far > HuntNumbers.RingTo + HuntNumbers.RingThick) _rings.RemoveAt(i);
        }
    }

    /// <summary>In the air, or on something that stands there: a wave over the ground goes by under them.</summary>
    /// <param name="level">Where nobody knows the ground: so high it is.</param>
    private bool IsOver(Vector3 at, float level) => at.Y - (GroundAt(at) ?? level) > HuntNumbers.RingUnder;

    /// <summary>One slam comes out of the other, if anybody is still there for it, until she is spent.</summary>
    private bool SlamsAgain()
    {
        if (!HuntStroke.IsSlam(_blow) || _blow == HuntBlow.SlamLast) return false;
        if (++_slams >= HuntNumbers.Slams[Part] || !_hunters.Values.Any(h => May(h.Now) && !h.Now.Flies && HuntStroke.Reaches(HuntBlow.Slam, Local(h.Now.At)))) return false;
        // Whoever isn't at her hands and has waited for long already isn't left for all three of them and her breath after that.
        if (Wait(HuntBlow.Slam, HuntNumbers.SlamsTake * (HuntNumbers.SlamsSpend - _slams) / HuntNumbers.SlamsSpend, HuntNumbers.LongMost)) return false;
        Begins(_slams == HuntNumbers.SlamsSpend - 1 ? HuntBlow.SlamLast : HuntBlow.SlamAgain, _aim);
        return true;
    }

    // ---------------------------------------------------------------------------------------- the fire under her

    /// <summary>What the cloud does to one of them.</summary>
    private sealed class Scorched
    {
        /// <summary>Seconds until it takes something again: in the cloud, in one of its patches, and burning on after it.</summary>
        internal double In = HuntNumbers.CloudFirst, Patch, On;
        /// <summary>Until when they burn.</summary>
        internal double Until = double.MinValue;
    }

    private FireCloud? _cloud;
    private double _cloudAt;
    private readonly Dictionary<EntityId, Scorched> _scorched = [];
    internal FireCloud? Cloud => _cloud;

    /// <summary>Her fire goes down between her hands, from then to then.</summary>
    private void Bellies(double before)
    {
        var (from, to) = HuntClips.BellyBurns;
        if (before < from && _blowIn >= from)
        {
            var way = _way!;
            _cloud = FireCloud.Begins(way.Feet, way.Yaw, at => _floor?.Height(at), _host.Clear);
            // It goes on from here with everything else that burns, in this step too.
            _cloudAt = before;
            _host.Cloud(_cloud);
            Burning(true);
        }
        if (before < to && _blowIn >= to) Burning(false);
    }

    private void Burning(bool on)
    {
        // Struck before it came there is only the light in her throat to put out.
        if (on || _burns) _moments.Add(on ? DragonMoment.Breathes : DragonMoment.StopsBreathing);
        _burns = on;
        _host.Does(new(DragonDoes.Breath, on ? DragonPhase.Now : DragonPhase.Over, Mouth, HuntNumbers.BellyWay(Ahead), FireCloud.Full, Seconds: on ? (float)(HuntClips.BellyBurns.To - HuntClips.BellyBurns.From) : 0));
    }

    /// <summary>She was struck out of it: nothing of it is left. Once her breath has ended it goes on without her.</summary>
    private void CloudBreaks()
    {
        if (_blow != HuntBlow.Belly || _cloud is null || _blowIn < HuntClips.BellyBurns.From || _blowIn >= HuntClips.BellyBurns.To) return;
        _cloud.BreaksOff(_blowIn);
        _host.CloudEnds();
    }

    /// <summary>What the cloud, its patches and the fire on themselves do to them.</summary>
    private void Scorches(double seconds)
    {
        if (_cloud is not { } fire) return;
        _cloudAt += seconds;
        foreach (var hunter in Reached)
        {
            if (!May(hunter.Now)) continue;
            var who = hunter.Now.Entity;
            var at = fire.In(hunter.Now.At);
            var harm = hunter.Now.Rolls && _host.Rules.ThroughRoll <= 0 ? 0 : fire.Harm(at, _cloudAt);
            var patch = fire.Burns(at, _cloudAt);
            if (!_scorched.TryGetValue(who, out var it))
            {
                if (harm <= 0 && !patch) continue;
                it = _scorched[who] = new();
            }
            if (harm > 0)
            {
                (it.Until, it.On) = (_clock + HuntNumbers.BurnsOn, HuntNumbers.BurnsEvery);
                if ((it.In -= seconds) > 0) continue;
                it.In += HuntNumbers.CloudEvery;
                HasHit(who);
                Burns(HuntNumbers.CloudTakes * harm);
                continue;
            }
            if (patch && (it.Patch -= seconds) <= 0)
            {
                it.Patch += HuntNumbers.PoolEvery;
                Scalds(who, HuntBlow.Belly, fire.Root);
            }
            if (_clock <= it.Until && (it.On -= seconds) <= 0)
            {
                it.On += HuntNumbers.BurnsEvery;
                Burns(HuntNumbers.BurnsTakes);
            }

            void Burns(double share) => Lands(new(who, HuntBlow.Belly, share) { Burns = true, From = fire.Root, Lingers = true });
        }
        if (_cloudAt < FireCloud.Cooled) return;
        _cloud = null;
        _scorched.Clear();
    }

    // ------------------------------------------------------------------------------------------ struck in the throat

    private readonly Queue<(double At, double Share)> _throat = [];
    private double _chokesNot;

    /// <summary>Where her fire comes from in this blow, in her own axes from her feet. Null: she neither burns nor draws breath for it.</summary>
    private Vector3? Jaws()
    {
        if (_blow != HuntBlow.Belly && !HuntStroke.IsFire(_blow)) return null;
        var ends = _blow == HuntBlow.Belly ? HuntClips.BellyBurns.To : HuntStroke.Of(_blow).Sign + HuntStroke.Of(_blow).Falls;
        return _blowIn < ends ? HuntStroke.JetAt(_blow, _blowIn).From : null;
    }

    /// <summary>Hard enough in her mouth or her throat while there is fire in it: she chokes on it.</summary>
    private bool Chokes(double share, WorldPosition? at)
    {
        if (at is not { } there || Jaws() is not { } jaws || _steed.Lingers || _clock < _chokesNot) return false;
        // From her mouth back along her neck.
        var (off, neck) = (Local(Off(there), HuntStroke.IsFire(_blow) && _blowIn >= HuntStroke.Of(_blow).Sign ? _blowYaw : _way!.Yaw) - jaws, Vector3.Normalize(HuntNumbers.Neck - jaws));
        if ((off - neck * Math.Clamp(Vector3.Dot(off, neck), 0, HuntNumbers.ThroatLong)).Length() > HuntNumbers.ThroatWide) return false;
        _throat.Enqueue((_clock, share));
        while (_throat.TryPeek(out var old) && old.At < _clock - HuntNumbers.StaggersIn) _throat.Dequeue();
        if (_throat.Sum(t => t.Share) < HuntNumbers.ChokesAt * AsMuch) return false;
        _throat.Clear();
        _chokesNot = _clock + HuntNumbers.ChokesNot;
        StopsBlow();
        Halts();
        _lately.Clear();
        // No last flame leaves her mouth, and nothing rushes past.
        _moments.RemoveAll(m => m == DragonMoment.StopsBreathing);
        _moments.Add(DragonMoment.Chokes);
        Reels(HuntClips.Chokes, HuntClips.Choked);
        _host.Does(new(DragonDoes.Staggers, DragonPhase.Now, _way!.Feet, Ahead, 6));
        _host.Say("she chokes on her fire, struck in the throat");
        return true;
    }

    /// <summary>For so long she only does this.</summary>
    private void Reels(DragonClip clip, double seconds) => (_reel, _reels, _steady) = (clip, seconds, Math.Max(_steady, _clock + seconds + HuntNumbers.SteadyAfter));
}
