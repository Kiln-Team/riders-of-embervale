// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>How the animals of one kind play with whoever comes for them (parts.herds.hunts, and what other kinds have there): the part of <see cref="WildLife"/> that makes one's game.</summary>
internal interface IPlayLife
{
    /// <summary>It has no body until somebody is where its tracks end. Any other has its body from the start, as the herds do, and lives like them as long as it isn't at its game.</summary>
    bool Lurks => false;
    /// <summary>It leaps in its game, carried by our flight. Where the game lets no creature be flown, none of them is there.</summary>
    bool Leaps => false;
    /// <summary>Its game takes somebody under the water, by our flight. The same goes for it.</summary>
    bool Dives => false;
    /// <summary>While it isn't at its game it takes food like any other. False: only its game wins it.</summary>
    bool Eats => true;
    /// <summary>From how far the prompts of its game are offered at most, in metres along the ground from its place; 0: it has none.</summary>
    double OffersWithin => 0;
    /// <summary>The middle of its back where it lowers that for whoever its game lets on, in metres from its feet; null: they get on as it stands.</summary>
    Vector3? Low => null;

    /// <summary>What it has in its mouth in its game; null: nothing.</summary>
    PlayHold? Held => null;

    /// <summary>The kinds of things its game puts into the world: this mod's own, and nobody can build them.</summary>
    IEnumerable<string> Things => [];

    /// <param name="walk">How it walks; another one after each time somebody was on it.</param>
    /// <param name="with">Who it came for (<see cref="WildVisitor.Id"/>), of one that lurks; else 0.</param>
    IWildPlay Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with);
}

/// <summary>
/// The game that one wild animal with a body plays with whoever comes for it: a hunt, a fight, a theft. While it <see cref="Plays"/> the herd leaves it alone: it is steered from here alone, has no prompt but
/// <see cref="Offer"/>, and fears nothing. Nothing that implements this knows the game (<see cref="IPlayHost"/>). Everything runs on the server's tick thread.
/// </summary>
internal interface IWildPlay
{
    /// <summary>It is at it. False: it lives with its herd, is fed and ridden like any other.</summary>
    bool Plays { get; }
    /// <summary>Its body may go: the game is over, and nobody sees it.</summary>
    bool Gone { get; }
    /// <summary>With that it doesn't come again before the next day.</summary>
    bool GoneToday { get; }
    /// <summary>Why the game doesn't let it play here, for the log: then none of its kind is there. Null: it does.</summary>
    string? Refused => null;

    /// <summary>One step in which it isn't at its game: here it can begin with it.</summary>
    void Looks(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players) { }

    /// <summary>One step of the game. Null: its body is told in another way (<see cref="IPlayHost.Leap"/>), or not at all.</summary>
    /// <param name="players">Everybody as they are in this step.</param>
    /// <param name="fine">As <see cref="WildWalk.Next"/>.</param>
    WildStep? Step(double seconds, WorldPosition at, double yaw, IReadOnlyList<WildVisitor> players, bool fine);

    /// <summary>Somebody has hurt it. Only to be noted: asked in the middle of the game's own work on the hit.</summary>
    void Hurt(uint by) { }
    /// <summary>The share of a blow it takes, 0 to 1. Asked at the same moment.</summary>
    double Takes(uint by) => 1;

    /// <summary>One alone tames it, whoever helps: from <see cref="Keeps"/> on, and afterwards until it is in their stable, nobody else's blow or food takes it from them. False: nothing of that holds for it.</summary>
    bool TamedByOne => false;
    /// <summary>Whose it is at this moment of its game (<see cref="WildVisitor.Id"/>): they have done something for it already. As long as they are there nobody else's blow does anything to it, and whoever comes near is told
    /// that somebody tames it. 0: it is still anybody's.</summary>
    uint Keeps => 0;
    /// <summary>The line for whoever comes near while it is somebody else's (<see cref="TamedByOne"/>), in its game and after it.</summary>
    string TakenLine => "wild/taken";
    /// <summary>Its game is a fight that several may be in: everybody's blows count, whoever it is that tames it.</summary>
    bool Brawls => false;
    /// <summary>The share of its full health that no blow takes from it at this moment, whoever deals it. 0: it can be killed.</summary>
    double Spares => 0;

    /// <summary>The prompt on it at this moment of its game, and for whom. Null: none.</summary>
    (string Key, EntityId Reader)? Offer(IReadOnlyList<WildVisitor> players) => null;
    /// <summary>They pressed the key at that. Whether they may tame anything has been asked.</summary>
    void Accepts(WildVisitor who) { }

    /// <summary>Somebody was on it in the middle of its game and is off again. Won: the game is over with that, and it goes into their stable. Else it may go on.</summary>
    void Rode(WildRideEnd end, uint who) { }

    /// <summary>How far they have come with it, 0 to 1, for the bar on their screen. Null: there is no bar now.</summary>
    double? Trust(uint who) => null;
    WildGuide? Guide(uint who) => null;

    /// <summary>The game is over, and it stays: from here on it is looked after like the others.</summary>
    void Settles() { }

    /// <summary>How whoever has got on is to be thrown, where that isn't by the numbers of its file as on a horse (parts.herds.bucks); null: it is.</summary>
    (WildNumbers.Kind Kind, IThrowRow Row)? Rides(HorseRarity rarity) => null;

    /// <summary>It is gone from the wild, its body with it or somebody's by now: nothing of its game stays behind. The last that is asked of it.</summary>
    void Ends() { }
}
