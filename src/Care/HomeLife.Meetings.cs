// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal enum YardMeetingPhase : byte { Approaching, Acting, Trotting, Looking }

internal sealed class YardMeeting
{
    internal HomeLife.LiveHomeBody First { get; }
    internal HomeLife.LiveHomeBody Second { get; }
    internal YardMeetingSpec? Spec { get; }
    internal bool IsRoostVisit { get; }
    internal YardMeetingPhase Phase { get; set; }
    internal WorldPosition FirstSpot { get; set; }
    internal WorldPosition SecondSpot { get; set; }
    internal double FirstYaw { get; set; }
    internal double SecondYaw { get; set; }
    internal double Elapsed { get; set; }
    internal double PhaseLimit { get; set; }
    internal bool FirstClipStarted { get; set; }
    internal bool SecondClipStarted { get; set; }
    internal double SecondDelay { get; }
    internal double FirstTotalDuration { get; set; }
    internal double SecondTotalDuration { get; set; }
    internal string? FirstCurrentClip { get; set; }
    internal string? SecondCurrentClip { get; set; }
    internal double FirstClipElapsed { get; set; }
    internal double SecondClipElapsed { get; set; }
    internal bool SecondBackingOff { get; set; }
    internal double FirstClearUntil { get; set; }
    internal WorldPosition TrotGoal { get; set; }
    internal double TrotRemaining { get; set; }
    internal WorldPosition Midpoint => new(
        (First.At.X + Second.At.X) * 0.5,
        (First.At.Y + Second.At.Y) * 0.5,
        (First.At.Z + Second.At.Z) * 0.5);

    internal YardMeeting(HomeLife.LiveHomeBody first, HomeLife.LiveHomeBody second, YardMeetingSpec? spec, bool isRoostVisit, double? secondDelay = null)
    {
        First = first;
        Second = second;
        Spec = spec;
        IsRoostVisit = isRoostVisit;
        SecondDelay = secondDelay ?? spec?.SecondDelay ?? 0;
    }

    internal HomeLife.LiveHomeBody PartnerOf(HomeLife.LiveHomeBody one) => one == First ? Second : First;
}

internal sealed partial class HomeLife
{
    internal const int MaxPairsPerPlayer = 3;
    internal const double MeetingScanEvery = 1.5;
    internal const double MeetingDetectRadius = 12.0;
    internal const double MeetingCooldownSeconds = 22.0;
    internal const double MeetingApproachTimeout = 14.0;
    internal const double MeetingSpotTolerance = 0.045;
    internal const double MeetingAngleTolerance = 2.0;

    private readonly List<YardMeeting> _meetings = [];
    private double _nextMeetingScan;

    internal IReadOnlyList<YardMeeting> ActiveMeetings => _meetings;
    /// <summary>Optional test override for wired dragon yard clips (defaults to <see cref="DragonHome.YardWired"/>).</summary>
    internal IReadOnlySet<string>? DragonYardClipsWired { get; set; }
    /// <summary>Optional deterministic meeting selector for unit tests.</summary>
    internal Func<LiveHomeBody, LiveHomeBody, IReadOnlyList<(LiveHomeBody First, LiveHomeBody Second, YardMeetingSpec Spec)>, int>? MeetingPickerForTests { get; set; }

    private static bool IsMeetingRoutine(HomeRoutine routine) =>
        routine is HomeRoutine.MeetingApproach or HomeRoutine.MeetingAct or HomeRoutine.MeetingTrot or HomeRoutine.MeetingLook;

    private bool CanPlayYardClip(LiveHomeBody live, string? clip)
    {
        if (string.IsNullOrEmpty(clip)) return false;
        if (live.IsDragon)
            return DragonHome.HasYardClip(clip) && (DragonYardClipsWired ?? DragonHome.YardWired).Contains(clip);
        return live.Mount.Yard is { } yard && yard.HasClip(clip) && _host.YardStateIdOf(live.Mount, clip) is not null;
    }

    private static double YardClipDurationOf(LiveHomeBody live, string clip) =>
        live.IsDragon ? DragonHome.YardDurationOf(clip) : live.Mount.Yard?.DurationOf(clip) ?? 0;

    /// <summary>
    /// Cancels any active meeting involving <paramref name="live"/> immediately so the partner returns calmly to
    /// <see cref="HomeRoutine.Standing"/> (<c>idle</c>, smooth 0.4 s blend) with zero jump or snap.
    /// </summary>
    internal void CancelMeeting(LiveHomeBody live, bool interrupted = true)
    {
        if (live.Meeting is not { } meeting) return;
        EndMeeting(meeting, interrupted);
    }

    private void EndMeeting(YardMeeting meeting, bool interrupted)
    {
        _meetings.Remove(meeting);
        ReleaseFromMeeting(meeting.First, interrupted);
        ReleaseFromMeeting(meeting.Second, interrupted);
    }

    private void ReleaseFromMeeting(LiveHomeBody live, bool interrupted)
    {
        if (live.Meeting is null) return;
        live.Meeting = null;
        live.ApproachClear = default;
        live.MeetingCooldownUntil = _clock + (interrupted ? 12.0 : MeetingCooldownSeconds);
        live.YardClipOverride = null;
        if (live.Body.IsNone) return;
        if (IsMeetingRoutine(live.Routine))
        {
            live.Waypoints = null;
            live.DragonCorners = null;
            live.PendingClips.Clear();
            live.ActiveClip = null;
            live.ActiveRole = HomeClipRole.Transition;
            live.ActiveNoCut = false;
            live.ActiveClipLeft = 0;
            live.Routine = HomeRoutine.Standing;
            // A basking partner must get back on its feet even if the other was called away.
            TransitionPosture(live, HomePosture.Standing, quick: interrupted);
            AdvanceClipQueue(live, 0);
            live.Timer = live.Dice.Between(4.0, 10.0);
            live.Mind.Do(WildMood.Looking, live.Timer);
        }
    }

    private static string? EffectiveArmor(LiveHomeBody live, HorseRules horseRules) =>
        horseRules.MountsWearArmorAtHome ? live.Place.Record.MountArmor : null;

    // --------------------------------------------------------------------------------------- solo yard clips

    private uint? YardStateOf(LiveHomeBody live, string clip) => clip is "bed_down" or "bed_up"
        ? _host.StateIdOf(live.Mount, clip)
        : _host.YardStateIdOf(live.Mount, clip);

