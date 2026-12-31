// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>How an animal stands on uneven ground: how many feet it has, and what its legs can do about a slope or a step before the body has to (<see cref="BodySprings"/>).</summary>
internal sealed class Footing
{
    internal int Feet { get; }
    /// <summary>Hooves stand on nearly straight legs. Leave room to reach down before a crest.</summary>
    internal bool Hooves { get; }
    /// <summary>The number of the game's foot solver in its graphs; 0 for an animal without one, whose legs hang as its clips have them. By that number a player's game knows whose legs
    /// it is about to draw. Kiln names each solver after the graph and writes its number on the creature.</summary>
    internal uint Solver { get; }
    private readonly uint _bareSolver;

    /// <summary>True when <paramref name="number"/> matches this mount's main or bare-graph foot solver.</summary>
    internal bool MatchesSolver(uint number) => Solver != 0 && (number == Solver || number == _bareSolver);
    /// <summary>The body's share of a slope along and across it (also blocks/creatures.json, SlopeAlignment), and the degrees along it that are left to the
    /// legs at most: a horse's stand nearly straight and reach no more than a few centimetres further down.</summary>
    internal double Along { get; }
    internal double Across { get; }
    /// <summary>What the game's server SlopeAlignment actually applies along the body: <see cref="Along"/> for an animal with a foot solver, 1.0 for one without (art/kit/blocks.py).</summary>
    internal double ServerAlong => Solver != 0 ? Along : 1;
    internal double LegsTake { get; }
    /// <summary>Metres the body goes down at most for a foot that hangs in the air, and only until another leg has to fold by so many.</summary>
    internal double Sinks { get; }
    internal double Folds { get; }
    /// <summary>A foot whose joint the clip has higher than this is in the air. While a horse stands on it, it is 0.11 m up.</summary>
    internal double OffTheGround { get; }
    /// <summary>How quickly the suspension follows vertical ground changes, pitch changes, and roll changes, in 1/s.</summary>
    internal double RiseRate { get; }
    internal double TiltRate { get; }
    internal double RollRate { get; }
    /// <summary>Calm-back angular velocity (deg/s) and acceleration (deg/s²) bounds for pitch and roll.</summary>
    internal double MaxPitchRate { get; }
    internal double MaxPitchAccel { get; }
    internal double MaxRollRate { get; }
    internal double MaxRollAccel { get; }
    /// <summary>Maximum gentle upward belly clearance over sharp crests and bumps (metres).</summary>
    internal double CrestFloat { get; }
    /// <summary>Maximum drop in metres towards the lower paw plant on a short mound.</summary>
    internal double HollowReach { get; }
    /// <summary>Time window (seconds) over which moving ground is sampled along the body's path.</summary>
    internal double LookAhead { get; }
    /// <summary>Foremost and hindmost leg rows along the body (metres from root, from skeleton.rows).</summary>
    internal double ForeRow { get; }
    internal double HindRow { get; }
    /// <summary>Widest lateral foot reach from centerline (metres); 0 when <see cref="Footprint"/> is empty.</summary>
    internal double MaxAside { get; }
    /// <summary>For wide stances, the feet lie well beyond the leg roots. Pairs of metres ahead and out to either side, fore to hind.</summary>
    internal (double Ahead, double Aside)[] Footprint { get; } = [];
    private readonly int[]? _soleSlots;

    // From the animal's "stance": half tracks measured at the idle soles, then spare
    // downward reach from the joint chains and the plan's upward limit, all in metres.
    private readonly (double Fore, double Hind, double ForeDown, double HindDown, double Up) _stance;

    /// <summary>Slot index in <see cref="HorseSprings.Slotted"/> for the <paramref name="foot"/>'s animated sole (before the solver).</summary>
    internal int SoleSlot(int foot) => _soleSlots is { } slots ? slots[foot] : HorseSprings.SoleSlot(foot);

