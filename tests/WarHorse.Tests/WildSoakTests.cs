// SPDX-License-Identifier: MIT
#pragma warning disable xUnit1031  // each task is over by then: the test has stepped until it was
using System.Numerics;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>
/// Four players at once among all the animals that can be tamed, for minutes, doing whatever comes to their mind: they sneak up, feed, fight, get on and let go, and in the middle of it they lose their line, die, are carried
/// off or come back, while the server hangs, the ground isn't loaded yet and the game takes a body away. Nobody checks here that a game goes as it should: only that nobody is ever stuck, and nothing is left behind.
/// </summary>
public sealed class WildSoakTests : IDisposable
{
    /// <summary>The land is at height 0. A lake about the middle of the world: its western half as the turtle wants one (<see cref="IslandHerdTests"/>), its eastern as the crocodile does (<see cref="BaitHerdTests"/>).</summary>
    private const double Surface = -0.1, Shore = 60, Shallows = 3, Lies = 12, Shallow = -0.4, Bed = -1.05, Deep = -4.1;
    private static double Height(Flat at) => at.To(new(0, 0)) is var far && far >= Shore ? 0 : at.X > 0 ? far >= Shore - 4 ? -0.3 : Deep : far >= Shore - Shallows ? Shallow : far >= Shore - Shallows - Lies ? Bed : Deep;

    private readonly IDisposable _lives = Mounts.With((WildCat.Key, WildCat.Text()), (WildSting.Key, WildSting.Text()), (WildCroc.Key, WildCroc.Text()), (WildTurtle.Key, WildTurtle.Text()));
    public void Dispose() => _lives.Dispose();

    /// <summary>Several rides under water at once.</summary>
    private sealed class Seas(FakeWorld world) : IDiveHost
    {
        private readonly Dictionary<EntityId, AirOrder?> _flying = [];
        internal bool Refuses;
        public AirNow Read(RideSnapshot ride) =>
            new(_flying.ContainsKey(ride.Id.Body) ? AirPlace.Air : AirPlace.Ground, At(ride).Y - Surface + world.Lake(At(ride)), default, default, LandNo.None, null, null);
        private WorldPosition At(RideSnapshot ride) => world.Places.GetValueOrDefault(ride.Id.Body);
        public string? TakeOff(RideSnapshot ride, out bool later)
        {
            later = Refuses;
            if (Refuses) return "not now";
            _flying[ride.Id.Body] = null;
            return null;
        }
        public bool Fly(RideSnapshot ride, in AirOrder order)
        {
            if (_flying.ContainsKey(ride.Id.Body)) _flying[ride.Id.Body] = order;
            return true;
        }
        public bool Drop(RideSnapshot ride) => _flying.Remove(ride.Id.Body);
        public void Landed(RideSnapshot ride) { }
        public double WaterOver(WorldPosition ground) => world.Lake(ground) > 0 ? Math.Max(0, Surface - ground.Y) : 0;
        public void Breathe(EntityId one) { }

        internal void Step(double seconds)
        {
            foreach (var (body, last) in _flying)
            {
                if (last is not { } order || !world.Places.TryGetValue(body, out var at)) continue;
                var to = new WorldPosition(at.X + order.Velocity.X * seconds, at.Y + order.Velocity.Y * seconds, at.Z + order.Velocity.Z * seconds);
                world.Places[body] = to with { Y = Math.Max(to.Y, Surface - world.Lake(to)) };
                world.Yaws[body] = Math.Atan2(order.Look.X, order.Look.Z) * 180 / Math.PI;
            }
        }
    }

    /// <summary>One of the four.</summary>
    private sealed class Somebody(int number, EntityId entity)
    {
        internal int Number => number;
        internal EntityId Entity = entity;
        internal readonly CharacterKey Character = new((uint)(5 + number), Guid.NewGuid());
        internal Flat At;
        internal double Looks, Pace, Way, Until, Back, Down;
        internal EntityId Follows;
        internal double Keeps;
        internal bool Here = true, Sneaks, Armed;
        /// <summary>The animal whose game they play as somebody would who knows it, and for how long.</summary>
        internal HerdHorse? Plays;
        internal double For;
        internal readonly FakeInput Keys = new();
    }