    private bool CanBask(LiveHomeBody live) =>
        Armour.CanLieDownIn(live.Mount, live.ShownArmor) && CanPlay(live, "bed_down") && CanPlay(live, "bed_up") &&
        CanPlayYardClip(live, "bask_in") && CanPlayYardClip(live, "bask") && CanPlayYardClip(live, "bask_out");

    // The entry and exit are from the resting pose. Keep the two partners' queues
    // independent: their descents, neck movements and rises take different lengths of time.
    private void QueueBask(LiveHomeBody live, double seconds)
    {
        live.Posture = HomePosture.BedRest;
        live.PendingClips.Clear();
        EnqueueIfAvailable(live, "bed_down");
        live.PendingClips.Enqueue(new("bask_in", YardClipDurationOf(live, "bask_in"), HomeClipRole.Transition));
        live.PendingClips.Enqueue(new("bask", seconds > 0 ? seconds : YardClipDurationOf(live, "bask"), HomeClipRole.Transition));
        live.PendingClips.Enqueue(new("bask_out", YardClipDurationOf(live, "bask_out"), HomeClipRole.Transition));
        EnqueueIfAvailable(live, "bed_up");
        live.Timer = PendingDuration(live);
        live.Mind.Do(WildMood.Looking, live.Timer);
        live.Walk.Waits();
    }

    private bool TryStartSoloYardAct(LiveHomeBody live, double radius, double dragonSize, HorseRules horseRules, IReadOnlyList<WorldPosition> players)
    {
        if (live.IsDragon)
        {
            ReadOnlySpan<string> dragonSolo = ["stretch", "scratch"];
            List<string> ready = [];
            foreach (var name in dragonSolo)
            {
                if (!CanPlayYardClip(live, name) || DragonHome.YardDurationOf(name) <= 0) continue;
                if (name == "stretch" && (!TakeDragonCheck(live) || _host.DragonStretchClear(live.At, live.Yaw, dragonSize) != Probe.Yes)) continue;
                ready.Add(name);
            }
            if (ready.Count == 0) return false;
            var chosen = ready[(int)(live.Dice.Next() % (ulong)ready.Count)];
            var sec = DragonHome.YardDurationOf(chosen);
            live.Routine = HomeRoutine.YardSoloAct;
            live.Posture = HomePosture.Standing;
            live.PendingClips.Clear();
            live.ActiveClip = chosen;
            live.ActiveRole = HomeClipRole.Transition;
            live.ActiveNoCut = false;
            live.ActiveClipLeft = sec;
            live.Timer = sec;
            return true;
        }

        if (live.Mount.Yard is not { Solo.Count: > 0 } yard) return false;
        var armor = EffectiveArmor(live, horseRules);
        List<YardSoloSpec> candidates = [];
        var totalWeight = 0.0;
        foreach (var solo in yard.Solo)
        {
            if (!CanPlayYardClip(live, solo.Clip)) continue;
            if (solo.Clip == "bask" && (!CanBask(live) || live.RainingNow)) continue;
            if (!YardSpecs.ArmorAllows(armor, solo.BareOnly, solo.ExcludeArmor)) continue;
            candidates.Add(solo);
            totalWeight += solo.Weight;
        }
        if (candidates.Count == 0) return false;

        var pick = live.Dice.Share() * totalWeight;
        var picked = candidates[^1];
        foreach (var c in candidates)
        {
            pick -= c.Weight;
            if (pick <= 0) { picked = c; break; }
        }

        var mainDur = picked.LoopSeconds > 0 ? picked.LoopSeconds : yard.DurationOf(picked.Clip);
        if (mainDur <= 0 || !SoloHasRoom(live, picked, radius, players)) return false;
        if (picked.Clip == "bask")
        {
            live.Routine = HomeRoutine.YardSoloAct;
            QueueBask(live, mainDur);
            return true;
        }

        live.PendingClips.Clear();
        live.ActiveClip = picked.Clip;
        live.ActiveRole = HomeClipRole.Transition;
        live.ActiveNoCut = false;
        live.ActiveClipLeft = mainDur;
        var totalDur = mainDur;

        if (picked.AfterClip is { } after && CanPlayYardClip(live, after))
        {
            var afterDur = yard.DurationOf(after);
            if (afterDur > 0)
            {
                live.PendingClips.Enqueue(new(after, afterDur, HomeClipRole.Transition));
                totalDur += afterDur;
            }
        }

        live.Routine = HomeRoutine.YardSoloAct;
        live.Posture = HomePosture.Standing;
        live.Timer = totalDur;
        live.Mind.Do(WildMood.Looking, totalDur);
        return true;
    }

    private bool SoloHasRoom(LiveHomeBody live, YardSoloSpec solo, double radius, IReadOnlyList<WorldPosition> players)
    {
        // A roll needs both sides free, but Kiln can only answer one placement query per tick.
        // Check the whole span from left to right in one box.
        if (solo.ClearSide > 0)
        {
            // What needs room ahead or behind as well: rays look there, as the sides take the one placement.
            if (solo.ClearAhead + solo.ClearBehind is > 0 and var reach)
            {
                var start = Flat.Of(live.At).Along(live.Yaw, -solo.ClearBehind);
                if (!YardPathFree(live, start, start.Along(live.Yaw, reach), players, null) || !TakeYardCheck() ||
                    _host.StepClear(new(start.X, live.At.Y, start.Z), live.Yaw, reach, live.Mount) != Probe.Yes) return false;
            }
            var left = Flat.Of(live.At).Along(live.Yaw - 90, solo.ClearSide);
            if (!IsSpotClearOfOthers(live, new(left.X, live.At.Y, left.Z), players, AnimalSeparation * 0.85)) return false;
            return ProbeYardStep(live, WrapYaw(live.Yaw + 90), solo.ClearSide, radius, true, players, null,
                behind: solo.ClearSide) == Probe.Yes;
        }
        return solo.ClearAhead + solo.ClearBehind <= 0 ||
            ProbeYardStep(live, live.Yaw, solo.ClearAhead, radius, true, players, null, behind: solo.ClearBehind) == Probe.Yes;
    }

    // --------------------------------------------------------------------------------------- pair meetings

