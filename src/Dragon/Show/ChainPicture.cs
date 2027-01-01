// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The numbers of one thrower's graph and of its chain's, for one picture (<see cref="HarpoonPlay"/>).</summary>
/// <param name="Aims">Where the thrower points, and <paramref name="Lies"/> where the chain goes: degrees round the upright from the way it stands, and degrees up.</param>
/// <param name="Long">Metres of chain that are out: from the place both turn about to the tail of the bolt, straight. Less than 0: the bolt lies in its rail.</param>
/// <param name="Slack">0: tight. 1: it hangs through by a quarter of its length.</param>
internal readonly record struct ChainDrawn((float Turn, float Tilt) Aims, (float Turn, float Tilt) Lies, float Long, float Slack, float Heat)
{
    /// <summary>How much of it is on the drum: 1 is all of it.</summary>
    internal float Coil { get; init; } = 1;

    /// <summary>How the chain has to lie so that its bolt ends there: it runs a hand's breadth over the line through the place it turns about.</summary>
    /// <param name="end">From that place: the point of the bolt; or, once it is in her, the place on her skin.</param>
    /// <param name="ahead">Which way the thrower stands.</param>
    /// <param name="bolt">So much of the bolt is on this side of that: <see cref="ChainNumbers.BoltLong"/>, or less by what is in her.</param>
    internal static (float Turn, float Tilt, float Long) Line(Vector3 end, float ahead, float bolt)
    {
        var far = end.Length();
        if (!(far > bolt + ChainNumbers.RestsIn)) return ChainPicture.Angles(end, ahead) is var rests ? (rests.Turn, rests.Tilt, ChainNumbers.RestsIn) : default;
        var along = MathF.Sqrt(far * far - ChainNumbers.RunsHigh * ChainNumbers.RunsHigh);
        var (turn, tilt) = ChainPicture.Angles(end, ahead);
        return (turn, Math.Clamp(tilt - MathF.Atan2(ChainNumbers.RunsHigh, along) * 180 / MathF.PI, ChainNumbers.TiltsLeast, ChainNumbers.TiltsMost), Math.Min(along - bolt, ChainNumbers.ChainLong));
    }
}

/// <summary>
/// One harpoon thrower and its chain on one player's own game: out of what the server has said last and of where this screen draws her, where both ends of the chain are in this very picture. So everybody sees it end in her, however
/// late their server is, and whoever shoots sees their bolt fly in the moment of the click. Any thread.
/// </summary>
/// <param name="onHer">Where this screen draws a place on her body in this moment: of one of <see cref="ChainHold.All"/>. Null: it doesn't draw her.</param>
internal sealed class ChainPicture(Func<EntityId, int, WorldPosition?> onHer)
{
    /// <summary>Seconds: the server says something once a second at least, and after so long without a word it is gone here; two looks so near to each other are one picture.</summary>
    internal const double Silence = 3.5, SamePicture = 0.002;
    /// <summary>So long a shot of one's own waits for the server to know of it.</summary>
    internal const double OwnWaits = 1.2;
    /// <summary>How much it hangs through behind a bolt and as it falls, and tight; so much more while she doesn't pull at it; how soon after a shot it does; and so hot it is as tight as can be, for the glow on it has no other
    /// line.</summary>
    /// <remarks>Never more than <see cref="Trails"/> while somebody may stand at it: the clips carry the links between the front roller and the drum on along the slope the chain has there, back and up. At 0.8 they stood two and a
    /// half metres high in the view of whoever had shot, small and with gaps between them (ChainLineTests).</remarks>
    private const float Trails = 0.05f, Tight = 0.015f, Eases = 0.035f, TightFrom = 0.08f;
    private const double TrailsIn = 0.16;
    /// <summary>A bolt that missed: from this second on it is drawn in, while it still falls, for the next one has to be in its place soon. The drum winds in no more of it in a second than this share of all, whatever becomes of
    /// the chain.</summary>
    private const double DrawnIn = 0.3;
    private const float Winds = 1.6f;
    /// <summary>The torn end rears up over the thrower, so long and so steep, before it strikes down along its strip.</summary>
    private const float RearsLong = 5, RearsUp = 66;