    private sealed class World
    {
        internal readonly FakeWild Wild;
        internal readonly WildHerds Herds;
        internal readonly Seas Sea;
        internal readonly Random Luck;
        internal readonly List<Somebody> All = [];
        internal readonly Dictionary<string, int> Seen = [];
        internal double Time, Longest, Total;
        internal int Steps;
        private readonly List<Task<StableReply>> _asked = [];
        private readonly Dictionary<EntityId, double> _sits = [], _up = [];
        private uint _numbers = 16;
        private ulong _step;
        private double _asks, _odd, _keys;
        private static string Does(object play) => play.GetType().GetProperty("Does", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public)?.GetValue(play)?.ToString() ?? play.GetType().Name;
        internal bool Rough = true;
        private readonly double _often;

        internal World(int seed)
        {
            Luck = new Random(seed);
            _often = (seed % 4) switch { 0 => 1, 3 => 0.1, _ => 0.3 };
            Wild = new FakeWild
            {
                Land = at => (Probe.Yes, new(at.X, Height(at), at.Z), true), Deep = static ground => Math.Clamp(Surface - ground.Y, 0, 4), ChecksRange = false,
            };
            var world = Wild.World;
            world.Water = static at => at.Y < Surface - 0.05;
            world.GroundAt = static above => (Probe.Yes, above with { Y = Height(Flat.Of(above)) });
            world.Lake = static at => Math.Max(0, Surface - Height(Flat.Of(at)));
            (world.CanDrive, world.KnowsFeet) = (true, true);
            Wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
            for (var x = -3; x < 3; x++)
                for (var z = -3; z < 3; z++)
                    foreach (var mount in Mounts.All)
                        if (mount.Wild is { } wild) Wild.Notes.Nothing(new(x, z, wild.Map), 1);
            // One herd of each kind that lives on land, round the lake: near enough for all of them to be there at once.
            var way = 0;
            foreach (var mount in Mounts.All)
            {
                if (mount.Wild is not { } life || life.Waters is not null) continue;
                var home = new Flat(0, 0).Along(45 + 90 * way++, 110);
                Wild.Notes.Found(new((int)Math.Floor(home.X / 384), (int)Math.Floor(home.Z / 384), life.Map), new(home.X, 0, home.Z), 100, 1);
            }
            Herds = new WildHerds(Wild, world, null!);
            Wild.Counts = Herds.Counts;
            (Wild.Pantry, Wild.Stall) = (Meal, Takes);
            Sea = new Seas(world);
            world.Depths = Sea;
            world.KeysOf = player => All.First(who => who.Entity == player).Keys;
            world.BodyOf = player => Horses.FirstOrDefault(h => h.Ride is { } ride && ride.Player == player)?.Body ?? EntityId.None;
            for (var i = 0; i < 4; i++)
            {
                All.Add(new Somebody(i, new(_numbers++)));
                Joins(All[i], new Flat(0, 0).Along(Luck.NextDouble() * 360, 75));
            }
        }

        // What the game answers some steps later, when much can have happened.
        private readonly List<(TaskCompletionSource Then, int In)> _later = [];
        private Task Later(int most)
        {
            var steps = Luck.Next(most + 1);
            if (steps == 0) return Task.CompletedTask;
            _later.Add((new(), steps));
            return _later[^1].Then.Task;
        }

        private void Answers()
        {
            for (var i = 0; i < _later.Count; i++) _later[i] = _later[i] with { In = _later[i].In - 1 };
            foreach (var (then, _) in _later.Where(l => l.In <= 0).ToArray()) then.SetResult();
            _later.RemoveAll(static l => l.In <= 0);
        }

        private async Task<WildMeal?> Meal()
        {
            if (Wild.Food <= 0) return null;
            await Later(15);
            return Wild.Meal();
        }

        private readonly HashSet<EntityId> _taking = [], _theirs = [];

