// SPDX-License-Identifier: MIT
using Kiln;

namespace WarHorse;

/// <summary>The running game, for wild feed that could not be given back at once (<see cref="WildRefunds"/>).</summary>
internal interface IWildRefundHost
{
    bool Ready { get; }
    /// <summary>The world's wild record. When <paramref name="create"/> is false, returns null if the world has none yet.</summary>
    HerdBook? Book(bool create);
    bool CanReturn { get; }
    EntityId PlayerOf(CharacterKey owner);
    EntityRef RefOf(EntityId player);
    bool IsAlive(EntityRef holder);
    /// <summary>Refunds a committed take receipt into <paramref name="holder"/> (or the receipt's own owner when null).</summary>
    Task<CostReceipt> Refund(CostReceipt paid, Guid requestId, EntityRef? holder);
    ItemArrival Arrival(EntityRef holder, Guid requestId);
    Task<CostReceipt> Give(EntityRef holder, ItemId item, int count, Guid requestId);
    void Tell(EntityId player, StableReply line);
    void Info(string message);
    void Warn(string message);
}

/// <summary>
/// Accounts for wild feed whose take committed but was never eaten. Tries an exact refund first; when Kiln refuses
/// (a full bag, a player who disconnected, a server stopping), persists the owed meal in <see cref="WildRecord.Owed"/>
/// and retries until it is safely returned to its owner—by refund in the same server run, or by idempotent
/// <see cref="ItemCosts.Give"/> after a restart—without double returns on uncertain or already-settled outcomes.
/// </summary>
internal sealed class WildRefunds(IWildRefundHost host)
{
    /// <summary>Seconds between retry passes for owed wild feed.</summary>
    internal const double RetryEvery = 5;
    /// <summary>Online retry passes to wait on <see cref="ItemArrival.CannotTell"/> before giving up to avoid a double return.</summary>
    internal const int MaxCannotTellTries = 6;

    private sealed class Pending(Guid id, CharacterKey owner, uint item, int count, CostReceipt? paid)
    {
        internal Guid Id = id;
        internal CharacterKey Owner = owner;
        internal uint Item = item;
        internal int Count = count;
        internal CostReceipt? Paid = paid;
        internal OwedMealRecord? Saved;
        internal bool Busy;
        internal bool ToldFull;
        internal string? LastNote;
        internal int CannotTellTries;
    }

    private readonly List<Pending> _pending = [];
    private HerdBook? _loadedBook;
    private bool _checkedSaved, _stopping;
    private double _sinceRetry;

    internal int Era { get; private set; }
    internal int PendingCount => _pending.Count;

    /// <summary>Wraps a committed take into a <see cref="WildMeal"/> whose <see cref="WildMeal.GiveBack"/> runs at most once.</summary>
    internal WildMeal Meal(CostReceipt paid, double worth, uint item, CharacterKey owner, int era)
    {
        var returned = false;
        return new(worth, () =>
        {
            if (returned) return;
            returned = true;
            Return(paid, item, owner, era);
        }, item);
    }

    /// <summary>Wraps an uncertain take: never refunded automatically, and reported accurately if the animal never eats it.</summary>
    internal WildMeal UncertainMeal(CostReceipt paid, double worth, uint item, CharacterKey owner)
    {
        var noted = false;
        return new(worth, () =>
        {
            if (noted) return;
            noted = true;
            var actualItem = paid.Item.Value != 0 ? paid.Item.Value : item;
            var who = owner.IsNone ? "unknown player" : owner.ToString();
            host.Warn($"Food for a wild animal (item {actualItem}, {who}) wasn't given back because it isn't known whether it left the bag ({FormatReason(paid)}).");
        }, item);
    }

    /// <summary>The world is stopping or the mod is unloading: persist any new returns synchronously without starting async refunds.</summary>
    internal void Stopping() => _stopping = true;

