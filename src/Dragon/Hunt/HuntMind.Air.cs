// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>One piece of what she does up there: a strip of fire over the clearing, fire down on everybody, a storm with her wings that drives them into a ring of fire, and all of her on one of them.</summary>
internal enum HuntAct : byte
{
    Strip, Rains, Storm, Dive,
    /// <summary>Down on her feet, as hard as she can: the end of her time in the air when there is no dive in it.</summary>
    Down,
}

/// <summary>Her time in the air, piece by piece (<see cref="HuntNumbers.Acts"/>). What there is no room for, or nobody to do it to, is left out; after the last one she is on the ground again.</summary>
internal sealed partial class HuntMind
{
    private readonly Queue<HuntAct> _acts = [];
    /// <summary>Which piece it is that she hangs there for.</summary>
    private HuntAct _hangsFor;
    /// <summary>The ground under her storm; and the way of the last strip.</summary>
    private Vector3 _under, _lastStrip;
    private bool _stormSaid;
    /// <summary>Rocks on their way up out of sight: when each is thrown down, how long it falls, and whether it goes for somebody.</summary>
    private readonly List<(double In, double Takes, bool At)> _rocks = [];
    /// <summary>And small ones out of the crater: when, how long, and which way.</summary>
    private readonly List<(double In, double Takes, float Way)> _chips = [];
    /// <summary>Until then no rock comes down at her head: that is where the swords are.</summary>
    private double _headFree;

    private void NextAct(Vector3 at)
    {
        if (_beaten || !_acts.TryPeek(out var act))
        {
            _seeks = null;
            ComesDown(at);
            return;
        }
        if (act == HuntAct.Down)
        {
            _acts.Dequeue();
            ComesHard(at);
            return;
        }
        _shut = default;
        var goes = act switch
        {
            HuntAct.Strip => NextStrip(at),
            HuntAct.Dive => ComesBefore(at),
            _ => HangsFor(act, at),
        };
        if (goes) Found(act);
        // No room for that one: what comes after it is looked for in the next step, for each of them costs time. A strip is looked for through somebody else first, and then so that it only begins or ends at them.
        else if (act == HuntAct.Strip && ++_stripTries < InARow || SeeksOn(act, at)) return;
        else if (GivesUp(act))
        {
            // Wherever she comes down she charges herself up there.
            _acts.Dequeue();
            _seeks = null;
            ComesDown(at);
            return;
        }
        if (goes) (_whole, _called) = (_steed.Health, false);
        _acts.Dequeue();
        _stripTries = 0;
    }

    /// <summary>How often she has looked for a way for the next strip in vain.</summary>
    private int _stripTries;

    /// <summary>She has been heard for what comes next.</summary>
    private bool _called;

    /// <summary>One hears that she comes, and from where, before there is anything to dodge.</summary>
    private void Calls()
    {
        if (_called) return;
        _called = true;
        _host.Sounds(DragonKinds.Tips);
    }

    private void InTheAct(double seconds, Vector3 at)
    {
        var way = _way!;
        if (_up == HuntUp.Nears && way.Part == HuntPart.Flies && way.LeftOfAll <= HuntNumbers.CallsBefore + StormCourse.Sign / 2 || _up == HuntUp.Soars && way.In >= HuntNumbers.CallsUp) Calls();
        switch (_up)
        {
            case HuntUp.Nears when way.Part == HuntPart.Hovers:
                _up = HuntUp.Hangs;
                break;
            case HuntUp.Nears when _hangsFor == HuntAct.Storm && !_stormSaid && way.LeftOfAll + Late <= StormCourse.Sign:
                StormComes(way.LeftOfAll + Late);
                break;
            case HuntUp.Hangs when _hangsFor == HuntAct.Storm:
                if (!_stormSaid) StormComes(0);
                if (!_stormBlows && way.In >= Late) Storm(way.In - Late, at);
                if (way.In < StormCourse.Over) break;
                StormEnds();
                NextAct(at);
                break;
            case HuntUp.Hangs:
                if (Aim() is { } aim) way.Wanted = HuntWay.YawOf(aim.Now.At - at);
                for (var i = 0; i < HuntNumbers.AirSpits; i++)
                    if (i * HuntClips.SpitAir.Seconds + HuntClips.LetsGoAt is var when && way.In >= when && way.In - seconds < when) RainsDown();
                if (way.In >= HuntNumbers.AirSpits * HuntClips.SpitAir.Seconds) NextAct(at);
                break;
            default:
                InTheDive(seconds, at);
                break;
        }
    }

