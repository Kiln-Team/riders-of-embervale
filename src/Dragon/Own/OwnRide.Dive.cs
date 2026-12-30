// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// Steep dive strike for a ridden dragon: 1.5 s warning (ground ring, comet, HUD pull-out line), pull-out until 0.5 s before strike,
/// then full body ownership from commit until she stands on the rim (crater + climb-out) or on whole ground (whole-ground strike / hard landing).
/// </summary>
internal sealed partial class OwnRide
{
    private readonly OwnDiveLimits _diveLimits;
    private readonly Func<double> _diveClock;
    private OwnDive? _dive;
    private (Vector3 Spot, float Yaw, bool Signed, double PreparedAt)? _diveWarn;
    private double? _diveFrom;
    private double _divePullOut;
    private double? _divePullHeight;
    private double _diveShroudSaid = double.NegativeInfinity;
    private double _diveDepthAt;
    private bool _diveView;

    internal OwnDive? ActiveDive => _dive;
    internal bool DiveWarning => _diveWarn is not null;
    internal OwnDiveLimits DiveLimits => _diveLimits;
    private bool HasDiveRider => _asked && _seat.Status == RideStatus.Active && _seat.Id.Body == _body
        && _seat.Rider == Rider && _asleep == 0;
    private double DiveNow => _diveClock();

    /// <summary>True while an automatic pull-out over water or deadly Shroud is active.</summary>
    private bool AutoPullingOut => _divePullOut > 0;

