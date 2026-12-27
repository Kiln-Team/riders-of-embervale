// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="DiveShow"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface IDiveScreen
{
    /// <summary>Where this game's own player is; null if there is none.</summary>
    WorldPosition? Here();
    /// <summary>What they want of film shots; None too where the camera is to be left alone near a dragon.</summary>
    CinemaShots Shots { get; }
    /// <summary>Bright flashes are all right for them.</summary>
    bool Flashes { get; }
    /// <summary>Why they need their own view now: they ride, glide, fall, climb, swim, are down or have a window open. Null: they don't.</summary>
    string? NeedsOwnView();
    /// <summary>How often they have pressed jump or dodge.</summary>
    int Presses { get; }
    /// <summary>Their picture is this from now on.</summary>
    void Film(CameraOverride view);
    /// <summary>And their own again, at once.</summary>
    void FilmEnds();
    /// <summary>It is on their screen, or on its way there. False: this game can't, or something else has the camera.</summary>
    bool Films { get; }
    /// <summary>The film is knocked once, in the axes of its picture, or their own view where there is no film: so many metres, in so many seconds there and back again.</summary>
    void Kicks(double now, Vector3 metres, double rises, double falls) { }
    /// <summary>The black bars are there, and the game's own display isn't.</summary>
    void Bars(bool there);
    /// <summary>A line says how to skip what runs.</summary>
    void OffersSkip(bool there) { }
    /// <summary>The picture as it was drawn last; null: nobody can tell.</summary>
    ChargeShot.Own? Own() => null;
    /// <summary>How high the ground lies near a place; null: nobody knows.</summary>
    double? Ground(WorldPosition at) => null;
    /// <summary>Where a body is drawn now, and how it is turned; null: it isn't.</summary>
    (WorldPosition At, Quaternion Turn)? Drawn(EntityId body) => null;
    /// <summary>The game has confirmed that it no longer draws her. Waiting for a first reading doesn't count.</summary>
    bool Missing(EntityId body) => false;
    /// <summary>Ask for the slots a frame ahead.</summary>
    void Watch(IReadOnlyList<EntityId> players) { }
    /// <summary>Where the feet of the players are drawn, of this one and of those; and which are this one's.</summary>
    IReadOnlyList<(WorldPosition Feet, bool Own)> Stand(IReadOnlyList<EntityId> players) => [];
    ScreenHandle Screen(ScreenEffect effect);
    void Stop(ScreenHandle effect, bool atOnce);
    void Hear(string cue, double volume);
    void Says(string line);
}

/// <summary>
/// The last act of her fight, on one player's screen (out/dragon/rage/RAGE.md). As she winds herself up it grows darker with each pull; then one film shot takes them from their own view down before her, up with her as she springs, through the
/// clouds, and to where she hangs and tips over (<see cref="ChargeShot"/>); and six seconds before she strikes their own view is back. The blow is that of Orbital Strike of our mod More Spells (its src/Impacts/OrbitalShow.cs): a blink of black,
/// the flash, and then the wall of dust, which shakes the view and throws the lens open when it gets to where they stand.
/// Nothing of the fight hangs on it: the server's times are the same for all, and nothing of hers hurts anybody from the first picture until half a second after the last (<see cref="HuntMind.SparesTill"/>). Whoever has no shot, for
/// whatever reason, sees the same from the ground.
/// </summary>
internal sealed class DiveShow(IDiveScreen screen)
{
    // ------------------------------------------------------------------------------------------------------- the shot
    /// <summary>Nobody farther than this from the middle of the clearing has it.</summary>
    internal const double Far = 80;
    /// <summary>Whoever is in the middle of a jump as it begins gets it so many seconds later at the most; and what takes them out of it has to last so long: a step down isn't a fall.</summary>
    internal const double Waits = 0.5, Lasts = 0.3;
    /// <summary>So many seconds the game may take to show it.</summary>
    private const double Answers = 0.4;
    /// <summary>Longer than the shot, if nobody ends it: then the game does.</summary>
    private const double Spare = 0.3;
    /// <summary>It is looked again so often whether somebody has come near the eye; how much nearer than they may they have to be; and so long it takes to its new course. Later than this it is torn up with her, and keeps to its course.</summary>
    private const double LooksAgain = 0.2, Swerves = 0.35, Keeps = 10.4;
    private const float Nears = 0.5f;
    /// <summary>Her body is drawn a little later than the server says it. How much is measured between these seconds, against where she stood before; then the eye goes by what is seen. More than so much it isn't.</summary>
    private const double StandsFrom = 12.4, StandsTo = 12.05, RisesFrom = 11.65, RisesTo = 11.4, LateMost = 0.4;

