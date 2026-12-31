// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>What of a mark a player got (<see cref="IWildHost.Marks"/>).</summary>
internal enum Marked { Nowhere, Compass, Map }

// Where the nearest wild one of an animal lives, for an admin who asks (/horse find). A question has no search of its own: it puts squares among
// the herds' searches, and the book says of them what it says of any square. So the home it names is the one they will have there.
internal sealed partial class WildHerds
{
    private sealed class Finding(EntityId player, WorldPosition from, Mount kind)
    {
        internal EntityId Player { get; } = player;
        internal Mount Kind { get; } = kind;
        internal WildLife Life => Kind.Wild!;
        /// <summary>Where they asked: the nearest is the nearest to there.</summary>
        internal WorldPosition From { get; } = from;
        internal TaskCompletionSource<IReadOnlyList<StableReply>> Answer { get; } = new();
        /// <summary>The squares nobody has looked through yet that can have one, by the least that it can be away.</summary>
        internal Queue<(HerdSquare Square, double Least)> Unseen { get; set; } = [];
        /// <summary>Those that are looked through for it now.</summary>
        internal List<(HerdSquare Square, double Least)> Looks { get; } = [];
        /// <summary>The nearest home where one is now.</summary>
        internal (WorldPosition At, double Far)? Best;
        /// <summary>The one they were told of at once, while a nearer one was still looked for.</summary>
        internal WorldPosition? Named;
        /// <summary>Homes whose animal is gone: in so many days the first of them is back. 0: none is.</summary>
        internal int Back;
        /// <summary>The least that a square is away whose ground didn't come: it was left out.</summary>
        internal double Gap = double.MaxValue;
        internal double Away;

        /// <summary>No square that is left can have a nearer one than the nearest there is.</summary>
        internal bool Done => (Best is not { } best ? Looks.Count == 0 && Unseen.Count == 0
            : !Looks.Exists(look => look.Least < best.Far) && !(Unseen.TryPeek(out var next) && next.Least < best.Far));
    }

    private readonly Dictionary<EntityId, Finding> _finds = [];
    /// <summary>Who has a mark of ours, where, and for how long yet.</summary>
    private readonly Dictionary<EntityId, (Flat At, double Left, double Away)> _marks = [];

    /// <summary>What a player reads of this animal. The horse's coats are colors; every other animal is called as its first coat is.</summary>
    private static TextKey NameOf(Mount kind) => new(kind == Mounts.Default ? "admin/find-horse" : kind.Coats[0].CoatKey);

    /// <summary>
    /// Where the nearest wild one of this animal lives, in lines for the player. <paramref name="Now"/> is for at once, and only says something where squares
    /// that nobody has seen have to be looked through first, which takes a while: that they are, or the nearest home that is known already, with their mark
    /// there, and that a nearer one is looked for. <paramref name="Then"/> comes with a later step.
    /// </summary>
    internal (IReadOnlyList<StableReply> Now, Task<IReadOnlyList<StableReply>> Then) Seek(EntityId player, WorldPosition from, Mount kind)
    {
        static (IReadOnlyList<StableReply>, Task<IReadOnlyList<StableReply>>) Says(string key) => ([], Task.FromResult<IReadOnlyList<StableReply>>([StableReply.No(key)]));
        if (host.Book is not { } book || kind.Wild is not { } life) return Says("horse/not-ready");
        if (_finds.ContainsKey(player)) return Says("admin/find-busy");
        if (!MayPlay(life)) return Says("admin/herd-none");

        var finding = new Finding(player, from, kind);
        _finds.Add(player, finding);
        try
        {
            var chance = ChanceOf(life);
            List<(HerdSquare Square, double Least)> unseen = [];
            var across = (int)Math.Ceiling(WildNumbers.MapAcross / WildNumbers.Square);
            for (var x = 0; x < across; x++)
                for (var z = 0; z < across; z++)
                {
                    var plan = HerdPlan.Of(book.World, new HerdSquare(x, z, life.Map));
                    if (plan.Luck >= chance || Knows(book, finding, plan, chance)) continue;
                    if (Least(Flat.Of(from), plan, chance) is { } least) unseen.Add((plan.Square, least));
                }
            finding.Unseen = new(unseen.OrderBy(one => one.Least));
            if (finding.Done) return ([], finding.Answer.Task);
            if (finding.Best is not { } known) return ([StableReply.Done("admin/find-looking", NameOf(kind))], finding.Answer.Task);
            finding.Named = known.At;
            return ([.. Names(finding, known.At, soFar: true), StableReply.Done("admin/find-still")], finding.Answer.Task);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Fails(finding, e);
            return ([], finding.Answer.Task);
        }
    }

