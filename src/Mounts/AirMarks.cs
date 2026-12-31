// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>An effect of one flight: what blocks/vfx.json calls it, the seconds after which its last particle is gone (0: it runs for as long as it is wanted), and where on the body it hangs.</summary>
internal sealed record AirEffect(string Look, double Lasts = 0, Slot On = Slot.Root);

/// <summary>What an effect in the air is for, as far as what a player wants to feel of a flight goes by it (<see cref="AirBurst.Felt"/>).</summary>
internal enum AirRole { Streak, Press, Flash, Loose, Breath, Rush, Vapour, Gust }

/// <summary>
/// What is seen and heard of an animal's flight, and how its rider's camera goes with it (parts.flies.marks). Metres, metres a second, seconds. Each effect, sound and
/// view may be <c>false</c> in the file, or missing: then it hasn't got that, and its numbers are 0.
/// </summary>
internal sealed class AirMarks
{
    /// <summary>Its clips: their moments are what the air goes by.</summary>
    internal AirLooks Looks { get; }

    /// <summary>The slots of the two wing tips, left and right; none, and its wings are as fast as its body.</summary>
    internal Slot[] Tips { get; }
    /// <summary>The same as bits of the slots that a drawn body says it has.</summary>
    internal ulong TipSlots { get; }

    /// <summary>Metres from the camera: within <see cref="Own"/> it is the one that is ridden, from <see cref="Halves"/> on there is half of a burst, and from <see cref="Far"/> on none.</summary>
    internal double Own { get; }
    internal double Halves { get; }
    internal double Far { get; }

    // ---- what comes once: with a strong beat, as the wings open, in a crash, on the spot
    internal AirEffect? Press { get; }
    internal AirEffect? Flash { get; }
    internal AirEffect? Loose { get; }
    internal AirEffect? Breath { get; }
    /// <summary>Slower than this the wings open out of the fast dive without a flash, and so long after the end of the dive it comes: as they take the weight.</summary>
    internal double FlashFrom { get; }
    internal double FlashAt { get; }
    /// <summary>Seconds before a stroke is at its hardest at which the air begins to go.</summary>
    internal double Ahead { get; }
    /// <summary>Seconds after which a boost may have such a beginning again: who plays with the key gets no storm.</summary>
    internal double BoostAgain { get; }
    /// <summary>Where in a beat the wings press the most, 0 to 1.</summary>
    internal double PressesAt { get; }
    /// <summary>Seconds into the looks at which the air begins to go: it swells with the push, and is at its thickest as that is at its hardest.</summary>
    internal double PressedAt { get; }
    internal double PressedInALeap { get; }
    internal double PressedInWater { get; }

    // ---- what runs for as long as the flight is worth it
    /// <summary>Lines and shreds of mist past the rider: from which speed, at which all of it is there, and how soon the first of it is.</summary>
    internal AirEffect? Rush { get; }
    internal double RushFrom { get; }
    internal double RushFull { get; }
    internal double RushSoon { get; }
    /// <summary>Vapour over the wings' roots in the fast dive.</summary>
    internal AirEffect? Vapour { get; }
    internal double VapourFrom { get; }
    internal double VapourFull { get; }
    /// <summary>Lines that shoot past with the first stroke of a boost, for so long, coming and going so fast.</summary>
    internal AirEffect? Gust { get; }
    internal double GustSeconds { get; }
    internal double GustRises { get; }
    internal double GustFalls { get; }
    /// <summary>The fine lines behind the tips. In a barrel roll the tips' own speed counts. Farther from the camera than <see cref="LineFar"/> none is drawn (the effect's own cullDistance).</summary>
    internal AirEffect? Streak { get; }
    internal double StreakFrom { get; }
    internal double StreakFull { get; }
    internal double RollFrom { get; }
    internal double RollFull { get; }
    internal double LineFar { get; }

