# Changelog

## 1.0.0-beta.10

Requires Kiln 0.2.0-dev.33.46 or newer in the 0.2 series, or Kiln 1.0.3-beta.1 or newer, on the server and in the game of every player. Heights stays at 1.0.1.

### Fixed

- **Galloping with a controller:** clicking the left stick made you get off instead of gallop, because Sprint and Sneak share that click. Now push the stick and click to gallop, and click again or let go of the stick to slow down. Click with the stick at rest to get off. Nothing changes on a keyboard.

## 1.0.0-beta.9

Requires Kiln 0.2.0-dev.33.46 or newer in the 0.2 series, or Kiln 1.0.3-beta.1 or newer, on the server and in the game of every player. Comes with Heights 1.0.1; update both together.

### Smoother play

- **Fewer hitches:** most of what Riders works out now runs beside the game instead of holding it up, on the server and in your own game. You should notice it most when somebody joins a server, at a base with many mounts and feed troughs, and while riding.
- **Lighter models:** mounts, armor, stables and traps cost your graphics card less. The pictures are meant to look the same. This includes the Gryphon and the Fire Salamander of Heights.

### Feeding

- **The fox eats every raw meat**, not only Raw Game.
- **The game says what your mount eats:** in the message when it gets hungry, and on its card in the stable.

## 1.0.0-beta.8

Requires Kiln 0.2.0-dev.33.46 or newer in the 0.2 series, or Kiln 1.0.3-beta.1 or newer, on the server and in the game of every player.

### Mount packs

- **New mounts now come as their own download:** Riders of Embervale stays the size it is, and you add only the mounts you want. A pack goes on the server and into the game of every player, next to Riders of Embervale.
- **Clear words when something is missing:** if a server uses a pack you don't have, the message names the pack and the version you need.
- **Nothing gets lost:** if you take a pack out, its mounts rest in your stable with their name, armor and needs, and come back when the pack does.

### First pack: Riders of Embervale: Heights

Two mounts for steep places, each with a second coat, three armors (Patched Hide, Steel, Spellbound), voices of their own and a first ride that teaches what they can do.

- **Fire Salamander:** climbs cliffs and buildings just by riding at them, goes sideways along a wall, and comes down headfirst when you ride over an edge, all with the keys you ride with on the ground. It stores heat while it moves, faster beside a hot vent, and spends it on burning footprints, a short shield against fire, or a column of warm air that lifts gliders and Gryphons. Lava stays deadly.
- **Gryphon:** soars in the air that rises along ridges, catches a ledge with its talons to rest, and springs off again. Dive at an enemy and pull up at the right moment to rake it with both talons.
- **At home:** both sleep on the **Wide Straw Bed** and eat raw meat.
- **Server settings:** every ability can be turned off under **Mountain** in the server settings. That includes climbing buildings.

### Mounts that follow you

- **They keep your pace:** a mount that follows you now trots along behind you while you jog, instead of running up and walking in turns. This goes for the horse, pegasus, fox, snow leopard and Gryphon.

### Easier to find

- **How to put armor on:** every armor now says it in its own description: get off, open your stable with the War Horn or F10 and click the picture beside your mount's name.
- **Updates:** the launcher now tells you when a newer version of Riders is out. You need to get this one by hand once more.

### Clearer guide

- How to win each animal now stands in the guide in short steps. For the snow leopard it says what players asked: dodge its leaps, a shield doesn't stop them.
- A dedicated server that you start from the Kiln Launcher, or with Kiln's own tool for servers on Linux, prepares the mod's files by itself. The guide says when you still have to do it by hand.

### Fixed

- A mount that is resting keeps its health and its food, water and rest when you call another one.

## 1.0.0-beta.7

Requires Kiln 0.2.0-dev.33.44 or newer, on the server and in the game of every player.

### Riding: weight, hills and rough ground

