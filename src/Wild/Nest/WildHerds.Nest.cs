// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class LiveWild
{
    public WallSense NestWall() => new();
}

internal sealed partial class WildHerds
{
    partial void NestGuide(HerdHorse seen, uint who, ref WildGuide? guide)
    {
        if (seen.Ride is { Bucks: true, Run: SkyRide { Nest: { } ride } } && (who == 0 || seen.Play?.Keeps == who)) guide = ride.Guide;
    }

    // A random place in the meadow could be over the drop. Start exactly in the hollow.
    private void OnLedge(LiveHerd herd, HerdHorse horse)
    {
        if (Nearest(Flat.Of(herd.Home)) < herd.Life.Needs) return;
        var search = herd.Nest ??= new(herd.Home, herd.Life, atHome: true);
        var left = WildNumbers.LooksPerStep;
        if (search.Found is null && search.Step(host, ref left) == Probe.Later) return;
        if (search.Found is { } place)
        {
            _ = Make(herd, horse, place.Home, place.Out);
            return;
        }
        if (!herd.Freed) host.Book?.GiveUp(herd.Plan.Square);
        Goes(herd, horse);
    }

    private bool NestFlies(LiveHerd herd, HerdHorse horse, NestMind nest, double seconds)
    {
        if (herd.Nest?.Found is not { } place) return false;
        nest.AtHome(place, saddle.Rules.RisingAir, horse.Body);
        nest.Shows(_visitors);
        if (!nest.Circles) return false;
        // A visitor can give the meat before the herd has even had its first look around.
        horse.Sky ??= DayOf(herd, horse);
        if (!Soars(herd, horse, seconds))
        {
            if (horse.Mind.Mood != WildMood.Held) horse.Mind.Hold(true);
            return false;
        }
        nest.Flying();
        Offers(horse);
        return true;
    }

    // /horse herd also needs a real lip: the best one around the player.
    private void VisitNest(Asked asked, double seconds)
    {
        if ((asked.Waited += seconds) >= WildNumbers.VisitWaits)
        {
            Ends(asked, null);
            return;
        }
        // Somebody waits for it, as with /horse find.
        var left = seconds <= WildNumbers.LongestStep ? WildNumbers.LooksWhileAsked : WildNumbers.LooksPerStep;
        if (asked.Nest is null)
        {
            var (found, top, _) = host.Top(Flat.Of(asked.From), asked.From.Y + WildNumbers.ShoreOver, WildNumbers.ShoreDown, asked.Life);
            left--;
            if (found == Probe.Yes) asked.Nest = new(top, asked.Life, visit: true);
            else if (found == Probe.No) Ends(asked, null);
            if (found != Probe.Yes) return;
        }
        while (left > 0)
        {
            if (asked.Nest!.Found is null && asked.Nest.Step(host, ref left) is var answer && answer != Probe.Yes)
            {
                if (answer == Probe.No) Ends(asked, null);
                return;
            }
            if (asked.Nest.Found is { } place && Flat.Of(place.Home).To(Flat.Of(asked.From)) >= asked.Life.Needs)
            {
                var shroud = host.Shroud(place.Home);
                if (shroud == Probe.No) Ends(asked, place.Home);
                if (shroud != Probe.Yes) return;
            }
            asked.Nest.Another();
        }
    }
}
