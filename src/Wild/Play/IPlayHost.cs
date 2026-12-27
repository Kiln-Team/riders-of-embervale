// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What can be asked about the ground around an animal that is at a game of its own.</summary>
internal interface IPlayGround
{
    (Probe Found, WorldPosition At) Ground(WorldPosition from, double down);
    /// <inheritdoc cref="IWildHost.Awaits"/>
    (Probe Found, WorldPosition At) Awaits(WorldPosition from, double down) => Ground(from, down);
    Probe Clear(WorldPosition from, WorldPosition to);
    /// <inheritdoc cref="IWildHost.AwaitsClear"/>
    Probe AwaitsClear(WorldPosition from, WorldPosition to) => Clear(from, to);
    bool Water(WorldPosition at);
}

/// <summary>What a body in the air is told for one step.</summary>
/// <param name="Velocity">Metres a second, up too.</param>
/// <param name="Yaw">The way it faces, in degrees.</param>
/// <param name="Nose">Degrees its nose is up.</param>
/// <param name="Lands">It takes its feet down again as soon as the ground is there.</param>
/// <param name="Shows">The state of its graph.</param>
internal readonly record struct ProwlOrder(Vector3 Velocity, double Yaw, double Nose, bool Lands, uint Shows);

internal enum LeapAnswer
{
    /// <summary>The game doesn't let it leave the ground.</summary>
    Refused,
    /// <summary>Its feet are on the ground.</summary>
    Grounded,
    Airborne,
}

/// <summary>The game and the herds, for one animal that is at a game of its own (<see cref="IWildPlay"/>).</summary>
internal interface IPlayHost : IPlayGround
{
    /// <summary>One step of its leap, in place of a steering.</summary>
    LeapAnswer Leap(in ProwlOrder order);
    void Says(Call call);
    /// <summary>Whether they have something in their bag that it eats.</summary>
    bool Carries(EntityId player) => false;
    /// <summary>Takes a share of their full health, and never leaves them less than <paramref name="leaves"/> of it.</summary>
    void Harms(EntityId player, double share, double leaves);
    /// <summary>A blow of its body: the same, less what armour keeps off. A blow from Kiln can't be blocked.</summary>
    void Strikes(EntityId player, double share, double leaves);
    /// <summary>They are thrown on their back by its blow. Before <see cref="Harms"/>: whoever lies doesn't stagger. No: there is no room for it, or it can't be shown here, and they stay on their feet.</summary>
    /// <param name="stands">Where they stand in the picture of its clip, no more than a step from where they are.</param>
    /// <param name="yaw">The way they face in it, in degrees.</param>
    /// <param name="ago">Seconds since the blow.</param>
    Probe Knocks(in WildVisitor who, KnockDown how, WorldPosition stands, double yaw, double ago) => Probe.No;
    /// <summary>They feed it out of their bag (<see cref="IWildPlay.Accepts"/>), with a clip of theirs that goes with one of its own (<see cref="IFeeding.Starts"/>). Whoever has nothing it eats is told so, and it is over with that. Null: not here.</summary>
    IFeeding? Feeds(in WildVisitor who, MealLife how) => null;
    /// <summary>The game's own enemies, to come for it (<see cref="IRaid"/>), of a level that goes with that player's. Null: none can be made here.</summary>
    IRaid? Raids(EntityId feeder) => null;
    /// <summary>A line for kiln.log.</summary>
    void Notes(string line) { }
    /// <summary>For so many seconds no fall hurts them.</summary>
    void Hushes(EntityId player, double seconds);
    /// <summary>A line of <see cref="Texts"/> for them.</summary>
    void Tells(EntityId player, StableReply line);
    /// <summary>An effect on the ground, for who is within so many metres, until it is disposed of. Null where it can't be shown.</summary>
    IDisposable? Lays(string effect, WorldPosition at, Quaternion turn, double within);
    /// <summary>A thing of ours stands there, for everybody, until this is disposed of. Null where it can't.</summary>
    /// <param name="lingers">Metres: as long as somebody is so near it doesn't go before their eyes, but as they leave. 0: it goes at once.</param>
    IDisposable? Stands(string thing, WorldPosition at, Quaternion turn, double lingers) => null;
    /// <summary>It carries a thing of ours, by its look, until this is disposed of.</summary>
    IDisposable? Holds(string look) => null;
    /// <summary>One of its sounds that is no call, by its cue.</summary>
    /// <param name="at">Where somebody else is, if it isn't the animal that is heard.</param>
    void Plays(string cue, EntityId? at = null) { }
    /// <summary>An effect that comes once.</summary>
    /// <param name="much">1: as it was made; less or more of it.</param>
    void Bursts(string effect, WorldPosition at, double much) { }
    /// <summary>They get on it now (<see cref="WildRide"/>). Its game rests as long as they are on it, and hears then how it ended (<see cref="IWildPlay.Rode"/>).</summary>
    /// <returns>False: it came to nothing, and no ride will end: the game goes on by itself.</returns>
    bool GetsOn(WildVisitor who);
    /// <summary>It is theirs, and goes into their stable. Its game has to be over with that.</summary>
    /// <returns>False: it is somebody else's by now.</returns>
    bool Won(WildVisitor who);
    /// <summary>The water it lives at (<see cref="WildLife.Waters"/>); null for one that lives on land, or was brought here.</summary>
    Shore? Shore => null;
}
