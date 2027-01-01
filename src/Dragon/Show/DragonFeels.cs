// SPDX-License-Identifier: MIT
using System.Collections.Concurrent;
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What <see cref="DragonFeels"/> needs of a player's own game. Tests put their own in its place.</summary>
internal interface IFeltScreen
{
    /// <summary>Where this game's own player is; null if there is none.</summary>
    WorldPosition? Here();
    /// <summary>How much of it they want to feel.</summary>
    FlightFeel Wanted { get; }
    /// <summary>Bright flashes are all right for them.</summary>
    bool Flashes => true;
    JawsSeen Jaws(EntityId body, out WorldPosition mouth, out Vector3 way);
    void Once(string look, WorldPosition at, Quaternion turn, float size);
    /// <summary>The ground burns here for so many seconds, and its light reaches so many metres (<see cref="GroundLights"/>).</summary>
    void Burns(WorldPosition at, double seconds, float metres) { }
    /// <summary>The fire at that place has been blown out: its light goes out.</summary>
    void Douses(WorldPosition at) { }
    /// <summary>One of her fight's looks, with its number0 and number7 set from its first moment; NaN: the look's own.</summary>
    /// <param name="lasts">Seconds the game has to keep it; null: as long as its file says; <see cref="UntilStops"/>: until <see cref="Stops"/>.</param>
    VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts);
    /// <summary>The same with so much of its pieces, 0 to 1.</summary>
    VfxHandle Show(string look, WorldPosition at, Quaternion turn, float size, float number0, float number7, double? lasts, float share) => Show(look, at, turn, size, number0, number7, lasts);
    /// <summary>One that lies on uneven ground: <paramref name="ground"/> is how much higher than <paramref name="at"/> it is at seven bearings (number1 to number7), as far out as this look counts it.</summary>
    VfxHandle Lies(string look, WorldPosition at, float size, float number0, IReadOnlyList<float> ground, double? lasts, float share) => Show(look, at, Quaternion.Identity, size, number0, float.NaN, lasts, share);
    /// <summary>A rock leaves here and flies by itself; what burns behind it goes with it.</summary>
    VfxHandle Throws(string look, WorldPosition from, in RockFlight flight, float size) => Show(look, from, flight.Turn, size, flight.Seconds, float.NaN, flight.Seconds + RockLasts);
    /// <summary>Seconds the game keeps a rock after it has come down: its smoke has to go.</summary>
    internal const double RockLasts = 3;
    /// <summary>One that is in the air and won't come down: nothing of it is left.</summary>
    void Gone(VfxHandle look) => CallsOff(look);
    internal const double UntilStops = double.PositiveInfinity;
    /// <summary>One that stays on a place of her body until <see cref="Stops"/>, or until she is gone.</summary>
    VfxHandle Wear(string look, EntityId body, Slot slot);
    /// <summary>Whether she is drawn with the fire in her: then nothing has to lie on her that looks like it.</summary>
    RageSeen Rage(EntityId body) => RageSeen.Never;
    /// <summary>Nobody asks for this one any more.</summary>
    void Calm(EntityId body) { }
    /// <summary>What was to be timed on a blow that doesn't come: it goes.</summary>
    void CallsOff(VfxHandle look);
    void Moves(VfxHandle look, WorldPosition at, Quaternion turn);
    void Stops(VfxHandle look);
    /// <summary>The player's view from now on: it moves to and fro by so many metres, 0 is none; and is pushed down once, if <paramref name="down"/> isn't 0. Asked at every step.</summary>
    void Shake(double now, double metres, double hertz, double down);
    /// <summary>The player's view is knocked so many metres the way <paramref name="way"/> goes in the world, once. <see cref="Shake"/> is asked for a while after it.</summary>
    void Knock(double now, Vector3 way, double metres, bool thrown);

    // ---- her storm (Storm)
    /// <summary>Where the picture is taken from; null: nobody knows.</summary>
    WorldPosition? Eye() => Here();
    /// <summary>The sky behind it is bright now. Before that a thin flame is a pale pink rag, so what burns there has another look (<see cref="Daylight.Bright"/>).</summary>
    bool Bright => true;
    /// <summary>One of the numbers of a look that is playing.</summary>
    void Turns(VfxHandle look, int number, float to) { }
    /// <summary>How bright a light is from now on: 1 is as its file says.</summary>
    void Shines(VfxHandle light, float much) { }
    /// <summary>What the wind does to this game's own player. Null: nobody works it out here, and it is what it would do to somebody who stands still.</summary>
    StormFelt? Pushed => null;
    /// <summary>A sound that comes from a body.</summary>
    void Sounds(string cue, EntityId from, double loud) { }
    /// <summary>Plays the wind; null: this game has no sounds.</summary>
    IWindPlayer? Winds => null;
    /// <summary>How loud the mod is, 0 to 1.</summary>
    double Volume => 1;

    // ---- her dive (DiveSeen)
    /// <summary>Where a place of her body is at this moment as this screen draws her, and how fast it goes, metres a second. Null: she isn't drawn here, or nobody has asked about her before.</summary>
    (WorldPosition At, Vector3 Goes)? Flying(EntityId body, Slot slot) => null;
    /// <summary>How that place of her body lies there, in the world. Null as before.</summary>
    Quaternion? Turned(EntityId body, Slot slot) => null;
    /// <summary>One that is led step by step until <see cref="Stops"/>: it begins with all its numbers, and with so much of its light.</summary>
    VfxHandle Begins(string look, WorldPosition at, Quaternion turn, float size, ReadOnlySpan<float> numbers, float shines) => VfxHandle.None;
    /// <summary>All its numbers from now on, from number0 on.</summary>
    void Tells(VfxHandle look, ReadOnlySpan<float> numbers) { }
    /// <summary>How light it is outside by this game's own clock, 0 at night to 1 at noon.</summary>
    float Day => 0;
    /// <summary>How high the ground is under that place, also where it is a little over it, as this game has it. Null: there is none near, or nobody can tell.</summary>
    double? Ground(WorldPosition at) => null;
    /// <summary>A sound that comes from a place.</summary>
    void Sounds(DragonCue cue, WorldPosition from, double loud) { }
    /// <summary>The same for one that may have to end before it is over (<see cref="Quiet"/>).</summary>
    SoundHandle Starts(DragonCue cue, WorldPosition from, double loud) => SoundHandle.None;
    /// <summary>One that goes on as long as she burns: how loud it is, and that it is over.</summary>
    SoundHandle Loops(DragonCue cue, EntityId on, double loud) => SoundHandle.None;
    void Louder(SoundHandle loop, double loud) { }
    void Quiet(SoundHandle loop) { }
}

