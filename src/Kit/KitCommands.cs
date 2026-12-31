// SPDX-License-Identifier: MIT
// /horse (and /warhorse): for everybody, about their own horse; give, list and remove are an admin's, about anybody's; mount, look, herd, lean and dragon are
// for trying things out. /dismount is the riding code's own command.
using System.Globalization;
using Kiln;

namespace WarHorse;

/// <remarks>
/// All of /horse has to be in this one class. Kiln takes the commands class by class, and the same mod's second class with a /horse replaces the first one's
/// without a word: /horse lean and /horse herd were in the mod's own class once, and never there in the game.
/// </remarks>
internal sealed class KitCommands(KitServer server, Func<Herd?> herd, Func<WildHerds?> wild, Func<WildDragons?> dragons, Func<DragonRides?>? rides = null, Func<Hunts?>? hunts = null, Func<OwnDragons?>? own = null)
{
    [Command("horse", Description = "Opens your stable.", Aliases = ["warhorse"])]
    private void Window(CommandContext c)
    {
        var player = Own(c);
        if (!server.Open(player)) c.Reply(Texts.For(player, "cmd/no-window"));
    }

    [Command("horse call", Description = "Calls your mount.")]
    private Task Call(CommandContext c) => Say(c, Stable.Call);

    [Command("horse home", Description = "Sends your mount home.")]
    private Task Home(CommandContext c) => Say(c, Stable.SendHome);

    [Command("horse follow", Description = "Your mount follows you. A dragon waits and can defend you if the server allows it.")]
    private Task Follow(CommandContext c) => OrderOrDragon(c, false, Stable.Follow);

    [Command("horse stay", Description = "Your mount waits where it is.")]
    private Task Stay(CommandContext c) => OrderOrDragon(c, true, Stable.Stay);

    [Command("horse feed", Description = "Feeds your mount by hand.")]
    private Task Feed(CommandContext c) => Say(c, Stable.Feed);

    [Command("horse mark", Description = "Marks the search area of a mount that ran away on your map.")]
    private void MarkRunaway(CommandContext c)
    {
        var player = Own(c);
        c.Reply(Stable.MarkRunaway(player).For(player));
    }

    private Task OrderOrDragon(CommandContext c, bool stay, Func<EntityId, Task<StableReply>> horseOrder)
    {
        var player = Own(c);
        if (Stable.StateOf(player) is not { IsOut: true } && own?.Invoke()?.Order(player, stay) is { } reply)
        {
            if (reply.Key is { Length: > 0 }) c.Reply(reply.For(player));
            return Task.CompletedTask;
        }
        return Say(c, horseOrder);
    }

    [Command("horse give", Description = "Gives a player a mount: its coat, and how good it is (rare, or six numbers from 0 to 100).", Permission = CommandPermission.Admin)]
    private async Task Give(CommandContext c, Player player, [Greedy] string horse = "")
    {
        var reader = c.Source.Player;
        if (HorseWish.Read(horse, () => (ulong)Random.Shared.NextInt64()) is not { } wish)
            throw new CommandException(Texts.For(reader, "admin/horse-words", string.Join(", ", Liveries.All.Select(l => l.Key)), string.Join(", ", Enum.GetNames<HorseRarity>()).ToLowerInvariant()));
        c.Reply((await Stable.Give(player.Entity, wish.Coat, wish.Gifts)).For(reader));
    }

