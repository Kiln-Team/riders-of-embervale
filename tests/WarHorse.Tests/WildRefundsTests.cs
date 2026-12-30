// SPDX-License-Identifier: MIT
using System.Text.Json;
using Kiln;
using Xunit;

namespace WarHorse.Tests;

/// <summary>Wild feed whose take committed but was never eaten: refused refunds stay owed until returned, survive disconnects and restarts, report failures/uncertainty accurately, and never double-return.</summary>
public sealed class WildRefundsTests
{
    private const uint Apple = FakeWild.Apple;
    private static readonly CharacterKey AnnKey = new(5, Guid.Parse("11111111-2222-3333-4444-555555555555"));
    private static readonly CharacterKey AccountOnlyKey = new(7, Guid.Empty);
    private static readonly EntityId Ann1 = new(16), Ann2 = new(24);
    private static readonly EntityRef AnnRef1 = new(Ann1, 101), AnnRef2 = new(Ann2, 202);

    private sealed class FakeRefundHost : IWildRefundHost
    {
        internal bool Ready { get; set; } = true;
        internal bool CanReturn { get; set; } = true;
        internal HerdBook? SavedBook { get; set; } = new(new WildRecord { World = 5 });
        internal Dictionary<CharacterKey, (EntityId Entity, EntityRef Ref)> Online { get; } = new() { [AnnKey] = (Ann1, AnnRef1) };
        internal HashSet<EntityRef> AliveRefs { get; } = [AnnRef1];
        internal Func<CostReceipt, Guid, EntityRef?, Task<CostReceipt>>? OnRefund;
        internal Func<EntityRef, Guid, ItemArrival>? OnArrival;
        internal Func<EntityRef, ItemId, int, Guid, Task<CostReceipt>>? OnGive;
        internal List<(CostReceipt Paid, Guid RequestId, EntityRef? Holder)> RefundCalls { get; } = [];
        internal List<(EntityRef Holder, Guid RequestId)> ArrivalCalls { get; } = [];
        internal List<(EntityRef Holder, ItemId Item, int Count, Guid RequestId)> GiveCalls { get; } = [];
        internal List<(EntityId Player, StableReply Line)> Told { get; } = [];
        internal List<string> Infos { get; } = [];
        internal List<string> Warnings { get; } = [];

        bool IWildRefundHost.Ready => Ready;
        HerdBook? IWildRefundHost.Book(bool create) => SavedBook;
        bool IWildRefundHost.CanReturn => CanReturn;
        EntityId IWildRefundHost.PlayerOf(CharacterKey owner) => Online.TryGetValue(owner, out var who) ? who.Entity : EntityId.None;
        EntityRef IWildRefundHost.RefOf(EntityId player) => Online.Values.FirstOrDefault(v => v.Entity == player).Ref;
        bool IWildRefundHost.IsAlive(EntityRef holder) => AliveRefs.Contains(holder);

        Task<CostReceipt> IWildRefundHost.Refund(CostReceipt paid, Guid requestId, EntityRef? holder)
        {
            RefundCalls.Add((paid, requestId, holder));
            if (OnRefund is { } hook) return hook(paid, requestId, holder);
            return Task.FromResult(Committed(paid.Item.Value, paid.Taken, requestId));
        }

        ItemArrival IWildRefundHost.Arrival(EntityRef holder, Guid requestId)
        {
            ArrivalCalls.Add((holder, requestId));
            return OnArrival is { } hook ? hook(holder, requestId) : ItemArrival.NotArrived;
        }

        Task<CostReceipt> IWildRefundHost.Give(EntityRef holder, ItemId item, int count, Guid requestId)
        {
            GiveCalls.Add((holder, item, count, requestId));
            if (OnGive is { } hook) return hook(holder, item, count, requestId);
            return Task.FromResult(Committed(item.Value, count, requestId));
        }

