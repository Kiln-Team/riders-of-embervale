// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.Json;

namespace WarHorse;

/// <summary>One moment of a clip that goes with a way through the air.</summary>
/// <param name="At">Seconds since it began.</param>
/// <param name="Nose">Degrees up, <paramref name="Bank"/> degrees with the right wing down.</param>
/// <param name="Speed">Metres a second.</param>
/// <param name="Up">Degrees its way goes up.</param>
/// <param name="Turn">Degrees a second to the right.</param>
/// <param name="Right">Metres a second it slides to its right.</param>
/// <param name="High">Metres up from where the clip began, and <paramref name="Ahead"/> metres on.</param>
internal readonly record struct DragonPose(float At, float Nose, float Bank, float Speed, float Up, float Turn, float Right = 0, float High = 0, float Ahead = 0);

/// <summary>One moment of a clip on the ground, from where its feet stood and how it looked when the clip began: metres ahead and to the right, degrees turned to the right.</summary>
internal readonly record struct DragonStride(float At, float Ahead, float Right, float Turned);

/// <summary>One of the clips in which it strikes the ground: for which ground it was made, how its body moves in it, and when what of it strikes. All as seen from the way it looked when the clip began.</summary>
/// <param name="Turn">1: the ground falls away to its right (<see cref="DragonFlight.GroundAt1"/>), -1: to its left.</param>
/// <param name="Climb">1: the ground rises ahead of it, -1: it falls away.</param>
/// <param name="Strikes">Seconds, for head, breast, hips, tail and wings.</param>
internal sealed record DragonGround(float Turn, float Climb, IReadOnlyList<DragonPose> Way, IReadOnlyDictionary<string, double> Strikes);

/// <summary>What the animator's file says about a clip.</summary>
/// <param name="Seconds">How long a loop is, or after how many seconds a clip that is played once is left.</param>
/// <param name="Seam">Seconds from one moment to the next at which a loop can be left; 0: at any time.</param>
/// <param name="Pushes">The seconds at which its wings push down hardest.</param>
/// <param name="Flame">From when to when fire leaves its mouth.</param>
/// <param name="Way">How it flies in it, when the clip was made for one way.</param>
/// <param name="Begins">Of the clip of its crash: it begins so many metres over the ground, and so many seconds of its fall before that.</param>
internal sealed record DragonClipRow(bool Loops, double Seconds, double Seam, IReadOnlyList<double> Pushes, (double From, double To)? Flame, IReadOnlyList<DragonPose> Way, (float Metres, float Seconds)? Begins)
{
    /// <summary>All of it, for one that is left before its end too; and how long the graph takes to fade into it.</summary>
    internal double Length { get; init; }
    internal float Fades { get; init; }
    /// <summary>The loop a clip that is played once ends in.</summary>
    internal string? To { get; init; }
    /// <summary>How it leans in the clip on top of any way; and its speed, as a share of the one it came with.</summary>
    internal IReadOnlyList<DragonLean> Added { get; init; } = [];
    internal IReadOnlyList<(float At, float Share)> Speed { get; init; } = [];
    /// <summary>The second at which the movement itself can be seen to begin, where it has a sign before it.</summary>
    internal double? Acts { get; init; }
    /// <summary>Of a landing: it begins so many metres above and behind the place where it will stand.</summary>
    internal (float Above, float Behind)? From { get; init; }
    /// <summary>And the second at which its feet stand there.</summary>
    internal double? Touches { get; init; }
    /// <summary>How its feet go in it, and in a loop how fast: metres a second, and degrees a second to the right with the graph's number "turn" at 1.</summary>
    internal IReadOnlyList<DragonStride> Walked { get; init; } = [];
    internal (float Speed, float Turns) Walks { get; init; }
    /// <summary>The graph's state for the same clip that is faded into more slowly, for a dragon that beats hard before it.</summary>
    internal string? Hard { get; init; }
    /// <summary>In a loop in which she walks straight on: metres a second.</summary>
    internal float Pace { get; init; }
    /// <summary>Her way through the air in a leap: what share of the way she has behind her, and how high she is.</summary>
    internal IReadOnlyList<DragonHop> Leap { get; init; } = [];
    /// <summary>Where fire comes out of her mouth while she swings her head, and which way it goes.</summary>
    internal IReadOnlyList<DragonJet> Jet { get; init; } = [];
    /// <summary>Where on flat ground that fire comes down: metres from her feet.</summary>
    internal IReadOnlyList<(float At, float Right, float Ahead)> Meets { get; init; } = [];
    /// <summary>Of a clip for a rider's hand: the second from which another one may follow it, the one from which a loop may, and from when to when its wings press.</summary>
    internal double? LeaveFrom { get; init; }
    internal double? LoopFrom { get; init; }
    internal (double From, double To)? Presses { get; init; }
    /// <summary>The seconds of it in which her wings are at the bottom: what is asked for there comes as its slower twin (its name with _low).</summary>
    internal IReadOnlyList<(double From, double To)> Low { get; init; } = [];
    /// <summary>Further states of the graph with the same clip and a longer fade: out of a beat (its name with _high), and to follow itself (_again).</summary>
    internal IReadOnlySet<string> Also { get; init; } = new HashSet<string>();
    /// <summary>Of a loop for a rider's hand: the state that goes on with it as far through as the one before was, for the moment her fire begins or ends (its name with _on).</summary>
    internal string? On { get; init; }
    /// <summary>Under the net: from when to when a shoulder or wing of hers heaves against the ropes, where that is from her feet, and how far round it.</summary>
    internal IReadOnlyList<DragonHeave> Heaves { get; init; } = [];
    /// <summary>What of her falls flat behind her: from how far to how far behind her feet, and how far to each side.</summary>
    internal (float From, float To, float Aside)? FallsOn { get; init; }
    /// <summary>Of a clip that carries all of her from place to place: her feet, from where she comes to lie on the ground as it was.</summary>
    internal IReadOnlyList<DragonCarry> Carried { get; init; } = [];
}