    /// <summary>Watches flight state for an intentional steep dive, manages the 1.5 s warning, water/Shroud safety, and 0.5 s commit.</summary>
    /// <returns>True if the dragon committed to a dive in this step (and <see cref="Phase"/> is now <see cref="OwnPhase.Dives"/>).</returns>
    private bool WatchesDive(in AirWish wish, in PlayerInputSample input, bool landsKey, double passes, Vector3 at, double? high, in DragonBody body)
    {
        var way = _way!;
        // Sneak (landing), Space (beat), letting go of W, aiming/firing, rolling, braking/hovering, or looking up cancels dive tracking and warning.
        var asked = OwnNumbers.Air.Asked(wish.Pitch);
        var forward = wish.Forward > Reins.BackPull;
        const PlayerInputFields needed = PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Sneak;
        // AirReins deliberately delays a tap of Sneak for a possible roll. Even that first step vetoes a strike.
        var blocked = !HasDiveRider || _reins.IsSilent || input.Status != PlayerInputStatus.Fresh || (input.Fields & needed) != needed || !(input.Look.LengthSquared() > 0.5f)
            || ((input.Held | input.Pressed) & (PlayerInputButtons.Sneak | PlayerInputButtons.Jump)) != 0
            || landsKey || _down is { Asked: true } || wish.Beats || wish.Beating || !forward || wish.Hovers || wish.ReinsIn
            || _charge.WantsAim || _charge.Aims || _aiming!.On || _looks.Lights || way.Rolls != 0 || wish.Rolls != 0;
        var diving = !blocked && asked < -OwnDive.SteepAngle && !way.OnGround;
        if (AutoPullingOut)
        {
            // Holding the same look after a refusal must not start another dive every time she levels off.
            _diveLevel = diving && (_diveLevel || way.Path > -5);
            _divePullOut = diving ? 1.6 : Math.Max(0, _divePullOut - passes);
            _divePullHeight = high;
            if (!diving && (way.Path > -5 || !AutoPullingOut || landsKey)) (_divePullOut, _divePullHeight) = (0, null);
            if (AutoPullingOut) return false;
        }
        if (!diving)
        {
            if (!blocked && _diveWarn is not null && asked < -OwnDive.WarnPath) MissedDive("too flat");
            CancelDiveWarn();
            (_diveFrom, _diveFloor, _diveLookAt) = (null, null, 0);
            return false;
        }

        var feet = Off(body.Feet);
        if (_diveFrom is null)
        {
            if (high < OwnDive.StartHeight) return false;
            _diveFrom = feet.Y;
            _diveLookAt = 0;
        }
        // A cached height can guide the next look or a pull-out, never authorize a strike.
        if (high is { } known) _diveFloor = feet.Y - known;
        var air = Math.Max(0, feet.Y - (_diveFloor ?? (_diveFrom.Value - OwnDive.StartHeight)));
        LookAheadForDive(wish, at, passes, feet.Y - air);
        if (_ordered.Y >= -10) return false;
        _diveTarget = _diveForecast;
        if (!PredictDiveStrike(at, air, out var spot, out var tti))
            return WaitForLand(air, tti, "unknown ground (path or height)");

        _diveTarget = spot;
        var risk = RiskOnWay(spot, body.Feet, out var airOverHazard);
        if (risk is DiveRisk.Water or DiveRisk.Tar or DiveRisk.Shroud)
        {
            if (airOverHazard / -_ordered.Y <= 2.5 || airOverHazard <= 85)
            {
                PullOutOfDive(airOverHazard, risk == DiveRisk.Shroud ? "deadly Shroud" : risk == DiveRisk.Water ? "water" : "tar");
                if (risk == DiveRisk.Shroud && _clock - _diveShroudSaid >= 5)
                {
                    _diveShroudSaid = _clock;
                    host.Answer(Rider, StableReply.No("own-dragon/dive-shroud"));
                }
            }
            return false;
        }
        if (risk == DiveRisk.Unknown) return WaitForLand(airOverHazard, tti, "unknown ground (water, tar or Shroud)");
        if (_diveFrom.Value - spot.Y < OwnDive.StartHeight - 0.01)
        {
            if (tti <= OwnDive.CommitBefore) MissedDive("too short");
            CancelDiveWarn();
            return false;
        }

        // One decision on entering the last half second. A late acceleration cannot turn a skim into an unannounced strike.
        if (tti <= OwnDive.CommitBefore)
        {
            if (way.Path >= -OwnDive.SteepAngle) MissedDive("too flat");
            else if (way.DiveSpeed(wish, tti, !_wind.Spent) < OwnDive.StrikeSpeed) MissedDive("too slow");
            else if (host.DiveRider(Rider, body.Feet, _size) != Probe.Yes) return WaitForLand(airOverHazard, tti, "not allowed (rider)");
            else if (_diveWarn is { } warning && (warning.Signed || _wind.Share < OwnDive.BreathCost || _diveLimits.CooldownLeft(DiveNow) > 0))
            {
                var room = HasClimbRoom(spot, (float)way.Heading, out var rimGround);
                if (room == Probe.Later) return WaitForLand(airOverHazard, tti, "unknown ground (rim)");
                CommitDive(spot, at, room == Probe.Yes, rimGround);
                return true;
            }
            else return WaitForLand(airOverHazard, tti, "unknown ground (no warning)");
            CancelDiveWarn();
            _diveFrom = null;
            return false;
        }

        // Warning window (~1.5 s before strike): ground ring, comet, HUD pull-out hint, and pre-warmed terrain check.
        if (tti <= OwnDive.WarnBefore && way.Path < -OwnDive.WarnPath && way.TravelSpeed >= OwnDive.WarnSpeed)
        {
            var ready = _wind.Share >= OwnDive.BreathCost && _diveLimits.CooldownLeft(DiveNow) <= 0;
            var yaw = (float)way.Heading;
            var flat = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
            if (_diveWarn is { } old && (old.Signed != ready || Vector3.DistanceSquared(old.Spot, spot) > 9))
                CancelDiveWarn(keepSite: ready);
            if (_diveWarn is null)
            {
                if (ready)
                {
                    if (host.DiveRider(Rider, body.Feet, _size) != Probe.Yes || HasClimbRoom(spot, yaw, out _) == Probe.Later) return false;
                    host.Does(new(DragonDoes.Bomb, DragonPhase.Sign, _body, World(spot), flat, HuntNumbers.DiveWide, Seconds: (float)Math.Max(OwnDive.CommitBefore, tti)));
                    PrepareDive(spot, flat);
                }
                _diveWarn = (spot, yaw, ready, _clock);
            }
            else
            {
                var w = _diveWarn.Value;
                if (ready && _clock - w.PreparedAt >= 0.15)
                {
                    PrepareDive(spot, flat);
                    w.PreparedAt = _clock;
                }
                _diveWarn = w;
            }
            return false;
        }

        // Farther than warning window: keep the start height and the terrain being loaded.
        CancelDiveWarn(keepSite: true);
        return false;
    }

