// SPDX-License-Identifier: MIT
namespace WarHorse;

// Where the fight is for the music (TuneSays). It only looks on: nothing she does depends on it.
internal sealed partial class HuntMind
{
    private TuneStage _tune;

    /// <summary>One deadline for the whole course, including the delay of her body as she begins it.</summary>
    private double _strikesAt;

    /// <param name="scene">Seconds since the scene began in which somebody finishes her; null: it hasn't.</param>
    internal TuneNow Tune(double? scene)
    {
        var charges = Stage == HuntStage.Up && _up == HuntUp.Charges && _charged >= 0;
        double? blow = Stage == HuntStage.Up && (charges || _tops || _standsFor) ? Math.Max(0, _strikesAt - _clock) : null;
        var struck = _red && _sinceBlow >= 0 && blow is null;
        _tune = Stage switch
        {
            HuntStage.Circles or HuntStage.Strikes or HuntStage.Eats or HuntStage.Snaps => TuneStage.Lure,
            // Beaten, and not on the ground yet: what plays goes on until she lies there.
            HuntStage.Netted or HuntStage.Fights or HuntStage.Tears or HuntStage.Loose or HuntStage.Up when _beaten => _tune,
            HuntStage.Netted or HuntStage.Fights or HuntStage.Tears => TuneStage.Ground,
            HuntStage.Loose or HuntStage.Up when struck => TuneStage.Finale,
            HuntStage.Loose => _ups > 0 || _steed.Health <= 0.5 ? TuneStage.Again : TuneStage.Ground,
            HuntStage.Up => blow is null ? TuneStage.Air : charges ? TuneStage.Rage : TuneStage.Red,
            HuntStage.Dazed or HuntStage.Returns => TuneStage.Held,
            HuntStage.Finishes => scene is null ? TuneStage.Held : TuneStage.Finish,
            HuntStage.Leaves => TuneStage.Leaves,
            _ => End == HuntEnd.Killed ? TuneStage.Killed : _tune == TuneStage.Leaves && End != HuntEnd.Climbed ? TuneStage.Leaves : TuneStage.None,
        };
        var calm = Stage == HuntStage.Loose && (!_prey.IsNone || _alone > 0);
        var strips = Stage == HuntStage.Up && (_up == HuntUp.Burns || _tied is not (HuntTied.None or HuntTied.Taut));
        // Two chains hold her, and all of it holds its breath with her.
        var breath = _tied == HuntTied.Taut;
        return new(_tune, _tune == TuneStage.Finish ? scene : charges ? _charged : null, blow, new(Stage is >= HuntStage.Netted and <= HuntStage.Up ? Math.Clamp(_steed.Health, 0, 1) : 1, _angry, 0, (calm ? TuneIs.Calm : 0) | (strips ? TuneIs.Strips : 0) | (breath ? TuneIs.Breath : 0)));
    }
}
