// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>One step of a dragon's flight, for what lies below it.</summary>
/// <param name="Feet">Where she stands if she stood.</param>
/// <param name="Height">Metres from there down to the ground, or to the water over it; null: nobody can tell.</param>
/// <param name="Size">1: as big as she is made for the game.</param>
/// <param name="Leaves">How much of all this may be there, 0 to 1: less where somebody has to see the ground through it. What is heard of it stays.</param>
internal readonly record struct OwnOver(double Seconds, WorldPosition Feet, Quaternion Attitude, Vector3 Velocity, double? Height, double Size, OwnMoments Moments, double Leaves = 1);

/// <summary>What the shader of an effect is told with it (shaders/skim.hlsl says which is which): number0 to number7.</summary>
internal readonly record struct WashWords(float Speed, float Hard, float Left, float Right, float Aside, float Grows, float LeftHard, float RightHard)
{
    internal IEnumerable<float> All => [Speed, Hard, Left, Right, Aside, Grows, LeftHard, RightHard];
}

/// <summary>What <see cref="OwnWash"/> needs of the world. Tests put their own in its place.</summary>
internal interface IOwnWashStage
{
    /// <summary>What lies straight below, and how high: the water, where there is any. No height: nothing was met.</summary>
    (GroundKind Kind, double? Y) Below(WorldPosition from, double down);
    void Blow(AirEffect effect, WorldPosition at, double yawDegrees, Color tint, double size, double count, in WashWords words);
    /// <summary>What the ground, or the water, gives back of her wind: how loud from now on, 0 to 1. Said when it changes.</summary>
    void Sounds(double ground, double water);
    /// <summary>A stroke of her wings goes along the ground here, 0 to 1: grass bends.</summary>
    void Bends(WorldPosition at, double hard) { }
}

/// <summary>
/// What a dragon who flies low drives off the ground and the water: two wakes of dust and torn grass, a trough of spray, lines where the tip of a wing cuts the water, and the ground blown bare under a slow, heavy stroke.
/// On the server, because only there anybody can say how high she flies and over what; each effect goes on to everybody near by (as <see cref="AirDust"/> does it for the animals of mounts/). Landing, taking off and falling have
/// their own (<see cref="DragonFeel"/>).
/// </summary>
/// <param name="bares">Her strokes blow the ground bare. Not those of a wild one: they are said to everybody already, with a gust of their own.</param>
internal sealed class OwnWash(IOwnWashStage stage, Func<EffectsAmount> amount, bool bares = true)
{
    internal static readonly AirEffect Wake = new("dragon-air-wake", 3.2), Trough = new("dragon-air-trough", 2.6), Cut = new("dragon-air-cut", 1.8), Bared = new("dragon-air-bared", 3.4), Ringed = new("dragon-air-ringed", 2.8);
    internal static IEnumerable<AirEffect> Effects => [Wake, Trough, Cut, Bared, Ringed];

    /// <summary>One effect for so many metres of her way, but never sooner or later after the last than so many seconds: each has all the pieces for the metres until the next (skim.hlsl).</summary>
    internal const double Every = 6, Often = 0.13, Seldom = 0.4;
    /// <summary>Less of <see cref="OwnMoments.Low"/> than this stirs nothing.</summary>
    internal const double Least = 0.06;
    /// <summary>It is laid ahead of her, so many metres and seconds: she flies through what she raises, and her rider, who looks from behind her, has it before their eyes. Not more: whoever stands by would see it run before her.</summary>
    internal const double Before = 8, Leads = 0.2;
    /// <summary>Metres from her middle to each wake, and to each wall of the trough.</summary>
    internal const double WakesAside = 12, WallsAside = 7.5;
    /// <summary>So many metres nearer to the ground on one side than in the middle, there is a whole one more of it there; and what one side can have at the least and at the most.</summary>
    internal const double Nearer = 9;
    internal static readonly (double Least, double Most) Side = (0.25, 1.4);
    /// <summary>The ground on one side is no higher or lower than so many metres against the middle: else it is a wall or a drop, and nothing rises there.</summary>
    internal const double Steepest = 9;
    /// <summary>A stroke blows the ground below it bare if she is slower than the first number, and all of it as slow as the second; and as near as that, metres.</summary>
    internal static readonly (double From, double Full) Slow = (34, 14), Under = (24, 7);
    /// <summary>And at a higher speed it throws up so much more of her wakes.</summary>
    internal const double StrokeAdds = 0.35;
    /// <summary>The tip of a wing, from where she stands, in metres; and it cuts the water within so many metres over it.</summary>
    internal static readonly Vector3 Tip = new(18.6f, 4.4f, -0.6f);
    internal const double Cuts = 1.2;
    /// <summary>Dragons who fly low within so many metres of each other share what there is of it: their dust lies in one place, and whoever stands there has no more before their eyes than from one.</summary>
    internal const double Together = 40;
    /// <summary>What is heard of it is said again when it has changed so much.</summary>
    internal const double Heard = 0.08;
    /// <summary>One looks for the ground from so many metres over her feet: a slope before her is higher than she is.</summary>
    private const double LooksFrom = 5;