- **Every mount has weight:** the back rises and falls with the stride, a start pushes off and a stop sits back. At a canter or gallop, horses, foxes and snow leopards go light over a crest and come down softly. A fox springs away; a crocodile, scorpion or turtle takes its time to get going and rolls on longer when you let go. Top speeds, turning and how hard you can brake are as before.
- **The view rides along:** it opens a little with your speed, moves with the stride and dips when you land. Choose Full, Soft or Off under **Ride feel** in your personal settings.
- **Feet find the ground:** legs reach for the ground in front of them, bend over rises and stretch into hollows instead of sliding through short hills, stones and dunes. The fox has a new walk, trot, canter and gallop.
- **Hills slow you down and speed you up:** riding uphill slows your mount down and costs more breath at a gallop; riding downhill builds extra speed that carries onto the flat, while very steep drops make your mount brace itself.
- **Help on rough paths:** mounts hop small ledges on their own when there is room to land, ease gently past small obstacles at their shoulder, and slow down before walls and cliffs, both while you ride and while they follow you. You can turn this off with **Auto pathing** under **Riding** in the server settings.
- **Snow and mud:** deep snow and mud slow a ridden mount down gently instead of cutting its speed in half. A snow leopard doesn't mind snow, and a crocodile and a turtle don't mind mud. Servers can change how much with **Slowed by snow and mud** under **Riding**.

### Stables and care

- **Six buildable pieces at the Workbench:** Straw Bed, Wide Straw Bed, Stall (with its own roof), Dragon Roost, Feed Trough (16-slot chest), and Water Trough. The recipes appear once you have your first mount or dragon. Place them inside any Flame Altar base. The Stall fits a horse, pegasus, fox or snow leopard; a crocodile, turtle or scorpion needs the Wide Straw Bed, a dragon the Dragon Roost.
- **Give each mount a place:** interact with a bed, stall or roost, or open `F10` → **Places** to pick a place and click a mount portrait. While players are nearby, stabled mounts really stand at their place, walk to troughs to eat and drink, graze, nap, and sleep at night. A snow leopard turns round and kneads its bed first. By default they stand bare at home so lying poses never clip heavy armor, while their saved armor returns as soon as you call them.
- **Get on right at home:** walk up to your mount in its stall, bed or roost and get on. It puts its armor on and you ride off.
- **Wandering (your choice per mount):** switch a mount from **Stays in its place** to **Out and about** in `F10`, and by day it walks around near home, greets the others, plays, scratches and rests. Servers set how far.
- **Three care needs (Food, Water, Rest):** needs slowly fall while you are in the game and your mount is out with you. Above 50% nothing changes; above 80% on all active needs grants a +5% stat bonus; below 50% stats drop smoothly down to 30% less at 0%. Feed by hand anywhere (`Sneak + Interact`, out or at home, or `/horse feed`), let mounts drink in or beside water, or let them rest on **Stay** or at home. Sent home without a place, mounts come back with at least 40% on every need.
- **Mounts go home by themselves:** a mount left more than 150 meters behind for a minute returns home on its own without losing needs on the way.
- **Optional runaway mounts (off by default):** servers that turn it on let neglected mounts kept at 0% too long gallop or fly off once unmounted and calm, returning their armor and waiting to be found and fed back. Use `F10` or `/horse mark` to mark their search area on your map.
- **Stable window and riding HUD:** `F10` shows Food, Water and Rest bars and each mount's place, plus the new **Places** visual picker. While riding, small icons appear beside your mount's bars only below 50% and pulse below 20% (can be hidden in your personal settings).
- **Fully configurable:** every need, timer, reach, bonus, auto-return distance, home body cap, armor-at-home behavior and runaway option lives in the new **Care** settings group. With care and life at home turned off, the mod plays as before.

### Repairs

