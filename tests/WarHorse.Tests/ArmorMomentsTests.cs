// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Text.RegularExpressions;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>What an armour shows and sounds at the moments only the server knows (<see cref="ArmorMoments"/>), told by the real events and the real director.</summary>
[Collection(nameof(HorseEvents))]
public sealed class ArmorMomentsTests : IMomentStage, IEffectStage, IDisposable
{
    private static readonly EntityId Owner = new(1), Horse = new(500), Bare = new(501), Unknown = new(502);
    private const string Armor = "l2";

    private static ArmorOnce Ground(string look, ArmorMoment when, float ahead = 0) => new(Armor, look, when, null, new(0, 0.05f, ahead), Quaternion.Identity, 2);
    private static readonly ArmorOnce[] Rows =
    [
        Ground("gather", ArmorMoment.Arrive), Ground("scatter", ArmorMoment.Leave), Ground("seal", ArmorMoment.Mount), Ground("ring", ArmorMoment.Land, 1) with { Size = 1.3 },
        Ground("stop", ArmorMoment.Stop), Ground("fall", ArmorMoment.Down), new(Armor, "up", ArmorMoment.Up, Slot.Chest, default, Quaternion.Identity, 1),
        new("l4", "other", ArmorMoment.Mount, null, default, Quaternion.Identity, 1),
    ];
    private static readonly ArmorSound[] Sounds = [new(Armor, "chord", ArmorMoment.Arrive), new(Armor, "leaf", ArmorMoment.Stop), new("l4", "roots", ArmorMoment.Arrive)];
    private static readonly ArmorInstead[] Instead = [new(Armor, "open", "stirrup"), new("l1", "tone-1", "whinny"), new("l1", "tone-3", "whinny")];

    private readonly List<(ArmorOnce Row, (WorldPosition At, Quaternion Turn)? Ground, ShowWord Word)> _shown = [];
    private readonly List<(string Cue, EntityId On)> _heard = [];
    private readonly Dictionary<EntityId, EntityTransform> _bodies = [];
    private readonly Dictionary<EntityId, string?> _wears = new() { [Horse] = Armor, [Bare] = null };
    private Func<WorldPosition, double?> _ground = _ => null;
    private EffectsAmount _amount = EffectsAmount.Full;
    private readonly ArmorMoments _moments;
    private readonly HorseEffectDirector _director;

    public ArmorMomentsTests()
    {
        HorseEvents.Reset();
        _moments = new(this, Rows, Sounds, Instead, () => _amount);
        _director = new(this, () => _amount) { Tells = _moments.Happens };
        _director.Listen();
        _moments.Listen();
        foreach (var horse in new[] { Horse, Bare, Unknown }) _bodies[horse] = new(new(100, 10, 200), Quaternion.Identity, Vector3.One);
    }

    public void Dispose()
    {
        _director.Stop();
        _moments.Stop();
        HorseEvents.Reset();
    }

    string? IMomentStage.ArmorOn(EntityId horse) => _wears.GetValueOrDefault(horse);
    EntityTransform? IMomentStage.Where(EntityId horse) => _bodies.TryGetValue(horse, out var at) ? at : null;
    double? IMomentStage.Ground(WorldPosition below) => _ground(below);
    void IMomentStage.Show(EntityId horse, ArmorOnce row, (WorldPosition At, Quaternion Turn)? ground, ShowWord word) => _shown.Add((row, ground, word));
    void IMomentStage.Sound(string cue, EntityId horse) => _heard.Add((cue, horse));

    EntityTransform? IEffectStage.TransformOf(EntityId entity) => _bodies.TryGetValue(entity, out var at) ? at : null;
    WorldPosition? IEffectStage.LiesAt(EntityId owner) => null;
    EntityId IEffectStage.HorseOf(EntityId owner) => Horse;
    bool IEffectStage.IsArmoured(EntityId entity) => false;
    VfxHandle IEffectStage.PlayAt(string look, WorldPosition at, double yawDegrees, float count, TimeSpan lifetime) => new(1);
    VfxHandle IEffectStage.PlayOn(string look, EntityId entity, float count, TimeSpan lifetime) => new(1);
    void IEffectStage.Stop(VfxHandle handle) { }