    /// <summary>The world ended: forget in-memory state while leaving anything persisted in <see cref="WildRecord.Owed"/> intact.</summary>
    internal void Reset()
    {
        Era++;
        _pending.Clear();
        _loadedBook = null;
        _checkedSaved = false;
        _stopping = false;
        _sinceRetry = 0;
    }

    internal void Return(CostReceipt paid, uint item, CharacterKey owner, int era)
    {
        var actualItem = paid.Item.Value != 0 ? paid.Item.Value : item;
        var who = owner.IsNone ? "unknown player" : owner.ToString();
        if (era != Era)
        {
            host.Warn($"Food for a wild animal (item {actualItem}, {who}) couldn't be given back because the world ended.");
            return;
        }
        if (!IsCommitted(paid) || paid.Taken <= 0)
        {
            host.Warn($"Food for a wild animal (item {actualItem}, {who}) had no committed take to refund ({FormatReason(paid)}).");
            return;
        }
        if (actualItem == 0)
        {
            host.Warn($"Food for a wild animal ({who}) couldn't be given back because the receipt named no item.");
            return;
        }
        if (paid.RequestId != Guid.Empty && _pending.Exists(p => p.Paid?.RequestId == paid.RequestId)) return;

        var pending = new Pending(Guid.NewGuid(), owner, actualItem, paid.Taken, paid);
        _pending.Add(pending);

        if (_stopping)
        {
            if (owner.IsNone)
            {
                host.Warn($"Food for a wild animal (item {actualItem}) couldn't be saved as the world stopped because the player has no character id.");
                _pending.Remove(pending);
                return;
            }
            Persist(pending);
            WarnOnce(pending, "stopping", $"Food for a wild animal (item {actualItem}, {who}) couldn't be given back as the world stopped: kept until they return.");
            return;
        }
        if (!host.CanReturn)
        {
            Persist(pending);
            WarnOnce(pending, "unavailable", $"Food for a wild animal (item {actualItem}, {who}) couldn't be given back yet because item costs are unavailable: kept to try again.");
            return;
        }
        if (HasBusySameOwner(pending))
        {
            Persist(pending);
            return;
        }
        if (!owner.IsNone)
        {
            var player = host.PlayerOf(owner);
            if (player.IsNone)
            {
                Persist(pending);
                WarnOnce(pending, "offline", $"Food for a wild animal (item {actualItem}, {who}) couldn't be given back yet because the player is not in game: kept until they return.");
                return;
            }
            var holder = host.RefOf(player);
            if (holder.IsNone)
            {
                Persist(pending);
                WarnOnce(pending, "no-holder", $"Food for a wild animal (item {actualItem}, {who}) couldn't be given back yet because the player's entity isn't ready: kept to try again.");
                return;
            }
            _ = TryRefundAsync(pending, player, holder, era);
            return;
        }
        if (paid.Selection is { } sel && host.IsAlive(sel.InventoryOwner))
        {
            _ = TryRefundAsync(pending, EntityId.None, null, era);
            return;
        }
        host.Warn($"Food for a wild animal (item {actualItem}) couldn't be given back because the player left and has no character id.");
        _pending.Remove(pending);
    }

    internal void Tick(double seconds)
    {
        if (_stopping || !host.Ready) return;
        if (!_checkedSaved)
        {
            _checkedSaved = true;
            if (host.Book(create: false) is { } book) EnsureLoaded(book);
        }
        if (_pending.Count == 0)
        {
            _sinceRetry = 0;
            return;
        }
        if ((_sinceRetry += seconds) < RetryEvery) return;
        _sinceRetry = 0;
        if (!host.CanReturn) return;
        foreach (var pending in _pending.ToArray())
        {
            if (!_pending.Contains(pending) || pending.Busy) continue;
            if (pending.Saved is null && !pending.Owner.IsNone) Persist(pending);
            if (HasBusySameOwner(pending)) continue;
            if (!pending.Owner.IsNone)
            {
                var player = host.PlayerOf(pending.Owner);
                if (player.IsNone)
                {
                    pending.CannotTellTries = 0;
                    pending.ToldFull = false;
                    continue;
                }
                var holder = host.RefOf(player);
                if (holder.IsNone) continue;
                if (pending.Paid is not null) _ = TryRefundAsync(pending, player, holder, Era);
                else TryReturnSaved(pending, player, holder);
            }
            else if (pending.Paid?.Selection is { } sel && host.IsAlive(sel.InventoryOwner))
            {
                _ = TryRefundAsync(pending, EntityId.None, null, Era);
            }
            else
            {
                host.Warn($"Food for a wild animal (item {pending.Item}) couldn't be given back because the player left and has no character id.");
                Forget(pending);
            }
        }
    }

