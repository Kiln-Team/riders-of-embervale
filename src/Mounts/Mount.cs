// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;

namespace WarHorse;

/// <summary>
/// An animal that can be ridden, as its file says it (mounts/KEY.json). It is read once, when the mod starts, and never changes. Everything in the mod that
/// differs from one animal to the next asks this object; no other place knows one of them by name. The file is written by two sides: the tools in art/
/// have the sections about joints, clips and places, and what stands in <see cref="Ours"/> is this code's own.
/// </summary>
internal sealed class Mount
{
    /// <summary>The sections nobody else reads. A name in them that the code doesn't ask for is an error.</summary>
    private static readonly string[] Ours = ["order", "words", "coats", "creature", "gifts", "parts", "handling", "fights", "idles", "rider", "sounds", "made", "missing"];

    internal string Key { get; }
    internal MountPack? Pack { get; }
    internal string ModId => Pack?.Source.Id ?? HorseKinds.ModId;
    /// <summary>Where it stands among the others, wherever all are shown.</summary>
    internal int Order { get; }
    /// <summary>Which lines the mod says about it.</summary>
    internal Words Words { get; }
    /// <summary>What its hair or its shell can be like. A coat belongs to one animal only: in a save it says which one it is.</summary>
    internal IReadOnlyList<Livery> Coats { get; }
    /// <summary>How it lives in the wild; null for one that isn't found there.</summary>
    internal WildLife? Wild { get; }
    /// <summary>Where its place goes in those of its clips that take it somewhere.</summary>
    internal IReadOnlyDictionary<string, PlaceWay> Ways { get; }
    /// <summary>The keys of the coats that wild ones have.</summary>
    internal IReadOnlyList<string> WildCoats { get; }
    internal Kinds Kinds { get; }
    internal GiftRanges Gifts { get; }
    /// <summary>Null: nothing fits it.</summary>
    internal Armour? Armour { get; }
    /// <summary>Per-animal home bed/trough geometry and care clip lengths (<c>parts.home</c>); null when not authored yet.</summary>
    internal HomeSpecs? Home { get; }
    /// <summary>Per-animal daytime yard clip lengths, solo acts, and pair meetings (<c>parts.yard</c>); null when not authored yet.</summary>
    internal YardSpecs? Yard { get; }
    internal Gaits Gaits { get; }
    internal Reins Reins { get; }
    internal Lean Lean { get; }
    internal Clips Clips { get; }
    /// <summary>Where a rider sits, and how they get there.</summary>
    internal MountTimes Times { get; }
    internal Footing Footing { get; }
    internal Hills Hills { get; }
    internal Pathing Path { get; }
    /// <summary>Animation states of this mount's great leaps and pounces where terrain suspension must stand back.</summary>
    internal FrozenSet<uint> CarriedStates { get; }
    internal Fights Fights { get; }
    internal Habits Habits { get; }
    /// <summary>All clips that code starts on it.</summary>
    internal IReadOnlyList<Move> Moves { get; }
    internal Voice Voice { get; }
    /// <summary>How it flies; null for one that doesn't.</summary>
    internal Air? Air { get; }
    internal Clings? Clings { get; }
    internal Heat? Heat { get; }
    internal Perches? Perches { get; }
    internal DivingStrike? Strikes { get; }
    /// <summary>It has wings, and a rider can take it up.</summary>
    internal bool Flies => Air is not null;
    /// <summary>Its great leap; null for one that only jumps.</summary>
    internal Leaps? Leaps { get; }
    /// <summary>What its rider does with the mount keys.</summary>
    internal IReadOnlyList<KeyMove> KeyMoves { get; }
    /// <summary>The move that comes with its great leap; null: it only lands.</summary>
    internal KeyMove? LeapMove { get; }
    /// <summary>A leap made only when fighting alone. It gives the rider no new key or jump.</summary>
    internal GuardJump? GuardJump { get; }
    /// <summary>The clips somebody sits on it with.</summary>
    internal RiderClips Rider { get; }
    /// <summary>What the rider's camera keeps in view: the standing animal and its rider's head. Not the body's own bounds, which hold
    /// every move it can make and would put the camera too far back.</summary>
    internal BodyVisualBounds CameraBounds { get; }
    /// <summary>With this much air above its feet it fits, metres.</summary>
    internal double Headroom { get; }

