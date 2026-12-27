// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Kiln;

namespace WarHorse;

/// <summary>A hoof as a player's screen has it: how far ahead of the body's middle it is and how far to its +x side, and how much higher the game's
/// foot solver put it than the clip did, for there the ground is that much higher than the body's own plane. <paramref name="Lifted"/>: how high the clip has it
/// over that plane. All in metres.</summary>
internal readonly record struct Hoof(double Ahead, double Aside, double Higher, double Lifted = 0);

/// <summary>
/// The body of an animal on its feet, however many it has. The server puts a horse on the ground as a board: its height goes up and down with every edge, and it
/// tilts with the ground under its middle at once. Here the body goes by the ground its hooves have found, softly, and leaves a part of the
/// slope to its legs. On level ground it is where the server has it.
/// The solver goes by the body, too, and takes a moment: on their own the two never come to rest on uneven ground. On the way nobody sees that. So a horse
/// that stands takes the middle of what its hooves say for a moment, and then it stays there until it goes or the ground under it changes.
/// </summary>
internal sealed class BodySprings(Footing? footing = null)
{
    /// <summary>What its legs can do. It may change: a screen draws an animal before it knows which one it is.</summary>
    internal Footing Footing { get; set; } = footing ?? Mounts.Default.Footing;
    /// <summary>Degrees the ground under the hooves may be off from what the server says, and the steepest it can be.</summary>
    private const double Believes = 25, Steepest = 50;
    /// <summary>How soon the body follows in height and in tilt, in 1/s; sooner at speed, for the ground comes faster.</summary>
    private const double Rises = 9, Tilts = 20, WithPace = 0.6;
    /// <summary>The body goes down for a hoof that hangs in the air: from this many metres on, by <see cref="Footing.Sinks"/> at most, and only until another leg has to fold by
    /// <see cref="Footing.Folds"/>.</summary>
    private const double Hangs = 0.015;
    /// <summary>A leg stands nearly straight: from this many metres down on it is stretched, and the ground is further down than it can tell. So the body goes further than it says,
    /// so many times, but not as if it were lower than <see cref="Deepest"/>; and at a gallop, where nobody sees a hoof hang and a calm back is worth more, not at all.</summary>
    private const double Stretched = 0.01, Further = 8, Deepest = 0.3, Slow = 3, Fast = 9;
    /// <summary>Metres the body may be off from where the server has it. What is more goes away at once, but not in one frame, in 1/s.</summary>
    private const double Leash = 0.3, Pulls = 25;
    /// <summary>What a landing takes over from the fall, in m/s: one dip of a few centimetres.</summary>
    private const double Lands = 1.5;
    /// <summary>In the air the body goes back to where the server has it, in 1/s.</summary>
    private const double InAir = 6;
    /// <summary>Seconds after which the hooves' word counts no more.</summary>
    private const double Forgets = 0.1;
    /// <summary>A horse that has stood for so many seconds begins to settle, and has settled after so many: from then on it goes by nothing its hooves say. Until the first it is
    /// drawn as on its way, for places from the server may be late by a quarter of a second in the middle of a gallop.</summary>
    internal const double Settles = 0.3, Settled = 1;
    /// <summary>Unless the ground under a hoof is that many metres higher or lower than when all was at rest, for that many seconds: somebody dug or built there. A hoof that
    /// the clip has higher than <see cref="Footing.OffTheGround"/> doesn't count, nor one it has put down further than <see cref="Elsewhere"/>
    /// from there: a horse that looks round takes a step.</summary>
    private const double Changed = 0.04, ForLong = 0.25, Elsewhere = 0.03;

    private double _height, _rise, _tilt, _tilting, _sunk, _sinking, _pace, _server, _serverRise, _serverSlope;
    // The hooves, as many as there are, and how the body stood when they were seen.
    private double[] _ahead = [], _higher = [], _ground = [];
    private double _seenHeight, _seenTilt, _seenServer, _seenSlope, _since, _age = double.PositiveInfinity;
    private bool _runs, _carried;
    // While it stands: for how long, what it goes by, the hooves and the height of the ground under them, now and when all was at rest, and for how long that has been another.
    private double _stood, _restsAt, _restsTilted, _restsLower, _changed;
    private Hoof[] _found = [], _was = [];
    private bool _knows;