- A rider who aims a staff holds it in one hand with its head toward the target. The arm looked broken before.
- Only sprinting costs stamina on the ground. Very fast horses used to pay for a canter too.
- On a snow leopard or a fox, the rider no longer sinks into its back at a run.
- Crocodiles, scorpions and turtles lean more with a slope across, so their lower feet reach the ground.
- Getting off waits for ground that is still loading, so you no longer drop out of the saddle in the air.
- Friends who follow a snow leopard's trail with you see its tracks all the way to the end.
- "Tame without quick keys" also works when you open the chat while you get on.
- A turtle can stop and draw into its shell after walking backward, and a sword reaches enemies in front of a crocodile's nose.
- Running out of Shroud time during the scene that finishes a wild dragon no longer kills you.
- Calling a mount that has no room to come no longer sends your waiting dragon away, and with automatic return off a dragon waits where you left it.
- `/dismount` in the air lands your dragon first, then you climb down. "Flight feel" also counts on your first dragon flight.
- The music of the dragon fight plays again after you host a second world without closing the game.
- Many smaller repairs to taming, armor, mounted fighting, the dragon and the stable's messages.

## 1.0.0-beta.6

- New personal option "Tame without quick keys" in Kiln's menu (`Insert`), on the Settings page under Riders of Embervale; off by default. The
  quick keys of every taming are then done for you, on the back of a wild mount and on a wild dragon. You still see every sign and everything the
  animal tries. It is for anyone who can't press keys quickly.
- The server and every player need this version together.

## 1.0.0-beta.5

- Whoever has only a dragon can make the War Horn too. Until now the Hunter offered it only after another animal was tamed.
- The messages for a new mount say how you open your stable: `F10`, `/horse`, or a War Horn from the Hunter.
- When you cannot get on a mount, the message says why and what helps, and the log has the reason. Until now nearly every case said "You cannot get on right now."
- If riding did not start with the game or the server, you read that before you give an animal your food.
- A seat from a dragon ride or from a ride that broke off could stay taken and block the next one. The mod now lets go of it until it is free.
- After you landed a pegasus you had just won in the air, the sign of a wild mount and the taming music came back for a moment. They don't any more,
  and the signs of a pegasus say "Pegasus" where they said "Wild horse" and "War Horse".

## 1.0.0-beta.4

- The dragon has new back legs with longer claws, and it walks, turns, stands and lands differently.

## 1.0.0-beta.3

- The four legendary armors, The Stolen Night and the Dragon Trap no longer need Vorgoth's Bound Essence, because a world has only one. They take
  materials from Cinder's Cradle instead.

## 1.0.0-beta.2

The first public beta. It was War Horse before; this is the same mod under its new name. Whoever had War Horse 1.0.0-beta.1 should keep their
horse with its name, coat and armor, their War Horn and their settings.

Requires Kiln 0.2.0-dev.33.36 or newer, on the server and in the game of every player.

**Back up your world first.** The mod's page says what we have played ourselves, what only bots have played, and what nobody has tried yet.

### Mounts to tame

- **Horses** live in small herds on open grass. Don't sprint near them, sneak the last stretch, feed one until it trusts you, get on and hold on while it bucks.
- Five more animals live in lands of their own, and each is won in its own way:
  - **Fox** (Veilwater Basin, and a white one in the Albaneve Summits): it runs off with a boot and hides. Go after it and find it.
  - **Snow leopard** (Albaneve Summits): follow its tracks until it hunts you. Step aside when it leaps, then feed it.
  - **Crocodile** (tar pools of the Blackmire): lure it out with raw meat, get on while it eats, and hold on when it rolls in the tar.
  - **Scorpion** (Kindlewastes): dodge its sting until it sticks in the ground, then jump on.
  - **Turtle** (Veilwater Basin): what looks like a small island is asleep. Feed it water plants, and defend it when others come for it.
- **The pegasus** is very rare. It lives alone on high, open ground, and you often see it in the air first. Keep still and it comes down; scare it and it flies
  off to another height nearby. Feed it as you feed a horse, only more, and get on: it takes you up into the sky and tries to throw you off there. The signs
  come quickly, and from rare on some come in pairs. Hold on until it gives up, and you fly it from there. Lose your grip and it carries you down and shakes you
  off on the ground.
- Each one is born with its own speed, stamina, jump, turning, health and strength, from common to legendary. A pegasus also has a gift for flight, and
  all of them count in the air: a fast one flies faster, one with much stamina stays up longer. Point at them in the stable to read what each one does. A
  pegasus you already had keeps what it was born with, and that counts now as well.