    private void StepAllMeetings(double seconds, HorseRules horseRules, IReadOnlyList<WorldPosition> players)
    {
        var careRules = horseRules.Care;
        var radius = Math.Clamp(horseRules.HomeWanderMeters, 5.0, 40.0);
        var dragonSize = DragonHome.ScaleOf(horseRules);

        // 1. Advance existing meetings and cancel any whose conditions broke.
        for (var i = _meetings.Count - 1; i >= 0; i--)
        {
            var m = _meetings[i];
            UpdateYardWeather(m.First, seconds);
            UpdateYardWeather(m.Second, seconds);
            if (!MeetingStillValid(m, horseRules, careRules, radius, players))
            {
                EndMeeting(m, interrupted: true);
                continue;
            }
            StepMeeting(m, seconds, radius, dragonSize, players);
        }

        // 2. Periodically scan active nearby bodies (O(nearby), NEVER O(world places)) for new meetings.
        if (_clock < _nextMeetingScan) return;
        _nextMeetingScan = _clock + MeetingScanEvery;

        if (!horseRules.MountsMayWanderAtHome || _host.IsNight || _byPlace.Count < 2) return;

        var unloadRadius = Math.Clamp(horseRules.CareSection.HomeUnloadMeters,
            Math.Max(40, Math.Clamp(horseRules.CareSection.HomeLoadMeters, 30, 120) + 5), 200);

        List<LiveHomeBody> eligible = [];
        foreach (var live in _byPlace.Values)
            if (IsEligibleForMeeting(live, horseRules, careRules, radius)) eligible.Add(live);
        if (eligible.Count < 2) return;

        for (var i = 0; i < eligible.Count; i++)
        {
            var a = eligible[i];
            if (a.Meeting is not null) continue;
            for (var j = i + 1; j < eligible.Count; j++)
            {
                var b = eligible[j];
                if (b.Meeting is not null) continue;
                if (a.Place.BaseId != b.Place.BaseId) continue;
                if (!OnSameLevel(a.At, b.At)) continue;
                var detect = a.IsDragon || b.IsDragon ? Math.Max(MeetingDetectRadius, 12.0 * dragonSize + 2.0) : MeetingDetectRadius;
                var dist = Flat.Of(a.At).To(Flat.Of(b.At));
                if (dist > detect) continue;

                var mid = new WorldPosition((a.At.X + b.At.X) * 0.5, (a.At.Y + b.At.Y) * 0.5, (a.At.Z + b.At.Z) * 0.5);
                if (!UnderPairCapAroundPlayers(mid, players, unloadRadius)) continue;

                if (TryStartMeeting(a, b, horseRules, radius, dragonSize, players))
                    break;
            }
        }
    }

    private bool IsEligibleForMeeting(LiveHomeBody live, HorseRules horseRules, in CareRules careRules, double radius)
    {
        if (live.Spawning || live.Body.IsNone || live.MissingFor > 0 || live.Meeting is not null || live.MountRequest is not null || live.VacateWaiter is not null)
            return false;
        if (live.IsTransitioning || live.LastingRain || live.RainingNow || _clock < live.MeetingCooldownUntil)
            return false;
        if (live.Routine is not (HomeRoutine.Standing or HomeRoutine.Looking or HomeRoutine.Grazing or HomeRoutine.Strolling))
            return false;
        if (live.Posture != HomePosture.Standing)
            return false;
        var care = _host.CareOf(live.Owner, live.MountId, live.IsDragon);
        if (IsTiredForYard(care, careRules, live.WasTiredForYard))
            return false;
        // A dragon on her roost can be visited by a small wandering mount even if her own wander toggle is off;
        // every other animal must be out and about (WandersAtHome == true) and inside the active wander radius.
        if (!live.IsDragon && (!live.Place.WandersAtHome || Flat.Of(live.At).To(Flat.Of(live.Place.Position)) > radius + 0.5))
            return false;
        if (careRules.Enabled && care is { HasRunAway: false })
        {
            var needs = care.ToNeeds();
            if ((!care.TakingMeal && needs.WantsTroughFood(careRules)) || needs.WantsTroughWater(careRules))
                return false;
        }
        return true;
    }

    private bool MeetingStillValid(YardMeeting m, HorseRules horseRules, in CareRules careRules, double radius, IReadOnlyList<WorldPosition> players)
    {
        if (!horseRules.MountsMayWanderAtHome || _host.IsNight) return false;
        if (m.First.Body.IsNone || m.Second.Body.IsNone) return false;
        if (Flat.Of(m.First.At).To(Flat.Of(m.First.Place.Position)) > radius ||
            Flat.Of(m.Second.At).To(Flat.Of(m.Second.Place.Position)) > radius) return false;
        if (m.First.MountRequest is not null || m.Second.MountRequest is not null) return false;
        if (m.First.VacateWaiter is not null || m.Second.VacateWaiter is not null) return false;
        if (m.First.LastingRain || m.Second.LastingRain) return false;
        if (!m.First.IsDragon && !m.First.Place.WandersAtHome) return false;
        if (!m.Second.IsDragon && !m.Second.Place.WandersAtHome) return false;
        if (IsTiredForYard(_host.CareOf(m.First.Owner, m.First.MountId, m.First.IsDragon), careRules, m.First.WasTiredForYard)) return false;
        if (IsTiredForYard(_host.CareOf(m.Second.Owner, m.Second.MountId, m.Second.IsDragon), careRules, m.Second.WasTiredForYard)) return false;
        // Players come first: if a player walks straight into either animal mid-meeting, end cleanly.
        if (NearestPlayer(m.First.At, players) < PlayerYieldDistance * 0.85 || NearestPlayer(m.Second.At, players) < PlayerYieldDistance * 0.85)
            return false;
        return true;
    }

    private bool UnderPairCapAroundPlayers(WorldPosition spot, IReadOnlyList<WorldPosition> players, double unloadRadius)
    {
        if (_meetings.Count == 0) return true;
        if (players.Count == 0) return _meetings.Count < MaxPairsPerPlayer;
        var flatSpot = Flat.Of(spot);
        for (var i = 0; i < players.Count; i++)
        {
            var pf = Flat.Of(players[i]);
            if (pf.To(flatSpot) > unloadRadius) continue;
            var count = 0;
            foreach (var existing in _meetings)
                if (pf.To(Flat.Of(existing.Midpoint)) <= unloadRadius) count++;
            if (count >= MaxPairsPerPlayer) return false;
        }
        return true;
    }