/// <summary>One of those: seconds, a place from her feet, and metres round it.</summary>
internal readonly record struct DragonHeave(double From, double To, Vector3 At, float Reach);

/// <summary>One moment of that: metres up and ahead, and degrees her nose goes up.</summary>
internal readonly record struct DragonCarry(float At, float Up, float Ahead, float Nose);

/// <summary>One moment of a leap.</summary>
/// <param name="Share">Of the way along the ground, 0 to 1. <paramref name="Up"/>: metres.</param>
internal readonly record struct DragonHop(float At, float Share, float Up);

/// <summary>One moment of a jet that her head swings: where it begins, metres from her feet, and its way, degrees to the right and up.</summary>
internal readonly record struct DragonJet(float At, Vector3 From, float Right, float Up);

/// <summary>How a ridden dragon points her fire (art/dragon/aim.py): which numbers of the graph say it, and where her mouth is then.</summary>
/// <param name="First">Seconds from the key to the first flame.</param>
/// <param name="SideAt1">Degrees to the side at which her head's number is 1 from the middle; <paramref name="HeightAt0"/> and <paramref name="HeightAt1"/>: those up at which "climb" is 0, and so many more for 1.</param>
/// <param name="Sides">The poses there are, from the leftmost to the rightmost, and <paramref name="Heights"/> from the lowest to the highest.</param>
/// <param name="Home">Her mouth in each clip, metres from her feet: to the right, up, ahead. And <paramref name="Reach"/>: so much from there in each pose.</param>
/// <param name="Turned">Degrees to the right the bend of a walk has turned her neck already, with the number "turn" at 1.</param>
internal sealed record DragonFireTable(double First, double SideAt1, double HeightAt0, double HeightAt1, double[] Sides, double[] Heights, IReadOnlyDictionary<string, Vector3> Home, Vector3[][] Reach, double Turned);

