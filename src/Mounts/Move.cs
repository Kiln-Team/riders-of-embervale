// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>A clip that code starts on a body that stands, as an action of its own: the legs wait until it is over.</summary>
/// <param name="Clip">Its name in the animal's graph.</param>
/// <param name="Seconds">How long it is shown.</param>
internal sealed record Move(string Clip, double Seconds)
{
    internal Guid State { get; } = BlockIds.Derive(SaddlePolicy.ModId, "state", Clip);
    /// <summary>Under this name Kiln plays it. Kiln knows one length for each name, so an animal whose clip is longer or shorter than that of one before it has a name of its own
    /// (<see cref="Mounts"/> sees to it, before anybody else has the animal).</summary>
    internal string Sequence { get; set; } = Clip;
    /// <summary>It lies over a gait: a state that goes on in the gait's own steps, with the move on top of it in layers. The body isn't told to play it, which would make it stand still; it shows this
    /// state in place of the gait's, and runs on.</summary>
    internal bool Over { get; init; }
}

/// <summary>The clips an animal is started on by code. What the rest of its file speaks of ends up in here, and nothing else.</summary>
internal sealed class Moves(MountPart mount)
{
    private readonly Dictionary<string, Move> _all = new(StringComparer.Ordinal);
    private readonly List<Move> _inOrder = [];

    internal IReadOnlyList<Move> All => _inOrder;

    /// <param name="rounds">How often a clip that goes round is shown.</param>
    internal Move Of(MountPart part, string name, int rounds = 1)
    {
        var clip = part.Text(name);
        return Find(clip, rounds) ?? throw part.Wrong(name, $"is {clip}, and made.seconds has no such clip");
    }

    /// <summary>One that lies over a gait. It isn't in <see cref="All"/>: nobody plays it.</summary>
    internal Move Over(MountPart part, string name)
    {
        var clip = part.Text(name);
        var seconds = mount["made"]["seconds"];
        return seconds.Has(clip) ? new Move(clip, seconds.Number(clip)) { Over = true } : throw part.Wrong(name, $"is {clip}, and made.seconds has no such clip");
    }

    /// <summary>The one of this name, if the animal has it.</summary>
    internal Move? Find(string clip, int rounds = 1)
    {
        if (_all.TryGetValue(clip, out var known)) return known;
        var seconds = mount["made"]["seconds"];
        if (!seconds.Has(clip)) return null;
        var move = _all[clip] = new Move(clip, seconds.Number(clip) * rounds);
        _inOrder.Add(move);
        return move;
    }
}

/// <summary>How an animal fights: what is right for all of them is in <see cref="Balance"/>.</summary>
internal sealed class Fights
{
    /// <summary>What it does to one in front of it, at the rider's dodge key and by itself; null: nothing.</summary>
    internal Blow? Front { get; }
    /// <summary>And to one behind it, with "back" held.</summary>
    internal Blow? Behind { get; }
    /// <summary>It runs somebody down; null: it doesn't.</summary>
    internal Trample? Trample { get; }

    internal Fights(MountPart mount, Moves moves)
    {
        if (mount.Find("fights") is not { } fights) return;
        Front = Read(fights.Find("front"), HorseBlow.Rear, moves);
        Behind = Read(fights.Find("behind"), HorseBlow.Kick, moves);
        if (fights.Find("trample") is { } trample)
            Trample = new(trample.Number("ahead"), trample.Number("radius"), trample.Number("again"), trample.Number("slow"), trample.Number("fast"), trample.Number("full_at"));
    }

    private static Blow? Read(MountPart? blow, HorseBlow kind, Moves moves)
    {
        if (blow is null) return null;
        var read = new Blow(kind, moves.Of(blow, "clip"), blow.Number("hits_at"), blow.Number("ahead"), blow.Number("radius"), blow.Number("again"), blow.Number("strength"),
            blow.Word<HitReaction>("reaction"), (byte)Math.Clamp(blow.Whole("push"), 0, byte.MaxValue), blow.Number("top_speed"));
        return read.HitAt <= read.Lasts ? read : throw blow.Wrong("hits_at", $"is after the clip's end at {read.Lasts} s");
    }
}

/// <summary>What runs into a running animal.</summary>
/// <param name="Ahead">The chest and forelegs, where it meets somebody: metres ahead of its middle.</param>
/// <param name="Radius">Metres around that point.</param>
/// <param name="Again">One enemy is hit once in this many seconds, however long it stays under the feet.</param>
/// <param name="Slow">The share of <see cref="Balance.Strike"/> at the slowest canter.</param>
/// <param name="Fast">And at full speed.</param>
/// <param name="FullAt">Metres per second that are full speed.</param>
internal sealed record Trample(double Ahead, double Radius, double Again, double Slow, double Fast, double FullAt);

/// <summary>What an animal does of itself while nothing is asked of it (<see cref="HorseManners"/>).</summary>
internal sealed class Habits
{
    /// <param name="Water">Metres of water in which it still does this; null: it makes no difference.</param>
    internal sealed record Idle(Move Move, double? Water);

    /// <summary>It gets up when it was helped up; null: it just stands there.</summary>
    internal Move? Rise { get; }
    /// <summary>It blows hard after a gallop; null: one doesn't see it. The clip goes round, and is shown twice.</summary>
    internal Move? Winded { get; }
    /// <summary>One of these now and then.</summary>
    internal IReadOnlyList<Idle> Idles { get; }

    internal Habits(MountPart mount, Moves moves)
    {
        (Rise, Winded) = (moves.Find(HorseClips.Rise), moves.Find(HorseClips.Winded, rounds: 2));
        Idles = mount.Has("idles") ? [.. mount.Each("idles").Select(idle => new Idle(moves.Of(idle, "clip"), idle.Has("water") ? idle.Number("water") : null))] : [];
    }
}
