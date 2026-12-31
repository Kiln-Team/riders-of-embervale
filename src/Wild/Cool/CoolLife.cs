// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed class CoolLife : IPlayLife
{
    internal readonly DenSite[] Sites;
    internal readonly uint Basalt, Limestone;
    internal readonly HashSet<uint> Rocks, Containers;
    internal readonly int Rows, Lava;
    internal readonly double Out, Width, High, Room, Bank, Rough, Even, Region, Better, Vent, Back, Reach, Leaves, Side, Still, Steam, Flares, Settles, Low;
    internal readonly double Climb, Speed, Clear, Near, Hold, Warm, Retry, Approach, Stuck, Amber, Dim, HissEvery, TrackStep, TrackSide, Visible;
    internal readonly double Beside, Volume, Offset, Faint, Drip, InFor, Scurries;
    internal readonly string Print, Hiss, Douse, Mist, Hot, Wet, Watch, Into, Rest, Flare, Belly, Climbing, Cling, Scurry, Seat;
    public bool Eats => false;
    public bool Leaps => true;
    public double OffersWithin => Reach + Vent;

    internal CoolLife(MountPart part, MountPart mount)
    {
        var land = part["dens"];
        Out = land.Number("out");
        Width = land.Number("across");
        High = land.Number("high");
        Room = land.Number("room");
        Bank = land.Number("bank");
        Rough = land.Number("rough");
        Even = land.Number("even");
        Rows = land.Whole("rows");
        Lava = land.Whole("lava");
        Region = land.Number("region");
        Better = land.Number("older");
        Rocks = land.Numbers("rock").Select(n => (uint)n).ToHashSet();
        Limestone = (uint)land.Number("limestone");
        Basalt = (uint)land.Number("basalt");
        Sites = [.. Read("young", false), .. Read("old", true)];
        IEnumerable<DenSite> Read(string field, bool old) => land.Rows(field, 7).Select(r =>
            new DenSite(new(r[0], r[1], r[2]), r[3], r[4] == 1 || r[4] == -1 ? (int)r[4] : throw land.Wrong(field, "side must be 1 or -1"), r[5], (uint)r[6], old));

        var stone = part["stone"];
        Containers = stone.Numbers("water").Select(n => (uint)n).ToHashSet();
        Vent = stone.Number("vent");
        Back = stone.Number("back");
        Reach = stone.Number("reach");
        Leaves = stone.Number("leaves");
        Side = stone.Number("side");
        Beside = stone.Number("beside");
        Still = stone.Number("still");
        Steam = stone.Number("steam");
        Flares = stone.Number("flares");
        Settles = stone.Number("settles");
        Low = stone.Number("low");
        Amber = stone.Number("amber");
        Dim = stone.Number("dim");

        var ride = part["ride"];
        Climb = ride.Number("up");
        Speed = ride.Number("speed");
        Clear = ride.Number("clear");
        Near = ride.Number("near");
        Hold = ride.Number("hold");
        Warm = ride.Number("warm");
        Retry = ride.Number("retry");
        Approach = ride.Number("approach");
        Stuck = ride.Number("stuck");
        Seat = ride.Text("sits_pose");
        var signs = part["signs"];
        (HissEvery, TrackStep, TrackSide, Visible) = (signs.Number("interval"), signs.Number("stride"), signs.Number("side"), signs.Number("within"));
        (Volume, Offset, Faint, Drip) = (signs.Number("volume"), signs.Number("offset"), signs.Number("faint"), signs.Number("drip"));
        (Print, Hiss, Douse, Mist, Hot, Wet) = (signs.Text("print"), signs.Text("hiss"), signs.Text("douse"), signs.Text("steam"), signs.Text("vent"), signs.Text("wet"));
        var clips = part["clips"];
        Into = clips.Text("into");
        InFor = stone.Number("settle_in");
        Scurries = stone.Number("scurry");
        (Watch, Rest, Flare, Belly) = (clips.Text("watch"), clips.Text("rest"), clips.Text("flare"), clips.Text("low"));
        (Climbing, Cling, Scurry) = (clips.Text("climb"), clips.Text("cling"), clips.Text("scurry"));
        var seconds = mount["made"]["seconds"];
        foreach (var name in new[] { Watch, Into, Rest, Flare, Belly, Climbing, Cling, Scurry })
            _states[name] = seconds.Has(name) ? WildAct.Read(name, seconds).Id : HorseClips.IdOf(name == Climbing || name == Scurry ? Legs.Walk : Legs.Stand);
        if (Rows is < 2 or > 32 || Sites.Length == 0 || !(High > 0 && Width > Near && Room > 0 && Out > Rough && Bank > 0 && Even > 0))
            throw land.Wrong("rows", "needs 2 to 32 rows and room for a climb");
        if (Containers.Count == 0 || !(Leaves > Back && Back > Reach && Reach > 0 && Vent > 0 && Settles > 0 && Flares > 0 && Amber > Dim && Amber < 1))
            throw stone.Wrong("water", "needs water, room to approach and time to settle");
        if (!(Retry > 0 && Scurries > 0 && Climb > 0 && Speed > 0 && Hold > 0 && Near > 0 && Clear > 0 && Warm > 0 && Stuck > 0 && TrackStep > 0 && HissEvery > 0))
            throw ride.Wrong("speed", "the climb, heat, tracks and times must be positive");
    }

    internal Flat Home(DenSite site) => Flat.Of(site.At(Out));
    internal IEnumerable<DenSite> In(HerdSquare square) => Sites.Where(s => HerdSquare.Of(Home(s), square.Map) == square);
    /// <summary>The den a herd lives at. A saved home is where a ray met the ground: a hair beside the place in the list.</summary>
    internal DenSite? At(Flat spot) => Sites.FirstOrDefault(s => Home(s).To(spot) < 1);

    private readonly Dictionary<string, uint> _states = [];
    internal uint State(string clip) => _states[clip];

    public IWildPlay Begins(WildMind mind, Func<WildWalk> walk, IPlayHost host, uint with) => new CoolMind(mind, (ICoolHost)host, this);
}
