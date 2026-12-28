// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

// Where the taming of one with wings is for the music (TuneSays). It only looks on: nothing of the taming depends on it.
internal sealed partial class WildHerds
{
    /// <param name="within">Metres from it within which somebody hears that it begins to trust them.</param>
    /// <returns>Null: this player tames none now.</returns>
    internal TuneNow? Tune(EntityId player, double within)
    {
        if (RiddenBy(player) is { Ride: { } ride } ridden)
            return ridden.Life.Soars is null || ride.Run is not SkyRide sky || sky.WasTheirs ? null
                : ride.End == WildRideEnd.Won ? new(TuneStage.SkyWon)
                : ride.Bucking.Phase == BuckPhase.Fell ? new(TuneStage.SkyLost)
                : ride.Bucks && sky.Up ? new(TuneStage.SkyRide, Mood: new(Right: ride.Bucking.Rights))
                : new(TuneStage.SkyCall);
        if (Visitor(player) is not { Up: true } there) return null;
        foreach (var herd in _all)
            foreach (var horse in herd.Horses)
                if (horse is { Life.Soars: not null, Aloft: false, Taken: false, Kept: null, Ride: null, Body.IsNone: false, WonBy: 0 } && horse.Mind.Mood != WildMood.Running && horse.Bond.Friend == there.Id && horse.Bond.Trust > 0
                    && Flat.Of(there.At).To(Flat.Of(horse.At)) <= within) return new(TuneStage.SkyCall);
        return null;
    }
}