/// <summary>Her weight on one player's screen: dust, earth and wind where she strikes, splinters where she is struck, and what of it goes through the view.</summary>
/// <param name="viewAlone">Only what goes through the view, for the camera: the game's main thread works that out by itself, and the round of this screen draws all the rest with one of its own (<see cref="DragonShows"/>).</param>
internal sealed class DragonFeels(IFeltScreen screen, bool viewAlone = false)
{
    /// <summary>Of the same moment twice within so many seconds the second isn't shown: two may say it.</summary>
    internal const double Same = 0.2;
    /// <summary>So many hits a second are shown at the most; a hail of arrows needs no more.</summary>
    internal const int HitsASecond = 14;
    /// <summary>Seconds one waits to see where her jaws are.</summary>
    private const double Waits = 0.5;
    /// <summary>A blow's moment and the word that it landed on this player belong together if they come within so many seconds of one another.</summary>
    internal const double Together = 0.5;
    /// <summary>Feet of hers that come down within so many seconds are felt once.</summary>
    private const double AsOne = 0.25;
    /// <summary>Seconds the view is still asked after a knock, until it has come back.</summary>
    private const double Knocked = 1;
    /// <summary>A gob goes so high over the straight way, of its length on the ground.</summary>
    internal const double GobArc = 0.2;
    /// <summary>And metres for each second squared it is on its way: a little more than a stone's.</summary>
    internal const double GobFalls = 1.7;
    /// <summary>Metres from her feet to her jaws at the most, level.</summary>
    private const double Neck = 14;
    /// <summary>What she spits is told at her mouth: within so many metres of where this screen draws her jaws, at her full size. What comes out of the fire on the ground is far from them. And it waits so long at the most to see them.</summary>
    internal const double AtHerJaws = 5, SeesThem = 0.1;
    /// <summary>One that begins so many metres over where it comes down is spat by nobody who hangs there: she is on her way, and would fly into what she throws ahead. It goes on with her for a moment, that many metres a second,
    /// and is shaken off under her jaws, so fast. Slower it falls through her throat and her breast (out/dragon/fight2/LOOKS.md).</summary>
    internal const double FarUnder = 25;
    internal const float GoesWithHer = 20, ShakenOff = 14;
    /// <summary>Seconds one waits to hear that her other look comes (<see cref="DragonGlow"/>), and for it to be there; then the seams are laid on her. If it still comes a little later, they go again.</summary>
    internal const double HearsOfIt = 0.8, ComesIn = 4, StillComes = 10;
    /// <summary>Where her body glows while she rages: breast, shoulders, hips and two places of her neck.</summary>
    private static readonly Slot[] s_glows = [Slot.Chest, Slot.ArmL, Slot.Block, Slot.KneeL, Slot.KneeR, Slot.Generic00, Slot.Generic03];

