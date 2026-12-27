// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>
/// <c>parts.swims.tar</c>: a ground of the game's that whoever stands on it sinks into, and that is water to this animal: it swims there as in a lake, lies as deep in it, and its home may be there.
/// The game's water questions don't know it, so it is known by what one digs out of it.
/// </summary>
internal sealed class TarBath
{
    /// <summary>The item one digs out of it.</summary>
    internal uint Item { get; }
    /// <summary>Metres a second it goes down in it, and comes up again where the ground carries it.</summary>
    internal double Sinks { get; }
    internal double Rises { get; }
    /// <summary>Metres deeper it lies there with only its eyes out (a move with <c>held</c>).</summary>
    internal double Low { get; }
    /// <summary>Metres deeper it goes to be gone altogether: a wild one that leaves.</summary>
    internal double Under { get; }
    /// <summary>Metres from the edge it has its home, out in it.</summary>
    internal double Home { get; }
    /// <summary>The game's effects on whoever stands in it, which this animal never gets, and its rider not as long as they sit on it.</summary>
    internal IReadOnlyList<uint> Effects { get; }
    /// <summary>What it is to everybody else.</summary>
    internal TarHold Holds { get; }

    /// <summary>What the game's tar is to whom it isn't water: the file of the one that is at home in it says how to know it. Null: there is none among the mounts.</summary>
    internal static TarBath? Known => Mounts.All.Select(mount => mount.Reins.Swimmer?.Tar).FirstOrDefault(tar => tar is not null);

    internal TarBath(MountPart part)
    {
        (Item, Low, Under, Home) = ((uint)part.Number("item"), part.Number("low"), part.Number("under"), part.Number("home"));
        (Sinks, Rises) = part.Two("goes");
        if (Sinks <= 0 || Rises <= 0) throw part.Wrong("goes", "has to be two speeds, down and up again");
        if (Low < 0 || Under < Low) throw part.Wrong("under", "has to be more than low, and low 0 or more");
        if (Home <= 0) throw part.Wrong("home", "has to be out in it");
        Effects = [.. part.Numbers("effects").Select(effect => (uint)effect)];
        Holds = new(part["holds"]);
    }
}

/// <summary><c>parts.swims.tar.holds</c>: whoever isn't at home in tar sinks in it, slowly and all the way, and drowns there as a player on foot does. The numbers are theirs, measured on a server.</summary>
internal sealed class TarHold
{
    /// <summary>Seconds from its first step out there until its mouth is under (<see cref="Reins.BreathesAt"/>).</summary>
    internal double Under { get; }
    /// <summary>From then on it loses this share of its health, each time after so many seconds.</summary>
    internal double Takes { get; }
    internal double Every { get; }
    /// <summary>With firm ground so many metres from it on any side it is shallow: it goes no deeper than this share of the way to its mouth, and comes up as far where it was deeper.</summary>
    internal double Bank { get; }
    internal double Wades { get; }
    /// <summary>With firm ground so close it is only so many metres deep, for whoever is at home in it too. The game leaves a body as much of its step as it isn't deep, and never less than ten
    /// centimetres: at wading depth the smallest bank was a wall (tar-14).</summary>
    internal double Edge { get; }
    internal double Steps { get; }
    /// <summary>Metres a second it comes up on firm ground.</summary>
    internal double Rises { get; }
    /// <summary>Metres deep it neither jumps nor strikes any more; and the share of the way to its mouth from which on one with wings is caught too.</summary>
    internal double Jumps { get; }
    internal double Flies { get; }
    /// <summary>Metres a player's feet are under when the game has them choke.</summary>
    internal double Chokes { get; }

    internal TarHold(MountPart part)
    {
        (Under, Takes, Every, Bank, Wades) = (part.Number("under"), part.Number("takes"), part.Number("every"), part.Number("bank"), part.Number("wades"));
        (Edge, Steps) = (part.Number("edge"), part.Number("steps"));
        (Rises, Jumps, Flies, Chokes) = (part.Number("rises"), part.Number("jumps"), part.Number("flies"), part.Number("chokes"));
        if (Under <= 0 || Every <= 0 || Rises <= 0) throw part.Wrong("under", "has to take a while, as every and rises");
        if (Wades is <= 0 or >= 1) throw part.Wrong("wades", "has to be a share of the way to its mouth");
        if (Edge <= 0 || Edge > Bank) throw part.Wrong("edge", "has to be no further than bank");
        if (Steps <= 0) throw part.Wrong("steps", "has to be some centimeters at least: at 0 it would be out of it");
    }
}