/// <summary>One moment of what a clip adds: degrees its nose goes up, degrees to the inner side (in a roll: to the side it rolls over), metres up.</summary>
internal readonly record struct DragonLean(float At, float Nose, float Inwards, float Up);

/// <summary>The numbers that are made with the dragon's clips: models/dragon-flight.json, written by art/dragon/clips.py and explained in art/dragon/CLIPS.md. The file is in the mod's dll, so new clips
/// bring their numbers along and nothing here changes. Its metres are those of the size she is modelled in; here they are those of the game (<see cref="DragonNumbers.MadeAt"/>), and nobody multiplies
/// them again. Her speeds through the air stay as the file has them, but for a landing: that has to end where its clip does.</summary>
internal static class DragonTables
{
    internal const string File = "dragon-flight.json";
    private static readonly Dictionary<string, DragonClipRow> s_rows = [];
    private static readonly Dictionary<string, DragonGround[]> s_grounds = [];
    private static readonly Dictionary<(string Clip, string What), double> s_moments = [];
    private static readonly Dictionary<(string Clip, string What), double[]> s_every = [];
    private static readonly Dictionary<(string Clip, string What), (double From, double To)> s_spans = [];

    /// <summary>Degrees of bank at which the graph's number "turn" is 1.</summary>
    internal static double BankAtTurn1 { get; }
    /// <summary>The same under a rider's hand, where a gentle turn already shows: by this power of it. And how a turn runs through her (<see cref="OwnLean"/>): wings and body, head, tail.</summary>
    internal static double RideBankAtTurn1 { get; }
    internal static double RidePower { get; }
    internal static OwnLeanNumber RideTurn { get; }
    internal static OwnLeanNumber RideHead { get; }
    internal static OwnLeanNumber RideTail { get; }
    internal const double RideBankMost = 60;
    /// <summary>And how she burns under it.</summary>
    internal static DragonFireTable RideAim { get; }
    /// <summary>The point it turns about, metres from its feet: to the right, up, ahead.</summary>
    internal static IReadOnlyList<float> Pivot { get; }

