// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Where a wild one with wings flies by itself, with somebody on its back (src/Wild/Air/SkyRide.cs) and alone (SkyDay.cs): between spires, in a gorge, at a cliff, at the edge of what the server knows.</summary>
public sealed class SkyPlacesTests : IDisposable
{
    private const double Dt = 1.0 / 30;
    private static readonly EntityId Wings = new(40), Ann = new(16);

    public enum Land { Spires, Gorge, Cliff, Edge, Peaks, Island, Glade, Summit, Wood, Village, Meadow, Towers, Bog, Fens }

    private readonly IDisposable _lives = WildWings.Lives();
    private readonly FakeWorld _world = new() { CanMoveRiders = true, CanDrive = true, SeatBody = Wings, KnowsFeet = true };
    private readonly FakeSky _sky;
    private ulong _step;

    public SkyPlacesTests()
    {
        _world.Sky = _sky = new FakeSky(_world, Wings) { Tells = true };
        // Under water it is the bed that is found, as in the game.
        _world.GroundAt = above => _known(above) ? (Probe.Yes, above with { Y = _world.Floor(above) - _world.Lake(above) }) : (Probe.No, default);
        // A ray through the land, looked at every metre.
        _world.Sight = (from, to) =>
        {
            var steps = (int)Math.Ceiling(from.DistanceTo(to));
            for (var i = 0; i <= steps; i++)
            {
                var at = new WorldPosition(from.X + (to.X - from.X) * i / Math.Max(1, steps), from.Y + (to.Y - from.Y) * i / Math.Max(1, steps), from.Z + (to.Z - from.Z) * i / Math.Max(1, steps));
                if (at.Y < _world.Floor(at)) return Probe.No;
            }
            return Probe.Yes;
        };
    }

    private Func<WorldPosition, bool> _known = static _ => true;
    /// <summary>Where it may come down, for the shroud and for what players have built.</summary>
    private Func<WorldPosition, Probe> _may = static _ => Probe.Yes;
    /// <summary>Air that is deadly shroud.</summary>
    private Func<WorldPosition, bool> _deadly = static _ => false;

    public void Dispose() => _lives.Dispose();

    private WorldPosition At => _world.Places[Wings];
    private double Under => At.Y - _world.Floor(At);
    private string Notes => string.Join("\n", _world.Notes.TakeLast(25));

    /// <summary>What no ray sees, and the body runs into all the same: trunks, or houses. The game takes nobody who lands on them, and says so only once it is right over the place.</summary>
    private void Stands(IEnumerable<HuntSolid> all)
    {
        const double cell = 16;
        Dictionary<(int, int), List<HuntSolid>> near = [];
        foreach (var one in all)
        {
            _world.Solids.Add(one);
            for (var x = (int)Math.Floor((one.Min.X - 1) / cell); x <= (int)Math.Floor((one.Max.X + 1) / cell); x++)
                for (var z = (int)Math.Floor((one.Min.Z - 1) / cell); z <= (int)Math.Floor((one.Max.Z + 1) / cell); z++)
                    (near.TryGetValue((x, z), out var there) ? there : near[(x, z)] = []).Add(one);
        }
        IEnumerable<HuntSolid> At(WorldPosition p) => near.TryGetValue(((int)Math.Floor(p.X / cell), (int)Math.Floor(p.Z / cell)), out var there) ? there : [];
        _sky.Rock.Add(new(p =>
        {
            var most = (Inside: double.NegativeInfinity, Away: Vector3.UnitY);
            foreach (var one in At(p))
                foreach (var (inside, away) in ((double, Vector3)[])[(p.X - one.Min.X, -Vector3.UnitX), (one.Max.X - p.X, Vector3.UnitX), (p.Z - one.Min.Z, -Vector3.UnitZ), (one.Max.Z - p.Z, Vector3.UnitZ), (one.Max.Y - p.Y, Vector3.UnitY)])
                    if (Deep(one, p) == inside && inside > most.Inside) most = (inside, away);
            return most;
        }, 0, 0, Prop: true));
        static double Deep(in HuntSolid one, WorldPosition p) => Math.Min(Math.Min(Math.Min(p.X - one.Min.X, one.Max.X - p.X), Math.Min(p.Z - one.Min.Z, one.Max.Z - p.Z)), one.Max.Y - p.Y);
        _sky.SiteAt = p => At(p).Any(one => one.Min.X < p.X + 0.72 && one.Max.X > p.X - 0.72 && one.Min.Z < p.Z + 0.72 && one.Max.Z > p.Z - 0.72 && one.Max.Y > _world.Floor(p) + 0.35) ? LandNo.Blocked : LandNo.None;
    }

