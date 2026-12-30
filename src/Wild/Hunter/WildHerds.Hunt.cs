// SPDX-License-Identifier: MIT
using System.Globalization;
using Kiln;

namespace WarHorse;

/// <summary>A herd of one that hunts (<see cref="HunterLife"/>): its tracks. Its hunt, while it has a body, is its game (<see cref="HunterMind"/>).</summary>
internal sealed partial class Prowler
{
    /// <summary>Whom it comes for, and seconds until it looks again for a place to come into the world.</summary>
    internal uint Prey;
    internal double Waits;
    /// <summary>Looks so far for a place from which it can walk to them.</summary>
    internal int Tries;
    /// <summary>The place it has found, while the way from there is looked at.</summary>
    internal HunterComes? Comes;
    /// <summary>Something went wrong with its tracks: they stay away for as long as this herd is there.</summary>
    internal bool Lost;

    // The tracks: the line of this day (the ground under it: HunterGround.cs); the strides that show, and who was near then.
    internal int Day = -1;
    internal IReadOnlyList<Print> Line = [];
    /// <summary>Which way the line lies, once somebody has come near on that day.</summary>
    internal HunterWay? Way;
    internal double Looks;
    internal readonly Dictionary<int, (IDisposable Print, HashSet<uint> Saw)> Shown = [];
    /// <summary>Taken up as soon as the new ones lie over them.</summary>
    internal readonly List<IDisposable> Old = [];
    /// <summary>The log has what became of the line; and that somebody sees it.</summary>
    internal bool Told, Showed;

    /// <summary>Its tracks are taken up.</summary>
    internal void Wipes()
    {
        Lifts();
        foreach (var (print, _) in Shown.Values) SaddleCoordinator.Quietly(print.Dispose);
        Shown.Clear();
    }

    internal void Lifts()
    {
        foreach (var print in Old) SaddleCoordinator.Quietly(print.Dispose);
        Old.Clear();
    }
}

internal sealed partial class WildHerds
{
    /// <summary>Strides of one line that show at the most at once, for how many the ground is looked at in one step, and seconds between two looks at who sees them.</summary>
    private const int ShownMost = 60, LooksForPrints = 2;
    /// <summary>Questions to the ground in one step while it isn't known which way the line lies.</summary>
    private const int LooksForWay = 8;
    /// <summary>Seconds between two looks for a place from which it can walk to them; after all of those any place behind them does.</summary>
    private const double WalksEvery = 0.2;
    /// <summary>Steps after which a stride whose ground nobody can say anything about is left out, until it is asked about once more.</summary>
    private const int AsksForPrint = 90;
    private const double ShowsEvery = 0.5;
    /// <summary>One in so many strides has breath and glints over it, and the newest ones all have: more would be a cloud and not a track.</summary>
    private const int ColdEvery = 3, Newest = 3;

    private bool _saidNoPrints;

    // ------------------------------------------------------------------------------------------------------------- its hunt

    /// <summary>It has no body: who comes on foot to where its tracks end is hunted, and then it gets one, behind their back.</summary>
    private void Lurks(LiveHerd herd, HerdHorse horse, Prowler hunt, double seconds)
    {
        hunt.Waits -= seconds;
        if (_making || hunt.Line.Count == 0)
        {
            hunt.Comes = null;
            return;
        }
        var life = horse.Life.Hunts!;
        if (hunt.Comes is { } comes)
        {
            Field ground = new(this, host, horse);
            var found = comes.Step(ground);
            if (found == Probe.Later) return;
            hunt.Comes = null;
            // Meanwhile somebody may have turned round to it.
            if (found == Probe.Yes && Now().Any(who => who.Id == comes.Prey && who.Up && !who.Away) && HunterLeap.Unseen(life, comes.Place.At, Now(), ground)) Begins(comes.Prey, comes.Place);
            return;
        }
        if (hunt.Waits > 0) return;
        var (ends, least) = (hunt.Line[^1].At, life.BeginsWithin);
        WildVisitor? nearest = null;
        foreach (var who in Now())
            if (who.Up && !who.Away && Flat.Of(who.At).To(ends) is var far && far <= least)
                (nearest, least) = (who, far);
        if (nearest is not { } prey)
        {
            hunt.Tries = 0;
            return;
        }
        int? walks = hunt.Tries < 2 * HunterComes.Looks ? hunt.Tries++ : null;
        hunt.Waits = walks is null ? WildNumbers.LooksOutEvery : WalksEvery;
        var runs = _steps.TryGetValue(prey.Id, out var step) && step.Speed >= life.Flees;
        if (HunterLeap.Behind(life, horse.Life.Reaches, prey, runs, Now(), new Field(this, host, horse), ref horse.Mind.Dice, walks) is not { } place) return;
        if (walks is { } nth) hunt.Comes = new(life, prey, place, nth);
        else Begins(prey.Id, place);

        void Begins(uint whom, (WorldPosition At, double Yaw) from)
        {
            (hunt.Prey, hunt.Tries) = (whom, 0);
            _ = Make(herd, horse, from.At, from.Yaw);
        }
    }

