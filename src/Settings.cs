// SPDX-License-Identifier: MIT
// The mod's settings. The server's rules for horses (out/core/SETTINGS.md) are one config of sections, which Kiln's Settings page
// shows under captions and a joined player sees as the server's; the player's own choices are a second, client-side config. Kiln
// makes the form from the key names and the [Comment]s, so a key here is what a player reads.
#pragma warning disable KILNX033  // [Range(..., Unit)] is part of Kiln's in-game settings look (mod API 0.2.35)
using Kiln;

namespace WarHorse;

/// <summary>The server's rules, as they are saved (kiln/config/kiln-warhorse-server.json).</summary>
public class CommonSettings
{
    public TamingSettings Taming { get; set; } = new();
    public RidingSettings Riding { get; set; } = new();
    public FightingSettings Fighting { get; set; } = new();
    public DragonSettings Dragons { get; set; } = new();
    public CareSettings Care { get; set; } = new();
    public HealthSettings Health { get; set; } = new();
    public HornSettings Horn { get; set; } = new();
    public SoundSettings Sound { get; set; } = new();
    public EffectSettings Effects { get; set; } = new();
}

/// <summary>Register the mountain section only when the installed animals use it.</summary>
public sealed class HorseSettings : CommonSettings
{
    public MountainSettings Mountain { get; set; } = new();
}

public sealed class TamingSettings
{
    [Comment("Mounts live in the wild, and you have to tame your first one before you can make a War Horn. Off: anyone can make the horn, and everyone's first call brings them a horse."), Synced]
    public bool HorsesMustBeTamed { get; set; } = true;

    [Comment("How many mounts a player can own in this world. One of them is out at a time. A lower number takes no mount away from anyone."), Synced]
    [Range(1, 16, 1)]
    public int HorsesPerPlayer { get; set; } = 8;

    [Comment("How many wild mounts there are: the herds of horses, and all the other animals. They keep away from bases and villages, and are in the same places again tomorrow. With none nobody can find a first mount: an admin has to give it, or \"Horses must be tamed\" has to be off."), Synced]
    public WildHerdsAmount WildHerds { get; set; } = WildHerdsAmount.Some;

    [Comment("How hard it is to stay on a wild mount while it bucks."), Synced]
    public WildDifficulty StayingOn { get; set; } = WildDifficulty.Normal;

    [Comment("Players can hurt and kill wild mounts. Off: a wild mount that is hit takes no damage, but it still runs away."), Synced]
    public bool WildHorsesCanBeHurt { get; set; } = true;
}

/// <summary>Saved by name.</summary>
public enum WildHerdsAmount { None, Few, Some, Many }
/// <summary>Saved by name.</summary>
public enum WildDifficulty { Easy, Normal, Hard }

public sealed class MountainSettings
{
    [Comment("Climb steep natural ground (rock, earth, sand, snow, ice) by riding at it, and down again by riding over the edge."), Synced]
    public bool WallClimbing { get; set; } = true;

    // It had another name once and was off: whoever never touched it has it on now.
    [Comment("Wall Grip also works on walls that players build."), Synced]
    public bool WallGripOnBuildings { get; set; } = true;

    [Comment("Moving and resting near vents build up heat for mount moves."), Synced]
    public bool StoredHeat { get; set; } = true;

    [Comment("Spend heat to leave burning footprints."), Synced]
    public bool EmberTrail { get; set; } = true;

    [Comment("Spend heat to protect mount and rider from fire for a short time. Lava stays deadly."), Synced]
    public bool HeatShield { get; set; } = true;

    [Comment("Soar in rising air along ridges and above hot vents."), Synced]
    public bool RisingAirEnabled { get; set; } = true;

    [Comment("Brake near a ledge to catch it and rest."), Synced]
    public bool Perching { get; set; } = true;

    [Comment("Dive and rake a foe with your talons."), Synced]
    public bool DivingStrike { get; set; } = true;

    [Comment("Find wild mounts in dens and cool them down to tame them."), Synced]
    public bool WildDens { get; set; } = true;

    [Comment("Find wild mounts at nests and earn their trust in flight."), Synced]
    public bool WildNests { get; set; } = true;
}

public sealed class RidingSettings
{
    [Comment("Other players can ride your mount too."), Synced]
    public bool FriendsMayRide { get; set; }

    [Comment("While you ride, hits land on your mount first."), Synced]
    public bool HorseTakesYourHits { get; set; } = true;

    [Comment("Each legendary armor helps whoever is in the saddle a little: it heals, brings mana back faster, lets enemies notice you later, or gives you more time in the Shroud. Off: it only protects your mount."), Synced]
    public bool ArmourPowers { get; set; } = true;

