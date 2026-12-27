// SPDX-License-Identifier: MIT
namespace WarHorse;

internal sealed partial class WildHerds
{
    /// <summary>One whose game is over, and that waits for somebody to feed it, looks for its way over cliffs meanwhile (<see cref="CliffSearch"/>): a few questions in each step.</summary>
    private void LooksForCliffs(HerdHorse horse, double seconds)
    {
        if (horse is not { Ride: null, Taken: false, WonBy: 0, Mind.Tires: true, Body.IsNone: false } || Cliffs(horse) is not { Over: false } search) return;
        search.Step(host, seconds);
        if (search.Over) TellsOfCliffs(horse, search);
    }

    private void TellsOfCliffs(HerdHorse horse, CliffSearch search) => saddle.Info($"The wild {horse.Mount.Key} {horse.Body} looked for a round over cliffs: {search.Told}.");

    /// <summary>Whoever got on is carried over the cliffs, if it has found some by now.</summary>
    private void RunsOverCliffs(HerdHorse horse)
    {
        if (horse.Ride?.Run is RunRide run && Cliffs(horse) is { } search)
        {
            if (!search.Over) TellsOfCliffs(horse, search);
            if (search.Found is { } round) run.Takes(round);
        }
        horse.Cliffs = null;
    }

    /// <summary>Its search from where it is now; null for one that goes over no cliffs.</summary>
    private static CliffSearch? Cliffs(HerdHorse horse)
    {
        if (horse.Life.Runs is not { Cliffs: { } cliffs } run) return null;
        if (horse.Cliffs is { } search && Flat.Of(search.From).To(Flat.Of(horse.At)) <= CliffNumbers.Moved) return search;
        return horse.Cliffs = new CliffSearch(run, cliffs, horse.Life, horse.At, horse.Yaw);
    }
}