/// <summary>Where there is firm ground round one that stands in tar, further off (<see cref="TarHold.Bank"/>) and close by (<see cref="TarHold.Edge"/>): all round it in four steps, a fifth of a second,
/// and not at all while it stays where it looked.</summary>
internal sealed class TarBanks(TarHold hold)
{
    private const int Ways = 8, Each = 4;
    /// <summary>Metres it has to have gone before it looks again.</summary>
    private const double Still = 0.2;
    /// <summary>Ground that is further than this over or under the top of the tar is no bank.</summary>
    private const double Climbs = 1.6;
    /// <summary>Steps in a row without an answer after which there is no bank where nobody can say.</summary>
    private const int Patience = 30;
    private readonly bool[] _bank = new bool[Ways], _edge = new bool[Ways];
    private int _look, _silent;
    private WorldPosition? _from;

    internal bool Bank => Edge || Array.IndexOf(_bank, true) >= 0;
    internal bool Edge => Array.IndexOf(_edge, true) >= 0;

    /// <summary>It has just come in, and so from firm ground.</summary>
    internal void Begins()
    {
        Array.Fill(_bank, true);
        Array.Fill(_edge, true);
        (_look, _from) = (0, null);
    }

    /// <param name="feet">Where it is.</param>
    /// <param name="top">How high the top of the tar is there.</param>
    internal void Looks(ISaddleHost host, WorldPosition feet, double top)
    {
        if (_look == 0)
        {
            if (_from is { } was && Math.Abs(feet.X - was.X) < Still && Math.Abs(feet.Z - was.Z) < Still) return;
            _from = feet;
        }
        for (var i = 0; i < Each; i++)
        {
            var (way, close) = (_look / 2, _look % 2 == 1);
            var (sin, cos) = Math.SinCos(way * Math.Tau / Ways);
            var far = close ? hold.Edge : hold.Bank;
            // Ground that is still loading is not "no bank": one that stood still at the very edge was never asked about again, and it sank there.
            var (found, ground) = host.Awaits(new(feet.X + sin * far, top + Climbs, feet.Z + cos * far), 2 * Climbs);
            if (found == Probe.Later && ++_silent < Patience)
            {
                // Nothing seen yet from here: it asks again, also when it stands.
                if (_look == 0) _from = null;
                return;
            }
            if (found != Probe.Later) _silent = 0;
            (close ? _edge : _bank)[way] = found == Probe.Yes && Math.Abs(ground.Y - top) <= Climbs && !host.InTar(ground);
            _look = (_look + 1) % (2 * Ways);
        }
    }
}

/// <summary>How deep one lies in tar, by numbers alone: down to where it floats, and up again a moment after the ground carries it.</summary>
/// <param name="floats">How deep it lies in water (<c>water.floats</c>).</param>
internal sealed class TarDepth(TarBath bath, double floats)
{
    /// <summary>Over a stone or at a ragged edge the ground is this and that by turns: so long it still swims.</summary>
    internal const double Leaves = 0.25;
    /// <summary>So many seconds more its effects spare who was on its back: nobody is thrown off into the worst of it. After that it is to them what it is to everybody.</summary>
    internal const double Spares = 2;
    /// <summary>No step brings anybody up by more metres than this: the game looks for the ground from a tenth of a metre over the depth it was told, and whoever comes up faster falls through the world.</summary>
    internal const double MostUp = 0.08;
    private TarBanks _banks = new(bath.Holds);
    private double _off = Leaves;
    private bool _anew;

    /// <summary>Metres its feet are below the top of it.</summary>
    internal double Depth { get; private set; }
    internal bool Bathes => _off < Leaves;

    /// <summary>Somebody else sees to it for a while, a ride: how it lay here before that counts for nothing once this one does again.</summary>
    internal void LetsGo() => _anew = true;

    /// <summary>It is about to go in, and lies so deep there already: the game sinks whoever stands in it.</summary>
    internal void Takes(double already) => Depth = Math.Max(Depth, already);

