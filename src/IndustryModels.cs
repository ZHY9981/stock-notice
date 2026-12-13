using System;
using System.Collections.Generic;

namespace StockNotice
{
    public class SwIndustryStock
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public string Market { get; set; }
        public decimal Weight { get; set; }

        public SwIndustryStock()
        {
            Code = string.Empty;
            Name = string.Empty;
            Market = MarketNames.Shanghai;
        }
    }

    public class SwIndustryDefinition
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public int DeclaredCount { get; set; }
        public List<SwIndustryStock> Stocks { get; set; }

        public SwIndustryDefinition()
        {
            Code = string.Empty;
            Name = string.Empty;
            Stocks = new List<SwIndustryStock>();
        }
    }

    public class SwIndustryCatalogData
    {
        public string UpdatedAt { get; set; }
        public int Level { get; set; }
        public string Source { get; set; }
        public List<SwIndustryDefinition> Industries { get; set; }

        public SwIndustryCatalogData()
        {
            UpdatedAt = string.Empty;
            Level = 1;
            Source = string.Empty;
            Industries = new List<SwIndustryDefinition>();
        }
    }

    public class IndustrySectorSnapshot
    {
        public string Code { get; set; }
        public string Name { get; set; }
        public decimal ChangePercent { get; set; }
        public decimal? Breadth { get; set; }
        public int UpCount { get; set; }
        public int DownCount { get; set; }
        public int FlatCount { get; set; }
        public int QuoteCount { get; set; }
        public int ConstituentCount { get; set; }
        public decimal TurnoverAmount { get; set; }
        public decimal? TurnoverShare { get; set; }
        public decimal? MainNetInflow { get; set; }
        public decimal? MainNetInflowRatio { get; set; }
        public string Signals { get; set; }
        public int Rank { get; set; }

        public IndustrySectorSnapshot()
        {
            Code = string.Empty;
            Name = string.Empty;
            Signals = "—";
        }
    }

    public class IndustryMarketSnapshot
    {
        public string TradeDate { get; set; }
        public string CapturedAt { get; set; }
        public string Source { get; set; }
        public string Warning { get; set; }
        public decimal TotalTurnoverAmount { get; set; }
        public List<IndustrySectorSnapshot> Sectors { get; set; }

        public IndustryMarketSnapshot()
        {
            TradeDate = string.Empty;
            CapturedAt = string.Empty;
            Source = string.Empty;
            Warning = string.Empty;
            Sectors = new List<IndustrySectorSnapshot>();
        }

        public void Normalize()
        {
            if (Sectors == null) Sectors = new List<IndustrySectorSnapshot>();
            for (int i = Sectors.Count - 1; i >= 0; i--)
            {
                if (Sectors[i] == null) Sectors.RemoveAt(i);
            }
            Sectors.Sort(delegate(IndustrySectorSnapshot a, IndustrySectorSnapshot b)
            {
                if (a.Rank != b.Rank) return a.Rank.CompareTo(b.Rank);
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
        }
    }

    public class IndustryHistoryBook
    {
        public string UpdatedAt { get; set; }
        public List<IndustryMarketSnapshot> Snapshots { get; set; }

        public IndustryHistoryBook()
        {
            UpdatedAt = string.Empty;
            Snapshots = new List<IndustryMarketSnapshot>();
        }

        public void Normalize()
        {
            if (Snapshots == null) Snapshots = new List<IndustryMarketSnapshot>();
            Dictionary<string, IndustryMarketSnapshot> unique =
                new Dictionary<string, IndustryMarketSnapshot>(StringComparer.Ordinal);
            for (int i = 0; i < Snapshots.Count; i++)
            {
                IndustryMarketSnapshot snapshot = Snapshots[i];
                if (snapshot == null || string.IsNullOrEmpty(snapshot.TradeDate)) continue;
                snapshot.Normalize();
                unique[snapshot.TradeDate] = snapshot;
            }

            Snapshots.Clear();
            Snapshots.AddRange(unique.Values);
            Snapshots.Sort(delegate(IndustryMarketSnapshot a, IndustryMarketSnapshot b)
            {
                return string.Compare(b.TradeDate, a.TradeDate, StringComparison.Ordinal);
            });
            while (Snapshots.Count > 250)
            {
                Snapshots.RemoveAt(Snapshots.Count - 1);
            }
        }
    }

    public static class IndustryMetricCalculator
    {
        public static decimal CalculateBreadth(int upCount, int downCount, int flatCount)
        {
            int total = upCount + downCount + flatCount;
            if (total <= 0) return 0m;
            return decimal.Round((decimal)upCount / total, 4, MidpointRounding.AwayFromZero);
        }

        public static decimal? CalculateInflowRatio(decimal? inflow, decimal turnover)
        {
            if (!inflow.HasValue || turnover <= 0m) return null;
            return decimal.Round(inflow.Value / turnover, 4, MidpointRounding.AwayFromZero);
        }

        public static string BuildSignals(
            decimal changePercent,
            decimal? breadth,
            decimal? mainNetInflow)
        {
            List<string> signals = new List<string>();
            if (breadth.HasValue)
            {
                if (changePercent > 2m && breadth.Value > 0.6m) signals.Add("真涨");
                if (changePercent > 2m && breadth.Value < 0.35m) signals.Add("假涨");
            }
            if (changePercent > 1m && mainNetInflow.HasValue && mainNetInflow.Value < 0m)
            {
                signals.Add("分歧");
            }
            return signals.Count == 0 ? "—" : string.Join(" · ", signals.ToArray());
        }
    }
}