    /// <summary>What the screen shows: metres, and radians nose up.</summary>
    internal double Height { get; private set; }
    internal double Tilt { get; private set; }
    /// <summary>Whether it stands for so long that it is drawn in another way than a horse that goes.</summary>
    internal bool Settling => _stood > Settles;

    internal void Restart() => (_runs, _age, _stood, _knows) = (false, double.PositiveInfinity, 0, false);

    /// <summary>One frame. <paramref name="height"/>, <paramref name="tilt"/>: where the server has the body. <paramref name="moved"/>: metres ahead since the last frame.
    /// <paramref name="carried"/>: it jumps or falls. <paramref name="stands"/>: the server has it where it had it in the last frame.</summary>
    internal void Step(double dt, double height, double tilt, double moved, bool carried, bool stands)
    {
        if (!_runs)
        {
            (_runs, _carried) = (true, carried);
            (Height, Tilt) = (_height, _tilt) = (_server, _) = (height, tilt);
            (_rise, _tilting, _sunk, _sinking, _pace, _serverRise, _serverSlope) = (0, 0, 0, 0, 0, 0, SlopeOf(tilt));
            return;
        }
        if (dt <= 0) return;
        _pace += (moved / dt - _pace) * (1 - Math.Exp(-dt / 0.08));
        _serverRise += ((height - _server) / dt - _serverRise) * (1 - Math.Exp(-dt / 0.05));
        _since += moved;
        _age += dt;
        if (stands && !carried) _stood += dt;
        else (_stood, _knows) = (0, false);
        if (carried) Fly(dt, height, tilt);
        else Stand(dt, height, tilt, moved);
        (_server, _serverSlope, _carried) = (height, SlopeOf(tilt), carried);
        (Height, Tilt) = (_height - _sunk, _tilt);
    }

    private double SlopeOf(double tilt) => Math.Clamp(tilt / Footing.Along, -Steepest * Math.PI / 180, Steepest * Math.PI / 180);

    private void Fly(double dt, double height, double tilt)
    {
        _height = height + (_height - _server) * Math.Exp(-InAir * dt);
        Follow(ref _sunk, ref _sinking, 0, InAir, dt);
        Follow(ref _tilt, ref _tilting, tilt, Tilts, dt);
    }

    private void Stand(double dt, double height, double tilt, double moved)
    {
        if (_carried) (_height, _rise) = (_height + height - _server, Math.Clamp(_serverRise, -Lands, Lands));
        var slope = SlopeOf(tilt);
        var (ground, lowest, highest) = (height, 0d, 0d);
        var seen = _age < Forgets;
        if (seen)
        {
            var (at, rises) = Line();
            slope = Math.Clamp(Math.Atan(Math.Tan(_seenTilt) + rises), slope - Believes * Math.PI / 180, slope + Believes * Math.PI / 180);
            ground = _seenHeight + at + _since * Math.Tan(slope);
        }
        var most = Footing.LegsTake * Math.PI / 180;
        var to = slope - Math.Clamp(slope * (1 - Footing.Along), -most, most);
        if (seen)
        {
            (lowest, highest) = (double.PositiveInfinity, double.NegativeInfinity);
            for (var i = 0; i < _found.Length; i++)
            {
                // The ground under it, as a body sees it that stands where this one wants to.
                var over = _ground[i] + _seenHeight + _ahead[i] * Math.Tan(_seenTilt) - ground - _ahead[i] * Math.Tan(to);
                (lowest, highest) = (Math.Min(lowest, over), Math.Max(highest, over));
            }
        }
        var down = Math.Min(Math.Clamp(-lowest - Hangs, 0, Footing.Sinks), Math.Max(0, Footing.Folds - highest));
        if (Settling) (ground, to, down) = Rest(dt, ground, to, down);

        // It climbs with the slope of itself; only what is left is for the spring.
        var pace = Math.Abs(_pace) * WithPace;
        var climbs = _pace * Math.Tan(slope);
        _height += moved * Math.Tan(slope);
        _rise -= climbs;
        Follow(ref _height, ref _rise, ground, Rises + pace, dt);
        _rise += climbs;
        var off = _height - height;
        _height -= (off - Math.Clamp(off, -Leash, Leash)) * (1 - Math.Exp(-Pulls * dt));
        Follow(ref _sunk, ref _sinking, down, Rises, dt);
        Follow(ref _tilt, ref _tilting, to, Tilts + pace, dt);
    }