    [Comment("Galloping takes a mount's breath. When it has none left it slows down until enough of it is back. Off: it can gallop for as long as you like, and there is no stamina bar."), Synced]
    public bool HorsesGetTired { get; set; } = true;

    [Comment("How long a rested mount can gallop."), Synced]
    [Range(5, 120, 1, Unit = "s")]
    public double GallopTime { get; set; } = 25;

    [Comment("How long an exhausted mount needs until it is rested again, standing or at a walk. At a canter it takes twice as long."), Synced]
    [Range(3, 60, 1, Unit = "s")]
    public double TimeToRecover { get; set; } = 12;

    [Comment("How hard it is to stay up on a pegasus. Normal: flying on its own strength tires it, a dive at speed gives it a good part of its breath back, and gliding a little. Relaxed: being fast is enough to recover. Demanding: everything costs more, and only a real dive gives breath back, half as much."), Synced]
    public FlightStamina FlightStamina { get; set; } = FlightStamina.Normal;

    [Comment("How a flying pegasus moves. Blended: it leans and beats its wings the way it flies. Simple: only the plain moves, if the blended ones look wrong or stand still on your screen."), Synced]
    public FlightLooks FlightAnimation { get; set; } = FlightLooks.Blended;

    [Comment("How a fast pegasus or dragon rolls once round to the side. Double Tap: tap left or right twice. Dodge Roll: press Dodge Roll while you hold left or right. Both: either of them. Off: neither."), Synced]
    public BarrelRoll BarrelRoll { get; set; } = BarrelRoll.Both;

    // Its older key was on by default and never did anything, so what a file still has under that one doesn't count.
    [Comment("On: a pegasus that flies hard into the ground gets hurt, the harder, the more, and straight down at full speed nearly to death. Its rider doesn't. Off: it only needs a moment to get up."), Synced]
    public bool CrashHarm { get; set; }

    [Comment("On: your mount hops low ledges, nudges past small obstacles and slows down before walls and cliffs while you ride or it follows you. Off: it goes straight where steered."), Synced]
    public bool AutoPathing { get; set; } = true;

    [Comment("How much deep snow and mud slow a ridden mount, in percent. 0: no slowdown, 100: normal for each animal, 200: twice the loss."), Synced]
    [Range(0, 200, 25, Unit = "%")]
    public int SlowedBySnowAndMud { get; set; } = 100;
}

/// <summary>What flying costs a pegasus and what gives it its breath back.</summary>
public enum FlightStamina { Relaxed, Normal, Demanding }

/// <summary>How a pegasus is shown in the air.</summary>
public enum FlightLooks { Blended, Simple }

/// <summary>What a rider presses for a barrel roll.</summary>
public enum BarrelRoll { Both, DoubleTap, DodgeRoll, Off }

public sealed class FightingSettings
{
    [Comment("A mount or dragon nobody rides attacks what hurts you or what you hit."), Synced]
    public bool HorseDefendsYou { get; set; } = true;

    [Comment("How hard a mount hits when it tramples, rears, kicks or uses a move of its own: 1 is normal, 2 is twice as hard, 0 is no damage."), Synced]
    [Range(0, 5, 0.1)]
    public double HorseDamage { get; set; } = 1;
}

/// <summary>What dragons break, dig and fell. Saved by name.</summary>
public enum FireDestroys { Nothing, WildAndRuins, AlsoBases }

public sealed class DragonSettings
{
    [Comment("Dragons fly over the Shroud and burn its creatures. How often one comes: Rare, after 2 to 3 hours that a player has spent near the Shroud; Often, after about one hour; Off, never. Off while one is there: it flies away."), Synced]
    public WildDragonsAmount WildDragons { get; set; } = WildDragonsAmount.Rare;

    [Comment("Whether dragons dive at players too. Yes: now and then, and they roar first. When Attacked: only at whoever hurts them. No: never, and their fire hurts no player. They always leave players alone who are below level 10, at a base, under a roof or near the place where new characters begin."), Synced]
    public DragonsHuntPlayers DragonsHuntPlayers { get; set; } = DragonsHuntPlayers.Yes;

    [Comment("How hard it is to tame a dragon on its back: how much time there is for each key, how many right ones it takes, and how often you may slip."), Synced]
    public WildDifficulty TamingADragon { get; set; } = WildDifficulty.Normal;

    [Comment("How much health wild dragons have, those that come by themselves and those you lure into a trap. Easy: two thirds of the usual. Hard: half as much again. It counts for the next one that comes."), Synced]
    public WildDifficulty DragonHealth { get; set; } = WildDifficulty.Normal;

    [Comment("How hard wild dragons hit, those that come by themselves and those you lure into a trap. Easy: about two thirds of the usual. Hard: nearly half as much again."), Synced]
    public WildDifficulty DragonDamage { get; set; } = WildDifficulty.Normal;