        /// <summary>As <see cref="HorseKeeper"/> does it: the stable first, then the body where that can be kept, and at last the wild one goes.</summary>
        private async Task<TameResult> Takes(EntityId player, WildHorse horse)
        {
            Assert.True(_taking.Add(horse.Body), $"{horse.Body} is being taken into two stables");
            Assert.DoesNotContain(horse.Body, _theirs);
            await Later(20);
            if (!Wild.Room.Ok)
            {
                _taking.Remove(horse.Body);
                return new(StableReply.No("stable/full"));
            }
            _theirs.Add(horse.Body);
            var back = Luck.Next(2) == 0 ? horse.HandOver?.Invoke() : null;
            await Later(10);
            if (Luck.Next(3) == 0) back?.Invoke();
            await Later(5);
            horse.Leave();
            _taking.Remove(horse.Body);
            Saw($"tamed {horse.Coat.Split('-')[0]}");
            return new(StableReply.Done("stable/tamed"), new TamedHorse());
        }

        internal IEnumerable<HerdHorse> Horses => Herds.All.SelectMany(herd => herd.Horses);
        private void Saw(string what) => Seen[what] = Seen.GetValueOrDefault(what) + 1;
        private bool Now(double timesAMinute, double dt) => Luck.NextDouble() < timesAMinute * dt / 60;

        private void Joins(Somebody who, Flat at)
        {
            (who.Here, who.At, who.Down, who.Until) = (true, at, 0, 0);
            Wild.World.Characters[who.Entity] = who.Character;
            Shows(who);
        }

        private void Shows(Somebody who)
        {
            if (!who.Here) return;
            var y = Math.Max(Height(who.At), Surface - 1.6);
            var ride = Horses.FirstOrDefault(h => h.Ride is { Seated: true } r && r.Player == who.Entity);
            if (ride is not null && Wild.World.Places.TryGetValue(ride.Body, out var on)) (who.At, y) = (Flat.Of(on), on.Y);
            var (sin, cos) = Math.SinCos(who.Looks * Math.PI / 180);
            Wild.Players[who.Entity] = new WildVisitor(who.Entity, (uint)(100 + who.Number), new(who.At.X, y, who.At.Z), Up: who.Down <= 0, Sneaks: who.Sneaks, Armed: who.Armed, Looks: new((float)sin, 0, (float)cos));
            Wild.World.Places[who.Entity] = new(who.At.X, y, who.At.Z);
        }

        /// <summary>Their line is gone: the game takes their body out of the world and their seat with it, and says nothing to anybody.</summary>
        internal void Leaves(Somebody who)
        {
            who.Here = false;
            who.Back = 5 + Luck.NextDouble() * 40;
            Unseats(who);
            Wild.Players.Remove(who.Entity);
            Wild.World.Places.Remove(who.Entity);
            Wild.World.Characters.Remove(who.Entity);
            Saw("left");
        }

        private void Unseats(Somebody who)
        {
            foreach (var (id, seat) in Wild.World.Seats.ToArray())
                if (seat.Rider == who.Entity && seat.Status is RideStatus.Boarding or RideStatus.Active) Wild.World.Seats[id] = seat with { Status = RideStatus.Ended, Reason = RideReason.Disconnected };
        }

