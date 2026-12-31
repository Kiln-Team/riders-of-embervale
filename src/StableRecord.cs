// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Serialization;
using Kiln;

namespace WarHorse;

/// <summary>One horse of a player's stable. Saved with the character in this world: members only get added. The state of the horse whose turn it
/// is lives in the <see cref="HorseRecord"/>; this is a copy of it then (<see cref="StableRecord.Agree"/>).</summary>
internal sealed class TamedHorse
{
    public Guid Id { get; set; }
    /// <summary>Its record with Kiln.Pets; empty while it stands in its stall and another one's turn it is.</summary>
    public Guid Pet { get; set; }
    /// <summary>Its hair, for life: one of the <see cref="Liveries"/>.</summary>
    public string Coat { get; set; } = Liveries.Default;
    /// <summary>Which animal it is (<see cref="Mount.Key"/>), or one that only a later version knows; null in a save from before this was written down.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Animal { get; set; }
    // Keep the permanent id and the last display name. Neither requires the pack to be installed.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Pack { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PackName { get; set; }
    public HorseGifts Gifts { get; set; } = HorseGifts.Average;
    /// <summary>The same as it flies with them and as its owner reads them: a save can have one with wings and no number for them.</summary>
    internal HorseGifts ShownGifts => IsAway ? Gifts : Gifts.For(Coat);
    /// <summary>What it wears, one of the <see cref="HorseArmors"/>, or null for nothing. Only here: an older version would forget it. One that
    /// this version doesn't know stays as it is.</summary>
    public string? Armor { get; set; }
    /// <summary>What an admin wants to see it as, to try that out (<see cref="HorseKeeper.TryLook"/>), or null: its coat and what it wears.</summary>
    public string? Look { get; set; }
    /// <summary>The name its owner gave it, or null.</summary>
    public string? Name { get; set; }
    /// <summary>When it came to its owner (UTC).</summary>
    public DateTime TamedAt { get; set; }

    /// <summary>Stored heat, 0 to 1. Only an animal that stores it writes this.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Heat { get; set; }
    // As in the HorseRecord.
    public double? Share { get; set; }
    public int? HealthMax { get; set; }
    public DateTime? HomeSince { get; set; }
    public DateTime? FellAt { get; set; }
    public bool Comes { get; set; }

    /// <summary>Food, water and rest (0 to 1 each), plus runaway state. Null on saves from before care existed (starts at 100%).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CareRecord? Care
    {
        get;
        set
        {
            value?.Sanitize();
            field = value;
        }
    }


    /// <summary>Assigned stable place in this world, or null when the mount has no place yet.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? HomePlace { get; set => field = value == Guid.Empty ? null : value; }

    /// <summary>Whether this mount may stroll around the yard by day when home wandering is enabled (false by default).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool WandersAtHome { get; set; }

    /// <summary>What a later version writes about it beside all this. This one only keeps it.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>This version doesn't know its kind or its coat: a later version has it, or the file of its animal is gone or has a fault. It stays in the save as it is, with all it has, until a version
    /// comes that knows it. Nobody makes a horse of it, and nobody gives it another coat of its own kind either.</summary>
    internal bool IsAway => Liveries.Find(Coat) is null || Animal is not null && Mounts.Find(Animal) is null ||
        Pack is not null && (Mounts.Of(Coat).ModId != Pack || Mounts.Of(Coat).Key != Animal);
    internal string? NeedsPack => Pack is not null && IsAway ? PackName ?? Pack : null;

    /// <summary>What the save has of one that can't be read (<see cref="Unreadable"/>), to be written back as it is; null for any other.</summary>
    internal JsonElement? Saved { get; private init; }
    /// <summary>Why it can't be read, for the log.</summary>
    internal string Fault { get; private init; } = "";
    /// <summary>It is away like one of a later version (<see cref="IsAway"/>), and nothing at all is known or noted of it.</summary>
    internal bool IsUnread => Unread.Is(Coat);