    /// <param name="Bends">What it is thrown farther along the way of her jaws than its course would go, in metres on its whole way: it leaves her as they point, and is on its course soon after.</param>
    private readonly record struct Gob(VfxHandle Look, WorldPosition From, WorldPosition To, double Began, double Takes, Vector3 Bends);
    private readonly List<Gob> _gobs = [];
    /// <summary>One that rages: since when her fire is seen (with her next roar, <see cref="DragonGlow.RoarsWithin"/>), and what she wears: embers and smoke alone, or seams of light too. Settled: it stays as it is.</summary>
    private sealed class Rage(double since)
    {
        internal double Since = since;
        internal VfxHandle[] Worn = [];
        internal bool Settled;
    }
    private readonly Dictionary<EntityId, Rage> _rages = [];
    private readonly Dictionary<(EntityId, DragonDoes, (int, int)), List<VfxHandle>> _signs = [];
    /// <summary>Rocks in the air, and how the ground lies where each comes down.</summary>
    private readonly Dictionary<(EntityId, DragonDoes, (int, int)), (VfxHandle Rock, Vector2 Lean, double Since)> _rocks = [];
    /// <summary>Her dives: what burns on her, the sign on the ground, the blow and its sounds go by a clock of their own.</summary>
    private readonly Dictionary<EntityId, DiveSeen> _dives = [];
    /// <summary>Her last charges, from the ground to the blow: what glows in her, the ground round her, and how it trembles.</summary>
    private readonly Dictionary<EntityId, ChargeSeen> _rises = [];
    /// <summary>Her storms: the ring, the wind and what is felt of it go by a course of their own.</summary>
    private readonly Dictionary<EntityId, Storm> _storms = [];
    /// <summary>So many seconds after it left a rock has burst long ago.</summary>
    private const double Flown = 6;
    /// <summary>Signs of meteors that don't come any more, since when, and the seconds in which their light goes out: it knows nothing of the number that calls the rest of them off.</summary>
    private readonly List<(VfxHandle Look, double Since)> _goesOut = [];
    internal const double GoesOut = 0.25;
    /// <summary>So bright is the strike of a meteor for somebody who wants no bright flashes: it is as wide as a house, and one comes every second.</summary>
    internal const float Softer = 0.5f;

    private readonly ConcurrentQueue<DragonLandedWord> _landed = new();
    private readonly Dictionary<(EntityId, DragonDoes), double> _struckMe = [];
    private readonly SpitHeard _spits = new(screen);
    private double _stepped = double.NegativeInfinity, _knockedUntil = double.NegativeInfinity;

    private readonly ConcurrentQueue<(DragonFeltWord Word, bool Ridden)> _heard = new();
    private readonly ConcurrentQueue<DragonStruckWord> _struck = new();
    private readonly Dictionary<(EntityId, DragonDoes, DragonPhase, (int, int)), double> _last = [];
    private readonly List<(double At, FeltLook Look, DragonFeltWord Word)> _due = [];
    /// <summary>The flames on the ground, as long as they burn: her wind may blow them out.</summary>
    private readonly List<(VfxHandle Look, WorldPosition At, double Until)> _fires = [];
    private readonly Queue<double> _hits = new();
    private readonly ViewShakes _shakes = new();
    private bool _moves;

    /// <summary>Any thread.</summary>
    internal void Hear(DragonFeltWord word, bool ridden = false)
    {
        if (word.Sound) _heard.Enqueue((word, ridden));
    }

    /// <summary>Any thread.</summary>
    internal void Hear(DragonStruckWord word)
    {
        if (word.Sound) _struck.Enqueue(word);
    }

    /// <summary>Any thread.</summary>
    internal void Hear(DragonLandedWord word)
    {
        if (word.Sound) _landed.Enqueue(word);
    }

    private volatile bool _left;
    /// <summary>The world is left. Any thread. In the menu no step comes: all of it ends at the first one of the next world, and what that world's server has said by then counts.</summary>
    internal void WorldLeft()
    {
        _heard.Clear();
        _struck.Clear();
        _landed.Clear();
        _left = true;
    }

    internal bool Any => _left || !_heard.IsEmpty || !_struck.IsEmpty || !_landed.IsEmpty || _due.Count > 0 || _gobs.Count > 0 || _goesOut.Count > 0 || _dives.Count > 0 || _rises.Count > 0 || _storms.Count > 0 || _shakes.Any || _moves;

    /// <summary>Metres the view trembles so far from a dragon's fire, if this player wants to feel it.</summary>
    internal double Trembles(double away) => DragonFeel.Burns.Metres * DragonFeel.Burns.Share(away) * DragonFeel.Share(screen.Wanted);

    /// <summary>It bursts out of her mouth so far away.</summary>
    internal void BurstsOut(double away, double now) => _shakes.Add(DragonFeel.BurstsOut, DragonFeel.BurstsOut.Share(away) * DragonFeel.Share(screen.Wanted), now);

    /// <summary>At every step of the world on this screen. <paramref name="trembles"/>: metres the view trembles by a fire that burns just now.</summary>
    internal void Step(double now, double trembles = 0)
    {
        if (_left)
        {
            _left = false;
            Stops();
        }
        while (_heard.TryDequeue(out var felt)) Take(felt.Word, now, felt.Ridden);
        while (_struck.TryDequeue(out var word)) Take(word, now);
        while (_landed.TryDequeue(out var word)) Take(word, now);
        // In the order they were said: a moment's looks begin as they are listed.
        for (var i = 0; i < _due.Count; i++)
            if (_due[i].At <= now && Shows(_due[i], now)) _due.RemoveAt(i--);
        foreach (var (body, rage) in _rages)
            if (!rage.Settled && now >= rage.Since) Glows(body, rage, now);
        Flies(now);
        for (var i = _goesOut.Count - 1; i >= 0; i--)
        {
            var (look, since) = _goesOut[i];
            if (now - since < GoesOut) screen.Shines(look, (float)(1 - (now - since) / GoesOut));
            else
            {
                screen.Gone(look);
                _goesOut.RemoveAt(i);
            }
        }
        foreach (var (body, dive) in _dives)
            if (!dive.Step(now)) _dives.Remove(body);
        foreach (var (body, rise) in _rises)
            if (rise.Step(now)) trembles = Math.Max(trembles, rise.Trembles(now) * DragonFeel.Share(screen.Wanted));
            else _rises.Remove(body);
        foreach (var (body, storm) in _storms)
            if (storm.Step(now)) trembles = Math.Max(trembles, storm.Trembles);
            else _storms.Remove(body);
        var (metres, hertz) = _shakes.At(now, trembles);
        var down = _shakes.Push(now);
        // Once more after the last of it: then the view is the player's own again.
        var knocked = now <= _knockedUntil;
        if (metres > 0 || down > 0 || _moves || knocked) screen.Shake(now, metres, hertz, down);
        _moves = metres > 0 || knocked;
    }