    internal Footing(MountPart mount, string mod = HorseKinds.ModId)
    {
        var skeleton = mount["skeleton"];
        var legs = skeleton.Each("legs");
        Feet = legs.Length;
        Hooves = legs.Any(leg => leg.Text("kind", null) == "hoof");
        if (Feet is 0 or > HorseSprings.MostFeet) throw skeleton.Wrong("legs", $"has to have one to {HorseSprings.MostFeet} of them");
        if (skeleton.Flag("solver", false))
        {
            var graph = mount["names"].Text("graph");
            Solver = NumberOf($"{mod}.{graph}.feet");
            if (graph.EndsWith("-moves", StringComparison.Ordinal))
                _bareSolver = NumberOf($"{mod}.{graph[..^"-moves".Length]}-bare.feet");
        }
        if (skeleton.Has("sole_slots"))
        {
            var names = skeleton.Words("sole_slots");
            if (names.Length != Feet) throw skeleton.Wrong("sole_slots", $"has to have {Feet} slot names");
            _soleSlots = new int[Feet];
            HashSet<int> used = [];
            for (var i = 0; i < Feet; i++) used.Add(HorseSprings.FootSlot(i));
            for (var i = 0; i < Feet; i++)
            {
                if (!TrySlotIndex(names[i], out var slot) || !used.Add(slot))
                    throw skeleton.Wrong("sole_slots", $"'{names[i]}' has to be a distinct Generic00..Generic19 slot");
                _soleSlots[i] = slot;
            }
        }
        var rows = skeleton["rows"];
        double fore = double.NegativeInfinity, hind = double.PositiveInfinity;
        foreach (var name in rows.Names)
        {
            var at = rows.Number(name);
            if (at > fore) fore = at;
            if (at < hind) hind = at;
        }
        if (!(fore > hind)) throw skeleton.Wrong("rows", "has to have fore and hind rows");
        (ForeRow, HindRow) = (fore, hind);
        var stands = mount["handling"]["footing"];
        if (stands.Has("footprint"))
        {
            var parts = stands.Numbers("footprint", Feet);
            if (Feet < 4 || Feet % 2 != 0) throw stands.Wrong("footprint", "needs at least two pairs of feet");
            Footprint = new (double, double)[Feet / 2];
            for (var i = 0; i < Footprint.Length; i++)
            {
                var (ahead, aside) = (parts[i * 2], parts[i * 2 + 1]);
                if (aside is <= 0 or > 4 || Math.Abs(ahead) > 4 || i > 0 && ahead >= Footprint[i - 1].Ahead)
                    throw stands.Wrong("footprint", "give pairs of distances ahead and to the side, from front to back");
                Footprint[i] = (ahead, aside);
                MaxAside = Math.Max(MaxAside, aside);
            }
            (ForeRow, HindRow) = (Footprint[0].Ahead, Footprint[^1].Ahead);
            if (ForeRow <= 0 || HindRow >= 0) throw stands.Wrong("footprint", "needs feet both ahead of and behind the middle");
        }
        ((Along, Across), LegsTake) = (stands.Two("shares"), stands.Number("legs_take"));
        if (Along is not (> 0 and <= 1) || Across is not (> 0 and <= 1)) throw stands.Wrong("shares", "has to be two numbers over 0, up to 1");
        (Sinks, Folds, OffTheGround) = (stands.Number("sinks"), stands.Number("folds"), stands.Number("off_the_ground"));
        (RiseRate, TiltRate, RollRate) = (stands.Number("rise_rate"), stands.Number("tilt_rate"), stands.Number("roll_rate"));
        if (!(RiseRate > 0 && TiltRate > 0 && RollRate > 0)) throw stands.Wrong("rise_rate", "rise_rate, tilt_rate and roll_rate have to be above 0");
        (MaxPitchRate, MaxPitchAccel) = (stands.Number("max_pitch_rate"), stands.Number("max_pitch_accel"));
        (MaxRollRate, MaxRollAccel) = (stands.Number("max_roll_rate"), stands.Number("max_roll_accel"));
        if (!(MaxPitchRate > 0 && MaxPitchAccel > 0 && MaxRollRate > 0 && MaxRollAccel > 0))
            throw stands.Wrong("max_pitch_rate", "angular rate and acceleration limits have to be above 0");
        CrestFloat = stands.Number("crest_float");
        if (CrestFloat is < 0 or > 0.25) throw stands.Wrong("crest_float", "has to be from 0 to 0.25 metres");
        HollowReach = stands.Number("hollow_reach", 0);
        if (HollowReach is < 0 or > 0.35) throw stands.Wrong("hollow_reach", "has to be from 0 to 0.35 metres");
        LookAhead = stands.Number("look_ahead");
        if (LookAhead is < 0 or > 1.2) throw stands.Wrong("look_ahead", "has to be from 0 to 1.2 seconds");
        var stance = stands.Numbers("stance", 5);
        if (stance.Any(one => one is <= 0 or > 4)) throw stands.Wrong("stance", "has to be five distances in metres above 0, up to 4");
        _stance = (stance[0], stance[1], stance[2], stance[3], stance[4]);
    }

    internal readonly record struct Contact(double Ahead, double Aside, double Y);
    internal readonly record struct Plane(double Height, double Tilt, double Roll);

