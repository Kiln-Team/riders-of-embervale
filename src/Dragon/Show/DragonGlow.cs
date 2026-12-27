// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="DragonGlow"/> needs of the running game. Tests put their own in its place.</summary>
internal interface IGlowHost
{
    /// <summary>She is drawn with the fire in her from now on, and so much of it is seen at once.</summary>
    /// <returns>False: not here. She looks as she did, and each player's own game lays the seams on her (<see cref="DragonKinds.Rages"/>).</returns>
    bool Kindles(EntityId body, float share);
    /// <summary>So much of her fire is seen, 0 to 1, in so many seconds from now.</summary>
    /// <param name="beats">Then it swells and falls slowly, as she breathes.</param>
    void Glows(EntityId body, float share, double fade, bool beats = false);
    /// <summary>Her own look again, whatever she wears. Nothing, if she is gone.</summary>
    /// <returns>False: it couldn't be done now, and has to be tried again.</returns>
    bool Calms(EntityId body);
}

/// <summary>
/// Her rage glows out of her: between the plates of her breast, down her throat, along her wing arms. It is a second look of hers with a picture of that fire in its material (art/dragon/rage), put on the living
/// creature for as long as she rages; and how much of the fire is seen is told for this one body. Her calm look has nothing of it, so nothing about it changes. The server's step; it takes the signs of the fight as they are.
/// As she charges herself up for her last dive it swells with every beat of her heart (<see cref="ChargeSeen"/>).
/// It comes with her next roar: her head is up and her jaws are open, and nobody looks at her eyes, which are dark for half a second as the look changes. As soon as she is dazed, killed, flies off or is somebody's it is over.
/// At the top of her dive it kindles whether she rages or not, she comes down with all of it, and in her crater it slowly cools.
/// </summary>
internal sealed partial class DragonGlow(IGlowHost host)
{
    /// <summary>What is seen of it: as the look comes, as her rage begins, while she rages, and as she draws breath. At <see cref="Rests"/> her eyes are as bright as in her calm look (art/dragon/rage/paint.py).</summary>
    internal const float Least = 0.03f, Flares = 0.85f, Rests = 0.5f, Breath = 1;
    /// <summary>Seconds a player's game gets to load the look, in which nearly nothing of it is seen; then it rises, and settles.</summary>
    internal const double Loads = 0.4, Rises = 1.5, Settles = 2.5;
    /// <summary>Seconds in which it goes out of her, and in which it falls again after her fire.</summary>
    internal const double GoesOut = 2.2, Falls = 1.2;
    /// <summary>Seconds in which that roar comes: a blow she is in the middle of first, and what leads into the roar. If none does, her fire comes without it. Each screen goes by the same (<see cref="DragonFeels"/>).</summary>
    internal const double RoarsWithin = 8;
    /// <summary>Seconds after which her own look is asked for again, if she couldn't be given it.</summary>
    internal const double Again = 1;
    /// <summary>And after it has gone out of her, until she has her own look again.</summary>
    private const double After = 0.3;
    /// <summary>No breath of hers is longer, and no dive: whoever broke it off without a word doesn't leave her at her brightest.</summary>
    private const double BreathMost = 12;
    /// <summary>Seconds in which it rises at the top of her dive, and in which she cools after the blow.</summary>
    internal const double Heats = 1.6, Cools = 9;

    /// <summary>Seconds without a word of the scene in which she is finished until her fire goes out by itself: it was broken off.</summary>
    internal const double Unsaid = 1;

    private enum Part : byte { Waits, Loads, Flares, Rages, Breathes, Charges, Dives, GoesOut, Finishes, Without }

    private sealed class Fire(double until)
    {
        internal Part Is;
        internal double Until = until;
        /// <summary>She rages: then it stays when a dive is over. And she is on her way down.</summary>
        internal bool Rages, Falls;
        /// <summary>She charges herself up on the ground, or springs: when she will strike. Until she is at the top it goes by the seconds of that (<see cref="ChargeSeen.GlowsTo"/>).</summary>
        internal double? Strikes;
        /// <summary>She is finished: from now on only the scene says how much, and this is what it said last.</summary>
        internal bool Finishes;
        internal float Said = -1;
    }

