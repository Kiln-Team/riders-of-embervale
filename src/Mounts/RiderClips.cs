// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;

namespace WarHorse;

/// <summary>
/// The clips somebody sits on one animal with. There is one for each clip of the animal that they sit through, of the same length and the same name with "saddle_" before it, and those
/// to get on and off (<see cref="RiderPose"/>); an animal that bucks has more of them (<see cref="WildPoses"/>). Animals with the same back share them; one of another shape has its own, and the rest of the code goes on saying "saddle_walk".
/// </summary>
internal sealed class RiderClips
{
    private const char Of = '/';
    private const string Root = "saddle_";

    private static readonly (string Name, Legs? Under)[] Ground =
    [
        (RiderPose.Sit, null), (RiderPose.Walk, Legs.Walk), (RiderPose.Trot, Legs.Trot), (RiderPose.Canter, Legs.Canter), (RiderPose.Gallop, Legs.Gallop),
        (RiderPose.Rear, null), (RiderPose.Kick, null), (RiderPose.Jump, Legs.Hop), (RiderPose.Land, Legs.Land), (RiderPose.LandRunning, Legs.LandRunning), (RiderPose.Brake, Legs.Stop),
        (RiderPose.Leap, Legs.Leap), (RiderPose.BrakeShort, Legs.StopShort), (RiderPose.CanterOff, Legs.CanterOff), (RiderPose.GallopOff, Legs.GallopOff), (RiderPose.LandRunningOff, Legs.LandRunningOff),
        .. Turns(RiderPose.Walk, Legs.Walk), .. Turns(RiderPose.Trot, Legs.Trot), .. Turns(RiderPose.Canter, Legs.Canter), .. Turns(RiderPose.Gallop, Legs.Gallop),
        // In water that is too deep to stand in.
        (RiderPose.Swim, Legs.Swim), .. Turns(RiderPose.Swim, Legs.Swim), (RiderPose.Tread, Legs.Tread),
    ];

    private static (string, Legs?)[] Turns(string pose, Legs legs) => [(pose + RiderPose.ToTheLeft, legs), (pose + RiderPose.ToTheRight, legs)];

    private readonly string _whose, _short;
    private readonly FrozenDictionary<string, string> _full;
    private readonly FrozenDictionary<string, double> _strides, _fades;
    private readonly string[] _own, _blows;
    private readonly FrozenDictionary<string, string> _quiet;
    private readonly FrozenSet<string> _bridges;
    private readonly FrozenDictionary<string, Place> _places;
    private readonly FrozenDictionary<uint, string> _ownBy;

    /// <summary>Where a pose lies in a state that this animal's rider doesn't leave from one to the next (<see cref="Goes"/>): what number each of the two has there.</summary>
    /// <param name="State">All their gaits; or the clips that lead out of a gait, or out of standing (<see cref="Bridge"/>); or one pose, with and without a weapon up.</param>
    /// <param name="Gait">Null: its state doesn't ask for that number, and it stays what it was.</param>
    /// <param name="Over">Which of the clips that lead out of a gait, from 1 on: it is told by the number that says whose they are (<see cref="RiderRoom.Crosses"/>).</param>
    internal readonly record struct Place(string State, int? Gait, int Seat, int Over = 0);

    /// <summary>They are the clips the others share too, those of the first animal.</summary>
    internal bool Shared => _whose.Length == 0;
    /// <summary>The number by which the player's graph finds this animal's clips among those of the others (<see cref="RiderRoom"/>): its digit, or the first of a run of its own where it has
    /// ways over (<see cref="RiderRoom.Crosses"/>); 0 for those that are shared.</summary>
    internal int Whose { get; }
    /// <summary>The digit its clips' names begin with; 0 for those that are shared.</summary>
    internal int Digit => Shared ? 0 : _short[0] - '0';
    /// <summary>What they are called, without a word about the animal.</summary>
    internal IReadOnlyList<string> Names { get; }