        void IWildRefundHost.Tell(EntityId player, StableReply line) => Told.Add((player, line));
        void IWildRefundHost.Info(string message) => Infos.Add(message);
        void IWildRefundHost.Warn(string message) => Warnings.Add(message);
    }

    private static CostReceipt PaidTake(uint item = Apple, int count = 1, EntityRef? owner = null) =>
        new(new ItemId(item), count, count, Committed: true)
        {
            Disposition = CostDisposition.Exact,
            Kind = CostKind.StackTake,
            RequestId = Guid.NewGuid(),
            Selection = new ItemSelection(owner ?? AnnRef1, default, new ItemId(item), count, ItemInstanceRef.None),
        };

    private static CostReceipt Committed(uint item, int count, Guid requestId, CostDisposition disposition = CostDisposition.Exact, int? requested = null) =>
        new(new ItemId(item), requested ?? count, count, Committed: true)
        {
            Disposition = disposition,
            RequestId = requestId,
        };

    private static CostReceipt Refused(uint item, CostRefusal refusal, string reason = "", int requested = 1) =>
        new(new ItemId(item), requested, 0, Committed: false)
        {
            Refusal = refusal,
            Reason = reason,
            RequestId = Guid.NewGuid(),
        };

    private static CostReceipt Uncertain(uint item, string reason = "fault", int requested = 1) =>
        new(new ItemId(item), requested, 0, Committed: false)
        {
            Uncertain = true,
            Reason = reason,
            RequestId = Guid.NewGuid(),
        };