    private readonly Dictionary<EntityId, Fire> _fires = [];
    /// <summary>Those that still have to be given their own look, and when that is tried next.</summary>
    private readonly Dictionary<EntityId, double> _owed = [];
    private double _clock;

    internal void Does(in DragonSign sign)
    {
        _fires.TryGetValue(sign.Body, out var fire);
        if (fire is { Finishes: true }) return;
        switch (sign.What)
        {
            case DragonDoes.Enrages when sign.Hard >= 1:
                if (fire is null) _fires[sign.Body] = new(_clock + RoarsWithin) { Rages = true };
                else
                {
                    fire.Rages = true;
                    // Angrier still, or she still glows of her dive: it flares up once more.
                    if (fire.Is > Part.Loads && !fire.Falls && fire.Strikes is null) Goes(sign.Body, fire, Part.Flares);
                }
                break;
            case DragonDoes.Charges or DragonDoes.Tops or DragonDoes.Bomb when sign.Phase == DragonPhase.Over && fire is { Strikes: not null }:
                fire.Strikes = null;
                if (fire.Is == Part.Charges) Goes(sign.Body, fire, fire.Rages ? Part.Rages : Part.GoesOut, fire.Rages ? Falls : GoesOut);
                break;
            case DragonDoes.Charges when sign.Seconds > 0:
                Charges(sign.Body, fire, sign.Seconds, sign.Phase == DragonPhase.Now);
                break;
            case DragonDoes.Tops when sign.Phase == DragonPhase.Now:
            case DragonDoes.Bomb when sign.Phase == DragonPhase.Sign:
                Dives(sign.Body, fire);
                break;
            case DragonDoes.Tops or DragonDoes.Bomb when fire is { Falls: true }:
                fire.Falls = false;
                var cools = sign.Phase == DragonPhase.Now ? Cools : fire.Rages ? Falls : GoesOut;
                if (fire.Is == Part.Dives) Goes(sign.Body, fire, fire.Rages ? Part.Rages : Part.GoesOut, cools);
                break;
            case DragonDoes.Roars when fire is { Is: Part.Waits }:
                Kindles(sign.Body, fire);
                break;
            case DragonDoes.Breath when fire is { Is: not (Part.Waits or Part.Dives or Part.GoesOut), Falls: false, Strikes: null }:
                if (sign.Phase == DragonPhase.Over) Goes(sign.Body, fire, Part.Rages, Falls);
                else if (fire.Is != Part.Breathes) Goes(sign.Body, fire, Part.Breathes, sign.Phase == DragonPhase.Sign ? Math.Clamp(sign.Seconds, 0.5, 1.5) : 0.3);
                break;
            case DragonDoes.Dazed when sign.Phase == DragonPhase.Over:
                break;
            case DragonDoes.Dazed or DragonDoes.Dies or DragonDoes.Cools when fire is { Is: Part.Waits }:
                _fires.Remove(sign.Body);
                break;
            // First the fire, then the look: so the change isn't seen.
            case DragonDoes.Dazed or DragonDoes.Dies or DragonDoes.Cools when fire is not null && (fire.Is != Part.GoesOut || fire.Until > _clock + GoesOut + After):
                (fire.Rages, fire.Falls, fire.Strikes) = (false, false, null);
                Goes(sign.Body, fire, Part.GoesOut, GoesOut);
                break;
        }
    }

    /// <summary>She lets herself fall, and it doesn't wait for a roar: this is the fire she comes down with.</summary>
    private void Dives(EntityId body, Fire? fire)
    {
        if (fire is { Falls: true }) return;
        if (fire is null) _fires[body] = fire = new(0);
        (fire.Falls, fire.Strikes) = (true, null);
        if (fire.Is == Part.Waits) Kindles(body, fire);
        else if (fire.Is != Part.Loads) Goes(body, fire, Part.Dives, Heats);
    }

