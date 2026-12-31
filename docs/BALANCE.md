# The horse's numbers and why

All of them are in `src/Balance.cs`. What the game's AI needs as fixed values stands in `blocks/creatures.json`; a test holds the two
together. A server changes damage and health with two factors in the settings, and what armour lets through with a table.

**The aim:** the horse helps and does not replace the rider's weapon. It breaks up a group, holds one foe up for a moment, and takes
about as many hits as its rider would. The rider still does the killing.

## Where the game's values come from

Measured on a test server (Kiln 0.2.0-dev.33.25). The formulas give the health
it showed for the game's Vukah: 119 at level 1, 417 at 10, 511 at 12, 1031 at 20.

| What | Formula |
|---|---|
| A player's hit with a good weapon of their level | `1.728 x int(1.5 L + 10) x (1 + L/100)^4` |
| Health of a creature | that hit `x (5 + 0.05 L) x` the creature's own health factor |
| Health of a player | `30 L + 100` |

The horse is made from the Vukah's AI and has its health factor, 1.2. Its level is its owner's, taken each time it comes out.

## Damage

One strike of the horse is `(7 + L) x (1 + L/100)^4`. That is the game's curve at two fifths of a player's hit, on purpose with the same
fourth power: a plain percentage per level is too strong at level 1 and at 40, or too weak in between.

| Level | Player's hit | Health of a foe | Rear (1.5) | Kick (1.0) | Trample (0.35 to 0.8) | Horse's health | Player's health |
|---|---|---|---|---|---|---|---|
| 10 | 63 | 348 | 37 | 25 | 9 to 20 | 417 | 400 |
| 12 | 76 | 426 | 45 | 30 | 10 to 24 | 512 | 460 |
| 15 | 97 | 556 | 58 | 38 | 13 to 31 | 667 | 550 |
| 20 | 143 | 860 | 84 | 56 | 20 to 45 | 1032 | 700 |
| 25 | 198 | 1239 | 117 | 78 | 27 to 62 | 1487 | 850 |

"Health of a foe" is a common one with health factor 1. All damage is blunt, before the foe's armour.

- **Rear and kick as often as they come** make about 18 % of a player who lands one hit a second.
- **Rear:** a tenth of a common foe's health to everyone in front, once in 7 seconds, and they stagger hard. It costs the rider 2.5
  seconds nearly at a stand, so it has to be worth it: the stagger is what it is for.
- **Kick:** one foe or two behind, once in 4 seconds. It is the way out when somebody comes from behind.
- **Trample:** little damage and a push, more of both the faster the horse is. One foe is hit once in 1.2 seconds, so circling in a
  crowd works but is slower than getting off and fighting.
- **Alone,** the horse rears once in 4 seconds and kicks only what stands behind it. That is a tenth to a seventh of its owner's
  damage. The fixed 45 in the block is right for level 12; the horse's damage factor makes it right for its own level.
  Its rear hits within 110 degrees to each side, which sounds like more than it is: Kiln measures from the horse's chest bone to the
  foe's, and a wolf that bites at the horse's breast has its chest right below the horse's or a little behind it, 85 to 105 degrees off.
  With 45 it missed every wolf nearer than 1.5 m, with 80 those that pressed against it. What stands behind the horse is the kick's.

## Times and reach

