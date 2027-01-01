// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>A player in the world, as the herds see them.</summary>
/// <param name="Id">The same for a character as long as the server runs; never 0.</param>
/// <param name="Up">Alive, and not on their way into the world.</param>
/// <param name="Armed">They use a weapon at this moment, or hold one ready to shoot.</param>
/// <param name="Looks">The way to the middle of their picture.</param>
/// <param name="Dodges">They are in the middle of a dodge: no blow lands on them.</param>
/// <param name="Faces">The way their body faces, in degrees; null where the game doesn't tell.</param>
/// <param name="Away">Not on foot on the open ground: they fly, swim, sit on a mount or are in a base.</param>
internal readonly record struct WildVisitor(EntityId Entity, uint Id, WorldPosition At, bool Up = true, bool Sneaks = false, bool Armed = false, bool InShroud = false, Vector3 Looks = default, bool Away = false, bool Dodges = false, double? Faces = null);

/// <summary>Something to eat that was taken out of a player's bag.</summary>
/// <param name="Worth">1 is a plain meal.</param>
/// <param name="GiveBack">The horse didn't get it after all.</param>
/// <param name="Item">What it is, for the hand that holds it out.</param>
internal sealed record WildMeal(double Worth, Action GiveBack, uint Item = 0);

/// <summary>A player's hand that is held out to a horse (<see cref="WildPoses.Offers"/>). They take it back when this is disposed.</summary>
internal interface IOpenHand : IDisposable
{
    /// <summary>The horse has taken what lay in it. It stays held out, with nothing in it.</summary>
    void Empty();
}

/// <summary>The game, for the horses in the wild.</summary>
internal interface IWildHost : ISpotHost
{
    bool Dusk => false;
    IDisposable? Mark(string key, WorldPosition at, Quaternion turn, double within, float brightness) => Lays(key, at, turn, within, [brightness]);
    void Hiss(EntityId body, string cue, WorldPosition at, double volume) => Sound(body, cue);
    Task<bool> Pour(EntityId player, CoolLife life) => Task.FromResult(false);
    HorseRules Rules { get; }
    /// <summary>What the world keeps of its herds; null as long as it isn't there, and where there can be no wild horses at all.</summary>
    HerdBook? Book { get; }
    IReadOnlyList<WildVisitor> Visitors();

    // Bodies. None of them is ever saved.
    /// <summary>A wild horse with this coat; none when the game makes none now.</summary>
    Task<EntityId> Make(string coat, WorldPosition at, double yawDegrees);
    void Remove(EntityId body);
    /// <summary>It lies dead: the game takes it away in its own time, and nothing here holds it any more.</summary>
    void Forget(EntityId body);
    /// <summary>It lives on as somebody's own horse: nothing here holds, steers or removes it from this step on. The answer takes it back as it was;
    /// null: it isn't there any more.</summary>
    Action? HandOver(EntityId body);
    EntityTransform? TransformOf(EntityId body);
    bool IsDead(EntityId body);
    /// <summary>Of its health, 0 to 1.</summary>
    double ShareOf(EntityId body);
    /// <summary>Whether this body goes at any speed it is told, and shows whatever state of its graph it is told: only then does it do what goes by the hoof (<see cref="WildWalk.Next"/>).</summary>
    bool IsExact(EntityId body);
    /// <summary>What a body does in this step: how it stands or goes, and what that looks like. False when it can't be steered yet.</summary>
    bool Steer(EntityId body, in WildStep step);
    /// <summary>Nothing is told to it any more: somebody gets on, and what they do with it comes from elsewhere.</summary>
    void Rest(EntityId body);
    /// <summary>Hits on these come to <see cref="WildHerds.Counts"/> first, and nothing that lives near them goes for them.</summary>
    void Guard(IReadOnlyList<EntityId> bodies, IReadOnlyList<WorldPosition> herds, EntityId arrived = default);
    /// <summary>A step of the world: what may take its time there gets on a little.</summary>
    void Passes() { }