    [Fact]
    public void ImmediateRefundSucceedsWithoutPersistingOrWarning()
    {
        var host = new FakeRefundHost();
        var refunds = new WildRefunds(host);
        var paid = PaidTake();

        var meal = refunds.Meal(paid, 1, Apple, AnnKey, refunds.Era);
        meal.GiveBack();
        // A second GiveBack on the same meal is a no-op (no double return).
        meal.GiveBack();

        var call = Assert.Single(host.RefundCalls);
        Assert.Same(paid, call.Paid);
        Assert.Equal(AnnRef1, call.Holder);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook!.Record.Owed);
        Assert.Empty(host.Warnings);
        Assert.Empty(host.Told);
    }

    [Fact]
    public void FullBagRefusalKeepsMealOwedAndRetriesUntilRoomIsFree()
    {
        var host = new FakeRefundHost();
        var full = true;
        host.OnRefund = (paid, id, _) => Task.FromResult(full
            ? Refused(paid.Item.Value, CostRefusal.NoRoom, "bag is full")
            : Committed(paid.Item.Value, paid.Taken, id));
        var refunds = new WildRefunds(host);

        var meal = refunds.Meal(PaidTake(), 1, Apple, AnnKey, refunds.Era);
        meal.GiveBack();

        Assert.Equal(1, refunds.PendingCount);
        var owed = Assert.Single(host.SavedBook!.Record.Owed!);
        Assert.Equal((AnnKey.Text, Apple, 1), (owed.Owner, owed.Item, owed.Count));
        Assert.Single(host.Warnings);
        Assert.Contains("NoRoom", host.Warnings[0]);
        Assert.Equal([(Ann1, "wild/food-waits")], host.Told.Select(t => (t.Player, t.Line.Key)));

        // Retrying while still full uses a fresh request id each time without spamming logs or chat.
        refunds.Tick(WildRefunds.RetryEvery);
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(3, host.RefundCalls.Count);
        Assert.Equal(3, host.RefundCalls.Select(c => c.RequestId).Distinct().Count());
        Assert.Single(host.Warnings);
        Assert.Single(host.Told);
        Assert.Single(host.SavedBook.Record.Owed!);

        // Free a slot: next retry returns the meal and clears the owed record.
        full = false;
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(4, host.RefundCalls.Count);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook.Record.Owed);
        Assert.Contains(host.Infos, line => line.Contains("was given back", StringComparison.Ordinal));
        // Nothing further happens once cleared.
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(4, host.RefundCalls.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DisconnectedFeederGetsMealBackOnReconnectInNewSession(bool staleBeforeNotice)
    {
        var host = new FakeRefundHost();
        if (!staleBeforeNotice) host.Online.Clear();
        else host.OnRefund = (paid, id, holder) => Task.FromResult(holder == AnnRef1
            ? Refused(paid.Item.Value, CostRefusal.StaleSession, "left")
            : Committed(paid.Item.Value, paid.Taken, id));
        var refunds = new WildRefunds(host);
        var paid = PaidTake();

        refunds.Meal(paid, 1, Apple, AnnKey, refunds.Era).GiveBack();

        Assert.Equal(1, refunds.PendingCount);
        Assert.Single(host.SavedBook!.Record.Owed!);
        Assert.Single(host.Warnings);
        Assert.Equal(staleBeforeNotice ? 1 : 0, host.RefundCalls.Count);

        // Still offline: nothing submitted.
        host.Online.Clear();
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(staleBeforeNotice ? 1 : 0, host.RefundCalls.Count);

        // Reconnects with a brand-new session entity/ref: 3-arg Refund delivers into the new session.
        host.Online[AnnKey] = (Ann2, AnnRef2);
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook.Record.Owed);
        Assert.Equal(AnnRef2, host.RefundCalls[^1].Holder);
        Assert.Same(paid, host.RefundCalls[^1].Paid);
        Assert.Empty(host.GiveCalls);
    }

    [Theory]
    [InlineData("full")]
    [InlineData("offline")]
    [InlineData("stopping")]
    public void OwedMealSurvivesServerRestartAndReturnsIdempotently(string how)
    {
        var before = new FakeRefundHost();
        if (how == "full") before.OnRefund = (paid, _, _) => Task.FromResult(Refused(paid.Item.Value, CostRefusal.NoRoom));
        if (how == "offline") before.Online.Clear();
        var oldRefunds = new WildRefunds(before);
        if (how == "stopping") oldRefunds.Stopping();

        oldRefunds.Meal(PaidTake(), 1, Apple, AnnKey, oldRefunds.Era).GiveBack();
        var savedJson = JsonSerializer.Serialize(before.SavedBook!.Record);
        oldRefunds.Reset();

        // After restart: load the saved WildRecord into a new WildRefunds instance.
        var after = new FakeRefundHost
        {
            SavedBook = new HerdBook(JsonSerializer.Deserialize<WildRecord>(savedJson)!),
        };
        var owedId = Assert.Single(after.SavedBook.Record.Owed!).Id;
        var full = true;
        after.OnGive = (_, item, count, id) => Task.FromResult(full
            ? Refused(item.Value, CostRefusal.NoRoom)
            : Committed(item.Value, count, id));
        var newRefunds = new WildRefunds(after);

        // First retry after restart sees bag still full: keeps the exact same id.
        newRefunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal([(AnnRef1, owedId)], after.ArrivalCalls);
        Assert.Equal([(AnnRef1, new ItemId(Apple), 1, owedId)], after.GiveCalls);
        Assert.Equal(1, newRefunds.PendingCount);
        Assert.Equal(owedId, Assert.Single(after.SavedBook.Record.Owed!).Id);
        Assert.Equal([(Ann1, "wild/food-waits")], after.Told.Select(t => (t.Player, t.Line.Key)));

        // Room opens: second retry reuses the same id, commits, and clears the saved record.
        full = false;
        newRefunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(2, after.GiveCalls.Count);
        Assert.Equal(owedId, after.GiveCalls[1].RequestId);
        Assert.Equal(0, newRefunds.PendingCount);
        Assert.Null(after.SavedBook.Record.Owed);
        Assert.Empty(after.RefundCalls);
    }

    [Fact]
    public void RestartClearsOwedMealWithoutDoubleReturnWhenAlreadyArrived()
    {
        var owedId = Guid.NewGuid();
        var host = new FakeRefundHost
        {
            SavedBook = new HerdBook(new WildRecord { World = 5, Owed = [new OwedMealRecord { Id = owedId, Owner = AnnKey.Text, Item = Apple, Count = 1 }] }),
            OnArrival = (_, _) => ItemArrival.Arrived,
        };
        var refunds = new WildRefunds(host);

        refunds.Tick(WildRefunds.RetryEvery);

        Assert.Single(host.ArrivalCalls);
        Assert.Empty(host.GiveCalls);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook.Record.Owed);
        Assert.Contains(host.Infos, line => line.Contains("already arrived", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CannotTellArrivalWaitsForSyncAndNeverDoubleReturnsWhenPermanent(bool clears)
    {
        var owedId = Guid.NewGuid();
        var tries = 0;
        var host = new FakeRefundHost
        {
            SavedBook = new HerdBook(new WildRecord { World = 5, Owed = [new OwedMealRecord { Id = owedId, Owner = AnnKey.Text, Item = Apple, Count = 1 }] }),
            OnArrival = (_, _) => clears && ++tries >= 3 ? ItemArrival.NotArrived : ItemArrival.CannotTell,
        };
        var refunds = new WildRefunds(host);

        for (var i = 0; i < WildRefunds.MaxCannotTellTries; i++) refunds.Tick(WildRefunds.RetryEvery);

        if (clears)
        {
            Assert.Single(host.GiveCalls);
            Assert.Equal(0, refunds.PendingCount);
            Assert.Null(host.SavedBook.Record.Owed);
            Assert.Empty(host.Warnings);
        }
        else
        {
            Assert.Empty(host.GiveCalls);
            Assert.Equal(0, refunds.PendingCount);
            Assert.Null(host.SavedBook.Record.Owed);
            Assert.Contains("CannotTell", Assert.Single(host.Warnings));
        }
    }

    [Theory]
    [InlineData("refund-uncertain")]
    [InlineData("refund-already")]
    [InlineData("give-uncertain")]
    public void UncertainOrAlreadyRefundedOutcomeIsReportedWithoutDoubleReturn(string kind)
    {
        var host = new FakeRefundHost();
        if (kind == "refund-uncertain")
            host.OnRefund = (paid, _, _) => Task.FromResult(Uncertain(paid.Item.Value, "game fault"));
        else if (kind == "refund-already")
            host.OnRefund = (paid, _, _) => Task.FromResult(Refused(paid.Item.Value, CostRefusal.AlreadyRefunded, "already back"));
        else
        {
            host.SavedBook!.Record.Owed = [new OwedMealRecord { Id = Guid.NewGuid(), Owner = AnnKey.Text, Item = Apple, Count = 1 }];
            host.OnGive = (_, item, _, _) => Task.FromResult(Uncertain(item.Value, "give fault"));
        }
        var refunds = new WildRefunds(host);

        if (kind == "give-uncertain") refunds.Tick(WildRefunds.RetryEvery);
        else refunds.Meal(PaidTake(), 1, Apple, AnnKey, refunds.Era).GiveBack();

        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook!.Record.Owed);
        Assert.Single(host.Warnings);
        // Subsequent ticks never retry or double-return.
        refunds.Tick(WildRefunds.RetryEvery);
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(kind == "give-uncertain" ? 0 : 1, host.RefundCalls.Count);
        Assert.Equal(kind == "give-uncertain" ? 1 : 0, host.GiveCalls.Count);
    }

    [Fact]
    public void UncertainTakeReportsAccuratelyAndNeverRefunds()
    {
        var host = new FakeRefundHost();
        var refunds = new WildRefunds(host);
        var uncertainTake = Uncertain(Apple, "lost receipt");

        var meal = refunds.UncertainMeal(uncertainTake, 1, Apple, AnnKey);
        meal.GiveBack();
        meal.GiveBack();

        Assert.Empty(host.RefundCalls);
        Assert.Empty(host.GiveCalls);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook!.Record.Owed);
        Assert.Contains("lost receipt", Assert.Single(host.Warnings));
    }

    [Fact]
    public void AgedOutReceiptFallsBackToIdempotentGive()
    {
        var host = new FakeRefundHost
        {
            OnRefund = (paid, _, _) => Task.FromResult(Refused(paid.Item.Value, CostRefusal.NothingToRefund, "too old")),
        };
        var refunds = new WildRefunds(host);

        refunds.Meal(PaidTake(), 1, Apple, AnnKey, refunds.Era).GiveBack();
        Assert.Equal(1, refunds.PendingCount);
        Assert.Single(host.RefundCalls);
        var owedId = Assert.Single(host.SavedBook!.Record.Owed!).Id;

        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Single(host.RefundCalls);
        Assert.Equal([(AnnRef1, owedId)], host.ArrivalCalls);
        Assert.Equal([(AnnRef1, new ItemId(Apple), 1, owedId)], host.GiveCalls);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook.Record.Owed);
    }

    [Fact]
    public void PartialRefundAndPartialGiveKeepOnlyTheRemainderOwedUnderFreshId()
    {
        var host = new FakeRefundHost();
        host.OnRefund = (paid, id, _) => Task.FromResult(Committed(paid.Item.Value, 1, id, CostDisposition.Partial, requested: 3));
        var giveStep = 0;
        host.OnGive = (_, item, count, id) => Task.FromResult(++giveStep == 1
            ? Committed(item.Value, 1, id, CostDisposition.Partial, requested: count)
            : Committed(item.Value, count, id));
        var refunds = new WildRefunds(host);

        refunds.Meal(PaidTake(count: 3), 1, Apple, AnnKey, refunds.Era).GiveBack();
        var afterRefund = Assert.Single(host.SavedBook!.Record.Owed!);
        Assert.Equal(2, afterRefund.Count);
        var idForTwo = afterRefund.Id;

        refunds.Tick(WildRefunds.RetryEvery);
        var afterFirstGive = Assert.Single(host.SavedBook.Record.Owed!);
        Assert.Equal(1, afterFirstGive.Count);
        Assert.NotEqual(idForTwo, afterFirstGive.Id);

        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook.Record.Owed);
        Assert.Equal([2, 1], host.GiveCalls.Select(g => g.Count));
        Assert.Equal([idForTwo, afterFirstGive.Id], host.GiveCalls.Select(g => g.RequestId));
    }

    [Fact]
    public void StaleWorldCompletionDoesNotCorruptNextWorldAndMultipleMealsRunSerially()
    {
        var host = new FakeRefundHost();
        var gate = new TaskCompletionSource<CostReceipt>();
        host.OnRefund = (_, _, _) => gate.Task;
        var refunds = new WildRefunds(host);
        var era0 = refunds.Era;

        // Two meals for the same player: second waits while first is in flight.
        refunds.Meal(PaidTake(), 1, Apple, AnnKey, era0).GiveBack();
        refunds.Meal(PaidTake(), 1, Apple, AnnKey, era0).GiveBack();
        Assert.Single(host.RefundCalls);
        Assert.Equal(2, refunds.PendingCount);

        // World ends while first refund is in flight; late completion is ignored.
        refunds.Reset();
        host.SavedBook = new HerdBook(new WildRecord { World = 6 });
        gate.SetResult(Refused(Apple, CostRefusal.NoRoom));
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook.Record.Owed);

        // GiveBack from an older world era warns and never touches the new world.
        refunds.Meal(PaidTake(), 1, Apple, AnnKey, era0).GiveBack();
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook.Record.Owed);
        Assert.Contains(host.Warnings, w => w.Contains("world ended", StringComparison.Ordinal));
    }

    [Fact]
    public void TransientExceptionAndAccountOnlyCharacterAndCorruptRecordsAreHandledCleanly()
    {
        var validId = Guid.NewGuid();
        var host = new FakeRefundHost
        {
            SavedBook = new HerdBook(new WildRecord
            {
                World = 5,
                Owed =
                [
                    null!,
                    new OwedMealRecord { Id = Guid.Empty, Owner = AnnKey.Text, Item = Apple, Count = 1 },
                    new OwedMealRecord { Id = Guid.NewGuid(), Owner = "not-a-key", Item = Apple, Count = 1 },
                    new OwedMealRecord { Id = validId, Owner = AccountOnlyKey.Text, Item = Apple, Count = 1 },
                    new OwedMealRecord { Id = validId, Owner = AccountOnlyKey.Text, Item = Apple, Count = 1 },
                ],
            }),
        };
        host.Online[AccountOnlyKey] = (Ann2, AnnRef2);
        var fails = true;
        host.OnGive = (_, item, count, id) => fails
            ? throw new KilnUnavailableException("items.costs.exact")
            : Task.FromResult(Committed(item.Value, count, id));
        var refunds = new WildRefunds(host);

        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(1, refunds.PendingCount);
        Assert.Single(host.SavedBook.Record.Owed!);
        Assert.Single(host.Warnings);

        fails = false;
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(host.SavedBook.Record.Owed);
    }

    [Fact]
    public void UnidentifiedPlayerStillRetriesWhileSessionLivesAndStopsWhenGone()
    {
        var host = new FakeRefundHost();
        var full = true;
        host.OnRefund = (paid, id, holder) =>
        {
            Assert.Null(holder);
            return Task.FromResult(full ? Refused(paid.Item.Value, CostRefusal.NoRoom) : Committed(paid.Item.Value, paid.Taken, id));
        };
        var refunds = new WildRefunds(host);

        refunds.Meal(PaidTake(), 1, Apple, CharacterKey.None, refunds.Era).GiveBack();
        Assert.Equal(1, refunds.PendingCount);
        Assert.Null(host.SavedBook!.Record.Owed);

        full = false;
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Equal(2, host.RefundCalls.Count);

        // If the session is gone with no character id, it logs and stops cleanly.
        full = true;
        refunds.Meal(PaidTake(), 1, Apple, CharacterKey.None, refunds.Era).GiveBack();
        host.AliveRefs.Clear();
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Contains(host.Warnings, w => w.Contains("no character id", StringComparison.Ordinal));
    }

    /// <summary>End-to-end with Feeding: offering the last item, then filling the slot before the animal starts, keeps the meal owed until room opens and never falsely logs that it was already back.</summary>
    [Fact]
    public void FeedingRefusedRefundStaysOwedAndNeverLogsItWasAlreadyBack()
    {
        var wild = new FakeWild();
        var refundHost = new FakeRefundHost();
        var full = true;
        refundHost.OnRefund = (paid, id, _) => Task.FromResult(full
            ? Refused(paid.Item.Value, CostRefusal.NoRoom, "slot filled")
            : Committed(paid.Item.Value, paid.Taken, id));
        var refunds = new WildRefunds(refundHost);

        wild.Players[Ann1] = new WildVisitor(Ann1, Ann1.Value, new(100, 0, 50));
        wild.World.Places[Ann1] = new(100, 0, 50);
        wild.Pantry = () => Task.FromResult<WildMeal?>(refunds.Meal(PaidTake(), 1, Apple, AnnKey, refunds.Era));

        var how = new MealLife(MountPart.File("somebody", _ => """{"key": "somebody", "meal": {"clip": "feed", "stands": [0, 2], "gives": 1, "lasts": 3, "reaches": 2}}""")["meal"]);
        var feeding = new Feeding(wild, wild.World, wild.Players[Ann1], Mounts.Default, Mounts.Default.Wild!, how);
        _ = feeding.Asks();
        Assert.Equal(Fed.Ready, feeding.Is);

        // Animal flees before beginning: Feeding.Ends calls GiveBack, Kiln refuses with NoRoom.
        feeding.Ends();
        Assert.DoesNotContain(wild.Infos, line => line.Contains("food back", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, refunds.PendingCount);
        Assert.Single(refundHost.SavedBook!.Record.Owed!);
        Assert.Contains("NoRoom", Assert.Single(refundHost.Warnings));

        // Free a slot: owed meal comes back and is cleared.
        full = false;
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(refundHost.SavedBook.Record.Owed);
    }

    /// <summary>End-to-end with WildHerds: while payment is pending, the animal flees or the feeder disconnects; a refused refund stays owed until the feeder has room or reconnects.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WildHerdsRefusedRefundStaysOwedUntilReturned(bool disconnects)
    {
        var wild = new FakeWild();
        wild.Settings.Taming.WildHerds = WildHerdsAmount.Many;
        var plan = HerdPlan.Of(5, new(3, 3));
        var home = plan.Spots().First();
        for (var x = 0; x < 7; x++)
            for (var z = 0; z < 7; z++) wild.Notes.Nothing(new(x, z), 1);
        wild.Notes.Found(plan.Square, new(home.X, 0, home.Z), 1, 1);
        var herds = new WildHerds(wild, wild.World, null!);
        wild.World.Characters[Ann1] = AnnKey;
        wild.Players[Ann1] = new WildVisitor(Ann1, Ann1.Value, new(home.X, 0, home.Z + 100));
        wild.World.Places[Ann1] = new(home.X, 0, home.Z + 100);
        ulong step = 0;
        void Run(double seconds)
        {
            for (var t = 0.0; t < seconds; t += 1 / 30.0)
            {
                herds.Tick(new SaddleTick(++step, 1 / 30.0));
                wild.Obey(1 / 30.0);
            }
        }
        Run(4);
        var horse = Assert.Single(herds.Herds).Horses[0];
        var beside = Flat.Of(horse.At).Along(horse.Yaw + 90, 2.4);
        wild.Players[Ann1] = new WildVisitor(Ann1, Ann1.Value, new(beside.X, 0, beside.Z));
        wild.World.Places[Ann1] = new(beside.X, 0, beside.Z);
        for (var i = 0; i < 600 && !(wild.Prompts.TryGetValue(horse.Body, out var p) && p.Key == "prompt/feed"); i++) Run(1 / 30.0);
        Assert.Equal("prompt/feed", wild.Prompts[horse.Body].Key);

        var refundHost = new FakeRefundHost();
        var full = !disconnects;
        refundHost.OnRefund = (paid, id, holder) => Task.FromResult(full
            ? Refused(paid.Item.Value, CostRefusal.NoRoom, "slot filled")
            : Committed(paid.Item.Value, paid.Taken, id));
        var refunds = new WildRefunds(refundHost);
        wild.Bag = new();
        wild.Prompts[horse.Body].Accept(Ann1);

        if (disconnects)
        {
            wild.Players.Remove(Ann1);
            refundHost.Online.Clear();
        }
        else herds.MayBeHit(horse.Body, new EntityId(17));

        wild.Bag.SetResult(refunds.Meal(PaidTake(), 1, Apple, AnnKey, refunds.Era));
        Assert.Equal(1, refunds.PendingCount);
        Assert.Single(refundHost.SavedBook!.Record.Owed!);
        Assert.Equal(0, horse.Bond.Trust);

        if (disconnects) refundHost.Online[AnnKey] = (Ann2, AnnRef2);
        else full = false;
        refunds.Tick(WildRefunds.RetryEvery);
        Assert.Equal(0, refunds.PendingCount);
        Assert.Null(refundHost.SavedBook.Record.Owed);
        Assert.Equal(disconnects ? AnnRef2 : AnnRef1, refundHost.RefundCalls[^1].Holder);
    }
}
