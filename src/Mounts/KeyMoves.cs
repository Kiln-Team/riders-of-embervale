// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>A move its rider does with a key of its own: a blow like any other, and what only such a one has.</summary>
/// <param name="Name">What it is called: the text <c>move/NAME</c>.</param>
/// <param name="Slot">Which of the mount keys does it, from 1.</param>
/// <param name="Blow">When and where it hits. <see cref="Blow.TopSpeed"/>: faster than this it can't begin, and it goes no faster while it lasts.</param>
/// <param name="Height">It reaches so many metres above and below the point it hits.</param>
/// <param name="Stamina">The share of its breath it costs.</param>
/// <param name="Holds">It holds fast whom it hits; null: it doesn't.</param>
/// <param name="Poisons">It poisons them; null: it doesn't.</param>
/// <param name="AfterLeap">It comes with the great leap and has no key (<see cref="Slot"/> 0); null: a move on a key.</param>
/// <param name="Walking">The same blow out of the walk: the legs go on under it, at any speed (<see cref="Move.Over"/>); null: it does it as it stands.</param>
/// <param name="Running">And out of a trot, a canter or a gallop.</param>
/// <param name="Springs">It is a leap at an enemy, and the blow falls as it comes down; null: it isn't.</param>
/// <param name="Grabs">It snaps at an enemy and rolls with them; null: it doesn't. <see cref="Blow.Strength"/> is then what each turn takes, and the reaction the one of an enemy that is only bitten.</param>
/// <param name="Held">It is no blow, but lasts as long as its key is held; null: a press does it. <see cref="Blow"/> then only says how long it waits before it is there again.</param>
internal sealed record KeyMove(string Name, int Slot, Blow Blow, double Height, double Stamina, Holding? Holds = null, Poisoning? Poisons = null,
    LeapBlow? AfterLeap = null, Blow? Walking = null, Blow? Running = null, Spring? Springs = null, Cover? Held = null, Grab? Grabs = null)
{
    /// <summary>With Back held the same key hits behind instead. Both spend the same breath and start the same wait.</summary>
    internal Blow? Behind { get; init; }

    /// <summary>How it is done out of a gait.</summary>
    internal Blow From(HorseGait gait) => gait switch
    {
        HorseGait.Walk or HorseGait.Backing => Walking,
        HorseGait.Trot or HorseGait.Canter or HorseGait.Gallop => Running,
        _ => null,
    } ?? Blow;

    /// <summary>As many keys as there are for moves: one set for all animals.</summary>
    internal const int Slots = 4;
    /// <summary>What a move can be called. A new one is a line here and in the three files of i18n/.</summary>
    internal static readonly string[] Lines = ["move/claws", "move/sting", "move/guard", "move/pounce", "move/shell", "move/lurk", "move/roll", "move/talons", "move/beak", "move/bite", "move/strike"];

    /// <summary>The list in parts.moves; empty for an animal without one.</summary>
    /// <param name="clips">Its clips, where a move's own is found.</param>
    /// <param name="mount">The whole file.</param>
    internal static IReadOnlyList<KeyMove> Read(MountPart? parts, Moves clips, MountPart mount)
    {
        if (parts is null || !parts.Has("moves")) return [];
        List<KeyMove> all = [];
        foreach (var part in parts.Each("moves"))
        {
            var name = part.Text("name");
            if (!Lines.Contains($"move/{name}")) throw part.Wrong("name", $"is {name}, and no move is called that: {string.Join(", ", Lines)}");
            // What comes with the leap has no key, so nobody reads its name: it may be called as one that has.
            if (all.Exists(m => m.Name == name && m.AfterLeap is null != part.Has("after"))) throw part.Wrong("name", $"is {name} twice");
            var slot = 0;
            LeapBlow? leap = null;
            if (part.Has("after"))
            {
                if (part.Text("after") != "leap") throw part.Wrong("after", "can only be \"leap\"");
                if (!parts.Has("leaps")) throw part.Wrong("after", "has no great leap (parts.leaps) to come down from");
                if (part.Names.Contains("slot")) throw part.Wrong("slot", "is for a move on a key; this one comes with the leap");
                if (all.Exists(m => m.AfterLeap is not null)) throw part.Wrong("after", "is said by two moves; a leap comes down once");
                leap = LeapBlow.Read(part["falls"]);
            }
            else
            {
                slot = part.Whole("slot");
                if (slot < 1 || slot > Slots) throw part.Wrong("slot", $"has to be 1 to {Slots}");
                if (all.Exists(m => m.Slot == slot)) throw part.Wrong("slot", "is taken by another move");
            }

            if (Cover.Read(part.Find("held"), mount) is { } held)
            {
                if (leap is not null) throw part.Wrong("held", "is for a move on a key; this one comes with the leap");
                all.Add(new(name, slot, new(HorseBlow.Move, new("", 0), 0, 0, 0, NotBelow("again"), 0, HitReaction.None, 0, double.PositiveInfinity), 0, 0, Held: held));
                continue;
            }

            var springs = Spring.Read(part.Find("springs"), mount);
            if (springs is not null && leap is not null) throw part.Wrong("springs", "is for a move on a key; this one comes with the leap");
            var grabs = Grab.Read(part.Find("grabs"), mount);
            if (grabs is not null && (leap is not null || springs is not null)) throw part.Wrong("grabs", "is for a move on a key, and one that isn't a leap");
            var own = springs is not null || grabs is not null;
            // false: there is no clip for it yet, and its length has to be said. A leap at an enemy and a snap at one have their own, and say themselves when they hit.
            if (!own && !part.Names.Contains("clip")) throw part.Wrong("clip", "is missing");
            var move = own ? new Move("", 0) : part.Has("clip") ? OnFoot(part) : new Move("", Positive("lasts"));
            var hitsAt = own ? 0 : NotBelow("hits_at");
            if (hitsAt > move.Seconds) throw part.Wrong("hits_at", $"is after the move's end at {move.Seconds} s");
            var push = part.Whole("push");
            if (push < 0 || push > byte.MaxValue) throw part.Wrong("push", "has to be 0 to 255");
            var stamina = NotBelow("stamina");
            if (stamina > 1) throw part.Wrong("stamina", "has to be a share, 0 to 1");

            Blow blow = new(HorseBlow.Move, move, hitsAt, springs?.Near ?? (grabs is null ? part.Number("ahead") : 0), grabs?.Catches ?? Positive("radius"), NotBelow("again"), NotBelow("strength"), part.Word<HitReaction>("reaction"), (byte)push,
                own ? double.PositiveInfinity : NotBelow("speed"));
            all.Add(new(name, slot, blow, Positive("height"), stamina, Holding.Read(part.Find("holds")), Poisoning.Read(part.Find("poisons")), leap, Over("walk"), Over("run"), springs, Grabs: grabs) { Behind = Behind() });

            Move OnFoot(MountPart pose)
            {
                var other = pose.Text("stand_in", null);
                return other is not null && !mount["made"]["seconds"].Has(pose.Text("clip")) ? clips.Of(pose, "stand_in") : clips.Of(pose, "clip");
            }

            Blow? Behind()
            {
                if (part.Find("behind") is not { } back) return null;
                if (leap is not null || own) throw part.Wrong("behind", "needs a ground blow on a key");
                var clip = OnFoot(back);
                var at = back.Number("hits_at");
                if (at < 0 || at > clip.Seconds) throw back.Wrong("hits_at", "has to be within the clip");
                var ahead = back.Number("ahead");
                if (ahead >= 0) throw back.Wrong("ahead", "has to be behind");
                return blow with { Move = clip, HitAt = at, Ahead = ahead };
            }

            // The same out of a gait: another clip, that hits at another moment and perhaps at another place.
            Blow? Over(string gait)
            {
                if (part.Find("over")?.Find(gait) is not { } way) return null;
                if (leap is not null) throw way.Wrong("clip", "is for a move on a key; this one comes with the leap");
                var over = clips.Over(way, "clip");
                var at = way.Number("hits_at");
                return at >= 0 && at <= over.Seconds ? blow with { Move = over, HitAt = at, Ahead = way.Number("ahead", blow.Ahead), TopSpeed = double.PositiveInfinity }
                    : throw way.Wrong("hits_at", $"has to be 0 to the move's end at {over.Seconds} s");
            }
            double Positive(string number) => part.Number(number) is > 0 and var value ? value : throw part.Wrong(number, "has to be more than 0");
            double NotBelow(string number) => part.Number(number) is >= 0 and var value ? value : throw part.Wrong(number, "can't be below 0");
        }
        return all;
    }
}