    private void Take(DragonFeltWord word, double now, bool ridden)
    {
        // The blow has come, or it won't: what its sign showed is nothing to call off any more.
        if (word.Phase != DragonPhase.Sign && _signs.Count + _due.Count > 0) Done(word, now);
        if (word.What == DragonDoes.Douses) Douses(word);
        var ends = word.What is DragonDoes.Dazed or DragonDoes.Dies or DragonDoes.Crashes or DragonDoes.Cools ||
            word is { What: DragonDoes.RedSky, Phase: DragonPhase.Over };
        if (!viewAlone && (ends || word.What is DragonDoes.Tops or DragonDoes.Bomb)) Dives(word, now, ridden);
        if (ends || word.What == DragonDoes.Charges ||
            word is { What: DragonDoes.Tops or DragonDoes.Bomb, Phase: DragonPhase.Over }) Rises(word, now);
        if (word.What == DragonDoes.Storm || word.What is DragonDoes.Dazed or DragonDoes.Dies or DragonDoes.Crashes) Storms(word, now);
        // She sinks, dies or flies off: the glow goes out of her.
        if (word.What is DragonDoes.Dazed or DragonDoes.Dies or DragonDoes.Cools) Calms(word.Body);
        if (word.What == DragonDoes.Enrages && word.Hard >= 1 && !viewAlone)
        {
            // One that burns already flares up anew at once.
            if (!_rages.TryGetValue(word.Body, out var rage)) _rages[word.Body] = new(now + DragonGlow.RoarsWithin);
            else if (now >= rage.Since)
            {
                Calms(word.Body);
                _rages[word.Body] = new(now);
            }
        }
        if (word.What == DragonDoes.Roars && _rages.TryGetValue(word.Body, out var waits)) waits.Since = Math.Min(waits.Since, now);
        if (DragonFeel.Of(word.What, word.Phase, word.Reach) is not { } felt) return;
        // Each foot throws up its own dust: two of her steps are the same moment only at the same place.
        var steps = word.What == DragonDoes.Steps;
        var key = (word.Body, word.What, word.Phase, steps ? ((int)Math.Floor(word.At.X / 2), (int)Math.Floor(word.At.Z / 2)) : Which(word));
        if (_last.TryGetValue(key, out var last) && now - last < Same) return;
        // Both her wings strike with the one weight of her body.
        var other = word.What == DragonDoes.Swipe && _last.TryGetValue(key with { Item4 = (-key.Item4.Item1, 0) }, out last) && now - last < Same;
        if (_last.Count > 64) _last.Clear();
        _last[key] = now;
        if (!viewAlone) Looks(felt, word, now);
        if (other || DragonFeel.Share(screen.Wanted) is not (> 0 and var wanted) || screen.Here() is not { } here) return;
        var (away, all) = (here.DistanceTo(word.At), wanted);
        (EntityId, DragonDoes)? of = word.What == DragonDoes.Charges ? (word.Body, word.What) : null;
        if (DragonFeel.IsBlow(word.What, word.Phase))
        {
            if (_struckMe.TryGetValue((word.Body, word.What), out var me) && now - me < Together) _struckMe.Remove((word.Body, word.What));
            else (wanted, of) = (wanted * DragonFeel.Bystander, (word.Body, word.What));
        }
        foreach (var shake in felt.Shakes)
        {
            if (shake.Front)
            {
                if (DiveSeen.FrontAt(away) is var arrives && double.IsFinite(arrives)) _shakes.Add(shake with { After = arrives }, shake.Share(away) * all, now);
                continue;
            }
            var share = shake.Share(away) * wanted * word.Hard * DragonFeel.Weight(word.Size);
            if (steps)
            {
                if (share <= 0.01 || now - _stepped < AsOne) continue;
                _stepped = now;
            }
            _shakes.Add(shake, share, now, of);
        }
    }

    private void Looks(Felt felt, DragonFeltWord word, double now)
    {
        // A gob that met somebody up in the air: it bursts there, and leaves no hole and no fire on the ground.
        var aloft = word is { What: DragonDoes.Spit, Phase: DragonPhase.Now, Seconds: <= 0 };
        if (word is { What: DragonDoes.Spit, Phase: DragonPhase.Sign }) _spits.Comes(word.At, now, word.Seconds);
        if (word is { What: DragonDoes.Spit, Phase: DragonPhase.Now }) _spits.Bursts(word.At, now, aloft);
        foreach (var look in felt.Looks)
            if (aloft && look.Look != DragonKinds.Spat || word.Hard < look.Least) continue;
            else if (look.Time != FeltLook.ToBlow || word.Seconds - look.After >= FeltLook.LeastTime) _due.Add((now + look.After, look, word));
    }