    // ------------------------------------------------------------------------------------------------------- the colours of it
    /// <summary>The three pulls with which she winds herself up: seconds before the blow, how long each takes, and how much of the dark comes with it. It is gone as she springs.</summary>
    private static readonly (double Left, double In, float Much)[] s_pulls = [(17, 0.6, 0.35f), (15.5, 0.5, 0.30f), (14, 0.6, 0.35f)];
    private const double Light = RageCourse.Springs + 0.02, ClearsIn = 0.08;
    /// <summary>The clouds she shoots through: so long before they fill the picture they come, and as long they go.</summary>
    private const double CloudsIn = 0.22, CloudsHold = 0.06;

    // ------------------------------------------------------------------------------------------------------- the blow
    /// <summary>In full up to so many metres away, and none of it from there on.</summary>
    internal const double Near = 25, None = 85;
    /// <summary>Black closes so many seconds before she strikes and opens again so long after it; and it waits for the blow no longer than this. Farther away than so much of it there is none.</summary>
    internal const double BlackBefore = 0.09, BlackAfter = 0.13, BlackHolds = 0.4, BlackLeast = 0.35;
    /// <summary>Without flashes it closes slower.</summary>
    internal const double DarkBefore = 0.3;
    /// <summary>The wall of dust (<see cref="DiveSeen.FrontAt"/>) throws the lens open by so many degrees, quickly, and it closes slowly.</summary>
    internal const double FrontOpens = 13, OpensIn = 0.05, ClosesIn = 1.45;

    /// <summary>How much of the blow gets to somebody so far away.</summary>
    internal static double Share(double metres) => double.IsFinite(metres) ? 1 - DragonFlight.Soft((float)Math.Clamp((metres - Near) / (None - Near), 0, 1)) : 0;

    private readonly ConcurrentQueue<DragonFeltWord> _heard = new();
    private readonly ConcurrentQueue<DragonFeltWord> _ridden = new();
    private readonly List<DiveShow> _blows = [];

    // Each impact gets its own flash, sound and dust front. No charge, black screen or camera cut.
    internal void Ridden(DragonFeltWord word)
    {
        if (word is { Sound: true, What: DragonDoes.Bomb, Phase: DragonPhase.Now }) _ridden.Enqueue(word);
    }
    private readonly List<(double At, Action Does)> _due = [];
    /// <summary>When she strikes; and whose body, how large, where she charges herself up and how she looks there, how she will look at the top, and who is near.</summary>
    private double _blow = double.NaN;
    private EntityId _body;
    private float _size = 1, _yaw, _ends;
    private WorldPosition _place;
    private DragonFeltWord? _sky;
    private WorldPosition Middle => _sky is { } sky && sky.Body == _body ? sky.At : _place;
    private IReadOnlyList<EntityId> _players = [];
    private ChargeShot.Course? _course;
    private ChargeShot.Round _round;
    /// <summary>The shot is still to come; it runs.</summary>
    private bool _waits, _runs, _less, _sprang, _signed, _struck, _watched;
    private double _said, _bars;
    private int _next, _pulls, _presses;
    private double _needs = double.NaN, _began, _looked, _front = double.NaN;
    /// <summary>How high she was drawn before she sprang, how late she is drawn since, and what that is taken from.</summary>
    private double? _stood, _late;
    private readonly List<double> _lates = [];
    private double _opens;
    private ScreenHandle _black, _clouds;
    private readonly List<ScreenHandle> _darks = [];

    /// <summary>Any thread.</summary>
    internal void Hear(DragonFeltWord word)
    {
        if (word.What is DragonDoes.Charges or DragonDoes.Tops or DragonDoes.Bomb or DragonDoes.RedSky or DragonDoes.Dazed or DragonDoes.Dies or DragonDoes.Cools or DragonDoes.Crashes && word.Sound) _heard.Enqueue(word);
    }

    /// <summary>Any thread: they leave this world. What was said here isn't true in the next one; the rest ends with <see cref="End"/>.</summary>
    internal void Leaves() { _heard.Clear(); _ridden.Clear(); }

