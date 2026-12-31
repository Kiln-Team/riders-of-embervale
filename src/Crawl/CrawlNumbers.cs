// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>The numbers of an animal that crawls over rock (<c>parts.clings.crawl</c>): metres, seconds, degrees, m/s.</summary>
internal sealed record CrawlNumbers
{
    internal required CrawlShape Body { get; init; }
    internal required float Ball { get; init; }
    internal required float LooksAhead { get; init; }
    internal required float LooksBehind { get; init; }
    /// <summary>So much room it needs over its feet, for its rider too: what is lower is no way.</summary>
    internal required float Fits { get; init; }
    /// <summary>How far beside its middle it looks at the ground, to lie level across its way.</summary>
    internal required float Aside { get; init; }
    /// <summary>Its body's tilt from which on its toes begin to hold it, and where all of them do.</summary>
    internal required (float From, float Full) Grips { get; init; }
    /// <summary>The share of its pace on level ground that it has on steep rock: at ease and in a hurry, and the two paces there.</summary>
    internal required (double Eased, double Hurries, double At, double From) Rock { get; init; }
    internal double Slower(double pace) => Rock.Eased + (Rock.Hurries - Rock.Eased) * Math.Clamp((pace - Rock.At) / (Rock.From - Rock.At), 0, 1);
    /// <summary>A steep piece that is higher or lower than this makes it crawl, and as long as there is one of that kind it goes on.</summary>
    internal required (float Angle, float Height) Starts { get; init; }
    internal required (float Angle, float Height) Ends { get; init; }
    /// <summary>On its feet it looks so many metres past its forefeet for such a piece, and as far again as it gets in so many seconds.</summary>
    internal required (float From, double Seconds) Sees { get; init; }
    /// <summary>So many seconds on ground without one until it is back on its feet.</summary>
    internal required double Rests { get; init; }
    /// <summary>Out of the air it takes hold of rock that leans out over it until its up points down by so much.</summary>
    internal required float LeansOut { get; init; }
    /// <summary>What nobody may climb may still be walked on as long as its up points up by so much.</summary>
    internal required float WalksOn { get; init; }
    internal required double Brakes { get; init; }
    /// <summary>Ground that falls by so much a metre for so many metres is a deep drop: it is no faster than so many metres a second when it goes over its edge, and slows down before it by so much a second.</summary>
    internal required (float Steep, float Deep, float Speed, float Slows) Drops { get; init; }
    /// <summary>Degrees a second it comes round by itself along what it can't get over.</summary>
    internal required float Assists { get; init; }
    internal required float Falls { get; init; }
    /// <summary>Metres a second it springs off with: away from steep rock, and up from level ground and from rock.</summary>
    internal required (double Off, (double Level, double Rock) Up) Jumps { get; init; }
    /// <summary>The game moves its body to its place no faster than this.</summary>
    internal required float MostMetresPerSecond { get; init; }
    /// <summary>How quickly its body comes into a new lie (1/s), and how little it swings past.</summary>
    internal required float Spring { get; init; }
    internal required float Damped { get; init; }
    /// <summary>Degrees a second its body comes round by at most, over the sharpest edge too, or so many for each metre a second it goes if that is more.</summary>
    internal required (float Degrees, float Faster) SwingsMost { get; init; }
    /// <summary>Faster than so many metres a second its parts follow in less time, or they would stand off what they have come over.</summary>
    internal required double Hastens { get; init; }
    /// <summary>Seconds in which each part follows: neck, chest, hips, and its tail from the root to the tip.</summary>
    internal required IReadOnlyList<double> Eases { get; init; }
    internal required CrawlSight View { get; init; }
    internal required IReadOnlyList<int> Never { get; init; }
    internal bool Holds(WallHit hit, bool built) => hit.Built ? built : hit.Cell > 0 && !Never.Contains(hit.Cell);