/// <summary>How a move grows with the leap it comes down from: done on whoever is there as the animal lands, and the harder the farther it fell.</summary>
/// <param name="PerMetre">The share of its strength that each metre fallen adds.</param>
/// <param name="Most">At most so many times its strength.</param>
internal sealed record LeapBlow(double PerMetre, double Most)
{
    internal double Times(double metres) => Math.Min(Most, 1 + PerMetre * Math.Max(0, metres));

    internal static LeapBlow Read(MountPart part)
    {
        var (perMetre, most) = (part.Number("per_metre"), part.Number("most"));
        if (perMetre < 0) throw part.Wrong("per_metre", "can't be below 0");
        return most >= 1 ? new(perMetre, most) : throw part.Wrong("most", "has to be 1 or more");
    }
}

/// <summary>What a move holds fast (<see cref="Ails"/>). Bosses and the mod's dragons never are.</summary>
/// <param name="Seconds">How long.</param>
/// <param name="Again">The same enemy isn't held again for so long, from the start of this hold, whoever tries.</param>
internal sealed record Holding(double Seconds, double Again)
{
    internal static Holding? Read(MountPart? part)
    {
        if (part is null) return null;
        var seconds = part.Number("seconds");
        if (!(seconds > 0 && seconds <= Ails.LongestHold)) throw part.Wrong("seconds", $"has to be more than 0 and at most {Ails.LongestHold}");
        var again = part.Number("again");
        return again >= seconds ? new(seconds, again) : throw part.Wrong("again", "has to be at least as long as the hold");
    }
}