    private bool TryStartMeeting(LiveHomeBody a, LiveHomeBody b, HorseRules horseRules, double radius, double dragonSize, IReadOnlyList<WorldPosition> players)
    {
        // Both dragons: skip (two roosts rarely overlap; if they do, just look calmly).
        if (a.IsDragon && b.IsDragon) return false;

        // Small wandering mount approaching a calm dragon at her roost.
        if (a.IsDragon || b.IsDragon)
        {
            var dragon = a.IsDragon ? a : b;
            var small = a.IsDragon ? b : a;
            return TryStartRoostVisit(dragon, small, horseRules, radius, dragonSize, players);
        }

        // Gather all wired, armor-compatible meeting specs across both directions (a->b and b->a).
        List<(LiveHomeBody First, LiveHomeBody Second, YardMeetingSpec Spec)> matches = [];
        CollectMeetingMatches(a, b, horseRules, matches);
        CollectMeetingMatches(b, a, horseRules, matches);

        if (matches.Count > 0)
        {
            var chosenIdx = matches.Count - 1;
            if (MeetingPickerForTests is { } pickFn)
            {
                var idx = pickFn(a, b, matches);
                if (idx >= 0 && idx < matches.Count) chosenIdx = idx;
            }
            else
            {
                var totalWeight = 0.0;
                foreach (var item in matches) totalWeight += item.Spec.Weight;
                var roll = a.Dice.Share() * totalWeight;
                for (var idx = 0; idx < matches.Count; idx++)
                {
                    roll -= matches[idx].Spec.Weight;
                    if (roll <= 0) { chosenIdx = idx; break; }
                }
            }

            // Try chosen match first, then fallback matches if geometry is tight (never tries another when a test picker pinned one).
            var attempts = MeetingPickerForTests is not null ? 1 : matches.Count;
            for (var step = 0; step < attempts; step++)
            {
                var chosen = matches[(chosenIdx + step) % matches.Count];
                if (TryPlacePair(chosen.First, chosen.Second, chosen.Spec, radius, players, out var firstSpot, out var firstYaw, out var secondSpot, out var secondYaw))
                {
                    var meeting = new YardMeeting(chosen.First, chosen.Second, chosen.Spec, isRoostVisit: false)
                    {
                        Phase = YardMeetingPhase.Approaching,
                        FirstSpot = firstSpot,
                        SecondSpot = secondSpot,
                        FirstYaw = firstYaw,
                        SecondYaw = secondYaw,
                        PhaseLimit = MeetingApproachTimeout,
                    };
                    BeginMeetingApproach(meeting);
                    return true;
                }
            }
        }

        // Two that don't fit (or whose clips aren't wired yet) calmly look at each other, then move on.
        if (Flat.Of(a.At).To(Flat.Of(b.At)) <= 8.0)
        {
            var lookMeeting = new YardMeeting(a, b, spec: null, isRoostVisit: false)
            {
                Phase = YardMeetingPhase.Looking,
                FirstSpot = a.At,
                SecondSpot = b.At,
                FirstYaw = Flat.Of(a.At).Toward(Flat.Of(b.At)),
                SecondYaw = Flat.Of(b.At).Toward(Flat.Of(a.At)),
                PhaseLimit = a.Dice.Between(3.5, 5.5),
            };
            BeginMeetingLook(lookMeeting);
            return true;
        }
        return false;
    }

    private void CollectMeetingMatches(LiveHomeBody first, LiveHomeBody second, HorseRules horseRules, List<(LiveHomeBody First, LiveHomeBody Second, YardMeetingSpec Spec)> output)
    {
        if (first.Mount.Yard is not { Meetings.Count: > 0 } fy || second.Mount.Yard is not { } sy) return;
        var firstArmor = EffectiveArmor(first, horseRules);
        var secondArmor = EffectiveArmor(second, horseRules);
        foreach (var spec in fy.Meetings)
        {
            if (!sy.MatchesAnyTag(spec.WithTags)) continue;
            if (!YardSpecs.ArmorAllows(firstArmor, spec.BareOnly, spec.ExcludeArmor)) continue;
            // Partner armor check: check partner_bare_only + matching reverse exclude list if any.
            var partnerExcludes = ReverseExcludeArmor(sy, fy, spec.Kind);
            if (!YardSpecs.ArmorAllows(secondArmor, spec.PartnerBareOnly, partnerExcludes)) continue;

            // Every clip needed by this pair must be wired right now; unwired clips simply don't happen!
            if (spec.IsLoopChain)
            {
                if (spec.LoopClip == "bask" && (!CanBask(first) || !CanBask(second))) continue;
                if (!CanPlayYardClip(first, spec.LoopClip) || !CanPlayYardClip(second, spec.LoopClip)) continue;
                if (spec.InClip is not null && (!CanPlayYardClip(first, spec.InClip) || !CanPlayYardClip(second, spec.InClip))) continue;
                if (spec.OutClip is not null && (!CanPlayYardClip(first, spec.OutClip) || !CanPlayYardClip(second, spec.OutClip))) continue;
            }
            else
            {
                if (!CanPlayYardClip(first, spec.Clip)) continue;
                if (spec.KeepDistance <= 0 && !CanPlayYardClip(second, spec.SecondClipName)) continue;
            }
            output.Add((first, second, spec));
        }
    }

    private static IReadOnlyList<string> ReverseExcludeArmor(YardSpecs partnerYard, YardSpecs firstYard, string kind)
    {
        foreach (var m in partnerYard.Meetings)
            if (m.Kind == kind && firstYard.MatchesAnyTag(m.WithTags) && m.ExcludeArmor.Count > 0)
                return m.ExcludeArmor;
        return [];
    }