    /// <summary>And those on a bare back, or off it (<see cref="WildPoses"/>).</summary>
    internal IReadOnlyList<string> Bare { get; }
    /// <summary>Those of them that are seats in the air, for one that is won up there (rider.bare_air), each with the ways it leans in; empty for all others. On a horse's back there is one for each under the saddle;
    /// an animal with rider clips of its own has only those it names (<see cref="Bareback"/>).</summary>
    internal IReadOnlyDictionary<string, LeanWays> InTheAir { get; }
    /// <summary>Those of them they sit in for as long as it goes on so, as in a gait: under one that runs with them (<see cref="RunPoses"/>), or between two stabs (<see cref="StabRide"/>). The others are played once, on the server's clock, each in a state of its own.</summary>
    internal IReadOnlyList<string> BareGaits { get; }
    /// <summary>For an animal whose own game shows bare poses (<see cref="BaitRider"/>): those that begin when they are asked for, the ones that go round and those played once from their start;</summary>
    internal IReadOnlyList<string> Holds { get; }
    /// <summary>and all the others but those up and off, which go by the server's clock: each roll, and what it goes on into from the same picture (<see cref="RiderRoom"/>).</summary>
    internal IReadOnlyList<string> Once { get; }
    /// <summary>On their own feet beside it: how they hold out what this animal eats, where that isn't done as before a horse, or how it throws them down. Two that follow each other stand side by side in the list.</summary>
    internal IReadOnlyList<string> OnFoot { get; }
    /// <summary>Those of them that begin with a blow: they are in them at once, for an animal's paws are on them already ("at_once").</summary>
    internal IReadOnlyList<string> AtOnce { get; }

    /// <summary>Seconds in which they go from one pose in the air into the next; 0 on an animal that doesn't fly.</summary>
    internal double AirBlendIn { get; }
    private readonly FrozenDictionary<string, double> _airFades;
    private readonly FrozenDictionary<string, string> _bareback;
    /// <summary>The same into one of <see cref="InTheAir"/>: a seat for something that comes suddenly has a time of its own (rider.bare_air.fades_in).</summary>
    internal double AirFadeOf(string name) => _airFades.TryGetValue(name, out var fade) ? fade : AirBlendIn;

