// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

internal sealed partial class Ride
{
    private bool _strikeKeyUp;

    partial void AskStrike(SaddleTick tick, PlayerInputSample sample, EntityTransform body)
    {
        if (_flight is not { } flight || _blows is not { } blows) return;
        var how = Horse.Mount.Strikes!;
        var move = how.Move;
        // One key, two independent waits. The rider sees only the one they can use here.
        if (_strikeKeyUp != flight.Up)
        {
            _strikeKeyUp = flight.Up;
            var ground = Horse.Mount.KeyMoves.FirstOrDefault(one => one.Slot == move.Slot);
            var left = ground is null ? 0 : blows.Waits.Left(ground);
            var air = blows.Waits.Left(move);
            if (air > 0 || left > 0) host.TellWait(Rider, move.Slot, flight.Up ? air : left);
        }
        flight.HoldsStrike = _holds == move.Slot;
        if (_asked != move.Slot || _downAfter || !host.Rules.DivingStrike || !blows.Ready(move) || Breath < move.Stamina ||
            !flight.Fold(how, blows, Moment, body.Position, sample)) return;
        // The press is the first word of a held key. The next one is on its way.
        HoldsMove(move.Slot);
        blows.Waits.Starts(move);
        Spends(move);
        host.TellWait(Rider, move.Slot, move.Blow.Cooldown);
    }
}