    /// <summary>They want no answer any more, and no mark.</summary>
    internal void Forgets(EntityId player)
    {
        if (_finds.TryGetValue(player, out var finding)) Ends(finding, []);
        Unmark(player);
    }

    /// <summary>What the book says of a square's home, for this question. False: the square still has to be looked through.</summary>
    private bool Knows(HerdBook book, Finding finding, HerdPlan plan, double chance)
    {
        if (book.Home(plan, chance) is not { } home) return book.LooksFrom(plan, chance) is null;
        // A base was built there since: whoever came would find the meadow given up (Come).
        if (host.Taken(Flat.Of(home), plan.Life))
        {
            book.GiveUp(plan.Square);
            return book.LooksFrom(plan, chance) is null;
        }
        if (BackIn(book, plan) is > 0 and var days) finding.Back = finding.Back == 0 ? days : Math.Min(finding.Back, days);
        else if (Flat.Of(finding.From).To(Flat.Of(home)) is var far && (finding.Best is not { } best || far < best.Far)) finding.Best = (home, far);
        return true;
    }

    /// <summary>Days until one is at this home again; 0: it is there now.</summary>
    private static int BackIn(HerdBook book, HerdPlan plan)
    {
        var days = book.Horses(plan, []).Count > 0 ? 0 : book.Find(plan.Square)!.Lost!.Min(lost => lost.Day + plan.Life.DaysUntilNext - book.Record.Day);
        return plan.Life.Plays is not null && book.IsAway(plan.Square) ? Math.Max(1, days) : days;
    }

    /// <summary>How near the home of a square nobody has looked through can be at the best. Null: it can have none, no spot of it is in a land they
    /// like so much. No ground is looked at for this.</summary>
    private double? Least(Flat from, HerdPlan plan, double chance)
    {
        double? least = null;
        foreach (var spot in plan.Spots())
            if (plan.Luck < chance * host.Likes(spot, plan.Life)) least = Math.Min(least ?? double.MaxValue, from.To(spot));
        // One that lives at the water goes from the spot to the nearest of it.
        const double goes = WildNumbers.ShoreSteps * WildNumbers.LookApart + WildNumbers.ShoreFar;
        if (least is { } high && plan.Life.Nests is { } nest) return Math.Max(0, high - nest.Search);
        return least is { } near && plan.Life.Waters is not null ? Math.Max(0, near - goes) : least;
    }

    private bool Wanted(HerdSquare square)
    {
        foreach (var finding in _finds.Values)
            if (finding.Looks.Exists(look => look.Square == square)) return true;
        return false;
    }

    private void Finds(HerdBook book, double seconds)
    {
        if (_finds.Count == 0) return;
        foreach (var finding in _finds.Values.ToArray())
        {
            try { Follows(book, finding, seconds); }
            catch (Exception e) when (e is not OutOfMemoryException) { Fails(finding, e); }
        }
    }

    private void Follows(HerdBook book, Finding finding, double seconds)
    {
        finding.Away = Visitor(finding.Player) is null ? finding.Away + seconds : 0;
        if (finding.Away > WildNumbers.AwayAtMost)
        {
            Ends(finding, []);
            return;
        }
        var chance = ChanceOf(finding.Life);
        for (var i = finding.Looks.Count - 1; i >= 0; i--)
        {
            var (square, least) = finding.Looks[i];
            if (_searches.TryGetValue(square, out var looking))
            {
                // The search has said why in Kiln's log.
                if (looking.Threw)
                {
                    Ends(finding, [StableReply.No("admin/find-failed")]);
                    return;
                }
                // Ground that doesn't come holds up the answer no longer than this.
                if (looking.InVain < WildNumbers.FindTries) continue;
                finding.Gap = Math.Min(finding.Gap, least);
            }
            else if (!Knows(book, finding, HerdPlan.Of(book.World, square), chance))
            {
                // Its spot was no good after all (Search gave it up): the next one of the square.
                LooksThrough(book, square, chance);
                continue;
            }
            finding.Looks.RemoveAt(i);
        }
        while (finding.Looks.Count < WildNumbers.FindsAtOnce && finding.Unseen.TryPeek(out var next) && (finding.Best is not { } best || next.Least < best.Far))
        {
            finding.Unseen.Dequeue();
            // Somebody may have been near it since.
            if (Knows(book, finding, HerdPlan.Of(book.World, next.Square), chance)) continue;
            LooksThrough(book, next.Square, chance);
            finding.Looks.Add(next);
        }
        if (finding.Done) Answers(finding);
    }

    /// <summary>The square is among the searches, as one that somebody came near.</summary>
    private void LooksThrough(HerdBook book, HerdSquare square, double chance)
    {
        var plan = HerdPlan.Of(book.World, square);
        if (book.LooksFrom(plan, chance) is { } from) _searches.TryAdd(square, new(new SpotSearch(plan, chance, from)));
    }