    /// <summary>One in each square of so many metres, somewhere in it, so wide and high; none about the middle.</summary>
    private static IEnumerable<HuntSolid> Each(double metres, double sways, (double X, double Z, double High) least, (double X, double Z, double High) most, double glade)
    {
        var dice = new WildDice(77);
        for (var x = -300.0; x <= 300; x += metres)
            for (var z = -300.0; z <= 300; z += metres)
            {
                var (at, wide, deep, high) = (new Flat(x + dice.Between(-sways, sways), z + dice.Between(-sways, sways)), dice.Between(least.X, most.X), dice.Between(least.Z, most.Z), dice.Between(least.High, most.High));
                if (at.To(default) > glade) yield return new("thing", new(at.X - wide / 2, -1, at.Z - deep / 2), new(at.X + wide / 2, high, at.Z + deep / 2));
            }
    }

    private void Is(Land land)
    {
        // Trunks every nine metres, up to 16 m high; houses with lanes between them; and a meadow with a rock here and there.
        if (land == Land.Wood) Stands(Each(9, 3, (0.5, 0.5, 5), (1.2, 1.2, 16), 7));
        if (land == Land.Village) Stands(Each(24, 4, (7, 7, 5), (13, 13, 11), 16));
        if (land == Land.Meadow) Stands(Each(13, 6, (0.6, 0.6, 0.5), (3, 3, 2.5), 5));
        static bool Off(WorldPosition at) => Math.Sqrt(at.X * at.X + at.Z * at.Z) > 34;
        if (land == Land.Edge) _known = static at => at.X < 70;
        // Deep water all about, its bed falls away from the shore; or the shroud, or a village.
        if (land == Land.Island) (_world.Lake, _world.Water) = (static at => Math.Clamp(Math.Sqrt(at.X * at.X + at.Z * at.Z) - 34, 0, 20), Off);
        // Tar all about but for the glade and dry backs in it, and as flat as the best meadow. What there is to say about it is fetched with the first question.
        if (land == Land.Bog) (_world.Tar, _world.Pieces) = (static at => Off(at) && Math.Sin(at.X / 11) * Math.Sin(at.Z / 13) < 0.35, []);
        // Heights with deadly shroud in the valleys between them, up to 14 m under the tops.
        if (land == Land.Fens) (_deadly, _may) = (static at => at.Y < -14, static at => at.Y < -14 ? Probe.No : Probe.Yes);
        if (land == Land.Glade) _may = static at => Off(at) ? Probe.No : Probe.Yes;
        _world.Floor = land switch
        {
            // Needles of 70 m, 10 m thick at the top and 18 m at the foot, 60 m from each other, and a glade of 25 m.
            Land.Spires => static at => Math.Sqrt(at.X * at.X + at.Z * at.Z) < 25 ? 0 : 70 * Math.Clamp((9 - Math.Sqrt(Math.Pow(at.X - 60 * Math.Round(at.X / 60), 2) + Math.Pow(at.Z - 60 * Math.Round(at.Z / 60), 2))) / 4, 0, 1),
            Land.Fens => static at => -40 * Math.Clamp(Math.Min((Math.Sqrt(at.X * at.X + at.Z * at.Z) - 34) / 8, (0.35 - Math.Sin(at.X / 19) * Math.Sin(at.Z / 23)) / 0.2), 0, 1),
            // Towers of rock, 85 m high and 10 m through, none like the next, 80 m apart (as at the wood of lab wood-15).
            Land.Towers => static at =>
            {
                var (x, z) = (Math.Round(at.X / 80), Math.Round(at.Z / 80));
                var tower = new Flat(80 * x + 18 * Math.Sin(x * 7 + z * 13), 80 * z + 18 * Math.Cos(x * 11 - z * 5));
                return x == 0 && z == 0 ? 0 : 85 * Math.Clamp(6 - Flat.Of(at).To(tower), 0, 1);
            },
            Land.Gorge => static at => 80 * Math.Clamp((Math.Abs(at.X) - 35) / 8, 0, 1),
            Land.Cliff => static at => -110 * Math.Clamp((at.X - 12) / 5, 0, 1),
            // A height of 50 m across, and all the land about it 400 m lower.
            Land.Summit => static at => -400 * Math.Clamp((Math.Sqrt(at.X * at.X + at.Z * at.Z) - 25) / 40, 0, 1),
            Land.Peaks => static at => 55 * Math.Pow(Math.Sin(at.X / 26), 2) * Math.Pow(Math.Sin(at.Z / 31), 2),
            _ => static _ => 0,
        };
    }

