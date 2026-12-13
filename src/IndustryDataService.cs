using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace StockNotice
{
    public class IndustryDataService : IDisposable
    {
        private const int TencentBatchSize = 320;
        private readonly HttpClient _http;
        private readonly JavaScriptSerializer _serializer;

        public IndustryDataService()
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            }
            catch
            {
                // Older Windows installations may not expose TLS 1.2.
            }

            HttpClientHandler handler = new HttpClientHandler();
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            handler.UseProxy = true;
            handler.UseDefaultCredentials = true;
            _http = new HttpClient(handler);
            _http.Timeout = TimeSpan.FromSeconds(20);
            _http.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) "
                + "AppleWebKit/537.36 (KHTML, like Gecko) Chrome/125.0.0.0 Safari/537.36");
            _serializer = new JavaScriptSerializer();
            _serializer.MaxJsonLength = int.MaxValue;
        }

        public async Task<IndustryMarketSnapshot> GetLatestAsync()
        {
            Dictionary<string, SwQuote> swQuotes = await FetchSwQuotesAsync();
            Dictionary<string, IndustryStockQuote> stockQuotes = await FetchTencentQuotesAsync();
            if (swQuotes.Count == 0)
            {
                throw new InvalidOperationException("申万一级行业实时行情没有返回有效数据。");
            }

            decimal totalTurnover = 0m;
            foreach (KeyValuePair<string, IndustryStockQuote> pair in stockQuotes)
            {
                totalTurnover += pair.Value.Amount;
            }

            IndustryMarketSnapshot snapshot = new IndustryMarketSnapshot();
            DateTime now = MarketClock.Now();
            snapshot.TradeDate = LastCompletedTradingDate(now).ToString("yyyy-MM-dd");
            snapshot.CapturedAt = now.ToString("yyyy-MM-dd HH:mm:ss");
            snapshot.Source = "申万宏源实时指数 + 腾讯成份股行情";
            snapshot.TotalTurnoverAmount = totalTurnover;
            snapshot.Warning = "主力净流入：东财接口当前不可用，显示为数据不可用。";

            IList<SwIndustryDefinition> industries = IndustryCatalog.All;
            for (int i = 0; i < industries.Count; i++)
            {
                SwIndustryDefinition definition = industries[i];
                SwQuote swQuote;
                if (!swQuotes.TryGetValue(definition.Code, out swQuote)) continue;

                IndustrySectorSnapshot sector = new IndustrySectorSnapshot();
                sector.Code = definition.Code;
                sector.Name = definition.Name;
                sector.ChangePercent = swQuote.ChangePercent;
                sector.ConstituentCount = definition.Stocks == null
                    ? definition.DeclaredCount
                    : definition.Stocks.Count;
                for (int j = 0; j < definition.Stocks.Count; j++)
                {
                    SwIndustryStock stock = definition.Stocks[j];
                    IndustryStockQuote quote;
                    if (!stockQuotes.TryGetValue(StockKey(stock.Market, stock.Code), out quote)) continue;
                    sector.QuoteCount++;
                    sector.TurnoverAmount += quote.Amount;
                    if (quote.ChangePercent > 0m) sector.UpCount++;
                    else if (quote.ChangePercent < 0m) sector.DownCount++;
                    else sector.FlatCount++;
                }

                if (sector.QuoteCount > 0)
                {
                    sector.Breadth = IndustryMetricCalculator.CalculateBreadth(
                        sector.UpCount,
                        sector.DownCount,
                        sector.FlatCount);
                }
                if (totalTurnover > 0m)
                {
                    sector.TurnoverShare = decimal.Round(
                        sector.TurnoverAmount / totalTurnover,
                        4,
                        MidpointRounding.AwayFromZero);
                }
                sector.MainNetInflow = null;
                sector.MainNetInflowRatio = null;
                sector.Signals = IndustryMetricCalculator.BuildSignals(
                    sector.ChangePercent,
                    sector.Breadth,
                    sector.MainNetInflow);
                snapshot.Sectors.Add(sector);
            }

            snapshot.Sectors.Sort(delegate(IndustrySectorSnapshot a, IndustrySectorSnapshot b)
            {
                int change = b.ChangePercent.CompareTo(a.ChangePercent);
                if (change != 0) return change;
                return string.Compare(a.Name, b.Name, StringComparison.CurrentCulture);
            });
            for (int i = 0; i < snapshot.Sectors.Count; i++)
            {
                snapshot.Sectors[i].Rank = i + 1;
            }
            snapshot.Normalize();
            return snapshot;
        }

        private async Task<Dictionary<string, SwQuote>> FetchSwQuotesAsync()
        {
            string url = "https://www.swsresearch.com/institute-sw/api/index_publish/current/"
                + "?page=1&page_size=50&indextype=" + Uri.EscapeDataString("一级行业");
            string json = await _http.GetStringAsync(url);
            Dictionary<string, object> root =
                _serializer.Deserialize<Dictionary<string, object>>(json);
            object dataObject;
            if (root == null || !root.TryGetValue("data", out dataObject)) return new Dictionary<string, SwQuote>();
            Dictionary<string, object> data = dataObject as Dictionary<string, object>;
            object resultsObject;
            if (data == null || !data.TryGetValue("results", out resultsObject)) return new Dictionary<string, SwQuote>();
            IList results = resultsObject as IList;
            if (results == null) return new Dictionary<string, SwQuote>();

            Dictionary<string, SwQuote> quotes = new Dictionary<string, SwQuote>(StringComparer.Ordinal);
            for (int i = 0; i < results.Count; i++)
            {
                Dictionary<string, object> row = results[i] as Dictionary<string, object>;
                if (row == null) continue;
                SwQuote quote = new SwQuote();
                quote.Code = GetText(row, "swindexcode");
                quote.Name = GetText(row, "swindexname");
                quote.PreviousClose = GetDecimal(row, "l3");
                quote.Latest = GetDecimal(row, "l8");
                quote.Turnover = GetDecimal(row, "l5");
                if (string.IsNullOrEmpty(quote.Code) || quote.PreviousClose <= 0m || quote.Latest <= 0m)
                {
                    continue;
                }
                quote.ChangePercent = decimal.Round(
                    (quote.Latest / quote.PreviousClose - 1m) * 100m,
                    2,
                    MidpointRounding.AwayFromZero);
                quotes[quote.Code] = quote;
            }
            return quotes;
        }

        private async Task<Dictionary<string, IndustryStockQuote>> FetchTencentQuotesAsync()
        {
            Dictionary<string, SwIndustryStock> unique =
                new Dictionary<string, SwIndustryStock>(StringComparer.Ordinal);
            IList<SwIndustryDefinition> industries = IndustryCatalog.All;
            for (int i = 0; i < industries.Count; i++)
            {
                List<SwIndustryStock> stocks = industries[i].Stocks;
                if (stocks == null) continue;
                for (int j = 0; j < stocks.Count; j++)
                {
                    SwIndustryStock stock = stocks[j];
                    unique[StockKey(stock.Market, stock.Code)] = stock;
                }
            }

            List<SwIndustryStock> all = new List<SwIndustryStock>(unique.Values);
            Dictionary<string, IndustryStockQuote> result =
                new Dictionary<string, IndustryStockQuote>(StringComparer.Ordinal);
            for (int offset = 0; offset < all.Count; offset += TencentBatchSize)
            {
                int count = Math.Min(TencentBatchSize, all.Count - offset);
                List<SwIndustryStock> batch = all.GetRange(offset, count);
                Dictionary<string, IndustryStockQuote> quotes = await FetchTencentBatchAsync(batch);
                foreach (KeyValuePair<string, IndustryStockQuote> pair in quotes)
                {
                    result[pair.Key] = pair.Value;
                }
            }
            return result;
        }

        private async Task<Dictionary<string, IndustryStockQuote>> FetchTencentBatchAsync(
            List<SwIndustryStock> stocks)
        {
            List<string> symbols = new List<string>();
            for (int i = 0; i < stocks.Count; i++)
            {
                symbols.Add(TencentSymbol(stocks[i].Market, stocks[i].Code));
            }
            string url = "https://qt.gtimg.cn/q=" + string.Join(",", symbols.ToArray());
            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Referrer = new Uri("https://gu.qq.com/");
            string text;
            using (HttpResponseMessage response = await _http.SendAsync(request))
            {
                response.EnsureSuccessStatusCode();
                byte[] bytes = await response.Content.ReadAsByteArrayAsync();
                text = Encoding.GetEncoding(936).GetString(bytes);
            }

            Dictionary<string, IndustryStockQuote> quotes =
                new Dictionary<string, IndustryStockQuote>(StringComparer.Ordinal);
            MatchCollection matches = Regex.Matches(
                text,
                "v_(?<symbol>[^=]+)=\"(?<data>[^\"]*)\"",
                RegexOptions.Singleline);
            for (int i = 0; i < matches.Count; i++)
            {
                string symbol = matches[i].Groups["symbol"].Value;
                string[] fields = matches[i].Groups["data"].Value.Split('~');
                if (fields.Length < 38) continue;
                IndustryStockQuote quote = new IndustryStockQuote();
                quote.Code = fields[2];
                quote.Market = symbol.StartsWith("sh", StringComparison.OrdinalIgnoreCase)
                    ? MarketNames.Shanghai
                    : (symbol.StartsWith("bj", StringComparison.OrdinalIgnoreCase)
                        ? MarketNames.Beijing
                        : MarketNames.Shenzhen);
                quote.ChangePercent = ToDecimal(fields[32]);
                quote.Amount = ToDecimal(fields[37]) * 10000m;
                quote.Price = ToDecimal(fields[3]);
                quote.PreviousClose = ToDecimal(fields[4]);
                if (quote.Price <= 0m || quote.PreviousClose <= 0m) continue;
                quotes[StockKey(quote.Market, quote.Code)] = quote;
            }
            return quotes;
        }

        private static DateTime LastCompletedTradingDate(DateTime now)
        {
            DateTime candidate = now.Date;
            if (!TradingCalendar.IsTradingDay(candidate)
                || now.TimeOfDay < new TimeSpan(15, 5, 0))
            {
                candidate = candidate.AddDays(-1);
            }
            for (int i = 0; i < 370; i++)
            {
                if (TradingCalendar.IsTradingDay(candidate)) return candidate;
                candidate = candidate.AddDays(-1);
            }
            return now.Date;
        }

        private static string StockKey(string market, string code)
        {
            return (market ?? string.Empty) + (code ?? string.Empty);
        }

        private static string TencentSymbol(string market, string code)
        {
            if (market == MarketNames.Shanghai) return "sh" + code;
            if (market == MarketNames.Beijing) return "bj" + code;
            return "sz" + code;
        }

        private static string GetText(Dictionary<string, object> row, string key)
        {
            object value;
            return row != null && row.TryGetValue(key, out value) && value != null
                ? Convert.ToString(value, CultureInfo.InvariantCulture)
                : string.Empty;
        }

        private static decimal GetDecimal(Dictionary<string, object> row, string key)
        {
            return row != null && row.ContainsKey(key) ? ToDecimal(row[key]) : 0m;
        }

        private static decimal ToDecimal(object value)
        {
            if (value == null) return 0m;
            if (value is decimal) return (decimal)value;
            if (value is int) return (int)value;
            if (value is long) return (long)value;
            if (value is double) return Convert.ToDecimal((double)value, CultureInfo.InvariantCulture);
            decimal parsed;
            return decimal.TryParse(
                Convert.ToString(value, CultureInfo.InvariantCulture),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out parsed)
                ? parsed
                : 0m;
        }

        public void Dispose()
        {
            if (_http != null) _http.Dispose();
        }

        private sealed class SwQuote
        {
            public string Code { get; set; }
            public string Name { get; set; }
            public decimal PreviousClose { get; set; }
            public decimal Latest { get; set; }
            public decimal Turnover { get; set; }
            public decimal ChangePercent { get; set; }
        }

        private sealed class IndustryStockQuote
        {
            public string Code { get; set; }
            public string Market { get; set; }
            public decimal Price { get; set; }
            public decimal PreviousClose { get; set; }
            public decimal ChangePercent { get; set; }
            public decimal Amount { get; set; }
        }
    }
}
