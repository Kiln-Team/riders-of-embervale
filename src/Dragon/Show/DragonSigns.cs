// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a dragon does that one should see and feel. The rules say it, once for each moment of it (<see cref="DragonPhase"/>); how it looks is the show's business.</summary>
internal enum DragonDoes : byte
{
    // ---- blows
    Bite, Snap, Lunge, WingLeft, WingRight, Tail, Drop,
    /// <summary>One beat of her wings and she comes down somewhere else. Sign: she crouches. Now: she is off the ground, and <see cref="DragonSign.At"/> is where she will come down. Over: she comes down, with a shock wave.
    /// So too when she comes down out of the air with all of her weight and no crater opens: Now is said while she is still up there, <see cref="DragonSign.Seconds"/> before.</summary>
    Leap,
    /// <summary>Fire out of her mouth, in the dive, on the ground and under a rider. Sign: she draws breath. Now: it bursts out. Over: it goes out.</summary>
    Breath,
    /// <summary>A piece of ground burns: the jet has just got there. It hurts whoever stands in it as long as it burns.</summary>
    GroundBurns,

    // ---- her weight
    Lands, TakesOff,
    /// <summary>She falls out of the air onto the ground: beaten in the air, or struck down in the middle of a hunt.</summary>
    Crashes,
    /// <summary>What comes down of her after that: hips, tail, wings.</summary>
    Settles,
    Beats, Roars, Staggers,
    /// <summary>Down at a quarter of her health. Sign: she sinks. Now: she lies, for <see cref="DragonSign.Seconds"/>. Over: she gets up again, or belongs to somebody.</summary>
    Dazed,
    Dies,

    // ---- the net
    NetFalls, NetOnHer,
    /// <summary>Some ropes go: <see cref="DragonSign.Hard"/> is how much of it is torn by now.</summary>
    NetTears,
    NetBursts,

    // ---- blows of the second fight. A blow to one side says it with its way.
    /// <summary>A wing goes flat over the ground from her nose to her tail, all of her behind it. <see cref="DragonSign.Way"/>: to the side it is on.</summary>
    Swipe,
    /// <summary>Her tail lashes through the half circle behind her, from the one hip to the other. <see cref="DragonSign.Way"/>: the way it goes.</summary>
    Lash,
    /// <summary>A hind leg strikes whoever stands at it, and stamps down.</summary>
    Kick,
    /// <summary>A hand slaps the ground beside her.</summary>
    Claw,
    /// <summary>Up, and both hands come down at once.</summary>
    Slam,
    /// <summary>Fire between her own hands, over the ground under her.</summary>
    Belly,
    /// <summary>What her breath has torn open bursts.</summary>
    Erupts,
    /// <summary>A gob of burning pitch. Sign: it is thrown, and <see cref="DragonSign.At"/> is where it will burst, <see cref="DragonSign.Way"/> all of its way there from her mouth, in metres. Now: it bursts there, and burns on for so long.</summary>
    Spit,
    /// <summary>She falls on them out of the sky.</summary>
    Bomb,
    /// <summary>The wind of both wings against whoever is before her. One that reaches <see cref="DragonFeel.FromAbove"/> metres or more comes from above and goes to all sides.</summary>
    Gust,
    /// <summary>One foot of hers comes down. In rage <see cref="DragonSign.Hard"/> is 1, otherwise less.</summary>
    Steps,
    /// <summary>From now on she is in another phase of the fight. In her rage (<see cref="DragonSign.Hard"/> 1) she glows, from her next roar on: so this is said before that roar.</summary>
    Enrages,
    /// <summary>A burning rock out of the crater of her dive. Sign: it flies, <see cref="DragonSign.At"/> is where it will burst, <see cref="DragonSign.Way"/> all of its way there from its start, in metres; <see cref="DragonSign.Hard"/> 1
    /// is a large one that comes down steeply, 0.6 a small one that goes flat and low. Now: it bursts there, and the place burns for so long. Over: it doesn't come any more. All three with the same place.</summary>
    Rock,
    /// <summary>She climbs out of the crater of her dive. Sign: at its middle on the old ground, <see cref="DragonSign.Way"/> is where she climbs to; its rim glows, then all of her comes up. Now: her hands slam down.</summary>
    Climbs,
    /// <summary>Her rage is over: she flies off, or the hunt ends.</summary>
    Cools,
    /// <summary>She hangs in the air and drives them all outwards with her wings, into a ring of fire so far out as <see cref="DragonSign.Reach"/> says, in the sign too. Sign: she gathers herself, over <see cref="DragonSign.At"/>. Now: it blows, for so long,
    /// and the ring burns. Over: it is still again; the ring burns on by its own time. Each push of her wings is a <see cref="Gust"/> with the same place.</summary>
    Storm,
    /// <summary>A stroke of a tamed one's wings close over the ground, as she hovers, comes down or goes up. Only the grass is told of it (<see cref="DragonGrass"/>): its dust is <see cref="OwnWash"/>'s.</summary>
    Winds,
    /// <summary>The ground cracks and glows where her fire will run along. Sign: in so many seconds it is there. Over, with the same place: it doesn't come.</summary>
    Cracks,
    /// <summary>In her rage she stalks one of them, and bites. Sign: at their feet, said again wherever they go (each time with an Over before it). Now: where her jaws shut.</summary>
    RageBite,
    /// <summary>She is at the top of her dive: from here her fall goes by its own clock (<see cref="HuntWay"/>). Sign: she climbs for it, is there in so many seconds, and looks along <see cref="DragonSign.Way"/> then. Now: she hangs there, <see cref="DragonSign.At"/> is the place under her. Over: there is no dive after all.</summary>
    Tops,