    [Comment("How big tamed dragons are, in percent. A new number changes those that are out at once."), Synced]
    [Range(OwnNumbers.SizeLeast, OwnNumbers.SizeMost, 1)]
    public int TamedDragonSize { get; set; } = 100;

    [Comment("What dragons destroy. Nothing: ground, walls, trees and rocks all stay, in the fight at a trap too. Wild And Ruins: outside bases, the fire of a player's dragon digs up the ground, breaks walls and fells trees, and a dragon at a trap tears up the clearing with all its blows. The ground is whole again after the server's next restart. Also Bases: the same in bases, and there the holes stay. A player's dragon does it where its rider may build: somebody else's base is then safe only if the server's groups or its list of members keep that rider out. A dragon at a trap does it in every base the fight reaches. Dragons that come by themselves only fell trees, with Also Bases in every base too. Protected places are always safe."), Synced]
    public FireDestroys WhatFireDestroys { get; set; } = FireDestroys.WildAndRuins;
}

public sealed class CareSettings
{
    [Comment("Mounts get hungry, thirsty and tired while they are out with you, and recover at home or when you care for them. Off: no needs at all, stats stay as they are, while places and life at home stay."), Synced]
    public bool MountsNeedCare { get; set; } = true;

    [Comment("Mounts get hungry while out with you. Low food lowers health and strength."), Synced]
    public bool MountsNeedFood { get; set; } = true;

    [Comment("Mounts get thirsty while out with you. Low water lowers stamina and how fast it recovers."), Synced]
    public bool MountsNeedWater { get; set; } = true;

    [Comment("Mounts get tired while out with you, twice as fast at a gallop. Low rest lowers speed, jump and flight speed."), Synced]
    public bool MountsNeedRest { get; set; } = true;

    [Comment("How fast mounts get hungry, thirsty and tired, in percent of normal."), Synced]
    [Range(25, 400, 5, Unit = "%")]
    public int HowFastTheyNeedIt { get; set; } = CareNumbers.DefaultRatePercent;

    [Comment("How far stats can fall when a need reaches zero, in percent."), Synced]
    [Range(0, 60, 5, Unit = "%")]
    public int HowFarStatsCanFall { get; set; } = CareNumbers.DefaultMaxDropPercent;

    [Comment("Extra stats when all active needs are above 80%, in percent."), Synced]
    [Range(0, 20, 1, Unit = "%")]
    public int WellCaredForBonus { get; set; } = CareNumbers.DefaultWellCaredBonusPercent;

    [Comment("How many hours of travel until food goes from full to empty."), Synced]
    [Range(0.5, 24, 0.5, Unit = "h")]
    public double FoodLastsHours { get; set; } = CareNumbers.DefaultFoodHours;

    [Comment("How many hours of travel until water goes from full to empty."), Synced]
    [Range(0.5, 24, 0.5, Unit = "h")]
    public double WaterLastsHours { get; set; } = CareNumbers.DefaultWaterHours;

    [Comment("How many hours of travel until rest goes from full to empty. Galloping counts double."), Synced]
    [Range(0.5, 24, 0.5, Unit = "h")]
    public double RestLastsHours { get; set; } = CareNumbers.DefaultRestHours;

    [Comment("How many minutes at a sheltered place bring rest from empty to full. Without a roof it rises at the same speed up to 70%."), Synced]
    [Range(1, 60, 1, Unit = "min")]
    public double RestAtHomeMinutes { get; set; } = CareNumbers.DefaultRestAtHomeMinutes;

    [Comment("Minimum percent every need comes back with when a mount is sent home without a place."), Synced]
    [Range(0, 100, 5, Unit = "%")]
    public int HomeWithoutPlaceFloor { get; set; } = CareNumbers.DefaultNoPlaceFloorPercent;

    [Comment("How far from a mount's place a feed or water trough still serves it."), Synced]
    [Range(4, 48, 1, Unit = "m")]
    public double TroughReachMeters { get; set; } = CareNumbers.DefaultTroughReachMeters;

    [Comment("On: a mount whose need stays at zero too long while out runs away and has to be found and fed back. Off: it only gets weaker."), Synced]
    public bool MountsCanRunAway { get; set; }

    [Comment("How many minutes of play at zero a mount waits before running away."), Synced]
    [Range(5, 120, 1, Unit = "min")]
    public double HowLongUntilItRunsAway { get; set; } = CareNumbers.DefaultRunAwayMinutes;

    [Comment("On: a mount left behind goes home to its stable by itself. Off: one left behind stays where it is."), Synced]
    public bool MountsGoHomeByThemselves { get; set; } = true;