    [Command("horse mount", Description = "One of each animal that can be ridden, to try them out: it stands before you at once. Say which, or all: then you have one of each at home.", Permission = CommandPermission.Admin)]
    private async Task Mount(CommandContext c, [Greedy] string animal = "")
    {
        var player = Own(c);
        if (animal.Trim().Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var one in Mounts.All.Where(one => Stable.HorsesOf(player).All(horse => horse.NeedsPack is not null || Mounts.Of(horse.Livery) != one)).ToList())
                c.Reply((await Stable.Give(player, one.Coats[0].Key)).For(player));
            return;
        }
        if (AnimalNames.Find(animal) is not { } look)
            throw new CommandException(Texts.For(player, "admin/mount-words", string.Join(", ", Mounts.All.Select(m => m.Key))));
        c.Reply((await Stable.ToTry(player, look.Key)).For(player));
    }

    [Command("horse list", Description = "Lists a player's mounts with their numbers.", Permission = CommandPermission.Admin)]
    private void List(CommandContext c, Player player)
    {
        var horses = Stable.HorsesOf(player.Entity);
        if (horses.Count == 0) c.Reply(Texts.For(c.Source.Player, "admin/no-horse"));
        for (var i = 0; i < horses.Count; i++) c.Reply(LineOf(i + 1, horses[i], player.Entity, (key, args) => Texts.For(c.Source.Player, key, args)));
    }

    [Command("horse look", Description = "Shows your mount in another coat or armor, to try it out. Without a name it looks as it should again.", Permission = CommandPermission.Admin)]
    private void Look(CommandContext c, [Greedy] string name = "")
    {
        var player = Own(c);
        c.Reply(Stable.TryLook(player, HorseWish.AsNamed(name)).For(player));
    }

    [Command("horse herd", Description = "Puts a small wild herd in front of you, to try out taming. It is gone once nobody sees it any more. Horses, if you don't say which animal.", Permission = CommandPermission.Admin)]
    private async Task Wild(CommandContext c, [Greedy] string animal = "")
    {
        var player = Own(c);
        var kind = animal.Trim().Length == 0 ? Mounts.Default : AnimalNames.Find(animal, static m => m.Wild is not null) is { } look ? Mounts.Of(look.Key) : null;
        if (kind is null) throw new CommandException(Texts.For(player, "admin/mount-words", string.Join(", ", Mounts.All.Where(m => m.Wild is not null).Select(m => m.Key))));
        c.Reply((wild() is { } herds && World.Transform(player) is { } at ? await herds.Visit(player, at.YawDegrees, kind) : StableReply.No("horse/not-ready")).For(player));
    }

    [Command("horse find", Description = "Where the nearest wild one of an animal lives, marked on your map and compass. Without a name it is the one that flies. /horse find off takes the mark away.", Permission = CommandPermission.Admin)]
    private async Task Nearest(CommandContext c, [Greedy] string animal = "")
    {
        var player = Own(c);
        var typed = animal.Trim();
        if (typed.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            wild()?.Forgets(player);
            c.Reply(Texts.For(player, "admin/find-off"));
            return;
        }
        // A dragon has no home. How one is met instead, unless none comes on this server.
        if (typed.Equals("dragon", StringComparison.OrdinalIgnoreCase))
        {
            c.Reply(Texts.For(player, dragons() is { ComesByItself: false } ? "admin/dragon-off" : "admin/find-dragon"));
            return;
        }
        var kind = typed.Length == 0 ? Mounts.Winged : AnimalNames.Find(typed, static m => m.Wild is not null) is { } look ? Mounts.Of(look.Key) : null;
        if (kind is null) throw new CommandException(Texts.For(player, "admin/mount-words", string.Join(", ", Mounts.All.Where(m => m.Wild is not null).Select(m => m.Key))));
        if (wild() is not { } herds || World.Transform(player) is not { } at)
        {
            c.Reply(Texts.For(player, "horse/not-ready"));
            return;
        }
        void Says(IReadOnlyList<StableReply> lines)
        {
            if (lines.Count > 0) c.Reply(string.Join(" ", lines.Select(line => line.For(player))));
        }
        var (now, then) = herds.Seek(player, at.Position, kind);
        Says(now);
        Says(await then);
    }

    [Command("horse lean", Description = "In the air: your horse leans on your screen as soon as you steer. Again: it leans as before.", Permission = CommandPermission.Admin)]
    private void Lean(CommandContext c)
    {
        var player = Own(c);
        c.Reply((herd()?.Saddle.SwitchLead(player) ?? StableReply.No("horse/not-ready")).For(player));
    }

    [Command("horse dragon shroud", Description = "A wild dragon comes now, for a creature of the Shroud near you.", Permission = CommandPermission.Admin)]
    private void DragonForShroud(CommandContext c) => Dragon(c, (d, player) => d.Call(player, new(DragonVisit.Shroud)));

    [Command("horse dragon me", Description = "A wild dragon comes now, for you. One dive, and it burns.", Permission = CommandPermission.Admin)]
    private void DragonForMe(CommandContext c) => Dragon(c, (d, player) => d.Call(player, new(DragonVisit.Player)));

    [Command("horse dragon stand", Description = "A wild dragon circles so many meters above you and does nothing else, to be looked at.", Permission = CommandPermission.Admin)]
    private void DragonToLookAt(CommandContext c, [Range(DragonNumbers.LooksLeast, DragonNumbers.LooksMost)] int metres = (int)DragonNumbers.Height) =>
        Dragon(c, (d, player) => d.Call(player, new(DragonVisit.Look, Height: metres)));

    [Command("horse dragon ride", Description = "A wild dragon comes and you sit on its back, up in the air, to try out how it is tamed. With \"weak\" it is as tired as after a fight on the ground.", Permission = CommandPermission.Admin)]
    private void DragonToRide(CommandContext c, [Greedy] string how = "")
    {
        var player = Own(c);
        // The one that has smelled a bait would come for the rider instead, and the trap would stand there for nothing.
        if (hunts?.Invoke() is { Busy: true }) c.Reply(StableReply.No("dragon-hunt/already").For(player));
        else c.Reply((rides?.Invoke()?.Begin(player, how.Trim().Equals("weak", StringComparison.OrdinalIgnoreCase) ? DragonRideRow.Ground : DragonRideRow.Air) ?? StableReply.No("admin/dragon-none")).For(player));
    }

    [Command("horse dragon trap", Description = "A trap stands before you, and a wild dragon has smelled its bait, to try out the hunt. Shoot one of the two glowing cores while it eats, and the net falls.", Permission = CommandPermission.Admin)]
    private void DragonToTrap(CommandContext c)
    {
        var player = Own(c);
        c.Reply((hunts?.Invoke()?.Begin(player) ?? StableReply.No("admin/dragon-none")).For(player));
    }

    [Command("horse dragon next", Description = "In the fight at a trap: the next part of it begins at once. The net falls, it bursts, the dragon takes to the air, once more, and it is beaten.", Permission = CommandPermission.Admin)]
    private void DragonGoesOn(CommandContext c)
    {
        var player = Own(c);
        c.Reply((hunts?.Invoke()?.Next(player) ?? StableReply.No("admin/dragon-none")).For(player));
    }

    [Command("horse dragon do", Description = "In the fight at a trap: the dragon begins one blow or one piece in the air that you name, to try it out. Without a name, or with a wrong one, it lists them all.", Permission = CommandPermission.Admin)]
    private void DragonBegins(CommandContext c, [Greedy] string name = "")
    {
        var player = Own(c);
        if (HuntOrder.Of(name.Trim()) is { } order)
        {
            c.Reply((hunts?.Invoke()?.Do(player, order) ?? StableReply.No("admin/dragon-none")).For(player));
            return;
        }
        // Each with its name in the reader's language, a few to a line: a line of chat is short.
        c.Reply(Texts.For(player, "dragon-hunt/do-list"));
        foreach (var line in HuntOrder.All.Select(o => o.Key is { } key ? $"{o.Word} ({Texts.For(player, key)})" : o.Word).Chunk(5)) c.Reply(string.Join(", ", line));
    }

    [Command("horse dragon mine", Description = "Puts you on a borrowed dragon, up in the air, to try out how it flies and breathes fire. It wears what your own dragon wears, and has its color unless you name one.", Permission = CommandPermission.Admin)]
    private void DragonOfMine(CommandContext c, [Greedy] string looks = "") => Mine(c, (all, player) => all.Begin(player, looks));

    [Command("horse dragon give", Description = "Gives you a tamed dragon to keep, with a place in your stable. You can name its color.", Permission = CommandPermission.Admin)]
    private void DragonToKeep(CommandContext c, [Greedy] string looks = "") => Mine(c, (all, player) => all.Give(player, looks));

    [Command("horse dragon call", Description = "Calls your own dragon, as your stable does.", Permission = CommandPermission.Admin)]
    private void DragonComes(CommandContext c) => Mine(c, (all, player) => all.Call(player));

    [Command("horse dragon home", Description = "Your own dragon flies home.", Permission = CommandPermission.Admin)]
    private void DragonGoesHome(CommandContext c) => Mine(c, (all, player) => all.Home(player));

    [Command("horse dragon free", Description = "Sets your own dragon free for good.", Permission = CommandPermission.Admin)]
    private void DragonIsFree(CommandContext c) => Mine(c, (all, player) => all.Free(player));

    [Command("horse dragon size", Description = "How big tamed dragons are, in percent, to find the right size: 60 to 120. The one that is out changes at once, and the server's settings keep it. Without a number it says how big they are now.", Permission = CommandPermission.Admin)]
    private void DragonIsSoBig(CommandContext c, [Greedy] string percent = "") => Mine(c, (all, _) => all.Resize(percent));

    [Command("horse dragon end", Description = "Sends the dragon away. Again: it is gone at once.", Permission = CommandPermission.Admin)]
    private void DragonGoes(CommandContext c) => Dragon(c, (d, player) => own?.Invoke()?.Stop(player) ?? rides?.Invoke()?.Stop() ?? hunts?.Invoke()?.Stop() ?? d.SendAway());

    [Command("horse dragon kill", Description = "The dragon that is here gets its last blow from you: it falls, dies and leaves its things.", Permission = CommandPermission.Admin)]
    private void DragonDies(CommandContext c) => Dragon(c, (d, player) => d.Kill(player));

    [Command("horse dragon where", Description = "How the dragons of this world are, and how long you have waited for one.", Permission = CommandPermission.Admin)]
    private void DragonsAre(CommandContext c)
    {
        var player = Own(c);
        foreach (var line in dragons()?.Where(player) ?? [StableReply.No("admin/dragon-none")]) c.Reply(line.For(player));
    }

    [Command("horse music", Description = "Plays a piece of the mod's music to you, to hear it. Name its layers after it to hear only those: beat, metal, grand. The same piece again with other layers goes on where it is. Without a name it lists them all, and off ends it.", Permission = CommandPermission.Admin)]
    private void Music(CommandContext c, [Greedy] string what = "")
    {
        var player = Own(c);
        var words = what.Split((char[])[' ', ','], StringSplitOptions.RemoveEmptyEntries);
        var layers = 0;
        var known = words.Skip(1).All(w => Enum.TryParse<TuneLayer>(w, ignoreCase: true, out var layer) && Enum.IsDefined(layer) && (layers |= 1 << (int)layer) != 0);
        var off = words is [var end] && end.Equals("off", StringComparison.OrdinalIgnoreCase);
        var piece = words.Length > 0 && known ? RidersMusic.Score?.Find(words[0].ToLowerInvariant()) : null;
        if (off || piece is not null)
        {
            var told = RidersMusic.Try(player, new(piece?.Name ?? "", (byte)layers));
            c.Reply(!told ? Texts.For(player, "music/cant") : off ? Texts.For(player, "music/off") : Texts.For(player, "music/plays", piece!.Name));
            return;
        }
        c.Reply(Texts.For(player, "music/list"));
        foreach (var line in RidersMusic.Score?.Pieces.Select(p => p.Name).Chunk(8) ?? []) c.Reply(string.Join(", ", line));
    }

    private void Mine(CommandContext c, Func<OwnDragons, EntityId, StableReply> ask)
    {
        var player = Own(c);
        c.Reply((own?.Invoke() is { } all ? ask(all, player) : StableReply.No("admin/dragon-none")).For(player));
    }

    private void Dragon(CommandContext c, Func<WildDragons, EntityId, StableReply> ask)
    {
        var player = Own(c);
        c.Reply((dragons() is { } all ? ask(all, player) : StableReply.No("admin/dragon-none")).For(player));
    }

    /// <remarks>It can't be undone, so with several horses it has to be said which one.</remarks>
    [Command("horse remove", Description = "Takes a player's mount away for good; its number is the one in the list.", Permission = CommandPermission.Admin)]
    private async Task Remove(CommandContext c, Player player, [Range(0, HorseView.MostHorses)] int number = 0)
    {
        var horses = Stable.HorsesOf(player.Entity);
        if (number > horses.Count || number == 0 && horses.Count > 1)
        {
            c.Reply(StableReply.No("admin/which-horse", horses.Count).On(horses.Select(h => Mounts.Of(h.Livery)).FirstOrDefault(m => !m.Words.AsTheHorse)).For(c.Source.Player));
            List(c, player);
            return;
        }
        c.Reply((await Stable.Remove(player.Entity, horses.Count == 0 ? null : horses[Math.Max(0, number - 1)].Id)).For(c.Source.Player));
    }

    /// <summary>"2. Nightmare: Black, Epic, At home. Speed 74, Stamina 68, ..."</summary>
    internal static string LineOf(int number, HorseState horse, EntityId owner, Func<string, object[], string> text)
    {
        var card = HorseCard.Of(horse, owner);
        if (horse.NeedsPack is { } pack) return $"{number}. {StablePainter.NameOf(card, text)} — {text("window/pack", [pack])}";
        var status = CardStatus.Of(card, card.RestSeconds);
        var gifts = Enum.GetValues<HorseGift>().Where(g => g != HorseGift.Flight || card.HasWings)
            .Select(g => $"{text(StablePainter.GiftKeys[(int)g], [])} {Math.Round(card.Gift(g) * 100).ToString(CultureInfo.InvariantCulture)}");
        var armor = horse.Armor is null ? "" : " " + text(HorseArmors.Find(horse.Armor)?.NameKey ?? "armor/unknown", []) + ".";
        return text("admin/horse-line", [number, StablePainter.NameOf(card, text), text(Liveries.CoatKeyOf(horse.Livery), []),
            text(StablePainter.RarityKeys[(int)horse.Gifts.Rarity], []), text(Mounts.Of(horse.Livery).Words[status.Key], status.Args), string.Join(", ", gifts)]) + armor;
    }

    private static EntityId Own(CommandContext c)
    {
        if (!c.Source.IsPlayer || c.Source.Player.IsNone) throw new CommandException(Texts.For(EntityId.None, "cmd/players-only"));
        return c.Source.Player;
    }

    private static async Task Say(CommandContext c, Func<EntityId, Task<StableReply>> ask)
    {
        var player = Own(c);
        var reply = await ask(player);
        if (reply.Key is { Length: > 0 }) c.Reply(reply.For(player));
    }
}

