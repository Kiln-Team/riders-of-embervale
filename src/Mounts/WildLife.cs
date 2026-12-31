// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// How an animal lives where nobody owns it: where its herds stand, what frightens it, what it eats, how it is won, and the clips it passes its day with. What is right for all animals is in
/// <see cref="WildNumbers"/>. Metres are from the middle of its body.
/// </summary>
internal sealed class WildLife
{
    private readonly Dictionary<Biome, double> _likes = [];
    private readonly Dictionary<string, Biome[]> _coats = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> _often = new(StringComparer.Ordinal);
    private readonly WildNumbers.Kind[] _kinds;

    // ---- where
    /// <summary>What its herds are called in the book of the world, so that each animal has herds of its own; nothing for the horses, whose herds were there first.</summary>
    internal string Map { get; }
    /// <summary>How many live in a herd.</summary>
    internal (int Least, int Most) Herd { get; }
    /// <summary>How many herds there are for one of the horses, where it likes it as much.</summary>
    internal double Chance { get; }
    /// <summary>Of so many squares each way the same share has one everywhere: a rare animal then never lives twice in one corner of the map and nowhere else. 1: each square has its own luck.</summary>
    internal int Spread { get; }
    /// <summary>The kinds of the game's named places a herd keeps away from (<see cref="Place.Category"/>). Regions are no such place: a wide valley has a name too.</summary>
    internal IReadOnlySet<string> Avoids { get; }
    /// <summary>What one digs out of the ground its herds stand on: the game has several kinds of ground, grown over or not, that give the same earth.</summary>
    internal IReadOnlySet<uint> Ground { get; }

    /// <summary>What it is content with where there is no meadow; null: it wants one.</summary>
    internal MakesDo? MakesDo { get; }
    /// <summary>How often a square's spots are looked through: once more where it makes do.</summary>
    internal int SearchedTimes => MakesDo is null ? 1 : 2;

    /// <summary>It lives at the water; null: in a meadow.</summary>
    internal WildWaters? Waters { get; }
    /// <summary>It lives on the highest open ground there is; null: anywhere.</summary>
    internal Heights? Heights { get; }
    /// <summary>Spots a square is looked through for, besides those that are known to be good.</summary>
    internal int Spots => Heights?.Spots ?? WildNumbers.Spots;
    /// <summary>Added to every gift of the first of a herd, and of one that lives alone.</summary>
    internal double LeadBetter { get; }
    /// <summary>Game days until another one takes the place of one that was tamed or died.</summary>
    internal int DaysUntilNext { get; }

    // ---- its body among others
    /// <summary>Nobody stands in it.</summary>
    internal double Needs { get; }
    /// <summary>To just beyond its nose: no wall is so near where one comes into the world.</summary>
    internal double Reaches { get; }
    /// <summary>Two of them stand no nearer than this.</summary>
    internal double Apart { get; }
    /// <summary>It keeps so far off everybody it goes past, from middle to middle: at a walk, and when it runs.</summary>
    internal double Clear { get; }
    internal double ClearRunning { get; }
    /// <summary>With its nose in the grass: metres a second. The clip it goes with then is made for just this.</summary>
    internal double Browses { get; }
    /// <summary>Degrees per second it turns by when nothing frightens it.</summary>
    internal double Turns { get; }

    // ---- its nerves
    internal WildNerves Nerves { get; }
    /// <summary>So far a frightened herd runs.</summary>
    internal double FleeLeast { get; }
    internal double FleeMost { get; }

    // ---- how it is won
    /// <summary>What it eats, and what it is worth to it: 1 is a plain meal. The first that a player has is offered, so plain food goes before what players make other things of.</summary>
    internal IReadOnlyList<(uint Item, double Worth)> Food { get; }
    /// <summary>Where one that trusts stands from the one it trusts.</summary>
    internal double ComesTo { get; }
    /// <summary>The prompt comes a little before the hand reaches.</summary>
    internal double OffersWithin { get; }
    /// <summary>Beside its mouth, as it holds it while it is offered something: there that prompt is drawn. To its right, up and ahead of its feet, in metres of one as big as it is made.</summary>
    internal Vector3 OffersAt { get; }
    /// <summary>From how far one of its prompts is offered at most, those of its game among them.</summary>
    internal double PromptsWithin => Math.Max(OffersWithin, Plays?.OffersWithin ?? 0);
    /// <summary>It throws off whoever gets on, until it gives up. One that doesn't is won by trust alone.</summary>
    internal bool Bucks { get; }

    /// <summary>What it does for whoever has won it, before it goes with them; null: it goes at once.</summary>
    internal WildAct? Thanks { get; }

