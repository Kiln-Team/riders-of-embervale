// SPDX-License-Identifier: MIT
using System.Numerics;

namespace WarHorse;

internal partial interface IHuntHost
{
    /// <summary>Where her blows tear up the ground. Null: nowhere.</summary>
    IHuntGroundWorld? Earth => null;
}

/// <summary>What her blows leave on the ground, and how they still reach whoever stands in a hole she has made.</summary>
internal sealed partial class HuntMind
{
    private readonly HuntGround? _scars;

    internal HuntGround? Scarred => _scars;

    /// <summary>A blow has landed: the ground there is torn up (<see cref="HuntGround.Struck"/>).</summary>
    private void Scars(HuntScar kind, Vector3 at, Vector3 way = default, float size = 0, double over = 0) => _scars?.Struck(kind, at, way, size, over);

    /// <summary>
    /// The same for what she does again and again: her leaps, slams, sweeps, kicks, claws, gobs and lines of fire. Those tear up as much as her health goes down (<see cref="HuntNumbers.DigsInAll"/>), and the others only strike the
    /// ground, or burn it black: a fight that takes twice as long, and somebody who takes for ever, leave no more holes than any other.
    /// </summary>
    private void Scratches(HuntScar kind, Vector3 at, Vector3 way = default, float size = 0, double over = 0)
    {
        var digs = Spends(kind);
        if (digs) _blowsDug++;
        _scars?.Struck(kind, at, way, size, over, digs);
    }

    /// <summary>Whether she still has some of her share. Where she lands without a hole she spends nothing: what she would have torn up there is left for her hands, her tail and her fire, or the clearing stays half whole.</summary>
    private bool Spends(HuntScar kind)
    {
        _blowsAll++;
        if (_bitten >= HuntNumbers.DigsAtFirst + HuntNumbers.DigsInAll * Math.Clamp((1 - _steed.Health) / (1 - HuntNumbers.WeakAt), 0, 1)) return false;
        _bitten += kind switch { HuntScar.Trench => 8, HuntScar.Swipe or HuntScar.Lash => 5, HuntScar.Slam or HuntScar.Pounce => 6, HuntScar.Claw => 2, _ => 1 };
        return true;
    }
    private int _bitten, _blowsDug, _blowsAll;

    /// <summary>Her weight still breaks what stands there. Leave a black patch on the surface, unless her fire already does that.</summary>
    private void LandsFlat(Vector3 at, float size = 5, bool burnt = false)
    {
        _scars?.Struck(HuntScar.Pounce, at, size: size, digs: false);
        if (!burnt) Scars(HuntScar.Burnt, at, size: size / 2);
    }

    /// <summary>What one of the blows from her feet leaves. Her bites, snaps, the quick wing blows and the lunge leave nothing; the gob digs where it bursts.</summary>
    private void Marks(HuntBlow blow)
    {
        if (_scars is null || _way is not { } way) return;
        // In a leap she has turned.
        var turn = HuntWay.Level(blow == HuntBlow.Leap ? way.Yaw : _blowYaw);
        Vector3 To(float right, float ahead) => Vector3.Transform(new Vector3(right, 0, ahead), turn);
        // The middle of where one sees the blow go.
        Vector3 Seen() => way.Feet + Vector3.Transform(HuntStroke.Seen(blow).At, turn);
        const float size = DragonNumbers.MadeAt;
        // A hand raking the ground, from where the claws' ends meet it to where they leave it (out/dragon/fight2/CLIPS.md).
        void Rakes(Vector3 from, Vector3 to) => Scratches(HuntScar.Claw, way.Feet + Vector3.Transform(from, turn), Vector3.Transform(to - from, turn), (to - from).Length());
        switch (blow)
        {
            case HuntBlow.Drops: LandsFlat(way.Feet + To(0, 1.8f * size), 4.5f); break;
            // Both hands come down: the ground between them breaks in. The first comes from higher up than those out of it.
            case HuntBlow.Slam: Scratches(HuntScar.Slam, Seen(), Ahead, size: 5); break;
            case HuntBlow.SlamAgain or HuntBlow.SlamLast: Scratches(HuntScar.Slam, Seen(), Ahead, size: 4); break;
            case HuntBlow.ClawLeft: Rakes(new(-4.3f, 0, 4.37f), new(-3.4f, 0, 3.7f)); break;
            case HuntBlow.ClawRight: Rakes(new(4.22f, 0, 3.99f), new(3.29f, 0, 3.29f)); break;
            // Her weight comes down on what her fire has burnt under her: what grows there burns.
            case HuntBlow.Belly:
                LandsFlat(way.Feet + To(0, 1.4f), 4, burnt: true);
                Scars(HuntScar.Cloud, Seen(), size: 5);
                break;
            case HuntBlow.Leap: LandsFlat(way.Feet + To(0, HuntNumbers.ShockAhead)); break;
            // The wing goes from beside her nose to behind her tail.
            case HuntBlow.SwipeLeft: Scratches(HuntScar.Swipe, way.Feet, To(-0.94f, -0.34f), 14); break;
            case HuntBlow.SwipeRight: Scratches(HuntScar.Swipe, way.Feet, To(0.94f, -0.34f), 14); break;
            case HuntBlow.SwipeBoth:
                Scratches(HuntScar.Swipe, way.Feet, To(-0.94f, -0.34f), 16);
                Scratches(HuntScar.Swipe, way.Feet, To(0.94f, -0.34f), 16);
                break;
            // It opens as her jet runs along it.
            case HuntBlow.Line: Scratches(HuntScar.Trench, way.Feet + To(0, HuntStroke.LineFrom), To(0, 1), HuntStroke.LineTo - HuntStroke.LineFrom, 1.3); break;
            case HuntBlow.KickLeft or HuntBlow.KickRight: Scratches(HuntScar.Kick, Seen()); break;
            case HuntBlow.LashLeft or HuntBlow.LashRight or HuntBlow.LashLeftAgain or HuntBlow.LashRightAgain: Scratches(HuntScar.Lash, way.Feet, To(0, -1), 9.5f); break;
            case HuntBlow.Fire or HuntBlow.FireBack: Scars(HuntScar.Fan, way.Feet, To(0, 1), HuntStroke.FanTo); break;
        }
    }