/// <summary>The horse an admin asks for, in words: a coat, and how good it is.</summary>
internal readonly record struct HorseWish(string Coat, HorseGifts Gifts)
{
    /// <summary>
    /// "black", "legendary", "grey rare", "random", "bay 90 50 50 40 60 50" (speed, stamina, jump, turning, health and strength out of 100, and
    /// flight for one with wings) or "bay 80" for all of them; in any order, with commas or without. Nothing at all is the horse everybody got
    /// before horses were tamed. Null: something else.
    /// </summary>
    internal static HorseWish? Read(string words, Func<ulong> seed)
    {
        List<string> name = [];
        HorseGifts? gifts = null;
        List<double> numbers = [];
        foreach (var word in words.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (double.TryParse(word, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) && number is >= 0 and <= 100) numbers.Add(number / 100);
            else if (gifts is null && word.Equals("random", StringComparison.OrdinalIgnoreCase)) gifts = HorseGifts.Deal(seed(), flies: true);
            else if (gifts is null && char.IsLetter(word[0]) && Enum.TryParse<HorseRarity>(word, ignoreCase: true, out var rarity)) gifts = Dealt(rarity, seed);
            else name.Add(word);
        }
        var coat = name.Count == 0 ? Liveries.Default : AnimalNames.Exact(AsNamed(string.Join(' ', name)))?.Key;
        if (coat is null) return null;
        // One with wings has one gift more, and no other has it.
        var flies = Liveries.Flies(coat);
        if (!flies && gifts is not null) gifts = gifts with { Flight = 0 };
        if (numbers.Count > 0)
        {
            if (gifts is not null) return null;
            if (numbers.Count == 1) numbers = [.. Enumerable.Repeat(numbers[0], flies ? 7 : 6)];
            if (numbers.Count is < 6 or > 7) return null;
            gifts = new(numbers[0], numbers[1], numbers[2], numbers[3], numbers[4], numbers[5], numbers.Count > 6 ? Math.Max(numbers[6], HorseGifts.LeastFlight) : 0);
        }
        return new(coat, gifts ?? HorseGifts.Average);
    }

    /// <summary>What somebody typed, as the coats and looks are named: "gray" is as good as "grey".</summary>
    internal static string AsNamed(string typed) => typed.Replace("gray", "grey", StringComparison.OrdinalIgnoreCase);

    /// <summary>One in a hundred is legendary, so this takes some deals.</summary>
    private static HorseGifts Dealt(HorseRarity rarity, Func<ulong> seed)
    {
        for (var i = 0; i < 20_000; i++)
            if (HorseGifts.Deal(seed(), flies: true) is var gifts && gifts.Rarity == rarity) return gifts;
        return HorseGifts.Average;
    }
}
