using System;
using System.Collections.Generic;

namespace StockNotice
{
    public class TradeLedger
    {
        private readonly TradeBook _book;
        private readonly object _sync = new object();

        public TradeLedger(TradeBook book)
        {
            _book = book == null ? new TradeBook() : book;
            _book.Normalize();
        }

        public TradeBook Book
        {
            get { return _book; }
        }

        public object SyncRoot
        {
            get { return _sync; }
        }

        public TradeBatch GetBatch(string batchId)
        {
            lock (_sync) return FindBatch(batchId);
        }

        public TradeTransaction GetTransaction(string transactionId)
        {
            lock (_sync) return FindTransaction(transactionId);
        }

        public List<TradeBatch> GetOpenBatches()
        {
            lock (_sync)
            {
                List<TradeBatch> result = new List<TradeBatch>();
                for (int i = 0; i < _book.Batches.Count; i++)
                {
                    TradeBatch batch = _book.Batches[i];
                    if (batch != null && batch.RemainingQuantity > 0) result.Add(batch);
                }
                return result;
            }
        }

        public List<TradeBatch> GetSellableBatches(string stockId, DateTime tradeDate)
        {
            lock (_sync)
            {
                List<TradeBatch> result = new List<TradeBatch>();
                for (int i = 0; i < _book.Batches.Count; i++)
                {
                    TradeBatch batch = _book.Batches[i];
                    if (batch == null || batch.RemainingQuantity <= 0) continue;
                    if (!string.IsNullOrEmpty(stockId)
                        && !string.Equals(batch.StockId, stockId, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    DateTime earliest = TradingCalendar.GetNextTradingDay(batch.BoughtAt.Date);
                    if (earliest == DateTime.MinValue) earliest = batch.BoughtAt.Date.AddDays(1);
                    if (tradeDate.Date >= earliest) result.Add(batch);
                }
                return result;
            }
        }

        public bool ReconcileStock(
            string code,
            string market,
            string stockId,
            string name)
        {
            bool changed = false;
            for (int i = 0; i < _book.Batches.Count; i++)
            {
                TradeBatch batch = _book.Batches[i];
                if (batch == null
                    || !string.Equals(batch.Code, code, StringComparison.Ordinal)
                    || !string.Equals(batch.Market, market, StringComparison.Ordinal))
                {
                    continue;
                }
                if (!string.Equals(batch.StockId, stockId, StringComparison.Ordinal)
                    || (!string.IsNullOrEmpty(name)
                        && !string.Equals(batch.Name, name, StringComparison.Ordinal)))
                {
                    batch.StockId = stockId;
                    if (!string.IsNullOrEmpty(name)) batch.Name = name;
                    changed = true;
                }
            }

            for (int i = 0; i < _book.Transactions.Count; i++)
            {
                TradeTransaction item = _book.Transactions[i];
                if (item == null
                    || !string.Equals(item.Code, code, StringComparison.Ordinal)
                    || !string.Equals(item.Market, market, StringComparison.Ordinal))
                {
                    continue;
                }
                if (!string.Equals(item.StockId, stockId, StringComparison.Ordinal)
                    || (!string.IsNullOrEmpty(name)
                        && !string.Equals(item.Name, name, StringComparison.Ordinal)))
                {
                    item.StockId = stockId;
                    if (!string.IsNullOrEmpty(name)) item.Name = name;
                    changed = true;
                }
            }
            if (changed) _book.UpdatedAt = DateTime.Now;
            return changed;
        }

        public TradeOperationResult AddBuy(TradeExecution execution, decimal targetPercent)
        {
            return AddBuy(execution, targetPercent, null);
        }

        public TradeOperationResult AddBuy(
            TradeExecution execution,
            decimal targetPercent,
            string rebuyTargetId)
        {
            string error;
            if (!ValidateExecution(execution, out error)) return TradeOperationResult.Fail(error);
            if (targetPercent <= 0m) return TradeOperationResult.Fail("目标涨幅必须大于 0。");
            if (execution.Quantity % 100 != 0)
            {
                return TradeOperationResult.Fail("A 股买入数量必须是 100 股的整数倍。");
            }

            TradeBatch batch = CreateBatch(execution, targetPercent, TradeKinds.Buy);
            TradeTransaction transaction = CreateTransaction(execution, TradeKinds.Buy, batch.Id);
            if (!string.IsNullOrEmpty(rebuyTargetId))
            {
                RebuyTarget target = FindRebuyTarget(rebuyTargetId);
                if (target == null) return TradeOperationResult.Fail("找不到待回补目标。");
                if (!string.Equals(target.StockId, execution.StockId, StringComparison.Ordinal))
                {
                    return TradeOperationResult.Fail("回补目标与买入股票不一致。");
                }
                if (!target.Enabled || target.RemainingQuantity <= 0)
                {
                    return TradeOperationResult.Fail("该回补目标已经完成或已关闭。");
                }

                int applied = Math.Min(execution.Quantity, target.RemainingQuantity);
                target.RemainingQuantity -= applied;
                transaction.RebuyTargetId = target.Id;
                transaction.RebuyAppliedQuantity = applied;
            }

            _book.Batches.Add(batch);
            _book.Transactions.Add(transaction);
            _book.UpdatedAt = DateTime.Now;
            return Success(batch, transaction);
        }

        public TradeOperationResult AddOpeningPosition(
            TradeExecution execution,
            decimal targetPercent)
        {
            string error;
            if (!ValidateExecution(execution, out error)) return TradeOperationResult.Fail(error);
            if (targetPercent <= 0m) return TradeOperationResult.Fail("目标涨幅必须大于 0。");

            TradeBatch batch = CreateBatch(execution, targetPercent, TradeKinds.Opening);
            return AddBatchAndTransaction(execution, batch, TradeKinds.Opening);
        }

        public TradeOperationResult AddSell(string batchId, TradeExecution execution)
        {
            return AddSell(batchId, execution, false, 0m);
        }

        public TradeOperationResult AddSell(
            string batchId,
            TradeExecution execution,
            bool enableRebuyTarget,
            decimal rebuyTargetPercent)
        {
            string error;
            if (!ValidateExecution(execution, out error)) return TradeOperationResult.Fail(error);
            if (enableRebuyTarget
                && (rebuyTargetPercent <= 0m || rebuyTargetPercent >= 100m))
            {
                return TradeOperationResult.Fail("回补目标跌幅必须在 0% 和 100% 之间。");
            }

            TradeBatch batch = FindBatch(batchId);
            if (batch == null) return TradeOperationResult.Fail("找不到对应的买入批次。");
            if (batch.RemainingQuantity <= 0) return TradeOperationResult.Fail("该买入批次已经全部卖出。");
            DateTime earliestSellDate = TradingCalendar.GetNextTradingDay(batch.BoughtAt.Date);
            if (earliestSellDate == DateTime.MinValue)
            {
                earliestSellDate = batch.BoughtAt.Date.AddDays(1);
            }
            if (execution.TradedAt.Date < earliestSellDate)
            {
                return TradeOperationResult.Fail(
                    "A 股实行 T+1，最早可在 "
                    + earliestSellDate.ToString("yyyy-MM-dd")
                    + " 卖出该批次。");
            }
            if (execution.Quantity > batch.RemainingQuantity)
            {
                return TradeOperationResult.Fail(
                    "卖出数量不能超过该批次的剩余数量 "
                    + batch.RemainingQuantity.ToString()
                    + " 股。");
            }
            if (execution.Quantity % 100 != 0
                && execution.Quantity != batch.RemainingQuantity)
            {
                return TradeOperationResult.Fail(
                    "部分卖出必须是 100 股的整数倍；零股只能一次清掉该批次剩余数量。");
            }

            execution.StockId = batch.StockId;
            execution.Code = batch.Code;
            execution.Market = batch.Market;
            execution.Name = batch.Name;

            TradeTransaction transaction = CreateTransaction(
                execution,
                TradeKinds.Sell,
                batch.Id);
            RebuyTarget rebuyTarget = null;
            if (enableRebuyTarget)
            {
                rebuyTarget = new RebuyTarget();
                rebuyTarget.SellTransactionId = transaction.Id;
                rebuyTarget.StockId = batch.StockId;
                rebuyTarget.Code = batch.Code;
                rebuyTarget.Market = batch.Market;
                rebuyTarget.Name = batch.Name;
                rebuyTarget.SellPrice = execution.Price;
                rebuyTarget.SoldQuantity = execution.Quantity;
                rebuyTarget.RemainingQuantity = execution.Quantity;
                rebuyTarget.TargetPercent = rebuyTargetPercent;
                rebuyTarget.TargetPrice =
                    execution.Price * (1m - rebuyTargetPercent / 100m);
                rebuyTarget.SoldAt = execution.TradedAt;
                _book.RebuyTargets.Add(rebuyTarget);
            }
            batch.RemainingQuantity -= execution.Quantity;
            _book.Transactions.Add(transaction);
            _book.UpdatedAt = DateTime.Now;

            TradeOperationResult result = new TradeOperationResult();
            result.Success = true;
            result.Batch = batch;
            result.Transaction = transaction;
            return result;
        }

        public List<RebuyTarget> GetOpenRebuyTargets()
        {
            lock (_sync)
            {
                List<RebuyTarget> result = new List<RebuyTarget>();
                for (int i = 0; i < _book.RebuyTargets.Count; i++)
                {
                    RebuyTarget target = _book.RebuyTargets[i];
                    if (target != null
                        && target.Enabled
                        && target.RemainingQuantity > 0)
                    {
                        result.Add(target);
                    }
                }
                return result;
            }
        }

        public RebuyTarget GetRebuyTarget(string targetId)
        {
            lock (_sync) return FindRebuyTarget(targetId);
        }

        public RebuyTarget GetRebuyTargetForSell(string sellTransactionId)
        {
            lock (_sync) return FindRebuyTargetForSell(sellTransactionId);
        }

        public TradeOperationResult UpdateBuy(
            string transactionId,
            TradeExecution execution,
            decimal targetPercent)
        {
            string error;
            if (!ValidateExecution(execution, out error)) return TradeOperationResult.Fail(error);
            if (targetPercent <= 0m) return TradeOperationResult.Fail("目标涨幅必须大于 0。");

            TradeTransaction transaction = FindTransaction(transactionId);
            if (transaction == null) return TradeOperationResult.Fail("找不到要修改的买入记录。");
            if (transaction.Kind == TradeKinds.Sell)
            {
                return TradeOperationResult.Fail("该记录是卖出记录，不能按买入记录修改。");
            }

            TradeBatch batch = FindBatch(transaction.BatchId);
            if (batch == null) return TradeOperationResult.Fail("买入记录对应的批次不存在。");
            if (!string.Equals(execution.StockId, batch.StockId, StringComparison.Ordinal))
            {
                return TradeOperationResult.Fail("已有交易记录不能更换股票。");
            }
            if (transaction.Kind == TradeKinds.Buy && execution.Quantity % 100 != 0)
            {
                return TradeOperationResult.Fail("A 股买入数量必须是 100 股的整数倍。");
            }

            int soldQuantity = Math.Max(0, batch.BuyQuantity - batch.RemainingQuantity);
            if (execution.Quantity < soldQuantity)
            {
                return TradeOperationResult.Fail(
                    "买入数量不能小于该批次已经卖出的 "
                    + soldQuantity.ToString()
                    + " 股。");
            }

            DateTime earliestSellDate = TradingCalendar.GetNextTradingDay(execution.TradedAt.Date);
            if (earliestSellDate == DateTime.MinValue)
            {
                earliestSellDate = execution.TradedAt.Date.AddDays(1);
            }
            for (int i = 0; i < _book.Transactions.Count; i++)
            {
                TradeTransaction other = _book.Transactions[i];
                if (other != null
                    && other.Kind == TradeKinds.Sell
                    && string.Equals(other.BatchId, batch.Id, StringComparison.Ordinal)
                    && other.TradedAt.Date < earliestSellDate)
                {
                    return TradeOperationResult.Fail("修改后的买入日期会早于已有卖出记录，触发 T+1 冲突。");
                }
            }

            RebuyTarget linkedTarget = string.IsNullOrEmpty(transaction.RebuyTargetId)
                ? null
                : FindRebuyTarget(transaction.RebuyTargetId);
            if (linkedTarget != null)
            {
                int available = linkedTarget.RemainingQuantity
                    + transaction.RebuyAppliedQuantity;
                int applied = Math.Min(execution.Quantity, available);
                linkedTarget.RemainingQuantity = available - applied;
                transaction.RebuyAppliedQuantity = applied;
                ResetRebuyReminder(linkedTarget);
            }
            UpdateTransactionFields(transaction, execution);
            batch.BuyPrice = execution.Price;
            batch.BuyQuantity = execution.Quantity;
            batch.RemainingQuantity = execution.Quantity - soldQuantity;
            batch.TargetPercent = targetPercent;
            batch.BoughtAt = execution.TradedAt;
            batch.Name = execution.Name;
            ResetReminder(batch);
            _book.UpdatedAt = DateTime.Now;
            return Success(batch, transaction);
        }

        public TradeOperationResult UpdateBuyWithRebuyTarget(
            string transactionId,
            TradeExecution execution,
            decimal targetPercent,
            string rebuyTargetId)
        {
            TradeTransaction transaction = FindTransaction(transactionId);
            if (transaction == null || transaction.Kind == TradeKinds.Sell)
            {
                return TradeOperationResult.Fail("找不到要修改的买入记录。");
            }
            RebuyTarget previousTarget = string.IsNullOrEmpty(transaction.RebuyTargetId)
                ? null
                : FindRebuyTarget(transaction.RebuyTargetId);
            int previousApplied = transaction.RebuyAppliedQuantity;

            RebuyTarget requestedTarget = null;
            if (!string.IsNullOrEmpty(rebuyTargetId))
            {
                requestedTarget = FindRebuyTarget(rebuyTargetId);
                if (requestedTarget == null)
                {
                    return TradeOperationResult.Fail("找不到待回补目标。");
                }
                if (!string.Equals(
                    requestedTarget.StockId,
                    execution.StockId,
                    StringComparison.Ordinal))
                {
                    return TradeOperationResult.Fail("回补目标与买入股票不一致。");
                }
                bool alreadyLinked = string.Equals(
                    transaction.RebuyTargetId,
                    requestedTarget.Id,
                    StringComparison.Ordinal);
                if ((!requestedTarget.Enabled || requestedTarget.RemainingQuantity <= 0)
                    && !alreadyLinked)
                {
                    return TradeOperationResult.Fail("该回补目标已经完成或已关闭。");
                }
            }

            RestoreRebuyApplication(transaction);
            TradeOperationResult result = UpdateBuy(transactionId, execution, targetPercent);
            if (!result.Success)
            {
                if (previousTarget != null && previousApplied > 0)
                {
                    previousTarget.RemainingQuantity = Math.Max(
                        0,
                        previousTarget.RemainingQuantity - previousApplied);
                    transaction.RebuyTargetId = previousTarget.Id;
                    transaction.RebuyAppliedQuantity = previousApplied;
                }
                return result;
            }

            if (requestedTarget != null)
            {
                int applied = Math.Min(execution.Quantity, requestedTarget.RemainingQuantity);
                requestedTarget.RemainingQuantity -= applied;
                transaction.RebuyTargetId = requestedTarget.Id;
                transaction.RebuyAppliedQuantity = applied;
                ResetRebuyReminder(requestedTarget);
            }
            _book.UpdatedAt = DateTime.Now;
            return result;
        }

        public TradeOperationResult UpdateSell(
            string transactionId,
            string batchId,
            TradeExecution execution)
        {
            return UpdateSell(transactionId, batchId, execution, false, 0m);
        }

        public TradeOperationResult UpdateSell(
            string transactionId,
            string batchId,
            TradeExecution execution,
            bool enableRebuyTarget,
            decimal rebuyTargetPercent)
        {
            string error;
            if (!ValidateExecution(execution, out error)) return TradeOperationResult.Fail(error);
            if (enableRebuyTarget
                && (rebuyTargetPercent <= 0m || rebuyTargetPercent >= 100m))
            {
                return TradeOperationResult.Fail("回补目标跌幅必须在 0% 和 100% 之间。");
            }

            TradeTransaction transaction = FindTransaction(transactionId);
            if (transaction == null || transaction.Kind != TradeKinds.Sell)
            {
                return TradeOperationResult.Fail("找不到要修改的卖出记录。");
            }

            TradeBatch oldBatch = FindBatch(transaction.BatchId);
            TradeBatch newBatch = FindBatch(batchId);
            if (oldBatch == null || newBatch == null)
            {
                return TradeOperationResult.Fail("卖出记录对应的买入批次不存在。");
            }
            RebuyTarget rebuyTarget = FindRebuyTargetForSell(transaction.Id);
            int boughtBack = rebuyTarget == null
                ? 0
                : Math.Max(0, rebuyTarget.SoldQuantity - rebuyTarget.RemainingQuantity);
            if (execution.Quantity < boughtBack)
            {
                return TradeOperationResult.Fail(
                    "卖出数量不能小于该回补目标已经买回的 "
                    + boughtBack.ToString() + " 股。");
            }
            if (!string.Equals(newBatch.StockId, oldBatch.StockId, StringComparison.Ordinal))
            {
                return TradeOperationResult.Fail("卖出记录只能改到同一股票的买入批次。");
            }

            DateTime earliestSellDate = TradingCalendar.GetNextTradingDay(newBatch.BoughtAt.Date);
            if (earliestSellDate == DateTime.MinValue)
            {
                earliestSellDate = newBatch.BoughtAt.Date.AddDays(1);
            }
            if (execution.TradedAt.Date < earliestSellDate)
            {
                return TradeOperationResult.Fail(
                    "修改后的卖出日期早于该批次的 T+1 可卖日期 "
                    + earliestSellDate.ToString("yyyy-MM-dd")
                    + "。");
            }

            int available = newBatch.RemainingQuantity;
            if (string.Equals(oldBatch.Id, newBatch.Id, StringComparison.Ordinal))
            {
                available += transaction.Quantity;
            }
            if (execution.Quantity > available)
            {
                return TradeOperationResult.Fail(
                    "卖出数量不能超过该批次的剩余数量 "
                    + available.ToString()
                    + " 股。");
            }
            if (execution.Quantity % 100 != 0 && execution.Quantity != available)
            {
                return TradeOperationResult.Fail(
                    "部分卖出必须是 100 股的整数倍；零股只能一次清掉该批次剩余数量。");
            }

            if (!string.Equals(oldBatch.Id, newBatch.Id, StringComparison.Ordinal))
            {
                oldBatch.RemainingQuantity += transaction.Quantity;
                newBatch.RemainingQuantity -= execution.Quantity;
                transaction.BatchId = newBatch.Id;
            }
            else
            {
                newBatch.RemainingQuantity = available - execution.Quantity;
            }

            execution.StockId = newBatch.StockId;
            execution.Code = newBatch.Code;
            execution.Market = newBatch.Market;
            execution.Name = newBatch.Name;
            UpdateTransactionFields(transaction, execution);
            if (enableRebuyTarget)
            {
                if (rebuyTarget == null)
                {
                    rebuyTarget = new RebuyTarget();
                    rebuyTarget.SellTransactionId = transaction.Id;
                    rebuyTarget.StockId = newBatch.StockId;
                    rebuyTarget.Code = newBatch.Code;
                    rebuyTarget.Market = newBatch.Market;
                    rebuyTarget.Name = newBatch.Name;
                    _book.RebuyTargets.Add(rebuyTarget);
                }
                rebuyTarget.SellPrice = execution.Price;
                rebuyTarget.SoldQuantity = execution.Quantity;
                rebuyTarget.RemainingQuantity = execution.Quantity - boughtBack;
                rebuyTarget.TargetPercent = rebuyTargetPercent;
                rebuyTarget.TargetPrice =
                    execution.Price * (1m - rebuyTargetPercent / 100m);
                rebuyTarget.SoldAt = execution.TradedAt;
                rebuyTarget.Enabled = true;
                ResetRebuyReminder(rebuyTarget);
            }
            else if (rebuyTarget != null)
            {
                rebuyTarget.Enabled = false;
            }
            ResetReminder(oldBatch);
            if (!string.Equals(oldBatch.Id, newBatch.Id, StringComparison.Ordinal))
            {
                ResetReminder(newBatch);
            }
            _book.UpdatedAt = DateTime.Now;
            return Success(newBatch, transaction);
        }

        public decimal GetRealizedProfit(string batchId)
        {
            lock (_sync)
            {
                TradeBatch batch = FindBatch(batchId);
                if (batch == null) return 0m;

                decimal profit = 0m;
                for (int i = 0; i < _book.Transactions.Count; i++)
                {
                    TradeTransaction item = _book.Transactions[i];
                    if (item == null
                        || item.Kind != TradeKinds.Sell
                        || !string.Equals(item.BatchId, batchId, StringComparison.Ordinal))
                    {
                        continue;
                    }
                    profit += (item.Price - batch.BuyPrice) * item.Quantity;
                }
                return profit;
            }
        }

        public TradeOperationResult DeleteTransaction(string transactionId)
        {
            TradeTransaction item = FindTransaction(transactionId);
            if (item == null) return TradeOperationResult.Fail("找不到要删除的交易记录。");

            if (item.Kind == TradeKinds.Sell)
            {
                TradeBatch batch = FindBatch(item.BatchId);
                if (batch == null) return TradeOperationResult.Fail("卖出记录对应的买入批次不存在。");
                RebuyTarget rebuyTarget = FindRebuyTargetForSell(item.Id);
                if (rebuyTarget != null
                    && rebuyTarget.RemainingQuantity < rebuyTarget.SoldQuantity)
                {
                    return TradeOperationResult.Fail(
                        "该卖出记录的回补目标已经买回部分股票，不能直接删除。");
                }
                batch.RemainingQuantity += item.Quantity;
                if (batch.RemainingQuantity > batch.BuyQuantity)
                {
                    batch.RemainingQuantity = batch.BuyQuantity;
                }
                ResetReminder(batch);
                if (rebuyTarget != null) _book.RebuyTargets.Remove(rebuyTarget);
                _book.Transactions.Remove(item);
                _book.UpdatedAt = DateTime.Now;
                return Success(batch, item);
            }

            for (int i = 0; i < _book.Transactions.Count; i++)
            {
                TradeTransaction other = _book.Transactions[i];
                if (other != null
                    && other.Kind == TradeKinds.Sell
                    && string.Equals(other.BatchId, item.BatchId, StringComparison.Ordinal))
                {
                    return TradeOperationResult.Fail("该买入批次已有卖出记录，不能直接删除。");
                }
            }

            TradeBatch ownedBatch = FindBatch(item.BatchId);
            RebuyTarget linkedRebuy = string.IsNullOrEmpty(item.RebuyTargetId)
                ? null
                : FindRebuyTarget(item.RebuyTargetId);
            if (linkedRebuy != null)
            {
                linkedRebuy.RemainingQuantity += item.RebuyAppliedQuantity;
                if (linkedRebuy.RemainingQuantity > linkedRebuy.SoldQuantity)
                {
                    linkedRebuy.RemainingQuantity = linkedRebuy.SoldQuantity;
                }
                ResetRebuyReminder(linkedRebuy);
            }
            _book.Transactions.Remove(item);
            if (ownedBatch != null) _book.Batches.Remove(ownedBatch);
            _book.UpdatedAt = DateTime.Now;
            return Success(ownedBatch, item);
        }

        private TradeBatch FindBatch(string batchId)
        {
            for (int i = 0; i < _book.Batches.Count; i++)
            {
                TradeBatch batch = _book.Batches[i];
                if (batch != null && string.Equals(batch.Id, batchId, StringComparison.Ordinal))
                {
                    return batch;
                }
            }
            return null;
        }

        private TradeTransaction FindTransaction(string transactionId)
        {
            for (int i = 0; i < _book.Transactions.Count; i++)
            {
                TradeTransaction item = _book.Transactions[i];
                if (item != null
                    && string.Equals(item.Id, transactionId, StringComparison.Ordinal))
                {
                    return item;
                }
            }
            return null;
        }

        private RebuyTarget FindRebuyTarget(string targetId)
        {
            for (int i = 0; i < _book.RebuyTargets.Count; i++)
            {
                RebuyTarget target = _book.RebuyTargets[i];
                if (target != null
                    && string.Equals(target.Id, targetId, StringComparison.Ordinal))
                {
                    return target;
                }
            }
            return null;
        }

        private RebuyTarget FindRebuyTargetForSell(string sellTransactionId)
        {
            for (int i = 0; i < _book.RebuyTargets.Count; i++)
            {
                RebuyTarget target = _book.RebuyTargets[i];
                if (target != null
                    && string.Equals(
                        target.SellTransactionId,
                        sellTransactionId,
                        StringComparison.Ordinal))
                {
                    return target;
                }
            }
            return null;
        }

        private void RestoreRebuyApplication(TradeTransaction transaction)
        {
            if (transaction == null || string.IsNullOrEmpty(transaction.RebuyTargetId))
            {
                return;
            }
            RebuyTarget target = FindRebuyTarget(transaction.RebuyTargetId);
            if (target != null)
            {
                target.RemainingQuantity += transaction.RebuyAppliedQuantity;
                if (target.RemainingQuantity > target.SoldQuantity)
                {
                    target.RemainingQuantity = target.SoldQuantity;
                }
                target.Enabled = true;
                ResetRebuyReminder(target);
            }
            transaction.RebuyTargetId = string.Empty;
            transaction.RebuyAppliedQuantity = 0;
        }

        private TradeOperationResult AddBatchAndTransaction(
            TradeExecution execution,
            TradeBatch batch,
            string kind)
        {
            TradeTransaction transaction = CreateTransaction(execution, kind, batch.Id);
            _book.Batches.Add(batch);
            _book.Transactions.Add(transaction);
            _book.UpdatedAt = DateTime.Now;

            return Success(batch, transaction);
        }

        private static TradeOperationResult Success(
            TradeBatch batch,
            TradeTransaction transaction)
        {
            TradeOperationResult result = new TradeOperationResult();
            result.Success = true;
            result.Batch = batch;
            result.Transaction = transaction;
            return result;
        }

        private static TradeBatch CreateBatch(
            TradeExecution execution,
            decimal targetPercent,
            string source)
        {
            TradeBatch batch = new TradeBatch();
            batch.StockId = execution.StockId;
            batch.Code = execution.Code;
            batch.Market = execution.Market;
            batch.Name = execution.Name;
            batch.BuyPrice = execution.Price;
            batch.BuyQuantity = execution.Quantity;
            batch.RemainingQuantity = execution.Quantity;
            batch.TargetPercent = targetPercent;
            batch.BoughtAt = execution.TradedAt;
            batch.Source = source;
            return batch;
        }

        private static TradeTransaction CreateTransaction(
            TradeExecution execution,
            string kind,
            string batchId)
        {
            TradeTransaction transaction = new TradeTransaction();
            transaction.Kind = kind;
            transaction.BatchId = batchId;
            transaction.StockId = execution.StockId;
            transaction.Code = execution.Code;
            transaction.Market = execution.Market;
            transaction.Name = execution.Name;
            transaction.Price = execution.Price;
            transaction.Quantity = execution.Quantity;
            transaction.Amount = execution.Price * execution.Quantity;
            transaction.Fee = execution.Fee;
            transaction.TradedAt = execution.TradedAt;
            transaction.Note = execution.Note == null ? string.Empty : execution.Note;
            return transaction;
        }

        private static void UpdateTransactionFields(
            TradeTransaction transaction,
            TradeExecution execution)
        {
            transaction.StockId = execution.StockId;
            transaction.Code = execution.Code;
            transaction.Market = execution.Market;
            transaction.Name = execution.Name;
            transaction.Price = execution.Price;
            transaction.Quantity = execution.Quantity;
            transaction.Amount = execution.Price * execution.Quantity;
            transaction.Fee = execution.Fee;
            transaction.TradedAt = execution.TradedAt;
            transaction.Note = execution.Note == null ? string.Empty : execution.Note;
        }

        private static void ResetReminder(TradeBatch batch)
        {
            if (batch == null) return;
            batch.LastReminderDate = string.Empty;
            batch.LastReminderAt = DateTime.MinValue;
        }

        private static void ResetRebuyReminder(RebuyTarget target)
        {
            if (target == null) return;
            target.LastReminderDate = string.Empty;
            target.LastReminderAt = DateTime.MinValue;
        }

        private static bool ValidateExecution(TradeExecution execution, out string error)
        {
            error = string.Empty;
            if (execution == null)
            {
                error = "交易内容不能为空。";
                return false;
            }
            if (string.IsNullOrEmpty(execution.StockId) || string.IsNullOrEmpty(execution.Code))
            {
                error = "请先识别股票。";
                return false;
            }
            if (execution.Price <= 0m)
            {
                error = "成交价格必须大于 0。";
                return false;
            }
            if (execution.Quantity <= 0)
            {
                error = "成交数量必须大于 0。";
                return false;
            }
            if (execution.Fee < 0m)
            {
                error = "费用不能小于 0。";
                return false;
            }
            return true;
        }
    }
}
