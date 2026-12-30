// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

internal sealed partial class OwnRide
{
    private readonly List<Vector3> _bystanders = [];
    private readonly List<OwnFoe> _inFire = [];
    private OwnFire? _besideFire;
    private Func<Vector3, Vector3, bool?>? _besideClear;
    private Func<OwnBlowKind, bool>? _besideReady;
    private Func<OwnBlow, Vector3, bool>? _besideTry;
    private Action? _besideStop;

    private bool? ClearBeside(Vector3 from, Vector3 to) =>
        _feet is { } feet && !WaitsForSolids && !feet.Blocked(from, to) && host.Clear(World(from), World(to)) == true;

    internal bool TryBesideBlow(OwnBlow blow, Vector3 foe)
    {
        var feet = _feet!;
        Vector3? waveFrom = null;
        if (blow == OwnBlow.Slam && DragonPrey.Flat(foe - feet.Feet) > OwnBeside.SlamApproachMax * _size)
        {
            // She can finish her approach a few degrees off. Put the wave between
            // her hands, on the clear line she chose. Commit to that spot at the sign.
            var aim = HuntWay.YawOf(foe - feet.Feet);
            if (MathF.Abs(HuntWay.Off(feet.Yaw, aim)) > OwnNumbers.StepsFrom) return false;
            var from = feet.Feet + Vector3.Transform(OwnBlows.Seen(blow, _size).At, HuntWay.Level(aim));
            if (ClearBeside(from + Vector3.UnitY, foe + Vector3.UnitY) != true) return false;
            waveFrom = from;
        }
        return BeginBlow(blow, feet.Feet, feet.Yaw, slot: 0, alone: true, waveFrom: waveFrom);
    }

    private void StopBeside()
    {
        Beside.Stop();
        if (_feet is { } feet) feet.Bystanders = [];
        StopBesideFire();
    }

    private void StopBesideFire()
    {
        if (_besideFire is null) return;
        _besideFire = null;
        _aiming?.Ends();
        _looks.Shuts();
        Gathers(0);
        host.BreathesAlone(_body, null);
    }

    // A nearby stranger is no reason for a new fight. The wave must have a clear path
    // from its center as well as from her feet. Check it again on every advancing edge.
    private void BesideFoes(List<OwnFoe> foes, Vector3 center, double radius)
    {
        Add(Beside.Foe);
        foreach (var other in Beside.Others) Add(other);

        void Add(EntityId id)
        {
            if (id.IsNone || id.IsPlayer || id == _body || host.PositionOf(id) is not { } place || host.AtBase(place)) return;
            var at = Off(place);
            if (Vector3.Distance(center, at) > radius || Vector3.Distance(_bystanders[0], at) > Balance.GuardRange ||
                !OwnBeside.Valid(host.TargetOf(id), id == Beside.Foe && Beside.Retaliates)) return;
            var feet = _feet!.Feet;
            if (!OwnBeside.Reaches(feet, at, _size, _besideClear ??= ClearBeside) ||
                center != feet && ClearBeside(center + Vector3.UnitY, at + Vector3.UnitY) != true) return;
            foes.Add(new(id, at, host.FoeKindOf(id)));
        }
    }

    // Keep the jet, accrued heat and cooldown separate from ridden fire. No patches,
    // terrain strikes, tree listener or nearby-creature scan on this path.
    private void BurnsBeside(double seconds, Vector3 at, Quaternion attitude)
    {
        if (!Beside.IsBreathing)
        {
            StopBesideFire();
            return;
        }
        _besideFire ??= new OwnFire(this);
        var clip = _looks.Aims ? _looks.Clip : (_looks.Set.OnFeet(_feet!.Clip) ?? _looks.Set.OnFeet(OwnGround.Stand))?.Clip ?? _looks.Clip;
        var mouth = at + Vector3.Transform(OwnHead.Mouth(clip.Name, OwnClipSet.Walks(clip) ? Math.Clamp(_feet!.Turn, -1, 1) : 0,
            _poses.Side, _poses.Height) * _size, attitude);
        var target = Beside.BreathTarget;
        var reach = MathF.Min(OwnBeside.BreathRangeMax * _size, Vector3.Distance(mouth, target) + 1);
        if (!(reach > 1.1f) || ClearBeside(_feet!.Feet + Vector3.UnitY * _size, mouth) != true ||
            ClearBeside(mouth, target) != true || OwnBeside.IsPlayerInFire(mouth, target, _bystanders))
        {
            Abort();
            return;
        }
        _inFire.Clear();
        _inFire.Add(new(Beside.Foe, target - Vector3.UnitY * (float)OwnNumbers.FoeHigh, host.FoeKindOf(Beside.Foe)));
        var aim = Vector3.Normalize(target - mouth);
        _aiming!.Step(seconds, aim, mouth - aim * 2, mouth, attitude, _poses, _inFire, !_looks.Aims);
        if (_looks.Aims && _aiming.On) _poses = _aiming.Poses;
        var jet = Vector3.Normalize(Vector3.Transform(OwnHead.Way(_poses.Side, _poses.Height), attitude));
        var burns = _looks.Burns && Beside.BreathBurns;
        if (burns && (OwnBeside.IsPlayerInFire(mouth, mouth + jet * reach, _bystanders) || _feet.Blocked(mouth, mouth + jet * reach)))
        {
            Abort();
            return;
        }
        foreach (var burn in _besideFire.Step(seconds, burns, mouth, jet, _inFire, Beside.Foe, reach,
            OwnBeside.Heat * host.Rules.DamageFactor * CareNow.Strength, leavesPatches: false))
        {
            Beside.Hit();
            host.BurnAlone(Rider, burn, Beside.Retaliates);
        }
        if (_looks.Lights) host.BreathesAlone(_body, new OwnBreath(burns, World(mouth), jet, _besideFire.Meets, reach));

        void Abort()
        {
            Beside.EndBreath(_clock);
            StopBesideFire();
        }
    }
}