    private bool TryPlacePair(LiveHomeBody first, LiveHomeBody second, YardMeetingSpec spec, double radius, IReadOnlyList<WorldPosition> players,
        out WorldPosition firstSpot, out double firstYaw, out WorldPosition secondSpot, out double secondYaw)
    {
        (firstSpot, firstYaw, secondSpot, secondYaw) = (default, 0, default, 0);
        var aPos = Flat.Of(first.At);
        var bPos = Flat.Of(second.At);
        if (Math.Abs(first.At.Y - second.At.Y) > 0.5) return false;
        var mid = new Flat((aPos.X + bPos.X) * 0.5, (aPos.Z + bPos.Z) * 0.5);
        var baseYaw = aPos.To(bPos) > 0.1 ? aPos.Toward(bPos) : first.Yaw;

        ReadOnlySpan<double> yawTries = [0, 30, -30, 60, -60];
        foreach (var off in yawTries)
        {
            var yaw1 = WrapYaw(baseYaw + off);
            var rad = yaw1 * Math.PI / 180.0;
            var (sin, cos) = Math.SinCos(rad);
            // Local +X = (cos, -sin), local +Z = (sin, cos). Negative side = left!
            var dx = spec.Side * cos + spec.Ahead * sin;
            var dz = -spec.Side * sin + spec.Ahead * cos;
            var p1 = new Flat(mid.X - dx * 0.5, mid.Z - dz * 0.5);
            var p2 = new Flat(mid.X + dx * 0.5, mid.Z + dz * 0.5);
            var yaw2 = WrapYaw(yaw1 + spec.Angle);

            if (p1.To(Flat.Of(first.Place.Position)) > radius || p2.To(Flat.Of(second.Place.Position)) > radius) continue;
            var wp1 = new WorldPosition(p1.X, first.At.Y, p1.Z);
            var wp2 = new WorldPosition(p2.X, second.At.Y, p2.Z);
            if (!_host.IsInsideBase(first.Place.BaseId, wp1) || !_host.IsInsideBase(second.Place.BaseId, wp2)) continue;
            if (IsInsideAnyStallInterior(p1, first.Place) || IsInsideAnyStallInterior(p2, second.Place)) continue;
            if (!IsMeetingSpotClearOfThirdParties(first, second, wp1, players) || !IsMeetingSpotClearOfThirdParties(first, second, wp2, players)) continue;

            (firstSpot, firstYaw, secondSpot, secondYaw) = (wp1, yaw1, wp2, yaw2);
            return true;
        }
        return false;
    }

    // Wait for the partners to stand still before checking space to kick or pounce. When Kiln
    // has only one placement left, hold the first answer briefly and ask for the other next tick.
    private Probe CheckMeetingRoom(YardMeeting m, double radius, IReadOnlyList<WorldPosition> players)
    {
        if (m.Spec is not { } spec || spec.ClearBehind + spec.ClearAhead <= 0) return Probe.Yes;
        if (_clock >= m.FirstClearUntil)
        {
            var first = ProbeYardStep(m.First, m.FirstYaw, spec.ClearAhead, radius, true, players, null, behind: spec.ClearBehind);
            if (first != Probe.Yes) return first;
            m.FirstClearUntil = _clock + 0.45;
        }
        if (spec.KeepDistance > 0 || spec.ClearBehind <= 0) return Probe.Yes;
        return ProbeYardStep(m.Second, m.SecondYaw, 0, radius, true, players, null, behind: spec.ClearBehind);
    }

    private bool IsMeetingSpotClearOfThirdParties(LiveHomeBody first, LiveHomeBody second, WorldPosition spot, IReadOnlyList<WorldPosition> players)
    {
        var flat = Flat.Of(spot);
        for (var i = 0; i < players.Count; i++)
            if (OnSameLevel(spot, players[i]) && flat.To(Flat.Of(players[i])) < PlayerYieldDistance) return false;
        foreach (var other in _byPlace.Values)
            if (other != first && other != second && !other.Body.IsNone && OnSameLevel(spot, other.At) && flat.To(Flat.Of(other.At)) < AnimalSeparation) return false;
        var others = OtherMounts;
        for (var i = 0; i < others.Count; i++)
            if (OnSameLevel(spot, others[i]) && flat.To(Flat.Of(others[i])) < AnimalSeparation) return false;
        return true;
    }

    private bool TryStartRoostVisit(LiveHomeBody dragon, LiveHomeBody small, HorseRules horseRules, double radius, double dragonSize, IReadOnlyList<WorldPosition> players)
    {
        if (small.Mount.Yard is not { } sy || dragon.Routine == HomeRoutine.Strolling ||
            dragon.At.DistanceTo(dragon.Place.Position) > DragonHome.RoostArriveDistance * dragonSize) return false;
        var smallArmor = EffectiveArmor(small, horseRules);
        var smallClip = sy.NestGreetClip;
        var wired = sy.CanGreetRoostAt(dragonSize, smallArmor)
            && CanPlayYardClip(dragon, "sniff_low")
            && !string.IsNullOrEmpty(smallClip) && CanPlayYardClip(small, smallClip);
        if (!wired) return false;

        var greetDist = sy.NestGreetDistanceAt(dragonSize);
        var dragonFlat = Flat.Of(dragon.At);
        var smallFlat = Flat.Of(small.At);
        // Place small mount straight ahead of her at exact ART-HANDOVER distance, turned 180 degrees facing her.
        var frontYaw = dragon.Yaw;
        var standFlat = dragonFlat.Along(frontYaw, greetDist);
        var standPos = new WorldPosition(standFlat.X, small.At.Y, standFlat.Z);
        if (standFlat.To(Flat.Of(small.Place.Position)) > radius) return false;
        if (!_host.IsInsideBase(small.Place.BaseId, standPos)) return false;
        if (DragonHome.CrossesRoostObstacles(dragon.Place, standFlat, standFlat, dragonSize)) return false;
        if (!IsMeetingSpotClearOfThirdParties(dragon, small, standPos, players)) return false;
        if (smallFlat.To(standFlat) > Math.Max(MeetingDetectRadius, greetDist + 4.0)) return false;
        if (!TakeYardCheck() || _host.StepClear(standPos, WrapYaw(frontYaw + 180.0), Math.Min(greetDist * 0.4, 2.0), small.Mount) != Probe.Yes)
            return false;

        var meeting = new YardMeeting(dragon, small, spec: null, isRoostVisit: true, secondDelay: sy.NestGreetDelay)
        {
            Phase = YardMeetingPhase.Approaching,
            FirstSpot = dragon.At,
            SecondSpot = standPos,
            FirstYaw = frontYaw,
            SecondYaw = WrapYaw(frontYaw + 180.0),
            PhaseLimit = MeetingApproachTimeout,
        };
        BeginMeetingApproach(meeting);
        return true;
    }

    private void BeginMeetingApproach(YardMeeting m)
    {
        _meetings.Add(m);
        m.First.Meeting = m;
        m.Second.Meeting = m;
        m.First.YardClipOverride = null;
        m.Second.YardClipOverride = null;

        if (!m.IsRoostVisit)
        {
            m.First.TargetTrough = Guid.Empty;
            m.First.TargetPoint = m.FirstSpot;
            m.First.TargetLookAt = m.SecondSpot;
            m.First.WasWandering = true;
            TransitionPosture(m.First, HomePosture.Standing);
            StartMountWalk(m.First, m.FirstSpot, HomeRoutine.MeetingApproach, returning: false);
            m.First.Timer = MeetingApproachTimeout;
        }
        else
        {
            // Dragon stays calmly at her roost watching the small visitor walk up.
            m.First.Routine = HomeRoutine.MeetingApproach;
            m.First.Posture = HomePosture.Standing;
            m.First.Timer = MeetingApproachTimeout;
        }

        m.Second.TargetTrough = Guid.Empty;
        m.Second.TargetPoint = m.SecondSpot;
        m.Second.TargetLookAt = m.FirstSpot;
        m.Second.WasWandering = true;
        TransitionPosture(m.Second, HomePosture.Standing);
        StartMountWalk(m.Second, m.SecondSpot, HomeRoutine.MeetingApproach, returning: false);
        m.Second.Timer = MeetingApproachTimeout;
    }

