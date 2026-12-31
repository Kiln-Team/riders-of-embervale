// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

// One with wings (SkyLife): its day in the air, and what becomes of it when somebody has won it up there.
internal sealed partial class WildHerds
{
    /// <summary>Everybody who is up, as one that flies sees them; null as long as nobody has been looked at: it doesn't take off in front of somebody it hasn't seen.</summary>
    private List<SkySeen>? _seen;

    /// <summary>One step of its day. True: it is in the air, or about to be, and nobody walks it.</summary>
    private bool Soars(LiveHerd herd, HerdHorse horse, double seconds)
    {
        if (horse.Life.Soars is null) return false;
        if (_seen is not { } people || host.TransformOf(horse.Body) is not { } body) return horse.Aloft;
        if ((horse.Sky ??= DayOf(herd, horse)) is not { } day) return false;
        var was = day.Aloft;
        var flies = day.Step(seconds, body, new(people, horse.Busy || horse.Eats, horse.Mind.Mood == WildMood.Running ? horse.Mind.Scare : null));
        if (day.Fled(out var to)) SaysWhere(herd, horse, to);
        if (day.Aloft)
        {
            if (horse.Meal is { } meal) Shown(horse, meal, "it flew up before it ate");
            horse.Meal?.Ends();
            horse.Meal = null;
            if (horse.Mind.Mood != WildMood.Held) horse.Mind.Hold(true);
            Calls(horse, day, seconds);
        }
        else if (was)
        {
            // From here on it lives as any other of a herd, wherever that is.
            herd.Mind.Settles(Flat.Of(body.Position));
            horse.Mind.Hold(false);
            horse.Begins();
            if (day.Flight.LandedAt > 0) horse.Walk.Leaves(day.Flight.LandedAt);
        }
        else if (flies) horse.Walk.Waits();
        return flies;
    }

    private SkyDay? DayOf(LiveHerd herd, HerdHorse horse)
    {
        if (host.Wings(horse.Body) is not { } wings) return null;
        HushFalls();
        return new SkyDay(wings, saddle, BodyOf(horse), horse.Life.Soars!, herd.Home, horse.At, new WildDice(horse.Mind.Dice.Next()), LooksDown, host.ClearAbove,
            at => Wet(at, horse.Life) ? Probe.No : MayStand(horse.Life, at) is var may && may != Probe.Yes ? may : SkyRide.Firm(saddle, at), says => host.Info($"The wild {horse.Mount.Key} {horse.Body} {says}."));
    }

    private static HorseBody BodyOf(HerdHorse horse) => new(horse.Body, CharacterKey.None, default, horse.Deal.Coat, horse.Deal.Gifts, WasWild: horse.Life.Soars is not null);

    private Probe LooksDown(Flat at, double from, out double y)
    {
        var (found, ground) = host.FromAbove(new(at.X, from, at.Z), SkyNumbers.LooksDown);
        y = ground.Y;
        return found;
    }

    /// <summary>It comes down in nobody's yard, and not into the shroud.</summary>
    private Probe MayStand(WildLife life, WorldPosition at) => host.Taken(Flat.Of(at), life) ? Probe.No : host.Shroud(at) switch { Probe.Yes => Probe.No, Probe.Later => Probe.Later, _ => Probe.Yes };

    /// <summary>It lets itself be heard while it circles over somebody.</summary>
    private void Calls(HerdHorse horse, SkyDay day, double seconds)
    {
        if (!day.Circles || (horse.CallsIn -= seconds) > 0) return;
        horse.CallsIn = horse.Mind.Dice.Between(SkyNumbers.CallsEvery.Least, SkyNumbers.CallsEvery.Most);
        if (Nearest(Flat.Of(horse.At)) <= SkyNumbers.CallsWithin) Says(horse, Call.Answers);
    }

