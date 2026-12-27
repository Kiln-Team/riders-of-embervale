// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How a wild animal lives that lies at the water and is won with meat laid down for it (parts.herds.baits): it is alone, it gets up for whoever comes, warns them, snaps at who comes too near without meat, and slides back
/// into the water from a blow. It comes for meat that is laid down, and while it eats one may get on it. What it does when: <c>BaitMind</c>. Metres are from the middle of its body, seconds from the beginning of a part.
/// </summary>
internal sealed class BaitLife : IPlayLife
{
    /// <summary>Only its game wins it: no food out of a hand before that.</summary>
    public bool Eats => false;
    public double OffersWithin => Math.Max(From.Most, Side.Within);
    /// <summary>In its game we fly it, under the water.</summary>
    public bool Dives => true;
    public IEnumerable<string> Things => [Thing];

    public IWildPlay Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with) => new BaitMind(this, mind, walk, host);

    /// <summary>Metres from the middle of its body to the end of its snout, and how high that middle is.</summary>
    internal double Snout { get; }
    internal double Height { get; }
    /// <summary>Somebody this near: it gets up. It lies down again when nobody has been nearer than the first for so many seconds.</summary>
    internal double Notices { get; }
    internal (double Beyond, double After) Forgets { get; }

    // ---- the snap
    /// <summary>So near to the end of its snout.</summary>
    internal double Reach { get; }
    /// <summary>Seconds into the clip the jaws close.</summary>
    internal double Jaws { get; }
    /// <summary>The share of their full health it takes, and it never leaves them less than the second.</summary>
    internal double Harm { get; }
    internal double Leaves { get; }
    /// <summary>Seconds until it snaps again.</summary>
    internal double Pause { get; }

    // ---- back into the water
    /// <summary>Metres it slides back, from and until which seconds of the clip.</summary>
    internal double Back { get; }
    internal (double From, double Until) Slides { get; }
    /// <summary>Then it swims off: so many seconds at the most, and it is gone.</summary>
    internal double Swims { get; }
    /// <summary>With somebody on it.</summary>
    internal BaitRide Ride { get; }

    /// <summary>Metres it has slid back after so many seconds of that clip: slowly at both ends.</summary>
    internal double Slid(double seconds)
    {
        var share = Math.Clamp((seconds - Slides.From) / (Slides.Until - Slides.From), 0, 1);
        return Back * share * share * (3 - 2 * share);
    }

    // ---- the meat
    /// <summary>How near and how far from the middle of it somebody stands to lay meat down, and so many degrees off the way to the land at the most.</summary>
    internal (double Least, double Most) From { get; }
    internal double Landward { get; }
    /// <summary>Where the meat lies when it eats: to its right and ahead of its middle.</summary>
    internal (double Right, double Ahead) MeatAt { get; }
    /// <summary>Where it is laid: to their right and ahead of whoever lays it.</summary>
    internal (double Right, double Ahead) Laid { get; }
    /// <summary>It doesn't come before so many seconds of their clip, and then at so many metres a second.</summary>
    internal double Waits { get; }
    internal double Comes { get; }
    /// <summary>It never goes farther from where it lives.</summary>
    internal double Home { get; }
    /// <summary>How many rounds of its eating clip it has at it, by how good it is.</summary>
    internal IReadOnlyList<int> Rounds { get; }
    /// <summary>Who gets on stands so near to its middle, between these degrees off its nose.</summary>
    internal (double Within, double From, double To) Side { get; }
    /// <summary>How they lay it down.</summary>
    internal MealLife Meal { get; }
    /// <summary>What is heard as the meat comes down before whoever lays it.</summary>
    internal string Lands { get; }
    /// <summary>The thing that lies there then (a thing of ours, with the look of the game's own), and as it hangs in its mouth.</summary>
    internal string Thing { get; }
    public PlayHold Held { get; }
    /// <summary>Seconds into the taking at which its jaws are shut on it, into the end at which it is swallowed, and into the way into the water, with somebody on it, at which it drops it.</summary>
    internal double Shuts { get; }
    internal double Swallows { get; }
    internal double Drops { get; }

    // ---- what it shows
    internal WildAct Takes { get; }
    internal WildAct Chews { get; }
    internal WildAct Spits { get; }
    internal WildAct Lies { get; }
    internal WildAct LiesDown { get; }
    internal WildAct Rises { get; }
    internal WildAct Snaps { get; }
    internal WildAct Slips { get; }
    internal WildAct Away { get; }
    /// <summary>In tar it doesn't lie down: it hangs there with only its eyes out. Null for one that is at home in water alone.</summary>
    internal WildAct? Lurks { get; }

    internal BaitLife(MountPart part, MountPart seconds)
    {
        (Snout, Height, Notices, Forgets) = (part.Number("snout"), part.Number("height"), part.Number("notices"), part.Two("forgets"));
        if (!(Snout > 0 && Notices > 0 && Forgets.Beyond >= Notices)) throw part.Wrong("forgets", "has to be at least as far as notices");
        var snap = part["snap"];
        (Reach, Jaws) = (snap.Number("within"), snap.Number("at"));
        // More than that and it would reach whoever stands beside it.
        if (!(Reach > 0 && Reach < Snout)) throw snap.Wrong("within", "has to be less than snout");
        (Harm, Leaves, Pause) = (snap.Number("harm"), snap.Number("leaves"), snap.Number("pause"));
        if (!(Harm is >= 0 and < 1 && Leaves is > 0 and < 1)) throw snap.Wrong("harm", "and leaves have to be shares of their health: it never kills");
        var slides = part["slides"];
        (Back, Slides, Swims) = (slides.Number("back"), slides.Two("moves"), slides.Number("swims"));

        var meat = part["meat"];
        (From, Landward, MeatAt, Laid) = (meat.Two("within"), meat.Number("landward"), meat.Two("lies"), meat.Two("laid"));
        (Waits, Comes, Home) = (meat.Number("waits"), meat.Number("speed"), meat.Number("home"));
        Rounds = [.. meat.Numbers("rounds", 5).Select(rounds => (int)rounds)];
        var side = meat.Numbers("side", 3);
        Side = (side[0], side[1], side[2]);
        if (!(From.Least > 0 && From.Most > From.Least && Comes > 0 && Home > 0)) throw meat.Wrong("within", "has to go up from more than 0, and speed and home have to be more than 0");
        if (Rounds.Any(rounds => rounds < 1)) throw meat.Wrong("rounds", "has to be 1 or more for every kind");
        var held = meat["held"];
        (Meal, Lands, Thing, Held) = (new(part["meal"]), meat.Text("sounds"), meat.Text("thing"), PlayHold.Read(held));
        (Shuts, Swallows, Drops) = (held.Number("shuts"), held.Number("swallows"), held.Number("drops"));
        Ride = new(part["ride"], seconds);

        var clips = part["clips"];
        (Lies, LiesDown, Rises) = (Read("lies", loops: true), Read("lies_down"), Read("rises"));
        (Snaps, Slips, Away) = (Read("snaps"), Read("slides"), Read("swims", loops: true));
        if (clips.Has("lurks")) Lurks = Read("lurks", loops: true);
        (Takes, Chews, Spits) = (Read("takes"), Read("eats", loops: true), Read("spits"));
        if (!(Jaws > 0 && Jaws <= Snaps.Seconds)) throw snap.Wrong("at", "has to be within the clip of the snap");
        if (!(Slides.From >= 0 && Slides.Until > Slides.From && Slides.Until <= Slips.Seconds)) throw slides.Wrong("moves", "have to be within the clip of the slide");

        WildAct Read(string name, bool loops = false) => WildAct.Read(clips.Text(name), seconds, loops);
    }
}
