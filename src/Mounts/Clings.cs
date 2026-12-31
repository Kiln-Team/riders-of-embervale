// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>Wall speeds in m/s, sizes in metres, turns in degrees/s. Breath as a share of the cost of galloping.</summary>
internal sealed class Clings
{
    internal float Speed { get; }
    internal float Sprint { get; }
    /// <summary>The most it turns by on the spot, and as it walks; and the seconds it takes to get to the first, and to its fastest climb.</summary>
    internal float Turn { get; }
    internal float Arc { get; }
    internal float Ease { get; }
    /// <summary>How much faster its fastest climb takes the same strides: the length of the one clip over that of the other.</summary>
    internal double Hurries { get; } = 1;
    internal float Reach { get; }
    internal float Length { get; }
    internal float Width { get; }
    internal float Chest { get; }
    internal float Clearance { get; }
    internal float Charge { get; }
    internal float Push { get; }
    /// <summary>When it goes over from the ground onto the rock, all by itself.</summary>
    internal WallStarts Starts { get; }
    internal WallCurve Join { get; }
    internal WallCurve Over { get; }
    internal (float Pitch, float Touch, float End) Air { get; }
    internal (float Push, float Turn, float Level, float End) Off { get; }
    /// <summary>Out of breath its pads drag: metres a second down the rock, and the seconds until it has hold again.</summary>
    internal (float Speed, float Seconds) Slip { get; }
    private readonly int[] _never;
    private readonly (double Metres, double Share)[] _tail;
    private readonly Dictionary<string, uint> _clips = [];
    /// <summary>How its rider rides it over rock; null: nobody does.</summary>
    internal CrawlNumbers? Crawl { get; }
    private readonly (double At, double Stride)[] _strides = [];
    internal static readonly string[] Clips = ["climb", "climb_idle", "climb_turn_left", "climb_turn_right", "climb_in", "climb_in_air", "climb_over", "climb_off", "climb_slip"];
    /// <summary>The states of one that is ridden over rock. Each lies between a clip of the ground and one for rock, and its body bends in them.</summary>
    internal static readonly string[] Crawling = ["crawl", "crawl_on", "crawl_idle", "crawl_turn_left", "crawl_turn_right", "crawl_back"];

    internal Clings(MountPart part, MountPart? mount = null)
    {
        (Speed, Sprint) = (Read("speed"), Read("sprint"));
        (Turn, Arc, Ease) = (Read("turn"), Read("arc"), Read("ease"));
        (Length, Width, Chest) = (Read("half_length"), Read("half_width"), Read("chest"));
        (Reach, Clearance, Charge, Push) = (Read("reach"), Read("clearance"), Read("cost"), Read("push"));
        Starts = new(part["starts"]);
        Join = new WallCurve(part, "join");
        Over = new WallCurve(part, "over");
        _tail = [.. part.Rows("tail_along", 2).Select(row => (row[0], row[1]))];
        _never = [.. part.Numbers("never").Select(cell => (int)cell)];
        _tips = part.Two("tail_tips");
        (TailAhead, _leans) = (Read("tail_ahead"), Read("tail_leans"));
        if (Join.At(0).X <= 0 || Join.At(Join.End).Y <= Length || Over.At(Over.End).Y <= 0)
            throw part.Wrong("join", "needs room for both rows of feet");
        var air = Times("air_in", 3);
        var off = Times("off", 4);
        Air = (air[0], air[1], air[2]);
        Off = (off[0], off[1], off[2], off[3]);
        Slip = (Read("slip"), Read("slips_for"));
        if (Sprint <= Speed) throw part.Wrong("sprint", "has to be faster than speed");
        if (Starts.Height <= Join.At(Join.End).Y) throw part.Wrong("starts", "needs a height above the end of join");
        if (Starts.Eases >= Math.Min(Join.End, Over.End)) throw part.Wrong("starts", "has to ease in before join and over end");
        if (Chest >= Length || Clearance >= Chest) throw part.Wrong("chest", "must be above clearance and below half_length");
        if (mount is not null)
        {
            var times = mount["made"]["seconds"];
            foreach (var clip in Clips.Where(times.Has)) _clips.Add(clip, StateOf(clip));
            if (times.Has("climb") && times.Has("climb_fast")) Hurries = times.Number("climb") / times.Number("climb_fast");
        }
        if (part.Find("crawl") is { } crawl)
        {
            Crawl = CrawlNumbers.Of(crawl, _never);
            _strides = [.. crawl.Rows("strides", 2).Select(row => (row[0], row[1]))];
            foreach (var state in Crawling.Append("goes_on")) _clips.Add(state, StateOf(state));
        }

        float[] Times(string key, int count)
        {
            var times = part.Numbers(key, count).Select(t => (float)t).ToArray();
            for (int i = 0; i < count; i++)
                if (!float.IsFinite(times[i]) || times[i] <= (i == 0 ? 0 : times[i - 1])) throw part.Wrong(key, "needs increasing times in seconds");
            return times;
        }

        float Read(string key) => (float)part.Number(key) is > 0 and < float.PositiveInfinity and var value
            ? value : throw part.Wrong(key, "must be positive and finite");
    }

