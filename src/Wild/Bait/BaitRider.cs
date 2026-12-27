// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// What one that waits for bait does with somebody on its bare back (<see cref="BaitRide"/>): it backs off the bank into the water, takes them down and glides out to the deep, rolls, and once they have stood enough of
/// that it comes up with them. Kiln flies it there, as it flies a ridden one that dives (<see cref="IDiveHost"/>), and all it shows are states of its graph. <see cref="WildRide"/> has the rest: up, the bar, and off it
/// again.
/// </summary>
internal sealed class BaitRider(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking, BaitLife life, HorseRarity rarity, WorldPosition? deep, IDiveHost? depths, Flat? land, Action drowned, Action drops) : IUnderRider
{
    /// <summary>Seconds Kiln is asked for the flight at the most.</summary>
    private const double AsksFor = 1;
    private const double BreathesEvery = 1;
    /// <summary>Metres it may still be above its depth for the first roll to come, and seconds it waits for that at the most.</summary>
    private const double NearEnough = 0.2, WaitsAtMost = 8;
    /// <summary>Metres at which it is at the deep water.</summary>
    private const double There = 0.3;
    /// <summary>Seconds after a roll in which the air doesn't run out: the roll has faded from their body by then, and what takes them off begins from its start.</summary>
    private const double Fades = 0.3;
    /// <summary>In tar it swims to the bank with them, whether it is theirs or they have lost it: on foot out in it they get one metre far and are dead after five seconds (bait-6). Metres a second, degrees a second it
    /// turns, seconds that takes at the most, and metres (at most so many seconds) it goes on over firm ground, so that nobody gets down into the edge of the tar.</summary>
    private const double Carries = 2.5, CarriesRound = 75, CarriesAtMost = 14, CarriesUp = 1, CarriesUpAtMost = 1;
    /// <summary>A bank can be so narrow that there is tar on one side of it and a wall on the other (bait-8). So it turns there, the least it has to, until somebody can get down beside it: degrees it may turn,
    /// each with both of its sides, how near it has to have come to one, and how often it goes on for another metre where none of them will do. First the ways that leave them a step to the tar (in bait-9 they stood
    /// five centimetres from it), then any.</summary>
    private static readonly double[] Turned = [0, 22.5, -22.5, 45, -45, 67.5, -67.5, 90];
    private const double TurnedTo = 3;
    private const int GoesOnAtMost = 3;
    /// <summary>So far they lean, and it is seen on them.</summary>
    private const float Seen = 0.35f;

    private readonly IDiveHost? _depths = depths;
    private RideSnapshot _seat;
    private bool _seated, _flies, _flew, _refused, _out, _dropped, _ashore;
    private double _t, _asked, _breath, _speed, _yaw, _carried;
    /// <summary>Which way it was turned as they got on: it backs off from there.</summary>
    private double? _faced;
    /// <summary>The surface of the water it goes under, and the bed under it.</summary>
    private double? _surface, _bed;
    /// <summary>The roll of the row that has been decided, how many they have stood, what they leaned against the one that is there, and which way it rolled last.</summary>
    private int _decided = -1, _stood;
    private (int At, double Holds)? _holds;
    private BuckThrow _side = BuckThrow.Left;
    /// <summary>Their pose for the rest of the roll that has been decided.</summary>
    private string _answer = "";
    /// <summary>Since when it is theirs, and how high it was then.</summary>
    private (double At, double Y)? _won;
    /// <summary>Since when it takes them to the bank, and where and when it came onto firm ground there.</summary>
    private double? _brings;
    private (Flat At, double Since)? _firm;
    /// <summary>There: how it stood, how many ways of <see cref="Turned"/> are out, the one it turns to, how often it has gone on, and that there is nothing for them on this bank.</summary>
    private double? _cameIn, _turnsTo;
    private int _ways, _wentOn;
    private bool _nowhere;
    /// <summary>There is nothing left of the bank to go on to.</summary>
    private bool _atItsEnd;
    private MountSide? _firmSide;
    private IClip? _held;