    // ------------------------------------------------------------------------------------------------------- sitting by one

    /// <summary>One that sits eats sitting where the hand is just before it; else it gets up first, and <see cref="Sups"/> brings it there. One that stands sits down there.</summary>
    private static void EatsSitting(HerdHorse horse, Flat who)
    {
        if (!horse.Mind.Sits)
        {
            horse.Mind.Sits = true;
            horse.Mind.Eat(who, horse.Life.Hunts!.SitsDown);
            return;
        }
        var at = Flat.Of(horse.At);
        var reaches = Math.Abs(at.To(who) - horse.Life.ComesTo) <= WildNumbers.HandSlack && Math.Abs(Handling.Off(at.Toward(who) - WildNumbers.PastThem, horse.Yaw)) <= WildNumbers.HandTurns;
        horse.Mind.Do(WildMood.Held, 0, act: reaches ? horse.Life.Acts.EatHand : horse.Life.Hunts!.SitsUp);
    }

    /// <summary>Up, to the hand, down again, and it eats.</summary>
    private static void Sups(HerdHorse horse, HandMeal meal)
    {
        if (!horse.Mind.Sits || !horse.Mind.Done) return;
        var life = horse.Life.Hunts!;
        if (horse.Mind.Act == life.SitsUp) horse.Mind.Eat(meal.Stood, life.SitsDown);
        else if (horse.Mind.Act == life.SitsDown) horse.Mind.Do(WildMood.Held, 0, act: horse.Life.Acts.EatHand);
    }

    /// <summary>Sitting with whoever fed it, it purrs now and again.</summary>
    private void Purrs(HerdHorse horse, double seconds)
    {
        if (horse.Purrs <= 0 || horse.Meal is not null) return;
        if (!horse.Mind.Sits || horse.Mind.Act != horse.Life.Hunts!.Sitting)
        {
            horse.Purrs = 0;
            return;
        }
        if (Visitor(horse.Bond.Friend) is not { Up: true } friend || Flat.Of(friend.At).To(Flat.Of(horse.At)) > WildNumbers.NearnessWithin) return;
        if ((horse.Purrs -= seconds) > 0) return;
        horse.Purrs = horse.Life.Hunts.Purrs.Every;
        Says(horse, Call.Purrs);
    }

    // ------------------------------------------------------------------------------------------------------------ its tracks