    private void Answers(Finding finding)
    {
        var name = NameOf(finding.Kind);
        List<StableReply> lines = [];
        // Their mark is where it was put then, or they have been there since.
        if (finding.Named is { } named && finding.Best?.At == named) lines.Add(StableReply.Done("admin/find-stays", name));
        else if (finding.Best is { } best) lines.AddRange(Names(finding, best.At, soFar: false));
        else
        {
            // What an earlier mark pointed at is not there now.
            Unmark(finding.Player);
            lines.Add(finding.Back switch
            {
                0 => StableReply.No("admin/find-nowhere", name),
                1 => StableReply.No("admin/find-back-tomorrow", name),
                var days => StableReply.No("admin/find-back", name, days),
            });
        }
        if (finding.Gap < (finding.Best?.Far ?? double.MaxValue)) lines.Add(StableReply.Done("admin/find-gaps"));
        Ends(finding, lines);
    }

    /// <summary>Where a home is, in lines for this player, and their mark moved to it.</summary>
    /// <param name="soFar">It is the nearest that is known, and a nearer one is still looked for.</param>
    private List<StableReply> Names(Finding finding, WorldPosition at, bool soFar)
    {
        var name = NameOf(finding.Kind);
        var from = soFar ? finding.From : Visitor(finding.Player)?.At ?? finding.From;
        var far = Flat.Of(from).To(Flat.Of(at));
        var way = new TextKey(TrapWords.Compass(at, from));
        // Each language writes its own mark between the kilometres and their tenths.
        var tenths = (int)Math.Round(far / 100);
        List<StableReply> lines =
        [
            far < 995 ? StableReply.Done(soFar ? "admin/find-known-near" : "admin/find-near", name, (int)Math.Round(far / 10) * 10, way)
                : StableReply.Done(soFar ? "admin/find-known-far" : "admin/find-far", name, tenths / 10, tenths % 10, way),
            StableReply.Done(LandLine(host.BiomeAt(Flat.Of(at))), (int)Math.Round(at.Y)),
        ];
        var marked = host.Marks(finding.Player, at, Texts.For(finding.Player, "admin/find-mark", Texts.For(finding.Player, name.Key)));
        if (marked == Marked.Nowhere) Unmark(finding.Player);
        else
        {
            _marks[finding.Player] = (Flat.Of(at), WildNumbers.MarkLasts, 0);
            lines.Add(StableReply.Done(marked == Marked.Map ? "admin/find-on-map" : "admin/find-on-compass"));
        }
        return lines;
    }

    private static string LandLine(Biome? land) => land switch
    {
        Biome.Grassland => "admin/find-springlands",
        Biome.Deepforest => "admin/find-revelwood",
        Biome.Steppes => "admin/find-highlands",
        Biome.Desert => "admin/find-kindlewastes",
        Biome.ColdHeights => "admin/find-summits",
        Biome.Wetland => "admin/find-veilwater",
        Biome.TallTrees => "admin/find-blackmire",
        Biome.AncientLand => "admin/find-cradle",
        _ => "admin/find-height",
    };

    private void Fails(Finding finding, Exception e)
    {
        host.Warn($"The nearest wild {finding.Kind.Key} couldn't be looked for: {e}");
        Ends(finding, [StableReply.No("admin/find-failed")]);
    }

    private void Ends(Finding finding, IReadOnlyList<StableReply> lines)
    {
        _finds.Remove(finding.Player);
        finding.Answer.TrySetResult(lines);
    }

    /// <summary>Once in a look about: a mark goes when they are there, when its time is up, and after them.</summary>
    private void Marks(double seconds)
    {
        foreach (var (player, mark) in _marks.ToArray())
        {
            var who = Visitor(player);
            var (left, away) = (mark.Left - seconds, who is null ? mark.Away + seconds : 0);
            if (left <= 0 || away > WildNumbers.AwayAtMost || who is { } there && Flat.Of(there.At).To(mark.At) <= WildNumbers.MarkNear) Unmark(player);
            else _marks[player] = (mark.At, left, away);
        }
    }

    private void Unmark(EntityId player)
    {
        if (_marks.Remove(player)) SaddleCoordinator.Quietly(() => host.Unmarks(player));
    }

    /// <summary>The world ends or the mod unloads: no question stays open, and no mark on anybody's map.</summary>
    private void ForgetsFinds()
    {
        foreach (var finding in _finds.Values.ToArray()) Ends(finding, []);
        foreach (var player in _marks.Keys.ToArray()) Unmark(player);
    }
}