    private BaitRide Ride => life.Ride;
    private int Needs => Ride.RollsFor(rarity);

    public bool Rides { get; private set; }
    public double Speed => _speed;
    public HorseGait Gait => HorseGait.Swimming;
    public bool Lost => _depths is null || _refused;
    public bool Rested => _won is { } won && _t - won.At >= Ride.Won.Seconds + Ride.Sits && !Brings;
    public bool Brings => _flies && land is not null && !_ashore && !_nowhere && _carried < CarriesAtMost;
    public bool Brought => _ashore;
    public MountSide Near => _firmSide ?? MountSide.Left;
    /// <summary>Once it has been under with them, they are let go where they are: the water takes them. On the bank they get down.</summary>
    public bool Drops => _flew && !_ashore;
    public bool LetGo => !_out;
    public double? Done => (double)Math.Min(_stood, Needs) / Needs;

    /// <summary>Into the tar or the water only from there. From a bank with no room beside it they are let go where it stands.</summary>
    public IWayDown? Off(bool thrown) => thrown && _out && !_ashore && _firm is null ? new SwimOff(horse.Mount, _side == BuckThrow.Right ? MountSide.Right : MountSide.Left, Ride.Off) : null;

    public void Seated(RideSnapshot seat) => (_seat, _seated) = (seat, true);

    public void Starts()
    {
        Rides = true;
        // It was held where it stood while they got on.
        host.FreeReins(horse.Horse);
    }

    public void Ends()
    {
        if (!Rides) return;
        Rides = false;
        Lets();
        if (!_flies || _depths is not { } depths) return;
        _flies = false;
        if (depths is TarDepths && !_ashore && (_out || _won is not null) && !Brings)
            host.Info($"The wild {horse.Mount.Key} {horse.Horse} found no firm ground {(_firm is null ? "to take somebody to" : "beside it for somebody to get down to")}{(land is null || _nowhere ? "" : $" in {CarriesAtMost} s")}: they are let go {(_firm is null ? "in the tar" : "on the bank")}{(host.TransformOf(horse.Horse) is { } body ? $" at {body.Position.X:0} {body.Position.Y:0} {body.Position.Z:0}" : "")}.");
        depths.Drop(_seat);
        depths.Landed(_seat);
    }

    public BarePose? Pose
    {
        get
        {
            if (!Rides) return null;
            if (_won is { } won) return _t - won.At < Ride.Won.Seconds ? new(WildPoses.Of(Ride.Won.Name), won.At - _t, default) : new(Ride.SitPose, 0, default);
            if (_t < Ride.Gets.Seconds) return new(WildPoses.Of(Ride.Gets.Name), -_t, bucking.Lean);
            // Whoever has lost only holds on, all the way to the bank.
            if (_brings is not null) return new(WildPoses.Of(Ride.Glide.Name), 0, default);
            if (bucking is not { Phase: BuckPhase.Throwing, Now: { } roll }) return new(WildPoses.Of(Ride.Glide.Name) + Leaning(), 0, bucking.Lean);
            return new(_decided == bucking.At ? _answer : WildPoses.Of(Of(roll.Kind).Name), -bucking.Into, bucking.Lean);
        }
    }