    // ---- what is heard
    /// <summary>Null: it flies without a wind in anybody's ears.</summary>
    internal WindMarks? Wind { get; }
    /// <summary>The cues that are played once more with the first stroke of a boost.</summary>
    internal IReadOnlyList<string> Stroke { get; } = [];
    /// <summary>The beats that are silent for <see cref="Alone"/> seconds after a strong one has begun. The strong beat itself isn't among them.</summary>
    internal IReadOnlyList<string> Hushed { get; } = [];
    internal double Alone { get; }

    /// <summary>Null: a low flight stirs nothing.</summary>
    internal GroundMarks? Ground { get; }

    private readonly AirCamera? _full, _calm;

    /// <summary>The effects that come once, and those that run.</summary>
    internal IEnumerable<AirEffect> Once => new[] { Press, Flash, Loose, Breath }.OfType<AirEffect>();
    internal IEnumerable<AirEffect> Running => new[] { Streak, Rush, Gust, Vapour }.OfType<AirEffect>();

    internal AirMarks(MountPart marks, AirLooks looks, Wings wings)
    {
        Looks = looks;
        Tips = marks.Has("tips") ? [.. marks.Words("tips").Select(word => SlotOf(marks, "tips", word))] : [];
        if (Tips.Length is not (0 or 2)) throw marks.Wrong("tips", "has to be two slots, the left one and the right one");
        foreach (var tip in Tips) TipSlots |= 1UL << (int)tip;
        (Ahead, BoostAgain, PressesAt) = (marks.Number("ahead", 0), marks.Number("boost_again", 0), marks.Number("presses_at", 0));
        (PressedAt, PressedInALeap, PressedInWater) = (looks.SurgePressesAt - Ahead, looks.SurgePressesAt - Ahead + looks.LeapPressesLater, looks.SurgePressesAt - Ahead + looks.WaterPressesLater);

        Press = OnceOf(marks, "press");
        Loose = OnceOf(marks, "loose");
        Breath = OnceOf(marks, "breath");
        if (marks.Find("flash") is { } flash) (Flash, FlashFrom, FlashAt) = (new(flash.Text("effect"), flash.Number("lasts")), flash.Number("from"), flash.Number("after"));
        if (marks.Find("rush") is { } rush) (Rush, RushFrom, RushFull, RushSoon) = (Runs(rush), rush.Number("from"), rush.Number("full"), rush.Number("soon"));
        if (marks.Find("vapour") is { } vapour) (Vapour, VapourFrom, VapourFull) = (Runs(vapour), vapour.Number("from"), vapour.Number("full"));
        if (marks.Find("gust") is { } gust) (Gust, GustSeconds, GustRises, GustFalls) = (Runs(gust), gust.Number("seconds"), gust.Number("rises"), gust.Number("falls"));
        if (marks.Find("streak") is { } streak)
        {
            (Streak, StreakFrom, StreakFull) = (new(streak.Text("effect")), streak.Number("from"), streak.Number("full"));
            (RollFrom, RollFull, LineFar) = (streak.Number("roll_from"), streak.Number("roll_full"), streak.Number("far"));
        }

        // From how far it is seen: a flyer with nothing to see needs no word about that.
        if (marks.Find("eye") is { } eye) (Own, Halves, Far) = (eye.Number("own"), eye.Number("halves"), eye.Number("far"));
        else if (Once.Any() || Running.Any()) throw marks.Wrong("eye", "is missing");

        Wind = marks.Find("wind") is { } wind ? new(wind) : null;
        if (marks.Find("beats") is { } beats)
            (Stroke, Hushed, Alone) = (beats.Has("stroke") ? beats.Words("stroke") : [], beats.Has("hushed") ? beats.Words("hushed") : [], beats.Number("alone"));
        Ground = marks.Find("ground") is { } ground ? new(ground) : null;
        if (marks.Find("camera") is { } camera) (_full, _calm) = (AirCamera.Read(camera.Find("full"), wings), AirCamera.Read(camera.Find("calm"), wings));
    }

    private static AirEffect? OnceOf(MountPart marks, string name) => marks.Find(name) is { } part ? new(part.Text("effect"), part.Number("lasts")) : null;
    private static AirEffect Runs(MountPart part) => new(part.Text("effect"), 0, part.Has("on") ? SlotOf(part, "on", part.Text("on")) : Slot.Root);

