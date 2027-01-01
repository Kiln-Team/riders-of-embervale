// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>
/// What is seen and heard of a dragon's flight (mounts/own/dragon.json; the effects are in blocks/dragon-air.vfx.json, shaders/gale.hlsl). In the same words as the marks of an animal in mounts/ (<see cref="AirMarks"/>), but
/// without their speeds: when each begins, and when there is all of it, says <see cref="OwnMoments"/>, for the view and her body go by the same.
/// </summary>
internal sealed class OwnAirMarks
{
    internal const string Key = "dragon", File = "own/dragon.json";

    private static readonly Lazy<OwnAirMarks> s_made = new(static () => new(MountPart.File(Key, static _ => Text())["air"]));
    internal static OwnAirMarks Made => s_made.Value;
    private static string Text()
    {
        using var stream = typeof(OwnAirMarks).Assembly.GetManifestResourceStream(File) ?? throw new MountFileException($"{File} is not in the mod's dll");
        using var text = new StreamReader(stream);
        return text.ReadToEnd();
    }

    /// <summary>The last joint of each wing that has a slot, left and right, and the one before it. The tip itself is <see cref="Beyond"/> times as far again from the first as that is from the second.</summary>
    internal (Slot Last, Slot Before) Left { get; }
    internal (Slot Last, Slot Before) Right { get; }
    internal double Beyond { get; }
    internal ulong Slots { get; }

    /// <summary>Metres from the camera: staying within <see cref="Own"/> she is the one that is ridden, if nobody can say it; from <see cref="Halves"/> on there is half of a burst, and from <see cref="Far"/> on nothing.</summary>
    internal double Own { get; }
    internal double Halves { get; }
    internal double Far { get; }

    /// <summary>For as long as it lasts: what rushes past her rider, vapour off her wings, thick lines off their tips, the cone of a dive.</summary>
    internal AirEffect Rush { get; }
    internal AirEffect Pour { get; }
    internal AirEffect Tips { get; }
    internal AirEffect Cone { get; }
    /// <summary>How much of <see cref="Pour"/> there always is off the trailing edge as she glides, from which speed on, and at which all of it.</summary>
    internal double Breath { get; }
    internal (double From, double Full) BreathAt { get; }
    /// <summary>How strong the lines are without a turn, by her speed alone.</summary>
    internal double Fine { get; }
    internal (double From, double Full) FineAt { get; }

    /// <summary>Once: air pressed down by a stroke, the wall of air of a boost, the ring as her wings slam open.</summary>
    internal AirEffect Press { get; }
    internal AirEffect Thrown { get; }
    internal AirEffect Opens { get; }

    /// <summary>The game's own water under her (<see cref="OwnRipples"/>): the one number for how deep and high it goes, and metres from the camera beyond which it isn't moved.</summary>
    internal (double Strong, double Reach) Water { get; }

    /// <summary>The two layers of her wind; how much of them is left while the air is sucked away in front of a boost; and within which metres they are heard, and at which not any more.</summary>
    internal (string Rush, string Roar) Wind { get; }
    internal double Gasps { get; }
    internal (double Near, double Far) Heard { get; }
    /// <summary>The skin of her wings as it strains.</summary>
    internal string? Skin { get; }
    /// <summary>Heard once, all of a line together: the boom of a pull-out, the first stroke of a boost, and her wings as they shut.</summary>
    internal IReadOnlyList<string> Boom { get; }
    internal IReadOnlyList<string> Surge { get; }
    internal IReadOnlyList<string> Shuts { get; }

    internal IEnumerable<AirEffect> Effects => [Rush, Pour, Tips, Cone, Press, Thrown, Opens];
    internal IEnumerable<string> Cues => new[] { Wind.Rush, Wind.Roar, Skin }.OfType<string>().Concat(Boom).Concat(Surge).Concat(Shuts);