    /// <summary>Whoever has frightened it reads once where it has gone.</summary>
    private void SaysWhere(LiveHerd herd, HerdHorse horse, WorldPosition? to)
    {
        // One that was set free is off for good.
        if (herd is { Freed: true, Visits: false } || _visitors.Count == 0) return;
        var who = _visitors.MinBy(v => Flat.Of(v.At).To(horse.Mind.Scare));
        if (Flat.Of(who.At).To(horse.Mind.Scare) > SkyNumbers.TellsWithin) return;
        host.Tell(who.Entity, (to is { } there
            ? StableReply.No("wild/flew-off", (int)Math.Max(10, Math.Round(Flat.Of(who.At).To(Flat.Of(there)) / 10) * 10), new TextKey(TrapWords.Compass(there, who.At)))
            : StableReply.No("wild/flew-up")).On(horse.Mount));
    }

    // ------------------------------------------------------------------------------------------------- somebody on its back

    /// <summary>It is in the stable of whoever has won it from the very step in which it gives up: between that and their feet on the ground can lie an hour, a storm or the server's end.</summary>
    private void Wins(LiveHerd herd, HerdHorse horse, WildRide ride)
    {
        if (horse.Kept is not null || ride is not { Over: false, End: WildRideEnd.Won, Run: SkyRide { Up: true } sky } || saddle.PlayerCharacterOf(ride.Player) != ride.Character) return;
        if (host.Wins(ride.Player, Won(horse)) is not { } id) return;
        (horse.Kept, sky.IsKept) = (id, true);
        if (!herd.Freed) host.Book?.Lose(herd.Plan, horse.Deal);
        host.Info($"{ride.Player} has won the wild {horse.Mount.Key} {horse.Body} ({horse.Deal.Coat}, {horse.Deal.Rarity}) in the air: it is in their stable as {id}, and flies on with them.");
        host.Tell(ride.Player, StableReply.Done("wild/yours-up-there").On(horse.Mount));
    }

    private WildHorse Won(HerdHorse horse) => new(horse.Body, horse.Deal.Coat, horse.Deal.Gifts, horse.At, horse.Yaw, host.ShareOf(horse.Body), static () => { }, Kept: horse.Kept ?? Guid.Empty);

    /// <summary>This player flies one that is theirs already, and has yet to come down with it: until then nothing else can be asked of it.</summary>
    internal bool HasUpThere(EntityId player) => RiddenBy(player) is { Kept: not null };

    /// <summary>What they see of the one they fly or have just come down with: what it looks like, how much of its health it has, and its breath.</summary>
    internal (string Coat, double Share, HorseWind Wind)? FlownBy(EntityId player) =>
        RiddenBy(player) is { Body.IsNone: false, Ride.Run: SkyRide { WasTheirs: true } sky } horse ? (horse.Deal.Coat, host.ShareOf(horse.Body), sky.Wind) : null;

    /// <summary>Between winning at the nest and leaving the bare seat, this is still the flight that holds the ledge.</summary>
    internal Flight? WonFlight(EntityId player) =>
        RiddenBy(player) is { Body.IsNone: false, Ride.Run: SkyRide { WasTheirs: true, Nest: not null } sky } ? sky.Flight : null;

    /// <summary>The ride is over. True: nobody has brought it down, and it is still up there. It flies on by itself then, unless it is somebody's.</summary>
    private bool IsLeftUpThere(LiveHerd herd, HerdHorse horse, WildRide ride)
    {
        if (ride.Run is not SkyRide sky) return false;
        if (sky.Left is not { } way)
        {
            herd.Mind.Settles(Flat.Of(horse.At));
            return false;
        }
        if (horse.Kept is null) (horse.Sky = DayOf(herd, horse))?.Drifts(way.Heading, way.Speed);
        return true;
    }

    /// <summary>Theirs, but they got off it in the air, or were lost there: its body goes, as that of any other of theirs does, and it comes to them once they stand somewhere.</summary>
    private async Task ComesLater(LiveHerd herd, HerdHorse horse, EntityId player, uint winner, CharacterKey character)
    {
        var won = Won(horse) with { IsAloft = true };
        host.Info($"The {horse.Mount.Key} {horse.Body} of {player} was left in the air: it is out of the world and comes to them once they stand.");
        // Whatever goes wrong with that: it is theirs, and comes to them.
        Goes(herd, horse);
        if (Winner(player, winner, character) is not { } who) return;
        var taken = await host.Take(who.Entity, won);
        if (!taken.Reply.Ok) host.Info($"It doesn't come to {who.Entity} by itself ({taken.Reply.Key}).");
    }
}
