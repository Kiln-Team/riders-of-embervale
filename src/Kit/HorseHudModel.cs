// SPDX-License-Identifier: MIT
// What the horse's HUD panel shows from one frame to the next: the server says how things are, and here they move there. Nothing in it
// draws, so that a test can watch every state.
namespace WarHorse;

/// <summary>
/// One bar. A loss is gone at once and its piece stays behind for a moment, a gain lights up first and is then filled, as the game's own
/// bars do it. Small steps, like a wound that closes, only glide.
/// </summary>
/// <param name="flows">Everything only glides. For the breath: it is never hit and never healed, but on a server where it lasts a few
/// seconds each word of the server is a large step.</param>
internal sealed class HudMeter(bool flows = false)
{
    /// <summary>A change of more than this share is a blow or a potion, not a trickle.</summary>
    internal const double Leap = 0.02;
    internal const double GlideTime = 0.25, FallTime = 0.08, LingersFor = 0.55, SinksIn = 0.45, LightsFor = 0.35, FillsIn = 0.5;

    private double _pace, _lingers, _waits;
    private bool _gains;

    /// <summary>What the server said last.</summary>
    internal double Target { get; private set; } = 1;
    /// <summary>How far the bar is filled.</summary>
    internal double Fill { get; private set; } = 1;
    /// <summary>Where the piece ends that was just lost; <see cref="Fill"/> when there is none.</summary>
    internal double Lost { get; private set; } = 1;
    /// <summary>Where the piece ends that is about to be filled; <see cref="Fill"/> when there is none.</summary>
    internal double Coming => _gains ? Math.Max(Fill, Target) : Fill;

    internal void Jump(double share) => (Target, Fill, Lost, _pace, _lingers, _waits, _gains) = (share, share, share, 0, 0, 0, false);

    internal void Aim(double share)
    {
        var change = share - Target;
        if (change == 0) return;
        if (flows)
        {
            (Target, _pace) = (share, (share - Fill) / GlideTime);
            return;
        }
        var moves = Math.Abs(Target - Fill) > Leap;
        Target = share;
        if (change < -Leap && share < Fill)
        {
            (Lost, _lingers) = (Math.Max(Lost, Fill), LingersFor);
            (_gains, _waits, _pace) = (false, 0, (share - Fill) / FallTime);
        }
        else if (change > Leap && share > Fill) (_gains, _waits, _pace) = (true, LightsFor, (share - Fill) / FillsIn);
        // Else a trickle: it goes along with what is still under way, or glides.
        else if (!moves || _pace * (share - Fill) <= 0) (_gains, _waits, _pace) = (false, 0, (share - Fill) / GlideTime);
    }

    internal void Step(double seconds)
    {
        if (_waits > 0) _waits -= seconds;
        else if (Fill != Target)
        {
            var next = Fill + _pace * seconds;
            Fill = _pace == 0 || (_pace > 0 ? next >= Target : next <= Target) ? Target : next;
        }
        if (Fill == Target) _gains = false;
        if (flows || Lost <= Fill) Lost = Fill;
        else if (_lingers > 0) _lingers -= seconds;
        else Lost = Math.Max(Fill, Lost - Math.Max(0.1, Lost - Fill) * seconds / SinksIn);
    }
}

/// <summary>The panel at this moment.</summary>
internal sealed class HorseHudModel
{
    internal const double FadeIn = 0.18, FadeOut = 0.45, GrowsIn = 0.28, WordTime = 0.16;

    private double _size, _wind, _dull, _word = 1;
    private bool _up;

    internal HudMeter Health { get; } = new();
    internal HudMeter Wind { get; } = new(flows: true);
    internal HudMeter Heat { get; } = new(flows: true);

    /// <summary>What is drawn: the last thing the server said that is worth drawing. It stays while the panel fades.</summary>
    internal HorseHudMessage Now { get; private set; } = HorseHudMessage.Nothing;
    /// <summary>0 is gone, 1 is there.</summary>
    internal double Alpha { get; private set; }
    /// <summary>0 is the small panel of a horse nearby, 1 the one in the saddle.</summary>
    internal double Size => Ease(_size);
    /// <summary>How much of the breath's bar is there.</summary>
    internal double WindRow => Ease(_wind);
    /// <summary>How dull the breath's bar is: 1 out of breath.</summary>
    internal double Dull => Ease(_dull);
    /// <summary>The words beside the name: what it does, or that it is out of breath. Null for none.</summary>
    internal string? Word { get; private set; }
    internal double WordAlpha => _word;
    /// <summary>The words are a warning.</summary>
    internal bool Warns { get; private set; }

