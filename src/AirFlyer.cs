// SPDX-License-Identifier: MIT
using System.Collections.Frozen;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What a flyer has to know of the screen at one picture, or in one step: where the camera is and looks, how far off that is, whether the player at this screen sits on it, and how much they and the server want to see.</summary>
/// <param name="Own">Null: nobody can say what that player sits on.</param>
internal readonly record struct AirScreen(WorldPosition Eye, Vector3 Ahead, double Metres, bool? Own, EffectsAmount Amount, FlightFeel Feel)
{
    internal TrailWord Word(AirRole role, double strong) => TrailWord.Of(Eye, Ahead, strong * AirBurst.Felt(role, Feel));
}

/// <summary>One animal in the air on this screen, and all that plays for it here. <see cref="AirRush"/> finds it, tells it each picture and each step, and turns the winds up and down; what there is to see and hear is its kind's.</summary>
internal abstract class AirFlyer
{
    internal AirMotion Motion { get; } = new();
    /// <summary>The slots that have to be there before it can be drawn with anything, a bit for each.</summary>
    internal abstract ulong Slots { get; }
    /// <summary>The winds it is heard by.</summary>
    internal abstract IReadOnlyList<AirWind> Winds { get; }
    /// <summary>Something of it plays.</summary>
    internal abstract bool Runs { get; }

    /// <summary>The game's own threads, at every picture: where it is drawn, and its joints.</summary>
    internal abstract void Drawn(in HorseSprings.Stance body, in HorseSprings.Slotted slots, double now);
    /// <summary>Right after <see cref="Drawn"/>, while something plays: a line that is turned to where the camera was a step ago has breaks in it.</summary>
    internal abstract void Tell(in AirScreen view);
    /// <summary>In the round of this screen, while the game may be drawing the next picture: it goes by what the last one left behind. <paramref name="view"/>: null while nobody knows where the camera is. <paramref name="drawn"/>: whether it was drawn just now.</summary>
    internal abstract void Step(double now, in AirScreen? view, bool drawn);
    /// <summary>How dark the edges of this screen are for it, 0 to 1.</summary>
    internal abstract double Edges(in AirScreen view, bool drawn);
    /// <summary>How loud it is in one of its winds, from so many metres off; null: nobody knows.</summary>
    internal abstract WindLevels Loud(AirWind wind, double? metres);
    /// <summary>Whether this sound of its clips isn't heard now. Asked from inside the game's own call.</summary>
    internal virtual bool Hushes(SoundId sound, double now) => false;
    internal abstract void End();

    protected static Vector3 Between(in HorseSprings.Stance body, in HorseSprings.Slotted slots) => new((float)((slots.X - body.X) / HorseSprings.Stance.One),
        (float)((slots.Y - body.Y) / HorseSprings.Stance.One), (float)((slots.Z - body.Z) / HorseSprings.Stance.One));
}

/// <summary>An animal of the files in mounts/: its marks say what there is (<see cref="AirMarks"/>), its look and its speed how much of it.</summary>
/// <param name="shown">The look it flies in now; null on the ground.</param>
/// <param name="wind">The wind of its kind; null if it flies without one.</param>
internal sealed class MountInTheAir(ITrailPlayer player, IBurstPlayer once, EntityId animal, AirMarks marks, AirWind? wind, Func<AirLook?> shown) : AirFlyer
{
    private readonly AirBursts _bursts = new(once, animal, marks);
    /// <summary>The beats that are silent in front of a strong one.</summary>
    private readonly FrozenSet<SoundId> _hushed = marks.Hushed.Count == 0 ? FrozenSet<SoundId>.Empty : marks.Hushed.Select(cue => SoundId.Named(Mounts.SoundOwner(cue), cue)).ToFrozenSet();
    /// <summary>The lines at the tips, what rushes past the rider and what shoots past them as a boost begins, and the vapour of the fast dive; each null if it hasn't got it.</summary>
    private readonly AirTrails? _lines = marks.Streak is { } streak && marks.Tips.Length > 0 ? new(player, animal, streak.Look, marks.Tips) : null,
        _rush = Hung(player, animal, marks.Rush), _gust = Hung(player, animal, marks.Gust), _vapour = Hung(player, animal, marks.Vapour);