        private void Lives(Somebody who, double dt)
        {
            if (!who.Here)
            {
                if ((who.Back -= dt) > 0) return;
                // The game gives a number to somebody else as soon as it is free.
                var free = All.All(other => other == who || other.Entity != who.Entity) && Luck.Next(2) == 0;
                if (!free) who.Entity = new(_numbers++);
                Joins(who, new Flat(0, 0).Along(Luck.NextDouble() * 360, 62 + Luck.NextDouble() * 80));
                return;
            }
            if (who.Down > 0)
            {
                if ((who.Down -= dt) <= 0) who.At = new Flat(0, 0).Along(Luck.NextDouble() * 360, 70 + Luck.NextDouble() * 250);
                Shows(who);
                return;
            }
            if (Rough)
            {
                if (Now(0.35 * _often, dt)) { Leaves(who); return; }
                if (Now(0.35 * _often, dt)) { who.Down = 6; Unseats(who); Saw("died"); Shows(who); return; }
                if (Now(0.2 * _often, dt)) { who.At = new Flat(0, 0).Along(Luck.NextDouble() * 360, 65 + Luck.NextDouble() * 300); Unseats(who); Saw("carried off"); }
            }
            if ((who.For -= dt) <= 0)
            {
                var near = Horses.Where(h => Herds.All.First(herd => herd.Horses.Contains(h)).Horses[0] == h && Flat.Of(h.At).To(who.At) < 150).ToArray();
                (who.Plays, who.For) = near.Length > 0 && Luck.Next(6) > 0 ? (near[Luck.Next(near.Length)], 90 + 240 * Luck.NextDouble()) : (null, 20);
            }
            if (who.Plays is { } game && (Horses.Contains(game) || game.Ride is not null))
            {
                Games(who, game, dt);
                Shows(who);
                Presses(who, dt);
                return;
            }
            if ((who.Until -= dt) <= 0) Decides(who);
            if (who.Follows != EntityId.None && Wild.World.TransformOf(who.Follows) is { } it)
            {
                var there = Flat.Of(it.Position);
                who.Looks = who.At.Toward(there);
                var off = who.At.To(there) - who.Keeps;
                who.At = who.At.Along(who.Looks, Math.Clamp(off, -who.Pace * dt, who.Pace * dt));
            }
            else who.At = who.At.Along(who.Way, who.Pace * dt);
            // Nobody walks to the end of the world.
            if (who.At.To(new(0, 0)) > 190) who.Way = who.At.Toward(new(0, 0));
            Shows(who);
            Presses(who, dt);
        }

        private void Goes(Somebody who, Flat to, double pace, double dt)
        {
            var far = who.At.To(to);
            if (far > 0.05) who.At = who.At.Along(who.At.Toward(to), Math.Min(far, pace * dt));
            who.Sneaks = pace < 2.5;
        }

        /// <summary>Somebody who knows how each of them is won, and does it, more or less.</summary>
        private void Games(Somebody who, HerdHorse it, double dt)
        {
            (who.Follows, who.Armed) = (EntityId.None, false);
            if (it.Body.IsNone || !Wild.World.Places.TryGetValue(it.Body, out var place))
            {
                // Its home, or where its tracks end.
                var herd = Herds.All.FirstOrDefault(h => h.Horses.Contains(it));
                if (herd is not null) Goes(who, herd.Hunt is { Line.Count: > 0 } hunt ? hunt.Line[^1].At : Flat.Of(herd.Home).Along(0, 40), 6, dt);
                return;
            }
            var (at, yaw, does) = (Flat.Of(place), Wild.World.Yaws.GetValueOrDefault(it.Body), it.Plays && it.Play is { } play ? Does(play) : "");
            var far = who.At.To(at);
            void Nears(double pace, double to) { if (far > to) Goes(who, at.Along(at.Toward(who.At), to), pace, dt); }
            who.Looks = who.At.Toward(at);
            switch (it.Mount.Key)
            {
                case WildTurtle.Key:
                    if (does is "Dozes" or "Eats" or "Peeks") Goes(who, at.Along(yaw, 3.8), 6, dt);
                    else if (Wild.Prompts.TryGetValue(it.Body, out var on) && on.Key == "prompt/get-on") Goes(who, at.Along(yaw - 90, 3), 6, dt);
                    else Nears(3, 12);
                    break;
                case WildCroc.Key:
                    if (Wild.Prompts.TryGetValue(it.Body, out var ride) && ride.Key == "prompt/get-on" || does is "Eats" or "Full") Goes(who, at.Along(yaw + 90, 2), 6, dt);
                    else Goes(who, at.Along(yaw, 5), 6, dt);
                    break;
                case "fox":
                    // Whoever turns their back on it is robbed. Then they run after it, and sneak up to where it hides.
                    if (does is "Rests" or "Watches" or "Comes" or "LooksAway" or "Snatches")
                    {
                        Nears(2, 14);
                        who.Looks += 180;
                    }
                    else if (does is "Hides" or "Hushes" or "Sits" or "GoesHome" or "") Nears(2, 1.9);
                    else if (does is "Found" or "Brings" or "LaysDown") { }
                    else Nears(6, 9);
                    break;
                case WildCat.Key:
                    if (does == "Leaps") Goes(who, who.At.Along(at.Toward(who.At) + 90, 3), 6, dt);
                    else if (does == "") Nears(1.2, 1.8);
                    break;
                case WildSting.Key:
                    if (does is "Stuck") Nears(6, 1.5);
                    else if (does is "Claws" or "Stings") Goes(who, who.At.Along(at.Toward(who.At) + 100, 3), 6, dt);
                    else Nears(4, 4);
                    break;
                default:
                    Nears(1.2, 1.8);
                    break;
            }
        }

