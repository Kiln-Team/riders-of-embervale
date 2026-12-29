// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What became of a prompt.</summary>
internal enum RideAnswer : byte
{
    None, Right,
    /// <summary>Another key, none in time, or they let go where they had to hold on: the rider slips.</summary>
    Wrong, Late, LetGo,
}

/// <summary>A key the rider is asked for.</summary>
/// <param name="Id">Counts up from 1.</param>
/// <param name="Window">Seconds there are to press it.</param>
internal readonly record struct RidePrompt(int Id, RideKey Key, double Window);

/// <summary>
/// The contest between a dragon and her rider: her stamina against the rider's grip. Right keys take the one, wrong and late ones the other. The server counts, and the time for a key begins
/// when the rider's own game says the prompt is on the screen: that word and the key go the same way, so a slow line takes nothing off it.
/// </summary>
/// <param name="breaks">So many of her breaks have been already: she has thrown somebody off, and is as tired as she was after the last of them.</param>
internal sealed class DragonRideGame(DragonRideRow row, DragonRideEase ease, int breaks = 0)
{
    private double _asked, _seen = double.NaN, _loose;
    private bool _holdsOn;
    private int _asks, _breaks = Math.Clamp(breaks, 0, row.Breaks.Count);

    /// <summary>0 to 1; at 0 she is tamed.</summary>
    internal double Stamina { get; private set; } = Math.Clamp(breaks, 0, row.Breaks.Count) is > 0 and var been ? row.Breaks[been - 1] : row.Stamina;
    internal int Grips { get; private set; } = ease.Grips;
    internal int MostGrips => ease.Grips;
    internal int Rights { get; private set; }
    internal int Slips { get; private set; }
    internal RidePrompt? Prompt { get; private set; }
    /// <summary>The rider has to go on holding interact.</summary>
    internal bool MustHold => _holdsOn;
    internal bool Tamed => Stamina <= 0;
    internal bool Thrown => Grips <= 0;
    /// <summary>It is time for a break.</summary>
    internal bool BreakIsDue => !Tamed && !Thrown && _breaks < row.Breaks.Count && Stamina <= row.Breaks[_breaks];

    /// <summary>So many of her breaks they have reached, those of a ride before this one too: also one that was due as they fell.</summary>
    internal int Reached => _breaks < row.Breaks.Count && Stamina <= row.Breaks[_breaks] ? _breaks + 1 : _breaks;

    /// <summary>How far the ride is, 0 to 1: everything gets faster with it.</summary>
    private double Done => 1 - Stamina / row.Stamina;
    internal double Window => Math.Max(double.Lerp(row.WindowFirst, row.WindowLast, Done) * ease.Windows, DragonRideNumbers.WindowLeast);
    internal double Rest => double.Lerp(row.RestFirst, row.RestLast, Done);
    /// <summary>The share of a figure's sign that is seen before its key: she gets wilder, but not for whoever has it easier.</summary>
    internal double Sign => ease.Chain > 1 ? double.Lerp(1, DragonRideNumbers.SignLast, Done) : 1;
    /// <summary>So many right keys more.</summary>
    internal double Left => Stamina / OneKey;
    /// <summary>So many figures run into each other now: none before the last break is over.</summary>
    internal int Chain => _breaks < row.Breaks.Count ? 1 : Math.Min(ease.Chain, Left > DragonRideNumbers.ChainOfThree ? 2 : 3);
    private double OneKey => row.Stamina / (row.Keys * ease.Keys);

    /// <summary>There is room for a dive. Where nothing is chained there always is.</summary>
    internal bool MayDive => ease.Chain == 1 || (_breaks < row.Breaks.Count ? (Stamina - row.Breaks[_breaks]) / OneKey >= DragonRideNumbers.DiveBeforeBreak : Left >= DragonRideNumbers.DiveBeforeEnd);

    internal RidePrompt Ask(RideKey key)
    {
        (_asked, _seen, _holdsOn, _loose) = (0, double.NaN, false, 0);
        var prompt = new RidePrompt(++_asks, key, Window);
        Prompt = prompt;
        return prompt;
    }

    /// <summary>The rider's game: this one is on the screen.</summary>
    internal void Seen(int id)
    {
        if (Prompt?.Id == id && double.IsNaN(_seen)) _seen = _asked;
    }

    /// <summary>A break begins. In a long ride the rider gets a grip back.</summary>
    internal void Rests()
    {
        _breaks++;
        if (row.Holds) Grips = Math.Min(Grips + 1, MostGrips);
        Drop();
    }

    /// <summary>Nothing is asked for any more.</summary>
    internal void Drop() => (Prompt, _holdsOn) = (null, false);

    /// <summary>For whoever has the keys answered for them: the right one, once it has been on the screen as long as a rider who is neither quick nor slow takes for it. None until then.</summary>
    internal RideKey Answers => Prompt is { } prompt && _asked - _seen >= prompt.Window * DragonRideNumbers.AnsweredAt ? prompt.Key : RideKey.None;

    /// <summary>One step.</summary>
    /// <param name="pressed">What the rider's keys mean in this step.</param>
    /// <param name="holds">Interact is down.</param>
    /// <returns>What became of the prompt, in the step in which it is known.</returns>
    internal RideAnswer Step(double seconds, RideKey pressed, bool holds)
    {
        if (_holdsOn)
        {
            _loose = holds ? 0 : _loose + seconds;
            if (_loose <= DragonRideNumbers.LetsGoFor) return RideAnswer.None;
            _holdsOn = false;
            return Slip(RideAnswer.LetGo);
        }
        if (Prompt is not { } prompt) return RideAnswer.None;
        _asked += seconds;
        if (double.IsNaN(_seen) && _asked >= DragonRideNumbers.OpensAnyway) _seen = _asked;
        // What comes before anybody can have seen the prompt was meant for nothing, unless it is right.
        if (pressed == prompt.Key) return Right(prompt);
        if (double.IsNaN(_seen)) return RideAnswer.None;
        if (pressed != RideKey.None) return Slip(RideAnswer.Wrong);
        return _asked - _seen > prompt.Window + DragonRideNumbers.Grace ? Slip(RideAnswer.Late) : RideAnswer.None;
    }

    private RideAnswer Right(in RidePrompt prompt)
    {
        var early = double.IsNaN(_seen) ? 1 : 1 - Math.Clamp((_asked - _seen) / prompt.Window, 0, 1);
        Stamina -= OneKey * (1 + DragonRideNumbers.EarlyTakes * (2 * early - 1));
        if (Stamina < 1e-9) Stamina = 0;
        Rights++;
        // With the last of her strength gone there is nothing left to hold on to: letting go then must not wake her again.
        (Prompt, _holdsOn, _loose) = (null, prompt.Key == RideKey.Hold && !Tamed, 0);
        return RideAnswer.Right;
    }

    private RideAnswer Slip(RideAnswer why)
    {
        Prompt = null;
        Slips++;
        Grips--;
        // Never over the last break again: that one has been.
        Stamina = Math.Min(Stamina + OneKey * ease.SlipGives, _breaks > 0 ? row.Breaks[_breaks - 1] : row.Stamina);
        return why;
    }
}