    internal Mount(MountPart file, MountPack? pack = null, IEnumerable<string>? lines = null)
    {
        Pack = pack;
        Key = file.Text("key");
        Order = file.Whole("order");
        Words = new(file, Key, lines);
        var parts = file.Find("parts");
        Gaits = new(file);
        Wild = parts?.Find("herds") is { } herds ? new(file, herds, Gaits) : null;
        Coats = [.. file.Each("coats").Select(coat => new Livery(coat.Text("key"), coat.Text("armor", null), Wild is not null, coat.Text("model", null), coat.Text("bare", null))
        {
            Portrait = coat.Text("portrait", null) ?? coat.Text("key"),
        })];
        if (Coats.Count == 0) throw file.Wrong("coats", "is empty");
        WildCoats = Wild is not null ? [.. Coats.Select(coat => coat.Key)] : [];
        (Kinds, Gifts) = (new(file, Coats[0].Key), new(file));
        Armour = parts?.Find("armour") is { } armour ? Armour.Of(armour) : null;
        Home = parts?.Find("home") is { } home ? new(home) : null;
        Yard = parts?.Find("yard") is { } yard ? new(yard) : null;
        Reins = new(file, Gaits);
        Lean = new(file, Gaits, Reins);
        Clips = new(file, Gaits);
        Times = new(file);
        Footing = new(file, ModId);
        Hills = new(file);
        Path = new(file);
        var moves = new Moves(file);
        (Fights, Habits, Moves) = (new(file, moves), new(file, moves), moves.All);
        Voice = new(file);
        Air = parts?.Find("flies") is { } flies ? new(flies) : null;
        Clings = parts?.Find("clings") is { } clings ? new(clings, file) : null;
        Heat = parts?.Find("heat") is { } heat ? new(heat, file) : null;
        Perches = parts?.Find("perches") is { } perches ? new(perches) : null;
        Strikes = parts?.Find("strikes") is { } strikes ? new(strikes, file) : null;
        if (Wild?.Soars is not null && Air is null) throw parts!.Wrong("herds", "has soars, and that needs flies");
        Leaps = parts?.Find("leaps") is { } leaps ? Air is null ? new(leaps, file) : throw parts.Wrong("leaps", "can't go with flies: Jump does both") : null;
        Rider = new(file, Clips, Fights, Times, Air?.Looks, Wild is { Bucks: true });
        var all = KeyMove.Read(parts, moves, file);
        KeyMoves = [.. all.Where(move => move.AfterLeap is null)];
        LeapMove = all.FirstOrDefault(move => move.AfterLeap is not null);
        GuardJump = parts?.Find("slam") is { } slam ? GuardJump.Slam(slam, file)
            : Leaps is { } l && LeapMove is { } m && !KeyMoves.Any(move => move.Held is null) ? GuardJump.From(l, m) : null;
        CarriedStates = BuildCarriedStates(Leaps, all, GuardJump);
        // Until the tools in art/ write a section about its room.
        var room = file["made"]["room"];
        Ways = PlaceWay.Read(file["made"].Find("ways"));
        CameraBounds = new(room.Place("view_from"), room.Place("view_to"));
        Headroom = room.Number("headroom");
        if (file.Unread(Ours).ToArray() is { Length: > 0 } slips) throw new MountFileException($"mounts/{Key}.json: nothing reads {string.Join(", ", slips)}");
    }

    /// <param name="files">The text of each file by its key, for one that is mostly like another one.</param>
    internal static Mount Read(string key, Func<string, string?> files) => new(MountPart.File(key, files));

    private static FrozenSet<uint> BuildCarriedStates(Leaps? leaps, IReadOnlyList<KeyMove> moves, GuardJump? guardJump)
    {
        HashSet<uint> states = [];
        if (leaps is not null)
        {
            if (leaps.Springs is { } s) states.Add(s.State);
            if (leaps.Flies is { } f) states.Add(f.State);
            if (leaps.Running is { } r)
                foreach (var sp in r.Springs) states.Add(sp.Look.State);
        }
        foreach (var m in moves)
            if (m.Springs is { } sp)
            {
                states.Add(sp.Up.State);
                states.Add(sp.Flies.State);
            }
        if (guardJump is not null)
        {
            if (guardJump.Springs is { } gs) states.Add(gs.State);
            if (guardJump.Flies is { } gf) states.Add(gf.State);
        }
        return states.Count == 0 ? FrozenSet<uint>.Empty : states.ToFrozenSet();
    }

    public override string ToString() => Key;
}
