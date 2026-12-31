// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

/// <summary>What one step of a flight looks like.</summary>
/// <param name="State">The state of the graph.</param>
/// <param name="Lean">The body's nose and roll, without its heading.</param>
/// <param name="Aside">Metres per second in the body's own axes, so that it leans about its middle.</param>
/// <param name="Seat">The rider's pose.</param>
/// <param name="Hind">How its animal's hind legs hang behind these numbers; null: they don't.</param>
internal readonly record struct AirPicture(AirLook Look, uint State, double Turn, double Climb, Quaternion Lean, Vector3 Aside, string Seat, HindHang? Hind = null);

/// <summary>
/// Chooses how a flying animal looks (<see cref="AirLooks"/>): one look after the other over the links between them, the graph's two numbers, and the
/// lean that goes with them. Nothing here ever jumps: a change of look changes only what is wanted. It never shows a look its animal hasn't got
/// (<see cref="AirLooks.Shows"/>).
/// </summary>
/// <param name="wild">The body is a wild one's, also after it was tamed: its graph has no layer for the hind legs, and the two numbers for them would take the places of its bucking. Where they are on loan in the air
/// (<see cref="HindHang.Lent"/>) neither is so.</param>
internal sealed class AirShow(AirLooks looks, bool wild = false)
{
    private bool Surging => Look is AirLook.SurgeUp or AirLook.SurgeAgain;

    private double _turnRein, _turnSpeed, _nose, _noseRein, _noseSpeed, _leanIn;
    private (double Nose, double Roll) _lean, _off;
    private double _barrel;
    /// <summary>A roll that something ended: the degrees it still was from upright, seconds since then, and in how many it is upright.</summary>
    private (double From, double Since, double In) _ends;
    private Vector3 _place;
    private string _seat = "";
    private bool _first;
    /// <summary>A boost has begun, and its first stroke isn't seen yet.</summary>
    private bool _due;

    internal AirLook Look { get; private set; } = AirLook.Glide;
    /// <summary>Seconds since it began.</summary>
    internal double Since { get; private set; }
    internal double Turn { get; private set; }
    internal double Climb => Math.Clamp(_nose > 0 ? _nose / looks.NoseUp : _nose / looks.NoseDown, -1, 1);

    /// <summary>The next hard beat is this one, once: a state that only the graph of a wild one has. Null: a beat as always.</summary>
    internal AirState? Instead { get; set; }
    /// <summary>The one that shows now.</summary>
    internal AirState? Shown { get; private set; }
    /// <summary>It may go over into that one: out of the glide at once, and out of a beat as it ends. No link leads there.</summary>
    private bool Leaves => Look is AirLook.Glide or AirLook.Soar || Look is AirLook.Flap or AirLook.Harder or AirLook.Easier && looks.Of(Look).MayLeave(Since) || Surging && Since >= looks.Of(Look).GoOverAt;

    /// <summary>The share of its lean that it shows, of the nose and of the roll.</summary>
    internal (double Nose, double Roll) Keeps { get; set; } = (1, 1);
    /// <summary>In the air its nose is shown at most so many degrees down, however steeply it falls: from behind, a rider is hidden by its croup and its tail otherwise.</summary>
    internal double DownMost { get; set; } = double.PositiveInfinity;
    /// <summary>It wants no beat any more, also not the rest of the one it is in: that fades into the glide at once.</summary>
    internal bool Calm { get; set; }
    /// <summary>Rising air carries it: while it circles in that, it soars.</summary>
    internal bool Carried { get; set; }
    /// <summary>In a moment its feet are in deep water: out of the hover it brakes first, from there the wings go gently into <see cref="AirLook.WaterIn"/>.</summary>
    internal bool Dips { get; set; }
    /// <summary>Seconds from now until the first stroke of a boost that begins now presses hardest: what is never cut off comes to its end first.</summary>
    internal double StrokeIn
    {
        get
        {
            var state = looks.Of(Look);
            var rolls = Look is AirLook.RollLeft or AirLook.RollRight;
            var left = Look switch
            {
                AirLook.Hover => looks.Has(AirLook.HoverOff) ? looks.Of(AirLook.HoverOff).Sooner?.At ?? 0 : 0,
                AirLook.HoverOff => (state.Sooner?.At ?? state.GoOverAt) - Since,
                _ => rolls || Surging || Look is AirLook.LeapFly or AirLook.WaterOff ? state.GoOverAt - Since : 0,
            };
            return Math.Max(0, left) + looks.BoostPressesAt(looks.Shows(left > 0 && !rolls || Look == AirLook.Flap ? AirLook.Harder : AirLook.FlapHard));
        }
    }
    /// <summary>Degrees it leaned in the last step.</summary>
    internal double Leans { get; private set; }
    /// <summary>Metres its feet are above the way it flies, as it was told last: in a barrel roll they go round its middle.</summary>
    internal double Rise => _place.Y;