    /// <summary>What the running effects have to know at a picture.</summary>
    private readonly record struct Words(TrailWord Lines, TrailWord Rush, TrailWord Gust, TrailWord Vapour);

    private static AirTrails? Hung(ITrailPlayer player, EntityId animal, AirEffect? effect) => effect is null ? null : new(player, animal, effect.Look, effect.On);

    internal override ulong Slots => marks.TipSlots;
    internal override IReadOnlyList<AirWind> Winds { get; } = wind is null ? [] : [wind];
    internal override bool Runs => _lines is { Runs: true } || _rush is { Runs: true } || _gust is { Runs: true } || _vapour is { Runs: true };

    internal override void Drawn(in HorseSprings.Stance body, in HorseSprings.Slotted slots, double now)
    {
        const double one = HorseSprings.Stance.One;
        var from = Between(body, slots);
        // Without tips of wings it is as fast as its body.
        var (left, right) = marks.Tips.Length == 0 ? (from, from) : (from + slots.All[(int)marks.Tips[0]].At, from + slots.All[(int)marks.Tips[1]].At);
        Motion.Step(body.X / one, body.Y / one, body.Z / one, left, right, shown(), now);
    }

    internal override void Tell(in AirScreen view)
    {
        var words = Look(view, true);
        if (_lines is { Runs: true }) _lines.Tell(words.Lines);
        if (_rush is { Runs: true }) _rush.Tell(words.Rush);
        if (_gust is { Runs: true }) _gust.Tell(words.Gust);
        if (_vapour is { Runs: true }) _vapour.Tell(words.Vapour);
    }

    /// <summary>What its effects have to know now. One that isn't drawn shows none.</summary>
    private Words Look(in AirScreen view, bool drawn)
    {
        var picture = Motion.Last;
        var (look, metres, amount) = (drawn ? picture.Look : null, view.Metres, view.Amount);
        var own = IsOwn(view);
        return new(view.Word(AirRole.Streak, metres < marks.LineFar ? marks.Streaks(look, picture.Speed, picture.Tips, amount) : 0),
            view.Word(AirRole.Rush, own ? marks.Rushes(look, picture.Speed, metres, amount) : 0),
            view.Word(AirRole.Gust, own && look is not null ? marks.Gusts(AirRush.Now - _bursts.GustAt, amount) : 0),
            view.Word(AirRole.Vapour, marks.Vapours(look, picture.Speed, metres, amount)));
    }

    // Air rushes past the rider's view and no neighbour's. If nobody can say who sits on it, it is the one right before the camera.
    private bool IsOwn(in AirScreen view) => view.Own ?? view.Metres <= marks.Own;

    internal override void Step(double now, in AirScreen? view, bool drawn)
    {
        Words? words = view is { } seen ? Look(seen, drawn) : null;
        _lines?.Step(now, words?.Lines);
        _rush?.Step(now, words?.Rush);
        _gust?.Step(now, words?.Gust);
        _vapour?.Step(now, words?.Vapour);
        if (view is { } it && Motion.Last is var last) _bursts.Step(now, drawn ? last.Look : null, last.Speed, it.Metres, it.Amount, it.Feel);
    }

    internal override double Edges(in AirScreen view, bool drawn) => AirBurst.Edges(drawn ? Motion.Last.Look : null, IsOwn(view), view.Amount, view.Feel);

    internal override WindLevels Loud(AirWind _, double? metres)
    {
        var last = Motion.Last;
        if (marks.Wind is not { } heard || last.Look is null) return default;
        var rise = heard.OfRise > 0 && last.Look is AirLook.Glide or AirLook.Soar ? last.Speed * Math.Sin(Flying.Radians(last.Path)) : 0;
        var (one, close) = (heard.Of(last.Speed, last.Tips, rise), metres is { } far ? heard.Closeness(far) : 1);
        return new(one.Rush * close, one.Roar * close);
    }

    internal override bool Hushes(SoundId sound, double now) => _hushed.Contains(sound) && _bursts.Alone(now);

    internal override void End()
    {
        _lines?.End();
        _rush?.End();
        _gust?.End();
        _vapour?.End();
    }
}
