# Riders of Embervale

Tame a wild animal of Embervale, call it from your stable, and it comes to carry you. There are six to win, from the horse on open grass to the turtle that
looks like an island, and a very rare pegasus. Above them all is the dragon. It is a Kiln mod, for playing alone and with friends.

Two more, the Fire Salamander and the Gryphon, come in a download of their own: [Riders of Embervale: Heights](#heights-fire-salamander-and-gryphon).

## Install

This is a beta. **Back up your world first.**

Riders of Embervale needs **Kiln 0.2.0-dev.33.46** or newer in the 0.2 series, or **Kiln 1.0.3-beta.1** or newer, on the server **and** in the game of every player who joins.

Your mounts, with their names, armor and health, are saved with your character in this world. The mod speaks English, French and German, and every player
reads their own game's language.

The Kiln Launcher tells you when a newer version is out.

### Playing alone, or hosting for friends

Your own game is the server.

1. Drop the Riders of Embervale file into the Library of the Kiln Launcher and add it to your profile.
2. Wait until the launcher has prepared the mod's files. That takes some minutes the first time.
3. Press **Play**. Friends who join do the same.

**With Heights:** add its file as well, in the same way. Everyone who plays together needs both files.

### A dedicated server

1. Stop the server.
2. Copy the mod's file into the server's `kiln/mods/` folder, by hand or with the launcher's server pages. With Heights, copy that file too.
3. Start the server from the Kiln Launcher, or with Kiln's own tool for servers on Linux. It prepares the mod's files by itself before the game runs. The first time takes some minutes, and
   it needs Python 3.10 or newer on that computer. After an update of the mod or the game it does this again.

**If you start the server's program yourself,** prepare the files by hand first, with the server stopped, and again after every update of the mod or of the game:

```
kiln cook <server folder>/kiln/mods/<the mod's file>.kiln --game <server folder> --force
```

Do this for each of the two files if you use Heights. The `kiln` program (`kiln.exe` on Windows) is in the `sdk` folder of a Kiln release. It needs Python 3.10
or newer; on Windows, set `KILN_PYTHON` to your `python.exe`.

A server without prepared files turns away every player who has the mod. On a rented server that only lets you copy files, none of this can be done.

### Coming from War Horse 1.0.0-beta.1

This is the same mod under its new name. Take the old file out of your profile or the server's folder, then add this one. Your horse should still be
there, with its name, coat, armor and health, and as fast and strong as it was. What a pegasus was born with now
counts in the air as well, so yours may fly a little better or worse than before. Your War Horn and your settings should stay too. If you never had a horse,
you now have to tame one first.

## Your first mount

Start with a horse. It is the easiest to win.

1. **Find a herd** on open grass, away from bases and villages. Jog until the horses lift their heads, then sneak. Sprint at them or swing a weapon, and the herd is off.
2. **Feed one** from your bag: grain, vegetables, fruit, or sugar and sweet fruit, which horses like best. When it has eaten enough, stay calmly beside it
   until the bar of its trust is full.
3. **Get on and hold on.** It bucks. An arrow shows each throw before it comes: lean that way with your movement keys. If it throws you off, let it calm down
   and try again.
4. **Make a War Horn** at the Hunter: 2 Corrupted Boar Tusks, 3 Copper Bars, 2 Reptile Leather and 2 Linen. It is never used up.

**Blow the horn** to open your stable, wherever you are. `F10` and `/horse` open it too, also before you have a horn. From there you **call your mount** to you. To get on, go up to it and press the **Ride** prompt.

On a server where mounts needn't be tamed, anyone can make the horn. The first call gives you a horse, and you choose its look in the stable.

## The animals

Every animal is born with its own speed, stamina, jump, turning, health and strength, from common to legendary. Stand near a wild one and you see how good
it is. The better it is, the harder it usually is to win. One player at a time can tame an animal, but with the fox, the scorpion and the turtle friends can help.
Summons and pets keep out of it: they leave these animals alone, and their hits do nothing to them.

### Horse

- **Lives** in small herds on open grass.
- **Can** rear and strike with its front hooves, and kick with its hind legs.

To win it:

1. Sneak up to a herd. Don't sprint and don't swing a weapon.
2. Feed one: grain, vegetables, fruit or sugar.
3. Stay calmly beside it until the bar of its trust is full.
4. Get on. An arrow shows each throw: lean that way.

### Fox

- **Lives** in the Veilwater Basin, and a white one in the Albaneve Summits.
- **Can** gather for a long leap, and pounces where it lands.

To win it:

1. Put your weapon away and stand still near it.
2. It runs off with a boot. That's only its game: nothing of yours is gone.
3. Follow it. When it hides, sneak up and tug its tail.
4. The third time it brings the boot back. Take it and get on.

Hit it, and it is gone until tomorrow.

### Snow leopard

- **Lives** in the Albaneve Summits.
- **Can** gather for a long leap too, pounce on an enemy, and land softly.

To win it:

1. Follow its tracks on foot until it hunts you.
2. Don't get hit when it leaps, three times. Dodge, or get out of its way. A shield doesn't stop it.
3. Feed it raw meat.
4. Get on and lean against its throws.

Hit it more than once, or let it catch you three times, and it is gone until tomorrow.

### Crocodile

- **Lives** in the tar pools of the Blackmire.
- **Can** seize an enemy and roll with it, and lie low so that enemies notice you later. It is the only mount that dives, and the only one that swims in tar.
  You can get on it while it swims, too.

To win it:

1. Lay down raw meat on firm ground beside its tar pool.
2. Get on from the side while it eats.
3. Lean before each roll, while your air lasts. Don't jump off in the tar: it is deadly.

### Scorpion

- **Lives** in the Kindlewastes.
- **Can** strike with its claws, sting, and hold its claws up as a guard.

To win it:

1. Face it on foot and dodge its claws and its sting. Weapons don't win it.
2. When its sting is stuck in the ground, run to its left side and jump on.
3. Hold on.

### Turtle

- **Lives** in the water of the Veilwater Basin, and looks like a small island.
- **Can** draw into its shell, which keeps nearly all blows off you both. It is slow on land and fast in the water, and you can get on it there, too.
  When nobody rides it, it jumps and slams down on your enemies.

To win it:

1. Feed it water plants, such as algae or raw taro.
2. Others come for it. Defend it until they are beaten.
3. Get on soon after.

If you fed it together, it goes with whoever fed it most.

### Pegasus

- **Lives** alone on high, open ground, and it is very rare. Look up: you often see it circling in the air before you reach it.
- **Can** do all that a horse does, and it flies. What it was born with counts in the air too (see [Flying a pegasus](#flying-a-pegasus)).
- **Looks** as it did in the wild once it is yours: no saddle, no bridle, and you ride it bareback. Put an armor on it, and that brings a saddle of its own.

To win it:

1. Keep still while it circles above you, and it comes down.
2. Sneak up and feed it until it trusts you. It needs more food than a horse. Scare it and it flies off to another height nearby: go after it.
3. Get on. It flies up and tries to throw you off: lean as you do on a horse, only faster. From rare on, some signs come in pairs. Lose your grip and it
   carries you down and shakes you off on the ground, so nobody falls.
4. When it gives up, it is yours. Fly as long as you like, and press Sneak to land.

Where mounts needn't be tamed you can also pick it in the stable.

### Beside you

When nobody rides it, your mount fights beside you. It goes at what hurts you and at what you hit, with the moves of its kind, and then comes back to you.
Tell it to wait, and it stays out of the fight. While you sneak it starts none.

### Your stable

It has room for 8 mounts, and one of them is out with you. Open it with `F10`, with `/horse`, or with the horn. There you call a mount, send
it home, let it follow or wait, give it a name, dress it or set it free. A mount you set free is gone for good, but its armor stays with you.

A mount takes hits for its rider, and it can fall. It is never lost: stand beside it and press **Help up**, or let it rest for a few minutes and call it again.
Wounds close by themselves after a fight.

## Heights: Fire Salamander and Gryphon

They come in a download of their own, **Riders of Embervale: Heights**. It needs Riders of Embervale 1.0.0-beta.8 or newer, and it goes on the server and into the
game of every player, next to the main file. If you take it out again, these mounts rest in your stable with their name and armor, and come back when it does.

Both are new, and few people have ridden them yet. Please tell us how they feel.

### Fire Salamander

- **Lives** in dens at the foot of tall rock walls: the Fire Salamander in the Nomad Highlands, the Ash Salamander in Cinder's Cradle. Look for a hot vent and
  glowing prints on the rock.
- **Eats** raw meat once it is yours.

To win it, bring a filled water pouch, a watering can or a pump.

1. Pour water on the flat stone by its head, back away and wait for the steam to clear.
2. Wait until its spots turn amber, then crouch and come from the side. If it flares up, stand still.
3. When it lowers its belly, climb on. It climbs to a ledge and turns around.
4. Steer to the damp seam and stop there until its spots dim. Then steer down to the pool. If it gets too hot, it carries you back for another try.

**Riding it:**

- **Climb:** ride at anything steep, a cliff or a building, and it goes up. The keys are the same as on the ground: forward goes where its head points, left and
  right turn it, back slows it down and then backs up. Ride over an edge and it goes down headfirst. Let go of the keys and it stays where it is.
- **Stamina:** climbing at an easy pace costs none. Hurrying does, and holding still on the wall gives it back.
- **Jump** on the wall springs off.
- **Look around** with the mouse at any time. The view stays level, and it comes closer when rock is in the way.
- **Heat:** it stores heat while it moves, and faster beside a hot vent. Its moves spend it.

| `G` | `T` | `Y` | `K` |
|---|---|---|---|
| Ember Trail: burning footprints, on and off | Heat Shield: a short time safe from fire, but not from lava | Updraft: a column of warm air, only beside a hot vent. Friends on gliders rise in it, and so does a Gryphon | Bite; hold back for a blow with the tail |

### Gryphon

- **Lives** in nests on high ledges in the Albaneve Summits. Look for feathers rising over a cliff. Now and then it is a Storm Gryphon.
- **Eats** raw meat, and you win it with meat, too.

To win it:

1. Leave raw meat on the outer ledge, put your weapon away and back off inland until its wings fold.
2. When it has eaten it lowers a shoulder. Climb on from its left.
3. Bank with it over the valley, and steer into the rising feathers to climb.
4. Glide to the nest and brake to catch the ledge. If you miss, it circles back for another try.

**Riding it:**

- **Fly** as with a pegasus (see [Flying a pegasus](#flying-a-pegasus)). Air rises along ridges, above hot vents and above its nests: circle in it to climb
  without spending stamina.
- **Perch:** brake near a ledge to catch it and rest. Jump springs off, forward climbs up onto the ledge.

| `G` | `T` | `G` in the air |
|---|---|---|
| Talons | Beak | Diving Strike: hold to dive at an enemy, let go to pull up and rake it |

## Stables and care

You can build a home for your mounts in any Flame Altar base, and look after them between rides. The numbers below are the defaults. You can adjust them in the **Care** settings.

### What you build (at the Workbench)

The recipes appear once you have your first mount or dragon, like the War Horn's.

| Piece | What it does | Recipe |
|---|---|---|
| **Straw Bed** | A place for one mount up to the size of a horse, pegasus, fox or snow leopard. Place under any roof for full shelter. | 15 Plant Fiber, 8 Twigs, 4 Wood Logs |
| **Wide Straw Bed** | A wider bed for a crocodile, scorpion, turtle, Fire Salamander or Gryphon (or any smaller mount). Place under any roof for full shelter. | 25 Plant Fiber, 12 Twigs, 8 Wood Logs |
| **Stall** | A covered stall with straw, rails and its own roof. Fits a horse, pegasus, fox or snow leopard and counts as sheltered on its own. | 20 Wood Logs, 20 Plant Fiber, 15 Twigs, 10 Nails |
| **Dragon Roost** | A wide ring of stone, bones and charcoal for your tamed dragon. Needs no roof. | 60 Stone, 16 Giant Bones, 20 Charcoal |
| **Feed Trough** | A 16-slot chest for mount feed. Every mount with a place within reach (16 meters by default) eats from it what it likes. | 8 Wood Logs, 4 Nails, 6 Plant Fiber |
| **Water Trough** | Always full of fresh water. Every mount with a place within reach drinks from it. | 8 Wood Logs, 4 Nails, 6 Stone |

Press the interact prompt on a bed, stall or roost to open `F10` on the **Places** page with that piece chosen, then click a mount portrait to give it that place. Each place holds one mount.

While players are nearby, your stabled mounts really stand at their place: they graze, look around, walk over open ground to nearby troughs to eat and drink, nap during the day, and sleep at night (waking when someone walks close or at dawn). By default they stand bare at home so they can lie down cleanly — their armor stays safely saved and comes back the moment you call them. If a bed or base is torn down, your mount simply stays safely in your stable.

### Food, Water and Rest

| Need | What it feeds | Lasts while out | How it comes back |
|---|---|---|---|
| **Food** | Health and strength | 3 hours | A Feed Trough at home, or hand feeding anywhere (`Sneak + Interact` beside your mount, out or at home, or `/horse feed`). Horses and pegasi eat what you tamed them with, and sweet food fills them more. A turtle eats water plants. Foxes, snow leopards, crocodiles, scorpions, Fire Salamanders, Gryphons and dragons eat any raw meat. |
| **Water** | Stamina and recovery | 2 hours | A Water Trough at home, wading or swimming in water, or waiting beside water. |
| **Rest** | Speed, jump and flight speed | 2.5 hours (galloping counts double) | At home: full in 10 minutes under a roof (up to 70% under open sky). Ordered to **Stay** anywhere: rests after 1 minute up to 50%, lies down after 5 minutes, and sleeps at night. |

- **100% down to 50%:** nothing changes. Below 50%, the stats tied to that need drop smoothly to 30% less at 0%.
- **Well cared for** (all active needs above 80%): +5% to all stats.
- Needs only drop while you are in the game and the mount is out with you. Nothing changes while you are offline, and a mount is never hurt or killed by a need.
- **No place yet:** a mount sent home without a place looks after itself and comes back with every need at 40% or what it had, whichever is higher.
- **On screen:** `F10` shows three small need bars and each mount's place. While riding, small icons appear beside your mount's bars only when a need drops below 50%, and pulse below 20%.

### Going home and running away

- **Mounts go home by themselves** (on by default): a mount left more than 150 meters behind for a minute heads home on its own, without draining needs on the way.
- **Mounts can run away** (**off by default**): when a server turns this on, a mount left out at 0% for too long (15 minutes by default, after warnings at 20%, 0%, and 5 minutes left) turns away and runs off once unmounted and calm. It is never lost and returns its armor to you: open `F10` (or type `/horse mark`) to mark its search area on your map, find it and feed it to win it back, or set it free in `F10`.

## Dragons

### Wild dragons

Two dragons live in your world, a gray one and a brown one. Now and then one comes when you are near the Shroud under open sky. Mostly it burns creatures of the
Shroud, but sometimes it dives at a player. It roars first: run, and keep running. A shield keeps off half of the fire, a roll at the right moment all of it.

Dragons leave you alone at a base, under a roof, near the place where new characters begin, and as long as you are below level 10.

### The dragon fight

1. Once you have seen a dragon, the Hunter can make a **Dragon Trap**. The bait in it is the head of a Fell Dragon Youngling. Set the trap up in a level
   clearing under open sky, far from any base. It tells you what is in the way.
2. Stay near, but out of sight, until a dragon smells the bait. While it eats, keep sneaking and shoot one of the two glowing cores. Then the net falls.
3. Wear the dragon down before the net bursts. After that it fights on the ground and from the air, until it lies there dazed. The fight tears up the clearing,
   but the ground is whole again after the server's next restart.
4. **Take the harpoons** while it is in the air. One stands at each of the trap's two posts: go up to it and press the interact key. Turn it with your view.
   The mark in the middle tells you whether the dragon is near enough, and shows you where to aim. Shoot with Attack, and let go with the interact key or a dodge.
   After each shot you read whether it held or by how much it missed. One chain holds the dragon back for a moment. Hit it from the other post before that chain
   breaks, and the two pull it down out of the sky.
5. **Finish it** at its head for what it leaves behind: a short scene in which nothing hurts you, and you skip it by holding the interact key. Or **climb on**
   at its shoulders. Then it takes you up into the sky. Press the keys it shows you in time, and it is yours.

### A dragon of your own

You can have one. It can't be hurt and never dies, and only you can ride it. You call it from your stable, as you call a mount. It comes out of the sky and
needs a wide, level place to land. Your other mount goes home meanwhile. To have that one back, call it in the stable (`F10`), and the dragon flies home.
In the stable you can also get on beside it, send it home, name it or set it free. Set free, it leaves you its armor.

Its fire burns your enemies, but no players, no villagers, no animals of theirs and no deer. Outside bases it also breaks ground, walls and trees. Bases are safe
unless the server allows it there too.

**On the ground** it bites, strikes with a wing, slams down, lashes with its tail and throws enemies back with a gust of its wings. The gust also works while it
stands in the air. Each of them needs a moment before you can use it again.

**The dive strike:** from high up, look steeply down and keep flying forward. You get a sign shortly before it strikes: press Jump, look up or let go of forward
to pull out. If you don't, your dragon crashes into the ground, throws the enemies around it, tears open a crater and climbs out.

- It costs half of your dragon's breath, and the next one has to wait a little. Without that breath, too soon, or where there is no room to climb out, your dragon
  only lands hard.
- It strikes without a crater in protected places, where the ground is torn already, after several craters within an hour, and at bases. Only where the server lets
  fire destroy bases, and you may build there, can it tear one at a base.
- Your dragon doesn't dive into water, tar or deadly Shroud. It pulls out by itself.

**Beside you** it also fights when you are off its back and it waits near you: it bites, strikes and breathes short bursts of fire at what hurts you and at what
you hit. By itself it breaks no ground, no walls and no trees, and it holds its fire while a player is in the way.

## Armor

The Blacksmith makes all of it. To put it on, get off, open your stable with the War Horn or `F10` and click the picture beside your mount's name. Armor never wears out, and it goes back into your bag when
you take it off.

There are seven kinds, each better than the one before: Patched Hide, Copper, Bronze, Steel, Frostfang, Sunfeather and Emberflight. Four legendary ones
protect better than all of these, and each also helps whoever is in the saddle:

| Legendary armor | What it does for the rider |
|---|---|
| Oathlight | You slowly heal, in a fight too. |
| Spellbound | Your mana comes back faster. |
| Hushblade | Enemies notice you later, until you strike. |
| Shroudgrown | You can stay in the Shroud for 2 minutes longer. |

Horse and pegasus can wear all eleven. Fox, snow leopard, crocodile, scorpion, turtle, Fire Salamander and Gryphon wear Patched Hide, Steel and Spellbound, made to fit each.

**The Stolen Night** is for your dragon, and the Blacksmith makes it once you have one. It puts a whole night sky on its wings. At night its stamina comes back
a quarter faster.

## Keys

The mod uses the keys you already have for moving and fighting. Your weapons keep working from the saddle.

### Riding

| To do this | Press |
|---|---|
| Steer | left and right. On the ground your mount keeps its way while you look around |
| Slow down, step back | back |
| Gallop | Sprint. The faster it goes, the wider it turns: let go of Sprint before a tight bend |
| Jump | Jump |
| Long leap (fox, snow leopard) | hold Jump, and let go |
| Rear (horse, pegasus) | Dodge Roll, standing or at a walk |
| Kick (horse, pegasus) | back and Dodge Roll |
| Trample | ride into enemies at speed |
| Dive (crocodile) | hold Sneak to go down, Jump to come up |
| Get off | tap Sneak, or `/dismount` |
| Open the stable | `F10` |

**With a controller,** Sprint and Sneak are on one button, the click of the left stick, and it works as it does on foot. Push the stick and click: your mount
gallops until you click again or let go of the stick. Click with the stick at rest: you get off.

Four animals have moves of their own. You see them on your screen while you ride:

| Animal | `G` | `T` | `Y` |
|---|---|---|---|
| Snow leopard | pounce | | |
| Crocodile | seize and roll | hold: lie low | |
| Scorpion | claws | sting | hold: guard |
| Turtle | hold: into the shell | | |

These are the default keys. You can change them and `F10` on Kiln's Keys page.

### Flying a pegasus

| To do this | Press |
|---|---|
| Take off | hold Jump (a tap is a jump) |
| Steer | look where you want to go; left and right turn tighter |
| Dive, climb | look down to get fast, look up to turn speed into height |
| Beat the wings | Jump |
| Fly on its own power | Sprint and forward |
| Slow down, hover | back; Sprint and back |
| Barrel roll | left or right twice, or Dodge Roll with left or right |
| Land | Sneak |
| Get off in the air | Sneak, then Jump right after it. You fall without harm and can glide |

No two of them fly alike. Point at a bar in the stable to read what it does in the air:

| Born with | In the air |
|---|---|
| Speed | how fast it flies at most, on its own wings and in a dive |
| Stamina | how long its breath lasts, and how soon it comes back |
| Jump | how high it takes off, and how much height each beat of its wings gives |
| Turning | how tight its turns are, and how soon it can roll again |
| Health | how much it can take, as on the ground |
| Strength | how hard its wings push when you fly faster |
| Flight | how well it climbs, and how far it glides |

### Your dragon

| To do this | Press |
|---|---|
| Walk, fly | forward: it goes where you look |
| Fly faster | Sprint and forward |
| Take off, beat the wings | Jump |
| Slow down, stand in the air | back; Sprint and back |
| Roll | left or right twice, or Dodge Roll with left or right |
| Breathe fire | hold Block to aim and gather it, then hold Attack as well |
| Bite | Attack without Block, on the ground |
| Wing swipe | `G`, on the ground |
| Slam | `T`, on the ground |
| Tail lash | `Y`, on the ground |
| Gust | `K`, on the ground or while it stands in the air |
| Dive strike | from high up: look steeply down and keep going forward |
| Pull out of a dive | Jump, look up, or let go of forward |
| Land | Sneak, where there is room ahead of you |
| Get off | Sneak on the ground; in the air Sneak and Jump together, and you glide down |

`G`, `T`, `Y` and `K` are the default keys, the same four as for the moves of your mounts. You see them on your screen whenever a move is possible.

## Commands

| Command | What it does | Who |
|---|---|---|
| `/horse` (or `/warhorse`) | Opens your stable | everyone |
| `/horse call` | Calls your mount | everyone |
| `/horse home` | Sends it home | everyone |
| `/horse follow` | It follows you. A dragon waits where it is and can defend you nearby if the server allows it. | everyone |
| `/horse stay` | It waits where it is and stays out of fights. | everyone |
| `/horse feed` | Feeds your nearest mount by hand from your bag | everyone |
| `/horse mark` | Marks the search area of a mount that ran away on your map | everyone |
| `/dismount` | Gets you off your mount, or off a wild one | everyone |
| `/horse give <player> [what kind]` | Gives a player a mount | admins |
| `/horse mount <animal>` | One of each animal that can be ridden, to try them out: it stands before you at once. A wrong name lists them. `/horse mount all` puts one of each you don't have yet into your stable, also into a full one. | admins |
| `/horse list <player>` | Lists a player's mounts with their numbers | admins |
| `/horse herd [animal]` | Puts a small wild herd in front of you, to try out taming. It is gone once nobody sees it any more. Without a name it is horses; a letter or two wrong, or another name for the animal (tortoise), is fine. With `leopard` there are only tracks, and the answer says where they begin: follow them. `croc` lies in a tar pool and `turtle` in a lake: go near one first. | admins |
| `/horse find [animal]` | Says where the nearest wild one of an animal lives (without a name: the pegasus), and marks it on your map and compass. `/horse find off` takes the mark away. A dragon has no home: with `dragon` it says how one is met. | admins |
| `/horse lean` | In the air: your horse leans on your own screen as soon as you steer. Once more: as before. | admins |
| `/horse look [name]` | Shows the mount you ride, or your own beside you, in another look: a coat, an armor, or both like `black-t1`. A wrong name lists them. It keeps that look, also when it comes back from home, until you leave the name out or put something on it. | admins |
| `/horse remove <player> [number]` | Takes the mount with that number away for good. With only one mount you can leave the number out | admins |
| `/horse dragon me` | A wild dragon comes now, for you: one dive, and it burns | admins |
| `/horse dragon shroud` | One comes now, for a creature of the Shroud near you | admins |
| `/horse dragon stand [metres]` | One circles so many meters above you and does nothing else, to be looked at (60 to 400; 250 if you don't say) | admins |
| `/horse dragon ride [weak]` | One comes, you are put on its back in the air, and you ride it until it is yours or throws you off. `weak`: it is beaten already, so it takes fewer keys | admins |
| `/horse dragon trap` | A trap stands before you, and a dragon has smelled its bait | admins |
| `/horse dragon next` | In the fight at a trap: its next part begins at once. The net falls, it bursts, the dragon takes to the air, once more, and it is beaten | admins |
| `/horse dragon do [what]` | In the fight at a trap: the dragon begins the blow, or the piece in the air, that you name. Without a name it lists them all | admins |
| `/horse dragon mine [a or b]` | You sit on a borrowed dragon at once, up in the air, to try out how it flies. It isn't kept. It wears what your own dragon wears, and has your dragon's color unless you name one | admins |
| `/horse dragon give [a or b]` | Gives you a tamed dragon to keep, with a place in your stable. `a` and `b` are its two colors | admins |
| `/horse dragon call` | Calls your dragon, as your stable does | admins |
| `/horse dragon home` | Your dragon flies home | admins |
| `/horse dragon free` | Sets your dragon free for good | admins |
| `/horse dragon size [60 to 120]` | How big tamed dragons are, in percent, to find the right size. The one that is out changes at once, and the server's settings keep the number. Without one it says how big they are now | admins |
| `/horse dragon end` | Sends it away, ends a ride on it, and takes the trap away. Once more: it is gone at once | admins |
| `/horse dragon kill` | It gets its last blow from you: it falls, dies and leaves its things | admins |
| `/horse dragon where` | How the dragons of your world are, and how long you have waited for one | admins |
| `/horse music [piece] [layers]` | Plays a piece of the mod's music to you, to hear it; with `beat`, `metal` or `grand` after it only those layers. Without a name it lists them all, and `off` ends it | admins |

What kind of mount, in any order:

- its coat: `bay`, `black`, `gray` (or `grey`), `chestnut`, `cream`, `pegasus`, `fox-red`, `fox-arctic`, `leopard-snow`, `croc-swamp`, `scorpion-desert` or `turtle-moss`,
  and with Heights `salamander-ember`, `salamander-ash`, `gryphon-gold` or `gryphon-storm` (`bay` if you don't say);
- how good it is: `common`, `uncommon`, `rare`, `epic`, `legendary` or `random`, or numbers from 0 to 100, where 50 is average: one for everything, or
  six for speed, stamina, jump, turning, health and strength. A pegasus or Gryphon takes a seventh, for flight. If you don't say, it is an average one.

`/horse give Ada black legendary` · `/horse give Ada fox-red 90 50 50 50 60 50`

## Settings

Change them in Kiln's Settings page. The server's rules are the same for everyone in the world, and a change works at once. The group **Mountain** is only there with Heights.

| Group | Setting | Default | What it does |
|---|---|---|---|
| Taming | Horses must be tamed | on | Mounts live in the wild, and you have to tame your first one before you can make a War Horn. Off: anyone can make the horn, and everyone's first call brings them a horse. |
| Taming | Horses per player | 8 (1 to 16) | How many mounts a player can own in this world. One of them is out at a time. A lower number takes no mount away from anyone. |
| Taming | Wild herds | Some (None, Few, Some, Many) | How many wild mounts live in your world: the herds of horses, and all the other animals. |
| Taming | Staying on | Normal (Easy, Normal, Hard) | How hard it is to stay on a wild mount while it bucks. |
| Taming | Wild horses can be hurt | on | Players can hurt and kill wild mounts. Off: a wild mount that is hit takes no damage, but it still runs away. |
| Riding | Friends may ride | off | Other players can ride your mount too. |
| Riding | Horse takes your hits | on | While you ride, hits land on your mount first. |
| Riding | Armor powers | on | Each legendary armor helps whoever is in the saddle a little. Off: it only protects your mount. |
| Riding | Horses get tired | on | Galloping costs a mount stamina. Off: it can gallop for as long as you like, and there is no stamina bar. |
| Riding | Gallop time | 25 s (5 to 120) | How long a rested mount can gallop. |
| Riding | Time to recover | 12 s (3 to 60) | How long an exhausted mount needs until it is rested again, standing or at a walk. At a canter it takes twice as long. |
| Riding | Flight stamina | Normal (Relaxed, Normal, Demanding) | How hard it is to stay up on a pegasus. Normal: flying on its own strength tires it, a dive at speed gives it a good part of its breath back, and gliding a little. Relaxed: being fast is enough to recover. Demanding: everything costs more, and only a real dive gives breath back, half as much. |
| Riding | Flight animation | Blended (Blended, Simple) | How a flying pegasus moves. Simple: only the plain moves, if the blended ones look wrong or stand still on your screen. |
| Riding | Barrel roll | Both (Both, Double Tap, Dodge Roll, Off) | What a rider presses for a barrel roll on a pegasus or dragon. |
| Riding | Crash harm | off | On: a pegasus that flies hard into the ground gets hurt, its rider doesn't. Off: it only needs a moment to get up. |
| Riding | Auto pathing | on | On: your mount hops low ledges, nudges past small obstacles at its shoulder, and slows down before walls and cliffs, while you ride and while it follows you. Off: it goes straight where steered. |
| Riding | Slowed by snow and mud | 100 (0 to 200) | How much deep snow and mud slow a ridden mount, in percent. 100: normal, and each animal takes it differently: a snow leopard runs through snow at full speed, a crocodile and a turtle through mud. 0: no slowdown. 200: twice the loss. |
| Mountain | Wall climbing | on | A Fire Salamander climbs steep natural ground when you ride at it, and climbs down again over the edge. |
| Mountain | Wall grip on buildings | on | It climbs walls that players built, too. |
| Mountain | Stored heat | on | Moving, and resting near hot vents, builds up heat for its moves. |
| Mountain | Ember trail | on | It can spend heat to leave burning footprints. |
| Mountain | Heat shield | on | It can spend heat to protect itself and its rider from fire for a short time. Lava stays deadly. |
| Mountain | Rising air enabled | on | A Gryphon soars in rising air along ridges and above hot vents. |
| Mountain | Perching | on | A Gryphon that brakes near a ledge catches it and rests. |
| Mountain | Diving strike | on | A Gryphon dives and rakes an enemy with its talons. |
| Mountain | Wild dens | on | Wild Fire Salamanders live in dens, where you can tame them. |
| Mountain | Wild nests | on | Wild Gryphons live at nests, where you can tame them. |
| Fighting | Horse defends you | on | A mount or dragon nobody rides attacks what hurts you or what you hit. |
| Fighting | Horse damage | 1 (0 to 5) | How hard it hits: 1 is normal, 2 is twice as hard, 0 is no damage. |
| Dragons | Wild dragons | Rare (Off, Rare, Often) | How often a dragon comes to somebody near the Shroud. Rare: after 2 to 3 hours spent there. Often: after about one hour. |
| Dragons | Dragons hunt players | Yes (Yes, When Attacked, No) | Whether they dive at players too. No: their fire hurts no player either. |
| Dragons | Taming a dragon | Normal (Easy, Normal, Hard) | How hard it is to tame a dragon on its back: how much time there is for each key, how many right ones it takes, and how often you may slip. |
| Dragons | Tamed dragon size | 100 (60 to 120) | How big tamed dragons are, in percent. A new number changes those that are out at once. |
| Dragons | What fire destroys | Wild And Ruins (Nothing, Wild And Ruins, Also Bases) | What dragons destroy. Nothing: ground, walls, trees and rocks all stay, in the fight at a trap too. Wild And Ruins: outside bases, the fire of a player's dragon digs up the ground, breaks walls and fells trees, and a dragon at a trap tears up the clearing with all its blows. The ground is whole again after the server's next restart. Also Bases: the same in bases, and there the holes stay. A player's dragon does it where its rider may build: somebody else's base is then safe only if the server's groups or its list of members keep that rider out. A dragon at a trap does it in every base the fight reaches. Dragons that come by themselves only fell trees, with Also Bases in every base too. Protected places are always safe. |
| Dragons | Dragon health | Normal (Easy, Normal, Hard) | How much health wild dragons have, also those you lure into a trap. Easy: two thirds of the usual. Hard: half as much again. |
| Dragons | Dragon damage | Normal (Easy, Normal, Hard) | How hard wild dragons hit, also those you lure into a trap. Easy: about two thirds of the usual. Hard: nearly half as much again. |
| Care | Mounts need care | on | Mounts get hungry, thirsty and tired while out with you, and recover at home or with care. Off: no needs at all, stats stay as they are, while places and life at home stay. |
| Care | Mounts need food | on | Mounts get hungry while out with you. Low food lowers health and strength. |
| Care | Mounts need water | on | Mounts get thirsty while out with you. Low water lowers stamina and recovery. |
| Care | Mounts need rest | on | Mounts get tired while out with you (twice as fast at a gallop). Low rest lowers speed, jump and flight speed. |
| Care | How fast they need it | 100% (25 to 400) | How fast mounts get hungry, thirsty and tired, in percent of normal. |
| Care | How far stats can fall | 30% (0 to 60) | Maximum stat reduction when a need reaches 0%. |
| Care | Well cared for bonus | 5% (0 to 20) | Extra stats when all active needs are above 80%. |
| Care | Food lasts hours | 3 h (0.5 to 24) | Hours of travel until food goes from full to empty. |
| Care | Water lasts hours | 2 h (0.5 to 24) | Hours of travel until water goes from full to empty. |
| Care | Rest lasts hours | 2.5 h (0.5 to 24) | Hours of travel until rest goes from full to empty (galloping counts double). |
| Care | Rest at home minutes | 10 min (1 to 60) | Minutes at a sheltered place to recover rest from empty to full (unsheltered recovers up to 70%). |
| Care | Home without place floor | 40% (0 to 100) | Minimum percent every need comes back with when a mount is sent home without a place. |
| Care | Trough reach meters | 16 m (4 to 48) | How far from a mount's place a Feed Trough or Water Trough still serves it. |
| Care | Mounts can run away | off | On: a mount kept out at 0% too long runs away and has to be found and fed back. Off: it only gets weaker. |
| Care | How long until it runs away | 15 min (5 to 120) | Minutes of play at 0% before a neglected mount runs away. |
| Care | Mounts go home by themselves | on | On: a mount left far behind goes home to its stable on its own. Off: it stays where you left it. |
| Care | How far you can leave it | 150 m (50 to 500) | Distance past which the wait before going home begins. |
| Care | Mounts live at their place | on | Mounts with a place stand and live there while players are nearby. Off: home works as before with no bodies, and pieces stay as furniture. |
| Care | Mounts at home around one place | 12 (0 to 24) | Maximum stabled mounts spawned around one area at once. |
| Care | Time before going home | 60 s (10 to 600) | Seconds a mount can stay out of reach before it goes home. |
| Care | Show mounts within | 90 m (30 to 120) | How close you need to be to see mounts at home. |
| Care | Hide mounts beyond | 130 m (40 to 200) | Mounts disappear past this distance, at least 5 meters beyond where they appear. |
| Care | Nearest hiding spot | 300 m (100 to 600) | How far a runaway travels at least, if it can find safe ground. |
| Care | Farthest hiding spot | 600 m (150 to 1200) | How far a runaway travels at most. A lower value uses the minimum distance. |
| Care | Search radius | 150 m (50 to 250) | How far from the map marker to look for a runaway. |
| Care | Low need threshold | 50% (25 to 75) | Below this level, a need lowers stats and its icon appears while riding. |
| Care | Good care above | 80% (75 to 95) | Every active bar must be above this level to earn the bonus. |
| Care | Urgent needs below | 20% (5 to 25) | Below this level, the icon pulses and you get a warning if mounts can run away. |
| Care | Fatigue at a gallop | 2 (1 to 5) | At 2, galloping or flying hard uses up rest twice as fast. |
| Care | Rest without a roof | 70% (0 to 100) | How far rest can recover at an uncovered bed. |
| Care | Rest while waiting | 50% (0 to 100) | How far rest can recover while a mount waits away from home. |
| Care | Last warning before a runaway | 5 min (1 to 5) | Minutes before a neglected mount leaves when you get the last warning. |
| Care | Wait before resting | 60 s (5 to 300) | How long a mount told to stay waits before resting. |
| Care | Wait before lying down | 5 min (1 to 30) | Minutes after the order to stay before a resting mount lies down during the day. |
| Care | Mounts wear their armor at home | off | Off: mounts stand bare at home so they can lie down cleanly (their armor stays saved until called). On: they keep their armor at home and nap standing up unless wearing a shallow set. |
| Health | Horse toughness | 1 (0.25 to 5) | How much it can take: 1 is normal, at 2 each hit costs it half as much. The health you see stays the same. |
| Health | Hits through horse armor | 1.25, 1.18, 1.12, 1.06, 1, 0.92, 0.85, 0.78, 0.72 (0.1 to 3 each) | How much of a hit reaches a mount, by what it wears: first a horse without armor, then the seven armors from hide to ember, last the four legendary ones. |
| Health | Healing per minute | 10% (0 to 100) | How much health it gets back each minute out of a fight. |
| Health | Help up time | 4 s (1 to 30) | How long you stand beside a fallen mount to help it up. |
| Health | Health after help | 40% (10 to 100) | How much health it has after you helped it up. |
| Health | Rest time | 5 min (0 to 60) | How long a fallen mount rests before you can call it again. |
| Health | Health after rest | 30% (10 to 100) | How much health it has when it comes back after resting. |
| Horn | Wait between calls | 3 s (0 to 60) | How long you have to wait between two calls. |
| Sound | Horse calls and horn volume | 100% (0 to 100) | How loud the horn, a mount's calls, its saddle and its blows are for everyone. Its steps follow each player's own volume sliders. |
| Effects | Horse effects | Full (Full, Reduced, Off) | How much fire, sparks and dirt everyone sees when it comes, goes, falls, gets up or hits something: all of it, half, or none. The dust under its feet and its breath always stay. |

Your own choice, which changes only your screen:

| Setting | Default | What it does |
|---|---|---|
| Show riding tips | on | Shows the riding keys on your first few rides. |
| Show horse on screen | on | Shows your mount's health and stamina while you ride, and what it is doing while it is near you. |
| Flight feel | Full (Full, Calm, Off) | How much of a pegasus's speed you feel, and how much your view shakes when a dragon strikes near you, walks by or hits you. Calm: only a little, for anyone who gets motion sick. Off: none of it. |
| Ride feel | Full (Full, Soft, Off) | On the ground, the view widens and pulls back with speed. You feel your mount's stride and landings. Soft keeps just a gentle change of view. Off keeps the view steady. |
| Dragon cinema shots | All (All, Few, None) | While you tame a dragon in the air, the view changes for a moment now and then, as in a film. Few: only at the beginning and at the end. None: you always look over the dragon from behind. With All and Few, the last dive in a fight with her also plays as a film shot for a little over seven seconds: it starts while she is still on the ground, follows her up to the top of the dive, and ends six seconds before she strikes. Nothing hurts you meanwhile, and Jump or Dodge gives you your own view back at once. |
| Dragon fight camera | on | While a dragon fights within 40 meters of you, your camera stands a little farther back and higher, so that you see her wings. Not while you aim a bow or a staff, ride or are in a menu. |
| Bright flashes | on | A bright flash fills your screen when a dragon crashes into the ground out of the sky. Off: no flash, your screen only gets dark for a moment and then warm, there is no lightning in the red sky at the end of a fight, and what falls out of it strikes less brightly. |
| Riders music | on | Plays the mod's own music while you fight a dragon at a trap, tame it in the air, or tame a pegasus. It follows what happens. The game's own music is silent meanwhile and comes back afterwards. How loud it is, the game's own music volume says. |
| More time for dragon keys | off | Gives you much more time for each key while you tame a dragon, and one more slip (on Easy you already have it). The dragon doesn't ask for two keys in quick succession then. |
| Tame without quick keys | off | The quick keys of every taming are done for you, on the back of a wild mount and on a wild dragon. For anyone who can't press keys quickly. You still see each sign and how the animal tries to throw you off, but nothing you press counts then, except the key to let go. Finding an animal, winning its trust and the fight with a dragon stay as they are. |
| Show what my mount needs | on | Shows a small icon beside your mount's bars while riding when it needs food, water or rest. |

## What it changes in the game itself

- **Fog Dragon:** its sweeping fire breath has less smoke and no haze, because your own dragon breathes the same fire. That is only how it looks on your
  screen: it hits as hard as before.
- **Burnt ground:** where a dragon's fire has burnt, the ground is black and bare, with ash on it and singed grass round it, until the fight is over, or for two minutes. That is only painted on: your
  world stays as it was and the grass comes back. The mod uses two small effects for it that the game brings along and shows nowhere.

## Known limits

- **Tar:** in the pools of the Blackmire every mount sinks but the crocodile. Ride for the bank as soon as you are warned, and don't get off in the tar.
- **Room:** a mount can't come under a low roof. Go to open ground and call again.
- **Distance:** a mount you left far behind doesn't run the whole way. Call it, or tell it to follow you.
- **Other servers:** a server without this mod may throw the mod's items out of your bag when you join it. Put your War Horn, armor and traps into a chest at
  home before you visit one.
- **Key names:** the game has no list of your keys that a mod can read. The riding tips learn your Sprint, Jump, Dodge Roll and Sneak keys as you use them. With
  a controller they name the action instead.

## Taking the mod out again

Back up your world first: nobody has tried this in the real game yet. This is what should happen.

Your mounts, their armor and your dragon are kept, and are there again when the mod is back. So are the wild dragons, with their wounds, and the traps
you have set up. While the mod is away, none of them is in your world.

- **If Kiln stays,** War Horns, horse armor and Dragon Traps in bags and chests turn into items called "[Missing: …]". Leave them where they are: they are
  themselves again once the mod is back.
- **If Kiln goes too,** the game throws those items away for good. Only a backup brings them back.
- **The land** a dragon fight has torn up outside of bases is whole again after the server's next restart, with the mod or without it. Trees grow again
  as they do when you fell one yourself. What was destroyed in a base stays destroyed.

## Credits

- Horse base mesh, rig and the walk, trot, canter and gallop animations: "Horse Rigged All Gaits" by fdoss001,
  https://blendswap.com/blend/28627, CC0 1.0. Its eye texture is used as is.
- Sounds: hooves, saddle, blows and horn are Enshrouded's own, played from your game. The horse's voice is cut from recordings of real horses by
  Lefèvre, Sypherd and Mandel-Briefer (https://zenodo.org/records/14636641, CC BY 4.0), and by Piotrek Zyla and Frank Schulte (radio aporee,
  public domain). The dragon's voice and some calls of the other animals were made with ElevenLabs' model for sound effects.
  The blow of the dragon's dive is that of Orbital Strike in our own mod More Spells, made from public domain recordings by NASA, the National Park Service and
  PDSounds.org. NASA and the National Park Service do not endorse this mod.
- The fox, the snow leopard, the crocodile, the scorpion, the turtle, the dragon and all armor are our own work, with no third-party files.
- Everything else: Frostdev, MIT.

[CREDITS.md](../CREDITS.md) lists every recording with its page.
