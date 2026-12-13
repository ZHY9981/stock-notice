using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace StockNotice
{
    public static class TradeKinds
    {
        public const string Buy = "buy";
        public const string Opening = "opening";
        public const string Sell = "sell";

        public static string Display(string kind)
        {
            if (kind == Buy) return "买入";
            if (kind == Opening) return "期初持仓";
            if (kind == Sell) return "卖出";
            return kind;
        }
    }

    public class TradeExecution
    {
        public string StockId { get; set; }
        public string Code { get; set; }
        public string Market { get; set; }
        public string Name { get; set; }
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public decimal Fee { get; set; }
        public DateTime TradedAt { get; set; }
        public string Note { get; set; }

        public TradeExecution()
        {
            StockId = string.Empty;
            Code = string.Empty;
            Market = MarketNames.Shanghai;
            Name = string.Empty;
            Fee = 0m;
            TradedAt = DateTime.Now;
            Note = string.Empty;
        }

        public static TradeExecution Buy(
            string stockId,
            string code,
            string market,
            string name,
            decimal price,
            int quantity,
            decimal fee,
            DateTime tradedAt)
        {
            TradeExecution execution = new TradeExecution();
            execution.StockId = stockId;
            execution.Code = code;
            execution.Market = market;
            execution.Name = name;
            execution.Price = price;
            execution.Quantity = quantity;
            execution.Fee = fee;
            execution.TradedAt = tradedAt;
            return execution;
        }
    }

    public class TradeBatch
    {
        public string Id { get; set; }
        public string StockId { get; set; }
        public string Code { get; set; }
        public string Market { get; set; }
        public string Name { get; set; }
        public decimal BuyPrice { get; set; }
        public int BuyQuantity { get; set; }
        public int RemainingQuantity { get; set; }
        public decimal TargetPercent { get; set; }
        [ScriptIgnore]
        public DateTime BoughtAt { get; set; }
        public string BoughtAtText { get; set; }
        public string Source { get; set; }
        public string LastReminderDate { get; set; }
        [ScriptIgnore]
        public DateTime LastReminderAt { get; set; }
        public string LastReminderAtText { get; set; }

        public TradeBatch()
        {
            Id = Guid.NewGuid().ToString("N");
            StockId = string.Empty;
            Code = string.Empty;
            Market = MarketNames.Shanghai;
            Name = string.Empty;
            Source = TradeKinds.Buy;
            TargetPercent = 2.0m;
            BoughtAt = DateTime.Now;
            LastReminderDate = string.Empty;
            LastReminderAt = DateTime.MinValue;
            BoughtAtText = string.Empty;
            LastReminderAtText = string.Empty;
        }

        public decimal TargetPrice
        {
            get { return BuyPrice * (1m + TargetPercent / 100m); }
        }
    }

    public class TradeTransaction
    {
        public string Id { get; set; }
        public string Kind { get; set; }
        public string BatchId { get; set; }
        public string StockId { get; set; }
        public string Code { get; set; }
        public string Market { get; set; }
        public string Name { get; set; }
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public decimal Amount { get; set; }
        public decimal Fee { get; set; }
        public string RebuyTargetId { get; set; }
        public int RebuyAppliedQuantity { get; set; }
        [ScriptIgnore]
        public DateTime TradedAt { get; set; }
        public string TradedAtText { get; set; }
        public string Note { get; set; }

        public TradeTransaction()
        {
            Id = Guid.NewGuid().ToString("N");
            Kind = TradeKinds.Buy;
            BatchId = string.Empty;
            StockId = string.Empty;
            Code = string.Empty;
            Market = MarketNames.Shanghai;
            Name = string.Empty;
            RebuyTargetId = string.Empty;
            RebuyAppliedQuantity = 0;
            TradedAt = DateTime.Now;
            TradedAtText = string.Empty;
            Note = string.Empty;
        }
    }

    public class RebuyTarget
    {
        public string Id { get; set; }
        public string SellTransactionId { get; set; }
        public string StockId { get; set; }
        public string Code { get; set; }
        public string Market { get; set; }
        public string Name { get; set; }
        public decimal SellPrice { get; set; }
        public int SoldQuantity { get; set; }
        public int RemainingQuantity { get; set; }
        public decimal TargetPercent { get; set; }
        public decimal TargetPrice { get; set; }
        public bool Enabled { get; set; }
        [ScriptIgnore]
        public DateTime SoldAt { get; set; }
        public string SoldAtText { get; set; }
        public string LastReminderDate { get; set; }
        [ScriptIgnore]
        public DateTime LastReminderAt { get; set; }
        public string LastReminderAtText { get; set; }

        public RebuyTarget()
        {
            Id = Guid.NewGuid().ToString("N");
            SellTransactionId = string.Empty;
            StockId = string.Empty;
            Code = string.Empty;
            Market = MarketNames.Shanghai;
            Name = string.Empty;
            TargetPercent = 3.0m;
            Enabled = true;
            SoldAt = DateTime.Now;
            SoldAtText = string.Empty;
            LastReminderDate = string.Empty;
            LastReminderAt = DateTime.MinValue;
            LastReminderAtText = string.Empty;
        }
    }

    public class TradeBook
    {
        private bool _loadingDates;

        public int Version { get; set; }
        public List<TradeBatch> Batches { get; set; }
        public List<TradeTransaction> Transactions { get; set; }
        public List<RebuyTarget> RebuyTargets { get; set; }
        public List<TradeAlertRecord> Alerts { get; set; }
        [ScriptIgnore]
        public DateTime UpdatedAt { get; set; }
        public string UpdatedAtText { get; set; }

        public TradeBook()
        {
            Version = 1;
            Batches = new List<TradeBatch>();
            Transactions = new List<TradeTransaction>();
            RebuyTargets = new List<RebuyTarget>();
            Alerts = new List<TradeAlertRecord>();
            UpdatedAt = DateTime.Now;
            UpdatedAtText = string.Empty;
        }

        public void Normalize()
        {
            if (Batches == null) Batches = new List<TradeBatch>();
            if (Transactions == null) Transactions = new List<TradeTransaction>();
            if (RebuyTargets == null) RebuyTargets = new List<RebuyTarget>();
            if (Alerts == null) Alerts = new List<TradeAlertRecord>();
            if (Version <= 0) Version = 1;

            for (int i = 0; i < Batches.Count; i++)
            {
                TradeBatch batch = Batches[i];
                if (batch == null) continue;
                if (batch.Id == null) batch.Id = Guid.NewGuid().ToString("N");
                if (batch.TargetPercent <= 0m) batch.TargetPercent = 2.0m;
                if (batch.RemainingQuantity < 0) batch.RemainingQuantity = 0;
                if (batch.LastReminderDate == null) batch.LastReminderDate = string.Empty;
                DateTime boughtAt;
                if (_loadingDates && TryParseStoredDate(batch.BoughtAtText, out boughtAt))
                {
                    batch.BoughtAt = boughtAt;
                }
                DateTime lastReminderAt;
                if (_loadingDates && TryParseStoredDate(batch.LastReminderAtText, out lastReminderAt))
                {
                    batch.LastReminderAt = lastReminderAt;
                }
            }

            for (int i = 0; i < Transactions.Count; i++)
            {
                TradeTransaction item = Transactions[i];
                if (item == null) continue;
                if (item.Id == null) item.Id = Guid.NewGuid().ToString("N");
                if (item.Note == null) item.Note = string.Empty;
                if (item.RebuyTargetId == null) item.RebuyTargetId = string.Empty;
                if (item.RebuyAppliedQuantity < 0) item.RebuyAppliedQuantity = 0;
                DateTime tradedAt;
                if (_loadingDates && TryParseStoredDate(item.TradedAtText, out tradedAt))
                {
                    item.TradedAt = tradedAt;
                }
            }

            for (int i = 0; i < RebuyTargets.Count; i++)
            {
                RebuyTarget target = RebuyTargets[i];
                if (target == null) continue;
                if (target.Id == null) target.Id = Guid.NewGuid().ToString("N");
                if (target.TargetPercent <= 0m) target.TargetPercent = 3.0m;
                if (target.RemainingQuantity < 0) target.RemainingQuantity = 0;
                if (target.RemainingQuantity > target.SoldQuantity) target.RemainingQuantity = target.SoldQuantity;
                if (target.LastReminderDate == null) target.LastReminderDate = string.Empty;
                DateTime soldAt;
                if (_loadingDates && TryParseStoredDate(target.SoldAtText, out soldAt))
                {
                    target.SoldAt = soldAt;
                }
                DateTime lastReminderAt;
                if (_loadingDates && TryParseStoredDate(target.LastReminderAtText, out lastReminderAt))
                {
                    target.LastReminderAt = lastReminderAt;
                }
                if (target.TargetPrice <= 0m && target.SellPrice > 0m)
                {
                    target.TargetPrice = target.SellPrice * (1m - target.TargetPercent / 100m);
                }
            }

            for (int i = 0; i < Alerts.Count; i++)
            {
                TradeAlertRecord alert = Alerts[i];
                if (alert == null) continue;
                if (alert.Id == null) alert.Id = Guid.NewGuid().ToString("N");
                if (alert.Type == null) alert.Type = NotificationTypes.SellTarget;
                if (alert.SuppressedReason == null) alert.SuppressedReason = string.Empty;
                DateTime triggeredAt;
                if (_loadingDates && TryParseStoredDate(alert.TriggeredAtText, out triggeredAt))
                {
                    alert.TriggeredAt = triggeredAt;
                }
            }

            DateTime updatedAt;
            if (_loadingDates && TryParseStoredDate(UpdatedAtText, out updatedAt))
            {
                UpdatedAt = updatedAt;
            }
        }

        public void NormalizeForLoad()
        {
            _loadingDates = true;
            try
            {
                Normalize();
            }
            finally
            {
                _loadingDates = false;
            }
        }

        public void PrepareForSave()
        {
            Normalize();
            for (int i = 0; i < Batches.Count; i++)
            {
                TradeBatch batch = Batches[i];
                if (batch == null) continue;
                batch.BoughtAtText = FormatStoredDate(batch.BoughtAt);
                batch.LastReminderAtText = FormatStoredDate(batch.LastReminderAt);
            }
            for (int i = 0; i < Transactions.Count; i++)
            {
                TradeTransaction item = Transactions[i];
                if (item == null) continue;
                item.TradedAtText = FormatStoredDate(item.TradedAt);
            }
            for (int i = 0; i < RebuyTargets.Count; i++)
            {
                RebuyTarget target = RebuyTargets[i];
                if (target == null) continue;
                target.SoldAtText = FormatStoredDate(target.SoldAt);
                target.LastReminderAtText = FormatStoredDate(target.LastReminderAt);
            }
            for (int i = 0; i < Alerts.Count; i++)
            {
                TradeAlertRecord alert = Alerts[i];
                if (alert == null) continue;
                alert.TriggeredAtText = FormatStoredDate(alert.TriggeredAt);
            }
            UpdatedAtText = FormatStoredDate(UpdatedAt);
        }

        private static bool TryParseStoredDate(string value, out DateTime parsed)
        {
            return DateTime.TryParseExact(
                value == null ? string.Empty : value,
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out parsed);
        }

        private static string FormatStoredDate(DateTime value)
        {
            return value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }

    public class TradeAlertRecord
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string StockId { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public decimal Price { get; set; }
        public int SuggestedQuantity { get; set; }
        public string Reason { get; set; }
        public string SuppressedReason { get; set; }
        [ScriptIgnore]
        public DateTime TriggeredAt { get; set; }
        public string TriggeredAtText { get; set; }

        public TradeAlertRecord()
        {
            Id = Guid.NewGuid().ToString("N");
            Type = NotificationTypes.SellTarget;
            StockId = string.Empty;
            Code = string.Empty;
            Name = string.Empty;
            Reason = string.Empty;
            SuppressedReason = string.Empty;
            TriggeredAt = DateTime.Now;
            TriggeredAtText = string.Empty;
        }
    }

    public class TradeOperationResult
    {
        public bool Success { get; set; }
        public string Error { get; set; }
        public TradeBatch Batch { get; set; }
        public TradeTransaction Transaction { get; set; }

        public TradeOperationResult()
        {
            Error = string.Empty;
        }

        public static TradeOperationResult Fail(string error)
        {
            TradeOperationResult result = new TradeOperationResult();
            result.Error = error;
            return result;
        }
    }
}
