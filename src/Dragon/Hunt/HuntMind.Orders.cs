// SPDX-License-Identifier: MIT
using System.Numerics;
using Kiln;

namespace WarHorse;

/// <summary>What became of an admin's order for one blow or one piece in the air (<c>/horse dragon do</c>).</summary>
internal enum HuntDo : byte { Begins, Next, TakesOff, NotYet, UnderNet, OnlyNet, NoRoom, InAir, Down, Nobody }

/// <summary>The line that says each.</summary>
internal static class HuntDoLines
{
    internal static string Line(this HuntDo did) => did switch
    {
        HuntDo.Begins => "dragon-hunt/do-begins", HuntDo.Next => "dragon-hunt/do-next", HuntDo.TakesOff => "dragon-hunt/do-takesoff", HuntDo.NotYet => "dragon-hunt/do-notyet",
        HuntDo.UnderNet => "dragon-hunt/do-undernet", HuntDo.OnlyNet => "dragon-hunt/do-onlynet", HuntDo.NoRoom => "dragon-hunt/do-noroom", HuntDo.InAir => "dragon-hunt/do-inair", HuntDo.Down => "dragon-hunt/do-down",
        _ => "dragon-hunt/do-nobody",
    };
}

/// <summary>One thing she can be asked for: a blow she begins on her feet, or a piece of what she does in the air. Both come from their tables, so a new one can be asked for by itself.</summary>
internal readonly record struct HuntOrder(HuntBlow Blow, HuntAct? Act)
{
    internal static IReadOnlyList<HuntOrder> All { get; } = [.. HuntMind.All.Select(b => new HuntOrder(b, null)), .. Enum.GetValues<HuntAct>().Select(a => new HuntOrder(HuntBlow.None, a))];
    /// <summary>What is typed: the blow's name, or "air" and the piece's.</summary>
    internal string Word => Act is { } act ? "air" + act.ToString().ToLowerInvariant() : Blow.ToString().ToLowerInvariant();
    /// <summary>The line with its name in the players' languages; null: a new one that hasn't got one yet, which goes by its word.</summary>
    internal string? Key => Act is { } act ? s_acts.GetValueOrDefault(act) : s_blows.GetValueOrDefault(Blow);
    /// <summary>What fills a line that names it.</summary>
    internal object Name => Key is { } key ? new TextKey(key) : Word;

    // Written out, so that the check for lines nothing says finds them.
    private static readonly IReadOnlyDictionary<HuntBlow, string> s_blows = new Dictionary<HuntBlow, string>
    {
        [HuntBlow.Bite] = "dragon-blow/bite", [HuntBlow.WingLeft] = "dragon-blow/wingleft", [HuntBlow.WingRight] = "dragon-blow/wingright", [HuntBlow.Fire] = "dragon-blow/fire",
        [HuntBlow.FireBack] = "dragon-blow/fireback", [HuntBlow.Drops] = "dragon-blow/drops", [HuntBlow.Snaps] = "dragon-blow/snaps", [HuntBlow.Lunge] = "dragon-blow/lunge",
        [HuntBlow.Leap] = "dragon-blow/leap", [HuntBlow.SwipeLeft] = "dragon-blow/swipeleft", [HuntBlow.SwipeRight] = "dragon-blow/swiperight", [HuntBlow.KickLeft] = "dragon-blow/kickleft",
        [HuntBlow.KickRight] = "dragon-blow/kickright", [HuntBlow.LashLeft] = "dragon-blow/lashleft", [HuntBlow.LashRight] = "dragon-blow/lashright", [HuntBlow.Spit] = "dragon-blow/spit",
        [HuntBlow.BiteLeft] = "dragon-blow/biteleft", [HuntBlow.BiteRight] = "dragon-blow/biteright", [HuntBlow.ClawLeft] = "dragon-blow/clawleft", [HuntBlow.ClawRight] = "dragon-blow/clawright",
        [HuntBlow.Slam] = "dragon-blow/slam", [HuntBlow.Belly] = "dragon-blow/belly", [HuntBlow.Rains] = "dragon-blow/rains", [HuntBlow.Line] = "dragon-blow/line",
        [HuntBlow.SwipeBoth] = "dragon-blow/swipeboth", [HuntBlow.Gust] = "dragon-blow/gust", [HuntBlow.SnapUp] = "dragon-blow/snapup", [HuntBlow.TailSlap] = "dragon-blow/tailslap",
    };
    private static readonly IReadOnlyDictionary<HuntAct, string> s_acts = new Dictionary<HuntAct, string>
    {
        [HuntAct.Strip] = "dragon-act/strip", [HuntAct.Rains] = "dragon-act/rains", [HuntAct.Storm] = "dragon-act/storm", [HuntAct.Dive] = "dragon-act/dive", [HuntAct.Down] = "dragon-act/down",
    };

    /// <summary>By what was typed, in any case, with or without the signs between its words. Null: there is no such thing.</summary>
    internal static HuntOrder? Of(string word)
    {
        var plain = word.Replace("_", "").Replace("-", "");
        foreach (var order in All)
            if (string.Equals(order.Word, plain, StringComparison.OrdinalIgnoreCase)) return order;
        return null;
    }
}

