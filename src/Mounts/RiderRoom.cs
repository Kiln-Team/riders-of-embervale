// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using System.Globalization;
using System.Runtime.CompilerServices;
using Kiln;

namespace WarHorse;

/// <summary>
/// The poses that share a state of the player's graph. With one for each clip we asked for 473, more than the game's graph had room for then, and still more than it needs
/// (<see cref="Most"/>). So what never happens at one time lies in one state, one clip beside the other, and a number says which of them plays (<see cref="PlayerAnimBlend"/>): the poses of the animals with a
/// rider's clips of their own, and with them those on a dragon, which are number 0 and need nothing said. The many ways up lie in one state too, by a second number: a way is chosen once.
/// <para>Each clip in a state keeps its own length: the number stands exactly on one of them, and only that one plays. Tried with the game's own code: for eight seconds, fades included, each is within
/// 0.02 degrees of the same clip in a state of its own (lab/README.md). What belongs to the state and not to the clip is how fast the body goes over into it,
/// so only those lie together that take about as long (<see cref="Fades"/>). Every state costs a little memory for each player in view.</para>
/// <para>The gaits of an animal that take the stride over from each other lie in one state, all of them, by two other numbers that glide (<see cref="Goes"/>). There the clips are mixed, and none begins anew. Two animals
/// share such a state. That number never leaves the row of its gaits: outside it a blend shows the right clip, but goes on as fast as the one at its end (out/mounts/code/graph-ff/lengths_outside.log).</para>
/// <para>The clips that lead from one gait into another (<see cref="Bridge"/>), sixteen of the leopard's, lie in one state by the number that says whose they are: such an animal has a run of them (<see cref="Crosses"/>). The
/// graph is told that number until the next way over, so that the clip on its way out stays the one it was; and in every other state the animal's clip lies at both ends of its run, so any number of it is as good as the first.</para>
/// <para>Kiln gives a pose two numbers. What is mixed by the seat alone (sitting still with a weapon up or without) needs only one more, so it lies with the others by whose it is, all of it at one number.</para>
/// <para>On its bare back, and on their feet beside it, an animal's rider goes by a number of their own (<see cref="Unsaddled"/>): that is never at the same time as the saddle, so those poses need no more places.</para>
/// <para>The poses of the horse and the pegasus are in no such state, they are as they were.</para>
/// </summary>
internal static class RiderRoom
{
    /// <summary>
    /// How many poses we allow ourselves. The machine that takes them has six ways in left, each for a machine of 34 states: that made 204. Since Kiln 0.2.0-dev.33.31 each way holds 34 such machines, and what
    /// ends first is the game's count of machines, 255 for a player, 81 of them its own: 168 machines of 34 states beside the six they lie in, 5712 poses of all mods together (Kiln's merge.cpp, two_levels).
    /// Ours stay far below that: past 204 of all mods every pose lies one machine deeper, and every state costs a little memory for each player in view.
    /// </summary>
    internal const int Most = 260;
    // Leave room for other mods. Built-ins keep the original budget above.
    internal const int WithPacks = 12 * 34;
    /// <summary>Whose rider it is, by the digit of its file (<see cref="RiderClips.Whose"/>), and which of the ways up.</summary>
    internal const string Whose = "whose", Way = "way";
    /// <summary>The ways up onto the other animals, and onto the bare back of a wild horse; and what the others' riders do without a saddle: up, off, and on their feet.</summary>
    internal const string Up = "z", BareUp = "nup", Bareback = "nz";
    /// <summary>Those who are thrown down by a blow, and seconds they take to go over into that.</summary>
    internal const string Struck = "nk";
    internal const double Blow = 0.06;
    /// <summary>Whose rider it is without the saddle: the animal's digit and so much more. Of the first animal it is 0 too.</summary>
    internal const int Unsaddled = 10;
    /// <summary>So many numbers has an animal whose rider has clips for the ways from one gait into another: the first is its own, and each of these clips has one after it. The others' digits lie before all of them.</summary>
    internal const int Crosses = 25;
    /// <summary>It is the number of a rider without a saddle.</summary>
    internal static bool IsBare(int whose) => whose is > Unsaddled and < Crosses;
    /// <summary>The number is there at once and jumps: on its way from one to the other it would show everything in between.</summary>
    private const double AtOnce = -1;
    /// <summary>Kiln's name for poses with numbers. Without it every number is 0.</summary>
    private const string Capability = "anim.pose_numbers";

