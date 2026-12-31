// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

// A herd that an admin has put in front of themself, to try out taming (/horse herd).
internal sealed partial class WildHerds
{
    /// <summary>How many horses, and how far off, best first: in sight, and near enough to notice who comes.</summary>
    internal const int VisitorsAtOnce = 4;
    /// <summary>The tracks of one that hunts end so many metres farther from who asked than where the hunt begins.</summary>
    private const double BeforeTheEnd = 8;
    /// <summary>And they begin so many metres before them, where they look.</summary>
    private const double BeginsBefore = 12, BeginsAside = 30;
    /// <summary>So much of a line has to lie on the ground, and one stride of it so near to who asked; that is tried at so many spots, each for so many seconds.</summary>
    private const double LiesAtLeast = 0.6, SeenAtOnce = 25, TriesFor = 3;
    private const int TriesAtMost = 8, LinesToChoose = 600, StridesPerTry = 4, PatienceOfTry = 15;
    private static readonly double[] s_visitFar = [30, 24, 38], s_visitWays = [0, 25, -25, 50, -50, 90, -90];
    /// <summary>One that hunts lives where its tracks lead: they are 60 to 90 m long, and their beginning has to be before whoever asks.</summary>
    private static readonly double[] s_huntFar = [74, 66, 82, 58];
    /// <summary>Where to look for a spot, best first. For one that hunts also behind them, once there is nothing before them: its tracks can begin before them all the same.</summary>
    private static readonly (double Far, double Way)[] s_visitSpots = [.. s_visitFar.SelectMany(far => s_visitWays.Select(way => (far, way)))],
        s_huntSpots = [.. s_huntFar.SelectMany(far => s_visitWays.Select(way => (far, way))), .. s_huntFar.SelectMany(far => new double[] { 125, -125, 160, -160 }.Select(way => (far, way)))];
    /// <summary>One that hunts lives in the mountains: its spot can lie that much higher or lower than who asked, rise over run.</summary>
    private const double HuntSlope = 0.8;
    /// <summary>Seconds it waits at one such spot for the land to load, before it looks at the others first.</summary>
    private const double WaitsThere = 0.5;

    /// <summary>Somebody waits for a herd. The ground before them is looked at over a few steps: Kiln answers only so many questions to it in one, for
    /// all mods together, and on hilly ground many spots are looked at.</summary>
    private sealed class Asked(EntityId player, WorldPosition from, double yaw, Mount kind, IEnumerable<Flat> known)
    {
        internal EntityId Player { get; } = player;
        internal Mount Kind { get; } = kind;
        internal WildLife Life => Kind.Wild!;
        internal WorldPosition From { get; } = from;
        internal double Yaw { get; } = yaw;
        internal TaskCompletionSource<StableReply> Answer { get; } = new();
        /// <summary>The spot it looks at, and which look it is: first at the middle, then to the four sides.</summary>
        internal int Spot, Look;
        internal NestSearch? Nest;
        internal Queue<DenSite>? Candidates;
        internal DenSurvey? Den;
        internal (WorldPosition At, bool Earth) Middle;
        /// <summary>A side of the spot is steeper than a herd would have it. One that hunts lives there too, where nothing is level.</summary>
        internal bool Rough;
        /// <summary>Level, but no earth, or rough: for when there is nothing better.</summary>
        internal readonly Queue<WorldPosition> Others = [];
        internal double Waited, WaitedThere;
        internal (double Far, double Way)[] Spots => Life.Hunts is null ? s_visitSpots : s_huntSpots;
        internal double Slope => Life.Hunts is null ? WildNumbers.Slope : HuntSlope;
        /// <summary>One that hunts: the herd whose line is looked at now, for how long already, and how many there were; and the best of those that weren't good enough.</summary>
        internal LiveHerd? Tried;
        /// <summary>Spots that were no good, for the log: not loaded, no ground or water there, uneven, in the shroud or with tracks into it.</summary>
        internal int Unloaded, Bare, Uneven, Shrouded;
        internal double TriedFor, Led;
        internal int Tries;
        internal (LiveHerd Herd, double Far)? Best;
        /// <summary>For one that lives at the water: to its homes near them that are known to be good, the nearest first, and then from where they stand to the nearest water.</summary>
        internal ShoreWalk? Shore { get; private set; }
        private readonly Queue<Flat> _known = new(known);
        private bool _here;