internal sealed partial class HuntMind
{
    /// <summary>Seconds an order waits for what she is at to end.</summary>
    private const double OrderWaits = 8;
    private (HuntOrder Order, EntityId By, double Until)? _ordered;
    /// <summary>Somebody whose order came to nothing after all: to be told once.</summary>
    internal (EntityId By, HuntDo Why)? Refused { get; set; }

    /// <summary>
    /// An admin asks for one blow or one piece in the air, to see it. Her rest, her rotation and how far the fight has come don't stand in its way; what makes it impossible does. While she is at
    /// something else it comes when that is over.
    /// </summary>
    internal HuntDo Order(HuntOrder order, EntityId by)
    {
        var did = order.Act is { } act ? Flies(act) : Tries(order.Blow, by);
        // Up there a piece is already in line.
        if (did == HuntDo.Next && Stage != HuntStage.Up) _ordered = (order, by, _clock + OrderWaits);
        if (did is HuntDo.Begins or HuntDo.Next or HuntDo.TakesOff) _host.Say($"{by} asks for {order.Word} by command: {did}, from {Stage}");
        return did;
    }

    private HuntDo Tries(HuntBlow blow, EntityId by)
    {
        if (_beaten || Stage is HuntStage.Dazed or HuntStage.Finishes or HuntStage.Returns) return HuntDo.Down;
        if (Stage == HuntStage.Up) return HuntDo.InAir;
        if (Stage is not (HuntStage.Fights or HuntStage.Loose) || _way is not { } way) return HuntDo.NotYet;
        if (Stage == HuntStage.Fights && NeedsRoom(blow)) return HuntDo.UnderNet;
        if (Stage != HuntStage.Fights && blow == HuntBlow.TailSlap) return HuntDo.OnlyNet;
        // A clip that is still on the screen doesn't begin again.
        if (_blow != HuntBlow.None || _reels > 0 || !way.IsOnHerFeet || IsOn(blow)) return HuntDo.Next;
        if ((_hunters.TryGetValue(by, out var asks) && asks.Now.Up ? asks : Aim()) is not { } at) return HuntDo.Nobody;
        if (blow == HuntBlow.Leap && LeapFor(at.Now.At) is null || blow == HuntBlow.Lunge && !Leads(HuntNumbers.LungeAll * Longer(Local(at.Now.At)))) return HuntDo.NoRoom;
        Halts();
        Begins(blow, at.Now.Entity);
        return HuntDo.Begins;
    }

    /// <summary>A piece in the air: up there it is the next one; from the ground she takes off for it alone, and lands after it. Her times in the air that are still to come stay as they are.</summary>
    private HuntDo Flies(HuntAct act)
    {
        if (_beaten || Stage is HuntStage.Dazed or HuntStage.Finishes or HuntStage.Returns) return HuntDo.Down;
        if (Stage == HuntStage.Up)
        {
            // Once she has committed to landing there is no next act to run. A hard landing
            // ahead of the promised dive would also empty the queue without her charge.
            if (_up is HuntUp.Charges or >= HuntUp.Soars || _toCharge && act == HuntAct.Down) return HuntDo.NotYet;
            HuntAct[] rest = [.. _acts];
            (_looked, _stripTries) = (0, 0);
            _acts.Clear();
            _acts.Enqueue(act);
            foreach (var later in rest) _acts.Enqueue(later);
            _toCharge |= act == HuntAct.Dive;
            return HuntDo.Next;
        }
        if (Stage == HuntStage.Fights) return HuntDo.UnderNet;
        if (Stage != HuntStage.Loose || _way is not { } way) return HuntDo.NotYet;
        if (_blow != HuntBlow.None || _reels > 0 || !way.IsOnHerFeet) return HuntDo.Next;
        if (Aim() is null) return HuntDo.Nobody;
        if (_floor is not { Known: true } floor || floor.Near(floor.Middle, HuntFloor.Around) is null) return HuntDo.NoRoom;
        (_up, _whole, _hard, _plunges, _standsFor, _lastStrip, _toCharge) = (HuntUp.Roars, _steed.Health, false, false, false, default, act == HuntAct.Dive);
        SeeksNothing();
        _acts.Clear();
        _acts.Enqueue(act);
        way.Wanted = null;
        Halts();
        Go(HuntStage.Up);
        return HuntDo.TakesOff;
    }

    /// <summary>An order that has waited for this moment.</summary>
    /// <returns>Whether it was carried out now.</returns>
    private bool Ordered()
    {
        if (_ordered is not var (order, by, until)) return false;
        var did = order.Act is { } act ? Flies(act) : Tries(order.Blow, by);
        if (did == HuntDo.Next && _clock < until) return false;
        _ordered = null;
        if (did is HuntDo.Begins or HuntDo.TakesOff) return true;
        Refused = (by, did);
        return false;
    }
}