    [Comment("Beyond this distance, the wait before going home begins."), Synced]
    [Range(50, 500, 10, Unit = "m")]
    public double HowFarYouCanLeaveIt { get; set; } = CareNumbers.DefaultLeaveHomeMeters;

    [Comment("Mounts with a place stand and live there while a player is nearby. Off: home works as before with no bodies, and the pieces stay as furniture."), Synced]
    public bool MountsLiveAtTheirPlace { get; set; } = true;

    [Comment("At most this many mounts stand at home around one place in the world at once. Beyond that, the ones farthest away wait out of sight."), Synced]
    [Range(0, 24, 1)]
    public int MountsAtHomeAroundOnePlace { get; set; } = CareNumbers.DefaultHomeBodyCap;

    [Comment("Seconds a mount can stay out of reach before it goes home."), Synced]
    [Range(10, 600, 5, Unit = "s")]
    public int SecondsBeforeGoingHome { get; set; } = (int)CareNumbers.LeaveHomeDelaySeconds;

    [Comment("How close you need to be to see mounts at home."), Synced]
    [Range(30, 120, 5, Unit = "m")]
    public int HomeLoadMeters { get; set; } = (int)CareNumbers.HomeLoadRadius;

    [Comment("Mounts disappear past this distance, at least 5 meters beyond where they appear."), Synced]
    [Range(40, 200, 5, Unit = "m")]
    public int HomeUnloadMeters { get; set; } = (int)CareNumbers.HomeUnloadRadius;

    [Comment("How far a runaway travels at least, if it can find safe ground."), Synced]
    [Range(100, 600, 25, Unit = "m")]
    public int RunawayMinMeters { get; set; } = (int)CareNumbers.RunAwayMinDistance;

    [Comment("How far a runaway travels at most. A lower value uses the minimum distance."), Synced]
    [Range(150, 1200, 25, Unit = "m")]
    public int RunawayMaxMeters { get; set; } = (int)CareNumbers.RunAwayMaxDistance;

    [Comment("How far from the map marker to look for a runaway."), Synced]
    [Range(50, 250, 5, Unit = "m")]
    public int SearchAreaMeters { get; set; } = (int)CareNumbers.RunAwayMapCircleRadius;

    [Comment("Below this level, a need lowers stats and its icon appears while riding."), Synced]
    [Range(25, 75, 5, Unit = "%")]
    public int StatsFallBelow { get; set; } = (int)(CareNumbers.DegradeBelow * 100);

    [Comment("Every active bar must be above this level to earn the bonus."), Synced]
    [Range(75, 95, 5, Unit = "%")]
    public int WellCaredAbove { get; set; } = (int)(CareNumbers.WellCaredAbove * 100);

    [Comment("Below this level, the icon pulses and you get a warning if mounts can run away."), Synced]
    [Range(5, 25, 5, Unit = "%")]
    public int UrgentBelow { get; set; } = (int)(CareNumbers.PulseBelow * 100);

    [Comment("At 2, galloping or flying hard uses up rest twice as fast."), Synced]
    [Range(1, 5, 0.25)]
    public double GallopRestMultiplier { get; set; } = CareNumbers.GallopRestMultiplier;

    [Comment("How far rest can recover at an uncovered bed."), Synced]
    [Range(0, 100, 5, Unit = "%")]
    public int UnshelteredRestLimit { get; set; } = (int)(CareNumbers.RestUnshelteredCap * 100);

    [Comment("How far rest can recover while a mount waits away from home."), Synced]
    [Range(0, 100, 5, Unit = "%")]
    public int StayRestLimit { get; set; } = (int)(CareNumbers.RestStayCap * 100);

    [Comment("Minutes before a neglected mount leaves when you get the last warning."), Synced]
    [Range(1, 5, 1, Unit = "min")]
    public int FinalWarningMinutes { get; set; } = (int)(CareNumbers.RunAwayFinalWarningSeconds / 60);

    [Comment("How long a mount told to stay waits before resting."), Synced]
    [Range(5, 300, 5, Unit = "s")]
    public int StayRestSeconds { get; set; } = (int)CareNumbers.StayRestAfterSeconds;

    [Comment("Minutes after the order to stay before a resting mount lies down during the day."), Synced]
    [Range(1, 30, 1, Unit = "min")]
    public int StayLieMinutes { get; set; } = (int)(CareNumbers.StayLieAfterSeconds / 60);

    [Comment("Off: mounts stand bare at home without their armor so they can lie down and sleep cleanly; their armor stays saved and comes back as soon as you call them. On: they keep their armor at home and nap standing up unless their armor is shallow enough to lie down in."), Synced]
    public bool MountsWearTheirArmorAtHome { get; set; }

    [Comment("Mounts with a place can be set to stroll around the yard by day and meet each other. Off: the switch is hidden and all mounts stay in their place."), Synced]
    public bool MountsMayWanderAtHome { get; set; } = true;