    /// <param name="air">The looks of one that flies: they sit through each in a pose of its own, and <see cref="AirLooks.Seat"/> says which one when (art/pegasus/anim/write_seats.py).</param>
    internal RiderClips(MountPart mount, Clips clips, Fights fights, MountTimes times, AirLooks? air, bool bucks)
    {
        AirBlendIn = air?.RiderBlendIn ?? 0;
        var rider = mount["rider"];
        (_whose, _short) = (rider.Text("clips"), rider.Text("short"));
        if ((_whose.Length == 0) != (_short.Length == 0)) throw rider.Wrong("short", "and clips have to be both there or both empty");
        // No state of ours begins with a digit, so with one before them these are nobody else's.
        if (_short.Length > 1 || _short.Length == 1 && _short[0] is not (>= '1' and <= '9') || _whose.Contains(Of)) throw rider.Wrong("short", "has to be one digit from 1 to 9");
        string[] without = rider.Has("without") ? rider.Words("without") : [];
        // What only this animal does, and its rider with it: a stroke, a part of a great leap, a move on a key.
        var own = rider.Has("own") ? rider.Words("own") : [];
        if (own.Length > 0 && Shared) throw rider.Wrong("own", "is for clips of its own rider");
        _own = [.. own.Select(clip => Root + clip)];
        // On the spot, and the same blow out of a gait.
        _blows = mount.Find("parts") is { } parts && parts.Has("moves")
            ? [.. parts.Each("moves").Where(move => move.Has("clip")).SelectMany(Blows)] : [];

        static IEnumerable<string> Blows(MountPart move)
        {
            var clip = Root + move.Text("clip");
            yield return clip;
            yield return clip + "_walk";
            yield return clip + "_run";
            if (move.Find("behind") is { } back) yield return Root + back.Text("clip");
        }

        var by = own.ToDictionary(StateOwn, clip => Root + clip);
        // What the animal does in more than one way and they sit through in the same one.
        if (rider.Find("through") is { } through)
            foreach (var state in through.Names.Where(through.Has))
            {
                if (!own.Contains(through.Text(state))) throw through.Wrong(state, $"is {through.Text(state)}, which isn't among its own");
                if (!by.TryAdd(StateOwn(state), Root + through.Text(state))) throw through.Wrong(state, "has a clip of its own");
            }
        _ownBy = by.ToFrozenDictionary();

        static uint StateOwn(string state) => PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", state));
        MountSide[] sides = [MountSide.Left, MountSide.Right];
        string[] all =
        [
            .. Ground.Where(pose => pose.Name switch { RiderPose.Rear => fights.Front is not null, RiderPose.Kick => fights.Behind is not null, _ => pose.Under is not { } legs || clips.InsteadOf(legs) == legs })
                .Select(pose => pose.Name),
            .. sides.SelectMany(side => times.WalkUps.Select(walk => MountTimes.UpClip(side, walk))), .. sides.Select(MountTimes.DownClip), .. times.HasBehind ? [MountTimes.BehindClip] : Array.Empty<string>(),
            .. air?.RiderSeats ?? [],
        ];
        if (_own.Intersect(all).FirstOrDefault() is { } twice) throw rider.Wrong("own", $"has {twice[Root.Length..]}, which every animal's rider has");
        if (without.Except(all).FirstOrDefault() is { } slip) throw rider.Wrong("without", $"has {slip}, which nobody would sit in there anyway");
        string[] sits = [.. all.Except(without), .. _own];
        // As quiet as somebody who aims: one beside each clip they ride with, where the animal has them.
        var quiet = rider.Has("aims") ? rider.Words("aims") : [];
        if (quiet.Length > 0 && (Shared || !clips.GoInStep)) throw rider.Wrong("aims", "is for clips of its own rider, on an animal whose gaits go on in step");
        foreach (var seat in quiet)
            if (!seat.StartsWith(AimSeat.Seats, StringComparison.Ordinal) || !sits.Contains(Under(seat))) throw rider.Wrong("aims", $"has {seat}, and they have no clip to ride with that goes with it");
        _quiet = quiet.ToFrozenDictionary(Under, StringComparer.Ordinal);
        _bridges = clips.Bridges.Select(bridge => Root + bridge.Name).Where(_own.Contains).ToFrozenSet(StringComparer.Ordinal);
        Whose = Digit * (_bridges.Count > 0 ? RiderRoom.Crosses : 1);
        Names = [.. sits, .. quiet];
        Dictionary<string, Place> places = new(StringComparer.Ordinal);
        if (!Shared && clips.GoInStep)
        {
            foreach (var (name, under) in Ground)
                if (under is { } legs && Goes.At(legs) is { } at && sits.Contains(name))
                    places[name] = new(Goes.State, Goes.From(Whose) + at, name.EndsWith(RiderPose.ToTheLeft, StringComparison.Ordinal) ? -Goes.Turned : name.EndsWith(RiderPose.ToTheRight, StringComparison.Ordinal) ? Goes.Turned : 0);
            // Those out of a gait never follow each other, for a gait or standing lies between them, and neither do those out of standing: each lie in one state. Both in one, and somebody who rides on just as it
            // came to a stand would stay in the clip they are in.
            foreach (var kind in clips.Bridges.Where(bridge => _own.Contains(Root + bridge.Name)).GroupBy(bridge => bridge.From == Legs.Stand))
            {
                Bridge[] ways = [.. kind];
                if (ways.Length >= RiderRoom.Crosses) throw rider.Wrong("own", $"has {ways.Length} clips that lead from one gait into another: too many for its numbers");
                for (var nth = 0; nth < ways.Length; nth++)
                    places[Root + ways[nth].Name] = new(kind.Key ? "off" : "over", null, 0, nth + 1);
            }
            // Every other clip lies in one state with its quiet one: a weapon comes up in the middle of a leap and the leap goes on.
            foreach (var (name, seat) in _quiet)
            {
                if (!places.TryGetValue(name, out var rides)) places[name] = rides = new(name, null, 0);
                places[seat] = rides with { Seat = rides.Seat + Goes.Round };
            }
        }
        _places = places.ToFrozenDictionary(StringComparer.Ordinal);
        // One that throws them in a way of its own has another back than the horse: only the bare poses its file names (RunPoses).
        var runs = mount.Find("parts")?.Find("herds")?.Find("runs") is not null;
        InTheAir = (rider.Find("bare_air") is { } seats ? Seats(seats) : []).ToFrozenDictionary(StringComparer.Ordinal);
        _airFades = (rider.Find("bare_air")?.Find("fades_in") is { } fades ? fades.Names.Where(fades.Has).ToDictionary(name => WildPoses.InTheAir + name, name => fades.Number(name), StringComparer.Ordinal) : [])
            .ToFrozenDictionary(StringComparer.Ordinal);
        foreach (var (name, fade) in _airFades)
            if (!InTheAir.ContainsKey(name) || !(fade > 0)) throw rider.Wrong("bare_air", $"has {name[WildPoses.InTheAir.Length..]} in fades_in: it has to be one of its seats, in more than 0 seconds");
        _bareback = (rider.Find("bare_air") is { } those && !Shared ? Instead(those) : []).ToFrozenDictionary(StringComparer.Ordinal);
        Bare = [.. rider.Has("bare") ? rider.Words("bare").Select(name => WildPoses.Prefix + name) : runs ? [] : WildPoses.On(bucks, times), .. InTheAir.Keys.Order(StringComparer.Ordinal)];
        var rounds = mount.Find("parts")?.Find("herds")?.Find("stabs") is { } stabs ? StabLife.GoesRound(stabs).Select(clip => WildPoses.Prefix + clip).ToArray() : [];
        BareGaits = Shared ? [] : runs ? [.. Bare.Where(name => !WildPoses.IsUp(name) && !WildPoses.IsOff(name))] : [.. Bare.Where(rounds.Contains)];
        Holds = Named("holds");
        Once = Holds.Count == 0 ? [] : [.. Bare.Where(name => !WildPoses.IsUp(name) && !WildPoses.IsOff(name) && !Holds.Contains(name) && !InTheAir.ContainsKey(name))];
        OnFoot = rider.Has("on_foot") ? rider.Words("on_foot") : [];
        AtOnce = rider.Has("at_once") ? rider.Words("at_once") : [];
        if (AtOnce.FirstOrDefault(name => !OnFoot.Contains(name)) is { } odd) throw rider.Wrong("at_once", $"has {odd}, which isn't among those on foot");
        if (Shared && (OnFoot.Count > 0 || rider.Has("bare"))) throw rider.Wrong("clips", "has to name its own for bare and on_foot");
        _full = Names.Concat(Bare).Concat(OnFoot).ToFrozenDictionary(name => name, Whole, StringComparer.Ordinal);
        // In a rider's clip of its own the hips go up and down with its back: they have to come into a gait as fast as the back does, or they leave the saddle on the way. The first animal's
        // are as they always were.
        _fades = Shared ? FrozenDictionary<string, double>.Empty : Ground.Select(pose => (pose.Name, Gait: GaitUnder(pose.Under) is { } gait ? mount["gaits"].Find(gait) : null))
            .Where(pose => pose.Gait is not null).ToFrozenDictionary(pose => pose.Name, pose => pose.Gait!.Number("fade", 0.2), StringComparer.Ordinal);
        _strides = Ground.Where(pose => pose.Under is { } legs && clips.StrideOf(legs) is not null).ToFrozenDictionary(pose => pose.Name, pose => clips.StrideOf(pose.Under!.Value)!.Value, StringComparer.Ordinal);

        // On a horse's back every seat in the air has a twin on its bare back, and there may be more. The lists say what is mixed by the lean, by the names without their prefix.
        // Another back has only those of "also", each a twin too, and none that is mixed: they have a place each in the states they share (RiderRoom).
        Dictionary<string, LeanWays> Seats(MountPart part)
        {
            if (air is null) throw part.Wrong("also", "is for one that flies");
            var twins = air.RiderSeats.Concat(_own.Where(AirLooks.IsSeat)).Select(RunPoses.Bare);
            var also = part.Words("also").Select(name => WildPoses.InTheAir + name);
            if (!Shared)
            {
                if (part.Has("to_the_side") || part.Has("ahead_or_back")) throw part.Wrong("to_the_side", "and ahead_or_back are for clips on a horse's back");
                if (also.Except(twins).FirstOrDefault() is { } odd) throw part.Wrong("also", $"has {odd[WildPoses.InTheAir.Length..]}, and there is no such seat under its saddle");
                return also.ToDictionary(name => name, _ => LeanWays.None, StringComparer.Ordinal);
            }
            var of = twins.Concat(also).ToDictionary(name => name, _ => LeanWays.None, StringComparer.Ordinal);
            foreach (var (list, ways) in new[] { ("to_the_side", LeanWays.ToTheSide), ("ahead_or_back", LeanWays.AheadOrBack) })
                foreach (var name in part.Words(list).Select(name => WildPoses.InTheAir + name))
                    of[name] = of.TryGetValue(name, out var before) ? before | ways : throw part.Wrong(list, $"has {name[WildPoses.InTheAir.Length..]}, and there is no such seat");
            return of;
        }

        // Each seat under its saddle, and the one on its bare back in place of it. The back goes the same way in a lean and straight on, so one seat is enough for a look and its leans; "through" says which looks sit in that of another.
        Dictionary<string, string> Instead(MountPart part)
        {
            Dictionary<string, string> of = new(StringComparer.Ordinal);
            var others = part.Find("through");
            foreach (var seat in air!.RiderSeats.Concat(_own.Where(AirLooks.IsSeat)))
            {
                var twin = RunPoses.Bare(seat);
                if (!InTheAir.ContainsKey(twin) && LeanOf(twin) is { } lean) twin = twin[..^lean.Length];
                if (InTheAir.ContainsKey(twin)) of[seat] = twin;
                else if (others?.Text(twin[WildPoses.InTheAir.Length..], null) is { } like)
                    of[seat] = InTheAir.ContainsKey(WildPoses.InTheAir + like) ? WildPoses.InTheAir + like : throw others.Wrong(twin[WildPoses.InTheAir.Length..], $"is {like}, which isn't among its seats");
            }
            if (others?.Names.FirstOrDefault(name => InTheAir.ContainsKey(WildPoses.InTheAir + name) || !of.ContainsKey(AirLooks.Seats + name)) is { } idle) throw others.Wrong(idle, "has a seat of its own, or there is none under its saddle");
            return of;
        }

        static string? LeanOf(string seat) => new[] { RiderPose.ToTheLeft, RiderPose.ToTheRight, AirLooks.Up, AirLooks.Down }.FirstOrDefault(lean => seat.EndsWith(lean, StringComparison.Ordinal));

        // Some of its bare ones, by their names without the prefix.
        string[] Named(string key)
        {
            if (!rider.Has(key)) return [];
            string[] some = [.. rider.Words(key).Select(name => WildPoses.Prefix + name)];
            return some.FirstOrDefault(name => !Bare.Contains(name)) is { } not ? throw rider.Wrong(key, $"has {not}, which isn't among its bare ones") : some;
        }
    }