    /// <summary>The first look of a flight.</summary>
    /// <param name="turn">What the graph's number was on the ground: it goes on from there.</param>
    /// <param name="nose">Degrees; nothing on the ground reads it, so it may begin anywhere.</param>
    internal void Take(AirLook look, double turn, double nose)
    {
        (Look, Since, Turn, Instead, Shown) = (looks.Shows(look), 0, turn, null, null);
        (_turnRein, _turnSpeed, _nose, _noseRein, _noseSpeed) = (turn, 0, nose, nose, 0);
        (_lean, _off, _barrel, _ends, _place, _seat, _first, _leanIn) = ((0, 0), (0, 0), 0, default, Vector3.Zero, "", true, 0);
        var to = Lean();
        _off = (-to.Nose, -to.Roll);
    }

    /// <summary>Shows a look now, whatever it showed.</summary>
    /// <param name="look">The look.</param>
    /// <param name="leanIn">Seconds until it leans as that look does; 0: as long as the look takes for it.</param>
    internal void Go(AirLook look, double leanIn = 0)
    {
        look = looks.Shows(look);
        if (look == Look) return;
        (Look, _leanIn, Shown) = (look, leanIn, null);
        Anew();
    }

    /// <summary>Another clip was shown instead of its look; now that one begins. It leans on from where it is.</summary>
    internal void Anew()
    {
        Since = 0;
        var to = Lean();
        _off = (_lean.Nose - to.Nose, _lean.Roll - to.Roll);
    }

    /// <summary>A roll ends here, wherever it is: the moves from now on bring it upright the shorter way.</summary>
    internal void Upright(double seconds) => _ends = (_barrel - 360 * Math.Round(_barrel / 360), 0, seconds);

    /// <summary>One step in which the flight itself chooses the look.</summary>
    /// <param name="simple">Only the five looks themselves: no links between them.</param>
    /// <param name="rising">The wind under open wings. Show the rise without asking for a powered stroke.</param>
    internal AirPicture Fly(double seconds, Flying body, AirWish wish, double sinks, bool simple, double rising = 0)
    {
        var wanted = looks.Shows(Wanted(body, wish, sinks, rising));
        // A beat that the rider asks for shows at once, out of anything.
        _due = (_due || body.BoostBegan) && body.Boosts && !AirLooks.Boosts(Look) && looks.Has(AirLook.FlapHard);
        var next = simple ? Plain(wanted, body.Beat) : body.RollBegan && looks.Has(AirLooks.Roll(body.RollSide)) ? AirLooks.Roll(body.RollSide)
            : body.Beat && looks.Surges ? AirLooks.Surge(Look) : Shown is { } once ? Since < once.GoOverAt ? Look : wanted : Instead is not null && Leaves ? AirLook.FlapHard : Next(wanted);
        var over = Shown is { GoOverAt: var until } && Since >= until;
        Advance(seconds, next);
        // It begins as the beat it stands for begins, and that one begins anew after it.
        if (over && Look == AirLook.FlapHard) (Shown, Since) = (null, 0);
        else if (!simple && Look == AirLook.FlapHard && Shown is null && Instead is not null && Since % looks.Of(Look).BeatSeconds < seconds) (Shown, Instead, Since) = (Instead, null, 0);
        (_barrel, _ends) = (body.Roll, default);
        var hovers = Look == AirLook.Hover;
        var up = body.Up - sinks;
        var speed = body.Speed;
        double turn, nose;
        if (hovers)
        {
            turn = body.TurnAsked / looks.HoverTurnRate;
            nose = up > 0 ? up / looks.HoverRise * looks.NoseUp : up / looks.HoverSink * looks.NoseDown;
            nose = Math.Clamp(nose, -looks.NoseDown, looks.NoseUp);
        }
        else
        {
            var bank = Math.Max(5, looks.Of(Look).Bank);
            turn = Math.Atan(speed * Flying.Radians(body.TurnAsked) / 9.81) * 180 / Math.PI / bank;
            nose = body.Path + body.PathRate * looks.SpringLead + Math.Min(looks.LiftNoseMost, looks.LiftNose * body.Lift);
            if (rising > 0) nose += Math.Min(looks.LiftNoseMost, looks.LiftNose * rising);
            nose = Math.Clamp(nose, -looks.NoseDown - looks.SteepestDown, looks.NoseUp + looks.SteepestUp);
        }
        return Picture(seconds, turn, Math.Max(nose, -DownMost));
    }

