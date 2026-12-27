// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>The server to everybody near a dragon that somebody finishes: how far the scene is (<see cref="FinishScene"/>). Said again and again, so that whoever comes late is in the right second of it, and once when it is over.</summary>
/// <param name="Body">Her.</param>
/// <param name="Size">Hers, 1 as she is made.</param>
/// <param name="Feet">Where her root is, and <paramref name="Nose"/> which way it points, in radians from +z on by way of +x (as in <see cref="DragonFeltWord"/>).</param>
/// <param name="At">Seconds since both clips began; below 0: they will in so many.</param>
/// <param name="Yours">It is this player who does it.</param>
/// <param name="Less">This server shows less of all effects.</param>
/// <param name="Over">It has ended, at its end or before.</param>
/// <param name="Uneven">How much higher the ground is where they stand than she lies, in metres (<see cref="FinishWay.Uneven"/>); below 0: lower.</param>
/// <param name="Right">She leans with the ground: the end of a metre that stands straight up on her is so far to her right, and <paramref name="Ahead"/> so far ahead.</param>
/// <param name="Player">Whose hand carries the spear, also on a spectator's screen.</param>
/// <param name="Spear">The body in her neck, as soon as it has been made.</param>
internal readonly record struct FinishView(EntityId Body, float Size, WorldPosition Feet, float Nose, float At, bool Yours, bool Less = false, bool Over = false, float Uneven = 0, float Right = 0, float Ahead = 0, EntityId Player = default, EntityId Spear = default) : INetMessage<FinishView>
{
    /// <summary>Whether a server can have meant it.</summary>
    internal bool Sound => !Body.IsNone && Size is > 0.05f and < 20 && At is > -60 and < 60 && float.IsFinite(Nose) && Uneven is > -5 and < 5 && Right is > -0.7f and < 0.7f && Ahead is > -0.7f and < 0.7f;

    public void Encode(NetWriter w) => w.Entity(Body).Single(Size).Position(Feet).Single(Nose).Single(At).Bool(Yours).Bool(Less).Bool(Over).Single(Uneven).Single(Right).Single(Ahead).Entity(Player).Entity(Spear);
    public static FinishView Decode(ref NetReader r) => new(r.Entity(), r.Single(), r.Position3(), r.Single(), r.Single(), r.Bool(), r.Bool(), r.Bool(), r.Single(), r.Single(), r.Single(), r.Entity(), r.Entity());

    /// <summary>That as a turn, in the axes of her heading.</summary>
    internal Quaternion Leans => new Vector3(Ahead, 0, -Right) is var axis && axis.Length() is > 0.002f and var much ? Quaternion.CreateFromAxisAngle(axis / much, MathF.Asin(much)) : Quaternion.Identity;
    /// <summary>The same view of one that lies there with this turn.</summary>
    internal FinishView Lies(Quaternion turn) => Vector3.Transform(Vector3.Transform(Vector3.UnitY, turn), Quaternion.CreateFromAxisAngle(Vector3.UnitY, -Nose)) is var up ? this with { Right = up.X, Ahead = up.Z } : this;
}

/// <summary>From their game to the server: they have held interact for long enough and want no more of it.</summary>
internal readonly record struct FinishWord : INetMessage<FinishWord>
{
    public void Encode(NetWriter w) => w.Byte(1);
    public static FinishWord Decode(ref NetReader r)
    {
        _ = r.Byte();
        return default;
    }
}

/// <summary>
/// The scene in which somebody finishes a dragon, on every screen near her. All of them have the same clock, that of the server's words, and by it what is seen of her (<see cref="FinishSeen"/>). Whoever does it has a film shot with
/// black bars as well (<see cref="FinishShots"/>), by the setting that every film shot goes by. Whoever wants none, or whose game can't, sees the same clips through their own view.
/// Everything here ends with the server's word, at the end of the scene, and when no word comes any more: nobody stays in a picture that isn't theirs.
/// </summary>
/// <param name="ground">How high the ground lies under a place, for this game; null: it doesn't know.</param>
/// <param name="skips">They want no more of it.</param>
internal sealed class FinishShow(IDiveScreen screen, IFeltScreen felt, Func<WorldPosition, double?> ground, Action skips, Action<string>? log = null)
{
    /// <summary>Seconds: it is over here when nothing has been heard for so long; so long the game may take to show the first picture; and by so much the shot would be longer than the scene, if nobody ended it.</summary>
    internal const double Silence = 2, Answers = 0.5, Spare = 0.3;
    /// <summary>At its end the view goes back to their own in so many seconds: it stands behind them by then. Whenever it ends before, with a cut.</summary>
    internal const double GivesBack = 0.6;
    /// <summary>The server's clock counts as another one when it is off by so much; less is only the line.</summary>
    internal const double Off = 0.35;
    private const double BarsAgain = 1;