    private sealed class Seen
    {
        internal double Lowest = 999, Soonest = 999, East, Off, Farthest, Highest, Hardest, Seconds, Down, Longest;
        internal int Crashes, Drops, LetGo, Lost, Figures, Wings, Left, Reins, Sunk, Deadly;
        internal List<string> Why { get; } = [];
        /// <summary>Its ways down: how often it called for its landing, from how high over its place, how much it went up again on its last approach, and how far from its place it stands.</summary>
        internal List<(int Calls, double High, double Climbs, double Beside)> Ways { get; } = [];
        private readonly List<(WorldPosition At, WorldPosition Place, FlightPart Part)> _way = [];
        internal void Way(Flight flight, WorldPosition at, WorldPosition place) => _way.Add((at, place, flight.Part));
        internal void Ends(bool stands)
        {
            var called = _way.FindIndex(w => w.Part == FlightPart.ComesDown);
            if (stands && called > 0)
            {
                // The last approach begins where it sinks at last, near its place.
                var (top, low, climbs) = (double.NegativeInfinity, double.PositiveInfinity, 0.0);
                foreach (var now in _way.SkipWhile(static w => w.Part != FlightPart.Flies || Flat.Of(w.At).To(Flat.Of(w.Place)) > 40).TakeWhile(static w => w.Part is FlightPart.Flies or FlightPart.ComesDown))
                {
                    top = Math.Max(top, now.At.Y);
                    if (now.At.Y < top - Again) low = Math.Min(low, now.At.Y);
                    climbs = Math.Max(climbs, now.At.Y - low);
                }
                Ways.Add((_way.Zip(_way.Skip(1)).Count(w => w.First.Part != FlightPart.ComesDown && w.Second.Part == FlightPart.ComesDown), _way[called].At.Y - _way[called].Place.Y, climbs, Flat.Of(_way[^1].At).To(Flat.Of(_way[^1].Place))));
            }
            _way.Clear();
        }
        internal const double Again = 1.5;
        private string Downs => Ways.Count == 0 ? "" : $"\n    {Ways.Count} ways down: {Ways.Count(w => w.Calls > 1)} with more than one call, called from {Ways.Average(w => w.High):0.0} m (up to {Ways.Max(w => w.High):0.0}), {Ways.Count(w => w.Climbs > Again)} up again by up to {Ways.Max(w => w.Climbs):0.0} m, {Ways.Average(w => w.Beside):0.0} m beside it (up to {Ways.Max(w => w.Beside):0.0})";
        public override string ToString() => $"lowest {Lowest:0} m, highest {Highest:0} m, farthest {Farthest:0} m, east {East:0} m, down up to {Off:0} m off, {Crashes} crashes up to {Hardest:0} m/s, {Drops} drops, let go {LetGo} times, {Lost} not down, {Sunk} in tar, {Deadly} steps in deadly shroud, {Figures} figures, {Wings} times only its wings, {Left} left, reined in {Reins} times at most on a way down of {Down:0.0} s at most, {Seconds:0} s{Downs}\n" + string.Join("\n", Why.Take(4));
    }