    // One that hunts (HunterLife).
    /// <summary>Whether a body with nobody on it can be made to leap. Where not, none hunts.</summary>
    bool CanLeap { get; }
    /// <summary>One step of such a leap, in place of <see cref="Steer"/>.</summary>
    LeapAnswer Leap(EntityId body, in ProwlOrder order);
    /// <summary>This body takes a share of a player's full health, and never leaves them less than <paramref name="leaves"/> of it.</summary>
    void Harm(EntityId player, EntityId body, double share, double leaves);
    /// <summary>A blow of its body: the same, less what armour and a shield keep off.</summary>
    void Strike(EntityId player, EntityId body, double share, double leaves);
    /// <summary>A stride of tracks on the ground, for who is within so many metres, until it is disposed of. Null where it can't be shown.</summary>
    /// <param name="numbers">What the effect is told, number0 first.</param>
    IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within, IReadOnlyList<float>? numbers = null);

    // One that lies like an island (IslandLife).
    /// <summary>The game's own enemies, to come for this body, of a level that goes with that player's. Null where none can be made.</summary>
    IRaid? Raids(EntityId body, EntityId feeder) => null;

    // One that steals (ThiefLife).
    /// <summary>A thing of ours stands there, for everybody, until it is disposed of. Null where it can't be put there.</summary>
    IDisposable? Stands(string thing, WorldPosition at, Quaternion turn);
    /// <summary>A look of ours hangs on this body, as soon as the game can hang it there and until it is disposed of.</summary>
    IDisposable? Holds(EntityId body, string look);
    /// <summary>An effect that comes once; <paramref name="much"/> 1 is as much of it as it was made with.</summary>
    void Bursts(string effect, WorldPosition at, double much);

    // One that flies (SkyLife).
    /// <summary>For the flights of this body with nobody on it; null where nothing of ours can fly.</summary>
    IFlightHost? Wings(EntityId body) => null;
    /// <summary>It is won while it carries them through the air: it is one of their stable's from this step on, whatever comes. Its number there; null: nothing came into the stable.</summary>
    Guid? Wins(EntityId player, WildHorse horse) => null;

    // Where the nearest wild one lives (/horse find).
    /// <summary>A mark on this player's map and compass, and on nobody else's: at most one, so a new one moves it. Returns what of it they got.</summary>
    Marked Marks(EntityId player, WorldPosition at, string text) => Marked.Nowhere;
    void Unmarks(EntityId player) { }

    // The ground ahead.
    (Probe Found, WorldPosition At) Ground(WorldPosition from, double down);
    /// <summary>The same for a question that a wrong "no ground" spoils: what the game is still loading is Later.</summary>
    (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => Ground(from, down);
    Probe Clear(WorldPosition from, WorldPosition to);
    /// <summary>The same for a question that a wrong "something in the way" spoils: what the game is still loading is Later.</summary>
    Probe AwaitsClear(WorldPosition from, WorldPosition to) => Clear(from, to);
    /// <summary>The ground far under and ahead of one that flies: known at once wherever the land round the players is loaded. The two above load the air on the way there 8 m at a time, a piece with every question,
    /// and from 60 m up nobody gets an answer in time.</summary>
    (Probe Found, WorldPosition At) FromAbove(WorldPosition from, double down) => Awaits(from, down);
    /// <summary>The same for what stands in its way up there.</summary>
    Probe ClearAbove(WorldPosition from, WorldPosition to) => AwaitsClear(from, to);
    Probe ISpotHost.Free(WorldPosition from, WorldPosition to) => ClearAbove(from, to);
    /// <summary>Whether the air at this very place is shroud in which nobody lives for more than seconds.</summary>
    Probe Deadly(WorldPosition at) => Probe.No;

    // Between a horse and a player.
    /// <summary>The one prompt on a horse: a key of <see cref="Texts"/> in the language of <paramref name="reader"/>; null takes it away.</summary>
    /// <param name="within">From how far it is offered, in metres from place to place (<see cref="WildLife.PromptsWithin"/>).</param>
    /// <param name="plays">It is at its own game, whose rule has named this reader and says how much higher or lower they may stand.</param>
    void Offer(EntityId body, string? key, EntityId reader, double within, bool plays, Action<EntityId> accept);
    /// <summary>Takes one thing out of the player's bag that they eat; null when there is none.</summary>
    Task<WildMeal?> TakeMeal(EntityId player, WildLife life);
    /// <summary>Whether they have something in their bag that it eats; nothing is taken.</summary>
    bool Carries(EntityId player, WildLife life) => false;
    /// <summary>The player holds their hand out with this in it. Null where that can't be shown, and then why, for the log.</summary>
    /// <param name="pose">By its whole name (<see cref="WildPoses.OffersTo"/>).</param>
    (IOpenHand? Hand, string? WhyNot) HoldsOut(EntityId player, uint item, string pose);
    /// <summary>Somebody on foot shows this pose, until it is disposed of; as long as they do, no blow of an animal makes them stagger. Null where it can't be shown.</summary>
    /// <param name="pose">By its whole name.</param>
    /// <param name="startsIn">Seconds until it begins; less than 0: it has begun that long ago.</param>
    IDisposable? Poses(EntityId player, string pose, double startsIn);
    /// <summary>Puts them a step aside and turns them.</summary>
    void Puts(EntityId player, WorldPosition at, double yaw);
    void Tell(EntityId player, StableReply line);
    /// <summary>A herd ran from this player's steps.</summary>
    void TooQuick(EntityId player);
    /// <summary>One of its calls (<see cref="Voice.CueOf"/>).</summary>
    void Sound(EntityId who, string cue);
    /// <summary>They sit on their own horse, or on somebody else's.</summary>
    bool Rides(EntityId player);
    StableReply MayTame(EntityId player);
    Task<TameResult> Take(EntityId player, WildHorse horse);
    void Warn(string message);
    void Info(string message);
}