    // "saddle_aims_walk" lies beside "saddle_walk", and "saddle_aims" beside "saddle".
    private static string Under(string seat) => AimSeat.Root + seat[AimSeat.Seats.Length..];

    /// <summary>Where it lies among those they go over into without anything that begins; null: it has a beginning.</summary>
    internal Place? At(string name) => _places.TryGetValue(name, out var place) ? place : null;

    /// <summary>One of the gaits that take the stride over from each other.</summary>
    internal bool IsGait(string name) => At(name) is { State: Goes.State };

    /// <summary>How they sit in place of this pose while they aim: the same hips on the same back, with a quiet back and arms; null: as they ride.</summary>
    internal string? QuietOf(string name) => _quiet.GetValueOrDefault(name);

    /// <summary>It comes in the very step in which the animal begins what belongs to it, whatever they were about to do: a moment later it would be off its stride from then on. So it is with the gaits of an animal
    /// that go on in step, and with the clips that lead into one.</summary>
    internal bool KeepsTime(string name) => IsGait(name) || _bridges.Contains(name);

    /// <summary>Every pose with a quiet one beside it, by its whole name.</summary>
    internal IEnumerable<string> Aimed => _quiet.Keys.Select(Full);

    internal bool IsQuiet(string name) => name.StartsWith(AimSeat.Seats, StringComparison.Ordinal);

