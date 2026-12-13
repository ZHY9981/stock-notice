using System;
using System.Collections.Generic;

namespace StockNotice
{
    public static class NotificationBackfill
    {
        public static bool Import(
            AppState state,
            TradeLedger ledger,
            NotificationBook book)
        {
            if (state == null || ledger == null || book == null) return false;
            book.Normalize();
            bool changed = false;

            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < book.Records.Count; i++)
            {
                if (book.Records[i] != null && !string.IsNullOrEmpty(book.Records[i].Id))
                {
                    seen.Add(book.Records[i].Id);
                }
            }

            for (int i = 0; i < state.History.Count; i++)
            {
                TriggerRecord item = state.History[i];
                if (item == null || !string.IsNullOrEmpty(item.SuppressedReason)) continue;
                string id = "stock:" + item.Id;
                if (seen.Contains(id)) continue;

                NotificationRecord record = new NotificationRecord();
                record.Id = id;
                record.Type = NotificationTypes.StockThreshold;
                record.StockId = item.StockId;
                record.Code = item.StockCode;
                record.Name = item.StockName;
                record.Price = item.Price;
                record.TargetPrice = item.BasePrice;
                record.Quantity = 0;
                record.TriggeredAt = item.TriggeredAt;
                record.Title = item.StockName + " "
                    + (item.Direction == "down" ? "下跌" : "上涨") + " "
                    + item.ChangePercent.ToString("0.00") + "%";
                record.Body = "当前价格 " + item.Price.ToString("0.00");
                book.Records.Add(record);
                seen.Add(id);
                changed = true;
            }

            for (int i = 0; i < ledger.Book.Alerts.Count; i++)
            {
                TradeAlertRecord item = ledger.Book.Alerts[i];
                if (item == null || !string.IsNullOrEmpty(item.SuppressedReason)) continue;
                string id = "trade:" + item.Id;
                if (seen.Contains(id)) continue;

                NotificationRecord record = new NotificationRecord();
                record.Id = id;
                record.Type = string.IsNullOrEmpty(item.Type)
                    ? NotificationTypes.SellTarget
                    : item.Type;
                record.StockId = item.StockId;
                record.Code = item.Code;
                record.Name = item.Name;
                record.Price = item.Price;
                record.Quantity = item.SuggestedQuantity;
                record.TriggeredAt = item.TriggeredAt;
                record.Title = item.Name + " "
                    + (record.Type == NotificationTypes.BuyTarget
                        ? "达到买入目标"
                        : "达到卖出目标");
                record.Body = "现价 " + item.Price.ToString("0.00")
                    + " · 建议数量 " + item.SuggestedQuantity.ToString() + " 股";
                book.Records.Add(record);
                seen.Add(id);
                changed = true;
            }

            book.Records.Sort(delegate(NotificationRecord a, NotificationRecord b)
            {
                if (a == null || b == null) return 0;
                return b.TriggeredAt.CompareTo(a.TriggeredAt);
            });
            return changed;
        }
    }
}