    /// <summary>Predicts where the current steep velocity meets the ground and seconds until impact.</summary>
    private bool PredictDiveStrike(Vector3 at, double high, out Vector3 spot, out double tti)
    {
        spot = default;
        tti = double.PositiveInfinity;
        var speed = _ordered.Length();
        if (speed < 5 || _ordered.Y >= -10) return false;
        var feet = at - Turns;
        var dir = _ordered / speed;
        var look = Math.Clamp(speed * 2.5f, 40f, 220f);
        var line = host.DiveLine(World(at), World(at + dir * look));
        if (!line.Known) return false;
        if (line.At is { } point)
        {
            var hit = Off(point);
            // Even when the height lookup waits, the ray may already see a rising hillside.
            _diveTarget = hit;
            tti = Math.Max(0, (feet.Y - hit.Y) / -_ordered.Y);
            var ground = ((IOwnLand)this).Ground(hit with { Y = hit.Y + 6 });
            if (ground is { } g && Math.Abs(g - hit.Y) <= 5)
            {
                spot = hit with { Y = (float)g };
                var byY = Math.Max(0, (feet.Y - spot.Y) / (-_ordered.Y));
                var byD = Math.Max(0, (spot - feet).Length() / speed);
                tti = Math.Min(byY, byD);
                return true;
            }
            // Steep vertical wall: not flat/sloped ground to strike into.
            return false;
        }
        tti = Math.Max(0, high / (-_ordered.Y));
        // While she tips over, extending a clear ray to the ground can put a lake
        // 200 m away in her path. Look ahead along the bend until the ground is in range.
        if (tti * speed > look) return false;
        var flat = feet + (_ordered with { Y = 0 }) * (float)tti;
        var land = ((IOwnLand)this).Ground(flat with { Y = flat.Y + 12 });
        if (land is not { } y) return false;
        spot = flat with { Y = (float)y };
        tti = Math.Max(0, (feet.Y - y) / -_ordered.Y);
        return true;
    }

    // Saved or wild craters have no pending rider in this world. Look across both diameters
    // and the corners before making another cut. A level grade cancels out in opposite pairs.
    private bool GroundIsWhole(Vector3 spot, Vector3 ahead)
    {
        var middle = spot - ahead * HuntGround.BowlBehind;
        var side = new Vector3(ahead.Z, 0, -ahead.X);
        var half = HuntGround.BowlWide / 2;
        double? Height(Vector3 p) => ((IOwnLand)this).Ground(p + Vector3.UnitY * (half + 2));
        if (Height(middle) is not { } y) return false;
        bool Across(Vector3 axis)
        {
            var step = axis * half;
            if (Height(middle + step) is not { } high || Height(middle - step) is not { } low ||
                Math.Abs((low + high) / 2 - y) >= HuntGround.DivesAtLeast) return false;
            return Height(middle + step / 2) is { } a && Height(middle - step / 2) is { } b
                && Math.Abs((y + high) / 2 - a) < HuntGround.DivesAtLeast
                && Math.Abs((y + low) / 2 - b) < HuntGround.DivesAtLeast;
        }
        return Across(ahead) && Across(side) && Across(Vector3.Normalize(ahead + side)) && Across(Vector3.Normalize(ahead - side));
    }