    private readonly Lock _lock = new();
    private sealed record Picture(ChainDrawn Drawn);
    /// <summary>What was drawn last, for a picture that can't wait (<see cref="Drawn"/>).</summary>
    private volatile Picture? _last;
    private HarpoonView _view;
    private double _heard = double.NegativeInfinity;
    private bool _there;
    /// <summary>How its player looked in the last picture; how they look, on their own game; and what they have shot there.</summary>
    private Vector3 _aim = Vector3.UnitZ;
    private Vector3? _own;
    private (ushort Shot, ChainBolt Bolt, double At)? _shot;
    /// <summary>The last picture, and where the chain ended in it, from the pivot.</summary>
    private double _drawn = double.NegativeInfinity;
    private ChainDrawn _was;
    private Vector3 _end = ChainBolt.InItsRail(Vector3.UnitZ);
    /// <summary>Where it was as it began to do what it does.</summary>
    private Vector3 _from = ChainBolt.InItsRail(Vector3.UnitZ);
    /// <summary>So much of the bolt is to be seen: what is in her isn't.</summary>
    private float _bolt = ChainNumbers.BoltLong;
    /// <summary>What turns the thrower, and by how much it was off that as this began.</summary>
    private Turns _by;
    private (float Turn, float Tilt) _off;
    /// <summary>How hard she pulls and how hot it is, between two words of the server.</summary>
    private float _pull, _heat;

    /// <summary>What a thrower points by.</summary>
    private enum Turns
    {
        /// <summary>It stays as it was left.</summary>
        Nothing,
        /// <summary>Folded it stands as it came.</summary>
        Home,
        Player, Her,
    }

    /// <summary>What was said last. Null: there is none.</summary>
    internal HarpoonView? Now(double now)
    {
        lock (_lock) return IsThere(now) ? _view : null;
    }

    private bool IsThere(double now) => _there && now - _heard < Silence;

    /// <summary>Seconds it does what it does, thrower and chain.</summary>
    internal (double Does, double Chain) Seconds(double now)
    {
        lock (_lock) return (_view.In + Since(now), _view.ChainIn + Since(now));
    }

    private double Since(double now) => Math.Clamp(now - _heard, 0, Silence);

    /// <summary>The server's word.</summary>
    internal void Hears(HarpoonView view, double now)
    {
        lock (_lock)
        {
            if (view.Over)
            {
                (_there, _own, _shot, _last) = (false, null, null, null);
                return;
            }
            if (!IsThere(now)) (_aim, _end, _from, _drawn, _shot, _own) = (view.Looks, ChainBolt.InItsRail(ChainBolt.Points(view.Looks)), ChainBolt.InItsRail(ChainBolt.Points(view.Looks)), double.NegativeInfinity, null, null);
            else if (view.Chained != _view.Chained || view.Shot != _view.Shot) _from = _end;
            (_view, _heard, _there) = (view, now, true);
            // It has come there. From then on its end is what the server says; until then the bolt goes on as it left here.
            if (_shot is { } shot && (short)(view.Shot - shot.Shot) >= 0 && view.Chained != ChainDoes.Flies) _shot = null;
            if (!view.Own) (_own, _shot) = (null, null);
        }
    }

    /// <summary>Another world, or none.</summary>
    internal void Forgets()
    {
        lock (_lock) (_there, _own, _shot, _last) = (false, null, null, null);
    }

    /// <summary>The way this player looks who stands at it, at every step of their game.</summary>
    internal void Looks(Vector3? looks)
    {
        lock (_lock) _own = looks;
    }

    /// <summary>They have shot. It flies here at once.</summary>
    /// <returns>The number the server will give it, and the bolt, from the place the thrower turns about.</returns>
    internal (ushort Shot, ChainBolt Bolt) Shoots(Vector3 looks, double now)
    {
        lock (_lock)
        {
            var shot = ((ushort)(_view.Shot + 1), ChainBolt.Shot(default, looks));
            _shot = (shot.Item1, shot.Item2, now);
            return shot;
        }
    }