        /// <summary>To the next of them. False: that was the last.</summary>
        internal bool GoesOn()
        {
            if (Life.Waters is null || _here) return false;
            _here = !_known.TryDequeue(out var next);
            Shore = _here ? new(From, Life) : new(new(next.X, From.Y, next.Z), Life, sky: true);
            return true;
        }
    }

    private readonly List<Asked> _asked = [];

    /// <summary>
    /// Puts a herd before a player, whatever the map has there. The world's own herds know nothing of it, and it is gone once nobody sees it any
    /// more. All else is as with any herd: its horses can be tamed, and what is tamed stays its player's.
    /// </summary>
    /// <param name="player">Who asks.</param>
    /// <param name="yaw">The way the player faces, in degrees.</param>
    /// <param name="kind">Which animal; null: horses. Of one that hunts there are only its tracks, until somebody is where they end.</param>
    internal Task<StableReply> Visit(EntityId player, double yaw, Mount? kind = null)
    {
        kind ??= Mounts.Default;
        if (kind.Wild is not { } life || !MayPlay(life)) return Task.FromResult(StableReply.No("admin/herd-none"));
        if (host.Book is null) return Task.FromResult(StableReply.No("horse/not-ready"));
        _visitors = host.Visitors();
        if (Visitor(player) is not { Entity.IsNone: false } here) return Task.FromResult(StableReply.No("horse/not-ready"));
        if (Count() + VisitorsAtOnce > WildNumbers.BodiesAtOnce) return Task.FromResult(StableReply.No("admin/herd-many"));
        // Not where one of them lies already.
        var known = (life.Waters?.Known ?? []).Where(at => at.To(Flat.Of(here.At)) <= WildNumbers.ComeWithin && !_all.Any(herd => herd.Life == life && Flat.Of(herd.Home).To(at) < WildNumbers.ShoreApart));
        // Who stands still turns only the camera, and the body goes on looking where it went last: the tracks lay behind them then.
        if ((life.Hunts is not null || life.Cools is not null) && here.Looks is { } looks && looks.X * looks.X + looks.Z * looks.Z > 0.04) yaw = Math.Atan2(looks.X, looks.Z) * 180 / Math.PI;
        var asked = new Asked(player, here.At, yaw, kind, known.OrderBy(at => at.To(Flat.Of(here.At))));
        asked.GoesOn();
        _asked.Add(asked);
        Meadow(asked, 0);
        return asked.Answer.Task;
    }

    /// <summary>Goes on looking for level dry ground in front of somebody, or else beside them: earth if there is any.</summary>
    private void Meadow(Asked asked, double seconds)
    {
        if (asked.Life.Nests is not null)
        {
            VisitNest(asked, seconds);
            return;
        }
        if (asked.Life.Cools is { } cool) { VisitDen(asked, cool, seconds); return; }
        if (asked.Tried is { } tried)
        {
            Follows(asked, tried, seconds);
            return;
        }
        if (asked.Shore is { } shore)
        {
            var left = WildNumbers.LooksPerStep;
            var home = shore.Step(host, ref left);
            if (home == Probe.Yes || home == Probe.No && !asked.GoesOn()) Ends(asked, shore.Found?.Home);
            return;
        }
        for (var looks = 0; looks < WildNumbers.LooksPerStep; looks++)
        {
            if (asked.Spot == asked.Spots.Length)
            {
                // Some of it was still loading: once more round, as long as there is time.
                if (asked.Life.Hunts is not null && asked.Others.Count == 0 && asked.Unloaded > 0 && asked.Waited < WildNumbers.VisitWaits)
                {
                    (asked.Spot, asked.Look, asked.Unloaded, asked.Bare, asked.Uneven, asked.Shrouded) = (0, 0, 0, 0, 0, 0);
                    return;
                }
                Ends(asked, asked.Others.TryDequeue(out var other) ? other : null);
                return;
            }
            var (far, way) = asked.Spots[asked.Spot];
            var middle = Flat.Of(asked.From).Along(asked.Yaw + way, far);
            var (found, top, earth) = Prowler.Top(host, asked.Look == 0 ? middle : middle.Along(90 * asked.Look, WildNumbers.LookApart), asked.From.Y, far * asked.Slope, asked.Life);
            // The question the world's own homes are asked too (Come). It takes the time of a look.
            var shroud = Probe.No;
            if (found == Probe.Yes && asked.Look == 0) (shroud, looks) = (host.Shroud(top), looks + 1);
            var later = found == Probe.Later || shroud == Probe.Later;
            // No time for more in this step, or that ground is still on its way here.
            if (later && (asked.Waited += seconds) < WildNumbers.VisitWaits && ((asked.WaitedThere += seconds) < WaitsThere || asked.Life.Hunts is null)) return;
            // Shroud that nobody can say anything about in all that time keeps nobody from trying it out.
            var clear = shroud == Probe.No || shroud == Probe.Later && asked.Waited >= WildNumbers.VisitWaits;
            var fits = found == Probe.Yes && clear && !host.Water(top) && (asked.Look == 0
                ? Math.Abs(top.Y - asked.From.Y) <= far * asked.Slope && (earth || asked.Others.Count == 0)
                : Math.Abs(top.Y - asked.Middle.At.Y) <= WildNumbers.LookApart * asked.Slope);
            if (!fits && later) asked.Unloaded++;
            else if (!fits && shroud == Probe.Yes) asked.Shrouded++;
            else if (!fits && (found == Probe.No || host.Water(top))) asked.Bare++;
            else if (!fits) asked.Uneven++;
            if (fits && asked.Look == 0) (asked.Middle, asked.Rough) = ((top, earth), false);
            else if (fits) asked.Rough |= Math.Abs(top.Y - asked.Middle.At.Y) > WildNumbers.LookApart * WildNumbers.Slope;
            if (fits && asked.Look < 4)
            {
                asked.Look++;
                continue;
            }
            if (fits && asked.Middle.Earth && !asked.Rough)
            {
                Ends(asked, asked.Middle.At);
                return;
            }
            if (fits) asked.Others.Enqueue(asked.Middle.At);
            (asked.Spot, asked.Look, asked.WaitedThere) = (asked.Spot + 1, 0, 0);
        }
    }