    private void Notices(Seen seen, Flight? flight, Flat from, bool throws)
    {
        if (flight is not { Up: true }) return;
        if (flight.Crash > 0) seen.Why.Add($"CRASH at {At.X:0},{At.Y:0},{At.Z:0} heading {flight.Wings.Heading:0}, {Under:0} m over, throws {throws}: " + string.Join(" / ", _world.Notes.TakeLast(6).Select(n => n[Math.Min(14, n.Length)..])));
        if (flight.Crash > 0) (seen.Crashes, seen.Hardest) = (seen.Crashes + 1, Math.Max(seen.Hardest, flight.Crash));
        if (seen.East < 74 && At.X >= 74 && !_known(At)) seen.Why.Add($"OUT at {At.X:0},{At.Y:0},{At.Z:0} heading {flight.Wings.Heading:0}, throws {throws}, {flight.Part}, {flight.Wings.Speed:0} m/s: " + string.Join(" / ", _world.Notes.Where(n => !n.Contains(", look ")).TakeLast(6)));
        seen.East = Math.Max(seen.East, At.X);
        (seen.Farthest, seen.Highest) = (Math.Max(seen.Farthest, Flat.Of(At).To(from)), Math.Max(seen.Highest, At.Y));
        if (throws) seen.Lowest = Math.Min(seen.Lowest, Under);
    }

    /// <param name="holds">Under every place it comes down on something stands that nothing tells of.</param>
    /// <param name="each">What happens there in every step.</param>
    private static Seen Rides(Land land, bool well, bool holds = false, Action<SkyPlacesTests, SkyRide>? each = null)
    {
        var seen = new Seen();
        for (var row = 1UL; row <= 15; row++)
        {
            using var one = new SkyPlacesTests();
            one.Is(land);
            var (world, sky) = (one._world, one._sky);
            world.Places[Wings] = new(0, world.Floor(default), 0);
            world.Yaws[Wings] = row * 137 % 360;
            world.Places[Ann] = new(1.6, world.Floor(default), 0);
            world.Characters[Ann] = new CharacterKey(5, Guid.NewGuid());
            var ride = new WildRide(world, new HorseBody(Wings, CharacterKey.None, default, WildWings.Coat), Ann, world.Characters[Ann], default, new Bucking(row, (HorseRarity)(row % 5), 1, WildWings.Life), static () => true, null!);
            ((SkyRide)ride.Run!).May = at => one._may(at);
            ((SkyRide)ride.Run!).Deadly = at => one._deadly(at) ? Probe.Yes : Probe.No;
            var (was, looked, reins, theirs) = (SkyFigure.None, (AirLook?)null, 0, false); var (down, lost) = (0.0, 0.0);
            if (holds) sky.Holds = _ => !ride.Bucks;
            for (var t = 0.0; t < 200 && !ride.Over; t += Dt)
            {
                var run = (SkyRide)ride.Run!;
                world.Input.Current = FakeWorld.Keys(one._step + 1, run.Theirs && one._step % 60 < 3 ? PlayerInputButtons.Sneak : 0) with { Move = well ? ride.Bucking.Sign ?? default : default };
                if (sky.Has) sky.Step(Dt);
                else world.Obey(Wings, Dt);
                ride.Tick(new SaddleTick(++one._step, Dt), false);
                world.StepMoves();
                world.SeatAll();
                seen.Seconds += Dt / 15;
                theirs |= run.Theirs;
                if (run.Theirs) continue;
                each?.Invoke(one, run);
                if (each is null && !theirs && one._deadly(one.At)) seen.Deadly++;
                one.Notices(seen, run.Flight, default, run.Figure != SkyFigure.None);
                if (run.Figure == SkyFigure.Drops && was != run.Figure) seen.Drops++;
                if (run.Figure != SkyFigure.None && was != run.Figure) seen.Figures++;
                was = run.Figure;
                if (run is { Place: { } wants, Flight: { Up: true } goes }) seen.Way(goes, one.At, wants);
                var look = run.Flight?.Picture.Look;
                if (look != looked && look == AirLook.ReinIn && !well && run.Flight!.Part == FlightPart.Flies) reins++;
                looked = look;
                if (run.Place is not null) down += Dt;
                if (!ride.Bucks && run.Flight is { Up: true } && !ride.Over) lost += Dt;
            }
            seen.Ends(ride.Over);
            var falls = world.Notes.Any(static n => n.Contains("go in the air"));
            if (falls) seen.LetGo++;
            (seen.Wings, seen.Left, seen.Reins) = (seen.Wings + world.Notes.Count(static n => n.Contains(": None instead")), seen.Left + world.Notes.Count(static n => n.Contains(" leaves its ")), Math.Max(seen.Reins, reins));
            (seen.Down, seen.Longest, seen.Soonest) = (Math.Max(seen.Down, down), Math.Max(seen.Longest, lost), Math.Min(seen.Soonest, lost));
            if (falls) seen.Why.Add($"LET GO {row}: " + string.Join(" / ", world.Notes.TakeLast(7).Select(n => n[Math.Min(14, n.Length)..])));
            if (!ride.Over) seen.Lost++;
            if (world.Tar(one.At)) seen.Sunk++;
            seen.Off = Math.Max(seen.Off, Flat.Of(one.At).To(default));
        }
        return seen;
    }

