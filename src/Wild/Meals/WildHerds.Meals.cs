// SPDX-License-Identifier: MIT
namespace WarHorse;

// Those who feed an animal in the middle of its game (Feeding).
internal sealed partial class WildHerds
{
    private readonly List<(HerdHorse Horse, Feeding Meal)> _meals = [];

    /// <summary>They give it something out of their bag. Whoever is at that with this one already goes on with it.</summary>
    private Feeding Gives(HerdHorse horse, in WildVisitor who, MealLife how)
    {
        foreach (var (one, now) in _meals)
            if ((now.Player == who.Entity || now.From == who.Id) && now.Is != Fed.Over)
            {
                if (one == horse && now.Player == who.Entity && now.From == who.Id && !now.Gave) return now;
                now.Ends();
            }
        var meal = new Feeding(host, saddle, who, horse.Mount, horse.Life, how);
        _meals.Add((horse, meal));
        _ = meal.Asks();
        return meal;
    }

    private void Serve(double seconds)
    {
        for (var i = _meals.Count - 1; i >= 0; i--)
        {
            var (horse, meal) = _meals[i];
            // Once it has the food, what becomes of it doesn't matter to them: they stand up as they would.
            WildVisitor? there = null;
            if (meal.Gave || horse.Plays && Find(horse.Body) == horse)
                foreach (var who in Now())
                    if (who.Entity == meal.Player && who.Id == meal.From && who is { Up: true, Away: false }) there = who;
            if (Surely(meal.Player, () => meal.Step(seconds, there))) continue;
            _meals.RemoveAt(i);
            // Twice is fine.
            Surely(meal.Player, () => { meal.Ends(); return false; });
        }
    }

    private void NobodyFeeds()
    {
        foreach (var (_, meal) in _meals) meal.Ends();
        _meals.Clear();
    }
}