Measured on the clips by the anim lane (`models/footfalls.json`, from the horse's middle).

| Blow | Lands after | Lasts | Hooves come down | Reaches |
|---|---|---|---|---|
| Rear | 1.50 s | 2.50 s | 1.1 m ahead | 1.7 m around a point 1.6 m ahead: up to 3.3 m |
| Kick | 0.55 s | 1.45 s | 2.1 m behind | 1.6 m around a point 2.2 m behind: up to 3.8 m |
| Trample | at once | | | 1.5 m around the chest, 1.3 m ahead |

Both blows reach a little past the hooves, because the game measures to the middle of a foe and a foe is about half a metre thick.

## Gryphon and Fire Salamander

These are the numbers in the two mount descriptions, before gifts, care and armour. Damage at level 20 uses the same 56 per
strike as the horse. A player hitting once a second does 143.

| Move | Key | Strength | Damage at 20 | Wait | Stamina | Reach |
|---|---|---|---|---|---|---|
| Diving Strike | 1 in flight | 0.60 to 1.70 | 34 to 95 | 9 s | 16 % | 1.85 m around the talons, 1.55 m ahead, up to 2.65 m below |
| Talons | 1 on the ground | 1.05 | 59 | 4 s | 6 % | 1.65 m around a point 1.5 m ahead |
| Beak | 2 | 0.72 | 40 | 3 s | 4 % | 1.1 m around a point 1.86 m ahead |
| Bite or tail | 4, hold Back for the tail | 1.05 | 59 | 3.5 s shared | 6 % | 1.55 m around a point 2.75 m ahead or 2.8 m behind |
| Gryphon trample | Canter or gallop | 0.28 to 0.62 | 16 to 35 | 1.4 s per foe | | 1.4 m around the chest, 1.2 m ahead |
| Fire Salamander trample | Canter or gallop | 0.25 to 0.55 | 14 to 31 | 1.5 s per foe | | 1.45 m around the chest, 1.5 m ahead |

Hold the first key while looking at an enemy within 70 m and 10 degrees of the crosshair. A combat lock takes priority.
Release or pull back as the talons approach. They open after 0.12 s and rake for 0.34 s. Both feet make one hit on the target and each foe
within 1.85 m of it. A light foe can be thrown, a heavy one can stagger. The hit holds the flight for 0.08 s before a
0.62 s climb. Pull early and the claws miss. Leave it too late and the wings brake for 0.46 s and lose the speed.
The wait and stamina are paid on the press, even on a miss. The rider can still use talons on landing.

Damage rises with speed up to 36 m/s. The dive uses the ordinary drag and speed limit of the animal's own wings. It
adds no thrust to compete with the pegasus. The reward is a way through a tight group and enough speed to climb away.
Even a perfect pass every nine seconds averages under 11 damage a second per foe. The leopard's pounce does two
strikes every four seconds and needs no height.

At up to 3 m/s, the beak lands at 0.36 s, the bite and talons at 0.40 s and the tail at 0.42 s. Using both Gryphon attacks whenever ready gives at
most 28 damage a second, about 20 % of a player's. The Salamander has three other keys for heat, so its tail and bite
share the fourth and together give about 17 a second. The tail covers an attack from behind without turning first.
Beside their owner both animals use these ground blows. Under a rider they can also trample, reaching full damage at
12 and 10 m/s respectively. Both hit more lightly and less often than the horse on a run.

## What a horse is born with

`HorseNumbers` in `src/HorseGifts.cs` is the one place that turns a gift (0 to 1) into a factor. At 0.5 each factor is exactly 1: that is the horse
as it was before horses differed.

| Gift | Worst | Best | Why not more |
|---|---|---|---|
| Speed | 0.85 | 1.15 | a canter below 6.2 m/s trots and one from 8.8 m/s gallops: the clips are made for that range |
| Stamina | 0.70, recovery 0.85 | 1.50, recovery 1.25 | |
| Jump | 0.80 | 1.30 | measured on a lab server from a stand: 0.83 and 1.27 |
| Turning | 0.85 | 1.15 | at 1.15 a hoof slides 6 cm in the sharpest canter |
| Health | 0.75 | 1.40 | |
| Strength | 0.75 | 1.40 | |

A pegasus has a seventh gift, for flight, and in the air all but health count once more, with ranges of their own (`gifts.air` in `mounts/pegasus.json`,
`src/AirShares.cs`; `Wings.Of` puts them into the numbers it flies by). One with 0.5 everywhere flies by the very numbers of the file.

| Gift | In the air | Worst | Best |
|---|---|---|---|
| Speed | on its own power and with the boost; the end of a dive. At its own top speed each pays the same breath for the air (`AirPays`) | 0.86; 0.93 | 1.16; 1.10 |
| Stamina | nothing more: its bar and how fast it comes back are the same as on the ground | | |
| Jump | how high a take-off carries it, what a beat of its wings lifts. A beat that lifts more takes as much more breath (`BeatTakes`) | 0.85 | 1.25 |
| Turning | how tight it turns, how soon the next roll can come. The roll itself always takes as long: its clip counts on it | 0.85 | 1.15 |
| Strength | the push of the boost and of its first stroke | 0.80 | 1.25 |
| Flight | what a climb costs it in speed; how flat it glides | 0.90; 0.80 | 1.25 |

What comes of it, on Normal, with every gift at 0, 0.5 and 1 (`AirGiftsTests` writes it with `WARHORSE_FREEZE`):

| | Boosted, m/s | In a dive, m/s | Seconds on a full bar, boosting level | Metres climbed on it | Climbs, m/s | Metres a glide goes from 100 m up | Seconds for a full turn at 24 m/s |
|---|---|---|---|---|---|---|---|
| Poor | 26.7 | 41.9 | 26 | 120 | 7.5 | 966 | 4.3 |
| Average | 31.0 | 45.0 | 36 | 175 | 11.7 | 1204 | 3.7 |
| Legendary | 36.0 | 48.8 | 54 | 255 | 17.8 | 1504 | 3.2 |

Whoever only holds Sprint and forward runs dry, the best one just later, and whoever does nothing sinks. A good rider can stay up for as long as they like on Normal.

Speed counts for swimming too, and turning in the water. A pegasus gallops off after a landing at its own speed. A crash takes
nothing off its health unless the server switches that on (Riding, Crash harm); then it is a share of it, whatever its health gift is, and never
all of it: a dive faster than the average one's costs no more than that one.

Of a hundred horses dealt about 57 are common, 27 uncommon, 11 rare, 4 epic and one is legendary.

## Armour

What gets through of a hit (`HorseArmors.Hits`, and the server's table): none 1.25, hide 1.18, copper 1.12, bronze 1.06, steel 1, frostfang 0.92,
sunfeather 0.85, emberflight 0.78, the four legendary ones 0.72. Steel is 1 because every horse wore it before armour was an item. A horse with wings
never wore any, so it is at 1 with nothing on. Every armour that can be made fits it (the old colours of steel don't), and takes the same share off as
from any other horse: hide 1.18 / 1.25 = 0.94, emberflight 0.78 / 1.25 = 0.62, a legendary one 0.72 / 1.25 = 0.58.

A horse's health gift, its armour and the server's toughness multiply. The poorest bare horse takes 0.75 / 1.25 = 0.6 of what the horse of before did,
the best one in emberflight 1.40 / 0.78 = 1.8 times as much, and in a legendary armour 1.40 / 0.72 = 1.9 times.

## What legendary armour does for the rider

Small on purpose: nice to have, never a must (`src/ArmorPowers.cs`, `blocks/powers.json`). A status of 8 seconds, renewed every 3 while somebody sits in
the saddle, so it ends 5 to 8 seconds after they got off. All of these are first numbers from reading the game's data, not from playing.

- **Oathlight (`l1`, the paladin's):** 1 % of the rider's health every 2 seconds, in a fight too: from nearly dead to full in more than three minutes. The first comes 2 seconds
  after they sat down, and it wakes nobody who is down. The game's own regeneration is a number of points, the same for 100 health and for 2000, and it
  stops after each hit.
- **Spellbound (`l2`, the arch-mage's):** 6 points of mana regeneration. A player has 5 of their own, and the best single pieces of the game's gear give 5 to 7.
- **Hushblade (`l3`, the rogue's):** a creature notices rider and horse from two thirds of how far it sees, by day and by night. The Vukah sees 18 m by day: 12 m. One that
  already goes for them doesn't forget them. Whoever strikes, rider or horse, is seen as always for 10 seconds.
- **Shroudgrown (`l4`):** 120 seconds more of the most time in the Shroud. It raises the maximum: getting on inside the Shroud gives no time back.

## Health

- **Hits for its rider:** at level 10 horse and rider have the same health, so sitting up doubles what the two can take. Above that the
  horse has more, as creatures do.
- **Wounds close** after 12 seconds without a hit, 10 % a minute, and at the same rate at home. From nearly dead that is about ten
  minutes: a bad fight is felt, and nobody needs an item for it.
- **Helped up** after 4 seconds beside it, with 40 % of its health: enough to ride away, not to fight on.
- **Left lying** it rests 5 minutes and then can be called again, with 30 %, so helping it up is always the better way.

## Not measured

The formulas give the numbers before armour and resistances. How the horse feels in a real fight at each level is for a playtest; the
two factors in the settings are there for servers that see it differently.