    private double _wait, _stroke, _loud;
    private bool _wet, _heardWet;

    internal void Step(in OwnOver now)
    {
        var moments = now.Moments;
        _wait -= now.Seconds;
        _stroke = moments.Stroke > 0 ? moments.Stroke : _stroke * Math.Exp(-now.Seconds / 0.25);
        if (now.Height is { } high)
        {
            high = Math.Max(0, high);
            var way = Way.Of(now);
            if (bares && moments.Stroke > 0) Bares(now, way, high);
            if (moments.Low >= Least && _wait <= 0) Skims(now, way, high);
        }
        Hears(moments.Low);
    }

    /// <summary>The share of one of them (<see cref="Together"/>).</summary>
    /// <param name="others">Where the others stir something up now.</param>
    internal static double SharedBy(WorldPosition at, IEnumerable<WorldPosition> others) =>
        1.0 / (1 + others.Count(o => Math.Pow(o.X - at.X, 2) + Math.Pow(o.Z - at.Z, 2) < Together * Together));

    /// <summary>She is gone, or on the ground.</summary>
    internal void Ends() => Hears(0);

    private void Hears(double low)
    {
        if (low < Least) low = 0;
        if (low == 0 ? _loud == 0 : Math.Abs(low - _loud) < Heard && _wet == _heardWet) return;
        (_loud, _heardWet) = (low, _wet);
        stage.Sounds(_wet ? 0 : low, _wet ? low : 0);
    }

    /// <summary>A heavy stroke close over the ground, as she hovers or throws herself back: all round under her it is blown away.</summary>
    private void Bares(in OwnOver now, in Way way, double high)
    {
        var wind = now.Moments.Stroke * Share(new Vector2(now.Velocity.X, now.Velocity.Z).Length(), Slow) * Share(high / now.Size, Under);
        var hard = wind * now.Leaves;
        if (hard < 0.08 || amount() == EffectsAmount.Off || stage.Below(now.Feet with { Y = now.Feet.Y + LooksFrom }, LooksFrom + high + 4) is not (var kind, { } y)) return;
        var land = Around(now.Feet, way, 8 * now.Size, y, high);
        stage.Blow(kind == GroundKind.Water ? Ringed : Bared, now.Feet with { Y = y }, way.Yaw, Tint(kind), now.Size, AirBurst.Share(amount()),
            new((float)now.Velocity.Length(), (float)hard, land.Left.Height ?? 0, land.Right.Height ?? 0, (float)(8 * now.Size), Grows(kind), 1, 1));
        if (kind != GroundKind.Water) stage.Bends(now.Feet with { Y = y }, Math.Min(1, wind));
        // What lies there is in the air already.
        _wait = Seldom;
    }

    private void Skims(in OwnOver now, in Way way, double high)
    {
        var speed = now.Velocity.Length();
        _wait = Math.Clamp(Every / Math.Max(speed, 1), Often, Seldom);
        var lead = Before * now.Size + Leads * speed;
        var at = now.Feet with { X = now.Feet.X + way.Ahead.X * lead, Z = now.Feet.Z + way.Ahead.Y * lead };
        // Not where nobody can tell, nor inside a hillside before her.
        if (stage.Below(at with { Y = at.Y + LooksFrom }, LooksFrom + high + OwnMoments.Lows.From) is not (var kind, { } y)) return;
        _wet = kind == GroundKind.Water;
        if (amount() == EffectsAmount.Off) return;
        var aside = (_wet ? WallsAside : WakesAside) * now.Size;
        var (left, right) = Around(at, way, aside, y, high);
        var hard = Math.Min(1.3, now.Moments.Low * (1 + StrokeAdds * _stroke)) * now.Leaves;
        // On a shore there is some of both.
        foreach (var wet in (ReadOnlySpan<bool>)[_wet, !_wet])
        {
            var (atLeft, atRight) = (Share(left, wet, way.Droops * -aside / now.Size), Share(right, wet, way.Droops * aside / now.Size));
            if (atLeft + atRight <= 0) continue;
            var on = wet == _wet ? kind : atLeft > 0 ? left.Kind : right.Kind;
            stage.Blow(wet ? Trough : Wake, at with { Y = y }, way.Yaw, Tint(on), now.Size, AirBurst.Share(amount()),
                new((float)speed, (float)hard, left.Height ?? 0, right.Height ?? 0, (float)aside, Grows(on), (float)atLeft, (float)atRight));
        }
        CutsWater(now, way);
    }