    /// <summary>Seconds a body takes to go over into a state, one kind of state for each. A clip goes into the nearest one; the walks of the animals (0.3 to 0.4 s) have one of their own.</summary>
    internal static readonly IReadOnlyList<double> Fades = [Quick, 0.22, 0.3, Walks, 0.38, 0.5];
    private const double Quick = 0.15, Walks = 0.35, Calm = 0.38;

    /// <summary>One clip in a state.</summary>
    /// <param name="Whose">The number it plays at.</param>
    /// <param name="Way">The second one; null: its state has none.</param>
    /// <param name="Full">The pose's whole name.</param>
    /// <param name="At">The two numbers it plays at where a rider's clips are mixed; null: it has none of these.</param>
    internal sealed record Seat(int Whose, int? Way, string Full, string Clip, RiderClips.Place? At = null)
    {
        /// <summary>The animal, also where the number says which of its ways over.</summary>
        internal int Animal => First(Whose);
    }

    /// <param name="BlendIn">Seconds.</param>
    /// <param name="Timed">Played once on the server's clock, and held.</param>
    internal sealed record Shared(string Name, double BlendIn, bool Timed, IReadOnlyList<Seat> Seats)
    {
        /// <summary>Its clips are mixed by the gait and by the seat (<see cref="Goes"/>). Kiln gives a pose two numbers, and these are its own: whose it is, for the state before it, is said by us (<see cref="SaddleAim"/>).</summary>
        internal bool Mixed { get; } = Seats[0].At is { Gait: not null };
        /// <summary>The number has to be said. Also where one animal is alone in it: Kiln sends the numbers of the pose that plays now, and the one before it, still on its way out, reads them too.
        /// Without it the crocodile's rider would sit as on a dragon until that is gone.</summary>
        internal bool Asks { get; } = Seats[0].At is not { Gait: not null } && Seats.Any(seat => seat.Whose != 0);
    }

    private static int First(int whose) => whose < Crosses ? whose : whose / Crosses * Crosses;

    private sealed record Book(IReadOnlyList<Mount> Of, IReadOnlyList<Shared> States, FrozenDictionary<string, (Shared State, Seat Seat)> By);

    private static volatile Book? s_book;

    // The list of animals is another one in some tests.
    private static Book Now => s_book is { } book && ReferenceEquals(book.Of, Mounts.All) ? book : s_book = Make(Mounts.All);

    /// <summary>All of them, those first that have to be there.</summary>
    internal static IReadOnlyList<Shared> States => Now.States;

    /// <summary>Where a pose lies, by its whole name; null: it has a state of its own.</summary>
    internal static (Shared State, Seat Seat)? Of(string full) => Now.By.TryGetValue(full, out var found) ? found : null;

    /// <summary>The number for the graph as long as this pose shows; 0: nothing has to be said.</summary>
    internal static int WhoseIs(string? full) => full is not null && Of(full) is { Seat.Whose: var whose } ? whose : 0;

    /// <summary>What the graph has to be told while this pose shows.</summary>
    /// <param name="last">What it was told last. What goes out goes out with the numbers it had: without them a gait would go over into the walk on the way, and a way over into another one.</param>
    internal static PoseSays Says(string full, PoseSays last)
    {
        if (Of(full) is not { Seat: var seat }) return default;
        // Which way it came over by, until it gets up or down.
        var said = last with { Whose = seat.Way is null && First(last.Whose) == seat.Whose ? last.Whose : (byte)seat.Whose, Own = 0 };
        return seat.At is not { } at ? said : at.Gait is { } gait ? said with { Gait = (short)gait, Seat = (short)at.Seat, Own = 2 } : said with { Seat = (short)at.Seat, Own = 1 };
    }