    internal static CrawlNumbers Of(MountPart part, IReadOnlyList<int> never)
    {
        var rock = part.Numbers("rock", 4);
        var jumps = part.Numbers("jumps", 3);
        var eases = part.Numbers("eases");
        var drops = part.Numbers("drops", 4);
        var body = CrawlShape.Of(part["body"]);
        if (eases.Length != body.Tail.Count + 2) throw part.Wrong("eases", "needs one for the neck, the chest, the hips and each part of the tail");
        if (rock[3] <= rock[2]) throw part.Wrong("rock", "needs a pace in a hurry above the one at ease");
        var numbers = new CrawlNumbers
        {
            Body = body, Ball = (float)part.Number("ball"), LooksAhead = (float)part.Number("looks_ahead"), LooksBehind = (float)part.Number("looks_behind"), Aside = (float)part.Number("aside"), Fits = (float)part.Number("fits"),
            Grips = Pair(part, "grips"), Rock = (rock[0], rock[1], rock[2], rock[3]), Starts = Pair(part, "starts"), Ends = Pair(part, "ends"), Sees = Pair(part, "sees"), Rests = part.Number("rests"),
            LeansOut = (float)part.Number("leans_out"), WalksOn = (float)part.Number("walks_on"), Brakes = part.Number("brakes"), Drops = ((float)Math.Sin(drops[0] * Math.PI / 180), (float)drops[1], (float)drops[2], (float)drops[3]), Assists = (float)part.Number("assists"), Falls = (float)part.Number("falls"),
            Jumps = (jumps[0], (jumps[1], jumps[2])), MostMetresPerSecond = (float)part.Number("most"), Spring = (float)part.Number("spring"), Damped = (float)part.Number("damped"), SwingsMost = Pair(part, "swings_most"),
            Hastens = part.Number("hastens"), Eases = eases, View = CrawlSight.Of(part["view"]), Never = never,
        };
        if (numbers.Ball <= 0 || numbers.LooksAhead <= body.Fore || numbers.LooksBehind <= -body.Hind) throw part.Wrong("ball", "needs a size, and looks past both rows of feet");
        if (numbers.Starts.Angle <= numbers.Ends.Angle || numbers.Starts.Height <= numbers.Ends.Height) throw part.Wrong("ends", "has to be less than starts, or it goes back and forth");
        return numbers;
    }

    internal static (float, float) Pair(MountPart part, string name)
    {
        var (a, b) = part.Two(name);
        return ((float)a, (float)b);
    }
}