    static DragonTables()
    {
        using var stream = typeof(DragonTables).Assembly.GetManifestResourceStream(File) ?? throw new InvalidOperationException($"{File} is not in the mod's dll");
        using var doc = JsonDocument.Parse(stream);
        var all = doc.RootElement;
        const float made = DragonNumbers.MadeAt;
        BankAtTurn1 = all.GetProperty("bankAtTurn1").GetDouble();
        Pivot = [.. all.GetProperty("pivot").EnumerateArray().Select(n => n.GetSingle() * made)];
        var ride = all.GetProperty("ride");
        var numbers = ride.GetProperty("numbers");
        (RideBankAtTurn1, RidePower) = (ride.GetProperty("bankAtTurn1").GetDouble(), numbers.GetProperty("power").GetDouble());
        (RideTurn, RideHead, RideTail) = (Lean("turn"), Lean("ridden"), Lean("look"));
        OwnLeanNumber Lean(string name)
        {
            var row = numbers.GetProperty(name);
            double Of(string part) => row.TryGetProperty(part, out var value) ? value.GetDouble() : 0;
            return new(Of("middle"), Of("sign"), Of("speed"), Of("damping"), Of("asked"), Of("ahead"), Of("has"), Of("rolls"), Of("most"));
        }
        var (aim, mouth) = (all.GetProperty("aim"), all.GetProperty("aim").GetProperty("mouth"));
        double[] List(string name) => [.. aim.GetProperty(name).EnumerateArray().Select(n => n.GetDouble())];
        Vector3 Place(JsonElement at) => new Vector3(at[0].GetSingle(), at[1].GetSingle(), at[2].GetSingle()) * made;
        RideAim = new(aim.GetProperty("first").GetDouble(), aim.GetProperty("side").GetProperty("degreesFor1").GetDouble(), aim.GetProperty("height").GetProperty("at0").GetDouble(),
            aim.GetProperty("height").GetProperty("degreesFor1").GetDouble(), List("sides"), List("heights"), mouth.GetProperty("home").EnumerateObject().ToDictionary(h => h.Name, h => Place(h.Value)),
            [.. mouth.GetProperty("reach").EnumerateArray().Select(side => side.EnumerateArray().Select(Place).ToArray())], aim.GetProperty("walk").GetProperty("turned").GetDouble());
        var columns = all.GetProperty("wayColumns").EnumerateArray().Select(c => c.GetString()).ToList();
        int[] mine = [.. new[] { "second", "noseUp", "rollRight", "speed", "climb", "turnRateRight", "speedRight", "height", "ahead" }.Select(c => columns.IndexOf(c))];
        foreach (var part in (string[])["states", "links"])
            foreach (var one in all.GetProperty(part).EnumerateObject())
            {
                var row = one.Value;
                var loops = part == "states";
                var lands = row.TryGetProperty("beginsAbove", out var above);
                s_rows[one.Name] = new(loops, loops ? row.GetProperty("seconds").GetDouble() : row.GetProperty("goOverAt").GetDouble(), row.TryGetProperty("leaveEvery", out var every) ? every.GetDouble() : 0,
                    Numbers(all, "push", one.Name), Numbers(all, "flame", one.Name) is [var from, var to] ? (from, to) : null,
                    row.TryGetProperty("way", out var way) ? [.. way.EnumerateArray().Select(w => Pose(w, lands))] : [],
                    row.TryGetProperty("begins", out var begins) ? (begins[0].GetSingle() * made, begins[1].GetSingle()) : null)
                {
                    Length = row.GetProperty("seconds").GetDouble(),
                    Fades = row.GetProperty("blendIn").GetSingle(),
                    To = row.TryGetProperty("to", out var ends) ? ends.GetString() : null,
                    Added = row.TryGetProperty("added", out var added) ? [.. added.EnumerateArray().Select(n => new DragonLean(n[0].GetSingle(), n[1].GetSingle(), n[2].GetSingle(), n[3].GetSingle() * made))] : [],
                    Speed = row.TryGetProperty("speed", out var speed) ? [.. speed.EnumerateArray().Select(n => (n[0].GetSingle(), n[1].GetSingle()))] : [],
                    Hard = row.TryGetProperty("hard", out var hard) ? hard.GetString() : null,
                    Acts = row.TryGetProperty("acts", out var acts) ? acts.GetDouble() : null,
                    Leap = row.TryGetProperty("leap", out var leap) ? [.. leap.EnumerateArray().Select(n => new DragonHop(n[0].GetSingle(), n[1].GetSingle(), n[2].GetSingle() * made))] : [],
                    Jet = row.TryGetProperty("jet", out var jet) ? [.. jet.EnumerateArray().Select(n => new DragonJet(n[0].GetSingle(), new Vector3(n[1].GetSingle(), n[2].GetSingle(), n[3].GetSingle()) * made, n[4].GetSingle(), n[5].GetSingle()))] : [],
                    Meets = row.TryGetProperty("meets", out var meets) ? [.. meets.EnumerateArray().Select(n => (n[0].GetSingle(), n[1].GetSingle() * made, n[2].GetSingle() * made))] : [],
                    Carried = row.TryGetProperty("carried", out var carried) ? [.. carried.EnumerateArray().Select(n => new DragonCarry(n[0].GetSingle(), n[1].GetSingle() * made, n[2].GetSingle() * made, n[3].GetSingle()))] : [],
                    Heaves = row.TryGetProperty("heaves", out var heaves) ? [.. heaves.EnumerateArray().Select(n => new DragonHeave(n[0].GetDouble(), n[1].GetDouble(), new Vector3(n[2].GetSingle(), 0, n[3].GetSingle()) * made, n[4].GetSingle() * made))] : [],
                    FallsOn = row.TryGetProperty("fallsOn", out var falls) ? (falls[0][2].GetSingle() * made, falls[0][3].GetSingle() * made, falls[0][4].GetSingle() * made) : null,
                    LeaveFrom = row.TryGetProperty("leaveFrom", out var leave) ? leave.GetDouble() : null,
                    LoopFrom = row.TryGetProperty("loopFrom", out var loop) ? loop.GetDouble() : null,
                    Presses = row.TryGetProperty("press", out var press) ? (press[0].GetDouble(), press[1].GetDouble()) : null,
                    Low = row.TryGetProperty("low", out var low) ? [.. low.EnumerateArray().Select(n => (n[0].GetDouble(), n[1].GetDouble()))] : [],
                    Also = row.TryGetProperty("also", out var also) ? also.EnumerateObject().Select(n => n.Name).ToHashSet() : [],
                    On = row.TryGetProperty("on", out var goesOn) ? goesOn.EnumerateObject().Single().Name : null,
                    From = lands ? (above.GetSingle() * made, row.GetProperty("beginsBehind").GetSingle() * made) : null,
                    Touches = row.TryGetProperty("stands", out var stands) ? stands.GetDouble() : null,
                    Walked = row.TryGetProperty("walked", out var walked) ? [.. walked.EnumerateArray().Select(n => new DragonStride(n[0].GetSingle(), n[1].GetSingle() * made, n[2].GetSingle() * made, n[3].GetSingle()))] : [],
                    Walks = row.TryGetProperty("walks", out var walks) ? Fastest(walks) : default,
                    Pace = row.TryGetProperty("walks", out var paces) && paces.TryGetProperty(one.Name, out var pace) ? pace.GetProperty("speed").GetSingle() * made : 0,
                };
            }
        foreach (var one in all.GetProperty("links").EnumerateObject())
            if (one.Value.TryGetProperty("ways", out var ways)) s_grounds[one.Name] = [.. ways.EnumerateObject().Select(w => Ground(w, one.Value.GetProperty("clips").GetProperty(w.Name)))];

        // The first time it happens, and of what goes on for a while: when that begins.
        foreach (var clip in all.GetProperty("moments").EnumerateObject())
            foreach (var what in clip.Value.EnumerateObject())
                if (what.Value.GetArrayLength() > 0) s_moments[(clip.Name, what.Name)] = what.Value[0] is { ValueKind: JsonValueKind.Array } span ? span[0].GetDouble() : what.Value[0].GetDouble();
        foreach (var clip in all.GetProperty("moments").EnumerateObject())
            foreach (var what in clip.Value.EnumerateObject())
                if (what.Value.EnumerateArray().All(n => n.ValueKind == JsonValueKind.Number)) s_every[(clip.Name, what.Name)] = [.. what.Value.EnumerateArray().Select(n => n.GetDouble())];
        foreach (var clip in all.GetProperty("moments").EnumerateObject())
            if (clip.Value.TryGetProperty("blow", out var blow) && blow.GetArrayLength() == 2) s_spans[(clip.Name, "blow")] = (blow[0].GetDouble(), blow[1].GetDouble());

        DragonGround Ground(JsonProperty way, JsonElement place) => new(place.GetProperty("turn").GetSingle(), place.GetProperty("climb").GetSingle(), [.. way.Value.EnumerateArray().Select(w => Pose(w, false))],
            all.GetProperty("moments").GetProperty(way.Name).EnumerateObject().ToDictionary(m => m.Name, m => m.Value[0].GetDouble()));

        // Of a walk there are three clips, to the left, straight on and to the right.
        static (float, float) Fastest(JsonElement walks) =>
            walks.EnumerateObject().Select(w => (w.Value.GetProperty("speed").GetSingle() * made, w.Value.GetProperty("turnRateRight").GetSingle())).MaxBy(w => w.Item2 > 0 ? 100 + w.Item2 : -w.Item2);

        DragonPose Pose(JsonElement row, bool lands)
        {
            float N(int i) => row[mine[i]].GetSingle();
            var pace = lands ? made : 1;
            return new(N(0), N(1), N(2), N(3) * pace, N(4), N(5), N(6) * pace, N(7) * made, N(8) * made);
        }
    }