    private void Take(DragonLandedWord word, double now)
    {
        if (!viewAlone) Strikes(word);
        if (DragonFeel.Share(screen.Wanted) is not (> 0 and var wanted)) return;
        if (_struckMe.Count > 16) _struckMe.Clear();
        _struckMe[(word.Body, word.What)] = now;
        // Its moment came first and was felt as by one who stands by: all of it now.
        _shakes.Raise((word.Body, word.What), now - Together, 1 / DragonFeel.Bystander);
        screen.Knock(now, word.Way, DragonFeel.Knocks(word.Share, word.Thrown) * wanted, word.Thrown);
        _knockedUntil = now + Knocked;
    }

    /// <summary>It is this player whom she has struck: her wing or her tail with a slap; and the wind of her gust runs out over the ground at their feet, for it strikes a quarter of a second before her wings do.</summary>
    private void Strikes(DragonLandedWord word)
    {
        if (screen.Here() is not { } here) return;
        if (word.What is DragonDoes.Swipe or DragonDoes.Lash or DragonDoes.Tail) screen.Sounds(DragonKinds.Slaps, here, 1);
        if (word.What != DragonDoes.Gust || screen.Ground(here) is not { } ground || Math.Abs(here.Y - ground) > AtTheirFeet) return;
        var feet = here with { Y = ground };
        screen.Once(DragonKinds.Dust, feet, Quaternion.Identity, 0.55f);
        if (word.Way with { Y = 0 } is var way && way.LengthSquared() > 0.01f)
            screen.Once(DragonKinds.Sweep, feet, DragonBreaths.Up(Vector3.Normalize(Vector3.Normalize(way) + new Vector3(0, 0.45f, 0))), 0.5f);
    }
    /// <summary>Metres from the ground to a player's head: whoever is higher up has no earth under their feet.</summary>
    private const double AtTheirFeet = 2.6;

    private void Take(DragonStruckWord word, double now)
    {
        while (_hits.Count > 0 && now - _hits.Peek() > 1) _hits.Dequeue();
        if (_hits.Count >= HitsASecond) return;
        _hits.Enqueue(now);
        screen.Once(word.Counts ? DragonKinds.Hit : DragonKinds.Glances, word.At, DragonBreaths.Up(word.Away), word.Size);
    }

