// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class HomeLife
{
    // ---- daytime yard strolling constants
    internal const double RainLastsSeconds = 20.0;
    internal const double DryClearsSeconds = 10.0;
    internal const double TiredReturnBelow = 0.35;
    internal const double RestedWanderAbove = 0.50;
    internal const double PlayerYieldDistance = 2.0;
    internal const double YieldCooldownSeconds = 4.0;
    internal const double OwnerGreetMinDistance = 2.4;
    internal const double OwnerGreetMaxDistance = 7.5;
    internal const double OwnerGreetStopDistance = 2.5;
    internal const double OwnerGreetCooldownSeconds = 45.0;
    internal const double AnimalSeparation = 2.4;
    internal const double WaitingReturnRetrySeconds = 10.0;
    internal const int MaxReturnDetours = 3;
    internal const int YardChecksPerTick = 8;
    internal const int YardChecksPerSecond = 32;

    // One budget for planning, retries, actual steps and turns, independent of server frame rate.
    private double _yardChecksLeft = YardChecksPerTick;

    private bool TakeYardCheck()
    {
        if (_yardChecksLeft < 1) return false;
        _yardChecksLeft--;
        return true;
    }

    private bool TakeDragonCheck(LiveHomeBody live)
    {
        if (_dragonChecksLeft <= 0) return false;
        if ((live.WasWandering || (live.Place.WandersAtHome && _host.Rules.MountsMayWanderAtHome)) && !TakeYardCheck())
            return false;
        _dragonChecksLeft--;
        return true;
    }

    private static bool IsYardWalkRoutine(HomeRoutine routine) =>
        routine is HomeRoutine.Strolling or HomeRoutine.YieldingToPlayer or HomeRoutine.GreetingOwner;

    private static bool IsTiredForYard(CareRecord? care, in CareRules careRules, bool wasTired)
    {
        if (!careRules.Enabled || !careRules.NeedRest || care is null || care.HasRunAway) return false;
        var rest = care.ToNeeds().Rest;
        return wasTired ? rest < RestedWanderAbove : rest < TiredReturnBelow;
    }

    private void UpdateYardWeather(LiveHomeBody live, double seconds)
    {
        if (live.NextWeatherCheck <= _clock)
        {
            live.NextWeatherCheck = _clock + 2.0;
            live.RainingNow = _host.IsRainingAt(live.At);
        }
        if (live.RainingNow)
        {
            live.RainSeconds += seconds;
            live.DrySeconds = 0;
            if (live.RainSeconds >= RainLastsSeconds) live.LastingRain = true;
        }
        else
        {
            live.DrySeconds += seconds;
            live.RainSeconds = 0;
            if (live.DrySeconds >= DryClearsSeconds) live.LastingRain = false;
        }
    }

    /// <summary>
    /// Handles all daytime yard strolling, sun-resting, player yielding, owner greeting, and weather/tired/toggle-off
    /// returns. Returns true when this tick's routine decision was handled here; false falls through to standard care/idle.
    /// </summary>
    private bool HandleYardRoutine(LiveHomeBody live, double seconds, CareRecord? care, HorseRules horseRules, in CareRules careRules,
        IReadOnlyList<WorldPosition> players, double nearestPlayer, bool canLie, bool atBed, bool isNight, double dragonSize)
    {
        var wanderAllowed = horseRules.MountsMayWanderAtHome && live.Place.WandersAtHome;
        if (!wanderAllowed && !live.WasWandering && !IsYardWalkRoutine(live.Routine) &&
            live.Routine is not (HomeRoutine.WaitingToReturn or HomeRoutine.SunResting or HomeRoutine.YardSoloAct)) return false;
        if (wanderAllowed) UpdateYardWeather(live, seconds);
        live.WasTiredForYard = IsTiredForYard(care, careRules, live.WasTiredForYard);

        var radius = Math.Clamp(horseRules.HomeWanderMeters, 5.0, 40.0);
        var outside = Flat.Of(live.At).To(Flat.Of(live.Place.Position)) > radius;
        var shouldBeIn = !wanderAllowed || isNight || live.LastingRain || live.WasTiredForYard || outside;

        // Waiting to return after a blocked path: retry walking back periodically; ONLY reset out of sight!
        if (live.Routine == HomeRoutine.WaitingToReturn)
        {
            if (!shouldBeIn && wanderAllowed)
            {
                live.ReturnDetours = 0;
                SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(3.0, 8.0), canLie);
                return true;
            }
            if (atBed)
            {
                live.WasWandering = false;
                live.ReturnDetours = 0;
                SetRoutine(live, isNight && nearestPlayer >= WakePlayerDistance ? (canLie ? HomeRoutine.Sleeping : HomeRoutine.Napping) : HomeRoutine.Standing,
                    live.Dice.Between(5.0, 12.0), canLie);
                return true;
            }
            if (!IsInView(live, players))
            {
                Despawn(live);
                return true;
            }
            if (live.Timer <= 0)
            {
                live.ReturnDetours = 0;
                WalkBackToBed(live, dragonSize);
            }
            return true;
        }

        // Active solo yard act (roll -> yard_shake, scratch, stretch, play, bask, clean): finishes or cancels cleanly on rain/night/close player.
        if (live.Routine == HomeRoutine.YardSoloAct)
        {
            if (shouldBeIn || nearestPlayer < PlayerYieldDistance || (!live.IsTransitioning && live.Timer <= 0))
            {
                live.PendingClips.Clear();
                live.ActiveClip = null;
                live.ActiveClipLeft = 0;
                if (shouldBeIn && !atBed) WalkBackToBed(live, dragonSize);
                else SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(3.0, 8.0), canLie);
            }
            return true;
        }

        // Active sun-resting in the yard: wakes quickly for players, rain, night, tired, or armor change.
        if (live.Routine == HomeRoutine.SunResting)
        {
            if (nearestPlayer < WakePlayerDistance || shouldBeIn || !canLie || live.RainingNow)
            {
                if (shouldBeIn && !atBed) WalkBackToBed(live, dragonSize);
                else SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(3.0, 8.0), canLie, quickWake: true);
                return true;
            }
            if (live.Timer <= 0)
                SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(3.0, 7.0), canLie);
            return true;
        }

        // Active step-aside for a player.
        if (live.Routine == HomeRoutine.YieldingToPlayer)
        {
            if (live.IsTransitioning) return true;
            if (!live.IsDragon) AdvanceMountWaypoints(live, live.TargetPoint);
            var arrived = Flat.Of(live.At).To(Flat.Of(live.TargetPoint)) <= (live.IsDragon ? DragonHome.ArriveDistance * dragonSize : 1.0);
            var stuck = live.IsDragon ? live.DragonWalkStuck : live.Mind.Goal is null;
            if (arrived || stuck || live.Timer <= 0)
            {
                live.Waypoints = null;
                live.DragonCorners = null;
                if (shouldBeIn && !atBed) WalkBackToBed(live, dragonSize);
                else SetRoutine(live, HomeRoutine.Looking, live.Dice.Between(3.0, 7.0), canLie);
            }
            return true;
        }

        // Active owner greeting (walking partway up to owner, then facing them calmly).
        if (live.Routine == HomeRoutine.GreetingOwner)
        {
            if (live.IsTransitioning) return true;
            if (shouldBeIn)
            {
                if (!atBed) WalkBackToBed(live, dragonSize);
                else SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(3.0, 7.0), canLie);
                return true;
            }
            var ownerPlayer = _host.OwnerPlayerOf(live.Owner);
            var ownerPos = !ownerPlayer.IsNone ? _host.PositionOf(ownerPlayer) : null;
            if (ownerPos is null || !OnSameLevel(live.At, ownerPos.Value) || live.At.DistanceTo(ownerPos.Value) > OwnerGreetMaxDistance + 4.0)
            {
                live.Waypoints = null;
                live.DragonCorners = null;
                SetRoutine(live, HomeRoutine.Standing, live.Dice.Between(3.0, 7.0), canLie);
                return true;
            }
            if (!live.IsDragon) AdvanceMountWaypoints(live, live.TargetPoint);
            var distOwner = Flat.Of(live.At).To(Flat.Of(ownerPos.Value));
            var distGoal = Flat.Of(live.At).To(Flat.Of(live.TargetPoint));
            var reached = distOwner <= OwnerGreetStopDistance || distGoal <= (live.IsDragon ? DragonHome.ArriveDistance * dragonSize : 1.0);
            var stuck = live.IsDragon ? live.DragonWalkStuck : live.Mind.Goal is null;
            if (reached || stuck || live.Timer <= 0)
            {
                live.Waypoints = null;
                live.DragonCorners = null;
                live.Routine = HomeRoutine.Looking;
                live.Timer = live.Dice.Between(3.5, 6.0);
                live.Mind.Do(WildMood.Looking, live.Timer, act: live.Mount.Wild?.Acts.Look, faces: Flat.Of(ownerPos.Value));
            }
            return true;
        }

        // Active yard stroll walk.
        if (live.Routine == HomeRoutine.Strolling)
        {
            if (live.IsTransitioning) return true;
            if (shouldBeIn)
            {
                WalkBackToBed(live, dragonSize);
                return true;
            }
            // Players come first: step aside if someone walks straight into us.
            if (TryYieldToClosePlayer(live, players, radius, dragonSize)) return true;

            if (!live.IsDragon) AdvanceMountWaypoints(live, live.TargetPoint);
            var arrived = Flat.Of(live.At).To(Flat.Of(live.TargetPoint)) <= (live.IsDragon ? DragonHome.ArriveDistance * dragonSize : 1.2);
            var stuck = live.IsDragon ? live.DragonWalkStuck : live.Mind.Goal is null;
            if (arrived || stuck || live.Timer <= 0)
            {
                live.Waypoints = null;
                live.DragonCorners = null;
                FinishStrollStop(live, radius, dragonSize, horseRules, canLie, players, nearestPlayer);
            }
            return true;
        }

        // Skip interfering with trough visits, returns, sleeping, or transitions.
        if (live.Routine is HomeRoutine.WalkToFeed or HomeRoutine.WalkToWater or HomeRoutine.EatingAtTrough
            or HomeRoutine.EatingAtPlace or HomeRoutine.DrinkingAtTrough or HomeRoutine.DrinkingAtPlace
            or HomeRoutine.ReturningToBed or HomeRoutine.Sleeping || live.IsTransitioning)
            return false;

        // If out in the yard and conditions say return home (rain, tired, switch off, night with delay elapsed): walk back!
        if (!atBed && shouldBeIn)
        {
            if (!isNight || live.LastingRain || live.WasTiredForYard || !wanderAllowed || outside)
            {
                WalkBackToBed(live, dragonSize);
                return true;
            }
            if (live.NightDelay > 0)
            {
                live.NightDelay -= seconds;
                return true;
            }
            WalkBackToBed(live, dragonSize);
            return true;
        }

        // Players come first even while standing/grazing out in the yard (never block a doorway or path for long).
        if (!atBed && wanderAllowed && !shouldBeIn && TryYieldToClosePlayer(live, players, radius, dragonSize))
            return true;

        // Owner approaches a calm awake wandering mount: lift head and sometimes walk partway up to greet them!
        if (!shouldBeIn && TryGreetOwner(live, radius, dragonSize, players))
            return true;

        // While at home and wandering is allowed by day, count down staggered morning delay before leaving place.
        if (shouldBeIn)
        {
            if (atBed) live.WasWandering = false;
            if (live.WanderDelay <= 0)
                live.WanderDelay = live.Dice.Between(3.0, 22.0);
            return false;
        }

        if (atBed && live.WanderDelay > 0)
        {
            live.WanderDelay -= seconds;
            return false;
        }

        // Don't override hungry/thirsty trough visits — let care take priority when a trough is wanted.
        if (careRules.Enabled && care is { HasRunAway: false } && _clock >= live.TroughCooldownUntil)
        {
            var needs = care.ToNeeds();
            if ((!care.TakingMeal && needs.WantsTroughFood(careRules)) || needs.WantsTroughWater(careRules))
                return false;
        }

        // Ready for next yard activity when current stop timer runs out!
        if (live.Timer > 0) return false;

        // Pick whether to stroll to a new spot, graze/look here, or occasionally lie in the sun.
        var roll = live.Dice.Share();
        if (atBed || roll < 0.58)
        {
            if (TryStartStroll(live, radius, players, dragonSize))
                return true;
            // Could not find a clear spot this tick (budget busy or tight yard): wait briefly before retrying.
            live.Timer = live.Dice.Between(3.0, 7.0);
            return false;
        }

        if (roll < 0.72 && TryStartSoloYardAct(live, radius, dragonSize, horseRules, players))
            return true;

        if (roll < 0.80 && canLie && !live.RainingNow && nearestPlayer >= WakePlayerDistance && !live.IsDragon && CanPlay(live, "bed_rest"))
        {
            live.Routine = HomeRoutine.SunResting;
            live.Timer = live.Dice.Between(12.0, 26.0);
            TransitionPosture(live, HomePosture.BedRest);
            live.Timer += PendingDuration(live);
            live.Mind.Do(WildMood.Looking, live.Timer);
            return true;
        }

        var idleNext = roll < 0.88 ? HomeRoutine.Grazing : HomeRoutine.Looking;
        SetRoutine(live, idleNext, live.Dice.Between(6.0, 14.0), canLie);
        return true;
    }

    private void FinishStrollStop(LiveHomeBody live, double radius, double dragonSize, HorseRules horseRules, bool canLie, IReadOnlyList<WorldPosition> players, double nearestPlayer)
    {
        var roll = live.Dice.Share();
        if (roll < 0.28 && TryStartSoloYardAct(live, radius, dragonSize, horseRules, players))
            return;
        if (roll < 0.42 && canLie && !live.RainingNow && nearestPlayer >= WakePlayerDistance && !live.IsDragon && CanPlay(live, "bed_rest"))
        {
            live.Routine = HomeRoutine.SunResting;
            live.Timer = live.Dice.Between(12.0, 24.0);
            TransitionPosture(live, HomePosture.BedRest);
            live.Timer += PendingDuration(live);
            live.Mind.Do(WildMood.Looking, live.Timer);
            return;
        }
        var next = roll < 0.55 ? HomeRoutine.Grazing
            : roll < 0.82 ? HomeRoutine.Looking
            : HomeRoutine.Standing;
        SetRoutine(live, next, live.Dice.Between(5.0, 13.0), canLie);
    }

    private bool TryStartStroll(LiveHomeBody live, double radius, IReadOnlyList<WorldPosition> players, double dragonSize)
    {
        var origin = Flat.Of(live.Place.Position);
        var current = Flat.Of(live.At);
        var minDist = live.IsDragon ? Math.Max(9.5 * dragonSize, 4.0) : 2.5;
        if (live.IsDragon && radius < minDist + 1.5) return false;

        for (var attempt = 0; attempt < 4; attempt++)
        {
            if (_yardChecksLeft < 1 || (live.IsDragon && _dragonChecksLeft <= 0)) return false;
            var angle = live.Dice.Between(0.0, 360.0);
            // Prefer gentle local hops from current spot, clamped inside wander radius of place.
            var hop = live.IsDragon ? live.Dice.Between(minDist, radius) : live.Dice.Between(3.0, Math.Min(radius, 11.0));
            var basePoint = live.IsDragon || current.To(origin) > radius * 0.75 ? origin : current;
            var candFlat = basePoint.Along(angle, hop);
            if (candFlat.To(origin) > radius)
                candFlat = origin.Along(origin.Toward(candFlat), live.Dice.Between(minDist, radius));
            if (candFlat.To(current) < 2.2) continue;

            var cand = new WorldPosition(candFlat.X, live.Place.Position.Y, candFlat.Z);
            if (!_host.IsInsideBase(live.Place.BaseId, cand)) continue;
            if (IsInsideAnyStallInterior(candFlat, live.Place)) continue;
            if (!IsSpotClearOfOthers(live, cand, players, live.IsDragon ? DragonHome.BystanderClearance * dragonSize : AnimalSeparation)) continue;

            if (live.IsDragon)
            {
                if (DragonHome.CrossesRoostObstacles(live.Place, candFlat, candFlat, dragonSize)) continue;
                var lookYaw = current.Toward(candFlat);
                if (!IsDragonSpotFree(live, cand, lookYaw, dragonSize, players)) continue;
                var route = DragonHome.RoostWaypoints(live.Place, current, candFlat, dragonSize, returning: false);
                var first = route.Count > 0 ? route[0] : candFlat;
                var probeDist = Math.Min(current.To(first), DragonHome.WalkLookAhead * dragonSize);
                if (probeDist > DragonHome.ArriveDistance * dragonSize &&
                    !CanStep(live, current.Toward(first), probeDist, dragonSize, players, planning: true))
                    continue;
                live.TargetTrough = Guid.Empty;
                live.TargetPoint = cand;
                live.TargetLookAt = cand;
                live.WasWandering = true;
                live.DragonBlockedFor = 0;
                live.DragonWalkStuck = false;
                TransitionPosture(live, HomePosture.Standing);
                live.Routine = HomeRoutine.Strolling;
                StartDragonRoute(live, cand, dragonSize);
                return true;
            }
            else
            {
                var wp = StallWaypoints(live.Place, current, candFlat, live.SlotSide, returning: false);
                var first = wp.Count > 0 ? wp[0] : candFlat;
                var stepYaw = current.Toward(first);
                var stepDist = Math.Min(current.To(first), WildNumbers.Stride);
                var probe = ProbeYardStep(live, stepYaw, stepDist, radius, enforceRadius: true, players, ignorePlayer: null);
                if (probe != Probe.Yes) continue;

                live.TargetTrough = Guid.Empty;
                live.TargetPoint = cand;
                live.TargetLookAt = cand;
                live.WasWandering = true;
                TransitionPosture(live, HomePosture.Standing);
                StartMountWalk(live, cand, HomeRoutine.Strolling, returning: false);
                return true;
            }
        }
        return false;
    }

    private bool TryYieldToClosePlayer(LiveHomeBody live, IReadOnlyList<WorldPosition> players, double radius, double dragonSize)
    {
        if (_clock < live.YieldCooldownUntil || players.Count == 0) return false;
        var pos = Flat.Of(live.At);
        var yieldDist = live.IsDragon ? Math.Max(PlayerYieldDistance, DragonHome.BystanderClearance * dragonSize * 0.75) : PlayerYieldDistance;
        WorldPosition? closest = null;
        var best = yieldDist;
        for (var i = 0; i < players.Count; i++)
        {
            if (!OnSameLevel(live.At, players[i])) continue;
            var d = live.At.DistanceTo(players[i]);
            if (d < best) (best, closest) = (d, players[i]);
        }
        if (closest is not { } who) return false;

        live.YieldCooldownUntil = _clock + YieldCooldownSeconds;
        var awayYaw = Flat.Of(who).Toward(pos);
        if (pos.To(Flat.Of(who)) < 0.05) awayYaw = live.Yaw;
        ReadOnlySpan<double> offsets = [65, -65, 0, 110, -110];
        var origin = Flat.Of(live.Place.Position);
        var stepDist = live.IsDragon ? Math.Max(3.2 * dragonSize, 2.5) : 2.6;

        foreach (var off in offsets)
        {
            var dir = WrapYaw(awayYaw + off);
            var goalFlat = pos.Along(dir, stepDist);
            if (goalFlat.To(origin) > radius) continue;
            var goal = new WorldPosition(goalFlat.X, live.At.Y, goalFlat.Z);
            if (!_host.IsInsideBase(live.Place.BaseId, goal)) continue;
            if (IsInsideAnyStallInterior(goalFlat, live.Place)) continue;

            if (live.IsDragon)
            {
                if (!IsDragonSpotFree(live, goal, dir, dragonSize, players)) continue;
                live.TargetTrough = Guid.Empty;
                live.TargetPoint = goal;
                live.TargetLookAt = goal;
                live.DragonBlockedFor = 0;
                live.DragonWalkStuck = false;
                TransitionPosture(live, HomePosture.Standing);
                live.Routine = HomeRoutine.YieldingToPlayer;
                StartDragonRoute(live, goal, dragonSize);
                live.Timer = Math.Min(live.Timer, 10.0);
                return true;
            }
            else
            {
                if (ProbeYardStep(live, dir, Math.Min(stepDist, WildNumbers.Stride), radius, enforceRadius: true, players, ignorePlayer: who) != Probe.Yes)
                    continue;
                live.TargetTrough = Guid.Empty;
                live.TargetPoint = goal;
                live.TargetLookAt = goal;
                TransitionPosture(live, HomePosture.Standing);
                live.Routine = HomeRoutine.YieldingToPlayer;
                live.Waypoints = null;
                live.Timer = 6.0;
                live.Mind.Do(WildMood.Wandering, live.Timer, goal: goalFlat, pace: WildPace.Walk);
                return true;
            }
        }
        return false;
    }

    private bool TryGreetOwner(LiveHomeBody live, double radius, double dragonSize, IReadOnlyList<WorldPosition> players)
    {
        if (_clock < live.OwnerGreetCooldownUntil) return false;
        var ownerPlayer = _host.OwnerPlayerOf(live.Owner);
        if (ownerPlayer.IsNone || _host.PositionOf(ownerPlayer) is not { } ownerPos) return false;
        if (!OnSameLevel(live.At, ownerPos)) return false;

        var pos = Flat.Of(live.At);
        var ownerFlat = Flat.Of(ownerPos);
        var flatDist = pos.To(ownerFlat);
        var dist = live.At.DistanceTo(ownerPos);
        var maxDist = live.IsDragon ? Math.Max(OwnerGreetMaxDistance, DragonHome.SnoutAhead(dragonSize) + 2.2) : OwnerGreetMaxDistance;
        if (flatDist < OwnerGreetMinDistance || dist > maxDist) return false;

        var towardOwner = pos.Toward(ownerFlat);
        if (live.IsDragon)
        {
            var snoutTarget = DragonHome.SnoutAhead(dragonSize) + 0.3;
            if (pos.Along(live.Yaw, snoutTarget).To(ownerFlat) <= 1.2 &&
                Math.Abs(ownerPos.Y - live.At.Y) <= 1.0 &&
                CanPlayYardClip(live, "sniff_low"))
            {
                live.OwnerGreetCooldownUntil = _clock + OwnerGreetCooldownSeconds;
                var sec = DragonHome.YardDurationOf("sniff_low");
                TransitionPosture(live, HomePosture.Standing);
                live.Routine = HomeRoutine.YardSoloAct;
                live.PendingClips.Clear();
                live.ActiveClip = "sniff_low";
                live.ActiveRole = HomeClipRole.Transition;
                live.ActiveNoCut = false;
                live.ActiveClipLeft = sec;
                live.Timer = sec;
                return true;
            }
            return false;
        }

        live.OwnerGreetCooldownUntil = _clock + OwnerGreetCooldownSeconds;

        // Sometimes walk partway up to greet them (non-dragon out in the yard, clear path inside radius & base).
        if (flatDist > OwnerGreetStopDistance + 0.8 && live.Dice.Share() < 0.55)
        {
            var goalFlat = ownerFlat.Along(WrapYaw(towardOwner + 180.0), OwnerGreetStopDistance);
            var goal = new WorldPosition(goalFlat.X, live.At.Y, goalFlat.Z);
            if (goalFlat.To(Flat.Of(live.Place.Position)) <= radius &&
                _host.IsInsideBase(live.Place.BaseId, goal) &&
                !IsInsideAnyStallInterior(goalFlat, live.Place) &&
                ProbeYardStep(live, towardOwner, Math.Min(pos.To(goalFlat), WildNumbers.Stride), radius, enforceRadius: true, players, ignorePlayer: ownerPos) == Probe.Yes)
            {
                live.TargetTrough = Guid.Empty;
                live.TargetPoint = goal;
                live.TargetLookAt = ownerPos;
                live.WasWandering = true;
                TransitionPosture(live, HomePosture.Standing);
                StartMountWalk(live, goal, HomeRoutine.GreetingOwner, returning: false);
                live.Timer = Math.Min(live.Timer, 10.0);
                return true;
            }
        }

        // Otherwise lift head and face the owner warmly right where it stands.
        TransitionPosture(live, HomePosture.Standing);
        live.Routine = HomeRoutine.Looking;
        live.Timer = live.Dice.Between(4.0, 7.0);
        live.Mind.Do(WildMood.Looking, live.Timer, act: live.Mount.Wild?.Acts.Look, faces: ownerFlat);
        return true;
    }

    /// <summary>
    /// Handles a blocked return path for a wandering mount: first tries up to <see cref="MaxReturnDetours"/> alternate
    /// detour routes; if still unable to get home, waits calmly while anyone sees it and ONLY resets when out of view.
    /// </summary>
    private void HandleBlockedYardReturn(LiveHomeBody live, IReadOnlyList<WorldPosition> players, double dragonSize, double radius)
    {
        var bedPos = BedRestPoint(live.Place, live.Mount);
        while (live.ReturnDetours < MaxReturnDetours)
        {
            live.ReturnDetours++;
            var pos = Flat.Of(live.At);
            var toBed = pos.Toward(Flat.Of(bedPos));
            var side = (live.ReturnDetours % 2 == 1 ? 1.0 : -1.0) * (live.SlotSide >= 0 ? 1.0 : -1.0);
            var dist = Math.Min(3.5 + live.ReturnDetours * 1.8, radius * 0.65);
            var detourFlat = pos.Along(WrapYaw(toBed + side * 70.0), dist);
            if (detourFlat.To(Flat.Of(live.Place.Position)) > radius) continue;
            var detourPos = new WorldPosition(detourFlat.X, live.At.Y, detourFlat.Z);
            if (_host.IsInsideBase(live.Place.BaseId, detourPos))
            {
                if (live.IsDragon)
                {
                    live.DragonBlockedFor = 0;
                    live.DragonWalkStuck = false;
                    StartDragonRoute(live, bedPos, dragonSize);
                    live.DragonCorners = live.DragonCorners is { } existing
                        ? new Queue<Flat>(existing.Prepend(detourFlat))
                        : new Queue<Flat>([detourFlat]);
                    return;
                }
                else
                {
                    var wp = StallWaypoints(live.Place, detourFlat, Flat.Of(bedPos), live.SlotSide, returning: true);
                    live.Waypoints = new Queue<Flat>(wp.Prepend(detourFlat));
                    live.Timer = 20.0 + wp.Count * 6.0;
                    live.Mind.Do(WildMood.Wandering, live.Timer, goal: live.Waypoints.Peek(), pace: WildPace.Walk);
                    return;
                }
            }
        }

        // Still cannot get home: NEVER teleport in view! Wait calmly until nobody sees it, retrying periodically.
        if (!IsInView(live, players))
        {
            Despawn(live);
            return;
        }
        live.Waypoints = null;
        live.DragonCorners = null;
        live.Routine = HomeRoutine.WaitingToReturn;
        live.Timer = WaitingReturnRetrySeconds;
        live.Mind.Do(WildMood.Looking, WaitingReturnRetrySeconds, faces: Flat.Of(bedPos));
    }

    // WildWalk reuses a terrain probe over several steps. A player or another mount,
    // including a partner in a chase, may have entered that path since the last probe.
    private WildStep GuardYardStep(LiveHomeBody live, WildStep step, double seconds, double radius, IReadOnlyList<WorldPosition> players)
    {
        if (step.Speed == 0) return step;
        var from = Flat.Of(live.At);
        var to = from.Along(step.Way, step.Speed * seconds);
        if (WithinYard(live, from, to, radius) && YardPathFree(live, from, to, players, null)) return step;
        live.Walk.Waits();
        live.Mind.Goal = null;
        return new WildStep(live.Yaw, live.Yaw, 0, HorseClips.IdleId, 0);
    }

    private bool YardPathFree(LiveHomeBody live, Flat start, Flat end, IReadOnlyList<WorldPosition> players, WorldPosition? ignorePlayer)
    {
        foreach (var other in _byPlace.Values)
            if (other != live && !other.Body.IsNone && OnSameLevel(live.At, other.At) && Approaches(start, end, Flat.Of(other.At), AnimalSeparation * 0.85))
                return false;
        var others = OtherMounts;
        for (var i = 0; i < others.Count; i++)
            if (OnSameLevel(live.At, others[i]) && Approaches(start, end, Flat.Of(others[i]), AnimalSeparation * 0.85))
                return false;
        for (var i = 0; i < players.Count; i++)
        {
            if (!OnSameLevel(live.At, players[i])) continue;
            if (ignorePlayer is { } ign && players[i].DistanceTo(ign) < 0.25) continue;
            if (Approaches(start, end, Flat.Of(players[i]), 1.35))
                return false;
        }
        return true;
    }

    private Probe ProbeYardStep(LiveHomeBody live, double yaw, double distance, double wanderRadius, bool enforceRadius,
        IReadOnlyList<WorldPosition> players, WorldPosition? ignorePlayer, bool finalApproach = false,
        double behind = 0)
    {
        if (distance == 0 && behind > 0)
        {
            yaw = WrapYaw(yaw + 180);
            (distance, behind) = (behind, 0);
        }
        var start = Flat.Of(live.At).Along(yaw, -behind);
        var origin = new WorldPosition(start.X, live.At.Y, start.Z);
        if (behind > 0 && (start.To(Flat.Of(live.Place.Position)) > wanderRadius || !_host.IsInsideBase(live.Place.BaseId, origin)))
            return Probe.No;
        distance += behind;
        var end = start.Along(yaw, distance);
        if (enforceRadius && !WithinYard(live, start, end, wanderRadius))
            return Probe.No;
        var endPos = new WorldPosition(end.X, live.At.Y, end.Z);
        if (!_host.IsInsideBase(live.Place.BaseId, endPos))
            return Probe.No;

        if (!YardPathFree(live, start, end, players, ignorePlayer)) return Probe.No;

        // The last approach is straight and short. A clear placement covers the rest of that
        // segment for a fraction of a second. Recheck all moving obstacles above on every tick.
        var seen = live.ApproachClear;
        if (finalApproach && _clock < seen.Until && seen.Goal.To(end) < 0.01 &&
            distance <= seen.Distance && Math.Abs(AngleDelta(seen.Yaw, yaw)) < 1.0) return Probe.Yes;
        if (!TakeYardCheck()) return Probe.Later;
        var result = _host.YardStepClear(origin, yaw, distance, live.Mount, live.Body, live.Place.LiveEntity);
        if (finalApproach)
            live.ApproachClear = result == Probe.Yes ? (end, yaw, distance, _clock + DragonProbeInterval) : default;
        return result;
    }

    // The server can shrink a yard while a mount is out. Allow it to come back inside.
    private static bool WithinYard(LiveHomeBody live, Flat start, Flat end, double radius)
    {
        var origin = Flat.Of(live.Place.Position);
        return end.To(origin) <= Math.Max(radius, start.To(origin));
    }

    private bool IsSpotClearOfOthers(LiveHomeBody live, WorldPosition spot, IReadOnlyList<WorldPosition> players, double clearance)
    {
        var flat = Flat.Of(spot);
        for (var i = 0; i < players.Count; i++)
            if (OnSameLevel(spot, players[i]) && flat.To(Flat.Of(players[i])) < clearance) return false;
        foreach (var other in _byPlace.Values)
            if (other != live && !other.Body.IsNone && OnSameLevel(spot, other.At) && flat.To(Flat.Of(other.At)) < clearance) return false;
        var others = OtherMounts;
        for (var i = 0; i < others.Count; i++)
            if (OnSameLevel(spot, others[i]) && flat.To(Flat.Of(others[i])) < clearance) return false;
        return true;
    }

    private bool IsInsideAnyStallInterior(Flat spot, PlaceEntry ownPlace)
    {
        if (ownPlace.Kind == StablePieceKind.Stall)
        {
            var (lx, lz) = WorldToPlaceLocal(ownPlace, spot);
            if (Math.Abs(lx) < 2.3 && lz is > -2.8 and < 2.7) return true;
        }
        foreach (var other in _byPlace.Values)
        {
            if (other.Place == ownPlace || other.Place.Kind != StablePieceKind.Stall) continue;
            var (lx, lz) = WorldToPlaceLocal(other.Place, spot);
            if (Math.Abs(lx) < 2.3 && lz is > -2.8 and < 2.7) return true;
        }
        return false;
    }
}