    private static double[] Numbers(JsonElement all, string section, string clip) =>
        all.GetProperty(section).TryGetProperty(clip, out var row) ? [.. row.EnumerateArray().Select(n => n.GetDouble())] : [];

    /// <summary>Null: this clip isn't made yet.</summary>
    internal static DragonClipRow? Of(string clip) => s_rows.GetValueOrDefault(clip);

    /// <summary>The second of a clip at which something of it happens for the first time.</summary>
    internal static double Moment(string clip, string what) => s_moments.TryGetValue((clip, what), out var at) ? at : throw new InvalidOperationException($"{File} doesn't say when \"{what}\" is in {clip}");

    /// <summary>Every second of a clip at which something of it happens; none if the file says nothing of it.</summary>
    internal static IReadOnlyList<double> Moments(string clip, string what) => s_every.GetValueOrDefault((clip, what)) ?? [];

    /// <summary>From when to when something of a clip goes on. Null: it doesn't say.</summary>
    internal static (double From, double To)? Span(string clip, string what) => s_spans.TryGetValue((clip, what), out var span) ? span : null;

    /// <summary>What lies between two rows of a list, so many seconds after the clip began; before the first and after the last one that one itself.</summary>
    internal static (T From, T To, float Share) Between<T>(IReadOnlyList<T> rows, Func<T, float> at, double seconds)
    {
        var i = 1;
        while (i < rows.Count - 1 && at(rows[i]) < seconds) i++;
        var (a, b) = (rows[i - 1], rows[i]);
        return (a, b, at(b) > at(a) ? (float)Math.Clamp((seconds - at(a)) / (at(b) - at(a)), 0, 1) : 1);
    }

