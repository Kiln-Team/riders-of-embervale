// SPDX-License-Identifier: MIT
// The server's side of the music: where the fight, a ride or the taming of a pegasus is, said to each player who hears it.
using Kiln;

namespace WarHorse;

/// <summary>Where something is that has music.</summary>
/// <param name="In">Seconds since this stage began; null: count them from when it is said first.</param>
/// <param name="Blow">Seconds until her dive strikes.</param>
internal readonly record struct TuneNow(TuneStage Stage, double? In = null, double? Blow = null, TuneMood? Mood = null);

/// <summary>What <see cref="TuneSays"/> asks the running game.</summary>
internal interface ITuneHost
{
    /// <summary>Who is in the game, where, and whether they are on their feet.</summary>
    IEnumerable<(EntityId Player, WorldPosition At, bool Up)> Players();
    /// <summary>The fight at a trap, and the place of its bait. Null: there is none.</summary>
    (TuneNow Now, WorldPosition Bait)? Fight();
    /// <summary>This player's ride on a wild dragon, or on a pegasus that isn't theirs yet; also that one of these begins to trust them. Null: nothing of it.</summary>
    TuneNow? Own(EntityId player);
    void Tell(EntityId player, TuneWord word);
    /// <summary>For the log: the fight is at this stage now, and so many hear its music.</summary>
    void Notes(TuneStage stage, int hear);
}

/// <summary>Who hears what. A ride of their own comes before a fight near them.</summary>
internal sealed class TuneSays(ITuneHost host, Score score)
{
    /// <summary>Seconds from one word to the next while nothing changes, and while only her health does.</summary>
    internal const double Every = 1, Soonest = 0.25;

    private readonly record struct Told(TuneWord Word, double At, double Since);

    private readonly Dictionary<EntityId, Told> _told = [];
    private readonly HashSet<EntityId> _hear = [];
    private (TuneStage Stage, double Since) _fight;
    private double _clock;

    /// <summary>At every step of the server.</summary>
    internal void Step(double seconds)
    {
        _clock += seconds;
        var fight = host.Fight();
        var another = (fight?.Now.Stage ?? TuneStage.None) != _fight.Stage;
        if (another) _fight = (fight?.Now.Stage ?? TuneStage.None, _clock);
        _hear.Clear();
        foreach (var (player, at, up) in host.Players())
        {
            var has = _told.TryGetValue(player, out var last);
            var (now, since) = (host.Own(player), double.NaN);
            if (now is null && fight is var (stage, bait) && at.DistanceTo(bait) <= (has && last.Word.Stage is <= TuneStage.Leaves or TuneStage.Rage ? score.Far : score.Near)) (now, since) = (stage, _fight.Since);
            if (now is not { Stage: not TuneStage.None } it) continue;
            _hear.Add(player);
            if (double.IsNaN(since)) since = has && last.Word.Stage == it.Stage ? last.Since : _clock;
            var mood = it.Mood ?? new(1);
            TuneWord word = new(it.Stage, (float)Math.Max(it.In ?? _clock - since, 0), (float)(it.Blow ?? -1), (float)Math.Clamp(mood.Health, 0, 1), (byte)Math.Clamp(mood.Anger, 0, 255), (byte)Math.Clamp(mood.Right, 0, 255),
                up ? mood.Is : mood.Is | TuneIs.Down);
            if (has)
            {
                var same = Same(word, last.Word);
                if (_clock - last.At < (!same ? 0 : Math.Abs(word.Health - last.Word.Health) > 0.01f ? Soonest : Every)) continue;
            }
            host.Tell(player, word);
            _told[player] = new(word, _clock, since);
        }
        if (another) host.Notes(_fight.Stage, _told.Values.Count(t => t.Word.Stage == _fight.Stage));
        if (_told.Count == _hear.Count) return;
        foreach (var player in _told.Keys.Where(p => !_hear.Contains(p)).ToArray()) Silent(player);
    }

    /// <summary>But for how long, how far and how much: that is said now and then, and not at every step.</summary>
    private static bool Same(in TuneWord a, in TuneWord b) => (a.Stage, a.Anger, a.Right, a.Is, a.Blow >= 0) == (b.Stage, b.Anger, b.Right, b.Is, b.Blow >= 0);

    private void Silent(EntityId player)
    {
        if (_told.Remove(player)) host.Tell(player, default);
    }

    /// <summary>The server stops, or something went wrong: nobody hears any more of it.</summary>
    internal void Ends()
    {
        foreach (var player in _told.Keys.ToArray()) Silent(player);
        _fight = default;
    }
}
