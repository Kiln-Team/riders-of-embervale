// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What the prompts need of the running game.</summary>
internal interface IPromptHost
{
    bool Available => true;
    bool Exists(EntityId horse);
    /// <summary>An earlier prompt is still being taken off it.</summary>
    bool Leaves(EntityId horse);
    bool TryAdd(EntityId horse, string? text, Action<OfferAccepted> accept, OfferOptions options, out string? reason);
    void Remove(EntityId horse);
    EntityTransform? TransformOf(EntityId entity);
    void Tell(EntityId player, StableReply line);
    void Warn(string message);
}

/// <summary>A prompt that is on an animal now.</summary>
/// <param name="Key">What it is for (<see cref="Hand.PartOf"/>).</param>
/// <param name="Mount">Which animal it is; null: a small thing that only carries the prompt, as beside a dragon's neck.</param>
/// <param name="Reader">The only one who has it: a rule of the animal's own has named them. None: whoever is near enough (<see cref="Hand.Reaches"/>).</param>
/// <param name="Within">Of such a small thing: from how far off it somebody has it, along the ground.</param>
internal sealed record LitPrompt(Mount? Mount, string Key, EntityId Reader, double Within = 0)
{
    /// <summary>The animal is at its own game: that says who has it, and how much higher or lower they may stand. A crocodile lies below the bank.</summary>
    internal bool Plays { get; init; }
}

/// <summary>
/// The prompts on horses. Kiln takes one off over a step or two and refuses another in its place until then. Whoever puts one on right after taking one
/// off would be left without any, and so would the player in front of the horse: such a prompt waits here and comes as soon as there is room.
/// </summary>
internal sealed class Prompts(IPromptHost host)
{
    /// <summary>Two seconds. An old prompt is gone after a step or two.</summary>
    internal const int WaitsAtMost = 60;

    /// <summary>From how far a press counts, in metres between the two places. Kiln lights the prompt for whoever stands within it, also without a step
    /// (from 33.29 on it adds what the game takes off), and so for some who stand up to 2 m further out: <see cref="Near"/> looks at the distance.</summary>
    internal const double Reach = SaddlePolicy.BoardingRangeMetres;

    internal static readonly OfferOptions Options = new()
    {
        RangeMeters = SaddlePolicy.BoardingRangeMetres,
        Sequence = SaddlePolicy.QuickInteractSequence,
    };

    /// <summary>The same for an animal whose game goes on farther away. Kiln turns every press from beyond this down, and says nothing to anybody: a prompt somebody sees out there would do nothing.</summary>
    /// <param name="within">From how far it is offered, along the ground from place to place; a bit comes on top for a slope.</param>
    internal static byte RangeFor(double within) => within <= Reach ? SaddlePolicy.BoardingRangeMetres : (byte)Math.Min(Math.Ceiling(within + 0.25), byte.MaxValue);

    private sealed record Wanted(string? Text, Action<OfferAccepted> Accept, OfferOptions Options)
    {
        internal int Steps;
    }

    private readonly Dictionary<EntityId, Wanted> _waiting = [];
    private readonly Dictionary<EntityId, LitPrompt> _next = [], _lit = [];

    /// <summary>Whether the running game can put prompts on entities.</summary>
    internal bool Available => host.Available;

    /// <summary>Only prompts Kiln accepted. While a replacement waits the old offer number can still be on the body.</summary>
    internal IReadOnlyDictionary<EntityId, LitPrompt> Lit => _lit;

    /// <summary>Whose the next prompt on this body is, what it is for and for whom.</summary>
    internal void About(EntityId horse, Mount mount, string key, EntityId reader, bool plays = false) => _next[horse] = new(mount, key, reader) { Plays = plays };

    /// <summary>The words of an animal that has some of its own.</summary>
    private Mount? WordsOf(EntityId horse) => _lit.GetValueOrDefault(horse)?.Mount is { Words.Plain: false } mount ? mount : null;

    /// <param name="within">From how far it is offered; <see cref="Reach"/> at least.</param>
    internal bool TryAdd(EntityId horse, string? text, Action<OfferAccepted> accept, out string? reason, double within = Reach)
    {
        _waiting.Remove(horse);
        var options = Options with { RangeMeters = RangeFor(within) };
        accept = Near(accept, options.RangeMeters);
        if (!host.Leaves(horse))
        {
            if (!host.TryAdd(horse, text, accept, options, out reason)) return false;
            Added(horse);
            return true;
        }
        _waiting[horse] = new(text, accept, options);
        reason = null;
        return true;
    }

    /// <summary>Only from within its range. Whoever presses further out is told, so that a prompt they see never does nothing.</summary>
    private Action<OfferAccepted> Near(Action<OfferAccepted> accept, double reach) => pressed =>
    {
        if (host.TransformOf(pressed.Player) is { } player && host.TransformOf(pressed.Entity) is { } horse &&
            player.Position.DistanceTo(horse.Position) > reach) host.Tell(pressed.Player, StableReply.No("ride/closer").On(WordsOf(pressed.Entity)));
        else accept(pressed);
    };

    private void Added(EntityId horse)
    {
        _waiting.Remove(horse);
        if (_next.Remove(horse, out var prompt)) _lit[horse] = prompt;
    }

    internal void Remove(EntityId horse)
    {
        _next.Remove(horse);
        _waiting.Remove(horse);
        _lit.Remove(horse);
        host.Remove(horse);
    }

    internal void Step()
    {
        if (_waiting.Count == 0) return;
        foreach (var (horse, wanted) in _waiting.ToArray())
        {
            if (!host.Exists(horse))
            {
                _waiting.Remove(horse);
                _next.Remove(horse);
                _lit.Remove(horse);
                continue;
            }
            string? reason = "the earlier one doesn't go";
            if (!host.Leaves(horse) && (host.TryAdd(horse, wanted.Text, wanted.Accept, wanted.Options, out reason) ||
                wanted.Text is not null && host.TryAdd(horse, null, wanted.Accept, wanted.Options, out reason)))   // the game's own word rather than none
                Added(horse);
            else if (++wanted.Steps >= WaitsAtMost)
            {
                _waiting.Remove(horse);
                _next.Remove(horse);
                host.Warn($"No prompt on the horse {horse}: {reason}");
            }
        }
    }

    /// <summary>The world ends.</summary>
    internal void Forget()
    {
        _waiting.Clear();
        _next.Clear();
        _lit.Clear();
    }
}