    /// <summary>One that is in the save, but can't be read. Its number and its name are taken from there where they can be.</summary>
    internal static TamedHorse Unreadable(JsonElement saved, string fault)
    {
        return new()
        {
            Saved = saved, Fault = fault, Coat = Unread.One,
            Id = Guid.TryParse(Its(nameof(Id)), out var known) ? known : Guid.Empty,
            Name = HorseKeeper.CleanName(Its(nameof(Name))),
        };

        string? Its(string word)
        {
            try { return saved.ValueKind == JsonValueKind.Object && saved.TryGetProperty(word, out var its) && its.ValueKind == JsonValueKind.String ? its.GetString() : null; }
            // Half a sign in it: that costs only this word, and not the others their stable.
            catch (InvalidOperationException) { return null; }
        }
    }

    /// <summary>The coat as its owner's screen is told it. Another animal can have one with the name of a horse's, and must not be shown as that horse.</summary>
    internal string ShownCoat => Liveries.Find(Coat) is not { } known ? Coat : IsAway ? $"{Animal}-{Coat}" : known.Key;

    /// <summary>In a save from before this was written down it isn't said which animal it is. The coat says it, also where a hand in the save has changed only that.</summary>
    internal bool IsUnsaid => !IsAway && (Animal != Mounts.Of(Liveries.Known(Coat)).Key || Pack != Mounts.Of(Coat).Pack?.Source.Id);
    internal void Say()
    {
        if (IsAway) return;
        var mount = Mounts.Of(Liveries.Known(Coat));
        Animal = mount.Key;
        Pack = mount.Pack?.Source.Id;
        PackName = mount.Pack?.Source.Name;
    }

    internal void Read(HorseRecord from)
    {
        if (IsUnread) return;
        // Where a horse can be given another coat, the armour in the colours of the old one was part of that look.
        var another = Coat != from.Livery;
        if (another)
        {
            // Nothing on is the look of one whose kind came without armour, as those with wings did.
            if (Liveries.Find(Coat) is { } old && Armor == old.Armor) Armor = Liveries.Find(from.Livery)?.Armor;
            Gifts = Gifts.For(from.Livery);
            Pack = PackName = null;
            Animal = null;  // the coat says it, and it can be a horse no more
        }
        (Pet, Coat, Name, Share, HealthMax, HomeSince, FellAt, Comes) =
            (from.Pet, from.Livery, from.Name, from.Share, from.HealthMax, from.HomeSince, from.FellAt, from.Comes);
        if (another) Say();
    }

    internal void Write(HorseRecord to)
    {
        if (IsUnread) return;
        (to.Pet, to.Livery, to.Name, to.Share, to.HealthMax, to.HomeSince, to.FellAt, to.Comes) =
            (Pet, Coat, Name, Share, HealthMax, HomeSince, FellAt, Comes);
    }
}

/// <summary>An armour that is its player's and on no horse.</summary>
internal sealed class OwedArmor
{
    public Guid Id { get; set; }
    public string Armor { get; set; } = "";
    /// <summary>It is in the bag, but the bag may not be on the disk yet.</summary>
    public bool Given { get; set; }
    /// <summary>How many like it were in the bag before: only more than these show that it got there.</summary>
    public int Had { get; set; }
}

/// <summary>An armour that a horse has on already and the bag may still have.</summary>
internal sealed class ArmorPayment
{
    /// <summary>Kiln takes one item for this, whatever happens and however often it is asked.</summary>
    public Guid Request { get; set; }
    public Guid Horse { get; set; }
    public string Armor { get; set; } = "";
    /// <summary>What the horse had on until then, or null.</summary>
    public string? Before { get; set; }
}

/// <summary>
/// All horses of a character in this world. One of them is the <see cref="Chosen"/> one: it was called last, and only it can be out. The
/// <see cref="HorseRecord"/> is its note, the same as before there were stables, so that an older version of the mod finds a horse of its owner
/// whatever this one did. The others need no record with Kiln.Pets: losing one there loses no horse.
/// </summary>
internal sealed class StableRecord
{
    /// <summary>The key in <see cref="CharacterData"/>.</summary>
    internal const string Key = "stable";