    /// <returns>False: later.</returns>
    private bool Shows(in (double At, FeltLook Look, DragonFeltWord Word) due, double now)
    {
        var (look, word) = (due.Look, due.Word);
        if (look.Real)
        {
            // She has to be asked about once before this game knows where her jaws are; it bursts no later for that.
            if (look.From == FeltFrom.Flies && now - due.At < SeesThem && screen.Jaws(word.Body, out _, out _) == JawsSeen.NotYet) return false;
            if (look.From == FeltFrom.Flies) word = word with { Seconds = word.Seconds - (float)(now - due.At) };
            Fights(look, word, now);
            return true;
        }
        // Half as hard is not half as large: what is seen of a small blow still is one.
        var size = (float)(look.Size * (0.4 + 0.6 * word.Hard)) * (look.From == FeltFrom.Jaws ? word.Size : DragonFeel.Weight(word.Size));
        switch (look.From)
        {
            case FeltFrom.Jaws:
                var seen = screen.Jaws(word.Body, out var mouth, out var way);
                if (seen == JawsSeen.NotYet) return now - due.At > Waits;
                if (seen == JawsSeen.Drawn) screen.Once(look.Look, mouth, DragonBreaths.Up(way), size);
                return true;
            case FeltFrom.Way when word.Way.LengthSquared() > 0.01f:
                // A little up: what lies on the ground flies in a low arc.
                screen.Once(look.Look, word.At, DragonBreaths.Up(Vector3.Normalize(Vector3.Normalize(word.Way) + new Vector3(0, 0.45f, 0))), size);
                return true;
            case FeltFrom.Side when word.Way.X * word.Way.X + word.Way.Z * word.Way.Z > 0.01f:
                var ahead = Vector3.Normalize(word.Way with { Y = 0 });
                screen.Once(look.Look, word.At with { X = word.At.X + ahead.Z * DragonFeel.WingLies * word.Size, Z = word.At.Z - ahead.X * DragonFeel.WingLies * word.Size }, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(ahead.X, ahead.Z)), size);
                return true;
            default:
                screen.Once(look.Look, word.At, Quaternion.Identity, size);
                return true;
        }
    }

    /// <summary>One of her fight's looks: where it stands, how it is turned and what its numbers are.</summary>
    private void Fights(in FeltLook look, DragonFeltWord word, double now)
    {
        if (look.Raging && !_rages.ContainsKey(word.Body)) return;
        var hers = word.Size / DragonNumbers.MadeAt;
        var size = (float)(look.Size * (look.Alone ? 1 : hers));
        // On water nothing burns on.
        if (look.Time == FeltLook.Goes && word.Seconds <= 0) return;
        switch (look.From)
        {
            case FeltFrom.Flies:
                Throws(word, size, now);
                return;
            case FeltFrom.Rock:
                if (word.Far <= 0 || word.Seconds <= 0) return;
                var (large, meteor) = (RockFlight.Large(word.Hard), word.What == DragonDoes.Meteor);
                WorldPosition start = new(word.At.X - word.Way.X * word.Far, word.At.Y - word.Way.Y * word.Far, word.At.Z - word.Way.Z * word.Far);
                foreach (var (old, one) in _rocks)
                    if (now - one.Since > Flown) _rocks.Remove(old);
                _rocks[(word.Body, word.What, Which(word))] = (screen.Throws(large ? look.Look : DragonKinds.RockSmall, start,
                    meteor ? RockFlight.Straight(word.Way * word.Far, word.Seconds) : RockFlight.To(word.Way * word.Far, word.Seconds, large), size), word.Lean, now);
                return;
        }
        if (word.What == DragonDoes.Rock) size *= RockFlight.Size(word.Hard);
        var (at, turn, round) = look.From switch
        {
            FeltFrom.Hers => Hers(look, word),
            FeltFrom.Way => (word.At, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(word.Way.X, word.Way.Z)), float.NaN),
            FeltFrom.Slope => (word.At, Slope(word), float.NaN),
            _ => (word.At with { X = word.At.X + look.Off.X * hers, Y = word.At.Y + look.Off.Y * hers, Z = word.At.Z + look.Off.Z * hers }, Quaternion.Identity, float.NaN),
        };
        var time = look.Time switch { FeltLook.ToBlow => word.Seconds - look.After, FeltLook.Goes => word.Seconds, var own => own };
        // In her rage the ground cracks under every foot.
        var name = look.Look == DragonKinds.Steps && _rages.ContainsKey(word.Body) ? DragonKinds.StepsRage : look.Look;
        if (name == DragonKinds.Burns && time < DragonFeel.ShortFire) (name, size) = (DragonKinds.RockBurns, size * (float)DragonFeel.AsLarge);
        var (share, lasts) = (look.Share * (word.Less ? look.Less : 1), DragonFeel.Lasts(name, time));
        var shown = name is DragonKinds.Burns or DragonKinds.RockBurns && word is { What: DragonDoes.Erupts, Ground.Count: > 0 } ? screen.Lies(name, at, size, (float)time, word.Ground, lasts, share)
            : share < 1 ? screen.Show(name, at, turn, size, (float)time, round, lasts, share) : screen.Show(name, at, turn, size, (float)time, round, lasts);
        if (name == DragonKinds.MeteorStrikes && !screen.Flashes) screen.Shines(shown, Softer);
        if (name is DragonKinds.Burns or DragonKinds.RockBurns)
        {
            var burns = DragonFeel.BurnsFor(name, time) + 0.3;
            screen.Burns(at, burns, (name == DragonKinds.Burns ? 9 : 8) * size);
            _fires.RemoveAll(f => f.Until <= now);
            if (!shown.IsNone) _fires.Add((shown, at, now + Math.Max(burns, lasts ?? 0)));
        }
        if (word.Phase != DragonPhase.Sign) return;
        var of = (word.Body, word.What, Which(word));
        if (!_signs.TryGetValue(of, out var all))
        {
            if (_signs.Count > 48) _signs.Clear();
            _signs[of] = all = [];
        }
        all.Add(shown);
    }

    /// <summary>
    /// Of some things she does there are several at once: rocks and gobs on their way, the pieces of her trench, the cracks before it, both wings. A rock, a gob, a crack and a piece of the trench is known by its place, to a quarter of a metre;
    /// a wing by its side, since she turns while it swings. Of everything else she does one thing at a time.
    /// </summary>
    private static (int, int) Which(DragonFeltWord word) => word.What switch
    {
        DragonDoes.Rock or DragonDoes.Meteor or DragonDoes.Spit or DragonDoes.Erupts or DragonDoes.Cracks => ((int)Math.Round(word.At.X * 4), (int)Math.Round(word.At.Z * 4)),
        DragonDoes.Swipe => (GoesRight(word) ? 1 : -1, 0),
        _ => default,
    };

    private static bool GoesRight(DragonFeltWord word) => Vector3.Dot(word.Way, new Vector3(MathF.Cos(word.Nose), 0, -MathF.Sin(word.Nose))) > 0;

    /// <summary>The slope's up. It is told with the sign, and it still counts for the burst: by then there is a hole.</summary>
    private Quaternion Slope(DragonFeltWord word)
    {
        var lean = word.Phase == DragonPhase.Sign ? word.Lean : _rocks.GetValueOrDefault((word.Body, word.What, Which(word))).Lean;
        return lean == default ? Quaternion.Identity : DragonBreaths.Up(Vector3.Normalize(new(-lean.X, 1, -lean.Y)));
    }

    /// <summary>Her storm is announced, begins, or is over: at its end, or because she is struck down in the middle of it.</summary>
    private void Storms(DragonFeltWord word, double now)
    {
        var there = _storms.TryGetValue(word.Body, out var storm);
        if (word.What != DragonDoes.Storm || word.Phase == DragonPhase.Over) storm?.Ends(now);
        else if (there && word.Phase == DragonPhase.Now && storm!.Waits) storm.Begins(word, now);
        else if (!there || !storm!.Runs(now))
        {
            storm?.Stops();
            _storms[word.Body] = new(screen, word, now);
        }
    }

    /// <summary>Her wind blows out the fires on the ground so far round that place: the flames, those that were still to come, and their light.</summary>
    private void Douses(DragonFeltWord word)
    {
        bool Within(WorldPosition at) => (at.X - word.At.X) * (at.X - word.At.X) + (at.Z - word.At.Z) * (at.Z - word.At.Z) <= word.Reach * word.Reach;
        foreach (var (look, at, _) in _fires)
        {
            if (!Within(at)) continue;
            screen.Stops(look);
            screen.Douses(at);
        }
        _fires.RemoveAll(f => Within(f.At));
        _due.RemoveAll(due => due.Look.Look is DragonKinds.Burns or DragonKinds.RockBurns && Within(due.Word.At));
    }

    /// <summary>She charges herself up, springs, or it is called off. The dive itself is told by words of its own.</summary>
    private void Rises(DragonFeltWord word, double now)
    {
        _rises.TryGetValue(word.Body, out var rise);
        if (word.What != DragonDoes.Charges || word.Phase == DragonPhase.Over)
        {
            if (rise is null) return;
            rise.CallsOff();
            // The crater and the jolt wait for her feet to leave the ground. She may never get that far.
            _due.RemoveAll(d => d.Word.What == DragonDoes.Charges && d.Word.Body == word.Body);
            _shakes.Clear((word.Body, DragonDoes.Charges));
        }
        else if (rise is { Over: false }) rise.Hears(word, now);
        else if (word.Seconds > 0) _rises[word.Body] = new(screen, word, now);
    }

    /// <summary>She is at the top of her dive, strikes, or doesn't come after all.</summary>
    private void Dives(DragonFeltWord word, double now, bool ridden)
    {
        _dives.TryGetValue(word.Body, out var dive);
        if (word.What is not (DragonDoes.Tops or DragonDoes.Bomb) || word.Phase == DragonPhase.Over)
        {
            dive?.CallsOff();
            if (ridden && dive is { Struck: false }) _dives.Remove(word.Body);
        }
        else if (dive is { Struck: false }) dive.Hears(word, now);
        // What is still in the air of the last blow comes down by itself; and one blow said twice is one.
        else if (dive is null || word.What == DragonDoes.Tops || word.Phase == DragonPhase.Sign) _dives[word.Body] = new(screen, word, now);
    }

    /// <summary>A look in her own frame: the side the blow is on, and where her tail is in it. Degrees are from her nose, to her right.</summary>
    private static (WorldPosition At, Quaternion Turn, float Round) Hers(in FeltLook look, DragonFeltWord word)
    {
        var goesRight = GoesRight(word);
        // A wing's way says its side. The tail is drawn to the side it doesn't go to.
        var side = look.Round switch { FeltRound.LeftWing => -1, FeltRound.RightWing => 1, FeltRound.None or FeltRound.Wing => goesRight ? 1 : -1, _ => goesRight ? -1 : 1 };
        var (degrees, round) = look.Round switch
        {
            // Its number7, the way round: 1 is against the clock seen from above (her left wing from nose to tail; the tail from her left hip behind her to her right).
            FeltRound.Wing => (0, side > 0 ? 0f : 1),
            FeltRound.LeftWing or FeltRound.RightWing => ((float)look.Faces * side, side > 0 ? 0f : 1),
            FeltRound.Drawn => (180, side > 0 ? 1f : 0),
            FeltRound.Lashes => (100 * side, goesRight ? 1f : 0),
            // Where her tail ends: a lash is 165 degrees long. On a fallen tail there is no way round.
            FeltRound.Lies => (265 * side, float.NaN),
            FeltRound.Home => (265 * side, side > 0 ? 1f : 0),
            _ => (0, float.NaN),
        };
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, word.Nose + degrees * MathF.PI / 180);
        var off = Vector3.Transform(look.Off with { X = look.Off.X * side }, turn) * (word.Size / DragonNumbers.MadeAt) + word.Feet;
        return (new(word.At.X + off.X, word.At.Y + off.Y, word.At.Z + off.Z), turn, round);
    }

    /// <summary>The gob leaves her mouth, or the fire on the ground. Out of her mouth it comes where this screen draws her jaws, and the way they point.</summary>
    private void Throws(DragonFeltWord word, float size, double now)
    {
        if (word.Far <= 0 || word.Seconds <= 0 || word.Way.LengthSquared() < 0.01f) return;
        WorldPosition from = new(word.At.X - word.Way.X * word.Far, word.At.Y - word.Way.Y * word.Far, word.At.Z - word.Way.Z * word.Far);
        var bends = Vector3.Zero;
        var flies = from.Y - word.At.Y > FarUnder;
        var jaws = screen.Jaws(word.Body, out var mouth, out var way);
        if (jaws == JawsSeen.Drawn && (flies || mouth.DistanceTo(from) <= AtHerJaws * word.Size / DragonNumbers.MadeAt))
        {
            from = mouth;
            var goes = new Vector3((float)(word.At.X - from.X), (float)(word.At.Y - from.Y + 4 * Over(from, word.At, word.Seconds)), (float)(word.At.Z - from.Z));
            bends = (flies ? (way * GoesWithHer + Under(way) * ShakenOff) * word.Seconds : way * goes.Length()) - goes;
            screen.Once(DragonKinds.GobLeaves, from, DragonBreaths.Up(way), size);
        }
        // She isn't drawn, and it comes from where she is: it leaves her there all the same.
        else if (jaws != JawsSeen.Drawn && (flies || word.Feet != default && Math.Sqrt(Math.Pow(word.At.X + word.Feet.X - from.X, 2) + Math.Pow(word.At.Z + word.Feet.Z - from.Z, 2)) < Neck * size))
            screen.Once(DragonKinds.GobLeaves, from, DragonBreaths.Up(Vector3.Normalize(word.Way)), size);
        // It bursts out of the ground: never a ball that is suddenly there.
        else screen.Once(DragonKinds.GobErupts, from, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(word.Way.X, word.Way.Z)), size);
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)Math.Atan2(word.At.X - from.X, word.At.Z - from.Z));
        _gobs.Add(new(screen.Show(DragonKinds.Gob, from, turn, size, float.NaN, float.NaN, IFeltScreen.UntilStops), from, word.At, now, word.Seconds, bends));
    }

    /// <summary>Down, square to the way her jaws point.</summary>
    private static Vector3 Under(Vector3 way) => way * way.Y - Vector3.UnitY is var down && down.Length() > 0.01f ? Vector3.Normalize(down) : Vector3.Zero;

    /// <summary>Metres it goes over the straight way at the middle of it. One that is long on its way was spat up high.</summary>
    private static double Over(WorldPosition from, WorldPosition to, double takes) => Math.Max(GobArc * Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Z - from.Z) * (to.Z - from.Z)), GobFalls * takes * takes);

    /// <summary>What she has spat flies, in exactly the time the server gives it.</summary>
    private void Flies(double now)
    {
        for (var i = _gobs.Count - 1; i >= 0; i--)
        {
            var (look, from, to, began, takes, bends) = _gobs[i];
            var done = (now - began) / takes;
            if (done >= 1)
            {
                screen.Stops(look);
                _gobs.RemoveAt(i);
                continue;
            }
            var (x, z) = (to.X - from.X, to.Z - from.Z);
            // It comes down where and when it would have, and as steeply.
            var (over, still) = (4 * Over(from, to, takes) * done * (1 - done), done * (1 - done) * (1 - done));
            screen.Moves(look, new(from.X + x * done + bends.X * still, from.Y + (to.Y - from.Y) * done + over + bends.Y * still, from.Z + z * done + bends.Z * still), Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)Math.Atan2(x, z)));
        }
    }

    private void Done(DragonFeltWord word, double now)
    {
        var of = (word.Body, word.What, Which(word));
        var waited = _signs.Remove(of, out var shown);
        if (!DragonFeel.BreaksOff(word.What, word.Phase)) return;
        _due.RemoveAll(due => due.Word.Phase == DragonPhase.Sign && (due.Word.Body, due.Word.What, Which(due.Word)) == of);
        foreach (var look in shown ?? [])
        {
            screen.CallsOff(look);
            if (word.What == DragonDoes.Meteor) _goesOut.Add((look, now));
        }
        // One that has burst flies on into the ground by itself.
        if (waited && _rocks.Remove(of, out var rock)) screen.Gone(rock.Rock);
    }

    /// <summary>Her fire glows out of her where this game draws it so, and then only embers and smoke rise from her; everywhere else seams of light lie on her.</summary>
    private void Glows(EntityId body, Rage rage, double now)
    {
        var (seen, waits) = (screen.Rage(body), now - rage.Since);
        if (seen == RageSeen.There) Wears(DragonKinds.RagesWithin);
        else if (rage.Worn.Length == 0 && (seen == RageSeen.Never || waits > (seen == RageSeen.Comes ? ComesIn : HearsOfIt))) Wears(DragonKinds.Rages);
        rage.Settled = seen is RageSeen.There or RageSeen.Never || waits > StillComes;

        void Wears(string look)
        {
            foreach (var old in rage.Worn) screen.Stops(old);
            rage.Worn = [.. s_glows.Select(at => screen.Wear(look, body, at))];
        }
    }

    private void Calms(EntityId body)
    {
        if (!_rages.Remove(body, out var rage)) return;
        foreach (var glow in rage.Worn) screen.Stops(glow);
        screen.Calm(body);
    }

    /// <summary>The mod goes.</summary>
    internal void End()
    {
        _heard.Clear();
        _struck.Clear();
        _landed.Clear();
        Stops();
    }

    private void Stops()
    {
        _struckMe.Clear();
        _due.Clear();
        _fires.Clear();
        _signs.Clear();
        foreach (var gob in _gobs) screen.Stops(gob.Look);
        _gobs.Clear();
        foreach (var (look, _) in _goesOut) screen.Gone(look);
        _goesOut.Clear();
        _rocks.Clear();
        foreach (var dive in _dives.Values) dive.Stops();
        _dives.Clear();
        foreach (var rise in _rises.Values) rise.CallsOff();
        _rises.Clear();
        foreach (var storm in _storms.Values) storm.Stops();
        _storms.Clear();
        foreach (var body in _rages.Keys.ToArray()) Calms(body);
        _shakes.Clear();
        if (_moves) screen.Shake(double.MaxValue, 0, 0, 0);
        _moves = false;
        _knockedUntil = double.NegativeInfinity;
    }
}