    [Comment("How far from its place a wandering mount may stroll around the yard by day."), Synced]
    [Range(5, 40, 1, Unit = "m")]
    public double HomeWanderMeters { get; set; } = CareNumbers.DefaultHomeWanderMeters;
}

public sealed class HealthSettings
{
    [Comment("How much a mount can take: 1 is normal, at 2 each hit costs it half as much. The health you see stays the same."), Synced]
    [Range(0.25, 5, 0.25)]
    public double HorseToughness { get; set; } = 1;

    [Comment("How much of a hit reaches a mount, by what it wears. The first number is for a horse without armor, then come the seven armors from hide to ember, and the last one is for the four legendary armors. 1 is all of it, 0.5 is half."), Synced]
    [Range(0.1, 3, 0.01)]
    public List<double> HitsThroughHorseArmor { get; set; } = [.. HorseArmors.Hits];

    [Comment("How much of its health a mount gets back each minute out of a fight."), Synced]
    [Range(0, 100, 1, Unit = "%")]
    public double HealingPerMinute { get; set; } = 10;

    [Comment("How long you stand beside a fallen mount to help it up."), Synced]
    [Range(1, 30, 1, Unit = "s")]
    public double HelpUpTime { get; set; } = 4;

    [Comment("How much health a mount has after you helped it up."), Synced]
    [Range(10, 100, 5, Unit = "%")]
    public double HealthAfterHelp { get; set; } = 40;

    [Comment("How long a fallen mount rests before you can call it again."), Synced]
    [Range(0, 60, 1, Unit = "min")]
    public double RestTime { get; set; } = 5;

    [Comment("How much health a mount has when it comes back after resting."), Synced]
    [Range(10, 100, 5, Unit = "%")]
    public double HealthAfterRest { get; set; } = 30;
}

public sealed class HornSettings
{
    [Comment("How long you have to wait between two calls."), Synced]
    [Range(0, 60, 1, Unit = "s")]
    public double WaitBetweenCalls { get; set; } = 3;
}

public sealed class SoundSettings
{
    [Comment("How loud the War Horn, a mount's calls, its saddle and its blows are for everyone. Its steps stay as they are: each player's own volume sliders turn them down."), Synced]
    [Range(0, 100, 5, Unit = "%")]
    public int HorseCallsAndHornVolume { get; set; } = 100;
}

public sealed class EffectSettings
{
    [Comment("How much fire, sparks and dirt everyone sees when a mount comes, goes, falls, gets up or hits something: all of it, half, or none. The dust under its feet and its breath always stay."), Synced]
    public EffectsAmount HorseEffects { get; set; } = EffectsAmount.Full;
}

/// <summary>One player's own choices (kiln/config/kiln-warhorse-client.json).</summary>
public sealed class PlayerSettings
{
    [Comment("Shows the keys for riding on your screen during your first few rides."), Personal("only changes what you see")]
    public bool ShowRidingTips { get; set; } = true;

    [Comment("Shows how your mount is: its health and stamina while you ride, and what it is doing while it is near you. Off: you see nothing of that on your screen."), Personal("only changes what you see")]
    public bool ShowHorseOnScreen { get; set; } = true;

    [Comment("How much of a pegasus's speed and a dragon's weight you feel on your own screen. Full: the view widens as you get faster, leans into turns and moves with the wing beats, and the air rushes past you. Your view also shakes when a dragon strikes near you, trembles with her steps and is knocked aside when she hits you. Calm: only a little of that, for anyone who gets motion sick. Off: none of it."), Personal("only changes what you see")]
    public FlightFeel FlightFeel { get; set; } = FlightFeel.Full;

    [Comment("On the ground, Full pulls the camera back as you speed up and lets you feel each stride and landing. Soft only widens the view a little and pulls back gently. Off keeps the view steady."), Personal("only changes what you see")]
    public RideFeel RideFeel { get; set; } = RideFeel.Full;

    [Comment("While you tame a dragon in the air, the view changes for a moment now and then, as in a film. All: every time. Few: only at the beginning and at the end. None: you always look over the dragon from behind. With All and Few, the last dive in a fight with her also plays as a film shot for a little over seven seconds: it starts while she is still on the ground, follows her up to the top of the dive, and ends six seconds before she strikes. Nothing hurts you meanwhile, and Jump or Dodge gives you your own view back at once."), Personal("only changes what you see")]
    public CinemaShots DragonCinemaShots { get; set; } = CinemaShots.All;

    [Comment("While a dragon fights within 40 meters of you, your camera stands a little farther back and higher, so that you see her wings. It comes back while you aim a bow or a staff, ride or are in a menu. Off: the game's own view all the time, also during her last dive."), Personal("only changes what you see")]
    public bool DragonFightCamera { get; set; } = true;