    /// <summary>One step of a move from or to the ground: it carries its own lean.</summary>
    internal AirPicture Move(double seconds, double nose = 0)
    {
        Since += seconds;
        _ends.Since += seconds;
        _barrel = _ends.From == 0 ? 0 : _ends.From * (1 - Wings.Smooth(_ends.Since / _ends.In));
        return Picture(seconds, 0, nose);
    }

    private AirPicture Picture(double seconds, double turn, double nose)
    {
        for (var left = Math.Clamp(seconds, 0, 0.25); left > 1e-6; left -= 1 / 60.0)
        {
            var dt = Math.Min(left, 1 / 60.0);
            (Turn, _turnSpeed, _turnRein) = Spring(Turn, _turnSpeed, _turnRein, Math.Clamp(turn, -1, 1), looks.TurnSpring, dt);
            (_nose, _noseSpeed, _noseRein) = Spring(_nose, _noseSpeed, _noseRein, nose, looks.ClimbSpring, dt);
        }
        var to = Lean();
        var fades = Math.Clamp(1 - Since / Math.Max(0.05, _leanIn > 0 ? _leanIn : looks.Of(Look).LeanIn), 0, 1);
        _lean = (to.Nose + _off.Nose * fades, to.Roll + _off.Roll * fades);
        var shown = (Nose: _lean.Nose * Keeps.Nose, Roll: _lean.Roll * Keeps.Roll);
        // The roll comes on top of the lean and is never held back: half of one would be a horse on its back.
        var turned = (shown.Nose, Roll: shown.Roll + _barrel);
        Leans = Math.Abs(shown.Nose) + Math.Abs(shown.Roll) + Math.Min(Math.Abs(_barrel), 360 - Math.Abs(_barrel));
        var place = looks.Offset(turned.Nose, turned.Roll) with { Y = _barrel == 0 ? 0 : Middle(shown) - Middle(turned) };
        var aside = _first || seconds <= 1e-6 ? Vector3.Zero : (place - _place) / (float)SaddleTick.Moved(seconds);
        (_place, _first) = (place, false);
        _seat = looks.Seat(Look, Turn, Climb, _seat, Since);
        return new(Look, (Shown ?? looks.Of(Look)).Id, Turn, Climb, Of(turned), aside, _seat, wild && looks.Hind?.Lent is null ? null : looks.Hind);
    }

    /// <summary>How high over its feet its middle is.</summary>
    private float Middle((double Nose, double Roll) lean) => Vector3.Transform(looks.Pivot, Of(lean)).Y;

    private (double, double, double) Spring(double value, double speed, double rein, double wanted, double s, double dt)
    {
        rein += dt * looks.Rein * (wanted - rein);
        speed += dt * (s * s * (rein - value) - 2 * s * speed);
        return (value + dt * speed, speed, rein);
    }

    /// <summary>Of the look alone, and past its steepest clip along the way it flies.</summary>
    private (double Nose, double Roll) Lean()
    {
        var (nose, roll) = looks.Lean(Look, Turn, Climb, Since);
        if (Look is AirLook.TakeOff or AirLook.Landing or AirLook.TakeOffRun or AirLook.TouchDownRun or AirLook.Hover or AirLook.Brake or AirLook.Crash or AirLook.CrashDown or AirLook.WaterIn) return (nose, roll);
        return (nose + looks.Beyond * (Math.Max(0, _nose - looks.NoseUp) + Math.Min(0, _nose + looks.NoseDown)), roll);
    }