    /// <summary>The game of its own that it plays with whoever comes for it; null: it lives in a herd, is afraid, and is won with food.</summary>
    internal IPlayLife? Plays { get; set; }
    /// <summary>It hunts whoever comes for it.</summary>
    internal HunterLife? Hunts { get; }
    /// <summary>It steals from whoever comes to it, and hides.</summary>
    internal ThiefLife? Steals { get; }
    /// <summary>It fights whoever comes near.</summary>
    internal DuelLife? Duels { get; }
    /// <summary>It stabs at whoever is on its back until it gives up; null: it bucks, or runs with them.</summary>
    internal StabLife? Stabs { get; }
    /// <summary>It lies at the water and is won with meat laid down for it.</summary>
    internal BaitLife? Baits { get; }
    /// <summary>It lies asleep in the water like an island, is fed until it wakes, and then defended.</summary>
    internal IslandLife? Islands { get; }
    internal CoolLife? Cools { get; }
    internal NestLife? Nests { get; }
    /// <summary>Its own way of throwing whoever gets on; null: it bucks on its place, as a horse does.</summary>
    internal IThrowRow? Throws => (IThrowRow?)Runs ?? (IThrowRow?)Stabs ?? Soars;
    /// <summary>It runs with whoever is on its back until it gives up.</summary>
    internal RunLife? Runs { get; }
    /// <summary>It lives in the air as much as on the ground, and goes up with whoever is on its back until it gives up.</summary>
    internal SkyLife? Soars { get; }

    /// <summary>What it does by itself.</summary>
    internal WildActs Acts { get; }