    /// <summary>It begins to glow in her breast, and swells with every beat of her heart. She comes down out of her rage in the air for it: what glowed of that goes back into her first.</summary>
    /// <param name="strikes">Seconds until she strikes.</param>
    /// <param name="springs">She springs, and that is said only once: from now on it goes on by itself up to the top.</param>
    private void Charges(EntityId body, Fire? fire, double strikes, bool springs)
    {
        if (fire is { Falls: true }) return;
        if (fire is null) _fires[body] = fire = new(0);
        // A word comes a step late now and then: her heart doesn't stumble over that.
        if (fire.Strikes is not { } old || Math.Abs(old - _clock - strikes) > 0.1)
        {
            if (fire.Strikes is null) fire.Said = -1;
            fire.Strikes = _clock + strikes;
        }
        if (fire.Is is Part.Waits)
        {
            Kindles(body, fire);
            return;
        }
        if (fire.Is == Part.Loads) return;
        (fire.Is, fire.Until) = (Part.Charges, springs ? fire.Strikes.Value : _clock + ChargeSeen.Unsaid);
    }

    /// <summary>Once more it glows in her skin, by the seconds of the scene in which somebody finishes her (<see cref="FinishSeen.GlowsTo"/>). In every step; her look is there before the first picture.</summary>
    internal void Finishes(EntityId body, double? at)
    {
        if (!_fires.TryGetValue(body, out var fire)) _fires[body] = fire = new(0);
        if (!fire.Finishes)
        {
            (fire.Finishes, fire.Rages, fire.Falls) = (true, false, false);
            if (fire.Is == Part.Waits) Kindles(body, fire);
            else if (fire.Is != Part.Loads) fire.Is = Part.Finishes;
            // Not here: then the scene goes on without it, and isn't asked again in every step.
            if (fire.Is == Part.Waits) (_fires[body], fire.Is) = (fire, Part.Without);
        }
        if (fire.Is == Part.Loads) return;
        fire.Until = _clock + Unsaid;
        if (fire.Is == Part.Without) return;
        var (share, within) = at is { } now ? FinishSeen.GlowsTo(now) : (Least, Loads);
        if (share == fire.Said) return;
        host.Glows(body, fire.Said = share, within, beats: false);
    }

    private void Kindles(EntityId body, Fire fire)
    {
        if (!host.Kindles(body, Least))
        {
            _fires.Remove(body);
            return;
        }
        _owed.Remove(body);
        (fire.Is, fire.Until) = (Part.Loads, _clock + Loads);
    }

    private void Goes(EntityId body, Fire fire, Part part, double fade = 0)
    {
        var (share, seconds, lasts) = part switch
        {
            Part.Flares => (Flares, Rises, Rises),
            Part.Breathes or Part.Dives => (Breath, fade, BreathMost),
            Part.GoesOut => (0, fade, fade + After),
            _ => (Rests, fade, double.PositiveInfinity),
        };
        host.Glows(body, share, seconds, beats: part == Part.Rages);
        (fire.Is, fire.Until) = (part, _clock + lasts);
    }

    internal void Step(double seconds)
    {
        _clock += seconds;
        foreach (var (body, fire) in _fires)
        {
            if (fire is { Is: Part.Charges, Strikes: { } strikes } && fire.Until > _clock)
            {
                var (share, within) = ChargeSeen.GlowsTo(RageCourse.Begins - (strikes - _clock));
                if (share != fire.Said) host.Glows(body, fire.Said = share, within);
                continue;
            }
            if (fire.Until > _clock) continue;
            if (fire.Is == Part.Waits) Kindles(body, fire);
            else if (fire.Is is Part.GoesOut or Part.Without) Gone(body);
            else if (fire is { Is: Part.Loads, Finishes: true }) (fire.Is, fire.Until) = (Part.Finishes, _clock + Unsaid);
            // It has gone out of her with her last breath: she keeps that look until her body goes, and nobody sees it change.
            else if (fire is { Is: Part.Finishes, Said: 0 }) fire.Until = double.PositiveInfinity;
            else if (fire is { Is: Part.Loads, Falls: true }) Goes(body, fire, Part.Dives, Heats);
            else if (fire is { Is: Part.Loads, Strikes: not null }) (fire.Is, fire.Until) = (Part.Charges, _clock + ChargeSeen.Unsaid);
            else
            {
                (fire.Falls, fire.Strikes) = (false, null);
                if (fire.Rages) Goes(body, fire, fire.Is == Part.Loads ? Part.Flares : Part.Rages, fire.Is == Part.Flares ? Settles : Falls);
                else Goes(body, fire, Part.GoesOut, GoesOut);
            }
        }
        if (_owed.Count == 0) return;
        foreach (var body in _owed.Where(one => one.Value <= _clock).Select(one => one.Key).ToArray()) Calms(body);
    }

