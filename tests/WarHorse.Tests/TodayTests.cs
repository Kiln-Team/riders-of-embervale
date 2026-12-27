// SPDX-License-Identifier: MIT
using System.Numerics;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// The horse, the pegasus and the herds of 2026-12-23, when both had been accepted: whole rides, every number, and every name that stands in a save, in a
/// graph or in another player's game. The files in today/ were written by the code of that day (commit 8aaedd3), before one mount after the other was
/// described in a file of its own. Whatever is built since then, these two stay as they were.
/// </summary>
public sealed class TodayTests
{
    private static Reins Reins => Mounts.Default.Reins;

    // ------------------------------------------------------------------------------------------------------------ whole rides

    [Theory]
    [InlineData("ride-bay.txt", "bay", null)]
    [InlineData("ride-black.txt", "black", "0.9 0.8 0.7 0.95 0.6 0.75")]
    [InlineData("ride-pegasus.txt", "pegasus", null)]
    public void ARideOnTheGroundIsWhatItWas(string file, string coat, string? gifts)
    {
        using var ride = new Outing(coat, Gifts(gifts));
        ride.OnTheGround();
        Frozen.Same(file, ride.Lines);
    }

    [Theory]
    [InlineData("flight.txt", null)]
    [InlineData("flight-gifted.txt", "0.9 0.8 0.7 0.95 0.6 0.75 0.9")]
    public void AFlightIsWhatItWas(string file, string? gifts)
    {
        using var ride = new Outing("pegasus", Gifts(gifts));
        ride.InTheAir();
        Frozen.Same(file, ride.Lines);
    }

