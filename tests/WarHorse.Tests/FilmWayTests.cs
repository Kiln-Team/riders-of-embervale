// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// The whole way of her last act: what <see cref="HuntMind"/> really says, the word the server makes of it (<see cref="DragonShow"/>), its stamp and the wire (<see cref="RageSays"/>), the other clock
/// (<see cref="RageHeard"/>), and the film on a player's screen (<see cref="DiveShow"/>). Each piece has tests of its own with words made by hand; here nothing is made by hand, for a fault between two of them shows nowhere else.
/// </summary>
public sealed class FilmWayTests
{
    private static readonly EntityId She = new(17);

    /// <summary>How a word gets to one player.</summary>
    /// <param name="Takes">Seconds on the way, and up to <paramref name="Varies"/> more. So late she is drawn there as well.</param>
    /// <param name="RoundTrip">What Kiln says of it; 0: nobody knows.</param>
    /// <param name="Origin">What that player's clock shows when the server's shows nought.</param>
    private readonly record struct Line(string Name, double Takes, double Varies, double RoundTrip, double Origin);
    private static readonly Line[] s_lines =
    [
        new("the game that is the server", 0, 0, 0, 0), new("near", 0.03, 0.02, 0.06, -3000), new("far away", 0.15, 0.1, 0.3, 90000), new("far away, and nobody knows how far", 0.15, 0.1, 0, 12.5),
    ];

    /// <summary>Where they stand decides how far she still has to turn on her way up: the film once stood by how she sprang, thirty to sixty degrees beside her.</summary>
    [Theory]
    [MemberData(nameof(HuntRageCourseTests.Spots), MemberType = typeof(HuntRageCourseTests))]
    public void TheFilmStandsBeforeHerAsSheReallyLooksAndIsOverBeforeAnythingHurtsAgain(string where)
    {
        var all = new string[8][];
        Parallel.For(0, all.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => all[i] = Dive(HuntRageCourseTests.s_spots[where], (ulong)i + 1));
        string[] told = [.. all.SelectMany(a => a)];
        TestContext.Current.TestOutputHelper?.WriteLine(string.Join('\n', told));
        string[] wrong = [.. told.Where(t => t.Contains("WRONG", StringComparison.Ordinal))];
        Assert.True(wrong.Length == 0, $"{where}: {wrong.Length} of {told.Length} wrong\n{string.Join('\n', wrong)}");
    }