    internal bool Showing => Alpha > 0;

    /// <param name="said">The server's last word; <see cref="HorseHudMode.None"/> takes the panel away.</param>
    /// <param name="seconds">Since the last frame.</param>
    internal void Step(HorseHudMessage said, double seconds)
    {
        seconds = Math.Clamp(double.IsFinite(seconds) ? seconds : 0, 0, 0.25);
        var wanted = said.Mode != HorseHudMode.None;
        if (wanted)
        {
            var before = Now;
            Now = said;
            if (!_up && Alpha <= 0) Begin(said);
            // Another horse in a panel that is up: what its bars show was never this one's to lose.
            else if (said.Livery != before.Livery || said.Name != before.Name) Fill(said);
            else
            {
                Health.Aim(HorseHudMessage.Unpack(said.Health));
                Wind.Aim(HorseHudMessage.Unpack(said.Wind));
                Heat.Aim(HorseHudMessage.Unpack(said.Mountain.Heat));
            }
        }
        _up = wanted;
        Alpha = Toward(Alpha, wanted ? 1 : 0, seconds / (wanted ? FadeIn : FadeOut));

        _size = Toward(_size, Now.Mode == HorseHudMode.Riding ? 1 : 0, seconds / GrowsIn);
        _wind = Toward(_wind, ShowsWind(Now) ? 1 : 0, seconds / GrowsIn);
        _dull = Toward(_dull, Now.Spent ? 1 : 0, seconds / GrowsIn);
        Health.Step(seconds);
        Wind.Step(seconds);
        Heat.Step(seconds);

        // One word goes before the next one comes.
        var (word, warns) = WordOf(Now);
        if (word == Word) _word = Toward(_word, 1, seconds / WordTime);
        else if ((_word = Toward(_word, 0, seconds / WordTime)) <= 0) (Word, Warns) = (word, warns);
    }

    /// <summary>Nothing moves in a panel that wasn't there.</summary>
    private void Begin(HorseHudMessage said)
    {
        Fill(said);
        _size = said.Mode == HorseHudMode.Riding ? 1 : 0;
        _wind = ShowsWind(said) ? 1 : 0;
        _dull = said.Spent ? 1 : 0;
        (Word, Warns) = WordOf(said);
        _word = 1;
    }

    private void Fill(HorseHudMessage said)
    {
        Health.Jump(HorseHudMessage.Unpack(said.Health));
        Wind.Jump(HorseHudMessage.Unpack(said.Wind));
        Heat.Jump(HorseHudMessage.Unpack(said.Mountain.Heat));
    }

    /// <summary>In the saddle always, else only while some of it is missing. Never where horses don't tire.</summary>
    internal static bool ShowsWind(HorseHudMessage said) => said.Tires && (said.Mode == HorseHudMode.Riding || said.Wind < HorseHudMessage.Full);

    /// <summary>The <see cref="Texts"/> key beside the name. A rider knows what their horse does; they only need to know why it won't gallop.</summary>
    internal static (string? Key, bool Warns) WordOf(HorseHudMessage said) => said.Mode != HorseHudMode.Near
        ? said.Spent ? ("hud/spent", true) : said.Mountain.NearVent ? ("hud/vent", false) : (null, true)
        : said.Doing switch
        {
            HorseDoing.Waits => ("hud/waits", false),
            HorseDoing.Grazes => ("hud/grazes", false),
            HorseDoing.Fights => ("hud/fights", true),
            HorseDoing.Comes => ("hud/comes", false),
            HorseDoing.Rests => (said.Spent ? "hud/spent" : "hud/rests", said.Spent),
            HorseDoing.Hurt => ("hud/hurt", true),
            HorseDoing.Down => ("hud/down", true),
            HorseDoing.GetsUp => ("hud/gets-up", false),
            HorseDoing.WithFriend => ("hud/with-friend", false),
            HorseDoing.GoesHome => ("hud/goes-home", false),
            _ => ("hud/follows", false),
        };

    private static double Toward(double from, double to, double by) => from < to ? Math.Min(to, from + by) : Math.Max(to, from - by);
    private static double Ease(double t) => t * t * (3 - 2 * t);
}