    private void CommitDive(Vector3 spot, Vector3 at, bool room, float rimGround)
    {
        var way = _way!;
        var yaw = (float)way.Heading;
        var ahead = Vector3.Transform(Vector3.UnitZ, HuntWay.Level(yaw));
        var nose = (float)way.LiesUp;

        OwnDiveKind kind;
        var bowlMay = false;
        var rises = 0f;

        var wait = _diveLimits.CooldownLeft(DiveNow);
        if (wait > 0)
        {
            CancelDiveWarn();
            MissedDive("cooldown");
            host.Answer(Rider, StableReply.No("own-dragon/dive-wait", (int)Math.Ceiling(wait)));
            kind = OwnDiveKind.Drop;
        }
        else if (_wind.Share < OwnDive.BreathCost)
        {
            CancelDiveWarn();
            MissedDive("no breath");
            host.Answer(Rider, StableReply.No("own-dragon/dive-no-breath"));
            kind = OwnDiveKind.Drop;
        }
        else if (!room)
        {
            CancelDiveWarn();
            MissedDive("not allowed (no room)");
            host.Answer(Rider, StableReply.No("own-dragon/dive-no-room"));
            kind = OwnDiveKind.Drop;
        }
        else if (!_diveLimits.CanDig(DiveNow))
        {
            host.Say($"her dive: {OwnDiveLimits.MaxCratersPerHour} craters in the last hour already, so she strikes on whole ground at {World(spot)}");
            kind = OwnDiveKind.Whole;
        }
        else
        {
            var hole = GroundIsWhole(spot, ahead) ? host.CheckDiveHole(_body, Rider, World(spot), ahead)
                : new DiveHole(0, false, "the ground is already hollow or uneven");
            if (hole.Depth > 0)
            {
                kind = OwnDiveKind.Crater;
                bowlMay = hole.Bowl;
                rises = rimGround - spot.Y;
            }
            else
            {
                if (!string.IsNullOrEmpty(hole.Why)) host.Say($"her dive: no hole at {World(spot)} ({hole.Why}), striking on whole ground");
                kind = OwnDiveKind.Whole;
            }
        }

        if (kind != OwnDiveKind.Crater && _divePrepared) host.EndDiveSite(_body);
        (_divePrepared, _diveFloor, _diveRiderWait) = (false, null, 0);
        // Keep Bomb, Sign alive into Bomb, Now for Crater and Whole; it was already cancelled for Drop.
        _diveWarn = null;
        (_down, _room, _ways, _flown, _diveFrom, _divePullOut) = (null, null, [], 0, null, 0);
        // No key, no blow and no ring of one goes along into the ground.
        StopBlow();
        _charge.Ends();
        _aiming!.Ends();
        _looks.Shuts();
        Views();

        _dive = new OwnDive(kind, spot, yaw, _size, at, _ordered, nose, rises, bowlMay);
        _diveRim = null;
        _diveCheckRim = _diveDepthAt = _clock;
        if (_given)
        {
            _diveView = true;
            host.Dives(Rider, true);
        }
        Go(OwnPhase.Dives);
    }