    /// <summary>One dragon that somebody finishes.</summary>
    private sealed class Scene(FinishView first, double now)
    {
        internal readonly EntityId Body = first.Body;
        internal readonly float Size = first.Size;
        internal readonly bool Yours = first.Yours, Less = first.Less;
        /// <summary>The second here in which the clips begin, and when the server last said anything.</summary>
        internal double Zero = now - first.At, Last = now;
        /// <summary>They have begun, says the server; the blow has fallen here; and nothing more is heard of it.</summary>
        internal bool Acts, Struck, Gone;
        internal FinishSeen? Seen;
        internal readonly SpearSeen Spear = new(first.Player);

        internal void Hears(FinishView view, double now)
        {
            var zero = now - view.At;
            // Until the clips begin nobody knows it for sure. The word that they have counts, and after it only one that says something else altogether.
            if (!Acts || Math.Abs(zero - Zero) > Off) Zero = zero;
            Acts |= view.At >= 0;
            Spear.Body = view.Spear;
            Last = now;
        }
    }

    private readonly ConcurrentQueue<FinishView> _heard = new();
    private readonly List<Scene> _all = [];
    private readonly FinishFelt _felt = new(screen);
    /// <summary>The one that this player does.</summary>
    private Scene? _own;
    private IReadOnlyList<RideView> _views = [];
    private bool _films, _feels;
    private int _next;
    private double _began, _bars, _since = double.NaN;
    private bool _free, _skipped;

    /// <summary>Any thread.</summary>
    internal void Hear(FinishView view) => _heard.Enqueue(view);
    /// <summary>Any thread: they leave this world.</summary>
    internal void Leaves() => _heard.Clear();
    internal bool Any => _all.Count > 0 || !_heard.IsEmpty;
    /// <summary>Their picture is the film's now.</summary>
    internal bool Films => _films;

    /// <summary>The game's main thread, at every step of the world on this screen.</summary>
    /// <param name="holds">Interact is down.</param>
    /// <param name="feels">How much of it they want to feel, 0 to 1.</param>
    internal void Step(double now, bool holds, double feels)
    {
        while (_heard.TryDequeue(out var view)) Take(view, now);
        for (var i = _all.Count - 1; i >= 0; i--)
            if (!Goes(_all[i], now)) _all.RemoveAt(i);
        if (_own is not { } own) return;
        var t = now - own.Zero;
        if (t >= FinishTimes.Ends)
        {
            LetsGo();
            return;
        }
        Skips(now, holds);
        if (_feels) _felt.Step(now, feels);
        else if (own.Acts && t >= 0)
        {
            _feels = true;
            _felt.Begins(own.Body, own.Size, t, now);
        }
        if (_films) Shoots(own, now, t);
        // At night there is a weak light in the film, and in nobody's own view.
        if (own.Seen is { } seen) seen.Filmed = _films;
    }

    private void Take(FinishView view, double now)
    {
        if (!view.Sound) return;
        // One that nothing was heard of for a while, and whose blow has fallen, is still burning out: it is the same one, by the same clock.
        var scene = _all.Find(s => s.Body == view.Body && !s.Gone) ?? (view.Over ? null : _all.Find(s => s.Body == view.Body && s.Struck && Math.Abs(now - view.At - s.Zero) <= Off));
        if (view.Over)
        {
            if (scene is not null) Ends(scene);
            return;
        }
        if (scene is null) _all.Add(scene = new(view, now) { Gone = true });
        if (scene.Gone)
        {
            scene.Gone = false;
            if (view.Yours) Begins(scene, view, now);
        }
        scene.Hears(view, now);
    }