    internal OwnAirMarks(MountPart air)
    {
        (Left, Right, Beyond) = (Tip("left"), Tip("right"), air.Number("beyond"));
        foreach (var slot in new[] { Left.Last, Left.Before, Right.Last, Right.Before }) Slots |= 1UL << (int)slot;
        var eye = air["eye"];
        (Own, Halves, Far) = (eye.Number("own"), eye.Number("halves"), eye.Number("far"));
        (Rush, Pour, Tips, Cone) = (Runs("rush"), Runs("pour"), Runs("tips"), Runs("cone"));
        (Breath, BreathAt) = (air["pour"].Number("breath"), air["pour"].Two("breath_at"));
        (Fine, FineAt) = (air["tips"].Number("fine"), air["tips"].Two("fine_at"));
        (Press, Thrown, Opens) = (Once("press"), Once("thrown"), Once("opens"));
        var water = air["water"];
        Water = (water.Number("strong"), water.Number("reach"));
        var wind = air["wind"];
        (Wind, Gasps, Heard) = ((wind.Text("rush"), wind.Text("roar")), wind.Number("gasps"), (wind.Number("near"), wind.Number("far")));
        var cues = air["cues"];
        (Skin, Boom, Surge, Shuts) = (cues.Has("skin") ? cues.Text("skin") : null, Together("boom"), Together("surge"), Together("shuts"));

        AirEffect Runs(string name) => new(air[name].Text("effect"));
        AirEffect Once(string name) => new(air[name].Text("effect"), air[name].Number("lasts"));
        IReadOnlyList<string> Together(string name) => cues.Has(name) ? cues.Words(name) : [];
        (Slot, Slot) Tip(string side) => air.Words(side) is [var last, var before] ? (AirMarks.SlotOf(air, side, last), AirMarks.SlotOf(air, side, before)) : throw air.Wrong(side, "has to be two slots, the last one of that wing and the one before it");
    }

    /// <summary>What is left of something that goes on, so far away.</summary>
    internal double Seen(double metres) => 1 - AirBurst.Smooth(metres, Far * 0.8, Far);
    internal double Count(double metres, EffectsAmount amount) => metres > Far ? 0 : AirBurst.Share(amount) * (metres > Halves ? 0.5 : 1);
}

/// <summary>What <see cref="OwnInTheAir"/> needs of the game for what comes once. Tests put their own in its place.</summary>
internal interface IOwnBursts
{
    void Burst(AirEffect effect, EntityId dragon, double count, in AirNumbers numbers);
    /// <summary>Sounds of hers, all at once, on this screen alone.</summary>
    void Heard(IReadOnlyList<string> cues, EntityId dragon, double volume);
}