    private static HorseMoment At(EntityId horse) => new(horse, Owner, EntityId.None);
    private void Run(double seconds)
    {
        for (var left = seconds; left > 1e-9; left -= 0.04)
        {
            _moments.Advance(0.04);
            _director.Advance(0.04);
        }
    }
    private string[] Looks
    {
        get
        {
            string[] looks = [.. _shown.Select(s => s.Row.Look)];
            _shown.Clear();
            return looks;
        }
    }

    [Fact]
    public void EachMomentShowsWhatTheArmourHasForIt()
    {
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(2);
        Assert.Equal(["gather"], Looks);
        Assert.Equal([("chord", Horse)], _heard);
        HorseEvents.RaiseMounted(At(Horse), null!);
        Assert.Equal(["seal"], Looks);
        HorseEvents.RaiseLanded(At(Horse), null!);
        Assert.Equal(["ring"], Looks);
        HorseEvents.RaiseLeaving(At(Horse), null!);
        Assert.Equal(["scatter"], Looks);
    }

    /// <summary>A horse that was out and far off is fetched: it has no new body, and it comes all the same.</summary>
    [Fact]
    public void AFetchedHorseComesToo()
    {
        HorseEvents.RaiseArriving(Owner, new(100, 10, 200), 0, null!);
        Run(HorseEvents.ArrivalLead + 1);
        Assert.Equal(["gather"], Looks);
    }

    [Fact]
    public void ABareHorseAWildOneAndOneThatOnlyChangesItsBodyShowNothing()
    {
        foreach (var horse in new[] { Bare, Unknown })
        {
            HorseEvents.RaiseArrived(At(horse), null!);
            HorseEvents.RaiseMounted(At(horse), null!);
            Run(1);
        }
        HorseEvents.RaiseArrived(At(Horse) with { OnTheSpot = true }, null!);
        HorseEvents.RaiseLeaving(At(Horse) with { OnTheSpot = true }, null!);
        Run(1);
        Assert.Empty(Looks);
        Assert.Empty(_heard);
    }

    /// <summary>It falls, and Kiln has taken its body away by then: it is shown where it was. Helped up it doesn't come as from home.</summary>
    [Fact]
    public void AFallIsShownWhereItWasAndGettingUpIsNoComing()
    {
        HorseEvents.RaiseArrived(At(Horse), null!);
        Run(1);
        _ = Looks;
        _bodies.Remove(Horse);
        HorseEvents.RaiseDowned(At(Horse), null!);
        var (row, ground, _) = Assert.Single(_shown);
        Assert.Equal(("fall", 100.0, 200.0), (row.Look, ground!.Value.At.X, ground.Value.At.Z));
        _shown.Clear();
        _bodies[Horse] = new(new(100, 10, 200), Quaternion.Identity, Vector3.One);
        HorseEvents.RaiseArrived(At(Horse), null!);
        HorseEvents.RaiseRevived(At(Horse), null!);
        Run(2);
        Assert.Null(Assert.Single(_shown).Ground);         // on its chest
        Assert.Equal(["up"], Looks);
    }

    [Fact]
    public void PullingUpFromAGallopCountsAndNothingSlower()
    {
        void Goes(params (HorseGait To, double For)[] gaits)
        {
            var from = HorseGait.Standing;
            foreach (var (to, seconds) in gaits)
            {
                HorseEvents.RaiseGaitChanged(At(Horse), from, to, null!);
                from = to;
                Run(seconds);
            }
        }
        Goes((HorseGait.Gallop, 3), (HorseGait.Canter, 0.5), (HorseGait.Trot, 0.5), (HorseGait.Walk, 0.5), (HorseGait.Standing, 1));
        Assert.Equal(["stop"], Looks);
        Assert.Equal([("leaf", Horse)], _heard);
        Goes((HorseGait.Canter, 3), (HorseGait.Standing, 1));
        Goes((HorseGait.Gallop, 3), (HorseGait.Walk, ArmorMoments.StopsWithin + 1), (HorseGait.Standing, 1));
        Goes((HorseGait.Walk, 1), (HorseGait.Standing, 1));
        Assert.Empty(Looks);
        Assert.Single(_heard);

        // It goes, or the world ends, in the middle of a gallop: the body that gets its number next has not galloped.
        foreach (var over in new Action[] { () => HorseEvents.RaiseLeaving(At(Horse), null!), () => HorseEvents.RaiseDowned(At(Horse), null!), _moments.Forget })
        {
            Goes((HorseGait.Gallop, 3), (HorseGait.Canter, 0.1));
            over();
            _ = Looks;
            HorseEvents.RaiseGaitChanged(At(Horse), HorseGait.Walk, HorseGait.Standing, null!);
            Run(1);
            Assert.DoesNotContain("stop", Looks);
        }
    }