    public void Step(double seconds, RunPart part)
    {
        if (seconds <= 0 || !Rides || !_seated || _depths is not { } depths || host.TransformOf(horse.Horse) is not { } body) return;
        _t += seconds;
        if (!_dropped && _t >= life.Drops)
        {
            _dropped = true;
            drops();
        }
        if (_faced is null) (_faced, _yaw) = (body.YawDegrees, body.YawDegrees);
        if (!Flies(depths, seconds)) return;
        if (_surface is null && deep is { } bottom) _surface = bottom.Y + depths.WaterOver(bottom);
        // Neither of them drowns by the game's own breath: what runs out is the bar.
        if ((_breath += seconds) >= BreathesEvery)
        {
            _breath = 0;
            depths.Breathe(horse.Horse);
            depths.Breathe(rider);
        }
        if (part == RunPart.Runs) Rolls(seconds, body.Position);
        else if (part == RunPart.GivesUp) _won ??= (_t, body.Position.Y);
        if (bucking.Phase != BuckPhase.Throwing) Lets();
        var way = part is RunPart.Stops or RunPart.Brings ? default : _won is { } won ? Up(seconds, body.Position.Y, won) : Down(seconds, body.Position);
        _speed = way.Length();
        // It turns only gently, and not while it backs off the bank or comes up.
        if (_won is null && _t >= life.Slides.Until && way.X * way.X + way.Z * way.Z > 0.01f)
        {
            var off = Handling.Off(Math.Atan2(way.X, way.Z) * 180 / Math.PI, _yaw);
            _yaw = Handling.Off(_yaw + Math.Clamp(off, -Ride.Turns * seconds, Ride.Turns * seconds), 0);
        }
        if (part is RunPart.GivesUp or RunPart.Brings && Carried(seconds, body) is { } ashore) (way, _speed) = (ashore, ashore.Length());
        var heading = (float)(_yaw * Math.PI / 180);
        depths.Passes(seconds);
        depths.Fly(_seat, new AirOrder(way, new(MathF.Sin(heading), 0, MathF.Cos(heading)), Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading)));
        host.Show(horse.Horse, Shows(part));
        host.Bend(horse.Horse, 0);
    }

    private bool Flies(IDiveHost depths, double seconds)
    {
        if (_flies) return true;
        if (depths.TakeOff(_seat, out var later) is { } why)
        {
            if (later && (_asked += seconds) < AsksFor) return false;
            if (!_refused) host.Info($"The wild {horse.Mount.Key} {horse.Horse} can't take anybody under: {why}.");
            _refused = true;
            return false;
        }
        (_flies, _flew) = (true, true);
        return true;
    }

    private uint Shows(RunPart part)
    {
        if (_won is { } won) return _t - won.At < Ride.Won.Seconds ? Ride.Won.Id : Swims;
        if (_brings is not null) return Swims;
        if (part != RunPart.Runs) return Ride.Glide.Id;
        if (_t < Ride.Gets.Seconds) return Ride.Gets.Id;
        return bucking is { Phase: BuckPhase.Throwing, Now: { } roll } ? Of(roll.Kind).Id : Ride.Glide.Id;
    }

    private uint Swims => _speed > 0.1 ? life.Away.Id : HorseClips.IdOf(_ashore ? Legs.Stand : _cameIn is null ? Legs.Tread
        : _turnsTo is not { } to || Handling.Off(to, _yaw) is var off && Math.Abs(off) < TurnedTo ? Legs.Stand : off > 0 ? Legs.TurnRight : Legs.TurnLeft);

    private WildAct Of(BuckThrow side) => side == BuckThrow.Right ? Ride.Right : Ride.Left;

    private string Leaning() => bucking.Lean.X > Seen ? "_to_right" : bucking.Lean.X < -Seen ? "_to_left" : "";

    /// <summary>The first roll waits until they are deep enough, each is decided at its kick, the air goes, and once enough have been stood it is theirs.</summary>
    private void Rolls(double seconds, WorldPosition at)
    {
        if (bucking is { Phase: BuckPhase.Gathered, At: 0 } && _t < WaitsAtMost && Depth(at) is { } aim && at.Y > aim + NearEnough) bucking.Waits(seconds);
        if (bucking is { Phase: BuckPhase.Throwing, Now: { } roll } && _decided != bucking.At)
        {
            // The step that passes the kick has no lean any more: the last one before it counts.
            if (bucking.Holds is { } holds) _holds = (bucking.At, holds);
            if (bucking.Into >= Ride.Kick) Decides(roll.Kind);
        }
        if (_stood >= Needs)
        {
            if (bucking.Phase != BuckPhase.Throwing) bucking.Wins();
        }
        else if (_t >= life.Slides.Until && (bucking.Phase != BuckPhase.Gathered || bucking.Into >= Fades)) bucking.Drains(seconds / Ride.AirFor(rarity));
        if (bucking.Phase != BuckPhase.Fell || _out) return;
        _out = true;
        drowned();
    }

    private void Decides(BuckThrow side)
    {
        (_decided, _side) = (bucking.At, side);
        var held = side == BuckThrow.Right ? Ride.RightHeld : Ride.LeftHeld;
        if (_holds is not { } lean || lean.At != bucking.At || lean.Holds < WildNumbers.StoodFrom)
        {
            // It goes all the way round.
            _answer = WildPoses.Of(Of(side).Name) + Leaning();
            bucking.Decides(false);
            bucking.Misses(Ride.CostFor(rarity));
            return;
        }
        _stood++;
        bucking.Decides(true);
        _answer = WildPoses.Of(held.Name);
        // The held one is the same clip up to here: it goes on from this picture. A Kiln that can't start it there leaves it as it is.
        if (host.Blows.KeepsTime) _held = host.Blows.PlayFrom(horse.Horse, held.Name, -bucking.Into);
    }

    /// <summary>The held roll is over, or nobody is on it any more.</summary>
    private void Lets()
    {
        if (_held is { } clip) SaddleCoordinator.Quietly(clip.Dispose);
        _held = null;
    }

    /// <summary>The height its feet belong at: so much water over its long axis, or as much as there is.</summary>
    private double? Depth(WorldPosition at)
    {
        if (_surface is not { } surface || deep is not { } bottom) return null;
        if (_depths!.Read(_seat).Height is { } height) _bed = at.Y - height;
        var column = surface - (_bed ?? bottom.Y);
        return surface - Math.Min(Ride.Deep + Ride.Axis, Math.Max(horse.Mount.Reins.FloatsFrom, column - Ride.Bed));
    }

    /// <summary>Back off the bank and down, then out to the deep water.</summary>
    private Vector3 Down(double seconds, WorldPosition at)
    {
        if (_t < life.Slides.From) return default;
        var here = Flat.Of(at);
        var back = Handling.Off(_faced!.Value + 180, 0);
        var (way, speed) = (back, 0.0);
        if (_t < life.Slides.Until) speed = (life.Slid(_t) - life.Slid(_t - seconds)) / seconds;
        else if (deep is { } bottom && here.To(Flat.Of(bottom)) is var far && far > There) (way, speed) = (here.Toward(Flat.Of(bottom)), Math.Min(Ride.Glides, far));
        var rise = Depth(at) is { } aim ? Math.Clamp((aim - at.Y) * 2, -Ride.Rises, Ride.Rises) : 0;
        var radians = way * Math.PI / 180;
        return new((float)(Math.Sin(radians) * speed), (float)rise, (float)(Math.Cos(radians) * speed));
    }

    /// <summary>Its way to the bank with them, nose first, until the ground carries it and somebody can get down there; null where it has none to go.</summary>
    private Vector3? Carried(double seconds, EntityTransform body)
    {
        if (land is not { } bank || _won is { } won && _t - won.At < Ride.Won.Seconds) return null;
        _brings ??= _t;
        // As far as its body really gets: by the clock, a slow server let them go in the middle of the tar.
        _carried += SaddleTick.Moved(seconds);
        var at = Flat.Of(body.Position);
        if (!_depths!.Aground) (_firm, _cameIn, _turnsTo, _ways) = (null, null, null, 0);
        else _firm ??= (at, _t);
        // One that a stone holds up there is ashore too.
        if (_cameIn is not null || _firm is { } firm && (firm.At.To(at) >= CarriesUp || _t - firm.Since >= CarriesUpAtMost))
        {
            Turns(seconds, body, at.To(bank));
            return default(Vector3);
        }
        var off = Handling.Off(at.Toward(bank), _yaw);
        Round(at.Toward(bank), seconds);
        var (sin, cos) = Math.SinCos(_yaw * Math.PI / 180);
        var speed = Carries * Math.Max(0, Math.Cos(off * Math.PI / 180));
        return new((float)(sin * speed), 0, (float)(cos * speed));
    }

    /// <summary>On the bank: one way after the other is looked at from where it stands, and it turns to the first that has room for them and a step to spare. Where none has, it goes on a little, if the
    /// bank does; at its end any firm place will do.</summary>
    private void Turns(double seconds, EntityTransform body, double further)
    {
        var from = _cameIn ??= _yaw;
        if (_ashore || _nowhere) return;
        if (_turnsTo is { } to)
        {
            Round(to, seconds);
            if (Math.Abs(Handling.Off(to, body.YawDegrees)) > TurnedTo) return;
            // As it really stands by now, on a slope or not.
            var room = SaddleRoom.Firm(host, horse.Mount, body, _ways < Turned.Length, out _firmSide);
            if (room == Probe.No) (_turnsTo, _ways) = (null, _ways + 1);
            _ashore = room == Probe.Yes;
            return;
        }
        if (_ways == Turned.Length && !_atItsEnd)
        {
            if (_wentOn < GoesOnAtMost && further >= CarriesUp)
                switch (SaddleRoom.Firm(host, Facing(body, from), new(0, (float)CarriesUp)))
                {
                    case Probe.Later: return;
                    case Probe.Yes: GoesOn(); return;
                }
            _atItsEnd = true;
        }
        if (_ways < 2 * Turned.Length)
        {
            var way = Handling.Off(from + Turned[_ways % Turned.Length], 0);
            switch (SaddleRoom.Firm(host, horse.Mount, Facing(body, way), _ways < Turned.Length, out _))
            {
                case Probe.Yes: _turnsTo = way; break;
                case Probe.No: _ways++; break;
            }
            return;
        }
        if (!(_nowhere = _wentOn >= GoesOnAtMost || further < CarriesUp)) GoesOn();
    }

    private void GoesOn() => (_cameIn, _ways, _firm, _atItsEnd, _wentOn) = (null, 0, null, false, _wentOn + 1);

    private static EntityTransform Facing(EntityTransform body, double yaw) => body with { Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180)) };

    private void Round(double to, double seconds) => _yaw = Handling.Off(_yaw + Math.Clamp(Handling.Off(to, _yaw), -CarriesRound * seconds, CarriesRound * seconds), 0);

    /// <summary>Up to where it floats, by the second of its clip in which it is at the surface.</summary>
    private Vector3 Up(double seconds, double y, (double At, double Y) won)
    {
        if (_surface is not { } surface) return default;
        var share = Math.Clamp((_t - won.At + seconds) / Ride.Surfaces, 0, 1);
        var to = won.Y + (surface - horse.Mount.Reins.FloatsFrom - won.Y) * share * share * (3 - 2 * share);
        return new(0, (float)Math.Clamp((to - y) / seconds, -Ride.Rises * 2, Ride.Rises * 2), 0);
    }
}

/// <summary>Off it where the air is out: the water takes them away to the side it rolled to, upright and treading water by the end (art/croc/bareback.py).</summary>
/// <param name="way">Rows of seconds, metres out to the side, up and ahead, and degrees turned to it.</param>
internal sealed class SwimOff(Mount mount, MountSide side, double[][] way) : IWayDown
{
    private readonly Course _out = new(way, 1), _up = new(way, 2), _ahead = new(way, 3), _turned = new(way, 4);

    public MountSide Side => side;
    public string Clip => MountTimes.FallClip(side);
    public WayNote Note => new(mount, WayKind.Off, side, default, Quaternion.Identity, 0, 0, default, default);
    public double Seconds => way[^1][0];
    /// <summary>There are no feet to put down.</summary>
    public double FeetDownAt => Seconds;

    public AttachmentOffset At(double t) =>
        new(new Vector3((float)(Sides.Out(side) * _out.At(t)), (float)_up.At(t), (float)_ahead.At(t)), ClimbWay.Turn(-Sides.Out(side) * _turned.At(t)));

    public double OnFoot(double t) => 0;
}
