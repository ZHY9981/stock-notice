using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace StockNotice.Tests
{
    // Console checks for the notification state machine.
    // Build: see tools\run-tests.ps1
    internal static class RuleEngineTests
    {
        private static int _failures;

        private static void Main()
        {
            RuleEngine engine = new RuleEngine();
            DateTime day = new DateTime(2026, 10, 13, 10, 0, 0);

            StockConfig stock = new StockConfig();
            stock.Code = "600519";
            stock.Name = "测试股票";
            stock.UpThreshold = 3.0m;
            stock.DownThreshold = 3.0m;
            stock.ResetMargin = 0.5m;

            StockRuntimeState runtime = new StockRuntimeState();

            // 1. First crossing of the up threshold notifies once.
            RuleTrigger t1 = Evaluate(engine, stock, runtime, day, 3.2m, false).UpTrigger;
            Check("first crossing notifies", t1.ShouldNotify, true);
            Check("first crossing reason", t1.Reason, "threshold");
            Check("first crossing count", t1.NotificationNumber, 1);

            // 2. Same level on the next poll stays quiet.
            RuleTrigger t2 = Evaluate(engine, stock, runtime, day, 3.2m, false).UpTrigger;
            Check("same level is quiet", t2.ShouldNotify, false);

            // 3. Each further full 1% notifies again.
            RuleTrigger t3 = Evaluate(engine, stock, runtime, day, 4.3m, false).UpTrigger;
            Check("+1% step notifies", t3.ShouldNotify, true);
            Check("+1% step count", t3.NotificationNumber, 2);

            RuleTrigger t4 = Evaluate(engine, stock, runtime, day, 5.4m, false).UpTrigger;
            Check("second step notifies", t4.ShouldNotify, true);
            Check("second step count", t4.NotificationNumber, 3);

            // 4. A new 1% level refreshes the burst allowance, so a stock that
            //    keeps climbing keeps notifying instead of going silent.
            RuleTrigger t5 = Evaluate(engine, stock, runtime, day, 6.5m, false).UpTrigger;
            Check("fourth level refreshes allowance", t5.ShouldNotify, true);
            Check("fourth level keeps counting", t5.NotificationNumber, 4);

            // 5. Repeating the same level stays quiet, the next level notifies again.
            RuleTrigger t6 = Evaluate(engine, stock, runtime, day, 6.5m, false).UpTrigger;
            Check("same level stays quiet", t6.ShouldNotify, false);

            RuleTrigger t6b = Evaluate(engine, stock, runtime, day, 7.6m, false).UpTrigger;
            Check("fifth level notifies", t6b.ShouldNotify, true);
            Check("fifth level count continues", t6b.NotificationNumber, 5);

            // 6. Dropping clearly below the threshold re-arms the cycle.

            RuleTrigger idle = Evaluate(engine, stock, runtime, day, 2.0m, false).UpTrigger;
            Check("drop below reset margin is quiet", idle.ShouldNotify, false);
            Check("cycle re-armed after drop", runtime.Up.Armed, true);
            Check("counter cleared after drop", runtime.Up.NotificationCount, 0);

            RuleTrigger t7 = Evaluate(engine, stock, runtime, day, 3.2m, false).UpTrigger;
            Check("re-trigger after reset", t7.ShouldNotify, true);
            Check("re-trigger count resets to 1", t7.NotificationNumber, 1);

            // 6. Down moves use the same rules on the opposite side.
            StockRuntimeState downRuntime = new StockRuntimeState();
            RuleTrigger d1 = Evaluate(engine, stock, downRuntime, day, -3.4m, false).DownTrigger;
            Check("down crossing notifies", d1.ShouldNotify, true);
            Check("down direction label", d1.Direction, "down");
            Check("down percent sign", d1.ChangePercent < 0m, true);
            Check("up side stays quiet", Evaluate(engine, stock, downRuntime, day, -3.4m, false).UpTrigger.ShouldNotify, false);

            // 7. Startup evaluation reports an already-open threshold once.
            StockRuntimeState startupRuntime = new StockRuntimeState();
            startupRuntime.Up.Armed = false;
            startupRuntime.Up.LevelCursor = 2;
            startupRuntime.Up.NotificationCount = 3;
            RuleTrigger s1 = Evaluate(engine, stock, startupRuntime, day, 5.5m, true).UpTrigger;
            Check("startup notifies once", s1.ShouldNotify, true);
            Check("startup reason", s1.Reason, "startup");
            RuleTrigger s2 = Evaluate(engine, stock, startupRuntime, day, 5.6m, true).UpTrigger;
            Check("startup does not repeat", s2.ShouldNotify, false);

            // 8. A custom base price replaces yesterday's close for the day.
            StockConfig custom = new StockConfig();
            custom.Code = "000001";
            custom.UpThreshold = 3.0m;
            custom.DownThreshold = 3.0m;
            custom.ResetMargin = 0.5m;
            custom.CustomBaseEnabled = true;
            custom.CustomBasePrice = 10.0m;
            custom.CustomBaseDate = day.ToString("yyyy-MM-dd");
            StockRuntimeState customRuntime = new StockRuntimeState();
            RuleEvaluation customEval = EvaluateAtPrice(engine, custom, customRuntime, day, 10.4m, 11.0m, false);
            Check("custom base price used", customEval.BasePrice, 10.0m);
            Check("custom base percent", customEval.ChangePercent, 4.0m);
            Check("custom base notifies", customEval.UpTrigger.ShouldNotify, true);

            // 9. AKShare single-stock fields map to the shared quote model.
            string akShareJson = "{\"rc\":0,\"data\":{\"f43\":1329.0,\"f46\":1315.0,\"f57\":\"600519\","
                + "\"f58\":\"贵州茅台\",\"f60\":1312.97,\"f86\":1792138307,\"f170\":1.22}}";
            Quote akShareQuote = AkShareQuoteParser.Parse(
                "600519",
                MarketNames.Shanghai,
                "600519",
                akShareJson);
            Check("akshare quote valid", akShareQuote.IsValid, true);
            Check("akshare quote code", akShareQuote.Code, "600519");
            Check("akshare quote name", akShareQuote.Name, "贵州茅台");
            Check("akshare quote price", akShareQuote.Price, 1329.0m);
            Check("akshare quote previous close", akShareQuote.PreviousClose, 1312.97m);
            Check("akshare quote open", akShareQuote.Open, 1315.0m);
            Check("akshare quote percent", akShareQuote.ChangePercent, 1.22m);
            Check("akshare quote timestamp", akShareQuote.Timestamp != DateTime.MinValue, true);

            Quote emptyAkShareQuote = AkShareQuoteParser.Parse(
                "000001",
                MarketNames.Shenzhen,
                "平安银行",
                "{\"rc\":0,\"data\":null}");
            Check("akshare empty data invalid", emptyAkShareQuote.IsValid, false);
            Check("akshare empty data error", emptyAkShareQuote.Error, "AKShare 接口没有有效行情");

            // 10. The embedded A-share calendar excludes exchange holidays.
            Check("trading calendar loaded", TradingCalendar.IsAvailable, true);
            Check(
                "trading calendar covers 2027",
                TradingCalendar.LatestDate >= new DateTime(2027, 12, 31),
                true);
            Check(
                "national day is closed",
                TradingCalendar.IsTradingDay(new DateTime(2026, 10, 1)),
                false);
            Check(
                "first day after national day is open",
                TradingCalendar.IsTradingDay(new DateTime(2026, 10, 8)),
                true);
            Check(
                "weekend is closed",
                TradingCalendar.IsTradingDay(new DateTime(2026, 10, 18)),
                false);

            Check(
                "2027 spring festival is closed",
                TradingCalendar.IsTradingDay(new DateTime(2027, 2, 5)),
                false);
            Check(
                "2027 makeup Saturday stays closed",
                TradingCalendar.IsTradingDay(new DateTime(2027, 2, 14)),
                false);
            Check(
                "2027 trading resumes after spring festival",
                TradingCalendar.IsTradingDay(new DateTime(2027, 2, 15)),
                true);
            Check(
                "2027 national day is closed",
                TradingCalendar.IsTradingDay(new DateTime(2027, 10, 1)),
                false);
            Check(
                "2027 trading resumes after national day",
                TradingCalendar.IsTradingDay(new DateTime(2027, 10, 8)),
                true);

            DateTime firstWeekdayAfterCalendar = TradingCalendar.LatestDate.AddDays(1);
            while (firstWeekdayAfterCalendar.DayOfWeek == DayOfWeek.Saturday
                || firstWeekdayAfterCalendar.DayOfWeek == DayOfWeek.Sunday)
            {
                firstWeekdayAfterCalendar = firstWeekdayAfterCalendar.AddDays(1);
            }
            Check(
                "expired calendar falls back to weekdays",
                TradingCalendar.IsTradingDay(firstWeekdayAfterCalendar),
                true);
            Check(
                "next trading day skips holiday",
                TradingCalendar.GetNextTradingDay(new DateTime(2026, 9, 30, 16, 0, 0)),
                new DateTime(2026, 10, 8));
            Check(
                "holiday is not a trading session",
                MarketClock.IsTradingSession(new DateTime(2026, 10, 1, 10, 0, 0)),
                false);

            Quote freshQuote = new Quote();
            freshQuote.IsValid = true;
            freshQuote.Timestamp = new DateTime(2026, 10, 13, 10, 0, 0).AddSeconds(-10);
            Check(
                "recent quote is fresh",
                MarketClock.IsQuoteFresh(
                    freshQuote,
                    new DateTime(2026, 10, 13, 10, 0, 0),
                    TimeSpan.FromSeconds(30)),
                true);
            freshQuote.Timestamp = new DateTime(2026, 10, 13, 10, 0, 0).AddSeconds(-40);
            Check(
                "old quote is stale",
                MarketClock.IsQuoteFresh(
                    freshQuote,
                    new DateTime(2026, 10, 13, 10, 0, 0),
                    TimeSpan.FromSeconds(30)),
                false);
            freshQuote.Timestamp = DateTime.MinValue;
            Check(
                "quote without timestamp is not fresh",
                MarketClock.IsQuoteFresh(
                    freshQuote,
                    new DateTime(2026, 10, 13, 10, 0, 0),
                    TimeSpan.FromSeconds(30)),
                false);

            // 11. Alert delivery obeys cooldown and quiet hours.
            AppSettings deliverySettings = new AppSettings();
            deliverySettings.AlertCooldownSeconds = 120;
            deliverySettings.QuietHoursEnabled = false;

            TriggerRecord deliveryRecord = new TriggerRecord();
            deliveryRecord.StockId = "stock-1";
            deliveryRecord.Direction = "up";

            AlertDeliveryDecision cooldownDecision = AlertPolicy.Evaluate(
                deliveryRecord,
                deliverySettings,
                new DateTime(2026, 10, 13, 10, 0, 30),
                new DateTime(2026, 10, 13, 10, 1, 0));
            Check("cooldown suppresses repeat", cooldownDecision.ShouldNotify, false);
            Check("cooldown reason", cooldownDecision.SuppressionReason, "cooldown");

            AlertDeliveryDecision cooledDownDecision = AlertPolicy.Evaluate(
                deliveryRecord,
                deliverySettings,
                new DateTime(2026, 10, 13, 9, 58, 59),
                new DateTime(2026, 10, 13, 10, 1, 0));
            Check("expired cooldown allows notification", cooledDownDecision.ShouldNotify, true);

            deliverySettings.QuietHoursEnabled = true;
            deliverySettings.QuietHoursStart = "22:00";
            deliverySettings.QuietHoursEnd = "08:00";
            Check(
                "quiet hours suppress late night",
                AlertPolicy.IsQuietTime(deliverySettings, new DateTime(2026, 10, 13, 23, 0, 0)),
                true);
            Check(
                "quiet hours suppress early morning",
                AlertPolicy.IsQuietTime(deliverySettings, new DateTime(2026, 10, 13, 7, 0, 0)),
                true);
            Check(
                "quiet hours allow daytime",
                AlertPolicy.IsQuietTime(deliverySettings, new DateTime(2026, 10, 13, 12, 0, 0)),
                false);

            deliverySettings.QuietHoursStart = "11:30";
            deliverySettings.QuietHoursEnd = "13:00";
            Check(
                "same-day quiet hours suppress lunch",
                AlertPolicy.IsQuietTime(deliverySettings, new DateTime(2026, 10, 13, 12, 0, 0)),
                true);
            Check(
                "same-day quiet hours end at boundary",
                AlertPolicy.IsQuietTime(deliverySettings, new DateTime(2026, 10, 13, 13, 1, 0)),
                false);

            // 12. The quote router falls through failing and invalid providers.
            StockConfig routedStock = new StockConfig();
            routedStock.Code = "600519";
            routedStock.Market = MarketNames.Shanghai;
            List<StockConfig> routedStocks = new List<StockConfig>();
            routedStocks.Add(routedStock);

            FakeQuoteProvider failedProvider = new FakeQuoteProvider();
            failedProvider.Name = "failed";
            failedProvider.Result = new ProviderResult();
            failedProvider.Result.ProviderName = "failed";
            failedProvider.Result.Error = "network down";

            FakeQuoteProvider invalidProvider = new FakeQuoteProvider();
            invalidProvider.Name = "invalid";
            invalidProvider.Result = new ProviderResult();
            invalidProvider.Result.ProviderName = "invalid";
            Quote invalidQuote = new Quote();
            invalidQuote.Code = routedStock.Code;
            invalidQuote.Market = routedStock.Market;
            invalidQuote.IsValid = false;
            invalidQuote.Error = "no trade";
            invalidProvider.Result.Quotes.Add(invalidQuote);

            FakeQuoteProvider workingProvider = new FakeQuoteProvider();
            workingProvider.Name = "working";
            workingProvider.Result = new ProviderResult();
            workingProvider.Result.ProviderName = "working";
            Quote workingQuote = new Quote();
            workingQuote.Code = routedStock.Code;
            workingQuote.Market = routedStock.Market;
            workingQuote.Name = "贵州茅台";
            workingQuote.Price = 1329m;
            workingQuote.PreviousClose = 1312.97m;
            workingQuote.ChangePercent = 1.22m;
            workingQuote.Timestamp = day;
            workingQuote.IsValid = true;
            workingProvider.Result.Quotes.Add(workingQuote);

            List<IMarketQuoteProvider> providers = new List<IMarketQuoteProvider>();
            providers.Add(failedProvider);
            providers.Add(invalidProvider);
            providers.Add(workingProvider);
            MarketDataService routedService = new MarketDataService(providers);
            ProviderResult routedResult = routedService.GetQuotesAsync(routedStocks)
                .GetAwaiter()
                .GetResult();
            Check("quote router uses next provider", routedResult.ProviderName, "working");
            Check("quote router returns one quote", routedResult.Quotes.Count, 1);
            Check("quote router records provider", routedService.LastProviderName, "working");

            // 13. Legacy settings and history normalize without losing compatibility.
            AppSettings legacySettings = new AppSettings();
            legacySettings.AlertCooldownSeconds = -1;
            legacySettings.StaleQuoteSeconds = 1;
            legacySettings.QuietHoursStart = "bad";
            legacySettings.QuietHoursEnd = "25:00";
            legacySettings.TradeDefaultTargetPercent = 0m;
            legacySettings.TradeDefaultBuyTargetPercent = 0m;
            legacySettings.TradeReminderIntervalMinutes = 0;
            legacySettings.Normalize();
            Check("cooldown normalizes", legacySettings.AlertCooldownSeconds, 0);
            Check("stale threshold normalizes", legacySettings.StaleQuoteSeconds, 5);
            Check("quiet start falls back", legacySettings.QuietHoursStart, "22:00");
            Check("quiet end falls back", legacySettings.QuietHoursEnd, "08:00");
            Check("trade default target normalizes", legacySettings.TradeDefaultTargetPercent, 2.0m);
            Check("trade buy target normalizes", legacySettings.TradeDefaultBuyTargetPercent, 3.0m);
            Check("trade reminder interval normalizes", legacySettings.TradeReminderIntervalMinutes, 5);

            AppState legacyState = new AppState();
            TriggerRecord legacyRecord = new TriggerRecord();
            legacyRecord.SuppressedReason = null;
            legacyState.History.Add(legacyRecord);
            legacyState.Normalize();
            Check("legacy history normalizes", legacyState.History[0].SuppressedReason, string.Empty);

            RunSessionChecks();
            RunDailySummaryChecks();
            RunQuoteHistoryChecks();
            RunIndexChecks();
            RunTradeLedgerChecks();
            RunTradeReminderChecks();
            RunIndustryMetricChecks();

            Console.WriteLine();
            if (_failures == 0)
            {
                Console.WriteLine("All rule-engine checks passed.");
            }
            else
            {
                Console.WriteLine(_failures + " check(s) failed.");
                Environment.ExitCode = 1;
            }
        }

        private static void RunIndustryMetricChecks()
        {
            Check(
                "industry breadth calculates",
                IndustryMetricCalculator.CalculateBreadth(60, 30, 10),
                0.6m);
            Check(
                "industry breadth empty is zero",
                IndustryMetricCalculator.CalculateBreadth(0, 0, 0),
                0m);
            Check(
                "industry true rise signal",
                IndustryMetricCalculator.BuildSignals(2.5m, 0.7m, null),
                "真涨");
            Check(
                "industry fake rise signal",
                IndustryMetricCalculator.BuildSignals(2.5m, 0.2m, null),
                "假涨");
            Check(
                "industry divergence signal",
                IndustryMetricCalculator.BuildSignals(1.5m, 0.5m, -100m),
                "分歧");
            Check(
                "industry missing inflow is quiet",
                IndustryMetricCalculator.BuildSignals(1.5m, 0.5m, null),
                "—");
            decimal? inflowRatio = IndustryMetricCalculator.CalculateInflowRatio(100m, 1000m);
            Check("industry inflow ratio", inflowRatio.HasValue ? inflowRatio.Value : -1m, 0.1m);
        }

        private static RuleEvaluation Evaluate(
            RuleEngine engine,
            StockConfig stock,
            StockRuntimeState runtime,
            DateTime day,
            decimal changePercent,
            bool startup)
        {
            return Evaluate(engine, stock, runtime, day, changePercent, startup, 100m);
        }

        private static RuleEvaluation Evaluate(
            RuleEngine engine,
            StockConfig stock,
            StockRuntimeState runtime,
            DateTime day,
            decimal changePercent,
            bool startup,
            decimal previousClose)
        {
            decimal price = decimal.Round(previousClose * (1m + changePercent / 100m), 4);
            return EvaluateAtPrice(engine, stock, runtime, day, price, previousClose, startup);
        }

        private static RuleEvaluation EvaluateAtPrice(
            RuleEngine engine,
            StockConfig stock,
            StockRuntimeState runtime,
            DateTime day,
            decimal price,
            decimal previousClose,
            bool startup)
        {
            Quote quote = new Quote();
            quote.Code = stock.Code;
            quote.Market = stock.Market;
            quote.Name = stock.Name;
            quote.PreviousClose = previousClose;
            quote.Price = price;
            quote.ChangePercent = previousClose > 0m ? (price / previousClose - 1m) * 100m : 0m;
            quote.IsValid = true;
            quote.Timestamp = day;
            return engine.Evaluate(stock, quote, runtime, day, startup);
        }

        private static void RunSessionChecks()
        {
            DateTime day = new DateTime(2026, 11, 3);
            Check("session opens at 09:30", MarketClock.IsTradingSession(day.AddHours(9).AddMinutes(30)), true);
            Check("session closed at 09:29", MarketClock.IsTradingSession(day.AddHours(9).AddMinutes(29)), false);
            Check("morning close print counted", MarketClock.IsTradingSession(day.AddHours(11).AddMinutes(30)), true);
            Check("after morning close excluded", MarketClock.IsTradingSession(day.AddHours(11).AddMinutes(30).AddSeconds(1)), false);
            Check("lunch break excluded", MarketClock.IsTradingSession(day.AddHours(12)), false);
            Check("afternoon opens at 13:00", MarketClock.IsTradingSession(day.AddHours(13)), true);
            Check("14:59:59 still trading", MarketClock.IsTradingSession(day.AddHours(15).AddSeconds(-1)), true);
            Check("15:00 excluded from session", MarketClock.IsTradingSession(day.AddHours(15)), false);
            Check("close capture at 15:00:30", MarketClock.IsCloseCaptureWindow(day.AddHours(15).AddSeconds(30)), true);
            Check("close capture ends at 15:02", MarketClock.IsCloseCaptureWindow(day.AddHours(15).AddMinutes(2)), false);
            Check("session text after close", MarketClock.GetSessionText(day.AddHours(15).AddSeconds(1)), "已收盘");
            Check("session text at 14:59", MarketClock.GetSessionText(day.AddHours(15).AddSeconds(-1)), "下午交易中");
            Check("weekend is not a session", MarketClock.IsTradingSession(new DateTime(2026, 11, 7, 10, 0, 0)), false);
        }

        private static void RunDailySummaryChecks()
        {
            DateTime day = new DateTime(2026, 11, 3, 15, 10, 0);

            Check("summary window at 15:04", DailySummary.IsSummaryWindow(new DateTime(2026, 11, 3, 15, 4, 59)), false);
            Check("summary window at 15:05", DailySummary.IsSummaryWindow(new DateTime(2026, 11, 3, 15, 5, 0)), true);
            Check("summary window at 17:00", DailySummary.IsSummaryWindow(new DateTime(2026, 11, 3, 17, 0, 0)), false);
            Check("summary window on weekend", DailySummary.IsSummaryWindow(new DateTime(2026, 11, 7, 15, 10, 0)), false);

            List<StockConfig> stocks = new List<StockConfig>();
            stocks.Add(SummaryStock("a", "600150", "中国船舶"));
            stocks.Add(SummaryStock("b", "600276", "恒瑞医药"));
            stocks.Add(SummaryStock("c", "002276", "万马股份"));

            Dictionary<string, Quote> quotes = new Dictionary<string, Quote>();
            quotes["a"] = SummaryQuote("600150", 103m, 100m);
            quotes["b"] = SummaryQuote("600276", 97m, 100m);

            List<TriggerRecord> history = new List<TriggerRecord>();
            history.Add(SummaryTrigger("a", day.AddHours(-2)));
            history.Add(SummaryTrigger("a", day.AddHours(-1)));
            history.Add(SummaryTrigger("c", day.AddDays(-1)));

            DailySummaryReport report = DailySummary.Build(day, stocks, quotes, history);
            Check("summary is built", report != null, true);
            Check("summary counts today triggers only", report.TriggerCount, 2);
            Check("summary lists enabled stocks", report.Items.Count, 3);
            Check("summary reports missing quote", report.MissingQuoteCount, 1);
            Check("summary sorts strongest first", report.Items[0].Code, "600150");
            Check("summary keeps missing quote last", report.Items[2].Code, "002276");
            Check("summary title has date", report.Title, "收盘汇总 · 11-03");
            Check("summary body mentions triggers", report.Body.Contains("今日触发 2 次"), true);
            Check("summary body lists gainer", report.Body.Contains("中国船舶 +3.00%"), true);
            Check("summary body lists loser", report.Body.Contains("恒瑞医药 -3.00%"), true);
            Check("summary full text keeps price", report.FullText.Contains("中国船舶 +3.00% 103.00"), true);
            Check("summary tags triggered stock", report.FullText.Contains("中国船舶 +3.00% 103.00 · 触发 2 次"), true);
            Check("summary short text has leader", report.ShortText.Contains("中国船舶 +3.00%"), true);

            // More than four quoted stocks collapse into "another N" line.
            List<StockConfig> manyStocks = new List<StockConfig>();
            Dictionary<string, Quote> manyQuotes = new Dictionary<string, Quote>();
            for (int i = 0; i < 6; i++)
            {
                string id = "s" + i.ToString();
                manyStocks.Add(SummaryStock(id, "60000" + i.ToString(), "股票" + i.ToString()));
                manyQuotes[id] = SummaryQuote("60000" + i.ToString(), 100m + i, 100m);
            }
            DailySummaryReport manyReport = DailySummary.Build(day, manyStocks, manyQuotes, new List<TriggerRecord>());
            Check("summary caps body list", manyReport.Body.Contains("…另 2 只"), true);

            // No quote at all means there is nothing worth notifying.
            DailySummaryReport emptyReport = DailySummary.Build(day, manyStocks, new Dictionary<string, Quote>(), new List<TriggerRecord>());
            Check("summary needs at least one quote", emptyReport == null, true);
        }

        private static void RunQuoteHistoryChecks()
        {
            string directory = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "stocknotice-history-" + Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(directory);
            }
            catch (Exception ex)
            {
                _failures++;
                Console.WriteLine(
                    "FAIL  history test directory ("
                    + ex.GetType().FullName + ": " + ex.Message + ")");
                return;
            }
            try
            {
                QuoteHistoryStore store = new QuoteHistoryStore(directory);

                Dictionary<string, List<Quote>> history = new Dictionary<string, List<Quote>>();
                List<Quote> samples = new List<Quote>();
                Quote quote = new Quote();
                quote.Price = 10.5m;
                quote.Timestamp = new DateTime(2026, 11, 4, 10, 0, 0);
                quote.IsValid = true;
                samples.Add(quote);
                history["a"] = samples;

                store.Save("2026-11-04", history);

                Dictionary<string, List<Quote>> loaded;
                Check("history round trip", store.TryLoad("2026-11-04", out loaded), true);
                Check("history keeps sample", loaded["a"][0].Price, 10.5m);
                Check("history keeps one series", loaded.Count, 1);
                Check("history rejects another day", store.TryLoad("2026-11-05", out loaded), false);

                System.IO.File.WriteAllText(store.Path, "not json");
                Check("history ignores corrupt file", store.TryLoad("2026-11-04", out loaded), false);
            }
            finally
            {
                try { System.IO.Directory.Delete(directory, true); } catch { }
            }
        }

        private static void RunIndexChecks()
        {
            Check("index catalog has three benchmarks", IndexCatalog.All.Count, 3);
            Check("index shanghai symbol", IndexCatalog.All[0].Symbol, "SH000001");
            Check("index shenzhen symbol", IndexCatalog.All[1].Symbol, "SZ399001");
            Check("index chinext symbol", IndexCatalog.All[2].Symbol, "SZ399006");
            Check("index short name", IndexCatalog.All[2].DisplayName, "创业板");
            Check("index full name", IndexCatalog.All[0].FullName, "上证指数");
            Check("index lookup by market", IndexCatalog.Find(MarketNames.Shanghai, "000001").FullName, "上证指数");
            Check("index lookup by code fallback", IndexCatalog.FindByCode("399001").DisplayName, "深成");

            List<StockConfig> indexStocks = IndexCatalog.CreateStocks();
            Check("index stocks created", indexStocks.Count, 3);
            Check("index stock id", indexStocks[0].Id, "index-SH000001");

            List<Quote> demoQuotes = IndexCatalog.CreateDemoQuotes(new DateTime(2026, 11, 4, 10, 0, 0));
            Check("index demo quotes", demoQuotes.Count, 3);
            Check("index demo quote valid", demoQuotes[0].IsValid, true);
            Check("index demo gainer", demoQuotes[0].ChangePercent > 0m, true);
            Check("index demo loser", demoQuotes[2].ChangePercent < 0m, true);

            FakeQuoteProvider indexProvider = new FakeQuoteProvider();
            indexProvider.Name = "index-source";
            indexProvider.Result = new ProviderResult();
            indexProvider.Result.ProviderName = "index-source";
            // Providers can infer 000001 as Shenzhen; the catalog must repair it.
            indexProvider.Result.Quotes.Add(IndexQuote("000001", MarketNames.Shenzhen, 3298.12m, 3284.32m));
            indexProvider.Result.Quotes.Add(IndexQuote("399001", MarketNames.Shenzhen, 10512.30m, 10438.19m));
            indexProvider.Result.Quotes.Add(IndexQuote("399006", MarketNames.Shenzhen, 2187.55m, 2190.18m));

            List<IMarketQuoteProvider> indexProviders = new List<IMarketQuoteProvider>();
            indexProviders.Add(indexProvider);
            MarketDataService indexService = new MarketDataService(indexProviders);
            List<Quote> fetchedIndexes = indexService.GetIndexQuotesAsync().GetAwaiter().GetResult();
            Check("index fetch returns three", fetchedIndexes.Count, 3);
            Check("index fetch repairs market", fetchedIndexes[0].Market, MarketNames.Shanghai);
            Check("index fetch keeps price", fetchedIndexes[1].Price, 10512.30m);
            Check("index fetch does not publish provider", indexService.LastProviderName, string.Empty);
        }

        private static void RunTradeLedgerChecks()
        {
            TradeLedger ledger = new TradeLedger(new TradeBook());
            TradeExecution buy = TradeExecution.Buy(
                "stock-600150",
                "600150",
                MarketNames.Shanghai,
                "中国船舶",
                35.250m,
                200,
                5.00m,
                new DateTime(2026, 10, 15, 10, 0, 0));
            TradeOperationResult result = ledger.AddBuy(buy, 2.0m);

            Check("trade buy succeeds", result.Success, true);
            Check("trade buy creates one batch", ledger.Book.Batches.Count, 1);
            Check("trade buy keeps remaining quantity", ledger.Book.Batches[0].RemainingQuantity, 200);
            Check("trade buy calculates amount", ledger.Book.Transactions[0].Amount, 7050.00m);
            Check("trade buy keeps fee", ledger.Book.Transactions[0].Fee, 5.00m);

            TradeExecution sell = TradeExecution.Buy(
                "stock-600150",
                "600150",
                MarketNames.Shanghai,
                "中国船舶",
                35.900m,
                100,
                6.92m,
                new DateTime(2026, 10, 16, 10, 0, 0));
            TradeOperationResult sold = ledger.AddSell(
                ledger.Book.Batches[0].Id,
                sell);

            Check("trade sell succeeds", sold.Success, true);
            Check("trade sell reduces remaining quantity", ledger.Book.Batches[0].RemainingQuantity, 100);
            Check("trade sell records transaction", ledger.Book.Transactions.Count, 2);
            Check(
                "trade sell profit ignores fees",
                ledger.GetRealizedProfit(ledger.Book.Batches[0].Id),
                65.00m);

            TradeExecution opening = TradeExecution.Buy(
                "stock-600150",
                "600150",
                MarketNames.Shanghai,
                "中国船舶",
                31.200m,
                150,
                0m,
                new DateTime(2026, 1, 5, 9, 30, 0));
            TradeOperationResult opened = ledger.AddOpeningPosition(opening, 2.5m);

            Check("trade opening succeeds", opened.Success, true);
            Check("trade opening keeps quantity", opened.Batch.RemainingQuantity, 150);
            Check("trade opening source", opened.Batch.Source, TradeKinds.Opening);
            Check("trade opening target", opened.Batch.TargetPercent, 2.5m);

            TradeLedger sameDayLedger = new TradeLedger(new TradeBook());
            TradeOperationResult sameDayBuy = sameDayLedger.AddBuy(
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    100,
                    5.00m,
                    new DateTime(2026, 10, 15, 10, 0, 0)),
                2.0m);
            TradeOperationResult sameDaySell = sameDayLedger.AddSell(
                sameDayBuy.Batch.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    39.000m,
                    100,
                    7.00m,
                    new DateTime(2026, 10, 15, 14, 0, 0)));
            Check("trade blocks same-day sell", sameDaySell.Success, false);
            Check("trade keeps quantity after blocked sell", sameDayBuy.Batch.RemainingQuantity, 100);

            TradeOperationResult badLotBuy = ledger.AddBuy(
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    150,
                    5.00m,
                    new DateTime(2026, 1, 5, 10, 0, 0)),
                2.0m);
            Check("trade buy requires hundred-share lots", badLotBuy.Success, false);

            TradeOperationResult partialOddSell = ledger.AddSell(
                opened.Batch.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    32.000m,
                    50,
                    5.00m,
                    new DateTime(2026, 1, 6, 10, 0, 0)));
            Check("trade partial sell requires hundred-share lots", partialOddSell.Success, false);
            Check("trade keeps opening quantity after odd sell", opened.Batch.RemainingQuantity, 150);

            TradeOperationResult clearOddSell = ledger.AddSell(
                opened.Batch.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    32.000m,
                    150,
                    5.00m,
                    new DateTime(2026, 1, 6, 10, 5, 0)));
            Check("trade clearing odd lot is allowed", clearOddSell.Success, true);
            Check("trade clearing odd lot reaches zero", opened.Batch.RemainingQuantity, 0);

            TradeLedger editLedger = new TradeLedger(new TradeBook());
            TradeOperationResult editBuy = editLedger.AddBuy(
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    300,
                    5.00m,
                    new DateTime(2026, 10, 15, 10, 0, 0)),
                2.0m);
            TradeOperationResult editSell = editLedger.AddSell(
                editBuy.Batch.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    39.000m,
                    100,
                    7.00m,
                    new DateTime(2026, 10, 16, 10, 0, 0)));
            TradeOperationResult blockedBuyDelete = editLedger.DeleteTransaction(
                editBuy.Transaction.Id);
            Check("trade blocks deleting sold buy batch", blockedBuyDelete.Success, false);
            Check("trade keeps sold batch after blocked delete", editBuy.Batch.RemainingQuantity, 200);

            TradeOperationResult deleteSell = editLedger.DeleteTransaction(
                editSell.Transaction.Id);
            Check("trade deletes sell record", deleteSell.Success, true);
            Check("trade restores batch after sell delete", editBuy.Batch.RemainingQuantity, 300);
            Check("trade removes deleted sell transaction", editLedger.Book.Transactions.Count, 1);

            TradeExecution largerBuy = TradeExecution.Buy(
                "stock-600150",
                "600150",
                MarketNames.Shanghai,
                "中国船舶",
                38.000m,
                400,
                5.00m,
                new DateTime(2026, 10, 15, 10, 0, 0));
            TradeOperationResult updateBuy = editLedger.UpdateBuy(
                editBuy.Transaction.Id,
                largerBuy,
                3.0m);
            Check("trade updates buy quantity", updateBuy.Success, true);
            Check("trade updated buy remaining", editBuy.Batch.RemainingQuantity, 400);
            Check("trade updated buy target", editBuy.Batch.TargetPercent, 3.0m);

            TradeOperationResult secondSell = editLedger.AddSell(
                editBuy.Batch.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    39.000m,
                    100,
                    7.00m,
                    new DateTime(2026, 10, 16, 10, 0, 0)));
            TradeOperationResult updateSell = editLedger.UpdateSell(
                secondSell.Transaction.Id,
                editBuy.Batch.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    40.000m,
                    200,
                    8.00m,
                    new DateTime(2026, 10, 16, 10, 5, 0)));
            Check("trade updates sell quantity", updateSell.Success, true);
            Check("trade updated sell remaining", editBuy.Batch.RemainingQuantity, 200);
            Check(
                "trade updated sell profit",
                editLedger.GetRealizedProfit(editBuy.Batch.Id),
                400.00m);

            TradeOperationResult invalidBuyShrink = editLedger.UpdateBuy(
                editBuy.Transaction.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    100,
                    5.00m,
                    new DateTime(2026, 10, 15, 10, 0, 0)),
                3.0m);
            Check("trade blocks buy shrink below sold quantity", invalidBuyShrink.Success, false);
            Check("trade keeps buy quantity after invalid shrink", editBuy.Batch.BuyQuantity, 400);

            TradeLedger rebuyLedger = new TradeLedger(new TradeBook());
            TradeOperationResult rebuyBuy = rebuyLedger.AddBuy(
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    1000,
                    5.00m,
                    new DateTime(2026, 12, 1, 10, 0, 0)),
                2.0m);
            TradeOperationResult rebuySell = rebuyLedger.AddSell(
                rebuyBuy.Batch.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    200,
                    7.05m,
                    new DateTime(2026, 12, 2, 10, 0, 0)),
                true,
                3.0m);
            Check("rebuy target created", rebuyLedger.Book.RebuyTargets.Count, 1);
            Check("rebuy target price", rebuyLedger.Book.RebuyTargets[0].TargetPrice, 36.86m);
            Check("rebuy target quantity", rebuyLedger.Book.RebuyTargets[0].RemainingQuantity, 200);

            TradeOperationResult partialRebuy = rebuyLedger.AddBuy(
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    36.80m,
                    100,
                    5.00m,
                    new DateTime(2026, 12, 3, 10, 0, 0)),
                2.0m,
                rebuyLedger.Book.RebuyTargets[0].Id);
            Check("linked rebuy buy succeeds", partialRebuy.Success, true);
            Check(
                "linked rebuy reduces target",
                rebuyLedger.Book.RebuyTargets[0].RemainingQuantity,
                100);
            TradeOperationResult updatedRebuySell = rebuyLedger.UpdateSell(
                rebuySell.Transaction.Id,
                rebuyBuy.Batch.Id,
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    300,
                    8.00m,
                    new DateTime(2026, 12, 2, 10, 0, 0)),
                true,
                2.5m);
            Check("rebuy sell update succeeds", updatedRebuySell.Success, true);
            Check(
                "rebuy sell update keeps bought quantity",
                rebuyLedger.Book.RebuyTargets[0].RemainingQuantity,
                200);
            Check(
                "rebuy sell update recalculates target",
                rebuyLedger.Book.RebuyTargets[0].TargetPrice,
                37.05m);
            TradeOperationResult blockedRebuySellDelete = rebuyLedger.DeleteTransaction(
                rebuySell.Transaction.Id);
            Check("rebuy sell with buyback cannot be deleted", blockedRebuySellDelete.Success, false);

            string tradeDirectory = System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "stocknotice-trades-" + Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(tradeDirectory);
                TradeStore tradeStore = new TradeStore(
                    System.IO.Path.Combine(tradeDirectory, "state.json"));
                tradeStore.Save(editLedger.Book);
                DateTime reminderAt = new DateTime(2026, 12, 9, 10, 0, 0);
                TradeReminderPolicy.MarkReminded(editLedger.Book.Batches[0], reminderAt);
                tradeStore.Save(editLedger.Book);
                TradeBook loadedBook = tradeStore.Load();
                Check("trade store reloads batches", loadedBook.Batches.Count, editLedger.Book.Batches.Count);
                Check(
                    "trade store keeps local date",
                    loadedBook.Batches[0].BoughtAt,
                    editLedger.Book.Batches[0].BoughtAt);
                Check(
                    "trade store keeps transaction time",
                    loadedBook.Transactions[0].TradedAt,
                    editLedger.Book.Transactions[0].TradedAt);
                Check(
                    "trade store keeps updated reminder time",
                    loadedBook.Batches[0].LastReminderAt,
                    reminderAt);

                NotificationBook notificationBook = new NotificationBook();
                NotificationRecord notification = new NotificationRecord();
                notification.Type = NotificationTypes.BuyTarget;
                notification.Code = "600150";
                notification.Name = "中国船舶";
                notification.Quantity = 200;
                notification.TriggeredAt = new DateTime(2026, 12, 9, 10, 5, 0);
                notificationBook.Records.Add(notification);
                NotificationStore notificationStore = new NotificationStore(
                    System.IO.Path.Combine(tradeDirectory, "state.json"));
                notificationStore.Save(notificationBook);
                NotificationBook loadedNotifications = notificationStore.Load();
                Check("notification store reloads record", loadedNotifications.Records.Count, 1);
                Check(
                    "notification store keeps type",
                    loadedNotifications.Records[0].Type,
                    NotificationTypes.BuyTarget);
                Check(
                    "notification store keeps time",
                    loadedNotifications.Records[0].TriggeredAt,
                    new DateTime(2026, 12, 9, 10, 5, 0));

                TradeStore rebuyStore = new TradeStore(
                    System.IO.Path.Combine(tradeDirectory, "state-rebuy.json"));
                rebuyStore.Save(rebuyLedger.Book);
                TradeBook loadedRebuyBook = rebuyStore.Load();
                Check("rebuy store reloads target", loadedRebuyBook.RebuyTargets.Count, 1);
                Check(
                    "rebuy store keeps remaining",
                    loadedRebuyBook.RebuyTargets[0].RemainingQuantity,
                    200);
                Check(
                    "rebuy store keeps linked buy",
                    loadedRebuyBook.Transactions[2].RebuyTargetId,
                    rebuyLedger.Book.RebuyTargets[0].Id);
            }
            finally
            {
                try { System.IO.Directory.Delete(tradeDirectory, true); } catch { }
            }
        }

        private static void RunTradeReminderChecks()
        {
            TradeLedger ledger = new TradeLedger(new TradeBook());
            TradeOperationResult bought = ledger.AddBuy(
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    1000,
                    5.00m,
                    new DateTime(2026, 10, 15, 10, 0, 0)),
                2.0m);
            Quote quote = TradeQuote("600150", 38.77m, new DateTime(2026, 10, 16, 10, 0, 0));
            TradeReminderDecision decision = TradeReminderPolicy.Evaluate(
                bought.Batch,
                quote,
                new DateTime(2026, 10, 16, 10, 0, 0),
                true,
                5);

            Check("trade reminder reaches target", decision.ShouldNotify, true);
            Check("trade reminder first of day", decision.IsFirstOfDay, true);
            Check("trade reminder target price", bought.Batch.TargetPrice, 38.760m);
            Check("trade reminder suggests remaining quantity", bought.Batch.RemainingQuantity, 1000);

            TradeReminderPolicy.MarkReminded(bought.Batch, new DateTime(2026, 10, 16, 10, 0, 0));
            TradeReminderDecision tooSoon = TradeReminderPolicy.Evaluate(
                bought.Batch,
                TradeQuote("600150", 38.80m, new DateTime(2026, 10, 16, 10, 4, 0)),
                new DateTime(2026, 10, 16, 10, 4, 0),
                true,
                5);
            Check("trade reminder waits five minutes", tooSoon.ShouldNotify, false);

            TradeReminderDecision interval = TradeReminderPolicy.Evaluate(
                bought.Batch,
                TradeQuote("600150", 38.80m, new DateTime(2026, 10, 16, 10, 5, 0)),
                new DateTime(2026, 10, 16, 10, 5, 0),
                true,
                5);
            Check("trade reminder repeats after five minutes", interval.ShouldNotify, true);
            Check("trade reminder repeat reason", interval.Reason, "interval");
            Check("trade reminder repeat is not first", interval.IsFirstOfDay, false);

            TradeReminderDecision sameDay = TradeReminderPolicy.Evaluate(
                bought.Batch,
                TradeQuote("600150", 40.00m, new DateTime(2026, 10, 15, 14, 0, 0)),
                new DateTime(2026, 10, 15, 14, 0, 0),
                true,
                5);
            Check("trade reminder respects T+1", sameDay.ShouldNotify, false);

            TradeReminderDecision stale = TradeReminderPolicy.Evaluate(
                bought.Batch,
                TradeQuote("600150", 40.00m, new DateTime(2026, 10, 19, 10, 0, 0)),
                new DateTime(2026, 10, 19, 10, 0, 0),
                false,
                5);
            Check("trade reminder ignores stale quote", stale.ShouldNotify, false);

            TradeLedger groupedLedger = new TradeLedger(new TradeBook());
            groupedLedger.AddBuy(
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    38.000m,
                    1000,
                    5.00m,
                    new DateTime(2026, 10, 15, 10, 0, 0)),
                2.0m);
            groupedLedger.AddBuy(
                TradeExecution.Buy(
                    "stock-600150",
                    "600150",
                    MarketNames.Shanghai,
                    "中国船舶",
                    39.000m,
                    500,
                    5.00m,
                    new DateTime(2026, 10, 15, 10, 5, 0)),
                2.0m);
            Dictionary<string, Quote> groupedQuotes = new Dictionary<string, Quote>();
            groupedQuotes["stock-600150"] = TradeQuote(
                "600150",
                40.00m,
                new DateTime(2026, 10, 16, 10, 0, 0));
            List<TradeReminderGroup> groups = TradeReminderPolicy.EvaluateAll(
                groupedLedger.Book.Batches,
                groupedQuotes,
                new DateTime(2026, 10, 16, 10, 0, 0),
                30,
                5);
            Check("trade reminders merge one stock", groups.Count, 1);
            Check("trade reminders keep both batches", groups[0].Decisions.Count, 2);
            Check("trade reminders sum suggested quantity", groups[0].TotalQuantity, 1500);

            RebuyTarget rebuyTarget = new RebuyTarget();
            rebuyTarget.StockId = "stock-600150";
            rebuyTarget.Code = "600150";
            rebuyTarget.Market = MarketNames.Shanghai;
            rebuyTarget.Name = "中国船舶";
            rebuyTarget.SellPrice = 38.000m;
            rebuyTarget.SoldQuantity = 200;
            rebuyTarget.RemainingQuantity = 200;
            rebuyTarget.TargetPercent = 3.0m;
            rebuyTarget.TargetPrice = 36.860m;
            rebuyTarget.SoldAt = new DateTime(2026, 12, 2, 10, 0, 0);
            BuyTargetReminderDecision buyDecision = BuyTargetReminderPolicy.Evaluate(
                rebuyTarget,
                TradeQuote("600150", 36.80m, new DateTime(2026, 12, 3, 10, 0, 0)),
                new DateTime(2026, 12, 3, 10, 0, 0),
                true,
                5);
            Check("buy target reaches price", buyDecision.ShouldNotify, true);
            Check("buy target first of day", buyDecision.IsFirstOfDay, true);
            BuyTargetReminderPolicy.MarkReminded(
                rebuyTarget,
                new DateTime(2026, 12, 3, 10, 0, 0));
            BuyTargetReminderDecision buyTooSoon = BuyTargetReminderPolicy.Evaluate(
                rebuyTarget,
                TradeQuote("600150", 36.80m, new DateTime(2026, 12, 3, 10, 4, 0)),
                new DateTime(2026, 12, 3, 10, 4, 0),
                true,
                5);
            Check("buy target waits interval", buyTooSoon.ShouldNotify, false);
            BuyTargetReminderDecision buyInterval = BuyTargetReminderPolicy.Evaluate(
                rebuyTarget,
                TradeQuote("600150", 36.80m, new DateTime(2026, 12, 3, 10, 5, 0)),
                new DateTime(2026, 12, 3, 10, 5, 0),
                true,
                5);
            Check("buy target repeats after interval", buyInterval.ShouldNotify, true);
        }

        private static Quote IndexQuote(string code, string market, decimal price, decimal previousClose)
        {
            Quote quote = new Quote();
            quote.Code = code;
            quote.Market = market;
            quote.Price = price;
            quote.PreviousClose = previousClose;
            quote.ChangePercent = (price / previousClose - 1m) * 100m;
            quote.Timestamp = new DateTime(2026, 11, 4, 10, 0, 0);
            quote.IsValid = true;
            return quote;
        }

        private static Quote TradeQuote(string code, decimal price, DateTime timestamp)
        {
            Quote quote = new Quote();
            quote.Code = code;
            quote.Market = MarketNames.Shanghai;
            quote.Name = "中国船舶";
            quote.Price = price;
            quote.PreviousClose = price;
            quote.Timestamp = timestamp;
            quote.IsValid = true;
            return quote;
        }

        private static StockConfig SummaryStock(string id, string code, string name)
        {
            StockConfig stock = new StockConfig();
            stock.Id = id;
            stock.Code = code;
            stock.Name = name;
            stock.Enabled = true;
            return stock;
        }

        private static Quote SummaryQuote(string code, decimal price, decimal previousClose)
        {
            Quote quote = new Quote();
            quote.Code = code;
            quote.Market = MarketNames.Shanghai;
            quote.Price = price;
            quote.PreviousClose = previousClose;
            quote.IsValid = true;
            quote.Timestamp = DateTime.Now;
            return quote;
        }

        private static TriggerRecord SummaryTrigger(string stockId, DateTime triggeredAt)
        {
            TriggerRecord record = new TriggerRecord();
            record.StockId = stockId;
            record.TriggeredAt = triggeredAt;
            return record;
        }

        private static void Check(string label, bool actual, bool expected)
        {
            if (actual == expected)
            {
                Console.WriteLine("PASS  " + label);
            }
            else
            {
                _failures++;
                Console.WriteLine("FAIL  " + label + " (expected " + expected + ", got " + actual + ")");
            }
        }

        private static void Check(string label, int actual, int expected)
        {
            if (actual == expected)
            {
                Console.WriteLine("PASS  " + label);
            }
            else
            {
                _failures++;
                Console.WriteLine("FAIL  " + label + " (expected " + expected + ", got " + actual + ")");
            }
        }

        private static void Check(string label, string actual, string expected)
        {
            if (string.Equals(actual, expected, StringComparison.Ordinal))
            {
                Console.WriteLine("PASS  " + label);
            }
            else
            {
                _failures++;
                Console.WriteLine("FAIL  " + label + " (expected '" + expected + "', got '" + actual + "')");
            }
        }

        private static void Check(string label, decimal actual, decimal expected)
        {
            if (actual == expected)
            {
                Console.WriteLine("PASS  " + label);
            }
            else
            {
                _failures++;
                Console.WriteLine("FAIL  " + label + " (expected " + expected + ", got " + actual + ")");
            }
        }

        private static void Check(string label, DateTime actual, DateTime expected)
        {
            if (actual == expected)
            {
                Console.WriteLine("PASS  " + label);
            }
            else
            {
                _failures++;
                Console.WriteLine(
                    "FAIL  " + label
                    + " (expected " + expected.ToString("yyyy-MM-dd HH:mm:ss")
                    + ", got " + actual.ToString("yyyy-MM-dd HH:mm:ss") + ")");
            }
        }

        private sealed class FakeQuoteProvider : IMarketQuoteProvider
        {
            public string Name { get; set; }
            public ProviderResult Result { get; set; }

            public Task<ProviderResult> GetQuotesAsync(List<StockConfig> stocks)
            {
                return Task.FromResult(Result);
            }
        }
    }
}