    /// <summary>Her own look couldn't be given her yet: what is put on her now would be taken off again.</summary>
    internal bool Owes(EntityId body) => _owed.ContainsKey(body);

    /// <summary>She is gone, somebody else's, or calm.</summary>
    internal void Gone(EntityId body)
    {
        if (_fires.Remove(body, out var fire) && fire.Is is not (Part.Waits or Part.Without)) Calms(body);
    }

    /// <summary>She has gone over to somebody, and whoever keeps her looks after her look now (<see cref="Tamed"/>): a calm still owed to her here would later take off what she wears there.</summary>
    internal void Forgets(EntityId body)
    {
        _fires.Remove(body);
        _owed.Remove(body);
    }

    /// <summary>Drawn with this she has her own look: no fire in her and no net on her. The empty id, her creature's own, is one of those.</summary>
    internal static bool IsOwn(Guid model) => !IsRaging(model) && !TrapMoves.IsNetted(model);

    /// <summary>This one is somebody's: whatever she wears of a rage, she has her own look from now on. (Her body is never in a save, and neither is a look: after a restart every one of them is made anew, and calm.)</summary>
    internal void Tamed(EntityId body)
    {
        _fires.Remove(body);
        Calms(body);
    }

    private void Calms(EntityId body)
    {
        if (host.Calms(body)) _owed.Remove(body);
        else _owed[body] = _clock + Again;
    }

    internal void Stop()
    {
        foreach (var body in _fires.Keys.ToArray()) Gone(body);
        _owed.Clear();
    }

    // ------------------------------------------------------------------------------------------------------------- her looks

    /// <summary>By the names of her colours (<see cref="DragonBook.Names"/>): Kiln's id of the model with the fire in it.</summary>
    internal static readonly IReadOnlyDictionary<string, Guid> Looks = Raging.ToDictionary(look => look.Name, look => HorseModels.IdOf(look.Model));
    internal static bool IsRaging(Guid model) => Looks.Values.Contains(model);
}

/// <summary>The running game, for <see cref="DragonGlow"/>. Both of Kiln's calls came with 0.2.0-dev.33.28: another model for a living creature, and how much of the glow in its material is seen.</summary>
internal sealed class LiveGlow(Logger log) : IGlowHost
{
    /// <summary>Seconds of one slow swell of it, and how much is left at the bottom.</summary>
    private const float Swells = 3.4f, Low = 0.72f;
    /// <summary>Seconds in which the glow of her own eyes comes back: by then every game has changed the look.</summary>
    private const float EyesIn = 1.5f;
    private readonly HashSet<string> _said = [];

    public bool Kindles(EntityId body, float share)
    {
        // Without the one or the other she would burn at her brightest, or not at all.
        if (!DragonGlow.Cooked || !LiveLooks.Can || !Capabilities.Is(Visuals.ModelColorsCapability) || HorseEffects.Amount() == EffectsAmount.Off) return false;
        return Tries(() =>
        {
            // By her creature, not by her model: a server's list of models is the game's own.
            var kind = Spawn.Inspect(body)?.Template;
            if (DragonBook.Names.FirstOrDefault(name => Blocks.Find(DragonKinds.CreatureOf(name), HorseKinds.ModId) is CreatureHandle her && her.Guid == kind) is not { } colour) return false;
            // First how little of it is seen, then the look: never the other way round.
            Visuals.SetModelColors(body, Of(share, 0, false));
            if (LiveLooks.Set(body, DragonGlow.Looks[colour], log)) return true;
            Visuals.ClearModelColors(body);
            return false;
        });
    }