        private void Decides(Somebody who)
        {
            who.Until = 1 + Luck.NextDouble() * 9;
            who.Sneaks = Luck.Next(3) > 0;
            who.Armed = Luck.Next(6) == 0;
            who.Pace = who.Sneaks ? 1.4 : Luck.Next(2) == 0 ? 2.5 : 6;
            who.Way = Luck.NextDouble() * 360;
            who.Keeps = Luck.Next(3) switch { 0 => 2.2, 1 => 3.8, _ => 1 + Luck.NextDouble() * 12 };
            var near = Wild.Bodies.Where(b => Wild.World.TransformOf(b) is { } t && Flat.Of(t.Position).To(who.At) < 60).ToArray();
            who.Follows = near.Length > 0 && Luck.Next(5) > 0 ? near.OrderBy(b => Flat.Of(Wild.World.Places[b]).To(who.At)).ElementAt(Luck.Next(Math.Min(near.Length, 3))) : EntityId.None;
            if (who.Follows == EntityId.None && Luck.Next(2) == 0) (who.Way, who.Pace, who.Until) = (who.At.Toward(new Flat(0, 0).Along(45 + 90 * Luck.Next(4), 100)), 6, 15);
            // The leopard comes to who has followed her tracks to their end.
            var prints = Wild.Prints;
            if (Luck.Next(4) == 0 && prints.Count > 0) (who.At, who.Follows) = (Flat.Of(prints[^1].At), EntityId.None);
        }

        private void Presses(Somebody who, double dt)
        {
            foreach (var (body, prompt) in Wild.Prompts.ToArray())
                if (prompt.Reader == who.Entity && Now(80, dt) && Wild.World.TransformOf(body) is { } t && Flat.Of(t.Position).To(who.At) < 6)
                {
                    Saw(prompt.Key);
                    prompt.Accept(who.Entity);
                    // And twice, in the same step.
                    if (Luck.Next(8) == 0) prompt.Accept(who.Entity);
                }
            // Somebody presses the prompt that was another one's a moment ago.
            if (Now(4, dt) && Wild.Prompts.Count > 0) Wild.Prompts.Values.ElementAt(Luck.Next(Wild.Prompts.Count)).Accept(who.Entity);
            if ((who.Armed || who.Follows != EntityId.None && Wild.AllRaids.Count == 0) && Now(who.Armed ? 60 : 12, dt) && who.Follows != EntityId.None && Wild.World.TransformOf(who.Follows) is { } it && Flat.Of(it.Position).To(who.At) < 4)
            {
                Saw("hit");
                _ = Herds.Counts(who.Follows, who.Entity);
            }
            if (Now(0.5, dt)) Herds.LetsGo(who.Entity);
            if (Now(30, dt)) _ = Herds.SeenBy(who.Entity);
        }