    /// <summary>A shot of one's own is on its way that the server doesn't know of yet.</summary>
    internal bool Waits(double now)
    {
        lock (_lock) return _shot is { } shot && now - shot.At < OwnWaits;
    }

    /// <summary>The bolt that flies here, one's own from the click on: another number for each, how long it has, and the way it left. Null: none.</summary>
    internal (ushort Shot, double For, Vector3 Way)? Flies(double now)
    {
        lock (_lock)
        {
            if (!IsThere(now)) return null;
            if (_shot is { } own && now - own.At < OwnWaits) return (own.Shot, now - own.At, own.Bolt.Way);
            return _view.Chained == ChainDoes.Flies ? (_view.Shot, _view.ChainIn + Since(now), _view.Way) : null;
        }
    }

    /// <summary>Where its chain ends in this picture, from the pivot; of one that tears, where it did.</summary>
    internal Vector3 End(double now)
    {
        _ = Of(now);
        lock (_lock) return _end;
    }

    /// <summary>The place on her that its bolt sits in, where this screen draws it. Null: it sits in none, or she isn't drawn here.</summary>
    internal WorldPosition? Home(double now) => Now(now) is { Chained: >= ChainDoes.Snaps and not (ChainDoes.Whips or ChainDoes.Tears or ChainDoes.Melts or ChainDoes.Drops) } view ? onHer(view.Dragon, view.Sits) : null;

    /// <summary>The same for the game's own threads as they draw. While the round of this screen is at it (<see cref="Briefly"/>), the chain is for this one picture as it was in the last.</summary>
    internal ChainDrawn? Drawn(double now, Func<Vector3?>? eyes)
    {
        if (!Briefly.Enter(_lock)) return _last?.Drawn;
        try { return Of(now, eyes); }
        finally { _lock.Exit(); }
    }

    /// <summary>For the picture that is drawn just now. Null: there is none.</summary>
    /// <param name="eyes">How this player looks. Whoever stands here themselves turns it with every picture, and not only with every step of their game: their view hangs on them.</param>
    internal ChainDrawn? Of(double now, Func<Vector3?>? eyes = null)
    {
        lock (_lock)
        {
            if (!IsThere(now)) return null;
            if (now - _drawn < SamePicture) return _was;
            var first = !double.IsFinite(_drawn);
            var passed = first ? 0.25 : Math.Clamp(now - _drawn, 0, 0.25);
            _drawn = now;
            if (_own is not null && eyes?.Invoke() is { } looks) _own = looks;
            if (_shot is { } old && now - old.At >= OwnWaits) _shot = null;
            Aims(passed);
            var on = first ? 1 : (float)(1 - Math.Exp(-passed / ChainNumbers.FollowsIn));
            (_pull, _heat) = (float.Lerp(_pull, _view.Pull, on), _view.Heat is 0 or 1 ? _view.Heat : float.Lerp(_heat, _view.Heat, on));
            var (does, seconds) = _shot is null ? (_view.Chained, _view.ChainIn + Since(now)) : (ChainDoes.Flies, now - _shot.Value.At);
            // On its drum again it lies as any other: the way the thrower points.
            if (does == ChainDoes.Falls && seconds >= HarpoonPlay.HomeIn) does = ChainDoes.None;
            var (end, slack) = End(does, seconds);
            _end = end;
            var ahead = _view.Ahead;
            var along = does is ChainDoes.Snaps or ChainDoes.Holds or ChainDoes.Taut or ChainDoes.Pulls or ChainDoes.Binds or ChainDoes.Glows;
            var aims = Points(does, along, end, first, passed);
            // As it comes apart or falls out of her it is as long as it was.
            if (along) _bolt = ChainNumbers.BoltLong - ChainNumbers.BoltIn;
            else if (does is not (ChainDoes.Tears or ChainDoes.Melts or ChainDoes.Drops)) _bolt = ChainNumbers.BoltLong;
            var lies = ChainDrawn.Line(end, ahead, _bolt);
            var out_ = does == ChainDoes.None ? ChainNumbers.RestsIn : lies.Long;
            // What has torn off isn't wound in on a broken one; and a whole one winds up a new chain, turn by turn.
            var coil = Math.Clamp(1 - out_ / ChainNumbers.ChainLong, 0, 1);
            if (!first) coil = MathF.Min(coil, _was.Coil + (_view.Does is ThrowerDoes.Breaks or ThrowerDoes.Broken ? 0 : (float)passed * Winds));
            _was = new(aims, does == ChainDoes.None ? aims : (lies.Turn, lies.Tilt), out_, Math.Clamp(slack, 0, 1), _heat) { Coil = coil };
            _last = new(_was);
            return _was;
        }
    }