    internal static Quaternion Of((double Nose, double Roll) lean) =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitX, (float)Flying.Radians(-lean.Nose)) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)Flying.Radians(-lean.Roll));

    // ---------------------------------------------------------------------------------------------------------- the looks

    private AirLook Wanted(Flying body, in AirWish wish, double sinks, double rising)
    {
        if (body.Rolls) return AirLook.Glide;
        if (body.Hovers) return body.Speed > looks.HoverBrakesOver || Dips ? AirLook.Brake : AirLook.Hover;
        if (body.Brakes && body.Speed > looks.BrakesOver) return AirLook.Brake;
        if (body.Powers) return body.Boosts || body.Speed > looks.HardOver ? AirLook.FlapHard : AirLook.Flap;
        // One strong beat ends in a glide, if it is fast enough for one; it still rises then.
        if (Surging ? wish.Beating || body.Speed < looks.BeatEndsBelow : body.Lift > looks.LiftFlaps || body.Beat || wish.Beating && body.Lift > looks.HeldLiftFlaps) return AirLook.Flap;
        // By where its way will be in a moment: it pulls out with open wings.
        var (dives, steep) = (Look is AirLook.Tuck or AirLook.Stoop, body.Path + Math.Max(0, body.PathRate) * looks.SpringLead);
        if (looks.Has(AirLook.Stoop) && body.Speed > (dives ? looks.StoopsStill : looks.StoopsAt) && steep < (dives ? looks.StoopsDownStill : looks.StoopsDown)) return AirLook.Stoop;
        if (body.Speed < looks.FlapsBelow && sinks <= 0 && rising <= 0) return AirLook.Flap;
        // Out of the glide only, and as long as it leans into its circle.
        return Carried && (Look == AirLook.Glide && Math.Abs(Turn) > AirLooks.Turns || Look == AirLook.Soar && Math.Abs(Turn) > AirLooks.TurnsStill) ? AirLook.Soar : AirLook.Glide;
    }

    private AirLook Plain(AirLook wanted, bool beat)
    {
        var state = looks.Of(Look);
        if (wanted is AirLook.Stoop or AirLook.Soar) wanted = AirLook.Glide;
        return wanted == Look || wanted != AirLook.Brake && !(beat && Look == AirLook.Glide) && !_due && Since < state.Hold ? Look : wanted;
    }

    private AirLook Next(AirLook wanted)
    {
        var state = looks.Of(Look);
        if (Calm && wanted == AirLook.Glide && !_due && (Surging || Look is AirLook.Flap or AirLook.FlapHard or AirLook.Harder or AirLook.Easier)) return AirLook.Glide;
        // Held Jump is one long movement: until the next beat may come nothing gets in between.
        if (Surging) return Since >= state.GoOverAt ? _due ? AirLook.Harder : wanted == AirLook.FlapHard ? AirLook.Flap : wanted : wanted is AirLook.Glide or AirLook.Stoop && Since >= looks.SurgeGlidesFrom ? wanted : Look;
        // Out of the leap or the water it is in the middle of its first beat: that one is never cut off.
        if (Look is AirLook.LeapFly or AirLook.WaterOff) return Since >= state.GoOverAt ? _due ? AirLook.Harder : AirLook.Flap : Look;
        // Round to the end, or it would brake or dive on its side.
        if (Look is AirLook.RollLeft or AirLook.RollRight)
            return Since < state.GoOverAt ? Look : _due ? AirLook.FlapHard : wanted switch { AirLook.FlapHard => AirLook.Flap, AirLook.Brake => AirLook.ReinIn, AirLook.Stoop => AirLook.Tuck, _ => wanted };
        // A boost is seen as it begins, in the middle of any beat.
        if (_due && Look is not (AirLook.Hover or AirLook.HoverOff)) return Look == AirLook.Flap ? AirLook.Harder : AirLook.FlapHard;
        if (state.Into is { } into)
        {
            // The wings that close or open for a dive do for anything else at once.
            if (Look is AirLook.Tuck or AirLook.Unfurl && wanted != into && Since > state.BlendIn)
                return Look == AirLook.Tuck && wanted == AirLook.Glide && Since > looks.Tucked && looks.Has(AirLook.Unfurl) ? AirLook.Unfurl : wanted;
            // To brake or to glide a link may be left at any time; not for a change of mind of one step.
            if (wanted != into && wanted is AirLook.Brake or AirLook.Glide && Since > state.BlendIn) return wanted;
            if (state.Sooner is { } sooner && wanted == AirLook.FlapHard && Since >= sooner.At) return sooner.Link;
            return Since >= state.GoOverAt ? into : Look;
        }
        if (wanted == Look) return Look;
        if (wanted != AirLook.Brake && (Since < state.Hold || !state.MayLeave(Since))) return Look;
        // Where it has no link, it fades straight into the next.
        var link = (Look, wanted) switch
        {
            (AirLook.Hover, AirLook.Flap or AirLook.FlapHard) => AirLook.HoverOff,
            (AirLook.Flap, AirLook.FlapHard) => AirLook.Harder,
            (AirLook.FlapHard, AirLook.Flap) => AirLook.Easier,
            (AirLook.Glide or AirLook.Soar, AirLook.Brake) => AirLook.ReinIn,
            (AirLook.Glide or AirLook.Soar, AirLook.Stoop) => AirLook.Tuck,
            (AirLook.Stoop, AirLook.Glide) => AirLook.Unfurl,
            _ => wanted,
        };
        return looks.Has(link) ? link : wanted;
    }

    private void Advance(double seconds, AirLook next)
    {
        Since += seconds;
        Go(next);
    }
}