    private void BeginMeetingLook(YardMeeting m)
    {
        _meetings.Add(m);
        m.First.Meeting = m;
        m.Second.Meeting = m;
        m.First.Routine = HomeRoutine.MeetingLook;
        m.Second.Routine = HomeRoutine.MeetingLook;
        m.First.Timer = m.PhaseLimit;
        m.Second.Timer = m.PhaseLimit;
        m.First.Mind.Do(WildMood.Looking, m.PhaseLimit, act: m.First.Mount.Wild?.Acts.Look, faces: Flat.Of(m.Second.At));
        m.Second.Mind.Do(WildMood.Looking, m.PhaseLimit, act: m.Second.Mount.Wild?.Acts.Look, faces: Flat.Of(m.First.At));
    }

    private void StepMeeting(YardMeeting m, double seconds, double radius, double dragonSize, IReadOnlyList<WorldPosition> players)
    {
        m.Elapsed += seconds;

        if (m.Phase == YardMeetingPhase.Looking)
        {
            if (m.Elapsed >= m.PhaseLimit) EndMeeting(m, interrupted: false);
            return;
        }

        if (m.Phase == YardMeetingPhase.Approaching)
        {
            if (m.Elapsed >= m.PhaseLimit)
            {
                EndMeeting(m, interrupted: true);
                return;
            }
            if (!m.IsRoostVisit) AdvanceMountWaypoints(m.First, m.FirstSpot);
            AdvanceMountWaypoints(m.Second, m.SecondSpot);

            var firstAtSpot = m.IsRoostVisit || (m.First.Waypoints is not { Count: > 0 } && Flat.Of(m.First.At).To(Flat.Of(m.FirstSpot)) <= MeetingSpotTolerance);
            var secondAtSpot = m.Second.Waypoints is not { Count: > 0 } && Flat.Of(m.Second.At).To(Flat.Of(m.SecondSpot)) <= MeetingSpotTolerance;
            if (firstAtSpot && !m.IsRoostVisit)
                m.First.Mind.Do(WildMood.Looking, 4.0, faces: Flat.Of(m.FirstSpot).Along(m.FirstYaw, 4.0));
            if (secondAtSpot)
                m.Second.Mind.Do(WildMood.Looking, 4.0, faces: Flat.Of(m.SecondSpot).Along(m.SecondYaw, 4.0));

            var firstAligned = m.IsRoostVisit || Math.Abs(AngleDelta(m.First.Yaw, m.FirstYaw)) <= MeetingAngleTolerance;
            var secondAligned = Math.Abs(AngleDelta(m.Second.Yaw, m.SecondYaw)) <= MeetingAngleTolerance;

            if (firstAtSpot && secondAtSpot && firstAligned && secondAligned)
            {
                var clear = Math.Abs(m.First.At.Y - m.Second.At.Y) > 0.35 ? Probe.No : CheckMeetingRoom(m, radius, players);
                if (clear == Probe.No) EndMeeting(m, interrupted: true);
                else if (clear == Probe.Yes) BeginMeetingAct(m, radius, players);
            }
            else m.FirstClearUntil = 0;
            return;
        }

        if (m.Phase == YardMeetingPhase.Acting)
        {
            StepMeetingAct(m, seconds, radius, players);
            return;
        }

        if (m.Phase == YardMeetingPhase.Trotting)
        {
            m.TrotRemaining -= seconds;
            if (m.TrotRemaining <= 0)
            {
                EndMeeting(m, interrupted: false);
                return;
            }
            // Pick a fresh yard trot goal whenever First reaches the current one; Second chases/trots along behind!
            if (Flat.Of(m.First.At).To(Flat.Of(m.TrotGoal)) <= 2.2 || m.First.Mind.Goal is null)
            {
                if (TryPickTrotPoint(m.First, m.Second, radius, players, out var next))
                {
                    m.TrotGoal = next;
                    m.First.Mind.Do(WildMood.Wandering, m.TrotRemaining + 1.0, goal: Flat.Of(next), pace: WildPace.Trot);
                }
                else
                {
                    EndMeeting(m, interrupted: false);
                    return;
                }
            }
            // Partner follows/trots slightly behind First (chase or trot together).
            var chasePoint = Flat.Of(m.First.At).Along(WrapYaw(m.First.Yaw + 180.0), 2.8);
            if (Flat.Of(m.Second.At).To(chasePoint) > 1.6 &&
                chasePoint.To(Flat.Of(m.Second.Place.Position)) <= radius &&
                _host.IsInsideBase(m.Second.Place.BaseId, new(chasePoint.X, m.Second.At.Y, chasePoint.Z)))
                m.Second.Mind.Do(WildMood.Wandering, m.TrotRemaining + 1.0, goal: chasePoint, pace: WildPace.Trot);
        }
    }