        /// <summary>One step of the server.</summary>
        internal void Step(double dt)
        {
            Time += dt;
            var moves = SaddleTick.Moved(dt);
            Wild.Moves = moves;
            Where = $"{Time:0.0} s, the players";
            foreach (var who in All) Lives(who, moves);
            if (Rough) Odd(dt);
            Asks(dt);
            foreach (var who in All)
            {
                var sign = Horses.FirstOrDefault(h => h.Ride is { } ride && ride.Player == who.Entity)?.Ride!.Bucking.Sign ?? default;
                who.Keys.Current = FakeWorld.Keys(_step + 1) with { Move = Luck.Next(12) > 0 ? sign : new Vector2(Luck.Next(3) - 1, 0) };
            }
            (Wild.World.Asked, Wild.Looked, Wild.Looks) = (false, 0, 0);
            Where = $"{Time:0.0} s, the herds";
            Answers();
            var from = System.Diagnostics.Stopwatch.GetTimestamp();
            Herds.Tick(new SaddleTick(++_step, dt));
            var took = System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds;
            (Total, Steps, Longest) = (Total + took, Steps + 1, Math.Max(Longest, took));
            // Kiln has time for so many in a step, for all mods together.
            Assert.True(Wild.Looks + Wild.Looked <= 64, $"after {Time:0.0} s: {Wild.Looks + Wild.Looked} looks at the ground in one step");
            Where = $"{Time:0.0} s, after them";
            Wild.Obey(moves);
            Sea.Step(moves);
            foreach (var (body, order) in Wild.World.LastOrder)
                if (Wild.World.Places.TryGetValue(body, out var at))
                {
                    var to = new Flat(at.X + order.Move.X * order.Speed * moves, at.Z + order.Move.Y * order.Speed * moves);
                    var up = order.Rise is { } rise ? rise * moves : order.Jump ? 0.2 : -6 * moves;
                    Wild.World.Places[body] = new(to.X, Math.Max(Height(to), at.Y + up), to.Z);
                    if (order.Look != default) Wild.World.Yaws[body] = Math.Atan2(order.Look.X, order.Look.Y) * 180 / Math.PI;
                }
            Wild.World.LastOrder.Clear();
            Wild.World.StepMoves();
            Wild.World.SeatAll();
            foreach (var raid in Wild.AllRaids)
                if (!raid.Gone && raid.Came.Count > raid.Dead)
                {
                    raid.Near = Luck.Next(3);
                    if (Now(12, dt)) raid.Dead++;
                }
            Holds(dt);
        }

        /// <summary>Somebody asks for the two that live in the water, and now and then for one of the others.</summary>
        private void Asks(double dt)
        {
            if ((_asks -= dt) > 0) return;
            _asks = 8;
            foreach (var answer in _asked.Where(a => a.IsCompleted)) Saw($"asked: {answer.Result.Key}");
            _asked.RemoveAll(static a => a.IsCompleted);
            var here = All.Where(who => who.Here && who.Down <= 0 && who.At.To(new(0, 0)) is > 61 and < 110).ToArray();
            if (here.Length == 0) return;
            var who = here[Luck.Next(here.Length)];
            foreach (var mount in Mounts.All)
                if (mount.Wild is { } life && (life.Waters is not null ? mount.Key == (who.At.X > 0 ? WildCroc.Key : WildTurtle.Key) : Luck.Next(12) == 0) && !Horses.Any(h => h.Mount == mount && !h.Body.IsNone))
                {
                    _asked.Add(Herds.Visit(who.Entity, who.At.Toward(new(0, 0)), mount));
                    return;
                }
        }