    /// <summary>Keep the ride's lean and let the legs take the rest across a slope.
    /// Lower the body only as far as the low pair need. Extra lean is necessary
    /// only when the high pair would run out of room to fold.</summary>
    internal Plane StandOn(Plane ground)
    {
        if (Solver == 0 || ground.Roll == 0) return ground;
        var (fore, hind, front, back, up) = _stance;
        // Leave a centimetre of reach for the shift of the paw in the idle clip.
        front -= .01;
        back -= .01;
        var full = Math.Abs(ground.Roll);
        var cosPitch = Math.Cos(ground.Tilt);
        var ride = Across * Math.Atan(Math.Tan(full) / cosPitch);

        // At lateral distance x in the clip the height difference is
        // x * sin(full - roll) / groundNormal.Y. Bound the difference
        // between each downhill leg and the widest uphill one.
        var wide = Math.Max(fore, hind);
        var limit = Math.Min(up / wide, Math.Min((up + front) / (wide + fore), (up + back) / (wide + hind)));
        var normalY = Math.Cos(full) * cosPitch;
        var roll = Math.Min(25 * Math.PI / 180, Math.Max(ride, full - Math.Asin(Math.Min(1, limit * normalY))));
        var left = Math.Sin(full - roll) / normalY;
        var lower = Math.Max(0, Math.Max(fore * left - front, hind * left - back));
        return new(ground.Height - lower, ground.Tilt, Math.CopySign(roll, ground.Roll));
    }

    /// <summary>Fit the ground itself, before a leg's limits and its delay. Coordinates are
    /// horizontal metres along the heading and to its right, Y relative to the server.</summary>
    internal Plane? Fit(Span<Contact> feet, double server) => Fit(feet, server, checkRows: false);

    private Plane? Fit(Span<Contact> feet, double server, bool checkRows)
    {
        if (feet.Length < 3) return null;
        double z = 0, x = 0, y = 0;
        foreach (var p in feet) (z, x, y) = (z + p.Ahead, x + p.Aside, y + p.Y);
        (z, x, y) = (z / feet.Length, x / feet.Length, y / feet.Length);

        // The rows need not be symmetric. Three non-collinear plants still give
        // both grades when one ray missed or struck the rider.
        double zz = 0, xx = 0, zx = 0, zy = 0, xy = 0;
        foreach (var p in feet)
        {
            var (a, b, h) = (p.Ahead - z, p.Aside - x, p.Y - y);
            zz += a * a;
            xx += b * b;
            zx += a * b;
            zy += a * h;
            xy += b * h;
        }
        var det = zz * xx - zx * zx;
        if (det < .01) return null;
        var along = (zy * xx - xy * zx) / det;
        var across = (xy * zz - zy * zx) / det;
        var middle = y - along * z - across * x;

        double lowest = 0, highest = 0;
        var worst = 0;
        for (var i = 0; i < feet.Length; ++i)
        {
            var p = feet[i];
            var error = p.Y - (middle + p.Ahead * along + p.Aside * across);
            if (error > highest) (highest, worst) = (error, i);
            lowest = Math.Min(lowest, error);
        }
        // On a wide stance even a rider hit can be within uphill reach.
        // Drop one high point only if the other rows agree on a plane.
        // Two high corners and two low ones on a dune are real ground.
        if (checkRows && (highest > .02 || lowest < -.02)) return null;
        if (!checkRows && feet.Length > 4 && highest > .04 && highest > -lowest)
        {
            feet[worst] = feet[^1];
            if (Fit(feet[..^1], server, checkRows: true) is { } rest) return rest;
        }
        // A wide stance on a crest can put the centre beyond the leash.
        // Keep the grade and limit the height in BodySprings.
        if (along * along + across * across > 1.42) return null; // tan²(50°)
        var sink = Math.Min(Math.Clamp(-lowest, 0, Sinks), Math.Max(0, Folds - highest));
        var tilt = Math.Atan(along);
        // Lie.With tilts the up vector. Its lateral grade is tan(roll) / cos(tilt).
        return new(server + middle - sink, tilt, Math.Atan(across * Math.Cos(tilt)));
    }

    /// <summary>Maps AttachmentSlot names Generic00..Generic19 to their indices 16..35 in <see cref="HorseSprings.Slotted"/>.</summary>
    private static bool TrySlotIndex(string name, out int slot)
    {
        slot = -1;
        if (!name.StartsWith("Generic", StringComparison.Ordinal) || name.Length != 9) return false;
        if (!int.TryParse(name.AsSpan(7), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) || n is < 0 or > 19) return false;
        slot = 16 + n;
        return slot < HorseSprings.AllSlots;
    }

    /// <summary>The game's number of a name (FNV-1a).</summary>
    private static uint NumberOf(string name)
    {
        var number = 0x811C9DC5;
        foreach (var letter in System.Text.Encoding.UTF8.GetBytes(name)) number = unchecked((number ^ letter) * 0x01000193);
        return number;
    }
}