    [Comment("A bright flash fills your screen when a dragon crashes into the ground out of the sky. Off: no flash, your screen only gets dark for a moment and then warm, there is no lightning in the red sky at the end of a fight, and what falls out of it strikes less brightly."), Personal("only changes what you see")]
    public bool BrightFlashes { get; set; } = true;

    [Comment("Plays the mod's own music while you fight a dragon at a trap, tame it in the air, or tame a pegasus. It follows what happens. The game's own music is silent meanwhile and comes back afterwards. How loud it is, the game's own music volume says. Off: you hear the game's music as ever."), Personal("only changes what you hear")]
    public bool RidersMusic { get; set; } = true;

    [Comment("Gives you much more time for each key while you tame a dragon, and one more slip (on Easy you already have it). The dragon doesn't ask for two keys in quick succession then."), Personal("only changes how long your own keys wait")]
    public bool MoreTimeForDragonKeys { get; set; }

    [Comment("The quick keys of every taming are done for you, on the back of a wild mount and on a wild dragon. For anyone who can't press keys quickly. You still see each sign and how the animal tries to throw you off, but nothing you press counts then, except the key to let go. Finding an animal, winning its trust and the fight with a dragon stay as they are."), Personal("only changes who answers the signs you see")]
    public bool TameWithoutQuickKeys { get; set; }

    [Comment("Shows a small picture beside your mount's bars while riding when it needs food, water or rest."), Personal("only changes what you see")]
    public bool ShowWhatMyMountNeeds { get; set; } = true;
}

/// <summary>The server's rules under the names the rest of the mod reads. Each read is the current value of the settings file, so a
/// change needs no restart. Setting a value changes the file's object (tests, and nothing else).</summary>
internal sealed class HorseRules
{
    private readonly Func<CommonSettings> _values;

    public HorseRules() : this(new HorseSettings()) { }

    public HorseRules(HorseSettings values) : this(() => values) { }

    public HorseRules(Func<CommonSettings> values) => _values = values;