    /// <summary>How much there is of each clip on ground that lies so: as the graph mixes them, first by "turn", and what that leaves by "climb".</summary>
    internal static (DragonGround Clip, float Share)[] Mix(string clip, float turn, float climb) =>
        [.. s_grounds[clip].Select(g => (g, g.Turn != 0 ? MathF.Max(turn * g.Turn, 0) : (1 - MathF.Abs(turn)) * (g.Climb != 0 ? MathF.Max(climb * g.Climb, 0) : 1 - MathF.Abs(climb))))];

    /// <summary>The moment so many seconds after the clip began; its last one from the end on.</summary>
    internal static DragonPose At(IReadOnlyList<DragonPose> way, double seconds)
    {
        // The rows are a tenth of a second apart, but for the last one.
        var i = Math.Clamp((int)(seconds / (way[1].At - way[0].At)) + 1, 1, way.Count - 1);
        while (i > 1 && way[i - 1].At > seconds) i--;
        var (a, b) = (way[i - 1], way[i]);
        var share = (float)Math.Clamp((seconds - a.At) / (b.At - a.At), 0, 1);
        return new((float)seconds, float.Lerp(a.Nose, b.Nose, share), float.Lerp(a.Bank, b.Bank, share), float.Lerp(a.Speed, b.Speed, share), float.Lerp(a.Up, b.Up, share), float.Lerp(a.Turn, b.Turn, share), float.Lerp(a.Right, b.Right, share),
            float.Lerp(a.High, b.High, share), float.Lerp(a.Ahead, b.Ahead, share));
    }

    internal static DragonStride At(IReadOnlyList<DragonStride> walked, double seconds)
    {
        var i = 1;
        while (i < walked.Count - 1 && walked[i].At < seconds) i++;
        var (a, b) = (walked[i - 1], walked[i]);
        var share = (float)Math.Clamp((seconds - a.At) / (b.At - a.At), 0, 1);
        return new((float)seconds, float.Lerp(a.Ahead, b.Ahead, share), float.Lerp(a.Right, b.Right, share), float.Lerp(a.Turned, b.Turned, share));
    }
}