    /// <summary>What a horse that stands goes by: the middle of what its hooves have said since it began to settle, the later the more, and in the end nothing new.</summary>
    private (double Ground, double Tilt, double Down) Rest(double dt, double ground, double to, double down)
    {
        if (_stood < Settled)
        {
            var news = Math.Min(1, 3 * dt / (_stood - Settles));
            _restsAt += (ground - _restsAt) * news;
            _restsTilted += (to - _restsTilted) * news;
            _restsLower += (down - _restsLower) * news;
        }
        else if (_stood > 2 * Settled) Watch(dt);
        return (_restsAt, _restsTilted, _restsLower);
    }

    /// <summary>At rest: whether the ground is still the same.</summary>
    private void Watch(double dt)
    {
        if (_age >= Forgets) return;
        if (!_knows)
        {
            (_knows, _changed) = (true, 0);
            _found.CopyTo(_was, 0);
            return;
        }
        var other = false;
        for (var i = 0; i < _found.Length; i++)
        {
            var (now, was) = (_found[i], _was[i]);
            other |= now.Lifted < Footing.OffTheGround && Math.Abs(now.Ahead - was.Ahead) + Math.Abs(now.Aside - was.Aside) < Elsewhere && Math.Abs(now.Higher - was.Higher) > Changed;
        }
        _changed = other ? _changed + dt : 0;
        if (_changed > ForLong) (_stood, _knows) = (0, false);
    }

    /// <summary>The hooves in this frame, after the solver. <paramref name="aside"/>: radians the body is tilted across.</summary>
    internal void Feel(ReadOnlySpan<Hoof> hooves, double aside)
    {
        if (hooves.Length != _found.Length)
        {
            var feet = hooves.Length;
            (_ahead, _higher, _ground, _found, _was, _knows) = (new double[feet], new double[feet], new double[feet], new Hoof[feet], new Hoof[feet], false);
        }
        // What the slope across does is no news: there the legs take most of it, and the body stays.
        var across = Math.Tan(Math.Clamp(aside / Footing.Across, -1.2, 1.2) - aside);
        for (var i = 0; i < _found.Length; i++)
        {
            (_ahead[i], _higher[i]) = (hooves[i].Ahead, hooves[i].Higher - hooves[i].Aside * across);
            _found[i] = hooves[i] with { Higher = Height + hooves[i].Ahead * Math.Tan(Tilt) + hooves[i].Higher };
        }
        (_seenHeight, _seenTilt, _seenServer, _seenSlope, _since, _age) = (Height, Tilt, _server, _serverSlope, 0, 0);
    }

    /// <summary>The straight line through the ground under all hooves, seen from the body: its height below the body's middle, and how it rises.</summary>
    private (double At, double Rises) Line()
    {
        var further = Further * Math.Clamp((Fast - Math.Abs(_pace)) / (Fast - Slow), 0, 1);
        var (z, e, feet) = (0d, 0d, _found.Length);
        for (var i = 0; i < feet; i++)
        {
            // A leg that is stretched, or found nothing below it, says too little: there the ground is at least as low as the server has it.
            var (found, server) = (_higher[i], _seenServer + _ahead[i] * Math.Tan(_seenSlope) - _seenHeight - _ahead[i] * Math.Tan(_seenTilt));
            if ((found < -Stretched || Math.Abs(found) < 0.005) && server < found - 0.02) found = Math.Max(server, -0.6);
            if (found < -Stretched) found = Math.Max(found - further * (-Stretched - found), Math.Min(found, -Deepest));
            _ground[i] = found;
            (z, e) = (z + _ahead[i] / feet, e + found / feet);
        }
        var (up, wide) = (0d, 0d);
        for (var i = 0; i < feet; i++) (up, wide) = (up + (_ahead[i] - z) * (_ground[i] - e), wide + (_ahead[i] - z) * (_ahead[i] - z));
        var rises = wide > 0.01 ? up / wide : 0;
        return (e - rises * z, rises);
    }

    /// <summary>A spring that never swings past where it goes.</summary>
    private static void Follow(ref double at, ref double speed, double to, double soon, double dt)
    {
        var (off, fades) = (at - to, Math.Exp(-soon * dt));
        var gives = (speed + soon * off) * dt;
        (at, speed) = (to + (off + gives) * fades, (speed - soon * gives) * fades);
    }
}