    /// <summary>One server step while <see cref="Phase"/> is <see cref="OwnPhase.Dives"/>.</summary>
    private void InTheDive(double passes, double seconds, Vector3 at, in DragonBody body, bool readKeys = true)
    {
        if (readKeys)
        {
            var rider = HasDiveRider ? host.DiveRider(Rider, body.Feet, _size) : Probe.No;
            if (rider == Probe.No || rider == Probe.Later && (_diveRiderWait += passes) > 0.25)
            {
                if (!_dive!.Struck) MissedDive("not allowed (rider)");
                Ends(OwnEnd.Broken);
                return;
            }
            var keys = _reins.Read(host.Keys(Rider), passes, false, RollKey.None);
            if (keys.LetsGo)
            {
                Ends(OwnEnd.LetGo);
                return;
            }
            if (rider == Probe.Later)
            {
                // Hold, including the blow, until the same active seat and player are confirmed again.
                if (!host.Fly(_body, new(Vector3.Zero, _attitude, 0, 0))) Ends(OwnEnd.Broken);
                return;
            }
            _diveRiderWait = 0;
        }

        var dive = _dive!;
        // This exact spot was clear at commit. A missed read during the last half second
        // does not contradict it. Fresh evidence of danger or changed ground always does.
        if (!dive.Struck && DangerSinceCommit(dive.Spot, body.Feet) is { } danger)
        {
            MissedDive(danger);
            // The last half second can cover a change of water level or Shroud. Keep the seat and climb away.
            CancelDive();
            Go(OwnPhase.Flies);
            _divePullOut = 1.6;
            _ordered = dive.Ahead * (float)OwnNumbers.Glides + Vector3.UnitY * 10;
            _attitude = HuntWay.Level(dive.Yaw);
            if (!host.Fly(_body, new(_ordered, _attitude, 0, 0))) Ends(OwnEnd.Broken);
            return;
        }
        if (dive.Kind == OwnDiveKind.Crater && _clock >= _diveCheckRim)
        {
            _diveCheckRim = _clock + 0.25;
            CheckExit(dive, Vector3.Zero);
        }
        if (dive.Kind == OwnDiveKind.Crater && dive.Struck && !dive.Climbing && _clock >= _diveDepthAt)
        {
            _diveDepthAt = _clock + 0.1;
            // Only a measured hole can take her below the surface. A delayed or refused dig never holds the rider here.
            if (host.DiveGround(_body, World(dive.Falls)) is { } groundNow)
                dive.SetDepth((float)Math.Max(0, dive.Spot.Y - (groundNow - home.Y)));
        }
        var order = dive.Step((float)seconds, passes, at, out var ev);
        (_ordered, _attitude) = (order.Velocity, order.Attitude);
        if (!host.Fly(_body, order))
        {
            Ends(OwnEnd.Broken);
            return;
        }

        if (ev.Struck)
        {
            _wind.Spend(OwnDive.BreathCost, Breathing(host.Rules));
            _diveLimits.RecordStrike(DiveNow, dive.Kind == OwnDiveKind.Crater);
            var hard = dive.Kind == OwnDiveKind.Crater && dive.BowlMay ? 1f : HuntMind.HoleAlone;
            host.Does(new(DragonDoes.Bomb, DragonPhase.Now, _body, World(dive.Spot), dive.Ahead, HuntNumbers.DiveWide, hard));
            if (dive.Kind == OwnDiveKind.Crater) host.DigDive(_body, Rider, World(dive.Spot), dive.Ahead, edge: false);
            HarmDive(dive.Spot, OwnDive.DiveBreaths, OwnDive.FullHarmRadius, OwnDive.FarHarmRadius, heavy: true);
            host.Pushes(Rider, AirPush.Hits, 0, 1);
            host.Say($"her dive: she strikes ({dive.Kind}) at {World(dive.Spot)}, {_wind.Share:0.00} of her breath left");
        }
        if (ev.Dropped)
        {
            host.Does(new(DragonDoes.Drop, DragonPhase.Now, _body, World(dive.Spot), dive.Ahead, OwnDive.DropFarRadius));
            HarmDive(dive.Spot, OwnDive.DropBreaths, OwnDive.DropFullRadius, OwnDive.DropFarRadius, heavy: false);
            host.Pushes(Rider, AirPush.Hits, 0, 0.5);
            host.Say($"her dive: hard landing at {World(dive.Spot)}");
        }
        if (ev.ClimbsBegan)
        {
            host.Does(new(DragonDoes.Climbs, DragonPhase.Sign, _body, World(dive.Spot), dive.Ahead, HuntNumbers.OutWide, Seconds: (float)HuntClips.OutStrikes));
        }
        if (ev.EdgeBroke)
        {
            host.Sounds(_body, DragonKinds.Roar);
            if (dive.HasHole) host.DigDive(_body, Rider, World(dive.Spot), dive.Ahead, edge: true);
        }
        if (ev.HandsSlammed)
        {
            var hands = dive.Spot + dive.Ahead * ((HuntNumbers.OutHands - HuntWay.LiesBehind) * _size);
            if (((IOwnLand)this).Ground(hands + Vector3.UnitY * 3) is { } h) hands.Y = (float)h;
            host.Does(new(DragonDoes.Climbs, DragonPhase.Now, _body, World(hands), dive.Ahead, HuntNumbers.OutWide));
            HarmDive(hands, OwnDive.OutBreaths, HuntNumbers.OutHandsWide, HuntNumbers.OutWide, heavy: true);
            host.Pushes(Rider, AirPush.Hits, 0, 0.65);
        }

        // Keep fire extinguished cleanly if any grass still burns from earlier.
        Burns(seconds, at, order.Attitude, default);
        var (turn, climb) = _looks.OnFeet(seconds, 0, Math.Clamp(order.Pitch / DragonClips.FullClimb, -1, 1), null);
        host.Show(_body, new(order, dive.Clip, dive.Began, turn, climb, 0, [], []) { Jerks = Heads(seconds, 0) });
        _sits.Forget();
        Sits((dive.Pose, false));
        _hint = OwnLanding.None;
        Tell();

        Things.Step(_clock, at, dive.Yaw);
        if (!dive.Done) return;

        host.EndDiveSite(_body);
        var stood = dive.Feet;
        if (((IOwnLand)this).Ground(stood + Vector3.UnitY * 3) is { } ground && Math.Abs(ground - stood.Y) < 4) stood.Y = (float)ground;
        _feet = OwnFeet.Standing(this, stood, dive.Yaw, _size);
        NeedSolids(_feet);
        LooksAbout(_feet);
        _looks.GoesOn(OwnGround.Stand, 0);
        if (_diveView)
        {
            _diveView = false;
            host.Dives(Rider, false);
        }
        (_dive, _down, _climb, _getsOff) = (null, null, default, false);
        Go(OwnPhase.Stands);
        Tell();
    }