    /// <summary>In the order they came.</summary>
    [JsonConverter(typeof(OneByOne))]
    public List<TamedHorse> Horses { get; set; } = [];
    public Guid Chosen { get; set; }
    /// <summary>Nothing asks for this any more: the horn had told this player where horses come from, when it still called one. It is in the saves.</summary>
    public bool ToldOfTheWild { get; set; }
    /// <summary>This player has been told how to come near a herd, or has tamed a horse.</summary>
    public bool KnowsHerds { get; set; }
    /// <summary>Goes into the player's bag as soon as there is room.</summary>
    public List<OwedArmor> Owed { get; set; } = [];
    /// <summary>Null when no armour is on its way onto a horse.</summary>
    public ArmorPayment? Paying { get; set; }
    /// <summary>The note about the one whose turn it is couldn't be read, and this stable has gone on without it. The save still has that note as it was: whoever can read it again finds an old one.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoteIsOld { get; set; }

    /// <summary>What a later version writes of a stable beside all this. This one only keeps it.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Rest { get; set; }

    /// <summary>Stands in for a stable that can't be read at all: one that nobody can call, name, dress or set free, and nothing comes into it.</summary>
    internal static StableRecord Unreadable()
    {
        var all = new TamedHorse { Id = Guid.NewGuid(), Coat = Unread.All };
        return new() { Horses = [all], Chosen = all.Id };
    }

    /// <summary>It is only a stand-in (<see cref="Unreadable"/>): whatever is written into it is lost.</summary>
    internal bool IsUnread => Horses is [{ Coat: Unread.All }];

    internal TamedHorse? TheChosen => Find(Chosen);
    internal TamedHorse? Find(Guid id) => id == Guid.Empty ? null : Horses?.Find(h => h?.Id == id);

    /// <summary>
    /// Brings the two notes together. Whoever looks at either does this first. A horse from before there were stables is the first of this one.
    /// With a record with Kiln the horse's own note is right, whichever version wrote it; without one it says nothing.
    /// </summary>
    internal void Agree(HorseRecord record, DateTime now)
    {
        if (NoteIsOld && !record.IsUnread)
        {
            // Whoever it tells of may be at home by now, or nobody's, and another one's turn it is: that one mustn't become what stands there.
            record.Forget();
            NoteIsOld = false;
        }
        // The one whose turn it is can't be read, not even its number: it isn't gone, and none is made anew for its note.
        if (TheChosen is null && Chosen != Guid.Empty && Horses?.Find(h => h is { IsUnread: true } && h.Id == Guid.Empty) is { } lost) lost.Id = Chosen;
        if (Owed is null || Owed.Exists(o => o is not { Armor.Length: > 0 } || o.Id == Guid.Empty)
            || Horses is null || Horses.Exists(h => h is not { Gifts: not null, Coat: not null } || h.Id == Guid.Empty || h.Armor == HorseArmors.Unnamed || h.IsUnsaid)) Mend();
        if (record.HasHorse && TheChosen is null)
        {
            if (Horses!.Find(h => h.Pet == record.Pet) is { } known) Chosen = known.Id;
            // Of a later version's animal nobody here knows what it wore.
            else if (record.Livery is { } coat && Liveries.Find(coat) is null) Add(new TamedHorse { TamedAt = now, Coat = coat, Look = record.Look }, choose: true);
            // It wore what every horse of its coat wore then. An admin may have been trying out another coat on it.
            else
            {
                var look = Liveries.Find(Liveries.Known(record.Livery))!;
                Add(new TamedHorse { TamedAt = now, Coat = look.Key, Gifts = HorseGifts.Average.For(look.Key), Armor = look.Armor, Look = HorseModels.AsBefore(record.Look) }, choose: true);
            }
        }
        if (Horses!.Count == 0) return;
        if (TheChosen is not { } mine) Chosen = (mine = Next).Id;
        if (mine.IsUnread || mine.NeedsPack is not null) return;
        NoteIsOld = record.IsUnread;
        if (!record.HasHorse)
        {
            mine.Write(record);
            return;
        }
        mine.Read(record);
        if (mine.IsAway) return;
        // Its new look can be one that this armour doesn't fit.
        if (HorseArmors.Find(mine.Armor) is not { } worn || HorseArmors.Fits(worn, mine.Coat)) return;
        Owe(mine.Armor);
        mine.Armor = null;
    }