    /// <summary>Of one that hunts the tracks begin before whoever asked, and lead away from them. But they never end where they stand already, or it is upon them before they have seen a track.</summary>
    private ulong SeedOf(Asked asked, Flat home)
    {
        var seed = (ulong)Random.Shared.NextInt64();
        if (asked.Life.Hunts is not { } hunts) return seed;
        var (least, day, here) = (double.MaxValue, host.Book?.Record.Day ?? 0, Flat.Of(asked.From));
        for (var i = 0; i < LinesToChoose; i++)
        {
            var other = (ulong)Random.Shared.NextInt64();
            if (HunterTracks.Line(hunts, home, other, day) is not [var first, .., var last]) continue;
            var off = Math.Abs(here.To(first.At) - BeginsBefore) + 0.3 * Math.Max(0, Math.Abs(Handling.Off(here.Toward(first.At), asked.Yaw)) - BeginsAside);
            if (hunts.BeginsWithin + BeforeTheEnd - here.To(last.At) is > 0 and var near) off += 1000 + near;
            if (off < least) (seed, least) = (other, off);
        }
        return seed;
    }

    /// <summary>The ground under a line for whoever asked: only one that lies there, and near enough to be seen, is told of. Else the next spot is tried, and in the end the best of them has to do.</summary>
    private void Follows(Asked asked, LiveHerd herd, double seconds)
    {
        var hunt = herd.Hunt!;
        hunt.Walks(host, herd.Life, StridesPerTry, PatienceOfTry, seconds);
        var shroud = hunt.Shrouded(host);
        if (shroud != Probe.Yes && (!hunt.Whole || shroud == Probe.Later) && (asked.TriedFor += seconds) < TriesFor) return;
        if (shroud == Probe.Yes) (asked.Shrouded, asked.Led) = (asked.Shrouded + 1, asked.Led + asked.TriedFor);
        (asked.Tried, asked.TriedFor) = (null, 0);
        // Not even for want of a better one, and it is no try: by a valley full of shroud most of them lead there. But nobody waits longer for it than for all the tries there are.
        if (shroud == Probe.Yes)
        {
            if (asked.Led >= TriesAtMost * TriesFor) Ends(asked, null);
            else if (asked.Spot < asked.Spots.Length) (asked.Spot, asked.Look, asked.WaitedThere) = (asked.Spot + 1, 0, 0);
            return;
        }
        // It was one of the uneven spots: of those the next has its turn only for the shroud's sake.
        if (asked.Spot == asked.Spots.Length) asked.Others.Clear();
        var near = Begins(hunt, asked.From) is { } stride ? Flat.Of(asked.From).To(Flat.Of(stride.At)) : double.MaxValue;
        if (near <= SeenAtOnce && hunt.Laid >= LiesAtLeast * hunt.Line.Count)
        {
            Comes(asked, herd);
            return;
        }
        host.Info($"Tracks of a wild {herd.Life.Map}, asked for by a player: another spot is looked for, {hunt.Says()}.");
        if (hunt.Laid > 0 && (asked.Best is not { } best || near < best.Far)) asked.Best = (herd, near);
        if (++asked.Tries >= TriesAtMost) Ends(asked, null);
        else if (asked.Spot < asked.Spots.Length) (asked.Spot, asked.Look) = (asked.Spot + 1, 0);
    }