    /// <summary>Her head has come down on the ground, dazed as she is.</summary>
    private bool _headFell;
    private (float Height, double Since)? _restsAt;

    /// <summary>It breaks a level place into what stands beside it: there somebody finishes her (<see cref="HuntGround.HeadFalls"/>).</summary>
    /// <param name="feet">Where the game has her, and <paramref name="lies"/> how. Not <see cref="HuntWay.Feet"/>: that is the ground right under her, and her body rests on the highest ground round it. In what a fight has torn up that was
    /// 0.8 m over it, and the place came out so much too low (12-25, on the lab's server).</param>
    private void HeadFalls(Vector3 feet, Quaternion lies)
    {
        if (_headFell || Stage != HuntStage.Dazed || _in < DragonFeel.HeadFalls) return;
        // The body may still be sinking after the clip's impact. Allow a short spell at one height, at most half a second in all.
        if (_restsAt is not { } rest || Math.Abs(feet.Y - rest.Height) > 0.03f) _restsAt = (feet.Y, _in);
        if (_in - _restsAt.Value.Since < 0.15 && _in - DragonFeel.HeadFalls < 0.5) return;
        (_headFell, _restsAt) = (true, null);
        _scars?.HeadFalls(feet, lies, Last, HuntNumbers.Once(HuntClips.DazedIn) - _in - 0.3);
    }

    /// <remarks>Whoever is flying out of there needn't climb out.</remarks>
    private void Grounds(double seconds)
    {
        if (_scars is null) return;
        // At her head even somebody knocked down, and a mount whose rider is away, mustn't have earth thrown up under them.
        if (_scars.MakingPlace) _scars.Step(seconds, [.. _hunters.Values.Select(h => h.Now.At), .. _groundMounts.Where(m => !m.Flies).Select(m => m.At)]);
        else _scars.Step(seconds, [.. _hunters.Values.Where(h => h.Now.Up && !Lies(h.Now.Entity)).Select(h => h.Now.At)]);
    }

    private IReadOnlyList<HuntMount> _groundMounts = [];

    /// <summary>Metres somebody stands under the ground as it was, by what has been dug.</summary>
    private float Sunk(Vector3 at) => _floor?.Dug(at) ?? 0;

    /// <summary>For so many directions round her, from straight ahead to the right, how high the wall of her own hole stands there; and in which step that was looked at.</summary>
    private readonly float[] _walls = new float[36];
    private double _walledAt = double.NaN;

    /// <summary>
    /// She stands in a hole of her own, and that way its wall is right before her mouth: a jet or a line of fire would strike it and dig itself out through it. Then she gives something else, or a
    /// gob, which goes over the rim. Only what has been dug counts: on a slope, and in a dip that was there before her, she breathes as ever.
    /// </summary>
    /// <param name="side">Degrees to the right of how she looks.</param>
    private bool IsWalled(float side)
    {
        if (_floor is not { IsDug: true } floor || _way is not { } way || floor.Dug(way.Feet) is var deep && deep < HuntNumbers.SunkFrom) return false;
        if (_walledAt != _clock)
        {
            _walledAt = _clock;
            for (var i = 0; i < _walls.Length; i++)
            {
                var (along, most) = (Vector3.Transform(Vector3.UnitZ, HuntWay.Level(way.Yaw + 360f / _walls.Length * i)), 0f);
                for (var far = HuntNumbers.WallFrom; far <= HuntNumbers.WallTo; far += 1)
                    if (way.Feet + along * far is var at && floor.First(at) is { } was && floor.Height(at) is { } now) most = Math.Max(most, deep + now - was);
                _walls[i] = most;
            }
        }
        var one = (int)MathF.Round(side * _walls.Length / 360);
        return _walls[(one % _walls.Length + _walls.Length) % _walls.Length] >= HuntNumbers.WalledFrom;
    }

    /// <summary>And so that fire of hers wouldn't get out of there: the line where it is drawn, the jet, which goes from side to side, before her or at whom it is for.</summary>
    private bool IsWalled(HuntBlow blow, Vector3 off) => blow == HuntBlow.Line ? IsWalled(HuntStroke.Turn(blow, off)) : HuntStroke.IsFire(blow) && (IsWalled(0) || IsWalled(HuntStroke.Side(off)));

    /// <summary>A place as if nothing had been dug under it: whoever stands in a crater, and she in hers, is reached as on the meadow it was. What flies over one is left where it is.</summary>
    private Vector3 Undug(Vector3 at) => Sunk(at) is var deep && deep > 0 && _floor!.First(at) is { } was ? at with { Y = at.Y + Math.Clamp(was - at.Y, 0, deep) } : at;
}