        /// <summary>What goes wrong with a server and its world.</summary>
        private void Odd(double dt)
        {
            if ((_odd -= dt) <= 0)
            {
                (Wild.Unloaded, Wild.Loads, Wild.Refuses, Wild.Steers, Sea.Refuses, Wild.LooksAStep, Wild.HasPrints, Wild.HasThings, Wild.Food) = (static _ => false, static _ => false, false, true, false, int.MaxValue, true, true, 100);
                Wild.Room = StableReply.Done("");
                Wild.Closed = false;
                _odd = 1 + Luck.NextDouble() * 12;
                switch (Luck.Next(_often < 1 ? 32 : 16))
                {
                    case 0: Wild.Unloaded = static _ => true; Wild.Loads = static _ => true; _odd = 2; Saw("not loaded"); break;
                    case 1: Wild.Refuses = true; Saw("no leaps"); break;
                    case 2: Wild.Steers = false; _odd = 3; Saw("no steering"); break;
                    case 3: Sea.Refuses = true; _odd = 3; Saw("no dives"); break;
                    case 4: Wild.LooksAStep = 1; Saw("few looks"); break;
                    case 5: Wild.Food = 0; Saw("no food"); break;
                    case 6: Wild.Room = StableReply.No("stable/full"); Saw("stable full"); break;
                    case 8 when Luck.Next(3) == 0: Wild.Closed = true; _odd = 2; Saw("no world"); break;
                    case 9 when Luck.Next(3) == 0: Herds.Reset(); Assert.Equal(0, Wild.Held); Assert.Empty(Wild.Bodies); Saw("the world ended"); break;
                    case 7: (Wild.HasPrints, Wild.HasThings) = (false, false); Saw("no things"); break;
                }
            }
            if (!Now(_often, dt)) return;
            var bodies = Horses.Where(h => !h.Body.IsNone && Wild.Bodies.Contains(h.Body)).Select(h => h.Body).ToArray();
            if (bodies.Length == 0) return;
            var one = bodies[Luck.Next(bodies.Length)];
            // Who sits on it when it dies or is taken away sits on nothing.
            if (Luck.Next(2) == 0) { Wild.Dead.Add(one); Saw("an animal died"); }
            else { Wild.World.Gone.Add(one); Wild.World.Places.Remove(one); Saw("a body was gone"); }
            foreach (var (id, seat) in Wild.World.Seats.ToArray())
                if (seat.Id.Body == one && seat.Status is RideStatus.Boarding or RideStatus.Active) Wild.World.Seats[id] = seat with { Status = RideStatus.Ended, Reason = RideReason.Stale };
        }

        /// <summary>What has to be true after every step.</summary>
        private void Holds(double dt)
        {
            // The two that this test asks for itself.
            Wild.World.Warnings.RemoveAll(static line => line.StartsWith("Tracks in the wild", StringComparison.Ordinal) || line.EndsWith("the game doesn't let one take off.", StringComparison.Ordinal));
            Assert.True(Wild.World.Warnings.Count == 0, $"after {Time:0.0} s: {string.Join("\n", Wild.World.Warnings.Take(3))}");
            foreach (var body in Wild.Forgotten) Wild.Bodies.Remove(body);
            Wild.Forgotten.Clear();
            var horses = Horses.Where(h => !h.Body.IsNone).ToArray();
            Assert.True(horses.Length <= WildNumbers.BodiesAtOnce, $"{horses.Length} of them at once");
            Assert.Equal(horses.Length, horses.Select(h => h.Body).Distinct().Count());
            // None that nobody knows any more, and none that is theirs and isn't there.
            Assert.True(Wild.Bodies.SetEquals(horses.Select(h => h.Body)), $"after {Time:0.0} s: in the world {string.Join(" ", Wild.Bodies)}, in the herds {string.Join(" ", horses.Select(h => $"{h.Body}{(h.Taken ? " taken" : "")}"))}");
            foreach (var (body, prompt) in Wild.Prompts)
                Assert.True(Wild.Bodies.Contains(body), $"after {Time:0.0} s: {prompt.Key} is still on {body}, a {Wild.CoatOf.GetValueOrDefault(body)} that is {(Wild.Dead.Contains(body) ? "dead" : Wild.World.Gone.Contains(body) ? "gone" : "neither dead nor gone")}");
            var rides = Horses.Where(h => h.Ride is not null).Select(h => (h.Body, Who: h.Ride!.Player)).ToArray();
            Assert.Equal(rides.Length, rides.Select(r => r.Who).Distinct().Count());
            // Who sits there belongs there.
            foreach (var seat in Wild.World.Seats.Values)
                if (seat.Status is RideStatus.Boarding or RideStatus.Active) Assert.Contains((seat.Id.Body, seat.Rider), rides);
            // Who lies on the ground has none for a few seconds more.
            Wild.World.DodgeHolds.RemoveAll(static hold => hold.Disposed);
            _keys = Wild.World.DodgeHolds.Count > rides.Length ? _keys + dt : 0;
            Assert.True(_keys < 20, $"after {Time:0.0} s {Wild.World.DodgeHolds.Count} players' keys are still held, and {rides.Length} ride");
            foreach (var who in rides) _sits[who.Who] = _sits.GetValueOrDefault(who.Who) + dt;
            foreach (var gone in _sits.Keys.Except(rides.Select(r => r.Who)).ToArray()) _sits.Remove(gone);
            Assert.All(_sits, one => Assert.True(one.Value < 180, $"{one.Key} has been on {rides.First(r => r.Who == one.Key).Body} for three minutes"));
            // Poses and hands of somebody who isn't there, or who has had them for longer than anything lasts.
            var kept = Wild.OnFoot.Where(p => !p.Over).Select(p => p.Player).Concat(Wild.Hands.Where(h => !h.Disposed).Select(h => h.Player)).Distinct().ToArray();
            foreach (var one in kept) _up[one] = _up.GetValueOrDefault(one) + (Wild.Players.TryGetValue(one, out var there) && there.Up ? dt : 20 * dt);
            foreach (var gone in _up.Keys.Except(kept).ToArray()) _up.Remove(gone);
            Assert.All(_up, one => Assert.True(one.Value < 60, $"after {Time:0.0} s {one.Key} still has a pose or a held out hand: {string.Join(", ", Wild.OnFoot.Where(p => !p.Over && p.Player == one.Key).Select(p => p.Pose))}"));
            foreach (var over in Wild.OnFoot.Where(p => p.Over).ToArray()) Wild.OnFoot.Remove(over);
            foreach (var over in Wild.Hands.Where(h => h.Disposed).ToArray()) Wild.Hands.Remove(over);
            Wild.TakenIn.Clear();
            foreach (var told in Wild.Told) Saw($"said {told.Line.Key}");
            Wild.Told.Clear();
            Wild.Sounds.Clear();
        }