    private static string[] Dive((float X, float Z)[] spots, ulong seed)
    {
        var (hunt, _) = HuntAirTests.Up(seed, 2);
        EntityId[] all = [.. hunt.Hunters.Keys];
        foreach (var gone in all.Skip(spots.Length == 0 ? all.Length : spots.Length)) hunt.Hunters.Remove(gone);
        var server = new Server(hunt);
        var show = new DragonShow(server);
        server.Players.AddRange(s_lines.Select(line => new Player(line, (int)seed, server)));
        double Blow() => hunt.Signs.Where(s => s.Sign is { What: DragonDoes.Bomb, Phase: DragonPhase.Now }).Select(s => s.At).DefaultIfEmpty(double.NaN).First();
        for (var (said, end) = (0, hunt.Clock + 220); !(hunt.Clock > Blow() + 1);)
        {
            Assert.True(hunt.Clock < end, $"seed {seed}: no blow, still {hunt.Mind.Stage} {hunt.Mind.InTheAir}");
            foreach (var ((x, z), one) in spots.Zip(all)) hunt.Put(one, hunt.Floor!.Middle + new Vector3(x, 0, z));
            hunt.Step();
            server.Follows();
            // As LiveHunts passes it on.
            for (; said < hunt.Signs.Count; said++)
                if (hunt.Signs[said].Sign is var sign && sign.What != DragonDoes.Breath)
                    show.Does(new(sign.What, sign.Phase, sign.What == DragonDoes.GroundBurns ? EntityId.None : She, HuntTrap.At(FakeHunt.Bait, sign.At), sign.Way, sign.Reach, sign.Hard, sign.Seconds, sign.What is DragonDoes.GroundBurns or DragonDoes.Erupts));
            foreach (var player in server.Players) player.To(hunt.Clock);
        }
        var blow = Blow();
        var (from, who, seconds) = Assert.Single(hunt.Sheltered);
        Assert.Contains(FakeHunt.Ada, who);
        return [.. server.Players.Select(player =>
        {
            var line = player.Line;
            if (player.Views.Count == 0 || player.Ended.Count != 1) return $"seed {seed}, {line.Name}: WRONG, {player.Views.Count} views, ended {player.Ended.Count} times. {string.Join(' ', player.Said)}";
            var (began, ended) = (player.Views[0].At, player.Ended[0]);
            var cuts = player.Views.Where(v => v.View is { Profile: not null, Blend.In.Ticks: 0 }).ToList();
            if (cuts.Count != 1) return $"seed {seed}, {line.Name}: WRONG, {cuts.Count} cuts in the clouds";
            var (cut, profile) = (cuts[0].At, cuts[0].View.Profile!);
            // Where the eye is, seen from her: 0 is right before her nose. She is drawn a little later than she is there.
            var eye = HuntWay.YawOf(-Vector3.Transform(Vector3.UnitZ, profile.Rotation!.Value));
            var meant = ChargeShot.Views[1].Side - 180;
            var up = server.Flies.Where(f => f.At >= cut - line.Takes && f.At <= blow - RageCourse.Top - 0.05).ToList();
            var beside = up.Max(f => Math.Abs(HuntWay.Off(meant, HuntWay.Off(f.Yaw, eye))));
            var before = blow + line.Takes - cut;
            var right = up.Count > 30 && beside < 5 && profile.Follow == She && Math.Abs(profile.Distance - ChargeShot.Views[1].Away) < 0.01f && Math.Abs(before - ChargeShot.Clouds) < 0.15
                && began >= from - 0.01 && ended <= from + seconds && ended > blow - RageCourse.Back - 0.05;
            return FormattableString.Invariant($"seed {seed}, {line.Name}: {(right ? "right" : "WRONG")}, the eye {beside:0.0} degrees off its place before her, {profile.Distance:0.0} m away, at the cut {before:0.00} s before she strikes; the film begins {began - from:0.00} s into the shelter and lets go {from + seconds - ended:0.00} s before its end");
        })];
    }

    /// <summary>The server's side: where she is, and everything that is said of her goes out to all.</summary>
    private sealed class Server(FakeHunt hunt) : IDragonShowHost
    {
        internal readonly List<Player> Players = [];
        /// <summary>Where she was at every step, how she was turned, and which way she looked, in degrees.</summary>
        internal readonly List<(double At, WorldPosition Feet, Quaternion Turn, float Yaw)> Flies = [];
        private readonly RageSays _says = new();
        internal FakeHunt Hunt => hunt;

        internal void Follows()
        {
            var yaw = hunt.Mind.Way?.Yaw ?? (Flies.Count > 0 ? Flies[^1].Yaw : 0);
            var turn = hunt.Flown.Count > 0 && hunt.Flown[^1].At == hunt.Clock ? hunt.Flown[^1].Attitude : HuntWay.Level(yaw);
            Flies.Add((hunt.Clock, HuntTrap.At(FakeHunt.Bait, hunt.Feet), turn, yaw));
        }