    internal WildLife(MountPart mount, MountPart herds, Gaits gaits)
    {
        Map = herds.Text("map");
        if (Map.Contains(':') || Map.Contains(',')) throw herds.Wrong("map", "has to be a plain word");
        var size = herds.Two("size");
        Herd = size is ( >= 1 and <= WildNumbers.BodiesAtOnce, <= WildNumbers.BodiesAtOnce) && size.Item1 <= size.Item2 ? ((int)size.Item1, (int)size.Item2) : throw herds.Wrong("size", $"has to go from 1 to {WildNumbers.BodiesAtOnce} at most");
        Chance = herds.Number("chance");
        Spread = herds.Has("spread") ? herds.Whole("spread") : 1;
        if (Spread is < 1 or > 8) throw herds.Wrong("spread", "has to be 1 to 8");
        var likes = herds["likes"];
        foreach (var name in likes.Names.Where(likes.Has))
            _likes[Enum.TryParse(name, out Biome biome) && Enum.IsDefined(biome) ? biome : throw likes.Wrong(name, $"is no part of the world: {string.Join(", ", Enum.GetNames<Biome>())}")] = likes.Number(name);
        if (herds.Find("coats") is { } coats)
            foreach (var coat in coats.Names.Where(coats.Has))
                _coats[coat] = [.. coats.Words(coat).Select(name => Enum.TryParse(name, out Biome biome) && Enum.IsDefined(biome) ? biome : throw coats.Wrong(coat, $"names {name}, which is no part of the world"))];
        if (herds.Find("often") is { } often)
            foreach (var coat in often.Names.Where(often.Has))
                _often[coat] = often.Number(coat) is > 0 and var times ? times : throw often.Wrong(coat, "has to be more than 0");
        Avoids = herds.Words("avoids").ToHashSet(StringComparer.Ordinal);
        Ground = herds.Numbers("ground").Select(item => (uint)item).ToHashSet();
        MakesDo = herds.Find("makes_do") is { } makesDo ? new(makesDo) : null;
        Waters = herds.Find("waters") is { } waters ? new(waters, mount.Find("parts")?.Find("swims")?.Find("tar") is { } tar ? new(tar) : null) : null;
        if (Waters is not null && MakesDo is not null) throw herds.Wrong("makes_do", "can't go with waters: one that lives there has no meadow to do without");
        if (Waters is not null && Herd != (1, 1)) throw herds.Wrong("size", "has to be 1 to 1 for one that lives at the water: it is alone");
        Heights = herds.Find("heights") is { } heights ? Waters is null ? new(heights) : throw herds.Wrong("heights", "can't go with waters: those lie low") : null;
        (LeadBetter, DaysUntilNext) = (herds.Number("better", WildNumbers.LeadBetter), herds.Has("days_until_next") ? herds.Whole("days_until_next") : WildNumbers.DaysUntilNext);
        if (DaysUntilNext < 1) throw herds.Wrong("days_until_next", "has to be 1 at least");

        var room = herds["room"];
        (Needs, Reaches, Apart, Clear, ClearRunning) = (room.Number("needs"), room.Number("reaches"), room.Number("apart"), room.Number("clear"), room.Number("clear_running"));
        (Browses, Turns) = (herds.Number("browses"), herds.Number("turns"));
        Nerves = new(herds["nerves"]);
        (FleeLeast, FleeMost) = herds.Two("flees");

        var tamed = herds["tamed"];
        Food = [.. tamed.Rows("food", 2).Select(row => ((uint)row[0], row[1]))];
        if (Food.Count == 0) throw tamed.Wrong("food", "is empty");
        (ComesTo, OffersWithin, OffersAt) = (tamed.Number("comes_to"), tamed.Number("offers_within"), tamed.Place("offers_at"));
        const int kinds = 5;
        var (meals, nervous) = (tamed.Numbers("meals", kinds), tamed.Numbers("nervous", kinds));
        var bucks = herds.Find("bucks");
        Bucks = bucks is not null;
        double[] Bucking(string name) => bucks?.Numbers(name, kinds) ?? new double[kinds];
        var (throws, answer, costs, gives, calms) = (Bucking("throws"), Bucking("answer"), Bucking("costs"), Bucking("gives"), Bucking("calms"));
        var pauses = bucks?.Rows("pauses", 2) ?? [.. Enumerable.Repeat(new double[2], kinds)];
        if (pauses.Length != kinds) throw bucks!.Wrong("pauses", $"has to have {kinds} rows");
        _kinds = [.. Enumerable.Range(0, kinds).Select(i => new WildNumbers.Kind((int)meals[i], nervous[i], (int)throws[i], answer[i], pauses[i][0], pauses[i][1], costs[i], gives[i], calms[i], i))];
        Acts = new(herds["acts"], mount["made"]["seconds"]);
        Thanks = tamed.Has("thanks") ? WildAct.Read(tamed.Text("thanks"), mount["made"]["seconds"]) : null;
        Hunts = herds.Find("hunts") is { } hunts ? new(hunts, mount) : null;
        Steals = herds.Find("steals") is { } steals ? new(steals, mount["made"]["seconds"]) : null;
        Baits = herds.Find("baits") is { } baits ? new(baits, mount["made"]["seconds"]) : null;
        Duels = herds.Find("duels") is { } duels ? new(duels, mount["made"]["seconds"]) : null;
        Islands = herds.Find("islands") is { } islands ? new(islands, mount["made"]["seconds"]) : null;
        Cools = herds.Find("cools") is { } cools ? new(cools, mount) : null;
        Nests = herds.Find("nests") is { } nests ? new(nests, mount) : null;
        IPlayLife[] games = [.. new IPlayLife?[] { Hunts, Steals, Baits, Duels, Islands, Cools, Nests }.OfType<IPlayLife>()];
        if (games.Length > 1) throw herds.Wrong("hunts", "steals, baits, duels, islands, cools and nests are games, and an animal plays one");
        Plays = games.FirstOrDefault();
        if (Plays is not null && Herd != (1, 1)) throw herds.Wrong("size", "has to be 1 to 1 for one that has a game of its own: it is alone");
        Stabs = herds.Find("stabs") is { } stabs ? new(stabs, mount["made"]["seconds"]) : null;
        Runs = herds.Find("runs") is { } runs ? new(runs, mount["made"]["seconds"], gaits.StrideOf(HorseGait.Gallop)) : null;
        if (Runs is not null && !Bucks) throw herds.Wrong("runs", "needs bucks: how hard it is to stay on stands there");
        if (Stabs is not null && (!Bucks || Runs is not null)) throw herds.Wrong("stabs", "needs bucks, for how hard it is to stay on stands there, and it can't run meanwhile");
        Soars = herds.Find("soars") is { } soars ? new(soars, kinds) : null;
        if (Soars is not null && (!Bucks || Runs is not null || Stabs is not null)) throw herds.Wrong("soars", "needs bucks, for how hard it is to stay on stands there, and it neither runs nor stabs meanwhile");
        if (Soars is not null && !_kinds.All(Soars.Fits)) throw herds.Wrong("soars", "its doubles come too soon after each other for the time bucks gives to answer");
    }

    /// <summary>How much it likes a part of the world, 0 to 1.</summary>
    internal double Likes(Biome? biome) => biome is { } known ? _likes.GetValueOrDefault(known) : 0;
    /// <summary>How many times as often as another coat one turns up where several live: 1 for a coat without a number.</summary>
    internal IReadOnlyDictionary<string, double> Often => _often;
    /// <summary>Which of these coats are at home in a part of the world: each lives where its line says, and one without a line anywhere.</summary>
    internal IReadOnlyList<string> CoatsIn(Biome? biome, IReadOnlyList<string> coats)
    {
        if (_coats.Count == 0 || biome is not { } known) return coats;
        string[] here = [.. coats.Where(coat => !_coats.TryGetValue(coat, out var lives) || lives.Contains(known))];
        return here.Length > 0 ? here : coats;
    }

    /// <summary>What differs by how good one is.</summary>
    internal WildNumbers.Kind Of(HorseRarity rarity) => _kinds[Math.Clamp((int)rarity, 0, _kinds.Length - 1)];
    internal double WorthOf(uint item) => Food.FirstOrDefault(f => f.Item == item).Worth;
}