/// <summary>
/// The part on a player's own game: every horse near them stands on its feet (<see cref="BodySprings"/>), frame by frame. The game puts a creature where
/// the server has it (its program render_transform), then moves its joints, the solver last, and draws it. So the body goes in right after the first, and
/// everything that goes by the drawn horse comes along: its rider, what they wear and hold, the effects. What the hooves found goes into the next frame.
/// The horse's graph is told how steep that is (its input "slope", art/anim/write_blends.py): uphill and downhill a horse goes in another way.
/// Where this can't be, the horse is drawn as the server has it, and its hooves stand on the ground all the same.
/// </summary>
internal sealed class HorseSprings(Logger log)
{
    internal const string Capability = "systems.wraps.client", Graphs = "client_update_animation_graph_2", Slots = "update_animation_graph_slots_2";
    internal const string Mark = "GenericFeetIKComponent", Drawn = "RenderTransform", Joints = "AnimationGraphSlotComponent";
    private static readonly string[] Places = ["render_transform", "render_transform_with_teleport"];
    /// <summary>The number's name in the graph: kiln-warhorse:input/slope. From -1, steep downhill, to 1.</summary>
    internal static readonly uint Slope = PlayerAnimStates.IdOf(new Guid("db718d0c-1a2c-5f95-adb5-15d662295f01"));
    /// <summary>Degrees the body is tilted along where a horse goes as on the steepest ground: that is about 25 degrees of slope.</summary>
    internal const double Steep = 20;
    private const double TriesAgain = 1;

    /// <summary>Where the game draws a creature: 32.32 fixed point, and its turn.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Stance
    {
        internal const double One = 4294967296;
        internal long X, Y, Z;
        internal Quaternion Turn;
    }

    /// <summary>The slots of a drawn creature: places in the world, seen from <see cref="X"/>, <see cref="Y"/>, <see cref="Z"/>.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Slotted
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        internal struct Slot { internal Vector3 Right, Up, Ahead, At; }

        [InlineArray(AllSlots)]
        internal struct Table { private Slot _first; }

