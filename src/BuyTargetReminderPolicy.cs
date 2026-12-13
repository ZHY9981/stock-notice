using System;
using System.Collections.Generic;

namespace StockNotice
{
    public class BuyTargetReminderDecision
    {
        public bool ShouldNotify { get; set; }
        public bool IsFirstOfDay { get; set; }
        public string Reason { get; set; }
        public RebuyTarget Target { get; set; }
        public Quote Quote { get; set; }
        public decimal TargetPrice { get; set; }
        public decimal DropPercent { get; set; }

        public BuyTargetReminderDecision()
        {
            Reason = string.Empty;
        }
    }

    public class BuyTargetReminderGroup
    {
        public string StockId { get; set; }
        public string Code { get; set; }
        public string Market { get; set; }
        public string Name { get; set; }
        public decimal Price { get; set; }
        public int TotalQuantity { get; set; }
        public List<BuyTargetReminderDecision> Decisions { get; set; }

        public BuyTargetReminderGroup()
        {
            StockId = string.Empty;
            Code = string.Empty;
            Market = MarketNames.Shanghai;
            Name = string.Empty;
            Decisions = new List<BuyTargetReminderDecision>();
        }
    }

    public static class BuyTargetReminderPolicy
    {
        public static List<BuyTargetReminderGroup> EvaluateAll(
            IEnumerable<RebuyTarget> targets,
            IDictionary<string, Quote> quotes,
            DateTime chinaNow,
            int staleQuoteSeconds,
            int intervalMinutes)
        {
            List<BuyTargetReminderGroup> groups = new List<BuyTargetReminderGroup>();
            if (targets == null || quotes == null) return groups;

            Dictionary<string, BuyTargetReminderGroup> byStock =
                new Dictionary<string, BuyTargetReminderGroup>(StringComparer.Ordinal);
            foreach (RebuyTarget target in targets)
            {
                if (target == null || string.IsNullOrEmpty(target.StockId)) continue;

                Quote quote;
                if (!quotes.TryGetValue(target.StockId, out quote)) continue;
                bool fresh = MarketClock.IsQuoteFresh(
                    quote,
                    chinaNow,
                    TimeSpan.FromSeconds(Math.Max(5, staleQuoteSeconds)));
                BuyTargetReminderDecision decision = Evaluate(
                    target,
                    quote,
                    chinaNow,
                    fresh,
                    intervalMinutes);
                if (!decision.ShouldNotify) continue;

                BuyTargetReminderGroup group;
                if (!byStock.TryGetValue(target.StockId, out group))
                {
                    group = new BuyTargetReminderGroup();
                    group.StockId = target.StockId;
                    group.Code = target.Code;
                    group.Market = target.Market;
                    group.Name = target.Name;
                    group.Price = quote.Price;
                    byStock[target.StockId] = group;
                    groups.Add(group);
                }
                group.Decisions.Add(decision);
                group.TotalQuantity += target.RemainingQuantity;
            }
            return groups;
        }

        public static BuyTargetReminderDecision Evaluate(
            RebuyTarget target,
            Quote quote,
            DateTime chinaNow,
            bool quoteFresh,
            int intervalMinutes)
        {
            BuyTargetReminderDecision decision = new BuyTargetReminderDecision();
            decision.Target = target;
            decision.Quote = quote;
            if (target == null) return decision;
            decision.TargetPrice = target.TargetPrice;
            if (target.SellPrice > 0m && quote != null && quote.IsValid)
            {
                decision.DropPercent =
                    (1m - quote.Price / target.SellPrice) * 100m;
            }

            if (!target.Enabled
                || target.RemainingQuantity <= 0
                || quote == null
                || !quote.IsValid
                || !quoteFresh
                || !MarketClock.IsTradingSession(chinaNow)
                || chinaNow < target.SoldAt)
            {
                return decision;
            }
            if (quote.Price > target.TargetPrice) return decision;

            string today = chinaNow.ToString("yyyy-MM-dd");
            if (!string.Equals(target.LastReminderDate, today, StringComparison.Ordinal))
            {
                decision.ShouldNotify = true;
                decision.IsFirstOfDay = true;
                decision.Reason = "first";
                return decision;
            }

            int minutes = intervalMinutes <= 0 ? 5 : intervalMinutes;
            if (target.LastReminderAt == DateTime.MinValue
                || chinaNow - target.LastReminderAt >= TimeSpan.FromMinutes(minutes))
            {
                decision.ShouldNotify = true;
                decision.Reason = "interval";
            }
            return decision;
        }

        public static void MarkReminded(RebuyTarget target, DateTime chinaNow)
        {
            if (target == null) return;
            target.LastReminderDate = chinaNow.ToString("yyyy-MM-dd");
            target.LastReminderAt = chinaNow;
        }
    }
}