    // ------------------------------------------------------------------------------------------------ hanging in the air

    /// <summary>A place in the air to hang at, with a way there: for the storm over the middle of them all, for the rain of fire some way off, where she sees them.</summary>
    private bool HangsFor(HuntAct act, Vector3 at)
    {
        if (_floor is not { Known: true } floor) return false;
        if (Counted() is not { Count: > 0 } all)
        {
            _shut.Nobody = true;
            return false;
        }
        var middle = all.Aggregate(Vector3.Zero, (sum, h) => sum + h.Now.At) / all.Count;
        // Not so far out that the ground under them isn't known.
        if ((middle - floor.Middle) with { Y = 0 } is var off && off.Length() > HuntNumbers.HangsWithin) middle = floor.Middle + Vector3.Normalize(off) * HuntNumbers.HangsWithin;
        if (act == HuntAct.Storm) middle = Airy(floor, middle);
        var goes = _way!.Velocity;
        // In one calm round. The straight way there is a turn on the spot, for when nothing else goes.
        if (SwingsToHang(floor, act, middle, at)) return true;
        // On her round every other look goes for the ways between those of the one before.
        var yaw = HuntWay.YawOf(middle - at) + (_way.IsOnHerWay && _looked % 2 == 1 ? 15 : 0);
        foreach (var high in HuntNumbers.HangsHigh)
            foreach (var turn in (int[])[0, 30, -30, 60, -60, 90, -90, 120, -120, 150, -150, 180])
            {
                var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw + turn));
                var under = act == HuntAct.Storm ? middle : middle - looks * HuntNumbers.HangsOff;
                _shut.Ways++;
                if (floor.Height(under) is not { } ground)
                {
                    _shut.Ground++;
                    continue;
                }
                var feet = under with { Y = ground + high };
                var hangs = feet - HuntWay.HangsFrom(yaw + turn);
                HuntLeg? there = floor.IsAir(feet) ? Into(at, hangs, looks * 1.5f, HuntNumbers.HangsLeast, 9, hangs: true) : null;
                if (there is not { } leg || !IsClear(at, goes, [leg], sure: true))
                {
                    if (there is null && floor.IsAir(feet)) _shut.Hard++;
                    else _shut.Stands++;
                    continue;
                }
                Nears(act, under with { Y = ground }, [leg], at);
                return true;
            }
        return false;
    }

    private void Nears(HuntAct act, Vector3 under, IReadOnlyList<HuntLeg> legs, Vector3 at)
    {
        (_hangsFor, _up, _stormSaid, _under) = (act, HuntUp.Nears, false, under);
        _way!.Flies(legs, at);
    }

    /// <summary>Round in one swing to a place to hang at, and over the last metres she loses her way: from wherever that is the quickest, and rather where the harpoons at the posts get to her.</summary>
    private bool SwingsToHang(HuntFloor floor, HuntAct act, Vector3 middle, Vector3 at)
    {
        var (way, watch) = (_way!, Watchers());
        if (way.Part == HuntPart.Hovers) return false;
        // As slow as that she comes to where she stops.
        const float slowest = 1.5f;
        List<(float Costs, Vector3 Ground, Vector3 From, Vector3 Comes, HuntLeg Slows, HuntSwing Swing, HuntSwing.Way Way)> ways = [];
        foreach (var circle in _reach.Hangs)
        {
            var swing = new HuntSwing(at, way.Velocity, way.Yaw, way.LeansBy, circle);
            for (var side = 0; side < HuntNumbers.SwingSides; side++)
                // Rather straight towards them; past them it is only as far as she turns to them there in a second.
                foreach (var past in act == HuntAct.Storm ? [0] : HuntNumbers.HangsPast)
                {
                    var yaw = side * 360f / HuntNumbers.SwingSides;
                    var looks = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
                    var under = act == HuntAct.Storm ? middle : middle - Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw + past)) * HuntNumbers.HangsOff;
                    if (floor.Height(under) is not { } ground || HuntNumbers.HangsHigh.Select(high => under with { Y = ground + high }).Where(f => floor.IsAir(f)).Take(1).ToArray() is not [var feet]) continue;
                    var hangs = feet - HuntWay.HangsFrom(yaw);
                    // Where a post or a tree stands under her she would have to fly a round again to come down.
                    var sinks = act == HuntAct.Storm || floor.IsAir(under with { Y = ground + 4 }) && floor.Near(under, 4) is not null;
                    var costs = circle.Costs + (past == 0 ? 0 : 1.5f) + (sinks ? 0 : 6) + (act == HuntAct.Rains && floor.ToAPost(feet) > HuntNumbers.HangsNearPosts ? 3 : 0);
                    foreach (var (over, falls, loses, more) in HuntNumbers.HangsFrom)
                    {
                        // The last metres are the same on every way there, and in a wood that is where most of them fail: so they come first.
                        var (comes, from) = (looks * swing.Speed - Vector3.UnitY * falls, hangs - looks * ((swing.Speed * swing.Speed - slowest * slowest) / 2 / loses) + Vector3.UnitY * over);
                        HuntLeg slows = new(hangs, looks * slowest, (swing.Speed - slowest) / loses, Hangs: true);
                        _shut.Ways++;
                        if (!IsClear(from, comes, [slows], sure: true))
                        {
                            _shut.Stands++;
                            continue;
                        }
                        foreach (var one in swing.To(from, yaw, 0))
                            if (one.Long / swing.Speed is var takes && takes <= HuntNumbers.SwingMost) ways.Add((takes + costs + more, under with { Y = ground }, from, comes, slows, swing, one));
                    }
                }
        }
        // One on which she is too far from somebody only if nothing else is left.
        var near = ways.OrderBy(static w => w.Costs).Where(w => w.Swing.Farthest(w.Way, watch, _reach.Metres) <= _reach.Metres).Take(HuntNumbers.SwingLooks);
        var beyond = ways.Select(w => (w, Far: w.Swing.Farthest(w.Way, watch))).Where(w => w.Far > _reach.Metres).OrderBy(static w => w.w.Costs + 2 * w.Far).Take(HuntNumbers.SwingLooks).Select(static w => w.w);
        foreach (var (_, ground, from, comes, slows, swing, one) in near.Concat(beyond))
        {
            _shut.Ways++;
            if (Flown(swing, one, from, comes, comes.Y < 0 ? 0 : 0.5f, HuntNumbers.SwingHangsHigh) is { } round)
            {
                Nears(act, ground, [new(round.To, round.Goes, round.Lasts, Round: round), slows], at);
                if (swing.Farthest(one, watch) is var far && far > _reach.Metres) SaysTooFar(far);
                return true;
            }
            _shut.Stands++;
        }
        return false;
    }

    /// <summary>The nearest place to that one over which she can hang, at one of her heights: a tree may stand right in the middle of them, and from wherever she looks it would shut every way there. First towards the middle of the clearing.</summary>
    private static Vector3 Airy(HuntFloor floor, Vector3 middle)
    {
        var yaw = HuntWay.YawOf(floor.Middle - middle);
        foreach (var far in HuntNumbers.HangsAside)
            foreach (var turn in far > 0 ? (int[])[0, 45, -45, 90, -90, 135, -135, 180] : [0])
            {
                var under = middle + Vector3.Transform(Vector3.UnitZ * far, HuntWay.Level(yaw + turn));
                // No farther out than ever either, where all of them stand far out.
                if (far > 0 && DragonPrey.Flat(under - floor.Middle) > HuntNumbers.HangsWithin + 0.1f) continue;
                if (floor.Height(under) is { } ground && HuntNumbers.HangsHigh.Any(high => floor.IsAir(under with { Y = ground + high }))) return under;
            }
        return middle;
    }

    /// <summary>One gob for everybody, thrown down at them; and where there are fewer of them, the others come down beside somebody.</summary>
    private void RainsDown()
    {
        var way = _way!;
        var mouth = way.Feet + Vector3.Transform(HuntNumbers.AirMouth, HuntWay.Level(way.Yaw));
        var jaws = FromHerJaws(HuntClips.SpitAir, HuntClips.LetsGoAt);
        var all = _hunters.Values.Where(h => May(h.Now) && DragonPrey.Flat(h.Now.At - way.Feet) <= HuntNumbers.SeesWithin).OrderBy(h => DragonPrey.Flat(h.Now.At - way.Feet)).ToList();
        for (var n = 0; all.Count > 0 && n < Math.Max(all.Count, HuntNumbers.AirGobs); n++)
        {
            var meant = all[n % all.Count];
            var takes = Alone(Meets(meant, mouth, Math.Max(HuntNumbers.AirGobFalls, DragonPrey.Flat(meant.Now.At - mouth) / HuntNumbers.GobFlies), HuntNumbers.AirGobFalls));
            if (n < all.Count) Means(meant);
            if (meant.Now.Flies)
            {
                var (what, there) = Catches(HuntLump.Rains, meant, takes);
                var aim = n < all.Count ? there : Beside(there, HuntNumbers.RainsBeside.From, HuntNumbers.RainsBeside.To);
                Throws(what, jaws, RainPlace(aim, what), takes);
                continue;
            }
            var to = n < all.Count ? meant.Now.At + meant.Goes * (float)(takes / 2) : Beside(meant.Now.At, HuntNumbers.RainsBeside.From, HuntNumbers.RainsBeside.To);
            Throws(HuntLump.Rains, jaws, OnGround(RainPlace(to, HuntLump.Rains)), takes);
        }
    }

    // Keep the full blast off both posts, even when the intended player is beside an empty one.
    private Vector3 RainPlace(Vector3 at, HuntLump what)
    {
        if (!HasThrowers) return at;
        var clear = ChainNumbers.Room + what.Wide + 0.05f;
        foreach (var t in _throwers)
        {
            var off = (at - t.Foot) with { Y = 0 };
            if (off.LengthSquared() >= clear * clear) continue;
            at += (off.LengthSquared() < 0.001f ? _ahead : Vector3.Normalize(off)) * clear - off;
            if (what.Burns > 0) at = OnGround(at);
        }
        return at;
    }

    /// <summary>In so many seconds the gobs come that go with this. Null: they have.</summary>
    private (double In, HuntAct With)? _tosses;
    /// <summary>When the last ones came, seconds of her time in the air.</summary>
    private double _tossedAt;

    /// <summary>As long as she flies round out there, two more again and again.</summary>
    private void KeepsTossing(HuntWay way)
    {
        var since = _in - _tossedAt;
        if (_tosses is not null || since < HuntNumbers.TossEvery / 2 || way.Part != HuntPart.Flies || _fireSaid != DragonPhase.Over || _up is not (HuntUp.ComesRound or HuntUp.Turns or HuntUp.Lands or HuntUp.Nears)) return;
        // They come down before what comes next begins: her fire, her storm, or she herself.
        var next = _up == HuntUp.ComesRound ? way.Left : way.LeftOfAll - (_up == HuntUp.Nears && _hangsFor == HuntAct.Storm ? StormCourse.Sign : 0);
        var spare = next - HuntNumbers.TossBefore - Math.Max(HuntNumbers.TossFalls, (DragonPrey.Flat(OfHer(Vector3.Zero) - (_floor?.Middle ?? default)) + HuntNumbers.TossFarther) / HuntNumbers.GobFlies);
        // The last ones before that rather a little early than not at all.
        if (spare > 0 && (since >= HuntNumbers.TossEvery || spare < HuntNumbers.TossLast)) _tosses = (0, HuntAct.Dive);
    }

    /// <summary>The seconds each of them has waited for something that is meant for them.</summary>
    internal IEnumerable<double> Waited => _hunters.Values.Select(h => h.Waits);

    /// <summary>A strip is for one of them, so the others would have nothing to fear for long: after each the two who have waited longest get a gob, if they don't stand together. It comes down when the fire of the strip is over, and what bursts out of its trench too.</summary>
    /// <remarks>It comes out of the fire on the ground. She is past them by then, and one out of her mouth would go back through all of her body (out/dragon/fight2/LOOKS.md, "Strips from higher up, and the gobs beside them").</remarks>
    private void Tosses(double seconds)
    {
        if (_tosses is not { } left) return;
        _tosses = _beaten || _up == HuntUp.Falls ? null : left with { In = left.In - seconds };
        if (_tosses is not { In: <= 0 }) return;
        (_tosses, _tossedAt) = (null, _in);
        List<Vector3> there = [];
        // Whoever is in her storm has enough of it, and in the fire round it too. Not on a dragon of their own: the wind hardly moves her, and she needn't go near the ring. So its fire comes to them.
        var storms = _up is HuntUp.Nears or HuntUp.Hangs && _hangsFor == HuntAct.Storm;
        foreach (var meant in _hunters.Values.Where(h => May(h.Now) && DragonPrey.Flat(h.Now.At - (left.With == HuntAct.Strip ? _strip.From : left.With == HuntAct.Dive ? OfHer(Vector3.Zero) : _way!.Feet)) <= (left.With == HuntAct.Dive ? HuntNumbers.TossesFar : HuntNumbers.TossesTo) && !(storms && !h.Now.OnDragon && DragonPrey.Flat(h.Now.At - _under) <= _course.From) && MayGob(h.Now.Entity)).OrderByDescending(h => h.Waits).ToList())
        {
            var (what, from, to, takes) = Tossed(meant, left.With);
            // There she comes down herself, and wants whole ground for it.
            if (_up is HuntUp.Soars or HuntUp.Lands && DragonPrey.Flat(to - (_up == HuntUp.Lands ? _landing.Feet : _dive)) < HuntNumbers.DiveWide) continue;
            // Whoever stands beside somebody has that one's gob, and one sign never lies on the other.
            if (there.Exists(t => DragonPrey.Flat(t - to) < HuntLump.Rains.Wide)) Means(meant);
            if (there.Count == HuntNumbers.TossesMost || there.Exists(t => DragonPrey.Flat(t - to) < 2 * HuntLump.Rains.Wide)) continue;
            Throws(what, from, to, takes);
            Means(meant);
            there.Add(to);
        }
    }

    /// <summary>A gob for somebody, from the first of the places it can come from that isn't right beside them: there one would hardly see it fly.</summary>
    private (HuntLump What, Vector3 From, Vector3 To, double Takes) Tossed(Hunter meant, HuntAct with)
    {
        (HuntLump What, Vector3 From, Vector3 To, double Takes) one = default;
        foreach (var from in From())
        {
            var takes = Alone(Meets(meant, from, Math.Max(HuntNumbers.TossFalls, DragonPrey.Flat(meant.Now.At - from) / HuntNumbers.GobFlies), HuntNumbers.TossFalls));
            var (what, to) = with == HuntAct.Storm && meant.Now.Holds ? Hangs(HuntLump.Rains, meant.Now.At) : meant.Now.Flies ? Catches(HuntLump.Rains, meant, takes) : (HuntLump.Rains, OnGround(meant.Now.At + meant.Goes * (float)(takes / 2)));
            one = (what, from, to, takes);
            if ((to - from).Length() >= HuntNumbers.TossLeast) break;
        }
        // On her way somewhere it falls off her jaws; when it comes down is reckoned from under her.
        return with == HuntAct.Dive ? one with { From = OfHer(HuntNumbers.FlyingMouth) } : one;

        IEnumerable<Vector3> From()
        {
            switch (with)
            {
                // Where her jet has just got to, or her trench has just burst; or a little before that.
                case HuntAct.Strip:
                    for (var on = HuntNumbers.TossOn; on > 0; on -= HuntNumbers.TossLeast + 1) yield return OnGround(_strip.From + _strip.Way * on);
                    break;
                // Out of what burns there on their side: the ring, and for whoever stands outside the edge of it all.
                case HuntAct.Storm:
                    var (yaw, ring) = (HuntWay.YawOf(meant.Now.At - _under), _course.RingAt(InTheStorm));
                    var far = Math.Max(ring, Math.Min(_course.From, (float)DragonPrey.Flat(meant.Now.At - _under) - HuntNumbers.TossLeast - 1));
                    foreach (var aside in (float[])[0, 25, -25]) yield return OnGround(_under + Vector3.Transform(Vector3.UnitZ * far, HuntWay.Level(yaw + aside)));
                    break;
                // She climbs away from it, or comes down to somewhere else: from here its time is reckoned.
                default:
                    var under = OfHer(Vector3.Zero) - Vector3.UnitY * HuntNumbers.TossUnder;
                    yield return under with { Y = Math.Max(under.Y, OnGround(under).Y + 1) };
                    break;
            }
        }
    }

    private Vector3 Beside(Vector3 at, double from, double to) => at + Vector3.Transform(Vector3.UnitZ * (float)_dice.Between(from, to), HuntWay.Level((float)_dice.Between(0, 360)));
    /// <summary>On the ground there; as high as it was said, where nobody knows.</summary>
    private Vector3 OnGround(Vector3 at) => GroundAt(at) is { } ground ? at with { Y = ground } : at;

    /// <summary>The height of the ground there. Her feet know it thirty metres round the middle of the clearing; her fire goes farther, and there it is as it has been looked at for her digging.</summary>
    private float? GroundAt(Vector3 at) => _floor?.Height(at) ?? _scars?.Now(at);
    /// <summary>For tests.</summary>
    internal float? Ground(Vector3 at) => GroundAt(at);

    /// <summary>Whoever rolls through a blow is through.</summary>
    private bool Through(Hunter hunter) => hunter.Now.Rolls && _host.Rules.ThroughRoll <= 0;

    // --------------------------------------------------------------------------------------------- what flies up out of the ground

    /// <summary>So many rocks fly out of the ground.</summary>
    private int Rocks => HuntNumbers.Rocks[Math.Clamp(_ups, 1, HuntNumbers.Rocks.Length) - 1];

    /// <summary>With her blow: what has flown up out of the ground comes down again.</summary>
    private void RocksFly()
    {
        // What has flown up out of the ground comes down again, one after the other: but not on whoever has beaten her. In the last act the sky has enough of its own (HuntMind.Finale).
        if (_beaten || _plunges || _standsFor) return;
        var every = Math.Min(HuntNumbers.RockEvery, HuntNumbers.RocksFor / Math.Max(Rocks - 1, 1));
        for (var i = 0; i < Rocks; i++)
        {
            var takes = _dice.Between(HuntNumbers.RockFalls.From, HuntNumbers.RockFalls.To);
            _rocks.Add((HuntNumbers.RocksFrom + i * every - takes + _passes, takes, (i & 1) == 0));
        }
        _headFree = _clock + HuntNumbers.HeadFree;
    }

    /// <summary>As she bursts out of her crater: small ones, flat over the ground.</summary>
    private void ChipsFly()
    {
        var first = (float)_dice.Between(0, 360);
        for (var i = 0; !_beaten && i < HuntNumbers.Chips; i++)
        {
            // Never two at once: the later ones fly longer, and the last of them leave later.
            var later = i * HuntNumbers.RainEvery;
            var more = Math.Min(later, HuntNumbers.ChipFlies.To - HuntNumbers.ChipFlies.From);
            // Every third way round, so that not one side after the other is safe.
            _chips.Add((later - more + _passes, HuntNumbers.ChipFlies.From + more, first + i * 3 % HuntNumbers.Chips * 360f / HuntNumbers.Chips + (float)_dice.Between(-15, 15)));
        }
    }

    /// <summary>What has flown up comes down where they are, where they run to, and anywhere round her.</summary>
    private void RocksFall(double seconds)
    {
        for (var i = _rocks.Count - 1; i >= 0; i--)
        {
            var rock = _rocks[i];
            if ((rock.In -= seconds) > 0)
            {
                _rocks[i] = rock;
                continue;
            }
            _rocks.RemoveAt(i);
            if (RockAt(rock.At, rock.Takes) is not { } to) continue;
            var aside = Vector3.Transform(Vector3.UnitZ * (float)_dice.Between(10, 18), HuntWay.Level((float)_dice.Between(0, 360)));
            Throws(HuntLump.Rock, to + aside + Vector3.UnitY * (float)_dice.Between(40, 50), to, rock.Takes);
        }
        for (var i = _chips.Count - 1; i >= 0; i--)
        {
            var chip = _chips[i];
            if ((chip.In -= seconds) > 0)
            {
                _chips[i] = chip;
                continue;
            }
            _chips.RemoveAt(i);
            var way = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(chip.Way));
            Throws(HuntLump.Chip, _dive + way * (HuntNumbers.DiveKills + 0.3f) + Vector3.UnitY * 0.5f, OnGround(_dive + way * (float)_dice.Between(HuntNumbers.ChipTo.From, HuntNumbers.ChipTo.To)), chip.Takes);
        }
    }

    private Vector3? RockAt(bool atThem, double takes)
    {
        var head = _way is { Part: HuntPart.Bombs } way ? way.Feet + Ahead * HuntNumbers.HeadAhead : _dive;
        var all = _hunters.Values.Where(h => May(h.Now) && !h.Now.Flies && DragonPrey.Flat(h.Now.At - _dive) <= HuntNumbers.RocksTo + 5).ToList();
        for (var tries = 0; tries < 6; tries++)
        {
            Vector3 to;
            if (atThem && all.Count > 0)
            {
                var meant = all[_dice.Whole(0, all.Count - 1)];
                to = Beside(meant.Now.At + meant.Goes * (float)takes, 0, HuntNumbers.RockAside);
            }
            else to = Beside(_dive, HuntNumbers.RocksFar, HuntNumbers.RocksTo);
            if (GroundAt(to) is not { } ground || _clock + takes < _headFree && DragonPrey.Flat(to - head) < HuntNumbers.HeadWide || _lumps.Any(l => DragonPrey.Flat(l.At - to) < 1)) continue;
            return to with { Y = ground };
        }
        return null;
    }
}