    /// <summary>The ground under the line is looked at a few strides in each step, and those near somebody show.</summary>
    private void Trail(LiveHerd herd, Prowler hunt, int day, double seconds)
    {
        if (herd.Horses.Count == 0)
        {
            hunt.Wipes();
            return;
        }
        var life = herd.Life.Hunts!;
        if (hunt.Day != day)
        {
            if (hunt.Way?.Day != day) hunt.Way = new(life, herd.Life, herd.Home, herd.Plan.Seed, day);
            if (hunt.Way.Looks(host, LooksForWay, seconds) is not { } line) return;
            hunt.Takes(day, line, herd.Home.Y);
        }
        hunt.Walks(host, herd.Life, LooksForPrints, AsksForPrint, seconds);
        var tells = hunt.Whole && !hunt.Told;
        if (life.Prints is { } effect && ((hunt.Looks -= seconds) <= 0 || tells))
        {
            hunt.Looks = ShowsEvery;
            Shows(hunt, effect, life.Cold, life.SeenWithin);
        }
        // One line for each line of tracks, and one more when somebody comes near enough to see them: "there are no tracks" can be looked up.
        if (!tells && !(hunt.Told && !hunt.Showed && hunt.Shown.Count > 0)) return;
        var seen = hunt.Shown.Count == 0 ? "nobody is near enough to see them" : $"{hunt.Shown.Count} show to {hunt.Shown.Values.SelectMany(shown => shown.Saw).Distinct().Count()} player(s), the nearest {Nearest(hunt).ToString("0", CultureInfo.InvariantCulture)} m off";
        host.Info(tells ? $"Tracks of a wild {herd.Life.Map}{(herd.Visits ? ", asked for by a player" : "")}: {hunt.Says()}{(hunt.Way is { } way ? $"; {way.Says}" : "")}; {seen}." : $"Tracks of a wild {herd.Life.Map}: {seen}.");
        (hunt.Told, hunt.Showed) = (true, hunt.Shown.Count > 0);
    }

    /// <summary>Metres from a stride that shows to the nearest player.</summary>
    private double Nearest(Prowler hunt) => hunt.Shown.Keys.Min(index => Now().Min(who => who.At.DistanceTo(hunt.Ground[index]!.Value.At)));

    /// <summary>The strides somebody can see show, the nearest first. They are taken up when nobody is near.</summary>
    private void Shows(Prowler hunt, string effect, string? cold, double within)
    {
        hunt.Lifts();
        var visitors = Now();
        List<(int Index, double Far, HashSet<uint> Sees)> near = [];
        for (var i = 0; i < hunt.Ground.Count; i++)
        {
            if (hunt.Ground[i] is not { } stride) continue;
            var least = double.MaxValue;
            HashSet<uint>? sees = null;
            foreach (var who in visitors)
            {
                var far = who.At.DistanceTo(stride.At);
                if (far <= within) (sees ??= []).Add(who.Id);
                least = Math.Min(least, far);
            }
            if (sees is not null) near.Add((i, least, sees));
        }
        var show = near.OrderBy(n => n.Far).Take(ShownMost).ToDictionary(n => n.Index, n => n.Sees);
        foreach (var index in hunt.Shown.Keys.Where(k => !show.ContainsKey(k)).ToArray())
        {
            SaddleCoordinator.Quietly(hunt.Shown[index].Print.Dispose);
            hunt.Shown.Remove(index);
        }
        // An effect reaches only who is near it when it begins: for one who comes new to a stride, that stride begins again. The old one goes only after that, or the line would blink for whoever is there already.
        foreach (var (index, sees) in show)
        {
            if (hunt.Shown.TryGetValue(index, out var shown) && sees.IsSubsetOf(shown.Saw))
            {
                shown.Saw.IntersectWith(sees);
                continue;
            }
            var (at, turn, numbers) = hunt.Ground[index]!.Value;
            if (host.Lays(effect, at, turn, within, numbers) is not { } print)
            {
                if (!_saidNoPrints) host.Warn($"Tracks in the wild aren't shown here: the effect \"{effect}\" is missing, or nobody here has a Kiln that shows it yet.");
                _saidNoPrints = true;
                return;
            }
            if (shown.Print is not null) hunt.Old.Add(shown.Print);
            hunt.Shown[index] = (print, sees);
            if (cold is not null && (index < Newest || index % ColdEvery == 0) && host.Lays(cold, at, turn, within, numbers) is { } over) hunt.Shown[index] = (new Both(print, over), sees);
        }
    }

    private sealed class Both(IDisposable one, IDisposable other) : IDisposable
    {
        public void Dispose()
        {
            try { one.Dispose(); }
            finally { other.Dispose(); }
        }
    }
}