    private static HorseGifts? Gifts(string? text)
    {
        if (text is null) return null;
        var g = text.Split(' ').Select(word => double.Parse(word, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        return new(g[0], g[1], g[2], g[3], g[4], g[5], g.Length > 6 ? g[6] : 0);
    }

    /// <summary>One ride through the real code of the saddle, and everything it asked of the game.</summary>
    internal sealed class Outing : IDisposable
    {
        private const double Dt = 1 / 60.0;
        private static readonly CharacterKey Owner = new(5, new Guid("11111111-1111-1111-1111-111111111111"));
        private static readonly EntityId Rider = new(16), Horse = new(2048), Foe = new(3000);

        private readonly FakeWorld _world = new() { SeatBody = Horse, CanDrive = true, KnowsFeet = true, CanMoveRiders = true };
        private readonly FakeSky? _sky;
        private readonly SaddleCoordinator _saddle;
        private readonly Moments _moments = new();
        private readonly HorseWind _wind = new(WarHorse.Mounts.Default.Gaits);
        private readonly HorseBody _body;
        private readonly Dictionary<string, int> _read = [];
        private PlayerInputButtons _held;
        private (HorseGait, RiderAct)? _shown;
        private ulong _step;
        internal double Yaw, Pitch = Wings.LevelLook;

        internal List<string> Lines { get; } = [];

        internal Outing(string coat, HorseGifts? gifts)
        {
            _world.Characters[Rider] = Owner;
            _world.Places[Horse] = new(100, 0, -40);
            _world.Yaws[Horse] = 35;
            _world.Places[Rider] = SaddleRoom.InWorld(_world.TransformOf(Horse)!.Value, new(-1.6f, 0, -1.2f));
            _world.Yaws[Rider] = 90;
            _world.SetHealth(Horse, 500, 500);
            _world.SetHealth(Foe, 500, 500);
            _world.Enemies.Add(Foe);
            _world.Places[Foe] = new(5000, 0, 5000);
            if (Liveries.Flies(coat)) _world.Sky = _sky = new FakeSky(_world, Horse) { Tells = true };
            _saddle = new SaddleCoordinator(_world, new SaddleCombatEngine(_world), null!) { WindOf = _ => _wind };
            _body = new HorseBody(Horse, Owner, default, coat, gifts);
            _saddle.Offer(_body);
        }

        public void Dispose() => _moments.Dispose();

        internal void OnTheGround()
        {
            Mounts();
            Go("walk", 2, new(0, 0.3f));
            Go("trot", 2, new(0.2f, 0.6f));
            Go("canter", 2, new(0, 1));
            Go("canter-right", 2.5, Vector2.Normalize(new(1, 1)));
            Go("canter-left", 2, Vector2.Normalize(new(-1, 1)));
            Go("gallop", 2.5, new(0, 1), PlayerInputButtons.Sprint);
            _world.Places[Foe] = Ahead(9);
            Go("tramples", 1.5, new(0, 1), PlayerInputButtons.Sprint);
            Go("gallop-left", 2, Vector2.Normalize(new(-1, 1)), PlayerInputButtons.Sprint);
            Go("leap", 0.1, new(0, 1), PlayerInputButtons.Sprint | PlayerInputButtons.Jump);
            Go("leapt", 1.5, new(0, 1), PlayerInputButtons.Sprint);
            Go("stops", 1.8, new(0, -1));
            Go("on-the-spot", 1.5, new(1, 0));
            Go("rests", 1, default);
            _world.Places[Foe] = Ahead(1.6);
            _world.Dodge = true;
            Go("rears", 0.2, default);
            _world.Dodge = false;
            Go("reared", 3, default);
            _world.Places[Foe] = Ahead(-2.2);
            _world.Dodge = true;
            Go("kicks", 0.2, new(0, -0.6f));
            _world.Dodge = false;
            Go("kicked", 2, default);
            Go("back", 1.5, new(0, -1));
            _world.Stance = RiderStance.Guards;
            Go("aside", 1.5, new(1, 0));
            Go("aside-ahead", 1.5, Vector2.Normalize(new(-1, 1)));
            _world.Stance = RiderStance.None;
            Go("hop", 0.1, default, PlayerInputButtons.Jump);
            Go("hopped", 1.5, default);
            Go("trot-off", 2, new(0, 0.6f));
            Go("stops-short", 1.5, new(0, -1));
            // A lake across its way: slowly deeper, deep enough to float, and out again.
            var (from, way) = (Flat.Of(_world.Places[Horse]), _world.Yaws[Horse]);
            _world.Lake = at =>
            {
                var gone = (at.X - from.X) * Math.Sin(way * Math.PI / 180) + (at.Z - from.Z) * Math.Cos(way * Math.PI / 180);
                return Math.Clamp(Math.Min((gone - 6) * 0.25, (46 - gone) * 0.25), 0, 3);
            };
            Go("into-the-lake", 6, new(0, 1));
            Go("treads", 2, default);
            Go("turns-in-it", 1.5, new(1, 0.4f));
            Go("turns-back", 1.5, new(-1, 0.4f));
            Go("out-of-it", 10, new(0, 1), PlayerInputButtons.Sprint);
            Go("runs-out", 4, default);
            Go("long-gallop", 32, new(0, 1), PlayerInputButtons.Sprint);
            Go("pulls-up", 3, new(0, -1));
            GetsOff();
        }

        internal void InTheAir()
        {
            Mounts();
            Go("takes-off", 0.4, default, PlayerInputButtons.Jump);
            Go("rises", 2, default);
            Pitch = 40;
            Go("climbs", 14, new(0, 1), PlayerInputButtons.Sprint, rested: true);
            Pitch = Wings.LevelLook;
            Go("levels", 3, new(0, 1));
            Yaw += 80;
            Go("turns-right", 3, new(0, 1));
            Yaw -= 150;
            Go("turns-left", 3.5, new(0, 1), PlayerInputButtons.Sprint);
            Go("lets-go", 3, default);
            Go("aside", 2, new(1, 0));
            Pitch = -55;
            Go("dives", 1.5, new(0, 1), PlayerInputButtons.Sprint);
            Pitch = 25;
            Go("pulls-out", 2.5, new(0, 1));
            Pitch = Wings.LevelLook;
            Go("brakes", 3, new(0, -1));
            Lands("comes-down", default);
            Go("stands", 1.5, default);
            Go("trots-on", 2, new(0, 0.6f));
            // And off from a gallop.
            Go("gallops", 3, new(0, 1), PlayerInputButtons.Sprint);
            Go("takes-off-running", 0.4, new(0, 1), PlayerInputButtons.Sprint | PlayerInputButtons.Jump);
            Go("flies", 4, new(0, 1), PlayerInputButtons.Sprint, rested: true);
            Lands("lands-running", new(0, 1));
            Go("runs-on", 2, new(0, 1));
            Go("rests", 5, default);
            // Down head first: it hurts.
            Go("takes-off-again", 0.4, default, PlayerInputButtons.Jump);
            Pitch = 40;
            Go("climbs-again", 6, new(0, 1), PlayerInputButtons.Sprint, rested: true);
            Pitch = -60;
            Go("crashes", 5, new(0, 1), PlayerInputButtons.Sprint, until: () => !_sky!.Has);
            Go("gets-up", 4, default);
            GetsOff();
            Assert.Equal((3, 2), (_sky!.TakeOffs, _sky.TouchDowns));
            Assert.Single(_moments.Crashes);
        }

        private void Lands(string what, Vector2 stick)
        {
            Go(what, 40, stick, PlayerInputButtons.Sneak, until: () => !_sky!.Has);
            Assert.False(_sky!.Has, "it never came down");
        }

        private void Mounts()
        {
            _world.Press(Rider, Horse);
            Go("gets-on", 3, default);
            Assert.Contains("Mounted", _moments.Names);
            Yaw = _world.Yaws[Horse];
        }

        private void GetsOff()
        {
            Go("gets-off", 0.1, default, PlayerInputButtons.Sneak);
            Go("is-off", 3, default);
            Assert.Contains("Dismounted", _moments.Names);
        }

        private WorldPosition Ahead(double metres)
        {
            var at = Flat.Of(_world.Places[Horse]).Along(_world.Yaws[Horse], metres);
            return new(at.X, _world.Places[Horse].Y, at.Z);
        }

        private void Go(string what, double seconds, Vector2 stick, PlayerInputButtons hold = 0, bool rested = false, Func<bool>? until = null)
        {
            for (var i = 1; i <= (int)Math.Round(seconds / Dt) && until?.Invoke() != true; i++)
            {
                if (rested) _wind.Fly(1, new AirEffort(0, 40, false), WindRules.Of(_world.Rules));
                var pressed = hold & ~_held;
                _held = hold;
                _step++;
                var (yaw, pitch) = (Yaw * Math.PI / 180, Pitch * Math.PI / 180);
                _world.Input.Current = new PlayerInputSample(PlayerInputStatus.Fresh, PlayerInputSource.Replicated,
                    PlayerInputFields.Move | PlayerInputFields.Look | PlayerInputFields.Sneak | PlayerInputFields.Jump | PlayerInputFields.Sprint, _step, _step, stick,
                    new Vector3((float)(Math.Sin(yaw) * Math.Cos(pitch)), (float)Math.Sin(pitch), (float)(Math.Cos(yaw) * Math.Cos(pitch))), hold, pressed, 0);
                if (_sky is { Has: true }) _sky.Step(Dt);
                else _world.Obey(Horse, Dt);
                _world.Asked = false;
                _saddle.Tick(new SaddleTick(_step, Dt));
                _wind.EndStep(Dt, WindRules.Of(_world.Rules, _body.Numbers));
                _world.StepMoves();
                _world.SeatAll();
                Events();
                if (i % 10 == 0) Sample(what);
            }
        }

        private void Sample(string what)
        {
            var at = _world.Places[Horse];
            var line = $"{what} {_step} at {Frozen.Of(at.X, at.Y, at.Z, _world.Yaws[Horse])} wind {Frozen.Of(_wind.Share)}";
            if (_world.Driven.Count > 0)
            {
                var o = _world.Driven[^1];
                line += $" order {Frozen.Of(o.Move.X, o.Move.Y, o.Look.X, o.Look.Y, o.Speed)} {o.Jump} {o.Flies} {Frozen.Of(o.Lift)}";
            }
            if (_world.Bends.Count > 0) line += $" bend {Frozen.Of(_world.Bends[^1])}";
            if (_world.Riding.TryGetValue(Rider, out var seat)) line += $" rider {Frozen.Of(seat)}";
            if (_sky is { Orders.Count: > 0, Has: true })
            {
                var (o, a) = (_sky.Orders[^1], _sky.Orders[^1].Attitude ?? Quaternion.Identity);
                line += $" flies {Frozen.Of(o.Velocity.X, o.Velocity.Y, o.Velocity.Z, o.Look.X, o.Look.Y, o.Look.Z, a.X, a.Y, a.Z, a.W)}";
                if (_sky.Pictures.Count > 0)
                {
                    var p = _sky.Pictures[^1];
                    line += $" looks {Frozen.Of(p.Turn, p.Climb, p.Lean.X, p.Lean.Y, p.Lean.Z, p.Lean.W, p.Aside.X, p.Aside.Y, p.Aside.Z)}";
                }
            }
            Lines.Add(line);
        }

        /// <summary>What is new in each of the world's notes, in the step it came.</summary>
        private void Events()
        {
            New("legs", _world.Shows.Select(l => $"{l} {HorseClips.IdOf(l)}"));
            New("moment", _moments.Names);
            New("told", _world.KeysTold(Rider));
            New("clip", _world.Clips.Select(c => c.Name));
            New("over", _world.Clips.Where(c => c.Clip.Disposed).Select(c => c.Name));
            New("strike", _world.Strikes.Select(s => $"{s.Target.Value} {s.Amount} {s.Attacker.Value} {s.Reaction} {s.Push}"));
            New("driver", _world.GaitsOf);
            if (_world.Views.Count > 0)
            {
                var view = _world.Views[^1];
                New("climb", view.Moves.Select(m => m ?? "none"));
                New("seat", view.Flown.Select(f => f ?? "none"));
                New("push", view.Pushes.Select(p => $"{p.Push} {Frozen.Of(p.After)}"));
                New("jolt", view.Jolts.Select(j => Frozen.Of(j)));
                if (view.Shown.Count > 0 && _shown != view.Shown[^1])
                {
                    _shown = view.Shown[^1];
                    Lines.Add($"! {_step} rider {_shown.Value.Item1} {_shown.Value.Item2}");
                }
            }
            if (_sky is null) return;
            New("look", _sky.Pictures.Select(p => $"{p.Look} {p.State} {p.Seat}"), once: true);
            New("lead", _sky.Leads.Select(l => l.Lead.ToString()!));
        }

        /// <param name="once">Only where it isn't the one before.</param>
        private void New(string what, IEnumerable<string> all, bool once = false)
        {
            var from = _read.GetValueOrDefault(what);
            string? last = null;
            var i = 0;
            foreach (var one in all)
            {
                if (i >= from && !(once && one == last)) Lines.Add($"! {_step} {what} {one}");
                last = one;
                i++;
            }
            _read[what] = i;
        }
    }

    // ---------------------------------------------------------------------------------------------------------- on its feet

    /// <summary>What a player's screen makes of a horse on uneven ground: up and down hills, over steps, at rest, over a hole, and in the air.</summary>
    [Fact]
    public void TheBodyOnItsFeetIsWhatItWas()
    {
        List<string> lines = [];
        const double frame = 1 / 60.0;
        (double Ahead, double Aside)[] stands = [(0.75, -0.2), (0.75, 0.2), (-0.7, -0.2), (-0.7, 0.2)];
        static double Hills(double z) => 0.8 * Math.Sin(z / 5) + 0.12 * Math.Sin(z * 1.7) + (z is > 20 and < 24 ? 0.4 : 0) - (z is > 40 and < 40.6 ? 0.5 : 0);
        foreach (var pace in (double[])[0, 1, 2.4, 4.6, 7.5, 12])
        {
            var springs = new BodySprings();
            var (z, leans) = (pace == 0 ? 3.0 : 0, 0.0);
            for (var i = 0; i < 360; i++)
            {
                z += pace * frame;
                var air = i is > 200 and < 236;
                var server = Hills(z) + (air ? 1.2 * Math.Sin((i - 200) / 36.0 * Math.PI) : 0);
                var slope = Math.Atan((Hills(z + 0.05) - Hills(z - 0.05)) / 0.1);
                leans = i == 0 ? slope : slope + (leans - slope) * Math.Exp(-17 * frame);
                springs.Step(frame, server, leans * Mounts.Default.Footing.Along, i == 0 ? 0 : pace * frame, air, pace == 0 && i > 0);
                springs.Feel([.. stands.Select(s => new Hoof(s.Ahead, s.Aside, air ? 0 : Hills(z + s.Ahead) + 0.1 * s.Aside - springs.Height - s.Ahead * Math.Tan(springs.Tilt)))], 0.02);
                if (i % 5 == 0) lines.Add($"{Frozen.Of(pace)} {i} {Frozen.Of(springs.Height, springs.Tilt)} {springs.Settling}");
            }
        }
        Frozen.Same("feet.txt", lines, 2e-5);
    }

    // -------------------------------------------------------------------------------------------------------------- the herds

    [Fact]
    public void TheSameWorldHasTheSameHerds()
    {
        List<string> lines = [];
        var coats = Mounts.Default.WildCoats;
        foreach (var world in (ulong[])[5, 9_123_456_789_012_345_678])
            for (var x = -3; x <= 3; x++)
                for (var z = -3; z <= 3; z++)
                {
                    var plan = HerdPlan.Of(world, new(x, z));
                    lines.Add($"herd {world} {x} {z} {plan.Kind} seed {plan.Seed:x16} {Frozen.Of(plan.Luck)} {plan.Size} spots {string.Join(' ', plan.Spots().Select(s => Frozen.Of(s.X, s.Z)))}");
                    for (var place = 0; place < plan.Size; place++)
                        for (var turn = 0; turn < 2; turn++)
                        {
                            var horse = plan.Horse(place, turn, coats);
                            lines.Add($"horse {place} {turn} seed {horse.Seed:x16} {horse.Coat} {horse.Rarity} {string.Join(' ', HorseGifts.Each.Select(g => Frozen.Of(g(horse.Gifts))))}");
                        }
                }
        Frozen.Same("herds.txt", lines, 2e-5);
    }

    /// <summary>Somewhat over two minutes on a meadow: a herd by itself, somebody who walks up to it, and somebody who runs at it.</summary>
    [Fact]
    public void AHerdPassesItsDayAsItDid()
    {
        List<string> lines = [];
        const double dt = 1 / 30.0;
        var wild = new FakeWild();
        wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        var plan = HerdPlan.Of(5, new(3, 3));
        var home = plan.Spots().First();
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++) wild.Notes.Nothing(new(x, z), 1);
        wild.Notes.Found(plan.Square, new(home.X, 0, home.Z), 1, 1);
        using var moments = new Moments();
        var herds = new WildHerds(wild, wild.World, null!);
        var ann = new EntityId(16);
        wild.World.Characters[ann] = new CharacterKey(5, new Guid("11111111-1111-1111-1111-111111111111"));
        Dictionary<EntityId, uint> shows = [];
        HashSet<uint> ran = [];
        var told = 0;
        var middle = home;
        for (var step = 1; step <= 140 * 30; step++)
        {
            var t = step * dt;
            // Far off; sneaking up to them; then right through the middle of them at a sprint, and off.
            var away = t < 45 ? 100 : t < 80 ? 100 - (t - 45) * 2.2 : t < 83 ? 23 : Math.Max(-80, 23 - (t - 83) * 7);
            if (t < 83 && wild.Bodies.Count > 0) middle = new(wild.Bodies.Average(b => wild.World.Places[b].X), wild.Bodies.Average(b => wild.World.Places[b].Z));
            var at = middle.Along(20, away);
            wild.Players[ann] = new WildVisitor(ann, ann.Value, new(at.X, 0, at.Z), Sneaks: t is >= 45 and < 80);
            wild.World.Places[ann] = new(at.X, 0, at.Z);
            (wild.World.Asked, wild.Looked) = (false, 0);
            herds.Tick(new SaddleTick((ulong)step, dt));
            wild.Obey(dt);
            wild.World.StepMoves();
            wild.World.SeatAll();
            foreach (var body in wild.Bodies.OrderBy(b => b.Value))
            {
                var now = wild.Shows.TryGetValue(body, out var order) ? order.Shows : 0;
                if (shows.GetValueOrDefault(body) == now) continue;
                shows[body] = now;
                ran.Add(now);
                lines.Add($"! {step} {body.Value} shows {now}");
            }
            for (; told < wild.Sounds.Count; told++) lines.Add($"! {step} {wild.Sounds[told].Body.Value} sounds {wild.Sounds[told].Cue}");
            if (step % 15 != 0) continue;
            foreach (var body in wild.Bodies.OrderBy(b => b.Value))
            {
                var place = wild.World.Places[body];
                lines.Add($"{step} {body.Value} {wild.CoatOf[body]} {Frozen.Of(place.X, place.Z, wild.World.Yaws[body])} {(wild.Shows.TryGetValue(body, out var o) ? Frozen.Of(o.Speed, o.Bend) : "rests")}");
            }
        }
        Assert.Equal(plan.Size, wild.Bodies.Count);
        Assert.Contains(HorseClips.IdOf(Legs.Gallop), ran);
        Frozen.Same("meadow.txt", lines);
    }

    [Fact]
    public void ItBucksAsItDid()
    {
        List<string> lines = [];
        foreach (var rarity in Enum.GetValues<HorseRarity>())
            for (var seed = 1UL; seed <= 4; seed++)
            {
                var bucking = new Bucking(seed, rarity, 1);
                lines.Add($"{rarity} {seed} {string.Join(' ', bucking.Row.Select(m => $"{m.Kind} {Frozen.Of(m.Pause, m.Seconds)}"))}");
            }
        Frozen.Same("bucking.txt", lines);
    }

    // ------------------------------------------------------------------------------------------------------------- the numbers

    private static readonly Type[] WithNumbers =
    [
        typeof(WarHorse.Reins), typeof(GaitMeter), typeof(HorseLegs), typeof(BodySprings), typeof(HorseSprings), typeof(HorseTurns), typeof(HindLegs), typeof(SaddlePolicy),
        typeof(SaddleRoom), typeof(HorseArrival), typeof(HorseShelter), typeof(HorseClips), typeof(Balance), typeof(HorseGifts), typeof(HorseNumbers), typeof(Leap), typeof(WildNumbers),
        typeof(HorseManners), typeof(HorseWind), typeof(HorseKinds), typeof(HorseArmors), typeof(HorseRecord), typeof(HorseGuard), typeof(HorseFetch),
        typeof(Wings), typeof(Flying), typeof(Flight), typeof(AirLooks), typeof(AirReins), typeof(MountTimes), typeof(ClimbWay), typeof(Bucking), typeof(SaddleCamera),
    ];

    /// <summary>The numbers that stand in a mount's file now, under the names they had as constants. Both of the first two had all of them.</summary>
    private static IEnumerable<string> FromItsFile(Mount mount)
    {
        foreach (var number in Frozen.NumbersOf("Reins", mount.Reins)) yield return number;
        yield return $"Reins.Brakes {Frozen.Flat(mount.Reins.Brakes.Always)} {Frozen.Flat(mount.Reins.Brakes.Squared)}";
        foreach (var number in Frozen.NumbersOf("HorseLean", mount.Lean)) yield return number;
        foreach (var number in Frozen.NumbersOf("HorseClips", mount.Clips)) yield return number;
        foreach (var number in Frozen.NumbersOf("MountTimes", mount.Times)) yield return number;
        foreach (var number in Frozen.NumbersOf("BodySprings", mount.Footing)) yield return number;
        yield return $"HorseSprings.Solver {Frozen.Flat(Mounts.Default.Footing.Solver)}";
        // One animal flies: there was one set of these.
        var air = mount.Air ?? Mounts.Find("pegasus")!.Air!;
        foreach (var number in Frozen.NumbersOf("AirLooks", air.Looks)) yield return number;
        foreach (var number in Frozen.NumbersOf("Wings", air.Wings)) yield return number;
        // These of the animal's clips and size were the flight's own constants.
        foreach (var (name, number) in ((string, double)[])[("Stride", air.Wings.Stride), ("LeavesWith", air.Wings.LeavesWith), ("Treads", air.Wings.Treads), ("FeetAt", air.Wings.FeetAt)])
            yield return $"Flight.{name} {Frozen.Flat(number)}";
        yield return $"HindLegs.Far {Frozen.Flat(air.Looks.Hind!.Far)}";      // and this one the hind legs'
        var (trample, grazes) = (mount.Fights.Trample!, mount.Habits.Idles.Single(idle => idle.Water is not null));
        yield return $"Balance.TrampleAhead {Frozen.Flat(trample.Ahead)}";
        yield return $"Balance.TrampleRadius {Frozen.Flat(trample.Radius)}";
        yield return $"Balance.TrampleAgain {Frozen.Flat(trample.Again)}";
        yield return $"Balance.TrampleSlow {Frozen.Flat(trample.Slow)}";
        yield return $"Balance.TrampleFast {Frozen.Flat(trample.Fast)}";
        yield return $"Balance.FullGallop {Frozen.Flat(trample.FullAt)}";
        yield return $"HorseManners.GrazesIn {Frozen.Flat(grazes.Water)}";
        var gifts = mount.Gifts;
        foreach (var (name, range) in ((string, (double, double))[])[("Speed", gifts.Speed), ("Stamina", gifts.Stamina), ("Recovery", gifts.Recovery), ("Jump", gifts.Jump),
            ("Turning", gifts.Turning), ("Health", gifts.Health), ("Strength", gifts.Strength)])
            yield return $"HorseNumbers.{name}Range {Frozen.Flat(range)}";
        var wild = mount.Wild ?? TheWild;
        foreach (var number in Frozen.NumbersOf("WildWays", wild.Acts.Ways)) yield return number;
        yield return $"HorseCountry.Earth {string.Join(' ', wild.Ground)}";
        yield return $"HorseCountry.Food {string.Join(' ', wild.Food.Select(food => $"{food.Item} {Frozen.Flat(food.Worth)}"))}";
        foreach (var (name, number) in ((string, double)[])[("LeastHorses", wild.Herd.Least), ("MostHorses", wild.Herd.Most), ("HorseNeeds", wild.Needs), ("HorseReaches", wild.Reaches), ("Apart", wild.Apart),
            ("Clear", wild.Clear), ("ClearRunning", wild.ClearRunning), ("Browses", wild.Browses), ("TurnsWalking", wild.Turns), ("Notices", wild.Nerves.Notices), ("FearGrows", wild.Nerves.Grows),
            ("FearFalls", wild.Nerves.Falls), ("StartlesWithin", wild.Nerves.StartlesWithin), ("Startles", wild.Nerves.Startles), ("FleeLeast", wild.FleeLeast), ("FleeMost", wild.FleeMost),
            ("ComesTo", wild.ComesTo), ("OffersWithin", wild.OffersWithin), ("Chews", wild.Acts.EatHand.Seconds), ("TakesIt", wild.Acts.TakesIt), ("SweetIsWorth", wild.Food.Max(food => food.Worth))])
            yield return $"WildNumbers.{name} {Frozen.Flat(number)}";
        // Nobody ever read this one, and it is gone.
        yield return "WildNumbers.HandReach 3.4";
        yield return $"SaddlePolicy.SaddleOffset {Frozen.Flat(mount.Times.Seat)}";
        yield return $"SaddleRoom.Hips {Frozen.Flat(SaddleRoom.Hips(mount))}";
        yield return $"HorseArrival.Headroom {Frozen.Flat(mount.Headroom)}";
        yield return $"HorseClips.SwimStroke {Frozen.Flat(mount.Clips.StrideOf(Legs.Swim))}";
        yield return $"HorseLegs.LeapFrom {Frozen.Flat(mount.Reins.LeapFrom)}";
        yield return $"HorseLegs.LongStopFrom {Frozen.Flat(mount.Reins.LongStopFrom)}";
        yield return $"HorseLegs.WadesFrom {Frozen.Flat(mount.Reins.WadesFrom)}";
        yield return $"HorseLegs.WadesUntil {Frozen.Flat(mount.Reins.WadesUntil)}";
        yield return $"HorseLegs.CanterBand {mount.Gaits.BandOf(HorseGait.Canter)}";
        HorseGait[] gaits = [HorseGait.Walk, HorseGait.Trot, HorseGait.Canter, HorseGait.Gallop];
        foreach (var gait in gaits)
        {
            yield return $"GaitMeter.{gait}From {Frozen.Flat(mount.Gaits.From(gait))}";
            yield return $"GaitMeter.{gait}Until {Frozen.Flat(mount.Gaits.Until(gait))}";
        }
        yield return $"GaitMeter.Bands {string.Join(' ', gaits.Select(gait => $"{gait} {Frozen.Flat(mount.Gaits.From(gait))} {Frozen.Flat(mount.Gaits.Until(gait))}"))}";
    }

    [Theory]
    [InlineData("horse")]
    [InlineData("pegasus")]
    public void EveryNumberIsWhatItWas(string key) => Frozen.StillThere("numbers.txt", WithNumbers.SelectMany(Frozen.NumbersOf)
        // The way on foot was a part of the climb then; a dragon has one too now.
        .Concat(Frozen.NumbersOf(typeof(FootWay)).Select(line => line.Replace("FootWay.", "ClimbWay.", StringComparison.Ordinal))).Concat(FromItsFile(Mounts.Find(key)!))
        // It lives alone, and on bare rock too (HeightsTests); of its other numbers in the wild all are the horse's.
        .Concat(key == "pegasus" ? ["WildNumbers.LeastHorses 3", "WildNumbers.MostHorses 6", $"HorseCountry.Earth {string.Join(' ', Mounts.Find("horse")!.Wild!.Ground)}"] : []));

    /// <summary>What the pegasus has from the horse's file as far as the code reads it. Whoever changes a number of the horse sees here that they change the pegasus with it.</summary>
    [Fact]
    public void WhatThePegasusHasFromTheHorseIsKnown()
    {
        var files = Mounts.Files();
        var pegasus = MountPart.File("pegasus", files.GetValueOrDefault);
        _ = new Mount(pegasus);
        using var own = JsonDocument.Parse(files["pegasus"]);
        Frozen.Same("inherits.txt", [.. pegasus.Read().Where(one => !IsIn(own.RootElement, one.Path)).Select(one => $"{one.Path["pegasus.".Length..]} {Words(one.Value)}").Order(StringComparer.Ordinal)], 0);

        static bool IsIn(JsonElement file, string path)
        {
            foreach (var name in path.Split('.')[1..])
            {
                // A list is never joined with another one: it is all its own.
                if (name.Contains('[')) return file.TryGetProperty(name[..name.IndexOf('[')], out _);
                if (!file.TryGetProperty(name, out file)) return false;
            }
            return true;
        }
        static string Words(System.Text.Json.Nodes.JsonNode? value) => value switch
        {
            System.Text.Json.Nodes.JsonArray list => string.Join(' ', list.Select(Words)),
            System.Text.Json.Nodes.JsonValue one when one.TryGetValue(out double number) => Frozen.Flat(number)!,
            _ => value?.ToString() ?? "nothing",
        };
    }

    /// <summary>What isn't a constant but a table that something asks.</summary>
    [Fact]
    public void EveryTableIsWhatItWas()
    {
        List<string> lines = [];
        foreach (var legs in Enum.GetValues<Legs>()) lines.Add($"legs {legs} {HorseClips.IdOf(legs)} {(HorseClips.StrideOf(legs) is { } stride ? Frozen.Of(stride) : "none")} {HorseClips.GaitOf(HorseClips.IdOf(legs))}");
        foreach (var legs in Enum.GetValues<Legs>())
            foreach (var speed in (double[])[0, 1, 2.6, 5, 7, 9, 12, 14]) lines.Add($"lean {legs} {Frozen.Of(speed, Mounts.Default.Lean.SpeedOf(HorseClips.IdOf(legs), speed))}");
        for (var speed = 0.0; speed <= 14; speed += 0.5)
        {
            lines.Add($"turn {Frozen.Of(speed, Reins.TurnRate(speed), Reins.TurnEase(speed), Reins.TurnRate(speed, 1.15), Reins.TurnRate(speed, 0.85), Reins.Wading(speed / 5, Reins.Gallop), Reins.Wading(speed / 5, 9))}");
            lines.Add($"band {Frozen.Of(speed)} {string.Join(' ', Enumerable.Range(0, 5).Select(band => Mounts.Default.Gaits.Band(speed, band)))}");
            lines.Add($"leans {Frozen.Of(speed)} {Frozen.Of(Mounts.Default.Lean.Of(SaddlePolicy.SaddleOffset, 1, speed))} {Frozen.Of(Mounts.Default.Lean.Of(SaddlePolicy.SaddleOffset, -0.4, speed))}");
        }
        foreach (var way in Mounts.Default.Times.WalkUps) lines.Add($"walks {way.Name} {Frozen.Flat(way.Metres)} {Frozen.Flat(way.Seconds)} {Frozen.Flat(way.Lead)} {Frozen.Flat(way.Steps)}");
        lines.Add($"outline {Frozen.Flat(Mounts.Default.Times.Outline.Corners)}");
        lines.Add($"camera {Frozen.Flat(Mounts.Default.CameraBounds.Min)} {Frozen.Flat(Mounts.Default.CameraBounds.Max)}");
        foreach (var side in Enum.GetValues<MountSide>())
        {
            var t = Mounts.Default.Times;
            lines.Add($"beside {side} {Frozen.Flat(t.Stand(side))} {Frozen.Flat(t.Land(side))} {Frozen.Flat(t.StandsAfter(side))} {Frozen.Flat(t.FallsTo(side))}");
            var fall = new FallWay(Mounts.Default, side, -0.1f, t.FallsTo(side));
            for (var at = 0.0; at < fall.Seconds; at += 0.1) lines.Add($"falls {side} {Frozen.Of(at)} {Frozen.Of(fall.At(at))}");
        }
        foreach (var gift in (double[])[0, 0.25, 0.5, 0.8, 1])
        {
            var n = HorseNumbers.Of(new(gift, gift, gift, gift, gift, gift, gift));
            lines.Add($"gifts {Frozen.Of(gift, n.Speed, n.Stamina, n.Recovery, n.Jump, n.Turning, n.Health, n.Strength)}");
        }
        foreach (var kind in Enum.GetValues<HorseRarity>()) lines.Add($"kind {kind} {TheWild.Of(kind)}");
        Frozen.Same("tables.txt", lines, 2e-5);
    }

    // --------------------------------------------------------------------------------------------- names, ids, settings, commands

    /// <summary>Saves, other players' games and what players typed or set up know all of these.</summary>
    [Fact]
    public void EveryNameIsStillThere() => Frozen.StillThere("names.txt", Names());

    private static IEnumerable<string> Names()
    {
        var rules = new HorseRules();
        foreach (var coat in Liveries.All)
        {
            yield return $"coat Livery {{ Key = {coat.Key}, NameKey = {coat.NameKey}, CoatKey = {coat.CoatKey}, Armor = {coat.Armor}, InHerds = {coat.InHerds} }}  flies {Liveries.Flies(coat.Key)}";
            yield return $"coat {coat.Key} pet {HorseKinds.DefinitionOf(coat.Key)} creature {HorseKinds.CreatureOf(coat.Key)} takes {string.Join(' ', HorseKinds.TakesOver(coat.Key))} wild {WildKinds.CreatureOf(coat.Key)} back {HorseKinds.LiveryOf(HorseKinds.DefinitionOf(coat.Key))}";
            yield return $"coat {coat.Key} definition {JsonSerializer.Serialize(HorseKinds.Definition(coat.Key, rules))}";
            yield return $"coat {coat.Key} model {HorseModels.Made.NameOf(coat.Key, null)} {HorseModels.IdOf(HorseModels.Made.NameOf(coat.Key, null))}";
            foreach (var armor in HorseArmors.All)
                yield return $"coat {coat.Key} armor {armor.Key} fits {HorseArmors.Fits(armor, coat.Key)} model {HorseModels.Made.NameOf(coat.Key, armor.Key)} {HorseModels.IdOf(HorseModels.Made.NameOf(coat.Key, armor.Key))}"
                    + $" lets {Frozen.Of(HorseArmors.HitsThrough(armor.Key, coat.Key, rules))}";
            yield return $"coat {coat.Key} bare lets {Frozen.Of(HorseArmors.HitsThrough(null, coat.Key, rules))}";
        }
        foreach (var armor in HorseArmors.All) yield return $"armor {armor} item {HorseArmors.ItemOf(armor.Key)}";
        yield return $"record {HorseRecord.Key}";
        yield return $"record {StableRecord.Key}";
        yield return $"tag {WildKinds.Tag}";
        foreach (var (name, state, seconds) in HorseClips.All) yield return $"clip {name} {state} {Frozen.Of(seconds)}";
        foreach (var (name, state, seconds) in HorseClips.Timed) yield return $"timed {name} {state} {Frozen.Of(seconds)}";
        foreach (var (legs, (name, state)) in HorseClips.Ours) yield return $"state {legs} {name} {state}";
        foreach (var one in typeof(HorseActs).GetProperties(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
            if (one.GetValue(null) is WildAct act) yield return $"act {one.Name} {act}";
        foreach (var (name, clip) in RiderPose.Clips) yield return $"rider {name} {clip} state {RiderStates.NameOf(name)}";
        foreach (var blow in (Blow[])[Mounts.Default.Fights.Front!, Mounts.Default.Fights.Behind!])
            yield return $"blow {blow.Kind} {blow.Sequence} {Frozen.Of(blow.HitAt, blow.Lasts, blow.Ahead, blow.Radius, blow.Cooldown, blow.Strength, blow.TopSpeed)} {blow.Reaction} {blow.PushBack}";
        foreach (var (cue, seconds) in Mounts.Default.Voice.Lasts) yield return $"call {cue} {Frozen.Of(seconds)}";
        foreach (var (cue, gait) in HorseSteps.Hooves) yield return $"step {cue} {gait}";
        foreach (var (cue, what) in HorseSteps.Cues) yield return $"cue {cue} {what}";
        foreach (var cue in HorseSteps.Beats) yield return $"beat {cue}";
        foreach (var cue in ArmorEars.Hushes) yield return $"hushed {cue}";
        foreach (var name in WildPoses.All) yield return $"bare {name} state {RiderStates.NameOf(name)} of {string.Join(' ', WildPoses.ClipsOf(name))}";
        var flies = Mounts.Find("pegasus")!.Air!.Looks;
        foreach (var look in flies.All) yield return $"air {look} {flies.Of(look).Id}";
        foreach (var name in Settings(typeof(HorseSettings), new HorseSettings(), "server")) yield return name;
        foreach (var name in Settings(typeof(PlayerSettings), new PlayerSettings(), "player")) yield return name;
        foreach (var method in typeof(KitCommands).Assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)))
            foreach (var command in method.GetCustomAttributes<CommandAttribute>()) yield return $"command /{command.Path} {string.Join(' ', command.Aliases)} {command.Permission}";
        foreach (var file in Directory.EnumerateFiles(Path.Combine(AssetAndProjectTests.RepoRoot, "blocks"), "*.json").Order(StringComparer.Ordinal))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            foreach (var part in doc.RootElement.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Object))
                foreach (var one in part.Value.EnumerateObject()) yield return $"block {part.Name} {one.Name}";
        }
        using var words = JsonDocument.Parse(File.ReadAllText(Path.Combine(AssetAndProjectTests.RepoRoot, "i18n", "en.json")));
        foreach (var word in words.RootElement.EnumerateObject()) yield return $"text {word.Name}";
    }

    private static IEnumerable<string> Settings(Type type, object value, string path)
    {
        foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(p => p.CanWrite))
        {
            var (now, name) = (property.GetValue(value), $"{path}.{property.Name}");
            if (now is not null and not string && property.PropertyType is { IsClass: true } inner && inner.Assembly == type.Assembly)
                foreach (var one in Settings(inner, now, name)) yield return one;
            else yield return $"setting {name} {(now is System.Collections.IEnumerable and not string ? JsonSerializer.Serialize(now) : Convert.ToString(now, System.Globalization.CultureInfo.InvariantCulture))}";
        }
    }

    // ------------------------------------------------------------------------------------------------------------------ saves

    /// <summary>What today's mod has written with a world: it is read, nothing is made of it that wasn't there, and it is written back the same.</summary>
    [Fact]
    public void ASaveOfThatDayIsReadAndWrittenBackTheSame()
    {
        var now = Saves().Select(s => $"{s.Name} {JsonSerializer.Serialize(s.Value, s.Value.GetType())}").ToArray();
        Frozen.Same("saves.txt", now, 0);
        var lines = File.Exists(Frozen.FileOf("saves.txt")) ? File.ReadAllLines(Frozen.FileOf("saves.txt")) : now;
        var records = lines.Select(line => line.Split(' ', 2)).ToDictionary(line => line[0], line => line[1]);

        var horse = JsonSerializer.Deserialize<HorseRecord>(records["horse"])!;
        var stable = JsonSerializer.Deserialize<StableRecord>(records["stable"])!;
        stable.Agree(horse, new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc));
        Assert.Equal(records["horse"], JsonSerializer.Serialize(horse));
        // Only one word is new: which animal each of them is, so that none is taken for another one when its file is missing. A version from before reads over it.
        Assert.Equal(["horse", "horse", "horse", "pegasus"], stable.Horses.Select(h => h.Animal).Order());
        Assert.Equal(records["stable"], Regex.Replace(JsonSerializer.Serialize(stable), "\"Animal\":\"[a-z]+\",", ""));
        Assert.Equal(records["wild"], JsonSerializer.Serialize(JsonSerializer.Deserialize<WildRecord>(records["wild"])));
        Assert.Equal(records["riding-tips"], JsonSerializer.Serialize(JsonSerializer.Deserialize<RideRecord>(records["riding-tips"])));

        // One from before there were stables: it becomes the first of one, with what every horse of its coat wore.
        foreach (var coat in (string[])["bay", "cream", "pegasus"])
        {
            var old = JsonSerializer.Deserialize<HorseRecord>(records["old-" + coat])!;
            var first = new StableRecord();
            first.Agree(old, new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc));
            var one = Assert.Single(first.Horses);
            Assert.Equal((coat, coat == "bay" ? "t4-crimson" : coat == "cream" ? "t4-gilded" : null, coat == "pegasus" ? 0.5 : 0), (one.Coat, one.Armor, one.Gifts.Flight));
            Assert.Equal(records["old-" + coat], JsonSerializer.Serialize(old));
        }
    }

    private static IEnumerable<(string Name, object Value)> Saves()
    {
        static Guid Id(int n) => new(n, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10);
        var day = new DateTime(2026, 12, 23, 18, 30, 0, DateTimeKind.Utc);
        var horse = new HorseRecord { Pet = Id(1), Livery = "chestnut", Name = "Bella", Share = 0.75, HealthMax = 612, HomeSince = day };
        yield return ("horse", horse);
        yield return ("stable", new StableRecord
        {
            Chosen = Id(11), ToldOfTheWild = true, KnowsHerds = true,
            Horses =
            [
                new() { Id = Id(11), Pet = Id(1), Coat = "chestnut", Gifts = new(.9, .6, .5, .4, .3, .7), Armor = "t3", Name = "Bella", TamedAt = day, Share = 0.75, HealthMax = 612, HomeSince = day },
                new() { Id = Id(12), Coat = "pegasus", Gifts = new(.5, .5, .5, .5, .5, .5, .8), Armor = "l2", Name = "Sky", TamedAt = day.AddDays(-1), HealthMax = 500 },
                new() { Id = Id(13), Coat = "black", Gifts = new(.1, .2, .3, .4, .5, .6), TamedAt = day.AddDays(-2), FellAt = day, Comes = true, Look = "grey-t4-azure" },
                new() { Id = Id(14), Coat = "bay", Gifts = HorseGifts.Average, Armor = "t4-crimson", TamedAt = day.AddDays(-3) },
            ],
            Owed = [new() { Id = Id(21), Armor = "t1", Given = true, Had = 2 }],
            Paying = new() { Request = Id(31), Horse = Id(12), Armor = "l2", Before = "l1" },
        });
        yield return ("wild", new WildRecord
        {
            World = 5, Day = 12,
            Herds = new()
            {
                ["3,3"] = new() { Rules = 2, Tried = 1, X = 1300.5, Y = 210.25, Z = 1290, Likes = 1, Lost = [new() { Place = 1, Times = 2, Day = 11 }] },
                ["-1,2"] = new() { Rules = 2, None = true, Chance = 0.6, Tried = 12 },
            },
        });
        yield return ("riding-tips", new RideRecord { RidesWithTips = 2 });
        foreach (var coat in (string[])["bay", "cream", "pegasus"]) yield return ("old-" + coat, new HorseRecord { Pet = Id(2), Livery = coat, Share = 1, HealthMax = 500 });
    }
}