    /// <summary>Ten minutes of its day: somebody stands near by and frightens it now and then.</summary>
    private static Seen Lives(Land land)
    {
        var seen = new Seen();
        for (var seed = 1UL; seed <= 4; seed++)
        {
            using var one = new SkyPlacesTests();
            one.Is(land);
            var (world, sky) = (one._world, one._sky);
            world.Places[Wings] = new(0, world.Floor(default), 0);
            List<SkySeen> people = [];
            var day = new SkyDay(sky, world, new HorseBody(Wings, CharacterKey.None, default, WildWings.Coat, WasWild: true), WildWings.Life.Soars!, world.Places[Wings], world.Places[Wings], new WildDice(seed), (Flat at, double from, out double y) =>
            {
                var (found, ground) = world.Ground(new(at.X, from, at.Z), SkyNumbers.LooksDown);
                y = ground.Y;
                return found;
            }, world.Clear, at => land == Land.Island && world.Water(at) ? Probe.No : one._may(at) is var may && may != Probe.Yes ? may : SkyRide.Firm(world, at), static _ => { });
            var (down, up) = (0.0, false);
            for (var t = 0.0; t < 600; t += Dt)
            {
                people.Clear();
                if (t % 200 > 60) people.Add(new(new(18, world.Floor(new(18, 0, 6)), 6), WildNumbers.Sneaking));
                Flat? scare = !day.Aloft && (down += Dt) > 25 ? Flat.Of(one.At).Along(seed * 90, 8) : null;
                if (scare is not null) down = 0;
                day.Step(Dt, world.TransformOf(Wings)!.Value, new(people, Scare: scare));
                if (sky.Has) sky.Step(Dt);
                one.Notices(seen, day.Flight, default, false);
                if (day.Aloft && day.Place is { } wants) seen.Way(day.Flight, one.At, wants);
                else if (day.Aloft) seen.Ends(false);
                if (up && !day.Aloft)
                {
                    seen.Ends(true);
                    seen.Drops++;
                    seen.Off = Math.Max(seen.Off, Flat.Of(one.At).To(default));
                    if (world.Tar(one.At)) seen.Sunk++;
                }
                up = day.Aloft;
                seen.Seconds += Dt / 4;
            }
        }
        return seen;
    }

    /// <summary>Under every place something stands that no ray, no list and no physics tells of: it hangs over it and never stands. The lost ride ends all the same, and soon.</summary>
    [Theory]
    [InlineData(Land.Spires)]
    [InlineData(Land.Gorge)]
    [InlineData(Land.Cliff)]
    [InlineData(Land.Edge)]
    [InlineData(Land.Peaks)]
    [InlineData(Land.Island)]
    [InlineData(Land.Glade)]
    [InlineData(Land.Summit)]
    [InlineData(Land.Wood)]
    [InlineData(Land.Village)]
    [InlineData(Land.Meadow)]
    [InlineData(Land.Towers)]
    [InlineData(Land.Bog)]
    [InlineData(Land.Fens)]
    public void ALostRideEndsSoonWhateverStandsThere(Land land)
    {
        var lost = Rides(land, false, holds: true);
        Assert.True(lost.Lost == 0 && lost.LetGo == 15, $"{land}: {lost}\n{string.Join("\n", lost.Why)}");
        Assert.True(lost.Longest <= SkyNumbers.LostMost + 0.1, $"{land}: {lost.Longest:0.0} s\n{lost}");
    }