    internal bool Any => !_ridden.IsEmpty || _blows.Count > 0 || !_heard.IsEmpty || _due.Count > 0 || _waits || _runs || _pulls < s_pulls.Length && !double.IsNaN(_blow) || !double.IsNaN(_front);
    /// <summary>Their picture is the film's now.</summary>
    internal bool Runs => _runs;

    /// <summary>So many degrees wider than their own the picture is now.</summary>
    internal double Wider(double now)
    {
        var wide = OwnWidth(now);
        foreach (var blow in _blows) wide = Math.Max(wide, blow.OwnWidth(now));
        return wide;
    }

    private double OwnWidth(double now)
    {
        if (double.IsNaN(_front) || now < _front) return 0;
        var since = now - _front;
        return _opens * (since < OpensIn ? since / OpensIn : 1 - DragonFlight.Soft((float)Math.Clamp((since - OpensIn) / ClosesIn, 0, 1)));
    }

    /// <summary>The game's main thread, at every step of the world on this screen.</summary>
    /// <param name="feels">How much of what goes through their view they want to feel, 0 to 1.</param>
    internal void Step(double now, double feels)
    {
        while (_ridden.TryDequeue(out var strike))
        {
            var blow = new DiveShow(screen);
            blow.Strikes(strike, now, feels);
            _blows.Add(blow);
        }
        for (var i = _blows.Count - 1; i >= 0; i--)
        {
            _blows[i].Step(now, feels);
            if (!_blows[i].Any) _blows.RemoveAt(i);
        }
        while (_heard.TryDequeue(out var word)) Take(word, now, feels);
        if (_course is not null && !_sprang && now - _said > ChargeSeen.Unsaid) EndShot();
        Darkens(now);
        if (_waits) Begins(now, feels);
        if (_runs) Goes(now, feels);
        for (var i = 0; i < _due.Count; i++)
            if (_due[i].At <= now)
            {
                var does = _due[i].Does;
                _due.RemoveAt(i--);
                does();
            }
        if (now > _front + OpensIn + ClosesIn) _front = double.NaN;
    }

    private void Take(DragonFeltWord word, double now, double feels)
    {
        // The shelter is measured from the centre of the clearing. She may spring from thirty metres to one side of it.
        if (word.What == DragonDoes.RedSky)
        {
            if (word.Phase != DragonPhase.Over && (_course is null || word.Body == _body)) _sky = word;
            else if (word.Phase == DragonPhase.Over && word.Body == _body) EndShot();
            return;
        }
        if (word.Body != _body && (_runs || _waits && Metres(Middle) <= Far)) return;
        switch (word.What, word.Phase)
        {
            case (DragonDoes.Charges, DragonPhase.Sign or DragonPhase.Now):
                // A new one, and nothing is left of the one before.
                if (word.Seconds <= 0) return;
                if (double.IsNaN(_blow) || word.Body != _body || now > _blow) Charges(word);
                else if (_sprang || _signed || _struck) return;
                (_said, _sprang, _players, _less) = (now, word.Phase == DragonPhase.Now, word.Players, word.Less);
                Earlier(now + word.Seconds);
                break;
            case (DragonDoes.Tops, DragonPhase.Sign):
                if (word.Body != _body) return;
                _sprang = true;
                _ends = MathF.Atan2(word.Way.X, word.Way.Z);
                break;
            case (DragonDoes.Tops, DragonPhase.Now):
                if (word.Body == _body && word.Seconds > 0) Earlier(now + word.Seconds);
                break;
            case (DragonDoes.Charges or DragonDoes.Tops or DragonDoes.Bomb, DragonPhase.Over):
            case (DragonDoes.Dazed or DragonDoes.Dies or DragonDoes.Cools or DragonDoes.Crashes, not DragonPhase.Over):
                if (word.Body == _body) EndShot();
                break;
            case (DragonDoes.Bomb, DragonPhase.Sign):
                if (word.Body == _body && (_signed || _struck)) return;
                if (word.Body != _body) EndShot();
                (_body, _signed, _sprang, _less) = (word.Body, true, true, word.Less);
                Earlier(now + word.Seconds);
                var place = word.At;
                var dark = !Bright;
                _due.Add((_blow - (dark ? DarkBefore : BlackBefore), () => Blinks(place, dark)));
                break;
            case (DragonDoes.Bomb, DragonPhase.Now):
                if (_struck && word.Body == _body) return;
                (_body, _struck, _sprang) = (word.Body, true, true);
                Strikes(word, now, feels);
                break;
        }
    }

