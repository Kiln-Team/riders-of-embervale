// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What a tamed dragon can look like under a rider's hand, by the names of the clips that are made for it (out/dragon/FLY.md, the last chapters).</summary>
internal enum OwnLook
{
    // Loops.
    Glide, Beat, Drive, Dive, Plunge, Hover,
    /// <summary>A loop: her strokes with the boost, quicker than those up a steep way.</summary>
    Race,
    /// <summary>Played once, for a key.</summary>
    Flap, Surge, Tip, Brake, RollLeft, RollRight, Bump,
    /// <summary>Played once: wings half shut, shut altogether, and open again out of the one and out of the other.</summary>
    Tuck, Fold, Unfold, Burst,
    /// <summary>Played once: into a hard turn.</summary>
    WhipLeft, WhipRight,
}

/// <summary>One of those clips.</summary>
/// <param name="LeaveFrom">Seconds after which another one may follow it, and <paramref name="LoopFrom"/> after which a loop may: every loop begins with her wings level and on their way up.</param>
/// <param name="Presses">From when to when her wings press.</param>
/// <param name="Bottom">The seconds in which her wings are at the bottom of a beat: what follows then comes as its slower twin.</param>
/// <param name="Low">That twin of this one.</param>
/// <param name="Out">The state that shows it out of a beat, with a longer fade; null: this one does.</param>
/// <param name="Again">The state that shows it right after itself: one that is shown can't begin again.</param>
/// <param name="On">Of a loop: the state that goes on with it where the one before was, as her fire begins or ends.</param>
internal sealed record OwnShow(DragonClip Clip, double LeaveFrom, double LoopFrom, (double From, double To)? Presses, IReadOnlyList<(double From, double To)> Bottom, OwnShow? Low, string? Out, string? Again, string? On)
{
    /// <summary>Her wings are at the bottom so long after it began.</summary>
    internal bool IsLow(double at)
    {
        if (Clip.Loops) at %= Clip.Seconds;
        foreach (var (from, to) in Bottom)
            if (at >= from && at < to) return true;
        return false;
    }
}

/// <summary>
/// The clips for a rider's hand, by the animator's own table. Each of the loops she can burn in has a twin with the same wings: over that one her head goes where the fire goes.
/// </summary>
internal sealed class OwnClipSet
{
    internal static string NameOf(OwnLook look) => look switch
    {
        OwnLook.WhipLeft => "ride_whip_left", OwnLook.WhipRight => "ride_whip_right", OwnLook.RollLeft => "ride_roll_left", OwnLook.RollRight => "ride_roll_right",
        _ => Rides + look.ToString().ToLowerInvariant(),
    };
    private static string BurnsAs(OwnLook look) => Fires + look.ToString().ToLowerInvariant();
    private const string Rides = "ride_", Fires = "burn_", Back = "hold_", On = "_on";

    /// <summary>The states that show the same loop while its fire is held back, by those that show it burning; the one for when there is no more to come, by the one that goes on in the beat; and by the one that
    /// goes on in it after the fire, that for a fire that never came (art/dragon/game.py).</summary>
    internal static string HeldBack(string burns) => Back + burns[Fires.Length..];
    internal static string HeldFull(string on) => HeldBack(on[..^On.Length]) + "_full";
    internal static string BrokenOff(string on) => on[..^On.Length] + "_off";
    /// <summary>And the one that burns, out of the same one held back.</summary>
    internal static string LetGo(string on) => on[..^On.Length] + "_go";
    /// <summary>On her feet: the one that goes on with that when its breath is about to end; and the one in which her jaws shut after it, by any name of what she burnt in.</summary>
    internal static string Anew(string on) => on[..^On.Length] + "_anew";
    internal static string Rests(string burns) => Rides + burns[Fires.Length..];
    internal static bool IsRest(string shown) => shown.StartsWith(Rides, StringComparison.Ordinal);

    /// <summary>A clip for a rider's hand, which counts the graph's numbers in its own way; and one of those she burns in.</summary>
    internal static bool IsRidden(DragonClip clip) => clip.Name.StartsWith(Rides, StringComparison.Ordinal) || IsFire(clip);
    internal static bool IsFire(DragonClip clip) => clip.Name.StartsWith(Fires, StringComparison.Ordinal);

    /// <summary>Without one of these the others would lead nowhere; and those she burns in.</summary>
    internal static readonly IReadOnlyList<OwnLook> First = [OwnLook.Glide, OwnLook.Drive, OwnLook.Race, OwnLook.Dive, OwnLook.Hover, OwnLook.Surge, OwnLook.Tuck, OwnLook.Unfold, OwnLook.Brake, OwnLook.Tip],
        Burning = [OwnLook.Glide, OwnLook.Beat, OwnLook.Drive, OwnLook.Hover, OwnLook.Dive];

    /// <summary>What there is today.</summary>
    internal static readonly OwnClipSet Made = new(DragonTables.Of);

    private readonly Dictionary<OwnLook, OwnShow> _shows = [], _fires = [];
    /// <summary>What she burns in on her feet, by the state they show without it.</summary>
    private readonly Dictionary<string, OwnShow> _feet = [];
    private static readonly string s_walks = Fires + OwnGround.Walk.Name;
    private readonly DragonFigure _left, _right;