        public double? Ground(WorldPosition from, double down) =>
            FakeHunt.Bait.Y + (hunt.Floor!.Height(new((float)(from.X - FakeHunt.Bait.X), 0, (float)(from.Z - FakeHunt.Bait.Z))) ?? 0) is var y && from.Y >= y && from.Y - down <= y ? y : null;
        public (WorldPosition Feet, Quaternion Turn)? Where(EntityId body) => body == She && Flies.Count > 0 ? (Flies[^1].Feet, Flies[^1].Turn) : null;
        public float Size(EntityId body) => 1;
        public IReadOnlyList<EntityId> Near(WorldPosition at, double metres) => [.. hunt.Hunters.Where(h => HuntTrap.At(FakeHunt.Bait, h.Value.At).DistanceTo(at) <= metres).Select(h => h.Key)];
        public EffectsAmount Amount => EffectsAmount.Full;
        public void Tell(DragonFeltWord word)
        {
            // As LiveBreaths sends it.
            var (w, timed) = (new NetWriter(), RageWord.Times(word.What));
            if (timed) _says.Says(word, hunt.Clock).Encode(w);
            else word.Encode(w);
            foreach (var player in Players) player.Sent(hunt.Clock, timed, w.ToArray());
        }
        public void Tell(DragonBreathWord word) { }
        public void Tell(DragonStruckWord word) { }
        public void Tell(DragonCloudWord word) { }
        public void Tell(DragonBurnsWord word) { }
        public void Tell(EntityId on, DragonLandedWord word) { }
        public void Jolts(WorldPosition at, in FeltShake shake, double hard) { }
        public void Jolts(EntityId rider, double metres) { }
    }

    /// <summary>One player's game. All times it keeps for the test are the server's.</summary>
    private sealed class Player : IDiveScreen
    {
        internal readonly Line Line;
        internal readonly List<(double At, CameraOverride View)> Views = [];
        internal readonly List<double> Ended = [];
        internal readonly List<string> Said = [];
        private readonly Server _server;
        private readonly Random _random;
        private readonly RageHeard _heard = new();
        private readonly DiveShow _show;
        private readonly Queue<(double At, bool Timed, byte[] Word)> _comes = new();
        private double _now, _last, _until;
        private uint _effects;

        internal Player(Line line, int seed, Server server)
        {
            (Line, _server, _random, _now) = (line, server, new Random(seed), server.Hunt.Clock);
            _show = new(this);
        }

        /// <summary>They come in the order in which they were sent.</summary>
        internal void Sent(double now, bool timed, byte[] word) => _comes.Enqueue((_last = Math.Max(_last, now + Line.Takes + Line.Varies * _random.NextDouble()), timed, word));

        internal void To(double now)
        {
            for (; _now <= now; _now += 1 / 60.0)
            {
                if (_now >= _until) Films = false;
                // As LiveBreaths hears it.
                while (_comes.TryPeek(out var next) && next.At <= _now)
                {
                    _comes.Dequeue();
                    var reader = new NetReader(next.Word);
                    if ((next.Timed ? _heard.Read(RageWord.Decode(ref reader), next.At + Line.Origin, Line.RoundTrip, _now + Line.Origin) : DragonFeltWord.Decode(ref reader)) is { } sign) _show.Hear(sign);
                }
                _show.Step(_now + Line.Origin, 1);
            }
        }

        private WorldPosition Feet(EntityId who) => HuntTrap.At(FakeHunt.Bait, _server.Hunt.Hunters[who].At);
        public WorldPosition? Here() => Feet(FakeHunt.Ada);
        public CinemaShots Shots => CinemaShots.All;
        public bool Flashes => true;
        public string? NeedsOwnView() => null;
        public int Presses => 0;
        public bool Films { get; private set; }
        public void Film(CameraOverride view)
        {
            Views.Add((_now, view));
            (Films, _until) = (true, _now + view.Duration.TotalSeconds);
        }
        public void FilmEnds()
        {
            Ended.Add(_now);
            Films = false;
        }
        public void Bars(bool there) { }
        public IReadOnlyList<(WorldPosition Feet, bool Own)> Stand(IReadOnlyList<EntityId> players) => [.. players.Select(p => (Feet(p), p == FakeHunt.Ada))];
        public (WorldPosition At, Quaternion Turn)? Drawn(EntityId body)
        {
            var i = _server.Flies.Count - 1;
            while (i > 0 && _server.Flies[i].At > _now - Line.Takes) i--;
            return i < 0 ? null : (_server.Flies[i].Feet, _server.Flies[i].Turn);
        }
        public ScreenHandle Screen(ScreenEffect effect) => new(++_effects);
        public void Stop(ScreenHandle effect, bool atOnce) { }
        public void Hear(string cue, double volume) { }
        public void Says(string line) => Said.Add(line);
    }
}