    /// <summary>Which way the thrower points: along its chain while that holds her, else as whoever stands at it looks. It never jumps from the one to the other.</summary>
    private (float Turn, float Tilt) Points(ChainDoes does, bool along, Vector3 end, bool first, double passed)
    {
        var by = along ? Turns.Her : does == ChainDoes.Flies || _view.Taken ? Turns.Player : _view.Does is ThrowerDoes.Sleeps or ThrowerDoes.Wakes or ThrowerDoes.Folds ? Turns.Home : Turns.Nothing;
        var aims = by switch
        {
            Turns.Her => Angles(end, _view.Ahead),
            Turns.Home => default,
            Turns.Nothing when !first => _was.Aims,
            _ => Angles(does == ChainDoes.Flies ? _shot?.Bolt.Way ?? _view.Way : ChainBolt.Points(_aim), _view.Ahead),
        };
        if (first) _off = default;
        else if (by != _by) _off = (Round(_was.Aims.Turn - aims.Turn), _was.Aims.Tilt - aims.Tilt);
        _by = by;
        if (first) return aims;
        if (by == Turns.Her) return Turned(_was.Aims, aims, (float)passed * ChainNumbers.TurnsToHer);
        var still = (float)Math.Exp(-passed / ChainNumbers.SwingsIn);
        _off = (_off.Turn * still, _off.Tilt * still);
        return (Round(aims.Turn + _off.Turn), aims.Tilt + _off.Tilt);
    }