    /// <summary>By this id the graph knows the number <see cref="Whose"/>, as Kiln makes it.</summary>
    internal static uint WhoseId { get; } = PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "input", Whose));

    private static Book Make(IReadOnlyList<Mount> mounts)
    {
        // Two animals with the same clips have the same digit, and one may do more than the other.
        static (int Whose, RiderClips On, string[] Names)[] Riders(IEnumerable<RiderClips> all, int more, Func<RiderClips, IEnumerable<string>> names) =>
            [.. all.GroupBy(rider => rider.Whose).Select(same => (Whose: same.Key == 0 || more == 0 ? same.Key : same.First().Digit + more, On: same.First(), Names: same.SelectMany(names).Distinct(StringComparer.Ordinal).ToArray())).Where(one => one.Names.Length > 0)];
        RiderClips[] others = [.. mounts.Select(mount => mount.Rider).Where(rider => !rider.Shared)];
        (int Whose, RiderClips On, string[] Names)[] riders = [.. Riders(others, 0, rider => rider.Names), .. Riders(others, Unsaddled, rider => rider.BareGaits.Concat(rider.Holds).Concat(rider.InTheAir.Keys))];
        var kinds = Fades.ToDictionary(fade => fade, _ => new List<List<Seat>>());
        void Put(double fade, int nth, Seat seat)
        {
            var states = kinds[fade];
            while (states.Count <= nth) states.Add([]);
            states[nth].Add(seat);
        }

        static Seat Of(int whose, RiderClips rider, string name) => new(whose + (rider.At(name)?.Over ?? 0), null, rider.Full(name), rider.ClipOf(name), rider.At(name));
        foreach (var (whose, rider, names) in riders)
            foreach (var kind in names.Where(name => !IsBare(whose) && !IsUp(name) && !IsLoose(rider, name) && rider.At(name) is null).GroupBy(name => KindOf(rider, name)))
                foreach (var (name, nth) in kind.Select((name, nth) => (name, nth))) Put(kind.Key, nth, Of(whose, rider, name));
        // Their gaits in one state. What is mixed by the seat alone goes in with the others, as if it were one clip, and so do all the ways out of a gait.
        List<(double Fade, Seat[] Seats)> own = [];
        foreach (var (whose, rider, names) in riders)
            foreach (var state in names.Where(name => rider.At(name) is not null && !IsLoose(rider, name)).GroupBy(name => rider.At(name)!.Value.State))
            {
                var (fade, seats) = (rider.FadeOf(state.First()) ?? Quick, state.Select(name => Of(whose, rider, name)).ToArray());
                if (seats[0].At is { Gait: null })
                {
                    var kind = kinds[KindOf(rider, state.First())];
                    if (kind.Find(one => one.All(other => other.Animal != whose)) is { } free) free.AddRange(seats);
                    else kind.Add([.. seats]);
                    continue;
                }
                // The hips go into the gait as fast as the back does (art/kit/game.py, goes), or 0.03 s from that where two animals lie in one.
                var with = own.FindIndex(one => one.Seats.All(seat => Goes.From(seat.Whose) != Goes.From(rider.Whose)) && Math.Abs(one.Fade - fade) < 0.06);
                if (with < 0) own.Add((fade, seats));
                else own[with] = ((own[with].Fade + fade) / 2, [.. own[with].Seats, .. seats]);
            }

        // Hers go in with them. A few of the calm ones lie with the walks, 0.03 s from their own time.
        var hers = DragonPoses.States.GroupBy(one => Nearest(DragonPoses.BlendsIn(one.Name), Fades)).ToDictionary(kind => kind.Key, kind => kind.ToList());
        if (hers.TryGetValue(Calm, out var calm))
        {
            var most = calm.Where(one => !DragonPoses.Leans(one.Name)).TakeLast(kinds[Walks].Count).ToList();
            hers[Walks] = [.. hers.GetValueOrDefault(Walks, []), .. most];
            calm.RemoveAll(most.Contains);
        }
        foreach (var (fade, ones) in hers)
            foreach (var (one, nth) in ones.Select((one, nth) => (one, nth))) Put(fade, nth, new(0, null, one.Name, one.Clip));

        // What only one animal does has no gait under it that it has to keep up with. It goes where the others need a place anyway and this animal has none in it, the blows into the quickest.
        // Each with a place of the quickest kind, and the animal with the most moves alone would have cost twelve places.
        foreach (var (whose, rider, names) in riders.Where(one => !IsBare(one.Whose)).OrderByDescending(one => one.Names.Count(name => IsLoose(one.On, name))))
            foreach (var both in names.Where(name => IsLoose(rider, name)).GroupBy(rider.Rides).OrderBy(both => rider.Haste(both.Key)))
            {
                Seat[] seats = [.. both.Select(name => Of(whose, rider, name))];
                var free = Fades.Where(fade => fade <= Calm).SelectMany(fade => kinds[fade]).FirstOrDefault(state => state.All(other => other.Animal != whose));
                if (free is null) kinds[Quick].Add([.. seats]);
                else free.AddRange(seats);
            }

        // Their gaits on its bare back have no place of their own: each goes to those that take nearest to its own time and have none of this animal on its bare back yet.
        // In the air they go over from there into a seat of the saddle and back, where there is none on the bare back (RiderClips.Bareback): in one state with it the second would never begin.
        foreach (var (whose, rider, names) in riders.Where(one => IsBare(one.Whose)))
            foreach (var name in names)
            {
                var fade = KindOf(rider, name);
                var seat = Of(whose, rider, name);
                var flies = AirLooks.IsSeat(name);
                if (Fades.Where(one => one <= Calm && (!flies || Math.Abs(one - fade) < 0.06)).OrderBy(one => Math.Abs(one - fade)).SelectMany(one => kinds[one])
                    .FirstOrDefault(state => state.All(other => other.Whose != whose && !(flies && other.Animal == rider.Whose))) is { } free) free.Add(seat);
                else kinds[fade].Add([seat]);
            }

        // Kiln takes them by name: whatever is refused in a graph that other mods fill too are the last ones. Hers are first, then the seats as the animals' riders have them, sitting, walking, and so on.
        var order = riders.SelectMany(rider => rider.Names.Select((name, nth) => (Full: rider.On.Full(name), Nth: nth))).ToDictionary(one => one.Full, one => one.Nth);
        var states = kinds.SelectMany(kind => kind.Value.Select(seats => (Fade: kind.Key, Seats: seats.OrderBy(seat => seat.Whose).ToArray()))).Concat(own)
            .OrderBy(state => state.Seats.Any(seat => seat.Whose == 0) ? -1 : state.Seats.Min(seat => order[seat.Full]))
            .Select((state, nth) => new Shared(string.Create(CultureInfo.InvariantCulture, $"z{nth:000}"), state.Fade, false, state.Seats)).ToList();

        static IEnumerable<Seat> Ways((int Whose, RiderClips On, string[] Names)[] all) => all.SelectMany(one => one.Names.Select((name, nth) => new Seat(one.Whose, nth, one.On.Full(name), one.On.ClipOf(name))));
        // Two that follow each other on their feet lie in one of these each: in the same one the second would never begin.
        // The rolls on a bare back under an animal's own game go into the second of these as well: they take no places of their own. One on its way out reads the number of the next one, so a roll
        // and what it goes on into from the same picture lie in the same one, and only the number changes (RiderPose).
        Seat[] up = [.. Ways(Riders(others, 0, rider => rider.Names.Where(IsUp))), .. Ways(Riders(others, Unsaddled, rider => rider.OnFoot.Where((name, nth) => nth % 2 == 1 && !rider.AtOnce.Contains(name))))];
        Seat[] theirs = [.. Ways(Riders(others, Unsaddled, rider => rider.Bare.Where(name => WildPoses.IsUp(name) || WildPoses.IsOff(name)).Concat(rider.OnFoot.Where((name, nth) => nth % 2 == 0 && !rider.AtOnce.Contains(name))).Concat(rider.Once)))];
        Seat[] bare = [.. Ways(Riders(mounts.Select(mount => mount.Rider).Where(rider => rider.Shared), 0, rider => rider.Bare.Where(WildPoses.IsUp)))];
        // Whoever is thrown down by a blow is in it as it lands: with a fade like the others' they still ran on under its paws.
        Seat[] struck = [.. Ways(Riders(others, Unsaddled, rider => rider.AtOnce))];
        if (struck.Length > 0) states.Insert(0, new(Struck, Blow, true, struck));
        if (theirs.Length > 0) states.Insert(0, new(Bareback, 0.2, true, theirs));
        if (bare.Length > 0) states.Insert(0, new(BareUp, 0.2, true, bare));
        if (up.Length > 0) states.Insert(0, new(Up, 0.15, true, up));
        return new(mounts, states, states.SelectMany(state => state.Seats.Select(seat => (State: state, Seat: seat))).ToFrozenDictionary(one => one.Seat.Full, StringComparer.Ordinal));
    }

    private static bool IsUp(string name) => name.StartsWith("saddle_up_", StringComparison.Ordinal);
    // With its quiet one, if it has one. The ways over lie together, and are none of these.
    private static bool IsLoose(RiderClips rider, string name) =>
        rider.Rides(name) is var rides && rider.IsOwn(rides) && (rider.At(rides) is not { State: var state } || state == rides) && KindOf(rider, name) == Quick;

    // An animal's own body goes into a stroke in 0.45 s, looks up in 0.35 and turns on the spot in 0.25 (blocks/*.animations.json): the rider goes along.
    private static double KindOf(RiderClips rider, string name)
    {
        // In the air it has a time of its own for all of them (flies.looks.rider_blend_in).
        if (AirLooks.IsSeat(name)) return Nearest(rider.AirFadeOf(name), Fades);
        var what = rider.Rides(name).Split('_') is [_, .. var words] ? words : [];
        return what switch
        {
            // A bridge ("walk_to_trot"): it begins with the picture they are in.
            [_, "to", ..] => Quick,
            ["walk", ..] => Walks,
            ["swim", "fast", ..] or ["turn", ..] => Nearest(0.25, Fades),
            ["swim", ..] or ["tread"] or ["alert"] or ["dive"] or ["idle", ..] => Calm,
            _ => Nearest(rider.FadeOf(WildPoses.Is(name) ? RunPoses.Saddled + name[WildPoses.Prefix.Length..] : name) ?? Quick, [.. Fades.Where(fade => fade < Walks)]),
        };
    }

    private static double Nearest(double seconds, IReadOnlyList<double> of) => of.MinBy(fade => Math.Abs(fade - seconds));

    // ------------------------------------------------------------------------------------------------------- on the graph

    /// <summary>A state as Kiln takes it.</summary>
    internal static PlayerAnimPose Pose(Shared state)
    {
        var pose = new PlayerAnimPose(state.Name) { BlendIn = (float)state.BlendIn, Loop = !state.Timed, Timed = state.Timed };
        if (state.Mixed) return pose with { Blend = Mixed([.. state.Seats]) };
        if (!state.Asks && state.Seats is [{ Way: null } only]) return pose with { Clip = only.Clip };
        if (state.Seats[0].Way is null)
        {
            var each = state.Seats.GroupBy(seat => seat.Whose).ToDictionary(one => Number(one.Key), one => one.First().At is null ? (one.Single().Clip, null) : Sits([.. one]));
            foreach (var own in state.Seats.Select(seat => seat.Whose).Where(whose => whose >= Crosses && First(whose) == whose).Distinct()) each[Number(own + Crosses - 1)] = each[Number(own)];
            // Kiln wants two in a blend: one that is alone in it is there twice.
            if (each.Count == 1) each["0"] = each.Values.Single();
            return pose with { Blend = Split(new() { Input = Whose, Smoothing = AtOnce }, each) };
        }
        var whose = state.Seats.GroupBy(seat => seat.Whose).ToDictionary(one => Number(one.Key), one => new PlayerAnimBlend { Input = Way, Smoothing = AtOnce, Clips = Ways([.. one]) });
        if (!state.Asks) return pose with { Blend = whose.Values.Single() };
        if (whose.Count == 1) whose["0"] = whose.Values.Single();
        return pose with { Blend = new PlayerAnimBlend { Input = Whose, Smoothing = AtOnce, Nested = whose } };

        // One with a single way is there twice as well: for a blend of one Kiln refuses the whole state, and with it the ways of all the others.
        static Dictionary<string, string> Ways(Seat[] seats)
        {
            var clips = seats.ToDictionary(seat => Number(seat.Way!.Value), seat => seat.Clip);
            if (seats is [var only]) clips[Number(only.Way!.Value + 1)] = only.Clip;
            return clips;
        }
    }

    // The game advances by the smoothed gait's duration only if gait is the outer blend.
    // Where the mount nests gait under its running leap, nest it under the choice to aim
    // here too. The same circles, numbers and fades, but both clocks now change rate together.
    private static PlayerAnimBlend Mixed(Seat[] seats)
    {
        var rows = seats.GroupBy(seat => seat.At!.Value.Gait!.Value).ToArray();
        if (Mounts.All.Any(m => m.Rider.Whose == seats[0].Animal && m.Leaps?.Running is { ByNumber: true })
            && rows.All(row => row.Any(Aims)))
            return new()
            {
                Input = Goes.Seat, Smoothing = Goes.Glides,
                Nested =
                {
                    [Number(Goes.Turned)] = Gaits(false),
                    [Number(Goes.Round - Goes.Turned)] = Gaits(true),
                },
            };
        return Gaits(null);

        static bool Aims(Seat seat) => seat.At!.Value.Seat >= Goes.Round / 2;

        PlayerAnimBlend Gaits(bool? aiming)
        {
            var gaits = rows.ToDictionary(row => Number(row.Key), row => aiming is null ? Sits([.. row]) : Circle([.. row.Where(seat => Aims(seat) == aiming)]));
            // One alone is there twice: Kiln wants two in a blend.
            if (gaits.Count == 1) gaits[Number(rows[0].Key + 1)] = gaits.Values.Single();
            return Split(new() { Input = Goes.Gait, Smoothing = Goes.Glides }, gaits);
        }
    }

    private static PlayerAnimBlend Split(PlayerAnimBlend blend, Dictionary<string, (string? Clip, PlayerAnimBlend? Blend)> at)
    {
        foreach (var (number, (clip, nested)) in at)
            if (clip is not null) blend.Clips[number] = clip;
            else blend.Nested[number] = nested!;
        return blend;
    }

    private static (string? Clip, PlayerAnimBlend? Blend) Sits(Seat[] seats)
    {
        var (rides, aims) = (Circle([.. seats.Where(seat => seat.At!.Value.Seat < Goes.Round / 2)]), Circle([.. seats.Where(seat => seat.At!.Value.Seat >= Goes.Round / 2)]));
        if (aims is (null, null)) return rides;
        var blend = new PlayerAnimBlend { Input = Goes.Seat, Smoothing = Goes.Glides };
        foreach (var (at, circle) in new[] { (Goes.Turned, rides), (Goes.Round - Goes.Turned, aims) })
            if (circle.Clip is { } clip) blend.Clips[Number(at)] = clip;
            else blend.Nested[Number(at)] = circle.Blend!;
        return (null, blend);
    }

    private static (string? Clip, PlayerAnimBlend? Blend) Circle(Seat[] seats)
    {
        if (seats.Length < 2) return (seats.FirstOrDefault()?.Clip, null);
        var clips = seats.ToDictionary(seat => Around(seat.At!.Value.Seat), seat => seat.Clip);
        // It is closed where its last clip is its first one again.
        var first = clips.Keys.Min();
        clips[first + 360] = clips[first];
        return (null, new() { Input = Goes.Seat, Circular = true, Smoothing = Goes.Glides, Clips = clips.ToDictionary(clip => Number(clip.Key), clip => clip.Value) });

        static int Around(int seat) => seat >= Goes.Round / 2 ? seat - Goes.Round : seat;
    }

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    internal static void Define(BootContext boot, Logger log)
    {
        foreach (var state in States)
        {
            PlayerAnimDefineResult result;
            try { result = Stage(boot, state); }
            catch (Exception e) when (e is MissingMethodException or TypeLoadException)
            {
                log.Warn("This Kiln knows no poses that share a place: riders of the other animals sit as on a horse.");
                return;
            }
            if (result.Status != PlayerAnimStateStatus.Pending && !result.Ok) log.Warn($"The riders' pose '{state.Name}' ({state.Seats[0].Full} and {state.Seats.Count - 1} more) could not be staged: {result.Reason}");
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static PlayerAnimDefineResult Stage(BootContext boot, Shared state) => PlayerAnimStates.DefinePlayerPose(boot, Pose(state));

    /// <summary>Whether the game shows this pose, and not another one that lies in the same state.</summary>
    internal static bool Shows(string full) => Of(full) is not { } at || at is { State: { Asks: false, Mixed: false }, Seat.Way: null or 0 } || at.Seat.Whose == 0 && at.Seat.Way is null || Capabilities.Is(Capability);

    /// <summary>Which one plays, right after the state was asked for.</summary>
    internal static void Say(AnimationLease pose, string full)
    {
        if (Of(full) is not { } at) return;
        if (at.Seat.At is { } place)
        {
            if (place.Gait is { } gait) WildPoses.Set(pose, Goes.Gait, gait);
            WildPoses.Set(pose, Goes.Seat, place.Seat);
        }
        if (at.State.Asks) WildPoses.Set(pose, Whose, at.Seat.Whose);
        if (at.Seat.Way is { } way) WildPoses.Set(pose, Way, way);
    }
}