/// <summary>The numbers of its rider's view over rock (<see cref="CrawlView"/>): metres, seconds, degrees.</summary>
internal sealed record CrawlSight
{
    /// <summary>Metres from the middle of the view to the camera on level ground.</summary>
    internal required float Distance { get; init; }
    /// <summary>The middle of the view: so far off its feet along its own up, and so much higher straight up. On a face it is clear of the rock that way. And so far behind its own middle.</summary>
    internal required float OffRock { get; init; }
    internal required float High { get; init; }
    internal required float Behind { get; init; }
    /// <summary>Its rider's chest, ahead of the animal's middle and over its feet.</summary>
    internal required Vector2 Rider { get; init; }
    /// <summary>What the game's own way of keeping a camera out of rock is told: how big it is, how near it may come, and the seconds in which it does.</summary>
    internal required (float Ball, float Least, float In) Closer { get; init; }
    /// <summary>It looks ahead for so many seconds, in steps of so many metres, at a place every so many metres, and thinks again every so many seconds. The view is where it has to be so many seconds early.</summary>
    internal required double Sees { get; init; }
    internal required float Places { get; init; }
    internal required double Early { get; init; }
    internal required float Stride { get; init; }
    internal required double Every { get; init; }
    /// <summary>So many looks from places ahead in one step.</summary>
    internal required int Looks { get; init; }
    /// <summary>The camera's room is felt with a ball so big.</summary>
    internal required float Ball { get; init; }
    /// <summary>From so far its rider isn't larger than anybody likes, so many degrees over or under the middle of the picture at most. Nearer than the last one to its own middle it never comes by itself.</summary>
    internal required float Enough { get; init; }
    internal required double Middle { get; init; }
    internal required float Least { get; init; }
    /// <summary>How quickly it comes nearer and goes back: the share of its distance in a second, and back so many metres a second at least. It goes back once there has been room for so many seconds, and each change takes so many.</summary>
    internal required float Comes { get; init; }
    internal required (float Share, float Least) Leaves { get; init; }
    internal required double Waits { get; init; }
    internal required float Within { get; init; }
    /// <summary>It is as near as it has to be so many seconds before.</summary>
    internal required float Sooner { get; init; }
    /// <summary>A hand begins to pull before anybody can know it: at every moment it is no farther off than so many times the room a little beside the view, but for that alone never nearer than so many metres.</summary>
    internal required (float Share, float Least) Careful { get; init; }
    /// <summary>While the hand turns the view: how much nearer it may still be each second before it has to be there, for how many seconds the hand goes on like that, how many seconds late the server hears of it, for how many it reckons with rock behind it where it goes down headfirst, in how many seconds the camera gets there, how quickly it comes nearer at the most, and how big a ball it feels the way with.</summary>
    internal required (float Comes, float Goes, float Late, float Falls, float Within, float Most, float Ball) Hand { get; init; }
    /// <summary>On a face the middle of the view stands so many metres further off, from so many seconds before it is there, and gets there in so many.</summary>
    internal required (float Metres, float Sees, float In) Out { get; init; }
    /// <summary>From so many metres on the middle of the view goes to its rider's chest as the camera comes nearer, and at so many it is there, or so far over it.</summary>
    internal required (float From, float At, float Over) Closes { get; init; }
    /// <summary>How far it has gone there with the camera so many metres off, 0 to 1.</summary>
    internal float Close(float far) => Math.Clamp((Closes.From - far) / (Closes.From - Closes.At), 0, 1);
    /// <summary>With so much room, in metres, a view the hand has chosen is a good one.</summary>
    internal required float Good { get; init; }
    /// <summary>Degrees a second the view is led at where the hand turned it to a bad one, and how bad the calm way has to be for that.</summary>
    internal required float Hurries { get; init; }
    internal required float Urgent { get; init; }
    /// <summary>What a second of a view costs: its rider behind rock, behind the animal's own back, as near as can be; each degree from where the player has it; and each degree it is turned.</summary>
    internal required (float Hidden, float Passes, float Near, float Own, float Turned) Costs { get; init; }
    /// <summary>The animal's own back is taken to be so much thicker than it is.</summary>
    internal required float Spare { get; init; }
    /// <summary>The middle of the view comes so many seconds after the animal, and at most so many metres: what jerks under it stays under it.</summary>
    internal required double Lags { get; init; }
    internal required float LagsMost { get; init; }
    /// <summary>The view looks at most so far down by itself, at so many degrees a second, once the mouse has rested for so many seconds.</summary>
    internal required float Down { get; init; }
    internal required float Turns { get; init; }
    internal required double RestsFor { get; init; }

    internal static CrawlSight Of(MountPart part)
    {
        float Read(string name) => (float)part.Number(name);
        var (closer, rider, careful, hand, stands, costs) = (part.Numbers("closer", 3), part.Two("rider"), part.Two("careful"), part.Numbers("hand", 7), part.Numbers("out", 3), part.Numbers("costs", 5));
        return new()
        {
            Distance = Read("distance"), OffRock = Read("off_rock"), High = Read("high"), Behind = Read("behind"), Rider = new((float)rider.Item1, (float)rider.Item2), Closer = ((float)closer[0], (float)closer[1], (float)closer[2]),
            Sees = part.Number("sees"), Places = Read("places"), Early = part.Number("early"), Stride = Read("stride"), Every = part.Number("every"), Looks = (int)part.Number("looks"), Ball = Read("ball"), Enough = Read("enough"), Middle = part.Number("middle"), Least = Read("least"), Comes = Read("comes"), Leaves = CrawlNumbers.Pair(part, "leaves"), Waits = part.Number("waits"),
            Careful = ((float)careful.Item1, (float)careful.Item2), Hand = ((float)hand[0], (float)hand[1], (float)hand[2], (float)hand[3], (float)hand[4], (float)hand[5], (float)hand[6]), Out = ((float)stands[0], (float)stands[1], (float)stands[2]), Good = Read("good"), Closes = part.Numbers("closes", 3) is var c ? ((float)c[0], (float)c[1], (float)c[2]) : default, Hurries = Read("hurries"), Urgent = Read("urgent"), Costs = ((float)costs[0], (float)costs[1], (float)costs[2], (float)costs[3], (float)costs[4]), Sooner = Read("sooner"), Spare = Read("spare"),
            Within = Read("within"), Lags = part.Number("lags"), LagsMost = Read("lags_most"), Down = Read("down"), Turns = Read("turns"), RestsFor = part.Number("rests_for"),
        };
    }
}