/// <summary>The poison of a move: harm each second after the hit.</summary>
/// <param name="Seconds">How long, whole.</param>
/// <param name="Strength">All of it together, as a share of <see cref="Balance.Strike"/>.</param>
internal sealed record Poisoning(int Seconds, double Strength)
{
    internal static Poisoning? Read(MountPart? part)
    {
        if (part is null) return null;
        var seconds = part.Whole("seconds");
        if (seconds < 1 || seconds > Ails.LongestPoison) throw part.Wrong("seconds", $"has to be 1 to {Ails.LongestPoison}");
        var strength = part.Number("strength");
        return strength > 0 ? new(seconds, strength) : throw part.Wrong("strength", "has to be more than 0");
    }
}

/// <summary>When each of one animal's moves is there again. It outlives the rides: getting off and on again would end every wait.</summary>
/// <param name="now">Seconds that only go up.</param>
internal sealed class MoveWaits(Func<double> now)
{
    private readonly Dictionary<KeyMove, double> _ready = new(ReferenceEqualityComparer.Instance);

    internal double Left(KeyMove move) => Math.Max(0, _ready.GetValueOrDefault(move) - now());
    internal void Starts(KeyMove move) => _ready[move] = now() + move.Blow.Cooldown;
    /// <summary>It came to nothing: it waits at most so many seconds more.</summary>
    internal void Shortens(KeyMove move, double seconds) => _ready[move] = Math.Min(_ready.GetValueOrDefault(move), now() + seconds);
    /// <summary>It never began.</summary>
    internal void Forgets(KeyMove move) => _ready.Remove(move);
}