    /// <summary>Where whoever stands at it is, in the thrower's own axes, and how they are turned.</summary>
    internal (Vector3 At, Quaternion Turn)? Stands(double now, Func<Vector3?>? eyes = null) => Drawn(now, eyes) is { } drawn ? Stands(drawn.Aims.Turn) : null;
    internal static (Vector3 At, Quaternion Turn) Stands(float turn) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn * MathF.PI / 180) is var round ? (Vector3.Transform(ChainNumbers.Stands, round), round) : default;

    private void Aims(double passed)
    {
        if (_own is { } own) _aim = own;
        else
        {
            // What the server says comes ten times a second: between them it goes on.
            _aim = Follows(_aim, _view.Looks, (float)(1 - Math.Exp(-passed / ChainNumbers.FollowsIn)));
        }
    }

    /// <summary>From one look to another round the upright and up by themselves, as a neck does: straight through the middle a wide turn would go over the top.</summary>
    private static Vector3 Follows(Vector3 from, Vector3 to, float share)
    {
        static (float Round, float Up) Of(Vector3 way) => (MathF.Atan2(way.X, way.Z), MathF.Asin(Math.Clamp(way.Y, -1, 1)));
        var ((round, up), (roundTo, upTo)) = (Of(from), Of(to));
        round += share * Round((roundTo - round) * 180 / MathF.PI) * MathF.PI / 180;
        var ((sin, cos), (high, along)) = (MathF.SinCos(round), MathF.SinCos(float.Lerp(up, upTo, share)));
        return new(sin * along, high, cos * along);
    }

    private (Vector3 End, float Slack) End(ChainDoes does, double t)
    {
        switch (does)
        {
            case ChainDoes.Flies:
                var bolt = _shot?.Bolt ?? new ChainBolt(ChainBolt.InItsRail(_view.Way), _view.Way);
                bolt.Ends(default, 0, ref t);
                var flies = bolt.At(t);
                return (flies, Hangs(flies, Ground, Trails * Smooth(t / TrailsIn)));
            case ChainDoes.Falls:
            {
                var lies = _view.Ended with { Y = Math.Min(_view.Under, _view.Ended.Y) };
                var down = (float)Math.Clamp(t / HarpoonPlay.FallsFor, 0, 1);
                var end = Vector3.Lerp(_view.Ended, lies, down * down);
                if (t > DrawnIn) end = Home(end, (t - DrawnIn) / (HarpoonPlay.HomeIn - DrawnIn));
                return (end, Hangs(end, lies.Y, Trails));
            }
            case ChainDoes.Tears or ChainDoes.Melts:
                // Its clip throws the pieces from where each link was, and lets them fall: the line itself stays.
                return (_from, 0);
            case ChainDoes.Drops:
            {
                var down = (float)Math.Clamp(t / HarpoonPlay.FallsFor, 0, 1);
                var end = Vector3.Lerp(_from, _from with { Y = Math.Min(_from.Y, Ground) }, down * down);
                if (t > HarpoonPlay.FallsFor) end = Home(end, (t - HarpoonPlay.FallsFor) / (HarpoonPlay.DropsFor - HarpoonPlay.FallsFor));
                return (end, Hangs(end, Ground, Trails * down));
            }
            case ChainDoes.Whips:
                return Whips(t);
            case ChainDoes.None:
                return (ChainBolt.InItsRail(ChainBolt.Points(_aim)), 0);
            default:
                // In her. Where this screen doesn't draw her it goes where it went.
                var her = onHer(_view.Dragon, _view.Sits) is { } at ? new Vector3((float)(at.X - _view.Pivot.X), (float)(at.Y - _view.Pivot.Y), (float)(at.Z - _view.Pivot.Z)) : _end;
                if (does == ChainDoes.Snaps) return (Vector3.Lerp(_from, her, Smooth(t / 0.08)), Hangs(her, Ground, float.Lerp(Trails, Tight, (float)Math.Min(1, t / ChainNumbers.Snaps))));
                var (gives, cold) = (1 - _pull, 1 - Smooth(_heat / TightFrom));
                return (her, cold * (does is ChainDoes.Binds or ChainDoes.Glows ? Hangs(her, Ground, Tight + Eases * gives) : does == ChainDoes.Holds ? Tight + Eases * gives : Tight));
        }
    }

    /// <summary>Over the ground, back to its drum.</summary>
    private static Vector3 Home(Vector3 end, double share) => 1 - Smooth(share) is var left ? end with { X = end.X * left, Z = end.Z * left, Y = end.Y * MathF.Min(1, 2 * left) } : end;

    /// <summary>The ground at the thrower, from the pivot.</summary>
    private const float Ground = -ChainNumbers.PivotHigh;

    /// <summary>Torn off: its end stands up and trembles, over the strip it will strike, and then it strikes, from the thrower on.</summary>
    private (Vector3 End, float Slack) Whips(double t)
    {
        var strip = Vector3.Normalize(_view.Strip with { Y = 0 });
        if (t < ChainNumbers.WhipSign)
        {
            var (rises, shakes) = (Smooth(t / 0.45), 2.5f * MathF.Sin((float)t * 47) * (float)Math.Clamp(t / 0.3, 0, 1));
            return (Vector3.Lerp(_from, Along(strip, RearsUp + shakes) * RearsLong, rises), 0.2f * (1 - rises) + 0.06f);
        }
        var goes = (float)Math.Clamp((t - ChainNumbers.WhipSign) / ChainNumbers.WhipGoes, 0, 1);
        var end = strip * ChainNumbers.WhipLong + Vector3.UnitY * Ground;
        var lies = MathF.Asin(end.Y / end.Length()) * 180 / MathF.PI;
        return (Along(strip, float.Lerp(RearsUp, lies, MathF.Min(1, goes * goes * 1.6f))) * float.Lerp(RearsLong, end.Length(), goes), Hangs(end, Ground, 0.3f * goes));
    }

    private static Vector3 Along(Vector3 level, float up) => level * MathF.Cos(up * MathF.PI / 180) + Vector3.UnitY * MathF.Sin(up * MathF.PI / 180);

    /// <summary>It hangs through so much, but never into the ground.</summary>
    private static float Hangs(Vector3 end, float ground, float slack)
    {
        // The most is that share of its length. In the middle the two ends are half as high over the ground there.
        var middle = (end.Y - Ground - ground) / 2;
        return Math.Clamp(MathF.Min(slack, MathF.Max(middle, 0.05f) / (ChainNumbers.HangsMost * MathF.Max(end.Length(), 1))), 0, 1);
    }

    private static float Smooth(double x) => (float)(Math.Clamp(x, 0, 1) is var c ? c * c * (3 - 2 * c) : 0);

    /// <summary>A way as the two angles of the graph.</summary>
    internal static (float Turn, float Tilt) Angles(Vector3 way, float ahead)
    {
        var far = way.Length();
        if (!(far > 1e-3f)) return default;
        var turn = way.X * way.X + way.Z * way.Z < 1e-6f ? 0 : (MathF.Atan2(way.X, way.Z) - ahead) * 180 / MathF.PI;
        return (Round(turn), Math.Clamp(MathF.Asin(Math.Clamp(way.Y / far, -1, 1)) * 180 / MathF.PI, ChainNumbers.TiltsLeast, ChainNumbers.TiltsMost));
    }

    /// <summary>Into -180 to 180.</summary>
    internal static float Round(float degrees) => degrees - 360 * MathF.Round(degrees / 360);

    private static (float, float) Turned((float Turn, float Tilt) from, (float Turn, float Tilt) to, float most) =>
        (Round(from.Turn + Math.Clamp(Round(to.Turn - from.Turn), -most, most)), from.Tilt + Math.Clamp(to.Tilt - from.Tilt, -most, most));

    // ------------------------------------------------------------------------------------------------- where it would hold

    /// <summary>Where a bolt would hold her that was shot now, if she goes on as she goes: one of <see cref="ChainHold.All"/>; or -1. The same look at it as the server's (HuntMind.Chains.cs).</summary>
    /// <param name="looks">The way of the view.</param>
    /// <param name="her">The point she turns about, from the pivot, how she is turned and how fast she goes.</param>
    internal static int Would(Vector3 looks, Vector3 her, Quaternion turn, Vector3 goes) => Meets(ChainBolt.Shot(default, looks), her, turn, goes)?.Sits ?? -1;

    /// <summary>The same for a bolt that is shot like this: and how far from the pivot it is there. Null: it goes past her.</summary>
    internal static (int Sits, float Far)? Meets(ChainBolt bolt, Vector3 her, Quaternion turn, Vector3 goes)
    {
        if (her.LengthSquared() > (ChainNumbers.BoltFar + 16) * (ChainNumbers.BoltFar + 16)) return null;
        var back = Quaternion.Inverse(turn);
        var before = Vector3.Transform(bolt.At(0) - her, back);
        var (sits, far, least) = (-1, 0f, ChainNumbers.HoldsWithin);
        for (var t = 0.02; ; t += 0.02)
        {
            var ends = bolt.Ends(default, t - 0.02, ref t);
            var at = bolt.At(t);
            var now = Vector3.Transform(at - (her + goes * (float)t), back);
            var nearer = false;
            for (var i = 1; i <= 3; i++)
                if (Vector3.Lerp(before, now, i / 3f) is var place && ChainHold.Off(place) is var off && off <= least && ChainHold.Nearest(place) is var hold && ChainHold.Reaches(hold, her + goes * (float)t, turn))
                    (sits, far, least, nearer) = (hold, at.Length(), off, true);
            if (sits >= 0 && !nearer || ends) return sits < 0 ? null : (sits, far);
            before = now;
        }
    }
}