    private async Task TryRefundAsync(Pending pending, EntityId player, EntityRef? holder, int era)
    {
        pending.Busy = true;
        CostReceipt back;
        try
        {
            back = await host.Refund(pending.Paid!, Guid.NewGuid(), holder);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (era != Era) return;
            pending.Busy = false;
            if (e is ArgumentException)
            {
                host.Warn($"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back: {e.Message}");
                Forget(pending);
                return;
            }
            Persist(pending);
            WarnOnce(pending, $"refund-ex:{e.GetType().Name}", $"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back yet: {e.Message}");
            return;
        }
        if (era != Era) return;
        pending.Busy = false;
        HandleRefundResult(pending, player, back);
    }

    private void HandleRefundResult(Pending pending, EntityId player, CostReceipt back)
    {
        if (IsUncertain(back))
        {
            host.Warn($"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) had an uncertain refund ({FormatReason(back)}): not trying again to avoid giving it twice.");
            Forget(pending);
            return;
        }
        if (IsCommitted(back))
        {
            if (back.Taken >= pending.Count)
            {
                if (pending.Saved is not null || pending.LastNote is not null)
                    host.Info($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) was given back.");
                Forget(pending);
                return;
            }
            if (back.Taken > 0)
            {
                var before = pending.Count;
                pending.Count -= back.Taken;
                pending.Paid = null;
                if (pending.Owner.IsNone)
                {
                    host.Warn($"Only {back.Taken} of {before} food for a wild animal (item {pending.Item}) fit back in the bag and the player has no character id.");
                    Forget(pending);
                    return;
                }
                pending.Id = Guid.NewGuid();
                SyncSaved(pending);
                host.Warn($"Only {back.Taken} of {before} food for a wild animal (item {pending.Item}, {OwnerText(pending)}) fit back in the bag: keeping {pending.Count} owed.");
                TellFullOnce(pending, player);
                return;
            }
            host.Warn($"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) had a committed refund of 0 items ({FormatReason(back)}): not trying again.");
            Forget(pending);
            return;
        }

        switch (back.Refusal)
        {
            case CostRefusal.AlreadyRefunded:
                host.Warn($"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) was already refunded or is uncertain ({FormatReason(back)}): not trying again.");
                Forget(pending);
                return;
            case CostRefusal.NoRoom:
                Persist(pending);
                WarnOnce(pending, "NoRoom", $"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back yet ({FormatReason(back)}): kept until there is room.");
                TellFullOnce(pending, player);
                return;
            case CostRefusal.StaleSession:
                if (pending.Owner.IsNone)
                {
                    host.Warn($"Food for a wild animal (item {pending.Item}) couldn't be given back ({FormatReason(back)}) and the player has no character id.");
                    Forget(pending);
                    return;
                }
                Persist(pending);
                WarnOnce(pending, "StaleSession", $"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back yet ({FormatReason(back)}): kept until they return.");
                return;
            case CostRefusal.Busy:
            case CostRefusal.WorldEnded:
            case CostRefusal.WrongWorld:
            case CostRefusal.NotRun:
            case CostRefusal.GameRefused:
            case CostRefusal.StaleSelection:
                Persist(pending);
                WarnOnce(pending, back.Refusal.ToString(), $"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back yet ({FormatReason(back)}): will try again.");
                return;
            case CostRefusal.NothingToRefund:
                if (pending.Owner.IsNone)
                {
                    host.Warn($"Food for a wild animal (item {pending.Item}) couldn't be given back ({FormatReason(back)}).");
                    Forget(pending);
                    return;
                }
                pending.Paid = null;
                Persist(pending);
                WarnOnce(pending, "NothingToRefund", $"Food refund receipt for a wild animal (item {pending.Item}, {OwnerText(pending)}) is no longer refundable ({FormatReason(back)}): keeping it owed for direct return.");
                return;
            default:
                host.Warn($"Food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back ({FormatReason(back)}).");
                Forget(pending);
                return;
        }
    }

