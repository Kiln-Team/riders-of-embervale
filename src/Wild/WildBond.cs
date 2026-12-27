// SPDX-License-Identifier: MIT
namespace WarHorse;

/// <summary>What is between one wild horse and the player who tames it: whose turn it is, and how much it trusts them. One player at a time; the
/// trust is theirs alone, and it stays a while when they go. Players are numbers here, the same for a character as long as the server runs; 0 is nobody.</summary>
internal sealed class WildBond(HorseRarity rarity, WildLife? life = null)
{
    private readonly WildLife _life = life ?? Mounts.Default.Wild!;
    private readonly WildNumbers.Kind _kind = (life ?? Mounts.Default.Wild!).Of(rarity);
    private double _meals, _near, _away, _idle, _gone;

    /// <summary>Who tames it now.</summary>
    internal uint Tamer { get; private set; }
    /// <summary>Whom it trusts: its tamer, or the last one, who may still come back.</summary>
    internal uint Friend { get; private set; }
    internal double Trust => Math.Min(1, _meals + _near);
    /// <summary>It has eaten all it wants from them: what trust is missing comes from their company.</summary>
    internal bool Sated => _meals >= WildNumbers.FromMeals - 1e-9;
    /// <summary>It lets them get on.</summary>
    internal bool Full => Trust >= 1 - 1e-9;
    /// <summary>Seconds until it takes the next meal.</summary>
    internal double Chews { get; private set; }
    /// <summary>Seconds until it lets anybody on its back again.</summary>
    internal double CalmsIn { get; private set; }

    internal bool MayTame(uint player) => Tamer == 0 || Tamer == player;

    /// <summary>The player begins to tame it, or goes on. False: somebody else does.</summary>
    internal bool Begin(uint player)
    {
        if (player == 0 || !MayTame(player)) return false;
        if (Friend != player) (_meals, _near) = (0, 0);
        (Tamer, Friend) = (player, player);
        (_away, _idle, _gone) = (0, 0, 0);
        return true;
    }

    /// <summary>It got something to eat.</summary>
    internal void Fed(double worth)
    {
        _meals = Math.Min(WildNumbers.FromMeals, _meals + WildNumbers.FromMeals / _kind.Meals * worth);
        (Chews, _idle) = (_life.Acts.EatHand.Seconds, 0);
    }

    internal void Frightened() => _meals = Math.Max(0, _meals - WildNumbers.FrightCosts);
    internal void Hurt() => Keep(WildNumbers.AfterHit);

    /// <summary>Its rider fell off, or went while it bucked.</summary>
    internal void Threw()
    {
        Keep(WildNumbers.AfterFall);
        (CalmsIn, _idle) = (_kind.CalmAfterFall, 0);
    }

    /// <summary>Its game goes on without them: that says whose turn it is, and anybody may be next.</summary>
    internal void LetsGo() => Tamer = 0;

    /// <param name="seconds">Since the last time.</param>
    /// <param name="metres">How far its friend is; null when they are dead or not in the game.</param>
    /// <param name="calm">Neither is it afraid nor is its friend loud.</param>
    internal void Tick(double seconds, double? metres, bool calm)
    {
        Chews = Math.Max(0, Chews - seconds);
        CalmsIn = Math.Max(0, CalmsIn - seconds);
        if (Friend == 0) return;
        if (metres is not { } far)
        {
            Tamer = 0;
            far = double.MaxValue;
        }
        if (Tamer != 0)
        {
            _idle += seconds;
            _away = far > WildNumbers.TamerWithin ? _away + seconds : 0;
            if (_away >= WildNumbers.TamerAway || _idle >= WildNumbers.TamerIdle) Tamer = 0;
        }
        _gone = far > WildNumbers.TamerWithin ? _gone + seconds : 0;
        if (_gone >= WildNumbers.Forgets) (Tamer, Friend, _meals, _near) = (0, 0, 0, 0);
        // Only somebody who has fed it: standing about near a herd is no taming.
        else if (calm && _meals > 0 && far <= WildNumbers.NearnessWithin) _near = Math.Min(WildNumbers.FromNearness, _near + WildNumbers.NearnessPerSecond * seconds);
    }

    private void Keep(double share) => (_meals, _near) = (_meals * share, _near * share);
}