    public bool HorsesMustBeTamed { get => _values().Taming.HorsesMustBeTamed; set => _values().Taming.HorsesMustBeTamed = value; }
    public int HorsesPerPlayer { get => _values().Taming.HorsesPerPlayer; set => _values().Taming.HorsesPerPlayer = value; }
    /// <summary>The share of the map's squares that have a herd, where horses like it best.</summary>
    public double WildHerds => _values().Taming.WildHerds switch
    {
        WildHerdsAmount.None => 0,
        WildHerdsAmount.Few => 0.3,
        WildHerdsAmount.Many => 1,
        _ => 0.6,
    };
    /// <summary>The factor on what a mistake costs while it bucks.</summary>
    public double WildHard => _values().Taming.StayingOn switch
    {
        WildDifficulty.Easy => 0.7,
        WildDifficulty.Hard => 1.3,
        _ => 1,
    };
    public bool WildCanBeHurt { get => _values().Taming.WildHorsesCanBeHurt; set => _values().Taming.WildHorsesCanBeHurt = value; }
    public bool FriendsMayRide { get => _values().Riding.FriendsMayRide; set => _values().Riding.FriendsMayRide = value; }
    public bool HorseDefendsOwner { get => _values().Fighting.HorseDefendsYou; set => _values().Fighting.HorseDefendsYou = value; }
    public bool HorseTakesRidersHits { get => _values().Riding.HorseTakesYourHits; set => _values().Riding.HorseTakesYourHits = value; }
    public bool ArmorPowers { get => _values().Riding.ArmourPowers; set => _values().Riding.ArmourPowers = value; }
    public bool HorsesTire { get => _values().Riding.HorsesGetTired; set => _values().Riding.HorsesGetTired = value; }
    public double GallopSeconds { get => _values().Riding.GallopTime; set => _values().Riding.GallopTime = value; }
    public double RecoverSeconds { get => _values().Riding.TimeToRecover; set => _values().Riding.TimeToRecover = value; }
    public FlightStamina FlightStamina { get => _values().Riding.FlightStamina; set => _values().Riding.FlightStamina = value; }
    public bool PlainFlight { get => _values().Riding.FlightAnimation == FlightLooks.Simple; set => _values().Riding.FlightAnimation = value ? FlightLooks.Simple : FlightLooks.Blended; }
    public BarrelRoll BarrelRoll { get => _values().Riding.BarrelRoll; set => _values().Riding.BarrelRoll = value; }
    public bool CrashHarm { get => _values().Riding.CrashHarm; set => _values().Riding.CrashHarm = value; }
    public bool AutoPathing { get => _values().Riding.AutoPathing; set => _values().Riding.AutoPathing = value; }
    public int SlowedBySnowAndMud { get => _values().Riding.SlowedBySnowAndMud; set => _values().Riding.SlowedBySnowAndMud = value; }
    public double DamageFactor { get => _values().Fighting.HorseDamage; set => _values().Fighting.HorseDamage = value; }
    private DragonRules _dragons = new();
    public DragonRules Dragons => _values().Dragons is { } set && (set.WildDragons, set.DragonsHuntPlayers, set.DragonHealth, set.DragonDamage) != (_dragons.Amount, _dragons.Hunt, _dragons.Health, _dragons.Damage)
        ? _dragons = new() { Amount = set.WildDragons, Hunt = set.DragonsHuntPlayers, Health = set.DragonHealth, Damage = set.DragonDamage } : _dragons;
    /// <summary>How hard the ride on a wild one is.</summary>
    public WildDifficulty DragonHard => _values().Dragons?.TamingADragon ?? WildDifficulty.Normal;
    /// <summary>In percent of the size they are made in.</summary>
    public int DragonSize { get => _values().Dragons?.TamedDragonSize ?? 100; set => (_values().Dragons ??= new()).TamedDragonSize = value; }
    public FireDestroys FireDestroys => _values().Dragons?.WhatFireDestroys ?? FireDestroys.WildAndRuins;
    public double HealthFactor { get => _values().Health.HorseToughness; set => _values().Health.HorseToughness = value; }
    /// <summary>By the armour's tier, 0 for nothing on. A number that the file doesn't have is the usual one.</summary>
    public double HitsThroughArmor(int tier) =>
        _values().Health.HitsThroughHorseArmor is { } hits && tier >= 0 && tier < hits.Count && hits[tier] > 0 ? hits[tier]
        : tier >= 0 && tier < HorseArmors.Hits.Count ? HorseArmors.Hits[tier] : 1;
    public double HealPerMinutePercent { get => _values().Health.HealingPerMinute; set => _values().Health.HealingPerMinute = value; }
    public double ReviveSeconds { get => _values().Health.HelpUpTime; set => _values().Health.HelpUpTime = value; }
    public double ReviveHealthPercent { get => _values().Health.HealthAfterHelp; set => _values().Health.HealthAfterHelp = value; }
    public double RestMinutes { get => _values().Health.RestTime; set => _values().Health.RestTime = value; }
    public double RestHealthPercent { get => _values().Health.HealthAfterRest; set => _values().Health.HealthAfterRest = value; }
    public double CallCooldownSeconds { get => _values().Horn.WaitBetweenCalls; set => _values().Horn.WaitBetweenCalls = value; }
    public int SoundVolume { get => _values().Sound.HorseCallsAndHornVolume; set => _values().Sound.HorseCallsAndHornVolume = value; }
    public EffectsAmount EffectsAmount { get => _values().Effects.HorseEffects; set => _values().Effects.HorseEffects = value; }

    internal RisingAir RisingAir { get; } = new();
    internal Vents Vents { get; } = new();
    private readonly MountainSettings _unused = new();
    private MountainSettings Mountain => _values() is HorseSettings all ? all.Mountain ??= new() : _unused;
    public bool WallClimbing { get => Mountain.WallClimbing; set => Mountain.WallClimbing = value; }
    public bool ClimbBuiltWalls { get => Mountain.WallGripOnBuildings; set => Mountain.WallGripOnBuildings = value; }
    public bool StoredHeat { get => Mountain.StoredHeat; set => Mountain.StoredHeat = value; }
    public bool EmberTrail { get => Mountain.EmberTrail; set => Mountain.EmberTrail = value; }
    public bool HeatShield { get => Mountain.HeatShield; set => Mountain.HeatShield = value; }
    public bool RisingAirEnabled { get => Mountain.RisingAirEnabled; set => Mountain.RisingAirEnabled = value; }
    public bool Perching { get => Mountain.Perching; set => Mountain.Perching = value; }
    public bool DivingStrike { get => Mountain.DivingStrike; set => Mountain.DivingStrike = value; }
    public bool WildDens { get => Mountain.WildDens; set => Mountain.WildDens = value; }
    public bool WildNests { get => Mountain.WildNests; set => Mountain.WildNests = value; }