    private void TryReturnSaved(Pending pending, EntityId player, EntityRef holder)
    {
        ItemArrival arrival;
        try { arrival = host.Arrival(holder, pending.Id); }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (e is ArgumentException)
            {
                host.Warn($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be checked: {e.Message}");
                Forget(pending);
                return;
            }
            WarnOnce(pending, $"arrival-ex:{e.GetType().Name}", $"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be checked yet: {e.Message}");
            return;
        }
        switch (arrival)
        {
            case ItemArrival.Arrived:
                host.Info($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) had already arrived in their bag.");
                Forget(pending);
                return;
            case ItemArrival.CannotTell:
                if (++pending.CannotTellTries < MaxCannotTellTries) return;
                host.Warn($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be confirmed as returned or unreturned (CannotTell): not giving it again to avoid giving it twice.");
                Forget(pending);
                return;
            default:
                pending.CannotTellTries = 0;
                _ = TryGiveAsync(pending, player, holder, Era);
                return;
        }
    }

    private async Task TryGiveAsync(Pending pending, EntityId player, EntityRef holder, int era)
    {
        pending.Busy = true;
        CostReceipt got;
        try
        {
            got = await host.Give(holder, new ItemId(pending.Item), pending.Count, pending.Id);
        }
        catch (Exception e) when (e is KilnUnavailableException or InvalidOperationException or ArgumentException)
        {
            if (era != Era) return;
            pending.Busy = false;
            if (e is ArgumentException)
            {
                host.Warn($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back: {e.Message}");
                Forget(pending);
                return;
            }
            WarnOnce(pending, $"give-ex:{e.GetType().Name}", $"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back yet: {e.Message}");
            return;
        }
        if (era != Era) return;
        pending.Busy = false;
        HandleGiveResult(pending, player, got);
    }

    private void HandleGiveResult(Pending pending, EntityId player, CostReceipt got)
    {
        if (IsUncertain(got))
        {
            host.Warn($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) had an uncertain return ({FormatReason(got)}): not trying again to avoid giving it twice.");
            Forget(pending);
            return;
        }
        if (IsCommitted(got))
        {
            if (got.Taken >= pending.Count)
            {
                host.Info($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) was given back.");
                Forget(pending);
                return;
            }
            if (got.Taken > 0)
            {
                var before = pending.Count;
                pending.Count -= got.Taken;
                pending.Id = Guid.NewGuid();
                SyncSaved(pending);
                host.Warn($"Only {got.Taken} of {before} owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) fit in the bag: keeping {pending.Count} owed.");
                TellFullOnce(pending, player);
                return;
            }
            host.Warn($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) had a committed return of 0 items ({FormatReason(got)}): not trying again.");
            Forget(pending);
            return;
        }

        switch (got.Refusal)
        {
            case CostRefusal.NoRoom:
                Persist(pending);
                WarnOnce(pending, "NoRoom", $"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back yet ({FormatReason(got)}): kept until there is room.");
                TellFullOnce(pending, player);
                return;
            case CostRefusal.StaleSession:
            case CostRefusal.Busy:
            case CostRefusal.WorldEnded:
            case CostRefusal.WrongWorld:
            case CostRefusal.NotRun:
            case CostRefusal.GameRefused:
                Persist(pending);
                WarnOnce(pending, $"give:{got.Refusal}", $"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back yet ({FormatReason(got)}): will try again.");
                return;
            default:
                host.Warn($"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be given back ({FormatReason(got)}).");
                Forget(pending);
                return;
        }
    }

    private void EnsureLoaded(HerdBook book)
    {
        if (ReferenceEquals(book, _loadedBook)) return;
        (_loadedBook, _checkedSaved) = (book, true);
        if (book.Record.Owed is not { } saved) return;
        HashSet<Guid> seen = [];
        for (var i = saved.Count - 1; i >= 0; i--)
        {
            var entry = saved[i];
            if (entry is not { Sound: true } || !seen.Add(entry.Id))
            {
                saved.RemoveAt(i);
                book.Changed = true;
            }
        }
        if (saved.Count == 0)
        {
            book.Record.Owed = null;
            return;
        }
        foreach (var entry in saved)
        {
            if (_pending.Exists(p => p.Id == entry.Id)) continue;
            CharacterKey.TryParse(entry.Owner, out var owner);
            _pending.Add(new Pending(entry.Id, owner, entry.Item, entry.Count, paid: null) { Saved = entry });
        }
    }

    private void Persist(Pending pending)
    {
        if (pending.Saved is not null || pending.Owner.IsNone) return;
        if (host.Book(create: true) is not { } book)
        {
            WarnOnce(pending, "no-book", $"Owed food for a wild animal (item {pending.Item}, {OwnerText(pending)}) couldn't be saved yet because the world record isn't ready.");
            return;
        }
        EnsureLoaded(book);
        var saved = new OwedMealRecord { Id = pending.Id, Owner = pending.Owner.Text, Item = pending.Item, Count = pending.Count };
        (book.Record.Owed ??= []).Add(saved);
        book.Changed = true;
        pending.Saved = saved;
    }

    private void SyncSaved(Pending pending)
    {
        if (pending.Saved is { } saved)
        {
            (saved.Id, saved.Count) = (pending.Id, pending.Count);
            if (_loadedBook is { } book) book.Changed = true;
        }
        else Persist(pending);
    }

    private void Forget(Pending pending)
    {
        _pending.Remove(pending);
        if (pending.Saved is not { } saved) return;
        pending.Saved = null;
        if (_loadedBook is { } book && book.Record.Owed is { } list && list.Remove(saved))
        {
            if (list.Count == 0) book.Record.Owed = null;
            book.Changed = true;
        }
    }

    private bool HasBusySameOwner(Pending pending) => _pending.Exists(p => p != pending && p.Busy && SameOwner(p, pending));

    private static bool SameOwner(Pending a, Pending b) =>
        !a.Owner.IsNone && !b.Owner.IsNone ? a.Owner == b.Owner
        : a.Owner.IsNone && b.Owner.IsNone && a.Paid?.Selection is { } sa && b.Paid?.Selection is { } sb && sa.InventoryOwner == sb.InventoryOwner;

    private void TellFullOnce(Pending pending, EntityId player)
    {
        if (player.IsNone || pending.ToldFull) return;
        pending.ToldFull = true;
        host.Tell(player, StableReply.No("wild/food-waits"));
    }

    private void WarnOnce(Pending pending, string key, string message)
    {
        if (pending.LastNote == key) return;
        pending.LastNote = key;
        host.Warn(message);
    }

    private static string OwnerText(Pending pending) => pending.Owner.IsNone ? "unknown player" : pending.Owner.ToString();
    private static bool IsUncertain(CostReceipt receipt) => receipt.Uncertain || receipt.State == CostState.Uncertain;
    private static bool IsCommitted(CostReceipt receipt) => !IsUncertain(receipt) && (receipt.Committed || receipt.State == CostState.Committed);

    private static string FormatReason(CostReceipt receipt)
    {
        var code = IsUncertain(receipt) ? nameof(CostState.Uncertain)
            : IsCommitted(receipt) ? receipt.Disposition.ToString()
            : receipt.Refusal != CostRefusal.None ? receipt.Refusal.ToString()
            : nameof(CostState.Refused);
        return string.IsNullOrWhiteSpace(receipt.Reason) ? code : $"{code}: {receipt.Reason}";
    }
}