    /// <summary>Where somebody finds a line: at its first stride that lies there, or at the nearest one if that is too far off.</summary>
    private static Stride? Begins(Prowler hunt, WorldPosition from)
    {
        double Far(Stride? stride) => Flat.Of(from).To(Flat.Of(stride!.Value.At));
        var first = hunt.Ground.FindLast(stride => stride is not null);
        return first is null || Far(first) <= SeenAtOnce ? first : hunt.Ground.Where(stride => stride is not null).MinBy(Far);
    }

    private void Ends(Asked asked, WorldPosition? meadow)
    {
        if (meadow is null && asked.Best is { } best)
        {
            Comes(asked, best.Herd);
            return;
        }
        if (meadow is not { } home)
        {
            _asked.Remove(asked);
            if (asked.Life.Hunts is not null) host.Info($"Tracks of a wild {asked.Life.Map}, asked for by a player: no place for them. {asked.Tries} lines were tried; of the other spots {asked.Unloaded} weren't loaded, {asked.Bare} were water or without ground, {asked.Uneven} uneven or no earth, {asked.Shrouded} in the shroud or with tracks that led into it.");
            asked.Answer.SetResult(StableReply.No(asked.Life.Cools is not null ? "cool/no-place" : asked.Life.Nests is not null ? "admin/nest-no-place" : asked.Shore is not null ? "admin/herd-no-water" : asked.Life.Hunts is not null ? "admin/herd-no-tracks" : "admin/herd-no-place").On(asked.Kind));
            return;
        }
        var plan = new HerdPlan(HerdSquare.Of(Flat.Of(home), asked.Life.Map), HerdKind.Field, SeedOf(asked, Flat.Of(home)), 0, Math.Min(VisitorsAtOnce, asked.Life.Herd.Most));
        var herd = new LiveHerd(plan, home, freed: true, visits: true) { Nest = asked.Nest, VisitSite = asked.Den?.Site };
        if (herd.Hunt is { } hunt)
        {
            var day = host.Book?.Record.Day ?? 0;
            hunt.Takes(day, HunterTracks.Line(plan.Life.Hunts!, Flat.Of(home), plan.Seed, day), home.Y);
            asked.Tried = herd;
        }
        else Comes(asked, herd);
    }

    private void Comes(Asked asked, LiveHerd herd)
    {
        _asked.Remove(asked);
        if (Count() + VisitorsAtOnce > WildNumbers.BodiesAtOnce)
        {
            asked.Answer.SetResult(StableReply.No("admin/herd-many"));
            return;
        }
        var (plan, home) = (herd.Plan, Flat.Of(herd.Home));
        var coats = asked.Life.CoatsIn(host.BiomeAt(home), asked.Kind.WildCoats);
        for (var place = 0; place < plan.Size; place++)
        {
            var deal = plan.Horse(place, 0, coats);
            herd.Horses.Add(new HerdHorse(deal, herd.Mind.Join(deal)));
        }
        foreach (var place in HerdMind.Places(home, plan.Seed, plan.Size + 4, plan.Life)) herd.Places.Enqueue(place);
        _all.Add(herd);
        // From where they stand now: it took a moment.
        var from = Visitor(asked.Player)?.At ?? asked.From;
        var answer = herd.VisitSite is not null || herd.Nest is not null
            ? StableReply.Done(herd.Nest is null ? "cool/found" : "admin/nest", (int)Math.Round(Flat.Of(from).To(home)), new TextKey(TrapWords.Compass(herd.Home, from)))
            : herd.Hunt is { } hunt && Begins(hunt, from) is { } stride
            ? StableReply.Done("admin/herd-tracks", (int)Math.Round(Flat.Of(from).To(Flat.Of(stride.At))), new TextKey(TrapWords.Compass(stride.At, from)))
            : StableReply.Done(asked.Shore is not null ? "admin/herd-water" : "admin/herd");
        asked.Answer.SetResult(answer.On(asked.Kind));
    }
}