    /// <summary>Over tar or deadly shroud nobody is let go for not getting to stand there: only the end of the time is stronger.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OverWhatKillsItHoldsThemToTheEnd(bool tar)
    {
        var lost = Rides(Land.Meadow, false, holds: true, (one, run) =>
        {
            if (run is not { Place: not null, Flight.Part: FlightPart.ComesDown }) return;
            if (tar) one._world.Tar = static _ => true;
            else one._deadly = static _ => true;
        });
        Assert.True(lost.Lost == 0 && lost.LetGo == 15 && lost.Soonest >= SkyNumbers.LostMost - 0.1 && lost.Longest <= SkyNumbers.LostMost + 0.1, $"{lost.Soonest:0.0} to {lost.Longest:0.0} s\n{lost}\n{string.Join("\n", lost.Why)}");
    }

    [Theory]
    [InlineData(Land.Spires)]
    [InlineData(Land.Gorge)]
    [InlineData(Land.Cliff)]
    [InlineData(Land.Edge)]
    [InlineData(Land.Peaks)]
    [InlineData(Land.Island)]
    [InlineData(Land.Glade)]
    [InlineData(Land.Summit)]
    [InlineData(Land.Wood)]
    [InlineData(Land.Village)]
    [InlineData(Land.Meadow)]
    [InlineData(Land.Towers)]
    [InlineData(Land.Bog)]
    [InlineData(Land.Fens)]
    public void ItKeepsItsAirAndItsWay(Land land)
    {
        var (won, lost, alone) = (Rides(land, true), Rides(land, false), Lives(land));
        var all = $"{land}\nwon: {won}\nlost: {lost}\nalone: {alone}";
        // Needles and walls all about it are more than it can always get round: it hits one now and then, nobody is hurt by that, and it goes on.
        var (tight, steep) = (land is Land.Spires or Land.Gorge, land == Land.Peaks);
        Assert.True(alone.Crashes == 0 && won.Crashes <= (tight || steep ? 1 : 0) && lost.Crashes <= (tight || steep ? 1 : 0), all);
        Assert.True(tight || Math.Min(won.Lowest, lost.Lowest) >= WildWings.Life.Soars!.Air - (steep ? 6 : 2), all);
        // Whoever has lost it is carried down to where it may stand, and gets off there.
        Assert.True(won.Lost + lost.Lost + lost.LetGo == 0, all);
        // A won one lands where its rider wants to. By itself it stands on no tar, and carries nobody through air that kills.
        Assert.True(lost.Sunk + alone.Sunk + won.Deadly + lost.Deadly == 0, all);
        if (land is Land.Island or Land.Glade or Land.Summit) Assert.True(Math.Max(lost.Off, alone.Off) < 40, all);
        // A deep valley is air enough, and no end of the world.
        if (land == Land.Summit) Assert.True(won.Wings + lost.Wings + won.Left + lost.Left == 0, all);
        // It reins itself in, and goes on with it, and doesn't let go and begin again all the way down.
        // Between walls of 80 m it can be over the rim still when it is over its place, and that is a long way down.
        Assert.True(lost.Reins <= 3 && lost.Down <= (land == Land.Gorge ? 18 : tight || steep ? 16 : 15), all);
        // One way down is one landing: it calls for it once, doesn't go up again before it, and stands where it wanted to. Only a wall in its way lifts it once more.
        foreach (var ways in (List<(int Calls, double High, double Climbs, double Beside)>[])[lost.Ways, alone.Ways])
        {
            Assert.True(ways.Count > 10 && ways.All(w => w.Calls == 1 && w.Beside < (tight ? 4 : steep ? 5 : 3.5)), all);
            Assert.True(ways.Count(static w => w.Climbs > Seen.Again) <= (tight || steep ? 3 : 1), all);
        }
        // Beyond the edge nobody knows what is there.
        if (land == Land.Edge) Assert.True(Math.Max(Math.Max(won.East, lost.East), alone.East) < 85, all);
    }
}