    /// <summary>Whose turn it is when nobody says so: the oldest one that can come.</summary>
    private TamedHorse Next => Horses.Find(static h => !h.IsAway) ?? Horses[0];

    internal TamedHorse Add(TamedHorse horse, bool choose = false)
    {
        if (horse.Id == Guid.Empty) horse.Id = Guid.NewGuid();
        horse.Say();
        Horses.Add(horse);
        if (choose || Horses.Count == 1) Chosen = horse.Id;
        return horse;
    }

    /// <summary>It is another one's turn. The one before is in its stall already, with everything in its own note.</summary>
    internal void Choose(TamedHorse next, HorseRecord record)
    {
        Chosen = next.Id;
        next.Write(record);
        NoteIsOld = record.IsUnread;
    }

    internal void Owe(string? armor)
    {
        if (armor is { Length: > 0 }) (Owed ??= []).Add(new OwedArmor { Id = Guid.NewGuid(), Armor = armor });
    }

    /// <summary>One horse less, and its armour is its player's still. If its turn it was, the oldest one that can come is next; with none left the note
    /// is empty.</summary>
    internal void Remove(TamedHorse horse, HorseRecord record)
    {
        Owe(horse.Armor);
        horse.Armor = null;
        Horses.Remove(horse);
        if (horse.Id != Chosen) return;
        Chosen = Guid.Empty;
        record.Forget();
        NoteIsOld = record.IsUnread;
        if (Horses.Count > 0) Choose(Next, record);
    }

    /// <summary>What no version of the mod writes, but a hand in the save can; and armour from before it had names.</summary>
    private void Mend()
    {
        Owed = [.. (Owed ?? []).Where(o => o is { Armor.Length: > 0 })];
        foreach (var owed in Owed)
            if (owed.Id == Guid.Empty) owed.Id = Guid.NewGuid();
        Horses = [.. (Horses ?? []).Where(h => h is not null)];
        foreach (var horse in Horses)
        {
            if (horse.Id == Guid.Empty) horse.Id = Guid.NewGuid();
            horse.Gifts ??= HorseGifts.Average;
            horse.Coat ??= Liveries.Default;
            horse.Say();
            if (horse.Armor == HorseArmors.Unnamed && !horse.IsAway) horse.Armor = Liveries.Find(Liveries.Known(horse.Coat))!.Armor;
        }
    }
}

/// <summary>A wild horse whose taming is won, for <see cref="Stable.Take"/>.</summary>
/// <param name="At">Where it stands; the player's own horse stands there next.</param>
/// <param name="Share">Of its health, 0 to 1.</param>
/// <param name="Leave">Takes the wild horse out of the world, with its body unless that was handed over. Called once, when the horse is the player's, and
/// never when it isn't.</param>
/// <param name="HandOver">Lets go of the body where it stands, so that the player's horse can live on in it. The answer is the way back, for when it
/// can't; null: there is no body to hand over. Before <paramref name="Leave"/>.</param>
/// <param name="Kept">It was won in the air, and is in the stable since then under this number (<see cref="HorseKeeper.Wins"/>); empty for any other.</param>
/// <param name="IsAloft">Whoever won it got off it up there: it has no body any more, and comes to them once they stand.</param>
internal sealed record WildHorse(EntityId Body, string Coat, HorseGifts Gifts, WorldPosition At, double YawDegrees, double Share, Action Leave, Func<Action?>? HandOver = null, Guid Kept = default, bool IsAloft = false);

/// <summary>What came of a taming.</summary>
/// <param name="Reply">Ok: the horse is the player's.</param>
/// <param name="Body">Its own body, where the wild one stood; none when it can't stand there yet and comes by itself.</param>
/// <param name="First">It is the only horse of its owner.</param>
internal readonly record struct TameResult(StableReply Reply, TamedHorse? Horse = null, EntityId Body = default, bool First = false);