    /// <summary>One step of a body in the world. True while it bathes.</summary>
    /// <param name="rests">It goes nowhere: no bank has it come up.</param>
    internal bool Keeps(ISaddleHost host, EntityId body, double seconds, double deeper = 0, bool rests = false)
    {
        var stands = host.OnTar(body, bath);
        if (_anew)
        {
            // The ride ended on the bank, and this one still remembered it afloat: it sank into the firm ground there.
            (_anew, Depth, _banks) = (false, host.SunkBy(body), new(bath.Holds));
            _off = stands && Depth > 0 ? 0 : Leaves;
        }
        // Somebody else has seen to it meanwhile, a ride that ended from one step to the next, and had it lower than this one remembers: from there on, or it would be lifted all at once (many-1: its rider left the server
        // in the middle of the roll, and the crocodile fell through the world).
        if ((stands || Bathes) && host.SunkBy(body) is var already && (!Bathes || already > Depth + MostUp)) Takes(already);
        if (stands && !Bathes) _banks.Begins();
        if (stands && host.TransformOf(body) is { } at) _banks.Looks(host, at.Position, at.Position.Y + Depth);
        if (Step(seconds, stands, deeper, !rests && _banks.Edge)) host.LiesIn(body, Depth);
        return Bathes;
    }

    /// <summary>One step. True: its depth is ours to say in it.</summary>
    /// <param name="stands">It has tar under its feet.</param>
    /// <param name="deeper">Metres it wants to be deeper than afloat (<see cref="TarBath.Low"/>, <see cref="TarBath.Under"/>).</param>
    /// <param name="ashore">Firm ground is close by: it comes up, so that it can step onto it.</param>
    internal bool Step(double seconds, bool stands, double deeper = 0, bool ashore = false)
    {
        _off = stands ? 0 : Math.Min(Leaves, _off + seconds);
        var (was, to) = (Depth, !Bathes ? 0 : ashore ? Math.Min(bath.Holds.Steps, floats) : floats + deeper);
        Depth = Depth < to ? Math.Min(to, Depth + bath.Sinks * seconds) : Math.Max(to, Depth - Math.Min(MostUp, bath.Rises * seconds));
        return Depth > 0 || was > 0;
    }
}

/// <summary>
/// One of the shares a body goes by (its pace, its turning; 1 is all of it), as long as tar is water to it. What the game takes off it there it takes off by adding, and gives back the same way when it
/// is over: so as much is put on top as is missing, and taken away again as it comes back. Nothing is left of it a step after the last effect has ended.
/// </summary>
internal struct TarLift
{
    /// <summary>As much as is on top of it now.</summary>
    internal double Put { get; private set; }

    /// <summary>One step. What it has to be from now on; null: it is right as it is.</summary>
    /// <param name="has">What it is now.</param>
    /// <param name="bathes">It has tar under its feet.</param>
    internal double? Step(double has, bool bathes)
    {
        if (!bathes && Put == 0 || !double.IsFinite(has)) return null;
        var put = Math.Clamp(Put + 1 - has, 0, 2);
        if (Math.Abs(put - Put) < 1e-3) return null;
        var (to, left) = (has + put - Put, put < 1e-3 ? 0 : put);
        Put = left;
        return to;
    }

    /// <summary>Nobody sees to it any more: what it has without us; null: that is what it has.</summary>
    internal double? Ends(double has) => Put == 0 ? null : has - Put;
}

/// <summary>One of the stable that is at home in tar, as long as its body is there: the tar's effects never come to it, and with nobody on it it lies there as deep as under a rider
/// (<see cref="Ride"/> sees to it then).</summary>
internal sealed class TarHome(ISaddleHost host, HorseBody horse, TarBath bath)
{
    /// <summary>A body that has just come can't be spared yet: seconds until it is asked for again.</summary>
    private const double AsksAgain = 0.5;
    private TarDepth? _tar;
    private IDisposable? _clean;
    private double _asksIn;

    /// <summary>It has tar under it.</summary>
    internal bool Out => host.OnTar(horse.Horse, bath);

    internal void Step(double seconds, bool alone)
    {
        if (_clean is null && (_asksIn -= seconds) <= 0) (_asksIn, _clean) = (AsksAgain, host.SwimsInTar(horse.Horse, bath));
        // Whoever gets on takes over from the depth it has, and it from them.
        if (alone) (_tar ??= new(bath, horse.Mount.Reins.FloatsFrom)).Keeps(host, horse.Horse, seconds);
        else _tar = null;
    }

    internal void Ends()
    {
        if (_clean is { } clean) SaddleCoordinator.Quietly(clean.Dispose);
        _clean = null;
    }
}