    internal CareSettings CareSection => _values().Care ??= new();
    public bool MountsNeedCare { get => CareSection.MountsNeedCare; set => CareSection.MountsNeedCare = value; }
    public bool MountsNeedFood { get => CareSection.MountsNeedFood; set => CareSection.MountsNeedFood = value; }
    public bool MountsNeedWater { get => CareSection.MountsNeedWater; set => CareSection.MountsNeedWater = value; }
    public bool MountsNeedRest { get => CareSection.MountsNeedRest; set => CareSection.MountsNeedRest = value; }
    public int CareRatePercent { get => CareSection.HowFastTheyNeedIt; set => CareSection.HowFastTheyNeedIt = value; }
    public int CareMaxDropPercent { get => CareSection.HowFarStatsCanFall; set => CareSection.HowFarStatsCanFall = value; }
    public int CareWellCaredBonusPercent { get => CareSection.WellCaredForBonus; set => CareSection.WellCaredForBonus = value; }
    public double CareFoodHours { get => CareSection.FoodLastsHours; set => CareSection.FoodLastsHours = value; }
    public double CareWaterHours { get => CareSection.WaterLastsHours; set => CareSection.WaterLastsHours = value; }
    public double CareRestHours { get => CareSection.RestLastsHours; set => CareSection.RestLastsHours = value; }
    public double CareRestAtHomeMinutes { get => CareSection.RestAtHomeMinutes; set => CareSection.RestAtHomeMinutes = value; }
    public int CareNoPlaceFloorPercent { get => CareSection.HomeWithoutPlaceFloor; set => CareSection.HomeWithoutPlaceFloor = value; }
    public double CareTroughReachMeters { get => CareSection.TroughReachMeters; set => CareSection.TroughReachMeters = value; }
    public bool MountsCanRunAway { get => CareSection.MountsCanRunAway; set => CareSection.MountsCanRunAway = value; }
    public double CareRunAwayMinutes { get => CareSection.HowLongUntilItRunsAway; set => CareSection.HowLongUntilItRunsAway = value; }
    public bool MountsGoHomeByThemselves { get => CareSection.MountsGoHomeByThemselves; set => CareSection.MountsGoHomeByThemselves = value; }
    internal int ReturnDelaySeconds => Math.Clamp(CareSection.SecondsBeforeGoingHome, 10, 600);
    public double CareLeaveHomeMeters { get => CareSection.HowFarYouCanLeaveIt; set => CareSection.HowFarYouCanLeaveIt = value; }
    public bool MountsLiveAtTheirPlace { get => CareSection.MountsLiveAtTheirPlace; set => CareSection.MountsLiveAtTheirPlace = value; }
    public int MountsAtHomeCap { get => CareSection.MountsAtHomeAroundOnePlace; set => CareSection.MountsAtHomeAroundOnePlace = value; }
    public bool MountsWearArmorAtHome { get => CareSection.MountsWearTheirArmorAtHome; set => CareSection.MountsWearTheirArmorAtHome = value; }
    public bool MountsMayWanderAtHome { get => CareSection.MountsMayWanderAtHome; set => CareSection.MountsMayWanderAtHome = value; }
    public double HomeWanderMeters { get => CareSection.HomeWanderMeters; set => CareSection.HomeWanderMeters = value; }
    internal CareRules Care => CareRules.From(this);
}

internal static class Settings
{
    /// <summary>The server's rules. Before <see cref="Register"/> (tests, a client that never registered) the defaults.</summary>
    internal static HorseRules Rules { get; set; } = new();

    private static Func<PlayerSettings> _player = static () => new PlayerSettings();

    private static Action<int>? _keepsDragonSize;
    /// <summary>An admin's command changes this one rule, in the file too. Tick thread.</summary>
    internal static void KeepsDragonSize(int percent)
    {
        if (_keepsDragonSize is { } keeps) keeps(percent);
        else Rules.DragonSize = percent;
    }

    /// <summary>This player's own choices, as they are now. Any thread.</summary>
    internal static PlayerSettings Player => _player();

    /// <summary>Makes both config files. Tick thread, from the mod's load.</summary>
    internal static void Register()
    {
        if (HasMountainSettings) RegisterRules<HorseSettings>();
        else RegisterRules<CommonSettings>();
        var player = Config.Register<PlayerSettings>(ConfigKind.Client);
        var mine = player.Value;
        _player = () => mine;
    }

    internal static bool HasMountainSettings => Mounts.All.Any(m => m.Clings != null || m.Heat != null ||
        m.Perches != null || m.Strikes != null || m.Air?.Soaring != null || m.Wild?.Cools != null || m.Wild?.Nests != null);

    private static void RegisterRules<T>() where T : CommonSettings, new()
    {
        var server = Config.Register<T>(ConfigKind.Server);
        // Kiln changes both objects where they are, and wants to be asked for them on this thread. What draws reads them on others: it has them from here.
        var live = server.Value;
        Rules = new HorseRules(() => live);
        _keepsDragonSize = percent => server.Set($"{nameof(HorseSettings.Dragons)}.{nameof(DragonSettings.TamedDragonSize)}", percent);
    }

    internal static void Reset()
    {
        Rules = new HorseRules();
        _keepsDragonSize = null;
        _player = static () => new PlayerSettings();
    }
}