    /// <summary>How they sit without a saddle where they would sit so under one, in the air. For what an animal with rider clips of its own has none for, it is the name of a twin that nobody has: then they sit as under
    /// the saddle (<see cref="RiderPose"/>), for no other seat goes up and down with that back.</summary>
    internal string Bareback(string seat) => _bareback.GetValueOrDefault(seat) ?? RunPoses.Bare(seat);

    private static string? GaitUnder(Legs? legs) => legs switch
    {
        Legs.Walk => "walk",
        Legs.Trot => "trot",
        Legs.Canter or Legs.CanterOff => "canter",
        Legs.Gallop or Legs.GallopOff => "gallop",
        _ => null,
    };

    /// <summary>Seconds in which they go over into one of them, where that hangs on the animal; null: as every pose.</summary>
    internal double? FadeOf(string name) => _fades.TryGetValue(Rides(name), out var fade) ? fade : null;

    /// <summary>The pose they ride in with the same hips: itself, or the one it is the quiet seat of.</summary>
    internal string Rides(string name) => IsQuiet(name) ? Under(name) : name;

    private string Whole(string name) => Shared ? name : $"{_whose}{Of}{name}";

    /// <summary>The name of one of them among those of all animals.</summary>
    internal string Full(string name) => Shared ? name : _full.TryGetValue(name, out var full) ? full : Whole(name);
    /// <summary>Seconds of one stride, or one stroke, in it; null: it has none.</summary>
    internal double? StrideOf(string name) => _strides.TryGetValue(name, out var stride) ? stride : null;

