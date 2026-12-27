// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>
/// How a wild animal lives that lies asleep in the water like a small island (parts.herds.islands): it is alone, fears nobody and never leaves. It is fed until it wakes, and then what comes for it has to be kept
/// off while it is in its shell. What it does when: <c>IslandMind</c>. Metres are from the middle of its body, seconds from the beginning of a part.
/// </summary>
internal sealed class IslandLife : IPlayLife
{
    private const int Kinds = 5;

    /// <summary>Only its game wins it: no food out of a hand before that.</summary>
    public bool Eats => false;
    public double OffersWithin => Math.Max(Before.Within, Beside);

    public IWildPlay Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with) => new IslandMind(this, mind, walk, host);

    /// <summary>Metres over its feet at which nothing may stand in its way.</summary>
    internal double Height { get; }

    // ---- the meals
    /// <summary>How they feed it.</summary>
    internal MealLife Meal { get; }
    /// <summary>Who stands so near to its middle and no farther off its nose than so many degrees is offered to feed it.</summary>
    internal (double Within, double Cone) Before { get; }
    /// <summary>To have their place where the meal wants it, it glides so many metres at the most from where it lies, at so many a second.</summary>
    internal (double Most, double Speed) Glides { get; }
    /// <summary>Seconds it has to be left in peace after a meal.</summary>
    internal double Peace { get; }
    /// <summary>With nobody nearer than the first for so many seconds it has forgotten what it was fed.</summary>
    internal (double Beyond, double After) Forgets { get; }

    // ---- a blow
    /// <summary>Seconds it stays shut after one, the one of them with which it sinks, and the share of a blow that gets through its shell.</summary>
    internal double Shut { get; }
    internal int Strikes { get; }
    internal double Takes { get; }
    /// <summary>Seconds it drifts down into the deep before it is gone, and metres a second it does.</summary>
    internal (double Seconds, double Speed) Sinks { get; }

    // ---- what comes for it
    /// <summary>The game's own creatures that do, in turn.</summary>
    internal IReadOnlyList<string> Raiders { get; }
    /// <summary>How many, by how good it is.</summary>
    internal IReadOnlyList<int> Comers { get; }
    /// <summary>Seconds until the first, and from one to the next.</summary>
    internal (double First, double Then) Gap { get; }
    /// <summary>How far off they come into the world, and so many degrees to either side of the way to the land at the most.</summary>
    internal (double Least, double Most) From { get; }
    internal double Spread { get; }
    /// <summary>So near one of them strikes it: at once, and then every so many seconds.</summary>
    internal (double Within, double Every) Reach { get; }
    /// <summary>With all of them at it the shell lasts about so many seconds. The game lets one enemy have its turn and the others wait beside it, so it isn't many times as long with only one of them: then it is
    /// <see cref="Alone"/> of all of them together.</summary>
    internal double Lasts { get; }
    private const double Alone = 0.75;
    /// <summary>The share of its shell's bar that a strike takes, when so many of all that come for it are there.</summary>
    internal double Blow(int near, int comers) => (Alone + (1 - Alone) * Math.Min(1.0, (double)near / comers)) * Reach.Every / Math.Max(1, near) / Lasts;
    /// <summary>When for so many seconds none has come near it, those that are left give up; and in any case so many seconds after the first strike.</summary>
    internal (double Quiet, double AtMost) GivesUp { get; }
    /// <summary>With nobody nearer than the first for so many seconds they go again, and it dozes on.</summary>
    internal (double Beyond, double After) Left { get; }

    // ---- theirs
    /// <summary>Seconds into its clip of trust from which one may get on, and seconds it waits for that afterwards.</summary>
    internal double Prompt { get; }
    internal double Waits { get; }
    /// <summary>Who gets on stands so near to its middle.</summary>
    internal double Beside { get; }
    /// <summary>Seconds they sit on it before it lets them down.</summary>
    internal double Sits { get; }

    // ---- what it shows
    internal WildAct Lies { get; }
    internal WildAct Munches { get; }
    internal WildAct Peeks { get; }
    internal WildAct Wakes { get; }
    internal WildAct Trusts { get; }
    internal WildAct DrawsIn { get; }
    internal WildAct Hidden { get; }
    internal WildAct Struck { get; }
    internal WildAct ComesOut { get; }
    /// <summary>What is heard as it draws in before them.</summary>
    internal string Warns { get; }

    internal IslandLife(MountPart part, MountPart seconds)
    {
        (Height, Meal) = (part.Number("height"), new(part["meal"]));

        var feeding = part["feeding"];
        (Before, Glides, Peace, Forgets) = (feeding.Two("before"), feeding.Two("glides"), feeding.Number("peace"), feeding.Two("forgets"));
        if (!(Before.Within > 0 && Before.Cone is > 0 and <= 180)) throw feeding.Wrong("before", "has to be some meters, and degrees from more than 0 to 180");
        if (!(Glides.Most >= 0 && Glides.Speed > 0 && Peace >= 0 && Forgets.Beyond > Before.Within && Forgets.After > 0)) throw feeding.Wrong("forgets", "has to be farther than before, and more than 0 seconds");

        var struck = part["struck"];
        (Shut, Strikes, Takes, Sinks) = (struck.Number("shut"), struck.Whole("times"), struck.Number("takes"), struck.Two("sinks"));
        if (!(Shut > 0 && Strikes >= 1 && Takes is >= 0 and <= 1 && Sinks.Seconds > 0 && Sinks.Speed >= 0)) throw struck.Wrong("shut", "and times have to be more than 0, takes a share, and sinks seconds and a speed");

        var defence = part["defence"];
        Raiders = defence.Words("raiders");
        Comers = [.. defence.Numbers("comers", Kinds).Select(comers => (int)comers)];
        (Gap, From, Spread, Reach) = (defence.Two("gap"), defence.Two("from"), defence.Number("spread"), defence.Two("reach"));
        (Lasts, GivesUp, Left) = (defence.Number("lasts"), defence.Two("gives_up"), defence.Two("left"));
        Warns = defence.Text("sounds");
        if (Raiders.Count == 0) throw defence.Wrong("raiders", "is empty");
        if (Comers.Any(comers => comers < 1)) throw defence.Wrong("comers", "has to be 1 or more for every kind");
        if (!(Gap.First >= 0 && Gap.Then > 0 && From.Least > 0 && From.Most >= From.Least && Spread is >= 0 and <= 180)) throw defence.Wrong("from", "has to go up from more than 0, gap from 0, and spread is degrees to 180");
        if (!(Reach.Within > 0 && Reach.Every > 0 && Lasts > 0 && GivesUp.Quiet > 0 && GivesUp.AtMost > Lasts && Left.Beyond > 0)) throw defence.Wrong("reach", "lasts and gives_up have to be more than 0, and the end of it all after the shell's");

        var trust = part["trust"];
        (Prompt, Waits, Beside, Sits) = (trust.Number("prompt"), trust.Number("waits"), trust.Number("beside"), trust.Number("sits"));

        var clips = part["clips"];
        (Lies, Hidden) = (Read("lies", loops: true), Read("hidden", loops: true));
        (Munches, Peeks, Wakes, Trusts) = (Read("eats"), Read("peeks"), Read("wakes"), Read("trusts"));
        (DrawsIn, Struck, ComesOut) = (Read("draws_in"), Read("struck"), Read("comes_out"));
        if (!(Prompt >= 0 && Prompt <= Trusts.Seconds && Waits > 0 && Beside > 0 && Sits >= 0)) throw trust.Wrong("prompt", "has to be within the clip of trust, and waits and beside more than 0");

        WildAct Read(string name, bool loops = false) => WildAct.Read(clips.Text(name), seconds, loops);
    }
}