        /// <summary>Everybody goes: what they had is given back, and the animals go too.</summary>
        internal void Ends()
        {
            Rough = false;
            Odd(1000);
            foreach (var who in All.Where(who => who.Here).ToArray()) Leaves(who);
            foreach (var who in All) who.Back = double.PositiveInfinity;
            for (var i = 0; i < 30 * 5; i++) Step(1.0 / 30);
            Assert.Empty(Wild.World.Seats.Values.Where(seat => seat.Status is RideStatus.Boarding or RideStatus.Active));
            Assert.Equal(0, Wild.Held);
            for (var i = 0; i < 30 * 200; i++) Step(1.0 / 30);
            Assert.Empty(Wild.Bodies);
            Herds.Reset();
            Assert.Empty(Wild.World.Warnings);
            Assert.Equal((0, 0, 0, 0), (Wild.Held, Wild.Things.Count, Wild.Carried.Count, Wild.Prints.Count));
            Assert.All(Wild.AllRaids, raid => Assert.True(raid.Gone));
            Assert.Empty(Wild.Prompts);
            Assert.Empty(Wild.World.Clean);
        }

        internal string Where = "";
        internal string Report => string.Create(System.Globalization.CultureInfo.InvariantCulture,
            $"{Steps} steps, {Total / Steps:0.000} ms on average, {Longest:0.0} ms the longest; {string.Join(", ", Seen.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => $"{s.Key} {s.Value}"))}");
    }

    [Theory]
    [InlineData(1), InlineData(2), InlineData(3), InlineData(4)]
    public void WhateverFourPlayersDoNobodyIsStuckAndNothingIsLeft(int seed)
    {
        World? it = null;
        var all = Task.Run(() => Lasts(seed, world => it = world));
        if (!all.Wait(TimeSpan.FromSeconds(90))) Assert.Fail($"it never ends: {it?.Where}, {it?.Report}");
    }

    private static void Lasts(int seed, Action<World> begins)
    {
        var world = new World(seed);
        begins(world);
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        for (var t = 0.0; t < 420;)
        {
            Assert.True(System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalSeconds < 60, $"too slow: at {t:0} s; {world.Report}");
            // A good server, a slow one, and one that hangs now and then.
            var dt = ((int)(t / 60) % 3) switch { 0 => 1.0 / 30, 1 => 0.1, _ => world.Luck.Next(200) == 0 ? 2 : 1.0 / 20 };
            world.Step(dt);
            t += dt;
        }
        world.Ends();
    }
}