    [Fact]
    public void TheServersAmountOfEffectsCountsAndSoundsAreNoEffects()
    {
        _amount = EffectsAmount.Reduced;
        _moments.Happens(Horse, ArmorMoment.Land);
        Assert.Equal(new(0.5, 0.5, 1.3), Assert.Single(_shown).Word);
        _shown.Clear();
        _amount = EffectsAmount.Off;
        _moments.Happens(Horse, ArmorMoment.Arrive);
        Assert.Empty(_shown);
        Assert.Equal([("chord", Horse)], _heard);
    }

    /// <summary>A circle on a hillside lies on it, whichever way the horse faces, and where it isn't known how the ground goes it is level.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(70)]
    [InlineData(-130)]
    public void ACircleLiesOnTheGround(double yaw)
    {
        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180));
        _bodies[Horse] = new(new(100, 10, 200), facing, Vector3.One);
        double High(double x, double z) => 10 + 0.3 * (x - 100) - 0.2 * (z - 200);
        _ground = p => High(p.X, p.Z);
        _moments.Happens(Horse, ArmorMoment.Land);
        var (at, turn) = Assert.Single(_shown).Ground!.Value;
        var up = Vector3.Transform(Vector3.UnitY, turn);
        Assert.InRange(Vector3.Distance(up, Vector3.Normalize(new(-0.3f, 1, 0.2f))), 0, 0.001f);
        Assert.Equal(High(at.X, at.Z) + 0.05 / up.Y, at.Y, 0.002);              // a metre ahead, and on the hill there
        var ahead = Vector3.Transform(Vector3.UnitZ, turn);
        Assert.InRange(Vector3.Dot(Vector3.Normalize(ahead with { Y = 0 }), Vector3.Transform(Vector3.UnitZ, facing)), 0.98f, 1.001f);

        // By an edge, or where nobody can say.
        _shown.Clear();
        _ground = p => p.X > 100.5 ? null : 10;
        _moments.Happens(Horse, ArmorMoment.Land);
        _ground = p => p.X > 100.5 ? 3 : 10;
        _moments.Happens(Horse, ArmorMoment.Land);
        Assert.All(_shown, s => Assert.Equal(1, Vector3.Transform(Vector3.UnitY, s.Ground!.Value.Turn).Y, 0.0001));
    }

    /// <summary>In place of a sound every horse has, exactly where that would be heard; several at once are a chord.</summary>
    [Fact]
    public void AnArmourHasSoundsInPlaceOfTheHorses()
    {
        Assert.Equal(["open"], _moments.InsteadOf("stirrup", Horse)!);
        Assert.Null(_moments.InsteadOf("whinny", Horse));
        Assert.Null(_moments.InsteadOf("stirrup", Bare));
        Assert.Null(_moments.InsteadOf("stirrup", EntityId.None));
        _wears[Horse] = "l1";
        Assert.Equal(["tone-1", "tone-3"], _moments.InsteadOf("whinny", Horse)!);
    }

    /// <summary>What stands in place of a sound: that sound is one the server plays, or it would never be heard.</summary>
    [Fact]
    public void WhatIsReplacedIsASoundTheServerPlays()
    {
        Assert.NotEmpty(ArmorRows.Instead);
        var director = File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "src", "Sounds", "HorseSounds.cs"));
        // A call of the horse's voice, body or saddle with that cue (mounts/horse.json), and one that is made.
        Assert.All(ArmorRows.Instead, i => Assert.Contains(Enum.GetValues<Call>(), call =>
            Mounts.Default.Voice.CueOf(call) == i.Of && Regex.IsMatch(director, $"(Play|After)\\([^;]*Call\\.{call}\\b")));
        Assert.All(ArmorRows.Told, r => Assert.True(r.When >= ArmorMoment.Arrive || r.When == ArmorMoment.Land, $"{r.Look} at {r.When}"));
        Assert.All(ArmorRows.ToldSounds, s => Assert.True(s.When >= ArmorMoment.Arrive || s.When == ArmorMoment.Land, $"{s.Cue} at {s.When}"));
        Assert.All(ArmorRows.Heard, r => Assert.Contains(r.When, new[] { ArmorMoment.Step, ArmorMoment.Beat, ArmorMoment.Kick, ArmorMoment.Rear }));
    }
}