    /// <summary>How they sit while the animal shows this state of its own; null: there is no clip for it, and they sit as they would without it.</summary>
    internal string? Through(uint state) => _ownBy.GetValueOrDefault(state);

    /// <summary>Only this animal has it.</summary>
    internal bool IsOwn(string name) => _own.Contains(name);

    /// <summary>How quickly somebody has to be in one of its own: 0 for a blow and a leap, 1 for what answers a blow, 2 for what is held or takes its time.</summary>
    internal int Haste(string name) => IsQuiet(name) ? Haste(Under(name)) : _blows.Contains(name) || _bridges.Contains(name) || name.StartsWith(Root + "leap_", StringComparison.Ordinal) || name.StartsWith(Root + "pounce_", StringComparison.Ordinal) ? 0
        : name.Contains("hit", StringComparison.Ordinal) || name.Contains("guard", StringComparison.Ordinal) ? 1 : 2;

    /// <summary>The state of the player's graph for one of them (<see cref="RiderStates"/>). What only this animal has goes by its number: "4o0".</summary>
    internal string StateOf(string name) => Array.IndexOf(_own, name) is >= 0 and var at ? $"{_short}o{at}" : _short + RiderStates.NameOf(name);
    /// <summary>The clip itself, by its GUID.</summary>
    internal string ClipOf(string name) => SaddleAim.ClipOn(_whose, name);

    /// <summary>The name without the animal's.</summary>
    internal static string BareOf(string full) => full[(full.IndexOf(Of) + 1)..];

    /// <summary>The state for a name of <see cref="Full"/>. Most animals' riders share theirs (<see cref="RiderRoom"/>).</summary>
    internal static string StateFor(string full)
    {
        if (RiderRoom.Of(full) is { } at) return at.State.Name;
        if (full.IndexOf(Of) is not (> 0 and var end)) return RiderStates.NameOf(full);
        foreach (var mount in Mounts.All)
            if (full.AsSpan(0, end).SequenceEqual(mount.Rider._whose)) return mount.Rider.StateOf(full[(end + 1)..]);
        return full;
    }

    /// <summary>Two animals either have the same clips under the same digit, or neither.</summary>
    internal bool Clashes(RiderClips other) => _whose == other._whose != (_short == other._short);
}
