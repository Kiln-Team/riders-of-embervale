// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using Kiln;

namespace WarHorse;

/// <summary>
/// A move that lasts as long as its key is held (parts.moves, "held"): claws up before the head, drawn into the shell, flat on the ground. While it lasts less harm gets through to the animal and to its rider,
/// or nobody notices them. What happens in a ride: <see cref="Covering"/>.
/// </summary>
internal sealed class Cover
{
    /// <summary>What it shows while its legs do one thing. Every look is a state of its graph; seconds only where the picture has an end.</summary>
    /// <param name="Stays">For as long as the key is held. Out of the middle of a gait it goes on in step.</param>
    /// <param name="Begins">The same from the first picture on, for a gait that begins just now: its rider's clip begins there too, and would be out of step otherwise; null: there is no difference.</param>
    /// <param name="In">On its way there; null: it is there at once.</param>
    /// <param name="Struck">Something strikes it; null: one doesn't see it.</param>
    /// <param name="Out">Its way back once the key is let go. Without an end: the gait, in step, until the legs do something else; null: the legs' own look comes at once.</param>
    internal sealed record Way(LeapClip Stays, LeapClip? Begins, LeapClip? In, LeapClip? Struck, LeapClip? Out);

    private readonly FrozenDictionary<Legs, Way> _ways;

    /// <summary>It helps from so many seconds after it began, and until so many after the key was let go.</summary>
    internal double From { get; }
    internal double Until { get; }
    /// <summary>What comes from as many degrees to either side of its nose; 180: from anywhere.</summary>
    internal double Angle { get; }
    /// <summary>The share of the harm that gets through all the same. 1: it doesn't help against blows.</summary>
    internal double Lets { get; }
    /// <summary>The share of its breath that each blow it keeps off costs.</summary>
    internal double Stamina { get; }
    /// <summary>Enemies don't notice it and its rider farther away than this, in metres; null: they do.</summary>
    internal double? Hides { get; }
    /// <summary>Metres per second it goes at most, on land and in water; null: as fast as ever. At 0 it is pulled up, whatever the keys say.</summary>
    internal double? Speed { get; }
    internal double? Swims { get; }
    /// <summary>Seconds after the key was let go in which it still stands.</summary>
    internal double Holds { get; }
    /// <summary>No other move comes out of it.</summary>
    internal bool Shuts { get; }

    /// <summary>What it shows for this; null: it can't as its legs are, and waits.</summary>
    internal Way? On(Legs legs) => On(_ways, legs);

    internal static Way? On(IReadOnlyDictionary<Legs, Way> ways, Legs legs)
    {
        for (Legs? at = legs; at is { } now; at = Nearest(now))
            if (ways.TryGetValue(now, out var way)) return way;
        return null;
    }

    private static Legs? Nearest(Legs legs) => legs switch
    {
        Legs.CanterOff => Legs.Canter,
        Legs.Canter or Legs.GallopOff => Legs.Gallop,
        Legs.StopShort => Legs.Stop,
        _ => null,
    };

    private Cover(MountPart part, MountPart mount)
    {
        var covers = part["covers"];
        (From, Until) = (NotBelow(covers, "from"), covers.Number("until", 0));
        if (Until < 0) throw covers.Wrong("until", "can't be below 0");
        (Angle, Lets, Stamina) = (covers.Number("angle"), covers.Number("lets"), covers.Number("stamina", 0));
        if (!(Angle is > 0 and <= 180)) throw covers.Wrong("angle", "has to be more than 0 and at most 180");
        if (!(Lets is >= 0 and <= 1)) throw covers.Wrong("lets", "has to be a share, 0 to 1");
        if (!(Stamina is >= 0 and <= 1)) throw covers.Wrong("stamina", "has to be a share, 0 to 1");
        Hides = part.Has("hides") ? NotBelow(part, "hides") : null;
        Speed = part.Has("speed") ? NotBelow(part, "speed") : null;
        Swims = part.Has("swims") ? NotBelow(part, "swims") : Speed;
        Holds = part.Number("holds", 0);
        if (Holds < 0) throw part.Wrong("holds", "can't be below 0");
        Shuts = part.Flag("shuts", false);
        _ways = Ways(part["looks"], mount);
        if (_ways.Count == 0) throw part.Wrong("looks", "is empty");
    }

    /// <summary>What it shows for each thing its legs do, by its name.</summary>
    internal static FrozenDictionary<Legs, Way> Ways(MountPart looks, MountPart mount)
    {
        Dictionary<Legs, Way> ways = [];
        foreach (var name in looks.Names)
        {
            if (!Enum.GetValues<Legs>().Any(legs => HorseClips.NameOf(legs) == name)) throw looks.Wrong(name, "is nothing that legs do");
            var look = looks[name];
            ways[Enum.GetValues<Legs>().First(legs => HorseClips.NameOf(legs) == name)] = new(Endless("stays")!, Endless("begins"), Ends("in"), Ends("struck"),
                look.Has("out") ? mount["made"]["seconds"].Has(look.Text("out")) ? Ends("out") : Endless("out") : null);

            LeapClip? Endless(string which) => which == "stays" || look.Has(which) ? new(look.Text(which), double.PositiveInfinity) : null;
            // The clip of a state that lies over a gait may have another name: then its length is said.
            LeapClip? Ends(string which) => !look.Has(which) ? null
                : look.Has(which + "_lasts") ? new(look.Text(which), Spring.Positive(look, which + "_lasts")) : LeapClip.Read(look, which, mount);
        }
        return ways.ToFrozenDictionary();
    }

    /// <summary>Every state it can show.</summary>
    internal IEnumerable<(Legs Legs, LeapClip Look)> Looks => LooksOf(_ways);

    internal static IEnumerable<(Legs Legs, LeapClip Look)> LooksOf(IReadOnlyDictionary<Legs, Way> ways) => ways.SelectMany(way => new[] { way.Value.Stays, way.Value.Begins, way.Value.In, way.Value.Struck, way.Value.Out }.OfType<LeapClip>().Select(look => (way.Key, look)));

    internal static Cover? Read(MountPart? part, MountPart mount) => part is null ? null : new(part, mount);

    private static double NotBelow(MountPart part, string name) => part.Number(name) is >= 0 and var number ? number : throw part.Wrong(name, "can't be below 0");
}
