using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace StockNotice
{
    public static class NotificationTypes
    {
        public const string StockThreshold = "stock-threshold";
        public const string SellTarget = "sell-target";
        public const string BuyTarget = "buy-target";
        public const string DailySummary = "daily-summary";

        public static string Display(string type)
        {
            if (type == StockThreshold) return "股票阈值";
            if (type == SellTarget) return "卖出目标";
            if (type == BuyTarget) return "买入目标";
            if (type == DailySummary) return "收盘汇总";
            return type;
        }
    }

    public class NotificationRecord
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string Title { get; set; }
        public string Body { get; set; }
        public string StockId { get; set; }
        public string Code { get; set; }
        public string Name { get; set; }
        public decimal Price { get; set; }
        public decimal TargetPrice { get; set; }
        public int Quantity { get; set; }
        [ScriptIgnore]
        public DateTime TriggeredAt { get; set; }
        public string TriggeredAtText { get; set; }

        public NotificationRecord()
        {
            Id = Guid.NewGuid().ToString("N");
            Type = string.Empty;
            Title = string.Empty;
            Body = string.Empty;
            StockId = string.Empty;
            Code = string.Empty;
            Name = string.Empty;
            TriggeredAt = DateTime.Now;
            TriggeredAtText = string.Empty;
        }
    }

    public class NotificationBook
    {
        public int Version { get; set; }
        public List<NotificationRecord> Records { get; set; }
        [ScriptIgnore]
        public DateTime UpdatedAt { get; set; }
        public string UpdatedAtText { get; set; }

        public NotificationBook()
        {
            Version = 1;
            Records = new List<NotificationRecord>();
            UpdatedAt = DateTime.Now;
            UpdatedAtText = string.Empty;
        }

        public void Normalize()
        {
            if (Version <= 0) Version = 1;
            if (Records == null) Records = new List<NotificationRecord>();
            for (int i = 0; i < Records.Count; i++)
            {
                NotificationRecord item = Records[i];
                if (item == null) continue;
                if (item.Id == null) item.Id = Guid.NewGuid().ToString("N");
                if (item.Type == null) item.Type = string.Empty;
                if (item.Title == null) item.Title = string.Empty;
                if (item.Body == null) item.Body = string.Empty;
                if (item.StockId == null) item.StockId = string.Empty;
                if (item.Code == null) item.Code = string.Empty;
                if (item.Name == null) item.Name = string.Empty;
            }
        }

        public void NormalizeForLoad()
        {
            Normalize();
            for (int i = 0; i < Records.Count; i++)
            {
                NotificationRecord item = Records[i];
                if (item == null) continue;
                DateTime triggeredAt;
                if (TryParseDate(item.TriggeredAtText, out triggeredAt))
                {
                    item.TriggeredAt = triggeredAt;
                }
            }
            DateTime updatedAt;
            if (TryParseDate(UpdatedAtText, out updatedAt)) UpdatedAt = updatedAt;
        }

        public void PrepareForSave()
        {
            Normalize();
            for (int i = 0; i < Records.Count; i++)
            {
                NotificationRecord item = Records[i];
                if (item != null) item.TriggeredAtText = FormatDate(item.TriggeredAt);
            }
            UpdatedAtText = FormatDate(UpdatedAt);
        }

        private static bool TryParseDate(string value, out DateTime parsed)
        {
            return DateTime.TryParseExact(
                value == null ? string.Empty : value,
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out parsed);
        }

        private static string FormatDate(DateTime value)
        {
            return value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }
    }
}