        internal ulong Ready;
        internal long X, Y, Z;
        internal Table All;
    }

    /// <summary>The slots of the first four hooves (FootL, FootR, FootRL, FootRR) and those of their soles (Generic02 to Generic05), as blocks/bodies.json has them. For whoever has more
    /// feet it goes on from Generic06, each foot and its sole in turn.</summary>
    internal const int Feet = 4, Soles = 18, More = 22, AllSlots = 36;
    internal const int MostFeet = 4 + (AllSlots - More) / 2;
    internal static int FootSlot(int foot) => foot < 4 ? Feet + foot : More + 2 * (foot - 4);
    internal static int SoleSlot(int foot) => foot < 4 ? Soles + foot : More + 2 * (foot - 4) + 1;
    /// <summary>All of them that so many feet need, a bit for each.</summary>
    private static ulong SlotsOf(int feet)
    {
        var all = 0UL;
        for (var i = 0; i < feet; i++) all |= 1UL << FootSlot(i) | 1UL << SoleSlot(i);
        return all;
    }
    /// <summary>Frames after which the first horse's joints are written down, and after which it is said how the legs did.</summary>
    internal const int Settled = 150, Judged = 6000;
    /// <summary>Metres to a side and degrees that no leg should be off: the solver only lifts and lowers hooves.</summary>
    private const double Far = 0.3, Twisted = 60;
    /// <summary>Seconds a leg is out of place before a player is asked to report it.</summary>
    internal const int StaysWrong = 2;

    internal sealed class Body
    {
        private readonly BodySprings _springs = new();
        private ulong _slots;
        private int _feet;
        /// <summary>This screen knows which animal it is. Until then it stands as the first one does.</summary>
        internal bool Known { get; private set; }
        private AirLooks? _air;

        internal Body() => Has(Mounts.Default.Footing);

        internal void Is(Mount mount)
        {
            (Known, _air) = (true, mount.Air?.Looks);
            Has(mount.Footing);
        }

        /// <summary>Whether that state of its graph is a look of its flight; of any animal's as long as nobody knows which it is.</summary>
        internal bool FliesIn(uint state) => Known ? _air?.Shown(state) is not null : InFlight(state);

        private void Has(Footing footing) => (_springs.Footing, _feet, _slots) = (footing, footing.Feet, SlotsOf(footing.Feet));
        /// <summary>A horse stands while the server has it within so many metres of one place; a radian it turns or tilts counts as a metre.</summary>
        private const double Stands = 0.01;
        private Stance _sent, _written, _stands;
        private double _at = double.NaN;
        // What the ground had done to it when it took off: metres, a turn in its own axes, and the slope the graph was told. And how much of that is left, 1 to 0.
        private double _lifted, _sloped, _left;
        private Quaternion _leant = Quaternion.Identity;
        private bool _flew;
        internal double LastSeen = double.NaN;
        internal bool Carried;
        /// <summary>It flies: there is no ground for its hooves, and it lies in the air as the server says, on its back too.</summary>
        internal bool Flies;
        /// <summary>How soon a flight has it to itself, in 1/s.</summary>
        private const double Leaves = 8;
        /// <summary>Frames it was drawn in, and frames in which its hooves could be read.</summary>
        internal int Drawings, Felt;
        /// <summary>What the game's solver makes of the legs, for the log, once it was drawn for a while: nobody but the player sees it.</summary>
        internal volatile string? Told;
        /// <summary>The most a hoof was off, seen from above, from where the clip has it, and the most it was turned from that: metres and degrees.</summary>
        internal double Strayed, Turned;
        /// <summary>Seconds without a break in which a hoof was so far off that the leg can't look right: now, and the longest there were. And in how many frames in all.</summary>
        internal double Astray, Longest;
        internal int Wrong;
        private double _astraySince = double.NaN;
        /// <summary>The state of its graph now, and the one it was in when a hoof was farthest off.</summary>
        internal uint Shows, Worst;

        /// <summary>The place the server has it, and the one it is drawn at instead.</summary>
        internal Stance Draw(in Stance place, double now)
        {
            // The game leaves a creature alone that has nowhere to go: then this is still ours.
            var sent = Same(place, _written) ? _sent : place;
            var stand = new Lie(sent.Turn);
            var (x, y, z) = ((sent.X - _sent.X) / Stance.One, (sent.Y - _sent.Y) / Stance.One, (sent.Z - _sent.Z) / Stance.One);
            var passed = now - _at;
            if (!(passed is >= 0 and < 0.25) || Math.Abs(x) + Math.Abs(y) + Math.Abs(z) > 3) _springs.Restart();
            if (Flies) return Fly(sent, passed, now);
            _flew = false;
            var stands = Off(sent, _stands) < Stands;
            if (!stands) _stands = sent;
            _springs.Step(passed, sent.Y / Stance.One, stand.Along, x * Math.Sin(stand.Heading) + z * Math.Cos(stand.Heading), Carried, stands);
            (_sent, _at, LastSeen) = (sent, now, now);
            Drawings++;
            _written = sent;
            var (up, tilt) = (_springs.Height - sent.Y / Stance.One, _springs.Tilt);
            if (Math.Abs(up) > 1e-5) _written.Y = sent.Y + (long)(up * Stance.One);
            if (Math.Abs(tilt - stand.Along) > 1e-5) _written.Turn = stand.With(tilt);
            return _written;
        }

        /// <summary>Where the server has it, height and turn. Only what the ground had added goes away softly, in the first moments.</summary>
        private Stance Fly(in Stance sent, double passed, double now)
        {
            if (!_flew)
            {
                (_flew, _left) = (true, 1);
                (_lifted, _leant, _sloped) = double.IsNaN(_at) ? (0, Quaternion.Identity, 0)
                    : ((_written.Y - _sent.Y) / Stance.One, Quaternion.Normalize(Quaternion.Conjugate(_sent.Turn) * _written.Turn), _springs.Tilt);
            }
            _left *= passed is >= 0 and < 0.25 ? Math.Exp(-Leaves * passed) : 0;
            // Less than half a millimetre: from here on it is the server's to the last bit.
            if (_left < 1e-3) _left = 0;
            // The ground begins anew where it comes down.
            _springs.Restart();
            (_sent, _stands, _at, LastSeen) = (sent, sent, now, now);
            Drawings++;
            _written = sent;
            if (_left == 0) return _written;
            if (Math.Abs(_lifted) > 1e-5) _written.Y = sent.Y + (long)(_lifted * _left * Stance.One);
            if (!_leant.IsIdentity) _written.Turn = Quaternion.Normalize(sent.Turn * Quaternion.Slerp(Quaternion.Identity, _leant, (float)_left));
            return _written;
        }

        internal bool Settling => _springs.Settling;

        /// <summary>What the graph is told: how steep it goes, and that as calmly as the body tilts. Nothing before it was drawn.</summary>
        internal float Slope => double.IsNaN(_at) ? 0 : (float)Math.Clamp((_flew ? _sloped * _left : _springs.Tilt) * 180 / Math.PI / Steep, -1, 1);

        /// <summary>The joints of the same frame, after the solver.</summary>
        internal void Feel(in Stance drawn, in Slotted slots)
        {
            if ((slots.Ready & _slots) != _slots) return;
            var stand = new Lie(drawn.Turn);
            var (sin, cos) = Math.SinCos(stand.Heading);
            var (x, z) = ((slots.X - drawn.X) / Stance.One, (slots.Z - drawn.Z) / Stance.One);
            var (from, up) = (new Vector3((float)x, (float)((slots.Y - drawn.Y) / Stance.One), (float)z), Vector3.Transform(Vector3.UnitY, drawn.Turn));
            Span<Hoof> hooves = stackalloc Hoof[_feet];
            for (var i = 0; i < hooves.Length; i++)
            {
                var (hoof, sole) = (slots.All[FootSlot(i)].At, slots.All[SoleSlot(i)].At);
                hooves[i] = new((sole.X + x) * sin + (sole.Z + z) * cos, (sole.X + x) * cos - (sole.Z + z) * sin, hoof.Y - sole.Y, Vector3.Dot(sole + from, up));
                if (!(Math.Abs(hooves[i].Ahead) < 4 && Math.Abs(hooves[i].Aside) < 4 && Math.Abs(hooves[i].Higher) < 2)) return;
            }
            Felt++;
            _springs.Feel(hooves, stand.Across);
            Look(drawn, slots);
        }

        /// <summary>The solver moves a hoof up and down. If one is far off to a side, or turned, the leg isn't what the clip has.</summary>
        private void Look(in Stance drawn, in Slotted slots)
        {
            var (off, turned) = (0d, 0d);
            for (var i = 0; i < _feet; i++)
            {
                ref readonly var hoof = ref slots.All[FootSlot(i)];
                ref readonly var sole = ref slots.All[SoleSlot(i)];
                off = Math.Max(off, Math.Sqrt((hoof.At.X - sole.At.X) * (hoof.At.X - sole.At.X) + (hoof.At.Z - sole.At.Z) * (hoof.At.Z - sole.At.Z)));
                turned = Math.Max(turned, Between(hoof.Up, sole.Up));
            }
            if (off > Strayed) Worst = Shows;
            (Strayed, Turned) = (Math.Max(Strayed, off), Math.Max(Turned, turned));
            if (off > Far || turned > Twisted)
            {
                if (double.IsNaN(_astraySince)) _astraySince = LastSeen;
                (Astray, Wrong) = (LastSeen - _astraySince, Wrong + 1);
                Longest = Math.Max(Longest, Astray);
            }
            else (_astraySince, Astray) = (double.NaN, 0);
            if (Felt != Settled) return;
            var told = new System.Text.StringBuilder();
            var back = Quaternion.Conjugate(drawn.Turn);
            var from = new Vector3((float)((slots.X - drawn.X) / Stance.One), (float)((slots.Y - drawn.Y) / Stance.One), (float)((slots.Z - drawn.Z) / Stance.One));
            for (var i = 0; i < AllSlots; i++)
            {
                if ((slots.Ready & 1UL << i) == 0) continue;
                var (at, up) = (Vector3.Transform(slots.All[i].At + from, back), Vector3.Transform(slots.All[i].Up, back));
                told.Append(System.Globalization.CultureInfo.InvariantCulture, $"{(told.Length > 0 ? "; " : "")}{i}: {at.X:0.00} {at.Y:0.00} {at.Z:0.00} up {up.X:0.00} {up.Y:0.00} {up.Z:0.00}");
            }
            Told = told.ToString();
        }

        private static double Between(Vector3 a, Vector3 b) => a.LengthSquared() * b.LengthSquared() is var l and > 0 ? Math.Acos(Math.Clamp(Vector3.Dot(a, b) / Math.Sqrt(l), -1, 1)) * 180 / Math.PI : 0;

        /// <summary>Where the server has it, seen from where it is drawn: what stands beside it goes by that. Null before it was drawn for the first time: it is nowhere yet.</summary>
        internal AttachmentOffset? Undone()
        {
            if (double.IsNaN(_at)) return null;
            var back = Quaternion.Conjugate(_written.Turn);
            return new AttachmentOffset(Vector3.Transform(new(0, (float)((_sent.Y - _written.Y) / Stance.One), 0), back), Quaternion.Normalize(back * _sent.Turn));
        }

        private static double Off(in Stance a, in Stance b) =>
            Math.Abs((a.X - b.X) / Stance.One) + Math.Abs((a.Y - b.Y) / Stance.One) + Math.Abs((a.Z - b.Z) / Stance.One)
            + 2 * Math.Min((a.Turn - b.Turn).Length(), (a.Turn + b.Turn).Length());

        private static bool Same(in Stance a, in Stance b) => a.X == b.X && a.Y == b.Y && a.Z == b.Z && a.Turn == b.Turn;
    }

    /// <summary>A turn taken apart: where it heads, and how it is tilted along and across that, in radians.</summary>
    internal readonly struct Lie
    {
        private readonly Quaternion _heads;
        internal double Heading { get; }
        internal double Along { get; }
        internal double Across { get; }

        internal Lie(Quaternion turn)
        {
            turn = Quaternion.Normalize(turn);
            var up = Vector3.Transform(Vector3.UnitY, turn);
            _heads = Quaternion.Normalize(Quaternion.Conjugate(To(up)) * turn);
            Heading = 2 * Math.Atan2(_heads.Y, _heads.W);
            var own = Vector3.Transform(up, Quaternion.Conjugate(_heads));
            (Along, Across) = (Math.Atan2(-own.Z, own.Y), Math.Asin(Math.Clamp(-own.X, -1, 1)));
        }

        /// <summary>The same turn with another tilt along it.</summary>
        internal Quaternion With(double along)
        {
            var own = new Vector3((float)-Math.Sin(Across), (float)(Math.Cos(Across) * Math.Cos(along)), (float)(-Math.Cos(Across) * Math.Sin(along)));
            return Quaternion.Normalize(To(Vector3.Transform(own, _heads)) * _heads);
        }

        /// <summary>The shortest turn from upright.</summary>
        private static Quaternion To(Vector3 up) => Quaternion.Normalize(new(up.Z, 0, -up.X, 1 + Math.Max(up.Y, -0.99f)));
    }

    /// <summary>Which animal it is, by the model it is drawn with; null as long as nobody knows (<see cref="DrawnLooks.MountOf"/>). Any thread.</summary>
    internal Func<EntityId, Mount?>? MountOf { get; set; }

    private readonly ConcurrentDictionary<EntityId, Body> _bodies = new();
    private readonly List<ProgramWrap> _wraps = [];
    private double _triesAt;
    private volatile bool _off;
    private bool _said, _judged, _warned;

    private static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    /// <summary>The tick thread, every step.</summary>
    internal void Tick()
    {
        var now = Now;
        if (_wraps.Count < Places.Length + 2 && !_off && now >= _triesAt) Begin(now);
        foreach (var (id, body) in _bodies)
        {
            if (now - Volatile.Read(ref body.LastSeen) > 5) _bodies.TryRemove(new(id, body));
            // One that is pushed out of another animal, or stands with a leg over an edge, has a leg out of place for a moment. That mends itself.
            if (!_warned && body.Astray > StaysWrong)
            {
                _warned = true;
                log.Warn($"A horse's legs are drawn wrong on this screen: {id.Value} has had a hoof up to {body.Strayed:0.00} m away from where it belongs, and turned by up to {body.Turned:0} degrees, for more than {StaysWrong} s (look 0x{body.Worst:x8}). Please report this with this log.");
            }
            if (!_judged && body.Felt >= Judged)
            {
                _judged = true;
                log.Info($"A horse's hooves on this screen, in {body.Felt} frames: at most {body.Strayed:0.00} m aside and {body.Turned:0} degrees off (look 0x{body.Worst:x8}); a leg was out of place in {body.Wrong} of them, for {body.Longest:0.0} s at a time at most.");
            }
            if (_said || body.Drawings < 200) continue;
            _said = true;
            if (body.Felt > body.Drawings / 2) log.Info("Horses stand on their own feet on this screen.");
            else log.Warn($"Horses follow the ground softly, but without their hooves: those could be read in {body.Felt} of {body.Drawings} frames.");
            if (body.Told is { } told) log.Info($"The first horse's joints here, by slot (right, up, ahead of its middle in meters, and where their own up points; 4 to 7 the hooves, 18 to 21 where the clip has them): {told}");
        }
    }

    private void Begin(double now)
    {
        _triesAt = now + TriesAgain;
        if (!Capabilities.Is(Capability)) return;
        try
        {
            // The graphs come last: they say which horses are ours, and before that nothing happens.
            string[] programs = [.. Places, Slots, Graphs];
            while (_wraps.Count < programs.Length)
            {
                var program = programs[_wraps.Count];
                if (Systems.Wrap(program, new WrapOptions { World = WorldKind.Client }) is not { Ok: true, Wrap: { } wrap }) return;      // in the main menu there is no world yet
                _wraps.Add(wrap);
                wrap.Disabled += e => Off($"{program}, {e.Stage}: {e.Reason}");
                // These programs run for all that is drawn, thousands of things in a base: whole groups without such feet are passed over at once.
                wrap.WhenArchetype([Mark]);
                if (program == Graphs) wrap.When(_ => !_off).BeforeEach((ref EntityView e) => See(ref e));
                else if (program == Slots) wrap.When(_ => !_off && !_bodies.IsEmpty).AfterEach((ref EntityView e) => Feel(ref e));
                else wrap.When(_ => !_off && !_bodies.IsEmpty).AfterEach((ref EntityView e) => Draw(ref e));
            }
        }
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException) { Off(e.Message); }
    }

    private void Off(string why)
    {
        if (_off) return;
        _off = true;
        log.Warn($"Horses go over hills and steps less softly here: {why}");
    }

    /// <summary>Whether that is a horse of ours that this screen draws.</summary>
    internal bool Has(EntityId horse) => _bodies.ContainsKey(horse);
    internal bool HasAny => !_bodies.IsEmpty;

    /// <summary>Where the server has a horse, seen from where this screen draws it; null when that is the same.</summary>
    internal AttachmentOffset? Undone(EntityId horse) => !_off && _bodies.TryGetValue(horse, out var body) ? body.Undone() : null;

    // These run on the game's own threads, one creature at a time, in this order within a frame: Draw, See, Feel.
    private void See(ref EntityView e)
    {
        if (!e.Has(Mark) || !Mounts.HasSolver(e.Read<uint>(Mark))) return;
        if (!_bodies.TryGetValue(e.Entity, out var body)) body = _bodies.GetOrAdd(e.Entity, static _ => new Body { LastSeen = Now });
        if (!body.Known && MountOf?.Invoke(e.Entity) is { } mount) body.Is(mount);
        var state = e.Read<GraphState>(RiderLeans.Input).State;
        (body.Shows, body.Carried, body.Flies) = (state, InTheAir(state), body.FliesIn(state));
        // Unmarked: this screen's own. The server knows no such number, and what it sends is written over this again.
        e.WriteUnmarked<GraphNumbers>(RiderLeans.Input).Set(Slope, body.Slope);
    }

    private void Draw(ref EntityView e)
    {
        if (!_bodies.TryGetValue(e.Entity, out var body)) return;
        ref readonly var place = ref e.Read<Stance>(Drawn);
        if (!(Math.Abs(place.Turn.LengthSquared() - 1) < 0.01f)) return;
        var drawn = body.Draw(place, Now);
        // Unmarked: it is this screen's own, neither saved nor sent.
        if (drawn.Y != place.Y || drawn.Turn != place.Turn) e.WriteUnmarked<Stance>(Drawn) = drawn;
    }

    private void Feel(ref EntityView e)
    {
        if (_bodies.TryGetValue(e.Entity, out var body)) body.Feel(e.Read<Stance>(Drawn), e.Read<Slotted>(Joints));
    }

    /// <summary>While a horse jumps, falls or swims the solver is off (art/anim/hooves.py, AIR).</summary>
    internal static bool InTheAir(uint state) => state == HorseClips.IdOf(Legs.Hop) || state == HorseClips.IdOf(Legs.Leap) || state == HorseClips.IdOf(Legs.Fall) || HorseClips.Afloat(state);

    /// <summary>Whether that is a look of a flight, of any animal that flies, from the take-off to the touch-down.</summary>
    internal static bool InFlight(uint state) => FlightLooks.Contains(state);
    /// <summary>The states of all animals that fly, for a creature of which nobody knows which it is.</summary>
    private static readonly HashSet<uint> FlightLooks = [.. Mounts.All.SelectMany(mount => mount.Air?.Looks.Ids ?? [])];
}