    internal static Slot SlotOf(MountPart part, string name, string word) =>
        Enum.TryParse(word, out Slot slot) && Enum.IsDefined(slot) && (int)slot < HorseSprings.AllSlots ? slot : throw part.Wrong(name, $"names {word}, which is no slot of a body");

    /// <summary>The view in the air for what a player wants to feel; null: the view of the ground, as the first ones flew with it.</summary>
    internal AirCamera? Camera(FlightFeel wanted) => wanted switch { FlightFeel.Full => _full, FlightFeel.Calm => _calm, _ => null };

    // ------------------------------------------------------------------------------------------------- how much of each

    /// <summary>How strong the lines at the tips are.</summary>
    internal double Streaks(AirLook? look, double speed, double tips, EffectsAmount amount)
    {
        if (Streak is null || look is null || amount == EffectsAmount.Off) return 0;
        var strong = AirBurst.Smooth(speed, StreakFrom, StreakFull);
        if (look is AirLook.RollLeft or AirLook.RollRight) strong = Math.Max(strong, AirBurst.Smooth(tips, RollFrom, RollFull));
        return amount == EffectsAmount.Reduced ? strong * AirTrail.Reduced : strong;
    }

    internal double Rushes(AirLook? look, double speed, double metres, EffectsAmount amount) =>
        Rush is null || look is null || metres > Own ? 0 : Math.Pow(Math.Clamp((speed - RushFrom) / (RushFull - RushFrom), 0, 1), RushSoon) * AirBurst.Share(amount);

    internal double Vapours(AirLook? look, double speed, double metres, EffectsAmount amount) =>
        Vapour is null || look is not (AirLook.Tuck or AirLook.Stoop) || metres > Far ? 0 : AirBurst.Smooth(speed, VapourFrom, VapourFull) * AirBurst.Share(amount);

    /// <summary>The lines of a boost, <paramref name="since"/> seconds after its first stroke.</summary>
    internal double Gusts(double since, EffectsAmount amount) =>
        Gust is null || since < 0 || since >= GustSeconds ? 0 : AirBurst.Smooth(since, -GustRises / 2, GustRises) * (1 - AirBurst.Smooth(since, GustSeconds - GustFalls, GustSeconds)) * AirBurst.Share(amount);

    /// <summary>How much of a burst there is.</summary>
    internal double Count(double metres, EffectsAmount amount) => metres > Far ? 0 : AirBurst.Share(amount) * (metres > Halves ? 0.5 : 1);
}

/// <summary>The wind in the ears of who flies it (wind): two cues, the speeds, and from how far another one is heard.</summary>
internal sealed class WindMarks
{
    /// <summary>The deep one, and the bright one on top of it at high speed. Null: it hasn't got that layer.</summary>
    internal string? Rush { get; }
    internal string? Roar { get; }
    /// <summary>Metres per second from which each is heard, and at which it is as loud as it gets: the bottom of a long dive.</summary>
    internal double RushFrom { get; }
    internal double RoarFrom { get; }
    internal double Full { get; }
    /// <summary>So much of what the tips are faster than the body counts for the bright one: each hard beat and a roll is a gust.</summary>
    internal double OfTips { get; }
    /// <summary>How much each m/s up on open wings adds to the wind.</summary>
    internal double OfRise { get; }
    /// <summary>Metres from the camera within which it is heard in full, and at which it is not heard any more.</summary>
    internal double Near { get; }
    internal double Far { get; }

    internal WindMarks(MountPart wind)
    {
        (Rush, Roar) = (wind.Has("rush") ? wind.Text("rush") : null, wind.Has("roar") ? wind.Text("roar") : null);
        (RushFrom, RoarFrom, Full) = (wind.Number("rush_from"), wind.Number("roar_from"), wind.Number("full"));
        (OfTips, Near, Far) = (wind.Number("of_tips"), wind.Number("near"), wind.Number("far"));
        OfRise = wind.Number("of_rise", 0);
    }