    private void HarmDive(Vector3 middle, double breaths, float fullRadius, float farRadius, bool heavy)
    {
        var worldMiddle = World(middle);
        HashSet<EntityId> hit = [];
        foreach (var (entity, place, kind) in host.Foes(_body, worldMiddle, farRadius + 2))
        {
            if (entity.IsNone || entity.IsPlayer || entity == Rider || entity == _body) continue;
            var off = Off(place) - middle;
            if (MathF.Abs(off.Y) > OwnDive.HarmHeight) continue;
            var flat = DragonPrey.Flat(off);
            var share = OwnDive.HarmOf(kind, breaths, flat, fullRadius, farRadius) * CareNow.Strength;
            if (share > 0 && hit.Add(entity)) host.DiveStrike(_body, Rider, entity, share, heavy);
        }
    }

    private void CancelDiveWarn(bool keepSite = false)
    {
        if (_divePrepared && !keepSite)
        {
            host.EndDiveSite(_body);
            _divePrepared = false;
        }
        if (_diveWarn is not { } warn) return;
        _diveWarn = null;
        if (warn.Signed && !_body.IsNone)
        {
            host.Does(new(DragonDoes.Bomb, DragonPhase.Over, _body, World(warn.Spot), Vector3.Transform(Vector3.UnitZ, HuntWay.Level(warn.Yaw)), HuntNumbers.DiveWide));
        }
    }

    private WorldPosition? _diveRim;
    private double _diveCheckRim, _diveRimAt;

    // Remember one measured exit for this crater. A fresh obstruction or a change of height
    // rules it out immediately. Only an unanswered check may use the last half second.
    private WorldPosition? CheckExit(OwnDive dive, Vector3 offset)
    {
        var far = Math.Max(OwnDive.RimAhead(dive.Size), HuntGround.DiveWide / 2 + 1);
        var above = World(dive.Spot + dive.Ahead * far + offset + Vector3.UnitY * 6);
        var last = offset == Vector3.Zero && _clock - _diveRimAt <= 0.5 ? _diveRim : null;
        var ground = host.Ground(above);
        if ((ground ?? last?.Y - 0.25) is not { } y) return null;
        var safe = above with { Y = y + 0.25 };
        var risk = RiskAt(safe with { Y = y }, out _);
        var deadly = host.DiveDeadly(safe);
        var clear = host.Clear(safe, safe with { Y = y + 2.5 });
        if (Math.Abs(y - World(dive.Spot).Y) > OwnDive.MaxRimStep * dive.Size ||
            risk is DiveRisk.Water or DiveRisk.Tar or DiveRisk.Shroud || deadly == true || clear == false)
        {
            if (offset == Vector3.Zero) _diveRim = null;
            return null;
        }
        if (ground is null || risk == DiveRisk.Unknown || deadly is null || clear is null)
            return last is { } old && Math.Abs(old.Y - safe.Y) < 0.05 ? old : null;
        if (offset == Vector3.Zero) (_diveRim, _diveRimAt) = (safe, _clock);
        return safe;
    }

    // Only for a living rider who is actually at the hole. Never take somebody back from a portal or respawn.
    private void SaveFromHole(OwnDive dive)
    {
        var side = new Vector3(dive.Ahead.Z, 0, -dive.Ahead.X);
        foreach (var offset in new[] { Vector3.Zero, 2 * side, -2 * side, 2 * dive.Ahead })
        {
            if (CheckExit(dive, offset) is not { } safe) continue;
            host.SaveRider(Rider, World(dive.Spot), safe);
            return;
        }
    }

    /// <summary>Cleans up any active dive warning, committed dive, or camera pullback on dismount, death, disconnect, or removal.</summary>
    private void CancelDive()
    {
        CancelDiveWarn();
        if (_dive is { } dive)
        {
            host.EndDiveSite(_body);
            if (!dive.Struck && dive.Kind is OwnDiveKind.Crater or OwnDiveKind.Whole && !_body.IsNone)
                host.Does(new(DragonDoes.Bomb, DragonPhase.Over, _body, World(dive.Spot), dive.Ahead, HuntNumbers.DiveWide));
            // Refresh _way from her level facing so OwnPhase.Goes climbs safely away instead of keeping pre-dive downward velocity.
            var level = HuntWay.Level(dive.Yaw);
            _way = new OwnWay(Vector3.Transform(Vector3.UnitZ, level) * (float)OwnNumbers.Glides + Vector3.UnitY * 10, level, clips);
        }
        if (_diveView && _given) host.Dives(Rider, false);
        (_diveLevel, _diveFloor, _diveLookAt) = (false, null, 0);
        (_dive, _diveView, _diveFrom, _divePullOut, _divePullHeight) = (null, false, null, 0, null);
    }
}