    public void Glows(EntityId body, float share, double fade, bool beats) => Tries(() =>
    {
        Visuals.SetModelColors(body, Of(share, fade, beats));
        return true;
    });

    public bool Calms(EntityId body)
    {
        // No creature is ever given another look here.
        if (!LiveLooks.Can) return true;
        try
        {
            var her = Kiln.Creatures.Of(body);
            her.Model = GameModelRef.None;
            if (Capabilities.Is(Visuals.ModelColorsCapability)) Visuals.ClearModelColors(body, EyesIn);
            return DragonGlow.IsOwn(her.Model.ModelId);
        }
        catch (KeyNotFoundException) { return true; }       // she is gone
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (_said.Add(e.Message)) log.Warn($"A dragon keeps the look of her rage for now: {e.Message}");
            return false;
        }
    }

    private static ModelColors Of(float share, double fade, bool beats)
    {
        var bright = (byte)Math.Clamp(MathF.Round(share * 255), 0, 255);
        return new() { Glow = new(bright, bright, bright), FadeSeconds = (float)fade, Pulse = beats ? new(Low, Swells) : null };
    }

    private bool Tries(Func<bool> does)
    {
        try { return does(); }
        catch (KeyNotFoundException) { return false; }      // she is gone
        catch (Exception e) when (e is KilnUnavailableException or ArgumentException or InvalidOperationException)
        {
            if (_said.Add(e.Message)) log.Warn($"A dragon's rage doesn't glow out of her here: {e.Message}");
            return false;
        }
    }
}

/// <summary>Whether a raging dragon is drawn with the fire in her on this screen.</summary>
internal enum RageSeen : byte { NotYet, Comes, There, Never }

/// <summary>
/// The same for whoever asks from the screen's own thread: Kiln answers that only in the game's step, which is another thread in a game that is the server as well. So what is asked for is looked up in the next step.
/// </summary>
internal sealed class RagesSeen(Func<EntityId, RageSeen> looks)
{
    private readonly ConcurrentDictionary<EntityId, bool> _asked = new();
    private readonly ConcurrentDictionary<EntityId, RageSeen> _known = new();

    internal static RagesSeen Live { get; } = new(Read);

    /// <summary>Any thread. The first answer is <see cref="RageSeen.NotYet"/>.</summary>
    internal RageSeen Of(EntityId body)
    {
        _asked[body] = true;
        return _known.GetValueOrDefault(body);
    }

    /// <summary>The next one who asks begins anew.</summary>
    internal void Forgets(EntityId body)
    {
        _asked.TryRemove(body, out _);
        _known.TryRemove(body, out _);
    }

    /// <summary>The game's step. Nothing, as long as nobody asks.</summary>
    internal void Step()
    {
        if (_asked.IsEmpty) return;
        foreach (var body in _asked.Keys)
            if (_asked.TryRemove(body, out _)) _known[body] = looks(body);
    }

    private static RageSeen Read(EntityId body)
    {
        if (!DragonGlow.Cooked || !LiveLooks.Can || !Capabilities.Is(Visuals.ModelColorsCapability)) return RageSeen.Never;
        try
        {
            if (!CreatureModels.TryGet(body, out var look)) return RageSeen.NotYet;
            return look.State switch
            {
                CreatureModelState.Chosen when DragonGlow.IsRaging(look.Model.ModelId) => RageSeen.There,
                CreatureModelState.Loading when DragonGlow.IsRaging(look.Chosen.ModelId) => RageSeen.Comes,
                CreatureModelState.Refused => RageSeen.Never,
                _ => RageSeen.NotYet,
            };
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException) { return RageSeen.Never; }
    }
}