    /// <summary>The tip of a wing that hangs down cuts a line into the water.</summary>
    private void CutsWater(in OwnOver now, in Way way)
    {
        if (Math.Abs(way.Droops) < 0.05) return;
        var tip = Vector3.Transform(Tip with { X = way.Droops < 0 ? Tip.X : -Tip.X } * (float)now.Size, now.Attitude);
        var at = new WorldPosition(now.Feet.X + tip.X, now.Feet.Y + tip.Y, now.Feet.Z + tip.Z);
        if (stage.Below(at with { Y = at.Y + LooksFrom }, LooksFrom + Cuts * now.Size) is (GroundKind.Water, { } y))
            stage.Blow(Cut, at with { Y = y }, way.Yaw, AirDust.Tint(GroundKind.Water), now.Size, AirBurst.Share(amount()), new((float)now.Velocity.Length(), 1, 0, 0, 0, 0, 1, 1));
    }

    private readonly record struct Beside(float? Height, GroundKind Kind);

    /// <summary>How much higher or lower the ground is on both sides than in the middle; null where it is a wall or a drop.</summary>
    private (Beside Left, Beside Right) Around(WorldPosition middle, in Way way, double aside, double y, double high)
    {
        var right = new Vector2(way.Ahead.Y, -way.Ahead.X) * (float)aside;
        return (Look(-right), Look(right));

        Beside Look(Vector2 there)
        {
            var from = LooksFrom + high;
            var (kind, met) = stage.Below(new(middle.X + there.X, y + from, middle.Z + there.Y), from + Steepest);
            return new(met is { } height && Math.Abs(height - y) <= Steepest ? (float)(height - y) : null, kind);
        }
    }

    /// <summary>How much of it there is on one side, where her wing hangs so many metres higher than her middle.</summary>
    private static double Share(in Beside there, bool wet, double wing) =>
        there.Height is { } ground && there.Kind == GroundKind.Water == wet ? Math.Clamp(1 + (ground - wing) / Nearer, Side.Least, Side.Most) : 0;

    /// <summary>The colour of what flies up, as under the pegasus; but she is so heavy that out of a meadow it is the earth that comes, and not the green.</summary>
    internal static Color Tint(GroundKind kind) => kind == GroundKind.Grass ? new(0xB2, 0xA6, 0x8C, 0xFF) : AirDust.Tint(kind);

    /// <summary>Grass and leaves fly up only where some grow.</summary>
    private static float Grows(GroundKind kind) => kind switch { GroundKind.Grass => 1, GroundKind.Earth => 0.35f, _ => 0 };

    private static double Share(double at, (double From, double Full) of) => Wings.Smooth(Math.Clamp((at - of.From) / (of.Full - of.From), 0, 1));

    /// <summary>Where she goes over the ground, or looks if she stands: one metre of it, X and Z.</summary>
    /// <param name="Droops">Metres her right wing hangs higher for each metre away from her middle; below 0: lower.</param>
    private readonly record struct Way(Vector2 Ahead, double Yaw, double Droops)
    {
        internal static Way Of(in OwnOver now)
        {
            var (looks, flies) = (Vector3.Transform(Vector3.UnitZ, now.Attitude), new Vector2(now.Velocity.X, now.Velocity.Z));
            if (flies.Length() < 2) flies = new(looks.X, looks.Z);
            flies = flies.Length() < 0.01f ? Vector2.UnitY : Vector2.Normalize(flies);
            return new(flies, Math.Atan2(flies.X, flies.Y) * 180 / Math.PI, Vector3.Transform(Vector3.UnitX, now.Attitude).Y);
        }
    }
}