    // A late or repeated word must never keep the camera after the shelter runs out.
    private void Earlier(double blow)
    {
        if (double.IsNaN(_blow) || blow < _blow) _blow = blow;
    }

    // ------------------------------------------------------------------------------------------------------- the shot

    private void Charges(DragonFeltWord word)
    {
        var sky = _sky;
        EndShot();
        if (sky?.Body == word.Body) _sky = sky;
        var ahead = new Vector3(word.Way.X, 0, word.Way.Z) is var level && level.LengthSquared() > 0.01f ? Vector3.Normalize(level) : new(MathF.Sin(word.Nose), 0, MathF.Cos(word.Nose));
        (_body, _size, _place, _yaw) = (word.Body, word.Size / DragonNumbers.MadeAt, word.At, MathF.Atan2(ahead.X, ahead.Z));
        (_ends, _course) = (_yaw, new(word.At, ahead, screen.Ground));
        (_waits, _pulls) = (screen.Shots != CinemaShots.None, 0);
    }

    /// <summary>It grows darker with every pull, near her for everybody and not only in the film; and as she springs it is light again.</summary>
    private void Darkens(double now)
    {
        for (; _pulls < s_pulls.Length && !double.IsNaN(_blow) && _blow - now <= s_pulls[_pulls].Left; _pulls++)
        {
            var (_, comes, much) = s_pulls[_pulls];
            var (rest, share) = (_blow - now - Light - comes, Share(Metres(_place)));
            if (rest <= 0 || share <= 0.02) continue;
            _darks.Add(screen.Screen(new ScreenEffect
            {
                Order = 8 + _pulls, Strength = (float)(much * share), FadeIn = (float)comes, Seconds = (float)rest, FadeOut = (float)ClearsIn, Exposure = -0.16f, Vignette = new() { Amount = 0.35f, Color = "#000000", Radius = 0.35f, Softness = 0.6f },
            }));
        }
    }

    private void Begins(double now, double feels)
    {
        var left = _blow - now;
        // The game is asked where they all are a little before it is needed: the first answer takes a moment.
        if (!_watched && left < RageCourse.Films + 1 && left >= RageCourse.Films - Waits && Metres(Middle) <= Far)
        {
            _watched = true;
            screen.Watch(_players);
            _course!.Warm();
        }
        if (left > RageCourse.Films) return;
        if (left < RageCourse.Films - Waits || Metres(Middle) > Far || screen.Shots == CinemaShots.None)
        {
            _waits = false;
            if (left >= RageCourse.Films - Waits - 1 && screen.NeedsOwnView() is { } still) screen.Says($"Her charge without the film shot: {still}.");
            return;
        }
        if (screen.NeedsOwnView() is not null || screen.Missing(_body)) return;
        (_waits, _runs, _next, _began, _looked, _needs, _presses, _stood, _late) = (false, true, 0, now, now, double.NaN, screen.Presses, null, null);
        _lates.Clear();
        var own = screen.Own();
        var bodies = Bodies();
        _round = _course!.Goes(left, own, bodies);
        // Whoever's picture nobody can tell goes over into it straight.
        Films(now, feels, own, own is null ? ChargeShot.Glides : 0);
        screen.Bars(true);
        _bars = now;
        screen.Says(FormattableString.Invariant($"The film of her charge begins {left:0.00} s before her blow, {bodies.Count} players near: {_round.Beside.X:0.0} m to her right, {_round.Beside.Y:0.0} m up, {_round.Beside.Z:0.0} m back; the glide {_round.Bow.X:0.0} m aside, {_round.Bow.Y:0.0} m up."));
    }

    private IReadOnlyList<(Vector3 Feet, bool Own)> Bodies() => [.. screen.Stand(_players).Select(one => (_course!.Hers(one.Feet), one.Own))];

    /// <summary>The way before her, all of it that is left.</summary>
    private void Films(double now, double feels, ChargeShot.Own? own, double blend)
    {
        var left = _blow - now;
        screen.Film(new CameraOverride(Path: _course!.Path(left, _late ?? 0, feels, _round, own), Duration: Time(left - RageCourse.Back + Spare), Blend: new CameraBlend(Time(blend), TimeSpan.Zero), InputPolicy: CameraInputPolicy.VisualOnly));
        _looked = now;
    }