    private void BeginMeetingAct(YardMeeting m, double radius, IReadOnlyList<WorldPosition> players)
    {
        m.Phase = YardMeetingPhase.Acting;
        m.Elapsed = 0;
        m.FirstClipStarted = false;
        m.SecondClipStarted = false;
        m.FirstClipElapsed = 0;
        m.SecondClipElapsed = 0;
        m.First.Waypoints = null;
        m.Second.Waypoints = null;
        m.First.Routine = HomeRoutine.MeetingAct;
        m.Second.Routine = HomeRoutine.MeetingAct;

        if (m.IsRoostVisit)
        {
            var smallClip = m.Second.Mount.Yard?.NestGreetClip;
            m.FirstTotalDuration = DragonHome.YardDurationOf("sniff_low");
            m.SecondTotalDuration = smallClip is not null ? YardClipDurationOf(m.Second, smallClip) : 0;
            m.FirstCurrentClip = "sniff_low";
            m.SecondCurrentClip = null;
            m.First.YardClipOverride = m.FirstCurrentClip;
            m.Second.YardClipOverride = null;
            m.FirstClipStarted = true;
            m.SecondClipStarted = false;
            m.PhaseLimit = Math.Max(m.FirstTotalDuration, m.SecondDelay + m.SecondTotalDuration);
            m.Second.Mind.Do(WildMood.Looking, m.PhaseLimit, act: m.Second.Mount.Wild?.Acts.Look, faces: Flat.Of(m.First.At));
            return;
        }

        var spec = m.Spec!;
        if (spec.LoopClip == "bask")
        {
            QueueBask(m.First, spec.LoopSeconds);
            m.FirstClipStarted = true;
            return;
        }
        if (spec.IsLoopChain)
        {
            var inDur = spec.InClip is not null ? YardClipDurationOf(m.First, spec.InClip) : 0;
            var loopDur = spec.LoopSeconds > 0 ? spec.LoopSeconds : YardClipDurationOf(m.First, spec.LoopClip!);
            var outDur = spec.OutClip is not null ? YardClipDurationOf(m.First, spec.OutClip) : 0;
            m.FirstTotalDuration = inDur + loopDur + outDur;
            m.SecondTotalDuration = m.FirstTotalDuration;
            m.PhaseLimit = m.SecondDelay + m.FirstTotalDuration;
        }
        else
        {
            m.FirstTotalDuration = YardClipDurationOf(m.First, spec.Clip!);
            m.SecondTotalDuration = spec.KeepDistance > 0 ? Math.Max(m.FirstTotalDuration, 3.0) : YardClipDurationOf(m.Second, spec.SecondClipName);
            m.PhaseLimit = Math.Max(m.FirstTotalDuration, m.SecondDelay + m.SecondTotalDuration);
        }
        StepMeetingAct(m, 0, radius, players);
    }

    private void StepMeetingAct(YardMeeting m, double seconds, double radius, IReadOnlyList<WorldPosition> players)
    {
        if (m.IsRoostVisit)
        {
            m.FirstClipElapsed += seconds;
            m.FirstCurrentClip = m.FirstClipElapsed < m.FirstTotalDuration ? "sniff_low" : "stand";
            m.First.YardClipOverride = m.FirstCurrentClip;

            if (m.Elapsed >= m.SecondDelay)
            {
                var smallClip = m.Second.Mount.Yard?.NestGreetClip;
                if (!m.SecondClipStarted)
                {
                    m.SecondClipStarted = true;
                    m.SecondClipElapsed = 0;
                    m.SecondCurrentClip = smallClip is not null && m.SecondTotalDuration > 0 ? smallClip : null;
                    m.Second.YardClipOverride = m.SecondCurrentClip;
                }
                else
                {
                    m.SecondClipElapsed += seconds;
                    m.SecondCurrentClip = smallClip is not null && m.SecondClipElapsed < m.SecondTotalDuration ? smallClip : null;
                    m.Second.YardClipOverride = m.SecondCurrentClip;
                }
            }
            if (m.Elapsed >= m.PhaseLimit) EndMeeting(m, interrupted: false);
            return;
        }

        var spec = m.Spec!;
        if (spec.LoopClip == "bask")
        {
            if (!m.SecondClipStarted && m.Elapsed >= m.SecondDelay)
            {
                QueueBask(m.Second, spec.LoopSeconds);
                m.SecondClipStarted = true;
            }
            if (m.SecondClipStarted && !m.First.IsTransitioning && !m.Second.IsTransitioning)
                EndMeeting(m, interrupted: false);
            return;
        }
        // First starts immediately at t = 0.
        if (!m.FirstClipStarted)
        {
            m.FirstClipStarted = true;
            m.FirstClipElapsed = 0;
            m.FirstCurrentClip = ResolvePhaseClip(m.First, spec, isFirst: true, elapsed: 0);
            m.First.YardClipOverride = m.FirstCurrentClip;
        }
        else
        {
            m.FirstClipElapsed += seconds;
            m.FirstCurrentClip = ResolvePhaseClip(m.First, spec, isFirst: true, m.FirstClipElapsed);
            m.First.YardClipOverride = m.FirstCurrentClip;
        }

        // Second starts after spec.SecondDelay (or backs off on a "warn" keep_distance act!).
        if (m.Elapsed >= m.SecondDelay)
        {
            if (!m.SecondClipStarted)
            {
                m.SecondClipStarted = true;
                m.SecondClipElapsed = 0;
                if (spec.KeepDistance > 0)
                {
                    m.SecondBackingOff = true;
                    var awayYaw = Flat.Of(m.First.At).Toward(Flat.Of(m.Second.At));
                    var backFlat = Flat.Of(m.First.At).Along(awayYaw, spec.KeepDistance + 1.5);
                    if (backFlat.To(Flat.Of(m.Second.Place.Position)) <= radius &&
                        _host.IsInsideBase(m.Second.Place.BaseId, new(backFlat.X, m.Second.At.Y, backFlat.Z)))
                    {
                        m.Second.Routine = HomeRoutine.MeetingLook;
                        m.Second.Mind.Do(WildMood.Wandering, m.SecondTotalDuration, goal: backFlat, pace: WildPace.Walk);
                    }
                }
                else
                {
                    m.SecondCurrentClip = ResolvePhaseClip(m.Second, spec, isFirst: false, elapsed: 0);
                    m.Second.YardClipOverride = m.SecondCurrentClip;
                }
            }
            else if (!m.SecondBackingOff)
            {
                m.SecondClipElapsed += seconds;
                m.SecondCurrentClip = ResolvePhaseClip(m.Second, spec, isFirst: false, m.SecondClipElapsed);
                m.Second.YardClipOverride = m.SecondCurrentClip;
            }
        }

        if (m.Elapsed >= m.PhaseLimit)
        {
            m.First.YardClipOverride = null;
            m.Second.YardClipOverride = null;
            if (spec.TrotSeconds > 0 && TryPickTrotPoint(m.First, m.Second, radius, players, out var trotGoal))
            {
                m.Phase = YardMeetingPhase.Trotting;
                m.TrotGoal = trotGoal;
                m.TrotRemaining = spec.TrotSeconds;
                m.First.Routine = HomeRoutine.MeetingTrot;
                m.Second.Routine = HomeRoutine.MeetingTrot;
                m.First.Mind.Do(WildMood.Wandering, m.TrotRemaining + 1.0, goal: Flat.Of(trotGoal), pace: WildPace.Trot);
                m.Second.Mind.Do(WildMood.Wandering, m.TrotRemaining + 1.0, goal: Flat.Of(m.First.At), pace: WildPace.Trot);
                return;
            }
            EndMeeting(m, interrupted: false);
        }
    }