    /// <summary>It has hold on ground of any kind that nobody built, but for a few (lava, tar), and on what is built only where the server says so.</summary>
    internal bool Grips(WallHit hit, bool built) => hit.Built ? built : hit.Cell > 0 && Array.IndexOf(_never, hit.Cell) < 0;

    /// <summary>Which of its poses the tail is in, with its place so many metres from the bend between rock and ground behind it: 1, all of it lies on the other side of that, to 0, it hangs free.</summary>
    internal double TailAlong(double metres) => Wings.At(_tail, metres);
    private readonly (double Up, double Back) _tips;
    /// <summary>The same as its body tips onto the rock or off it, with its place so many metres above the ground: its tail doesn't go straight back then but hangs down from its hips.</summary>
    internal double TailTips(double height, Vector3 up, Vector3 ahead) => TailAlong(height + _tips.Up * up.Y + _tips.Back * (1 - ahead.Y));

    /// <summary>The graph gets there only by and by, so it is told where the tail will be in so many seconds.</summary>
    internal float TailAhead { get; }

    private readonly float _leans;
    /// <summary>How far such rock leans back, from 0, upright, to 1, as far as the poses are made for.</summary>
    internal double Slope(Vector3 normal) => Math.Clamp(Math.Asin(Math.Clamp(normal.Y, -1, 1)) * 180 / Math.PI / _leans, 0, 1);

    /// <summary>What the graph shows of any animal while it is on the rock.</summary>
    internal static bool Shows(uint state) => s_states.Contains(state);
    private static readonly HashSet<uint> s_states = [.. Clips.Concat(Crawling).Select(StateOf)];
    /// <summary>The same of those in which it lies on the rock as its server has it.</summary>
    internal static bool Lies(uint state) => s_lies.Contains(state);
    private static readonly HashSet<uint> s_lies = [.. Crawling.Select(StateOf)];
    private static uint StateOf(string clip) => PlayerAnimStates.IdOf(BlockIds.Derive(SaddlePolicy.ModId, "state", clip));

    /// <summary>How fast its strides go by, against those of its gaits on level ground, with so much of the rock's in them: the game mixes the seconds they last.</summary>
    /// <param name="ground">Seconds of a stride at that number for its gait there.</param>
    internal double Tempo(double ground, double number, double grip) => _strides.Length == 0 ? 1 : ground / (ground + (Wings.At(_strides, number) - ground) * grip);

    /// <summary>So far from that bend its tail hangs free.</summary>
    internal float TailReach => (float)_tail[^1].Metres;

    internal uint State(string name) => _clips.TryGetValue(name, out var state) ? state : HorseClips.IdOf(name switch
    {
        "climb_idle" or "climb_slip" => Legs.Stand,
        "climb_turn_left" => Legs.TurnLeft,
        "climb_turn_right" => Legs.TurnRight,
        "climb_in_air" or "climb_off" => Legs.Fall,
        _ => Legs.Walk,
    });
}

/// <summary>Its rider presses nothing to climb: they ride at a face or over an edge. This says at which, and from when on.</summary>
/// <param name="part">Metres, seconds, degrees, m/s.</param>
internal sealed class WallStarts(MountPart part)
{
    /// <summary>It goes up a face, and over an edge, that lies no farther than this off square across its way.</summary>
    internal float Angle { get; } = Read(part, "angle", 80);
    internal float EdgeAngle { get; } = Read(part, "edge_angle", 80);
    /// <summary>So high over its feet the rock still has to stand: lower is a step to hop or to jump over.</summary>
    internal float Height { get; } = Read(part, "height", 10);
    /// <summary>And so high over its feet the air in front of it is open.</summary>
    internal float Room { get; } = Read(part, "room", 20);
    /// <summary>Behind an edge the ground lies at least so far down.</summary>
    internal float Drop { get; } = Read(part, "drop", 20);
    /// <summary>For so long its rider rides at it, at a walk and at its fastest.</summary>
    private readonly (double Slow, double Fast) _pushes = part.Two("pushes");
    private readonly (double Slow, double Fast) _between = part.Two("pushes_at");
    internal double Pushes(double pace) => _pushes.Slow + (_pushes.Fast - _pushes.Slow) * Math.Clamp((pace - _between.Slow) / (_between.Fast - _between.Slow), 0, 1);
    /// <summary>Faster than this it slows down on the last metres before it.</summary>
    internal float Enters { get; } = Read(part, "enters", 20);
    /// <summary>In so long the speed it came with goes over into the way its clip goes.</summary>
    internal float Eases { get; } = Read(part, "eases", 2);

    private static float Read(MountPart part, string name, double most) => part.Number(name) is > 0 and var value && value <= most
        ? (float)value : throw part.Wrong(name, $"has to be above 0 and at most {most}");
}