    // ---- the last act (HuntMind.Finale)
    /// <summary>The sky over the fight is red. Sign: it is so, said again every second as long as it is; <see cref="DragonSign.At"/> is the middle of the clearing, <see cref="DragonSign.Reach"/> how far round it one sees it, fading
    /// outwards, <see cref="DragonSign.Hard"/> how strong it shall be, and <see cref="DragonSign.Seconds"/> how long it takes to get there; 0: as it is. Over: it is over, and clear again after so many seconds. A player's game
    /// that hasn't heard of it for <see cref="HuntFinale.SkyForgets"/> seconds lets it fade by itself: so nothing of it stays with whoever goes away, or when the server stops.</summary>
    RedSky,
    /// <summary>A meteor out of the sky. Sign: from now on one sees where it strikes, at <see cref="DragonSign.At"/>; <see cref="DragonSign.Way"/> is all of its way there from its start, in metres, <see cref="DragonSign.Reach"/> its
    /// outer ring. Now: it strikes there, and the place burns for so long. Over: it doesn't come any more, and is gone at once. All three with the same place; several may be on their way.</summary>
    Meteor,
    /// <summary>The first gust of her storm in a hunt blows out the fires on the ground, so far round <see cref="DragonSign.At"/> as <see cref="DragonSign.Reach"/> says: the flames and their light go, the ground stays black.</summary>
    Douses,
    /// <summary>How the last act begins (<see cref="RageCourse"/>). Sign: she stands on the ground before them and charges herself up, said again every second until she springs; <see cref="DragonSign.Seconds"/>: until her dive strikes,
    /// from which everything of it is reckoned; <see cref="DragonSign.At"/> is under her feet, <see cref="DragonSign.Way"/> the way her nose points, and within <see cref="DragonSign.Reach"/> of her one is scorched. Now: she springs, straight
    /// up, and a moment later a crater so far round that place opens under her. Over: it is called off, and all of it goes out.</summary>
    Charges,

    // ---- the players' chains (HuntMind.Chains)
    /// <summary>One jerks at her. Now: a bolt is home, or she pulls at it with all of her (<see cref="DragonSign.Hard"/> less than 1); <see cref="DragonSign.At"/> is where it sits, <see cref="DragonSign.Way"/> goes to the thrower.</summary>
    Chained,
    /// <summary>Two of them tear her down. Sign: they hold her between them, for one breath. Now: the winches pull. Over: she strikes the ground at <see cref="DragonSign.At"/>, and ploughs through it along
    /// <see cref="DragonSign.Way"/>, so far as <see cref="DragonSign.Reach"/> says and for so many seconds.</summary>
    TornDown,
    /// <summary>She lies there and heaves against them. Only now.</summary>
    Bound,
    /// <summary>And tears herself free: the links go. Only now. Each that flies is one of <see cref="Links"/>.</summary>
    BreaksFree,
    /// <summary>A glowing link. Sign: it flies, <see cref="DragonSign.At"/> is where it comes down, <see cref="DragonSign.Way"/> all of its way there. Now: it is there.</summary>
    Links,
    /// <summary>One chain has burst at its post and comes back over the ground, from <see cref="DragonSign.At"/> along <see cref="DragonSign.Way"/>. Sign: in so many seconds. Now: it does, and is through in so many.</summary>
    Whips,
    /// <summary>A thrower. Sign: it wakes. Now: it shoots, that way. Over: it breaks.</summary>
    Harpoon,
}

