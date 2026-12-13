using System;
using System.Collections.Generic;

namespace StockNotice
{
    public class TradeReminderDecision
    {
        public bool ShouldNotify { get; set; }
        public bool IsFirstOfDay { get; set; }
        public string Reason { get; set; }
        public TradeBatch Batch { get; set; }
        public Quote Quote { get; set; }
        public decimal TargetPrice { get; set; }
        public decimal GainPercent { get; set; }

        public TradeReminderDecision()
        {
            Reason = string.Empty;
        }
    }

    public class TradeReminderGroup
    {
        public string StockId { get; set; }
        public string Code { get; set; }
        public string Market { get; set; }
        public string Name { get; set; }
        public decimal Price { get; set; }
        public int TotalQuantity { get; set; }
        public List<TradeReminderDecision> Decisions { get; set; }

        public TradeReminderGroup()
        {
            StockId = string.Empty;
            Code = string.Empty;
            Market = MarketNames.Shanghai;
            Name = string.Empty;
            Decisions = new List<TradeReminderDecision>();
        }
    }

    public static class TradeReminderPolicy
    {
        public static List<TradeReminderGroup> EvaluateAll(
            IEnumerable<TradeBatch> batches,
            IDictionary<string, Quote> quotes,
            DateTime chinaNow,
            int staleQuoteSeconds,
            int intervalMinutes)
        {
            List<TradeReminderGroup> groups = new List<TradeReminderGroup>();
            if (batches == null || quotes == null) return groups;

            Dictionary<string, TradeReminderGroup> byStock =
                new Dictionary<string, TradeReminderGroup>(StringComparer.Ordinal);
            foreach (TradeBatch batch in batches)
            {
                if (batch == null || string.IsNullOrEmpty(batch.StockId)) continue;

                Quote quote;
                if (!quotes.TryGetValue(batch.StockId, out quote)) continue;
                bool fresh = MarketClock.IsQuoteFresh(
                    quote,
                    chinaNow,
                    TimeSpan.FromSeconds(Math.Max(5, staleQuoteSeconds)));
                TradeReminderDecision decision = Evaluate(
                    batch,
                    quote,
                    chinaNow,
                    fresh,
                    intervalMinutes);
                if (!decision.ShouldNotify) continue;

                TradeReminderGroup group;
                if (!byStock.TryGetValue(batch.StockId, out group))
                {
                    group = new TradeReminderGroup();
                    group.StockId = batch.StockId;
                    group.Code = batch.Code;
                    group.Market = batch.Market;
                    group.Name = batch.Name;
                    group.Price = quote.Price;
                    byStock[batch.StockId] = group;
                    groups.Add(group);
                }
                group.Decisions.Add(decision);
                group.TotalQuantity += batch.RemainingQuantity;
            }
            return groups;
        }

        public static TradeReminderDecision Evaluate(
            TradeBatch batch,
            Quote quote,
            DateTime chinaNow,
            bool quoteFresh,
            int intervalMinutes)
        {
            TradeReminderDecision decision = new TradeReminderDecision();
            decision.Batch = batch;
            decision.Quote = quote;
            if (batch == null) return decision;

            decision.TargetPrice = batch.TargetPrice;
            if (batch.BuyPrice > 0m && quote != null && quote.IsValid)
            {
                decision.GainPercent = (quote.Price / batch.BuyPrice - 1m) * 100m;
            }

            if (batch.RemainingQuantity <= 0
                || quote == null
                || !quote.IsValid
                || !quoteFresh
                || !MarketClock.IsTradingSession(chinaNow))
            {
                return decision;
            }

            DateTime earliestSellDate = TradingCalendar.GetNextTradingDay(batch.BoughtAt.Date);
            if (earliestSellDate == DateTime.MinValue)
            {
                earliestSellDate = batch.BoughtAt.Date.AddDays(1);
            }
            if (chinaNow.Date < earliestSellDate) return decision;
            if (quote.Price < batch.TargetPrice) return decision;

            string today = chinaNow.ToString("yyyy-MM-dd");
            if (!string.Equals(batch.LastReminderDate, today, StringComparison.Ordinal))
            {
                decision.ShouldNotify = true;
                decision.IsFirstOfDay = true;
                decision.Reason = "first";
                return decision;
            }

            int minutes = intervalMinutes <= 0 ? 5 : intervalMinutes;
            if (batch.LastReminderAt == DateTime.MinValue
                || chinaNow - batch.LastReminderAt >= TimeSpan.FromMinutes(minutes))
            {
                decision.ShouldNotify = true;
                decision.Reason = "interval";
            }
            return decision;
        }

        public static void MarkReminded(TradeBatch batch, DateTime chinaNow)
        {
            if (batch == null) return;
            batch.LastReminderDate = chinaNow.ToString("yyyy-MM-dd");
            batch.LastReminderAt = chinaNow;
        }
    }
}