    /// <param name="table">The rows of the animator's file; null for a clip that isn't made yet.</param>
    internal OwnClipSet(Func<string, DragonClipRow?> table)
    {
        foreach (var look in Enum.GetValues<OwnLook>())
        {
            var name = NameOf(look);
            if (Row(name) is { } row) _shows[look] = Show(name, row, Row(name + "_low") is { } slow ? Show(name + "_low", slow, null) : null);
        }
        foreach (var look in Burning) _fires[look] = Show(BurnsAs(look), Row(BurnsAs(look)) ?? throw new InvalidOperationException($"{DragonTables.File} has no clip {BurnsAs(look)}"), null);
        if (Row(Fires + OwnGround.Stand.Name) is { } stands)
        {
            var show = Show(Fires + OwnGround.Stand.Name, stands, null);
            _feet[OwnGround.Stand.Shown] = show with { Clip = show.Clip with { Fades = stands.Fades } };
        }
        // Everything else is as quick with the fire as without it, and her walk is the same picture: its states are named as those of a loop in the air. Only that out of a clip that was bringing her to a stand has another fade.
        foreach (var clip in OwnGround.Ridden.Burns)
        {
            var burns = Fires + clip.Name;
            if (DragonTables.RideAim.Home.ContainsKey(burns)) _feet[clip.Shown] = new(clip with { Name = burns, Shown = clip == OwnGround.Ridden.WalkBack ? burns + "_back" : burns }, clip.Seconds, clip.Seconds, null, [], null, null, null, burns + On);
        }
        if (First.Where(look => !_shows.ContainsKey(look)).ToArray() is [var missing, ..]) throw new InvalidOperationException($"{DragonTables.File} has no clip {NameOf(missing)}");
        Soars = [.. new[] { "ride_soar_left", "ride_soar_right" }.Where(name => Row(name) is not null)];
        (_left, _right) = (Figure(OwnLook.RollLeft, "roll_left"), Figure(OwnLook.RollRight, "roll_right"));
        if (Of(OwnLook.Flap) is { } flap) (BeatPresses, BeatWait) = (flap.Presses ?? BeatPresses, flap.LeaveFrom);
        if (Of(OwnLook.Surge) is { } surge) SurgePresses = surge.Presses ?? (0.4, 1);

        if (Of(OwnLook.Flap) is { Presses: { } own, Low.Presses: { } later }) LowLate = later.From - own.From;

        // The clips a wild one flies with are always there.
        DragonClipRow? Row(string name) => table(name);
        static OwnShow Show(string name, DragonClipRow row, OwnShow? low) => new(Clip(name, row), row.LeaveFrom ?? row.Seconds, row.LoopFrom ?? row.LeaveFrom ?? row.Seconds, row.Presses, row.Low, low,
            row.Also.Contains(name + "_high") ? name + "_high" : null, row.Also.Contains(name + "_again") ? name + "_again" : null, row.On);
        static DragonClip Clip(string name, DragonClipRow row) => new(name, row.Seconds, row.Loops, row.Seam) { Pushes = row.Pushes, Flame = row.Flame };
        DragonFigure Figure(OwnLook look, string wild)
        {
            if (Row(NameOf(look)) is { } row) return new(Clip(NameOf(look), row), Clip(NameOf(look), row), row.Acts ?? 0, row.Added.Count > 1 ? row.Added : Round(row.Seconds - 0.1), row.Speed);
            var made = Row(wild) ?? throw new InvalidOperationException($"{DragonTables.File} has no clip {wild}");
            var clip = new DragonClip(wild, made.Seconds) { Pushes = made.Pushes, Ends = DragonClips.All.FirstOrDefault(c => c.Name == made.To) };
            return new(clip, made.Hard is { } hard ? clip with { Shown = hard } : clip, made.Acts ?? 0, made.Added, made.Speed);
        }
        // Once round, where the table doesn't say how.
        static DragonLean[] Round(double seconds) => [.. Enumerable.Range(0, 33).Select(i => new DragonLean((float)(seconds * i / 32), 0, 360 * DragonFlight.Soft(i / 32f), 0))];
    }

    /// <summary>When her wings press in a beat for a key, and how long from one to the next. Without its own clip it is the hard stroke of a wild one.</summary>
    internal (double From, double To) BeatPresses { get; } = (0.25, 1.25);
    internal double BeatWait { get; } = 1.95;
    /// <summary>When they press in the first stroke of a boost.</summary>
    internal (double From, double To) SurgePresses { get; } = (0.9, 1.9);

    /// <summary>And so much later when she is asked at the bottom of a beat: her wings have to come up first.</summary>
    internal double LowLate { get; }

    /// <summary>Null: it isn't made yet.</summary>
    internal OwnShow? Of(OwnLook look) => _shows.GetValueOrDefault(look);
    /// <summary>The same loop while she burns. With the boost she strokes in it as she does up a steep way.</summary>
    internal OwnShow Fire(OwnLook look) => _fires[Burns(look)];
    /// <summary>And on her feet, over the clip they are in. Null: she has no fire in that one.</summary>
    internal OwnShow? OnFeet(DragonClip feet) => _feet.GetValueOrDefault(feet.Shown);
    /// <summary>She burns as she walks: there the graph's number "turn" is the bend.</summary>
    internal static bool Walks(DragonClip burns) => burns.Name == s_walks;
    internal static OwnLook Burns(OwnLook look) => look == OwnLook.Race ? OwnLook.Drive : look;
    internal IEnumerable<OwnShow> All => _shows.Values.Concat(_fires.Values).Concat(_feet.Values);

    /// <summary>States that show the glide as well, only that she looks down at the land on one side and a gust comes under a wing; over by the time she strokes again.</summary>
    internal IReadOnlyList<string> Soars { get; }

    /// <summary>Once round to that side: 1 is right.</summary>
    internal DragonFigure Roll(int side) => side < 0 ? _left : _right;
}