    private string? ResolvePhaseClip(LiveHomeBody live, YardMeetingSpec spec, bool isFirst, double elapsed)
    {
        if (!spec.IsLoopChain)
        {
            var clip = isFirst ? spec.Clip! : spec.SecondClipName;
            var dur = YardClipDurationOf(live, clip);
            return elapsed < dur ? clip : null;
        }
        var inDur = spec.InClip is not null ? YardClipDurationOf(live, spec.InClip) : 0;
        var loopDur = spec.LoopSeconds > 0 ? spec.LoopSeconds : YardClipDurationOf(live, spec.LoopClip!);
        var outDur = spec.OutClip is not null ? YardClipDurationOf(live, spec.OutClip) : 0;
        if (spec.InClip is not null && elapsed < inDur) return spec.InClip;
        if (elapsed < inDur + loopDur) return spec.LoopClip;
        if (spec.OutClip is not null && elapsed < inDur + loopDur + outDur) return spec.OutClip;
        return null;
    }

    private bool TryPickTrotPoint(LiveHomeBody first, LiveHomeBody second, double radius, IReadOnlyList<WorldPosition> players, out WorldPosition goal)
    {
        goal = default;
        var originA = Flat.Of(first.Place.Position);
        var originB = Flat.Of(second.Place.Position);
        var cur = Flat.Of(first.At);
        for (var tries = 0; tries < 5; tries++)
        {
            var angle = first.Dice.Between(0.0, 360.0);
            var hop = first.Dice.Between(5.0, Math.Min(radius, 12.0));
            var cand = cur.Along(angle, hop);
            if (cand.To(originA) > radius || cand.To(originB) > radius) continue;
            var wp = new WorldPosition(cand.X, first.At.Y, cand.Z);
            if (!_host.IsInsideBase(first.Place.BaseId, wp)) continue;
            if (IsInsideAnyStallInterior(cand, first.Place) || IsInsideAnyStallInterior(cand, second.Place)) continue;
            if (!IsMeetingSpotClearOfThirdParties(first, second, wp, players)) continue;
            goal = wp;
            return true;
        }
        return false;
    }

    /// <summary>Drives a body while it is in a meeting (approach walk, synchronized pair clip, trot/chase, or calm look).</summary>
    private bool StepMeetingBody(LiveHomeBody live, double seconds, HorseRules horseRules, IReadOnlyList<WorldPosition> players)
    {
        if (live.Meeting is not { } m) return false;
        var radius = Math.Clamp(horseRules.HomeWanderMeters, 5.0, 40.0);

        if (live.IsDragon)
        {
            // The snout target is measured directly in front of her roost. Turning toward a
            // visitor on its way there would sweep her body through the stones and snap back.
            var yaw = m.FirstYaw;
            var clip = m.Phase == YardMeetingPhase.Acting && live.YardClipOverride is { } ov ? ov : "stand";
            _host.ShowDragon(live.Body, yaw, HomeBodyPose.Stand, HomePosture.Standing, clip);
            return true;
        }

        if (m.Phase == YardMeetingPhase.Acting && !(m.Second == live && m.SecondBackingOff))
        {
            var yaw = m.First == live ? m.FirstYaw : m.SecondYaw;
            var clipId = (live.ActiveClip ?? live.YardClipOverride) is { } clip && YardStateOf(live, clip) is { } id
                ? id
                : HorseClips.IdleId;
            _host.Steer(live.Body, new WildStep(yaw, yaw, 0, clipId, 0), isDragon: false, HomeBodyPose.Stand);
            return true;
        }

        if (m.Phase == YardMeetingPhase.Approaching)
        {
            var spot = m.First == live ? m.FirstSpot : m.SecondSpot;
            var wantYaw = m.First == live ? m.FirstYaw : m.SecondYaw;
            if (live.Waypoints is not { Count: > 0 } && Flat.Of(live.At).To(Flat.Of(spot)) <= 1.5)
            {
                StepIntoMeetingSpot(live, spot, wantYaw, seconds, radius, players);
                return true;
            }
        }

        var stride = live.Mind.Goal is { } goal ? Math.Min(Flat.Of(live.At).To(goal), WildNumbers.Stride) : WildNumbers.Stride;
        var step = live.Walk.Next(seconds, Flat.Of(live.At), live.Yaw, live.Mind,
            yaw => ProbeYardStep(live, yaw, stride, radius, enforceRadius: true, players, ignorePlayer: null),
            _host.IsExact(live.Body));
        step = GuardYardStep(live, step, seconds, radius, players);
        if (!_host.Steer(live.Body, step, isDragon: false, live.Routine == HomeRoutine.MeetingLook ? HomeBodyPose.Look : HomeBodyPose.Stand))
            live.Walk.Waits();
        return true;
    }

    // WildWalk normally stops within 70 cm. For a nose touch both partners need to take
    // the last few steps, turn in place and hold, without ever changing their transforms directly.
    private void StepIntoMeetingSpot(LiveHomeBody live, WorldPosition spot, double face,
        double seconds, double radius, IReadOnlyList<WorldPosition> players)
    {
        live.Walk.Waits();
        var from = Flat.Of(live.At);
        var to = Flat.Of(spot);
        var distance = from.To(to);
        var arrived = distance <= MeetingSpotTolerance;
        var yaw = arrived ? face : from.Toward(to);
        var delta = AngleDelta(live.Yaw, yaw);
        var turn = 90.0 * seconds;
        var nextYaw = WrapYaw(live.Yaw + Math.Clamp(delta, -turn, turn));
        var step = new WildStep(nextYaw, nextYaw, 0, HorseClips.IdleId, 0);
        if (!arrived && Math.Abs(delta) <= turn &&
            ProbeYardStep(live, yaw, distance, radius, true, players, null, finalApproach: true) == Probe.Yes)
        {
            var (shows, gait) = live.Mount.Clips.GoInStep ? (Goes.StateId, (int?)Goes.At(Legs.Walk)) : (HorseClips.IdOf(Legs.Walk), null);
            step = new WildStep(nextYaw, yaw, Math.Min(1.2, distance / seconds), shows, 0, gait);
        }
        _host.Steer(live.Body, step, isDragon: false, HomeBodyPose.Stand);
    }
}