    private void Goes(double now, double feels)
    {
        var own = screen.NeedsOwnView() is not null || screen.Missing(_body) || Metres(Middle) > Far;
        _needs = !own ? double.NaN : double.IsNaN(_needs) ? now : _needs;
        // Something else has the camera, or the game can't: they see it from the ground, as everybody else does.
        if (_blow - now <= RageCourse.Back || screen.Shots == CinemaShots.None || screen.Presses != _presses || now - _needs >= Lasts || !screen.Films && now - _began > Answers)
        {
            Cuts();
            return;
        }
        // FilmBars gives the HUD back after six seconds without a word.
        if (now - _bars >= 3)
        {
            screen.Bars(true);
            _bars = now;
        }
        // By what is seen of her.
        var left = _blow - now + (_late ?? 0);
        if (left > ChargeShot.Follows) Stands(now, left, feels);
        // One in each step at the most, and never past the cut in the clouds; of those that are over by now only the last.
        var due = -1;
        while (_next < ChargeShot.Views.Count && left <= ChargeShot.Views[_next].Left && (due < 0 || ChargeShot.Views[due].Blend > 0)) due = _next++;
        if (due >= 0)
        {
            var view = ChargeShot.Views[due];
            // Kiln refuses a blend longer than its lease. The last blend is still in motion when Cuts gives the view back.
            var blend = Math.Max(view.Blend - (view.Left - left), 0);
            screen.Film(new CameraOverride(Profile: view.Of(_body, _size, view.Final ? _ends : _yaw), Lens: new CameraLens(view.Opens), Duration: Time(Math.Max(blend, _blow - now - RageCourse.Back + Spare)),
                Blend: new CameraBlend(Time(blend), TimeSpan.Zero), InputPolicy: CameraInputPolicy.VisualOnly));
            if (due > 0) return;
            var bank = now + left - ChargeShot.Clouds - CloudsIn - CloudsHold / 2;
            _due.Add((bank, Clouds));
            _due.Add((bank + CloudsHold + 2 * CloudsIn, () => _clouds = ScreenHandle.None));
        }
    }

    /// <summary>As long as the eye has its own way: how late she is drawn, and whether somebody has come near.</summary>
    private void Stands(double now, double left, double feels)
    {
        if (_late is null && left <= StandsFrom && screen.Drawn(_body) is { } she)
        {
            var high = she.At.Y + Vector3.Transform(DragonNumbers.Turns * _size, she.Turn).Y;
            if (left >= StandsTo) _stood = high;
            else if (_stood is { } stood && left is <= RisesFrom and >= RisesTo) _lates.Add(RageCourse.Springs - left - ChargeShot.Since(high - stood));
        }
        if (_late is null && left < RisesTo)
        {
            _lates.Sort();
            _late = _lates.Count > 0 ? Math.Clamp(_lates[_lates.Count / 2], 0, LateMost) : 0;
            if (_late > 0.02)
            {
                Films(now, feels, null, Swerves);
                screen.Says(FormattableString.Invariant($"She is drawn {_late:0.00} s late here, and the film goes by that."));
                return;
            }
        }
        // Not before it has got there out of their own view: until then they stand where they stood.
        if (left < Keeps || now - _began < ChargeShot.Glides || now - _looked < LooksAgain) return;
        _looked = now;
        var bodies = Bodies();
        if (_course!.Wrong(left, ChargeShot.Follows, _round, null, left, bodies, 0) < Nears) return;
        var other = _course.Goes(left, null, bodies);
        if (other.Beside == _round.Beside) return;
        _round = other with { Bow = default };
        Films(now, feels, null, Swerves);
    }

    private void Clouds()
    {
        if (_runs) _clouds = screen.Screen(new ScreenEffect { Order = 11, FadeIn = (float)CloudsIn, Seconds = (float)CloudsHold, FadeOut = (float)CloudsIn, Fill = new ScreenColor("#3d0603", 0.8f) });
    }

    /// <summary>Their own view, now: from one picture to the next.</summary>
    private void Cuts()
    {
        if (!_runs) return;
        _runs = false;
        try { screen.FilmEnds(); }
        finally
        {
            try { screen.Bars(false); }
            finally
            {
                // Clouds before the lens are none before their own eyes.
                if (_clouds != ScreenHandle.None) screen.Stop(_clouds, true);
                _clouds = ScreenHandle.None;
            }
        }
    }