### The horn and the stable

- **The War Horn** opens your stable from anywhere, and there you call your mount. It comes after your first mount now, not before it: the Hunter can
  make it once you have tamed one. It is never used up.
- **The stable** has room for up to 8 mounts, and one of them is out with you. Open it with `F10`, `/horse`, or the horn: call,
  send home, name, dress or set free.
- On foot your mount follows you or waits. While it follows you it also fights beside you: it goes at what hurts you and at what you hit, each animal with its own
  moves. The turtle jumps and slams down on your enemies.
- It takes hits for you and can fall, but it is never lost: help it up, or let it rest and call it again.

### Riding

- From a walk to a gallop, with jumps and stamina of its own. Your weapons keep working from its back.
- Each animal has something only it can do: the horse rears and kicks, fox and leopard gather for a long leap and pounce, the crocodile lies low,
  grabs and rolls, the scorpion has claws, a sting and a guard, and the turtle draws into its shell, which keeps blows off you both.
- **The pegasus** flies: dive, climb, beat its wings, hover and roll. It no longer dies from a soft landing far below where it took off.
- **Water:** every mount wades and swims with you, and the crocodile dives. You can get on the turtle and the crocodile while they swim, too.
- **Tar:** in the pools of the Blackmire every mount sinks but the crocodile. Ride for the bank before it closes over you.

### Armor

- Seven kinds of horse armor, from patched hide to emberflight, each better than the one before. The Blacksmith makes them.
- Four legendary ones above them, which also help whoever is in the saddle: one heals, one brings mana back, one hides you from enemies, and one
  lets you stay longer in the Shroud.
- The pegasus can wear all of them. Without armor it wears nothing at all now, not even a saddle or a bridle: it looks as it did in the wild, and you ride it
  bareback. Fox, leopard, crocodile, scorpion and turtle wear Patched Hide, Steel and Spellbound, made to fit each.

### Dragons

- **Wild dragons** come now and then where the Shroud is near. They burn its creatures, and sometimes they dive at you. They roar first.
- **The dragon fight:** once you have seen a dragon, the Hunter can make a Dragon Trap. Set it up in a clearing far from any base, hide, and bring down
  the net while the dragon eats. The net doesn't hold it for long: it fights on the ground and from the air until it lies there dazed.
- **Harpoons** stand at the two posts of the trap. While the dragon flies, aim one with your view: marks show you whether it is near enough and where to aim, and
  after each shot you read how close it was. Two chains at once pull the dragon down out of the sky.
- **Your choice:** finish it for what it leaves behind, or climb on. Then it takes you up into the sky, and it is yours if you stay on.
- **The fight has its own music**, and it follows what happens: the wait at the bait, the ground, the air, the dive, the last act, her end, and the ride on her. Taming a
  pegasus has its own, too. Your music volume counts for it, and you can switch it off in your settings ("Riders music").
- **A dragon of your own** has its place in your stable, and comes when you call it there. Walk with it, fly it, and breathe its fire. It burns your
  enemies, and leaves bases alone unless the server allows it.
  - **It fights with its body, too:** a bite with Attack, and on the default keys `G`, `T`, `Y` and `K` a wing swipe, a slam, a tail lash and a gust of its wings.
  - **The dive strike:** dive steeply from high up, and it crashes into the ground, throws the enemies around it, tears open a crater and climbs out. It costs much of
    its breath and needs a rest afterwards. Press Jump to pull out in time.
  - **It fights beside you** when you are off its back, and breathes fire only when no player is in the way.
- **The Stolen Night** is its armor: a whole night sky on its wings.

### On your screen and in the settings

- A small panel shows your mount's health, stamina and what it is doing. You can move it in Kiln's HUD editor.
- The server's rules are in Kiln's Settings page: whether mounts must be tamed, how many live in the wild, who may ride yours, how hard the taming
  and the dragons are, what fire destroys, and more. There you also find your own choices, such as a calmer camera and more time for the keys.
- `/horse` for everyone, and more commands for admins: the README lists them all.
- English, French and German.