/// <summary>Three moments of what she does. What only happens has only <see cref="Now"/>.</summary>
internal enum DragonPhase : byte { Sign, Now, Over }

/// <summary>One moment. It is said in the step of the server in which it is so.</summary>
/// <param name="At">Where it is, on the ground: where a blow comes down, where fire meets the ground, where her feet are. For <see cref="DragonDoes.Breath"/>: her mouth.</param>
/// <param name="Way">Where it goes, one metre long: a sweep to its side, a bite and fire ahead. Zero: nowhere.</param>
/// <param name="Reach">Metres around <paramref name="At"/> in which it hurts or is felt in full; for the breath: how far it reaches.</param>
/// <param name="Hard">0 to 1: how much of it there is. 1: her hardest.</param>
/// <param name="Seconds">In a sign: until it comes. Now: how long it goes on. Over: 0.</param>
/// <param name="Digs">A trench is dug there in the same moment (<see cref="HuntGround"/>): <paramref name="At"/> is on the ground as it was before.</param>
internal readonly record struct DragonSign(DragonDoes What, DragonPhase Phase, EntityId Body, WorldPosition At, Vector3 Way = default, float Reach = 0, float Hard = 1, float Seconds = 0, bool Digs = false);

/// <summary>Where on her a hit lands.</summary>
internal enum DragonLimb : byte { Head, Neck, Breast, Belly, Arm, Wing, Leg, Tail }

/// <summary>What hit her. <see cref="Lingers"/>: a fire or a poison from an earlier blow.</summary>
internal enum DragonWeapon : byte { Blade, Shot, Spell, Lingers }

/// <summary>One hit on her.</summary>
/// <param name="At">Where it struck her.</param>
/// <param name="By">Whose hit it is.</param>
/// <param name="Share">What it took of her full health.</param>
/// <param name="Counts">False: it did nothing to her, for now she can't be hurt.</param>
internal readonly record struct DragonStruck(EntityId Body, WorldPosition At, EntityId By, DragonLimb Part, DragonWeapon With, float Share, bool Counts);

/// <summary>A blow of hers that landed on somebody.</summary>
/// <param name="Way">Where it drives them, one metre long. Zero: nowhere.</param>
/// <param name="Share">What it took of their full health.</param>
/// <param name="Thrown">It takes them off their feet.</param>
internal readonly record struct DragonLanded(EntityId Body, EntityId On, DragonDoes What, Vector3 Way, float Share, bool Thrown);

/// <summary>Everything of a dragon that is seen and felt but isn't her body and her clips. Always called in the server's step.</summary>
internal interface IDragonShow
{
    void Does(in DragonSign sign);
    void Struck(in DragonStruck hit);
    /// <summary>In the same step as <see cref="Does"/>, after it.</summary>
    void Landed(in DragonLanded blow) { }
    /// <summary>Her fire cloud begins, in the step in which <see cref="DragonDoes.Belly"/> comes; and it is broken off, if she is struck out of it.</summary>
    void Cloud(in DragonCloud cloud) { }
    void CloudEnds(EntityId body) { }
    /// <summary>Somebody finishes her (<see cref="FinishScene"/>): said in every step from their first one towards her head on.</summary>
    /// <param name="at">The second of the scene; null while they are still on their way.</param>
    void Finishes(EntityId body, double? at) { }
    /// <summary>Once in every step in which there is a dragon, after everything else.</summary>
    void Step(double seconds);
    /// <summary>This one is gone, or somebody else's: nothing of it may be left.</summary>
    void Gone(EntityId body);
    /// <summary>After <see cref="Gone"/>, when it has gone to another sky (<see cref="LiveDragons.Give"/>): its look is looked after there from now on.</summary>
    void Handed(EntityId body) { }
    /// <summary>The world or the mod goes: nothing at all may be left.</summary>
    void Stop();
}

/// <summary>Nothing to see.</summary>
internal sealed class NoDragonShow : IDragonShow
{
    public void Does(in DragonSign sign) { }
    public void Struck(in DragonStruck hit) { }
    public void Step(double seconds) { }
    public void Gone(EntityId body) { }
    public void Stop() { }
}