    private void Begins(Scene scene, FinishView view, double now)
    {
        LetsGo();
        _views = screen.Shots == CinemaShots.None ? [] : FinishShots.For(view.Feet, view.Nose, view.Size, ground, felt.Flying(view.Body, Slot.Head)?.At, view.Uneven, view.Leans) ?? [];
        (_own, _films, _feels, _next, _began, _bars) = (scene, _views.Count > 0, false, 0, now, double.MinValue);
        // They have only just taken the prompt with the same key: it has to come up first.
        (_since, _free, _skipped) = (double.NaN, false, false);
        screen.OffersSkip(true);
    }

    /// <summary>What everybody sees of it.</summary>
    /// <returns>False: nothing of it is left.</returns>
    private bool Goes(Scene scene, double now)
    {
        if (now - scene.Last > Silence) Ends(scene);
        var t = now - scene.Zero;
        if (log is not null) scene.Spear.Look(t, scene.Gone, log);
        if (!scene.Gone && scene.Acts && t >= 0)
        {
            scene.Seen ??= new(felt, scene.Body, scene.Size, scene.Less, t, now);
            if (!scene.Struck && t >= FinishTimes.Blow)
            {
                scene.Struck = true;
                scene.Seen.Struck();
            }
        }
        return scene.Seen?.Step(now) == true || !scene.Gone;
    }

    /// <summary>The server says so, or says nothing any more. After the blow what is seen of it goes on to its own end.</summary>
    private void Ends(Scene scene)
    {
        if (scene.Gone) return;
        scene.Gone = true;
        if (_own == scene) LetsGo();
        if (!scene.Struck) scene.Seen?.CallsOff();
    }

    private void Shoots(Scene own, double now, double t)
    {
        // Only the latest view that is due: after a slow step those before it are over.
        var due = -1;
        while (_next < _views.Count && t >= _views[_next].At) due = _next++;
        if (due >= 0)
        {
            var view = _views[due];
            var left = Math.Clamp(view.Blend - (t - view.At), 0, view.Blend);
            // Nothing keeps it out of the ground but its places themselves: FinishShots.For.
            screen.Film(new CameraOverride(Profile: DragonShots.Profile(view.Of(own.Size), own.Body, EntityId.None), Lens: new CameraLens(view.Opens),
                Duration: Time(FinishTimes.Ends + Spare - t), Blend: new CameraBlend(Time(left), Time(_next == _views.Count ? GivesBack : 0)), InputPolicy: CameraInputPolicy.VisualOnly));
        }
        // Something else has the camera, or the game can't: the scene goes on, and they see it through their own view.
        else if (!screen.Films && now - _began > Answers)
        {
            Cuts();
            return;
        }
        if (now < _bars) return;
        // They are there for some seconds only, and said again as long as the film runs.
        _bars = now + BarsAgain;
        screen.Bars(true);
    }

    private void Skips(double now, bool holds)
    {
        _free |= !holds;
        if (!holds || !_free) _since = double.NaN;
        else if (double.IsNaN(_since)) _since = now;
        else if (!_skipped && now - _since >= FinishTimes.SkipHeld)
        {
            _skipped = true;
            screen.OffersSkip(false);
            skips();
        }
    }

    /// <summary>Their own view, now: from one picture to the next.</summary>
    private void Cuts()
    {
        if (!_films) return;
        _films = false;
        try { screen.FilmEnds(); }
        finally { screen.Bars(false); }
    }

    /// <summary>Everything is the player's own again.</summary>
    private void LetsGo()
    {
        if (_own is not { } own) return;
        _own = null;
        if (own.Seen is { } seen) seen.Filmed = false;
        try { Cuts(); }
        finally
        {
            try { if (_feels) _felt.End(); }
            finally
            {
                _feels = false;
                screen.OffersSkip(false);
            }
        }
    }

    /// <summary>All of it, at once: they have left, or something has gone wrong.</summary>
    internal void End()
    {
        try { LetsGo(); }
        finally
        {
            foreach (var scene in _all) scene.Seen?.Stops();
            _all.Clear();
        }
    }

    private static TimeSpan Time(double seconds) => TimeSpan.FromMilliseconds(Math.Round(1000 * seconds));
}