/// <summary>
/// A dragon in the air on this screen. Her moments are worked out here anew from what is drawn (<see cref="OwnMoments"/>), so that wind, vapour and rings go with the picture, and everybody near by has them, not only her rider.
/// </summary>
/// <param name="skin">The loop of her wings' skin; null: it isn't heard.</param>
/// <param name="shown">The clip she flies in now, and the seconds since it began; null on the ground.</param>
/// <param name="presses">What moves the game's own water; null: nothing does.</param>
/// <param name="water">How high the water under her lies, and how big she is; null: there is none.</param>
internal sealed class OwnInTheAir(ITrailPlayer player, IOwnBursts once, EntityId dragon, OwnAirMarks marks, AirWind wind, AirWind? skin, Func<(OwnAirClip Clip, double At)?> shown,
    IPresses? presses = null, Func<LakeWord?>? water = null) : AirFlyer
{
    private enum What { Press, Surges, Thrown, Opens, Shuts }

    private readonly OwnMoments _moments = new();
    private readonly AirTrails _rush = new(player, dragon, marks.Rush.Look, marks.Rush.On), _pour = new(player, dragon, marks.Pour.Look, marks.Pour.On),
        _tips = new(player, dragon, marks.Tips.Look, marks.Tips.On), _cone = new(player, dragon, marks.Cone.Look, marks.Cone.On);
    private readonly OwnRipples? _ripples = presses is null ? null : new(presses, marks.Water.Strong);
    /// <summary>What came in the pictures since the last step, how hard, and with which numbers.</summary>
    private readonly ConcurrentQueue<(What Comes, double Hard, AirNumbers Numbers)> _comes = new();
    /// <summary>What one picture left behind, all of it from the same one: the round of this screen reads it while the next is being drawn. <see cref="_moments"/> itself is for the thread that draws.</summary>
    private sealed record Picture(OwnAirClip? Clip, AirNumbers Numbers, double Speed, double Clear, double Rush, double Pour, double Cone, double Strain, double Wind, double Roar, double Gasp);
    private volatile Picture _last = new(null, default, 0, 1, 0, 0, 0, 0, 0, 0, 0);
    private OwnAirClip? _clip;
    /// <summary>A stroke, and wings that slam open, which the water hasn't been told of yet.</summary>
    private double _stroke, _opens;
    /// <summary>A boost has begun, and its first stroke is still to come.</summary>
    private bool _gathers;
    private double _drawn = double.NaN;
    private AirNumbers _numbers;
    /// <summary>If nobody can say whose she is: so many seconds on end she has to be close to the camera to be the one that is ridden. The air rushes from 28 m/s on, and at that she is past whoever stands there sooner.</summary>
    internal const double Stays = 2;
    private double _close, _stepped = double.NaN;
    private Vector2 _ahead = Vector2.UnitY;

    internal OwnMoments Moments => _moments;
    internal override ulong Slots => marks.Slots;
    internal override IReadOnlyList<AirWind> Winds { get; } = skin is null ? [wind] : [wind, skin];
    internal override bool Runs => _rush.Runs || _pour.Runs || _tips.Runs || _cone.Runs || _ripples?.Runs == true;

    internal override void Drawn(in HorseSprings.Stance body, in HorseSprings.Slotted slots, double now)
    {
        const double one = HorseSprings.Stance.One;
        var from = Between(body, slots);
        var (left, right) = (from + Tip(slots, marks.Left), from + Tip(slots, marks.Right));
        var shows = shown();
        Motion.Step(body.X / one, body.Y / one, body.Z / one, left, right, shows is not null, now);
        var passed = now - _drawn is var since && since is > 0 and < 0.25 ? since : 0;
        _drawn = now;
        _clip = shows?.Clip;
        _moments.Step(passed, new(shows?.Clip, shows?.At ?? 0, Motion.Speed, Motion.Path, BankOf(body.Turn), Motion.Load));
        var back = Quaternion.Conjugate(body.Turn);
        _numbers = new((float)Motion.Speed, 0, Vector3.Transform(left, back), Vector3.Transform(right, back));
        _last = new(_clip, _numbers, Motion.Speed, _moments.Clear, _moments.Rush, _moments.Pour, _moments.Cone, _moments.Strain, _moments.Wind, _moments.Roar, _moments.Gasp);
        // The sound begins with the boost and is at its loudest half a second later, as her wings press hardest: that is when the wall of air is thrown.
        if (_moments.Boost) Comes(What.Surges, 1);
        _gathers = _clip?.Look == OwnLook.Surge && (_gathers || _moments.Boost);
        if (_moments.Stroke > 0)
        {
            Comes(What.Press, _moments.Stroke);
            if (_gathers) Comes(What.Thrown, 1);
            _gathers = false;
        }
        if (_moments.Opens > 0) Comes(What.Opens, _moments.Opens);
        if (_moments.Shuts) Comes(What.Shuts, 1);
        if (_ripples is { } ripples)
        {
            var ahead = Vector3.Transform(Vector3.UnitZ, body.Turn);
            // Straight up or down she goes nowhere over the water.
            if (new Vector2(ahead.X, ahead.Z) is var flat && flat.Length() > 0.1f) _ahead = Vector2.Normalize(flat);
            var under = shows is null ? null : water?.Invoke();
            (_stroke, _opens) = (Math.Max(_stroke, _moments.Stroke), Math.Max(_opens, _moments.Opens));
            if (ripples.Drawn(new(body.X / one, body.Y / one, body.Z / one, _ahead.X, _ahead.Y, Motion.Speed * Math.Cos(Motion.Path * Math.PI / 180), under?.Height, under?.Size ?? 1), now, _stroke, _opens))
                (_stroke, _opens) = (0, 0);
        }

        void Comes(What what, double hard)
        {
            if (_comes.Count < 8) _comes.Enqueue((what, hard, _numbers with { Hard = (float)hard }));
        }
    }

    private Vector3 Tip(in HorseSprings.Slotted slots, (Slot Last, Slot Before) wing)
    {
        var (last, before) = (slots.All[(int)wing.Last].At, slots.All[(int)wing.Before].At);
        return last + (last - before) * (float)marks.Beyond;
    }

    /// <summary>Degrees she leans to the right.</summary>
    private static double BankOf(Quaternion turn)
    {
        var (right, up) = (Vector3.Transform(Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitY, turn));
        return Math.Atan2(-right.Y, up.Y) * 180 / Math.PI;
    }

    internal override void Tell(in AirScreen view)
    {
        var words = Look(view, true);
        if (_rush.Runs) _rush.Tell(words.Rush);
        if (_pour.Runs) _pour.Tell(words.Pour);
        if (_tips.Runs) _tips.Tell(words.Tips);
        if (_cone.Runs) _cone.Tell(words.Cone);
    }

    // Who gets sick of speed has the lines and a little of the vapour, and nothing that jumps at them: Calm takes the cone, the ring and the wall of air.
    private (TrailWord Rush, TrailWord Pour, TrailWord Tips, TrailWord Cone) Look(in AirScreen view, bool drawn)
    {
        var last = _last;
        var there = drawn ? AirBurst.Share(view.Amount) * marks.Seen(view.Metres) : 0;
        var open = last.Clip is { } clip && !clip.Closed(double.PositiveInfinity) ? last.Clear : 0;
        var (pour, tips) = (Math.Max(last.Pour, open * marks.Breath * AirBurst.Smooth(last.Speed, marks.BreathAt.From, marks.BreathAt.Full)), Math.Max(last.Pour, open * marks.Fine * AirBurst.Smooth(last.Speed, marks.FineAt.From, marks.FineAt.Full)));
        return (Word(view, last, AirRole.Rush, IsOwn(view, last) ? last.Rush * there : 0), Word(view, last, AirRole.Rush, pour * there), Word(view, last, AirRole.Streak, tips * there), Word(view, last, AirRole.Vapour, last.Cone * there));
    }

    private static TrailWord Word(in AirScreen view, Picture last, AirRole role, double strong) => view.Word(role, strong) with { More = last.Numbers };
    /// <summary>If nobody can say it, the one that stays close to the camera is; not one that flies past, and not a wild one that comes for whoever stands there.</summary>
    private bool IsOwn(in AirScreen view, Picture last) => view.Own ?? (last.Clip is not { Wild: true } && Volatile.Read(ref _close) >= Stays);

    internal override void Step(double now, in AirScreen? view, bool drawn)
    {
        if (view is { } from)
        {
            var since = now - _stepped is var gone && gone is > 0 and < 0.25 ? gone : 0;
            Volatile.Write(ref _close, from.Metres <= marks.Own ? _close + since : 0);
            _stepped = now;
        }
        (TrailWord Rush, TrailWord Pour, TrailWord Tips, TrailWord Cone)? words = view is { } seen ? Look(seen, drawn) : null;
        _rush.Step(now, words?.Rush);
        _pour.Step(now, words?.Pour);
        _tips.Step(now, words?.Tips);
        _cone.Step(now, words?.Cone);
        // It lies under her and jumps at nobody: the feel of a flight has no part in it.
        _ripples?.Step(now, drawn && view is { } here && here.Metres <= marks.Water.Reach ? AirBurst.Share(here.Amount) : 0);
        while (_comes.TryDequeue(out var it))
        {
            var (effect, role, cues) = it.Comes switch
            {
                What.Press => (marks.Press, AirRole.Press, (IReadOnlyList<string>)[]),
                What.Surges => ((AirEffect?)null, AirRole.Gust, marks.Surge),
                What.Thrown => (marks.Thrown, AirRole.Gust, []),
                What.Opens => (marks.Opens, AirRole.Flash, marks.Boom),
                _ => ((AirEffect?)null, AirRole.Press, marks.Shuts),
            };
            // Whoever wants to see none hears it.
            if (cues.Count > 0) once.Heard(cues, dragon, it.Hard);
            if (effect is null || view is not { } eye) continue;
            var count = marks.Count(eye.Metres, eye.Amount) * AirBurst.Felt(role, eye.Feel) * _last.Clear;
            if (count > 0) once.Burst(effect, dragon, count, it.Numbers);
        }
    }

    internal override double Edges(in AirScreen view, bool drawn) =>
        _last is var last && drawn && IsOwn(view, last) && last.Clip?.Look is OwnLook.Surge or OwnLook.Race ? AirBurst.Share(view.Amount) * AirBurst.Felt(AirRole.Gust, view.Feel) * last.Clear : 0;

    internal override WindLevels Loud(AirWind which, double? metres)
    {
        var close = metres is { } far ? WindLevels.Closeness(far, marks.Heard.Near, marks.Heard.Far) : 1;
        var last = _last;
        if (which == skin) return new(last.Strain * close, 0);
        close *= 1 - (1 - marks.Gasps) * last.Gasp;
        return new(last.Wind * close, last.Roar * close);
    }

    internal override void End()
    {
        _rush.End();
        _pour.End();
        _tips.End();
        _cone.End();
        _ripples?.End();
    }
}
