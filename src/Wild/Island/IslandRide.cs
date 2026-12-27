// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>Getting on one that trusts: there is nothing to stay on (<see cref="Bucking"/> with a row of nothing), it is theirs as soon as they sit.</summary>
internal sealed class IslandRow(IslandLife life) : IThrowRow
{
    public double SecondsIn => 0.5;
    public (double From, double Until) Counts => (0, 0);
    public double Kick => 0;
    public bool Once => false;
    public double SecondsOf(BuckThrow kind) => 0;
    public BuckMove[] Row(WildDice dice, WildNumbers.Kind kind) => [];
    public IUnderRider Under(ISaddleHost host, HorseBody horse, EntityId rider, Bucking bucking) => new IslandRider(host, horse, life);
}

/// <summary>
/// What it does with whoever gets on (<see cref="IslandLife"/>): it floats on its place and treads water, they sit a moment, and it lets them down. Their seat is the one of an animal that stands, for it lies
/// steady in the water. <see cref="WildRide"/> has the rest.
/// </summary>
internal sealed class IslandRider(ISaddleHost host, HorseBody horse, IslandLife life) : IUnderRider
{
    private double _sat;
    private bool _shows;

    public bool Rides { get; private set; }
    public double Speed => 0;
    public HorseGait Gait => HorseGait.Standing;
    public BarePose? Pose => null;
    public bool Lost => false;
    /// <summary>Off it before it is theirs, they have let go: it throws nobody.</summary>
    public bool LetGo => true;
    public bool Rested => _sat >= life.Sits;

    public void Climbs() => Afloat();

    public void Starts()
    {
        Rides = true;
        Afloat();
    }

    public void Step(double seconds, RunPart part)
    {
        if (part == RunPart.GivesUp) _sat += seconds;
        host.HoldStill(horse.Horse);
        Afloat();
    }

    public void Ends()
    {
        Rides = false;
        if (!_shows) return;
        _shows = false;
        host.FreeReins(horse.Horse);
    }

    private void Afloat()
    {
        _shows = true;
        host.Show(horse.Horse, Legs.Tread);
    }
}