    internal WindLevels Of(double speed, double tips, double rise = 0)
    {
        if (OfRise > 0 && rise > 0) speed += OfRise * rise;
        var gusts = speed + OfTips * Math.Max(0, tips - speed);
        return new(Math.Pow(Math.Clamp((speed - RushFrom) / (Full - RushFrom), 0, 1), 0.9), Math.Pow(Math.Clamp((gusts - RoarFrom) / (Full - RoarFrom), 0, 1), 1.3));
    }

    internal double Closeness(double metres) => WindLevels.Closeness(metres, Near, Far);
}

/// <summary>What the wings and the wind of a low flight drive off the ground (ground). Metres over the ground, or the water, and metres a second.</summary>
internal sealed class GroundMarks
{
    /// <summary>Below this over the ground a flight stirs it, and from which speed on it does by itself.</summary>
    internal double Low { get; }
    internal double Stirs { get; }
    /// <summary>One gust for so many metres of the way, but no more often, and no more seldom, than so many seconds; in full size at the last speed.</summary>
    internal double Every { get; }
    internal double Often { get; }
    internal double Seldom { get; }
    internal double Whole { get; }
    /// <summary>Metres before the animal where a gust meets the ground, at a stand.</summary>
    internal double Before { get; }
    /// <summary>And at a speed: it has to be on the players' screens before the animal is over it.</summary>
    internal double Lead(double speed) => Before + 0.22 * speed;
    /// <summary>The middle of its body over its feet: the water runs off from there.</summary>
    internal double Belly { get; }
    /// <summary>On the spot each beat blows by itself: slower than this, and up to this height.</summary>
    internal double BeatBelow { get; }
    internal double BeatUpTo { get; }
    /// <summary>The wings catch it above the landing, and its feet touch at a run, below these heights.</summary>
    internal double LandsUnder { get; }
    internal double TouchesUnder { get; }
    /// <summary>So deep under the water's face it is in the water, and so far over it out of it again: in between it only skims it.</summary>
    internal double In { get; }
    internal double Out { get; }
    /// <summary>For so long water runs off it, a few drops each time.</summary>
    internal double Wet { get; }
    internal double DripsEvery { get; }
    /// <summary>A splash is at its biggest at so many m/s, of which this share of its speed along the water counts beside the fall.</summary>
    internal double Hardest { get; }
    internal double OfSpeed { get; }

    internal AirEffect? Wash { get; }
    internal AirEffect? Spray { get; }
    internal AirEffect? Blast { get; }
    internal AirEffect? Crash { get; }
    internal AirEffect? Turf { get; }
    internal AirEffect? Splash { get; }
    internal AirEffect? Drips { get; }
    internal IEnumerable<AirEffect> Effects => new[] { Wash, Spray, Blast, Crash, Turf, Splash, Drips }.OfType<AirEffect>();

    internal GroundMarks(MountPart ground)
    {
        (Low, Stirs, Every) = (ground.Number("low"), ground.Number("stirs"), ground.Number("every"));
        (Often, Seldom, Whole) = (ground.Number("often"), ground.Number("seldom"), ground.Number("whole"));
        (Before, Belly) = (ground.Number("before"), ground.Number("belly"));
        (BeatBelow, BeatUpTo, LandsUnder, TouchesUnder) = (ground.Number("beat_below"), ground.Number("beat_up_to"), ground.Number("lands_under"), ground.Number("touches_under"));
        var water = ground["water"];
        (In, Out, Wet, DripsEvery) = (water.Number("in"), water.Number("out"), water.Number("wet"), water.Number("drips_every"));
        (Hardest, OfSpeed) = (water.Number("hardest"), water.Number("of_speed"));
        (Wash, Spray, Blast, Crash) = (Read(ground, "wash"), Read(ground, "spray"), Read(ground, "blast"), Read(ground, "crash"));
        (Turf, Splash, Drips) = (Read(ground, "turf"), Read(ground, "splash"), Read(ground, "drips"));
    }

    private static AirEffect? Read(MountPart ground, string name) => ground.Find(name) is { } part ? new(part.Text("effect"), part.Number("lasts")) : null;
}