    private static TimeSpan Time(double seconds) => TimeSpan.FromMilliseconds(Math.Round(1000 * seconds));

    // ------------------------------------------------------------------------------------------------------- the blow

    private bool Bright => screen.Flashes && !_less;
    private double Metres(WorldPosition from) => screen.Here() is { } here ? here.DistanceTo(from) : double.PositiveInfinity;

    private void Blinks(WorldPosition place, bool dark)
    {
        // Never over the film: there is nothing to be seen but a mistake.
        if (_runs || Share(Metres(place)) < BlackLeast) return;
        Stops(true);
        _black = screen.Screen(new ScreenEffect
        {
            Order = 5, FadeIn = (float)(dark ? DarkBefore : BlackBefore), Seconds = (float)BlackHolds, FadeOut = dark ? 0.5f : 0.02f, Fill = new ScreenColor("#000000", dark ? 0.7f : 1),
        });
    }

    private void Stops(bool atOnce)
    {
        if (_black != ScreenHandle.None) screen.Stop(_black, atOnce);
        _black = ScreenHandle.None;
    }

    private void Strikes(DragonFeltWord word, double now, double feels)
    {
        Cuts();
        // The blink that hasn't come yet comes no more.
        _due.Clear();
        if (_blow - now > Light - ClearsIn)
            foreach (var dark in _darks) screen.Stop(dark, true);
        _darks.Clear();
        (_waits, _pulls) = (false, s_pulls.Length);
        (_less, _blow) = (word.Less, now);
        var metres = Metres(word.At);
        var share = Share(metres);
        if (share <= 0.02)
        {
            Stops(false);
            return;
        }
        screen.Hear(DiveSeen.Blow, share);
        var opens = _black != ScreenHandle.None ? BlackAfter : 0;
        _due.Add((now + opens, () =>
        {
            // The flash covers the cut out of the dark; without one it fades.
            if (Bright) screen.Screen(new ScreenEffect { Order = 6, Strength = (float)share, Seconds = 0.05f, FadeOut = 0.12f, Exposure = 1.2f, Fill = new ScreenColor("#fffaed", 0.92f) });
            screen.Screen(new ScreenEffect { Order = 3, Strength = (float)(share * Much), FadeIn = Bright ? 0.02f : 0.25f, Seconds = 0.25f, FadeOut = 1.5f, Temperature = 0.10f, Exposure = 0.12f, Contrast = 1.05f });
            Stops(Bright);
        }));
        // Eyes that looked into it. Shorter than after Orbital Strike: here the fight goes on, and fire falls out of the sky.
        if (Bright) _due.Add((now + opens + 0.45, () => screen.Screen(new ScreenEffect { Order = 4, Strength = (float)(0.6 * share), FadeIn = 0.3f, Seconds = 0.3f, FadeOut = 1.4f, Gamma = 0.7f, Saturation = 0.92f })));
        // Far out it is thin dust that rolls by.
        var arrives = now + DiveSeen.FrontAt(metres);
        if (!double.IsFinite(arrives)) return;
        _due.Add((Math.Max(now + opens, arrives - DiveSeen.FrontSwells), () => screen.Hear(DiveSeen.Front, share)));
        _due.Add((Math.Max(now + opens, arrives), () => screen.Screen(new ScreenEffect
        {
            Order = 7, Strength = (float)(share * Much), FadeIn = 0.05f, Seconds = 0.05f, FadeOut = 0.7f, Fill = new ScreenColor("#30100a", 0.30f), Saturation = 0.95f,
        })));
        (_front, _opens) = (arrives, FrontOpens * share * feels);
    }

    /// <summary>How much of what isn't a flash there is, where this server shows less.</summary>
    private double Much => _less ? 0.5 : 1;

    /// <summary>Everything is the player's own again: it is called off, the world is gone, or something went wrong.</summary>
    internal void End()
    {
        _blows.Clear();
        EndShot();
    }

    private void EndShot()
    {
        Cuts();
        _due.Clear();
        Stops(false);
        foreach (var dark in _darks) screen.Stop(dark, false);
        _darks.Clear();
        (_waits, _front, _blow, _course, _players) = (false, double.NaN, double.NaN, null, []);
        (_body, _sky, _sprang, _signed, _struck, _watched) = (EntityId.None, null, false, false, false, false);
    }
}
